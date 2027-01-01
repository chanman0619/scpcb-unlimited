using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;

namespace ScpcbD.World;

/// <summary>
/// Builds a Godot node tree from a parsed <see cref="RMesh"/>:
///   Visual      MeshInstance3D, one surface per material (CB surfaces merged by texture pair)
///   Collision   StaticBody3D with the drawn opaque geometry plus the invisible collision mesh
///   Triggers    Area3D per named trigger box
///   Entities    Marker3D per point entity, with the original fields kept as metadata
/// RoomScale and the Blitz-to-Godot conversion are baked into the vertices, so the room root
/// carries only the placement transform (no scaled physics bodies).
/// </summary>
public static class RMeshBuilder
{
    static Shader? _opaqueShader, _alphaShader;
    static readonly Dictionary<string, Material> Materials = new();

    public static Node3D Build(RMesh mesh, string rmeshPath, string name)
    {
        string dir = Path.GetDirectoryName(rmeshPath)!;
        float s = RMesh.RoomScale;
        var root = new Node3D { Name = name };

        // ---- Visual geometry, grouped by material ----
        var __pm = ScpcbD.Core.LoadProf.T("RM.Mat");
        var groups = new Dictionary<string, (Material mat, bool alpha, List<RMeshSurface> surfs)>();
        foreach (var surf in mesh.Surfaces)
        {
            var (key, mat) = GetMaterial(surf, dir);
            if (!groups.TryGetValue(key, out var g))
                groups[key] = g = (mat, surf.IsAlpha, new List<RMeshSurface>());
            g.surfs.Add(surf);
        }

        __pm.Dispose(); var __pg = ScpcbD.Core.LoadProf.T("RM.Mesh");
        var arrayMesh = new ArrayMesh();
        var collisionFaces = new List<Vector3>();
        var made = new List<(Material mat, Unfight.Part p, List<Vector2> uv2, List<Color> col)>();
        foreach (var (_, (mat, alpha, surfs)) in groups)
        {
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>();
            var col = new List<Color>(); var idx = new List<int>();
            foreach (var surf in surfs)
            {
                int baseV = pos.Count;
                for (int v = 0; v < surf.Positions.Length; v++)
                {
                    pos.Add(Units.FromBlitz(surf.Positions[v], s));
                    uv.Add(new Vector2(surf.Uv0[v].X, surf.Uv0[v].Y));
                    uv2.Add(new Vector2(surf.Uv1[v].X, surf.Uv1[v].Y));
                    col.Add(Color.Color8(surf.Colors[v * 3], surf.Colors[v * 3 + 1], surf.Colors[v * 3 + 2]));
                }
                // Original index order is kept. Blitz/D3D front faces are clockwise in left-handed
                // space; the z mirror makes them counter-clockwise, and Godot's ArrayMesh treats
                // counter-clockwise as front-facing (verified visually on room2).
                for (int t = 0; t < surf.Indices.Length; t++)
                {
                    idx.Add(baseV + surf.Indices[t]);
                    if (!alpha) collisionFaces.Add(pos[baseV + surf.Indices[t]]);
                }
            }
            if (idx.Count == 0) continue;
            var part = new Unfight.Part { V = pos, UV = uv, I = idx, Mat = mat, Clear = alpha, Copy = k => { pos.Add(pos[k]); uv.Add(uv[k]); uv2.Add(uv2[k]); col.Add(col[k]); } }; made.Add((mat, part, uv2, col));
        }
        Unfight.Run(made.ConvertAll(m => m.p));
        foreach (var (mat, p, uv2, col) in made)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = p.V.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = p.UV!.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = col.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = p.I!.ToArray();
            arrayMesh.AddArrays(Mesh.PrimitiveType.Triangles, arrays);
            arrayMesh.SurfaceSetMaterial(arrayMesh.GetSurfaceCount() - 1, mat);
        }
        root.AddChild(new MeshInstance3D { Name = "Visual", Mesh = arrayMesh });

        // ---- Collision: drawn opaque geometry + invisible collision mesh, both double-sided ----
        // CB's invisible collision (hiddenMesh) blocks movement but has no pick mode, so items behind it can still be
        // seen and picked up (user 2026-12-14: SCP-513 sits inside such a box and couldn't be picked up): its own body,
        // marked see-through for Inventory's pick ray
        var hiddenFaces = new List<Vector3>();
        foreach (var c in mesh.CollisionSurfaces) AppendFaces(c, s, hiddenFaces);
        // (the static body is created at the end, once prop collision has been added)

