using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-017's event room. Its ability: whoever's shadow falls on it is gone. Three low lamps throw their light across the corridor on to a bare
/// white wall. Walk through one and there you are on the wall, twice your size; and there is another shadow on it that nobody is throwing. It slides
/// along to meet yours. Go through quickly, or while a lamp is failing, or on your knees, under the light.
/// </summary>
public sealed class Ev017 : EventRoom
{
    public override string Scp => "017"; public override string Zone => "HCZ";
    Scp017? It => Its<Scp017>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    protected override float StartAt => 1.2f;
    static readonly float[] Lz = { 3.7f, 7.8f, 11.9f }; const float Lx = -4.0f, Ly = 1.25f, Tan = 0.33f;
    static Shader? _air;
    /// <summary>Dust in a beam: nothing at its edges, thinning out the further it goes.</summary>
    const string Air = "shader_type spatial; render_mode unshaded, blend_add, cull_back, depth_draw_never, shadows_disabled; varying float along; void vertex(){ along = UV.y * 2.0; } void fragment(){ float e = abs(dot(normalize(NORMAL), normalize(VIEW))); ALBEDO = vec3(1.0, 0.94, 0.82); ALPHA = 0.028 * pow(e, 2.2) * mix(0.12, 1.0, pow(clamp(along, 0.0, 1.0), 2.0)); }";
    readonly SpotLight3D[] _spot = new SpotLight3D[3]; readonly StandardMaterial3D[] _lens = new StandardMaterial3D[3]; readonly Node3D[] _beam = new Node3D[3]; readonly float[] _off = new float[3];
    MeshInstance3D _you = null!, _its = null!; ShaderMaterial _youM = null!, _itsM = null!; Fader _hum = null!, _slide = null!; Flung _glass = null!;
    float _t, _wz, _touch, _next, _phase, _px, _stretch, _reach; bool _told, _warned, _blown;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.23f, 0.24f, 0.26f), 0.6f, 0.3f); var dull = AnnexMesh.Solid(new Color(0.42f, 0.43f, 0.45f), 0.7f); var yellow = AnnexMesh.Solid(new Color(0.72f, 0.58f, 0.14f), 0.9f);
        foreach (float z in new[] { 0.9f, 14.7f }) Kit.Light(new Vector3(-1.5f, h - 0.15f, z), new Color(1f, 0.95f, 0.88f), 0.9f, 7);
        for (int i = 0; i < 3; i++)
        {
            float z = Lz[i];
            // the stand: three legs, a post, a yoke, the lamp's drum and its fins; a cable off to the wall
            for (int k = 0; k < 3; k++) { float a = k * Mathf.Tau / 3 + 0.4f; AnnexMesh.Tube(Root, new[] { new Vector3(Lx, 0.42f, z), new Vector3(Lx + Mathf.Cos(a) * 0.34f, 0.02f, z + Mathf.Sin(a) * 0.34f) }, _ => 0.018f, steel, 2, 8); }
            Kit.Cylinder(new Vector3(Lx, 0.68f, z), 0.028f, 0.75f, steel, true); foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(Lx, Ly - 0.07f, z + s * 0.23f), new Vector3(0.05f, 0.36f, 0.025f), steel, 1f, false); Kit.Box(new Vector3(Lx, Ly - 0.24f, z), new Vector3(0.05f, 0.025f, 0.48f), steel, 1f, false);
            AnnexMesh.Cyl(Root, new Vector3(Lx, Ly, z), 0.19f, 0.34f, dull, new Vector3(0, 0, 90), 24); for (int k = 0; k < 4; k++) AnnexMesh.Cyl(Root, new Vector3(Lx - 0.13f + k * 0.05f, Ly, z), 0.215f, 0.012f, steel, new Vector3(0, 0, 90), 24);
            _lens[i] = AnnexMesh.Solid(new Color(1f, 0.97f, 0.9f), 0.4f, 0, 4f); _lens[i] = (StandardMaterial3D)_lens[i].Duplicate(); var face = AnnexMesh.Cyl(Root, new Vector3(Lx + 0.176f, Ly, z), 0.16f, 0.012f, _lens[i], new Vector3(0, 0, 90), 24); face.Name = "Lens" + i;
            AnnexMesh.Tube(Root, new[] { new Vector3(Lx - 0.17f, Ly - 0.05f, z), new Vector3(Lx - 0.3f, 0.35f, z + 0.1f), new Vector3(Lx - 0.36f, 0.02f, z + 0.3f), new Vector3(-hw + 0.03f, 0.03f, z + 0.9f), new Vector3(-hw + 0.03f, 0.5f, z + 0.95f) }, _ => 0.012f, steel, 24, 6); Kit.Box(new Vector3(-hw + 0.05f, 0.62f, z + 0.95f), new Vector3(0.1f, 0.24f, 0.18f), dull, 1f, false);
            _spot[i] = new SpotLight3D { Name = "Spot" + i, Position = new Vector3(Lx + 0.2f, Ly, z), RotationDegrees = new Vector3(0, -90, 0), SpotRange = 12, SpotAngle = 34, SpotAngleAttenuation = 0.6f, SpotAttenuation = 0.6f, LightEnergy = 5f, LightColor = new Color(1f, 0.96f, 0.88f), ShadowEnabled = false }; Root.AddChild(_spot[i]);
            // what the beam shows of the air
            float len = hw - Lx - 0.25f; _beam[i] = new MeshInstance3D { Name = "Beam" + i, Mesh = new CylinderMesh { TopRadius = len * Tan, BottomRadius = 0.16f, Height = len, RadialSegments = 28, Rings = 0, CapTop = false, CapBottom = false }, Position = new Vector3(Lx + 0.2f + len / 2, Ly, z), RotationDegrees = new Vector3(0, 0, -90), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new ShaderMaterial { Shader = _air ??= new Shader { Code = Air } } }; Root.AddChild(_beam[i]);
            // where not to stand: painted on the floor
            foreach (int s in new[] { -1, 1 }) if (i == 0 && s < 0 || i == 2 && s > 0) Kit.Box(new Vector3(0.2f, s < 0 ? 0.003f : 0.007f, z + s * 1.42f), new Vector3(7.2f, 0.006f, 0.07f), yellow, 1f, false, null, s * -18f);
        }
        Kit.Plate("LAMP TEST IN PROGRESS\nKEEP BELOW THE BEAMS\nNOTHING IS TO BE CAST ON THE WALL", new Vector3(-hw + 0.006f, 2.3f, 1.4f), 90, 1.1f, AnnexPlates.Style.Caution); Kit.Plate("LAMP TEST IN PROGRESS\nKEEP BELOW THE BEAMS\nNOTHING IS TO BE CAST ON THE WALL", new Vector3(-hw + 0.006f, 2.3f, 14.2f), 90, 1.1f, AnnexPlates.Style.Caution);
        Model("crate133", new Vector3(-hw + 0.55f, 0, 5.8f), 8, true); Model("cabinet041", new Vector3(-hw + 0.4f, 0, 9.9f), -90, true); Model("trolley150", new Vector3(-hw + 0.55f, 0, 13.4f), 90, true);
        // you, on the wall; and the arm that comes out of the other one
        (_you, _youM) = Shade("You", 0, 0.012f); (_its, _itsM) = Shade("Its", 1, 0.02f);
        _hum = Drone("ev017_hum.wav", new Vector3(Lx, Ly, 7.8f), 16, -6); _slide = Drone("ev017_slide.wav", new Vector3(hw - 0.1f, 1.2f, 7.8f), 14, 0); var shard = AnnexMesh.Solid(new Color(0.8f, 0.85f, 0.88f), 0.2f); _glass = Throws(12, () => { var n = new Node3D(); AnnexMesh.Box(n, Vector3.Zero, new Vector3(0.035f, 0.004f, 0.022f), shard); return n; }, 0.25f, true);
    }

    static Shader? _dark;
    /// <summary>A shadow on a wall: somebody's outline, soft at the edges. 'it': no feet, the lower half of it in rags that move, and an arm that can grow.</summary>
    const string Dark = @"shader_type spatial; render_mode unshaded, depth_draw_never, shadows_disabled;
