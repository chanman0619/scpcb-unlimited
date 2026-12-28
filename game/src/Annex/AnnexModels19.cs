using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-156 to 160. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels19
{
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Metal(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static StandardMaterial3D Linen => C(0.78f, 0.78f, 0.74f, 1f);
    static StandardMaterial3D Aril => C(0.36f, 0.012f, 0.03f, 0.35f);
    static StandardMaterial3D ArilDark => C(0.22f, 0.008f, 0.02f, 0.4f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "bag156": Bag(r); return true;
            case "bowl156": Bowl(r); return true;
            case "table156": Table(r); return true;
            case "patient156": Patient(r); return true;
            case "calendar156": Calendar(r); return true;
            case "chiller156": Chiller(r); return true;
            case "field156": Field(r); return true;
        }
        return AnnexModels19b.Make(name, r);
    }

    // ---------------------------------------------------------------- 156

    /// <summary>A seed in its flesh: fat at one end, pointed at the other, a paler heart showing through.</summary>
    static ArrayMesh? _aril; static ArrayMesh ArilMesh => _aril ??= Lathe(new[] { new Vector2(0.0004f, 0), new Vector2(0.0036f, 0.0012f), new Vector2(0.0050f, 0.0042f), new Vector2(0.0042f, 0.0078f), new Vector2(0.0020f, 0.0106f), new Vector2(0.0003f, 0.0118f) }, 9);
    static void Bag(Node3D r)
    {
        // a small zip bag, laid nearly flat, with five in the corner
        var film = Glass(0.2f, new Color(0.86f, 0.9f, 0.92f)); RBox(r, V(0, 0.008f, 0), V(0.075f, 0.013f, 0.1f), 0.006f, film); Box(r, V(0, 0.0085f, -0.047f), V(0.077f, 0.004f, 0.004f), C(0.55f, 0.1f, 0.1f, 0.6f)); Box(r, V(0, 0.0155f, -0.027f), V(0.05f, 0.0012f, 0.022f), Paper);
        LinesFlat(r, V(-0.02f, 0.0172f, -0.033f), 0.04f, 3, 0.006f, Dark, 156); var g = new Random(5); for (int i = 0; i < 5; i++) Inst(ArilMesh, i % 2 == 0 ? Aril : ArilDark, r, V(-0.014f + i % 3 * 0.014f, 0.007f, 0.012f + i / 3 * 0.015f), V(80, g.Next(360), 0));
    }
    static void Bowl(Node3D r)
    {
        var glaze = C(0.74f, 0.72f, 0.66f, 0.45f); Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.055f, 0), new Vector2(0.058f, 0.012f), new Vector2(0.07f, 0.018f), new Vector2(0.108f, 0.05f), new Vector2(0.126f, 0.088f), new Vector2(0.129f, 0.09f), new Vector2(0.124f, 0.088f), new Vector2(0.104f, 0.052f), new Vector2(0.066f, 0.026f), new Vector2(0.001f, 0.022f) }, 44), glaze, r);
        foreach (float y in new[] { 0.056f, 0.074f }) Torus(r, V(0, y, 0), y < 0.06f ? 0.1115f : 0.1205f, 0.0014f, C(0.2f, 0.26f, 0.42f, 0.5f));
        // all 181 of them, heaped
        var g = new Random(181); int n = 0; for (int ring = 0; n < 181; ring++) { float y = 0.045f + ring * 0.0085f, rad = ring < 5 ? 0.082f + ring * 0.007f : 0.110f - (ring - 5) * 0.022f; if (rad < 0.004f) rad = 0.004f; int c = Math.Min(181 - n, ring < 5 ? 20 : Math.Max(1, (int)(rad * 330))); for (int i = 0; i < c; i++, n++) { float a = i * Mathf.Tau / c + ring * 0.7f, q = rad * (ring < 5 ? 0.94f + 0.06f * (float)g.NextDouble() : 0.45f + 0.55f * Mathf.Sqrt((float)g.NextDouble())); Inst(ArilMesh, g.Next(3) == 0 ? ArilDark : Aril, r, V(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q), V(g.Next(180), g.Next(360), g.Next(180))); } }
        Ball(r, V(0, 0.052f, 0), 0.075f, ArilDark, V(1, 0.45f, 1));
    }
    static void Table(Node3D r)
    {
        RBox(r, V(0, 0.84f, 0), V(1.3f, 0.04f, 0.7f), 0.006f, Metal(0.95f)); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) { RBox(r, V(s * 0.6f, 0.41f, t * 0.3f), V(0.04f, 0.82f, 0.04f), 0.005f, Steel); Cyl(r, V(s * 0.6f, 0.01f, t * 0.3f), 0.03f, 0.02f, Dark, null, 16); }
        RBox(r, V(0, 0.2f, 0), V(1.18f, 0.02f, 0.58f), 0.004f, Metal(0.7f));
        // the counting tray, the tweezers and today's tally
        RBox(r, V(-0.42f, 0.866f, 0.05f), V(0.26f, 0.012f, 0.18f), 0.005f, C(0.2f, 0.32f, 0.26f, 0.8f)); for (int i = 0; i < 9; i++) Box(r, V(-0.53f + i * 0.0275f, 0.8735f, 0.05f), V(0.003f, 0.005f, 0.15f), C(0.3f, 0.44f, 0.37f, 0.8f)); foreach (int s in new[] { -1, 1 }) Rod(r, V(-0.36f, 0.878f, -0.13f), V(-0.24f, 0.871f, -0.1f + s * 0.006f), 0.0022f, Steel, 0.001f);
        RBox(r, V(0.44f, 0.866f, 0.02f), V(0.2f, 0.01f, 0.28f), 0.004f, AnnexModels12.Wood, V(0, -8, 0)); Box(r, V(0.44f, 0.8735f, 0.02f), V(0.18f, 0.003f, 0.25f), Paper, V(0, -8, 0)); for (int i = 0; i < 9; i++) Box(r, V(0.42f + i % 2 * 0.004f, 0.8757f, -0.07f + i * 0.022f), V(0.1f, 0.002f, 0.004f), Dark, V(0, -8, 0)); RBox(r, V(0.46f, 0.879f, 0.135f), V(0.08f, 0.012f, 0.018f), 0.003f, Steel, V(0, -8, 0));
        Cyl(r, V(0.16f, 0.876f, -0.24f), 0.03f, 0.032f, Glass(0.25f), null, 24);
    }
    /// <summary>A hospital bed and somebody in it, on their back with the sheet to the chest (head at +z). Quite still.</summary>
    static void Patient(Node3D r)
    {
        var fr = C(0.62f, 0.65f, 0.64f, 0.7f); RBox(r, V(0, 0.42f, 0), V(0.86f, 0.06f, 1.92f), 0.01f, fr); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) { Cyl(r, V(s * 0.38f, 0.24f, t * 0.86f), 0.018f, 0.34f, Steel, null, 14); Torus(r, V(s * 0.38f, 0.045f, t * 0.86f), 0.032f, 0.011f, Dark, V(0, 0, 90)); }
        foreach (int t in new[] { -1, 1 }) { float top = t > 0 ? 1.0f : 0.8f; Tube(r, new[] { V(-0.4f, 0.42f, t * 0.97f), V(-0.4f, top - 0.06f, t * 0.97f), V(-0.34f, top, t * 0.97f), V(0.34f, top, t * 0.97f), V(0.4f, top - 0.06f, t * 0.97f), V(0.4f, 0.42f, t * 0.97f) }, _ => 0.016f, fr, 40, 12); foreach (float x in new[] { -0.2f, 0, 0.2f }) Rod(r, V(x, 0.45f, t * 0.97f), V(x, top, t * 0.97f), 0.008f, fr); }
        RBox(r, V(0, 0.52f, 0), V(0.82f, 0.14f, 1.86f), 0.035f, Linen); RBox(r, V(0, 0.615f, 0.7f), V(0.5f, 0.09f, 0.32f), 0.03f, C(0.86f, 0.86f, 0.82f, 1));
        // under the sheet: feet, knees, hips, folded arms
        var sh = C(0.7f, 0.73f, 0.72f, 1f); RBox(r, V(0, 0.6f, -0.22f), V(0.8f, 0.035f, 1.36f), 0.015f, sh); foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * 0.09f, 0.66f, -0.8f), 0.06f, sh, V(0.8f, 1.4f, 0.8f)); Tube(r, new[] { V(s * 0.09f, 0.62f, -0.76f), V(s * 0.1f, 0.64f, -0.36f), V(s * 0.09f, 0.65f, 0.02f) }, t => Mathf.Lerp(0.05f, 0.095f, t), sh, 16, 14); } Ball(r, V(0, 0.65f, 0.22f), 0.19f, sh, V(1.05f, 0.62f, 1.55f));
        RBox(r, V(0, 0.715f, 0.445f), V(0.5f, 0.02f, 0.09f), 0.008f, C(0.86f, 0.86f, 0.82f, 1)); var gown = C(0.44f, 0.55f, 0.55f, 1); Ball(r, V(0, 0.65f, 0.47f), 0.16f, gown, V(1.35f, 0.6f, 0.75f)); var skin = C(0.62f, 0.56f, 0.52f, 0.85f);
        Cyl(r, V(0, 0.68f, 0.59f), 0.048f, 0.1f, skin, V(84, 0, 0), 18); BallHi(r, V(0, 0.735f, 0.72f), 0.092f, skin, V(0.86f, 0.95f, 1.12f)); Ball(r, V(0, 0.738f, 0.765f), 0.095f, C(0.15f, 0.11f, 0.08f, 1), V(0.92f, 0.86f, 0.9f)); Ball(r, V(0, 0.83f, 0.69f), 0.013f, skin, V(0.8f, 1.3f, 1.4f)); foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * 0.032f, 0.812f, 0.715f), 0.013f, C(0.52f, 0.45f, 0.43f, 0.9f), V(1.3f, 0.45f, 0.8f)); Ball(r, V(s * 0.082f, 0.735f, 0.73f), 0.016f, skin, V(0.4f, 1, 1.2f)); } Box(r, V(0, 0.8145f, 0.652f), V(0.042f, 0.004f, 0.006f), C(0.3f, 0.03f, 0.05f, 0.5f));
        // the chart, hung on the foot
        RBox(r, V(0.1f, 0.62f, -0.996f), V(0.2f, 0.27f, 0.012f), 0.004f, AnnexModels12.Wood); Box(r, V(0.1f, 0.61f, -1.0045f), V(0.17f, 0.23f, 0.003f), Paper); Lines(r, V(0.03f, 0.69f, -1.0062f), 0.14f, 8, 0.02f, Dark, 19); RBox(r, V(0.1f, 0.745f, -1.006f), V(0.07f, 0.018f, 0.01f), 0.003f, Steel);
    }
    static void Calendar(Node3D r)
    {
        Box(r, V(0, 0, -0.004f), V(0.42f, 0.56f, 0.006f), Paper); Box(r, V(0, 0.17f, -0.0085f), V(0.38f, 0.17f, 0.003f), C(0.42f, 0.36f, 0.2f, 0.9f)); for (int i = 0; i < 7; i++) { float x = -0.15f + i * 0.05f; Rod(r, V(x, 0.09f, -0.0105f), V(x + 0.01f * (i % 3 - 1), 0.17f + i * 31 % 5 * 0.011f, -0.0105f), 0.0018f, C(0.62f, 0.52f, 0.22f, 1)); }
        var ink = C(0.25f, 0.25f, 0.28f, 1); foreach (int m in new[] { -1, 1 }) { Box(r, V(m * 0.1f, 0.045f, -0.0085f), V(0.12f, 0.014f, 0.003f), ink); for (int w = 0; w < 5; w++) for (int d = 0; d < 7; d++) Box(r, V(m * 0.1f - 0.072f + d * 0.024f, 0.01f - w * 0.044f, -0.0085f), V(0.009f, 0.011f, 0.003f), ink); Torus(r, V(m * 0.1f + 0.024f * (m < 0 ? 1 : -2), 0.01f - (m < 0 ? 3 : 2) * 0.044f, -0.0095f), 0.0165f, 0.0018f, C(0.6f, 0.03f, 0.03f, 0.8f), V(90, 0, 0)); }
        Cyl(r, V(0, 0.27f, -0.009f), 0.005f, 0.008f, Steel, V(90, 0, 0), 12); Box(r, V(0.09f, -0.235f, -0.0085f), V(0.13f, 0.005f, 0.003f), C(0.5f, 0.04f, 0.04f, 1));
    }
    static void Chiller(Node3D r)
    {
        RBox(r, V(0, 0, -0.2f), V(1.3f, 0.42f, 0.38f), 0.018f, Metal(1.05f)); foreach (int s in new[] { -1, 1 }) { Cyl(r, V(s * 0.32f, 0, -0.394f), 0.165f, 0.012f, Dark, V(90, 0, 0), 40); foreach (float q in new[] { 0.05f, 0.085f, 0.12f, 0.155f }) Torus(r, V(s * 0.32f, 0, -0.405f), q, 0.0028f, Steel, V(90, 0, 0)); for (int i = 0; i < 3; i++) Box(r, V(s * 0.32f, 0, -0.4045f), V(0.31f, 0.005f, 0.005f), Steel, V(0, 0, i * 60)); }
        for (int i = 0; i < 7; i++) Rod(r, V(-0.55f + i * 0.17f + i % 2 * 0.03f, -0.21f, -0.3f), V(-0.55f + i * 0.17f + i % 2 * 0.03f, -0.25f - i * 13 % 5 * 0.012f, -0.3f), 0.006f, Glass(0.45f, new Color(0.85f, 0.93f, 1)), 0.001f); Tube(r, new[] { V(0.6f, 0.12f, -0.12f), V(0.74f, 0.12f, -0.12f), V(0.78f, 0.2f, -0.1f), V(0.78f, 0.5f, -0.1f) }, _ => 0.022f, C(0.12f, 0.12f, 0.13f, 0.95f), 20, 12);
    }
    static void Field(Node3D r)
    {
        // a rolling field of dead grass, a tree with nothing on it, and him
        var earth = C(0.15f, 0.14f, 0.12f, 1); var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); float Y(float x, float z) => 0.35f * Mathf.Sin(x * 0.11f + 1) * Mathf.Sin(z * 0.13f) * Mathf.Clamp(new Vector2(x, z).Length() / 12, 0, 1); const int N = 28; const float S = 60;
        for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { Vector3 P(int a, int b) { float x = -S + 2 * S * a / N, z = -S + 2 * S * b / N; return V(x, Y(x, z), z); } foreach (var p in new[] { P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j), P(i + 1, j + 1), P(i, j + 1) }) { st.SetUV(new Vector2(p.X, p.Z)); st.AddVertex(p); } } st.GenerateNormals(); Inst(st.Commit(), AnnexModels7.TwoSided(earth), r);
        var blade = new SurfaceTool(); blade.Begin(Mesh.PrimitiveType.Triangles); var g = new Random(156); float F() => (float)g.NextDouble();
        for (int i = 0; i < 5200; i++) { float d = 0.7f + 26 * F() * F(), a = F() * Mathf.Tau, x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d, h = 0.12f + 0.3f * F(), w = 0.006f + 0.006f * F(), t = F() * Mathf.Tau; var b = V(x, Y(x, z), z); var s = V(Mathf.Cos(t), 0, Mathf.Sin(t)) * w; var lean = V(0.1f + 0.1f * F(), 0, 0.07f * (F() - 0.5f)) * h * 2; blade.SetNormal(Vector3.Up); blade.AddVertex(b - s); blade.SetNormal(Vector3.Up); blade.AddVertex(b + s); blade.SetNormal(Vector3.Up); blade.AddVertex(b + lean + Vector3.Up * h); } Inst(blade.Commit(), AnnexModels7.TwoSided(C(0.3f, 0.28f, 0.22f, 1)), r);
        var bark = C(0.1f, 0.09f, 0.085f, 1); var foot = V(-4.2f, Y(-4.2f, -10) - 0.1f, -10); void Limb(Vector3 at, Vector3 dir, float len, float rad, int depth) { var side = V(F() - 0.5f, F() * 0.3f, F() - 0.5f) * len * 0.35f; var end = at + dir * len; Tube(r, new[] { at, at + dir * len * 0.5f + side * 0.6f, end }, t => Mathf.Lerp(rad, rad * 0.55f, t), bark, 8, depth > 2 ? 10 : 6); if (depth == 0) return; int n = depth > 2 ? 4 : 3; for (int i = 0; i < n; i++) { var nd = (dir + V(F() - 0.5f, F() * 0.5f - 0.1f, F() - 0.5f) * 1.7f).Normalized(); Limb(end - dir * len * 0.12f * i, nd, len * (0.58f + 0.2f * F()), rad * 0.55f, depth - 1); } } Limb(foot, V(0.08f, 1, 0.05f).Normalized(), 2.3f, 0.23f, 4);
        // a man in a long dark coat, too far off to have a face, and pale enough to see that he hasn't
        var m = Sub(r, "Man", V(1.2f, 0, -28)); var coat = C(0.045f, 0.045f, 0.055f, 1); var pale = C(0.78f, 0.78f, 0.76f, 0.9f, 0, 0.25f); Inst(Lathe(new[] { new Vector2(0.001f, 0.03f), new Vector2(0.25f, 0.03f), new Vector2(0.2f, 0.55f), new Vector2(0.16f, 1.05f), new Vector2(0.205f, 1.4f), new Vector2(0.17f, 1.52f), new Vector2(0.06f, 1.58f), new Vector2(0.001f, 1.59f) }, 26), coat, m, null, null, V(1, 1, 0.68f));
        foreach (int s in new[] { -1, 1 }) { Tube(m, new[] { V(s * 0.19f, 1.47f, 0), V(s * 0.245f, 1.15f, 0.02f), V(s * 0.235f, 0.84f, -0.03f) }, t => Mathf.Lerp(0.058f, 0.042f, t), coat, 14, 12); Ball(m, V(s * 0.235f, 0.77f, -0.035f), 0.036f, pale, V(0.7f, 1.7f, 0.9f)); } Cyl(m, V(0, 1.6f, 0), 0.05f, 0.09f, pale, null, 18); BallHi(m, V(0, 1.745f, 0), 0.108f, pale, V(0.83f, 1.16f, 0.95f)); foreach (int s in new[] { -1, 1 }) Ball(m, V(s * 0.034f, 1.755f, -0.088f), 0.017f, C(0.12f, 0.12f, 0.13f, 1), V(1.1f, 0.8f, 0.8f));
    }
}
