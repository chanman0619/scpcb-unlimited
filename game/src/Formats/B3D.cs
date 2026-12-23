using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace ScpcbD.Formats;

/// <summary>
/// Blitz3D .b3d loader (format version 1). The file is a tree of chunks, each a 4-char tag plus
/// an int32 length: BB3D { TEXS BRUS NODE { MESH { VRTS TRIS* } | BONE, KEYS*, ANIM, NODE* } }.
/// Strings are null-terminated. Quaternions are stored w,x,y,z.
/// </summary>
public static class B3D
{
    public static ModelData Load(string path)
    {
        using var fs = new MemoryStream(File.ReadAllBytes(path));   // in one go: it is read a number at a time
        var m = Read(fs);
        m.SourcePath = path;
        return m;
    }

    public static ModelData Read(Stream s)
    {
        var r = new BinaryReader(s, Encoding.Latin1, leaveOpen: true);
        var model = new ModelData();
        var (tag, end) = ReadChunk(r);
        if (tag != "BB3D") throw new InvalidDataException($"Not a B3D file (tag '{tag}')");
        int version = r.ReadInt32();
        if (version / 100 > 0) throw new InvalidDataException($"Unsupported B3D version {version}");

        while (r.BaseStream.Position < end)
        {
            var (t, e) = ReadChunk(r);
            switch (t)
            {
                case "TEXS": ReadTexs(r, e, model); break;
                case "BRUS": ReadBrus(r, e, model); break;
                case "NODE":
                    model.Root = ReadNode(r, e, model);
                    break;
            }
            r.BaseStream.Position = e;
        }
        return model;
    }

    static (string tag, long end) ReadChunk(BinaryReader r)
    {
        var tag = Encoding.ASCII.GetString(r.ReadBytes(4));
        int len = r.ReadInt32();
        long end = r.BaseStream.Position + len;
        if (len < 0 || end > r.BaseStream.Length) throw new InvalidDataException($"Bad chunk {tag} length {len}");
        return (tag, end);
    }

    static string ReadCString(BinaryReader r)
    {
        var sb = new StringBuilder();
        for (byte b; (b = r.ReadByte()) != 0;) sb.Append((char)b);
        return sb.ToString();
    }

    static Vector3 V3(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    static Quaternion Q(BinaryReader r)
    {
        float w = r.ReadSingle(), x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle();
        // Blitz3D's quaternion-to-matrix (geom.h) builds the standard matrix with w negated, i.e.
        // a stored q rotates like the conjugate under System.Numerics' convention.
        return new Quaternion(-x, -y, -z, w);
    }

    static void ReadTexs(BinaryReader r, long end, ModelData m)
    {
        while (r.BaseStream.Position < end)
            m.Textures.Add(new ModelTexture
            {
                File = ReadCString(r),
                Flags = r.ReadInt32(),
                Blend = r.ReadInt32(),
                Position = new Vector2(r.ReadSingle(), r.ReadSingle()),
                Scale = new Vector2(r.ReadSingle(), r.ReadSingle()),
                Rotation = r.ReadSingle(),
            });
    }

    static void ReadBrus(BinaryReader r, long end, ModelData m)
    {
        int nTex = r.ReadInt32();
        while (r.BaseStream.Position < end)
        {
            var mat = new ModelMaterial
            {
                Name = ReadCString(r),
                Color = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                Shininess = r.ReadSingle(),
                Blend = r.ReadInt32(),
                Fx = r.ReadInt32(),
            };
            for (int i = 0; i < nTex; i++) mat.TextureIds.Add(r.ReadInt32());
            m.Materials.Add(mat);
        }
    }

    static ModelNode ReadNode(BinaryReader r, long end, ModelData m)
    {
        var n = new ModelNode
        {
            Name = ReadCString(r),
            Position = V3(r),
            Scale = V3(r),
            Rotation = Q(r),
        };
        n.Local = Matrix4x4.CreateScale(n.Scale) * Matrix4x4.CreateFromQuaternion(n.Rotation) * Matrix4x4.CreateTranslation(n.Position);

        while (r.BaseStream.Position < end)
        {
            var (t, e) = ReadChunk(r);
            switch (t)
            {
                case "MESH": n.Mesh = ReadMesh(r, e); break;
                case "BONE":
                    n.BoneWeights = new List<(int, float)>();
                    while (r.BaseStream.Position < e) n.BoneWeights.Add((r.ReadInt32(), r.ReadSingle()));
                    break;
                case "KEYS":
                    {
                        n.Keys ??= new List<ModelKey>();
                        int flags = r.ReadInt32();
                        while (r.BaseStream.Position < e)
                        {
                            var k = new ModelKey { Frame = r.ReadInt32() };
                            if ((flags & 1) != 0) k.Position = V3(r);
                            if ((flags & 2) != 0) k.Scale = V3(r);
                            if ((flags & 4) != 0) k.Rotation = Q(r);
                            n.Keys.Add(k);
                        }
                        break;
                    }
                case "ANIM":
                    r.ReadInt32(); // flags
                    m.AnimFrames = r.ReadInt32();
                    m.AnimFps = r.ReadSingle();
                    break;
                case "NODE": n.Children.Add(ReadNode(r, e, m)); break;
            }
            r.BaseStream.Position = e;
        }
        return n;
    }

    static ModelMesh ReadMesh(BinaryReader r, long end)
    {
        var mesh = new ModelMesh();
        int meshBrush = r.ReadInt32();
        while (r.BaseStream.Position < end)
        {
            var (t, e) = ReadChunk(r);
            if (t == "VRTS")
            {
                int flags = r.ReadInt32(), sets = r.ReadInt32(), size = r.ReadInt32();
                if ((flags & 1) != 0) mesh.Normals = new List<Vector3>();
                if ((flags & 2) != 0) mesh.Colors = new List<Vector4>();
                for (int s = 0; s < sets; s++) mesh.TexCoords.Add(new List<Vector2>());
                while (r.BaseStream.Position < e)
                {
                    mesh.Positions.Add(V3(r));
                    if ((flags & 1) != 0) mesh.Normals!.Add(V3(r));
                    if ((flags & 2) != 0) mesh.Colors!.Add(new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                    for (int s = 0; s < sets; s++)
                    {
                        float u = size > 0 ? r.ReadSingle() : 0, v = size > 1 ? r.ReadSingle() : 0;
                        for (int k = 2; k < size; k++) r.ReadSingle();
                        mesh.TexCoords[s].Add(new Vector2(u, v));
                    }
                }
            }
            else if (t == "TRIS")
            {
                int brush = r.ReadInt32();
                var surf = new ModelSurface { MaterialId = brush >= 0 ? brush : meshBrush };
                while (r.BaseStream.Position < e) surf.Indices.Add(r.ReadInt32());
                mesh.Surfaces.Add(surf);
            }
            r.BaseStream.Position = e;
        }
        foreach (var s in mesh.Surfaces)
            foreach (var i in s.Indices)
                if ((uint)i >= (uint)mesh.Positions.Count)
                    throw new InvalidDataException($"B3D triangle index {i} out of range ({mesh.Positions.Count} verts)");
        return mesh;
    }
}
