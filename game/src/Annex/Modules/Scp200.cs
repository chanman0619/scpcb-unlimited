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
/// SCP-200 "Chrysalis". User-approved card 2026-12-22. A dim warm room with a queen bed and a man-long cocoon of brown silk on it, looked after from
/// behind a window: a mister, warmth, and quiet. Left alone long enough (about fifteen minutes) it opens, and what comes out was a man: a butterfly put together out of one (Sculpt200; user 2026-12-31: "a butterfly/sort of necromorph man"). It
/// hunts round its zone, and looking at it is what frightens: the longer it's looked at the worse, and the better it knows who is looking.
/// It's a grown man of no particular face, nothing of the article's boy; the cocoon can't be harmed, and nor can it (no attack unless the user says so).
/// </summary>
public sealed partial class Scp200 : AnnexModule
{
    public override string Number => "200";
    public override string Title => "Chrysalis";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 12f;
    public override int EntranceKey => 2;

    const float H = 3.0f, Z1 = 4.0f, Lasts = 900, Reach = 1.5f; static readonly Vector3 Bed = new(-0.6f, 0, 8.4f), Top = Bed + new Vector3(0, 0.53f, -0.05f), Desk = new(-2.9f, 0, 3.45f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    enum St { Cocoon, Hatching, Roam, Stalk, Charge, Strike, Back, Born, Feed }
    St _st; Node3D _cocoon = null!, _husk = null!, _shell = null!, _n = null!, _pose = null!; Sculpt200.Rig _rig = null!; DoorNode _inner = null!; CpuParticles3D _mist = null!; OmniLight3D _warmLamp = null!; AudioStreamPlayer3D? _wings; Heard? _hh; readonly AnnexWorld.Walker _w = new() { Sidestep = true, Lifts = true, Buttons = true };
    float _wet = 1, _warm = 1, _s, _t, _think, _twitch = 9, _click = 4, _mistFor, _open, _low, _lowTo, _at0, _voice = 6, _openTo, _wound, _cool, _yaw; bool _out, _ev, _drink; Sculpt200.Act _act; Vector3 _meal; Vector3 _at, _goal, _was; NpcHuman? _npc; PlayerController? _pc; Label3D? _screen; int _stepN, _said;
    /// <summary>How long this player has been looking, in seconds, falling off when they don't: what scares them, and what brings it.</summary>
    float _seen, _beat; public override string[] PerPlayer => new[] { "_seen", "_beat" }; readonly Dictionary<int, float> _look = new();
    public override (Vector3 eye, Vector3 at) Photo => (Top + new Vector3(1.4f, -0.6f, -1.05f), Top + new Vector3(0, 0.27f, -0.1f)); public override float? PhotoFov => 58;
    float Care => Mathf.Min(_wet, _warm);

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("white.jpg", new Color(0.62f, 0.55f, 0.47f)); var paper = AnnexKit.Mat("white.jpg", new Color(0.78f, 0.79f, 0.77f)); var steel = AnnexMesh.Solid(new Color(0.45f, 0.47f, 0.48f), 0.5f, 0.5f); var wood = AnnexKit.Mat("wood.jpg", new Color(0.5f, 0.37f, 0.27f)); var linen = AnnexMesh.Solid(new Color(0.52f, 0.47f, 0.38f), 1f); var copper = AnnexMesh.Solid(new Color(0.5f, 0.28f, 0.16f), 0.45f, 0.6f);
        Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.72f, 0.69f, 0.63f)), paper, AnnexKit.Mat("concrete.jpg", new Color(0.7f, 0.69f, 0.67f)), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, paper, new AnnexKit.Hole(hw + 2.9f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 3.4f, 3.6f, 0.95f, 2.45f, true)); _inner = Door(new Vector3(2.9f, 0, Z1), 0, 2);
        Kit.Light(new Vector3(0, H - 0.15f, 1.9f), new Color(0.96f, 0.96f, 0.93f), 3.4f, 9f);
        // its own room: two lamps turned low, and the warm one over the bed
        foreach (var (x, z) in new[] { (-2.9f, 10.3f), (2.6f, 7.2f) }) Kit.Light(new Vector3(x, H - 0.15f, z), new Color(1f, 0.74f, 0.5f), 1.7f, 7f); _warmLamp = new OmniLight3D { Position = Top + new Vector3(0, 1.5f, 0.2f), LightColor = new Color(1f, 0.55f, 0.27f), LightEnergy = 1.5f, OmniRange = 4.6f, ShadowEnabled = false }; Root.AddChild(_warmLamp);
        AnnexMesh.Cyl(Root, Top + new Vector3(0, 2.2f, 0.2f), 0.015f, 0.55f, steel, null, 10); AnnexMesh.Cyl(Root, Top + new Vector3(0, 1.88f, 0.2f), 0.17f, 0.1f, copper, null, 26); AnnexMesh.Ball(Root, Top + new Vector3(0, 1.83f, 0.2f), 0.09f, new StandardMaterial3D { AlbedoColor = new Color(1, 0.5f, 0.2f), EmissionEnabled = true, Emission = new Color(1, 0.36f, 0.1f), EmissionEnergyMultiplier = 1.6f });
        // paper on the walls to the height of a picture rail, a skirting, a rug: somebody tried
        Kit.Box(new Vector3(-hw + 0.012f, 1.265f, (Z1 + Depth) / 2 + WallT / 4), new Vector3(0.024f, 2.27f, Depth - Z1 - WallT / 2 - 0.03f), wall, 1f, false); Kit.Box(new Vector3(hw - 0.012f, 1.265f, (Z1 + Depth) / 2 + WallT / 4), new Vector3(0.024f, 2.27f, Depth - Z1 - WallT / 2 - 0.03f), wall, 1f, false); Kit.Box(new Vector3(0, 1.265f, Depth - 0.012f), new Vector3(Width - 0.05f, 2.27f, 0.024f), wall, 1f, false);
        foreach (float y in new[] { 2.43f }) { float d = 0.05f; foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (hw - 0.022f), y, (Z1 + Depth) / 2 + WallT / 4), new Vector3(0.044f, d, Depth - Z1 - WallT / 2 - 0.05f), wood, 1f, false); Kit.Box(new Vector3(0, y, Depth - 0.022f), new Vector3(Width - 0.09f, d, 0.044f), wood, 1f, false); }
        Kit.Box(Bed + new Vector3(0, 0.006f, -0.3f), new Vector3(3.1f, 0.012f, 2.9f), AnnexMesh.Solid(new Color(0.27f, 0.13f, 0.1f), 1f), 1f, false); Kit.Box(Bed + new Vector3(0, 0.0085f, -0.3f), new Vector3(2.8f, 0.013f, 2.6f), AnnexMesh.Solid(new Color(0.42f, 0.31f, 0.2f), 1f), 1f, false);
        Model("bed200", Bed, 0); Kit.Collider(Bed + new Vector3(0, 0.32f, 0), new Vector3(1.75f, 0.64f, 2.06f)); _cocoon = Model("cocoon200", Top, 0); _husk = Model("husk200", Top, 0); _husk.Visible = false; _torn = new Sculpt200.Torn(_husk); _torn.Open(99); _shell = (Node3D)_cocoon.FindChild("Shell", true, false)!; _sleeper = (Node3D)_shell.FindChild("Sleeper", true, false); _sleepHead = (Node3D)_sleeper.FindChild("Head", true, false); foreach (var q in new[] { _shell, _sleeper, _sleepHead }) q.SetMeta(AnnexRoomSync.OwnAnim, true); _silk = new[] { "Silk", "SilkFar" }.Select(n => (ShaderMaterial)((MeshInstance3D)_shell.FindChild(n, true, false)).MaterialOverride).ToArray(); ClickBox(Top + new Vector3(0, 0.3f, 0), new Vector3(0.4f, 0.3f, 0.9f), 1.9f, Touch);
        // the mister over it, its pipe and its tank
        Model("mister200", Bed + new Vector3(0, H - 0.34f, -0.35f), 0); AnnexMesh.Tube(Root, new[] { Bed + new Vector3(-1.4f, H - 0.34f, -0.35f), new Vector3(-hw + 0.3f, H - 0.34f, Bed.Z - 0.35f), new Vector3(-hw + 0.22f, H - 0.44f, Bed.Z - 0.35f), new Vector3(-hw + 0.22f, 1.3f, Bed.Z - 0.35f) }, _ => 0.018f, copper, 40, 12);
        AnnexMesh.Cyl(Root, new Vector3(-hw + 0.27f, 0.68f, Bed.Z - 0.35f), 0.2f, 1.2f, steel, null, 30); foreach (float y in new[] { 0.2f, 1.16f }) AnnexMesh.Cyl(Root, new Vector3(-hw + 0.27f, y, Bed.Z - 0.35f), 0.208f, 0.04f, copper, null, 30); Kit.Collider(new Vector3(-hw + 0.27f, 0.65f, Bed.Z - 0.35f), new Vector3(0.42f, 1.3f, 0.42f));
        _mist = AnnexFx.Steam(Root, Bed + new Vector3(0, H - 0.6f, -0.35f), new Vector3(1.3f, 0.05f, 0.5f), 46, 0.16f); _mist.Gravity = new Vector3(0, -0.7f, 0); _mist.Direction = Vector3.Down; _mist.Emitting = _mist.Visible = false;
        // what a bedroom has: two tables, a lamp that isn't lit, a chair turned to the bed, a wardrobe, a curtain rail with no window behind it
        foreach (int s in new[] { -1, 1 }) { var t = Bed + new Vector3(s * 1.28f, 0, 0.78f); Kit.Box(t + new Vector3(0, 0.27f, 0), new Vector3(0.44f, 0.5f, 0.4f), wood, 1f, true); Kit.Box(t + new Vector3(0, 0.535f, 0), new Vector3(0.5f, 0.03f, 0.46f), wood, 1f, false); foreach (float y in new[] { 0.18f, 0.38f }) { Kit.Box(t + new Vector3(0, y, -0.206f), new Vector3(0.38f, 0.16f, 0.014f), wood, 1f, false); AnnexMesh.Ball(Root, t + new Vector3(0, y, -0.225f), 0.014f, copper); } }
        var lamp = Bed + new Vector3(1.28f, 0.55f, 0.82f); AnnexMesh.Cyl(Root, lamp + new Vector3(0, 0.012f, 0), 0.075f, 0.024f, copper, null, 24); AnnexMesh.Cyl(Root, lamp + new Vector3(0, 0.15f, 0), 0.012f, 0.28f, copper, null, 12); AnnexMesh.Tube(Root, new[] { lamp + new Vector3(0, 0.26f, 0), lamp + new Vector3(0, 0.43f, 0) }, u => 0.14f - 0.055f * u, linen, 6, 28);
        Kit.Box(new Vector3(hw - 0.33f, 1.0f, 10.2f), new Vector3(0.56f, 1.96f, 1.2f), wood, 1f, true); Kit.Box(new Vector3(hw - 0.615f, 1.0f, 10.2f), new Vector3(0.012f, 1.84f, 0.012f), AnnexMesh.Solid(new Color(0.08f, 0.05f, 0.04f), 1f), 1f, false); foreach (int s in new[] { -1, 1 }) AnnexMesh.Ball(Root, new Vector3(hw - 0.625f, 1.02f, 10.2f + s * 0.06f), 0.018f, copper); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(1.35f, 0, 7.6f), 70, 1f, true);
        AnnexMesh.Cyl(Root, new Vector3(-0.6f, 2.3f, Depth - 0.1f), 0.014f, 2.7f, copper, new Vector3(0, 0, 90), 12); foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 11; k++) AnnexMesh.Cyl(Root, new Vector3(-0.6f + s * (1.28f - k * 0.085f), 1.28f, Depth - 0.11f + 0.03f * (k % 2)), 0.055f + 0.006f * (k % 3), 2.02f, linen, null, 16);
        // the watch: a desk under the window, the console, the screen
        Model("desk", Desk with { Z = Z1 - WallT / 2 - 0.42f }, 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-2.8f, 0, 2.5f), 192, 1f, true); Turn(Doc("Document SCP-200", DocText, new Vector3(-3.3f, 0.79f, Z1 - 0.55f)), 8); Turn(Doc("Shift Log 200", ShiftLog, new Vector3(-2.5f, 0.79f, Z1 - 0.52f)), -6);
        _care = Board(new Vector3(0.89f, 1.45f, Z1 - WallT / 2), 180, 0.94f, Panel, Press); Note("WATCH STARTED");
        WallMount(Kit.Plate("QUIET, PLEASE.\nDON'T LET IT GET COLD. DON'T LET IT DRY OUT.", new Vector3(-hw + 0.012f, 1.75f, 2.1f), 90, 1.25f, AnnexPlates.Style.White), "200 quiet");
        _cam = CamFeed(new Vector3(hw - 0.5f, H - 0.3f + CamFlush, Depth - 0.6f), 45, 26, 0, new Vector3(-hw + 0.4f, 0.78f, 1.0f), 90); Kit.Box(new Vector3(-hw + 0.36f, 0.755f, 1.0f), new Vector3(0.68f, 0.04f, 0.8f), wood, 1f, true); foreach (float z in new[] { 0.65f, 1.35f }) Kit.Box(new Vector3(-hw + 0.36f, 0.37f, z), new Vector3(0.6f, 0.73f, 0.04f), wood, 1f, false);
        Kit.Collider(new Vector3(0, 0, -50), Vector3.One * 0.01f);

        _n = Model("moth200", Bed, 180); _n.Visible = false; _rig = new Sculpt200.Rig(_n); _pose = new Node3D { Name = "Pose" }; _n.AddChild(_pose);
        _wetFloor = new Node3D { Name = "Wet", Visible = false }; Root.AddChild(_wetFloor); Sculpt031.Puddle(_wetFloor, new Vector3(Bed.X + 0.15f, 0.018f, 5.9f), 0.75f, 200); Sculpt031.Puddle(_wetFloor, new Vector3(Bed.X + 0.3f, 0.024f, 6.9f), 0.4f, 201); var spill = new StandardMaterial3D { AlbedoColor = new Color(0.17f, 0.085f, 0.04f, 0.72f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.14f, MetallicSpecular = 0.6f }; foreach (var q in _wetFloor.FindChildren("*", "MeshInstance3D", true, false)) ((MeshInstance3D)q).MaterialOverride = spill;
        var slime = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.5f, 0.3f, 0.6f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f, MetallicSpecular = 0.7f }; var rod = new CylinderMesh { TopRadius = 1, BottomRadius = 0.45f, Height = 1, RadialSegments = 7, Rings = 1 }; for (int k = 0; k < _string.Length; k++) { _string[k] = new MeshInstance3D { Name = "String" + k, Mesh = rod, MaterialOverride = slime, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; _string[k].SetMeta(AnnexRoomSync.OwnAnim, true); Root.AddChild(_string[k]); }
        var body = ScpBody.Make(_n, "200", 1.8f, 0.42f); body.IsAlive = () => _out; if (Loop(AnnexMesh.AssetPath("wings200.wav"), Vector3.Zero, 22, -5) is { } w) { w.GetParent().RemoveChild(w); _n.AddChild(w); _wings = w; } _hh = new Heard(_wings, -5);
        var th = NpcHuman.AddThreat(_n, true, body, () => _out && !Hidden); th.Label = "200"; th.Nav = true;
    }

    // ---------------------------------------------------------------- looking after it

    string Status() => _st != St.Cocoon ? "The needles lie on their pins. There's nothing in there to keep warm." : $"Damp: {_wet * 100:0} per cent. Warmth: {_warm * 100:0} per cent. {(Care > 0.5f ? "The sleeper is quiet." : Care > 0.2f ? "The needle that shows movement keeps lifting off its pin." : "The movement needle is going from one end to the other.")}";
    // the panel: what's in there, by the minute (user 2026-12-31)
    PanelBoard _care = null!; SecurityCam _cam = null!; float _sync; readonly List<string> _log = new(); void Note(string s) { _log.Add($"{(int)_t / 60:00}:{(int)_t % 60:00}  {s}"); if (_log.Count > 12) _log.RemoveAt(0); }
    void Press(int b) { switch (b) { case 0: Tend(true); break; case 1: Tend(false); break; case 2: Sound("SFX\\Interact\\Button.ogg", _care.Position, 5); Fx("listen"); Say(Status(), 6); break; } }
    PanelView Panel()
    {
        bool here = _cocoon.Visible; float care = Mathf.Clamp(Care, 0, 1); int Lv(float x) => x > 0.5f ? 0 : x > 0.2f ? 1 : 2; int lv = here ? _st == St.Hatching ? 2 : Lv(care) : 2; string By(float x) => $"{x * 100:0}%";   /* no countdown on it (user 2026-12-31) */ float pulse = here ? Mathf.Lerp(118, 34, care) : 0;
        var v = new PanelView { Title = "SCP-200  CARE AND WATCH", State = !here ? "BED EMPTY" : _st == St.Hatching ? "OPENING" : care > 0.5f ? "ASLEEP" : care > 0.2f ? "RESTLESS" : "WAKING", Level = lv, Cam = _cam, CamName = "CAM 1  BEDROOM", Log = _log, Rate = pulse, Shake = here ? (1 - care) * 0.8f : 0.02f, TraceName = here ? "PULSE AND MOVEMENT" : "NO SIGNAL" };
        v.Rows.Add(("DAMP", here ? By(Mathf.Clamp(_wet, 0, 1)) : "-", here ? _wet : 0, here ? Lv(_wet) : 2)); v.Rows.Add(("WARMTH", here ? By(Mathf.Clamp(_warm, 0, 1)) : "-", here ? _warm : 0, here ? Lv(_warm) : 2)); v.Rows.Add(("STILLNESS", here ? $"{care * 100:0}%" : "-", here ? care : 0, lv)); v.Rows.Add(("PULSE", here ? $"{pulse:0} / MIN" : "NONE", -1, here ? pulse < 70 ? 0 : pulse < 100 ? 1 : 2 : 2)); v.Rows.Add(("INNER DOOR", _inner.Open ? "OPEN" : "SHUT", -1, _inner.Open ? 1 : 0));
        v.Buttons.Add(("MIST", here ? _wet > 0.9f ? "DAMP ENOUGH" : "WETS THE SILK" : "NOTHING TO WET", true)); v.Buttons.Add(("WARM LAMP", here ? _warm > 0.9f ? "WARM ENOUGH" : "HEATS THE BED" : "NOTHING TO WARM", true)); v.Buttons.Add(("LISTEN", "MICROPHONE OVER THE BED", true));
        // the outline of it from the side, and what stirs in it
        v.Plan = (c, r) =>
        {
            var m = r.GetCenter() + new Vector2(0, 14); var col = PanelCanvas.Of(lv); c.Text(here ? "SCAN" : "HUSK", r.Position.X + 10, r.Position.Y + 14, 14, new Color(0.45f, 0.6f, 0.58f)); Vector2 was = default; for (int i = 0; i <= 40; i++) { float a = Mathf.Tau * i / 40; var p = m + new Vector2(Mathf.Cos(a) * 78, Mathf.Sin(a) * 37 * (1 - 0.22f * Mathf.Cos(a))); if (i > 0 && (here || i % 5 != 0)) c.Line(was, p, col, 3); was = p; } if (!here) return;
            float j = (1 - care) * 4 * Mathf.Sin(_t * 9), b = 1 + 0.06f * Mathf.Sin(_t * pulse / 60 * Mathf.Tau); var q = new Color(col.R, col.G, col.B, 0.75f); c.Dot(m + new Vector2(-46 + j, 0), 13, q); c.Line(m + new Vector2(-32 + j * 0.6f, 4), m + new Vector2(20, 9), q, 15); c.Line(m + new Vector2(20, 7), m + new Vector2(-6, -15 + j), q, 8); c.Line(m + new Vector2(-6, -15 + j), m + new Vector2(38, -6), q, 6); c.Line(m + new Vector2(-24, -4), m + new Vector2(-2, 12 - j), q, 5); c.Dot(m + new Vector2(-18, 2), 6 * b, new Color(1f, 0.35f, 0.3f));
        }; return v;
    }
    AudioStreamPlayer3D? _feeding; void Say3(string wav, float range) { var p = Sfx.Play3D(_n, AnnexMesh.AssetPath(wav), range); if (wav.StartsWith("feed")) _feeding = p; }
    void Tend(bool mister)
    {
        Sound("SFX\\Interact\\Button.ogg", new Vector3(1.2f, 1.35f, Z1 - 0.2f), 6); if (_st != St.Cocoon) { Say(mister ? "Water drifts down over an empty bed." : "The lamp glows over an empty bed.", 4); if (mister) Fx("mist"); return; }
        if (mister) { _wet = 1; Fx("mist"); } else { _warm = 1; Fx("warm"); } Say(Care < 0.5f ? $"{(mister ? "Mist comes down on the bed." : "The lamp over the bed comes up.")} It isn't enough by itself: it wants {(_wet < _warm ? "water" : "warmth")} too." : mister ? "Mist comes down on the bed. The silk darkens, and what's in it settles." : "The lamp over the bed comes up. What's in the silk settles.", 5); if (Log) GD.Print($"[200] tended: wet {_wet:0.00} warm {_warm:0.00}");
    }
    void Touch()
    {
        if (_st == St.Hatching) return; if (_st != St.Cocoon) { Say("Dry, and lighter than paper. It opened from the inside.", 5); return; } Disturb(60); _twitch = 0; Say("It's warm, and it gives a little, like a wrist. Something under your hand turns over.", 5);
    }
    /// <summary>Noise: it costs it that many seconds of its sleep.</summary>
    void Disturb(float sec) { if (_st != St.Cocoon) return; _wet -= sec / Lasts; _warm -= sec / Lasts; }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx == "care") { _wet = a[0]; _warm = a[1]; return; } if (fx == "listen") { Sfx.Play3D(_care, AnnexMesh.AssetPath($"breath200_{Rand(0, 1)}.wav"), 6, 0.5f); Note("MICROPHONE OPENED"); return; } if (fx is "mist" or "warm" or "hatch") Note(fx switch { "mist" => "MIST GIVEN", "warm" => "LAMP RAISED", _ => "MOVEMENT ALARM. DO NOT ENTER" });
        if (fx == "mist") { _mistFor = 7; _mist.Visible = _mist.Emitting = true; Sound(AnnexMesh.AssetPath("mist200.wav"), Bed + new Vector3(0, H - 0.4f, 0), 12); }
        else if (fx == "warm") { var tw = _warmLamp.CreateTween(); tw.TweenProperty(_warmLamp, "light_energy", 3.4f, 0.5f); tw.TweenInterval(4); tw.TweenProperty(_warmLamp, "light_energy", 1.5f, 3f); }
        else if (fx == "hatch") Sound(AnnexMesh.AssetPath("hatch200.wav"), Top + Vector3.Up * 0.3f, 22);
        else if (fx == "shriek") Sfx.Play3D(_n, AnnexMesh.AssetPath("shriek200.wav"), 32);
        else if (fx == "act") { _act = (Sculpt200.Act)(int)a[0]; _at0 = 0; if (_act is Sculpt200.Act.Blade or Sculpt200.Act.Rake) Sfx.Play3D(_n, AnnexMesh.AssetPath($"grunt200_{(_act == Sculpt200.Act.Rake ? 1 : 0)}.wav"), 18); if (_act == Sculpt200.Act.Feed) Say3("feed200.wav", 14); else if (_feeding is { } f && GodotObject.IsInstanceValid(f)) { f.Stop(); _feeding = null; } }
        else if (fx == "rip") Sound(AnnexMesh.AssetPath("rip200.wav"), Top + Vector3.Up * 0.3f, 22);
        else if (fx == "sound") Say3(new[] { "gasp200.wav", "fall200.wav", "sob200.wav" }[(int)a[0]], 24);
        else if (fx == "voice") Say3($"voice200_{(int)a[0]}.wav", 17);
        else if (fx == "breath") Say3($"breath200_{(int)a[0]}.wav", 14);
        else if (fx == "claw") Sfx.Play3D(_n, AnnexMesh.AssetPath("claw200.wav"), 18);
    }

    // ---------------------------------------------------------------- what comes out of it

    public override bool CanBreach => !_out; public override bool ForceBreach() { if (_out) return false; if (_st == St.Cocoon) Hatch("breach"); return true; }
    public override Node3D? Prowler => _out ? _n : null; bool Hidden => !_n.Visible;
    void Hatch(string why) { _st = St.Hatching; _s = 0; Fx("hatch"); if (Log) GD.Print($"[200] hatching ({why})"); SayNear(W(Top), "The silk splits along the top with a sound like a sheet being torn very slowly.", 6, 12); }
    void Emerge() { _out = true; _st = St.Born; _s = 0; _n.Visible = true; _at = _was = W(BornAt(0)); _yaw = RootYawDeg; _goal = _at; _think = 0; _cool = 2; Fx("act", (int)Sculpt200.Act.Born); Fx("rip"); _inner.Open = true; _inner.AutoClose = false; if (Entrance is { } e) e.Open = true; if (Log) GD.Print("[200] out"); }
    /// <summary>What it stands on while it's born: the bed; then over the foot of it, and down.</summary>
    static Vector3 BornAt(float s) { float u = Mathf.Clamp((s - 10.8f) / 0.6f, 0, 1); return new Vector3(Bed.X, Mathf.Lerp(0.53f, 0.03f, u * u) + 0.22f * Mathf.Sin(Mathf.Pi * u), Mathf.Lerp(Bed.Z + 0.35f, 6.1f, u)); }
    const float BornFor = 12.6f; Sculpt200.Torn _torn = null!; bool _tornAt; readonly MeshInstance3D[] _string = new MeshInstance3D[14]; readonly float[] _snap = new float[14]; Node3D _wetFloor = null!;
    /// <summary>What it's still stuck to the bed by: strings that draw out thin as it goes, and part.</summary>
    void Strings()
    {
        bool on = _act == Sculpt200.Act.Born && _at0 is > 1.2f and < 7f; for (int k = 0; k < _string.Length; k++)
        {
            var m = _string[k]; if (!on) { m.Visible = false; _snap[k] = 0; continue; } float a = k * 2.399f; int s = k % 2 == 0 ? -1 : 1; var from = W(Top + new Vector3(s * (0.2f + 0.05f * (k % 3)), 0.26f + 0.06f * Mathf.Sin(a), -0.5f + 0.075f * k)); var to = _rig.On(new Vector3(s * (0.05f + 0.09f * Mathf.Abs(Mathf.Sin(a))), 0.98f + 0.035f * k, 0.09f * Mathf.Cos(a))); float d = from.DistanceTo(to);
            if (_snap[k] <= 0 && d > 0.62f + 0.075f * (k * 5 % 9)) _snap[k] = 0.001f; if (_snap[k] > 0) { _snap[k] += 1 / 70f; to = from.Lerp(to, Mathf.Max(0, 0.7f - _snap[k] * 3.5f)); d = from.DistanceTo(to); } if (d < 0.03f) { m.Visible = false; continue; }
            m.Visible = true; var y = (to - from) / d; var x = y.Cross(Mathf.Abs(y.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(); float w = 0.021f / (0.6f + 2.4f * d); m.GlobalTransform = new Transform3D(new Basis(x * w, y * d, x.Cross(y) * w), (from + to) / 2);
        }
    }
    bool Huntable(PlayerController p) => p.Huntable && Mathf.Abs(p.GlobalPosition.Y - _at.Y) < 3;
    Vector3? Target => _npc is { } h && GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished ? h.GlobalPosition with { Y = h.GlobalPosition.Y - 0.6f } : _pc is { } p && GodotObject.IsInstanceValid(p) && Huntable(p) ? p.GlobalPosition with { Y = p.GlobalPosition.Y - 0.6f } : null;
    void Pick()
    {
        _npc = null; _pc = null; float best = 0; foreach (var p in Players.All) { if (!Huntable(p)) continue; float d = p.GlobalPosition.DistanceTo(_at), l = _look.GetValueOrDefault(p.Slot); if (d > 14 + Mathf.Min(l, 6) * 2) continue; float w = (1 + l * 0.6f) * (1 - d / 30); if (w > best && (d < 2.5f || AnnexWorld.Clear(A, _at + Vector3.Up, p.GlobalPosition + Vector3.Up * 0.5f))) { best = w; _pc = p; } }
        if (AnnexWorld.Nearest(A, _at, 13, q => q.Npc is { } h && ScpAttack.NumberOf(h) == null && AnnexWorld.OutAndAbout(this)(q)) is { Npc: { } n }) { float w = 1.1f * (1 - n.GlobalPosition.DistanceTo(_at) / 30); if (w > best && AnnexWorld.Clear(A, _at + Vector3.Up, n.GlobalPosition + Vector3.Up * 0.4f)) { _npc = n; _pc = null; } }
    }
    void Walk(Vector3 goal, float speed, float ft, float dt)
    {
        var next = _w.Advance(A, _at, Via(_at, goal, (Z1, 2.9f)), speed * dt, ft); next.Y = AnnexWorld.Floor(A, next + Vector3.Up * 0.5f) + 0.05f; var d = next - _at; if (new Vector2(d.X, d.Z).Length() > 0.0008f) Face(d, dt * 6); if (d.Length() < 2) next = _at + d with { Y = Mathf.MoveToward(0, d.Y, dt * 3.5f + 0.001f) }; _at = next;
    }
    void Face(Vector3 d, float k) { if (d.X * d.X + d.Z * d.Z > 1e-7f) _yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_yaw), Mathf.Atan2(-d.X, -d.Z), Mathf.Min(1, k))); }
    void Hunt(float ft, float dt)
    {
        _s += dt; _cool -= dt; if ((_think -= dt) <= 0) { _think = 0.6f; if (_st is St.Roam or St.Stalk) { bool had = Target != null; Pick(); if (Target != null && _st == St.Roam) { _st = St.Stalk; _s = 0; } else if (Target == null && _st == St.Stalk && _s > 4) { _st = St.Roam; _s = 99; } } }
        switch (_st)
        {
            case St.Born:
            {
                _openTo = _lowTo = 0; _at = W(BornAt(_s)); bool When(float a) => _s >= a && _s - dt < a; if (When(0.45f)) { _cocoon.Visible = false; _husk.Visible = true; SayNear(W(Top), "The silk splits down the middle. Something with a spine is pushing up through it.", 5, 12); }
                if (When(2.86f)) Fx("sound", 0); if (When(3.4f)) Fx("rip"); if (When(4.7f)) Fx("sound", 2); if (When(7f)) SayNear(_n, "It sits on what's left of the silk, and lets its wings fill.", 5, 12); if (When(9.3f)) Fx("shriek"); if (When(11.4f)) { Fx("sound", 1); _wetFloor.Visible = true; } if (_s > BornFor) { _st = St.Roam; _s = 99; } break;
            }
            case St.Feed:   // at what it has killed, for as long as it's let
            {
                _openTo = 0.12f; _lowTo = 1; var to = _meal - _at; if (_s < 0.05f && _act != Sculpt200.Act.Feed) Fx("act", (int)Sculpt200.Act.Feed); if (to with { Y = 0 } is var f && f.Length() > 0.95f) { Face(f, dt * 5); float y = _yaw; _at = AnnexWorld.Step(A, _at, _at + f.Normalized(), 0.9f * dt); _yaw = y; }
                bool near = false; foreach (var p in Players.All) near |= Huntable(p) && p.GlobalPosition.DistanceTo(_at) < 7 && (_look.GetValueOrDefault(p.Slot) > 1.5f || p.GlobalPosition.DistanceTo(_at) < 2.6f); if (_s > 9 || near && _s > 1) { Fx("act", 0); Pick(); _st = Target != null ? St.Stalk : St.Roam; _s = Target != null ? 0 : 99; _cool = 0.4f; } break;
            }
            case St.Roam: _openTo = 0.1f; _lowTo = 0.12f; if (_s > 40 || new Vector2(_at.X - _goal.X, _at.Z - _goal.Z).Length() < 1.1f) { _s = 0; _goal = AnnexWorld.Somewhere(A, _at, _w.Door, 8, 45) ?? (InsideLocal(L(_at)) ? W(new Vector3(0, 0.05f, -3)) : _at); } Walk(_goal, 1.35f, ft, dt); break;
            case St.Stalk:   // slowly, and quicker for being looked at
            {
                if (Target is not { } t) { if (_s > 5) { _st = St.Roam; _s = 99; } else Walk(_goal, 1.6f, ft, dt); break; } _goal = t; float l = _pc is { } p ? _look.GetValueOrDefault(p.Slot) : 2, d = _at.DistanceTo(t); _openTo = Mathf.Clamp(l / 5, 0.15f, 0.8f); _lowTo = 0.15f + 0.3f * Mathf.Min(l / 6, 1); Walk(t, 1.5f + 0.22f * Mathf.Min(l, 6), ft, dt);
                if (d < 7.5f && _cool <= 0 && (l > 2.2f || d < 3.4f) && AnnexWorld.Clear(A, _at + Vector3.Up, t + Vector3.Up)) { _st = St.Charge; _s = 0; Fx("shriek"); Fx("act", (int)Sculpt200.Act.Rear); } break;
            }
            case St.Charge: { _openTo = 1; _lowTo = _s > 0.7f ? 0.92f : 0; if (Target is not { } t || _s > 5.2f) { _st = St.Back; _s = 0; break; } _goal = t; Face(t - _at, dt * 8); if (_s > 0.9f) { Walk(t, 4.7f, ft, dt); if (_at.DistanceTo(t) < Reach) { _st = St.Strike; _s = 0; _wound = 0; Fx("act", (int)(_drink ? Sculpt200.Act.Rake : Sculpt200.Act.Blade)); _drink = !_drink; } } break; }
            case St.Strike: if (Target is { } u) Face(u - _at, dt * 9); if (_wound == 0 && _s > 0.36f) { _wound = 1; Hit(); } _lowTo = 0.1f; if (_s > 1f) { _st = St.Back; _s = 0; if (_npc is { } dead && GodotObject.IsInstanceValid(dead) && dead.IsDead) { _meal = dead.GlobalPosition with { Y = _at.Y }; _npc = null; _st = St.Feed; } } break;
            case St.Back: _openTo = 0.5f; _lowTo = 0.5f; if (_s < 2.2f) { if (Target is { } v) { var away = (_at - v) with { Y = 0 }; if (away.LengthSquared() > 0.01f) { float y = _yaw; _at = AnnexWorld.Step(A, _at, _at + away.Normalized(), 1.1f * dt); _yaw = y; Face(v - _at, dt * 5); } } } else { _cool = 2.5f; _st = Target != null ? St.Stalk : St.Roam; _s = Target != null ? 0 : 99; } break;
        }
    }
    /// <summary>--doortest: out, and on its way there.</summary>
    public void TestGo(Vector3 at, Vector3 to) { _out = true; _st = St.Roam; _s = 0; _n.Visible = true; _cocoon.Visible = false; _at = _was = at; _goal = to; _w.Path.Clear(); _pc = null; _npc = null; _think = 999; _n.GlobalPosition = at; }
    void Hit()
    {
        Fx("claw"); bool got = false; if (_npc is { } h && GodotObject.IsInstanceValid(h) && !h.IsDead && (h.GlobalPosition with { Y = _at.Y }).DistanceTo(_at) < Reach + 0.5f) { got = true; h.Hurt(38); h.Fear = 100; if (Log) GD.Print($"[200] claws {h.DisplayName}: {h.Health:0}"); }
        foreach (var p in Players.All) if (p.KillTimer >= 0 && !p.PlayingDead && (p.GlobalPosition with { Y = _at.Y }).DistanceTo(_at) < Reach + 0.35f && Mathf.Abs(p.GlobalPosition.Y - _at.Y) < 2.2f)
        {
            using var f = Players.FocusOn(p); got = true; p.Injuries += 1.15f * (p.WearingVest > 0 ? 0.6f : 1); p.CameraShake = 9; p.HurtBy(DeathKind.Default, _at); Say(_act == Sculpt200.Act.Rake ? "Fingers a foot long go round your head, and both halves of the jaw meet in your shoulder. The small legs feel over your face." : "The bone in its arm goes in, and it holds you up on it to look at you. Then it lets go.", 5); if (Log) GD.Print($"[200] claws player: {p.Injuries:0.00}"); if (p.Injuries >= 4) p.KillAs(DeathKind.Pounce, _at + Vector3.Up, Death);
        }
        if (!got) SayNear(_n, "It lands where you were.", 3, 5);
    }
    static readonly string[] Words = { "\"Don't look at me.\"", "\"It was so warm.\"", "\"Where are my hands?\"", "\"I can hear my wings.\"", "\"Please. Close it. Close it.\"" };
    const string Death = "\"Subject D-9341 was found in a position suggesting that the subject did not look away. The remains had been partly wrapped. SCP-200 is no longer to be described as Safe.\"";

    /// <summary>Whoever is looking at it, on their own machine: it takes hold by degrees, and it lets go more slowly than it took.</summary>
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode || Player.KillTimer < 0) { _seen = 0; return; } float was = _seen; bool on = false; float d = 99;
        if (_n.Visible && (_out || _ev)) { d = Player.GlobalPosition.DistanceTo(_n.GlobalPosition); on = d < 22 && !Player.EyesClosed && Sees(L(_n.GlobalPosition + Vector3.Up * 1.2f), 22); }
        _seen = Mathf.Clamp(_seen + (on ? dt * (d < 8 ? 1.3f : 0.8f) : -dt * 0.4f), 0, 10); _look[Player.Slot] = _seen; if (_seen <= 0) return;
        if (on) { Player.Sanity -= ft * (0.8f + 0.28f * _seen); Player.RestoreSanity = false; Player.CameraShake = Mathf.Max(Player.CameraShake, 0.35f * _seen * 0.5f); if (was < 0.4f && _seen >= 0.4f) { Say("It was a man. You can see where he was opened, and where the wings were put in.", 4); } else if (was < 4 && _seen >= 4) Say("You can't find the place on it where looking stops. Look away.", 4); }
        if (_seen > 1) { _beat -= dt; if (_beat <= 0) { _beat = Mathf.Lerp(1.0f, 0.42f, _seen / 10); if (!Player.CantHear) Sfx.Play2D(Root, "SFX\\Character\\D9341\\Heartbeat.ogg", Mathf.Clamp(_seen / 5, 0.25f, 1)); } } if (_seen > 6) AnnexEffects.SpeedThisTick(1 - 0.05f * (_seen - 6));
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; if (_mistFor > 0) { _mistFor -= dt; _mist.Emitting = _mistFor > 2.5f; if (_mistFor <= 0) _mist.Visible = false; }
        if (_st == St.Cocoon)
        {
            _wet -= dt / Lasts; _warm -= dt / Lasts; if (Players.Multi && (_sync -= dt) < 0) { _sync = 1; Fx("care", _wet, _warm); } foreach (var p in Players.All) if (p.PlayerSoundVolume > 3.5f && InsideLocal(L(p.GlobalPosition))) { Disturb(dt * 6); if (_said == 0) { _said = 1; SayNear(W(Top), "Behind the glass something stirs at the noise.", 4, 12); } }
            if (Care < 0.15f && _said < 2) { _said = 2; SayNear(W(Top), "The thing on the bed is rocking. Nobody has seen to it for some time.", 6, 14); } if (Care > 0.5f) _said = Mathf.Min(_said, 1); if (Care <= 0) Hatch("nobody saw to it");
        }
        else if (_st == St.Hatching) { _s += dt; if (_s > 4.2f) Emerge(); }
        else { if (!_ev) { Hunt(ft, dt); _n.GlobalPosition = _at; _n.GlobalRotationDegrees = new Vector3(0, _yaw, 0); } }
        Look(dt);
    }
    public override void JoinerTick(float dt) { _t += dt; if (_mistFor > 0) { _mistFor -= dt; _mist.Emitting = _mistFor > 2.5f; if (_mistFor <= 0) _mist.Visible = false; } Look(dt); }

    static readonly bool _fits = Array.IndexOf(CmdArgs.All, "--fits200") >= 0; bool _fitted;
    Node3D _sleeper = null!, _sleepHead = null!; ShaderMaterial[] _silk = null!; float _turn, _wetSeen = 0.5f; Vector2 _headTo;
    /// <summary>What can be seen through the silk: it breathes; its head comes round, slowly, to whoever stands over it; when it's time it rolls onto its face. Wet silk is clearer, a warm lamp lights it.</summary>
    void Sleeping(float dt)
    {
        if (_fits && !_fitted && _t > 1) { _fitted = true; GD.Print("[200] fits: " + Cocoon200.Fits(_cocoon)); }
        float care = Mathf.Clamp(Care, 0, 1); _wetSeen = Mathf.MoveToward(_wetSeen, Mathf.Clamp(_wet, 0, 1), dt * 0.3f); foreach (var m in _silk) { m.SetShaderParameter(Sn.Of("wet"), _wetSeen); m.SetShaderParameter(Sn.Of("glow"), _warmLamp.LightEnergy * 0.4f); }
        bool turning = _st == St.Hatching; _turn = Mathf.MoveToward(_turn, turning ? 1 : 0, dt / 2.4f); float jit = turning ? 5 * Mathf.Sin(_t * 31) : 0; _sleeper.RotationDegrees = new Vector3(0, 0, 14 + 166 * Mathf.SmoothStep(0, 1, _turn) + jit); _sleeper.Scale = Vector3.One * (1 + 0.007f * Mathf.Sin(_t * Mathf.Lerp(3.4f, 1.2f, care)));
        var to = Vector2.Zero; if (_cocoon.GetViewport()?.GetCamera3D() is { } cam) { var l = _shell.ToLocal(cam.GlobalPosition); if (l.Length() < 2.6f) to = new Vector2(Mathf.Clamp(-l.X * 26, -38, 38), 0); } _headTo = _headTo.Lerp(to, Mathf.Min(1, dt * 0.35f)); _sleepHead.RotationDegrees = new Vector3(-14, _headTo.X, 8 + jit * 2 + 1.5f * Mathf.Sin(_t * 0.7f));
    }

    /// <summary>Every part of it that moves, from how far it has come and what it's at (all machines).</summary>
    void Look(float dt)
    {
        if (_cocoon.Visible) Sleeping(dt); if (_cocoon.Visible) { _twitch -= dt; float k = _st == St.Hatching ? 1 : Mathf.Clamp(1 - Care, 0, 1); if (_twitch < -0.5f) _twitch = Mathf.Lerp(16, 1.4f, k) * Rnd(0.6f, 1.4f); float a = _twitch < 0 ? Mathf.Sin(_twitch * 26) * Mathf.Sin(-_twitch * Mathf.Tau) : 0; _shell.RotationDegrees = new Vector3(a * 0.9f * (0.3f + k), 0, a * 3.2f * (0.4f + k)); _shell.Scale = Vector3.One * (1 + 0.006f * Mathf.Sin(_t * 0.9f) + (_st == St.Hatching ? 0.05f * Mathf.Sin(_t * 9) * Mathf.Min(1, _s / 4) : 0)); if (_st == St.Hatching || _act == Sculpt200.Act.Born) { float sh = Mathf.Pow(Mathf.Max(0, Mathf.Sin(_t * 4.3f)), 3) * Mathf.Min(1, _s / 2 + (_st == St.Born ? 1 : 0)), sh2 = Mathf.Pow(Mathf.Max(0, Mathf.Sin(_t * 5.9f + 1)), 4); _shell.Scale = new Vector3(1 + 0.11f * sh2, 1 + 0.17f * sh, 1 - 0.03f * sh); } }
        if (!_n.Visible) { _hh!.Play(false); _hh.Hear(this, dt); return; }
        // (the host's word on how open and how low it is goes to joiners as the place of an empty node: everything else each machine works out)
        bool guest = ScpcbD.Net.CoopNet.IsClient; if (guest) { _openTo = _pose.Position.X; _lowTo = _pose.Position.Y; } else _pose.Position = new Vector3(Mathf.Snapped(_openTo, 0.05f), Mathf.Snapped(_lowTo, 0.05f), 0);
        var now = _n.GlobalPosition; float moved = new Vector2(now.X - _was.X, now.Z - _was.Z).Length(); if (moved > 1) moved = 0; _was = now; _open = Mathf.MoveToward(_open, _openTo, dt * 2.4f); _low = Mathf.MoveToward(_low, _lowTo, dt * 3f); _at0 += dt; if (_act != Sculpt200.Act.None && _act != Sculpt200.Act.Feed && _at0 > (_act == Sculpt200.Act.Born ? BornFor : _act == Sculpt200.Act.Grab ? Sculpt200.GrabFor : 1.2f)) _act = Sculpt200.Act.None;
        Vector2? look = null; float best = 11; var eye = now + _n.GlobalBasis.Y * 1.7f; foreach (var p in Players.All) if (p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(now) is var d && d < best) { best = d; var l = _n.GlobalBasis.Inverse() * (p.GlobalPosition + Vector3.Up * 0.6f - eye); if (l.Z < 0.6f) look = new Vector2(Mathf.RadToDeg(Mathf.Atan2(l.Y, new Vector2(l.X, l.Z).Length())), Mathf.RadToDeg(Mathf.Atan2(-l.X, -l.Z))); }
        if (_act == Sculpt200.Act.Grab && EvMan is { } man && GodotObject.IsInstanceValid(man)) { _rig.Facing = -man.GlobalBasis.Z.Normalized() * EvManFront; _rig.Face = man.BoneWorld("head"); _rig.Chest = man.BoneWorld("neck") + (man.BoneWorld("pelvis", "hip", "root") - man.BoneWorld("neck")) * 0.3f; }
        var h = _rig.Step(dt, _t, moved, _open, _low, _act, _at0, _act is Sculpt200.Act.Born or Sculpt200.Act.Feed or Sculpt200.Act.Grab ? null : look); void At(string wav, float range) => Sfx.Play3D(_n, AnnexMesh.AssetPath(wav), range);
        if ((h & Sculpt200.Heard.Foot) != 0) At($"step200_{_stepN++ % 4}.wav", 15); if ((h & Sculpt200.Heard.Hand) != 0) At($"hand200_{_stepN % 2}.wav", 14); if ((h & Sculpt200.Heard.Crack) != 0) At($"crack200_{(int)(_t * 7) % 3}.wav", 12);
        Strings(); if (_act == Sculpt200.Act.Born) _torn.Open(_at0); else if (_tornAt) _torn.Open(99); _tornAt = _act == Sculpt200.Act.Born;
        // what it has to say for itself: a breath, the clicking, now and then words
        if (!guest && _st is not (St.Born or St.Charge or St.Strike or St.Feed) && (_voice -= dt) < 0) { float w = Rnd(0, 1); if (w < 0.3f) { int k = Rng.Next(5); Fx("voice", k); SayNear(_n, Words[k], 4, 8); _voice = Rnd(9, 15); } else if (w < 0.75f) { Fx("breath", Rng.Next(3)); _voice = Rnd(5, 9); } else _voice = Rnd(2, 5); }
        if ((_click -= dt) < 0) { _click = Rnd(4, 10); At($"click200_{(int)(_t * 5) % 2}.wav", 12); }
        _hh!.Play(_open > 0.55f); _hh.Hear(this, dt);
    }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("200")] = Live.Of(_st, _out, _at, _wet, _warm, _s, _yaw);
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "200", 7, out var s)) return; _st = s.E<St>(0); _out = s.B(1); _at = _was = _goal = s.V(2); _wet = s.F(3); _warm = s.F(4); _s = s.F(5); _yaw = s.F(6); if (!_out) return; if (_st == St.Born) _at = _was = _goal = W(BornAt(12)); if (_st != St.Roam) { _st = St.Roam; _s = 99; } _wetFloor.Visible = true; _cocoon.Visible = false; _husk.Visible = _n.Visible = true; _n.GlobalPosition = _at; _inner.Open = true; _inner.AutoClose = false;
    }
    public override void OutTest() { if (!_out) Emerge(); if (_st == St.Born) { _st = St.Roam; _s = 99; _cocoon.Visible = false; _husk.Visible = true; Fx("act", 0); } _at = _was = _goal = W(new Vector3(0.5f, 0.05f, -3)); }
    public override string Describe() => $"{_st} {_s:0.0} wet {_wet:0.00} warm {_warm:0.00} out {_out} at {L(_at):0.0} yaw {_yaw:0} target {(_pc != null ? "player" : _npc?.DisplayName ?? "-")} look {_look.GetValueOrDefault(Player.Slot):0.0} sanity {Player.Sanity:0} inj {Player.Injuries:0.00} kill {Player.KillTimer:0} doors {Entrance?.Open} {_inner.Open}";

    int _tst; NpcHuman? _tn; public override int StepTest => 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 200 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "care": if (_tst == 1) { Go(new Vector3(1.2f, 0, 2.4f)); _wet = 0.2f; _warm = 0.3f; P(Describe()); } if (_tst == 3) P("mister pressed " + A.PressAt(W(new Vector3(1.01f, 1.28f, Z1 - WallT / 2 - 0.174f)))); if (_tst == 6) P("warmth pressed " + A.PressAt(W(new Vector3(1.39f, 1.28f, Z1 - WallT / 2 - 0.174f)))); if (_tst is 4 or 7) P(Describe()); break;
            case "timer": if (_tst == 1) { Go(new Vector3(0, 0, 2.4f)); _wet = 0.01f; } if (_tst % 4 == 0) P(Describe()); break;
            case "look": if (_tst == 1) { Go(new Vector3(1.6f, 0, 10.6f), 0); Emerge(); } if (_tst % 2 == 0) P(Describe()); break;
            case "away": if (_tst == 1) { Go(new Vector3(1.6f, 0, 10.6f), 180); Emerge(); } if (_tst % 2 == 0) P(Describe()); break;
            case "npc": if (_tst == 1) { Go(new Vector3(-3.6f, 0, 1.0f)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(2.6f, 0, 1.6f), 0, "D-2000"); _tn.State = 99; Emerge(); } if (_tst % 3 == 0) P(Describe() + $" npc hp {_tn!.Health:0} dead {_tn.IsDead}"); break;
            case "out": if (_tst == 1) { Go(new Vector3(-3.6f, 0, 1.0f), 0); ForceBreach(); } if (_tst % 5 == 0) P(Describe()); break;
        }
    }

    const string ShiftLog = @"SHIFT LOG, SCP-200

