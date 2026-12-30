using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Linq;

namespace ScpcbD.Core;

/// <summary>Dev (--alloctypes): what .NET memory is made of, by type, from the runtime's own samples (one per 100 KB);
/// printed with --tickanat's lines.</summary>
public sealed class AllocTypes : EventListener
{
    static AllocTypes? _me; static readonly Dictionary<string, int> By = new();
    public static void Start() { if (System.Array.IndexOf(CmdArgs.All, "--alloctypes") >= 0) _me ??= new AllocTypes(); }
    protected override void OnEventSourceCreated(EventSource s) { if (s.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(s, EventLevel.Verbose, (EventKeywords)1); }
    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (e.EventName?.StartsWith("GCAllocationTick") != true) return;
        int i = e.PayloadNames?.IndexOf("TypeName") ?? -1; if (i < 0) return;
        var t = e.Payload![i] as string ?? "?"; lock (By) By[t] = By.GetValueOrDefault(t) + 1;
    }
    public static void Print()
    {
        if (_me == null) return;
        lock (By) { int n = By.Values.Sum(); if (n > 0) Godot.GD.Print($"alloctypes ({n} samples): " + string.Join(", ", By.OrderByDescending(x => x.Value).Take(22).Select(x => $"{x.Key} {100 * x.Value / n}%"))); By.Clear(); }
    }
}
