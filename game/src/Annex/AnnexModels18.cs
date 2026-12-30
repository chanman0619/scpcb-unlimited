using System.Linq;
using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-146, 147, 151, 152 and 154. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels18
{
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Walnut => AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.42f, 0.28f));
    static StandardMaterial3D Marble => Tex("granite.png", 1.3f, 0.7f, 0, new Color(1.5f, 1.46f, 1.38f));
    static StandardMaterial3D Bronze => C(0.5f, 0.32f, 0.15f, 0.5f, 0.35f);
    static StandardMaterial3D Linen => C(0.66f, 0.63f, 0.56f, 1f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "head146": Head(r); return true;
            case "pedestal146": Pedestal(r); return true;
            case "sheet146": Sheet(r); return true;
            case "folded146": Folded(r); return true;
            case "column146": Column(r); return true;
            case "laurel146": Laurel(r, 146); return true;
            case "laurel146b": Laurel(r, 641); return true;
            case "couch146": Couch(r); return true;
            case "screen146": Screen(r); return true;
            case "tv147": Tv(r); return true;
            case "phono147": Phono(r); return true;
            case "dial147": Dial(r); return true;
            case "chair147": Chair(r); return true;
            case "rug147": Rug(r); return true;
            case "table147": Table(r); return true;
            case "lamp147": Lamp(r); return true;
            case "dome147": Dome(r); return true;
            case "coats147": Coats(r); return true;
            case "tray147": Tray(r); return true;
            case "window147": Window(r); return true;
            case "easel151": Easel(r); return true;
            case "painting151": Painting(r); return true;
            case "cover151": Cover(r); return true;
            case "wrapped151": Wrapped(r); return true;
            case "held151": { var n = Sub(r, "", Vector3.Zero); n.Scale = Vector3.One * 0.62f; Wrapped(n); return true; }   // (in the hands: smaller, or it is all there is to see)
            case "cabinet151": Cabinet(r); return true;
            case "names151": Names(r); return true;
            case "book152": Book(r); return true;
            case "lamp152": Pendant(r); return true;
            case "printer152": Printer(r); return true;
            case "bracelets154": Bracelets(r); return true;
            case "stand154": Stand(r); return true;
            case "target154": Target(r); return true;
            case "dart154": Dart(r); return true;
            case "gunrack154": GunRack(r); return true;
            case "photos154": Photos(r); return true;
            case "bow154": Bow(r); return true;
            case "hold154": Hold(r); return true;
        }
        return AnnexModels18b.Make(name, r);
    }

    // ---------------------------------------------------------------- 146

    static System.Threading.Tasks.Task<AnnexSdf.Data>? _head; static ArrayMesh? _headMesh; public static readonly Vector3 EyeAt = new(0.034f, 0.205f, -0.0835f);
    static float Wave(Vector3 p) { float a = Mathf.Atan2(p.X, p.Z), h = p.Y; return 0.0042f * Mathf.Sin(a * 26 + 9 * Mathf.Sin(h * 38)) + 0.002f * Mathf.Sin(a * 53 + h * 70); }
    static float HeadSdf(Vector3 q) => Mathf.Max(AnnexSdf.SMin(FaceSdf(q), HairSdf(q), 0.005f), -q.Y + 0.002f);
    /// <summary>The face, ears and neck without the hair (SCP-031's woman, and the face in a pod, are made with it too).</summary>
    internal static float FaceSdf(Vector3 q)
    {
        var p = new Vector3(Mathf.Abs(q.X), q.Y, q.Z); static float E(Vector3 p, float x, float y, float z, float a, float b, float c) => AnnexSdf.Ellipsoid(p, new Vector3(x, y, z), new Vector3(a, b, c)); static Vector3 P(float x, float y, float z) => new(x, y, z);
        float d = E(p, 0, 0.245f, 0.008f, 0.076f, 0.093f, 0.096f); d = AnnexSdf.SMin(d, E(p, 0, 0.182f, -0.028f, 0.06f, 0.08f, 0.064f), 0.03f);   // skull, face
        d = AnnexSdf.SMin(d, E(p, 0, 0.127f, -0.056f, 0.023f, 0.017f, 0.02f), 0.026f); d = AnnexSdf.SMin(d, E(p, 0.038f, 0.176f, -0.055f, 0.018f, 0.017f, 0.02f), 0.024f);   // chin, cheekbones
        d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, P(0.012f, 0.2235f, -0.0895f), P(0.047f, 0.2245f, -0.074f), 0.0065f), 0.014f);   // brow
        d = AnnexSdf.Carve(d, E(p, 0.034f, 0.206f, -0.103f, 0.019f, 0.0125f, 0.018f), 0.01f); d = AnnexSdf.SMin(d, E(p, 0.034f, 0.205f, -0.0755f, 0.0165f, 0.013f, 0.0135f), 0.003f);   // sockets, eyeballs
        d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, P(0.0195f, 0.2085f, -0.0875f), P(0.0345f, 0.2155f, -0.0905f), 0.0026f), 0.004f); d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, P(0.0345f, 0.2155f, -0.0905f), P(0.0505f, 0.206f, -0.0805f), 0.0026f), 0.004f); d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, P(0.02f, 0.201f, -0.087f), P(0.048f, 0.1985f, -0.081f), 0.0024f), 0.004f);   // lids
        d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, P(0, 0.2235f, -0.0925f), P(0, 0.1755f, -0.112f), 0.0068f), 0.011f); d = AnnexSdf.SMin(d, E(p, 0.0095f, 0.1725f, -0.099f, 0.0068f, 0.006f, 0.0085f), 0.006f); d = AnnexSdf.Carve(d, E(p, 0.0062f, 0.1682f, -0.1035f, 0.0028f, 0.0026f, 0.005f), 0.002f);   // the nose
        d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, P(0, 0.1545f, -0.0955f), P(0.0215f, 0.1505f, -0.0835f), 0.0052f), 0.006f); d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, P(0, 0.1445f, -0.094f), P(0.018f, 0.1475f, -0.0835f), 0.0062f), 0.006f); d = AnnexSdf.Carve(d, AnnexSdf.Capsule(p, P(0, 0.1497f, -0.1015f), P(0.022f, 0.1487f, -0.088f), 0.0012f), 0.003f);   // lips
        d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, P(0, 0.01f, 0.022f), P(0, 0.15f, 0.018f), 0.05f), 0.02f); d = AnnexSdf.SMin(d, E(p, 0, 0.0f, 0.018f, 0.085f, 0.03f, 0.068f), 0.03f);   // neck, and the cut edge under it
        d = AnnexSdf.SMin(d, E(p, 0.0755f, 0.192f, 0.012f, 0.008f, 0.022f, 0.0135f), 0.006f); d = AnnexSdf.Carve(d, E(p, 0.084f, 0.195f, 0.008f, 0.005f, 0.013f, 0.008f), 0.004f);   // ears
        return d;
    }
    /// <summary>Hair, combed back from a parting and bound up behind.</summary>
    internal static float HairSdf(Vector3 q)
    {
        var p = new Vector3(Mathf.Abs(q.X), q.Y, q.Z); static float E(Vector3 p, float x, float y, float z, float a, float b, float c) => AnnexSdf.Ellipsoid(p, new Vector3(x, y, z), new Vector3(a, b, c)); static Vector3 P(float x, float y, float z) => new(x, y, z);
        float w = Wave(q); float hr = E(p, 0, 0.258f, 0.016f, 0.0865f, 0.092f, 0.099f) + w; float line = -0.0465f - (q.Y - 0.245f) * 0.62f + 0.35f * p.X; hr = AnnexSdf.Carve(hr, q.Z - line, 0.012f);
        hr = AnnexSdf.SMin(hr, E(p, 0, 0.205f, 0.118f, 0.04f, 0.036f, 0.034f) + 0.004f * Mathf.Sin(q.Y * 240 + q.X * 90), 0.018f); hr = AnnexSdf.SMin(hr, AnnexSdf.Capsule(p, P(0.071f, 0.222f, -0.012f), P(0.069f, 0.15f, 0.028f), 0.0085f) + w, 0.012f);
        return hr;
    }
    public static void PreloadHead() => _head ??= System.Threading.Tasks.Task.Run(() =>
    {
        // bronze where hands have been, verdigris everywhere else, thickest in the hollows
        Color Paint(Vector3 p) { float cav = HeadSdf(p * 1.0f + (p - new Vector3(0, 0.19f, 0)).Normalized() * 0.006f) - 0.006f; float n = 0.5f + 0.5f * Mathf.Sin(p.X * 71 + 3 * Mathf.Sin(p.Y * 47)) * Mathf.Sin(p.Y * 63 + p.Z * 83 + 2 * Mathf.Sin(p.X * 90)); float g = Mathf.Clamp(0.34f + n * 0.42f - cav * 260 + (p.Y < 0.06f ? 0.25f : 0), 0, 1); if (p.Z < -0.09f && p.Y is > 0.15f and < 0.2f) g *= 0.35f; float streak = Mathf.Clamp(Mathf.Sin(p.X * 190 + Mathf.Sin(p.Y * 30)) * 2 - 1.1f, 0, 1) * 0.35f; return new Color(0.4f, 0.255f, 0.125f).Lerp(new Color(0.235f, 0.45f, 0.375f), Mathf.Clamp(g + streak, 0, 1)); }
        return AnnexSdf.Compute(HeadSdf, Paint, new Aabb(new Vector3(-0.1f, -0.006f, -0.125f), new Vector3(0.2f, 0.37f, 0.29f)), 0.0021f, 14f);
    });
    static void Head(Node3D r)
    {
        PreloadHead(); _headMesh ??= AnnexSdf.Build(_head!.Result); var mat = (StandardMaterial3D)C(1, 1, 1, 0.62f, 0.15f).Duplicate(); mat.VertexColorUseAsAlbedo = true; r.AddChild(new MeshInstance3D { Mesh = _headMesh, MaterialOverride = mat, Name = "Bronze" });
        // eyes of beaten silver, kept bright by nobody
        var sv = C(0.86f, 0.88f, 0.9f, 0.18f, 0.6f, 0.12f); foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * EyeAt.X, EyeAt.Y, -0.0772f), 0.0128f, sv, V(1.12f, 0.8f, 1.02f)); Cyl(r, V(s * EyeAt.X, EyeAt.Y, -0.0902f), 0.0034f, 0.0008f, C(0.3f, 0.32f, 0.34f, 0.3f, 0.5f), V(90, 0, 0), 18); }
        // the crown: a band with silver let into it, and points
        var ring = new List<Vector3>(); for (int i = 0; i <= 48; i++) { float a = i * Mathf.Tau / 48; ring.Add(V(Mathf.Sin(a) * 0.0905f, 0.294f + 0.012f * Mathf.Cos(a), 0.012f - Mathf.Cos(a) * 0.1f)); } var bz = C(0.42f, 0.33f, 0.17f, 0.45f, 0.35f); Tube(r, ring, _ => 0.0062f, bz, 96, 10); var up = new List<Vector3>(); foreach (var p in ring) up.Add(p + V(0, 0.013f, 0)); Tube(r, up, _ => 0.0045f, C(0.24f, 0.42f, 0.35f, 0.7f, 0.1f), 96, 8);
        for (int i = 0; i < 16; i++) { float a = (i + 0.5f) * Mathf.Tau / 16; var n = V(Mathf.Sin(a), 0, -Mathf.Cos(a)); var p = V(n.X * 0.092f, 0.306f + 0.012f * Mathf.Cos(a), 0.012f + n.Z * 0.101f); float h = i % 2 == 0 ? 0.052f : 0.032f; Tube(r, new[] { p, p + V(0, h * 0.55f, 0) + n * 0.004f, p + V(0, h, 0) + n * 0.011f }, t => Mathf.Lerp(0.0062f, 0.0011f, t), bz, 8, 8); if (i % 2 == 0) Ball(r, p + V(0, h, 0) + n * 0.011f, 0.0038f, sv); Ball(r, p + V(0, -0.006f, 0) + n * 0.0065f, 0.0032f, sv); }
    }
    static void Pedestal(Node3D r)
    {
        var m = Marble; RBox(r, V(0, 0.05f, 0), V(0.46f, 0.1f, 0.46f), 0.006f, m); RBox(r, V(0, 0.115f, 0), V(0.4f, 0.03f, 0.4f), 0.012f, m); Inst(Lathe(new[] { new Vector2(0.18f, 0.13f), new Vector2(0.186f, 0.15f), new Vector2(0.178f, 0.17f), new Vector2(0.155f, 0.185f), new Vector2(0.15f, 0.21f), new Vector2(0.142f, 0.95f), new Vector2(0.15f, 0.97f), new Vector2(0.165f, 0.985f), new Vector2(0.186f, 1.01f), new Vector2(0.19f, 1.03f) }, 48), m, r);
        for (int i = 0; i < 20; i++) { float a = i * Mathf.Tau / 20; Rod(r, V(Mathf.Cos(a) * 0.1475f, 0.23f, Mathf.Sin(a) * 0.1475f), V(Mathf.Cos(a) * 0.1405f, 0.93f, Mathf.Sin(a) * 0.1405f), 0.0075f, m); } RBox(r, V(0, 1.055f, 0), V(0.42f, 0.05f, 0.42f), 0.008f, m); RBox(r, V(0, 1.0875f, 0), V(0.38f, 0.017f, 0.38f), 0.005f, m);
    }
    /// <summary>A cloth over something: 'rad' and 'top' give the shape under it, the folds deepen as it falls. Origin at the top of the pedestal.</summary>
    static void Drape(Node3D r, (float y, float x, float z, float fold)[] rings, Material m, float cz, int seg = 120)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); int rows = 0; var pts = new List<Vector3[]>();
        for (int i = 0; i + 1 < rings.Length; i++) for (int k = 0; k < 6; k++)
            {
                float t = k / 6f; var a = rings[i]; var b = rings[i + 1]; float y = Mathf.Lerp(a.y, b.y, t), x = Mathf.Lerp(a.x, b.x, t), z = Mathf.Lerp(a.z, b.z, t), f = Mathf.Lerp(a.fold, b.fold, t); var row = new Vector3[seg + 1];
                for (int j = 0; j <= seg; j++) { float an = j * Mathf.Tau / seg; float w = f * (0.55f * Mathf.Sin(an * 9 + 0.7f * Mathf.Sin(an * 2)) + 0.45f * Mathf.Sin(an * 5 + 1.3f)) + f * 0.3f * Mathf.Sin(an * 17 + y * 9); row[j] = V(Mathf.Sin(an) * (x + w), y + f * 0.25f * Mathf.Sin(an * 3 + 0.4f), cz - Mathf.Cos(an) * (z + w)); } pts.Add(row); rows++;
            }
        void At(int i, int j) { var p = pts[i][j]; var dj = pts[i][(j + 1) % seg] - pts[i][(j + seg - 1) % seg]; var di = pts[Mathf.Min(i + 1, rows - 1)][j] - pts[Mathf.Max(i - 1, 0)][j]; var n = dj.Cross(di); if (n.LengthSquared() < 1e-12f) n = Vector3.Up; n = n.Normalized(); if (n.Dot(V(p.X, 0.02f, p.Z - cz)) < 0) n = -n; st.SetNormal(n); st.SetUV(new Vector2(j / (float)seg * 6, p.Y * 5)); st.AddVertex(p); }
        for (int i = 0; i + 1 < rows; i++) for (int j = 0; j < seg; j++) { At(i, j); At(i, j + 1); At(i + 1, j); At(i, j + 1); At(i + 1, j + 1); At(i + 1, j); } var dm = (StandardMaterial3D)m.Duplicate(); dm.CullMode = BaseMaterial3D.CullModeEnum.Disabled; Inst(st.Commit(), dm, r);
    }
    static StandardMaterial3D Cloth(Color c) => AnnexKit.Mat("cloth.jpg", c);
    static void Sheet(Node3D r) => Drape(r, new[] { (0.375f, 0.001f, 0.001f, 0f), (0.372f, 0.05f, 0.055f, 0.0005f), (0.352f, 0.1f, 0.112f, 0.001f), (0.3f, 0.116f, 0.128f, 0.003f), (0.2f, 0.128f, 0.142f, 0.008f), (0.09f, 0.16f, 0.17f, 0.013f), (0.012f, 0.212f, 0.212f, 0.01f), (-0.03f, 0.236f, 0.236f, 0.01f), (-0.16f, 0.245f, 0.245f, 0.018f), (-0.34f, 0.255f, 0.255f, 0.026f) }, Cloth(new Color(1.25f, 1.22f, 1.14f)), 0);
    static void Folded(Node3D r) { var m = Cloth(new Color(1.25f, 1.22f, 1.14f)); for (int i = 0; i < 4; i++) RBox(r, V(0.004f * (i % 2), 0.012f + i * 0.021f, 0), V(0.38f - i * 0.006f, 0.019f, 0.27f - i * 0.004f), 0.009f, m, V(0, i * 1.1f - 1.5f, 0)); }
    static void Column(Node3D r)
    {
        // an engaged column of brick under stucco: half stands out of the wall
        var m = Tex("concrete.jpg", 1, 0.9f, 0, new Color(1.5f, 1.36f, 1.12f)); var red = C(0.44f, 0.13f, 0.09f, 0.95f); Cyl(r, V(0, 1.72f, 0), 0.15f, 2.5f, m, null, 40, 0.128f); Cyl(r, V(0, 0.5f, 0), 0.157f, 1.0f, red, null, 40, 0.15f); RBox(r, V(0, 0.05f, 0), V(0.4f, 0.1f, 0.4f), 0.006f, m); Inst(Lathe(new[] { new Vector2(0.158f, 0.1f), new Vector2(0.19f, 0.115f), new Vector2(0.19f, 0.14f), new Vector2(0.162f, 0.155f), new Vector2(0.158f, 0.17f) }, 40), m, r);
        Inst(Lathe(new[] { new Vector2(0.128f, 2.93f), new Vector2(0.14f, 2.945f), new Vector2(0.13f, 2.96f), new Vector2(0.135f, 3.0f), new Vector2(0.185f, 3.055f), new Vector2(0.19f, 3.07f) }, 40), m, r); RBox(r, V(0, 3.1f, 0), V(0.42f, 0.06f, 0.42f), 0.005f, m); for (int i = 0; i < 18; i++) { float a = i * Mathf.Tau / 18; Rod(r, V(Mathf.Cos(a) * 0.1485f, 1.04f, Mathf.Sin(a) * 0.1485f), V(Mathf.Cos(a) * 0.129f, 2.9f, Mathf.Sin(a) * 0.129f), 0.0075f, m); }
    }
    static void Laurel(Node3D r, int seed)
    {
        var tc = C(0.56f, 0.29f, 0.17f, 0.95f); var g = new Random(seed); float U(float a, float b) => a + (float)g.NextDouble() * (b - a);
        Inst(Lathe(new[] { new Vector2(0.001f, 0.002f), new Vector2(0.13f, 0.002f), new Vector2(0.14f, 0.03f), new Vector2(0.19f, 0.2f), new Vector2(0.205f, 0.31f), new Vector2(0.2f, 0.34f), new Vector2(0.226f, 0.352f), new Vector2(0.226f, 0.385f), new Vector2(0.2f, 0.39f), new Vector2(0.19f, 0.36f) }, 40), tc, r); Cyl(r, V(0, 0.35f, 0), 0.188f, 0.012f, Tex("forestfloor.jpg", 1.5f, 1f, 0, new Color(0.8f, 0.7f, 0.55f)), null, 32); for (int i = 0; i < 14; i++) { float a = i * Mathf.Tau / 14; Rod(r, V(Mathf.Sin(a) * 0.197f, 0.24f, Mathf.Cos(a) * 0.197f), V(Mathf.Sin(a + 0.22f) * 0.2045f, 0.285f, Mathf.Cos(a + 0.22f) * 0.2045f), 0.004f, tc); }
        var bark = C(0.3f, 0.23f, 0.15f, 1f); var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); void Leaf(Vector3 p, Vector3 d, float l) { d = d.Normalized(); var s = d.Cross(Vector3.Up + V(U(-.6f, .6f), 0, U(-.6f, .6f))).Normalized() * l * 0.19f; var n = s.Cross(d).Normalized(); if (n.Y < 0) n = -n; var tip = p + d * l - Vector3.Up * l * 0.12f; var mid = p + d * l * 0.45f; foreach (var v in new[] { p, mid + s, mid - n * 0.004f, p, mid - n * 0.004f, mid - s, mid + s, tip, mid - n * 0.004f, mid - n * 0.004f, tip, mid - s }) { st.SetNormal((n + (v - mid) * 2).Normalized()); st.SetUV(Vector2.Zero); st.AddVertex(v); } }
        Tube(r, new[] { V(0, 0.35f, 0), V(0.01f, 0.7f, 0.01f), V(-0.01f, 1.15f, 0), V(0, 1.6f, 0.01f) }, t => 0.017f - 0.011f * t, bark, 20, 9); for (int i = 0; i < 26; i++) { float y = U(0.72f, 1.6f), a = i * 2.4f, l = 0.34f * Mathf.Sin(Mathf.Pi * Mathf.Clamp((y - 0.5f) / 1.35f, 0, 1)) + 0.06f; var b = V(0, y, 0); var e = b + V(Mathf.Sin(a) * l, l * 0.75f, Mathf.Cos(a) * l); Tube(r, new[] { b, b.Lerp(e, 0.5f) + V(0, -0.02f, 0), e }, t => 0.006f - 0.004f * t, bark, 6, 6); for (int k = 0; k < 15; k++) { var p = b.Lerp(e, 0.25f + k * 0.052f); Leaf(p, (e - b).Normalized() * 0.6f + V(U(-1, 1), U(-0.2f, 0.8f), U(-1, 1)), U(0.075f, 0.12f)); } }
        var lm = (StandardMaterial3D)C(0.17f, 0.29f, 0.12f, 0.75f).Duplicate(); lm.CullMode = BaseMaterial3D.CullModeEnum.Disabled; Inst(st.Commit(), lm, r);
    }
    static void Couch(Node3D r)
    {
        // a lectus: turned bronze legs, a boarded frame, one raised end, a mattress and a bolster
        var b = Bronze; var w = Walnut; foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.03f, 0), new Vector2(0.022f, 0.03f), new Vector2(0.035f, 0.06f), new Vector2(0.018f, 0.09f), new Vector2(0.018f, 0.12f), new Vector2(0.04f, 0.16f), new Vector2(0.04f, 0.19f), new Vector2(0.016f, 0.23f), new Vector2(0.03f, 0.29f), new Vector2(0.03f, 0.34f) }, 24), b, r, V(s * 0.86f, 0, t * 0.29f)); foreach (int t in new[] { -1, 1 }) { RBox(r, V(0, 0.38f, t * 0.32f), V(1.86f, 0.09f, 0.05f), 0.008f, w); Box(r, V(0, 0.38f, t * 0.3475f), V(1.7f, 0.022f, 0.006f), b); } foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.905f, 0.38f, 0), V(0.05f, 0.09f, 0.6f), 0.008f, w); Box(r, V(0, 0.4f, 0), V(1.76f, 0.02f, 0.59f), w);
        RBox(r, V(-0.03f, 0.475f, 0), V(1.72f, 0.12f, 0.6f), 0.045f, Cloth(new Color(0.75f, 0.24f, 0.18f))); Tube(r, new[] { V(0.89f, 0.4f, -0.31f), V(0.95f, 0.66f, -0.31f), V(0.9f, 0.77f, -0.31f) }, _ => 0.018f, b, 14, 10); Tube(r, new[] { V(0.89f, 0.4f, 0.31f), V(0.95f, 0.66f, 0.31f), V(0.9f, 0.77f, 0.31f) }, _ => 0.018f, b, 14, 10); RBox(r, V(0.935f, 0.6f, 0), V(0.03f, 0.28f, 0.6f), 0.01f, w, V(0, 0, -9)); Cyl(r, V(0.78f, 0.615f, 0), 0.085f, 0.52f, Cloth(new Color(1.0f, 0.85f, 0.55f)), V(90, 0, 0), 28); foreach (int t in new[] { -1, 1 }) Ball(r, V(0.78f, 0.615f, t * 0.262f), 0.03f, b, V(1, 1, 0.5f));
    }
    static void Screen(Node3D r)
    {
        var w = Walnut; var c = Cloth(new Color(0.95f, 0.88f, 0.72f)); float[] a = { 16, -16, 16 }; for (int i = 0; i < 3; i++) { var p = Sub(r, "", V(-0.62f + i * 0.62f, 0, 0)); p.RotationDegrees = V(0, a[i], 0); foreach (int s in new[] { -1, 1 }) RBox(p, V(s * 0.3f, 0.95f, 0), V(0.035f, 1.9f, 0.032f), 0.006f, w); foreach (float y in new[] { 0.12f, 1.0f, 1.86f }) RBox(p, V(0, y, 0), V(0.57f, 0.04f, 0.026f), 0.005f, w); Box(p, V(0, 0.56f, 0), V(0.565f, 0.84f, 0.008f), c); Box(p, V(0, 1.43f, 0), V(0.565f, 0.82f, 0.008f), c); }
    }

    // ---------------------------------------------------------------- 147

    static void Tv(Node3D r)
    {
        var w = Walnut; var gold = C(0.62f, 0.5f, 0.26f, 0.5f, 0.3f); RBox(r, V(0, 0.62f, 0), V(0.84f, 0.66f, 0.46f), 0.02f, w); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) { Rod(r, V(s * 0.33f, 0.3f, t * 0.15f), V(s * 0.38f, 0.02f, t * 0.19f), 0.02f, w, 0.011f); Cyl(r, V(s * 0.381f, 0.012f, t * 0.191f), 0.013f, 0.024f, gold, null, 14); }
        // the mask, the tube behind its glass, the panel of knobs, the grille
        RBox(r, V(-0.11f, 0.65f, -0.232f), V(0.56f, 0.5f, 0.022f), 0.03f, C(0.16f, 0.145f, 0.13f, 0.7f)); Tube(r, Rounded(-0.11f, 0.65f, 0.252f, 0.202f, 0.07f, -0.244f), _ => 0.006f, gold, 96, 8); var scr = Inst(Tubeface(0.482f, 0.384f, 0.028f), C(0.07f, 0.08f, 0.08f, 0.3f), r, V(-0.11f, 0.65f, -0.246f)); scr.Name = "Screen"; scr.SetMeta(Sn.Of("own_mat"), true);
        RBox(r, V(0.285f, 0.65f, -0.233f), V(0.19f, 0.5f, 0.014f), 0.01f, C(0.5f, 0.4f, 0.22f, 0.7f, 0.1f)); foreach (var (y, k) in new[] { (0.8f, 0.042f), (0.68f, 0.034f) }) { Cyl(r, V(0.285f, y, -0.246f), k + 0.012f, 0.008f, C(0.12f, 0.11f, 0.1f, 0.6f), V(90, 0, 0), 36); Cyl(r, V(0.285f, y, -0.26f), k, 0.026f, C(0.82f, 0.77f, 0.63f, 0.5f), V(90, 0, 0), 32, k * 0.86f); RBox(r, V(0.285f, y + k * 0.4f, -0.276f), V(0.006f, k * 0.9f, 0.008f), 0.002f, gold); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Box(r, V(0.285f + Mathf.Sin(a) * (k + 0.007f), y + Mathf.Cos(a) * (k + 0.007f), -0.251f), V(0.0016f, 0.006f, 0.001f), Paper, V(0, 0, -a * 57.3f)); } }
        for (int i = 0; i < 4; i++) Cyl(r, V(0.222f + i * 0.042f, 0.595f, -0.247f), 0.0085f, 0.018f, gold, V(90, 0, 0), 16); for (int i = 0; i < 9; i++) RBox(r, V(0.285f, 0.445f + i * 0.014f, -0.243f), V(0.15f, 0.005f, 0.008f), 0.002f, gold); foreach (int s in new[] { -1, 1 }) Rod(r, V(-0.05f, 0.965f, 0.06f), V(-0.05f + s * 0.34f, 1.42f, 0.1f), 0.0035f, Steel, 0.0022f); Inst(Lathe(new[] { new Vector2(0.06f, 0.95f), new Vector2(0.055f, 0.965f), new Vector2(0.025f, 0.985f), new Vector2(0.001f, 0.99f) }), C(0.1f, 0.09f, 0.08f, 0.5f), r, V(-0.05f, 0, 0.06f)); foreach (int s in new[] { -1, 1 }) Ball(r, V(-0.05f + s * 0.34f, 1.42f, 0.1f), 0.006f, Steel);
        RBox(r, V(0, 0.62f, 0.25f), V(0.6f, 0.46f, 0.06f), 0.02f, C(0.2f, 0.14f, 0.09f, 0.95f)); for (int i = 0; i < 8; i++) Box(r, V(0, 0.46f + i * 0.04f, 0.281f), V(0.46f, 0.008f, 0.003f), Dark);
    }
    static Vector3[] Rounded(float cx, float cy, float hx, float hy, float rad, float z) { var l = new List<Vector3>(); for (int q = 0; q < 4; q++) for (int i = 0; i <= 8; i++) { float a = q * Mathf.Pi / 2 + i * Mathf.Pi / 16; float sx = q is 0 or 3 ? 1 : -1, sy = q is 0 or 1 ? 1 : -1; l.Add(V(cx + sx * (hx - rad) + Mathf.Cos(a) * rad, cy + sy * (hy - rad) + Mathf.Sin(a) * rad, z)); } l.Add(l[0]); return l.ToArray(); }
    /// <summary>A picture tube's face: a bulged rounded rectangle facing -z, UVs across it the right way round.</summary>
    public static ArrayMesh Tubeface(float w, float h, float bulge)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int N = 24; float P(float u) => u; for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++) { float u = i / (float)N * 2 - 1, v = j / (float)N * 2 - 1; float x = u * Mathf.Sqrt(1 - 0.12f * v * v), y = v * Mathf.Sqrt(1 - 0.12f * u * u); float z = -bulge * (1 - 0.5f * (P(x) * x + y * y)); st.SetNormal(V(x * 0.35f, y * 0.3f, -1).Normalized()); st.SetUV(new Vector2(0.5f - u * 0.5f, 0.5f - v * 0.5f)); st.AddVertex(V(x * w / 2, y * h / 2, z)); }
        for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int a = j * (N + 1) + i; foreach (int k in new[] { a, a + 1, a + N + 1, a + 1, a + N + 2, a + N + 1 }) st.AddIndex(k); } return st.Commit();
    }
    static void Phono(Node3D r)
    {
        // a portable player, lid up, a record going round (Platter turns)
        var red = C(0.5f, 0.13f, 0.12f, 0.85f); var cr = C(0.78f, 0.72f, 0.58f, 0.85f); RBox(r, V(0, 0.07f, 0), V(0.38f, 0.14f, 0.34f), 0.012f, red); RBox(r, V(0, 0.146f, 0), V(0.35f, 0.012f, 0.31f), 0.004f, cr); for (int i = 0; i < 8; i++) RBox(r, V(0, 0.03f + i * 0.0115f, -0.1715f), V(0.24f, 0.004f, 0.006f), 0.0015f, cr); foreach (int s in new[] { -1, 1 }) Cyl(r, V(s * 0.155f, 0.07f, -0.178f), 0.014f, 0.016f, cr, V(90, 0, 0), 20);
        var lid = Sub(r, "", V(0, 0.142f, 0.165f)); lid.RotationDegrees = V(-14, 0, 0); RBox(lid, V(0, 0.165f, 0.02f), V(0.38f, 0.33f, 0.05f), 0.012f, red); RBox(lid, V(0, 0.165f, -0.0065f), V(0.35f, 0.3f, 0.006f), 0.003f, cr); foreach (int s in new[] { -1, 1 }) Cyl(r, V(s * 0.13f, 0.146f, 0.166f), 0.006f, 0.05f, Steel, V(0, 0, 90), 12);
        var p = Sub(r, "Platter", V(-0.03f, 0.156f, -0.005f)); Cyl(p, V(0, 0, 0), 0.115f, 0.008f, Dark, null, 48); Cyl(p, V(0, 0.0055f, 0), 0.125f, 0.003f, C(0.03f, 0.03f, 0.035f, 0.35f), null, 56); for (int i = 0; i < 7; i++) Torus(p, V(0, 0.0071f, 0), 0.052f + i * 0.0105f, 0.0006f, C(0.09f, 0.09f, 0.1f, 0.4f)); Cyl(p, V(0, 0.0078f, 0), 0.036f, 0.0014f, C(0.66f, 0.5f, 0.12f, 0.8f), null, 32); Box(p, V(0, 0.0091f, 0.018f), V(0.03f, 0.0006f, 0.004f), Dark); Cyl(p, V(0, 0.014f, 0), 0.0028f, 0.014f, Steel, null, 10);
        Cyl(r, V(0.145f, 0.166f, 0.115f), 0.016f, 0.03f, cr, null, 20); Tube(r, new[] { V(0.145f, 0.184f, 0.115f), V(0.143f, 0.185f, 0.0f), V(0.12f, 0.181f, -0.075f), V(0.082f, 0.176f, -0.095f) }, _ => 0.005f, cr, 16, 8); RBox(r, V(0.072f, 0.172f, -0.099f), V(0.034f, 0.011f, 0.016f), 0.004f, cr, V(0, 18, 0));
    }
    static void Dial(Node3D r)
    {
        var b = C(0.045f, 0.045f, 0.05f, 0.35f); Inst(Lathe(new[] { new Vector2(0.001f, 0.002f), new Vector2(0.1f, 0.002f), new Vector2(0.108f, 0.012f), new Vector2(0.104f, 0.03f), new Vector2(0.075f, 0.07f), new Vector2(0.052f, 0.1f), new Vector2(0.001f, 0.106f) }, 40), b, r, null, null, V(1, 1, 0.98f)); var d = Sub(r, "", V(0, 0.054f, -0.075f)); d.RotationDegrees = V(-46, 0, 0); Cyl(d, V(0, 0, -0.002f), 0.043f, 0.01f, C(0.82f, 0.78f, 0.68f, 0.7f), V(90, 0, 0), 40); Torus(d, V(0, 0, -0.012f), 0.033f, 0.0085f, C(0.5f, 0.5f, 0.52f, 0.35f, 0.4f), V(90, 0, 0)); Cyl(d, V(0, 0, -0.0095f), 0.017f, 0.006f, Paper, V(90, 0, 0), 26); for (int i = 0; i < 10; i++) { float a = Mathf.DegToRad(60 - i * 30); Cyl(d, V(Mathf.Sin(a) * 0.033f, Mathf.Cos(a) * 0.033f, -0.0225f), 0.0062f, 0.0012f, C(0.9f, 0.87f, 0.78f, 0.7f), V(90, 0, 0), 16); } Rod(d, V(0.03f, -0.026f, -0.009f), V(0.021f, -0.018f, -0.02f), 0.0022f, Steel);
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Rod(r, V(s * 0.04f, 0.096f, t * 0.015f), V(s * 0.045f, 0.13f, t * 0.018f), 0.0055f, b); Tube(r, new[] { V(-0.1f, 0.128f, 0), V(-0.06f, 0.152f, 0), V(0.06f, 0.152f, 0), V(0.1f, 0.128f, 0) }, _ => 0.0135f, b, 24, 14); foreach (int s in new[] { -1, 1 }) { Cyl(r, V(s * 0.103f, 0.117f, 0), 0.031f, 0.026f, b, V(0, 0, s * 14), 30, 0.022f); } var cord = new List<Vector3>(); for (int i = 0; i <= 90; i++) { float t = i / 90f, a = i * 1.35f; var c = V(-0.11f - 0.08f * Mathf.Sin(t * Mathf.Pi), 0.1f * (1 - t) * (1 - t) + 0.008f, 0.09f * t + 0.01f * Mathf.Sin(t * 9)); cord.Add(c + V(0, Mathf.Cos(a) * 0.0055f, Mathf.Sin(a) * 0.0055f)); } Tube(r, cord, _ => 0.0018f, b, 180, 6);
    }
    static void Chair(Node3D r)
    {
        // a winged armchair of 1957: curved back, loose cushion, splayed legs, an antimacassar
        var c = Cloth(new Color(0.42f, 0.62f, 0.5f)); var w = Walnut; foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Rod(r, V(s * 0.29f, 0.2f, t * 0.27f), V(s * 0.35f, 0.0f, t * 0.33f), 0.022f, w, 0.012f); RBox(r, V(0, 0.27f, 0), V(0.76f, 0.17f, 0.72f), 0.05f, c); RBox(r, V(0, 0.41f, -0.03f), V(0.53f, 0.14f, 0.6f), 0.055f, Cloth(new Color(0.5f, 0.72f, 0.58f))); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.335f, 0.45f, -0.02f), V(0.13f, 0.34f, 0.68f), 0.055f, c); RBox(r, V(s * 0.335f, 0.625f, -0.03f), V(0.145f, 0.05f, 0.62f), 0.022f, c); RBox(r, V(s * 0.325f, 0.83f, 0.2f), V(0.09f, 0.36f, 0.24f), 0.04f, c, V(-8, s * 9, 0)); } RBox(r, V(0, 0.72f, 0.3f), V(0.68f, 0.82f, 0.15f), 0.065f, c, V(-9, 0, 0)); RBox(r, V(0, 0.7f, 0.215f), V(0.5f, 0.6f, 0.05f), 0.024f, Cloth(new Color(0.5f, 0.72f, 0.58f)), V(-9, 0, 0)); for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) Ball(r, V(-0.14f + i * 0.14f, 0.62f + j * 0.18f, 0.2f + j * 0.03f), 0.011f, c, V(1, 1, 0.6f)); Box(r, V(0, 1.005f, 0.262f), V(0.32f, 0.19f, 0.004f), C(0.86f, 0.84f, 0.76f, 1f), V(-9, 0, 0)); Box(r, V(0, 1.137f, 0.355f), V(0.32f, 0.004f, 0.14f), C(0.86f, 0.84f, 0.76f, 1f), V(-9, 0, 0));
    }
    static void Rug(Node3D r)
    {
        // an oval braided rug: ring inside ring
        Color[] cs = { new(0.45f, 0.17f, 0.13f), new(0.66f, 0.56f, 0.4f), new(0.2f, 0.29f, 0.24f), new(0.56f, 0.42f, 0.24f), new(0.3f, 0.16f, 0.12f) }; for (int i = 0; i < 17; i++) { float q = 0.09f + i * 0.075f; var p = new List<Vector3>(); for (int k = 0; k <= 64; k++) { float a = k * Mathf.Tau / 64; p.Add(V(Mathf.Sin(a) * (q + 0.42f), 0.01f, Mathf.Cos(a) * q)); } var t = Tube(r, p, _ => 0.04f, C(cs[i % 5].R, cs[i % 5].G, cs[i % 5].B, 1f), 96, 8); t.Scale = V(1, 0.3f, 1); t.Position = V(0, 0.007f, 0); } RBox(r, V(0, 0.01f, 0), V(0.86f, 0.012f, 0.09f), 0.004f, C(0.45f, 0.17f, 0.13f, 1f));
    }
    static void Table(Node3D r) { var w = Walnut; Cyl(r, V(0, 0.53f, 0), 0.27f, 0.025f, w, null, 44); Torus(r, V(0, 0.5275f, 0), 0.27f, 0.0125f, w); Cyl(r, V(0, 0.2f, 0), 0.2f, 0.018f, w, null, 40); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; Rod(r, V(Mathf.Sin(a) * 0.16f, 0.52f, Mathf.Cos(a) * 0.16f), V(Mathf.Sin(a) * 0.25f, 0, Mathf.Cos(a) * 0.25f), 0.016f, w, 0.01f); } }
    static void Lamp(Node3D r)
    {
        var br = Brass; Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.15f, 0), new Vector2(0.15f, 0.015f), new Vector2(0.05f, 0.03f), new Vector2(0.02f, 0.05f) }, 40), br, r); Rod(r, V(0, 0.04f, 0), V(0, 1.42f, 0), 0.011f, br); Inst(Lathe(new[] { new Vector2(0.24f, 1.3f), new Vector2(0.235f, 1.31f), new Vector2(0.14f, 1.6f), new Vector2(0.135f, 1.6f) }, 40), C(0.86f, 0.74f, 0.5f, 1f, 0, 0.55f), r); foreach (var (y, k) in new[] { (1.302f, 0.241f), (1.6f, 0.139f) }) Torus(r, V(0, y, 0), k, 0.004f, br); Ball(r, V(0, 1.45f, 0), 0.04f, C(1, 0.92f, 0.7f, 0.5f, 0, 1.6f)); Rod(r, V(0.05f, 1.3f, 0), V(0.05f, 1.17f, 0), 0.0015f, br); Ball(r, V(0.05f, 1.165f, 0), 0.007f, br);
    }
    /// <summary>A 1950s ceiling light: an opal bowl on a brass gallery, hanging from the origin.</summary>
    static void Dome(Node3D r) { Inst(Lathe(new[] { new Vector2(0.001f, -0.001f), new Vector2(0.19f, -0.001f), new Vector2(0.2f, -0.02f), new Vector2(0.185f, -0.045f), new Vector2(0.001f, -0.045f) }, 48), Brass, r); Inst(Lathe(new[] { new Vector2(0.176f, -0.044f), new Vector2(0.182f, -0.07f), new Vector2(0.165f, -0.11f), new Vector2(0.115f, -0.145f), new Vector2(0.05f, -0.16f), new Vector2(0.001f, -0.162f) }, 48), C(1f, 0.93f, 0.78f, 0.6f, 0, 1.1f), r); Ball(r, V(0, -0.168f, 0), 0.012f, Brass); foreach (var g in r.FindChildren("*", "GeometryInstance3D", true, false)) ((GeometryInstance3D)g).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
    static void Coats(Node3D r)
    {
        var w = Walnut; RBox(r, V(0, 1.62f, -0.012f), V(1.5f, 0.13f, 0.024f), 0.006f, w); Box(r, V(0, 1.86f, -0.12f), V(1.5f, 0.022f, 0.24f), w); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.66f, 1.78f, -0.07f), V(0.022f, 0.15f, 0.12f), 0.004f, w);
        for (int i = 0; i < 6; i++) { float x = -0.62f + i * 0.248f; Tube(r, new[] { V(x, 1.63f, -0.02f), V(x, 1.6f, -0.075f), V(x, 1.64f, -0.095f) }, _ => 0.006f, Brass, 10, 8); }
        void Coat(float x, Color c, float len, bool dress) { var m = Cloth(c); var o = Sub(r, "", V(x, 1.6f, -0.09f)); Tube(o, new[] { V(-0.19f, -0.07f, 0), V(-0.05f, 0.0f, 0), V(0, 0.03f, 0), V(0.05f, 0.0f, 0), V(0.19f, -0.07f, 0) }, _ => 0.006f, w, 14, 8); Drape(o, new[] { (0.0f, 0.03f, 0.03f, 0f), (-0.02f, 0.09f, 0.045f, 0.001f), (-0.07f, 0.2f, 0.06f, 0.002f), (-0.13f, 0.215f, 0.065f, 0.004f), (-0.42f, dress ? 0.13f : 0.2f, 0.06f, 0.008f), (-len, dress ? 0.27f : 0.235f, 0.075f, dress ? 0.03f : 0.014f) }, m, 0); if (!dress) { foreach (int s in new[] { -1, 1 }) { Tube(o, new[] { V(s * 0.19f, -0.08f, 0), V(s * 0.25f, -0.3f, -0.01f), V(s * 0.245f, -0.6f, -0.03f) }, t => 0.052f - 0.012f * t, m, 14, 12); RBox(o, V(s * 0.04f, -0.13f, -0.072f), V(0.06f, 0.2f, 0.012f), 0.005f, m, V(0, 0, s * 18)); } for (int i = 0; i < 4; i++) Cyl(o, V(0.0f, -0.28f - i * 0.12f, -0.082f), 0.011f, 0.006f, Dark, V(90, 0, 0), 14); } else { Tube(o, new[] { V(-0.135f, -0.42f, -0.02f), V(0, -0.42f, -0.069f), V(0.135f, -0.42f, -0.02f) }, _ => 0.011f, C(0.75f, 0.72f, 0.62f, 0.9f), 12, 8); } }
        Coat(-0.5f, new Color(0.62f, 0.55f, 0.42f), 1.02f, false); Coat(0.0f, new Color(0.85f, 0.42f, 0.38f), 0.98f, true); Coat(0.5f, new Color(0.3f, 0.33f, 0.42f), 0.84f, false);
        void Hat(float x, Color c, Color band) { var m = Cloth(c); Inst(Lathe(new[] { new Vector2(0.16f, 0.012f), new Vector2(0.165f, 0.006f), new Vector2(0.095f, 0.0f), new Vector2(0.09f, 0.06f), new Vector2(0.082f, 0.105f), new Vector2(0.05f, 0.118f), new Vector2(0.001f, 0.106f) }, 40), m, r, V(x, 1.873f, -0.13f), null, V(0.86f, 1, 0.72f)); Inst(Lathe(new[] { new Vector2(0.0945f, 0.004f), new Vector2(0.0915f, 0.034f) }, 40), C(band.R, band.G, band.B, 0.9f), r, V(x, 1.873f, -0.13f), null, V(0.875f, 1, 0.74f)); } Hat(-0.42f, new Color(0.5f, 0.45f, 0.38f), new Color(0.16f, 0.11f, 0.09f)); Hat(0.36f, new Color(0.36f, 0.38f, 0.42f), new Color(0.08f, 0.08f, 0.1f));
    }
    static void Tray(Node3D r)
    {
        // a narrow hall table with a tray; somebody's things are in it already
        var w = Walnut; Box(r, V(0, 0.79f, 0), V(0.9f, 0.025f, 0.34f), w); RBox(r, V(0, 0.73f, 0), V(0.8f, 0.09f, 0.28f), 0.005f, w); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Rod(r, V(s * 0.38f, 0.7f, t * 0.12f), V(s * 0.4f, 0, t * 0.135f), 0.018f, w, 0.011f); Ball(r, V(0, 0.73f, -0.148f), 0.012f, Brass); var st = C(0.5f, 0.51f, 0.52f, 0.5f, 0.3f); Box(r, V(0, 0.807f, 0), V(0.56f, 0.007f, 0.27f), st); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.28f, 0.822f, 0), V(0.012f, 0.034f, 0.28f), 0.004f, st); RBox(r, V(0, 0.822f, s * 0.135f), V(0.56f, 0.034f, 0.012f), 0.004f, st); }
        RBox(r, V(-0.18f, 0.817f, 0.02f), V(0.07f, 0.01f, 0.142f), 0.004f, Dark, V(0, 14, 0)); Box(r, V(-0.18f, 0.8235f, 0.02f), V(0.062f, 0.0012f, 0.126f), C(0.1f, 0.12f, 0.16f, 0.25f), V(0, 14, 0)); Torus(r, V(-0.06f, 0.823f, -0.04f), 0.03f, 0.0055f, Dark); RBox(r, V(-0.06f, 0.823f, -0.071f), V(0.028f, 0.012f, 0.026f), 0.004f, C(0.2f, 0.22f, 0.24f, 0.4f)); foreach (var (x, z, a) in new[] { (0.06f, 0.03f, 20f), (0.1f, -0.03f, -35f), (0.14f, 0.05f, 70f) }) { var p = Sub(r, "", V(x, 0.817f, z)); p.RotationDegrees = V(0, a, 0); Rod(p, V(-0.065f, 0, 0), V(0.05f, 0, 0), 0.0045f, C(0.75f, 0.75f, 0.72f, 0.6f)); Rod(p, V(0.028f, 0, 0), V(0.07f, 0, 0), 0.0054f, C(0.06f, 0.14f, 0.45f, 0.5f)); } RBox(r, V(0.21f, 0.819f, -0.03f), V(0.055f, 0.014f, 0.085f), 0.003f, C(0.55f, 0.55f, 0.58f, 0.6f), V(0, -12, 0));
    }
    static void Window(Node3D r)
    {
        // a window with curtains on a wall that has nothing behind it: outside is a painted street
        var wh = C(0.82f, 0.79f, 0.7f, 0.8f); var sky = Inst(new QuadMesh { Size = new Vector2(1.16f, 1.02f) }, Tex("street147.png", 1, 1, 0), r, V(0, 0, -0.012f), V(0, 180, 0)); ((StandardMaterial3D)(sky.MaterialOverride = (Material)sky.MaterialOverride.Duplicate())).ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded; foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.61f, 0, -0.03f), V(0.07f, 1.16f, 0.06f), 0.006f, wh); RBox(r, V(0, s * 0.545f, -0.03f), V(1.16f, 0.07f, 0.06f), 0.006f, wh); } RBox(r, V(0, 0, -0.03f), V(1.16f, 0.035f, 0.035f), 0.005f, wh); Box(r, V(0, 0, -0.026f), V(0.024f, 1.02f, 0.024f), wh); RBox(r, V(0, -0.6f, -0.06f), V(1.36f, 0.03f, 0.12f), 0.006f, wh);
        Rod(r, V(-0.86f, 0.72f, -0.1f), V(0.86f, 0.72f, -0.1f), 0.009f, Brass); foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * 0.87f, 0.72f, -0.1f), 0.018f, Brass); Rod(r, V(s * 0.8f, 0.72f, 0), V(s * 0.8f, 0.72f, -0.1f), 0.006f, Brass); }
        var cm = (StandardMaterial3D)Cloth(new Color(0.95f, 0.75f, 0.42f)).Duplicate(); cm.CullMode = BaseMaterial3D.CullModeEnum.Disabled; foreach (int s in new[] { -1, 1 }) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int N = 60, M = 12; Vector3 At(int i, int j) { float u = i / (float)N, v = j / (float)M; float tie = Mathf.Exp(-Mathf.Pow((v - 0.62f) / 0.18f, 2)); float x = Mathf.Lerp(0.84f, Mathf.Lerp(0.4f, 0.66f, tie), u); return V(s * x, 0.705f - v * 1.5f, -0.1f - 0.022f * (1 - 0.45f * tie) * Mathf.Sin(u * 44) - 0.01f * v); } void P(int i, int j) { var n = (At(i + 1, j) - At(i - 1, j)).Cross(At(i, j + 1) - At(i, j - 1)).Normalized(); if (n.Z > 0) n = -n; st.SetNormal(n); st.SetUV(new Vector2(i / 12f, j / 3f)); st.AddVertex(At(i, j)); } for (int j = 0; j < M; j++) for (int i = 0; i < N; i++) { P(i, j); P(i + 1, j); P(i, j + 1); P(i + 1, j); P(i + 1, j + 1); P(i, j + 1); } Inst(st.Commit(), cm, r); }
    }

    // ---------------------------------------------------------------- 151

    static void Easel(Node3D r)
    {
        var w = AnnexKit.Mat("wood.jpg"); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.3f, 0.98f, 0.02f), V(0.045f, 1.98f, 0.03f), 0.005f, w, V(7, 0, s * 4)); RBox(r, V(0, 0.95f, 0.37f), V(0.045f, 1.92f, 0.03f), 0.005f, w, V(-14, 0, 0)); RBox(r, V(0, 0.675f, -0.07f), V(1.06f, 0.05f, 0.1f), 0.006f, w); RBox(r, V(0, 0.708f, -0.114f), V(1.06f, 0.035f, 0.014f), 0.004f, w); RBox(r, V(0, 1.76f, 0.146f), V(0.54f, 0.06f, 0.026f), 0.005f, w); foreach (float y in new[] { 0.35f, 1.3f }) RBox(r, V(0, y, y * 0.12f - 0.08f), V(0.62f, 0.05f, 0.022f), 0.005f, w); foreach (int s in new[] { -1, 1 }) Cyl(r, V(s * 0.3f, 0.6f, -0.05f), 0.018f, 0.05f, Brass, V(90, 0, 0), 14);
    }
    /// <summary>The canvas, 1 m by 1.3 m, its middle at the origin, facing -z (the picture hangs or stands).</summary>
    static void Painting(Node3D r)
    {
        var f = C(0.3f, 0.2f, 0.1f, 0.7f); var g = C(0.5f, 0.38f, 0.17f, 0.6f, 0.2f); Box(r, V(0, 0, 0.006f), V(1.0f, 1.3f, 0.02f), C(0.6f, 0.52f, 0.4f, 1f)); var q = Inst(new QuadMesh { Size = new Vector2(1.0f, 1.3f) }, Tex("painting151.png", 1, 0.45f), r, V(0, 0, -0.009f), V(0, 180, 0)); q.Name = "Canvas"; foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.525f, 0, -0.004f), V(0.07f, 1.44f, 0.045f), 0.012f, f); RBox(r, V(0, s * 0.675f, -0.004f), V(0.98f, 0.07f, 0.045f), 0.012f, f); RBox(r, V(s * 0.497f, 0, -0.022f), V(0.014f, 1.31f, 0.012f), 0.004f, g); RBox(r, V(0, s * 0.647f, -0.022f), V(1.0f, 0.014f, 0.012f), 0.004f, g); } foreach (int s in new[] { -1, 1 }) RBox(r, V(0, s * 0.35f, 0.024f), V(0.96f, 0.045f, 0.014f), 0.003f, AnnexKit.Mat("wood.jpg")); Lines(r, V(-0.15f, 0.12f, 0.0175f), 0.4f, 6, 0.045f, Dark, 151, 0.002f);
    }
    static void Cover(Node3D r)
    {
        // the opaque cloth, hanging down the front from over the top edge
        var m = (StandardMaterial3D)Cloth(new Color(0.42f, 0.4f, 0.42f)).Duplicate(); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int N = 70, M = 24; Vector3 At(int i, int j) { float u = i / (float)N * 2 - 1, v = j / (float)M; if (v < 0.12f) { float k = v / 0.12f; return V(u * 0.6f, 0.735f - 0.12f * (1 - k) * (1 - k), Mathf.Lerp(0.075f, -0.045f, k)); } v = (v - 0.12f) / 0.88f; return V(u * (0.6f + 0.02f * v), 0.735f - v * (1.44f + 0.03f * Mathf.Sin(u * 7)), -0.05f - v * 0.03f - (0.008f + 0.03f * v) * (0.5f + 0.5f * Mathf.Sin(u * 13 + 2 * Mathf.Sin(u * 5)))); }
        void P(int i, int j) { var n = (At(i + 1, j) - At(i - 1, j)).Cross(At(i, j + 1) - At(i, j - 1)).Normalized(); if (n.Z > 0 && j > 3) n = -n; st.SetNormal(n); st.SetUV(new Vector2(i / 14f, j / 5f)); st.AddVertex(At(i, j)); } for (int j = 0; j < M; j++) for (int i = 0; i < N; i++) { P(i, j); P(i + 1, j); P(i, j + 1); P(i + 1, j); P(i + 1, j + 1); P(i, j + 1); } Inst(st.Commit(), m, r);
        foreach (int s in new[] { -1, 1 }) { Tube(r, new[] { V(s * 0.6f, 0.73f, -0.04f), V(s * 0.615f, 0.2f, -0.05f), V(s * 0.622f, -0.7f, -0.09f) }, t => 0.012f + 0.006f * t, m, 14, 8); }
    }
    /// <summary>The painting as it's carried: in its cloth, tied with string.</summary>
    static void Wrapped(Node3D r) { var m = Cloth(new Color(0.42f, 0.4f, 0.42f)); RBox(r, V(0, 0.03f, 0), V(0.74f, 0.055f, 0.94f), 0.02f, m); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.2f, 0.0595f, 0.05f), V(0.03f, 0.006f, 0.8f), 0.002f, m, V(0, s * 6, 0)); } var st = C(0.62f, 0.52f, 0.34f, 1); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.17f, 0.03f, 0), V(0.006f, 0.068f, 0.955f), 0.002f, st); RBox(r, V(0, 0.03f, s * 0.23f), V(0.755f, 0.07f, 0.006f), 0.002f, st); } foreach (int s in new[] { -1, 1 }) Torus(r, V(0.17f + s * 0.02f, 0.069f, 0.23f), 0.018f, 0.0022f, st, V(12, s * 20, 0)); }
    static void Cabinet(Node3D r)
    {
        var g = AnnexKit.Mat("metal3.jpg", new Color(0.7f, 0.78f, 0.74f)); RBox(r, V(0, 1.0f, 0), V(1.3f, 1.9f, 0.4f), 0.008f, g); Box(r, V(0, 0.04f, 0.01f), V(1.24f, 0.08f, 0.36f), Dark); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.322f, 1.0f, -0.207f), V(0.626f, 1.82f, 0.02f), 0.005f, g); for (int i = 0; i < 5; i++) RBox(r, V(s * 0.322f, 1.72f + i * 0.025f, -0.22f), V(0.3f, 0.008f, 0.008f), 0.002f, Dark); foreach (float y in new[] { 0.3f, 1.0f, 1.7f }) Cyl(r, V(s * 0.64f, y, -0.216f), 0.009f, 0.09f, Steel, null, 12); } RBox(r, V(0.05f, 1.02f, -0.232f), V(0.03f, 0.16f, 0.03f), 0.01f, Steel); Cyl(r, V(0.05f, 0.88f, -0.222f), 0.013f, 0.012f, Brass, V(90, 0, 0), 18); Box(r, V(0.05f, 0.88f, -0.2295f), V(0.002f, 0.01f, 0.002f), Dark); RBox(r, V(-0.32f, 1.45f, -0.2195f), V(0.24f, 0.09f, 0.004f), 0.002f, Paper); Lines(r, V(-0.32f, 1.45f, -0.2225f), 0.18f, 3, 0.024f, Dark, 9, 0.001f);
    }
    static void Names(Node3D r) { RBox(r, V(0, 0, -0.008f), V(0.62f, 0.46f, 0.016f), 0.004f, AnnexKit.Mat("wood.jpg")); Box(r, V(0, 0, -0.0185f), V(0.56f, 0.4f, 0.004f), Tex("cork026.png", 1.5f, 1)); foreach (var (x, y, w, h, a, s) in new[] { (-0.13f, 0.02f, 0.21f, 0.29f, 2f, 3), (0.13f, 0.07f, 0.2f, 0.14f, -3f, 4), (0.12f, -0.1f, 0.15f, 0.11f, 4f, 5) }) { var p = Sub(r, "", V(x, y, -0.0235f)); p.RotationDegrees = V(0, 0, a); Box(p, V(0, 0, 0), V(w, h, 0.0015f), Paper); Lines(p, V(0, 0.0f, -0.0022f), w * 0.8f, h > 0.2f ? 9 : 4, 0.024f, Dark, s, 0.0012f); Ball(p, V(0, h / 2 - 0.012f, -0.005f), 0.006f, C(0.6f, 0.12f, 0.1f, 0.4f)); } }

    // ---------------------------------------------------------------- 152

    static void Book(Node3D r)
    {
        // open at the last page: nearly everything lies on the left, one leaf on the right
        var l = C(0.23f, 0.12f, 0.07f, 0.8f); var v = C(0.8f, 0.74f, 0.6f, 0.95f); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.172f, 0.006f, 0), V(0.336f, 0.012f, 0.47f), 0.005f, l); RBox(r, V(0, 0.01f, 0), V(0.09f, 0.018f, 0.47f), 0.008f, l);
        void Block(int s, float th, float edge) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int N = 26; float Y(float u) => 0.013f + th * Mathf.Min(1, Mathf.Sqrt(Mathf.Clamp(u / 0.13f, 0, 1)) * 1.12f - 0.12f * Mathf.Clamp(u / 0.4f, 0, 1)); Vector3 T(int i, float z) { float u = i / (float)N; return V(s * (0.004f + u * 0.318f), Y(u), z); } void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) { foreach (var p in (b - a).Cross(c - a).Dot(n) > 0 ? new[] { a, c, b, a, d, c } : new[] { a, b, c, a, c, d }) { st.SetNormal(n); st.SetUV(new Vector2(p.X * 3, p.Z * 3)); st.AddVertex(p); } } for (int i = 0; i < N; i++) { var a = T(i, -0.222f); var b = T(i + 1, -0.222f); var c = b with { Z = 0.222f }; var d = a with { Z = 0.222f }; var n = V(-(b.Y - a.Y) * s, Mathf.Abs(b.X - a.X), 0).Normalized(); Q(a, b, c, d, n); foreach (int z in new[] { -1, 1 }) { var e = (z < 0 ? a : d); var f = (z < 0 ? b : c); Q(e, f, f with { Y = 0.013f }, e with { Y = 0.013f }, V(0, 0, z)); } } var o = T(N, -0.222f); Q(o, o with { Z = 0.222f }, new Vector3(o.X, 0.013f, 0.222f), new Vector3(o.X, 0.013f, -0.222f), V(s, 0, 0)); var m = (StandardMaterial3D)v.Duplicate(); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; Inst(st.Commit(), m, r); for (int i = 1; i < (int)(th / 0.0045f); i++) { Box(r, V(s * 0.3223f, 0.013f + i * 0.0045f, 0), V(0.0016f, 0.0009f, 0.43f), C(0.6f, 0.52f, 0.38f, 1f)); Box(r, V(s * 0.17f, 0.013f + i * 0.0045f, -0.2225f), V(0.27f, 0.0009f, 0.0016f), C(0.6f, 0.52f, 0.38f, 1f)); } }
        Block(1, 0.062f, 1); Block(-1, 0.007f, 1); var ink = C(0.09f, 0.08f, 0.08f, 1f);   // (facing -z the reader stands on the -z side: their left is +x)
        var tx = Sub(r, "", Vector3.Zero); tx.RotationDegrees = V(0, 180, 0); LinesFlat(tx, V(-0.19f, 0.0755f, -0.17f), 0.22f, 17, 0.021f, ink, 152); LinesFlat(tx, V(0.18f, 0.0205f, -0.05f), 0.22f, 11, 0.021f, ink, 251); Tube(r, new[] { V(0.02f, 0.071f, 0.2f), V(0.012f, 0.045f, -0.1f), V(0.015f, 0.016f, -0.24f), V(0.03f, 0.006f, -0.29f) }, _ => 0.0035f, C(0.4f, 0.07f, 0.07f, 0.9f), 22, 6); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 0.322f, 0.006f, t * 0.218f), V(0.044f, 0.016f, 0.044f), 0.004f, Brass);
    }
    static void Pendant(Node3D r) { Rod(r, V(0, 0, 0), V(0, -0.72f, 0), 0.004f, Dark); Cyl(r, V(0, -0.012f, 0), 0.05f, 0.024f, C(0.1f, 0.13f, 0.11f, 0.6f), null, 24); var g = C(0.09f, 0.2f, 0.15f, 0.45f); Inst(Lathe(new[] { new Vector2(0.03f, -0.7f), new Vector2(0.045f, -0.74f), new Vector2(0.06f, -0.765f), new Vector2(0.2f, -0.85f), new Vector2(0.21f, -0.87f), new Vector2(0.2f, -0.866f), new Vector2(0.055f, -0.78f) }, 40), g, r); Ball(r, V(0, -0.825f, 0), 0.036f, C(1, 0.9f, 0.68f, 0.5f, 0, 2.2f), V(1, 1.2f, 1)); }
    static void Printer(Node3D r)
    {
        var g = C(0.62f, 0.61f, 0.56f, 0.8f); var d = C(0.3f, 0.3f, 0.29f, 0.8f); RBox(r, V(0, 0.36f, 0), V(0.62f, 0.68f, 0.56f), 0.012f, g); foreach (float y in new[] { 0.16f, 0.36f }) { RBox(r, V(0, y, -0.283f), V(0.56f, 0.17f, 0.016f), 0.005f, g); RBox(r, V(0, y + 0.03f, -0.294f), V(0.16f, 0.022f, 0.014f), 0.005f, d); } RBox(r, V(0, 0.56f, -0.2f), V(0.5f, 0.11f, 0.22f), 0.008f, d); Box(r, V(0.02f, 0.53f, -0.25f), V(0.32f, 0.006f, 0.22f), Paper, V(4, 0, 0)); RBox(r, V(0, 0.735f, 0.02f), V(0.62f, 0.075f, 0.52f), 0.014f, d); RBox(r, V(0, 0.785f, 0.03f), V(0.6f, 0.03f, 0.48f), 0.01f, g); RBox(r, V(0.0f, 0.715f, -0.3f), V(0.6f, 0.035f, 0.14f), 0.008f, g, V(-16, 0, 0)); RBox(r, V(0.17f, 0.742f, -0.3f), V(0.13f, 0.008f, 0.06f), 0.002f, C(0.16f, 0.32f, 0.22f, 0.4f, 0, 0.35f), V(-16, 0, 0)); for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) RBox(r, V(-0.02f + j * 0.026f, 0.74f + (i - 1) * 0.006f, -0.3f + (i - 1) * 0.022f), V(0.017f, 0.008f, 0.014f), 0.002f, Paper, V(-16, 0, 0)); Cyl(r, V(-0.2f, 0.741f, -0.3f), 0.016f, 0.012f, C(0.16f, 0.5f, 0.22f, 0.5f), V(-16, 0, 0), 20); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Cyl(r, V(s * 0.26f, 0.012f, t * 0.23f), 0.02f, 0.024f, Dark, null, 14);
    }

    // ---------------------------------------------------------------- 154

    /// <summary>One of the pair: a broad hammered band, half as high again as it was. A twisted-wire edge top and bottom, a chased
    /// zigzag between two scored lines with a boss in every tooth, green in the grooves, and the riveted lap where it was closed.</summary>
    static void Ring154(Node3D r, Vector3 at, float rad, Vector3? rot = null)
    {
        const float HH = 0.0125f; const int Seg = 72, Teeth = 14; var n = Sub(r, "Ring", at); if (rot is { } q) n.RotationDegrees = q;
        var b = C(0.4f, 0.27f, 0.145f, 0.44f, 0.4f); var hi = C(0.56f, 0.41f, 0.23f, 0.36f, 0.45f); var green = C(0.15f, 0.25f, 0.2f, 0.95f);
        // the band: a section swept round, its outside dented by the hammer
        Vector2[] sec = { new(0.0008f, -HH), new(0.0042f, -HH), new(0.0052f, -HH * 0.72f), new(0.0036f, -HH * 0.6f), new(0.0042f, -HH * 0.3f), new(0.0046f, 0), new(0.0042f, HH * 0.3f), new(0.0036f, HH * 0.6f), new(0.0052f, HH * 0.72f), new(0.0042f, HH), new(0.0008f, HH), new(-0.0006f, 0) };
        Vector3 P(int i, int k) { i %= Seg; k %= sec.Length; float a = i * Mathf.Tau / Seg, dent = k is > 2 and < 8 ? 0.00045f * Mathf.Sin(i * 2.7f + k * 1.9f) * Mathf.Sin(i * 1.3f + k) : 0; return V(Mathf.Cos(a) * (rad + sec[k].X + dent), sec[k].Y, Mathf.Sin(a) * (rad + sec[k].X + dent)); }
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); for (int i = 0; i < Seg; i++) for (int k = 0; k < sec.Length; k++) foreach (var (x, y) in new[] { (i, k), (i + 1, k), (i, k + 1), (i + 1, k), (i + 1, k + 1), (i, k + 1) }) st.AddVertex(P(x, y)); st.GenerateNormals(); Inst(st.Commit(), b, n);
        void Loop(Func<float, Vector3> f, float k, Material m, int steps) { var p = new List<Vector3>(); for (int i = 0; i <= steps; i++) p.Add(f(i * Mathf.Tau / steps)); Tube(n, p, _ => k, m, steps, 6); }
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float ph in new[] { 0f, Mathf.Pi }) Loop(a => { float w = a * 26 + ph, e = rad + 0.0046f + 0.0011f * Mathf.Cos(w); return V(Mathf.Cos(a) * e, s * (HH - 0.0002f) + 0.0011f * Mathf.Sin(w), Mathf.Sin(a) * e); }, 0.00115f, hi, 260);
            Loop(a => V(Mathf.Cos(a) * (rad + 0.0037f), s * HH * 0.6f, Mathf.Sin(a) * (rad + 0.0037f)), 0.0007f, green, 72);
        }
        Loop(a => { float w = a * Teeth / Mathf.Tau; w = Mathf.Abs(w - Mathf.Floor(w) - 0.5f) * 4 - 1; return V(Mathf.Cos(a) * (rad + 0.0045f), w * HH * 0.4f, Mathf.Sin(a) * (rad + 0.0045f)); }, 0.0008f, green, Teeth * 8);
        for (int i = 0; i < Teeth * 2; i++) { float a = (i + 0.5f) * Mathf.Tau / (Teeth * 2) - Mathf.Tau / (Teeth * 4); Ball(n, V(Mathf.Cos(a) * (rad + 0.0044f), (i % 2 == 0 ? -1 : 1) * HH * 0.18f, Mathf.Sin(a) * (rad + 0.0044f)), 0.0013f, hi); }
        // the lap: a plate over the join, two rivets
        var lap = Sub(n, "", V(0, 0, 0)); lap.RotationDegrees = V(0, 200, 0); RBox(lap, V(rad + 0.0052f, 0, 0), V(0.0026f, HH * 1.75f, 0.011f), 0.001f, b); foreach (int s in new[] { -1, 1 }) Ball(lap, V(rad + 0.0066f, s * HH * 0.5f, 0), 0.0019f, hi, V(0.6f, 1, 1));
    }
    static void Bracelets(Node3D r) { Ring154(r, V(-0.036f, 0.0138f, 0), 0.04f); Ring154(r, V(0.028f, 0.0312f, 0.008f), 0.04f, V(0, 0, -22)); }
    static void Stand(Node3D r) { var f = Cloth(new Color(0.22f, 0.3f, 0.5f)); RBox(r, V(0, 0.012f, 0), V(0.28f, 0.024f, 0.18f), 0.005f, Walnut); RBox(r, V(0, 0.044f, 0.004f), V(0.25f, 0.044f, 0.15f), 0.014f, f); RBox(r, V(0, 0.032f, -0.083f), V(0.09f, 0.018f, 0.004f), 0.002f, Brass, V(-20, 0, 0)); }
    static void Target(Node3D r)
    {
        var st = AnnexKit.Mat("metal3.jpg", new Color(0.62f, 0.62f, 0.62f)); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.42f, 0.95f, 0.04f), V(0.06f, 1.9f, 0.06f), 0.006f, Dark); RBox(r, V(s * 0.42f, 0.02f, 0.1f), V(0.09f, 0.04f, 0.6f), 0.008f, Dark); Rod(r, V(s * 0.42f, 1.3f, 0.06f), V(s * 0.42f, 0.04f, 0.38f), 0.018f, Dark); } RBox(r, V(0, 1.22f, 0), V(0.78f, 1.16f, 0.045f), 0.006f, st); foreach (int s in new[] { -1, 1 }) foreach (float y in new[] { 0.72f, 1.72f }) BoltZ(r, V(s * 0.34f, y, -0.027f), 0.016f, Dark);
        foreach (var (q, c) in new[] { (0.3f, 0.75f), (0.21f, 0.14f), (0.12f, 0.75f) }) { Cyl(r, V(0, 1.27f, -0.0245f - (0.3f - q) * 0.056f), q, 0.004f, C(c, c * 0.95f, c * 0.88f, 0.9f), V(90, 0, 0), 48); } var g = new Random(154); for (int i = 0; i < 7; i++) { float a = (float)g.NextDouble() * 6.3f, q = 0.05f + (float)g.NextDouble() * 0.25f; var p = Sub(r, "", V(Mathf.Cos(a) * q, 1.27f + Mathf.Sin(a) * q, -0.115f)); p.RotationDegrees = V((float)g.NextDouble() * 10 - 5, (float)g.NextDouble() * 10 - 5, 0); Dart(p); Cyl(p, V(0, 0, 0.081f), 0.02f, 0.003f, Steel, V(90, 0, 0), 7); }
    }
    /// <summary>A pale dart as long as a forearm: a bone, or what a bone would be if it were meant for this. Flies toward +z.</summary>
    static void Dart(Node3D r) { var b = C(0.8f, 0.76f, 0.64f, 0.7f); Tube(r, new[] { V(0, 0, -0.12f), V(0, 0.002f, 0), V(0, 0, 0.16f) }, t => t < 0.12f ? 0.009f : Mathf.Lerp(0.0065f, 0.001f, Mathf.Max(0, t - 0.5f) * 2), b, 18, 10); foreach (int s in new[] { -1, 1 }) Ball(r, V(s * 0.006f, 0, -0.121f), 0.009f, b); }
    static void GunRack(Node3D r) { var g = C(0.2f, 0.23f, 0.21f, 0.8f); RBox(r, V(0, 1.0f, -0.02f), V(1.5f, 1.5f, 0.04f), 0.006f, g); foreach (var (y, d) in new[] { (0.4f, 0.24f), (1.05f, 0.16f) }) RBox(r, V(0, y, -0.04f - d / 2), V(1.5f, 0.06f, d), 0.006f, g); for (int i = 0; i < 6; i++) { float x = -0.6f + i * 0.24f; foreach (int s in new[] { -1, 1 }) RBox(r, V(x + s * 0.045f, 1.12f, -0.17f), V(0.02f, 0.09f, 0.05f), 0.005f, Dark); if (i is 1 or 4 or 5) { var p = Sub(r, "", V(x, 0.44f, -0.15f)); RBox(p, V(0, 0.13f, 0), V(0.045f, 0.26f, 0.12f), 0.012f, Walnut, V(7, 0, 0)); RBox(p, V(0, 0.36f, 0.02f), V(0.04f, 0.24f, 0.07f), 0.008f, Dark); RBox(p, V(0, 0.55f, 0.018f), V(0.036f, 0.2f, 0.05f), 0.01f, Walnut); Rod(p, V(0, 0.45f, 0.02f), V(0, 0.98f, 0.02f), 0.009f, Dark); RBox(p, V(0, 0.32f, -0.055f), V(0.022f, 0.14f, 0.05f), 0.006f, Dark, V(14, 0, 0)); } else { Box(r, V(x, 1.42f, -0.043f), V(0.09f, 0.05f, 0.004f), Paper); Lines(r, V(x, 1.42f, -0.0465f), 0.06f, 2, 0.016f, Dark, i, 0.001f); } } }
    static void Photos(Node3D r) { Box(r, V(0, 0, -0.008f), V(0.9f, 0.6f, 0.016f), Tex("cork026.png", 1.5f, 1)); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.46f, 0, -0.014f), V(0.03f, 0.66f, 0.028f), 0.005f, Walnut); RBox(r, V(0, s * 0.315f, -0.014f), V(0.92f, 0.03f, 0.028f), 0.005f, Walnut); } int k = 0; foreach (var (x, y, a) in new[] { (-0.28f, 0.12f, 3f), (0.02f, 0.13f, -2f), (0.3f, 0.1f, 4f), (-0.05f, -0.15f, -2f) }) { var p = Sub(r, "", V(x, y, -0.021f)); p.RotationDegrees = V(0, 0, a); Box(p, V(0, 0, 0), V(0.23f, 0.19f, 0.0016f), Paper); Inst(new QuadMesh { Size = new Vector2(0.21f, 0.15f) }, Tex($"photo154_{k++}.png", 1, 0.8f), p, V(0, 0.01f, -0.0052f), V(0, 180, 0)); Ball(p, V(0, 0.085f, -0.006f), 0.006f, C(0.6f, 0.12f, 0.1f, 0.4f)); } }
    /// <summary>As it's worn: both hoops on the left forearm ("Rings"), and the bow in that fist (Bow, while it's drawn).</summary>
    static void Hold(Node3D r)
    {
        Bow(Sub(r, "Bow", V(0, 0, 0))); var g = Sub(r, "Rings", V(0, 0, 0)); var wrist = V(-0.035f, -0.006f, 0.074f); var d = (Elbow154 - wrist).Normalized();
        foreach (float t in new[] { 0.098f, 0.137f }) { var h = Sub(g, "", wrist + d * t); /* (over the sleeve: that is 0.04-0.05 thick) */ var x = d.Cross(Vector3.Up).Normalized(); h.Basis = new Basis(x, d, x.Cross(d)); Ring154(h, V(0, 0, 0), 0.0436f, V(t > 0.12f ? 6 : -4, t * 900, 0)); }
    }
    /// <summary>Where the bow arm's elbow is, in the bow's own space (the held view builds the arm to it).</summary>
    public static readonly Vector3 Elbow154 = new(-0.13f, -0.2f, 0.43f);

    internal static ShaderMaterial Glow154(float power, Color c) { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/bow154.gdshader") }; m.SetShaderParameter(Sn.Of("power"), power); m.SetShaderParameter(Sn.Of("base"), power); m.SetShaderParameter(Sn.Of("tint"), c); return m; }
    /// <summary>What forms in the hand: not quite a bow. Its grip at the origin, it shoots toward -z. "Up" and "Down" are the limbs,
    /// pivoted at the grip so they can be bent; every part is light (bow154.gdshader), brighter at its middle than at its edge.</summary>
    static void Bow(Node3D r)
    {
        Color gold = new(1f, 0.74f, 0.34f), pale = new(1f, 0.93f, 0.74f); void Lit(MeshInstance3D m) { m.SetMeta(Sn.Of("own_mat"), true); m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
        // the grip: swelling above and below the fist, a rest for an arrow nobody has
        foreach (int s in new[] { -1, 1 }) { Lit(Tube(r, new[] { V(0, 0, 0), V(0, s * 0.03f, 0), V(0, s * 0.052f, -0.002f), V(0, s * 0.072f, -0.006f) }, t => 0.011f + 0.007f * Mathf.Exp(-Mathf.Pow((t - 0.74f) * 7, 2)), Glow154(0.55f, gold), 20, 14)); Lit(Torus(r, V(0, s * 0.053f, -0.002f), 0.0185f, 0.0022f, Glow154(0.9f, pale))); Lit(Torus(r, V(0, s * 0.062f, -0.004f), 0.0165f, 0.0014f, Glow154(0.8f, pale))); }
        Lit(Tube(r, new[] { V(0.01f, 0.058f, -0.004f), V(0.024f, 0.06f, -0.012f), V(0.028f, 0.066f, -0.024f) }, t => 0.0035f * (1 - 0.6f * t), Glow154(0.8f, pale), 10, 8));
        // what is drawn: a shaft of light from the fingers, over the rest and past it, with a head and three vanes ("Shaft": its nock at the origin)
        var sh = Sub(r, "Shaft", V(0.02f, 0.066f, 0.06f)); Lit(Tube(sh, new[] { V(0, 0, 0), V(0, 0, -0.3f), V(0, 0, -0.6f) }, t => 0.0042f, Glow154(1.7f, pale), 12, 12)); Lit(Tube(sh, new[] { V(0, 0, 0.004f), V(0, 0, -0.3f), V(0, 0, -0.61f) }, t => 0.0085f * (0.5f + 0.5f * t), Glow154(0.55f, gold), 12, 16)); Lit(Tube(sh, new[] { V(0, 0, -0.595f), V(0, 0, -0.61f), V(0, 0, -0.665f) }, t => t < 0.35f ? 0.009f * t / 0.35f + 0.001f : 0.0101f * (1 - (t - 0.35f) / 0.65f) + 0.0004f, Glow154(1.2f, pale), 20, 12));
        for (int i = 0; i < 3; i++) { float a = Mathf.DegToRad(90 + i * 120); var o = V(Mathf.Cos(a), Mathf.Sin(a), 0); Lit(Tube(sh, new[] { o * 0.003f + V(0, 0, -0.02f), o * 0.013f + V(0, 0, -0.018f), o * 0.012f + V(0, 0, -0.045f), o * 0.003f + V(0, 0, -0.085f) }, t => 0.0022f, Glow154(0.8f, gold), 14, 6)); } foreach (var m in sh.GetChildren().OfType<MeshInstance3D>()) ((ShaderMaterial)m.MaterialOverride).SetShaderParameter(Sn.Of("along"), 1f);
        Vector3[] key = { V(0, 0.05f, 0), V(0, 0.115f, -0.03f), V(0, 0.2f, -0.05f), V(0, 0.29f, -0.034f), V(0, 0.36f, 0.018f), V(0, 0.405f, 0.052f), V(0, 0.432f, 0.044f), V(0, 0.436f, 0.02f) };
        Vector3 On(float t) { float u = Mathf.Clamp(t, 0, 1) * (key.Length - 1); int i = Mathf.Min((int)u, key.Length - 2); var a = key[Mathf.Max(0, i - 1)]; var d = key[Mathf.Min(key.Length - 1, i + 2)]; return key[i].CubicInterpolate(key[i + 1], a, d, u - i); }
        Vector3 Along(float t) => (On(t + 0.01f) - On(t - 0.01f)).Normalized();
        foreach (int s in new[] { -1, 1 })
        {
            var l = Sub(r, s > 0 ? "Up" : "Down", V(0, 0, 0)); Vector3 M(Vector3 v) => V(v.X, v.Y * s, v.Z);
            MeshInstance3D Limb(Func<float, Vector3> f, Func<float, float> k, ShaderMaterial m, int seg) { var p = new List<Vector3>(); for (int i = 0; i <= 40; i++) p.Add(M(f(i / 40f))); var x = Tube(l, p, k, m, 60, seg); Lit(x); return x; }
            Limb(On, t => 0.0062f * (1 - 0.72f * t), Glow154(1.1f, pale), 10);
            Limb(On, t => 0.021f * (1 - 0.7f * t) * Mathf.Min(1, 0.6f + t * 4), Glow154(0.16f, gold), 14);
            // two strands wound round the core, closing on it toward the tip
            for (int j = 0; j < 2; j++) { float ph = j * Mathf.Pi; Limb(t => { var d = Along(t); var n = Vector3.Right.Cross(d).Normalized(); float w = t * 26 + ph, q = 0.0125f * (1 - 0.72f * t); return On(t) + (Vector3.Right * Mathf.Cos(w) + n * Mathf.Sin(w)) * q; }, t => 0.0023f * (1 - 0.55f * t), Glow154(0.75f, gold), 7); }
            // bindings, and the horn at the end with nothing tied to it
            foreach (float t in new[] { 0.09f, 0.115f, 0.34f, 0.365f, 0.6f, 0.8f }) { var d = Along(t); var h = Sub(l, "", M(On(t))); h.RotationDegrees = V(Mathf.RadToDeg(Mathf.Atan2(d.Z, d.Y)) * s, 0, 0); Lit(Torus(h, V(0, 0, 0), 0.0155f * (1 - 0.68f * t), 0.0016f, Glow154(0.9f, pale))); }
            Lit(Ball(l, M(On(1)), 0.0042f, Glow154(1.2f, pale)));
        }
    }
}
