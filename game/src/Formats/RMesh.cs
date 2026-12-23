using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace ScpcbD.Formats;

/// <summary>
/// SCP:CB ".rmesh" room file, parsed as-is. Ported from LoadRMesh in MapSystem.bb (v1.3.11).
/// All positions are raw rmesh units in Blitz3D's left-handed space (x right, y up, z forward).
/// The game scales rooms by RoomScale = 8/2048 to get Blitz world units; conversion to
/// Godot space happens in the World layer, not here.
/// </summary>
public sealed class RMesh
{
    public const float RoomScale = 8f / 2048f;

    public bool HasTriggerBoxes;
    public List<RMeshSurface> Surfaces = new();
    public List<RMeshCollision> CollisionSurfaces = new();
    public List<RMeshTriggerBox> TriggerBoxes = new();
    public List<RMeshEntity> Entities = new();

    /// <summary>LoadRMesh's AddTempLight calls: light and spotlight entities at a non-zero position.</summary>
    public int TemplateLightCount()
    {
        int n = 0;
        foreach (var e in Entities)
            if ((e.Kind == "light" || e.Kind == "spotlight") && e.Position != Vector3.Zero) n++;
        return n;
    }

    public static RMesh Load(string path)
    {
        using var fs = new MemoryStream(File.ReadAllBytes(path));
        return Read(fs);
    }

    public static RMesh Read(Stream stream)
    {
        var f = new BlitzBinaryReader(stream);
        var m = new RMesh();

        string header = f.ReadString();
        if (header == "RoomMesh.HasTriggerBox") m.HasTriggerBoxes = true;
        else if (header != "RoomMesh") throw new InvalidDataException($"Not an RMesh (header '{header}')");

        // Drawn meshes. Each has two texture slots: slot 0 is normally the lightmap
        // (sampled with UV set 1), slot 1 the diffuse (sampled with UV set 0).
        int count = f.ReadInt();
        for (int i = 0; i < count; i++)
        {
            var s = new RMeshSurface();
            for (int j = 0; j < 2; j++)
            {
                byte flag = f.ReadByte();
                s.TextureFlags[j] = flag;
                if (flag != 0) s.Textures[j] = f.ReadString();
            }

            int vcount = f.ReadInt();
            s.Positions = new Vector3[vcount];
            s.Uv0 = new Vector2[vcount];
            s.Uv1 = new Vector2[vcount];
            s.Colors = new byte[vcount * 3];
            for (int v = 0; v < vcount; v++)
            {
                s.Positions[v] = new Vector3(f.ReadFloat(), f.ReadFloat(), f.ReadFloat());
                s.Uv0[v] = new Vector2(f.ReadFloat(), f.ReadFloat());
                s.Uv1[v] = new Vector2(f.ReadFloat(), f.ReadFloat());
                s.Colors[v * 3] = f.ReadByte();
                s.Colors[v * 3 + 1] = f.ReadByte();
                s.Colors[v * 3 + 2] = f.ReadByte();
            }
            s.Indices = ReadTriangles(f, vcount);
            m.Surfaces.Add(s);
        }

        // Invisible collision meshes.
        count = f.ReadInt();
        for (int i = 0; i < count; i++)
            m.CollisionSurfaces.Add(ReadCollision(f));

        if (m.HasTriggerBoxes)
        {
            int boxes = f.ReadInt();
            for (int b = 0; b < boxes; b++)
            {
                var tb = new RMeshTriggerBox();
                int surfs = f.ReadInt();
                for (int i = 0; i < surfs; i++) tb.Surfaces.Add(ReadCollision(f));
                tb.Name = f.ReadString();
                m.TriggerBoxes.Add(tb);
            }
        }

        // Point entities.
        count = f.ReadInt();
        for (int i = 0; i < count; i++)
        {
            var e = new RMeshEntity { Kind = f.ReadString() };
            switch (e.Kind)
            {
                case "screen":
                    e.Position = ReadVec(f);
                    e.Path = f.ReadString();
                    break;
                case "waypoint":
                    e.Position = ReadVec(f);
                    break;
                case "light":
                    e.Position = ReadVec(f);
                    e.Range = f.ReadFloat();
                    e.Color = f.ReadString();
                    e.Intensity = f.ReadFloat();
                    break;
                case "spotlight":
                    e.Position = ReadVec(f);
                    e.Range = f.ReadFloat();
                    e.Color = f.ReadString();
                    e.Intensity = f.ReadFloat();
                    e.Angles = f.ReadString();
                    e.InnerCone = f.ReadInt();
                    e.OuterCone = f.ReadInt();
                    break;
                case "soundemitter":
                    e.Position = ReadVec(f);
                    e.SoundId = f.ReadInt();
                    e.Range = f.ReadFloat();
                    break;
                case "playerstart":
                    e.Position = ReadVec(f);
                    e.Angles = f.ReadString();
                    break;
                case "model":
                    e.Path = f.ReadString();
                    e.Position = ReadVec(f);
                    e.Rotation = ReadVec(f);
                    e.Scale = ReadVec(f);
                    break;
                default:
                    throw new InvalidDataException($"Unknown rmesh entity '{e.Kind}' at 0x{f.Position:X}");
            }
            m.Entities.Add(e);
        }

        // Files end with the Blitz string "EOF"; LoadRMesh never reads it.
        if (!f.Eof && f.ReadString() != "EOF")
            throw new InvalidDataException("Expected EOF marker");

        return m;
    }

