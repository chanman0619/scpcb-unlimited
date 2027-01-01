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
/// Skinned .b3d meshes (a mesh node whose descendants carry BONE weights) get a Skeleton3D built
/// from those descendants and a Skin of their inverse rest poses; <see cref="ModelAnimator"/>
/// poses the skeleton from the KEYS (CB's SetAnimTime / Animate).
/// </summary>
public static class ModelBuilder
{
    static readonly Dictionary<string, (Node3D proto, ModelData data)?> Cache = new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, Material> Materials = new();
    static Shader? _lightmapShader;

    /// <summary>Loads (cached) and returns a new instance, or null if the file can't be loaded.</summary>
    /// <summary>Models the SCP annex builds in code: paths containing "annexgen:name" (see src/Annex/AnnexModels).</summary>
    public static System.Func<string, Node3D?>? Procedural;

    public static Node3D? Instantiate(string absPath)
    {
        int ag = absPath.IndexOf("annexgen:", StringComparison.Ordinal);
        if (ag >= 0) return Procedural?.Invoke(absPath[(ag + 9)..]);
        var swI = System.Diagnostics.Stopwatch.StartNew();
        var entry = Load(absPath);
        long tl = swI.ElapsedMilliseconds;
        var r = entry == null ? null : (Node3D)entry.Value.proto.Duplicate();
        if (ModelLog && swI.ElapsedMilliseconds > 20) GD.Print($"[model] instantiate {Path.GetFileName(absPath)}: load {tl} ms, duplicate {swI.ElapsedMilliseconds - tl} ms");
        return r;
    }

    public static ModelData? GetData(string absPath) => Load(absPath)?.data;

    static readonly Dictionary<string, Node3D?> MergedCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Instantiate, with all the model's mesh pieces merged into one mesh (one surface per material).
    /// For static models placed many times, e.g. doors: CB's .x door models load as ~50 mesh nodes
    /// each, which made the multi-zone map's doors 63,000 nodes. Hidden pieces go in a separate hidden
    /// mesh (collision is still built from both). Skinned models are returned unmerged.
    /// </summary>
    public static Node3D? InstantiateMerged(string absPath)
    {
        if (!MergedCache.TryGetValue(absPath, out var proto))
        {
            var src = Instantiate(absPath);
            proto = src == null ? null : Merge(src);
            if (src != null && proto != src) src.Free();
            if (proto != null && proto != src) NetAssets.TagTree(proto, "mm:" + absPath);
            MergedCache[absPath] = proto;
        }
        return proto == null ? null : CloneMerged(proto);
    }

    static readonly Dictionary<Node3D, bool> PlainMerged = new();

    /// <summary>A copy of a merged model. Merge's own output (a Node3D holding one or two MeshInstance3Ds that share
    /// the mesh) is rebuilt directly: Duplicate() cost ~0.1 ms a model, and the doors alone take ~9,000 (load time,
    /// 2026-12-19). Anything else (a skinned model Merge left alone) is duplicated as before.</summary>
    static Node3D CloneMerged(Node3D proto)
    {
        if (!PlainMerged.TryGetValue(proto, out bool plain))
        {
            plain = proto.GetType() == typeof(Node3D) && proto.GetMetaList().Count == 0 && proto.GetGroups().Count == 0;
            foreach (var c in proto.GetChildren())
                plain &= c.GetType() == typeof(MeshInstance3D) && c.GetChildCount() == 0 && c.GetMetaList().Count == 0 && c.GetGroups().Count == 0
                    && c is MeshInstance3D m && m.MaterialOverride == null && m.Transform == Transform3D.Identity;
            PlainMerged[proto] = plain;
        }
        if (!plain) return (Node3D)proto.Duplicate();
        var root = new Node3D { Name = proto.Name, Transform = proto.Transform, Visible = proto.Visible };
        foreach (var c in proto.GetChildren())
        {
            var m = (MeshInstance3D)c;
            root.AddChild(new MeshInstance3D { Name = m.Name, Mesh = m.Mesh, Visible = m.Visible });
        }
        return root;
    }

