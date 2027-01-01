using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-200's cocoon (user 2026-12-31: "needs more modeling. it should be slightly see thru to show scp-200"): a skin of wet silk thin enough in the
/// middle for the lamp to come through, bound over with fibre and closed with thick felt at both ends, and what's asleep in it folded up on its back.
/// Same size and place as the torn one that's left (Sculpt200.Torn): z -0.86..0.86, middle at y 0.3. "Shell" twitches; "Sleeper", its "Head".
/// </summary>
public static class Cocoon200
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static float Rad(float t) => 0.02f + 0.315f * Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Clamp(0.04f + 0.93f * t, 0, 1)), 0.62f) * (1 - 0.3f * t);
    /// <summary>The outline with what a pupa has: rings round the tail end, a swelling over the shoulders, wing cases raised down either side, a keel underneath.</summary>
    static float Swell(float t, float a)
    {
        float up = Mathf.Sin(a), side = Mathf.Abs(Mathf.Cos(a)), tail = 1 - Mathf.SmoothStep(0.34f, 0.46f, t), rings = tail * 0.032f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 34)), 0.6f), wing = Mathf.SmoothStep(0.3f, 0.42f, t) * (1 - Mathf.SmoothStep(0.74f, 0.84f, t)) * Mathf.Exp(-Mathf.Pow((side - 0.8f) / 0.2f, 2)) * (up > -0.5f ? 0.035f : 0);
        return 1 + rings + wing + 0.012f * Mathf.Sin(a * 3 + t * 9) + 0.008f * Mathf.Sin(a * 7 - t * 31);
    }
    static Vector3 At(float t, float a, float k = 1) { float r = Rad(t) * Swell(t, a) * k; return V(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.9f, -0.86f + 1.724f * t); }

    static MeshInstance3D Patch(int nu, int nv, Func<float, float, Vector3> f, Material m, bool flip = false)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const float e = 0.002f;
        for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) { float u = i / (float)nu, v = j / (float)nv; var n = (f(u + e, v) - f(u - e, v)).Cross(f(u, v + e) - f(u, v - e)); n = n.LengthSquared() > 1e-14f ? n.Normalized() : Vector3.Up; st.SetNormal(flip ? n : -n); st.SetUV(new Vector2(u, v)); st.AddVertex(f(u, v)); }
        for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) { int a = i * (nv + 1) + j, b = a + nv + 1; foreach (int k in flip ? new[] { a, b + 1, b, a, a + 1, b + 1 } : new[] { a, b, b + 1, a, b + 1, a + 1 }) st.AddIndex(k); }
        return new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = m };
    }

    const string Code = @"shader_type spatial; render_mode blend_mix, depth_draw_never, CULL, diffuse_burley, specular_schlick_ggx;
