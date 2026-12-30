using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-145 "Man-Absorbing Phone" (Cinder). User-approved card 2026-12-22. HCZ Level 3, a soundproofed room. A cordless phone with no power
/// that never stops ringing, and what hunts by ear hears it whenever the door's open. Pick it up while somebody watches (a person, another
/// player, the live camera) and a frightened voice tells you one true thing about this place. Pick it up unseen and you're gone. NPCs answer
/// it too. It stays in its room. Limit from the card: frightened voices and no more.
/// </summary>
public sealed class Scp145 : AnnexModule
{
    public override string Number => "145";
    public override string Title => "Man-Absorbing Phone";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 9.4f;
    public override float Depth => 11f;
    public override int EntranceKey => 3;   // "Class 3 security staff"

    const float H = 3.1f, Z1 = 5.2f; static readonly Vector3 Case = new(0.4f, 0, 8.6f), Phone = Case + new Vector3(0, 0.916f, 0);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    float _t, _ring, _call = -1, _live, _npcT = 90, _down; int _line, _said, _lost; bool _onAir; PlayerController? _by; NpcHuman? _man; string[] _talk = { }; Node3D _set = null!, _lamp = null!; Label3D _cam = null!; DoorNode _inner = null!; readonly Node3D[] _spool = new Node3D[2]; float _manT = -1;

    public override (Vector3 eye, Vector3 at) Photo => (Case + new Vector3(-0.34f, -0.35f, -1.0f), Case + new Vector3(0, 1.05f, 0));
    public override float? PhotoFov => 36;

