using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ScpcbD.Core;

/// <summary>--loadprof: self-time per load helper (annex Box/Prop/Model/Human/...), nested calls subtracted from
/// their caller, printed as a "loadprof:" line after the "load:" line. Costs nothing when off.</summary>
public static class LoadProf
{
    public static readonly bool On = System.Array.IndexOf(CmdArgs.All, "--loadprof") >= 0;
    static readonly int Main = System.Threading.Thread.CurrentThread.ManagedThreadId;
    static readonly Dictionary<string, (long self, long incl, int n)> Acc = new();
    static readonly Stack<(string name, long t0, long child)> St = new();

    public readonly struct Scope : System.IDisposable
    {
        readonly bool _on;
        public Scope(bool on) => _on = on;
        public void Dispose()
        {
            if (!_on) return;
            if (Allocs) { long now = Made(); var (b0, bc) = Bt.Pop(); var nm = St.Peek().name; Bytes[nm] = Bytes.GetValueOrDefault(nm) + now - b0 - bc; if (Bt.Count > 0) { var q = Bt.Pop(); Bt.Push((q.b0, q.child + now - b0)); } }
            var (name, t0, child) = St.Pop();
            long dt = Stopwatch.GetTimestamp() - t0;
            Acc.TryGetValue(name, out var a);
            Acc[name] = (a.self + dt - child, a.incl + dt, a.n + 1);
            if (Gaps) One[name] = One.GetValueOrDefault(name) + dt - child;
            if (St.Count > 0) { var p = St.Pop(); St.Push((p.name, p.t0, p.child + dt)); }
            else if (Gaps) { _gapFrom = name; _gapT = Stopwatch.GetTimestamp(); }
        }
    }

    /// <summary>--loadgaps (with --loadprof): the time between one timed thing and the next, by the two names.</summary>
    static readonly bool Gaps = System.Array.IndexOf(CmdArgs.All, "--loadgaps") >= 0;
    static string _gapFrom = ""; static long _gapT;

    /// <summary>--loadalloc (with --loadprof): the .NET memory each makes, its callees' taken off.</summary>
    static readonly bool Objs = System.Array.IndexOf(CmdArgs.All, "--loadobjs") >= 0;
    static readonly bool Allocs = Objs || System.Array.IndexOf(CmdArgs.All, "--loadalloc") >= 0;
    // --loadobjs: engine wrappers left to finalise instead (what the collector's long pauses are made of), counted in Godot's own table
    static readonly System.Collections.ICollection[] Tables = !Objs ? System.Array.Empty<System.Collections.ICollection>() : typeof(Godot.GodotObject).Assembly.GetType("Godot.DisposablesTracker")!
        .GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Select(f => f.GetValue(null)).OfType<System.Collections.ICollection>().ToArray();
    static long Made() { if (!Objs) return System.GC.GetAllocatedBytesForCurrentThread(); long n = 0; foreach (var t in Tables) n += t.Count; return n * 1024; }
    static readonly Dictionary<string, long> Bytes = new(); static readonly Stack<(long b0, long child)> Bt = new();

    /// <summary>What this tick's time went on (--loadgaps): cleared as each tick starts, read by TickAnatomy at a slow one's end.</summary>
    static readonly Dictionary<string, long> One = new();
    public static void NewTick() { if (Gaps) One.Clear(); }
    public static string TickTop(int k) => string.Join(", ", One.OrderByDescending(x => x.Value).Take(k).Select(x => $"{x.Key} {x.Value * 1000.0 / Stopwatch.Frequency:0.0}"));

    static long _lap; static readonly System.Text.StringBuilder _laps = new();
    /// <summary>The time since the last of these, by the name of the stretch now starting (a long method, line by line).</summary>
    public static void Lap(string next) { if (!On) return; long n = Stopwatch.GetTimestamp(); double ms = (n - _lap) * 1000.0 / Stopwatch.Frequency; _lap = n; if (ms > 5 && ms < 20000) _laps.Append($" <{next} {ms:0}"); if (next == "end") { Godot.GD.Print("laps:" + _laps); _laps.Clear(); } }
    public static Scope T(string name)
    {
        if (!On || System.Threading.Thread.CurrentThread.ManagedThreadId != Main) return default;
        if (Gaps && St.Count == 0 && _gapT != 0)
        {
            string k = $"GAP[{_gapFrom}>{name}]"; long g = Stopwatch.GetTimestamp() - _gapT;
            Acc.TryGetValue(k, out var a); Acc[k] = (a.self + g, a.incl + g, a.n + 1); One[k] = One.GetValueOrDefault(k) + g;
        }
        if (Allocs) Bt.Push((Made(), 0));
        St.Push((name, Stopwatch.GetTimestamp(), 0));
        return new Scope(true);
    }

    public static void Print()
    {
        if (!On || Acc.Count == 0) return;
        double ms = 1000.0 / Stopwatch.Frequency;
        Godot.GD.Print("loadprof: " + string.Join(" ", Acc.OrderByDescending(k => k.Value.self)
            .Select(k => $"{k.Key} self {k.Value.self * ms:0} incl {k.Value.incl * ms:0} n{k.Value.n}")));
        if (Allocs) { Godot.GD.Print("loadalloc (KB): " + string.Join(" ", Bytes.OrderByDescending(k => k.Value).Take(60).Select(k => $"{k.Key.Replace(' ', '_')} {k.Value / 1024}"))); Bytes.Clear(); }
        Acc.Clear();
    }
}
