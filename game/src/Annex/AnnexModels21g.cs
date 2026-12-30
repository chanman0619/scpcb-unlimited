using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 178-187 batch, last part: SCP-186's vault and SCP-187's rooms.</summary>
public static class AnnexModels21g
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Wood(float r, float g, float b) => AnnexKit.Mat("wood.jpg", new Color(r, g, b));
    static StandardMaterial3D Copper => C(0.55f, 0.29f, 0.15f, 0.5f, 0.35f); static StandardMaterial3D Iron => C(0.2f, 0.19f, 0.18f, 0.8f);
    static StandardMaterial3D Glassy(float a = 0.22f) => new() { AlbedoColor = new Color(0.7f, 0.8f, 0.78f, a), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "coffin186": Coffin(r); return true;
            case "rail186": On(r, "", n => { foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 1.2f, 0.015f, 0), 0.15f, 0.03f, Iron, null, 26); Cyl(n, V(s * 1.2f, 0.49f, 0), 0.022f, 0.94f, C(0.45f, 0.36f, 0.18f, 0.6f, 0.3f), null, 16); BallHi(n, V(s * 1.2f, 0.98f, 0), 0.036f, C(0.45f, 0.36f, 0.18f, 0.6f, 0.3f)); } var p = new List<Vector3>(); for (int k = 0; k <= 18; k++) { float t = k / 18f * 2 - 1; p.Add(V(t * 1.18f, 0.72f + 0.17f * t * t, 0)); } Tube(n, p, _ => 0.017f, C(0.33f, 0.07f, 0.07f, 1), 50, 9); }); return true;
            case "case186a": Vitrine(r, Wire); return true;
            case "case186b": Vitrine(r, Gas); return true;
            case "case186c": Vitrine(r, Grenades); return true;
            case "case186d": Vitrine(r, Shell); return true;
            case "map186": On(r, "", n => Framed(n, 1.7f, 1.2f, "map186.jpg", Wood(0.45f, 0.36f, 0.28f))); return true;
            case "photo186a": On(r, "", n => Framed(n, 0.42f, 0.56f, "nemes186.jpg", Iron)); return true;
            case "photo186b": On(r, "", n => Framed(n, 0.42f, 0.56f, "durand186.jpg", Iron)); return true;
            case "photo186c": On(r, "", n => Framed(n, 0.3f, 0.4f, "anya186.jpg", Iron)); return true;
            case "player186": Player(r); return true;
            case "armchair187": On(r, "", Armchair); return true;
            case "chair187": On(r, "", n => { var w = Wood(1f, 0.92f, 0.76f); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) RBox(n, V(a * 0.2f, b > 0 ? 0.45f : 0.215f, b * 0.2f), V(0.035f, b > 0 ? 0.9f : 0.43f, 0.035f), 0.006f, w); RBox(n, V(0, 0.44f, 0), V(0.46f, 0.03f, 0.46f), 0.008f, w); RBox(n, V(0, 0.475f, -0.005f), V(0.42f, 0.045f, 0.4f), 0.02f, C(0.5f, 0.36f, 0.32f, 1)); for (int k = 0; k < 3; k++) RBox(n, V(0, 0.62f + k * 0.12f, 0.2f), V(0.38f, 0.05f, 0.018f), 0.006f, w); }); return true;
            case "desk187": On(r, "", Desk); return true;
            case "list187": On(r, "", n => { RBox(n, V(0, 0, -0.008f), V(0.98f, 1.3f, 0.016f), 0.004f, C(0.42f, 0.33f, 0.22f, 1)); Inst(new QuadMesh { Size = new Vector2(0.88f, 1.2f) }, Tex("list187.png", 1, 0.95f), n, V(0, 0, -0.0185f), V(0, 180, 0)); foreach (int s in new[] { -1, 1 }) BallHi(n, V(s * 0.4f, 0.57f, -0.02f), 0.01f, C(0.6f, 0.12f, 0.1f)); }); return true;
            case "bed187": On(r, "", Bed); return true;
            case "lamp187": Lamp(r); return true;
            case "records187": On(r, "", Records); return true;
            case "plant187": On(r, "", Plant); return true;
            case "curtain187": On(r, "", n => { var m = C(0.62f, 0.5f, 0.42f, 1); foreach (int s in new[] { -1, 1 }) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int N = 40; Vector3 P(int i, float y) { float t = i / (float)N; return V(s * (0.62f + t * 0.72f), y, -0.09f - 0.028f * Mathf.Sin(t * 34 + s) - 0.012f * Mathf.Sin(t * 13)); } for (int i = 0; i < N; i++) foreach (var p in new[] { P(i, 0), P(i + 1, 0), P(i + 1, 1.55f), P(i, 0), P(i + 1, 1.55f), P(i, 1.55f) }) { st.SetUV(Vector2.Zero); st.SetSmoothGroup(0); st.AddVertex(p); } st.GenerateNormals(); Inst(Keep(st), m, n); } Cyl(n, V(0, 1.56f, -0.09f), 0.014f, 2.9f, Wood(0.5f, 0.38f, 0.28f), V(0, 0, 90), 14); foreach (int s in new[] { -1, 1 }) { BallHi(n, V(s * 1.46f, 1.56f, -0.09f), 0.028f, Wood(0.5f, 0.38f, 0.28f)); RBox(n, V(s * 1.38f, 1.56f, -0.045f), V(0.03f, 0.05f, 0.09f), 0.004f, Wood(0.5f, 0.38f, 0.28f)); } }); return true;
            case "view187": On(r, "", n => Framed(n, 1.24f, 1.4f, "view187.png", Wood(0.86f, 0.76f, 0.62f))); return true;
            case "blindfold187": On(r, "", n => { var m = C(0.2f, 0.2f, 0.3f, 1); var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int N = 48; Vector3 P(int i, int j) { float a = Mathf.Tau * i / N, back = (1 - Mathf.Cos(a)) / 2; float v = j / 6f * 2 - 1, puff = 0.004f * (1 - v * v); return V(Mathf.Sin(a) * (0.124f + puff), -0.006f + 0.02f * back + v * (0.034f - 0.012f * back) + 0.0025f * Mathf.Sin(a * 9 + j), 0.125f - Mathf.Sign(Mathf.Cos(a)) * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 0.8f) * (0.148f + puff)); } for (int j = 0; j < 6; j++) for (int i = 0; i < N; i++) foreach (var (a, b) in new[] { (i, j), (i + 1, j + 1), (i + 1, j), (i, j), (i, j + 1), (i + 1, j + 1) }) { st.SetUV(Vector2.Zero); st.SetSmoothGroup(0); st.AddVertex(P(a, b)); } st.GenerateNormals(); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; Inst(Keep(st), m, n); BallHi(n, V(0, 0.014f, 0.28f), 0.017f, m, V(1.2f, 0.9f, 0.8f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.018f, -0.035f, 0.285f), V(0.024f, 0.1f, 0.004f), 0.0015f, m, V(6, 0, s * 13)); }); return true;
            case "blanket187": On(r, "", Blanket); return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- SCP-186

    /// <summary>The coffin's outline, from the foot up: half-width at a height.</summary>
    static readonly (float y, float w)[] Shape = { (0, 0.42f), (2.75f, 0.86f), (3.9f, 0.5f) };
    static float WideAt(float y) { for (int i = 0; i + 1 < Shape.Length; i++) if (y <= Shape[i + 1].y) return Mathf.Lerp(Shape[i].w, Shape[i + 1].w, (y - Shape[i].y) / (Shape[i + 1].y - Shape[i].y)); return Shape[^1].w; }
    /// <summary>A board cut to the outline, between two half-width scales, lying in xy at a depth.</summary>
    static ArrayMesh Board(float grow, float t, float left, float right)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nr, bool flat) { if ((b - a).Cross(c - a).Dot(nr) > 0) (b, d) = (d, b); foreach (var p in new[] { a, b, c, a, c, d }) { st.SetNormal(nr); st.SetUV(flat ? new Vector2(p.X * 1.1f, p.Y * 0.5f) : new Vector2((p.X + p.Z) * 1.1f, p.Y * 0.5f)); st.AddVertex(p); } }
        float X(float y, float k) => k * (WideAt(y) + grow); for (int i = 0; i + 1 < Shape.Length; i++)
        {
            float y0 = Shape[i].y - (i == 0 ? grow : 0), y1 = Shape[i + 1].y + (i + 2 == Shape.Length ? grow : 0), u0 = Shape[i].y, u1 = Shape[i + 1].y; Vector3 a = V(X(u0, left), y0, 0), b = V(X(u0, right), y0, 0), c = V(X(u1, right), y1, 0), d = V(X(u1, left), y1, 0), z = V(0, 0, t);
            Q(a, b, c, d, Vector3.Forward, true); Q(a + z, b + z, c + z, d + z, Vector3.Back, true); var nl = V(-(d - a).Y, (d - a).X, 0).Normalized(); Q(a, d, d + z, a + z, nl.X < 0 ? nl : -nl, false); var n2 = V((c - b).Y, -(c - b).X, 0).Normalized(); Q(b, c, c + z, b + z, n2.X > 0 ? n2 : -n2, false); if (i == 0) Q(a, b, b + z, a + z, Vector3.Down, false); if (i + 2 == Shape.Length) Q(d, c, c + z, d + z, Vector3.Up, false);
        }
        return Keep(st);
    }
    static Vector3 Rim(int k, float grow) { var o = new[] { (-1, 0), (-1, 1), (-1, 2), (1, 2), (1, 1), (1, 0) }[k % 6]; var s = Shape[o.Item2]; return V(o.Item1 * (s.w + grow), s.y + (o.Item2 == 0 ? -grow : o.Item2 == 2 ? grow : 0), 0); }

    /// <summary>Oak, 3.9 m, stood in an iron cradle and leaning back in it; the lid has split down one side, and there's machinery behind it.</summary>
    static void Coffin(Node3D r)
    {
        On(r, "", root =>
        {
            var n = new Node3D { Position = V(0, 0.34f, 0.1f), RotationDegrees = V(9, 0, 0) }; root.AddChild(n); var oak = Wood(0.5f, 0.4f, 0.3f); var dark = Wood(0.32f, 0.25f, 0.19f); const float D = 0.62f;
            Inst(Board(0, 0.05f, -1, 1), dark, n, V(0, 0, D - 0.05f)); for (int k = 0; k < 6; k++) { Vector3 a = Rim(k, -0.03f), b = Rim(k + 1, -0.03f); var m = (a + b) / 2; float len = a.DistanceTo(b) + 0.05f, ang = Mathf.RadToDeg(Mathf.Atan2(b.Y - a.Y, b.X - a.X)); RBox(n, m + V(0, 0, D / 2 + 0.01f), V(len, 0.06f, D - 0.1f), 0.006f, oak, V(0, 0, ang)); RBox(n, m + V(0, 0, 0.02f), V(len + 0.03f, 0.085f, 0.05f), 0.01f, dark, V(0, 0, ang)); RBox(n, m + V(0, 0, D - 0.03f), V(len + 0.03f, 0.085f, 0.05f), 0.01f, dark, V(0, 0, ang)); }
            // the lid, in two: the wide part shut, the split part standing off
            Inst(Board(0.02f, 0.045f, -1, 0.42f), oak, n, V(0, 0, -0.045f)); var split = new Node3D { Position = V(0.06f, 0, -0.1f), RotationDegrees = V(0, -13, 1.2f) }; n.AddChild(split); Inst(Board(0.02f, 0.045f, 0.53f, 1), oak, split);
            for (int k = 0; k < 9; k++) { float y = 0.35f + k * 0.4f, x = WideAt(y) * 0.45f; RBox(n, V(x, y, -0.03f), V(0.03f + k * 7 % 4 * 0.012f, 0.16f + k * 5 % 3 * 0.07f, 0.02f), 0.002f, Wood(0.72f, 0.6f, 0.44f), V(0, 0, (k * 31 % 9 - 4) * 1.6f)); }
            // moulding, a plain cross, corner irons
            RBox(n, V(-0.17f, 2.62f, -0.056f), V(0.075f, 1.15f, 0.024f), 0.006f, dark); RBox(n, V(-0.17f, 2.86f, -0.057f), V(0.5f, 0.075f, 0.025f), 0.006f, dark); foreach (float y in new[] { 0.5f, 1.5f }) { float w = WideAt(y); RBox(n, V(-w * 0.35f, y, -0.053f), V(w * 1.34f, 0.075f, 0.02f), 0.004f, Iron); for (int k = 0; k < 4; k++) BoltZ(n, V(-w * 0.95f + k * w * 0.4f, y, -0.066f), 0.017f, Metal(0.4f)); }
            RBox(n, V(-0.2f, 1.86f, -0.052f), V(0.4f, 0.2f, 0.014f), 0.004f, Brass); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) BoltZ(n, V(-0.2f + a * 0.182f, 1.86f + b * 0.082f, -0.061f), 0.008f, Metal(0.6f)); Inst(new QuadMesh { Size = new Vector2(0.35f, 0.15f) }, Tex("plaque186.png", 1, 0.6f), n, V(-0.2f, 1.86f, -0.0615f), V(0, 180, 0));
            // behind the split: gears, tubes, vials, a bellows
            var g = new Random(186); for (int k = 0; k < 9; k++) Gear(n, V(0.5f + k % 3 * 0.09f - (k > 6 ? 0.08f : 0), 0.62f + k * 0.34f, 0.16f + k % 3 * 0.09f), 0.1f + k * 5 % 4 * 0.028f, 12 + k * 5 % 7, k % 3 == 1 ? Brass : Metal(0.62f)); for (int k = 0; k < 5; k++) { var p = new List<Vector3>(); float x = 0.38f + k * 0.09f; for (int i = 0; i < 9; i++) p.Add(V(x + 0.05f * Mathf.Sin(i * 1.3f + k), 0.3f + i * 0.4f, 0.1f + 0.05f * Mathf.Sin(i * 0.9f + k * 2))); Tube(n, p, _ => 0.012f, Copper, 60, 9); }
            for (int k = 0; k < 6; k++) { var at = V(0.46f + k % 2 * 0.17f, 1.0f + k * 0.42f, 0.075f); Cyl(n, at, 0.026f, 0.17f, Glassy(0.3f), null, 16); Cyl(n, at - V(0, 0.025f, 0), 0.021f, 0.1f, C(k % 2 == 0 ? 0.36f : 0.14f, 0.3f, k % 2 == 0 ? 0.08f : 0.26f, 0.4f, 0, 0.18f), null, 14); foreach (int s in new[] { -1, 1 }) Cyl(n, at + V(0, s * 0.09f, 0), 0.03f, 0.022f, Brass, null, 16); }
            for (int k = 0; k < 8; k++) RBox(n, V(0.52f, 2.5f + k * 0.034f, 0.34f), V(0.3f - k % 2 * 0.05f, 0.03f, 0.2f - k % 2 * 0.04f), 0.006f, k % 2 == 0 ? Wood(0.5f, 0.4f, 0.3f) : C(0.4f, 0.36f, 0.26f, 1));
            // chained: three times round, and across
            foreach (float y in new[] { 0.95f, 2.15f, 3.15f }) { float w = WideAt(y) + 0.06f; Chain(n, new[] { V(-w, y - 0.05f, D + 0.03f), V(-w - 0.02f, y - 0.02f, 0.2f), V(-w, y, -0.09f), V(-w * 0.3f, y - 0.07f, -0.105f), V(w * 0.5f, y - 0.02f, -0.13f), V(w + 0.05f, y + 0.03f, -0.2f), V(w + 0.07f, y + 0.02f, 0.2f), V(w, y - 0.02f, D + 0.03f) }); } RBox(n, V(-0.44f, 0.86f, -0.14f), V(0.11f, 0.13f, 0.045f), 0.012f, C(0.42f, 0.34f, 0.16f, 0.6f, 0.3f)); Torus(n, V(-0.44f, 0.94f, -0.14f), 0.036f, 0.011f, Metal(0.8f), V(90, 0, 0));
            // the cradle
            foreach (int s in new[] { -1, 1 }) { RBox(root, V(s * 0.95f, 0.08f, 0.35f), V(0.14f, 0.16f, 1.9f), 0.01f, Iron); Tube(root, new[] { V(s * 0.95f, 0.14f, 1.2f), V(s * 0.98f, 3.0f, 1.12f) }, _ => 0.045f, Iron, 4, 12); Tube(root, new[] { V(s * 0.95f, 0.14f, -0.45f), V(s * 0.97f, 2.1f, 1.12f) }, _ => 0.03f, Iron, 4, 10); foreach (float y in new[] { 1.3f, 2.9f }) Tube(root, new[] { V(s * 0.97f, y, 1.14f), V(s * WideAt(y - 0.3f), y - 0.05f, 0.75f + y * 0.12f) }, _ => 0.025f, Iron, 3, 10); }
            RBox(root, V(0, 0.2f, 0.32f), V(1.96f, 0.12f, 0.8f), 0.01f, Iron); foreach (float y in new[] { 1.3f, 2.9f }) Tube(root, new[] { V(-0.98f, y, 1.15f), V(0.98f, y, 1.15f) }, _ => 0.03f, Iron, 3, 10);
        });
    }
    static void Gear(Node3D n, Vector3 at, float rad, int teeth, Material m) { Torus(n, at, rad * 0.8f, rad * 0.17f, m, V(90, 0, 0)); Cyl(n, at, rad * 0.2f, 0.035f, m, V(90, 0, 0), 16); for (int k = 0; k < 5; k++) { float a = Mathf.Tau * k / 5; RBox(n, at + V(Mathf.Cos(a), Mathf.Sin(a), 0) * rad * 0.45f, V(rad * 0.7f, rad * 0.11f, 0.014f), 0.002f, m, V(0, 0, Mathf.RadToDeg(a))); } for (int k = 0; k < teeth; k++) { float a = Mathf.Tau * k / teeth; RBox(n, at + V(Mathf.Cos(a), Mathf.Sin(a), 0) * rad * 0.99f, V(rad * 0.17f, rad * 0.2f, 0.024f), 0.002f, m, V(0, 0, Mathf.RadToDeg(a))); } }
    static void Chain(Node3D n, Vector3[] path)
    {
        float len = 0; for (int i = 0; i + 1 < path.Length; i++) len += path[i].DistanceTo(path[i + 1]); int c = (int)(len / 0.062f); var m = Metal(0.5f); int seg = 0; float into = 0; for (int k = 0; k < c; k++)
        {
            float d = k * 0.062f; while (seg + 2 < path.Length && d - into > path[seg].DistanceTo(path[seg + 1])) { into += path[seg].DistanceTo(path[seg + 1]); seg++; } var dir = (path[seg + 1] - path[seg]).Normalized(); var at = path[seg] + dir * (d - into); var side = Mathf.Abs(dir.Y) > 0.9f ? Vector3.Right : dir.Cross(Vector3.Up).Normalized(); if (k % 2 == 1) side = dir.Cross(side).Normalized(); var pts = new List<Vector3>(); for (int q = 0; q <= 10; q++) { float a = Mathf.Tau * q / 10; pts.Add(at + dir * Mathf.Cos(a) * 0.043f + side * Mathf.Sin(a) * 0.026f); } Tube(n, pts, _ => 0.0085f, m, 14, 6);
        }
    }

    /// <summary>A museum case on legs: glass over a baize tray, front at -z, back against the wall. "fill" is stood on the baize.</summary>
    static void Vitrine(Node3D r, Action<Node3D> fill) => On(r, "", n =>
    {
        const float W = 1.3f, D = 0.66f, Y = 0.86f, H = 0.52f; var w = Wood(0.42f, 0.33f, 0.26f); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { 0, 1 }) RBox(n, V(a * (W / 2 - 0.05f), Y / 2 - 0.04f, -0.06f - b * (D - 0.12f)), V(0.07f, Y - 0.08f, 0.07f), 0.006f, w); RBox(n, V(0, Y - 0.05f, -D / 2), V(W, 0.12f, D), 0.008f, w); RBox(n, V(0, Y + 0.0125f, -D / 2), V(W - 0.06f, 0.007f, D - 0.06f), 0.002f, C(0.09f, 0.17f, 0.13f, 1));
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { 0, 1 }) RBox(n, V(a * (W / 2 - 0.012f), Y + 0.01f + H / 2, -0.012f - b * (D - 0.024f)), V(0.022f, H, 0.022f), 0.002f, Brass); foreach (int b in new[] { 0, 1 }) RBox(n, V(0, Y + 0.012f + H, -0.012f - b * (D - 0.024f)), V(W, 0.022f, 0.022f), 0.002f, Brass); foreach (int a in new[] { -1, 1 }) RBox(n, V(a * (W / 2 - 0.012f), Y + 0.0125f + H, -D / 2), V(0.0225f, 0.0215f, D - 0.046f), 0.002f, Brass);
        Box(n, V(0, Y + 0.01f + H / 2, -D + 0.01f), V(W - 0.05f, H, 0.005f), Glassy(0.045f)); foreach (int a in new[] { -1, 1 }) Box(n, V(a * (W / 2 - 0.011f), Y + 0.01f + H / 2, -D / 2), V(0.005f, H, D - 0.05f), Glassy(0.045f)); Box(n, V(0, Y + 0.013f + H, -D / 2), V(W - 0.05f, 0.005f, D - 0.05f), Glassy(0.045f)); var q = new Node3D { Position = V(0, Y + 0.0165f, -D / 2) }; n.AddChild(q); fill(q);
    });
    static void Wire(Node3D n)
    {
        var m = C(0.26f, 0.22f, 0.19f, 0.7f, 0.2f); foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.3f, 0.17f, 0.02f), 0.165f, 0.018f, Wood(0.5f, 0.4f, 0.3f), V(0, 0, 90), 30); } Cyl(n, V(0, 0.17f, 0.02f), 0.05f, 0.6f, Wood(0.5f, 0.4f, 0.3f), V(0, 0, 90), 16); var p = new List<Vector3>(); for (int k = 0; k <= 300; k++) { float t = k / 300f, a = t * Mathf.Tau * 15; float rr = 0.1f + 0.018f * Mathf.Sin(k * 1.7f); p.Add(V(-0.27f + t * 0.54f, 0.17f + Mathf.Sin(a) * rr, 0.02f + Mathf.Cos(a) * rr)); } Tube(n, p, _ => 0.0032f, m, 600, 5);
        for (int k = 3; k < 300; k += 6) { var d = V(0.4f * ((k * 7) % 5 - 2), Mathf.Sin(k), Mathf.Cos(k)).Normalized() * 0.022f; Tube(n, new[] { p[k] - d, p[k] + d }, t => 0.003f - Mathf.Abs(t - 0.5f) * 0.005f, Metal(0.9f), 4, 4); } Tube(n, new[] { V(0.27f, 0.08f, -0.02f), V(0.38f, 0.02f, -0.12f), V(0.3f, 0.006f, -0.21f), V(0.1f, 0.03f, -0.19f), V(0.04f, 0.09f, -0.2f) }, _ => 0.0032f, m, 30, 5);
    }
    static void Gas(Node3D n) { foreach (var (x, c) in new[] { (-0.24f, C(0.36f, 0.38f, 0.28f, 0.8f)), (0.22f, C(0.5f, 0.4f, 0.16f, 0.8f)) }) { Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.09f, 0), new Vector2(0.095f, 0.02f), new Vector2(0.095f, 0.27f), new Vector2(0.075f, 0.33f), new Vector2(0.03f, 0.355f), new Vector2(0.03f, 0.385f), new Vector2(0.001f, 0.385f) }, 30), c, n, V(x, 0, 0.02f)); Cyl(n, V(x, 0.4f, 0.02f), 0.018f, 0.05f, Brass, null, 14); Torus(n, V(x, 0.43f, 0.02f), 0.032f, 0.008f, Iron); foreach (float y in new[] { 0.06f, 0.24f }) Torus(n, V(x, y, 0.02f), 0.095f, 0.007f, Iron); RBox(n, V(x, 0.15f, -0.076f), V(0.07f, 0.09f, 0.002f), 0.0005f, Paper); } foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.24f - 0.01f, 0.004f, -0.19f), V(0.2f, 0.004f, 0.09f), 0.001f, Paper); }
    static void Grenades(Node3D n)
    {
        RBox(n, V(-0.2f, 0.03f, 0.03f), V(0.56f, 0.05f, 0.34f), 0.006f, Wood(0.6f, 0.5f, 0.38f)); for (int k = 0; k < 6; k++) { var at = V(-0.37f + k % 3 * 0.17f, 0.115f, -0.05f + k / 3 * 0.16f); if (k == 4) continue; BallHi(n, at, 0.056f, C(0.17f, 0.18f, 0.14f, 0.7f), V(1, 1.18f, 1)); for (int q = 0; q < 3; q++) Torus(n, at + V(0, (q - 1) * 0.03f, 0), q == 1 ? 0.056f : 0.05f, 0.0035f, Iron); Cyl(n, at + V(0, 0.076f, 0), 0.017f, 0.03f, Brass, null, 14); Torus(n, at + V(0.026f, 0.085f, 0), 0.014f, 0.0025f, Metal(0.9f), V(90, 0, 0)); }
        var b = V(0.36f, 0.045f, 0.05f); Cyl(n, b, 0.045f, 0.3f, C(0.4f, 0.1f, 0.08f, 0.8f), V(0, 24, 90), 24); foreach (int s in new[] { -1, 1 }) Cyl(n, b + V(s * 0.137f, 0, -s * 0.061f), 0.047f, 0.02f, Iron, V(0, 24, 90), 24); RBox(n, V(0.36f, 0.003f, -0.2f), V(0.26f, 0.004f, 0.09f), 0.001f, Paper); RBox(n, V(-0.2f, 0.003f, -0.22f), V(0.26f, 0.004f, 0.08f), 0.001f, Paper);
    }
    static void Shell(Node3D n) { foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.22f, 0.045f, 0.02f), V(0.05f, 0.09f, 0.22f), 0.006f, Wood(0.5f, 0.4f, 0.3f)); var g = Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.088f, 0), new Vector2(0.092f, 0.02f), new Vector2(0.092f, 0.42f), new Vector2(0.084f, 0.52f), new Vector2(0.06f, 0.64f), new Vector2(0.032f, 0.72f), new Vector2(0.03f, 0.76f), new Vector2(0.001f, 0.775f) }, 36, 1, true), C(0.23f, 0.25f, 0.24f, 0.6f, 0.2f), n, V(-0.39f, 0.165f, 0.02f), V(0, 0, -90)); foreach (float x in new[] { -0.33f, -0.29f }) Torus(n, V(x, 0.165f, 0.02f), 0.092f, 0.006f, Copper, V(0, 0, 90)); Cyl(n, V(0.352f, 0.165f, 0.02f), 0.033f, 0.05f, Brass, V(0, 0, 90), 20); RBox(n, V(0, 0.003f, -0.21f), V(0.3f, 0.004f, 0.09f), 0.001f, Paper); }

    static void Framed(Node3D n, float w, float h, string pic, Material m) { foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * (w / 2 + 0.02f), 0, -0.016f), V(0.04f, h + 0.08f, 0.032f), 0.004f, m); RBox(n, V(0, s * (h / 2 + 0.02f), -0.0155f), V(w, 0.04f, 0.031f), 0.004f, m); } Inst(new QuadMesh { Size = new Vector2(w, h) }, Tex(pic, 1, 0.9f), n, V(0, 0, -0.01f), V(0, 180, 0)); }
    /// <summary>A cylinder machine on a stand: a horn, a crank, a wax cylinder on the mandrel.</summary>
    static void Player(Node3D r) => On(r, "", n =>
    {
        var w = Wood(0.5f, 0.38f, 0.28f); RBox(n, V(0, 0.4f, 0), V(0.5f, 0.8f, 0.42f), 0.012f, w); RBox(n, V(0, 0.82f, 0), V(0.56f, 0.04f, 0.48f), 0.008f, w); RBox(n, V(0, 0.9f, 0), V(0.4f, 0.12f, 0.26f), 0.01f, Wood(0.62f, 0.48f, 0.34f)); RBox(n, V(0, 0.965f, 0), V(0.38f, 0.012f, 0.24f), 0.003f, Iron); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.12f, 1.0f, 0), V(0.02f, 0.07f, 0.06f), 0.004f, Metal(0.7f)); Cyl(n, V(0, 1.02f, 0), 0.034f, 0.15f, C(0.13f, 0.1f, 0.08f, 0.5f), V(0, 0, 90), 26); Cyl(n, V(0, 1.02f, 0), 0.012f, 0.26f, Metal(0.9f), V(0, 0, 90), 12);
        Tube(n, new[] { V(0.2f, 0.9f, 0), V(0.27f, 0.9f, 0), V(0.275f, 0.83f, -0.02f), V(0.32f, 0.83f, -0.02f) }, _ => 0.007f, Metal(0.8f), 14, 8); var horn = Inst(Lathe(new[] { new Vector2(0.012f, 0), new Vector2(0.02f, 0.12f), new Vector2(0.045f, 0.3f), new Vector2(0.1f, 0.44f), new Vector2(0.19f, 0.52f), new Vector2(0.225f, 0.535f) }, 40, 1, true), C(0.1f, 0.1f, 0.11f, 0.5f), n, V(0.0f, 1.08f, 0.02f), V(-52, 0, 0)); RBox(n, V(0, 1.075f, 0.01f), V(0.03f, 0.03f, 0.05f), 0.006f, Brass);
        for (int k = 0; k < 3; k++) Cyl(n, V(-0.19f, 0.87f + k * 0.0f, -0.17f + k * 0.075f), 0.032f, 0.07f, k == 1 ? C(0.45f, 0.4f, 0.3f, 0.9f) : C(0.35f, 0.14f, 0.1f, 0.9f), null, 20);
    });

    // ---------------------------------------------------------------- SCP-187's rooms

    static StandardMaterial3D Cloth(float r, float g, float b) => C(r, g, b, 1);
    static void Armchair(Node3D n)
    {
        var c = Cloth(0.34f, 0.42f, 0.4f); var c2 = Cloth(0.38f, 0.46f, 0.44f); RBox(n, V(0, 0.24f, 0), V(0.82f, 0.22f, 0.78f), 0.05f, c); RBox(n, V(0, 0.4f, -0.04f), V(0.56f, 0.14f, 0.66f), 0.055f, c2); RBox(n, V(0, 0.72f, 0.33f), V(0.74f, 0.86f, 0.2f), 0.075f, c, V(8, 0, 0)); RBox(n, V(0, 0.76f, 0.235f), V(0.54f, 0.62f, 0.12f), 0.055f, c2, V(8, 0, 0)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.36f, 0.42f, -0.02f), V(0.15f, 0.36f, 0.76f), 0.06f, c); RBox(n, V(s * 0.345f, 0.96f, 0.23f), V(0.09f, 0.36f, 0.22f), 0.04f, c); foreach (int b in new[] { -1, 1 }) Cyl(n, V(s * 0.33f, 0.065f, b * 0.31f), 0.026f, 0.13f, Wood(0.45f, 0.34f, 0.25f), null, 16, 0.034f); }
    }
    /// <summary>A blanket over somebody's knees; its middle is where the knees are.</summary>
    static void Blanket(Node3D n)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int N = 26, M = 22; Vector3 P(int i, int j)
        {
            float u = i / (float)N * 2 - 1, v = j / (float)M; float z = v < 0.5f ? 0.3f - v * 1.06f : -0.23f - (v - 0.5f) * 0.12f, y = v < 0.5f ? 0.015f + 0.085f * Mathf.Max(0, 1 - v * 2.3f) + 0.035f * Mathf.Sin(v * 6.2f) : 0.03f - (v - 0.5f) * 0.86f; float x = u * (0.29f + 0.05f * v); float side = Mathf.Max(0, Mathf.Abs(u) - 0.72f) / 0.28f; y -= side * side * 0.13f; y += 0.03f * Mathf.Exp(-Mathf.Pow((Mathf.Abs(u) - 0.36f) * 5, 2)); z -= 0.012f * Mathf.Sin(u * 11 + v * 3) * v; return V(x, y, z);
        }
        for (int j = 0; j < M; j++) for (int i = 0; i < N; i++) foreach (var (a, b) in new[] { (i, j), (i + 1, j), (i + 1, j + 1), (i, j), (i + 1, j + 1), (i, j + 1) }) { st.SetUV(new Vector2(a / (float)N * 3, b / (float)M * 4)); st.SetSmoothGroup(0); st.AddVertex(P(a, b)); }
        st.GenerateNormals(); Inst(Keep(st), Tex("blanket187.png", 1, 1), n);
    }
    static void Desk(Node3D n)
    {
        var w = Wood(1f, 0.95f, 0.8f); RBox(n, V(0, 0.74f, 0), V(1.7f, 0.04f, 0.7f), 0.01f, w); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.8f, 0.36f, 0), V(0.05f, 0.72f, 0.64f), 0.008f, w); RBox(n, V(0, 0.44f, 0.3f), V(1.56f, 0.52f, 0.025f), 0.004f, w); RBox(n, V(0.52f, 0.52f, -0.02f), V(0.44f, 0.38f, 0.6f), 0.008f, w); foreach (int k in new[] { 0, 1 }) { RBox(n, V(0.52f, 0.43f + k * 0.18f, -0.325f), V(0.4f, 0.16f, 0.018f), 0.005f, Wood(0.9f, 0.85f, 0.7f)); BallHi(n, V(0.52f, 0.43f + k * 0.18f, -0.345f), 0.013f, Brass); }
        // a lamp with its shade turned down, a mug, pens in another
        Cyl(n, V(-0.66f, 0.772f, 0.12f), 0.075f, 0.022f, C(0.3f, 0.34f, 0.3f), null, 26); Tube(n, new[] { V(-0.66f, 0.78f, 0.12f), V(-0.68f, 0.98f, 0.14f), V(-0.62f, 1.1f, 0.08f), V(-0.54f, 1.1f, 0.0f) }, _ => 0.009f, Brass, 18, 10); Inst(Lathe(new[] { new Vector2(0.02f, 0.09f), new Vector2(0.04f, 0.085f), new Vector2(0.085f, 0), new Vector2(0.08f, 0), new Vector2(0.036f, 0.08f) }, 30), C(0.3f, 0.42f, 0.34f, 0.7f), n, V(-0.52f, 1.02f, -0.02f)); BallHi(n, V(-0.52f, 1.045f, -0.02f), 0.026f, C(1f, 0.85f, 0.6f, 0.5f, 0, 1.6f));
        foreach (var (x, c) in new[] { (-0.24f, C(0.6f, 0.56f, 0.46f)), (0.72f, C(0.32f, 0.4f, 0.5f)) }) Inst(Lathe(new[] { new Vector2(0.001f, 0.004f), new Vector2(0.034f, 0), new Vector2(0.038f, 0.004f), new Vector2(0.038f, 0.085f), new Vector2(0.034f, 0.085f), new Vector2(0.034f, 0.01f) }, 26), c, n, V(x, 0.761f, 0.18f)); Cyl(n, V(-0.24f, 0.826f, 0.18f), 0.033f, 0.004f, C(0.2f, 0.12f, 0.06f, 0.5f), null, 22); for (int k = 0; k < 4; k++) Cyl(n, V(0.71f + k % 2 * 0.02f, 0.85f, 0.17f + k / 2 * 0.02f), 0.0042f, 0.15f, new[] { C(0.6f, 0.15f, 0.1f), C(0.1f, 0.15f, 0.4f), Dark, C(0.7f, 0.6f, 0.2f) }[k], V(6 - k * 4, 0, k * 5 - 7), 8);
    }
    static void Bed(Node3D n)
    {
        var w = Wood(1f, 0.92f, 0.76f); RBox(n, V(0, 0.5f, 1.0f), V(1.04f, 0.9f, 0.05f), 0.02f, w); RBox(n, V(0, 0.36f, -1.0f), V(1.04f, 0.62f, 0.05f), 0.02f, w); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.48f, 0.3f, 0), V(0.035f, 0.16f, 1.95f), 0.006f, w); RBox(n, V(0, 0.42f, 0), V(0.92f, 0.18f, 1.92f), 0.05f, C(0.8f, 0.78f, 0.72f, 1)); RBox(n, V(0, 0.475f, -0.22f), V(0.99f, 0.13f, 1.46f), 0.055f, Cloth(0.5f, 0.54f, 0.6f)); RBox(n, V(0, 0.51f, 0.47f), V(0.98f, 0.075f, 0.24f), 0.035f, C(0.84f, 0.82f, 0.77f, 1)); RBox(n, V(0, 0.57f, 0.76f), V(0.66f, 0.14f, 0.36f), 0.065f, C(0.86f, 0.84f, 0.8f, 1), V(-8, 0, 2));
    }
    /// <summary>A standard lamp with a cloth shade. "Glow" is the shade.</summary>
    static void Lamp(Node3D r) => On(r, "", n => { Cyl(n, V(0, 0.015f, 0), 0.15f, 0.03f, Wood(0.45f, 0.34f, 0.25f), null, 30); Cyl(n, V(0, 0.72f, 0), 0.014f, 1.4f, Wood(0.45f, 0.34f, 0.25f), null, 14); Inst(Lathe(new[] { new Vector2(0.12f, 0.28f), new Vector2(0.21f, 0), new Vector2(0.206f, 0), new Vector2(0.116f, 0.28f) }, 40), C(0.85f, 0.66f, 0.42f, 1, 0, 0.8f), n, V(0, 1.33f, 0)); });
    static void Records(Node3D n)
    {
        var w = Wood(1f, 0.92f, 0.76f); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.6f, 0.5f, -0.18f), V(0.035f, 1.0f, 0.36f), 0.006f, w); foreach (float y in new[] { 0.06f, 0.5f, 0.985f }) RBox(n, V(0, y, -0.18f), V(1.17f, 0.03f, 0.355f), 0.005f, w); RBox(n, V(0, 0.52f, -0.012f), V(1.17f, 0.9f, 0.014f), 0.002f, w); var g = new Random(187); float x = -0.56f;
        while (x < 0.5f) { float t = 0.004f + (float)g.NextDouble() * 0.004f; float h = 0.31f; RBox(n, V(x, 0.075f + h / 2, -0.19f), V(t, h, 0.31f), 0.001f, C(0.25f + (float)g.NextDouble() * 0.5f, 0.25f + (float)g.NextDouble() * 0.4f, 0.2f + (float)g.NextDouble() * 0.4f, 0.9f), V(0, 0, x > 0.42f ? -9 : 0)); x += t + 0.0015f; }
        x = -0.55f; while (x < 0.3f) { float t = 0.03f + (float)g.NextDouble() * 0.03f, h = 0.24f + (float)g.NextDouble() * 0.09f; RBox(n, V(x + t / 2, 0.515f + h / 2, -0.17f), V(t, h, 0.24f), 0.004f, C(0.2f + (float)g.NextDouble() * 0.4f, 0.2f + (float)g.NextDouble() * 0.3f, 0.2f + (float)g.NextDouble() * 0.3f, 0.9f)); x += t + 0.003f; }
        // the gramophone, its lid up
        RBox(n, V(-0.22f, 1.06f, -0.18f), V(0.42f, 0.11f, 0.34f), 0.01f, C(0.42f, 0.16f, 0.13f, 0.9f)); RBox(n, V(-0.22f, 1.26f, -0.03f), V(0.42f, 0.33f, 0.05f), 0.01f, C(0.42f, 0.16f, 0.13f, 0.9f), V(12, 0, 0)); Cyl(n, V(-0.26f, 1.12f, -0.19f), 0.135f, 0.008f, C(0.03f, 0.03f, 0.03f, 0.35f), null, 40); Cyl(n, V(-0.26f, 1.1255f, -0.19f), 0.045f, 0.003f, C(0.6f, 0.2f, 0.12f), null, 26); Tube(n, new[] { V(-0.06f, 1.125f, -0.07f), V(-0.06f, 1.15f, -0.07f), V(-0.07f, 1.152f, -0.16f), V(-0.15f, 1.135f, -0.22f) }, _ => 0.006f, Metal(1f), 16, 8);
    }
    static void Plant(Node3D n)
    {
        Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.1f, 0), new Vector2(0.14f, 0.22f), new Vector2(0.15f, 0.22f), new Vector2(0.15f, 0.25f), new Vector2(0.13f, 0.25f), new Vector2(0.125f, 0.21f), new Vector2(0.001f, 0.21f) }, 34), C(0.58f, 0.33f, 0.22f, 0.95f), n); var g = new Random(12); var green = C(0.16f, 0.3f, 0.14f, 0.9f);
        for (int k = 0; k < 22; k++) { float a = k * 2.4f, up = 0.45f + (float)g.NextDouble() * 0.5f, outw = 0.12f + (float)g.NextDouble() * 0.26f; var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); var tip = d * outw + V(0, up, 0); Tube(n, new[] { d * 0.03f + V(0, 0.2f, 0), d * outw * 0.35f + V(0, up * 0.75f, 0), tip }, _ => 0.004f, green, 10, 6); var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var s = d.Cross(Vector3.Up); float L = 0.15f + (float)g.NextDouble() * 0.08f, W = L * 0.3f; Vector3 P(float t, float e) => tip + (d * t + Vector3.Up * (0.12f - t * 0.75f) * t) * L * 1.2f + s * e * W * Mathf.Sin(Mathf.Pi * Mathf.Min(1, t * 0.92f + 0.05f)); for (int i = 0; i < 6; i++) foreach (float e in new[] { -1f, 1f }) { float t0 = i / 6f, t1 = (i + 1) / 6f; foreach (var p in new[] { P(t0, 0), P(t0, e), P(t1, e), P(t0, 0), P(t1, e), P(t1, 0) }) { st.SetUV(Vector2.Zero); st.AddVertex(p); } } st.GenerateNormals(); Inst(Keep(st), k % 3 == 0 ? C(0.24f, 0.4f, 0.18f, 0.9f) : green, n); }
    }
}
