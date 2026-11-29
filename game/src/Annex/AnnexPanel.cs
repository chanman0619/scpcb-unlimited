using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// Boxes dressed with CB's own texture art, so annex equipment matches CB's props: sides tile a
/// texture at a real-world size, and any face can instead show a region of a CB texture atlas
/// (control panels, vents, pipe caps). Matte like CB's props.
/// </summary>
public static class AnnexPanel
{
    static readonly System.Collections.Generic.Dictionary<string, StandardMaterial3D> Mats = new();

    /// <summary>A CB texture (under GFX\map\ unless it has a folder) as a matte material.</summary>
    public static StandardMaterial3D Cb(string tex, Color? tint = null)
    {
        string key = tex + (tint?.ToHtml() ?? "");
        if (Mats.TryGetValue(key, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve(tex.Contains('\\') ? tex : "GFX\\map\\" + tex)),
            AlbedoColor = tint ?? Colors.White,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        AnnexMesh.MatteShading(m);
        Mats[key] = m;
        return m;
    }

    /// <summary>One face's look: a material and either a tile size in metres or an atlas region (UV 0..1).</summary>
    public readonly record struct Face(Material Mat, float Tile = 1f, Rect2? Region = null);

    /// <summary>
    /// A box (centre, size) facing -z. faces: -z (front), +z (back), -x, +x, +y (top), -y (bottom);
    /// null entries use 'all'. Built as one mesh with a surface per distinct face look.
    /// </summary>
    public static MeshInstance3D Box(Node3D parent, Vector3 center, Vector3 size, Face all, Face? front = null, Face? back = null,
        Face? left = null, Face? right = null, Face? top = null, Face? bottom = null, Vector3? rotDeg = null)
    {
        var h = size / 2;
        // corners of each face as seen from outside: bottom-left, bottom-right, top-right, top-left
        (Vector3 a, Vector3 b, Vector3 c, Vector3 d, Face f)[] faces =
        {
            (new(h.X, -h.Y, -h.Z), new(-h.X, -h.Y, -h.Z), new(-h.X, h.Y, -h.Z), new(h.X, h.Y, -h.Z), front ?? all),
            (new(-h.X, -h.Y, h.Z), new(h.X, -h.Y, h.Z), new(h.X, h.Y, h.Z), new(-h.X, h.Y, h.Z), back ?? all),
            (new(-h.X, -h.Y, -h.Z), new(-h.X, -h.Y, h.Z), new(-h.X, h.Y, h.Z), new(-h.X, h.Y, -h.Z), left ?? all),
            (new(h.X, -h.Y, h.Z), new(h.X, -h.Y, -h.Z), new(h.X, h.Y, -h.Z), new(h.X, h.Y, h.Z), right ?? all),
            (new(-h.X, h.Y, h.Z), new(h.X, h.Y, h.Z), new(h.X, h.Y, -h.Z), new(-h.X, h.Y, -h.Z), top ?? all),
            (new(-h.X, -h.Y, -h.Z), new(h.X, -h.Y, -h.Z), new(h.X, -h.Y, h.Z), new(-h.X, -h.Y, h.Z), bottom ?? all),
        };
        var mesh = new ArrayMesh();
        var groups = new System.Collections.Generic.Dictionary<Face, SurfaceTool>();
        foreach (var (a, b, c, d, f) in faces)
        {
            if (!groups.TryGetValue(f, out var st)) { st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); groups[f] = st; }
            float w = (b - a).Length(), ht = (d - a).Length();
            Vector2 Uv(float u, float v) => f.Region is { } r
                ? new Vector2(r.Position.X + u * r.Size.X, r.Position.Y + (1 - v) * r.Size.Y)
                : new Vector2(u * w / f.Tile, (1 - v) * ht / f.Tile);
            var n = (b - a).Cross(d - a).Normalized();
            void V(Vector3 p, Vector2 uv) { st.SetNormal(n); st.SetUV(uv); st.AddVertex(p); }
            // Godot front faces wind clockwise seen from the front
            V(a, Uv(0, 0)); V(c, Uv(1, 1)); V(b, Uv(1, 0));
            V(a, Uv(0, 0)); V(d, Uv(0, 1)); V(c, Uv(1, 1));
        }
        foreach (var (f, st) in groups)
        {
            st.Commit(mesh);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, f.Mat);
        }
        var mi = new MeshInstance3D { Mesh = mesh, Position = center };
        if (rotDeg is { } rd) mi.RotationDegrees = rd;
        parent.AddChild(mi);
        return mi;
    }

    /// <summary>A cylinder along y with a CB texture wrapped round it (tile = metres per repeat round and along) and capped.</summary>
    public static MeshInstance3D Pipe(Node3D parent, Vector3 center, float r, float len, Material side, Material? cap = null, Vector3? rotDeg = null, int seg = 20, float tile = 1f)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float circ = Mathf.Tau * r;
        for (int s = 0; s < seg; s++)
        {
            float a0 = s * Mathf.Tau / seg, a1 = (s + 1) * Mathf.Tau / seg;
            Vector3 P(float a, float y) => new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            Vector3 N(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
            float u0 = s * circ / seg / tile, u1 = (s + 1) * circ / seg / tile, vb = 0, vt = len / tile;
            void V(float a, float y, float u, float v) { st.SetNormal(N(a)); st.SetUV(new Vector2(u, v)); st.AddVertex(P(a, y)); }
            V(a0, -len / 2, u0, vb); V(a1, -len / 2, u1, vb); V(a1, len / 2, u1, vt);
            V(a0, -len / 2, u0, vb); V(a1, len / 2, u1, vt); V(a0, len / 2, u0, vt);
        }
        var mesh = st.Commit();
        mesh.SurfaceSetMaterial(0, side);
        if (cap != null)
        {
            var ct = new SurfaceTool();
            ct.Begin(Mesh.PrimitiveType.Triangles);
            foreach (int sgn in new[] { -1, 1 })
                for (int s = 0; s < seg; s++)
                {
                    float a0 = s * Mathf.Tau / seg, a1 = (s + 1) * Mathf.Tau / seg;
                    var n = new Vector3(0, sgn, 0);
                    void V(Vector3 p) { ct.SetNormal(n); ct.SetUV(new Vector2(0.5f + p.X / r * 0.5f, 0.5f + p.Z / r * 0.5f)); ct.AddVertex(p); }
                    var c0 = new Vector3(0, sgn * len / 2, 0);
                    var p0 = new Vector3(Mathf.Cos(a0) * r, sgn * len / 2, Mathf.Sin(a0) * r);
                    var p1 = new Vector3(Mathf.Cos(a1) * r, sgn * len / 2, Mathf.Sin(a1) * r);
                    if (sgn > 0) { V(c0); V(p0); V(p1); } else { V(c0); V(p1); V(p0); }
                }
            ct.Commit(mesh);
            mesh.SurfaceSetMaterial(1, cap);
        }
        var mi = new MeshInstance3D { Mesh = mesh, Position = center };
        if (rotDeg is { } rd) mi.RotationDegrees = rd;
        parent.AddChild(mi);
        return mi;
    }
}
