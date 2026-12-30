using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-158 and 159. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels19c
{
    static StandardMaterial3D Metal(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Cream => C(0.68f, 0.67f, 0.6f, 0.85f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "arm158": Arm(r); return true;
            case "table158": OpTable(r); return true;
            case "console158": Console(r); return true;
            case "jar158": Jar(r, 0); return true;
            case "soul158": Jar(r, 1); return true;
            case "shelf158": Shelf(r); return true;
            case "chair158": Chair(r); return true;
            case "manual158": Manual(r); return true;
            case "sign159": Sign(r, true); return true;
            case "hold159": { var n = Sub(r, "", default); n.RotationDegrees = V(0, 180, 0); Sign(n, false); return true; }
            case "bench159": Bench(r); return true;
            case "generator159": Generator(r); return true;
            case "house159": House(r); return true;
            case "shots159": Shots(r); return true;
        }
        return AnnexModels19d.Make(name, r);
    }

    // ---------------------------------------------------------------- 158

    /// <summary>Hangs from the ceiling (y 0). "Drop" slides down out of its sleeve; "Claw0..2" turn at their knuckles to close.</summary>
    static void Arm(Node3D r)
    {
        RBox(r, V(0, -0.03f, 0), V(0.7f, 0.05f, 0.7f), 0.01f, Metal(0.6f)); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) BoltY(r, V(s * 0.29f, -0.062f, t * 0.29f), 0.02f, Steel); Cyl(r, V(0, -0.2f, 0), 0.19f, 0.3f, Cream, null, 40); for (int i = 0; i < 3; i++) Torus(r, V(0, -0.1f - i * 0.1f, 0), 0.191f, 0.007f, Dark); Cyl(r, V(0, -0.45f, 0), 0.115f, 0.22f, Metal(0.75f), null, 36); Torus(r, V(0, -0.555f, 0), 0.113f, 0.012f, Dark);
        Tube(r, new[] { V(0.17f, -0.08f, 0.1f), V(0.27f, -0.24f, 0.12f), V(0.23f, -0.42f, 0.06f), V(0.1f, -0.5f, 0.03f) }, _ => 0.017f, Dark, 24, 12); Tube(r, new[] { V(-0.17f, -0.08f, 0.08f), V(-0.25f, -0.26f, 0.05f), V(-0.2f, -0.44f, 0), V(-0.1f, -0.5f, 0) }, _ => 0.012f, C(0.42f, 0.09f, 0.06f, 0.85f), 24, 12);
        var d = Sub(r, "Drop", default); Cyl(d, V(0, 0.5f, 0), 0.075f, 2.3f, Metal(0.9f), null, 32); Cyl(d, V(0, -0.69f, 0), 0.105f, 0.1f, Cream, null, 36); Torus(d, V(0, -0.74f, 0), 0.1f, 0.01f, Dark); BallHi(d, V(0, -0.75f, 0), 0.07f, C(0.1f, 0.11f, 0.13f, 0.25f), V(1, 0.7f, 1)); var g = Sub(d, "Lit", V(0, -0.79f, 0)); BallHi(g, default, 0.032f, C(0.75f, 0.9f, 1f, 0.3f, 0, 3.5f));
        for (int i = 0; i < 3; i++)
        {
            var arm = Sub(d, "", V(0, -0.72f, 0)); arm.RotationDegrees = V(0, i * 120, 0); var c = Sub(arm, "Claw" + i, V(0, 0, 0.1f)); Cyl(c, default, 0.024f, 0.06f, Dark, V(0, 0, 90), 18); Tube(c, new[] { V(0, 0, 0), V(0, -0.1f, 0.13f), V(0, -0.25f, 0.13f) }, t => Mathf.Lerp(0.02f, 0.016f, t), Metal(0.85f), 20, 12); Ball(c, V(0, -0.25f, 0.13f), 0.021f, Dark); Tube(c, new[] { V(0, -0.25f, 0.13f), V(0, -0.38f, 0.08f), V(0, -0.47f, 0.0f) }, t => Mathf.Lerp(0.015f, 0.002f, t), Steel, 20, 12);
        }
    }
    static void OpTable(Node3D r)
    {
        RBox(r, V(0, 0.05f, 0), V(0.62f, 0.1f, 0.5f), 0.02f, Metal(0.6f)); Cyl(r, V(0, 0.36f, 0), 0.09f, 0.56f, Metal(0.8f), null, 32); RBox(r, V(0, 0.68f, 0), V(1.95f, 0.05f, 0.62f), 0.012f, Metal(0.9f)); foreach (var (x, w) in new[] { (-0.62f, 0.62f), (0.02f, 0.62f), (0.66f, 0.62f) }) RBox(r, V(x, 0.735f, 0), V(w, 0.065f, 0.58f), 0.026f, C(0.2f, 0.25f, 0.23f, 0.85f));
        foreach (float x in new[] { -0.45f, 0.5f }) { RBox(r, V(x, 0.7725f, 0), V(0.07f, 0.012f, 0.6f), 0.004f, C(0.36f, 0.27f, 0.16f, 0.95f)); RBox(r, V(x, 0.783f, 0.1f), V(0.085f, 0.01f, 0.06f), 0.003f, Steel); } foreach (int s in new[] { -1, 1 }) Rod(r, V(-0.9f, 0.7f, s * 0.335f), V(0.9f, 0.7f, s * 0.335f), 0.009f, Steel);
    }
    static void Console(Node3D r)
    {
        RBox(r, V(0, 0.42f, 0), V(1.3f, 0.84f, 0.55f), 0.015f, Cream); RBox(r, V(0, 0.93f, 0.08f), V(1.3f, 0.2f, 0.36f), 0.015f, Metal(0.55f), V(-18, 0, 0)); RBox(r, V(0, 1.23f, 0.2f), V(1.24f, 0.5f, 0.12f), 0.015f, Cream); for (int i = 0; i < 3; i++) Box(r, V(-0.4f + i * 0.4f, 0.4f, -0.2775f), V(0.34f, 0.6f, 0.004f), Metal(0.7f));
        // the slot for the jar (right of whoever stands at it), a dial, the big switch
        var s = Sub(r, "Slot", V(-0.42f, 0.86f, -0.16f)); Cyl(s, default, 0.062f, 0.04f, Dark, null, 32); Torus(s, V(0, 0.022f, 0), 0.056f, 0.007f, Steel); Cyl(r, V(0.42f, 1.27f, 0.135f), 0.1f, 0.02f, Dark, V(90, 0, 0), 36); Cyl(r, V(0.42f, 1.27f, 0.1225f), 0.088f, 0.004f, Paper, V(90, 0, 0), 36); var nd = Sub(r, "Needle", V(0.42f, 1.27f, 0.118f)); Box(nd, V(0, 0.034f, 0), V(0.005f, 0.075f, 0.002f), C(0.5f, 0.06f, 0.04f, 0.7f));
        RBox(r, V(0.45f, 0.875f, -0.17f), V(0.14f, 0.05f, 0.1f), 0.008f, C(0.45f, 0.08f, 0.05f, 0.8f)); Rod(r, V(0.45f, 0.9f, -0.17f), V(0.45f, 1.0f, -0.2f), 0.011f, Steel); Ball(r, V(0.45f, 1.005f, -0.2f), 0.02f, Dark); for (int i = 0; i < 5; i++) Cyl(r, V(-0.1f + i * 0.075f, 1.12f, 0.135f), 0.013f, 0.014f, Dark, V(90, 0, 0), 18); var l = Sub(r, "Ready", V(-0.35f, 1.32f, 0.133f)); BoxLamp(l, C(0.25f, 0.95f, 0.4f, 0.4f, 0, 2.4f)); var b = Sub(r, "Boot", V(-0.2f, 1.32f, 0.133f)); BoxLamp(b, C(1f, 0.6f, 0.12f, 0.4f, 0, 2.4f));
    }
    static void BoxLamp(Node3D n, Material m) => RBox(n, default, V(0.09f, 0.045f, 0.012f), 0.004f, m);
    /// <summary>7.6 cm across, 17.8 cm high, standing on y 0.</summary>
    static void Jar(Node3D r, int soul)
    {
        Cyl(r, V(0, 0.085f, 0), 0.036f, 0.13f, Glass(0.2f), null, 36); r.GetChild(r.GetChildCount() - 1).SetMeta(Sn.Of("see_thru"), true); foreach (float y in new[] { 0.01f, 0.162f }) { Cyl(r, V(0, y, 0), 0.038f, 0.02f, Steel, null, 36); Torus(r, V(0, y + (y < 0.1f ? 0.0115f : -0.0115f), 0), 0.037f, 0.0022f, Dark); } for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3; Rod(r, V(Mathf.Cos(a) * 0.0385f, 0.02f, Mathf.Sin(a) * 0.0385f), V(Mathf.Cos(a) * 0.0385f, 0.152f, Mathf.Sin(a) * 0.0385f), 0.002f, Steel); } Cyl(r, V(0, 0.175f, 0), 0.012f, 0.006f, Brass, null, 18);
        if (soul == 0) return;
        // a paper band round the foot of it: whose it is, three times over so that it reads from any side (Scp158.WriteLabel)
        var tag = Sub(r, "Tag", V(0, 0.044f, 0)); tag.Visible = false; Cyl(tag, default, 0.0414f, 0.021f, C(0.86f, 0.83f, 0.74f), null, 48); foreach (float y in new[] { -0.0112f, 0.0112f }) Torus(tag, V(0, y, 0), 0.0412f, 0.0012f, Steel);
        for (int i = 0; i < 3 * Scp158.LabelLen; i++)
        {
            var l = new Label3D { Name = "C" + i, PixelSize = 0.00022f, FontSize = 48, Modulate = new Color(0.08f, 0.07f, 0.07f), OutlineSize = 0, Shaded = true, DoubleSided = false, AlphaCut = Label3D.AlphaCutMode.Discard }; if (AnnexPlates.Courier is { } f) l.Font = f; tag.AddChild(l);
        }
        var m = C(1f, 0.86f, 0.6f, 0.5f, 0, 2.2f); var s = Sub(r, "Soul", V(0, 0.085f, 0)); Blob(s, default, 0.017f, m, V(0.9f, 1.5f, 0.9f), 158, 0.3f, 18, 24); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3; Tube(s, new[] { V(0, 0.01f, 0), V(Mathf.Cos(a) * 0.017f, 0.03f, Mathf.Sin(a) * 0.017f), V(Mathf.Cos(a + 1.3f) * 0.013f, 0.05f, Mathf.Sin(a + 1.3f) * 0.013f) }, t => Mathf.Lerp(0.005f, 0.001f, t), m, 16, 8); } foreach (var c in s.GetChildren()) c.SetMeta(Sn.Of("lit_own"), true);
    }
    static void Shelf(Node3D r)
    {
        foreach (int s in new[] { -1, 1 }) { foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 0.72f, 0.95f, t * 0.15f), V(0.035f, 1.9f, 0.035f), 0.004f, Metal(0.6f)); } foreach (float y in new[] { 0.16f, 0.6f, 1.045f, 1.5f }) RBox(r, V(0, y, 0), V(1.42f, 0.024f, 0.32f), 0.004f, Metal(0.85f));
        var g = new Random(1580); foreach (float y in new[] { 0.613f, 1.513f }) for (int i = 0; i < 6; i++) { if (g.Next(5) == 0) continue; var j = Sub(r, "", V(-0.55f + i * 0.22f, y, 0.02f + 0.05f * (float)g.NextDouble())); j.RotationDegrees = V(0, g.Next(360), 0); Jar(j, 1); } for (int i = 0; i < 3; i++) RBox(r, V(-0.45f + i * 0.44f, 0.27f, 0), V(0.34f, 0.19f, 0.25f), 0.01f, C(0.4f, 0.33f, 0.23f, 1f));
    }
    static void Chair(Node3D r)
    {
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Rod(r, V(s * 0.2f, 0, t * 0.2f), V(s * 0.18f, 0.44f, t * 0.18f), 0.012f, Steel); RBox(r, V(0, 0.45f, 0), V(0.44f, 0.035f, 0.43f), 0.012f, C(0.24f, 0.29f, 0.27f, 0.9f)); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.19f, 0.44f, 0.2f), V(s * 0.18f, 0.9f, 0.26f), 0.012f, Steel); RBox(r, V(0, 0.78f, 0.245f), V(0.4f, 0.24f, 0.03f), 0.012f, C(0.24f, 0.29f, 0.27f, 0.9f), V(7, 0, 0));
    }
    static void Manual(Node3D r)
    {
        var p = C(0.72f, 0.66f, 0.52f, 1f); RBox(r, V(0, 0.012f, 0), V(0.21f, 0.024f, 0.28f), 0.003f, C(0.15f, 0.2f, 0.27f, 0.95f)); Box(r, V(0.004f, 0.026f, 0.004f), V(0.196f, 0.006f, 0.266f), p); LinesFlat(r, V(-0.08f, 0.0295f, 0.03f), 0.15f, 6, 0.016f, Dark, 158); var ch = C(0.05f, 0.045f, 0.04f, 1f); var g = new Random(158); for (int i = 0; i < 9; i++) Ball(r, V(-0.1f + i * 0.025f, 0.024f, -0.125f + 0.03f * (float)g.NextDouble()), 0.026f, ch, V(1, 0.35f, 1));
    }

    // ---------------------------------------------------------------- 159

    /// <summary>Middle at the origin, 62 cm wide, read from -z. "Glow" is the gas lit; "Cord" hangs to a socket under a window.</summary>
    static void Sign(Node3D r, bool cord)
    {
        RBox(r, V(0, 0, 0.02f), V(0.62f, 0.3f, 0.018f), 0.008f, C(0.07f, 0.07f, 0.075f, 0.8f)); foreach (int s in new[] { -1, 1 }) { Rod(r, V(s * 0.24f, 0.15f, 0.02f), V(s * 0.24f, 0.19f, 0.03f), 0.003f, Steel); Torus(r, V(s * 0.24f, 0.196f, 0.033f), 0.009f, 0.002f, Steel, V(90, 0, 0)); } RBox(r, V(-0.24f, -0.166f, 0.022f), V(0.1f, 0.05f, 0.036f), 0.006f, Dark); RBox(r, V(-0.24f, -0.166f, -0.0f), V(0.022f, 0.028f, 0.01f), 0.003f, C(0.45f, 0.45f, 0.42f, 0.8f));
        var off = C(0.56f, 0.5f, 0.48f, 0.35f); var g = Sub(r, "Glow", default); var red = C(1f, 0.16f, 0.12f, 0.4f, 0, 3.2f); var blue = C(0.2f, 0.45f, 1f, 0.4f, 0, 2.6f); Letters(r, 0.0062f, off); Letters(g, 0.0074f, red); Border(r, 0.0045f, off); Border(g, 0.0056f, blue); g.Visible = false;
        if (!cord) return; var c = Sub(r, "Cord", default); Tube(c, new[] { V(-0.24f, -0.19f, 0.022f), V(-0.27f, -0.45f, 0.0f), V(-0.2f, -0.8f, 0.01f), V(-0.24f, -1.12f, 0.0f) }, _ => 0.004f, Dark, 30, 8); RBox(c, V(-0.24f, -1.14f, 0.0f), V(0.035f, 0.045f, 0.03f), 0.005f, Dark); c.Visible = false;
    }
    static void Border(Node3D n, float t, Material m) { var p = new List<Vector3>(); for (int i = 0; i <= 48; i++) { float a = i * Mathf.Tau / 48, c = Mathf.Cos(a), s = Mathf.Sin(a); p.Add(V(0.285f * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.35f), 0.125f * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.35f), -0.006f)); } Tube(n, p, _ => t, m, 120, 10); }
    static void Letters(Node3D n, float t, Material m)
    {
        const float z = -0.008f, h = 0.075f; void L(float cx, params (float u, float v)[] q) { for (int i = 0; i + 1 < q.Length; i++) { var a = V(cx - q[i].u * 0.042f, q[i].v * h, z); var b = V(cx - q[i + 1].u * 0.042f, q[i + 1].v * h, z); Rod(n, a, b, t, m); } foreach (var (u, v) in q) Ball(n, V(cx - u * 0.042f, v * h, z), t, m); }
        var o = new List<Vector3>(); for (int i = 0; i <= 32; i++) { float a = i * Mathf.Tau / 32; o.Add(V(0.183f - Mathf.Cos(a) * 0.046f, Mathf.Sin(a) * h, z)); } Tube(n, o, _ => t, m, 80, 10);
        L(0.061f, (-1, -1), (-1, 1), (0.6f, 1), (1, 0.7f), (1, 0.3f), (0.6f, 0), (-1, 0)); L(-0.061f, (1, 1), (-1, 1), (-1, -1), (1, -1)); L(-0.061f, (-1, 0), (0.7f, 0)); L(-0.183f, (-1, -1), (-1, 1), (1, -1), (1, 1));
    }
    static void Bench(Node3D r)
    {
        var w = AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.55f, 0.45f)); RBox(r, V(0, 0.88f, 0), V(1.8f, 0.045f, 0.68f), 0.006f, w); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 0.83f, 0.43f, t * 0.28f), V(0.07f, 0.86f, 0.07f), 0.006f, w); RBox(r, V(0, 0.2f, 0), V(1.6f, 0.03f, 0.5f), 0.004f, w); foreach (float x in new[] { -0.45f, -0.18f }) { RBox(r, V(x, 0.36f, 0), V(0.22f, 0.29f, 0.34f), 0.02f, C(0.42f, 0.09f, 0.06f, 0.85f)); Cyl(r, V(x, 0.52f, -0.1f), 0.022f, 0.03f, Dark, null, 18); Torus(r, V(x, 0.525f, 0.05f), 0.045f, 0.008f, C(0.42f, 0.09f, 0.06f, 0.85f), V(90, 0, 0)); }
        RBox(r, V(0.4f, 0.3f, 0), V(0.5f, 0.17f, 0.34f), 0.01f, C(0.3f, 0.32f, 0.28f, 0.95f));
    }
    static void Generator(Node3D r)
    {
        foreach (int s in new[] { -1, 1 }) { Tube(r, new[] { V(s * 0.36f, 0.03f, -0.24f), V(s * 0.36f, 0.03f, 0.24f), V(s * 0.36f, 0.5f, 0.24f), V(s * 0.36f, 0.5f, -0.24f), V(s * 0.36f, 0.03f, -0.24f) }, _ => 0.015f, Dark, 60, 12); } foreach (float z in new[] { -0.2f, 0.2f }) { Rod(r, V(-0.36f, 0.07f, z), V(0.36f, 0.07f, z), 0.014f, Dark); Rod(r, V(-0.36f, 0.5f, z), V(0.36f, 0.5f, z), 0.014f, Dark); }
        RBox(r, V(0, 0.42f, 0), V(0.56f, 0.13f, 0.36f), 0.035f, C(0.45f, 0.1f, 0.06f, 0.8f)); Cyl(r, V(0.12f, 0.495f, 0), 0.032f, 0.025f, Dark, null, 24); RBox(r, V(-0.14f, 0.22f, 0), V(0.27f, 0.25f, 0.28f), 0.02f, Metal(0.55f)); for (int i = 0; i < 6; i++) RBox(r, V(-0.14f, 0.13f + i * 0.036f, 0), V(0.3f, 0.01f, 0.31f), 0.003f, Dark); Cyl(r, V(0.16f, 0.21f, 0), 0.115f, 0.28f, Metal(0.75f), V(0, 0, 90), 36); RBox(r, V(0.17f, 0.25f, -0.185f), V(0.23f, 0.15f, 0.06f), 0.006f, C(0.2f, 0.21f, 0.2f, 0.8f)); foreach (float x in new[] { 0.12f, 0.21f }) Cyl(r, V(x, 0.25f, -0.218f), 0.026f, 0.01f, Paper, V(90, 0, 0), 24); Cyl(r, V(-0.14f, 0.2f, -0.16f), 0.075f, 0.03f, Dark, V(90, 0, 0), 28);
    }
    static void House(Node3D r)
    {
        // one to eight: a floor with rubble on it and one wall still up, its window whole
        RBox(r, V(0, 0.36f, 0), V(1.5f, 0.72f, 1.1f), 0.01f, C(0.24f, 0.26f, 0.25f, 0.9f)); Box(r, V(0, 0.735f, 0), V(1.5f, 0.03f, 1.1f), C(0.3f, 0.3f, 0.22f, 1f)); var br = AnnexKit.Mat("brickwall.jpg", new Color(0.8f, 0.72f, 0.66f)); var cl = C(0.62f, 0.57f, 0.48f, 1f); const float z = -0.36f, y = 0.75f;
        foreach (var (x, yy, w, h) in new[] { (-0.42f, 0.2f, 0.28f, 0.4f), (0.17f, 0.2f, 0.12f, 0.4f), (0.48f, 0.2f, 0.12f, 0.4f), (-0.085f, 0.055f, 0.39f, 0.11f), (-0.085f, 0.355f, 0.39f, 0.09f), (0.325f, 0.37f, 0.19f, 0.06f) }) Box(r, V(x, y + yy, z), V(w, h, 0.05f), cl);
        RBox(r, V(0.325f, y + 0.17f, z + 0.004f), V(0.185f, 0.335f, 0.022f), 0.004f, C(0.2f, 0.28f, 0.2f, 0.85f)); Ball(r, V(0.26f, y + 0.16f, z - 0.013f), 0.007f, Brass); Box(r, V(-0.085f, y + 0.21f, z), V(0.38f, 0.19f, 0.008f), Glass(0.24f)); foreach (float x in new[] { -0.272f, 0.102f, -0.085f }) Box(r, V(x, y + 0.21f, z - 0.004f), V(0.012f, 0.2f, 0.024f), Paper); foreach (float yy in new[] { 0.116f, 0.304f }) Box(r, V(-0.085f, y + yy, z - 0.004f), V(0.38f, 0.012f, 0.026f), Paper);
        var g = new Random(159); for (int i = 0; i < 60; i++) { float s = 0.02f + 0.05f * (float)g.NextDouble(); Box(r, V(-0.6f + 1.2f * (float)g.NextDouble(), y + s * 0.35f, -0.26f + 0.72f * (float)g.NextDouble()), V(s * 1.4f, s, s), i % 3 == 0 ? br : i % 3 == 1 ? cl : C(0.25f, 0.18f, 0.12f, 1f), V(g.Next(40), g.Next(180), g.Next(40))); } for (int i = 0; i < 7; i++) Rod(r, V(-0.45f + 0.15f * i, y + 0.01f, -0.2f + 0.1f * (i % 4)), V(-0.38f + 0.15f * i, y + 0.08f + 0.02f * (i % 3), 0.1f + 0.1f * (i % 4)), 0.011f, C(0.16f, 0.11f, 0.08f, 1f)); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.535f, y + 0.045f, -0.12f), V(0.05f, 0.09f, 0.44f), cl);
    }
    static void Shots(Node3D r)
    {
        RBox(r, V(0, 0, -0.012f), V(1.3f, 0.8f, 0.02f), 0.004f, C(0.46f, 0.35f, 0.22f, 1f)); var g = new Random(1590); for (int i = 0; i < 4; i++)
        {
            float x = 0.46f - i * 0.307f, y = i % 2 * 0.05f - 0.02f; var n = Sub(r, "", V(x, y, -0.025f)); n.RotationDegrees = V(0, 0, -3 + i * 2); Box(n, default, V(0.27f, 0.34f, 0.003f), Paper); Box(n, V(0, 0.025f, -0.0055f), V(0.24f, 0.24f, 0.002f), C(0.48f, 0.48f, 0.46f, 1f)); Box(n, V(0, -0.055f, -0.0105f), V(0.24f, 0.08f, 0.002f), C(0.27f, 0.27f, 0.25f, 1f)); float top = i == 0 ? 0.07f : 0.05f; Box(n, V(0, 0.01f, -0.0155f), V(0.12f, top * 1.3f, 0.002f), C(0.68f, 0.67f, 0.63f, 1f)); Box(n, V(0.015f, 0.018f, -0.0205f), V(0.05f, 0.035f, 0.002f), C(0.16f, 0.17f, 0.18f, 0.6f)); if (i == 0) for (int k = 0; k < 6; k++) Box(n, V(0, 0.06f + k * 0.009f, -0.0205f), V(0.15f - k * 0.024f, 0.009f, 0.002f), C(0.2f, 0.2f, 0.19f, 1f)); else for (int k = 0; k < 5 + i * 3; k++) Box(n, V(-0.1f + 0.2f * (float)g.NextDouble(), -0.035f - 0.03f * (float)g.NextDouble(), -0.0205f - k * 0.0006f), V(0.016f, 0.01f, 0.001f), C(0.12f, 0.12f, 0.12f, 1f), V(0, 0, g.Next(90))); if (i == 3) { Box(n, V(-0.045f, -0.005f, -0.0235f), V(0.013f, 0.045f, 0.002f), C(0.15f, 0.16f, 0.12f, 1f)); Ball(n, V(-0.045f, 0.024f, -0.0235f), 0.007f, C(0.55f, 0.5f, 0.45f, 1f), V(1, 1, 0.2f)); } Ball(n, V(0, 0.157f, -0.004f), 0.008f, C(0.5f, 0.07f, 0.05f, 0.7f));
        }
    }
}
