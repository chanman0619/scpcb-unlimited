using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using Godot;

namespace ScpcbD.Core;

/// <summary>A mesh's arrays kept small in main memory (AnnexDetail): corners that are the same are kept once (which the graphics card likes
/// too), and the lot is deflated. Exact: what comes out is what went in.</summary>
public sealed class MeshPack
{
    public sealed class Raw { public Vector3[] V = null!, N = null!; public Vector2[]? UV; public float[]? T; public Color[]? C; public int[]? I; }
    byte[] _z = null!; int _v, _i, _fmt; bool _plainT;
    public int Bytes => _z.Length;

    /// <summary>Out of the engine (main thread); null for a layout this doesn't keep.</summary>
    public static Raw? Read(Godot.Collections.Array a)
    {
        for (int k = 0; k < a.Count; k++) if (a[k].VariantType != Variant.Type.Nil && k is not ((int)Mesh.ArrayType.Vertex or (int)Mesh.ArrayType.Normal or (int)Mesh.ArrayType.Tangent or (int)Mesh.ArrayType.Color or (int)Mesh.ArrayType.TexUV or (int)Mesh.ArrayType.Index)) return null;
        bool Has(Mesh.ArrayType t) => (int)t < a.Count && a[(int)t].VariantType != Variant.Type.Nil;
        if (!Has(Mesh.ArrayType.Normal)) return null;
        var r = new Raw { V = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(), N = a[(int)Mesh.ArrayType.Normal].AsVector3Array() };
        if (Has(Mesh.ArrayType.TexUV)) r.UV = a[(int)Mesh.ArrayType.TexUV].AsVector2Array();
        if (Has(Mesh.ArrayType.Tangent)) { if (a[(int)Mesh.ArrayType.Tangent].VariantType != Variant.Type.PackedFloat32Array) return null; r.T = a[(int)Mesh.ArrayType.Tangent].AsFloat32Array(); }
        if (Has(Mesh.ArrayType.Color)) r.C = a[(int)Mesh.ArrayType.Color].AsColorArray();
        if (Has(Mesh.ArrayType.Index)) r.I = a[(int)Mesh.ArrayType.Index].AsInt32Array();
        return r;
    }

    /// <summary>Any thread.</summary>
    public static MeshPack Make(Raw r, bool small = false)
    {
        int n = r.V.Length; var p = new MeshPack { _fmt = (r.UV != null ? 1 : 0) | (r.T != null ? 2 : 0) | (r.C != null ? 4 : 0) };
        if (r.T != null) { p._plainT = true; for (int i = 0; i < r.T.Length && p._plainT; i += 4) p._plainT = r.T[i] == 1 && r.T[i + 1] == 0 && r.T[i + 2] == 0 && r.T[i + 3] == 1; }
        var map = new Dictionary<(Vector3, Vector3, Vector2, Vector4, Color), int>(n / 2); var of = new int[n]; var keep = new List<int>(n / 2);
        for (int i = 0; i < n; i++)
        {
            var key = (r.V[i], r.N[i], r.UV?[i] ?? default, r.T != null && !p._plainT ? new Vector4(r.T[i * 4], r.T[i * 4 + 1], r.T[i * 4 + 2], r.T[i * 4 + 3]) : default, r.C?[i] ?? default);
            if (!map.TryGetValue(key, out int q)) { map[key] = q = keep.Count; keep.Add(i); } of[i] = q;
        }
        var ix = r.I == null ? of : Array.ConvertAll(r.I, i => of[i]); p._v = keep.Count; p._i = ix.Length;
        var ms = new MemoryStream();
        using (var z = new DeflateStream(ms, small ? CompressionLevel.SmallestSize : CompressionLevel.Fastest, true))
        {
            // like with like, a component at a time: packs far better
            var f = new float[keep.Count]; void Put(Func<int, float> g) { for (int i = 0; i < f.Length; i++) f[i] = g(keep[i]); z.Write(MemoryMarshal.AsBytes<float>(f)); }
            for (int c = 0; c < 3; c++) { int k = c; Put(i => r.V[i][k]); } for (int c = 0; c < 3; c++) { int k = c; Put(i => r.N[i][k]); }
            if (r.UV != null) { Put(i => r.UV[i].X); Put(i => r.UV[i].Y); }
            if (r.T != null && !p._plainT) for (int c = 0; c < 4; c++) { int k = c; Put(i => r.T[i * 4 + k]); }
            if (r.C != null) for (int c = 0; c < 4; c++) { int k = c; Put(i => r.C[i][k]); }
            var d = new int[ix.Length]; int was = 0; for (int i = 0; i < d.Length; i++) { d[i] = ix[i] - was; was = ix[i]; } z.Write(MemoryMarshal.AsBytes<int>(d));
        }
        p._z = ms.ToArray(); return p;
    }

