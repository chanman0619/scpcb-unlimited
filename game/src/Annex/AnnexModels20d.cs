using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-167, 171 and 172. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels20d
{
    /// <summary>Painted steel; Tread is chequer plate, for what's walked on.</summary>
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static StandardMaterial3D Tread(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D WoodC(float r, float g, float b) => AnnexKit.Mat("wood.jpg", new Color(r, g, b));
    static StandardMaterial3D Gold => C(0.55f, 0.39f, 0.14f, 0.5f, 0.45f);

    public static bool Make(string name, Node3D r)
    {
        if (name.StartsWith("line167_") && float.TryParse(name[8..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float len)) { Line167(r, len); return true; }
        if (AnnexModels20e.Make(name, r)) return true;
        switch (name)
        {
            case "hold167": HoldPaint(r); return true;
            case "leaf167": Leaf(r); return true;
            case "shelf167": Shelf(r); return true;
            case "twine167": Twine(r); return true;
            case "paint167": Paint(r); return true;
            case "idol167": Idol(r); return true;
            case "chest167": Chest(r); return true;
            case "key167": On(r, "", n => { Torus(n, V(0, 0.006f, 0), 0.014f, 0.0035f, Brass); RBox(n, V(0, 0.006f, 0.036f), V(0.006f, 0.005f, 0.046f), 0.001f, Brass); foreach (float z in new[] { 0.048f, 0.056f }) Box(n, V(0.007f, 0.006f, z), V(0.01f, 0.004f, 0.004f), Brass); }); return true;
            case "tank171": Tank(r); return true;
            case "foam171": Foam(r); return true;
            case "porpoise171": Porpoise(r); return true;
            case "gull171": Gull(r); return true;
            case "dog171": Dog(r); return true;
            case "pump171": Pump(r); return true;
            case "drafting172": Drafting(r); return true;
            case "bench172": Bench(r); return true;
            case "crate172": Crate(r); return true;
            case "modcab172": Cabinet(r); return true;
            case "gears172": Broken(r); return true;
            case "mod172engineer": Module(r, 0, C(0.16f, 0.24f, 0.33f)); return true;
            case "mod172medic": Module(r, 1, C(0.7f, 0.68f, 0.62f)); return true;
            case "mod172soldier": Module(r, 2, C(0.38f, 0.07f, 0.06f)); return true;
            case "mod172caretaker": Module(r, 3, C(0.2f, 0.27f, 0.14f)); return true;
            case "mod172king": Module(r, 4, C(0.3f, 0.12f, 0.33f)); return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- 167

    public static StandardMaterial3D Plastic => AnnexModels20e.Plastic;
    /// <summary>The metal door, hinged at x 0, reaching to +x 1.46. "Lock" is the padlock.</summary>
    static void Leaf(Node3D r)
    {
        On(r, "", n => { RBox(n, V(0.73f, 1.21f, 0), V(1.45f, 2.4f, 0.06f), 0.006f, Metal(0.62f)); foreach (float y in new[] { 0.45f, 1.95f }) RBox(n, V(0.73f, y, -0.04f), V(1.3f, 0.1f, 0.025f), 0.004f, Metal(0.45f)); for (int i = 0; i < 2; i++) for (int k = 0; k < 5; k++) BoltZ(n, V(0.18f + k * 0.275f, 0.45f + i * 1.5f, -0.055f), 0.013f, Steel); foreach (float y in new[] { 0.35f, 1.2f, 2.05f }) Cyl(n, V(0.0f, y, -0.035f), 0.022f, 0.16f, Steel, null, 16); RBox(n, V(1.3f, 1.12f, -0.05f), V(0.16f, 0.06f, 0.04f), 0.006f, Steel); Torus(n, V(1.33f, 1.12f, -0.08f), 0.028f, 0.007f, Steel, V(0, 0, 90)); });
        On(Sub(r, "Lock", default), "", n => { RBox(n, V(1.33f, 1.03f, -0.085f), V(0.075f, 0.075f, 0.028f), 0.007f, Brass); Tube(n, new[] { V(1.31f, 1.066f, -0.085f), V(1.31f, 1.105f, -0.085f), V(1.33f, 1.125f, -0.085f), V(1.35f, 1.105f, -0.085f), V(1.35f, 1.066f, -0.085f) }, _ => 0.0055f, Steel, 16, 10); Cyl(n, V(1.33f, 1.02f, -0.1f), 0.007f, 0.004f, Dark, V(90, 0, 0), 10); });
    }
    static void Shelf(Node3D r) => On(r, "", n =>
    {
        foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.58f, 0.55f, -0.17f), V(0.03f, 1.1f, 0.34f), Metal(0.5f)); } foreach (float y in new[] { 0.12f, 0.5f, 0.88f }) Box(n, V(0, y, -0.17f), V(1.13f, 0.025f, 0.34f), Metal(0.65f)); Box(n, V(0, 0.55f, -0.006f), V(1.13f, 1.08f, 0.01f), Metal(0.45f));
        for (int i = 0; i < 4; i++) { var c = V(-0.42f + i * 0.27f, 0.5125f, -0.17f); Cyl(n, c + V(0, 0.075f, 0), 0.062f, 0.15f, Metal(0.75f), null, 24); Cyl(n, c + V(0, 0.151f, 0), 0.057f, 0.004f, i % 2 == 0 ? C(0.5f, 0.05f, 0.04f) : Dark, null, 24); } for (int i = 0; i < 3; i++) BallHi(n, V(-0.36f + i * 0.2f, 0.133f + 0.075f, -0.17f), 0.075f, C(0.62f, 0.5f, 0.32f, 1f)); RBox(n, V(0.35f, 0.2f, -0.17f), V(0.26f, 0.13f, 0.24f), 0.006f, C(0.45f, 0.36f, 0.24f, 1f));
    });
    static void Twine(Node3D r) => On(r, "", n =>
    {
        var j = C(0.64f, 0.52f, 0.33f, 1f); var j2 = C(0.55f, 0.44f, 0.27f, 1f); BallHi(n, V(0, 0.052f, 0), 0.049f, j2); var g = new Random(3); for (int i = 0; i < 34; i++) { var a = V((float)g.NextDouble() * 180, (float)g.NextDouble() * 180, (float)g.NextDouble() * 180); Torus(n, V(0, 0.052f, 0), 0.0485f, 0.0026f, i % 3 == 0 ? j2 : j, a); } Tube(n, new[] { V(0.04f, 0.03f, 0.03f), V(0.075f, 0.006f, 0.04f), V(0.11f, 0.004f, 0.0f), V(0.1f, 0.004f, -0.05f) }, _ => 0.002f, j, 18, 6, true);
    });
    static void Paint(Node3D r) => On(r, "", n =>
    {
        Cyl(n, V(0, 0.055f, 0), 0.047f, 0.11f, Metal(0.8f), null, 32); foreach (float y in new[] { 0.004f, 0.108f }) Torus(n, V(0, y, 0), 0.047f, 0.003f, Steel); Cyl(n, V(0, 0.105f, 0), 0.043f, 0.004f, C(0.55f, 0.04f, 0.03f, 0.5f), null, 28); Cyl(n, V(0, 0.055f, 0), 0.0475f, 0.06f, C(0.75f, 0.73f, 0.66f), null, 32); BallHi(n, V(0, 0.055f, -0.047f), 0.017f, C(0.6f, 0.05f, 0.04f, 0.7f), V(1, 1, 0.1f)); Tube(n, new[] { V(0.035f, 0.108f, -0.032f), V(0.038f, 0.08f, -0.034f), V(0.037f, 0.055f, -0.033f) }, _ => 0.005f, C(0.55f, 0.04f, 0.03f, 0.5f), 10, 8, true);
        Rod(n, V(0.01f, 0.1f, 0.01f), V(-0.045f, 0.21f, 0.04f), 0.006f, Wood); Rod(n, V(0.014f, 0.092f, 0.008f), V(0.006f, 0.108f, 0.012f), 0.008f, C(0.5f, 0.05f, 0.04f));
    });
    /// <summary>In the hands: a flat brush in the right, wet to the ferrule, and the tin in the left.</summary>
    static void HoldPaint(Node3D r)
    {
        var red = C(0.56f, 0.04f, 0.03f, 0.35f); On(r, "", n =>
        {
            Tube(n, new[] { V(0.16f, -0.065f, 0.03f), V(0.16f, -0.02f, 0.012f), V(0.16f, 0.03f, -0.006f), V(0.16f, 0.075f, -0.026f) }, t => 0.0065f + 0.0045f * Mathf.Sin(t * 2.6f), Wood, 16, 14, true); RBox(n, V(0.16f, 0.092f, -0.035f), V(0.044f, 0.036f, 0.014f), 0.003f, Steel, V(-24, 0, 0)); foreach (float y in new[] { 0.082f, 0.1f }) RBox(n, V(0.16f, y, -0.0305f - (y - 0.082f) * 0.45f), V(0.046f, 0.003f, 0.016f), 0.001f, Metal(0.6f), V(-24, 0, 0));
            for (int i = 0; i < 9; i++) for (int k = 0; k < 3; k++) Rod(n, V(0.142f + i * 0.0045f, 0.106f, -0.036f - k * 0.004f), V(0.1435f + i * 0.0041f, 0.158f - 0.004f * Mathf.Abs(i - 4) * 0.5f, -0.063f - k * 0.0025f), 0.0028f, i % 3 == 1 && k == 1 ? C(0.4f, 0.03f, 0.03f, 0.5f) : red); BallHi(n, V(0.156f, 0.156f, -0.066f), 0.009f, red, V(1.6f, 0.8f, 0.8f));
        });
        var t2 = Sub(r, "", V(-0.17f, -0.05f, -0.02f)); t2.RotationDegrees = V(0, 180, 0); On(t2, "", n =>
        {
            Cyl(n, V(0, 0.055f, 0), 0.047f, 0.11f, Metal(0.8f), null, 36); Torus(n, V(0, 0.004f, 0), 0.047f, 0.003f, Steel); Torus(n, V(0, 0.11f, 0), 0.0455f, 0.0035f, Steel); Cyl(n, V(0, 0.1115f, 0), 0.042f, 0.003f, red, null, 32); Cyl(n, V(0, 0.055f, 0), 0.0475f, 0.06f, C(0.75f, 0.73f, 0.66f), null, 36); BallHi(n, V(0, 0.055f, -0.047f), 0.017f, red, V(1, 1, 0.1f)); foreach (float a in new[] { -0.5f, 0.35f, 1.1f }) Tube(n, new[] { V(Mathf.Sin(a) * 0.045f, 0.113f, -Mathf.Cos(a) * 0.045f), V(Mathf.Sin(a) * 0.0495f, 0.1f, -Mathf.Cos(a) * 0.0495f), V(Mathf.Sin(a) * 0.0485f, 0.085f - 0.03f * Mathf.Abs(a), -Mathf.Cos(a) * 0.0485f) }, _ => 0.0045f, red, 10, 8, true);
        });
    }
    /// <summary>A length of it, tied across a way: along x, its middle at 0, a knot and a turn round a nail at each end.</summary>
    static void Line167(Node3D r, float len) => On(r, "", n => { var j = C(0.62f, 0.5f, 0.31f, 1f); var p = new List<Vector3>(); for (int i = 0; i <= 12; i++) { float t = i / 12f * 2 - 1; p.Add(V(t * len / 2, -0.012f * (1 - t * t), 0)); } Tube(n, p, _ => 0.0032f, j, 30, 8, true); foreach (int s in new[] { -1, 1 }) { Rod(n, V(s * (len / 2 - 0.022f), 0, 0), V(s * (len / 2 + 0.01f), 0, 0), 0.003f, Steel); BallHi(n, V(s * (len / 2 - 0.024f), 0, 0), 0.0075f, j); Tube(n, new[] { V(s * (len / 2 - 0.024f), 0, 0), V(s * (len / 2 - 0.03f), -0.02f, 0.006f), V(s * (len / 2 - 0.022f), -0.045f, 0.002f) }, _ => 0.0026f, j, 8, 6, true); } });
    static void Idol(Node3D r) => On(r, "", n =>
    {
        var c = C(0.52f, 0.33f, 0.21f, 1f); var d = C(0.36f, 0.22f, 0.14f, 1f); Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.034f, 0), new Vector2(0.036f, 0.01f), new Vector2(0.022f, 0.045f), new Vector2(0.026f, 0.075f), new Vector2(0.03f, 0.095f), new Vector2(0.012f, 0.112f), new Vector2(0.011f, 0.12f), new Vector2(0, 0.12f) }, 28), c, n); BallHi(n, V(0, 0.136f, 0), 0.021f, c, V(0.9f, 1.1f, 0.9f)); Cyl(n, V(0, 0.157f, 0), 0.021f, 0.012f, d, null, 20); Cyl(n, V(0, 0.166f, 0), 0.015f, 0.01f, d, null, 20);
        foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(s * 0.027f, 0.093f, 0), V(s * 0.036f, 0.07f, -0.012f), V(s * 0.012f, 0.066f, -0.029f) }, _ => 0.007f, c, 14, 10, true); BallHi(n, V(s * 0.0075f, 0.139f, -0.0175f), 0.0042f, d, V(1.2f, 0.7f, 0.5f)); } Tube(n, new[] { V(0, 0.142f, -0.019f), V(0, 0.132f, -0.0215f) }, _ => 0.003f, c, 6, 8, true); for (int i = 0; i < 9; i++) { float a = i * Mathf.Tau / 9; Box(n, V(Mathf.Sin(a) * 0.029f, 0.026f, Mathf.Cos(a) * 0.029f), V(0.003f, 0.022f, 0.003f), d, V(0, Mathf.RadToDeg(a), 0)); }
    });
    /// <summary>A sea chest, 0.86 by 0.5, 0.56 high; "Lid" hinged at the back (z 0.24, y 0.36).</summary>
    static void Chest(Node3D r)
    {
        var w = WoodC(0.42f, 0.3f, 0.2f); var iron = C(0.13f, 0.12f, 0.12f, 0.85f);
        On(r, "", n => { foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.415f, 0.185f, 0), V(0.03f, 0.35f, 0.5f), w); Box(n, V(0, 0.185f, s * 0.235f), V(0.8f, 0.35f, 0.03f), w); } Box(n, V(0, 0.02f, 0), V(0.8f, 0.03f, 0.44f), w); Box(n, V(0, 0.09f, 0), V(0.79f, 0.02f, 0.435f), C(0.25f, 0.06f, 0.06f, 1f)); foreach (float x in new[] { -0.27f, 0.27f }) { Box(n, V(x, 0.185f, -0.2535f), V(0.05f, 0.36f, 0.006f), iron); for (int i = 0; i < 3; i++) BoltZ(n, V(x, 0.07f + i * 0.115f, -0.2585f), 0.009f, iron); } foreach (int s in new[] { -1, 1 }) Torus(n, V(s * 0.436f, 0.22f, 0), 0.05f, 0.008f, iron, V(0, 0, 90)); RBox(n, V(0, 0.3f, -0.256f), V(0.1f, 0.12f, 0.012f), 0.004f, iron); });
        // the coins: a heap, and the ones on top of it that can be told apart
        var hp = Sub(r, "Heap", default); On(hp, "", n =>
        {
            var g = new Random(1521); var sil = new[] { C(0.3f, 0.29f, 0.27f, 0.5f, 0.55f), C(0.2f, 0.19f, 0.17f, 0.6f, 0.45f), C(0.42f, 0.4f, 0.35f, 0.42f, 0.6f), C(0.5f, 0.37f, 0.14f, 0.45f, 0.55f) }; Inst(new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 32, Rings = 14 }, C(0.14f, 0.13f, 0.115f, 0.85f, 0.2f), n, V(0, 0.235f, 0)).Scale = V(0.77f, 0.11f, 0.43f);
            for (int i = 0; i < 190; i++) { float a = (float)g.NextDouble() * Mathf.Tau, q = Mathf.Sqrt((float)g.NextDouble()) * 0.97f; float x = Mathf.Cos(a) * q, z = Mathf.Sin(a) * q; Cyl(n, V(x * 0.37f, 0.237f + 0.055f * Mathf.Sqrt(1 - q * q) + (float)g.NextDouble() * 0.006f, z * 0.2f), 0.0145f + (float)g.NextDouble() * 0.004f, 0.0028f, sil[g.Next(20) == 0 ? 3 : g.Next(3)], V(x * -20 + g.Next(-34, 34), g.Next(360), z * 20 + g.Next(-34, 34)), 14); }
            // a cup, half under, and a chain
            var gd = C(0.55f, 0.4f, 0.14f, 0.4f, 0.6f); Inst(Lathe(new[] { new Vector2(0, 0.012f), new Vector2(0.03f, 0.02f), new Vector2(0.038f, 0.05f), new Vector2(0.041f, 0.085f), new Vector2(0.038f, 0.085f), new Vector2(0.034f, 0.05f), new Vector2(0.026f, 0.026f), new Vector2(0, 0.02f) }, 28), gd, n, V(0.2f, 0.275f, 0.05f), V(20, 0, -58)); var ch = new List<Vector3>(); for (int i = 0; i <= 26; i++) { float t = i / 26f; ch.Add(V(-0.3f + 0.34f * t, 0.293f + 0.012f * Mathf.Sin(t * 5), -0.1f + 0.09f * Mathf.Sin(t * 6.5f))); } for (int i = 0; i < 26; i++) Torus(n, (ch[i] + ch[i + 1]) / 2, 0.0075f, 0.0016f, gd, V(i % 2 * 80, 40, 20));
        });
        var l = Sub(r, "Lid", V(0, 0.362f, 0.24f)); On(l, "", n => { var pts = new List<Vector3>(); for (int i = 0; i <= 8; i++) { float a = Mathf.Pi * i / 8; pts.Add(V(0, Mathf.Sin(a) * 0.19f, -0.245f - Mathf.Cos(a) * 0.245f)); } for (int i = 0; i < 8; i++) { var a = pts[i]; var b = pts[i + 1]; var mid = (a + b) / 2; var d = b - a; Box(n, mid, V(0.86f, 0.022f, d.Length() + 0.012f), w, V(-Mathf.RadToDeg(Mathf.Atan2(d.Y, d.Z)), 0, 0)); foreach (float x in new[] { -0.27f, 0.27f }) Box(n, mid + V(x, 0, 0) + V(0, d.Z, -d.Y).Normalized() * 0.0135f, V(0.05f, 0.006f, d.Length() + 0.012f), iron, V(-Mathf.RadToDeg(Mathf.Atan2(d.Y, d.Z)), 0, 0)); } foreach (int s in new[] { -1, 1 }) Inst(new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 0.02f, RadialSegments = 28 }, w, n, V(s * 0.415f, 0.0f, -0.245f), V(0, 0, 90)); });
    }

    // ---------------------------------------------------------------- 171

    /// <summary>The tank, inner 5.2 by 4.0, walls 0.88 high, steps in front of it (z -2) and down inside.</summary>
    static void Tank(Node3D r) => On(r, "", n =>
    {
        var m = Metal(0.62f); var liner = C(0.16f, 0.3f, 0.33f, 0.8f); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 2.66f, 0.44f, 0), V(0.12f, 0.88f, 4.24f), m); Box(n, V(0, 0.44f, s * 2.06f), V(5.2f, 0.88f, 0.12f), m); RBox(n, V(s * 2.66f, 0.895f, 0), V(0.18f, 0.03f, 4.3f), 0.006f, Dark); RBox(n, V(0, 0.895f, s * 2.06f), V(5.14f, 0.03f, 0.18f), 0.006f, Dark); for (int i = 0; i < 6; i++) { Box(n, V(s * 2.74f, 0.43f, -1.8f + i * 0.72f), V(0.04f, 0.84f, 0.07f), Metal(0.45f)); } }
        for (int i = 0; i < 8; i++) if (i is not (3 or 4)) Box(n, V(-2.45f + i * 0.7f, 0.43f, -2.14f), V(0.07f, 0.84f, 0.04f), Metal(0.45f)); Box(n, V(0, 0.02f, 0), V(5.2f, 0.04f, 4f), liner); for (int i = 0; i < 4; i++) { Box(n, V(0, 0.11f + i * 0.22f, -3.09f + i * 0.28f), V(1.3f, 0.22f, 0.279f), Tread(0.9f)); Box(n, V(0, 0.2215f + i * 0.22f, -3.21f + i * 0.28f), V(1.3f, 0.004f, 0.03f), C(0.7f, 0.56f, 0.08f)); if (i < 3) Box(n, V(0, 0.33f - i * 0.11f + 0.0f, -1.86f + i * 0.28f), V(1.3f, 0.66f - i * 0.22f, 0.279f), liner); }
        foreach (int s in new[] { -1, 1 }) { Rod(n, V(s * 0.68f, 0, -3.2f), V(s * 0.68f, 0.95f, -3.2f), 0.02f, Steel); Rod(n, V(s * 0.68f, 0.9f, -2.2f), V(s * 0.68f, 1.8f, -2.2f), 0.02f, Steel); Rod(n, V(s * 0.68f, 0.95f, -3.2f), V(s * 0.68f, 1.8f, -2.2f), 0.02f, Steel); }
    });
    static ArrayMesh? _foam;
    /// <summary>The foam over it: a lumpy sheet, bubbles in it, spilling over the rim in places. "Sheet" breathes (shader).</summary>
    static void Foam(Node3D r)
    {
        if (_foam == null)
        {
            // heaped the way froth heaps: big round billows, smaller ones on them, and creases in between (its own shade kept in uv.x)
            const int NX = 232, NZ = 180; var g0 = new Random(171); float F() => (float)g0.NextDouble(); var h = new float[(NX + 1) * (NZ + 1)]; var crease = new float[h.Length]; var big = new FastNoiseLite { Frequency = 0.45f, Seed = 8 }; float Px(int i) => -2.79f + 5.58f * i / NX; float Pz(int j) => -2.19f + 4.38f * j / NZ;
            void Heap(int count, float r0, float r1, float flat, float deep) { var top = new float[h.Length]; for (int c = 0; c < count; c++) { float cx = -2.79f + 5.58f * F(), cz = -2.19f + 4.38f * F(), q = r0 + (r1 - r0) * F() * F(), up = 0.35f * q * F(); int i0 = Mathf.Max(0, (int)((cx - q + 2.79f) / 5.58f * NX)), i1 = Mathf.Min(NX, (int)((cx + q + 2.79f) / 5.58f * NX) + 1), j0 = Mathf.Max(0, (int)((cz - q + 2.19f) / 4.38f * NZ)), j1 = Mathf.Min(NZ, (int)((cz + q + 2.19f) / 4.38f * NZ) + 1); for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float d = new Vector2(Px(i) - cx, Pz(j) - cz).LengthSquared() / (q * q); if (d < 1) top[j * (NX + 1) + i] = Mathf.Max(top[j * (NX + 1) + i], (Mathf.Sqrt(1 - d) * q + up) * flat); } } for (int k = 0; k < h.Length; k++) { h[k] += top[k]; crease[k] += deep * (1 - Mathf.Clamp(top[k] / (r1 * flat * 0.62f), 0, 1)); } }
            Heap(190, 0.24f, 0.52f, 0.5f, 0.55f); Heap(1500, 0.07f, 0.17f, 0.42f, 0.4f); Heap(9000, 0.024f, 0.06f, 0.36f, 0.25f);
            for (int j = 0; j <= NZ; j++) for (int i = 0; i <= NX; i++) { float x = Px(i), z = Pz(j), e = Mathf.Clamp(Mathf.Min(2.79f - Mathf.Abs(x), 2.19f - Mathf.Abs(z)) / 0.34f, 0, 1); int k = j * (NX + 1) + i; float q = 0.87f + h[k] * 0.8f + 0.05f * big.GetNoise2D(x, z); h[k] = (q > 1.0f ? q : 1.0f - (1.0f - q) * 0.45f); foreach (var (hx, hz) in new[] { (-2.0f, 1.25f), (1.85f, 1.1f), (-0.35f, 1.45f), (2.1f, -0.75f) }) h[k] += 0.13f * Mathf.Exp(-new Vector2(x - hx, z - hz).LengthSquared() / 0.07f) ; h[k] = Mathf.Lerp(e <= 0 ? 0.86f : 0.95f + 0.02f * big.GetNoise2D(x * 9, z * 9), h[k], Mathf.Pow(1 - Mathf.Pow(1 - e, 2.6f), 0.7f)); }   // (it bulges out over the rim and turns under)
            var v = new Vector3[h.Length]; var nr = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var ix = new List<int>(); float At(int i, int j) => h[Mathf.Clamp(j, 0, NZ) * (NX + 1) + Mathf.Clamp(i, 0, NX)];
            for (int j = 0; j <= NZ; j++) for (int i = 0; i <= NX; i++) { int k = j * (NX + 1) + i; v[k] = V(Px(i), h[k], Pz(j)); nr[k] = V(At(i - 1, j) - At(i + 1, j), 2 * 5.58f / NX, At(i, j - 1) - At(i, j + 1)).Normalized(); uv[k] = new Vector2(Mathf.Clamp(crease[k], 0, 1), 0); }
            for (int j = 0; j < NZ; j++) for (int i = 0; i < NX; i++) { int o = j * (NX + 1) + i; ix.AddRange(new[] { o, o + 1, o + NX + 1, o + 1, o + NX + 2, o + NX + 1 }); } _foam = AnnexMesh.Keep(v, nr, uv, ix.ToArray()); _foamH = h;
        }
        // the skin of it: packed bubbles in three sizes, each a little dome with a dark ring where it meets the next, grey-pink down in the creases
        const string Skin = "float h(vec2 q){return fract(sin(dot(q,vec2(12.9,78.2)))*43758.5);} vec4 vor(vec2 q){ vec2 c=floor(q), f=fract(q); float a=9.0,b2=9.0; vec2 to=vec2(0.0); for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){ vec2 o=vec2(float(x),float(y)); vec2 w=o+0.12+0.76*vec2(h(c+o),h(c+o+31.7))-f; float d=dot(w,w); if(d<a){b2=a;a=d;to=w;}else if(d<b2)b2=d; } return vec4(to,sqrt(a),sqrt(b2)-sqrt(a)); } ";
        var sh = new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; render_mode cull_disabled; varying vec3 p; varying vec3 on; void vertex(){ p=VERTEX; on=NORMAL; VERTEX.y+=0.016*sin(TIME*0.7+VERTEX.x*1.3+VERTEX.z*0.9)+0.007*sin(TIME*1.9+VERTEX.z*4.0); } " + Skin + "void fragment(){ vec2 q=p.xz+on.xz*0.05; float cr=UV.x; vec4 v1=vor(q*30.0), v2=vor(q*74.0+7.0), v3=vor(q*170.0); float far=smoothstep(1.2,4.5,-VERTEX.z); float big=step(0.86,h(floor(q*3.1)+5.0)); float e1=smoothstep(0.0,0.22,v1.w), e2=smoothstep(0.0,0.25,v2.w), e3=smoothstep(0.0,0.35,v3.w); float cell=mix(e2*0.6+e3*0.4,e1*0.75+e3*0.25,big*0.8); vec2 dome=mix(v2.xy*0.75+v3.xy*0.35,v1.xy*0.95+v3.xy*0.2,big*0.8); vec3 c=mix(vec3(0.655,0.65,0.62),vec3(0.80,0.80,0.765),mix(cell,0.8,far*0.75)); c=mix(c,vec3(0.50,0.41,0.385),cr*0.7); vec3 n=normalize(on+vec3(-dome.x,0.0,-dome.y)*0.7*(1.0-far*0.85)); NORMAL=normalize((VIEW_MATRIX*MODEL_MATRIX*vec4(n,0.0)).xyz); if(!FRONT_FACING)NORMAL=-NORMAL; ALBEDO=c; AO=1.0-cr*0.55; AO_LIGHT_AFFECT=0.7; ROUGHNESS=mix(0.62,0.34,cell*big); SPECULAR=0.35; }" } };
        var s = Inst(_foam, sh, r); s.Name = "Sheet"; s.SetMeta(Sn.Of("no_merge"), true); s.CustomAabb = new Aabb(V(-2.8f, 0.4f, -2.2f), V(5.6f, 1.2f, 4.4f));
        float Top(float x, float z) => _foamH![Mathf.Clamp((int)((z + 2.19f) / 4.38f * 180), 0, 180) * 233 + Mathf.Clamp((int)((x + 2.79f) / 5.58f * 232), 0, 232)];
        // single bubbles, clear, in twos and threes where they've not yet burst
        var film = new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; render_mode blend_mix, depth_draw_opaque, specular_schlick_ggx; void fragment(){ float f=pow(1.0-clamp(dot(NORMAL,VIEW),0.0,1.0),2.2); ALBEDO=mix(vec3(0.75,0.78,0.78),0.55+0.25*cos(vec3(0.0,2.1,4.2)+f*9.0),0.35); ALPHA=0.05+0.6*f; ROUGHNESS=0.08; SPECULAR=0.7; }" } }; var bub = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 20, Rings = 10 }, InstanceCount = 340 }; var gb = new Random(17); float cxx = 0, czz = 0; for (int i = 0; i < 340; i++) { if (i % 5 == 0) { cxx = -2.45f + 4.9f * (float)gb.NextDouble(); czz = -1.85f + 3.7f * (float)gb.NextDouble(); } float q = 0.012f + 0.043f * Mathf.Pow((float)gb.NextDouble(), 2.4f), x = cxx + ((float)gb.NextDouble() - 0.5f) * 0.14f, z = czz + ((float)gb.NextDouble() - 0.5f) * 0.14f; bub.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(V(q, q * 0.92f, q)), V(x, Top(x, z) + q * 0.3f, z))); }
        var bn = new MultiMeshInstance3D { Multimesh = bub, MaterialOverride = film, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; bn.SetMeta(Sn.Of("no_merge"), true); r.AddChild(bn);
        // over the rim: heaps of it sagging down the outside, with a few drops gone on ahead
        var rim = new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; varying vec3 p; varying vec3 on; void vertex(){ p=(MODEL_MATRIX*INSTANCE_MATRIX_X).xyz; on=NORMAL; }".Replace("(MODEL_MATRIX*INSTANCE_MATRIX_X).xyz", "(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz") + Skin + "void fragment(){ vec3 w=abs(normalize(on)); vec2 q=w.y>w.x&&w.y>w.z?p.xz:(w.x>w.z?p.zy:p.xy); vec4 v2=vor(q*74.0+7.0), v3=vor(q*170.0); float e=smoothstep(0.0,0.25,v2.w)*0.6+smoothstep(0.0,0.35,v3.w)*0.4; ALBEDO=mix(vec3(0.655,0.65,0.62),vec3(0.78,0.78,0.745),mix(e,0.8,0.75*smoothstep(1.2,4.5,-VERTEX.z))); ROUGHNESS=0.6; SPECULAR=0.3; }" } }; var lob = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 18, Rings = 9 } }; var at = new List<Transform3D>(); var gr = new Random(171); float R() => (float)gr.NextDouble();
        for (int c = 0; c < 46; c++) { int side = gr.Next(4); float a = R() * 2 - 1; if (side == 3 && Mathf.Abs(a) < 0.45f) continue; float run = 0.05f + 0.3f * R() * R() * R(); int m = 26 + (int)(run * 190); float wide = 0.05f + 0.13f * R(); for (int i = 0; i < m; i++) { float u = i / (float)m, along = (R() - 0.5f) * 2 * wide * (1 - 0.75f * u), q = (0.014f + 0.032f * R() * R()) * (1 - 0.35f * u), y = 0.93f - run * u + (R() - 0.5f) * 0.02f, o = (u < 0.2f ? 0.02f + u * 0.3f : 0.075f) + R() * 0.02f; var p = side switch { 0 => V(-2.69f - o, y, a * 1.85f + along), 1 => V(2.69f + o, y, a * 1.85f + along), 2 => V(a * 2.45f + along, y, 2.09f + o), _ => V(a * 2.45f + along, y, -2.09f - o) }; at.Add(new Transform3D(Basis.Identity.Scaled(V(q, q * 0.85f, q)), p)); } }
        for (int i = 0; i < 2600; i++) { int side = i % 4; float a = R() * 2 - 1, q = 0.012f + 0.026f * R() * R(); var p = side switch { 0 => V(-2.76f - 0.05f * R(), 0.87f + 0.05f * R(), a * 2.02f), 1 => V(2.76f + 0.05f * R(), 0.87f + 0.05f * R(), a * 2.02f), 2 => V(a * 2.62f, 0.87f + 0.05f * R(), 2.16f + 0.05f * R()), _ => V(a * 2.62f, 0.87f + 0.05f * R(), -2.16f - 0.05f * R()) }; if (side == 3 && Mathf.Abs(a) < 0.24f) p.Y = 0.885f; at.Add(new Transform3D(Basis.Identity.Scaled(V(q, q * 0.8f, q)), p)); }
        lob.InstanceCount = at.Count; for (int i = 0; i < at.Count; i++) lob.SetInstanceTransform(i, at[i]); var ln = new MultiMeshInstance3D { Multimesh = lob, MaterialOverride = rim }; ln.SetMeta(Sn.Of("no_merge"), true); r.AddChild(ln);
    }
    static float[]? _foamH;
    /// <summary>The back and head of it, above the foam (y 0).</summary>
    static void Porpoise(Node3D r) => On(r, "", n =>
    {
        var c = C(0.27f, 0.31f, 0.35f, 0.35f); Tube(n, new[] { V(0, -0.2f, 0.62f), V(0, 0.03f, 0.35f), V(0, 0.1f, 0), V(0, 0.09f, -0.32f), V(0, 0.05f, -0.5f), V(0, 0.02f, -0.63f) }, t => t < 0.6f ? Mathf.Lerp(0.06f, 0.17f, t / 0.6f) : Mathf.Lerp(0.17f, 0.045f, (t - 0.6f) / 0.4f), c, 34, 28, true); Inst(new PrismMesh { Size = V(0.2f, 0.17f, 0.025f), LeftToRight = 0.85f }, c, n, V(0, 0.29f, 0.05f), V(0, 90, 0)); foreach (int s in new[] { -1, 1 }) { BallHi(n, V(s * 0.115f, 0.08f, -0.42f), 0.012f, C(0.03f, 0.03f, 0.03f, 0.2f)); Tube(n, new[] { V(s * 0.05f, 0.012f, -0.67f), V(s * 0.09f, 0.02f, -0.55f), V(s * 0.115f, 0.045f, -0.47f) }, _ => 0.004f, Dark, 10, 6, true); } Cyl(n, V(0, 0.243f, -0.28f), 0.014f, 0.004f, Dark, V(-6, 0, 0), 14); var g = new Random(2); for (int i = 0; i < 26; i++) { float a = ((float)g.NextDouble() - 0.5f) * 1.6f, z = -0.4f + (float)g.NextDouble() * 0.6f; float q = 0.165f; Ball(n, V(Mathf.Sin(a) * q, 0.095f + Mathf.Cos(a) * q * 0.98f, z), 0.006f, C(0.8f, 0.8f, 0.76f)); }
    });
    static void Gull(Node3D r) => On(r, "", n =>
    {
        var w = C(0.82f, 0.82f, 0.8f, 0.95f); var g = C(0.45f, 0.48f, 0.52f, 0.95f); BallHi(n, V(0, 0.075f, 0), 0.075f, w, V(0.85f, 0.85f, 1.7f)); foreach (int s in new[] { -1, 1 }) { BallHi(n, V(s * 0.05f, 0.09f, 0.03f), 0.07f, g, V(0.4f, 0.7f, 1.9f)); Inst(new PrismMesh { Size = V(0.03f, 0.1f, 0.012f) }, Dark, n, V(s * 0.03f, 0.1f, 0.19f), V(90, 0, 0)); BallHi(n, V(s * 0.024f, 0.212f, -0.115f), 0.005f, C(0.05f, 0.04f, 0.02f, 0.2f)); } Tube(n, new[] { V(0, 0.09f, -0.08f), V(0, 0.15f, -0.11f), V(0, 0.2f, -0.105f) }, t => Mathf.Lerp(0.045f, 0.03f, t), w, 14, 16, true); BallHi(n, V(0, 0.207f, -0.105f), 0.034f, w, V(0.9f, 0.95f, 1.1f)); Tube(n, new[] { V(0, 0.203f, -0.135f), V(0, 0.2f, -0.17f), V(0, 0.192f, -0.185f) }, t => Mathf.Lerp(0.01f, 0.004f, t), C(0.75f, 0.52f, 0.08f, 0.6f), 10, 10, true);
    });
    /// <summary>A dog's head and shoulders, resting (y 0 is the foam).</summary>
    static void Dog(Node3D r) => On(r, "", n =>
    {
        var c = C(0.42f, 0.28f, 0.15f, 1f); var d = C(0.25f, 0.16f, 0.09f, 1f); Tube(n, new[] { V(0, -0.1f, 0.42f), V(0, 0.03f, 0.25f), V(0, 0.1f, 0.06f), V(0, 0.14f, -0.05f) }, t => Mathf.Lerp(0.16f, 0.085f, t), c, 22, 20, true); BallHi(n, V(0, 0.17f, -0.09f), 0.09f, c, V(0.95f, 0.85f, 1.05f)); Tube(n, new[] { V(0, 0.155f, -0.14f), V(0, 0.135f, -0.22f), V(0, 0.13f, -0.265f) }, t => Mathf.Lerp(0.055f, 0.036f, t), c, 14, 16, true); BallHi(n, V(0, 0.147f, -0.297f), 0.016f, Dark, V(1.2f, 0.85f, 0.8f)); foreach (int s in new[] { -1, 1 }) { BallHi(n, V(s * 0.083f, 0.16f, -0.06f), 0.05f, d, V(0.35f, 1.15f, 0.75f)); Tube(n, new[] { V(s * 0.03f, 0.195f, -0.165f), V(s * 0.042f, 0.19f, -0.161f), V(s * 0.054f, 0.19f, -0.15f) }, _ => 0.003f, Dark, 8, 6, true); Tube(n, new[] { V(0, 0.118f, -0.297f), V(s * 0.024f, 0.11f, -0.27f), V(s * 0.042f, 0.12f, -0.2f) }, _ => 0.0025f, Dark, 10, 6, true); }
        var g = new Random(5); for (int i = 0; i < 14; i++) Ball(n, V(((float)g.NextDouble() - 0.5f) * 0.1f, 0.24f - 0.01f * (float)g.NextDouble(), -0.14f + 0.1f * (float)g.NextDouble()), 0.0055f, C(0.8f, 0.8f, 0.76f));
    });
    static void Pump(Node3D r) => On(r, "", n =>
    {
        RBox(n, V(0, 0.06f, 0), V(0.8f, 0.12f, 0.5f), 0.008f, Dark); Cyl(n, V(-0.15f, 0.32f, 0), 0.17f, 0.42f, C(0.14f, 0.3f, 0.36f, 0.7f), V(0, 0, 90), 30); Cyl(n, V(0.18f, 0.32f, 0), 0.2f, 0.12f, Metal(0.55f), V(0, 0, 90), 30); for (int i = 0; i < 6; i++) Torus(n, V(-0.3f + i * 0.055f, 0.32f, 0), 0.172f, 0.006f, Dark, V(0, 0, 90)); Tube(n, new[] { V(0.24f, 0.32f, 0), V(0.42f, 0.34f, 0), V(0.44f, 0.7f, 0), V(0.44f, 1.35f, 0.05f), V(0.44f, 1.42f, 0.3f) }, _ => 0.045f, C(0.55f, 0.56f, 0.52f), 30, 16, true); Cyl(n, V(0.44f, 1.05f, -0.06f), 0.05f, 0.03f, Paper, V(90, 0, 0), 24); Box(n, V(0.45f, 1.06f, -0.0765f), V(0.003f, 0.03f, 0.002f), C(0.6f, 0.05f, 0.05f), V(0, 0, 35)); Torus(n, V(0.44f, 0.8f, -0.09f), 0.055f, 0.008f, C(0.5f, 0.08f, 0.06f), V(90, 0, 0)); Rod(n, V(0.44f, 0.8f, -0.09f), V(0.44f, 0.8f, 0), 0.008f, Steel);
    });

    // ---------------------------------------------------------------- 172

    /// <summary>A toothed wheel lying flat.</summary>
    static void Gear(Node3D n, Vector3 at, float r, int teeth, Material m, Vector3 rot = default, float h = 0.006f)
    {
        var g = Sub(n, "", at); g.RotationDegrees = rot; Torus(g, default, r * 0.86f, r * 0.1f, m); Cyl(g, default, r * 0.2f, h * 1.6f, m, null, 18); for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5; Rod(g, V(Mathf.Sin(a), 0, Mathf.Cos(a)) * r * 0.15f, V(Mathf.Sin(a), 0, Mathf.Cos(a)) * r * 0.85f, r * 0.05f, m); } for (int i = 0; i < teeth; i++) { float a = i * Mathf.Tau / teeth; Box(g, V(Mathf.Sin(a), 0, Mathf.Cos(a)) * r * 0.99f, V(r * 2.6f / teeth, h, r * 0.13f), m, V(0, Mathf.RadToDeg(a), 0)); }
    }
    static void Drafting(Node3D r) => On(r, "", n =>
    {
        var w = WoodC(0.6f, 0.45f, 0.32f); foreach (int s in new[] { -1, 1 }) { Rod(n, V(s * 0.6f, 0, 0.3f), V(s * 0.6f, 0.95f, 0.12f), 0.022f, w); Rod(n, V(s * 0.6f, 0, -0.3f), V(s * 0.6f, 0.78f, -0.1f), 0.022f, w); Rod(n, V(s * 0.6f, 0.2f, -0.25f), V(s * 0.6f, 0.2f, 0.26f), 0.015f, w); } Rod(n, V(-0.6f, 0.2f, 0.26f), V(0.6f, 0.2f, 0.26f), 0.015f, w);
        var t = Sub(n, "", V(0, 0.9f, 0)); t.RotationDegrees = V(-24, 0, 0); RBox(t, default, V(1.5f, 0.03f, 0.95f), 0.004f, w); RBox(t, V(0, 0.0195f, 0.02f), V(1.05f, 0.002f, 0.74f), 0.0008f, C(0.2f, 0.33f, 0.47f, 1f)); Box(t, V(0, 0.026f, -0.462f), V(1.5f, 0.024f, 0.02f), w); var l = C(0.78f, 0.83f, 0.86f, 1f); foreach (var (x, z, q) in new[] { (-0.2f, 0.06f, 0.2f), (0.18f, -0.06f, 0.13f), (0.3f, 0.2f, 0.08f) }) { Torus(t, V(x, 0.0228f, z), q, 0.0014f, l); Torus(t, V(x, 0.0228f, z), q * 0.8f, 0.001f, l); Box(t, V(x, 0.0228f, z), V(q * 2.3f, 0.001f, 0.0014f), l); Box(t, V(x, 0.0228f, z), V(0.0014f, 0.001f, q * 2.3f), l); } for (int i = 0; i < 7; i++) Box(t, V(-0.41f, 0.0228f, -0.2f - i * 0.018f), V(0.14f - i % 3 * 0.03f, 0.001f, 0.003f), l);
        Box(t, V(0.05f, 0.0275f, -0.27f), V(0.9f, 0.006f, 0.045f), WoodC(0.75f, 0.6f, 0.4f)); Cyl(t, V(0.62f, 0.022f, 0.1f), 0.006f, 0.18f, C(0.6f, 0.45f, 0.1f), V(90, 12, 0), 8);
    });
    /// <summary>His workbench, 1.8 wide: tools on the back board, a half-built bird, wheels.</summary>
    static void Bench(Node3D r) => On(r, "", n =>
    {
        var w = WoodC(0.5f, 0.38f, 0.27f); RBox(n, V(0, 0.86f, -0.32f), V(1.8f, 0.06f, 0.64f), 0.006f, w); foreach (int a in new[] { -1, 1 }) foreach (float z in new[] { -0.08f, -0.58f }) Box(n, V(a * 0.83f, 0.415f, z), V(0.08f, 0.83f, 0.08f), w); Box(n, V(0, 0.25f, -0.33f), V(1.6f, 0.03f, 0.5f), w); Box(n, V(0, 1.3f, -0.015f), V(1.7f, 0.8f, 0.024f), WoodC(0.62f, 0.5f, 0.36f));
        for (int i = 0; i < 9; i++) { float x = -0.72f + i * 0.18f, len = 0.13f + i * 37 % 5 * 0.022f; Rod(n, V(x, 1.5f, -0.035f), V(x, 1.5f - len, -0.035f), 0.006f, Steel); RBox(n, V(x, 1.55f, -0.036f), V(0.02f, 0.1f, 0.02f), 0.006f, i % 2 == 0 ? WoodC(0.55f, 0.25f, 0.13f) : Dark); } for (int i = 0; i < 5; i++) Gear(n, V(-0.6f + i * 0.24f, 1.16f, -0.034f), 0.05f + i % 3 * 0.015f, 18, i % 2 == 0 ? Gold : Steel, V(90, 0, 0));
        // the bird
        var b = Sub(n, "", V(0.28f, 0.89f, -0.36f)); Cyl(b, V(0, 0.01f, 0), 0.07f, 0.02f, w, null, 28); Rod(b, V(0, 0.02f, 0), V(0, 0.13f, 0), 0.005f, Gold); for (int i = 0; i < 6; i++) Torus(b, V(0, 0.18f, -0.06f + i * 0.024f), 0.034f + 0.014f * Mathf.Sin(i * 0.6f + 0.3f), 0.0025f, Gold, V(90, 0, 0)); Gear(b, V(0, 0.18f, 0), 0.03f, 14, Steel, V(0, 0, 90)); Gear(b, V(0.018f, 0.165f, 0.026f), 0.02f, 12, Gold, V(0, 0, 90)); BallHi(b, V(0, 0.23f, -0.085f), 0.024f, Gold); Inst(new CylinderMesh { TopRadius = 0, BottomRadius = 0.007f, Height = 0.03f }, Steel, b, V(0, 0.228f, -0.12f), V(-90, 0, 0)); for (int i = 0; i < 6; i++) Box(b, V(0.055f + i * 0.02f, 0.2f + i * 0.009f, 0.005f * i), V(0.018f, 0.002f, 0.085f - i * 0.008f), Gold, V(0, i * 4, 22)); Rod(b, V(-0.03f, 0.19f, 0), V(-0.13f, 0.23f, 0.01f), 0.003f, Steel);
        Gear(n, V(-0.15f, 0.894f, -0.42f), 0.055f, 20, Gold); Gear(n, V(-0.05f, 0.894f, -0.5f), 0.035f, 14, Steel); Gear(n, V(-0.3f, 0.894f, -0.28f), 0.028f, 12, Gold); RBox(n, V(-0.62f, 0.92f, -0.3f), V(0.3f, 0.06f, 0.24f), 0.005f, w); for (int i = 0; i < 12; i++) Cyl(n, V(-0.73f + i % 4 * 0.075f, 0.953f, -0.38f + i / 4 * 0.075f), 0.012f, 0.008f, i % 3 == 0 ? Steel : Gold, null, 6); Tube(n, new[] { V(0.62f, 0.89f, -0.12f), V(0.62f, 1.1f, -0.14f), V(0.6f, 1.28f, -0.26f), V(0.56f, 1.27f, -0.36f) }, _ => 0.009f, Gold, 18, 10, true); Cyl(n, V(0.62f, 0.9f, -0.12f), 0.06f, 0.02f, Gold, null, 24); Inst(new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.075f, Height = 0.09f }, C(0.1f, 0.22f, 0.15f, 0.7f), n, V(0.555f, 1.24f, -0.37f), V(-12, 0, 0));
    });
    /// <summary>The iron box he travels in, stood on end with its front off: inside 0.76 wide, 2.02 high, 0.62 deep.</summary>
    static void Crate(Node3D r) => On(r, "", n =>
    {
        var i0 = C(0.17f, 0.16f, 0.16f, 0.85f); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.41f, 1.07f, 0), V(0.04f, 2.14f, 0.7f), i0); Box(n, V(0, 1.07f, 0.33f), V(0.78f, 2.14f, 0.04f), i0); foreach (float y in new[] { 0.02f, 2.12f }) Box(n, V(0, y, -0.02f), V(0.78f, 0.04f, 0.66f), i0); var plush = C(0.26f, 0.07f, 0.08f, 1f); RBox(n, V(0, 1.07f, 0.28f), V(0.76f, 2.04f, 0.05f), 0.015f, plush); for (int a = 0; a < 4; a++) for (int b = 0; b < 8; b++) Ball(n, V(-0.27f + a * 0.18f, 0.2f + b * 0.25f, 0.255f), 0.009f, Gold);
        foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 9; k++) Cyl(n, V(s * 0.434f, 0.12f + k * 0.235f, -0.3f), 0.014f, 0.012f, Steel, V(0, 0, 90), 12); Box(n, V(0.62f, 1.07f, 0.24f), V(0.8f, 2.12f, 0.035f), i0, V(0, -8, 0)); for (int k = 0; k < 4; k++) BoltZ(n, V(0.3f + 0.04f + k * 0.2f, 1.9f, 0.198f - k * 0.028f), 0.013f, Steel); foreach (int s in new[] { -1, 1 }) Torus(n, V(s * 0.45f, 1.5f, 0), 0.06f, 0.009f, i0, V(0, 0, 90));
    });
    /// <summary>The module cabinet: wall-hung, 0.9 by 0.62; "DoorL" and "DoorR" its glass doors, five pegs behind them at x -0.32 to 0.32, y -0.17.</summary>
    static void Cabinet(Node3D r)
    {
        var w = WoodC(0.4f, 0.24f, 0.16f); On(r, "", n => { foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.435f, 0, -0.1f), V(0.03f, 0.62f, 0.2f), w); Box(n, V(0, s * 0.295f, -0.1f), V(0.84f, 0.03f, 0.2f), w); } Box(n, V(0, 0, -0.008f), V(0.84f, 0.56f, 0.014f), C(0.2f, 0.08f, 0.09f, 1f)); Box(n, V(0, -0.19f, -0.1f), V(0.84f, 0.02f, 0.17f), w); for (int i = 0; i < 5; i++) { Torus(n, V(-0.32f + i * 0.16f, -0.178f, -0.1f), 0.05f, 0.004f, Gold); Box(n, V(-0.32f + i * 0.16f, 0.2f, -0.0165f), V(0.11f, 0.035f, 0.003f), Gold); } RBox(n, V(0, 0.33f, -0.1f), V(0.94f, 0.04f, 0.24f), 0.008f, w); });
        foreach (int s in new[] { -1, 1 }) { var d = Sub(r, s < 0 ? "DoorL" : "DoorR", V(s * 0.435f, 0, -0.21f)); On(d, "", n => { foreach (int k in new[] { 0, 1 }) Box(n, V(-s * (0.0215f + k * 0.39f), 0, 0), V(0.04f, 0.59f, 0.018f), w); foreach (int k in new[] { -1, 1 }) Box(n, V(-s * 0.2165f, k * 0.275f, 0), V(0.35f, 0.04f, 0.018f), w); Box(n, V(-s * 0.2165f, 0, 0), V(0.35f, 0.51f, 0.004f), Glass(0.18f)); if (s > 0) { RBox(n, V(-0.41f, 0, -0.014f), V(0.03f, 0.07f, 0.01f), 0.003f, Gold); Cyl(n, V(-0.41f, -0.01f, -0.0195f), 0.005f, 0.003f, Dark, V(90, 0, 0), 10); } }); }
    }
    /// <summary>One module: a brass drum of wheels and pins, 9 cm across, with an enamel band and its sign.</summary>
    static void Module(Node3D r, int sign, StandardMaterial3D band) => On(r, "", n =>
    {
        foreach (float y in new[] { 0.004f, 0.116f }) Cyl(n, V(0, y, 0), 0.045f, 0.008f, Gold, null, 36); Cyl(n, V(0, 0.06f, 0), 0.031f, 0.1f, C(0.3f, 0.22f, 0.1f, 0.6f, 0.3f), null, 28); Cyl(n, V(0, 0.06f, 0), 0.041f, 0.034f, band, null, 36); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; Rod(n, V(Mathf.Sin(a) * 0.04f, 0.006f, Mathf.Cos(a) * 0.04f), V(Mathf.Sin(a) * 0.04f, 0.114f, Mathf.Cos(a) * 0.04f), 0.0028f, Steel); } var g = new Random(sign + 9); for (int i = 0; i < 60; i++) { float a = (float)g.NextDouble() * Mathf.Tau, y = g.Next(2) == 0 ? 0.016f + (float)g.NextDouble() * 0.022f : 0.082f + (float)g.NextDouble() * 0.022f; Box(n, V(Mathf.Sin(a) * 0.0325f, y, Mathf.Cos(a) * 0.0325f), V(0.0016f, 0.0016f, 0.004f), Steel, V(0, Mathf.RadToDeg(a), 0)); } Gear(n, V(0, 0.124f, 0), 0.034f, 20, Steel); Gear(n, V(0.018f, 0.131f, 0.01f), 0.016f, 12, Gold); Cyl(n, V(0, 0.134f, 0), 0.004f, 0.02f, Steel, null, 10);
        var c = V(0, 0.06f, -0.0422f); switch (sign) { case 0: Gear(n, c, 0.012f, 10, Gold, V(90, 0, 0), 0.002f); break; case 1: Box(n, c, V(0.007f, 0.024f, 0.003f), C(0.55f, 0.05f, 0.05f)); Box(n, c, V(0.024f, 0.007f, 0.0032f), C(0.55f, 0.05f, 0.05f)); break; case 2: foreach (int s in new[] { -1, 1 }) Box(n, c, V(0.004f, 0.03f, 0.003f + s * 0.0002f), Gold, V(0, 0, s * 42)); break; case 3: BallHi(n, c + V(0, -0.004f, 0), 0.0095f, Gold, V(1, 0.8f, 0.15f)); Box(n, c + V(0, 0.007f, 0), V(0.024f, 0.004f, 0.003f), Gold, V(0, 0, 24)); Box(n, c + V(0, 0.007f, -0.0004f), V(0.024f, 0.004f, 0.003f), Gold, V(0, 0, -24)); break; default: Box(n, c + V(0, -0.006f, 0), V(0.024f, 0.006f, 0.003f), Gold); for (int i = -1; i < 2; i++) Inst(new PrismMesh { Size = V(0.008f, 0.012f, 0.003f) }, Gold, n, c + V(i * 0.008f, 0.003f, 0)); break; }
    });
    static void Broken(Node3D r) => On(r, "", n => { var g = new Random(172); for (int i = 0; i < 26; i++) { float a = (float)g.NextDouble() * Mathf.Tau, d = 0.1f + (float)g.NextDouble() * 0.75f; var p = V(Mathf.Sin(a) * d, 0.006f, Mathf.Cos(a) * d); switch (g.Next(4)) { case 0: Gear(n, p, 0.02f + (float)g.NextDouble() * 0.04f, 14, g.Next(2) == 0 ? Gold : Steel); break; case 1: Rod(n, p, p + V((float)g.NextDouble() * 0.1f, 0.002f, 0.05f), 0.003f, Steel); break; case 2: Box(n, p, V(0.03f, 0.003f, 0.018f), Glass(0.35f), V(0, (float)g.NextDouble() * 180, 0)); break; default: Torus(n, p, 0.014f, 0.0016f, Gold); break; } } Tube(n, new[] { V(-0.2f, 0.01f, 0.1f), V(-0.05f, 0.02f, 0.3f), V(0.2f, 0.01f, 0.25f), V(0.3f, 0.02f, 0) }, _ => 0.005f, Steel, 24, 6, true); });
}
