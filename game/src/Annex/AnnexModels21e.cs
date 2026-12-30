using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 178-187 batch, fifth part: SCP-184, what it stands on, and what it gets wrong.</summary>
public static class AnnexModels21e
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Wood(float k = 1, float uv = 1) => AnnexKit.Mat("wood.jpg", new Color(k * 0.8f, k * 0.72f, k * 0.62f));
    static StandardMaterial3D Glassy => new() { AlbedoColor = new Color(0.62f, 0.8f, 0.78f, 0.34f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    static void Part(Node3D r, string name, Action<Node3D> build) { r.AddChild(new Node3D { Name = name }); On(r, name, build); }

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "orb184": On(r, "", n => Orb(n, 0.05f)); return true;
            case "magnet184": Magnet(r); return true;
            case "switch184": Switch(r); return true;
            case "coil184": On(r, "", n => { for (int k = 0; k < 7; k++) Torus(n, V(0, 0.012f + k * 0.0095f, 0), 0.085f - k % 2 * 0.008f, 0.0058f, C(0.6f, 0.3f, 0.15f, 0.55f, 0.35f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.085f, 0.04f, 0), V(0.034f, 0.085f, 0.014f), 0.003f, C(0.7f, 0.66f, 0.5f, 0.95f)); }); return true;
            case "way184": On(r, "", n => Frame(n, C(0.2f, 0.21f, 0.22f, 0.8f))); return true;
            case "blank184": On(r, "", n => { Frame(n, Wood(0.62f)); Leaf(n, true); }); return true;
            case "blankshut184": On(r, "", n => { Frame(n, Metal(0.62f)); Leaf(n, false); }); return true;
            case "keypad184": On(r, "", Keypad); return true;
            case "medkit184": On(r, "", Medkit); return true;
            case "sign184": On(r, "", Sign); return true;
            case "desk184": Desk(r); return true;
            case "picture184a": Picture(r, 0.62f); return true;
            case "picture184b": Picture(r, 1.35f); return true;
            case "picture184c": Picture(r, 2.9f); return true;
            case "plan184": Plan(r); return true;
            case "survey184": Survey(r); return true;
            case "wood184": On(r, "", n => { RBox(n, V(0, 0.0035f, 0), V(0.086f, 0.005f, 0.054f), 0.0015f, Wood(1.0f, 4)); RBox(n, V(0, 0.0063f, 0.017f), V(0.0855f, 0.0006f, 0.009f), 0.0002f, C(0.16f, 0.1f, 0.06f, 0.95f)); RBox(n, V(-0.026f, 0.0063f, -0.008f), V(0.02f, 0.0006f, 0.024f), 0.0002f, C(0.3f, 0.2f, 0.12f, 0.95f)); }); return true;
            case "glass184": On(r, "", n => { RBox(n, V(0, 0.055f, 0), V(0.26f, 0.11f, 0.18f), 0.014f, Glassy); RBox(n, V(0, 0.111f, 0), V(0.07f, 0.004f, 0.02f), 0.001f, C(0.6f, 0.75f, 0.73f, 0.3f)); RBox(n, V(0, 0.111f, 0), V(0.02f, 0.0044f, 0.07f), 0.001f, C(0.6f, 0.75f, 0.73f, 0.3f)); Tube(n, new[] { V(-0.05f, 0.105f, -0.09f), V(-0.04f, 0.13f, -0.1f), V(0.04f, 0.13f, -0.1f), V(0.05f, 0.105f, -0.09f) }, _ => 0.005f, Glassy, 12, 8); }); return true;
            case "stone184": On(r, "", n => { RBox(n, V(0, 0.026f, 0), V(0.05f, 0.05f, 0.028f), 0.003f, AnnexKit.Mat("concretewall.jpg", new Color(0.8f, 0.8f, 0.78f))); foreach (int s in new[] { -1, 1 }) Cyl(n, V(s * 0.012f, 0.054f, 0), 0.006f, 0.006f, C(0.36f, 0.36f, 0.35f, 1), null, 10); }); return true;
        }
        return AnnexModels21f.Make(name, r);
    }

    // ---------------------------------------------------------------- the thing itself

    /// <summary>A hollow dodecahedron: a round hole in each face, no two alike, and a ball on each corner.</summary>
    static void Orb(Node3D n, float size)
    {
        float g = (1 + Mathf.Sqrt(5)) / 2, q = 1 / g, R = size * 0.86f; var v = new List<Vector3>(); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { foreach (int c in new[] { -1, 1 }) v.Add(V(a, b, c)); v.Add(V(0, a * q, b * g)); v.Add(V(a * q, b * g, 0)); v.Add(V(a * g, 0, b * q)); }
        v = v.Select(p => p.Normalized() * R).ToList(); var ns = new List<Vector3>(); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { ns.Add(V(a, 0, b * g).Normalized()); ns.Add(V(0, b * g, a).Normalized()); ns.Add(V(b * g, a, 0).Normalized()); }
        // (stood on a face)
        var turn = new Quaternion(ns[0], Vector3.Down); float drop = R * 0.7947f; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nr) { if ((b - a).Cross(c - a).Dot(nr) > 0) (b, d) = (d, b); foreach (var p in new[] { a, b, c, a, c, d }) { st.SetNormal(nr); st.SetUV(new Vector2(p.X + p.Z, p.Y + p.Z * 0.5f) * 14); st.AddVertex(p + Vector3.Up * drop); } }
        for (int f = 0; f < 12; f++)
        {
            var m = (turn * ns[f]).Normalized(); var cs = v.Select(p => turn * p).OrderByDescending(p => p.Dot(m)).Take(5).ToList(); var c = cs.Aggregate(Vector3.Zero, (s, p) => s + p) / 5; var ax = (cs[0] - c).Normalized(); var ay = m.Cross(ax); cs = cs.OrderBy(p => Mathf.Atan2((p - c).Dot(ay), (p - c).Dot(ax))).ToList();
            float hole = c.DistanceTo((cs[0] + cs[1]) / 2) * (0.34f + 0.42f * ((f * 5 + 3) % 12) / 11f), th = size * 0.09f; const int K = 40;
            Vector3 Rim(float t) { var d = ax * Mathf.Cos(t) + ay * Mathf.Sin(t); float best = 9; for (int i = 0; i < 5; i++) { var a = cs[i] - c; var b = cs[(i + 1) % 5] - c; var o = ((a + b) / 2).Normalized(); float k = d.Dot(o); if (k > 0.01f) best = Mathf.Min(best, a.Dot(o) / k); } return d * best; }
            for (int i = 0; i < K; i++)
            {
                float t0 = Mathf.Tau * i / K, t1 = Mathf.Tau * (i + 1) / K; Vector3 d0 = ax * Mathf.Cos(t0) + ay * Mathf.Sin(t0), d1 = ax * Mathf.Cos(t1) + ay * Mathf.Sin(t1), o0 = Rim(t0), o1 = Rim(t1), back = -m * th; float s = 0.9f;
                Quad(c + d0 * hole, c + o0, c + o1, c + d1 * hole, m); Quad(c + d0 * hole + back, c + o0 * s + back, c + o1 * s + back, c + d1 * hole + back, -m); Quad(c + d0 * hole, c + d1 * hole, c + d1 * hole + back, c + d0 * hole + back, -(d0 + d1).Normalized());
            }
        }
        var mat = C(0.42f, 0.4f, 0.33f, 0.55f, 0.45f); Inst(Keep(st), mat, n); var ball = C(0.5f, 0.47f, 0.38f, 0.5f, 0.45f); foreach (var p in v) BallHi(n, turn * p * 1.03f + Vector3.Up * drop, size * 0.115f, ball);
    }

    /// <summary>The electromagnet, waist high: two wound limbs under an iron yoke with a dished top, and one of them burnt through. "Mended": the new winding.</summary>
    static void Magnet(Node3D r)
    {
        var iron = Metal(0.5f); var cu = C(0.5f, 0.26f, 0.13f, 0.6f, 0.3f); On(r, "", n =>
        {
            RBox(n, V(0, 0.09f, 0), V(1.0f, 0.18f, 0.72f), 0.012f, Metal(0.34f)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) BoltY(n, V(a * 0.43f, 0.184f, b * 0.29f), 0.022f, Metal(0.7f));
            foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.27f, 0.52f, 0), 0.1f, 0.68f, iron, null, 28); foreach (float y in new[] { 0.2f, 0.815f }) Cyl(n, V(s * 0.27f, y, 0), 0.215f, 0.022f, C(0.16f, 0.11f, 0.07f, 0.9f), null, 36); }
            for (int k = 0; k < 24; k++) Torus(n, V(-0.27f, 0.222f + k * 0.0247f, 0), 0.19f, 0.0125f, cu);
            RBox(n, V(0, 0.885f, 0), V(0.94f, 0.12f, 0.34f), 0.012f, iron); Inst(Lathe(new[] { new Vector2(0.001f, 0.945f), new Vector2(0.14f, 0.945f), new Vector2(0.13f, 1.0f), new Vector2(0.1f, 1.005f), new Vector2(0.06f, 0.992f), new Vector2(0.001f, 0.99f) }, 40), Metal(0.72f), n);
            Tube(n, new[] { V(0.45f, 0.24f, 0.12f), V(0.62f, 0.12f, 0.2f), V(0.8f, 0.02f, 0.3f), V(1.1f, 0.018f, 0.62f), V(1.3f, 0.018f, 1.1f) }, _ => 0.017f, Dark, 30, 10);
        });
        Part(r, "Burnt", n =>
        {
            var soot = C(0.05f, 0.045f, 0.04f, 1); for (int k = 0; k < 24; k++) if (k is < 8 or > 15) Torus(n, V(0.27f, 0.222f + k * 0.0247f, 0), 0.19f, 0.0125f, k is < 5 or > 18 ? cu : soot); Cyl(n, V(0.27f, 0.51f, 0), 0.128f, 0.2f, soot, null, 24);
            var g = new Random(4); for (int k = 0; k < 9; k++) { float a = Mathf.Tau * k / 9 + 0.3f; var p = new List<Vector3>(); for (int i = 0; i < 6; i++) { float b = a + i * 0.16f, rr = 0.18f + i * 0.02f * (0.4f + (float)g.NextDouble()); p.Add(V(0.27f + Mathf.Cos(b) * rr, 0.42f + k % 3 * 0.08f + i * 0.012f * (k % 2 * 2 - 1), Mathf.Sin(b) * rr)); } Tube(n, p, _ => 0.006f, k % 3 == 0 ? cu : soot, 12, 6); }
        });
        Part(r, "Mended", n => { for (int k = 0; k < 24; k++) Torus(n, V(0.27f, 0.222f + k * 0.0247f, 0), 0.19f, 0.0125f, C(0.68f, 0.36f, 0.19f, 0.5f, 0.35f)); });
    }

    /// <summary>The supply for it, on the wall: a knife switch in a box, a meter, a lamp. "Arm": the switch, up is on. "On": the lamp.</summary>
    static void Switch(Node3D r)
    {
        On(r, "", n =>
        {
            RBox(n, V(0, 0, -0.06f), V(0.42f, 0.62f, 0.12f), 0.008f, Metal(0.45f)); RBox(n, V(0, -0.06f, -0.1215f), V(0.3f, 0.34f, 0.005f), 0.002f, C(0.09f, 0.08f, 0.07f, 0.7f)); foreach (int s in new[] { -1, 1 }) foreach (float y in new[] { -0.17f, 0.06f }) RBox(n, V(s * 0.075f, y, -0.134f), V(0.03f, 0.05f, 0.022f), 0.002f, C(0.58f, 0.32f, 0.17f, 0.5f, 0.35f));
            Cyl(n, V(-0.09f, 0.215f, -0.124f), 0.058f, 0.01f, C(0.85f, 0.82f, 0.72f, 0.7f), V(90, 0, 0), 30); Torus(n, V(-0.09f, 0.215f, -0.127f), 0.058f, 0.005f, Dark, V(90, 0, 0)); RBox(n, V(-0.108f, 0.222f, -0.1305f), V(0.044f, 0.003f, 0.001f), 0.0003f, Dark, V(0, 0, 36)); Cyl(n, V(0.1f, 0.215f, -0.124f), 0.022f, 0.012f, Metal(0.7f), V(90, 0, 0), 20);
            Tube(n, new[] { V(0, -0.3f, -0.06f), V(0, -0.8f, -0.03f), V(0, -1.4f, -0.02f) }, _ => 0.016f, Dark, 12, 10);
        });
        Part(r, "Arm", n => { n.Position = V(0, -0.17f, -0.145f); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.075f, 0.12f, 0), V(0.014f, 0.26f, 0.012f), 0.002f, C(0.62f, 0.36f, 0.2f, 0.45f, 0.4f)); RBox(n, V(0, 0.25f, 0), V(0.19f, 0.03f, 0.016f), 0.004f, C(0.12f, 0.1f, 0.09f, 0.6f)); Tube(n, new[] { V(0, 0.25f, 0), V(0, 0.26f, -0.09f) }, _ => 0.014f, C(0.13f, 0.05f, 0.04f, 0.5f), 6, 12); });
        Part(r, "On", n => BallHi(n, V(0.1f, 0.215f, -0.132f), 0.016f, C(0.2f, 0.9f, 0.3f, 0.5f, 0, 2.2f)));
    }

    // ---------------------------------------------------------------- what it gets wrong. All stand against a wall at z = 0, front to -z

    const float DW = 1.3f, DH = 2.3f;
    static void Frame(Node3D n, Material m) { foreach (int s in new[] { -1, 1 }) RBox(n, V(s * (DW / 2 + 0.07f), DH / 2, -0.07f), V(0.14f, DH, 0.14f), 0.008f, m); RBox(n, V(0, DH + 0.07f, -0.071f), V(DW + 0.3f, 0.14f, 0.142f), 0.008f, m); }
    /// <summary>A door leaf: shut, or standing open on the same wall it hangs on.</summary>
    static void Leaf(Node3D n, bool open)
    {
        var h = new Node3D { Position = V(-DW / 2 + 0.01f, 0, -0.1f), RotationDegrees = V(0, open ? 104 : 0, 0) }; n.AddChild(h); var m = open ? Wood(0.8f) : Metal(0.7f); RBox(h, V(DW / 2 - 0.01f, DH / 2, 0), V(DW - 0.03f, DH - 0.02f, 0.045f), 0.004f, m);
        foreach (int s in new[] { -1, 1 }) foreach (float y in new[] { 0.62f, 1.62f }) RBox(h, V(DW / 2, y, s * 0.0235f), V(DW - 0.36f, 0.74f, 0.006f), 0.002f, open ? Wood(0.6f) : Metal(0.56f));
        foreach (int s in new[] { -1, 1 }) for (int k = 0; k < (open ? 1 : 3); k++) BallHi(h, V(DW - 0.12f - k * 0.13f, 1.02f, s * 0.052f), 0.028f, C(0.5f, 0.4f, 0.2f, 0.5f, 0.4f));   // (three handles, where it's remembered a handle and not how many)
    }
    static void Keypad(Node3D n)
    {
        RBox(n, V(0, 0, -0.03f), V(0.2f, 0.3f, 0.06f), 0.006f, Wood(0.9f, 2)); RBox(n, V(0, 0.095f, -0.0605f), V(0.13f, 0.05f, 0.004f), 0.001f, Wood(0.4f, 2)); for (int y = 0; y < 4; y++) for (int x = 0; x < 3; x++) RBox(n, V((x - 1) * 0.044f, 0.035f - y * 0.04f, -0.063f), V(0.032f, 0.028f, 0.01f), 0.003f, Wood(0.68f + 0.08f * ((x * 3 + y) % 4), 3));
        RBox(n, V(0.082f, -0.03f, -0.0615f), V(0.006f, 0.2f, 0.004f), 0.001f, Wood(0.25f, 2));
    }
    static void Medkit(Node3D n)
    {
        RBox(n, V(0, 0, -0.075f), V(0.42f, 0.34f, 0.15f), 0.018f, Glassy); foreach (var s in new[] { V(0.14f, 0.042f, 0.004f), V(0.042f, 0.14f, 0.004f) }) RBox(n, V(0, 0, -0.152f), s, 0.001f, C(0.66f, 0.8f, 0.78f, 0.25f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.13f, 0.172f, -0.12f), V(0.035f, 0.02f, 0.03f), 0.004f, Glassy);
        for (int k = 0; k < 4; k++) Cyl(n, V(-0.12f + k * 0.07f, -0.1f, -0.07f), 0.022f, 0.1f + k % 2 * 0.03f, Glassy, null, 16);
    }
    /// <summary>EXIT, by something that has only seen the word: the letters are all there.</summary>
    static void Sign(Node3D n)
    {
        RBox(n, V(0, 0, -0.03f), V(0.62f, 0.24f, 0.06f), 0.006f, C(0.86f, 0.87f, 0.84f, 0.8f)); var g = C(0.12f, 0.42f, 0.2f, 0.8f, 0, 0.35f); void Bar(float x, float y, float w, float h, float rot = 0) => RBox(n, V(x, y, -0.0615f), V(w, h, 0.004f), 0.001f, g, V(0, 0, rot));
        void E(float x, int d) { Bar(x, 0, 0.022f, 0.15f); foreach (float y in new[] { -0.064f, 0, 0.064f }) Bar(x + d * 0.035f, y, 0.07f, 0.02f); } void X(float x) { Bar(x, 0, 0.02f, 0.17f, 32); Bar(x, 0, 0.02f, 0.169f, -32); }
        E(0.24f, -1); X(0.11f); X(0.0f); Bar(-0.085f, 0, 0.022f, 0.15f); Bar(-0.12f, 0, 0.022f, 0.15f); Bar(-0.22f, -0.01f, 0.022f, 0.13f); Bar(-0.22f, -0.064f, 0.1f, 0.022f);
    }

    // ---------------------------------------------------------------- the office, three times as wide as it was

    static void Desk(Node3D r) => On(r, "", n =>
    {
        const float W = 4.4f; var w = Wood(0.72f); RBox(n, V(0, 0.75f, 0), V(W, 0.04f, 0.76f), 0.006f, Wood(0.85f)); RBox(n, V(0, 0.42f, 0.3f), V(W - 0.9f, 0.6f, 0.025f), 0.004f, w);
        foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * (W / 2 - 0.5f), 0.37f, 0), V(0.96f, 0.72f, 0.7f), 0.006f, w); for (int k = 0; k < 3; k++) { RBox(n, V(s * (W / 2 - 0.5f), 0.15f + k * 0.225f, -0.353f), V(0.9f, 0.2f, 0.018f), 0.004f, Wood(0.8f)); RBox(n, V(s * (W / 2 - 0.5f), 0.16f + k * 0.225f, -0.368f), V(0.36f, 0.016f, 0.02f), 0.004f, Brass); } }
        RBox(n, V(0, 0.773f, -0.05f), V(1.7f, 0.006f, 0.42f), 0.002f, C(0.12f, 0.2f, 0.15f, 0.95f)); // the blotter
        // a pen for a hand three times too wide; a telephone, the same
        Cyl(n, V(-0.9f, 0.782f, -0.1f), 0.009f, 0.5f, C(0.08f, 0.09f, 0.14f, 0.5f), V(0, 0, 90), 14); RBox(n, V(1.4f, 0.8f, 0.05f), V(0.62f, 0.06f, 0.2f), 0.012f, Dark); RBox(n, V(1.4f, 0.856f, 0.05f), V(0.7f, 0.035f, 0.05f), 0.012f, Dark); foreach (int s in new[] { -1, 1 }) RBox(n, V(1.4f + s * 0.31f, 0.845f, 0.05f), V(0.12f, 0.045f, 0.07f), 0.014f, Dark);
        for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) RBox(n, V(1.4f + (x - 1) * 0.09f, 0.832f, -0.03f + 0.022f * (y - 2)), V(0.06f, 0.006f, 0.012f), 0.002f, C(0.7f, 0.7f, 0.66f));
        RBox(n, V(-1.55f, 0.784f, 0.08f), V(0.72f, 0.026f, 0.28f), 0.002f, Metal(0.5f)); RBox(n, V(-1.55f, 0.8f, 0.08f), V(0.66f, 0.012f, 0.24f), 0.001f, Paper);
    });
    static void Picture(Node3D r, float w) => On(r, "", n =>
    {
        const float h = 0.48f; foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * (w / 2 + 0.02f), 0, -0.018f), V(0.04f, h + 0.08f, 0.036f), 0.004f, Wood(0.5f)); RBox(n, V(0, s * (h / 2 + 0.02f), -0.0175f), V(w, 0.04f, 0.035f), 0.004f, Wood(0.5f)); }
        Inst(new QuadMesh { Size = new Vector2(w, h) }, Tex("lake184.jpg", 1, 0.85f), n, V(0, 0, -0.012f), V(0, 180, 0));
    });
    /// <summary>Zeta-9's board: the rooms, as far as they've been. Rubbed out and drawn again.</summary>
    static void Plan(Node3D r) => On(r, "", n =>
    {
        RBox(n, V(0, 0, -0.012f), V(2.0f, 1.2f, 0.024f), 0.004f, C(0.84f, 0.85f, 0.83f, 0.6f)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 1.0f, 0, -0.018f), V(0.03f, 1.23f, 0.036f), 0.004f, Metal(0.9f)); RBox(n, V(0, s * 0.6f, -0.0175f), V(1.98f, 0.03f, 0.035f), 0.004f, Metal(0.9f)); }
        RBox(n, V(0, -0.61f, -0.05f), V(1.2f, 0.014f, 0.07f), 0.003f, Metal(0.9f)); var g = new Random(184); Inst(new QuadMesh { Size = new Vector2(1.9f, 1.1f) }, Tex("plan184.png", 1, 0.8f), n, V(0, 0, -0.0252f), V(0, 180, 0)); foreach (var (x, m) in new[] { (0.3f, C(0.5f, 0.1f, 0.1f, 0.6f)), (0.12f, C(0.1f, 0.14f, 0.4f, 0.6f)), (-0.2f, Dark) }) Cyl(n, V(x, -0.595f, -0.055f), 0.008f, 0.13f, m, V(0, 0, 90), 12);
    });
    /// <summary>The survey team's corner: a tripod with a measuring wheel's worth of line, rope, a lamp and a crate.</summary>
    static void Survey(Node3D r) => On(r, "", n =>
    {
        for (int k = 0; k < 3; k++) { float a = Mathf.Tau * k / 3 + 0.4f; Tube(n, new[] { V(0, 1.3f, 0), V(Mathf.Cos(a) * 0.42f, 0.012f, Mathf.Sin(a) * 0.42f) }, _ => 0.015f, Wood(0.95f), 4, 8); } Cyl(n, V(0, 1.31f, 0), 0.07f, 0.03f, Metal(0.6f), null, 24); RBox(n, V(0, 1.4f, 0), V(0.13f, 0.15f, 0.12f), 0.01f, C(0.62f, 0.52f, 0.12f, 0.7f)); Cyl(n, V(0, 1.41f, -0.09f), 0.034f, 0.1f, Dark, V(90, 0, 0), 22); Cyl(n, V(0, 1.41f, -0.141f), 0.026f, 0.004f, C(0.1f, 0.14f, 0.2f, 0.2f), V(90, 0, 0), 22);
        for (int k = 0; k < 6; k++) Torus(n, V(0.95f, 0.022f + k * 0.032f, 0.1f), 0.2f - k % 2 * 0.022f, 0.019f, C(0.62f, 0.5f, 0.3f, 1)); RBox(n, V(-0.95f, 0.2f, 0.12f), V(0.7f, 0.4f, 0.46f), 0.01f, C(0.2f, 0.24f, 0.17f, 0.85f)); RBox(n, V(-0.95f, 0.405f, 0.12f), V(0.73f, 0.03f, 0.49f), 0.006f, C(0.17f, 0.21f, 0.15f, 0.85f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(-0.95f + s * 0.2f, 0.36f, -0.115f), V(0.05f, 0.07f, 0.014f), 0.003f, Metal(0.8f));
        Cyl(n, V(-0.8f, 0.5f, 0.12f), 0.05f, 0.14f, C(0.7f, 0.56f, 0.12f, 0.7f), null, 20); Cyl(n, V(-0.8f, 0.585f, 0.12f), 0.042f, 0.03f, C(0.95f, 0.92f, 0.8f, 0.4f, 0, 0.8f), null, 20);
    });
}
