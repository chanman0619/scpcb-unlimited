using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-168, 169 and 170. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels20b
{
    /// <summary>Painted steel; Tread is chequer plate, for what's walked on.</summary>
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static StandardMaterial3D Tread(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Yellow => C(0.78f, 0.62f, 0.06f, 0.75f);
    static StandardMaterial3D Beige => C(0.62f, 0.6f, 0.52f, 0.9f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "glue170": Glue(r); return true;
            case "engine170": Engine170(r); return true;
            case "chain170": Chain(r); return true;
            case "lockers170": Lockers(r); return true;
            case "stand170": Stand(r); return true;
            case "xray170": Xray(r); return true;
            case "sample170": Sample(r); return true;
            case "seal170_0": case "seal170_1": case "seal170_2": case "seal170_3": Seal170(r, 170 + name[^1] - '0'); return true;
            case "pool170": Pool(r); return true;
            case "calc168": Calc(r, false); return true;
            case "hold168": Calc(r, true); return true;
            case "photo168": Photo(r); return true;
            case "view168": View168(r); return true;
            case "notice168": Notice(r); return true;
            case "map169": SeaMap(r); return true;
            case "seismo169": Seismo(r); return true;
            case "sonar169": Sonar(r); return true;
            case "light169": LightTable(r); return true;
            case "rack169": Rack(r); return true;
            case "speaker169": Speaker(r); return true;
        }
        return AnnexModels20c.Make(name, r);
    }

    static Label3D Text(Node3D r, string t, Vector3 at, float yaw, float px, Color c, float pitch = 0, int size = 64) { var l = new Label3D { Text = t, Position = at, RotationDegrees = new Vector3(pitch, yaw, 0), PixelSize = px, FontSize = size, OutlineSize = 0, Modulate = c, Shaded = true, DoubleSided = false }; r.AddChild(l); return l; }

    // ---------------------------------------------------------------- 170

    /// <summary>The tube, 13 cm, standing on its crimp: SUPERGLUE down the front.</summary>
    static void Glue(Node3D r)
    {
        On(r, "", n =>
        {
            Tube(n, new[] { V(0, 0.012f, 0), V(0, 0.03f, 0), V(0, 0.06f, 0), V(0, 0.098f, 0) }, t => 0.0165f, Yellow, 14, 28, true); Box(n, V(0, 0.006f, 0), V(0.041f, 0.012f, 0.0024f), Yellow); for (int i = 0; i < 4; i++) Box(n, V(0, 0.002f + i * 0.0027f, 0), V(0.0415f, 0.0008f, 0.0036f), C(0.55f, 0.43f, 0.05f)); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.0155f, 0.017f, 0), V(0.012f, 0.018f, 0.0036f), Yellow, V(0, 0, s * 20));
            Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.0167f, 0), new Vector2(0.0162f, 0.003f), new Vector2(0.007f, 0.007f), new Vector2(0.0065f, 0.01f), new Vector2(0, 0.01f) }, 26), Yellow, n, V(0, 0.097f, 0)); Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.0085f, 0), new Vector2(0.0085f, 0.006f), new Vector2(0.0055f, 0.013f), new Vector2(0.0022f, 0.026f), new Vector2(0, 0.026f) }, 20), C(0.09f, 0.09f, 0.1f), n, V(0, 0.105f, 0)); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Box(n, V(Mathf.Sin(a) * 0.0086f, 0.1085f, Mathf.Cos(a) * 0.0086f), V(0.0012f, 0.006f, 0.0012f), C(0.05f, 0.05f, 0.055f), V(0, Mathf.RadToDeg(a), 0)); }
        });
        Text(r, "SUPERGLUE", V(0, 0.057f, -0.0171f), 180, 0.00016f, new Color(0.08f, 0.05f, 0.03f)).RotationDegrees = V(0, 180, 90);
    }

    /// <summary>The jet engine, hung by its mountings, which go 3.2 cm into the ceiling at y 0; nose toward -z, about 2.6 m long.</summary>
    static void Engine170(Node3D r)
    {
        On(r, "", n =>
        {
            const float Y = -0.78f; var grey = Metal(0.7f); var pale = Metal(0.95f); var burnt = C(0.32f, 0.26f, 0.23f, 0.7f, 0.2f); var pipe = C(0.5f, 0.5f, 0.5f, 0.6f, 0.2f);
            void Ring(float z0, float z1, float r0, float r1, Material m) => Inst(Lathe(new[] { new Vector2(r0, 0), new Vector2(r1, z1 - z0) }, 40, 1, true), m, n, V(0, Y, z0), V(90, 0, 0));
            Ring(-1.3f, -1.18f, 0.43f, 0.46f, pale); Ring(-1.18f, -0.62f, 0.46f, 0.45f, grey); Ring(-0.62f, -0.3f, 0.45f, 0.36f, pale); Ring(-0.3f, 0.45f, 0.36f, 0.4f, grey); Ring(0.45f, 0.95f, 0.4f, 0.36f, burnt); Ring(0.95f, 1.3f, 0.36f, 0.28f, burnt);
            foreach (var (z, q) in new[] { (-1.18f, 0.462f), (-0.9f, 0.458f), (-0.62f, 0.452f), (-0.3f, 0.364f), (0.1f, 0.386f), (0.45f, 0.402f), (0.95f, 0.363f) }) { Torus(n, V(0, Y, z), q, 0.012f, pale, V(90, 0, 0)); for (int i = 0; i < 16; i++) { float a = i * Mathf.Tau / 16; BoltZ(n, V(Mathf.Sin(a) * (q + 0.012f), Y + Mathf.Cos(a) * (q + 0.012f), z), 0.008f, Dark); } }
            // the fan and the dark behind it; the petals of the nozzle
            Cyl(n, V(0, Y, -1.02f), 0.44f, 0.01f, C(0.03f, 0.03f, 0.03f, 1f), V(90, 0, 0), 40); for (int i = 0; i < 22; i++) { float a = i * Mathf.Tau / 22; Box(n, V(Mathf.Sin(a) * 0.27f, Y + Mathf.Cos(a) * 0.27f, -1.12f), V(0.07f, 0.33f, 0.006f), pale, V(0, 28, -Mathf.RadToDeg(a))); } Inst(Lathe(new[] { new Vector2(0.11f, 0), new Vector2(0.095f, 0.06f), new Vector2(0.05f, 0.13f), new Vector2(0, 0.16f) }, 24, 1, true), Dark, n, V(0, Y, -1.12f), V(-90, 0, 0));
            for (int i = 0; i < 15; i++) { float a = i * Mathf.Tau / 15; Box(n, V(Mathf.Sin(a) * 0.32f, Y + Mathf.Cos(a) * 0.32f, 1.13f), V(0.125f, 0.012f, 0.36f), burnt, V(0, 0, -Mathf.RadToDeg(a))); } Cyl(n, V(0, Y, 1.02f), 0.33f, 0.01f, C(0.03f, 0.03f, 0.03f, 1f), V(90, 0, 0), 32);
            // pipes, a gearbox, looms
            for (int i = 0; i < 9; i++) { float a = -2.4f + i * 0.6f, q = 0.43f + i % 2 * 0.03f; var d = V(Mathf.Sin(a), Mathf.Cos(a), 0); Tube(n, new[] { V(0, Y, -0.56f) + d * 0.475f, V(0, Y, -0.36f) + d * q, V(0, Y, 0.05f + i % 3 * 0.1f) + d.Rotated(Vector3.Back, 0.25f) * q, V(0, Y, 0.5f) + d.Rotated(Vector3.Back, 0.3f) * 0.425f }, _ => 0.01f + i % 3 * 0.004f, i % 3 == 0 ? Dark : pipe, 18, 8, true); }
            RBox(n, V(0.06f, Y - 0.46f, -0.1f), V(0.34f, 0.17f, 0.42f), 0.018f, grey); RBox(n, V(-0.15f, Y - 0.47f, 0.02f), V(0.14f, 0.13f, 0.2f), 0.015f, pale); Cyl(n, V(0.06f, Y - 0.46f, -0.36f), 0.06f, 0.12f, Dark, V(90, 0, 0), 20); foreach (float z in new[] { -0.24f, 0.04f }) BoltX(n, V(0.236f, Y - 0.44f, z), 0.014f, Steel);
            // the mountings, straight into the concrete, and the cracks round them
            foreach (float z in new[] { -0.86f, 0.28f }) foreach (int s in new[] { -1, 1 }) { Rod(n, V(s * 0.24f, 0.02f, z), V(s * 0.3f, Y + 0.32f, z), 0.032f, Steel); RBox(n, V(s * 0.3f, Y + 0.32f, z), V(0.11f, 0.09f, 0.13f), 0.01f, Dark); for (int k = 0; k < 5; k++) { float a = k * 1.3f + z * 3 + s; var p = V(s * 0.24f, -0.003f, z); Tube(n, new[] { p, p + V(Mathf.Cos(a) * 0.09f, 0, Mathf.Sin(a) * 0.09f), p + V(Mathf.Cos(a + 0.4f) * 0.17f, 0, Mathf.Sin(a + 0.4f) * 0.17f) }, t => 0.0035f * (1.1f - t), C(0.1f, 0.1f, 0.1f, 1f), 6, 5); } }
            // the fuel line and the control box somebody left wired to it
            Tube(n, new[] { V(0.35f, Y - 0.2f, 0.2f), V(0.7f, Y - 0.35f, 0.35f), V(0.95f, Y + 0.2f, 0.3f), V(1.0f, -0.02f, 0.25f) }, _ => 0.018f, Dark, 24, 10, true);
        });
    }

    /// <summary>Test 04: nine links from a chain, the top one half sunk in the ceiling (y 0), a snapped one at the end.</summary>
    static void Chain(Node3D r) => On(r, "", n =>
    {
        for (int i = 0; i < 9; i++) { float y = -0.025f - i * 0.088f; bool x = i % 2 == 0; Tube(n, Link(y, x, i == 8 ? 0.72f : 1f), _ => 0.0095f, Metal(0.55f), 26, 8, true); }
        for (int k = 0; k < 5; k++) { float a = k * 1.25f; Tube(n, new[] { V(0, -0.003f, 0), V(Mathf.Cos(a) * 0.07f, -0.003f, Mathf.Sin(a) * 0.07f), V(Mathf.Cos(a + 0.5f) * 0.13f, -0.003f, Mathf.Sin(a + 0.5f) * 0.13f) }, t => 0.003f * (1.1f - t), C(0.1f, 0.1f, 0.1f, 1f), 6, 5); }
    });
    static Vector3[] Link(float y, bool x, float part) { var p = new Vector3[17]; for (int i = 0; i < 17; i++) { float a = i / 16f * Mathf.Tau * part + 0.8f; float u = Mathf.Cos(a) * 0.028f, w = Mathf.Sin(a) * 0.055f; p[i] = x ? V(u, y + w, 0) : V(0, y + w, u); } return p; }

    /// <summary>A bank of three grey storage lockers, 1.35 wide, 1.95 high, back at z 0; the middle one open with a tray inside at 1.05.</summary>
    static void Lockers(Node3D r)
    {
        On(r, "", n =>
        {
            var m = Metal(0.62f); for (int i = 0; i <= 3; i++) Box(n, V(-0.675f + i * 0.45f, 1.0f, -0.24f), V(0.02f, 1.9f, 0.46f), m); foreach (float y in new[] { 0.055f, 1.945f }) Box(n, V(0, y, -0.24f), V(1.37f, 0.02f, 0.48f), m); Box(n, V(0, 1.0f, -0.012f), V(1.35f, 1.88f, 0.012f), m); RBox(n, V(0, 0.022f, -0.24f), V(1.33f, 0.044f, 0.44f), 0.004f, Dark);
            foreach (int s in new[] { -1, 1 }) { float x = s * 0.45f; RBox(n, V(x, 1.0f, -0.476f), V(0.424f, 1.86f, 0.018f), 0.004f, m); for (int i = 0; i < 5; i++) Box(n, V(x, 1.72f - i * 0.035f, -0.4865f), V(0.2f, 0.01f, 0.004f), Dark); RBox(n, V(x - 0.16f, 1.02f, -0.495f), V(0.03f, 0.13f, 0.022f), 0.004f, Steel); Box(n, V(x, 1.5f, -0.4865f), V(0.12f, 0.05f, 0.003f), Paper); Lines(n, V(x, 1.513f, -0.4885f), 0.09f, 2, 0.02f, Dark, s + 4); }
            Box(n, V(0, 1.03f, -0.24f), V(0.43f, 0.014f, 0.44f), m); Box(n, V(0, 1.55f, -0.24f), V(0.43f, 0.014f, 0.44f), m); RBox(n, V(0, 1.045f, -0.3f), V(0.26f, 0.016f, 0.18f), 0.006f, C(0.13f, 0.13f, 0.14f, 1f)); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.126f, 1.058f, -0.3f), V(0.006f, 0.014f, 0.18f), Steel); RBox(n, V(-0.1f, 1.62f, -0.24f), V(0.16f, 0.12f, 0.26f), 0.004f, C(0.42f, 0.34f, 0.22f)); RBox(n, V(0.1f, 1.6f, -0.25f), V(0.14f, 0.08f, 0.2f), 0.004f, C(0.3f, 0.32f, 0.3f));
            var d = Sub(n, "", V(0.222f, 1.0f, -0.47f)); d.RotationDegrees = V(0, -112, 0); RBox(d, V(-0.212f, 0, -0.009f), V(0.424f, 1.86f, 0.018f), 0.004f, m); for (int i = 0; i < 5; i++) Box(d, V(-0.212f, 0.72f - i * 0.035f, -0.0195f), V(0.2f, 0.01f, 0.004f), Dark); RBox(d, V(-0.372f, 0.02f, -0.028f), V(0.03f, 0.13f, 0.022f), 0.004f, Steel); Box(d, V(-0.212f, 0.45f, -0.0195f), V(0.26f, 0.16f, 0.003f), C(0.75f, 0.62f, 0.1f)); Lines(d, V(-0.212f, 0.49f, -0.0215f), 0.2f, 4, 0.03f, Dark, 70);
        });
    }

    /// <summary>A bent-wire desk sign.</summary>
    static void Stand(Node3D r)
    {
        On(r, "", n => { RBox(n, V(0, 0.09f, 0.012f), V(0.3f, 0.17f, 0.008f), 0.003f, C(0.8f, 0.66f, 0.1f), V(10, 0, 0)); RBox(n, V(0, 0.005f, 0.02f), V(0.26f, 0.01f, 0.08f), 0.003f, Dark); });
        Text(r, "DO NOT TOUCH\nANYTHING.\nEVEN IF IT IS DRY.", V(0, 0.092f, 0.0058f), 180, 0.00042f, new Color(0.06f, 0.05f, 0.04f), 10);
    }

    /// <summary>The X-ray on its light box: a finger that goes into the top of a desk.</summary>
    static void Xray(Node3D r)
    {
        On(r, "", n => { RBox(n, V(0, 0, -0.03f), V(0.46f, 0.56f, 0.06f), 0.01f, Beige); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.16f, 0.253f, -0.0635f), V(0.05f, 0.02f, 0.012f), Steel); });
        var lit = new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial; render_mode unshaded;
