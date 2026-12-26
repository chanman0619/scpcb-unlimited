using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Test hook --annex-zfight: finds coplanar, overlapping faces of different meshes in the annex
/// (the cause of z-fighting) and prints the worst pairs, then quits. Faces of two closed solids
/// whose outward sides point away from each other are contacts (hidden), so they are skipped.
/// </summary>
public partial class Annex
{
    sealed class ZTri
    {
        public Vector3 A, B, C, N; // N canonical (sign-normalised) plane normal
        public float D;
        public int Solid;          // faces of one solid never fight each other
        public int Outward;        // +1/-1: outward side relative to N; 0 = open surface (unknown)
        public int Owner;          // index into owners
        public bool Translucent;
        public int Visible;        // open Kit quads: +1/-1 the lit (room) side relative to N
    }

    void ZFightReport(Node3D? only = null)
    {
        var tris = new List<ZTri>();
        var owners = new List<string>();
        var solidIds = new Dictionary<Node, int>();
        foreach (var n in (only ?? this).FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            if (mi.Mesh == null || !mi.Visible) continue;
            var faces = mi.Mesh.GetFaces();
            if (faces.Length == 0) continue;
            var xf = GlobalTransform.AffineInverse() * mi.GlobalTransform;
            var mat = mi.MaterialOverride ?? mi.Mesh.SurfaceGetMaterial(0);
            bool translucent = mat is BaseMaterial3D bm && bm.Transparency != BaseMaterial3D.TransparencyEnum.Disabled;
            // a Kit.Box is six 2-triangle quads under one holder: treat the holder as the solid
            bool quad = faces.Length == 6;
            Node solidNode = mi;
            Vector3? center = null;
            var par = mi.GetParent() as Node3D;
            if (quad && par != null && par.GetChildren().Count(c => c is MeshInstance3D m2 && m2.Mesh?.GetFaces().Length == 6) == 6)
            {
                solidNode = par;
                center = GlobalTransform.AffineInverse() * par.GlobalPosition;
            }
            else if (!quad && mi.Mesh is not QuadMesh && mi.Mesh is not PlaneMesh)
                center = xf * mi.Mesh.GetAabb().GetCenter();
            Vector3? quadN = null;
            if (center == null && mi.Mesh is ArrayMesh qa && qa.GetSurfaceCount() > 0)
            {
                var arr = qa.SurfaceGetArrays(0);
                if (arr[(int)Mesh.ArrayType.Normal].Obj is Vector3[] ns && ns.Length > 0) quadN = (xf.Basis * ns[0]).Normalized();
            }
            if (!solidIds.TryGetValue(solidNode, out int sid)) { sid = solidIds.Count; solidIds[solidNode] = sid; }
            {
                var bb = xf * mi.Mesh.GetAabb();
                var mod = Modules.Find(m => mi.IsAncestorOf(m.Root) || m.Root.IsAncestorOf(mi));
                string bstr = mod != null ? $"{(mod.Root.GlobalTransform.AffineInverse() * GlobalTransform * bb).Position.ToString("0.00")}+{(mod.Root.GlobalTransform.AffineInverse() * GlobalTransform * bb).Size.ToString("0.00")}" : $"{bb.Position.ToString("0.00")}+{bb.Size.ToString("0.00")}";
                owners.Add(Describe(mi) + " {" + bstr + "}");
            }
            int owner = owners.Count - 1; bool fine = mi.Name.ToString().Contains("Fine");
            for (int i = 0; i + 2 < faces.Length; i += 3)
            {
                Vector3 a = xf * faces[i], b = xf * faces[i + 1], c = xf * faces[i + 2];
                var nn = (b - a).Cross(c - a);
                if (nn.LengthSquared() < 1e-12f) continue;
                nn = nn.Normalized(); var front = -nn;   // (clockwise from outside)
                if (nn.X < -1e-4f || (Mathf.Abs(nn.X) <= 1e-4f && (nn.Y < -1e-4f || (Mathf.Abs(nn.Y) <= 1e-4f && nn.Z < 0)))) nn = -nn;
                int outward = 0, visible = quadN is { } qn ? (qn.Dot(nn) >= 0 ? 1 : -1) : 0;
                if (fine) outward = nn.Dot(front) >= 0 ? 1 : -1;   // AnnexModels17's merged parts: no one middle to judge by
                else if (center is { } cc) outward = nn.Dot((a + b + c) / 3 - cc) >= 0 ? 1 : -1;
                // bottoms of things standing on the floor are never seen
                if (outward != 0 && Mathf.Abs(nn.Y) > 0.99f && (nn * outward).Y < 0 && Mathf.Abs(a.Y) < 0.004f && Mathf.Abs(b.Y) < 0.004f) continue;
                tris.Add(new ZTri { A = a, B = b, C = c, N = nn, D = nn.Dot(a), Solid = sid, Outward = outward, Owner = owner, Translucent = translucent, Visible = visible });
            }
        }
        const float DTol = 0.003f;
        (int, int, int, int) Key(Vector3 n, float d, int dd) => ((int)Mathf.Round(n.X * 60), (int)Mathf.Round(n.Y * 60), (int)Mathf.Round(n.Z * 60), (int)Mathf.Floor(d / DTol) + dd);
        var buckets = new Dictionary<(int, int, int, int), List<int>>();
        for (int i = 0; i < tris.Count; i++)
        {
            var k = Key(tris[i].N, tris[i].D, 0);
            if (!buckets.TryGetValue(k, out var l)) buckets[k] = l = new List<int>();
            l.Add(i);
        }
        var pairs = new Dictionary<(int, int), (float area, Vector3 at, float gap)>();
        var hits = new List<(int i, int j, float area)>();
        var normals = new Dictionary<(int, int), Vector3>();
        var sides = new Dictionary<int, int>(); // open triangle -> bitmask of the outward sides of solids fighting it
        for (int i = 0; i < tris.Count; i++)
        {
            var t = tris[i];
            for (int dd = -1; dd <= 1; dd++)
            {
                if (!buckets.TryGetValue(Key(t.N, t.D, dd), out var l)) continue;
                foreach (int j in l)
                {
                    if (j <= i) continue;
                    var u = tris[j];
                    if (u.Solid == t.Solid || Mathf.Abs(u.D - t.D) > DTol || u.N.Dot(t.N) < 0.9995f) continue;
                    if (t.Outward != 0 && u.Outward != 0 && t.Outward != u.Outward) continue; // touching solids
                    if (t.Outward == 0 && u.Outward != 0) { sides.TryGetValue(i, out int m); sides[i] = m | (u.Outward > 0 ? 1 : 2); }
                    if (u.Outward == 0 && t.Outward != 0) { sides.TryGetValue(j, out int m); sides[j] = m | (t.Outward > 0 ? 1 : 2); }
                    // a solid standing in front of a wall: its back face is against the wall, unseen
                    if (t.Outward != 0 && u.Visible != 0 && t.Outward != u.Visible) continue;
                    if (u.Outward != 0 && t.Visible != 0 && u.Outward != t.Visible) continue;
                    float area = OverlapArea(t, u);
                    if (area < 2e-5f) continue;
                    hits.Add((i, j, area));
                }
            }
        }
        foreach (var (i, j, area) in hits)
        {
            // an open surface sandwiched between solids on both sides is buried inside them
            if ((sides.TryGetValue(i, out int mi) && mi == 3) || (sides.TryGetValue(j, out int mj) && mj == 3)) continue;
            var t = tris[i]; var u = tris[j];
            var key = t.Owner < u.Owner ? (t.Owner, u.Owner) : (u.Owner, t.Owner);
            if (!pairs.TryGetValue(key, out var acc)) acc.gap = 1;
            float gap = Mathf.Abs(t.D - u.D); pairs[key] = (acc.area + area, gap < acc.gap ? (t.A + t.B + t.C) / 3 : acc.at, Mathf.Min(acc.gap, gap));
            normals[key] = t.N;
        }
        GD.Print($"zfight: {tris.Count} triangles, {pairs.Count} fighting pairs");
        foreach (var kv in pairs.OrderByDescending(p => p.Value.area).Take(1500))
        {
            var g = ToGlobal(kv.Value.at);
            var mod = Modules.Find(m => { var l = m.Root.ToLocal(g); return l.X > -m.Width / 2 - 0.5f && l.X < m.Width / 2 + 0.5f && l.Z > -0.5f && l.Z < m.Depth + 0.5f; });
            string loc = mod != null ? $"{mod.Number} local {mod.Root.ToLocal(g).ToString("0.00")}" : $"annex {kv.Value.at.ToString("0.00")}";
            var nl = mod != null ? (mod.Root.GlobalBasis.Inverse() * normals[kv.Key]) : normals[kv.Key];
            GD.Print($"zfight {kv.Value.area * 1e4f,8:0.0} cm2  {owners[kv.Key.Item1]}  <>  {owners[kv.Key.Item2]}  at {loc} n {nl.ToString("0.0")} gap {kv.Value.gap * 1000:0.00} mm");
        }
        GetTree().Quit();
    }

