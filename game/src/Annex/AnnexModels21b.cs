using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 178-187 batch, second part: SCP-179's observatory; SCP-180's hats and the room that keeps them.</summary>
public static class AnnexModels21b
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static StandardMaterial3D WoodC(float r, float g, float b) => AnnexKit.Mat("wood.jpg", new Color(r, g, b));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Brass => C(0.55f, 0.42f, 0.18f, 0.55f, 0.4f);
    static StandardMaterial3D Lit(float r, float g, float b, float e = 1.4f) => C(r, g, b, 0.6f, 0, e);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "screen179": Screen(r); return true;
            case "strip179": On(r, "", n => { RBox(n, V(0, 0, -0.012f), V(4.6f, 0.05f, 0.024f), 0.004f, Dark); Box(n, V(0, 0, -0.0255f), V(4.5f, 0.022f, 0.003f), Lit(0.3f, 0.45f, 0.9f)); }); return true;
            case "orrery179": Orrery(r); return true;
            case "console179": Console(r); return true;
            case "chart179": Chart(r); return true;
            case "bench179": Bench(r); return true;
            case "head180": Head(r); return true;
            case "table180": Table(r); return true;
            case "board180": Board(r); return true;
            case "scan180": Scan(r); return true;
            case "hats180": Hats(r); return true;
        }
        return AnnexModels21c.Make(name, r);
    }

    // ------------------------------------------------------------------ SCP-179

    const string SunCode = @"shader_type spatial; render_mode unshaded, shadows_disabled, fog_disabled; uniform sampler2D sun : source_color, filter_linear_mipmap; uniform sampler2D her : filter_linear_mipmap;
