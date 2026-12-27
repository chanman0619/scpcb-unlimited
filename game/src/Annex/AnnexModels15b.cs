using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;

namespace ScpcbD.Annex;

/// <summary>Models for the third round of the 101-200 batch, first half (125, 126, 127, 128, 129).</summary>
public static class AnnexModels15b
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "dot125": Dot(r); return true;
            case "mask125": Mask(r); return true;
            case "lamp125": HandLamp(r); return true;
            case "box125": MirrorBox(r); return true;
            case "lid125": MirrorLid(r); return true;
            case "bin125": Bin(r); return true;
            case "irmon125": IrMonitor(r); return true;
            case "maskrail125": MaskRail(r); return true;
            case "sensor126": Sensor(r); return true;
            case "vanity126": Vanity(r); return true;
            case "sofa126": Sofa(r); return true;
            case "easel126": Easel(r); return true;
            case "gun127": Gun(r); return true;
            case "gunheld127": Gun(r, true); return true;
            case "gunitem127": { var g = Sub(r, "Gun", V(0, 0.026f, 0)); g.RotationDegrees = V(0, 0, 90); Gun(g); return true; }
            case "tank127": Tank127(r); return true;
            case "calcium127": Jar(r, C(0.9f, 0.89f, 0.85f, 1), C(0.28f, 0.4f, 0.55f)); return true;
            case "protein127": Jar(r, C(0.75f, 0.6f, 0.4f, 1), C(0.55f, 0.28f, 0.2f)); return true;
            case "teeth127": TeethTray(r); return true;
            case "tooth127": Tooth(r, V(0, 0, 0), 0); return true;
            case "gunrack127": GunRack(r); return true;
            case "wheel128": Wheel(r); return true;
            case "pedestal128": Pedestal(r); return true;
            case "armour128": Armour(r); return true;
            case "nozzle128": FoamNozzle(r); return true;
            case "laser128": Laser(r); return true;
            case "petri129": PetriRack(r); return true;
            case "antifungal129": Antifungal(r); return true;
            case "cabinet129": Cabinet129(r); return true;
            case "mound129": Mound(r); return true;
            case "drip129": Drip(r); return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- 125

    /// <summary>The dot, 17.2 mm: nothing at all, perfectly round. Faces +z.</summary>
    static void Dot(Node3D r)
    {
        var k = new StandardMaterial3D { AlbedoColor = new Color(0, 0, 0), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Inst(new CylinderMesh { TopRadius = 0.0086f, BottomRadius = 0.0086f, Height = 0.0004f, RadialSegments = 40 }, k, r, null, V(90, 0, 0));
    }

    static StandardMaterial3D? _nylon;
    static StandardMaterial3D Nylon => _nylon ??= new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.1f, 0.11f, 0.72f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    /// <summary>A face mesh: a padded hoop, a dome of fine black nylon, an elastic strap. Lies on its back.</summary>
    static void Mask(Node3D r)
    {
        var pad = C(0.17f, 0.18f, 0.17f, 1); var ring = Torus(r, V(0, 0.014f, 0), 0.095f, 0.012f, pad); ring.Scale = V(0.86f, 1, 1.15f);
        Inst(new SphereMesh { Radius = 0.095f, Height = 0.1f, IsHemisphere = true, RadialSegments = 36, Rings = 10 }, Nylon, r, V(0, 0.016f, 0), null, V(0.86f, 0.9f, 1.15f));
        for (int i = -3; i <= 3; i++) { float x = i * 0.021f, z = 0.107f * Mathf.Sqrt(Mathf.Max(0, 1 - x * x / 0.0068f)); Tube(r, new[] { V(x, 0.02f, -z), V(x, 0.02f + 0.085f * (1 - Mathf.Abs(i) * 0.19f), 0), V(x, 0.02f, z) }, _ => 0.0007f, pad, 14, 5, true); }
        Tube(r, new[] { V(-0.082f, 0.012f, 0.02f), V(-0.12f, 0.006f, 0.1f), V(0, 0.006f, 0.17f), V(0.12f, 0.006f, 0.1f), V(0.082f, 0.012f, 0.02f) }, _ => 0.006f, C(0.32f, 0.33f, 0.3f, 1), 30, 6);
    }

    /// <summary>A hand lamp in matte rubber, its lens frosted: lies along z, light toward -z.</summary>
    static void HandLamp(Node3D r)
    {
        const float Y = 0.03f; var al = C(0.17f, 0.18f, 0.19f, 0.5f, 0.35f); var dk = C(0.075f, 0.078f, 0.08f, 0.95f); var band = C(0.55f, 0.42f, 0.1f, 0.9f); var x90 = V(90, 0, 0); var on = V(0, Y, 0);
        Cyl(r, on + V(0, 0, 0.035f), 0.0168f, 0.15f, al, x90, 40);                                                                       // the barrel
        for (int i = 0; i < 15; i++) Torus(r, on + V(0, 0, -0.012f + i * 0.0068f), 0.0168f, 0.0017f, dk, x90);                            // ribbed rubber grip
        foreach (float z in new[] { -0.022f, 0.094f }) Torus(r, on + V(0, 0, z), 0.0172f, 0.0022f, al, x90);
        Cyl(r, on + V(0, 0, 0.118f), 0.0185f, 0.022f, al, x90, 40); Cyl(r, on + V(0, 0, 0.1305f), 0.0125f, 0.006f, dk, x90, 28);          // tail cap and its rubber
        Cyl(r, on + V(0, 0, -0.045f), 0.0195f, 0.03f, al, x90, 40); for (int i = 0; i < 4; i++) Torus(r, on + V(0, 0, -0.035f - i * 0.0062f), 0.0195f, 0.0016f, dk, x90);      // neck, cooling fins
        Tube(r, new[] { on + V(0, 0, -0.056f), on + V(0, 0, -0.066f), on + V(0, 0, -0.078f), on + V(0, 0, -0.108f) }, t => t < 0.34f ? 0.0205f : t < 0.67f ? 0.026f : 0.0315f, al, 24, 40);
        Torus(r, on + V(0, 0, -0.092f), 0.0312f, 0.0022f, band, x90); Torus(r, on + V(0, 0, -0.111f), 0.0295f, 0.0042f, dk, x90);
        for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; Inst(AnnexMeshX.RoundBox(V(0.011f, 0.006f, 0.009f), 0.002f), dk, r, on + V(Mathf.Sin(a) * 0.0305f, Mathf.Cos(a) * 0.0305f, -0.1135f), V(0, 0, -Mathf.RadToDeg(a))); }     // the bezel's teeth
        Cyl(r, on + V(0, 0, -0.1125f), 0.0268f, 0.002f, C(1f, 0.96f, 0.84f, 1, 0, 0.9f), x90, 40);
        Inst(AnnexMeshX.RoundBox(V(0.013f, 0.006f, 0.02f), 0.0028f), dk, r, on + V(0, 0.0205f, -0.043f)); Ball(r, on + V(0, 0.0238f, -0.043f), 0.0036f, band, V(1, 0.45f, 1));     // the switch, under the thumb
        Tube(r, new[] { on + V(0, 0, 0.133f), on + V(0.014f, -0.012f, 0.146f), on + V(0.012f, -0.05f, 0.152f), on + V(-0.006f, -0.062f, 0.15f), on + V(-0.01f, -0.03f, 0.145f), on + V(0, 0, 0.134f) }, _ => 0.0013f, dk, 30, 7);           // its lanyard
    }

    /// <summary>A mirror box: padded outside, silver-plated brass inside, open to -z ("Mirror" is its back plate, at y 0.3). 0.6 x 0.6 x 0.42, on a stand 0.75 m high.</summary>
    static void MirrorBox(Node3D r)
    {
        var st = C(0.24f, 0.25f, 0.26f, 0.95f); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Box(r, V(a * 0.24f, 0.37f, b * 0.15f), V(0.04f, 0.74f, 0.04f), st); Box(r, V(0, 0.2f, 0), V(0.5f, 0.03f, 0.32f), st); Box(r, V(0, 0.745f, 0), V(0.62f, 0.03f, 0.44f), st);
        var pad = C(0.31f, 0.33f, 0.29f, 1); var b0 = Sub(r, "Box", V(0, 1.06f, 0));
        foreach (int s in new[] { -1, 1 }) { Inst(AnnexMeshX.RoundBox(V(0.06f, 0.6f, 0.42f), 0.026f), pad, b0, V(s * 0.27f, 0, 0)); Inst(AnnexMeshX.RoundBox(V(0.49f, 0.06f, 0.42f), 0.026f), pad, b0, V(0, s * 0.27f, 0)); } Inst(AnnexMeshX.RoundBox(V(0.56f, 0.56f, 0.06f), 0.026f), pad, b0, V(0, 0, 0.18f));
        var m = Sub(b0, "Mirror", V(0, 0, 0.146f)); Inst(new QuadMesh { Size = new Vector2(0.48f, 0.48f) }, Silver, m, V(0, 0, 0), V(0, 180, 0));
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Ball(b0, V(s * 0.302f, (i - 1) * 0.19f, 0), 0.012f, st);
    }
    static StandardMaterial3D? _silver;
    /// <summary>Polished plate: an even pale sheen (no real reflection: the module draws the dot itself).</summary>
    internal static StandardMaterial3D Silver => _silver ??= new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.66f, 0.68f), Metallic = 0.45f, Roughness = 0.22f, EmissionEnabled = true, Emission = new Color(0.12f, 0.13f, 0.14f) };

    /// <summary>The padded lid with its mesh window, hinged on its top edge (origin); hangs down -y, outer face -z.</summary>
    static void MirrorLid(Node3D r)
    {
        var pad = C(0.31f, 0.33f, 0.29f, 1); foreach (int s in new[] { -1, 1 }) { Inst(AnnexMeshX.RoundBox(V(0.09f, 0.6f, 0.05f), 0.022f), pad, r, V(s * 0.255f, -0.3f, 0)); Inst(AnnexMeshX.RoundBox(V(0.43f, 0.09f, 0.05f), 0.022f), pad, r, V(0, -0.3f + s * 0.255f, 0)); }
        Box(r, V(0, -0.3f, 0), V(0.43f, 0.43f, 0.004f), Nylon); Box(r, V(0, -0.56f, -0.035f), V(0.08f, 0.03f, 0.02f), Dark);
    }

    static void Bin(Node3D r)
    {
        var b = C(0.45f, 0.36f, 0.12f, 0.95f); Cyl(r, V(0, 0.3f, 0), 0.2f, 0.6f, b, null, 32, 0.24f); Torus(r, V(0, 0.6f, 0), 0.24f, 0.012f, b); Cyl(r, V(0, 0.585f, 0), 0.225f, 0.01f, Dark, null, 32); Box(r, V(0, 0.36f, -0.228f), V(0.22f, 0.14f, 0.004f), Paper, V(-4, 0, 0));
        Rod(r, V(-0.08f, 0.6f, 0.02f), V(-0.02f, 0.615f, -0.1f), 0.005f, C(0.5f, 0.5f, 0.52f, 0.7f)); Box(r, V(0.07f, 0.605f, 0.04f), V(0.12f, 0.02f, 0.08f), Dark, V(4, 25, 8)); foreach (int s in new[] { -1, 1 }) Torus(r, V(0.03f + s * 0.028f, 0.61f, -0.05f), 0.023f, 0.003f, Dark, V(12, 0, 0));
    }

    /// <summary>An infrared monitor on a wall bracket: back on z 0, screen toward -z ("Screen" at its glass).</summary>
    static void IrMonitor(Node3D r)
    {
        var c = C(0.19f, 0.2f, 0.19f, 0.95f); Inst(AnnexMeshX.RoundBox(V(0.7f, 0.5f, 0.12f), 0.025f), c, r, V(0, 0, -0.16f)); Box(r, V(0, 0, -0.05f), V(0.12f, 0.12f, 0.1f), Dark); Box(r, V(0, 0.02f, -0.222f), V(0.6f, 0.4f, 0.004f), C(0.02f, 0.05f, 0.03f, 1)); Sub(r, "Screen", V(0, 0.02f, -0.2265f)); for (int i = 0; i < 4; i++) Cyl(r, V(0.2f + i * 0.03f, -0.215f, -0.223f), 0.008f, 0.012f, Dark, V(90, 0, 0), 12);
    }

    static void MaskRail(Node3D r)
    {
        Box(r, V(0, 0, -0.02f), V(1.2f, 0.12f, 0.03f), AnnexKit.Mat("wood.jpg")); for (int i = 0; i < 4; i++) { float x = -0.45f + i * 0.3f; Tube(r, new[] { V(x, 0.01f, -0.03f), V(x, -0.02f, -0.08f), V(x, 0.02f, -0.1f) }, _ => 0.006f, Dark, 10, 7); }
    }

    // ---------------------------------------------------------------- 126

    /// <summary>An acoustic sensor on a wall: a small grey dish with a lamp. Back on z 0, faces -z.</summary>
    static void Sensor(Node3D r)
    {
        Cyl(r, V(0, 0, -0.012f), 0.05f, 0.024f, Dark, V(90, 0, 0), 24); Inst(Lathe(new[] { V2(0.004f, 0), V2(0.05f, 0.012f), V2(0.085f, 0.035f), V2(0.1f, 0.06f), V2(0.094f, 0.06f), V2(0.08f, 0.04f), V2(0.004f, 0.008f) }, 30, 1, true), C(0.6f, 0.61f, 0.6f, 0.9f), r, V(0, 0, -0.02f), V(-90, 0, 0));
        Rod(r, V(0, 0, -0.02f), V(0, 0, -0.075f), 0.004f, Steel); Ball(r, V(0, 0, -0.077f), 0.011f, Dark); Ball(r, V(0, -0.07f, -0.02f), 0.007f, C(0.2f, 0.8f, 0.35f, 0.6f, 0, 0.8f));
    }
    static Vector2 V2(float x, float y) => new(x, y);

    /// <summary>A vanity: a dresser with drawers and an oval mirror over it ("Glass" is its face), brushes she can't pick up, a vase.</summary>
    static void Vanity(Node3D r)
    {
        var w = AnnexKit.Mat("wood.jpg"); var b = C(0.6f, 0.5f, 0.25f, 0.5f, 0.4f); Inst(AnnexMeshX.RoundBox(V(1.15f, 0.05f, 0.48f), 0.012f), w, r, V(0, 0.77f, 0)); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.39f, 0.4f, 0), V(0.34f, 0.7f, 0.44f), w); for (int i = 0; i < 3; i++) { Inst(AnnexMeshX.RoundBox(V(0.3f, 0.2f, 0.02f), 0.008f), w, r, V(s * 0.39f, 0.17f + i * 0.225f, -0.226f)); Ball(r, V(s * 0.39f, 0.17f + i * 0.225f, -0.245f), 0.013f, b); } }
        Box(r, V(0, 0.68f, 0), V(0.45f, 0.13f, 0.42f), w); var rim = Torus(r, V(0, 1.2f, 0.2f), 0.33f, 0.026f, w, V(90, 0, 0)); rim.Scale = V(0.85f, 1, 1.12f); var g = Cyl(Sub(r, "Glass", V(0, 1.2f, 0.195f)), V(0, 0, 0), 0.325f, 0.008f, Silver, V(90, 0, 0), 48); g.Scale = V(0.85f, 1, 1.12f); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.3f, 0.79f, 0.2f), V(s * 0.27f, 1.16f, 0.2f), 0.014f, w);
        Rod(r, V(-0.42f, 0.803f, -0.1f), V(-0.32f, 0.803f, -0.06f), 0.006f, w); Inst(AnnexMeshX.RoundBox(V(0.09f, 0.022f, 0.045f), 0.01f), b, r, V(-0.28f, 0.808f, -0.045f), V(0, -22, 0)); Inst(Lathe(new[] { V2(0.02f, 0.17f), V2(0.015f, 0.14f), V2(0.045f, 0.07f), V2(0.03f, 0.005f), V2(0.001f, 0) }, 24, 1, true), C(0.3f, 0.42f, 0.5f, 0.6f), r, V(0.42f, 0.795f, 0.05f));
        for (int i = 0; i < 5; i++) { float a = i * 1.3f; var t = V(0.42f + Mathf.Cos(a) * 0.07f, 1.15f + i % 3 * 0.03f, 0.05f + Mathf.Sin(a) * 0.05f); Tube(r, new[] { V(0.42f, 0.93f, 0.05f), V(0.42f, 1.05f, 0.05f), t }, _ => 0.0022f, C(0.2f, 0.32f, 0.13f), 10, 5); Ball(r, t, 0.022f, i % 2 == 0 ? C(0.75f, 0.68f, 0.5f) : C(0.6f, 0.3f, 0.36f), V(1, 0.7f, 1)); }
    }

    /// <summary>An easel with a print of a landscape clipped to it, for something to talk about.</summary>
    static void Easel(Node3D r)
    {
        var w = AnnexKit.Mat("wood.jpg"); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.32f, 0, -0.12f), V(s * 0.04f, 1.65f, 0.05f), 0.014f, w); Rod(r, V(0, 0, 0.5f), V(0, 1.6f, 0.06f), 0.014f, w); Box(r, V(0, 0.8f, -0.06f), V(0.7f, 0.03f, 0.06f), w, V(-5, 0, 0));
        Box(r, V(0, 1.1f, -0.015f), V(0.74f, 0.55f, 0.02f), Paper, V(6, 0, 0)); Box(r, V(0, 1.19f, -0.0165f), V(0.68f, 0.28f, 0.03f), C(0.42f, 0.52f, 0.6f, 1), V(6, 0, 0)); Box(r, V(0, 0.97f, -0.046f), V(0.68f, 0.21f, 0.03f), C(0.3f, 0.36f, 0.17f, 1), V(6, 0, 0));
        Ball(r, V(0.18f, 1.22f, -0.031f), 0.045f, C(0.8f, 0.72f, 0.5f, 1), V(1, 1, 0.1f)); for (int i = 0; i < 5; i++) Ball(r, V(-0.28f + i * 0.05f, 1.07f + i % 2 * 0.012f, -0.055f), 0.034f, C(0.14f, 0.2f, 0.1f, 1), V(1, 1.4f, 0.15f));
    }

    // ---------------------------------------------------------------- 127

    /// <summary>SCP-127 in gun space (barrel -z, top +y, centred between grip and barrel): an MP5K-PDW whose shell is steel and polymer and
    /// whose inside isn't. The pistol grip is round (0, -0.07, 0.035), the foregrip round (0, -0.07, -0.115). "Eye" of the selector: "Selector".</summary>
    /// <summary>The gun. In the hands its stock is folded along its right side ("held"); "Flesh" is what breathes (PlayerGun).</summary>
    static void Gun(Node3D r, bool held = false)
    {
        var st = C(0.115f, 0.118f, 0.125f, 0.5f, 0.35f); var hi = C(0.23f, 0.235f, 0.245f, 0.45f, 0.4f); var po = C(0.075f, 0.077f, 0.08f, 0.9f); var gr = C(0.105f, 0.107f, 0.108f, 1); var fl = C(0.52f, 0.2f, 0.19f, 0.5f); var gum = C(0.66f, 0.33f, 0.33f, 0.4f); var iv = C(0.86f, 0.81f, 0.67f, 0.45f); var pit = C(0.09f, 0.02f, 0.02f, 0.7f); var x90 = V(90, 0, 0);
        void R(Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => Inst(AnnexMeshX.RoundBox(size, round), m, r, at, rot);
        // stamped receiver: the rounded upper, the narrower lower, pressed ribs, seams, pins
        R(V(0, 0.024f, 0.002f), V(0.036f, 0.036f, 0.23f), 0.015f, st); R(V(0, 0.0f, 0.0f), V(0.033f, 0.03f, 0.222f), 0.006f, st); Box(r, V(0, 0.0105f, 0.002f), V(0.0352f, 0.0016f, 0.218f), hi);
        foreach (int s in new[] { -1, 1 }) { R(V(s * 0.0175f, 0.026f, 0.055f), V(0.004f, 0.006f, 0.09f), 0.0018f, st); R(V(s * 0.0175f, 0.026f, -0.075f), V(0.004f, 0.006f, 0.05f), 0.0018f, st); foreach (var (y, z) in new[] { (-0.008f, 0.09f), (-0.008f, 0.012f), (0.0f, -0.098f) }) Cyl(r, V(s * 0.0168f, y, z), 0.0034f, 0.002f, hi, V(0, 0, 90), 16); }
        R(V(0, 0.012f, 0.1205f), V(0.037f, 0.056f, 0.014f), 0.0065f, po); Cyl(r, V(0, 0.012f, 0.131f), 0.006f, 0.004f, hi, x90, 20);                 // end cap, its sling stud
        // cocking tube and handle
        Cyl(r, V(0, 0.036f, -0.135f), 0.0115f, 0.075f, st, x90, 28); Torus(r, V(0, 0.036f, -0.17f), 0.0105f, 0.0022f, hi, x90); Rod(r, V(-0.008f, 0.037f, -0.128f), V(-0.027f, 0.043f, -0.126f), 0.0036f, hi); Ball(r, V(-0.029f, 0.0438f, -0.126f), 0.0056f, po, V(1, 1, 1.5f));
        // sights: drum behind, hooded post in front
        R(V(0, 0.044f, 0.082f), V(0.018f, 0.01f, 0.034f), 0.003f, st); Cyl(r, V(0, 0.054f, 0.082f), 0.0105f, 0.017f, st, V(0, 0, 90), 28); foreach (int s in new[] { -1, 1 }) Cyl(r, V(s * 0.0092f, 0.054f, 0.082f), 0.0042f, 0.0016f, hi, V(0, 0, 90), 16); Cyl(r, V(0, 0.0545f, 0.0925f), 0.0026f, 0.003f, pit, x90, 14);
        Torus(r, V(0, 0.054f, -0.158f), 0.0105f, 0.0024f, st, x90); Box(r, V(0, 0.05f, -0.158f), V(0.002f, 0.014f, 0.003f), hi); R(V(0, 0.044f, -0.158f), V(0.01f, 0.008f, 0.012f), 0.002f, st);
        // trigger housing, pistol grip with its stippling, guard and trigger
        R(V(0, -0.022f, 0.045f), V(0.037f, 0.032f, 0.115f), 0.009f, po); R(V(0, -0.075f, 0.046f), V(0.031f, 0.1f, 0.046f), 0.012f, po, V(-15, 0, 0)); R(V(0, -0.122f, 0.059f), V(0.033f, 0.01f, 0.05f), 0.004f, gr, V(-15, 0, 0));
        for (int i = 0; i < 8; i++) foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.0153f, -0.046f - i * 0.0085f, 0.038f + i * 0.0023f), V(0.002f, 0.0035f, 0.03f), gr, V(-15, 0, 0));
        Tube(r, new[] { V(0, -0.036f, 0.022f), V(0, -0.064f, 0.012f), V(0, -0.066f, -0.012f), V(0, -0.036f, -0.018f) }, _ => 0.0034f, po, 22, 10).Scale = V(1.6f, 1, 1); Tube(r, new[] { V(0, -0.036f, 0.004f), V(0, -0.052f, -0.001f), V(0, -0.06f, -0.007f) }, _ => 0.003f, hi, 10, 8);
        // fore-end and its vertical grip
        R(V(0, 0.0f, -0.13f), V(0.044f, 0.046f, 0.098f), 0.014f, po); for (int i = 0; i < 6; i++) foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.0215f, 0.002f, -0.097f - i * 0.0115f), V(0.0024f, 0.026f, 0.004f), gr); R(V(0, -0.06f, -0.122f), V(0.034f, 0.085f, 0.034f), 0.013f, po, V(8, 0, 0)); for (int i = 0; i < 5; i++) Torus(r, V(0, -0.04f - i * 0.012f, -0.1195f - i * 0.0017f), 0.0158f, 0.0021f, gr, V(8, 0, 0));
        Cyl(r, V(0, 0.008f, -0.2f), 0.0088f, 0.055f, st, x90, 28); for (int i = 0; i < 3; i++) Torus(r, V(0, 0.008f, -0.205f - i * 0.006f), 0.009f, 0.0014f, hi, x90);
        // selector: white, red, red, and the lever
        var sel = Sub(r, "Selector", V(-0.0195f, -0.014f, 0.038f)); Cyl(sel, V(0, 0, 0), 0.006f, 0.004f, hi, V(0, 0, 90), 18); Box(sel, V(-0.0015f, 0, -0.009f), V(0.003f, 0.005f, 0.02f), Paper); for (int i = 0; i < 3; i++) Ball(r, V(-0.0185f, -0.004f - i * 0.0085f, 0.0205f), 0.0016f, i == 0 ? Paper : C(0.6f, 0.12f, 0.1f));

        // what is alive in it: a mouth where the ejection port should be on each side, gums up the seams, a magazine grown into the well
        var f = Sub(r, "Flesh", V(0, 0, 0));
        foreach (int s in new[] { -1, 1 })
        {
            Ball(f, V(s * 0.0158f, 0.022f, -0.012f), 0.0062f, pit, V(0.55f, 1.35f, 5.2f));
            foreach (int u in new[] { -1, 1 })
            {
                Tube(f, new[] { V(s * 0.0172f, 0.022f, -0.047f), V(s * 0.0186f, 0.022f + u * 0.0085f, -0.032f), V(s * 0.019f, 0.022f + u * 0.0098f, -0.012f), V(s * 0.0186f, 0.022f + u * 0.0085f, 0.008f), V(s * 0.0172f, 0.022f, 0.023f) }, t => 0.0014f + 0.0024f * Mathf.Sin(t * Mathf.Pi), gum, 36, 12);
                for (int i = 0; i < 8; i++) { float q = (i - 3.5f) / 4f; Ball(f, V(s * 0.0186f, 0.022f + u * (0.0052f - 0.0016f * q * q), -0.012f + q * 0.0265f), 0.0031f, iv, V(0.6f, 1.25f, 0.86f)); }
            }
            foreach (var (z0, y1, z1, z2) in new[] { (-0.05f, -0.004f, -0.062f, -0.052f), (-0.038f, -0.002f, -0.044f, -0.048f), (0.02f, 0.002f, 0.028f, 0.022f), (0.01f, -0.004f, 0.006f, -0.028f) }) Tube(f, new[] { V(s * 0.018f, 0.014f, z0), V(s * 0.0178f, y1, z1), V(s * 0.0158f, -0.022f, z2) }, t => 0.0021f * (1 - t * 0.6f), fl, 14, 8);
            Tube(f, new[] { V(s * 0.0172f, 0.03f, 0.022f), V(s * 0.0176f, 0.036f, 0.045f), V(s * 0.0165f, 0.034f, 0.068f), V(s * 0.0172f, 0.028f, 0.092f) }, t => 0.0019f * (1 - t * 0.75f), fl, 18, 8);
            Tube(f, new[] { V(s * 0.0172f, 0.03f, -0.045f), V(s * 0.0172f, 0.036f, -0.062f), V(s * 0.0165f, 0.031f, -0.082f) }, t => 0.0017f * (1 - t * 0.75f), fl, 14, 8);
            for (int i = 0; i < 4; i++) Tube(f, new[] { V(s * 0.013f, -0.02f, -0.05f + i * 0.006f), V(s * 0.0165f, -0.045f - i % 2 * 0.012f, -0.052f + i * 0.007f), V(s * 0.0145f, -0.075f - i * 0.006f, -0.058f + i * 0.008f) }, t => 0.002f * (1 - t * 0.7f), fl, 10, 6);
        }
        Tube(f, new[] { V(0, -0.012f, -0.043f), V(0, -0.075f, -0.046f), V(0, -0.135f, -0.058f), V(0, -0.185f, -0.078f) }, t => 0.0165f + 0.002f * Mathf.Sin(t * 14), st, 34, 18).Scale = V(0.85f, 1, 1); Torus(f, V(0, -0.02f, -0.043f), 0.0172f, 0.0052f, fl).Scale = V(0.9f, 1, 1.05f);
        // the muzzle: wet gum round a dark throat, two rows of the next ones coming through
        Torus(f, V(0, 0.008f, -0.2275f), 0.0072f, 0.003f, gum, x90); Cyl(f, V(0, 0.008f, -0.2272f), 0.005f, 0.002f, pit, x90, 16); for (int i = 0; i < 5; i++) { float a = -0.9f + i * 0.45f; Ball(f, V(Mathf.Sin(a) * 0.0052f, 0.008f - Mathf.Cos(a) * 0.0052f, -0.2292f), 0.0015f, iv, V(1, 1.3f, 1)); }

        // the folding stock
        if (held) { R(V(0.0215f, 0.003f, 0.114f), V(0.018f, 0.034f, 0.012f), 0.005f, po); foreach (float y in new[] { 0.014f, -0.01f }) Rod(r, V(0.0275f, y, 0.118f), V(0.0275f, y, -0.085f), 0.0052f, po); R(V(0.029f, -0.012f, -0.092f), V(0.014f, 0.085f, 0.018f), 0.006f, po); }
        else { Rod(r, V(0.006f, 0.018f, 0.128f), V(0.004f, 0.01f, 0.27f), 0.0066f, po); Rod(r, V(0.006f, -0.006f, 0.128f), V(0.004f, -0.04f, 0.268f), 0.0058f, po); R(V(0.004f, -0.018f, 0.276f), V(0.026f, 0.11f, 0.02f), 0.009f, po); }
    }

    static void Tooth(Node3D r, Vector3 at, float yaw)
    {
        var iv = C(0.87f, 0.83f, 0.71f, 0.5f); var ro = C(0.78f, 0.66f, 0.47f, 0.7f); var n = Sub(r, "T", at); n.RotationDegrees = V(0, yaw, 0); Ball(n, V(0, 0.004f, 0), 0.0042f, iv, V(1, 0.95f, 1)); foreach (int s in new[] { -1, 1 }) Ball(n, V(s * 0.0018f, 0.0068f, 0.0005f), 0.0021f, iv); foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(s * 0.0018f, 0.0035f, 0.003f), V(s * 0.0024f, 0.0032f, 0.0075f), V(s * 0.0014f, 0.0028f, 0.0105f) }, t => 0.0019f - 0.0012f * t, ro, 8, 6);
    }

    static void TeethTray(Node3D r)
    {
        var rng = new Random(127); Inst(AnnexMeshX.RoundBox(V(0.32f, 0.012f, 0.22f), 0.005f), Steel, r, V(0, 0.006f, 0)); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.157f, 0.018f, 0), V(0.006f, 0.02f, 0.22f), Steel); Box(r, V(0, 0.018f, s * 0.107f), V(0.308f, 0.02f, 0.006f), Steel); }
        for (int i = 0; i < 26; i++) Tooth(r, V((float)rng.NextDouble() * 0.25f - 0.125f, 0.0123f, (float)rng.NextDouble() * 0.16f - 0.08f), (float)rng.NextDouble() * 360);
        Rod(r, V(0.05f, 0.03f, -0.11f), V(0.17f, 0.034f, 0.05f), 0.002f, Steel); Rod(r, V(0.056f, 0.03f, -0.112f), V(0.173f, 0.034f, 0.046f), 0.002f, Steel);
    }

    /// <summary>The tank: 0.95 x 0.5 x 0.45 m of cloudy water on a steel stand, two slings to hang the gun from ("Rest", in the water), an aerator.</summary>
    static void Tank127(Node3D r)
    {
        Box(r, V(0, 0.38f, 0), V(1.0f, 0.76f, 0.48f), C(0.27f, 0.29f, 0.3f, 0.8f, 0.2f)); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.24f, 0.4f, -0.243f), V(0.46f, 0.6f, 0.008f), C(0.33f, 0.35f, 0.36f, 0.8f, 0.2f)); Box(r, V(s * 0.05f, 0.45f, -0.255f), V(0.015f, 0.1f, 0.014f), Steel); }
        var g = Glass(0.13f); Box(r, V(0, 1.01f, -0.222f), V(0.95f, 0.5f, 0.01f), g); Box(r, V(0, 1.01f, 0.222f), V(0.95f, 0.5f, 0.01f), g); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.47f, 1.01f, 0), V(0.01f, 0.5f, 0.43f), g);
        var w = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.8f, 0.7f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.5f }; Box(r, V(0, 0.965f, 0), V(0.92f, 0.4f, 0.42f), w); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Box(r, V(a * 0.475f, 1.01f, b * 0.225f), V(0.02f, 0.5f, 0.02f), Steel); foreach (int b in new[] { -1, 1 }) Box(r, V(0, 1.265f, b * 0.225f), V(0.97f, 0.02f, 0.025f), Steel);
        foreach (int s in new[] { -1, 1 }) { Tube(r, new[] { V(s * 0.13f, 1.265f, -0.225f), V(s * 0.13f, 1.0f, -0.06f), V(s * 0.13f, 0.94f, 0), V(s * 0.13f, 1.0f, 0.06f), V(s * 0.13f, 1.265f, 0.225f) }, _ => 0.004f, C(0.6f, 0.58f, 0.5f), 26, 7); }
        Sub(r, "Rest", V(0, 0.965f, 0)); Tube(r, new[] { V(0.4f, 1.3f, 0.2f), V(0.42f, 1.1f, 0.19f), V(0.4f, 0.8f, 0.16f) }, _ => 0.006f, Dark, 14, 7); var sed = C(0.72f, 0.7f, 0.6f, 1); for (int i = 0; i < 14; i++) Ball(r, V(-0.42f + i * 0.065f, 0.766f, Mathf.Sin(i * 2.1f) * 0.15f), 0.05f, sed, V(1.4f, 0.12f, 1.1f));
    }

    static void Jar(Node3D r, StandardMaterial3D fill, StandardMaterial3D lab)
    {
        Cyl(r, V(0, 0.07f, 0), 0.043f, 0.125f, fill, null, 28); Cyl(r, V(0, 0.08f, 0), 0.05f, 0.16f, Glass(0.2f), null, 28); Cyl(r, V(0, 0.169f, 0), 0.047f, 0.022f, Dark, null, 28); Cyl(r, V(0, 0.075f, 0), 0.0508f, 0.07f, Paper, null, 28); Cyl(r, V(0, 0.1f, 0), 0.0512f, 0.012f, lab, null, 28);
    }

    /// <summary>An armoury rack on a wall: slots for eight long guns, empty but for the clips. 1.6 m wide, back on z 0.</summary>
    static void GunRack(Node3D r)
    {
        var fr = C(0.22f, 0.23f, 0.24f, 0.8f, 0.2f); Box(r, V(0, 0.95f, -0.02f), V(1.6f, 1.7f, 0.03f), fr); foreach (float y in new[] { 0.3f, 1.35f }) { Box(r, V(0, y, -0.12f), V(1.6f, 0.05f, 0.18f), fr); for (int i = 0; i < 8; i++) { float x = -0.7f + i * 0.2f; foreach (int s in new[] { -1, 1 }) Box(r, V(x + s * 0.03f, y + 0.045f, -0.18f), V(0.012f, 0.05f, 0.05f), Dark); } } Box(r, V(0, 1.72f, -0.045f), V(1.5f, 0.09f, 0.012f), Paper);
    }

    // ---------------------------------------------------------------- 128

    /// <summary>The wheel, 1.9 m across, axle along x through the origin: "Rim" turns. Rungs like the thing it was modelled on.</summary>
    static void Wheel(Node3D r)
    {
        var m = Sub(r, "Rim", V(0, 0, 0)); var ru = Sub(m, "Rungs", V(0, 0, 0)); Blur(Sub(r, "Blur", V(0, 0, 0))); var ye = C(0.68f, 0.52f, 0.12f, 0.8f); foreach (int s in new[] { -1, 1 }) { Torus(m, V(s * 0.24f, 0, 0), 0.92f, 0.034f, Steel, V(0, 0, 90)); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; Rod(m, V(s * 0.2f, Mathf.Cos(a) * 0.1f, Mathf.Sin(a) * 0.1f), V(s * 0.24f, Mathf.Cos(a) * 0.9f, Mathf.Sin(a) * 0.9f), 0.024f, Steel); } }
        for (int i = 0; i < 36; i++) { float a = i * Mathf.Tau / 36; Box(ru, V(0, Mathf.Cos(a) * 0.92f, Mathf.Sin(a) * 0.92f), V(0.48f, 0.022f, 0.05f), i % 12 == 0 ? ye : Steel, V(Mathf.RadToDeg(a), 0, 0)); }
        Cyl(m, V(0, 0, 0), 0.13f, 0.5f, Steel, V(0, 0, 90), 32); Cyl(r, V(0, 0, 0), 0.05f, 0.95f, Dark, V(0, 0, 90), 24);
    }

    /// <summary>The wheel going too fast to see its rungs: a see-through drum and two discs of streaks (hidden until it's up to speed).</summary>
    static void Blur(Node3D r)
    {
        r.Visible = false; const int N = 120; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var rng = new System.Random(128); var k = new float[N]; for (int i = 0; i < N; i++) k[i] = 0.5f + 0.5f * Mathf.Sin(i * Mathf.Tau / N * 3) * 0.7f + (float)rng.NextDouble() * 0.3f; k[^1] = k[0];
        void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd) { foreach (var (p, q) in new[] { (a, ca), (b, cb), (c, cc), (a, ca), (c, cc), (d, cd) }) { st.SetColor(q); st.AddVertex(p); } }
        for (int i = 0; i < N; i++)
        {
            float a0 = i * Mathf.Tau / N, a1 = (i + 1) * Mathf.Tau / N, k0 = k[i], k1 = k[(i + 1) % N]; Vector3 P(float x, float a, float d) => V(x, Mathf.Cos(a) * d, Mathf.Sin(a) * d); Color S(float w, float al) => new(0.2f + 0.22f * w, 0.2f + 0.18f * w, 0.2f + 0.08f * w, al * (0.25f + 0.9f * w));
            Q(P(-0.24f, a0, 0.92f), P(0.24f, a0, 0.92f), P(0.24f, a1, 0.92f), P(-0.24f, a1, 0.92f), S(k0, 0.55f), S(k0, 0.55f), S(k1, 0.55f), S(k1, 0.55f));
            foreach (float x in new[] { -0.235f, 0.235f }) Q(P(x, a0, 0.12f), P(x, a0, 0.9f), P(x, a1, 0.9f), P(x, a1, 0.12f), S(k0, 0.42f), S(k0, 0.14f), S(k1, 0.14f), S(k1, 0.42f));
        }
        st.GenerateNormals(); Inst(st.Commit(), new StandardMaterial3D { VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 1, MetallicSpecular = 0 }, r, V(0, 0, 0));
    }

    /// <summary>Its concrete pedestal with the two bearing arms (axle at y 1.55).</summary>
    static void Pedestal(Node3D r)
    {
        var co = AnnexKit.Mat("concretewall.jpg"); Box(r, V(0, 0.2f, 0), V(1.5f, 0.4f, 1.7f), co); Box(r, V(0, 0.43f, 0), V(1.3f, 0.06f, 1.5f), Steel);
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.42f, 1.0f, 0), V(0.12f, 1.1f, 0.3f), Steel); foreach (int b in new[] { -1, 1 }) Rod(r, V(s * 0.42f, 0.46f, b * 0.55f), V(s * 0.42f, 1.3f, b * 0.1f), 0.045f, Steel); Cyl(r, V(s * 0.42f, 1.55f, 0), 0.13f, 0.16f, C(0.3f, 0.31f, 0.33f, 0.6f, 0.3f), V(0, 0, 90), 28); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; Cyl(r, V(s * 0.505f, 1.55f + Mathf.Cos(a) * 0.1f, Mathf.Sin(a) * 0.1f), 0.012f, 0.02f, Dark, V(0, 0, 90), 6); } }
    }

    /// <summary>A rack with three suits of ballistic armour on forms. 2 m wide, back on z 0.</summary>
    static void Armour(Node3D r)
    {
        var v = C(0.13f, 0.14f, 0.13f, 1); var pl = C(0.2f, 0.21f, 0.2f, 0.95f); Rod(r, V(-1, 1.75f, -0.2f), V(1, 1.75f, -0.2f), 0.02f, Steel); foreach (int s in new[] { -1, 1 }) { Rod(r, V(s, 0, -0.2f), V(s, 1.75f, -0.2f), 0.02f, Steel); Rod(r, V(s, 0.02f, -0.42f), V(s, 0.02f, 0), 0.02f, Steel); }
        for (int i = 0; i < 3; i++) { float x = -0.62f + i * 0.62f; Rod(r, V(x, 1.75f, -0.2f), V(x, 1.6f, -0.2f), 0.008f, Dark); Inst(AnnexMeshX.RoundBox(V(0.42f, 0.55f, 0.24f), 0.08f), v, r, V(x, 1.25f, -0.2f)); Inst(AnnexMeshX.RoundBox(V(0.3f, 0.34f, 0.04f), 0.018f), pl, r, V(x, 1.27f, -0.33f)); foreach (int s in new[] { -1, 1 }) { Inst(AnnexMeshX.RoundBox(V(0.13f, 0.18f, 0.2f), 0.05f), v, r, V(x + s * 0.24f, 1.42f, -0.2f), V(0, 0, s * 18)); Inst(AnnexMeshX.RoundBox(V(0.12f, 0.12f, 0.05f), 0.015f), pl, r, V(x + s * 0.08f, 1.03f, -0.33f)); } Inst(AnnexMeshX.RoundBox(V(0.38f, 0.2f, 0.2f), 0.06f), v, r, V(x, 0.88f, -0.2f)); BallHi(r, V(x, 1.87f, -0.2f), 0.13f, v, V(1, 0.85f, 1.15f)); }
    }

    static void FoamNozzle(Node3D r) { var y = C(0.72f, 0.54f, 0.12f, 0.8f); Cyl(r, V(0, -0.05f, 0), 0.05f, 0.1f, Steel, null, 24); Cyl(r, V(0, -0.16f, 0), 0.055f, 0.14f, y, null, 28, 0.035f); Cyl(r, V(0, -0.227f, 0), 0.045f, 0.01f, Dark, null, 24); }

    /// <summary>One head of the laser grid in its cage. Back on z 0, looks to -z.</summary>
    static void Laser(Node3D r)
    {
        Box(r, V(0, 0, -0.04f), V(0.14f, 0.1f, 0.08f), Dark); Cyl(r, V(0, 0, -0.088f), 0.022f, 0.016f, C(0.55f, 0.05f, 0.04f, 0.3f, 0, 0.6f), V(90, 0, 0), 20); for (int i = 0; i < 5; i++) Tube(r, new[] { V(-0.1f + i * 0.05f, 0.09f, -0.005f), V(-0.1f + i * 0.05f, 0.08f, -0.13f), V(-0.1f + i * 0.05f, -0.08f, -0.13f), V(-0.1f + i * 0.05f, -0.09f, -0.005f) }, _ => 0.005f, Steel, 20, 6); foreach (int s in new[] { -1, 1 }) Rod(r, V(-0.1f, s * 0.045f, -0.132f), V(0.1f, s * 0.045f, -0.132f), 0.005f, Steel);
    }

    // ---------------------------------------------------------------- 129

    /// <summary>An incubator case of dishes, 129-01 up: four lit shelves behind glass. 1.2 m wide, 1.8 m tall, faces -z.</summary>
    static void PetriRack(Node3D r)
    {
        var f = C(0.72f, 0.73f, 0.7f, 0.85f); var lit = C(0.85f, 0.95f, 0.9f, 1, 0, 0.7f); Box(r, V(0, 0.2f, 0), V(1.2f, 0.4f, 0.45f), f); Box(r, V(0, 1.76f, 0), V(1.2f, 0.08f, 0.45f), f); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.585f, 1.06f, 0), V(0.03f, 1.32f, 0.45f), f); Box(r, V(0, 1.06f, 0.215f), V(1.14f, 1.32f, 0.02f), C(0.5f, 0.52f, 0.5f, 0.95f)); Box(r, V(0, 1.06f, -0.215f), V(1.14f, 1.32f, 0.01f), Glass(0.09f)); Rod(r, V(0.5f, 0.95f, -0.235f), V(0.5f, 1.2f, -0.235f), 0.01f, Steel);
        var rng = new Random(129); float F() => (float)rng.NextDouble(); var cul = new[] { C(0.82f, 0.8f, 0.68f, 1), C(0.45f, 0.5f, 0.34f, 1), C(0.7f, 0.56f, 0.24f, 1), C(0.33f, 0.32f, 0.3f, 1), C(0.62f, 0.33f, 0.28f, 1), C(0.35f, 0.45f, 0.48f, 1) };
        for (int s = 0; s < 4; s++)
        {
            float y = 0.415f + s * 0.33f; Box(r, V(0, y, 0), V(1.13f, 0.012f, 0.38f), Steel); Box(r, V(0, y + 0.298f, 0.18f), V(1.0f, 0.01f, 0.02f), lit);
            for (int i = 0; i < 4; i++) { var at = V(-0.405f + i * 0.27f, y + 0.07f, 0.02f); var d = Sub(r, "Dish" + (s * 4 + i), at); d.RotationDegrees = V(-62, 0, 0); int k = s * 4 + i; Cyl(d, V(0, 0, 0), 0.085f, 0.014f, C(0.86f, 0.83f, 0.7f, 0.7f), null, 36); Torus(d, V(0, 0.006f, 0), 0.086f, 0.005f, Glass(0.45f)); for (int c = 0; c < 5 + s * 3; c++) { float a = F() * 6.28f, q = Mathf.Sqrt(F()) * 0.066f; Ball(d, V(Mathf.Cos(a) * q, 0.0075f, Mathf.Sin(a) * q), 0.007f + F() * (0.008f + s * 0.004f), cul[(k + c / 5) % 6], V(1, 0.25f + s * 0.12f, 1)); } Box(r, V(at.X, y + 0.022f, -0.12f), V(0.1f, 0.03f, 0.003f), Paper); }
        }
    }

    static void Antifungal(Node3D r) { var w = C(0.85f, 0.86f, 0.82f, 0.8f); Inst(AnnexMeshX.RoundBox(V(0.075f, 0.12f, 0.035f), 0.004f), w, r, V(0, 0.06f, 0)); Box(r, V(0, 0.085f, -0.0178f), V(0.07f, 0.03f, 0.002f), C(0.2f, 0.45f, 0.4f, 0.9f)); Box(r, V(0, 0.045f, -0.0178f), V(0.05f, 0.004f, 0.002f), Dark); Box(r, V(0, 0.032f, -0.0178f), V(0.056f, 0.004f, 0.002f), Dark); }

    /// <summary>A medicine cabinet on a wall, its glass doors open: three shelves (y -0.22, 0.02, 0.26 from its middle). Back on z 0.</summary>
    static void Cabinet129(Node3D r)
    {
        var f = C(0.8f, 0.81f, 0.78f, 0.85f); Box(r, V(0, 0, -0.01f), V(0.8f, 0.76f, 0.02f), f); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.39f, 0, -0.1f), V(0.02f, 0.76f, 0.2f), f); Box(r, V(0, s * 0.37f, -0.1f), V(0.76f, 0.02f, 0.2f), f); var door = Sub(r, "Door" + s, V(s * 0.5f, 0, -0.35f)); door.RotationDegrees = V(0, -s * 32, 0); Box(door, V(0, 0, 0), V(0.006f, 0.7f, 0.32f), Glass(0.2f)); foreach (int e in new[] { -1, 1 }) { Box(door, V(0, 0, e * 0.17f), V(0.016f, 0.74f, 0.022f), f); Box(door, V(0, e * 0.36f, 0), V(0.016f, 0.022f, 0.318f), f); } } foreach (float y in new[] { -0.23f, 0.01f }) Box(r, V(0, y, -0.1f), V(0.76f, 0.01f, 0.18f), Steel); for (int i = 0; i < 5; i++) { Cyl(r, V(-0.3f + i * 0.1f, 0.31f - 0.24f - 0.02f, -0.07f), 0.022f, 0.07f, i % 2 == 0 ? C(0.5f, 0.3f, 0.12f, 0.5f) : f, null, 16); }
    }

    /// <summary>What Stage Five leaves: a mound of flesh and fungus on the floor, slowly rising and falling ("Breathe"). 1.6 m across.</summary>
    static void Sofa(Node3D r)
    {
        var cl = C(0.33f, 0.36f, 0.31f, 1); var cu = C(0.4f, 0.43f, 0.37f, 1); var leg = AnnexKit.Mat("wood.jpg"); var th = C(0.5f, 0.26f, 0.22f, 1);
        Inst(AnnexMeshX.RoundBox(V(1.9f, 0.22f, 0.82f), 0.05f), cl, r, V(0, 0.23f, 0.02f)); Inst(AnnexMeshX.RoundBox(V(1.9f, 0.55f, 0.18f), 0.06f), cl, r, V(0, 0.58f, 0.34f), V(8, 0, 0));
        foreach (int s in new[] { -1, 1 }) { Inst(AnnexMeshX.RoundBox(V(0.18f, 0.5f, 0.84f), 0.07f), cl, r, V(s * 0.9f, 0.37f, 0.02f)); Inst(AnnexMeshX.RoundBox(V(0.79f, 0.16f, 0.66f), 0.06f), cu, r, V(s * 0.4f, 0.4f, -0.05f)); Inst(AnnexMeshX.RoundBox(V(0.77f, 0.4f, 0.16f), 0.07f), cu, r, V(s * 0.4f, 0.64f, 0.2f), V(12, 0, 0)); foreach (int z in new[] { -1, 1 }) Cyl(r, V(s * 0.84f, 0.06f, z * 0.32f), 0.026f, 0.12f, leg, null, 16, 0.02f); }
        Inst(AnnexMeshX.RoundBox(V(0.36f, 0.36f, 0.12f), 0.055f), th, r, V(-0.58f, 0.62f, 0.03f), V(18, -14, 8));
    }

    static Color MoundSkin => C(0.5f, 0.32f, 0.27f, 0.75f).AlbedoColor; static Color MoundTop => C(0.58f, 0.54f, 0.42f, 1).AlbedoColor; static Color MoundVein => C(0.36f, 0.2f, 0.2f, 0.8f).AlbedoColor;
    static System.Collections.Generic.List<(Vector3, Vector3, Color)> MoundLumps(Func<float> F)
    {
        var lumps = new System.Collections.Generic.List<(Vector3, Vector3, Color)>(); for (int i = 0; i < 17; i++) { float a = i * 2.4f, d = 0.2f + F() * 0.42f, q = 0.1f + F() * 0.1f; lumps.Add((V(Mathf.Cos(a) * d, 0.12f + (0.62f - d) * 0.5f, Mathf.Sin(a) * d * 0.9f), V(q * 1.2f, q * 0.8f, q), i % 3 == 0 ? MoundTop : i % 3 == 1 ? MoundSkin : MoundVein)); }
        return lumps;
    }
    internal static void PreloadMound() { var rng = new Random(1295); AnnexModels15.PreloadMound(MoundLumps(() => (float)rng.NextDouble()), MoundSkin, MoundTop); }
    static void Mound(Node3D r)
    {
        var b = Sub(r, "Breathe", V(0, 0, 0)); var fl = C(0.5f, 0.32f, 0.27f, 0.75f); var fu = C(0.58f, 0.54f, 0.42f, 1); var ve = C(0.36f, 0.2f, 0.2f, 0.8f); var cap = C(0.63f, 0.48f, 0.3f, 0.9f); var rng = new Random(1295); float F() => (float)rng.NextDouble();
        var lumps = MoundLumps(F);
        Inst(AnnexModels15.Mass(V(0, 0.17f, 0), V(0.62f, 0.33f, 0.54f), lumps, fl.AlbedoColor, fu.AlbedoColor, 1290, 0.028f, 0.018f), AnnexModels15.MassMat(), b);
        for (int i = 0; i < 12; i++) { float a = i * 0.55f; Tube(b, new[] { V(Mathf.Cos(a) * 0.08f, 0.5f, Mathf.Sin(a) * 0.08f), V(Mathf.Cos(a + 0.14f) * 0.32f, 0.465f, Mathf.Sin(a + 0.14f) * 0.28f), V(Mathf.Cos(a + 0.24f) * 0.52f, 0.33f, Mathf.Sin(a + 0.24f) * 0.45f), V(Mathf.Cos(a + 0.3f) * 0.64f, 0.12f, Mathf.Sin(a + 0.3f) * 0.56f) }, t => 0.015f - 0.009f * t, ve, 18, 7); }
        for (int i = 0; i < 24; i++) { float a = F() * 6.28f, d = 0.15f + F() * 0.6f; var p = V(Mathf.Cos(a) * d, 0.52f - d * 0.52f, Mathf.Sin(a) * d * 0.9f); float h = 0.07f + F() * 0.12f; Tube(b, new[] { p, p + V(0.01f, h * 0.6f, 0), p + V(Mathf.Cos(a) * 0.03f, h, Mathf.Sin(a) * 0.03f) }, _ => 0.006f, fu, 8, 6); Ball(b, p + V(Mathf.Cos(a) * 0.03f, h, Mathf.Sin(a) * 0.03f), 0.016f + F() * 0.012f, cap, V(1, 0.7f, 1)); }
        Inst(AnnexMeshX.Puddle(0.95f, 1299, 34, 0.01f), C(0.3f, 0.27f, 0.2f, 0.95f), r, V(0, 0.002f, 0));
    }

    static void Drip(Node3D r) { Cyl(r, V(0, 0.02f, 0), 0.2f, 0.03f, Dark, null, 5); Rod(r, V(0, 0.03f, 0), V(0, 1.85f, 0), 0.012f, Steel); Tube(r, new[] { V(-0.12f, 1.8f, 0), V(0, 1.86f, 0), V(0.12f, 1.8f, 0) }, _ => 0.006f, Steel, 12, 7); Inst(AnnexMeshX.RoundBox(V(0.11f, 0.19f, 0.035f), 0.015f), Glass(0.55f, new Color(0.85f, 0.86f, 0.7f)), r, V(0.12f, 1.67f, 0)); Tube(r, new[] { V(0.12f, 1.57f, 0), V(0.13f, 1.2f, 0.03f), V(0.05f, 0.9f, 0.1f) }, _ => 0.003f, Paper, 18, 6); }
}