    public override void Build()
    {
        float hw = Width / 2; var foam = AnnexMesh.Solid(new Color(0.15f, 0.155f, 0.17f), 1f); Shell(AnnexKit.Mat("carpet.jpg", new Color(0.4f, 0.42f, 0.46f)), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, AnnexKit.Mat("metalpanels.jpg"), new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 1.95f, 2.4f, 0.95f, 2.1f, true)); _inner = Door(new Vector3(0, 0, Z1), 0, 3);
        Kit.Light(new Vector3(0, H - 0.15f, 2.6f), new Color(0.95f, 0.97f, 1f), 1.76f, 8.2f); Kit.Light(Case + new Vector3(0, H - 0.2f, -0.4f), new Color(1f, 0.95f, 0.86f), 2.00f, 6.6f);
        // foam on the three far walls, over a dark backing
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (hw - 0.006f), H / 2, (Z1 + Depth) / 2 + 0.07f), new Vector3(0.012f, H - 0.01f, Depth - Z1 - 0.15f), foam, 1f, false); Kit.Box(new Vector3(0, H / 2, Depth - 0.006f), new Vector3(Width - 0.03f, H - 0.01f, 0.012f), foam, 1f, false);
        for (int s = -1; s <= 1; s += 2) for (int i = 0; i < 5; i++) for (int j = 0; j < 3; j++) Model("foam145", new Vector3(s * (hw - 0.0135f), 0.53f + j * 1.01f, Z1 + 0.65f + i * 1.02f), s * 90); for (int i = 0; i < 9; i++) for (int j = 0; j < 3; j++) Model("foam145", new Vector3(-4.08f + i * 1.02f, 0.53f + j * 1.01f, Depth - 0.0135f), 0);
        Model("case145", Case, 0, true); _set = Sent(Model("phone145", Phone, 0)); _lamp = (Node3D)_set.FindChild("Lamp", true, false)!; ClickBox(Case + new Vector3(0, 1.1f, 0), new Vector3(0.32f, 0.28f, 0.32f), 2f, Answer);
        var au = Model("audio145", new Vector3(2.5f, 0, Z1 - 0.62f), 0, true); _spool[0] = (Node3D)au.FindChild("Spool0", true, false)!; _spool[1] = (Node3D)au.FindChild("Spool1", true, false)!; Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(2.4f, 0, Z1 - 1.5f), 180, 1f, true); ClickBox(new Vector3(2.5f, 0.95f, Z1 - 0.62f), new Vector3(0.75f, 0.2f, 0.35f), 2f, () => Say(_said == 0 ? "Forty hours of tape, all labelled RINGING." : $"The last tape says: \"{_talk.LastOrDefault() ?? "..."}\"", 6));
        // the camera: it counts only while it's switched on
        CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Depth - 0.45f), 325, 28, 0, new Vector3(-2.3f, 0.78f, Z1 - 0.41f), 180); Model("desk", new Vector3(-2.4f, 0, Z1 - 0.55f), 0, true); _cam = Kit.Readout(new Vector3(-2.4f, 2.3f, Z1 - WallT / 2 - 0.055f), 180, 1.35f, 0.24f, new Color(1f, 0.3f, 0.2f), 72); ClickBox(new Vector3(-3.1f, 0.95f, Z1 - 0.55f), new Vector3(0.2f, 0.22f, 0.25f), 2f, () => { _live = _live > 0 ? 0 : 60; Sound("SFX\\Interact\\Button.ogg", new Vector3(-3.1f, 0.9f, Z1 - 0.55f), 5); Say(_live > 0 ? "The red light comes on. Somebody, somewhere, is watching that room. For about a minute." : "The red light goes off.", 4); }); Kit.Box(new Vector3(-3.1f, 0.81f, Z1 - 0.55f), new Vector3(0.14f, 0.06f, 0.14f), AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.22f), 0.7f), 1f, false); AnnexMesh.Cyl(Root, new Vector3(-3.1f, 0.85f, Z1 - 0.55f), 0.035f, 0.025f, AnnexMesh.Solid(new Color(0.6f, 0.08f, 0.06f), 0.5f), null, 20);
        WallMount(Kit.Plate("NEVER ANSWER ALONE.", new Vector3(-1.15f, 1.75f, Z1 - WallT / 2 - 0.004f), 180, 0.42f, AnnexPlates.Style.Danger), "145 alone"); WallMount(Kit.Plate("NEVER ANSWER ALONE.\nSWITCH THE CAMERA ON, OR BRING SOMEBODY.\nKEEP THE INNER DOOR SHUT: THINGS CAN HEAR IT.", new Vector3(-1.95f, 1.75f, WallT + 0.004f), 0, 1.0f, AnnexPlates.Style.Danger), "145 rule"); Model("desk", new Vector3(3.2f, 0, 0.75f), 180, true); Turn(Doc("Document SCP-145", DocText, new Vector3(2.9f, 0.79f, 0.75f)), 5); Turn(Doc("Transcripts", Transcripts, new Vector3(3.5f, 0.79f, 0.78f)), -4);
        if (!Annex.PhotoMode) { _man = Human(NpcHuman.Kind.ClassD, new Vector3(-3.6f, 0, 2.2f), 90, "D-145-7011"); _man.State = 99; }
    }

    // ---------------------------------------------------------------- answering

    /// <summary>Does anybody see them? The camera while it's on, another player, or a living person with a clear view.</summary>
    bool Watched(Vector3 at, NpcHuman? me, PlayerController? pl) => _live > 0 || Players.All.Any(q => q != pl && q.KillTimer >= 0 && q.GlobalPosition.DistanceTo(at) < 14 && AnnexWorld.Clear(A, q.Camera.GlobalPosition, at + Vector3.Up * 0.3f) && (-q.Camera.GlobalBasis.Z).Dot((at - q.Camera.GlobalPosition).Normalized()) > 0.35f) || NpcHuman.All.Any(h => h != me && GodotObject.IsInstanceValid(h) && !h.IsDead && h.KnockedOut <= 0 && !h.Vanished && h.GlobalPosition.DistanceTo(at) < 11 && AnnexWorld.Clear(A, h.GlobalPosition + Vector3.Up * 0.6f, at + Vector3.Up * 0.3f));
    void Answer()
    {
        if (_call >= 0 || _down > 0) return; bool seen = Watched(Player.GlobalPosition, null, Player); A.Ui.ShowDialog("SCP-145", "It rings. It isn't plugged into anything; there's nothing left to plug in. " + (seen ? "You can feel eyes on your back, for once in a good way." : "There's nobody else here."), new[] { "Answer it", "Let it ring" }, i => { if (i != 0 || _call >= 0) return; if (!Watched(Player.GlobalPosition, null, Player)) { Take(Player); return; } _by = Player; _onAir = true; _call = 0; _line = 0; _talk = Clue(); _said++; Sound("SFX\\Interact\\Button.ogg", Phone, 5); if (Log) GD.Print($"[145] answered, watched: {_talk[^1]}"); });
    }
    void Take(PlayerController p) { using var __f = Players.FocusOn(p); _call = -1; _onAir = false; _down = 25; _lost++; Drop(); if (Log) GD.Print($"[145] took player {p.Slot}"); p.KillAs(DeathKind.Vanish, null, "\"Subject D-9341 is present in one frame, and absent in the next. The handset was found on the floor. On the next call the technician recognised his voice. He was asking whether anybody was looking.\""); }
    void Drop() { Sound(AnnexMesh.AssetPath("clunk087.wav"), Case + new Vector3(0, 0.3f, -0.6f), 8, 0.6f); _set.Position = Case + new Vector3(-0.45f, 0.02f, -0.55f); _set.RotationDegrees = new Vector3(88, 40, 0); }

    /// <summary>One true thing about this facility, as somebody frightened would put it.</summary>
    string[] Clue()
    {
        var o = new List<string>(); var me = W(Phone); string Where(Vector3 g) { var m = A.Modules.Where(x => x != this && x.Root != null && !Annex.NotInMap.Contains(x.Number)).OrderBy(x => x.Root.GlobalPosition.DistanceTo(g)).FirstOrDefault(); float d = me.DistanceTo(g); string far = d < 25 ? "right by you" : d < 70 ? "not far from you" : "a long way from you"; return m != null && m.Root.GlobalPosition.DistanceTo(g) < 45 ? $"near the door that says {m.Number}, {far}" : far; }
        foreach (var it in Facility.Items) if (GodotObject.IsInstanceValid(it) && !it.Data.Picked && ScpcbD.World.VisualStreamer.VisibleInTree(it) && it.Data.TempName is "key4" or "key5" or "keyomni" or "key3" or "scp500" or "vest" or "finevest" or "hazmatsuit" or "supergasmask") o.Add($"There's a {it.Data.Name}. On the floor, or a desk, I can't... it's {Where(it.GlobalPosition)}. Take it. Please. Somebody should.");
        foreach (var c in ScpcbD.World.Npcs.ScpNodes.Under(A.Facility)) if (c is Npc173 or Npc049 or Npc939 or Npc096 or Npc966 && c is Node3D n && n.IsInsideTree() && n.GlobalPosition.Y > -40) { string what = c switch { Npc173 => "The statue. The one you can't look away from", Npc049 => "The doctor, the one with the beak", Npc939 => "The one that talks like people", Npc096 => "The one that cries. Don't look at its face", _ => "The thin ones you can't see" }; o.Add($"{what}. It's {Where(n.GlobalPosition)}. I can see it from here. Don't ask me how."); }
        int g = NpcHuman.All.Count(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.Role == HumanRole.Guard); o.Add(g == 0 ? "There aren't any guards left. I counted. There's nobody left with a gun but the ones who came from outside." : $"There are {g} guards still walking about. {g}. I've counted them over and over, it helps."); int dead = NpcHuman.All.Count(h => GodotObject.IsInstanceValid(h) && h.IsDead); if (dead > 0) o.Add($"{dead} of the people in there with you are dead already. {dead}. Don't be next. Don't come here.");
        string c0 = o[Rng.Next(o.Count)]; return new[] { new[] { "Hello? HELLO? Oh, thank God. Is somebody with you? Is somebody LOOKING at you?", "Don't hang up. Please. Is anyone watching you? Don't let them look away.", "It's so dark. Who is this? Are you alone? Say you aren't alone." }[Rng.Next(3)], c0 };
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; if (_live > 0) _live = Mathf.Max(0, _live - dt); _cam.Text = _live > 0 ? $"LIVE  0:{(int)_live % 100:00}" : "CAMERA OFF"; _cam.Modulate = _live > 0 ? new Color(1f, 0.3f, 0.2f) : new Color(0.5f, 0.5f, 0.45f); foreach (var s in _spool) s.RotateZ(dt * 1.4f);
        if (_down > 0 && (_down -= dt) <= 0) { _set.Position = Phone; _set.Rotation = Vector3.Zero; }
        // it rings
        if (_call < 0 && _manT < 0) { bool hear = _inner.Open; float cyc = _t % 3f; _lamp.Visible = cyc < 1.1f && (int)(_t * 9) % 2 == 0; if ((_ring -= dt) <= 0) { _ring = 3; bool cased = _down <= 0; Sound(AnnexMesh.AssetPath(cased ? "ring145m.wav" : "ring145.wav"), _set.Position, cased ? hear ? 8 : 5 : 9, cased ? hear ? 0.4f : 0.22f : 0.4f); /* in its case it is heard through the glass (user 2026-12-25) */ if (hear) { NpcHuman.Noise(W(Phone), 16); if (_t % 12 < 3) { int n = AnnexNoise.Draw(A, W(Phone), 40); if (Log && n > 0) GD.Print($"[145] {n} heard it"); } } } }
        if (_call >= 0 && _by is { } p)
        {
            if (!GodotObject.IsInstanceValid(p) || p.KillTimer < 0) { _call = -1; return; } using var __f = Players.FocusOn(p); float was = _call; _call += dt; _lamp.Visible = true; if (L(p.GlobalPosition).DistanceTo(Case) > 2.6f) { _call = -1; _onAir = false; Say("You put it back. It's ringing before you've let go.", 4); return; }
            if (!Watched(p.GlobalPosition, null, p)) { Take(p); return; } int k = (int)(_call / 6.5f); if (was == 0 || k != (int)(was / 6.5f)) { if (k >= _talk.Length) { _call = -1; _onAir = false; p.Sanity = Mathf.Max(-840, p.Sanity - 90); Say("The line goes quiet. Not dead: quiet, like somebody holding their breath. You hang up. It rings.", 6); return; } Sfx.Play3D(_set, AnnexMesh.AssetPath($"voice145_{Rng.Next(3)}.wav"), 5, 0.8f); Say($"A voice, whispering: \"{_talk[k]}\"", 6.3f); }
        }
        // the Class-D kept for this: sooner or later he can't stand it
        if (_man is not { } m || !GodotObject.IsInstanceValid(m)) return; if (m.IsDead || m.Vanished) { _man = null; return; }
        if (_manT < 0) { if ((_npcT -= dt) < 0 && _call < 0 && _down <= 0 && InsideLocal(L(m.GlobalPosition)) && m.KnockedOut <= 0) { _npcT = 120; _manT = 0; _inner.Open = true; m.State = 0; m.Compel(W(Case + new Vector3(0, 0.7f, -0.85f)), W(Phone)); SayNear(m, "D-145-7011: \"I can't. I can't listen to that any more. I'm getting it.\"", 5, 9); if (Log) GD.Print("[145] the D-class goes for it"); } return; }
        _manT += dt; if (_manT > 25) { _manT = -1; m.Release(); return; } if (L(m.GlobalPosition).DistanceTo(Case) > 1.6f) return; m.Release(); _manT = -1; if (Watched(m.GlobalPosition, m, null)) { SayNear(m, "D-145-7011: \"Hello? ... She says, she says somebody has to keep looking at me. ... Are you? Are you looking?\" He hangs up, shaking.", 8, 9); _npcT = 150; m.State = 0; m.Compel(W(new Vector3(-1.6f, 0.7f, 2.4f))); if (Log) GD.Print("[145] he answered, watched"); }
        else { m.Vanish(); _man = null; _lost++; _down = 25; Drop(); SayNear(W(Phone), "\"Hel-\" says somebody behind you. When you turn round there's a phone on the floor.", 6, 14); if (Log) GD.Print("[145] took the D-class"); }
    }


    public override void SaveLive(Dictionary<string, string> into) => into["Annex145.s"] = FormattableString.Invariant($"{_said};{_lost};{(_man != null ? 1 : 0)}");
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex145.s", out var s) || s.Split(';') is not { Length: 3 } f) return; _said = int.Parse(f[0]); _lost = int.Parse(f[1]); if (f[2] == "0" && _man != null) { if (!from.ContainsKey("Annex145.staff")) _man.Vanish(); _man = null; } }   // (his body, if it was left: the annex's LoadStaff)
    public override string Describe() => $"call {_call:0.0} live {_live:0} said {_said} lost {_lost} down {_down:0} man {(_man == null ? "gone" : $"{L(_man.GlobalPosition):0.0} {_manT:0.0}")} door {_inner.Open} kill {Player.KillTimer:0} line \"{_talk.LastOrDefault()}\"";

    int _tst;
    public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 145 {arg}: {s}"); _tst++; if (_tst == 1 && arg != "npc") Player.Teleport(W(Case + new Vector3(0, 0.7f, -1.25f)), Mathf.DegToRad(RootYawDeg + 180)); void Pick() { P(A.PressAt(W(Case + new Vector3(0, 1.1f, 0)))); A.Ui.CloseDialog(); if (!Watched(Player.GlobalPosition, null, Player)) Take(Player); else { _by = Player; _call = 0; _talk = Clue(); _said++; } }
        switch (arg)
        {
            case "live": if (_tst == 2) { _live = 60; Pick(); } if (_tst % 8 == 0) P(Describe()); break;
            case "alone": if (_tst == 2) { _live = 0; Pick(); } if (_tst is 5 or 20) P(Describe()); break;
            case "cut": if (_tst == 2) { _live = 60; Pick(); } if (_tst == 6) _live = 0; if (_tst is 5 or 8) P(Describe()); break;
            case "npc": if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.7f, -4)), 0); _npcT = 1; } if (_tst % 8 == 0) P(Describe()); break;
            case "clues": if (_tst < 14) P(Clue()[1]); break;
        }
    }

    const string DocText = @"Item #: SCP-145

