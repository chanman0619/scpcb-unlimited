using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>SCP-167 again, closer to its article (user 2026-12-28): the cube of shiny white polymer with a door somebody bolted to it, what
/// the researchers have stood round it, and what has been left in its rooms. And SCP-175's hidden places: a line in a floor or a wall.</summary>
public static class AnnexModels20e
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static StandardMaterial3D Wood(float r, float g, float b) => AnnexKit.Mat("wood.jpg", new Color(r, g, b));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Brass => C(0.55f, 0.42f, 0.18f, 0.55f, 0.4f);
    static StandardMaterial3D Jute => C(0.62f, 0.5f, 0.31f, 1f);

    public static readonly string[] Lab = { "bag", "cone", "tins", "stool", "tangle" }, Wild = { "leaves", "branch", "stones", "sand", "bones" }, Old = { "jars", "idols", "candles", "bed", "sandals" }, Late = { "boots", "coat", "chair" };

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "cube167": Cube(r); return true;
            case "reel167": Reel(r); return true;
            case "camera167": Tripod(r); return true;
            case "ladder167": Ladder(r); return true;
            case "crates167": Crates(r); return true;
            case "lamp167": Lamp(r); return true;
            case "seam175": Seam(r, true); return true;
            case "crack175": Seam(r, false); return true;
        }
        if (!name.StartsWith("left167_")) return AnnexModels21.Make(name, r); Left(r, name[8..]); return true;
    }

    // ---------------------------------------------------------------- the polymer

    static StandardMaterial3D? _plastic;
    /// <summary>White, and shiny, and not quite flat: poured, not cut. The pattern comes round every 5 m, so it carries on from slab to slab and room to room.</summary>
    public static StandardMaterial3D Plastic
    {
        get
        {
            if (_plastic != null) return _plastic; var wave = new FastNoiseLite { Seed = 167, Frequency = 0.012f, FractalOctaves = 2 }; var bump = wave.GetSeamlessImage(256, 256); bump.Convert(Image.Format.Rgba8); bump.BumpMapToNormalMap(1.6f); bump.GenerateMipmaps();
            var smear = new FastNoiseLite { Seed = 9, Frequency = 0.02f, FractalOctaves = 4 }.GetSeamlessImage(256, 256); var col = Image.CreateEmpty(256, 256, false, Image.Format.Rgb8); var rough = Image.CreateEmpty(256, 256, false, Image.Format.Rgb8); for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) { float v = smear.GetPixel(x, y).R, k = 0.955f + 0.045f * v, q = 0.16f + 0.26f * v; col.SetPixel(x, y, new Color(k, k, k)); rough.SetPixel(x, y, new Color(q, q, q)); } col.GenerateMipmaps(); rough.GenerateMipmaps();
            return _plastic = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.832f, 0.845f), AlbedoTexture = ImageTexture.CreateFromImage(col), RoughnessTexture = ImageTexture.CreateFromImage(rough), Roughness = 1, MetallicSpecular = 0.55f, NormalEnabled = true, NormalTexture = ImageTexture.CreateFromImage(bump), NormalScale = 0.35f, Uv1Triplanar = true, Uv1WorldTriplanar = true, Uv1Scale = Vector3.One * 0.2f };
        }
    }

    /// <summary>A quarter-round, hollow side out, filling the corner between two faces: along +x from 0 to len, the faces being y 0 and z 0.</summary>
    public static ArrayMesh Cove(float len, float r)
    {
        const int N = 7; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); (Vector3 p, Vector3 n) P(int i, float x) { float a = Mathf.Pi / 2 * i / N; var c = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a)); return (new Vector3(x, r - r * c.Y, r - r * c.Z), c); }
        for (int i = 0; i < N; i++) { var (a, na) = P(i, 0); var (b, nb) = P(i, len); var (c, nc) = P(i + 1, len); var (d, nd) = P(i + 1, 0); foreach (var (p, n) in new[] { (a, na), (c, nc), (b, nb), (a, na), (d, nd), (c, nc) }) { st.SetNormal(n); st.SetUV(new Vector2(p.X, p.Y)); st.AddVertex(p); } }
        return st.Commit();
    }

    /// <summary>10 m a side, every edge rounded over as if it had come out of a mould; no seam, no join. The door frame is ours, or somebody's: bolted through it, and it has crazed round the bolts.</summary>
    static void Cube(Node3D r)
    {
        const float R = 0.16f, E = 5 - R; var p = Plastic;
        On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 }) Box(n, V(s * 4.95f, E / 2 + 2.5f - R / 2, 0), V(0.1f, 10 - R, 2 * E), p); Box(n, V(0, 5 - R / 2, 4.95f), V(2 * E, 10 - R, 0.1f), p); Box(n, V(0, 9.95f, 0), V(2 * E, 0.1f, 2 * E), p); float w = E - 0.75f; foreach (int s in new[] { -1, 1 }) Box(n, V(s * (0.75f + w / 2), 5 - R / 2, -4.95f), V(w, 10 - R, 0.1f), p); Box(n, V(0, (2.45f + 10 - R) / 2, -4.95f), V(1.5f, 10 - R - 2.45f, 0.1f), p);
            foreach (int a in new[] { -1, 1 }) { foreach (int b in new[] { -1, 1 }) { Cyl(n, V(a * E, 5 - R / 2, b * E), R, 10 - R, p, null, 28); BallHi(n, V(a * E, 10 - R, b * E), R, p); } Cyl(n, V(0, 10 - R, a * E), R, 2 * E, p, V(0, 0, 90), 28); Cyl(n, V(a * E, 10 - R, 0), R, 2 * E, p, V(90, 0, 0), 28); }
        });
        On(r, "", n =>
        {
            // the frame: heavy angle, big bolts, a black gasket squeezed out behind it
            var m = Metal(0.44f); var rub = C(0.05f, 0.05f, 0.055f, 0.8f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.85f, 1.3f, -5.045f), V(0.2f, 2.6f, 0.09f), 0.008f, m); RBox(n, V(s * 0.955f, 1.31f, -5.008f), V(0.03f, 2.66f, 0.03f), 0.01f, rub); for (int i = 0; i < 7; i++) { var at = V(s * 0.88f, 0.17f + i * 0.375f, -5.093f); Cyl(n, at, 0.034f, 0.008f, Metal(0.6f), V(90, 0, 0), 20); BoltZ(n, at + V(0, 0, -0.012f), 0.022f, Steel); } }
            RBox(n, V(0, 2.587f, -5.045f), V(1.9f, 0.306f, 0.09f), 0.008f, m); RBox(n, V(0, 2.75f, -5.008f), V(1.94f, 0.03f, 0.03f), 0.01f, rub); for (int i = 0; i < 6; i++) { var at = V(-0.7f + i * 0.28f, 2.64f, -5.093f); Cyl(n, at, 0.034f, 0.008f, Metal(0.6f), V(90, 0, 0), 20); BoltZ(n, at + V(0, 0, -0.012f), 0.022f, Steel); }
            // gussets off the frame on to the face, where it didn't trust the first lot
            foreach (int s in new[] { -1, 1 }) foreach (float y in new[] { 0.5f, 1.95f }) { RBox(n, V(s * 1.13f, y, -5.012f), V(0.36f, 0.16f, 0.02f), 0.005f, Metal(0.6f)); foreach (float x in new[] { 1.05f, 1.24f }) BoltZ(n, V(s * x, y, -5.028f), 0.017f, Steel); }
            // crazing round them: hairlines
            var g = new Random(167); var hair = C(0.5f, 0.51f, 0.53f, 0.8f); foreach (int s in new[] { -1, 1 }) foreach (float y in new[] { 0.5f, 1.95f }) for (int i = 0; i < 9; i++) { var a = V(s * 1.31f, y + ((float)g.NextDouble() - 0.5f) * 0.14f, -5.0008f); float d = ((float)g.NextDouble() - 0.5f) * 1.9f; for (int k = 0; k < 4; k++) { d += ((float)g.NextDouble() - 0.5f) * 0.9f; float l = 0.03f + (float)g.NextDouble() * 0.06f; var b = a + V(s * Mathf.Cos(d) * l, Mathf.Sin(d) * l, 0); Rod(n, a, b, 0.0016f - k * 0.0003f, hair); a = b; } }
            // angle iron round its foot, bolted to the floor: it isn't fixed to anything else
            var y0 = AnnexKit.Mat("metal3.jpg", new Color(0.45f, 0.45f, 0.44f)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 5.03f, 0.06f, 0), V(0.05f, 0.12f, 10.1f), 0.004f, y0); RBox(n, V(s * 5.11f, 0.007f, 0), V(0.16f, 0.014f, 10.1f), 0.003f, y0); for (int i = 0; i < 9; i++) Cyl(n, V(s * 5.13f, 0.018f, -4.6f + i * 1.15f), 0.018f, 0.014f, Steel, null, 6); RBox(n, V(s * 3.1f, 0.06f, -5.03f), V(3.6f, 0.12f, 0.05f), 0.004f, y0); RBox(n, V(s * 3.1f, 0.007f, -5.11f), V(3.6f, 0.014f, 0.16f), 0.003f, y0); for (int i = 0; i < 4; i++) Cyl(n, V(s * (1.6f + i * 1.0f), 0.018f, -5.13f), 0.018f, 0.014f, Steel, null, 6); }
            // a surveyor's staff up one corner, red and white, a metre to a pair
            for (int i = 0; i < 20; i++) Box(n, V(4.6f, 0.13f + 0.25f + i * 0.49f, -5.012f), V(0.09f, 0.49f, 0.024f), i % 2 == 0 ? C(0.62f, 0.06f, 0.05f, 0.7f) : C(0.85f, 0.85f, 0.82f, 0.7f));
            // targets stuck on it for the survey, and pencilled rings where they tried to take a piece
            foreach (var (x, y) in new[] { (-4.3f, 1.6f), (-1.9f, 3.6f), (2.4f, 3.6f), (-4.3f, 6.2f), (0f, 6.2f), (3.7f, 6.4f), (-2.2f, 8.8f), (2.4f, 8.8f) }) { Box(n, V(x, y, -5.003f), V(0.15f, 0.15f, 0.006f), C(0.9f, 0.9f, 0.88f, 0.9f)); for (int q = 0; q < 2; q++) Box(n, V(x + (q == 0 ? -0.031f : 0.031f), y + (q == 0 ? 0.031f : -0.031f), -5.009f), V(0.062f, 0.062f, 0.006f), C(0.04f, 0.04f, 0.04f, 0.9f)); }
            var pen = C(0.12f, 0.2f, 0.5f, 0.9f); foreach (var (x, y) in new[] { (2.1f, 1.25f), (2.55f, 1.45f), (2.95f, 1.2f), (2.5f, 1.02f) }) { Torus(n, V(x, y, -5.0005f), 0.065f, 0.0028f, pen, V(90, 0, 0)); for (int i = 0; i < 3; i++) Rod(n, V(x - 0.025f + i * 0.018f, y - 0.02f, -5.0006f), V(x - 0.012f + i * 0.018f, y + 0.02f + i * 0.004f, -5.0006f), 0.001f, C(0.45f, 0.46f, 0.48f, 0.8f)); Tube(n, new[] { V(x + 0.09f, y + 0.05f, -5.0005f), V(x + 0.11f, y + 0.03f, -5.0005f), V(x + 0.17f, y + 0.09f, -5.0005f) }, _ => 0.0022f, pen, 6, 6); }
        });
    }

    // ---------------------------------------------------------------- what stands round it

    /// <summary>The search teams' line: four kilometres on a drum, in a stand with a crank. The axle lies along x.</summary>
    static void Reel(Node3D r) => On(r, "", n =>
    {
        var y = C(0.6f, 0.45f, 0.08f, 0.75f); foreach (int s in new[] { -1, 1 }) { foreach (int k in new[] { -1, 1 }) Rod(n, V(s * 0.4f, 0.03f, k * 0.33f), V(s * 0.36f, 0.62f, 0), 0.022f, y); Rod(n, V(s * 0.4f, 0.03f, -0.36f), V(s * 0.4f, 0.03f, 0.36f), 0.022f, y); Cyl(n, V(s * 0.37f, 0.62f, 0), 0.05f, 0.05f, Steel, V(0, 0, 90), 24); Cyl(n, V(s * 0.3f, 0.62f, 0), 0.4f, 0.02f, Wood(1.2f, 1.0f, 0.75f), V(0, 0, 90), 40); Cyl(n, V(s * 0.314f, 0.62f, 0), 0.09f, 0.012f, Metal(0.6f), V(0, 0, 90), 24); for (int i = 0; i < 6; i++) Cyl(n, V(s * 0.314f, 0.62f + 0.3f * Mathf.Sin(i * Mathf.Tau / 6), 0.3f * Mathf.Cos(i * Mathf.Tau / 6)), 0.012f, 0.01f, Steel, V(0, 0, 90), 10); } foreach (int k in new[] { -1, 1 }) Rod(n, V(-0.4f, 0.03f, k * 0.3f), V(0.4f, 0.03f, k * 0.3f), 0.02f, y); Cyl(n, V(0, 0.62f, 0), 0.02f, 0.86f, Steel, V(0, 0, 90), 16);
        var j2 = C(0.55f, 0.44f, 0.27f, 1f); Cyl(n, V(0, 0.62f, 0), 0.285f, 0.58f, j2, V(0, 0, 90), 40); var g = new Random(4); for (int i = 0; i < 44; i++) Torus(n, V(-0.28f + i * 0.0131f, 0.62f, 0), 0.284f + (float)g.NextDouble() * 0.006f, 0.0068f, i % 3 == 0 ? j2 : Jute, V(0, 0, 90 + ((float)g.NextDouble() - 0.5f) * 3));
        Rod(n, V(0.44f, 0.62f, 0), V(0.44f, 0.44f, 0.12f), 0.013f, Steel); Cyl(n, V(0.5f, 0.44f, 0.12f), 0.018f, 0.12f, Wood(0.4f, 0.28f, 0.18f), V(0, 0, 90), 16);
    });
    /// <summary>The camera that saw them go in, on its legs; it looks along +z, 1.5 m up.</summary>
    static void Tripod(Node3D r) => On(r, "", n =>
    {
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; var d = V(Mathf.Sin(a), 0, Mathf.Cos(a)); Rod(n, V(0, 1.3f, 0) + d * 0.04f, V(0, 0.7f, 0) + d * 0.25f, 0.014f, Dark); Rod(n, V(0, 0.75f, 0) + d * 0.232f, V(0, 0.02f, 0) + d * 0.47f, 0.01f, Steel); Ball(n, V(0, 0.016f, 0) + d * 0.47f, 0.016f, Dark); } Cyl(n, V(0, 1.31f, 0), 0.045f, 0.06f, Dark); Cyl(n, V(0, 1.37f, 0), 0.02f, 0.08f, Steel); Rod(n, V(0, 1.4f, 0), V(0.05f, 1.28f, -0.3f), 0.008f, Dark);
        RBox(n, V(0, 1.5f, -0.02f), V(0.12f, 0.15f, 0.32f), 0.012f, C(0.1f, 0.1f, 0.11f, 0.6f)); Cyl(n, V(0, 1.51f, 0.18f), 0.045f, 0.1f, Dark, V(90, 0, 0), 28); Cyl(n, V(0, 1.51f, 0.231f), 0.036f, 0.006f, C(0.05f, 0.06f, 0.12f, 0.15f), V(90, 0, 0), 28); RBox(n, V(0.075f, 1.54f, -0.05f), V(0.03f, 0.08f, 0.13f), 0.006f, Metal(0.5f)); RBox(n, V(0, 1.6f, -0.05f), V(0.03f, 0.03f, 0.16f), 0.008f, Dark); Ball(n, V(0.04f, 1.56f, 0.14f), 0.006f, C(0.8f, 0.05f, 0.03f, 0.5f, 0, 1.5f)); Tube(n, new[] { V(0, 1.44f, -0.18f), V(-0.03f, 1.1f, -0.26f), V(-0.12f, 0.4f, -0.2f), V(-0.25f, 0.012f, -0.3f), V(-0.7f, 0.01f, -0.5f) }, _ => 0.005f, Dark, 24, 8, true);
    });
    /// <summary>Aluminium, its feet at z 0, leaning towards +z: 5.2 m up, 1.2 m along.</summary>
    static void Ladder(Node3D r) => On(r, "", n =>
    {
        var al = C(0.62f, 0.64f, 0.66f, 0.5f, 0.3f); var b = V(0, 0.03f, 0); var t = V(0, 5.2f, 1.2f); float ang = Mathf.RadToDeg(Mathf.Atan2(1.2f, 5.17f)); foreach (int s in new[] { -1, 1 }) { RBox(n, (b + t) / 2 + V(s * 0.2f, 0, 0), V(0.025f, (t - b).Length(), 0.07f), 0.004f, al, V(ang, 0, 0)); RBox(n, V(s * 0.2f, 0.025f, 0), V(0.05f, 0.05f, 0.1f), 0.01f, Dark); Ball(n, t + V(s * 0.2f, 0, 0.0f), 0.04f, Dark); } for (int i = 1; i < 18; i++) Cyl(n, b.Lerp(t, i / 18.4f), 0.015f, 0.4f, al, V(0, 0, 90), 14);
    });
    /// <summary>For Addendum 03, "a compact storage space": two crates that went in and one that hasn't yet.</summary>
    static void Crates(Node3D r) => On(r, "", n =>
    {
        void One(Vector3 c, Vector3 s, float yaw, int seed) { var h = Sub(n, "", c); h.RotationDegrees = V(0, yaw, 0); var w = Wood(1.5f, 1.3f, 1.0f); var w2 = Wood(1.2f, 1.0f, 0.75f); RBox(h, V(0, s.Y / 2, 0), s - V(0.05f, 0.03f, 0.05f), 0.004f, w); foreach (int a in new[] { -1, 1 }) { foreach (int b in new[] { -1, 1 }) { Box(h, V(a * (s.X / 2 - 0.035f), s.Y / 2, b * (s.Z / 2 - 0.01f)), V(0.07f, s.Y, 0.02f), w2); Box(h, V(a * (s.X / 2 - 0.01f), s.Y / 2, b * (s.Z / 2 - 0.055f)), V(0.02f, s.Y, 0.07f), w2); } foreach (float y in new[] { 0.035f, s.Y - 0.035f }) { Box(h, V(0, y, a * (s.Z / 2 - 0.011f)), V(s.X - 0.14f, 0.07f, 0.02f), w2); Box(h, V(a * (s.X / 2 - 0.011f), y, 0), V(0.02f, 0.07f, s.Z - 0.13f), w2); } for (int i = 0; i < 4; i++) BoltZ(h, V(-s.X / 2 + 0.035f + i % 2 * (s.X - 0.07f), 0.035f + i / 2 * (s.Y - 0.07f), a * (s.Z / 2 + 0.001f)), 0.008f, Dark); } Torus(h, V(0, s.Y * 0.55f, -s.Z / 2 + 0.024f), Mathf.Min(s.X, s.Y) * 0.2f, 0.008f, Dark, V(90, 0, 0)); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + Mathf.Pi / 2; float q = Mathf.Min(s.X, s.Y) * 0.2f; Rod(h, V(Mathf.Cos(a) * q * 0.3f, s.Y * 0.55f + Mathf.Sin(a) * q * 0.3f, -s.Z / 2 + 0.024f), V(Mathf.Cos(a) * q * 1.2f, s.Y * 0.55f + Mathf.Sin(a) * q * 1.2f, -s.Z / 2 + 0.024f), 0.007f, Dark); } }
        One(V(0, 0, 0), V(0.86f, 0.62f, 0.7f), 0, 1); One(V(0.04f, 0.62f, 0.03f), V(0.56f, 0.42f, 0.5f), 9, 2);
    });
    /// <summary>A work lamp on legs, 1.6 m, facing -z.</summary>
    static void Lamp(Node3D r) => On(r, "", n =>
    {
        var y = C(0.6f, 0.45f, 0.08f, 0.75f); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3; var d = V(Mathf.Sin(a), 0, Mathf.Cos(a)); Rod(n, V(0, 0.75f, 0), V(0, 0.02f, 0) + d * 0.42f, 0.012f, y); } Cyl(n, V(0, 0.95f, 0), 0.016f, 1.1f, Steel); RBox(n, V(0, 1.55f, -0.03f), V(0.34f, 0.22f, 0.09f), 0.012f, y); Box(n, V(0, 1.55f, -0.078f), V(0.29f, 0.17f, 0.006f), C(1, 0.96f, 0.86f, 0.5f, 0, 2.2f)); for (int i = 0; i < 6; i++) Rod(n, V(-0.13f + i * 0.052f, 1.45f, -0.092f), V(-0.13f + i * 0.052f, 1.65f, -0.092f), 0.0025f, Dark); RBox(n, V(0.0f, 0.09f, 0.18f), V(0.2f, 0.14f, 0.3f), 0.01f, C(0.12f, 0.12f, 0.13f)); Tube(n, new[] { V(0, 0.15f, 0.1f), V(0.05f, 0.6f, 0.05f), V(0.02f, 1.3f, 0.04f), V(0, 1.5f, 0.02f) }, _ => 0.005f, Dark, 18, 8, true);
    });

    // ---------------------------------------------------------------- what's been left in its rooms

    static void Left(Node3D r, string what) => On(r, "", n =>
    {
        var g = new Random(what.Length * 977 + what[0]); float F(float a, float b) => a + (float)g.NextDouble() * (b - a); Vector3 Flat(float q, float y) { float a = F(0, Mathf.Tau), d = q * Mathf.Sqrt(F(0, 1)); return V(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d); }
        void Boot(Vector3 at, float yaw, Material leather, bool tall) { var b = Sub(n, "", at); b.RotationDegrees = V(0, yaw, 0); RBox(b, V(0, 0.012f, -0.02f), V(0.1f, 0.024f, 0.29f), 0.011f, C(0.05f, 0.045f, 0.04f, 0.95f)); BallHi(b, V(0, 0.042f, -0.09f), 0.052f, leather, V(0.92f, 0.85f, 1.5f)); BallHi(b, V(0, 0.05f, 0.05f), 0.05f, leather, V(0.9f, 1.05f, 1.35f)); if (!tall) return; Inst(Lathe(new[] { new Vector2(0.043f, 0.05f), new Vector2(0.046f, 0.12f), new Vector2(0.053f, 0.22f), new Vector2(0.056f, 0.225f), new Vector2(0.05f, 0.222f), new Vector2(0.041f, 0.14f), new Vector2(0, 0.13f) }, 26), leather, b, V(0, 0, 0.06f)); for (int i = 0; i < 6; i++) Rod(b, V(-0.022f, 0.09f + i * 0.02f, 0.012f - i * 0.0012f), V(0.022f, 0.096f + i * 0.02f, 0.012f - i * 0.0012f), 0.0028f, C(0.35f, 0.3f, 0.2f, 1)); }
        switch (what)
        {
            case "bag": { var o = C(0.2f, 0.22f, 0.13f, 1); RBox(n, V(0, 0.2f, 0), V(0.36f, 0.4f, 0.2f), 0.06f, o, V(-7, 0, 4)); RBox(n, V(0, 0.14f, -0.13f), V(0.26f, 0.2f, 0.09f), 0.035f, o, V(-7, 0, 4)); BallHi(n, V(0, 0.385f, 0), 0.17f, o, V(1.05f, 0.4f, 0.66f)); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.08f, 0.26f, -0.115f), V(0.02f, 0.2f, 0.008f), C(0.1f, 0.09f, 0.06f, 1), V(-7, 0, 4)); foreach (var (x, z, a) in new[] { (0.42f, -0.1f, 25f), (0.5f, 0.12f, -40f) }) { Cyl(n, V(x, 0.034f, z), 0.032f, 0.17f, C(0.5f, 0.6f, 0.68f, 0.3f), V(90, a, 0), 22); Cyl(n, V(x, 0.034f, z) + new Basis(Vector3.Up, Mathf.DegToRad(a)) * V(0, 0, 0.1f), 0.014f, 0.03f, C(0.1f, 0.25f, 0.6f), V(90, a, 0), 16); } RBox(n, V(-0.35f, 0.012f, -0.18f), V(0.17f, 0.024f, 0.08f), 0.008f, C(0.5f, 0.4f, 0.12f), V(0, 30, 0)); break; }
            case "cone": { var o = C(0.75f, 0.25f, 0.05f, 0.8f); RBox(n, V(0, 0.015f, 0), V(0.36f, 0.03f, 0.36f), 0.008f, o); Inst(Lathe(new[] { new Vector2(0.14f, 0.03f), new Vector2(0.105f, 0.18f) }, 32), o, n); Inst(Lathe(new[] { new Vector2(0.106f, 0.18f), new Vector2(0.074f, 0.32f) }, 32), C(0.85f, 0.85f, 0.82f), n); Inst(Lathe(new[] { new Vector2(0.074f, 0.32f), new Vector2(0.028f, 0.52f), new Vector2(0.018f, 0.52f), new Vector2(0, 0.46f) }, 32), o, n); var t = C(0.85f, 0.7f, 0.1f); for (int i = 0; i < 9; i++) Box(n, V(0.3f + i * 0.09f, 0.005f + 0.012f * Mathf.Abs(Mathf.Sin(i * 1.3f)), 0.05f * Mathf.Sin(i * 0.9f)), V(0.092f, 0.002f, 0.05f), i % 2 == 0 ? t : Dark, V(0, F(-14, 14), Mathf.Sin(i * 1.3f) * 9)); break; }
            case "tins": { foreach (var (x, z, tip) in new[] { (0f, 0f, 0f), (0.22f, 0.06f, 0f), (-0.12f, 0.27f, 90f) }) { var c = Sub(n, "", tip > 0 ? V(x, 0.062f, z) : V(x, 0, z)); c.RotationDegrees = V(tip, 35, 0); Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.062f, 0), new Vector2(0.062f, 0.15f), new Vector2(0.056f, 0.152f), new Vector2(0.056f, 0.02f), new Vector2(0, 0.02f) }, 30), Metal(0.8f), c); Cyl(c, V(0, 0.024f, 0), 0.055f, 0.006f, C(0.4f, 0.04f, 0.03f, 0.9f), null, 26); } Inst(AnnexMeshX.Puddle(0.17f, 6, 40, 0.004f), C(0.45f, 0.04f, 0.03f, 0.75f), n, V(-0.1f, 0.004f, 0.48f)); Rod(n, V(0.05f, 0.011f, -0.2f), V(0.26f, 0.011f, -0.27f), 0.008f, Wood(0.6f, 0.45f, 0.25f)); RBox(n, V(0.29f, 0.012f, -0.28f), V(0.06f, 0.016f, 0.035f), 0.004f, C(0.4f, 0.04f, 0.03f, 1), V(0, 18, 0)); break; }
            case "stool": { foreach (int s in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 }) Rod(n, V(s * 0.19f, 0.01f, k * 0.15f), V(-s * 0.17f, 0.43f, k * 0.15f), 0.011f, Metal(0.7f)); RBox(n, V(0, 0.435f, 0), V(0.38f, 0.014f, 0.34f), 0.006f, C(0.15f, 0.2f, 0.3f, 1)); RBox(n, V(0.02f, 0.449f, 0.02f), V(0.22f, 0.008f, 0.31f), 0.002f, Wood(0.45f, 0.32f, 0.2f), V(0, 14, 0)); Box(n, V(0.02f, 0.4555f, 0.03f), V(0.19f, 0.003f, 0.26f), C(0.85f, 0.84f, 0.78f, 1), V(0, 14, 0)); RBox(n, V(0.055f, 0.46f, -0.105f), V(0.09f, 0.012f, 0.03f), 0.003f, Steel, V(0, 14, 0)); Cyl(n, V(0.4f, 0.05f, 0.1f), 0.038f, 0.1f, C(0.8f, 0.8f, 0.76f)); Cyl(n, V(0.4f, 0.1015f, 0.1f), 0.032f, 0.003f, C(0.12f, 0.07f, 0.04f, 0.4f)); break; }
            case "tangle": { var p = new List<Vector3>(); for (int i = 0; i < 46; i++) { float a = i * 0.83f, q = 0.08f + 0.2f * Mathf.Abs(Mathf.Sin(i * 0.37f)); p.Add(V(Mathf.Cos(a) * q, 0.008f + 0.018f * (1 + Mathf.Sin(i * 1.7f)), Mathf.Sin(a) * q * 0.8f)); } Tube(n, p, _ => 0.0055f, Jute, 260, 7, true); Tube(n, new[] { p[^1], V(0.35f, 0.006f, 0.2f), V(0.6f, 0.006f, 0.05f), V(0.95f, 0.006f, 0.22f) }, _ => 0.0055f, Jute, 30, 7, true); for (int i = 0; i < 6; i++) Rod(n, V(0.95f, 0.006f, 0.22f), V(0.985f + F(0, 0.02f), 0.004f, 0.2f + i * 0.011f), 0.0016f, Jute); break; }
            case "leaves": { var cs = new[] { C(0.34f, 0.19f, 0.07f, 1), C(0.42f, 0.28f, 0.08f, 1), C(0.24f, 0.14f, 0.07f, 1), C(0.3f, 0.27f, 0.09f, 1) }; for (int i = 0; i < 110; i++) { var q = Flat(0.85f, 0); float far = q.Length(); q.Y = 0.008f + Mathf.Max(0, 0.07f - far * 0.13f) * F(0.2f, 1); var l = Ball(n, q, 0.04f, cs[g.Next(4)], V(F(0.5f, 0.75f), 0.07f, F(0.9f, 1.4f))); l.RotationDegrees = V(F(-12, 12), F(0, 360), F(-12, 12)); } break; }
            case "branch": { var b = Wood(0.33f, 0.25f, 0.18f); Tube(n, new[] { V(-0.9f, 0.06f, 0.1f), V(-0.3f, 0.07f, -0.05f), V(0.3f, 0.06f, 0.04f), V(0.95f, 0.05f, -0.12f) }, t => Mathf.Lerp(0.055f, 0.024f, t), b, 26, 12, true); Tube(n, new[] { V(0.05f, 0.07f, 0), V(0.35f, 0.2f, 0.25f), V(0.6f, 0.24f, 0.55f) }, t => Mathf.Lerp(0.03f, 0.007f, t), b, 16, 10, true); Tube(n, new[] { V(0.5f, 0.06f, 0), V(0.75f, 0.13f, -0.3f), V(0.85f, 0.22f, -0.5f) }, t => Mathf.Lerp(0.02f, 0.005f, t), b, 14, 8, true); Tube(n, new[] { V(-0.3f, 0.08f, -0.05f), V(-0.35f, 0.2f, -0.2f), V(-0.32f, 0.25f, -0.4f) }, t => Mathf.Lerp(0.024f, 0.006f, t), b, 12, 8, true); for (int i = 0; i < 14; i++) { var l = Ball(n, V(0.6f, 0.24f, 0.55f).Lerp(V(0.35f, 0.2f, 0.25f), F(0, 1)) + V(F(-0.08f, 0.08f), F(-0.05f, 0.05f), F(-0.08f, 0.08f)), 0.035f, C(0.2f, 0.26f, 0.09f, 1), V(0.6f, 0.08f, 1.2f)); l.RotationDegrees = V(F(-40, 40), F(0, 360), F(-40, 40)); } break; }
            case "stones": { for (int i = 0; i < 13; i++) { float s = F(0.04f, 0.15f), k = F(0.3f, 0.45f); var q = Flat(0.55f, 0); q.Y = s * 0.55f; var b = BallHi(n, q, s, C(k, k * 0.98f, k * 0.92f, 0.95f), V(F(0.9f, 1.3f), F(0.55f, 0.75f), F(0.8f, 1.1f))); b.RotationDegrees = V(F(-8, 8), F(0, 360), F(-8, 8)); } var m = C(0.16f, 0.22f, 0.08f, 1); for (int i = 0; i < 9; i++) Ball(n, Flat(0.4f, 0.1f), 0.05f, m, V(1, 0.3f, 1)); break; }
            case "sand": { var s = C(0.6f, 0.5f, 0.34f, 1); Inst(AnnexMeshX.Puddle(0.85f, 9, 48, 0.27f), s, n); Inst(AnnexMeshX.Puddle(0.55f, 4, 40, 0.15f), s, n, V(0.5f, 0, 0.35f)); for (int i = 0; i < 9; i++) { var q = Flat(0.75f, 0); q.Y = 0.05f + Mathf.Max(0, 0.27f - q.Length() * 0.34f); BallHi(n, q, F(0.015f, 0.032f), C(0.75f, 0.66f, 0.56f, 0.6f), V(1.2f, 0.6f, 0.9f)); } Rod(n, V(0.3f, 0.05f, 0.35f), V(0.75f, 0.03f, 0.5f), 0.018f, C(0.55f, 0.5f, 0.43f, 1), 0.008f); break; }
            case "bones": { var b = C(0.68f, 0.62f, 0.5f, 0.95f); BallHi(n, V(0, 0.085f, 0), 0.085f, b, V(0.85f, 0.9f, 1.05f)); RBox(n, V(0, 0.06f, -0.13f), V(0.075f, 0.07f, 0.17f), 0.028f, b); foreach (int s in new[] { -1, 1 }) { BallHi(n, V(s * 0.047f, 0.092f, -0.07f), 0.022f, Dark, V(0.6f, 1, 1)); Tube(n, new[] { V(s * 0.04f, 0.15f, 0.03f), V(s * 0.13f, 0.28f, 0.1f), V(s * 0.26f, 0.42f, 0.06f), V(s * 0.24f, 0.6f, -0.05f) }, t => Mathf.Lerp(0.016f, 0.005f, t), b, 18, 10, true); Tube(n, new[] { V(s * 0.17f, 0.33f, 0.09f), V(s * 0.16f, 0.42f, -0.06f), V(s * 0.15f, 0.48f, -0.12f) }, t => Mathf.Lerp(0.011f, 0.004f, t), b, 10, 8, true); } for (int i = 0; i < 7; i++) { float a = 0.35f + i * 0.09f; Tube(n, new[] { V(a, 0.01f, 0.1f), V(a + 0.02f, 0.13f, 0.17f), V(a, 0.15f, 0.3f), V(a - 0.01f, 0.012f, 0.42f) }, _ => 0.0075f, b, 14, 8, true); Ball(n, V(a, 0.025f, 0.09f), 0.02f, b); } break; }
            case "jars": { var c = C(0.55f, 0.32f, 0.2f, 1); var d = C(0.3f, 0.16f, 0.1f, 1); void Jar(Node3D h) { Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.03f, 0.005f), new Vector2(0.06f, 0.1f), new Vector2(0.13f, 0.3f), new Vector2(0.14f, 0.4f), new Vector2(0.1f, 0.5f), new Vector2(0.045f, 0.55f), new Vector2(0.042f, 0.64f), new Vector2(0.06f, 0.66f), new Vector2(0.05f, 0.665f), new Vector2(0.034f, 0.63f), new Vector2(0, 0.6f) }, 34, 1f, true), c, h); foreach (int s in new[] { -1, 1 }) Tube(h, new[] { V(s * 0.043f, 0.62f, 0), V(s * 0.12f, 0.62f, 0), V(s * 0.125f, 0.5f, 0), V(s * 0.095f, 0.47f, 0) }, _ => 0.012f, c, 14, 10, true); foreach (float y in new[] { 0.33f, 0.36f }) Torus(h, V(0, y, 0), 0.1365f, 0.004f, d); } var a = Sub(n, "", V(0, 0.135f, 0)); a.RotationDegrees = V(90, 20, 0); Jar(a); var b = Sub(n, "", V(-0.35f, 0.13f, 0.32f)); b.RotationDegrees = V(88, -65, 0); Jar(b); for (int i = 0; i < 12; i++) RBox(n, Flat(0.35f, 0.012f) + V(0.45f, 0, 0.5f), V(F(0.04f, 0.1f), 0.012f, F(0.03f, 0.08f)), 0.003f, c, V(F(-9, 9), F(0, 360), F(-9, 9))); break; }
            case "idols": for (int i = 0; i < 7; i++) { float a = i * Mathf.Tau / 7; var m = AnnexModels.Make("idol167")!; n.AddChild(m); m.Position = V(Mathf.Sin(a) * 0.42f, 0, Mathf.Cos(a) * 0.42f); m.Scale = Vector3.One * F(0.8f, 1.9f); m.Rotation = V(0, a, 0); } Cyl(n, V(0, 0.012f, 0), 0.13f, 0.024f, C(0.36f, 0.22f, 0.14f, 1), null, 30); Ball(n, V(0, 0.026f, 0), 0.1f, C(0.12f, 0.11f, 0.1f, 1), V(1, 0.14f, 1)); break;
            case "candles": { var w = C(0.78f, 0.72f, 0.55f, 0.7f); for (int i = 0; i < 9; i++) { float a = i * Mathf.Tau / 9, h = F(0.02f, 0.1f); var q = V(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f); Cyl(n, q + V(0, h / 2, 0), 0.02f, h, w, null, 18); Inst(AnnexMeshX.Puddle(0.05f, i + 1, 24, 0.006f), w, n, q + V(0, 0.004f, 0)); Rod(n, q + V(0, h, 0), q + V(0.003f, h + 0.012f, 0), 0.0015f, Dark); } Inst(AnnexMeshX.Puddle(0.16f, 3, 40, 0.004f), C(0.06f, 0.05f, 0.05f, 1), n, V(0, 0.004f, 0)); break; }
            case "bed": { var w = C(0.3f, 0.24f, 0.18f, 1); RBox(n, V(0, 0.02f, 0), V(0.7f, 0.04f, 1.6f), 0.018f, w); RBox(n, V(0.05f, 0.05f, 0.25f), V(0.66f, 0.035f, 0.95f), 0.017f, C(0.4f, 0.13f, 0.1f, 1), V(0, 5, 2)); Cyl(n, V(0, 0.1f, -0.62f), 0.075f, 0.55f, w, V(0, 0, 90), 22); var br = Brass; Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.05f, 0), new Vector2(0.03f, 0.015f), new Vector2(0.06f, 0.04f), new Vector2(0.03f, 0.065f), new Vector2(0, 0.07f) }, 28), br, n, V(0.6f, 0, -0.5f)); Rod(n, V(0.6f, 0.045f, -0.55f), V(0.6f, 0.055f, -0.64f), 0.016f, br, 0.01f); Torus(n, V(0.6f, 0.045f, -0.42f), 0.022f, 0.005f, br, V(0, 0, 90)); break; }
            case "sandals": foreach (int s in new[] { -1, 1 }) { var h = Sub(n, "", V(s * 0.075f, 0, 0)); h.RotationDegrees = V(0, s * 3, 0); var l = C(0.32f, 0.2f, 0.11f, 1); RBox(h, V(0, 0.009f, 0), V(0.095f, 0.018f, 0.27f), 0.008f, l); foreach (float z in new[] { -0.07f, 0.0f, 0.09f }) Tube(h, new[] { V(-0.045f, 0.015f, z), V(-0.03f, 0.055f, z), V(0.03f, 0.055f, z), V(0.045f, 0.015f, z) }, _ => 0.005f, l, 12, 8, true); } break;
            case "boots": foreach (int s in new[] { -1, 1 }) Boot(V(s * 0.075f, 0, 0), 0, C(0.09f, 0.07f, 0.055f, 0.7f), true); break;
            case "coat": { var w = C(0.72f, 0.72f, 0.69f, 1); RBox(n, V(0, 0.022f, 0), V(0.36f, 0.044f, 0.28f), 0.018f, w); RBox(n, V(0.01f, 0.058f, 0.01f), V(0.33f, 0.03f, 0.25f), 0.014f, w, V(0, 3, 0)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.06f, 0.078f, -0.06f), V(0.1f, 0.012f, 0.12f), 0.005f, w, V(0, s * 24, 0)); RBox(n, V(0.08f, 0.08f, 0.07f), V(0.085f, 0.004f, 0.054f), 0.0015f, C(0.85f, 0.85f, 0.85f), V(0, 12, 0)); Box(n, V(0.063f, 0.0835f, 0.07f), V(0.025f, 0.002f, 0.032f), C(0.3f, 0.24f, 0.2f), V(0, 12, 0)); foreach (int s in new[] { -1, 1 }) Boot(V(0.42f + s * 0.07f, 0, 0.02f), 0, C(0.12f, 0.08f, 0.05f, 0.6f), false); break; }
            case "chair": { var w = Wood(0.4f, 0.28f, 0.19f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.19f, 0.22f, -0.19f), V(0.035f, 0.44f, 0.035f), 0.005f, w); RBox(n, V(s * 0.19f, 0.47f, 0.19f), V(0.035f, 0.94f, 0.035f), 0.005f, w); RBox(n, V(s * 0.19f, 0.2f, 0), V(0.02f, 0.025f, 0.35f), 0.004f, w); } RBox(n, V(0, 0.45f, 0), V(0.43f, 0.03f, 0.43f), 0.008f, w); foreach (float y in new[] { 0.6f, 0.74f, 0.88f }) RBox(n, V(0, y, 0.19f), V(0.35f, 0.06f, 0.018f), 0.005f, w); break; }
        }
    });

    // ---------------------------------------------------------------- SCP-175's rare ones

    static ShaderMaterial? _hole;
    /// <summary>A square hole in a flat face without cutting the face: each pixel looks down its own way into a box.</summary>
    static ShaderMaterial Hole => _hole ??= new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial; render_mode specular_disabled;
