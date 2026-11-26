using System.Collections.Generic;
using System.Numerics;

namespace ScpcbD.Formats;

/// <summary>
/// Format-neutral model description filled by the .b3d and .x parsers, in Blitz3D's
/// left-handed space. Transforms use System.Numerics' row-vector convention (v' = v * M),
/// which matches both Blitz3D and DirectX.
/// </summary>
public sealed class ModelData
{
    public string SourcePath = "";
    public List<ModelTexture> Textures = new();
    public List<ModelMaterial> Materials = new();
    public ModelNode Root = new() { Name = "root" };

    /// <summary>Animation info from the root ANIM chunk (b3d) or AnimTicksPerSecond (x).</summary>
    public int AnimFrames;
    public float AnimFps;

    /// <summary>
    /// Finds a texture the way Blitz's loaders effectively do for CB's assets: the stored path
    /// relative to the model's folder, then just the file name in the model's folder.
    /// </summary>
    public string? ResolveTexture(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        string dir = System.IO.Path.GetDirectoryName(SourcePath) ?? "";
        file = file.Replace('\\', System.IO.Path.DirectorySeparatorChar).Replace('/', System.IO.Path.DirectorySeparatorChar);
        var p = System.IO.Path.Combine(dir, file);
        if (System.IO.File.Exists(p)) return p;
        p = System.IO.Path.Combine(dir, System.IO.Path.GetFileName(file));
        return System.IO.File.Exists(p) ? p : null;
    }

    public IEnumerable<ModelNode> AllNodes()
    {
        var stack = new Stack<ModelNode>();
        stack.Push(Root);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            yield return n;
            for (int i = n.Children.Count - 1; i >= 0; i--) stack.Push(n.Children[i]);
        }
    }
}

public sealed class ModelTexture
{
    public string File = "";
    /// <summary>Blitz texture flags: 1 colour, 2 alpha, 4 masked, 8 mipmapped, 16/32 clamp U/V, 64 sphere map.</summary>
    public int Flags = 1;
    public int Blend = 2;
    public Vector2 Position, Scale = Vector2.One;
    public float Rotation;
}

public sealed class ModelMaterial
{
    public string Name = "";
    public Vector4 Color = Vector4.One; // r,g,b,a 0..1
    public float Shininess;
    public int Blend = 1;
    /// <summary>Blitz EntityFX bits: 1 fullbright, 2 vertex colour, 4 flat shaded, 8 no fog, 16 double-sided, 32 vertex alpha.</summary>
    public int Fx;
    /// <summary>Indices into <see cref="ModelData.Textures"/>, one per texture layer (-1 for none).</summary>
    public List<int> TextureIds = new();
}

public sealed class ModelNode
{
    public string Name = "";
    /// <summary>Local transform relative to the parent, Blitz space, row-vector convention.</summary>
    public Matrix4x4 Local = Matrix4x4.Identity;
    /// <summary>B3D nodes store TRS separately; kept for skeletal animation.</summary>
    public Vector3 Position, Scale = Vector3.One;
    public Quaternion Rotation = Quaternion.Identity;

    public ModelMesh? Mesh;
    public List<ModelNode> Children = new();

    /// <summary>B3D BONE chunk: vertex index (into the parent mesh's vertex list) and weight.</summary>
    public List<(int vertex, float weight)>? BoneWeights;
    public List<ModelKey>? Keys;
}

public sealed class ModelMesh
{
    public List<Vector3> Positions = new();
    public List<Vector3>? Normals;
    public List<Vector4>? Colors;
    /// <summary>Texture coordinate sets (usually one, sometimes two for lightmaps).</summary>
    public List<List<Vector2>> TexCoords = new();
    public List<ModelSurface> Surfaces = new();
}

public sealed class ModelSurface
{
    /// <summary>Index into <see cref="ModelData.Materials"/>, or -1 for the default white material.</summary>
    public int MaterialId = -1;
    public List<int> Indices = new();
}

public struct ModelKey
{
    public int Frame;
    public Vector3? Position, Scale;
    public Quaternion? Rotation;
}
