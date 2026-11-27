using System.Collections.Generic;
using Godot;

namespace ScpcbD.Core;

/// <summary>--profev: per-class time spent in _PhysicsProcess (ms, accumulated until printed).</summary>
public static class Prof
{
    public static readonly bool On = System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "--profev");
    public static readonly Dictionary<string, double> Times = new();
    public static void Add(string name, long t0) =>
        Times[name] = Times.GetValueOrDefault(name) + (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
}
