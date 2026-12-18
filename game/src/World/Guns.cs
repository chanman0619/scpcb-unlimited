using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// Firearms (user design 2026-12-09): the P90 that guards and MTF carry is a real item. NPCs that hold one
/// shoot with it, and anyone can pick one up (looting a body, or off the floor), the player included.
/// The model is the P90 that is already part of CB's guard/MTF meshes (the surface textured
/// MTF_P90_diffuse02), cut out in bind pose and re-centred so the barrel points along -Z.
/// Item state: Data.State = rounds in the magazine, Data.State2 = spare rounds.
/// </summary>
public static class Guns
{
    public const string P90 = "p90";
    public const int P90Mag = 50;
    public const string P90Name = "P90";

    public static bool IsGun(string? tempName) => tempName == P90;
    /// <summary>A spare P90 magazine (Data.State = the rounds in it): ammunition for whoever has a P90 (user 2026-12-11).</summary>
    public const string Mag = "p90mag", MagName = "P90 Magazine";
    public static bool IsMag(string? tempName) => tempName == Mag;
    /// <summary>A bandolier (user 2026-12-17: "in armory's put a bandolier item that can be used to store ammo types inside
    /// of it. it should be a 2x3 inventory space"): six pouches for ammunition and nothing else. Reloading draws on it.</summary>
    public const string Bandolier = "bandolier", BandolierName = "Bandolier";
    /// <summary>Ammunition of any kind: P90 magazines and tranquilizer darts.</summary>
    public static bool IsAmmo(string? tempName) => tempName is Mag or "dart027";
    /// <summary>Empties the fullest magazine in these items into the gun's spare rounds; true if there was one.</summary>
    public static bool TakeMag(ItemNode gun, System.Collections.Generic.IList<ItemNode?> items, System.Action<ItemNode> remove)
    {
        ItemNode? best = null;
        foreach (var i in items) if (i != null && IsMag(i.Data.TempName) && i.Data.State > 0 && (best == null || i.Data.State > best.Data.State)) best = i;
        if (best == null) return false;
        gun.Data.State2 += best.Data.State;
        remove(best);
        return true;
    }

    /// <summary>Damage of one P90 round to a person (100 health).</summary>
    public static float RoundDamage() => 20 + (float)System.Random.Shared.NextDouble() * 10;

