using System.Collections.Generic;
using Godot;

namespace ScpcbD.World;

/// <summary>
/// Co-op: meshes, collision shapes and textures loaded from the game's own files carry where they came from (a "cbsrc"
/// meta: "m:" a model, "mm:" a merged model, "r:" a room mesh, "t:" a texture, then the file and the piece). A prop
/// sent to a joined player (EventPropSync) goes as those names - their machine has the same files - not as megabytes of
/// vertices and pixels.
/// </summary>
public static class NetAssets
{
    static readonly Dictionary<string, Resource> _byTag = new();
    public const string Meta = "cbsrc";

    public static void Tag(Resource? r, string tag)
    {
        if (r == null) return;
        if (!r.HasMeta(Meta)) r.SetMeta(Meta, tag);
        _byTag[tag] = r;
    }

    /// <summary>Every mesh and collision shape under a freshly built model, in tree order.</summary>
    public static void TagTree(Node root, string prefix)
    {
        int m = 0, s = 0;
        void Walk(Node n)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null) Tag(mi.Mesh, $"{prefix}|m{m++}");
            if (n is CollisionShape3D cs && cs.Shape != null) Tag(cs.Shape, $"{prefix}|s{s++}");
            foreach (var c in n.GetChildren()) Walk(c);
        }
        Walk(root);
    }

    public static string? TagOf(Resource? r) => r != null && r.HasMeta(Meta) ? r.GetMeta(Meta).AsString() : null;

    /// <summary>The resource a tag names, loading its file here if this machine hasn't yet.</summary>
    public static Resource? Find(string tag)
    {
        if (_byTag.TryGetValue(tag, out var r) && GodotObject.IsInstanceValid(r)) return r;
        int bar = tag.LastIndexOf('|');
        string kind = tag[..tag.IndexOf(':')], path = bar > 0 ? tag[(kind.Length + 1)..bar] : tag[(kind.Length + 1)..];
        try
        {
            switch (kind)
            {
                case "m": ModelBuilder.Instantiate(path)?.Free(); break;
                case "mm": ModelBuilder.InstantiateMerged(path)?.Free(); break;
                case "r": if (System.IO.File.Exists(path)) RMeshBuilder.Build(ScpcbD.Formats.RMesh.Load(path), path, "netasset").Free(); break;
                case "t": TextureCache.Load(path); break;
                case "g": ScpcbD.Annex.Scp068.NetKit(path); break;   // (made by the game's own code, the same on every machine)
                case "s031": ScpcbD.Annex.Sculpt031.Mesh(path); break;
                case "ft": ForestBuilder.TileMeshTagged(path); break;
                case "tm": { var k = tag[(bar + 1)..].Split(','); TextureCache.LoadMasked(path, byte.Parse(k[0]), byte.Parse(k[1]), byte.Parse(k[2])); break; }
            }
        }
        catch (System.Exception ex) { GD.PushWarning($"[netassets] {tag}: {ex.Message}"); }
        return _byTag.TryGetValue(tag, out r) && GodotObject.IsInstanceValid(r) ? r : null;
    }

    /// <summary>Host, on a copy about to be packed: tagged resources out, their names in.</summary>
    public static void Strip(Node n)
    {
        if (n is MeshInstance3D mi)
        {
            if (TagOf(mi.Mesh) is { } t) { mi.SetMeta(Sn.Of("netmesh"), t); mi.Mesh = null; }
            else if (mi.Mesh is PrimitiveMesh pm && StripMat(pm.Material) is { } pmm) { var pc = (PrimitiveMesh)pm.Duplicate(); pc.Material = pmm; mi.Mesh = pc; }
            if (StripMat(mi.MaterialOverride) is { } mo) mi.MaterialOverride = mo;
            if (mi.Mesh != null) for (int i = 0; i < mi.GetSurfaceOverrideMaterialCount(); i++)
                if (StripMat(mi.GetSurfaceOverrideMaterial(i)) is { } so) mi.SetSurfaceOverrideMaterial(i, so);
        }
        if (n is MultiMeshInstance3D mmi && mmi.Multimesh is { } mm && TagOf(mm.Mesh) is { } mmt)
        { var c = (MultiMesh)mm.Duplicate(); c.Mesh = null; c.SetMeta(Sn.Of("netmesh"), mmt); mmi.Multimesh = c; }
        if (n is GeometryInstance3D gi && n is not MeshInstance3D && StripMat(gi.MaterialOverride) is { } gmo) gi.MaterialOverride = gmo;
        if (n is CollisionShape3D cs && TagOf(cs.Shape) is { } st) { cs.SetMeta(Sn.Of("netshape"), st); cs.Shape = null; }
        if (n is Sprite3D sp && TagOf(sp.Texture) is { } spt) { sp.SetMeta(Sn.Of("nettex"), spt); sp.Texture = null; }
        foreach (var c in n.GetChildren()) Strip(c);
    }

    /// <summary>A copy of a material with its game texture(s) taken out and named instead; null if it has none.</summary>
    static Material? StripMat(Material? m)
    {
        if (m is not BaseMaterial3D bm) return null;
        string? a = TagOf(bm.AlbedoTexture), e = TagOf(bm.EmissionTexture), nm = TagOf(bm.NormalTexture);
        if (a == null && e == null && nm == null) return null;
        var c = (BaseMaterial3D)bm.Duplicate();
        if (a != null) { c.AlbedoTexture = null; c.SetMeta(Sn.Of("nettex"), a); }
        if (e != null) { c.EmissionTexture = null; c.SetMeta(Sn.Of("netemit"), e); }
        if (nm != null) { c.NormalTexture = null; c.SetMeta(Sn.Of("netnorm"), nm); }
        return c;
    }
    static int RestoreMat(Material? m)
    {
        if (m is not BaseMaterial3D bm) return 0;
        int miss = 0;
        if (bm.HasMeta(Sn.Of("nettex"))) { if (Find(bm.GetMeta(Sn.Of("nettex")).AsString()) is Texture2D t) bm.AlbedoTexture = t; else miss++; }
        if (bm.HasMeta(Sn.Of("netemit"))) { if (Find(bm.GetMeta(Sn.Of("netemit")).AsString()) is Texture2D t) bm.EmissionTexture = t; else miss++; }
        if (bm.HasMeta(Sn.Of("netnorm"))) { if (Find(bm.GetMeta(Sn.Of("netnorm")).AsString()) is Texture2D t) bm.NormalTexture = t; else miss++; }
        return miss;
    }

    /// <summary>Joined player, on an unpacked prop: the named resources back in, from this machine's own files.</summary>
    public static int Restore(Node n)
    {
        int missing = 0;
        if (n.HasMeta(Sn.Of("netmesh"))) { if (Find(n.GetMeta(Sn.Of("netmesh")).AsString()) is Mesh m && n is MeshInstance3D mi) mi.Mesh = m; else missing++; }
        if (n is GeometryInstance3D gi) missing += RestoreMat(gi.MaterialOverride);
        if (n is MeshInstance3D mo)
        {
            if (mo.Mesh is PrimitiveMesh pm) missing += RestoreMat(pm.Material);
            if (mo.Mesh != null) for (int i = 0; i < mo.GetSurfaceOverrideMaterialCount(); i++) missing += RestoreMat(mo.GetSurfaceOverrideMaterial(i));
        }
        if (n is MultiMeshInstance3D mmi && mmi.Multimesh is { } mm && mm.HasMeta(Sn.Of("netmesh")))
        { if (Find(mm.GetMeta(Sn.Of("netmesh")).AsString()) is Mesh m2) mm.Mesh = m2; else missing++; }
        if (n.HasMeta(Sn.Of("netshape"))) { if (Find(n.GetMeta(Sn.Of("netshape")).AsString()) is Shape3D s && n is CollisionShape3D cs) cs.Shape = s; else missing++; }
        if (n is Sprite3D sp && n.HasMeta(Sn.Of("nettex"))) { if (Find(n.GetMeta(Sn.Of("nettex")).AsString()) is Texture2D t) sp.Texture = t; else missing++; }
        foreach (var c in n.GetChildren()) missing += Restore(c);
        return missing;
    }
}