float h(vec2 p){ return fract(sin(dot(p, vec2(41.3, 289.1))) * 45758.5); } float n(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.0-2.0*f); return mix(mix(h(i), h(i+vec2(1,0)), f.x), mix(h(i+vec2(0,1)), h(i+vec2(1,1)), f.x), f.y); }
void fragment(){ vec2 u = UV; float t = TIME * 0.06; vec2 w = vec2(n(u*vec2(26,15) + t), n(u*vec2(26,15) - t + 7.0)) - 0.5; vec3 c = texture(sun, u + w * 0.0045).rgb; float up = 1.0 - u.y; c *= 0.94 + 0.10 * n(u*vec2(9,5) + vec2(0.0, t*2.0)) + 0.05*(n(u*vec2(60,34) - t*3.0) - 0.5);
 float sway = smoothstep(0.42, 0.0, u.y); vec2 q = u + vec2((n(vec2(u.y*7.0 + t*2.4, t)) - 0.5) * 0.030 * sway, 0.0); vec3 m = texture(her, q).rgb; c = mix(c, c * 0.02 + vec3(0.006, 0.005, 0.006), m.r); c += vec3(1.0, 0.62, 0.28) * m.g * (0.75 + 0.25*n(q*vec2(60,60) + t*4.0)); c += vec3(1.0, 0.72, 0.22) * m.b * (0.85 + 0.15*sin(TIME*0.8));
 vec2 g = fract(u * vec2(512.0, 298.0)); ALBEDO = c * (0.93 + 0.07 * step(0.12, g.x) * step(0.12, g.y)); }";
    /// <summary>7.2 by 4.2 m, hung on the end wall: the Sun's lower edge, and her.</summary>
    static void Screen(Node3D r)
    {
        On(r, "", n =>
        {
            var f = Metal(0.3f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 3.53f, 0, -0.05f), V(0.14f, 4.2f, 0.1f), 0.012f, f); RBox(n, V(0, s * 2.03f, -0.0495f), V(6.92f, 0.14f, 0.099f), 0.012f, f); for (int i = 0; i < 9; i++) { BoltZ(n, V(-3.2f + i * 0.8f, s * 2.03f, -0.102f), 0.014f, Metal(0.6f)); if (i < 5) BoltZ(n, V(s * 3.53f, -1.6f + i * 0.8f, -0.102f), 0.014f, Metal(0.6f)); } }
            Box(n, V(0, 0, -0.012f), V(6.96f, 3.96f, 0.024f), Dark); for (int i = 0; i < 4; i++) { float x = -2.4f + i * 1.6f; Tube(n, new[] { V(x, -2.1f, -0.03f), V(x + 0.02f, -2.4f, -0.02f), V(x, -2.7f, -0.018f) }, _ => 0.016f, Dark, 8, 8); }
            RBox(n, V(0, -1.99f, -0.1015f), V(0.9f, 0.05f, 0.004f), 0.001f, Brass); LinesFlat(n, V(-0.3f, -1.985f, -0.1f), 0.01f, 1, 0.01f, Dark);
        });
        var m = new ShaderMaterial { Shader = new Shader { Code = SunCode } }; m.SetShaderParameter("sun", Tex("sun179.jpg").AlbedoTexture); m.SetShaderParameter("her", Tex("her179.png").AlbedoTexture); Inst(new QuadMesh { Size = new Vector2(6.92f, 3.92f) }, m, r, V(0, 0, -0.028f), V(0, 180, 0)).Name = "Sun";
    }

    /// <summary>A brass Sun on a column with the planets on rods about it, and under it one gold pin.</summary>
    static void Orrery(Node3D r)
    {
        On(r, "", n =>
        {
            var w = WoodC(0.34f, 0.24f, 0.17f); Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.36f, 0), new Vector2(0.36f, 0.05f), new Vector2(0.3f, 0.075f), new Vector2(0.13f, 0.11f), new Vector2(0.085f, 0.2f), new Vector2(0.075f, 0.55f), new Vector2(0.11f, 0.66f), new Vector2(0.24f, 0.7f), new Vector2(0.34f, 0.72f), new Vector2(0.34f, 0.745f), new Vector2(0.001f, 0.75f) }, 40, 1, true), w, n);
            Cyl(n, V(0, 0.83f, 0), 0.014f, 0.16f, Brass, null, 16); BallHi(n, V(0, 1.02f, 0), 0.12f, C(0.66f, 0.45f, 0.13f, 0.45f, 0.45f)); for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 24; Box(n, V(Mathf.Sin(a) * 0.3f, 0.7475f, Mathf.Cos(a) * 0.3f), V(0.003f, 0.003f, i % 6 == 0 ? 0.05f : 0.025f), Brass, V(0, Mathf.RadToDeg(a), 0)); }
            // (the pin: a hair under the south pole, a head no bigger than a match's)
            Cyl(n, V(0.028f, 0.868f, 0), 0.0012f, 0.05f, Brass, null, 6); Ball(n, V(0.028f, 0.895f, 0), 0.0055f, C(0.85f, 0.62f, 0.15f, 0.3f, 0.6f, 0.25f));
        });
        var tint = new[] { new Color(0.45f, 0.42f, 0.4f), new Color(0.7f, 0.6f, 0.4f), new Color(0.2f, 0.36f, 0.55f), new Color(0.55f, 0.26f, 0.15f), new Color(0.62f, 0.5f, 0.38f), new Color(0.68f, 0.58f, 0.4f), new Color(0.35f, 0.52f, 0.58f) }; var size = new[] { 0.012f, 0.02f, 0.021f, 0.016f, 0.05f, 0.042f, 0.03f };
        for (int i = 0; i < 7; i++) { int k = i; var a = Sub(r, "Arm" + i, V(0, 0.79f + i * 0.012f, 0)); On(r, "Arm" + i, n => { float l = 0.2f + k * 0.095f, up = 0.23f - k * 0.012f; Cyl(n, default, 0.02f, 0.009f, Brass, null, 18); Tube(n, new[] { V(0, 0, 0), V(l * 0.5f, 0, 0), V(l * 0.96f, 0.004f, 0), V(l, 0.04f, 0), V(l, up, 0) }, _ => 0.0032f, Brass, 14, 6); BallHi(n, V(l, up, 0), size[k], C(tint[k].R, tint[k].G, tint[k].B, 0.8f)); if (k == 5) Torus(n, V(l, up, 0), 0.07f, 0.004f, C(0.66f, 0.57f, 0.42f, 0.9f), V(18, 0, 8)); if (k == 2) { Ball(n, V(l + 0.034f, up + 0.008f, 0.01f), 0.006f, C(0.6f, 0.6f, 0.58f)); } }); }
    }

    /// <summary>The listening desk (front at -z): a receiver with a needle and one big knob, a handset in its cradle under a lamp, a red telephone.</summary>
    static void Console(Node3D r)
    {
        On(r, "", n =>
        {
            var b = Metal(0.44f); var top = Metal(0.32f); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.79f, 0.37f, 0.06f), V(0.05f, 0.74f, 0.62f), 0.006f, b); RBox(n, V(0, 0.76f, 0.02f), V(1.7f, 0.04f, 0.74f), 0.008f, top); RBox(n, V(0, 0.45f, 0.33f), V(1.53f, 0.56f, 0.03f), 0.004f, b);
            // the receiver
            RBox(n, V(0.36f, 0.945f, 0.13f), V(0.62f, 0.33f, 0.34f), 0.01f, C(0.2f, 0.225f, 0.215f, 0.8f)); RBox(n, V(0.36f, 0.945f, -0.0435f), V(0.58f, 0.29f, 0.008f), 0.003f, C(0.12f, 0.13f, 0.13f, 0.8f)); RBox(n, V(0.27f, 1.02f, -0.049f), V(0.3f, 0.09f, 0.006f), 0.002f, C(0.85f, 0.74f, 0.5f, 0.8f, 0, 0.55f)); for (int i = 0; i < 15; i++) Box(n, V(0.14f + i * 0.0186f, 1.032f - (i % 5 == 0 ? 0 : 0.004f), -0.0525f), V(0.0016f, i % 5 == 0 ? 0.03f : 0.018f, 0.001f), Dark); Box(n, V(0.262f, 1.016f, -0.0535f), V(0.0022f, 0.07f, 0.001f), C(0.7f, 0.08f, 0.05f, 0.7f));
            for (int i = 0; i < 4; i++) { Cyl(n, V(0.14f + i * 0.065f, 0.88f, -0.055f), 0.014f, 0.02f, Metal(0.7f), V(90, 0, 0), 16); Ball(n, V(0.5f + i % 2 * 0.05f, 1.045f - i / 2 * 0.05f, -0.049f), 0.007f, i == 2 ? Lit(0.75f, 0.5f, 0.1f) : Lit(0.15f, 0.55f, 0.2f, 0.9f)); } Torus(n, V(0.545f, 0.9f, -0.048f), 0.046f, 0.004f, Metal(0.7f), V(90, 0, 0));
            foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(0.36f + s * 0.2f, 1.1f, 0.13f), V(0.36f + s * 0.2f, 1.145f, 0.13f), V(0.36f + s * 0.12f, 1.15f, 0.13f), V(0.36f, 1.15f, 0.13f) }, _ => 0.008f, Dark, 14, 8); }
            // the relay handset and its lamp
            RBox(n, V(-0.42f, 0.81f, 0.02f), V(0.2f, 0.06f, 0.24f), 0.012f, Dark); Tube(n, new[] { V(-0.42f, 0.872f, -0.1f), V(-0.42f, 0.888f, -0.04f), V(-0.42f, 0.888f, 0.08f), V(-0.42f, 0.872f, 0.14f) }, _ => 0.014f, C(0.1f, 0.1f, 0.11f, 0.6f), 12, 10); foreach (float z in new[] { -0.105f, 0.145f }) Cyl(n, V(-0.42f, 0.858f, z), 0.028f, 0.03f, C(0.1f, 0.1f, 0.11f, 0.6f), null, 18); Ball(n, V(-0.355f, 0.845f, -0.07f), 0.008f, Lit(0.2f, 0.75f, 0.3f));
            RBox(n, V(-0.42f, 0.95f, 0.28f), V(0.34f, 0.26f, 0.03f), 0.004f, C(0.12f, 0.13f, 0.13f)); for (int i = 0; i < 3; i++) Box(n, V(-0.42f, 1.02f - i * 0.06f, 0.2645f), V(0.28f, 0.036f, 0.002f), i == 1 ? Lit(0.55f, 0.35f, 0.08f, 0.8f) : C(0.07f, 0.075f, 0.08f));
            // the red one
            var red = C(0.5f, 0.05f, 0.04f, 0.5f); RBox(n, V(-0.72f, 0.815f, 0.0f), V(0.17f, 0.07f, 0.2f), 0.018f, red); Tube(n, new[] { V(-0.81f, 0.87f, 0.0f), V(-0.77f, 0.89f, 0.0f), V(-0.67f, 0.89f, 0.0f), V(-0.63f, 0.87f, 0.0f) }, _ => 0.013f, red, 12, 10); foreach (float x in new[] { -0.81f, -0.63f }) Cyl(n, V(x, 0.862f, 0), 0.024f, 0.026f, red, null, 16);
            Tube(n, new[] { V(0.6f, 0.82f, 0.31f), V(0.68f, 0.5f, 0.37f), V(0.66f, 0.1f, 0.38f), V(0.5f, 0.012f, 0.5f) }, _ => 0.009f, Dark, 14, 6);
        });
        var k = Sub(r, "Knob", V(0.545f, 0.9f, -0.06f)); On(r, "Knob", n => { Cyl(n, default, 0.032f, 0.026f, Dark, V(90, 0, 0), 24); Box(n, V(0, 0.018f, -0.0138f), V(0.004f, 0.024f, 0.002f), C(0.85f, 0.85f, 0.8f)); });
    }

    /// <summary>Three metres of paper strip in a frame: the years along it and a stroke for every movement.</summary>
    static void Chart(Node3D r) => On(r, "", n =>
    {
        const float W = 3.0f, Hh = 1.1f; foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * (W / 2 + 0.015f), 0, -0.012f), V(0.03f, Hh + 0.06f, 0.024f), 0.003f, Metal(0.5f)); RBox(n, V(0, s * (Hh / 2 + 0.015f), -0.0115f), V(W, 0.03f, 0.023f), 0.003f, Metal(0.5f)); } Box(n, V(0, 0, -0.004f), V(W, Hh, 0.008f), C(0.68f, 0.64f, 0.53f, 1f));
        var g = new Random(179); var ink = C(0.1f, 0.1f, 0.13f, 1f); var red = C(0.6f, 0.07f, 0.05f, 1f); Box(n, V(0, 0, -0.0083f), V(W - 0.12f, 0.003f, 0.0006f), ink); for (int y = 0; y < 17; y++) { float x = -1.4f + y * 0.16f; Box(n, V(x, 0, -0.0085f), V(0.0026f, 0.07f, 0.0006f), ink); Lines(n, V(x - 0.02f, -0.05f, -0.0082f), 0.04f, 1, 0.01f, ink, y); }
        int[] big = { 0, 11, 40, 96, 201, 268 }; for (int i = 0; i < 290; i++) { float t = Mathf.Pow(i / 290f, 0.8f), x = -1.4f + t * 2.02f, h = 0.02f + 0.13f * Mathf.Pow((float)g.NextDouble(), 3); bool b = Array.IndexOf(big, i) >= 0; if (b) h = 0.36f; Box(n, V(x, 0.004f + h / 2, -0.0088f), V(b ? 0.004f : 0.0018f, h, 0.0006f), b ? red : ink); if (b) { RBox(n, V(x + 0.075f, 0.36f, -0.0095f), V(0.14f, 0.09f, 0.002f), 0.0005f, Paper); Lines(n, V(x + 0.015f, 0.385f, -0.0107f), 0.12f, 4, 0.016f, ink, i); } }
        // the last mark, and then eighty centimetres of nothing, and somebody's pencil on a string
        Box(n, V(0.66f, -0.2f, -0.0088f), V(0.004f, 0.4f, 0.0006f), red); Lines(n, V(0.69f, -0.28f, -0.0082f), 0.2f, 3, 0.03f, red, 4); Tube(n, new[] { V(1.3f, -0.5f, -0.02f), V(1.31f, -0.62f, -0.03f), V(1.3f, -0.74f, -0.02f) }, _ => 0.0015f, C(0.7f, 0.65f, 0.5f), 8, 5); Cyl(n, V(1.3f, -0.8f, -0.02f), 0.004f, 0.13f, C(0.65f, 0.45f, 0.1f), null, 6);
    });
    static void Bench(Node3D r) => On(r, "", n => { var c = C(0.13f, 0.14f, 0.2f, 0.95f); RBox(n, V(0, 0.43f, 0), V(1.7f, 0.1f, 0.44f), 0.02f, c); for (int i = 1; i < 4; i++) Box(n, V(-0.85f + i * 0.425f, 0.4812f, 0), V(0.008f, 0.003f, 0.41f), Dark); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.68f, 0.19f, 0), V(0.05f, 0.38f, 0.36f), 0.006f, Metal(0.4f)); RBox(n, V(s * 0.68f, 0.012f, 0), V(0.09f, 0.024f, 0.44f), 0.004f, Metal(0.4f)); } });

    // ------------------------------------------------------------------ SCP-180

    static ArrayMesh Turned(params float[] p) { var v = new Vector2[p.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = new Vector2(p[i * 2], p[i * 2 + 1]); return Lathe(v, 40, 1, true); }
    /// <summary>What it looks like, origin at the middle of the band, front at -z. Under each, a hand of the same old cloth shows.</summary>
    public static void Hat(Node3D r, int k)
    {
        On(r, "", n =>
        {
            var old = C(0.62f, 0.59f, 0.5f, 1f); MeshInstance3D L(ArrayMesh m, StandardMaterial3D c, Vector3? s = null, Vector3? at = null, Vector3? rot = null) { var q = Inst(m, c, n, at ?? default, rot); q.Scale = s ?? V(0.9f, 1, 1.12f); return q; }
            // the cloth, a little of it under the rim
            L(Turned(0.092f, -0.012f, 0.096f, -0.016f, 0.094f, 0.01f, 0.088f, 0.012f, 0.09f, -0.01f), old);
            switch (k)
            {
                case 0:   // a tea cosy: knitted, a bobble, slits for the handle and the spout
                {
                    var w = C(0.56f, 0.2f, 0.18f, 1f); var cream = C(0.78f, 0.72f, 0.58f, 1f); L(Turned(0.099f, -0.006f, 0.106f, 0.004f, 0.108f, 0.05f, 0.1f, 0.09f, 0.075f, 0.125f, 0.03f, 0.145f, 0.001f, 0.147f), w, V(0.95f, 1, 1.05f));
                    for (int i = 0; i < 26; i++) { float a = i * Mathf.Tau / 26; Tube(n, new[] { V(Mathf.Sin(a) * 0.102f, 0.004f, Mathf.Cos(a) * 0.112f), V(Mathf.Sin(a) * 0.105f, 0.05f, Mathf.Cos(a) * 0.1155f), V(Mathf.Sin(a) * 0.097f, 0.09f, Mathf.Cos(a) * 0.107f), V(Mathf.Sin(a) * 0.072f, 0.125f, Mathf.Cos(a) * 0.08f), V(Mathf.Sin(a) * 0.02f, 0.147f, Mathf.Cos(a) * 0.022f) }, _ => 0.0055f, i % 4 < 2 ? w : cream, 12, 6); }
                    Blob(n, V(0, 0.165f, 0), 0.026f, cream, null, 180, 0.25f, 12, 14); Tube(n, Ring(0.105f, 0.116f, 0.002f), _ => 0.008f, cream, 40, 8); break;
                }
                case 1:   // a cap in the site's orange
                {
                    var o = C(0.66f, 0.29f, 0.07f, 1f); L(Turned(0.1f, -0.004f, 0.103f, 0.02f, 0.1f, 0.06f, 0.08f, 0.095f, 0.045f, 0.115f, 0.001f, 0.12f), o); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6 + 0.52f; Tube(n, new[] { V(Mathf.Sin(a) * 0.0935f, 0, Mathf.Cos(a) * 0.1155f), V(Mathf.Sin(a) * 0.0915f, 0.06f, Mathf.Cos(a) * 0.113f), V(Mathf.Sin(a) * 0.041f, 0.1165f, Mathf.Cos(a) * 0.051f), V(0, 0.121f, 0) }, _ => 0.0014f, C(0.5f, 0.2f, 0.05f, 1f), 14, 4); } Ball(n, V(0, 0.122f, 0), 0.009f, o, V(1, 0.5f, 1));
                    Brim(n, o, 0.105f, 0.068f); break;
                }
                case 2: { var w = C(0.17f, 0.2f, 0.27f, 1f); L(Turned(0.098f, -0.022f, 0.108f, -0.02f, 0.11f, 0.016f, 0.102f, 0.02f, 0.1f, 0.06f, 0.082f, 0.105f, 0.045f, 0.13f, 0.001f, 0.136f), w); for (int i = 0; i < 40; i++) { float a = i * Mathf.Tau / 40; Tube(n, new[] { V(Mathf.Sin(a) * 0.1f, -0.02f, Mathf.Cos(a) * 0.123f), V(Mathf.Sin(a) * 0.1f, 0.016f, Mathf.Cos(a) * 0.124f) }, _ => 0.0036f, w, 2, 5); } break; }
                case 3: { var f = C(0.05f, 0.05f, 0.055f, 0.95f); L(Turned(0.1f, -0.002f, 0.104f, 0.03f, 0.101f, 0.07f, 0.08f, 0.105f, 0.045f, 0.12f, 0.001f, 0.123f), f); L(Turned(0.1f, 0f, 0.125f, -0.004f, 0.145f, 0.006f, 0.149f, 0.013f, 0.144f, 0.013f, 0.124f, 0.002f, 0.1f, 0.006f), f); L(Turned(0.1045f, 0.004f, 0.1062f, 0.006f, 0.1055f, 0.026f, 0.1035f, 0.028f), C(0.17f, 0.15f, 0.15f, 0.6f)); break; }
                case 4: { var f = C(0.36f, 0.1f, 0.13f, 1f); L(Turned(0.094f, -0.01f, 0.1f, 0f, 0.128f, 0.022f, 0.135f, 0.035f, 0.115f, 0.05f, 0.06f, 0.058f, 0.001f, 0.058f), f, null, V(0.016f, 0.004f, 0.006f), V(0, 0, -9)); Cyl(n, V(0.024f, 0.066f, 0.006f), 0.003f, 0.018f, f, null, 8); L(Turned(0.093f, -0.012f, 0.099f, -0.012f, 0.1f, 0.004f, 0.094f, 0.004f), C(0.12f, 0.05f, 0.06f, 0.8f)); break; }
                case 5: { var f = C(0.09f, 0.1f, 0.13f, 0.95f); L(Turned(0.1f, -0.004f, 0.102f, 0.035f, 0.128f, 0.06f, 0.132f, 0.068f, 0.11f, 0.076f, 0.05f, 0.08f, 0.001f, 0.08f), f, null, null, V(-5, 0, 0)); L(Turned(0.1015f, 0f, 0.1035f, 0.002f, 0.1035f, 0.028f, 0.1015f, 0.03f), C(0.03f, 0.03f, 0.035f, 0.5f)); Brim(n, C(0.03f, 0.03f, 0.035f, 0.3f), 0.1f, 0.045f); Cyl(n, V(0, 0.046f, -0.122f), 0.017f, 0.005f, Metal(1.1f), V(75, 0, 0), 20); break; }
                default:
                {
                    var f = C(0.5f, 0.09f, 0.08f, 1f); L(Turned(0.098f, -0.012f, 0.1025f, 0.004f, 0.1f, 0.05f, 0.08f, 0.09f, 0.045f, 0.108f, 0.001f, 0.112f), f); var g = new Random(5); for (int i = 0; i < 46; i++) { float a = i * 2.4f, y = 0.008f + (i * 0.618f % 1) * 0.075f, q = y < 0.05f ? 1 : 1 - (y - 0.05f) * 6.5f; Ball(n, V(Mathf.Sin(a) * 0.0925f * q, y, Mathf.Cos(a) * 0.1148f * q), 0.0042f, C(0.86f, 0.84f, 0.78f, 1f)); }
                    Blob(n, V(0, 0, 0.12f), 0.02f, f, V(1.2f, 0.9f, 0.8f), 3, 0.1f, 8, 10); foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(0, 0, 0.13f), V(s * 0.03f, -0.03f, 0.145f), V(s * 0.045f, -0.085f, 0.14f) }, t => 0.007f + 0.01f * t, f, 8, 8); break;
                }
            }
        });
    }
    static Vector3[] Ring(float x, float z, float y) { var p = new Vector3[33]; for (int i = 0; i < 33; i++) { float a = i * Mathf.Tau / 32; p[i] = V(Mathf.Sin(a) * x, y, Mathf.Cos(a) * z); } return p; }
    /// <summary>A peak: a crescent, dropping at the front and at the sides.</summary>
    static void Brim(Node3D n, StandardMaterial3D m, float wide, float len)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); Vector3 P(int i, int j, float up) { float a = Mathf.Lerp(-1.05f, 1.05f, i / 16f), k = j / 4f, x = Mathf.Sin(a), reach = Mathf.Cos(a * 1.4f); return V(x * (0.0905f + 0.004f * k), 0.002f - 0.022f * k * k * reach - 0.02f * x * x * k + up, -Mathf.Cos(a) * 0.1125f - len * k * Mathf.Max(0, reach)); }
        void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { var nn = (c - a).Cross(b - a).Normalized(); foreach (var v in new[] { a, b, c, b, d, c }) { st.SetNormal(nn); st.SetUV(new Vector2(v.X, v.Z) * 4); st.AddVertex(v); } }
        for (int i = 0; i < 16; i++) for (int j = 0; j < 4; j++) { Q(P(i, j, 0.002f), P(i, j + 1, 0.002f), P(i + 1, j, 0.002f), P(i + 1, j + 1, 0.002f)); Q(P(i, j, -0.001f), P(i + 1, j, -0.001f), P(i, j + 1, -0.001f), P(i + 1, j + 1, -0.001f)); if (j == 3) Q(P(i, 4, 0.002f), P(i, 4, -0.001f), P(i + 1, 4, 0.002f), P(i + 1, 4, -0.001f)); }
        Inst(st.Commit(), m, n);
    }

    /// <summary>A wooden head on a turned post, its crown at 1.40, the hat's band at 1.315.</summary>
    static void Head(Node3D r) => On(r, "", n =>
    {
        var w = C(0.6f, 0.52f, 0.4f, 1f); var d = WoodC(0.4f, 0.28f, 0.19f); RBox(n, V(0, 0.45f, 0), V(0.42f, 0.9f, 0.42f), 0.01f, Metal(0.62f)); RBox(n, V(0, 0.915f, 0), V(0.5f, 0.03f, 0.5f), 0.006f, Metal(0.4f)); Inst(Turned(0.001f, 0.93f, 0.13f, 0.93f, 0.13f, 0.95f, 0.09f, 0.965f, 0.035f, 0.98f, 0.03f, 1.03f, 0.05f, 1.06f, 0.048f, 1.12f, 0.001f, 1.13f), d, n);
        Inst(Turned(0.001f, 1.075f, 0.03f, 1.078f, 0.05f, 1.1f, 0.066f, 1.15f, 0.082f, 1.21f, 0.09f, 1.27f, 0.089f, 1.32f, 0.076f, 1.37f, 0.045f, 1.398f, 0.001f, 1.405f), w, n).Scale = V(0.93f, 1, 1.14f); Box(n, V(0, 1.24f, -0.1f), V(0.0015f, 0.2f, 0.004f), C(0.3f, 0.24f, 0.18f, 1f), V(9, 0, 0)); Box(n, V(0, 1.262f, -0.1025f), V(0.1f, 0.0015f, 0.004f), C(0.3f, 0.24f, 0.18f, 1f)); RBox(n, V(0, 0.65f, -0.2125f), V(0.22f, 0.09f, 0.004f), 0.001f, Paper); Lines(n, V(-0.095f, 0.68f, -0.215f), 0.18f, 4, 0.017f, Dark, 6);
    });

    /// <summary>Dr. Hale. A name badge has been pinned to him; somebody's given him a coaster, a mug, his post and a pen.</summary>
    static void Table(Node3D r) => On(r, "", n =>
    {
        var w = WoodC(0.55f, 0.38f, 0.24f); var d = WoodC(0.42f, 0.28f, 0.18f); RBox(n, V(0, 0.415f, 0), V(1.1f, 0.035f, 0.6f), 0.008f, w); foreach (int a in new[] { -1, 1 }) { foreach (int b in new[] { -1, 1 }) Inst(Turned(0.001f, 0, 0.016f, 0, 0.02f, 0.02f, 0.017f, 0.06f, 0.024f, 0.2f, 0.03f, 0.3f, 0.03f, 0.4f, 0.001f, 0.4f), d, n, V(a * 0.48f, 0, b * 0.24f)); Box(n, V(0, 0.362f, b2(a)), V(0.92f, 0.07f, 0.02f), d); Box(n, V(a * 0.48f, 0.362f, 0), V(0.02f, 0.07f, 0.44f), d); } RBox(n, V(0, 0.14f, 0), V(0.93f, 0.016f, 0.45f), 0.004f, d);
        static float b2(int a) => a * 0.24f;
        RBox(n, V(0.12f, 0.372f, -0.2545f), V(0.085f, 0.054f, 0.004f), 0.001f, Paper); Box(n, V(0.12f, 0.392f, -0.2572f), V(0.083f, 0.012f, 0.0012f), C(0.1f, 0.2f, 0.45f)); Lines(n, V(0.09f, 0.376f, -0.2569f), 0.05f, 2, 0.012f, Dark, 2);
        Cyl(n, V(-0.3f, 0.4345f, -0.08f), 0.048f, 0.004f, C(0.35f, 0.2f, 0.12f, 1f), null, 24); Inst(Turned(0.001f, 0.4365f, 0.033f, 0.4365f, 0.037f, 0.442f, 0.038f, 0.522f, 0.034f, 0.522f, 0.0335f, 0.5f, 0.001f, 0.5f), C(0.75f, 0.75f, 0.7f, 0.45f), n, V(-0.3f, 0, -0.08f)); Cyl(n, V(-0.3f, 0.5015f, -0.08f), 0.033f, 0.002f, C(0.12f, 0.07f, 0.04f, 0.4f), null, 20); Tube(n, new[] { V(-0.263f, 0.51f, -0.08f), V(-0.236f, 0.5f, -0.08f), V(-0.236f, 0.465f, -0.08f), V(-0.263f, 0.455f, -0.08f) }, _ => 0.0045f, C(0.75f, 0.75f, 0.7f, 0.45f), 12, 8);
        for (int i = 0; i < 4; i++) RBox(n, V(0.2f + i * 0.006f, 0.4345f + i * 0.0032f, 0.06f - i * 0.01f), V(0.22f, 0.003f, 0.11f), 0.0008f, i % 2 == 0 ? Paper : C(0.66f, 0.55f, 0.36f), V(0, 12 - i * 7, 0)); Box(n, V(0.2f, 0.4458f, 0.03f), V(0.1f, 0.0008f, 0.014f), Dark, V(0, -9, 0)); Cyl(n, V(0.02f, 0.4365f, -0.17f), 0.004f, 0.14f, C(0.08f, 0.1f, 0.35f, 0.4f), V(90, 0, 62), 8);
        RBox(n, V(-0.05f, 0.153f, 0.02f), V(0.3f, 0.02f, 0.22f), 0.002f, C(0.3f, 0.32f, 0.36f), V(0, 6, 0)); RBox(n, V(-0.04f, 0.17f, 0.02f), V(0.29f, 0.014f, 0.21f), 0.002f, C(0.5f, 0.42f, 0.28f), V(0, -5, 0));
    });

    /// <summary>A cork board: a row of photographs, each a different hat and nobody who can be made out, string between them.</summary>
    static void Board(Node3D r) => On(r, "", n =>
    {
        foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.8f, 0, -0.014f), V(0.04f, 0.98f, 0.028f), 0.004f, WoodC(0.5f, 0.36f, 0.24f)); RBox(n, V(0, s * 0.47f, -0.0135f), V(1.56f, 0.04f, 0.027f), 0.004f, WoodC(0.5f, 0.36f, 0.24f)); } Box(n, V(0, 0, -0.006f), V(1.57f, 0.91f, 0.012f), C(0.56f, 0.4f, 0.25f, 1f));
        var g = new Random(180); var pins = new List<Vector3>(); var hat = new[] { C(0.08f, 0.08f, 0.09f), C(0.6f, 0.28f, 0.1f), C(0.2f, 0.3f, 0.2f), C(0.5f, 0.12f, 0.14f), C(0.2f, 0.24f, 0.4f), C(0.7f, 0.66f, 0.55f), C(0.3f, 0.2f, 0.14f), C(0.55f, 0.2f, 0.18f) };
        for (int i = 0; i < 8; i++)
        {
            var at = V(-0.57f + i % 4 * 0.38f, 0.2f - i / 4 * 0.42f, -0.0135f); var q = Sub(n, "", at); q.RotationDegrees = V(0, 0, g.Next(-7, 8)); RBox(q, default, V(0.2f, 0.25f, 0.002f), 0.0005f, Paper); Box(q, V(0, 0.018f, -0.0012f), V(0.176f, 0.188f, 0.001f), C(0.36f, 0.38f, 0.38f)); RBox(q, V(0, -0.045f, -0.0019f), V(0.13f, 0.06f, 0.0012f), 0.0005f, C(0.5f, 0.5f, 0.48f)); Cyl(q, V(0, 0.015f, -0.0021f), 0.034f, 0.0012f, C(0.62f, 0.56f, 0.5f), V(90, 0, 0), 20); RBox(q, V(0, 0.052f, -0.003f), V(i % 3 == 0 ? 0.05f : 0.066f, i % 3 == 0 ? 0.05f : 0.03f, 0.0012f), 0.0005f, hat[i]); if (i % 2 == 0) Box(q, V(0, 0.034f, -0.0032f), V(0.09f, 0.007f, 0.0012f), hat[i]); LinesFlat(q, V(0, 0, 0), 0.0001f, 1, 0.01f, Dark);
            var pin = at + V(0, 0.115f, -0.007f); pins.Add(pin); Ball(n, pin, 0.007f, C(0.65f, 0.1f, 0.08f, 0.4f)); Lines(n, at + V(-0.07f, -0.093f, 0.0002f - 0.0014f), 0.13f, 2, 0.012f, Dark, i);
        }
        for (int i = 0; i < 7; i++) { var a = pins[i]; var b = pins[i + 1]; Tube(n, new[] { a, a.Lerp(b, 0.5f) + V(0, -0.02f, -0.004f), b }, _ => 0.0013f, C(0.6f, 0.12f, 0.1f, 1f), 10, 4); }
    });
    static void Scan(Node3D r) { On(r, "", n => { foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.53f, 0, -0.03f), V(0.04f, 0.8f, 0.06f), 0.006f, Metal(0.6f)); RBox(n, V(0, s * 0.38f, -0.0295f), V(1.02f, 0.04f, 0.059f), 0.006f, Metal(0.6f)); } Box(n, V(0, 0, -0.01f), V(1.03f, 0.73f, 0.02f), Dark); foreach (float x in new[] { -0.3f, 0.02f, 0.33f }) RBox(n, V(x, 0.345f, -0.06f), V(0.05f, 0.025f, 0.012f), 0.002f, Metal(0.8f)); }); var t = Tex("scan180.jpg").AlbedoTexture; Inst(new QuadMesh { Size = new Vector2(1.02f, 0.72f) }, new StandardMaterial3D { AlbedoTexture = t, EmissionEnabled = true, EmissionTexture = t, EmissionEnergyMultiplier = 0.75f, Roughness = 0.6f }, r, V(0, 0, -0.0215f), V(0, 180, 0)); }
    /// <summary>By the door: pegs and a bin for what people came in wearing.</summary>
    static void Hats(Node3D r) => On(r, "", n =>
    {
        var m = Metal(0.5f); RBox(n, V(0, 0.3f, 0), V(0.7f, 0.6f, 0.46f), 0.01f, m); RBox(n, V(0, 0.603f, 0), V(0.64f, 0.004f, 0.4f), 0.001f, C(0.04f, 0.04f, 0.045f, 1f)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.34f, 0.615f, 0), V(0.024f, 0.04f, 0.46f), 0.005f, Metal(0.65f)); RBox(n, V(0, 0.615f, s * 0.218f), V(0.66f, 0.04f, 0.024f), 0.005f, Metal(0.65f)); }
        RBox(n, V(0, 0.36f, -0.2325f), V(0.36f, 0.14f, 0.004f), 0.001f, C(0.7f, 0.58f, 0.1f)); Lines(n, V(-0.15f, 0.4f, -0.235f), 0.3f, 4, 0.024f, Dark, 9); int[] k = { 1, 3, 2, 6 }; for (int i = 0; i < 4; i++) { var h = Sub(n, "", V(-0.19f + i % 2 * 0.36f, 0.65f + i / 2 * 0.02f, -0.08f + i / 2 * 0.16f)); h.RotationDegrees = V(14 - i * 9, i * 77, i * 11 - 14); var q = new Node3D(); h.AddChild(q); Hat(q, k[i]); }
    });
}
