using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;

namespace ScpcbD.Annex;

/// <summary>Models for the third round of the 101-200 batch, second half (131, 132, 133, 134, 135). Items stand on y 0, furniture and
/// creatures face -z.</summary>
public static class AnnexModels15
{
    public static bool Make(string name, Node3D r) { if (AnnexModels15c.Make(name, r)) return true; if (!Base(name, r)) return false; AnnexModels15c.Detail(name, r); return true; }
    static bool Base(string name, Node3D r)
    {
        switch (name)
        {
            case "pod131a": Pod(r, C(0.72f, 0.3f, 0.1f, 0.6f)); return true;
            case "pod131b": Pod(r, C(0.8f, 0.6f, 0.13f, 0.6f)); return true;
            case "ramp131": Ramp(r); return true;
            case "track131": Track(r); return true;
            case "desert132a": Desert(r, 0); return true;
            case "desert132b": Desert(r, 1); return true;
            case "desert132c": Desert(r, 2); return true;
            case "desert132d": Desert(r, 3); return true;
            case "panorama132": Panorama(r); return true;
            case "rack132": Rack132(r); return true;
            case "cradle132": Cradle(r); return true;
            case "shards132": Shards(r); return true;
            case "holes133": HoleSheet(r); return true;
            case "holes133_1": case "holes133_2": case "holes133_3": case "holes133_4": HoleSheet(r, name[^1] - '0'); return true;   // (inventory pictures)
            case "crate133": Crate(r); return true;
            case "testwall133": TestWall(r); return true;
            case "hole133": Hole(r); return true;
            case "dent133": Dent(r); return true;
            case "stella134": Stella(r); return true;
            case "bed134": Bed134(r); return true;
            case "dollhouse134": Dollhouse(r); return true;
            case "clay134": Clay(r); return true;
            case "chest134": Chest(r); return true;
            case "wardrobe134": Wardrobe(r); return true;
            case "books134": Braille(r); return true;
            case "growth135": Growth(r); return true;
            case "vat135": Vat(r); return true;
            case "robot135": Robot(r); return true;
            case "drum135": Drum(r); return true;
            case "panel135": Panel(r); return true;
        }
        if (name.StartsWith("plush134_")) { Plush(r, int.Parse(name[9..])); return true; }
        return AnnexModels15b.Make(name, r);
    }

    // ---------------------------------------------------------------- 131

