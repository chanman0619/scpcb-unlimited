using System.Diagnostics;
using System.Text;

namespace ScpcbD.Core;

/// <summary>Times the stages of loading a game: one "load:" line at the end, ms per stage.</summary>
public static class LoadTimer
{
    static readonly Stopwatch Sw = new();
    static long _last;
    static int _gc;
    static readonly StringBuilder Line = new();

    public static void Start() { Sw.Restart(); _last = 0; Line.Clear(); _gc = System.GC.CollectionCount(2); }

    public static void Mark(string stage)
    {
        if (!Sw.IsRunning) return;
        long now = Sw.ElapsedMilliseconds;
        int gc = System.GC.CollectionCount(2);
        Line.Append($" {stage} {now - _last}" + (gc != _gc ? $"(gc{gc - _gc})" : ""));
        _gc = gc;
        _last = now;
    }

    public static void End()
    {
        if (!Sw.IsRunning) return;
        Mark("rest");
        Godot.GD.Print($"load: {Sw.ElapsedMilliseconds} ms |{Line}");
        Sw.Stop();
        LoadProf.Print();
        ScpcbD.World.TextureCache.SavePrefetchList();
    }
}
