using System.Collections.Generic;
using Godot;

namespace ScpcbD.Core;

/// <summary>Per-class time spent in _PhysicsProcess (ms, accumulated until read). On with --profev, and with the
/// spike recorder (default in editor/debug runs, off with --no-spikelog). Detail (per-NPC/per-goal keys, which
/// allocate a string per call) only with --profev.</summary>
public static class Prof
{
    static readonly string[] Args = ScpcbD.Core.CmdArgs.All;
    public static readonly bool Detail = System.Linq.Enumerable.Contains(Args, "--profev");
    public static readonly bool Spikes = !System.Linq.Enumerable.Contains(Args, "--no-spikelog") && (OS.IsDebugBuild() || System.Linq.Enumerable.Contains(Args, "--spikelog"));
    public static readonly bool On = Detail || Spikes;
    public static readonly Dictionary<string, double> Times = new();
    public static void Add(string name, long t0) =>
        Times[name] = Times.GetValueOrDefault(name) + (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
}
