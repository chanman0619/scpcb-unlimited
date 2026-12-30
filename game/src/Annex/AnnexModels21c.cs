using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 178-187 batch, third part: SCP-181's cell and SCP-182's hall and house.</summary>
public static class AnnexModels21c
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static StandardMaterial3D WoodC(float r, float g, float b) => AnnexKit.Mat("wood.jpg", new Color(r, g, b));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Lit(float r, float g, float b, float e = 1.4f) => C(r, g, b, 0.6f, 0, e);
    static StandardMaterial3D Coin => C(0.62f, 0.6f, 0.54f, 0.5f, 0.4f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "table181": CoinTable(r); return true;
            case "chart181": Accidents(r); return true;
            case "bunk181": Bunk(r); return true;
            case "wash181": Wash(r); return true;
            case "tally181": Tally(r); return true;
            case "fitting181": Fitting(r); return true;
            case "hut182": Hut(r); return true;
            case "roster182": Roster(r); return true;
            case "table182": On(r, "", n => { RBox(n, V(0, 0.74f, 0), V(0.9f, 0.04f, 0.62f), 0.006f, Metal(0.6f)); Legs(n, 0.4f, 0.26f, 0.72f, 0.04f, Metal(0.45f)); RBox(n, V(0, 0.18f, 0), V(0.8f, 0.02f, 0.5f), 0.004f, Metal(0.5f)); RBox(n, V(-0.1f, 0.25f, 0), V(0.42f, 0.12f, 0.3f), 0.006f, C(0.5f, 0.4f, 0.26f, 1f), V(0, 7, 0)); }); return true;
            case "recorder182": Recorder(r); return true;
            case "line182_10": case "line182_5": Line(r, name.EndsWith("10")); return true;
            case "roof182": Roof(r); return true;
            case "armchair182": Armchair(r); return true;
            case "house182": House(r); return true;
            case "spider182": Spider(r); return true;
            case "falsedoor182": FalseDoor(r); return true;
        }
        return AnnexModels21d.Make(name, r);
    }

    // ------------------------------------------------------------------ SCP-181

    static void Heads(Node3D n, Vector3 at, float yaw, bool head = true) { Cyl(n, at, 0.0135f, 0.0022f, Coin, null, 20); Cyl(n, at + V(0, 0.0014f, 0), 0.0115f, 0.0006f, C(0.54f, 0.52f, 0.47f, 0.55f, 0.35f), null, 18); if (head) { RBox(n, at + V(0, 0.0019f, 0), V(0.007f, 0.0006f, 0.011f), 0.0003f, Coin, V(0, yaw, 0)); } }
    /// <summary>Fifty tosses, laid out in order on a felt cloth, and the one that landed on its edge.</summary>
    static void CoinTable(Node3D r) => On(r, "", n =>
    {
        var w = WoodC(0.5f, 0.36f, 0.24f); RBox(n, V(0, 0.735f, 0), V(1.2f, 0.04f, 0.66f), 0.008f, w); Legs(n, 0.55f, 0.28f, 0.715f, 0.05f, w); Box(n, V(0, 0.68f, 0), V(1.08f, 0.07f, 0.54f), WoodC(0.4f, 0.28f, 0.18f)); RBox(n, V(0, 0.757f, 0), V(1.0f, 0.004f, 0.5f), 0.001f, C(0.1f, 0.26f, 0.17f, 1f));
        for (int i = 0; i < 49; i++) Heads(n, V(-0.42f + i % 10 * 0.05f, 0.7601f, 0.17f - i / 10 * 0.055f), i * 41); Cyl(n, V(0.03f, 0.7727f, -0.05f), 0.0135f, 0.0022f, Coin, V(90, 24, 0), 20); foreach (int s in new[] { -1, 1 }) RBox(n, V(0.03f, 0.7595f, -0.05f + s * 0.032f), V(0.09f, 0.0008f, 0.012f), 0.0002f, C(0.8f, 0.65f, 0.1f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(0.03f + s * 0.045f, 0.7595f, -0.05f), V(0.012f, 0.001f, 0.076f), 0.0002f, C(0.8f, 0.65f, 0.1f));
        Inst(Lathe(new[] { new Vector2(0.001f, 0.759f), new Vector2(0.033f, 0.759f), new Vector2(0.04f, 0.85f), new Vector2(0.036f, 0.85f), new Vector2(0.031f, 0.768f), new Vector2(0.001f, 0.768f) }, 28, 1, true), C(0.27f, 0.12f, 0.07f, 0.9f), n, V(0.36f, 0, 0.12f)); Die(n, V(0.26f, 0.7675f, 0.02f), 20, 4); Die(n, V(0.31f, 0.7675f, -0.03f), -33, 3);
        RBox(n, V(0.33f, 0.7615f, -0.17f), V(0.15f, 0.005f, 0.11f), 0.001f, Paper, V(0, -9, 0)); LinesFlat(n, V(0.27f, 0.7645f, -0.14f), 0.12f, 5, 0.016f, Dark, 3); Cyl(n, V(0.21f, 0.7635f, -0.18f), 0.0036f, 0.14f, C(0.7f, 0.5f, 0.1f), V(90, 0, 20), 6);
    });
    static void Die(Node3D n, Vector3 at, float yaw, int up)
    {
        var d = Sub(n, "", at); d.RotationDegrees = V(0, yaw, 0); RBox(d, default, V(0.017f, 0.017f, 0.017f), 0.0025f, C(0.85f, 0.83f, 0.76f, 0.5f)); var p = new List<Vector2>(); if (up % 2 == 1) p.Add(default); if (up > 1) { p.Add(new(-1, -1)); p.Add(new(1, 1)); } if (up > 3) { p.Add(new(1, -1)); p.Add(new(-1, 1)); }
        foreach (var q in p) Cyl(d, V(q.X * 0.0045f, 0.0087f, q.Y * 0.0045f), 0.0014f, 0.0005f, Dark, null, 8); foreach (var (x, y) in new[] { (-0.004f, 0.004f), (0.004f, -0.004f) }) { Cyl(d, V(x, y, -0.0087f), 0.0014f, 0.0005f, Dark, V(90, 0, 0), 8); Cyl(d, V(0.0087f, y, x), 0.0014f, 0.0005f, Dark, V(0, 0, 90), 8); }
    }
    static void Frame(Node3D n, float w, float h, Material m, Material back, float t = 0.03f) { foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * (w / 2 + t / 2), 0, -0.012f), V(t, h + t * 2, 0.024f), 0.003f, m); RBox(n, V(0, s * (h / 2 + t / 2), -0.0115f), V(w, t, 0.023f), 0.003f, m); } Box(n, V(0, 0, -0.004f), V(w, h, 0.008f), back); }
    /// <summary>A flat red line, and then a staircase. The paper has been let out at the top with another sheet.</summary>
    static void Accidents(Node3D r) => On(r, "", n =>
    {
        Frame(n, 1.4f, 0.86f, Metal(0.5f), C(0.74f, 0.73f, 0.68f, 1f)); var g = C(0.55f, 0.62f, 0.68f, 1f); var red = C(0.62f, 0.07f, 0.05f, 1f); for (int i = 0; i < 13; i++) Box(n, V(-0.6f + i * 0.1f, -0.03f, -0.0083f), V(0.0015f, 0.7f, 0.0006f), g); for (int i = 0; i < 8; i++) Box(n, V(0, -0.38f + i * 0.1f, -0.0083f), V(1.2f, 0.0015f, 0.0006f), g);
        float[] y = { -0.35f, -0.36f, -0.34f, -0.35f, -0.36f, -0.3f, -0.21f, -0.24f, -0.1f, 0.02f, -0.03f, 0.19f, 0.36f }; for (int i = 0; i < 12; i++) { var b = V(0.6f - i * 0.1f, y[i], -0.0092f); var a = V(0.5f - i * 0.1f, y[i + 1], -0.0092f); Box(n, (a + b) / 2, V((b - a).Length() + 0.006f, 0.009f, 0.0008f), red, V(0, 0, Mathf.RadToDeg(Mathf.Atan2(b.Y - a.Y, b.X - a.X)))); Cyl(n, a, 0.009f, 0.0014f, red, V(90, 0, 0), 12); }
        Box(n, V(0.15f, -0.03f, -0.0087f), V(0.003f, 0.7f, 0.0006f), Dark); RBox(n, V(0.31f, 0.2f, -0.0095f), V(0.26f, 0.1f, 0.0025f), 0.0005f, C(0.82f, 0.76f, 0.4f, 1f), V(0, 0, 3)); Lines(n, V(0.21f, 0.225f, -0.0113f), 0.2f, 3, 0.024f, Dark, 8); RBox(n, V(-0.5f, 0.42f, -0.0098f), V(0.34f, 0.2f, 0.002f), 0.0005f, Paper, V(0, 0, -2)); foreach (float x in new[] { -0.36f, -0.64f }) RBox(n, V(x, 0.33f, -0.0113f), V(0.06f, 0.022f, 0.0008f), 0.0002f, C(0.7f, 0.66f, 0.5f)); Box(n, V(-0.615f, 0.42f, -0.0114f), V(0.12f, 0.009f, 0.0008f), red, V(0, 0, -72));
    });
    /// <summary>Head to the wall at +z: a made bed, and on it a game of patience he's about to win, and a pair of dice.</summary>
    static void Bunk(Node3D r) => On(r, "", n =>
    {
        var m = Metal(0.55f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.44f, 0.36f, 0), V(0.04f, 0.09f, 2.0f), 0.006f, m); foreach (int t in new[] { -1, 1 }) { RBox(n, V(s * 0.44f, 0.4f, t * 0.98f), V(0.045f, 0.8f, 0.045f), 0.008f, m); } } foreach (int t in new[] { -1, 1 }) { RBox(n, V(0, 0.77f, t * 0.98f), V(0.84f, 0.04f, 0.035f), 0.008f, m); for (int i = 0; i < 5; i++) Cyl(n, V(-0.3f + i * 0.15f, 0.57f, t * 0.98f), 0.008f, 0.37f, m, null, 10); }
        RBox(n, V(0, 0.43f, 0), V(0.84f, 0.13f, 1.9f), 0.03f, C(0.66f, 0.65f, 0.6f, 1f)); RBox(n, V(0, 0.4495f, -0.26f), V(0.872f, 0.1f, 1.36f), 0.03f, C(0.33f, 0.37f, 0.33f, 1f)); RBox(n, V(0, 0.5f, 0.38f), V(0.875f, 0.014f, 0.16f), 0.006f, C(0.7f, 0.69f, 0.64f, 1f)); RBox(n, V(0, 0.53f, 0.7f), V(0.6f, 0.11f, 0.36f), 0.05f, C(0.74f, 0.73f, 0.69f, 1f));
        // seven piles, all but done; four aces up
        for (int p = 0; p < 7; p++) for (int i = 0; i < 3 - p % 3; i++) Card(n, V(-0.27f + p * 0.09f, 0.5005f + i * 0.0009f, -0.32f - i * 0.026f), (p * 3 + i) % 4, p % 2 * 3 - 1); for (int p = 0; p < 4; p++) Card(n, V(-0.18f + p * 0.09f, 0.5015f, -0.14f), p, p * 2 - 3); Die(n, V(0.3f, 0.5085f, -0.62f), 12, 3); Die(n, V(0.25f, 0.5085f, -0.66f), 60, 4);
        // the thirteen, face down in a fan
        for (int i = 0; i < 13; i++) { var c = Sub(n, "", V(-0.14f, 0.5008f + i * 0.0013f, -0.72f)); c.RotationDegrees = V(0, 48 - i * 8, 0); RBox(c, V(0, 0, 0.05f), V(0.058f, 0.0006f, 0.088f), 0.0002f, C(0.5f, 0.08f, 0.09f, 0.7f)); RBox(c, V(0, 0.0004f, 0.05f), V(0.046f, 0.0003f, 0.076f), 0.0001f, C(0.72f, 0.66f, 0.62f, 0.7f)); }
    });
    static void Card(Node3D n, Vector3 at, int suit, float yaw) { var c = Sub(n, "", at); c.RotationDegrees = V(0, yaw, 0); RBox(c, default, V(0.058f, 0.0007f, 0.088f), 0.0002f, C(0.82f, 0.81f, 0.76f, 0.7f)); var m = suit % 2 == 0 ? C(0.65f, 0.06f, 0.06f) : Dark; Box(c, V(0, 0.0006f, 0), V(0.014f, 0.0004f, 0.014f), m, V(0, 45, 0)); foreach (int s in new[] { -1, 1 }) Box(c, V(s * 0.022f, 0.0006f, s * 0.036f), V(0.006f, 0.0004f, 0.007f), m); }
    /// <summary>A steel pan and basin, as they come, back at z 0; and on the basin the soap he won.</summary>
    static void Wash(Node3D r) => On(r, "", n =>
    {
        var s = Metal(0.95f); var d = Metal(0.55f); RBox(n, V(-0.3f, 0.45f, -0.11f), V(0.56f, 0.9f, 0.22f), 0.02f, s); Inst(Lathe(new[] { new Vector2(0.001f, 0.02f), new Vector2(0.13f, 0.02f), new Vector2(0.14f, 0.12f), new Vector2(0.19f, 0.36f), new Vector2(0.21f, 0.42f), new Vector2(0.2f, 0.435f), new Vector2(0.155f, 0.425f), new Vector2(0.12f, 0.3f), new Vector2(0.001f, 0.25f) }, 36, 1, true), s, n, V(-0.3f, 0, -0.4f)).Scale = V(0.95f, 1, 1.05f);
        RBox(n, V(0.34f, 0.8f, -0.21f), V(0.48f, 0.16f, 0.42f), 0.03f, s); RBox(n, V(0.34f, 0.8825f, -0.22f), V(0.36f, 0.006f, 0.27f), 0.003f, d); Cyl(n, V(0.34f, 0.887f, -0.22f), 0.022f, 0.003f, Dark, null, 16); Tube(n, new[] { V(0.34f, 0.88f, -0.05f), V(0.34f, 1.0f, -0.05f), V(0.34f, 1.02f, -0.09f), V(0.34f, 1.0f, -0.15f) }, _ => 0.012f, s, 14, 10); foreach (int k in new[] { -1, 1 }) Cyl(n, V(0.34f + k * 0.1f, 0.895f, -0.05f), 0.018f, 0.03f, s, null, 14); Tube(n, new[] { V(0.34f, 0.72f, -0.18f), V(0.34f, 0.5f, -0.18f), V(0.34f, 0.44f, -0.1f), V(0.34f, 0.44f, 0) }, _ => 0.02f, d, 14, 10);
        for (int i = 0; i < 3; i++) RBox(n, V(0.51f, 0.8925f + i * 0.022f, -0.32f), V(0.07f, 0.02f, 0.05f), 0.006f, i == 1 ? C(0.6f, 0.72f, 0.62f) : C(0.75f, 0.7f, 0.55f), V(0, i * 14 - 9, 0));
    });
    static void Tally(Node3D r) => On(r, "", n =>
    {
        RBox(n, V(0, 0, -0.0012f), V(0.84f, 0.5f, 0.0024f), 0.0006f, Paper, V(0, 0, 1.5f)); var ink = C(0.1f, 0.11f, 0.3f, 1f); Box(n, V(0, 0, -0.0028f), V(0.003f, 0.42f, 0.0006f), ink); Lines(n, V(-0.34f, 0.19f, -0.0024f), 0.2f, 1, 0.01f, ink, 4); Lines(n, V(0.1f, 0.19f, -0.0024f), 0.2f, 1, 0.01f, ink, 7);
        for (int k = 0; k < 24; k++) { float x = -0.37f + k % 6 * 0.058f, y = 0.12f - k / 6 * 0.085f; for (int i = 0; i < 4; i++) Box(n, V(x + i * 0.009f, y, -0.0029f), V(0.0024f, 0.05f, 0.0006f), ink, V(0, 0, (i * 7 + k * 3) % 9 - 4)); Box(n, V(x + 0.0135f, y, -0.0034f), V(0.05f, 0.0024f, 0.0006f), ink, V(0, 0, 32)); } Box(n, V(0.12f, 0.12f, -0.0029f), V(0.0024f, 0.05f, 0.0006f), ink, V(0, 0, 4));
        foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.39f, 0.235f, -0.003f), V(0.06f, 0.024f, 0.0012f), 0.0003f, C(0.7f, 0.67f, 0.55f), V(0, 0, s * -38));
    });
    /// <summary>A light fitting, on the floor, one end up on its own bracket.</summary>
    static void Fitting(Node3D r) => On(r, "", n =>
    {
        var h = Sub(n, "", V(0, 0.065f, 0)); h.RotationDegrees = V(4, 0, 6); RBox(h, default, V(0.95f, 0.05f, 0.2f), 0.008f, C(0.62f, 0.62f, 0.58f)); foreach (int s in new[] { -1, 1 }) { Cyl(h, V(s * 0.02f, 0.037f, s * 0.05f), 0.013f, 0.84f, C(0.72f, 0.73f, 0.7f, 0.4f), V(0, 0, 90), 12); RBox(h, V(s * 0.45f, 0.04f, 0), V(0.03f, 0.04f, 0.17f), 0.004f, Dark); } Tube(h, new[] { V(0.3f, 0.02f, 0.1f), V(0.42f, 0.03f, 0.2f), V(0.52f, -0.045f, 0.28f), V(0.6f, -0.09f, 0.24f) }, _ => 0.006f, Dark, 12, 6);
        var g = new Random(181); for (int i = 0; i < 22; i++) Box(n, V((float)g.NextDouble() * 1.3f - 0.65f, 0.002f, (float)g.NextDouble() * 0.7f - 0.35f), V(0.01f + 0.03f * (float)g.NextDouble(), 0.002f, 0.012f), C(0.7f, 0.74f, 0.74f, 0.3f), V(0, g.Next(360), 0)); for (int i = 0; i < 9; i++) Blob(n, V((float)g.NextDouble() - 0.5f, 0.008f, (float)g.NextDouble() * 0.6f - 0.3f), 0.014f + 0.018f * (float)g.NextDouble(), C(0.66f, 0.65f, 0.6f, 1f), V(1, 0.7f, 1.1f), i, 0.3f, 6, 8);
    });

    // ------------------------------------------------------------------ SCP-182

    /// <summary>The post: three plywood sides against the wall, a counter with a heater going, five mugs.</summary>
    static void Hut(Node3D r) => On(r, "", n =>
    {
        var w = WoodC(0.66f, 0.56f, 0.42f); var d = WoodC(0.42f, 0.34f, 0.26f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 1.28f, 1.2f, -1.0f), V(0.05f, 2.4f, 2.0f), 0.004f, w); foreach (float z in new[] { -0.05f, -1.97f }) RBox(n, V(s * 1.24f, 1.2f, z), V(0.06f, 2.38f, 0.06f), 0.006f, d); RBox(n, V(s * 1.24f, 1.25f, -1.0f), V(0.03f, 0.08f, 1.84f), 0.004f, d); }
        RBox(n, V(0, 2.43f, -1.0f), V(2.75f, 0.06f, 2.12f), 0.006f, C(0.2f, 0.22f, 0.23f, 1f)); RBox(n, V(0, 2.33f, -1.96f), V(2.42f, 0.12f, 0.05f), 0.006f, d); RBox(n, V(0, 0.9f, -0.32f), V(2.48f, 0.04f, 0.6f), 0.006f, d); foreach (float x in new[] { -1.1f, 0, 1.1f }) RBox(n, V(x, 0.44f, -0.34f), V(0.05f, 0.88f, 0.5f), 0.004f, w);
        for (int i = 0; i < 5; i++) { float x = -1.05f + i * 0.105f; Inst(Lathe(new[] { new Vector2(0.001f, 0.92f), new Vector2(0.034f, 0.92f), new Vector2(0.036f, 1.01f), new Vector2(0.032f, 1.01f), new Vector2(0.031f, 0.94f), new Vector2(0.001f, 0.94f) }, 24, 1, true), new[] { C(0.6f, 0.6f, 0.56f), C(0.5f, 0.2f, 0.14f), C(0.2f, 0.3f, 0.42f), C(0.68f, 0.6f, 0.3f), C(0.24f, 0.3f, 0.24f) }[i], n, V(x, 0, -0.2f - i % 2 * 0.08f)); }
        RBox(n, V(1.0f, 1.03f, -0.22f), V(0.3f, 0.22f, 0.16f), 0.01f, C(0.24f, 0.27f, 0.24f)); for (int i = 0; i < 4; i++) Box(n, V(1.0f, 0.97f + i * 0.04f, -0.3015f), V(0.24f, 0.012f, 0.003f), Lit(0.9f, 0.3f, 0.08f, 1.2f)); Tube(n, new[] { V(1.0f, 0.94f, -0.13f), V(1.1f, 0.93f, -0.06f), V(1.16f, 0.6f, -0.03f), V(1.17f, 0.35f, -0.02f) }, _ => 0.007f, Dark, 10, 6);
        // binoculars, and a line of little drawings pinned up: what they've seen
        foreach (int s in new[] { -1, 1 }) { Cyl(n, V(-0.33f + s * 0.036f, 0.95f, -0.36f), 0.026f, 0.13f, Dark, V(82, 0, 0), 18); } RBox(n, V(-0.33f, 0.95f, -0.34f), V(0.05f, 0.022f, 0.05f), 0.005f, Dark); var g = new Random(182); for (int i = 0; i < 6; i++) { var p = Sub(n, "", V(-0.95f + i * 0.38f, 1.62f + i % 2 * 0.09f, -0.0035f)); p.RotationDegrees = V(0, 0, g.Next(-6, 7)); RBox(p, default, V(0.19f, 0.25f, 0.002f), 0.0005f, Paper); if (i % 3 == 2) { Box(p, V(0, -0.01f, -0.0014f), V(0.05f, 0.14f, 0.0006f), Dark); Cyl(p, V(0, 0.08f, -0.0016f), 0.02f, 0.0006f, Dark, V(90, 0, 0), 14); } else { Cyl(p, V(0, 0, -0.0014f), 0.018f + i * 0.002f, 0.0006f, Dark, V(90, 0, 0), 14); for (int k = 0; k < 8; k++) { float a = (k < 4 ? -0.7f + k * 0.47f : 2.44f + (k - 4) * 0.47f); Box(p, V(Mathf.Cos(a) * 0.044f, Mathf.Sin(a) * 0.044f, -0.0015f), V(0.056f, 0.0028f, 0.0006f), Dark, V(0, 0, Mathf.RadToDeg(a))); } } }
    });
    static void Roster(Node3D r) => On(r, "", n =>
    {
        Frame(n, 1.2f, 0.8f, Metal(0.5f), C(0.76f, 0.77f, 0.75f, 0.6f)); var k = C(0.2f, 0.22f, 0.26f, 1f); RBox(n, V(0, 0.34f, -0.0088f), V(1.16f, 0.08f, 0.0015f), 0.0003f, C(0.12f, 0.2f, 0.3f)); Lines(n, V(-0.5f, 0.35f, -0.0092f), 0.5f, 1, 0.01f, C(0.8f, 0.8f, 0.78f), 3); for (int i = 0; i < 8; i++) Box(n, V(0, 0.27f - i * 0.09f, -0.0086f), V(1.16f, 0.002f, 0.0006f), k); foreach (float x in new[] { -0.25f, 0.1f, 0.3f }) Box(n, V(x, -0.03f, -0.0086f), V(0.002f, 0.66f, 0.0006f), k);
        for (int i = 0; i < 7; i++) { float y = 0.232f - i * 0.09f; Lines(n, V(-0.55f, y, -0.0084f), 0.24f, 1, 0.01f, k, i + 20); Lines(n, V(-0.22f, y, -0.0084f), 0.2f, 1, 0.01f, k, i + 50); Box(n, V(0.2f, y, -0.0088f), V(0.024f + i * 11 % 5 * 0.024f, 0.03f, 0.0008f), i == 4 ? C(0.65f, 0.1f, 0.08f) : C(0.2f, 0.45f, 0.25f)); if (i is 1 or 2 or 4 or 5) Lines(n, V(0.33f, y + 0.012f, -0.0084f), 0.22f, 2, 0.026f, C(0.6f, 0.08f, 0.07f), i + 70); if (i == 4) Box(n, V(-0.16f, y, -0.0094f), V(0.8f, 0.004f, 0.0006f), C(0.65f, 0.1f, 0.08f)); }
    });
    /// <summary>A reel-to-reel, front at -z, its two reels turning on their own.</summary>
    static void Recorder(Node3D r)
    {
        On(r, "", n => { RBox(n, V(0, 0.065f, 0), V(0.4f, 0.13f, 0.32f), 0.012f, C(0.24f, 0.26f, 0.25f)); RBox(n, V(0, 0.1315f, 0), V(0.37f, 0.005f, 0.29f), 0.002f, Metal(0.7f)); for (int i = 0; i < 5; i++) RBox(n, V(-0.12f + i * 0.035f, 0.14f, -0.12f), V(0.028f, 0.014f, 0.024f), 0.003f, i == 4 ? C(0.55f, 0.08f, 0.06f) : Dark); RBox(n, V(0.12f, 0.137f, -0.115f), V(0.08f, 0.008f, 0.045f), 0.002f, C(0.8f, 0.7f, 0.45f, 0.7f, 0, 0.4f)); for (int i = 0; i < 9; i++) Box(n, V(-0.12f + i * 0.03f, 0.065f, -0.1605f), V(0.014f, 0.07f, 0.002f), Dark); RBox(n, V(0, 0.142f, -0.07f), V(0.07f, 0.02f, 0.03f), 0.004f, Metal(0.5f)); Tube(n, new[] { V(-0.16f, 0.141f, -0.01f), V(-0.06f, 0.141f, -0.085f), V(0.06f, 0.141f, -0.085f), V(0.16f, 0.141f, -0.01f) }, _ => 0.0018f, C(0.25f, 0.14f, 0.09f), 14, 4); });
        foreach (int s in new[] { -1, 1 }) { string nm = s < 0 ? "ReelL" : "ReelR"; Sub(r, nm, V(s * 0.095f, 0.143f, 0.055f)); On(r, nm, n => { Cyl(n, V(0, -0.003f, 0), s < 0 ? 0.07f : 0.045f, 0.007f, C(0.25f, 0.14f, 0.09f), null, 32); for (int i = 0; i < 3; i++) RBox(n, V(Mathf.Sin(i * 2.094f) * 0.045f, 0.0025f, Mathf.Cos(i * 2.094f) * 0.045f), V(0.03f, 0.002f, 0.08f), 0.001f, Metal(1.1f), V(0, i * 120, 0)); Torus(n, V(0, 0.0025f, 0), 0.08f, 0.0025f, Metal(1.1f)); Cyl(n, V(0, 0.005f, 0), 0.014f, 0.012f, Dark, null, 14); }); }
    }
    /// <summary>A painted line right across the hall with the distance on it.</summary>
    static void Line(Node3D r, bool ten) => On(r, "", n =>
    {
        var y = ten ? C(0.72f, 0.56f, 0.08f, 1f) : C(0.6f, 0.14f, 0.08f, 1f); var g = new Random(ten ? 10 : 5); for (int i = 0; i < 41; i++) { if (g.Next(9) == 0) continue; float w = 0.196f; Box(n, V(-4.0f + i * 0.2f, 0.0012f, 0), V(w, 0.0016f, 0.1f - 0.012f * (float)g.NextDouble()), y); }
        void Seg(float x, float z, float w, float d) => Box(n, V(x, 0.0012f, -0.42f + z), V(w, 0.0016f, d), y); void Digit(float x, string on) { if (on.Contains('t')) Seg(x, 0.2f, 0.2f, 0.045f); if (on.Contains('m')) Seg(x, 0, 0.2f, 0.045f); if (on.Contains('b')) Seg(x, -0.2f, 0.2f, 0.045f); if (on.Contains('1')) Seg(x + 0.1f, 0.1f, 0.045f, 0.155f); if (on.Contains('2')) Seg(x - 0.1f, 0.1f, 0.045f, 0.155f); if (on.Contains('3')) Seg(x + 0.1f, -0.1f, 0.045f, 0.155f); if (on.Contains('4')) Seg(x - 0.1f, -0.1f, 0.045f, 0.155f); }
        // (read walking towards the house, so right is -x)
        if (ten) { Digit(0.35f, "24"); Digit(0, "tb1234"); } else Digit(0.1f, "tmb14"); float mx = ten ? -0.42f : -0.3f; Seg(mx + 0.16f, -0.08f, 0.04f, 0.26f); Seg(mx, -0.08f, 0.04f, 0.26f); Seg(mx - 0.16f, -0.08f, 0.04f, 0.26f); Seg(mx, 0.065f, 0.36f, 0.04f);
    });
    static void Roof(Node3D r) => On(r, "", n =>
    {
        var t = C(0.24f, 0.25f, 0.28f, 1f); RBox(n, V(0, 0.06f, -0.12f), V(5.1f, 0.12f, 5.0f), 0.01f, WoodC(0.36f, 0.37f, 0.4f)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 1.27f, 0.52f, -0.12f), V(2.75f, 0.05f, 5.1f), 0.006f, t, V(0, 0, s * -18)); for (int i = 0; i < 9; i++) Box(n, V(s * (0.17f + i * 0.29f), 0.92f - i * 0.0942f, -0.12f), V(0.022f, 0.012f, 5.08f), C(0.17f, 0.18f, 0.2f, 1f), V(0, 0, s * -18)); }
        // the gable over the door
        for (int i = 0; i < 6; i++) RBox(n, V(0, 0.17f + i * 0.115f, -2.44f), V(4.5f - i * 0.7f, 0.11f, 0.05f), 0.004f, WoodC(0.56f, 0.58f, 0.6f)); RBox(n, V(1.55f, 0.9f, 0.9f), V(0.34f, 0.9f, 0.34f), 0.01f, C(0.36f, 0.2f, 0.16f, 1f)); RBox(n, V(1.55f, 1.37f, 0.9f), V(0.42f, 0.06f, 0.42f), 0.008f, C(0.3f, 0.3f, 0.3f, 1f));
    });
    /// <summary>Wings, worn arms, one cushion; the seat at 0.42.</summary>
    static void Armchair(Node3D r) => On(r, "", n =>
    {
        var c = C(0.3f, 0.22f, 0.16f, 1f); var l = C(0.38f, 0.28f, 0.2f, 1f); RBox(n, V(0, 0.22f, 0.02f), V(0.74f, 0.24f, 0.7f), 0.05f, c); RBox(n, V(0, 0.38f, -0.03f), V(0.5f, 0.12f, 0.6f), 0.045f, l); RBox(n, V(0, 0.75f, 0.31f), V(0.72f, 0.86f, 0.16f), 0.06f, c, V(9, 0, 0)); RBox(n, V(0, 0.72f, 0.215f), V(0.5f, 0.6f, 0.08f), 0.035f, l, V(9, 0, 0)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.335f, 0.45f, -0.0f), V(0.13f, 0.3f, 0.66f), 0.055f, c); RBox(n, V(s * 0.335f, 0.93f, 0.2f), V(0.09f, 0.44f, 0.24f), 0.04f, c, V(9, 0, 0)); RBox(n, V(s * 0.335f, 0.603f, -0.08f), V(0.11f, 0.012f, 0.36f), 0.005f, C(0.62f, 0.58f, 0.46f, 1f)); foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.3f, 0.05f, t * 0.28f), 0.024f, 0.1f, WoodC(0.36f, 0.24f, 0.15f), null, 12); }
    });
    /// <summary>What he has (origin at the end wall): a stove with a kettle, a shelf of picture books, a table lamp by the chair, and no radio.</summary>
    static void House(Node3D r) => On(r, "", n =>
    {
        var iron = C(0.12f, 0.125f, 0.13f, 0.8f); RBox(n, V(1.25f, 0.46f, -0.36f), V(0.62f, 0.72f, 0.54f), 0.02f, iron); Legs(n, 0.0f, 0.0f, 0.1f, 0.03f, iron); foreach (float x in new[] { 1.0f, 1.5f }) foreach (float z in new[] { -0.15f, -0.57f }) Cyl(n, V(x, 0.05f, z), 0.02f, 0.1f, iron, null, 10); RBox(n, V(1.25f, 0.835f, -0.36f), V(0.68f, 0.03f, 0.6f), 0.008f, iron); RBox(n, V(1.25f, 0.5f, -0.634f), V(0.36f, 0.3f, 0.012f), 0.004f, C(0.17f, 0.175f, 0.18f, 0.7f)); for (int i = 0; i < 4; i++) Box(n, V(1.25f, 0.43f + i * 0.045f, -0.6415f), V(0.24f, 0.016f, 0.003f), Lit(0.9f, 0.32f, 0.07f, 1.3f)); Cyl(n, V(1.25f, 1.78f, -0.2f), 0.06f, 1.86f, iron, null, 18);
        Inst(Lathe(new[] { new Vector2(0.001f, 0.851f), new Vector2(0.1f, 0.851f), new Vector2(0.11f, 0.9f), new Vector2(0.09f, 0.97f), new Vector2(0.04f, 0.995f), new Vector2(0.001f, 1.0f) }, 30, 1, true), C(0.3f, 0.4f, 0.48f, 0.5f), n, V(1.36f, 0, -0.42f)); Tube(n, new[] { V(1.29f, 0.97f, -0.42f), V(1.3f, 1.06f, -0.42f), V(1.42f, 1.06f, -0.42f), V(1.43f, 0.97f, -0.42f) }, _ => 0.007f, iron, 14, 8); Tube(n, new[] { V(1.36f, 0.91f, -0.51f), V(1.36f, 0.95f, -0.56f), V(1.36f, 0.98f, -0.58f) }, t => 0.018f - 0.007f * t, C(0.3f, 0.4f, 0.48f, 0.5f), 8, 10);
        RBox(n, V(2.0f, 0.45f, -0.34f), V(0.46f, 0.9f, 0.58f), 0.01f, WoodC(0.5f, 0.4f, 0.3f)); RBox(n, V(2.0f, 0.915f, -0.34f), V(0.5f, 0.03f, 0.62f), 0.006f, WoodC(0.4f, 0.3f, 0.22f)); Cyl(n, V(1.95f, 0.937f, -0.35f), 0.11f, 0.014f, C(0.66f, 0.65f, 0.6f, 0.6f), null, 30); Cyl(n, V(1.95f, 0.947f, -0.35f), 0.08f, 0.008f, C(0.5f, 0.33f, 0.16f, 1f), null, 24);
        // the shelf of books and three framed pictures, all of the sea
        RBox(n, V(-0.95f, 1.5f, -0.13f), V(1.5f, 0.03f, 0.24f), 0.004f, WoodC(0.45f, 0.33f, 0.23f)); var g = new Random(45); float bx = -1.64f; while (bx < -0.35f) { float w = 0.02f + 0.03f * (float)g.NextDouble(), h = 0.2f + 0.09f * (float)g.NextDouble(); RBox(n, V(bx + w / 2, 1.516f + h / 2, -0.13f), V(w - 0.0016f, h, 0.17f), 0.002f, C(0.2f + 0.4f * (float)g.NextDouble(), 0.18f + 0.25f * (float)g.NextDouble(), 0.15f + 0.3f * (float)g.NextDouble(), 0.9f)); bx += w; }
        for (int i = 0; i < 3; i++) { float x = -1.5f + i * 0.5f; RBox(n, V(x, 2.08f, -0.012f), V(0.4f, 0.3f, 0.024f), 0.004f, WoodC(0.36f, 0.26f, 0.18f)); Box(n, V(x, 2.08f + 0.05f, -0.0248f), V(0.34f, 0.14f, 0.0015f), new[] { C(0.55f, 0.62f, 0.68f), C(0.7f, 0.5f, 0.36f), C(0.38f, 0.42f, 0.48f) }[i]); Box(n, V(x, 2.08f - 0.07f, -0.0248f), V(0.34f, 0.1f, 0.0015f), new[] { C(0.15f, 0.3f, 0.38f), C(0.24f, 0.24f, 0.34f), C(0.13f, 0.2f, 0.22f) }[i]); for (int k = 0; k < 4; k++) Box(n, V(x - 0.1f + k * 0.07f, 1.985f + k * 13 % 3 * 0.02f, -0.0259f), V(0.05f, 0.002f, 0.0008f), C(0.6f, 0.66f, 0.68f)); }
        var t = Sub(n, "", V(-2.0f, 0, -2.4f)); Cyl(t, V(0, 0.55f, 0), 0.23f, 0.025f, WoodC(0.44f, 0.31f, 0.21f), null, 32); Cyl(t, V(0, 0.29f, 0), 0.025f, 0.5f, WoodC(0.38f, 0.26f, 0.17f), null, 14); Cyl(t, V(0, 0.02f, 0), 0.16f, 0.04f, WoodC(0.38f, 0.26f, 0.17f), null, 28); Cyl(t, V(-0.06f, 0.572f, 0.04f), 0.06f, 0.02f, Metal(0.5f), null, 20); Cyl(t, V(-0.06f, 0.68f, 0.04f), 0.01f, 0.2f, Metal(0.6f), null, 10); Inst(Lathe(new[] { new Vector2(0.11f, 0.74f), new Vector2(0.065f, 0.9f), new Vector2(0.062f, 0.9f), new Vector2(0.107f, 0.74f) }, 30, 1, true), Lit(0.85f, 0.66f, 0.4f, 0.8f), t, V(-0.06f, 0, 0.04f)); RBox(t, V(0.09f, 0.5735f, -0.07f), V(0.15f, 0.02f, 0.2f), 0.003f, C(0.2f, 0.32f, 0.36f), V(0, 18, 0));
    });
    static void Spider(Node3D r) => On(r, "", n =>
    {
        var k = C(0.045f, 0.035f, 0.03f, 0.7f); BallHi(n, V(0, 0.012f, 0.014f), 0.013f, k, V(0.9f, 0.8f, 1.2f)); BallHi(n, V(0, 0.011f, -0.007f), 0.0085f, k, V(1, 0.75f, 1.1f)); for (int i = 0; i < 8; i++) { int s = i < 4 ? -1 : 1; float a = -0.95f + i % 4 * 0.62f; var d = V(s * Mathf.Cos(a), 0, Mathf.Sin(a)); Tube(n, new[] { V(0, 0.011f, -0.007f) + d * 0.005f, d * 0.021f + V(0, 0.025f, -0.007f), d * 0.043f + V(0, 0.001f, -0.007f) }, t => 0.0014f - 0.0008f * t, k, 8, 4); }
    });
    /// <summary>A door like all the others here, except that it has no reader, and the handle's on the wrong side of the hinge.</summary>
    static void FalseDoor(Node3D r) => On(r, "", n =>
    {
        var m = AnnexKit.Mat("metal3.jpg", new Color(0.62f, 0.62f, 0.6f)); var f = AnnexKit.Mat("dirtymetal.jpg", new Color(0.5f, 0.5f, 0.48f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.62f, 1.1f, 0), V(0.16f, 2.2f, 0.09f), 0.01f, f); RBox(n, V(0, 2.26f, 0), V(1.4f, 0.16f, 0.09f), 0.01f, f); RBox(n, V(0, 1.09f, 0.012f), V(1.08f, 2.18f, 0.05f), 0.006f, m); foreach (float y in new[] { 0.55f, 1.6f }) RBox(n, V(0, y, -0.0155f), V(0.8f, 0.7f, 0.006f), 0.002f, AnnexKit.Mat("metal3.jpg", new Color(0.5f, 0.5f, 0.49f))); RBox(n, V(-0.44f, 1.05f, -0.045f), V(0.03f, 0.2f, 0.03f), 0.01f, Metal(0.9f)); foreach (float y in new[] { 0.35f, 1.08f, 1.85f }) Cyl(n, V(-0.53f, y, -0.02f), 0.018f, 0.14f, Metal(0.6f), null, 12);
    });
}
