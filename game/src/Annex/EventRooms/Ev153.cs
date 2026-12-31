using System;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-153's event room. Its ability: it's a drain, till you stand on it. A wet corridor with a dozen drains in the floor, and a cleaner walking away
/// from you down the middle of it, who gets as far as the ninth. Then all of them gurgle. The worms are the real ones, and they change places in the
/// dark. A lever at either end lights the ultraviolet tubes: for a few seconds you can see which have teeth.
/// </summary>
public sealed class Ev153 : EventRoom
{
    public override string Scp => "153"; public override string Zone => "HCZ";
    Scp153? It => Its<Scp153>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    protected override float StartAt => 1.8f;
    // (each has its opposite: the corridor is the same from either end, D(i))
    static readonly Vector2[] Spot = { new(-1.8f, 4.2f), new(0.6f, 4.2f), new(-0.5f, 5.8f), new(2.2f, 5.8f), new(-2.4f, 7.2f), new(1.2f, 7.2f), new(-1.2f, 8.4f), new(2.4f, 8.4f), new(-2.2f, 9.8f), new(0.5f, 9.8f), new(-0.6f, 11.4f), new(1.8f, 11.4f) };
    static Vector3 Pl(int i) => new(Spot[i].X, 0, Spot[i].Y); int D(int i) => Far ? 11 - i : i;
    readonly Node3D[] _drain = new Node3D[12]; readonly StandardMaterial3D[] _tube = new StandardMaterial3D[2]; readonly OmniLight3D[] _uvL = new OmniLight3D[3]; AnnexFigure _man = null!; Node3D _mop = null!; Flung _spurt = null!, _splash = null!; Fader _trickle = null!, _uvHum = null!, _whistle = null!;
    static Ev153? _me; int _st, _moves; float _stT, _t, _uv, _next, _manF, _arms, _gape; Vector3 _at; bool _flip;
    internal static bool Lit(Vector3 w) => _me is { } m && GodotObject.IsInstanceValid(m.Root) && m._uv is > 0.3f and < 6.6f && m.L(w) is var l && Mathf.Abs(l.X) < 4.6f && l.Z is > 0 and < 15.6f && Mathf.Abs(l.Y) < 1;