    public void Write(BinaryWriter w) { w.Write(_v); w.Write(_i); w.Write((byte)(_fmt | (_plainT ? 128 : 0))); w.Write(_z.Length); w.Write(_z); }
    public static MeshPack Read(BinaryReader r) { var p = new MeshPack { _v = r.ReadInt32(), _i = r.ReadInt32() }; int f = r.ReadByte(); p._fmt = f & 127; p._plainT = f >= 128; p._z = r.ReadBytes(r.ReadInt32()); return p; }
    public int Tris => _i / 3;

    /// <summary>The arrays, unpacked (any thread) and as the engine wants them (main thread).</summary>
    public sealed class Opened
    {
        public Vector3[] V = null!, N = null!; public Vector2[]? UV; public float[]? T; public Color[]? C; public int[] I = null!;
        public Godot.Collections.Array Arrays()
        {
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = V; a[(int)Mesh.ArrayType.Normal] = N; if (UV != null) a[(int)Mesh.ArrayType.TexUV] = UV;
            if (T != null) a[(int)Mesh.ArrayType.Tangent] = T; if (C != null) a[(int)Mesh.ArrayType.Color] = C; a[(int)Mesh.ArrayType.Index] = I; return a;
        }
    }
    public Godot.Collections.Array Open() => Unpack().Arrays();
    public Opened Unpack()
    {
        using var z = new DeflateStream(new MemoryStream(_z), CompressionMode.Decompress);
        var f = new float[_v]; void Get(Span<float> to, int at, int step) { z.ReadExactly(MemoryMarshal.AsBytes<float>(f)); for (int i = 0; i < f.Length; i++, at += step) to[at] = f[i]; }
        var a = new Opened();
        var v = new Vector3[_v]; for (int c = 0; c < 3; c++) Get(MemoryMarshal.Cast<Vector3, float>(v), c, 3); a.V = v;
        var n = new Vector3[_v]; for (int c = 0; c < 3; c++) Get(MemoryMarshal.Cast<Vector3, float>(n), c, 3); a.N = n;
        if ((_fmt & 1) != 0) { var u = new Vector2[_v]; for (int c = 0; c < 2; c++) Get(MemoryMarshal.Cast<Vector2, float>(u), c, 2); a.UV = u; }
        if ((_fmt & 2) != 0) { var t = new float[_v * 4]; if (_plainT) for (int i = 0; i < t.Length; i += 4) t[i] = t[i + 3] = 1; else for (int c = 0; c < 4; c++) Get(t, c, 4); a.T = t; }
        if ((_fmt & 4) != 0) { var q = new Color[_v]; for (int c = 0; c < 4; c++) Get(MemoryMarshal.Cast<Color, float>(q), c, 4); a.C = q; }
        var ix = new int[_i]; z.ReadExactly(MemoryMarshal.AsBytes<int>(ix)); for (int i = 1; i < ix.Length; i++) ix[i] += ix[i - 1]; a.I = ix;
        return a;
    }

    /// <summary>After a load: .NET holds on to all the memory it needed at the worst moment (~450 MB of it empty) unless told to give it back.</summary>
    public static void Tidy()
    {
        if (Array.IndexOf(CmdArgs.All, "--no-tidy") >= 0) return;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var was = System.Runtime.GCSettings.LatencyMode;
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Aggressive, true, true); if (System.Runtime.GCSettings.LatencyMode != was) System.Runtime.GCSettings.LatencyMode = was;
        GD.Print($"load: tidied up in {(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000 / System.Diagnostics.Stopwatch.Frequency} ms");
        ScpcbD.World.Sfx.Warm(); ScpcbD.World.Npcs.LeaderMarks.Warm();
    }
}
