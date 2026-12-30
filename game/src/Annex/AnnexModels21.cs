using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 178-187 batch (2026-12-29): SCP-178's glasses, its beings, and its test chamber.</summary>
public static class AnnexModels21
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Card => C(0.84f, 0.82f, 0.74f, 0.95f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "specs178": Specs(r); return true;
            case "stand178": Stand(r); return true;
            case "eye178": Eye(r); return true;
            case "balls178": Balls(r); return true;
            case "fractal178": Picture(r, "fractal178.jpg", 0.62f, 0.62f, false); return true;
            case "ferris178": Picture(r, "ferris178.jpg", 0.8f, 0.6f, true); return true;
            case "marks178": Marks(r); return true;
            case var n0 when n0.StartsWith("hat180_"): AnnexModels21b.Hat(r, name[^1] - '0'); return true;
            case "gouge178_0": Gouge(r, 3); return true;
            case "gouge178_1": Gouge(r, 11); return true;
            case var n1 when n1.StartsWith("being178_"): Sculpt178.Step(true); r.AddChild(Sculpt178.Make(n1[^1] - '0', n1[^1] - '0').Root); return true;
        }
        return AnnexModels21b.Make(name, r);
    }

    // ------------------------------------------------------------------ SCP-178

    /// <summary>Lying as it was photographed: the front standing up, the temples folded in behind. The wearer looks along -z; blue on their left (-x).</summary>
    static void Specs(Node3D r)
    {
        On(r, "", n =>
        {
            const float W = 0.146f, H = 0.046f, T = 0.0011f; var c = Card; float y = H / 2 + 0.0006f;
            // the front: strips round two windows, so there are holes to put the lenses in
            Box(n, V(0, y + H / 2 - 0.0035f, 0), V(W, 0.007f, T), c); Box(n, V(-0.043f, y - H / 2 + 0.003f, 0), V(0.06f, 0.006f, T), c); Box(n, V(0.043f, y - H / 2 + 0.003f, 0), V(0.06f, 0.006f, T), c); Box(n, V(0, y + 0.0055f, 0), V(0.018f, H - 0.018f, T * 0.98f), c);
            foreach (int s in new[] { -1, 1 }) { Box(n, V(s * (W / 2 - 0.005f), y, 0), V(0.01f, H - 0.0135f, T * 0.99f), c); Box(n, V(s * 0.0095f, y - 0.012f, 0), V(0.008f, 0.019f, T * 0.97f), c, V(0, 0, s * 24)); }
            // the temples, folded across each other, the ends cut into a hook for the ear
            foreach (int s in new[] { -1, 1 }) { float z = s < 0 ? 0.0032f : 0.0050f; Box(n, V(s * (W / 2 - 0.0003f), y + 0.006f, z / 2), V(0.0009f, 0.018f, z), c); Box(n, V(s * 0.012f, y + 0.006f, z), V(0.12f, 0.016f, T * 0.9f), c, V(0, s * 0.6f, 0)); Box(n, V(-s * 0.052f, y - 0.004f, z + s * -0.0004f), V(0.02f, 0.03f, T * 0.88f), c, V(0, s * 0.6f, s * 18)); }
            // yellowed along the folds, a printer's line on one arm
            var old = C(0.7f, 0.63f, 0.46f, 1f); foreach (int s in new[] { -1, 1 }) Box(n, V(s * (W / 2 - 0.0012f), y, -T / 2 - 0.00012f), V(0.0018f, H - 0.004f, 0.0002f), old); LinesFlat(n, V(0.02f, y + 0.0047f, 0.0056f), 0.05f, 1, 0.002f, C(0.3f, 0.32f, 0.45f, 1f), 3);
        });
        StandardMaterial3D Lens(Color k) => new() { AlbedoColor = k, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.35f, MetallicSpecular = 0.4f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Box(r, V(-0.0375f, 0.0235f, 0), V(0.058f, 0.034f, 0.0003f), Lens(new Color(0.05f, 0.16f, 0.72f, 0.72f))); Box(r, V(0.0375f, 0.0235f, 0), V(0.058f, 0.034f, 0.0003f), Lens(new Color(0.78f, 0.05f, 0.05f, 0.72f)));
    }

    /// <summary>A steel stand with a Class 3 container on it, its lid back and its foam cut to the shape of a pair of glasses. The glasses rest at 1.05.</summary>
    static void Stand(Node3D r) => On(r, "", n =>
    {
        var m = Metal(0.62f); var d = Metal(0.4f); RBox(n, V(0, 0.02f, 0), V(0.5f, 0.04f, 0.5f), 0.008f, d); RBox(n, V(0, 0.49f, 0), V(0.2f, 0.9f, 0.2f), 0.012f, m); RBox(n, V(0, 0.955f, 0), V(0.52f, 0.03f, 0.42f), 0.006f, d);
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { Cyl(n, V(a * 0.21f, 0.044f, b * 0.21f), 0.012f, 0.012f, Steel, null, 6); Box(n, V(a * 0.112f, 0.13f, b * 0.05f), V(0.03f, 0.18f, 0.008f), d); }
        // the case: walls, foam with a bed in it, a gasket, the lid standing open behind
        float y = 0.971f; var g = C(0.29f, 0.32f, 0.28f, 0.75f); var foam = C(0.07f, 0.07f, 0.075f, 1f); RBox(n, V(0, y + 0.008f, 0), V(0.34f, 0.016f, 0.24f), 0.003f, g); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.164f, y + 0.05f, 0), V(0.012f, 0.07f, 0.24f), 0.003f, g); RBox(n, V(0, y + 0.05f, s * 0.114f), V(0.316f, 0.07f, 0.012f), 0.003f, g); }
        Box(n, V(0, y + 0.045f, 0), V(0.315f, 0.058f, 0.215f), foam); Box(n, V(0, y + 0.0752f, 0.002f), V(0.17f, 0.0024f, 0.085f), C(0.3f, 0.3f, 0.29f, 1f));
        RBox(n, V(0, y + 0.19f, 0.142f), V(0.34f, 0.22f, 0.03f), 0.006f, g, V(-14, 0, 0)); Box(n, V(0, y + 0.187f, 0.125f), V(0.3f, 0.18f, 0.012f), foam, V(-14, 0, 0)); foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.1f, y + 0.084f, 0.124f), 0.007f, 0.05f, Steel, V(0, 0, 90), 12); RBox(n, V(s * 0.1f, y + 0.055f, -0.124f), V(0.03f, 0.04f, 0.008f), 0.002f, Steel); }
        RBox(n, V(0, y + 0.03f, -0.1225f), V(0.09f, 0.03f, 0.004f), 0.001f, Paper); Lines(n, V(-0.036f, y + 0.037f, -0.1247f), 0.07f, 3, 0.007f, Dark, 8);
    });

    /// <summary>A pair of cameras on a post, set as far apart as eyes (Test 9).</summary>
    static void Eye(Node3D r) => On(r, "", n =>
    {
        var m = Metal(0.5f); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + Mathf.Pi / 2; Tube(n, new[] { V(0, 0.55f, 0), V(Mathf.Cos(a) * 0.16f, 0.28f, Mathf.Sin(a) * 0.16f), V(Mathf.Cos(a) * 0.32f, 0.012f, Mathf.Sin(a) * 0.32f) }, t => 0.011f, m, 4, 8); Ball(n, V(Mathf.Cos(a) * 0.32f, 0.014f, Mathf.Sin(a) * 0.32f), 0.016f, Dark, V(1, 0.8f, 1)); }
        Cyl(n, V(0, 0.95f, 0), 0.017f, 0.84f, m, null, 14); Cyl(n, V(0, 0.56f, 0), 0.03f, 0.05f, Dark, null, 14); RBox(n, V(0, 1.38f, 0), V(0.3f, 0.02f, 0.08f), 0.004f, m);
        foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.075f, 1.445f, 0.02f), V(0.09f, 0.1f, 0.19f), 0.008f, C(0.16f, 0.165f, 0.17f, 0.8f)); Cyl(n, V(s * 0.075f, 1.445f, -0.105f), 0.034f, 0.07f, Dark, V(90, 0, 0), 24); Cyl(n, V(s * 0.075f, 1.445f, -0.1412f), 0.026f, 0.003f, C(0.05f, 0.06f, 0.1f, 0.25f), V(90, 0, 0), 24); Cyl(n, V(s * 0.075f + 0.033f, 1.497f, 0.06f), 0.004f, 0.004f, C(0.6f, 0.06f, 0.04f, 0.6f, 0, 1.2f), null, 8); }
        Tube(n, new[] { V(0.05f, 1.42f, 0.115f), V(0.03f, 1.2f, 0.16f), V(0.02f, 0.7f, 0.05f), V(0.12f, 0.2f, 0.1f), V(0.26f, 0.008f, 0.22f) }, t => 0.005f, Dark, 14, 6);
    });

    /// <summary>A crate of tennis balls; two have got out.</summary>
    static void Balls(Node3D r) => On(r, "", n =>
    {
        var w = AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.5f, 0.36f)); Box(n, V(0, 0.012f, 0), V(0.4f, 0.024f, 0.3f), w); foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 2; k++) { Box(n, V(s * 0.2085f, 0.075f + k * 0.1f, 0), V(0.017f, 0.085f, 0.334f), w); Box(n, V(0, 0.075f + k * 0.1f, s * 0.1585f), V(0.4f, 0.083f, 0.017f), w); }
        var g = new Random(178); var seam = C(0.82f, 0.83f, 0.76f, 1f); void B(Vector3 at) { var q = Sub(n, "", at); q.RotationDegrees = V(g.Next(360), g.Next(360), g.Next(360)); Ball(q, default, 0.0335f, C(0.6f, 0.68f, 0.16f, 1f)); var p = new Vector3[25]; for (int i = 0; i < 25; i++) { float a = i / 24f * Mathf.Tau, y = 0.62f * Mathf.Sin(2 * a), c = Mathf.Sqrt(1 - y * y * 0.6f); p[i] = V(Mathf.Cos(a) * c, y, Mathf.Sin(a) * c).Normalized() * 0.0333f; } Tube(q, p, _ => 0.0012f, seam, 40, 4); }
        for (int x = 0; x < 5; x++) for (int z = 0; z < 4; z++) B(V(-0.15f + x * 0.074f + z % 2 * 0.012f, 0.06f + (float)g.NextDouble() * 0.008f, -0.11f + z * 0.072f)); for (int i = 0; i < 7; i++) B(V(-0.12f + i % 4 * 0.077f, 0.118f, -0.07f + i / 4 * 0.085f)); B(V(0.36f, 0.0335f, -0.12f)); B(V(0.31f, 0.0335f, -0.42f));
    });

    /// <summary>A mounted print; the stereo one has three layers of itself standing off the wall, shown only to somebody wearing the glasses.</summary>
    static void Picture(Node3D r, string file, float w, float h, bool stereo)
    {
        On(r, "", n =>
        {
            var f = stereo ? AnnexKit.Mat("wood.jpg", new Color(0.36f, 0.27f, 0.19f)) : Dark; foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * (w / 2 + 0.017f), 0, -0.014f), V(0.034f, h + 0.068f, 0.028f), 0.004f, f); RBox(n, V(0, s * (h / 2 + 0.017f), -0.0135f), V(w, 0.034f, 0.027f), 0.004f, f); } Box(n, V(0, 0, -0.003f), V(w, h, 0.006f), Paper);
        });
        Inst(new QuadMesh { Size = new Vector2(w, h) }, Tex(file), r, V(0, 0, -0.0072f), V(0, 180, 0)); if (!stereo) return;
        for (int i = 0; i < 3; i++) Inst(new QuadMesh { Size = new Vector2(w, h) * (0.97f - i * 0.02f) }, new StandardMaterial3D { AlbedoTexture = Tex($"ferris178_{i}.png").AlbedoTexture, Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor, AlphaScissorThreshold = 0.4f, Roughness = 1 }, r, V(0, 0, -0.05f - i * 0.11f), V(0, 180, 0)).Name = "Near" + i;
    }

    /// <summary>Test 6: a taped cross for each of the nine the subject counted, a numbered card by each, and a box to stand in.</summary>
    static void Marks(Node3D r) => On(r, "", n =>
    {
        var g = new Random(6); var tape = C(0.78f, 0.7f, 0.12f, 0.95f); var blue = C(0.14f, 0.3f, 0.6f, 0.95f); var at = new[] { (-2.4f, -1.5f), (-1.1f, 0.6f), (-2.6f, 1.4f), (0.3f, -1.0f), (1.4f, 1.5f), (2.5f, -0.6f), (2.7f, 1.9f), (-0.6f, 2.2f), (1.6f, -1.9f) };
        for (int i = 0; i < 9; i++)
        {
            var q = Sub(n, "", V(at[i].Item1, 0, at[i].Item2)); q.RotationDegrees = V(0, g.Next(360), 0); Box(q, V(0, 0.0012f, 0), V(0.34f, 0.0012f, 0.048f), tape, V(0, 43, 0)); Box(q, V(0, 0.0021f, 0), V(0.32f, 0.0012f, 0.048f), tape, V(0, -46, 0));
            RBox(q, V(0.24f, 0.003f, 0.05f), V(0.1f, 0.0014f, 0.07f), 0.0005f, Paper, V(0, 8, 0)); for (int k = 0; k <= i; k++) Box(q, V(0.205f + k % 5 * 0.014f, 0.0041f, 0.035f + k / 5 * 0.028f), V(0.0035f, 0.0006f, 0.018f), Dark, V(0, 8, 0));   // (a tally: one stroke for the first, nine for the last)
        }
        foreach (int s in new[] { -1, 1 }) { Box(n, V(-0.6f + s * 0.4f, 0.0012f, -2.1f), V(0.048f, 0.0012f, 0.8f), blue); Box(n, V(-0.6f, 0.0012f, -2.1f + s * 0.376f), V(0.75f, 0.0012f, 0.048f), blue); }
    });

    /// <summary>Three parallel cuts in the plaster, tapering, with the crumbs still under them.</summary>
    static void Gouge(Node3D r, int seed) => On(r, "", n =>
    {
        var g = new Random(seed); float U(float a, float b) => a + (float)g.NextDouble() * (b - a); var dark = C(0.09f, 0.085f, 0.08f, 1f); var lip = C(0.62f, 0.6f, 0.56f, 1f); float tilt = U(-0.5f, 0.5f), len = U(0.5f, 0.7f);
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 0.085f, l = len * U(0.85f, 1.05f); var p = new Vector3[9]; for (int k = 0; k < 9; k++) { float t = k / 8f - 0.5f; p[k] = V(x + t * tilt * 0.6f + 0.03f * t * t, -t * l, 0.0005f); }
            Tube(n, p, t => 0.002f + 0.0125f * Mathf.Sin(Mathf.Pi * Mathf.Pow(t, 0.6f)), dark, 20, 8); for (int k = 0; k < 14; k++) { float t = U(0.06f, 0.94f); var q = p[(int)(t * 8)]; Box(n, q + V((g.Next(2) * 2 - 1) * U(0.012f, 0.02f), U(-0.02f, 0.02f), -0.002f), V(U(0.004f, 0.012f), U(0.006f, 0.02f), 0.005f), lip, V(U(-20, 20), U(-20, 20), U(0, 90))); }
        }
    });
}
