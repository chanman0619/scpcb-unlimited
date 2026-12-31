using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-149's event room. Its ability: it breeds in people. Somebody stands with their face to the wall, humming, only it isn't them that hums. They
/// cough, and what they cough flies; then there's a cloud and nobody under it, and then there are two clouds. They come to warmth: in the middle of the
/// corridor hangs a lamp in a live cage, with a lever on either side.
/// </summary>
public sealed class Ev149 : EventRoom
{
    public override string Scp => "149"; public override string Zone => "HCZ";
    Scp149? It => Its<Scp149>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    static readonly Vector3 Lamp = new(1.7f, 1.95f, 7.8f); Vector3 Stand => Far ? new Vector3(-3.55f, 0, 7.0f) : new Vector3(-3.55f, 0, 8.6f); const float Down = 19;
    AnnexFigure _man = null!; StandardMaterial3D _coil = null!; OmniLight3D _warm = null!, _arc = null!; Node3D _heap = null!; Flung _speck = null!, _dead = null!, _spark = null!; Fader _hum = null!, _buzz = null!, _zap = null!;
    int _st, _n; float _stT, _t, _lure, _manF, _bend, _bendV, _cough, _next, _flash; bool _flip; readonly Vector3[] _p = new Vector3[2]; readonly float[] _burn = new float[2]; readonly bool[] _gone = new bool[2]; readonly float[] _size = new float[2]; readonly CpuParticles3D[] _haze = new CpuParticles3D[2];

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.46f, 0.48f, 0.49f), 0.55f, 0.4f); var dark = AnnexMesh.Solid(new Color(0.08f, 0.085f, 0.09f), 0.8f); var yellow = AnnexMesh.Solid(new Color(0.7f, 0.55f, 0.12f), 0.85f); var black = AnnexMesh.Solid(new Color(0.03f, 0.025f, 0.022f), 0.9f);
        foreach (float z in new[] { 2.2f, 13.4f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.9f, 1f, 0.92f), 1.7f, 9); Kit.Light(new Vector3(-2.3f, h - 0.15f, 7.8f), new Color(0.9f, 1f, 0.92f), 1.6f, 7.5f);
        // the lure: a hot coil in a cage of live wires, a tray under it
        AnnexMesh.Cyl(Root, new Vector3(Lamp.X, (Lamp.Y + 0.42f + h) / 2, Lamp.Z), 0.02f, h - Lamp.Y - 0.42f, steel, null, 10); AnnexMesh.Cyl(Root, new Vector3(Lamp.X, h - 0.03f, Lamp.Z), 0.12f, 0.06f, steel, null, 20); foreach (float y in new[] { -0.4f, 0.4f }) { AnnexMesh.Cyl(Root, Lamp + new Vector3(0, y, 0), 0.31f, 0.05f, dark, null, 26); AnnexMesh.Torus(Root, Lamp + new Vector3(0, y * 0.93f, 0), 0.31f, 0.012f, yellow, null); }
        for (int i = 0; i < 26; i++) { float a = i * Mathf.Tau / 26; AnnexMesh.Cyl(Root, Lamp + new Vector3(Mathf.Cos(a) * 0.29f, 0, Mathf.Sin(a) * 0.29f), 0.0045f, 0.76f, steel, null, 6); }
        _coil = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.13f, 0.09f), Roughness = 0.6f, EmissionEnabled = true, Emission = new Color(1f, 0.32f, 0.07f), EmissionEnergyMultiplier = 0 }; var pts = new Vector3[72]; for (int i = 0; i < pts.Length; i++) { float u = i / 71f, a = u * Mathf.Tau * 7; pts[i] = Lamp + new Vector3(Mathf.Cos(a) * 0.1f, -0.28f + 0.56f * u, Mathf.Sin(a) * 0.1f); } AnnexMesh.Inst(AnnexMesh.Tube(pts, _ => 0.013f, 7), _coil, Root, Vector3.Zero).Name = "Coil";
        AnnexMesh.Cyl(Root, new Vector3(Lamp.X, 0.42f, Lamp.Z), 0.46f, 0.03f, steel, null, 28); AnnexMesh.Torus(Root, new Vector3(Lamp.X, 0.44f, Lamp.Z), 0.46f, 0.02f, steel, null); AnnexMesh.Cyl(Root, new Vector3(Lamp.X, 0.21f, Lamp.Z), 0.05f, 0.4f, steel, null, 14); AnnexMesh.Cyl(Root, new Vector3(Lamp.X, 0.012f, Lamp.Z), 0.26f, 0.024f, dark, null, 24); Kit.Collider(new Vector3(Lamp.X, 0.9f, Lamp.Z), new Vector3(0.7f, 1.8f, 0.7f));
        _heap = new Node3D { Name = "Heap", Position = new Vector3(Lamp.X, 0.435f, Lamp.Z), Visible = false }; Root.AddChild(_heap); var rng = new Random(149); for (int i = 0; i < 90; i++) { float a = (float)rng.NextDouble() * Mathf.Tau, r = 0.4f * Mathf.Sqrt((float)rng.NextDouble()); AnnexMesh.Box(_heap, new Vector3(Mathf.Cos(a) * r, 0.004f + 0.02f * (1 - r / 0.4f), Mathf.Sin(a) * r), new Vector3(0.012f, 0.007f, 0.007f), black, new Vector3(0, a * 57, 0)); } AnnexMesh.MergeStatic(_heap, 0);
        _warm = Kit.Light(Lamp, new Color(1f, 0.42f, 0.14f), 0, 6.5f, false, false); _warm.Name = "Warm"; _warm.Visible = false; _arc = Kit.Light(Lamp + new Vector3(-0.35f, 0, 0), new Color(0.6f, 0.75f, 1f), 0, 5.5f, false, false); _arc.Name = "Arc"; _arc.Visible = false;
        foreach (int s in new[] { -1, 1 }) Lever("Lure" + s, s, s < 0 ? 5.4f : 10.2f, "HEAT LURE - LIVE CAGE", Light); foreach (int s in new[] { -1, 1 }) Kit.Plate("SCP-149 COMES TO WARMTH.\nBE COLDER THAN THE LAMP.", new Vector3(s * (hw - 0.006f), 1.85f, s < 0 ? 2.4f : 13.2f), s < 0 ? 90 : -90, 1.0f, AnnexPlates.Style.Caution);
        // along the walls: a bench, sprayers' lockers, rolls of netting
        Model("bench144", new Vector3(hw - 0.45f, 0, 4.4f), 90, true); foreach (float z in new[] { 11.9f, 12.86f }) Model("locker", new Vector3(-hw + 0.3f, 0, z), -90, true); var net = AnnexMesh.Solid(new Color(0.66f, 0.68f, 0.62f), 1f); foreach (var (y, z) in new[] { (0.12f, 0f), (0.12f, 0.26f), (0.335f, 0.13f) }) AnnexMesh.Cyl(Root, new Vector3(-hw + 0.75f, y, 4.0f + z), 0.12f, 1.3f, net, new Vector3(0, 0, 90), 16);
        Model("trap149", new Vector3(-1.4f, h, 5.0f), 20); Model("trap149", new Vector3(2.9f, h, 11.2f), 80);
        _man = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210); _man.Name = "Host"; Root.AddChild(_man); _man.Patch("1492"); _man.Visible = false;
        // the thick of it: many more of them than one swarm of SCP-149's shows, and the dark they make together
        var smut = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(ScpcbD.Core.GamePaths.Resolve("GFX\\smoke2.png")), AlbedoColor = new Color(0.02f, 0.015f, 0.012f, 0.34f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, CullMode = BaseMaterial3D.CullModeEnum.Disabled }; var fly = new QuadMesh { Size = new Vector2(0.012f, 0.008f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.03f, 0.022f, 0.02f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, CullMode = BaseMaterial3D.CullModeEnum.Disabled } };
        for (int i = 0; i < 2; i++)
        {
            var c = _haze[i] = new CpuParticles3D { Name = "Haze" + i, Visible = false, Amount = 26, Lifetime = 1.3f, Preprocess = 1.3f, LocalCoords = true, Mesh = new QuadMesh { Size = Vector2.One * 0.75f, Material = smut }, EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.3f, Gravity = Vector3.Zero, Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 0.05f, InitialVelocityMax = 0.35f, AngleMin = 0, AngleMax = 360, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ColorRamp = new Gradient { Offsets = new[] { 0f, 0.3f, 0.7f, 1f }, Colors = new[] { new Color(1, 1, 1, 0), Colors.White, Colors.White, new Color(1, 1, 1, 0) } } }; Root.AddChild(c);
            c.AddChild(new CpuParticles3D { Amount = 620, Lifetime = 1.1f, Preprocess = 1.1f, LocalCoords = true, Mesh = fly, EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.5f, Gravity = Vector3.Zero, Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 0.2f, InitialVelocityMax = 1.0f, OrbitVelocityMin = 0, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        Node3D Fly() { var n = new Node3D(); AnnexMesh.Box(n, Vector3.Zero, new Vector3(0.012f, 0.007f, 0.007f), black); return n; } _speck = Throws(26, Fly); _dead = Throws(60, Fly, 0.05f, true); var hot = AnnexMesh.Solid(new Color(0.7f, 0.85f, 1f), 0.6f, 0, 4f); _spark = Throws(16, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.007f, hot); return n; }, 0.3f);
        _hum = Drone("ev149_hum.wav", new Vector3(-3.5f, 1.5f, 8.6f), 16, -3); _buzz = Drone("ev149_swarm.wav", new Vector3(-3, 1.5f, 8), 22, 1); _zap = Drone("ev149_zap.wav", Lamp, 24, 1);
    }
    void Light() { if (_lure > 0) return; _lure = 11; Hear("ev149_lamp.wav", Lamp, 20); if (Now != Phase.Running) Say("The coil in the cage begins to glow. The wires round it hum.", 3); }

    protected override void Tell() { Send(0, _manF, _bend, _st == 0 ? 1 : 0); Send(1, _lure, _t % 100, _flash); }
    protected override void Hears(bool running) { if (!running) { if (_manF > 0) { _manF = Down; Pose(0); } return; } _manF = Told(0).X; _bend = Told(0).Y; _lure = Told(1).X; _t = Told(1).Y; _flash = Told(1).Z; Glow(); Pose(Told(0).Z); }
    /// <summary>The one by the wall: swaying; doubled up with both hands over their mouth; and their fall.</summary>
    void Pose(float up)
    {
        if (!_man.Visible) return; if (_manF > 0) { _man.SetFrame(_manF); return; } _flip = !_flip; _man.SetFrame(_flip ? 210 : 210.001f); if (up <= 0) return;
        var f = -_man.GlobalBasis.Z.Normalized(); var r = f.Cross(Vector3.Up).Normalized(); var sway = r * 0.05f * Mathf.Sin(_t * 1.3f) + f * 0.03f * Mathf.Sin(_t * 0.9f); var dir = (Vector3.Up + sway + f * 0.95f * _bend).Normalized();
        _man.AimWorld(new[] { "spine1" }, new[] { "neck" }, dir); _man.AimWorld(new[] { "neck" }, new[] { "head" }, (dir + f * (0.25f + 0.5f * _bend)).Normalized());
        var m = _man.BoneWorld("head") + f * 0.15f + Vector3.Up * 0.02f; _man.HandsTo(m - r * 0.04f, m + r * 0.04f + Vector3.Down * 0.03f, r, Mathf.Clamp(_bend * 2.4f, 0, 1));
    }
    void Glow() { float k = Mathf.Min(1, (11 - _lure) / 0.8f) * Mathf.Min(1, _lure / 0.8f); if (_lure <= 0) k = 0; _coil.EmissionEnergyMultiplier = 3.2f * k; _warm.Visible = k > 0.01f; _warm.LightEnergy = 2.4f * k; _arc.Visible = _flash > 0.02f; _arc.LightEnergy = 5 * _flash; }
    protected override void Idle(float dt) { _t += dt; _lure = Mathf.Max(0, _lure - dt); _flash = Mathf.MoveToward(_flash, 0, dt * 7); Glow(); }
    void Haze() { for (int i = 0; i < 2; i++) { bool on = Now == Phase.Running && !_gone[i] && _size[i] > 0.12f && _st > 0; if (_haze[i].Visible != on) _haze[i].Visible = on; if (!on) continue; _haze[i].Position = _p[i]; _haze[i].Scale = Vector3.One * _size[i]; } }
    void Go(int s) { _st = s; _stT = 0; }
    protected override void Begin()
    {
        Go(0); It!.EvHide(); _n = 0; _manF = _bend = _bendV = 0; _cough = 1.5f; for (int i = 0; i < 2; i++) { _gone[i] = false; _burn[i] = _size[i] = 0; } _man.Visible = true; _man.Position = Stand; _man.Rotation = new Vector3(0, Mathf.Pi / 2, 0); if (_hum.S != null) _hum.S.Position = Stand + Vector3.Up * 1.5f;
        Say("Somebody is standing with their face to the wall, humming. It isn't a tune.", 4);
    }
    Vector3 Mouth => L(_man.BoneWorld("head")) + new Vector3(-0.14f, 0.02f, 0);

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _stT; _stT += dt; bool At(float t) => s0 < t && _stT >= t; var me = PlayerLocal; var head = me with { Y = Mathf.Max(0.9f, me.Y + 0.35f) };
        switch (_st)
        {
            case 0:   // three coughs, each worse, and something comes out with every one
                _hum.Want = Mathf.Min(1, 0.35f + _stT / 5); if ((_cough -= dt) <= 0 && _n < 3) { Hear($"ev149_cough_{_n}.wav", Mouth, 20); _bendV = 5.2f + _n * 1.6f; _n++; _cough = 1.35f; int k = _n; After(0.12f, () => { _speck.Go(Mouth, 0.5f + 0.5f * k, 0.7f); it.EvAt(0, W(Mouth + new Vector3(0.1f, 0.05f, 0)), 0.1f * k); _size[0] = 0.1f * k; }); }
                _bendV += (-_bend * 34 - _bendV * 5.5f) * dt; _bend = Mathf.Clamp(_bend + _bendV * dt, -0.12f, 1); if (_size[0] > 0) it.EvAt(0, W(Mouth + new Vector3(0.12f, 0.1f + 0.05f * Mathf.Sin(_t * 5), 0.1f * Mathf.Sin(_t * 3))), _size[0]); if (_n == 3 && _cough < 0.1f) { Go(1); Hear("ev149_burst.wav", Mouth, 28); _p[0] = Mouth; }
                break;
            case 1:   // it all comes at once; they go down under it
                _hum.Want = 0; _buzz.Want = Mathf.Min(1, _stT); _manF = Mathf.Clamp(1 + (_stT - 0.35f) * 13, 1, Down); if (_stT < 0.35f) { _manF = 0; _bend = 1; } if (At(0.1f) || At(0.35f) || At(0.6f)) _speck.Go(Mouth, 1.6f, 1.5f); if (At(1.5f)) Hear("ev149_fall.wav", Stand, 20);
                _size[0] = Mathf.Lerp(0.3f, 1.15f, Ease(_stT / 2.6f)); _p[0] = _p[0].Lerp(Stand + new Vector3(0.9f, 1.55f, 0), Mathf.Min(1, dt * 1.6f)); it.EvAt(0, W(_p[0]), _size[0]); if (_stT > 3.2f) { Go(2); Say("There's nobody humming now. There's just the hum.", 4); } break;
            case 2:   // one cloud, and then it's two
                _p[1] = _p[0]; if (At(0.4f)) Hear("ev149_split.wav", _p[0], 22); if (_stT > 0.4f) { float u = Ease((_stT - 0.4f) / 1.4f); var c = Stand + new Vector3(0.9f, 1.55f, 0); _p[0] = c + new Vector3(0.3f * u, 0.1f * u, 0.9f * u); _p[1] = c + new Vector3(0.3f * u, 0, -0.9f * u); _size[0] = Mathf.Lerp(1.15f, 0.9f, u); _size[1] = Mathf.Lerp(0.2f, 0.9f, u); it.EvAt(1, W(_p[1]), _size[1]); }
                it.EvAt(0, W(_p[0]), _size[0]); if (_stT > 2.1f) Go(3); break;
            case 3:   // to whatever is warmest
            {
                bool any = false; float zap = 0; Vector3 near = _p[0]; float nd = 99;
                for (int i = 0; i < 2; i++)
                {
                    if (_gone[i]) continue; any = true; bool hot = _lure > 0.6f && _lure < 10.4f; var to = hot ? Lamp + new Vector3(0, 0.06f * Mathf.Sin(_t * 9 + i), 0) : head + new Vector3(Mathf.Sin(_t * 1.9f + i * 3) * 0.5f, 0.12f * Mathf.Sin(_t * 2.7f + i), Mathf.Cos(_t * 1.6f + i * 3) * 0.5f) * Mathf.Clamp(_p[i].DistanceTo(head) - 0.5f, 0, 1);
                    var d = to - _p[i]; float l = d.Length(), v = hot ? 2.6f : 1.75f; if (l > 0.02f) _p[i] += d / l * Mathf.Min(l, v * dt); if (_p[0].DistanceTo(_p[1]) is > 0.001f and < 0.7f && !hot && !_gone[1 - i]) _p[i] += (_p[i] - _p[1 - i]).Normalized() * 0.6f * dt;
                    if (l < nd) { nd = l; near = _p[i]; } if (hot && l < 0.4f)
                    {
                        zap = 1; float b0 = _burn[i]; _burn[i] += dt; _size[i] = 0.9f * (1 - 0.75f * Ease(_burn[i] / 2.2f)); if (Rng.NextDouble() < dt * 13) _flash = 0.5f + 0.5f * (float)Rng.NextDouble(); if ((int)(b0 / 0.4f) != (int)(_burn[i] / 0.4f)) { _dead.Go(Lamp + Vector3.Down * 0.3f, 0.5f, 0.55f); _spark.Go(Lamp, 1.2f, 1.1f); }
                        if (_burn[i] >= 2.2f) { _gone[i] = true; _heap.Visible = true; it.EvKill(i); Hear("ev149_pop.wav", Lamp, 24); continue; }
                    }
                    else if (_p[i].DistanceTo(head) < 0.8f && Player.KillTimer >= 0) it.EvBite(i, dt); it.EvAt(i, W(_p[i]), _size[i]);
                }
                _zap.Want = zap; _buzz.Want = any ? 1 : 0; if (_buzz.S != null) _buzz.S.Position = near; if (!any) { Say("The wires tick as they cool. The tray under the lamp is black, and none of it moves.", 5); return false; } return _stT < 45 && Player.KillTimer >= 0;
            }
        }
        Pose(_st == 0 || _st == 1 ? 1 : 0); Haze(); return true;
    }
    protected override void End(bool left) { _hum.Want = _buzz.Want = _zap.Want = 0; foreach (var c in _haze) c.Visible = false; _manF = Down; Pose(0); It?.EvEnd(Gone()); }
    protected override void Aftermath() { _man.Visible = true; _man.Position = Stand; _man.Rotation = new Vector3(0, Mathf.Pi / 2, 0); _manF = Down; Pose(0); }
    protected override void Again() { _man.Visible = false; _manF = 0; _heap.Visible = false; _dead.Hide(); _lure = 0; }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("lamp") && _st == 3 && _stT > 2) Light(); GD.Print($"[evtest] 149 part {_st} {_stT:0.0}s coughs {_n} frame {_manF:0} clouds {_p[0]:0.0} {_size[0]:0.0} {_gone[0]} / {_p[1]:0.0} {_size[1]:0.0} {_gone[1]} lure {_lure:0.0}"); }
}
