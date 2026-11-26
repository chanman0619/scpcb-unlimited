using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using NVec2 = System.Numerics.Vector2;
using NVec3 = System.Numerics.Vector3;

namespace ScpcbD.World;

/// <summary>
/// Turns <see cref="ModelData"/> (from .b3d or .x) into Godot nodes, keeping the node hierarchy
/// and names so game code can look up parts by name, as CB does with FindChild.
/// Loaded models are cached; <see cref="Instantiate"/> returns a fresh copy each time
/// (CB's CopyEntity).
///
/// Coordinate conversion matches the rmesh path: z is mirrored and triangle order kept.
/// A Blitz row-vector transform L becomes the Godot transform M·L·M with M = diag(1,1,-1).
/// Skinned meshes are currently built in their bind pose; skeletal animation comes with NPCs.
/// </summary>
public static class ModelBuilder
{
    static readonly Dictionary<string, (Node3D proto, ModelData data)?> Cache = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, Material> Materials = new();
    static Shader? _lightmapShader;

    /// <summary>Loads (cached) and returns a new instance, or null if the file can't be loaded.</summary>
    public static Node3D? Instantiate(string absPath)
    {
        var entry = Load(absPath);
        return entry == null ? null : (Node3D)entry.Value.proto.Duplicate();
    }

    public static ModelData? GetData(string absPath) => Load(absPath)?.data;

