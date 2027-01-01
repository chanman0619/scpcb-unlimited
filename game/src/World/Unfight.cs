using System;
using System.Collections.Generic;
using Godot;

namespace ScpcbD.World;

/// <summary>
/// Two surfaces in one place flicker against each other (z-fighting; user 2026-12-31: "check for z-fighting across the facility"). Run over a
/// mesh as it's put together (rooms, props, doors): where two pieces of surface lie on one another looking the same way, the smaller is lifted
/// off the larger by a millimetre or so. Only what's drawn: collision is made from the originals. --zfightall checks the result.
/// </summary>
public static class Unfight
{
    public sealed class Part
    {
        public List<Vector3> V = null!; public List<Vector3>? N; public List<Vector2>? UV; public List<int>? I; public object? Mat; public bool Tex = true, Both, Clear;
        /// <summary>Adds a copy of a corner to every channel.</summary>
        public Action<int> Copy = _ => { };
        public int Tris => (I?.Count ?? V.Count) / 3;
        public int At(int k) => I != null ? I[k] : k;
        public Part Of(Material? m) { Mat = m; if (m is BaseMaterial3D b) { Tex = b.AlbedoTexture != null; Both = b.CullMode == BaseMaterial3D.CullModeEnum.Disabled; Clear = b.Transparency != BaseMaterial3D.TransparencyEnum.Disabled; } return this; }
    }

    static readonly bool Off = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--no-unfight") >= 0;
    const float Tol = 0.0008f, Lift = 0.0012f; public static long Ticks, Moved;

    struct T { public Vector3 A, B, C; public int P, K, Patch; public float D, U0, U1, V0, V1, Area; public (int, int, int, int) Key; }

