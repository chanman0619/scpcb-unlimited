using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>
/// Sub-levels (layout 23, user 2026-12-31): an inner zone that holds enough SCPs gets a floor under it, with two shaft rooms on
/// each floor - each a lift and an emergency stairwell. On the grid the lower floor is a region of its own in the rows past the
/// start room, so every lookup by cell goes on working; the shafts (World/SubLevels.cs) carry whatever goes down them across.
/// </summary>
public static class SubLevelSpecs
{
    public const string Up = "room1shaft_up", Down = "room1shaft_down", TramControl = StorageRoomSpecs.Prefix + "lowctl";
    /// <summary>SCPs an inner zone is due before it gets a sub-level (Light's six average 11.5).</summary>
    public const float Crowded = 12f;
    public static bool Is(string name) => name is Up or Down;
    public static bool IsControl(string name) => name.StartsWith(TramControl, StringComparison.Ordinal);

    // the shaft room, Godot room-local metres: its door at z +8, the lobby behind it, the stairwell on the -x side, the lift on the +x side
    public const float HalfW = 6.5f, LobbyZ = 2.4f, LobbyH = 3.4f, Back = -5.35f, Fall = 8f;
    public static readonly Vector3 Cabin = new(4.1f, 0, 0.1f); public const float CabinHalf = 2.05f;
    /// <summary>The stairs: lanes A (-x) and B, the landings on the lobby's side at 0, 4 and 8 m, the turns at 2 and 6.</summary>
    public const float LaneA = -5.0f, LaneB = -2.1f, LaneHalf = 1.25f, NearZ = 0.7f, FarZ = -2.5f, StairDoorX = LaneA, BreakerX = 1.25f;
    /// <summary>The lobby's side of the wall with the doors in it, from the doors' own plane; and the extinguisher's bracket on it.</summary>
    public const float Face = 0.2f, RackX = -3.2f, RackY = 0.42f;

    const float RawPerM = 2048f / 8f / 2f;
    public static void AddTemplates(List<RoomTemplate> list)
    {
        foreach (var (n, d) in new[] { (Up, "A lift and an emergency stairwell down to the sub-level."), (Down, "A lift and an emergency stairwell up from the sub-level.") })
            if (!list.Exists(t => t.Name == n)) list.Add(new RoomTemplate { Id = list.Count, Name = n, Description = d, Shape = RoomShape.Room1, Commonness = 0, DisableDecals = true });
        for (int z = 1; z <= 3; z++) if (!list.Exists(t => t.Name == TramControl + z)) { var t = new RoomTemplate { Id = list.Count, Name = TramControl + z, Description = "A sub-level tram control room.", Shape = RoomShape.Room2, Commonness = 0, DisableDecals = true }; t.Zones[0] = z; list.Add(t); }
    }
    public static (Vector3 min, Vector3 max) Extents(string name) => (new Vector3(-(HalfW + 0.2f), name == Up ? -Fall : 0, -8) * RawPerM, new Vector3(HalfW + 0.2f, name == Up ? LobbyH + 0.4f : Fall + LobbyH, -Back + 0.2f) * RawPerM);
    public static List<(Vector3, Vector3, Vector3)> FloorTris() { float w = (HalfW + 0.2f) * RawPerM; Vector3 a = new(-w, 0, -8 * RawPerM), b = new(w, 0, -8 * RawPerM), c = new(w, 0, (0.2f - Back) * RawPerM), d = new(-w, 0, (0.2f - Back) * RawPerM); return new() { (a, b, c), (a, c, d) }; }
}

/// <summary>One shaft: its room on the upper floor and on the lower one.</summary>
public sealed class ShaftPlacement { public int Parent, Sub, Index; public (int x, int y) UpCell, DownCell; public RoomInstance? Up, Down; }

