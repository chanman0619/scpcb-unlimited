using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-165's event room. Its ability: it comes to footsteps, and what it goes over is gone. Sand runs out of a vent on to somebody asleep under it, and
/// when it moves on there are two boots. Then it lies still, and listens. Stand still and it goes by. Run, and it's after you. There's a tamping machine
/// at either side, with a lever across from it: that walks much louder than you do.
/// </summary>
public sealed class Ev165 : EventRoom
{
    public override string Scp => "165"; public override string Zone => "HCZ";
    Scp165? It => Its<Scp165>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    static readonly Vector3 Vent = new(1.3f, 3.35f, 7.8f); static readonly Vector3[] Tamp = { new(3.55f, 0, 4.2f), new(-3.55f, 0, 11.4f) }; const float Down = 19;
    AnnexFigure _man = null!; Node3D _bed = null!, _boots = null!, _grille = null!, _fall = null!; readonly Node3D[] _ram = new Node3D[2]; readonly float[] _on = new float[2]; CpuParticles3D _grains = null!; ShaderMaterial _stream = null!; Fader _pour = null!, _hiss = null!; Flung _dust = null!;
    int _st; float _stT, _t, _run, _size, _v, _still, _sank; Vector3 _p, _dir; static Shader? _sh;
    const string Stream = @"shader_type spatial; render_mode cull_disabled, shadows_disabled; uniform float amount = 0.0;
float h(vec2 p){ return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); } float n(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h(i), h(i + vec2(1, 0)), f.x), mix(h(i + vec2(0, 1)), h(i + vec2(1, 1)), f.x), f.y); }
void fragment(){ vec2 q = vec2(UV.x * 26.0, UV.y * 5.0 - TIME * 4.2); float a = n(q) * 0.6 + n(q * vec2(2.7, 2.0)) * 0.4; float g = h(floor(vec2(UV.x * 220.0, UV.y * 160.0 - floor(TIME * 60.0) * 7.0))); float edge = abs(dot(normalize(NORMAL), normalize(VIEW))); if (a * 0.75 + g * 0.45 > amount * (0.22 + 0.72 * edge * edge)) discard; ALBEDO = mix(vec3(0.42, 0.31, 0.19), vec3(0.68, 0.53, 0.34), g); ROUGHNESS = 1.0; }";

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var tin = AnnexMesh.Solid(new Color(0.46f, 0.46f, 0.44f), 0.6f, 0.35f); var dark = AnnexMesh.Solid(new Color(0.02f, 0.018f, 0.016f), 1f); var steel = AnnexMesh.Solid(new Color(0.34f, 0.35f, 0.36f), 0.55f, 0.4f); var yellow = AnnexMesh.Solid(new Color(0.7f, 0.52f, 0.1f), 0.85f); var grit = AnnexMesh.Solid(new Color(0.55f, 0.43f, 0.28f), 1f); var boot = AnnexMesh.Solid(new Color(0.06f, 0.055f, 0.05f), 0.8f);
        foreach (float z in new[] { 2.2f, 13.4f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.9f, 0.75f), 1.0f, 8); Kit.Light(new Vector3(-0.6f, h - 0.15f, 7.8f), new Color(1f, 0.88f, 0.72f), 0.95f, 7.5f);
        // the duct under the ceiling, and the vent in it with its grille hanging by a screw
        Kit.Box(new Vector3(Vent.X, h - 0.22f, Depth / 2), new Vector3(0.9f, 0.43f, Depth - 0.1f), tin, 1.2f, false); for (int k = 0; k < 7; k++) Kit.Box(new Vector3(Vent.X, h - 0.22f, 1.2f + k * 2.2f), new Vector3(0.94f, 0.47f, 0.05f), steel, 1f, false); Kit.Box(new Vector3(Vent.X, h - 0.442f, Vent.Z), new Vector3(0.62f, 0.012f, 0.62f), dark, 1f, false);
        foreach (var (a, b) in new[] { (0.33f, 0f), (-0.33f, 0f), (0f, 0.33f), (0f, -0.33f) }) Kit.Box(new Vector3(Vent.X + a, h - 0.45f, Vent.Z + b), a != 0 ? new Vector3(0.04f, 0.02f, 0.7f) : new Vector3(0.62f, 0.02f, 0.04f), steel, 1f, false);
        _grille = new Node3D { Name = "Grille", Position = new Vector3(Vent.X - 0.31f, h - 0.465f, Vent.Z) }; Root.AddChild(_grille); foreach (float z in new[] { -0.31f, 0.31f }) AnnexMesh.Box(_grille, new Vector3(0.31f, 0, z), new Vector3(0.64f, 0.015f, 0.03f), steel); for (int k = 0; k < 9; k++) AnnexMesh.Box(_grille, new Vector3(0.02f + k * 0.0725f, 0, 0), new Vector3(0.018f, 0.012f, 0.6f), steel);
        // a mattress somebody dragged here; what's left of them after
        _bed = new Node3D { Name = "Mattress", Position = new Vector3(Vent.X, 0, Vent.Z) }; Root.AddChild(_bed); AnnexMesh.Box(_bed, new Vector3(0, 0.07f, 0), new Vector3(0.85f, 0.14f, 2.05f), AnnexMesh.Solid(new Color(0.36f, 0.35f, 0.29f), 1f)); foreach (float bz in new[] { -0.7f, 0f, 0.7f }) AnnexMesh.Box(_bed, new Vector3(0, 0.072f, bz), new Vector3(0.86f, 0.145f, 0.03f), AnnexMesh.Solid(new Color(0.22f, 0.24f, 0.27f), 1f)); _man = AnnexFigure.Make("GFX\\npcs\\classd.b3d", Down); _man.Name = "Sleeper"; Root.AddChild(_man); _man.Patch("1650"); _boots = new Node3D { Name = "Boots", Visible = false }; Root.AddChild(_boots);
        foreach (int s in new[] { -1, 1 }) { var b = new Node3D { Position = new Vector3(s * 0.13f, 0, 0), RotationDegrees = new Vector3(s < 0 ? 0 : 82, s * 14, 0) }; _boots.AddChild(b); AnnexMesh.Box(b, new Vector3(0, 0.02f, 0), new Vector3(0.1f, 0.035f, 0.29f), boot); AnnexMesh.Inst(AnnexMesh.Tube(new[] { new Vector3(0, 0.07f, -0.1f), new Vector3(0, 0.075f, 0.0f), new Vector3(0, 0.09f, 0.08f) }, u => 0.045f + 0.008f * u, 12), boot, b, Vector3.Zero); AnnexMesh.Cyl(b, new Vector3(0, 0.17f, 0.085f), 0.052f, 0.2f, boot, null, 14); AnnexMesh.Cyl(b, new Vector3(0, 0.271f, 0.085f), 0.043f, 0.004f, dark, null, 14); }
        // two tampers on their pads
        for (int i = 0; i < 2; i++)
        {
            var at = Tamp[i]; Kit.Box(at + new Vector3(0, 0.02f, 0), new Vector3(1.0f, 0.04f, 1.0f), steel, 1f, true); foreach (int s in new[] { -1, 1 }) AnnexMesh.Cyl(Root, at + new Vector3(0, 0.95f, s * 0.36f), 0.035f, 1.82f, yellow, null, 12); Kit.Box(at + new Vector3(0, 1.88f, 0), new Vector3(0.24f, 0.16f, 0.9f), yellow, 1f, false); AnnexMesh.Cyl(Root, at + new Vector3(0, 2.1f, 0), 0.14f, 0.3f, steel, null, 20); AnnexMesh.Tube(Root, new[] { at + new Vector3(0, 2.24f, 0), at + new Vector3(0, 2.8f, 0.1f), at + new Vector3(0, 3.78f, 0.1f) }, _ => 0.018f, dark, 12, 8);
            var r = _ram[i] = new Node3D { Name = "Ram" + i, Position = at + new Vector3(0, 0.55f, 0) }; Root.AddChild(r); AnnexMesh.Cyl(r, new Vector3(0, 0.6f, 0), 0.05f, 1.1f, steel, null, 14); AnnexMesh.Cyl(r, new Vector3(0, 0, 0), 0.24f, 0.16f, steel, null, 24); AnnexMesh.Torus(r, new Vector3(0, 0.07f, 0), 0.2f, 0.03f, yellow, null); Kit.Collider(at + new Vector3(0, 1, 0), new Vector3(0.55f, 2, 0.85f)); int n = i; int side = i == 0 ? -1 : 1; Lever("Tamp" + i, side, at.Z, "FLOOR TAMPER", () => Tamper(n));
            Kit.Plate("IT HEARS THE FLOOR.\nSTAND STILL, OR LET THE MACHINE WALK.", new Vector3(side * (hw - 0.006f), 1.85f, i == 0 ? 2.3f : 13.3f), side < 0 ? 90 : -90, 1.0f, AnnexPlates.Style.Danger);
        }
        // what has blown in under it: thin drifts, thickest by the walls
        var drift = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.39f, 0.25f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, AlbedoTexture = new NoiseDrift().Tex }; int dn = 0; foreach (var (x, z, s) in new[] { (-3.6f, 6.4f, 1.7f), (3.6f, 9.7f, 1.7f), (-3.7f, 3.2f, 1.5f), (3.7f, 12.9f, 1.5f), (0.4f, 6.0f, 1.9f), (0.9f, 10.2f, 1.9f) }) Root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(s, s) }, MaterialOverride = drift, Position = new Vector3(x, 0.0014f + 0.0004f * dn, z), RotationDegrees = new Vector3(0, 63 * dn++, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Model("locker", new Vector3(-hw + 0.3f, 0, 8.4f), -90, true); Model("drum135", new Vector3(-hw + 0.5f, 0, 9.3f), 40, true);
        // the fall
        _fall = new Node3D { Name = "Fall", Position = new Vector3(Vent.X, 0, Vent.Z), Visible = false }; Root.AddChild(_fall); _stream = new ShaderMaterial { Shader = _sh ??= new Shader { Code = Stream } }; foreach (float r in new[] { 0.045f, 0.085f, 0.125f }) _fall.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r * 2.1f, BottomRadius = r, Height = Vent.Y, RadialSegments = 18, CapTop = false, CapBottom = false }, MaterialOverride = _stream, Position = new Vector3(0, Vent.Y / 2, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _grains = new CpuParticles3D { Name = "Grains", Position = new Vector3(Vent.X, Vent.Y, Vent.Z), Emitting = false, Amount = 220, Lifetime = 0.82f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.24f, 0.01f, 0.24f), Direction = Vector3.Down, Spread = 7, InitialVelocityMin = 0.3f, InitialVelocityMax = 1.0f, Gravity = new Vector3(0, -9.4f, 0), Mesh = new BoxMesh { Size = Vector3.One * 0.011f, Material = grit } }; Root.AddChild(_grains);
        _dust = Throws(20, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.009f, grit); return n; }); _pour = Drone("ev165_pour.wav", new Vector3(Vent.X, 1.5f, Vent.Z), 20, 1); _hiss = Drone("ev165_slide.wav", new Vector3(0, 0.3f, 7), 18, 1); Lay();
    }
    void Lay() { _sank = 0; _man.Visible = true; _boots.Visible = false; _man.Rotation = Vector3.Zero; _man.Position = Vector3.Zero; Pose(); }
    /// <summary>On their back on the mattress, going down as it covers them.</summary>
    void Pose() { _bed.Position = new Vector3(Vent.X, -0.2f * _sank, Vent.Z); if (!_man.Visible) return; _man.SetFrame(Down); var hip = L(_man.BoneWorld("spine")) - _man.Position; _man.Position = new Vector3(Vent.X - hip.X, 0.11f - 0.55f * _sank, Vent.Z - hip.Z); }
    void Tamper(int i) { if (_on[i] > 0) return; _on[i] = 9; Hear("ev165_motor.wav", Tamp[i] + Vector3.Up * 2, 22); }
    protected override void Tell() { Send(0, _sank, _run, 0); }
    protected override void Hears(bool running) { if (!running) return; _sank = Told(0).X; Pose(); _stream.SetShaderParameter("amount", Told(0).Y); }
    protected override void Idle(float dt)
    {
        _t += dt; for (int i = 0; i < 2; i++) { if (_on[i] <= 0) continue; float a = _on[i]; _on[i] = Mathf.Max(0, a - dt); float u = (9 - _on[i]) % 0.75f / 0.75f, w = (9 - a) % 0.75f / 0.75f; _ram[i].Position = Tamp[i] + new Vector3(0, _on[i] <= 0 ? 0.55f : 0.13f + 0.42f * (u < 0.78f ? Ease(u / 0.78f) : 1 - In2((u - 0.78f) / 0.22f)), 0); if (u < w) { Hear($"ev165_thump_{Rand(0, 1)}.wav", Tamp[i], 26); _dust.Go(Tamp[i] + Vector3.Up * 0.05f, 0.9f, 1.4f); if (PlayerInside && PlayerLocal.DistanceTo(Tamp[i]) < 5) Player.CameraShake = Mathf.Max(Player.CameraShake, 0.5f); } }
    }
    void Go(int s) { _st = s; _stT = 0; }
    protected override void Begin() { Go(0); _size = _run = _v = 0; _still = 0; _p = new Vector3(Vent.X, 0.05f, Vent.Z); _dir = In(0, 0) - _p; It!.EvAt(W(_p), 0, false); }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _stT; _stT += dt; bool At(float t) => s0 < t && _stT >= t; var me = PlayerLocal with { Y = 0 }; if (_hiss.S != null) _hiss.S.Position = _p + Vector3.Up * 0.2f;
        switch (_st)
        {
            case 0:   // the grille drops open; a trickle, and then all of it
                if (At(0.2f)) { Hear("ev165_grille.wav", Vent, 24); Move(0.8f, u => _grille.Rotation = new Vector3(0, 0, -1.75f * Back(u, 2.2f))); } if (At(0.7f)) { _fall.Visible = true; _grains.Emitting = true; Say("Sand is running out of the vent. There's somebody asleep under it.", 4); }
                _run = Mathf.Clamp((_stT - 0.7f) / 1.6f, 0, 1) * (1 - Mathf.Clamp((_stT - 6.0f) / 0.8f, 0, 1)); _stream.SetShaderParameter("amount", _run); _pour.Want = _run; _size = 1.05f * Ease((_stT - 1.2f) / 5.0f); _sank = Ease((_stT - 3.2f) / 2.6f); Pose(); it.EvAt(W(_p), _size, false); if (At(2.6f)) Hear("ev165_wake.wav", _p, 20); if (At(3.4f)) Hear("ev165_eat.wav", _p, 22); if (At(6.0f)) _grains.Emitting = false;
                if (_stT > 7) { _fall.Visible = false; _man.Visible = false; _boots.Visible = true; _boots.Position = new Vector3(Vent.X, 0, Vent.Z - 0.7f); _boots.Rotation = Vector3.Zero; Go(1); Say("It lies where it fell. It's listening.", 4); } break;
            case 1: it.EvAt(W(_p), 1.05f + 0.05f * Mathf.Sin(_t * 3), true); if (_stT > 1.6f) Go(2); break;
            case 2:
            {
                // the loudest thing on the floor: a tamper, or you
                int k = _on[0] > 0 ? 0 : _on[1] > 0 ? 1 : -1; float hear = Scp165.EvHears(Player); bool you = k < 0 && hear > 0 && me.DistanceTo(_p) < hear; Vector3? to = k >= 0 ? Tamp[k] + new Vector3(-Mathf.Sign(Tamp[k].X) * 0.95f, 0, 0) : you ? me : null; _still = you ? 0 : _still + dt; it.EvAfter(you);
                if (to is { } g) { var d = (g - _p) with { Y = 0 }; if (d.Length() > 0.15f) { _dir = d.Normalized(); _v = Mathf.MoveToward(_v, k >= 0 ? 1.9f : 1.6f, dt * 2.5f); } else _v = Mathf.MoveToward(_v, 0, dt * 6); }
                else { _v = Mathf.MoveToward(_v, _still < 2.5f ? 0.55f : 0.38f, dt * 1.6f); if (_still > 3) _dir = _dir.Rotated(Vector3.Up, dt * 0.35f * Mathf.Sin(_t * 0.4f)); }
                var w = _p + _dir * 1.2f; if (to == null && (Mathf.Abs(w.X) > 3.6f || w.Z < 2.4f || w.Z > Depth - 2.4f)) _dir = _dir.Slerp((new Vector3(0, 0, Depth / 2) - _p with { Y = 0 }).Normalized(), Mathf.Min(1, dt * 2)).Normalized();
                _p = L(AnnexWorld.Step(A, W(_p + Vector3.Up * 0.1f), W(_p + Vector3.Up * 0.1f + _dir), _v * dt, 0.3f, 0.2f)) with { Y = 0 }; it.EvAt(W(_p), 1, true); _hiss.Want = Mathf.Clamp(_v / 1.2f, 0, 1); if (At(0.2f)) Say("When it moves on, there are two boots.", 4); if (you && _still == 0 && At(3)) Say("It turns towards your footsteps.", 3);
                if (Along > Depth - 1.6f && me.DistanceTo(_p) > 2 || _stT > 60 || Player.KillTimer < 0 && _stT > 3) Go(3); break;
            }
            case 3: if (At(0.05f)) { Hear("ev165_drain.wav", _p, 20); _hiss.Want = 0; it.EvAfter(false); } _size = 1 - Ease(_stT / 2.4f); it.EvAt(W(_p), _size, false); if (_stT > 2.5f) { Say("It thins out over the floor, and runs down the cracks, and there's only a little grit.", 4); return false; } break;
        }
        return true;
    }
    protected override void End(bool left) { _pour.Want = _hiss.Want = 0; _fall.Visible = false; _grains.Emitting = false; if (_st == 0) Aftermath(); It?.EvEnd(Gone()); }
    protected override void Aftermath() { Still(); _sank = 1; Pose(); _grille.Rotation = new Vector3(0, 0, -1.75f); _man.Visible = false; _boots.Visible = true; _boots.Position = new Vector3(Vent.X, 0, Vent.Z - 0.7f); }
    protected override void Again() { _grille.Rotation = Vector3.Zero; _on[0] = _on[1] = 0; Lay(); }
    protected override void TestStep(int step, string arg, Action<float> to)
    {
        if (arg.Contains("run") && _st == 2) Player.ForceMove = step % 2 == 0 ? 0.7f : -0.7f; else if (arg.Contains("run")) Player.ForceMove = 0; if (arg.Contains("tamp") && _st == 2 && _stT > 2 && _on[1] <= 0) Tamper(1);
        GD.Print($"[evtest] 165 part {_st} {_stT:0.0}s sand {_p:0.0} size {_size:0.00} v {_v:0.0} still {_still:0.0} tampers {_on[0]:0.0} {_on[1]:0.0} me {PlayerLocal:0.0} mv {Player.Velocity.Length():0.0}");
    }
}
/// <summary>A drift of sand seen from above: thick in the middle, gone in grains at the edge.</summary>
sealed class NoiseDrift
{
    static Texture2D? _t, _p; public Texture2D Tex => _t ??= Make(false); public Texture2D Powder => _p ??= Make(true);
    static Texture2D Make(bool thick)
    {
        const int N = 160; var img = Image.CreateEmpty(N, N, true, Image.Format.Rgba8); var n = new FastNoiseLite { Seed = 165, Frequency = 0.022f }; var r = new Random(165);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float dx = x / (N - 1f) - 0.5f, dy = y / (N - 1f) - 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy) * 2, a = 1 - d - 0.35f + 0.55f * n.GetNoise2D(x, y); a = Mathf.Clamp(a * 2.2f, 0, 1); float g = (float)r.NextDouble(); a = d > 0.98f ? 0 : a * 0.55f + (g < a ? 0.4f : 0); float l = 0.8f + 0.35f * (float)r.NextDouble() * 0.6f; if (thick) { a = Mathf.Clamp(a * 1.9f, 0, 0.96f); l = 0.92f + 0.08f * (float)r.NextDouble(); } img.SetPixel(x, y, new Color(l, l, l, a)); }
        img.GenerateMipmaps(); return ImageTexture.CreateFromImage(img);
    }
}
