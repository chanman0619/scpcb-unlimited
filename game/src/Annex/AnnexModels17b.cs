using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>The finer work on SCP-141 to 145's models, and on the toy truck (see AnnexModels17).</summary>
public static class AnnexModels17b
{
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Blade => C(0.36f, 0.35f, 0.36f, 0.5f, 0.25f);
    static StandardMaterial3D Hemp => C(0.55f, 0.45f, 0.29f, 1f);
    static StandardMaterial3D HempDark => C(0.42f, 0.33f, 0.2f, 1f);
    static StandardMaterial3D Wood => AnnexKit.Mat("wood.jpg");

    public static void Detail(string name, Node3D r)
    {
        switch (name)
        {
            case "truck137": Truck(r); return;
            case "page140": Page(r); return;
            case "safe141": Safe(r); return;
            case "codex141": Codex(r); return;
            case "ink141": Ink(r); return;
            case "shelves141": Shelves(r); return;
            case "slot142": Slot(r); return;
            case "stool142": Stool(r); return;
            case "clock142": Clock(r); return;
            case "sofa142": Sofa(r); return;
            case "tree143_0": Tree(r, 0); return;
            case "tree143_1": Tree(r, 1); return;
            case "tree143_2": Tree(r, 2); return;
            case "fan143": Fan(r); return;
            case "hut143": Hut(r); return;
            case "forge143": Forge(r); return;
            case "bench143": Bench(r, true); return;
            case "bench144": Bench(r, false); return;
            case "sword143": Sword(r); return;
            case "knife141": Knife(r); return;
            case "suit143": Suit(r); return;
            case "armour143": Armour(r); return;
            case "locker143": Locker(r); return;
            case "gauge143": Gauge(r); return;
            case "coil144": Coil(r); return;
            case "mount144": Mount(r); return;
            case "ring144": Ring(r); return;
            case "oxygen144": Oxygen(r); return;
            case "gloves144": Gloves(r); return;
            case "phone145": Phone(r); return;
            case "case145": Case(r); return;
            case "audio145": Audio(r); return;
            case "foam145": Foam(r); return;
        }
    }

    /// <summary>SCP-115's toy at nine times the size: what you'd only see once it's as big as a truck.</summary>
    static void Truck(Node3D r) => On(r, "", n =>
    {
        var y = C(0.7f, 0.46f, 0.04f, 0.6f); var bk = C(0.07f, 0.07f, 0.075f, 0.8f); var or = C(0.85f, 0.4f, 0.08f, 0.4f, 0, 0.4f);
        foreach (int s in new[] { -1, 1 })
        {
            for (int i = 0; i < 3; i++) RBox(n, V(s * 0.63f, 0.42f + i * 0.13f, -1.36f), V(0.05f, 0.02f, 0.2f), 0.006f, bk); foreach (float yy in new[] { 0.72f, 1.05f }) Cyl(n, V(s * 0.6f, yy, -0.795f), 0.017f, 0.07f, Steel, null, 12); Rod(n, V(s * 0.56f, 1.17f, -0.77f), V(s * 0.56f, 1.5f, -0.77f), 0.012f, Steel); RBox(n, V(s * 0.5f, 0.98f, -1.445f), V(0.09f, 0.045f, 0.02f), 0.008f, or);
            Rod(n, V(s * 0.04f, 1.2f, -1.2f), V(s * 0.3f, 1.27f, -1.21f), 0.008f, bk); foreach (int t in new[] { -1, 1 }) BoltZ(n, V(s * 0.3f, 0.77f + t * 0.17f, -1.448f), 0.011f, Steel); RBox(n, V(s * 0.47f, 0.495f, -1.532f), V(0.08f, 0.06f, 0.012f), 0.008f, C(0.6f, 0.07f, 0.05f, 0.5f));
        }
        for (int i = 0; i < 5; i++) Ball(n, V(-0.4f + i * 0.2f, 1.65f, -1.28f), 0.026f, or, V(1.3f, 0.7f, 1)); RBox(n, V(0, 0.5f, -1.533f), V(0.28f, 0.09f, 0.012f), 0.006f, C(0.85f, 0.83f, 0.76f, 0.7f)); Lines(n, V(0, 0.5f, -1.5405f), 0.22f, 1, 0.09f, bk, 4, 0.003f);
    });

    static void Page(Node3D r) => On(r, "", n => { var c = C(0.6f, 0.57f, 0.49f, 1f); foreach (float z in new[] { -0.049f, 0.05f }) Rod(n, V(-0.104f, 0.0017f, z), V(0.104f, 0.0017f, z), 0.0008f, c); for (int i = 0; i < 9; i++) Box(n, V(0.004f * (i % 3 - 1), 0.0022f, -0.115f + i * 0.0125f), V(0.15f - i * i % 5 * 0.012f, 0.0002f, 0.0024f), C(0.76f, 0.73f, 0.65f, 1f)); Cyl(n, V(-0.055f, 0.0022f, 0.095f), 0.02f, 0.0002f, C(0.72f, 0.64f, 0.48f, 1f), null, 22); });   // the ghost of the lines that were on it, two folds, a stain

    // ---------------------------------------------------------------- 141

