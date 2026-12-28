using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ScpcbD.Sim.Map;

/// <summary>
/// Tram hubs (user design 2026-12-12; see TramHubSpecs): one 2x2-cell hub per zone type, carved before the
/// annex clusters so it gets the room it needs. A block of four free cells in one region whose eight edge
/// neighbours allow: one side clear for the track (both its outside cells empty, kept empty); 1-4 corridor
/// cells already carved beside the other sides (they become its doors: a straight gains a side like a
/// cluster's root, so CB's counts are kept); two empty edges where an annex SCP room of the zone fits
/// (its heavy Level 3 doors); and the rest new dead-end stub cells (uncounted, filled with the zone's own
/// rooms) for the remaining doors, four in all. Every other cell touching the hub stays empty.
/// </summary>
public sealed partial class MapGenerator
{
    readonly Dictionary<(int, int), (TramHubPlacement hub, int q)> _hubAt = new();
    public readonly List<TramHubPlacement> TramHubs = new();
    /// <summary>On (2026-12-17: the hall builder, World/TramHub.cs, and the tram, World/TramNetwork.cs, exist); --notramhub
    /// turns it off. Saves from before keep their maps: GameRoot sets this from the save's Hubs flag.</summary>
    public static bool NoTramHubs = System.Environment.GetCommandLineArgs().Any(a => a == "--notramhub");

    bool HubCell(int x, int y) => _hubAt.ContainsKey((x, y));

