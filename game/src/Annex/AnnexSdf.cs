using System;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>
/// Sculpted models from signed distance functions (user 2026-12-16: SCP-077's skull built from balls looked cartoonish).
/// Shapes are combined with smooth unions and carved with smooth subtractions, then meshed with naive surface nets:
/// one vertex per surface-crossing cell at the average of its edge crossings, a quad for every sign-changing grid
/// edge. Normals come from the SDF gradient; an optional colour function paints vertex colours (cavities, stains).
/// </summary>
public static class AnnexSdf
{
    public static float SMin(float a, float b, float k)
    {
        if (k <= 0) return Mathf.Min(a, b);
        float h = Mathf.Clamp(0.5f + 0.5f * (b - a) / k, 0, 1);
        return Mathf.Lerp(b, a, h) - k * h * (1 - h);
    }
    /// <summary>Smoothly carves b out of a.</summary>
    public static float Carve(float a, float b, float k) => -SMin(-a, b, k);

    public static float Ellipsoid(Vector3 p, Vector3 c, Vector3 r)
    {
        var q = p - c;
        float k0 = new Vector3(q.X / r.X, q.Y / r.Y, q.Z / r.Z).Length();
        float k1 = new Vector3(q.X / (r.X * r.X), q.Y / (r.Y * r.Y), q.Z / (r.Z * r.Z)).Length();
        return k1 < 1e-9f ? -Mathf.Min(r.X, Mathf.Min(r.Y, r.Z)) : k0 * (k0 - 1) / k1;
    }

    public static float Capsule(Vector3 p, Vector3 a, Vector3 b, float r)
    {
        var pa = p - a; var ba = b - a;
        float h = Mathf.Clamp(pa.Dot(ba) / ba.Dot(ba), 0, 1);
        return (pa - ba * h).Length() - r;
    }

    public static float Box(Vector3 p, Vector3 c, Vector3 half, float round)
    {
        var q = (p - c).Abs() - half;
        return new Vector3(Mathf.Max(q.X, 0), Mathf.Max(q.Y, 0), Mathf.Max(q.Z, 0)).Length() + Mathf.Min(Mathf.Max(q.X, Mathf.Max(q.Y, q.Z)), 0) - round;
    }

    /// <summary>A meshed surface as plain arrays: computed on any thread (Compute), turned into a mesh on the main thread (Build).</summary>
    public sealed class Data
    {
        public Vector3[] Verts = Array.Empty<Vector3>(), Normals = Array.Empty<Vector3>();
        public Color[]? Colors;
        public Vector2[] Uvs = Array.Empty<Vector2>();
        public int[] Indices = Array.Empty<int>();
    }

    /// <summary>Meshes the zero surface of 'sdf' inside 'box' with cells of 'cell' metres.</summary>
    public static ArrayMesh Mesh(Func<Vector3, float> sdf, Func<Vector3, Color>? color, Aabb box, float cell, float uvScale = 8f)
        => Build(Compute(sdf, color, box, cell, uvScale));