    static void Safe(Node3D r)
    {
        var g = C(0.18f, 0.215f, 0.2f, 0.7f); On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) { BoltZ(n, V(s * 0.33f, -0.285f + i * 0.19f, -0.064f), 0.012f, Dark); if (i < 3) BoltZ(n, V(-0.19f + i * 0.19f, s * 0.33f, -0.064f), 0.012f, Dark); } foreach (int s in new[] { -1, 1 }) Cyl(n, V(0.303f, s * 0.2f, -0.071f), 0.013f, 0.11f, Steel, null, 16); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Ball(n, V(0.303f, s * 0.2f + t * 0.058f, -0.071f), 0.014f, Brass);
        });
        On(r, "Leaf", d =>
        {
            // a raised border, a maker's plate, numbers round the dial, bolts in the edge, scratches from somebody's drill
            foreach (int s in new[] { -1, 1 }) { RBox(d, V(-0.3f, s * 0.245f, -0.047f), V(0.5f, 0.014f, 0.01f), 0.004f, g); RBox(d, V(-0.3f + s * 0.245f, 0, -0.047f), V(0.014f, 0.476f, 0.01f), 0.004f, g); foreach (int t in new[] { -1, 1 }) BoltZ(d, V(-0.3f + s * 0.218f, t * 0.218f, -0.049f), 0.009f, Steel); } RBox(d, V(-0.3f, 0.185f, -0.0465f), V(0.17f, 0.045f, 0.006f), 0.002f, Brass); Lines(d, V(-0.3f, 0.194f, -0.0499f), 0.14f, 2, 0.017f, Dark, 141);
            Torus(d, V(-0.3f, 0.06f, -0.0505f), 0.067f, 0.006f, Brass, V(90, 0, 0)); Box(d, V(-0.3f, 0.133f, -0.048f), V(0.006f, 0.014f, 0.006f), C(0.6f, 0.1f, 0.08f, 0.8f)); for (int i = 0; i < 18; i++) { float a = i * Mathf.Tau / 18; Rod(d, V(-0.3f + Mathf.Cos(a) * 0.0303f, 0.06f + Mathf.Sin(a) * 0.0303f, -0.082f), V(-0.3f + Mathf.Cos(a) * 0.0303f, 0.06f + Mathf.Sin(a) * 0.0303f, -0.069f), 0.0018f, Steel); } Cyl(d, V(-0.3f, 0.06f, -0.0855f), 0.012f, 0.004f, Steel, V(90, 0, 0), 20); Torus(d, V(-0.3f, -0.12f, -0.0465f), 0.03f, 0.006f, Brass, V(90, 0, 0)); Ball(d, V(-0.3f, -0.12f, -0.079f), 0.015f, Steel, V(1, 1, 0.6f));
            for (int i = 0; i < 3; i++) Cyl(d, V(-0.585f, -0.16f + i * 0.16f, -0.02f), 0.011f, 0.022f, Steel, V(0, 0, 90), 16); foreach (int s in new[] { -1, 1 }) RBox(d, V(-0.022f, s * 0.2f, -0.0465f), V(0.06f, 0.07f, 0.007f), 0.003f, g); var q = new Random(141); for (int i = 0; i < 9; i++) { float x = -0.42f + (float)q.NextDouble() * 0.12f, y = 0.02f + (float)q.NextDouble() * 0.1f; Rod(d, V(x, y, -0.0452f), V(x + 0.02f + (float)q.NextDouble() * 0.02f, y + 0.012f, -0.0452f), 0.0011f, Steel, 0.0004f); } RBox(d, V(-0.3f, 0, 0.007f), V(0.5f, 0.5f, 0.014f), 0.003f, g);
        });
    }

    static void Codex(Node3D r) => On(r, "", n =>
    {
        var dk = C(0.13f, 0.055f, 0.035f, 0.9f); var gold = C(0.6f, 0.47f, 0.2f, 0.6f, 0.25f); var pg = C(0.66f, 0.58f, 0.43f, 0.95f); float y = 0.0518f, cx = 0.004f;
        // blind-tooled borders, a row of flowers, the pans' chains, gilding on the bands; leaves gone wavy, tabs, a seal on a ribbon
        foreach (int s in new[] { -1, 1 }) { foreach (var (o, m) in new[] { (0f, gold), (0.012f, dk) }) { Rod(n, V(cx - 0.054f, y, s * (0.138f - o)), V(cx + 0.054f, y, s * (0.138f - o)), 0.0011f, m); Rod(n, V(cx + s * (0.096f - o), y, -0.09f), V(cx + s * (0.096f - o), y, 0.09f), 0.0011f, m); } for (int i = 0; i < 7; i++) { var c = V(cx + s * 0.09f, y, -0.075f + i * 0.025f); Ball(n, c, 0.0032f, gold, V(1, 0.35f, 1)); } for (int k = -1; k <= 1; k++) Rod(n, V(cx + s * 0.047f, 0.0558f, -0.034f), V(cx + s * 0.047f + k * 0.013f, 0.0555f, -0.012f), 0.0008f, gold); foreach (int t in new[] { -1, 1 }) { Ball(n, V(cx + s * 0.082f, 0.0545f, t * 0.122f), 0.006f, gold, V(1, 0.6f, 1)); foreach (int k in new[] { -1, 1 }) Ball(n, V(cx + s * 0.082f + k * 0.0125f, 0.0538f, t * 0.122f), 0.0022f, dk); } }
        Ball(n, V(cx, 0.0565f, -0.042f), 0.0065f, gold, V(1, 0.6f, 1)); RBox(n, V(cx, 0.0535f, 0.066f), V(0.05f, 0.0045f, 0.01f), 0.0015f, gold); RBox(n, V(cx, 0.0525f, 0.076f), V(0.066f, 0.0025f, 0.009f), 0.001f, gold); for (int i = 0; i < 11; i++) { Box(n, V(0.002f, 0.0125f + i * 0.0027f, 0.1382f), V(0.19f, 0.0008f, 0.0008f), pg, V(0, 0, (i * 7 % 5 - 2) * 0.12f)); Box(n, V(0.1002f, 0.0125f + i * 0.0027f, 0), V(0.0008f, 0.0008f, 0.27f), pg); }
        foreach (var (z, c) in new[] { (-0.03f, C(0.45f, 0.09f, 0.08f, 0.9f)), (0.02f, C(0.18f, 0.3f, 0.2f, 0.9f)), (0.105f, C(0.5f, 0.4f, 0.16f, 0.9f)) }) Box(n, V(0.104f, 0.02f + z * 0.05f + 0.006f, z), V(0.014f, 0.0014f, 0.011f), c); for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) Rod(n, V(-0.1128f, 0.007f, -0.1f + i * 0.067f + s * 0.0075f), V(-0.1128f, 0.045f, -0.1f + i * 0.067f + s * 0.0075f), 0.0009f, gold); Tube(n, new[] { V(-0.02f, 0.02f, 0.137f), V(-0.018f, 0.012f, 0.152f), V(-0.015f, 0.003f, 0.162f), V(-0.01f, 0.002f, 0.185f) }, _ => 0.0022f, C(0.42f, 0.06f, 0.07f, 0.9f), 14, 6); Cyl(n, V(-0.009f, 0.003f, 0.195f), 0.014f, 0.006f, C(0.45f, 0.07f, 0.06f, 0.5f), null, 20); Torus(n, V(-0.009f, 0.006f, 0.195f), 0.0095f, 0.0013f, C(0.36f, 0.04f, 0.04f, 0.5f));
        foreach (int s in new[] { -1, 1 }) { RBox(n, V(0.086f, 0.0522f, s * 0.07f), V(0.034f, 0.003f, 0.018f), 0.001f, dk); foreach (int t in new[] { -1, 1 }) Ball(n, V(0.079f, 0.0535f, s * 0.07f + t * 0.005f), 0.0018f, gold); RBox(n, V(0.111f, 0.026f, s * 0.07f), V(0.004f, 0.022f, 0.012f), 0.0012f, gold); }
    });

    static void Ink(Node3D r) => On(r, "", n =>
    {
        for (int i = 0; i < 16; i++) { float a = i * Mathf.Tau / 16; Rod(n, V(Mathf.Cos(a) * 0.017f, 0.0545f, Mathf.Sin(a) * 0.017f), V(Mathf.Cos(a) * 0.017f, 0.0655f, Mathf.Sin(a) * 0.017f), 0.0011f, C(0.12f, 0.12f, 0.13f, 0.8f)); } Lines(n, V(0, 0.0265f, -0.0315f), 0.022f, 3, 0.005f, Dark, 9, 0.0004f); Torus(n, V(0, 0.041f, 0), 0.0165f, 0.0018f, C(0.05f, 0.05f, 0.08f, 0.3f));
        Torus(n, V(0.0558f, 0.006f, -0.022f), 0.0048f, 0.0012f, Brass, V(90, -4, 0)); Rod(n, V(0.0525f, 0.0108f, 0.028f), V(0.0555f, 0.0108f, -0.015f), 0.0012f, Brass); Ball(n, V(0.05f, 0.006f, 0.0605f), 0.0046f, Brass); foreach (var (x, z, q) in new[] { (0.036f, -0.045f, 0.006f), (0.03f, -0.035f, 0.003f), (0.045f, -0.058f, 0.0025f) }) Cyl(n, V(x, 0.0004f, z), q, 0.0007f, C(0.03f, 0.03f, 0.06f, 0.4f), null, 16);
    });

    static void Shelves(Node3D r) => On(r, "", n =>
    {
        var s0 = C(0.3f, 0.32f, 0.31f, 0.85f); foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 22; i++) Box(n, V(s * 0.735f, 0.12f + i * 0.095f, -0.2105f), V(0.008f, 0.024f, 0.002f), Dark); RBox(n, V(s * 0.735f, 0.01f, 0), V(0.05f, 0.02f, 0.44f), 0.004f, Dark); for (int i = 0; i < 6; i++) BoltX(n, V(s * 0.7525f, 0.08f + i * 0.415f, -0.17f), 0.008f, Steel); Rod(n, V(s * 0.7525f, 0.2f, -0.16f), V(s * 0.7525f, 1.0f, 0.17f), 0.006f, Steel); }
        for (int i = 0; i < 6; i++) { float y = 0.08f + i * 0.415f; RBox(n, V(0, y - 0.004f, -0.203f), V(1.44f, 0.036f, 0.008f), 0.002f, s0); if (i < 5) { RBox(n, V(-0.4f, y - 0.004f, -0.2085f), V(0.12f, 0.026f, 0.004f), 0.001f, Steel); Box(n, V(-0.4f, y - 0.004f, -0.2112f), V(0.1f, 0.018f, 0.001f), Paper); Lines(n, V(-0.4f, y - 0.004f, -0.2122f), 0.075f, 1, 0.014f, Dark, i); } }
        RBox(n, V(0.2f, 2.235f, 0), V(0.36f, 0.19f, 0.3f), 0.006f, C(0.45f, 0.36f, 0.22f, 0.95f)); RBox(n, V(0.2f, 2.318f, 0), V(0.372f, 0.05f, 0.312f), 0.006f, C(0.4f, 0.31f, 0.19f, 0.95f)); Box(n, V(0.2f, 2.225f, -0.1512f), V(0.12f, 0.07f, 0.002f), Paper); Lines(n, V(0.2f, 2.245f, -0.153f), 0.09f, 3, 0.017f, Dark, 77);
    });

    // ---------------------------------------------------------------- 142

    static void Slot(Node3D r)
    {
        var ch = C(0.56f, 0.57f, 0.58f, 0.3f, 0.45f); var red = C(0.5f, 0.06f, 0.05f, 0.4f); var cream = C(0.85f, 0.8f, 0.68f, 0.8f); var gold = Brass; var bk = C(0.05f, 0.05f, 0.055f, 0.4f); var lit = C(0.95f, 0.72f, 0.35f, 0.5f, 0, 0.9f);
        On(r, "", n =>
        {
            // the crown: a stepped fan of chrome and red with a row of bulbs
            for (int i = 0; i < 4; i++) RBox(n, V(0, 0.775f + i * 0.021f, -0.075f + i * 0.004f), V(0.3f - i * 0.062f, 0.022f, 0.1f - i * 0.018f), 0.005f, i % 2 == 0 ? red : ch); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Rod(n, V(s * (0.03f + i * 0.034f), 0.77f, -0.129f), V(s * (0.018f + i * 0.014f), 0.845f - i * 0.018f, -0.106f + i * 0.0025f), 0.0038f, gold); for (int i = 0; i < 9; i++) Ball(n, V(-0.144f + i * 0.036f, 0.692f, -0.194f), 0.0078f, lit);
            // the glass's corners, the pay line, screws, and a card of what pays what
            foreach (int s in new[] { -1, 1 }) { foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.152f, 0.47f + t * 0.067f, -0.211f), 0.0065f, 0.004f, gold, V(90, 0, 0), 16); var ar = new Node3D { Position = V(s * 0.1365f, 0.47f, -0.2045f), RotationDegrees = V(0, 0, s * 90) }; n.AddChild(ar); Cyl(ar, Vector3.Zero, 0.0085f, 0.017f, red, null, 3, 0.0005f); foreach (int k in new[] { -1, 1 }) if (s > 0) Box(n, V(k * 0.046f, 0.47f, -0.2015f), V(0.011f, 0.118f, 0.006f), ch); }
            Box(n, V(0, 0.2375f, -0.2015f), V(0.17f, 0.044f, 0.004f), cream); for (int i = 0; i < 3; i++) { for (int k = 0; k < 3; k++) Ball(n, V(0.066f - k * 0.013f, 0.25f - i * 0.0125f, -0.204f), 0.0042f, i == 0 ? red : i == 1 ? gold : C(0.38f, 0.12f, 0.35f, 0.6f), V(1, 1, 0.3f)); Box(n, V(-0.035f, 0.25f - i * 0.0125f, -0.2042f), V(0.06f - i * 0.014f, 0.004f, 0.001f), Dark); } foreach (int s in new[] { -1, 1 }) { RBox(n, V(0, 0.2375f + s * 0.0255f, -0.2f), V(0.19f, 0.007f, 0.012f), 0.002f, ch); RBox(n, V(s * 0.0915f, 0.2375f, -0.2f), V(0.007f, 0.044f, 0.012f), 0.002f, ch); }
            // sides: louvres, a lifting handle, the lock to the works; the lever's boss; rubber feet; the chute's lip and plate
            foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 6; i++) RBox(n, V(s * 0.211f, 0.56f + i * 0.018f, 0.06f), V(0.005f, 0.007f, 0.14f), 0.002f, Dark); foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.19f, -0.0f + 0.004f, t * 0.17f - 0.02f), 0.02f, 0.008f, Dark, null, 16); for (int i = 0; i < 3; i++) RBox(n, V(s * 0.2115f, 0.2f + i * 0.05f, 0.0f), V(0.006f, 0.012f, 0.3f - i * 0.05f), 0.002f, i % 2 == 0 ? ch : red); } Cyl(n, V(0.2125f, 0.42f, 0.1f), 0.013f, 0.006f, ch, V(0, 0, 90), 20); Box(n, V(0.216f, 0.42f, 0.1f), V(0.002f, 0.012f, 0.003f), Dark);
            for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; BoltX(n, V(-0.251f, 0.4f + Mathf.Sin(a) * 0.039f, Mathf.Cos(a) * 0.039f), 0.0045f, Dark); } RBox(n, V(-0.13f, 0.712f, -0.168f), V(0.07f, 0.024f, 0.03f), 0.004f, gold); Lines(n, V(-0.13f, 0.7165f, -0.1845f), 0.055f, 2, 0.009f, Dark, 142, 0.0012f); foreach (int s in new[] { -1, 1 }) { Rod(n, V(0.12f + s * 0.018f, 0.726f, -0.177f), V(0.12f + s * 0.018f, 0.726f, -0.163f), 0.002f, gold); RBox(n, V(s * 0.088f, 0.16f, -0.196f), V(0.012f, 0.112f, 0.014f), 0.004f, ch); } RBox(n, V(0, 0.2135f, -0.196f), V(0.188f, 0.009f, 0.014f), 0.003f, ch); Torus(n, V(0, 0.126f, -0.25f), 0.109f, 0.0045f, gold);
            for (int i = 0; i < 3; i++) { var c = V(-0.08f + i * 0.08f, 0.63f, -0.2145f); for (int k = 0; k < 8; k++) { float a = k * Mathf.Tau / 8; Rod(n, c + V(Mathf.Cos(a) * 0.004f, Mathf.Sin(a) * 0.004f, 0), c + V(Mathf.Cos(a) * 0.0145f, Mathf.Sin(a) * 0.0145f, 0.0035f), 0.0014f, C(0.36f, 0.26f, 0.09f, 0.6f)); } Torus(n, V(-0.08f + i * 0.08f, 0.63f, -0.2025f), 0.0265f, 0.0028f, ch, V(90, 0, 0)); }
        });
        On(r, "Handle", h => { Torus(h, V(-0.001f, 0.02f, -0.002f), 0.013f, 0.004f, ch); Torus(h, V(-0.0112f, 0.285f, -0.0287f), 0.0115f, 0.0038f, gold); Cyl(h, V(-0.008f, 0, 0), 0.026f, 0.018f, ch, V(0, 0, 90), 24); Ball(h, V(-0.022f, 0.334f, -0.046f), 0.0055f, C(0.5f, 0.5f, 0.52f, 0.3f)); });
        for (int k = 0; k < 3; k++) On(r, "Reel" + k, n => { foreach (int s in new[] { -1, 1 }) Torus(n, V(s * 0.038f, 0, 0), 0.0695f, 0.0018f, Dark, V(0, 0, 90)); for (int i = 0; i < 10; i++) { float a = (i + 0.5f) * Mathf.Tau / 10; Rod(n, V(-0.034f, Mathf.Sin(a) * 0.0701f, -Mathf.Cos(a) * 0.0701f), V(0.034f, Mathf.Sin(a) * 0.0701f, -Mathf.Cos(a) * 0.0701f), 0.0009f, C(0.6f, 0.54f, 0.42f, 0.9f)); } });
    }

    static void Stool(Node3D r) => On(r, "", n =>
    {
        var m = C(0.29f, 0.06f, 0.055f, 0.8f); var rub = Dark; for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; float c = Mathf.Cos(a), s = Mathf.Sin(a); Tube(n, new[] { V(c * 0.016f, 0.7755f, s * 0.016f), V(c * 0.08f, 0.7748f, s * 0.08f), V(c * 0.135f, 0.7715f, s * 0.135f), V(c * 0.168f, 0.757f, s * 0.168f) }, _ => 0.0028f, m, 12, 6); }   // stitched into eight
        Torus(n, V(0, 0.735f, 0), 0.1755f, 0.0042f, m); for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 24; Ball(n, V(Mathf.Cos(a) * 0.1755f, 0.7125f, Mathf.Sin(a) * 0.1755f), 0.0042f, Brass); } foreach (int s in new[] { -1, 1 }) Rod(n, V(0, 0.27f, s * 0.02f), V(0, 0.27f, s * 0.15f), 0.008f, Steel); Torus(n, V(0, 0.018f, 0), 0.193f, 0.009f, rub); for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + 0.78f; BoltY(n, V(Mathf.Cos(a) * 0.125f, 0.034f, Mathf.Sin(a) * 0.125f), 0.0095f, Dark); }
        foreach (float y in new[] { 0.06f, 0.27f, 0.66f }) Cyl(n, V(0, y, 0), 0.036f, y > 0.5f ? 0.05f : 0.03f, Steel, null, 20); for (int i = 0; i < 9; i++) Torus(n, V(0, 0.52f + i * 0.0125f, 0), 0.0285f, 0.0022f, Dark); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 7; i++) { float a = (s < 0 ? Mathf.Pi : 0) + (i - 3) * 0.13f; Torus(n, V(Mathf.Cos(a) * 0.15f, 0.27f, Mathf.Sin(a) * 0.15f), 0.0135f, 0.0028f, rub, V(90, -a * 57.3f, 0)); }
        Tube(n, new[] { V(0.06f, 0.7745f, -0.05f), V(0.085f, 0.7752f, -0.062f), V(0.1f, 0.7735f, -0.09f) }, _ => 0.0022f, C(0.62f, 0.55f, 0.4f, 1f), 8, 5);   // split, the wadding showing
    });

    static void Clock(Node3D r) => On(r, "", n =>
    {
        var br = C(0.15f, 0.095f, 0.06f, 0.75f); Torus(n, V(0, 0, -0.05f), 0.161f, 0.0105f, br, V(90, 0, 0)); Torus(n, V(0, 0, -0.054f), 0.1505f, 0.0035f, Brass, V(90, 0, 0)); for (int i = 0; i < 60; i++) if (i % 5 != 0) { float a = i * Mathf.Tau / 60; Box(n, V(Mathf.Sin(a) * 0.139f, Mathf.Cos(a) * 0.139f, -0.0555f), V(0.0018f, 0.006f, 0.001f), Dark, V(0, 0, -a * 57.3f)); }
        Torus(n, V(0, 0, -0.0552f), 0.146f, 0.0007f, Dark, V(90, 0, 0)); Lines(n, V(0, 0.062f, -0.0556f), 0.05f, 2, 0.0095f, Dark, 12); Lines(n, V(0, -0.062f, -0.0556f), 0.035f, 1, 0.009f, C(0.6f, 0.1f, 0.08f), 2); foreach (float y in new[] { -0.4f, -0.8f, -1.2f }) RBox(n, V(0.004f - (y < -1 ? 0.002f : 0), y, -0.0135f), V(0.022f, 0.008f, 0.0125f), 0.002f, C(0.75f, 0.73f, 0.66f, 0.85f)); foreach (int s in new[] { -1, 1 }) Cyl(n, V(0, -1.38f + s * 0.052f, -0.0125f), 0.0045f, 0.002f, Steel, V(90, 0, 0), 12); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.012f, -1.414f, -0.0125f), V(0.003f, 0.012f, 0.002f), Dark);
    });

    static void Sofa(Node3D r) => On(r, "", n =>
    {
        var m = C(0.17f, 0.115f, 0.07f, 0.9f); var lt = C(0.32f, 0.24f, 0.16f, 0.9f); foreach (int s in new[] { -1, 1 })
        {
            // piping along the cushions and arms, nail heads down the arm fronts, buttons drawn into the back with their creases
            float x0 = s * 0.37f; foreach (float y in new[] { 0.45f, 0.335f }) Tube(n, new[] { V(x0 - 0.33f, y, -0.36f), V(x0, y, -0.373f), V(x0 + 0.33f, y, -0.36f) }, _ => 0.0062f, m, 14, 6); foreach (int t in new[] { -1, 1 }) Rod(n, V(x0 + t * 0.348f, 0.4515f, -0.34f), V(x0 + t * 0.348f, 0.4515f, 0.2f), 0.0062f, m); Torus(n, V(s * 0.84f, 0.545f, -0.3985f), 0.056f, 0.006f, m, V(90, 0, 0)); for (int i = 0; i < 9; i++) Ball(n, V(s * 0.84f + (i < 5 ? -1 : 1) * 0.072f, 0.27f + (i % 5) * 0.052f, -0.4005f), 0.0075f, Brass, V(1, 1, 0.6f)); Rod(n, V(s * 0.765f, 0.612f, -0.33f), V(s * 0.765f, 0.612f, 0.24f), 0.006f, m);
            for (int j = 0; j < 2; j++) for (int i = 0; i < 4; i++) { float x = s * (0.12f + i * 0.17f + j * 0.05f), y = 0.55f + j * 0.15f, z = 0.2185f + (y - 0.58f) * 0.14f; Ball(n, V(x, y, z), 0.0135f, m, V(1, 1, 0.5f)); foreach (var (dx, dy) in new[] { (0.05f, 0.045f), (-0.05f, 0.045f), (0.05f, -0.045f), (-0.05f, -0.045f) }) Rod(n, V(x, y, z), V(x + dx, y + dy, z + dy * 0.14f + 0.003f), 0.0052f, m, 0.001f); }
        }
        // where people have sat: creases, cracks in the leather, a patch of tape; skirt seam, front feet turned
        var g = new Random(142); for (int i = 0; i < 34; i++) { float x = (float)g.NextDouble() * 1.3f - 0.65f, z = -0.3f + (float)g.NextDouble() * 0.42f; if (Mathf.Abs(x) < 0.05f) continue; Rod(n, V(x, 0.4598f, z), V(x + (float)g.NextDouble() * 0.08f - 0.04f, 0.4598f, z + 0.03f + (float)g.NextDouble() * 0.05f), 0.0022f, i % 4 == 0 ? lt : m, 0.0006f); } Box(n, V(0.42f, 0.461f, -0.2f), V(0.12f, 0.0025f, 0.05f), C(0.3f, 0.31f, 0.31f, 0.8f), V(0, 24, 0)); Rod(n, V(-0.74f, 0.29f, -0.4015f), V(0.74f, 0.29f, -0.4015f), 0.0055f, m); foreach (int s in new[] { -1, 1 }) Torus(n, V(s * 0.8f, 0.07f, -0.33f), 0.036f, 0.012f, Dark);
    });

    // ---------------------------------------------------------------- 143

    static void Tree(Node3D r, int k) => On(r, "", n =>
    {
        // the same trunk AnnexModels16b grows: its first throws of the same dice
        var g = new Random(1430 + k); float G(float a) => ((float)g.NextDouble() - 0.5f) * a; float U() => (float)g.NextDouble(); float h = 2.0f + k * 0.35f; var top = V(G(0.5f), h, G(0.5f)); var mid = V(G(0.14f), h * 0.35f, G(0.14f)); var line = new[] { V(0, -0.05f, 0), mid, V(top.X * 0.7f, h * 0.7f, top.Z * 0.7f), top };
        Vector3 P(float t) { float q = t * 3; int i = Mathf.Clamp((int)q, 0, 2); return line[i].Lerp(line[i + 1], q - i); } float W(float t) => Mathf.Lerp(0.17f, 0.085f, t) + 0.09f * Mathf.Exp(-t * 14); var dk = C(0.24f, 0.23f, 0.245f, 0.6f, 0.2f); var hi = C(0.47f, 0.46f, 0.475f, 0.45f, 0.25f);
        // grain standing in ridges that wind up the trunk, each with an edge; knots; roots; places where a blade was cut away
        for (int i = 0; i < 26; i++) { float a = i * Mathf.Tau / 26 + U() * 0.1f, tw = 0.8f + U() * 0.5f, t0 = U() * 0.3f, t1 = 0.65f + U() * 0.32f; var p = new Vector3[15]; for (int j = 0; j < 15; j++) { float t = Mathf.Lerp(t0, t1, j / 14f), b = a + t * tw + 0.05f * Mathf.Sin(j * 1.3f + i); p[j] = P(t) + V(Mathf.Cos(b), 0, Mathf.Sin(b)) * (W(t) - 0.003f); } Tube(n, p, q => 0.0125f * Mathf.Sin(Mathf.Pi * Mathf.Clamp(q, 0.03f, 0.97f)) + 0.002f, i % 3 == 0 ? hi : i % 3 == 1 ? dk : Blade, 28, 5); }
        for (int i = 0; i < 4; i++) { float t = 0.25f + i * 0.15f, a = i * 2.1f + k; var c = P(t) + V(Mathf.Cos(a), 0, Mathf.Sin(a)) * (W(t) - 0.004f); var o = new Node3D { Position = c, RotationDegrees = V(90, 90 - a * 57.3f, 0) }; n.AddChild(o); foreach (float q in new[] { 0.045f, 0.029f, 0.014f }) Torus(o, Vector3.Zero, q, 0.007f, q == 0.029f ? hi : dk); }
        for (int i = 0; i < 7; i++) { float a = i * 0.9f + 0.4f + U() * 0.3f, l = 0.4f + U() * 0.35f; Tube(n, new[] { V(Mathf.Cos(a) * 0.12f, 0.12f, Mathf.Sin(a) * 0.12f), V(Mathf.Cos(a + 0.1f) * l * 0.55f, 0.03f, Mathf.Sin(a + 0.1f) * l * 0.55f), V(Mathf.Cos(a - 0.12f) * l, -0.03f, Mathf.Sin(a - 0.12f) * l) }, t => 0.045f * (1 - t) + 0.008f, i % 2 == 0 ? dk : Blade, 10, 7); }
        { float t = 0.46f, a = 4.2f - k; var c = P(t) + V(Mathf.Cos(a), 0, Mathf.Sin(a)) * (W(t) - 0.012f); var o = new Node3D { Position = c, RotationDegrees = V(0, -a * 57.3f + 90, 0) }; n.AddChild(o); RBox(o, Vector3.Zero, V(0.06f, 0.34f, 0.03f), 0.006f, C(0.62f, 0.6f, 0.58f, 0.6f)); foreach (int s in new[] { -1, 1 }) Rod(o, V(-0.034f, s * 0.17f, 0.012f), V(0.034f, s * 0.17f, 0.012f), 0.005f, dk); }
        // petals already down, standing in the ground by their points
        for (int i = 0; i < 46; i++) { float a = U() * Mathf.Tau, d = 0.3f + U() * 0.9f; var mi = Inst(AnnexModels16b.Petal, AnnexModels16b.PetalMat(i), n, V(Mathf.Cos(a) * d, 0.014f, Mathf.Sin(a) * d), V(-70 + U() * 50, U() * 360, U() * 40)); mi.Scale = Vector3.One * (1f + U() * 0.4f); }
    });

    static void Fan(Node3D r)
    {
        var g = C(0.27f, 0.3f, 0.3f, 0.8f, 0.15f); On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) { BoltZ(n, V(s * 0.66f, t * 0.66f, -0.203f), 0.017f, Steel); BoltZ(n, V(s * 0.66f, t * 0.22f, -0.203f), 0.013f, Steel); BoltZ(n, V(s * 0.22f, t * 0.66f, -0.203f), 0.013f, Steel); var q = Box(n, V(s * 0.53f, t * 0.53f, -0.135f), V(0.34f, 0.02f, 0.12f), g, V(0, 0, s * t * -45)); }
            foreach (float d in new[] { 0.2f, 0.4f, 0.575f }) Torus(n, V(0, 0, -0.209f), d, 0.0055f, Steel, V(90, 0, 0)); Cyl(n, V(0, 0, -0.209f), 0.075f, 0.012f, g, V(90, 0, 0), 28); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; BoltZ(n, V(Mathf.Cos(a) * 0.055f, Mathf.Sin(a) * 0.055f, -0.217f), 0.007f, Steel); }
            RBox(n, V(0, -0.66f, -0.203f), V(0.24f, 0.05f, 0.006f), 0.002f, C(0.75f, 0.6f, 0.12f, 0.9f)); Lines(n, V(0, -0.649f, -0.2065f), 0.19f, 2, 0.019f, Dark, 143, 0.0012f); RBox(n, V(0.66f, -0.42f, -0.225f), V(0.075f, 0.13f, 0.05f), 0.008f, C(0.3f, 0.33f, 0.32f, 0.8f)); Cyl(n, V(0.66f, -0.4f, -0.2535f), 0.013f, 0.012f, C(0.6f, 0.1f, 0.07f, 0.6f), V(90, 0, 0), 16); Tube(n, new[] { V(0.66f, -0.485f, -0.22f), V(0.66f, -0.6f, -0.222f), V(0.695f, -0.72f, -0.1f), V(0.695f, -0.74f, -0.02f) }, _ => 0.011f, Dark, 18, 8);
        });
        On(r, "Blades", b => { Cyl(b, V(0, 0, -0.048f), 0.055f, 0.03f, Steel, V(90, 0, 0), 24, 0.03f); Torus(b, V(0, 0, -0.03f), 0.098f, 0.008f, g, V(90, 0, 0)); for (int i = 0; i < 5; i++) { var q = new Node3D { RotationDegrees = V(0, 0, i * 72) }; b.AddChild(q); RBox(q, V(0, 0.13f, 0), V(0.075f, 0.12f, 0.024f), 0.008f, Dark, V(0, 28, 0)); foreach (float y in new[] { 0.115f, 0.16f }) Ball(q, V(0, y, -0.014f), 0.009f, Steel); } });
    }

    static void Hut(Node3D r) => On(r, "", n =>
    {
        var g = C(0.24f, 0.3f, 0.25f, 0.85f); var k = Dark; var gasket = C(0.05f, 0.05f, 0.05f, 1f);
        foreach (int s in new[] { -1, 1 })
        {
            // sill and head rails, muntins, gaskets, ribs in the lower panels, bolts up the posts
            RBox(n, V(s * 0.95f, 0.915f, 0), V(0.075f, 0.035f, 1.81f), 0.006f, g); RBox(n, V(s * 0.95f, 2.13f, 0), V(0.06f, 0.05f, 1.81f), 0.006f, g); Box(n, V(s * 0.95f, 1.52f, 0), V(0.036f, 1.18f, 0.03f), g); foreach (int t in new[] { -1, 1 }) { Box(n, V(s * 0.95f, 1.52f, t * 0.9f), V(0.034f, 1.17f, 0.016f), gasket); for (int i = 0; i < 6; i++) { BoltX(n, V(s * 0.993f, 0.15f + i * 0.38f, t * 0.95f), 0.0105f, Steel); BoltZ(n, V(s * 0.95f, 0.15f + i * 0.38f, t * 0.993f), 0.0105f, Steel); } RBox(n, V(s * 0.95f, 0.015f, t * 0.95f), V(0.15f, 0.03f, 0.15f), 0.005f, k); }
            for (int i = 0; i < 6; i++) RBox(n, V(s * 0.978f, 0.45f, -0.75f + i * 0.3f), V(0.012f, 0.76f, 0.04f), 0.004f, g); for (int i = 0; i < 6; i++) if (s > 0) RBox(n, V(-0.75f + i * 0.3f, 0.45f, 0.978f), V(0.04f, 0.76f, 0.012f), 0.004f, g);
            RBox(n, V(s * 0.72f, 1.25f, -0.968f), V(0.26f, 0.5f, 0.012f), 0.004f, g); RBox(n, V(s * 0.72f, 0.5f, -0.968f), V(0.26f, 0.6f, 0.012f), 0.004f, g); RBox(n, V(s * 0.522f, 1.1f, -0.95f), V(0.022f, 2.14f, 0.052f), 0.005f, k); Rod(n, V(s * 1.105f, 2.24f, -1.1f), V(s * 1.105f, 2.24f, 1.1f), 0.022f, k); Rod(n, V(-1.1f, 2.24f, s * 1.105f), V(1.1f, 2.24f, s * 1.105f), 0.022f, k); foreach (int t in new[] { -1, 1 }) BoltY(n, V(s * 1.0f, 2.284f, t * 1.0f), 0.016f, Steel);
            Tube(n, new[] { V(s * 0.7f, 0.42f, 0.55f), V(s * 0.7f, 0.3f, 0.6f), V(s * 0.7f, 0.12f, 0.84f) }, _ => 0.013f, k, 12, 7);
        }
        RBox(n, V(0, 0.915f, 0.95f), V(1.81f, 0.035f, 0.075f), 0.006f, g); RBox(n, V(0, 2.13f, 0.95f), V(1.81f, 0.05f, 0.06f), 0.006f, g); Box(n, V(0, 1.52f, 0.95f), V(0.03f, 1.18f, 0.036f), g); RBox(n, V(0, 2.18f, -0.95f), V(1.04f, 0.04f, 0.05f), 0.005f, k);
        // seams and cuts in the roof from what's fallen on it; a lamp under it; the notice by the door; scratches in the glass
        for (int i = 0; i < 5; i++) Box(n, V(-0.8f + i * 0.4f, 2.2815f, 0), V(0.022f, 0.016f, 2.14f), g); var q = new Random(1431); float U() => (float)q.NextDouble(); for (int i = 0; i < 40; i++) { float x = U() * 2 - 1, z = U() * 2 - 1; Rod(n, V(x, 2.2805f, z), V(x + U() * 0.1f - 0.05f, 2.2805f, z + U() * 0.1f), 0.0022f, Steel, 0.0006f); } for (int i = 0; i < 26; i++) { float y = 1 + U() * 1.05f, z = U() * 1.6f - 0.8f; int s = i % 2 * 2 - 1; Rod(n, V(s * 0.961f, y, z), V(s * 0.961f, y - 0.03f - U() * 0.07f, z + U() * 0.05f), 0.0014f, C(0.8f, 0.84f, 0.84f, 0.9f), 0.0004f); }
        RBox(n, V(0, 2.18f, 0.2f), V(0.5f, 0.035f, 0.12f), 0.008f, C(0.8f, 0.78f, 0.7f, 0.7f)); RBox(n, V(0.72f, 1.3f, -0.9765f), V(0.17f, 0.22f, 0.004f), 0.001f, C(0.75f, 0.6f, 0.12f, 0.9f)); Lines(n, V(0.72f, 1.375f, -0.9795f), 0.13f, 7, 0.024f, Dark, 31, 0.001f);
    });

    static void Forge(Node3D r) => On(r, "", n =>
    {
        // brickwork in relief, an iron rim, tongs and a poker on the rail, rivets on the hood, bellows
        var a0 = AnnexKit.Mat("concrete.jpg", new Color(0.56f, 0.35f, 0.29f)); var a1 = AnnexKit.Mat("concrete.jpg", new Color(0.7f, 0.47f, 0.38f)); var ir = C(0.16f, 0.16f, 0.17f, 0.85f); var hood = C(0.21f, 0.22f, 0.23f, 0.9f); for (int j = 0; j < 8; j++) { float y = 0.05f + j * 0.098f; int c = 6; for (int i = 0; i < c; i++) { float w = 1.26f / c, x = -0.63f + w * (i + 0.5f) + (j % 2 == 0 ? 0 : 0); if (j % 2 == 1) { x += w / 2; if (i == c - 1) continue; } RBox(n, V(x, y, -0.4495f), V(w - 0.014f, 0.084f, 0.014f), 0.004f, (i * 3 + j) % 3 == 0 ? a1 : a0); } for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) { float w = 0.86f / 4, z = -0.43f + w * (i + 0.5f); if (j % 2 == 1) { z += w / 2; if (i == 3) continue; } RBox(n, V(s * 0.6495f, y, z), V(0.014f, 0.084f, w - 0.014f), 0.004f, (i * 5 + j) % 3 == 0 ? a1 : a0); } }
        RBox(n, V(0, 0.8f, -0.452f), V(1.32f, 0.045f, 0.026f), 0.005f, ir); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.6f, 0.926f, 0), V(0.12f, 0.014f, 0.92f), 0.004f, ir); for (int i = 0; i < 5; i++) BoltZ(n, V(s * (0.09f + i * 0.13f), 0.8f, -0.467f), 0.0085f, Steel); } RBox(n, V(0, 0.926f, 0.4f), V(1.08f, 0.014f, 0.12f), 0.004f, ir); Rod(n, V(-0.6f, 0.68f, -0.52f), V(0.6f, 0.68f, -0.52f), 0.011f, ir); foreach (int s in new[] { -1, 1 }) Rod(n, V(s * 0.58f, 0.68f, -0.45f), V(s * 0.58f, 0.68f, -0.525f), 0.01f, ir);
        foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(-0.3f, 0.695f, -0.54f), V(-0.3f + s * 0.02f, 0.55f, -0.54f), V(-0.3f + s * 0.012f, 0.28f, -0.54f) }, _ => 0.0075f, Dark, 12, 7); Tube(n, new[] { V(-0.3f, 0.695f, -0.54f), V(-0.3f - s * 0.022f, 0.735f, -0.54f), V(-0.3f - s * 0.004f, 0.79f, -0.54f) }, _ => 0.0085f, Dark, 10, 7); } BoltZ(n, V(-0.3f, 0.695f, -0.55f), 0.011f, Steel); Tube(n, new[] { V(0.1f, 0.7f, -0.535f), V(0.12f, 0.685f, -0.545f), V(0.1f, 0.6f, -0.54f), V(0.1f, 0.16f, -0.54f) }, _ => 0.0075f, Dark, 18, 7); Rod(n, V(0.1f, 0.16f, -0.54f), V(0.14f, 0.13f, -0.54f), 0.0075f, Dark, 0.002f);
        for (int i = 0; i < 4; i++) { Torus(n, V(0, 2.42f + i * 0.5f, 0), 0.152f, 0.011f, hood); } for (int e = 0; e < 4; e++) for (int i = 0; i < 7; i++) { float t = (i + 0.5f) / 7 - 0.5f; float hx = 0.72f * 0.7071f * 1.2f, hz = 0.72f * 0.7071f * 0.9f; var p = e < 2 ? V(t * 2 * hx, 1.725f, (e * 2 - 1) * (hz + 0.002f)) : V((e * 2 - 5) * (hx + 0.002f), 1.725f, t * 2 * hz); Ball(n, p, 0.0095f, Steel); }
        // the anvil's horn step and holes, the strap round its block, scale on the floor
        Torus(n, V(1.15f, 0.38f, -0.3f), 0.2f, 0.012f, ir); Torus(n, V(1.15f, 0.1f, -0.3f), 0.2f, 0.012f, ir); Box(n, V(1.18f, 0.7105f, -0.13f), V(0.024f, 0.002f, 0.024f), C(0.03f, 0.03f, 0.03f, 1)); Cyl(n, V(1.13f, 0.7105f, -0.13f), 0.009f, 0.002f, C(0.03f, 0.03f, 0.03f, 1), null, 14); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) BoltY(n, V(1.15f + s * 0.12f, 0.488f, -0.3f + t * 0.12f), 0.013f, Dark); var g = new Random(1432); for (int i = 0; i < 30; i++) Box(n, V(0.85f + (float)g.NextDouble() * 0.65f, 0.004f, -0.75f + (float)g.NextDouble() * 0.9f), V(0.014f, 0.004f, 0.01f), i % 4 == 0 ? Steel : Dark, V(0, i * 37, 0));
    });

    static void Bench(Node3D r, bool carver) => On(r, "", n =>
    {
        var dw = AnnexKit.Mat("wood.jpg", new Color(0.72f, 0.64f, 0.56f)); var g = new Random(1433); float U() => (float)g.NextDouble(); foreach (int s in new[] { -1, 1 }) { RBox(n, V(0, 0.765f, s * 0.27f), V(1.5f, 0.07f, 0.03f), 0.005f, dw); RBox(n, V(s * 0.79f, 0.765f, 0), V(0.03f, 0.07f, 0.44f), 0.005f, dw); foreach (int t in new[] { -1, 1 }) { BoltZ(n, V(s * 0.7f, 0.765f, t * 0.288f), 0.0095f, Steel); RBox(n, V(s * 0.78f, 0.012f, t * 0.24f), V(0.085f, 0.024f, 0.085f), 0.004f, Dark); } } for (int i = 0; i < 26; i++) { float x = U() * 1.5f - 0.75f, z = U() * 0.5f - 0.25f; Rod(n, V(x, 0.8498f, z), V(x + U() * 0.09f - 0.045f, 0.8498f, z + U() * 0.05f), 0.0014f, C(0.24f, 0.16f, 0.09f, 1), 0.0005f); }
        if (carver)
        {
            // a vice at the front corner, chisels in a rack, a mallet, more shavings on the floor, a rag
            var ir = C(0.2f, 0.24f, 0.27f, 0.75f); foreach (float z in new[] { -0.315f, -0.375f }) RBox(n, V(-0.66f, 0.845f, z), V(0.17f, 0.1f, 0.028f), 0.007f, ir); Rod(n, V(-0.66f, 0.82f, -0.28f), V(-0.66f, 0.82f, -0.47f), 0.012f, Steel); Rod(n, V(-0.735f, 0.82f, -0.46f), V(-0.585f, 0.82f, -0.46f), 0.0055f, Steel); foreach (int s in new[] { -1, 1 }) Ball(n, V(-0.66f + s * 0.076f, 0.82f, -0.46f), 0.0095f, Steel); RBox(n, V(-0.66f, 0.87f, -0.345f), V(0.05f, 0.09f, 0.03f), 0.004f, Blade);
            for (int i = 0; i < 4; i++) { float x = -0.05f + i * 0.055f; Rod(n, V(x, 0.8595f, -0.23f), V(x + 0.01f, 0.8595f, -0.15f), 0.0095f, C(0.42f, 0.26f, 0.12f, 0.8f), 0.0075f); Torus(n, V(x + 0.01f, 0.8595f, -0.15f), 0.008f, 0.0018f, Brass, V(90, 0, 0)); Box(n, V(x + 0.0145f, 0.8595f, -0.108f), V(0.008f + i * 0.003f, 0.003f, 0.08f), Steel, V(0, 7, 0)); } Cyl(n, V(0.33f, 0.8855f, -0.02f), 0.035f, 0.11f, dw, V(0, 0, 90), 20); Rod(n, V(0.33f, 0.8855f, -0.05f), V(0.33f, 0.862f, -0.24f), 0.0115f, dw);
            Blob(n, V(0.72f, 0.86f, 0.12f), 0.055f, C(0.5f, 0.18f, 0.14f, 1), V(1.2f, 0.35f, 0.9f), 3, 0.3f, 9, 12); for (int i = 0; i < 28; i++) { float x = U() * 1.6f - 0.8f, z = -0.1f - U() * 0.45f; Tube(n, new[] { V(x, 0.005f, z), V(x + 0.02f, 0.02f, z - 0.01f), V(x + 0.035f, 0.005f, z + 0.012f), V(x + 0.05f, 0.016f, z + 0.02f) }, _ => 0.003f, Blade, 8, 4); } foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(0.62f + s * 0.125f, 0.4f, 0), V(0.62f + s * 0.09f, 0.35f, -0.115f), V(0.62f, 0.33f, -0.145f) }, _ => 0.0032f, Dark, 12, 6);
        }
        else
        {
            // eyes in the pitons, gates on the snap links, a rock hammer, chalk, a map; ties on the spare line; straps on the box
            for (int i = 0; i < 3; i++) Rod(n, V(0.424f + i * 0.09f, 0.862f, 0.17f), V(0.419f + i * 0.09f, 0.862f, 0.22f), 0.0042f, Dark); Rod(n, V(0.06f, 0.8605f, 0.1f), V(0.29f, 0.8605f, 0.2f), 0.0105f, dw, 0.0125f); Box(n, V(0.055f, 0.8635f, 0.098f), V(0.026f, 0.024f, 0.09f), Steel, V(0, -24, 0)); Rod(n, V(0.038f, 0.8635f, 0.055f), V(0.022f, 0.8605f, 0.012f), 0.0115f, Steel, 0.002f); for (int i = 0; i < 5; i++) Torus(n, V(0.24f + i * 0.009f, 0.8605f, 0.1785f + i * 0.0039f), 0.0125f, 0.0025f, C(0.5f, 0.1f, 0.08f, 0.9f), V(0, -23.5f, 90)); RBox(n, V(-0.72f, 0.868f, 0.17f), V(0.07f, 0.035f, 0.05f), 0.008f, C(0.84f, 0.84f, 0.82f, 1), V(0, 14, 0));
            for (int i = 0; i < 3; i++) { float a = i * 2.1f + 0.5f; Tube(n, new[] { V(0.4f + Mathf.Cos(a) * 0.13f, 0.27f, Mathf.Sin(a) * 0.13f), V(0.4f + Mathf.Cos(a) * 0.128f, 0.402f, Mathf.Sin(a) * 0.128f), V(0.4f + Mathf.Cos(a) * 0.183f, 0.4f, Mathf.Sin(a) * 0.183f), V(0.4f + Mathf.Cos(a) * 0.187f, 0.27f, Mathf.Sin(a) * 0.187f) }, _ => 0.0065f, HempDark, 22, 6); } foreach (int s in new[] { -1, 1 }) { RBox(n, V(-0.35f + s * 0.15f, 0.36f, 0), V(0.03f, 0.194f, 0.326f), 0.004f, C(0.16f, 0.13f, 0.08f, 0.95f)); RBox(n, V(-0.35f + s * 0.257f, 0.38f, 0), V(0.012f, 0.03f, 0.12f), 0.004f, Dark); } Box(n, V(-0.35f, 0.355f, -0.1615f), V(0.2f, 0.06f, 0.002f), C(0.75f, 0.74f, 0.66f, 0.95f)); Lines(n, V(-0.35f, 0.368f, -0.1632f), 0.15f, 2, 0.024f, Dark, 144);
        }
    });

    static void Sword(Node3D r) => On(r, "", n =>
    {
        // the guard pierced and carved, a lip round it, a groove down the blade's back third, a silk cord at the pommel, ray-skin nodules
        var gold = Brass; var ir = C(0.13f, 0.13f, 0.14f, 0.7f); Torus(n, V(0, 0.003f, -0.13f), 0.0405f, 0.0032f, ir, V(90, 0, 0)); for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8 + 0.39f; var c = V(Mathf.Cos(a) * 0.031f, 0.003f + Mathf.Sin(a) * 0.031f, 0); foreach (float z in new[] { -0.1333f, -0.1267f }) { if (i % 2 == 0) Ball(n, c + V(0, 0, z), 0.0052f, C(0.02f, 0.02f, 0.02f, 1), V(1, 1, 0.16f)); else { Ball(n, c + V(0, 0, z), 0.0048f, gold, V(1, 1, 0.22f)); for (int k = 0; k < 5; k++) { float b = k * Mathf.Tau / 5; Ball(n, c + V(Mathf.Cos(b) * 0.0042f, Mathf.Sin(b) * 0.0042f, z), 0.0026f, C(0.62f, 0.3f, 0.38f, 0.7f), V(1, 1, 0.3f)); } } } }
        foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 4; i++) Rod(n, V(s * 0.0054f, -0.011f + i * 0.008f, -0.136f), V(s * 0.0054f, -0.007f + i * 0.008f, -0.159f), 0.0007f, C(0.4f, 0.3f, 0.12f, 0.7f)); for (int i = 0; i < 9; i++) Ball(n, V(s * 0.0146f, 0.003f, 0.128f - i * 0.0292f), 0.0017f, C(0.7f, 0.66f, 0.58f, 0.8f)); Ball(n, V(s * 0.0185f, 0.003f, 0.152f), 0.0042f, gold, V(0.5f, 1, 1)); } Torus(n, V(0, 0, 0.1445f), 0.0183f, 0.0016f, gold, V(90, 0, 0)); Torus(n, V(0, 0.002f, -0.1155f), 0.0178f, 0.0016f, gold, V(90, 0, 0));
        var silk = C(0.42f, 0.06f, 0.09f, 0.95f); Tube(n, new[] { V(0.02f, 0.003f, 0.152f), V(0.026f, -0.012f, 0.158f), V(0.018f, -0.035f, 0.163f), V(0.02f, -0.055f, 0.16f) }, _ => 0.0022f, silk, 16, 6); Ball(n, V(0.02f, -0.057f, 0.16f), 0.0052f, silk); for (int i = 0; i < 7; i++) { float a = i * Mathf.Tau / 7; Rod(n, V(0.02f, -0.059f, 0.16f), V(0.02f + Mathf.Cos(a) * 0.006f, -0.092f, 0.16f + Mathf.Sin(a) * 0.006f), 0.0016f, silk, 0.0009f); }
    });

    static void Knife(Node3D r) => On(r, "", n =>
    {
        var wh = C(0.68f, 0.69f, 0.7f, 0.35f, 0.4f); foreach (float z in new[] { 0.012f, 0.068f }) { Cyl(n, V(0, 0.0236f, z), 0.0045f, 0.0032f, Steel, null, 16); Box(n, V(0, 0.0254f, z), V(0.006f, 0.0006f, 0.0012f), Dark, V(0, 35, 0)); } Rod(n, V(-0.0045f, 0.0143f, -0.042f), V(-0.0035f, 0.0142f, -0.125f), 0.0009f, C(0.2f, 0.2f, 0.21f, 0.6f), 0.0005f);   // fuller
        for (int i = 0; i < 9; i++) Cyl(n, V(-0.0143f, 0.012f, -0.044f - i * 0.0062f), 0.0026f, 0.0024f, Dark, null, 10); Tube(n, new[] { V(0.0137f, 0.0122f, -0.038f), V(0.0137f, 0.0122f, -0.14f), V(0.0022f, 0.0122f, -0.171f) }, _ => 0.0007f, wh, 12, 5); Torus(n, V(0, 0.012f, 0.0965f), 0.0052f, 0.0016f, Steel, V(0, 0, 0)); Tube(n, new[] { V(0, 0.012f, 0.101f), V(0.012f, 0.005f, 0.113f), V(0.022f, 0.0035f, 0.098f), V(0.027f, 0.0035f, 0.07f), V(0.024f, 0.004f, 0.05f) }, _ => 0.0018f, C(0.2f, 0.22f, 0.16f, 1), 20, 6); Ball(n, V(0.024f, 0.0045f, 0.05f), 0.004f, C(0.2f, 0.22f, 0.16f, 1));
        foreach (int s in new[] { -1, 1 }) { Ball(n, V(s * 0.0295f, 0.012f, -0.031f), 0.0058f, Steel, V(0.8f, 1, 0.9f)); for (int i = 0; i < 6; i++) Box(n, V(s * 0.0148f, 0.0125f, -0.006f + i * 0.017f), V(0.0022f, 0.012f, 0.0045f), C(0.13f, 0.13f, 0.14f, 1f)); }
    });

    static void Suit(Node3D r) => On(r, "", n =>
    {
        var g = C(0.27f, 0.29f, 0.3f, 1f); var st = C(0.6f, 0.61f, 0.58f, 1f); var ye = C(0.7f, 0.55f, 0.1f, 0.9f); foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(-0.17f, 0.068f + s * 0.011f, -0.1615f), V(0, 0.066f + s * 0.011f, -0.163f), V(0.17f, 0.068f + s * 0.011f, -0.1615f) }, _ => 0.0028f, g, 12, 5); Rod(n, V(s * 0.212f, 0.055f, -0.12f), V(s * 0.212f, 0.055f, 0.12f), 0.003f, g); for (int i = 0; i < 13; i++) Box(n, V(-0.156f + i * 0.026f, 0.125f + s * 0.0145f, -0.1362f), V(0.012f, 0.0022f, 0.0022f), st); RBox(n, V(s * 0.12f, 0.108f, -0.1655f), V(0.042f, 0.03f, 0.007f), 0.002f, Steel); Box(n, V(s * 0.12f, 0.108f, -0.1697f), V(0.026f, 0.015f, 0.002f), Dark); for (int i = 0; i < 3; i++) Cyl(n, V(s * 0.12f, 0.076f - i * 0.013f, -0.1645f), 0.0028f, 0.002f, Steel, V(90, 0, 0), 10); }
        // the hood's seams, the visor and its rim, a filter; gloves laid across; the plates sewn into the cloth; the label
        RBox(n, V(0, 0.207f, -0.0885f), V(0.108f, 0.034f, 0.004f), 0.0015f, C(0.12f, 0.2f, 0.22f, 0.25f)); foreach (int s in new[] { -1, 1 }) { Over(n, V(0, 0.2f, 0.02f), V(0.1012f, 0.066f, 0.1012f), 0.0028f, g, (s * 34, 12), (s * 60, 55), (s * 150, 60), (s * 175, 5)); Cyl(n, V(s * 0.052f, 0.177f, -0.083f), 0.018f, 0.018f, C(0.2f, 0.21f, 0.22f, 0.8f), V(90, 0, 0), 20); for (int k = 0; k < 6; k++) { float a = k * Mathf.Tau / 6; Cyl(n, V(s * 0.052f + Mathf.Cos(a) * 0.0095f, 0.177f + Mathf.Sin(a) * 0.0095f, -0.0925f), 0.0025f, 0.002f, C(0.03f, 0.03f, 0.03f, 1), V(90, 0, 0), 8); } }
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) RBox(n, V(s * 0.152f, 0.166f, -0.085f + i * 0.058f), V(0.056f, 0.007f, 0.05f), 0.0025f, g); Box(n, V(-0.0f, 0.045f, -0.1612f), V(0.11f, 0.034f, 0.002f), ye); Lines(n, V(0, 0.053f, -0.1628f), 0.085f, 2, 0.015f, Dark, 143);
        for (int f = 0; f < 4; f++) Rod(n, V(0.118f + f * 0.0165f, 0.176f, 0.05f), V(0.112f + f * 0.018f, 0.174f, -0.012f - (f is 1 or 2 ? 0.01f : 0)), 0.0088f, C(0.2f, 0.21f, 0.22f, 1), 0.0074f); RBox(n, V(0.143f, 0.178f, 0.08f), V(0.075f, 0.021f, 0.075f), 0.009f, C(0.2f, 0.21f, 0.22f, 1)); RBox(n, V(0.143f, 0.179f, 0.122f), V(0.085f, 0.024f, 0.024f), 0.009f, ye);
    });

    static void Armour(Node3D r) => On(r, "", n =>
    {
        var lace = C(0.42f, 0.08f, 0.1f, 0.95f); var dk = C(0.23f, 0.22f, 0.235f, 0.6f, 0.2f); var lea = C(0.16f, 0.1f, 0.07f, 0.95f); var hi = C(0.5f, 0.49f, 0.5f, 0.45f, 0.25f);
        // a standing collar, a rope belt tied in front, grain in every plate, lacing at each corner, cords at the sides, petals carved on the breast
        Inst(Lathe(new[] { new Vector2(0.092f, 0.355f), new Vector2(0.105f, 0.36f), new Vector2(0.112f, 0.405f), new Vector2(0.104f, 0.407f), new Vector2(0.088f, 0.365f) }, 28), Blade, n, null, null, V(1.05f, 1, 0.72f)); Torus(n, V(0, 0.406f, 0), 0.1f, 0.0055f, lace).Scale = V(1.13f, 1, 0.78f);
        for (int j = 0; j < 4; j++) for (int i = 0; i < 6; i++) foreach (int s in new[] { -1, 1 }) { var c = V(-0.14f + i * 0.056f, 0.08f + j * 0.08f, s * (0.1092f - Mathf.Abs(i - 2.5f) * 0.006f)); for (int k = -1; k <= 1; k++) Rod(n, c + V(k * 0.013f + 0.003f, -0.026f, 0), c + V(k * 0.012f, 0.02f + k * 0.003f, 0), 0.0011f, (i + j + k) % 2 == 0 ? hi : dk, 0.0005f); foreach (int k in new[] { -1, 1 }) Ball(n, c + V(k * 0.019f, 0.03f, 0), 0.0024f, lace); }
        for (int k = 0; k < 2; k++) { var p = new Vector3[33]; for (int i = 0; i <= 32; i++) { float a = i * Mathf.Tau / 32; p[i] = V(Mathf.Cos(a) * 0.192f, 0.026f + k * 0.017f + 0.003f * Mathf.Sin(i * 1.4f + k * 2), Mathf.Sin(a) * 0.119f); } Tube(n, p, _ => 0.0092f, lea, 64, 7); } Ball(n, V(0.02f, 0.034f, -0.126f), 0.017f, lea); foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(0.02f, 0.03f, -0.13f), V(0.02f + s * 0.02f, -0.02f, -0.138f), V(0.02f + s * 0.028f, -0.085f, -0.134f) }, t => 0.0065f, lea, 12, 6);
        foreach (int s in new[] { -1, 1 }) { for (int j = 0; j < 4; j++) { foreach (int t in new[] { -1, 1 }) Ball(n, V(s * (0.2525f + j * 0.008f), 0.342f - j * 0.055f, t * 0.078f), 0.0055f, Brass); for (int i = 0; i < 4; i++) Rod(n, V(s * (0.2512f + j * 0.008f), 0.345f - j * 0.055f, -0.06f + i * 0.04f), V(s * (0.2522f + j * 0.008f), 0.322f - j * 0.055f, -0.056f + i * 0.04f), 0.0011f, hi, 0.0005f); } for (int i = 0; i < 4; i++) Rod(n, V(s * 0.183f, 0.09f + i * 0.045f, -0.04f), V(s * 0.183f, 0.105f + i * 0.045f, 0.04f), 0.0035f, lace); Tube(n, new[] { V(s * 0.1f, 0.35f, -0.095f), V(s * 0.115f, 0.392f, -0.01f), V(s * 0.1f, 0.35f, 0.095f) }, _ => 0.0115f, lea, 14, 7); foreach (float z in new[] { -0.045f, 0.045f }) Tube(n, new[] { V(s * 0.11f, 0.378f, z), V(s * 0.18f, 0.383f, z), V(s * 0.236f, 0.352f, z) }, _ => 0.0085f, lea, 10, 7); }
        for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5 + 1.57f; Ball(n, V(Mathf.Cos(a) * 0.017f, 0.285f + Mathf.Sin(a) * 0.017f, -0.1125f), 0.0125f, C(0.62f, 0.36f, 0.42f, 0.7f), V(0.8f, 1, 0.35f)); } Ball(n, V(0, 0.285f, -0.1155f), 0.0065f, Brass); for (int k = 0; k < 5; k++) for (int j = 0; j < 3; j++) { float a = -Mathf.Pi / 2 + (k - 2) * 0.55f; foreach (int s in new[] { -1, 1 }) Ball(n, V(Mathf.Cos(a + s * 0.13f) * 0.176f, -0.006f - j * 0.05f, Mathf.Sin(a + s * 0.13f) * 0.1205f), 0.0032f, lace); }
    });

    static void Locker(Node3D r) => On(r, "", n =>
    {
        var g = C(0.22f, 0.29f, 0.265f, 0.85f); for (int i = 0; i < 3; i++)
        {
            float x = -0.46f + i * 0.46f; foreach (int s in new[] { -1, 1 }) { RBox(n, V(x + s * 0.17f, 0.95f, -0.2355f), V(0.012f, 1.66f, 0.005f), 0.002f, g); RBox(n, V(x, 0.95f + s * 0.83f, -0.2355f), V(0.328f, 0.012f, 0.005f), 0.002f, g); } foreach (float y in new[] { 0.3f, 0.95f, 1.6f }) Cyl(n, V(x - 0.2f, y, -0.2365f), 0.0085f, 0.08f, Steel, null, 12); for (int j = 0; j < 4; j++) Box(n, V(x, 0.2f + j * 0.04f, -0.2355f), V(0.22f, 0.012f, 0.004f), Dark); Lines(n, V(x, 1.43f, -0.2375f), 0.085f, 2, 0.018f, Dark, 10 + i);
            Torus(n, V(x + 0.15f, 0.925f, -0.2475f), 0.013f, 0.0032f, Steel, V(90, 0, 0)); if (i != 1) { RBox(n, V(x + 0.15f, 0.895f, -0.2475f), V(0.034f, 0.032f, 0.014f), 0.004f, Brass); Cyl(n, V(x + 0.15f, 0.893f, -0.2555f), 0.0032f, 0.002f, Dark, V(90, 0, 0), 10); } foreach (int s in new[] { -1, 1 }) RBox(n, V(x + s * 0.18f, 0.01f, -0.18f), V(0.05f, 0.02f, 0.05f), 0.004f, Dark);
        }
        var q = new Random(1434); for (int i = 0; i < 16; i++) { float x = (float)q.NextDouble() * 1.2f - 0.6f, y = 0.4f + (float)q.NextDouble() * 0.9f; Rod(n, V(x, y, -0.2342f), V(x + 0.02f, y - 0.05f - (float)q.NextDouble() * 0.12f, -0.2342f), 0.0016f, Steel, 0.0005f); } RBox(n, V(0.46f, 1.955f, 0), V(0.3f, 0.1f, 0.3f), 0.03f, C(0.34f, 0.36f, 0.37f, 0.95f)); RBox(n, V(0, 1.909f, 0), V(1.4f, 0.032f, 0.47f), 0.004f, g);
    });

    static void Gauge(Node3D r)
    {
        On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.148f, t * 0.188f, -0.0605f), 0.0085f, 0.004f, Steel, V(90, 0, 0), 14); for (int i = 0; i < 51; i++) if (i % 5 != 0) { float a = Mathf.Pi * 1.25f - i * Mathf.Pi * 0.03f; Box(n, V(Mathf.Cos(a) * 0.113f, 0.05f + Mathf.Sin(a) * 0.113f, -0.0667f), V(0.009f, 0.0016f, 0.0008f), Dark, V(0, 0, a * 57.3f)); } for (int i = 0; i < 6; i++) { float a = Mathf.Pi * 1.25f - i * Mathf.Pi * 0.3f; Box(n, V(Mathf.Cos(a) * 0.084f, 0.05f + Mathf.Sin(a) * 0.084f, -0.0667f), V(0.013f, 0.0095f, 0.0008f), i > 3 ? C(0.6f, 0.08f, 0.06f) : Dark); }
            Lines(n, V(0, 0.006f, -0.0667f), 0.06f, 2, 0.011f, Dark, 5); RBox(n, V(0, -0.145f, -0.062f), V(0.22f, 0.06f, 0.006f), 0.002f, C(0.75f, 0.6f, 0.12f, 0.9f)); Lines(n, V(0, -0.132f, -0.0655f), 0.17f, 2, 0.024f, Dark, 6, 0.0012f); foreach (var (x, c) in new[] { (-0.13f, C(0.15f, 0.5f, 0.2f, 0.4f, 0, 0.5f)), (0.13f, C(0.6f, 0.1f, 0.06f, 0.4f)) }) { Ball(n, V(x, -0.095f, -0.06f), 0.0105f, c); Torus(n, V(x, -0.095f, -0.0605f), 0.0125f, 0.0028f, Steel, V(90, 0, 0)); } Tube(n, new[] { V(0.08f, 0.2f, -0.03f), V(0.08f, 0.3f, -0.026f), V(0.08f, 0.5f, -0.018f) }, _ => 0.0135f, Steel, 10, 12); Cyl(n, V(0.08f, 0.22f, -0.03f), 0.021f, 0.02f, Dark, null, 6);
        });
        On(r, "Needle", n => { Cyl(n, V(0, 0, -0.001f), 0.012f, 0.007f, Steel, V(90, 0, 0), 18); Box(n, V(-0.02f, 0, 0), V(0.032f, 0.0105f, 0.0018f), Dark); });
    }

    // ---------------------------------------------------------------- 144

    /// <summary>Three strands laid round a rope's middle line, so that it's rope and not hose.</summary>
    static void Strands(Node3D n, IList<Vector3> line, float r, float lay, int per = 7) { float len = 0; var acc = new float[line.Count]; for (int i = 1; i < line.Count; i++) { len += line[i].DistanceTo(line[i - 1]); acc[i] = len; } int c = Math.Max(8, (int)(len / lay * per)); for (int k = 0; k < 3; k++) { var p = new Vector3[c + 1]; int j = 0; for (int i = 0; i <= c; i++) { float d = len * i / c; while (j < line.Count - 2 && acc[j + 1] < d) j++; var dir = (line[j + 1] - line[j]).Normalized(); var at = line[j] + dir * (d - acc[j]); var side = dir.Cross(Mathf.Abs(dir.Y) > 0.95f ? Vector3.Right : Vector3.Up).Normalized(); var up = side.Cross(dir); float a = d / lay * Mathf.Tau + k * Mathf.Tau / 3; p[i] = at + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r * 0.62f; } Inst(AnnexMesh.Tube(p, _ => r * 0.52f, 5), k == 1 ? HempDark : Hemp, n); } }

    static void Coil(Node3D r)
    {
        // the rope itself, stranded, in place of the smooth one
        foreach (var c in r.GetChildren()) if (c is MeshInstance3D { Mesh: ArrayMesh } m) m.Visible = false; On(r, "", n =>
        {
            var p = new List<Vector3>(); for (int i = 0; i <= 150; i++) { float a = i * 0.42f, k = i / 150f, up = k < 0.5f ? k * 2 : 2 - k * 2, rr = Mathf.Lerp(0.33f, 0.272f, Mathf.SmoothStep(0.44f, 0.56f, k)) + Mathf.Sin(i * 1.7f) * 0.003f; p.Add(V(Mathf.Cos(a) * rr, 0.027f + up * 0.235f, Mathf.Sin(a) * rr)); } Strands(n, p, 0.0265f, 0.17f, 6);
            var e = new List<Vector3>(); var q = new[] { V(0.33f, 0.027f, 0), V(0.35f, 0.026f, -0.16f), V(0.5f, 0.026f, -0.3f), V(0.68f, 0.026f, -0.26f), V(0.78f, 0.026f, -0.4f) }; for (int i = 0; i <= 40; i++) { float t = i / 40f * 4; int j = Mathf.Min((int)t, 3); e.Add(q[j].CubicInterpolate(q[j + 1], q[Math.Max(j - 1, 0)], q[Math.Min(j + 2, 4)], t - j)); } Strands(n, e, 0.0265f, 0.17f, 6);
            for (int i = 0; i < 9; i++) { float a = i * 0.7f; var c = V(0.788f, 0.026f, -0.412f); Tube(n, new[] { c, c + V(0.02f, Mathf.Sin(a) * 0.012f, -0.028f), c + V(0.03f + Mathf.Cos(a) * 0.016f, Mathf.Max(-0.022f, Mathf.Sin(a) * 0.022f), -0.055f + Mathf.Cos(a) * 0.01f) }, t => 0.0048f - 0.0035f * t, Hemp, 8, 5); } for (int i = 0; i < 5; i++) Torus(n, V(0.752f + i * 0.0045f, 0.026f, -0.355f - i * 0.0072f), 0.0285f, 0.0045f, Dark, V(90, -32, 0));
            for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.9f; float c = Mathf.Cos(a), s = Mathf.Sin(a); Tube(n, new[] { V(c * 0.235f, 0.02f, s * 0.235f), V(c * 0.238f, 0.29f, s * 0.238f), V(c * 0.364f, 0.29f, s * 0.364f), V(c * 0.366f, 0.02f, s * 0.366f) }, _ => 0.009f, HempDark, 30, 7); Ball(n, V(c * 0.3f, 0.302f, s * 0.3f), 0.021f, HempDark); }   // tied off in three places
            var g = new Random(144); for (int i = 0; i < 60; i++) { float a = (float)g.NextDouble() * Mathf.Tau, y = 0.03f + (float)g.NextDouble() * 0.23f; var c = V(Mathf.Cos(a) * 0.355f, y, Mathf.Sin(a) * 0.355f); Rod(n, c, c + V(Mathf.Cos(a) * 0.016f, 0.008f, Mathf.Sin(a) * 0.016f + 0.006f), 0.0009f, Hemp, 0.0003f); }
        });
    }

    static void Mount(Node3D r)
    {
        On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.42f, 0.064f, 0), V(0.022f, 0.009f, 0.8f), 0.002f, C(0.62f, 0.47f, 0.08f, 0.85f)); RBox(n, V(0, 0.064f, s * 0.42f), V(0.8f, 0.009f, 0.022f), 0.002f, C(0.62f, 0.47f, 0.08f, 0.85f)); foreach (int t in new[] { -1, 1 }) { Cyl(n, V(s * 0.38f, 0.0625f, t * 0.38f), 0.045f, 0.006f, Steel, null, 22); Cyl(n, V(s * 0.38f, 0.092f, t * 0.38f), 0.0155f, 0.02f, Steel, null, 14); Box(n, V(s * 0.05f, 0.078f, t * 0.046f), V(0.012f, 0.03f, 0.03f), Dark, V(t * -45, 0, 0)); } for (int i = 0; i < 9; i++) Ball(n, V(s * 0.066f, 0.0615f, -0.036f + i * 0.009f), 0.0055f, Dark); BoltX(n, V(s * 0.068f, 0.079f, 0.02f), 0.0065f, Dark); BoltX(n, V(s * 0.068f, 0.079f, -0.02f), 0.0065f, Dark); }
            RBox(n, V(0.24f, 0.0635f, -0.3f), V(0.2f, 0.007f, 0.09f), 0.002f, C(0.75f, 0.74f, 0.68f, 0.9f)); LinesFlat(n, V(0.24f, 0.0675f, -0.322f), 0.16f, 3, 0.021f, Dark, 144); for (int k = 0; k < 14; k++) { float a = k * 0.9f; Rod(n, V(Mathf.Cos(a) * 0.042f, 0.2f + k * 0.008f, Mathf.Sin(a) * 0.042f), V(Mathf.Cos(a + 0.8f) * 0.044f, 0.206f + k * 0.008f, Mathf.Sin(a + 0.8f) * 0.044f), 0.0032f, HempDark); }
            Tube(n, new[] { V(0.03f, 0.19f, 0.02f), V(0.075f, 0.15f, 0.05f), V(0.1f, 0.09f, 0.09f), V(0.16f, 0.077f, 0.13f) }, _ => 0.0115f, Hemp, 20, 7); for (int i = 0; i < 6; i++) Rod(n, V(0.16f, 0.077f, 0.13f), V(0.19f + i % 3 * 0.008f, 0.066f + i % 2 * 0.014f, 0.14f + i * 0.007f), 0.0032f, Hemp, 0.0012f);
        });
        if (r.FindChild("Jade", true, false) is Node3D j) Ring(j);
    }

    static void Ring(Node3D r) => On(r, "", n =>
    {
        // cloud scrolls and clasped hands cut into the jade, a vein through it, a gold collar where it was mended
        var j = C(0.15f, 0.34f, 0.21f, 0.4f); var hi = C(0.36f, 0.6f, 0.43f, 0.35f); foreach (int f in new[] { -1, 1 }) for (int i = 0; i < 12; i++) { float a = (i + 0.5f) * Mathf.Tau / 12; var c = V(Mathf.Cos(a) * 0.075f, Mathf.Sin(a) * 0.075f, f * 0.0208f); var p = new Vector3[9]; for (int k = 0; k < 9; k++) { float b = k * 0.62f + a, q = 0.0095f - k * 0.0009f; p[k] = c + V(Mathf.Cos(b) * q, Mathf.Sin(b) * q, -f * q * q * 9f); } Tube(n, p, _ => 0.0015f, i % 2 == 0 ? hi : j, 16, 5); }
        for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 24; Ball(n, V(Mathf.Cos(a) * 0.0955f, Mathf.Sin(a) * 0.0955f, 0), 0.0038f, i % 2 == 0 ? j : hi); } foreach (int s in new[] { -1, 1 }) { var a = Mathf.DegToRad(118); Torus(n, V(Mathf.Cos(a) * 0.075f, Mathf.Sin(a) * 0.075f, 0) + V(-Mathf.Sin(a), Mathf.Cos(a), 0) * s * 0.0105f, 0.0212f, 0.0026f, Brass, V(0, 0, 118)); } { var p = new Vector3[8]; for (int k = 0; k < 8; k++) { float a = 3.6f + k * 0.1f; p[k] = V(Mathf.Cos(a) * (0.075f + 0.004f * Mathf.Sin(k * 1.9f)), Mathf.Sin(a) * 0.075f, -0.0208f); } Tube(n, p, _ => 0.0013f, C(0.55f, 0.68f, 0.56f, 0.4f), 16, 5); }
    });

    static void Oxygen(Node3D r) => On(r, "", n =>
    {
        var b = C(0.13f, 0.225f, 0.35f, 0.65f); var wh = C(0.82f, 0.82f, 0.8f, 0.7f); var web = C(0.16f, 0.16f, 0.14f, 1f); foreach (float y in new[] { 0.034f, 0.3f }) Torus(n, V(0, y, 0), 0.0545f, 0.0032f, b); Torus(n, V(0, 0.018f, 0), 0.05f, 0.008f, Dark); Torus(n, V(0, 0.272f, 0), 0.0552f, 0.0028f, wh); Lines(n, V(0, 0.228f, -0.0572f), 0.038f, 7, 0.0125f, Dark, 144, 0.0006f); Box(n, V(0, 0.137f, -0.0567f), V(0.05f, 0.016f, 0.0014f), C(0.6f, 0.12f, 0.08f, 0.9f));
        // carrying strap and buckle, the valve block with its little gauge, the hose's clips, the mask's skirt, valve and elastic
        foreach (float y in new[] { 0.085f, 0.115f }) Torus(n, V(0, y, 0), 0.0562f, 0.0045f, web); RBox(n, V(-0.03f, 0.1f, -0.0515f), V(0.03f, 0.05f, 0.008f), 0.002f, Steel, V(0, 30, 0)); Tube(n, new[] { V(-0.056f, 0.11f, 0.015f), V(-0.088f, 0.2f, 0.02f), V(-0.07f, 0.33f, 0.01f), V(-0.02f, 0.352f, 0.01f) }, _ => 0.0055f, web, 22, 6); RBox(n, V(0, 0.376f, 0), V(0.036f, 0.026f, 0.034f), 0.005f, Brass); Cyl(n, V(-0.005f, 0.378f, -0.03f), 0.0165f, 0.014f, Steel, V(90, 0, 0), 22); Cyl(n, V(-0.005f, 0.378f, -0.0375f), 0.0135f, 0.0015f, wh, V(90, 0, 0), 22); Rod(n, V(-0.005f, 0.378f, -0.0392f), V(0.003f, 0.386f, -0.0392f), 0.0009f, C(0.6f, 0.1f, 0.08f)); for (int i = 0; i < 7; i++) { float a = Mathf.Pi * (1.2f - i * 0.23f); Rod(n, V(-0.005f + Mathf.Cos(a) * 0.0098f, 0.378f + Mathf.Sin(a) * 0.0098f, -0.0386f), V(-0.005f + Mathf.Cos(a) * 0.012f, 0.378f + Mathf.Sin(a) * 0.012f, -0.0386f), 0.0005f, Dark); }
        for (int i = 0; i < 10; i++) { float a = i * Mathf.Tau / 10; Rod(n, V(Mathf.Cos(a) * 0.0258f, 0.399f, Mathf.Sin(a) * 0.0258f), V(Mathf.Cos(a) * 0.0258f, 0.411f, Mathf.Sin(a) * 0.0258f), 0.0032f, Dark); } Cyl(n, V(0, 0.414f, 0), 0.007f, 0.006f, Steel, null, 12); foreach (var c in new[] { V(0.035f, 0.369f, 0), V(0.0875f, 0.09f, -0.0575f) }) Cyl(n, c, 0.0092f, 0.01f, Steel, c.X < 0.05f ? V(0, 0, 90) : V(14, 0, 0), 14); var mk = V(0.085f, 0.02f, -0.075f); Torus(n, mk + V(0, 0.001f, 0), 0.0445f, 0.0055f, C(0.12f, 0.12f, 0.125f, 1f)); foreach (int s in new[] { -1, 1 }) { Cyl(n, mk + V(s * 0.026f, 0.037f, -0.008f), 0.0095f, 0.009f, C(0.3f, 0.3f, 0.31f, 0.8f), V(0, 0, s * -38), 16); Tube(n, new[] { mk + V(s * 0.043f, 0.008f, 0), mk + V(s * 0.055f, -0.008f, 0.03f), mk + V(s * 0.03f, -0.0155f, 0.058f), mk + V(0, -0.0158f, 0.063f) }, _ => 0.0032f, web, 16, 5); }
    });

    static void Gloves(Node3D r)
    {
        var l = C(0.33f, 0.22f, 0.11f, 1f); var pad = C(0.5f, 0.36f, 0.2f, 1f); var th = C(0.74f, 0.66f, 0.48f, 1f); foreach (int s in new[] { -1, 1 }) On(r, "G" + s, n =>
        {
            // a leather patch over the back, stitched all round; knuckle pads, seams between the fingers, a strap and buckle, creases, and wear from the rope
            RBox(n, V(0, 0.0155f, 0.014f), V(0.058f, 0.0042f, 0.062f), 0.0016f, pad); foreach (int t in new[] { -1, 1 }) for (int i = 0; i < 7; i++) { Box(n, V(t * 0.0255f, 0.0179f, -0.01f + i * 0.008f), V(0.0012f, 0.0009f, 0.0046f), th); if (i < 6) Box(n, V(-0.02f + i * 0.008f, 0.0179f, 0.014f + t * 0.0275f), V(0.0046f, 0.0009f, 0.0012f), th); }
            for (int i = 0; i < 4; i++) { RBox(n, V(-0.0315f + i * 0.021f, 0.0118f, -0.0345f), V(0.0175f, 0.009f, 0.0145f), 0.004f, pad); float tip = -0.1f + Mathf.Abs(i - 1.5f) * 0.008f; var a = V(-0.031f + i * 0.021f, 0, -0.035f); var b = V(-0.034f + i * 0.023f, 0.002f, tip); foreach (float t in new[] { 0.38f, 0.66f }) Torus(n, a.Lerp(b, t), 0.0101f - t * 0.0012f, 0.0013f, l, V(90, 0, 0)); Ball(n, b, 0.0098f, l, V(1, 1, 0.9f)); Rod(n, a.Lerp(b, 0.12f) + V(0, 0.0104f, 0), a.Lerp(b, 0.95f) + V(0, 0.0092f, 0), 0.0008f, th); }
            Ball(n, V(-s * 0.0685f, 0, -0.036f), 0.0095f, l); RBox(n, V(0, 0.001f, 0.0735f), V(0.099f, 0.0405f, 0.0165f), 0.012f, l); RBox(n, V(s * 0.012f, 0.0208f, 0.0735f), V(0.024f, 0.004f, 0.022f), 0.0015f, Steel); Box(n, V(s * 0.012f, 0.0232f, 0.0735f), V(0.013f, 0.0012f, 0.013f), Dark); Rod(n, V(s * 0.008f, 0.0242f, 0.0735f), V(s * 0.024f, 0.0242f, 0.0735f), 0.0012f, Steel); Tube(n, new[] { V(-0.044f, 0.0165f, 0.096f), V(0, 0.0195f, 0.0975f), V(0.044f, 0.0165f, 0.096f) }, _ => 0.0026f, l, 10, 6); Tube(n, new[] { V(-0.012f, 0.019f, 0.095f), V(0, 0.027f, 0.112f), V(0.012f, 0.019f, 0.095f) }, _ => 0.0022f, l, 12, 6);
        });
    }

    // ---------------------------------------------------------------- 145

    static void Phone(Node3D r)
    {
        var g = C(0.13f, 0.14f, 0.155f, 0.65f); var s0 = C(0.4f, 0.42f, 0.45f, 0.55f, 0.15f); var ink = C(0.05f, 0.09f, 0.04f, 0.8f); var wh = C(0.8f, 0.82f, 0.8f, 0.8f);
        On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.036f, 0.0008f, 0.01f + t * 0.044f), 0.0065f, 0.003f, Dark, null, 12); RBox(n, V(0, 0.0355f, 0.012f), V(0.066f, 0.006f, 0.042f), 0.0025f, g); RBox(n, V(-0.018f, 0.0355f, -0.0355f), V(0.032f, 0.004f, 0.012f), 0.0015f, s0); Lines(n, V(-0.018f, 0.0225f, -0.0508f), 0.03f, 1, 0.008f, wh, 145, 0.0008f); Tube(n, new[] { V(0.02f, 0.012f, 0.07f), V(0.025f, 0.006f, 0.09f), V(0.06f, 0.004f, 0.1f), V(0.09f, 0.004f, 0.075f), V(0.13f, 0.004f, 0.09f) }, _ => 0.0028f, Dark, 26, 6); Torus(n, V(0.035f, 0.0355f, -0.035f), 0.0075f, 0.0014f, s0); Cyl(n, V(0.02f, 0.012f, 0.071f), 0.0045f, 0.006f, Dark, V(90, 0, 0), 12); Rod(n, V(-0.0508f, 0.018f, -0.035f), V(-0.0508f, 0.018f, 0.055f), 0.0009f, g); Rod(n, V(0.0508f, 0.018f, -0.035f), V(0.0508f, 0.018f, 0.055f), 0.0009f, g);
        });
        On(r, "Set", h =>
        {
            // the bezel, an earpiece and a mouthpiece, what each key says, the display's little figures, seams, side buttons, an aerial tip
            foreach (int s in new[] { -1, 1 }) { RBox(h, V(0, 0.125f + s * 0.0185f, -0.0146f), V(0.042f, 0.0032f, 0.0036f), 0.001f, g); RBox(h, V(s * 0.0205f, 0.125f, -0.0146f), V(0.0032f, 0.04f, 0.0036f), 0.001f, g); Tube(h, new[] { V(s * 0.0263f, 0.02f, 0), V(s * 0.0263f, 0.085f, 0), V(s * 0.0263f, 0.15f, 0) }, _ => 0.0008f, g, 6, 5); }
            for (int i = 0; i < 5; i++) Box(h, V(-0.012f + i * 0.006f, 0.1535f, -0.0142f), V(0.0032f, 0.0016f, 0.0012f), Dark); for (int i = 0; i < 7; i++) Cyl(h, V(-0.009f + i % 4 * 0.006f + i / 4 * 0.003f, 0.0165f - i / 4 * 0.0045f, -0.0142f), 0.0011f, 0.001f, Dark, V(90, 0, 0), 8); for (int j = 0; j < 4; j++) for (int i = 0; i < 3; i++) { Box(h, V(-0.013f + i * 0.013f, 0.0798f - j * 0.013f, -0.0166f), V(0.0024f, 0.0036f, 0.0005f), wh); Box(h, V(-0.013f + i * 0.013f, 0.0765f - j * 0.013f, -0.0166f), V(0.0052f, 0.001f, 0.0005f), wh); }
            for (int i = 0; i < 8; i++) Box(h, V(0.0135f - i * 0.0038f, 0.127f, -0.0163f), V(0.0022f, 0.0068f, 0.0005f), ink); Box(h, V(0.008f, 0.1365f, -0.0163f), V(0.012f, 0.0022f, 0.0005f), ink); for (int i = 0; i < 3; i++) Box(h, V(-0.0105f - i * 0.0022f, 0.1358f + i * 0.0006f, -0.0163f), V(0.0013f, 0.0026f + i * 0.0012f, 0.0005f), ink); Box(h, V(0.003f, 0.1155f, -0.0163f), V(0.022f, 0.0022f, 0.0005f), ink); foreach (int s in new[] { -1, 1 }) Torus(h, V(s * 0.013f, 0.096f, -0.0166f), 0.0014f, 0.0005f, wh, V(90, 0, 0)); Cyl(h, V(0, 0.096f, -0.0155f), 0.0042f, 0.0034f, s0, V(90, 0, 0), 16);
            foreach (float y in new[] { 0.118f, 0.132f }) RBox(h, V(0.0265f, y, 0), V(0.0026f, 0.0095f, 0.007f), 0.0008f, g); Ball(h, V(0.017f, 0.21f, 0.004f), 0.0062f, g); Torus(h, V(0.017f, 0.172f, 0.004f), 0.0062f, 0.0014f, s0); RBox(h, V(0, 0.07f, 0.0142f), V(0.04f, 0.075f, 0.003f), 0.001f, s0); for (int i = 0; i < 4; i++) Box(h, V(0, 0.095f + i * 0.0032f, 0.0161f), V(0.014f, 0.0012f, 0.0008f), g); RBox(h, V(0, 0.15f, 0.0142f), V(0.024f, 0.01f, 0.003f), 0.001f, g);
        });
    }

    static void Case(Node3D r) => On(r, "", n =>
    {
        var g = C(0.24f, 0.26f, 0.27f, 0.85f); var ye = C(0.75f, 0.6f, 0.12f, 0.9f); foreach (int s in new[] { -1, 1 })
        {
            // clamps on the glass, a gasket, panel lines and vents in the pedestal, a skirting, corner irons
            foreach (int t in new[] { -1, 1 }) { RBox(n, V(s * 0.283f, 0.93f, t * 0.283f), V(0.035f, 0.032f, 0.035f), 0.005f, Dark); RBox(n, V(s * 0.283f, 1.342f, t * 0.283f), V(0.035f, 0.03f, 0.035f), 0.005f, Dark); BoltY(n, V(s * 0.283f, 1.36f, t * 0.283f), 0.0075f, Steel); BoltY(n, V(s * 0.31f, 0.918f, t * 0.31f), 0.0085f, Steel); RBox(n, V(s * 0.3f, 0.45f, t * 0.3f), V(0.034f, 0.88f, 0.034f), 0.005f, g); } Box(n, V(s * 0.28f, 0.92f, 0), V(0.02f, 0.012f, 0.53f), Dark); Box(n, V(0, 0.92f, s * 0.28f), V(0.53f, 0.012f, 0.02f), Dark); RBox(n, V(s * 0.315f, 0.04f, 0), V(0.016f, 0.08f, 0.64f), 0.004f, Dark); RBox(n, V(0, 0.04f, s * 0.315f), V(0.618f, 0.08f, 0.0155f), 0.004f, Dark); for (int i = 0; i < 6; i++) RBox(n, V(s * 0.3115f, 0.2f + i * 0.03f, 0), V(0.006f, 0.012f, 0.3f), 0.002f, Dark);
        }
        RBox(n, V(0, 0.42f, -0.3115f), V(0.44f, 0.5f, 0.008f), 0.003f, g); Cyl(n, V(0.18f, 0.44f, -0.318f), 0.013f, 0.008f, Steel, V(90, 0, 0), 18); Box(n, V(0.18f, 0.44f, -0.3225f), V(0.003f, 0.012f, 0.002f), Dark); foreach (float y in new[] { 0.26f, 0.58f }) Cyl(n, V(-0.226f, y, -0.3155f), 0.007f, 0.06f, Steel, null, 12); RBox(n, V(-0.02f, 0.58f, -0.3165f), V(0.2f, 0.09f, 0.004f), 0.001f, ye); Lines(n, V(-0.02f, 0.604f, -0.3192f), 0.16f, 3, 0.024f, Dark, 145, 0.001f);
        // the microphone somebody taped to the glass, and its lead
        Cyl(n, V(-0.17f, 1.09f, -0.292f), 0.019f, 0.012f, Dark, V(90, 0, 0), 20); Torus(n, V(-0.17f, 1.09f, -0.298f), 0.0145f, 0.0025f, Steel, V(90, 0, 0)); foreach (int s in new[] { -1, 1 }) Box(n, V(-0.17f, 1.09f + s * 0.0f, -0.2995f - s * 0.0012f), V(0.085f, 0.013f, 0.0012f), C(0.62f, 0.62f, 0.58f, 0.9f), V(0, 0, s * 42)); Tube(n, new[] { V(-0.17f, 1.075f, -0.294f), V(-0.175f, 0.99f, -0.3f), V(-0.2f, 0.93f, -0.338f), V(-0.2f, 0.86f, -0.337f), V(-0.24f, 0.5f, -0.325f), V(-0.24f, 0.06f, -0.33f), V(-0.3f, 0.008f, -0.36f) }, _ => 0.0042f, Dark, 44, 6);
    });

    static void Audio(Node3D r)
    {
        On(r, "", n =>
        {
            var g = C(0.11f, 0.115f, 0.125f, 0.75f); var wh = C(0.8f, 0.79f, 0.72f, 0.85f); var lit = C(0.85f, 0.66f, 0.3f, 0.5f, 0, 0.5f); Basis t7 = Basis.FromEuler(new Vector3(Mathf.DegToRad(-7), 0, 0)); var o = V(-0.3f, 0.81f, 0.05f); Vector3 T(float x, float z, float up = 0) => o + t7 * V(x + 0.3f, 0.05f + up, z);
            // the desk: two meters, a row of switches, level marks, strip labels, cheeks, screws
            foreach (int s in new[] { -1, 1 }) { RBox(n, o + V(s * 0.356f, 0.004f, 0), V(0.018f, 0.125f, 0.42f), 0.006f, Wood, V(-7, 0, 0)); foreach (int t in new[] { -1, 1 }) Cyl(n, T(-0.3f + s * 0.335f, t * 0.18f, 0.001f), 0.0055f, 0.003f, Steel, V(-7, 0, 0), 12); } for (int i = 0; i < 8; i++) { float x = -0.58f + i * 0.08f; for (int k = 0; k < 6; k++) foreach (int s in new[] { -1, 1 }) Box(n, T(x + s * 0.0145f, -0.12f + k * 0.028f, 0.0006f), V(0.008f, 0.0012f, 0.0016f), wh, V(-7, 0, 0)); Rod(n, V(x, 0.8935f, 0.148f), V(x + 0.006f, 0.8935f, 0.141f), 0.0012f, wh); RBox(n, T(x, -0.172f, 0.002f), V(0.018f, 0.007f, 0.011f), 0.002f, i % 4 == 1 ? C(0.6f, 0.15f, 0.1f, 0.6f, 0, 0.4f) : g, V(-7, 0, 0)); } Box(n, T(-0.3f, -0.145f, 0.0006f), V(0.62f, 0.0014f, 0.012f), wh, V(-7, 0, 0)); for (int i = 0; i < 8; i++) Box(n, T(-0.58f + i * 0.08f, -0.145f, 0.0017f), V(0.03f, 0.0008f, 0.004f), Dark, V(-7, 0, 0));
            // the recorder: tape across the heads, guides, keys, a counter, a lit meter, vents, handle
            float zf = -0.0315f; Tube(n, new[] { V(0.225f, 0.875f, -0.0405f), V(0.29f, 0.79f, -0.0405f), V(0.42f, 0.783f, -0.0415f), V(0.55f, 0.79f, -0.0405f), V(0.615f, 0.875f, -0.0405f) }, _ => 0.0022f, C(0.22f, 0.13f, 0.09f, 0.6f), 30, 5); foreach (float x in new[] { 0.29f, 0.55f }) { Cyl(n, V(x, 0.794f, zf - 0.008f), 0.007f, 0.016f, Steel, V(90, 0, 0), 14); } RBox(n, V(0.42f, 0.797f, zf - 0.007f), V(0.08f, 0.022f, 0.014f), 0.003f, Steel); for (int i = 0; i < 5; i++) RBox(n, V(0.35f + i * 0.026f, 0.772f, zf - 0.005f), V(0.02f, 0.01f, 0.012f), 0.002f, i == 4 ? C(0.6f, 0.13f, 0.09f) : wh); RBox(n, V(0.62f, 0.79f, zf - 0.003f), V(0.06f, 0.036f, 0.008f), 0.002f, g); Box(n, V(0.62f, 0.79f, zf - 0.0077f), V(0.05f, 0.027f, 0.001f), lit); Rod(n, V(0.62f, 0.781f, zf - 0.009f), V(0.608f, 0.8f, zf - 0.009f), 0.0009f, Dark); RBox(n, V(0.22f, 0.79f, zf - 0.003f), V(0.056f, 0.02f, 0.008f), 0.002f, g); for (int i = 0; i < 4; i++) Box(n, V(0.238f - i * 0.012f, 0.79f, zf - 0.0077f), V(0.008f, 0.012f, 0.001f), wh);
            foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 5; i++) RBox(n, V(0.42f + s * 0.2515f, 0.85f + i * 0.016f, 0.14f), V(0.004f, 0.006f, 0.16f), 0.001f, Dark); RBox(n, V(0.42f + s * 0.225f, 0.956f, zf - 0.001f), V(0.04f, 0.007f, 0.007f), 0.002f, Steel); } Tube(n, new[] { V(0.33f, 0.96f, 0.12f), V(0.335f, 0.985f, 0.12f), V(0.505f, 0.985f, 0.12f), V(0.51f, 0.96f, 0.12f) }, _ => 0.007f, Dark, 24, 8);
            // the headphones' cushions and lead; leads down the back; a log, a mug
            foreach (float x in new[] { 0.24f, 0.42f }) { float s = x < 0.3f ? 1 : -1; Torus(n, V(x + s * 0.015f, 0.795f, -0.2f), 0.025f, 0.0105f, C(0.07f, 0.065f, 0.065f, 1f), V(0, 0, 90)); Cyl(n, V(x - s * 0.0155f, 0.795f, -0.2f), 0.021f, 0.004f, Steel, V(0, 0, 90), 20); } Tube(n, new[] { V(0.225f, 0.77f, -0.2f), V(0.18f, 0.7645f, -0.25f), V(0.08f, 0.7645f, -0.27f), V(0.09f, 0.7645f, -0.21f), V(0.16f, 0.765f, -0.17f), V(0.17f, 0.772f, -0.08f), V(0.2f, 0.778f, -0.03f) }, _ => 0.0032f, Dark, 44, 6); foreach (float x in new[] { -0.45f, -0.15f, 0.35f }) Tube(n, new[] { V(x, 0.82f, 0.25f), V(x + 0.02f, 0.8f, 0.31f), V(x + 0.04f, 0.7f, 0.365f), V(x + 0.1f, 0.2f, 0.36f), V(x + 0.14f, 0.012f, 0.33f) }, _ => 0.0055f, Dark, 26, 6);
            foreach (int s in new[] { -1, 1 }) RBox(n, V(0, 0.7f, s * 0.3f), V(1.35f, 0.04f, 0.025f), 0.004f, Dark);
        });
        foreach (var s in new[] { "Spool0", "Spool1" }) On(r, s, n => { Torus(n, V(0, 0, -0.0045f), 0.0755f, 0.0028f, Steel, V(90, 0, 0)); Cyl(n, V(0, 0, -0.0095f), 0.0175f, 0.006f, Steel, V(90, 0, 0), 22); for (int i = 0; i < 3; i++) Box(n, V(Mathf.Cos(i * 2.09f) * 0.009f, Mathf.Sin(i * 2.09f) * 0.009f, -0.0128f), V(0.009f, 0.003f, 0.001f), Dark, V(0, 0, i * 120)); foreach (float q in new[] { 0.045f, 0.056f, 0.065f }) Torus(n, V(0, 0, -0.0046f), q, 0.0008f, C(0.33f, 0.21f, 0.14f, 0.6f), V(90, 0, 0)); });
    }

    static void Foam(Node3D r) => On(r, "", n => { var m = C(0.115f, 0.12f, 0.13f, 1f); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.4945f, 0, -0.0165f), V(0.007f, 0.996f, 0.018f), m); Box(n, V(0, s * 0.4945f, -0.0165f), V(0.982f, 0.007f, 0.018f), m); } for (int i = 0; i < 7; i++) if (i is 2 or 4) foreach (int s in new[] { -1, 1 }) { var c = V(-0.5f + i * 0.1667f, s * 0.1667f, -0.0165f); Cyl(n, c, 0.013f, 0.004f, Steel, V(90, 0, 0), 16); Box(n, c + V(0, 0, -0.0025f), V(0.014f, 0.0025f, 0.001f), Dark, V(0, 0, i * 20)); } });
}
