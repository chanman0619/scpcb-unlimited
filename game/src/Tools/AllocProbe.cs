using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.Linq;
using Godot;

namespace ScpcbD.Tools;

/// <summary>
/// --allocprobe[=seconds]: listens to the runtime's GC AllocationTick events (one per ~100 KB allocated) and,
/// every N seconds (default 10), appends the top allocated types to allocprobe.log in the scpcb-d folder.
/// </summary>
public sealed class AllocProbe : EventListener
{
    public static AllocProbe? Instance;
    readonly ConcurrentDictionary<string, long> _bytes = new();
    long _total;

    protected override void OnEventSourceCreated(EventSource src)
    {
        if (src.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(src, EventLevel.Verbose, (EventKeywords)0x1); // GC keyword
    }

    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (e.EventName == null || !e.EventName.StartsWith("GCAllocationTick") || e.Payload == null) return;
        int ti = e.PayloadNames!.IndexOf("TypeName"), ai = e.PayloadNames.IndexOf("AllocationAmount64");
        if (ai < 0) ai = e.PayloadNames.IndexOf("AllocationAmount");
        string type = ti >= 0 ? e.Payload[ti]?.ToString() ?? "?" : "?";
        long amt = ai >= 0 ? System.Convert.ToInt64(e.Payload[ai]) : 100_000;
        _bytes.AddOrUpdate(type, static (_, a) => a, static (_, v, a) => v + a, amt);
        System.Threading.Interlocked.Add(ref _total, amt);
    }

    public string Report(double seconds)
    {
        var top = _bytes.OrderByDescending(kv => kv.Value).Take(25).ToList();
        long total = System.Threading.Interlocked.Exchange(ref _total, 0);
        _bytes.Clear();
        return $"--- {System.DateTime.Now:HH:mm:ss} {total / 1048576.0 / seconds:0.00} MB/s sampled\n" +
               string.Join("\n", top.Select(kv => $"{kv.Value / 1048576.0 / seconds,7:0.000} MB/s  {kv.Key}"));
    }
}

/// <summary>Node that writes the probe's report periodically.</summary>
public partial class AllocProbeNode : Node
{
    public double Period = 10;
    double _t;
    public override void _Ready() { ProcessMode = ProcessModeEnum.Always; AllocProbe.Instance ??= new AllocProbe(); }
    public override void _Process(double delta)
    {
        _t += delta;
        if (_t < Period) return;
        var r = AllocProbe.Instance!.Report(_t); _t = 0;
        System.IO.File.AppendAllText(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "allocprobe.log"), r + "\n");
    }
}