    static readonly bool Log = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--unfightlog") >= 0;
    public static void Run(IReadOnlyList<Part> parts, float unit = 1) { for (int k = 0; k < 3 && Once(parts, unit) > 0; k++) { } }   // (again: what's lifted may come to lie on a third)
    static int Once(IReadOnlyList<Part> parts, float unit)
    {
        long t0 = Ticks, m0 = Moved; if (Off) return 0; long b0 = System.Diagnostics.Stopwatch.GetTimestamp(); int all = 0; foreach (var p in parts) all += p.Tris; if (all < 2 || all > 400000) return 0;
        Read(); ulong h = Hash(parts, unit); if (_known.TryGetValue(h, out var kept)) { Apply(parts, kept, unit); Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - b0; Hits++; return kept.Length; }
        _made = new(); Do(parts, unit); Missed++; _known[h] = _made.ToArray(); Apply(parts, _made.ToArray(), unit); double ms = (Ticks - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; if (Log && ms > 15) { int n = 0; foreach (var p in parts) n += p.Tris; GD.Print($"[unfight] {ms:0} ms (in all {Ticks * 1000 / System.Diagnostics.Stopwatch.Frequency}), {n} triangles, {_big} the most in one plane, {_pairs} pairs, {Moved - m0} lifted"); }
        return _made.Count;
    }
    static int _big, _pairs;
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    static void Do(IReadOnlyList<Part> parts, float unit)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); float tol = Tol / unit; int n = 0; foreach (var p in parts) n += p.Tris;
        var ts = new T[n]; var at = new Dictionary<(int, int, int, int), List<int>>(); var from = new int[parts.Count + 1]; for (int i = 0; i < parts.Count; i++) from[i + 1] = from[i] + parts[i].Tris;
        // (crumbs under a square centimetre can't be seen to flicker: they only come along with the piece they're part of)
        float crumb = 1e-4f / (unit * unit); var ps = new Part[parts.Count]; for (int i = 0; i < ps.Length; i++) ps[i] = parts[i];
        void Set(int lo, int hi)
        {
            int pi = 0; while (from[pi + 1] <= lo) pi++;
            for (int c = lo; c < hi; c++)
            {
                while (from[pi + 1] <= c) pi++; var p = ps[pi]; int k = c - from[pi], a = p.At(k * 3); ref var t = ref ts[c]; t.A = p.V[a]; t.B = p.V[p.At(k * 3 + 1)]; t.C = p.V[p.At(k * 3 + 2)]; t.P = pi; t.K = k; t.Patch = c; var m = (t.C - t.A).Cross(t.B - t.A); float len = m.Length(); if (len < 1e-7f) continue; m /= len; t.Area = len / 2;
                if (p.Both && p.N != null && p.N[a].Dot(m) < 0) m = -m;   // seen from both sides: its light says which way it looks
                int qx = Mathf.RoundToInt(m.X * 200), qy = Mathf.RoundToInt(m.Y * 200), qz = Mathf.RoundToInt(m.Z * 200); t.D = m.Dot((t.A + t.B + t.C) / 3); t.Key = (qx, qy, qz, Mathf.FloorToInt(t.D / tol)); if (len < crumb) continue;
                var w = new Vector3(qx, qy, qz).Normalized(); var u = w.Cross(Mathf.Abs(w.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(); var v = w.Cross(u);
                float x = t.A.Dot(u), y = t.B.Dot(u), z = t.C.Dot(u); t.U0 = Mathf.Min(x, Mathf.Min(y, z)); t.U1 = Mathf.Max(x, Mathf.Max(y, z)); x = t.A.Dot(v); y = t.B.Dot(v); z = t.C.Dot(v); t.V0 = Mathf.Min(x, Mathf.Min(y, z)); t.V1 = Mathf.Max(x, Mathf.Max(y, z));
            }
        }
        Set(0, n);
        void Take(HashSet<(int, int, int, int)>? late) { for (int i = 0; i < n; i++) { float a = ts[i].Area; if (a == 0 || a * 2 < crumb != (late != null) || late != null && !late.Contains(ts[i].Key)) continue; if (!at.TryGetValue(ts[i].Key, out var l)) at[ts[i].Key] = l = new(); l.Add(i); } }
        Take(null);
        // what overlaps what
        var hits = new List<(int, int)>(); var uvc = new Vector2[2];
        void Pair(int i, int j)
        {
            ref var t = ref ts[i]; ref var u = ref ts[j]; if (u.V0 >= t.V1 || t.V0 >= u.V1 || Mathf.Abs(t.D - u.D) > tol) return; var p = parts[t.P]; var q = parts[u.P]; if (p.Clear && q.Clear) return; bool same = ReferenceEquals(p.Mat, q.Mat); if (same && !p.Tex) return;
            if (!Overlap(t, u, 2e-5f / (unit * unit), out var mid)) return; if (same && p.UV != null && q.UV != null) { var d = Uv(p, t, mid) - Uv(q, u, mid); if (new Vector2(Mathf.PosMod(d.X + 0.5f, 1) - 0.5f, Mathf.PosMod(d.Y + 0.5f, 1) - 0.5f).Length() < 0.02f) return; } hits.Add((i, j));
        }
        foreach (var l in at.Values) if (l.Count > 1) l.Sort((a, b) => ts[a].U0.CompareTo(ts[b].U0));
        foreach (var (k, l) in at)
        {
            for (int a = 0; a < l.Count; a++) for (int b = a + 1; b < l.Count && ts[l[b]].U0 < ts[l[a]].U1; b++) Pair(l[a], l[b]);
            if (!at.TryGetValue((k.Item1, k.Item2, k.Item3, k.Item4 + 1), out var m)) continue; float wide = 0; foreach (int i in m) wide = Mathf.Max(wide, ts[i].U1 - ts[i].U0); int s = 0;
            foreach (int i in l) { while (s < m.Count && ts[m[s]].U0 < ts[i].U0 - wide) s++; for (int b = s; b < m.Count && ts[m[b]].U0 < ts[i].U1; b++) if (ts[m[b]].U1 > ts[i].U0) Pair(i, m[b]); }
        }
        _big = 0; foreach (var l in at.Values) _big = Math.Max(_big, l.Count); _pairs = hits.Count;
        if (hits.Count == 0) { Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - t0; return; }
        // the whole of a flat piece moves, never a triangle of it: joined at their corners, one material
        int Root(int i) { while (ts[i].Patch != i) i = ts[i].Patch = ts[ts[i].Patch].Patch; return i; }
        (int, int, int) Q(Vector3 v) => (Mathf.RoundToInt(v.X * unit * 2000), Mathf.RoundToInt(v.Y * unit * 2000), Mathf.RoundToInt(v.Z * unit * 2000));
        var planes = new HashSet<(int, int, int, int)>(); 
        foreach (var (i, j) in hits) { planes.Add(ts[i].Key); planes.Add(ts[j].Key); }
        var join = new Dictionary<((int, int, int), object?, (int, int, int)), int>(); var add = new List<(int, int, int, int)>(); foreach (var pl in planes) foreach (int o in new[] { -1, 1 }) add.Add((pl.Item1, pl.Item2, pl.Item3, pl.Item4 + o)); planes.UnionWith(add); Take(planes);
        foreach (var pl in planes) if (at.TryGetValue(pl, out var l)) foreach (int i in l) foreach (var v in new[] { ts[i].A, ts[i].B, ts[i].C }) { var key = (Q(v), parts[ts[i].P].Mat, (pl.Item1, pl.Item2, pl.Item3)); if (!join.TryGetValue(key, out int o)) join[key] = i; else { int a = Root(o), b = Root(i); if (a != b) ts[Mathf.Max(a, b)].Patch = Mathf.Min(a, b); } }
        var area = new Dictionary<int, float>(); var of = new Dictionary<int, List<int>>(); foreach (var pl in planes) if (at.TryGetValue(pl, out var l)) foreach (int i in l) { int r = Root(i); area[r] = area.GetValueOrDefault(r) + ts[i].Area; if (!of.TryGetValue(r, out var m)) of[r] = m = new(); m.Add(i); }
        var under = new HashSet<int>(); var twice = new SortedSet<int>(); var on = new Dictionary<int, HashSet<int>>(); bool Bigger(int a, int b) => area[a] != area[b] ? area[a] > area[b] : a < b;
        foreach (var (i, j) in hits) { int a = Root(i), b = Root(j); if (a == b) { int o = ts[i].Area > ts[j].Area || ts[i].Area == ts[j].Area && i < j ? j : i; twice.Add(o); continue; } float ahead = ts[j].D - ts[i].D; if (!Bigger(a, b)) { (a, b) = (b, a); ahead = -ahead; } if (ahead < -tol / 8) under.Add(b);   // (a little behind it: further to come)
            if (!on.TryGetValue(b, out var s)) on[b] = s = new(); s.Add(a); }
        var order = new List<int>(on.Keys); order.Sort((a, b) => a == b ? 0 : Bigger(a, b) ? -1 : 1); var level = new Dictionary<int, int>();
        foreach (int r in order) { int lv = 0; foreach (int b in on[r]) lv = Mathf.Max(lv, level.GetValueOrDefault(b)); level[r] = Mathf.Min(lv + (under.Contains(r) ? 2 : 1), 5); }
        foreach (var (r, lv) in level) foreach (int i in of[r]) if (!twice.Contains(i)) _made.Add((ts[i].P, ts[i].K, r, lv));
        foreach (int i in twice) _made.Add((ts[i].P, ts[i].K, -i - 1, level.GetValueOrDefault(Root(i)) + 1));   // (laid twice in one piece)
        Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
    }

    /// <summary>A surface's arrays taken apart, and put together again.</summary>
    public static Part From(Godot.Collections.Array a, Material? mat, out Func<Godot.Collections.Array> back)
    {
        Variant At(Mesh.ArrayType t) => a[(int)t]; bool Has(Mesh.ArrayType t) => At(t).VariantType != Variant.Type.Nil; var v = new List<Vector3>(At(Mesh.ArrayType.Vertex).AsVector3Array()); var n = Has(Mesh.ArrayType.Normal) ? new List<Vector3>(At(Mesh.ArrayType.Normal).AsVector3Array()) : null; var tg = Has(Mesh.ArrayType.Tangent) ? new List<float>(At(Mesh.ArrayType.Tangent).AsFloat32Array()) : null;
        var c = Has(Mesh.ArrayType.Color) ? new List<Color>(At(Mesh.ArrayType.Color).AsColorArray()) : null; var u = Has(Mesh.ArrayType.TexUV) ? new List<Vector2>(At(Mesh.ArrayType.TexUV).AsVector2Array()) : null; var u2 = Has(Mesh.ArrayType.TexUV2) ? new List<Vector2>(At(Mesh.ArrayType.TexUV2).AsVector2Array()) : null; var i = Has(Mesh.ArrayType.Index) ? new List<int>(At(Mesh.ArrayType.Index).AsInt32Array()) : null;
        back = () => { var o = new Godot.Collections.Array(); o.Resize((int)Mesh.ArrayType.Max); o[(int)Mesh.ArrayType.Vertex] = v.ToArray(); if (n != null) o[(int)Mesh.ArrayType.Normal] = n.ToArray(); if (tg != null) o[(int)Mesh.ArrayType.Tangent] = tg.ToArray(); if (c != null) o[(int)Mesh.ArrayType.Color] = c.ToArray(); if (u != null) o[(int)Mesh.ArrayType.TexUV] = u.ToArray(); if (u2 != null) o[(int)Mesh.ArrayType.TexUV2] = u2.ToArray(); if (i != null) o[(int)Mesh.ArrayType.Index] = i.ToArray(); return o; };
        return new Part { V = v, N = n, UV = u, I = i, Copy = k => { v.Add(v[k]); n?.Add(n[k]); if (tg != null) for (int q = 0; q < 4; q++) tg.Add(tg[k * 4 + q]); c?.Add(c[k]); u?.Add(u[k]); u2?.Add(u2[k]); } }.Of(mat);
    }

    // ---- what's been worked out before (assets/annex/unfight.bin, --bake-unfight: 3 s of a load otherwise), by the shape of the mesh ----
    static List<(int P, int K, int R, int L)> _made = new(); static readonly Dictionary<ulong, (int P, int K, int R, int L)[]> _known = new(); static bool _read; public static int Hits, Missed;
    public static readonly bool Baking = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--bake-unfight") >= 0; static string File => ScpcbD.Annex.AnnexMesh.AssetPath("unfight.bin");

    static ulong Hash(IReadOnlyList<Part> parts, float unit)
    {
        ulong h = 14695981039346656037; void Mix(ulong v) { h = (h ^ v) * 1099511628211; h ^= h >> 29; } Mix((ulong)parts.Count); Mix((ulong)BitConverter.SingleToInt32Bits(unit)); Mix(5); // (3: this code's own version)
        void Span(ReadOnlySpan<ulong> s) { foreach (ulong v in s) { h = (h ^ v) * 1099511628211; h ^= h >> 29; } }
        foreach (var p in parts)
        {
            Mix((ulong)(p.V.Count * 8L + (p.Tex ? 1 : 0) + (p.Both ? 2 : 0) + (p.Clear ? 4 : 0))); Span(System.Runtime.InteropServices.MemoryMarshal.Cast<Vector3, ulong>(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(p.V)));
            if (p.I != null) { Mix((ulong)p.I.Count); Span(System.Runtime.InteropServices.MemoryMarshal.Cast<int, ulong>(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(p.I))); }
        }
        return h;
    }

    static void Apply(IReadOnlyList<Part> parts, (int P, int K, int R, int L)[] moves, float unit)
    {
        var moved = new Dictionary<(int, int, int), int>(); var dirs = new Vector3[moves.Length];
        for (int m = 0; m < moves.Length; m++) { var p = parts[moves[m].P]; int k = moves[m].K * 3, a = p.At(k); var d = (p.V[p.At(k + 2)] - p.V[a]).Cross(p.V[p.At(k + 1)] - p.V[a]).Normalized(); dirs[m] = p.Both && p.N != null && p.N[a].Dot(d) < 0 ? -d : d; }
        for (int m = 0; m < moves.Length; m++)
        {
            var (pi, tri, r, lv) = moves[m]; var p = parts[pi]; var d = dirs[m] * (Lift * lv / unit); Moved++; if (p.I == null) { for (int k = 0; k < 3; k++) p.V[tri * 3 + k] += d; continue; }
            for (int k = 0; k < 3; k++) { int o = p.I[tri * 3 + k]; if (!moved.TryGetValue((pi, o, r), out int w)) { p.Copy(o); w = p.V.Count - 1; p.V[w] += d; moved[(pi, o, r)] = w; } p.I[tri * 3 + k] = w; }
        }
    }

    static void Read()
    {
        if (_read) return; _read = true;
        try
        {
            if (!System.IO.File.Exists(File)) return; using var r = new System.IO.BinaryReader(new System.IO.Compression.GZipStream(System.IO.File.OpenRead(File), System.IO.Compression.CompressionMode.Decompress)); int n = r.ReadInt32();
            for (int i = 0; i < n; i++) { ulong h = r.ReadUInt64(); var m = new (int, int, int, int)[r.ReadInt32()]; for (int k = 0; k < m.Length; k++) m[k] = (r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32()); _known[h] = m; }
        }
        catch (Exception e) { GD.PushWarning($"unfight.bin: {e.Message}"); _known.Clear(); }
    }

    /// <summary>--bake-unfight: everything this load met, added to what was there.</summary>
    public static void Bake()
    {
        using (var w = new System.IO.BinaryWriter(new System.IO.Compression.GZipStream(System.IO.File.Create(File), System.IO.Compression.CompressionLevel.SmallestSize))) { w.Write(_known.Count); foreach (var (h, m) in _known) { w.Write(h); w.Write(m.Length); foreach (var (a, b, c, d) in m) { w.Write(a); w.Write(b); w.Write(c); w.Write(d); } } }
        GD.Print($"bake-unfight: {_known.Count} meshes, {Missed} of them new, {new System.IO.FileInfo(File).Length / 1024} KB");
    }

    static Vector2 Uv(Part q, in T t, Vector3 p)
    {
        var v0 = t.B - t.A; var v1 = t.C - t.A; var v2 = p - t.A; float a = v0.Dot(v0), b = v0.Dot(v1), c = v1.Dot(v1), d = v2.Dot(v0), e = v2.Dot(v1), s = a * c - b * b, v = (c * d - b * e) / s, w = (a * e - b * d) / s; return q.UV![q.At(t.K * 3)] * (1 - v - w) + q.UV[q.At(t.K * 3 + 1)] * v + q.UV[q.At(t.K * 3 + 2)] * w;
    }

    static bool Overlap(in T t, in T u, float least, out Vector3 mid)
    {
        mid = default; var n = (t.C - t.A).Cross(t.B - t.A).Normalized(); var e = n.Cross(Mathf.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(); var f = n.Cross(e); Vector2 P(Vector3 p) => new(p.Dot(e), p.Dot(f));
        Span<Vector2> a = stackalloc Vector2[12], b = stackalloc Vector2[12]; a[0] = P(t.A); a[1] = P(t.B); a[2] = P(t.C); int c = 3; Span<Vector2> q = stackalloc Vector2[3]; q[0] = P(u.A); q[1] = P(u.B); q[2] = P(u.C); if ((q[1] - q[0]).Cross(q[2] - q[0]) < 0) (q[1], q[2]) = (q[2], q[1]);
        for (int k = 0; k < 3; k++)
        {
            var c0 = q[k]; var c1 = q[(k + 1) % 3]; int m = 0; for (int i = 0; i < c; i++) { var x = a[i]; var y = a[(i + 1) % c]; float sx = (c1 - c0).Cross(x - c0), sy = (c1 - c0).Cross(y - c0); if (sx >= 0) b[m++] = x; if (sx >= 0 != sy >= 0) b[m++] = x + (y - x) * (sx / (sx - sy)); }
            if (m < 3) return false; c = m; for (int i = 0; i < c; i++) a[i] = b[i];
        }
        float s = 0; var o = Vector2.Zero; for (int i = 0; i < c; i++) { s += a[i].Cross(a[(i + 1) % c]); o += a[i]; } if (Mathf.Abs(s) / 2 < least) return false; o /= c; mid = e * o.X + f * o.Y + n * n.Dot(t.A); return true;
    }
}
