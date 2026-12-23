using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-116 "The Broken Boy" (Unknown Author, rewritten by Deadcanons). User-approved card 2026-12-22. Storage Closet 3C, no lock:
/// shelves, a blanket, a toy scooter, Dr. Diver's interview tape and memos. No threat at all. He sits quietly and says a few muddled
/// things; the tape explains one ("lights on" is sunlight). He can be carried, gently, with both hands, up to a gate and out into
/// the day. HARD LIMITS (he is a child of nine): nothing and nobody can hurt him, monsters pay him no attention, he is never shown
/// hurt and never cries out. Put down anywhere, he waits safely. He isn't a body in the physics or on any creature's list.
/// </summary>
public sealed class Scp116 : AnnexModule
{
    public override string Number => "116";
    public override string Title => "The Broken Boy";
    public override string ObjectClass => "Euclid";
    public override float Width => 6f;
    public override float Depth => 8f;
    public override int EntranceKey => 0;

    const float H = 2.7f, ClosetZ = 3.2f;
    static readonly Vector3 Sits = new(-1.1f, 0, 6.9f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _boy = null!, _sit = null!, _arms = null!, _head = null!; Vector3 _at; float _yaw, _sayT = 6, _tape = -1; int _line; bool _home;
    PlayerController? _by; float _nod;
    bool _carry; float _carryT, _handsT;      // each player's own

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.5f, 0, 4.2f), Sits + new Vector3(0.1f, 0.42f, 0));
    public override float? PhotoFov => 36;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, ClosetZ), new Vector3(hw, 0, ClosetZ), H, wall, new AnnexKit.Hole(hw + 0.9f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0.9f, 0, ClosetZ), 0, open: true);
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(1f, 0.97f, 0.92f), 0.7f, 6);
        Kit.Light(new Vector3(-0.4f, H - 0.15f, 5.9f), new Color(1f, 0.88f, 0.7f), 0.75f, 6);
        WallMount(Kit.Plate("STORAGE CLOSET 3C", new Vector3(-0.75f, 1.6f, ClosetZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Steel), "116 closet");
        WallMount(Kit.Plate("SHIFT SUPERVISOR: IF HE'S IN THE HALL,\nPLEASE JUST CARRY HIM BACK. 20 KG.", new Vector3(-0.75f, 1.25f, ClosetZ - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.White), "116 carry");
        // two cameras on the closet door, and a small desk with the tape
        foreach (var (x, y) in new[] { (-hw + 0.3f, 53f), (hw - 0.3f, -34f) }) Model("wallcam116", new Vector3(x, H - 0.248f, 0.5f), y);   // (its plate's top is 25 cm up)
        Model("desk", new Vector3(-1.9f, 0, 1.0f), 180, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-1.9f, 0, 1.85f), 0, 1f, true);
        Doc("Document SCP-116", DocText, new Vector3(-2.2f, 0.79f, 1.1f)); Doc("Dr. Diver's Memos", Memos, new Vector3(-2.35f, 0.79f, 0.75f));
        Model("recorder087", new Vector3(-1.55f, 0.79f, 1.05f), 15);
        ClickBox(new Vector3(-1.55f, 0.84f, 1.05f), new Vector3(0.12f, 0.08f, 0.1f), 1.8f, () => { if (_tape >= 0) { _tape = -1; Say("You stop the tape.", 2); } else { _tape = 0; Sound("SFX\\Interact\\Button2.ogg", new Vector3(-1.55f, 0.85f, 1.05f), 4, 0.6f); } });

        // the closet: shelves of paper goods, a mop bucket; his corner with the blanket, the scooter, squares of paper sky
        Model("closetshelf116", new Vector3(hw - 0.26f, 0, 5.0f), 90, true); Model("closetshelf116", new Vector3(hw - 0.26f, 0, 6.5f), 90, true); Model("closetshelf116", new Vector3(-hw + 0.26f, 0, 4.5f), -90, true);
        Model("mop116", new Vector3(1.6f, 0, 7.6f), 0, true); Model("blanket116", Sits + new Vector3(0.05f, 0, -0.05f), 8); Model("scooter116", new Vector3(0.35f, 0, 7.35f), 62, true); Model("sky116", new Vector3(Sits.X, 1.45f, Depth - 0.012f), 0);

        _boy = new Node3D { Name = "Boy116" }; A.AddChild(_boy);
        _sit = AnnexModels.Make("boysit116")!; _boy.AddChild(_sit); _arms = AnnexModels.Make("boycarried116")!; _boy.AddChild(_arms); _arms.Visible = false;
        _head = (Node3D)_sit.FindChild("Head", true, false)!;
        _tag = new Node3D { Name = "By" }; _boy.AddChild(_tag);      // where it stands says who has him (a joined player's machine knows no more than the props it's sent)
        AnnexRoomSync.Spawned.Add(_boy);
        _at = W(Sits); _yaw = Mathf.DegToRad(RootYawDeg); Place();
        var spot = new Node3D { Position = new Vector3(0, 0.4f, 0) }; _boy.AddChild(spot);
        A.AddClickable(this, spot, 2f, Ask, () => _by == null && !_home).Roams = true;
        PlayerController.SprintBlocks.Add(() => _carry);
    }

    /// <summary>The one carrying him sees him in their own arms (AnnexHeldView), not the one the others see: that one stays for mirrors.</summary>
    void Own(bool mine)
    {
        if (_own == mine) return; _own = mine;
        Player.Camera.CullMask &= ~AnnexMirror.ReflectionLayer;
        foreach (var v in _boy.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>()) v.Layers = mine ? AnnexMirror.ReflectionLayer : 1u;
    }
    bool _own;

    Node3D _tag = null!;
    void Place() { _tag.Position = new Vector3(_by == null ? 0 : 0.05f * (_by.Slot + 1), 0, 0); _boy.GlobalPosition = _at; _boy.GlobalRotation = new Vector3(0, _yaw, 0); if (_sit.Visible != (_by == null)) { _sit.Visible = _by == null; _arms.Visible = _by != null; } }

    // ---------------------------------------------------------------- talking and carrying

    static readonly string[] Idle = { "\"Can I drive the scooter? No one ever lets me.\"", "\"Lights on. Is it lights on yet?\"", "\"Borgy borgy. That's what I said.\"", "\"No tea for me, thanks.\"", "\"Up, and just squares.\"" };
    static readonly string[] Carried = { "\"Up,\" he says, quite pleased.", "\"Is this the way to lights on?\"", "He is watching the ceiling lamps go by, counting something.", "\"You go fast. I go slow. Mondo.\"", "\"There was a star in the room. It was a pretty day.\"" };

    void Ask()
    {
        A.Ui.ShowDialog("SCP-116", "A boy of nine sits very still under a blanket. He looks up at you, and then past you, at the lamp.",
            new[] { "Pick him up, carefully. (Both hands. No running.)", "\"Hello. How are you?\"", "Leave him be." }, i =>
            {
                if (i == 1) Say(Idle[_line++ % Idle.Length], 5);
                if (i == 0) Lift();
            });
    }

    void Lift()
    {
        if (_by != null || _home) return;
        _by = Player; _carry = true; _carryT = 0; Inv.SelectedItem = null;
        Say("You lift him, blanket and all. He weighs almost nothing. He holds himself quite straight and doesn't seem to mind. (Click to set him down.)", 7);
        if (Log) GD.Print($"[116] carried by player {Player.Slot}");
    }

    void Down(bool say = true)
    {
        var f = -Player.GlobalBasis.Z with { Y = 0 }; f = f.LengthSquared() < 0.01f ? Vector3.Forward : f.Normalized();
        var from = Player.GlobalPosition + Vector3.Down * 0.25f;
        var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, from + f * 0.95f, 1 | DoorNode.DoorLayer));
        var at = hit.Count > 0 ? from + f * Mathf.Max(0, from.DistanceTo((Vector3)hit["position"]) - 0.4f) : from + f * 0.65f;
        _at = at with { Y = AnnexWorld.Floor(A, at) }; _yaw = Mathf.Atan2(f.X, f.Z);
        _by = null; _carry = false; Place(); Own(false);
        if (say) Say("You set him down with his back to the wall and tuck the blanket round him. He'll be all right here.", 5);
        if (Log) GD.Print($"[116] set down at {_at:0.0}");
    }

    static bool Pass(string t) => t.StartsWith("key") || t is "hand" or "hand2" or "scp005" or "smartwallet";

    public override void PlayerTick(float ft)
    {
        if (!_carry) return;
        float dt = ft / 70f; _carryT += dt; _handsT -= dt;
        if (_by != Player) { _carry = false; return; }
        if (Player.KillTimer < 0) { Down(false); return; }     // whatever happened to you, he's sitting on the floor, unharmed
        AnnexEffects.SpeedThisTick(0.8f);
        if (Inv.SelectedItem is { } s && !Pass(s.Data.TempName)) { Inv.SelectedItem = null; if (_handsT <= 0) { _handsT = 4; Say("You have your arms full. A keycard you could just about manage.", 3); } }
        // in the arms: across the chest, his head at the left elbow
        var cam = Player.Camera; float yaw = cam.GlobalRotation.Y; var b = new Basis(Vector3.Up, yaw);
        float bob = Mathf.Sin(Time.GetTicksMsec() / 190f) * Mathf.Clamp(Player.CurrSpeed * 30, 0, 1) * 0.012f;
        _at = cam.GlobalPosition + b * new Vector3(0, -0.4f + bob, -0.62f); _yaw = yaw;
        Place(); AnnexHeldView.Carry(Player, "boy116"); Own(Player.IsLocal);
        if ((_sayT -= dt) <= 0) { _sayT = Rnd(22, 34); Say(Carried[_line++ % Carried.Length], 5); }
        if (Day()) { Outside(); return; }
        if (_carryT > 0.6f && Player.UseHit && Player.Act?.ClosestDoor == null && Player.Act?.ClosestLever == null && Inv.ClosestItem == null && !Inv.InvOpen) Down();
    }

    bool _testDay;
    /// <summary>Out of a gate, under the sky.</summary>
    bool Day() => _testDay || CbAtmosphere.Instance is { Outdoor: not null } && Facility.RoomAt(Player.GlobalPosition)?.Template.Name is "gatea" or "exit1" && CbAtmosphere.Instance is { Outdoor: not null };

    public const string Note = "SCP-116: \"Lights on,\" he said, and laughed. You sat him down in the grass with the sun on his face, and for the first time in years he had somewhere he'd rather be, and was there. Dr. Diver drove out to find him that evening. He has not been asked to go back in.";
    void Outside()
    {
        Down(false); _home = true;
        if (!WorldState.EndingNotes.Contains(Note)) WorldState.EndingNotes.Add(Note);
        Achievements.Give(Achievements.Daylight116);
        Say("He puts up a hand against the brightness, and looks at the light coming through his fingers. \"Lights on,\" he says.", 9);
        if (Log) GD.Print("[116] daylight");
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        if (_by != null && (!GodotObject.IsInstanceValid(_by) || _by.KillTimer < 0)) { if (GodotObject.IsInstanceValid(_by)) using (Players.FocusOn(_by)) Down(false); else { _by = null; _at.Y = AnnexWorld.Floor(A, _at); Place(); } }
        Tape(dt);
        if (_by != null) return;
        // his head turns a little to follow whoever is there
        var p = Players.Nearest(_at); if (p == null || p.GlobalPosition.DistanceTo(_at) > 6) return;
        var to = _boy.ToLocal(p.Camera.GlobalPosition) - _head.Position; float want = Mathf.Clamp(Mathf.Atan2(-to.X, -to.Z), -0.7f, 0.7f);
        _nod += dt; _head.Rotation = new Vector3(Mathf.Clamp(to.Y * 0.2f, -0.1f, 0.3f), Mathf.LerpAngle(_head.Rotation.Y, want, 0.03f * ft), Mathf.Sin(_nod * 0.7f) * 0.03f);
        if (!_home && (_sayT -= dt) <= 0) { _sayT = Rnd(25, 45); SayNear(_boy, Idle[_line++ % Idle.Length], 5, 4); }
    }

    static readonly (float at, string line)[] Reel =
    {
        (0, "TAPE - Dr. Diver: \"What are your earliest memories?\""), (4, "TAPE - \"Can I drive the car? Can I drive the scooter? No one ever lets me do it. But it was a pretty day.\""),
        (11, "TAPE - Dr. Diver: \"You told the janitor you were looking for 'lights on'. Did you mean sunlight?\""), (17, "TAPE - \"Um, yeah? Up, and just squares.\""), (22, "TAPE - Dr. Diver: \"Okay. 'Lights on' means sunlight. Good.\""),
        (27, "TAPE - Dr. Diver: \"When you got to the front doors... why didn't you go outside?\""), (33, "TAPE - \"Well... lights weren't on.\""), (38, "TAPE - Dr. Diver: \"It was night. If it had been daytime, you would have gone out?\""), (45, "TAPE - (A long silence. The tape ends.)"),
    };
    void Tape(float dt)
    {
        if (_tape < 0) return;
        float was = _tape; _tape += dt; if (was == 0) was = -1;
        foreach (var (t, line) in Reel) if (was < t && _tape >= t) SayNear(W(new Vector3(-1.55f, 0.9f, 1.05f)), line, 6, 5);
        if (_tape > 50) _tape = -1;
    }

    public override string[] Afflictions => Array.Empty<string>();
    public override string[] PerPlayer => new[] { "_carry", "_carryT", "_handsT" };
    public override void SaveLive(Dictionary<string, string> into)
    {
        var a = _at; if (_by != null) a.Y = AnnexWorld.Floor(A, _by.GlobalPosition);      // a game saved with him in your arms: he's sitting beside you when it loads
        into["Annex116.s"] = FormattableString.Invariant($"{a.X};{a.Y};{a.Z};{_yaw};{(_home ? 1 : 0)}");
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex116.s", out var s)) return;
        var f = s.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); if (f.Length < 5) return;
        _at = new Vector3(f[0], f[1], f[2]); _yaw = f[3]; _home = f[4] == 1; _by = null; _carry = false; Place();
        if (_home && !WorldState.EndingNotes.Contains(Note)) WorldState.EndingNotes.Add(Note);
    }
    public override string Describe() => $"at {L(_at):0.0} carried {_by?.Slot ?? -1} home {_home}";

    int _tst;
    public override int StepTest => 52;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 116 {arg}: {s}");
        _tst++;
        if (_tst == 1) Player.Teleport(W(Sits + new Vector3(0.4f, 0.7f, -1.6f)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "carry":
                if (_tst == 2) Lift();
                if (_tst == 4) { Player.Teleport(W(new Vector3(0, 0.7f, 1.6f)), 0); var b = ToBlitz(Player.GlobalPosition); var g = Facility.SpawnItem("P90", "p90", b.X, b.Y, b.Z); Inv.PickItem(g); Inv.SelectedItem = g; }
                if (_tst == 8) { P($"{Describe()} boy {_boy.GlobalPosition.DistanceTo(Player.Camera.GlobalPosition):0.00} m from the eyes, gun in hand {Inv.SelectedItem != null}, sprint blocked {PlayerController.SprintBlocks.Any(x => x())}"); PlayerController.TestHold = true; }
                if (_tst == 9) PlayerController.TestHold = false; if (_tst == 12) P($"{Describe()} sitting {_sit.Visible}"); break;
            case "death": if (_tst == 2) Lift(); if (_tst == 4) Player.Kill("test"); if (_tst == 7) P($"{Describe()} floor gap {_at.Y - AnnexWorld.Floor(A, _at + Vector3.Up * 0.3f):0.00}"); break;
            case "day": if (_tst == 2) Lift(); if (_tst == 4) _testDay = true; if (_tst == 6) P($"{Describe()} notes {WorldState.EndingNotes.Count} achieved {Achievements.Unlocked[Achievements.Daylight116]}"); break;
            case "tape": if (_tst == 1) { Player.Teleport(W(new Vector3(-1.5f, 0.7f, 2.4f)), 0); _tape = 0; } if (_tst is 3 or 40) P(Messages.Text); break;
            case "joinhold": if (_tst == 2 && Players.All.FirstOrDefault(p => !p.IsLocal) is { } j) { using (Players.FocusOn(j)) Lift(); P($"carried by slot {_by?.Slot}"); } break;
            case "hold": if (_tst == 2) Lift(); break;
        }
    }

    const string DocText = @"Item #: SCP-116