    /// <summary>An eye pod: a teardrop 30 cm tall with one blue eye, on a wheel. "Body" leans, "Wheel" turns, "Eye" looks round.</summary>
    static void Pod(Node3D r, StandardMaterial3D skin)
    {
        var w = Sub(r, "Wheel", V(0, 0.045f, 0));
        var rub = C(0.09f, 0.09f, 0.1f, 0.85f);
        Torus(w, V(0, 0, 0), 0.034f, 0.011f, rub, V(0, 0, 90)); Cyl(w, V(0, 0, 0), 0.031f, 0.03f, skin, V(0, 0, 90), 24);
        for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; foreach (int s in new[] { -1, 1 }) Ball(w, V(s * 0.0155f, Mathf.Cos(a) * 0.02f, Mathf.Sin(a) * 0.02f), 0.0035f, rub); }
        var b = Sub(r, "Body", V(0, 0.05f, 0));
        // the drop: a full belly drawn up to a point that nods forward a little
        Inst(Lathe(new[] { V2(0.001f, 0.25f), V2(0.006f, 0.243f), V2(0.013f, 0.222f), V2(0.026f, 0.19f), V2(0.045f, 0.155f), V2(0.067f, 0.118f), V2(0.081f, 0.082f), V2(0.083f, 0.052f), V2(0.073f, 0.024f), V2(0.053f, 0.004f), V2(0.036f, -0.008f), V2(0.001f, -0.008f) }, 40, 1, true), skin, b);
        foreach (int s in new[] { -1, 1 }) Ball(b, V(s * 0.03f, -0.006f, 0), 0.022f, skin, V(0.55f, 1.1f, 1.2f));     // the fork the wheel sits in
        // the eye: a lid-less rim, the white, a deep blue iris with rays, the pupil, a highlight
        var e = Sub(b, "Eye", V(0, 0.082f, -0.045f));
        var white = C(0.9f, 0.9f, 0.87f, 0.35f); var blue = C(0.12f, 0.33f, 0.75f, 0.3f); var deep = C(0.05f, 0.14f, 0.4f, 0.35f); var pale = C(0.35f, 0.6f, 0.92f, 0.3f);
        BallHi(e, V(0, 0, 0), 0.0475f, white, V(1, 1, 0.92f));
        Inst(Cap(0.0258f, 0.0003f), deep, e, V(0, 0, 0), V(-90, 0, 0)); Inst(Cap(0.0228f, 0.0006f), blue, e, V(0, 0, 0), V(-90, 0, 0)); Inst(Cap(0.0112f, 0.0012f), Dark, e, V(0, 0, 0), V(-90, 0, 0));
        for (int i = 0; i < 16; i++) { float a = i * Mathf.Tau / 16; Vector3 At(float r1) => V(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1, -EyeZ(r1) - 0.0004f); Rod(e, At(0.0118f), At(0.0205f), 0.0008f, pale); }
        Ball(e, V(0.007f, 0.008f, -EyeZ(0.0106f) - 0.0012f), 0.0034f, white, V(1, 1, 0.4f));
        Torus(b, V(0, 0.082f, -0.066f), 0.044f, 0.0055f, skin, V(90, 0, 0));
    }
    static Vector2 V2(float x, float y) => new(x, y);
    static float EyeZ(float r) => 0.92f * Mathf.Sqrt(0.0475f * 0.0475f - r * r);
    /// <summary>A round patch of the pod's eyeball, lifted off it: the iris and pupil.</summary>
    static ArrayMesh Cap(float r, float lift) { var pts = new Vector2[8]; for (int i = 0; i < 8; i++) { float q = Mathf.Max(0.0002f, r * i / 7f); pts[i] = V2(q, EyeZ(q) + lift); } return Lathe(pts, 32, 1, true); }

    /// <summary>A little plywood ramp with grip strips, rising to 0.5 m toward -z.</summary>
    static void Ramp(Node3D r)
    {
        var wood = AnnexKit.Mat("wood.jpg"); var grip = C(0.15f, 0.15f, 0.16f, 0.95f); var edge = C(0.75f, 0.6f, 0.15f, 0.9f);
        float a = Mathf.RadToDeg(Mathf.Atan2(0.5f, 1.4f)), len = Mathf.Sqrt(0.25f + 1.96f);
        Box(r, V(0, 0.25f, 0), V(0.9f, 0.03f, len), wood, V(a, 0, 0));
        for (int i = 0; i < 6; i++) { float t = -0.42f + i * 0.17f; Box(r, V(0, 0.25f - t * 0.5f + 0.0185f, t * 1.4f), V(0.8f, 0.008f, 0.05f), grip, V(a, 0, 0)); }
        foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.462f, 0.255f, 0), V(0.024f, 0.07f, len), edge, V(a, 0, 0));
        Box(r, V(0, 0.23f, -0.665f), V(0.86f, 0.46f, 0.03f), wood); Box(r, V(0, 0.09f, -0.2f), V(0.8f, 0.18f, 0.03f), wood);
        Box(r, V(0, 0.486f, -1.05f), V(0.92f, 0.03f, 0.7f), wood); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.42f, 0.235f, -1.37f), V(0.05f, 0.47f, 0.05f), wood);
    }

    /// <summary>Things to look at, which is all they need: a hoop with coloured glass, pinwheels, a lava-coloured drum, on a low board.</summary>
    static void Track(Node3D r)
    {
        Inst(AnnexMeshX.RoundBox(V(1.5f, 0.05f, 0.5f), 0.015f), AnnexKit.Mat("wood.jpg"), r, V(0, 0.025f, 0));
        var cols = new[] { C(0.7f, 0.2f, 0.15f), C(0.2f, 0.42f, 0.62f), C(0.75f, 0.6f, 0.2f), C(0.28f, 0.52f, 0.3f) };
        var p = Sub(r, "Spin", V(-0.45f, 0.62f, 0)); Rod(r, V(-0.45f, 0.05f, 0.02f), V(-0.45f, 0.62f, 0.02f), 0.012f, Steel);
        for (int i = 0; i < 8; i++) Box(p, V(Mathf.Cos(i * Mathf.Tau / 8) * 0.1f, Mathf.Sin(i * Mathf.Tau / 8) * 0.1f, 0), V(0.13f, 0.05f, 0.004f), cols[i % 4], V(18, 0, i * 45)); Ball(p, V(0, 0, -0.012f), 0.02f, Dark);
        Torus(r, V(0.1f, 0.36f, 0), 0.25f, 0.018f, cols[1], V(90, 0, 0)); Box(r, V(0.1f, 0.08f, 0), V(0.16f, 0.06f, 0.12f), Dark);
        for (int i = 0; i < 5; i++) { Rod(r, V(0.0f + i * 0.05f, 0.58f - Mathf.Abs(i - 2) * 0.02f, 0), V(0.0f + i * 0.05f, 0.42f - i % 2 * 0.08f, 0), 0.0015f, Dark); Ball(r, V(0.0f + i * 0.05f, 0.4f - i % 2 * 0.08f, 0), 0.02f, cols[i % 4]); }
        Cyl(r, V(0.58f, 0.2f, 0), 0.09f, 0.3f, cols[2], null, 24); for (int i = 0; i < 3; i++) Torus(r, V(0.58f, 0.12f + i * 0.08f, 0), 0.0905f, 0.006f, cols[(i + 3) % 4]);
    }

    // ---------------------------------------------------------------- 132

    internal const float TetSide = 0.103f;
    /// <summary>The corners of a tetrahedron standing on y 0, one corner toward -z.</summary>
    static Vector3[] Tet(float s)
    {
        float R = s / Mathf.Sqrt(3), h = s * Mathf.Sqrt(2f / 3);
        return new[] { V(0, 0, -R), V(R * 0.866f, 0, R * 0.5f), V(-R * 0.866f, 0, R * 0.5f), V(0, h, 0) };
    }
    static StandardMaterial3D? _tetGlass;
    static readonly StandardMaterial3D?[] _sky = new StandardMaterial3D?[4];

    /// <summary>One of SCP-132, 10.3 cm a side: a clear pyramid with a desert in it. Its far sides show that desert's sky
    /// (drawn from the inside only), so from anywhere you look through the glass at a horizon.</summary>
    static void Desert(Node3D r, int look)
    {
        var c = Tet(TetSide);
        var (zen, hor, sand) = look switch
        {
            0 => (new Color(0.25f, 0.45f, 0.75f), new Color(0.82f, 0.84f, 0.78f), new Color(0.78f, 0.6f, 0.36f)),      // midday dunes
            1 => (new Color(0.36f, 0.5f, 0.68f), new Color(0.86f, 0.78f, 0.62f), new Color(0.66f, 0.47f, 0.32f)),      // stones and a scorpion
            2 => (new Color(0.07f, 0.08f, 0.2f), new Color(0.82f, 0.42f, 0.24f), new Color(0.5f, 0.32f, 0.26f)),       // evening, cactus
            _ => (new Color(0.5f, 0.36f, 0.27f), new Color(0.78f, 0.58f, 0.42f), new Color(0.56f, 0.25f, 0.13f)),      // not on Earth
        };
        var sm = _sky[look] ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Front };
        // the sky: the three upright faces pulled in a hair, in bands from the horizon to the zenith
        var mid = (c[0] + c[1] + c[2] + c[3]) / 4; var q = Array.ConvertAll(c, v => mid + (v - mid) * 0.985f);
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var (a, b) in new[] { (0, 1), (1, 2), (2, 0) })
            for (int i = 0; i < 8; i++)
            {
                float t0 = i / 8f, t1 = (i + 1) / 8f; Color K(float t) => hor.Lerp(zen, Mathf.SmoothStep(0, 1, t * 1.4f));
                Vector3 a0 = q[a].Lerp(q[3], t0), b0 = q[b].Lerp(q[3], t0), a1 = q[a].Lerp(q[3], t1), b1 = q[b].Lerp(q[3], t1);
                void P(Vector3 p, float t) { st.SetColor(K(t)); st.AddVertex(p); }
                var n = (b0 - a0).Cross(a1 - a0); bool flip = n.Dot(a0 - mid) > 0;      // Godot's front faces wind clockwise
                if (flip) { P(a0, t0); P(a1, t1); P(b0, t0); P(b0, t0); P(a1, t1); P(b1, t1); } else { P(a0, t0); P(b0, t0); P(a1, t1); P(b0, t0); P(b1, t1); P(a1, t1); }
            }
        Inst(st.Commit(), sm, r);
        // the ground, rolling, cut to the triangle
        const int N = 14; var g = new SurfaceTool(); g.Begin(Mesh.PrimitiveType.Triangles);
        float H(Vector3 p) => 0.0105f + 0.0045f * Mathf.Sin(p.X * 95 + look * 2.1f) * Mathf.Cos(p.Z * 70 + look) + 0.002f * Mathf.Sin(p.Z * 210 + p.X * 60 + look);
        Vector3 G(int i, int j) { float u = i / (float)N, v = j / (float)N; var p = q[0] + (q[1] - q[0]) * u + (q[2] - q[0]) * v; float h = H(p); var axis = q[3] with { Y = 0 }; return (p + (axis - p) with { Y = 0 } * (h / q[3].Y * 0.97f)) with { Y = h }; }
        void T(Vector3 a, Vector3 b, Vector3 d) { if ((b - a).Cross(d - a).Y > 0) (b, d) = (d, b); g.AddVertex(a); g.AddVertex(b); g.AddVertex(d); }
        for (int i = 0; i < N; i++) for (int j = 0; j < N - i; j++) { T(G(i, j), G(i + 1, j), G(i, j + 1)); if (i + j < N - 1) T(G(i + 1, j), G(i + 1, j + 1), G(i, j + 1)); }
        g.GenerateNormals(); Inst(g.Commit(), Solid(sand, 1), r);
        var rng = new Random(132 + look); float F() => (float)rng.NextDouble();
        var rock = Solid(sand.Darkened(0.35f), 1);
        for (int i = 0; i < (look is 1 or 3 ? 11 : 3); i++) { float a = F() * 6.28f, d = 0.006f + F() * 0.018f; var p = V(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d); Blob(r, p with { Y = H(p) + 0.0005f }, 0.0014f + F() * 0.003f, rock, V(1.2f, 0.7f, 1), i + look * 20, 0.2f, 6, 9); }
        if (look == 1)
        {
            var sc = C(0.13f, 0.08f, 0.04f, 0.5f); var p = V(0.004f, 0, -0.004f); p.Y = H(p) + 0.0016f; Ball(r, p, 0.0018f, sc, V(0.8f, 0.6f, 1.5f));
            Tube(r, new[] { p + V(0, 0, 0.002f), p + V(0, 0.002f, 0.0055f), p + V(0, 0.0048f, 0.0045f), p + V(0, 0.005f, 0.002f) }, t => 0.0006f - 0.0003f * t, sc, 8, 5);
            foreach (int s in new[] { -1, 1 }) { Tube(r, new[] { p + V(s * 0.001f, 0, -0.002f), p + V(s * 0.003f, 0, -0.004f), p + V(s * 0.002f, 0, -0.006f) }, _ => 0.0005f, sc, 6, 5); for (int k = 0; k < 3; k++) Rod(r, p + V(s * 0.001f, 0, k * 0.0012f - 0.001f), p + V(s * 0.0038f, -0.0013f, k * 0.0018f - 0.002f), 0.00022f, sc); }
        }
        if (look == 2)
        {
            var ca = C(0.1f, 0.2f, 0.12f, 0.9f); var p = V(-0.006f, H(V(-0.006f, 0, 0.004f)), 0.004f); Rod(r, p, p + V(0, 0.021f, 0), 0.002f, ca, 0.0017f); Ball(r, p + V(0, 0.021f, 0), 0.0017f, ca);
            foreach (var (s, y) in new[] { (-1, 0.009f), (1, 0.012f) }) Tube(r, new[] { p + V(0, y, 0), p + V(s * 0.0055f, y, 0), p + V(s * 0.0058f, y + 0.007f, 0) }, _ => 0.0013f, ca, 10, 7);
            for (int i = 0; i < 9; i++) Ball(r, V(F() * 0.012f - 0.006f, 0.046f + F() * 0.016f, F() * 0.01f - 0.003f), 0.00035f, C(0.95f, 0.95f, 0.85f, 1, 0, 1));
        }
        if (look == 0) for (int i = 0; i < 5; i++) { var p = V(0.012f - i * 0.004f, 0, 0.008f - i * 0.003f); p.Y = H(p) + 0.0002f; Ball(r, p, 0.0009f, rock, V(1, 0.25f, 1.4f)); }     // footprints of something
        // the glass and its bright edges
        _tetGlass ??= Glass(0.1f, new Color(0.82f, 0.92f, 0.95f));
        var k2 = new SurfaceTool(); k2.Begin(Mesh.PrimitiveType.Triangles); foreach (var (a, b, d) in new[] { (0, 1, 3), (1, 2, 3), (2, 0, 3), (0, 2, 1) }) { k2.AddVertex(c[a]); k2.AddVertex(c[b]); k2.AddVertex(c[d]); }
        k2.GenerateNormals(); Inst(k2.Commit(), _tetGlass, r);
        var ed = C(0.72f, 0.82f, 0.84f, 0.35f); foreach (var (a, b) in new[] { (0, 1), (1, 2), (2, 0), (0, 3), (1, 3), (2, 3) }) Rod(r, c[a], c[b], 0.0009f, ed); foreach (var v in c) Ball(r, v, 0.0012f, ed);
    }

    /// <summary>Sixteen of them side by side, corner to corner: one stretch of desert seen through sixteen windows.</summary>
    static void Panorama(Node3D r)
    {
        float s = TetSide + 0.001f, h = s * 0.8660254f;
        Inst(AnnexMeshX.RoundBox(V(s * 5.2f, 0.03f, h * 2 + 0.1f), 0.01f), C(0.16f, 0.14f, 0.12f, 0.9f), r, V(0, 0.015f, 0));
        int n = 0;
        for (int row = 0; row < 2; row++) for (int i = 0; i < 8; i++)
        {
            bool up = (i + row) % 2 == 0; var t = new Node3D { Name = "Tet" + n++, Position = V((i - 3.5f) * s / 2, 0.0315f, (row - 0.5f) * h + (up ? h / 6 : -h / 6)), RotationDegrees = V(0, up ? 0 : 180, 0) };
            r.AddChild(t); Desert(t, i % 5 == 4 ? 1 : 0);
        }
    }

    /// <summary>A lit shelf case, 1.5 m wide, 1.9 m tall: four shelves (at 0.5, 0.9, 1.3, 1.7) with a strip of light under each.</summary>
    static void Rack132(Node3D r)
    {
        var fr = C(0.2f, 0.21f, 0.23f, 0.7f, 0.3f); var bk = C(0.33f, 0.31f, 0.28f, 0.95f); var lit = C(1f, 0.93f, 0.78f, 1, 0, 0.9f);
        Box(r, V(0, 0.95f, 0.17f), V(1.5f, 1.9f, 0.02f), bk); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.765f, 0.95f, 0), V(0.03f, 1.9f, 0.36f), fr); Box(r, V(0, 0.2f, 0), V(1.5f, 0.4f, 0.32f), fr); Box(r, V(0, 1.915f, 0), V(1.56f, 0.03f, 0.36f), fr);
        for (int i = 0; i < 4; i++) { float y = 0.5f + i * 0.4f; if (i < 4) Box(r, V(0, y - 0.0125f, 0), V(1.498f, 0.025f, 0.3f), fr); Box(r, V(0, y + 0.348f - (i == 3 ? 0.165f : 0), 0.13f), V(1.4f, 0.012f, 0.02f), lit); }
        for (int i = 0; i < 2; i++) { Box(r, V(i * 0.74f - 0.37f, 0.2f, -0.164f), V(0.7f, 0.34f, 0.012f), bk); Box(r, V(i * 0.74f - 0.37f, 0.3f, -0.173f), V(0.12f, 0.015f, 0.012f), Steel); }
    }

    static void Cradle(Node3D r) { Cyl(r, V(0, 0.008f, 0), 0.06f, 0.016f, Dark, null, 24); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; Tube(r, new[] { V(Mathf.Cos(a) * 0.045f, 0.012f, Mathf.Sin(a) * 0.045f), V(Mathf.Cos(a) * 0.055f, 0.06f, Mathf.Sin(a) * 0.055f), V(Mathf.Cos(a) * 0.04f, 0.085f, Mathf.Sin(a) * 0.04f) }, _ => 0.003f, Steel, 10, 7); } }

    static void Shards(Node3D r)
    {
        var rng = new Random(71); var g = Glass(0.4f, new Color(0.75f, 0.86f, 0.88f)); float F() => (float)rng.NextDouble();
        for (int i = 0; i < 16; i++) { float a = F() * 6.28f, d = F() * 0.28f, s = 0.012f + F() * 0.03f; Inst(new PrismMesh { Size = V(s, s * 1.6f, 0.002f) }, g, r, V(Mathf.Cos(a) * d, 0.003f + i * 0.0004f, Mathf.Sin(a) * d), V(90, F() * 360, 0)); }
        Inst(AnnexMeshX.Puddle(0.3f, 132, 30, 0.004f), C(0.72f, 0.56f, 0.35f, 1), r, V(0, 0.001f, 0));
    }

    // ---------------------------------------------------------------- 133

    /// <summary>The sheet: a card backing with five black dots on it ("Dot0".."Dot4"), lying flat.</summary>
    static void HoleSheet(Node3D r, int left = 5)
    {
        // (a blank margin along the bottom to hold it by: user 2026-12-25)
        Inst(AnnexMeshX.RoundBox(V(0.13f, 0.0016f, 0.246f), 0.0007f), C(0.8f, 0.74f, 0.6f, 0.95f), r, V(0, 0.0008f, 0.022f));
        Box(r, V(0, 0.0019f, -0.088f), V(0.11f, 0.0006f, 0.014f), C(0.55f, 0.12f, 0.1f, 0.95f)); Box(r, V(0, 0.0018f, 0.0985f), V(0.114f, 0.0004f, 0.0012f), C(0.5f, 0.43f, 0.32f, 0.95f));
        var k = new StandardMaterial3D { AlbedoColor = new Color(0.006f, 0.006f, 0.007f), Roughness = 1, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled }; var ring = C(0.5f, 0.42f, 0.31f, 0.95f); var bare = C(0.88f, 0.84f, 0.74f, 0.6f);
        // under each dot the shiny patch it was peeled off, pale in a thin printed ring: the ones used up show at a glance
        for (int i = 0; i < 5; i++)
        {
            var at = V(i == 4 ? 0 : (i % 2 * 2 - 1) * 0.031f, 0.0016f, i == 4 ? 0.0115f : (i / 2 * 2 - 1) * 0.05f + 0.012f);
            Cyl(r, at + V(0, 0.0001f, 0), 0.0266f, 0.0004f, ring, null, 40); Cyl(r, at + V(0, 0.0003f, 0), 0.0252f, 0.0006f, bare, null, 40);
            var dot = Sub(r, "Dot" + i, at); Cyl(dot, V(0, 0.0012f, 0), 0.025f, 0.0012f, k, null, 40); dot.Visible = i < left;
        }
    }
    /// <summary>A sheet's dots as many as are left on it (0: one never used yet).</summary>
    public static void ShowDots(Node3D sheet, float left) { for (int i = 0; i < 5; i++) if (sheet.FindChild("Dot" + i, true, false) is Node3D d && d.Visible != (left <= 0 || i < left)) d.Visible = !d.Visible; }

    /// <summary>The shipping crate they came in: plain pine, its lid leaned on its side, sheets stacked inside in waxed paper.</summary>
    static void Crate(Node3D r)
    {
        var w = AnnexKit.Mat("wood.jpg"); var nail = C(0.3f, 0.3f, 0.3f, 0.6f, 0.4f); const float X = 1.1f, Y = 0.62f, Z = 0.76f;
        for (int i = 0; i < 4; i++) { float y = 0.085f + i * 0.152f; foreach (int s in new[] { -1, 1 }) { Box(r, V(0, y, s * Z / 2), V(X, 0.14f, 0.022f), w); Box(r, V(s * X / 2, y, 0), V(0.022f, 0.14f, Z - 0.03f), w); } }
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { Box(r, V(a * (X / 2 - 0.06f), Y / 2, b * (Z / 2 + 0.019f)), V(0.08f, Y, 0.016f), w); for (int i = 0; i < 4; i++) Cyl(r, V(a * (X / 2 - 0.06f), 0.085f + i * 0.152f, b * (Z / 2 + 0.028f)), 0.006f, 0.003f, nail, V(90, 0, 0), 10); }
        Box(r, V(0, 0.012f, 0), V(X - 0.02f, 0.024f, Z - 0.02f), w);
        var wax = C(0.68f, 0.63f, 0.5f, 0.8f);
        for (int i = 0; i < 6; i++) { float h = 0.16f + (i * 7 % 5) * 0.06f; Inst(AnnexMeshX.RoundBox(V(0.27f, h, 0.32f), 0.01f), wax, r, V((i % 3 - 1) * 0.32f, 0.024f + h / 2, (i / 3 - 0.5f) * 0.35f)); }
        Box(r, V(X / 2 + 0.1f, 0.37f, 0), V(0.024f, 0.76f, 1.0f), w, V(0, 0, 12)); foreach (int s in new[] { -1, 1 }) Box(r, V(X / 2 + 0.078f, 0.37f, s * 0.36f), V(0.02f, 0.72f, 0.07f), w, V(0, 0, 12));
    }

    /// <summary>The test bench: slabs of steel, glass and concrete standing in a row, each with its neat holes and a card. 2.4 m wide.</summary>
    static void TestWall(Node3D r)
    {
        var k = new StandardMaterial3D { AlbedoColor = new Color(0.006f, 0.006f, 0.007f), Roughness = 1, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled }; var fr = C(0.25f, 0.27f, 0.3f, 0.6f, 0.3f);
        Box(r, V(0, 0.06f, 0), V(2.5f, 0.12f, 0.5f), fr);
        void Slab(float x, float w, float t, Material m, (float x, float y, float d)[] holes, bool see)
        {
            Box(r, V(x, 0.87f, 0), V(w, 1.5f, t), m); foreach (int s in new[] { -1, 1 }) Box(r, V(x + s * (w / 2 + 0.02f), 0.9f, 0), V(0.035f, 1.56f, 0.12f), fr);
            // (HoleMark: one that goes right through can be looked through, AnnexHoleView)
            if (!see) foreach (var (hx, hy, d) in holes) if (d >= 1) foreach (int s in new[] { -1, 1 }) { var e = Sub(r, "HoleMark", V(x + hx, hy, s * (t / 2 - 0.0015f))); if (s < 0) e.RotationDegrees = V(0, 180, 0); e.SetMeta(Sn.Of("thick"), t); }
            foreach (var (hx, hy, d) in holes) foreach (int s in new[] { -1, 1 }) { if (d < 1 && s > 0) continue; Cyl(r, V(x + hx, hy, s * (t / 2 + 0.001f)), 0.025f, 0.004f, see ? Glass(0.9f, new Color(0.02f, 0.03f, 0.03f)) : k, V(90, 0, 0), 36); }
            Box(r, V(x, 0.2f, -t / 2 - 0.006f), V(0.2f, 0.09f, 0.004f), Paper);
        }
        Slab(-0.82f, 0.7f, 0.3f, Steel, new[] { (-0.18f, 1.35f, 1f), (0.05f, 1.35f, 1f), (0.2f, 1.1f, 1f), (-0.1f, 0.8f, 0.5f) }, false);
        Slab(0f, 0.7f, 0.05f, Glass(0.3f), new[] { (-0.15f, 1.4f, 1f), (0.12f, 1.2f, 0.5f) }, true);
        Slab(0.82f, 0.7f, 0.4f, AnnexKit.Mat("concretewall.jpg"), new[] { (-0.2f, 1.42f, 1f), (0f, 1.42f, 1f), (0.2f, 1.42f, 1f), (-0.1f, 1.2f, 1f), (0.1f, 1.2f, 1f) }, false);
    }

    /// <summary>A hole, 5 cm, in whatever it is on: a black disc and a thin clean lip, facing +z.</summary>
    static void Hole(Node3D r)
    {
        var k = new StandardMaterial3D { AlbedoColor = new Color(0.004f, 0.004f, 0.005f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        Cyl(r, V(0, 0, 0.0035f), 0.025f, 0.003f, k, V(90, 0, 0), 40); Torus(r, V(0, 0, 0.0035f), 0.0255f, 0.0014f, C(0.24f, 0.24f, 0.24f, 0.7f), V(90, 0, 0));
    }
    static void Dent(Node3D r) { Cyl(r, V(0, 0, 0.0035f), 0.025f, 0.003f, C(0.12f, 0.12f, 0.13f, 0.6f, 0.3f), V(90, 0, 0), 36); Torus(r, V(0, 0, 0.0035f), 0.0255f, 0.0018f, Steel, V(90, 0, 0)); }

    // ---------------------------------------------------------------- 134

    /// <summary>The girl of SCP-134, sitting cross-legged on the floor: a jumper, soft trousers, short black hair, and eyes that are windows
    /// on somewhere very far away. "Head" turns, "Stars" are the points of light, "ArmL"/"ArmR" move a little.</summary>
    static void Stella(Node3D r)
    {
        var skin = C(0.87f, 0.7f, 0.57f, 0.8f); var blush = C(0.88f, 0.63f, 0.54f, 0.85f); var hair = C(0.028f, 0.025f, 0.03f, 0.6f); var knit = C(0.72f, 0.5f, 0.55f, 0.98f); var rib = C(0.62f, 0.41f, 0.46f, 0.98f);
        var tr = C(0.3f, 0.34f, 0.46f, 0.97f); var sock = C(0.88f, 0.86f, 0.8f, 0.97f); var lip = C(0.72f, 0.42f, 0.4f, 0.8f);
        var pit = new StandardMaterial3D { AlbedoColor = new Color(0.004f, 0.005f, 0.012f), Roughness = 0.35f };
        // legs crossed in front, feet tucked under the opposite knee
        foreach (int s in new[] { -1, 1 })
        {
            Tube(r, new[] { V(s * 0.055f, 0.075f, 0.03f), V(s * 0.14f, 0.085f, -0.07f), V(s * 0.215f, 0.062f, -0.15f) }, t => 0.056f - 0.011f * t, tr, 16, 14); Ball(r, V(s * 0.215f, 0.062f, -0.15f), 0.046f, tr);
            Tube(r, new[] { V(s * 0.215f, 0.056f, -0.15f), V(s * 0.09f, 0.045f + (s > 0 ? 0.028f : 0), -0.205f), V(-s * 0.055f, 0.04f + (s > 0 ? 0.03f : 0), -0.195f) }, t => 0.042f - 0.01f * t, tr, 16, 12);
            Ball(r, V(-s * 0.1f, 0.036f + (s > 0 ? 0.026f : 0), -0.185f), 0.031f, sock, V(1.7f, 0.85f, 1));
        }
        Ball(r, V(0, 0.08f, 0.03f), 0.1f, tr, V(1.1f, 0.8f, 1));
        Inst(Lathe(new[] { V2(0.001f, 0.375f), V2(0.045f, 0.37f), V2(0.08f, 0.35f), V2(0.096f, 0.31f), V2(0.098f, 0.23f), V2(0.105f, 0.15f), V2(0.112f, 0.1f), V2(0.001f, 0.09f) }, 32, 1, true), knit, r, V(0, 0, 0.02f), null, V(1.08f, 1, 0.86f));
        Torus(r, V(0, 0.102f, 0.02f), 0.108f, 0.011f, rib).Scale = V(1.08f, 1, 0.86f); Torus(r, V(0, 0.368f, 0.018f), 0.042f, 0.011f, rib);
        foreach (var (nm, s) in new[] { ("ArmL", -1), ("ArmR", 1) })
        {
            var a = Sub(r, nm, V(s * 0.098f, 0.335f, 0.02f)); Ball(a, V(0, 0, 0), 0.037f, knit);
            Tube(a, new[] { V(0, 0, 0), V(s * 0.05f, -0.09f, -0.01f), V(s * 0.04f, -0.165f, -0.06f), V(-s * 0.015f, -0.19f, -0.125f) }, t => 0.035f - 0.009f * t, knit, 20, 12); Torus(a, V(-s * 0.012f, -0.189f, -0.121f), 0.024f, 0.006f, rib, V(70, -s * 25, 0));
            Ball(a, V(-s * 0.03f, -0.196f, -0.145f), 0.022f, skin, V(0.95f, 0.7f, 1.2f)); for (int i = 0; i < 4; i++) Ball(a, V(-s * (0.032f + i * 0.005f) + (i - 1.5f) * 0.007f, -0.2f, -0.166f), 0.0068f, skin, V(1, 1, 1.9f)); Ball(a, V(-s * 0.012f, -0.192f, -0.152f), 0.007f, skin, V(1, 1, 1.6f));
        }
        var h = Sub(r, "Head", V(0, 0.385f, 0.012f));
        Cyl(h, V(0, 0.005f, 0), 0.031f, 0.06f, skin, null, 14); BallHi(h, V(0, 0.118f, 0), 0.099f, skin, V(0.97f, 1.06f, 0.98f)); Ball(h, V(0, 0.058f, -0.045f), 0.05f, skin, V(1.05f, 0.8f, 0.95f));
        foreach (int s in new[] { -1, 1 })
        {
            Ball(h, V(s * 0.047f, 0.085f, -0.066f), 0.031f, blush, V(1, 0.85f, 0.7f)); Ball(h, V(s * 0.096f, 0.112f, 0.005f), 0.0165f, skin, V(0.6f, 1.05f, 0.9f));
            // the eyes: no lids, no white; dark all the way back, under a clear skin
            Ball(h, V(s * 0.035f, 0.122f, -0.0855f), 0.0165f, pit, V(1.12f, 0.95f, 0.5f));
            Tube(h, new[] { V(s * 0.019f, 0.152f, -0.0915f), V(s * 0.035f, 0.157f, -0.0905f), V(s * 0.052f, 0.151f, -0.0835f) }, _ => 0.0021f, hair, 8, 6);
        }
        Ball(h, V(0, 0.1f, -0.1f), 0.0098f, skin, V(1.05f, 0.8f, 0.8f)); Tube(h, new[] { V(-0.013f, 0.074f, -0.0895f), V(0, 0.0705f, -0.0925f), V(0.013f, 0.074f, -0.0895f) }, _ => 0.0032f, lip, 10, 7);
        var star = new StandardMaterial3D { AlbedoColor = new Color(0.92f, 0.95f, 1f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }; var n = Sub(h, "Stars", V(0, 0, 0)); var rng = new Random(134); float F() => (float)rng.NextDouble();
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 15; i++) { float a = F() * 6.28f, d = Mathf.Sqrt(F()) * 0.0115f; Ball(n, V(s * 0.035f + Mathf.Cos(a) * d * 1.1f, 0.122f + Mathf.Sin(a) * d * 0.9f, -0.0935f + d * d * 28), i < 3 ? 0.0011f : 0.0005f + F() * 0.0004f, star); }
        // hair: a short bob with a straight fringe
        BallHi(h, V(0, 0.142f, 0.014f), 0.107f, hair, V(1.03f, 0.95f, 1)); Ball(h, V(0, 0.088f, 0.035f), 0.094f, hair, V(1.07f, 0.88f, 0.85f));
        foreach (int s in new[] { -1, 1 }) Tube(h, new[] { V(s * 0.088f, 0.18f, -0.03f), V(s * 0.1f, 0.12f, -0.03f), V(s * 0.09f, 0.062f, -0.026f) }, t => 0.021f - 0.006f * t, hair, 12, 9);
        for (int k = -4; k <= 4; k++) Tube(h, new[] { V(k * 0.015f, 0.232f, -0.045f), V(k * 0.0175f, 0.212f, -0.084f), V(k * 0.0185f, 0.173f, -0.0965f + Mathf.Abs(k) * 0.0035f) }, t => 0.012f - 0.004f * t, hair, 8, 7);
    }

    static void Bed134(Node3D r)
    {
        var fr = C(0.82f, 0.8f, 0.76f, 0.9f); var pad = C(0.86f, 0.83f, 0.79f, 0.98f); var pink = C(0.86f, 0.55f, 0.62f, 0.98f); var dot = C(0.95f, 0.9f, 0.9f, 0.98f);
        Inst(AnnexMeshX.RoundBox(V(1.0f, 0.24f, 1.85f), 0.06f), fr, r, V(0, 0.15f, 0)); Inst(AnnexMeshX.RoundBox(V(0.92f, 0.2f, 1.75f), 0.08f), pad, r, V(0, 0.33f, 0));
        foreach (int s in new[] { -1, 1 }) Inst(AnnexMeshX.RoundBox(V(0.09f, 0.3f, 1.7f), 0.044f), pad, r, V(s * 0.49f, 0.4f, 0)); Inst(AnnexMeshX.RoundBox(V(1.06f, 0.75f, 0.11f), 0.05f), pad, r, V(0, 0.4f, 0.93f));
        Inst(AnnexMeshX.RoundBox(V(0.86f, 0.12f, 1.25f), 0.055f), pink, r, V(0, 0.425f, -0.22f)); Inst(AnnexMeshX.RoundBox(V(0.88f, 0.05f, 0.2f), 0.022f), dot, r, V(0, 0.475f, 0.33f)); Inst(AnnexMeshX.RoundBox(V(0.58f, 0.13f, 0.34f), 0.06f), pink, r, V(0, 0.47f, 0.66f));
        for (int i = 0; i < 20; i++) Ball(r, V((i % 4 - 1.5f) * 0.19f + i / 4 % 2 * 0.09f, 0.4835f, -0.76f + i / 4 * 0.24f), 0.022f, dot, V(1, 0.12f, 1));
    }

    /// <summary>A dollhouse with its front off: two floors, four rooms, small furniture, a family of three.</summary>
    static void Dollhouse(Node3D r)
    {
        var w = C(0.82f, 0.76f, 0.66f, 0.95f); var roof = C(0.5f, 0.22f, 0.18f, 0.95f); var fl = AnnexKit.Mat("wood.jpg"); var pap = new[] { C(0.62f, 0.7f, 0.74f), C(0.76f, 0.66f, 0.58f), C(0.66f, 0.73f, 0.6f), C(0.76f, 0.62f, 0.66f) };
        Box(r, V(0, 0.02f, 0), V(0.96f, 0.04f, 0.42f), fl); Box(r, V(0, 0.36f, 0), V(0.86f, 0.02f, 0.36f), fl); Box(r, V(0, 0.69f, 0), V(0.92f, 0.02f, 0.38f), fl);
        foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.44f, 0.36f, 0), V(0.02f, 0.64f, 0.36f), w); Box(r, V(0, 0.36f, 0.19f), V(0.9f, 0.64f, 0.02f), w);
        for (int i = 0; i < 4; i++) { float x = (i % 2 - 0.5f) * 0.43f, y = 0.04f + i / 2 * 0.33f; Box(r, V(x, y + 0.155f, 0.177f), V(0.41f, 0.31f, 0.004f), pap[i]); } foreach (float y in new[] { 0.195f, 0.525f }) Box(r, V(0, y, 0.03f), V(0.014f, 0.3f, 0.29f), w);
        foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.245f, 0.845f, 0), V(0.58f, 0.02f, 0.44f), roof, V(0, 0, -s * 32)); Inst(new PrismMesh { Size = V(0.88f, 0.28f, 0.02f) }, w, r, V(0, 0.84f, 0.17f)); Box(r, V(0.25f, 0.95f, 0.05f), V(0.07f, 0.2f, 0.07f), roof);
        void Doll(float x, float y, float z, float h, StandardMaterial3D c) { Cyl(r, V(x, y + h * 0.35f, z), h * 0.16f, h * 0.7f, c, null, 12, h * 0.08f); Ball(r, V(x, y + h * 0.83f, z), h * 0.14f, C(0.85f, 0.68f, 0.55f)); Ball(r, V(x, y + h * 0.88f, z + h * 0.03f), h * 0.145f, C(0.12f, 0.08f, 0.06f)); }
        Doll(-0.3f, 0.04f, -0.02f, 0.15f, C(0.3f, 0.4f, 0.55f)); Doll(-0.2f, 0.04f, 0.02f, 0.14f, C(0.65f, 0.3f, 0.32f)); Doll(0.14f, 0.37f, -0.06f, 0.1f, C(0.72f, 0.5f, 0.55f));
        Box(r, V(-0.12f, 0.075f, 0.09f), V(0.13f, 0.07f, 0.08f), pap[0]); Box(r, V(0.2f, 0.1f, 0.04f), V(0.14f, 0.012f, 0.1f), fl); foreach (int s in new[] { -1, 1 }) Box(r, V(0.2f + s * 0.055f, 0.067f, 0.04f), V(0.012f, 0.054f, 0.08f), fl);
        Box(r, V(0.3f, 0.4f, 0.09f), V(0.1f, 0.05f, 0.16f), pap[3]); Box(r, V(-0.3f, 0.4f, 0.09f), V(0.15f, 0.05f, 0.16f), pap[1]); Box(r, V(-0.1f, 0.45f, 0.13f), V(0.07f, 0.15f, 0.06f), fl);
    }

    /// <summary>The craft table's top: clay animals half made, tools, a board, building blocks. Stands on a table (y 0 = its top).</summary>
    static void Clay(Node3D r)
    {
        Box(r, V(0, 0.006f, 0), V(0.44f, 0.012f, 0.3f), C(0.6f, 0.62f, 0.6f, 0.95f)); var c = new[] { C(0.55f, 0.35f, 0.26f, 0.98f), C(0.35f, 0.5f, 0.56f, 0.98f), C(0.72f, 0.6f, 0.3f, 0.98f) };
        Blob(r, V(-0.12f, 0.04f, 0.04f), 0.035f, c[0], V(1.2f, 0.8f, 1), 3, 0.12f); Ball(r, V(0.05f, 0.036f, 0), 0.022f, c[1], V(1.6f, 1, 1)); Ball(r, V(0.09f, 0.055f, 0), 0.014f, c[1]); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Cyl(r, V(0.05f + a * 0.02f, 0.02f, b * 0.012f), 0.006f, 0.018f, c[1], null, 8);
        Tube(r, new[] { V(-0.02f, 0.02f, -0.09f), V(0.04f, 0.02f, -0.1f), V(0.08f, 0.022f, -0.07f), V(0.12f, 0.02f, -0.1f) }, t => 0.009f - 0.005f * t, c[2], 20, 9); Rod(r, V(-0.17f, 0.018f, -0.1f), V(-0.08f, 0.018f, -0.12f), 0.005f, AnnexKit.Mat("wood.jpg"));
        for (int i = 0; i < 6; i++) Inst(AnnexMeshX.RoundBox(V(0.04f, 0.04f, 0.04f), 0.004f), c[i % 3], r, V(0.29f + (i < 3 ? i : i - 3 + 0.5f) * 0.043f - (i == 5 ? 0.0645f : 0), 0.02f + (i < 3 ? 0 : i == 5 ? 0.082f : 0.041f), 0.05f), V(0, i * 9 - 20, 0));
    }

    static void Chest(Node3D r)
    {
        var w = C(0.78f, 0.74f, 0.68f, 0.95f); var f = C(0.7f, 0.65f, 0.59f, 0.95f); Inst(AnnexMeshX.RoundBox(V(0.9f, 0.86f, 0.44f), 0.03f), w, r, V(0, 0.43f, 0));
        for (int i = 0; i < 3; i++) { float y = 0.17f + i * 0.26f; Inst(AnnexMeshX.RoundBox(V(0.8f, 0.22f, 0.03f), 0.012f), f, r, V(0, y, -0.222f)); foreach (int s in new[] { -1, 1 }) Ball(r, V(s * 0.22f, y + 0.02f, -0.25f), 0.02f, w); Box(r, V(0, y - 0.045f, -0.2385f), V(0.17f, 0.045f, 0.004f), Paper); for (int k = 0; k < 9; k++) if (k * 5 % 7 != i) Ball(r, V(-0.064f + k * 0.016f, y - 0.052f + k % 2 * 0.009f, -0.241f), 0.0026f, Dark); }
    }

    static void Wardrobe(Node3D r)
    {
        var w = C(0.78f, 0.74f, 0.68f, 0.95f); var f = C(0.7f, 0.65f, 0.59f, 0.95f); Inst(AnnexMeshX.RoundBox(V(1.0f, 1.75f, 0.52f), 0.035f), w, r, V(0, 0.875f, 0));
        foreach (int s in new[] { -1, 1 }) { Inst(AnnexMeshX.RoundBox(V(0.45f, 1.6f, 0.03f), 0.014f), f, r, V(s * 0.232f, 0.9f, -0.262f)); Ball(r, V(s * 0.05f, 0.85f, -0.29f), 0.02f, w); } Box(r, V(0.232f, 1.25f, -0.2785f), V(0.18f, 0.06f, 0.004f), Paper); for (int k = 0; k < 9; k++) Ball(r, V(0.17f + k * 0.0155f, 1.24f + k % 2 * 0.011f, -0.281f), 0.0028f, Dark);
    }

    /// <summary>Braille picture books, fat pages, one open. Lies on a table or a floor.</summary>
    static void Braille(Node3D r)
    {
        var c = new[] { C(0.4f, 0.5f, 0.42f), C(0.62f, 0.36f, 0.3f), C(0.32f, 0.4f, 0.55f) }; for (int i = 0; i < 3; i++) { Inst(AnnexMeshX.RoundBox(V(0.22f, 0.035f, 0.27f), 0.006f), c[i], r, V(-0.2f, 0.0175f + i * 0.0355f, i * 0.01f), V(0, i * 11 - 8, 0)); Box(r, V(-0.2f, 0.0175f + i * 0.0355f, i * 0.01f), V(0.21f, 0.026f, 0.274f), Paper, V(0, i * 11 - 8, 0)); }
        foreach (int s in new[] { -1, 1 }) { Box(r, V(0.12f + s * 0.1f, 0.012f, 0), V(0.2f, 0.016f, 0.25f), Paper, V(0, 0, s * 3)); for (int y = 0; y < 7; y++) for (int x = 0; x < 9; x++) if ((x * 7 + y * 5 + s) % 4 != 0) Ball(r, V(0.12f + s * 0.1f - 0.072f + x * 0.018f, 0.0215f + s * (x - 4) * 0.00094f, -0.09f + y * 0.03f), 0.0017f, Paper); }
    }

    /// <summary>Her eight stuffed animals: 0-2 cats, 3-4 dogs, 5 a giraffe, 6 a dolphin, 7 a panda.</summary>
    static void Plush(Node3D r, int k)
    {
        var (a, b) = k switch { 0 => (C(0.35f, 0.33f, 0.32f, 1), Paper), 1 => (C(0.72f, 0.45f, 0.22f, 1), Paper), 2 => (C(0.85f, 0.82f, 0.76f, 1), C(0.7f, 0.5f, 0.5f, 1)), 3 => (C(0.5f, 0.33f, 0.2f, 1), C(0.78f, 0.66f, 0.5f, 1)), 4 => (C(0.8f, 0.76f, 0.66f, 1), C(0.4f, 0.28f, 0.2f, 1)), 5 => (C(0.82f, 0.64f, 0.3f, 1), C(0.45f, 0.27f, 0.13f, 1)), 6 => (C(0.38f, 0.5f, 0.6f, 1), C(0.8f, 0.83f, 0.84f, 1)), _ => (C(0.88f, 0.87f, 0.84f, 1), C(0.07f, 0.07f, 0.075f, 1)) };
        var eye = C(0.02f, 0.02f, 0.02f, 0.3f);
        if (k == 6)
        {
            Tube(r, new[] { V(0, 0.07f, -0.15f), V(0, 0.09f, -0.05f), V(0, 0.09f, 0.06f), V(0, 0.06f, 0.17f) }, t => 0.012f + 0.052f * Mathf.Sin(Mathf.Min(1, t * 1.25f + 0.12f) * 2.6f), a, 24, 16); Ball(r, V(0, 0.062f, -0.02f), 0.05f, b, V(0.9f, 0.8f, 1.7f)); Ball(r, V(0, 0.07f, -0.155f), 0.02f, a, V(0.9f, 0.7f, 1.7f));
            Inst(new PrismMesh { Size = V(0.06f, 0.055f, 0.012f) }, a, r, V(0, 0.155f, 0.02f), V(0, 90, 0)); foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * 0.065f, 0.05f, -0.02f), 0.03f, a, V(1.4f, 0.3f, 0.8f)); Ball(r, V(s * 0.04f, 0.06f, 0.185f), 0.032f, a, V(1.4f, 0.3f, 0.8f)); Ball(r, V(s * 0.041f, 0.1f, -0.1f), 0.006f, eye); } return;
        }
        float nk = k == 5 ? 0.13f : 0; Ball(r, V(0, 0.075f, 0.01f), 0.07f, a, V(1, 1.1f, 0.95f)); Ball(r, V(0, 0.07f, -0.03f), 0.045f, k == 5 ? a : b, V(1, 1.1f, 0.8f)); if (nk > 0) Rod(r, V(0, 0.12f, 0), V(0, 0.3f, -0.03f), 0.03f, a, 0.022f);
        var h = V(0, 0.18f + nk, -0.02f - nk * 0.15f); Ball(r, h, 0.055f, a); Ball(r, h + V(0, -0.016f, -0.045f), 0.026f, k == 1 || k == 2 || k == 7 ? a : b, V(1.1f, 0.8f, k is 3 or 4 or 5 ? 1.4f : 1)); Ball(r, h + V(0, -0.006f, k is 3 or 4 or 5 ? -0.08f : -0.07f), 0.0075f, eye, V(1.3f, 0.8f, 1));
        foreach (int s in new[] { -1, 1 })
        {
            if (k == 7) Ball(r, h + V(s * 0.02f, 0.01f, -0.043f), 0.0145f, b, V(0.9f, 1.2f, 0.7f)); Ball(r, h + V(s * 0.02f, 0.012f, -0.0535f), 0.0062f, k == 7 ? Paper : eye);
            if (k < 3) Inst(new PrismMesh { Size = V(0.036f, 0.042f, 0.012f) }, a, r, h + V(s * 0.032f, 0.055f, 0), V(0, 0, -s * 16)); else if (k < 5) Ball(r, h + V(s * 0.054f, 0.004f, 0.004f), 0.024f, k == 3 ? a : b, V(0.45f, 1.5f, 0.9f)); else Ball(r, h + V(s * 0.042f, 0.042f, 0.005f), 0.018f, k == 7 ? b : a, V(1.1f, 1, 0.5f));
            Ball(r, V(s * 0.064f, 0.1f, -0.022f), 0.024f, k == 7 ? b : a, V(0.9f, 1.8f, 1)); Ball(r, V(s * 0.045f, 0.024f, -0.066f), 0.027f, k == 7 ? b : a, V(0.95f, 0.85f, 1.7f)); if (k == 5) { Rod(r, h + V(s * 0.016f, 0.045f, 0), h + V(s * 0.02f, 0.085f, 0), 0.004f, b); Ball(r, h + V(s * 0.02f, 0.088f, 0), 0.007f, b); }
        }
        if (k < 3) Tube(r, new[] { V(0.02f, 0.03f, 0.06f), V(0.08f, 0.03f, 0.08f), V(0.1f, 0.06f, 0.04f) }, t => 0.012f - 0.004f * t, a, 12, 8); if (k == 5) for (int i = 0; i < 9; i++) Ball(r, V(Mathf.Cos(i * 2.4f) * 0.062f, 0.06f + i * 0.012f, 0.01f + Mathf.Sin(i * 2.4f) * 0.055f), 0.014f, b, V(1, 1, 1));
    }

    // ---------------------------------------------------------------- 135

    /// <summary>The growth, 1.2 m across at full size: a heap of bark, burls, fungus and leaves run into one another round nothing you can see.</summary>
    static void Growth(Node3D r)
    {
        var rng = new Random(135); float F() => (float)rng.NextDouble();
        var bark = C(0.24f, 0.17f, 0.1f, 1); var burl = C(0.34f, 0.24f, 0.14f, 1); var moss = C(0.19f, 0.26f, 0.09f, 1); var flesh = C(0.52f, 0.38f, 0.27f, 0.85f); var cap = C(0.55f, 0.33f, 0.16f, 0.85f); var pale = C(0.74f, 0.68f, 0.53f, 0.95f); var mold = C(0.42f, 0.46f, 0.4f, 1); var leaf = C(0.16f, 0.3f, 0.08f, 0.95f);
        Vector3 On(float a, float e, float d) => V(Mathf.Cos(a) * Mathf.Cos(e) * d, 0.42f + Mathf.Sin(e) * d * 0.92f, Mathf.Sin(a) * Mathf.Cos(e) * d);
        var lumps = GrowthLumps(F);
        Inst(Mass(V(0, 0.42f, 0), V(0.43f, 0.39f, 0.43f), lumps, bark.AlbedoColor, moss.AlbedoColor, 135, 0.03f), MassMat(), r);
        for (int i = 0; i < 26; i++)            // shelf fungus and toadstools
        {
            float a = F() * 6.28f, e = F() * 1.2f - 0.25f; var p = On(a, e, 0.5f); var o = V(Mathf.Cos(a), 0, Mathf.Sin(a));
            if (i % 2 == 0) { float s = 0.05f + F() * 0.05f; Ball(r, p, s, cap, V(1.3f, 0.28f, 1.3f)); Ball(r, p + V(0, -0.007f, 0), s * 0.95f, pale, V(1.3f, 0.24f, 1.3f)); }
            else { var t = p + o * 0.05f + V(0, 0.09f + F() * 0.05f, 0); Tube(r, new[] { p, p + o * 0.04f + V(0, 0.03f, 0), t }, _ => 0.009f, pale, 10, 8); Ball(r, t, 0.028f + F() * 0.014f, cap, V(1, 0.6f, 1)); }
        }
        for (int i = 0; i < 13; i++)            // roots feeling their way out over the floor
        {
            float a = i * Mathf.Tau / 13 + F() * 0.3f, l = 0.55f + F() * 0.2f; var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); var sd = V(-d.Z, 0, d.X) * (F() * 0.2f - 0.1f);
            Tube(r, new[] { d * 0.3f + V(0, 0.24f, 0), d * 0.44f + sd + V(0, 0.06f, 0), d * l + sd * 1.8f + V(0, 0.012f, 0) }, t => 0.034f - 0.026f * t, i % 3 == 0 ? moss : bark, 16, 9);
        }
        for (int i = 0; i < 24; i++) { float a = F() * 6.28f, e = 0.15f + F() * 1.2f; var p = On(a, e, 0.47f); var d = (p - V(0, 0.3f, 0)).Normalized(); var t = p + d * (0.12f + F() * 0.14f); Rod(r, p, t, 0.005f, moss, 0.002f); for (int k = 0; k < 4; k++) Ball(r, p.Lerp(t, 0.4f + k * 0.2f) + V(F() - 0.5f, F() * 0.4f, F() - 0.5f) * 0.05f, 0.022f, leaf, V(1.4f, 0.2f, 0.8f)); }
    }

    static float Hash(int x, int y, int z, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + s * 974711); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
    /// <summary>Smooth 0..1 noise with no engine object behind it (the mesher calls it from many threads).</summary>
    static float Noise(Vector3 p, int s)
    {
        int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y), z = Mathf.FloorToInt(p.Z); float fx = p.X - x, fy = p.Y - y, fz = p.Z - z; fx *= fx * (3 - 2 * fx); fy *= fy * (3 - 2 * fy); fz *= fz * (3 - 2 * fz);
        float L(int a, int b) => Mathf.Lerp(Hash(x, y + a, z + b, s), Hash(x + 1, y + a, z + b, s), fx);
        return Mathf.Lerp(Mathf.Lerp(L(0, 0), L(1, 0), fy), Mathf.Lerp(L(0, 1), L(1, 1), fy), fz);
    }
    static System.Collections.Generic.List<(Vector3, Vector3, Color)> GrowthLumps(Func<float> F)
    {
        // (the materials' colours, not these numbers: Solid shifts them to suit its texture)
        Color bark = C(0.24f, 0.17f, 0.1f, 1).AlbedoColor, burl = C(0.34f, 0.24f, 0.14f, 1).AlbedoColor, moss = C(0.19f, 0.26f, 0.09f, 1).AlbedoColor, flesh = C(0.52f, 0.38f, 0.27f, 0.85f).AlbedoColor, mold = C(0.42f, 0.46f, 0.4f, 1).AlbedoColor; var mats = new[] { bark, burl, moss, bark, flesh, burl, mold };
        Vector3 On(float a, float e, float d) => V(Mathf.Cos(a) * Mathf.Cos(e) * d, 0.42f + Mathf.Sin(e) * d * 0.92f, Mathf.Sin(a) * Mathf.Cos(e) * d);
        var lumps = new System.Collections.Generic.List<(Vector3, Vector3, Color)>();
        for (int i = 0; i < 40; i++) { float a = i * 2.39996f, e = Mathf.Asin(Mathf.Clamp(1 - (i + 0.5f) / 40 * 1.75f, -0.75f, 1)); var p = On(a, e, 0.36f + F() * 0.05f); float s = 0.07f + F() * 0.09f; lumps.Add((p with { Y = Mathf.Max(p.Y, 0.06f) }, V(s * (1 + F() * 0.35f), s * (0.8f + F() * 0.3f), s * (1 + F() * 0.35f)), mats[i % mats.Length])); }
        return lumps;
    }
    // the masses take 0.1-0.2 s each to shape, and it is all plain arithmetic: started while the map is generated (Annex.Specs), by seed
    static readonly System.Collections.Generic.Dictionary<int, System.Threading.Tasks.Task<AnnexSdf.Data>> Early = new();
    internal static void PreloadGrowth()
    {
        if (Early.ContainsKey(135)) return; var rng = new Random(135); var lumps = GrowthLumps(() => (float)rng.NextDouble()); var skin = C(0.24f, 0.17f, 0.1f, 1).AlbedoColor; var top = C(0.19f, 0.26f, 0.09f, 1).AlbedoColor;
        Early[135] = System.Threading.Tasks.Task.Run(() => MassData(V(0, 0.42f, 0), V(0.43f, 0.39f, 0.43f), lumps, skin, top, 135, 0.03f, 0.014f));
    }
    internal static void PreloadMound(System.Collections.Generic.List<(Vector3, Vector3, Color)> lumps, Color skin, Color top)
    { if (!Early.ContainsKey(1290)) Early[1290] = System.Threading.Tasks.Task.Run(() => MassData(V(0, 0.17f, 0), V(0.62f, 0.33f, 0.54f), lumps, skin, top, 1290, 0.028f, 0.018f)); }

    internal static StandardMaterial3D MassMat() => new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f, MetallicSpecular = 0.2f };
    /// <summary>One grown-together lump of living stuff: a core and its swellings melted into each other, wrinkled bark over it, dark in the folds and mossy where it faces up.</summary>
    internal static ArrayMesh Mass(Vector3 c, Vector3 r, System.Collections.Generic.List<(Vector3 c, Vector3 r, Color col)> lumps, Color skin, Color top, int seed, float wrinkle, float cell = 0.014f) =>
        AnnexSdf.Build(Early.TryGetValue(seed, out var early) ? early.Result : MassData(c, r, lumps, skin, top, seed, wrinkle, cell));
    static AnnexSdf.Data MassData(Vector3 c, Vector3 r, System.Collections.Generic.List<(Vector3 c, Vector3 r, Color col)> lumps, Color skin, Color top, int seed, float wrinkle, float cell)
    {
        var ls = lumps.ToArray();
        float Smooth(Vector3 p) { float d = AnnexSdf.Ellipsoid(p, c, r); foreach (var l in ls) if ((p - l.c).Length() < l.r.X + 0.2f) d = AnnexSdf.SMin(d, AnnexSdf.Ellipsoid(p, l.c, l.r), 0.045f); return d; }
        float Fold(Vector3 p) { float a = Mathf.Abs(Noise(p * 9, seed) * 2 - 1), b = Mathf.Abs(Noise(p * 21, seed + 1) * 2 - 1); return a * 0.65f + b * 0.35f; }       // 0 in a crease
        float Sdf(Vector3 p) { float d = Smooth(p); return Mathf.Abs(d) > 0.09f ? d : d - (Fold(p) - 0.4f) * wrinkle; }
        Color Col(Vector3 p)
        {
            var q = skin; float w = 0.35f; foreach (var l in ls) { float g = 1 - (p - l.c).Length() / (l.r.X * 1.45f); if (g <= 0) continue; g *= g * 3; q = q.Lerp(l.col, g / (w + g)); w += g; }
            float up = AnnexSdf.Ellipsoid(p + Vector3.Up * 0.02f, c, r) - AnnexSdf.Ellipsoid(p, c, r); q = q.Lerp(top, Mathf.Clamp((up * 50 - 0.55f) * 2, 0, 1) * Mathf.SmoothStep(0.4f, 0.65f, Noise(p * 7, seed + 2)));
            float f = Mathf.Clamp(Fold(p) * 2.6f, 0, 1); q *= Mathf.Lerp(0.28f, 1.08f, f) * (0.8f + 0.4f * Noise(p * 45, seed + 3)); q.A = 1; return q.Clamp();
        }
        var lo = c - r; var hi = c + r; foreach (var l in ls) { lo = lo.Min(l.c - l.r); hi = hi.Max(l.c + l.r); }
        var m = Vector3.One * (wrinkle + 0.06f); return AnnexSdf.Compute(Sdf, Col, new Aabb(lo - m, hi - lo + m * 2), cell);
    }

    /// <summary>A harvesting vat: a steel pot with a glass band, stirrer, valves, a hose. 0.9 m across.</summary>
    static void Vat(Node3D r)
    {
        var broth = C(0.36f, 0.4f, 0.2f, 0.7f); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Rod(r, V(a * 0.28f, 0, b * 0.28f), V(a * 0.26f, 0.3f, b * 0.26f), 0.025f, Steel);
        Cyl(r, V(0, 0.4f, 0), 0.42f, 0.32f, Steel, null, 40, 0.42f); Cyl(r, V(0, 0.7f, 0), 0.385f, 0.3f, broth, null, 40); Cyl(r, V(0, 0.71f, 0), 0.415f, 0.3f, Glass(0.2f), null, 40); Cyl(r, V(0, 0.95f, 0), 0.42f, 0.18f, Steel, null, 40);
        Inst(new SphereMesh { Radius = 0.41f, Height = 0.4f, IsHemisphere = true, RadialSegments = 40 }, Steel, r, V(0, 1.03f, 0), null, V(1, 0.55f, 1)); Cyl(r, V(0, 1.34f, 0), 0.09f, 0.2f, Dark, null, 24);
        for (int i = 0; i < 4; i++) Torus(r, V(0, 0.565f + (i / 2) * 0.29f + i % 2 * 0.006f, 0), 0.42f, 0.012f, Steel); Tube(r, new[] { V(0.3f, 1.16f, 0), V(0.5f, 1.2f, 0), V(0.56f, 0.8f, 0), V(0.52f, 0.02f, 0) }, _ => 0.022f, Dark, 24, 10);
        Cyl(r, V(0, 0.42f, -0.43f), 0.05f, 0.05f, Paper, V(90, 0, 0), 24); Torus(r, V(-0.2f, 0.34f, -0.42f), 0.045f, 0.008f, C(0.6f, 0.12f, 0.1f), V(90, 0, 0)); Rod(r, V(-0.2f, 0.34f, -0.36f), V(-0.2f, 0.34f, -0.42f), 0.012f, Steel);
    }

    /// <summary>The cleaning robot: tracks, a tank, a jointed arm ("Arm") with the nozzle ("Nozzle") toward -z, a camera on a stalk, a trailing hose.</summary>
    static void Robot(Node3D r)
    {
        var ye = C(0.72f, 0.55f, 0.12f, 0.7f); var rub = C(0.07f, 0.07f, 0.075f, 0.95f);
        foreach (int s in new[] { -1, 1 }) { Inst(AnnexMeshX.RoundBox(V(0.12f, 0.19f, 0.76f), 0.085f), rub, r, V(s * 0.25f, 0.1f, 0)); for (int i = 0; i < 4; i++) Cyl(r, V(s * 0.312f, 0.1f, -0.26f + i * 0.175f), 0.055f, 0.012f, Steel, V(0, 0, 90), 20); }
        Inst(AnnexMeshX.RoundBox(V(0.4f, 0.17f, 0.62f), 0.03f), ye, r, V(0, 0.22f, 0.02f)); Cyl(r, V(0, 0.4f, 0.14f), 0.14f, 0.36f, Steel, V(0, 0, 90), 28); for (int i = 0; i < 3; i++) Box(r, V(-0.12f + i * 0.12f, 0.308f, -0.22f), V(0.05f, 0.006f, 0.05f), i == 1 ? rub : Paper);
        var a = Sub(r, "Arm", V(0, 0.32f, -0.12f)); Cyl(a, V(0, 0.02f, 0), 0.07f, 0.06f, Steel, null, 24); Rod(a, V(0, 0.04f, 0), V(0, 0.36f, -0.08f), 0.027f, ye); Ball(a, V(0, 0.36f, -0.08f), 0.04f, Steel); Rod(a, V(0, 0.36f, -0.08f), V(0, 0.3f, -0.42f), 0.022f, ye); var n = Sub(a, "Nozzle", V(0, 0.3f, -0.42f)); Cyl(n, V(0, 0, -0.05f), 0.024f, 0.12f, Steel, V(90, 0, 0), 18, 0.016f);
        Tube(r, new[] { V(0.1f, 0.4f, 0.2f), V(0.16f, 0.62f, 0), V(0.05f, 0.7f, -0.18f), V(0, 0.64f, -0.5f) }, _ => 0.012f, rub, 26, 8); Rod(r, V(-0.14f, 0.3f, -0.08f), V(-0.14f, 0.72f, -0.08f), 0.01f, Steel); Box(r, V(-0.14f, 0.75f, -0.1f), V(0.07f, 0.06f, 0.11f), rub); Cyl(r, V(-0.14f, 0.75f, -0.162f), 0.02f, 0.014f, C(0.2f, 0.3f, 0.4f, 0.25f), V(90, 0, 0), 18);
    }

    static void Drum(Node3D r)
    {
        var b = C(0.2f, 0.32f, 0.42f, 0.75f); Cyl(r, V(0, 0.44f, 0), 0.29f, 0.88f, b, null, 32); foreach (float y in new[] { 0.02f, 0.3f, 0.58f, 0.87f }) Torus(r, V(0, y, 0), 0.292f, 0.012f, b); Cyl(r, V(0.14f, 0.886f, 0), 0.035f, 0.02f, Dark, null, 16); Box(r, V(0, 0.44f, -0.291f), V(0.24f, 0.17f, 0.006f), Paper); Box(r, V(0, 0.49f, -0.2955f), V(0.2f, 0.035f, 0.004f), C(0.7f, 0.5f, 0.1f));
    }

    /// <summary>A wall panel with two big push buttons and a gauge: 0.5 x 0.4 m, back on z 0, facing -z.</summary>
    static void Panel(Node3D r)
    {
        Inst(AnnexMeshX.RoundBox(V(0.5f, 0.4f, 0.09f), 0.015f), C(0.4f, 0.42f, 0.4f, 0.8f), r, V(0, 0, -0.045f)); foreach (var (x, m) in new[] { (-0.13f, C(0.16f, 0.45f, 0.2f, 0.6f)), (0.13f, C(0.6f, 0.13f, 0.1f, 0.6f)) }) { Cyl(r, V(x, -0.07f, -0.095f), 0.05f, 0.014f, Dark, V(90, 0, 0), 24); Cyl(r, V(x, -0.07f, -0.108f), 0.036f, 0.024f, m, V(90, 0, 0), 24); }
        Cyl(r, V(0, 0.09f, -0.094f), 0.07f, 0.014f, Paper, V(90, 0, 0), 30); Torus(r, V(0, 0.09f, -0.1f), 0.07f, 0.006f, Dark, V(90, 0, 0)); Rod(r, V(0, 0.09f, -0.104f), V(0.035f, 0.125f, -0.104f), 0.0022f, C(0.7f, 0.1f, 0.08f));
    }
}
