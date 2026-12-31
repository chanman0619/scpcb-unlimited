using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 188-197 batch, second part: SCP-191's room and what people bring her, SCP-192 and its booth, SCP-193 and its lab.</summary>
public static class AnnexModels22b
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Wood(float r, float g, float b) => AnnexKit.Mat("wood.jpg", new Color(r, g, b));
    static StandardMaterial3D White => C(0.86f, 0.85f, 0.8f, 0.8f); static StandardMaterial3D Beige => C(0.7f, 0.67f, 0.58f, 0.75f); static StandardMaterial3D Black => C(0.07f, 0.07f, 0.075f, 0.8f); static StandardMaterial3D Red => C(0.62f, 0.1f, 0.08f, 0.7f);
    static StandardMaterial3D Glassy(float a = 0.22f) => new() { AlbedoColor = new Color(0.7f, 0.8f, 0.82f, a), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    static StandardMaterial3D Glow(float r, float g, float b, float e) => AnnexKit.Flat(new Color(r, g, b), true, e);
    /// <summary>Several lumps run together into one skin (k: how softly; res: cells along the longest side).</summary>
    internal static MeshInstance3D Blob(Node3D n, (Vector3 c, Vector3 r)[] parts, Material m, float k, int res)
    {
        var lo = parts[0].c - parts[0].r; var hi = parts[0].c + parts[0].r; foreach (var (c, r) in parts) { lo = lo.Min(c - r); hi = hi.Max(c + r); } var pad = Vector3.One * (k * 0.5f + 0.004f); lo -= pad; hi += pad; var size = hi - lo;
        float cell = Mathf.Max(size.X, Mathf.Max(size.Y, size.Z)) / res; float least = parts.Min(q => Mathf.Min(q.r.X, Mathf.Min(q.r.Y, q.r.Z))); cell = Mathf.Clamp(cell, 0.0015f, Mathf.Max(0.0016f, least * 0.7f));
        return Inst(AnnexSdf.Mesh(p => { float d = AnnexSdf.Ellipsoid(p, parts[0].c, parts[0].r); for (int i = 1; i < parts.Length; i++) d = AnnexSdf.SMin(d, AnnexSdf.Ellipsoid(p, parts[i].c, parts[i].r), k); return d; }, null, new Aabb(lo, size), cell), m, n);
    }
    static void Part(Node3D r, string name, Action<Node3D> build) { r.AddChild(new Node3D { Name = name }); On(r, name, build); }

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            // SCP-191
            case "futon191": On(r, "", Futon); return true;
            case "her191": Her(r); return true;
            case "socket191": On(r, "", n => { RBox(n, V(0, 0, -0.008f), V(0.085f, 0.13f, 0.016f), 0.004f, White); foreach (int s in new[] { -1, 1 }) { foreach (int q in new[] { -1, 1 }) RBox(n, V(q * 0.009f, s * 0.03f + 0.005f, -0.0165f), V(0.004f, 0.014f, 0.002f), 0.0005f, Black); Cyl(n, V(0, s * 0.03f - 0.011f, -0.0165f), 0.004f, 0.002f, Black, V(90, 0, 0), 12); } RBox(n, V(0, 0.032f, -0.032f), V(0.034f, 0.04f, 0.032f), 0.008f, C(0.3f, 0.31f, 0.32f, 0.9f)); }); return true;
            case "cable191": On(r, "", n => Tube(n, new[] { V(0.07f, 0.27f, 0.03f), V(0.19f, 0.2f, 0.08f), V(0.26f, 0.03f, 0.14f), V(0.28f, 0.012f, 0.26f), V(0.2f, 0.012f, 0.4f), V(-0.02f, 0.014f, 0.5f), V(-0.2f, 0.02f, 0.793f), V(-0.25f, 0.09f, 0.823f), V(-0.25f, 0.2f, 0.835f) }, _ => 0.006f, C(0.2f, 0.2f, 0.21f, 0.9f), 80, 8)); return true;
            case "cutoff191": On(r, "", n => { RBox(n, V(0, 0, -0.06f), V(0.26f, 0.38f, 0.12f), 0.008f, C(0.45f, 0.47f, 0.46f, 0.7f)); RBox(n, V(0, 0.02f, -0.124f), V(0.2f, 0.26f, 0.01f), 0.004f, C(0.36f, 0.38f, 0.37f, 0.7f)); RBox(n, V(0.05f, 0.05f, -0.15f), V(0.03f, 0.13f, 0.03f), 0.008f, Red); Cyl(n, V(0.05f, -0.01f, -0.137f), 0.022f, 0.02f, Black, V(90, 0, 0), 20); RBox(n, V(-0.05f, 0.09f, -0.1305f), V(0.07f, 0.04f, 0.003f), 0.001f, White); Ball(n, V(-0.05f, 0.02f, -0.13f), 0.009f, Glow(0.35f, 0.9f, 0.4f, 1)); Tube(n, new[] { V(0, 0.19f, -0.06f), V(0, 0.6f, -0.05f), V(0, 1.55f, -0.05f) }, _ => 0.014f, Metal(0.9f), 10, 12); }); return true;
            case "pc191": Pc(r); return true;
            case "desk191": On(r, "", n => { RBox(n, V(0, 0.735f, 0), V(1.7f, 0.04f, 0.72f), 0.006f, Wood(0.66f, 0.55f, 0.42f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.82f, 0.3575f, 0), V(0.04f, 0.715f, 0.68f), 0.004f, Wood(0.6f, 0.5f, 0.38f)); RBox(n, V(0, 0.5f, 0.33f), V(1.6f, 0.4f, 0.02f), 0.004f, Wood(0.6f, 0.5f, 0.38f)); }); return true;
            case "hatch191": On(r, "", n => { RBox(n, V(0, 0, 0), V(0.62f, 0.05f, 0.34f), 0.004f, Metal(1.05f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.29f, 0.16f, 0), V(0.04f, 0.3f, 0.34f), 0.004f, Metal(1.0f)); RBox(n, V(0, 0.31f, 0), V(0.62f, 0.04f, 0.34f), 0.004f, Metal(1.0f)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(0, 0.16f, s * 0.155f), V(0.53f, 0.26f, 0.012f), 0.003f, Glassy(0.25f)); RBox(n, V(0.18f, 0.16f, s * 0.172f), V(0.03f, 0.1f, 0.022f), 0.006f, Metal(1.2f)); } }); return true;
            case "globe191": On(r, "", Globe); return true;
            case "rabbit191": On(r, "", Rabbit); return true;
            case "musicbox191": On(r, "", n => { RBox(n, V(0, 0.045f, 0), V(0.16f, 0.09f, 0.11f), 0.006f, C(0.36f, 0.16f, 0.2f, 0.5f)); RBox(n, V(0, 0.096f, 0), V(0.168f, 0.014f, 0.118f), 0.004f, C(0.42f, 0.2f, 0.24f, 0.5f)); for (int k = 0; k < 5; k++) { float a = k * Mathf.Tau / 5; Ball(n, V(Mathf.Cos(a) * 0.018f, 0.104f, Mathf.Sin(a) * 0.018f), 0.012f, C(0.85f, 0.8f, 0.62f), V(1, 0.3f, 1)); } Ball(n, V(0, 0.105f, 0), 0.009f, C(0.8f, 0.6f, 0.2f)); Cyl(n, V(0.095f, 0.045f, 0), 0.004f, 0.03f, C(0.7f, 0.58f, 0.3f, 0.4f, 0.4f), V(0, 0, 90), 10); RBox(n, V(0.112f, 0.045f, 0), V(0.006f, 0.034f, 0.014f), 0.002f, C(0.7f, 0.58f, 0.3f, 0.4f, 0.4f)); }); return true;
            case "crate191": On(r, "", n => { var k = C(0.66f, 0.54f, 0.38f, 0.95f); RBox(n, V(0, 0.006f, 0), V(0.46f, 0.012f, 0.32f), 0.002f, k); foreach (int s in new[] { -1, 1 }) { RBox(n, V(0, 0.09f, s * 0.156f), V(0.46f, 0.17f, 0.008f), 0.002f, k); RBox(n, V(s * 0.226f, 0.09f, 0), V(0.008f, 0.17f, 0.304f), 0.002f, k); RBox(n, V(0, 0.172f, s * 0.216f), V(0.45f, 0.006f, 0.125f), 0.002f, k, V(s * 28, 0, 0)); RBox(n, V(s * 0.285f, 0.172f, 0), V(0.125f, 0.006f, 0.3f), 0.002f, k, V(0, 0, s * -28)); } RBox(n, V(0, 0.09f, -0.1625f), V(0.2f, 0.07f, 0.004f), 0.0005f, White); }); return true;
            // SCP-192
            case "xray192": Xray(r); return true;
            case "console192": Console(r); return true;
            case "lightbox192": On(r, "", LightBox); return true;
            case "geiger192": On(r, "", n => { RBox(n, V(0, 0, -0.045f), V(0.17f, 0.24f, 0.09f), 0.01f, C(0.62f, 0.5f, 0.12f, 0.75f)); Cyl(n, V(0, 0.05f, -0.0915f), 0.052f, 0.006f, White, V(90, 0, 0), 32); for (int k = 0; k < 7; k++) { float a = Mathf.DegToRad(-60 + k * 20); RBox(n, V(Mathf.Sin(a) * 0.04f, 0.045f + Mathf.Cos(a) * 0.04f, -0.0952f), V(0.002f, 0.01f, 0.0012f), 0.0003f, k > 4 ? Red : Black, V(0, 0, -Mathf.RadToDeg(a))); } RBox(n, V(-0.014f, 0.058f, -0.0955f), V(0.0025f, 0.045f, 0.0015f), 0.0004f, Red, V(0, 0, 35)); Cyl(n, V(-0.04f, -0.055f, -0.098f), 0.016f, 0.018f, Black, V(90, 0, 0), 20); Ball(n, V(0.04f, -0.055f, -0.09f), 0.008f, Glow(0.9f, 0.3f, 0.15f, 0.8f)); Tube(n, new[] { V(0, -0.12f, -0.045f), V(0.01f, -0.2f, -0.05f), V(0.06f, -0.22f, -0.05f), V(0.07f, -0.1f, -0.05f), V(0.105f, -0.02f, -0.05f) }, _ => 0.005f, Black, 26, 8); Cyl(n, V(0.105f, 0.03f, -0.05f), 0.016f, 0.15f, Metal(1.1f), null, 18); }); return true;
            case "apron192": On(r, "", n => { foreach (float x in new[] { -0.3f, 0.3f }) { Cyl(n, V(x, 0.42f, -0.05f), 0.008f, 0.1f, Metal(1.1f), V(90, 0, 0), 12); Blob(n, new[] { (V(x, 0.3f, -0.05f), V(0.16f, 0.1f, 0.035f)), (V(x, -0.05f, -0.05f), V(0.24f, 0.42f, 0.03f)), (V(x, -0.36f, -0.05f), V(0.26f, 0.14f, 0.035f)) }, x < 0 ? C(0.24f, 0.3f, 0.36f, 0.9f) : C(0.3f, 0.34f, 0.3f, 0.9f), 0.08f, 24); } RBox(n, V(0, 0.42f, -0.008f), V(1.1f, 0.09f, 0.016f), 0.003f, Wood(0.5f, 0.42f, 0.34f)); }); return true;
            // SCP-193
            case "box193": Snail(r); return true;
            case "tissue193": On(r, "", n => Tissue(n, 7)); return true;
            case "tissues193": On(r, "", n => { RBox(n, V(0, 0.012f, 0), V(0.11f, 0.02f, 0.11f), 0.006f, White); Tissue(Sub(n, "T", V(0, 0.02f, 0)), 3); }); return true;
            case "burner193": Burner(r); return true;
            case "gloves193": On(r, "", n => { RBox(n, V(0, 0.05f, 0), V(0.24f, 0.1f, 0.13f), 0.003f, C(0.34f, 0.5f, 0.62f, 0.85f)); RBox(n, V(0, 0.102f, 0), V(0.12f, 0.005f, 0.05f), 0.001f, Black); Ball(n, V(0.01f, 0.104f, 0), 0.03f, C(0.55f, 0.68f, 0.78f, 0.8f), V(1.3f, 0.6f, 0.7f)); RBox(n, V(0.27f, 0.05f, 0), V(0.22f, 0.1f, 0.13f), 0.003f, C(0.8f, 0.8f, 0.76f, 0.85f)); RBox(n, V(0.27f, 0.102f, 0), V(0.14f, 0.005f, 0.06f), 0.001f, Black); for (int k = 0; k < 3; k++) RBox(n, V(0.27f, 0.1075f + k * 0.005f, 0.004f * k), V(0.12f, 0.005f, 0.045f), 0.002f, C(0.62f, 0.76f, 0.78f, 0.95f)); RBox(n, V(0, 0.055f, -0.0655f), V(0.13f, 0.04f, 0.002f), 0.0005f, White); }); return true;
            case "lab193": On(r, "", n => { var s = Metal(1.0f); RBox(n, V(0, 0.87f, 0), V(2.0f, 0.04f, 0.66f), 0.006f, C(0.2f, 0.22f, 0.23f, 0.7f)); foreach (float x in new[] { -0.66f, 0f, 0.66f }) { RBox(n, V(x, 0.455f, 0.02f), V(0.65f, 0.79f, 0.6f), 0.006f, C(0.62f, 0.64f, 0.6f, 0.75f)); RBox(n, V(x, 0.46f, -0.288f), V(0.6f, 0.72f, 0.018f), 0.005f, C(0.68f, 0.7f, 0.66f, 0.7f)); RBox(n, V(x + 0.22f, 0.66f, -0.305f), V(0.02f, 0.13f, 0.02f), 0.005f, s); } RBox(n, V(0, 0.03f, 0.04f), V(1.94f, 0.06f, 0.54f), 0.002f, Black); }); return true;
        }
        return AnnexModels22c.Make(name, r);
    }

    // ---------------------------------------------------------------- SCP-191

    /// <summary>A low slatted base, a fifteen-centimetre pad, a quilt somebody chose, a pillow. Lies along x, 2 m; the wall's at +z.</summary>
    static void Futon(Node3D n)
    {
        for (int k = 0; k < 9; k++) RBox(n, V(-0.92f + k * 0.23f, 0.075f, 0), V(0.09f, 0.025f, 1.1f), 0.004f, Wood(0.66f, 0.54f, 0.4f)); foreach (float z in new[] { -0.45f, 0, 0.45f }) RBox(n, V(0, 0.032f, z), V(2.0f, 0.064f, 0.06f), 0.004f, Wood(0.6f, 0.48f, 0.35f)); RBox(n, V(0, 0.165f, 0), V(2.0f, 0.15f, 1.12f), 0.05f, C(0.76f, 0.74f, 0.68f, 1)); RBox(n, V(-0.72f, 0.28f, 0.06f), V(0.42f, 0.11f, 0.6f), 0.05f, C(0.8f, 0.8f, 0.78f, 1));
        var a = C(0.34f, 0.44f, 0.56f, 1); var b = C(0.6f, 0.56f, 0.44f, 1); for (int x = 0; x < 3; x++) for (int z = 0; z < 5; z++) RBox(n, V(0.47f + x * 0.22f, 0.249f, -0.46f + z * 0.23f), V(0.226f, 0.036f, 0.236f), 0.014f, (x + z) % 2 == 0 ? a : b); RBox(n, V(0.33f, 0.257f, 0), V(0.12f, 0.05f, 1.16f), 0.022f, a);
    }
    /// <summary>Somebody small, sitting on the bed with her knees up and her back mostly to the room, in a big grey jumper with the hood up; a cable goes from her sleeve to the wall. Sits on y = 0, faces -z. "Head" turns.</summary>
    static void Her(Node3D r)
    {
        var g = C(0.4f, 0.43f, 0.47f, 1); var gd = C(0.33f, 0.36f, 0.4f, 1); var t = C(0.22f, 0.25f, 0.33f, 1); var sock = C(0.74f, 0.7f, 0.6f, 1);
        On(r, "", n =>
        {
            Blob(n, new[] { (V(0, 0.09f, 0.03f), V(0.15f, 0.1f, 0.13f)), (V(0, 0.22f, 0.025f), V(0.135f, 0.14f, 0.11f)), (V(0, 0.35f, 0.0f), V(0.145f, 0.1f, 0.105f)), (V(-0.1f, 0.37f, -0.005f), V(0.06f, 0.06f, 0.065f)), (V(0.1f, 0.37f, -0.005f), V(0.06f, 0.06f, 0.065f)) }, g, 0.07f, 40);
            foreach (int s in new[] { -1, 1 })
            {
                Tube(n, new[] { V(s * 0.075f, 0.075f, -0.04f), V(s * 0.085f, 0.2f, -0.17f), V(s * 0.08f, 0.3f, -0.24f), V(s * 0.078f, 0.27f, -0.27f), V(s * 0.07f, 0.14f, -0.27f), V(s * 0.062f, 0.045f, -0.275f) }, u => 0.056f - 0.016f * u, t, 34, 18, true); Ball(n, V(s * 0.06f, 0.035f, -0.31f), 0.036f, sock, V(0.9f, 0.85f, 1.7f));
                Tube(n, new[] { V(s * 0.135f, 0.38f, -0.005f), V(s * 0.17f, 0.29f, -0.06f), V(s * 0.155f, 0.21f, -0.17f), V(s * 0.09f, 0.2f, -0.29f), V(s * 0.02f, 0.205f, -0.315f) }, u => 0.05f - 0.008f * u, gd, 30, 16, true);
            }
            Ball(n, V(0, 0.205f, -0.318f), 0.036f, gd, V(1.2f, 0.95f, 0.9f));
        });
        r.AddChild(new Node3D { Name = "Head", Position = V(0, 0.43f, -0.01f) }); On(r, "Head", n =>
        {
            Blob(n, new[] { (V(0, 0.09f, 0.02f), V(0.098f, 0.112f, 0.1f)), (V(0, 0.0f, 0.03f), V(0.09f, 0.055f, 0.07f)), (V(0, 0.15f, 0.045f), V(0.07f, 0.06f, 0.08f)) }, g, 0.06f, 36); Inst(new TorusMesh { InnerRadius = 0.066f, OuterRadius = 0.092f, Rings = 36, RingSegments = 12 }, gd, n, V(0, 0.082f, -0.066f), V(90, 0, 0)); Cyl(n, V(0, 0.082f, -0.074f), 0.074f, 0.004f, C(0.035f, 0.03f, 0.035f, 1), V(90, 0, 0), 30);
            var h = C(0.17f, 0.11f, 0.07f, 0.9f); var rng = new Random(191); for (int k = 0; k < 26; k++) { float x = -0.062f + k * 0.005f, l = 0.075f + 0.03f * (float)rng.NextDouble(); Tube(n, new[] { V(x * 0.8f, 0.142f - Mathf.Abs(x) * 0.25f, -0.074f), V(x, 0.12f, -0.088f), V(x * 1.02f, 0.13f - l, -0.086f) }, u => 0.0045f * (1 - 0.6f * u), h, 10, 6); }
        });
    }
    /// <summary>A square beige computer. Stands on y = 0, screen at -z. "Text" is what's on it.</summary>
    static void Pc(Node3D r)
    {
        On(r, "", n =>
        {
            var b = Beige; RBox(n, V(0, 0.06f, 0.05f), V(0.44f, 0.12f, 0.4f), 0.008f, b); for (int k = 0; k < 2; k++) { RBox(n, V(0.1f, 0.082f - k * 0.034f, -0.1515f), V(0.15f, 0.022f, 0.006f), 0.002f, C(0.6f, 0.57f, 0.5f, 0.8f)); RBox(n, V(0.1f, 0.082f - k * 0.034f, -0.155f), V(0.11f, 0.003f, 0.003f), 0.0005f, Black); } Ball(n, V(-0.17f, 0.05f, -0.151f), 0.005f, Glow(0.3f, 0.9f, 0.35f, 1)); for (int k = 0; k < 6; k++) RBox(n, V(-0.1f, 0.04f + k * 0.009f, -0.1505f), V(0.09f, 0.003f, 0.004f), 0.0005f, Black);
            Cyl(n, V(0, 0.132f, 0.05f), 0.1f, 0.024f, b, null, 30); RBox(n, V(0, 0.3f, 0.02f), V(0.4f, 0.33f, 0.24f), 0.02f, b); RBox(n, V(0, 0.3f, 0.18f), V(0.28f, 0.24f, 0.16f), 0.03f, b); RBox(n, V(0, 0.31f, -0.1f), V(0.33f, 0.255f, 0.008f), 0.012f, C(0.5f, 0.48f, 0.42f, 0.8f)); RBox(n, V(0, 0.31f, -0.1055f), V(0.3f, 0.225f, 0.007f), 0.01f, C(0.03f, 0.045f, 0.035f, 0.25f)); Ball(n, V(0.17f, 0.155f, -0.1f), 0.005f, Glow(0.9f, 0.6f, 0.2f, 1));
            RBox(n, V(0, 0.014f, -0.29f), V(0.44f, 0.026f, 0.16f), 0.006f, b, V(3, 0, 0)); for (int y = 0; y < 5; y++) for (int x = 0; x < 15; x++) if (y > 0 || x is > 3 and < 11 == false || x == 4) RBox(n, V(-0.197f + x * 0.0262f + (y == 0 ? 0 : y % 2 * 0.004f), 0.031f + y * 0.0016f, -0.345f + y * 0.026f), V(0.022f, 0.009f, 0.021f), 0.003f, x is 0 or 14 ? C(0.5f, 0.48f, 0.43f, 0.85f) : C(0.8f, 0.78f, 0.7f, 0.85f)); RBox(n, V(-0.01f, 0.031f, -0.345f), V(0.16f, 0.009f, 0.021f), 0.003f, C(0.8f, 0.78f, 0.7f, 0.85f)); Tube(n, new[] { V(0.1f, 0.016f, -0.21f), V(0.14f, 0.008f, -0.18f), V(0.18f, 0.01f, -0.15f) }, _ => 0.004f, Beige, 10, 8);
        });
        var l = new Label3D { Name = "Text", Text = "", FontSize = 64, PixelSize = 0.00036f, OutlineSize = 0, Modulate = new Color(0.45f, 1f, 0.55f), Width = 770, AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Position = V(0, 0.206f, -0.1105f), RotationDegrees = V(0, 180, 0), DoubleSided = false }; l.VerticalAlignment = VerticalAlignment.Bottom; r.AddChild(l);
    }
    static void Globe(Node3D n) { Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.05f, 0), new Vector2(0.052f, 0.008f), new Vector2(0.044f, 0.03f), new Vector2(0, 0.032f) }, 32, 1, true), C(0.25f, 0.12f, 0.08f, 0.5f), n); Cyl(n, V(0, 0.034f, 0), 0.036f, 0.008f, White, null, 28); RBox(n, V(0.006f, 0.05f, 0.004f), V(0.022f, 0.024f, 0.02f), 0.001f, C(0.6f, 0.24f, 0.16f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(0.006f + s * 0.006f, 0.0665f, 0.004f), V(0.017f, 0.003f, 0.025f), 0.0008f, White, V(0, 0, s * -42)); for (int k = 0; k < 3; k++) Cyl(n, V(-0.018f + k * 0.001f, 0.045f + k * 0.009f, -0.004f), 0.012f - k * 0.003f, 0.012f, C(0.12f, 0.34f, 0.18f), null, 14, 0.001f); var rng = new Random(9); for (int k = 0; k < 24; k++) { float a = (float)rng.NextDouble() * 6.28f, h = 0.043f + 0.05f * (float)rng.NextDouble(), q = 0.026f * (float)rng.NextDouble(); Ball(n, V(Mathf.Cos(a) * q, h, Mathf.Sin(a) * q), 0.0014f, White); } BallHi(n, V(0, 0.07f, 0), 0.044f, Glassy(0.2f)); }
    static void Rabbit(Node3D n) { var f = C(0.66f, 0.58f, 0.48f, 1); var c = C(0.8f, 0.76f, 0.68f, 1); Blob(n, new[] { (V(0, 0.07f, 0), V(0.055f, 0.07f, 0.05f)), (V(0, 0.155f, -0.005f), V(0.045f, 0.042f, 0.042f)), (V(-0.045f, 0.02f, -0.045f), V(0.024f, 0.022f, 0.045f)), (V(0.045f, 0.02f, -0.045f), V(0.024f, 0.022f, 0.045f)) }, f, 0.02f, 34); foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(s * 0.02f, 0.185f, 0.005f), V(s * 0.03f, 0.235f, 0.012f), V(s * (s > 0 ? 0.062f : 0.03f), s > 0 ? 0.25f : 0.285f, 0.012f), V(s * (s > 0 ? 0.08f : 0.026f), s > 0 ? 0.215f : 0.315f, 0.004f) }, t => 0.012f + 0.006f * Mathf.Sin(t * 3), f, 18, 12, true); Tube(n, new[] { V(s * 0.05f, 0.115f, -0.005f), V(s * 0.075f, 0.08f, -0.025f), V(s * 0.07f, 0.05f, -0.045f) }, _ => 0.015f, f, 14, 12, true); Ball(n, V(s * 0.018f, 0.163f, -0.043f), 0.0045f, Black); Ball(n, V(s * 0.045f, 0.021f, -0.088f), 0.014f, c, V(1, 1, 0.4f)); } Ball(n, V(0, 0.147f, -0.046f), 0.006f, C(0.5f, 0.26f, 0.26f), V(1.2f, 0.8f, 0.7f)); BallHi(n, V(0, 0.075f, -0.02f), 0.042f, c, V(0.9f, 1.2f, 0.85f)); RBox(n, V(0, 0.112f, -0.038f), V(0.05f, 0.012f, 0.012f), 0.004f, C(0.24f, 0.36f, 0.5f)); Ball(n, V(0, 0.04f, 0.055f), 0.02f, c); }

    // ---------------------------------------------------------------- SCP-192

    /// <summary>The table (along x, top at 0.84), the column behind it, and the tube on its arm. The mark's on the floor round it. "Tube" moves along; "Lamp" is the beam's light.</summary>
    static void Xray(Node3D r)
    {
        var w = C(0.76f, 0.77f, 0.74f, 0.6f); var d = C(0.24f, 0.27f, 0.29f, 0.65f);
        On(r, "", n =>
        {
            RBox(n, V(0, 0.36f, 0), V(1.2f, 0.7f, 0.46f), 0.03f, w); RBox(n, V(0, 0.03f, 0), V(1.3f, 0.06f, 0.56f), 0.01f, d); RBox(n, V(0, 0.75f, 0), V(2.1f, 0.05f, 0.7f), 0.01f, d); RBox(n, V(0, 0.81f, 0), V(2.06f, 0.07f, 0.66f), 0.03f, Black); RBox(n, V(0.82f, 0.86f, 0), V(0.32f, 0.06f, 0.44f), 0.028f, C(0.62f, 0.64f, 0.62f, 1)); RBox(n, V(0, 0.69f, -0.33f), V(0.5f, 0.05f, 0.08f), 0.006f, w); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.45f, 0.4f, -0.2325f), V(0.2f, 0.3f, 0.006f), 0.003f, C(0.7f, 0.71f, 0.68f, 0.7f));
            RBox(n, V(0, 0.045f, 0.62f), V(2.6f, 0.09f, 0.14f), 0.008f, d); foreach (float z in new[] { 0.59f, 0.65f }) RBox(n, V(0, 0.095f, z), V(2.56f, 0.012f, 0.012f), 0.002f, Metal(1.2f));
            // the stand: feet, lines, where to be
            foreach (float z in new[] { -1.25f, 0.95f }) RBox(n, V(0, 0.0025f, z), V(3.0f, 0.005f, 0.07f), 0.0005f, C(0.72f, 0.58f, 0.08f, 0.95f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 1.465f, 0.0025f, -0.15f), V(0.07f, 0.005f, 2.13f), 0.0005f, C(0.72f, 0.58f, 0.08f, 0.95f)); foreach (int s in new[] { -1, 1 }) { Ball(n, V(s * 0.12f, 0.002f, -0.8f), 0.05f, C(0.72f, 0.58f, 0.08f, 0.95f), V(0.8f, 0.1f, 1.7f)); Ball(n, V(s * 0.12f, 0.0012f, -0.67f), 0.035f, C(0.72f, 0.58f, 0.08f, 0.95f), V(0.9f, 0.05f, 1)); }
        });
        r.AddChild(new Node3D { Name = "Tube", Position = V(-0.3f, 0, 0) }); On(r, "Tube", n =>
        {
            RBox(n, V(0, 0.14f, 0.62f), V(0.36f, 0.09f, 0.3f), 0.01f, w); RBox(n, V(0, 1.15f, 0.62f), V(0.16f, 2.0f, 0.13f), 0.01f, w); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.05f, 1.18f, 0.5535f), V(0.014f, 1.8f, 0.006f), 0.002f, Metal(1.2f)); RBox(n, V(0, 1.86f, 0.5f), V(0.24f, 0.22f, 0.24f), 0.02f, d); RBox(n, V(0, 1.86f, 0.25f), V(0.1f, 0.12f, 0.5f), 0.01f, w); RBox(n, V(0, 1.84f, -0.02f), V(0.2f, 0.18f, 0.18f), 0.02f, d);
            Cyl(n, V(0, 1.86f, 0), 0.1f, 0.56f, w, V(0, 0, 90), 36); foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.3f, 1.86f, 0), 0.075f, 0.05f, d, V(0, 0, 90), 32); Tube(n, new[] { V(s * 0.24f, 1.94f, 0.02f), V(s * 0.28f, 2.12f, 0.2f), V(s * 0.12f, 2.2f, 0.5f), V(s * 0.05f, 2.1f, 0.64f) }, _ => 0.018f, Black, 26, 12); } RBox(n, V(0, 1.71f, 0), V(0.22f, 0.14f, 0.22f), 0.012f, d); RBox(n, V(0, 1.632f, 0), V(0.16f, 0.02f, 0.16f), 0.003f, Black); RBox(n, V(0, 1.72f, -0.116f), V(0.13f, 0.07f, 0.01f), 0.003f, w); foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.035f, 1.72f, -0.126f), 0.014f, 0.016f, Black, V(90, 0, 0), 20); Tube(n, new[] { V(s * 0.13f, 1.8f, -0.09f), V(s * 0.16f, 1.8f, -0.19f), V(s * 0.16f, 1.72f, -0.21f), V(s * 0.13f, 1.68f, -0.1f) }, _ => 0.01f, Black, 20, 10); }
        });
        Part(r, "Lamp", n => { RBox(n, V(-0.3f, 1.6205f, 0), V(0.1f, 0.004f, 0.1f), 0.001f, Glow(1f, 0.95f, 0.75f, 2.2f)); });
    }
    /// <summary>A sloping panel with four large keys and one red one. Stands on y = 0, front at -z. "K0".."K3" light the key that's in.</summary>
    static void Console(Node3D r)
    {
        On(r, "", n =>
        {
            RBox(n, V(0, 0.4f, 0.02f), V(0.9f, 0.8f, 0.44f), 0.012f, C(0.62f, 0.63f, 0.6f, 0.7f)); RBox(n, V(0, 0.86f, 0), V(0.92f, 0.05f, 0.52f), 0.01f, C(0.24f, 0.27f, 0.29f, 0.65f), V(-16, 0, 0)); Vector3 S(float x, float z) => V(x, 0.888f + z * 0.287f, z); foreach (int k in new[] { 0, 1, 2, 3 }) RBox(n, S(0.33f - k * 0.13f, -0.06f) + V(0, 0.006f, 0), V(0.1f, 0.022f, 0.1f), 0.006f, C(0.78f, 0.77f, 0.7f, 0.7f), V(-16, 0, 0));
            Cyl(n, S(-0.3f, -0.06f), 0.05f, 0.02f, Black, V(-16, 0, 0), 30); Cyl(n, S(-0.3f, -0.06f) + V(0, 0.016f, 0), 0.036f, 0.024f, Red, V(-16, 0, 0), 30); foreach (int k in new[] { 0, 1 }) { Cyl(n, S(0.28f - k * 0.2f, 0.13f) + V(0, 0.002f, 0), 0.05f, 0.012f, White, V(-16, 0, 0), 30); RBox(n, S(0.28f - k * 0.2f, 0.135f) + V(0.004f, 0.01f, 0), V(0.003f, 0.002f, 0.05f), 0.0004f, Red, V(-16, 30 - k * 60, 0)); } for (int k = 0; k < 3; k++) RBox(n, S(-0.2f - k * 0.07f, 0.13f) + V(0, 0.01f, 0), V(0.012f, 0.036f, 0.012f), 0.003f, Metal(1.2f), V(k == 1 ? 14 : -44, 0, 0));
        });
        for (int i = 0; i < 4; i++) { int k = i; Part(r, "K" + i, n => RBox(n, V(0.33f - k * 0.13f, 0.888f - 0.06f * 0.287f + 0.0185f, -0.0635f), V(0.06f, 0.003f, 0.06f), 0.001f, Glow(1f, 0.75f, 0.3f, 1.2f), V(-16, 0, 0))); }
    }
    static void LightBox(Node3D n) { RBox(n, V(0, 0, -0.05f), V(1.12f, 0.68f, 0.1f), 0.01f, C(0.36f, 0.38f, 0.39f, 0.7f)); RBox(n, V(0, 0.0f, -0.1022f), V(1.04f, 0.6f, 0.006f), 0.001f, Glow(0.75f, 0.83f, 0.88f, 0.55f)); int i = 0; foreach (string p in new[] { "xray192_head_1.jpg", "xray192_chest_2.jpg" }) { var m = Tex(p, 1, 0.5f); m.EmissionEnabled = true; m.EmissionTexture = m.AlbedoTexture; m.EmissionEnergyMultiplier = 0.55f; Inst(new QuadMesh { Size = new Vector2(0.42f, 0.53f) }, m, n, V(-0.26f + i * 0.52f, 0, -0.1095f), V(0, 180, 0)); RBox(n, V(-0.26f + i * 0.52f, 0.275f, -0.113f), V(0.1f, 0.02f, 0.008f), 0.002f, Metal(1.1f)); i++; } }

    // ---------------------------------------------------------------- SCP-193

    /// <summary>A cube of tissues in a flowered cardboard box. It isn't quite cardboard, and there's a hem of something wet under it. "Eyes" come out when it's sure of you.</summary>
    static void Snail(Node3D r)
    {
        On(r, "", n =>
        {
            RBox(n, V(0, 0.066f, 0), V(0.118f, 0.118f, 0.118f), 0.007f, C(0.5f, 0.64f, 0.66f, 0.8f)); var rng = new Random(193); foreach (int f in new[] { 0, 1, 2, 3 }) for (int k = 0; k < 5; k++) { float a = f * Mathf.Pi / 2, u = -0.04f + (float)rng.NextDouble() * 0.08f, y = 0.03f + (float)rng.NextDouble() * 0.075f; var nr = V(Mathf.Sin(a), 0, Mathf.Cos(a)); var t = V(Mathf.Cos(a), 0, -Mathf.Sin(a)); for (int q = 0; q < 5; q++) { float b = q * Mathf.Tau / 5; Ball(n, nr * 0.0592f + t * (u + Mathf.Cos(b) * 0.006f) + V(0, y + Mathf.Sin(b) * 0.006f, 0), 0.0045f, k % 2 == 0 ? C(0.85f, 0.7f, 0.72f, 0.9f) : C(0.86f, 0.84f, 0.7f, 0.9f), V(Mathf.Abs(nr.X) > 0.5f ? 0.16f : 1, 1, Mathf.Abs(nr.Z) > 0.5f ? 0.16f : 1)); } Ball(n, nr * 0.0596f + t * u + V(0, y, 0), 0.003f, C(0.7f, 0.5f, 0.16f), V(Mathf.Abs(nr.X) > 0.5f ? 0.3f : 1, 1, Mathf.Abs(nr.Z) > 0.5f ? 0.3f : 1)); }
            Ball(n, V(0, 0.1252f, 0), 0.036f, C(0.24f, 0.2f, 0.2f, 0.7f), V(1, 0.03f, 0.55f)); Blob(n, new[] { (V(0, 0.006f, 0), V(0.075f, 0.009f, 0.072f)), (V(0.03f, 0.005f, 0.05f), V(0.04f, 0.007f, 0.035f)), (V(-0.04f, 0.005f, -0.04f), V(0.045f, 0.007f, 0.04f)), (V(0.0f, 0.004f, 0.085f), V(0.02f, 0.005f, 0.03f)) }, new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.7f, 0.6f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f }, 0.02f, 34); Tissue(Sub(n, "Top", V(0, 0.118f, 0)), 5);
        });
        Part(r, "Eyes", n => { foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(s * 0.016f, 0.02f, -0.06f), V(s * 0.022f, 0.04f, -0.085f), V(s * 0.028f, 0.075f, -0.095f) }, t => 0.0032f - 0.0012f * t, C(0.78f, 0.72f, 0.64f, 0.25f), 14, 10, true); Ball(n, V(s * 0.0285f, 0.078f, -0.0955f), 0.004f, C(0.12f, 0.1f, 0.1f, 0.2f)); } });
    }
    /// <summary>One of them, crumpled, soft-edged.</summary>
    static void Tissue(Node3D n, int seed)
    {
        var rng = new Random(seed); const int N = 22; var P = new Vector3[N + 1, N + 1]; float R() => (float)rng.NextDouble(); var ph = Enumerable.Range(0, 8).Select(_ => R() * 6.28f).ToArray();
        for (int i = 0; i <= N; i++) for (int j = 0; j <= N; j++) { float u = i / (float)N * 2 - 1, v = j / (float)N * 2 - 1, r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u); float fold = Mathf.Sin(a * 3 + ph[0]) * 0.5f + Mathf.Sin(a * 5 + ph[1] + r * 3) * 0.3f; float rad = 0.012f + r * (0.034f + 0.012f * fold), h = 0.006f + r * (0.052f + 0.02f * Mathf.Sin(a * 4 + ph[2])) + 0.004f * Mathf.Sin(u * 9 + ph[3]) * Mathf.Sin(v * 8 + ph[4]); P[i, j] = V(Mathf.Cos(a + r * 0.7f) * rad, h, Mathf.Sin(a + r * 0.7f) * rad); }
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); void T(Vector3 a, Vector3 b, Vector3 c) { var nr = (c - a).Cross(b - a); if (nr.LengthSquared() < 1e-14f) return; nr = nr.Normalized(); foreach (var p in new[] { a, b, c }) { st.SetNormal(nr); st.SetUV(new Vector2(p.X, p.Z) * 6); st.AddVertex(p); } } for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { T(P[i, j], P[i + 1, j], P[i + 1, j + 1]); T(P[i, j], P[i + 1, j + 1], P[i, j + 1]); } Inst(st.Commit(), new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.88f, 0.84f), Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled }, n);
    }
    /// <summary>A gas-fired bin for what mustn't be left lying about. "Fire" shows behind its little window.</summary>
    static void Burner(Node3D r)
    {
        On(r, "", n =>
        {
            var g = C(0.32f, 0.36f, 0.34f, 0.8f); Cyl(n, V(0, 0.52f, 0), 0.3f, 0.86f, g, null, 44); foreach (float y in new[] { 0.12f, 0.52f, 0.93f }) Torus(n, V(0, y, 0), 0.3f, 0.012f, Metal(0.8f)); for (int k = 0; k < 3; k++) { float a = k * Mathf.Tau / 3 + 0.5f; Cyl(n, V(Mathf.Cos(a) * 0.22f, 0.05f, Mathf.Sin(a) * 0.22f), 0.025f, 0.1f, Black, null, 14); } Inst(Lathe(new[] { new Vector2(0.31f, 0.95f), new Vector2(0.3f, 0.99f), new Vector2(0.16f, 1.08f), new Vector2(0.09f, 1.1f), new Vector2(0.09f, 1.12f), new Vector2(0, 1.12f) }, 40, 1, true), g, n); Cyl(n, V(0, 2.05f, 0), 0.08f, 1.95f, Metal(0.9f), null, 26); foreach (float y in new[] { 1.4f, 2.1f }) Torus(n, V(0, y, 0), 0.08f, 0.008f, Metal(1.1f));
            RBox(n, V(0, 0.78f, -0.285f), V(0.3f, 0.2f, 0.06f), 0.012f, Metal(0.75f)); RBox(n, V(0, 0.78f, -0.32f), V(0.25f, 0.15f, 0.02f), 0.006f, g); RBox(n, V(0, 0.73f, -0.345f), V(0.16f, 0.02f, 0.03f), 0.006f, Black); RBox(n, V(0, 0.4f, -0.29f), V(0.2f, 0.14f, 0.05f), 0.01f, Metal(0.75f)); RBox(n, V(0, 0.4f, -0.3165f), V(0.15f, 0.09f, 0.004f), 0.002f, C(0.12f, 0.06f, 0.03f, 0.2f)); Tube(n, new[] { V(0.29f, 0.22f, 0.08f), V(0.4f, 0.2f, 0.12f), V(0.42f, 0.06f, 0.2f), V(0.42f, 0.03f, 0.5f) }, _ => 0.012f, C(0.62f, 0.5f, 0.1f, 0.6f), 22, 12); Cyl(n, V(0.36f, 0.21f, 0.1f), 0.025f, 0.03f, Red, V(0, 40, 90), 18);
        });
        Part(r, "Fire", n => RBox(n, V(0, 0.4f, -0.321f), V(0.14f, 0.08f, 0.004f), 0.0005f, Glow(1f, 0.42f, 0.08f, 1.6f)));
    }
}
