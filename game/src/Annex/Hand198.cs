using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// The hand SCP-198 has (user 2026-12-31: "scp-198 needs a better viewmodel"): sculpted round each of its five shapes and grown onto it, the skin
/// run out over the glaze in a raw film, with veins going on across the cup from where it stops. In the cup's own space: its axis is y, its foot at
/// 0, the eyes at +z, the arm away to the right and down. The palm's on the right, the fingers go round behind, the thumb across the front.
/// </summary>
public static class Hand198
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static readonly Dictionary<int, ArrayMesh> _made = new();
    /// <summary>Outside radius at the foot and at the top, height of the straight part, and where the middle of the grip is.</summary>
    static readonly (float r0, float r1, float h, float mid)[] Form = { (0.0412f, 0.0412f, 0.093f, 0.048f), (0.0332f, 0.0332f, 0.108f, 0.06f), (0.0318f, 0.0318f, 0.14f, 0.074f), (0.0295f, 0.0425f, 0.1f, 0.05f), (0.0212f, 0.0272f, 0.066f, 0.032f) };
    static readonly Vector3 ArmDir = V(0.5f, -0.42f, 0.76f).Normalized();

    static float Cone(Vector3 p, Vector3 a, Vector3 b, float ra, float rb) { var pa = p - a; var ba = b - a; float h = Mathf.Clamp(pa.Dot(ba) / ba.Dot(ba), 0, 1); return (pa - ba * h).Length() - Mathf.Lerp(ra, rb, h); }
    static float U(float a, float b, float k) => AnnexSdf.SMin(a, b, k);
    static float H3(int x, int y, int z) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; } }
    static float N(Vector3 p) { int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y), z = Mathf.FloorToInt(p.Z); float u = p.X - x, v = p.Y - y, w = p.Z - z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); float L(float a, float b, float t) => a + (b - a) * t; return L(L(L(H3(x, y, z), H3(x + 1, y, z), u), L(H3(x, y + 1, z), H3(x + 1, y + 1, z), u), v), L(L(H3(x, y, z + 1), H3(x + 1, y, z + 1), u), L(H3(x, y + 1, z + 1), H3(x + 1, y + 1, z + 1), u), v), w); }

    sealed class Shape
    {
        public float R0, R1, H, Mid; public Vector3 Wrist; public Vector3[][] Fing = new Vector3[4][]; public Vector3[] Thumb = null!, Root = new Vector3[4]; public Vector3[][] Veins = null!;
        public float R(float y) => Mathf.Lerp(R0, R1, Mathf.Clamp(y / H, 0, 1));
        public Vector3 Ring(float deg, float y, float o) { float a = Mathf.DegToRad(deg), r = R(y) + o; return V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
        public Shape(int f)
        {
            (R0, R1, H, Mid) = Form[f]; float s = 0.05f / (R(Mid) + 0.009f); Wrist = V(R(Mid) + 0.034f, Mid - 0.014f, 0.068f);
            for (int i = 0; i < 4; i++) { float y = Mid + 0.031f - 0.0198f * i, k = new[] { 0.97f, 1.08f, 1.02f, 0.82f }[i], a = -16 - 5 * (i == 0 || i == 3 ? 0 : 1); Root[i] = Wrist + V(-0.006f + 0.002f * i, 0.013f - 0.0086f * i, -0.004f); Fing[i] = new[] { Ring(a, y, 0.0178f - 0.0015f * (i == 3 ? 1 : 0)), Ring(a - 46 * s * k, y + 0.0015f * (1 - i), 0.0122f), Ring(a - 82 * s * k, y - 0.001f * i, 0.0094f), Ring(a - 110 * s * k, y - 0.002f * i, 0.0076f) }; }
            Thumb = new[] { Wrist + V(-0.008f, 0.016f, 0.004f), Ring(50, Mid + 0.014f, 0.0168f), Ring(50 + 37 * s, Mid + 0.027f, 0.0118f), Ring(50 + 66 * s, Mid + 0.036f, 0.0088f) };
            var g = new Random(1980 + f); float Rn() => (float)g.NextDouble(); Veins = Enumerable.Range(0, 11).Select(i => { bool front = i < 8; float a = front ? 40 + 14 * i : -60 - 40 * (i - 8), y = Mid + (front ? 0.034f - 0.0085f * i : -0.03f + 0.02f * (i - 8)); int n = 7 + g.Next(5); var l = new Vector3[n]; float up = (Rn() - 0.45f) * 0.8f; for (int j = 0; j < n; j++) { l[j] = Ring(a, Mathf.Clamp(y, 0.004f, H - 0.005f), 0.0002f); up += (Rn() - 0.5f) * 1.3f; up = Mathf.Clamp(up, -1.2f, 1.2f); a += (front ? 1 : -1) * (5 + 5 * Rn()) * s; y += up * 0.006f; } return l; }).ToArray();
        }
        float Bones(Vector3 p)
        {
            float d = Cone(p, Wrist, Wrist + ArmDir * 0.2f, 0.0235f, 0.036f); d = U(d, Cone(p, Wrist + V(0.002f, 0.007f, 0), Wrist + ArmDir * 0.2f + V(0, 0.01f, 0), 0.019f, 0.03f), 0.01f);
            float palm = 9; for (int i = 0; i < 4; i++) palm = U(palm, Cone(p, Root[i], Fing[i][0], 0.0135f, 0.0108f), 0.0065f); d = U(d, palm, 0.012f); d = U(d, Cone(p, Thumb[0], Thumb[1], 0.0185f, 0.0122f), 0.014f);   // (the ball of the thumb)
            float th = Cone(p, Thumb[1], Thumb[2], 0.0112f, 0.0096f); th = U(th, Cone(p, Thumb[2], Thumb[3], 0.0098f, 0.0086f), 0.003f); th = U(th, (p - Thumb[2]).Length() - 0.0106f, 0.004f); d = U(d, th, 0.006f);
            for (int i = 0; i < 4; i++) { float q = i == 3 ? 0.84f : 1; var f = Fing[i]; float g = Cone(p, f[0], f[1], 0.0104f * q, 0.0088f * q); g = U(g, Cone(p, f[1], f[2], 0.0088f * q, 0.0079f * q), 0.002f); g = U(g, Cone(p, f[2], f[3], 0.0079f * q, 0.0069f * q), 0.002f); g = U(g, (p - f[0]).Length() - 0.0116f * q, 0.004f); g = U(g, (p - f[1]).Length() - 0.0095f * q, 0.003f); d = U(d, g, 0.0028f); }
            // tendons to the knuckles, standing out: it's gripping
            for (int i = 0; i < 4; i++) { var o = V(0.0088f, 0, -0.002f); d = U(d, Cone(p, Root[i] + o * 1.15f, Fing[i][0] + o * 0.7f, 0.0024f, 0.0028f), 0.005f); } return d;
        }
        public float Vein(Vector3 p) { float d = 9; foreach (var l in Veins) for (int j = 0; j + 1 < l.Length; j++) { float a = 0.0021f * (1 - j / (float)l.Length) + 0.0003f, b = 0.0021f * (1 - (j + 1f) / l.Length) + 0.0003f; d = Mathf.Min(d, Cone(p, l[j], l[j + 1], a, b)); } return d; }
        public float Side(Vector3 p) => Mathf.Sqrt(p.X * p.X + p.Z * p.Z) - R(p.Y);
        public float Film(Vector3 p, float hand) => 0.0034f * (1 - Mathf.SmoothStep(0.001f, 0.015f + 0.02f * (N(p * 95) - 0.35f) + 0.007f * N(p * 260), hand));
        public float D(Vector3 p)
        {
            float d = Bones(p); if (d > 0.06f) return d; float side = Side(p); bool on = p.Y > 0.001f && p.Y < H + 0.002f;
            if (on && side < 0.02f) { float t = Film(p, d); if (t > 0.0002f) d = U(d, side - t, 0.0065f); d = U(d, Vein(p), 0.0022f); } d -= 0.0005f * (N(p * 420) - 0.5f) + 0.0003f * (N(p * 150) - 0.5f);
            if (p.Y < H + 0.03f) d = Mathf.Max(d, -(side + 0.0004f)); return d;   // (never inside the cup)
        }
        public Color Paint(Vector3 p)
        {
            float hand = Bones(p), side = Side(p), vein = Vein(p); bool on = p.Y < H + 0.004f; float a = N(p * 70), b = N(p * 210 + V(4, 1, 7)); var c = new Color(0.74f, 0.55f, 0.45f).Lerp(new Color(0.66f, 0.42f, 0.35f), Mathf.Clamp((a - 0.42f) * 2, 0, 1)).Lerp(new Color(0.8f, 0.62f, 0.5f), Mathf.Clamp((b - 0.55f) * 1.6f, 0, 1) * 0.5f);
            foreach (var k in Fing.Select(x => x[0]).Concat(Fing.Select(x => x[1])).Append(Thumb[2])) c = c.Lerp(new Color(0.76f, 0.43f, 0.36f), 0.55f * Mathf.Exp(-Mathf.Pow((p - k).Length() / 0.0125f, 4)));
            // blue veins over the back of the hand, darker and thicker nearer the cup
            float v = Mathf.Pow(1 - Mathf.Abs(N(p * 46 + V(3, 8, 1) + V(1, 1, 1) * a * 1.6f) * 2 - 1), 10); c = c.Lerp(new Color(0.33f, 0.24f, 0.36f), v * Mathf.Clamp(0.85f - side * 14, 0.12f, 0.75f));
            // nails
            void Nail(Vector3 tip, Vector3 before, float w, float len) { var dir = (tip - before).Normalized(); var o = V(tip.X, 0, tip.Z).Normalized(); o = (o - dir * o.Dot(dir)).Normalized(); var q = p - tip; float l = q.Dot(dir) - 0.001f, x = q.Dot(dir.Cross(o)), n = q.Dot(o); if (n < w * 0.55f) return; float e = Mathf.Pow(Mathf.Abs(l) / len, 3) + Mathf.Pow(Mathf.Abs(x) / w, 3); if (e < 1) c = l > len * 0.72f ? new Color(0.88f, 0.82f, 0.7f) : new Color(0.83f, 0.58f, 0.52f); else if (e < 1.5f) c = c.Lerp(new Color(0.42f, 0.2f, 0.17f), 0.6f); }
            Nail(Thumb[3], Thumb[2], 0.0068f, 0.0085f); foreach (var f in Fing) Nail(f[3], f[2], 0.0052f, 0.007f);
            // where it's grown on: raw, wet, paler blisters, then only veins
            if (on) { float raw = Mathf.Clamp(1.15f - Mathf.Max(0, side) / 0.0075f, 0, 1) * Mathf.Clamp(0.55f + hand / 0.006f, 0, 1); var meat = new Color(0.52f, 0.13f, 0.1f).Lerp(new Color(0.7f, 0.32f, 0.24f), b).Lerp(new Color(0.78f, 0.6f, 0.4f), Mathf.Clamp((N(p * 330) - 0.72f) * 6, 0, 1) * 0.8f); c = c.Lerp(meat, raw * (0.6f + 0.4f * a)); if (vein < 0.0012f && hand > 0.004f) c = c.Lerp(new Color(0.24f, 0.05f, 0.11f), 0.85f); }
            const float h = 0.0012f; var g = V(D(p + V(h, 0, 0)) - D(p - V(h, 0, 0)), D(p + V(0, h, 0)) - D(p - V(0, h, 0)), D(p + V(0, 0, h)) - D(p - V(0, 0, h))); g = g.LengthSquared() > 1e-12f ? g.Normalized() : Vector3.Up; var at = p + g * 0.006f; float ao = Mathf.Clamp(Mathf.Min(D(at), on ? Mathf.Max(Side(at), 0.0005f) + 0.002f : 9) / 0.006f, 0, 1); c = c * (0.45f + 0.55f * ao); return new Color(c.R, c.G, c.B);
        }
    }
    static Task<AnnexSdf.Data> Job(int f) => ScpcbD.Player.HandSculpt.Piece("cup198_" + f, () => { var s = new Shape(f); float y0 = Mathf.Min(-0.02f, s.Mid - 0.085f); return AnnexSdf.Compute(s.D, s.Paint, new Aabb(V(-0.056f, y0, -0.062f), V(0.21f, s.Mid + 0.062f - y0, 0.198f)), 0.0015f, 8, 6); });   // (kept in hands.bin)
    public static void Preload() { for (int f = 0; f < 5; f++) Job(f); }
    static ShaderMaterial? _skin;
    public static void Put(Node3D r, int f)
    {
        if (!_made.TryGetValue(f, out var m) || !GodotObject.IsInstanceValid(m)) m = _made[f] = AnnexSdf.Build(Job(f).Result); if (_skin == null) { _skin = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/viewmodel.gdshader") }; foreach (var (k, v) in new (string, Variant)[] { ("vcol", true), ("fill", 0.22f), ("rough", 0.5f), ("metal", 0f), ("spec", 0.45f), ("triplanar", true), ("tri_scale", 14f), ("use_normal", true), ("normal_depth", 0.55f), ("normal_tex", TextureCache.Load(AnnexMesh.AssetPath("flesh031_n.png"))!) }) _skin.SetShaderParameter(Sn.Of(k), v); } var skin = new MeshInstance3D { Name = "Skin", Mesh = m, MaterialOverride = _skin }; skin.SetMeta(Sn.Of("own_mat"), true); r.AddChild(skin);
        var w = new Shape(f).Wrist; var x = Vector3.Up.Cross(ArmDir).Normalized(); r.AddChild(new MeshInstance3D { Name = "Sleeve", Mesh = ScpcbD.Player.HandSculpt.Sleeve(0.32f), MaterialOverride = ScpcbD.Player.ViewHands.Cloth, Transform = new Transform3D(new Basis(x, ArmDir.Cross(x), ArmDir), w + ArmDir * 0.04f + V(0, 0.004f, 0)) }); r.GetChild(-1).SetMeta(Sn.Of("own_mat"), true);
    }

    // ---------------------------------------------------------------- what's in it

    /// <summary>What it has been found to hold (the article: a body's own fluids and wastes, and mixtures of them, never the same for long): the word, its colours, how thick it is, and what each one is to drink.</summary>
    public static readonly (string name, Color body, Color scum, float thick, string drink)[] In =
    {
        ("spit", new(0.62f, 0.64f, 0.6f), new(0.88f, 0.9f, 0.88f), 0.35f, "It's spit. Warm, and strung together, so that it all goes down as one thing."),
        ("sweat", new(0.5f, 0.47f, 0.36f), new(0.68f, 0.65f, 0.52f), 0.05f, "It's sweat. Salt, and thin, and it smells of somebody who has been running."),
        ("blood", new(0.24f, 0.012f, 0.01f), new(0.4f, 0.04f, 0.03f), 0.25f, "It's blood. It tastes of coins, and it's exactly as warm as you are."),
        ("bile", new(0.4f, 0.4f, 0.05f), new(0.62f, 0.58f, 0.16f), 0.3f, "It's bile. Your throat shuts on it, and you have to swallow it twice."),
        ("mucus", new(0.45f, 0.5f, 0.27f), new(0.72f, 0.74f, 0.5f), 0.75f, "It's mucus. It doesn't pour. It leans out of the cup, and then it all comes."),
        ("urine", new(0.62f, 0.46f, 0.07f), new(0.8f, 0.7f, 0.3f), 0.03f, "It's urine. You hold your breath, which doesn't help."),
        ("excrement", new(0.17f, 0.095f, 0.035f), new(0.28f, 0.17f, 0.07f), 1f, "It isn't a liquid this time. It's excrement. You have to use your teeth."),
        ("blood and spit", new(0.42f, 0.14f, 0.13f), new(0.75f, 0.5f, 0.48f), 0.45f, "It's blood and spit, pink, with froth on it. Like the basin at a dentist's."),
        ("bile and mucus", new(0.36f, 0.4f, 0.1f), new(0.6f, 0.62f, 0.32f), 0.8f, "It's bile and mucus, and they haven't mixed. You get the one and then the other."),
        ("sweat and blood", new(0.38f, 0.17f, 0.11f), new(0.56f, 0.34f, 0.24f), 0.12f, "It's sweat with blood in it. Thin and rusty. Somebody worked for this."),
    };
    static Shader? _drink;
    public static ShaderMaterial Drink() => new() { Shader = _drink ??= new Shader { Code = @"shader_type spatial; render_mode cull_disabled, depth_draw_opaque;
uniform vec3 body = vec3(0.3); uniform vec3 scum = vec3(0.5); uniform float thick = 0.3; uniform vec2 slosh = vec2(0.0); uniform float half_h = 0.03; uniform float radius = 0.03; uniform float depth_squash = 0.97; uniform float depth_on = 1.0;
varying vec3 lp; varying float top;
float h(vec2 p){ uvec2 q = uvec2(ivec2(p) + ivec2(4096)); uint k = q.x * 374761393u + q.y * 668265263u; k = (k ^ (k >> 13u)) * 1274126177u; return float((k ^ (k >> 16u)) & 0xffffu) / 65535.0; }
float n(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f); return mix(mix(h(i), h(i+vec2(1,0)), f.x), mix(h(i+vec2(0,1)), h(i+vec2(1,1)), f.x), f.y); }
void vertex(){ lp = VERTEX; top = step(0.5, NORMAL.y); if (VERTEX.y > 0.0) { float w = (0.0004 * sin(TIME * 5.0 + VERTEX.x * 160.0) + 0.0003 * sin(TIME * 7.3 + VERTEX.z * 210.0)) * (1.0 - thick); VERTEX.y += min(dot(VERTEX.xz, slosh) + w, half_h); }
	POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0); POSITION.z = mix(POSITION.z, POSITION.w, depth_squash); }
void fragment(){ float r = length(lp.xz) / max(radius, 0.001); vec2 q = (top > 0.5 ? lp.xz : vec2(atan(lp.x, lp.z) * 0.02, lp.y * 0.4)) * mix(110.0, 230.0, thick) + vec2(TIME * 0.12, -TIME * 0.07) * (1.0 - thick);
	float a = n(q), b = n(q * 2.7 + 3.0), clot = smoothstep(0.52, 0.78, a * 0.65 + b * 0.35), ring = smoothstep(0.84, 0.98, r) * (0.5 + 0.5 * b);
	vec2 cell = floor(lp.xz * 420.0), in_c = fract(lp.xz * 420.0) - 0.5; float br = h(cell + 71.0) * 0.42, bub = top * step(0.72, h(cell)) * smoothstep(0.35, 0.65, n(lp.xz * 95.0 + 5.0) + 0.35 * r * r) * smoothstep(br, br - 0.12, length(in_c)) * (1.0 - thick * 0.5);
	vec3 c = mix(body, scum, clamp(clot * (0.25 + thick * 0.6) + ring * 0.55 + bub * 0.7, 0.0, 1.0)); if (top < 0.5) c = body * 0.8; c *= mix(1.0, 0.75 + 0.5 * b, thick);
	vec3 up = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(normalize(vec3((a - 0.5) * thick * 0.9 - slosh.x, 1.0, (b - 0.5) * thick * 0.9 - slosh.y)), 0.0)).xyz); if (top > 0.5) NORMAL = up;
	ALBEDO = c; ROUGHNESS = mix(0.1, 0.42, thick); SPECULAR = 0.6; EMISSION = c * 0.22; }" } };
    static Vector3 Lin(Color c) { c = c.SrgbToLinear(); return new(c.R, c.G, c.B); }
    /// <summary>Colours it, and sets how far its top leans.</summary>
    public static void Pour(Node3D view, int what, Vector2 slosh)
    {
        if (view.FindChild("Drink", true, false) is not MeshInstance3D { MaterialOverride: ShaderMaterial m, Mesh: CylinderMesh c }) return; var i = In[Mathf.PosMod(what, In.Length)]; m.SetShaderParameter(Sn.Of("body"), Lin(i.body)); m.SetShaderParameter(Sn.Of("scum"), Lin(i.scum)); m.SetShaderParameter(Sn.Of("thick"), i.thick); m.SetShaderParameter(Sn.Of("slosh"), slosh * (1 - 0.85f * i.thick)); m.SetShaderParameter(Sn.Of("half_h"), c.Height / 2); m.SetShaderParameter(Sn.Of("radius"), c.TopRadius);
    }
}
