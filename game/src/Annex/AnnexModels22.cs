using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 188-197 batch, first part: SCP-188's storage unit, SCP-189's sealed room, SCP-190 and its toys.</summary>
public static class AnnexModels22
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Wood(float r, float g, float b) => AnnexKit.Mat("wood.jpg", new Color(r, g, b));
    static StandardMaterial3D Iron => C(0.2f, 0.19f, 0.18f, 0.8f); static StandardMaterial3D Gold => C(0.72f, 0.55f, 0.2f, 0.55f, 0.25f); static StandardMaterial3D Red => C(0.62f, 0.08f, 0.07f, 0.75f); static StandardMaterial3D White => C(0.88f, 0.86f, 0.8f, 0.85f);
    static StandardMaterial3D Glassy(float a = 0.22f) => new() { AlbedoColor = new Color(0.7f, 0.8f, 0.82f, a), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    static void Part(Node3D r, string name, Action<Node3D> build) { r.AddChild(new Node3D { Name = name }); On(r, name, build); }

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            // SCP-188
            case "stand188": On(r, "", Stand188); return true;
            case "rack188": On(r, "", Rack188); return true;
            case "cart188": On(r, "", Cart188); return true;
            case "wheat188": On(r, "", Wheat188); return true;
            case "photo188a": On(r, "", n => Pinned(n, 0.62f, 0.46f, "field188a.jpg")); return true;
            case "photo188b": On(r, "", n => Pinned(n, 0.62f, 0.46f, "field188b.jpg")); return true;
            case "photo188c": On(r, "", n => Pinned(n, 0.62f, 0.46f, "field188c.jpg")); return true;
            // SCP-189
            case "freezer189": On(r, "", Freezer189); return true;
            case "bench189": On(r, "", Bench189); return true;
            case "head189": On(r, "", Head189); return true;
            case "brush189": On(r, "", Brush189); return true;
            case "clippers189": On(r, "", Clippers189); return true;
            case "agent189": On(r, "", Agent189); return true;
            case "shower189": On(r, "", Shower189); return true;
            case "cot189": On(r, "", Cot189); return true;
            // SCP-190
            case "box190": Box190(r); return true;
            case "locker190": On(r, "", Locker190); return true;
            case "table190": On(r, "", n => { RBox(n, V(0, 0.73f, 0), V(1.5f, 0.05f, 0.85f), 0.008f, C(0.5f, 0.52f, 0.5f, 0.85f)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) RBox(n, V(a * 0.68f, 0.3525f, b * 0.36f), V(0.06f, 0.705f, 0.06f), 0.006f, Metal(0.7f)); foreach (int b in new[] { -1, 1 }) RBox(n, V(0, 0.68f, b * 0.36f), V(1.3f, 0.05f, 0.03f), 0.004f, Metal(0.7f)); }); return true;
            case "wallshelf190": On(r, "", n => { RBox(n, V(0, 0, -0.16f), V(1.6f, 0.03f, 0.32f), 0.004f, Wood(0.6f, 0.48f, 0.38f)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.62f, -0.11f, -0.012f), V(0.03f, 0.19f, 0.024f), 0.003f, Iron); RBox(n, V(s * 0.62f, -0.105f, -0.13f), V(0.022f, 0.022f, 0.3f), 0.003f, Iron, V(-40, 0, 0)); } }); return true;
            case "mat190": On(r, "", n => { RBox(n, V(0, 0.05f, 0), V(0.62f, 0.1f, 1.3f), 0.03f, C(0.16f, 0.24f, 0.4f, 0.9f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.16f, 0.1f, 0), V(0.012f, 0.01f, 1.24f), 0.001f, C(0.1f, 0.15f, 0.26f, 0.9f)); }); return true;
            case "ball190": On(r, "", Ball190); return true;
            case "elephant190": On(r, "", Elephant190); return true;
            case "rod190": On(r, "", Rod190); return true;
            case "dents190": On(r, "", Dents190); return true;
            case "board190": On(r, "", n => Pinned(n, 1.2f, 0.85f, "board190.png")); return true;
        }
        return AnnexModels22b.Make(name, r);
    }

    /// <summary>A picture on card, its back at z = 0, facing -z.</summary>
    static void Pinned(Node3D n, float w, float h, string pic)
    {
        RBox(n, V(0, 0, -0.006f), V(w + 0.03f, h + 0.03f, 0.012f), 0.002f, C(0.15f, 0.14f, 0.13f, 0.95f)); Inst(new QuadMesh { Size = new Vector2(w, h) }, Tex(pic, 1, 0.95f), n, V(0, 0, -0.0165f), V(0, 180, 0));
        foreach (int s in new[] { -1, 1 }) Ball(n, V(s * (w / 2 - 0.02f), h / 2 - 0.02f, -0.02f), 0.008f, C(0.6f, 0.12f, 0.08f, 0.6f));
    }

    // ---------------------------------------------------------------- SCP-188

    /// <summary>A turned steel post on a square foot, a felt pad, and a cylinder no bigger than a thumb's end.</summary>
    static void Stand188(Node3D n)
    {
        RBox(n, V(0, 0.02f, 0), V(0.46f, 0.04f, 0.46f), 0.006f, Iron); Inst(Lathe(new[] { new Vector2(0.09f, 0.04f), new Vector2(0.075f, 0.07f), new Vector2(0.045f, 0.1f), new Vector2(0.045f, 0.9f), new Vector2(0.07f, 0.95f), new Vector2(0.15f, 0.985f), new Vector2(0.15f, 1.0f), new Vector2(0, 1.0f) }, 32, 1, true), Metal(0.85f), n);
        Cyl(n, V(0, 1.006f, 0), 0.115f, 0.012f, C(0.1f, 0.13f, 0.12f, 1), null, 36); Cyl(n, V(0, 1.0248f, 0), 0.01f, 0.0256f, C(0.82f, 0.83f, 0.85f, 0.35f, 0.6f), null, 28);
        for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + 0.785f; Cyl(n, V(Mathf.Cos(a) * 0.19f, 0.046f, Mathf.Sin(a) * 0.19f), 0.012f, 0.012f, Metal(1), null, 6); }
        RBox(n, V(0, 0.93f, -0.155f), V(0.17f, 0.06f, 0.006f), 0.001f, White, V(-28, 0, 0));
    }
    /// <summary>Empty steel shelving, 1.8 m wide, its back to +z; every surface has been cleaned so often the paint's gone at the edges.</summary>
    static void Rack188(Node3D n)
    {
        var m = Metal(0.62f); var worn = Metal(0.95f); foreach (int a in new[] { -1, 1 }) foreach (float z in new[] { -0.2f, 0.2f }) { RBox(n, V(a * 0.88f, 1.0f, z), V(0.04f, 2.0f, 0.04f), 0.004f, m); RBox(n, V(a * 0.88f, 0.008f, z), V(0.07f, 0.016f, 0.07f), 0.002f, worn); }
        foreach (float y in new[] { 0.22f, 0.78f, 1.34f, 1.9f }) { RBox(n, V(0, y, 0), V(1.70f, 0.025f, 0.392f), 0.004f, m); RBox(n, V(0, y - 0.022f, -0.202f), V(1.72f, 0.05f, 0.012f), 0.003f, worn); RBox(n, V(0, y - 0.022f, 0.202f), V(1.72f, 0.05f, 0.012f), 0.003f, m); }
        foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 3; k++) Cyl(n, V(s * 0.88f, 0.5f + k * 0.56f, 0), 0.006f, 0.6f, m, V(s * (k % 2 == 0 ? 45 : -45), 0, 0), 10);
    }
    /// <summary>A cleaner's trolley: bucket, wringer, two spray bottles, a stack of cloths, a floor polisher's pad.</summary>
    static void Cart188(Node3D n)
    {
        var y = C(0.7f, 0.56f, 0.1f, 0.8f); var g = C(0.24f, 0.26f, 0.28f, 0.85f); foreach (float h in new[] { 0.2f, 0.56f, 0.92f }) { RBox(n, V(0, h, 0), V(0.46f, 0.03f, 0.78f), 0.012f, g); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.222f, h + 0.03f, 0), V(0.016f, 0.05f, 0.76f), 0.004f, g); RBox(n, V(0, h + 0.03f, s * 0.38f), V(0.43f, 0.05f, 0.016f), 0.004f, g); } }
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { Cyl(n, V(a * 0.2f, 0.53f, b * 0.355f), 0.014f, 0.86f, Metal(0.9f), null, 14); Cyl(n, V(a * 0.2f, 0.05f, b * 0.355f), 0.05f, 0.03f, C(0.08f, 0.08f, 0.08f, 0.9f), V(0, 0, 90), 24); RBox(n, V(a * 0.2f, 0.1f, b * 0.355f), V(0.05f, 0.05f, 0.05f), 0.006f, Metal(0.8f)); }
        Tube(n, new[] { V(-0.2f, 0.95f, 0.36f), V(-0.2f, 1.06f, 0.44f), V(0.2f, 1.06f, 0.44f), V(0.2f, 0.95f, 0.36f) }, _ => 0.014f, Metal(0.9f), 24, 12);
        Inst(Lathe(new[] { new Vector2(0, 0.215f), new Vector2(0.13f, 0.215f), new Vector2(0.165f, 0.48f), new Vector2(0.172f, 0.485f), new Vector2(0.158f, 0.485f), new Vector2(0.126f, 0.235f), new Vector2(0, 0.235f) }, 30, 1, true), y, n, V(0, 0, -0.16f)); Cyl(n, V(0, 0.4f, -0.16f), 0.148f, 0.004f, C(0.34f, 0.36f, 0.33f, 0.3f), null, 30);
        for (int k = 0; k < 5; k++) RBox(n, V(-0.06f + k % 2 * 0.006f, 0.588f + k * 0.022f, 0.12f), V(0.24f, 0.02f, 0.22f), 0.008f, k % 2 == 0 ? C(0.72f, 0.74f, 0.76f, 1) : C(0.5f, 0.6f, 0.68f, 1), V(0, k * 3 - 6, 0));
        foreach (int s in new[] { -1, 1 }) { var b = V(s * 0.09f, 0.935f, -0.2f); Cyl(n, b + V(0, 0.08f, 0), 0.036f, 0.16f, s < 0 ? C(0.2f, 0.45f, 0.6f, 0.4f) : C(0.75f, 0.75f, 0.72f, 0.5f), null, 22); Cyl(n, b + V(0, 0.18f, 0), 0.014f, 0.04f, White, null, 14); RBox(n, b + V(0, 0.21f, -0.02f), V(0.024f, 0.03f, 0.075f), 0.006f, Red); }
        Cyl(n, V(0, 0.955f, 0.14f), 0.16f, 0.035f, C(0.5f, 0.12f, 0.1f, 1), null, 36); Cyl(n, V(0, 0.976f, 0.14f), 0.05f, 0.006f, C(0.14f, 0.13f, 0.13f, 1), null, 20);
    }
    /// <summary>A plait of wheat under glass, as it was found: three strands and the ears still on. Back at z = 0.</summary>
    static void Wheat188(Node3D n)
    {
        RBox(n, V(0, 0, -0.012f), V(0.425f, 1.0f, 0.024f), 0.003f, C(0.16f, 0.13f, 0.1f, 0.9f)); RBox(n, V(0, 0, -0.026f), V(0.36f, 0.94f, 0.006f), 0.001f, C(0.32f, 0.33f, 0.3f, 1)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.205f, 0, -0.035f), V(0.03f, 1.02f, 0.05f), 0.004f, Wood(0.5f, 0.38f, 0.28f)); RBox(n, V(0, s * 0.495f, -0.035f), V(0.44f, 0.03f, 0.05f), 0.004f, Wood(0.5f, 0.38f, 0.28f)); }
        var straw = C(0.66f, 0.53f, 0.27f, 0.95f); var dark = C(0.5f, 0.38f, 0.18f, 0.95f); for (int k = 0; k < 3; k++) for (int j = 0; j < 3; j++) { float ph = k * Mathf.Tau / 3; var p = new List<Vector3>(); for (int i = 0; i <= 40; i++) { float t = i / 40f, a = t * Mathf.Tau * 3 + ph; p.Add(V(0.045f * Mathf.Sin(a) + (j - 1) * 0.008f, -0.42f + t * 0.66f, -0.042f - 0.012f * Mathf.Sin(2 * a))); } Tube(n, p, _ => 0.0045f, j == 1 ? straw : dark, 90, 7); }
        var rng = new Random(188); for (int k = 0; k < 11; k++) { float a = Mathf.DegToRad(-42 + k * 8.4f + (float)rng.NextDouble() * 4), l = 0.15f + 0.05f * (float)rng.NextDouble(); var from = V(0, 0.23f, -0.045f); var d = V(Mathf.Sin(a), Mathf.Cos(a), 0); Tube(n, new[] { from, from + d * l * 0.5f, from + d * l }, _ => 0.002f, straw, 10, 6); for (int q = 0; q < 7; q++) Ball(n, from + d * (l + q * 0.009f) + V((q % 2 * 2 - 1) * 0.0045f, 0, 0), 0.006f, straw, V(0.8f, 1.5f, 0.8f)); }
        Tube(n, new[] { V(-0.03f, 0.225f, -0.052f), V(0.0f, 0.22f, -0.064f), V(0.03f, 0.226f, -0.052f) }, _ => 0.004f, C(0.4f, 0.1f, 0.08f, 1), 12, 7); Inst(new QuadMesh { Size = new Vector2(0.38f, 0.96f) }, Glassy(0.1f), n, V(0, 0, -0.0585f), V(0, 180, 0));
    }

    // ---------------------------------------------------------------- SCP-189

    /// <summary>An upright laboratory freezer: a dial, a chart recorder, a lever handle. 0.8 wide, back at +z 0.4, front at -z.</summary>
    static void Freezer189(Node3D n)
    {
        var e = C(0.8f, 0.82f, 0.82f, 0.6f); RBox(n, V(0, 0.98f, 0.02f), V(0.8f, 1.84f, 0.7f), 0.02f, e); RBox(n, V(0, 0.94f, -0.355f), V(0.76f, 1.6f, 0.06f), 0.018f, C(0.86f, 0.88f, 0.88f, 0.55f)); RBox(n, V(0, 1.815f, -0.345f), V(0.76f, 0.11f, 0.05f), 0.01f, C(0.2f, 0.24f, 0.28f, 0.7f)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Cyl(n, V(a * 0.33f, 0.03f, 0.02f + b * 0.28f), 0.03f, 0.06f, Iron, null, 18);
        RBox(n, V(0.31f, 1.0f, -0.4f), V(0.035f, 0.3f, 0.03f), 0.01f, Metal(1.1f)); foreach (float y in new[] { 0.88f, 1.12f }) RBox(n, V(0.31f, y, -0.39f), V(0.03f, 0.03f, 0.03f), 0.004f, Metal(0.9f)); foreach (float y in new[] { 0.3f, 1.55f }) RBox(n, V(-0.385f, y, -0.35f), V(0.03f, 0.12f, 0.08f), 0.006f, Metal(1));
        Cyl(n, V(-0.24f, 1.815f, -0.374f), 0.034f, 0.01f, White, V(90, 0, 0), 28); RBox(n, V(-0.232f, 1.823f, -0.3805f), V(0.03f, 0.003f, 0.002f), 0.0005f, Red, V(0, 0, 40)); RBox(n, V(0.0f, 1.815f, -0.3725f), V(0.16f, 0.05f, 0.006f), 0.002f, C(0.1f, 0.2f, 0.16f, 0.4f)); Ball(n, V(0.2f, 1.815f, -0.373f), 0.008f, AnnexKit.Flat(new Color(0.3f, 0.9f, 0.4f), true, 1));
        for (int k = 0; k < 5; k++) RBox(n, V(-0.22f + k * 0.005f, 0.2f + k * 0.018f, -0.3885f), V(0.24f, 0.006f, 0.005f), 0.001f, C(0.66f, 0.68f, 0.68f, 0.7f)); RBox(n, V(-0.05f, 1.4f, -0.3875f), V(0.3f, 0.13f, 0.005f), 0.001f, C(0.75f, 0.6f, 0.12f, 0.8f)); RBox(n, V(-0.05f, 1.4f, -0.3925f), V(0.27f, 0.1f, 0.004f), 0.0005f, C(0.1f, 0.1f, 0.1f, 0.8f));
    }
    /// <summary>A steel bench with a microscope, slides, a sink, sharps. 1.8 m wide, back at +z.</summary>
    static void Bench189(Node3D n)
    {
        var s = Metal(1.05f); RBox(n, V(0, 0.87f, 0), V(1.8f, 0.04f, 0.7f), 0.006f, s); RBox(n, V(0, 0.94f, 0.335f), V(1.8f, 0.1f, 0.03f), 0.004f, s); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) RBox(n, V(a * 0.86f, 0.425f, b * 0.31f), V(0.045f, 0.85f, 0.045f), 0.004f, s); RBox(n, V(0, 0.25f, 0), V(1.7f, 0.025f, 0.6f), 0.004f, s); for (int k = 0; k < 3; k++) RBox(n, V(0.55f - k * 0.36f, 0.35f, 0.02f), V(0.3f, 0.17f, 0.4f), 0.02f, k == 1 ? C(0.72f, 0.58f, 0.12f, 0.9f) : C(0.64f, 0.68f, 0.7f, 0.85f));
        // the microscope
        var w = C(0.84f, 0.84f, 0.8f, 0.6f); var k0 = C(0.1f, 0.1f, 0.11f, 0.6f); var o = V(-0.3f, 0.89f, -0.02f); RBox(n, o + V(0, 0.02f, 0), V(0.16f, 0.04f, 0.22f), 0.015f, w); RBox(n, o + V(0, 0.15f, 0.08f), V(0.06f, 0.25f, 0.05f), 0.018f, w); RBox(n, o + V(0, 0.27f, 0.03f), V(0.07f, 0.05f, 0.14f), 0.018f, w); RBox(n, o + V(0, 0.12f, -0.015f), V(0.13f, 0.012f, 0.13f), 0.003f, k0); RBox(n, o + V(0, 0.128f, -0.015f), V(0.075f, 0.002f, 0.025f), 0.0004f, Glassy(0.5f));
        foreach (int q in new[] { -1, 1 }) { Cyl(n, o + V(q * 0.026f, 0.325f, -0.04f), 0.013f, 0.09f, k0, V(-38, 0, 0), 18); Cyl(n, o + V(q * 0.045f, 0.09f, 0.08f), 0.024f, 0.022f, k0, V(0, 0, 90), 22); } RBox(n, o + V(0, 0.305f, -0.005f), V(0.09f, 0.05f, 0.06f), 0.012f, w); Cyl(n, o + V(0, 0.225f, -0.015f), 0.027f, 0.022f, k0, null, 22); for (int q = 0; q < 3; q++) Cyl(n, o + V(Mathf.Sin(q * 2.1f) * 0.014f, 0.19f, -0.015f + Mathf.Cos(q * 2.1f) * 0.014f), 0.008f, 0.05f, Metal(1.2f), V(Mathf.Cos(q * 2.1f) * -14, 0, Mathf.Sin(q * 2.1f) * 14), 14); Cyl(n, o + V(0, 0.055f, -0.02f), 0.02f, 0.03f, AnnexKit.Flat(new Color(1, 0.96f, 0.82f), true, 0.9f), null, 18);
        // slides in a tray, dishes with hair in them, a sharps bin
        RBox(n, V(0.05f, 0.897f, -0.1f), V(0.2f, 0.014f, 0.13f), 0.003f, Wood(0.7f, 0.56f, 0.42f)); for (int k = 0; k < 6; k++) RBox(n, V(-0.025f + k * 0.03f, 0.9065f, -0.1f), V(0.022f, 0.003f, 0.09f), 0.0005f, Glassy(0.45f)); var rng = new Random(189);
        for (int k = 0; k < 3; k++) { var c = V(0.3f + k * 0.12f, 0.89f, -0.12f + k % 2 * 0.13f); Cyl(n, c + V(0, 0.007f, 0), 0.046f, 0.014f, Glassy(0.3f), null, 30); for (int h = 0; h < 7; h++) { float a = (float)rng.NextDouble() * 6.28f; Tube(n, new[] { c + V(Mathf.Cos(a) * 0.034f, 0.005f, Mathf.Sin(a) * 0.034f), c + V(Mathf.Cos(a + 1) * 0.015f, 0.009f, Mathf.Sin(a + 1) * 0.015f), c + V(Mathf.Cos(a + 2.6f) * 0.033f, 0.005f, Mathf.Sin(a + 2.6f) * 0.033f) }, _ => 0.0009f, C(0.12f, 0.08f, 0.05f, 0.9f), 12, 5); } }
        Cyl(n, V(0.74f, 0.98f, 0.14f), 0.075f, 0.18f, C(0.78f, 0.62f, 0.1f, 0.7f), null, 26, 0.085f); Cyl(n, V(0.74f, 1.08f, 0.14f), 0.088f, 0.02f, Red, null, 26);
    }
    /// <summary>A bald display head in dull white plastic, on a block: the crown's at 0.34. SCP-189 is put on it by the room.</summary>
    static void Head189(Node3D n)
    {
        var p = C(0.78f, 0.76f, 0.71f, 0.85f); RBox(n, V(0, 0.015f, 0), V(0.2f, 0.03f, 0.2f), 0.004f, C(0.14f, 0.14f, 0.15f, 0.8f)); Inst(Lathe(new[] { new Vector2(0.085f, 0.03f), new Vector2(0.06f, 0.06f), new Vector2(0.052f, 0.1f), new Vector2(0.055f, 0.14f), new Vector2(0, 0.15f) }, 30, 1, true), p, n);
        BallHi(n, V(0, 0.235f, 0.008f), 0.1f, p, V(0.78f, 1.05f, 0.98f)); BallHi(n, V(0, 0.175f, -0.03f), 0.07f, p, V(0.8f, 0.85f, 0.85f)); BallHi(n, V(0, 0.128f, -0.06f), 0.026f, p, V(1.15f, 0.8f, 0.9f)); BallHi(n, V(0, 0.205f, -0.095f), 0.017f, p, V(0.75f, 1.7f, 1f)); BallHi(n, V(0, 0.163f, -0.09f), 0.02f, p, V(1.2f, 0.45f, 0.6f)); foreach (int s in new[] { -1, 1 }) { BallHi(n, V(s * 0.078f, 0.208f, 0.012f), 0.026f, p, V(0.35f, 1.2f, 0.75f)); BallHi(n, V(s * 0.03f, 0.226f, -0.079f), 0.016f, p, V(1.2f, 0.7f, 0.6f)); BallHi(n, V(s * 0.032f, 0.246f, -0.08f), 0.018f, p, V(1.4f, 0.45f, 0.7f)); }
    }
    static void Brush189(Node3D n)
    {
        var w = C(0.62f, 0.2f, 0.26f, 0.5f); RBox(n, V(0, 0.034f, 0.045f), V(0.062f, 0.018f, 0.115f), 0.009f, w); RBox(n, V(0, 0.034f, -0.06f), V(0.024f, 0.016f, 0.12f), 0.007f, w); var b = C(0.07f, 0.06f, 0.05f, 0.9f); var rng = new Random(3);
        for (int x = 0; x < 6; x++) for (int z = 0; z < 10; z++) Cyl(n, V(-0.024f + x * 0.0096f, 0.014f, -0.004f + z * 0.0108f), 0.0011f, 0.026f, b, V(rng.Next(-8, 8), 0, rng.Next(-8, 8)), 5);
        for (int h = 0; h < 14; h++) { float z = 0.095f * (float)rng.NextDouble(), x = -0.03f + 0.06f * (float)rng.NextDouble(); Tube(n, new[] { V(x, 0.018f, z), V(x + 0.03f * (h % 2 * 2 - 1), 0.012f, z + 0.03f), V(x + 0.05f * (h % 2 * 2 - 1), 0.003f, z + 0.01f * (h % 5 - 2)) }, _ => 0.0006f, C(0.36f, 0.22f, 0.1f, 0.9f), 10, 4); }
    }
    static void Clippers189(Node3D n) { var k = C(0.12f, 0.12f, 0.13f, 0.7f); RBox(n, V(0, 0.022f, 0), V(0.046f, 0.04f, 0.15f), 0.014f, k); RBox(n, V(0, 0.03f, 0.088f), V(0.044f, 0.012f, 0.03f), 0.002f, Metal(1.2f)); for (int i = 0; i < 9; i++) RBox(n, V(-0.019f + i * 0.00475f, 0.029f, 0.107f), V(0.0022f, 0.008f, 0.012f), 0.0003f, Metal(1.2f)); RBox(n, V(0, 0.044f, 0.01f), V(0.012f, 0.005f, 0.026f), 0.002f, Red); Tube(n, new[] { V(0, 0.02f, -0.075f), V(0.01f, 0.012f, -0.12f), V(0.05f, 0.005f, -0.14f), V(0.055f, 0.005f, -0.09f) }, _ => 0.0035f, k, 24, 8); }
    /// <summary>Treatment 189-A: a brown bottle with a pump and a plain label.</summary>
    static void Agent189(Node3D n) { Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.034f, 0), new Vector2(0.036f, 0.004f), new Vector2(0.036f, 0.105f), new Vector2(0.03f, 0.122f), new Vector2(0.013f, 0.132f), new Vector2(0.013f, 0.142f), new Vector2(0, 0.142f) }, 28, 1, true), C(0.27f, 0.13f, 0.05f, 0.4f), n); Cyl(n, V(0, 0.06f, 0), 0.0366f, 0.062f, White, null, 28); Cyl(n, V(0, 0.083f, 0), 0.0371f, 0.01f, C(0.15f, 0.4f, 0.3f, 0.8f), null, 28); Cyl(n, V(0, 0.15f, 0), 0.016f, 0.02f, White, null, 20); Cyl(n, V(0, 0.17f, 0), 0.005f, 0.024f, White, null, 12); RBox(n, V(0, 0.184f, -0.014f), V(0.018f, 0.01f, 0.05f), 0.004f, White); }
    /// <summary>The airlock's drench: a pipe down the wall and three heads over a grate. Stands with its back to +z.</summary>
    static void Shower189(Node3D n)
    {
        var y = C(0.72f, 0.58f, 0.1f, 0.65f); var s = Metal(1.05f); Cyl(n, V(0, 1.35f, 0.0f), 0.022f, 2.5f, y, null, 16); Tube(n, new[] { V(0, 2.58f, 0), V(0, 2.64f, -0.06f), V(0, 2.65f, -0.4f), V(0, 2.65f, -1.0f) }, _ => 0.022f, y, 24, 14);
        foreach (float z in new[] { -0.4f, -0.7f, -1.0f }) { Cyl(n, V(0, 2.6f, z), 0.014f, 0.08f, y, null, 12); Cyl(n, V(0, 2.545f, z), 0.075f, 0.03f, s, null, 26, 0.03f); } foreach (float h in new[] { 0.5f, 1.9f }) RBox(n, V(0, h, 0.026f), V(0.09f, 0.05f, 0.02f), 0.004f, s); Cyl(n, V(0, 1.2f, -0.03f), 0.03f, 0.05f, s, V(90, 0, 0), 20); RBox(n, V(0, 1.2f, -0.065f), V(0.17f, 0.024f, 0.02f), 0.008f, Red);
        RBox(n, V(0, 0.006f, -0.7f), V(1.0f, 0.012f, 1.0f), 0.002f, C(0.2f, 0.21f, 0.21f, 0.8f)); for (int k = 0; k < 15; k++) RBox(n, V(-0.45f + k * 0.0643f, 0.0145f, -0.7f), V(0.02f, 0.008f, 0.94f), 0.002f, s);
    }
    static void Cot189(Node3D n) { foreach (int a in new[] { -1, 1 }) { foreach (int b in new[] { -1, 1 }) Cyl(n, V(a * 0.4f, 0.21f, b * 0.9f), 0.018f, 0.42f, Metal(1), null, 14); RBox(n, V(a * 0.41f, 0.42f, 0), V(0.035f, 0.035f, 1.9f), 0.006f, Metal(1)); } RBox(n, V(0, 0.47f, 0), V(0.8f, 0.11f, 1.88f), 0.04f, C(0.62f, 0.68f, 0.66f, 1)); RBox(n, V(0, 0.555f, 0.72f), V(0.56f, 0.09f, 0.34f), 0.04f, White); RBox(n, V(0, 0.537f, -0.3f), V(0.83f, 0.025f, 1.2f), 0.01f, C(0.45f, 0.5f, 0.52f, 1)); }

    // ---------------------------------------------------------------- SCP-190

    /// <summary>50 by 70 by 35 cm of old oak with iron round it. "Lid" is hinged along the back edge (+z). The carvings are cut boards standing proud of the wood, "A0".."A7", which the room moves.</summary>
    static void Box190(Node3D r)
    {
        var oak = Wood(0.52f, 0.36f, 0.24f); var dark = Wood(0.36f, 0.24f, 0.16f); const float W = 0.7f, D = 0.5f, H = 0.27f;
        On(r, "", n =>
        {
            RBox(n, V(0, 0.015f, 0), V(W - 0.03f, 0.022f, D - 0.03f), 0.004f, dark); foreach (int s in new[] { -1, 1 }) { RBox(n, V(0, H / 2, s * (D / 2 - 0.012f)), V(W, H, 0.024f), 0.004f, oak); RBox(n, V(s * (W / 2 - 0.012f), H / 2, 0), V(0.024f, H, D - 0.05f), 0.004f, oak); }
            foreach (float x in new[] { -0.29f, 0.29f }) { foreach (int s in new[] { -1, 1 }) { RBox(n, V(x, H / 2, s * (D / 2 + 0.003f)), V(0.045f, H + 0.004f, 0.006f), 0.001f, Iron); for (int k = 0; k < 4; k++) Ball(n, V(x, 0.035f + k * 0.066f, s * (D / 2 + 0.007f)), 0.007f, Iron, V(1, 1, 0.6f)); } RBox(n, V(x, -0.002f, 0), V(0.045f, 0.004f, D), 0.001f, Iron); }
            foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * (W / 2 + 0.003f), 0.03f, 0), V(0.006f, 0.04f, D + 0.012f), 0.001f, Iron); Tube(n, new[] { V(s * (W / 2 + 0.006f), 0.17f, -0.07f), V(s * (W / 2 + 0.035f), 0.13f, -0.05f), V(s * (W / 2 + 0.035f), 0.13f, 0.05f), V(s * (W / 2 + 0.006f), 0.17f, 0.07f) }, _ => 0.007f, Iron, 24, 10); }
            // inside: marbles, two chalks, the deck
            var rng = new Random(190); for (int k = 0; k < 17; k++) Ball(n, V(-0.27f + (float)rng.NextDouble() * 0.3f, 0.032f, -0.18f + (float)rng.NextDouble() * 0.34f), 0.008f, C((float)rng.NextDouble() * 0.7f, 0.2f + (float)rng.NextDouble() * 0.5f, 0.3f + (float)rng.NextDouble() * 0.5f, 0.15f)); foreach (int k in new[] { 0, 1 }) Cyl(n, V(0.14f + k * 0.03f, 0.036f, 0.12f), 0.011f, 0.095f - k * 0.025f, C(0.45f, 0.68f, 0.45f, 1), V(90, 24 + k * 13, 0), 14); RBox(n, V(0.19f, 0.034f, -0.08f), V(0.064f, 0.02f, 0.089f), 0.003f, C(0.12f, 0.2f, 0.45f, 0.8f), V(0, 18, 0)); RBox(n, V(0.19f, 0.0453f, -0.08f), V(0.05f, 0.002f, 0.074f), 0.0006f, White, V(0, 18, 0));
        });
        r.AddChild(new Node3D { Name = "Lid", Position = V(0, H, D / 2) }); On(r, "Lid", n =>
        {
            RBox(n, V(0, 0.02f, -D / 2), V(W + 0.012f, 0.04f, D + 0.012f), 0.008f, oak); foreach (float x in new[] { -0.29f, 0.29f }) { RBox(n, V(x, 0.0425f, -D / 2), V(0.045f, 0.006f, D + 0.018f), 0.001f, Iron); Cyl(n, V(x, 0.0f, 0.008f), 0.009f, 0.07f, Iron, V(0, 0, 90), 14); RBox(n, V(x, 0.018f, -D - 0.009f), V(0.045f, 0.046f, 0.006f), 0.001f, Iron); }
            // the tent, its opening, and somebody in a tall hat
            var c = dark; var red = C(0.52f, 0.1f, 0.08f, 0.9f); var cream = C(0.72f, 0.66f, 0.52f, 0.9f); const float y = 0.0415f; void Cut(Material c, params (float x, float z)[] q) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); Vector3 P(int i, float h) => V(q[i].x, y + h, -D / 2 + q[i].z); void T(Vector3 a, Vector3 b, Vector3 d, Vector3 nr) { if ((b - a).Cross(d - a).Dot(nr) > 0) (b, d) = (d, b); foreach (var p in new[] { a, b, d }) { st.SetNormal(nr); st.SetUV(new Vector2(p.X, p.Z) * 3); st.AddVertex(p); } } var m = V(q.Average(p => p.x), y + 0.008f, -D / 2 + q.Average(p => p.z)); for (int i = 0; i < q.Length; i++) { int j = (i + 1) % q.Length; T(P(i, 0.008f), P(j, 0.008f), m, Vector3.Up); var o = V(q[j].z - q[i].z, 0, -(q[j].x - q[i].x)).Normalized(); if (o.Dot(P(i, 0) - m with { Y = P(i, 0).Y }) < 0) o = -o; T(P(i, 0), P(j, 0), P(j, 0.008f), o); T(P(i, 0), P(j, 0.008f), P(i, 0.008f), o); } st.GenerateTangents(); Inst(st.Commit(), c, n); }
            Cut(red, (-0.2f, 0.14f), (-0.2f, -0.02f), (-0.055f, -0.13f), (-0.055f, 0.14f)); Cut(red, (0.2f, 0.14f), (0.2f, -0.02f), (0.055f, -0.13f), (0.055f, 0.14f)); Cut(cream, (-0.05f, -0.03f), (-0.05f, -0.135f), (0, -0.175f), (0.05f, -0.135f), (0.05f, -0.03f)); Cut(Gold, (0, -0.18f), (0.004f, -0.21f), (0.05f, -0.195f), (0.004f, -0.183f));
            RBox(n, V(0, y + 0.004f, -D / 2 + 0.045f), V(0.03f, 0.008f, 0.06f), 0.003f, c); Ball(n, V(0, y + 0.005f, -D / 2 + 0.002f), 0.011f, c, V(1, 0.6f, 1)); RBox(n, V(0, y + 0.004f, -D / 2 - 0.018f), V(0.017f, 0.008f, 0.026f), 0.001f, c); RBox(n, V(0, y + 0.004f, -D / 2 - 0.007f), V(0.032f, 0.008f, 0.005f), 0.001f, c); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.022f, y + 0.004f, -D / 2 + 0.03f), V(0.007f, 0.007f, 0.045f), 0.002f, c, V(0, s * -42, 0)); RBox(n, V(s * 0.008f, y + 0.004f, -D / 2 + 0.092f), V(0.009f, 0.007f, 0.045f), 0.002f, c, V(0, s * -5, 0)); }
        });
        for (int i = 0; i < 8; i++) { int k = i; bool front = i < 5; var at = front ? V(-0.2f + i * 0.1f, 0.13f, -D / 2 - 0.004f) : V(i % 2 == 0 ? W / 2 + 0.004f : -W / 2 - 0.004f, 0.15f, i == 7 ? 0.09f : -0.06f + (i - 5) * 0.03f); r.AddChild(new Node3D { Name = "A" + i, Position = at, Rotation = new Vector3(0, front ? 0 : i % 2 == 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2, 0) }); On(r, "A" + i, n => Beast(n, k % 5, (k % 5) switch { 0 => C(0.66f, 0.46f, 0.18f, 0.9f), 1 => C(0.68f, 0.34f, 0.12f, 0.9f), 2 => C(0.3f, 0.2f, 0.14f, 0.9f), 3 => C(0.52f, 0.53f, 0.55f, 0.9f), _ => C(0.74f, 0.7f, 0.6f, 0.9f) })); }
    }
    /// <summary>One of the carved animals, side on, a few centimetres long: lion, tiger, bear, elephant, horse. Faces -z.</summary>
    static void Beast(Node3D n, int kind, Material m)
    {
        float w = kind == 3 ? 0.03f : kind == 2 ? 0.026f : 0.021f, h = kind == 3 ? 0.026f : kind == 2 ? 0.02f : 0.014f, leg = kind == 4 ? 0.024f : 0.015f; Ball(n, V(0, 0, 0), 1, m, V(w, h, 0.007f)); foreach (float x in new[] { -0.7f, -0.45f, 0.45f, 0.7f }) RBox(n, V(x * w, -h * 0.7f - leg / 2, x is -0.45f or 0.45f ? -0.001f : 0.0015f), V(kind == 3 ? 0.009f : 0.005f, leg + 0.006f, 0.006f), 0.002f, m, V(0, 0, x * 14)); var hd = V(-w - 0.004f, h * (kind == 4 ? 1.7f : 0.7f), 0);
        if (kind == 0) Ball(n, hd + V(0.003f, 0, 0.001f), 1, m, V(0.015f, 0.016f, 0.005f)); Ball(n, hd, 1, m, V(kind == 3 ? 0.014f : 0.0095f, kind == 3 ? 0.014f : 0.008f, 0.0075f)); if (kind == 4) { RBox(n, V(-w * 0.85f, h * 1.05f, 0), V(0.008f, 0.024f, 0.007f), 0.002f, m, V(0, 0, 32)); RBox(n, hd + V(-0.009f, -0.003f, 0), V(0.014f, 0.007f, 0.006f), 0.002f, m, V(0, 0, 20)); }
        if (kind == 3) { Tube(n, new[] { hd + V(-0.012f, 0, 0), hd + V(-0.021f, -0.012f, 0), hd + V(-0.02f, -0.028f, 0), hd + V(-0.028f, -0.034f, 0) }, t => 0.0045f - 0.002f * t, m, 14, 8); Ball(n, hd + V(0.01f, 0.001f, -0.005f), 1, m, V(0.01f, 0.012f, 0.0025f)); } else foreach (float x in new[] { -0.003f, 0.005f }) Ball(n, hd + V(x, 0.008f, 0), 0.0032f, m); Tube(n, new[] { V(w, h * 0.4f, 0), V(w + 0.01f, h * 0.2f, 0), V(w + 0.014f, h * (kind < 2 ? 1.2f : -0.6f), 0) }, _ => 0.0018f, m, 10, 6);
    }
    static void Locker190(Node3D n)
    {
        var g = C(0.24f, 0.3f, 0.27f, 0.8f); RBox(n, V(0, 1.0f, 0.03f), V(1.1f, 2.0f, 0.54f), 0.008f, g); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.27f, 1.0f, -0.25f), V(0.52f, 1.9f, 0.02f), 0.004f, C(0.28f, 0.35f, 0.31f, 0.8f)); for (int k = 0; k < 4; k++) RBox(n, V(s * 0.27f, 1.7f + k * 0.035f, -0.2615f), V(0.3f, 0.008f, 0.004f), 0.001f, C(0.1f, 0.13f, 0.12f, 1)); foreach (float y in new[] { 0.25f, 1.0f, 1.75f }) RBox(n, V(s * 0.535f, y, -0.25f), V(0.02f, 0.1f, 0.034f), 0.002f, Metal(1)); }
        RBox(n, V(0.05f, 1.05f, -0.275f), V(0.024f, 0.18f, 0.02f), 0.004f, Metal(1.1f)); RBox(n, V(-0.27f, 1.45f, -0.262f), V(0.2f, 0.1f, 0.004f), 0.001f, White); RBox(n, V(-0.06f, 1.05f, -0.268f), V(0.06f, 0.09f, 0.018f), 0.004f, Iron); Cyl(n, V(-0.06f, 1.06f, -0.281f), 0.02f, 0.012f, Metal(1.2f), V(90, 0, 0), 24);
    }
    /// <summary>A rubber ball, 11 cm: red and white in eight gores, a gold star. Stands on y = 0.</summary>
    static void Ball190(Node3D n)
    {
        const float R = 0.055f; for (int k = 0; k < 8; k++) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); float a0 = k * Mathf.Tau / 8, a1 = a0 + Mathf.Tau / 8; Vector3 P(int i, int j) { float th = Mathf.Pi * i / 16, a = Mathf.Lerp(a0, a1, j / 4f); return V(Mathf.Sin(th) * Mathf.Cos(a), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(a)); } void Q(Vector3 a, Vector3 b, Vector3 c) { if ((b - a).Cross(c - a).LengthSquared() < 1e-10f) return; if ((b - a).Cross(c - a).Dot(a) > 0) (b, c) = (c, b); foreach (var p in new[] { a, b, c }) { st.SetNormal(p); st.SetUV(new Vector2(p.X, p.Y)); st.AddVertex(p * R + V(0, R, 0)); } } for (int i = 0; i < 16; i++) for (int j = 0; j < 4; j++) { Q(P(i, j), P(i + 1, j), P(i + 1, j + 1)); Q(P(i, j), P(i + 1, j + 1), P(i, j + 1)); } Inst(st.Commit(), k % 2 == 0 ? Red : White, n); }
        Star(n, V(0, R, -R - 0.0006f), 0.024f, 0.002f); Torus(n, V(0, R, 0), R * 1.004f, 0.0025f, Gold);
    }
    static void Star(Node3D n, Vector3 at, float r, float t) { for (int k = 0; k < 5; k++) { float a = Mathf.Tau * k / 5; RBox(n, at + V(Mathf.Sin(a) * r * 0.45f, Mathf.Cos(a) * r * 0.45f, 0), V(r * 0.36f, r * 0.9f, t), t * 0.3f, Gold, V(0, 0, -Mathf.RadToDeg(a))); } }
    /// <summary>35 cm of grey felt with button eyes; a red and gold saddle that says HF. Faces -z.</summary>
    static void Elephant190(Node3D n)
    {
        var f = C(0.46f, 0.47f, 0.5f, 1); var pk = C(0.68f, 0.5f, 0.5f, 1); BallHi(n, V(0, 0.2f, 0.02f), 0.1f, f, V(0.95f, 0.88f, 1.2f)); foreach (int a in new[] { -1, 1 }) foreach (float z in new[] { -0.055f, 0.095f }) { Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.036f, 0), new Vector2(0.04f, 0.01f), new Vector2(0.036f, 0.07f), new Vector2(0.04f, 0.16f), new Vector2(0, 0.17f) }, 22, 1, true), f, n, V(a * 0.055f, 0, z)); for (int k = -1; k < 2; k++) Ball(n, V(a * 0.055f + k * 0.018f, 0.012f, z - 0.036f), 0.008f, White, V(1, 1, 0.4f)); }
        BallHi(n, V(0, 0.275f, -0.115f), 0.072f, f, V(0.95f, 1, 0.95f)); Tube(n, new[] { V(0, 0.26f, -0.175f), V(0, 0.2f, -0.22f), V(0, 0.12f, -0.225f), V(0, 0.07f, -0.25f), V(0, 0.08f, -0.285f) }, t => 0.03f - 0.014f * t, f, 30, 14, true); foreach (int s in new[] { -1, 1 }) { BallHi(n, V(s * 0.09f, 0.285f, -0.095f), 0.07f, f, V(0.85f, 1.05f, 0.2f)); BallHi(n, V(s * 0.09f, 0.28f, -0.107f), 0.055f, pk, V(0.8f, 1, 0.12f)); Cyl(n, V(s * 0.034f, 0.296f, -0.178f), 0.0085f, 0.004f, C(0.05f, 0.05f, 0.05f, 0.4f), V(90, s * -22, 0), 16); Cyl(n, V(s * 0.034f, 0.232f, -0.187f), 0.008f, 0.045f, White, V(62, 0, 0), 10, 0.003f); }
        BallHi(n, V(0, 0.222f, 0.03f), 0.1f, Red, V(1.0f, 0.82f, 0.62f)); for (int k = 0; k < 2; k++) Torus(n, V(0, 0.215f, -0.03f + k * 0.12f), 0.09f, 0.006f, Gold, V(90, 0, 0)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.1005f, 0.235f, 0.018f), V(0.004f, 0.034f, 0.006f), 0.001f, Gold); RBox(n, V(s * 0.1005f, 0.235f, 0.034f), V(0.004f, 0.034f, 0.006f), 0.001f, Gold); RBox(n, V(s * 0.1012f, 0.235f, 0.026f), V(0.004f, 0.006f, 0.014f), 0.001f, Gold); } Tube(n, new[] { V(0, 0.22f, 0.135f), V(0.01f, 0.19f, 0.158f), V(0.004f, 0.14f, 0.165f) }, _ => 0.006f, f, 14, 8); Ball(n, V(0.004f, 0.133f, 0.165f), 0.011f, C(0.2f, 0.2f, 0.22f, 1));
    }
    /// <summary>A lacquered red rod with gold ends, 42 cm, lying along z on y = 0.</summary>
    static void Rod190(Node3D n) { Cyl(n, V(0, 0.013f, 0), 0.0115f, 0.4f, C(0.6f, 0.05f, 0.04f, 0.3f), V(90, 0, 0), 26); foreach (int s in new[] { -1, 1 }) { Cyl(n, V(0, 0.013f, s * 0.205f), 0.013f, 0.03f, Gold, V(90, 0, 0), 26); BallHi(n, V(0, 0.013f, s * 0.225f), 0.013f, Gold); Torus(n, V(0, 0.013f, s * 0.18f), 0.0115f, 0.002f, Gold, V(90, 0, 0)); } }
    /// <summary>What a ball did to a plaster wall: five round dents with cracks from them. Back at z = 0.</summary>
    static void Dents190(Node3D n) { var rng = new Random(37); foreach (var (x, y, s) in new[] { (0f, 0f, 1f), (0.42f, 0.2f, 0.7f), (-0.36f, 0.31f, 0.8f), (0.24f, -0.34f, 0.6f), (-0.5f, -0.16f, 0.55f) }) { Cyl(n, V(x, y, -0.0045f), 0.075f * s, 0.002f, C(0.36f, 0.35f, 0.33f, 1), V(90, 0, 0), 30); Cyl(n, V(x, y, -0.0075f), 0.05f * s, 0.004f, C(0.24f, 0.23f, 0.22f, 1), V(90, 0, 0), 26); for (int k = 0; k < 7; k++) { float a = k * 0.9f + (float)rng.NextDouble() * 0.5f, l = s * (0.12f + 0.12f * (float)rng.NextDouble()); var d = V(Mathf.Cos(a), Mathf.Sin(a), 0); var p = V(x, y, -0.005f); Tube(n, new[] { p + d * 0.06f * s, p + d * l * 0.6f + V(0.012f * (k % 3 - 1), 0.01f, 0), p + d * l }, t => 0.0026f * (1 - 0.8f * t), C(0.2f, 0.19f, 0.18f, 1), 10, 5); } } }
}
