using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 178-187 batch, fourth part: SCP-183's booth and chamber.</summary>
public static class AnnexModels21d
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Lit(float r, float g, float b, float e = 1.4f) => C(r, g, b, 0.6f, 0, e);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "listen183": Listen(r); return true;
            case "canisters183": Rack(r); return true;
            case "smoke183": Can(r); return true;
            case "cutters183": Cutters(r); return true;
            case "hatch183": Hatch(r); return true;
            case "map183": Pins(r); return true;
            case "mic183": Mic(r); return true;
            case "snips183": Snips(r); return true;
            case "dish183": On(r, "", n => { RBox(n, V(0, 0.78f, -0.26f), V(0.52f, 0.02f, 0.4f), 0.006f, Metal(0.8f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.22f, 0.68f, -0.3f), V(0.024f, 0.2f, 0.3f), 0.004f, Metal(0.6f)); Inst(Lathe(new[] { new Vector2(0.001f, 0.792f), new Vector2(0.09f, 0.792f), new Vector2(0.13f, 0.835f), new Vector2(0.126f, 0.837f), new Vector2(0.088f, 0.798f), new Vector2(0.001f, 0.798f) }, 30, 1, true), Metal(0.95f), n, V(0, 0, -0.24f)); }); return true;
            case "score183": Score(r); return true;
        }
        return AnnexModels21e.Make(name, r);
    }

    /// <summary>The console (front at -z): two level meters, a patch bay, headphones on the right.</summary>
    static void Listen(Node3D r) => On(r, "", n =>
    {
        var b = Metal(0.42f); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.92f, 0.37f, 0.03f), V(0.05f, 0.74f, 0.66f), 0.006f, b); RBox(n, V(0, 0.77f, 0), V(1.96f, 0.045f, 0.78f), 0.008f, Metal(0.3f)); RBox(n, V(0, 0.46f, 0.33f), V(1.8f, 0.56f, 0.03f), 0.004f, b);
        RBox(n, V(-0.62f, 0.9f, 0.18f), V(0.6f, 0.22f, 0.36f), 0.01f, C(0.2f, 0.22f, 0.22f, 0.8f)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(-0.62f + s * 0.14f, 0.94f, -0.003f), V(0.2f, 0.1f, 0.008f), 0.003f, C(0.82f, 0.72f, 0.48f, 0.7f, 0, 0.55f)); for (int i = 0; i < 9; i++) Box(n, V(-0.62f + s * 0.14f - 0.07f + i * 0.0175f, 0.965f - Mathf.Abs(i - 4) * 0.0014f, -0.0075f), V(0.0016f, 0.016f, 0.001f), Dark); Box(n, V(-0.62f + s * 0.14f + s * 0.02f, 0.93f, -0.0085f), V(0.002f, 0.07f, 0.001f), C(0.6f, 0.06f, 0.05f), V(0, 0, s * -24)); } for (int i = 0; i < 6; i++) Cyl(n, V(-0.86f + i * 0.096f, 0.835f, -0.012f), 0.016f, 0.024f, Dark, V(90, 0, 0), 18);
        // paper roll, five pens on it
        RBox(n, V(-0.05f, 0.86f, 0.2f), V(0.44f, 0.13f, 0.3f), 0.008f, C(0.24f, 0.26f, 0.25f)); RBox(n, V(-0.05f, 0.932f, 0.19f), V(0.38f, 0.004f, 0.27f), 0.001f, Paper); for (int k = 0; k < 5; k++) { var p = new Vector3[22]; var g = new Random(k + 5); float y = 0; for (int i = 0; i < 22; i++) { y = (i + k * 3) % 7 == 0 ? 0.018f : (i + k * 3) % 7 == 1 ? -0.011f : (float)g.NextDouble() * 0.003f; p[i] = V(-0.23f + i * 0.0168f, 0.935f, 0.09f + k * 0.05f + y); } Tube(n, p, _ => 0.0008f, C(0.1f, 0.12f, 0.3f), 40, 4); Tube(n, new[] { V(0.17f, 0.95f, 0.32f), V(0.15f, 0.96f, 0.2f + k * 0.02f), V(0.127f, 0.937f, 0.09f + k * 0.05f) }, _ => 0.002f, Metal(0.9f), 8, 5); }
        // headphones, laid down in a hurry
        foreach (int s in new[] { -1, 1 }) { Cyl(n, V(0.35f + s * 0.075f, 0.825f, -0.2f), 0.042f, 0.032f, Dark, V(12 * s, 0, 78), 24); Cyl(n, V(0.35f + s * 0.056f, 0.825f, -0.2f), 0.036f, 0.014f, C(0.2f, 0.16f, 0.14f, 1f), V(12 * s, 0, 78), 24); } Tube(n, new[] { V(0.275f, 0.83f, -0.2f), V(0.27f, 0.82f, -0.12f), V(0.31f, 0.813f, -0.03f), V(0.39f, 0.813f, -0.03f), V(0.43f, 0.82f, -0.12f), V(0.425f, 0.83f, -0.2f) }, _ => 0.008f, Dark, 24, 8); Tube(n, new[] { V(0.43f, 0.8f, -0.23f), V(0.55f, 0.797f, -0.25f), V(0.62f, 0.797f, -0.1f), V(0.6f, 0.82f, 0.02f) }, _ => 0.0035f, Dark, 18, 6);
        RBox(n, V(0.62f, 0.9f, 0.18f), V(0.56f, 0.22f, 0.32f), 0.01f, C(0.2f, 0.22f, 0.22f, 0.8f)); for (int i = 0; i < 24; i++) { Cyl(n, V(0.4f + i % 8 * 0.062f, 0.96f - i / 8 * 0.055f, 0.018f), 0.011f, 0.006f, Metal(0.8f), V(90, 0, 0), 14); if (i is 2 or 9 or 13 or 20 or 5) Cyl(n, V(0.4f + i % 8 * 0.062f, 0.96f - i / 8 * 0.055f, 0.003f), 0.007f, 0.04f, i % 2 == 0 ? C(0.55f, 0.1f, 0.08f) : Dark, V(90, 0, 0), 12); } Tube(n, new[] { V(0.524f, 0.96f, -0.016f), V(0.53f, 0.86f, -0.07f), V(0.6f, 0.84f, -0.075f), V(0.71f, 0.9f, -0.016f) }, _ => 0.004f, C(0.5f, 0.1f, 0.08f), 18, 6); Ball(n, V(0.86f, 0.99f, 0.02f), 0.008f, Lit(0.2f, 0.75f, 0.3f));
    });
    /// <summary>Three shelves; the boards at 0.48, 0.90 and 1.30.</summary>
    static void Rack(Node3D r) => On(r, "", n =>
    {
        var m = Metal(0.55f); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(n, V(s * 0.45f, 0.86f, t * 0.17f), V(0.035f, 1.72f, 0.035f), 0.004f, m); foreach (float y in new[] { 0.1f, 0.48f, 0.9f, 1.3f, 1.7f }) RBox(n, V(0, y - 0.01f, 0), V(0.93f, 0.02f, 0.38f), 0.004f, Metal(0.7f)); foreach (float y in new[] { 0.9f, 1.3f }) RBox(n, V(0, y + 0.03f, -0.182f), V(0.93f, 0.03f, 0.008f), 0.002f, m);
        RBox(n, V(-0.2f, 0.19f, 0), V(0.4f, 0.18f, 0.3f), 0.006f, C(0.5f, 0.4f, 0.26f, 1f)); Lines(n, V(-0.34f, 0.22f, -0.152f), 0.26f, 2, 0.03f, Dark, 6); RBox(n, V(0.25f, 0.16f, 0.02f), V(0.32f, 0.12f, 0.26f), 0.03f, C(0.6f, 0.56f, 0.14f, 1f));
    });
    static void Can(Node3D r) => On(r, "", n =>
    {
        var g = C(0.42f, 0.45f, 0.42f, 0.7f); Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.03f, 0), new Vector2(0.033f, 0.004f), new Vector2(0.033f, 0.125f), new Vector2(0.03f, 0.13f), new Vector2(0.014f, 0.134f), new Vector2(0.013f, 0.146f), new Vector2(0.001f, 0.147f) }, 30, 1, true), g, n); Cyl(n, V(0, 0.095f, 0), 0.0336f, 0.02f, C(0.78f, 0.78f, 0.74f), null, 30); Cyl(n, V(0, 0.04f, 0), 0.0336f, 0.008f, C(0.75f, 0.6f, 0.1f), null, 30);
        RBox(n, V(0, 0.151f, -0.004f), V(0.016f, 0.012f, 0.03f), 0.003f, Metal(0.9f)); Tube(n, new[] { V(0, 0.155f, -0.018f), V(0, 0.148f, -0.034f), V(0, 0.11f, -0.042f), V(0, 0.07f, -0.041f) }, _ => 0.004f, Metal(0.9f), 14, 6); Torus(n, V(0.022f, 0.152f, 0.004f), 0.012f, 0.0014f, Metal(1.1f), V(0, 0, 80)); for (int i = 0; i < 4; i++) Ball(n, V(Mathf.Sin(i * 1.57f + 0.7f) * 0.024f, 0.1315f, Mathf.Cos(i * 1.57f + 0.7f) * 0.024f), 0.003f, Dark);
    });
    static void Cutters(Node3D r) => On(r, "", n =>
    {
        var s = Metal(0.9f); var h = C(0.55f, 0.1f, 0.07f, 0.8f); foreach (int k in new[] { -1, 1 }) { Tube(n, new[] { V(k * -0.004f, 0.012f, -0.012f), V(k * 0.012f, 0.012f, 0.02f), V(k * 0.026f, 0.012f, 0.06f), V(k * 0.022f, 0.012f, 0.13f) }, t => 0.0065f + 0.002f * t, h, 18, 10); RBox(n, V(k * 0.007f, 0.012f, -0.034f), V(0.012f, 0.011f, 0.05f), 0.003f, s, V(0, k * -9, 0)); RBox(n, V(k * 0.0035f, 0.012f, -0.052f), V(0.005f, 0.007f, 0.018f), 0.001f, Metal(1.2f), V(0, k * 6, 0)); } Cyl(n, V(0, 0.012f, -0.012f), 0.012f, 0.017f, s, null, 20); Cyl(n, V(0, 0.0212f, -0.012f), 0.005f, 0.002f, Dark, null, 12); Tube(n, new[] { V(-0.012f, 0.012f, 0.022f), V(0, 0.012f, 0.03f), V(0.012f, 0.012f, 0.022f) }, _ => 0.0014f, s, 10, 5);
    });
    /// <summary>In the partition (its middle at z 0): a frame and a drawer front on the booth side.</summary>
    static void Hatch(Node3D r) => On(r, "", n =>
    {
        float f = -AnnexModule.WallT / 2; foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) { float z = e * (-f + 0.012f); RBox(n, V(s * 0.27f, 0, z), V(0.05f, 0.44f, 0.024f), 0.005f, Metal(0.7f)); RBox(n, V(0, s * 0.195f, z), V(0.49f, 0.05f, 0.023f), 0.005f, Metal(0.7f)); BoltZ(n, V(s * 0.27f, 0.17f * e, f - 0.026f), 0.009f, Metal(1.0f)); }
        RBox(n, V(0, 0, f - 0.01f), V(0.488f, 0.338f, 0.02f), 0.006f, Metal(0.9f)); RBox(n, V(0, 0, -f + 0.006f), V(0.488f, 0.338f, 0.012f), 0.003f, Metal(0.35f)); Tube(n, new[] { V(-0.12f, 0.02f, f - 0.02f), V(-0.12f, 0.02f, f - 0.055f), V(0.12f, 0.02f, f - 0.055f), V(0.12f, 0.02f, f - 0.02f) }, _ => 0.009f, Metal(1.0f), 20, 10); RBox(n, V(0, -0.1f, f - 0.0212f), V(0.26f, 0.06f, 0.002f), 0.0005f, Paper); Lines(n, V(-0.11f, -0.083f, f - 0.0225f), 0.22f, 3, 0.015f, Dark, 5);
    });
    /// <summary>The level's corridors, and a red pin at each place.</summary>
    static void Pins(Node3D r) => On(r, "", n =>
    {
        foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.715f, 0, -0.012f), V(0.03f, 0.96f, 0.024f), 0.003f, Metal(0.5f)); RBox(n, V(0, s * 0.465f, -0.0115f), V(1.4f, 0.03f, 0.023f), 0.003f, Metal(0.5f)); } Box(n, V(0, 0, -0.004f), V(1.4f, 0.9f, 0.008f), C(0.7f, 0.72f, 0.7f, 1f)); var k = C(0.22f, 0.27f, 0.33f, 1f); var g = new Random(183); var pts = new List<Vector3>();
        for (int i = 0; i < 5; i++) { float x = -0.56f + i * 0.28f; Box(n, V(x, 0, -0.0085f), V(0.03f, 0.74f - i % 2 * 0.2f, 0.001f), k); for (int j = 0; j < 3; j++) { float y = -0.26f + j * 0.26f; if (i < 4 && (i + j) % 3 != 1) { Box(n, V(x + 0.14f, y, -0.0092f), V(0.25f, 0.03f, 0.001f), k); pts.Add(V(x + 0.04f + 0.2f * (float)g.NextDouble(), y, 0)); } if ((i * 2 + j) % 4 == 0) RBox(n, V(x, y, -0.0096f), V(0.09f, 0.09f, 0.0012f), 0.0003f, k); } }
        foreach (var p in pts.GetRange(0, 7)) { Cyl(n, V(p.X, p.Y, -0.016f), 0.0014f, 0.016f, Metal(1.0f), V(90, 0, 0), 6); Ball(n, V(p.X, p.Y, -0.026f), 0.007f, C(0.62f, 0.07f, 0.06f, 0.5f)); } RBox(n, V(-0.55f, 0.37f, -0.0095f), V(0.2f, 0.09f, 0.002f), 0.0005f, C(0.82f, 0.76f, 0.4f, 1f), V(0, 0, -3)); Lines(n, V(-0.63f, 0.39f, -0.0112f), 0.16f, 3, 0.02f, Dark, 9);
    });
    static void Mic(Node3D r) => On(r, "", n => { for (int i = 0; i < 3; i++) { float a = i * 2.094f; Tube(n, new[] { V(0, 0.22f, 0), V(Mathf.Sin(a) * 0.12f, 0.12f, Mathf.Cos(a) * 0.12f), V(Mathf.Sin(a) * 0.26f, 0.012f, Mathf.Cos(a) * 0.26f) }, _ => 0.011f, Metal(0.5f), 8, 8); } Cyl(n, V(0, 0.85f, 0), 0.012f, 1.34f, Metal(0.7f), null, 14); RBox(n, V(0, 1.52f, -0.01f), V(0.05f, 0.05f, 0.06f), 0.01f, Dark); Cyl(n, V(0, 1.54f, -0.11f), 0.02f, 0.17f, Dark, V(82, 0, 0), 18); BallHi(n, V(0, 1.553f, -0.205f), 0.032f, C(0.16f, 0.165f, 0.17f, 1f)); Tube(n, new[] { V(0, 1.52f, 0.03f), V(0.03f, 1.1f, 0.03f), V(-0.02f, 0.5f, 0.03f), V(0.05f, 0.012f, 0.12f), V(0.1f, 0.01f, 0.5f) }, _ => 0.005f, Dark, 26, 6); });
    /// <summary>On the floor, a scatter of threads that were cut, each end tagged with a scrap of red tape so that nobody sits down on one.</summary>
    static void Snips(Node3D r) => On(r, "", n => { var g = new Random(3); for (int i = 0; i < 9; i++) { var a = V((float)g.NextDouble() * 1.4f - 0.7f, 0.003f, (float)g.NextDouble() - 0.5f); float t = (float)g.NextDouble() * 6; var b = a + V(Mathf.Cos(t) * 0.4f, 0, Mathf.Sin(t) * 0.4f); Tube(n, new[] { a, a.Lerp(b, 0.4f) + V(0.05f, 0.006f, -0.06f), a.Lerp(b, 0.7f) + V(-0.04f, 0.01f, 0.05f), b }, _ => 0.0007f, C(0.75f, 0.8f, 0.86f, 0.25f, 0.6f), 16, 4); RBox(n, a + V(0, 0.002f, 0), V(0.03f, 0.0012f, 0.012f), 0.0003f, C(0.6f, 0.08f, 0.06f), V(0, g.Next(360), 0)); } });
    /// <summary>Steel worn to a bright line, five times over: where it has tied one, and tied one, and tied one.</summary>
    static void Score(Node3D r) => On(r, "", n => { var g = new Random(5); for (int k = 0; k < 5; k++) for (int i = 0; i < 3; i++) RBox(n, V(-0.16f + k * 0.08f + (float)g.NextDouble() * 0.01f, i * 0.05f - 0.05f + (float)g.NextDouble() * 0.02f, -0.0012f), V(0.022f + 0.02f * (float)g.NextDouble(), 0.0022f, 0.0022f), 0.0005f, C(0.66f, 0.68f, 0.7f, 0.35f, 0.5f), V(0, 0, g.Next(-20, 21))); });
}
