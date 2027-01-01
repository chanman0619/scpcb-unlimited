using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// Test: --zfightall[=ROOMNAMEPART] (with --nostream): faces that lie on one another, facing the same way out into the open, in one room of
/// every kind of a built map, its doors, props and the edges of its neighbours included. Works on triangles, so pieces merged into one mesh
/// count too (--annex-zfight only compares whole pieces). A face nobody can see (rays from it meet the backs of others) is left out, and so
/// is one with the same picture in the same place as the other.
/// </summary>
public static class ZFightAll
{
    sealed class Surf { public Vector3[] V = null!; public Vector3[]? N; public Vector2[]? T; public int[] I = null!; }
    struct Tri { public Vector3 A, B, C, N, Air; public float D, U0, U1, V0, V1; public Vector2 Ta, Tb, Tc; public int Owner, Mat; public bool Both; }
    sealed class Job { public RoomInstance R = null!; public List<Tri> T = new(); public List<Vector3> Seeds = new(); public Vector3 Lo, Hi; }

    public static void Run(Facility f, Node root)
    {
        string only = CmdArg(); const float Tol = 0.0007f; GD.Print($"zfightall: {Unfight.Moved} triangles lifted while loading, {Unfight.Ticks * 1000 / System.Diagnostics.Stopwatch.Frequency} ms"); int part = 0, parts = 1; if (only.Contains('/')) { var kn = only.Split('/'); part = int.Parse(kn[0]); parts = int.Parse(kn[1]); only = ""; } int kind = 0; var cache = new Dictionary<(ulong, int), Surf?>(); var owners = new List<string>(); var mats = new List<(Material? m, string name, bool tex, bool both, bool clear)>(); var matId = new Dictionary<ulong, int>();
        // whose each piece is: the room it hangs under, else the room it stands in
        var byNode = new Dictionary<Node, RoomInstance>(); foreach (var (r, n) in f.RoomNodes) byNode[n] = r;
        const float K = ScpcbD.Core.Units.BlitzToMeters; var grid = new Dictionary<(int, int), List<RoomInstance>>();
        foreach (var r in f.RoomNodes.Keys) for (int x = Mathf.FloorToInt(r.MinX * K / 8); x <= Mathf.FloorToInt(r.MaxX * K / 8); x++) for (int z = Mathf.FloorToInt(-r.MaxZ * K / 8); z <= Mathf.FloorToInt(-r.MinZ * K / 8); z++) { if (!grid.TryGetValue((x, z), out var l)) grid[(x, z)] = l = new(); l.Add(r); }
        bool In(RoomInstance r, Vector3 p, float m) => p.X > r.MinX * K - m && p.X < r.MaxX * K + m && p.Z > -r.MaxZ * K - m && p.Z < -r.MinZ * K + m;
        var of = new Dictionary<RoomInstance, List<(MeshInstance3D mi, string path)>>();
        void Walk(Node n, RoomInstance? own, string path)
        {
            if (n is Node3D { Visible: false } && !byNode.ContainsKey(n) || n is CanvasItem || n is Camera3D) return; if (byNode.TryGetValue(n, out var br)) { own = br; path = ""; } string nm = n.Name; if (!byNode.ContainsKey(n)) path += "/" + nm;   /* (every piece by its own name: under a shared one, one seen overlap let all its hidden ones count) */
            if (n is MeshInstance3D { Mesh: not null } mi && mi.Skin == null)
            {
                var c = mi.GlobalTransform * mi.GetAabb().GetCenter(); var r = own ?? (grid.TryGetValue((Mathf.FloorToInt(c.X / 8), Mathf.FloorToInt(c.Z / 8)), out var g) ? g.FirstOrDefault(q => In(q, c, 0) && Mathf.Abs(c.Y - q.Y * K) < 12) : null);
                if (r != null) { if (!of.TryGetValue(r, out var l)) of[r] = l = new(); l.Add((mi, path)); }
            }
            foreach (var ch in n.GetChildren()) Walk(ch, own, path);
        }
        Walk(root, null, "");
        Surf? Get(Mesh m, int s)
        {
            var k = (m.GetInstanceId(), s); if (cache.TryGetValue(k, out var r)) return r; var a = m.SurfaceGetArrays(s); r = null;
            if (a.Count > 0 && a[(int)Mesh.ArrayType.Vertex].AsVector3Array() is { Length: > 2 } v && a[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.Nil)
            { var i = a[(int)Mesh.ArrayType.Index].AsInt32Array(); if (i.Length == 0) i = Enumerable.Range(0, v.Length / 3 * 3).ToArray(); var n = a[(int)Mesh.ArrayType.Normal].AsVector3Array(); var t = a[(int)Mesh.ArrayType.TexUV].AsVector2Array(); r = new Surf { V = v, I = i, N = n.Length == v.Length ? n : null, T = t.Length == v.Length ? t : null }; }
            return cache[k] = r;
        }
        int Mat(Material? m)
        {
            ulong id = m?.GetInstanceId() ?? 0; if (matId.TryGetValue(id, out int k)) return k; var b = m as BaseMaterial3D; string nm = b?.AlbedoTexture?.ResourcePath is { Length: > 0 } p ? System.IO.Path.GetFileName(p) : m?.ResourceName is { Length: > 0 } q ? q : b != null ? (b.AlbedoTexture != null ? "tex#" : "col#") + b.AlbedoColor.ToHtml(false) : m?.GetType().Name ?? "-";
            mats.Add((m, nm, b?.AlbedoTexture != null || m is ShaderMaterial, b?.CullMode == BaseMaterial3D.CullModeEnum.Disabled, b != null && b.Transparency != BaseMaterial3D.TransparencyEnum.Disabled)); return matId[id] = mats.Count - 1;
        }
        var seeds = f.GetWaypointGraph(((Node3D)root).GetWorld3D().DirectSpaceState).All.Where(w => w.Room != null).GroupBy(w => w.Room!).ToDictionary(g => g.Key, g => g.Select(w => w.G3).ToList());
        var jobs = new List<Job>(); var seen = new HashSet<string>(); long total = 0;
        foreach (var r in f.RoomNodes.Keys.OrderBy(q => q.Index))
        {
            if (!r.Template.Name.Contains(only, StringComparison.OrdinalIgnoreCase) || !seen.Add(r.Template.Name) || !of.ContainsKey(r) || kind++ % parts != part) continue; var job = new Job { R = r }; jobs.Add(job); var inv = f.RoomNodes[r].GlobalTransform.AffineInverse();
            if (seeds.TryGetValue(r, out var sd)) job.Seeds.AddRange(sd.Select(p => inv * (p + Vector3.Up))); if (job.Seeds.Count == 0) job.Seeds.Add(new Vector3(0, 1, 0)); var ra = inv * new Vector3(r.MinX * K, 0, -r.MaxZ * K); var rb = inv * new Vector3(r.MaxX * K, 0, -r.MinZ * K); job.Lo = ra.Min(rb) + new Vector3(0.1f, -40, 0.1f); job.Hi = ra.Max(rb) + new Vector3(-0.1f, 40, -0.1f);
            foreach (var q in r.Adjacent.Where(q => q != null).Append(r).Distinct()) if (of.TryGetValue(q!, out var list)) foreach (var (mi, path) in list)
            {
                if (!GodotObject.IsInstanceValid(mi)) continue; if (q != r) { var bb = mi.GlobalTransform * mi.GetAabb(); if (bb.End.X < r.MinX * K - 0.3f || bb.Position.X > r.MaxX * K + 0.3f || bb.End.Z < -r.MaxZ * K - 0.3f || bb.Position.Z > -r.MinZ * K + 0.3f) continue; }
                var g = mi.GlobalTransform; var xf = inv * g; float det = Mathf.Sign(xf.Basis.Determinant()); owners.Add((q != r ? "NEXT(" + q!.Template.Name + ")" : "") + path); int own = owners.Count - 1;
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                {
                    if (Get(mi.Mesh, s) is not { } sf) continue; int mt = Mat(mi.GetActiveMaterial(s));
                    for (int i = 0; i + 2 < sf.I.Length; i += 3)
                    {
                        int a = sf.I[i], b = sf.I[i + 1], c = sf.I[i + 2]; var t = new Tri { A = xf * sf.V[a], B = xf * sf.V[b], C = xf * sf.V[c], Owner = own, Mat = mt };
                        if (q != r) { var w = g * ((sf.V[a] + sf.V[b] + sf.V[c]) / 3); if (!In(r, w, 4)) continue; }
                        var n = (t.C - t.A).Cross(t.B - t.A) * det; if (n.LengthSquared() < 1e-12f) continue; n = n.Normalized(); t.Both = mats[mt].both; t.Air = n;
                        if (t.Both && sf.N != null && (xf.Basis.Inverse().Transposed() * sf.N[a]) is var an && an.Dot(n) < 0) t.Air = -n;   // (seen from both sides: its light says which way it looks)
                        if (n.X < -1e-3f || Mathf.Abs(n.X) <= 1e-3f && (n.Y < -1e-3f || Mathf.Abs(n.Y) <= 1e-3f && n.Z < 0)) n = -n; t.N = n; t.D = n.Dot((t.A + t.B + t.C) / 3);
                        if (sf.T != null) { t.Ta = sf.T[a]; t.Tb = sf.T[b]; t.Tc = sf.T[c]; } job.T.Add(t);
                    }
                }
            }
            total += job.T.Count;
        }
        GD.Print($"zfightall: {jobs.Count} kinds of room, {total} triangles"); var outp = new string[jobs.Count]; var sums = new float[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, j => { var w = System.Diagnostics.Stopwatch.StartNew(); (outp[j], sums[j]) = One(jobs[j], owners, mats, Tol); if (outp[j] != "") GD.Print(outp[j]); if (w.ElapsedMilliseconds > 8000) GD.Print($"zfightall: {jobs[j].R.Template.Name} took {w.ElapsedMilliseconds / 1000} s, {jobs[j].T.Count} triangles"); });
        GD.Print($"zfightall: done, {sums.Count(s => s > 0)} of {jobs.Count} with something"); root.GetTree().Quit();
    }

    static readonly bool Ways = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--zfways") >= 0;
    static string CmdArg() => Array.Find(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--zfightall=")) is { } s ? s[12..] : "";

    static (string, float) One(Job job, List<string> owners, List<(Material? m, string name, bool tex, bool both, bool clear)> mats, float tol)
    {
        var ts = job.T.ToArray(); var buckets = new Dictionary<(int, int, int, int), List<int>>();
        for (int i = 0; i < ts.Length; i++)
        {
            ref var t = ref ts[i]; int qx = Mathf.RoundToInt(t.N.X * 50), qy = Mathf.RoundToInt(t.N.Y * 50), qz = Mathf.RoundToInt(t.N.Z * 50); var (u, v) = Axes(new Vector3(qx, qy, qz));
            float a = t.A.Dot(u), b = t.B.Dot(u), c = t.C.Dot(u); t.U0 = Mathf.Min(a, Mathf.Min(b, c)); t.U1 = Mathf.Max(a, Mathf.Max(b, c)); a = t.A.Dot(v); b = t.B.Dot(v); c = t.C.Dot(v); t.V0 = Mathf.Min(a, Mathf.Min(b, c)); t.V1 = Mathf.Max(a, Mathf.Max(b, c));
            var k = (qx, qy, qz, Mathf.FloorToInt(t.D / tol)); if (!buckets.TryGetValue(k, out var l)) buckets[k] = l = new(); l.Add(i);
        }
        // what's near a point, for the rays
        var near = new Dictionary<(int, int, int), List<int>>(); const float Cell = 0.5f; bool gridDone = false;
        void Grid()
        {
            gridDone = true; for (int i = 0; i < ts.Length; i++)
            {
                var t = ts[i]; var lo = t.A.Min(t.B).Min(t.C) / Cell; var hi = t.A.Max(t.B).Max(t.C) / Cell; int x0 = Mathf.FloorToInt(lo.X), x1 = Mathf.FloorToInt(hi.X), y0 = Mathf.FloorToInt(lo.Y), y1 = Mathf.FloorToInt(hi.Y), z0 = Mathf.FloorToInt(lo.Z), z1 = Mathf.FloorToInt(hi.Z); if ((long)(x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1) > 60000) continue;
                for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) for (int z = z0; z <= z1; z++) { if (!near.TryGetValue((x, y, z), out var l)) near[(x, y, z)] = l = new(); l.Add(i); }
            }
        }
        // the air people walk and look about in: 10 cm cells, filled from the waypoints
        const float Vx = 0.1f; var glo = job.Hi; var ghi = job.Lo; foreach (var t in ts) { glo = glo.Min(t.A).Min(t.B).Min(t.C); ghi = ghi.Max(t.A).Max(t.B).Max(t.C); } glo = glo.Max(job.Lo); ghi = ghi.Min(job.Hi); int nx = Mathf.Max(1, Mathf.CeilToInt((ghi.X - glo.X) / Vx)), ny = Mathf.Max(1, Mathf.CeilToInt((ghi.Y - glo.Y) / Vx)), nz = Mathf.Max(1, Mathf.CeilToInt((ghi.Z - glo.Z) / Vx)); byte[]? vox = null;
        int Ix(Vector3 p) { var q = (p - glo) / Vx; int x = Mathf.FloorToInt(q.X), y = Mathf.FloorToInt(q.Y), z = Mathf.FloorToInt(q.Z); return x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz ? -1 : (y * nz + z) * nx + x; }
        void Fill()
        {
            vox = new byte[(long)nx * ny * nz]; foreach (var t in ts)
            {
                var a = (t.A.Min(t.B).Min(t.C) - glo) / Vx; var b = (t.A.Max(t.B).Max(t.C) - glo) / Vx; float reach = (Mathf.Abs(t.N.X) + Mathf.Abs(t.N.Y) + Mathf.Abs(t.N.Z)) * Vx / 2 + 1e-4f; var e0 = (t.B - t.A).Cross(t.N).Normalized(); var e1 = (t.C - t.B).Cross(t.N).Normalized(); var e2 = (t.A - t.C).Cross(t.N).Normalized(); if (e0.Dot(t.C - t.A) > 0) { e0 = -e0; e1 = -e1; e2 = -e2; }
                for (int y = Mathf.Max(0, Mathf.FloorToInt(a.Y)); y <= Mathf.Min(ny - 1, Mathf.FloorToInt(b.Y)); y++) for (int z = Mathf.Max(0, Mathf.FloorToInt(a.Z)); z <= Mathf.Min(nz - 1, Mathf.FloorToInt(b.Z)); z++) for (int x = Mathf.Max(0, Mathf.FloorToInt(a.X)); x <= Mathf.Min(nx - 1, Mathf.FloorToInt(b.X)); x++)
                { var m = glo + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * Vx; if (Mathf.Abs(t.N.Dot(m) - t.D) > reach || e0.Dot(m - t.A) > 0.087f || e1.Dot(m - t.B) > 0.087f || e2.Dot(m - t.C) > 0.087f) continue; vox[(y * nz + z) * nx + x] = 1; }
            }
            var q = new Queue<int>(); foreach (var s0 in job.Seeds) for (float up = -0.4f; up < 0.9f; up += 0.2f) { int k = Ix(s0 + Vector3.Up * up); if (k >= 0 && vox[k] == 0) { vox[k] = 2; q.Enqueue(k); } }
            while (q.Count > 0) { int k = q.Dequeue(), x = k % nx, z = k / nx % nz, y = k / nx / nz; void G(int k2) { if (vox[k2] == 0) { vox[k2] = 2; q.Enqueue(k2); } } if (x > 0) G(k - 1); if (x < nx - 1) G(k + 1); if (z > 0) G(k - nx); if (z < nz - 1) G(k + nx); if (y > 0) G(k - nx * nz); if (y < ny - 1) G(k + nx * nz); }
        }
        // out in the open on that side: a clear line from it to that air
        bool Open(Vector3 at, Vector3 side)
        {
            if (side.Y < -0.95f) foreach (var s in job.Seeds) if (Mathf.Abs(at.Y - (s.Y - 1)) < 0.05f && new Vector2(s.X - at.X, s.Z - at.Z).Length() < 8) return false;   // standing on the floor: its underside
            int clear = 0; if (!gridDone) { Grid(); Fill(); } var (u, v) = Axes(side); var o = at + side * 0.001f;
            for (int k = 0; k < 13; k++)
            {
                var d = k == 0 ? side : (side * (k < 7 ? 1f : 0.35f) + (u * Mathf.Cos(k * 1.047f + 0.3f) + v * Mathf.Sin(k * 1.047f + 0.3f)) * 0.8f).Normalized(); float best = 1.2f; var cell = (int.MinValue, 0, 0);
                for (float s = 0; s < 1.2f && s < best + Cell; s += 0.1f) { var p = (o + d * s) / Cell; var c = (Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y), Mathf.FloorToInt(p.Z)); if (c == cell) continue; cell = c; if (near.TryGetValue(c, out var l)) foreach (int i in l) if (Hit(o, d, ts[i], out float h) && h < best) best = h; }
                for (float s = 0.02f; s < best - 0.005f; s += 0.05f) { int c = Ix(o + d * s); if (c >= 0 && vox![c] == 2) { if (++clear > 1) return true; break; } }   // (one can slip through where two triangles join)
            }
            return false;
        }
        var got = new Dictionary<(string, string, string), (float area, Vector3 at, float big, float gap, Vector3 n)>();
        var tried = new Dictionary<(string, string, string), int>();
        void Pair(int i, int j)
        {
            ref var t = ref ts[i]; ref var u = ref ts[j]; if (u.V0 >= t.V1 || t.V0 >= u.V1 || Mathf.Abs(t.D - u.D) > tol || t.N.Dot(u.N) < 0.99995f) return;
            bool plus = t.Air.Dot(t.N) > 0 && u.Air.Dot(t.N) > 0, minus = t.Air.Dot(t.N) < 0 && u.Air.Dot(t.N) < 0;   /* (a two-sided piece's other side is inside it) */ if (!plus && !minus) return; if (t.Mat == u.Mat && !mats[t.Mat].tex || mats[t.Mat].clear && mats[u.Mat].clear) return;   // (see-through ones are laid over each other, never tested)
            var (area, at) = Overlap(t, u); if (area < 2e-5f) return; if (t.Mat == u.Mat && Uv(t, at) is var a && Uv(u, at) is var b && new Vector2(Mathf.PosMod(a.X - b.X + 0.5f, 1) - 0.5f, Mathf.PosMod(a.Y - b.Y + 0.5f, 1) - 0.5f).Length() < 0.02f) return;
            string way = !Ways ? "" : $" (faces {(t.Air.Dot(t.N) > 0 ? "+" : "-")}{(t.Both ? "2" : "1")})", way2 = !Ways ? "" : $" (faces {(u.Air.Dot(t.N) > 0 ? "+" : "-")}{(u.Both ? "2" : "1")})"; string na = owners[t.Owner] + "[" + mats[t.Mat].name + (mats[t.Mat].clear ? "~" : "") + "]" + way, nb = owners[u.Owner] + "[" + mats[u.Mat].name + (mats[u.Mat].clear ? "~" : "") + "]" + way2; if (string.CompareOrdinal(na, nb) > 0) (na, nb) = (nb, na);
            float gap = Mathf.Abs(t.D - u.D); var key = (na, nb, $"{Mathf.RoundToInt(t.N.X * 10)},{Mathf.RoundToInt(t.N.Y * 10)},{Mathf.RoundToInt(t.N.Z * 10)} {t.N.Dot(at):0.00}"); tried.TryGetValue(key, out int tr); if (tr >= 0) { if (tr > 60) return; if (!(plus && Open(at, t.N) || minus && Open(at, -t.N))) { tried[key] = tr + 1; return; } tried[key] = -1; } got.TryGetValue(key, out var g); if (g.area == 0) g.gap = 1; got[key] = (g.area + area, area > g.big ? at : g.at, Mathf.Max(g.big, area), Mathf.Min(g.gap, gap), t.N);
        }
        foreach (var (k, l) in buckets) l.Sort((a, b) => ts[a].U0.CompareTo(ts[b].U0));
        foreach (var (k, l) in buckets)
        {
            for (int a = 0; a < l.Count; a++) for (int b = a + 1; b < l.Count && ts[l[b]].U0 < ts[l[a]].U1; b++) Pair(l[a], l[b]);
            if (!buckets.TryGetValue((k.Item1, k.Item2, k.Item3, k.Item4 + 1), out var m)) continue; float wide = m.Max(i => ts[i].U1 - ts[i].U0); int s = 0;
            foreach (int i in l) { while (s < m.Count && ts[m[s]].U0 < ts[i].U0 - wide) s++; for (int b = s; b < m.Count && ts[m[b]].U0 < ts[i].U1; b++) if (ts[m[b]].U1 > ts[i].U0) Pair(i, m[b]); }
        }
        var bad = got.Where(g => g.Value.area > 3e-4f).OrderByDescending(g => g.Value.area).ToList(); if (bad.Count == 0) return ("", 0);
        return ($"zf ROOM {job.R.Template.Name}: {bad.Count} pairs\n" + string.Join("\n", bad.Take(40).Select(g => $"zf   {g.Value.area * 1e4f,7:0} cm2 gap {g.Value.gap * 1000:0.00} mm {g.Key.Item1} <> {g.Key.Item2} at {g.Value.at.ToString("0.00")} n {g.Value.n.ToString("0.0")}")), bad.Sum(g => g.Value.area));
    }

