using System;
using System.Collections.Generic;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Procedural mesh helpers for annex models: lathes, tapered tubes along paths, noise-displaced
/// blobs, boxes, tori. All in metres. Textures come from game/assets/annex (tools/annex_assets).
/// </summary>
public static class AnnexMesh
{
    static readonly Dictionary<string, StandardMaterial3D> Mats = new();

    public static string AssetPath(string file) => ProjectSettings.GlobalizePath("res://assets/annex/" + file);

    /// <summary>
    /// A material from an annex texture; uvScale repeats it. Opaque annex materials are matte like
    /// CB's props (roughness 1, no specular highlight); rough/metal are only kept for translucent
    /// ones (glass, liquids), where the sheen is what sells them.
    /// </summary>
    public static StandardMaterial3D Tex(string file, float uvScale = 1f, float rough = 0.85f, float metal = 0f, Color? tint = null, bool alpha = false)
    {
        string key = $"{file}|{uvScale}|{rough}|{metal}|{tint}|{alpha}";
        if (Mats.TryGetValue(key, out var m)) return m;
        m = new StandardMaterial3D
        {
            AlbedoTexture = ScpcbD.World.TextureCache.Load(AssetPath(file)),
            AlbedoColor = tint ?? Colors.White,
            Uv1Scale = new Vector3(uvScale, uvScale, 1),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        if (alpha) { m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; m.Roughness = rough; m.Metallic = metal; }
        else MatteShading(m);
        Mats[key] = m;
        return m;
    }

    /// <summary>CB's look: diffuse only (CB props have no shininess), no metallic reflections.</summary>
    public static void MatteShading(BaseMaterial3D m)
    {
        m.Roughness = 1f;
        m.Metallic = 0f;
        m.SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled;
    }

    /// <summary>
    /// Gives a plain-coloured material surface detail: a greyscale grime sheet (paint, plastic) or a
    /// scuffed-metal one, projected in the model's own space so every part gets the same density,
    /// tinted to the colour (brightened by the sheet's mean so the colour stays as specified).
    /// </summary>
    public static void Detail(StandardMaterial3D m, Color c, bool metal, float perMetre = 1.6f)
    {
        m.AlbedoTexture = ScpcbD.World.TextureCache.Load(AssetPath(metal ? "scuffed.png" : "grime.png"));
        float k = metal ? 1.3f : 1.22f;
        m.AlbedoColor = new Color(c.R * k, c.G * k, c.B * k, c.A);
        m.Uv1Triplanar = true;
        m.Uv1Scale = new Vector3(perMetre, perMetre, perMetre);
        m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
    }

    /// <summary>
    /// A plain colour. Opaque ones become matte with grime (metal >= 0.3: scuffed steel) so nothing
    /// looks like clay; translucent ones keep their sheen; emissive ones glow and stay clean.
    /// </summary>
    public static StandardMaterial3D Solid(Color c, float rough = 0.7f, float metal = 0f, float emit = 0f)
    {
        string key = $"solid{c.ToHtml()}|{rough}|{metal}|{emit}";
        if (Mats.TryGetValue(key, out var m)) return m;
        m = new StandardMaterial3D { AlbedoColor = c, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        if (c.A < 1) { m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; m.Roughness = rough; m.Metallic = metal; }
        else
        {
            MatteShading(m);
            if (emit > 0) { m.EmissionEnabled = true; m.Emission = c; m.EmissionEnergyMultiplier = emit; }
            else Detail(m, c, metal >= 0.3f);
        }
        Mats[key] = m;
        return m;
    }

    public static readonly StandardMaterial3D Glass = new()
    {
        AlbedoColor = new Color(0.8f, 0.9f, 0.95f, 0.16f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.03f, Metallic = 0.2f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    public static MeshInstance3D Inst(Mesh mesh, Material mat, Node3D parent, Vector3? pos = null, Vector3? rotDeg = null, Vector3? scale = null)
    {
        var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat };
        if (pos is { } p) mi.Position = p;
        if (rotDeg is { } r) mi.RotationDegrees = r;
        if (scale is { } s) mi.Scale = s;
        parent.AddChild(mi);
        return mi;
    }

    public static MeshInstance3D Box(Node3D parent, Vector3 center, Vector3 size, Material mat, Vector3? rotDeg = null) =>
        Inst(new BoxMesh { Size = size }, mat, parent, center, rotDeg);

    public static MeshInstance3D Cyl(Node3D parent, Vector3 center, float r, float h, Material mat, Vector3? rotDeg = null, int seg = 24, float? rTop = null) =>
        Inst(new CylinderMesh { TopRadius = rTop ?? r, BottomRadius = r, Height = h, RadialSegments = seg }, mat, parent, center, rotDeg);

    public static MeshInstance3D Torus(Node3D parent, Vector3 center, float r, float thick, Material mat, Vector3? rotDeg = null) =>
        Inst(new TorusMesh { InnerRadius = r - thick, OuterRadius = r + thick, Rings = 32, RingSegments = 12 }, mat, parent, center, rotDeg);

    public static MeshInstance3D Ball(Node3D parent, Vector3 center, float r, Material mat, Vector3? scale = null) =>
        Inst(new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 20, Rings = 10 }, mat, parent, center, null, scale);

    /// <summary>Surface of revolution around y from (radius, height) points.</summary>
    public static ArrayMesh Lathe(IList<Vector2> profile, int seg = 28, float uvV = 1f)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int n = profile.Count;
        for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < seg; s++)
            {
                float a0 = s * Mathf.Tau / seg, a1 = (s + 1) * Mathf.Tau / seg;
                Vector3 P(int pi, float a) => new(profile[pi].X * Mathf.Cos(a), profile[pi].Y, profile[pi].X * Mathf.Sin(a));
                Vector2 U(int pi, int si) => new((float)si / seg, (float)pi / (n - 1) * uvV);
                void V(int pi, int si, float a) { st.SetUV(U(pi, si)); st.AddVertex(P(pi, a)); }
                V(i, s, a0); V(i + 1, s, a0); V(i + 1, s + 1, a1);
                V(i, s, a0); V(i + 1, s + 1, a1); V(i, s + 1, a1);
            }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>A tube through path points with a radius function of t (0..1).</summary>
    public static ArrayMesh Tube(IList<Vector3> path, Func<float, float> radius, int sides = 10, float uvLen = 1f)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int n = path.Count;
        var rings = new List<Vector3[]>();
        Vector3 prevSide = Vector3.Right;
        for (int i = 0; i < n; i++)
        {
            var dir = (i < n - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1]).Normalized();
            var side = dir.Cross(Mathf.Abs(dir.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up).Normalized();
            if (side.Dot(prevSide) < 0) side = -side;
            prevSide = side;
            var up = side.Cross(dir).Normalized();
            float r = radius((float)i / (n - 1));
            var ring = new Vector3[sides + 1];
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.Tau / sides;
                ring[s] = path[i] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r;
            }
            rings.Add(ring);
        }
        for (int i = 0; i < n - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                void V(int ri, int si) { st.SetUV(new Vector2((float)si / sides, (float)ri / (n - 1) * uvLen)); st.AddVertex(rings[ri][si]); }
                V(i, s); V(i + 1, s); V(i + 1, s + 1);
                V(i, s); V(i + 1, s + 1); V(i, s + 1);
            }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>A noise-displaced sphere (organic lumps); squash scales y.</summary>
    public static ArrayMesh Blob(float radius, float amp, int seed, int seg = 40, float freq = 1.3f, float squash = 1f)
    {
        var noise = new FastNoiseLite { Seed = seed, Frequency = freq / Mathf.Max(radius, 0.01f) * 0.5f, FractalOctaves = 4 };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int rings = seg / 2;
        var pts = new Vector3[rings + 1, seg + 1];
        for (int i = 0; i <= rings; i++)
            for (int s = 0; s <= seg; s++)
            {
                float th = Mathf.Pi * i / rings, ph = Mathf.Tau * (s % seg) / seg;
                var dir = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                float d = radius * (1 + amp * noise.GetNoise3Dv(dir * radius * 3));
                pts[i, s] = new Vector3(dir.X * d, dir.Y * d * squash, dir.Z * d);
            }
        for (int i = 0; i < rings; i++)
            for (int s = 0; s < seg; s++)
            {
                void V(int a, int b) { st.SetUV(new Vector2((float)b / seg * 3, (float)a / rings * 2)); st.AddVertex(pts[a, b]); }
                V(i, s); V(i + 1, s); V(i + 1, s + 1);
                V(i, s); V(i + 1, s + 1); V(i, s + 1);
            }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>A wandering path from 'from' upward/outward (tendrils, cables).</summary>
    public static List<Vector3> Wander(Vector3 from, Vector3 dir, float len, int steps, float wobble, int seed)
    {
        var r = new Random(seed);
        var pts = new List<Vector3> { from };
        var p = from; var d = dir.Normalized();
        for (int i = 0; i < steps; i++)
        {
            d = (d + new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f) * wobble).Normalized();
            p += d * (len / steps);
            pts.Add(p);
        }
        return pts;
    }

    /// <summary>Box mesh plus a convex/trimesh collider on the map layer.</summary>
    public static void Collide(Node3D model)
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        model.AddChild(body);
        foreach (var n in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            if (mi.Mesh == null || mi.MaterialOverride == Glass) continue;
            var shape = mi.Mesh.CreateTrimeshShape();
            var t = Transform3D.Identity;
            for (Node? c = mi; c != null && c != model; c = c.GetParent()) if (c is Node3D n3) t = n3.Transform * t;
            body.AddChild(new CollisionShape3D { Shape = shape, Transform = t });
        }
    }
}