    void PlaceTramHubs(HashSet<(int, int)> used, (int x, int y) start, Random rng, int[] r1, int[] r2, int[] r2c, int[] r3, int[] r4,
        Func<int, int, bool> free, Func<int, int, bool> nearBad, HashSet<(int, int)> bigCorner, List<AnnexSpec> order, HashSet<string> placedSpecs)
    {
        if (!MultiZone || NoTramHubs) return;
        // layout 2 (user 2026-12-18): with the zones in clusters, a hub in every region, not one per zone type
        // (layout 3: no hub in a Super Heavy Zone, whose only ways in are its Level 4 doors)
        var targets = LayoutVersion >= 2 ? _regions.Where(g => g.Kind != KindShz).Select(g => (zone: g.Type, region: g.Id)).ToList()
            : new[] { 0, 1, 2 }.Select(z => (zone: z, region: -1)).ToList();
        foreach (var (zone, wantRegion) in targets)
        {
            TramHubPlacement? best = null; int bestScore = -1;
            bool[] bestBlock = new bool[4]; int[] bestLose = new int[6];
            List<(int e, (int x, int y) cell, bool carved)>? bestDoors = null;
            List<(int e, AnnexSpec s, int cx, int cy, int dx, int dy, List<(int, int)> cells)>? bestMods = null;
            var specs = order.Where(s => s.Zone == zone && !placedSpecs.Contains(s.Number)).ToList();
            // its own zone's SCPs first, then the others' (the entrance zone has only two that fit)
            specs.AddRange(order.Where(s => s.Zone != zone && !placedSpecs.Contains(s.Number)));
            // (layout 15: those of the wing it's in first)
            var anySpecs = specs; var wingSpecs = new Dictionary<Wing, List<AnnexSpec>>();
            if (HasWings && wantRegion >= 0) foreach (var wp in _regions[wantRegion].Wings) wingSpecs[wp.Wing] = anySpecs.OrderBy(s => s.Zone == zone && Wings.Of(s.Number) == wp.Wing ? 0 : 1).ToList();
            // two annex rooms off it if anywhere allows; failing that one, failing that none (2026-12-17: "fix tram hubs not
            // spawning in seeds" - 6 maps in 100 had a zone without one, mostly the entrance zone, few of whose SCPs fit)
            for (int needMods = 2; needMods >= 0 && best == null; needMods--)
            for (int y0 = 1; y0 <= H - 2; y0++)
                for (int x0 = 1; x0 <= W - 3; x0++)
                {
                    // its region: the one its cells are in, or (out in the margin) the one beside it
                    int reg = -1; bool regOk = true;
                    for (int q = 0; q < 4; q++)
                    {
                        int rq = RegionAt(x0 + q % 2, y0 + q / 2);
                        if (rq < 0) continue;
                        if (reg >= 0 && rq != reg) regOk = false;
                        reg = rq;
                    }
                    if (!regOk) continue;
                    if (wingSpecs.Count > 0) specs = wingSpecs.GetValueOrDefault(_regions[wantRegion].WingAt(x0), anySpecs);
                    if (reg < 0)
                        for (int e = 0; e < 8 && reg < 0; e++)
                        {
                            var oc = TramHubSpecs.EdgeCells(x0, y0, e).outside;
                            if (RegionAt(oc.x, oc.y) is var ro and >= 0 && _regions[ro].Type == zone && (wantRegion < 0 || ro == wantRegion)) reg = ro;
                        }
                    if (reg < 0 || _regions[reg].Type != zone || (wantRegion >= 0 && reg != wantRegion)) continue;
                    bool Mine(int cx, int cy) => RegionAt(cx, cy) is var rr && (rr == reg || rr < 0);
                    bool ok = true;
                    // its cells: free, or corridor cells it takes over (a corridor through the block becomes the
                    // hub; the cells round it keep their openings, so only the taken cells leave CB's counts)
                    // layout 3: a hub touches no Super Heavy Zone (its edges would open onto the zone's corridors)
                    if (HasKinds && _regions[reg].Kind != KindShz)
                    {
                        bool nearShz = false;
                        for (int q = 0; q < 4 && !nearShz; q++)
                            for (int ax = -1; ax <= 1 && !nearShz; ax++) for (int ay = -1; ay <= 1 && !nearShz; ay++)
                                nearShz = KindAt(x0 + q % 2 + ax, y0 + q / 2 + ay) == KindShz;
                        if (nearShz) continue;
                    }
                    var blockCarved = new bool[4];
                    int[] lose = new int[6];
                    for (int q = 0; q < 4 && ok; q++)
                    {
                        int cx = x0 + q % 2, cy = y0 + q / 2;
                        if (!Mine(cx, cy) || nearBad(cx, cy) || (!HasKinds && bigCorner.Contains((cx, cy))) || (cx, cy) == start) { ok = false; break; }
                        if (_t[cx, cy] == 0) { if (!free(cx, cy)) ok = false; continue; }
                        if (used.Contains((cx, cy)) || _t[cx, cy] == 255 || _fixedName.ContainsKey((cx, cy)) || AnnexCell(cx, cy) || HubCell(cx, cy)) { ok = false; break; }
                        blockCarved[q] = true;
                        if (!_stubZone.ContainsKey((cx, cy))) lose[ShapeAt(cx, cy)]++;
                    }
                    if (!ok) continue;
                    if (r1[zone] - lose[Room1] < NeedR1[zone] || r2[zone] - lose[Room2] < NeedR2[zone] || r2c[zone] - lose[Room2C] < NeedR2C[zone]
                        || !R3Ok(zone, r3[zone] - lose[Room3]) || r3[zone] - lose[Room3] < NeedR3[zone]) continue;
                    bool BlockCarvedAt((int x, int y) c) => blockCarved[(c.x - x0) + 2 * (c.y - y0)];
                    // the outside cells
                    var outs = new (int x, int y)[8];
                    var carved = new bool[8];
                    for (int e = 0; e < 8 && ok; e++)
                    {
                        var (_, o) = TramHubSpecs.EdgeCells(x0, y0, e);
                        outs[e] = o;
                        if (o.x < 0 || o.y < 0 || o.x > W + 1 || o.y > H + 1) { ok = false; break; }
                        carved[e] = _t[o.x, o.y] != 0;
                        if (carved[e] && (used.Contains(o) || AnnexCell(o.x, o.y) || HubCell(o.x, o.y))) ok = false;
                        else if (!carved[e] && used.Contains(o)) ok = false;
                    }
                    if (!ok) continue;
                    // the track side: both its cells empty
                    var sides = Enumerable.Range(0, 4).Where(s => !carved[2 * s] && !carved[2 * s + 1]).OrderBy(_ => rng.Next()).ToList();
                    foreach (int track in sides)
                    {
                        var rest = Enumerable.Range(0, 8).Where(e => e / 2 != track).ToList();
                        var doorsC = rest.Where(e => carved[e]).ToList();
                        if (doorsC.Count < 1 || doorsC.Count > 4) continue;
                        // carved neighbours must be able to take a side (CB's counts), cumulatively
                        int dr2 = 0, dr3 = 0, dr4 = 0;
                        bool cOk = true;
                        foreach (int e in doorsC)
                        {
                            var o = outs[e];
                            int tn = _t[o.x, o.y];
                            if (BlockCarvedAt(TramHubSpecs.EdgeCells(x0, y0, e).hub)) { if (tn == 255 || o == start) { cOk = false; break; } continue; } // already open onto the block
                            if (tn == 255 || _fixedName.ContainsKey(o) || o == start || ZoneAt(o.x, o.y) != zone) { cOk = false; break; }
                            bool stub = _stubZone.ContainsKey(o);
                            bool straight = tn == 2 && (M1(o.x + 1, o.y) + M1(o.x - 1, o.y) == 2 || M1(o.x, o.y + 1) + M1(o.x, o.y - 1) == 2);
                            if (stub) continue;
                            if (straight && r2[zone] + dr2 > NeedR2[zone] && R3Ok(zone, r3[zone] + dr3 + 1)) { dr2--; dr3++; }
                            else if (tn == 3 && r3[zone] + dr3 > NeedR3[zone] && R3Ok(zone, r3[zone] + dr3 - 1)) { dr3--; dr4++; }
                            else { cOk = false; break; }
                        }
                        if (!cOk) continue;
                        var empties = rest.Where(e => !carved[e]).ToList();
                        // which two empties take the annex rooms: every pair, the rest must make dead ends
                        for (int ia = 0; ia < empties.Count; ia++)
                            for (int ib = ia + 1; ib < empties.Count; ib++)
                            {
                                int ea = empties[ia], eb = empties[ib];
                                // layout 3: never a heavy-door block on a side wall's track half (canonical 3 and 6): it
                                // stood over the trench's end, walling the line off (user 2026-12-18: "uncrossable")
                                if (LayoutVersion >= 3 && (TramHubSpecs.Canonical(ea, track) is 3 or 6 || TramHubSpecs.Canonical(eb, track) is 3 or 6)) continue;
                                var stubs = empties.Where(e => e != ea && e != eb).ToList();
                                var hubCells = new HashSet<(int, int)> { (x0, y0), (x0 + 1, y0), (x0, y0 + 1), (x0 + 1, y0 + 1) };
                                var claimed = new HashSet<(int, int)>(hubCells);
                                foreach (var o in outs) claimed.Add(o);
                                // the stubs: a lone dead end each, nothing else beside it; an edge that can't have one is a wall
                                bool StubOk((int x, int y) o)
                                {
                                    if (!free(o.x, o.y) || nearBad(o.x, o.y) || !(ZoneAt(o.x, o.y) == zone || RegionAt(o.x, o.y) < 0) || o.x < 1 || o.x > W - 2 || o.y < 1 || o.y > H - 1) return false;
                                    foreach (var (dx, dy) in Dirs4)
                                    {
                                        var q = (o.x + dx, o.y + dy);
                                        if (hubCells.Contains(q)) continue;
                                        if (_t[q.Item1, q.Item2] != 0 || used.Contains(q) || HubCell(q.Item1, q.Item2) || AnnexCell(q.Item1, q.Item2)) return false;
                                    }
                                    return true;
                                }
                                stubs = stubs.Where(e => StubOk(outs[e])).Take(4 - doorsC.Count).ToList();
                                if (doorsC.Count + stubs.Count < 2) continue;
                                // the best score this could reach: skip the module search if it can't win
                                if (1000 + (doorsC.Count + stubs.Count) * 400 + (doorsC.Count >= 2 ? 150 : 0) + 600 + 99 <= bestScore) continue;
                                // the annex rooms
                                var mods = new List<(int e, AnnexSpec s, int cx, int cy, int dx, int dy, List<(int, int)> cells)>();
                                var taken = new HashSet<string>();
                                foreach (int e in new[] { ea, eb })
                                {
                                    var o = outs[e];
                                    var (dx, dy) = TramHubSpecs.SideDir[e / 2];
                                    foreach (var sp in specs)
                                    {
                                        if (taken.Contains(sp.Number)) continue;
                                        // layout 3: a hub's SCPs suit its region's kind (no SHZ ones: their zone has no hub)
                                        if (HasKinds && (IsShzSpec(sp) || !KindFits(sp, _regions[reg].Kind, 1))) continue;
                                        var cells = ModuleCells(sp, o.x, o.y, dx, dy);
                                        bool mOk = true;
                                        foreach (var (qx, qy) in cells)
                                        {
                                            if (qx < 1 || qy < 1 || qx > W || qy > H) { mOk = false; break; } // a cell in from the edge: rooms look at their neighbours
                                            if (!free(qx, qy) || claimed.Contains((qx, qy)) && (qx, qy) != o || nearBad(qx, qy) || bigCorner.Contains((qx, qy))) { mOk = false; break; }
                                            if (HasKinds && RegionAt(qx, qy) is var mr && mr >= 0 && mr != reg) { mOk = false; break; }   // not into another region
                                            foreach (var (ox, oy) in Dirs4)
                                            {
                                                var q = (qx + ox, qy + oy);
                                                if (cells.Contains(q) || hubCells.Contains(q)) continue;
                                                if (_t[q.Item1 < 0 ? 0 : Math.Min(q.Item1, W + 1), q.Item2 < 0 ? 0 : Math.Min(q.Item2, H + 1)] != 0 && q.Item1 >= 0 && q.Item2 >= 0 && q.Item1 <= W + 1 && q.Item2 <= H + 1) { mOk = false; break; }
                                                if (used.Contains(q) || mods.Any(m => m.cells.Contains(q))) { mOk = false; break; }
                                            }
                                            if (!mOk) break;
                                        }
                                        if (!mOk) continue;
                                        var fp = AnnexFootprint(o.x * 8, o.y * 8, dx, dy, sp);
                                        if (mods.Any(m => Hit(AnnexFootprint(m.cx * 8, m.cy * 8, m.dx, m.dy, m.s), fp))) continue;
                                        bool clash = false;
                                        foreach (var (c, a) in _annexAt) if (Hit(AnnexFootprint(c.Item1 * 8, c.Item2 * 8, a.dx, a.dy, a.spec), fp)) { clash = true; break; }
                                        if (clash) continue;
                                        mods.Add((e, sp, o.x, o.y, dx, dy, cells));
                                        taken.Add(sp.Number);
                                        break;
                                    }
                                }
                                if (mods.Count < needMods) continue;
                                // a dead end beside an annex room: CB's big end rooms reach past their cells into it
                                if (stubs.Any(e => mods.Any(m => m.cells.Any(c => Math.Abs(c.Item1 - outs[e].x) <= 1 && Math.Abs(c.Item2 - outs[e].y) <= 1)))) continue;
                                int score = 1000 + (doorsC.Count + stubs.Count) * 400 + (doorsC.Count >= 2 ? 150 : 0) + mods.Count * 300 + rng.Next(100);
                                if (score <= bestScore) continue;
                                bestScore = score;
                                best = new TramHubPlacement { X0 = x0, Y0 = y0, Zone = zone, Region = reg, TrackSide = track };
                                bestBlock = (bool[])blockCarved.Clone(); bestLose = (int[])lose.Clone();
                                bestDoors = doorsC.Select(e => (e, outs[e], true)).Concat(stubs.Select(e => (e, outs[e], false))).ToList();
                                bestMods = mods;
                            }
                    }
                }
            if (best == null || bestDoors == null || bestMods == null) { TramHubsUnplaced.Add(wantRegion >= 0 ? _regions[wantRegion].Label : TramHubSpecs.ZoneLabel(zone)); continue; }

            // ---- lay it
            var h = best;
            r1[zone] -= bestLose[Room1]; r2[zone] -= bestLose[Room2]; r2c[zone] -= bestLose[Room2C]; r3[zone] -= bestLose[Room3]; r4[zone] -= bestLose[Room4];
            for (int q = 0; q < 4; q++) _stubZone.Remove((h.X0 + q % 2, h.Y0 + q / 2));
            for (int q = 0; q < 4; q++)
            {
                var c = (h.X0 + q % 2, h.Y0 + q / 2);
                _t[c.Item1, c.Item2] = 1;
                used.Add(c);
                _hubAt[c] = (h, q);
                _reg[c.Item1, c.Item2] = h.Region;
            }
            for (int e = 0; e < 8; e++) used.Add(TramHubSpecs.EdgeCells(h.X0, h.Y0, e).outside);
            foreach (var (e, cell, wasCarved) in bestDoors)
            {
                h.Edges[e] = 'D';
                if (wasCarved)
                {
                    if (bestBlock[(TramHubSpecs.EdgeCells(h.X0, h.Y0, e).hub.x - h.X0) + 2 * (TramHubSpecs.EdgeCells(h.X0, h.Y0, e).hub.y - h.Y0)]) continue; // its opening was there already
                    if (!_stubZone.ContainsKey(cell))
                    {
                        int tn = _t[cell.x, cell.y];
                        bool straight = tn == 2 && (M1(cell.x + 1, cell.y) + M1(cell.x - 1, cell.y) == 2 || M1(cell.x, cell.y + 1) + M1(cell.x, cell.y - 1) == 2);
                        if (straight) { r2[zone]--; r3[zone]++; } else { r3[zone]--; r4[zone]++; }
                    }
                    _t[cell.x, cell.y]++;
                }
                else
                {
                    _t[cell.x, cell.y] = 1;
                    _stubZone[cell] = zone + 1;
                    _reg[cell.x, cell.y] = h.Region;
                }
            }
            foreach (var m in bestMods)
            {
                h.Edges[m.e] = 'H';
                h.Module[m.e] = m.s.Number;
                _t[m.cx, m.cy] = 1;
                foreach (var c in m.cells) used.Add(c);
                _map.Names[m.cx, m.cy] = AnnexPrefix + m.s.Number;
                if (DupLog && _annexAt.Any(kv => kv.Value.spec.Number == m.s.Number && kv.Key != (m.cx, m.cy))) Godot.GD.Print($"annexdup: {m.s.Number} again at {(m.cx, m.cy)} [MapGenerator.TramHub.cs:{new System.Diagnostics.StackTrace(true).GetFrame(0)?.GetFileLineNumber()}]");
                _annexAt[(m.cx, m.cy)] = (m.s, m.dx, m.dy);
                _annexRegion.Add(h.Region);
                EnsureAnnexTemplate(m.s);
                placedSpecs.Add(m.s.Number);
            }
            for (int q = 0; q < 4; q++)
            {
                string name = TramHubSpecs.TemplateName(h, q);
                TramHubSpecs.EnsureTemplate(_templates, name, zone);
                _map.Names[h.X0 + q % 2, h.Y0 + q / 2] = name;
            }
            TramHubs.Add(h);
        }
    }

