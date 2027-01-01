using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>
/// Procedural mesh helpers for annex models: lathes, tapered tubes along paths, noise-displaced
/// blobs, boxes, tori. All in metres. Textures come from game/assets/annex (tools/annex_assets).
/// </summary>
public static class AnnexMesh
{
    static readonly Dictionary<string, StandardMaterial3D> Mats = new();

    public static string AssetPath(string file) => ScpcbD.Core.GamePaths.Res("res://assets/annex/" + file);

    /// <summary>
    /// A material from an annex texture; uvScale repeats it. Opaque annex materials are matte like
    /// CB's props (roughness 1, no specular highlight); rough/metal are only kept for translucent
    /// ones (glass, liquids), where the sheen is what sells them.
    /// </summary>
    public static StandardMaterial3D Tex(string file, float uvScale = 1f, float rough = 0.85f, float metal = 0f, Color? tint = null, bool alpha = false)
    {
        string key = $"{file}|{uvScale}|{rough}|{metal}|{tint}|{alpha}";
        if (Mats.TryGetValue(key, out var m) && !ModelStore.Anew) return m;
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
        if (ModelStore.Anew) return m; Mats[key] = m; ModelStore.Known(m, new(0, file, uvScale, rough, metal, tint, alpha));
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
        if (Mats.TryGetValue(key, out var m) && !ModelStore.Anew) return m;
        m = new StandardMaterial3D { AlbedoColor = c, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        if (c.A < 1) { m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; m.Roughness = rough; m.Metallic = metal; }
        else
        {
            MatteShading(m);
            if (emit > 0) { m.EmissionEnabled = true; m.Emission = c; m.EmissionEnergyMultiplier = emit; }
            else Detail(m, c, metal >= 0.3f);
        }
        if (ModelStore.Anew) return m; Mats[key] = m; ModelStore.Known(m, new(1, "", rough, metal, emit, c, false));
        return m;
    }

    public static readonly StandardMaterial3D Glass = new()
    {
        AlbedoColor = new Color(0.8f, 0.9f, 0.95f, 0.16f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.03f, Metallic = 0.2f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    /// <summary>The plain shapes by their measures: each was a mesh of its own on the graphics card, ~39,000 a facility of ~7,000 kinds
    /// (memory 2026-12-28). Never change one after it's been given to a model: every other one like it would change too.</summary>
    static readonly Dictionary<object, Mesh> Plain = new();
    /// <summary>Only while a map is being built: things that reshape themselves in play (hoses, tendrils) would fill the lists for ever.</summary>
    internal static bool Loading;
    static readonly bool NoShare = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--no-meshshare") >= 0;
    public static Mesh Shared(Mesh m)
    {
        if (Scratch || NoShare || !Loading || m is not PrimitiveMesh { Material: null, FlipFaces: false, AddUV2: false } p) return m;   // (scratch parts are thinned after they're made)
        object? key = p switch
        {
            BoxMesh b => (b.Size, b.SubdivideWidth, b.SubdivideHeight, b.SubdivideDepth),
            CylinderMesh c => (c.TopRadius, c.BottomRadius, c.Height, c.RadialSegments, c.Rings, c.CapTop, c.CapBottom),
            SphereMesh s => (s.Radius, s.Height, s.RadialSegments, s.Rings, s.IsHemisphere),
            TorusMesh t => (t.InnerRadius, t.OuterRadius, t.Rings, t.RingSegments, "torus"),
            _ => null,
        };
        if (key == null) return m;
        if (Plain.TryGetValue(key, out var had) && GodotObject.IsInstanceValid(had)) return had;
        return Plain[key] = m;
    }

    /// <summary>Meshes from arrays by what's in them: the same chair built six times is one mesh.</summary>
    static readonly Dictionary<(ulong, ulong, int), ArrayMesh> ByContent = new();
    static ulong Mixed(ReadOnlySpan<byte> d, ulong h)
    {
        var w = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(d);
        foreach (uint x in w) { h = (h ^ x) * 0xff51afd7ed558ccdUL; h ^= h >> 32; }
        return h;
    }
    static ArrayMesh FromArrays(Godot.Collections.Array arr)
    {
        (ulong, ulong, int) key = default;
        if (!NoShare && Loading)
        {
            ulong a = 1469598103934665603UL, b = 0x9E3779B97F4A7C15UL; int n = 0;
            void Mix(ReadOnlySpan<byte> d) { a = Mixed(d, a); b = Mixed(d, b); n += d.Length; }
            for (int i = 0; i < arr.Count; i++)
            {
                var v = arr[i]; a = (a ^ (ulong)i) * 1099511628211UL;
                switch (v.VariantType)
                {
                    case Variant.Type.Nil: break;
                    case Variant.Type.PackedVector3Array: Mix(System.Runtime.InteropServices.MemoryMarshal.AsBytes<Vector3>(v.AsVector3Array())); break;
                    case Variant.Type.PackedVector2Array: Mix(System.Runtime.InteropServices.MemoryMarshal.AsBytes<Vector2>(v.AsVector2Array())); break;
                    case Variant.Type.PackedColorArray: Mix(System.Runtime.InteropServices.MemoryMarshal.AsBytes<Color>(v.AsColorArray())); break;
                    case Variant.Type.PackedFloat32Array: Mix(System.Runtime.InteropServices.MemoryMarshal.AsBytes<float>(v.AsFloat32Array())); break;
                    case Variant.Type.PackedInt32Array: Mix(System.Runtime.InteropServices.MemoryMarshal.AsBytes<int>(v.AsInt32Array())); break;
                    default: n = -1; break;
                }
                if (n < 0) break;
            }
            key = (a, b, n);
            if (n > 0 && ByContent.TryGetValue(key, out var had) && GodotObject.IsInstanceValid(had)) return had;
        }
        var m = AnnexDetail.Make(arr);
        Cpu.AddOrUpdate(m, arr);
        if (key.Item3 > 0) ByContent[key] = m;
        return m;
    }

    /// <summary>A mesh out of the model store: straight up, no need to look for its like.</summary>
    internal static ArrayMesh Stored(ScpcbD.Core.MeshPack p, ScpcbD.Core.MeshPack.Opened? open)
    {
        open ??= p.Unpack(); var arr = open.Arrays(); var m = AnnexDetail.Make(arr, p); if (Loading) Cpu.AddOrUpdate(m, arr); Tris.AddOrUpdate(m, p.Tris); if (Loading && open.C == null) Raws.AddOrUpdate(m, new Raw(open.V, open.N, open.UV, open.I)); return m;
    }
    internal static Godot.Collections.Array? Kept(Mesh m) => Cpu.TryGetValue(m, out var a) ? a : null;

    /// <summary>The map is up: the copies of every mesh kept in main memory for the merges and colliders of the load go (half a
    /// gigabyte and more). Anything built or merged later makes its own, or reads the mesh back.</summary>
    public static void LoadDone()
    {
        AnnexDetail.LoadDone(); Loading = false; if (NoShare) return;
        Cpu.Clear(); Raws.Clear(); Shapes.Clear(); ByFaces.Clear(); ByContent.Clear(); ScpcbD.World.ModelBuilder.LoadDone();
        LabelStore.LoadDone(); ModelStore.LoadDone(); ScpcbD.Core.MeshPack.Tidy();
    }

    public static MeshInstance3D Inst(Mesh mesh, Material mat, Node3D parent, Vector3? pos = null, Vector3? rotDeg = null, Vector3? scale = null)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mesh.Inst");
        var mi = new MeshInstance3D { Mesh = Shared(mesh), MaterialOverride = mat };
        if (pos is { } p) mi.Position = p;
        if (rotDeg is { } r) mi.RotationDegrees = r;
        if (scale is { } s) mi.Scale = s;
        parent.AddChild(mi);
        return mi;
    }

    /// <summary>An organic lump: a UV sphere whose surface is pushed in and out by seeded smooth noise
    /// (bump = how lumpy, 0.15 is a soft sac). Spherical UVs, so a tiling texture wraps it.</summary>
    public static MeshInstance3D Blob(Node3D parent, Vector3 center, float r, Material mat, Vector3? scale = null, int seed = 0, float bump = 0.15f, int rings = 14, int seg = 20)
    {
        var rng = new System.Random(seed * 7919 + 17);
        var lobes = new (Vector3 d, float k, float w)[6];
        for (int i = 0; i < lobes.Length; i++)
            lobes[i] = (new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).Normalized(),
                ((float)rng.NextDouble() * 2 - 0.6f) * bump, 2f + (float)rng.NextDouble() * 4f);
        float ph = (float)rng.NextDouble() * 10;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        bool plain = NoBumps(mat); if (plain) st.SetTangent(AnyTangent);
        var sc = scale ?? Vector3.One;
        var verts = new Vector3[(rings + 1) * (seg + 1)];
        for (int i = 0; i <= rings; i++)
            for (int j = 0; j <= seg; j++)
            {
                float th = Mathf.Pi * i / rings, phi = Mathf.Tau * (j % seg) / seg;
                var n = new Vector3(Mathf.Sin(th) * Mathf.Cos(phi), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(phi));
                float k = 1 + Mathf.Sin(n.X * 7 + ph) * Mathf.Sin(n.Y * 6 + ph * 0.7f) * Mathf.Sin(n.Z * 8 + ph * 1.3f) * bump * 0.35f;
                foreach (var (d, kk, w) in lobes) k += kk * Mathf.Pow(Mathf.Max(0, n.Dot(d)), w);
                verts[i * (seg + 1) + j] = n * r * k * sc;
            }
        for (int i = 0; i < rings; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = i * (seg + 1) + j, b = a + 1, c = a + seg + 1, d2 = c + 1;
                void V(int idx, int ii, int jj) { st.SetUV(new Vector2((float)jj / seg * 2, (float)ii / rings)); st.AddVertex(verts[idx]); }
                V(a, i, j); V(b, i, j + 1); V(c, i + 1, j);
                V(b, i, j + 1); V(d2, i + 1, j + 1); V(c, i + 1, j);
            }
        st.GenerateNormals();
        if (!plain) st.GenerateTangents();
        return Inst(AnnexMesh.Keep(st), mat, parent, center);
    }

    /// <summary>A tube along a smooth path through the given points (Catmull-Rom), radius varying
    /// along it (radius(t), t 0..1). For tendrils, roots, hoses. UV v runs along the tube.</summary>
    /// <param name="smooth">share the ring vertices so the normals are averaged: a smooth round surface instead of facets</param>
    /// <summary>A material with nothing that reads tangents (no bump map): any will do, so long as the mesh has them like the others it's
    /// merged with. Working real ones out was a third of the time a tube takes (load time 2026-12-24).</summary>
    static bool NoBumps(Material mat) => mat is StandardMaterial3D { NormalEnabled: false, HeightmapEnabled: false, AnisotropyEnabled: false, DetailEnabled: false, NextPass: null };
    static readonly Plane AnyTangent = new(1, 0, 0, 1);

    /// <summary>A mesh's first surface as C# arrays (I null = no index).</summary>
    internal sealed record Raw(Vector3[] V, Vector3[] N, Vector2[]? UV, int[]? I);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, Raw> Raws = new();
    static readonly Dictionary<object, Raw> Shapes = new();
    /// <summary>Set while small parts are built only to be merged (AnnexModels17.On): their tubes are kept as arrays, never sent to the
    /// graphics card, and get no tangents (the merged mesh has none).</summary>
    [System.ThreadStatic] internal static bool Scratch;

    /// <summary>A corner list (three a triangle) as a mesh, with the normals SurfaceTool.GenerateNormals gives: each corner the mean of
    /// the faces meeting at that very point.</summary>
    static ArrayMesh FromSoup(Vector3[] v, Vector2[] uv, Material mat, bool index)
    {
        var id = new int[v.Length]; var at = new Dictionary<Vector3, int>(v.Length / 4); var sum = new List<Vector3>(v.Length / 4);
        for (int i = 0; i < v.Length; i++) { if (!at.TryGetValue(v[i], out int q)) { at[v[i]] = q = sum.Count; sum.Add(Vector3.Zero); } id[i] = q; }
        for (int i = 0; i < v.Length; i += 3) { var f = (v[i] - v[i + 2]).Cross(v[i] - v[i + 1]).Normalized(); for (int k = 0; k < 3; k++) sum[id[i + k]] += f; }
        var n = new Vector3[v.Length]; for (int i = 0; i < v.Length; i++) n[i] = sum[id[i]].Normalized();
        if (Scratch) { var m = new ArrayMesh(); Raws.Add(m, new Raw(v, n, uv, null)); return m; }
        bool plain = NoBumps(mat);
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = n; arr[(int)Mesh.ArrayType.TexUV] = uv;
        if (plain) { var t = new float[v.Length * 4]; for (int i = 0; i < t.Length; i += 4) t[i] = t[i + 3] = 1; arr[(int)Mesh.ArrayType.Tangent] = t; }
        if (plain && !index) return FromArrays(arr);
        var st = new SurfaceTool(); st.CreateFromArrays(arr); if (index) st.Index(); if (!plain) st.GenerateTangents();
        return Keep(st);
    }

    /// <summary>A mesh's arrays for a merge; the plain shapes are worked out once a size, boxes once in all (t takes the scale).</summary>
    internal static Raw RawOf(Mesh m, ref Transform3D t)
    {
        if (Raws.TryGetValue(m, out var r)) return r;
        object? key = null;
        if (m is BoxMesh { SubdivideWidth: 0, SubdivideHeight: 0, SubdivideDepth: 0, FlipFaces: false } b) { t *= new Transform3D(Basis.FromScale(b.Size), Vector3.Zero); m = UnitBox; key = 0; }
        else if (m is CylinderMesh c) key = (c.TopRadius, c.BottomRadius, c.Height, c.RadialSegments, c.Rings, c.CapTop, c.CapBottom);
        else if (m is SphereMesh s) key = (s.Radius, s.Height, s.RadialSegments, s.Rings, s.IsHemisphere);
        else if (m is TorusMesh o) key = (o.InnerRadius, o.OuterRadius, o.Rings, o.RingSegments);
        if (key != null && Shapes.TryGetValue(key, out r)) return r;
        var d = new SrcData(Arrays(m, 0)); r = new Raw(d.V, d.N!, d.UV, d.I is { Length: > 0 } ? d.I : null);
        if (key != null) Shapes[key] = r; else Raws.Add(m, r);
        return r;
    }

    public static MeshInstance3D Tube(Node3D parent, System.Collections.Generic.IList<Vector3> pts, System.Func<float, float> radius, Material mat, int steps = 24, int seg = 10, bool smooth = false)
    {
        Vector3 P(float t)
        {
            float f = t * (pts.Count - 1);
            int i = Mathf.Clamp((int)f, 0, pts.Count - 2);
            float u = f - i;
            var p0 = pts[Mathf.Max(i - 1, 0)]; var p1 = pts[i]; var p2 = pts[i + 1]; var p3 = pts[Mathf.Min(i + 2, pts.Count - 1)];
            return 0.5f * (2 * p1 + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u * u * u);
        }
        var rings = new Vector3[steps + 1, seg + 1];
        var prevN = Vector3.Zero;
        float len = 0; var last = P(0);
        var vs = new float[steps + 1];
        for (int k = 0; k <= steps; k++)
        {
            float t = (float)k / steps;
            var c = P(t);
            len += c.DistanceTo(last); last = c; vs[k] = len;
            var tan = (P(Mathf.Min(1, t + 0.01f)) - P(Mathf.Max(0, t - 0.01f))).Normalized();
            var n = prevN == Vector3.Zero ? (Mathf.Abs(tan.Y) < 0.9f ? Vector3.Up : Vector3.Right).Cross(tan).Normalized() : (prevN - tan * prevN.Dot(tan)).Normalized();
            prevN = n;
            var bn = tan.Cross(n);
            float rr = radius(t);
            for (int j = 0; j <= seg; j++)
            {
                float a = Mathf.Tau * j / seg;
                rings[k, j] = c + (n * Mathf.Cos(a) + bn * Mathf.Sin(a)) * rr;
            }
        }
        // straight into arrays: a SurfaceTool takes two engine calls a corner (load time 2026-12-26)
        var v = new Vector3[steps * seg * 6]; var uv = new Vector2[v.Length]; int o = 0;
        void V(int kk, int jj) { uv[o] = new Vector2((float)jj / seg, vs[kk] * 2); v[o++] = rings[kk, jj]; }
        for (int k = 0; k < steps; k++)
            for (int j = 0; j < seg; j++)
            {
                V(k, j); V(k + 1, j); V(k, j + 1);
                V(k, j + 1); V(k + 1, j); V(k + 1, j + 1);
            }
        return Inst(FromSoup(v, uv, mat, smooth), mat, parent);
    }

    public static MeshInstance3D Box(Node3D parent, Vector3 center, Vector3 size, Material mat, Vector3? rotDeg = null) =>
        Inst(new BoxMesh { Size = size }, mat, parent, center, rotDeg);

    public static MeshInstance3D Cyl(Node3D parent, Vector3 center, float r, float h, Material mat, Vector3? rotDeg = null, int seg = 24, float? rTop = null) =>
        Inst(new CylinderMesh { TopRadius = rTop ?? r, BottomRadius = r, Height = h, RadialSegments = seg }, mat, parent, center, rotDeg);

    public static MeshInstance3D Torus(Node3D parent, Vector3 center, float r, float thick, Material mat, Vector3? rotDeg = null) =>
        Inst(new TorusMesh { InnerRadius = r - thick, OuterRadius = r + thick, Rings = 32, RingSegments = 12 }, mat, parent, center, rotDeg);

    /// <summary>A foliage ball kept clear of the near-concentric overlaps that z-fight (--annex-zfight): a centre closer
    /// than 0.4 x the smaller radius to an earlier ball's is pushed out to that distance.</summary>
    public static MeshInstance3D Leaf(Node3D parent, System.Collections.Generic.List<(Vector3 c, float r)> placed, Vector3 center, float r, Material mat)
    {
        foreach (var (c, pr) in placed)
        {
            float min = 0.4f * Mathf.Min(r, pr);
            var d = center - c;
            if (d.Length() < min) center = c + (d.LengthSquared() < 1e-6f ? Vector3.Up : d.Normalized()) * min;
        }
        placed.Add((center, r));
        return Ball(parent, center, r, mat);
    }

    public static MeshInstance3D Ball(Node3D parent, Vector3 center, float r, Material mat, Vector3? scale = null) =>
        Inst(new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 20, Rings = 10 }, mat, parent, center, null, scale);

