using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-149, 150, 153 and 155. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels18b
{
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Metal(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static StandardMaterial3D White => C(0.72f, 0.73f, 0.71f, 0.75f);
    static StandardMaterial3D Shell => C(0.36f, 0.2f, 0.12f, 0.45f, 0.1f);
    static StandardMaterial3D ShellPale => C(0.6f, 0.44f, 0.28f, 0.55f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "box149": FlyBox(r); return true;
            case "spray149": Spray(r); return true;
            case "net149": Net(r); return true;
            case "lever149": Lever(r); return true;
            case "scope149": Scope(r); return true;
            case "trap149": Trap(r); return true;
            case "louse150": Louse(r); return true;
            case "flask150": Flask(r, false); return true;
            case "flaskbroken150": Flask(r, true); return true;
            case "optable150": OpTable(r); return true;
            case "oplamp150": OpLamp(r); return true;
            case "incin150": Incin(r); return true;
            case "cot150": Cot(r); return true;
            case "deck150": Deck(r); return true;
            case "trolley150": Trolley(r); return true;
            case "drain153": Drain(r); return true;
            case "maw153": Maw(r); return true;
            case "worm153": Worm(r); return true;
            case "uv153": Uv(r); return true;
            case "valve153": Valve(r); return true;
            case "inlet153": Inlet(r); return true;
            case "dock155": Dock155(r); return true;
            case "gauges153": Gauges(r); return true;
            case "cray155": Cray(r); return true;
            case "tape155": Tape155(r); return true;
            case "printer155": Printer155(r); return true;
            case "rtg155": Rtg(r); return true;
            case "job155": Job(r); return true;
            case "abort155": Abort(r); return true;
            case "suits155": Suits(r); return true;
        }
        return AnnexModels19.Make(name, r);
    }

    // ---------------------------------------------------------------- 149

    static void FlyBox(Node3D r)
    {
        // a steel table, a box of plexiglass 1.5 m wide on it, mist nozzles in the lid, a branch, a dish; the front pane is cracked at a corner
        RBox(r, V(0, 0.82f, 0), V(1.7f, 0.05f, 1.0f), 0.006f, Metal()); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 0.79f, 0.4f, t * 0.44f), V(0.05f, 0.8f, 0.05f), 0.006f, Steel); RBox(r, V(0, 0.22f, 0), V(1.56f, 0.03f, 0.86f), 0.005f, Metal());
        var g = Glass(0.13f); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.745f, 1.3f, 0), V(0.012f, 0.86f, 0.86f), g); Box(r, V(0, 1.3f, s * 0.425f), V(1.478f, 0.86f, 0.012f), g); } foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 0.752f, 1.3f, t * 0.432f), V(0.03f, 0.88f, 0.03f), 0.004f, Dark); foreach (float y in new[] { 0.862f, 1.742f }) { foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.752f, y, 0), V(0.034f, 0.034f, 0.84f), 0.004f, Dark); RBox(r, V(0, y, s * 0.432f), V(1.48f, 0.034f, 0.034f), 0.004f, Dark); } }
        RBox(r, V(0, 1.775f, 0), V(1.52f, 0.03f, 0.88f), 0.005f, Metal(0.6f)); foreach (float x in new[] { -0.45f, 0, 0.45f }) { Cyl(r, V(x, 1.735f, 0), 0.02f, 0.05f, Brass, null, 16, 0.03f); Cyl(r, V(x, 1.81f, 0), 0.025f, 0.05f, Steel, null, 16); } Tube(r, new[] { V(-0.6f, 1.84f, 0), V(0, 1.845f, 0), V(0.6f, 1.84f, 0), V(0.72f, 1.8f, 0.2f), V(0.72f, 1.2f, 0.5f), V(0.7f, 0.3f, 0.47f) }, _ => 0.014f, C(0.4f, 0.42f, 0.36f, 0.6f), 40, 10); Cyl(r, V(0.45f, 0.42f, 0.1f), 0.13f, 0.36f, C(0.62f, 0.5f, 0.2f, 0.6f), null, 32); RBox(r, V(0.45f, 0.43f, -0.032f), V(0.14f, 0.14f, 0.006f), 0.002f, Paper); Lines(r, V(0.45f, 0.43f, -0.0375f), 0.1f, 4, 0.026f, Dark, 3, 0.002f);
        RBox(r, V(0, 0.87f, 0), V(1.44f, 0.05f, 0.82f), 0.01f, Tex("forestfloor.jpg", 1.2f, 1, 0, new Color(1.1f, 1, 0.8f))); var bark = C(0.33f, 0.25f, 0.17f, 1); Tube(r, new[] { V(-0.55f, 0.88f, 0.1f), V(-0.3f, 1.12f, 0.02f), V(0.05f, 1.2f, -0.05f), V(0.4f, 1.5f, 0.05f) }, t => 0.026f - 0.014f * t, bark, 26, 9); Tube(r, new[] { V(-0.2f, 1.15f, 0), V(-0.12f, 1.38f, 0.12f), V(-0.2f, 1.55f, 0.18f) }, t => 0.014f - 0.009f * t, bark, 14, 8); Tube(r, new[] { V(0.1f, 1.23f, -0.04f), V(0.24f, 1.24f, -0.2f), V(0.42f, 1.3f, -0.26f) }, t => 0.012f - 0.008f * t, bark, 14, 8); Inst(Lathe(new[] { new Vector2(0.001f, 0.9f), new Vector2(0.12f, 0.9f), new Vector2(0.14f, 0.93f), new Vector2(0.13f, 0.93f), new Vector2(0.11f, 0.908f), new Vector2(0.001f, 0.907f) }, 36), White, r, V(0.42f, 0, -0.12f)); Cyl(r, V(0.42f, 0.915f, -0.12f), 0.115f, 0.004f, C(0.32f, 0.05f, 0.04f, 0.25f), null, 32);
        // the crack, and the tape that was put over it
        var cr = C(0.9f, 0.95f, 0.95f, 0.4f, 0, 0.1f); var gen = new Random(149); for (int i = 0; i < 9; i++) { float a = Mathf.DegToRad(95 + i * 22 + gen.Next(12)), l = 0.1f + 0.2f * (float)gen.NextDouble(); var p = V(0.6f, 1.0f, -0.434f); var m = p + V(Mathf.Cos(a) * l * 0.5f + 0.012f, Mathf.Sin(a) * l * 0.5f, 0); var e = p + V(Mathf.Cos(a) * l, Mathf.Sin(a) * l, 0); Tube(r, new[] { p, m, e }, t => 0.0022f - 0.0016f * t, cr, 6, 5); } var hole = Cyl(r, V(0.6f, 1.0f, -0.436f), 0.014f, 0.002f, C(0.02f, 0.02f, 0.02f, 1), V(90, 0, 0), 9); hole.Name = "Hole"; var tape = Sub(r, "Tape", V(0.6f, 1.0f, -0.44f)); foreach (float a in new[] { 40f, -35f }) RBox(tape, V(0, 0, a > 0 ? 0 : -0.0035f), V(0.22f, 0.048f, 0.002f), 0.0008f, C(0.5f, 0.51f, 0.5f, 0.6f), V(0, 0, a));
    }
    static void Spray(Node3D r) { var y = C(0.72f, 0.55f, 0.08f, 0.45f, 0.1f); var k = C(0.1f, 0.1f, 0.1f, 0.6f); Cyl(r, V(0, 0.11f, 0), 0.033f, 0.2f, y, null, 36); Torus(r, V(0, 0.012f, 0), 0.0325f, 0.0025f, Steel); Inst(Lathe(new[] { new Vector2(0.033f, 0.21f), new Vector2(0.031f, 0.222f), new Vector2(0.02f, 0.232f), new Vector2(0.018f, 0.236f), new Vector2(0.001f, 0.237f) }, 32), Steel, r); Cyl(r, V(0, 0.248f, 0), 0.0125f, 0.022f, C(0.62f, 0.1f, 0.08f, 0.6f), null, 24, 0.011f); Cyl(r, V(0, 0.252f, -0.0125f), 0.0022f, 0.003f, k, V(90, 0, 0), 10); Cyl(r, V(0, 0.115f, 0), 0.0334f, 0.075f, k, null, 36); RBox(r, V(0, 0.115f, -0.0342f), V(0.03f, 0.045f, 0.0016f), 0.0006f, Paper); foreach (int s in new[] { -1, 1 }) Rod(r, V(-0.008f * s, 0.098f, -0.0358f), V(0.008f * s, 0.13f, -0.0358f), 0.0016f, C(0.6f, 0.1f, 0.07f, 0.8f)); }
    /// <summary>The airlock's curtain: floor to rail, in two halves that meet in the middle. The rail stands off the wall behind
    /// (0.47 m) on brackets. "Left" and "Right" hang from their outer ends, so scaling one in x gathers it.</summary>
    static void Net(Node3D r)
    {
        const float HW = 1.35f, Rail = 2.5f, Wall = 0.47f, Hem = 0.014f; const int N = 96, M = 6;
        Rod(r, V(-HW - 0.05f, Rail, 0), V(HW + 0.05f, Rail, 0), 0.013f, Steel);
        foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * (HW + 0.05f), Rail, 0), 0.021f, Steel); Rod(r, V(s * (HW + 0.02f), Rail, 0), V(s * (HW + 0.02f), Rail, Wall), 0.01f, Steel); Rod(r, V(s * (HW + 0.02f), Rail - 0.16f, Wall - 0.004f), V(s * (HW + 0.02f), Rail, 0.14f), 0.007f, Steel); RBox(r, V(s * (HW + 0.02f), Rail - 0.07f, Wall - 0.005f), V(0.06f, 0.26f, 0.01f), 0.003f, Steel); foreach (float y in new[] { 0.035f, -0.175f }) Ball(r, V(s * (HW + 0.02f), Rail + y, Wall - 0.011f), 0.008f, Dark, V(1, 1, 0.5f)); }
        var m = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.82f, 0.75f, 0.56f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.75f }; var th = C(0.6f, 0.63f, 0.55f, 1); var hem = C(0.5f, 0.53f, 0.46f, 1);
        foreach (int s in new[] { -1, 1 })
        {
            // outer end at the node, running in to a hand's breadth past the middle
            var n = Sub(r, s < 0 ? "Left" : "Right", V(s * HW, 0, s * 0.022f)); float w = HW + 0.05f;
            Vector3 At(float u, float v) => V(-s * u * w, Mathf.Lerp(Rail - 0.045f, Hem, v), (0.024f + 0.016f * v) * Mathf.Sin(u * 57 + s) + 0.012f * v * Mathf.Sin(u * 13 + s * 2));
            Vector3 Nm(float u, float v) { var a = At(u + 0.002f, v) - At(u - 0.002f, v); var q = V(a.Z, 0, -a.X).Normalized(); return q.Z > 0 ? -q : q; }
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); for (int j = 0; j < M; j++) for (int i = 0; i < N; i++) foreach (var (a, b) in s > 0 ? new[] { (i, j), (i + 1, j), (i, j + 1), (i + 1, j), (i + 1, j + 1), (i, j + 1) } : new[] { (i, j), (i, j + 1), (i + 1, j), (i + 1, j), (i, j + 1), (i + 1, j + 1) }) { float u = a / (float)N, v = b / (float)M; st.SetNormal(Nm(u, v)); st.AddVertex(At(u, v)); } Inst(st.Commit(), m, n);
            void Line(float v, float k, Material c) { var p = new List<Vector3>(); for (int i = 0; i <= N; i++) p.Add(At(i / (float)N, v)); Tube(n, p, _ => k, c, 120, 5); }
            for (int j = 1; j < 9; j++) Line(j / 9f, 0.0014f, th); Line(0.004f, 0.006f, hem); Line(0.998f, 0.008f, hem);   // (a taped top and a weighted hem)
            foreach (float u in new[] { 0f, 1f }) { var p = new List<Vector3>(); for (int j = 0; j <= 8; j++) p.Add(At(u, j / 8f)); Tube(n, p, _ => 0.004f, hem, 24, 6); }
            for (int i = 0; i <= 10; i++) { var p = At(i / 10f, 0); Torus(n, V(p.X, Rail - 0.012f, -s * 0.022f), 0.026f, 0.003f, Steel, V(0, 0, 90)); Rod(n, V(p.X, Rail - 0.036f, -s * 0.022f), V(p.X, p.Y, p.Z), 0.0025f, Steel); }
        }
    }
    static void Lever(Node3D r)
    {
        // Protocol 42-Charlie: a striped box, a glass cover (Cover opens), a red handle (Handle drops)
        RBox(r, V(0, 0, -0.05f), V(0.34f, 0.5f, 0.1f), 0.012f, C(0.6f, 0.48f, 0.08f, 0.8f)); for (int i = 0; i < 6; i++) Box(r, V(-0.125f + i * 0.05f, -0.215f, -0.102f), V(0.022f, 0.05f, 0.003f), Dark, V(0, 0, 24)); RBox(r, V(0, 0.02f, -0.103f), V(0.27f, 0.37f, 0.006f), 0.003f, C(0.3f, 0.31f, 0.3f, 0.7f)); Box(r, V(0, 0, -0.109f), V(0.03f, 0.24f, 0.006f), Dark); var h = Sub(r, "Handle", V(0, 0, -0.1f)); h.RotationDegrees = V(38, 0, 0); Rod(h, V(0, 0, 0), V(0, 0.0f, -0.15f), 0.011f, Steel); Cyl(h, V(0, 0, -0.19f), 0.021f, 0.1f, C(0.66f, 0.07f, 0.05f, 0.5f), V(90, 0, 0), 24); Ball(h, V(0, 0, -0.24f), 0.021f, C(0.66f, 0.07f, 0.05f, 0.5f)); Cyl(r, V(0, 0, -0.1f), 0.03f, 0.05f, Steel, V(0, 0, 90), 24);
        foreach (int s in new[] { -1, 1 }) Cyl(r, V(s * 0.1f, 0.19f, -0.113f), 0.013f, 0.014f, C(s < 0 ? 0.7f : 0.2f, s < 0 ? 0.1f : 0.5f, 0.1f, 0.4f, 0, 0.6f), V(90, 0, 0), 18); Tube(r, new[] { V(0.1f, 0.25f, -0.05f), V(0.1f, 0.5f, -0.04f), V(0.1f, 0.95f, -0.04f) }, _ => 0.016f, Steel, 10, 10);
    }
    static void Scope(Node3D r) { var w = White; RBox(r, V(0, 0.018f, 0.02f), V(0.15f, 0.036f, 0.2f), 0.01f, w); RBox(r, V(0, 0.16f, 0.09f), V(0.045f, 0.27f, 0.05f), 0.014f, w); RBox(r, V(0, 0.105f, -0.01f), V(0.12f, 0.012f, 0.12f), 0.003f, Dark); Cyl(r, V(0, 0.185f, -0.01f), 0.022f, 0.06f, Dark, null, 24); foreach (float a in new[] { -0.012f, 0.012f }) Cyl(r, V(a, 0.142f, -0.01f), 0.007f, 0.04f, Steel, V(0, 0, a * 900), 14); RBox(r, V(0, 0.255f, 0.02f), V(0.06f, 0.075f, 0.13f), 0.016f, w); foreach (int s in new[] { -1, 1 }) { Cyl(r, V(s * 0.03f, 0.31f, -0.055f), 0.014f, 0.1f, Dark, V(-48, 0, 0), 20); Cyl(r, V(s * 0.047f, 0.12f, 0.09f), 0.019f, 0.03f, Dark, V(0, 0, 90), 24); } Cyl(r, V(0, 0.047f, -0.01f), 0.024f, 0.022f, C(0.9f, 0.86f, 0.66f, 0.5f, 0, 0.8f), null, 22); Box(r, V(0.01f, 0.1125f, -0.012f), V(0.07f, 0.0015f, 0.024f), C(0.75f, 0.85f, 0.88f, 0.3f)); }
    static void Trap(Node3D r) { Rod(r, V(0, 0, 0), V(0, -0.2f, 0), 0.002f, Dark); Cyl(r, V(0, -0.225f, 0), 0.022f, 0.05f, C(0.55f, 0.12f, 0.08f, 0.8f), null, 20); var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); Vector3 P(int i, int s) { float t = i / 44f, a = t * 15; return V(Mathf.Cos(a) * 0.02f * s, -0.25f - t * 0.6f, Mathf.Sin(a) * 0.02f * s); } for (int i = 0; i < 44; i++) foreach (var (a, s) in new[] { (i, -1), (i, 1), (i + 1, -1), (i, 1), (i + 1, 1), (i + 1, -1) }) { st.SetNormal(V(-Mathf.Sin(a * 0.34f), 0, Mathf.Cos(a * 0.34f))); st.AddVertex(P(a, s)); } var m = (StandardMaterial3D)C(0.6f, 0.45f, 0.14f, 0.35f).Duplicate(); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; Inst(st.Commit(), m, r); var g = new Random(3); for (int i = 0; i < 16; i++) { var p = P(g.Next(44), g.Next(2) * 2 - 1); Ball(r, p, 0.0035f, Dark, V(1, 1.8f, 1)); } }

    // ---------------------------------------------------------------- 150

    /// <summary>A thing like a tongue-eating louse, a hand long: plates, fourteen legs, two dots for eyes. Walks toward -z.</summary>
    static void Louse(Node3D r)
    {
        var a = Shell; var b = ShellPale; for (int i = 0; i < 9; i++) { float t = i / 8f, w = 0.036f * Mathf.Sin(Mathf.Pi * (0.2f + 0.68f * t)) + 0.006f; Ball(r, V(0, 0.017f, -0.062f + i * 0.0165f), 1, i % 2 == 0 ? a : C(0.42f, 0.25f, 0.15f, 0.45f, 0.1f), V(w, 0.0155f, 0.0125f)); Torus(r, V(0, 0.0185f, -0.055f + i * 0.0165f), 0.5f, 0.05f, b, V(90, 0, 0)).Scale = V(w * 1.7f, 0.02f, 0.024f); } Ball(r, V(0, 0.016f, -0.076f), 1, a, V(0.019f, 0.013f, 0.014f)); foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * 0.0125f, 0.021f, -0.082f), 0.0032f, C(0.02f, 0.02f, 0.02f, 0.15f)); Tube(r, new[] { V(s * 0.007f, 0.017f, -0.087f), V(s * 0.017f, 0.021f, -0.1f), V(s * 0.027f, 0.012f, -0.107f) }, t => 0.0016f - 0.001f * t, b, 8, 6); for (int i = 0; i < 7; i++) { float z = -0.05f + i * 0.015f, w = 0.03f; Tube(r, new[] { V(s * w * 0.8f, 0.013f, z), V(s * (w + 0.014f), 0.017f, z - 0.004f), V(s * (w + 0.021f), 0.001f, z - 0.007f + i * 0.0014f) }, t => 0.0032f - 0.0021f * t, b, 8, 6); } Tube(r, new[] { V(s * 0.008f, 0.014f, 0.074f), V(s * 0.013f, 0.012f, 0.09f), V(s * 0.012f, 0.008f, 0.1f) }, t => 0.0048f - 0.003f * t, a, 6, 7); }
    }
    static void Flask(Node3D r, bool broken)
    {
        var g = Glass(0.22f, new Color(0.7f, 0.85f, 0.82f)); if (!broken) { Inst(Lathe(new[] { new Vector2(0.001f, 0.003f), new Vector2(0.066f, 0.003f), new Vector2(0.075f, 0.014f), new Vector2(0.062f, 0.07f), new Vector2(0.026f, 0.135f), new Vector2(0.022f, 0.15f), new Vector2(0.022f, 0.19f), new Vector2(0.028f, 0.195f) }, 40), g, r); Cyl(r, V(0, 0.2f, 0), 0.026f, 0.03f, C(0.16f, 0.16f, 0.16f, 0.8f), null, 22, 0.023f); Rod(r, V(0, 0.21f, 0), V(0, 0.245f, 0), 0.0045f, Steel); RBox(r, V(0, 0.248f, 0), V(0.03f, 0.008f, 0.01f), 0.003f, C(0.6f, 0.1f, 0.08f, 0.5f)); Cyl(r, V(0, 0.018f, 0), 0.064f, 0.024f, C(0.5f, 0.42f, 0.22f, 0.4f), null, 32); var l = Sub(r, "", V(0.006f, 0.03f, 0)); l.Scale = Vector3.One * 0.62f; l.RotationDegrees = V(0, 50, 0); Louse(l); }
        else { var rng = new Random(150); for (int i = 0; i < 13; i++) { float a = i * 0.9f, q = 0.02f + 0.13f * (float)rng.NextDouble(); var s = Inst(AnnexMeshX.Shard(0.012f + 0.014f * (float)rng.NextDouble(), 0.03f), g, r, V(Mathf.Cos(a) * q, 0.006f, Mathf.Sin(a) * q), V(90 * (i % 2), a * 50, 82)); s.Scale = V(1, 1, 0.2f); } Inst(Lathe(new[] { new Vector2(0.001f, 0.003f), new Vector2(0.066f, 0.003f), new Vector2(0.075f, 0.014f), new Vector2(0.071f, 0.03f) }, 40), g, r); Cyl(r, V(0.12f, 0.02f, 0.05f), 0.026f, 0.03f, C(0.16f, 0.16f, 0.16f, 0.8f), V(90, 20, 0), 22, 0.023f); Inst(AnnexMeshX.Puddle(0.17f, 150, 40, 0.006f), C(0.42f, 0.36f, 0.2f, 0.25f), r, V(0.02f, 0.002f, 0.02f)); }
    }
    static void OpTable(Node3D r)
    {
        var g = C(0.24f, 0.4f, 0.36f, 0.85f); RBox(r, V(0, 0.05f, 0), V(0.55f, 0.1f, 1.0f), 0.03f, White); RBox(r, V(0, 0.42f, 0), V(0.26f, 0.68f, 0.34f), 0.03f, Steel); for (int i = 0; i < 5; i++) RBox(r, V(0, 0.2f + i * 0.09f, 0), V(0.3f, 0.022f, 0.38f), 0.01f, C(0.12f, 0.12f, 0.12f, 0.9f)); RBox(r, V(0, 0.79f, 0), V(0.56f, 0.05f, 1.9f), 0.01f, Steel); foreach (var (z, l) in new[] { (-0.62f, 0.62f), (0.05f, 0.68f), (0.67f, 0.5f) }) RBox(r, V(0, 0.85f, z), V(0.54f, 0.08f, l), 0.03f, g); RBox(r, V(0, 0.91f, 0.78f), V(0.3f, 0.07f, 0.24f), 0.03f, g); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.31f, 0.79f, -0.1f), V(0.022f, 0.03f, 1.4f), 0.006f, Steel); RBox(r, V(s * 0.44f, 0.84f, 0.2f), V(0.13f, 0.05f, 0.46f), 0.02f, g, V(0, s * 10, 0)); foreach (float z in new[] { -0.4f, 0.32f }) RBox(r, V(s * 0.24f, 0.897f, z), V(0.12f, 0.012f, 0.06f), 0.005f, C(0.32f, 0.23f, 0.14f, 0.9f)); } var sh = AnnexKit.Mat("cloth.jpg", new Color(0.62f, 0.9f, 0.84f)); RBox(r, V(0, 0.9f, -0.55f), V(0.6f, 0.016f, 0.66f), 0.007f, sh); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.302f, 0.8f, -0.55f), V(0.012f, 0.2f, 0.64f), 0.005f, sh);
    }
    static void OpLamp(Node3D r)
    {
        Cyl(r, V(0, -0.02f, 0), 0.1f, 0.04f, White, null, 32); Rod(r, V(0, -0.03f, 0), V(0, -0.5f, 0), 0.025f, White); Tube(r, new[] { V(0, -0.5f, 0), V(0.35f, -0.56f, 0), V(0.55f, -0.72f, 0) }, _ => 0.022f, White, 14, 12); var h = Sub(r, "", V(0.55f, -0.8f, 0)); h.RotationDegrees = V(0, 0, -8); Inst(Lathe(new[] { new Vector2(0.03f, 0.08f), new Vector2(0.2f, 0.05f), new Vector2(0.34f, -0.02f), new Vector2(0.35f, -0.05f), new Vector2(0.33f, -0.045f), new Vector2(0.001f, -0.02f) }, 44), White, h); for (int i = 0; i < 7; i++) { float a = i * Mathf.Tau / 6; var p = i == 6 ? V(0, -0.035f, 0) : V(Mathf.Cos(a) * 0.21f, -0.042f, Mathf.Sin(a) * 0.21f); Cyl(h, p, 0.07f, 0.02f, Steel, null, 26); Cyl(h, p + V(0, -0.012f, 0), 0.058f, 0.006f, C(1, 0.97f, 0.88f, 0.3f, 0, 1.4f), null, 26); } Rod(h, V(0, -0.05f, 0), V(0, -0.16f, 0), 0.016f, Dark);
    }
    static void Incin(Node3D r)
    {
        // a cast furnace with a round door (Door swings), a flue, a gas dial
        var m = Metal(0.55f); RBox(r, V(0, 0.75f, 0), V(1.1f, 1.4f, 0.9f), 0.03f, m); RBox(r, V(0, 0.04f, 0), V(1.0f, 0.08f, 0.8f), 0.01f, Dark); RBox(r, V(0, 1.48f, 0), V(1.18f, 0.07f, 0.98f), 0.02f, Dark); Cyl(r, V(0.1f, 2.2f, 0.12f), 0.15f, 1.4f, m, null, 32); foreach (float y in new[] { 1.55f, 2.3f }) Torus(r, V(0.1f, y, 0.12f), 0.152f, 0.012f, Dark); Cyl(r, V(-0.1f, 0.85f, -0.455f), 0.31f, 0.03f, Dark, V(90, 0, 0), 48); var fire = Cyl(r, V(-0.1f, 0.85f, -0.473f), 0.25f, 0.006f, C(1f, 0.36f, 0.07f, 0.8f, 0, 1.8f), V(90, 0, 0), 40); fire.Name = "Fire"; var d = Sub(r, "Door", V(-0.4f, 0.85f, -0.49f)); Cyl(d, V(0.3f, 0, 0), 0.29f, 0.045f, m, V(90, 0, 0), 48); Torus(d, V(0.3f, 0, -0.022f), 0.24f, 0.012f, Dark, V(90, 0, 0)); RBox(d, V(0.3f, 0.0f, -0.04f), V(0.52f, 0.05f, 0.03f), 0.008f, Dark); Rod(d, V(0.56f, 0, -0.05f), V(0.56f, 0.12f, -0.09f), 0.014f, Steel); for (int i = -1; i <= 1; i++) RBox(d, V(0.3f, -0.13f + i * 0.03f, -0.026f), V(0.18f, 0.011f, 0.01f), 0.003f, C(0.7f, 0.22f, 0.05f, 0.9f, 0, 0.7f)); foreach (float y in new[] { -0.09f, 0.09f }) Cyl(d, V(0, y, 0), 0.018f, 0.07f, Steel, null, 16);
        RBox(r, V(0.4f, 1.12f, -0.46f), V(0.2f, 0.28f, 0.03f), 0.008f, C(0.3f, 0.32f, 0.3f, 0.8f)); Cyl(r, V(0.4f, 1.18f, -0.478f), 0.05f, 0.01f, Paper, V(90, 0, 0), 30); Torus(r, V(0.4f, 1.18f, -0.482f), 0.05f, 0.006f, Steel, V(90, 0, 0)); Rod(r, V(0.4f, 1.18f, -0.486f), V(0.43f, 1.205f, -0.486f), 0.0024f, C(0.6f, 0.08f, 0.06f, 0.5f)); Cyl(r, V(0.4f, 1.05f, -0.482f), 0.022f, 0.022f, C(0.65f, 0.09f, 0.07f, 0.5f), V(90, 0, 0), 22); foreach (int s in new[] { -1, 1 }) foreach (float y in new[] { 0.16f, 1.36f }) BoltZ(r, V(s * 0.5f, y, -0.456f), 0.018f, Dark);
    }
    static void Cot(Node3D r) { RBox(r, V(0, 0.34f, 0), V(0.82f, 0.06f, 1.95f), 0.01f, Metal()); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 0.36f, 0.16f, t * 0.9f), V(0.05f, 0.32f, 0.05f), 0.006f, Steel); RBox(r, V(0, 0.43f, 0), V(0.78f, 0.13f, 1.9f), 0.045f, AnnexKit.Mat("cloth.jpg", new Color(0.85f, 0.9f, 0.9f))); RBox(r, V(0, 0.53f, 0.74f), V(0.52f, 0.1f, 0.32f), 0.045f, AnnexKit.Mat("cloth.jpg", new Color(1.2f, 1.2f, 1.16f))); RBox(r, V(0, 0.503f, -0.32f), V(0.84f, 0.03f, 1.22f), 0.012f, AnnexKit.Mat("cloth.jpg", new Color(0.35f, 0.48f, 0.6f))); }
    static void Deck(Node3D r) { RBox(r, V(0, 0.05f, 0), V(0.4f, 0.1f, 0.3f), 0.012f, C(0.24f, 0.25f, 0.25f, 0.8f)); Box(r, V(0, 0.102f, 0.01f), V(0.36f, 0.006f, 0.24f), Steel); foreach (int s in new[] { -1, 1 }) { var p = Sub(r, s < 0 ? "ReelL" : "ReelR", V(s * 0.095f, 0.114f, 0.05f)); Cyl(p, V(0, 0, 0), 0.078f, 0.004f, C(0.6f, 0.61f, 0.6f, 0.4f, 0.3f), null, 40); Cyl(p, V(0, 0.007f, 0), 0.05f, 0.009f, C(0.24f, 0.13f, 0.08f, 0.5f), null, 36); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3; Box(p, V(Mathf.Cos(a) * 0.055f, 0.0125f, Mathf.Sin(a) * 0.055f), V(0.045f, 0.003f, 0.016f), Steel, V(0, -a * 57.3f, 0)); } Cyl(p, V(0, 0.012f, 0), 0.012f, 0.016f, Dark, null, 14); } for (int i = 0; i < 5; i++) RBox(r, V(-0.1f + i * 0.05f, 0.112f, -0.115f), V(0.036f, 0.016f, 0.03f), 0.004f, i == 4 ? C(0.6f, 0.1f, 0.08f, 0.5f) : White); RBox(r, V(0, 0.115f, -0.055f), V(0.07f, 0.024f, 0.03f), 0.005f, Dark); }
    static void Trolley(Node3D r) { foreach (float y in new[] { 0.25f, 0.82f }) { RBox(r, V(0, y, 0), V(0.75f, 0.02f, 0.45f), 0.006f, Steel); foreach (int s in new[] { -1, 1 }) RBox(r, V(0, y + 0.02f, s * 0.22f), V(0.75f, 0.03f, 0.008f), 0.003f, Steel); } foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) { Rod(r, V(s * 0.35f, 0.08f, t * 0.2f), V(s * 0.35f, 0.92f, t * 0.2f), 0.011f, Steel); Cyl(r, V(s * 0.35f, 0.04f, t * 0.2f), 0.038f, 0.022f, Dark, V(0, 0, 90), 22); } RBox(r, V(-0.05f, 0.838f, 0), V(0.5f, 0.012f, 0.32f), 0.005f, AnnexKit.Mat("cloth.jpg", new Color(0.62f, 0.9f, 0.84f))); for (int i = 0; i < 6; i++) { Rod(r, V(-0.24f + i * 0.07f, 0.85f, -0.1f), V(-0.235f + i * 0.07f, 0.85f, 0.08f - i % 3 * 0.02f), 0.0035f, Steel); } Inst(Lathe(new[] { new Vector2(0.001f, 0.845f), new Vector2(0.05f, 0.845f), new Vector2(0.075f, 0.885f), new Vector2(0.07f, 0.885f), new Vector2(0.046f, 0.852f), new Vector2(0.001f, 0.851f) }, 32), Steel, r, V(0.27f, 0, 0.05f)); }

    // ---------------------------------------------------------------- 153

    /// <summary>A floor drain, as they all are: a steel ring, a grate, a dark hole. Flush with the floor.</summary>
    static void Drain(Node3D r) { Cyl(r, V(0, 0.005f, 0), 0.15f, 0.01f, C(0.42f, 0.43f, 0.42f, 0.6f, 0.2f), null, 44); Cyl(r, V(0, 0.0115f, 0), 0.128f, 0.003f, C(0.015f, 0.015f, 0.015f, 1), null, 40); for (int i = -4; i <= 4; i++) { float x = i * 0.027f, l = 2 * Mathf.Sqrt(0.0162f - x * x); RBox(r, V(x, 0.0165f, 0), V(0.011f, 0.007f, l), 0.002f, C(0.36f, 0.37f, 0.36f, 0.6f, 0.2f)); } RBox(r, V(0, 0.0165f, 0), V(0.25f, 0.0072f, 0.012f), 0.002f, C(0.36f, 0.37f, 0.36f, 0.6f, 0.2f)); }
    /// <summary>The same, very nearly. Lid is what it wants you to see, True what's there: a ring of muscle and teeth (night vision, UV).</summary>
    static void Maw(Node3D r)
    {
        var l = Sub(r, "Lid", V(0, 0, 0)); var wet = C(0.3f, 0.28f, 0.27f, 0.22f, 0.15f); Cyl(l, V(0, 0.006f, 0), 0.158f, 0.012f, wet, null, 44); Cyl(l, V(0, 0.0125f, 0), 0.134f, 0.003f, C(0.02f, 0.008f, 0.008f, 0.3f), null, 40); for (int i = -4; i <= 4; i++) { float x = i * 0.028f, h = 0.5f * 2 * Mathf.Sqrt(Mathf.Max(0.001f, 0.0174f - x * x)); Tube(l, new[] { V(x, 0.0165f, -h), V(x + 0.003f * Mathf.Sin(i * 3), 0.0185f, 0), V(x, 0.0165f, h) }, _ => 0.0056f, wet, 12, 8); } Tube(l, new[] { V(-0.13f, 0.0165f, 0), V(0, 0.0185f, 0.002f), V(0.13f, 0.0165f, 0) }, _ => 0.0056f, wet, 12, 8);
        var t = Sub(r, "True", V(0, 0, 0)); t.Visible = false; var f = C(0.5f, 0.2f, 0.2f, 0.35f); var fl = Sub(t, "Flesh", V(0, 0, 0)); var th = Sub(t, "Teeth", V(0, 0, 0)); Torus(fl, V(0, 0.02f, 0), 0.15f, 0.034f, f); Cyl(fl, V(0, 0.014f, 0), 0.125f, 0.004f, C(0.1f, 0.01f, 0.02f, 0.3f), null, 36); foreach (var (q, n, h) in new[] { (0.122f, 22, 0.055f), (0.09f, 16, 0.045f), (0.058f, 10, 0.036f) }) for (int i = 0; i < n; i++) { float a = i * Mathf.Tau / n + q * 30; Tube(th, new[] { V(Mathf.Cos(a) * q, 0.016f, Mathf.Sin(a) * q), V(Mathf.Cos(a) * q * 0.93f, 0.016f + h * 0.6f, Mathf.Sin(a) * q * 0.93f), V(Mathf.Cos(a) * q * 0.7f, 0.016f + h, Mathf.Sin(a) * q * 0.7f) }, k => 0.0062f * (1 - 0.88f * k), C(0.8f, 0.74f, 0.58f, 0.4f), 8, 7); }
    }
    /// <summary>One of them, whole: a straight ringed tube with its teeth at z 0 and its tail at z 3.4, bent along its way by worm153.gdshader.</summary>
    static void Worm(Node3D r) { var m = Inst(WormMesh(), new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/worm153.gdshader") }, r, Vector3.Zero); m.Name = "Body"; m.CustomAabb = new Aabb(new Vector3(-4.9f, 0, 6.9f), new Vector3(9.8f, 3.1f, 7.7f)); }
    static ArrayMesh? _wormMesh;
    static ArrayMesh WormMesh()
    {
        if (_wormMesh != null) return _wormMesh; const float L = 3.4f; const int Ns = 204, Nr = 20; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var skin = new Color(0.5f, 0.42f, 0.36f); var ring = new Color(0.36f, 0.28f, 0.24f);
        float Rad(float t) => 0.105f * Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Clamp(0.17f + 0.81f * t, 0, 1)), 0.45f); int n = 0; void P(Vector3 p, Vector3 nn, Color c) { st.SetColor(c); st.SetNormal(nn); st.AddVertex(p); n++; }
        for (int i = 0; i <= Ns; i++) { float z = L * i / Ns, k = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(z / 0.085f * Mathf.Tau), 5), q = Rad(z / L) * (1 + 0.055f * k), sl = (Rad(Mathf.Min(1, z / L + 0.01f)) - Rad(Mathf.Max(0, z / L - 0.01f))) / (0.02f * L); for (int j = 0; j <= Nr; j++) { float a = j * Mathf.Tau / Nr; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); P(d * q + new Vector3(0, 0, z), (d - new Vector3(0, 0, sl)).Normalized(), skin.Lerp(ring, k).Lerp(new Color(0.62f, 0.52f, 0.46f), Mathf.Max(0, -d.Y) * 0.35f)); } }
        for (int i = 0; i < Ns; i++) for (int j = 0; j < Nr; j++) { int a = i * (Nr + 1) + j, b = a + Nr + 1; foreach (int x in new[] { a, b, a + 1, a + 1, b, b + 1 }) st.AddIndex(x); }
        // the mouth: dark, with a ring of teeth
        float m0 = Rad(0); int c0 = n; P(new Vector3(0, 0, 0.03f), Vector3.Forward, new Color(0.06f, 0.01f, 0.015f)); for (int j = 0; j <= Nr; j++) { float a = j * Mathf.Tau / Nr; P(new Vector3(Mathf.Cos(a) * m0, Mathf.Sin(a) * m0, 0), Vector3.Forward, new Color(0.2f, 0.05f, 0.05f)); } for (int j = 0; j < Nr; j++) { st.AddIndex(c0); st.AddIndex(c0 + 1 + j); st.AddIndex(c0 + 2 + j); }
        for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var e = new Vector3(-d.Y, d.X, 0); var tip = d * m0 * 0.45f + new Vector3(0, 0, -0.055f); var bs = new[] { d * m0 * 0.98f, d * m0 * 0.78f + e * 0.01f, d * m0 * 0.78f - e * 0.01f }; for (int k = 0; k < 3; k++) { int v = n; foreach (var p in new[] { bs[k], bs[(k + 1) % 3], tip }) P(p, k == 1 ? -d : (d + e * (k == 0 ? 1 : -1)).Normalized(), new Color(0.78f, 0.72f, 0.56f)); foreach (int x in new[] { 0, 1, 2, 0, 2, 1 }) st.AddIndex(v + x); } }
        return _wormMesh = st.Commit();
    }
    /// <summary>Where the wrong pipe opens into the tank: a flared mouth on a bolted flange, its grille bent outwards. Out of the wall along -z.</summary>
    static void Inlet(Node3D r)
    {
        var pp = Metal(0.5f); var rust = C(0.34f, 0.2f, 0.12f, 0.85f); Cyl(r, V(0, 0, -0.012f), 0.29f, 0.024f, pp, V(90, 0, 0), 40); for (int i = 0; i < 10; i++) { float a = i * Mathf.Tau / 10 + 0.2f; Cyl(r, V(Mathf.Cos(a) * 0.255f, Mathf.Sin(a) * 0.255f, -0.03f), 0.014f, 0.018f, Steel, V(90, 0, 0), 6); }
        Cyl(r, V(0, 0, -0.026f), 0.142f, 0.005f, C(0.004f, 0.005f, 0.004f, 1), V(90, 0, 0), 36); for (int i = 0; i < 6; i++) Torus(r, V(0, 0, -0.03f - i * 0.024f), 0.152f + 0.0022f * i * i, 0.018f, i == 5 ? C(0.6f, 0.48f, 0.08f, 0.8f) : rust, V(90, 0, 0));
        for (int i = 0; i < 6; i++) { float a = Mathf.DegToRad(30 + i * 60 + (i % 2) * 9); var d = V(Mathf.Cos(a), Mathf.Sin(a), 0); float o = 0.05f + 0.03f * (i * 5 % 3); Tube(r, new[] { d * 0.2f + V(0, 0, -0.15f), d * 0.185f + V(0, 0, -0.185f), d * (0.2f + o) + V(0, 0, -0.24f - o), d * (0.24f + o * 1.6f) + V(0, 0, -0.26f - o * 0.6f) }, _ => 0.008f, rust, 14, 8); }
    }
    static void Uv(Node3D r) { RBox(r, V(0, 0, -0.03f), V(1.2f, 0.12f, 0.06f), 0.01f, C(0.22f, 0.22f, 0.24f, 0.7f)); foreach (float y in new[] { -0.03f, 0.03f }) { Cyl(r, V(0, y, -0.08f), 0.015f, 1.08f, C(0.32f, 0.16f, 0.85f, 0.4f, 0, 1.7f), V(0, 0, 90), 16); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.555f, y, -0.075f), V(0.03f, 0.04f, 0.05f), 0.006f, White); } }
    static void Valve(Node3D r)
    {
        // the wrong pipe: out of the tank, through a hand wheel (Wheel turns), into the wall
        var rd = C(0.56f, 0.13f, 0.09f, 0.6f); var pp = Metal(0.62f); Tube(r, new[] { V(0, 0.9f, 0.6f), V(0, 0.9f, 0.1f), V(0, 0.9f, -0.35f) }, _ => 0.085f, pp, 8, 26); foreach (float z in new[] { 0.42f, 0.12f, -0.12f, -0.3f }) { Cyl(r, V(0, 0.9f, z), 0.125f, 0.03f, pp, V(90, 0, 0), 32); for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; Cyl(r, V(Mathf.Cos(a) * 0.106f, 0.9f + Mathf.Sin(a) * 0.106f, z - 0.02f), 0.01f, 0.014f, Steel, V(90, 0, 0), 6); } } Ball(r, V(0, 0.9f, 0), 0.125f, pp); Cyl(r, V(0, 1.05f, 0), 0.05f, 0.12f, pp, null, 24); Rod(r, V(0, 1.08f, 0), V(0, 1.22f, 0), 0.014f, Steel); var w = Sub(r, "Wheel", V(0, 1.2f, 0)); Torus(w, V(0, 0, 0), 0.15f, 0.014f, rd); for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5; Rod(w, V(0, 0, 0), V(Mathf.Cos(a) * 0.148f, 0, Mathf.Sin(a) * 0.148f), 0.009f, rd); } Cyl(w, V(0, 0, 0), 0.03f, 0.03f, rd, null, 20);
    }
    static void Gauges(Node3D r) { RBox(r, V(0, 0, -0.04f), V(0.8f, 0.42f, 0.08f), 0.01f, C(0.32f, 0.36f, 0.35f, 0.8f)); for (int i = 0; i < 3; i++) { float x = -0.25f + i * 0.25f; Cyl(r, V(x, 0.05f, -0.086f), 0.09f, 0.014f, Paper, V(90, 0, 0), 40); Torus(r, V(x, 0.05f, -0.092f), 0.09f, 0.01f, Steel, V(90, 0, 0)); for (int k = 0; k < 11; k++) { float a = Mathf.DegToRad(-130 + k * 26); Box(r, V(x + Mathf.Sin(a) * 0.07f, 0.05f + Mathf.Cos(a) * 0.07f, -0.094f), V(0.003f, 0.014f, 0.001f), k > 8 ? C(0.6f, 0.1f, 0.08f, 0.8f) : Dark, V(0, 0, -a * 57.3f)); } float n = Mathf.DegToRad(new[] { 40f, -30f, 74f }[i]); Rod(r, V(x, 0.05f, -0.097f), V(x + Mathf.Sin(n) * 0.06f, 0.05f + Mathf.Cos(n) * 0.06f, -0.097f), 0.0025f, C(0.6f, 0.1f, 0.08f, 0.6f)); Cyl(r, V(x, 0.05f, -0.097f), 0.008f, 0.008f, Dark, V(90, 0, 0), 14); RBox(r, V(x, -0.13f, -0.083f), V(0.17f, 0.045f, 0.006f), 0.002f, Paper); Lines(r, V(x, -0.13f, -0.0875f), 0.12f, 1, 0.02f, Dark, i + 4, 0.006f); } }

    // ---------------------------------------------------------------- 155

    static void Cray(Node3D r)
    {
        // a CS6400: a tall slab in two greys with a sloped blue-green stripe, and what Prometheus did to it: conduits, coils, something round in the middle
        var a = C(0.2f, 0.21f, 0.23f, 0.7f); var b = C(0.42f, 0.42f, 0.44f, 0.7f); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.68f, 1.0f, 0), V(0.78f, 1.96f, 0.95f), 0.025f, a); RBox(r, V(s * 0.68f, 1.0f, -0.482f), V(0.7f, 1.86f, 0.014f), 0.006f, b); for (int i = 0; i < 26; i++) RBox(r, V(s * 0.68f, 0.2f + i * 0.026f, -0.493f), V(0.6f, 0.009f, 0.01f), 0.003f, a); RBox(r, V(s * 0.68f, 1.16f, -0.493f), V(0.7f, 0.12f, 0.01f), 0.003f, C(0.05f, 0.3f, 0.33f, 0.5f), V(0, 0, s * 4)); for (int i = 0; i < 6; i++) for (int j = 0; j < 4; j++) { var l = RBox(r, V(s * 0.68f - 0.22f + i * 0.088f, 1.42f + j * 0.09f, -0.492f), V(0.066f, 0.05f, 0.008f), 0.003f, (i * 7 + j * 5) % 4 == 0 ? C(0.75f, 0.42f, 0.08f, 0.4f, 0, 1.0f) : (i + j) % 3 == 0 ? C(0.12f, 0.6f, 0.3f, 0.4f, 0, 0.9f) : Dark); } }
        Box(r, V(0, 1.0f, 0.12f), V(0.58f, 1.9f, 0.6f), Dark); Torus(r, V(0, 1.15f, -0.24f), 0.21f, 0.035f, C(0.52f, 0.38f, 0.16f, 0.45f, 0.35f), V(90, 0, 0)); for (int i = 0; i < 20; i++) { float t = i * Mathf.Tau / 20; Torus(r, V(Mathf.Cos(t) * 0.21f, 1.15f + Mathf.Sin(t) * 0.21f, -0.24f), 0.043f, 0.006f, C(0.55f, 0.24f, 0.1f, 0.4f, 0.35f), V(0, 0, t * 57.3f)); } var core = Ball(r, V(0, 1.15f, -0.24f), 0.1f, C(0.4f, 0.62f, 0.85f, 0.2f, 0, 1.2f)); core.Name = "Core"; foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) Tube(r, new[] { V(s * 0.3f, 0.35f + i * 0.09f, -0.3f), V(s * 0.12f, 0.45f + i * 0.08f, -0.42f), V(s * 0.06f, 0.72f + i * 0.04f, -0.34f), V(s * 0.1f, 0.95f, -0.25f) }, _ => 0.014f, i % 2 == 0 ? Dark : C(0.5f, 0.12f, 0.08f, 0.6f), 22, 8); RBox(r, V(0, 1.99f, 0), V(2.2f, 0.04f, 1.0f), 0.01f, Dark); for (int i = 0; i < 5; i++) Tube(r, new[] { V(-0.8f + i * 0.4f, 2.0f, 0.3f), V(-0.8f + i * 0.4f, 2.3f, 0.33f), V(-0.7f + i * 0.35f, 2.75f, 0.4f) }, _ => 0.022f, Dark, 12, 9);
    }
    /// <summary>A tape drive of the Cray's age: two reels behind glass, a loop of tape, a row of keys; its back to +z.</summary>
    static void Tape155(Node3D r)
    {
        var b = C(0.5f, 0.52f, 0.54f, 0.8f); var k = C(0.09f, 0.1f, 0.11f, 0.7f); var tl = C(0.1f, 0.33f, 0.36f, 0.7f); RBox(r, V(0, 0.93f, 0), V(0.76f, 1.8f, 0.62f), 0.015f, b); Box(r, V(0, 0.02f, 0.01f), V(0.7f, 0.04f, 0.56f), k); RBox(r, V(0, 1.24f, -0.312f), V(0.66f, 0.96f, 0.02f), 0.008f, k); RBox(r, V(0, 1.775f, -0.314f), V(0.7f, 0.06f, 0.018f), 0.005f, tl);
        foreach (int s in new[] { -1, 1 }) { var c = V(s * 0.165f, 1.5f, -0.33f); Cyl(r, c, 0.145f, 0.012f, C(0.2f, 0.15f, 0.12f, 0.6f), V(90, 0, 0), 44); Torus(r, c + V(0, 0, -0.008f), 0.147f, 0.005f, White); var rl = Sub(r, s < 0 ? "ReelL" : "ReelR", c); Cyl(rl, V(0, 0, -0.01f), 0.045f, 0.012f, White, V(90, 0, 0), 30); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + s; RBox(rl, V(Mathf.Cos(a) * 0.095f, Mathf.Sin(a) * 0.095f, -0.0095f), V(0.1f, 0.016f, 0.007f), 0.002f, White, V(0, 0, Mathf.RadToDeg(a))); } RBox(r, V(s * 0.21f, 1.02f, -0.3265f), V(0.1f, 0.44f, 0.01f), 0.004f, C(0.24f, 0.26f, 0.28f, 0.7f)); Cyl(r, V(s * 0.05f, 1.27f, -0.332f), 0.016f, 0.03f, Steel, V(90, 0, 0), 20); }
        RBox(r, V(0, 1.12f, -0.334f), V(0.09f, 0.1f, 0.034f), 0.006f, Steel); for (int i = 0; i < 6; i++) RBox(r, V(-0.2f + i * 0.08f, 0.69f, -0.316f), V(0.055f, 0.035f, 0.014f), 0.003f, i == 1 ? C(0.2f, 0.7f, 0.3f, 0.5f, 0, 0.7f) : i == 4 ? C(0.75f, 0.4f, 0.1f, 0.5f, 0, 0.6f) : White); for (int i = 0; i < 9; i++) RBox(r, V(0, 0.2f + i * 0.045f, -0.312f), V(0.6f, 0.012f, 0.01f), 0.003f, k);
    }
    /// <summary>SCP-155's line printer, on its stand: fanfold up from a box between the legs, a smoked lid over the hammers. "Paper" comes up out
    /// of the slot (0.3 m of it, down is hidden in the body), "Head" runs along behind the lid, "Busy" is its lamp. A flat tray in front.</summary>
    static void Printer155(Node3D r)
    {
        var b = C(0.55f, 0.54f, 0.49f, 0.8f); var d = C(0.2f, 0.21f, 0.22f, 0.7f); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.3f, 0.36f, 0), V(0.03f, 0.68f, 0.44f), 0.006f, d); RBox(r, V(s * 0.3f, 0.018f, 0), V(0.05f, 0.036f, 0.52f), 0.008f, d); } RBox(r, V(0, 0.7f, 0), V(0.66f, 0.03f, 0.5f), 0.008f, d); RBox(r, V(0, 0.16f, 0.02f), V(0.57f, 0.02f, 0.4f), 0.004f, d);
        RBox(r, V(0, 0.275f, 0.02f), V(0.42f, 0.2f, 0.3f), 0.006f, C(0.46f, 0.35f, 0.22f, 0.95f)); for (int i = 0; i < 9; i++) Box(r, V(0.0015f * (i % 3 - 1), 0.3785f + i * 0.0045f, 0.02f + 0.002f * (i % 2)), V(0.36f, 0.0036f, 0.24f), Paper); Tube(r, new[] { V(0, 0.42f, 0.13f), V(0, 0.52f, 0.22f), V(0, 0.7f, 0.275f), V(0, 0.84f, 0.255f) }, _ => 0.0022f, Paper, 16, 6).Scale = V(80, 1, 1);
        // the body: a low case with a raised back, the slot between them
        RBox(r, V(0, 0.79f, 0), V(0.6f, 0.15f, 0.48f), 0.014f, b); RBox(r, V(0, 0.91f, 0.13f), V(0.6f, 0.13f, 0.2f), 0.014f, b); RBox(r, V(0, 0.905f, -0.06f), V(0.6f, 0.08f, 0.1f), 0.01f, b); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.275f, 0.91f, 0.01f), V(0.05f, 0.11f, 0.08f), 0.008f, b); Box(r, V(0, 0.867f, 0.01f), V(0.5f, 0.004f, 0.045f), Dark); Inst(new BoxMesh { Size = V(0.48f, 0.004f, 0.09f) }, new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.1f, 0.11f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f }, r, V(0, 0.958f, -0.035f), V(-12, 0, 0));
        for (int i = 0; i < 11; i++) RBox(r, V(-0.2f + i * 0.04f, 0.93f, 0.2315f), V(0.024f, 0.06f, 0.006f), 0.002f, d); Cyl(r, V(0.318f, 0.9f, 0.01f), 0.024f, 0.034f, d, V(0, 0, 90), 24); for (int i = 0; i < 10; i++) { float a = i * Mathf.Tau / 10; Cyl(r, V(0.318f, 0.9f + Mathf.Cos(a) * 0.024f, 0.01f + Mathf.Sin(a) * 0.024f), 0.003f, 0.032f, d, V(0, 0, 90), 6); }
        // its panel and a tray
        RBox(r, V(0, 0.795f, -0.2425f), V(0.54f, 0.085f, 0.008f), 0.003f, d); for (int i = 0; i < 4; i++) RBox(r, V(0.05f + i * 0.045f, 0.79f, -0.249f), V(0.032f, 0.02f, 0.01f), 0.003f, i == 0 ? C(0.15f, 0.42f, 0.25f, 0.6f) : i == 3 ? C(0.5f, 0.12f, 0.08f, 0.6f) : White); RBox(r, V(-0.17f, 0.795f, -0.2475f), V(0.13f, 0.03f, 0.004f), 0.001f, Paper); Lines(r, V(-0.17f, 0.795f, -0.2502f), 0.1f, 2, 0.011f, Dark, 9, 0.004f); Ball(r, V(0.23f, 0.818f, -0.248f), 0.005f, C(0.15f, 0.65f, 0.25f, 0.4f, 0, 0.9f)); var bz = Ball(r, V(0.05f, 0.818f, -0.248f), 0.005f, C(0.9f, 0.5f, 0.1f, 0.4f, 0, 1.6f)); bz.Name = "Busy"; bz.Visible = false;
        RBox(r, V(0, 0.873f, -0.19f), V(0.36f, 0.008f, 0.15f), 0.003f, d); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.182f, 0.883f, -0.19f), V(0.006f, 0.032f, 0.15f), 0.002f, d); RBox(r, V(0, 0.883f, -0.266f), V(0.36f, 0.032f, 0.006f), 0.002f, d);
        var h = Sub(r, "Head", V(-0.19f, 0.9f, 0.0f)); RBox(h, V(0, 0, 0), V(0.05f, 0.03f, 0.03f), 0.004f, Dark);
        var p = Sub(r, "Paper", V(0, 0.6f, 0.014f)); var q = Sub(p, "", V(0, 0.15f, 0)); Box(q, V(0, 0, 0), V(0.36f, 0.3f, 0.0014f), Paper); for (int i = 0; i < 5; i++) Box(q, V(0, -0.12f + i * 0.06f, -0.0022f), V(0.32f, 0.026f, 0.0024f), C(0.66f, 0.78f, 0.68f, 0.95f)); Lines(q, V(-0.01f, 0.128f, -0.0044f), 0.28f, 19, 0.0138f, Dark, 155, 0.0036f); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 12; i++) Cyl(q, V(s * 0.17f, -0.137f + i * 0.025f, 0), 0.003f, 0.0022f, Dark, V(90, 0, 0), 8);
    }
    static void Rtg(Node3D r) { var g = C(0.56f, 0.55f, 0.5f, 0.7f, 0.1f); Cyl(r, V(0, 0.62f, 0), 0.2f, 1.05f, g, null, 36); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; RBox(r, V(Mathf.Cos(a) * 0.29f, 0.62f, Mathf.Sin(a) * 0.29f), V(0.2f, 0.95f, 0.012f), 0.004f, g, V(0, -a * 57.3f, 0)); } Cyl(r, V(0, 0.06f, 0), 0.36f, 0.12f, Dark, null, 36); Ball(r, V(0, 1.14f, 0), 0.2f, g, V(1, 0.4f, 1)); Cyl(r, V(0, 1.24f, 0), 0.06f, 0.06f, Dark, null, 22); Tube(r, new[] { V(0, 1.26f, 0), V(0.05f, 1.45f, 0), V(0.4f, 1.45f, 0), V(0.62f, 1.3f, 0) }, _ => 0.026f, Dark, 22, 10); }
    static void Job(Node3D r)
    {
        // the job terminal: a sloped desk with a screen, a keyboard and a tape slot (Tape)
        var b = C(0.36f, 0.37f, 0.37f, 0.75f); RBox(r, V(0, 0.38f, 0.06f), V(1.3f, 0.76f, 0.6f), 0.012f, b); RBox(r, V(0, 0.79f, -0.04f), V(1.36f, 0.05f, 0.8f), 0.012f, C(0.24f, 0.25f, 0.25f, 0.7f)); RBox(r, V(-0.26f, 1.1f, 0.14f), V(0.62f, 0.54f, 0.4f), 0.03f, b); RBox(r, V(-0.26f, 1.11f, -0.066f), V(0.54f, 0.44f, 0.02f), 0.02f, Dark); Inst(AnnexModels18.Tubeface(0.46f, 0.36f, 0.018f), C(0.02f, 0.05f, 0.035f, 0.3f), r, V(-0.26f, 1.115f, -0.0775f)); RBox(r, V(-0.26f, 0.827f, -0.24f), V(0.5f, 0.024f, 0.18f), 0.006f, b, V(-4, 0, 0)); for (int j = 0; j < 5; j++) for (int i = 0; i < 14; i++) RBox(r, V(-0.475f + i * 0.033f, 0.843f + j * 0.0022f, -0.305f + j * 0.032f), V(0.026f, 0.01f, 0.026f), 0.003f, (i * 3 + j) % 13 == 0 ? C(0.55f, 0.3f, 0.12f, 0.7f) : Paper, V(-4, 0, 0)); RBox(r, V(0.36f, 0.98f, 0.14f), V(0.44f, 0.32f, 0.36f), 0.014f, b); RBox(r, V(0.36f, 1.03f, -0.045f), V(0.34f, 0.07f, 0.012f), 0.004f, Dark); RBox(r, V(0.36f, 0.93f, -0.045f), V(0.34f, 0.06f, 0.012f), 0.004f, Dark); foreach (int s in new[] { -1, 1 }) Cyl(r, V(0.36f + s * 0.13f, 0.875f, -0.046f), 0.01f, 0.012f, C(s < 0 ? 0.1f : 0.7f, s < 0 ? 0.6f : 0.35f, 0.1f, 0.4f, 0, 0.9f), V(90, 0, 0), 16);
    }
    /// <summary>A cradle for a navigator, on a ribbon lead: "Link" is its lamp, "Unit" the navigator while it's in there.</summary>
    static void Dock155(Node3D r)
    {
        var d = C(0.16f, 0.17f, 0.18f, 0.7f); RBox(r, V(0, 0.012f, 0), V(0.17f, 0.024f, 0.19f), 0.006f, d); RBox(r, V(0, 0.05f, 0.075f), V(0.15f, 0.075f, 0.02f), 0.006f, d, V(18, 0, 0)); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.077f, 0.035f, 0.01f), V(0.012f, 0.04f, 0.13f), 0.004f, d); RBox(r, V(0, 0.03f, -0.066f), V(0.09f, 0.014f, 0.014f), 0.003f, C(0.62f, 0.5f, 0.2f, 0.4f, 0.4f)); for (int i = 0; i < 7; i++) Box(r, V(-0.03f + i * 0.01f, 0.0375f, -0.066f), V(0.004f, 0.003f, 0.008f), Dark);
        Ball(r, V(0.062f, 0.027f, -0.078f), 0.005f, C(0.05f, 0.09f, 0.06f, 0.5f)); var lk = Ball(r, V(0.062f, 0.028f, -0.078f), 0.0062f, C(0.15f, 0.9f, 0.35f, 0.4f, 0, 1.8f)); lk.Name = "Link"; lk.Visible = false; Tube(r, new[] { V(0.02f, 0.02f, 0.095f), V(0.03f, 0.012f, 0.14f), V(0.0f, 0.02f, 0.19f), V(-0.02f, 0.05f, 0.205f) }, _ => 0.007f, Dark, 20, 8);
        var u = Sub(r, "Unit", V(0, 0.046f, -0.014f)); u.RotationDegrees = V(18, 0, 0); u.Visible = false; RBox(u, V(0, 0.008f, 0), V(0.125f, 0.024f, 0.15f), 0.006f, C(0.3f, 0.32f, 0.3f, 0.7f)); Box(u, V(0, 0.0205f, 0.018f), V(0.095f, 0.002f, 0.085f), C(0.45f, 0.6f, 0.42f, 0.4f, 0, 0.7f)); for (int i = 0; i < 4; i++) RBox(u, V(-0.036f + i * 0.024f, 0.022f, -0.05f), V(0.016f, 0.005f, 0.012f), 0.002f, Dark);
    }
    static void Abort(Node3D r)
    {
        RBox(r, V(0, 0, -0.04f), V(0.4f, 0.56f, 0.08f), 0.01f, C(0.6f, 0.48f, 0.08f, 0.8f)); RBox(r, V(0, 0, -0.084f), V(0.32f, 0.48f, 0.01f), 0.004f, C(0.2f, 0.21f, 0.21f, 0.8f)); foreach (int s in new[] { -1, 1 }) { foreach (float y in new[] { -0.15f, 0.15f }) { RBox(r, V(s * 0.09f, y, -0.105f), V(0.05f, 0.06f, 0.034f), 0.005f, C(0.12f, 0.1f, 0.09f, 0.6f)); RBox(r, V(s * 0.09f, y, -0.13f), V(0.014f, 0.045f, 0.03f), 0.003f, C(0.55f, 0.28f, 0.12f, 0.4f, 0.35f)); } } var h = Sub(r, "Handle", V(0, -0.15f, -0.115f)); foreach (int s in new[] { -1, 1 }) RBox(h, V(s * 0.09f, 0.15f, -0.01f), V(0.01f, 0.32f, 0.03f), 0.003f, C(0.55f, 0.28f, 0.12f, 0.4f, 0.35f)); RBox(h, V(0, 0.32f, -0.01f), V(0.21f, 0.03f, 0.03f), 0.006f, Dark); Rod(h, V(0, 0.32f, -0.02f), V(0, 0.32f, -0.09f), 0.01f, Steel); Cyl(h, V(0, 0.32f, -0.13f), 0.019f, 0.1f, C(0.66f, 0.07f, 0.05f, 0.5f), V(90, 0, 0), 22);
    }
    static void Suits(Node3D r)
    {
        // an open rail with two radiation suits, hoods up, and a shelf of boots under them
        foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.66f, 0.979f, -0.2f), V(0.05f, 1.956f, 0.4f), 0.006f, Metal()); } RBox(r, V(0, 1.98f, -0.2f), V(1.36f, 0.04f, 0.4f), 0.006f, Metal()); RBox(r, V(0, 0.2f, -0.2f), V(1.28f, 0.03f, 0.38f), 0.005f, Metal()); Rod(r, V(-0.64f, 1.88f, -0.2f), V(0.64f, 1.88f, -0.2f), 0.012f, Steel); foreach (float x in new[] { -0.3f, 0.3f }) { var y = C(0.66f, 0.58f, 0.16f, 0.8f); var o = Sub(r, "", V(x, 0, -0.2f)); Tube(o, new[] { V(0, 1.88f, 0), V(0, 1.8f, 0) }, _ => 0.005f, Steel, 2, 6); Ball(o, V(0, 1.66f, 0), 0.12f, y, V(0.95f, 1.15f, 1)); RBox(o, V(0, 1.67f, -0.1f), V(0.15f, 0.12f, 0.05f), 0.022f, C(0.1f, 0.12f, 0.12f, 0.15f)); RBox(o, V(0, 1.22f, 0), V(0.44f, 0.7f, 0.2f), 0.085f, y); foreach (int s in new[] { -1, 1 }) { Tube(o, new[] { V(s * 0.2f, 1.47f, 0), V(s * 0.27f, 1.2f, -0.01f), V(s * 0.255f, 0.92f, -0.03f) }, t => 0.066f - 0.018f * t, y, 14, 14); Ball(o, V(s * 0.252f, 0.86f, -0.03f), 0.05f, Dark, V(0.8f, 1.3f, 1)); Tube(o, new[] { V(s * 0.105f, 0.96f, 0), V(s * 0.115f, 0.65f, 0.0f), V(s * 0.115f, 0.38f, 0) }, t => 0.098f - 0.022f * t, y, 12, 16); RBox(o, V(s * 0.1f, 0.265f, -0.03f), V(0.1f, 0.1f, 0.26f), 0.035f, Dark); } RBox(o, V(0, 1.25f, -0.105f), V(0.025f, 0.6f, 0.012f), 0.004f, Dark); Cyl(o, V(0.09f, 1.38f, -0.108f), 0.036f, 0.004f, C(0.12f, 0.11f, 0.05f, 0.8f), V(90, 0, 0), 26); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.52f; Ball(o, V(0.09f + Mathf.Cos(a) * 0.019f, 1.38f + Mathf.Sin(a) * 0.019f, -0.1115f), 0.0095f, y, V(1, 1, 0.25f)); } }
    }
}
