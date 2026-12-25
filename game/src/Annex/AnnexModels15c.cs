using System;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;

namespace ScpcbD.Annex;

/// <summary>The second modelling pass over 125-135 (user 2026-12-23: "just model everything a little more"): <see cref="Detail"/> adds to
/// the models of AnnexModels15/15b, <see cref="Make"/> holds the rooms' extra fittings. Furniture faces -z; wall things have their back
/// at z 0 and face -z; ceiling things hang from y 0.</summary>
public static class AnnexModels15c
{
    static StandardMaterial3D Wood => AnnexKit.Mat("wood.jpg");
    static void R(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => Inst(AnnexMeshX.RoundBox(size, round), m, r, at, rot);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "curtain125": Curtain(r); return true;
            case "ircam125": Tripod(r, true); return true;
            case "paint125": PaintBox(r); return true;
            case "rug126": Rug(r); return true;
            case "teatable126": TeaTable(r); return true;
            case "floorlamp126": FloorLamp(r); return true;
            case "recorder126": Recorder(r); return true;
            case "frame126_0": Frame(r, 0); return true;
            case "frame126_1": Frame(r, 1); return true;
            case "frame126_2": Frame(r, 2); return true;
            case "pegboard127": Pegboard(r); return true;
            case "microscope127": Microscope(r); return true;
            case "pump127": Pump(r); return true;
            case "trays128": Trays(r); return true;
            case "sensor128": SpeedSensor(r); return true;
            case "bit128_0": Spanner(r); return true;
            case "bit128_1": HardHat(r); return true;
            case "bit128_2": Mug(r); return true;
            case "bit128_3": Toolbox(r); return true;
            case "bit128_4": Extinguisher(r); return true;
            case "vitals129": Vitals(r); return true;
            case "suits129": Suits(r, C(0.72f, 0.6f, 0.2f, 0.85f)); return true;
            case "suits135": Suits(r, C(0.62f, 0.65f, 0.63f, 0.9f)); return true;
            case "creep129": Creep(r); return true;
            case "balls131": Balls(r); return true;
            case "tunnel131": Tunnel(r); return true;
            case "clipboard131": Clipboard(r); return true;
            case "loupe132": Loupe(r); return true;
            case "stool132": StepStool(r); return true;
            case "packing132": Packing(r); return true;
            case "camera133": Tripod(r, false); return true;
            case "shelf133": Shelf133(r); return true;
            case "mobile134": Mobile(r); return true;
            case "teaset134": TeaSet(r); return true;
            case "felt134_0": Felt(r, 0); return true;
            case "felt134_1": Felt(r, 1); return true;
            case "reel135": HoseReel(r); return true;
            case "duct135": Duct(r); return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- more on what was there

    public static void Detail(string name, Node3D r)
    {
        switch (name)
        {
            case "pod131a" or "pod131b": PodMore(r, name == "pod131a"); break;
            case "wheel128": WheelMore(r); break;
            case "pedestal128": PedestalMore(r); break;
            case "stella134": StellaMore(r); break;
            case "crate133": CrateMore(r); break;
            case "ramp131": RampMore(r); break;
            case "rack132": RackMore(r); break;
            case "bed134": BedMore(r); break;
            case "box125": BoxMore(r); break;
            case "vat135": VatMore(r); break;
            case "growth135": GrowthMore(r); break;
            case "testwall133": TestWallMore(r); break;
        }
    }

    static void PodMore(Node3D r, bool a)
    {
        var body = (Node3D)r.FindChild("Body", true, false)!; var wheel = (Node3D)r.FindChild("Wheel", true, false)!;
        var dark = a ? C(0.52f, 0.19f, 0.06f, 0.65f) : C(0.62f, 0.44f, 0.07f, 0.65f); var lite = a ? C(0.84f, 0.45f, 0.2f, 0.6f) : C(0.9f, 0.74f, 0.3f, 0.6f); var rub = C(0.06f, 0.06f, 0.065f, 0.95f);
        // a darker lip round the eye with a fold over and under it, a seam where the belly meets the fork, two small creases at the tip
        Torus(body, V(0, 0.082f, -0.0725f), 0.0425f, 0.0024f, dark, V(90, 0, 0));
        Tube(body, new[] { V(-0.05f, 0.1f, -0.062f), V(-0.03f, 0.127f, -0.0655f), V(0, 0.136f, -0.0665f), V(0.03f, 0.127f, -0.0655f), V(0.05f, 0.1f, -0.062f) }, t => 0.0012f + 0.0024f * Mathf.Sin(t * Mathf.Pi), lite, 24, 8);
        Torus(body, V(0, 0.0045f, 0), 0.0545f, 0.0022f, dark); foreach (float y in new[] { 0.204f, 0.222f }) Torus(body, V(0, y, 0), y < 0.21f ? 0.0205f : 0.0133f, 0.0012f, dark);
        foreach (int s in new[] { -1, 1 }) { Cyl(body, V(s * 0.0415f, -0.005f, 0), 0.0085f, 0.004f, Steel, V(0, 0, 90), 18); Ball(body, V(s * 0.0438f, -0.005f, 0), 0.0032f, dark); }
        for (int i = 0; i < 18; i++) { float k = i * Mathf.Tau / 18; Box(wheel, V(0, Mathf.Cos(k) * 0.0445f, Mathf.Sin(k) * 0.0445f), V(0.017f, 0.0026f, 0.0045f), rub, V(Mathf.RadToDeg(k), 0, 0)); }
    }

    static void WheelMore(Node3D r)
    {
        var m = (Node3D)r.FindChild("Rim", true, false)!; var hi = C(0.5f, 0.52f, 0.54f, 0.5f, 0.45f); var gr = C(0.1f, 0.095f, 0.085f, 0.5f);
        foreach (int s in new[] { -1, 1 })
        {
            Torus(m, V(s * 0.232f, 0, 0), 0.5f, 0.014f, Steel, V(0, 0, 90)); Cyl(m, V(s * 0.262f, 0, 0), 0.17f, 0.02f, hi, V(0, 0, 90), 40); Torus(m, V(s * 0.262f, 0, 0), 0.17f, 0.007f, Steel, V(0, 0, 90));
            for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Cyl(m, V(s * 0.275f, Mathf.Cos(a) * 0.14f, Mathf.Sin(a) * 0.14f), 0.012f, 0.012f, Steel, V(0, 0, 90), 6); }
            for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; foreach (int k in new[] { -1, 1 }) Rod(m, V(s * 0.236f, Mathf.Cos(a) * 0.62f, Mathf.Sin(a) * 0.62f), V(s * 0.24f, Mathf.Cos(a + k * 0.24f) * 0.905f, Mathf.Sin(a + k * 0.24f) * 0.905f), 0.012f, Steel); Ball(m, V(s * 0.24f, Mathf.Cos(a) * 0.895f, Mathf.Sin(a) * 0.895f), 0.034f, hi, V(0.7f, 1, 1)); }
            Torus(r, V(s * 0.31f, 0, 0), 0.062f, 0.012f, gr, V(0, 0, 90));      // grease squeezed out of the bearings
        }
        // the balance weights somebody has bolted on, and the reflective tape the counter reads
        foreach (float a in new[] { 0.5f, 0.72f, 3.4f }) Box(m, V(0.262f, Mathf.Cos(a) * 0.92f, Mathf.Sin(a) * 0.92f), V(0.02f, 0.03f, 0.09f), gr, V(Mathf.RadToDeg(a), 0, 0));
        Box(m, V(-0.279f, 0.1f, 0), V(0.003f, 0.06f, 0.03f), Paper);
    }

    static void PedestalMore(Node3D r)
    {
        var ye = C(0.68f, 0.52f, 0.12f, 0.9f); var bl = C(0.09f, 0.09f, 0.09f, 0.95f); var hi = C(0.5f, 0.52f, 0.54f, 0.5f, 0.45f);
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { Cyl(r, V(a * 0.57f, 0.47f, b * 0.67f), 0.035f, 0.02f, hi, null, 20); Cyl(r, V(a * 0.57f, 0.495f, b * 0.67f), 0.022f, 0.035f, Steel, null, 6); Cyl(r, V(a * 0.57f, 0.52f, b * 0.67f), 0.011f, 0.03f, hi, null, 10); }
        foreach (int b in new[] { -1, 1 }) for (int i = 0; i < 10; i++) Box(r, V(-0.675f + i * 0.15f, 0.345f, b * 0.8525f), V(0.15f, 0.07f, 0.005f), i % 2 == 0 ? ye : bl);
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.42f, 0.49f, 0), V(0.2f, 0.06f, 0.4f), Steel); foreach (int b in new[] { -1, 1 }) Cyl(r, V(s * 0.42f + s * 0.075f, 0.525f, b * 0.16f), 0.014f, 0.02f, hi, null, 6); Rod(r, V(s * 0.42f, 1.67f, 0), V(s * 0.42f, 1.71f, 0), 0.008f, hi); Ball(r, V(s * 0.42f, 1.715f, 0), 0.011f, hi); }
    }

    static void StellaMore(Node3D r)
    {
        var knit = C(0.66f, 0.45f, 0.5f, 0.98f); var hair = C(0.05f, 0.045f, 0.055f, 0.55f); var tr = C(0.25f, 0.29f, 0.4f, 0.97f); var sock = C(0.72f, 0.7f, 0.63f, 0.97f); var h = (Node3D)r.FindChild("Head", true, false)!;
        // cables down the front of the jumper, a neat star sewn on it (raised: she knows it by touch)
        foreach (int s in new[] { -1, 1 }) foreach (float ph in new[] { 0f, Mathf.Pi })
        { var p = new Vector3[13]; for (int i = 0; i < 13; i++) { float t = i / 12f, y = 0.335f - t * 0.2f; p[i] = V(s * 0.05f + 0.0075f * Mathf.Sin(t * 19 + ph), y, 0.02f - 0.0785f - 0.0085f * Mathf.SmoothStep(0, 1, t * 1.3f)); } Tube(r, p, _ => 0.0042f, knit, 48, 7); }
        for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5; Rod(r, V(0, 0.27f, -0.0685f), V(Mathf.Sin(a) * 0.019f, 0.27f + Mathf.Cos(a) * 0.019f, -0.067f), 0.0055f, C(0.88f, 0.82f, 0.6f, 0.95f), 0.0018f); }
        // turned-up hems, the ribs of her socks
        foreach (int s in new[] { -1, 1 }) { Torus(r, V(-s * 0.05f, 0.04f + (s > 0 ? 0.03f : 0), -0.195f), 0.031f, 0.0055f, tr, V(0, 0, 90)); for (int k = 0; k < 3; k++) Torus(r, V(-s * (0.07f + k * 0.009f), 0.037f + (s > 0 ? 0.027f : 0), -0.189f), 0.0265f, 0.002f, sock, V(0, 0, 90)); }
        // strands over the bob, a clip
        for (int k = -7; k <= 7; k++) { float a = k * 0.4f; Vector3 P(float el) => V(Mathf.Sin(a) * Mathf.Sin(el) * 0.1115f, 0.142f + Mathf.Cos(el) * 0.103f, 0.014f + Mathf.Cos(a) * Mathf.Sin(el) * 0.1085f); Tube(h, new[] { P(0.12f), P(0.55f), P(1.0f), P(1.42f), P(1.62f) with { Y = 0.075f } }, t => 0.0042f - 0.0018f * t, hair, 18, 6); }
        R(h, V(0.071f, 0.196f, -0.062f), V(0.03f, 0.008f, 0.008f), 0.0035f, C(0.86f, 0.62f, 0.25f, 0.7f), V(20, 42, -28));
    }

    static void CrateMore(Node3D r)
    {
        var rope = C(0.55f, 0.45f, 0.28f, 1); var ink = C(0.1f, 0.09f, 0.08f, 1); var band = C(0.28f, 0.29f, 0.3f, 0.6f, 0.35f); var str = C(0.72f, 0.6f, 0.36f, 1); var rng = new Random(133); float F() => (float)rng.NextDouble();
        foreach (int s in new[] { -1, 1 }) { if (s < 0) Tube(r, new[] { V(-0.562f, 0.46f, -0.13f), V(-0.605f, 0.4f, -0.09f), V(-0.62f, 0.37f, 0), V(-0.605f, 0.4f, 0.09f), V(-0.562f, 0.46f, 0.13f) }, _ => 0.011f, rope, 24, 9); foreach (float x in new[] { -0.28f, 0.28f }) Box(r, V(x, 0.31f, s * 0.3925f), V(0.025f, 0.6f, 0.003f), band); }
        // stencilled on the long side: an arrow up either end, a ring with a bar through it
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.17f, 0.36f, -0.3925f), V(0.014f, 0.13f, 0.002f), ink); foreach (int k in new[] { -1, 1 }) Box(r, V(s * 0.17f + k * 0.018f, 0.412f, -0.3925f), V(0.012f, 0.06f, 0.002f), ink, V(0, 0, k * 42)); }
        Torus(r, V(0, 0.375f, -0.3915f), 0.055f, 0.0045f, ink, V(90, 0, 0)); Cyl(r, V(0, 0.375f, -0.392f), 0.034f, 0.003f, ink, V(90, 0, 0), 32);
        for (int i = 0; i < 46; i++) { float x = F() * 0.9f - 0.45f, z = F() * 0.6f - 0.3f, y = 0.12f + F() * 0.28f, a = F() * 6.28f; Tube(r, new[] { V(x, y, z), V(x + Mathf.Cos(a) * 0.05f, y + 0.03f, z + Mathf.Sin(a) * 0.04f), V(x + Mathf.Cos(a + 0.7f) * 0.09f, y - 0.01f, z + Mathf.Sin(a + 0.7f) * 0.06f) }, _ => 0.0016f, str, 6, 4); }
    }

    static void RampMore(Node3D r)
    {
        var bolt = Steel; foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 4; i++) { float t = -0.38f + i * 0.25f; Cyl(r, V(s * 0.4752f, 0.255f - t * 0.5f, t * 1.4f), 0.012f, 0.006f, bolt, V(0, 0, 90), 6); } Rod(r, V(s * 0.42f, 0.02f, -0.72f), V(s * 0.42f, 0.44f, -1.35f), 0.012f, bolt); R(r, V(s * 0.42f, 0.01f, -1.37f), V(0.08f, 0.02f, 0.08f), 0.006f, Dark); }
        for (int i = 0; i < 3; i++) Box(r, V(0, 0.5035f, -0.85f - i * 0.2f), V(0.8f, 0.005f, 0.045f), C(0.15f, 0.15f, 0.16f, 0.95f));
        // the marks of a great many small wheels
        for (int i = 0; i < 5; i++) { float x = -0.28f + i * 0.13f + (i % 2) * 0.03f; Box(r, V(x, 0.2665f, 0), V(0.011f, 0.0012f, 1.3f), C(0.2f, 0.15f, 0.1f, 1), V(Mathf.RadToDeg(Mathf.Atan2(0.5f, 1.4f)), (i - 2) * 1.6f, 0)); }
    }

    static void RackMore(Node3D r)
    {
        var br = C(0.5f, 0.4f, 0.2f, 0.6f, 0.25f); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) { Box(r, V(s * 0.742f, 0.49f + i * 0.4f - 0.02f, -0.1f), V(0.016f, 0.05f, 0.03f), br); }
        for (int i = 0; i < 4; i++) Rod(r, V(-0.745f, 0.527f + i * 0.4f, -0.158f), V(0.745f, 0.527f + i * 0.4f, -0.158f), 0.0035f, br);      // a low brass rail so nothing rolls
        R(r, V(0, 1.945f, -0.05f), V(1.6f, 0.03f, 0.4f), 0.01f, C(0.2f, 0.21f, 0.23f, 0.7f, 0.3f)); R(r, V(0, 0.03f, -0.01f), V(1.6f, 0.06f, 0.37f), 0.012f, C(0.13f, 0.135f, 0.15f, 0.8f));
        foreach (int i in new[] { 0, 1 }) { Box(r, V(i * 0.74f - 0.37f, 0.2f, -0.1715f), V(0.6f, 0.24f, 0.004f), C(0.28f, 0.265f, 0.24f, 0.95f)); Cyl(r, V(i * 0.74f - 0.37f + 0.26f, 0.34f, -0.173f), 0.01f, 0.006f, br, V(90, 0, 0), 16); }
    }

    static void BedMore(Node3D r)
    {
        var st = C(0.72f, 0.42f, 0.5f, 0.98f); var pi = C(0.8f, 0.77f, 0.72f, 0.98f); for (int i = 0; i < 4; i++) Rod(r, V(-0.41f, 0.485f, -0.72f + i * 0.28f), V(0.41f, 0.485f, -0.72f + i * 0.28f), 0.0035f, st); for (int i = 0; i < 3; i++) Rod(r, V(-0.21f + i * 0.21f, 0.485f, -0.8f), V(-0.21f + i * 0.21f, 0.485f, 0.22f), 0.0035f, st);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Ball(r, V(s * 0.24f, 0.5f + (i / 2) * 0.17f, 0.873f), i % 2 == 0 ? 0.014f : 0.008f, pi, V(1, 1, 0.5f)); Tube(r, new[] { V(-0.27f, 0.53f, 0.52f), V(0, 0.541f, 0.505f), V(0.27f, 0.53f, 0.52f) }, _ => 0.006f, st, 14, 7);
    }

    static void BoxMore(Node3D r)
    {
        var st = C(0.24f, 0.25f, 0.26f, 0.95f); var th = C(0.22f, 0.235f, 0.21f, 1);
        // quilting on the padded sides, buckled straps for the lid, feet, a brace
        foreach (int s in new[] { -1, 1 }) { for (int i = 1; i < 4; i++) Rod(r, V(s * 0.3005f, 0.78f, -0.2f + i * 0.1f), V(s * 0.3005f, 1.34f, -0.2f + i * 0.1f), 0.0032f, th); for (int i = 1; i < 4; i++) Rod(r, V(s * 0.3005f, 0.76f + i * 0.15f, -0.2f), V(s * 0.3005f, 0.76f + i * 0.15f, 0.2f), 0.0032f, th);
            Box(r, V(s * 0.306f, 1.27f, -0.13f), V(0.006f, 0.16f, 0.035f), Dark); Torus(r, V(s * 0.311f, 1.22f, -0.13f), 0.018f, 0.003f, st, V(0, 0, 90)); foreach (int b in new[] { -1, 1 }) R(r, V(s * 0.24f, 0.012f, b * 0.15f), V(0.07f, 0.024f, 0.07f), 0.008f, Dark); Rod(r, V(s * 0.24f, 0.1f, -0.13f), V(s * 0.24f, 0.66f, 0.13f), 0.008f, st); }
        R(r, V(0, 0.235f, -0.02f), V(0.26f, 0.045f, 0.2f), 0.012f, th); Cyl(r, V(0.15f, 0.26f, 0.02f), 0.03f, 0.09f, C(0.08f, 0.08f, 0.085f, 1), null, 24);
    }

    static void VatMore(Node3D r)
    {
        var bol = C(0.55f, 0.57f, 0.58f, 0.5f, 0.4f); for (int i = 0; i < 16; i++) { float a = i * Mathf.Tau / 16; Cyl(r, V(Mathf.Cos(a) * 0.405f, 1.045f, Mathf.Sin(a) * 0.405f), 0.012f, 0.014f, bol, null, 6); }
        Torus(r, V(0, 1.45f, 0), 0.07f, 0.008f, C(0.6f, 0.12f, 0.1f, 0.8f)); foreach (float a in new[] { 0f, 1.571f }) Rod(r, V(Mathf.Cos(a) * -0.07f, 1.45f, Mathf.Sin(a) * -0.07f), V(Mathf.Cos(a) * 0.07f, 1.45f, Mathf.Sin(a) * 0.07f), 0.005f, C(0.6f, 0.12f, 0.1f, 0.8f));
        // things settling in the broth, a level glass up the front
        var sl = C(0.3f, 0.27f, 0.12f, 0.9f); for (int i = 0; i < 9; i++) { float a = i * 2.4f; Blob(r, V(Mathf.Cos(a) * 0.36f, 0.6f + i % 4 * 0.055f, Mathf.Sin(a) * 0.36f), 0.03f + i % 3 * 0.01f, sl, V(1, 0.6f, 1), i, 0.25f, 8, 10); }
        Rod(r, V(0.16f, 0.55f, -0.41f), V(0.16f, 0.86f, -0.41f), 0.009f, Glass(0.35f)); foreach (float y in new[] { 0.55f, 0.86f }) Rod(r, V(0.16f, y, -0.36f), V(0.16f, y, -0.425f), 0.012f, bol);
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Cyl(r, V(a * 0.28f, 0.008f, b * 0.28f), 0.05f, 0.016f, Dark, null, 20);
    }

    static void GrowthMore(Node3D r)
    {
        var rng = new Random(1350); float F() => (float)rng.NextDouble(); var root = C(0.42f, 0.36f, 0.24f, 0.95f); var pale = C(0.68f, 0.62f, 0.48f, 0.9f); var wet = C(0.62f, 0.5f, 0.16f, 0.2f);
        // threads feeling their way over the plinth toward the trench, and beads of fluid on them
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.Tau / 16 + F() * 0.25f, b = a + (F() - 0.5f) * 0.6f, l = 0.56f + F() * 0.05f; Vector3 P(float an, float d, float y) => V(Mathf.Cos(an) * d, y, Mathf.Sin(an) * d);
            Tube(r, new[] { P(a, 0.3f, 0.2f), P(a, 0.42f, 0.05f), P((a + b) / 2, 0.5f, 0.012f), P(b, l, 0.01f) }, t => 0.012f - 0.009f * t, i % 3 == 0 ? pale : root, 18, 7); if (i % 2 == 0) Ball(r, P(b, l, 0.012f), 0.007f, wet);
            Tube(r, new[] { P((a + b) / 2, 0.5f, 0.012f), P(a - 0.12f, 0.55f, 0.01f), P(a - 0.16f, 0.59f, 0.007f) }, t => 0.005f - 0.003f * t, root, 8, 6);
        }
    }

    static void TestWallMore(Node3D r)
    {
        var fr = C(0.25f, 0.27f, 0.3f, 0.6f, 0.3f); foreach (float x in new[] { -0.82f, 0f, 0.82f }) { Box(r, V(x, 1.68f, 0), V(0.784f, 0.04f, 0.128f), fr); foreach (int s in new[] { -1, 1 }) { Cyl(r, V(x + s * 0.34f, 1.708f, 0), 0.02f, 0.016f, Steel, null, 6); Rod(r, V(x + s * 0.37f, 0.13f, 0.07f), V(x + s * 0.37f, 0.62f, 0.0f), 0.012f, fr); } }
        for (int i = 0; i < 12; i++) Box(r, V(-1.18f + i * 0.2145f, 0.125f, -0.215f), V(0.1f, 0.012f, 0.06f), i % 2 == 0 ? C(0.7f, 0.55f, 0.13f, 0.9f) : Dark);
        // a rod through one of the holes, to show it goes through; a rule clamped to the concrete
        Rod(r, V(-0.62f, 1.1f, -0.42f), V(-0.62f, 1.1f, 0.4f), 0.008f, C(0.7f, 0.2f, 0.12f, 0.7f)); Box(r, V(0.82f, 1.3f, -0.205f), V(0.5f, 0.025f, 0.008f), Paper); for (int i = 0; i < 26; i++) Box(r, V(0.58f + i * 0.0192f, 1.305f, -0.2098f), V(0.0014f, i % 5 == 0 ? 0.013f : 0.007f, 0.0008f), Dark);
    }

    // ---------------------------------------------------------------- 125

    /// <summary>A heavy felt curtain on a rail, drawn back: 0.5 m of folds hanging from y 2.5, the rail 2 m to the +x side.</summary>
    static void Curtain(Node3D r)
    {
        var c = C(0.045f, 0.042f, 0.045f, 1); Rod(r, V(-0.35f, 2.5f, 0), V(1.95f, 2.5f, 0), 0.013f, Steel); foreach (float x in new[] { -0.3f, 0.8f, 1.9f }) Rod(r, V(x, 2.5f, 0), V(x, 2.5f, -0.1f), 0.009f, Steel);
        for (int i = 0; i < 9; i++) { float x = -0.26f + i * 0.058f, z = i % 2 * 0.055f - 0.02f; Tube(r, new[] { V(x, 2.46f, 0), V(x, 2.3f, z), V(x * 0.8f, 1.25f, z * 1.1f), V(x * 1.05f, 0.03f, z * 1.4f) }, t => 0.034f + 0.008f * t, c, 22, 12); Torus(r, V(x, 2.5f, 0), 0.02f, 0.003f, Steel, V(0, 0, 90)); }
        Torus(r, V(-0.02f, 1.25f, 0.005f), 0.215f, 0.014f, C(0.35f, 0.28f, 0.12f, 1)).Scale = V(1.05f, 1, 0.36f);
    }

    /// <summary>A camera on a tripod, looking -z: the infrared one with its ring of dull red lamps, or a plain test camera.</summary>
    static void Tripod(Node3D r, bool ir)
    {
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.52f; Rod(r, V(0, 1.16f, 0), V(Mathf.Cos(a) * 0.4f, 0.02f, Mathf.Sin(a) * 0.4f), 0.015f, Dark, 0.011f); Rod(r, V(0, 0.6f, 0), V(Mathf.Cos(a) * 0.19f, 0.6f, Mathf.Sin(a) * 0.19f), 0.006f, Steel); Ball(r, V(Mathf.Cos(a) * 0.4f, 0.016f, Mathf.Sin(a) * 0.4f), 0.022f, Dark, V(1, 0.7f, 1)); }
        Cyl(r, V(0, 0.95f, 0), 0.016f, 0.75f, Steel, null, 20); Cyl(r, V(0, 1.19f, 0), 0.045f, 0.07f, Dark, null, 28); Rod(r, V(0.03f, 1.3f, 0.02f), V(0.05f, 1.2f, 0.3f), 0.008f, Dark); R(r, V(0, 1.32f, 0), V(0.09f, 0.02f, 0.12f), 0.005f, Steel);
        var b = C(0.17f, 0.175f, 0.18f, 0.8f); R(r, V(0, 1.41f, 0.02f), V(0.13f, 0.15f, 0.27f), 0.02f, b); Cyl(r, V(0, 1.41f, -0.155f), 0.045f, 0.09f, Dark, V(90, 0, 0), 36); Torus(r, V(0, 1.41f, -0.2f), 0.043f, 0.006f, b, V(90, 0, 0)); Cyl(r, V(0, 1.41f, -0.196f), 0.036f, 0.004f, C(0.03f, 0.03f, 0.05f, 0.6f), V(90, 0, 0), 32);
        if (ir) { Torus(r, V(0, 1.41f, -0.12f), 0.085f, 0.018f, b, V(90, 0, 0)); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Ball(r, V(Mathf.Cos(a) * 0.085f, 1.41f + Mathf.Sin(a) * 0.085f, -0.136f), 0.008f, C(0.45f, 0.05f, 0.04f, 1, 0, 0.5f)); } }
        else { R(r, V(0, 1.51f, 0.05f), V(0.03f, 0.05f, 0.14f), 0.01f, Dark); foreach (float z in new[] { 0f, 0.13f }) Cyl(r, V(0.08f, 1.45f, z - 0.02f), 0.045f, 0.02f, Dark, V(0, 0, 90), 28); }
        Box(r, V(0, 1.41f, 0.157f), V(0.08f, 0.055f, 0.004f), C(0.03f, 0.08f, 0.05f, 1)); Tube(r, new[] { V(0.02f, 1.35f, 0.15f), V(0.05f, 1.1f, 0.24f), V(0.06f, 0.4f, 0.12f), V(0.1f, 0.012f, 0.3f), V(0.28f, 0.01f, 0.46f) }, _ => 0.006f, Dark, 30, 7);
    }

    /// <summary>A carton of matt black spray cans, a roller in its tray: what dulls the room.</summary>
    static void PaintBox(Node3D r)
    {
        var card = C(0.46f, 0.35f, 0.22f, 1); Box(r, V(0, 0.01f, 0), V(0.42f, 0.02f, 0.3f), card); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.205f, 0.11f, 0), V(0.008f, 0.2f, 0.3f), card); Box(r, V(0, 0.11f, s * 0.146f), V(0.402f, 0.2f, 0.008f), card); Box(r, V(s * 0.25f, 0.215f, 0), V(0.1f, 0.006f, 0.29f), card, V(0, 0, -s * 14)); }
        for (int i = 0; i < 6; i++) { if (i == 4) continue; var p = V(-0.13f + i % 3 * 0.13f, 0.02f, -0.065f + i / 3 * 0.13f); Cyl(r, p + V(0, 0.095f, 0), 0.032f, 0.19f, C(0.1f, 0.1f, 0.105f, 0.7f), null, 28); Cyl(r, p + V(0, 0.1f, 0), 0.0325f, 0.07f, C(0.55f, 0.53f, 0.48f, 0.9f), null, 28); Ball(r, p + V(0, 0.19f, 0), 0.031f, Steel, V(1, 0.4f, 1)); Cyl(r, p + V(0, 0.212f, 0), 0.015f, 0.026f, Dark, null, 18); }
        var tr = Sub(r, "Tray", V(0.48f, 0, 0.02f)); Box(tr, V(0, 0.012f, 0), V(0.26f, 0.01f, 0.36f), Steel, V(5, 0, 0)); foreach (int s in new[] { -1, 1 }) Box(tr, V(s * 0.13f, 0.03f, 0), V(0.006f, 0.05f, 0.36f), Steel, V(5, 0, 0)); Cyl(tr, V(0, 0.05f, -0.05f), 0.028f, 0.2f, C(0.05f, 0.05f, 0.052f, 1), V(0, 0, 90), 24); Tube(tr, new[] { V(0.1f, 0.05f, -0.05f), V(0.12f, 0.055f, -0.05f), V(0.12f, 0.07f, 0.04f), V(0, 0.085f, 0.08f), V(0, 0.12f, 0.2f) }, _ => 0.004f, Steel, 20, 7); Rod(tr, V(0, 0.12f, 0.2f), V(0, 0.16f, 0.34f), 0.013f, Wood);
    }

    // ---------------------------------------------------------------- 126

    static void Rug(Node3D r)
    {
        var a = C(0.42f, 0.24f, 0.23f, 1); var b = C(0.55f, 0.42f, 0.3f, 1); var c = C(0.3f, 0.17f, 0.18f, 1); var f = C(0.62f, 0.54f, 0.42f, 1);
        Cyl(r, V(0, 0.004f, 0), 1.35f, 0.008f, a, null, 72); Cyl(r, V(0, 0.0077f, 0), 1.2f, 0.008f, b, null, 72); Cyl(r, V(0, 0.0114f, 0), 1.14f, 0.008f, c, null, 72); Cyl(r, V(0, 0.0151f, 0), 0.62f, 0.008f, b, null, 60); Cyl(r, V(0, 0.0188f, 0), 0.56f, 0.008f, a, null, 60);
        for (int i = 0; i < 16; i++) { float k = i * Mathf.Tau / 16; Ball(r, V(Mathf.Cos(k) * 0.88f, 0.0175f, Mathf.Sin(k) * 0.88f), 0.1f, i % 2 == 0 ? b : a, V(1, 0.02f, 1)); } for (int i = 0; i < 8; i++) { float k = i * Mathf.Tau / 8; var n = Sub(r, "P" + i, V(Mathf.Cos(k) * 0.26f, 0.0252f, Mathf.Sin(k) * 0.26f)); n.RotationDegrees = V(0, -Mathf.RadToDeg(k), 0); Ball(n, V(0, 0, 0), 0.2f, c, V(1, 0.01f, 0.32f)); }
        for (int i = 0; i < 90; i++) { float k = i * Mathf.Tau / 90; Rod(r, V(Mathf.Cos(k) * 1.34f, 0.005f, Mathf.Sin(k) * 1.34f), V(Mathf.Cos(k + 0.012f) * 1.41f, 0.003f, Mathf.Sin(k + 0.012f) * 1.41f), 0.004f, f, 0.002f); }
    }

    static void Saucer(Node3D r, Vector3 at, StandardMaterial3D c, StandardMaterial3D tea)
    {
        Inst(Lathe(new[] { new Vector2(0.001f, 0.003f), new Vector2(0.03f, 0.003f), new Vector2(0.06f, 0.012f), new Vector2(0.061f, 0.015f), new Vector2(0.03f, 0.007f), new Vector2(0.001f, 0.007f) }, 36, 1, true), c, r, at);
        Inst(Lathe(new[] { new Vector2(0.001f, 0.008f), new Vector2(0.02f, 0.009f), new Vector2(0.034f, 0.025f), new Vector2(0.04f, 0.055f), new Vector2(0.038f, 0.055f), new Vector2(0.032f, 0.027f), new Vector2(0.001f, 0.02f) }, 36, 1, true), c, r, at); Cyl(r, at + V(0, 0.044f, 0), 0.0355f, 0.003f, tea, null, 28); Torus(r, at + V(0.046f, 0.033f, 0), 0.013f, 0.0032f, c, V(90, 0, 0));
    }
    static void Teapot(Node3D r, Vector3 at, StandardMaterial3D c, float s)
    {
        var n = Sub(r, "Pot", at); n.Scale = Vector3.One * s; BallHi(n, V(0, 0.062f, 0), 0.066f, c, V(1, 0.86f, 1)); Cyl(n, V(0, 0.006f, 0), 0.04f, 0.012f, c, null, 32); Torus(n, V(0, 0.112f, 0), 0.03f, 0.005f, c); Ball(n, V(0, 0.117f, 0), 0.029f, c, V(1, 0.4f, 1)); Ball(n, V(0, 0.134f, 0), 0.009f, c);
        Tube(n, new[] { V(-0.055f, 0.05f, 0), V(-0.09f, 0.062f, 0), V(-0.1f, 0.092f, 0), V(-0.12f, 0.106f, 0) }, t => 0.015f - 0.008f * t, c, 18, 12); Tube(n, new[] { V(0.055f, 0.092f, 0), V(0.1f, 0.098f, 0), V(0.105f, 0.055f, 0), V(0.058f, 0.035f, 0) }, _ => 0.0065f, c, 20, 9);
    }

    /// <summary>A low table, two cups poured (one never touched), a wireless left on for her.</summary>
    static void TeaTable(Node3D r)
    {
        R(r, V(0, 0.42f, 0), V(1.0f, 0.035f, 0.5f), 0.014f, Wood); R(r, V(0, 0.16f, 0), V(0.86f, 0.022f, 0.38f), 0.008f, Wood); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Cyl(r, V(a * 0.43f, 0.2f, b * 0.19f), 0.017f, 0.405f, Wood, null, 20, 0.024f);
        var ch = C(0.82f, 0.8f, 0.72f, 0.55f); var tea = C(0.3f, 0.13f, 0.05f, 0.5f); const float Y = 0.4375f; Teapot(r, V(-0.05f, Y, 0.03f), ch, 1); Saucer(r, V(-0.2f, Y, -0.12f), ch, tea); Saucer(r, V(0.08f, Y, -0.15f), ch, tea);
        var ra = Sub(r, "Wireless", V(0.32f, Y, 0.06f)); R(ra, V(0, 0.095f, 0), V(0.27f, 0.19f, 0.13f), 0.022f, Wood); Box(ra, V(-0.045f, 0.095f, -0.0675f), V(0.14f, 0.13f, 0.003f), C(0.5f, 0.42f, 0.27f, 1)); for (int i = 0; i < 8; i++) Box(ra, V(-0.045f, 0.042f + i * 0.0152f, -0.071f), V(0.14f, 0.004f, 0.004f), Dark);
        Box(ra, V(0.083f, 0.13f, -0.0675f), V(0.075f, 0.045f, 0.003f), C(0.85f, 0.7f, 0.4f, 1, 0, 0.35f)); foreach (int s in new[] { -1, 1 }) Cyl(ra, V(0.083f + s * 0.02f, 0.06f, -0.071f), 0.013f, 0.014f, Dark, V(90, 0, 0), 24);
        for (int i = 0; i < 4; i++) R(r, V(-0.24f + i * 0.004f, 0.18f + i * 0.013f, 0.02f), V(0.2f, 0.012f, 0.27f), 0.003f, C(0.34f + i * 0.09f, 0.3f, 0.42f - i * 0.07f, 0.8f), V(0, i * 7 - 9, 0));
    }

    static void FloorLamp(Node3D r)
    {
        var br = C(0.45f, 0.35f, 0.17f, 0.55f, 0.3f); Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.15f, 0), new Vector2(0.15f, 0.015f), new Vector2(0.09f, 0.03f), new Vector2(0.025f, 0.05f), new Vector2(0.013f, 0.09f), new Vector2(0.001f, 0.09f) }, 44, 1, true), br, r); Cyl(r, V(0, 0.75f, 0), 0.011f, 1.4f, br, null, 20); Ball(r, V(0, 0.7f, 0), 0.022f, br); Ball(r, V(0, 1.44f, 0), 0.02f, br);
        var sh = C(0.78f, 0.66f, 0.45f, 1, 0, 0.32f); Inst(Lathe(new[] { new Vector2(0.21f, 1.42f), new Vector2(0.135f, 1.7f), new Vector2(0.132f, 1.7f), new Vector2(0.206f, 1.42f) }, 44, 1, true), sh, r); foreach (var (y, d) in new[] { (1.42f, 0.209f), (1.7f, 0.134f) }) Torus(r, V(0, y, 0), d, 0.005f, C(0.4f, 0.24f, 0.2f, 1));
        for (int i = 0; i < 36; i++) { float a = i * Mathf.Tau / 36; Rod(r, V(Mathf.Cos(a) * 0.209f, 1.418f, Mathf.Sin(a) * 0.209f), V(Mathf.Cos(a) * 0.209f, 1.385f, Mathf.Sin(a) * 0.209f), 0.003f, C(0.4f, 0.24f, 0.2f, 1)); } Ball(r, V(0, 1.53f, 0), 0.04f, C(1f, 0.9f, 0.7f, 1, 0, 1.2f)); Rod(r, V(0.05f, 1.46f, 0), V(0.05f, 1.32f, 0), 0.0016f, br); Ball(r, V(0.05f, 1.315f, 0), 0.008f, br);
    }

    /// <summary>The operator's reel-to-reel on its cabinet, headphones hung on the corner.</summary>
    static void Recorder(Node3D r)
    {
        var gr = C(0.32f, 0.34f, 0.35f, 0.8f); var al = C(0.55f, 0.56f, 0.57f, 0.5f, 0.35f); var tape = C(0.2f, 0.11f, 0.07f, 0.7f); R(r, V(0, 0.4f, 0), V(0.62f, 0.76f, 0.42f), 0.014f, gr); foreach (int s in new[] { -1, 1 }) { R(r, V(s * 0.152f, 0.4f, -0.213f), V(0.285f, 0.68f, 0.014f), 0.005f, C(0.27f, 0.285f, 0.295f, 0.85f)); R(r, V(s * 0.04f, 0.45f, -0.226f), V(0.014f, 0.12f, 0.014f), 0.005f, al); }
        var m = Sub(r, "Deck", V(0, 0.79f, 0.03f)); m.RotationDegrees = V(-18, 0, 0); R(m, V(0, 0.2f, 0.07f), V(0.52f, 0.42f, 0.14f), 0.014f, Dark); Box(m, V(0, 0.2f, -0.0025f), V(0.49f, 0.39f, 0.004f), al);
        foreach (int s in new[] { -1, 1 }) { var at = V(s * 0.12f, 0.27f, -0.02f); Cyl(m, at, s < 0 ? 0.088f : 0.06f, 0.012f, tape, V(90, 0, 0), 44); Torus(m, at, 0.106f, 0.0035f, al, V(90, 0, 0)); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + s; Rod(m, at + V(0, 0, -0.008f), at + V(Mathf.Cos(a) * 0.105f, Mathf.Sin(a) * 0.105f, -0.008f), 0.008f, al); } Cyl(m, at + V(0, 0, -0.012f), 0.022f, 0.016f, al, V(90, 0, 0), 28); }
        R(m, V(0, 0.13f, -0.018f), V(0.13f, 0.05f, 0.03f), 0.007f, Dark); Rod(m, V(-0.2f, 0.215f, -0.02f), V(-0.06f, 0.125f, -0.022f), 0.0015f, tape); Rod(m, V(0.18f, 0.225f, -0.02f), V(0.06f, 0.125f, -0.022f), 0.0015f, tape);
        for (int i = 0; i < 6; i++) R(m, V(-0.14f + i * 0.034f, 0.04f, -0.01f), V(0.028f, 0.03f, 0.018f), 0.004f, i == 0 ? C(0.6f, 0.13f, 0.1f, 0.8f) : Dark); foreach (float x in new[] { 0.12f, 0.19f }) { Box(m, V(x, 0.05f, -0.0068f), V(0.058f, 0.045f, 0.003f), C(0.85f, 0.78f, 0.55f, 1, 0, 0.3f)); Rod(m, V(x, 0.032f, -0.009f), V(x - 0.014f, 0.066f, -0.009f), 0.001f, Dark); }
        var hp = Sub(r, "Phones", V(0.33f, 0.74f, -0.08f)); Tube(hp, new[] { V(0.02f, -0.19f, -0.07f), V(0.012f, -0.06f, -0.085f), V(0, 0.035f, 0), V(0.012f, -0.06f, 0.085f), V(0.02f, -0.19f, 0.07f) }, _ => 0.006f, Dark, 30, 8); foreach (int s in new[] { -1, 1 }) { Ball(hp, V(0.022f, -0.21f, s * 0.06f), 0.042f, Dark, V(1, 1.1f, 0.55f)); Torus(hp, V(0.022f, -0.21f, s * 0.042f), 0.032f, 0.01f, C(0.2f, 0.19f, 0.19f, 1), V(90, 0, 0)); }
    }

    /// <summary>Pencil drawings behind glass: nobody saw who drew them. A window with rain, a chair, two hands.</summary>
    static void Frame(Node3D r, int k)
    {
        const float W = 0.42f, H = 0.52f; var ink = C(0.16f, 0.15f, 0.17f, 1); foreach (int s in new[] { -1, 1 }) { R(r, V(s * W / 2, 0, -0.014f), V(0.03f, H + 0.03f, 0.028f), 0.007f, Wood); R(r, V(0, s * H / 2, -0.014f), V(W + 0.03f, 0.03f, 0.028f), 0.007f, Wood); } Box(r, V(0, 0, -0.006f), V(W, H, 0.008f), Paper);
        void L(params (float x, float y)[] p) { for (int i = 0; i + 1 < p.Length; i++) Rod(r, V(p[i].x, p[i].y, -0.0112f), V(p[i + 1].x, p[i + 1].y, -0.0112f), 0.0016f, ink); }
        if (k == 0) { L((-0.12f, -0.16f), (-0.12f, 0.17f), (0.12f, 0.17f), (0.12f, -0.16f), (-0.12f, -0.16f)); L((0, -0.16f), (0, 0.17f)); L((-0.12f, 0.01f), (0.12f, 0.01f)); var g = new Random(5); for (int i = 0; i < 26; i++) { float x = (float)g.NextDouble() * 0.21f - 0.1f, y = (float)g.NextDouble() * 0.28f - 0.13f; L((x, y), (x - 0.008f, y - 0.022f)); } }
        else if (k == 1) { L((-0.07f, -0.17f), (-0.07f, 0.16f), (0.06f, 0.18f), (0.06f, -0.02f)); L((-0.07f, -0.03f), (0.06f, -0.01f), (0.11f, -0.06f), (-0.03f, -0.08f), (-0.07f, -0.03f)); L((-0.03f, -0.08f), (-0.03f, -0.2f)); L((0.11f, -0.06f), (0.11f, -0.18f)); L((0.06f, -0.04f), (0.06f, -0.14f)); for (int i = 0; i < 4; i++) L((-0.05f + i * 0.03f, 0f), (-0.05f + i * 0.03f, 0.155f + i * 0.004f)); L((-0.15f, -0.19f), (0.16f, -0.2f)); }
        else foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 4; i++) { float x = s * 0.075f + (i - 1.5f) * 0.024f, t = 0.12f - Mathf.Abs(i - 1.4f) * 0.022f; L((x - 0.009f, 0f), (x - 0.008f, t), (x, t + 0.011f), (x + 0.008f, t), (x + 0.009f, 0f)); } L((s * 0.075f - 0.047f, 0f), (s * 0.075f - 0.042f, -0.09f), (s * 0.075f - 0.028f, -0.17f)); L((s * 0.075f + 0.047f, 0f), (s * 0.075f + 0.042f, -0.09f), (s * 0.075f + 0.028f, -0.17f)); L((s * 0.03f, -0.05f), (s * 0.004f, 0.015f), (s * 0.012f, 0.03f), (s * 0.038f, -0.01f)); }
    }

    // ---------------------------------------------------------------- 127

    /// <summary>Tools for a patient that is a gun: a pegboard, dental picks and a gunsmith's, side by side.</summary>
    static void Pegboard(Node3D r)
    {
        var bd = C(0.36f, 0.29f, 0.2f, 1); var h = C(0.45f, 0.16f, 0.12f, 0.8f); R(r, V(0, 0, -0.012f), V(1.5f, 0.7f, 0.018f), 0.004f, bd); foreach (int s in new[] { -1, 1 }) { Box(r, V(0, s * 0.355f, -0.015f), V(1.54f, 0.03f, 0.03f), Wood); Box(r, V(s * 0.755f, 0, -0.015f), V(0.03f, 0.68f, 0.03f), Wood); }
        for (int x = 0; x < 21; x++) for (int y = 0; y < 9; y++) Cyl(r, V(-0.7f + x * 0.07f, -0.28f + y * 0.07f, -0.0213f), 0.004f, 0.001f, Dark, V(90, 0, 0), 8);
        for (int i = 0; i < 7; i++) { float x = -0.66f + i * 0.055f; Rod(r, V(x, 0.2f, -0.035f), V(x, 0.0f, -0.035f), 0.0045f, Steel); Tube(r, new[] { V(x, 0, -0.035f), V(x, -0.03f, -0.035f), V(x + 0.006f, -0.045f, -0.035f - i % 3 * 0.006f), V(x + 0.012f - i % 2 * 0.02f, -0.055f, -0.04f) }, t => 0.003f - 0.002f * t, Steel, 12, 7); Rod(r, V(x, 0.14f, -0.02f), V(x, 0.14f, -0.042f), 0.002f, Dark); }
        Rod(r, V(-0.24f, 0.2f, -0.035f), V(-0.24f, 0.02f, -0.035f), 0.004f, Steel); Cyl(r, V(-0.24f, -0.005f, -0.037f), 0.024f, 0.004f, C(0.35f, 0.38f, 0.4f, 0.7f, 0.3f), V(90, 0, 0), 30); Torus(r, V(-0.24f, -0.005f, -0.037f), 0.024f, 0.002f, Steel, V(90, 0, 0));     // the dentist's mirror, dulled
        for (int k = 0; k < 2; k++) { float x = 0.0f + k * 0.17f; foreach (int s in new[] { -1, 1 }) { Tube(r, new[] { V(x + s * 0.012f, 0.1f, -0.038f), V(x + s * 0.032f, 0.02f, -0.038f), V(x + s * 0.024f, -0.1f, -0.038f) }, _ => 0.0085f, k == 0 ? h : C(0.16f, 0.25f, 0.4f, 0.8f), 14, 9); Rod(r, V(x + s * 0.008f, 0.11f, -0.038f), V(x + s * 0.003f, 0.2f, -0.038f), 0.009f, Steel, 0.004f); } Cyl(r, V(x, 0.112f, -0.038f), 0.017f, 0.018f, Steel, V(90, 0, 0), 20); }
        for (int i = 0; i < 5; i++) { float x = 0.34f + i * 0.06f, l = 0.1f + i * 0.015f; Cyl(r, V(x, 0.14f, -0.04f), 0.013f, 0.09f, i % 2 == 0 ? h : C(0.7f, 0.55f, 0.15f, 0.8f), null, 16, 0.011f); Rod(r, V(x, 0.1f, -0.04f), V(x, 0.1f - l, -0.04f), 0.0035f, Steel); }
        for (int i = 0; i < 3; i++) { float x = -0.5f + i * 0.2f; Rod(r, V(x - 0.07f, -0.2f, -0.04f), V(x + 0.05f, -0.2f, -0.04f), 0.0035f, Steel); Cyl(r, V(x + 0.03f, -0.2f, -0.04f), 0.012f + i * 0.002f, 0.07f, i == 1 ? C(0.8f, 0.76f, 0.62f, 1) : C(0.3f, 0.26f, 0.2f, 1), V(0, 0, 90), 18); }     // bore brushes
        R(r, V(0.36f, -0.21f, -0.05f), V(0.5f, 0.1f, 0.075f), 0.008f, C(0.3f, 0.32f, 0.33f, 0.7f, 0.2f)); for (int i = 0; i < 4; i++) { Cyl(r, V(0.18f + i * 0.12f, -0.135f, -0.05f), 0.022f, 0.09f, Glass(0.35f, new Color(0.7f, 0.6f, 0.35f)), null, 22); Cyl(r, V(0.18f + i * 0.12f, -0.085f, -0.05f), 0.0235f, 0.016f, Dark, null, 22); }
    }

    static void Microscope(Node3D r)
    {
        var b = C(0.2f, 0.21f, 0.22f, 0.6f); R(r, V(0, 0.014f, 0), V(0.13f, 0.028f, 0.19f), 0.01f, b); Tube(r, new[] { V(0, 0.02f, 0.065f), V(0, 0.12f, 0.085f), V(0, 0.22f, 0.07f), V(0, 0.27f, 0.015f) }, _ => 0.02f, b, 22, 16); R(r, V(0, 0.115f, -0.015f), V(0.11f, 0.01f, 0.11f), 0.004f, Dark);
        Rod(r, V(0, 0.2f, -0.03f), V(0, 0.33f, 0.045f), 0.017f, b); Rod(r, V(0, 0.33f, 0.045f), V(0, 0.37f, 0.068f), 0.012f, Dark); Cyl(r, V(0, 0.19f, -0.034f), 0.024f, 0.022f, Steel, V(30, 0, 0), 24); foreach (var (x, z) in new[] { (0f, -0.036f), (-0.014f, -0.018f), (0.014f, -0.018f) }) Rod(r, V(x, 0.18f, z), V(x * 1.3f, 0.137f, z - 0.004f), 0.006f, Steel, 0.0035f);
        foreach (int s in new[] { -1, 1 }) { Cyl(r, V(s * 0.03f, 0.085f, 0.08f), 0.019f, 0.016f, Dark, V(0, 0, 90), 24); Rod(r, V(s * 0.03f, 0.122f, -0.03f), V(s * 0.012f, 0.122f, -0.015f), 0.002f, Steel); } Box(r, V(0, 0.1212f, -0.02f), V(0.06f, 0.0015f, 0.022f), Glass(0.4f)); Ball(r, V(0, 0.1235f, -0.02f), 0.0035f, C(0.87f, 0.83f, 0.71f, 0.5f)); Cyl(r, V(0, 0.05f, -0.02f), 0.018f, 0.045f, Steel, null, 24);
    }

    /// <summary>The tank's pump and warmer: a canister, a motor, two hoses up to the tank at -x.</summary>
    static void Pump(Node3D r)
    {
        var gr = C(0.24f, 0.3f, 0.33f, 0.8f); var ho = C(0.13f, 0.14f, 0.13f, 0.9f); R(r, V(0, 0.03f, 0), V(0.36f, 0.06f, 0.46f), 0.012f, Dark); Cyl(r, V(0, 0.26f, 0.09f), 0.11f, 0.4f, gr, null, 40); Ball(r, V(0, 0.46f, 0.09f), 0.11f, gr, V(1, 0.4f, 1)); Torus(r, V(0, 0.4f, 0.09f), 0.112f, 0.008f, Steel); Torus(r, V(0, 0.12f, 0.09f), 0.112f, 0.008f, Steel);
        Cyl(r, V(0, 0.15f, -0.12f), 0.065f, 0.2f, Steel, V(0, 0, 90), 32); for (int i = 0; i < 9; i++) Torus(r, V(-0.08f + i * 0.02f, 0.15f, -0.12f), 0.066f, 0.003f, Dark, V(0, 0, 90)); Cyl(r, V(0.05f, 0.52f, 0.09f), 0.035f, 0.02f, Paper, V(90, 0, 0), 28); Torus(r, V(0.05f, 0.52f, 0.08f), 0.035f, 0.004f, Steel, V(90, 0, 0)); Rod(r, V(0.05f, 0.52f, 0.077f), V(0.065f, 0.54f, 0.077f), 0.0015f, C(0.6f, 0.1f, 0.08f));
        Tube(r, new[] { V(-0.02f, 0.49f, 0.09f), V(-0.03f, 0.95f, 0.08f), V(-0.12f, 1.4f, 0.02f), V(-0.36f, 1.46f, -0.03f), V(-0.54f, 1.4f, -0.05f), V(-0.58f, 1.24f, -0.05f), V(-0.58f, 1.08f, -0.05f) }, _ => 0.014f, ho, 36, 12); Tube(r, new[] { V(-0.1f, 0.15f, -0.12f), V(-0.2f, 0.18f, -0.12f), V(-0.22f, 0.7f, -0.1f), V(-0.24f, 1.36f, -0.12f), V(-0.38f, 1.44f, -0.13f), V(-0.54f, 1.38f, -0.13f), V(-0.58f, 1.22f, -0.13f), V(-0.58f, 0.95f, -0.13f) }, _ => 0.014f, ho, 40, 12);
    }

    // ---------------------------------------------------------------- 128

    /// <summary>Where pockets get emptied: a stand with three trays, and what people left in them.</summary>
    static void Trays(Node3D r)
    {
        var tr = C(0.35f, 0.38f, 0.4f, 0.9f); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Rod(r, V(a * 0.42f, 0, b * 0.15f), V(a * 0.42f, 0.86f, b * 0.15f), 0.013f, Steel); foreach (float y in new[] { 0.3f, 0.86f }) { Box(r, V(0, y, 0), V(0.88f, 0.02f, 0.34f), Steel); }
        for (int i = 0; i < 3; i++) { float x = (i - 1) * 0.285f; Box(r, V(x, 0.877f, 0), V(0.255f, 0.008f, 0.27f), tr); foreach (int s in new[] { -1, 1 }) { Box(r, V(x + s * 0.127f, 0.9f, 0), V(0.008f, 0.05f, 0.28f), tr); Box(r, V(x, 0.9f, s * 0.136f), V(0.25f, 0.05f, 0.008f), tr); } Box(r, V(x, 0.325f, 0), V(0.255f, 0.03f, 0.27f), tr); }
        const float Y = 0.884f; for (int i = 0; i < 3; i++) Rod(r, V(-0.36f + i * 0.03f, Y, -0.07f), V(-0.31f + i * 0.02f, Y, 0.07f), 0.004f, i == 1 ? C(0.55f, 0.1f, 0.1f) : C(0.12f, 0.16f, 0.4f)); Torus(r, V(0, Y, 0.02f), 0.018f, 0.0015f, Steel); for (int i = 0; i < 4; i++) { float a = 2.4f + i * 0.5f; Rod(r, V(Mathf.Cos(a) * 0.02f, Y, 0.02f + Mathf.Sin(a) * 0.02f), V(Mathf.Cos(a) * 0.072f, Y, 0.02f + Mathf.Sin(a) * 0.072f), 0.0035f, i % 2 == 0 ? Steel : C(0.6f, 0.48f, 0.2f, 0.5f, 0.3f)); }
        for (int i = 0; i < 9; i++) Cyl(r, V(0.24f + i * 5 % 9 * 0.012f, Y + i % 3 * 0.0022f, -0.06f + i * 7 % 9 * 0.013f), 0.0105f, 0.002f, i % 3 == 0 ? C(0.55f, 0.35f, 0.2f, 0.5f, 0.3f) : Steel, null, 20); Tube(r, new[] { V(0.33f, Y, 0.09f), V(0.37f, Y, 0.05f), V(0.36f, Y, 0f), V(0.32f, Y, 0.03f) }, _ => 0.003f, Dark, 14, 6); Cyl(r, V(0.33f, Y + 0.002f, 0.09f), 0.018f, 0.007f, Paper, null, 26);
    }

    static void SpeedSensor(Node3D r)
    {
        var ye = C(0.68f, 0.52f, 0.12f, 0.85f); Cyl(r, V(0, 0.012f, 0), 0.11f, 0.024f, Dark, null, 32); Cyl(r, V(0, 0.75f, 0), 0.025f, 1.48f, ye, null, 24); R(r, V(0, 1.55f, 0), V(0.13f, 0.17f, 0.12f), 0.018f, ye); Cyl(r, V(0.075f, 1.55f, 0), 0.03f, 0.05f, Dark, V(0, 0, 90), 28); Ball(r, V(0.1f, 1.55f, 0), 0.02f, C(0.6f, 0.08f, 0.06f, 0.5f, 0, 0.7f), V(0.4f, 1, 1));
        for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) Rod(r, V(-0.09f + i * 0.063f, 1.44f, s * 0.085f), V(-0.09f + i * 0.063f, 1.67f, s * 0.085f), 0.004f, Steel); Tube(r, new[] { V(0, 1.47f, 0.06f), V(0, 1.2f, 0.09f), V(0, 0.3f, 0.06f), V(-0.04f, 0.02f, 0.14f) }, _ => 0.009f, Dark, 28, 8);
    }

    static void Spanner(Node3D n)
    {
        var mt = C(0.5f, 0.5f, 0.48f, 0.5f, 0.4f); R(n, V(0, 0, 0), V(0.03f, 0.014f, 0.3f), 0.006f, mt); Box(n, V(0, 0.0075f, 0), V(0.014f, 0.002f, 0.24f), C(0.36f, 0.36f, 0.35f, 0.7f, 0.3f)); Torus(n, V(0, 0, -0.175f), 0.026f, 0.0095f, mt); foreach (int s in new[] { -1, 1 }) R(n, V(s * 0.022f, 0, 0.172f), V(0.018f, 0.016f, 0.055f), 0.006f, mt, V(0, s * 12, 0)); R(n, V(0, 0, 0.145f), V(0.055f, 0.016f, 0.02f), 0.006f, mt);
    }
    static void HardHat(Node3D n)
    {
        var ye = C(0.75f, 0.55f, 0.12f, 0.6f); Inst(new SphereMesh { Radius = 0.128f, Height = 0.128f, IsHemisphere = true, RadialSegments = 44, Rings = 14 }, ye, n, V(0, -0.055f, 0), null, V(0.92f, 1, 1.1f)); Torus(n, V(0, -0.054f, 0), 0.131f, 0.008f, ye).Scale = V(0.92f, 1, 1.1f); Ball(n, V(0, -0.056f, -0.115f), 0.085f, ye, V(1.05f, 0.09f, 0.72f));
        foreach (int s in new[] { -1, 0, 1 }) Tube(n, new[] { V(s * 0.032f, -0.02f, -0.138f + Mathf.Abs(s) * 0.004f), V(s * 0.034f, 0.05f, -0.095f), V(s * 0.034f, 0.0765f, 0), V(s * 0.034f, 0.05f, 0.095f), V(s * 0.032f, -0.02f, 0.138f - Mathf.Abs(s) * 0.004f) }, _ => 0.006f, ye, 26, 7); Tube(n, new[] { V(-0.105f, -0.05f, 0), V(-0.07f, -0.13f, -0.02f), V(0, -0.165f, -0.03f), V(0.07f, -0.13f, -0.02f), V(0.105f, -0.05f, 0) }, _ => 0.004f, Dark, 24, 6);
    }
    static void Mug(Node3D n)
    {
        var wh = C(0.85f, 0.84f, 0.8f, 0.5f); Inst(Lathe(new[] { new Vector2(0.001f, -0.047f), new Vector2(0.036f, -0.047f), new Vector2(0.04f, -0.043f), new Vector2(0.04f, 0.045f), new Vector2(0.0385f, 0.0475f), new Vector2(0.0365f, 0.045f), new Vector2(0.0365f, -0.04f), new Vector2(0.001f, -0.04f) }, 40, 1, true), wh, n);
        Tube(n, new[] { V(0.038f, 0.028f, 0), V(0.066f, 0.027f, 0), V(0.069f, -0.012f, 0), V(0.038f, -0.026f, 0) }, _ => 0.0058f, wh, 22, 9); Cyl(n, V(0, -0.028f, 0), 0.0362f, 0.004f, C(0.14f, 0.07f, 0.035f, 0.5f), null, 30); Torus(n, V(0, 0.03f, 0), 0.0402f, 0.0016f, C(0.4f, 0.1f, 0.1f, 0.6f)); Torus(n, V(0, -0.0005f, -0.0402f), 0.013f, 0.0014f, C(0.15f, 0.15f, 0.16f), V(90, 0, 0));
    }
    static void Toolbox(Node3D n)
    {
        var re = C(0.45f, 0.13f, 0.1f, 0.65f); R(n, V(0, -0.03f, 0), V(0.38f, 0.16f, 0.19f), 0.01f, re); Inst(new PrismMesh { Size = V(0.19f, 0.07f, 0.38f) }, re, n, V(0, 0.085f, 0), V(0, 90, 0)); R(n, V(0, 0.052f, 0), V(0.386f, 0.008f, 0.196f), 0.003f, Dark); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.11f, 0.045f, -0.099f), V(0.03f, 0.05f, 0.008f), Steel); foreach (int b in new[] { -1, 1 }) R(n, V(s * 0.175f, -0.095f, b * 0.08f), V(0.04f, 0.04f, 0.04f), 0.008f, Dark); }
        Tube(n, new[] { V(-0.08f, 0.1f, 0), V(-0.075f, 0.155f, 0), V(0.075f, 0.155f, 0), V(0.08f, 0.1f, 0) }, _ => 0.009f, Steel, 20, 9); Box(n, V(0, -0.02f, -0.0958f), V(0.14f, 0.04f, 0.002f), Paper);
    }
    static void Extinguisher(Node3D n)
    {
        var re = C(0.52f, 0.1f, 0.08f, 0.5f); Cyl(n, V(0, -0.02f, 0), 0.085f, 0.36f, re, null, 40); Ball(n, V(0, 0.16f, 0), 0.085f, re, V(1, 0.6f, 1)); Torus(n, V(0, -0.2f, 0), 0.08f, 0.008f, Dark); Cyl(n, V(0, 0.215f, 0), 0.022f, 0.04f, Steel, null, 24); Box(n, V(0, 0.245f, -0.035f), V(0.022f, 0.014f, 0.12f), Dark, V(12, 0, 0)); Box(n, V(0, 0.225f, -0.045f), V(0.018f, 0.01f, 0.1f), Dark, V(-8, 0, 0));
        Cyl(n, V(0.028f, 0.215f, 0), 0.016f, 0.012f, Paper, V(0, 0, 90), 22); Tube(n, new[] { V(0, 0.215f, 0.02f), V(0, 0.22f, 0.1f), V(0.01f, 0.08f, 0.125f), V(0.01f, -0.08f, 0.1f) }, _ => 0.009f, Dark, 26, 9); Rod(n, V(0.01f, -0.08f, 0.1f), V(0.01f, -0.16f, 0.1f), 0.009f, Dark, 0.019f); Inst(new CylinderMesh { TopRadius = 0.0862f, BottomRadius = 0.0862f, Height = 0.13f, RadialSegments = 40, CapTop = false, CapBottom = false }, C(0.78f, 0.75f, 0.66f, 0.9f), n, V(0, 0.01f, 0)); Torus(n, V(0, 0.245f, 0.012f), 0.012f, 0.002f, Steel, V(0, 0, 90));
    }

    // ---------------------------------------------------------------- 129

    static void Vitals(Node3D r)
    {
        var g = C(0.55f, 0.58f, 0.57f, 0.75f); for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5; Rod(r, V(0, 0.09f, 0), V(Mathf.Cos(a) * 0.24f, 0.07f, Mathf.Sin(a) * 0.24f), 0.016f, Steel); Cyl(r, V(Mathf.Cos(a) * 0.24f, 0.03f, Mathf.Sin(a) * 0.24f), 0.03f, 0.022f, Dark, V(90, 40 * i, 0), 20); } Cyl(r, V(0, 0.58f, 0), 0.018f, 1.0f, Steel, null, 20);
        R(r, V(0, 0.72f, 0), V(0.34f, 0.02f, 0.26f), 0.006f, g); for (int i = 0; i < 3; i++) R(r, V(-0.09f + i * 0.09f, 0.75f, 0.02f), V(0.075f, 0.04f, 0.12f), 0.01f, i == 1 ? C(0.35f, 0.5f, 0.55f, 0.9f) : Paper);
        R(r, V(0, 1.2f, 0), V(0.36f, 0.27f, 0.15f), 0.02f, g); Box(r, V(-0.045f, 1.215f, -0.077f), V(0.235f, 0.18f, 0.004f), C(0.01f, 0.03f, 0.025f, 1)); var cols = new[] { C(0.2f, 0.9f, 0.35f, 1, 0, 1), C(0.9f, 0.75f, 0.2f, 1, 0, 1), C(0.3f, 0.6f, 0.95f, 1, 0, 1) };
        for (int k = 0; k < 3; k++) { float y = 1.268f - k * 0.055f; float Y(int i) => k == 0 ? (i % 9 == 4 ? 0.03f : i % 9 == 5 ? -0.013f : 0) : k == 1 ? 0.011f * Mathf.Sin(i * 0.9f) : 0.014f * Mathf.Abs(Mathf.Sin(i * 0.42f)); for (int i = 0; i < 26; i++) Rod(r, V(0.065f - i * 0.0084f, y + Y(i), -0.08f), V(0.065f - (i + 1) * 0.0084f, y + Y(i + 1), -0.08f), 0.0011f, cols[k]); }
        for (int i = 0; i < 4; i++) Cyl(r, V(0.125f, 1.28f - i * 0.045f, -0.08f), 0.013f, 0.014f, i == 3 ? C(0.6f, 0.12f, 0.1f) : Dark, V(90, 0, 0), 20); Tube(r, new[] { V(-0.17f, 1.15f, 0), V(-0.27f, 1.0f, 0.02f), V(-0.24f, 0.6f, 0.05f), V(-0.2f, 0.82f, 0.08f), V(-0.12f, 0.75f, 0.06f) }, _ => 0.006f, Dark, 34, 7);
    }

    /// <summary>Protective suits on hooks, a shelf of masks over them, boots under. 1.7 m wide, hung from y 0.</summary>
    static void Suits(Node3D r, StandardMaterial3D cl)
    {
        var fold = new StandardMaterial3D { AlbedoColor = cl.AlbedoColor.Darkened(0.22f), Roughness = 0.95f, MetallicSpecular = 0 }; Box(r, V(0, 0.02f, -0.015f), V(1.7f, 0.09f, 0.028f), Wood);
        for (int i = 0; i < 3; i++)
        {
            var n = Sub(r, "Suit" + i, V((i - 1) * 0.55f, 0, -0.1f)); Tube(n, new[] { V(0, 0.03f, 0.08f), V(0, 0.03f, 0.0f), V(0, -0.02f, -0.02f), V(0, -0.03f, 0.03f) }, _ => 0.006f, Steel, 14, 7);
            Tube(n, new[] { V(0, -0.03f, 0), V(0, -0.1f, 0), V(0, -0.3f, 0), V(0, -0.62f, 0), V(0, -0.8f, 0) }, t => t < 0.08f ? 0.06f : 0.115f + 0.03f * Mathf.Sin(t * 5), cl, 26, 22).Scale = V(1.35f, 1, 0.62f);
            foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(s * 0.11f, -0.12f, 0), V(s * 0.19f, -0.2f, 0.005f), V(s * 0.205f, -0.45f, -0.005f), V(s * 0.19f, -0.68f, -0.02f) }, t => 0.052f - 0.014f * t, cl, 20, 14); Torus(n, V(s * 0.19f, -0.67f, -0.018f), 0.038f, 0.007f, Dark); Tube(n, new[] { V(s * 0.075f, -0.72f, 0), V(s * 0.085f, -1.0f, -0.005f), V(s * 0.082f, -1.3f, 0.01f) }, t => 0.078f - 0.018f * t, cl, 18, 16); for (int k = 0; k < 3; k++) Tube(n, new[] { V(s * 0.13f, -0.3f - k * 0.14f, -0.055f), V(s * 0.07f, -0.33f - k * 0.13f, -0.086f), V(s * 0.03f, -0.32f - k * 0.14f, -0.088f) }, t => 0.006f * Mathf.Sin(0.4f + t * 2.4f), fold, 10, 7); }
            Ball(n, V(0, -0.765f, 0), 0.13f, cl, V(1.24f, 0.8f, 0.7f));   // the seat: joins the legs to the jacket
            Tube(n, new[] { V(0, -0.1f, -0.069f), V(0, -0.35f, -0.092f), V(0, -0.72f, -0.08f) }, _ => 0.006f, Dark, 16, 6); Ball(n, V(0, -0.075f, 0.01f), 0.095f, cl, V(1, 0.85f, 0.7f)); R(n, V(0, -0.085f, -0.056f), V(0.11f, 0.07f, 0.012f), 0.005f, C(0.08f, 0.1f, 0.1f, 0.35f));
        }
        R(r, V(0, 0.22f, -0.13f), V(1.7f, 0.022f, 0.26f), 0.006f, Steel); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.75f, 0.08f, -0.01f), V(s * 0.75f, 0.21f, -0.22f), 0.008f, Steel);
        for (int i = 0; i < 4; i++) { var m = Sub(r, "Mask" + i, V(-0.6f + i * 0.4f, 0.231f, -0.13f)); Ball(m, V(0, 0.07f, 0), 0.078f, Dark, V(0.95f, 0.9f, 0.85f)); foreach (int s in new[] { -1, 1 }) { Ball(m, V(s * 0.034f, 0.085f, -0.055f), 0.024f, C(0.16f, 0.2f, 0.2f, 0.3f), V(1, 0.95f, 0.45f)); Torus(m, V(s * 0.034f, 0.085f, -0.06f), 0.024f, 0.004f, C(0.2f, 0.2f, 0.2f, 0.8f), V(90, 0, 0)); } Cyl(m, V(0, 0.038f, -0.075f), 0.03f, 0.045f, C(0.33f, 0.36f, 0.3f, 0.8f), V(70, 0, 0), 26); }
    }

    /// <summary>What has got out of the mounds and up the wall: runners, shelves of fungus, damp. About 2.4 m wide, standing on y 0.</summary>
    static void Creep(Node3D r)
    {
        var rng = new Random(1290); float F() => (float)rng.NextDouble(); var ve = C(0.4f, 0.16f, 0.14f, 0.6f); var fl = C(0.5f, 0.3f, 0.24f, 0.75f); var sh = C(0.62f, 0.52f, 0.32f, 0.95f); var un = C(0.75f, 0.68f, 0.5f, 1); var damp = C(0.33f, 0.33f, 0.24f, 1);
        for (int i = 0; i < 7; i++) Ball(r, V(-0.9f + i * 0.3f, 0.35f + F() * 0.7f, 0), 0.28f + F() * 0.2f, damp, V(1, 1.2f, 0.012f));
        for (int i = 0; i < 13; i++)
        {
            float x = -0.95f + i * 0.158f, top = 0.7f + F() * 1.3f, w = 0; var p = new Vector3[9]; for (int k = 0; k < 9; k++) { float t = k / 8f; w += (F() - 0.5f) * 0.16f; p[k] = V(x + w, t * top, -0.012f - 0.02f * (1 - t)); }
            Tube(r, p, t => 0.024f * (1 - t * 0.85f), i % 2 == 0 ? ve : fl, 34, 9);
            foreach (int k in new[] { 3, 5 }) { float d = F() < 0.5f ? -1 : 1; Tube(r, new[] { p[k], p[k] + V(d * 0.09f, 0.07f, 0.004f), p[k] + V(d * 0.17f, 0.1f + F() * 0.1f, 0.008f) }, t => 0.01f * (1 - t * 0.8f), ve, 12, 7); }
            if (i % 2 == 0) for (int k = 0; k < 2 + i % 3; k++) { var a = p[2 + k * 2] + V((F() - 0.5f) * 0.06f, 0, 0); float q = 0.05f + F() * 0.06f; Ball(r, a, q, sh, V(1.25f, 0.24f, 0.95f)); Ball(r, a + V(0, -0.006f, 0), q * 0.93f, un, V(1.25f, 0.2f, 0.95f)); Torus(r, a + V(0, 0.004f, 0), q * 0.72f, 0.0035f, fl).Scale = V(1.25f, 1, 0.95f); }
        }
        for (int i = 0; i < 9; i++) Blob(r, V(-1 + F() * 2, 0.03f, -0.05f - F() * 0.14f), 0.05f + F() * 0.06f, fl, V(1.2f, 0.7f, 1), i, 0.2f, 9, 12);
    }

    // ---------------------------------------------------------------- 131

    static void Balls(Node3D r)
    {
        var c = new[] { C(0.62f, 0.72f, 0.2f, 1), C(0.65f, 0.2f, 0.15f, 0.9f), C(0.2f, 0.38f, 0.6f, 0.9f), C(0.85f, 0.83f, 0.78f, 0.9f) }; var w = C(0.3f, 0.32f, 0.33f, 0.6f, 0.3f);
        foreach (var (y, d) in new[] { (0.012f, 0.17f), (0.13f, 0.19f), (0.25f, 0.205f), (0.36f, 0.22f) }) Torus(r, V(0, y, 0), d, 0.005f, w); for (int i = 0; i < 18; i++) { float a = i * Mathf.Tau / 18; Rod(r, V(Mathf.Cos(a) * 0.17f, 0.012f, Mathf.Sin(a) * 0.17f), V(Mathf.Cos(a) * 0.22f, 0.36f, Mathf.Sin(a) * 0.22f), 0.0035f, w); }
        void B(Vector3 at, int k) { BallHi(r, at, 0.05f, c[k]); Torus(r, at, 0.0495f, 0.0018f, c[3], V(30 * k, 0, 40)); } for (int i = 0; i < 12; i++) { float a = i * 2.4f; B(V(Mathf.Cos(a) * (0.05f + i % 3 * 0.03f), 0.06f + i * 0.022f, Mathf.Sin(a) * (0.05f + i % 3 * 0.03f)), i % 4); }
        foreach (var (x, z, k) in new[] { (0.42f, 0.2f, 0), (0.55f, -0.25f, 1), (0.3f, -0.42f, 2) }) B(V(x, 0.05f, z), k);
    }

    /// <summary>A cloth play tunnel along x on its hoops, 1.2 m long.</summary>
    static void Tunnel(Node3D r)
    {
        var c = new[] { C(0.6f, 0.22f, 0.16f, 1), C(0.72f, 0.58f, 0.2f, 1), C(0.22f, 0.4f, 0.58f, 1) }; const int N = 6; for (int i = 0; i < N; i++) { var m = (StandardMaterial3D)c[i % 3].Duplicate(); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; float x = -0.5f + i * 0.2f; Inst(Lathe(new[] { new Vector2(0.27f, -0.1f), new Vector2(0.255f, -0.04f), new Vector2(0.252f, 0), new Vector2(0.255f, 0.04f), new Vector2(0.27f, 0.1f) }, 40, 1, true), m, r, V(x, 0.275f, 0), V(0, 0, 90)); }
        for (int i = 0; i <= N; i++) Torus(r, V(-0.6f + i * 0.2f, 0.275f, 0), 0.271f, 0.0065f, Dark, V(0, 0, 90));
    }

    static void Clipboard(Node3D r)
    {
        R(r, V(0, 0, -0.006f), V(0.24f, 0.34f, 0.008f), 0.003f, Wood); Box(r, V(0, -0.01f, -0.0128f), V(0.21f, 0.29f, 0.0016f), Paper); R(r, V(0, 0.152f, -0.017f), V(0.11f, 0.028f, 0.014f), 0.005f, Steel); Tube(r, new[] { V(-0.03f, 0.16f, -0.014f), V(0, 0.185f, -0.014f), V(0.03f, 0.16f, -0.014f) }, _ => 0.003f, Steel, 12, 6); Cyl(r, V(0, 0.19f, -0.01f), 0.007f, 0.018f, Steel, V(90, 0, 0), 14);
        // hour by hour, both seen, both seen; the last three empty
        var ink = C(0.1f, 0.14f, 0.35f, 1); for (int i = 0; i < 12; i++) { float y = 0.105f - i * 0.02f; Box(r, V(0, y - 0.009f, -0.0142f), V(0.19f, 0.0009f, 0.0006f), Dark); if (i < 9) foreach (float x in new[] { -0.02f, 0.05f }) { Rod(r, V(-x + 0.004f, y, -0.0143f), V(-x, y - 0.005f, -0.0143f), 0.0009f, ink); Rod(r, V(-x, y - 0.005f, -0.0143f), V(-x - 0.01f, y + 0.006f, -0.0143f), 0.0009f, ink); } Box(r, V(0.078f, y, -0.0142f), V(0.022f, 0.005f, 0.0006f), Dark); }
        Tube(r, new[] { V(-0.115f, 0.15f, -0.012f), V(-0.15f, -0.02f, -0.012f), V(-0.145f, -0.14f, -0.012f) }, _ => 0.0022f, Dark, 16, 6); Rod(r, V(-0.145f, -0.14f, -0.012f), V(-0.14f, -0.25f, -0.012f), 0.0045f, C(0.12f, 0.16f, 0.4f));
    }

    // ---------------------------------------------------------------- 132

    /// <summary>A magnifier lamp on a jointed arm, clamped at the origin, its glass 0.75 m to -x at 0.34 above.</summary>
    static void Loupe(Node3D r)
    {
        var w = C(0.72f, 0.7f, 0.64f, 0.7f); R(r, V(0, 0.02f, 0), V(0.09f, 0.04f, 0.09f), 0.01f, w); Cyl(r, V(0, 0.06f, 0), 0.016f, 0.06f, Steel, null, 20); foreach (float z in new[] { -0.013f, 0.013f }) { Rod(r, V(0, 0.09f, z), V(-0.2f, 0.52f, z), 0.0055f, w); Rod(r, V(-0.2f, 0.52f, z), V(-0.62f, 0.37f, z), 0.0055f, w); } foreach (var p in new[] { V(0, 0.09f, 0), V(-0.2f, 0.52f, 0), V(-0.62f, 0.37f, 0) }) Cyl(r, p, 0.018f, 0.04f, Dark, V(90, 0, 0), 24);
        for (int i = 0; i < 10; i++) Torus(r, V(-0.05f - i * 0.008f, 0.23f + i * 0.0172f, 0.024f), 0.007f, 0.0013f, Steel, V(0, 0, 25)); Torus(r, V(-0.75f, 0.34f, 0), 0.095f, 0.02f, w); Torus(r, V(-0.75f, 0.326f, 0), 0.088f, 0.008f, C(1f, 0.97f, 0.88f, 1, 0, 1)); Inst(new SphereMesh { Radius = 0.08f, Height = 0.16f, RadialSegments = 36 }, Glass(0.14f), r, V(-0.75f, 0.34f, 0), null, V(1, 0.14f, 1)); Rod(r, V(-0.62f, 0.37f, 0), V(-0.66f, 0.35f, 0), 0.01f, w);
    }

    static void StepStool(Node3D r)
    {
        foreach (int s in new[] { -1, 1 }) { R(r, V(s * 0.2f, 0.24f, 0.09f), V(0.028f, 0.48f, 0.2f), 0.006f, Wood); R(r, V(s * 0.2f, 0.12f, -0.11f), V(0.028f, 0.24f, 0.2f), 0.006f, Wood); } R(r, V(0, 0.49f, 0.08f), V(0.47f, 0.028f, 0.24f), 0.01f, Wood); R(r, V(0, 0.25f, -0.12f), V(0.47f, 0.028f, 0.22f), 0.01f, Wood); foreach (var (y, z) in new[] { (0.507f, 0.08f), (0.267f, -0.12f) }) Box(r, V(0, y, z), V(0.4f, 0.005f, 0.13f), C(0.16f, 0.16f, 0.17f, 1)); Rod(r, V(-0.2f, 0.14f, 0.1f), V(0.2f, 0.14f, 0.1f), 0.011f, Wood);
    }

    /// <summary>A transit case standing open: foam cut for eight, two of them home.</summary>
    static void Packing(Node3D r)
    {
        var al = C(0.45f, 0.47f, 0.49f, 0.6f, 0.3f); var fo = C(0.11f, 0.115f, 0.125f, 1); R(r, V(0, 0.15f, 0), V(0.8f, 0.3f, 0.46f), 0.016f, al); R(r, V(0, 0.297f, 0), V(0.75f, 0.02f, 0.41f), 0.006f, fo); var l = Sub(r, "Lid", V(0, 0.31f, 0.235f)); l.RotationDegrees = V(12, 0, 0); R(l, V(0, 0.23f, 0.04f), V(0.8f, 0.46f, 0.08f), 0.016f, al); for (int x = 0; x < 9; x++) for (int y = 0; y < 5; y++) Ball(l, V(-0.33f + x * 0.0825f, 0.06f + y * 0.085f, 0.0f), 0.034f, fo, V(1, 1, 0.55f));
        for (int i = 0; i < 8; i++) { var at = V(-0.27f + i % 4 * 0.18f, 0.3095f, (i / 4 - 0.5f) * 0.18f); if (i is 1 or 6) { var t = AnnexModels.Make(i == 1 ? "desert132a" : "desert132c"); if (t != null) { t.Position = at + V(0, -0.004f, 0); r.AddChild(t); } } else Cyl(r, at, 0.055f, 0.003f, C(0.035f, 0.035f, 0.04f, 1), V(0, 30, 0), 3); }
        foreach (int s in new[] { -1, 1 }) { foreach (int b in new[] { -1, 1 }) foreach (float y in new[] { 0.025f, 0.275f }) Ball(r, V(s * 0.385f, y, b * 0.215f), 0.03f, Steel); Box(r, V(s * 0.22f, 0.27f, -0.236f), V(0.05f, 0.07f, 0.012f), Steel); Tube(r, new[] { V(s * 0.402f, 0.17f, -0.07f), V(s * 0.43f, 0.15f, -0.05f), V(s * 0.43f, 0.15f, 0.05f), V(s * 0.402f, 0.17f, 0.07f) }, _ => 0.009f, Dark, 18, 9); } Box(r, V(0, 0.15f, -0.2325f), V(0.2f, 0.09f, 0.004f), Paper);
    }

    // ---------------------------------------------------------------- 133

    /// <summary>Steel shelving with the counted stock: waxed bundles, a gauge set, a cash tin for the ones that came loose. 0.9 m wide.</summary>
    static void Shelf133(Node3D r)
    {
        var fr = C(0.3f, 0.33f, 0.36f, 0.65f, 0.25f); var wax = C(0.68f, 0.63f, 0.5f, 0.85f); var st = C(0.55f, 0.45f, 0.28f, 1); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { Box(r, V(a * 0.44f, 0.9f, b * 0.17f), V(0.03f, 1.8f, 0.03f), fr); for (int k = 0; k < 9; k++) Cyl(r, V(a * 0.4555f, 0.15f + k * 0.19f, b * 0.17f), 0.006f, 0.002f, Dark, V(0, 0, 90), 10); } for (int i = 0; i < 4; i++) R(r, V(0, 0.12f + i * 0.5f, 0), V(0.9f, 0.025f, 0.37f), 0.004f, fr); Rod(r, V(-0.44f, 0.15f, 0.186f), V(0.44f, 1.6f, 0.186f), 0.006f, fr); Rod(r, V(0.44f, 0.15f, 0.186f), V(-0.44f, 1.6f, 0.186f), 0.006f, fr);
        void Bundle(float x, float y, float z, float h, float yaw) { var n = Sub(r, "Bundle", V(x, y, z)); n.RotationDegrees = V(0, yaw, 0); R(n, V(0, h / 2, 0), V(0.15f, h, 0.22f), 0.008f, wax); Torus(n, V(0, h / 2, 0), 0.1f, 0.003f, st, V(0, 0, 90)).Scale = V(1, h * 5.1f, 1.12f); Box(n, V(0, h + 0.002f, 0), V(0.003f, 0.004f, 0.222f), st); Box(n, V(0, h * 0.5f, -0.1115f), V(0.07f, Mathf.Min(0.05f, h * 0.6f), 0.002f), Paper); }
        for (int i = 0; i < 5; i++) { Bundle(-0.34f + i * 0.17f, 0.1325f, 0, 0.13f + i * 7 % 4 * 0.06f, i * 3 - 6); if (i != 2) Bundle(-0.34f + i * 0.17f, 0.6325f, 0.01f, 0.1f + i * 5 % 3 * 0.07f, 5 - i * 4); }
        R(r, V(-0.22f, 1.18f, 0), V(0.32f, 0.095f, 0.22f), 0.008f, C(0.2f, 0.26f, 0.22f, 0.7f)); Tube(r, new[] { V(-0.27f, 1.23f, 0), V(-0.265f, 1.262f, 0), V(-0.175f, 1.262f, 0), V(-0.17f, 1.23f, 0) }, _ => 0.005f, Steel, 16, 8); Box(r, V(-0.22f, 1.19f, -0.112f), V(0.03f, 0.03f, 0.004f), Steel);
        R(r, V(0.2f, 1.145f, 0), V(0.36f, 0.022f, 0.2f), 0.006f, Wood); for (int i = 0; i < 7; i++) Cyl(r, V(0.05f + i * 0.05f, 1.19f, 0), 0.007f + i * 0.0025f, 0.075f, Steel, null, 24); R(r, V(0.1f, 1.655f, 0), V(0.5f, 0.05f, 0.28f), 0.01f, C(0.4f, 0.36f, 0.27f, 0.95f)); R(r, V(0.08f, 1.7f, 0.01f), V(0.46f, 0.04f, 0.27f), 0.01f, C(0.3f, 0.34f, 0.37f, 0.95f), V(0, 4, 0));
    }

    // ---------------------------------------------------------------- 134

    static void Star(Node3D r, Vector3 at, float s, Material m, float yaw, float thick = 0.02f)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); Vector3 P(int i) { float a = i * Mathf.Pi / 5, d = i % 2 == 0 ? s : s * 0.45f; return V(Mathf.Sin(a) * d, Mathf.Cos(a) * d, 0); }
        foreach (int f in new[] { -1, 1 }) for (int i = 0; i < 10; i++) { Vector3 a = V(0, 0, f * thick), b = P(i), c = P(i + 1); if ((b - a).Cross(c - a).Z * f > 0) (b, c) = (c, b); st.AddVertex(a); st.AddVertex(b); st.AddVertex(c); }
        st.GenerateNormals(); Inst(st.Commit(), m, r, at, V(0, yaw, 0));
    }

    /// <summary>Felt stars and a moon on threads over the bed; each has a small bell in it, so she knows when they turn.</summary>
    static void Mobile(Node3D r)
    {
        var c = new[] { C(0.8f, 0.68f, 0.4f, 1), C(0.55f, 0.62f, 0.72f, 1), C(0.76f, 0.56f, 0.6f, 1), C(0.8f, 0.78f, 0.72f, 1) }; var th = C(0.7f, 0.68f, 0.62f, 1); Cyl(r, V(0, -0.01f, 0), 0.04f, 0.02f, Wood, null, 28); Rod(r, V(0, -0.02f, 0), V(0, -0.22f, 0), 0.0015f, th); foreach (float a in new[] { 0.3f, 1.87f }) Rod(r, V(Mathf.Cos(a) * -0.26f, -0.22f, Mathf.Sin(a) * -0.26f), V(Mathf.Cos(a) * 0.26f, -0.22f, Mathf.Sin(a) * 0.26f), 0.006f, Wood);
        for (int i = 0; i < 4; i++) { float a = 0.3f + i * 1.5708f, y = -0.38f - i % 3 * 0.07f; var p = V(Mathf.Cos(a) * 0.25f, y, Mathf.Sin(a) * 0.25f); Rod(r, p with { Y = -0.22f }, p, 0.0012f, th); Star(r, p + V(0, -0.055f, 0), 0.06f, c[i], i * 50); Ball(r, p + V(0, -0.13f, 0), 0.008f, Steel); }
        Rod(r, V(0, -0.22f, 0), V(0, -0.42f, 0), 0.0012f, th); Tube(r, new[] { V(0.03f, -0.42f, 0), V(-0.035f, -0.44f, 0), V(-0.055f, -0.49f, 0), V(-0.035f, -0.54f, 0), V(0.03f, -0.56f, 0) }, t => 0.003f + 0.02f * Mathf.Sin(t * Mathf.Pi), c[3], 28, 12);
    }

    static void TeaSet(Node3D r)
    {
        var a = C(0.82f, 0.7f, 0.72f, 0.7f); var b = C(0.7f, 0.76f, 0.82f, 0.7f); Cyl(r, V(0, 0.006f, 0), 0.17f, 0.012f, Wood, null, 44); Torus(r, V(0, 0.013f, 0), 0.165f, 0.006f, Wood); Teapot(r, V(0, 0.012f, 0.03f), b, 0.8f); foreach (var (x, z, m) in new[] { (-0.09f, -0.07f, a), (0.09f, -0.07f, b) }) Saucer(r, V(x, 0.012f, z), m, C(0.5f, 0.33f, 0.2f, 0.6f)); Saucer(r, V(-0.28f, 0, -0.08f), a, C(0.5f, 0.33f, 0.2f, 0.6f)); Ball(r, V(0.26f, 0.018f, 0.02f), 0.035f, C(0.72f, 0.5f, 0.3f, 1), V(1, 0.5f, 1)); for (int i = 0; i < 5; i++) Ball(r, V(0.26f + Mathf.Cos(i * 1.26f) * 0.016f, 0.033f, 0.02f + Mathf.Sin(i * 1.26f) * 0.016f), 0.004f, Dark);
    }

    /// <summary>Pictures for fingers: thick felt shapes sewn on a cloth strip. 1.6 x 0.42 m.</summary>
    static void Felt(Node3D r, int k)
    {
        var g = C(0.4f, 0.52f, 0.36f, 1); var br = C(0.45f, 0.32f, 0.22f, 1); var ye = C(0.82f, 0.66f, 0.3f, 1); var re = C(0.62f, 0.3f, 0.28f, 1); var bl = C(0.42f, 0.52f, 0.66f, 1); var wh = C(0.84f, 0.82f, 0.77f, 1); R(r, V(0, 0, -0.005f), V(1.6f, 0.42f, 0.01f), 0.004f, k == 0 ? C(0.6f, 0.62f, 0.62f, 1) : C(0.68f, 0.6f, 0.5f, 1)); foreach (int s in new[] { -1, 1 }) Rod(r, V(-0.8f, s * 0.205f, -0.011f), V(0.8f, s * 0.205f, -0.011f), 0.004f, wh);
        void F(float x, float y, float w, float h, Material m, float rot = 0) => R(r, V(x, y, -0.018f), V(w, h, 0.02f), 0.009f, m, V(0, 0, rot)); void D(float x, float y, float d, Material m, float sy = 1) => Ball(r, V(x, y, -0.01f), d, m, V(1, sy, 18f / 100 / Mathf.Max(d, 0.05f) * 0.1f));
        if (k == 0) { F(0, -0.165f, 1.5f, 0.05f, g); F(-0.45f, -0.06f, 0.22f, 0.17f, wh); foreach (int s in new[] { -1, 1 }) F(-0.45f + s * 0.062f, 0.055f, 0.17f, 0.035f, re, -s * 38); F(-0.45f, -0.095f, 0.055f, 0.095f, br); D(0.62f, 0.09f, 0.065f, ye); for (int i = 0; i < 8; i++) { float a = i * 45; F(0.62f + Mathf.Cos(Mathf.DegToRad(a)) * 0.1f, 0.09f + Mathf.Sin(Mathf.DegToRad(a)) * 0.1f, 0.04f, 0.014f, ye, a); } F(-0.05f, -0.08f, 0.035f, 0.14f, br); foreach (var (x, y, d) in new[] { (-0.05f, 0.07f, 0.085f), (-0.11f, 0.03f, 0.06f), (0.01f, 0.03f, 0.06f) }) D(x, y, d, g); foreach (var (x, y, d) in new[] { (0.24f, 0.12f, 0.05f), (0.3f, 0.13f, 0.06f), (0.37f, 0.12f, 0.045f) }) D(x, y, d, wh, 0.7f); for (int i = 0; i < 4; i++) { F(0.2f + i * 0.1f, -0.11f, 0.01f, 0.07f, br); D(0.2f + i * 0.1f, -0.06f, 0.024f, i % 2 == 0 ? re : ye); } }
        else { for (int i = 0; i < 9; i++) F(-0.68f + i * 0.17f, -0.16f + i % 2 * 0.012f, 0.17f, 0.04f, bl, i % 2 == 0 ? 10 : -10); D(-0.42f, 0f, 0.13f, bl, 0.55f); foreach (int s in new[] { -1, 1 }) F(-0.24f, 0.03f + s * 0.025f, 0.09f, 0.03f, bl, s * 35); D(-0.5f, 0.02f, 0.008f, Dark); F(0.12f, -0.08f, 0.26f, 0.06f, re); F(0.12f, 0.05f, 0.012f, 0.2f, br); F(0.18f, 0.06f, 0.09f, 0.13f, wh); for (int i = 0; i < 3; i++) Star(r, V(-0.05f - i * 0.13f, 0.14f - i % 2 * 0.03f, -0.012f), 0.032f, ye, 0, 0.012f); D(0.58f, 0.03f, 0.1f, ye); D(0.55f, 0.05f, 0.09f, C(0.68f, 0.6f, 0.5f, 1)); }
    }

    // ---------------------------------------------------------------- 135

    static void HoseReel(Node3D r)
    {
        var re = C(0.5f, 0.12f, 0.1f, 0.7f); var ho = C(0.14f, 0.15f, 0.13f, 0.95f); Box(r, V(0, 0, -0.01f), V(0.3f, 0.5f, 0.02f), Steel); Cyl(r, V(0, 0, -0.13f), 0.05f, 0.24f, Steel, V(90, 0, 0), 28); foreach (float z in new[] { -0.05f, -0.21f }) { Torus(r, V(0, 0, z), 0.29f, 0.013f, re, V(90, 0, 0)); for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5; Rod(r, V(0, 0, z), V(Mathf.Cos(a) * 0.285f, Mathf.Sin(a) * 0.285f, z), 0.01f, re); } }
        for (int i = 0; i < 6; i++) { Torus(r, V(0, 0, -0.07f - i * 0.024f), 0.2f, 0.013f, ho, V(90, 0, 0)); Torus(r, V(0, 0, -0.082f - i * 0.0235f), 0.222f, 0.013f, ho, V(90, 0, 0)); } Tube(r, new[] { V(0.222f, 0, -0.13f), V(0.23f, -0.2f, -0.14f), V(0.21f, -0.55f, -0.13f), V(0.1f, -0.62f, -0.12f), V(0.06f, -0.45f, -0.12f) }, _ => 0.013f, ho, 32, 10); Rod(r, V(0.06f, -0.45f, -0.12f), V(0.05f, -0.3f, -0.12f), 0.012f, Steel, 0.02f); Rod(r, V(0.2f, 0.12f, -0.22f), V(0.2f, 0.12f, -0.29f), 0.01f, Dark);
    }

    /// <summary>The extraction: a hood over the growth and a ribbed duct along +z to the back wall, 5.1 m. Hangs from y 0.</summary>
    static void Duct(Node3D r)
    {
        var g = C(0.45f, 0.47f, 0.48f, 0.65f, 0.25f); const float Y = -0.24f, L = 5.1f; Cyl(r, V(0, Y, L / 2), 0.16f, L, g, V(90, 0, 0), 36); for (int i = 0; i < 11; i++) Torus(r, V(0, Y, 0.2f + i * 0.48f), 0.162f, 0.009f, g, V(90, 0, 0)); Ball(r, V(0, Y, 0), 0.165f, g); Cyl(r, V(0, Y - 0.14f, 0), 0.15f, 0.16f, g, null, 36); Inst(Lathe(new[] { new Vector2(0.15f, 0.2f), new Vector2(0.52f, 0), new Vector2(0.52f, -0.05f), new Vector2(0.5f, -0.05f), new Vector2(0.5f, 0), new Vector2(0.14f, 0.19f) }, 48, 1, true), g, r, V(0, Y - 0.42f, 0));
        for (int i = -4; i <= 4; i++) { float h = Mathf.Sqrt(0.25f - i * i * 0.0121f); Rod(r, V(i * 0.11f, Y - 0.445f, -h), V(i * 0.11f, Y - 0.445f, h), 0.005f, Dark); } foreach (float z in new[] { 1.2f, 2.9f, 4.4f }) foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.165f, Y, z), V(s * 0.165f, 0, z), 0.006f, Steel); R(r, V(0, Y, L - 0.62f), V(0.42f, 0.4f, 0.44f), 0.02f, g); Box(r, V(0, Y, L - 0.842f), V(0.2f, 0.1f, 0.004f), C(0.7f, 0.55f, 0.13f, 0.9f));
    }
}
