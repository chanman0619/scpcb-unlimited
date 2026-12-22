using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using Players = ScpcbD.Player.Players;

namespace ScpcbD.Game;

/// <summary>
/// Test (--netstress, every machine of a co-op game; user 2026-12-21: "a stress test with a 4 player lobby looking for
/// fps drops ... spawn a player in each of the far corners of the map"). Once everyone is in: 40 s all together at the
/// start, then the host sends each player to a different far corner of the facility (the rooms furthest out on each
/// diagonal) for two minutes. Every machine's own player wanders about the whole time (walks, turning now and then),
/// and every 5 s each machine logs its frame rate (average, worst frame, frames over 25 ms), where its player is, the
/// floor under them and, on the host, where every player's body is and how far apart they are.
/// The spike recorder (--spikelog=FILE) says what each slow frame was spent on.
/// </summary>
public partial class GameRoot
{
    int _stressT0 = -1, _stressTurnAt, _stressN, _stressSlow, _stressLog;
    bool _stressSpread, _stressDone;
    readonly System.Collections.Generic.Dictionary<string, double> _stressProf = new();
    double _stressSum, _stressWorst;
    const int StressSpreadAt = 70 * 40, StressEnd = 70 * 160;

    void StressTick(double delta)
    {
        if (!CmdArgs.All.Contains("--netstress") || _player == null) return;
        double ms = delta * 1000;
        if (_stressT0 >= 0) { _stressN++; _stressSum += ms; if (ms > _stressWorst) _stressWorst = ms; if (ms > 25) _stressSlow++; }
        if (_stressT0 < 0)
        {
            // everyone in: the host sees all the others' bodies; a joiner just starts once it's in the game
            int want = CoopNet.I is { } n ? n.Members.Count - 1 : 0;
            bool ready = !CoopNet.Active || !CoopNet.IsHost || _remotes.Values.Count(r => r.Pc != null) >= want;
            if (!ready && _frames % 350 == 0) GD.Print($"[stress] waiting: {_remotes.Values.Count(r => r.Pc != null)} of {want} others in");
            if (!ready) return;
            _stressT0 = _frames; _stressTurnAt = _frames + 70 * 3;
            GD.Print($"[stress] start: {Players.All.Count} players here, {(CoopNet.IsHost ? "host" : "joiner")}");
            return;
        }
        int t = _frames - _stressT0;
        // wander: walk, a new heading every 2-5 s (ForceMove walks forward; walls stop it, the next turn frees it)
        _player.ForceMove = t < StressEnd ? 1 : 0;
        if (_frames >= _stressTurnAt) { _player.YawDeg += (float)GD.RandRange(60, 200); _stressTurnAt = _frames + (int)GD.RandRange(140, 350); }
        if (t >= StressSpreadAt && !_stressSpread) { _stressSpread = true; if (CoopNet.IsHost || !CoopNet.Active) StressSpread(); }
        if (t / 350 > _stressLog && _stressN > 0)
        {
            _stressLog = t / 350;
            var me = _player.GlobalPosition;
            var floor = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(me + Vector3.Up * 0.5f, me + Vector3.Down * 3f, 1));
            string fl = floor.Count > 0 ? $"{((Vector3)floor["position"]).Y:0.00}" : "NONE";
            string others = "";
            if (CoopNet.IsHost || !CoopNet.Active)
                others = " | " + string.Join(", ", Players.All.Where(p => p != _player).Select(p => $"P{p.Slot} {p.Room?.Template.Name ?? "?"} y{p.GlobalPosition.Y:0.0} {p.GlobalPosition.DistanceTo(me):0}m"));
            GD.Print($"[stress] t={t / 70}s {(t < StressSpreadAt ? "together" : t < StressEnd ? "spread" : "done")}: fps {1000 * _stressN / _stressSum:0} avg, worst {_stressWorst:0} ms, {_stressSlow} frames > 25 ms | me {_facility.PlayerRoom?.Template.Name} y{me.Y:0.00} floor {fl}{others}"
                + $" | nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0} draws {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} phys {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.0} ms proc {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0} ms");
            // script time per second over the stretch (Prof, the spike recorder's timers)
            var top = ScpcbD.Core.Prof.Times.Select(kv => (kv.Key, d: (kv.Value - _stressProf.GetValueOrDefault(kv.Key)) / 5)).OrderByDescending(x => x.d).Take(8);
            GD.Print("[stress]   ms/s: " + string.Join(", ", top.Select(x => $"{x.Key} {x.d:0.0}")));
            foreach (var kv in ScpcbD.Core.Prof.Times) _stressProf[kv.Key] = kv.Value;
            _stressN = 0; _stressSum = 0; _stressWorst = 0; _stressSlow = 0;
        }
        if (CmdArgs.All.Contains("--nodecensus") && t / (70 * 30) > _censusN) { _censusN = t / (70 * 30); NodeCensus(); }
        if (t >= StressEnd && !_stressDone) { _stressDone = true; GD.Print("[stress] done"); }
    }

    /// <summary>Each player to a different far corner: the ground-level room furthest out on each diagonal.</summary>
    void StressSpread()
    {
        var rooms = _facility.Layout.Rooms.Where(r => Mathf.Abs(r.Y) < 1 && r.Template.Name is not ("pocketdimension" or "dimension1499" or "gatea" or "room860" or "173")).ToList();
        (int sx, int sz)[] corners = { (-1, -1), (1, 1), (1, -1), (-1, 1) };
        var players = Players.All.ToList();
        for (int i = 0; i < players.Count && i < corners.Length; i++)
        {
            var (sx, sz) = corners[i];
            var r = rooms.OrderByDescending(x => sx * x.X + sz * x.Z).First();
            var at = r.Waypoints.Count > 0 ? r.Waypoints[0] : new System.Numerics.Vector3(r.X, r.Y, r.Z);
            players[i].Teleport(Units.FromBlitz(at.X, at.Y + 0.4f, at.Z), 0);
            GD.Print($"[stress] P{players[i].Slot} to the {(sz < 0 ? "south" : "north")}-{(sx < 0 ? "west" : "east")} corner: {r.Template.Name} at ({r.X:0},{r.Z:0})");
        }
    }

    int _censusN;
    Dictionary<string, int>? _census0, _censusPrev;
    /// <summary>--nodecensus: the scene's nodes counted by kind (class, parent's name and its own with digits dropped)
    /// every 30 s; prints the kinds that grew since the last count and since the first (the slow node growth seen in the
    /// stress test, user 2026-12-21: "look at what may be causing the leak").</summary>
    void NodeCensus()
    {
        var now = new Dictionary<string, int>();
        var stack = new Stack<Node>(); stack.Push(GetTree().Root);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"[0-9@]+", "#");
            string pn = n.GetParent()?.Name ?? ""; var key = $"{n.GetClass()} {(pn.StartsWith("SCP-") ? pn : Strip(pn))}/{Strip(n.Name)}";
            if (n is AudioStreamPlayer3D) key += $" in {Strip(n.GetParent()?.GetParent()?.Name ?? "")} ({n.GetParent()?.GetType().Name})";
            now[key] = now.GetValueOrDefault(key) + 1;
            foreach (var c in n.GetChildren()) stack.Push(c);
        }
        int orphans = (int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount);
        if (_census0 == null) { _census0 = now; _censusPrev = now; GD.Print($"[census] baseline: {now.Values.Sum()} in the tree, {orphans} orphans"); return; }
        string Grew(Dictionary<string, int> from) => string.Join(", ", now.Select(kv => (kv.Key, d: kv.Value - from.GetValueOrDefault(kv.Key))).Concat(from.Where(kv => !now.ContainsKey(kv.Key)).Select(kv => (kv.Key, d: -kv.Value))).Where(x => x.d != 0).OrderByDescending(x => System.Math.Abs(x.d)).Take(12).Select(x => $"{x.Key} {x.d:+0;-0}"));
        GD.Print($"[census] {now.Values.Sum()} in the tree, {orphans} orphans, {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0} nodes | last 30 s: {Grew(_censusPrev!)}");
        GD.Print($"[census]   since the first count: {Grew(_census0)}");
        _censusPrev = now;
    }
}
