using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-140's event room. Its ability: give the chronicle ink and there's more of it, and what's in it happened. A copying corridor with one wall painted
/// white for writing on. A bottle goes over on the copyist's desk; the ink runs up instead of down, and writes. It draws three men with spears between
/// the lines, and they step off the wall. It's only ink: there's a lever at either side for the sprinklers.
/// </summary>
public sealed class Ev140 : EventRoom
{
    public override string Scp => "140"; public override string Zone => "HCZ";
    Scp140? It => Its<Scp140>();
    protected override bool Out => It?.EvOut == true;
    protected override bool Ready => It?.EvNear(Watched) != true;
    protected override Vector3 ScpAt => It!.EvBody;
    const int N = 3; const float Zc = 7.8f, Wide = 9.6f, High = 2.9f; static readonly float[] Along3 = { 5.7f, 7.8f, 9.9f }; Vector3 Spot(int i) => new(-Width / 2 + 0.03f, 0.02f, Far ? Depth - Along3[i] : Along3[i]);
    ShaderMaterial _wall = null!; readonly Node3D[] _bottle = new Node3D[2], _spill = new Node3D[2], _blot = new Node3D[N]; CpuParticles3D _rain = null!; Fader _pen = null!, _water = null!; Flung _drops = null!;
    int _st; float _turn, _stT, _t, _grow, _wash, _wet, _runT; readonly float[] _fig = new float[N], _k = new float[N], _cd = new float[N], _sw = new float[N], _yaw = new float[N], _go = new float[N]; readonly Vector3[] _p = new Vector3[N]; readonly int[] _s = new int[N];   // 0 to come, 1 stepping off, 2 a man, 3 running, 4 gone
    static Shader? _sh;
    const string Code = @"shader_type spatial; render_mode specular_disabled; uniform float grow = 0.0; uniform float wash = 0.0; uniform float side = 0.0; uniform float fig0 = 0.0; uniform float fig1 = 0.0; uniform float fig2 = 0.0; uniform vec2 size = vec2(9.6, 2.9); uniform sampler2D plaster : source_color, repeat_enable;
float h(float x){ return fract(sin(x * 91.17) * 43758.5); } float h2(vec2 p){ return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); } float n(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y); }
float seg(vec2 p, vec2 a, vec2 b){ vec2 d = b - a; return length(p - a - d * clamp(dot(p - a, d) / dot(d, d), 0.0, 1.0)); }
// a man in a robe and a mask, with a spear: as somebody would draw him who had to draw a great many. Feet at the origin; drawn from the feet up
float man(vec2 p, float k){ if (k <= 0.0) return 0.0; float w = mix(0.34, 0.17, smoothstep(0.0, 1.42, p.y)) + 0.012 * sin(p.y * 40.0) * (1.0 - smoothstep(0.0, 0.5, p.y)); float robe = max(abs(p.x) - w, max(-p.y, p.y - 1.44)); float head = length((p - vec2(0.0, 1.62)) * vec2(1.25, 1.0)) - 0.155; float spear = max(seg(p, vec2(0.4, 0.02), vec2(0.4, 1.95)) - 0.014, -1.0); float tip = max(abs(p.x - 0.4) - 0.045 * (2.2 - p.y) / 0.24, max(1.96 - p.y, p.y - 2.2)); float arm = seg(p, vec2(0.15, 1.28), vec2(0.39, 1.02)) - 0.035; float d = min(min(robe, head), min(min(spear, tip), arm)); float a = 1.0 - smoothstep(-0.004, 0.006, d);
 float hatch = 0.72 + 0.28 * smoothstep(0.3, 0.6, abs(fract((p.x + p.y * 0.7) * 26.0) - 0.5) * 2.0); float eyes = min(length(p - vec2(-0.055, 1.65)), length(p - vec2(0.055, 1.65))); a *= smoothstep(0.014, 0.02, eyes); return a * hatch * smoothstep(0.0, 0.05, k * 2.35 - p.y + 0.12 * n(p * 9.0)); }