    public static ArrayMesh Build(Data d)
    {
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Godot.Mesh.ArrayType.Max);
        arr[(int)Godot.Mesh.ArrayType.Vertex] = d.Verts;
        arr[(int)Godot.Mesh.ArrayType.Normal] = d.Normals;
        if (d.Colors != null) arr[(int)Godot.Mesh.ArrayType.Color] = d.Colors;
        arr[(int)Godot.Mesh.ArrayType.TexUV] = d.Uvs;
        arr[(int)Godot.Mesh.ArrayType.Index] = d.Indices;
        var m = new ArrayMesh();
        m.AddArrays(Godot.Mesh.PrimitiveType.Triangles, arr);
        return m;
    }

    /// <summary>The meshing itself, pure C# (no engine calls but what 'sdf' and 'color' make): safe off the main thread.</summary>
    public static Data Compute(Func<Vector3, float> sdf, Func<Vector3, Color>? color, Aabb box, float cell, float uvScale = 8f, int coarse = 0)
    {
        int nx = Mathf.CeilToInt(box.Size.X / cell), ny = Mathf.CeilToInt(box.Size.Y / cell), nz = Mathf.CeilToInt(box.Size.Z / cell);
        var o = box.Position;
        var v = new float[nx + 1, ny + 1, nz + 1];
        // the field is sampled in parallel ('sdf' must be pure); the slabs are independent
        // (coarse: blocks of that many cells a side with the surface nowhere near are filled with what their middle says)
        if (coarse > 0) System.Threading.Tasks.Parallel.For(0, nx / coarse + 1, bi =>
        {
            float far = coarse * cell * 0.87f * 1.7f;
            for (int bj = 0; bj <= ny; bj += coarse) for (int bk = 0; bk <= nz; bk += coarse)
            {
                int i0 = bi * coarse; float mid = sdf(o + (new Vector3(i0, bj, bk) + Vector3.One * (coarse - 1) * 0.5f) * cell); bool skip = Mathf.Abs(mid) > far;
                for (int i = i0; i < Mathf.Min(i0 + coarse, nx + 1); i++) for (int j = bj; j < Mathf.Min(bj + coarse, ny + 1); j++) for (int k = bk; k < Mathf.Min(bk + coarse, nz + 1); k++) v[i, j, k] = skip ? mid : sdf(o + new Vector3(i, j, k) * cell);
            }
        });
        else System.Threading.Tasks.Parallel.For(0, nx + 1, i =>
        {
            for (int j = 0; j <= ny; j++) for (int k = 0; k <= nz; k++)
                v[i, j, k] = sdf(o + new Vector3(i, j, k) * cell);
        });
        var idx = new int[nx, ny, nz];
        var verts = new System.Collections.Generic.List<Vector3>();
        Span<int> ce = stackalloc int[24] { 0,1, 2,3, 4,5, 6,7, 0,2, 1,3, 4,6, 5,7, 0,4, 1,5, 2,6, 3,7 };
        Span<float> cv = stackalloc float[8];
        Span<Vector3> cp = stackalloc Vector3[8];
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) for (int k = 0; k < nz; k++)
        {
            int inside = 0;
            for (int c = 0; c < 8; c++)
            {
                int di = c & 1, dj = (c >> 1) & 1, dk = (c >> 2) & 1;
                cv[c] = v[i + di, j + dj, k + dk];
                cp[c] = new Vector3(i + di, j + dj, k + dk);
                if (cv[c] < 0) inside++;
            }
            if (inside == 0 || inside == 8) { idx[i, j, k] = -1; continue; }
            var sum = Vector3.Zero; int n = 0;
            for (int e = 0; e < 12; e++)
            {
                float a = cv[ce[e * 2]], b = cv[ce[e * 2 + 1]];
                if ((a < 0) == (b < 0)) continue;
                float t = a / (a - b);
                sum += cp[ce[e * 2]].Lerp(cp[ce[e * 2 + 1]], t); n++;
            }
            idx[i, j, k] = verts.Count;
            verts.Add(o + sum / n * cell);
        }
        Vector3 Grad(Vector3 p)
        {
            float h = cell * 0.5f;
            return new Vector3(sdf(p + new Vector3(h, 0, 0)) - sdf(p - new Vector3(h, 0, 0)), sdf(p + new Vector3(0, h, 0)) - sdf(p - new Vector3(0, h, 0)), sdf(p + new Vector3(0, 0, h)) - sdf(p - new Vector3(0, 0, h))).Normalized();
        }
        var d = new Data { Verts = verts.ToArray(), Normals = new Vector3[verts.Count], Uvs = new Vector2[verts.Count], Colors = color != null ? new Color[verts.Count] : null };
        System.Threading.Tasks.Parallel.For(0, verts.Count, q =>
        {
            var p = verts[q];
            d.Normals[q] = Grad(p);
            d.Uvs[q] = new Vector2(p.X + p.Z, p.Y) * uvScale;
        });
        if (d.Colors != null)   // 'color' may read Godot noise objects: one thread
            for (int q = 0; q < verts.Count; q++) d.Colors[q] = color!(verts[q]);
        var ind = new System.Collections.Generic.List<int>();
        void Quad(int a, int b, int c, int dd)
        {
            if (a < 0 || b < 0 || c < 0 || dd < 0) return;
            void Tri(int x, int y, int z)
            {
                // Godot's front faces wind clockwise seen from outside: the right-handed normal of the triangle points in
                var fn = (verts[y] - verts[x]).Cross(verts[z] - verts[x]);
                var gn = d.Normals[x] + d.Normals[y] + d.Normals[z];
                if (fn.Dot(gn) > 0) { ind.Add(x); ind.Add(z); ind.Add(y); }
                else { ind.Add(x); ind.Add(y); ind.Add(z); }
            }
            Tri(a, b, c); Tri(a, c, dd);
        }
        for (int i = 0; i < nx; i++) for (int j = 1; j < ny; j++) for (int k = 1; k < nz; k++)
            if ((v[i, j, k] < 0) != (v[i + 1, j, k] < 0)) Quad(idx[i, j - 1, k - 1], idx[i, j, k - 1], idx[i, j, k], idx[i, j - 1, k]);
        for (int i = 1; i < nx; i++) for (int j = 0; j < ny; j++) for (int k = 1; k < nz; k++)
            if ((v[i, j, k] < 0) != (v[i, j + 1, k] < 0)) Quad(idx[i - 1, j, k - 1], idx[i, j, k - 1], idx[i, j, k], idx[i - 1, j, k]);
        for (int i = 1; i < nx; i++) for (int j = 1; j < ny; j++) for (int k = 0; k < nz; k++)
            if ((v[i, j, k] < 0) != (v[i, j, k + 1] < 0)) Quad(idx[i - 1, j - 1, k], idx[i, j - 1, k], idx[i, j, k], idx[i - 1, j, k]);
        d.Indices = ind.ToArray();
        return d;
    }
}
