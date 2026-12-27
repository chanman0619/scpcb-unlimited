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
/// SCP-153 "Drain Worms" (Quikngruvn). User-approved card 2026-12-22. HCZ Level 3: a tank with a catwalk over it, and one pipe that goes
/// somewhere nobody drew. Around the site are floor drains; in some of them the drain is the end of a worm. Stand on one and it has you:
/// pull free at once or go down it. Night vision or ultraviolet shows which; something dropped on it keeps it busy. The valve on the wrong
/// pipe stops more of them coming.
/// </summary>
public sealed class Scp153 : AnnexModule
{
    public override string Number => "153";
    public override string Title => "Drain Worms";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 12.4f;
    public override float Depth => 14.6f;
    public override int EntranceKey => 3;   // the article names no clearance: Euclid class default, Level 3

    const float H = 5.8f, TZ = 6.9f, TX = 4.9f, Deck = 3.1f, Every = 260, Fed = 90, Hold = 2.6f; const int Drains = 12, Maws = 5, Pulls = 6;
    static readonly Vector3 Valve = new(5.5f, 0, 8.2f); static Scp153? _me; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    sealed class Maw { public Node3D N = null!, Lid = null!, True = null!; public int At = -1; public float Shut, Move; public readonly HashSet<ulong> Passed = new(); }
    readonly List<(Vector3 at, Node3D n)> _drains = new(); readonly List<Maw> _maws = new(); readonly List<Node3D> _worms = new(); readonly List<float> _wx = new(); bool _placed, _valve; float _t, _next = Every, _scan; Node3D _wheel = null!;
    // each player's own
    float _grab = -1, _free; int _pull; bool _was; Maw? _by;
    public override string[] PerPlayer => new[] { "_grab", "_free", "_pull", "_was", "_by" };
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-3.1f, -0.6f, 3.0f), new Vector3(-3.6f, 0.03f, 4.1f));
    public override float? PhotoFov => 26;
    /// <summary>One of them is under this spot (SCP-054 keeps out of those drains).</summary>
    public static bool Occupied(Vector3 at) => _me is { } m && m._maws.Any(w => w.At >= 0 && m._drains[w.At].at.DistanceTo(at) < 1.2f);

    public override void Build()
    {
        _me = this; float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg"); var steel = AnnexKit.Mat("metal3.jpg", new Color(0.6f, 0.63f, 0.62f)); var deck = AnnexKit.Mat("metalpanels.jpg", new Color(0.7f, 0.7f, 0.68f)); Shell(AnnexKit.Mat("concretefloor.jpg"), con, AnnexKit.Mat("concrete.jpg"), H); foreach (var (x, z) in new[] { (-3f, 2.6f), (3f, 2.6f), (-3.2f, 5.6f), (3.2f, 5.6f) }) Kit.Light(new Vector3(x, 4.6f, z), new Color(0.88f, 0.95f, 1f), 1.8f, 8f);
        // the tank: ten metres by seven, a glass front between concrete posts, brown water to just below the brim
        float tw = TX, z1 = Depth - 0.02f, wl = Deck - 0.35f; foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (tw - 0.1f), Deck / 2, (TZ + z1) / 2), new Vector3(0.2f, Deck, z1 - TZ), con, 1f, true); Kit.Box(new Vector3(0, 0.25f, TZ + 0.1f), new Vector3(2 * tw - 0.41f, 0.5f, 0.2f), con, 1f, true); Kit.Box(new Vector3(0, Deck - 0.12f, TZ + 0.1f), new Vector3(2 * tw - 0.41f, 0.24f, 0.2f), con, 1f, true); foreach (float x in new[] { -1.6f, 1.6f }) Kit.Box(new Vector3(x, Deck / 2 + 0.13f, TZ + 0.1f), new Vector3(0.24f, Deck - 0.76f, 0.2f), con, 1f, true);
        var gl = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.62f, 0.55f, 0.16f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f }; foreach (float x in new[] { -3.2f, 0f, 3.2f }) { var g = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.94f, Deck - 0.76f, 0.05f) }, MaterialOverride = gl, Position = new Vector3(x, Deck / 2 + 0.13f, TZ + 0.1f) }; Root.AddChild(g); } Kit.Collider(new Vector3(0, Deck / 2, TZ + 0.1f), new Vector3(2 * tw, Deck, 0.18f));
        var murk = new StandardMaterial3D { AlbedoColor = new Color(0.17f, 0.15f, 0.08f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.25f }; for (int i = 0; i < 4; i++) { var w = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2 * tw - 0.42f, wl - 0.02f) }, MaterialOverride = murk, Position = new Vector3(0, wl / 2 + 0.01f, TZ + 0.5f + i * 1.7f) }; Root.AddChild(w); } var top = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(2 * tw - 0.42f, z1 - TZ - 0.22f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.19f, 0.11f, 0.82f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f }, Position = new Vector3(0, wl, (TZ + z1) / 2 + 0.1f) }; Root.AddChild(top); Kit.Light(new Vector3(0, 2.2f, TZ + 2.2f), new Color(0.75f, 0.85f, 0.5f), 1.6f, 6.5f, false, false);
        for (int i = 0; i < 4; i++) { var w = Model("worm153", new Vector3(0, 0.7f + 0.5f * i, TZ + 0.9f + 0.5f * (i % 3)), 0); _worms.Add(w); _wx.Add(i * 2.4f); }
        // the catwalk along its front, and the ramp up to it
        Kit.Box(new Vector3(0.9f, Deck - 0.04f, TZ - 0.62f), new Vector3(2 * tw - 1.8f, 0.08f, 1.2f), deck, 1.2f, true); float r0 = 1.0f, r1 = TZ - 1.22f; { float run = r1 - r0, len = Mathf.Sqrt(run * run + Deck * Deck); float px = tw + 0.02f - 1.22f; var ramp = new Node3D { Position = new Vector3(px + 0.62f, Deck / 2 - 0.045f, (r0 + r1) / 2), RotationDegrees = new Vector3(-Mathf.RadToDeg(Mathf.Atan2(Deck, run)), 0, 0) }; Root.AddChild(ramp); AnnexMesh.Box(ramp, Vector3.Zero, new Vector3(1.2f, 0.08f, len), deck); for (int i = 1; i < 22; i++) AnnexMesh.Box(ramp, new Vector3(0, 0.05f, -len / 2 + i * len / 22), new Vector3(1.16f, 0.02f, 0.05f), steel); foreach (int s in new[] { -1, 1 }) { AnnexMesh.Cyl(ramp, new Vector3(s * 0.57f, 1.0f, 0), 0.022f, len, steel, new Vector3(90, 0, 0), 12); for (int i = 0; i <= 5; i++) AnnexMesh.Cyl(ramp, new Vector3(s * 0.57f, 0.5f, -len / 2 + 0.05f + i * (len - 0.1f) / 5), 0.018f, 1.0f, steel, null, 10); } var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 }; body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.2f, 0.08f, len) } }); foreach (int s in new[] { -1, 1 }) body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.04f, 1.0f, len) }, Position = new Vector3(s * 0.6f, 0.54f, 0) }); ramp.AddChild(body); }
        foreach (float x in new[] { -3.0f, -0.4f, 2.2f, 4.6f }) foreach (float z in new[] { TZ - 0.1f, TZ - 1.14f }) if (z > TZ - 0.5f || x < 3) AnnexMesh.Cyl(Root, new Vector3(x, Deck + 0.5f, z), 0.018f, 1.0f, steel, null, 10); AnnexMesh.Cyl(Root, new Vector3(0.9f, Deck + 1.0f, TZ - 0.1f), 0.022f, 2 * tw - 1.9f, steel, new Vector3(0, 0, 90), 12); AnnexMesh.Cyl(Root, new Vector3(0.18f, Deck + 1.0f, TZ - 1.14f), 0.022f, 6.4f, steel, new Vector3(0, 0, 90), 12); AnnexMesh.Cyl(Root, new Vector3(-3.0f, Deck + 1.0f, TZ - 0.62f), 0.022f, 1.04f, steel, new Vector3(90, 0, 0), 12); Kit.Collider(new Vector3(0.9f, Deck + 0.55f, TZ - 0.08f), new Vector3(2 * tw - 1.8f, 1.1f, 0.04f)); Kit.Collider(new Vector3(0.18f, Deck + 0.55f, TZ - 1.18f), new Vector3(6.4f, 1.1f, 0.04f)); Kit.Collider(new Vector3(-3.02f, Deck + 0.55f, TZ - 0.62f), new Vector3(0.04f, 1.1f, 1.2f)); Kit.Collider(new Vector3(4.92f, Deck + 0.55f, TZ - 0.62f), new Vector3(0.04f, 1.1f, 1.2f)); foreach (float x in new[] { -2.9f, 0.6f }) AnnexMesh.Cyl(Root, new Vector3(x, Deck / 2 - 0.04f, TZ - 1.1f), 0.045f, Deck - 0.08f, steel, null, 16);
        Kit.Light(new Vector3(0.8f, Deck + 1.5f, TZ + 1.0f), new Color(0.45f, 0.25f, 1f), 1.5f, 5f, false, false); foreach (float x in new[] { -1.4f, 2.0f }) { var u = Model("uv153", new Vector3(x, Deck + 2.4f, TZ + 0.5f), 0); foreach (int s in new[] { -1, 1 }) AnnexMesh.Cyl(Root, new Vector3(x + s * 0.45f, (Deck + 2.43f + H) / 2, TZ + 0.47f), 0.01f, H - Deck - 2.46f, steel, null, 8); }
        // the wrong pipe
        _wheel = (Node3D)Model("valve153", Valve, -90).FindChild("Wheel", true, false)!; AnnexMesh.Cyl(Root, new Vector3((Valve.X + 0.34f + hw) / 2, 0.9f, Valve.Z), 0.085f, hw - Valve.X - 0.34f, steel, new Vector3(0, 0, 90), 26); Kit.Collider(new Vector3(Valve.X + 0.1f, 0.6f, Valve.Z), new Vector3(1.2f, 1.2f, 0.26f)); ClickBox(Valve + new Vector3(0, 1.1f, 0), new Vector3(0.26f, 0.3f, 0.26f), 2f, () => { _valve = !_valve; Sound("SFX\\Interact\\LeverFlip.ogg", Valve + Vector3.Up, 8); var tw0 = _wheel.CreateTween(); tw0.TweenProperty(_wheel, "rotation:y", _wheel.Rotation.Y + (_valve ? 9f : -9f), 1.4f); Say(_valve ? "You close it. It takes both hands. When it's shut, something on the other side of it tries it." : "You open it again. There's a rush of water, and not only water.", 6); if (Log) GD.Print($"[153] valve closed {_valve}"); });
        WallMount(Kit.Plate("PIPE 9\nNOT ON THE DRAWINGS.\nWHO OPENED THIS?", new Vector3(hw - 0.004f, 1.85f, Valve.Z - 0.6f), -90, 0.8f, AnnexPlates.Style.Caution), "153 pipe"); WallMount(Model("gauges153", new Vector3(-tw + 1.7f, 1.6f, TZ - 0.004f), 0), "153 gauges"); WallMount(Kit.Plate("READ EVERY 4 HOURS", new Vector3(-tw + 1.7f, 2.0f, TZ - 0.006f), 180, 0.6f, AnnexPlates.Style.Steel), "153 read"); WallMount(Kit.Plate("LOOK WHERE YOU STAND", new Vector3(-2.1f, 1.8f, WallT + 0.004f), 0, 0.8f, AnnexPlates.Style.Danger), "153 stand");
        Model("desk", new Vector3(-hw + 0.55f, 0, 2.6f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 2.6f), 88, 1f, true); Turn(Doc("Document SCP-153", DocText, new Vector3(-hw + 0.6f, 0.79f, 3.05f)), 84); Turn(Doc("Notes (Dr. Kovalanskaya)", Notes, new Vector3(-hw + 0.45f, 0.79f, 2.65f)), 97); CamFeed(new Vector3(hw - 0.4f, H - 1.1f, 0.6f), 140, 30, 0, new Vector3(-hw + 0.4f, 0.78f, 2.2f), 90); Item("UV Lamp", "uvlamp030", new Vector3(-hw + 0.8f, 0.79f, 1.98f)); Model("locker", new Vector3(-hw + 0.3f, 0, 0.95f), -90, true); Model("drain153", new Vector3(-3.6f, 0.003f, 4.1f), 0).Visible = !Annex.PhotoMode; { var p = Model("maw153", new Vector3(-3.6f, 0.003f, 4.1f), 0); p.Visible = Annex.PhotoMode; ((Node3D)p.FindChild("True", true, false)!).Visible = true; ((Node3D)p.FindChild("Lid", true, false)!).Visible = false; }
        ClickBox(new Vector3(-tw + 1.7f, 1.6f, TZ - 0.1f), new Vector3(0.42f, 0.24f, 0.08f), 2f, () => Say(_valve ? "Level steady. Number of worms, by weight: four. It has been four for a while now." : "Level: falling slightly. Number of worms, by weight: one fewer than on the last sheet, and one fewer than on the sheet before that.", 6)); Loop("SFX\\Ambient\\Room ambience\\fuelpump.ogg", new Vector3(0, 1, TZ + 2), 12, -12);
        for (int i = 0; i < Drains; i++) { var n = Model("drain153", new Vector3(-5 + i * 0.6f, -0.5f, 3), 0); n.Visible = false; _drains.Add((Vector3.Zero, n)); }
        for (int i = 0; i < Maws; i++) { var n = Model("maw153", new Vector3(-5 + i * 0.6f, -0.5f, 4), 0); n.Visible = false; var m = new Maw { N = n, Lid = (Node3D)n.FindChild("Lid", true, false)!, True = (Node3D)n.FindChild("True", true, false)! }; _maws.Add(m); var t = NpcHuman.AddThreat(n, false, null, () => m.At >= 0); t.Label = "153"; t.Nav = true; }
    }

    // ---------------------------------------------------------------- the drains

    /// <summary>Twelve drains, round this chamber and a few in the washrooms further off: beside the way people walk, not on doorsteps.</summary>
    void Place()
    {
        _placed = true; var home = Root.GlobalPosition; var doors = Facility.Doors.Select(d => d.GlobalPosition).ToList(); var kept = new List<Vector3>(); bool Good(Vector3 p) => doors.All(d => new Vector2(d.X - p.X, d.Z - p.Z).Length() > 1.9f || Mathf.Abs(d.Y - p.Y) > 3) && kept.All(k => k.DistanceTo(p) > 5);
        var pts = Facility.Waypoints.Select(b => new Vector3(b.X * K, b.Y * K, -b.Z * K)).ToList(); var wash = pts.Where(p => AnnexWorld.NearestRoom(A, p, 9)?.Template.Name is "room2toilets").OrderBy(_ => Rng.Next()).Take(4); foreach (var p in wash.Concat(pts.Where(p => p.DistanceTo(home) is > 7 and < 60 && Mathf.Abs(p.Y - home.Y) < 2.5f).OrderBy(_ => Rng.Next())))
        {
            if (kept.Count >= Drains) break; float a = Rnd(0, Mathf.Tau); for (int k = 0; k < 6; k++) { var q = p + new Vector3(Mathf.Cos(a + k), 0, Mathf.Sin(a + k)) * 0.75f; if (!Good(q) || !AnnexWorld.Clear(A, p + Vector3.Up * 0.5f, q + Vector3.Up * 0.5f)) continue; float f = AnnexWorld.Floor(A, q + Vector3.Up * 0.5f); if (Mathf.Abs(f - AnnexWorld.Floor(A, q + new Vector3(0.25f, 0.5f, 0))) > 0.01f || Mathf.Abs(f - AnnexWorld.Floor(A, q + new Vector3(-0.2f, 0.5f, 0.2f))) > 0.01f) continue; kept.Add(q with { Y = f }); break; }
        }
        // (the test wing, or a corner with nothing near it: this chamber's own floor and the hall outside)
        if (kept.Count < 4) foreach (var l in new[] { new Vector3(0.6f, 0, -1.6f), new Vector3(-4.2f, 0, -2.1f), new Vector3(1.2f, 0, 2.6f), new Vector3(5.6f, 0, -1.8f), new Vector3(-1.4f, 0, 5.0f), new Vector3(-9.5f, 0, -1.7f) }) { var q = W(l + Vector3.Up * 0.6f); if (kept.Any(k => k.DistanceTo(q) < 1.5f)) continue; float f = AnnexWorld.Floor(A, q); if (Mathf.Abs(f - Root.GlobalPosition.Y) < 0.3f) kept.Add(q with { Y = f }); }
        for (int i = 0; i < _drains.Count; i++) { if (i >= kept.Count) break; var n = _drains[i].n; _drains[i] = (kept[i], n); n.GlobalPosition = kept[i] + Vector3.Up * 0.003f; n.Visible = true; } if (kept.Count < Drains) { foreach (var d in _drains.Skip(kept.Count)) d.n.Visible = false; _drains.RemoveRange(kept.Count, _drains.Count - kept.Count); } if (Log) GD.Print($"[153] {_drains.Count} drains"); for (int i = 0; i < 2; i++) Come();
    }
    int _start => _drains.Count; bool Come() { var m = _maws.FirstOrDefault(x => x.At < 0); if (m == null || _start == 0) return false; return Into(m); }
    bool Into(Maw m, int at = -1)
    {
        var free = Enumerable.Range(0, _drains.Count).Where(i => _maws.All(w => w.At != i) && !Players.All.Any(p => p.GlobalPosition.DistanceTo(_drains[i].at) < 3)).ToList(); if (at < 0) { if (free.Count == 0) return false; at = free[Rng.Next(free.Count)]; } if (m.At >= 0) _drains[m.At].n.Visible = true; m.At = at; m.Shut = 0; m.Move = Rnd(150, 320); m.Passed.Clear(); _drains[at].n.Visible = false; m.N.Visible = true; m.N.GlobalPosition = _drains[at].at + Vector3.Up * 0.003f; m.N.Rotation = Vector3.Zero; if (Log) GD.Print($"[153] in drain {at}: {_maws.Count(w => w.At >= 0)}/{Maws}"); return true;
    }
    public override bool CanBreach => _placed && _maws.Any(m => m.At < 0); public override bool ForceBreach() { if (!CanBreach) return false; bool r = false; while (Come()) r = true; return r; }
    static bool Shown(Vector3 at) => AnnexWorld.UvAt is { } u && u.DistanceTo(at) < 5;
    void Look(PlayerController? p) { foreach (var m in _maws) { if (m.At < 0) continue; bool t = m.Shut <= 0 && (p is { WearingNightVision: > 0 } || Shown(m.N.GlobalPosition)); m.True.Visible = t; m.Lid.Visible = !t; } }
    public override void JoinerTick(float dt) => Look(Players.Local);

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; for (int i = 0; i < _worms.Count; i++) { _wx[i] += dt * (0.32f + 0.07f * i); float u = _wx[i], x = 2.6f * Mathf.Sin(u * 0.4f), d = Mathf.Cos(u * 0.4f); _worms[i].Position = new Vector3(x, 0.65f + 0.5f * i + 0.12f * Mathf.Sin(u), TZ + 0.75f + 0.45f * (i % 3) + 0.15f * Mathf.Sin(u * 0.7f)); _worms[i].Rotation = new Vector3(0.1f * Mathf.Sin(u * 1.3f), d * 0.2f, 0.08f * Mathf.Sin(u * 1.9f)); }
        if (Annex.PhotoMode) return; if (!_placed) { if (_t > 1.5f && Facility.Waypoints.Count > 0) Place(); return; } Look(Players.Local); if (!_valve && (_next -= dt) < 0) { _next = Every; if (Come()) SayNear(W(Valve + Vector3.Up), "Something long goes through the pipe, with a sound like a wet rope.", 5, 6); }
        bool scan = (_scan -= dt) < 0; if (scan) _scan = 0.12f; foreach (var m in _maws)
        {
            if (m.At < 0) continue; var at = _drains[m.At].at; if (m.Shut > 0) { m.Shut -= dt; m.N.Scale = new Vector3(1 + 0.03f * Mathf.Sin(_t * 9), 1 + 0.6f * Mathf.Abs(Mathf.Sin(_t * 3)), 1 + 0.03f * Mathf.Cos(_t * 9)); if (m.Shut <= 0) { m.N.Scale = Vector3.One; Into(m); } continue; } if ((m.Move -= dt) < 0) { if (Players.All.All(p => p.GlobalPosition.DistanceTo(at) > 9)) Into(m); else m.Move = 20; continue; } if (!scan) continue;
            if (Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && i.Visible && i.GlobalPosition.DistanceTo(at) < 0.34f) is { } it) { if (Log) GD.Print($"[153] takes {it.Data.Name}"); Gulp(at); SayNear(at, $"The drain shuts on the {it.Data.Name}. It isn't a drain. It swallows, and lies there looking like one again.", 6, 7); AnnexVoid.RemoveItem(A, it); m.Shut = Fed; continue; }
            foreach (var h in NpcHuman.All.ToList()) { if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Vanished || ScpAttack.NumberOf(h) != null) continue; float d = new Vector2(h.GlobalPosition.X - at.X, h.GlobalPosition.Z - at.Z).Length(); if (d > 0.45f || Mathf.Abs(h.GlobalPosition.Y - at.Y) > 1.6f || !m.Passed.Add(h.GetInstanceId()) || Rng.Next(5) > 1) continue; Gulp(at); SayNear(at, $"{h.Described} goes down through the floor. It takes about a second. There's a shoe.", 7, 12); if (Log) GD.Print($"[153] took {h.DisplayName}"); h.Vanish(); m.Shut = Fed; break; }
        }
    }
    void Gulp(Vector3 at) { Sound(AnnexMesh.AssetPath("snap153.wav"), L(at), 14); Sound(AnnexMesh.AssetPath("gurgle153.wav"), L(at), 12, 0.9f); }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode || !_placed) return; _free = Mathf.Max(0, _free - dt); if (Player.KillTimer < 0) { _grab = -1; return; } bool down = Player.UseDown || PlayerController.TestHold;
        if (_grab < 0)
        {
            _was = down; if (_free > 0) return; var g = Player.GlobalPosition; foreach (var m in _maws) { if (m.At < 0 || m.Shut > 0) continue; var at = _drains[m.At].at; float d = new Vector2(g.X - at.X, g.Z - at.Z).Length(); if (d < 0.29f && g.Y - at.Y is > -0.2f and < 1.3f) { _grab = 0; _pull = 0; _by = m; Gulp(at); Player.CameraShake = 8; Player.Injuries += 0.25f; Say("The drain has your foot. PULL. (Click, click, click!)", 3); if (Log) GD.Print("[153] has a player"); return; } } return;
        }
        if (_by is not { At: >= 0 } w) { _grab = -1; return; } _grab += dt; var c = _drains[w.At].at; Player.GlobalPosition = new Vector3(Mathf.Lerp(Player.GlobalPosition.X, c.X, 0.3f), Player.GlobalPosition.Y, Mathf.Lerp(Player.GlobalPosition.Z, c.Z, 0.3f)); Player.Velocity = Vector3.Zero; AnnexEffects.SpeedThisTick(0); Player.CameraShake = Mathf.Max(Player.CameraShake, 3); A.Ui.Progress("PULL FREE  -  CLICK", Mathf.Clamp(_pull / (float)Pulls, 0, 1)); if (down && !_was) { _pull++; Player.CameraShake = 6; } _was = down;
        if (_pull >= Pulls) { _grab = -1; _free = 4; w.Shut = 8; Player.Injuries += 0.55f; var away = -Player.GlobalBasis.Z; Player.Teleport(Player.GlobalPosition + AnnexStep(Player.GlobalPosition, away) + Vector3.Up * 0.05f, Player.Rotation.Y); Say("You leave a shoe behind, and some of what was in it.", 6); if (Log) GD.Print("[153] player got free"); return; }
        if (_grab > Hold) { _grab = -1; Gulp(c); w.Shut = Fed; Player.KillAs(DeathKind.Sink, c, "\"One orange jumpsuit, size L, and one shoe were recovered from the filter at Pump Station 2. The drain Subject D-9341 was last seen standing on is not on the drawings. It's also no longer there.\""); }
    }
    Vector3 AnnexStep(Vector3 at, Vector3 dir) { foreach (float a in new[] { 0f, 1.2f, -1.2f, 2.4f, -2.4f, 3.14f }) { var d = dir.Rotated(Vector3.Up, a) with { Y = 0 }; d = d.Normalized() * 0.8f; if (AnnexWorld.Clear(A, at, at + d * 1.4f)) return d; } return Vector3.Zero; }

    static readonly System.Globalization.CultureInfo Ci = System.Globalization.CultureInfo.InvariantCulture;
    public override void SaveLive(Dictionary<string, string> into) { if (_placed) into["Annex153.s"] = FormattableString.Invariant($"{(_valve ? 1 : 0)};{_next:0};") + string.Join("|", _drains.Select(d => FormattableString.Invariant($"{d.at.X:0.000},{d.at.Y:0.000},{d.at.Z:0.000}"))) + ";" + string.Join("|", _maws.Where(m => m.At >= 0).Select(m => FormattableString.Invariant($"{m.At},{m.Shut:0}"))); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex153.s", out var s) || s.Split(';') is not { Length: 4 } f) return; _valve = f[0] == "1"; _next = float.Parse(f[1], Ci); var ps = f[2].Split('|', StringSplitOptions.RemoveEmptyEntries); foreach (var m in _maws) { m.At = -1; m.N.Visible = false; } while (_drains.Count > ps.Length) { _drains[^1].n.Visible = false; _drains.RemoveAt(_drains.Count - 1); } for (int i = 0; i < _drains.Count; i++) { var v = ps[i].Split(',').Select(x => float.Parse(x, Ci)).ToArray(); var n = _drains[i].n; var at = new Vector3(v[0], v[1], v[2]); _drains[i] = (at, n); n.GlobalPosition = at + Vector3.Up * 0.003f; n.Visible = true; }
        _placed = true; int k = 0; foreach (var x in f[3].Split('|', StringSplitOptions.RemoveEmptyEntries)) { var v = x.Split(','); int at = int.Parse(v[0]); if (at >= _drains.Count || k >= _maws.Count) continue; Into(_maws[k], at); _maws[k++].Shut = float.Parse(v[1], Ci); }
    }
    public override string Describe() => $"drains {_drains.Count} occupied {string.Join(" ", _maws.Where(m => m.At >= 0).Select(m => $"{m.At}{(m.Shut > 0 ? $"(fed {m.Shut:0})" : "")}"))} valve {_valve} next {_next:0} grab {_grab:0.0} pulls {_pull} true seen {_maws.Count(m => m.At >= 0 && m.True.Visible)} injuries {Player.Injuries:0.0} kill {Player.KillTimer:0}";

    int _tst; NpcHuman? _tn; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 153 {arg}: {s}"); _tst++; Maw? m0 = _maws.FirstOrDefault(m => m.At >= 0); void On(float off = 0) { if (m0 != null) { var at = _drains[m0.At].at; Player.Teleport(at + new Vector3(off, 0.7f, 0), 0); } }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "stand": if (_tst == 5) { P(Describe()); On(); } if (_tst % 4 == 0) P(Describe()); break;
            case "free": if (_tst == 5) On(); if (_tst > 5 && _grab >= 0) _pull = Pulls; if (_tst % 4 == 0) P(Describe() + $" | {Messages.Text}"); break;
            case "bait": if (_tst == 5) { On(1.6f); var it = Item("SCP-500-01", "scp500", L(_drains[m0!.At].at + Vector3.Up * 0.1f)); it.Data.Picked = false; } if (_tst is 6 or 10) P(Describe()); if (_tst == 14) { Player.WearingNightVision = 1; m0!.Shut = 0; } if (_tst == 16) P("night vision: " + Describe()); break;
            case "npc": if (_tst == 5) { On(4); _tn = Human(NpcHuman.Kind.ClassD, L(_drains[m0!.At].at), 0, "D-1530"); _tn.State = 99; } if (_tst > 6 && _tn is { Vanished: false }) m0!.Passed.Clear(); if (_tst % 6 == 0) P(Describe() + $" vanished {_tn?.Vanished}"); break;
            case "valve": if (_tst == 4) { Player.Teleport(W(new Vector3(Valve.X, 0.7f, Valve.Z - 1.1f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 6) P(A.PressAt(W(Valve + new Vector3(0, 1.1f, 0)))); if (_tst == 8) { _next = 0.5f; } if (_tst is 7 or 12) P(Describe()); break;
            case "ramp": if (_tst == 1) Player.Teleport(W(new Vector3(TX - 0.58f, 0.7f, 0.7f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst > 2) PlayerController.TestWalk = true; if (_tst % 3 == 0) P($"at {PlayerLocal:0.00}"); if (_tst == 25) PlayerController.TestWalk = false; break;
        }
    }

    const string DocText = @"Item #: SCP-153

Object Class: Euclid

Special Containment Procedures: SCP-153 is kept in a tank ten metres by ten by five. The gauges are read every four hours. If the number of worms by weight is less than the number of worms on the last sheet, everybody is to look at the floor.

Description: SCP-153 is a worm, up to several metres in length and about as thick as a drainpipe. This is not a coincidence.

One end of it looks like the grate of a floor drain. It's very good: the right size, the right metal, even the screw heads. The rest of it is in the pipe.

It waits. When somebody stands on it, it opens. It takes less than three seconds.

It lives in towns. It likes washrooms, cellars and swimming baths. Nobody reports a drain.

It can be told from the real thing by ultraviolet light, by certain goggles, or by dropping something on it that you didn't want.

We have checked the drains on this site against the drawings. There are more drains than on the drawings.";

    const string Notes = @"(Dr. Kovalanskaya's notebook)

- They don't eat each other. They do take turns.

- Fed a football. It was very quiet afterwards for a minute and a half.

- Night-vision goggles: suddenly there are TEETH. Took them off. A drain. Put them on. Teeth. I did this for longer than was useful.

- If it gets you by the foot, don't scream, PULL. You've about two seconds and a half. Lebedev pulled. Lebedev is fine. Lebedev has asked for slippers.

- Pipe 9 isn't on the drawings. It isn't on the OLD drawings. It has a valve on it in our own red paint.

- I counted them today from the catwalk. I counted them again from the glass. I should like somebody else to count them.";
}
