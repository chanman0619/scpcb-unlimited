using System;
using Godot;

namespace ScpcbD.Core;

/// <summary>
/// ArrayMesh.AddSurfaceFromArrays, safely (user's crash of 2026-12-27, while loading a save). Godot's C# side hands the engine
/// the arrays' bare pointer and doesn't hold on to the C# object: when that call was its last use, the garbage collector could
/// free the array on its own thread before the engine had taken it, and the game crashed (or the surface was left out). Only in
/// an exported game: a debug build keeps every local alive to the end of its method. The two arguments left out are the same
/// (a new empty array and dictionary each call), so they are ours here, made once.
/// Never call AddSurfaceFromArrays itself.
/// </summary>
public static class MeshArrays
{
    static readonly Godot.Collections.Array<Godot.Collections.Array> NoShapes = new();
    static readonly Godot.Collections.Dictionary NoLods = new();

    public static void AddArrays(this ArrayMesh mesh, Mesh.PrimitiveType kind, Godot.Collections.Array arrays, Mesh.ArrayFormat flags = 0)
    {
        mesh.AddSurfaceFromArrays(kind, arrays, NoShapes, NoLods, flags);
        GC.KeepAlive(arrays); GC.KeepAlive(mesh);
        if (MeshCensus.On) MeshCensus.Made();
    }
}
