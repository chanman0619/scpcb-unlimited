using System;
using System.Linq;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-008's event room. Its ability: the dead don't stay down. A quarantine ward, five beds, five sheets with somebody under them, five flat lines.
/// Then one of the monitors finds a pulse. Each has a chest strap: pull it tight before they sit up and they stay where they are. Miss one, and it's
/// off the bed and after you, and bullets won't stop it.
/// </summary>
public sealed class Ev008 : EventRoom
{
    public override string Scp => "008"; public override string Zone => "HCZ";
    internal override bool Known => true;
    static bool Up(Npc008 n) => GodotObject.IsInstanceValid(n) && !n.IsDead && n.State > 0;
    protected override string About => $"008-1 about: {Npc008.All.Count(Up)}";
    protected override bool Out => Npc008.All.Any(Up) || _test;
    protected override Vector3 ScpAt => W(new Vector3(0, -40, 0));   // (whoever else has it stays where they are: these are its own)
    protected override void LetOut(AnnexModule m) => _test = true;
    bool _test;
    const int N = 5; const float Top = 0.8f, Wakes = 4.6f; static readonly (int s, float z)[] Beds = { (-1, 4.4f), (1, 6.2f), (-1, 8.0f), (1, 9.8f), (-1, 11.6f) }; static readonly float[] Starts = { 1.6f, 5.4f, 8.6f, 11.2f, 13.2f };
    readonly AnnexFigure[] _fig = new AnnexFigure[N]; readonly ShaderMaterial[] _sheet = new ShaderMaterial[N], _trace = new ShaderMaterial[N]; readonly Node3D[] _strap = new Node3D[N], _slack = new Node3D[N]; readonly float[] _w = new float[N]; readonly int[] _s = new int[N];   // 0 dead, 1 waking, 2 strapped, 3 up and gone
    float _t, _over; readonly int[] _order = { 0, 1, 2, 3, 4 }; static Shader? _cloth, _ecg;
    const string Cloth = @"shader_type spatial; render_mode cull_disabled; uniform float sit = 0.0; uniform float slide = 0.0; uniform float stir = 0.0; uniform float clock = 0.0; uniform float held = 0.0;
float g(float x, float c, float w){ float d = (x - c) / w; return exp(-d * d); } float h2(vec2 p){ return fract(sin(dot(p, vec2(12.9, 78.2))) * 43758.5); } float nz(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y); }
vec3 at(vec2 q){ float u = q.y + 0.5, v = q.x; float s = slide; u = mix(u, 0.52 + 0.48 * u, s); float a = abs(v) * 2.0; float body = max(max(0.24 * g(u, 0.1, 0.08), 0.265 * g(u, 0.32, 0.22)), max(0.225 * g(u, 0.58, 0.26), max(0.18 * g(u, 0.8, 0.2), 0.29 * g(u, 0.955, 0.06)))); body += stir * 0.05 * sin(clock * 21.0 + u * 14.0) * g(u, 0.35, 0.25); body -= held * 0.05 * g(u, 0.33, 0.04); float w = mix(0.98, 0.8, g(u, 0.85, 0.3)); w = mix(w, 0.55, g(u, 0.07, 0.06)); float y = body * (1.0 - smoothstep(w * 0.55, w, a)) + 0.012; float x = v * 1.16; float edge = smoothstep(0.70, 1.0, a); x = sign(v) * min(abs(x), 0.415 + 0.02 * edge); y -= edge * (0.26 + 0.05 * sin(u * 23.0) + 0.05 * nz(vec2(u * 9.0, 2.0)));
 y += (nz(vec2(v * 9.0, u * 22.0)) - 0.5) * (0.018 + 0.16 * s * (1.0 - edge)); float z = (u - 0.5) * 2.02; if (u < 0.52) { float ang = sit * 1.35 * (1.0 - s); float r = (0.52 - u) * 2.02; float yy = y; z = 0.0404 - r * cos(ang) + yy * sin(ang) * -0.0; y = yy * cos(ang) + r * sin(ang); } return vec3(x, y, z); }