Object Class: Euclid

Special Containment Procedures: SCP-145 stays in its room, in a clear box half a metre on a side, unless it's being studied. The room is soundproofed and locked. Nobody may touch it unless somebody else is there and watching the whole time.

Staff who show signs of distress are to be taken out at once, and seen by a doctor.

Description: SCP-145 is a cordless telephone of 2002, on its base. The sockets have been filled with glue and the power input gouged out. All the labels are gone. It rings all the time, on or off the base.

When it's answered, a voice speaks, often a woman's. It isn't the same voice every time. It is always very frightened. The callers appear to be real, and conscious. No call has been traced.

In every case where somebody has answered without being watched, that person has vanished. On film they're there in one frame, and not in the next. The phone falls to the floor.

On later calls, the technicians have recognised them.

Note: they know things about this site that they've no way of knowing. So far, everything they've told us has been true.";
    const string Transcripts = @"TRANSCRIPTS (extracts)

CALL 14
VOICE: Is somebody looking at you?
TECH: Yes, there are three of us.
VOICE: Good. Good. Tell them not to blink.

CALL 31
VOICE: There's a man with a gun outside your door. He's all right. He's only bored.
(Checked. There was.)

CALL 32
TECH: Where are you?
VOICE: There's a ringing. It's always just stopped.

CALL 40
VOICE: Hello? It's Seven-Oh-Nine. From this morning. Did you see where I went?

    We don't ask them what it's like there. That was agreed after call 40. They tell us what they can see of HERE. It seems to help them.

    Red button by the monitor = camera live, about a minute. It counts as somebody. We don't know who's at the other end of it either.";
}