    /// <summary>A finer sphere (40 x 20) for large stretched shapes on an organic model, where 20 x 10 shows its facets.</summary>
    public static MeshInstance3D BallHi(Node3D parent, Vector3 center, float r, Material mat, Vector3? scale = null) =>
        Inst(new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 40, Rings = 20 }, mat, parent, center, null, scale);

    /// <summary>Surface of revolution around y from (radius, height) points.</summary>
    /// <param name="smooth">resample the profile as a Catmull-Rom curve (4 points per span) and share vertices so
    /// the normals are averaged: an organic, rounded surface instead of a faceted one (SCP-042's horse)</param>
    public static ArrayMesh Lathe(IList<Vector2> profile, int seg = 28, float uvV = 1f, bool smooth = false)
    {
        if (smooth && profile.Count > 2)
        {
            var res = new List<Vector2>();
            for (int i = 0; i < profile.Count - 1; i++)
            {
                var p0 = profile[Mathf.Max(i - 1, 0)]; var p1 = profile[i]; var p2 = profile[i + 1]; var p3 = profile[Mathf.Min(i + 2, profile.Count - 1)];
                for (int k = 0; k < 4; k++)
                {
                    float u = k / 4f;
                    var q = 0.5f * (2 * p1 + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u * u * u);
                    res.Add(new Vector2(Mathf.Max(q.X, 0.001f), q.Y));
                }
            }
            res.Add(profile[^1]);
            profile = res;
        }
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
        if (smooth) st.Index();
        st.GenerateNormals();
        return AnnexMesh.Keep(st);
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
        return AnnexMesh.Keep(st);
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
        return AnnexMesh.Keep(st);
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
            var t = Transform3D.Identity;
            for (Node? c = mi; c != null && c != model; c = c.GetParent()) if (c is Node3D n3) t = n3.Transform * t;
            if (mi.Mesh is BoxMesh bm && BoxShapeFor(bm, t) is { } box) { body.AddChild(box); continue; }
            // a small detailed part (a book, a knob, a vertebra) collides as its box: physics cooked every rounded edge of
            // every book as a trimesh, ~58,000 faces a bookcase, ~1 s of the first physics step (load time 2026-12-15).
            // Big parts (basins, frames, doors) keep their exact trimesh.
            if (mi.Mesh is not BoxMesh && TriCount(mi.Mesh) > 24 && OrientedBox(mi.Mesh.GetAabb(), t, 0.6f) is { } small) { body.AddChild(small); continue; }
            body.AddChild(new CollisionShape3D { Shape = TrimeshFor(mi.Mesh), Transform = t });
        }
    }

    /// <summary>A plain box part as a BoxShape3D (load time: Godot's CreateTrimeshShape reads the mesh back from the GPU,
    /// ~0.3 ms a box, ~1700 boxes a game). Null when the part's transform is sheared or mirrored (then a trimesh as before).</summary>
    static CollisionShape3D? BoxShapeFor(BoxMesh bm, Transform3D t)
    {
        if (bm.SubdivideWidth != 0 || bm.SubdivideHeight != 0 || bm.SubdivideDepth != 0) return null;
        var b = t.Basis;
        if (b.Determinant() <= 0) return null;
        Vector3 x = b.Column0, y = b.Column1, z = b.Column2;
        float lx = x.Length(), ly = y.Length(), lz = z.Length();
        if (lx < 1e-6f || ly < 1e-6f || lz < 1e-6f) return null;
        if (Mathf.Abs(x.Dot(y)) > 1e-3f * lx * ly || Mathf.Abs(y.Dot(z)) > 1e-3f * ly * lz || Mathf.Abs(x.Dot(z)) > 1e-3f * lx * lz) return null;
        return new CollisionShape3D { Shape = new BoxShape3D { Size = bm.Size * new Vector3(lx, ly, lz) }, Transform = new Transform3D(new Basis(x / lx, y / ly, z / lz), t.Origin) };
    }

    /// <summary>Triangles in a mesh, from its CPU copy; primitive meshes count as detailed; -1 when unknown.</summary>
    static int TriCount(Mesh mesh)
    {
        if (mesh is PrimitiveMesh) return 1000;
        // (counted once a mesh: each look copied the whole mesh out of the engine; load time 2026-12-28)
        if (Tris.TryGetValue(mesh, out var had)) return (int)had;
        int n = CountTris(mesh); Tris.AddOrUpdate(mesh, n); return n;
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, object> Tris = new();
    static int CountTris(Mesh mesh)
    {
        if (mesh.GetSurfaceCount() != 1 || !Cpu.TryGetValue(mesh, out var arr)) return -1;
        var ix = arr[(int)Mesh.ArrayType.Index];
        return ix.VariantType == Variant.Type.PackedInt32Array ? ix.AsInt32Array().Length / 3 : arr[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length / 3;
    }

    /// <summary>A part's local AABB as an oriented BoxShape3D under transform t, when its largest side (scaled) is under
    /// maxSide; null for bigger parts or sheared/mirrored transforms.</summary>
    static CollisionShape3D? OrientedBox(Aabb ab, Transform3D t, float maxSide)
    {
        var b = t.Basis;
        if (b.Determinant() <= 0) return null;
        Vector3 x = b.Column0, y = b.Column1, z = b.Column2;
        float lx = x.Length(), ly = y.Length(), lz = z.Length();
        if (lx < 1e-6f || ly < 1e-6f || lz < 1e-6f) return null;
        if (Mathf.Abs(x.Dot(y)) > 1e-3f * lx * ly || Mathf.Abs(y.Dot(z)) > 1e-3f * ly * lz || Mathf.Abs(x.Dot(z)) > 1e-3f * lx * lz) return null;
        var size = ab.Size * new Vector3(lx, ly, lz);
        if (Mathf.Max(size.X, Mathf.Max(size.Y, size.Z)) >= maxSide) return null;
        size = new Vector3(Mathf.Max(size.X, 0.01f), Mathf.Max(size.Y, 0.01f), Mathf.Max(size.Z, 0.01f));
        return new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Transform = new Transform3D(new Basis(x / lx, y / ly, z / lz), t * ab.GetCenter()) };
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, Shape3D> TrimeshCache = new();

    /// <summary>A mesh's trimesh collision shape, built from the CPU copy <see cref="Keep"/> holds when there is one (no GPU
    /// readback: ~0.7 ms a mesh before) and shared by every instance of the same mesh.</summary>
    static Shape3D TrimeshFor(Mesh mesh)
    {
        if (TrimeshCache.TryGetValue(mesh, out var cached)) return cached;
        Shape3D shape;
        if (Raws.TryGetValue(mesh, out var raw))   // (in C# already: no copying out of the engine)
        {
            var f = raw.V; if (raw.I is { } ri) { f = new Vector3[ri.Length]; for (int i = 0; i < f.Length; i++) f[i] = raw.V[ri[i]]; }
            shape = Interned(f) ?? Intern(new ConcavePolygonShape3D { Data = f }, f);
        }
        else if (mesh.GetSurfaceCount() == 1 && Cpu.TryGetValue(mesh, out var arr) && arr[(int)Mesh.ArrayType.Vertex].VariantType == Variant.Type.PackedVector3Array)
        {
            var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var ix = arr[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array ? arr[(int)Mesh.ArrayType.Index].AsInt32Array() : null;
            Vector3[] faces;
            if (ix != null) { faces = new Vector3[ix.Length]; for (int i = 0; i < ix.Length; i++) faces[i] = v[ix[i]]; }
            else faces = v;
            shape = Interned(faces) ?? Intern(new ConcavePolygonShape3D { Data = faces }, faces);
        }
        else
        {
            AnnexDetail.Fill(mesh); shape = mesh.CreateTrimeshShape();
            if (shape is ConcavePolygonShape3D cp) { var f = cp.Data; shape = Interned(f) ?? Intern(cp, f); }
        }
        TrimeshCache.AddOrUpdate(mesh, shape);
        return shape;
    }

    /// <summary>Trimesh shapes by their faces (perf 2026-12-16): every copy of a prop made its own mesh, so six office
    /// chairs were six trimeshes for the physics engine to cook in its first step. Same faces, same shape now.</summary>
    static readonly Dictionary<(ulong, int), List<(Vector3[] faces, ConcavePolygonShape3D shape)>> ByFaces = new();

    static ulong FaceHash(Vector3[] f)
    {
        ulong h = 1469598103934665603UL;
        foreach (var v in f)
        {
            h = (h ^ (uint)BitConverter.SingleToInt32Bits(v.X)) * 1099511628211UL;
            h = (h ^ (uint)BitConverter.SingleToInt32Bits(v.Y)) * 1099511628211UL;
            h = (h ^ (uint)BitConverter.SingleToInt32Bits(v.Z)) * 1099511628211UL;
        }
        return h;
    }

    static ConcavePolygonShape3D? Interned(Vector3[] faces)
    {
        if (!ByFaces.TryGetValue((FaceHash(faces), faces.Length), out var list)) return null;
        foreach (var (f, sh) in list) if (f.AsSpan().SequenceEqual(faces)) return sh;
        return null;
    }

    static ConcavePolygonShape3D Intern(ConcavePolygonShape3D shape, Vector3[] faces)
    {
        var key = (FaceHash(faces), faces.Length);
        if (!ByFaces.TryGetValue(key, out var list)) ByFaces[key] = list = new();
        list.Add((faces, shape));
        return shape;
    }

    /// <summary>Merges the static MeshInstance3Ds under <paramref name="root"/> (whose position <paramref name="where"/>
    /// accepts) into one mesh per material, shadow setting and <paramref name="cell"/>-metre grid cell, so a room built
    /// from thousands of box faces draws in a few dozen calls (user 2026-12-11: frame drop in SCP-026's dream).
    /// Subtrees <paramref name="skip"/> marks, figures, skeletons, items and bodies are left alone. Returns the count merged.</summary>
    static readonly bool BakeLog = System.Environment.GetEnvironmentVariable("BAKELOG") == "1";
    static readonly BoxMesh UnitBox = new() { Size = Vector3.One };

    /// <summary>The CPU copy of each mesh built here, for <see cref="Bake"/>: reading a mesh's arrays back with
    /// SurfaceGetArrays fetches them from the GPU (~0.16 ms a mesh; SCP-026 alone has ~29,000).</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh, Godot.Collections.Array> Cpu = new();

    /// <summary>A surface's arrays, from the copy kept here where there is one.</summary>
    internal static Godot.Collections.Array Arrays(Mesh m, int k) => k == 0 && (Cpu.TryGetValue(m, out var kept) || (kept = AnnexDetail.ArraysOf(m)) != null) ? kept : k == 0 && m is PrimitiveMesh p ? p.GetMeshArrays() : m.SurfaceGetArrays(k);

    /// <summary>A mesh from arrays, keeping them (as the SurfaceTool one below does).</summary>
    public static ArrayMesh Keep(Vector3[] verts, Vector3[] normals, Vector2[] uvs, int[] idx)
    {
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = verts; arr[(int)Mesh.ArrayType.Normal] = normals; arr[(int)Mesh.ArrayType.TexUV] = uvs; arr[(int)Mesh.ArrayType.Index] = idx;
        return FromArrays(arr);
    }

    /// <summary>SurfaceTool.Commit(), keeping the arrays.</summary>
    public static ArrayMesh Keep(SurfaceTool st)
    {
        return FromArrays(st.CommitToArrays());
    }

    public static int Bake(Node3D root, Func<Vector3, bool> where, Func<Node, bool>? skip = null, float cell = 8f)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mesh.Bake");
        // merged straight into arrays (user 2026-12-12: load times; SurfaceTool.AppendFrom over SCP-026's thousands of boxes took
        // ~11 s), each source mesh's arrays fetched once however many instances share it
        var groups = new Dictionary<(Material, GeometryInstance3D.ShadowCastingSetting, int, int, int, int), BakeGroup>();
        var arrCache = new Dictionary<(Mesh, int), SrcData>();
        var cylCache = new Dictionary<(float, float, float, int, int, bool, bool), SrcData>();   // identical cylinders share arrays
        var kinds = new Dictionary<string, int>();
        long tArr = 0, tApp = 0;
        var done = new List<MeshInstance3D>();
        var inv = root.GlobalTransform.AffineInverse();
        void Walk(Node n)
        {
            foreach (var c in n.GetChildren())
            {
                if (skip?.Invoke(c) == true || c is Skeleton3D || c is ScpcbD.World.ItemNode || c is PhysicsBody3D && c is not StaticBody3D
                    || c is AnnexFigure || c is ScpcbD.World.Npcs.NpcHuman) continue;
                if (c is MeshInstance3D mi && mi.Mesh != null && mi.Skin == null && mi.Skeleton.IsEmpty && mi.Visible
                    && mi.GetChildCount() == 0 && where(mi.GlobalPosition))
                {
                    var t = inv * mi.GlobalTransform;
                    var mid = t * mi.Mesh.GetAabb().GetCenter();
                    var key3 = ((int)Mathf.Floor(mid.X / cell), (int)Mathf.Floor(mid.Y / cell), (int)Mathf.Floor(mid.Z / cell));
                    var mesh = mi.Mesh;
                    int surfs = mesh.GetSurfaceCount();
                    var mats = new Material?[surfs];
                    bool ok = true;
                    for (int sIdx = 0; sIdx < surfs; sIdx++)
                        if (mesh is ArrayMesh am && am.SurfaceGetPrimitiveType(sIdx) != Mesh.PrimitiveType.Triangles || (mats[sIdx] = mi.GetActiveMaterial(sIdx)) == null) ok = false;
                    if (!ok) { Walk(c); continue; }
                    var shadow = mi.CastShadow;
                    for (int sIdx = 0; sIdx < surfs; sIdx++)
                    {
                        // meshes of different vertex layouts (tangents or not, colours or not) are kept apart: merged,
                        // SurfaceTool lost whole pieces (user 2026-12-11: SCP-026's desks and wood trim went missing)
                        long ta0 = System.Diagnostics.Stopwatch.GetTimestamp();
                        // a plain box is the unit box scaled: one set of arrays for all of them (UVs, normals and tangents
                        // of Godot's BoxMesh don't depend on its size)
                        Mesh src = mesh; var ts = t;
                        if (src is BoxMesh bm && bm.SubdivideWidth == 0 && bm.SubdivideHeight == 0 && bm.SubdivideDepth == 0 && !bm.FlipFaces && !bm.AddUV2)
                        { src = UnitBox; ts = t * new Transform3D(Basis.FromScale(bm.Size), Vector3.Zero); }
                        // each source's arrays fetched and turned into C# arrays once (load time 2026-12-15: re-marshalled per
                        // instance before); primitive meshes regenerate theirs on the CPU (SurfaceGetArrays reads them back from the GPU)
                        if (!arrCache.TryGetValue((src, sIdx), out var sd))
                        {
                            if (BakeLog) { string kk = Cpu.TryGetValue(src, out _) ? "cpu" : src.GetType().Name; kinds[kk] = kinds.GetValueOrDefault(kk) + 1; }
                            if (sIdx == 0 && src is CylinderMesh cm && !cm.AddUV2)
                            {
                                var ck = (cm.TopRadius, cm.BottomRadius, cm.Height, cm.RadialSegments, cm.Rings, cm.CapTop, cm.CapBottom);
                                if (!cylCache.TryGetValue(ck, out sd)) cylCache[ck] = sd = new SrcData(cm.GetMeshArrays());
                            }
                            else sd = new SrcData(Arrays(src, sIdx));
                            arrCache[(src, sIdx)] = sd;
                        }
                        var key = (mats[sIdx]!, shadow, key3.Item1, key3.Item2, key3.Item3, sd.Fmt);
                        if (!groups.TryGetValue(key, out var bg)) groups[key] = bg = new BakeGroup(sd.Fmt);
                        tArr += System.Diagnostics.Stopwatch.GetTimestamp() - ta0; long tb0 = System.Diagnostics.Stopwatch.GetTimestamp(); bg.Append(src, sIdx, sd, ts); tApp += System.Diagnostics.Stopwatch.GetTimestamp() - tb0;
                    }
                    done.Add(mi);
                    continue;
                }
                Walk(c);
            }
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Walk(root);
        long tWalk = sw.ElapsedMilliseconds;
        for (int k = done.Count - 1; k >= 0; k--) { var mi = done[k]; AnnexRoomSync.Merged.Add(mi.GetInstanceId()); mi.GetParent()?.RemoveChild(mi); mi.QueueFree(); }   // last first: cheaper removals
        long tFree = sw.ElapsedMilliseconds;
        var holder = new Node3D { Name = "Baked" };
        root.AddChild(holder);
        foreach (var (key, bg) in groups)
        {
            var m = new MeshInstance3D { Mesh = bg.Commit(), MaterialOverride = key.Item1, CastShadow = key.Item2 };
            if (BakeLog) GD.Print($"bake group {(key.Item1 as BaseMaterial3D)?.AlbedoTexture?.ResourcePath ?? key.Item1.GetType().Name} cell ({key.Item3},{key.Item4},{key.Item5}) fmt {key.Item6}: surfaces {m.Mesh.GetSurfaceCount()} aabb {m.Mesh.GetAabb()}");
            holder.AddChild(m);
        }
        if (BakeLog) GD.Print($"bake: arrays {tArr * 1000 / System.Diagnostics.Stopwatch.Frequency} ms ({arrCache.Count} meshes), append {tApp * 1000 / System.Diagnostics.Stopwatch.Frequency} ms, walk {tWalk} ms, free {tFree - tWalk} ms, commit {sw.ElapsedMilliseconds - tFree} ms, {groups.Count} groups ({BakeGroup.Verts} verts, AddSurface {BakeGroup.AddTicks * 1000 / System.Diagnostics.Stopwatch.Frequency} ms); sources " + string.Join(", ", System.Linq.Enumerable.Select(kinds, k => $"{k.Key} {k.Value}")));
        return done.Count;
    }

    /// <summary>
    /// Load time (user 2026-12-19): the renderer files every mesh instance when it first appears, about 0.1 ms each and
    /// worse the more there are, and the map had ~70,000. This merges the plain static meshes under each parent into one
    /// mesh instance under that same parent (one surface per material), so moving, hiding or recolouring a parent still
    /// works. Only nodes <paramref name="canMerge"/> accepts are taken; it is also never given a mesh that has children,
    /// a skin, is hidden, transparent, on other render layers, range-culled, overlaid or of a script class. Returns the
    /// number of mesh instances removed.
    /// </summary>
    public static int MergeLeaves(Node root, Func<MeshInstance3D, bool> canMerge)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mesh.MergeLeaves");
        var arrCache = new Dictionary<(Mesh, int), SrcData>();
        var cylCache = new Dictionary<(float, float, float, int, int, bool, bool), SrcData>();
        // per parent: its mergeable leaves, then per (shadow, layers): the groups by (material, vertex format)
        var byParent = new Dictionary<Node, List<MeshInstance3D>>();
        void Walk(Node n)
        {
            foreach (var c in n.GetChildren())
            {
                if (c is Skeleton3D || c is ScpcbD.World.ItemNode || c is PhysicsBody3D && c is not StaticBody3D || c is AnnexFigure || c is ScpcbD.World.Npcs.NpcHuman) continue;
                if (c is MeshInstance3D mi && Mergeable(mi) && canMerge(mi))
                {
                    if (!byParent.TryGetValue(n, out var l)) byParent[n] = l = new List<MeshInstance3D>();
                    l.Add(mi);
                    continue;
                }
                Walk(c);
            }
        }
        Walk(root);
        int removed = 0;
        foreach (var (parent, leaves) in byParent)
        {
            if (leaves.Count < 2) continue;
            var groups = new Dictionary<(GeometryInstance3D.ShadowCastingSetting shadow, uint layers), Dictionary<(Material, int), BakeGroup>>();
            var used = new List<MeshInstance3D>();
            foreach (var mi in leaves)
            {
                var mesh = mi.Mesh;
                int surfs = mesh.GetSurfaceCount();
                var mats = new Material?[surfs];
                bool ok = surfs > 0;
                for (int k = 0; k < surfs && ok; k++)
                    if (mesh is ArrayMesh am && am.SurfaceGetPrimitiveType(k) != Mesh.PrimitiveType.Triangles || (mats[k] = mi.GetActiveMaterial(k)) == null || !Opaque(mats[k]!)) ok = false;
                if (!ok) continue;
                var gk = (mi.CastShadow, mi.Layers);
                if (!groups.TryGetValue(gk, out var g)) groups[gk] = g = new Dictionary<(Material, int), BakeGroup>();
                for (int k = 0; k < surfs; k++)
                {
                    Mesh src = mesh; var ts = mi.Transform;
                    if (src is BoxMesh bm && bm.SubdivideWidth == 0 && bm.SubdivideHeight == 0 && bm.SubdivideDepth == 0 && !bm.FlipFaces && !bm.AddUV2)
                    { src = UnitBox; ts = ts * new Transform3D(Basis.FromScale(bm.Size), Vector3.Zero); }
                    if (!arrCache.TryGetValue((src, k), out var sd))
                    {
                        if (k == 0 && src is CylinderMesh cm && !cm.AddUV2)
                        {
                            var ck = (cm.TopRadius, cm.BottomRadius, cm.Height, cm.RadialSegments, cm.Rings, cm.CapTop, cm.CapBottom);
                            if (!cylCache.TryGetValue(ck, out sd)) cylCache[ck] = sd = new SrcData(cm.GetMeshArrays());
                        }
                        else sd = new SrcData(Arrays(src, k));
                        arrCache[(src, k)] = sd;
                    }
                    if (!g.TryGetValue((mats[k]!, sd.Fmt), out var bg)) g[(mats[k]!, sd.Fmt)] = bg = new BakeGroup(sd.Fmt);
                    bg.Append(src, k, sd, ts);
                }
                used.Add(mi);
            }
            if (used.Count < 2) continue;
            var lie = new List<ScpcbD.World.Unfight.Part>(); foreach (var g in groups.Values) foreach (var ((mat, _), bg) in g) if (bg.Piece(mat) is { } pc) lie.Add(pc); ScpcbD.World.Unfight.Run(lie);
            foreach (var (gk, g) in groups)
            {
                // a mesh holds at most 256 surfaces: past that, another instance
                ArrayMesh? am = null; MeshInstance3D? holder = null;
                foreach (var ((mat, _), bg) in g)
                {
                    if (am == null || am.GetSurfaceCount() >= 256)
                    {
                        am = new ArrayMesh();
                        holder = new MeshInstance3D { Name = "MergedLeaves", Mesh = am, CastShadow = gk.shadow, Layers = gk.layers };
                        parent.AddChild(holder);
                    }
                    int si = bg.CommitInto(am);
                    am.SurfaceSetMaterial(si, mat);
                }
            }
            foreach (var mi in used) { AnnexRoomSync.Merged.Add(mi.GetInstanceId()); parent.RemoveChild(mi); mi.QueueFree(); }
            removed += used.Count;
        }
        return removed;
    }

    /// <summary>
    /// StorageRooms.Merge's merge (storage rooms, tram halls), on the bake's arrays instead of SurfaceTool.AppendFrom:
    /// ~55 ms a tram hall was ~0.75 s of every load (2026-12-19). The same meshes are taken (leaf MeshInstance3Ds with an
    /// ArrayMesh, a material override and shown, not under a body or a light) and one mesh per material and vertex
    /// format replaces them, under the root, if there are at least <paramref name="minCount"/>.
    /// </summary>
    /// <param name="prune">also drop the holders the merge emptied (Kit.Box gives every box one): for prototypes, where every copy would
    /// carry them along. 51,000 of them in a facility with the alternate rooms (load time 2026-12-26).</param>
    public static void MergeStatic(Node3D root, int minCount = 8, bool prune = false)
    {
        var take = new List<(MeshInstance3D mi, ArrayMesh am, Transform3D t)>();
        void Walk(Node n, Transform3D t)
        {
            foreach (var c in n.GetChildren())
            {
                if (c is CollisionObject3D || c is Light3D) continue;
                if (c is not Node3D c3) continue;
                var ct = t * c3.Transform;
                if (c3 is MeshInstance3D mi && mi.Mesh is ArrayMesh am && mi.GetChildCount() == 0 && mi.MaterialOverride != null && mi.Visible)
                {
                    take.Add((mi, am, ct));
                    continue;
                }
                Walk(c3, ct);
            }
        }
        Walk(root, Transform3D.Identity);
        if (take.Count < minCount) return;
        var arrCache = new Dictionary<(Mesh, int), SrcData>();
        var groups = new Dictionary<(Material, int), BakeGroup>();
        foreach (var (mi, am, t) in take)
            for (int k = 0; k < am.GetSurfaceCount(); k++)
            {
                if (am.SurfaceGetPrimitiveType(k) != Mesh.PrimitiveType.Triangles) continue;
                if (!arrCache.TryGetValue((am, k), out var sd))
                    arrCache[(am, k)] = sd = new SrcData(Arrays(am, k));
                var key = (mi.MaterialOverride!, sd.Fmt);
                if (!groups.TryGetValue(key, out var bg)) groups[key] = bg = new BakeGroup(sd.Fmt);
                bg.Append(am, k, sd, t);
            }
        foreach (var (mi, _, _) in take)
        {
            var up = mi.GetParent(); AnnexRoomSync.Merged.Add(mi.GetInstanceId()); up.RemoveChild(mi); mi.Free();
            while (prune && up != root && up.GetType() == typeof(Node3D) && up.GetChildCount() == 0 && up.GetMetaList().Count == 0 && up.GetGroups().Count == 0 && up.Name.ToString().StartsWith('@'))
            { var q = up.GetParent(); q.RemoveChild(up); up.Free(); up = q; }
        }
        var parts = new List<ScpcbD.World.Unfight.Part>(); foreach (var ((mat, _), bg) in groups) if (bg.Piece(mat) is { } pc) parts.Add(pc); ScpcbD.World.Unfight.Run(parts);
        foreach (var ((mat, _), bg) in groups)
        {
            var mesh = new ArrayMesh();
            bg.CommitInto(mesh);
            root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Name = "Merged" });
        }
    }

    /// <summary>A plain static mesh instance: no children or skin, shown, default settings, not a script class.</summary>
    static bool Mergeable(MeshInstance3D mi) => mi.GetType() == typeof(MeshInstance3D) && mi.Mesh != null && mi.Visible && mi.GetChildCount() == 0
        && mi.Skin == null && mi.Skeleton.IsEmpty && mi.MaterialOverlay == null && mi.VisibilityRangeEnd == 0 && mi.VisibilityRangeBegin == 0
        && mi.ExtraCullMargin == 0 && mi.Mesh is not (QuadMesh or TextMesh or PlaneMesh) && mi.Transform.Basis.Determinant() != 0;

    /// <summary>Drawn opaque (transparent surfaces stay separate: merged, they'd sort as one).</summary>
    static bool Opaque(Material m) => m switch
    {
        BaseMaterial3D b => b.Transparency == BaseMaterial3D.TransparencyEnum.Disabled && b.BlendMode == BaseMaterial3D.BlendModeEnum.Mix,
        ShaderMaterial => false,   // shaders may read per-instance data or vertex positions: left alone
        _ => false,
    };

    /// <summary>An auto-named node ("@MeshInstance3D@123", or "_MeshInstance3D_12" once duplicated): nothing can look it up by name.</summary>
    public static bool AutoNamed(Node n) { var s = n.Name.ToString(); return s.StartsWith("@") || s.StartsWith("_MeshInstance3D_") || s.StartsWith("MeshInstance3D"); }

    /// <summary>A bake source's surface arrays as C# arrays, and its layout bits (which channels it has).</summary>
    sealed class SrcData
    {
        public readonly int Fmt;
        public readonly Vector3[] V;
        public readonly Vector3[]? N;
        public readonly float[]? T;
        public readonly Color[]? C;
        public readonly Vector2[]? UV, UV2;
        public readonly int[]? I;
        public SrcData(Godot.Collections.Array arr)
        {
            int count = arr.Count;
            Variant At(Mesh.ArrayType a) => (int)a < count ? arr[(int)a] : default;
            for (int ai = 1; ai < (int)Mesh.ArrayType.Max && ai < count; ai++) if (arr[ai].VariantType != Variant.Type.Nil) Fmt |= 1 << ai;
            V = At(Mesh.ArrayType.Vertex).AsVector3Array();
            bool Has(Mesh.ArrayType a) => (Fmt & (1 << (int)a)) != 0;
            if (Has(Mesh.ArrayType.Normal)) N = At(Mesh.ArrayType.Normal).AsVector3Array();
            if (Has(Mesh.ArrayType.Tangent)) T = At(Mesh.ArrayType.Tangent).AsFloat32Array();
            if (Has(Mesh.ArrayType.Color)) C = At(Mesh.ArrayType.Color).AsColorArray();
            if (Has(Mesh.ArrayType.TexUV)) UV = At(Mesh.ArrayType.TexUV).AsVector2Array();
            if (Has(Mesh.ArrayType.TexUV2)) UV2 = At(Mesh.ArrayType.TexUV2).AsVector2Array();
            if (Has(Mesh.ArrayType.Index)) I = At(Mesh.ArrayType.Index).AsInt32Array();
        }
    }

    /// <summary>One merged mesh of <see cref="Bake"/>: vertex data concatenated in C#, transformed on the way in. Layouts this
    /// doesn't handle (custom channels, bones) go through a SurfaceTool as before.</summary>
    sealed class BakeGroup
    {
        const int Plain = (1 << (int)Mesh.ArrayType.Normal) | (1 << (int)Mesh.ArrayType.Tangent) | (1 << (int)Mesh.ArrayType.Color)
            | (1 << (int)Mesh.ArrayType.TexUV) | (1 << (int)Mesh.ArrayType.TexUV2) | (1 << (int)Mesh.ArrayType.Index);
        readonly int _fmt;
        readonly SurfaceTool? _st;
        readonly List<Vector3> _v = new(), _n = new();
        readonly List<float> _t = new();
        readonly List<Color> _c = new();
        readonly List<Vector2> _uv = new(), _uv2 = new();
        readonly List<int> _i = new();
        bool Has(Mesh.ArrayType a) => (_fmt & (1 << (int)a)) != 0;
        public BakeGroup(int fmt)
        {
            _fmt = fmt;
            if ((fmt & ~Plain) != 0) { _st = new SurfaceTool(); _st.Begin(Mesh.PrimitiveType.Triangles); }
        }
        public void Append(Mesh mesh, int sIdx, SrcData sd, Transform3D t)
        {
            if (_st != null) { AnnexDetail.Fill(mesh); _st.AppendFrom(mesh, sIdx, t); return; }
            var v = sd.V;
            int b = _v.Count;
            var nb = t.Basis.Inverse().Transposed();
            bool flip = t.Basis.Determinant() < 0;
            foreach (var p in v) _v.Add(t * p);
            if (Has(Mesh.ArrayType.Normal)) foreach (var n in sd.N!) _n.Add((nb * n).Normalized());
            if (Has(Mesh.ArrayType.Tangent))
            {
                var tg = sd.T!;
                for (int k = 0; k + 3 < tg.Length; k += 4)
                {
                    var d = (t.Basis * new Vector3(tg[k], tg[k + 1], tg[k + 2])).Normalized();
                    _t.Add(d.X); _t.Add(d.Y); _t.Add(d.Z); _t.Add(flip ? -tg[k + 3] : tg[k + 3]);
                }
            }
            if (Has(Mesh.ArrayType.Color)) _c.AddRange(sd.C!);
            if (Has(Mesh.ArrayType.TexUV)) _uv.AddRange(sd.UV!);
            if (Has(Mesh.ArrayType.TexUV2)) _uv2.AddRange(sd.UV2!);
            if (Has(Mesh.ArrayType.Index))
            {
                var ix = sd.I!;
                // a mirrored transform turns the faces inside out: swap the winding back
                for (int k = 0; k + 2 < ix.Length; k += 3)
                    if (flip) { _i.Add(b + ix[k]); _i.Add(b + ix[k + 2]); _i.Add(b + ix[k + 1]); }
                    else { _i.Add(b + ix[k]); _i.Add(b + ix[k + 1]); _i.Add(b + ix[k + 2]); }
            }
            else if (flip)
                for (int k = 0; k + 2 < v.Length; k += 3) { (_v[b + k + 1], _v[b + k + 2]) = (_v[b + k + 2], _v[b + k + 1]); }
        }
        /// <summary>What's in it so far, for Unfight (null: it went through a SurfaceTool).</summary>
        public ScpcbD.World.Unfight.Part? Piece(Material mat) => _st != null ? null : new ScpcbD.World.Unfight.Part { V = _v, N = Has(Mesh.ArrayType.Normal) ? _n : null, UV = Has(Mesh.ArrayType.TexUV) ? _uv : null, I = Has(Mesh.ArrayType.Index) ? _i : null, Copy = k =>
        {
            _v.Add(_v[k]); if (Has(Mesh.ArrayType.Normal)) _n.Add(_n[k]); if (Has(Mesh.ArrayType.Tangent)) for (int q = 0; q < 4; q++) _t.Add(_t[k * 4 + q]); if (Has(Mesh.ArrayType.Color)) _c.Add(_c[k]); if (Has(Mesh.ArrayType.TexUV)) _uv.Add(_uv[k]); if (Has(Mesh.ArrayType.TexUV2)) _uv2.Add(_uv2[k]);
        } }.Of(mat);
        public static long AddTicks, Verts;
        /// <summary>Adds the group as one more surface of <paramref name="target"/>; returns its index.</summary>
        public int CommitInto(ArrayMesh target)
        {
            if (_st != null) { _st.Commit(target); return target.GetSurfaceCount() - 1; }
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
            if (Has(Mesh.ArrayType.Normal)) a[(int)Mesh.ArrayType.Normal] = _n.ToArray();
            if (Has(Mesh.ArrayType.Tangent)) a[(int)Mesh.ArrayType.Tangent] = _t.ToArray();
            if (Has(Mesh.ArrayType.Color)) a[(int)Mesh.ArrayType.Color] = _c.ToArray();
            if (Has(Mesh.ArrayType.TexUV)) a[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            if (Has(Mesh.ArrayType.TexUV2)) a[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray();
            if (Has(Mesh.ArrayType.Index)) a[(int)Mesh.ArrayType.Index] = _i.ToArray();
            target.AddArrays(Mesh.PrimitiveType.Triangles, a);
            Verts += _v.Count;
            return target.GetSurfaceCount() - 1;
        }
        public Mesh Commit()
        {
            if (_st != null) return _st.Commit();
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = _v.ToArray();
            if (Has(Mesh.ArrayType.Normal)) a[(int)Mesh.ArrayType.Normal] = _n.ToArray();
            if (Has(Mesh.ArrayType.Tangent)) a[(int)Mesh.ArrayType.Tangent] = _t.ToArray();
            if (Has(Mesh.ArrayType.Color)) a[(int)Mesh.ArrayType.Color] = _c.ToArray();
            if (Has(Mesh.ArrayType.TexUV)) a[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            if (Has(Mesh.ArrayType.TexUV2)) a[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray();
            if (Has(Mesh.ArrayType.Index)) a[(int)Mesh.ArrayType.Index] = _i.ToArray();
            long tc0 = System.Diagnostics.Stopwatch.GetTimestamp();
            var m = new ArrayMesh();
            m.AddArrays(Mesh.PrimitiveType.Triangles, a);
            AddTicks += System.Diagnostics.Stopwatch.GetTimestamp() - tc0; Verts += _v.Count;
            return m;
        }
    }
}