06:00  Mister, warmth. Quiet.
09:00  Mister, warmth. Quiet. Turned the radio off.
12:00  Mister, warmth. It moved when the trolley went by.
15:00  Mister. Warmth. Scan attached. There is more in there than there was in the spring.
18:00  Mister, warmth. Asked again how we'll know when it's finished. Nobody has an answer that isn't a joke.
21:00  Mister, warmth. Quiet.

NOTE TO ALL SHIFTS: it isn't difficult. The left button, then the right one. Every quarter of an hour if you want to be sure. Do not run in here.

(the entry for 00:00 is blank)";
    const string DocText = @"Item #: SCP-200

Object Class: Euclid

Special Containment Procedures: SCP-200 is to be kept on the bed on which it was found, in a warm room, in low light. Moisture is to be applied from above at regular intervals. Staff are to keep their voices down.

Description: SCP-200 is a cocoon of brown silk, 172 centimetres long. It is attached to the bed by several hundred threads. It has been in the Foundation's care for some years. It has a pulse.

Scans show the contents to have dissolved and to be reassembling. The outline changes from month to month. It has wings. It has also kept most of a man: a spine, a skull, two arms that no longer match. There is some disagreement about the number of legs.

When it is cold, or dry, or disturbed, SCP-200 moves.

Addendum: Personnel who were shown the latest scans asked for them to be turned face down. None could say why. Heart rates rose for as long as they were looking and came down when they stopped.

It is recommended that when SCP-200 opens, nobody looks at it.";
}