float line_(vec2 p){ float row = floor(p.y / 0.145); float y = fract(p.y / 0.145) - 0.42; float r = h(row + 3.0); float x = p.x * (0.92 + 0.16 * r) + r * 7.0; float word = floor(x / 0.31), wl = 0.45 + 0.5 * h(word + row * 17.0), q = fract(x / 0.31); float in_ = step(0.06, q) * step(q, wl); float a = x * 78.0; float s = 0.15 * sin(a + 2.2 * n(vec2(x * 9.0, row))) + 0.1 * sin(a * 0.53 + row); float up = step(0.74, h(floor(x * 24.0) + row * 5.0)); s *= 1.0 + 1.5 * up; float d = abs(y - s) / (1.0 + 4.5 * abs(cos(a)) * (0.25 + 0.2 * up)); return in_ * (1.0 - smoothstep(0.022, 0.05, d)); }
float ink(vec2 p){ float row = floor(p.y / 0.145), rows = size.y / 0.145; float from = mix(p.x, size.x - p.x, side); float order = 0.5 * h(row * 1.7 + 0.3) + 0.35 * abs(row / rows - 0.4); float head = (grow * 1.75 - order) * size.x; float a = 0.0; vec2 f0 = p - vec2(size.x * 0.5 + 2.1, 0.0), f1 = p - vec2(size.x * 0.5, 0.0), f2 = p - vec2(size.x * 0.5 - 2.1, 0.0); float clear = min(min(length(max(abs(f0 - vec2(-0.05, 1.1)) - vec2(0.42, 1.1), 0.0)), length(max(abs(f1 - vec2(-0.05, 1.1)) - vec2(0.42, 1.1), 0.0))), length(max(abs(f2 - vec2(-0.05, 1.1)) - vec2(0.42, 1.1), 0.0)));
 if (grow > 0.0 && p.y > 0.2 && p.y < size.y - 0.14 && from < head && clear > 0.03) a = line_(p); a = max(a, step(0.001, grow) * (1.0 - smoothstep(0.0, 0.05, abs(from - head))) * (1.0 - smoothstep(0.02, 0.05, abs(fract(p.y / 0.145) - 0.42))) * step(0.2, p.y) * step(p.y, size.y - 0.14)); return max(a, max(man(f0 * vec2(-1.0, 1.0), fig0), max(man(f1 * vec2(-1.0, 1.0), fig1), man(f2 * vec2(-1.0, 1.0), fig2)))); }
