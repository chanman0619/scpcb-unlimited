using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>--aistats: every ten seconds, what the whole population is doing: how many of each goal, who has somewhere to go and isn't
/// getting there (and in which rooms), how crowded they stand, how many are dead. The stress test of 2027-01-01 (99 of each).</summary>
public partial class NpcHuman
{
    static readonly bool StatsOn = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--aistats") >= 0;
    static int _statT; static int _statN;
    Vector3 _statAt; int _statStill; bool _statSeen;
    static readonly Dictionary<string, int> _fled = new();
    readonly Dictionary<string, float> _scares = new();
    void StatFear(string what, float by) { if (!StatsOn || Role == HumanRole.Guard) return; _scares[what] = _scares.GetValueOrDefault(what) + by; }
    /// <summary>Running from now on: by which line of code, and what had frightened them most lately.</summary>
    void StatFlee(int line)
    {
        string k = $"{Role}@{line} {(_scares.Count == 0 ? "-" : _scares.MaxBy(x => x.Value).Key)}"; _fled[k] = _fled.GetValueOrDefault(k) + 1; _scares.Clear();
    }
    internal static long StatLooks, StatRays, StatSaved;

    internal static void Stats()
    {
        if (!StatsOn || ++_statT < 700) return;
        _statT = 0; _statN++;
        var live = _all.Where(h => IsInstanceValid(h) && h.Autonomous && h.Role != HumanRole.None).ToList();
        var up = live.Where(h => !h.IsDead && !h.Vanished).ToList();
        string Goals(HumanRole r) => string.Join(" ", up.Where(h => h.Role == r).GroupBy(h => h.KnockedOut > 0 ? "(out cold)" : h._goal == Goal.Idle ? h._goalTimer > 0 ? "Idle(waiting)" : "Idle(nothing)" : h._goal.ToString()).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}{g.Count()}"));
        int stuck = 0, crowd = 0; var where = new Dictionary<string, int>();
        foreach (var h in up)
        {
            var at = h.GlobalPosition;
            bool still = h._statSeen && at.DistanceTo(h._statAt) < 1.5f && h._route.Count > 0 && h._goal is not (Goal.Hold or Goal.Surrender or Goal.Fight or Goal.Shoot);
            h._statStill = still ? h._statStill + 1 : 0; h._statSeen = true; h._statAt = at;
            if (h._statStill >= 2)
            {
                stuck++; string k = $"{Population.RoomAt(at)?.Template.Name ?? "-"}/{h._goal}"; where[k] = where.GetValueOrDefault(k) + 1;
            }
            if (up.Count(o => o != h && o.At.DistanceSquaredTo(at) < 4) >= 5) crowd++;
        }
        if (_statN == 5) GD.Print("[ai]   idle D: " + string.Join(" | ", up.Where(h => h._goal == Goal.Idle && h.Role == HumanRole.ClassD && h.KnockedOut <= 0).Take(10).Select(h => $"{h.Name} hp{h.Health:0} st{h.Stamina:0} fear{h.Fear:0} timer{h._goalTimer:0} group{h.Group?.Members.Count ?? 0} {Population.RoomAt(h.GlobalPosition)?.Template.Name}")));
        GD.Print($"[ai] {_statN * 10} s: up D{up.Count(h => h.Role == HumanRole.ClassD)} G{up.Count(h => h.Role == HumanRole.Guard)} R{up.Count(h => h.Role == HumanRole.Scientist)}, bodies {live.Count(h => h.IsDead)}, groups {Groups.Count}, stuck 20 s+ {stuck}, packed {crowd}, looks {StatLooks}, rays {StatRays}, rays saved {StatSaved}"
            + $"\n[ai]   D: {Goals(HumanRole.ClassD)}\n[ai]   G: {Goals(HumanRole.Guard)}\n[ai]   R: {Goals(HumanRole.Scientist)}"
            + (where.Count > 0 ? "\n[ai]   stuck: " + string.Join(", ", where.OrderByDescending(x => x.Value).Take(12).Select(x => $"{x.Key} {x.Value}")) : ""));
        if (_fled.Count > 0) { GD.Print("[ai]   began to run: " + string.Join(", ", _fled.OrderByDescending(x => x.Value).Take(9).Select(x => $"{x.Key} x{x.Value}"))); _fled.Clear(); }
        foreach (var h in up) if (h._goal != Goal.Flee) h._scares.Clear();
        StatLooks = StatRays = StatSaved = 0;
    }
}
