using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace ScpcbD.Game;

/// <summary>
/// Frame-spike recorder for manual play-tests. Appends to scpcb-d/spikes.log (flushed per line, so a tail can watch it):
///   HITCH  one slow frame (>= 40 ms, or >= 25 ms and 3x the running median)
///   LOW    a second whose average fps was under 40
///   MARK   the player pressed F8 ("that felt bad")
///   STAT   every 10 s: average/worst for the stretch, so fine rooms show up too
/// Each line splits the time (script process / physics / render CPU / GPU), adds GC pauses, shader pipeline
/// compilations, node and texture growth, the top Prof/event timers and where the player is.
/// On in debug runs (the editor exe, which is how the game is launched); --no-spikelog turns it off.
/// </summary>
public partial class SpikeRecorder : Node
{
    public Func<string> Context = () => "";
    public Func<bool> Active = () => true;

    StreamWriter? _w;
    long _tick0; readonly double[] _ring = new double[120]; int _ringN, _ringI; double _median = 16.7;
    int _warmup = 120;
    readonly Dictionary<string, double> _prevProf = new(), _prevEv = new(), _frame = new(), _window = new();
    int _pipes0; long _gcPause0; int _gc0, _gc1, _gc2; long _alloc0; double _nodes0, _tex0;
    // 1-second window
    double _wT, _wWorst; int _wN, _wHitches; long _wAllocStart; double _wGcMs; int _wPipes;
    // 10-second stat
    double _sT, _sWorst; int _sN, _sHitches; readonly HashSet<string> _sRooms = new();
    readonly Queue<(double ms, string room)> _recent = new();
    double _clock;
    Rid _vp;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        ProcessPriority = 1000; // after everyone else's _Process
        var path = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "spikes.log"));
        // --spikelog=<file>: a private log (my own test runs), so the shared spikes.log stays the user's
        if (System.Array.Find(ScpcbD.Core.CmdArgs.All, x => x.StartsWith("--spikelog=")) is { } own) path = Path.GetFullPath(own[11..]);
        try { _w = new StreamWriter(path, append: true) { AutoFlush = true }; }
        catch (Exception e) { GD.PrintErr($"spikelog: can't open {path}: {e.Message}"); return; }
        _vp = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(_vp, true);
        _w.WriteLine($"=== session {DateTime.Now:yyyy-MM-dd HH:mm:ss} args [{string.Join(" ", ScpcbD.Core.CmdArgs.All)}] {DisplayServer.WindowGetSize()} vsync {DisplayServer.WindowGetVsyncMode()} gpu {RenderingServer.GetVideoAdapterName()}");
        GD.Print($"spikelog: {path}");
        Baseline();
    }

    public override void _EnterTree() => ScpcbD.Core.FastExit.BeforeExit += Close;
    void Close() { if (IsInstanceValid(this)) _ExitTree(); }
    public override void _ExitTree() { ScpcbD.Core.FastExit.BeforeExit -= Close; _w?.WriteLine($"=== end {DateTime.Now:HH:mm:ss}"); _w?.Dispose(); _w = null; }

    void Baseline()
    {
        _gcPause0 = (long)GC.GetTotalPauseDuration().TotalMicroseconds;
        _gc0 = GC.CollectionCount(0); _gc1 = GC.CollectionCount(1); _gc2 = GC.CollectionCount(2);
        _alloc0 = GC.GetTotalAllocatedBytes();
        _nodes0 = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
        _tex0 = Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed);
    }

    static void Diff(Dictionary<string, double> now, Dictionary<string, double> prev, Dictionary<string, double> into, string prefix)
    {
        foreach (var (k, v) in now)
        {
            double d = v - prev.GetValueOrDefault(k);
            if (d < 0) d = v; // someone else (--profev / --frame-spikes) cleared the table
            if (d > 0.01) into[prefix + k] = into.GetValueOrDefault(prefix + k) + d;
            prev[k] = v;
        }
        if (now.Count == 0) prev.Clear();
    }

    /// <summary>The costliest annex modules (their "annex NNN" keys), so a slow Annex total names its module.</summary>
    /// <summary>How many timers a LOW line lists (env SPIKETOP, default 6).</summary>
    static readonly int TopN = int.TryParse(System.Environment.GetEnvironmentVariable("SPIKETOP"), out var tn) ? tn : 6;

    static string TopAnnex(Dictionary<string, double> d, int n)
    {
        var a = d.Where(kv => kv.Key.StartsWith("annex ", StringComparison.Ordinal) || kv.Key.StartsWith("(069", StringComparison.Ordinal) || kv.Key.StartsWith("(nav by", StringComparison.Ordinal)).OrderByDescending(kv => kv.Value).Take(n).ToList();
        return a.Count == 0 ? "-" : string.Join(", ", a.Select(kv => $"{(kv.Key.StartsWith("annex ") ? kv.Key[6..] : kv.Key)} {kv.Value:0.0}"));
    }

    static string Top(Dictionary<string, double> d, int n) =>
        d.Count == 0 ? "-" : string.Join(", ", d.OrderByDescending(kv => kv.Value).Take(n).Select(kv => $"{kv.Key} {kv.Value:0.0}"));

    public override void _Input(InputEvent e)
    {
        if (_w == null || e is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F8 }) return;
        double worst = _recent.Count > 0 ? _recent.Max(r => r.ms) : 0, avg = _recent.Count > 0 ? _recent.Average(r => r.ms) : 0;
        string rooms = string.Join(">", _recent.Select(r => r.room).Distinct());
        Write("MARK", $"last 3 s: avg {avg:0.0} ms ({1000 / Math.Max(avg, 0.1):0} fps) worst {worst:0.0} ms, rooms {rooms} | top(1 s) {Top(_window, 6)}");
        ScpcbD.Core.Messages.Show("Frame-time mark saved (F8)", 140);
    }

    void Write(string kind, string body) =>
        _w?.WriteLine($"[{DateTime.Now:HH:mm:ss}] t={_clock:0.0}s {kind} {body} | {Context()}");

    public override void _Process(double delta)
    {
        if (_w == null) return;
        // the wall clock: the engine's own delta stops at max_physics_steps_per_frame steps (about 41 ms), however long a freeze was (2026-12-31)
        long tick = System.Diagnostics.Stopwatch.GetTimestamp(); double ms = _tick0 == 0 ? delta * 1000.0 : (tick - _tick0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; _tick0 = tick; delta = ms / 1000.0;
        _frame.Clear();
        Diff(ScpcbD.Core.Prof.Times, _prevProf, _frame, "");
        Diff(Events.EventSystem.ProfileTimes, _prevEv, _frame, "ev:");

        long gcPause = (long)GC.GetTotalPauseDuration().TotalMicroseconds;
        int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
        long alloc = GC.GetTotalAllocatedBytes();
        double nodes = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
        double tex = Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed);
        int pipesTotal = (int)(Performance.GetMonitor(Performance.Monitor.PipelineCompilationsCanvas) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh)
            + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw)
            + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization));
        int pipes = Math.Max(0, pipesTotal - _pipes0); _pipes0 = pipesTotal; // the monitors are running totals

        if (!Active() || GetTree().Paused)
        {
            _warmup = 90; _ringN = 0; _wT = 0; _wN = 0; _wWorst = 0; _wHitches = 0; _window.Clear(); _recent.Clear();
            _gcPause0 = gcPause; _gc0 = g0; _gc1 = g1; _gc2 = g2; _alloc0 = alloc; _nodes0 = nodes; _tex0 = tex; _wAllocStart = alloc; _wGcMs = 0; _wPipes = 0; ScpcbD.World.Npcs.NpcMotion.Stats.Clear();
            return;
        }
        _clock += delta;
        double gcMs = (gcPause - _gcPause0) / 1000.0;
        int dg0 = g0 - _gc0, dg1 = g1 - _gc1, dg2 = g2 - _gc2;
        double allocKb = (alloc - _alloc0) / 1024.0, dNodes = nodes - _nodes0, dTexMb = (tex - _tex0) / (1024.0 * 1024.0);
        _gcPause0 = gcPause; _gc0 = g0; _gc1 = g1; _gc2 = g2; _alloc0 = alloc; _nodes0 = nodes; _tex0 = tex;
        foreach (var (k, v) in _frame) _window[k] = _window.GetValueOrDefault(k) + v;

        string room = RoomName();
        _recent.Enqueue((ms, room));
        while (_recent.Count > 180) _recent.Dequeue();
        if (_warmup > 0) { if (_warmup < 90 && ms >= 60) Write("HITCH", $"{ms:0.0}ms (just after a pause or a load) alloc {allocKb:0}KB nodes {dNodes:+0;-0} | top {Top(_frame, 5)}"); _warmup--; _wAllocStart = alloc; return; }

        // running median of the last 120 frames, refreshed every 30
        _ring[_ringI] = ms; _ringI = (_ringI + 1) % _ring.Length; if (_ringN < _ring.Length) _ringN++;
        if (_ringI % 30 == 0 && _ringN >= 30) { var s = _ring.Take(_ringN).OrderBy(x => x).ToArray(); _median = s[s.Length / 2]; }

        bool hitch = ms >= 40 || (ms >= 25 && ms > 3 * _median);
        if (hitch)
        {
            double proc = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000, phys = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000;
            double rcpu = RenderingServer.ViewportGetMeasuredRenderTimeCpu(_vp) + RenderingServer.GetFrameSetupTimeCpu(), rgpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(_vp);
            string gc = dg0 + dg1 + dg2 > 0 || gcMs > 0.05 ? $" GC gen{(dg2 > 0 ? 2 : dg1 > 0 ? 1 : 0)} pause {gcMs:0.0}ms" : "";
            Write("HITCH", $"{ms:0.0}ms (median {_median:0.0}) | proc {proc:0.0} phys {phys:0.0} rcpu {rcpu:0.0} rgpu {rgpu:0.0}{gc} alloc {allocKb:0}KB" +
                $"{(pipes > 0 ? $" shaders +{pipes}" : "")}{(Math.Abs(dNodes) >= 1 ? $" nodes {nodes:0}({dNodes:+0;-0})" : "")}{(Math.Abs(dTexMb) >= 0.5 ? $" tex {tex / 1048576:0}MB({dTexMb:+0;-0})" : "")} | top {Top(_frame, 9)} | slide {Bodies()}");
            _wHitches++; _sHitches++;
        }

        _wT += delta; _wN++; _wWorst = Math.Max(_wWorst, ms); _wGcMs += gcMs; _wPipes += pipes;
        if (_wT >= 1)
        {
            double avgFps = _wN / _wT;
            if (avgFps < 40)
                Write("LOW", $"{avgFps:0} fps avg over {_wT:0.0}s (worst {_wWorst:0.0}ms, {_wHitches} hitches) | proc {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0} phys {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.0}" +
                    $" rgpu {RenderingServer.ViewportGetMeasuredRenderTimeGpu(_vp):0.0} draws {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} prims {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000}k" +
                    $" GC {_wGcMs:0.0}ms alloc {(alloc - _wAllocStart) / 1048576.0:0.0}MB/s{(_wPipes > 0 ? $" shaders +{_wPipes}" : "")} | top/s {Top(_window, TopN)} | annex/s {TopAnnex(_window, 10)} | slide/s {Bodies()}");
            _sT += _wT; _sN += _wN; _sWorst = Math.Max(_sWorst, _wWorst); _sRooms.Add(room);
            _wT = 0; _wN = 0; _wWorst = 0; _wHitches = 0; _wGcMs = 0; _wPipes = 0; _window.Clear(); _wAllocStart = alloc; ScpcbD.World.Npcs.NpcMotion.Stats.Clear();
            if (_sT >= 10)
            {
                Write("STAT", $"{_sN / _sT:0} fps avg over {_sT:0}s, worst {_sWorst:0.0}ms, {_sHitches} hitches, rooms {string.Join(">", _sRooms)}, nodes {nodes:0}, mem {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576:0}MB+{GC.GetTotalMemory(false) / 1048576}MB managed");
                _sT = 0; _sN = 0; _sWorst = 0; _sHitches = 0; _sRooms.Clear();
            }
        }
    }

    public Func<string> RoomName = () => "-";

    /// <summary>The three bodies whose MoveAndSlide cost most this second: name, ms/calls, worst call, most contacts and with what.</summary>
    static string Bodies()
    {
        var st = ScpcbD.World.Npcs.NpcMotion.Stats;
        if (st.Count == 0) return "-";
        return string.Join("; ", st.Where(kv => GodotObject.IsInstanceValid(kv.Key)).OrderByDescending(kv => kv.Value.Ms).Take(3).Select(kv =>
        {
            var b = kv.Key; var v = kv.Value; var p = b.GlobalPosition / ScpcbD.Core.Units.BlitzToMeters;
            string hit = v.Hit != null && GodotObject.IsInstanceValid(v.Hit) ? v.Hit.Name.ToString() + (v.Hit.GetParent() is { } hp ? "<" + hp.Name : "") : "-";
            return $"{b.Name} {v.Ms:0.0}ms/{v.Calls} max {v.MaxMs:0.00} hits {v.MaxHits}@{hit} steps {v.Steps} at ({p.X:0.0},{p.Y:0.0},{-p.Z:0.0}) vel {b.Velocity.Length():0.00} floor {(b.IsOnFloor() ? 1 : 0)} wall {(b.IsOnWall() ? 1 : 0)}";
        }));
    }
}
