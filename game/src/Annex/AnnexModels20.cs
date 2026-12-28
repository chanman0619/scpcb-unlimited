using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 167-177 round (SCP-177 first). Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels20
{
    /// <summary>Painted steel; Tread is chequer plate, for what's walked on.</summary>
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static StandardMaterial3D Tread(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Mahogany => AnnexKit.Mat("wood.jpg", new Color(0.55f, 0.38f, 0.3f));
    static StandardMaterial3D Ivory => C(0.88f, 0.84f, 0.71f, 0.75f);
    static StandardMaterial3D Stained => C(0.13f, 0.1f, 0.085f, 0.75f);
    static StandardMaterial3D Baize => C(0.1f, 0.24f, 0.15f, 1f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "table177": Table177(r); return true;
            case "board177": Board177(r); return true;
            case "drawers177": Drawers177(r); return true;
            case "trophies177": Trophies(r); return true;
            case "chart177": Chart(r); return true;
            case "andersenn177": Andersenn(r); return true;
            case "locker177": Locker(r); return true;
            case "clock177": Clock(r); return true;
            case "chair177": Chair(r); return true;
        }
        return AnnexModels20b.Make(name, r);
    }

    // ---------------------------------------------------------------- 177

    public const float Cell = 0.041f, BoardTop = 0.032f;
    /// <summary>A square's centre on the board, seen from White's chair at -z: file a on White's left (+x).</summary>
    public static Vector3 Square(int s) => V((3.5f - (s & 7)) * Cell, BoardTop + 0.0008f, ((s >> 3) - 3.5f) * Cell);

    static ShaderMaterial? _squares;
    static void Board177(Node3D r)
    {
        On(r, "", n =>
        {
            RBox(n, V(0, 0.015f, 0), V(0.4f, 0.03f, 0.4f), 0.004f, Ivory); float e = Cell * 4;
            foreach (int s in new[] { -1, 1 })   // a raised rim with a dark line inlaid, and a turned stud at each corner
            {
                RBox(n, V(s * (e + 0.018f), 0.0325f, 0), V(0.034f, 0.007f, 0.4f), 0.002f, Ivory); RBox(n, V(0, 0.0325f, s * (e + 0.018f)), V(0.33f, 0.007f, 0.034f), 0.002f, Ivory);
                Box(n, V(s * (e + 0.0125f), 0.0364f, 0), V(0.0022f, 0.0014f, 2 * e + 0.026f), Stained); Box(n, V(0, 0.0364f, s * (e + 0.0125f)), V(2 * e + 0.0225f, 0.0014f, 0.0022f), Stained);
                foreach (int t in new[] { -1, 1 }) { Ball(n, V(s * 0.187f, 0.036f, t * 0.187f), 0.006f, Stained); Cyl(n, V(s * 0.17f, -0.006f, t * 0.17f), 0.012f, 0.012f, Stained, null, 14); }
            }
            for (int i = 0; i < 40; i++) { float a = (i / 10f % 1 - 0.45f) * 0.36f; int side = i / 10; var p = side switch { 0 => V(a, 0.015f, -0.2006f), 1 => V(a, 0.015f, 0.2006f), 2 => V(-0.2006f, 0.015f, a), _ => V(0.2006f, 0.015f, a) }; Box(n, p, side < 2 ? V(0.018f, 0.012f, 0.002f) : V(0.002f, 0.012f, 0.018f), Stained); }
        });
        _squares ??= new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial;
void fragment(){ vec2 c = floor(UV * 8.0); float k = mod(c.x + c.y, 2.0); vec2 q = fract(UV * 8.0); float e = smoothstep(0.0, 0.03, min(min(q.x, 1.0 - q.x), min(q.y, 1.0 - q.y)));
 float g = 0.94 + 0.06 * sin(UV.x * 210.0 + sin(UV.y * 34.0) * 3.0); ALBEDO = mix(vec3(0.72, 0.68, 0.54), vec3(0.055, 0.04, 0.03), k) * g * mix(0.6, 1.0, e); ROUGHNESS = 0.85; SPECULAR = 0.15; }" } };
        Inst(new PlaneMesh { Size = new Vector2(Cell * 8, Cell * 8) }, _squares, r, V(0, BoardTop, 0));
    }

    static readonly Dictionary<int, ArrayMesh> PieceMesh = new();
    static ArrayMesh Turned(int type)
    {
        if (PieceMesh.TryGetValue(type, out var m)) return m; var p = new List<Vector2>(); void A(float x, float y) => p.Add(new Vector2(x, y));
        float b = type is 1 ? 0.0115f : type >= 5 ? 0.0145f : 0.013f; A(0, 0); A(b, 0); A(b, 0.0025f); A(b * 0.86f, 0.0045f); A(b * 0.92f, 0.006f); A(b * 0.6f, 0.0095f);
        switch (type)
        {
            case 1: A(0.0042f, 0.017f); A(0.0066f, 0.0205f); A(0.0042f, 0.022f); A(0.0066f, 0.025f); A(0.0072f, 0.028f); A(0.0055f, 0.0322f); A(0, 0.034f); break;
            case 2: A(0.0068f, 0.0125f); A(0.0085f, 0.0145f); A(0, 0.0155f); break;
            case 3: A(0.0048f, 0.026f); A(0.0082f, 0.0295f); A(0.0048f, 0.0315f); A(0.0075f, 0.0365f); A(0.0068f, 0.042f); A(0.0028f, 0.048f); A(0.0032f, 0.05f); A(0, 0.0525f); break;
            case 4: A(0.0066f, 0.0255f); A(0.0095f, 0.028f); A(0.0095f, 0.036f); A(0.0066f, 0.036f); A(0.0062f, 0.032f); A(0, 0.032f); break;
            case 5: A(0.005f, 0.034f); A(0.0098f, 0.038f); A(0.005f, 0.0405f); A(0.0098f, 0.0535f); A(0.006f, 0.0515f); A(0, 0.0545f); break;
            default: A(0.0054f, 0.037f); A(0.0102f, 0.041f); A(0.0054f, 0.0435f); A(0.0095f, 0.055f); A(0.0082f, 0.0575f); A(0, 0.0605f); break;
        }
        return PieceMesh[type] = Lathe(p, 22, 1, true);
    }
    /// <summary>One man of the set (1 pawn ... 6 king), carved ivory, plain or stained; its foot at the origin, a knight's nose toward -z.</summary>
    public static Node3D Piece(Node3D r, int type, bool white)
    {
        var o = Sub(r, "", default); var m = white ? Ivory : Stained;
        On(o, "", n =>
        {
            Inst(Turned(type), m, n);
            if (type == 2) { Tube(n, new[] { V(0, 0.013f, 0.003f), V(0, 0.022f, 0.0052f), V(0, 0.031f, 0.003f), V(0, 0.037f, -0.0015f) }, t => Mathf.Lerp(0.0072f, 0.0054f, t), m, 12, 12, true); Tube(n, new[] { V(0, 0.0385f, 0.001f), V(0, 0.0355f, -0.0055f), V(0, 0.0305f, -0.0118f) }, t => Mathf.Lerp(0.0056f, 0.0032f, t), m, 10, 10, true); foreach (int s in new[] { -1, 1 }) Cyl(n, V(s * 0.0026f, 0.0435f, 0.0022f), 0.0018f, 0.0062f, m, V(12, 0, 0), 8, 0.0003f); for (int i = 0; i < 6; i++) Box(n, V(0, 0.0205f + i * 0.0035f, 0.0108f - i * i * 0.00022f), V(0.0022f, 0.0026f, 0.0036f), m); }
            if (type == 3) Box(n, V(0.0045f, 0.0425f, 0), V(0.006f, 0.0014f, 0.009f), white ? Stained : C(0.03f, 0.025f, 0.02f), V(0, 0, 40));
            if (type == 4) for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5; Box(n, V(Mathf.Sin(a) * 0.0079f, 0.0375f, Mathf.Cos(a) * 0.0079f), V(0.0052f, 0.004f, 0.0028f), m, V(0, Mathf.RadToDeg(a), 0)); }
            if (type == 5) { for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; Ball(n, V(Mathf.Sin(a) * 0.0088f, 0.0545f, Mathf.Cos(a) * 0.0088f), 0.0016f, m); } Ball(n, V(0, 0.0565f, 0), 0.0028f, m); }
            if (type == 6) { Box(n, V(0, 0.0655f, 0), V(0.0026f, 0.011f, 0.0026f), m); Box(n, V(0, 0.0668f, 0), V(0.0085f, 0.0027f, 0.0026f), m); }
        });
        return o;
    }

    /// <summary>The games table (top at 0.74): baize let into the wood, turned legs, a shelf of score sheets.</summary>
    static void Table177(Node3D r) => On(r, "", n =>
    {
        var w = Mahogany; RBox(n, V(0, 0.722f, 0), V(0.92f, 0.036f, 0.72f), 0.008f, w); Box(n, V(0, 0.7415f, 0), V(0.8f, 0.004f, 0.6f), Baize); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.42f, 0.7405f, 0), V(0.004f, 0.003f, 0.64f), Brass); Box(n, V(0, 0.7405f, s * 0.318f), V(0.844f, 0.003f, 0.004f), Brass); }
        foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.38f, 0.665f, 0), V(0.02f, 0.078f, 0.5f), w); Box(n, V(0, 0.665f, s * 0.28f), V(0.7f, 0.078f, 0.02f), w); }
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { var p = V(a * 0.38f, 0, b * 0.28f); Box(n, p + V(0, 0.655f, 0), V(0.054f, 0.097f, 0.054f), w); Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.016f, 0), new Vector2(0.018f, 0.03f), new Vector2(0.012f, 0.05f), new Vector2(0.024f, 0.32f), new Vector2(0.018f, 0.5f), new Vector2(0.026f, 0.53f), new Vector2(0.02f, 0.56f), new Vector2(0.026f, 0.607f), new Vector2(0, 0.607f) }, 18), w, n, p); }
        foreach (float x in new[] { -0.3f, 0.3f }) { Box(n, V(x, 0.75f, -0.22f), V(0.14f, 0.012f, 0.2f), Paper); LinesFlat(n, V(x, 0.7572f, -0.3f), 0.11f, 11, 0.014f, C(0.15f, 0.16f, 0.25f), x > 0 ? 3 : 8); } Rod(n, V(0.34f, 0.7605f, -0.24f), V(0.27f, 0.7605f, -0.14f), 0.0035f, C(0.55f, 0.08f, 0.06f));
    });

    /// <summary>A tall chest of six shallow drawers, 0.44 wide, front at -z. D0 (the top one) to D5 slide out toward -z by 0.24.</summary>
    static void Drawers177(Node3D r)
    {
        var w = Mahogany;
        On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.21f, 0.6f, 0), V(0.02f, 1.08f, 0.4f), w); Box(n, V(0, 0.6f, 0.19f), V(0.4f, 1.08f, 0.02f), w); RBox(n, V(0, 1.152f, 0), V(0.48f, 0.024f, 0.44f), 0.006f, w); RBox(n, V(0, 0.05f, 0.004f), V(0.46f, 0.07f, 0.412f), 0.006f, w); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Ball(n, V(a * 0.19f, 0.012f, b * 0.16f), 0.0245f, w);
            for (int i = 0; i <= 6; i++) Box(n, V(0, 1.132f - i * 0.175f, 0.01f), V(0.4f, 0.012f, 0.36f), w);
            Box(n, V(0, 1.172f, 0.05f), V(0.2f, 0.016f, 0.14f), C(0.16f, 0.2f, 0.32f)); Box(n, V(0.004f, 1.186f, 0.05f), V(0.17f, 0.011f, 0.13f), C(0.42f, 0.12f, 0.1f), V(0, 9, 0));
        });
        for (int i = 0; i < 6; i++)
        {
            var d = Sub(r, "D" + i, V(0, 1.0445f - i * 0.175f, 0)); int k = i;
            On(d, "", n =>
            {
                RBox(n, V(0, 0, -0.194f), V(0.392f, 0.155f, 0.018f), 0.004f, w); Box(n, V(0, -0.066f, -0.01f), V(0.37f, 0.008f, 0.35f), w); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.181f, -0.017f, -0.01f), V(0.008f, 0.09f, 0.35f), w); Box(n, V(0, -0.017f, 0.161f), V(0.354f, 0.09f, 0.008f), w); Box(n, V(0, -0.0595f, -0.01f), V(0.352f, 0.005f, 0.33f), Baize);
                Box(n, V(0, 0.03f, -0.2045f), V(0.075f, 0.034f, 0.003f), Brass); Box(n, V(0, 0.03f, -0.2065f), V(0.064f, 0.024f, 0.0015f), Paper); for (int q = 0; q <= k; q++) Box(n, V((q - k / 2f) * 0.008f, 0.03f, -0.2076f), V(0.0024f, 0.013f, 0.001f), Stained);
                Torus(n, V(0, -0.024f, -0.211f), 0.016f, 0.0026f, Brass, V(90, 0, 0)); Ball(n, V(0, -0.008f, -0.206f), 0.006f, Brass);
            });
        }
    }

    static void Cup(Node3D n, Vector3 at, float h, StandardMaterial3D m)
    {
        Box(n, at + V(0, h * 0.09f, 0), V(h * 0.36f, h * 0.18f, h * 0.36f), Stained); Box(n, at + V(0, h * 0.09f, -h * 0.182f), V(h * 0.24f, h * 0.09f, 0.002f), Brass);
        Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(h * 0.13f, 0), new Vector2(h * 0.03f, h * 0.1f), new Vector2(h * 0.045f, h * 0.24f), new Vector2(h * 0.03f, h * 0.3f), new Vector2(h * 0.17f, h * 0.45f), new Vector2(h * 0.21f, h * 0.8f), new Vector2(h * 0.195f, h * 0.8f), new Vector2(h * 0.15f, h * 0.48f), new Vector2(0, h * 0.38f) }, 24, 1, true), m, n, at + V(0, h * 0.18f, 0));
        foreach (int s in new[] { -1, 1 }) Tube(n, new[] { at + V(s * h * 0.17f, h * 0.68f, 0), at + V(s * h * 0.32f, h * 0.74f, 0), at + V(s * h * 0.3f, h * 0.9f, 0), at + V(s * h * 0.2f, h * 0.9f, 0) }, _ => h * 0.018f, m, 14, 8, true);
    }
    /// <summary>A wall shelf of cups and photographs, 1.3 wide.</summary>
    static void Trophies(Node3D r) => On(r, "", n =>
    {
        var silver = C(0.62f, 0.62f, 0.6f, 0.6f, 0.25f); foreach (float y in new[] { 0f, 0.42f }) { RBox(n, V(0, y, -0.11f), V(1.3f, 0.026f, 0.22f), 0.004f, Mahogany); foreach (float x in new[] { -0.5f, 0.5f }) { Box(n, V(x, y - 0.05f, -0.09f), V(0.024f, 0.074f, 0.17f), Mahogany); } }
        Cup(n, V(-0.48f, 0.013f, -0.11f), 0.27f, Brass); Cup(n, V(-0.2f, 0.013f, -0.12f), 0.18f, silver); Cup(n, V(0.03f, 0.013f, -0.1f), 0.21f, silver); Cup(n, V(0.46f, 0.013f, -0.11f), 0.3f, Brass); Cup(n, V(0.3f, 0.433f, -0.11f), 0.22f, Brass);
        Box(n, V(0.25f, 0.1f, -0.07f), V(0.16f, 0.17f, 0.014f), Stained, V(-10, 0, 0)); Box(n, V(0.25f, 0.1005f, -0.079f), V(0.13f, 0.14f, 0.003f), C(0.5f, 0.47f, 0.42f), V(-10, 0, 0)); foreach (int s in new[] { -1, 1 }) { Ball(n, V(0.25f + s * 0.03f, 0.112f, -0.0815f), 0.012f, C(0.24f, 0.2f, 0.18f), V(1, 1.2f, 0.2f)); Box(n, V(0.25f + s * 0.03f, 0.076f, -0.0745f), V(0.036f, 0.045f, 0.003f), C(0.2f, 0.19f, 0.2f), V(-10, 0, 0)); }
        for (int i = 0; i < 9; i++) { float h = 0.17f + (i * 7 % 5) * 0.012f; RBox(n, V(-0.56f + i * 0.045f, 0.433f + h / 2, -0.1f), V(0.036f, h, 0.14f), 0.003f, C(0.18f + i * 3 % 4 * 0.1f, 0.14f + i % 3 * 0.06f, 0.12f + i * 5 % 4 * 0.05f)); Box(n, V(-0.56f + i * 0.045f, 0.433f + h * 0.75f, -0.1713f), V(0.028f, 0.012f, 0.0016f), Brass); } RBox(n, V(-0.115f, 0.515f, -0.1f), V(0.036f, 0.18f, 0.14f), 0.003f, C(0.12f, 0.2f, 0.16f), V(0, 0, 19));
    });

    /// <summary>The results of thirty years of games: a framed graph of its strength, 1.1 by 0.75.</summary>
    static void Chart(Node3D r) => On(r, "", n =>
    {
        foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.54f, 0, -0.014f), V(0.03f, 0.75f, 0.028f), Mahogany); Box(n, V(0, s * 0.36f, -0.014f), V(1.05f, 0.03f, 0.028f), Mahogany); } Box(n, V(0, 0, -0.006f), V(1.05f, 0.69f, 0.012f), Paper); var ink = C(0.12f, 0.13f, 0.2f); var red = C(0.62f, 0.1f, 0.07f);
        for (int i = 0; i < 11; i++) Box(n, V(0.42f - i * 0.084f, 0, -0.0125f), V(0.0012f, 0.52f, 0.002f), C(0.62f, 0.66f, 0.68f)); for (int i = 0; i < 7; i++) Box(n, V(0, -0.26f + i * 0.0866f, -0.0125f), V(0.84f, 0.0012f, 0.0024f), C(0.62f, 0.66f, 0.68f)); Box(n, V(0.42f, 0, -0.0135f), V(0.004f, 0.52f, 0.003f), ink); Box(n, V(0, -0.26f, -0.0135f), V(0.84f, 0.004f, 0.0035f), ink);
        float[] y = { 0.02f, 0.05f, 0.04f, 0.13f, 0.2f, 0.19f, 0.31f, 0.36f, 0.35f, 0.45f, 0.5f }; for (int i = 0; i + 1 < y.Length; i++) Rod(n, V(0.42f - i * 0.084f, -0.26f + y[i], -0.016f), V(0.42f - (i + 1) * 0.084f, -0.26f + y[i + 1], -0.016f), 0.0032f, red); foreach (int i in new[] { 1, 3, 4, 6, 9 }) Ball(n, V(0.42f - i * 0.084f, -0.26f + y[i], -0.017f), 0.008f, ink); Lines(n, V(0, 0.315f, -0.0135f), 0.5f, 2, 0.022f, ink, 4); Lines(n, V(0.2f, 0.17f, -0.014f), 0.2f, 3, 0.018f, ink, 9); Torus(n, V(-0.336f, 0.19f, -0.017f), 0.03f, 0.0028f, red, V(90, 0, 0));
    });

    /// <summary>What's left of Andersenn: a rack computer with a dent the size of a chessboard, its robot arm hanging.</summary>
    static void Andersenn(Node3D r) => On(r, "", n =>
    {
        var beige = C(0.66f, 0.63f, 0.53f, 0.9f); var soot = C(0.07f, 0.065f, 0.06f, 1f); RBox(n, V(0, 0.02f, 0), V(0.66f, 0.04f, 0.62f), 0.006f, Dark); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.3f, 0.79f, 0.02f), V(0.03f, 1.5f, 0.54f), beige, V(0, 0, s < 0 ? 0 : 1.4f)); Box(n, V(0, 0.79f, 0.278f), V(0.57f, 1.5f, 0.02f), beige); RBox(n, V(0.006f, 1.553f, 0.02f), V(0.65f, 0.03f, 0.58f), 0.008f, beige, V(0, 0, -1.2f));
        for (int i = 0; i < 3; i++) { float y = 0.17f + i * 0.2f; RBox(n, V(0, y, -0.01f), V(0.56f, 0.18f, 0.5f), 0.006f, i == 1 ? Metal(0.6f) : beige); for (int k = 0; k < 8; k++) Box(n, V(-0.2f + k * 0.035f, y, -0.262f), V(0.018f, 0.1f, 0.006f), Dark); BoltZ(n, V(0.25f, y + 0.05f, -0.262f), 0.009f, Steel); }
        Box(n, V(0, 0.98f, 0.2f), V(0.55f, 0.56f, 0.012f), soot); var g = new Random(975); for (int i = 0; i < 7; i++) { var a = V(-0.24f + i * 0.075f, 1.22f - i % 3 * 0.02f, 0.18f); Tube(n, new[] { a, a + V(0.02f, -0.12f, -0.08f - (float)g.NextDouble() * 0.12f), a + V(-0.03f + (float)g.NextDouble() * 0.08f, -0.26f - (float)g.NextDouble() * 0.12f, -0.1f - (float)g.NextDouble() * 0.16f) }, _ => 0.0042f, new[] { C(0.6f, 0.1f, 0.08f), C(0.12f, 0.25f, 0.5f), C(0.65f, 0.55f, 0.1f), Dark }[i % 4], 12, 8, true); }
        foreach (var (p, q) in new[] { (V(-0.17f, 0.86f, 0.08f), V(20, 14, 24)), (V(0.12f, 0.84f, 0.02f), V(-12, 30, -16)), (V(0.02f, 0.9f, 0.1f), V(64, 5, 10)) }) { RBox(n, p, V(0.2f, 0.006f, 0.15f), 0.002f, C(0.1f, 0.26f, 0.14f), q); }
        RBox(n, V(-0.03f, 1.33f, -0.215f), V(0.5f, 0.3f, 0.02f), 0.006f, beige, V(13, 0, -9)); Box(n, V(-0.11f, 1.32f, -0.247f), V(0.2f, 0.16f, 0.012f), soot, V(13, 0, -9)); for (int i = 0; i < 9; i++) { float a = i * 0.7f; Rod(n, V(-0.11f, 1.32f, -0.256f), V(-0.11f + Mathf.Cos(a) * 0.1f, 1.32f + Mathf.Sin(a) * 0.08f, -0.258f + Mathf.Sin(a) * 0.018f), 0.0012f, C(0.6f, 0.65f, 0.65f)); }
        // the arm
        Cyl(n, V(0.39f, 0.9f, -0.12f), 0.06f, 0.09f, Metal(0.7f), V(0, 0, 90), 24); Rod(n, V(0.45f, 0.9f, -0.12f), V(0.5f, 0.62f, -0.3f), 0.026f, C(0.72f, 0.4f, 0.08f)); Ball(n, V(0.5f, 0.62f, -0.3f), 0.04f, Dark); Rod(n, V(0.5f, 0.62f, -0.3f), V(0.47f, 0.36f, -0.36f), 0.02f, C(0.72f, 0.4f, 0.08f)); Ball(n, V(0.47f, 0.35f, -0.36f), 0.028f, Dark); foreach (int s in new[] { -1, 1 }) { Rod(n, V(0.47f + s * 0.012f, 0.34f, -0.36f), V(0.47f + s * 0.034f, 0.27f, -0.37f), 0.006f, Steel); Rod(n, V(0.47f + s * 0.034f, 0.27f, -0.37f), V(0.47f + s * 0.012f, 0.22f, -0.37f), 0.005f, Steel); }
        Tube(n, new[] { V(0.4f, 0.95f, -0.08f), V(0.48f, 0.86f, -0.05f), V(0.55f, 0.66f, -0.22f), V(0.49f, 0.5f, -0.33f) }, _ => 0.006f, Dark, 16, 8, true);
    });

    /// <summary>The Level-4 storage locker, its door standing open and a cut-out for the board inside.</summary>
    static void Locker(Node3D r) => On(r, "", n =>
    {
        var m = Metal(0.62f); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.31f, 0.5f, -0.24f), V(0.02f, 1f, 0.46f), m); foreach (float y in new[] { 0.01f, 0.99f }) Box(n, V(0, y, -0.24f), V(0.6f, 0.02f, 0.46f), m); Box(n, V(0, 0.5f, -0.015f), V(0.6f, 0.96f, 0.02f), m); Box(n, V(0, 0.5f, -0.23f), V(0.598f, 0.016f, 0.41f), m);
        RBox(n, V(0, 0.545f, -0.25f), V(0.54f, 0.07f, 0.4f), 0.01f, C(0.12f, 0.12f, 0.13f, 1f)); Box(n, V(0, 0.5806f, -0.25f), V(0.41f, 0.0024f, 0.35f), C(0.045f, 0.045f, 0.05f, 1f));
        var d = Sub(n, "", V(0.32f, 0.5f, -0.47f)); d.RotationDegrees = V(0, -118, 0); RBox(d, V(-0.31f, 0, -0.012f), V(0.62f, 0.98f, 0.024f), 0.004f, m); RBox(d, V(-0.53f, 0.04f, -0.036f), V(0.05f, 0.14f, 0.024f), 0.004f, Dark); Box(d, V(-0.31f, 0.26f, -0.0255f), V(0.28f, 0.1f, 0.003f), C(0.75f, 0.62f, 0.12f)); Box(d, V(-0.31f, 0.26f, -0.0278f), V(0.2f, 0.028f, 0.002f), Stained); foreach (float y in new[] { -0.36f, 0.36f }) Cyl(d, V(0, y, 0), 0.012f, 0.09f, Steel, null, 12);
        for (int i = 0; i < 3; i++) RBox(n, V(-0.15f + i * 0.14f, 0.1f, -0.2f), V(0.1f, 0.16f, 0.3f), 0.004f, C(0.3f + i * 0.08f, 0.28f, 0.22f));
    });

    static void Clock(Node3D r) => On(r, "", n =>
    {
        RBox(n, V(0, 0.055f, 0), V(0.2f, 0.11f, 0.06f), 0.01f, Mahogany); foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.048f, 0.056f, -0.031f), 0.038f, 0.004f, Paper, V(90, 0, 0), 32); Torus(n, V(s * 0.048f, 0.056f, -0.033f), 0.038f, 0.0028f, Brass, V(90, 0, 0)); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Box(n, V(s * 0.048f + Mathf.Sin(a) * 0.031f, 0.056f + Mathf.Cos(a) * 0.031f, -0.0334f), V(0.0018f, 0.005f, 0.001f), Stained, V(0, 0, -Mathf.RadToDeg(a))); } Rod(n, V(s * 0.048f, 0.056f, -0.0355f), V(s * 0.048f + 0.012f, 0.082f, -0.0355f), 0.0011f, Stained); Rod(n, V(s * 0.048f, 0.056f, -0.036f), V(s * 0.048f - 0.016f, 0.06f, -0.036f), 0.0015f, Stained); Cyl(n, V(s * 0.05f, 0.1165f, 0), 0.007f, 0.015f, Brass, null, 14); }
    });

    /// <summary>A round-backed wooden chair (seat at 0.46), its back toward +z.</summary>
    static void Chair(Node3D r) => On(r, "", n =>
    {
        var w = Mahogany; RBox(n, V(0, 0.445f, 0), V(0.44f, 0.03f, 0.42f), 0.012f, w); RBox(n, V(0, 0.468f, -0.005f), V(0.38f, 0.024f, 0.36f), 0.012f, Baize); foreach (int a in new[] { -1, 1 }) { Rod(n, V(a * 0.18f, 0.432f, -0.17f), V(a * 0.2f, 0, -0.19f), 0.018f, w, 0.012f); Rod(n, V(a * 0.18f, 0.432f, 0.17f), V(a * 0.2f, 0, 0.22f), 0.018f, w, 0.012f); Rod(n, V(a * 0.19f, 0.2f, -0.18f), V(a * 0.19f, 0.2f, 0.195f), 0.009f, w); }
        Rod(n, V(-0.19f, 0.24f, 0.01f), V(0.19f, 0.24f, 0.01f), 0.009f, w); Tube(n, new[] { V(-0.2f, 0.455f, 0.19f), V(-0.205f, 0.75f, 0.225f), V(-0.12f, 0.92f, 0.245f), V(0, 0.955f, 0.25f), V(0.12f, 0.92f, 0.245f), V(0.205f, 0.75f, 0.225f), V(0.2f, 0.455f, 0.19f) }, _ => 0.014f, w, 40, 10, true); for (int i = -2; i <= 2; i++) Rod(n, V(i * 0.058f, 0.455f, 0.192f), V(i * 0.05f, 0.945f - i * i * 0.012f, 0.247f), 0.0065f, w);
    });
}