uniform float wet = 0.5; uniform float glow = 0.5; uniform float inner = 0.0;
float h(vec2 p){ p = fract(p * vec2(123.34, 345.45)); p += dot(p, p + 34.345); return fract(p.x * p.y); }
float n(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f); return mix(mix(h(i), h(i+vec2(1,0)), f.x), mix(h(i+vec2(0,1)), h(i+vec2(1,1)), f.x), f.y); }
float strand(vec2 p){ float a = n(p); return pow(1.0 - abs(a * 2.0 - 1.0), 7.0); }
void fragment(){
	vec2 u = UV; float around = u.y * 24.0;
	// silk laid on in three directions, and the veins of the wing cases under it
	float s1 = strand(vec2(u.x * 9.0 + u.y * 26.0, around * 3.0 - u.x * 34.0)), s2 = strand(vec2(u.x * 7.0 - u.y * 21.0 + 7.0, around * 2.6 + u.x * 41.0)), s3 = strand(vec2(u.x * 60.0, around * 0.7));
	float silk = clamp(s1 * 0.9 + s2 * 0.8 + s3 * 0.35, 0.0, 1.0), cloud = n(vec2(u.x * 9.0, around * 0.45)) * 0.6 + n(vec2(u.x * 23.0, around * 1.2)) * 0.4;
	float vein = strand(vec2(u.x * 11.0 + n(vec2(u.x * 14.0, around)) * 1.4, around * 0.55 + 3.0));
	float rings = (1.0 - smoothstep(0.34, 0.46, u.x)) * (1.0 - pow(abs(sin(u.x * 34.0)), 0.5));
	float ends = 1.0 - smoothstep(0.05, 0.23, u.x) * (1.0 - smoothstep(0.86, 0.97, u.x));
	float face = clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), rim = pow(1.0 - face, 1.7);
	float a = mix(0.30, 0.17, wet) + rim * 0.5 + silk * 0.34 + (cloud - 0.45) * 0.55 + vein * 0.3 + rings * 0.22 + ends * 0.75; a = clamp(a, 0.12, 0.98); if (inner > 0.5) a *= 0.55;
	vec3 amber = mix(vec3(0.30, 0.135, 0.045), vec3(0.56, 0.36, 0.17), silk * 0.8 + cloud * 0.25); amber = mix(amber, vec3(0.14, 0.035, 0.02), vein * 0.6); amber *= mix(1.0, 0.72, wet);
	ALBEDO = amber; ROUGHNESS = mix(0.6, 0.27, wet); SPECULAR = 0.55; ALPHA = a;
	EMISSION = vec3(0.75, 0.24, 0.06) * glow * (0.05 + 0.10 * (1.0 - a)) * (1.0 - ends * 0.8);
}";
    static readonly Shader?[] _sh = new Shader?[2];
    static ShaderMaterial Skin(float inner) { var m = new ShaderMaterial { Shader = _sh[(int)inner] ??= new Shader { Code = Code.Replace("CULL", inner > 0.5f ? "cull_front" : "cull_back") } }; m.SetShaderParameter(Sn.Of("inner"), inner); m.RenderPriority = inner > 0.5f ? -1 : 1; return m; }

    public static void Build(Node3D r)
    {
        var shell = new Node3D { Name = "Shell", Position = V(0, 0.3f, 0) }; r.AddChild(shell); var g = new Random(200); float R() => (float)g.NextDouble();
        var pale = AnnexMesh.Solid(new Color(0.55f, 0.44f, 0.29f), 0.9f); var brown = AnnexMesh.Solid(new Color(0.34f, 0.23f, 0.13f), 0.85f); var dark = AnnexMesh.Solid(new Color(0.16f, 0.095f, 0.055f), 0.7f); var wet = AnnexMesh.Solid(new Color(0.3f, 0.12f, 0.06f), 0.15f);
        shell.AddChild(Sleeper());
        // the skin, its far side and its near side
        var sk = Patch(110, 72, (u, v) => At(0.004f + 0.992f * u, v * Mathf.Tau), Skin(0)); sk.Name = "Silk"; shell.AddChild(sk); shell.AddChild(new MeshInstance3D { Name = "SilkFar", Mesh = sk.Mesh, MaterialOverride = Skin(1), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // felt at the ends, in rags where it stops
        foreach (int s in new[] { 0, 1 }) shell.AddChild(Patch(22, 60, (u, v) => { float a = v * Mathf.Tau, rag = 0.13f + 0.035f * Mathf.Sin(a * 3 + s) + 0.03f * Mathf.Sin(a * 7 + 2) + 0.022f * Mathf.Sin(a * 17), t = s == 0 ? u * rag : 1 - u * rag * 0.85f; return At(t, a, 1.016f + 0.012f * Mathf.Sin(a * 11 + u * 9) * (1 - u) - 0.012f * Mathf.Clamp(u * 9 - 8, 0, 1)); }, s == 0 ? brown : dark, s == 1));
        // the ends themselves, drawn shut like the neck of a sack
        foreach (int s in new[] { 0, 1 }) shell.AddChild(Patch(10, 60, (u, v) => { float a = v * Mathf.Tau, q = Mathf.Max(0.02f, u); var p = At(s, a, 1.016f + 0.012f * Mathf.Sin(a * 11 + (s == 0 ? 0 : 9)) * (s == 0 ? 1 : 0)); float pl = 1 + 0.09f * Mathf.Sin(a * 13) * q * (1 - q) * 3; return V(p.X * q * pl, p.Y * q * pl, p.Z + (s == 0 ? -1 : 1) * 0.055f * Mathf.Sqrt(1 - q * q)); }, s == 0 ? brown : dark, s == 1));
        AnnexMesh.Ball(shell, V(0, 0, -0.915f), 0.026f, dark, V(1, 0.8f, 0.7f));
        // fibre bound round it, most of it slantwise, thicker towards the ends
        for (int k = 0; k < 96; k++) { bool end = k % 3 == 0; float a = R() * Mathf.Tau, t0 = end ? (R() < 0.5f ? 0.02f + 0.12f * R() : 0.74f + 0.1f * R()) : 0.06f + 0.62f * R(), tw = (R() - 0.5f) * (end ? 7 : 3.6f), ln = end ? 0.1f + 0.06f * R() : 0.18f + 0.34f * R(), th = 0.0016f + 0.0026f * R() * R(), lift = 1.012f + 0.02f * R(); AnnexMesh.Tube(shell, Enumerable.Range(0, 13).Select(i => At(Mathf.Min(0.985f, t0 + ln * i / 12f), a + tw * i / 12f, lift)).ToArray(), x => th * (0.35f + 0.65f * Mathf.Sin(Mathf.Pi * Mathf.Clamp(x, 0.05f, 0.95f))), k % 4 == 0 ? dark : k % 4 == 1 ? brown : pale, 30, 6, true); }
        // the seam it'll open at, puckered and stitched over
        AnnexMesh.Tube(shell, Enumerable.Range(0, 41).Select(i => At(0.1f + 0.78f * i / 40f, Mathf.Pi / 2 + 0.05f * Mathf.Sin(i * 0.8f), 1.012f)).ToArray(), x => 0.0045f + 0.0025f * Mathf.Sin(x * 90), wet, 90, 7); for (int i = 0; i < 26; i++) { float t = 0.12f + 0.74f * i / 26f, w = 0.1f + 0.06f * R(); AnnexMesh.Tube(shell, new[] { At(t, Mathf.Pi / 2 - w, 1.008f), At(t + 0.006f, Mathf.Pi / 2, 1.05f), At(t + 0.012f * (R() - 0.2f), Mathf.Pi / 2 + w, 1.008f) }, _ => 0.0021f, pale, 10, 6); }
        // breathing holes in a row down either side, a bead of wet at some of them, and one long run
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 7; i++) { float t = 0.16f + 0.095f * i, a = s > 0 ? 0.1f : Mathf.Pi - 0.1f; var c = At(t, a, 1.008f); var o = V(Mathf.Cos(a), Mathf.Sin(a), 0); AnnexMesh.Tube(shell, Enumerable.Range(0, 13).Select(k => { float q = Mathf.Tau * k / 12; return c + V(0, Mathf.Sin(q) * 0.013f, Mathf.Cos(q) * 0.008f); }).ToArray(), _ => 0.0034f, dark, 24, 7); AnnexMesh.Ball(shell, c - o * 0.003f, 0.007f, wet, V(0.5f, 1.4f, 0.9f)); if (i % 3 == 1) AnnexMesh.Tube(shell, new[] { c, At(t + 0.004f, a - s * 0.3f, 1.012f), At(t, a - s * 0.62f, 1.014f) }, x => 0.0045f * (0.5f + x), wet, 14, 8); }
        AnnexMesh.Tube(shell, new[] { V(0, 0, 0.83f), V(0.02f, 0.04f, 0.95f), V(-0.01f, 0.17f, 0.985f), V(0.01f, 0.3f, 1.0f) }, t => 0.034f - 0.018f * t + 0.004f * Mathf.Sin(t * 40), dark, 26, 14); foreach (int k in new[] { 0, 1, 2 }) AnnexMesh.Tube(shell, Enumerable.Range(0, 9).Select(i => V(0.036f * Mathf.Cos(i * 1.1f + k * 2.1f) * (1 - i / 14f), 0.01f + 0.032f * i, 0.86f + 0.015f * i + 0.03f * Mathf.Sin(i * 1.1f + k * 2.1f) * (1 - i / 14f))).ToArray(), _ => 0.004f, pale, 26, 6);
        // guys from it down to the bed, spread at the foot, and a skirt of web between some of them
        var web = new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.62f, 0.48f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.8f };
        foreach (int s in new[] { -1, 1 }) { var last = (Vector3.Zero, Vector3.Zero); for (int k = 0; k < 19; k++) { float t = 0.08f + 0.84f * k / 18f; var a = At(t, s > 0 ? -0.35f : Mathf.Pi + 0.35f) + V(0, 0.3f, 0); var b = V(s * (Mathf.Abs(a.X) + 0.12f + 0.17f * R()), 0.004f, a.Z + 0.1f * (R() - 0.5f)); AnnexMesh.Tube(r, new[] { a, (a + b) / 2 + V(0, -0.035f, 0), b }, x => 0.0042f - 0.002f * Mathf.Abs(x - 0.4f), k % 3 == 0 ? brown : pale, 14, 6); for (int q = 0; q < 2; q++) AnnexMesh.Tube(r, new[] { (a * 0.3f + b * 0.7f) + V(0, -0.012f, 0), b + V(s * 0.05f * R(), 0, 0.07f * (R() - 0.5f)) }, _ => 0.0016f, pale, 6, 5); if (k > 0 && k % 4 != 0) { var (la, lb) = last; r.AddChild(Patch(4, 6, (u, v) => { var p = la.Lerp(a, u); var q = lb.Lerp(b, u); return p.Lerp(q, v) + V(0, -0.04f * Mathf.Sin(Mathf.Pi * v), 0); }, web)); } last = (a, b); } }
        // what it has let go of on the sheet
        foreach (var (x, z, q) in new[] { (0.3f, -0.4f, 0.09f), (-0.31f, 0.1f, 0.07f), (0.34f, 0.3f, 0.055f) }) AnnexMesh.Cyl(r, V(x, 0.0042f, z), q, 0.002f, wet, null, 26);
    }

    /// <summary>SCP-200 as it is before it's finished: its own parts, folded small, face up.</summary>
    static Node3D Sleeper()
    {
        var s = new Node3D { Name = "Sleeper" }; Node3D Sub(Node3D p, string n, Vector3 at, float x = 0, float y = 0, float z = 0) { var q = new Node3D { Name = n, Position = at, RotationDegrees = V(x, y, z) }; p.AddChild(q); return q; }
        const float k = 0.75f; var b = Sub(s, "Folded", V(0, -0.07f, -1.27f * k), 90); b.Scale = Vector3.One * k; Sculpt200.Put(b, "body");
        // its head, chin down and turned a little: it moves on its own
        var h = Sub(b, "Head", V(0, 1.565f, -0.09f), -14, 0, 8); Sculpt200.Put(h, "head"); for (int i = 0; i < 2; i++) { var j = Sub(h, "Jaw" + i, V((i == 0 ? -1 : 1) * 0.056f, 0.142f, -0.112f), 0, (i == 0 ? 1 : -1) * 5, (i == 0 ? -1 : 1) * 6); Sculpt200.Put(j, "jaw" + i); }
        // the blade down across its front; the long hand over its own ribs
        Quaternion Aim(Vector3 from, Vector3 to) => new(from.Normalized(), to.Normalized());
        for (int i = 0; i < 2; i++)
        {
            int d = i == 0 ? -1 : 1; var sh = V(d * 0.15f, 1.445f, -0.02f); var elbow = i == 0 ? V(-0.165f, 1.13f, 0.01f) : V(0.185f, 1.09f, -0.05f); var tip = i == 0 ? V(-0.075f, 0.4f, -0.03f) : V(-0.03f, 1.76f, -0.29f); var own = i == 0 ? V(0.02f, -0.23f, -0.84f) : V(0, -0.6f, -0.36f);
            var a = Sub(b, "Arm" + i, sh); a.Quaternion = Aim(Sculpt200.Elbow(i), elbow - sh); Sculpt200.Put(a, "up" + i); var f = Sub(a, "Fore" + i, Sculpt200.Elbow(i)); f.Quaternion = Aim(own, a.Quaternion.Inverse() * (tip - sh - a.Quaternion * Sculpt200.Elbow(i))); Sculpt200.Put(f, "fore" + i);
        }
        for (int i = 0; i < 2; i++) { int d = i == 0 ? -1 : 1; var l = Sub(b, "Leg" + i, V(d * 0.082f, 0.965f, 0.02f), 131, 0, 0); Sculpt200.Put(l, "thigh" + i); var q = Sub(l, "Shin" + i, Sculpt200.KneeOf(i), -124, 0, 0); Sculpt200.Put(q, "shin" + i); }
        foreach (var m in s.FindChildren("*", "MeshInstance3D", true, false)) ((MeshInstance3D)m).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; return s;
    }

    /// <summary>For the checks: how far each part of the sleeper comes, as a part of the way from the middle to the skin (1 is through it), and where.</summary>
    public static string Fits(Node3D cocoon)
    {
        var shell = (Node3D)cocoon.FindChild("Shell", true, false); var inv = shell.GlobalTransform.AffineInverse(); var o = new List<string>();
        foreach (var n in shell.FindChild("Sleeper", true, false).FindChildren("*", "MeshInstance3D", true, false)) { var m = (MeshInstance3D)n; var x = inv * m.GlobalTransform; var best = (0f, Vector3.Zero); var vs = m.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array(); for (int i = 0; i < vs.Length; i += 5) { var p = x * vs[i]; float t = (p.Z + 0.86f) / 1.724f; float q = t is <= 0 or >= 1 ? 9 : new Vector2(p.X, p.Y / 0.9f).Length() / Rad(t); if (q > best.Item1) best = (q, p); } o.Add($"{m.GetParent().Name} {best.Item1:0.00} ({best.Item2.X:0.00} {best.Item2.Y:0.00} {best.Item2.Z:0.00})"); } return string.Join("; ", o);
    }
}
