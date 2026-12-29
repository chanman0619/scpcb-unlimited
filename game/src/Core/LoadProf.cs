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
            var (name, t0, child) = St.Pop();
            long dt = Stopwatch.GetTimestamp() - t0;
            Acc.TryGetValue(name, out var a);
            Acc[name] = (a.self + dt - child, a.incl + dt, a.n + 1);
            if (St.Count > 0) { var p = St.Pop(); St.Push((p.name, p.t0, p.child + dt)); }
        }
    }

    public static Scope T(string name)
    {
        if (!On || System.Threading.Thread.CurrentThread.ManagedThreadId != Main) return default;
        St.Push((name, Stopwatch.GetTimestamp(), 0));
        return new Scope(true);
    }

    public static void Print()
    {
        if (!On || Acc.Count == 0) return;
        double ms = 1000.0 / Stopwatch.Frequency;
        Godot.GD.Print("loadprof: " + string.Join(" ", Acc.OrderByDescending(k => k.Value.self)
            .Select(k => $"{k.Key} self {k.Value.self * ms:0} incl {k.Value.incl * ms:0} n{k.Value.n}")));
        Acc.Clear();
    }
}