    static (Node3D proto, ModelData data)? Load(string absPath)
    {
        if (Cache.TryGetValue(absPath, out var c)) return c;
        (Node3D, ModelData)? result = null;
        try
        {
            ModelData data = absPath.EndsWith(".b3d", StringComparison.OrdinalIgnoreCase) ? B3D.Load(absPath) : XFile.Load(absPath);
            result = (Build(data), data);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"Model load failed: {absPath}: {ex.Message}");
        }
        Cache[absPath] = result;
        return result;
    }

    public static Node3D Build(ModelData data)
    {
        var mats = new Material?[data.Materials.Count];
        for (int i = 0; i < mats.Length; i++) mats[i] = GetMaterial(data, data.Materials[i]);
        var root = BuildNode(data, data.Root, mats);
        root.Name = Path.GetFileNameWithoutExtension(data.SourcePath);
        return root;
    }

    // ---------------- transforms ----------------

    public static Vector3 Conv(NVec3 v) => new(v.X, v.Y, -v.Z);

    /// <summary>Blitz row-vector matrix to Godot transform (mirror-conjugated).</summary>
    public static Transform3D Conv(System.Numerics.Matrix4x4 m)
    {
        var bx = new Vector3(m.M11, m.M12, -m.M13);
        var by = new Vector3(m.M21, m.M22, -m.M23);
        var bz = -new Vector3(m.M31, m.M32, -m.M33);
        return new Transform3D(new Basis(bx, by, bz), new Vector3(m.M41, m.M42, -m.M43));
    }

    /// <summary>Blitz RotateEntity pitch/yaw/roll (degrees, YXZ order) to a Godot basis.</summary>
    public static Basis BlitzEuler(float pitch, float yaw, float roll) =>
        Basis.FromEuler(new Vector3(Mathf.DegToRad(-pitch), Mathf.DegToRad(yaw), Mathf.DegToRad(roll)), EulerOrder.Yxz);

    // ---------------- nodes / meshes ----------------

    static Node3D BuildNode(ModelData data, ModelNode n, Material?[] mats)
    {
        Node3D node = n.Mesh != null && n.Mesh.Surfaces.Count > 0
            ? new MeshInstance3D { Mesh = BuildMesh(n.Mesh, mats) }
            : new Node3D();
        node.Name = string.IsNullOrEmpty(n.Name) ? "node" : n.Name.Replace(":", "_").Replace("/", "_").Replace("@", "_");
        node.Transform = Conv(n.Local);
        if (n.BoneWeights != null) node.SetMeta("bone", true);
        foreach (var c in n.Children) node.AddChild(BuildNode(data, c, mats));
        return node;
    }

    static ArrayMesh BuildMesh(ModelMesh m, Material?[] mats)
    {
        var am = new ArrayMesh();
        foreach (var s in m.Surfaces)
        {
            if (s.Indices.Count < 3) continue;
            // Each surface gets its own compact vertex set.
            var remap = new Dictionary<int, int>();
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var col = new List<Color>();
            var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var idx = new List<int>(s.Indices.Count);
            foreach (int i in s.Indices)
            {
                if (!remap.TryGetValue(i, out int j))
                {
                    j = pos.Count; remap[i] = j;
                    pos.Add(Conv(m.Positions[i]));
                    if (m.Normals != null) nrm.Add(Conv(m.Normals[i]));
                    if (m.Colors != null) { var c = m.Colors[i]; col.Add(new Color(c.X, c.Y, c.Z, c.W)); }
                    uv.Add(m.TexCoords.Count > 0 ? ToG(m.TexCoords[0][i]) : Vector2.Zero);
                    if (m.TexCoords.Count > 1) uv2.Add(ToG(m.TexCoords[1][i]));
                }
                idx.Add(j);
            }
            if (m.Normals == null) nrm = SmoothNormals(pos, idx);

            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = pos.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = nrm.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            if (uv2.Count > 0) arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
            if (col.Count > 0) arrays[(int)Mesh.ArrayType.Color] = col.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
            am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            var mat = s.MaterialId >= 0 && s.MaterialId < mats.Length ? mats[s.MaterialId] : null;
            am.SurfaceSetMaterial(am.GetSurfaceCount() - 1, mat ?? DefaultMaterial);
        }
        return am;
    }

    static Vector2 ToG(NVec2 v) => new(v.X, v.Y);

    /// <summary>Area-weighted smooth normals. Godot's front face for our (kept) Blitz winding
    /// points along (b - a) x (c - a) negated; verified against b3d files that carry normals.</summary>
    static List<Vector3> SmoothNormals(List<Vector3> pos, List<int> idx)
    {
        var n = new Vector3[pos.Count];
        for (int t = 0; t + 2 < idx.Count; t += 3)
        {
            Vector3 a = pos[idx[t]], b = pos[idx[t + 1]], c = pos[idx[t + 2]];
            var f = (c - a).Cross(b - a);
            n[idx[t]] += f; n[idx[t + 1]] += f; n[idx[t + 2]] += f;
        }
        var list = new List<Vector3>(n.Length);
        foreach (var v in n) list.Add(v.LengthSquared() > 1e-12f ? v.Normalized() : Vector3.Up);
        return list;
    }

    // ---------------- materials ----------------

    static StandardMaterial3D? _default;
    static StandardMaterial3D DefaultMaterial => _default ??= new StandardMaterial3D { AlbedoColor = Colors.White };

    static Material? GetMaterial(ModelData data, ModelMaterial mm)
    {
        // Resolve texture layers.
        var layers = new List<(ModelTexture tex, Texture2D? img, string path)>();
        foreach (int id in mm.TextureIds)
        {
            if (id < 0 || id >= data.Textures.Count) continue;
            var t = data.Textures[id];
            var p = data.ResolveTexture(t.File);
            layers.Add((t, p == null ? null : TextureCache.Load(p), p ?? ""));
        }

        string key = $"{mm.Color}|{mm.Blend}|{mm.Fx}|" + string.Join("|", layers.ConvertAll(l => $"{l.path}:{l.tex.Flags}:{l.tex.Blend}"));
        if (Materials.TryGetValue(key, out var cached)) return cached;

        Material result;
        int lm = layers.FindIndex(l => RMeshSurface.IsLightmapName(l.tex.File));
        if (lm >= 0 && layers.Count >= 2)
        {
            // Baked set pieces (*_hb.b3d etc.) use the same lightmap blending as rmesh rooms.
            var diff = layers[lm == 0 ? 1 : 0];
            var sm = new ShaderMaterial { Shader = _lightmapShader ??= GD.Load<Shader>("res://shaders/rmesh_lightmapped.gdshader") };
            sm.SetShaderParameter("lightmap_tex", layers[lm].img ?? TextureCache.White);
            sm.SetShaderParameter("diffuse_tex", diff.img ?? TextureCache.White);
            sm.SetShaderParameter("has_lightmap", layers[lm].img != null);
            sm.SetShaderParameter("diffuse_mul", 2f);
            result = sm;
        }
        else
        {
            var m = new StandardMaterial3D
            {
                AlbedoColor = new Color(mm.Color.X, mm.Color.Y, mm.Color.Z, mm.Color.W),
                Roughness = 1f - Mathf.Clamp(mm.Shininess, 0f, 1f) * 0.5f,
                SpecularMode = mm.Shininess > 0 ? BaseMaterial3D.SpecularModeEnum.SchlickGgx : BaseMaterial3D.SpecularModeEnum.Disabled,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            };
            if (layers.Count > 0 && layers[0].img != null) m.AlbedoTexture = layers[0].img;
            if ((mm.Fx & 1) != 0) m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            if ((mm.Fx & 2) != 0) m.VertexColorUseAsAlbedo = true;
            if ((mm.Fx & 16) != 0) m.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            if ((mm.Fx & 8) != 0) m.DisableFog = true;
            int flags = layers.Count > 0 ? layers[0].tex.Flags : 0;
            if ((flags & 4) != 0) { m.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor; m.AlphaScissorThreshold = 0.5f; }
            else if ((flags & 2) != 0 || mm.Color.W < 0.999f || (mm.Fx & 32) != 0) m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            if (mm.Blend == 3) { m.BlendMode = BaseMaterial3D.BlendModeEnum.Add; m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; }
            result = m;
        }
        Materials[key] = result;
        return result;
    }

    /// <summary>Appends every triangle under <paramref name="node"/> to a face list, in the space of
    /// <paramref name="relativeTo"/>. Used to bake prop collision into the room's static body.</summary>
    public static void AppendCollisionFaces(Node3D node, Transform3D toRoom, List<Vector3> faces)
    {
        var xf = toRoom;
        if (node is MeshInstance3D mi && mi.Mesh is ArrayMesh am)
        {
            for (int s = 0; s < am.GetSurfaceCount(); s++)
            {
                var arr = am.SurfaceGetArrays(s);
                var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var idx = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
                foreach (int i in idx) faces.Add(xf * v[i]);
            }
        }
        foreach (var c in node.GetChildren())
            if (c is Node3D n3) AppendCollisionFaces(n3, xf * n3.Transform, faces);
    }
}