        // ---- Trigger boxes ----
        if (mesh.TriggerBoxes.Count > 0)
        {
            var triggers = new Node3D { Name = "Triggers" };
            foreach (var tb in mesh.TriggerBoxes)
            {
                var faces = new List<Vector3>();
                foreach (var c in tb.Surfaces) AppendFaces(c, s, faces);
                var area = new Area3D { Name = tb.Name, Monitorable = false, CollisionLayer = 0, CollisionMask = 4 }; // detects players
                // Trigger boxes are closed hulls, so a convex shape gives proper overlap tests.
                var shape = new ConvexPolygonShape3D { Points = faces.ToArray() };
                area.AddChild(new CollisionShape3D { Shape = shape });
                area.SetMeta(Sn.Of("trigger_name"), tb.Name);
                triggers.AddChild(area);
            }
            root.AddChild(triggers);
        }

        __pg.Dispose(); var __pe = ScpcbD.Core.LoadProf.T("RM.Ents");
        // ---- Point entities (markers for now; lights/props/emitters are realised by later systems) ----
        var ents = new Node3D { Name = "Entities" };
        var props = new Node3D { Name = "Props" };
        var glows = new List<Vector3>();   // the lights' glow sprites, drawn as one MultiMesh (MakeGlows)
        int n = 0;
        foreach (var e in mesh.Entities)
        {
            // CB scales screen/waypoint/light/spotlight/soundemitter positions by RoomScale when
            // reading; playerstart and model positions are raw rmesh units under the scaled room.
            var m = new Marker3D { Name = $"{e.Kind}_{n++}", Position = Units.FromBlitz(e.Position, s) };
            m.SetMeta(Sn.Of("kind"), e.Kind);
            if (e.Path != null) m.SetMeta(Sn.Of("path"), e.Path);
            if (e.Color != null) m.SetMeta(Sn.Of("color"), e.Color);
            if (e.Angles != null) m.SetMeta(Sn.Of("angles"), e.Angles);
            if (e.Kind is "light" or "spotlight")
            {
                m.SetMeta(Sn.Of("range"), e.Range / 2000f); // CB: range# = ReadFloat/2000 (Blitz units)
                m.SetMeta(Sn.Of("intensity"), Mathf.Min(e.Intensity * 0.8f, 1f));
            }
            if (e.Kind == "soundemitter") { m.SetMeta(Sn.Of("sound_id"), e.SoundId); m.SetMeta(Sn.Of("range"), e.Range); }
            if (e.Kind == "model")
            {
                m.SetMeta(Sn.Of("rotation"), new Vector3(e.Rotation.X, e.Rotation.Y, e.Rotation.Z));
                m.SetMeta(Sn.Of("scale"), new Vector3(e.Scale.X, e.Scale.Y, e.Scale.Z));
                AddProp(e, s, props, collisionFaces);
            }
            if (e.Kind is "light" or "spotlight" && e.Position != System.Numerics.Vector3.Zero)
            {
                // AddLight: colour = file colour * min(intensity*0.8, 1); LightIntensity = (r+g+b)/255/3.
                var c = ParseColor(e.Color) * Mathf.Min(e.Intensity * 0.8f, 1f);
                m.AddToGroup(LightGroup);
                m.SetMeta(Sn.Of("lv_intensity"), (c.R + c.G + c.B) / 3f);
                if (e.Kind == "light") m.AddChild(MakeLight(e, c));
                glows.Add(m.Position);
            }
            ents.AddChild(m);
        }
        root.AddChild(ents);
        if (glows.Count > 0) root.AddChild(MakeGlows(glows));
        if (props.GetChildCount() > 0) root.AddChild(props); else props.Free();