    /// <summary>Zones whose tram hub found no spot (reported by the map checks).</summary>
    public readonly List<string> TramHubsUnplaced = new();

    /// <summary>The hub's own doors, after CB's (MultiDoors leaves every edge touching a hub cell alone).</summary>
    void TramHubDoors()
    {
        var byCell = new Dictionary<(int, int), RoomInstance>();
        foreach (var r in _map.Rooms) if (r.Y == 0) byCell.TryAdd((RoundInt(r.X / 8f), RoundInt(r.Z / 8f)), r);
        foreach (var h in TramHubs)
        {
            for (int q = 0; q < 4; q++) if (byCell.TryGetValue((h.X0 + q % 2, h.Y0 + q / 2), out var r)) h.Rooms.Add(r);
            for (int e = 0; e < 8; e++)
            {
                if (h.Edges[e] == 'W') continue;
                var (hub, _) = TramHubSpecs.EdgeCells(h.X0, h.Y0, e);
                byCell.TryGetValue(hub, out var room);
                bool heavy = h.Edges[e] == 'H';
                var (x, z, ang) = TramHubSpecs.EdgeDoor(h.X0, h.Y0, e, heavy ? TramHubSpecs.HeavyInset : 0);
                int big = heavy ? 1 : (h.Zone == 1 ? 2 : 0);
                var d = CreateDoor(h.Zone + 1, x, 0, z, ang, room, false, big, heavy ? TramHubSpecs.HeavyKey : 0);
                if (heavy)
                {
                    // the north wall's east half (canonical edge 1): its block is cut back for the walkway to the power room,
                    // leaving too little wall beside the door for a leaf (user 2026-12-19: "the heavy doors clip thru walls
                    // if the power station is next to it") - a shutter there, rising into the block (World/TramHub.cs)
                    if (TramHubSpecs.Canonical(e, h.TrackSide) == 1) d.Vertical = true;
                    // CB's big-door buttons stand 3.4 m aside and 1.5 m out: in the hub one would float in the hall and the
                    // other sit inside the vestibule block (World/TramHub.cs). Put the hall's on the block face beside the
                    // door (0.3 m in front of it) and the annex side's on the passage wall a metre behind it.
                    var hubMid = new Vector3(h.X0 * 8 + 4, 0, h.Y0 * 8 + 4);
                    float toHall = Vector3.Dot(RotY(new Vector3(0, 0, 1), ang), hubMid - new Vector3(x, 0, z)) > 0 ? 1 : -1;
                    var at = new Vector3(x, 0, z);
                    d.ButtonPos[0] = at + RotY(new Vector3(-2.35f / 2, 0.7f, toHall * 0.33f / 2), ang);
                    d.ButtonYaw[0] = toHall < 0 ? ang : 180 + ang;
                    d.ButtonPos[1] = at + RotY(new Vector3(-1.88f / 2, 0.7f, -toHall * 1.0f / 2), ang);
                    d.ButtonYaw[1] = 90 + ang;
                }
                else if (MapGenerator.LayoutVersion >= 2)
                {
                    // the hall's wall stands 0.5 m deep round a plain doorway now (World/TramHub.cs, so the halves have
                    // somewhere to slide): the hall side's button out on that block's face, not buried in it (user 2026-12-18)
                    var hubMid = new Vector3(h.X0 * 8 + 4, 0, h.Y0 * 8 + 4);
                    float toHall = Vector3.Dot(RotY(new Vector3(0, 0, 1), ang), hubMid - new Vector3(x, 0, z)) > 0 ? 1 : -1;
                    int hb = toHall > 0 ? 1 : 0;   // CreateDoor's buttons sit at local z -0.1 (0) and +0.1 (1)
                    d.ButtonPos[hb] = new Vector3(x, 0, z) + RotY(new Vector3(hb == 0 ? 0.6f : -0.6f, 0.7f, toHall * 0.32f), ang);
                }
                if (room != null)
                {
                    var (dx, dy) = TramHubSpecs.SideDir[e / 2];
                    int slot = dx == 1 ? 0 : dx == -1 ? 2 : dy == -1 ? 1 : 3;
                    if (!heavy) room.AdjDoor[slot] = d;
                }
            }
        }
        _map.TramHubs.AddRange(TramHubs);
    }
}