Object Class: Euclid

Special Containment Procedures: SCP-116 is to be kept in an available space, preferably one with a door that locks. SCP-116 is currently kept in Storage Closet 3C. [Handwritten: It doesn't lock.]

Two cameras watch the entrance. If SCP-116 leaves the closet, somebody able to lift 20 kg is to carry him back.

In a major containment failure staff may discontinue SCP-116's containment in favour of more urgent tasks.

Description: A boy, nine years of age, who has not aged since he was acquired. In place of a skeleton he has one single bone in the shape of one. He can move only a little, slowly, and it is hard for him. He heals quickly. He does not need to eat or drink, and sits quietly for weeks at a time.

Now and then he sets off down the corridor. Nobody has established where he is going.

What he says is recorded as nonsensical.

Containment Supervisor: Dr. D. Diver. Research team: none.";

    const string Memos = @"From: Dr. Daniel Diver
Re: SCP-116

1. He isn't talking nonsense. He is using the wrong words. There is a condition like that. If you listen for a while you can work some of it out. I have made a tape. It's on this desk. Please play it.

2. 'Lights on' is the sun.

3. In February I let him go wherever he wanted, and followed. He went to the front doors. It took him thirty hours. When he got there it was night, and he stopped. He could have gone out. He said the lights weren't on.

4. He hasn't tried since. He told me there was no point.

5. I have asked four times for permission to take him outside in the daytime, for ten minutes. It has been refused four times, on the grounds that nobody can see what it would be for.

If the day ever comes when nobody is left to refuse it: he's very light. He likes the scooter. Any gate will do.";
}
