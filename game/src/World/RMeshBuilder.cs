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
        var groups = new Dictionary<string, (Material mat, bool alpha, List<RMeshSurface> surfs)>();
        foreach (var surf in mesh.Surfaces)
        {
            var (key, mat) = GetMaterial(surf, dir);
            if (!groups.TryGetValue(key, out var g))
                groups[key] = g = (mat, surf.IsAlpha, new List<RMeshSurface>());
            g.surfs.Add(surf);
        }

        var arrayMesh = new ArrayMesh();
        var collisionFaces = new List<Vector3>();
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
                // The z mirror flips handedness, so reverse each triangle to keep it front-facing.
                for (int t = 0; t < surf.Indices.Length; t += 3)
                {
                    idx.Add(baseV + surf.Indices[t]);
                    idx.Add(baseV + surf.Indices[t + 2]);
                    idx.Add(baseV + surf.Indices[t + 1]);
                    if (!alpha)
                    {
                        collisionFaces.Add(pos[baseV + surf.Indices[t]]);
                        collisionFaces.Add(pos[baseV + surf.Indices[t + 2]]);
                        collisionFaces.Add(pos[baseV + surf.Indices[t + 1]]);
                    }
                }
            }
            if (idx.Count == 0) continue;
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = pos.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = col.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = idx.ToArray();
            arrayMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            arrayMesh.SurfaceSetMaterial(arrayMesh.GetSurfaceCount() - 1, mat);
        }
        root.AddChild(new MeshInstance3D { Name = "Visual", Mesh = arrayMesh });

        // ---- Collision: drawn opaque geometry + invisible collision mesh, both double-sided ----
        foreach (var c in mesh.CollisionSurfaces) AppendFaces(c, s, collisionFaces);
        if (collisionFaces.Count > 0)
        {
            var body = new StaticBody3D { Name = "Collision" };
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
            shape.SetFaces(collisionFaces.ToArray());
            body.AddChild(new CollisionShape3D { Shape = shape });
            root.AddChild(body);
        }

        // ---- Trigger boxes ----
        if (mesh.TriggerBoxes.Count > 0)
        {
            var triggers = new Node3D { Name = "Triggers" };
            foreach (var tb in mesh.TriggerBoxes)
            {
                var faces = new List<Vector3>();
                foreach (var c in tb.Surfaces) AppendFaces(c, s, faces);
                var area = new Area3D { Name = tb.Name, Monitorable = false };
                // Trigger boxes are closed hulls, so a convex shape gives proper overlap tests.
                var shape = new ConvexPolygonShape3D { Points = faces.ToArray() };
                area.AddChild(new CollisionShape3D { Shape = shape });
                area.SetMeta("trigger_name", tb.Name);
                triggers.AddChild(area);
            }
            root.AddChild(triggers);
        }

        // ---- Point entities (markers for now; lights/props/emitters are realised by later systems) ----
        var ents = new Node3D { Name = "Entities" };
        int n = 0;
        foreach (var e in mesh.Entities)
        {
            // CB scales screen/waypoint/light/spotlight/soundemitter positions by RoomScale when
            // reading; playerstart and model positions are raw rmesh units under the scaled room.
            var m = new Marker3D { Name = $"{e.Kind}_{n++}", Position = Units.FromBlitz(e.Position, s) };
            m.SetMeta("kind", e.Kind);
            if (e.Path != null) m.SetMeta("path", e.Path);
            if (e.Color != null) m.SetMeta("color", e.Color);
            if (e.Angles != null) m.SetMeta("angles", e.Angles);
            if (e.Kind is "light" or "spotlight")
            {
                m.SetMeta("range", e.Range / 2000f); // CB: range# = ReadFloat/2000 (Blitz units)
                m.SetMeta("intensity", Mathf.Min(e.Intensity * 0.8f, 1f));
            }
            if (e.Kind == "soundemitter") { m.SetMeta("sound_id", e.SoundId); m.SetMeta("range", e.Range); }
            if (e.Kind == "model")
            {
                m.SetMeta("rotation", new Vector3(e.Rotation.X, e.Rotation.Y, e.Rotation.Z));
                m.SetMeta("scale", new Vector3(e.Scale.X, e.Scale.Y, e.Scale.Z));
            }
            if (e.Kind == "light") ents.AddChild(MakeLight(e, s, m));
            ents.AddChild(m);
        }
        root.AddChild(ents);
        return root;
    }

    /// <summary>Real-time light for the enhanced renderer. Off by default: CB parity relies on lightmaps.</summary>
    static OmniLight3D MakeLight(RMeshEntity e, float s, Marker3D marker)
    {
        var parts = (e.Color ?? "255 255 255").Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        float P(int i) => parts.Length > i && float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f / 255f : 1f;
        return new OmniLight3D
        {
            Name = marker.Name + "_omni",
            Position = marker.Position,
            LightColor = new Color(P(0), P(1), P(2)),
            OmniRange = e.Range / 2000f * Units.BlitzToMeters,
            LightEnergy = Mathf.Min(e.Intensity * 0.8f, 1f),
            Visible = false,
        };
    }

    static void AppendFaces(RMeshCollision c, float s, List<Vector3> faces)
    {
        for (int t = 0; t < c.Indices.Length; t += 3)
        {
            faces.Add(Units.FromBlitz(c.Positions[c.Indices[t]], s));
            faces.Add(Units.FromBlitz(c.Positions[c.Indices[t + 2]], s));
            faces.Add(Units.FromBlitz(c.Positions[c.Indices[t + 1]], s));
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
            mat.SetShaderParameter("diffuse_tex", tex1 ?? TextureCache.White);
        }
        else
        {
            mat.Shader = _opaqueShader ??= GD.Load<Shader>("res://shaders/rmesh_lightmapped.gdshader");
            if (tex0 != null && tex1 != null)
            {
                mat.SetShaderParameter("lightmap_tex", tex0);
                mat.SetShaderParameter("diffuse_tex", tex1);
                mat.SetShaderParameter("has_lightmap", true);
                mat.SetShaderParameter("diffuse_mul", surf.TextureFlags[1] == 1 ? 2f : 1f);
            }
            else
            {
                // Only one texture (or none): CB puts each in its own stage with default blending.
                mat.SetShaderParameter("has_lightmap", false);
                mat.SetShaderParameter("diffuse_tex", tex1 ?? tex0 ?? TextureCache.White);
                mat.SetShaderParameter("diffuse_uv2", tex1 == null && tex0 != null);
                mat.SetShaderParameter("diffuse_mul", 1f);
            }
        }
        Materials[key] = mat;
        return (key, mat);
    }
}