void fragment(){ vec2 p = vec2(UV.x, 1.0 - UV.y) * size; vec3 c = texture(plaster, p * 0.4).rgb; c = mix(vec3(0.7, 0.68, 0.62), c, 0.35); float lane = n(vec2(p.x * 13.0, 1.0)); float run = wash * (0.25 + 2.4 * lane); float a = 0.0; if (wash <= 0.001) a = ink(p); else { for (int i = 0; i < 6; i++) a += ink(p + vec2(0.03 * (n(p * 5.0) - 0.5) * wash, run * float(i) / 5.0)) / 6.0; a = a * 1.4 * (1.0 - 0.86 * wash) + 0.16 * wash * smoothstep(0.35, 0.9, lane) * step(0.02, grow); }
 ALBEDO = mix(c, vec3(0.025, 0.022, 0.03), clamp(a, 0.0, 1.0)); ROUGHNESS = mix(0.95, 0.35, clamp(a, 0.0, 1.0)); }";

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var wood = AnnexMesh.Solid(new Color(0.3f, 0.2f, 0.12f), 0.75f); var trim = AnnexMesh.Solid(new Color(0.2f, 0.14f, 0.09f), 0.8f); var steel = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.45f), 0.55f, 0.4f); var red = AnnexMesh.Solid(new Color(0.5f, 0.09f, 0.06f), 0.6f); var black = AnnexMesh.Solid(new Color(0.02f, 0.018f, 0.025f), 0.12f); var paper = AnnexMesh.Solid(new Color(0.8f, 0.76f, 0.66f), 1f); var glass = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.36f, 0.4f, 0.4f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.08f };
        foreach (float z in new[] { 2.2f, 7.8f, 13.4f }) Kit.Light(new Vector3(-0.4f, h - 0.15f, z), new Color(1f, 0.93f, 0.8f), 1.9f, 9.5f);
        // the wall for writing on, in a wooden frame
        _wall = new ShaderMaterial { Shader = _sh ??= new Shader { Code = Code } }; _wall.SetShaderParameter("plaster", TextureCache.Load(ScpcbD.Core.GamePaths.Resolve("GFX\\map\\concretewall.jpg"))); Root.AddChild(new MeshInstance3D { Name = "Page", Mesh = new QuadMesh { Size = new Vector2(Wide, High) }, MaterialOverride = _wall, Position = new Vector3(-hw + 0.02f, High / 2 + 0.02f, Zc), RotationDegrees = new Vector3(0, 90, 0) });
        Kit.Box(new Vector3(-hw + 0.03f, High + 0.07f, Zc), new Vector3(0.06f, 0.1f, Wide + 0.2f), trim, 1f, false); foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(-hw + 0.03f, High / 2 + 0.01f, Zc + s * (Wide / 2 + 0.05f)), new Vector3(0.06f, High + 0.01f, 0.1f), trim, 1f, false);
        // a copyist's desk at either end of it, a book open on it, a bottle
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? 2.1f : Depth - 2.1f; var d = new Node3D { Position = new Vector3(-hw + 0.42f, 0, z) }; Root.AddChild(d); AnnexMesh.Box(d, new Vector3(0, 0.98f, 0), new Vector3(0.72f, 0.04f, 0.94f), wood, new Vector3(0, 0, 0)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) AnnexMesh.Box(d, new Vector3(a * 0.31f, 0.48f, b * 0.42f), new Vector3(0.05f, 0.96f, 0.05f), trim); AnnexMesh.Box(d, new Vector3(0, 0.3f, 0), new Vector3(0.6f, 0.03f, 0.84f), trim); Kit.Collider(new Vector3(-hw + 0.42f, 0.5f, z), new Vector3(0.72f, 1, 0.94f));
            foreach (int s in new[] { -1, 1 }) { AnnexMesh.Box(d, new Vector3(0.06f, 1.012f, s * 0.115f), new Vector3(0.3f, 0.018f, 0.22f), paper, new Vector3(s * 4, 0, 0)); } AnnexMesh.Box(d, new Vector3(0.06f, 1.004f, 0), new Vector3(0.33f, 0.008f, 0.48f), trim); for (int k = 0; k < 3; k++) AnnexMesh.Box(d, new Vector3(-0.1f + 0.05f * k, 0.33f + 0.045f * k, 0.1f), new Vector3(0.3f, 0.04f, 0.42f), k == 1 ? trim : paper, new Vector3(0, k * 7, 0));
            float bz = i == 0 ? 0.33f : -0.33f; var o = _bottle[i] = new Node3D { Name = "Bottle" + i, Position = new Vector3(-0.12f, 1.0f, bz) }; d.AddChild(o); AnnexMesh.Cyl(o, new Vector3(0, 0.045f, 0), 0.04f, 0.09f, glass, null, 18); AnnexMesh.Cyl(o, new Vector3(0, 0.034f, 0), 0.035f, 0.062f, black, null, 16); AnnexMesh.Cyl(o, new Vector3(0, 0.105f, 0), 0.017f, 0.035f, glass, null, 14);
            var sp = _spill[i] = Blot("Spill" + i, 0.5f); sp.Reparent(d, false); sp.Position = new Vector3(-0.2f, 1.003f, bz + (i == 0 ? 0.03f : -0.03f)); sp.Visible = false;
        }
        for (int i = 0; i < N; i++) { _blot[i] = Blot("Blot" + i, 1.5f); _blot[i].Visible = false; }
        // sprinklers down the middle and over the wall
        AnnexMesh.Cyl(Root, new Vector3(-hw + 0.7f, h - 0.12f, Zc), 0.04f, Depth - 0.2f, red, new Vector3(90, 0, 0), 14); for (int k = 0; k < 7; k++) { AnnexMesh.Cyl(Root, new Vector3(-hw + 0.7f, h - 0.2f, 1.8f + k * 2), 0.018f, 0.1f, steel, null, 8); AnnexMesh.Cyl(Root, new Vector3(-hw + 0.7f, h - 0.26f, 1.8f + k * 2), 0.05f, 0.012f, steel, null, 14); AnnexMesh.Cyl(Root, new Vector3(0, h - 0.12f, 1.8f + k * 2), 0.03f, Width - 1.4f, red, new Vector3(0, 0, 90), 10); AnnexMesh.Cyl(Root, new Vector3(1.2f, h - 0.22f, 1.8f + k * 2), 0.05f, 0.012f, steel, null, 14); AnnexMesh.Cyl(Root, new Vector3(1.2f, h - 0.17f, 1.8f + k * 2), 0.016f, 0.09f, steel, null, 8); }
        _rain = new CpuParticles3D { Name = "Rain140", Position = new Vector3(0, h - 0.3f, Zc), Emitting = false, Amount = 1500, Lifetime = 0.72f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(hw - 0.1f, 0.05f, Depth / 2 - 0.3f), Direction = Vector3.Down, Spread = 4, InitialVelocityMin = 2.4f, InitialVelocityMax = 4f, Gravity = new Vector3(0, -7, 0), Mesh = new BoxMesh { Size = new Vector3(0.004f, 0.11f, 0.004f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.78f, 0.84f, 0.38f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } } }; Root.AddChild(_rain);
        Lever("Wash0", 1, 4.4f, "SPRINKLERS", Wash); Lever("Wash1", 1, 11.2f, "SPRINKLERS", Wash); foreach (float z in new[] { 2.9f, 12.7f }) Kit.Plate("COPY IN PENCIL.\nNO INK IN THIS CORRIDOR.", new Vector3(hw - 0.006f, 1.85f, z), -90, 1.0f, AnnexPlates.Style.Caution);
        Model("shelves141", new Vector3(hw - 0.24f, 0, 7.05f), 90, true); Model("shelves141", new Vector3(hw - 0.24f, 0, 8.55f), 90, true); var wet = AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.03f), 0.1f); _drops = Throws(22, () => { var q = new Node3D(); AnnexMesh.Ball(q, Vector3.Zero, 0.012f, wet); return q; });
        _pen = Drone("ev140_pen.wav", new Vector3(-4, 1.5f, Zc), 20, 1); _water = Drone("ev060_rain.wav", new Vector3(0, 2, Zc), 26, 1); Lay();
    }
    static Texture2D? _bt;
    Node3D Blot(string name, float s)
    {
        _bt ??= new NoiseTexture2D { Width = 8, Height = 8 }; if (_bt is not ImageTexture) { const int Q = 128; var img = Image.CreateEmpty(Q, Q, false, Image.Format.Rgba8); var fn = new FastNoiseLite { Seed = 140, Frequency = 0.03f }; for (int y = 0; y < Q; y++) for (int x = 0; x < Q; x++) { float dx = x / (Q - 1f) - 0.5f, dy = y / (Q - 1f) - 0.5f, a = 0.72f - Mathf.Sqrt(dx * dx + dy * dy) * 2 + 0.28f * fn.GetNoise2D(x, y); img.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp(a * 9, 0, 1))); } _bt = ImageTexture.CreateFromImage(img); }
        var m = new MeshInstance3D { Name = name, Mesh = new PlaneMesh { Size = Vector2.One * s }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { AlbedoTexture = _bt, AlbedoColor = new Color(0.02f, 0.018f, 0.026f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.08f } }; Root.AddChild(m); return m;
    }
    static readonly StringName[] Fg = { "fig0", "fig1", "fig2" }; static readonly StringName Ng = "grow", Nw = "wash", Ns = "side";
    void Draw() { _wall.SetShaderParameter(Ng, _grow); _wall.SetShaderParameter(Nw, _wash); _wall.SetShaderParameter(Ns, Far ? 0f : 1f); for (int i = 0; i < N; i++) _wall.SetShaderParameter(Fg[Far ? N - 1 - i : i], _fig[i]); }
    void Lay() { _grow = _wash = _wet = 0; for (int i = 0; i < N; i++) { _fig[i] = 0; _s[i] = 0; } Draw(); }
    void Wash() { if (_wet > 0) return; _wet = 7; _rain.Emitting = true; Hear("ev060_deluge.wav", new Vector3(0, 3, Zc), 28); }
    protected override void Tell() { Send(0, _grow, _wash, Far ? 1 : 0); Send(1, _fig[0], _fig[1], _fig[2]); }
    protected override void Hears(bool running) { if (!running && _grow <= 0) return; if (running) { _grow = Told(0).X; _wash = Told(0).Y; for (int i = 0; i < N; i++) _fig[i] = Told(1)[i]; } _wall.SetShaderParameter(Ng, _grow); _wall.SetShaderParameter(Nw, _wash); _wall.SetShaderParameter(Ns, Told(0).Z > 0.5f ? 0f : 1f); for (int i = 0; i < N; i++) _wall.SetShaderParameter(Fg[Told(0).Z > 0.5f ? N - 1 - i : i], _fig[i]); }
    protected override void Idle(float dt)
    {
        _t += dt; if (_wet > 0) { _wet -= dt; if (_grow > 0 && _wash < 1) { _wash = Mathf.Min(1, _wash + dt / 3.2f); Draw(); } if (_wet <= 0) _rain.Emitting = false; if (PlayerInside) Player.CameraShake = Mathf.Max(Player.CameraShake, 0.12f); } _water.Want = _wet > 0.3f ? 1 : 0;
    }
    void Go(int s) { _st = s; _stT = 0; }
    protected override void Begin() { Lay(); Go(0); It!.EvTake(N); for (int i = 0; i < N; i++) { _k[i] = _cd[i] = _go[i] = 0; _sw[i] = -1; _p[i] = Spot(i); _yaw[i] = To(Vector3.Right); } _runT = 0; if (_wet > 0) { _wet = 0; _rain.Emitting = false; } }
    float To(Vector3 d) { var w = W(d) - W(Vector3.Zero); return Mathf.Atan2(-w.X, -w.Z); }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _stT; _stT += dt; _turn -= dt; bool At(float t) => s0 < t && _stT >= t; int b = Far ? 1 : 0; var me = PlayerLocal with { Y = 0 }; bool washing = _wet > 0 && _wet < 6.4f;
        if (_st == 0)
        {
            // the bottle; the ink goes the wrong way; it writes, on every line at once
            if (At(0.3f)) { Hear("ev140_bottle.wav", _bottle[b].GetParent<Node3D>().Position + Vector3.Up, 18); int q = b == 0 ? 1 : -1; Move(0.4f, u => { _bottle[b].Rotation = new Vector3(q * 1.57f * In2(u), 0, 0); _bottle[b].Position = _bottle[b].Position with { Y = 1.0f + 0.038f * In2(u) }; }); } if (At(0.6f)) { _spill[b].Visible = true; Move(1.6f, u => _spill[b].Scale = Vector3.One * (0.1f + 0.9f * Ease(u))); Say("A bottle of ink goes over on the desk, with nobody near it.", 3); }
            if (At(1.7f)) { _pen.Want = 1; Say("The ink runs to the wall, and up it, and begins to write.", 4); } _grow = Mathf.Clamp((_stT - 1.7f) / 7.5f, 0, 1); if (!washing || _wash <= 0) for (int i = 0; i < N; i++) { float f0 = _fig[i]; _fig[i] = _s[i] == 0 ? Mathf.Clamp((_stT - 4.0f - i * 0.9f) / 1.7f, 0, 1) : 0; if (f0 <= 0 && _fig[i] > 0) Hear($"ev140_draw_{i}.wav", _p[i] + Vector3.Up, 18); }
            if (At(7.6f)) Hear("horn140.wav", new Vector3(-4.4f, 1.6f, Zc), 40); if (At(9.3f)) _pen.Want = 0; Draw();
        }
        int left = 0;
        for (int i = 0; i < N; i++)
        {
            float start = 8.4f + i * 2.3f; var wall = Spot(i); if (_s[i] < 3 && _wash > 0.12f) { if (_s[i] == 0) { _s[i] = 4; _fig[i] = 0; it.EvGone(i); continue; } _s[i] = 3; _go[i] = _k[i]; _k[i] = 0; Hear("ev140_run.wav", _p[i] + Vector3.Up, 24); _blot[i].Position = _p[i] with { Y = 0.004f + 0.001f * i }; _blot[i].Visible = true; if (_runT++ == 0) Say("The water reaches them. They run, the way ink runs.", 4); }
            if (_s[i] < 4) left++;
            switch (_s[i])
            {
                case 0: if (_stT < start) break; _s[i] = 1; _k[i] = 0; _fig[i] = 0; Draw(); Hear("ev140_step.wav", wall + Vector3.Up, 24); if (i == 0) Say("One of the drawings leans out of the wall.", 3); goto case 1;
                case 1:   // flat and black, then rounder, then a man in a robe
                {
                    _k[i] += dt; float u = _k[i] / 2.0f, r = Ease((u - 0.12f) / 0.6f), o = Ease((u - 0.1f) / 0.75f); it.EvPut(i, W(wall + new Vector3(0.95f * o, 0, 0)), _yaw[i], u > 0.45f ? 0.8f : 0, -1, r, 1 - Ease((u - 0.5f) / 0.5f)); _p[i] = wall + new Vector3(0.95f * o, 0, 0); if (_k[i] - dt < 0.5f && _k[i] >= 0.5f) _drops.Go(wall + new Vector3(0.4f, 1.1f, 0), 1.2f, 0.9f); if (u >= 1) { _s[i] = 2; _go[i] = 0; _cd[i] = 0.4f; } break;
                }
                case 2:
                {
                    var d = me - _p[i]; float l = d.Length(); _cd[i] -= dt; if (_sw[i] >= 0) { float w0 = _sw[i]; _sw[i] += dt; if (w0 < 0.45f && _sw[i] >= 0.45f && l < 2.3f && Player.KillTimer >= 0) it.EvStab(i); if (_sw[i] > 0.8f) { _sw[i] = -1; _cd[i] = 1.1f; } }
                    else if (l < 1.75f && _cd[i] <= 0 && _turn <= 0) { _sw[i] = 0; _turn = 1.5f; } _go[i] = Mathf.MoveToward(_go[i], _sw[i] >= 0 || l < 1.5f ? 0 : l > 4 ? 2.3f : 1.4f, dt * 3); var step = l > 0.01f ? d / l * _go[i] * dt : Vector3.Zero; for (int j = 0; j < N; j++) if (j != i && _s[j] == 2 && _p[j].DistanceTo(_p[i]) is > 0.01f and < 0.8f) step += (_p[i] - _p[j]).Normalized() * 0.7f * dt;
                    _p[i] = L(AnnexWorld.Step(A, W(_p[i]), W(_p[i] + step), step.Length(), 0.35f, 0.25f)) with { Y = 0.02f }; _yaw[i] = Mathf.LerpAngle(_yaw[i], To(d), Mathf.Min(1, dt * 7)); it.EvPut(i, W(_p[i]), _yaw[i], _go[i], _sw[i] < 0 ? -1 : _sw[i] / 0.8f, 1, 0); break;
                }
                case 3:   // black again, and down into a pool of it
                { _k[i] += dt; float u = _k[i] / 2.0f; it.EvPut(i, W(_p[i]), _yaw[i], 0, -1, 1, Ease(u * 3.2f), 1 - 0.98f * In2((u - 0.18f) / 0.82f)); _blot[i].Scale = Vector3.One * (0.15f + 0.85f * Ease((u - 0.15f) / 0.85f)); if (u >= 1) { _s[i] = 4; it.EvGone(i); } break; }
            }
        }
        if (left == 0) { _pen.Want = 0; if (_wash < 1) return true; Say("Grey water runs off the wall. You can't read a word of it.", 4); return false; }
        return _stT < 45 && Player.KillTimer >= 0;
    }
    protected override void End(bool left)
    {
        _pen.Want = 0; if (It is not { } it) return; for (int i = 0; i < N; i++) if (it.EvHeld(i) && _s[i] == 3) it.EvGone(i); it.EvEnd(i => _s[i] is 1 or 2); _grow = Mathf.Max(_grow, 0.6f); if (_wash > 0) _wash = 1; for (int i = 0; i < N; i++) _fig[i] = 0; Draw();
    }
    protected override void Aftermath() { _grow = 1; _wash = 1; Draw(); }
    protected override void Again() { Lay(); _rain.Emitting = false; foreach (var b in _bottle) { b.Rotation = Vector3.Zero; b.Position = b.Position with { Y = 1.0f }; } foreach (var s in _spill) s.Visible = false; foreach (var b in _blot) b.Visible = false; }
    bool _tl;
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("leave") && _s[1] == 2 && !_tl) { _tl = true; Player.Teleport(W(new Vector3(0, 0.7f, Far ? -3 : Depth + 3)), 0); } GD.Print($"[men] {T:0.0}s {Now} player {PlayerLocal:0.0} men {It?.EvMen(L)}"); if (arg.Contains("wash") && _s[1] == 2 && _k[1] >= 2 && _wet <= 0) Wash(); GD.Print($"[evtest] 140 {_stT:0.0}s write {_grow:0.00} wash {_wash:0.00} men {string.Join(" ", _s)} figs {_fig[0]:0.0} {_fig[1]:0.0} {_fig[2]:0.0} at {_p[0]:0.0} go {_go[0]:0.0} hands off cm {It?.EvGrip}"); }
}
