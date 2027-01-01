using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;

namespace ScpcbD.Player;

/// <summary>
/// The hand in every first-person view (user 2026-12-31: "can you apply better hand modeling and posing to all other viewmodels?"): one hand, sculpted
/// open and flat with everything a hand has, then bent into each grip (ViewHands): the skin goes round the joints as one piece. Its own space: x toward
/// the index finger, y out of the palm, z from the wrist to the fingertips, the middle of the palm (inside the hand) at 0. Lengths are what the
/// grips were set with. The fingers are sculpted spread, so that they don't run together, and closed up when they're bent.
/// What takes seconds to sculpt is kept in assets/annex/hands.bin (--bake-hands writes it; raise Version after a change here, in Hand198 or in Sculpt200: its body is kept there too).
/// </summary>
public static class HandSculpt
{
    const int Version = 5;
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static float Cone(Vector3 p, Vector3 a, Vector3 b, float ra, float rb) { var pa = p - a; var ba = b - a; float h = Mathf.Clamp(pa.Dot(ba) / ba.Dot(ba), 0, 1); return (pa - ba * h).Length() - Mathf.Lerp(ra, rb, h); }
    static float U(float a, float b, float k) => AnnexSdf.SMin(a, b, k);
    static float H3(int x, int y, int z) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; } }
    static float N(Vector3 p) { int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y), z = Mathf.FloorToInt(p.Z); float u = p.X - x, v = p.Y - y, w = p.Z - z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); float L(float a, float b, float t) => a + (b - a) * t; return L(L(L(H3(x, y, z), H3(x + 1, y, z), u), L(H3(x, y + 1, z), H3(x + 1, y + 1, z), u), v), L(L(H3(x, y, z + 1), H3(x + 1, y, z + 1), u), L(H3(x, y + 1, z + 1), H3(x + 1, y + 1, z + 1), u), v), w); }
    static float Bell(float x, float w) => Mathf.Exp(-(x / w) * (x / w));

    // ---- the plan of it
    public static readonly float[] Across = { 0.0285f, 0.0095f, -0.0095f, -0.0268f }, Back = { 0, 0.004f, 0, -0.009f }, Fat = { 0.0101f, 0.0104f, 0.0099f, 0.0087f }; static readonly float[] Splay = { 11, 3, -6, -15.5f }, Size = { 0.95f, 1, 0.95f, 0.8f };
    public static readonly Vector3[] Start = Enumerable.Range(0, 4).Select(i => V(Across[i], 0, 0.03f + Back[i])).ToArray(); public static readonly float[][] Len = Size.Select(s => new[] { 0.024f + 0.03f * s, 0.027f * s, 0.022f * s }).ToArray();
    static readonly Vector3[] Way = Splay.Select(a => V(Mathf.Sin(Mathf.DegToRad(a)), 0, Mathf.Cos(Mathf.DegToRad(a)))).ToArray(); static readonly Vector3 ThumbWay = V(0.62f, 0.12f, 0.775f).Normalized();
    public static readonly Vector3 ThumbRoot = V(0.022f, 0, -0.03f); public static Vector3[] ThumbLine(Vector3 td, Vector3 td2) { var mid = ThumbRoot + (V(0.7f, 0, 0) + td * 0.5f).Normalized() * 0.03f; var j = mid + td * 0.03f; return new[] { ThumbRoot, mid, j, j + td2 * 0.026f }; }
    static readonly Vector3[] Thumb0 = ThumbLine(ThumbWay, ThumbWay);

    // ---- the shape
    static float FingerD(Vector3 p, int i, out float t)
    {
        var s = Start[i]; var f = Way[i]; float r = Fat[i], l1 = Len[i][0], l2 = l1 + Len[i][1], l3 = l2 + Len[i][2]; t = (p - s).Dot(f); if (t < -0.04f || t > l3 + 0.03f) return (p - (s + f * Mathf.Clamp(t, 0, l3))).Length() - r; var side = V(f.Z, 0, -f.X); float x = (p - s).Dot(side), y = p.Y, u = Mathf.Clamp(t / l3, 0, 1);
        float rr = r * (1 - 0.24f * u); rr += r * (0.09f * Bell(t - l1, 0.006f) + 0.06f * Bell(t - l2, 0.0045f) - 0.05f * Bell(t - (l1 * 0.5f), 0.01f)); float end = l3 - rr * 0.95f, tc = Mathf.Clamp(t, 0, end); float over = t - tc;
        // pads on the palm side, flatter across the back, the tip drawn in under the nail
        float pad = y > 0 ? 0.0011f * (Bell(t - l1 * 0.55f, 0.011f) + Bell(t - (l1 + l2) / 2, 0.007f) + 1.3f * Bell(t - (l2 + l3) / 2 - 0.001f, 0.007f)) : -0.0005f * Bell(t - (l2 + l3) / 2 - 0.003f, 0.006f); float d = Mathf.Sqrt(x * x / 1.04f + y * y * 1.06f + over * over) - rr - pad;
        // creases across the inside of the joints, and the loose skin over the backs of them
        if (y > -0.002f) d += 0.0009f * (Bell(t - l1, 0.0009f) + 0.7f * Bell(t - l1 + 0.0032f, 0.0008f) + Bell(t - l2, 0.0009f) + Bell(t - 0.016f, 0.001f)); else { d += 0.0002f * Bell(t - l1, 0.0055f) * Mathf.Cos(t * 3300) * Mathf.Clamp(-y / rr * 2 - 0.6f, 0, 1); d += 0.00015f * Bell(t - l2, 0.0035f) * Mathf.Cos(t * 4200) * Mathf.Clamp(-y / rr * 2 - 0.6f, 0, 1); d += NailD(x, -y, l3 - t, rr); } return d;
    }
    /// <summary>The nail: a plate let into the back of the tip, a groove round it, its edge just over the end.</summary>
    static float NailE(float x, float back, float r, float len) { float c = len * 0.53f, l = (back - c) / (len * 0.5f), w = x / (r * 0.8f); return Mathf.Pow(Mathf.Abs(l), 3.2f) + Mathf.Pow(Mathf.Abs(w), 3.2f); }
    static float NailD(float x, float y, float back, float r) { if (y < r * 0.35f || back > 0.018f || back < -0.002f) return 0; float e = NailE(x, back, r, 0.0125f); return e < 1 ? -0.00025f : e < 1.7f ? 0.0005f * (1.7f - e) / 0.7f : 0; }
    static float ThumbD(Vector3 p, out float t)
    {
        float a = Cone(p, Thumb0[0] + V(-0.003f, 0.003f, 0), Thumb0[1], 0.0165f, 0.0128f); var f = ThumbWay; const float l1 = 0.03f, l2 = 0.056f; t = (p - Thumb0[1]).Dot(f); var pal = (V(0, 1, 0) - f * f.Y).Normalized(); var side = f.Cross(pal); var q = p - Thumb0[1]; float x = q.Dot(side), y = q.Dot(pal), r = 0.0121f - 0.0022f * Mathf.Clamp(t / l2, 0, 1); r += 0.0009f * Bell(t - l1, 0.006f) - 0.0006f * Bell(t - 0.014f, 0.007f); float end = l2 - r * 0.9f, over = t - Mathf.Clamp(t, 0, end);
        float pad = y > 0 ? 0.0016f * Bell(t - 0.044f, 0.009f) : -0.0007f * Bell(t - 0.047f, 0.007f), d = Mathf.Sqrt(x * x / 1.12f + y * y * 1.1f + over * over) - r - pad; if (y > -0.002f) d += 0.0009f * (Bell(t - l1, 0.001f) + 0.6f * Bell(t - l1 + 0.0036f, 0.0009f)); else { d += 0.0002f * Bell(t - l1, 0.0055f) * Mathf.Cos(t * 3100) * Mathf.Clamp(-y / r * 2 - 0.6f, 0, 1); if (-y > r * 0.35f && l2 - t is > -0.002f and < 0.02f) { float e = NailE(x, l2 - t, r, 0.0145f); d += e < 1 ? -0.00025f : e < 1.7f ? 0.0005f * (1.7f - e) / 0.7f : 0; } } return U(a, d, 0.006f);
    }
    static float PalmD(Vector3 p)
    {
        float d = 9; for (int i = 0; i < 4; i++) { d = U(d, Cone(p, V(Across[i] * 0.42f, -0.0005f, -0.056f), Start[i] + V(0, -0.0012f, -0.002f), 0.0125f, 0.0101f), 0.009f); }
        d = U(d, AnnexSdf.Ellipsoid(p, V(0, 0.0015f, -0.008f), V(0.037f, 0.0112f, 0.04f)), 0.008f); d = U(d, AnnexSdf.Ellipsoid(p, V(-0.026f, 0.005f, -0.028f), V(0.0125f, 0.0115f, 0.029f)), 0.01f); d = U(d, AnnexSdf.Ellipsoid(p, V(0.024f, 0.005f, -0.024f), V(0.0145f, 0.0135f, 0.027f)), 0.01f);
        d = U(d, WristD(p - V(0, 0, -0.064f)), 0.012f); for (int i = 0; i < 4; i++) { d = U(d, (p - Start[i] - V(0, -0.0052f, 0.0005f)).Length() - 0.0088f * Fat[i] / 0.0101f, 0.005f); d = U(d, Cone(p, V(Across[i] * 0.45f, -0.0108f, -0.044f), Start[i] + V(0, -0.0112f, -0.006f), 0.0011f, 0.0019f), 0.0055f); }
        // the lines of the palm
        if (p.Y > 0) { float L(Vector3 a, Vector3 b, Vector3 c) { float m = 9; for (int k = 0; k < 8; k++) { Vector3 B(float t) => a * (1 - t) * (1 - t) + b * 2 * t * (1 - t) + c * t * t; var u = B(k / 8f); var v = B((k + 1) / 8f); m = Mathf.Min(m, new Vector2(Cone(p with { Y = 0 }, u, v, 0, 0), 0).X); } return Bell(m, 0.0011f); } d += 0.0009f * (L(V(-0.036f, 0, 0.012f), V(0, 0, 0.002f), V(0.018f, 0, 0.026f)) + L(V(0.036f, 0, 0.006f), V(0.004f, 0, 0.008f), V(-0.03f, 0, -0.018f)) + L(V(0.035f, 0, 0.004f), V(0.001f, 0, -0.004f), V(0.004f, 0, -0.05f))); } return d;
    }
    static float WristD(Vector3 p) { float x = p.X / 1.38f; return new Vector2(new Vector2(x, p.Y).Length() - 0.0168f, 0).X + Mathf.Max(0, p.Z - 0.006f) * 0.8f + Mathf.Max(0, 0.002f - p.Z) * 0.4f + Mathf.Max(0, -0.009f - p.Z) * 1.4f; }
    static float Skinned(float d, Vector3 p) => d - 0.00032f * (N(p * 260) - 0.5f) - 0.0002f * (N(p * 620) - 0.5f);
    static float HandD(Vector3 p) { float d = PalmD(p); d = U(d, ThumbD(p, out _), 0.009f); float fs = 9; for (int i = 0; i < 4; i++) fs = U(fs, FingerD(p, i, out _), 0.0016f); d = U(d, fs, 0.0035f); return d > 0.02f ? d : Skinned(d, p); }
    static float GloveD(Vector3 p) { float d = PalmD(p) - 0.0024f; d = U(d, ThumbD(p, out _) - 0.0021f, 0.012f); float fs = 9; for (int i = 0; i < 4; i++) fs = U(fs, FingerD(p, i, out _) - 0.0019f, 0.003f); d = U(d, fs, 0.006f); return d - 0.0011f * Mathf.Pow(1 - Mathf.Abs(N(V(p.X * 60, p.Y * 60, p.Z * 170)) * 2 - 1), 3) - 0.0004f * N(p * 420); }
    /// <summary>The forearm as far as the sleeve: from the wrist (0) along z, the inside of it up.</summary>
    static float ArmD(Vector3 p) { float z = Mathf.Clamp(p.Z / 0.09f, 0, 1), x = p.X / Mathf.Lerp(1.38f, 1.2f, z), r = Mathf.Lerp(0.0166f, 0.0232f, z * (2 - z)); float d = new Vector2(x, p.Y).Length() - r + Mathf.Max(0, -p.Z - 0.002f) * 0.4f + Mathf.Max(0, p.Z - 0.095f); d = U(d, (p - V(-0.0185f, -0.0095f, 0.012f)).Length() - 0.0072f, 0.009f); foreach (float q in new[] { -0.003f, 0.0045f }) d = U(d, Cone(p, V(q, 0.0152f, 0.002f), V(q * 1.5f, 0.019f, 0.08f), 0.0012f, 0.0006f), 0.006f); return Skinned(d, p); }

    static Color Skin(Vector3 p, float back, float red)
    {
        float a = N(p * 62 + V(2, 9, 4)), b = N(p * 190 + V(4, 1, 7)); var c = new Color(0.74f, 0.555f, 0.455f).Lerp(new Color(0.67f, 0.44f, 0.365f), Mathf.Clamp((a - 0.42f) * 2, 0, 1) * 0.8f).Lerp(new Color(0.8f, 0.625f, 0.51f), Mathf.Clamp((b - 0.55f) * 1.6f, 0, 1) * 0.5f); c = c.Lerp(new Color(0.8f, 0.52f, 0.45f), 0.35f * (1 - back)); c = c.Lerp(new Color(0.77f, 0.42f, 0.355f), Mathf.Clamp(red, 0, 1) * 0.6f);
        float v = Mathf.Pow(1 - Mathf.Abs(N(V(p.X * 60, p.Y * 40, p.Z * 26) + V(3, 8, 1) + V(1, 1, 1) * a * 1.5f) * 2 - 1), 10); return c.Lerp(new Color(0.42f, 0.36f, 0.42f), v * 0.42f * back);
    }
    static Color Shade(Color c, Vector3 p, Func<Vector3, float> f) { const float h = 0.0012f; var g = V(f(p + V(h, 0, 0)) - f(p - V(h, 0, 0)), f(p + V(0, h, 0)) - f(p - V(0, h, 0)), f(p + V(0, 0, h)) - f(p - V(0, 0, h))); g = g.LengthSquared() > 1e-12f ? g.Normalized() : Vector3.Up; float ao = Mathf.Clamp(f(p + g * 0.0022f) / 0.0022f, 0, 1), ao2 = Mathf.Clamp(f(p + g * 0.008f) / 0.008f, 0, 1); c = c * ((0.62f + 0.38f * ao) * (0.72f + 0.28f * ao2)); return new Color(c.R, c.G * (0.94f + 0.06f * ao), c.B * (0.92f + 0.08f * ao)); }
    static Color HandPaint(Vector3 p)
    {
        float back = Mathf.Clamp(0.5f - p.Y / 0.012f, 0, 1), red = 0; Color? nail = null; Color Plate(float e, float bk, float len) => bk < len * 0.14f ? new Color(0.87f, 0.79f, 0.68f) : bk > len * 0.8f ? new Color(0.88f, 0.7f, 0.65f) : new Color(0.83f, 0.58f, 0.52f);
        for (int i = 0; i < 4; i++) { float d = FingerD(p, i, out float t); if (d > 0.003f) continue; float l1 = Len[i][0], l2 = l1 + Len[i][1], l3 = l2 + Len[i][2]; red += back * (Bell(t - l1, 0.006f) + 0.8f * Bell(t - l2, 0.0045f)) + 0.8f * (1 - back) * Bell(t - l3 + 0.006f, 0.008f); var side = V(Way[i].Z, 0, -Way[i].X); float r = Fat[i] * 0.77f; if (-p.Y > r * 0.35f && l3 - t is > -0.002f and < 0.018f) { float e = NailE((p - Start[i]).Dot(side), l3 - t, r, 0.0125f); if (e < 1) nail = Plate(e, l3 - t, 0.0125f); else if (e < 1.6f) red += 0.9f; } }
        { float d = ThumbD(p, out float t); var pal = (V(0, 1, 0) - ThumbWay * ThumbWay.Y).Normalized(); var q = p - Thumb0[1]; float y = q.Dot(pal); if (d < 0.003f && t > 0) { red += (y < 0 ? 1 : 0.3f) * Bell(t - 0.03f, 0.006f) + (y > 0 ? 0.7f : 0) * Bell(t - 0.048f, 0.008f); if (-y > 0.0035f && 0.056f - t is > -0.002f and < 0.02f) { float e = NailE(q.Dot(ThumbWay.Cross(pal)), 0.056f - t, 0.0099f, 0.0145f); if (e < 1) nail = Plate(e, 0.056f - t, 0.0145f); else if (e < 1.6f) red += 0.9f; } } }
        for (int i = 0; i < 4; i++) red += back * 0.8f * Bell((p - Start[i]).Length() - 0.0f, 0.0145f); return Shade(nail ?? Skin(p, back, red), p, HandD);
    }
    static Color GlovePaint(Vector3 p) { float a = N(p * 80), b = N(p * 300); return Shade(new Color(0.43f, 0.27f, 0.13f).Lerp(new Color(0.3f, 0.18f, 0.08f), a * 0.8f).Lerp(new Color(0.55f, 0.38f, 0.2f), Mathf.Clamp(b * 2 - 1.2f, 0, 1) * 0.5f), p, GloveD); }

    // ---- made once
    static readonly Dictionary<string, Task<AnnexSdf.Data>> _jobs = new(); static bool _read; static readonly bool Baking = Array.IndexOf(CmdArgs.All, "--bake-hands") >= 0;
    /// <summary>A sculpted piece from the file, or made on another thread if it isn't there.</summary>
    public static Task<AnnexSdf.Data> Piece(string name, Func<AnnexSdf.Data> make) { lock (_jobs) { if (!_read) { _read = true; if (!Baking) Read(); } return _jobs.TryGetValue(name, out var t) ? t : _jobs[name] = Task.Run(make); } }
    static Task<AnnexSdf.Data> Of(string n) => Piece(n, () => n switch { "hand" => AnnexSdf.Compute(HandD, HandPaint, new Aabb(V(-0.068f, -0.022f, -0.09f), V(0.17f, 0.052f, 0.24f)), 0.0012f, 8, 6), "glove" => AnnexSdf.Compute(GloveD, GlovePaint, new Aabb(V(-0.072f, -0.026f, -0.092f), V(0.178f, 0.06f, 0.246f)), 0.0016f, 8, 6), _ => AnnexSdf.Compute(ArmD, p => Shade(Skin(p + V(0.3f, 0, 0), Mathf.Clamp(0.5f - p.Y / 0.012f, 0, 1), 0), p, ArmD), new Aabb(V(-0.036f, -0.032f, -0.022f), V(0.072f, 0.064f, 0.122f)), 0.0017f, 8, 6) });
    public static void Preload() { Of("hand"); Of("arm"); }
    static string FilePath => AnnexMesh.AssetPath("hands.bin");
    static void Read()
    {
        try
        {
            if (!File.Exists(FilePath)) return; using var r = new BinaryReader(new GZipStream(File.OpenRead(FilePath), CompressionMode.Decompress)); if (r.ReadInt32() != Version) { GD.Print("hands.bin is older than the code: sculpting them again (--bake-hands)"); return; } int n = r.ReadInt32();
            for (int k = 0; k < n; k++) { string name = r.ReadString(); int nv = r.ReadInt32(), ni = r.ReadInt32(); T[] A<T>(int c) where T : unmanaged { var a = new T[c]; r.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan())); return a; } var d = new AnnexSdf.Data { Verts = A<Vector3>(nv), Normals = A<Vector3>(nv), Uvs = new Vector2[nv] }; d.Colors = A<uint>(nv).Select(c => Color.Color8((byte)c, (byte)(c >> 8), (byte)(c >> 16))).ToArray(); d.Indices = A<int>(ni); for (int v = 0; v < nv; v++) d.Uvs[v] = new Vector2(d.Verts[v].X + d.Verts[v].Z, d.Verts[v].Y) * 8;   /* (as AnnexSdf.Compute lays them, at the scale of every piece here) */ _jobs[name] = Task.FromResult(d); }
        }
        catch (Exception e) { GD.PushWarning("hands.bin: " + e.Message); }
    }
    /// <summary>Tool: sculpts everything and writes the file.</summary>
    public static void Bake()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); Of("hand"); Of("arm"); Of("glove"); Hand198.Preload(); Sculpt200.Preload(); var all = _jobs.OrderBy(x => x.Key).ToList(); foreach (var j in all) j.Value.Wait(); using (var w = new BinaryWriter(new GZipStream(File.Create(FilePath), CompressionLevel.SmallestSize)))
        { w.Write(Version); w.Write(all.Count); foreach (var (name, t) in all) { var d = t.Result; w.Write(name); w.Write(d.Verts.Length); w.Write(d.Indices.Length); void A<T>(T[] a) where T : unmanaged => w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan())); A(d.Verts); A(d.Normals); A(d.Colors!.Select(c => { var q = c.Clamp(); return (uint)q.R8 | (uint)q.G8 << 8 | (uint)q.B8 << 16; }).ToArray()); A(d.Indices); } }
        GD.Print($"[hands] {string.Join(", ", all.Select(x => $"{x.Key} {x.Value.Result.Verts.Length}"))} vertices, {new FileInfo(FilePath).Length / 1024} KB, {sw.ElapsedMilliseconds} ms");
    }

    // ---- bent
    /// <summary>A pose: each finger's three bends (degrees), and the thumb's two directions, in the hand's own space.</summary>
    public sealed record Pose(float[][] Curl, Vector3 Thumb, Vector3 Thumb2) { /// <summary>Which way the forearm goes from the wrist (the heel of the hand bends after it).</summary>
        public Vector3 Arm = new(0, 0, -1); }
    /// <summary>A finger's centre line when bent: knuckle, two joints, tip.</summary>
    public static Vector3[] Line(int i, float[] b) { var l = new Vector3[4]; l[0] = Start[i]; float a = 0; for (int j = 0; j < 3; j++) { a += Mathf.DegToRad(b[j]); l[j + 1] = l[j] + V(Across[i] * 0.35f * Mathf.Cos(a), Mathf.Sin(a), Mathf.Cos(a)).Normalized() * Len[i][j]; } return l; }
    static float Ease(float x) { x = Mathf.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
    static Basis Frame(Vector3 along, Vector3 back) { var b = (back - along * back.Dot(along)).Normalized(); return new Basis(along, b, along.Cross(b)); }
    /// <summary>The sculpted hand in this pose. toWorld takes its space to the model's; a mirror image of itself (a right hand) has its faces turned.</summary>
    public static ArrayMesh Bent(Pose pose, Transform3D toWorld, bool mirrored, bool glove)
    {
        var d = Of(glove ? "glove" : "hand").Result; int n = d.Verts.Length; var vs = new Vector3[n]; var ns = new Vector3[n]; const float step = 0.0005f, w0 = 0.009f, w1 = 0.0068f; const int Steps = 300;
        // each finger's centre line and turn, a step at a time
        var at = new Vector3[4][]; var turn = new Basis[4][]; for (int i = 0; i < 4; i++)
        {
            at[i] = new Vector3[Steps]; turn[i] = new Basis[Steps]; float l1 = Len[i][0], l2 = l1 + Len[i][1]; float shut = Mathf.DegToRad(Splay[i]) - Across[i] * 0.35f; var c = Start[i] - Way[i] * w0; var b = pose.Curl[i];
            for (int k = 0; k < Steps; k++) { float t = -w0 + k * step, a = b[0] * Ease((t + w0) / (2 * w0)) + b[1] * Ease((t - l1 + w1) / (2 * w1)) + b[2] * Ease((t - l2 + w1) / (2 * w1)); var m = new Basis(Vector3.Right, -Mathf.DegToRad(a)) * new Basis(Vector3.Up, -shut * Ease((t + w0) / (2 * w0))); at[i][k] = c; turn[i][k] = m; c += m * Way[i] * step; }
        }
        (Vector3 p, Vector3 q) Finger(int i, Vector3 p, Vector3 nm) { float t = (p - Start[i]).Dot(Way[i]); if (t <= -w0) return (p, nm); float k = (t + w0) / step; int a = Mathf.Min((int)k, Steps - 2); float f = Mathf.Min(k - a, 1); var off = p - Start[i] - Way[i] * t; var m = turn[i][a]; var m2 = turn[i][a + 1]; return ((at[i][a] + m * off).Lerp(at[i][a + 1] + m2 * off, f), m * nm); }
        var heel = new Quaternion(V(0, 0, -1), pose.Arm.Normalized()); if (heel.GetAngle() > 1.5f) heel = Quaternion.Identity.Slerp(heel, 1.5f / heel.GetAngle());
        // the thumb: three bones
        var l = ThumbLine(pose.Thumb, pose.Thumb2); var palmBack = V(0.18f, -1, 0); Basis R(int j) { var from = (Thumb0[j + 1] - Thumb0[j]).Normalized(); var to = (l[j + 1] - l[j]).Normalized(); return Frame(to, palmBack) * Frame(from, V(0, -1, 0)).Inverse(); } var tr = new[] { R(0), R(1), R(2) };
        System.Threading.Tasks.Parallel.For(0, (n + 1023) / 1024, bl => { for (int v = bl * 1024; v < Math.Min(n, bl * 1024 + 1024); v++)
        {
            var p = d.Verts[v]; var nm = d.Normals[v]; float dt = ThumbD(p, out float tt), dp = PalmD(p); float side = p.X > 0.02f && p.Z < 0.07f ? Ease((dp - dt) / 0.009f + 0.5f) : 0; if (tt > 0.006f && dt < 0.003f) side = Mathf.Max(side, Ease((tt - 0.004f) / 0.008f));
            // which finger, and how much of the next one
            Vector3 o, on; float m0 = 9, m1 = 9; int i0 = 0, i1 = 0; for (int i = 0; i < 4; i++) { float q = (p - Start[i] - Way[i] * Mathf.Max(0, (p - Start[i]).Dot(Way[i]))).Length() - Fat[i]; if (q < m0) { m1 = m0; i1 = i0; m0 = q; i0 = i; } else if (q < m1) { m1 = q; i1 = i; } }
            (o, on) = Finger(i0, p, nm); float mix = 0.5f - 0.5f * Ease((m1 - m0) / 0.005f); if (mix > 0.002f && (p - Start[i0]).Dot(Way[i0]) < 0.024f) { var (o2, n2) = Finger(i1, p, nm); o = o.Lerp(o2, mix); on = on.Lerp(n2, mix); }
            if (side > 0)
            {
                float a1 = Ease((tt + 0.007f) / 0.014f), a2 = Ease((tt - 0.03f + 0.0065f) / 0.013f); (Vector3, Vector3) B(int j) => (l[j] + tr[j] * (p - Thumb0[j]), tr[j] * nm); var (x0, y0) = B(0); var (x1, y1) = B(1); var (x2, y2) = B(2); var x = x0.Lerp(x1, a1).Lerp(x2, a2); var y = y0.Lerp(y1, a1).Lerp(y2, a2); o = o.Lerp(x, side); on = on.Lerp(y, side);
            }
            if (p.Z < -0.038f) { float h = Ease((-0.038f - p.Z) / 0.026f); var m = new Basis(Quaternion.Identity.Slerp(heel, h)); var piv = V(0, 0, -0.062f); o = piv + m * (o - piv); on = m * on; }
            vs[v] = toWorld * o; ns[v] = (toWorld.Basis * on).Normalized();
        } });
        return Arrays(d, vs, ns, mirrored);
    }
    static ArrayMesh Arrays(AnnexSdf.Data d, Vector3[] vs, Vector3[] ns, bool mirrored)
    {
        var ix = d.Indices; if (mirrored) { ix = (int[])ix.Clone(); for (int i = 0; i + 2 < ix.Length; i += 3) (ix[i + 1], ix[i + 2]) = (ix[i + 2], ix[i + 1]); } return AnnexSdf.Build(new AnnexSdf.Data { Verts = vs, Normals = ns, Colors = d.Colors, Uvs = d.Uvs, Indices = ix });
    }
    public static ArrayMesh Forearm(Transform3D t, bool mirrored) { var d = Of("arm").Result; return Arrays(d, d.Verts.Select(p => t * p).ToArray(), d.Normals.Select(p => (t.Basis * p).Normalized()).ToArray(), mirrored); }

    // ---- closed on what it holds
    /// <summary>Closes each finger, a joint at a time, until it meets what's held (points on its surface, in the hand's own space), never far from the way the grip was set; one that meets nothing stays as it was set.</summary>
    public static Pose Fit(Pose set, Vector3[] pts, float thumbCurl, float fat)
    {
        var curl = new float[4][];
        for (int i = 0; i < 4; i++)
        {
            var spec = set.Curl[i]; var near = pts.Where(p => p.DistanceTo(Start[i]) < 0.125f).ToArray(); curl[i] = spec; if (near.Length == 0) continue; float r = Fat[i] * 0.86f * fat; int id = i;
            float limit = 1; float Gap(float[] b, int first) { var l = Line(id, b); float m = 9; for (int s = first; s < 3; s++) { var a = l[s]; var c = l[s + 1]; if (s == 0) a = a.Lerp(c, 0.3f); else if (s == first) a = a.Lerp(c, 0.25f); var ba = c - a; float bb = ba.LengthSquared(), rr = r * (1 - 0.09f * s); foreach (var p in near) { var pa = p - a; float h = Mathf.Clamp(pa.Dot(ba) / bb, 0, 1); m = Mathf.Min(m, (pa - ba * h).Length() / rr); } } return m; }
            bool Hit(float[] b, int first) => Gap(b, first) < limit;
            float Close(float[] b, int j, float to, int first, out bool met) { float a = b[j]; met = false; float g0 = Gap(b, first); limit = j == 0 ? 1 : Mathf.Min(1, g0 - 0.05f); if (j > 0 && g0 < 1) met = true;   /* (what it rests on already isn't in the way, unless it would go further in) */ while (a < to) { b[j] = a + 4; if (Hit(b, first)) { met = true; for (int k = 0; k < 3; k++) { b[j] = a + 1; if (Hit(b, first)) break; a += 1; } break; } a += 4; } b[j] = Mathf.Min(a, to); return b[j]; }
            var g = new[] { Mathf.Max(-8, spec[0] - 42), spec[1] * 0.5f, spec[2] * 0.5f }; if (Hit(g, 0)) { g = new[] { -8f, spec[1] * 0.25f, spec[2] * 0.25f }; if (Hit(g, 0)) continue; }
            Close(g, 0, spec[0] + 25, 0, out bool m0); Close(g, 1, spec[1] + 40, 1, out bool m1); Close(g, 2, spec[2] + 28, 2, out bool m2); if (Array.IndexOf(CmdArgs.All, "--handfit") >= 0) GD.Print($"[fit] finger {i} set {spec[0]:0} {spec[1]:0} {spec[2]:0} -> {g[0]:0} {g[1]:0} {g[2]:0} met {m0} {m1} {m2}, {near.Length} points"); if (m0 || m1 || m2) curl[i] = g;
        }
        var td = set.Thumb; var td2 = set.Thumb2; if (thumbCurl >= 0)
        {
            var near = pts.Where(p => p.DistanceTo(ThumbRoot) < 0.12f).ToArray(); var ax = td.Cross(V(0, 1, 0)); ax = ax.LengthSquared() < 1e-5f ? V(1, 0, 0) : ax.Normalized(); float r = 0.0092f * fat; Vector3 T(float a) => td.Rotated(ax, Mathf.DegToRad(a)); Vector3 T2(float a, float c) => td.Rotated(ax, Mathf.DegToRad(a + c)); bool met = false;
            bool Hit(float a, float c) { var l = ThumbLine(T(a), T2(a, c)); for (int s = 1; s < 3; s++) { var o = s == 1 ? l[1].Lerp(l[2], 0.4f) : l[2]; var ba = l[s + 1] - o; float bb = ba.LengthSquared(); foreach (var p in near) { var pa = p - o; float h = Mathf.Clamp(pa.Dot(ba) / bb, 0, 1); if ((pa - ba * h).LengthSquared() < r * r) return true; } } return false; }
            if (near.Length > 0) { float a = -38; if (!Hit(a, thumbCurl * 0.4f)) { while (a < 48) { if (Hit(a + 2, thumbCurl * 0.4f)) { met = true; break; } a += 2; } float c = thumbCurl * 0.4f; while (c < thumbCurl + 28) { if (Hit(a, c + 3)) { met = true; break; } c += 3; } if (Array.IndexOf(CmdArgs.All, "--handfit") >= 0) GD.Print($"[fit] thumb tilt {a:0} curl {thumbCurl:0} -> {c:0} met {met}"); if (met) { td2 = T2(a, c); td = T(a); } } }
        }
        return new Pose(curl, td, td2) { Arm = set.Arm };
    }
    /// <summary>The thumb's two directions that put its tip on a point (in the hand's own space), bent outward at the joint.</summary>
    public static (Vector3, Vector3) Reach(Vector3 to)
    {
        var td = ThumbWay; var td2 = td; for (int k = 0; k < 12; k++) { var mid = ThumbLine(td, td2)[1]; var d = to - mid; float l = Mathf.Clamp(d.Length(), 0.02f, 0.0555f), a = Mathf.Acos(Mathf.Clamp((0.03f * 0.03f + l * l - 0.026f * 0.026f) / (2 * 0.03f * l), -1, 1)); var n = d.Normalized(); var ax = n.Cross(V(0, 1, 0)); ax = ax.LengthSquared() < 1e-5f ? V(1, 0, 0) : ax.Normalized(); td = n.Rotated(ax, -a); td2 = (mid + n * l - mid - td * 0.03f).Normalized(); } return (td, td2);
    }
    /// <summary>How far the palm has to move along y to lie against what it holds: nothing if it does, or if there's nothing close.</summary>
    public static float Settle(Vector3[] pts) { float y = 9; foreach (var p in pts) if (p.Y > -0.004f && Mathf.Abs(p.X) < 0.03f && p.Z is > -0.03f and < 0.036f) y = Mathf.Min(y, p.Y); float gap = y - 0.0122f; return gap is > 0.002f and < 0.028f ? gap - 0.001f : gap is < -0.002f and > -0.012f ? gap : 0; }
    /// <summary>Points every few millimetres over the surface of a model that isn't in the tree yet, through a transform, near the middle.</summary>
    public static Vector3[] Points(Node3D model, Transform3D into, float within)
    {
        var o = new List<Vector3>(); void Walk(Node n, Transform3D t) { if (n is Node3D q) { if (!q.Visible) return; t *= q.Transform; } if (n is MeshInstance3D { Mesh: { } m }) for (int s = 0; s < m.GetSurfaceCount(); s++) { var ar = m.SurfaceGetArrays(s); var v = ar[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var x = ar[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil ? null : ar[(int)Mesh.ArrayType.Index].AsInt32Array(); int c = x is { Length: > 0 } ? x.Length : v.Length; for (int i = 0; i + 2 < c; i += 3) { Vector3 P(int k) => t * v[x is { Length: > 0 } ? x[k] : k]; var a = P(i); var b = P(i + 1); var d = P(i + 2); float big = Mathf.Max(a.DistanceTo(b), Mathf.Max(b.DistanceTo(d), a.DistanceTo(d))); if (a.Length() > within + big) continue; int k2 = Mathf.Clamp((int)(big / 0.0045f) + 1, 1, 60); for (int e = 0; e <= k2; e++) for (int f = 0; f <= k2 - e; f++) { var p = a + (b - a) * (e / (float)k2) + (d - a) * (f / (float)k2); if (p.Length() < within) o.Add(p); } } } foreach (var ch in n.GetChildren()) Walk(ch, t); }
        Walk(model, into); var seen = new HashSet<Vector3I>(); return o.Where(p => seen.Add(new Vector3I(Mathf.RoundToInt(p.X / 0.0028f), Mathf.RoundToInt(p.Y / 0.0028f), Mathf.RoundToInt(p.Z / 0.0028f)))).ToArray();
    }

    // ---- the sleeve
    static readonly Dictionary<int, ArrayMesh> _sleeves = new();
    /// <summary>The jumpsuit's sleeve along z from 0: a stitched hem turned in on itself, then cloth in folds.</summary>
    public static ArrayMesh Sleeve(float length)
    {
        int key = Mathf.RoundToInt(length * 100); if (_sleeves.TryGetValue(key, out var had) && GodotObject.IsInstanceValid(had)) return had; const int A = 56; int L = 26 + (int)(length / 0.006f); var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        (Vector3 p, Color c) P(int i, int j)
        {
            float a = Mathf.Tau * j / A, z, r; if (i < 8) { float q = i / 7f * Mathf.Pi; z = 0.004f - 0.0035f * Mathf.Sin(q); r = 0.0275f + 0.0052f * (1 - Mathf.Cos(q)) / 2 + (i == 0 ? -0.006f : 0); if (i == 0) z = 0.02f; } else { z = 0.004f + (i - 8) * length / (L - 9); r = 0.0327f; }
            float body = Ease((z - 0.026f) / 0.008f), stitch = Bell(z - 0.0245f, 0.0012f); r += body * (0.0022f + 0.013f * Mathf.Clamp(z / 0.25f, 0, 1.3f)) - 0.0012f * stitch; float w = body * (0.0032f * Mathf.Sin(z * 150 + 1.6f * Mathf.Sin(a * 2 + 1) + a) * (0.4f + 0.6f * Mathf.Sin(a + 0.8f)) + 0.0045f * (N(V(Mathf.Cos(a) * 1.6f, Mathf.Sin(a) * 1.6f, z * 34)) - 0.5f) + 0.0016f * (N(V(Mathf.Cos(a) * 4, Mathf.Sin(a) * 4, z * 95)) - 0.5f)) + (1 - body) * 0.0006f * Mathf.Sin(a * 9); r += w; float k = 0.82f + Mathf.Clamp(w * 70, -0.24f, 0.2f) - 0.25f * stitch; if (i < 4) k *= 0.45f; if (body < 0.5f && i >= 8 && j % 2 == 0 && Mathf.Abs(z - 0.021f) < 0.0016f) k *= 0.8f; k *= 0.94f + 0.12f * N(V(a * 14, z * 900, 3));
            return (V(Mathf.Cos(a) * r * 1.1f, Mathf.Sin(a) * r, z), new Color(0.86f * k, 0.43f * k, 0.115f * k));
        }
        for (int i = 0; i < L; i++) for (int j = 0; j <= A; j++) { var (p, c) = P(i, j % A); st.SetColor(c); st.SetUV(new Vector2(j * 0.4f, p.Z * 40)); st.AddVertex(p); } for (int i = 0; i + 1 < L; i++) for (int j = 0; j < A; j++) { int a = i * (A + 1) + j, b = a + A + 1; foreach (int k in new[] { a, a + 1, b + 1, a, b + 1, b }) st.AddIndex(k); } st.GenerateNormals(); return _sleeves[key] = st.Commit();
    }
}