public sealed partial class MapGenerator
{
    public static readonly bool NoSubLevels = Array.IndexOf(Core.CmdArgs.All, "--nosublevels") >= 0;
    /// <summary>How many SCPs each region is due, by the wings (or the kind) it holds; worked out before anything is carved.</summary>
    public Dictionary<int, float> Due()
    {
        var due = new Dictionary<int, float>();
        foreach (var r in _regions.Where(q => !q.IsSub))
        {
            float n = 0; foreach (var s in AnnexSpecs)
            {
                bool lqz = HasKinds && IsLqzSpec(s); var g = lqz ? (2, KindLqz) : WingGroup(s); if ((r.Type, r.Kind) != g) continue; var w = Wings.Of(s.Number); bool winged = HasWings && g.Item1 < 2 && w != Wing.None;
                if (winged && !r.Wings.Any(p => p.Wing == w)) continue; n += 1f / Math.Max(1, _regions.Count(q => !q.IsSub && (q.Type, q.Kind) == g && (!winged || q.Wings.Any(p => p.Wing == w))));
            }
            due[r.Id] = n;
        }
        return due;
    }

    readonly List<(int parent, int col, int row)> _subs = new();
    /// <summary>Which regions get one, and where on the grid; the map's height grows to hold them. Before the grid is made.</summary>
    void PlanSubs(string seed, List<(int type, int kind, int col, int row)> v3, ref int h)
    {
        _subs.Clear(); if (LayoutVersion < 23 || NoSubLevels) return;
        foreach (var (type, kind, col, row) in v3) { var (x0, y0) = SlotOrigin(col, row); _regions.Add(new ZoneRegion { Id = _regions.Count, Type = type, Kind = kind, X0 = x0, Y0 = y0, W = V3W, H = V3H }); }
        AssignWings(seed); var due = Due(); var slot = v3.Select((s, i) => (s.col, i)).ToDictionary(t => t.i, t => t.col); _regions.Clear();
        int cols = v3.Max(s => s.col) + 1; var taken = new HashSet<(int, int)>();
        foreach (var id in due.Where(d => d.Value >= SubLevelSpecs.Crowded).OrderByDescending(d => d.Value).ThenBy(d => d.Key).Select(d => d.Key))
        {
            int want = slot[id]; var at = Enumerable.Range(0, 4).SelectMany(r => Enumerable.Range(0, cols).OrderBy(c => Math.Abs(c - want)).Select(c => (c, r))).First(c => !taken.Contains(c)); taken.Add(at); _subs.Add((id, at.c, at.r));
        }
        if (_subs.Count > 0) { SubTop = h + 3; h = SubTop + (_subs.Max(s => s.row) + 1) * (V3H + 1) + 2; }
    }
    int SubTop;
    void AddSubs()
    {
        foreach (var (pid, col, row) in _subs)
        {
            var p = _regions[pid]; var g = new ZoneRegion { Id = _regions.Count, Type = p.Type, Kind = p.Kind, Index = p.Index, X0 = MarginW + col * (V3W + 1), Y0 = SubTop + row * (V3H + 1), W = V3W, H = V3H, Parent = pid }; p.Sub = g.Id; _regions.Add(g);
            for (int x = g.X0; x <= g.X1; x++) for (int y = g.Y0; y <= g.Y1; y++) _reg[x, y] = g.Id;
        }
    }
    /// <summary>A lower floor holds the wings of the floor above it.</summary>
    void WingsBelow() { foreach (var g in _regions.Where(q => q.IsSub)) { var p = _regions[g.Parent]; g.Wings.Clear(); foreach (var w in p.Wings) g.Wings.Add(new WingPart(w.Wing, w.X0 - p.X0 + g.X0, w.X1 - p.X0 + g.X0)); } }