    string Describe(Node n)
    {
        var parts = new List<string>();
        for (Node? c = n; c != null && c != this; c = c.GetParent())
        {
            var m = Modules.Find(x => x.Root == c);
            if (m != null) { parts.Add("SCP-" + m.Number); break; }
            string nm = c.Name;
            if (!nm.StartsWith("@") && !nm.StartsWith("MeshInstance3D") && !nm.StartsWith("Node3D")) parts.Add(nm);
        }
        parts.Reverse();
        var mi = (MeshInstance3D)n;
        string kind = mi.Mesh switch { BoxMesh bx => $"box{bx.Size.ToString("0.00")}", CylinderMesh => "cyl", SphereMesh => "sphere", QuadMesh => "quadmesh", ArrayMesh am => $"mesh{am.GetFaces().Length / 3}", _ => mi.Mesh.GetType().Name };
        string mat = (mi.MaterialOverride as BaseMaterial3D)?.AlbedoTexture?.ResourcePath is { Length: > 0 } p ? System.IO.Path.GetFileName(p) : "";
        return $"{string.Join("/", parts)}:{kind}{(mat != "" ? "[" + mat + "]" : "")}";
    }

    static float OverlapArea(ZTri t, ZTri u)
    {
        var n = t.N;
        var ax = Mathf.Abs(n.X) > 0.9f ? Vector3.Up : Vector3.Right;
        var e1 = n.Cross(ax).Normalized(); var e2 = n.Cross(e1);
        Vector2 P(Vector3 p) => new(p.Dot(e1), p.Dot(e2));
        var poly = new List<Vector2> { P(t.A), P(t.B), P(t.C) };
        var clip = new[] { P(u.A), P(u.B), P(u.C) };
        if (Cross2(clip[1] - clip[0], clip[2] - clip[0]) < 0) (clip[1], clip[2]) = (clip[2], clip[1]);
        for (int e = 0; e < 3 && poly.Count > 0; e++)
        {
            Vector2 c0 = clip[e], c1 = clip[(e + 1) % 3];
            var input = poly; poly = new List<Vector2>();
            for (int i = 0; i < input.Count; i++)
            {
                var p = input[i]; var q = input[(i + 1) % input.Count];
                float sp = Cross2(c1 - c0, p - c0), sq = Cross2(c1 - c0, q - c0);
                if (sp >= 0) poly.Add(p);
                if ((sp >= 0) != (sq >= 0)) poly.Add(p + (q - p) * (sp / (sp - sq)));
            }
        }
        float area = 0;
        for (int i = 0; i < poly.Count; i++) area += Cross2(poly[i], poly[(i + 1) % poly.Count]);
        return Mathf.Abs(area) / 2;
    }

    static float Cross2(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
}
