using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Core;

/// <summary>--meshcensus: how much of the renderer's room for vertex buffers the map takes. Godot can hold 262,144 at once
/// (RID_Owner); past that every new model comes out broken (player report 2026-12-27: SCP-111's hatchling after a reload).
/// A surface takes one buffer for its points and one for colours/UVs, one more with bones.</summary>
public static class MeshCensus
{
    public static readonly bool On = System.Array.IndexOf(CmdArgs.All, "--meshcensus") >= 0;

    static int Buffers(Mesh m)
    {
        if (m is not ArrayMesh a) return 2;
        int n = 0;
        for (int i = 0; i < a.GetSurfaceCount(); i++)
        {
            var f = a.SurfaceGetFormat(i); n++;
            if ((f & (Mesh.ArrayFormat.FormatColor | Mesh.ArrayFormat.FormatTexUV | Mesh.ArrayFormat.FormatTexUV2)) != 0) n++;
            if ((f & Mesh.ArrayFormat.FormatBones) != 0) n++;
        }
        return n;
    }

    static int _made; static double _peak;
    /// <summary>The most things that aren't nodes (models, shapes, materials) alive at once since the last line.</summary>
    internal static void Made()
    {
        if (System.Threading.Interlocked.Increment(ref _made) % 500 == 0) _peak = System.Math.Max(_peak, Performance.GetMonitor(Performance.Monitor.ObjectCount) - Performance.GetMonitor(Performance.Monitor.ObjectNodeCount));
    }

    public static void Counts(string tag)
    {
        if (On && _made > 0) { GD.Print($"[mesh] since the last line: {_made} surfaces made, peak {_peak:0} things not nodes"); _made = 0; _peak = 0; }
        if (On) GD.Print($"[mesh] {tag}: resources {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)} objects {Performance.GetMonitor(Performance.Monitor.ObjectCount)} nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} orphans {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)} gen2 {System.GC.CollectionCount(2)}");
    }

    public static void Tree(Node root)
    {
        if (!On) return;
        var seen = new HashSet<ulong>(); var by = new Dictionary<string, (int b, int m, int i)>(); int all = 0;
        void Walk(Node n, string where, int depth)
        {
            Mesh? m = n is MeshInstance3D mi ? mi.Mesh : n is MultiMeshInstance3D { Multimesh: { } mm } ? mm.Mesh : null;
            if (m != null)
            {
                by.TryGetValue(where, out var c); c.i++;
                if (seen.Add(m.GetInstanceId())) { int b = Buffers(m); all += b; c.b += b; c.m++; }
                by[where] = c;
            }
            foreach (var ch in n.GetChildren())
                Walk(ch, depth < 3 ? System.Text.RegularExpressions.Regex.Replace($"{where}/{ch.Name}", "@?[0-9]+@?", "#") : where, depth + 1);
        }
        Walk(root, "", 0);
        GD.Print($"[mesh] in the tree: {all} buffers, {seen.Count} meshes, {by.Values.Sum(v => v.i)} instances");
        foreach (var (k, v) in by.OrderByDescending(x => x.Value.b).Take(25)) GD.Print($"[mesh]   {v.b,7} buffers {v.m,6} meshes {v.i,6} inst {k}");
    }
}