uniform float it = 0.0; uniform float step_ = 0.0; uniform float raise = 0.0; uniform float reach = 0.0; uniform float side = 1.0; uniform float swell = 0.0; uniform float t = 0.0; uniform float soft = 0.02; uniform float fade = 1.0;
float h2(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float n2(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y); }
float smin(float a, float b, float k){ float h = clamp(0.5 + 0.5 * (b - a) / k, 0.0, 1.0); return mix(b, a, h) - k * h * (1.0 - h); }
float cap(vec2 p, vec2 a, vec2 b, float ra, float rb){ vec2 d = b - a; float h = clamp(dot(p - a, d) / max(dot(d, d), 1e-5), 0.0, 1.0); return length(p - a - d * h) - mix(ra, rb, h); }
vec2 rot(float a){ return vec2(sin(a), -cos(a)); }
void fragment(){
  vec2 p = vec2((UV.x - 0.5) * 4.0, (1.0 - UV.y) * 2.4); float d;
  // the head, the neck, shoulders sloping off it, a chest and a waist
  d = length((p - vec2(0.0, 1.6)) / vec2(0.88, 1.15)) - 0.105; d = smin(d, cap(p, vec2(0.0, 1.5), vec2(0.0, 1.38), 0.05, 0.06), 0.04);
  float b = cap(p, vec2(-0.13, 1.36), vec2(0.13, 1.36), 0.075, 0.075); b = smin(b, cap(p, vec2(0.0, 1.3), vec2(0.0, 0.96), 0.165, 0.125), 0.09); d = smin(d, b, 0.05);
  if (it < 0.5) {
    for (int k = -1; k <= 1; k += 2) { float s = float(k), a = step_ * s; vec2 hip = vec2(0.075 * s, 0.92), knee = hip + 0.44 * rot(a), foot = knee + 0.45 * rot(a - 0.5 * max(0.0, -a)); d = smin(d, cap(p, hip, knee, 0.085, 0.062), 0.04); d = smin(d, cap(p, knee, foot, 0.06, 0.042), 0.02); d = smin(d, cap(p, foot, foot + vec2(0.05, 0.0), 0.04, 0.03), 0.02);
      float up = s * side > 0.0 ? raise : 0.0, b1 = mix(-a * 0.8 + 0.12 * s, s * 1.75, up), b2 = mix(-a * 0.8 + 0.2, s * 2.0, up); vec2 sh = vec2(0.19 * s, 1.36), el = sh + 0.29 * rot(b1), ha = el + 0.27 * rot(b2); d = smin(d, cap(p, sh, el, 0.055, 0.042), 0.04); d = smin(d, cap(p, el, ha, 0.04, 0.03), 0.02); d = smin(d, length(p - ha - 0.04 * rot(b2)) - 0.04, 0.03); }
  } else {
    float low = smoothstep(1.25, 0.2, p.y), n = n2(vec2(p.x * 7.0, p.y * 1.6 + t * 0.7)) + 0.5 * n2(vec2(p.x * 17.0 + 3.0, p.y * 3.0 + t * 1.3)); float w = 0.17 + 0.17 * low; float robe = max(abs(p.x + 0.03 * sin(p.y * 5.0 + t * 1.7) * low) - w, p.y - 1.25); d = smin(d, robe + low * (n - 0.62) * 0.36, 0.08);
    float a = 0.12 + 0.05 * sin(t * 0.9); vec2 o = vec2(-side * 0.2, 1.34), e = o + 0.4 * rot(-side * a); d = smin(d, cap(p, o, e, 0.06, 0.045), 0.05); d = smin(d, cap(p, e, e + 0.46 * rot(-side * a * 0.3), 0.042, 0.022), 0.03);
    // the other arm goes out along the wall, further than an arm goes, and opens its hand
    vec2 q = vec2(p.x * side, p.y); float len = 0.35 + reach; vec2 s0 = vec2(0.17, 1.36), s1 = vec2(0.17 + len * 0.5, 1.36 + 0.13 * sin(reach * 2.0) - 0.22 * (1.0 - min(reach, 1.0))), s2 = vec2(0.17 + len, 1.32 + 0.05 * sin(t * 5.0) - 0.5 * (1.0 - min(reach * 1.6, 1.0))); d = smin(d, cap(q, s0, s1, 0.062, 0.036), 0.05); d = smin(d, cap(q, s1, s2, 0.036, 0.03), 0.03);
    float op = min(1.0, reach * 1.5); for (int k = 0; k < 5; k++) { float f = (float(k) - 2.0) * 0.36 * (0.35 + 0.65 * op) - 0.1; vec2 g = s2 + 0.15 * vec2(cos(f), sin(f)), g2 = g + 0.13 * vec2(cos(f - 0.55), sin(f - 0.55)); d = smin(d, cap(q, s2, g, 0.022, 0.014), 0.015); d = smin(d, cap(q, g, g2, 0.013, 0.004), 0.008); }
    d += (n2(p * 9.0 + vec2(0.0, t * 1.1)) - 0.5) * 0.03 * (1.0 + swell);
  }
  float so = soft * (1.0 + 1.6 * (1.0 - smoothstep(0.0, 1.0, p.y))); ALBEDO = it > 0.5 ? vec3(0.0) : vec3(0.012, 0.012, 0.015); ALPHA = smoothstep(so, -so, d) * (it > 0.5 ? 1.0 : 0.93) * fade * smoothstep(0.0, 0.05, UV.x) * smoothstep(1.0, 0.95, UV.x);
}";
    (MeshInstance3D, ShaderMaterial) Shade(string name, float it, float off)
    {
        var m = new ShaderMaterial { Shader = _dark ??= new Shader { Code = Dark }, RenderPriority = (int)it + 1 }; m.SetShaderParameter("it", it); m.SetShaderParameter("soft", it > 0 ? 0.018f : 0.022f);
        var n = new MeshInstance3D { Name = name, Mesh = new QuadMesh { Size = new Vector2(4, 2.4f), CenterOffset = new Vector3(0, 1.2f, 0) }, MaterialOverride = m, Position = new Vector3(Width / 2 - off, 0, 7.8f), RotationDegrees = new Vector3(0, -90, 0), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; Root.AddChild(n); return (n, m);
    }
    void Mine(float phase, float swing, float raise) { _youM.SetShaderParameter("step_", Mathf.Sin(phase) * swing); _youM.SetShaderParameter("raise", Mathf.Abs(raise)); _youM.SetShaderParameter("side", raise < 0 ? -1f : 1f); _said = new Vector3(phase, swing, raise); }
    void Theirs(float reach, float near) { _itsM.SetShaderParameter("reach", Mathf.Abs(reach)); _itsM.SetShaderParameter("side", reach < 0 ? -1f : 1f); _itsM.SetShaderParameter("swell", near); _itsM.SetShaderParameter("t", _t); _did = new Vector3(reach, near, _blown ? 1 : 0); }
    Vector3 _said, _did;
    protected override void Tell() { Send(0, _said.X % Mathf.Tau, _said.Y, _said.Z); Send(1, _did.X, _did.Y, _did.Z); Send(2, _dark01, 0, 0); }
    protected override void Hears(bool running) { _t += 1 / 70f; var a = Told(0); var c = Told(1); Mine(a.X, a.Y, a.Z); _youM.SetShaderParameter("fade", Told(2).X); Theirs(c.X, c.Y); for (int i = 0; i < 3; i++) _lens[i].EmissionEnergyMultiplier = 0.1f + 0.8f * _spot[i].LightEnergy; }

    float Lamp(int i) => _blown ? 0 : _off[i] <= 0 ? 1 : _off[i] > 1.75f || _off[i] < 0.3f ? (Mathf.Sin(_t * 61 + i) + Mathf.Sin(_t * 37) > 0 ? 0.8f : 0.1f) : 0.02f;
    protected override void Idle(float dt)
    {
        _t += dt; _hum.Want = _blown ? 0 : 1;
        for (int i = 0; i < 3; i++)
        {
            _off[i] = Mathf.Max(0, _off[i] - dt); float k = Lamp(i); if (Now == Phase.Running) k *= Mathf.Lerp(0.45f, 1, Mathf.Clamp((Mathf.Abs(_wz - Lz[i]) - 0.3f) / 1.6f, 0, 1));   // it dims what it stands in
            _spot[i].LightEnergy = 5f * k; _lens[i].EmissionEnergyMultiplier = 0.1f + 4 * k; _beam[i].Visible = k > 0.3f;
        }
        Yours(dt);
    }

    /// <summary>Your shadow on the wall, all the way along (user 2026-12-30: it cut out between the lamps): the lamp you're nearest throws it, ahead of you or behind; halfway to
    /// the next one it's level with you, and there the next takes it over. dark: how black it is (their light, and you leaving it at either end); grip: whether there's enough of it to take hold of.</summary>
    (float z, float m, float top, float dark, float grip)? Cast()
    {
        var p = PlayerLocal; if (!PlayerInside || Player.KillTimer < 0) return null; float dx = p.X - Lx; if (dx < 0.25f) return null; dx = Mathf.Max(dx, 0.8f);
        int i = 0; for (int k = 1; k < 3; k++) if (Mathf.Abs(p.Z - Lz[k]) < Mathf.Abs(p.Z - Lz[i])) i = k; float r = p.Z - Lz[i], a = Mathf.Abs(r), m = Mathf.Min(3.2f, (Width / 2 - Lx) / dx); bool end = i == 0 && r < 0 || i == 2 && r > 0;
        float shift = r * (Mathf.Min(m, 2.2f) - 1) * (1 - Mathf.SmoothStep(0.7f, 2.05f, a)), own = Lamp(i), next = Lamp(end ? i : r < 0 ? i - 1 : i + 1), near = 1 - Mathf.SmoothStep(1.0f, 2.05f, a), light = _blown ? 0 : Mathf.Max(own, end ? 0 : 0.45f + 0.5f * (1 - near) * next);
        float dark = light * (end ? 1 - Mathf.SmoothStep(1.7f, 2.9f, a) : 1) * (_blown ? 0 : 1); return (p.Z + shift, m, Ly + ((Player.Crouch ? 0.95f : 1.74f) - Ly) * m, dark, own * (1 - Mathf.SmoothStep(1.35f, 1.8f, a)));
    }
    float _dark01;
    void Yours(float dt)
    {
        var c = Cast(); _dark01 = Mathf.MoveToward(_dark01, c?.dark ?? 0, dt * 4); _youM.SetShaderParameter("fade", _dark01); _you.Visible = _dark01 > 0.01f; float moved = new Vector2(PlayerLocal.X - _px, PlayerLocal.Z - _pz).Length(); _px = PlayerLocal.X; _pz = PlayerLocal.Z; if (c is not { } s) return; if (moved < 1) _phase += moved * 4.4f; float w = Mathf.Clamp(moved / Mathf.Max(dt, 0.001f) / 1.5f, 0, 1) * 0.5f, h = Player.Crouch ? 0.55f : 1;
        // it isn't quite yours any more once the other has it: the arm goes up, towards it, and the rest is drawn after
        float side = Mathf.Sign(_wz - s.z), pull = Ease(_stretch); _you.Position = new Vector3(Width / 2 - 0.012f, Ly * (1 - s.m), s.z + side * 0.3f * pull); _you.Scale = new Vector3(s.m, s.m * h, 1); Mine(_phase, w, side * Mathf.Max(0.001f, pull));
    }
    float _pz, _way = 1;

    protected override void Begin() { _told = _warned = _blown = false; _touch = _stretch = _reach = 0; _next = 5; _wz = In(0, 11.9f).Z; }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; if (!it.EvOut) return false; float hw = Width / 2; var c = Cast(); float was = _wz;
        // where it waits: across from the next lamp you've to pass; and when you're on the wall, there
        float dir = Far ? -1 : 1, goal = In(0, 13.2f).Z; for (int k = 0; k < 3; k++) { int i = Far ? 2 - k : k; if ((Lz[i] - PlayerLocal.Z) * dir > -0.3f) { goal = Lz[i] + dir * 0.5f; break; } }
        bool stands = c is { } q && q.top > 1.0f && q.grip > 0.3f; if (stands) goal = c!.Value.z; float speed = T < 4 ? 1.0f : stands ? 1.75f : 2.1f; _wz = Mathf.MoveToward(_wz, Mathf.Clamp(goal, 0.7f, Depth - 0.7f), speed * dt * (_reach > 0.5f ? 0.45f : 1));
        float v = (_wz - was) / Mathf.Max(dt, 0.001f); if (_slide.S != null) _slide.S.Position = new Vector3(hw - 0.1f, 1.2f, _wz); _slide.Want = Mathf.Clamp(Mathf.Abs(v) / 1.5f, 0.12f, 1);
        // it leans the way it goes, and breathes; it swells when there's something to take
        float lean = Mathf.Clamp(v * 0.05f, -0.1f, 0.1f), br = 0.03f * Mathf.Sin(_t * 2.2f), near = stands ? Mathf.Clamp(1 - (Mathf.Abs(c!.Value.z - _wz) - 0.5f) / 1.8f, 0, 1) : 0;
        it.EvAt(W(new Vector3(hw - 0.25f, 1, _wz))); _its.Visible = true; _its.Position = new Vector3(hw - 0.02f, br * 0.5f, _wz + lean); _its.Scale = new Vector3(1.15f, 1.1f + 0.24f * near + br, 1); _its.Rotation = new Vector3(0, Mathf.DegToRad(-90), 0);
        if (T > 0.6f && !_told) { _told = true; Say("Three lamps on stands throw their light across the corridor. There is a shadow on the far wall, and nothing in front of it.", 6); }
        // the arm: out along the wall for yours
        bool can = near > 0.05f; float d = can ? Mathf.Abs(c!.Value.z - _wz) : 9; _reach = Mathf.MoveToward(_reach, can && d < 1.9f ? 1 : 0, dt * (can ? 1.4f : 4)); { if (can) _way = Mathf.Sign(c!.Value.z - _wz); Theirs(_way * Mathf.Max(0.001f, Mathf.Clamp((Mathf.Min(d, 1.9f) - 0.45f) / 1.15f, 0.12f, 1.4f) * Ease(_reach)), near); }
        bool has = can && _reach > 0.8f && d < 1.15f;
        if (has && _touch <= 0) { Hear("ev017_reach.wav", new Vector3(hw - 0.1f, 1.5f, _wz), 16); if (!_warned) { _warned = true; Say("On the wall, your shadow lifts its hand. You haven't moved yours.", 4); } }
        _touch = Mathf.Clamp(_touch + (has ? dt : -dt * 1.6f), 0, 1); _stretch = Mathf.MoveToward(_stretch, has ? 1 : 0, dt * 2.6f); if (has) Player.CameraShake = Mathf.Max(Player.CameraShake, 0.8f * _touch);
        if (_touch >= 0.98f) { Hear("ev017_take.wav", PlayerLocal with { Y = 1.2f }, 20); _its.Visible = false; it.EvTake(); return false; }
        // the lamps are old: every few seconds one of them drops out
        if ((_next -= dt) <= 0 && !_blown) { int i = Rand(0, 2); _next = Rnd(3.4f, 5.2f); _off[i] = 2.1f; Hear($"ev017_fail_{Rand(0, 1)}.wav", new Vector3(Lx, Ly, Lz[i]), 18); }
        // out at the other end: and behind you, it finishes with them
        if (Along > 13.4f && !_blown) { for (int k = 0; k < 3; k++) { int i = Far ? k : 2 - k; After(0.28f * k, () => { Hear($"ev080_out_{i % 2}.wav", new Vector3(Lx, Ly, Lz[i]), 24); _glass.Go(new Vector3(Lx + 0.25f, Ly, Lz[i]), 1.2f, 1.6f); _off[i] = 99; }); } After(0.9f, () => { _blown = true; }); SayNear(W(PlayerLocal), "Behind you the lamps go, one after another. There's nothing left to throw a shadow.", 5); _doneAt = T + 1.4f; }
        return !(_doneAt > 0 && T > _doneAt);
    }
    float _doneAt;

    protected override void End(bool left) { _doneAt = 0; _its.Visible = false; _slide.Want = 0; _touch = _stretch = _reach = 0; It?.EvEnd(Gone()); }
    protected override void Aftermath() => _blown = true;
    protected override void Again() { _blown = false; _glass.Hide(); for (int i = 0; i < 3; i++) _off[i] = 0; }
    protected override void TestStep(int step, string arg, Action<float> to)
    {
        if (arg.Contains("stand")) { if (step == 8) to(3.7f); return; }
        Player.Crouch = arg.Contains("low"); if (arg.Contains("mid")) { if (step == 8) to(3.4f); return; } if (arg.Contains("low") && step == 8) to(3.7f); if (!arg.Contains("low") && step >= 6) to(Mathf.Min(14.4f, 1.6f + (step - 6) * 1.1f));
        GD.Print($"[evtest] 017 lamps {string.Join(" ", System.Linq.Enumerable.Select(_spot, l => $"{l.LightEnergy:0.0}/{l.IsVisibleInTree()}"))} dark {_dark01:0.00}"); GD.Print($"[evtest] 017 wall {_wz:0.0} shadow {(Cast() is { } c ? $"{c.z:0.0} x{c.m:0.0} top {c.top:0.0}" : "none")} reach {_reach:0.0} touch {_touch:0.00}");
    }
}