        __pe.Dispose(); using var __pc = ScpcbD.Core.LoadProf.T("RM.Coll");
        // ---- Collision: drawn opaque geometry + invisible collision mesh + props, double-sided ----
        if (collisionFaces.Count > 0)
        {
            var body = new StaticBody3D { Name = "Collision" };
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
            shape.SetFaces(collisionFaces.ToArray());
            body.AddChild(new CollisionShape3D { Shape = shape });
            if (System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--logcoll")) LogCollision(root.Name, collisionFaces);
            root.AddChild(body);
        }
        if (hiddenFaces.Count > 0)
        {
            var hb = new StaticBody3D { Name = "CollisionHidden" };
            hb.SetMeta(ScpcbD.Annex.AnnexKit.SeeThroughMeta, true);
            hb.AddChild(new CollisionShape3D { Shape = new ConcavePolygonShape3D { BackfaceCollision = true, Data = hiddenFaces.ToArray() } });
            root.AddChild(hb);
        }
        NetAssets.TagTree(root, "r:" + rmeshPath);   // (co-op: a prop sends this name, not the mesh)
        return root;
    }

    /// <summary>--logcoll: triangle count, tiny/degenerate triangles and extent of a room's collision mesh.</summary>
    static void LogCollision(string name, List<Vector3> f)
    {
        int tris = f.Count / 3, tiny = 0, sliver = 0;
        var box = new Aabb(f[0], Vector3.Zero);
        for (int i = 0; i < f.Count; i += 3)
        {
            box = box.Expand(f[i]).Expand(f[i + 1]).Expand(f[i + 2]);
            float area = (f[i + 1] - f[i]).Cross(f[i + 2] - f[i]).Length() * 0.5f;
            float longest = Mathf.Max((f[i + 1] - f[i]).Length(), Mathf.Max((f[i + 2] - f[i + 1]).Length(), (f[i] - f[i + 2]).Length()));
            if (area < 1e-6f) tiny++;
            else if (area / (longest * longest) < 0.002f) sliver++;
        }
        GD.Print($"coll {name}: {tris} tris, {tiny} degenerate, {sliver} slivers, size {box.Size}");
    }

    /// <summary>
    /// rmesh "model" entity: CreatePropObj("GFX\Map\Props\" + file), positioned, rotated and scaled
    /// in raw rmesh units under the room mesh, which is itself scaled by RoomScale. Props are
    /// HIT_MAP in CB, so their triangles join the room collision.
    /// </summary>
    static void AddProp(RMeshEntity e, float s, Node3D props, List<Vector3> collisionFaces)
    {
        if (string.IsNullOrEmpty(e.Path)) return;
        // merged (one mesh instance per material, like the doors): nothing looks inside a room's props (load time, 2026-12-19)
        using var __pp = ScpcbD.Core.LoadProf.T("RM.Prop");
        var prop = ModelBuilder.InstantiateMerged(GamePaths.Resolve("GFX\\Map\\Props\\" + e.Path));
        if (prop == null) return;
        float k = s * Units.BlitzToMeters;
        var basis = ModelBuilder.BlitzEuler(e.Rotation.X, e.Rotation.Y, e.Rotation.Z)
            .Scaled(new Vector3(e.Scale.X * k, e.Scale.Y * k, e.Scale.Z * k));
        prop.Transform = new Transform3D(basis, Units.FromBlitz(e.Position, s));
        prop.Name = $"{prop.Name}_{props.GetChildCount()}";
        props.AddChild(prop);
        ModelBuilder.AppendCollisionFaces(prop, prop.Transform, collisionFaces);
    }

    /// <summary>Scene group of light markers; <see cref="CbAtmosphere"/> sums them for LightVolume.</summary>
    public const string LightGroup = "cb_light";

    static Color ParseColor(string? s)
    {
        var parts = (s ?? "255 255 255").Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        float P(int i) => parts.Length > i && float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f / 255f : 1f;
        return new Color(P(0), P(1), P(2));
    }

    /// <summary>
    /// Dynamic light. Rooms are unshaded (lightmapped), so these only light props, NPCs and items,
    /// like CB's hardware lights. CB's range is range/2000 Blitz units, but D3D7 attenuation lets
    /// the light carry well beyond that; the 4x factor is a visual approximation pending a
    /// side-by-side comparison with the original.
    /// </summary>
    static OmniLight3D MakeLight(RMeshEntity e, Color c) => new()
    {
        Name = "Omni",
        LightColor = c,
        OmniRange = e.Range / 2000f * Units.BlitzToMeters * 4f,
        OmniAttenuation = 1.5f,
        ShadowEnabled = false,
        Visible = false, // LightStreamer turns on the ones near the camera
    };