const vec3 S = vec3(0.5, 0.5, 0.34);
float h(vec2 p){ return fract(sin(dot(floor(p), vec2(12.9898, 78.233))) * 43758.5453); }
void fragment(){
  vec3 d = vec3(dot(-VIEW, TANGENT), dot(-VIEW, BINORMAL), dot(-VIEW, NORMAL)); vec2 p = vec2(UV.x - 0.5, 0.5 - UV.y) * S.xy;
  float tx = (sign(d.x) * S.x * 0.5 - p.x) / (abs(d.x) < 1e-4 ? 1e-4 : d.x), ty = (sign(d.y) * S.y * 0.5 - p.y) / (abs(d.y) < 1e-4 ? 1e-4 : d.y), tz = -S.z / min(d.z, -1e-4);
  float t = min(min(tx, ty), tz); vec3 q = vec3(p, 0.0) + d * t; float deep = clamp(-q.z / S.z, 0.0, 1.0); vec2 g = t == tz ? q.xy : (t == tx ? q.yz : q.xz);
  vec3 c = t == tz ? vec3(0.17, 0.13, 0.095) : vec3(0.27, 0.26, 0.245); c *= 0.8 + 0.2 * h(g * 90.0) + 0.12 * h(g * 24.0); if (t != tz) c *= t == tx ? 0.85 : 1.0;
  float edge = min(S.x * 0.5 - abs(q.x), S.y * 0.5 - abs(q.y)); if (t == tz) c *= smoothstep(-0.02, 0.09, edge) * 0.75 + 0.25;
  ALBEDO = c * mix(0.95, 0.4, deep); ROUGHNESS = 1.0; }" } };
    /// <summary>Shut: a hairline round a square half a metre across, and a scratch at one corner. "Open" is the hole, "Lid" what covered it. On the floor (y up) or a wall (back at z 0, facing -z).</summary>
    static void Seam(Node3D r, bool floor)
    {
        var turn = floor ? V(0, 0, 0) : V(-90, 0, 0); var line = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.095f, 0.085f, 0.42f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, MetallicSpecular = 0.1f };   // (see-through: a shade darker than whatever it is in; solid, it stood out on light's pale tiles, user 2026-12-28)
        var a = Sub(r, "Shut", default); a.RotationDegrees = turn; On(a, "", n => { foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.25f, 0, 0), V(0.002f, 0.009f, 0.502f), line); Box(n, V(0, 0, s * 0.25f), V(0.498f, 0.009f, 0.002f), line); } foreach (int s in new[] { -1, 1 }) Box(n, V(0.215f, 0, -0.215f), V(0.0018f, 0.009f, 0.03f), line, V(0, s * 42, 0)); });
        var o = Sub(r, "Open", default); o.RotationDegrees = turn; o.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = V(0.5f, 0.5f, 0).X * Vector2.One }, MaterialOverride = Hole, Position = V(0, 0.0045f, 0), RotationDegrees = V(-90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var l = Sub(r, "Lid", floor ? V(0, 0.02f, 0) : V(0, 0, -0.02f)); l.RotationDegrees = turn; On(l, "", n => { RBox(n, default, V(0.494f, 0.03f, 0.494f), 0.003f, AnnexKit.Mat("concretefloor.jpg", new Color(1f, 1f, 0.97f))); foreach (int s in new[] { -1, 1 }) Box(n, V(0.215f, 0.0155f, -0.215f), V(0.0018f, 0.002f, 0.03f), line, V(0, s * 42, 0)); });
    }
}