    static (Vector3, Vector3) Axes(Vector3 n) { n = n.Normalized(); var u = n.Cross(Mathf.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(); return (u, n.Cross(u)); }
    static Vector2 Uv(in Tri t, Vector3 p) { var v0 = t.B - t.A; var v1 = t.C - t.A; var v2 = p - t.A; float a = v0.Dot(v0), b = v0.Dot(v1), c = v1.Dot(v1), d = v2.Dot(v0), e = v2.Dot(v1), q = a * c - b * b; float v = (c * d - b * e) / q, w = (a * e - b * d) / q; return t.Ta * (1 - v - w) + t.Tb * v + t.Tc * w; }
    static bool Hit(Vector3 o, Vector3 d, in Tri t, out float s)
    {
        s = 0; var e1 = t.B - t.A; var e2 = t.C - t.A; var p = d.Cross(e2); float det = e1.Dot(p); if (Mathf.Abs(det) < 1e-9f) return false; var q = o - t.A; float u = q.Dot(p) / det; if (u < 0 || u > 1) return false; var r = q.Cross(e1); float v = d.Dot(r) / det; if (v < 0 || u + v > 1) return false; s = e2.Dot(r) / det; return s > 1e-4f;
    }
    static (float, Vector3) Overlap(in Tri t, in Tri u)
    {
        var (e, f) = Axes(t.N); Vector2 P(Vector3 p) => new(p.Dot(e), p.Dot(f)); var poly = new List<Vector2>(8) { P(t.A), P(t.B), P(t.C) }; Vector2 a = P(u.A), b = P(u.B), c = P(u.C); if ((b - a).Cross(c - a) < 0) (b, c) = (c, b);
        for (int k = 0; k < 3 && poly.Count > 0; k++)
        {
            var c0 = k == 0 ? a : k == 1 ? b : c; var c1 = k == 0 ? b : k == 1 ? c : a; var inp = poly; poly = new List<Vector2>(8);
            for (int i = 0; i < inp.Count; i++) { var p = inp[i]; var q = inp[(i + 1) % inp.Count]; float sp = (c1 - c0).Cross(p - c0), sq = (c1 - c0).Cross(q - c0); if (sp >= 0) poly.Add(p); if (sp >= 0 != sq >= 0) poly.Add(p + (q - p) * (sp / (sp - sq))); }
        }
        if (poly.Count < 3) return (0, default); float area = 0; var mid = Vector2.Zero; for (int i = 0; i < poly.Count; i++) { area += poly[i].Cross(poly[(i + 1) % poly.Count]); mid += poly[i]; } mid /= poly.Count; return (Mathf.Abs(area) / 2, e * mid.X + f * mid.Y + t.N * t.D);
    }
}