    static StandardMaterial3D? _spriteMat;

    /// <summary>All of a room's light glows as one MultiMesh (load time, 2026-12-19: 5,600 glow sprites were 5,600 mesh
    /// instances for the renderer to file). Each glow is a camera-facing quad at its light.</summary>
    static MultiMeshInstance3D MakeGlows(List<Vector3> at)
    {
        var one = MakeLightSprite();
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = one.Mesh, InstanceCount = at.Count };
        for (int i = 0; i < at.Count; i++) mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, at[i]));
        var mmi = new MultiMeshInstance3D { Name = "Glows", Multimesh = mm, MaterialOverride = one.MaterialOverride, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        one.Free();
        return mmi;
    }

    /// <summary>AddLight's small glow sprite: GFX\light1.jpg, 0.13 sprite scale, additive, facing the camera.</summary>
    static MeshInstance3D MakeLightSprite()
    {
        _spriteMat ??= new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\light1.jpg")),
        };
        float size = 0.26f * Units.BlitzToMeters; // Blitz ScaleSprite is half-extent
        return new MeshInstance3D
        {
            Name = "Glow",
            Mesh = new QuadMesh { Size = new Vector2(size, size) },
            MaterialOverride = _spriteMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    static void AppendFaces(RMeshCollision c, float s, List<Vector3> faces)
    {
        for (int t = 0; t < c.Indices.Length; t += 3)
        {
            faces.Add(Units.FromBlitz(c.Positions[c.Indices[t]], s));
            faces.Add(Units.FromBlitz(c.Positions[c.Indices[t + 1]], s));
            faces.Add(Units.FromBlitz(c.Positions[c.Indices[t + 2]], s));
        }
    }

    /// <summary>Mirrors LoadRMesh's brush setup for one surface.</summary>
    static (string key, Material mat) GetMaterial(RMeshSurface surf, string dir)
    {
        Texture2D? tex0 = string.IsNullOrEmpty(surf.Textures[0]) ? null : TextureCache.Load(Path.Combine(dir, surf.Textures[0]!));
        Texture2D? tex1 = string.IsNullOrEmpty(surf.Textures[1]) ? null : TextureCache.Load(Path.Combine(dir, surf.Textures[1]!));

        string key = $"{surf.IsAlpha}|{surf.TextureFlags[0]}:{surf.Textures[0]}|{surf.TextureFlags[1]}:{surf.Textures[1]}|{dir}";
        if (Materials.TryGetValue(key, out var cached)) return (key, cached);

        var mat = new ShaderMaterial();
        if (surf.IsAlpha)
        {
            mat.Shader = _alphaShader ??= GD.Load<Shader>("res://shaders/rmesh_alpha.gdshader");
            mat.SetShaderParameter(Sn.Of("diffuse_tex"), tex1 ?? TextureCache.White);
        }
        else
        {
            mat.Shader = _opaqueShader ??= GD.Load<Shader>("res://shaders/rmesh_lightmapped.gdshader");
            if (tex0 != null && tex1 != null)
            {
                mat.SetShaderParameter(Sn.Of("lightmap_tex"), tex0);
                mat.SetShaderParameter(Sn.Of("diffuse_tex"), tex1);
                mat.SetShaderParameter(Sn.Of("has_lightmap"), true);
                mat.SetShaderParameter(Sn.Of("diffuse_mul"), surf.TextureFlags[1] == 1 ? 2f : 1f);
            }
            else
            {
                // Only one texture (or none): CB puts each in its own stage with default blending.
                mat.SetShaderParameter(Sn.Of("has_lightmap"), false);
                mat.SetShaderParameter(Sn.Of("diffuse_tex"), tex1 ?? tex0 ?? TextureCache.White);
                mat.SetShaderParameter(Sn.Of("diffuse_uv2"), tex1 == null && tex0 != null);
                mat.SetShaderParameter(Sn.Of("diffuse_mul"), 1f);
            }
        }
        mat.SetMeta(Sn.Of("diffuse_name"), System.IO.Path.GetFileName(surf.Textures[1] ?? surf.Textures[0] ?? "").ToLowerInvariant());   // ShzSkin's swap
        mat.SetMeta(Sn.Of("rmesh_dir"), dir);
        Materials[key] = mat;
        return (key, mat);
    }
}