    static Node3D Merge(Node3D src)
    {
        if (src.FindChildren("*", "Skeleton3D", true, false).Count > 0) return src;
        var shown = new Dictionary<(Material, long), SurfaceTool>();
        var hidden = new Dictionary<(Material, long), SurfaceTool>();
        void Walk(Node n, Transform3D t, bool vis)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                {
                    if (mi.Mesh is ArrayMesh pm && pm.SurfaceGetPrimitiveType(s) != Mesh.PrimitiveType.Triangles) continue;
                    var mat = mi.GetSurfaceOverrideMaterial(s) ?? mi.MaterialOverride ?? mi.Mesh.SurfaceGetMaterial(s) ?? DefaultMaterial;
                    long fmt = mi.Mesh is ArrayMesh am ? (long)am.SurfaceGetFormat(s) & 0xFF : 0;
                    var into = vis ? shown : hidden;
                    if (!into.TryGetValue((mat, fmt), out var st)) { st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); into[(mat, fmt)] = st; }
                    st.AppendFrom(mi.Mesh, s, t);
                }
            foreach (var c in n.GetChildren())
                if (c is Node3D c3) Walk(c3, t * c3.Transform, vis && c3.Visible);
        }
        Walk(src, Transform3D.Identity, true);
        var root = new Node3D { Name = src.Name, Transform = src.Transform, Visible = src.Visible };
        MeshInstance3D? Build(Dictionary<(Material, long), SurfaceTool> groups, string name)
        {
            if (groups.Count == 0) return null;
            var mesh = new ArrayMesh();
            var parts = new List<Unfight.Part>(); var back = new List<(Material mat, Func<Godot.Collections.Array> of)>();
            foreach (var ((mat, _), st) in groups) { st.Index(); parts.Add(Unfight.From(st.CommitToArrays(), mat, out var of)); back.Add((mat, of)); }
            Unfight.Run(parts, RMesh.RoomScale * ScpcbD.Core.Units.BlitzToMeters);   // (CB's own units: placed at the rooms' scale)
            foreach (var (mat, of) in back) { mesh.AddArrays(Mesh.PrimitiveType.Triangles, of()); mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, mat); }
            return new MeshInstance3D { Name = name, Mesh = mesh };
        }
        if (Build(shown, "Mesh") is { } a) root.AddChild(a);
        if (Build(hidden, "Hidden") is { } h) { h.Visible = false; root.AddChild(h); }
        return root;
    }

    static readonly bool ModelLog = System.Environment.GetEnvironmentVariable("MODELLOG") == "1";
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Threading.Tasks.Task<ModelData>> Prefetched = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Parses models on worker threads ahead of their first use (load time, 2026-12-18): SCP-096's model
    /// took ~300 ms on the first physics frame. Only the file parse runs off the main thread; the Godot nodes are
    /// still built on first use.</summary>
    public static void Prefetch(params string[] absPaths)
    {
        foreach (var p in absPaths)
            if (!Cache.ContainsKey(p)) Prefetched.GetOrAdd(p, k => System.Threading.Tasks.Task.Run(() => ParseFile(k)));
    }

    static ModelData ParseFile(string absPath) => absPath.EndsWith(".b3d", StringComparison.OrdinalIgnoreCase) ? B3D.Load(absPath) : XFile.Load(absPath);

    static ModelData Parse(string absPath)
    {
        if (Prefetched.TryRemove(absPath, out var t)) { try { return t.Result; } catch { } }
        return ParseFile(absPath);
    }

    static (Node3D proto, ModelData data)? Load(string absPath)
    {
        if (Cache.TryGetValue(absPath, out var c)) return c;
        (Node3D, ModelData)? result = null;
        try
        {
            var swM = System.Diagnostics.Stopwatch.StartNew();
            ModelData data = Parse(absPath);
            long tParse = swM.ElapsedMilliseconds;
            result = (Build(data), data);
            NetAssets.TagTree(result.Value.Item1, "m:" + absPath);   // (co-op: a prop sends this name, not the mesh)
            if (ModelLog && swM.ElapsedMilliseconds > 20) GD.Print($"[model] {Path.GetFileName(absPath)}: parse {tParse} ms, build {swM.ElapsedMilliseconds - tParse} ms");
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

    /// <summary>Bones of a skinned mesh node: all its descendants, depth-first pre-order, with the
    /// index of each one's parent bone (-1 for children of the mesh node).</summary>
    public static List<(ModelNode node, int parent)> CollectBones(ModelNode meshNode)
    {
        var list = new List<(ModelNode, int)>();
        void Walk(ModelNode n, int parent)
        {
            foreach (var c in n.Children) { int idx = list.Count; list.Add((c, parent)); Walk(c, idx); }
        }
        Walk(meshNode, -1);
        return list;
    }

    static bool IsSkinned(ModelNode n)
    {
        if (n.Mesh == null) return false;
        bool any = false;
        void Walk(ModelNode m) { foreach (var c in m.Children) { if (c.BoneWeights != null && c.BoneWeights.Count > 0) any = true; Walk(c); } }
        Walk(n);
        return any;
    }

    static Node3D BuildNode(ModelData data, ModelNode n, Material?[] mats)
    {
        if (n.Mesh != null && n.Mesh.Surfaces.Count > 0 && IsSkinned(n)) return BuildSkinned(data, n, mats);
        Node3D node = n.Mesh != null && n.Mesh.Surfaces.Count > 0
            ? new MeshInstance3D { Mesh = BuildMesh(n.Mesh, mats) }
            : new Node3D();
        node.Name = string.IsNullOrEmpty(n.Name) ? "node" : n.Name.Replace(":", "_").Replace("/", "_").Replace("@", "_");
        node.Transform = Conv(n.Local);
        if (n.BoneWeights != null) node.SetMeta(Sn.Of("bone"), true);
        foreach (var c in n.Children) node.AddChild(BuildNode(data, c, mats));
        return node;
    }

    static MeshInstance3D BuildSkinned(ModelData data, ModelNode n, Material?[] mats)
    {
        var bones = CollectBones(n);
        // Per-vertex influences, strongest four, normalised.
        int vc = n.Mesh!.Positions.Count;
        var infl = new List<(int bone, float w)>[vc];
        for (int b = 0; b < bones.Count; b++)
            if (bones[b].node.BoneWeights is { } ws)
                foreach (var (vi, w) in ws)
                    if (vi >= 0 && vi < vc && w > 0) (infl[vi] ??= new()).Add((b, w));
        var boneIdx = new int[vc * 4];
        var weights = new float[vc * 4];
        for (int v = 0; v < vc; v++)
        {
            var l = infl[v];
            if (l == null) { weights[v * 4] = 1; continue; } // unweighted: follow the first bone
            l.Sort((a, c) => c.w.CompareTo(a.w));
            float sum = 0;
            for (int k = 0; k < 4 && k < l.Count; k++) sum += l[k].w;
            for (int k = 0; k < 4 && k < l.Count; k++) { boneIdx[v * 4 + k] = l[k].bone; weights[v * 4 + k] = sum > 0 ? l[k].w / sum : 0; }
        }

        var mi = new MeshInstance3D { Mesh = BuildMesh(n.Mesh, mats, boneIdx, weights) };
        mi.Name = string.IsNullOrEmpty(n.Name) ? "mesh" : n.Name.Replace(":", "_").Replace("/", "_").Replace("@", "_");
        mi.Transform = Conv(n.Local);

        var sk = new Skeleton3D { Name = "Skeleton" };
        var skin = new Skin();
        var globals = new Transform3D[bones.Count];
        for (int b = 0; b < bones.Count; b++)
        {
            var (bn, parent) = bones[b];
            // a few models (the forest trees) repeat node names; Skeleton3D needs them unique
            string boneName = string.IsNullOrEmpty(bn.Name) ? $"bone{b}" : bn.Name;
            if (sk.FindBone(boneName) >= 0) boneName += $"#{b}";
            sk.AddBone(boneName);
            if (parent >= 0) sk.SetBoneParent(b, parent);
            var rest = Conv(bn.Local);
            sk.SetBoneRest(b, rest);
            sk.SetBonePosePosition(b, rest.Origin);
            sk.SetBonePoseRotation(b, rest.Basis.GetRotationQuaternion());
            sk.SetBonePoseScale(b, rest.Basis.Scale);
            globals[b] = parent >= 0 ? globals[parent] * rest : rest;
            skin.AddBind(b, globals[b].AffineInverse());
        }
        mi.AddChild(sk);
        mi.Skin = skin;
        mi.Skeleton = new NodePath("Skeleton");
        mi.SetMeta(Sn.Of("skinned"), true);
        return mi;
    }

    /// <summary>Each built mesh's surfaces (positions, indices) kept on the CPU, for collision faces: SurfaceGetArrays
    /// reads a mesh back from the GPU (the pocket dimension's throne room ~0.3 s; load time 2026-12-15).</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ArrayMesh, List<(Vector3[] v, int[] i)>> CpuSurfaces = new();
    internal static void LoadDone() => CpuSurfaces.Clear();

    static ArrayMesh BuildMesh(ModelMesh m, Material?[] mats, int[]? boneIdx = null, float[]? boneW = null)
    {
        var am = new ArrayMesh();
        foreach (var s in m.Surfaces)
        {
            if (s.Indices.Count < 3) continue;
            // Each surface gets its own compact vertex set.
            var remap = new Dictionary<int, int>();
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var col = new List<Color>();
            var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var idx = new List<int>(s.Indices.Count);
            var sb = new List<int>(); var sw = new List<float>();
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
                    if (boneIdx != null) for (int k = 0; k < 4; k++) { sb.Add(boneIdx[i * 4 + k]); sw.Add(boneW![i * 4 + k]); }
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
            if (boneIdx != null) { arrays[(int)Mesh.ArrayType.Bones] = sb.ToArray(); arrays[(int)Mesh.ArrayType.Weights] = sw.ToArray(); }
            am.AddArrays(Mesh.PrimitiveType.Triangles, arrays);
            CpuSurfaces.GetOrCreateValue(am).Add((pos.ToArray(), idx.ToArray()));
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
            sm.SetShaderParameter(Sn.Of("lightmap_tex"), layers[lm].img ?? TextureCache.White);
            sm.SetShaderParameter(Sn.Of("diffuse_tex"), diff.img ?? TextureCache.White);
            sm.SetShaderParameter(Sn.Of("has_lightmap"), layers[lm].img != null);
            sm.SetShaderParameter(Sn.Of("diffuse_mul"), 2f);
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
        if (node is MeshInstance3D mi && mi.Mesh is ArrayMesh am && CpuSurfaces.TryGetValue(am, out var cpu) && cpu.Count == am.GetSurfaceCount())
        {
            foreach (var (v, idx) in cpu) foreach (int i in idx) faces.Add(xf * v[i]);
        }
        else if (node is MeshInstance3D mi2 && mi2.Mesh is ArrayMesh gpuMesh)
        {
            // read back once and kept with the mesh (load time 2026-12-19: every placed prop read its merged mesh back)
            var got = new List<(Vector3[] v, int[] i)>();
            for (int s = 0; s < gpuMesh.GetSurfaceCount(); s++)
            {
                var arr = gpuMesh.SurfaceGetArrays(s);
                var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var idx = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
                got.Add((v, idx));
                foreach (int i in idx) faces.Add(xf * v[i]);
            }
            if (!CpuSurfaces.TryGetValue(gpuMesh, out _)) CpuSurfaces.Add(gpuMesh, got);
        }
        foreach (var c in node.GetChildren())
            if (c is Node3D n3) AppendCollisionFaces(n3, xf * n3.Transform, faces);
    }
}
