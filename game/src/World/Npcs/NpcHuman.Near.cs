using System.Collections.Generic;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>Who is near whom, for a big crowd (stress test of 99 each, user 2027-01-01: "see where logic can be improved for AI").
/// Everyone's look around went through everyone in the facility; now they stand in a grid of 24 m squares and only the nine round the
/// looker are asked. And two people who look at each other need one line of sight, not two: whoever looks second within ten ticks (the
/// time between two looks) takes the other's answer. --oldcrowd does it the old way, to compare.</summary>
public partial class NpcHuman
{
    static readonly bool OldCrowd = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--oldcrowd") >= 0;
    const float SightRange = 22, Square = 24;   // (two metres over: the grid may be five ticks old)
    static readonly Dictionary<(int, int), List<NpcHuman>> _grid = new();
    static readonly Stack<List<NpcHuman>> _spare = new();
    static readonly List<NpcHuman> _near = new();
    static ulong _gridAt = ulong.MaxValue; static int _gridCount = -1;

    static (int, int) SquareOf(Vector3 p) => (Mathf.FloorToInt(p.X / Square), Mathf.FloorToInt(p.Z / Square));

    /// <summary>Everyone who may be within <see cref="SightRange"/> of a place (the caller still measures). The list is used again at the next call.</summary>
    static List<NpcHuman> Around(Vector3 p)
    {
        if (OldCrowd || ScpActing > 0) return All;
        ulong f = ScpcbD.Core.Tick.Frame;
        if (f < _gridAt || f - _gridAt >= 5 || _gridCount != _all.Count)
        {
            _gridAt = f; _gridCount = _all.Count;
            foreach (var l in _grid.Values) { l.Clear(); _spare.Push(l); }
            _grid.Clear();
            foreach (var h in _all)
            {
                if (!IsInstanceValid(h) || !h.IsInsideTree()) continue;
                var k = SquareOf(h.At);
                if (!_grid.TryGetValue(k, out var l)) _grid[k] = l = _spare.Count > 0 ? _spare.Pop() : new();
                l.Add(h);
            }
        }
        _near.Clear();
        var (cx, cz) = SquareOf(p);
        for (int x = cx - 1; x <= cx + 1; x++)
            for (int z = cz - 1; z <= cz + 1; z++)
                if (_grid.TryGetValue((x, z), out var l)) _near.AddRange(l);
        return _near;
    }

    // what this one's own rays found at its last look (never an answer taken from someone else, so none is older than ten ticks)
    readonly Dictionary<NpcHuman, bool> _cast = new();
    ulong _castAt;

    /// <summary>Whether this one has a clear line to another, head to head.</summary>
    bool ClearTo(Vector3 eye, NpcHuman h)
    {
        if (!OldCrowd && h._castAt != 0 && ScpcbD.Core.Tick.Frame - h._castAt <= 10 && h._cast.TryGetValue(this, out bool had)) { StatSaved++; return had; }
        StatRays++;
        return _cast[h] = LineOfSight(eye, h.P + Vector3.Up * 1.3f);
    }

    /// <summary>The space a party takes up, for telling at a glance that two are nowhere near each other.</summary>
    static (Vector3 at, float r) Spread(NpcGroup? g, NpcHuman? lone)
    {
        if (g == null) return IsInstanceValid(lone) ? (lone!.At, 0) : (Vector3.Inf, 0);
        var at = Vector3.Zero; float r = 0; int n = 0;
        foreach (var m in g.Members) if (IsInstanceValid(m)) { at += m.At; n++; }
        if (n == 0) return (Vector3.Inf, 0);
        at /= n;
        foreach (var m in g.Members) if (IsInstanceValid(m)) r = Mathf.Max(r, at.DistanceTo(m.At));
        return (at, r);
    }
}
