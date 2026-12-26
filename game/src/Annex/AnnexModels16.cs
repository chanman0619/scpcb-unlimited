using System;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-136 to 140 (AnnexModels16b: 141 to 145). Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels16
{
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Plank => AnnexKit.Mat("wood.jpg");
    static StandardMaterial3D Clay => C(0.5f, 0.31f, 0.22f, 0.98f);
    static StandardMaterial3D Sack => C(0.56f, 0.48f, 0.35f, 1f);
    static StandardMaterial3D Brass => C(0.56f, 0.43f, 0.2f, 0.6f, 0.3f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "doll136_0": Doll(r, Clay, Clay, 0.2f, 0); return true;
            case "doll136_1": Doll(r, C(0.45f, 0.32f, 0.19f, 0.95f), C(0.33f, 0.22f, 0.13f, 0.95f), 0.28f, 1); return true;
            case "doll136_2": Doll(r, C(0.36f, 0.37f, 0.38f, 0.7f, 0.25f), C(0.42f, 0.26f, 0.17f, 0.9f), 0.15f, 2); return true;
            case "doll136_3": Doll(r, Sack, C(0.33f, 0.2f, 0.24f, 1f), 0.24f, 3); return true;
            case "doll136_4": Doll(r, C(0.66f, 0.62f, 0.55f, 0.98f), C(0.25f, 0.3f, 0.36f, 1f), 0.12f, 4); return true;
            case "case136": Case136(r); return true;
            case "figure136": Figure136(r); return true;
            case "princess137": Princess(r); return true;
            case "bear137": Bear(r); return true;
            case "soldier137": Soldier(r); return true;
            case "train137": Train(r); return true;
            case "duck137": Duck(r); return true;
            case "truck137": if (AnnexModels.Make("truck115") is { } big) { big.Scale = Vector3.One * 9; r.AddChild(big); } return true;
            case "toybear137": Toy(r, Bear, 0.13f); return true;
            case "toysoldier137": Toy(r, Soldier, 0.11f); return true;
            case "toytrain137": Toy(r, Train, 0.085f); return true;
            case "toyduck137": Toy(r, Duck, 0.09f); return true;
            case "toyprincess137": Toy(r, Princess, 0.17f); return true;
            case "brush137": Brush(r); return true;
            case "bin137": Bin(r); return true;
            case "meadow137_0": Meadow(r, 0); return true;
            case "meadow137_1": Meadow(r, 1); return true;
            case "teaparty137": TeaParty(r); return true;
            case "oldman138": OldMan(r); return true;
            case "stand138": Stand(r); return true;
            case "bag138": Bag(r); return true;
            case "sarcophagus138": Sarcophagus(r); return true;
            case "photos138": Photos(r); return true;
            case "terminal139": Terminal(r); return true;
            case "leymap139": LeyMap(r); return true;
            case "crack139": Crack(r); return true;
            case "book140": Tome(r, C(0.035f, 0.035f, 0.04f, 0.9f), true); return true;
            case "page140": Box(r, V(0, 0.001f, 0), V(0.21f, 0.002f, 0.297f), Paper); return true;
            case "copy140": Tome(r, C(0.16f, 0.2f, 0.26f, 0.95f), false); return true;
            case "lid140": Lid(r); return true;
            case "case140": SealCase(r); return true;
            case "burntray140": BurnTray(r); return true;
            case "relics140": Relics(r); return true;
            case "carving140": Carving(r); return true;
            case "mask140": Mask(r, false); return true;
            case "mask140b": Mask(r, true); return true;
            case "spear140": Spear(r); return true;
            case "staff140": Staff(r); return true;
            case "robe140": Robe(r); return true;
        }
        return AnnexModels16b.Make(name, r);
    }

    static void Toy(Node3D r, Action<Node3D> full, float s) { var n = Sub(r, "Toy", Vector3.Zero); full(n); n.Scale = Vector3.One * s; }

    // ---------------------------------------------------------------- 136

    /// <summary>A crude doll in a sewn or carved smock, standing with its feet at 0; h tall.</summary>
    static void Doll(Node3D r, Material body, Material smock, float h, int k)
    {
        var n = Sub(r, "Doll", Vector3.Zero); var dark = C(0.06f, 0.05f, 0.05f, 0.9f); float u = h;
        foreach (int s in new[] { -1, 1 })
        {
            Rod(n, V(s * 0.085f, 0.02f, 0) * u, V(s * 0.075f, 0.36f, 0) * u, 0.052f * u, body, 0.06f * u); Ball(n, V(s * 0.09f, 0.025f, -0.03f) * u, 0.055f * u, body, V(0.9f, 0.55f, 1.5f));
            Rod(n, V(s * 0.17f, 0.67f, 0) * u, V(s * (0.27f + k * 0.012f), 0.42f, -0.03f - k * 0.02f) * u, 0.045f * u, body, 0.034f * u); Ball(n, V(s * (0.27f + k * 0.012f), 0.4f, -0.03f - k * 0.02f) * u, 0.045f * u, body);
        }
        Inst(Lathe(new[] { new Vector2(0.001f, 0.28f), new Vector2(0.21f, 0.27f), new Vector2(0.2f, 0.32f), new Vector2(0.15f, 0.5f), new Vector2(0.165f, 0.64f), new Vector2(0.1f, 0.72f), new Vector2(0.001f, 0.73f) }), smock, n, null, null, Vector3.One * u);
        Cyl(n, V(0, 0.75f, 0) * u, 0.05f * u, 0.07f * u, body, null, 14); BallHi(n, V(0.01f * (k - 2), 0.88f, 0) * u, 0.13f * u, body, V(0.92f, 1.08f, 0.95f));
        // a face pressed in with a thumb and a nail
        foreach (int s in new[] { -1, 1 }) Ball(n, V(s * 0.045f + 0.01f * (k - 2), 0.9f, -0.112f) * u, 0.02f * u, dark, V(1, 1, 0.5f));
        Tube(n, new[] { V(-0.06f, 0.845f, -0.103f) * u, V(0, 0.82f, -0.122f) * u, V(0.06f, 0.845f, -0.103f) * u }, _ => 0.008f * u, dark, 10, 7);
        for (int i = 0; i < 9; i++) { float a = i * 0.72f + 0.4f; Tube(n, new[] { V(0, 1.0f, 0.01f) * u, V(Mathf.Sin(a) * 0.12f, 0.95f, Mathf.Abs(Mathf.Cos(a)) * 0.12f) * u, V(Mathf.Sin(a) * 0.16f, 0.72f - 0.02f * (i % 3), Mathf.Abs(Mathf.Cos(a)) * 0.13f + 0.02f) * u }, t => (0.024f - 0.012f * t) * u, k % 2 == 0 ? dark : C(0.34f, 0.2f, 0.1f, 1), 8, 7); }
        if (k == 3) for (int i = 0; i < 4; i++) Box(n, V(0, 0.4f + i * 0.07f, -0.168f + i * 0.004f) * u, V(0.05f, 0.008f, 0.006f) * u, dark, V(0, 0, i % 2 * 40 - 20));
    }

    /// <summary>The table with the locked clear case; its floor is at 0.8, the case 0.5 m to a side.</summary>
    static void Case136(Node3D r)
    {
        RBox(r, V(0, 0.77f, 0), V(1.1f, 0.05f, 0.8f), 0.01f, Steel); Legs(r, 0.48f, 0.33f, 0.745f, 0.045f, Dark); foreach (int s in new[] { -1, 1 }) Box(r, V(0, 0.2f, s * 0.33f), V(0.92f, 0.03f, 0.025f), Dark);
        Box(r, V(0, 0.806f, 0), V(0.52f, 0.02f, 0.52f), Dark); var g = Glass(0.12f);
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.25f, 1.066f, 0), V(0.008f, 0.5f, 0.5f), g); Box(r, V(0, 1.066f, s * 0.25f), V(0.49f, 0.5f, 0.008f), g); foreach (int t in new[] { -1, 1 }) Box(r, V(s * 0.25f, 1.066f, t * 0.25f), V(0.014f, 0.5f, 0.014f), Steel); }
        Box(r, V(0, 1.32f, 0), V(0.52f, 0.012f, 0.52f), g); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.255f, 1.32f, 0), V(0.012f, 0.02f, 0.53f), Steel); Box(r, V(0, 1.32f, s * 0.255f), V(0.5f, 0.02f, 0.012f), Steel); }
        // the glove port, and the lock that has never been any use
        Torus(r, V(0.255f, 1.02f, 0), 0.085f, 0.014f, Dark, V(0, 0, 90)); Cyl(r, V(0.262f, 1.02f, 0), 0.078f, 0.012f, C(0.09f, 0.09f, 0.1f, 1f), V(0, 0, 90), 26);
        RBox(r, V(0, 1.27f, -0.268f), V(0.05f, 0.06f, 0.024f), 0.006f, Brass); Torus(r, V(0, 1.305f, -0.268f), 0.017f, 0.005f, Steel, V(90, 0, 0));
        Box(r, V(-0.4f, 0.797f, -0.2f), V(0.21f, 0.003f, 0.29f), Paper, V(0, 12, 0)); Box(r, V(0.42f, 0.797f, -0.25f), V(0.12f, 0.004f, 0.08f), C(0.75f, 0.6f, 0.12f, 0.9f), V(0, -8, 0));
    }

    /// <summary>SCP-136-2 as the card allows it: the doll grown to two metres, clay under a floor-length sack smock, no body to it. Hovers.</summary>
    static void Figure136(Node3D r)
    {
        var clay = C(0.43f, 0.28f, 0.21f, 1f); var pale = C(0.62f, 0.55f, 0.44f, 1f); var dark = C(0.03f, 0.025f, 0.025f, 1f); var iris = C(0.09f, 0.03f, 0.02f, 0.4f);
        Inst(Lathe(new[] { new Vector2(0.001f, 0.06f), new Vector2(0.3f, 0.02f), new Vector2(0.33f, 0.1f), new Vector2(0.27f, 0.6f), new Vector2(0.2f, 1.05f), new Vector2(0.24f, 1.38f), new Vector2(0.17f, 1.5f), new Vector2(0.001f, 1.53f) }, 40), Sack, r);
        var rng = new Random(136); float U() => (float)rng.NextDouble();
        for (int i = 0; i < 26; i++) { float a = i * Mathf.Tau / 26 + U() * 0.1f, w = 0.32f; Tube(r, new[] { V(Mathf.Cos(a) * w, 0.16f, Mathf.Sin(a) * w), V(Mathf.Cos(a) * w * 1.02f, 0.02f, Mathf.Sin(a) * w), V(Mathf.Cos(a + 0.1f) * w * 0.9f, -0.12f - U() * 0.16f, Mathf.Sin(a + 0.1f) * w * 0.9f) }, t => 0.014f - 0.01f * t, Sack, 7, 6); }
        for (int i = 0; i < 7; i++) Box(r, V(0.05f + (i % 2) * 0.01f, 0.5f + i * 0.12f, -0.275f + i * 0.012f), V(0.07f, 0.012f, 0.012f), dark, V(8, 0, i % 2 * 50 - 25));
        // arms too long, held out
        foreach (int s in new[] { -1, 1 })
        {
            var a = Sub(r, s < 0 ? "ArmL" : "ArmR", V(s * 0.22f, 1.4f, 0)); Tube(a, new[] { V(0, 0, 0), V(s * 0.16f, -0.3f, -0.1f), V(s * 0.1f, -0.52f, -0.42f) }, t => 0.062f - 0.022f * t, clay, 16, 12); Tube(a, new[] { V(-s * 0.02f, 0.02f, 0), V(s * 0.1f, -0.16f, -0.05f), V(s * 0.16f, -0.31f, -0.11f) }, t => 0.075f + 0.02f * t, Sack, 10, 14);
            for (int f = 0; f < 4; f++) Tube(a, new[] { V(s * 0.1f + (f - 1.5f) * 0.022f, -0.52f, -0.43f), V(s * 0.1f + (f - 1.5f) * 0.034f, -0.55f, -0.54f), V(s * 0.1f + (f - 1.5f) * 0.04f, -0.64f, -0.6f) }, t => 0.013f - 0.006f * t, clay, 8, 7);
        }
        Cyl(r, V(0, 1.56f, 0), 0.062f, 0.16f, clay, null, 18); var h = Sub(r, "Head", V(0, 1.78f, 0));
        BallHi(h, Vector3.Zero, 0.19f, clay, V(0.9f, 1.12f, 0.95f)); Ball(h, V(0, -0.1f, -0.05f), 0.13f, clay, V(1.12f, 0.8f, 0.95f));
        foreach (int s in new[] { -1, 1 }) { Ball(h, V(s * 0.07f, 0.045f, -0.14f), 0.05f, dark, V(1.1f, 1.1f, 0.55f)); Ball(h, V(s * 0.07f, 0.045f, -0.155f), 0.038f, pale, V(1, 1, 0.5f)); Ball(h, V(s * 0.068f, 0.043f, -0.166f), 0.032f, iris, V(1, 1, 0.45f)); }
        // a mouth far too wide, stitched at the corners
        Tube(h, new[] { V(-0.165f, -0.03f, -0.08f), V(-0.09f, -0.105f, -0.155f), V(0, -0.125f, -0.172f), V(0.09f, -0.105f, -0.155f), V(0.165f, -0.03f, -0.08f) }, t => 0.012f + 0.02f * Mathf.Sin(t * Mathf.Pi), dark, 24, 10);
        for (int i = 0; i < 13; i++) { float t = (i - 6) / 6f; Box(h, V(t * 0.12f, -0.112f + t * t * 0.052f, -0.182f + t * t * 0.055f), V(0.013f, 0.027f, 0.008f), pale, V(0, t * -38, t * 20)); }
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Box(h, V(s * (0.13f + i * 0.016f), -0.058f + i * 0.02f, -0.12f + i * 0.02f), V(0.006f, 0.04f, 0.008f), dark, V(0, s * -40, s * 25));
        for (int i = 0; i < 30; i++) { float a = -0.15f + i * (Mathf.Pi + 0.3f) / 29; Tube(h, new[] { V(0, 0.2f, 0.02f), V(Mathf.Cos(a) * 0.17f, 0.1f, Mathf.Sin(a) * 0.17f), V(Mathf.Cos(a) * 0.21f, -0.15f, Mathf.Sin(a) * 0.19f), V(Mathf.Cos(a) * 0.2f + U() * 0.05f, -0.42f - U() * 0.22f, Mathf.Sin(a) * 0.2f) }, t => 0.017f - 0.012f * t, dark, 12, 6); }
    }

    // ---------------------------------------------------------------- 137 (all life-size; the toys are the same, small)

    static void Princess(Node3D r)
    {
        var skin = C(0.86f, 0.68f, 0.58f, 0.75f); var dress = C(0.66f, 0.34f, 0.5f, 0.85f); var trim = C(0.88f, 0.78f, 0.82f, 0.85f); var hair = C(0.78f, 0.6f, 0.26f, 0.8f); var gold = Brass;
        Inst(Lathe(new[] { new Vector2(0.001f, 0.02f), new Vector2(0.52f, 0.02f), new Vector2(0.54f, 0.08f), new Vector2(0.44f, 0.42f), new Vector2(0.27f, 0.82f), new Vector2(0.135f, 1.03f), new Vector2(0.155f, 1.16f), new Vector2(0.18f, 1.32f), new Vector2(0.11f, 1.42f), new Vector2(0.001f, 1.43f) }, 44), dress, r);
        Torus(r, V(0, 0.07f, 0), 0.53f, 0.022f, trim); Torus(r, V(0, 0.43f, 0), 0.435f, 0.012f, trim); Torus(r, V(0, 1.03f, 0), 0.137f, 0.016f, trim); for (int i = 0; i < 16; i++) { float a = i * Mathf.Tau / 16; Tube(r, new[] { V(Mathf.Cos(a) * 0.525f, 0.09f, Mathf.Sin(a) * 0.525f), V(Mathf.Cos(a) * 0.375f, 0.6f, Mathf.Sin(a) * 0.375f), V(Mathf.Cos(a) * 0.15f, 1.0f, Mathf.Sin(a) * 0.15f) }, _ => 0.007f, trim, 10, 6); }
        foreach (int s in new[] { -1, 1 })
        {
            var a = Sub(r, s < 0 ? "ArmL" : "ArmR", V(s * 0.17f, 1.34f, 0)); BallHi(a, V(s * 0.02f, -0.02f, 0), 0.085f, trim, V(1, 0.9f, 1)); Tube(a, new[] { V(s * 0.02f, -0.05f, 0), V(s * 0.09f, -0.28f, -0.02f), V(s * 0.05f, -0.46f, -0.17f) }, t => 0.035f - 0.01f * t, skin, 12, 12); Ball(a, V(s * 0.05f, -0.48f, -0.2f), 0.034f, skin, V(0.8f, 0.7f, 1.35f)); Torus(a, V(s * 0.09f, -0.27f, -0.02f), 0.034f, 0.003f, gold);   // the seam every doll has at the elbow
        }
        Cyl(r, V(0, 1.45f, 0), 0.043f, 0.12f, skin, null, 18); Torus(r, V(0, 1.42f, 0), 0.07f, 0.008f, gold);
        var h = Sub(r, "Head", V(0, 1.61f, 0)); BallHi(h, Vector3.Zero, 0.125f, skin, V(0.92f, 1.12f, 0.98f)); Ball(h, V(0, 0.03f, 0.02f), 0.135f, hair, V(1, 1.05f, 0.95f)); Ball(h, V(0, -0.02f, -0.02f), 0.121f, skin, V(0.94f, 1.05f, 0.98f));
        foreach (int s in new[] { -1, 1 }) { Ball(h, V(s * 0.043f, 0.012f, -0.121f), 0.022f, C(0.95f, 0.95f, 0.95f, 0.4f), V(1.1f, 1, 0.4f)); Ball(h, V(s * 0.043f, 0.012f, -0.128f), 0.0145f, C(0.16f, 0.35f, 0.6f, 0.3f), V(1, 1, 0.35f)); Ball(h, V(s * 0.043f, 0.012f, -0.1325f), 0.007f, C(0.02f, 0.02f, 0.02f, 0.3f), V(1, 1, 0.3f)); Tube(h, new[] { V(s * 0.022f, 0.046f, -0.121f), V(s * 0.045f, 0.055f, -0.118f), V(s * 0.066f, 0.045f, -0.108f) }, _ => 0.003f, C(0.5f, 0.36f, 0.14f), 6, 6); Ball(h, V(s * 0.07f, -0.036f, -0.1f), 0.022f, C(0.86f, 0.5f, 0.47f, 0.9f), V(1, 0.8f, 0.3f)); Tube(h, new[] { V(s * 0.1f, 0.06f, 0.02f), V(s * 0.145f, -0.08f, 0.03f), V(s * 0.12f, -0.26f, 0.02f), V(s * 0.15f, -0.42f, 0.0f) }, t => 0.05f - 0.025f * t + 0.008f * Mathf.Sin(t * 26), hair, 26, 12); }
        Tube(h, new[] { V(-0.03f, -0.066f, -0.114f), V(0, -0.077f, -0.12f), V(0.03f, -0.066f, -0.114f) }, _ => 0.0065f, C(0.7f, 0.2f, 0.25f, 0.6f), 10, 8); Ball(h, V(0, -0.028f, -0.126f), 0.011f, skin);
        Torus(h, V(0, 0.125f, 0.0f), 0.085f, 0.009f, gold); for (int i = 0; i < 7; i++) { float a = -Mathf.Pi / 2 + (i - 3) * 0.42f; float q = 0.055f - Mathf.Abs(i - 3) * 0.009f; Cyl(h, V(Mathf.Cos(a) * 0.085f, 0.125f + q / 2, Mathf.Sin(a) * 0.085f), 0.011f, q, gold, null, 8, 0.002f); Ball(h, V(Mathf.Cos(a) * 0.085f, 0.127f + q, Mathf.Sin(a) * 0.085f), 0.007f, C(0.65f, 0.15f, 0.3f, 0.3f)); }
    }

    static void Bear(Node3D r)
    {
        var fur = C(0.36f, 0.23f, 0.13f, 1f); var pale = C(0.6f, 0.45f, 0.29f, 1f); var dark = C(0.04f, 0.035f, 0.03f, 0.6f); var b = Sub(r, "Body", Vector3.Zero);
        Blob(b, V(0, 0.98f, 0.18f), 0.52f, fur, V(0.95f, 0.92f, 1.45f), 137, 0.09f, 20, 28); Blob(b, V(0, 1.18f, -0.34f), 0.4f, fur, V(1, 0.95f, 0.95f), 138, 0.08f, 18, 24); Ball(b, V(0, 0.68f, 0.1f), 0.36f, pale, V(0.85f, 0.6f, 1.5f)); Ball(b, V(0, 1.05f, 0.95f), 0.09f, fur);
        foreach (var (n, x, z) in new[] { ("LegFL", -0.28f, -0.42f), ("LegFR", 0.28f, -0.42f), ("LegBL", -0.28f, 0.6f), ("LegBR", 0.28f, 0.6f) })
        {
            var l = Sub(b, n, V(x, 0.85f, z)); Tube(l, new[] { V(0, 0.08f, 0), V(0, -0.35f, 0.03f), V(0, -0.72f, -0.02f) }, t => 0.2f - 0.07f * t, fur, 14, 16); Ball(l, V(0, -0.76f, -0.07f), 0.145f, fur, V(1, 0.6f, 1.3f)); for (int i = 0; i < 4; i++) Tube(l, new[] { V(-0.08f + i * 0.053f, -0.77f, -0.23f), V(-0.083f + i * 0.055f, -0.8f, -0.3f), V(-0.083f + i * 0.055f, -0.845f, -0.33f) }, t => 0.016f - 0.012f * t, dark, 6, 7);
        }
        var h = Sub(b, "Head", V(0, 1.38f, -0.72f)); Blob(h, Vector3.Zero, 0.27f, fur, V(1, 0.95f, 1), 139, 0.05f, 16, 22); Ball(h, V(0, -0.07f, -0.24f), 0.15f, pale, V(0.9f, 0.75f, 1.15f)); Ball(h, V(0, 0.0f, -0.4f), 0.05f, dark, V(1.25f, 0.8f, 0.8f));
        foreach (int s in new[] { -1, 1 }) { Ball(h, V(s * 0.19f, 0.21f, 0.02f), 0.095f, fur, V(1, 1, 0.5f)); Ball(h, V(s * 0.19f, 0.21f, -0.025f), 0.06f, pale, V(1, 1, 0.4f)); Cyl(h, V(s * 0.105f, 0.065f, -0.238f), 0.032f, 0.02f, dark, V(78, s * -20, 0), 18); }   // button eyes, still
        var jaw = Sub(h, "Jaw", V(0, -0.13f, -0.16f)); Ball(jaw, V(0, -0.03f, -0.1f), 0.11f, pale, V(0.85f, 0.4f, 1.2f)); for (int i = 0; i < 6; i++) Cyl(jaw, V(-0.06f + i * 0.024f, 0.025f, -0.2f + Mathf.Abs(i - 2.5f) * 0.012f), 0.009f, 0.045f, C(0.9f, 0.86f, 0.74f, 0.5f), null, 8, 0.001f);
        // the seam it was stuffed through, with stitches as thick as rope, and the ribbon
        for (int i = 0; i < 9; i++) Box(b, V(0, 0.64f + 0.01f * i, -0.25f + i * 0.1f), V(0.09f, 0.02f, 0.018f), pale, V(0, i % 2 * 30 - 15, 0)); Tube(b, new[] { V(-0.3f, 1.2f, -0.55f), V(0, 1.02f, -0.72f), V(0.3f, 1.2f, -0.55f), V(0, 1.55f, -0.46f), V(-0.3f, 1.2f, -0.55f) }, _ => 0.028f, C(0.5f, 0.09f, 0.1f, 0.9f), 30, 8, true);
    }

    static void Soldier(Node3D r)
    {
        var g = C(0.2f, 0.3f, 0.15f, 0.62f); var gd = C(0.13f, 0.2f, 0.1f, 0.7f); var k = C(0.07f, 0.075f, 0.07f, 0.7f);   // one green plastic all over
        foreach (int s in new[] { -1, 1 })
        {
            var l = Sub(r, s < 0 ? "LegL" : "LegR", V(s * 0.11f, 0.92f, 0)); Tube(l, new[] { V(0, 0.02f, 0), V(s * 0.015f, -0.42f, -0.02f), V(s * 0.02f, -0.78f, 0.02f) }, t => 0.1f - 0.03f * t, g, 14, 14); RBox(l, V(s * 0.02f, -0.86f, -0.045f), V(0.11f, 0.12f, 0.29f), 0.035f, gd); Cyl(l, V(s * 0.02f, -0.73f, 0.015f), 0.075f, 0.16f, gd, null, 18, 0.08f);
        }
        RBox(r, V(0, 1.18f, 0), V(0.42f, 0.56f, 0.25f), 0.09f, g); Cyl(r, V(0, 0.95f, 0), 0.19f, 0.09f, gd, null, 24); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.14f, 0.96f, -0.17f), V(0.1f, 0.12f, 0.07f), 0.015f, gd); RBox(r, V(s * 0.1f, 1.27f, -0.13f), V(0.11f, 0.11f, 0.04f), 0.015f, gd); } RBox(r, V(0, 1.2f, 0.19f), V(0.32f, 0.38f, 0.16f), 0.04f, gd); Cyl(r, V(0, 1.44f, 0.2f), 0.07f, 0.38f, g, V(0, 0, 90), 18);
        foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * 0.23f, 1.38f, 0), 0.085f, g); Tube(r, s > 0 ? new[] { V(0.24f, 1.37f, 0), V(0.3f, 1.12f, -0.06f), V(0.13f, 1.17f, -0.27f) } : new[] { V(-0.24f, 1.37f, 0), V(-0.24f, 1.13f, -0.24f), V(-0.02f, 1.22f, -0.5f) }, t => 0.06f - 0.015f * t, g, 14, 12); Ball(r, s > 0 ? V(0.12f, 1.17f, -0.28f) : V(-0.01f, 1.215f, -0.52f), 0.046f, g); }
        var gun = Sub(r, "Gun", V(0.07f, 1.25f, -0.35f)); RBox(gun, V(0, 0, 0), V(0.05f, 0.085f, 0.4f), 0.012f, k); Cyl(gun, V(0, 0.015f, -0.42f), 0.013f, 0.46f, k, V(90, 0, 0), 14); RBox(gun, V(0.01f, -0.025f, 0.27f), V(0.045f, 0.11f, 0.22f), 0.015f, k, V(10, 0, 0)); RBox(gun, V(0, -0.11f, -0.05f), V(0.03f, 0.16f, 0.06f), 0.008f, k, V(14, 0, 0)); Sub(gun, "Muzzle", V(0, 0.015f, -0.66f));
        Cyl(r, V(0, 1.49f, 0), 0.06f, 0.1f, g, null, 16); var h = Sub(r, "Head", V(0, 1.63f, 0)); BallHi(h, Vector3.Zero, 0.115f, g, V(0.9f, 1.15f, 1)); Inst(Lathe(new[] { new Vector2(0.158f, -0.005f), new Vector2(0.165f, 0.0f), new Vector2(0.145f, 0.06f), new Vector2(0.09f, 0.125f), new Vector2(0.001f, 0.145f) }, 32), gd, h, V(0, 0.03f, 0.005f)); foreach (int s in new[] { -1, 1 }) { Ball(h, V(s * 0.04f, 0.004f, -0.1f), 0.017f, gd, V(1.1f, 0.7f, 0.5f)); Tube(h, new[] { V(s * 0.135f, 0.03f, -0.02f), V(s * 0.11f, -0.07f, -0.05f), V(0, -0.125f, -0.075f) }, _ => 0.007f, gd, 10, 6); } RBox(h, V(0, -0.03f, -0.115f), V(0.026f, 0.05f, 0.03f), 0.01f, g); Box(h, V(0, -0.073f, -0.105f), V(0.05f, 0.009f, 0.012f), gd);
    }

    static void Train(Node3D r)
    {
        var red = C(0.55f, 0.11f, 0.08f, 0.6f); var blue = C(0.13f, 0.24f, 0.46f, 0.6f); var ye = C(0.8f, 0.62f, 0.14f, 0.6f); var k = C(0.08f, 0.08f, 0.09f, 0.7f); var gr = C(0.2f, 0.42f, 0.22f, 0.6f);
        RBox(r, V(0, 0.44f, 0), V(1.0f, 0.16f, 2.5f), 0.04f, k); Cyl(r, V(0, 0.98f, -0.35f), 0.44f, 1.5f, blue, V(90, 0, 0), 40); foreach (float z in new[] { -0.95f, -0.35f, 0.25f }) Torus(r, V(0, 0.98f, z), 0.445f, 0.022f, ye, V(90, 0, 0));
        Cyl(r, V(0, 0.98f, -1.13f), 0.46f, 0.08f, k, V(90, 0, 0), 40); Cyl(r, V(0, 0.98f, -1.18f), 0.3f, 0.05f, red, V(90, 0, 0), 32); Cyl(r, V(0, 1.32f, -1.2f), 0.09f, 0.14f, ye, V(90, 0, 0), 24); Cyl(r, V(0, 1.32f, -1.28f), 0.075f, 0.02f, C(1f, 0.95f, 0.7f, 0.3f, 0, 1.6f), V(90, 0, 0), 24);
        Inst(Lathe(new[] { new Vector2(0.1f, 0), new Vector2(0.11f, 0.28f), new Vector2(0.19f, 0.42f), new Vector2(0.19f, 0.5f), new Vector2(0.14f, 0.5f), new Vector2(0.001f, 0.44f) }, 28), k, r, V(0, 1.38f, -0.75f)); Ball(r, V(0, 1.42f, -0.2f), 0.15f, ye, V(1, 0.9f, 1)); Sub(r, "Stack", V(0, 1.92f, -0.75f));
        RBox(r, V(0, 1.18f, 0.78f), V(1.02f, 1.32f, 0.82f), 0.04f, red); RBox(r, V(0, 1.9f, 0.78f), V(1.22f, 0.1f, 1.05f), 0.04f, gr); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.505f, 1.45f, 0.78f), V(0.03f, 0.42f, 0.44f), 0.02f, k); Box(r, V(s * 0.523f, 1.45f, 0.78f), V(0.006f, 0.34f, 0.36f), C(0.75f, 0.72f, 0.5f, 0.6f)); Cyl(r, V(s * 0.3f, 1.55f, 0.365f), 0.11f, 0.02f, k, V(90, 0, 0), 24); }
        var wn = 0; foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { -0.8f, 0.0f, 0.8f }) { var w = Sub(r, "Wheel" + wn++, V(s * 0.55f, 0.33f, z)); Cyl(w, Vector3.Zero, 0.33f, 0.12f, red, V(0, 0, 90), 32); Torus(w, Vector3.Zero, 0.31f, 0.035f, k, V(0, 0, 90)); Cyl(w, V(s * 0.068f, 0, 0), 0.07f, 0.03f, ye, V(0, 0, 90), 20); for (int i = 0; i < 6; i++) Box(w, V(s * 0.063f, 0, 0), V(0.012f, 0.56f, 0.045f), ye, V(i * 30, 0, 0)); }
        foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.66f, 0.33f, 0), V(0.045f, 0.07f, 1.75f), 0.015f, Steel); for (int i = 0; i < 7; i++) Rod(r, V(-0.42f + i * 0.14f, 0.4f, -1.25f), V((-0.42f + i * 0.14f) * 0.9f, 0.08f, -1.55f), 0.025f, ye); RBox(r, V(0, 0.09f, -1.55f), V(0.86f, 0.06f, 0.06f), 0.02f, ye);
        // a painted face on the smokebox: somebody's favourite
        foreach (int s in new[] { -1, 1 }) Ball(r, V(s * 0.1f, 1.05f, -1.2f), 0.035f, k, V(1, 1.4f, 0.4f)); Tube(r, new[] { V(-0.14f, 0.92f, -1.205f), V(0, 0.84f, -1.215f), V(0.14f, 0.92f, -1.205f) }, _ => 0.014f, k, 12, 8);
        var key = Sub(r, "Key", V(0, 1.1f, 1.21f)); Cyl(key, V(0, 0, 0.08f), 0.03f, 0.18f, Steel, V(90, 0, 0), 14); foreach (int s in new[] { -1, 1 }) Torus(key, V(s * 0.12f, 0, 0.2f), 0.1f, 0.025f, Steel, V(90, 0, 0));
    }

    static void Duck(Node3D r)
    {
        var y = C(0.86f, 0.68f, 0.1f, 0.5f); var o = C(0.8f, 0.33f, 0.07f, 0.5f); var k = C(0.03f, 0.03f, 0.03f, 0.3f);
        BallHi(r, V(0, 0.48f, 0.05f), 0.5f, y, V(0.98f, 0.92f, 1.25f)); Tube(r, new[] { V(0, 0.58f, 0.45f), V(0, 0.78f, 0.72f), V(0, 0.98f, 0.78f) }, t => 0.24f - 0.19f * t, y, 14, 18); foreach (int s in new[] { -1, 1 }) Ball(r, V(s * 0.44f, 0.56f, 0.14f), 0.27f, y, V(0.35f, 0.75f, 1.25f));
        var h = Sub(r, "Head", V(0, 1.14f, -0.32f)); BallHi(h, Vector3.Zero, 0.34f, y, V(0.95f, 1, 1)); Ball(r, V(0, 0.86f, -0.26f), 0.27f, y); Tube(h, new[] { V(-0.13f, -0.06f, -0.3f), V(0, -0.04f, -0.52f), V(0.13f, -0.06f, -0.3f) }, _ => 0.06f, o, 16, 12); Ball(h, V(0, -0.07f, -0.38f), 0.13f, o, V(1.1f, 0.42f, 1.1f));
        foreach (int s in new[] { -1, 1 }) { Ball(h, V(s * 0.15f, 0.09f, -0.275f), 0.06f, C(0.95f, 0.95f, 0.95f, 0.3f), V(1, 1.2f, 0.5f)); Ball(h, V(s * 0.148f, 0.09f, -0.302f), 0.035f, k, V(1, 1.2f, 0.4f)); }
        Torus(r, V(0, 0.07f, 0.06f), 0.27f, 0.012f, C(0.6f, 0.46f, 0.06f, 0.6f));
    }

    static void Brush(Node3D r) { var p = C(0.62f, 0.4f, 0.5f, 0.6f); RBox(r, V(0, 0.012f, -0.07f), V(0.062f, 0.018f, 0.1f), 0.009f, p); Rod(r, V(0, 0.012f, -0.02f), V(0, 0.012f, 0.1f), 0.009f, p, 0.012f); for (int i = 0; i < 6; i++) for (int j = 0; j < 9; j++) Cyl(r, V(-0.0225f + i * 0.009f, 0.029f, -0.108f + j * 0.0095f), 0.0013f, 0.018f, Dark, null, 5); }

    static void Bin(Node3D r)
    {
        var b = C(0.27f, 0.36f, 0.42f, 0.9f); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.34f, 0.3f, 0), V(0.03f, 0.58f, 0.5f), b); Box(r, V(0, 0.3f, s * 0.235f), V(0.65f, 0.58f, 0.03f), b); RBox(r, V(s * 0.34f, 0.6f, 0), V(0.05f, 0.03f, 0.54f), 0.01f, Dark); RBox(r, V(0, 0.6f, s * 0.25f), V(0.63f, 0.03f, 0.05f), 0.01f, Dark); }
        Box(r, V(0, 0.02f, 0), V(0.65f, 0.02f, 0.44f), b); Box(r, V(0, 0.42f, 0), V(0.64f, 0.01f, 0.43f), C(0.4f, 0.34f, 0.26f, 1f));
        // things nobody would mind being: blocks, a ball, a skipping rope
        var cs = new[] { C(0.6f, 0.17f, 0.12f), C(0.17f, 0.33f, 0.55f), C(0.75f, 0.58f, 0.13f), C(0.22f, 0.45f, 0.24f) }; var rng = new Random(137); for (int i = 0; i < 14; i++) RBox(r, V((float)rng.NextDouble() * 0.5f - 0.25f, 0.45f + (i % 3) * 0.028f, (float)rng.NextDouble() * 0.3f - 0.15f), Vector3.One * 0.055f, 0.006f, cs[i % 4], V((float)rng.NextDouble() * 60, (float)rng.NextDouble() * 90, 0)); Tube(r, new[] { V(0.2f, 0.5f, 0.1f), V(0.3f, 0.61f, 0.24f), V(0.27f, 0.45f, 0.29f), V(0.2f, 0.3f, 0.27f) }, _ => 0.009f, cs[0], 22, 8);
    }

    static void Meadow(Node3D r, int k)
    {
        Box(r, V(0, 0, -0.004f), V(1.3f, 0.86f, 0.006f), C(0.9f, 0.89f, 0.84f, 0.95f)); Box(r, V(0, 0.16f, -0.009f), V(1.22f, 0.46f, 0.004f), k == 0 ? C(0.5f, 0.68f, 0.82f, 0.95f) : C(0.8f, 0.62f, 0.45f, 0.95f)); Box(r, V(0, -0.23f, -0.009f), V(1.22f, 0.32f, 0.004f), C(0.32f, 0.5f, 0.2f, 0.95f));
        var g = new[] { C(0.25f, 0.42f, 0.17f, 0.95f), C(0.36f, 0.55f, 0.24f, 0.95f) }; foreach (var (x, w, m) in new[] { (-0.33f, 0.26f, 0), (0.3f, 0.3f, 1) }) Ball(r, V(x, -0.075f, -0.0115f), w, g[m], V(1.05f, 0.34f, 0.006f));
        Ball(r, V(k == 0 ? 0.4f : -0.36f, 0.27f, -0.0125f), 0.055f, C(0.95f, 0.85f, 0.45f, 0.9f), V(1, 1, 0.03f)); foreach (var (x, y) in new[] { (-0.3f, 0.29f), (-0.2f, 0.27f), (0.12f, 0.2f) }) Ball(r, V(k == 0 ? x : -x, y, -0.0125f), 0.07f, C(0.95f, 0.95f, 0.95f, 0.95f), V(1.5f, 0.5f, 0.02f));
        var rng = new Random(k + 5); var fl = new[] { C(0.8f, 0.2f, 0.2f), C(0.92f, 0.8f, 0.25f), C(0.93f, 0.92f, 0.95f) }; for (int i = 0; i < 40; i++) Ball(r, V((float)rng.NextDouble() * 1.12f - 0.56f, -0.36f + (float)rng.NextDouble() * 0.2f, -0.0135f), 0.008f + (float)rng.NextDouble() * 0.006f, fl[i % 3], V(1, 1, 0.12f));
        if (k == 1) { foreach (float x in new[] { 0.05f, 0.2f }) { Ball(r, V(x, -0.17f, -0.0135f), 0.05f, C(0.42f, 0.27f, 0.16f), V(1.4f, 0.75f, 0.03f)); Box(r, V(x + 0.075f, -0.13f, -0.0135f), V(0.025f, 0.08f, 0.002f), C(0.42f, 0.27f, 0.16f), V(0, 0, -30)); foreach (float q in new[] { -0.045f, 0.04f }) Box(r, V(x + q, -0.22f, -0.0135f), V(0.011f, 0.07f, 0.002f), C(0.42f, 0.27f, 0.16f)); } }
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Box(r, V(s * 0.62f, t * 0.4f, -0.009f), V(0.07f, 0.03f, 0.003f), C(0.8f, 0.76f, 0.55f, 0.6f), V(0, 0, s * t * 45));
    }

    static void TeaParty(Node3D r)
    {
        var w = C(0.84f, 0.8f, 0.78f, 0.85f); var p = C(0.72f, 0.45f, 0.55f, 0.85f); Cyl(r, V(0, 0.5f, 0), 0.5f, 0.035f, w, null, 40); Torus(r, V(0, 0.5f, 0), 0.5f, 0.018f, p); Cyl(r, V(0, 0.25f, 0), 0.045f, 0.48f, w, null, 18); Cyl(r, V(0, 0.025f, 0), 0.24f, 0.04f, w, null, 28);
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; var n = Sub(r, "Chair" + i, V(Mathf.Cos(a) * 0.86f, 0, Mathf.Sin(a) * 0.86f)); n.Rotation = new Vector3(0, -a + Mathf.Pi / 2, 0); RBox(n, V(0, 0.3f, 0), V(0.32f, 0.035f, 0.32f), 0.015f, p); Legs(n, 0.13f, 0.13f, 0.285f, 0.028f, w); RBox(n, V(0, 0.52f, 0.15f), V(0.32f, 0.3f, 0.026f), 0.012f, w); }
        for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; var at = V(Mathf.Cos(a) * 0.32f, 0.519f, Mathf.Sin(a) * 0.32f); Cyl(r, at + V(0, 0.004f, 0), 0.055f, 0.006f, w, null, 24); Cyl(r, at + V(0, 0.029f, 0), 0.026f, 0.044f, p, null, 20, 0.036f); Torus(r, at + V(0.04f, 0.03f, 0), 0.014f, 0.0035f, p, V(90, 0, 0)); }
        Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.05f, 0), new Vector2(0.078f, 0.045f), new Vector2(0.06f, 0.1f), new Vector2(0.03f, 0.118f), new Vector2(0.001f, 0.13f) }), w, r, V(0, 0.519f, 0)); Tube(r, new[] { V(0.07f, 0.55f, 0), V(0.11f, 0.58f, 0), V(0.125f, 0.625f, 0) }, t => 0.014f - 0.006f * t, w, 10, 10); Ball(r, V(0, 0.655f, 0), 0.012f, p);
    }

    // ---------------------------------------------------------------- 138: everything but the face is under the sheet

    /// <summary>Lies along z with his head at +z, on a bed whose top is at 0. "Head" turns, "Chest" breathes, and "Sit" is him sitting up.</summary>
    static void OldMan(Node3D r)
    {
        var skin = C(0.4f, 0.28f, 0.19f, 0.98f); var linen = C(0.72f, 0.69f, 0.62f, 1f); var wrap = C(0.68f, 0.61f, 0.48f, 1f); var lie = Sub(r, "Lie", Vector3.Zero);
        void Head(Node3D n, Vector3 at)
        {
            var h = Sub(n, "Head", at); BallHi(h, Vector3.Zero, 0.09f, skin, V(0.88f, 1, 1.15f)); Ball(h, V(0, -0.012f, -0.055f), 0.055f, skin, V(1, 1, 0.9f));
            foreach (int s in new[] { -1, 1 }) { Ball(h, V(s * 0.03f, 0.062f, -0.018f), 0.017f, C(0.25f, 0.17f, 0.12f, 1f), V(1.2f, 0.4f, 0.8f)); Tube(h, new[] { V(s * 0.045f, 0.063f, -0.017f), V(s * 0.03f, 0.072f, -0.017f), V(s * 0.014f, 0.066f, -0.017f) }, _ => 0.003f, skin, 6, 6); Ball(h, V(s * 0.08f, 0.0f, 0.005f), 0.022f, skin, V(0.4f, 0.9f, 1.2f)); }
            Tube(h, new[] { V(0, 0.07f, 0.0f), V(0, 0.098f, -0.032f), V(0, 0.078f, -0.044f) }, t => 0.009f + 0.005f * t, skin, 8, 8); Box(h, V(0, 0.066f, -0.068f), V(0.036f, 0.003f, 0.004f), C(0.2f, 0.12f, 0.09f, 1f));
            // bandages round the brow and the throat: what's under them is nobody's business
            Torus(h, V(0, 0, 0.042f), 0.081f, 0.013f, wrap, V(90, 0, 0)); Torus(h, V(0, 0, 0.026f), 0.085f, 0.012f, wrap, V(84, 0, 0)); Cyl(h, V(0, -0.022f, -0.13f), 0.045f, 0.09f, wrap, V(90, 0, 0), 18);
        }
        Head(lie, V(0, 0.14f, 0.62f)); RBox(lie, V(0, 0.05f, 0.66f), V(0.5f, 0.1f, 0.32f), 0.045f, linen);
        var chest = Sub(lie, "Chest", V(0, 0.06f, 0)); Blob(chest, V(0, 0.03f, 0.23f), 0.19f, linen, V(1.05f, 0.62f, 1.25f), 138, 0.05f, 14, 20); Blob(chest, V(0, 0.0f, -0.12f), 0.17f, linen, V(1.05f, 0.55f, 1.5f), 1381, 0.05f, 14, 20);
        Blanket(chest, V(0, -0.045f, 0), -0.95f, 0.43f, C(0.36f, 0.42f, 0.44f, 1f)); Blanket(chest, V(0, -0.033f, 0), 0.26f, 0.45f, linen);
        var sit = Sub(r, "Sit", V(0, 0, 0)); sit.Visible = false; Blob(sit, V(0, 0.33f, 0.36f), 0.2f, linen, V(1.0f, 1.5f, 0.7f), 1382, 0.05f, 14, 20); foreach (int s in new[] { -1, 1 }) Tube(sit, new[] { V(s * 0.16f, 0.5f, 0.36f), V(s * 0.22f, 0.3f, 0.26f), V(s * 0.06f, 0.2f, 0.1f) }, t => 0.05f - 0.018f * t, linen, 12, 12); Blanket(sit, V(0, -0.045f, 0), -0.95f, 0.16f, C(0.36f, 0.42f, 0.44f, 1f)); Blanket(sit, V(0, -0.033f, 0), 0.0f, 0.18f, linen); RBox(sit, V(0, 0.05f, 0.66f), V(0.5f, 0.1f, 0.32f), 0.045f, linen); var up = Sub(sit, "Up", V(0, 0.76f, 0.34f)); up.RotationDegrees = V(-90, 0, 0); Head(up, Vector3.Zero);
    }

    static void Stand(Node3D r)
    {
        Cyl(r, V(0, 0.02f, 0), 0.2f, 0.03f, Dark, null, 5); Rod(r, V(0, 0.03f, 0), V(0, 1.85f, 0), 0.012f, Steel); Tube(r, new[] { V(-0.12f, 1.8f, 0), V(0, 1.86f, 0), V(0.12f, 1.8f, 0) }, _ => 0.006f, Steel, 12, 7);
        RBox(r, V(0.12f, 1.67f, 0), V(0.115f, 0.2f, 0.038f), 0.015f, Glass(0.3f)); var l = Sub(r, "Level", V(0.12f, 1.575f, 0)); RBox(l, V(0, 0.09f, 0), V(0.1f, 0.18f, 0.028f), 0.01f, C(0.72f, 0.7f, 0.42f, 0.5f)); Cyl(r, V(0.12f, 1.52f, 0), 0.011f, 0.07f, Glass(0.4f), null, 12); Sub(r, "Drop", V(0.12f, 1.53f, 0)); RBox(r, V(0, 1.1f, -0.02f), V(0.11f, 0.16f, 0.07f), 0.01f, C(0.8f, 0.8f, 0.78f, 0.8f)); Box(r, V(0, 1.13f, -0.057f), V(0.07f, 0.035f, 0.002f), C(0.15f, 0.35f, 0.25f, 0.5f, 0, 0.6f));
    }

    static void Bag(Node3D r) { RBox(r, V(0, 0.016f, 0), V(0.1f, 0.03f, 0.18f), 0.012f, C(0.72f, 0.7f, 0.45f, 0.5f)); Box(r, V(0, 0.0325f, 0.01f), V(0.07f, 0.002f, 0.09f), Paper); for (int i = 0; i < 4; i++) Box(r, V(0, 0.0342f, -0.02f + i * 0.018f), V(0.05f - (i % 2) * 0.012f, 0.001f, 0.005f), Dark); Cyl(r, V(0, 0.016f, 0.1f), 0.008f, 0.03f, C(0.2f, 0.4f, 0.55f, 0.6f), V(90, 0, 0), 12); Torus(r, V(0, 0.016f, -0.095f), 0.01f, 0.003f, Paper); }

    static void Sarcophagus(Node3D r)
    {
        var st = C(0.58f, 0.49f, 0.35f, 1f); var dk = C(0.4f, 0.33f, 0.23f, 1f); var bl = C(0.17f, 0.3f, 0.42f, 0.95f); var rd = C(0.48f, 0.17f, 0.1f, 0.95f);
        foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.42f, 0.4f, 0), V(0.12f, 0.66f, 2.2f), 0.03f, st); RBox(r, V(0, 0.4f, s * 1.04f), V(0.74f, 0.66f, 0.12f), 0.03f, st); } Box(r, V(0, 0.12f, 0), V(0.74f, 0.1f, 1.98f), dk);
        for (int i = 0; i < 10; i++) foreach (int s in new[] { -1, 1 }) { float z = -0.9f + i * 0.2f; Box(r, V(s * 0.4825f, 0.62f, z), V(0.006f, 0.05f, 0.14f), i % 2 == 0 ? bl : rd); switch (i % 5) { case 0: Torus(r, V(s * 0.482f, 0.42f, z), 0.04f, 0.006f, dk, V(0, 0, 90)); break; case 1: Box(r, V(s * 0.482f, 0.42f, z), V(0.006f, 0.12f, 0.018f), dk); Box(r, V(s * 0.482f, 0.45f, z), V(0.006f, 0.018f, 0.08f), dk); break; case 2: for (int j = 0; j < 3; j++) Box(r, V(s * 0.482f, 0.38f + j * 0.035f, z), V(0.006f, 0.012f, 0.1f), dk, V(j % 2 * 24 - 12, 0, 0)); break; case 3: Ball(r, V(s * 0.482f, 0.42f, z), 0.045f, dk, V(0.1f, 0.6f, 1.2f)); break; default: Box(r, V(s * 0.482f, 0.42f, z), V(0.006f, 0.08f, 0.08f), dk, V(45, 0, 0)); break; } }
        // the lid, slid off against its side
        var lid = Sub(r, "Lid", V(0.86f, 0.46f, 0.12f)); lid.RotationDegrees = V(0, 3, -62); RBox(lid, Vector3.Zero, V(0.9f, 0.12f, 2.2f), 0.04f, st); Ball(lid, V(0, 0.07f, 0.78f), 0.19f, st, V(1, 0.5f, 1.1f)); foreach (int s in new[] { -1, 1 }) { RBox(lid, V(s * 0.2f, 0.07f, 0.72f), V(0.12f, 0.06f, 0.42f), 0.02f, bl); Ball(lid, V(s * 0.06f, 0.15f, 0.8f), 0.022f, dk, V(1.5f, 0.5f, 0.8f)); } for (int i = 0; i < 7; i++) Box(lid, V(0, 0.064f, 0.4f - i * 0.2f), V(0.6f - i * 0.03f, 0.012f, 0.05f), i % 2 == 0 ? bl : rd);
        for (int i = 0; i < 5; i++) Blob(r, V(-0.62f - (i % 2) * 0.1f, 0.03f, -0.8f + i * 0.42f), 0.05f, st, V(1, 0.6f, 1.2f), i, 0.2f, 8, 10);
    }

    static void Photos(Node3D r)
    {
        RBox(r, V(0, 0, -0.012f), V(1.3f, 0.86f, 0.022f), 0.006f, C(0.45f, 0.33f, 0.2f, 1f)); var rng = new Random(138);
        for (int i = 0; i < 6; i++) { var at = V(-0.42f + (i % 3) * 0.42f, 0.2f - i / 3 * 0.4f, -0.026f); var n = Sub(r, "Photo" + i, at); n.RotationDegrees = V(0, 0, (float)rng.NextDouble() * 8 - 4); Box(n, Vector3.Zero, V(0.34f, 0.27f, 0.003f), Paper); Box(n, V(0, 0.012f, -0.0025f), V(0.31f, 0.22f, 0.002f), C(0.33f, 0.29f, 0.23f, 0.9f)); var l = C(0.56f, 0.5f, 0.4f, 0.9f); var d = C(0.12f, 0.1f, 0.08f, 0.9f);
            if (i % 3 == 0) { for (int j = 0; j < 5; j++) Box(n, V(0, -0.075f + j * 0.018f, -0.0042f - j * 0.0004f), V(0.2f - j * 0.025f, 0.014f, 0.001f), l); Box(n, V(0, 0.05f, -0.0045f), V(0.06f, 0.08f, 0.001f), d); } else if (i % 3 == 1) { Box(n, V(0, -0.02f, -0.0042f), V(0.24f, 0.07f, 0.001f), l); Ball(n, V(0.08f, 0.03f, -0.0042f), 0.03f, l, V(1, 0.7f, 0.05f)); } else for (int j = 0; j < 4; j++) for (int k = 0; k < 5; k++) Box(n, V(-0.1f + k * 0.05f, -0.06f + j * 0.045f, -0.0042f), V(0.022f, 0.026f, 0.001f), (j + k) % 3 == 0 ? d : l);
            Ball(n, V(0, 0.125f, -0.008f), 0.007f, C(0.6f, 0.12f, 0.1f, 0.4f)); }
    }

    // ---------------------------------------------------------------- 139

    static void Terminal(Node3D r)
    {
        var bg = C(0.62f, 0.57f, 0.45f, 0.85f); var d = C(0.3f, 0.27f, 0.22f, 0.85f); RBox(r, V(0, 0.2f, 0.05f), V(0.46f, 0.38f, 0.4f), 0.03f, bg); RBox(r, V(0, 0.215f, -0.155f), V(0.38f, 0.29f, 0.03f), 0.012f, d); Box(r, V(0, 0.215f, -0.172f), V(0.33f, 0.24f, 0.004f), C(0.02f, 0.045f, 0.03f, 0.35f)); RBox(r, V(0, 0.022f, -0.3f), V(0.46f, 0.035f, 0.18f), 0.01f, bg, V(5, 0, 0));
        for (int j = 0; j < 4; j++) for (int i = 0; i < 13; i++) RBox(r, V(-0.19f + i * 0.0315f + j * 0.004f, 0.046f + (1 - j) * 0.0031f * -1, -0.24f - j * 0.036f), V(0.026f, 0.014f, 0.028f), 0.004f, i == 12 || i == 0 ? d : bg, V(5, 0, 0)); Cyl(r, V(0.19f, 0.045f, -0.168f), 0.008f, 0.008f, C(0.7f, 0.2f, 0.1f, 0.4f, 0, 0.8f), V(90, 0, 0), 12); for (int i = 0; i < 8; i++) Box(r, V(0.232f, 0.12f + i * 0.02f, 0.08f), V(0.006f, 0.007f, 0.24f), d);
    }

    static void LeyMap(Node3D r)
    {
        RBox(r, V(0, 0, -0.01f), V(1.7f, 1.06f, 0.018f), 0.005f, Plank); Box(r, V(0, 0, -0.021f), V(1.6f, 0.96f, 0.004f), C(0.78f, 0.72f, 0.56f, 0.95f)); var land = C(0.62f, 0.55f, 0.38f, 0.95f);
        // the lower forty-eight, more or less
        var o = new[] { (-0.68f, 0.34f), (-0.2f, 0.35f), (0.1f, 0.33f), (0.28f, 0.22f), (0.44f, 0.25f), (0.6f, 0.36f), (0.68f, 0.3f), (0.55f, 0.1f), (0.5f, -0.08f), (0.42f, -0.2f), (0.48f, -0.4f), (0.41f, -0.36f), (0.34f, -0.24f), (0.1f, -0.25f), (-0.05f, -0.4f), (-0.18f, -0.25f), (-0.42f, -0.2f), (-0.58f, -0.12f), (-0.71f, 0.08f) };
        for (int i = 0; i < o.Length; i++) { var a = o[i]; var b = o[(i + 1) % o.Length]; Rod(r, V(-a.Item1, a.Item2, -0.025f), V(-b.Item1, b.Item2, -0.025f), 0.004f, land); }
        var red = C(0.6f, 0.13f, 0.1f, 0.8f); var ln = new[] { (-0.62f, 0.2f, 0.45f, -0.12f), (-0.45f, -0.19f, 0.5f, 0.24f), (-0.1f, 0.33f, -0.42f, -0.2f), (0.2f, 0.26f, -0.02f, -0.36f), (-0.69f, 0.05f, 0.38f, 0.05f), (-0.42f, -0.2f, 0.36f, -0.24f) }; int k = 0; foreach (var (x0, y0, x1, y1) in ln) Rod(r, V(-x0, y0, -0.0285f - 0.0007f * k), V(-x1, y1, -0.0285f - 0.0007f * k++), 0.0022f, red);
        foreach (var (x, y) in new[] { (-0.42f, -0.2f), (0.05f, 0.05f), (-0.24f, 0.08f), (0.38f, 0.05f), (0.2f, 0.26f) }) Ball(r, V(-x, y, -0.034f), 0.009f, C(0.15f, 0.3f, 0.5f, 0.4f)); Torus(r, V(0.42f, -0.2f, -0.035f), 0.055f, 0.0045f, C(0.05f, 0.05f, 0.05f, 0.9f), V(90, 0, 0));   // the circle: near Tucson
        Box(r, V(-0.62f, -0.38f, -0.026f), V(0.3f, 0.13f, 0.003f), Paper); for (int i = 0; i < 4; i++) Box(r, V(-0.62f, -0.345f - i * 0.024f, -0.0285f), V(0.24f - i % 2 * 0.05f, 0.006f, 0.001f), Dark);
    }

    /// <summary>A crack in a wall with small round holes along it; there is nothing in them.</summary>
    static void Crack(Node3D r)
    {
        var d = C(0.035f, 0.033f, 0.03f, 1f); var rim = C(0.42f, 0.4f, 0.37f, 1f); var rng = new Random(139); float U() => (float)rng.NextDouble(); var p = V(-0.9f, 0.75f, -0.002f);
        for (int i = 0; i < 16; i++) { var q = p + V(0.06f + U() * 0.08f, -0.02f - U() * 0.13f + (i % 4 == 0 ? 0.09f : 0), 0); Rod(r, p, q, 0.009f - i * 0.0003f, d, 0.007f); if (i % 3 == 1) { var b = p + V(0.12f + U() * 0.1f, 0.14f - U() * 0.05f, 0); Rod(r, p, b, 0.006f, d, 0.001f); Rod(r, p, p + V(-0.05f - U() * 0.1f, -0.16f, 0), 0.005f, d, 0.001f); } p = q; }
        for (int i = 0; i < 34; i++) { float x = -0.85f + U() * 1.7f, y = 0.6f - U() * 1.25f, s = 0.009f + U() * 0.007f; Cyl(r, V(x, y, -0.002f), s * 1.5f, 0.004f, rim, V(90, 0, 0), 16); Cyl(r, V(x, y, -0.0045f), s, 0.003f, d, V(90, 0, 0), 16); }
        for (int i = 0; i < 9; i++) Blob(r, V(-0.5f + U() * 1.3f, -1.32f + 0.02f, -0.1f - U() * 0.2f), 0.025f + U() * 0.03f, rim, V(1, 0.6f, 1), i, 0.25f, 7, 9);
    }

    // ---------------------------------------------------------------- 140 (an invented empire: no real people's art or writing)

    static void Tome(Node3D r, Material cover, bool signed)
    {
        RBox(r, V(0, 0.004f, 0), V(0.17f, 0.007f, 0.24f), 0.003f, cover); RBox(r, V(0, signed ? 0.058f : 0.044f, 0), V(0.17f, 0.007f, 0.24f), 0.003f, cover); float t = signed ? 0.05f : 0.036f; RBox(r, V(-0.0835f, 0.004f + t / 2, 0), V(0.008f, t + 0.01f, 0.24f), 0.003f, cover); Box(r, V(0.002f, 0.004f + t / 2, 0), V(0.158f, t - 0.006f, 0.23f), C(0.85f, 0.82f, 0.74f, 0.95f)); for (int i = 0; i < 5; i++) Box(r, V(0.0022f, 0.012f + i * t / 6, 0), V(0.1595f, 0.0008f, 0.2315f), C(0.62f, 0.58f, 0.5f, 0.95f));
        var g = signed ? C(0.5f, 0.42f, 0.24f, 0.7f, 0.2f) : C(0.75f, 0.75f, 0.72f, 0.9f); float y = signed ? 0.0619f : 0.0479f; foreach (var (z, w) in new[] { (-0.055f, 0.09f), (-0.038f, 0.06f), (-0.02f, 0.1f) }) Box(r, V(0, y, z), V(w, 0.0006f, 0.008f), g); if (!signed) Box(r, V(0.03f, y, 0.07f), V(0.07f, 0.0006f, 0.03f), C(0.7f, 0.18f, 0.12f, 0.9f));
    }

    /// <summary>The steel cover that comes down over the book, on two hoist cables ("Cables", a metre long, scaled to reach the ceiling).</summary>
    static void Lid(Node3D r)
    {
        var g = C(0.3f, 0.32f, 0.34f, 0.6f, 0.2f); var y = C(0.62f, 0.47f, 0.08f, 0.85f); Box(r, V(0, 0.29f, 0), V(0.72f, 0.02f, 0.5f), g); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.35f, 0.14f, 0), V(0.02f, 0.28f, 0.5f), g); Box(r, V(0, 0.14f, s * 0.24f), V(0.68f, 0.28f, 0.02f), g); Box(r, V(0, 0.03f, s * 0.252f), V(0.732f, 0.045f, 0.006f), y); Box(r, V(s * 0.363f, 0.03f, 0), V(0.006f, 0.045f, 0.498f), y); Torus(r, V(s * 0.24f, 0.318f, 0), 0.022f, 0.006f, Steel, V(90, 0, 0)); Tube(r, new[] { V(s * 0.12f - 0.06f, 0.15f, -0.25f), V(s * 0.12f - 0.06f, 0.15f, -0.285f), V(s * 0.12f + 0.06f, 0.15f, -0.285f), V(s * 0.12f + 0.06f, 0.15f, -0.25f) }, _ => 0.007f, Steel, 20, 8); }
        var c = Sub(r, "Cables", V(0, 0.34f, 0)); foreach (int s in new[] { -1, 1 }) Cyl(c, V(s * 0.24f, 0.5f, 0), 0.004f, 1f, Dark, null, 8);
    }

    /// <summary>A heavy blanket over somebody small: a low rise down the middle, folds, and the sides hanging to below the mattress.</summary>
    static void Blanket(Node3D r, Vector3 at, float z0, float z1, StandardMaterial3D m)
    {
        const int N = 44, M = 60; var nz = new FastNoiseLite { Seed = 138, Frequency = 0.9f, FractalOctaves = 3 }; Vector3 P(int i, int j)
        {
            float u = i / (float)N * 2 - 1, v = j / (float)M, z = Mathf.Lerp(z0, z1, v), body = (z + 0.95f) / 1.38f, q = u * 0.74f, x = Mathf.Clamp(q, -0.47f, 0.47f), drop = Mathf.Max(0, Mathf.Abs(q) - 0.47f); float feet = Mathf.Exp(-Mathf.Pow((body - 0.09f) / 0.055f, 2)) * 0.05f; float hump = (0.115f + 0.05f * Mathf.SmoothStep(0.45f, 0.95f, body) + feet) * Mathf.Exp(-Mathf.Pow(x / 0.25f, 2) * 1.1f); float fold = 0.012f * Mathf.Sin(z * 17 + x * 5 + 2 * nz.GetNoise2D(x * 3, z * 3)) * Mathf.SmoothStep(0.1f, 0.4f, Mathf.Abs(x)) + 0.014f * nz.GetNoise2D(x * 4, z * 2.2f);
            return at + V(x + Mathf.Sign(q) * drop * 0.1f + (drop > 0 ? Mathf.Sign(q) * 0.016f * Mathf.Sin(z * 21) * drop / 0.27f : 0), 0.062f + hump + fold - drop, z);
        }
        var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); for (int i = 0; i <= N; i++) for (int j = 0; j <= M; j++) { var p = P(i, j); var a = P(Math.Min(i + 1, N), j) - P(Math.Max(i - 1, 0), j); var b = P(i, Math.Min(j + 1, M)) - P(i, Math.Max(j - 1, 0)); s.SetNormal(b.Cross(a).Normalized()); s.SetUV(new Vector2(i / (float)N * 3, j / (float)M * 3)); s.AddVertex(p); }
        for (int i = 0; i < N; i++) for (int j = 0; j < M; j++) { int k = i * (M + 1) + j; foreach (int q in new[] { k, k + M + 1, k + 1, k + 1, k + M + 1, k + M + 2 }) s.AddIndex(q); } Inst(s.Commit(), AnnexModels7.TwoSided(m), r);
    }

    static void SealCase(Node3D r)
    {
        var b = C(0.2f, 0.22f, 0.24f, 0.7f); RBox(r, V(0, 0.055f, 0), V(0.38f, 0.1f, 0.3f), 0.02f, b); Box(r, V(0, 0.062f, 0), V(0.384f, 0.007f, 0.304f), C(0.55f, 0.13f, 0.08f, 0.9f)); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.12f, 0.06f, -0.154f), V(0.035f, 0.05f, 0.012f), 0.004f, Steel); Tube(r, new[] { V(-0.06f, 0.07f, -0.152f), V(-0.055f, 0.08f, -0.19f), V(0.055f, 0.08f, -0.19f), V(0.06f, 0.07f, -0.152f) }, _ => 0.009f, Dark, 20, 9); Box(r, V(0, 0.1065f, 0), V(0.2f, 0.002f, 0.09f), C(0.8f, 0.78f, 0.7f, 0.9f)); Box(r, V(0, 0.108f, 0.0f), V(0.14f, 0.001f, 0.02f), Dark);
    }

    static void BurnTray(Node3D r) { Inst(Lathe(new[] { new Vector2(0.001f, 0.01f), new Vector2(0.17f, 0.01f), new Vector2(0.21f, 0.09f), new Vector2(0.222f, 0.09f), new Vector2(0.18f, 0), new Vector2(0.001f, 0) }, 36), Steel, r, V(0, 0.75f, 0)); Legs(r, 0.13f, 0.13f, 0.75f, 0.025f, Dark); Box(r, V(0, 0.3f, 0), V(0.28f, 0.015f, 0.28f), Dark); Cyl(r, V(0, 0.765f, 0), 0.16f, 0.01f, C(0.1f, 0.095f, 0.09f, 1f), null, 28); for (int i = 0; i < 9; i++) Box(r, V(Mathf.Cos(i * 2.4f) * 0.012f * i, 0.774f, Mathf.Sin(i * 2.4f) * 0.012f * i), V(0.05f, 0.002f, 0.03f), C(0.2f, 0.19f, 0.18f, 1f), V(i * 5, i * 47, 0)); }

    /// <summary>A display cabinet; "Relic0".."Relic5" show themselves as the years go by.</summary>
    static void Relics(Node3D r)
    {
        RBox(r, V(0, 0.4f, 0), V(1.7f, 0.8f, 0.5f), 0.015f, Plank); var g = Glass(0.1f); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.835f, 1.2f, 0), V(0.012f, 0.78f, 0.48f), g); foreach (int t in new[] { -1, 1 }) Box(r, V(s * 0.835f, 1.2f, t * 0.235f), V(0.03f, 0.8f, 0.03f), Dark); } Box(r, V(0, 1.2f, -0.236f), V(1.64f, 0.78f, 0.008f), g); Box(r, V(0, 1.2f, 0.236f), V(1.64f, 0.78f, 0.012f), C(0.24f, 0.2f, 0.17f, 0.98f)); RBox(r, V(0, 1.62f, 0), V(1.72f, 0.05f, 0.52f), 0.012f, Dark); Box(r, V(0, 1.19f, 0.06f), V(1.63f, 0.014f, 0.33f), g);
        var bz = C(0.36f, 0.27f, 0.14f, 0.7f, 0.25f); var bone = C(0.72f, 0.66f, 0.52f, 0.95f); var red = C(0.36f, 0.07f, 0.06f, 0.9f);
        for (int i = 0; i < 6; i++)
        {
            var n = Sub(r, "Relic" + i, V(-0.52f + (i % 3) * 0.52f, i < 3 ? 0.805f : 1.2f, 0.03f)); Box(n, V(0, 0.006f, -0.16f), V(0.16f, 0.012f, 0.05f), Paper, V(20, 0, 0));
            switch (i)
            {
                case 0: Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.045f, 0), new Vector2(0.03f, 0.03f), new Vector2(0.09f, 0.09f), new Vector2(0.1f, 0.15f), new Vector2(0.09f, 0.15f), new Vector2(0.001f, 0.08f) }), bz, n); break;
                case 1: foreach (int s in new[] { -1, 1 }) Rod(n, V(s * 0.06f, 0, 0), V(s * 0.06f, 0.08f, 0), 0.006f, Dark); Box(n, V(0.03f, 0.09f, 0), V(0.26f, 0.03f, 0.007f), bz, V(0, 0, 4)); Rod(n, V(-0.1f, 0.085f, 0), V(-0.21f, 0.078f, 0), 0.013f, bone); break;
                case 2: for (int j = 0; j < 9; j++) { float a = j * Mathf.Tau / 9; Ball(n, V(Mathf.Cos(a) * 0.08f, 0.02f, Mathf.Sin(a) * 0.06f), 0.016f, j % 3 == 0 ? red : bone); } break;
                case 3: { var m = Sub(n, "M", V(0, 0.17f, 0)); Mask(m, false); m.Scale = Vector3.One * 0.95f; Rod(n, V(0, 0, 0.05f), V(0, 0.12f, 0.05f), 0.01f, Dark); break; }
                case 4: RBox(n, V(0, 0.13f, 0), V(0.22f, 0.24f, 0.035f), 0.008f, C(0.42f, 0.38f, 0.33f, 1f), V(-10, 0, 0)); for (int j = 0; j < 5; j++) for (int k = 0; k < 4; k++) Box(n, V(-0.07f + k * 0.046f, 0.05f + j * 0.038f, -0.03f + j * 0.0067f), V(0.028f, 0.008f + (j * k % 3) * 0.006f, 0.004f), Dark, V(-10, 0, (j * 5 + k * 7) % 4 * 30)); break;
                default: Torus(n, V(0, 0.09f, 0), 0.075f, 0.012f, bz, V(80, 0, 0)); for (int j = 0; j < 7; j++) { float a = Mathf.Pi * j / 6; Cyl(n, V(Mathf.Cos(a) * 0.076f, 0.09f + Mathf.Sin(a) * 0.076f + 0.02f, 0), 0.012f, 0.05f, bz, V(0, 0, -90 + a * 57.3f), 8, 0.002f); } Ball(n, V(0, 0.17f, -0.012f), 0.014f, red); break;
            }
        }
    }

    /// <summary>A relief that has always been on this wall, now: a stepped city, a sun with teeth, rows of masked figures.</summary>
    static void Carving(Node3D r)
    {
        var st = C(0.4f, 0.38f, 0.35f, 1f); var hi = C(0.5f, 0.47f, 0.42f, 1f); var red = C(0.33f, 0.09f, 0.07f, 1f); RBox(r, V(0, 0, -0.03f), V(2.3f, 1.4f, 0.06f), 0.012f, st);
        for (int i = 0; i < 5; i++) Box(r, V(0, -0.2f + i * 0.13f, -0.068f - i * 0.004f), V(1.0f - i * 0.18f, 0.126f, 0.02f), hi); Box(r, V(0, -0.02f, -0.088f), V(0.1f, 0.46f, 0.012f), st);
        Ball(r, V(0, 0.52f, -0.06f), 0.12f, red, V(1, 1, 0.25f)); for (int i = 0; i < 14; i++) { float a = i * Mathf.Tau / 14; Cyl(r, V(Mathf.Cos(a) * 0.155f, 0.52f + Mathf.Sin(a) * 0.155f, -0.066f), 0.016f, 0.07f, hi, V(0, 0, a * 57.3f - 90), 6, 0.002f); }
        for (int i = 0; i < 12; i++) { float x = -1.0f + i * 0.182f; float h = i is 5 or 6 ? 0.42f : 0.33f; RBox(r, V(x, -0.63f + h * 0.36f, -0.07f), V(0.09f, h * 0.7f, 0.024f), 0.01f, hi); Ball(r, V(x, -0.63f + h * 0.84f, -0.072f), 0.04f, hi, V(0.9f, 1.15f, 0.5f)); Box(r, V(x, -0.62f + h * 0.84f, -0.094f), V(0.045f, 0.008f, 0.004f), Dark); Rod(r, V(x + 0.06f, -0.63f, -0.072f), V(x + 0.06f, -0.63f + h * 1.15f, -0.072f), 0.006f, st); }
        foreach (int s in new[] { -1, 1 }) for (int j = 0; j < 6; j++) Box(r, V(s * 0.95f, -0.1f + j * 0.12f, -0.064f), V(0.24f - (j * 5 % 3) * 0.05f, 0.05f, 0.012f), hi, V(0, 0, (j % 3 - 1) * 14));
    }

    static void Mask(Node3D r, bool priest)
    {
        var bz = priest ? C(0.5f, 0.38f, 0.15f, 0.55f, 0.35f) : C(0.33f, 0.25f, 0.14f, 0.7f, 0.25f); var k = C(0.02f, 0.02f, 0.02f, 1f); var red = C(0.4f, 0.06f, 0.05f, 0.8f); BallHi(r, V(0, 0, 0.03f), 0.125f, bz, V(0.88f, 1.25f, 0.75f));
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.045f, 0.022f, -0.061f), V(0.05f, 0.013f, 0.012f), k, V(0, s * -14, s * 10)); Tube(r, new[] { V(s * 0.016f, 0.045f, -0.066f), V(s * 0.05f, 0.056f, -0.058f), V(s * 0.09f, 0.035f, -0.034f) }, _ => 0.008f, bz, 8, 7); Box(r, V(s * 0.058f, -0.05f, -0.05f), V(0.008f, 0.07f, 0.008f), red, V(0, 0, s * 8)); }
        RBox(r, V(0, -0.012f, -0.072f), V(0.022f, 0.075f, 0.028f), 0.008f, bz); Box(r, V(0, -0.085f, -0.055f), V(0.055f, 0.008f, 0.01f), k); if (priest) for (int i = 0; i < 9; i++) { float a = Mathf.Pi * (i + 0.5f) / 9; float q = 0.13f + (i == 4 ? 0.07f : 0); Cyl(r, V(Mathf.Cos(a) * 0.12f, 0.08f + Mathf.Sin(a) * 0.1f + q * 0.3f * Mathf.Sin(a), 0.02f), 0.013f, q, bz, V(0, 0, a * 57.3f - 90), 8, 0.003f); }
    }

    static void Spear(Node3D r) { Rod(r, V(0, 0, 0), V(0, 1.95f, 0), 0.014f, C(0.26f, 0.17f, 0.1f, 0.95f)); var b = C(0.4f, 0.31f, 0.17f, 0.5f, 0.35f); Inst(Lathe(new[] { new Vector2(0.016f, 0), new Vector2(0.018f, 0.06f), new Vector2(0.038f, 0.12f), new Vector2(0.02f, 0.26f), new Vector2(0.001f, 0.34f) }, 12), b, r, V(0, 1.9f, 0), null, V(1, 1, 0.3f)); for (int i = 0; i < 6; i++) Rod(r, V(0, 1.88f, 0), V(Mathf.Cos(i) * 0.05f, 1.7f, Mathf.Sin(i) * 0.05f), 0.004f, C(0.4f, 0.06f, 0.05f, 1f)); }
    static void Staff(Node3D r) { Rod(r, V(0, 0, 0), V(0, 1.8f, 0), 0.018f, C(0.1f, 0.07f, 0.06f, 0.9f)); Torus(r, V(0, 1.92f, 0), 0.11f, 0.016f, C(0.5f, 0.38f, 0.15f, 0.55f, 0.35f), V(90, 0, 0)); Ball(r, V(0, 1.92f, 0), 0.055f, C(0.5f, 0.03f, 0.03f, 0.25f, 0, 0.9f)); Sub(r, "Tip", V(0, 1.92f, 0)); }
    /// <summary>What a Daevite wears over the shoulders: mantle, chest plates, a skirt of leather strips (feet at 0, for a 1.75 m figure).</summary>
    static void Robe(Node3D r) { var l = C(0.2f, 0.1f, 0.08f, 0.98f); var bz = C(0.33f, 0.25f, 0.14f, 0.7f, 0.25f); Inst(Lathe(new[] { new Vector2(0.09f, 1.52f), new Vector2(0.24f, 1.44f), new Vector2(0.285f, 1.3f), new Vector2(0.27f, 1.29f), new Vector2(0.1f, 1.47f) }, 30), l, r, null, null, V(1, 1, 0.8f)); for (int i = 0; i < 18; i++) { float a = i * Mathf.Tau / 18; Box(r, V(Mathf.Cos(a) * 0.2f, 0.78f, Mathf.Sin(a) * 0.165f), V(0.062f, 0.42f, 0.012f), l, V(0, 90 - a * 57.3f, 0)); Ball(r, V(Mathf.Cos(a) * 0.207f, 0.61f, Mathf.Sin(a) * 0.172f), 0.011f, bz); } Torus(r, V(0, 0.99f, 0), 0.185f, 0.025f, bz); for (int j = 0; j < 3; j++) for (int i = 0; i < 5; i++) RBox(r, V(-0.12f + i * 0.06f, 1.12f + j * 0.075f, -0.15f + Mathf.Abs(i - 2) * 0.012f), V(0.052f, 0.066f, 0.012f), 0.005f, bz); }
}