    static Vector3 ReadVec(BlitzBinaryReader f) => new(f.ReadFloat(), f.ReadFloat(), f.ReadFloat());

    static int[] ReadTriangles(BlitzBinaryReader f, int vcount)
    {
        int tcount = f.ReadInt();
        var idx = new int[tcount * 3];
        for (int t = 0; t < idx.Length; t++)
        {
            idx[t] = f.ReadInt();
            if ((uint)idx[t] >= (uint)vcount)
                throw new InvalidDataException($"Triangle index {idx[t]} out of range ({vcount} verts)");
        }
        return idx;
    }

    static RMeshCollision ReadCollision(BlitzBinaryReader f)
    {
        var c = new RMeshCollision();
        int vcount = f.ReadInt();
        c.Positions = new Vector3[vcount];
        for (int v = 0; v < vcount; v++) c.Positions[v] = ReadVec(f);
        c.Indices = ReadTriangles(f, vcount);
        return c;
    }
}

public sealed class RMeshSurface
{
    /// <summary>Per-slot flag byte: 0 none, 1 normal, 2 normal (masked), 3 alpha-blended.</summary>
    public byte[] TextureFlags = new byte[2];
    public string?[] Textures = new string?[2];
    public Vector3[] Positions = Array.Empty<Vector3>();
    public Vector2[] Uv0 = Array.Empty<Vector2>();
    public Vector2[] Uv1 = Array.Empty<Vector2>();
    public byte[] Colors = Array.Empty<byte>();
    public int[] Indices = Array.Empty<int>();

    /// <summary>Matches LoadRMesh: a surface is alpha-blended (drawn, no collision) when any
    /// loaded texture slot has flag 3.</summary>
    public bool IsAlpha => TextureFlags[0] == 3 || TextureFlags[1] == 3;

    public static bool IsLightmapName(string? name) =>
        name != null && name.Contains("_lm", StringComparison.OrdinalIgnoreCase);
}

public sealed class RMeshCollision
{
    public Vector3[] Positions = Array.Empty<Vector3>();
    public int[] Indices = Array.Empty<int>();
}

public sealed class RMeshTriggerBox
{
    public string Name = "";
    public List<RMeshCollision> Surfaces = new();
}

public sealed class RMeshEntity
{
    public string Kind = "";
    public Vector3 Position;
    public Vector3 Rotation;
    public Vector3 Scale = Vector3.One;
    public string? Path;
    public string? Color;
    public string? Angles;
    public float Range;
    public float Intensity;
    public int InnerCone, OuterCone;
    public int SoundId;
}