    public override void Build()
    {
        _me = this; float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.42f, 0.45f, 0.46f), 0.5f, 0.45f); var pipe = AnnexMesh.Solid(new Color(0.26f, 0.35f, 0.33f), 0.7f); var red = AnnexMesh.Solid(new Color(0.5f, 0.1f, 0.07f), 0.7f);
        foreach (float z in new[] { 2.2f, 7.8f, 13.4f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.86f, 0.97f, 1f), 1.75f, 9.5f);
        for (int i = 0; i < 12; i++) { var n = _drain[i] = Model("drain153", Pl(i) + new Vector3(0, 0.003f, 0), i * 45); n.Name = "Drain" + i; AnnexMesh.MergeStatic(n, 2); }
        // what stands on the floor: thin sheets of water, in the low places between them
        var wet = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.13f, 0.14f, 0.42f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.04f, MetallicSpecular = 0.9f, AlbedoTexture = Pool() }; foreach (var (x, z, s) in new[] { (-3.1f, 5.4f, 2.2f), (1.6f, 4.9f, 1.5f), (-0.4f, 7.3f, 2.0f), (3.2f, 7.1f, 1.8f), (-3.3f, 8.6f, 1.6f), (0.7f, 8.6f, 1.5f), (-1.0f, 10.2f, 1.9f), (3.1f, 10.6f, 2.2f) }) Root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(s, s * 0.8f) }, MaterialOverride = wet, Position = new Vector3(x, 0.0016f + 0.0002f * x, z), RotationDegrees = new Vector3(0, x * 40, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // the pipes that feed it, a hose reel, the ultraviolet tubes
        foreach (int s in new[] { -1, 1 }) { AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.16f), 3.3f, Depth / 2), 0.09f, Depth - 0.1f, pipe, new Vector3(90, 0, 0), 16); for (int k = 0; k < 6; k++) AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.16f), 3.3f, 1.4f + k * 2.56f), 0.112f, 0.06f, steel, new Vector3(90, 0, 0), 16); foreach (float z in new[] { 5.0f, 10.6f }) { AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.16f), 1.62f, z), 0.045f, 3.2f, pipe, null, 12); AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.16f), 0.02f, z), 0.08f, 0.04f, steel, null, 14); } }
        for (int i = 0; i < 2; i++) { var m = _tube[i] = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.26f, 0.4f), Roughness = 0.4f, EmissionEnabled = true, Emission = new Color(0.4f, 0.16f, 1f), EmissionEnergyMultiplier = 0 }; float x = i == 0 ? -1.6f : 1.6f; Kit.Box(new Vector3(x, h - 0.05f, Depth / 2), new Vector3(0.16f, 0.07f, 8.6f), steel, 1f, false); for (int k = 0; k < 4; k++) AnnexMesh.Cyl(Root, new Vector3(x, h - 0.12f, 4.65f + k * 2.1f), 0.024f, 1.9f, m, new Vector3(90, 0, 0), 12); }
        for (int i = 0; i < 3; i++) { _uvL[i] = Kit.Light(new Vector3(0, h - 0.4f, 4.8f + i * 3), new Color(0.42f, 0.2f, 1f), 0, 7, false, false); _uvL[i].Name = "Uv" + i; _uvL[i].Visible = false; }
        AnnexMesh.Torus(Root, new Vector3(hw - 0.12f, 1.4f, 12.9f), 0.26f, 0.05f, red, new Vector3(0, 0, 90)); AnnexMesh.Torus(Root, new Vector3(hw - 0.2f, 1.4f, 12.9f), 0.24f, 0.05f, red, new Vector3(0, 0, 90)); AnnexMesh.Cyl(Root, new Vector3(hw - 0.12f, 1.4f, 12.9f), 0.08f, 0.24f, steel, new Vector3(0, 0, 90), 16);
        foreach (int s in new[] { -1, 1 }) { float z = s < 0 ? 2.9f : 12.2f; Lever("Uv" + s, s, z, "ULTRAVIOLET", Shine); Kit.Plate("COUNT THE DRAINS.\nTHERE SHOULD BE SEVEN.", new Vector3(s * (hw - 0.006f), 1.85f, s < 0 ? 1.7f : 13.9f), s < 0 ? 90 : -90, 1.0f, AnnexPlates.Style.Caution); }
        Model("bucket098", new Vector3(-3.7f, 0, 6.6f), 30, true); _mop = Model("mop116", new Vector3(3.5f, 0, 9.4f), 0);
        _man = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 236); _man.Name = "Cleaner"; Root.AddChild(_man); _man.Patch("1537"); _man.Visible = false;
        var w = AnnexMesh.Solid(new Color(0.42f, 0.46f, 0.44f), 0.08f); Node3D Drop(float r) { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, r, w); return n; } _spurt = Throws(14, () => Drop(0.011f)); _splash = Throws(34, () => Drop(0.016f));
        _trickle = Drone("ev153_trickle.wav", new Vector3(-4, 1, 5), 15, -6); _uvHum = Drone("ev153_uv.wav", new Vector3(0, 3.4f, 7.8f), 18, -4); _whistle = Drone("ev153_whistle.wav", new Vector3(0, 1.6f, 7), 20, -3);
    }
    static Texture2D? _pool; static Texture2D Pool() => _pool ??= new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0), Gradient = new Gradient { Offsets = new[] { 0f, 0.72f, 0.97f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0.9f), new Color(1, 1, 1, 0) } } };

    void Shine() { if (_uv > 0) { Say("The tubes are still warm.", 2); return; } _uv = 7; Hear("ev153_tubes.wav", new Vector3(0, 3.4f, 7.8f), 24); }
    void Glow() { float k = _uv <= 0 ? 0 : Mathf.Min(1, (7 - _uv) / 0.5f) * Mathf.Min(1, _uv / 0.6f); if (_uv > 6.4f) k *= Mathf.Sin(_uv * 90) > 0 ? 1 : 0.2f; foreach (var m in _tube) m.EmissionEnergyMultiplier = 3 * k; foreach (var l in _uvL) { l.Visible = k > 0.01f; l.LightEnergy = 2.6f * k; } _uvHum.Want = k > 0.4f ? 1 : 0; }
    protected override void Tell() { Send(0, _uv, _manF, _arms); Send(1, _t % 100, 0, 0); }
    protected override void Hears(bool running) { _uv = running ? Told(0).X : 0; _manF = Told(0).Y; _arms = Told(0).Z; _t = Told(1).X; Glow(); Pose(); }
    void Pose()
    {
        if (!_man.Visible) return; if (_arms <= 0.01f) { _man.SetFrame(_manF); return; } _flip = !_flip; _man.SetFrame(_flip ? 210 : 210.001f); _man.Reach(Vector3.Up + Vector3.Forward * 0.5f * Mathf.Sin(_t * 13), _arms, 0.55f + 0.35f * Mathf.Sin(_t * 17)); _man.AimWorld(new[] { "spine1" }, new[] { "neck" }, new Vector3(0.22f * Mathf.Sin(_t * 11), 1, 0.2f * Mathf.Cos(_t * 9)).Normalized());
    }
    protected override void Idle(float dt) { _t += dt; _trickle.Want = 1; _uv = Mathf.Max(0, _uv - dt); Glow(); }
    void Go(int s) { _st = s; _stT = 0; }
    protected override void Begin()
    {
        Go(0); var it = It!; it.EvOpen(_drain); _moves = 0; _next = 5; _arms = _gape = 0; _manF = 236; _at = In(-1.0f, 6.4f); _man.Visible = true; it.EvMaw(0, D(9)); int[] first = { 2, 5, 8, 10 }; for (int i = 1; i < it.EvMaws; i++) it.EvMaw(i, i <= first.Length ? D(first[i - 1]) : -1);
        Say("A cleaner, going the other way, whistling.", 3);
    }
    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _stT; _stT += dt; bool At(float t) => s0 < t && _stT >= t; var hole = Pl(D(9));
        switch (_st)
        {
            case 0:   // down the corridor, and on to it
            {
                _whistle.Want = 1; var d = hole - _at; float l = d.Length(); if (l > 0.03f) _at += d / l * Mathf.Min(l, 1.25f * dt); _man.Position = _at; if (l > 0.1f) _man.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0); _manF += 0.55f * ft; if (_manF > 260) _manF -= 24; if (_whistle.S != null) _whistle.S.Position = _at + Vector3.Up * 1.6f;
                if (l < 0.05f) { Go(1); _whistle.Cut(); Hear("ev153_take.wav", hole, 30); Scream(hole + Vector3.Up); it.EvGulp(W(hole)); _splash.Go(hole, 2.6f, 1.6f); if (PlayerInside) Player.CameraShake = Mathf.Max(Player.CameraShake, 2); } break;
            }
            case 1:   // to the waist at once; then by jerks; then all of them
            {
                _arms = Ease(_stT / 0.25f); float y = -0.95f * Back(Mathf.Min(1, _stT / 0.22f), 1.1f); foreach (float j in new[] { 0.85f, 1.35f, 1.8f }) y -= 0.16f * Ease((_stT - j) / 0.12f); y -= 1.1f * In2((_stT - 2.2f) / 0.4f); _gape = Hold(_stT, 0.0f, 2.5f, 0.15f); it.EvGape(0, _gape + 0.12f * Mathf.Sin(_t * 20) * _gape); _man.Position = hole + new Vector3(0.03f * Mathf.Sin(_t * 23), y, 0.03f * Mathf.Sin(_t * 19)); _man.Rotation += new Vector3(0, dt * 1.4f * Mathf.Sin(_t * 6), 0);
                if (At(0.85f) || At(1.35f) || At(1.8f)) { _splash.Go(hole, 1.5f, 1.0f); Hear("ev153_jerk.wav", hole, 22); } if (At(2.5f)) { _splash.Go(hole, 2.2f, 1.3f); Hear("ev153_shut.wav", hole, 26); } if (_stT > 2.7f) { _man.Visible = false; it.EvGape(0, 0); Go(2); } break;
            }
            case 2: if (At(0.7f)) Say("The drain closes. It looks just like the others.", 4); if (_stT > 0.9f && (int)(_stT / 0.16f) != (int)(s0 / 0.16f)) { int k = (int)(_stT / 0.16f) - 6; if (k is >= 0 and < 12) { _spurt.Go(Pl(D(k)) + Vector3.Up * 0.02f, 1.4f, 0.4f); if (k % 2 == 0) Hear($"ev153_gurg_{k / 2 % 3}.wav", Pl(D(k)), 16); } } if (_stT > 3.2f) { Go(3); Say("Then every drain in the corridor gurgles, one after another.", 4); } break;
            case 3:   // they lie there. Now and then, when it's dark, one is somewhere else
                if ((_next -= dt) <= 0) { if (_uv > 0) { _next = 1; break; } _next = Rnd(4.5f, 7); Shift(it); } if (Along > Depth - 2.4f && !it.EvHas) return false; if (Player.KillTimer < 0) return _stT < 3; return _stT < 75 || it.EvHas;
        }
        Pose(); return true;
    }
    /// <summary>One of them goes from its drain to another; a little water jumps at either end.</summary>
    void Shift(Scp153 it)
    {
        int i = Rand(0, it.EvMaws - 1); if (it.EvFed(i) || it.EvHas) return; int was = it.EvUnder(i); var me = PlayerLocal with { Y = 0 }; var free = Enumerable.Range(0, 12).Where(d => Pl(d).DistanceTo(me) > 1.5f && Enumerable.Range(0, it.EvMaws).All(k => it.EvUnder(k) != d)).ToList(); if (free.Count == 0) return; int to = free[Rng.Next(free.Count)];
        it.EvMaw(i, -1); if (was >= 0) { _spurt.Go(Pl(was) + Vector3.Up * 0.02f, 1.2f, 0.35f); Hear($"ev153_gurg_{_moves % 3}.wav", Pl(was), 16); } _moves++; After(0.8f, () => { if (Now != Phase.Running) return; it.EvMaw(i, to); _spurt.Go(Pl(to) + Vector3.Up * 0.02f, 1.6f, 0.45f); Hear($"ev153_gurg_{_moves % 3}.wav", Pl(to), 18); });
    }
    protected override void End(bool left) { _whistle.Want = 0; _man.Visible = false; It?.EvEnd(); }
    protected override void Again() { _man.Visible = false; _uv = 0; }
    protected override void TestStep(int step, string arg, Action<float> to)
    {
        if (arg.Contains("uv") && _st == 3 && _uv <= 0) Shine(); if (arg.Contains("foot") && _st == 3 && It is { } q && !q.EvHas && _stT < 4) { int d = q.EvUnder(1); if (d >= 0) Player.Teleport(W(Pl(d) + Vector3.Up * 0.7f), Player.Rotation.Y); } if (arg.Contains("walk") && _st == 3) to(Mathf.Min(14, Along + 0.7f));
        GD.Print($"[evtest] 153 part {_st} {_stT:0.0}s man {_man.Position:0.0} moves {_moves} uv {_uv:0.0} under {string.Join(",", Enumerable.Range(0, It!.EvMaws).Select(i => It!.EvUnder(i)))} has {It!.EvHas}");
    }
}
