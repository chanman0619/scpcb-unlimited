using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;

namespace ScpcbD.Annex;

/// <summary>The finer work on SCP-136 to 145's models (user 2026-12-25: "model all scps and items in this annex a little more"): seams,
/// stitches, rivets, wear. Laid over what AnnexModels16/16b build, on the same moving parts. Each call to On() is baked to one mesh a
/// material, so a hundred stitches cost one draw. (AnnexModels17b: 141 to 145.)</summary>
public static class AnnexModels17
{
    internal static StandardMaterial3D Brass => C(0.56f, 0.43f, 0.2f, 0.6f, 0.3f);

    /// <summary>Builds small parts on a part of a model ("" = the model itself), merged by material.</summary>
    internal static void On(Node3D r, string part, Action<Node3D> build)
    {
        var to = part == "" ? r : r.FindChild(part, true, false) as Node3D; if (to == null) { GD.PushError($"AnnexModels17: no part {part} in {r.Name}"); return; }
        using var __lp = Core.LoadProf.T("Models.Fine"); var n = new Node3D(); bool was = Scratch; Scratch = true; try { build(n); } finally { Scratch = was; }
        var by = new Dictionary<Material, (List<Vector3> v, List<Vector3> nr, List<Vector2> uv, List<int> ix)>();
        void Visit(Node3D q, Transform3D t)
        {
            if (q is MeshInstance3D { Mesh: { } mesh } mi)
            {
                Thin(mesh); var mat = mi.MaterialOverride; if (!by.TryGetValue(mat, out var o)) by[mat] = o = (new(), new(), new(), new());
                var tm = t; var a = AnnexMesh.RawOf(mesh, ref tm); var nb = tm.Basis.Inverse().Transposed(); int from = o.v.Count;
                foreach (var p in a.V) o.v.Add(tm * p); foreach (var p in a.N) o.nr.Add((nb * p).Normalized());
                if (a.UV is { } u && u.Length == a.V.Length) o.uv.AddRange(u); else for (int i = 0; i < a.V.Length; i++) o.uv.Add(Vector2.Zero);
                if (a.I is { } x) foreach (int i in x) o.ix.Add(from + i); else for (int i = 0; i < a.V.Length; i++) o.ix.Add(from + i);
            }
            foreach (var c in q.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity); foreach (var (m, o) in by) Inst(AnnexMesh.Keep(o.v.ToArray(), o.nr.ToArray(), o.uv.ToArray(), o.ix.ToArray()), m, to).Name = "Fine"; n.Free();
    }

    static readonly Dictionary<(Vector3, float), ArrayMesh> Boxes = new();
    /// <summary>A rounded box for small things: three strips a side (108 triangles, where AnnexMeshX.RoundBox takes 2352), shaded round
    /// at the edges. Anything with more than 2 cm of rounding still gets the full one.</summary>
    internal static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null)
    {
        var h = size / 2; float q = Mathf.Min(round, Mathf.Min(h.X, Mathf.Min(h.Y, h.Z)) * 0.95f); if (q > 0.0201f) return AnnexModels14.RBox(r, at, size, round, m, rot); if (Boxes.TryGetValue((size, q), out var had)) return Inst(had, m, r, at, rot);
        var inner = h - Vector3.One * q; var v = new Vector3[96]; var nr = new Vector3[96]; var uv = new Vector2[96]; var ix = new int[324]; int vn = 0, k = 0;
        foreach (var (n, a, b) in new[] { (Vector3.Up, Vector3.Right, Vector3.Back), (Vector3.Down, Vector3.Right, Vector3.Forward), (Vector3.Back, Vector3.Right, Vector3.Down), (Vector3.Forward, Vector3.Left, Vector3.Down), (Vector3.Right, Vector3.Forward, Vector3.Down), (Vector3.Left, Vector3.Back, Vector3.Down) })
        {
            int from = vn; float ha = Mathf.Abs(h.Dot(a)), hb = Mathf.Abs(h.Dot(b)), hn = Mathf.Abs(h.Dot(n)); float[] ga = { -ha, -ha + q, ha - q, ha }, gb = { -hb, -hb + q, hb - q, hb };
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) { var p = n * hn + a * ga[i] + b * gb[j]; var c = p.Clamp(-inner, inner); var d = (p - c).Normalized(); var g = c + d * q; v[vn] = g; nr[vn] = d; uv[vn++] = new Vector2(g.Dot(a), g.Dot(b)); }
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { int o = from + i * 4 + j; bool flip = (v[o + 4] - v[o]).Cross(v[o + 5] - v[o]).Dot(n) > 0; foreach (int e in flip ? new[] { o, o + 5, o + 4, o, o + 1, o + 5 } : new[] { o, o + 4, o + 5, o, o + 5, o + 1 }) ix[k++] = e; }
        }
        var mesh = AnnexMesh.Keep(v, nr, uv, ix); Boxes[(size, q)] = mesh; return Inst(mesh, m, r, at, rot);
    }

    /// <summary>Rivets and rings a few millimetres across don't need a full ball's or hoop's worth of triangles.</summary>
    static void Thin(Mesh m)
    {
        if (m is SphereMesh { RadialSegments: <= 20 } s && s.Radius < 0.03f) { s.RadialSegments = s.Radius < 0.012f ? 10 : 14; s.Rings = s.Radius < 0.012f ? 5 : 7; }
        else if (m is TorusMesh t) { float w = (t.OuterRadius - t.InnerRadius) / 2, q = (t.OuterRadius + t.InnerRadius) / 2; if (w < 0.012f) t.RingSegments = 6; if (q < 0.05f) t.Rings = 20; else if (q > 0.12f) t.Rings = 48; }
    }

    /// <summary>A point on an ellipsoid: yaw 0 is its front (-z), 90 its +x side; pitch up. Degrees. k: how far out (1 = on it).</summary>
    internal static Vector3 Ell(Vector3 c, Vector3 rad, float yaw, float pitch, float k = 1) { float a = Mathf.DegToRad(yaw), b = Mathf.DegToRad(pitch); return c + new Vector3(rad.X * Mathf.Sin(a) * Mathf.Cos(b), rad.Y * Mathf.Sin(b), -rad.Z * Mathf.Cos(a) * Mathf.Cos(b)) * k; }
    /// <summary>A line laid over an ellipsoid through (yaw, pitch) points.</summary>
    internal static void Over(Node3D n, Vector3 c, Vector3 rad, float w, Material m, params (float yaw, float pitch)[] p) { var v = new List<Vector3>(); for (int i = 0; i + 1 < p.Length; i++) for (int j = 0; j < 4; j++) v.Add(Ell(c, rad, Mathf.Lerp(p[i].yaw, p[i + 1].yaw, j / 4f), Mathf.Lerp(p[i].pitch, p[i + 1].pitch, j / 4f))); v.Add(Ell(c, rad, p[^1].yaw, p[^1].pitch)); Tube(n, v, _ => w, m, Math.Max(6, v.Count * 2), 6); }
    /// <summary>Stitches across a seam from a to b, each lying along 'across'.</summary>
    internal static void Stitches(Node3D n, Vector3 a, Vector3 b, Vector3 across, int count, float w, Material m) { for (int i = 0; i < count; i++) { var p = a.Lerp(b, (i + 0.5f) / count); var o = across * (i % 2 == 0 ? 1 : 0.8f) / 2 + (b - a) / count * 0.18f * (i % 2 * 2 - 1); Rod(n, p - o, p + o, w, m); } }
    /// <summary>Rows of writing on something facing -z.</summary>
    internal static void Lines(Node3D n, Vector3 at, float w, int rows, float dy, Material m, int seed = 1, float t = 0.0008f) { var g = new Random(seed); for (int i = 0; i < rows; i++) { float l = w * (0.55f + 0.45f * (float)g.NextDouble()); Box(n, at + V((w - l) / 2, -i * dy, 0.00075f), V(l, dy * 0.36f, t + 0.0015f), m); } }
    /// <summary>The same, on something lying flat (top at at.Y).</summary>
    internal static void LinesFlat(Node3D n, Vector3 at, float w, int rows, float dz, Material m, int seed = 1) { var g = new Random(seed); for (int i = 0; i < rows; i++) { float l = w * (0.55f + 0.45f * (float)g.NextDouble()); Box(n, at + V((w - l) / 2 * -1, -0.0006f, i * dz), V(l, 0.002f, dz * 0.36f), m); } }
    internal static void BoltZ(Node3D n, Vector3 at, float r, Material m) => Cyl(n, at, r, r * 0.8f, m, V(90, 0, 0), 6);
    internal static void BoltX(Node3D n, Vector3 at, float r, Material m) => Cyl(n, at, r, r * 0.8f, m, V(0, 0, 90), 6);
    internal static void BoltY(Node3D n, Vector3 at, float r, Material m) => Cyl(n, at, r, r * 0.8f, m, null, 6);

    static readonly bool Off = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nofine") >= 0;   // (test: the frame rate without it)
    public static void Detail(string name, Node3D r)
    {
        if (Off) return;
        switch (name)
        {
            case "doll136_0": Doll(r, 0.2f, 0); return;
            case "doll136_1": Doll(r, 0.28f, 1); return;
            case "doll136_2": Doll(r, 0.15f, 2); return;
            case "doll136_3": Doll(r, 0.24f, 3); return;
            case "doll136_4": Doll(r, 0.12f, 4); return;
            case "case136": Case136(r); return;
            case "figure136": Figure136(r); return;
            case "princess137": Princess(r); return;
            case "bear137": Bear(r); return;
            case "soldier137": Soldier(r); return;
            case "train137": Train(r); return;
            case "duck137": Duck(r); return;
            case "toyprincess137": Princess((Node3D)r.GetChild(0)); return;
            case "toybear137": Bear((Node3D)r.GetChild(0)); return;
            case "toysoldier137": Soldier((Node3D)r.GetChild(0)); return;
            case "toytrain137": Train((Node3D)r.GetChild(0)); return;
            case "toyduck137": Duck((Node3D)r.GetChild(0)); return;
            case "brush137": Brush(r); return;
            case "bin137": Bin(r); return;
            case "meadow137_0": Meadow(r, 0); return;
            case "meadow137_1": Meadow(r, 1); return;
            case "teaparty137": TeaParty(r); return;
            case "oldman138": OldMan(r); return;
            case "stand138": Stand(r); return;
            case "bag138": Bag(r); return;
            case "sarcophagus138": Sarcophagus(r); return;
            case "photos138": Photos(r); return;
            case "terminal139": Terminal(r); return;
            case "leymap139": LeyMap(r); return;
            case "crack139": Crack(r); return;
            case "book140": Tome(r, true); return;
            case "copy140": Tome(r, false); return;
            case "lid140": Lid(r); return;
            case "case140": SealCase(r); return;
            case "burntray140": BurnTray(r); return;
            case "relics140": Relics(r); return;
            case "carving140": Carving(r); return;
            case "mask140": Mask(r, false); return;
            case "mask140b": Mask(r, true); return;
            case "spear140": Spear(r); return;
            case "staff140": Staff(r); return;
            case "robe140": Robe(r); return;
        }
        AnnexModels17b.Detail(name, r);
    }

    // ---------------------------------------------------------------- 136

    static void Doll(Node3D r, float u, int k) => On(r, "Doll", n =>
    {
        var thread = k == 2 ? C(0.2f, 0.17f, 0.13f, 1) : C(0.78f, 0.7f, 0.54f, 1); var dark = C(0.09f, 0.07f, 0.06f, 1f); var patch = C(0.36f - k * 0.03f, 0.24f + k * 0.02f, 0.18f + k * 0.03f, 1f); float hx = 0.01f * (k - 2);
        // the hem, turned up and sewn
        for (int i = 0; i < 18; i++) { float a = i * Mathf.Tau / 18; Rod(n, V(Mathf.Cos(a) * 0.206f, 0.305f, Mathf.Sin(a) * 0.206f) * u, V(Mathf.Cos(a + 0.16f) * 0.206f, 0.309f, Mathf.Sin(a + 0.16f) * 0.206f) * u, 0.005f * u, thread); }
        // a cord round the middle, knotted, its ends hanging
        Torus(n, V(0, 0.5f, 0) * u, 0.152f * u, 0.0105f * u, thread); Ball(n, V(0.03f, 0.5f, -0.158f) * u, 0.018f * u, thread); foreach (int s in new[] { -1, 1 }) Rod(n, V(0.03f, 0.495f, -0.16f) * u, V(0.03f + s * 0.018f, 0.41f - s * 0.012f, -0.186f) * u, 0.007f * u, thread);
        // a patch, and the seam down the back
        var at = V(k % 2 == 0 ? -0.075f : 0.08f, 0.38f, -0.176f) * u; var tilt = V(14, k % 2 == 0 ? 22 : -24, k * 7 - 12); Box(n, at, V(0.075f, 0.07f, 0.008f) * u, patch, tilt); foreach (int s in new[] { -1, 1 }) for (int i = -1; i <= 1; i++) Box(n, at + V(s * 0.036f, i * 0.022f, -0.006f - s * (k % 2 == 0 ? -1 : 1) * 0.0145f) * u, V(0.02f, 0.005f, 0.006f) * u, thread, tilt);
        Stitches(n, V(0, 0.32f, 0.203f) * u, V(0, 0.64f, 0.168f) * u, V(0.045f, 0, 0) * u, 7, 0.0045f * u, dark);
        // fingers, a nose, ears, and the nail lines somebody pressed in for brows
        foreach (int s in new[] { -1, 1 })
        {
            var h = V(s * (0.27f + k * 0.012f), 0.4f, -0.03f - k * 0.02f); for (int f = -1; f <= 1; f++) Rod(n, (h + V(f * 0.017f, -0.025f, -0.01f)) * u, (h + V(f * 0.024f, -0.066f, -0.022f)) * u, 0.0125f * u, Body(k), 0.009f * u); Rod(n, (h + V(-s * 0.03f, -0.008f, -0.02f)) * u, (h + V(-s * 0.05f, -0.038f, -0.04f)) * u, 0.0115f * u, Body(k), 0.008f * u);
            Ball(n, V(s * 0.116f + hx, 0.88f, 0.005f) * u, 0.024f * u, Body(k), V(0.55f, 1.1f, 0.9f)); Rod(n, V(s * 0.022f + hx, 0.932f, -0.114f) * u, V(s * 0.068f + hx, 0.938f - s * k * 0.003f, -0.1f) * u, 0.006f * u, dark);
            Ball(n, V(s * 0.166f, 0.665f, 0) * u, 0.05f * u, Body(k)); Torus(n, V(s * 0.087f, 0.09f, -0.001f) * u, 0.053f * u, 0.006f * u, thread); // tied at the ankle
        }
        Ball(n, V(hx, 0.868f, -0.124f) * u, 0.016f * u, Body(k), V(0.85f, 1.2f, 0.9f));
        if (k is 1 or 4) for (int i = 0; i < 3; i++) Cyl(n, V(0, 0.47f + i * 0.06f + (i > 0 ? 0.02f : -0.03f), -0.157f - (i == 0 ? 0.013f : 0)) * u, 0.013f * u, 0.009f * u, thread, V(90, 0, 0), 12);
        if (k is 0 or 2) { var c = V(hx, 0.88f, 0) * u; var e = V(0.1205f, 0.1415f, 0.1245f) * u; Over(n, c, e, 0.0028f * u, dark, (28, 38), (33, 24), (24, 12), (35, -4)); Over(n, c, e, 0.0022f * u, dark, (33, 24), (46, 18), (52, 8)); }   // it has been dropped before
    });
    static Material Body(int k) => k switch { 0 => C(0.5f, 0.31f, 0.22f, 0.98f), 1 => C(0.45f, 0.32f, 0.19f, 0.95f), 2 => C(0.36f, 0.37f, 0.38f, 0.7f, 0.25f), 3 => C(0.56f, 0.48f, 0.35f, 1f), _ => C(0.66f, 0.62f, 0.55f, 0.98f) };

    static void Case136(Node3D r) => On(r, "", n =>
    {
        // bolts round the glove port, a gasket under the lid, hinges and the hasp for the lock, feet
        for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; BoltX(n, V(0.268f, 1.02f + Mathf.Sin(a) * 0.112f, Mathf.Cos(a) * 0.112f), 0.0065f, Steel); } var folds = C(0.12f, 0.12f, 0.13f, 1); for (int i = 0; i < 6; i++) { float a = i * Mathf.Pi / 6; Rod(n, V(0.2695f, 1.02f + Mathf.Sin(a) * 0.07f, Mathf.Cos(a) * 0.07f), V(0.2705f, 1.02f - Mathf.Sin(a) * 0.07f, -Mathf.Cos(a) * 0.07f), 0.0028f, folds); }
        foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.2425f, 1.3105f, 0), V(0.004f, 0.006f, 0.476f), Dark); Box(n, V(0, 1.3105f, s * 0.2425f), V(0.476f, 0.006f, 0.004f), Dark); Cyl(n, V(s * 0.15f, 1.315f, 0.266f), 0.009f, 0.07f, Steel, V(0, 0, 90), 14); RBox(n, V(s * 0.15f, 1.293f, 0.2595f), V(0.06f, 0.035f, 0.004f), 0.001f, Steel); foreach (int t in new[] { -1, 1 }) { Cyl(n, V(s * 0.48f, 0.012f, t * 0.33f), 0.034f, 0.024f, Dark, null, 16); BoltY(n, V(s * 0.244f, 0.8195f, t * 0.244f), 0.0075f, Steel); BoltY(n, V(s * 0.5f, 0.797f, t * 0.35f), 0.008f, Dark); } }
        RBox(n, V(0, 1.313f, -0.2655f), V(0.036f, 0.045f, 0.004f), 0.001f, Steel); Cyl(n, V(0, 1.262f, -0.2805f), 0.0065f, 0.002f, Dark, V(90, 0, 0), 14); Box(n, V(0, 1.254f, -0.2806f), V(0.004f, 0.01f, 0.0015f), Dark);
        // the paper has been written on, and there's the pen; the tag
        var q = new Node3D { Position = V(-0.4f, 0.7989f, -0.2f), RotationDegrees = V(0, 12, 0) }; n.AddChild(q); LinesFlat(q, V(0, 0, -0.12f), 0.17f, 14, 0.017f, Dark, 136); Rod(q, V(0.05f, 0.0045f, 0.1f), V(0.085f, 0.0045f, -0.03f), 0.0042f, C(0.1f, 0.14f, 0.3f, 0.6f)); Rod(q, V(0.085f, 0.0045f, -0.03f), V(0.088f, 0.0035f, -0.042f), 0.003f, Steel, 0.0006f);
        var g = new Node3D { Position = V(0.42f, 0.7993f, -0.25f), RotationDegrees = V(0, -8, 0) }; n.AddChild(g); LinesFlat(g, V(0, 0, -0.02f), 0.09f, 3, 0.018f, Dark, 7); RBox(n, V(0, 0.873f, -0.2565f), V(0.13f, 0.035f, 0.003f), 0.001f, C(0.75f, 0.74f, 0.68f, 0.9f)); Lines(n, V(0, 0.882f, -0.2585f), 0.1f, 2, 0.015f, Dark, 3);
    });

    static void Figure136(Node3D r)
    {
        var sack = C(0.48f, 0.4f, 0.28f, 1f); var dark = C(0.05f, 0.04f, 0.035f, 1f); var clay = C(0.38f, 0.24f, 0.18f, 1f); var thread = C(0.7f, 0.62f, 0.46f, 1f); var bone = C(0.62f, 0.55f, 0.44f, 1f);
        float W(float y) => y < 0.6f ? Mathf.Lerp(0.33f, 0.27f, (y - 0.1f) / 0.5f) : y < 1.05f ? Mathf.Lerp(0.27f, 0.2f, (y - 0.6f) / 0.45f) : Mathf.Lerp(0.2f, 0.24f, (y - 1.05f) / 0.33f); Vector3 S(float deg, float y, float o = 0.004f) { float a = Mathf.DegToRad(deg); return V(Mathf.Sin(a) * (W(y) + o), y, -Mathf.Cos(a) * (W(y) + o)); }
        On(r, "", n =>
        {
            // patches on patches, each sewn on by somebody in a hurry
            var g = new Random(1360); foreach (var (d, y, w, h, m) in new[] { (-48f, 0.42f, 34f, 0.17f, 0), (62f, 0.72f, 40f, 0.2f, 1), (150f, 0.5f, 42f, 0.24f, 0), (-120f, 0.88f, 46f, 0.18f, 1), (28f, 0.24f, 26f, 0.13f, 1), (200f, 1.18f, 36f, 0.16f, 1) })
            {
                var pm = m == 0 ? C(0.4f, 0.3f, 0.21f, 1f) : C(0.44f, 0.42f, 0.36f, 1f); const int K = 5; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); Vector3 P(int i, int j) => S(d + w * (i / (float)K - 0.5f), y + h * (j / (float)K - 0.5f), 0.006f + 0.003f * ((i * 7 + j * 5) % 3) / 2f);
                for (int i = 0; i < K; i++) for (int j = 0; j < K; j++) foreach (var v in new[] { P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j), P(i + 1, j + 1), P(i, j + 1) }) st.AddVertex(v); st.GenerateNormals(); Inst(st.Commit(), AnnexModels7.TwoSided(pm), n);
                for (int i = 0; i < 7; i++) { float t = (i + 0.5f) / 7; foreach (int e in new[] { -1, 1 }) { float x = d + w * (t - 0.5f), yy = y + e * h * 0.5f; Rod(n, S(x, yy - 0.016f, 0.011f), S(x + (float)g.NextDouble() * 3 - 1.5f, yy + 0.016f, 0.011f), 0.0032f, thread); float xe = d + e * w * 0.5f, ye = y + h * (t - 0.5f); Rod(n, S(xe - 3.2f, ye, 0.011f), S(xe + 3.2f, ye + (float)g.NextDouble() * 0.01f, 0.011f), 0.0032f, thread); } }
            }
            // a rope for a belt, with things tied to it: knuckles, beads, a doll's arm
            for (int j = 0; j < 2; j++) { var p = new Vector3[41]; for (int i = 0; i <= 40; i++) p[i] = S(i * 9, 1.03f + j * 0.022f + 0.008f * Mathf.Sin(i * 0.9f + j), 0.012f); Tube(n, p, _ => 0.0125f, sack, 80, 7); }
            foreach (var (d, l) in new[] { (-35f, 0.2f), (-12f, 0.3f), (18f, 0.24f), (44f, 0.34f), (80f, 0.22f), (-75f, 0.27f) }) { Rod(n, S(d, 1.03f, 0.024f), S(d + 2, 1.03f - l, 0.03f), 0.004f, dark); int kk = (int)(d + 100) % 3; if (kk == 0) { Rod(n, S(d + 2, 1.03f - l, 0.03f), S(d + 4, 0.97f - l, 0.034f), 0.012f, bone, 0.009f); Ball(n, S(d + 4, 0.965f - l, 0.034f), 0.014f, bone); } else for (int i = 0; i < kk + 1; i++) Ball(n, S(d + 2, 1.02f - l + i * 0.03f, 0.03f), 0.0135f, i % 2 == 0 ? clay : bone); }
            // the hem is black with whatever it drags through; loose threads
            for (int i = 0; i < 30; i++) { float d = i * 12 + (float)g.NextDouble() * 6; Tube(n, new[] { S(d, 0.1f, 0.002f), S(d + 1, 0.17f + (float)g.NextDouble() * 0.06f, 0.003f), S(d + 1.5f, 0.24f + (float)g.NextDouble() * 0.13f, 0.001f) }, t => 0.011f * (1 - t) + 0.001f, C(0.24f, 0.19f, 0.13f, 1f), 6, 6); }
            Torus(n, V(0, 1.515f, 0), 0.11f, 0.02f, sack); for (int i = 0; i < 14; i++) { float a = i * Mathf.Tau / 14; Rod(n, V(Mathf.Cos(a) * 0.115f, 1.535f, Mathf.Sin(a) * 0.115f), V(Mathf.Cos(a + 0.1f) * 0.15f, 1.488f, Mathf.Sin(a + 0.1f) * 0.15f), 0.0035f, thread); }
        });
        On(r, "Head", h =>
        {
            // dried clay: cracks from the eyes and the crown, thumb marks, a nose pinched up and broken off, lids
            var c = Vector3.Zero; var e = V(0.1725f, 0.2145f, 0.182f); Over(h, c, e, 0.0032f, dark, (-24, 24), (-30, 38), (-20, 50), (-28, 66)); Over(h, c, e, 0.0025f, dark, (-30, 38), (-44, 42), (-52, 52)); Over(h, c, e, 0.003f, dark, (30, 26), (42, 34), (38, 50)); Over(h, c, e, 0.0024f, dark, (42, 34), (58, 30), (66, 18)); Over(h, c, e, 0.0026f, dark, (4, 34), (-3, 48), (6, 60));
            foreach (int s in new[] { -1, 1 }) { Tube(h, new[] { V(s * 0.018f, 0.064f, -0.166f), V(s * 0.07f, 0.096f, -0.171f), V(s * 0.122f, 0.066f, -0.144f) }, _ => 0.012f, clay, 14, 10); Tube(h, new[] { V(s * 0.02f, 0.02f, -0.172f), V(s * 0.07f, -0.006f, -0.174f), V(s * 0.12f, 0.022f, -0.146f) }, _ => 0.0095f, clay, 14, 10); Ball(h, V(s * 0.069f, 0.045f, -0.1802f), 0.009f, dark, V(1, 1, 0.3f)); Ball(h, V(s * 0.165f, 0.0f, 0.01f), 0.04f, clay, V(0.5f, 1.2f, 0.9f)); Ball(h, V(s * 0.013f, -0.036f, -0.1855f), 0.007f, dark, V(1, 1.2f, 0.4f)); }
            Ball(h, V(0, -0.016f, -0.174f), 0.021f, clay, V(1, 1.5f, 0.9f));
            // threads from lip to lip where it was sewn shut, and has torn
            for (int i = 0; i < 6; i++) { float t = (i - 2.5f) / 2.9f; float z = -0.183f + t * t * 0.055f; Tube(h, new[] { V(t * 0.125f, -0.09f + t * t * 0.05f, z), V(t * 0.128f, -0.112f + t * t * 0.05f, z - 0.004f), V(t * 0.131f + 0.004f * (i % 3 - 1), -0.15f - i % 2 * 0.045f + t * t * 0.05f, z + 0.004f) }, _ => 0.0022f, thread, 8, 5); }
        });
        foreach (int s in new[] { -1, 1 }) On(r, s < 0 ? "ArmL" : "ArmR", a =>
        {
            // a thumb, knuckles, nails like splinters, and the coils the arm was rolled from
            BallHi(a, V(s * 0.002f, 0.012f, 0), 0.08f, C(0.56f, 0.48f, 0.35f, 1f), V(1.05f, 0.95f, 1)); Tube(a, new[] { V(s * 0.06f, -0.5f, -0.4f), V(s * 0.03f, -0.53f, -0.48f), V(s * 0.035f, -0.58f, -0.52f) }, t => 0.0135f - 0.006f * t, clay, 8, 7); for (int f = 0; f < 4; f++) { Ball(a, V(s * 0.1f + (f - 1.5f) * 0.034f, -0.55f, -0.54f), 0.0135f, clay); Rod(a, V(s * 0.1f + (f - 1.5f) * 0.04f, -0.64f, -0.6f), V(s * 0.1f + (f - 1.5f) * 0.042f, -0.675f, -0.612f), 0.006f, dark, 0.0012f); }
            foreach (var (p, w) in new[] { (V(s * 0.158f, -0.325f, -0.128f), 0.049f), (V(s * 0.143f, -0.4f, -0.215f), 0.047f), (V(s * 0.122f, -0.465f, -0.31f), 0.044f) }) Torus(a, p, w, 0.0045f, clay, V(48, 0, s * 8)); Torus(a, V(s * 0.16f, -0.305f, -0.107f), 0.088f, 0.009f, sack, V(30, 0, 0));
        });
    }

    // ---------------------------------------------------------------- 137

    static void Princess(Node3D r)
    {
        var trim = C(0.88f, 0.78f, 0.82f, 0.85f); var gold = Brass; var pink = C(0.5f, 0.2f, 0.36f, 0.9f); var skin = C(0.86f, 0.68f, 0.58f, 0.75f); var hair = C(0.66f, 0.48f, 0.19f, 0.85f); var gem = C(0.65f, 0.15f, 0.3f, 0.3f);
        On(r, "", n =>
        {
            for (int i = 0; i < 40; i++) { float a = i * Mathf.Tau / 40; Ball(n, V(Mathf.Cos(a) * 0.532f, 0.04f, Mathf.Sin(a) * 0.532f), 0.042f, trim, V(1, 0.75f, 0.45f)); }   // lace at the hem
            for (int i = 0; i < 8; i++) { float a = (i + 0.5f) * Mathf.Tau / 8; var c = V(Mathf.Cos(a) * 0.445f, 0.43f, Mathf.Sin(a) * 0.445f); var side = V(-Mathf.Sin(a), 0, Mathf.Cos(a)); foreach (int s in new[] { -1, 1 }) { Ball(n, c + side * s * 0.036f + V(0, 0.006f, 0), 0.03f, pink, V(0.8f, 0.6f, 0.8f)); Rod(n, c, c + side * s * 0.03f + V(Mathf.Cos(a) * 0.022f, -0.085f, Mathf.Sin(a) * 0.022f), 0.009f, pink, 0.013f); } Ball(n, c + V(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.01f, 0.016f, gem); }
            // the bodice laced up the front, a heart at the neck, embroidered sprigs on the skirt
            for (int i = 0; i < 5; i++) { float y = 1.08f + i * 0.055f, z = -Mathf.Lerp(0.143f, 0.182f, i / 4f); foreach (int s in new[] { -1, 1 }) { Rod(n, V(s * -0.028f, y, z), V(s * 0.028f, y + 0.045f, z - 0.007f), 0.0038f, trim); Ball(n, V(s * 0.03f, y, z + 0.003f), 0.005f, gold); } } Tube(n, new[] { V(-0.085f, 1.41f, -0.055f), V(-0.05f, 1.385f, -0.125f), V(0, 1.365f, -0.16f), V(0.05f, 1.385f, -0.125f), V(0.085f, 1.41f, -0.055f) }, _ => 0.004f, gold, 20, 6); foreach (int s in new[] { -1, 1 }) Ball(n, V(s * 0.009f, 1.35f, -0.176f), 0.0125f, gem); Cyl(n, V(0, 1.336f, -0.176f), 0.001f, 0.022f, gem, null, 10, 0.017f);
            for (int i = 0; i < 16; i++) { float a = (i + 0.5f) * Mathf.Tau / 16; Vector3 Q(float da, float y) { float w = Mathf.Lerp(0.54f, 0.44f, (y - 0.08f) / 0.34f) + 0.004f; return V(Mathf.Cos(a + da) * w, y, Mathf.Sin(a + da) * w); } Tube(n, new[] { Q(-0.05f, 0.15f), Q(0.01f, 0.21f), Q(0.05f, 0.29f) }, _ => 0.0035f, C(0.3f, 0.42f, 0.24f, 0.9f), 8, 5); Ball(n, Q(0.05f, 0.3f), 0.0145f, trim, V(1, 1, 1)); foreach (var (d, y) in new[] { (-0.035f, 0.21f), (0.055f, 0.23f) }) Ball(n, Q(d, y), 0.0095f, C(0.8f, 0.62f, 0.3f, 0.8f)); }
            Tube(n, new[] { V(0, 1.4f, 0.115f), V(0, 1.2f, 0.17f), V(0, 1.03f, 0.14f) }, _ => 0.006f, pink, 10, 6); foreach (int s in new[] { -1, 1 }) { Ball(n, V(s * 0.07f, 1.03f, 0.165f), 0.06f, trim, V(1.1f, 0.7f, 0.5f)); Tube(n, new[] { V(s * 0.015f, 1.02f, 0.165f), V(s * 0.05f, 0.85f, 0.29f), V(s * 0.07f, 0.68f, 0.375f) }, t => 0.012f + 0.012f * t, trim, 10, 7); }   // the sash, tied behind
        });
        foreach (int s in new[] { -1, 1 }) On(r, s < 0 ? "ArmL" : "ArmR", a => { Torus(a, V(s * 0.03f, -0.085f, 0), 0.05f, 0.012f, trim, V(0, 0, s * 14)); for (int f = 0; f < 4; f++) Rod(a, V(s * 0.05f + (f - 1.5f) * 0.012f, -0.487f, -0.232f), V(s * 0.05f + (f - 1.5f) * 0.0135f, -0.494f, -0.262f + Mathf.Abs(f - 1.5f) * 0.005f), 0.0062f, skin, 0.0045f); Rod(a, V(s * 0.03f, -0.475f, -0.2f), V(s * 0.018f, -0.485f, -0.228f), 0.007f, skin, 0.005f); Torus(a, V(s * 0.053f, -0.456f, -0.164f), 0.0275f, 0.004f, gold, V(48, 0, 0)); for (int i = 0; i < 5; i++) { float q = i * Mathf.Tau / 5; Ball(a, V(s * 0.02f + Mathf.Cos(q) * 0.083f, -0.015f, Mathf.Sin(q) * 0.083f), 0.0085f, gold); } });
        On(r, "Head", h =>
        {
            foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 5; i++) Rod(h, V(s * (0.026f + i * 0.0095f), 0.029f + (i is 0 or 4 ? -0.006f : 0), -0.124f + i * 0.0022f), V(s * (0.023f + i * 0.0125f), 0.042f + (i is 0 or 4 ? -0.006f : 0), -0.134f + i * 0.0026f), 0.0013f, Dark); Tube(h, new[] { V(s * 0.021f, 0.025f, -0.1265f), V(s * 0.043f, 0.034f, -0.1275f), V(s * 0.066f, 0.022f, -0.1165f) }, _ => 0.0025f, Dark, 10, 6); Ball(h, V(s * 0.0405f, 0.0165f, -0.1345f), 0.0028f, C(1, 1, 1, 0.3f)); Ball(h, V(s * 0.121f, -0.05f, -0.018f), 0.0085f, gold); Ball(h, V(s * 0.122f, -0.066f, -0.018f), 0.0065f, gem, V(1, 1.4f, 1)); Torus(h, V(s * 0.142f, -0.3f, 0.018f), 0.034f, 0.0085f, C(0.5f, 0.2f, 0.36f, 0.9f)); }
            for (int i = 0; i < 13; i++) { float y = -64 + i * 10.7f; Tube(h, new[] { V(0, 0.171f, 0.01f), Ell(V(0, 0.03f, 0.02f), V(0.137f, 0.144f, 0.1305f), 180 + y * 1.35f, 48), Ell(V(0, 0.03f, 0.02f), V(0.138f, 0.145f, 0.132f), 180 + y * 1.35f, 5), Ell(V(0, 0.03f, 0.02f), V(0.128f, 0.14f, 0.125f), 180 + y * 1.3f, -30) }, _ => 0.0036f, hair, 16, 5); }   // brushed, a hundred strokes
            Ball(h, V(0, -0.0765f, -0.1215f), 0.008f, C(0.75f, 0.26f, 0.3f, 0.6f), V(1.6f, 0.7f, 0.6f));
        });
    }

    static void Bear(Node3D r)
    {
        var fur = C(0.29f, 0.18f, 0.1f, 1f); var pale = C(0.6f, 0.45f, 0.29f, 1f); var thread = C(0.76f, 0.68f, 0.5f, 1f); var red = C(0.44f, 0.07f, 0.08f, 0.95f); var dark = C(0.05f, 0.04f, 0.035f, 1f); var fill = C(0.8f, 0.77f, 0.68f, 1f);
        On(r, "Body", n =>
        {
            var c = V(0, 0.98f, 0.18f); var e = V(0.494f, 0.478f, 0.754f); var g = new Random(137); float U() => (float)g.NextDouble();
            // worn plush: tufts lying back along the flanks and over the shoulders
            for (int i = 0; i < 190; i++) { float y = 20 + U() * 320, p = -25 + U() * 105; var a = Ell(c, e, y, p, 0.985f); if (a.Z < -0.35f) a = Ell(V(0, 1.18f, -0.34f), V(0.4f, 0.38f, 0.38f), y, p, 0.985f); var o = (a - (a.Z < -0.35f ? V(0, 1.18f, -0.34f) : c)).Normalized(); Rod(n, a, a + o * 0.022f + V(0, -0.022f, 0.05f + U() * 0.03f), 0.013f, i % 5 == 0 ? pale : fur, 0.002f); }
            // where it's been mended: a patch of checked cloth, and a split the stuffing comes out of
            var pc = C(0.23f, 0.3f, 0.4f, 1f); for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) { var a = Ell(c, e, 100 + i * 8, 2 + j * 11, 1.035f); var o = (a - c).Normalized(); var bx = Box(n, a, V(0.022f, 0.093f, 0.108f), (i + j) % 2 == 0 ? pc : C(0.46f, 0.42f, 0.36f, 1f)); bx.Basis = Basis.LookingAt(V(0, 0, 1), o) * new Basis(Vector3.Forward, Mathf.Pi / 2); }
            for (int i = 0; i < 5; i++) foreach (int s in new[] { -1, 1 }) { var a = Ell(c, e, 96 + i * 8, s < 0 ? -5 : 41, 1.055f); Rod(n, a + V(0, -0.03f, 0), a + V(0, 0.03f, 0), 0.0075f, thread); }
            for (int i = 0; i < 9; i++) Blob(n, Ell(c, e, -112 - i * 3.2f, 18 + 5 * Mathf.Sin(i), 1.0f), 0.034f + 0.016f * U(), fill, V(1, 1, 1), i, 0.3f, 7, 9); for (int i = 0; i < 6; i++) { float y = -108 - i * 6; Rod(n, Ell(c, e, y, 9, 1.02f), Ell(c, e, y - 3, 30, 1.02f), 0.0075f, thread); }
            // the ribbon's bow, and the tag nobody has cut off
            foreach (int s in new[] { -1, 1 }) { Blob(n, V(s * 0.11f, 1.03f, -0.775f), 0.085f, red, V(1.25f, 0.75f, 0.4f), 5, 0.08f, 10, 14); Tube(n, new[] { V(s * 0.02f, 1.0f, -0.77f), V(s * 0.09f, 0.88f, -0.79f), V(s * 0.12f, 0.74f, -0.75f) }, t => 0.024f + 0.012f * t, red, 10, 8); } Ball(n, V(0, 1.02f, -0.79f), 0.045f, red);
            var tag = Box(n, V(0.37f, 0.72f, 0.74f), V(0.09f, 0.14f, 0.006f), fill, V(12, -35, 8)); for (int i = 0; i < 4; i++) Box(n, tag.Position + V(0.003f, 0.04f - i * 0.023f, 0.006f) , V(0.055f, 0.008f, 0.003f), dark, V(12, -35, 8));
        });
        foreach (var l in new[] { "LegFL", "LegFR", "LegBL", "LegBR" }) On(r, l, n => { Torus(n, V(0, -0.655f, -0.005f), 0.139f, 0.013f, fur, V(-4, 0, 0)); for (int i = 0; i < 14; i++) { float a = i * Mathf.Tau / 14; Rod(n, V(Mathf.Cos(a) * 0.137f, -0.68f, Mathf.Sin(a) * 0.137f - 0.005f), V(Mathf.Cos(a) * 0.146f, -0.63f, Mathf.Sin(a) * 0.146f - 0.005f), 0.005f, thread); } for (int i = 0; i < 4; i++) Ball(n, V(-0.082f + i * 0.0545f, -0.765f, -0.2f), 0.036f, fur, V(0.8f, 0.8f, 1.1f)); });
        On(r, "Head", h =>
        {
            foreach (int s in new[] { -1, 1 }) { var q = new Node3D { Position = V(s * 0.105f, 0.065f, -0.238f), RotationDegrees = V(78, s * -20, 0) }; h.AddChild(q); Torus(q, V(0, -0.0085f, 0), 0.029f, 0.0045f, dark); for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + 0.78f; Cyl(q, V(Mathf.Cos(a) * 0.01f, -0.0105f, Mathf.Sin(a) * 0.01f), 0.0036f, 0.002f, fill, null, 8); } Rod(q, V(-0.01f, -0.0125f, -0.01f), V(0.01f, -0.0125f, 0.01f), 0.0026f, thread); Rod(q, V(0.01f, -0.0135f, -0.01f), V(-0.01f, -0.0135f, 0.01f), 0.0026f, thread);
                for (int i = 0; i < 7; i++) { float a = Mathf.Pi * (i + 0.5f) / 7; Rod(h, V(s * 0.19f + Mathf.Cos(a) * 0.082f, 0.21f + Mathf.Sin(a) * 0.082f, -0.032f), V(s * 0.19f + Mathf.Cos(a) * 0.062f, 0.21f + Mathf.Sin(a) * 0.062f, -0.045f), 0.0045f, thread); } Over(h, Vector3.Zero, V(0.278f, 0.265f, 0.278f), 0.016f, fur, (s * 10, 21), (s * 24, 30), (s * 38, 26)); }
            Tube(h, new[] { V(0, -0.035f, -0.412f), V(0, -0.075f, -0.415f), V(0, -0.125f, -0.4f) }, _ => 0.006f, dark, 8, 6); foreach (int s in new[] { -1, 1 }) Tube(h, new[] { V(0, -0.115f, -0.405f), V(s * 0.05f, -0.135f, -0.385f), V(s * 0.1f, -0.11f, -0.33f) }, _ => 0.006f, dark, 10, 6); Ball(h, V(-0.02f, 0.015f, -0.435f), 0.01f, C(0.5f, 0.48f, 0.45f, 0.3f), V(1.4f, 0.7f, 0.5f)); Over(h, Vector3.Zero, V(0.272f, 0.26f, 0.272f), 0.007f, thread, (0, 20), (0, 50), (0, 88)); var g = new Random(3); for (int i = 0; i < 60; i++) { float y = 40 + (float)g.NextDouble() * 280, p = -40 + (float)g.NextDouble() * 110; var a = Ell(Vector3.Zero, V(0.266f, 0.253f, 0.266f), y, p, 0.98f); Rod(h, a, a * 1.06f + V(0, -0.012f, 0.03f), 0.01f, fur, 0.0015f); }
        });
        On(r, "Jaw", j => { Ball(j, V(0, 0.012f, -0.12f), 0.075f, C(0.42f, 0.13f, 0.13f, 0.9f), V(0.75f, 0.25f, 1.15f)); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Cyl(j, V(s * 0.072f, 0.022f, -0.17f + i * 0.035f), 0.0075f, 0.034f, C(0.9f, 0.86f, 0.74f, 0.5f), null, 8, 0.001f); });
    }

    static void Soldier(Node3D r)
    {
        var g = C(0.2f, 0.3f, 0.15f, 0.62f); var gd = C(0.13f, 0.2f, 0.1f, 0.7f); var hi = C(0.26f, 0.38f, 0.2f, 0.6f);
        foreach (int s in new[] { -1, 1 }) On(r, s < 0 ? "LegL" : "LegR", l => { RBox(l, V(s * 0.02f, -0.912f, -0.045f), V(0.12f, 0.02f, 0.3f), 0.006f, hi); for (int i = 0; i < 5; i++) foreach (int k in new[] { -1, 1 }) Rod(l, V(s * 0.02f - k * 0.024f, -0.8f + i * 0.026f, -0.112f + (i == 0 ? -0.02f : i * 0.009f)), V(s * 0.02f + k * 0.024f, -0.782f + i * 0.026f, -0.116f + (i == 0 ? -0.015f : i * 0.009f)), 0.0042f, hi); RBox(l, V(s * 0.1f, -0.2f, -0.005f), V(0.03f, 0.15f, 0.13f), 0.01f, gd); RBox(l, V(s * 0.108f, -0.14f, -0.005f), V(0.03f, 0.045f, 0.138f), 0.008f, g); Ball(l, V(s * 0.015f, -0.43f, -0.07f), 0.055f, gd, V(0.95f, 1.1f, 0.6f)); Tube(l, new[] { V(s * 0.07f, -0.05f, -0.07f), V(s * 0.05f, -0.35f, -0.082f), V(s * 0.055f, -0.62f, -0.055f) }, _ => 0.004f, hi, 10, 5); foreach (float y in new[] { -0.28f, -0.52f, -0.6f }) Tube(l, new[] { V(-0.075f, y, -0.05f), V(0.01f, y - 0.025f, -0.097f + 0.03f * Mathf.Abs(y + 0.28f)), V(0.085f, y + 0.006f, -0.05f) }, _ => 0.006f, gd, 8, 6); });
        On(r, "", n =>
        {
            // webbing, buttons, a grenade, a canteen, the straps of the pack; and the seam of the mould all the way round
            foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(s * 0.12f, 0.98f, -0.135f), V(s * 0.125f, 1.2f, -0.146f), V(s * 0.12f, 1.42f, -0.105f), V(s * 0.12f, 1.46f, 0.02f), V(s * 0.12f, 1.38f, 0.14f) }, _ => 0.015f, gd, 20, 7); RBox(n, V(s * 0.1f, 1.315f, -0.149f), V(0.114f, 0.035f, 0.012f), 0.004f, hi); Cyl(n, V(s * 0.1f, 1.3f, -0.157f), 0.006f, 0.005f, gd, V(90, 0, 0), 10); RBox(n, V(s * 0.14f, 1.005f, -0.175f), V(0.106f, 0.035f, 0.072f), 0.008f, hi); Tube(n, new[] { V(s * 0.215f, 0.95f, 0.02f), V(s * 0.222f, 1.18f, 0.015f), V(s * 0.215f, 1.38f, 0.01f) }, _ => 0.0035f, hi, 10, 5); for (int i = 0; i < 2; i++) foreach (int k in new[] { -1, 1 }) Rod(n, V(s * 0.292f, 1.325f - i * 0.022f, -0.025f), V(s * 0.292f + 0, 1.31f - i * 0.022f - 0.0f, -0.025f + k * 0.025f), 0.005f, hi); foreach (float x in new[] { 0.09f }) { Torus(n, V(s * x, 1.44f, 0.2f), 0.074f, 0.007f, gd, V(0, 0, 90)); RBox(n, V(s * x, 1.2f, 0.275f), V(0.025f, 0.38f, 0.01f), 0.003f, g); } Tube(n, new[] { V(s * 0.03f, 1.465f, -0.075f), V(s * 0.075f, 1.43f, -0.115f), V(s * 0.03f, 1.4f, -0.132f) }, _ => 0.014f, g, 10, 7); }
            RBox(n, V(0, 0.95f, -0.196f), V(0.055f, 0.05f, 0.012f), 0.005f, hi); Ball(n, V(-0.05f, 1.14f, -0.15f), 0.032f, gd, V(0.9f, 1.2f, 0.9f)); Cyl(n, V(-0.05f, 1.185f, -0.15f), 0.011f, 0.022f, gd, null, 10); Torus(n, V(-0.033f, 1.19f, -0.155f), 0.01f, 0.0025f, hi, V(90, 0, 0)); for (int i = 0; i < 4; i++) Cyl(n, V(0, 1.05f + i * 0.1f, -0.129f), 0.0085f, 0.007f, hi, V(90, 0, 0), 12); Cyl(n, V(0.22f, 0.93f, 0.08f), 0.055f, 0.045f, gd, V(20, 0, 90), 22); Cyl(n, V(0.22f, 0.99f, 0.065f), 0.013f, 0.025f, hi, V(-12, 0, 0), 10); RBox(n, V(0, 1.23f, 0.277f), V(0.15f, 0.12f, 0.028f), 0.01f, gd); Box(n, V(0, 1.27f, 0.293f), V(0.14f, 0.01f, 0.004f), hi);
            for (int f = 0; f < 4; f++) { Tube(n, new[] { V(-0.04f, 1.19f + f * 0.017f, -0.545f + f * 0.003f), V(0.0f, 1.187f + f * 0.017f, -0.571f), V(0.035f, 1.195f + f * 0.017f, -0.545f) }, _ => 0.0095f, g, 8, 7); Tube(n, new[] { V(0.155f, 1.135f + f * 0.016f, -0.27f), V(0.115f, 1.135f + f * 0.016f, -0.318f), V(0.08f, 1.14f + f * 0.016f, -0.29f) }, _ => 0.0095f, g, 8, 7); }
        });
        On(r, "Gun", n => { var k = C(0.1f, 0.105f, 0.1f, 0.7f); for (int i = 0; i < 5; i++) foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.0255f, 0.02f, -0.17f + i * 0.032f), V(0.003f, 0.02f, 0.012f), C(0.03f, 0.03f, 0.03f, 1)); RBox(n, V(0, 0.056f, 0.09f), V(0.016f, 0.03f, 0.03f), 0.004f, k); Box(n, V(0, 0.036f, -0.62f), V(0.006f, 0.032f, 0.012f), k); Cyl(n, V(0, 0.015f, -0.635f), 0.019f, 0.05f, k, V(90, 0, 0), 12); Torus(n, V(0, -0.055f, 0.05f), 0.027f, 0.005f, k, V(0, 0, 90)); Rod(n, V(0, -0.045f, 0.05f), V(0, -0.068f, 0.045f), 0.004f, k); Tube(n, new[] { V(-0.02f, -0.02f, -0.3f), V(-0.035f, -0.16f, -0.1f), V(-0.035f, -0.17f, 0.12f), V(-0.02f, -0.07f, 0.34f) }, _ => 0.007f, C(0.13f, 0.2f, 0.1f, 0.7f), 20, 6); Rod(n, V(0.025f, 0.012f, 0.06f), V(0.05f, 0.016f, 0.065f), 0.005f, k); });
        On(r, "Head", h => { Torus(h, V(0, 0.065f, 0.005f), 0.1465f, 0.008f, gd); for (int i = 0; i < 9; i++) { float a = i * Mathf.Tau / 9; foreach (int s in new[] { -1, 1 }) Tube(h, new[] { V(Mathf.Cos(a) * 0.164f, 0.034f, Mathf.Sin(a) * 0.164f + 0.005f), V(Mathf.Cos(a + s * 0.3f) * 0.132f, 0.115f, Mathf.Sin(a + s * 0.3f) * 0.132f + 0.005f), V(Mathf.Cos(a + s * 0.6f) * 0.05f, 0.171f, Mathf.Sin(a + s * 0.6f) * 0.05f + 0.005f) }, _ => 0.0028f, C(0.17f, 0.25f, 0.13f, 0.8f), 10, 5); } foreach (int s in new[] { -1, 1 }) { Ball(h, V(s * 0.104f, -0.005f, 0.0f), 0.024f, g, V(0.5f, 1.1f, 0.85f)); Tube(h, new[] { V(s * 0.018f, 0.022f, -0.111f), V(s * 0.04f, 0.028f, -0.11f), V(s * 0.064f, 0.02f, -0.099f) }, _ => 0.006f, g, 8, 6); Ball(h, V(s * 0.013f, -0.05f, -0.12f), 0.01f, g); } Ball(h, V(0, -0.105f, -0.085f), 0.03f, g, V(1.2f, 0.8f, 0.8f)); });
    }

    static void Train(Node3D r)
    {
        var red = C(0.55f, 0.11f, 0.08f, 0.6f); var ye = C(0.8f, 0.62f, 0.14f, 0.6f); var k = C(0.08f, 0.08f, 0.09f, 0.7f); var bl = C(0.09f, 0.17f, 0.34f, 0.65f); var gr = C(0.13f, 0.29f, 0.15f, 0.65f); var wh = C(0.84f, 0.82f, 0.74f, 0.7f); var coal = C(0.045f, 0.045f, 0.05f, 0.9f);
        On(r, "", n =>
        {
            foreach (float z in new[] { -0.95f, -0.35f, 0.25f }) for (int i = 0; i < 20; i++) { float a = i * Mathf.Tau / 20; Ball(n, V(Mathf.Cos(a) * 0.467f, 0.98f + Mathf.Sin(a) * 0.467f, z), 0.0105f, C(0.6f, 0.45f, 0.1f, 0.6f)); }   // rivets
            for (int i = 0; i < 18; i++) { float a = i * Mathf.Tau / 18; Ball(n, V(Mathf.Cos(a) * 0.41f, 0.98f + Mathf.Sin(a) * 0.41f, -1.17f), 0.012f, Steel, V(1, 1, 0.7f)); }
            foreach (int s in new[] { -1, 1 })
            {
                // handrails, a feed pipe, steps, buffers, cylinders, and the cab's panels with their lining and number
                Rod(n, V(s * 0.47f, 1.12f, -1.05f), V(s * 0.47f, 1.12f, 0.33f), 0.0125f, Steel); foreach (float z in new[] { -0.95f, -0.35f, 0.25f }) Rod(n, V(s * 0.42f, 1.11f, z + 0.03f), V(s * 0.472f, 1.12f, z + 0.03f), 0.009f, Steel); Tube(n, new[] { V(s * 0.4f, 0.8f, 0.34f), V(s * 0.455f, 0.78f, 0.1f), V(s * 0.455f, 0.78f, -0.5f), V(s * 0.38f, 0.62f, -0.62f) }, _ => 0.015f, C(0.5f, 0.27f, 0.13f, 0.6f, 0.2f), 20, 8);
                RBox(n, V(s * 0.55f, 0.27f, 1.12f), V(0.16f, 0.025f, 0.16f), 0.008f, k); Rod(n, V(s * 0.6f, 0.27f, 1.12f), V(s * 0.5f, 0.55f, 1.12f), 0.012f, k); Cyl(n, V(s * 0.34f, 0.46f, -1.3f), 0.035f, 0.12f, Steel, V(90, 0, 0), 14); Cyl(n, V(s * 0.34f, 0.46f, -1.37f), 0.085f, 0.025f, k, V(90, 0, 0), 24); RBox(n, V(s * 0.52f, 0.52f, -1.03f), V(0.14f, 0.16f, 0.26f), 0.05f, red); foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.52f, 0.52f, -1.03f + t * 0.136f), 0.05f, 0.02f, ye, V(90, 0, 0), 20);
                foreach (int t in new[] { -1, 1 }) { Box(n, V(s * 0.5125f, 0.86f + t * 0.22f, 0.78f), V(0.005f, 0.012f, 0.62f), ye); Box(n, V(s * 0.5125f, 0.86f, 0.78f + t * 0.305f), V(0.005f, 0.43f, 0.012f), ye); Box(n, V(s * 0.5275f, 1.45f, 0.78f + t * 0.06f), V(0.004f, 0.34f, 0.014f), k); } RBox(n, V(s * 0.515f, 0.86f, 0.78f), V(0.012f, 0.16f, 0.26f), 0.005f, ye); foreach (var (z, h2) in new[] { (-0.05f, 0), (0.05f, 1) }) { Box(n, V(s * 0.523f, 0.86f, 0.78f + z * s * 1), V(0.004f, 0.1f, 0.014f), k); if (h2 == 1) foreach (int t in new[] { -1, 0, 1 }) Box(n, V(s * 0.523f, 0.86f + t * 0.043f, 0.80f + z * s * 1 - 0.0f), V(0.004f, 0.014f, 0.05f), k); }
                Box(n, V(s * 0.5025f, 0.44f, 0), V(0.006f, 0.02f, 2.36f), ye); for (int i = 0; i < 12; i++) BoltX(n, V(s * 0.503f, 0.49f, -1.15f + i * 0.21f), 0.011f, Steel); Torus(n, V(s * 0.3f, 1.55f, 0.352f), 0.115f, 0.012f, ye, V(90, 0, 0));
            }
            // hinges and handle on the smokebox door, whistle, safety valves, coal in the back, the pipe up the front, the coupling
            foreach (int t in new[] { -1, 1 }) RBox(n, V(0.2f, 0.98f + t * 0.14f, -1.21f), V(0.24f, 0.028f, 0.014f), 0.004f, k); Torus(n, V(0, 0.98f, -1.222f), 0.042f, 0.01f, Steel, V(90, 0, 0)); for (int i = 0; i < 3; i++) Rod(n, V(0, 0.98f, -1.222f), V(Mathf.Cos(i * 2.09f) * 0.04f, 0.98f + Mathf.Sin(i * 2.09f) * 0.04f, -1.222f), 0.006f, Steel);
            Cyl(n, V(0.12f, 1.5f, 0.12f), 0.022f, 0.2f, ye, null, 14); Cyl(n, V(0.12f, 1.61f, 0.12f), 0.03f, 0.03f, ye, null, 14); Torus(n, V(0, 1.42f, -0.2f), 0.135f, 0.014f, bl); Cyl(n, V(0, 1.56f, -0.2f), 0.022f, 0.035f, ye, null, 14); Torus(n, V(0, 1.86f, -0.75f), 0.187f, 0.016f, ye); Torus(n, V(0, 1.42f, -0.75f), 0.125f, 0.018f, bl); Torus(n, V(0, 1.32f, -1.275f), 0.085f, 0.012f, k, V(90, 0, 0)); RBox(n, V(0, 1.22f, -1.19f), V(0.05f, 0.08f, 0.08f), 0.01f, k);
            foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 9; i++) Ball(n, V(s * 0.57f, 1.952f, 0.3f + i * 0.12f), 0.011f, gr); foreach (float x in new[] { -0.3f, 0, 0.3f }) Rod(n, V(x, 1.952f, 0.28f), V(x, 1.952f, 1.28f), 0.011f, gr); Torus(n, V(0, 0.46f, 1.32f), 0.05f, 0.016f, Steel, V(0, 0, 90)); RBox(n, V(0, 0.46f, 1.26f), V(0.1f, 0.08f, 0.05f), 0.015f, k); var g = new Random(9); for (int i = 0; i < 26; i++) Blob(n, V((float)g.NextDouble() * 0.74f - 0.37f, 0.55f + (float)g.NextDouble() * 0.035f, 1.205f + (float)g.NextDouble() * 0.02f), 0.032f, coal, null, i, 0.25f, 6, 8);
            // the painted face: whites to the eyes, brows, cheeks
            foreach (int s in new[] { -1, 1 }) { Ball(n, V(s * 0.1f, 1.06f, -1.2035f), 0.052f, wh, V(1, 1.35f, 0.2f)); Ball(n, V(s * 0.093f, 1.05f, -1.214f), 0.027f, k, V(1, 1.3f, 0.3f)); Ball(n, V(s * 0.085f, 1.068f, -1.2215f), 0.008f, wh); Tube(n, new[] { V(s * 0.05f, 1.15f, -1.205f), V(s * 0.1f, 1.175f, -1.205f), V(s * 0.15f, 1.145f, -1.205f) }, _ => 0.0095f, k, 8, 6); Ball(n, V(s * 0.17f, 0.93f, -1.204f), 0.037f, C(0.74f, 0.3f, 0.24f, 0.8f), V(1, 0.85f, 0.15f)); }
        });
        for (int w = 0; w < 6; w++) { int s = w < 3 ? -1 : 1; On(r, "Wheel" + w, n => { Torus(n, V(s * 0.064f, 0, 0), 0.265f, 0.007f, ye, V(0, 0, 90)); for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; BoltX(n, V(s * 0.088f, Mathf.Sin(a) * 0.048f, Mathf.Cos(a) * 0.048f), 0.0085f, Steel); } RBox(n, V(s * 0.072f, -0.19f, 0), V(0.02f, 0.11f, 0.26f), 0.03f, red); }); }
        On(r, "Key", n => { Cyl(n, V(0, 0, 0.03f), 0.055f, 0.025f, ye, V(90, 0, 0), 24); Ball(n, V(0, 0, 0.2f), 0.036f, Steel); });
    }

    static void Duck(Node3D r)
    {
        var y = C(0.7f, 0.53f, 0.06f, 0.55f); var yl = C(0.86f, 0.68f, 0.1f, 0.5f); var o = C(0.6f, 0.22f, 0.04f, 0.55f); var k = C(0.03f, 0.03f, 0.03f, 0.3f); var scuff = C(0.6f, 0.5f, 0.24f, 0.9f);
        On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 }) { var c = V(s * 0.44f, 0.56f, 0.14f); for (int i = 0; i < 4; i++) { float q = 0.12f - i * 0.075f; Tube(n, new[] { c + V(s * 0.081f, q + 0.03f, -0.17f + i * 0.02f), c + V(s * 0.096f, q - 0.015f, 0.02f), c + V(s * 0.062f, q + 0.03f, 0.235f - i * 0.018f) }, _ => 0.0085f, y, 14, 6); } for (int i = 0; i < 3; i++) Ball(n, c + V(s * 0.012f, 0.07f - i * 0.075f, 0.31f - i * 0.03f), 0.062f, yl, V(0.6f, 0.62f, 1.25f)); }
            // the seam of the mould, tail feathers, the squeaker's plug underneath, and where it's been chewed
            Over(n, V(0, 0.48f, 0.05f), V(0.4925f, 0.4625f, 0.6275f), 0.0055f, y, (0, 8), (0, -30), (0, -80)); Over(n, V(0, 0.48f, 0.05f), V(0.4925f, 0.4625f, 0.6275f), 0.0055f, y, (180, 35), (180, 65), (180, 88)); foreach (int s in new[] { -1, 0, 1 }) Tube(n, new[] { V(s * 0.05f, 0.86f, 0.68f), V(s * 0.085f, 0.99f, 0.78f), V(s * 0.1f, 1.07f, 0.74f) }, t => 0.05f - 0.032f * t, yl, 10, 10); Cyl(n, V(0, 0.035f, 0.06f), 0.05f, 0.03f, Steel, null, 20); for (int i = 0; i < 6; i++) Ball(n, Ell(V(0, 0.48f, 0.05f), V(0.49f, 0.46f, 0.625f), 38 + i * 4, -14 + i % 3 * 5, 1.002f), 0.013f, scuff, V(1, 0.7f, 1));
        });
        On(r, "Head", h =>
        {
            foreach (int s in new[] { -1, 1 }) { Tube(h, new[] { V(s * 0.09f, 0.175f, -0.29f), V(s * 0.155f, 0.205f, -0.262f), V(s * 0.215f, 0.17f, -0.215f) }, _ => 0.0095f, k, 10, 6); Ball(h, V(s * 0.138f, 0.113f, -0.3155f), 0.0105f, C(1, 1, 1, 0.3f)); Ball(h, V(s * 0.04f, -0.018f, -0.475f), 0.011f, o, V(0.7f, 0.6f, 1.4f)); Ball(h, V(s * 0.235f, -0.03f, -0.225f), 0.052f, C(0.88f, 0.5f, 0.12f, 0.7f), V(1, 0.8f, 0.45f)); for (int i = 0; i < 3; i++) Rod(h, V(s * (0.17f + i * 0.018f), 0.125f + i * 0.004f, -0.292f + i * 0.012f), V(s * (0.188f + i * 0.026f), 0.158f - i * 0.005f, -0.3f + i * 0.014f), 0.0045f, k); }
            Tube(h, new[] { V(-0.15f, -0.075f, -0.335f), V(-0.09f, -0.072f, -0.49f), V(0, -0.066f, -0.545f), V(0.09f, -0.072f, -0.49f), V(0.15f, -0.075f, -0.335f) }, _ => 0.0095f, o, 24, 7); Tube(h, new[] { V(0, 0.33f, 0.0f), V(0.02f, 0.41f, 0.05f), V(-0.01f, 0.43f, 0.12f) }, t => 0.034f - 0.028f * t, yl, 10, 9); Tube(h, new[] { V(0.02f, 0.33f, 0.04f), V(0.06f, 0.39f, 0.1f), V(0.05f, 0.4f, 0.16f) }, t => 0.028f - 0.023f * t, yl, 10, 9); Over(h, Vector3.Zero, V(0.3265f, 0.3435f, 0.3435f), 0.005f, y, (180, 60), (180, 20), (180, -30));
        });
    }

    static void Brush(Node3D r) => On(r, "", n =>
    {
        var g = C(0.72f, 0.58f, 0.28f, 0.6f, 0.25f); var hair = C(0.78f, 0.6f, 0.26f, 0.8f); var p = C(0.46f, 0.26f, 0.36f, 0.7f); for (int i = 0; i < 6; i++) for (int j = 0; j < 9; j++) Ball(n, V(-0.0225f + i * 0.009f, 0.0385f, -0.108f + j * 0.0095f), 0.002f, C(0.12f, 0.12f, 0.12f, 0.7f));
        RBox(n, V(0, 0.0205f, -0.07f), V(0.054f, 0.003f, 0.092f), 0.001f, p); foreach (float z in new[] { -0.018f, 0.02f, 0.085f }) Torus(n, V(0, 0.012f, z), z < 0 ? 0.0095f : 0.0115f, 0.0018f, g, V(90, 0, 0)); Ball(n, V(0, 0.012f, 0.108f), 0.0125f, g); Ball(n, V(0, 0.012f, 0.119f), 0.005f, C(0.65f, 0.15f, 0.3f, 0.3f)); foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(s * 0.0315f, 0.012f, -0.03f), V(s * 0.0325f, 0.012f, -0.07f), V(s * 0.0315f, 0.012f, -0.112f) }, _ => 0.0018f, g, 10, 6);
        // long yellow hairs wound in the bristles
        var q = new Random(4); for (int i = 0; i < 9; i++) { float z = -0.105f + i * 0.0085f; Tube(n, new[] { V(-0.027f, 0.03f, z), V(-0.008f, 0.035f + (float)q.NextDouble() * 0.004f, z + 0.006f), V(0.01f, 0.031f, z - 0.004f), V(0.03f, 0.034f, z + 0.008f), V(0.038f, 0.018f + (float)q.NextDouble() * 0.01f, z + 0.03f) }, _ => 0.0005f, hair, 14, 4); }
    });

    static void Bin(Node3D r) => On(r, "", n =>
    {
        var b = C(0.21f, 0.29f, 0.35f, 0.9f); var cs = new[] { C(0.6f, 0.17f, 0.12f), C(0.17f, 0.33f, 0.55f), C(0.75f, 0.58f, 0.13f), C(0.22f, 0.45f, 0.24f) }; foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 6; i++) RBox(n, V(-0.27f + i * 0.108f, 0.28f, s * 0.2535f), V(0.022f, 0.5f, 0.01f), 0.004f, b); for (int i = 0; i < 4; i++) RBox(n, V(s * 0.3585f, 0.28f, -0.165f + i * 0.11f), V(0.01f, 0.5f, 0.022f), 0.004f, b); Tube(n, new[] { V(s * 0.362f, 0.47f, -0.07f), V(s * 0.4f, 0.455f, -0.055f), V(s * 0.4f, 0.455f, 0.055f), V(s * 0.362f, 0.47f, 0.07f) }, _ => 0.011f, C(0.8f, 0.77f, 0.7f, 0.9f), 16, 8); foreach (int t in new[] { -1, 1 }) { Cyl(n, V(s * 0.29f, 0.005f, t * 0.19f), 0.025f, 0.012f, Dark, null, 14); BoltX(n, V(s * 0.364f, 0.47f, t * 0.07f), 0.013f, Steel); } }
        // a card on the front in crayon: TOYS, each letter its own colour
        Box(n, V(0, 0.36f, -0.2605f), V(0.3f, 0.13f, 0.003f), Paper); void L(int c, float x, params (float x0, float y0, float x1, float y1)[] l) { foreach (var q in l) Rod(n, V(x - q.x0, 0.36f + q.y0, -0.263f), V(x - q.x1, 0.36f + q.y1, -0.263f), 0.0045f, cs[c]); }
        L(0, 0.1f, (-0.022f, 0.036f, 0.022f, 0.036f), (0, 0.036f, 0, -0.036f)); L(1, 0.034f, (-0.02f, 0.02f, 0, 0.036f), (0, 0.036f, 0.02f, 0.02f), (0.02f, 0.02f, 0.02f, -0.02f), (0.02f, -0.02f, 0, -0.036f), (0, -0.036f, -0.02f, -0.02f), (-0.02f, -0.02f, -0.02f, 0.02f)); L(2, -0.034f, (-0.02f, 0.036f, 0, 0.004f), (0.02f, 0.036f, 0, 0.004f), (0, 0.004f, 0, -0.036f)); L(3, -0.1f, (0.02f, 0.03f, -0.014f, 0.034f), (-0.014f, 0.034f, -0.018f, 0.008f), (-0.018f, 0.008f, 0.018f, -0.006f), (0.018f, -0.006f, 0.014f, -0.034f), (0.014f, -0.034f, -0.02f, -0.03f));
        // more of what's in it: a striped ball, a spinning top, a little car, letters on the blocks
        BallHi(n, V(-0.18f, 0.53f, 0.08f), 0.085f, cs[0]); for (int i = 0; i < 3; i++) Torus(n, V(-0.18f, 0.53f, 0.08f), 0.0845f, 0.007f, C(0.85f, 0.83f, 0.76f), V(i * 60, 20, 0)); Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.012f, 0.02f), new Vector2(0.06f, 0.06f), new Vector2(0.05f, 0.08f), new Vector2(0.01f, 0.09f), new Vector2(0.008f, 0.12f), new Vector2(0.001f, 0.125f) }, 24), cs[2], n, V(0.05f, 0.5f, -0.12f), V(24, 0, 35)); RBox(n, V(0.12f, 0.55f, 0.06f), V(0.08f, 0.035f, 0.15f), 0.012f, cs[1], V(14, 35, 0)); RBox(n, V(0.12f, 0.58f, 0.065f), V(0.066f, 0.035f, 0.07f), 0.012f, C(0.7f, 0.78f, 0.8f, 0.5f), V(14, 35, 0)); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) { var w = V(0.12f, 0.538f, 0.06f) + new Basis(Vector3.Up, 0.61f) * V(s * 0.044f, t * -0.011f, t * 0.045f); Cyl(n, w, 0.018f, 0.012f, Dark, V(0, 35, 90), 16); }
    });

    static void Meadow(Node3D r, int k) => On(r, "", n =>
    {
        var br = C(0.42f, 0.28f, 0.17f, 0.95f); var wh = C(0.94f, 0.93f, 0.9f, 0.95f); var dg = C(0.19f, 0.34f, 0.13f, 0.95f); var g = new Random(k + 20); float U() => (float)g.NextDouble(); float sx = k == 0 ? 0.4f : -0.36f;
        for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Rod(n, V(sx + Mathf.Cos(a) * 0.066f, 0.27f + Mathf.Sin(a) * 0.066f, -0.0135f), V(sx + Mathf.Cos(a) * 0.092f, 0.27f + Mathf.Sin(a) * 0.092f, -0.0135f), 0.0035f, C(0.95f, 0.8f, 0.35f, 0.9f), 0.001f); }
        for (int i = 0; i < 90; i++) { float x = U() * 1.16f - 0.58f, y = -0.37f + U() * 0.24f; Rod(n, V(x, y, -0.0125f), V(x + U() * 0.012f - 0.006f, y + 0.02f + U() * 0.018f, -0.0128f), 0.0016f, dg, 0.0004f); }   // blades of grass
        if (k == 0) { for (int i = 0; i < 8; i++) Box(n, V(-0.52f + i * 0.055f, -0.09f, -0.0145f), V(0.011f, 0.075f, 0.002f), wh); foreach (float y in new[] { -0.075f, -0.103f }) Box(n, V(-0.327f, y, -0.0162f), V(0.42f, 0.008f, 0.0015f), wh); Box(n, V(0.32f, -0.03f, -0.0145f), V(0.13f, 0.085f, 0.002f), C(0.78f, 0.55f, 0.42f, 0.95f)); foreach (int s in new[] { -1, 1 }) Box(n, V(0.32f + s * 0.036f, 0.034f, -0.0158f), V(0.1f, 0.014f, 0.002f), C(0.5f, 0.16f, 0.12f, 0.95f), V(0, 0, s * -36)); Box(n, V(0.32f, -0.047f, -0.0162f), V(0.026f, 0.05f, 0.0015f), br); foreach (int s in new[] { -1, 1 }) Box(n, V(0.32f + s * 0.042f, -0.022f, -0.0162f), V(0.024f, 0.024f, 0.0015f), C(0.55f, 0.75f, 0.85f)); }
        else { Tube(n, new[] { V(-0.02f, -0.075f, -0.0135f), V(-0.12f, -0.16f, -0.0135f), V(-0.1f, -0.27f, -0.0135f), V(-0.2f, -0.375f, -0.0135f) }, t => 0.008f + 0.022f * t, C(0.45f, 0.62f, 0.74f, 0.95f), 20, 6); foreach (float x in new[] { 0.05f, 0.2f }) { Ball(n, V(x + 0.095f, -0.088f, -0.0145f), 0.018f, br, V(1.4f, 0.8f, 0.08f)); Tube(n, new[] { V(x - 0.066f, -0.165f, -0.0145f), V(x - 0.09f, -0.18f, -0.0145f), V(x - 0.085f, -0.215f, -0.0145f) }, _ => 0.0045f, Dark, 8, 5); Tube(n, new[] { V(x + 0.055f, -0.13f, -0.0152f), V(x + 0.07f, -0.1f, -0.0152f), V(x + 0.09f, -0.078f, -0.0152f) }, _ => 0.0045f, Dark, 8, 5); } }
        foreach (var (x, y) in new[] { (-0.1f, 0.05f), (0.18f, 0.09f), (0.02f, -0.02f) }) foreach (int s in new[] { -1, 1 }) { Ball(n, V(x + s * 0.012f, y + 0.006f, -0.0145f), 0.011f, C(0.72f, 0.4f, 0.62f), V(1, 1.2f, 0.1f)); Ball(n, V(x + s * 0.009f, y - 0.009f, -0.0145f), 0.007f, C(0.85f, 0.6f, 0.3f), V(1, 1, 0.1f)); } foreach (var (x, y) in new[] { (-0.02f, 0.31f), (0.04f, 0.335f), (0.09f, 0.3f) }) foreach (int s in new[] { -1, 1 }) Rod(n, V(x, y, -0.0135f), V(x + s * 0.022f, y + 0.011f, -0.0135f), 0.0016f, Dark);
        foreach (int s in new[] { -1, 1 }) Rod(n, V(s * 0.217f, -0.415f, -0.0078f), V(s * 0.217f, 0.415f, -0.0078f), 0.0011f, C(0.66f, 0.64f, 0.58f, 1));   // it came folded
    });

    static void TeaParty(Node3D r)
    {
        var w = C(0.84f, 0.8f, 0.78f, 0.85f); var p = C(0.72f, 0.45f, 0.55f, 0.85f); var lace = C(0.9f, 0.88f, 0.84f, 0.95f); var bis = C(0.66f, 0.47f, 0.26f, 0.95f); var ink = C(0.36f, 0.42f, 0.62f, 0.8f);
        On(r, "", n =>
        {
            Cyl(n, V(0, 0.5195f, 0), 0.17f, 0.002f, lace, null, 32); for (int i = 0; i < 20; i++) { float a = i * Mathf.Tau / 20; Cyl(n, V(Mathf.Cos(a) * 0.17f, 0.5194f, Mathf.Sin(a) * 0.17f), 0.022f, 0.0016f, lace, null, 14); }
            Tube(n, new[] { V(-0.058f, 0.61f, 0), V(-0.105f, 0.62f, 0), V(-0.11f, 0.565f, 0), V(-0.07f, 0.548f, 0) }, _ => 0.0065f, w, 18, 8); Torus(n, V(0, 0.565f, 0), 0.0785f, 0.0035f, p); Torus(n, V(0, 0.638f, 0), 0.031f, 0.003f, p); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6 + 0.3f; Ball(n, V(Mathf.Cos(a) * 0.0725f, 0.588f, Mathf.Sin(a) * 0.0725f), 0.0085f, ink, V(1, 1, 1)); Ball(n, V(Mathf.Cos(a) * 0.0785f, 0.588f, Mathf.Sin(a) * 0.0785f), 0.004f, C(0.85f, 0.7f, 0.3f)); }
            for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; var at = V(Mathf.Cos(a) * 0.32f, 0.5195f, Mathf.Sin(a) * 0.32f); Cyl(n, at + V(0, 0.0495f, 0), 0.0315f, 0.003f, C(0.35f, 0.2f, 0.09f, 0.4f), null, 20); Torus(n, at + V(0, 0.0065f, 0), 0.053f, 0.0022f, p); var sd = V(-Mathf.Sin(a), 0, Mathf.Cos(a)); Rod(n, at + sd * 0.075f - V(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.02f + V(0, 0.003f, 0), at + sd * 0.075f + V(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.045f + V(0, 0.003f, 0), 0.0024f, Steel); Ball(n, at + sd * 0.075f - V(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.028f + V(0, 0.004f, 0), 0.0095f, Steel, V(1, 0.4f, 1)); }
            // biscuits on a plate, a jug, sugar lumps; the table's turned foot
            var pl = V(-0.13f, 0.5215f, -0.24f); Cyl(n, pl + V(0, 0.004f, 0), 0.075f, 0.006f, w, null, 26); Torus(n, pl + V(0, 0.008f, 0), 0.074f, 0.003f, p); for (int i = 0; i < 7; i++) { float a = i * 2.4f, q = i == 0 ? 0 : 0.034f; Cyl(n, pl + V(Mathf.Cos(a) * q, 0.0125f + i * 0.0048f, Mathf.Sin(a) * q), 0.024f, 0.0075f, bis, V(i * 3 - 8, 0, i * 2), 16); } var cr = V(0.15f, 0.5205f, 0.17f); Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.022f, 0), new Vector2(0.03f, 0.022f), new Vector2(0.021f, 0.045f), new Vector2(0.026f, 0.056f), new Vector2(0.02f, 0.05f), new Vector2(0.001f, 0.03f) }, 22), w, n, cr); Torus(n, cr + V(0.031f, 0.03f, 0), 0.014f, 0.003f, w, V(90, 0, 0)); for (int i = 0; i < 4; i++) RBox(n, V(0.24f + i % 2 * 0.017f, 0.5265f + i / 3 * 0.013f, -0.1f + i / 2 % 2 * 0.018f), Vector3.One * 0.0125f, 0.002f, lace, V(0, i * 25, 0));
            for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 24; Ball(n, V(Mathf.Cos(a) * 0.512f, 0.484f, Mathf.Sin(a) * 0.512f), 0.026f, p, V(1, 0.75f, 0.6f)); } foreach (float y in new[] { 0.09f, 0.25f, 0.4f }) Torus(n, V(0, y, 0), 0.049f, 0.014f, p);
        });
        for (int i = 0; i < 3; i++) On(r, "Chair" + i, n => { foreach (int s in new[] { -1, 1 }) { Ball(n, V(s * 0.145f, 0.683f, 0.15f), 0.019f, p); Box(n, V(s * 0.13f, 0.12f, 0), V(0.018f, 0.018f, 0.26f), p); BallHi(n, V(s * 0.026f, 0.552f, 0.1345f), 0.037f, p, V(1, 1, 0.12f)); } Box(n, V(0, 0.522f, 0.1343f), V(0.053f, 0.053f, 0.008f), p, V(0, 0, 45)); RBox(n, V(0, 0.326f, -0.005f), V(0.27f, 0.022f, 0.27f), 0.01f, C(0.86f, 0.8f, 0.74f, 0.95f)); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Ball(n, V(s * 0.06f, 0.337f, t * 0.06f - 0.005f), 0.009f, p, V(1, 0.4f, 1)); });
    }

    // ---------------------------------------------------------------- 138

    static void OldMan(Node3D r)
    {
        var skin = C(0.33f, 0.22f, 0.145f, 1f); var wrap = C(0.6f, 0.53f, 0.4f, 1f); var linen = C(0.62f, 0.59f, 0.52f, 1f); var grey = C(0.6f, 0.58f, 0.54f, 1f); var blue = C(0.13f, 0.28f, 0.34f, 0.8f); var gold = Brass;
        foreach (var path in new[] { "Lie", "Sit" })
        {
            var half = (Node3D)r.FindChild(path, true, false); On(half, "Head", h =>
            {
                // a face three thousand years old: folds beside the mouth, lines over the eyes, hollow cheeks, a few white bristles
                var c = Vector3.Zero; foreach (int s in new[] { -1, 1 }) { Tube(h, new[] { V(s * 0.013f, 0.08f, -0.042f), V(s * 0.028f, 0.071f, -0.058f), V(s * 0.03f, 0.054f, -0.08f) }, _ => 0.0022f, skin, 10, 5); Tube(h, new[] { V(s * 0.016f, 0.0665f, -0.03f), V(s * 0.031f, 0.0665f, -0.036f), V(s * 0.047f, 0.06f, -0.03f) }, _ => 0.0022f, skin, 10, 5); for (int i = 0; i < 3; i++) Rod(h, V(s * 0.052f, 0.059f - i * 0.001f, -0.018f - i * 0.006f), V(s * 0.066f, 0.047f - i * 0.002f, -0.012f - i * 0.013f), 0.0011f, skin); Ball(h, V(s * 0.0075f, 0.0825f, -0.045f), 0.0032f, C(0.12f, 0.07f, 0.05f, 1)); Tube(h, new[] { V(s * 0.014f, 0.079f, 0.0f), V(s * 0.03f, 0.081f, 0.004f), V(s * 0.048f, 0.069f, 0.0f) }, _ => 0.0032f, grey, 10, 5); Tube(h, new[] { V(s * 0.082f, 0.012f, 0.018f), V(s * 0.0885f, 0.005f, 0.005f), V(s * 0.083f, -0.004f, -0.012f) }, _ => 0.0035f, skin, 8, 6); }
                for (int i = 0; i < 3; i++) Tube(h, new[] { V(-0.035f, 0.079f - i * 0.0012f, 0.013f + i * 0.0055f), V(0, 0.0885f - i * 0.001f, 0.0135f + i * 0.0055f), V(0.035f, 0.079f - i * 0.0012f, 0.013f + i * 0.0055f) }, _ => 0.0012f, skin, 10, 5); var g = new Random(138); for (int i = 0; i < 40; i++) { float a = (float)g.NextDouble() * 130 - 65; float z = -0.062f - (float)g.NextDouble() * 0.036f; float q = Mathf.DegToRad(a); var p = V(Mathf.Sin(q) * 0.052f, -0.012f + Mathf.Cos(q) * 0.055f * Mathf.Sqrt(Mathf.Max(0.05f, 1 - Mathf.Pow((z + 0.055f) / 0.0505f, 2))), z); Rod(h, p, p + V(Mathf.Sin(q) * 0.004f, 0.004f, -0.002f), 0.0006f, grey, 0.0002f); }
                // more turns of the linen, frayed, one end loose across the brow
                Torus(h, V(0, 0, 0.056f), 0.075f, 0.012f, wrap, V(95, 0, 0)); Torus(h, V(0, 0.002f, 0.034f), 0.0865f, 0.0085f, wrap, V(78, 6, 0)); Tube(h, new[] { V(0.05f, 0.075f, 0.045f), V(0.075f, 0.06f, 0.02f), V(0.095f, 0.02f, 0.012f), V(0.1f, -0.045f, 0.03f) }, t => 0.0065f - 0.002f * t, wrap, 14, 6); for (int i = 0; i < 4; i++) Torus(h, V(0, -0.022f, -0.1f - i * 0.019f), 0.0455f, 0.0055f, wrap, V(90 + (i % 2 * 12 - 6), 0, 0)); for (int i = 0; i < 9; i++) { float a = i * 0.7f; Rod(h, V(Mathf.Cos(a) * 0.088f, Mathf.Sin(a) * 0.088f, 0.022f), V(Mathf.Cos(a) * 0.092f, Mathf.Sin(a) * 0.092f, 0.006f), 0.0007f, wrap); }
            });
            On(half, "", n => { foreach (int s in new[] { -1, 1 }) { Rod(n, V(s * 0.235f, 0.05f, 0.53f), V(s * 0.235f, 0.05f, 0.79f), 0.006f, linen); Tube(n, new[] { V(s * 0.05f, 0.1035f, 0.56f), V(s * 0.12f, 0.102f, 0.6f), V(s * 0.2f, 0.096f, 0.58f) }, _ => 0.004f, linen, 10, 5); Tube(n, new[] { V(s * 0.08f, 0.1015f, 0.72f), V(s * 0.14f, 0.1015f, 0.7f), V(s * 0.2f, 0.096f, 0.74f) }, _ => 0.004f, linen, 10, 5); } });
        }
        // on his breast, over the sheet: a collar of blue beads somebody thought he'd want
        On((Node3D)r.FindChild("Lie", true, false), "Chest", n => { for (int j = 0; j < 3; j++) for (int i = 0; i < 13; i++) { float a = Mathf.Pi * (0.1f + 0.8f * i / 12f), q = 0.082f + j * 0.017f; float x = Mathf.Cos(a) * q; var p = V(x, 0.034f + 0.165f * Mathf.Exp(-Mathf.Pow(x / 0.25f, 2) * 1.1f), 0.42f - Mathf.Sin(a) * q * 0.95f); Ball(n, p, 0.0075f, j == 1 ? gold : blue, V(1, 0.8f, 1.2f)); } });
        On(r, "Sit", n => { for (int j = 0; j < 3; j++) for (int i = 0; i < 13; i++) Ball(n, Ell(V(0, 0.33f, 0.36f), V(0.2f, 0.3f, 0.14f), (i - 6) * 12, 56 - j * 5.5f - 14 * Mathf.Cos((i - 6) * 0.26f), 1.03f), 0.0075f, j == 1 ? gold : blue, V(1, 1.2f, 0.8f)); });
    }

    static void Stand(Node3D r) => On(r, "", n =>
    {
        var tube = Glass(0.45f); var wh = C(0.8f, 0.8f, 0.78f, 0.8f); for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5 + 0.3f; Rod(n, V(0, 0.05f, 0), V(Mathf.Cos(a) * 0.24f, 0.055f, Mathf.Sin(a) * 0.24f), 0.012f, Steel); Cyl(n, V(Mathf.Cos(a) * 0.245f, 0.022f, Mathf.Sin(a) * 0.245f), 0.021f, 0.016f, Dark, V(90, -a * 57.3f, 0), 16); Rod(n, V(Mathf.Cos(a) * 0.242f, 0.055f, Mathf.Sin(a) * 0.242f), V(Mathf.Cos(a) * 0.242f, 0.034f, Mathf.Sin(a) * 0.242f), 0.008f, Steel); }
        // the line: chamber, pump, roller clamp, and away down
        Tube(n, new[] { V(0.12f, 1.485f, 0), V(0.125f, 1.35f, -0.01f), V(0.06f, 1.22f, -0.03f), V(0.03f, 1.18f, -0.03f) }, _ => 0.0032f, tube, 20, 7); Tube(n, new[] { V(0.03f, 1.02f, -0.03f), V(0.045f, 0.9f, -0.03f), V(0.12f, 0.78f, -0.02f), V(0.2f, 0.82f, 0f) }, _ => 0.0032f, tube, 20, 7); RBox(n, V(0.047f, 0.93f, -0.03f), V(0.016f, 0.032f, 0.014f), 0.003f, wh); Cyl(n, V(0.047f, 0.934f, -0.038f), 0.006f, 0.01f, C(0.2f, 0.4f, 0.55f, 0.6f), V(0, 0, 90), 14);
        for (int i = 0; i < 6; i++) Box(n, V(0.12f + (i % 2) * 0.004f - 0.022f, 1.6f + i * 0.024f, -0.0205f), V(i % 2 == 0 ? 0.02f : 0.012f, 0.0015f, 0.001f), Dark); Box(n, V(0.133f, 1.66f, -0.0205f), V(0.045f, 0.07f, 0.0012f), Paper); Lines(n, V(0.133f, 1.685f, -0.0215f), 0.036f, 5, 0.011f, Dark, 5); Torus(n, V(0.12f, 1.785f, 0), 0.011f, 0.003f, Steel, V(90, 0, 0)); Tube(n, new[] { V(-0.12f, 1.8f, 0), V(-0.137f, 1.785f, 0), V(-0.142f, 1.808f, 0) }, _ => 0.006f, Steel, 8, 7); Tube(n, new[] { V(0.12f, 1.8f, 0), V(0.137f, 1.785f, 0), V(0.142f, 1.808f, 0) }, _ => 0.006f, Steel, 8, 7);
        for (int i = 0; i < 6; i++) RBox(n, V(-0.025f + i % 3 * 0.025f, 1.085f - i / 3 * 0.021f, -0.0575f), V(0.017f, 0.013f, 0.006f), 0.002f, i == 5 ? C(0.6f, 0.15f, 0.1f) : i == 3 ? C(0.15f, 0.45f, 0.2f) : C(0.5f, 0.52f, 0.55f)); Box(n, V(0, 1.13f, -0.0587f), V(0.045f, 0.004f, 0.001f), C(0.5f, 0.95f, 0.6f, 0.5f, 0, 1f)); Box(n, V(-0.012f, 1.139f, -0.0587f), V(0.022f, 0.004f, 0.001f), C(0.5f, 0.95f, 0.6f, 0.5f, 0, 1f)); Cyl(n, V(0, 0.98f, 0), 0.019f, 0.04f, Dark, null, 16); Cyl(n, V(-0.032f, 0.98f, 0), 0.013f, 0.03f, Dark, V(0, 0, 90), 12); Tube(n, new[] { V(-0.04f, 1.03f, 0.01f), V(-0.07f, 0.7f, 0.03f), V(-0.02f, 0.3f, 0.02f), V(-0.12f, 0.02f, 0.14f) }, _ => 0.004f, Dark, 24, 6);
    });

    static void Bag(Node3D r) => On(r, "", n =>
    {
        var clear = C(0.62f, 0.6f, 0.4f, 0.5f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.0525f, 0.013f, 0), V(0.008f, 0.004f, 0.186f), 0.0015f, clear); RBox(n, V(0, 0.013f, s * 0.0925f), V(0.112f, 0.004f, 0.009f), 0.0015f, clear); Cyl(n, V(s * 0.024f, 0.016f, 0.104f), 0.005f, 0.026f, s < 0 ? C(0.75f, 0.74f, 0.68f, 0.7f) : C(0.6f, 0.15f, 0.12f, 0.7f), V(90, 0, 0), 12); Tube(n, new[] { V(s * 0.04f, 0.0305f, 0.07f), V(s * 0.03f, 0.0318f, 0.075f), V(s * 0.012f, 0.0308f, 0.082f) }, _ => 0.0015f, clear, 8, 5); }
        for (int i = 0; i < 8; i++) Box(n, V(-0.041f, 0.0316f, -0.06f + i * 0.016f), V(i % 2 == 0 ? 0.012f : 0.007f, 0.0008f, 0.0014f), Dark); Box(n, V(0, 0.0342f, -0.029f), V(0.07f, 0.0008f, 0.009f), C(0.6f, 0.14f, 0.1f, 0.9f)); Box(n, V(0.018f, 0.0342f, 0.0465f), V(0.026f, 0.0008f, 0.01f), Dark); Cyl(n, V(0, 0.016f, 0.119f), 0.0045f, 0.012f, C(0.75f, 0.74f, 0.68f, 0.7f), V(90, 0, 0), 10); Ball(n, V(0.027f, 0.0295f, -0.062f), 0.012f, C(0.85f, 0.83f, 0.62f, 0.3f), V(1.4f, 0.25f, 0.8f));
    });

    static void Sarcophagus(Node3D r)
    {
        var st = C(0.5f, 0.42f, 0.29f, 1f); var dk = C(0.36f, 0.29f, 0.2f, 1f); var bl = C(0.17f, 0.3f, 0.42f, 0.95f); var rd = C(0.48f, 0.17f, 0.1f, 0.95f); var gd = C(0.6f, 0.46f, 0.2f, 0.8f, 0.15f); var linen = C(0.62f, 0.55f, 0.42f, 1f);
        On(r, "", n =>
        {
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float y in new[] { 0.525f, 0.665f, 0.28f }) Box(n, V(s * 0.4825f, y, 0), V(0.007f, 0.011f, 2.0f), gd); RBox(n, V(s * 0.45f, 0.035f, 0), V(0.1f, 0.07f, 2.26f), 0.012f, dk); RBox(n, V(0, 0.035f, s * 1.08f), V(0.8f, 0.07f, 0.1f), 0.012f, dk);
                // a procession along the bottom: men with loads
                for (int i = 0; i < 12; i++) { float z = -0.94f + i * 0.17f, x = s * 0.4815f; Box(n, V(x, 0.16f, z), V(0.006f, 0.07f, 0.024f), dk); Ball(n, V(x, 0.211f, z - 0.004f), 0.0135f, dk, V(0.3f, 1, 1)); foreach (int t in new[] { -1, 1 }) Rod(n, V(x, 0.127f, z), V(x, 0.09f, z + t * 0.016f), 0.0045f, dk); if (i % 3 == 0) Box(n, V(x, 0.243f, z - 0.004f), V(0.006f, 0.022f, 0.045f), rd); else if (i % 3 == 1) Rod(n, V(x, 0.18f, z), V(x, 0.2f, z - 0.05f), 0.004f, dk); else { Rod(n, V(x, 0.09f, z - 0.03f), V(x, 0.25f, z - 0.03f), 0.0032f, gd); } }
            }
            // on the foot end, the winged sun; cracks and lost corners; linen left inside
            Ball(n, V(0, 0.48f, -1.1f), 0.075f, rd, V(1, 1, 0.16f)); foreach (int s in new[] { -1, 1 }) for (int j = 0; j < 3; j++) for (int i = 0; i < 6 - j; i++) Box(n, V(s * (0.105f + i * 0.043f), 0.505f - j * 0.04f + i * 0.004f, -1.1025f), V(0.037f, 0.034f, 0.007f), (i + j) % 2 == 0 ? bl : gd, V(0, 0, s * (6 + i * 2))); var g = new Random(1380); float U() => (float)g.NextDouble(); foreach (int s in new[] { -1, 1 }) { var p = V(s * 0.4815f, 0.72f, -0.35f * s); for (int i = 0; i < 7; i++) { var q = p + V(0, -0.05f - U() * 0.05f, U() * 0.09f - 0.04f); Rod(n, p, q, 0.004f, dk, 0.003f); p = q; } } for (int i = 0; i < 7; i++) Blob(n, V((U() - 0.5f) * 0.5f, 0.185f, -0.8f + i * 0.26f), 0.12f, linen, V(1.3f, 0.3f, 1.1f), i, 0.2f, 9, 12); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 3; i++) Tube(n, new[] { V(s * 0.2f, 0.215f, -0.6f + i * 0.5f), V(0, 0.232f, -0.5f + i * 0.5f), V(-s * 0.24f, 0.205f, -0.35f + i * 0.5f) }, _ => 0.011f, linen, 10, 6);
            for (int i = 0; i < 24; i++) Blob(n, V(-0.6f - U() * 0.2f, 0.01f, -1 + U() * 2), 0.012f + U() * 0.02f, st, V(1, 0.6f, 1), i, 0.25f, 6, 7);
        });
        On(r, "Lid", n =>
        {
            // the lid's face: a mouth, a nose, lined eyes, the plaited beard; hands crossed on crook and flail; stripes on the headcloth
            Ball(n, V(0, 0.165f, 0.755f), 0.022f, st, V(0.8f, 0.8f, 1.6f)); Rod(n, V(-0.028f, 0.1585f, 0.7f), V(0.028f, 0.1585f, 0.7f), 0.006f, rd); foreach (int s in new[] { -1, 1 }) { Rod(n, V(s * 0.045f, 0.158f, 0.8f), V(s * 0.115f, 0.137f, 0.793f), 0.005f, C(0.05f, 0.05f, 0.06f, 0.9f)); Rod(n, V(s * 0.035f, 0.161f, 0.828f), V(s * 0.095f, 0.147f, 0.833f), 0.0055f, bl); for (int i = 0; i < 8; i++) Box(n, V(s * 0.2f, 0.1015f, 0.55f + i * 0.047f), V(0.112f, 0.005f, 0.014f), gd); Tube(n, new[] { V(s * 0.27f, 0.075f, 0.32f), V(s * 0.12f, 0.11f, 0.3f), V(-s * 0.08f, 0.115f, 0.4f) }, t => 0.05f - 0.018f * t, st, 12, 10); Ball(n, V(-s * 0.09f, 0.122f, 0.41f), 0.036f, gd, V(1, 0.7f, 1.1f)); } Rod(n, V(0, 0.11f, 0.63f), V(0, 0.13f, 0.52f), 0.02f, bl, 0.013f); for (int i = 0; i < 5; i++) Torus(n, V(0, 0.112f + i * 0.0035f, 0.62f - i * 0.02f), 0.0185f - i * 0.001f, 0.003f, gd, V(90, 0, 0));
            Tube(n, new[] { V(0.09f, 0.135f, 0.32f), V(0.1f, 0.14f, 0.5f), V(0.13f, 0.14f, 0.555f), V(0.155f, 0.14f, 0.51f) }, _ => 0.0085f, gd, 16, 7); Rod(n, V(-0.09f, 0.135f, 0.32f), V(-0.12f, 0.14f, 0.52f), 0.0085f, gd); for (int i = -1; i <= 1; i++) Rod(n, V(-0.12f, 0.14f, 0.52f), V(-0.16f + i * 0.018f, 0.125f, 0.44f), 0.005f, bl); for (int j = 0; j < 6; j++) for (int i = 0; i < 5; i++) Box(n, V(-0.17f + i * 0.085f, 0.0635f, 0.29f - j * 0.2f), V(0.03f, 0.009f, 0.05f + (i * j % 3) * 0.012f), dk, V(0, i * j % 4 * 45, 0)); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.39f, 0.0635f, 0), V(0.014f, 0.009f, 2.0f), gd);
        });
    }

    static void Photos(Node3D r) => On(r, "", n =>
    {
        var red = C(0.62f, 0.1f, 0.08f, 0.9f); var fr = C(0.3f, 0.2f, 0.11f, 0.95f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.645f, 0, -0.016f), V(0.035f, 0.9f, 0.032f), 0.005f, fr); RBox(n, V(0, s * 0.43f, -0.0155f), V(1.26f, 0.035f, 0.031f), 0.005f, fr); }
        Vector3 Pin(int i) => V(-0.42f + (i % 3) * 0.42f, 0.325f - i / 3 * 0.4f, -0.0385f); foreach (var (a, b) in new[] { (0, 1), (1, 5), (5, 3), (3, 0), (1, 4) }) { var p = Pin(a); var q = Pin(b); Tube(n, new[] { p, p.Lerp(q, 0.5f) + V(0, -0.012f, -0.002f), q }, _ => 0.0012f, red, 12, 5); }   // somebody has tied it all together
        for (int i = 0; i < 6; i++) Lines(n, V(-0.42f + (i % 3) * 0.42f, 0.0865f - i / 3 * 0.4f, -0.0295f), 0.2f, 1, 0.014f, Dark, i); foreach (var (x, y, c, t) in new[] { (-0.21f, 0.03f, 0, 6f), (0.2f, 0.36f, 1, -7f), (0.21f, -0.34f, 0, 4f) }) { var q = new Node3D { Position = V(x, y, -0.0292f), RotationDegrees = V(0, 0, t) }; n.AddChild(q); Box(q, Vector3.Zero, V(0.085f, 0.075f, 0.002f), c == 0 ? C(0.85f, 0.78f, 0.36f, 0.95f) : C(0.72f, 0.8f, 0.7f, 0.95f)); Lines(q, V(0, 0.022f, -0.0018f), 0.065f, 4, 0.014f, Dark, (int)(x * 100)); Ball(q, V(0, 0.032f, -0.004f), 0.005f, C(0.15f, 0.3f, 0.5f, 0.4f)); }
    });

    // ---------------------------------------------------------------- 139

    static void Terminal(Node3D r) => On(r, "", n =>
    {
        var bg = C(0.54f, 0.49f, 0.38f, 0.88f); var d = C(0.24f, 0.21f, 0.17f, 0.88f); var gr = C(0.2f, 0.85f, 0.4f, 0.6f, 0, 1.1f); var g = new Random(139);
        for (int i = 0; i < 9; i++) { float l = i == 8 ? 0.02f : 0.08f + (float)g.NextDouble() * 0.16f; Box(n, V(0.14f - l / 2, 0.308f - i * 0.0215f, -0.1746f), V(l, 0.0065f, 0.0008f), gr); }   // what it was saying
        foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.178f, 0.215f, -0.1735f), V(0.018f, 0.27f, 0.008f), 0.003f, d); RBox(n, V(0, 0.215f + s * 0.1335f, -0.1735f), V(0.34f, 0.018f, 0.008f), 0.003f, d); foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.178f, 0.215f + t * 0.1335f, -0.1785f), 0.0045f, 0.002f, Steel, V(90, 0, 0), 10); }
        for (int i = 0; i < 11; i++) Box(n, V(-0.15f + i * 0.03f, 0.3905f, 0.09f), V(0.011f, 0.003f, 0.22f), d); for (int i = 0; i < 8; i++) Box(n, V(-0.232f, 0.12f + i * 0.02f, 0.08f), V(0.006f, 0.007f, 0.24f), d); RBox(n, V(-0.15f, 0.049f, -0.1515f), V(0.07f, 0.014f, 0.006f), 0.002f, Steel); foreach (float x in new[] { 0.12f, 0.15f }) Cyl(n, V(x, 0.046f, -0.1565f), 0.009f, 0.014f, d, V(90, 0, 0), 14);
        RBox(n, V(0, 0.0385f, -0.3735f), V(0.17f, 0.01f, 0.018f), 0.003f, bg, V(5, 0, 0)); for (int i = 0; i < 8; i++) RBox(n, V(-0.18f + i * 0.026f, 0.0425f, -0.2185f), V(0.018f, 0.007f, 0.01f), 0.002f, i % 4 == 0 ? C(0.6f, 0.3f, 0.12f, 0.8f) : d, V(5, 0, 0)); Tube(n, new[] { V(0.12f, 0.03f, -0.215f), V(0.18f, 0.012f, -0.18f), V(0.255f, 0.008f, -0.12f), V(0.25f, 0.02f, 0.12f), V(0.18f, 0.08f, 0.255f) }, _ => 0.0055f, d, 30, 7); Tube(n, new[] { V(-0.12f, 0.08f, 0.25f), V(-0.14f, 0.02f, 0.29f), V(-0.28f, 0.007f, 0.3f) }, _ => 0.0065f, Dark, 16, 7);
        Box(n, V(-0.155f, 0.265f, -0.1785f), V(0.058f, 0.055f, 0.0015f), C(0.85f, 0.78f, 0.36f, 0.95f), V(0, 0, 5)); Lines(n, V(-0.155f, 0.28f, -0.18f), 0.044f, 3, 0.013f, Dark, 8);
    });

    static void LeyMap(Node3D r) => On(r, "", n =>
    {
        var fr = C(0.3f, 0.2f, 0.11f, 0.95f); var faint = C(0.68f, 0.61f, 0.44f, 0.95f); var riv = C(0.45f, 0.55f, 0.6f, 0.95f); var red = C(0.6f, 0.13f, 0.1f, 0.8f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.848f, 0, -0.018f), V(0.04f, 1.1f, 0.034f), 0.006f, fr); RBox(n, V(0, s * 0.528f, -0.0175f), V(1.656f, 0.04f, 0.033f), 0.006f, fr); }
        // state lines, two rivers, mountains, a compass, and the sums in the margin
        foreach (var (x0, y0, x1, y1) in new[] { (-0.5f, 0.33f, -0.5f, 0.06f), (-0.66f, 0.17f, -0.36f, 0.17f), (-0.36f, 0.34f, -0.36f, -0.2f), (-0.5f, 0.06f, 0.0f, 0.06f), (-0.21f, 0.34f, -0.21f, -0.08f), (-0.36f, -0.06f, 0.04f, -0.06f), (-0.21f, 0.2f, 0.06f, 0.2f), (0.17f, 0.12f, 0.17f, -0.24f), (0.17f, 0.0f, 0.5f, 0.0f), (0.27f, -0.02f, 0.27f, -0.22f), (0.3f, 0.2f, 0.33f, 0.02f), (0.17f, 0.12f, 0.45f, 0.12f) }) Rod(n, V(-x0, y0, -0.0237f), V(-x1, y1, -0.0237f), 0.0011f, faint);
        Tube(n, new[] { V(-0.03f, 0.31f, -0.0242f), V(-0.08f, 0.16f, -0.0242f), V(-0.06f, 0.0f, -0.0242f), V(-0.12f, -0.12f, -0.0242f), V(-0.09f, -0.245f, -0.0242f) }, _ => 0.0018f, riv, 24, 5); Tube(n, new[] { V(0.42f, 0.28f, -0.0242f), V(0.2f, 0.25f, -0.0242f), V(0.04f, 0.1f, -0.0242f), V(-0.07f, 0.03f, -0.0242f) }, _ => 0.0015f, riv, 24, 5); for (int i = 0; i < 16; i++) { float x = 0.47f - (i % 4) * 0.035f - i / 4 * 0.03f, y = 0.27f - i / 4 * 0.12f + i % 2 * 0.02f; foreach (int s in new[] { -1, 1 }) Rod(n, V(x, y, -0.0239f), V(x + s * 0.012f, y - 0.017f, -0.0239f), 0.0012f, faint); }
        Torus(n, V(0.66f, -0.36f, -0.0235f), 0.06f, 0.0018f, Dark, V(90, 0, 0)); for (int i = 0; i < 8; i++) { float a = i * Mathf.Pi / 4; Rod(n, V(0.66f, -0.36f, -0.0243f), V(0.66f + Mathf.Cos(a) * (i % 2 == 0 ? 0.078f : 0.045f), -0.36f + Mathf.Sin(a) * (i % 2 == 0 ? 0.078f : 0.045f), -0.0243f), 0.0042f, i == 2 ? red : Dark, 0.0005f); } Lines(n, V(-0.08f, -0.42f, -0.0236f), 0.2f, 3, 0.017f, Dark, 12); Lines(n, V(0.745f, 0.3f, -0.0236f), 0.07f, 6, 0.017f, red, 14); for (int i = 0; i < 3; i++) Torus(n, V(0.42f, -0.2f, -0.0365f), 0.066f + i * 0.007f, 0.0013f, red, V(90 + i, i * 3, 0)); foreach (var (x, y) in new[] { (0.45f, -0.12f), (-0.45f, -0.19f), (0.5f, 0.24f), (-0.1f, 0.33f), (-0.69f, 0.05f) }) { Cyl(n, V(-x, y, -0.036f), 0.0022f, 0.022f, Steel, V(90, 0, 0), 8); Ball(n, V(-x, y, -0.048f), 0.0075f, red); }
        foreach (var (x, y, t) in new[] { (0.62f, 0.44f, 5f), (-0.7f, 0.43f, -6f) }) { var q = new Node3D { Position = V(x, y, -0.0245f), RotationDegrees = V(0, 0, t) }; n.AddChild(q); Box(q, Vector3.Zero, V(0.1f, 0.08f, 0.002f), C(0.85f, 0.78f, 0.36f, 0.95f)); Lines(q, V(0, 0.022f, -0.0018f), 0.078f, 4, 0.015f, Dark, (int)(x * 70)); }
    });

    static void Crack(Node3D r) => On(r, "", n =>
    {
        var d = C(0.05f, 0.047f, 0.043f, 1f); var dust = C(0.36f, 0.34f, 0.3f, 1f); var pl = C(0.5f, 0.48f, 0.44f, 1f); var g = new Random(1390); float U() => (float)g.NextDouble();
        for (int i = 0; i < 26; i++) { var p = V(-0.85f + U() * 1.6f, 0.65f - U() * 1.1f, -0.003f); for (int j = 0; j < 3; j++) { var q = p + V(U() * 0.1f - 0.05f, -0.02f - U() * 0.06f, 0); Rod(n, p, q, 0.0022f, d, 0.0012f); p = q; } }   // hairs off the big one
        for (int i = 0; i < 22; i++) { float a = U() * 360; Box(n, V(-0.8f + U() * 1.5f, 0.6f - U() * 1.1f, -0.006f), V(0.02f + U() * 0.04f, 0.015f + U() * 0.025f, 0.006f), pl, V(U() * 20 - 10, U() * 20 - 10, a)); }   // plaster lifting
        for (int i = 0; i < 70; i++) Blob(n, V(-0.7f + U() * 1.6f, -1.33f, -0.04f - U() * 0.24f), 0.006f + U() * 0.011f, i % 3 == 0 ? pl : dust, V(1, 0.6f, 1), i, 0.25f, 5, 6); for (int i = 0; i < 10; i++) { float x = -0.8f + U() * 1.6f, y = 0.3f - U() * 0.7f; Rod(n, V(x, y, -0.0025f), V(x + 0.004f, y - 0.1f - U() * 0.12f, -0.0022f), 0.0045f, dust, 0.001f); }
    });

    // ---------------------------------------------------------------- 140

    static void Tome(Node3D r, bool signed) => On(r, "", n =>
    {
        float t = signed ? 0.05f : 0.036f, top = signed ? 0.0618f : 0.0478f, mid = 0.004f + t / 2; var cover = signed ? C(0.05f, 0.05f, 0.056f, 0.95f) : C(0.2f, 0.245f, 0.31f, 0.98f); var g = signed ? C(0.5f, 0.42f, 0.24f, 0.7f, 0.2f) : C(0.75f, 0.75f, 0.72f, 0.9f); var pg = C(0.68f, 0.64f, 0.55f, 0.95f);
        // raised bands on the spine, a joint along the cover, page edges, a head band and a ribbon
        for (int i = 0; i < 5; i++) RBox(n, V(-0.0875f, mid, -0.088f + i * 0.044f), V(0.005f, t + 0.004f, 0.008f), 0.0018f, cover); foreach (float y in new[] { top + 0.0001f }) Box(n, V(-0.071f, y, 0), V(0.0025f, 0.0008f, 0.232f), C(0.02f, 0.02f, 0.022f, 1)); for (int i = 0; i < 7; i++) { Box(n, V(0.002f, 0.0105f + i * (t - 0.008f) / 7, 0.1153f), V(0.15f, 0.0007f, 0.0007f), pg); Box(n, V(0.0812f, 0.0112f + i * (t - 0.008f) / 7, 0), V(0.0007f, 0.0007f, 0.222f), pg); } foreach (int s in new[] { -1, 1 }) Rod(n, V(-0.077f, mid - t * 0.4f, s * 0.1158f), V(-0.077f, mid + t * 0.4f, s * 0.1158f), 0.002f, C(0.5f, 0.1f, 0.1f, 0.9f));
        Tube(n, new[] { V(0.01f, mid + 0.002f, 0.112f), V(0.012f, mid - 0.004f, 0.128f), V(0.016f, 0.0025f, 0.137f), V(0.022f, 0.0015f, 0.158f) }, _ => 0.0018f, C(0.42f, 0.06f, 0.07f, 0.9f), 16, 5);
        // the border and the device
        foreach (int s in new[] { -1, 1 }) { Box(n, V(0.006f, top, s * 0.11f), V(0.142f, 0.0006f, 0.0016f), g); Box(n, V(0.006f + s * 0.0702f, top, 0), V(0.0016f, 0.0006f, 0.2184f), g); foreach (int q in new[] { -1, 1 }) if (signed) { Box(n, V(0.006f + s * 0.06f, top + 0.0002f, q * 0.1f), V(0.009f, 0.0006f, 0.009f), g, V(0, 45, 0)); } }
        if (signed) { var c = V(0.006f, top, 0.05f); Torus(n, c, 0.022f, 0.0009f, g); Ball(n, c, 0.007f, g, V(1, 0.15f, 1)); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Rod(n, c + V(Mathf.Cos(a) * 0.01f, 0, Mathf.Sin(a) * 0.01f), c + V(Mathf.Cos(a) * (i % 2 == 0 ? 0.031f : 0.02f), 0, Mathf.Sin(a) * (i % 2 == 0 ? 0.031f : 0.02f)), 0.0014f, g, 0.0003f); } var w = C(0.13f, 0.12f, 0.115f, 1f); foreach (var (x, z) in new[] { (0.081f, 0.117f), (0.081f, -0.117f), (0.083f, 0.03f), (0.02f, 0.1187f) }) Ball(n, V(x, top - 0.0035f, z), 0.0045f, w, V(1, 0.9f, 1)); }
        else { Lines0(n, V(0.03f, top + 0.0005f, 0.062f)); Box(n, V(-0.045f, top + 0.0001f, 0.088f), V(0.045f, 0.0007f, 0.02f), Paper); LinesFlat(n, V(-0.045f, top + 0.0006f, 0.083f), 0.036f, 2, 0.008f, Dark, 6); }
    });
    static void Lines0(Node3D n, Vector3 at) => LinesFlat(n, at, 0.055f, 3, 0.0085f, C(0.92f, 0.88f, 0.8f, 0.9f), 4);

    static void Lid(Node3D r) => On(r, "", n =>
    {
        var g = C(0.24f, 0.26f, 0.28f, 0.65f, 0.2f); var k = C(0.05f, 0.05f, 0.05f, 0.9f); foreach (int s in new[] { -1, 1 })
        {
            for (int i = 0; i < 12; i++) Box(n, V(-0.33f + i * 0.06f, 0.03f, s * 0.2562f), V(0.018f, 0.056f, 0.0025f), k, V(0, 0, 38)); for (int i = 0; i < 8; i++) Box(n, V(s * 0.3672f, 0.03f, -0.21f + i * 0.06f), V(0.0025f, 0.056f, 0.018f), k, V(-38, 0, 0));
            for (int i = 0; i < 9; i++) BoltZ(n, V(-0.32f + i * 0.08f, 0.262f, s * 0.2525f), 0.0075f, Steel); for (int i = 0; i < 6; i++) BoltX(n, V(s * 0.3625f, 0.262f, -0.2f + i * 0.08f), 0.0075f, Steel); RBox(n, V(s * 0.24f, 0.304f, 0), V(0.09f, 0.012f, 0.09f), 0.003f, g); foreach (int t in new[] { -1, 1 }) { BoltY(n, V(s * 0.24f - 0.034f, 0.313f, t * 0.034f), 0.0075f, Steel); BoltY(n, V(s * 0.24f + 0.034f, 0.313f, t * 0.034f), 0.0075f, Steel); RBox(n, V(s * 0.352f, 0.15f, t * 0.242f), V(0.026f, 0.29f, 0.026f), 0.004f, g); }
            Rod(n, V(-0.33f, 0.008f, s * 0.24f), V(0.33f, 0.008f, s * 0.24f), 0.011f, k); Rod(n, V(s * 0.35f, 0.008f, -0.23f), V(s * 0.35f, 0.008f, 0.23f), 0.011f, k);   // the seal round its foot
        }
        Box(n, V(0, 0.21f, -0.2522f), V(0.26f, 0.05f, 0.003f), C(0.75f, 0.74f, 0.68f, 0.9f)); Lines(n, V(0, 0.222f, -0.2543f), 0.21f, 2, 0.022f, k, 140); foreach (float x in new[] { -0.12f, 0.12f }) RBox(n, V(x, 0.296f + 0.006f, 0), V(0.02f, 0.012f, 0.44f), 0.004f, g);
    });

    static void SealCase(Node3D r) => On(r, "", n => { foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) { RBox(n, V(s * 0.172f, 0.055f, t * 0.132f), V(0.05f, 0.108f, 0.05f), 0.012f, Dark); BoltY(n, V(s * 0.172f, 0.111f, t * 0.132f), 0.006f, Steel); } foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.12f, 0.043f, -0.161f), V(0.022f, 0.012f, 0.006f), 0.002f, Dark); for (int i = 0; i < 3; i++) RBox(n, V(-0.07f + i * 0.07f, 0.1065f, 0.095f), V(0.045f, 0.004f, 0.03f), 0.0015f, C(0.16f, 0.18f, 0.2f, 0.75f)); });

    static void BurnTray(Node3D r) => On(r, "", n =>
    {
        // a gas ring on the shelf, its hose and tap; scorching; a page that didn't quite go
        Torus(n, V(0, 0.33f, 0), 0.075f, 0.013f, Dark); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Cyl(n, V(Mathf.Cos(a) * 0.075f, 0.345f, Mathf.Sin(a) * 0.075f), 0.0042f, 0.01f, Brass, null, 8); } for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + 0.78f; Rod(n, V(Mathf.Cos(a) * 0.075f, 0.31f, Mathf.Sin(a) * 0.075f), V(Mathf.Cos(a) * 0.1f, 0.375f, Mathf.Sin(a) * 0.1f), 0.006f, Steel); } Rod(n, V(0.07f, 0.33f, 0), V(0.2f, 0.33f, 0), 0.009f, Brass); Cyl(n, V(0.17f, 0.352f, 0), 0.0055f, 0.03f, Brass, null, 10); RBox(n, V(0.17f, 0.37f, 0), V(0.042f, 0.009f, 0.011f), 0.003f, C(0.6f, 0.12f, 0.08f)); Tube(n, new[] { V(0.2f, 0.33f, 0), V(0.27f, 0.3f, 0.02f), V(0.28f, 0.12f, 0.06f), V(0.24f, 0.012f, 0.13f), V(0.1f, 0.01f, 0.22f) }, _ => 0.0105f, C(0.42f, 0.2f, 0.1f, 0.95f), 28, 8);
        for (int i = 0; i < 18; i++) { float a = i * 2.4f; Box(n, V(Mathf.Cos(a) * 0.0075f * i, 0.7775f + i % 4 * 0.003f, Mathf.Sin(a) * 0.0075f * i), V(0.035f, 0.0012f, 0.022f), i % 3 == 0 ? C(0.42f, 0.4f, 0.37f, 1) : C(0.07f, 0.065f, 0.06f, 1), V(i * 7 % 30 - 15, i * 61, i * 11 % 24 - 12)); } Box(n, V(0.045f, 0.793f, -0.05f), V(0.075f, 0.0012f, 0.055f), Paper, V(9, 32, 5)); for (int i = 0; i < 6; i++) Ball(n, V(0.045f + 0.03f * Mathf.Cos(i * 1.05f + 0.6f), 0.7935f, -0.05f + 0.024f * Mathf.Sin(i * 1.05f + 0.6f)), 0.0125f, C(0.06f, 0.05f, 0.045f, 1), V(1, 0.15f, 1)); Torus(n, V(0, 0.842f, 0), 0.217f, 0.0065f, Steel); foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(s * 0.214f, 0.835f, -0.04f), V(s * 0.262f, 0.845f, -0.034f), V(s * 0.262f, 0.845f, 0.034f), V(s * 0.214f, 0.835f, 0.04f) }, _ => 0.007f, Dark, 16, 8); foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.13f, 0.008f, t * 0.13f), 0.022f, 0.016f, Dark, null, 12); }
    });

    static void Relics(Node3D r)
    {
        var fr = C(0.17f, 0.13f, 0.1f, 0.95f); var bz = C(0.36f, 0.27f, 0.14f, 0.7f, 0.25f); var gd = Brass;
        On(r, "", n =>
        {
            RBox(n, V(0, 0.045f, 0), V(1.74f, 0.09f, 0.54f), 0.012f, fr); RBox(n, V(0, 0.79f, 0), V(1.74f, 0.028f, 0.54f), 0.008f, fr); RBox(n, V(0, 1.655f, 0), V(1.62f, 0.03f, 0.44f), 0.01f, fr); for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) { var c = V(-0.55f + i * 0.55f, 0.27f + j * 0.33f, -0.2525f); RBox(n, c, V(0.49f, 0.28f, 0.012f), 0.004f, AnnexKit.Mat("wood.jpg", new Color(0.8f, 0.72f, 0.66f))); foreach (int s in new[] { -1, 1 }) { Box(n, c + V(0, s * 0.115f, -0.0075f), V(0.42f, 0.006f, 0.003f), fr); Box(n, c + V(s * 0.21f, 0, -0.0075f), V(0.006f, 0.224f, 0.003f), fr); BoltZ(n, c + V(s * 0.04f, 0.02f, -0.0085f), 0.0065f, gd); } Tube(n, new[] { c + V(-0.04f, 0.02f, -0.01f), c + V(-0.034f, 0.0f, -0.028f), c + V(0.034f, 0.0f, -0.028f), c + V(0.04f, 0.02f, -0.01f) }, _ => 0.0045f, gd, 18, 7); RBox(n, c + V(0, 0.075f, -0.0085f), V(0.08f, 0.03f, 0.003f), 0.001f, gd); Box(n, c + V(0, 0.075f, -0.0108f), V(0.066f, 0.02f, 0.001f), Paper); }
            // the lock on the glass, shelf pegs, a strip of cloth under each row
            RBox(n, V(0, 0.835f, -0.2445f), V(0.045f, 0.055f, 0.01f), 0.003f, gd); Cyl(n, V(0, 0.838f, -0.2505f), 0.006f, 0.002f, Dark, V(90, 0, 0), 12); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.822f, 1.178f, 0.06f + t * 0.13f), 0.0065f, 0.018f, gd, V(0, 0, 90), 10); Box(n, V(0, 0.8055f, 0.02f), V(1.6f, 0.006f, 0.4f), C(0.23f, 0.07f, 0.07f, 1f)); Rod(n, V(-0.8f, 1.578f, -0.19f), V(0.8f, 1.578f, -0.19f), 0.014f, C(0.8f, 0.77f, 0.66f, 0.7f));
        });
        if (r.FindChild("M", true, false) is Node3D m3) Mask(m3, false);
        for (int i = 0; i < 6; i++) { int j = i; On(r, "Relic" + i, n => { var q = new Node3D { Position = V(0, 0.0122f, -0.16f), RotationDegrees = V(20, 0, 0) }; n.AddChild(q); LinesFlat(q, V(0, 0.0004f, -0.013f), 0.13f, 3, 0.012f, Dark, j); switch (j)
        {
            case 0: foreach (float y in new[] { 0.1f, 0.138f }) Torus(n, V(0, y, 0), 0.0925f + (y - 0.1f) * 0.15f, 0.003f, C(0.24f, 0.17f, 0.09f, 0.8f)); for (int k = 0; k < 10; k++) { float a = k * Mathf.Tau / 10; Rod(n, V(Mathf.Cos(a) * 0.095f, 0.106f, Mathf.Sin(a) * 0.095f), V(Mathf.Cos(a + 0.3f) * 0.1f, 0.133f, Mathf.Sin(a + 0.3f) * 0.1f), 0.0024f, C(0.24f, 0.17f, 0.09f, 0.8f)); } break;
            case 1: Rod(n, V(-0.1f, 0.0855f, 0), V(-0.092f, 0.058f, 0), 0.008f, bz); Rod(n, V(-0.1f, 0.0855f, 0), V(-0.106f, 0.113f, 0), 0.008f, bz); Ball(n, V(-0.216f, 0.0775f, 0), 0.018f, bz); for (int k = 0; k < 6; k++) Torus(n, V(-0.115f - k * 0.0155f, 0.084f - k * 0.0011f, 0), 0.0135f, 0.0018f, C(0.4f, 0.06f, 0.05f, 1f), V(0, 0, 90)); for (int k = 0; k < 5; k++) Box(n, V(0.0f + k * 0.028f, 0.0885f + k * 0.0019f, -0.0045f), V(0.012f, 0.0035f, 0.0014f), Dark, V(0, 0, k % 2 * 80 - 36)); break;
            case 2: { var p = new Vector3[19]; for (int k = 0; k < 19; k++) { float a = k * Mathf.Tau / 18; p[k] = V(Mathf.Cos(a) * 0.08f, 0.02f, Mathf.Sin(a) * 0.06f); } Tube(n, p, _ => 0.0022f, Dark, 36, 5); Ball(n, V(0, 0.018f, -0.083f), 0.018f, bz, V(0.8f, 0.7f, 1.2f)); foreach (int s in new[] { -1, 1 }) Rod(n, V(s * 0.012f, 0.018f, -0.095f), V(s * 0.018f, 0.018f, -0.118f), 0.0042f, C(0.72f, 0.66f, 0.52f, 0.95f), 0.001f); break; }
            case 4: Rod(n, V(0.04f, 0.245f, 0.0f), V(0.108f, 0.19f, 0.003f), 0.0055f, C(0.3f, 0.27f, 0.23f, 1)); Blob(n, V(0.075f, 0.014f, -0.05f), 0.016f, C(0.42f, 0.38f, 0.33f, 1f), V(1, 0.7f, 1), 4, 0.25f, 7, 9); break;
            case 5: for (int k = 0; k < 9; k++) { float a = k * Mathf.Tau / 9; Ball(n, V(Mathf.Cos(a) * 0.075f, 0.09f + Mathf.Sin(a) * 0.074f, -0.013f), 0.0045f, k % 2 == 0 ? C(0.4f, 0.06f, 0.05f, 0.4f) : gd); } Rod(n, V(0, 0, 0.012f), V(0, 0.03f, 0.008f), 0.02f, Dark); break;
        } }); }
    }

    static void Carving(Node3D r) => On(r, "", n =>
    {
        var st = C(0.33f, 0.31f, 0.285f, 1f); var hi = C(0.5f, 0.47f, 0.42f, 1f); var red = C(0.33f, 0.09f, 0.07f, 1f); var g = new Random(1400); float U() => (float)g.NextDouble();
        // a border of signs, doors in the steps, smoke, shields and tall hats on the soldiers, bound people between them, damage
        foreach (int s in new[] { -1, 1 }) { RBox(n, V(0, s * 0.676f, -0.064f), V(2.26f, 0.018f, 0.014f), 0.004f, hi); RBox(n, V(s * 1.126f, 0, -0.064f), V(0.018f, 1.334f, 0.014f), 0.004f, hi); for (int i = 0; i < 9; i++) { var at = V(s * 1.092f, 0.56f - i * 0.135f, -0.063f); switch ((i + (s > 0 ? 2 : 0)) % 4) { case 0: Torus(n, at, 0.015f, 0.0045f, hi, V(90, 0, 0)); break; case 1: Box(n, at, V(0.032f, 0.007f, 0.01f), hi); Box(n, at, V(0.007f, 0.045f, 0.0105f), hi); break; case 2: for (int k = -1; k <= 1; k++) Box(n, at + V(0, k * 0.013f, 0), V(0.032f, 0.006f, 0.01f), hi, V(0, 0, 18)); break; default: Box(n, at, V(0.024f, 0.024f, 0.01f), hi, V(0, 0, 45)); break; } } }
        for (int i = 0; i < 5; i++) { float w = 1.0f - i * 0.18f; int c = 7 - i; for (int j = 0; j < c; j++) { float x = (j - (c - 1) / 2f) * w / (c + 0.3f); if (Mathf.Abs(x) < 0.06f) continue; Box(n, V(x, -0.215f + i * 0.13f, -0.0795f - i * 0.004f), V(0.032f, 0.066f, 0.004f), st); } Box(n, V(0, -0.142f + i * 0.13f, -0.0795f - i * 0.004f), V(w * 0.98f, 0.009f, 0.007f), st); } for (int i = 0; i < 13; i++) Box(n, V(0, -0.225f + i * 0.036f, -0.0952f), V(0.096f, 0.006f, 0.005f), hi);
        foreach (int s in new[] { -1, 1 }) for (int j = 0; j < 3; j++) Tube(n, new[] { V(s * (0.12f + j * 0.14f), 0.36f - j * 0.12f, -0.066f), V(s * (0.2f + j * 0.14f), 0.42f - j * 0.12f, -0.066f), V(s * (0.17f + j * 0.15f), 0.47f - j * 0.12f, -0.066f), V(s * (0.26f + j * 0.15f), 0.5f - j * 0.12f, -0.066f) }, t => 0.011f - 0.006f * t, hi, 18, 7); foreach (int s in new[] { -1, 1 }) Ball(n, V(s * 0.04f, 0.545f, -0.088f), 0.015f, st, V(1.3f, 0.7f, 0.5f)); for (int i = 0; i < 7; i++) Cyl(n, V(-0.054f + i * 0.018f, 0.475f, -0.0895f), 0.0075f, 0.028f, hi, V(180, 0, 0), 5, 0.001f);
        for (int i = 0; i < 12; i++) { float x = -1.0f + i * 0.182f, h = i is 5 or 6 ? 0.42f : 0.33f; Cyl(n, V(x, -0.63f + h * 0.84f + 0.056f, -0.073f), 0.026f, 0.05f, i is 5 or 6 ? red : hi, null, 8, 0.004f); foreach (int s in new[] { -1, 1 }) { Box(n, V(x + s * 0.016f, -0.63f + h * 0.86f, -0.0935f), V(0.013f, 0.006f, 0.004f), Dark); Rod(n, V(x + s * 0.04f, -0.63f + h * 0.62f, -0.078f), V(x + s * 0.058f, -0.63f + h * 0.42f, -0.084f), 0.0095f, hi); } Cyl(n, V(x - 0.03f, -0.63f + h * 0.34f, -0.0875f), 0.033f, 0.01f, i % 2 == 0 ? red : st, V(90, 0, 0), 18); Ball(n, V(x - 0.03f, -0.63f + h * 0.34f, -0.0935f), 0.0085f, hi); Cyl(n, V(x + 0.06f, -0.625f + h * 1.17f, -0.072f), 0.0125f, 0.05f, hi, null, 5, 0.001f); if (i < 11) { float mx = x + 0.106f; Ball(n, V(mx, -0.575f, -0.066f), 0.016f, st); RBox(n, V(mx, -0.613f, -0.066f), V(0.032f, 0.045f, 0.016f), 0.006f, st); } }
        for (int k = 0; k < 4; k++) { var p = V(-0.9f + k * 0.55f, k % 2 == 0 ? 0.66f : -0.66f, -0.0615f); for (int i = 0; i < 6; i++) { var q = p + V(U() * 0.1f - 0.02f, (k % 2 == 0 ? -1 : 1) * (0.03f + U() * 0.05f), 0); Rod(n, p, q, 0.0032f, C(0.16f, 0.15f, 0.14f, 1), 0.0022f); p = q; } }
    });

    static void Mask(Node3D r, bool priest) => On(r, "", n =>
    {
        var bz = priest ? C(0.42f, 0.31f, 0.11f, 0.6f, 0.35f) : C(0.26f, 0.19f, 0.1f, 0.75f, 0.25f); var hi = priest ? C(0.62f, 0.49f, 0.22f, 0.5f, 0.35f) : C(0.44f, 0.34f, 0.2f, 0.65f, 0.25f); var red = C(0.4f, 0.06f, 0.05f, 0.8f); var k = C(0.02f, 0.02f, 0.02f, 1f); var c = V(0, 0, 0.03f); var e = V(0.111f, 0.1575f, 0.0945f);
        // a rolled rim, a band across the brow with a row of studs, lines cut down the cheeks, a grille of teeth
        Over(n, c, e, 0.0045f, hi, (-72, 26), (-40, 34), (0, 37), (40, 34), (72, 26)); Over(n, c, e, 0.0035f, hi, (-70, 36), (-40, 46), (0, 49), (40, 46), (70, 36)); for (int i = 0; i < 9; i++) Ball(n, Ell(c, e, -62 + i * 15.5f, 31 + 10 * Mathf.Cos((i - 4) * 0.36f), 1.012f), 0.0045f, i == 4 ? red : hi);
        foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 3; i++) Over(n, c, e, 0.0022f, bz, (s * (34 + i * 9), 4 - i * 3), (s * (32 + i * 9), -18), (s * (24 + i * 8), -40)); Over(n, c, e, 0.004f, hi, (s * 40, 84), (s * 74, 66), (s * 82, 40), (s * 88, 0), (s * 78, -40), (s * 50, -66), (s * 10, -84)); Rod(n, V(s * 0.106f, 0.02f, 0.03f), V(s * 0.12f, 0.02f, 0.04f), 0.007f, hi); Tube(n, new[] { V(s * 0.116f, 0.02f, 0.04f), V(s * 0.112f, 0.012f, 0.085f), V(s * 0.06f, 0.0f, 0.125f) }, _ => 0.0052f, C(0.12f, 0.07f, 0.05f, 1), 14, 7); Tube(n, new[] { V(s * 0.02f, 0.008f, -0.067f), V(s * 0.046f, 0.001f, -0.0645f), V(s * 0.074f, 0.013f, -0.05f) }, _ => 0.0042f, hi, 10, 6); }
        for (int i = 0; i < 6; i++) Cyl(n, V(-0.0225f + i * 0.009f, -0.085f, -0.0615f + Mathf.Abs(i - 2.5f) * 0.0007f), 0.0032f, 0.013f, C(0.72f, 0.66f, 0.52f, 0.8f), null, 7, 0.0012f); foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(-0.033f, -0.085f + s * 0.009f, -0.057f), V(0, -0.085f + s * 0.0105f, -0.0625f), V(0.033f, -0.085f + s * 0.009f, -0.057f) }, _ => 0.0035f, hi, 10, 6);
        if (priest) { Ball(n, V(0, 0.105f, -0.052f), 0.0145f, red, V(1, 1.3f, 0.7f)); Torus(n, V(0, 0.105f, -0.052f), 0.0165f, 0.003f, hi, V(68, 0, 0)); foreach (int s in new[] { -1, 1 }) for (int j = 0; j < 2; j++) for (int i = 0; i < 6; i++) Ball(n, V(s * (0.104f + j * 0.012f), -0.02f - i * 0.0135f, -0.002f + j * 0.018f), i == 5 ? 0.0075f : 0.0045f, i == 5 ? red : hi); for (int i = 0; i < 9; i++) { float a = Mathf.Pi * (i + 0.5f) / 9, q = 0.13f + (i == 4 ? 0.07f : 0); Ball(n, V(Mathf.Cos(a) * (0.12f + q * 0.5f), 0.08f + Mathf.Sin(a) * (0.1f + q * 0.8f), 0.02f), 0.0072f, i % 2 == 0 ? red : hi); } }
        else { foreach (var (y, p) in new[] { (22f, 62f), (-50f, 8f), (12f, -58f) }) Ball(n, Ell(c, e, y, p, 0.985f), 0.011f, C(0.2f, 0.3f, 0.24f, 1f), V(1.3f, 0.8f, 1)); Over(n, c, e, 0.0016f, k, (14, 62), (20, 50), (12, 42)); }
    });

    static void Spear(Node3D r) => On(r, "", n =>
    {
        var hi = C(0.52f, 0.42f, 0.24f, 0.45f, 0.35f); var lea = C(0.14f, 0.08f, 0.06f, 1f); var red = C(0.4f, 0.06f, 0.05f, 1f); Tube(n, new[] { V(0, 1.98f, -0.0065f), V(0, 2.06f, -0.0105f), V(0, 2.2f, -0.003f) }, t => 0.0035f - 0.0022f * t, hi, 10, 6); Tube(n, new[] { V(0, 1.98f, 0.0065f), V(0, 2.06f, 0.0105f), V(0, 2.2f, 0.003f) }, t => 0.0035f - 0.0022f * t, hi, 10, 6); foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(s * 0.015f, 1.95f, 0), V(s * 0.05f, 1.965f, 0), V(s * 0.062f, 1.995f, 0) }, t => 0.0075f - 0.005f * t, hi, 10, 7);
        for (int i = 0; i < 9; i++) Torus(n, V(0, 1.825f + i * 0.0085f, 0), 0.0165f, 0.0042f, i % 3 == 0 ? red : lea); for (int i = 0; i < 24; i++) Torus(n, V(0, 0.9f + i * 0.0105f, 0), 0.0152f, 0.0045f, lea, V(8, 0, 0)); Cyl(n, V(0, 0.035f, 0), 0.019f, 0.09f, hi, null, 14); Cyl(n, V(0, -0.025f, 0), 0.003f, 0.05f, hi, null, 10, 0.017f); for (int i = 0; i < 6; i++) { var a = V(Mathf.Cos(i) * 0.05f, 1.7f, Mathf.Sin(i) * 0.05f); Ball(n, a, 0.0085f, i % 2 == 0 ? hi : C(0.72f, 0.66f, 0.52f, 0.95f)); if (i % 2 == 0) Tube(n, new[] { a, a + V(0.006f, -0.05f, 0.004f), a + V(0.0f, -0.11f, 0.01f) }, t => 0.0085f * Mathf.Sin(Mathf.Pi * (0.15f + t * 0.83f)) + 0.0008f, C(0.12f, 0.12f, 0.13f, 1), 10, 6); }
    });

    static void Staff(Node3D r) => On(r, "", n =>
    {
        var gd = C(0.5f, 0.38f, 0.15f, 0.55f, 0.35f); var bone = C(0.7f, 0.64f, 0.5f, 0.95f); var red = C(0.42f, 0.05f, 0.05f, 0.9f); for (int i = 0; i < 10; i++) { float a = i * Mathf.Tau / 10; Rod(n, V(Mathf.Cos(a) * 0.12f, 1.92f + Mathf.Sin(a) * 0.12f, 0), V(Mathf.Cos(a) * 0.168f, 1.92f + Mathf.Sin(a) * 0.168f, 0), 0.0095f, gd, 0.001f); } for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + 0.78f; Tube(n, new[] { V(Mathf.Cos(a) * 0.105f, 1.92f + Mathf.Sin(a) * 0.105f, 0), V(Mathf.Cos(a) * 0.075f, 1.92f + Mathf.Sin(a) * 0.075f, -0.03f), V(Mathf.Cos(a) * 0.035f, 1.92f + Mathf.Sin(a) * 0.035f, -0.048f) }, t => 0.0075f - 0.0035f * t, gd, 10, 7); }
        foreach (float y in new[] { 0.06f, 0.5f, 0.98f, 1.24f, 1.62f, 1.74f }) Torus(n, V(0, y, 0), 0.0205f, 0.006f, gd); for (int k = 0; k < 2; k++) { var p = new Vector3[41]; for (int i = 0; i <= 40; i++) { float a = i * 0.62f + k * Mathf.Pi; p[i] = V(Mathf.Cos(a) * 0.0195f, 1.27f + i * 0.0083f, Mathf.Sin(a) * 0.0195f); } Tube(n, p, _ => 0.0042f, k == 0 ? red : gd, 80, 6); } for (int i = 0; i < 20; i++) Torus(n, V(0, 1.005f + i * 0.0115f, 0), 0.0195f, 0.005f, C(0.16f, 0.09f, 0.07f, 1), V(6, 0, 0)); Cyl(n, V(0, 0.012f, 0), 0.012f, 0.05f, gd, null, 12, 0.023f);
        foreach (int s in new[] { -1, 1 }) for (int j = 0; j < 2; j++) { var a = V(s * (0.075f - j * 0.035f), 1.835f - j * 0.02f, 0); var b = a + V(s * 0.01f, -0.12f - j * 0.05f, 0.01f); Rod(n, a, b, 0.002f, Dark); Rod(n, b, b + V(0, -0.05f, 0), 0.0075f, bone, 0.0045f); foreach (float t in new[] { 0.3f, 0.6f }) Ball(n, a.Lerp(b, t), 0.007f, t < 0.5f ? red : gd); Ball(n, b, 0.0095f, bone); }
    });

    static void Robe(Node3D r) => On(r, "", n =>
    {
        var l = C(0.26f, 0.14f, 0.11f, 0.98f); var bz = C(0.4f, 0.31f, 0.17f, 0.65f, 0.25f); var red = C(0.36f, 0.05f, 0.05f, 0.95f); var bone = C(0.7f, 0.64f, 0.5f, 0.95f); var fur = C(0.13f, 0.1f, 0.085f, 1f); var g = new Random(1401);
        // fur at the neck, studs round the mantle, shoulder plates, a string of finger bones, the belt's boss and a sash
        for (int i = 0; i < 70; i++) { float a = i * Mathf.Tau / 35 + (float)g.NextDouble() * 0.1f, w = 0.105f + i % 2 * 0.03f; var p = V(Mathf.Cos(a) * w, 1.515f - i % 2 * 0.012f, Mathf.Sin(a) * w * 0.85f); Rod(n, p, p + V(Mathf.Cos(a) * 0.045f, -0.026f - (float)g.NextDouble() * 0.02f, Mathf.Sin(a) * 0.042f), 0.013f, fur, 0.002f); } for (int i = 0; i < 26; i++) { float a = i * Mathf.Tau / 26; Ball(n, V(Mathf.Cos(a) * 0.283f, 1.325f, Mathf.Sin(a) * 0.2265f), 0.0085f, bz); }
        foreach (int s in new[] { -1, 1 }) for (int j = 0; j < 3; j++) { RBox(n, V(s * (0.2f + j * 0.034f), 1.472f - j * 0.036f, 0), V(0.075f, 0.014f, 0.17f - j * 0.012f), 0.005f, bz, V(0, 0, s * (-24 - j * 14))); foreach (int t in new[] { -1, 1 }) Ball(n, V(s * (0.206f + j * 0.036f), 1.481f - j * 0.037f, t * (0.068f - j * 0.006f)), 0.0065f, bone); }
        for (int i = 0; i < 11; i++) { float t = (i - 5) / 5f; var p = V(t * 0.12f, 1.395f - (1 - t * t) * 0.075f, -0.205f + t * t * 0.045f); Rod(n, p, p + V(t * 0.008f, -0.036f, -0.004f), 0.0068f, bone, 0.0045f); Ball(n, p, 0.0075f, i % 3 == 0 ? red : bone); } Cyl(n, V(0, 0.99f, -0.212f), 0.042f, 0.016f, bz, V(90, 0, 0), 26); Ball(n, V(0, 0.99f, -0.221f), 0.017f, red, V(1, 1, 0.5f)); for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; Ball(n, V(Mathf.Cos(a) * 0.032f, 0.99f + Mathf.Sin(a) * 0.032f, -0.2205f), 0.0045f, bz); }
        foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(s * 0.05f, 0.975f, -0.2f), V(s * 0.062f, 0.78f, -0.196f), V(s * 0.056f, 0.55f, -0.192f) }, t => 0.017f + 0.007f * t, red, 14, 8); for (int i = 0; i < 18; i++) { float a = i * Mathf.Tau / 18; var c = V(Mathf.Cos(a) * 0.2075f, 0, Mathf.Sin(a) * 0.1725f); Ball(n, c + V(0, 0.7f, 0), 0.0075f, bz); Rod(n, c + V(0, 0.96f, 0), c + V(0, 0.74f, 0), 0.0022f, l); }
    });
}