    static bool _registered;
    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        Sim.Items.ItemTemplates.Register(P90Name, P90, "annexgen:p90", "annexgen:icon:p90", "", 1f / Units.BlitzToMeters).Snd(2);
        Sim.Items.ItemTemplates.Register(MagName, Mag, "annexgen:p90mag", "annexgen:icon:p90mag", "", 1f / Units.BlitzToMeters).Snd(2);
        Sim.Items.ItemTemplates.Register(BandolierName, Bandolier, "annexgen:bandolier", "annexgen:icon:bandolier", "", 1f / Units.BlitzToMeters).Snd(2);
    }

    // ---------------------------------------------------------------- the model

    static ArrayMesh? _mesh;
    static Material? _mat;
    /// <summary>The P90's texture (for the first-person view's own material).</summary>
    public static Texture2D? Texture { get { if (_mesh == null) Extract(); return (_mat as StandardMaterial3D)?.AlbedoTexture; } }
    /// <summary>The bare mesh (null if CB's model is missing).</summary>
    public static ArrayMesh? GunMesh { get { if (_mesh == null) Extract(); return _mesh; } }

    /// <summary>The P90 as a static mesh in metres: centred, barrel along -Z, top up. Null if the CB model is missing.</summary>
    public static MeshInstance3D? MakeMesh()
    {
        if (_mesh == null && !Extract()) return null;
        var mi = new MeshInstance3D { Mesh = _mesh, Name = "P90" };
        if (_mat != null) mi.MaterialOverride = _mat;
        return mi;
    }

    /// <summary>Item / icon model: the mesh under a root node (annexgen:p90).</summary>
    public static Node3D MakeItem()
    {
        var root = new Node3D { Name = "p90" };
        if (MakeMesh() is { } m) root.AddChild(m);
        return root;
    }

    /// <summary>The surface index of the P90 on a guard/MTF mesh instance (to hide it when the gun is taken).</summary>
    public static int SurfaceOn(MeshInstance3D mi)
    {
        if (mi.Mesh == null) return -1;
        for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            if (IsP90Material(mi.GetActiveMaterial(s))) return s;
        return -1;
    }

    static bool IsP90Material(Material? m) =>
        m is StandardMaterial3D sm && sm.AlbedoTexture?.ResourceName?.Contains("P90", System.StringComparison.OrdinalIgnoreCase) == true;

    static bool Extract()
    {
        var path = GamePaths.Resolve(@"GFX\npcs\MTF2.b3d");
        var inst = ModelBuilder.Instantiate(path);
        if (inst == null) { GD.PushWarning("Guns: MTF2.b3d not found, no P90 model"); return false; }
        try
        {
            var meshes = new List<MeshInstance3D>();
            void Collect(Node n) { if (n is MeshInstance3D m) meshes.Add(m); foreach (var c in n.GetChildren()) Collect(c); }
            Collect(inst);
            foreach (var mi in meshes)
            {
                if (mi.Mesh == null) continue;
                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                {
                    var mat = mi.GetActiveMaterial(s);
                    if (!IsP90Material(mat)) continue;
                    var arrays = mi.Mesh.SurfaceGetArrays(s);
                    var verts = (Vector3[])arrays[(int)Mesh.ArrayType.Vertex];
                    var norms = arrays[(int)Mesh.ArrayType.Normal].VariantType == Variant.Type.Nil ? null : (Vector3[])arrays[(int)Mesh.ArrayType.Normal];
                    var uvs = arrays[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.Nil ? null : (Vector2[])arrays[(int)Mesh.ArrayType.TexUV];
                    var idx = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil ? null : (int[])arrays[(int)Mesh.ArrayType.Index];
                    // the mesh node's transform within the model (scale etc.)
                    var t = Transform3D.Identity;
                    for (Node? c = mi; c != null && c != inst; c = c.GetParent()) if (c is Node3D n3) t = n3.Transform * t;
                    var pts = verts.Select(v => t * v).ToArray();
                    // only the vertices the surface's triangles use
                    var used = idx != null ? idx.Distinct().ToArray() : Enumerable.Range(0, pts.Length).ToArray();
                    var usedSet = new HashSet<int>(used);
                    var box = new Aabb(pts[used[0]], Vector3.Zero);
                    foreach (var u in used) box = box.Expand(pts[u]);
                    // orient: the principal axis of the vertices (the gun is held at an angle in the bind pose)
                    // becomes Z; first yaw from the XZ spread, then pitch from the YZ spread
                    var size = box.Size;
                    var centre = Vector3.Zero;
                    foreach (var u in used) centre += pts[u];
                    centre /= used.Length;
                    float Angle(System.Func<Vector3, float> fa, System.Func<Vector3, float> fb, Vector3[] src)
                    {
                        float saa = 0, sbb = 0, sab = 0;
                        foreach (var u in used) { var q = src[u]; float x = fa(q), y = fb(q); saa += x * x; sbb += y * y; sab += x * y; }
                        return 0.5f * Mathf.Atan2(2 * sab, saa - sbb); // angle of the major axis from the a axis
                    }
                    var c0 = pts.Select(q => q - centre).ToArray();
                    float yaw = Angle(q => q.Z, q => q.X, c0);          // major axis angle from +Z toward +X
                    Basis rot = new Basis(Vector3.Up, -yaw);
                    var c1 = c0.Select(q => rot * q).ToArray();
                    float pitch = Angle(q => q.Z, q => q.Y, c1);        // from +Z toward +Y
                    rot = new Basis(Vector3.Right, pitch) * rot;
                    var outV = c0.Select(q => rot * q).ToArray();
                    // roll: a P90 is taller than wide, so the larger cross spread is Y
                    float sx = used.Sum(i => outV[i].X * outV[i].X), sy = used.Sum(i => outV[i].Y * outV[i].Y);
                    if (sx > sy) { var r90 = new Basis(Vector3.Back, Mathf.Pi / 2); rot = r90 * rot; outV = outV.Select(v => r90 * v).ToArray(); }
                    // muzzle end: the slimmer end of the barrel axis (fewer vertices beyond 35% of the length)
                    float len = outV.Where((_, i) => usedSet.Contains(i)).Max(v => Mathf.Abs(v.Z));
                    int front = used.Count(i => outV[i].Z < -len * 0.35f), back = used.Count(i => outV[i].Z > len * 0.35f);
                    if (front > back) { var flip = new Basis(Vector3.Up, Mathf.Pi); rot = flip * rot; outV = outV.Select(v => flip * v).ToArray(); }
                    // scale to a real P90 (about 0.5 m long)
                    float scale = 0.5f / Mathf.Max(0.001f, len * 2);
                    outV = outV.Select(v => v * scale).ToArray();
                    var outN = norms?.Select(nv => (rot * (t.Basis * nv)).Normalized()).ToArray();
                    var a = new Godot.Collections.Array();
                    a.Resize((int)Mesh.ArrayType.Max);
                    a[(int)Mesh.ArrayType.Vertex] = outV;
                    if (outN != null) a[(int)Mesh.ArrayType.Normal] = outN;
                    if (uvs != null) a[(int)Mesh.ArrayType.TexUV] = uvs;
                    if (idx != null) a[(int)Mesh.ArrayType.Index] = idx;
                    _mesh = new ArrayMesh();
                    _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
                    if (mat is StandardMaterial3D std)
                    {
                        var m2 = (StandardMaterial3D)std.Duplicate();
                        m2.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                        _mat = m2;
                    }
                    if (System.Array.IndexOf(CmdArgs.All, "--gunprofile") >= 0)
                        for (float z0 = -0.25f; z0 < 0.25f; z0 += 0.025f)
                        {
                            var sl = used.Select(i => outV[i]).Where(v => v.Z >= z0 && v.Z < z0 + 0.025f).ToList();
                            if (sl.Count > 0) GD.Print($"gunprofile z {z0:0.000}: y {sl.Min(v => v.Y):0.000}..{sl.Max(v => v.Y):0.000} x {sl.Min(v => v.X):0.000}..{sl.Max(v => v.X):0.000} n {sl.Count}");
                        }
                    GD.Print($"Guns: P90 extracted ({used.Length} verts, {(idx?.Length ?? 0) / 3} tris, raw size {size}, yaw {Mathf.RadToDeg(yaw):0} pitch {Mathf.RadToDeg(pitch):0}, front/back {front}/{back})");
                    return true;
                }
            }
            foreach (var dm in meshes)
                if (dm.Mesh != null)
                    for (int s = 0; s < dm.Mesh.GetSurfaceCount(); s++)
                        GD.Print($"Guns: {dm.Name} surface {s}: {dm.GetActiveMaterial(s)?.GetType().Name} tex '{(dm.GetActiveMaterial(s) as StandardMaterial3D)?.AlbedoTexture?.ResourceName}' path '{(dm.GetActiveMaterial(s) as StandardMaterial3D)?.AlbedoTexture?.ResourcePath}'");
            GD.PushWarning("Guns: no P90 surface found in MTF2.b3d");
            return false;
        }
        finally { inst.Free(); }
    }
}