float cap(vec2 p, vec2 a, vec2 b, float r){ vec2 q=p-a, d=b-a; return length(q-d*clamp(dot(q,d)/dot(d,d),0.0,1.0))-r; }
void fragment(){ vec2 p=vec2(UV.x,1.0-UV.y); float flesh=smoothstep(0.012,-0.02,cap(p,vec2(0.5,0.38),vec2(0.56,1.1),0.105)); float bone=smoothstep(0.012,-0.012,cap(p,vec2(0.5,0.36),vec2(0.507,0.46),0.03)); bone=max(bone,smoothstep(0.012,-0.012,cap(p,vec2(0.512,0.535),vec2(0.53,0.72),0.036))); bone=max(bone,smoothstep(0.012,-0.012,cap(p,vec2(0.535,0.8),vec2(0.56,1.1),0.044)));
 float crack=smoothstep(0.006,0.0,abs((p.y-0.635)-(p.x-0.52)*0.8)); bone*=1.0-0.8*crack; float desk=smoothstep(0.455,0.445,p.y); float grain=0.5+0.5*sin(p.y*150.0+sin(p.x*14.0)*3.0); float v=0.05+flesh*0.22+desk*(0.2+0.06*grain)+bone*0.55; ALBEDO=vec3(0.75,0.88,0.95)*v; }" } };
        Inst(new QuadMesh { Size = new Vector2(0.38f, 0.46f) }, lit, r, V(0, -0.012f, -0.065f), V(0, 180, 0));
    }

    /// <summary>Test 07: the one gold cube, twice as heavy as it looks, on a sagging little stand.</summary>
    static void Sample(Node3D r) => On(r, "", n => { RBox(n, V(0, 0.01f, 0), V(0.16f, 0.02f, 0.16f), 0.004f, Dark); RBox(n, V(0, 0.045f, 0), V(0.05f, 0.05f, 0.05f), 0.003f, C(0.72f, 0.52f, 0.14f, 0.55f, 0.35f)); Box(n, V(0, 0.012f, -0.081f), V(0.09f, 0.012f, 0.002f), Brass); });

    static readonly Dictionary<int, ArrayMesh> _seams = new();
    /// <summary>One face of a glued crack, x along +-hw, y up from 0 to H, outward -z. "part" 0: the two sides run into one another, a low ridge like a
    /// bad weld; 1: what was squeezed out of it, a skin that thins to nothing at its edges, thick where it ran down and set.</summary>
    static ArrayMesh Seam(int seed, int part)
    {
        int id = seed * 2 + part; if (_seams.TryGetValue(id, out var got) && GodotObject.IsInstanceValid(got)) return got; const float H = 2.34f; int NX = part == 0 ? 14 : 30, NY = part == 0 ? 220 : 560; var n1 = new FastNoiseLite { Seed = seed, Frequency = 3.4f }; var n2 = new FastNoiseLite { Seed = seed + 7, Frequency = 17f }; var g = new Random(seed);
        // the runs: where each leaves the crack, how far across it is, how far down it got
        var runs = new List<(float x, float y, float len, float w)>(); for (int i = 0; i < 17; i++) runs.Add((((float)g.NextDouble() - 0.5f) * 0.052f, 0.25f + (float)g.NextDouble() * 1.95f, 0.05f + 0.24f * Mathf.Pow((float)g.NextDouble(), 2), 0.0035f + 0.0035f * (float)g.NextDouble()));
        float hw = part == 0 ? 0.03f : 0.052f; float Weld(float x, float y) { float w0 = 0.017f + 0.007f * n1.GetNoise2D(y * 2, 0); float q = 1 - Mathf.Abs(x) / w0; return q <= 0 ? 0 : 0.0045f * Mathf.SmoothStep(0, 1, Mathf.Min(1, q * 1.7f)) * (1 + 0.45f * n2.GetNoise2D(x * 2, y * 1.6f)) * (1 + 0.12f * Mathf.Sin(y * 260 + 5 * n1.GetNoise2D(y * 3, 9))); }
        float Thick(float x, float y)
        {
            if (part == 0) return Weld(x, y);
            float w = 0.009f + 0.02f * Mathf.Max(0, n1.GetNoise2D(x > 0 ? 40 : -40, y * 1.7f) + 0.3f); float d = 1 - Mathf.Abs(x) / w, h = d > 0 ? 0.0052f * Mathf.Sqrt(d) * (1 + 0.25f * n2.GetNoise2D(x, y * 0.7f)) : 0;
            foreach (var k in runs) { if (y > k.y || y < k.y - k.len - 0.02f) continue; float u = (k.y - y) / k.len, x0 = k.x + 0.004f * Mathf.Sin(y * 31 + k.x * 90), rw = k.w * (u > 0.8f ? 1.5f : 1); float dx = (x - x0) / rw, e = u > 1 ? (y - (k.y - k.len)) / rw * 1.0f : 0; float q = 1 - dx * dx - e * e; if (q > 0) h = Mathf.Max(h, (u > 0.8f ? 0.0085f : 0.0048f) * Mathf.Sqrt(q) * Mathf.Min(1, (k.y - y) / 0.01f)); }
            return h;
        }
        var v = new Vector3[(NX + 1) * (NY + 1)]; var nr = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var ix = new List<int>(); var t = new float[v.Length];
        for (int j = 0; j <= NY; j++) for (int i = 0; i <= NX; i++) { float x = -hw + 2 * hw * i / NX, y = H * j / NY; int k = j * (NX + 1) + i; t[k] = Thick(x, y); v[k] = V(x, y, -t[k] - (part == 1 ? Weld(x, y) : 0)); const float d = 0.0016f; float dx = Thick(x + d, y) - Thick(x - d, y), dy = Thick(x, y + d) - Thick(x, y - d); nr[k] = V(-dx, -dy, -2 * d * 1.4f).Normalized(); uv[k] = part == 1 ? new Vector2(t[k] * 100, y) : new Vector2(x * 2, y * 2); }
        for (int j = 0; j < NY; j++) for (int i = 0; i < NX; i++) { int o = j * (NX + 1) + i; if (Mathf.Max(Mathf.Max(t[o], t[o + 1]), Mathf.Max(t[o + NX + 1], t[o + NX + 2])) <= 0) continue; ix.AddRange(new[] { o, o + 1, o + NX + 1, o + 1, o + NX + 2, o + NX + 1 }); }
        return _seams[id] = AnnexMesh.Keep(v, nr, uv, ix.ToArray());
    }
    static ShaderMaterial? _seal; static StandardMaterial3D? _set;
    /// <summary>Set glue: clear and hardly there where it's thin, amber where it's thick (its depth, cm, in UV.x), a few bubbles in it.</summary>
    static ShaderMaterial SealMat => _seal ??= new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; render_mode cull_disabled, depth_draw_always; varying vec3 p; float h(vec2 q){return fract(sin(dot(q,vec2(12.9,78.2)))*43758.5);} void vertex(){ p=VERTEX; } void fragment(){ float t=UV.x; vec2 q=p.xy*340.0; vec2 c=floor(q); vec2 o=vec2(h(c),h(c+9.0))*0.5+0.25; float bub=step(0.93,h(c+4.0))*smoothstep(0.22,0.12,length(fract(q)-o))*smoothstep(0.15,0.4,t); float rim=smoothstep(0.02,0.09,t)*smoothstep(0.24,0.1,t); ALBEDO=mix(mix(vec3(0.42,0.36,0.24),vec3(0.36,0.235,0.075),smoothstep(0.1,0.65,t)),vec3(0.62,0.56,0.4),max(rim*0.3,bub*0.6)); ALPHA=smoothstep(0.0,0.09,t)*mix(0.42,0.9,smoothstep(0.1,0.6,t)); ROUGHNESS=0.2; SPECULAR=0.6; }" } };
    static StandardMaterial3D Set => _set ??= new StandardMaterial3D { AlbedoColor = new Color(0.38f, 0.26f, 0.1f, 0.78f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.2f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    static void Seal170(Node3D r, int seed) { var m = new StandardMaterial3D { AlbedoColor = new Color(0.17f, 0.175f, 0.185f), Roughness = 0.6f, Metallic = 0.25f, CullMode = BaseMaterial3D.CullModeEnum.Disabled }; foreach (int p in new[] { 0, 1 }) { var i = Inst(Seam(seed, p), p == 0 ? m : SealMat, r); i.SetMeta(Sn.Of("no_merge"), true); i.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; } }
    /// <summary>What's round somebody's shoes.</summary>
    static void Pool(Node3D r) { var m = (StandardMaterial3D)Set.Duplicate(); m.Roughness = 0.42f; m.MetallicSpecular = 0.4f; m.AlbedoColor = new Color(0.25f, 0.165f, 0.06f, 0.82f); foreach (int k in new[] { -1, 1 }) { var n = Inst(AnnexMeshX.Puddle(0.155f, 170 + k, 40, 0.006f), m, r, V(k * 0.165f, 0.004f + k * 0.0012f, -0.03f)); n.Scale = V(0.85f, 1, 1.25f); } }

    // ---------------------------------------------------------------- 168

    /// <summary>The HP-28C: a clamshell, 0.19 wide open, letters on the left half, the screen and numbers on the right. Lying: hinge along z at the
    /// origin, the halves a little raised (propped). Held: the right half toward you, 'Screen' its label.</summary>
    static void Calc(Node3D r, bool held)
    {
        var shell = C(0.075f, 0.07f, 0.075f, 0.75f); var face = C(0.13f, 0.12f, 0.12f, 0.9f);
        void Half(Node3D h, int side)
        {
            On(h, "", n =>
            {
                float x = side * 0.0455f; RBox(n, V(x, 0.0045f, 0), V(0.089f, 0.009f, 0.16f), 0.0035f, shell); Box(n, V(x, 0.0092f, 0), V(0.08f, 0.0012f, 0.15f), face);
                var gold = C(0.6f, 0.48f, 0.25f, 0.7f); int rows = side < 0 ? 7 : 6; float z0 = side < 0 ? 0.062f : 0.03f;   // (rows from the far end toward you; "far" is +z here, keys read from -z)
                for (int j = 0; j < rows; j++) for (int i = 0; i < (side < 0 ? 5 : j == 0 ? 6 : 5); i++) { int c = side > 0 && j == 0 ? 6 : 5; float kx = x + (i - (c - 1) / 2f) * (0.076f / c), kz = z0 - j * (side < 0 ? 0.0205f : 0.0185f); RBox(n, V(kx, 0.0112f, kz), V(0.0098f, 0.0036f, 0.0085f), 0.0014f, side > 0 && j == 5 && i == 0 ? C(0.5f, 0.1f, 0.06f) : C(0.2f, 0.19f, 0.19f)); Box(n, V(kx, 0.0132f, kz), V(0.004f, 0.0006f, 0.0026f), C(0.75f, 0.74f, 0.7f)); Box(n, V(kx, 0.0099f, kz + 0.0066f), V(0.007f, 0.0008f, 0.0016f), gold); }
                if (side < 0) for (int i = 0; i < 4; i++) { }   // (E R I C is cut on the inside of the battery door: read, not seen)
            });
            if (side < 0) return;
            var s = Sub(h, "ScreenAt", V(0.0455f, 0.0102f, 0.0535f)); On(s, "", n => { RBox(n, V(0, 0.0004f, 0), V(0.08f, 0.0026f, 0.04f), 0.001f, C(0.05f, 0.05f, 0.05f)); Box(n, V(0, 0.0019f, 0), V(0.076f, 0.0008f, 0.0355f), held ? C(0.56f, 0.64f, 0.44f, 0.8f, 0, 0.55f) : C(0.46f, 0.51f, 0.38f, 0.8f)); });
            var l = new Label3D { Name = "Screen", Text = "", Position = V(0.0358f, 0.0026f, 0), RotationDegrees = V(-90, 180, 0), PixelSize = 0.000074f, FontSize = 64, OutlineSize = 0, Modulate = new Color(0.03f, 0.05f, 0.03f), Shaded = !held, Width = 950, AutowrapMode = TextServer.AutowrapMode.WordSmart, LineSpacing = -14, HorizontalAlignment = HorizontalAlignment.Left, Font = new SystemFont { FontNames = new[] { "Courier New", "Consolas", "monospace" }, FontWeight = 700 } }; s.AddChild(l);
        }
        var root = held ? Sub(r, "", default) : r; var a = Sub(root, "L", V(-0.001f, 0, 0)); var b = Sub(root, "R", V(0.001f, 0, 0)); a.RotationDegrees = V(0, 0, held ? -16 : -9); b.RotationDegrees = V(0, 0, held ? 16 : 9); Half(a, 1 * -1); Half(b, 1); On(root, "", n => { for (int i = 0; i < 5; i++) Cyl(n, V(0, 0.003f, -0.064f + i * 0.032f), 0.0036f, 0.026f, shell, V(90, 0, 0), 12); });
        if (held) { root.RotationDegrees = V(0, 180, 0); root.Position = V(0, 0, 0); }
    }

    /// <summary>The class photograph in a card mount, lying flat, top toward +z.</summary>
    static void Photo(Node3D r)
    {
        On(r, "", n =>
        {
            Box(n, V(0, 0.0012f, 0), V(0.21f, 0.0024f, 0.16f), C(0.5f, 0.42f, 0.3f)); Box(n, V(0, 0.0028f, 0.006f), V(0.18f, 0.0012f, 0.12f), C(0.42f, 0.47f, 0.46f)); Box(n, V(0, 0.0036f, 0.045f), V(0.18f, 0.0008f, 0.04f), C(0.5f, 0.35f, 0.27f)); Box(n, V(0, 0.0036f, -0.046f), V(0.18f, 0.0008f, 0.015f), C(0.33f, 0.36f, 0.24f));
            var g = new Random(1986); for (int j = 0; j < 3; j++) for (int i = 0; i < 8; i++) { var p = V((i - 3.5f + j % 2 * 0.4f) * 0.0205f, 0.004f + (2 - j) * 0.0002f, 0.03f - j * 0.024f); bool e = j == 1 && i == 2; Ball(n, p + V(0, 0, 0.003f), 0.0052f, C(0.55f + (float)g.NextDouble() * 0.12f, 0.42f, 0.33f), V(1, 0.12f, 1.15f)); Ball(n, p + V(0, 0.0004f, 0.0062f), 0.0054f, C((float)g.NextDouble() * 0.3f + 0.08f, 0.1f, 0.06f), V(1.05f, 0.1f, 0.7f)); Box(n, p + V(0, -0.0002f, -0.009f), V(0.0135f, 0.0009f, 0.014f), e ? C(0.6f, 0.12f, 0.08f) : C((float)g.NextDouble() * 0.2f + 0.2f, (float)g.NextDouble() * 0.12f + 0.24f, (float)g.NextDouble() * 0.16f + 0.2f)); if (e) Torus(n, p + V(0, 0.0014f, 0.002f), 0.011f, 0.0007f, C(0.1f, 0.12f, 0.45f)); }
        });
        Text(r, "MISS PELL'S CLASS, 1986", V(0, 0.0026f, -0.067f), 180, 0.00011f, new Color(0.12f, 0.08f, 0.05f), -90);
    }

    /// <summary>The window: a real frame with its shutters folded back, and behind the glass a painted morning. 1.7 by 1.2.</summary>
    static void View168(Node3D r)
    {
        var sky = new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial; render_mode unshaded;
float h(vec2 p){ return fract(sin(dot(p,vec2(12.98,78.23)))*43758.5); } float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); } float fb(vec2 p){ return n(p)*0.5+n(p*2.1)*0.27+n(p*4.3)*0.15+n(p*9.0)*0.08; }
void fragment(){ vec2 p=vec2(UV.x,1.0-UV.y); vec3 c=mix(vec3(0.93,0.83,0.68),vec3(0.36,0.55,0.74),smoothstep(0.42,1.0,p.y)); c=mix(c,vec3(0.96,0.93,0.88),smoothstep(0.48,0.72,fb(p*vec2(3.0,7.0)+1.7))*0.75);
 float hill=0.47+0.06*sin(p.x*5.0+0.6)+0.025*fb(p*8.0); c=mix(c,vec3(0.45,0.55,0.5),smoothstep(0.004,-0.004,p.y-hill)); float mid=0.38+0.05*sin(p.x*4.0+2.6); c=mix(c,mix(vec3(0.36,0.48,0.25),vec3(0.5,0.56,0.28),fb(p*22.0)),smoothstep(0.004,-0.004,p.y-mid));
 float path=abs(p.x-0.56-0.1*sin(p.y*9.0)); c=mix(c,vec3(0.72,0.64,0.48),smoothstep(0.035*(1.1-p.y*2.3),0.02*(1.1-p.y*2.3),path)*step(p.y,mid)); vec2 t=p-vec2(0.23,0.56); float tr=length(t*vec2(1.0,0.9))+0.05*fb(p*18.0)-0.16; c=mix(c,vec3(0.28,0.2,0.13),step(abs(p.x-0.23),0.011)*step(0.27,p.y)*step(p.y,0.5)); c=mix(c,mix(vec3(0.2,0.33,0.14),vec3(0.44,0.52,0.2),fb(p*30.0+t*4.0)),smoothstep(0.01,-0.01,tr));
 float s=step(abs(p.x-0.8),0.075)*step(0.41,p.y)*step(p.y,0.5); c=mix(c,vec3(0.62,0.27,0.18),s); float roof=step(0.5,p.y)*step(p.y,0.5+0.06*(1.0-abs(p.x-0.8)/0.09)); c=mix(c,vec3(0.3,0.25,0.25),roof); c*=0.93+0.09*n(p*vec2(260.0,34.0)); ALBEDO=c*0.95; }" } };
        Inst(new QuadMesh { Size = new Vector2(1.6f, 1.1f) }, sky, r, V(0, 0, -0.006f), V(0, 180, 0));
        On(r, "", n =>
        {
            var w = C(0.78f, 0.77f, 0.72f, 0.9f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.83f, 0, -0.03f), V(0.07f, 1.24f, 0.06f), 0.006f, w); RBox(n, V(0, s * 0.58f, -0.03f), V(1.6f, 0.07f, 0.06f), 0.006f, w); } Box(n, V(0, 0, -0.028f), V(0.03f, 1.1f, 0.03f), w); Box(n, V(0, 0.1f, -0.027f), V(1.6f, 0.028f, 0.027f), w); RBox(n, V(0, -0.64f, -0.07f), V(1.86f, 0.035f, 0.14f), 0.008f, w);
            foreach (int s in new[] { -1, 1 }) { var q = Sub(n, "", V(s * 0.87f, 0, -0.05f)); q.RotationDegrees = V(0, s * 12, 0); for (int k = 0; k < 2; k++) { RBox(q, V(s * (0.06f + k * 0.055f), 0, -0.012f - k * 0.02f), V(0.05f, 1.2f, 0.018f), 0.004f, w); for (int i = 0; i < 14; i++) Box(q, V(s * (0.06f + k * 0.055f), -0.52f + i * 0.08f, -0.0225f - k * 0.02f), V(0.036f, 0.05f, 0.004f), C(0.66f, 0.66f, 0.62f), V(18, 0, 0)); } }
        });
    }
    static void Notice(Node3D r) => On(r, "", n => { RBox(n, V(0, 0, -0.006f), V(0.3f, 0.21f, 0.012f), 0.003f, Paper); });

    // ---------------------------------------------------------------- 169

    /// <summary>The South Atlantic, 3.0 by 1.7 on the wall. "Beast" is the outline; it drifts (Scp169).</summary>
    static void SeaMap(Node3D r)
    {
        var sea = new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial; uniform float glow=0.5; uniform float t=0.0;
float h(vec2 p){ return fract(sin(dot(p,vec2(12.98,78.23)))*43758.5); } float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); } float fb(vec2 p){ return n(p)*0.5+n(p*2.1)*0.27+n(p*4.3)*0.15+n(p*9.0)*0.08; }
float land(vec2 p){ float e=0.055*(fb(p*7.0)-0.5); float am=p.x-(0.36-0.33*pow(1.0-p.y,1.35)*0.55-0.22*smoothstep(0.62,0.1,p.y)+0.05*sin(p.y*7.0)); float a=max(am+e,0.17-p.y+e*0.7); float west=(0.05+0.09*pow(1.0-p.y,1.2))-p.x; a=max(a,west*0.0+west); float af=0.86+0.05*sin(p.y*5.0+0.6)-0.1*smoothstep(0.7,1.0,p.y)-p.x; af=max(af+e,0.47-p.y+e); float an=p.y-(0.05+0.03*sin(p.x*9.0)); return min(min(a,af),an+e*0.5); }
void fragment(){ vec2 p=vec2(1.0-UV.x,1.0-UV.y); p.x=1.0-p.x; float l=land(p); vec3 deep=mix(vec3(0.03,0.075,0.1),vec3(0.05,0.13,0.16),fb(p*5.0)); vec3 c=deep; for(int i=1;i<5;i++){ float d=l-float(i)*0.028; c=mix(c,vec3(0.1,0.24,0.27),smoothstep(0.0035,0.0,abs(d))*0.55); } c=mix(c,mix(vec3(0.2,0.2,0.15),vec3(0.27,0.25,0.18),fb(p*14.0)),smoothstep(0.003,-0.003,l)); c=mix(c,vec3(0.45,0.6,0.55),smoothstep(0.003,0.0,abs(l))); vec2 g=abs(fract(p*vec2(12.0,7.0))-0.5); c=mix(c,vec3(0.16,0.3,0.32),max(smoothstep(0.488,0.497,g.x),smoothstep(0.49,0.497,g.y))*0.45); ALBEDO=c; EMISSION=c*glow; ROUGHNESS=0.9; SPECULAR=0.1; }" } };
        Inst(new QuadMesh { Size = new Vector2(3.0f, 1.7f) }, sea, r, V(0, 0, -0.031f), V(0, 180, 0)).Name = "Sea";
        On(r, "", n => { Box(n, V(0, 0, -0.014f), V(3.02f, 1.72f, 0.028f), Dark); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 1.53f, 0, -0.03f), V(0.07f, 1.84f, 0.06f), 0.008f, Metal(0.6f)); RBox(n, V(0, s * 0.885f, -0.03f), V(3.0f, 0.07f, 0.06f), 0.008f, Metal(0.6f)); foreach (int t in new[] { -1, 1 }) BoltZ(n, V(s * 1.53f, t * 0.88f, -0.062f), 0.014f, Steel); } });
        var b = Sub(r, "Beast", V(0.12f, -0.36f, -0.036f)); var red = C(0.9f, 0.32f, 0.14f, 0.9f, 0, 1.3f); var dim = C(0.55f, 0.2f, 0.1f, 0.9f, 0, 0.5f);
        On(b, "", n =>
        {
            // an arthropod's back, plate after plate, bent round the end of a continent
            var sp = new List<Vector3>(); for (int i = 0; i <= 22; i++) { float t = i / 22f; float a = Mathf.Lerp(-0.55f, 2.5f, t); sp.Add(V(0.62f - t * 1.35f, Mathf.Sin(a) * 0.17f - 0.03f, 0)); }
            var up = new List<Vector3>(); var dn = new List<Vector3>(); for (int i = 0; i <= 22; i++) { float t = i / 22f; var d = (sp[Math.Min(i + 1, 22)] - sp[Math.Max(i - 1, 0)]).Normalized(); var q = V(-d.Y, d.X, 0); float w = 0.105f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.Clamp(t * 0.92f + 0.08f, 0, 1) * Mathf.Pi)), 0.55f) * (1 - 0.45f * t); up.Add(sp[i] + q * w); dn.Add(sp[i] - q * w); if (i % 2 == 1 && i < 22) Tube(n, new[] { sp[i] + q * w, sp[i] + d * 0.018f, sp[i] - q * w }, _ => 0.0022f, dim, 8, 5); if (i > 2 && i < 19 && i % 2 == 0) foreach (int s in new[] { -1, 1 }) Tube(n, new[] { sp[i] + q * w * s, sp[i] + q * (w + 0.045f) * s - d * 0.02f, sp[i] + q * (w + 0.07f) * s - d * 0.055f }, tt => 0.0026f * (1.1f - tt), red, 8, 5); }
            Tube(n, up, _ => 0.0038f, red, 60, 6); Tube(n, dn, _ => 0.0038f, red, 60, 6); foreach (int s in new[] { -1, 1 }) Tube(n, new[] { sp[0], sp[0] + V(0.09f, s * 0.05f, 0), sp[0] + V(0.2f, s * 0.04f + 0.03f, 0), sp[0] + V(0.28f, s * 0.1f + 0.02f, 0) }, t => 0.003f * (1.15f - t), red, 14, 5);
        });
        for (int i = 0; i < 3; i++) Text(r, new[] { "LAST FIX  -  VERIFIED", "\"BLOOP\"  1997", "ISLANDS MOVED 3 KM" }[i], new[] { V(-0.52f, -0.62f, -0.037f), V(0.98f, -0.32f, -0.037f), V(-0.2f, 0.02f, -0.037f) }[i], 180, 0.00055f, new Color(0.85f, 0.75f, 0.5f));
    }

    /// <summary>A drum seismograph under a glass lid, on a cabinet: "Drum" turns, "Pen0..2" swing.</summary>
    static void Seismo(Node3D r)
    {
        On(r, "", n => { RBox(n, V(0, 0.42f, 0), V(1.0f, 0.8f, 0.52f), 0.012f, Beige); RBox(n, V(0, 0.02f, 0), V(0.94f, 0.04f, 0.48f), 0.004f, Dark); RBox(n, V(0, 0.835f, 0), V(1.04f, 0.03f, 0.56f), 0.006f, Dark); for (int i = 0; i < 3; i++) { RBox(n, V(-0.32f + i * 0.32f, 0.6f, -0.262f), V(0.27f, 0.27f, 0.012f), 0.004f, Metal(0.7f)); Cyl(n, V(-0.32f + i * 0.32f, 0.63f, -0.27f), 0.06f, 0.008f, Paper, V(90, 0, 0), 28); Torus(n, V(-0.32f + i * 0.32f, 0.63f, -0.274f), 0.06f, 0.005f, Dark, V(90, 0, 0)); foreach (int s in new[] { -1, 1 }) Cyl(n, V(-0.32f + i * 0.32f + s * 0.05f, 0.51f, -0.276f), 0.014f, 0.02f, Dark, V(90, 0, 0), 16); } foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.47f, 0.95f, 0.02f), V(0.03f, 0.2f, 0.26f), 0.006f, Metal(0.6f)); Rod(n, V(-0.47f, 0.99f, -0.16f), V(0.47f, 0.99f, -0.16f), 0.009f, Steel); });
        var trace = new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial; uniform float amp=0.1; void fragment(){ float y=UV.x*18.0; float k=floor(y); float s=sin(UV.y*96.0+k*2.1)*sin(UV.y*37.0+k*4.0)*(0.08+amp*0.42); float d=abs(fract(y)-0.5-s); vec3 c=vec3(0.86,0.84,0.76)*(1.0-0.1*step(0.96,fract(UV.y*24.0))); ALBEDO=mix(vec3(0.12,0.1,0.25),c,smoothstep(0.03,0.075,d)); ROUGHNESS=0.95; }" } };
        var dr = Sub(r, "Drum", V(0, 0.96f, 0.03f)); var cyl = new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.1f, Height = 0.86f, RadialSegments = 40, CapTop = false, CapBottom = false }; Inst(cyl, trace, dr, null, V(0, 0, 90)).Name = "Paper"; On(dr, "", n => { foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.436f, 0, 0), 0.103f, 0.012f, Dark, V(0, 0, 90), 32); Cyl(n, V(s * 0.446f, 0, 0), 0.02f, 0.02f, Steel, V(0, 0, 90), 16); } });
        for (int i = 0; i < 3; i++) { var p = Sub(r, "Pen" + i, V(-0.28f + i * 0.28f, 1.0f, -0.16f)); On(p, "", n => { Cyl(n, default, 0.014f, 0.03f, Dark, null, 14); Rod(n, V(0, 0.004f, 0), V(0, 0.056f, 0.12f), 0.003f, Steel); Rod(n, V(0, 0.056f, 0.12f), V(0, 0.056f, 0.176f), 0.0024f, C(0.65f, 0.08f, 0.05f)); }); }
        for (int i = 0; i < 3; i++) { var p = Sub(r, "Dial" + i, V(-0.32f + i * 0.32f, 0.605f, -0.2755f)); On(p, "", n => { Box(n, V(0, 0.033f, 0), V(0.003f, 0.06f, 0.0016f), C(0.7f, 0.08f, 0.05f)); Cyl(n, default, 0.006f, 0.005f, Dark, V(90, 0, 0), 12); }); }
    }

    /// <summary>The sonar desk: a round screen with a sweep ("Tube"), switches, a big volume knob ("Knob").</summary>
    static void Sonar(Node3D r)
    {
        On(r, "", n =>
        {
            RBox(n, V(0, 0.38f, 0.04f), V(1.1f, 0.74f, 0.6f), 0.012f, Metal(0.6f)); RBox(n, V(0, 0.02f, 0.04f), V(1.04f, 0.04f, 0.54f), 0.004f, Dark); RBox(n, V(0, 0.99f, 0.19f), V(1.1f, 0.5f, 0.3f), 0.012f, Metal(0.7f), V(-12, 0, 0)); RBox(n, V(0, 0.765f, -0.12f), V(1.12f, 0.03f, 0.34f), 0.008f, Dark);
            for (int i = 0; i < 9; i++) { Cyl(n, V(-0.44f + i * 0.05f, 0.787f, -0.17f), 0.009f, 0.016f, C(0.16f, 0.16f, 0.17f), null, 14); Box(n, V(-0.44f + i * 0.05f, 0.7815f, -0.215f), V(0.026f, 0.003f, 0.012f), Paper); } for (int j = 0; j < 2; j++) for (int i = 0; i < 6; i++) RBox(n, V(0.12f + i * 0.05f, 0.786f, -0.08f - j * 0.05f), V(0.034f, 0.014f, 0.034f), 0.003f, j == 0 && i == 1 ? C(0.6f, 0.12f, 0.08f, 0.8f, 0, 0.7f) : C(0.3f, 0.32f, 0.3f));
        });
        var f = Sub(r, "", V(-0.24f, 1.0f, 0.036f)); f.RotationDegrees = V(-12, 0, 0); var tube = new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial; render_mode unshaded; uniform float t=0.0; uniform float amp=0.0;
void fragment(){ vec2 p=(UV-0.5)*2.0; float d=length(p); float a=atan(p.y,p.x); float s=mod(t*0.9-a,6.2832); float sw=exp(-s*1.3); float ring=smoothstep(0.012,0.0,abs(fract(d*4.0)-0.02)*0.25); float body=smoothstep(0.17,0.05,abs(p.y+0.42+0.14*sin(p.x*3.0+t*0.05)))*step(d,0.95); float br=0.5+0.5*sin(t*0.7); vec3 c=vec3(0.02,0.07,0.04)+vec3(0.12,0.5,0.24)*(ring*0.45+sw*0.35+body*(sw*1.2+0.12+amp*br)); c*=step(d,0.985); ALBEDO=c; }" } };
        Inst(new QuadMesh { Size = new Vector2(0.36f, 0.36f) }, tube, f, V(0, 0, -0.0012f), V(0, 180, 0)).Name = "Tube"; On(f, "", n => { Torus(n, V(0, 0, 0.0f), 0.187f, 0.014f, Dark, V(90, 0, 0)); });
        var g = Sub(r, "", V(0.27f, 1.0f, 0.036f)); g.RotationDegrees = V(-12, 0, 0); On(g, "", n => { for (int i = 0; i < 11; i++) { float a = Mathf.DegToRad(-135 + i * 27); Box(n, V(-Mathf.Sin(a) * 0.085f, Mathf.Cos(a) * 0.085f, -0.001f), V(0.004f, 0.016f, 0.002f), Paper, V(0, 0, Mathf.RadToDeg(a))); } }); Text(g, "HYDROPHONE GAIN", V(0, -0.125f, -0.0016f), 180, 0.0003f, new Color(0.8f, 0.8f, 0.75f)); var k = Sub(g, "Knob", default); On(k, "", n => { Cyl(n, V(0, 0, -0.016f), 0.055f, 0.032f, Dark, V(90, 0, 0), 32, 0.05f); Box(n, V(0, 0.03f, -0.0335f), V(0.006f, 0.036f, 0.004f), Paper); });
    }

    /// <summary>A lit table of satellite photographs, half of them already cut and painted over.</summary>
    static void LightTable(Node3D r)
    {
        On(r, "", n =>
        {
            RBox(n, V(0, 0.74f, 0), V(1.5f, 0.07f, 0.75f), 0.01f, Metal(0.7f)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Box(n, V(a * 0.68f, 0.35f, b * 0.31f), V(0.05f, 0.7f, 0.05f), Dark); Box(n, V(0, 0.777f, 0), V(1.34f, 0.004f, 0.6f), C(0.72f, 0.76f, 0.72f, 0.9f, 0, 0.35f));
            // scissors, a pot of blue, a brush, a waste tray of cut-out islands
            foreach (int s in new[] { -1, 1 }) { Rod(n, V(0.52f + s * 0.012f, 0.786f, -0.1f), V(0.52f - s * 0.014f, 0.786f, -0.24f), 0.0045f, Steel, 0.0015f); Torus(n, V(0.52f + s * 0.022f, 0.786f, -0.075f), 0.016f, 0.0038f, Dark); } Cyl(n, V(0.6f, 0.803f, 0.12f), 0.026f, 0.048f, C(0.75f, 0.76f, 0.74f), null, 20); Cyl(n, V(0.6f, 0.828f, 0.12f), 0.0225f, 0.003f, C(0.09f, 0.2f, 0.34f), null, 20); Rod(n, V(0.6f, 0.83f, 0.12f), V(0.66f, 0.93f, 0.16f), 0.0035f, Wood); RBox(n, V(-0.56f, 0.79f, 0.16f), V(0.2f, 0.022f, 0.18f), 0.004f, Dark); var g = new Random(9); for (int i = 0; i < 9; i++) Box(n, V(-0.56f + ((float)g.NextDouble() - 0.5f) * 0.14f, 0.8045f + i * 0.0014f, 0.16f + ((float)g.NextDouble() - 0.5f) * 0.12f), V(0.03f, 0.001f, 0.022f), C(0.26f, 0.29f, 0.2f), V(0, (float)g.NextDouble() * 360, 0));
        });
        for (int i = 0; i < 4; i++)
        {
            var sat = new ShaderMaterial { Shader = SatShader }; sat.SetShaderParameter(Sn.Of("seed"), 3.1f + i * 7.7f); sat.SetShaderParameter(Sn.Of("cut"), i % 2); var at = new[] { V(0.24f, 0.7815f, -0.13f), V(-0.1f, 0.7827f, -0.11f), V(0.28f, 0.7839f, 0.14f), V(-0.2f, 0.7851f, 0.13f) }[i];
            Inst(new PlaneMesh { Size = new Vector2(0.3f, 0.24f) }, sat, r, at, V(0, new[] { 4, -9, 172, -3 }[i], 0));
        }
    }
    static Shader? _sat;
    static Shader SatShader => _sat ??= new Shader { Code = @"shader_type spatial; uniform float seed=1.0; uniform float cut=0.0;
float h(vec2 p){ return fract(sin(dot(p,vec2(12.98,78.23)))*43758.5); } float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y); } float fb(vec2 p){ return n(p)*0.5+n(p*2.1)*0.27+n(p*4.3)*0.15+n(p*9.0)*0.08; }
void fragment(){ vec2 p=UV; vec3 c=mix(vec3(0.05,0.1,0.15),vec3(0.09,0.17,0.22),fb(p*9.0+seed)); float isl=fb(p*vec2(4.0,6.0)+seed*3.0)-0.62-0.6*length(p-0.5); vec3 land=mix(vec3(0.2,0.22,0.14),vec3(0.35,0.33,0.24),fb(p*30.0)); vec2 g=vec2(p.x-0.5,p.y-0.5+0.1*sin(p.x*7.0+seed)); float spine=smoothstep(0.13,0.09,abs(g.y))*step(abs(g.x),0.36); float plates=spine*smoothstep(0.12,0.3,abs(fract(p.x*9.0+g.y*2.0)-0.5)); c=mix(c,land,max(step(0.0,isl),plates)*(1.0-cut)); c=mix(c,vec3(0.075,0.145,0.2),spine*cut*0.85); c=mix(c,vec3(0.85),smoothstep(0.58,0.75,fb(p*3.5+seed*2.0))*0.6); float b=min(min(p.x,1.0-p.x),min(p.y,1.0-p.y)); c=mix(vec3(0.88),c,step(0.035,b)); ALBEDO=c; EMISSION=c*0.12; ROUGHNESS=0.9; SPECULAR=0.1; }" };

    static void Rack(Node3D r) => On(r, "", n =>
    {
        RBox(n, V(0, 0.95f, 0), V(0.6f, 1.88f, 0.56f), 0.01f, Dark); for (int i = 0; i < 8; i++) { float y = 0.22f + i * 0.21f; RBox(n, V(0, y, -0.284f), V(0.53f, 0.19f, 0.014f), 0.004f, i % 3 == 2 ? Beige : Metal(0.55f)); foreach (int s in new[] { -1, 1 }) BoltZ(n, V(s * 0.245f, y + 0.07f, -0.293f), 0.007f, Steel); if (i % 3 == 0) foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.12f, y, -0.294f), 0.07f, 0.01f, C(0.26f, 0.18f, 0.12f), V(90, 0, 0), 28); Cyl(n, V(s * 0.12f, y, -0.301f), 0.022f, 0.01f, Steel, V(90, 0, 0), 18); } else if (i % 3 == 1) for (int k = 0; k < 10; k++) Box(n, V(-0.18f + k * 0.04f, y + 0.02f, -0.293f), V(0.014f, 0.014f, 0.005f), (k * 7 + i) % 4 == 0 ? C(0.8f, 0.4f, 0.1f, 0.8f, 0, 1.4f) : C(0.2f, 0.5f, 0.25f, 0.8f, 0, (k + i) % 3 == 0 ? 1.2f : 0.1f)); else for (int k = 0; k < 12; k++) Box(n, V(-0.19f + k * 0.034f, y, -0.2925f), V(0.012f, 0.13f, 0.004f), Dark); }
    });
    static void Speaker(Node3D r) => On(r, "", n => { RBox(n, V(0, 0, -0.1f), V(0.42f, 0.56f, 0.2f), 0.012f, Metal(0.45f)); Cyl(n, V(0, -0.05f, -0.2f), 0.165f, 0.01f, Dark, V(90, 0, 0), 36); for (int i = 0; i < 5; i++) Torus(n, V(0, -0.05f, -0.206f), 0.03f + i * 0.032f, 0.0035f, Steel, V(90, 0, 0)); foreach (int i in new[] { 0, 1, 2 }) Box(n, V(0, -0.05f, -0.209f), V(0.33f, 0.004f, 0.004f), Steel, V(0, 0, i * 60)); Cyl(n, V(0, 0.2f, -0.202f), 0.045f, 0.012f, Dark, V(90, 0, 0), 24); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) BoltZ(n, V(a * 0.185f, b * 0.255f, -0.203f), 0.009f, Steel); });
}