void vertex(){ vec2 q = VERTEX.xz / vec2(1.0, 2.0); vec3 p = at(q), a = at(q + vec2(0.012, 0.0)), b = at(q + vec2(0.0, 0.008)); VERTEX = p; NORMAL = normalize(cross(b - p, a - p)); }
void fragment(){ float st = nz(UV * vec2(7.0, 11.0)) * nz(UV * vec2(3.0, 4.0) + 5.0); ALBEDO = mix(vec3(0.66, 0.69, 0.66), vec3(0.34, 0.16, 0.12), smoothstep(0.42, 0.7, st) * 0.75) * (0.93 + 0.07 * nz(UV * 160.0)); ROUGHNESS = 1.0; SPECULAR = 0.05; if (!FRONT_FACING) NORMAL = -NORMAL; }";
    const string Ecg = @"shader_type spatial; render_mode unshaded, shadows_disabled; uniform float live = 0.0; uniform float clock = 0.0;
float beat(float x){ x = fract(x); return 0.75 * exp(-pow((x - 0.4) * 34.0, 2.0)) - 0.3 * exp(-pow((x - 0.46) * 40.0, 2.0)) + 0.14 * exp(-pow((x - 0.66) * 14.0, 2.0)) + 0.08 * exp(-pow((x - 0.24) * 20.0, 2.0)); }
void fragment(){ vec2 g = abs(fract(UV * vec2(12.0, 8.0)) - 0.5); vec3 c = vec3(0.0, 0.05, 0.03) + vec3(0.0, 0.07, 0.04) * step(0.47, max(g.x, g.y)); float head = fract(clock * 0.42); float age = fract(head - UV.x); float rate = 2.0 + 3.0 * live; float y = 0.55 - 0.42 * step(0.01, live) * beat(UV.x * rate + floor(clock * 0.42) * 0.37) * min(1.0, live * 3.0); float w = 0.012 + 0.03 * abs(dFdx(y)) / max(dFdx(UV.x), 1e-4) * 0.02; float l = 1.0 - smoothstep(w, w + 0.022, abs(UV.y - y)); vec3 k = mix(vec3(0.25, 1.0, 0.5), vec3(1.0, 0.25, 0.15), step(0.45, live)); ALBEDO = c + k * l * (1.0 - age) * 1.5; }";

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.54f), 0.5f, 0.45f); var pad = AnnexMesh.Solid(new Color(0.22f, 0.3f, 0.29f), 0.9f); var web = AnnexMesh.Solid(new Color(0.5f, 0.33f, 0.1f), 0.95f); var dark = AnnexMesh.Solid(new Color(0.07f, 0.075f, 0.08f), 0.8f); var cream = AnnexMesh.Solid(new Color(0.68f, 0.68f, 0.62f), 0.75f); var tube = AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.21f), 0.9f);
        foreach (float z in new[] { 2.2f, 7.8f, 13.4f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.86f, 1f, 0.93f), 1.35f, 9);
        for (int i = 0; i < N; i++)
        {
            var (s, z) = Beds[i]; float cx = s * (hw - 1.28f); var b = new Node3D { Name = "Bed" + i, Position = new Vector3(cx, 0, z), RotationDegrees = new Vector3(0, s < 0 ? 90 : -90, 0) }; Root.AddChild(b);   // its head (-z) to the wall
            AnnexMesh.Box(b, new Vector3(0, Top - 0.05f, 0), new Vector3(0.76f, 0.09f, 2.0f), pad); AnnexMesh.Box(b, new Vector3(0, Top - 0.115f, 0), new Vector3(0.8f, 0.04f, 2.04f), steel); AnnexMesh.Box(b, new Vector3(0, Top + 0.02f, -0.8f), new Vector3(0.52f, 0.06f, 0.32f), cream); foreach (int x in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 }) { AnnexMesh.Cyl(b, new Vector3(x * 0.34f, 0.4f, k * 0.82f), 0.018f, 0.6f, steel, null, 10); AnnexMesh.Cyl(b, new Vector3(x * 0.34f, 0.06f, k * 0.82f), 0.06f, 0.035f, dark, new Vector3(0, 0, 90), 14); } foreach (int k in new[] { -1, 1 }) AnnexMesh.Cyl(b, new Vector3(0, 0.3f, k * 0.82f), 0.014f, 0.68f, steel, new Vector3(0, 0, 90), 8);
            Kit.Box(new Vector3(cx, Top / 2, z), new Vector3(2.0f, Top, 0.76f), steel, 1f, true).Visible = false;
            _fig[i] = AnnexFigure.Make("GFX\\npcs\\zombiesurgeon.b3d", 323); _fig[i].Name = "Dead" + i; b.AddChild(_fig[i]);
            _sheet[i] = new ShaderMaterial { Shader = _cloth ??= new Shader { Code = Cloth } }; b.AddChild(new MeshInstance3D { Name = "Sheet" + i, Mesh = new PlaneMesh { Size = new Vector2(1, 2), SubdivideWidth = 34, SubdivideDepth = 60 }, MaterialOverride = _sheet[i], Position = new Vector3(0, Top, 0), CustomAabb = new Aabb(new Vector3(-0.7f, -0.5f, -1.2f), new Vector3(1.4f, 2f, 2.4f)) });
            // the strap: hanging down either side till it's pulled, then flat over the chest
            var sl = _slack[i] = new Node3D { Name = "Slack" + i }; b.AddChild(sl); foreach (int x in new[] { -1, 1 }) { AnnexMesh.Box(sl, new Vector3(x * 0.455f, Top - 0.32f, -0.36f), new Vector3(0.008f, 0.5f, 0.07f), web, new Vector3(0, 0, x * 3)); AnnexMesh.Box(sl, new Vector3(x * 0.468f, Top - 0.58f, -0.36f), new Vector3(0.02f, 0.07f, 0.09f), steel); }
            var st = _strap[i] = new Node3D { Name = "Strap" + i, Visible = false }; b.AddChild(st); AnnexMesh.Inst(AnnexMesh.Tube(new[] { new Vector3(-0.455f, Top - 0.12f, -0.34f), new Vector3(-0.4f, Top + 0.1f, -0.34f), new Vector3(-0.2f, Top + 0.262f, -0.34f), new Vector3(0, Top + 0.285f, -0.34f), new Vector3(0.2f, Top + 0.262f, -0.34f), new Vector3(0.4f, Top + 0.1f, -0.34f), new Vector3(0.455f, Top - 0.12f, -0.34f) }, _ => 0.036f, 24, 8), web, st, Vector3.Zero); AnnexMesh.Box(st, new Vector3(0, Top + 0.325f, -0.34f), new Vector3(0.1f, 0.025f, 0.09f), steel);
            int n = i; ClickBox(new Vector3(cx, Top + 0.12f, z), new Vector3(1.9f, 0.5f, 0.9f), 2.2f, () => Strap(n));
            // the monitor over its head
            var m = new Vector3(s * (hw - 0.13f), 1.95f, z); Kit.Box(m, new Vector3(0.26f, 0.42f, 0.56f), cream, 1f, false); Kit.Box(m + new Vector3(-s * 0.131f, 0.02f, 0), new Vector3(0.006f, 0.34f, 0.5f), dark, 1f, false); _trace[i] = new ShaderMaterial { Shader = _ecg ??= new Shader { Code = Ecg } }; Root.AddChild(new MeshInstance3D { Name = "Trace" + i, Mesh = new QuadMesh { Size = new Vector2(0.45f, 0.29f) }, MaterialOverride = _trace[i], Position = m + new Vector3(-s * 0.138f, 0.02f, 0), RotationDegrees = new Vector3(0, s < 0 ? 90 : -90, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); AnnexMesh.Tube(Root, new[] { m + new Vector3(-s * 0.05f, -0.2f, 0.18f), m + new Vector3(-s * 0.12f, -0.55f, 0.24f), new Vector3(s * (hw - 0.55f), Top + 0.12f, z + 0.3f) }, _ => 0.007f, tube, 12, 6); Kit.Plate($"BED {i + 1}   DECEASED", new Vector3(s * (hw - 0.006f), 2.42f, z), s < 0 ? 90 : -90, 0.6f, AnnexPlates.Style.White);
        }
        foreach (int s in new[] { -1, 1 }) { float z = s < 0 ? 1.9f : 13.8f; Kit.Plate("QUARANTINE WARD - SCP-008\nIF A MONITOR FINDS A PULSE\nSTRAP THE PATIENT DOWN AT ONCE", new Vector3(s * (hw - 0.006f), 1.85f, z), s < 0 ? 90 : -90, 1.15f, AnnexPlates.Style.Danger); } Lay();
    }
    void Lay() { for (int i = 0; i < N; i++) { _w[i] = 0; _s[i] = 0; _fig[i].Visible = true; Pose(i); } }

    /// <summary>One bed as it is: flat under its sheet; twitching; sat straight up with the sheet running off it; down over the end of the bed.</summary>
    void Pose(int i)
    {
        float w = _w[i], u = _s[i] == 2 ? 0 : w / Wakes, stir = _s[i] == 2 ? 0.35f + 0.65f * Mathf.Max(0, Mathf.Sin(_t * 0.9f + i * 2) * Mathf.Sin(_t * 2.3f)) : u <= 0 ? 0 : Mathf.Min(1, u * 5) * (0.35f + 0.65f * Mathf.Max(0, Mathf.Sin(_t * 5.1f) * Mathf.Sin(_t * 3.7f))) * (1 - Ease((u - 0.36f) / 0.12f)), sit = Ease((u - 0.42f) / 0.26f), off = Ease((u - 0.74f) / 0.26f), slide = Ease((u - 0.5f) / 0.24f);
        if (_s[i] == 3) { sit = slide = 1; stir = 0; } var c = _sheet[i]; c.SetShaderParameter("sit", sit); c.SetShaderParameter("slide", slide); c.SetShaderParameter("stir", stir); c.SetShaderParameter("clock", _t); c.SetShaderParameter("held", _s[i] == 2 ? 1f : 0f); _trace[i].SetShaderParameter("live", _s[i] == 0 ? 0f : _s[i] == 3 ? 0f : 0.25f + 0.75f * Mathf.Min(1, w / Wakes * 1.6f)); _trace[i].SetShaderParameter("clock", _t + i * 0.7f); if (_strap[i].Visible != (_s[i] == 2)) { _strap[i].Visible = _s[i] == 2; _slack[i].Visible = _s[i] != 2; }
        var f = _fig[i]; if (!f.Visible) return; f.SetFrame(323 + 6 * Mathf.Sin(_t * 1.3f) * sit); var lie = new Basis(Vector3.Left, new Vector3(0, 0, -1), Vector3.Down); var q = lie.GetRotationQuaternion().Slerp(new Quaternion(Vector3.Up, Mathf.Pi), Ease((off - 0.35f) / 0.6f)); f.Basis = new Basis(q);
        // (by its hips: along the bed to the end of it, and only then the legs down and the weight on them)
        var hip = new Vector3(0, Top - 0.01f + 0.09f * sit + 0.012f * stir * Mathf.Sin(_t * 31), Mathf.Lerp(-0.06f, 0.92f, Ease(off / 0.55f))).Lerp(new Vector3(0, 0.94f, 1.42f), Ease((off - 0.55f) / 0.45f)); f.Position = hip - q * Vector3.Up * 0.94f; if (f.Position.Y < 0) f.Position = f.Position with { Y = 0 };
        if (sit <= 0 && stir <= 0) return; var bb = f.GetParent<Node3D>().GlobalBasis; Vector3 head = (bb * Vector3.Forward).Normalized(), d = head.Slerp((Vector3.Up - head * 0.16f).Normalized(), Mathf.Clamp(sit + 0.10f * stir, 0, 1)); f.AimWorld(new[] { "spine1" }, new[] { "neck" }, d.Lerp(Vector3.Up, off)); if (sit > 0.3f && f.Sk != null) f.Reach((f.Sk.GlobalBasis.Inverse() * (-head + Vector3.Down * (0.45f - 0.3f * off))).Normalized(), 0.75f * Ease((sit - 0.3f) / 0.6f), 0.3f);
    }
    void Strap(int i)
    {
        if (_s[i] == 2) { Say("The strap is as tight as it goes. The sheet heaves under it.", 2.5f); return; } if (_s[i] == 3) { Say("The bed is empty. It's still warm.", 2.5f); return; } if (_w[i] > Wakes * 0.5f) { Say("Too late for that.", 2); return; } bool was = _s[i] == 1; if (!was && Now != Phase.Running) { Say("A sheet, and somebody under it. The strap hangs loose at the side.", 3); return; }
        _s[i] = 2; Hear("ev008_strap.wav", new Vector3(Beds[i].s * 3.2f, 1, Beds[i].z), 14); if (was) Hear("ev008_held.wav", new Vector3(Beds[i].s * 3.6f, 1, Beds[i].z), 18); Say(was ? "You haul the strap tight. Something throws itself against it, once, twice." : "You pull the strap tight across a chest that isn't moving. Yet.", 3);
    }
    protected override void Tell() { for (int i = 0; i < N; i++) Send(i, _s[i], _w[i], _t); }
    protected override void Hears(bool running) { for (int i = 0; i < N; i++) { _s[i] = Mathf.RoundToInt(Told(i).X); _w[i] = Told(i).Y; _t = Told(i).Z; Pose(i); } }
    protected override void Idle(float dt) { _t += dt; for (int i = 0; i < N; i++) if (_s[i] != 0 || Now == Phase.Running || Engine.GetPhysicsFrames() % 4 == 0) Pose(i); }
    protected override void Begin() { _over = 0; for (int i = 0; i < N; i++) _order[i] = Far ? N - 1 - i : i; }

    protected override bool Run(float dt, float ft)
    {
        float s0 = T - dt; bool done = true;
        for (int k = 0; k < N; k++)
        {
            int i = _order[k]; var (s, z) = Beds[i]; var bed = new Vector3(s * 3.2f, 1, z); if (_s[i] == 0) { if (T >= Starts[k]) { _s[i] = 1; _w[i] = 0; if (k == 0) Say("One of the monitors has found a pulse.", 4); Hear("ev008_pulse.wav", new Vector3(s * 4.3f, 1.95f, z), 26); } else done = false; continue; } if (_s[i] != 1) continue;
            done = false; float a = _w[i] / Wakes; _w[i] += dt; float b = _w[i] / Wakes; bool At(float t) => a < t && b >= t; if (At(0.06f)) Hear($"ev008_stir_{i % 2}.wav", bed, 18); if (At(0.4f)) { Hear("ev008_sit.wav", bed, 24); if (k < 2) Say(k == 0 ? "The sheet sits up." : "Another.", 2.5f); } if (At(0.74f)) Hear("ev008_down.wav", bed with { X = s * 2 }, 20);
            if (b >= 1) { _s[i] = 3; _fig[i].Visible = false; var at = W(new Vector3(s * (Width / 2 - 1.28f - 1.3f), 0, z)); var to = W(PlayerLocal) - at; if (ScpcbD.Game.Events.EventSystem.Current?.Raise008(ToBlitz(at)) is { } n) n.Up(Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z))); Hear($"ev008_groan_{i % 2}.wav", bed, 22); }
        }
        if (done) { _over += dt; if (_over > 1.5f) { int held = _s.Count(q => q == 2); Say(held == N ? "Five straps, five patients. The beds creak. Nobody is getting up." : held == 0 ? "Every bed is empty." : "The rest of them pull at their straps.", 4); return false; } } return T < 60;
    }
    protected override void End(bool left) { for (int i = 0; i < N; i++) { if (_s[i] == 1) { _s[i] = 0; _w[i] = 0; } Pose(i); } }
    protected override void Aftermath() { for (int i = 0; i < N; i++) { _s[i] = 3; _fig[i].Visible = false; Pose(i); } }
    protected override void Again() { Lay(); _test = false; foreach (var n in Npc008.All.ToArray()) if (GodotObject.IsInstanceValid(n)) n.QueueFree(); }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("strap")) for (int i = 0; i < N; i++) if (_s[i] == 1 && (i != 1 || arg.Contains("all"))) Strap(i); GD.Print($"[evtest] 008 beds {string.Join(" ", Enumerable.Range(0, N).Select(i => $"{_s[i]}:{_w[i]:0.0}"))} up {Npc008.All.Count(Up)} infect {Player.Infect:0.0} at {string.Join(" ", Npc008.All.Where(Up).Select(n => $"{L(n.GlobalPosition):0.0}"))}"); }
}