    public readonly List<string> ShaftsUnplaced = new();
    /// <summary>Two dead ends on each floor for the shaft rooms, well apart. After the corridors, before the chambers.</summary>
    void PlaceShafts()
    {
        if (_subs.Count == 0) return; var rng = new Random(BlitzRandom.SeedFromString(MapSeed) ^ 0x23E1A7);
        foreach (var g in _regions.Where(q => q.IsSub).ToList())
        {
            List<(int x, int y)> Pick(ZoneRegion r)
            {
                List<((int x, int y) c, (int x, int y) n)> Free() { var l = new List<((int, int), (int, int))>(); for (int y = r.Y0; y <= r.Y1; y++) for (int x = r.X0; x <= r.X1; x++) { if (_t[x, y] != 0) continue; var on = Dirs4.Where(d => M1(x + d.Item1, y + d.Item2) == 1).ToList(); if (on.Count != 1) continue; var n = (x + on[0].Item1, y + on[0].Item2); if (RegionAt(n.Item1, n.Item2) != r.Id || _t[n.Item1, n.Item2] is not (2 or 3) || _fixedName.ContainsKey(n) || _linkRoom.ContainsKey(n)) continue; if (Dirs4.Any(d => _linkRoom.ContainsKey((x + d.Item1, y + d.Item2)))) continue; l.Add(((x, y), n)); } return l; }
                // a floor that is all loops has no dead end left (seed xgci5nq): a cell between corridors, walled off from all but one of them, as a chamber may be
                List<((int x, int y) c, (int x, int y) n)> Between(List<(int x, int y)> had) { var l = new List<((int, int), (int, int))>(); for (int y = r.Y0; y <= r.Y1; y++) for (int x = r.X0; x <= r.X1; x++) { if (_t[x, y] != 0) continue; var on = Dirs4.Select(d => (x: x + d.Item1, y: y + d.Item2)).Where(q => M1(q.x, q.y) == 1).ToList(); if (on.Count < 2 || on.Any(q => RegionAt(q.x, q.y) != r.Id || _t[q.x, q.y] > 4 || _fixedName.ContainsKey(q) || _linkRoom.ContainsKey(q) || had.Contains(q))) continue; foreach (var n in on) if (_t[n.x, n.y] is 2 or 3) { l.Add(((x, y), n)); break; } } return l; }
                var got = new List<(int x, int y)>(); int Far((int x, int y) a, (int x, int y) b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);
                for (int k = 0; k < 2; k++) { var free = Free(); bool wall = free.Count == 0; if (wall) free = Between(got); if (free.Count == 0) break; var t = k == 0 ? free.OrderByDescending(q => Math.Abs(q.c.x - (r.X0 + r.X1) / 2) + rng.Next(3)).First() : free.OrderByDescending(q => Far(q.c, got[0]) + rng.Next(2)).First(); _t[t.c.x, t.c.y] = 1; _t[t.n.x, t.n.y]++; _reg[t.c.x, t.c.y] = r.Id; got.Add(t.c); if (wall) foreach (var d in Dirs4) { var q = (x: t.c.x + d.Item1, y: t.c.y + d.Item2); if (q == t.n || M1(q.x, q.y) == 0) continue; _shut.Add((t.c.x, t.c.y, d.Item1, d.Item2)); _shut.Add((q.x, q.y, -d.Item1, -d.Item2)); } }
                return got;
            }
            var up = Pick(_regions[g.Parent]); var down = Pick(g); if (up.Count < 2 || down.Count < 2) { ShaftsUnplaced.Add(g.Label); if (Environment.GetEnvironmentVariable("OVERLAPLOG") == "1") foreach (var (rr, got) in new[] { (_regions[g.Parent], up), (g, down) }) { Godot.GD.Print($"shafts {rr.Label}: {got.Count} of 2"); for (int y = rr.Y0; y <= rr.Y1; y++) Godot.GD.Print("  " + string.Concat(Enumerable.Range(rr.X0, rr.W).Select(x => _t[x, y] == 0 ? "." : _linkRoom.ContainsKey((x, y)) ? "L" : _fixedName.ContainsKey((x, y)) ? "F" : RegionAt(x, y) != rr.Id ? "o" : _t[x, y].ToString()))); } }
            for (int k = 0; k < Math.Min(up.Count, down.Count); k++) { _fixedName[up[k]] = SubLevelSpecs.Up; _fixedName[down[k]] = SubLevelSpecs.Down; _map.Shafts.Add(new ShaftPlacement { Parent = g.Parent, Sub = g.Id, Index = k, UpCell = up[k], DownCell = down[k] }); }
        }
    }
    /// <summary>One lower tram control room for each zone type that has a lower station.</summary>
    void NameLowControls()
    {
        for (int type = 0; type < 3; type++)
        {
            var regs = _regions.Where(g => g.IsSub && g.Type == type && g.Kind != KindShz).ToList(); if (regs.Count == 0) continue; var rng = new Random(BlitzRandom.SeedFromString(MapSeed) ^ (0x71 + type));
            var at = CreationOrder().Where(c => SlotShape(c.x, c.y) == Room2 && regs.Any(g => g.Id == RegionAt(c.x, c.y)) && _map.Names[c.x, c.y] == "").OrderBy(_ => rng.Next()).ToList(); if (at.Count == 0) { NamedUnplaced.Add(SubLevelSpecs.TramControl + (type + 1)); continue; } _map.Names[at[0].x, at[0].y] = SubLevelSpecs.TramControl + (type + 1);
        }
    }
    bool HasTwoFloors(int x, int y) => RegionAt(x, y) is var g and >= 0 && (_regions[g].IsSub || _regions[g].Sub >= 0);
    Dictionary<int, float>? _dueNow;
    /// <summary>How far apart (squared, in cells) the SCPs of a floor can stand if they share it out evenly.</summary>
    int Apart(int x, int y) { var g = _regions[RegionAt(x, y)]; float n = (_dueNow ??= Due())[g.IsSub ? g.Parent : g.Id] / 2; return (int)(0.6f * g.W * g.H / MathF.Max(1, n)); }
    /// <summary>For the map check: on the floors of zones with a sub-level, how far each SCP is from the next, and how many are in each quarter.</summary>
    public string Floors() => string.Join(" ", _regions.Where(r => r.IsSub || r.Sub >= 0).Select(r => { var at = _annexAt.Keys.Where(k => RegionAt(k.Item1, k.Item2) == r.Id || r.X0 - 2 <= k.Item1 && k.Item1 <= r.X1 + 2 && r.Y0 - 2 <= k.Item2 && k.Item2 <= r.Y1 + 2).Distinct().ToList(); var d = at.Select(a => at.Where(b => b != a).Select(b => MathF.Sqrt((a.Item1 - b.Item1) * (a.Item1 - b.Item1) + (a.Item2 - b.Item2) * (a.Item2 - b.Item2))).DefaultIfEmpty(9).Min()).ToList(); int Q(bool e, bool s) => at.Count(k => k.Item1 * 2 > r.X0 + r.X1 == e && k.Item2 * 2 > r.Y0 + r.Y1 == s); return $"{r.Label}[{r.W}x{r.H} n{at.Count} next {d.DefaultIfEmpty(0).Average():0.0} least {d.DefaultIfEmpty(0).Min():0.0} q {Q(false, false)}/{Q(true, false)}/{Q(false, true)}/{Q(true, true)}]"; }));
    bool SubCell(int x, int y) => RegionAt(x, y) is var g and >= 0 && _regions[g].IsSub;
    void JoinShafts() { foreach (var s in _map.Shafts) { s.Up = _map.Rooms.Find(r => r.Y == 0 && r.Template.Name == SubLevelSpecs.Up && (r.GridX, r.GridY) == s.UpCell); s.Down = _map.Rooms.Find(r => r.Y == 0 && r.Template.Name == SubLevelSpecs.Down && (r.GridX, r.GridY) == s.DownCell); if (s.Up != null) s.Up.Far = s.Down; if (s.Down != null) s.Down.Far = s.Up; } }
    void SubProblems(List<string> list, HashSet<RoomInstance> seen)
    {
        foreach (var n in ShaftsUnplaced) list.Add($"{n} shafts not placed"); foreach (var s in _map.Shafts) if (s.Up == null || s.Down == null) list.Add($"{_regions[s.Sub].Label} shaft {s.Index} missing a room"); foreach (var g in _regions.Where(q => q.IsSub)) if (_map.Shafts.Count(s => s.Sub == g.Id) != 2) list.Add($"{g.Label} has {_map.Shafts.Count(s => s.Sub == g.Id)} shafts");
        foreach (var r in _map.Rooms.Where(r => r.Y == 0 && SubCell(r.GridX, r.GridY) && r.Template.Commonness == 0 && !IsAnnex(r.Template) && !SubLevelSpecs.Is(r.Template.Name) && !SubLevelSpecs.IsControl(r.Template.Name) && !StorageRoomSpecs.IsShz(r.Template.Name) && !TramHubSpecs.Is(r.Template.Name) && r.Template.Name != HallName)) list.Add($"{r.Template.Name} on a sub-level");
    }
    public string Subs() { var due = Due(); int N(int id) => _annexRegion.Count(x => x == id); return string.Join(" ", _regions.Where(r => !r.IsSub).Select(r => $"{r.Label}:{due[r.Id]:0.0}>{N(r.Id)}{(r.Sub >= 0 ? "+" + N(r.Sub) : "")}")); }
}
