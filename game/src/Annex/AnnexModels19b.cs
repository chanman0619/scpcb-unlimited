using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-157 and 160. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels19b
{
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Metal(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static StandardMaterial3D Powder => C(0.43f, 0.42f, 0.41f, 1f);
    static StandardMaterial3D Horn => C(0.2f, 0.17f, 0.14f, 0.55f);
    static StandardMaterial3D Carbon => C(0.075f, 0.08f, 0.085f, 0.5f, 0.15f);
    static StandardMaterial3D Olive => C(0.27f, 0.28f, 0.2f, 0.95f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "blob157": AnnexModels19f.Blob157(r); return true;
            case "jar157": Jar(r, false); return true;
            case "jaropen157": Jar(r, true); return true;
            case "bench157": Bench(r); return true;
            case "sprinkler157": Sprinkler(r); return true;
            case "dryer157": Dryer(r); return true;
            case "drone160": Drone(r); return true;
            case "perch160": Perch(r); return true;
            case "bones160": Bones(r); return true;
            case "chute160": Chute(r); return true;
            case "fusebox160": FuseBox(r); return true;
            case "suits160": Suits(r); return true;
        }
        return AnnexModels19c.Make(name, r);
    }

    // ---------------------------------------------------------------- 157

    static void Jar(Node3D r, bool open)
    {
        Cyl(r, V(0, 0.1f, 0), 0.062f, 0.2f, Glass(0.2f), null, 36); Torus(r, V(0, 0.004f, 0), 0.06f, 0.004f, Glass(0.4f)); Cyl(r, V(0, open ? 0.012f : 0.045f, 0), 0.056f, open ? 0.012f : 0.078f, Powder, null, 30); if (!open) Ball(r, V(0.01f, 0.083f, 0), 0.05f, Powder, V(1, 0.26f, 0.95f));
        Box(r, V(0, 0.1f, -0.0645f), V(0.07f, 0.055f, 0.003f), Paper); Lines(r, V(-0.026f, 0.115f, -0.0664f), 0.05f, 4, 0.011f, Dark, open ? 4 : 7);
        var at = open ? V(0.115f, 0.017f, 0.05f) : V(0, 0.215f, 0); var n = Sub(r, "", at); if (open) n.RotationDegrees = V(6, 0, 4); Cyl(n, default, 0.067f, 0.026f, Steel, null, 36); for (int i = 0; i < 20; i++) { float a = i * Mathf.Tau / 20; Box(n, V(Mathf.Cos(a) * 0.067f, 0, Mathf.Sin(a) * 0.067f), V(0.003f, 0.022f, 0.005f), Dark, V(0, -a * 57.3f, 0)); } Torus(r, V(0, 0.2f, 0), 0.062f, 0.004f, C(0.55f, 0.12f, 0.08f, 0.9f));
    }
    static void Bench(Node3D r)
    {
        RBox(r, V(0, 0.88f, 0), V(2.3f, 0.04f, 0.7f), 0.006f, Metal(0.95f)); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 1.08f, 0.43f, t * 0.29f), V(0.045f, 0.86f, 0.045f), 0.005f, Steel); RBox(r, V(0, 0.22f, 0), V(2.12f, 0.025f, 0.56f), 0.004f, Metal(0.7f)); RBox(r, V(0, 0.96f, 0.33f), V(2.3f, 0.12f, 0.02f), 0.004f, Metal(0.85f));
        foreach (float x in new[] { -0.7f, 0.1f }) { RBox(r, V(x, 0.37f, 0), V(0.5f, 0.27f, 0.4f), 0.012f, C(0.3f, 0.36f, 0.33f, 0.9f)); foreach (int s in new[] { -1, 1 }) RBox(r, V(x + s * 0.17f, 0.42f, -0.206f), V(0.04f, 0.06f, 0.012f), 0.003f, Steel); Box(r, V(x, 0.36f, -0.2025f), V(0.16f, 0.09f, 0.003f), Paper); }
        Cyl(r, V(0.72f, 0.3f, 0), 0.05f, 0.13f, C(0.7f, 0.72f, 0.7f, 0.9f), null, 24); RBox(r, V(0.97f, 0.915f, -0.08f), V(0.16f, 0.03f, 0.12f), 0.006f, Dark); Box(r, V(0.97f, 0.9325f, -0.095f), V(0.1f, 0.004f, 0.045f), C(0.35f, 0.55f, 0.4f, 0.6f, 0, 0.5f));   // (a hygrometer)
    }
    static void Sprinkler(Node3D r)   // hangs from the ceiling (y 0)
    {
        Cyl(r, V(0, -0.012f, 0), 0.05f, 0.02f, C(0.75f, 0.75f, 0.73f, 0.7f), null, 28); Cyl(r, V(0, -0.05f, 0), 0.014f, 0.07f, C(0.6f, 0.48f, 0.22f, 0.5f, 0.3f), null, 16); foreach (int s in new[] { -1, 1 }) Tube(r, new[] { V(s * 0.012f, -0.075f, 0), V(s * 0.026f, -0.1f, 0), V(s * 0.006f, -0.13f, 0) }, _ => 0.0035f, C(0.6f, 0.48f, 0.22f, 0.5f, 0.3f), 14, 8); Cyl(r, V(0, -0.1f, 0), 0.005f, 0.05f, C(0.6f, 0.05f, 0.04f, 0.3f), null, 12);
        Cyl(r, V(0, -0.135f, 0), 0.03f, 0.003f, C(0.6f, 0.48f, 0.22f, 0.5f, 0.3f), null, 24); for (int i = 0; i < 10; i++) { float a = i * Mathf.Tau / 10; Box(r, V(Mathf.Cos(a) * 0.032f, -0.137f, Mathf.Sin(a) * 0.032f), V(0.012f, 0.002f, 0.005f), C(0.6f, 0.48f, 0.22f, 0.5f, 0.3f), V(0, -a * 57.3f, 14)); } Ball(r, V(0, -0.146f, 0), 0.006f, Glass(0.5f), V(0.8f, 1.3f, 0.8f));
    }
    static void Dryer(Node3D r)
    {
        RBox(r, V(0, 0.75f, 0), V(0.9f, 1.36f, 0.5f), 0.018f, C(0.72f, 0.72f, 0.68f, 0.8f)); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Cyl(r, V(s * 0.38f, 0.035f, t * 0.18f), 0.032f, 0.07f, Dark, null, 16); Cyl(r, V(0, 1.02f, -0.249f), 0.25f, 0.012f, Dark, V(90, 0, 0), 44); var f = Sub(r, "Fan", V(0, 1.02f, -0.262f)); Cyl(f, default, 0.045f, 0.02f, Steel, V(90, 0, 0), 20); for (int i = 0; i < 5; i++) { var b = Sub(f, "", default); b.RotationDegrees = V(0, 0, i * 72); RBox(b, V(0, 0.13f, 0), V(0.085f, 0.19f, 0.006f), 0.002f, Metal(0.7f), V(0, 24, 0)); }
        foreach (float q in new[] { 0.07f, 0.13f, 0.19f, 0.25f }) Torus(r, V(0, 1.02f, -0.287f), q, 0.004f, Steel, V(90, 0, 0)); for (int i = 0; i < 4; i++) Box(r, V(0, 1.02f, -0.288f), V(0.5f, 0.007f, 0.006f), Steel, V(0, 0, i * 45));
        for (int i = 0; i < 9; i++) Box(r, V(-0.12f, 0.3f + i * 0.033f, -0.2525f), V(0.52f, 0.012f, 0.007f), Dark); RBox(r, V(0.3f, 0.42f, -0.256f), V(0.2f, 0.3f, 0.02f), 0.005f, C(0.2f, 0.22f, 0.22f, 0.7f)); Cyl(r, V(0.3f, 0.5f, -0.272f), 0.035f, 0.02f, C(0.15f, 0.42f, 0.2f, 0.6f), V(90, 0, 0), 24); Cyl(r, V(0.3f, 0.36f, -0.268f), 0.02f, 0.012f, C(0.2f, 0.05f, 0.04f, 0.6f), V(90, 0, 0), 20); var on = Sub(r, "On", V(0.3f, 0.36f, -0.277f)); Cyl(on, default, 0.017f, 0.008f, C(1, 0.45f, 0.1f, 0.4f, 0, 3), V(90, 0, 0), 20); Tube(r, new[] { V(0.45f, 0.2f, 0.1f), V(0.56f, 0.06f, 0.14f), V(0.62f, 0.02f, 0.22f) }, _ => 0.011f, Dark, 14, 10);
    }

    // ---------------------------------------------------------------- 160

    static void Drone(Node3D r)
    {
        // faces -z. An aircraft that something has grown over: carbon arms, horn along the back, a feeding spike folded under, no camera
        BallHi(r, V(0, 0, 0), 0.17f, Carbon, V(0.85f, 0.5f, 1.35f)); Ball(r, V(0, 0.035f, 0.02f), 0.16f, Horn, V(0.8f, 0.5f, 1.3f)); for (int i = 0; i < 6; i++) { float z = -0.15f + i * 0.066f, k = 1 - Mathf.Abs(i - 2.5f) * 0.16f; Ball(r, V(0, 0.096f * k + 0.012f, z), 0.042f * k, Horn, V(1.7f, 0.7f, 0.8f)); Rod(r, V(0, 0.115f * k, z), V(0, 0.115f * k + 0.05f * k, z + 0.03f), 0.011f * k, C(0.32f, 0.27f, 0.2f, 0.5f), 0.002f); }
        // the head end: a row of dull lenses where the camera was, and mouth parts
        for (int i = 0; i < 5; i++) BallHi(r, V(-0.06f + i * 0.03f, 0.012f + (i % 2) * 0.012f, -0.212f + Mathf.Abs(i - 2) * 0.011f), 0.0135f, C(0.13f, 0.02f, 0.015f, 0.15f, 0, 0.25f)); foreach (int s in new[] { -1, 1 }) Tube(r, new[] { V(s * 0.045f, -0.03f, -0.19f), V(s * 0.075f, -0.07f, -0.25f), V(s * 0.02f, -0.095f, -0.285f) }, t => Mathf.Lerp(0.014f, 0.002f, t), Horn, 16, 10);
        Tube(r, new[] { V(0, -0.06f, 0.1f), V(0, -0.13f, 0.03f), V(0, -0.135f, -0.14f), V(0, -0.12f, -0.27f) }, t => Mathf.Lerp(0.021f, 0.003f, t), C(0.36f, 0.33f, 0.24f, 0.4f), 26, 12); Ball(r, V(0, -0.085f, 0.12f), 0.055f, C(0.42f, 0.44f, 0.16f, 0.3f), V(0.85f, 0.7f, 1.3f));
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.DegToRad(45 + i * 90); var d = V(Mathf.Sin(a), 0, Mathf.Cos(a)); var hub = d * 0.39f + V(0, 0.045f, 0); Tube(r, new[] { d * 0.1f, d * 0.24f + V(0, 0.035f, 0), hub }, t => Mathf.Lerp(0.026f, 0.017f, t), Carbon, 14, 12); foreach (float q in new[] { 0.17f, 0.24f, 0.31f }) Ball(r, d * q + V(0, 0.034f, 0), 0.027f, Horn, V(0.95f, 0.85f, 0.95f)); Cyl(r, hub, 0.032f, 0.055f, Carbon, null, 24); Torus(r, hub + V(0, 0.02f, 0), 0.032f, 0.004f, C(0.5f, 0.32f, 0.12f, 0.5f, 0.3f)); Torus(r, hub + V(0, 0.03f, 0), 0.168f, 0.0065f, Horn);
            for (int k = 0; k < 3; k++) { float b = k * Mathf.Tau / 3 + i; Rod(r, hub + V(0, 0.01f, 0), hub + V(Mathf.Cos(b) * 0.165f, 0.03f, Mathf.Sin(b) * 0.165f), 0.004f, Carbon); }
            var ro = Sub(r, "Rotor" + i, hub + V(0, 0.046f, 0)); Cyl(ro, V(0, 0.004f, 0), 0.012f, 0.02f, Dark, null, 16); foreach (int s in new[] { -1, 1 }) RBox(ro, V(s * 0.078f, 0.004f, 0), V(0.146f, 0.004f, 0.02f), 0.0015f, Carbon, V(s * 13, 0, 0));
            // a leg under each arm, hooked, for landing and for holding on
            Tube(r, new[] { d * 0.2f + V(0, 0.01f, 0), d * 0.255f + V(0, -0.09f, 0), d * 0.225f + V(0, -0.158f, 0), d * 0.19f + V(0, -0.175f, 0) }, t => Mathf.Lerp(0.012f, 0.003f, t), Horn, 18, 9);
        }
        Box(r, V(0.09f, 0.052f, 0.115f), V(0.05f, 0.006f, 0.03f), C(0.5f, 0.5f, 0.47f, 0.8f), V(0, 0, -34));   // (what's left of a serial plate)
    }
    static void Perch(Node3D r)
    {
        // a steel post with a gnawed timber across it, and what has run down it
        Cyl(r, V(0, 0.02f, 0), 0.34f, 0.04f, Metal(0.6f), null, 36); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; BoltY(r, V(Mathf.Cos(a) * 0.28f, 0.044f, Mathf.Sin(a) * 0.28f), 0.018f, Steel); } Cyl(r, V(0, 1.4f, 0), 0.055f, 2.74f, Metal(0.75f), null, 24); RBox(r, V(0, 2.8f, 0), V(1.7f, 0.13f, 0.16f), 0.02f, AnnexKit.Mat("wood.jpg", new Color(0.6f, 0.55f, 0.48f))); foreach (int s in new[] { -1, 1 }) Rod(r, V(0, 2.3f, 0), V(s * 0.6f, 2.74f, 0), 0.02f, Steel);
        var g = new Random(160); for (int i = 0; i < 14; i++) { float x = -0.75f + 1.5f * (float)g.NextDouble(); Box(r, V(x, 2.866f, -0.03f + 0.06f * (float)g.NextDouble()), V(0.012f, 0.005f, 0.07f), C(0.25f, 0.19f, 0.13f, 1), V(0, g.Next(-25, 25), 0)); } for (int i = 0; i < 5; i++) { float x = -0.5f + i * 0.25f; Rod(r, V(x, 2.86f, -0.0825f), V(x + 0.02f, 2.74f - i * 7 % 3 * 0.01f, -0.083f), 0.006f, C(0.5f, 0.5f, 0.3f, 0.7f), 0.002f); }
    }
    static void Bones(Node3D r)
    {
        // clean, light and dry; a sheep's, from the look of it
        var b = C(0.74f, 0.71f, 0.62f, 0.95f); Tube(r, new[] { V(-0.4f, 0.06f, 0), V(-0.15f, 0.09f, 0.04f), V(0.15f, 0.08f, 0.02f), V(0.38f, 0.05f, -0.03f) }, _ => 0.017f, b, 24, 9); for (int i = 0; i < 12; i++) Ball(r, V(-0.38f + i * 0.066f, 0.075f + 0.02f * Mathf.Sin(i * 0.3f), 0.03f * Mathf.Sin(i * 0.35f)), 0.024f, b, V(0.7f, 1.1f, 1));
        for (int i = 0; i < 6; i++) foreach (int s in new[] { -1, 1 }) { float x = -0.17f + i * 0.066f, w = 0.17f - Mathf.Abs(i - 2) * 0.018f; Tube(r, new[] { V(x, 0.09f, 0.03f), V(x + 0.01f, 0.15f, s * w * 0.8f), V(x + 0.03f, 0.07f, s * w), V(x + 0.04f, 0.012f, s * w * 0.75f) }, t => Mathf.Lerp(0.008f, 0.005f, t), b, 14, 7); }
        void Long(Vector3 p, Vector3 q) { Rod(r, p, q, 0.012f, b); foreach (var e in new[] { p, q }) Ball(r, e, 0.022f, b); } Long(V(-0.45f, 0.022f, 0.2f), V(-0.25f, 0.022f, 0.31f)); Long(V(0.4f, 0.022f, 0.21f), V(0.55f, 0.022f, 0.05f)); Long(V(0.3f, 0.022f, -0.3f), V(0.08f, 0.022f, -0.34f)); BallHi(r, V(-0.56f, 0.075f, -0.03f), 0.07f, b, V(1.25f, 0.95f, 0.8f)); Ball(r, V(-0.66f, 0.05f, -0.035f), 0.045f, b, V(1.6f, 0.75f, 0.8f)); foreach (int s in new[] { -1, 1 }) Ball(r, V(-0.595f, 0.09f, -0.03f + s * 0.048f), 0.02f, Dark, V(1, 1, 0.5f));
        Cyl(r, V(0.05f, 0.004f, 0), 0.32f, 0.004f, C(0.27f, 0.27f, 0.2f, 0.9f), null, 30);
    }
    static void Chute(Node3D r)   // against the wall behind (+z)
    {
        RBox(r, V(0, 1.15f, -0.26f), V(0.86f, 2.3f, 0.5f), 0.012f, Metal(0.72f)); Box(r, V(0, 0.62f, -0.512f), V(0.66f, 0.66f, 0.008f), Dark); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.355f, 0.62f, -0.518f), V(0.05f, 0.76f, 0.02f), Steel); Box(r, V(0, 0.975f, -0.518f), V(0.66f, 0.05f, 0.02f), Steel); RBox(r, V(0, 0.27f, -0.62f), V(0.76f, 0.05f, 0.3f), 0.006f, Metal(0.6f)); var h = Sub(r, "Hatch", V(0, 0.95f, -0.53f)); RBox(h, V(0, -0.33f, 0), V(0.62f, 0.64f, 0.018f), 0.004f, Metal(0.9f)); RBox(h, V(0, -0.55f, -0.018f), V(0.2f, 0.03f, 0.02f), 0.004f, Steel);
        RBox(r, V(0.2f, 1.45f, -0.525f), V(0.24f, 0.3f, 0.03f), 0.005f, C(0.2f, 0.22f, 0.22f, 0.7f)); Rod(r, V(0.2f, 1.42f, -0.54f), V(0.2f, 1.54f, -0.62f), 0.011f, Steel); Ball(r, V(0.2f, 1.55f, -0.625f), 0.024f, C(0.6f, 0.07f, 0.05f, 0.5f)); RBox(r, V(-0.18f, 1.48f, -0.522f), V(0.26f, 0.12f, 0.02f), 0.004f, Dark); Box(r, V(-0.18f, 1.48f, -0.5365f), V(0.22f, 0.08f, 0.003f), C(0.5f, 0.09f, 0.05f, 0.5f, 0, 0.7f)); Inst(Lathe(new[] { new Vector2(0.2f, 0), new Vector2(0.24f, 0.05f), new Vector2(0.4f, 0.45f), new Vector2(0.41f, 0.46f), new Vector2(0.38f, 0.45f), new Vector2(0.2f, 0.04f) }, 4), Metal(0.66f), r, V(0, 2.3f, -0.29f), V(0, 45, 0), V(1.2f, 1, 0.7f));
    }
    static void FuseBox(Node3D r)
    {
        RBox(r, V(0, 0, -0.06f), V(0.42f, 0.56f, 0.12f), 0.008f, C(0.34f, 0.37f, 0.36f, 0.75f)); Box(r, V(0, 0.02f, -0.1235f), V(0.34f, 0.42f, 0.006f), Dark); for (int y = 0; y < 3; y++) for (int x = 0; x < 4; x++) { RBox(r, V(-0.12f + x * 0.08f, 0.14f - y * 0.12f, -0.134f), V(0.05f, 0.085f, 0.016f), 0.003f, C(0.12f, 0.12f, 0.13f, 0.6f)); RBox(r, V(-0.12f + x * 0.08f, 0.14f - y * 0.12f + (x == 2 && y == 1 ? -0.018f : 0.014f), -0.146f), V(0.02f, 0.03f, 0.014f), 0.003f, x == 2 && y == 1 ? C(0.7f, 0.1f, 0.06f, 0.5f) : C(0.65f, 0.64f, 0.6f, 0.6f)); }
        foreach (float x in new[] { -0.12f, 0.02f, 0.12f }) Cyl(r, V(x, 0.62f, -0.05f), 0.016f, 0.68f, Steel, null, 14); var d = Sub(r, "Door", V(-0.21f, 0, -0.122f)); d.RotationDegrees = V(0, -118, 0); RBox(d, V(0.205f, 0, 0), V(0.41f, 0.55f, 0.008f), 0.003f, C(0.36f, 0.39f, 0.38f, 0.75f)); Box(d, V(0.2f, 0.08f, -0.0085f), V(0.13f, 0.12f, 0.002f), C(0.75f, 0.6f, 0.1f, 0.7f)); foreach (int s in new[] { -1, 1 }) Cyl(r, V(-0.21f, s * 0.2f, -0.124f), 0.007f, 0.06f, Steel, null, 10);
    }
    static void Suits(Node3D r)
    {
        Box(r, V(0, 1.9f, -0.03f), V(1.8f, 0.1f, 0.05f), Metal(0.7f)); for (int k = 0; k < 2; k++)
        {
            float x = -0.45f + k * 0.9f; var n = Sub(r, "", V(x, 0, -0.27f)); Rod(n, V(0, 1.88f, 0.22f), V(0, 1.86f, 0), 0.012f, Steel); var plate = C(0.23f, 0.25f, 0.27f, 0.6f, 0.25f); Ball(n, V(0, 1.2f, 0), 0.26f, Olive, V(0.85f, 1.35f, 0.58f)); RBox(n, V(0, 1.3f, -0.15f), V(0.36f, 0.4f, 0.05f), 0.02f, plate); RBox(n, V(0, 1.0f, -0.145f), V(0.32f, 0.16f, 0.045f), 0.018f, plate);
            foreach (int s in new[] { -1, 1 }) { Ball(n, V(s * 0.25f, 1.47f, 0), 0.1f, plate, V(1, 0.75f, 1.1f)); Tube(n, new[] { V(s * 0.24f, 1.46f, 0), V(s * 0.32f, 1.2f, 0), V(s * 0.31f, 0.9f, -0.03f) }, t => Mathf.Lerp(0.075f, 0.055f, t), Olive, 16, 14); RBox(n, V(s * 0.325f, 1.03f, -0.045f), V(0.1f, 0.2f, 0.09f), 0.02f, plate); Ball(n, V(s * 0.31f, 0.84f, -0.03f), 0.055f, Dark, V(0.8f, 1.2f, 0.9f)); Tube(n, new[] { V(s * 0.1f, 0.98f, 0), V(s * 0.12f, 0.55f, 0), V(s * 0.12f, 0.14f, 0) }, t => Mathf.Lerp(0.115f, 0.08f, t), Olive, 16, 14); RBox(n, V(s * 0.12f, 0.36f, -0.085f), V(0.13f, 0.3f, 0.035f), 0.012f, plate); RBox(n, V(s * 0.12f, 0.055f, -0.045f), V(0.12f, 0.11f, 0.29f), 0.03f, Dark); }
            BallHi(n, V(0, 1.7f, 0), 0.15f, plate, V(0.9f, 1.02f, 1)); RBox(n, V(0, 1.69f, -0.14f), V(0.19f, 0.07f, 0.03f), 0.012f, C(0.05f, 0.06f, 0.06f, 0.15f)); if (k == 1) for (int i = 0; i < 5; i++) Cyl(n, V(-0.07f + i * 0.036f, 1.36f - i % 2 * 0.03f, -0.1765f), 0.006f, 0.004f, Dark, V(90, 0, 0), 12);
        }
    }
}
