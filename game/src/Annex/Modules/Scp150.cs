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
/// SCP-150 "Ship of Theseus" (The Raven, A Random Day, Decibelles). User-approved card 2026-12-22. HCZ Level 3. Small shelled parasites that
/// take a body over a piece at a time, and improve it: an arm of shell (stronger, steadier), then legs (faster), then nothing much gets
/// through. The hands start doing things of their own, medicine stops working, the cough carries it, guards shoot. At the end of it somebody
/// walks away who feels like themselves. A mask keeps them out, fire kills them, SCP-500 and SCP-006 stop it (what's changed stays changed).
/// No surgery and no wounds shown.
/// </summary>
public sealed partial class Scp150 : AnnexModule
{
    public override string Number => "150";
    public override string Title => "Ship of Theseus";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 9.4f;
    public override float Depth => 11.6f;
    public override int EntranceKey => 3;   // the approved card: Level 3 (the article: medical staff, Level 3 biosafety)

    const float H = 3f, Z1 = 5.4f, X1 = 1.2f; static readonly float[] Stages = { 120, 240, 360, 540 }; const float NpcTurn = 260; static readonly Vector3 Oven = new(3.2f, 0, 10.95f), Broken = new(-4.0f, 0.855f, 2.2f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    sealed class Louse { public Node3D N = null!; public bool On; public Vector3 At; public float Yaw, T; }
    readonly List<Louse> _lice = new(); readonly Dictionary<ulong, float> _npc = new(); float _t, _oven, _look; int _tape = -1; float _tapeT; Node3D _fire = null!, _rl = null!, _rr = null!; OmniLight3D _ovenL = null!; bool _out;
    // each player's own
    float _st = -1, _own; int _shell, _stage; bool _armOn; float _armT;
    public override string[] Afflictions => new[] { "_st", "_shell" };
    public override string[] PerPlayer => new[] { "_st", "_own", "_shell", "_stage", "_armOn", "_armT" };
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-3.42f, -0.3f, 2.16f), new Vector3(-4.0f, 0.87f, 2.06f));
    public override float? PhotoFov => 30;
    public override IEnumerable<Vector3>? LooseBodies => _out ? _lice.Where(l => l.On).Select(l => l.At) : null;

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("concretewall.jpg", new Color(0.9f, 0.95f, 0.95f)); var tile = AnnexKit.Mat("whitewall.jpg", new Color(0.76f, 0.83f, 0.81f)); Shell(AnnexKit.Mat("concretefloor.jpg", new Color(0.82f, 0.86f, 0.86f)), tile, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, tile, new AnnexKit.Hole(hw - 0.9f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(0.55f, 1.9f, 1.0f, 2.2f, true)); Door(new Vector3(-0.9f, 0, Z1), 0, 3); Partition(new Vector3(X1, 0, 0), new Vector3(X1, 0, Z1), H, wall, new AnnexKit.Hole(0.5f, 1.45f, 0.4f, 2.5f, true), new AnnexKit.Hole(3.15f, 1.9f, 0.4f, 2.5f, true)); Partition(new Vector3(X1, 0, 2.75f), new Vector3(hw, 0, 2.75f), H, wall); Partition(new Vector3(X1, 0, Z1 + WallT), new Vector3(X1, 0, Depth), H, tile, new AnnexKit.Hole(0.9f - WallT, 1.5f, 0, 2.3f));
        foreach (var (x, z) in new[] { (-1.6f, 1.5f), (-1.6f, 4.0f), (3.0f, 1.4f), (3.0f, 4.1f), (3.1f, 7.6f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.9f, 0.97f, 1f), z > 7 ? 2.6f : x > 0 ? 1.7f : 2.1f, 6.5f); Kit.Light(new Vector3(-1.9f, 2.0f, 8.4f), new Color(1f, 0.98f, 0.92f), 2.2f, 5.5f, true, false);
        // two cells for one patient each: one empty, one not
        foreach (float z in new[] { 1.45f, 4.15f }) Model("cot150", new Vector3(hw - 0.5f, 0, z), 0, true); { var g = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210); g.Position = new Vector3(2.3f, 0, 4.1f); g.RotationDegrees = new Vector3(0, -90, 0); Root.AddChild(g); Kit.Collider(new Vector3(2.3f, 0.9f, 4.1f), new Vector3(0.4f, 1.8f, 0.4f)); } ClickBox(new Vector3(X1, 1.4f, 4.1f), new Vector3(0.12f, 0.5f, 0.8f), 1.9f, () => { _look = 3; Say(new[] { "He says he feels like himself. He says it before you've asked.", "He taps on the glass. It's the wrong sort of tapping: it sounds like a spoon.", "\"They ask me my mother's name,\" he says. \"I know my mother's name. I don't see what that proves.\"", "He's standing exactly where he was. The bed hasn't been slept in." }[Rng.Next(4)], 5); });
        WallMount(Kit.Plate("PATIENT 3 (FORMERLY PATIENT 3)", new Vector3(X1 - WallT / 2 - 0.004f, 2.68f, 4.1f), -90, 1.0f, AnnexPlates.Style.Steel), "150 patient"); WallMount(Kit.Plate("PATIENT 4\nDISCHARGED", new Vector3(X1 - WallT / 2 - 0.004f, 2.68f, 1.3f), -90, 0.7f, AnnexPlates.Style.Steel), "150 patient 4");
        // the flasks
        Model("bench144", new Vector3(-hw + 0.45f, 0, 2.3f), -90, true); for (int i = 0; i < 5; i++) if (i != 1) { var f = new Vector3(-hw + (i % 2 == 0 ? 0.36f : 0.52f), 0.852f, 1.75f + i * 0.28f); Model("flask150", f, i * 40); var l = Model("louse150", f + new Vector3(0, 0.006f, 0), i * 70); l.Scale = Vector3.One * 0.62f; } Model("flaskbroken150", new Vector3(-hw + 0.62f, 0.852f, 2.12f), 30); Model("desk", new Vector3(-hw + 0.55f, 0, 4.2f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 4.2f), 92, 1f, true); Turn(Doc("Document SCP-150", DocText, new Vector3(-hw + 0.6f, 0.79f, 4.6f)), 86); CamFeed(new Vector3(hw - 0.4f, H + CamFlush, Depth - 0.5f), 45, 26, 0, new Vector3(-hw + 0.4f, 0.78f, 3.85f), 90); Turn(Item("Gas Mask", "gasmask", new Vector3(-hw + 0.45f, 0.86f, 2.98f)), 90);
        WallMount(Kit.Plate("MASK ON. SLEEVES DOWN.\nCOUNT YOUR FINGERS ON THE WAY OUT.", new Vector3(-2.65f, 1.75f, WallT + 0.004f), 0, 0.95f, AnnexPlates.Style.Caution), "150 mask"); WallMount(Kit.Plate("FIRE KILLS THEM", new Vector3(3.2f, 2.45f, Z1 + WallT / 2 + 0.004f), 0, 0.8f, AnnexPlates.Style.Danger), "150 fire");
        // the theatre and the furnace
        Model("sink103", new Vector3(-hw + 0.001f, 0, 9.7f), -90); Model("bin125", new Vector3(0.62f, 0, Depth - 0.4f), 0, true); foreach (float z in new[] { 8.7f, 9.4f }) Model("drum135", new Vector3(hw - 0.42f, 0, z), 90 + z * 20, true); Model("mop116", new Vector3(1.75f, 0, Depth - 0.45f), 0, true);
        Model("optable150", new Vector3(-1.9f, 0, 8.4f), 0, true); NoShadow(Model("oplamp150", new Vector3(-2.45f, H, 8.2f), 0)); Model("trolley150", new Vector3(-3.3f, 0, 8.1f), -80, true); Model("cabinet151", new Vector3(-3.4f, 0, Depth - 0.24f), 0, true); Model("desk", new Vector3(-0.6f, 0, Depth - 0.45f), 0, true); var dk = Model("deck150", new Vector3(-0.75f, 0.782f, Depth - 0.42f), 0); _rl = (Node3D)dk.FindChild("ReelL", true, false)!; _rr = (Node3D)dk.FindChild("ReelR", true, false)!; ClickBox(new Vector3(-0.75f, 0.88f, Depth - 0.5f), new Vector3(0.22f, 0.1f, 0.18f), 2f, PlayTape); Turn(Doc("Label, Tape 150-7", Label, new Vector3(-0.2f, 0.79f, Depth - 0.55f)), 5);
        var ov = Model("incin150", Oven, 0, true); _fire = (Node3D)ov.FindChild("Fire", true, false)!; _fire.Visible = false; _ovenL = Kit.Light(Oven + new Vector3(-0.1f, 0.85f, -0.8f), new Color(1f, 0.45f, 0.15f), 0, 4, false, false); ClickBox(Oven + new Vector3(0.2f, 1.0f, -0.5f), new Vector3(0.4f, 0.4f, 0.08f), 2f, () => { if (_oven > 0) { Say("It's burning already. Something small ticks against the inside of the door.", 4); return; } _oven = 30; Sound("SFX\\Interact\\Button.ogg", Oven + Vector3.Up, 5); Sound("SFX\\General\\Hiss.ogg", Oven + Vector3.Up, 8); Say("The gas catches with a thump. It's warm. They like warm.", 5); });
        for (int i = 0; i < 6; i++) { var n = Model("louse150", Broken, 0); n.Visible = false; _lice.Add(new Louse { N = n, T = i }); }
        AnnexEffects.CuredAll += () => { if (_st < 0 && _shell == 0) return; bool arm = _shell > 0; _st = -1; _shell = _stage = 0; Player.Shell150 = 0; Player.NoMedicine = false; Say(arm ? "The shell splits along the forearm and drops off in one piece, like a sleeve. Your own arm is underneath, pink and rather surprised." : "You cough up something with a great many legs. It isn't moving.", 7); }; AnnexEffects.Contagions.Add(new AnnexEffects.Infection("150", new Color(0.55f, 0.36f, 0.2f), () => _st < 0 ? 0 : _shell >= 2 ? 1 : 0.35f, () => _st < 0 ? 0 : Mathf.Clamp(_st / Stages[3], 0, 1))); AnnexEffects.Debuffs.Add(() => _st < 60 && _shell == 0 ? null : ("shell", _shell >= 3 ? "Not much left" : _shell == 2 ? "Arm and legs" : _shell == 1 ? "Shell arm" : "Something under the skin", _shell >= 2, _st < 0 ? -1 : _st / Stages[3]));
        SetLice(3); if (Annex.PhotoMode) Model("louse150", new Vector3(-3.98f, 0.857f, 2.04f), -62);   // (one of them, on the bench: that is what the label is about)
    }
    void SetLice(int n) { for (int i = 0; i < _lice.Count; i++) { var l = _lice[i]; l.On = i < n; l.At = W(new Vector3(-Width / 2 + 1.0f + i * 0.3f, 0, 1.5f + i * 1.1f)); l.At.Y = Root.GlobalPosition.Y; l.N.Visible = l.On; l.N.GlobalPosition = l.At; } }
    static bool Bare(PlayerController p) => p.WearingHazmat == 0 && (p.WearingGasMask == 0 || p.Bloodloss > 0 || p.Injuries > 1);

    static readonly string[] TapeLines =
    {
        "DR. SUN: \"Tape seven. Theatre four. Both patients are under. D-13732 has it to the neck. D-016002 hasn't got it at all.\"", "DR. ROBIN: \"So the idea is that the one that isn't ill has the ill one's body.\"", "DR. SUN: \"The idea is to find out which of them minds.\"", "(Nine hours have been removed from this tape.)",
        "DR. HARLOW: \"He's awake. Sir? Can you tell me who you are?\"", "PATIENT: \"I'm fine. I feel like myself.\"", "DR. HARLOW: \"Yes, but who is that?\"", "(A long pause. A tapping, like a spoon on a table.)", "PATIENT: \"What an odd question.\"", "DR. ROBIN: \"The other one said that. Word for word. An hour ago.\"", "DR. SUN: \"Switch it off, please.\"",
    };
    void PlayTape() { if (_tape >= 0) { _tape = -1; Sound("SFX\\Interact\\Button.ogg", new Vector3(-0.75f, 0.9f, Depth - 0.5f), 5); return; } _tape = 0; _tapeT = 1.2f; Sound("SFX\\Interact\\Button.ogg", new Vector3(-0.75f, 0.9f, Depth - 0.5f), 5); }

    // ---------------------------------------------------------------- the parasite

    void Infect(PlayerController p, string by) { using var f = Players.FocusOn(p); if (_st >= 0) return; _st = 0; _stage = _shell; _own = 30; if (Log) GD.Print($"[150] player {p.Slot} infected ({by})"); Say(by == "cough" ? "They cough. Something lands on your lip, and has gone in before you can shut your mouth." : "Something the length of your finger goes up your sleeve. You slap at it. It isn't there any more.", 6); }
    void Crawl(Louse l, float dt)
    {
        l.T += dt; if (_oven > 0 && L(l.At).DistanceTo(Oven) < 14 && InsideLocal(L(l.At))) { var g = L(l.At).Z < Z1 + 0.4f && L(l.At).X < X1 ? new Vector3(-0.9f, 0, L(l.At).Z < Z1 - 0.5f ? Z1 - 0.3f : Z1 + 0.6f) : L(l.At).X < X1 ? new Vector3(X1 + 0.6f, 0, Z1 + 1.65f) : Oven + new Vector3(-0.1f, 0, -0.6f); Step(l, W(g), 0.8f * dt); if (L(l.At).DistanceTo(Oven + new Vector3(-0.1f, 0, -0.6f)) < 0.25f) { l.On = false; l.N.Visible = false; Sound("SFX\\General\\Hiss.ogg", Oven + Vector3.Up, 5, 0.4f); if (Log) GD.Print("[150] one burnt"); if (_lice.All(x => !x.On)) SayNear(W(Oven + Vector3.Up), "The ticking behind the furnace door stops.", 4, 6); } return; }
        if (AnnexFires.Near(l.At, 0.6f) != null) { l.On = false; l.N.Visible = false; return; } var q = AnnexWorld.Nearest(A, l.At + Vector3.Up * 0.3f, 7, p => p.Npc is { } h ? !_npc.ContainsKey(h.GetInstanceId()) && ScpAttack.NumberOf(h) == null : Players.All.FirstOrDefault(x => x.GlobalPosition.DistanceTo(p.At) < 0.5f) is { } pc && Bare(pc)); if (q is not { } v) return;
        float d = new Vector2(v.At.X - l.At.X, v.At.Z - l.At.Z).Length(); if ((int)(l.T * 1.3f) % 3 != 0) Step(l, v.At with { Y = l.At.Y }, 0.62f * dt); if (d > 0.34f) return;
        if (v.Npc is { } n) { _npc[n.GetInstanceId()] = 0; if (Log) GD.Print($"[150] {n.DisplayName} infected"); } else if (Players.All.FirstOrDefault(x => x.GlobalPosition.DistanceTo(v.At) < 0.5f) is { } p2) Infect(p2, "crawl"); l.On = false; l.N.Visible = false;
    }
    void Step(Louse l, Vector3 to, float dist) { to.Y = l.At.Y; if (l.At.DistanceTo(to) < 0.02f) return; var o = L(l.At); bool under = InsideLocal(o, 0.6f) && (Mathf.Abs(o.X + 0.9f) < 0.5f && Mathf.Abs(o.Z - Z1) < 0.45f || Mathf.Abs(o.X) < 0.5f && Mathf.Abs(o.Z) < 0.45f);   // (flat enough to go under a door)
        var n = under ? l.At + (to - l.At).Normalized() * dist : AnnexWorld.Step(A, l.At + Vector3.Up * 0.1f, to + Vector3.Up * 0.1f, dist, 0.1f, 0.08f); l.Yaw = YawToward(l.At, to); l.At = new Vector3(n.X, AnnexWorld.Floor(A, n), n.Z); l.N.GlobalPosition = l.At; l.N.GlobalRotationDegrees = new Vector3(0, l.Yaw + Mathf.Sin(l.T * 21) * 5, 0); }
    void Cough(Node3D who, Vector3 at) { Sfx.Play3D(who, AnnexMesh.AssetPath($"cough149_{Rng.Next(3)}.wav"), 14, 0.9f); foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && h != who && !h.IsDead && !h.Vanished && ScpAttack.NumberOf(h) == null && h.GlobalPosition.DistanceTo(at) < 1.8f && !_npc.ContainsKey(h.GetInstanceId()) && Rng.Next(3) == 0) _npc[h.GetInstanceId()] = 0; foreach (var p in Players.All) if (p != who && p.KillTimer >= 0 && Bare(p) && p.GlobalPosition.DistanceTo(at) < 1.8f && Rng.Next(3) == 0) Infect(p, "cough"); }

    public override bool CanBreach => !_out;
    public override bool ForceBreach() { if (_out) return false; _out = true; SetLice(6); var d = Entrance; if (d != null) d.Open = true; int i = 0; foreach (var l in _lice) { l.At = W(new Vector3(-0.6f + 0.25f * i++, 0, -1.4f)); l.At.Y = AnnexWorld.Floor(A, l.At + Vector3.Up); l.N.GlobalPosition = l.At; } SayNear(W(new Vector3(0, 1, 0)), "A row of small brown things comes out from under the door, keeping to the wall.", 6, 9); return true; }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (_tape >= 0) { _rl.RotateY(dt * 2.2f); _rr.RotateY(dt * 2.2f); } if (Annex.PhotoMode) { foreach (var l in _lice) l.N.Visible = false; return; }
        if (_oven > 0) { _oven -= dt; _fire.Visible = _oven > 0; _ovenL.LightEnergy = _oven > 0 ? 1.8f + 0.5f * Mathf.Sin(_t * 17) + 0.3f * Mathf.Sin(_t * 41) : 0; } foreach (var l in _lice) if (l.On && !_evHid) Crawl(l, dt); if (_tape >= 0 && (_tapeT -= dt) < 0) { if (_tape >= TapeLines.Length) _tape = -1; else { SayNear(W(new Vector3(-0.75f, 1, Depth - 0.5f)), TapeLines[_tape], 6, 6); Sound(AnnexMesh.AssetPath("whisper146_1.wav"), new Vector3(-0.75f, 1, Depth - 0.5f), 4, 0.15f); _tape++; _tapeT = 6.5f; } }
        foreach (var id in _npc.Keys.ToList())
        {
            if (GodotObject.InstanceFromId(id) is not NpcHuman h || !GodotObject.IsInstanceValid(h) || h.IsDead || h.Vanished) { _npc.Remove(id); continue; } float w = _npc[id], v = _npc[id] = w + dt; if (w < 60 && v >= 60) { h.SpeedScale = 1.2f; h.DamageHook ??= (dmg, _, _) => _npc.GetValueOrDefault(id) > 120 && Rng.NextDouble() < 0.7; SayNear(h, $"{h.Described} flexes one hand, over and over, and looks pleased with it.", 4, 6); } if ((int)(v / 23) != (int)(w / 23)) Cough(h, h.GlobalPosition);
            if (v >= NpcTurn) { h.Fearless = true; if (!Players.All.Any(p => p.GlobalPosition.DistanceTo(h.GlobalPosition) < 16 && AnnexWorld.Clear(A, p.GlobalPosition + Vector3.Up * 0.3f, h.GlobalPosition + Vector3.Up * 0.5f))) { _npc.Remove(id); if (Log) GD.Print($"[150] {h.DisplayName} has walked off"); h.Vanish(); } else if (w < NpcTurn) SayNear(h, "\"I feel fine,\" they say, to nobody. \"I feel like myself.\" They start walking.", 5, 7); }
        }
    }

    // ---------------------------------------------------------------- the player

    /// <summary>A bullet on somebody who is mostly shell: true when it didn't matter.</summary>
    public static bool Deflects(PlayerController p) => p.Shell150 >= 3 && Rng.NextDouble() < 0.8;
    // the arm itself is ShellArmView, on the player's own machine: told at every change, and now and then in between (co-op: a joiner who came back)
    void Arm(bool on, bool look = false) { if (look || on != _armOn || on && (_armT -= 1) < 0) { _armOn = on; _armT = 140; A.Ui.ShellArm(on, look); } }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; Player.Shell150 = _shell; Player.NoMedicine = _shell >= 1; if (_st >= 0 || _shell > 0) ShellArmView.Preload(); Arm(_shell >= 1); if (Player.KillTimer < 0) { return; }
        if (_shell >= 1) Scp101.ArmLost = false; if (_shell >= 2) Player.SpeedUpOwn = Mathf.Max(Player.SpeedUpOwn, 1.22f); if (_shell >= 1) { Player.Steady = 0.35f; foreach (var d in Facility.Doors) if (d.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2.2f && d.OpenState is > 1 and < 179) d.Hurry(ft * 0.6f); }
        if (_shell >= 2 && (_look -= dt) < 0) { _look = 0.7f; foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Role == HumanRole.Guard && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 13 && AnnexWorld.Clear(A, h.GlobalPosition + Vector3.Up * 0.8f, Player.Camera.GlobalPosition)) { if (NpcHuman.PlayerHostile <= 0) SayNear(h, "GUARD: \"Its hands. Look at its HANDS.\"", 4, 13); NpcHuman.PlayerHostile = Mathf.Max(NpcHuman.PlayerHostile, 70 * 8); } }
        if (_st < 0) return; _st += dt; int sh = _st >= Stages[2] ? 3 : _st >= Stages[1] ? 2 : _st >= Stages[0] ? 1 : 0; if (_st >= 50 && _stage == 0 && _st - dt < 50) Say("There's something under the skin of your forearm. When you press on it, it goes round.", 6);
        if (sh > _shell) { if (_shell == 0) Arm(true, true); _shell = sh; _stage = sh; Sfx.Play2D(Player, AnnexMesh.AssetPath("shell150.wav"), 0.7f); Say(sh switch { 1 => "Your arm has been itching for a minute. You push the sleeve up. It's brown, and jointed, and it does everything you ask, slightly before you've asked.", 2 => "You take the stairs in your head three at a time. Your legs sound different on the floor.", _ => "You bump the door frame with your shoulder, and the door frame gives." }, 8); if (Log) GD.Print($"[150] shell stage {sh}"); }
        if ((_own -= dt) < 0) { _own = Mathf.Lerp(48, 17, _st / Stages[3]); Own(); }
        if (_st >= Stages[3]) { _st = -1; _shell = 0; Player.Shell150 = 0; Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 walked up to the checkpoint and asked to be let in. Subject knew his number, his blood group and the name of his first teacher. Subject said that he felt like himself. There was nothing left of him bigger than a tooth. We let him in.\""); }
    }
    /// <summary>The hands do something of their own: drop what they hold, press the nearest button, or the cough.</summary>
    void Own()
    {
        if (_shell == 0) { if (_st > 70) Cough(Player, Player.GlobalPosition); return; } int r = Rng.Next(3); if (Log) GD.Print($"[150] own hands: {r}");
        if (r == 0 && Inv.SelectedItem is { } it) { Inv.DropItem(it); Say("Your hand opens. You hadn't finished with that.", 4); return; } if (r == 1 && Facility.Doors.Where(d => d.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2.6f && !d.Locked && d.Data.KeyCard == 0 && d.Data.Code == "").OrderBy(d => d.GlobalPosition.DistanceTo(Player.GlobalPosition)).FirstOrDefault() is { } dr) { dr.Use(null, false); Say("Your hand presses the button. You watch it do it.", 4); return; } Cough(Player, Player.GlobalPosition); if (_shell >= 2 && Rng.Next(2) == 0) Say("You tap on the wall with one finger. Tick, tick, tick. You'd like to stop.", 4); if (Player.KillTimer >= 0) A.Ui.ShellFidget(2);
    }

    static readonly System.Globalization.CultureInfo Ci = System.Globalization.CultureInfo.InvariantCulture;
    public override void SaveLive(Dictionary<string, string> into) => into["Annex150.s"] = (_out ? "1" : "0") + ";" + string.Join("|", _lice.Select(l => l.On ? FormattableString.Invariant($"{l.At.X:0.00},{l.At.Y:0.00},{l.At.Z:0.00}") : "-"));
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex150.s", out var s) || s.Split(';') is not { Length: 2 } f) return; _out = f[0] == "1"; var p = f[1].Split('|'); for (int i = 0; i < _lice.Count && i < p.Length; i++) { var l = _lice[i]; l.On = p[i] != "-"; l.N.Visible = l.On; if (!l.On) continue; var v = p[i].Split(',').Select(x => float.Parse(x, Ci)).ToArray(); l.At = new Vector3(v[0], v[1], v[2]); l.N.GlobalPosition = l.At; } }
    public override string Describe() => $"lice {_lice.Count(l => l.On)} [{string.Join(" ", _lice.Where(l => l.On).Select(l => L(l.At).ToString("0.0")))}] st {_st:0} shell {_shell} arm {ShellArmView.Shown} {ShellArmView.State} oven {_oven:0} npc {string.Join(",", _npc.Values.Select(v => v.ToString("0")))} speed {Player.SpeedMult:0.00} injuries {Player.Injuries:0.0} kill {Player.KillTimer:0}";

    int _tst; NpcHuman? _tn; List<DoorNode> _doors = new(); readonly Dictionary<int, float> _full = new(); public override int StepTest => 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 150 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "crawl": if (_tst == 1) Go(new Vector3(-2.2f, 0, 3)); if (_tst % 5 == 0) P(Describe() + $" | {Messages.Text}"); break;
            case "mask": if (_tst == 1) { Go(new Vector3(-2.2f, 0, 3)); Player.WearingGasMask = 1; } if (_tst % 10 == 0) P(Describe()); break;
            case "stages": if (_tst == 1) { SetLice(0); Go(new Vector3(-1.4f, 0, 3)); Infect(Player, "test"); } if (_tst == 3) _st = 119; if (_tst == 6) { _own = 0; _st = 239; } if (_tst == 10) _st = 359; if (_tst == 13) { int k = 0; for (int i = 0; i < 100; i++) if (Deflects(Player)) k++; float b = Player.Injuries; Player.Shot(1, false, "shot"); P($"deflects {k}/100, one shot +{Player.Injuries - b:0.00}"); } if (_tst == 16) AnnexEffects.CureAll(Player); if (_tst == 19) P("after the cure " + Describe()); if (_tst == 20) { Infect(Player, "test"); _st = 539; } if (_tst % 3 == 0) P(Describe() + $" | {Messages.Text}"); break;
            case "doors":   // every door here opened by a plain hand and then by the shell arm: the leaves must go as far
                if (_tst == 1) { SetLice(0); _doors = Facility.Doors.Where(d => GodotObject.IsInstanceValid(d) && d.Data.Kind is 0 or 2 && Facility.InAnnex?.Invoke(d.GlobalPosition) == true).ToList(); }
                for (int k = (_tst - 1) / 2 * 4, e = k + 4; k < e && k < _doors.Count; k++) { var d = _doors[k]; if (_tst % 2 == 1) { d.SnapClosed(); d.SnapOpen(); _full[k] = d.Travel; d.SnapClosed(); for (int i = 0; i < 100; i++) { d.Open = true; if (d.OpenState <= 0) d.OpenState = 0.01f; d.Hurry(1); d.Hurry(0.6f); } } else P($"door {k} at {A.Modules.Find(m => m.InsideLocal(m.L(d.GlobalPosition), 0.4f))?.Number ?? "-"}: plain {_full[k]:0.000} helped {d.Travel:0.000} {(Mathf.Abs(_full[k] - d.Travel) > 0.02f ? "SHORT" : "ok")}"); }
                break;
            case "shell": if (_tst == 1) { SetLice(0); Go(new Vector3(-1.4f, 0, 3)); Infect(Player, "test"); } if (_tst == 4) _st = 119.9f; if (_tst == 16) Go(new Vector3(-1.75f, 0, 4.75f)); if (_tst % 4 == 0) P(Describe()); break;   // (to look at)
            case "oven": if (_tst == 1) { Go(Oven + new Vector3(0.3f, 0, -1.6f)); Player.WearingGasMask = 1; } if (_tst == 3) P(A.PressAt(W(Oven + new Vector3(0.2f, 1.0f, -0.5f)))); if (_tst % 5 == 0) P(Describe()); break;
            case "npc": if (_tst == 1) { SetLice(0); Go(new Vector3(-2.2f, 0, 3)); Player.WearingGasMask = 1; _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-1.2f, 0, 4), 0, "D-1500"); _tn.State = 99; _npc[_tn.GetInstanceId()] = 58; } if (_tst == 6) _npc[_tn!.GetInstanceId()] = 150; if (_tst == 8) { float b = _tn!.Health; for (int i = 0; i < 10; i++) _tn.TakeBullet(5, false); P($"ten rounds of 5: {b:0} to {_tn.Health:0}"); } if (_tst == 10) { _npc[_tn!.GetInstanceId()] = NpcTurn - 1; } if (_tst == 14) Go(new Vector3(0, 0, -30)); if (_tst % 6 == 0) P(Describe() + $" vanished {_tn!.Vanished}"); break;
            case "tape": if (_tst == 1) Go(new Vector3(-0.75f, 0, Depth - 1.6f)); if (_tst == 3) P(A.PressAt(W(new Vector3(-0.75f, 0.88f, Depth - 0.5f)))); if (_tst is 8 or 20 or 29) P($"line {_tape}: {Messages.Text}"); break;
        }
    }

    const string DocText = @"Item #: SCP-150

Object Class: Keter

Special Containment Procedures: Specimens of SCP-150 are kept in vacuum flasks. Patients are kept singly, behind glass, on Level 3 biosafety terms. Staff wear a mask at all times and keep their sleeves down. Anything that has been in the room with a specimen is burnt.

Description: SCP-150 is a parasite, something like the louse that lives in the mouths of fish and serves there as a tongue.

It goes in by the mouth, or by any cut. It settles in a hand or a foot, and eats what's there, and becomes what's there. It's rather better at being a hand than the hand was. It breeds, and the young move along to the next piece.

There's no pain. Patients report feeling well. They're stronger. They're quicker. Quite soon they can't be hurt in any of the ordinary ways.

They go on answering to their names. They remember their childhoods. There's a point after which there's nothing left of the patient at all, and nobody, including the patient, can say when it was.

Question for the ethics board: at which point do we stop calling it treatment?

Answer from the ethics board: we would like to see that tape again.";

    const string Label = @"(a label, half off the box)

TAPE 150-7

D-13732 / D-016002
Theatre 4
Sun, Robin, Harlow

WHOSE HEAD IS WHOSE - see reverse

(reverse:)

we didn't write it down

we really thought we'd be able to tell";
}
