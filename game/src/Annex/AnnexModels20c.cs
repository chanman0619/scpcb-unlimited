using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-174, 175 and 176. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels20c
{
    /// <summary>Painted steel; Tread is chequer plate, for what's walked on.</summary>
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static StandardMaterial3D Tread(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Skin => C(0.72f, 0.5f, 0.36f, 0.8f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "dummy174": Dummy(r); return true;
            case "hold174": { var n = Sub(r, "", default); n.RotationDegrees = V(0, 180, 0); Dummy(n); return true; }
            case "box174": Box174(r); return true;
            case "unit174": Unit(r); return true;
            case "pills174": Pills(r); return true;
            case "medcab174": MedCab(r); return true;
            case "map175": Parchment(r); return true;
            case "safe175": Safe(r); return true;
            case "frame175": Frame(r); return true;
            case "panel175": Panel(r); return true;
            case "plate175": Plate175(r); return true;
            case "pot175": Pot(r); return true;
            case "case175": CrateBox(r); return true;
            case "machine176": Machine(r); return true;
            case "scrap176": Scrap(r); return true;
            case "camera176": Camera176(r); return true;
            case "analysis176": Analysis(r); return true;
            case "desk176": Desk176(r); return true;
            case "standing176": Standing(r); return true;
        }
        return AnnexModels20d.Make(name, r);
    }

    // ---------------------------------------------------------------- 174

    /// <summary>The figure, 53 cm if it stood; sitting, its seat at y 0, facing -z. "Plain" and "Sad" are its two faces (Scp174 shows one of
    /// them to each pair of eyes), "Cam" the one that cameras and mirrors get, "Jaw" the slotted chin of the plain one.</summary>
    static void Dummy(Node3D r)
    {
        var coat = C(0.17f, 0.15f, 0.2f, 1f); var shirt = C(0.62f, 0.58f, 0.48f, 1f); var trous = C(0.24f, 0.2f, 0.17f, 1f); var shoe = C(0.09f, 0.07f, 0.06f, 0.7f); var red = C(0.45f, 0.09f, 0.08f, 1f);
        On(r, "", n =>
        {
            Tube(n, new[] { V(0, 0.02f, 0.005f), V(0, 0.09f, 0.004f), V(0, 0.165f, 0), V(0, 0.205f, 0) }, t => t < 0.5f ? 0.056f : Mathf.Lerp(0.062f, 0.036f, (t - 0.5f) * 2), coat, 18, 22, true); Tube(n, new[] { V(0, 0.04f, -0.034f), V(0, 0.12f, -0.036f), V(0, 0.19f, -0.022f) }, t => 0.027f, shirt, 12, 14, true); Cyl(n, V(0, 0.212f, 0), 0.019f, 0.03f, Skin, null, 16);
            foreach (int s in new[] { -1, 1 })
            {
                Tube(n, new[] { V(s * 0.012f, 0.198f, -0.032f), V(s * 0.03f, 0.15f, -0.058f), V(s * 0.022f, 0.08f, -0.061f) }, _ => 0.0075f, C(0.13f, 0.115f, 0.16f, 1f), 12, 8, true);   // lapels
                Tube(n, new[] { V(s * 0.056f, 0.182f, 0), V(s * 0.088f, 0.12f, -0.006f), V(s * 0.082f, 0.062f, -0.045f), V(s * 0.07f, 0.034f, -0.086f) }, t => Mathf.Lerp(0.022f, 0.017f, t), coat, 18, 14, true); BallHi(n, V(s * 0.068f, 0.029f, -0.098f), 0.0155f, Skin, V(0.85f, 0.7f, 1.2f)); for (int i = 0; i < 4; i++) Rod(n, V(s * 0.068f + (i - 1.5f) * 0.0064f, 0.028f, -0.106f), V(s * 0.068f + (i - 1.5f) * 0.0072f, 0.021f, -0.124f), 0.0036f, Skin);
                Torus(n, V(s * 0.0705f, 0.036f, -0.083f), 0.0165f, 0.0032f, shirt, V(64, 0, 0));
                Tube(n, new[] { V(s * 0.03f, 0.026f, -0.01f), V(s * 0.043f, 0.026f, -0.1f), V(s * 0.05f, 0.022f, -0.17f), V(s * 0.054f, 0.021f, -0.222f) }, t => Mathf.Lerp(0.031f, 0.02f, t), trous, 20, 16, true); RBox(n, V(s * 0.057f, 0.036f, -0.232f), V(0.038f, 0.074f, 0.027f), 0.0125f, shoe, V(-9, 0, -s * 9)); Box(n, V(s * 0.057f, 0.035f, -0.2475f), V(0.034f, 0.066f, 0.005f), C(0.05f, 0.04f, 0.035f), V(-9, 0, -s * 9));
            }
            foreach (int s in new[] { -1, 1 }) Inst(new PrismMesh { Size = V(0.026f, 0.03f, 0.01f) }, red, n, V(s * 0.0145f, 0.196f, -0.04f), V(0, 0, s * 90)); Ball(n, V(0, 0.196f, -0.043f), 0.0065f, red); foreach (float y in new[] { 0.155f, 0.12f, 0.085f }) Ball(n, V(0.002f, y, -0.0635f), 0.0042f, Brass);
            // what the years did: a patch, stitches, a scorched cuff, a crack in the seat
            RBox(n, V(0.047f, 0.052f, -0.125f), V(0.028f, 0.004f, 0.03f), 0.0015f, C(0.32f, 0.26f, 0.18f, 1f), V(-6, 8, -20)); Stitches(n, V(0.036f, 0.1f, 0.046f), V(-0.03f, 0.15f, 0.049f), V(0.004f, 0.007f, 0), 7, 0.0009f, C(0.55f, 0.5f, 0.4f)); for (int i = 0; i < 6; i++) Box(n, V(-0.075f + i * 0.0045f, 0.026f + i % 2 * 0.002f, -0.073f), V(0.003f, 0.012f, 0.002f), C(0.08f, 0.07f, 0.09f), V(0, 0, i * 9 - 20));
        });
        foreach (var (nm, sad) in new[] { ("Plain", false), ("Sad", true), ("Cam", true) }) { var h = Sub(r, nm, V(0, 0.268f, 0)); Head(h, sad); h.Visible = !sad; }
    }
    static void Head(Node3D h, bool sad)
    {
        var hair = C(0.2f, 0.1f, 0.05f, 0.9f); var line = C(0.16f, 0.08f, 0.05f, 0.9f);
        On(h, "", n =>
        {
            BallHi(n, V(0, 0.012f, 0), 0.052f, Skin, V(0.94f, 1.08f, 0.98f)); BallHi(n, V(0, -0.024f, -0.008f), 0.038f, Skin, V(0.95f, 0.85f, 0.95f)); BallHi(n, V(0, 0.026f, 0.007f), 0.0525f, hair, V(0.99f, 1f, 1f)); for (int i = 0; i < 7; i++) Tube(n, new[] { V(-0.034f + i * 0.0115f, 0.07f, -0.012f), V(-0.038f + i * 0.0125f, 0.06f, -0.043f), V(-0.03f + i * 0.0125f, 0.042f, -0.0505f) }, t => 0.007f * (1.15f - t), hair, 10, 8, true);
            foreach (int s in new[] { -1, 1 })
            {
                BallHi(n, V(s * 0.051f, 0.004f, 0.004f), 0.0125f, Skin, V(0.5f, 1.1f, 0.8f)); var e = V(s * 0.0195f, 0.0125f, -0.0445f); BallHi(n, e, 0.0105f, C(0.86f, 0.84f, 0.77f, 0.6f), V(1.1f, 0.92f, 0.6f));
                float gy = sad ? 0.0014f : 0; BallHi(n, e + V(0, gy, -0.0054f), 0.0054f, C(0.17f, 0.3f, 0.36f, 0.4f), V(1, 1, 0.35f)); BallHi(n, e + V(0, gy, -0.007f), 0.0027f, C(0.02f, 0.02f, 0.02f, 0.3f), V(1, 1, 0.35f)); if (sad) BallHi(n, e + V(s * -0.0012f, gy + 0.002f, -0.0082f), 0.0011f, C(1, 1, 1, 0.2f, 0, 0.6f), V(1, 1, 0.4f));
                // brows: level and jaunty, or up in the middle
                Tube(n, sad ? new[] { e + V(s * -0.0085f, 0.0205f, 0.0005f), e + V(s * 0.001f, 0.0165f, -0.0005f), e + V(s * 0.0125f, 0.0105f, 0.0035f) } : new[] { e + V(s * -0.0085f, 0.0145f, -0.0005f), e + V(s * 0.001f, 0.0185f, -0.0005f), e + V(s * 0.0125f, 0.0155f, 0.0035f) }, t => 0.0023f * (1.2f - t * 0.6f), line, 10, 7, true);
                Tube(n, sad ? new[] { e + V(s * -0.0115f, 0.0072f, -0.0002f), e + V(0, 0.0074f, -0.0042f), e + V(s * 0.0118f, 0.0012f, 0.001f) } : new[] { e + V(s * -0.0115f, 0.003f, -0.0002f), e + V(0, 0.0098f, -0.0035f), e + V(s * 0.0118f, 0.003f, 0.001f) }, _ => 0.0014f, line, 10, 6, true);
                BallHi(n, V(s * 0.029f, -0.0085f, -0.0385f), 0.0095f, C(0.68f, 0.31f, 0.24f, 0.85f), V(1, 0.9f, 0.42f));
                Rod(n, V(s * 0.0165f, -0.0175f, -0.0432f), V(s * 0.0155f, -0.05f, -0.0265f), 0.0008f, line);   // the slots of the jaw
                if (sad) BallHi(n, e + V(s * 0.006f, -0.0135f, 0.0012f), 0.0026f, C(0.75f, 0.85f, 0.9f, 0.15f), V(0.8f, 1.5f, 0.5f));
            }
            BallHi(n, V(0, 0.0005f, -0.0525f), 0.0075f, C(0.74f, 0.45f, 0.34f, 0.8f), V(0.9f, 0.9f, 1)); Tube(n, new[] { V(0.024f, 0.055f, -0.034f), V(0.031f, 0.04f, -0.0385f), V(0.028f, 0.026f, -0.042f) }, _ => 0.0009f, line, 8, 5);   // a crack in the paint
            Tube(n, new[] { V(-0.0145f, -0.0185f, -0.044f), V(0, -0.0172f, -0.0485f), V(0.0145f, -0.0185f, -0.044f) }, _ => 0.0019f, C(0.5f, 0.12f, 0.1f), 10, 7, true);
        });
        var j = Sub(h, "Jaw", V(0, -0.028f, 0)); On(j, "", n => { Tube(n, sad ? new[] { V(-0.013f, -0.0005f, -0.0435f), V(0, 0.005f, -0.0482f), V(0.013f, -0.0005f, -0.0435f) } : new[] { V(-0.013f, 0.0055f, -0.0435f), V(0, 0.0032f, -0.0475f), V(0.013f, 0.0055f, -0.0435f) }, _ => 0.0023f, C(0.55f, 0.13f, 0.11f), 10, 8, true); RBox(n, V(0, -0.0085f, -0.0325f), V(0.0285f, 0.0205f, 0.024f), 0.0075f, Skin); });
    }

    /// <summary>The steel container it came back out of, 0.8 by 0.55 and 0.75 high: foam inside, the lid up against the back.</summary>
    static void Box174(Node3D r) => On(r, "", n =>
    {
        var m = Metal(0.55f); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.39f, 0.4f, 0), V(0.02f, 0.7f, 0.55f), m); foreach (int s in new[] { -1, 1 }) Box(n, V(0, s < 0 ? 0.3f : 0.4f, s * 0.265f), V(0.76f, s < 0 ? 0.5f : 0.7f, 0.02f), m); RBox(n, V(0, 0.03f, 0), V(0.82f, 0.06f, 0.57f), 0.006f, Dark);
        var foam = C(0.1f, 0.1f, 0.11f, 1f); Box(n, V(0, 0.27f, 0), V(0.76f, 0.42f, 0.51f), foam); for (int i = 0; i < 8; i++) for (int j = 0; j < 5; j++) Inst(new PrismMesh { Size = V(0.09f, 0.022f, 0.095f) }, foam, n, V(-0.333f + i * 0.095f, 0.4905f, -0.204f + j * 0.102f), V(0, (i + j) % 2 * 90, 0)); RBox(n, V(0, 0.79f, 0.31f), V(0.82f, 0.56f, 0.035f), 0.006f, m, V(9, 0, 0)); Box(n, V(0, 0.79f, 0.283f), V(0.7f, 0.45f, 0.025f), foam, V(9, 0, 0));
        foreach (float x in new[] { -0.25f, 0.25f }) { RBox(n, V(x, 0.5f, -0.283f), V(0.06f, 0.09f, 0.016f), 0.003f, Steel); Cyl(n, V(x, 0.735f, 0.29f), 0.012f, 0.1f, Steel, V(0, 0, 90), 12); } Box(n, V(0, 0.36f, -0.2765f), V(0.3f, 0.12f, 0.003f), C(0.72f, 0.58f, 0.1f)); Lines(n, V(0, 0.395f, -0.2785f), 0.24f, 4, 0.024f, Dark, 74); foreach (int s in new[] { -1, 1 }) Torus(n, V(s * 0.405f, 0.45f, 0), 0.06f, 0.008f, Dark, V(0, 0, 90));
    });
    /// <summary>Storage racking with shut crates, 1.5 wide, 2.0 high.</summary>
    static void Unit(Node3D r) => On(r, "", n =>
    {
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { Box(n, V(a * 0.73f, 1.0f, b * 0.22f), V(0.04f, 2f, 0.04f), Metal(0.5f)); } foreach (float y in new[] { 0.12f, 0.78f, 1.44f }) { Box(n, V(0, y, 0), V(1.42f, 0.03f, 0.48f), Metal(0.6f)); Box(n, V(0, y - 0.03f, -0.235f), V(1.42f, 0.05f, 0.012f), C(0.7f, 0.35f, 0.08f)); }
        var g = new Random(174); for (int k = 0; k < 3; k++) { float x = -0.66f, y = new[] { 0.135f, 0.795f, 1.455f }[k]; while (x < 0.35f) { float w = 0.26f + (float)g.NextDouble() * 0.2f, h = 0.24f + (float)g.NextDouble() * 0.22f; w = Mathf.Min(w, 0.68f - x); var m = g.Next(3) == 0 ? C(0.24f, 0.28f, 0.23f, 0.95f) : g.Next(2) == 0 ? AnnexKit.Mat("wood.jpg", new Color(0.75f, 0.68f, 0.55f)) : Metal(0.5f); RBox(n, V(x + w / 2, y + h / 2, 0), V(w - 0.02f, h, 0.4f), 0.006f, m); Box(n, V(x + w / 2, y + h * 0.6f, -0.2015f), V(0.09f, 0.055f, 0.003f), Paper); Lines(n, V(x + w / 2, y + h * 0.6f + 0.014f, -0.2035f), 0.07f, 3, 0.012f, Dark, g.Next(99)); x += w; } }
    });
    static void Pills(Node3D r)
    {
        On(r, "", n => { var am = C(0.5f, 0.24f, 0.05f, 0.5f); Cyl(n, V(0, 0.03f, 0), 0.021f, 0.06f, am, null, 28); Cyl(n, V(0, 0.0685f, 0), 0.0232f, 0.017f, C(0.82f, 0.81f, 0.77f), null, 28); for (int i = 0; i < 20; i++) { float a = i * Mathf.Tau / 20; Box(n, V(Mathf.Sin(a) * 0.0232f, 0.0685f, Mathf.Cos(a) * 0.0232f), V(0.0018f, 0.014f, 0.0018f), C(0.74f, 0.73f, 0.69f), V(0, Mathf.RadToDeg(a), 0)); } Cyl(n, V(0, 0.031f, 0), 0.0214f, 0.034f, Paper, null, 28); });
        var l = new Label3D { Text = "AMNESTIC\nCLASS B", Position = V(0, 0.031f, -0.0222f), RotationDegrees = V(0, 180, 0), PixelSize = 0.000095f, FontSize = 64, OutlineSize = 0, Modulate = new Color(0.5f, 0.07f, 0.06f), Shaded = true, DoubleSided = false }; r.AddChild(l);
    }
    static void MedCab(Node3D r) => On(r, "", n =>
    {
        var m = C(0.68f, 0.7f, 0.68f, 0.85f); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.24f, 0, -0.08f), V(0.02f, 0.6f, 0.16f), m); Box(n, V(0, s * 0.29f, -0.08f), V(0.46f, 0.02f, 0.16f), m); } Box(n, V(0, 0, -0.006f), V(0.46f, 0.56f, 0.012f), m); foreach (float y in new[] { -0.1f, 0.09f }) Box(n, V(0, y, -0.076f), V(0.46f, 0.008f, 0.13f), m); foreach (var (x, y) in new[] { (-0.15f, 0.094f), (-0.08f, 0.094f), (0.13f, 0.094f), (-0.13f, -0.096f), (0.02f, -0.096f), (0.1f, -0.28f) }) { Cyl(n, V(x, y + 0.03f, -0.07f), 0.019f, 0.06f, C(0.5f, 0.24f, 0.05f, 0.5f), null, 18); Cyl(n, V(x, y + 0.065f, -0.07f), 0.0205f, 0.014f, Paper, null, 18); } RBox(n, V(-0.12f, -0.24f, -0.07f), V(0.14f, 0.08f, 0.09f), 0.004f, Paper);
        var d = Sub(n, "", V(-0.25f, 0, -0.165f)); d.RotationDegrees = V(0, 105, 0); foreach (int s in new[] { -1, 1 }) { Box(d, V(0.25f + s * 0.23f, 0, 0), V(0.04f, 0.6f, 0.016f), m); Box(d, V(0.25f, s * 0.28f, 0), V(0.42f, 0.04f, 0.016f), m); } Box(d, V(0.25f, 0, 0), V(0.42f, 0.52f, 0.005f), Glass(0.2f)); Box(n, V(0, 0.35f, -0.08f), V(0.3f, 0.07f, 0.01f), C(0.5f, 0.09f, 0.08f));
    });

    // ---------------------------------------------------------------- 175

    static ArrayMesh? _torn;
    /// <summary>A sheet a little bigger than A4, its edges torn, lying flat, top toward +z, writing up. "Face" is the side that changes.</summary>
    static ArrayMesh Torn()
    {
        if (_torn != null) return _torn; var g = new Random(175); const int N = 14, M = 18; var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>(); var ix = new List<int>(); const float W = 0.23f, L = 0.31f;
        for (int j = 0; j <= M; j++) for (int i = 0; i <= N; i++) { float u = i / (float)N, w = j / (float)M; float ex = i is 0 or N ? ((float)g.NextDouble() - 0.3f) * 0.009f * (i == 0 ? 1 : -1) : 0, ez = j is 0 or M ? ((float)g.NextDouble() - 0.3f) * 0.009f * (j == 0 ? 1 : -1) : 0; float y = 0.0035f * Mathf.Sin(u * 5 + 1) * Mathf.Sin(w * 4) + 0.012f * Mathf.Pow(Mathf.Abs(u - 0.5f) * 2, 4) * Mathf.Pow(w, 2); v.Add(V((u - 0.5f) * W + ex, 0.004f + y, (w - 0.5f) * L + ez)); nr.Add(Vector3.Up); uv.Add(new Vector2(1 - u, 1 - w)); }
        for (int j = 0; j < M; j++) for (int i = 0; i < N; i++) { int o = j * (N + 1) + i; ix.AddRange(new[] { o, o + 1, o + N + 1, o + 1, o + N + 2, o + N + 1 }); } return _torn = AnnexMesh.Keep(v.ToArray(), nr.ToArray(), uv.ToArray(), ix.ToArray());
    }
    static void Parchment(Node3D r) { var f = Inst(Torn(), new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.7f, 0.48f), AlbedoTexture = ScpcbD.Annex.Map175.Blank(), Roughness = 1, MetallicSpecular = 0.1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled }, r); f.Name = "Face"; }
    static void Safe(Node3D r) => On(r, "", n =>
    {
        var m = C(0.17f, 0.21f, 0.2f, 0.75f, 0.1f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.31f, 0.62f, 0), V(0.08f, 1.16f, 0.6f), 0.006f, m); } foreach (float y in new[] { 0.08f, 1.16f }) RBox(n, V(0, y, 0), V(0.7f, 0.08f, 0.6f), 0.006f, m); Box(n, V(0, 0.62f, 0.27f), V(0.56f, 1.02f, 0.05f), m); Box(n, V(0, 0.79f, -0.01f), V(0.54f, 0.016f, 0.5f), Metal(0.6f)); RBox(n, V(0, 0.02f, 0), V(0.66f, 0.04f, 0.56f), 0.004f, Dark); RBox(n, V(0, 0.806f, -0.06f), V(0.34f, 0.014f, 0.38f), 0.005f, C(0.2f, 0.09f, 0.09f, 1f)); foreach (float y in new[] { 0.35f, 0.62f, 0.95f }) Cyl(n, V(-0.27f, y, -0.285f), 0.016f, 0.03f, Steel, V(90, 0, 0), 14);
        var d = Sub(n, "", V(0.345f, 0.62f, -0.3f)); d.RotationDegrees = V(0, -108, 0); RBox(d, V(-0.345f, 0, -0.03f), V(0.68f, 1.14f, 0.075f), 0.01f, m); RBox(d, V(-0.33f, 0, 0.02f), V(0.55f, 1.0f, 0.03f), 0.004f, Metal(0.5f)); foreach (float y in new[] { -0.27f, 0, 0.33f }) Cyl(d, V(-0.62f, y, 0.02f), 0.015f, 0.07f, Steel, V(0, 0, 90), 14); Cyl(d, V(-0.4f, 0.12f, -0.079f), 0.055f, 0.03f, Dark, V(90, 0, 0), 28); Torus(d, V(-0.4f, -0.1f, -0.1f), 0.075f, 0.008f, Steel, V(90, 0, 0)); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3; Rod(d, V(-0.4f, -0.1f, -0.1f), V(-0.4f + Mathf.Sin(a) * 0.075f, -0.1f + Mathf.Cos(a) * 0.075f, -0.1f), 0.006f, Steel); } Cyl(d, V(-0.4f, -0.1f, -0.085f), 0.016f, 0.05f, Steel, V(90, 0, 0), 16);
    });
    static void Frame(Node3D r) { On(r, "", n => { foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.17f, 0, -0.012f), V(0.024f, 0.46f, 0.024f), 0.003f, Wood); RBox(n, V(0, s * 0.218f, -0.012f), V(0.32f, 0.024f, 0.024f), 0.003f, Wood); } Box(n, V(0, 0, -0.004f), V(0.33f, 0.43f, 0.008f), Dark); }); Inst(new QuadMesh { Size = new Vector2(0.3f, 0.4f) }, new StandardMaterial3D { Roughness = 1, MetallicSpecular = 0.1f }, r, V(0, 0, -0.0125f), V(0, 180, 0)).Name = "Face"; }

    /// <summary>A service panel low on a wall, 0.6 by 0.45, one screw short. "Lid" comes away.</summary>
    static void Panel(Node3D r)
    {
        On(r, "", n => { Box(n, V(0, 0, -0.005f), V(0.52f, 0.37f, 0.006f), C(0.03f, 0.03f, 0.03f, 1f)); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.28f, 0, -0.008f), V(0.04f, 0.45f, 0.016f), Metal(0.6f)); Box(n, V(0, s * 0.205f, -0.008f), V(0.52f, 0.04f, 0.016f), Metal(0.6f)); } });
        var l = Sub(r, "Lid", V(0, 0, -0.022f)); On(l, "", n => { RBox(n, default, V(0.57f, 0.42f, 0.01f), 0.003f, Metal(0.72f), V(0, 0, 1.6f)); foreach (var (x, y) in new[] { (-0.255f, 0.18f), (0.255f, 0.18f), (-0.255f, -0.18f) }) BoltZ(n, V(x, y, -0.007f), 0.012f, Steel); Cyl(n, V(0.255f, -0.18f, -0.0053f), 0.008f, 0.002f, Dark, V(90, 0, 0), 10); for (int i = 0; i < 5; i++) Rod(n, V(0.2f - i * 0.012f, -0.17f + i * 0.004f, -0.0056f), V(0.24f - i * 0.01f, -0.12f - i * 0.005f, -0.0056f), 0.0012f, C(0.6f, 0.6f, 0.58f)); });
    }
    /// <summary>A chequer plate in the floor, 0.6 square. "Lid" slides off.</summary>
    static void Plate175(Node3D r)
    {
        On(r, "", n => { Box(n, V(0, 0.004f, 0), V(0.56f, 0.006f, 0.56f), C(0.025f, 0.025f, 0.025f, 1f)); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.3f, 0.006f, 0), V(0.04f, 0.012f, 0.64f), Tread(0.5f)); Box(n, V(0, 0.006f, s * 0.3f), V(0.56f, 0.012f, 0.04f), Tread(0.5f)); } });
        var l = Sub(r, "Lid", V(0, 0.013f, 0)); On(l, "", n => { RBox(n, default, V(0.555f, 0.009f, 0.555f), 0.002f, Tread(0.66f), V(0, 1.2f, 0)); for (int i = 0; i < 7; i++) for (int j = 0; j < 7; j++) Box(n, V(-0.225f + i * 0.075f, 0.0052f, -0.225f + j * 0.075f), V(0.038f, 0.0026f, 0.009f), Tread(0.82f), V(0, (i + j) % 2 * 90 + 45, 0)); foreach (int a in new[] { -1, 1 }) Cyl(n, V(a * 0.25f, 0.005f, -a * 0.25f), 0.011f, 0.003f, Steel, null, 12); });
    }
    /// <summary>A rubber plant in a tub that has been dug over lately. "Lid" is the plant, soil and all.</summary>
    static void Pot(Node3D r)
    {
        On(r, "", n => { Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.15f, 0), new Vector2(0.2f, 0.36f), new Vector2(0.215f, 0.36f), new Vector2(0.215f, 0.4f), new Vector2(0.19f, 0.4f), new Vector2(0.185f, 0.12f), new Vector2(0, 0.12f) }, 32), C(0.5f, 0.27f, 0.18f, 0.95f), n); });
        var l = Sub(r, "Lid", default); On(l, "", n =>
        {
            var soil = C(0.1f, 0.07f, 0.05f, 1f); Cyl(n, V(0, 0.36f, 0), 0.186f, 0.03f, soil, null, 28); var g = new Random(5); for (int i = 0; i < 12; i++) Ball(n, V(((float)g.NextDouble() - 0.5f) * 0.24f, 0.377f, ((float)g.NextDouble() - 0.5f) * 0.24f), 0.016f + (float)g.NextDouble() * 0.014f, soil, V(1, 0.6f, 1)); Tube(n, new[] { V(0, 0.37f, 0), V(0.02f, 0.65f, 0.01f), V(-0.01f, 0.95f, 0), V(0.02f, 1.18f, 0.01f) }, t => Mathf.Lerp(0.013f, 0.006f, t), C(0.25f, 0.2f, 0.1f), 16, 10, true);
            for (int i = 0; i < 13; i++) { float y = 0.6f + i * 0.047f, a = i * 2.4f; var d = V(Mathf.Cos(a), 0.25f, Mathf.Sin(a)); var b = V(0.01f, y, 0); Rod(n, b, b + d * 0.05f, 0.0035f, C(0.25f, 0.3f, 0.1f)); var lf = BallHi(n, b + d * 0.135f, 0.09f, C(0.09f + i % 3 * 0.02f, 0.22f + i % 4 * 0.02f, 0.08f, 0.55f), V(0.45f, 0.05f, 1)); lf.RotationDegrees = V(-14 - i * 3 % 20, 90 - Mathf.RadToDeg(a), 8); }
        });
    }
    static void CrateBox(Node3D r) => On(r, "", n => { var w = AnnexKit.Mat("wood.jpg", new Color(0.7f, 0.6f, 0.45f)); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.17f, 0.06f, 0), V(0.012f, 0.12f, 0.24f), w); Box(n, V(0, 0.06f, s * 0.114f), V(0.328f, 0.12f, 0.012f), w); } Box(n, V(0, 0.006f, 0), V(0.328f, 0.012f, 0.216f), w); });

    // ---------------------------------------------------------------- 176

    /// <summary>What they were building: 7.4 by 6.6 m, 2.1 high at the core. "Ring0..2" turn, "Core" is the light in the middle.</summary>
    static void Machine(Node3D r)
    {
        var white = C(0.8f, 0.82f, 0.83f, 0.75f); var grey = C(0.45f, 0.47f, 0.5f, 0.8f); var blue = C(0.12f, 0.3f, 0.5f, 0.7f, 0, 1.2f);
        On(r, "", n =>
        {
            RBox(n, V(0, 0.06f, 0), V(7.4f, 0.12f, 6.6f), 0.015f, grey); Cyl(n, V(0, 0.32f, 0), 1.7f, 0.42f, white, null, 64); Cyl(n, V(0, 0.55f, 0), 1.3f, 0.06f, grey, null, 64); Cyl(n, V(0, 0.74f, 0), 0.62f, 0.34f, white, null, 40); Cyl(n, V(0, 2.02f, 0), 0.4f, 0.16f, white, null, 36);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6 + 0.26f; var d = V(Mathf.Sin(a), 0, Mathf.Cos(a)); Tube(n, new[] { d * 1.45f + V(0, 0.5f, 0), d * 1.6f + V(0, 1.25f, 0), d * 1.05f + V(0, 1.85f, 0), d * 0.36f + V(0, 2.02f, 0) }, _ => 0.07f, white, 26, 14, true); for (int k = 0; k < 4; k++) Torus(n, d * (1.54f + 0.03f * k) + V(0, 0.7f + k * 0.13f, 0), 0.085f, 0.012f, grey); }
            // coils round the base, racks at the corners, trunking between
            for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; var p = V(Mathf.Sin(a) * 2.25f, 0.42f, Mathf.Cos(a) * 2.25f); Cyl(n, p, 0.2f, 0.6f, C(0.5f, 0.28f, 0.13f, 0.65f, 0.2f), null, 26); foreach (float y in new[] { -0.31f, 0.31f }) Cyl(n, p + V(0, y, 0), 0.24f, 0.05f, white, null, 26); for (int k = 0; k < 7; k++) Torus(n, p + V(0, -0.22f + k * 0.073f, 0), 0.202f, 0.008f, C(0.36f, 0.19f, 0.09f)); }
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { var c = V(a * 3.05f, 0.12f, b * 2.6f); RBox(n, c + V(0, 0.75f, 0), V(1.0f, 1.5f, 0.8f), 0.02f, white); foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 5; k++) { Box(n, c + V(-0.3f + k * 0.15f, 1.18f, s * 0.402f), V(0.09f, 0.16f, 0.006f), k == 2 ? blue : grey); Box(n, c + V(-0.3f + k * 0.15f, 0.6f, s * 0.402f), V(0.03f, 0.5f, 0.006f), grey); } Tube(n, new[] { c + V(-a * 0.5f, 0.5f, 0), c + V(-a * 0.95f, 0.14f, -b * 0.35f), V(a * 1.6f, 0.2f, b * 1.4f), V(a * 1.2f, 0.36f, b * 1.1f) }, _ => 0.055f, Dark, 26, 12, true); Tube(n, new[] { c + V(-a * 0.5f, 0.3f, 0.2f * b), c + V(-a * 1.1f, 0.08f, 0), V(a * 1.9f, 0.16f, b * 1.0f), V(a * 1.45f, 0.36f, b * 0.7f) }, _ => 0.035f, C(0.5f, 0.12f, 0.08f), 26, 10, true); }
            foreach (int b in new[] { -1, 1 }) { RBox(n, V(0, 0.45f, b * 2.95f), V(2.6f, 0.66f, 0.45f), 0.02f, white); for (int k = 0; k < 9; k++) Box(n, V(-1.1f + k * 0.275f, 0.62f, b * 3.178f), V(0.16f, 0.1f, 0.006f), k % 3 == 1 ? blue : grey); }
        });
        for (int i = 0; i < 3; i++) { var g = Sub(r, "Ring" + i, V(0, 1.38f, 0)); int k = i; On(g, "", n => { float q = 0.86f - k * 0.17f; Torus(n, default, q, 0.045f, k == 1 ? C(0.5f, 0.28f, 0.13f, 0.6f, 0.2f) : white, V(90 * (k % 2), 0, 30 * k)); for (int j = 0; j < 8; j++) { var d = Basis.FromEuler(V(Mathf.Pi / 2 * (k % 2), 0, Mathf.DegToRad(30 * k))) * V(Mathf.Sin(j * Mathf.Tau / 8), 0, Mathf.Cos(j * Mathf.Tau / 8)); RBox(n, d * q, V(0.12f, 0.12f, 0.12f), 0.015f, grey, V(j * 45, j * 20, 0)); } }); }
        BallHi(r, V(0, 1.38f, 0), 0.24f, new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.9f, 1f), EmissionEnabled = true, Emission = new Color(0.65f, 0.85f, 1f), EmissionEnergyMultiplier = 1.6f }).Name = "Core";
    }
    /// <summary>What the place is really like: bolt holes, bent brackets, rust, a torn-off cable, an old bin.</summary>
    static void Scrap(Node3D r) => On(r, "", n =>
    {
        var rust = C(0.33f, 0.17f, 0.09f, 1f); var dk = C(0.13f, 0.1f, 0.09f, 1f); var g = new Random(176);
        for (int i = 0; i < 34; i++) { float x = ((float)g.NextDouble() - 0.5f) * 10.6f, z = ((float)g.NextDouble() - 0.5f) * 8.6f, a = (float)g.NextDouble() * 360, l = 0.12f + (float)g.NextDouble() * 0.45f; switch (g.Next(4)) { case 0: Box(n, V(x, 0.012f, z), V(l, 0.02f, 0.05f), rust, V(0, a, 0)); break; case 1: Rod(n, V(x, 0.014f, z), V(x + Mathf.Cos(a) * l, 0.016f, z + Mathf.Sin(a) * l), 0.012f, dk); break; case 2: Cyl(n, V(x, 0.02f, z), 0.03f, 0.035f, rust, V(g.Next(2) * 90, a, 0), 6); break; default: Box(n, V(x, 0.05f, z), V(0.05f, 0.1f, 0.14f), rust, V(0, a, 0)); Box(n, V(x, 0.008f, z), V(0.14f, 0.014f, 0.14f), rust, V(0, a, 0)); break; } }
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) for (int k = 0; k < 4; k++) { var p = V(a * (2.6f + k % 2 * 0.9f), 0.03f, b * (2.2f + k / 2 * 0.8f)); Cyl(n, p, 0.014f, 0.06f, rust, V(k * 4, 0, k * 5 - 8), 8); Cyl(n, V(p.X, 0.0035f, p.Z), 0.08f, 0.005f, C(0.2f, 0.11f, 0.06f, 1f), null, 16); }
        Tube(n, new[] { V(-3.2f, 0.02f, -2.9f), V(-2.4f, 0.02f, -1.4f), V(-0.8f, 0.02f, -1.7f), V(-0.2f, 0.02f, -0.4f), V(0.4f, 0.14f, 0.1f) }, _ => 0.022f, dk, 40, 8, true); RBox(n, V(4.1f, 0.22f, 2.6f), V(0.9f, 0.04f, 0.5f), 0.004f, rust, V(0, 24, 24)); Cyl(n, V(-4.4f, 0.3f, 3.4f), 0.29f, 0.6f, rust, V(0, 0, 0), 26); foreach (float y in new[] { 0.02f, 0.2f, 0.4f, 0.58f }) Torus(n, V(-4.4f, y, 3.4f), 0.29f, 0.012f, dk);
    });
    static void Camera176(Node3D r) => On(r, "", n =>
    {
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; Rod(n, V(0, 1.12f, 0), V(Mathf.Sin(a) * 0.34f, 0, Mathf.Cos(a) * 0.34f), 0.014f, Dark, 0.01f); Rod(n, V(0, 0.62f, 0), V(Mathf.Sin(a) * 0.17f, 0.56f, Mathf.Cos(a) * 0.17f), 0.006f, Steel); } Cyl(n, V(0, 1.14f, 0), 0.05f, 0.05f, Dark, null, 20); Cyl(n, V(0, 0.86f, 0), 0.02f, 0.56f, Steel, null, 14);
        RBox(n, V(0, 1.27f, -0.03f), V(0.15f, 0.17f, 0.32f), 0.012f, Metal(0.45f)); Cyl(n, V(0, 1.27f, -0.24f), 0.055f, 0.12f, Dark, V(90, 0, 0), 28); Cyl(n, V(0, 1.27f, -0.315f), 0.064f, 0.05f, Dark, V(90, 0, 0), 28); Cyl(n, V(0, 1.27f, -0.3405f), 0.05f, 0.004f, C(0.05f, 0.07f, 0.12f, 0.15f), V(90, 0, 0), 28); foreach (float z in new[] { -0.09f, 0.06f }) Cyl(n, V(0, 1.42f, z), 0.075f, 0.05f, Dark, V(0, 0, 90), 28); Ball(n, V(0.05f, 1.33f, -0.191f), 0.008f, C(0.9f, 0.1f, 0.05f, 0.5f, 0, 3)); Tube(n, new[] { V(0, 1.22f, 0.13f), V(0.05f, 0.9f, 0.26f), V(0.08f, 0.3f, 0.3f), V(0.1f, 0.01f, 0.45f) }, _ => 0.008f, Dark, 20, 7, true);
    });
    /// <summary>A bench of analysis computers, 1.9 wide: three green screens, tape, paper.</summary>
    static void Analysis(Node3D r) => On(r, "", n =>
    {
        RBox(n, V(0, 0.735f, 0), V(1.9f, 0.04f, 0.62f), 0.006f, Metal(0.6f)); foreach (float x in new[] { -0.9f, 0, 0.9f }) Box(n, V(x, 0.36f, 0), V(0.04f, 0.71f, 0.55f), Dark); var be = C(0.6f, 0.58f, 0.5f, 0.9f);
        for (int i = 0; i < 3; i++) { float x = -0.6f + i * 0.6f; RBox(n, V(x, 0.8f, 0.08f), V(0.42f, 0.09f, 0.38f), 0.006f, be); RBox(n, V(x, 1.0f, 0.1f), V(0.36f, 0.3f, 0.32f), 0.02f, be); RBox(n, V(x, 1.005f, -0.062f), V(0.29f, 0.225f, 0.01f), 0.004f, C(0.02f, 0.05f, 0.03f, 0.3f)); var lit = C(0.15f, 0.75f, 0.35f, 0.8f, 0, 1.4f); for (int k = 0; k < 6; k++) Box(n, V(x + 0.03f * (k % 2), 1.085f - k * 0.03f, -0.0685f), V(0.2f - 0.03f * (k * (i + 2) % 4), 0.006f, 0.002f), lit); for (int k = 0; k < 14; k++) Box(n, V(x - 0.12f + k * 0.018f, 0.905f + 0.004f * ((k * 5 + i) % 5), -0.0685f), V(0.005f, 0.012f, 0.002f), lit); RBox(n, V(x, 0.768f, -0.2f), V(0.36f, 0.024f, 0.13f), 0.004f, be, V(-3, 0, 0)); for (int q = 0; q < 4; q++) Box(n, V(x, 0.7825f, -0.155f - q * 0.028f), V(0.31f, 0.004f, 0.018f), C(0.36f, 0.35f, 0.31f), V(-3, 0, 0)); }
    });
    static void Desk176(Node3D r) => On(r, "", n => { var w = C(0.8f, 0.82f, 0.83f, 0.75f); RBox(n, V(0, 0.74f, 0), V(1.5f, 0.04f, 0.75f), 0.008f, w); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.72f, 0.36f, 0), V(0.03f, 0.72f, 0.7f), w); RBox(n, V(0, 0.97f, 0.14f), V(0.44f, 0.34f, 0.05f), 0.01f, C(0.3f, 0.32f, 0.34f)); Box(n, V(0, 0.97f, 0.113f), V(0.4f, 0.3f, 0.004f), C(0.3f, 0.55f, 0.7f, 0.5f, 0, 0.9f)); RBox(n, V(0, 0.77f, -0.12f), V(0.42f, 0.02f, 0.15f), 0.004f, w); });
    static void Standing(Node3D r) => On(r, "", n => { var w = C(0.8f, 0.82f, 0.83f, 0.75f); Cyl(n, V(0, 0.02f, 0), 0.24f, 0.04f, w, null, 28); Cyl(n, V(0, 0.65f, 0), 0.03f, 1.24f, w, null, 16); RBox(n, V(0, 1.35f, 0), V(0.62f, 0.42f, 0.05f), 0.01f, C(0.3f, 0.32f, 0.34f)); Box(n, V(0, 1.35f, -0.0265f), V(0.57f, 0.37f, 0.004f), C(0.3f, 0.6f, 0.7f, 0.5f, 0, 0.9f)); });
}
