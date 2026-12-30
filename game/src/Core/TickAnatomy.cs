using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Core;

/// <summary>Dev (--tickanat): where a physics tick goes, every 10 s: the nodes' own ticks, the physics engine's step after
/// them, and the frame's nodes; then how many nodes of each class tick, and the physics engine's counts.</summary>
public static partial class TickAnatomy
{
    static int _tries; static long _mark; static double _nodes, _step, _frameNodes; static int _ticks, _frames; static ulong _next = 25000;
    static long Now => System.Diagnostics.Stopwatch.GetTimestamp();
    static double Ms(long from) => (Now - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

    public static void Ensure(Node on)
    {
        if (!CmdArgs.All.Contains("--tickanat")) return;
        AllocTypes.Start(); on.AddChild(new Edge { First = true, ProcessPriority = int.MinValue, ProcessPhysicsPriority = int.MinValue, Name = "AnatFirst" });
        on.AddChild(new Edge { ProcessPriority = int.MaxValue, ProcessPhysicsPriority = int.MaxValue, Name = "AnatLast" });
    }

    sealed partial class Edge : Node
    {
        public bool First;
        static string GcInfo() { var i = System.GC.GetGCMemoryInfo(System.GCKind.Ephemeral); return $"gen {i.Generation} promoted {i.PromotedBytes >> 10} KB, pinned {i.PinnedObjectsCount}, to finalise {i.FinalizationPendingCount}, {i.PauseDurations[0].TotalMilliseconds:0.0} ms"; }
        static long _bt, _tickB, _frameB, _thisB;
        static long _bytes; static int[] _gc10 = { 0, 0, 0 }; static System.TimeSpan _pause10;
        static int[] _gcs = { 0, 0, 0 }; static System.TimeSpan _pause; static int[] Gcs => new[] { System.GC.CollectionCount(0), System.GC.CollectionCount(1), System.GC.CollectionCount(2) };
        static readonly List<double> _each = new();   // every tick's own time: the slow ones are what drops frames
        static bool _after;   // the last thing that ran was a tick's last node: the time since is the engine's step
        static long _p;
        public override void _PhysicsProcess(double d)
        {
            using (LoadProf.T(First ? "EDGE.tick>" : "EDGE.<tick")) { }
            if (First) { if (_after) _step += Ms(_mark); _after = false; LoadProf.NewTick(); _bt = System.GC.GetAllocatedBytesForCurrentThread(); _gcs = Gcs; _pause = System.GC.GetTotalPauseDuration(); _mark = Now; }
            else {
                _tickB += System.GC.GetAllocatedBytesForCurrentThread() - _bt;
                if (Ms(_mark) > 12 && Time.GetTicksMsec() > 25000) GD.Print($"[slow] tick {Tick.Frame} {Ms(_mark):0.0} ms, gc {string.Join("/", Gcs.Zip(_gcs, (a, b) => a - b))} paused {(System.GC.GetTotalPauseDuration() - _pause).TotalMilliseconds:0.0}: {LoadProf.TickTop(4)}");
                _nodes += Ms(_mark); _each.Add(Ms(_mark)); _ticks++; _mark = Now; _after = true; }
        }
        public override void _Process(double d)
        {
            using (LoadProf.T(First ? "EDGE.frame>" : "EDGE.<frame")) { }
            if (First) { if (_after) _step += Ms(_mark); _after = false; _p = Now; _bt = System.GC.GetAllocatedBytesForCurrentThread(); return; }
            _frameB += System.GC.GetAllocatedBytesForCurrentThread() - _bt;
            _frameNodes += Ms(_p); _frames++;
            if (Time.GetTicksMsec() < _next) return;
            _next = Time.GetTicksMsec() + 10000;
            GD.Print($"[anat] a tick: nodes {_nodes / _ticks:0.00} ms, engine step {_step / _ticks:0.00} ms | a frame: nodes {_frameNodes / _frames:0.00} ms | {_ticks} ticks {_frames} frames"
                + $" | bodies awake {Performance.GetMonitor(Performance.Monitor.Physics3DActiveObjects)} pairs {Performance.GetMonitor(Performance.Monitor.Physics3DCollisionPairs)} islands {Performance.GetMonitor(Performance.Monitor.Physics3DIslandCount)}");
            if (_each.Count > 0) { _each.Sort(); double At(double k) => _each[(int)((_each.Count - 1) * k)]; GD.Print($"[anat] ticks: half under {At(0.5):0.00} ms, 95% under {At(0.95):0.00}, 99% under {At(0.99):0.00}, worst {_each[^1]:0.00}, {_each.Count(x => x > 12)} of {_each.Count} over 12 ms | .NET: {(System.GC.GetTotalAllocatedBytes() - _bytes) / 1024.0 / _ticks:0} KB a tick (ticks {_tickB / 1024.0 / _ticks:0}, frames {_frameB / 1024.0 / _ticks:0}, all this thread {(System.GC.GetAllocatedBytesForCurrentThread() - _thisB) / 1024.0 / _ticks:0}), last pause {GcInfo()}, collections {string.Join("/", Gcs.Zip(_gc10, (a, b) => a - b))}, paused {(System.GC.GetTotalPauseDuration() - _pause10).TotalMilliseconds:0} ms in all, heap {System.GC.GetTotalMemory(false) >> 20} MB"); _each.Clear(); _tickB = _frameB = 0; _thisB = System.GC.GetAllocatedBytesForCurrentThread(); _bytes = System.GC.GetTotalAllocatedBytes(); _gc10 = Gcs; _pause10 = System.GC.GetTotalPauseDuration(); }
            AllocTypes.Print(); LoadProf.Print();   // (with --loadprof: the classes' own timers over the stretch)
            if (CmdArgs.All.Contains("--anatstep") && _tries++ == 1)
            {
                foreach (var a in GetTree().Root.FindChildren("*", "AudioStreamPlayer3D", true, false)) { var p = (AudioStreamPlayer3D)a; if (p.Playing) GD.Print($"[anat] playing {p.Stream?.ResourcePath}{(p.Stream?.ResourcePath == "" ? p.GetPath().ToString()[^50..] : "")} max {p.MaxDistance:0} far {p.GlobalPosition.DistanceTo(GetViewport().GetCamera3D().GlobalPosition):0}"); p.StreamPaused = true; p.SetPhysicsProcessInternal(false); }
                GD.Print("[anat] 3D sounds off");
            }
            _nodes = _step = _frameNodes = 0; _ticks = _frames = 0;
            if (!CmdArgs.All.Contains("--tickkinds")) { _p = Now; _after = false; return; }   // (the count goes through every node: more garbage than ten seconds of play)
            var phys = new Dictionary<string, int>(); var proc = new Dictionary<string, int>(); var all = new Dictionary<string, int>();
            var st = new Stack<Node>(); st.Push(GetTree().Root);
            while (st.Count > 0)
            {
                var n = st.Pop(); foreach (var c in n.GetChildren(true)) st.Push(c);
                string k = n.GetScript().Obj != null ? n.GetType().Name : n.GetClass();
                void Add(Dictionary<string, int> t, string key) => t[key] = t.GetValueOrDefault(key) + 1;
                Add(all, k);
                if (n.IsPhysicsProcessing()) Add(phys, k); if (n.IsPhysicsProcessingInternal()) Add(phys, k + "*");
                if (n.IsProcessing()) Add(proc, k); if (n.IsProcessingInternal()) Add(proc, k + "*");
                if (n is AnimatableBody3D) Add(all, "(animatable)");
                if (n is Area3D { Monitoring: true }) Add(all, "(area watching)");
            }
            static string Top(Dictionary<string, int> t, int k) => string.Join(", ", t.OrderByDescending(x => x.Value).Take(k).Select(x => $"{x.Key} {x.Value}"));
            GD.Print($"[anat] ticking ({phys.Values.Sum()}): {Top(phys, 24)}\n[anat] each frame ({proc.Values.Sum()}): {Top(proc, 24)}\n[anat] all: {Top(all, 26)}");
            _p = Now; _after = false;
        }
    }
}
