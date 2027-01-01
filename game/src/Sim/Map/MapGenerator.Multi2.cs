using System;
using System.Collections.Generic;
using System.Linq;

namespace ScpcbD.Sim.Map;

/// <summary>
/// Layout 2 of the multi-zone facility (user 2026-12-18, after v0.8 players found it too linear and zone-hopping hard):
///  - zones of one type sit in a cluster, two regions wide (LCZ and HCZ in 2x1 / 2x2 blocks), not in one long row;
///  - neighbouring regions of a type are joined directly (side corridors, and up/down corridors inside a block);
///  - a wide overlap between light and heavy (or heavy and entrance) gets two checkpoints;
///  - each region's corridors get loops and side branches (AddLoops / AddBranches);
///  - and (MapGenerator.TramHub.cs) a tram hub in every region.
/// Saves made on layout 1 keep it (SaveData.Layout): the map is regenerated from the seed.
/// </summary>
public sealed partial class MapGenerator
{
    /// <summary>The layout the generator builds: 2 for new games, a save's own for a load.</summary>
    public static int LayoutVersion = CurrentLayout;
    public const int CurrentLayout = 25;   // 25 (2027-01-01): light containment corners with storerooms (HallRoomSpecs.Corners). 24 (2026-12-31): on the two floors of a zone with a sub-level the SCPs stand well apart (SubLevelSpecs.Apart). 23 (2026-12-31): crowded inner zones have a sub-level (SubLevelSpecs); SCP-198 to 200 have rooms (Annex.SinceLayout), and SCP-200 its event room (HallRoomSpecs.Since)
    //   // 22 (2026-12-30): SCP-188 to 197 have rooms (Annex.SinceLayout); 21 (2026-12-30): one event room for each of seven SCPs (HallRoomSpecs.Events); 20 (2026-12-29): SCP-178 to 187 have rooms (Annex.SinceLayout); 19 (2026-12-28): six light sections, the rings round them a slot wider, chambers spread out; 18 (2026-12-28): a chamber may stand against a second corridor, walled off (_shut); 17 (2026-12-28): SCP-167 to 172 and 174 to 177 have rooms (Annex.SinceLayout); 15 and 16 (2026-12-27): wings, four light sections; 14 (2026-12-27): SCP-156 to 160 and 162 to 165 have rooms (Annex.SinceLayout); 13 (2026-12-27): SCP-146, 147 and 149 to 155 have rooms (Annex.SinceLayout)
    // 12 (2026-12-26): SCP-136 to 145 have rooms (Annex.SinceLayout)
    // 11 (2026-12-25): SCP-125 to 129 and 131 to 135 have rooms (Annex.SinceLayout)
    // 10 (2026-12-25): SCP-008 and the surveillance room never past the checkpoints they unlock
    // 9 (2026-12-23): SCP-114 to 122 and 124 have rooms (Annex.SinceLayout)
    // 8 (2026-12-22): SCP-101, 103, 104, 107, 109, 111, 113 and 123 have rooms (Annex.SinceLayout)
    // 7 (2026-12-22): SHCZ and living quarters checkpoints (Checkpoints.cs), sideways checkpoints face the right way
    // 6 (2026-12-20): no checkpoint seal door on top of the next room's door
    // 5 (2026-12-19): the office in front of SCP-106, SHZ storerooms (pinned in place)
    // 4:   // 4 (2026-12-18): the overlap audit (MapGenerator.Audit.cs) swaps rooms and counts in the retry score

    /// <summary>Region rectangles for layout 2: the entrance zone in one row at the top (each EZ needs its top edge for
    /// its gate), then heavy containment, then light containment, each in rows of at most two; a row of one is centred.
    /// Within a type, the row next to the type above comes first, so light containment's last row is the bottom one
    /// (LCZ-1, the start, is put there).</summary>
    List<(int type, int x0, int y0)> ClusterRects(int nL, int nH, int nE, out int w, out int h)
    {
        const int Cols = 2;
        var rows = new List<(int type, int n)>();
        rows.Add((2, nE));
        for (int left = nH; left > 0; left -= Cols) rows.Add((1, Math.Min(Cols, left)));
        // light: the bottom row gets the odd one (LCZ-1 sits alone under the block's middle when there are three)
        var lrows = new List<int>();
        for (int left = nL; left > 0; left -= Cols) lrows.Add(Math.Min(Cols, left));
        lrows.Reverse();
        foreach (int n in lrows) rows.Add((0, n));
        int widest = rows.Max(r => r.n);
        int tierW = widest * RegionW + (widest - 1);
        w = tierW + 2 * MarginW;
        var list = new List<(int type, int x0, int y0)>();
        int y = 2;
        foreach (var (type, n) in rows)
        {
            int rw = n * RegionW + (n - 1);
            int x0 = MarginW + (tierW - rw) / 2;
            for (int i = 0; i < n; i++) list.Add((type, x0 + i * (RegionW + 1), y));
            y += RegionH + 1;
        }
        h = y + 1;   // the last row's bottom is y - 2: then the start room's row and the intro/pocket-dimension row (as layout 1: H = Y1 + 3)
        // LCZ-1 (index 0 of type 0) must be in the bottom row: put the bottom row's light regions first
        int bottomY = list.Where(r => r.type == 0).Max(r => r.y0);
        var light = list.Where(r => r.type == 0).OrderBy(r => r.y0 == bottomY ? 0 : 1).ThenBy(r => r.x0).ToList();
        return list.Where(r => r.type == 2).Concat(list.Where(r => r.type == 1)).Concat(light).ToList();
    }

    static (int a, int b) Overlap(ZoneRegion p, ZoneRegion q) => (Math.Max(p.X0, q.X0) + 2, Math.Min(p.X1, q.X1) - 2);

    /// <summary>Layout 2's links: checkpoints (two where the overlap is wide), same-type corridors sideways and up/down,
    /// the start room and the gates as layout 1.</summary>
    void LinksV2()
    {
        // vertical neighbours: q directly above p (q's bottom row + 2 == p's top row)
        foreach (var lo in _regions)
            foreach (var up in _regions.Where(u => u.Y1 + 2 == lo.Y0))
            {
                var (a, b) = Overlap(lo, up);
                if (b < a) continue;
                int gy = up.Y1 + 1;
                var xs = new List<int>();
                if (b - a >= 8) { xs.Add(Rng.Rand(a, a + (b - a) / 3)); xs.Add(Rng.Rand(b - (b - a) / 3, b)); }
                else xs.Add(Rng.Rand(a, b));
                foreach (int cx in xs)
                {
                    if (up.Type == lo.Type + 1)
                    {
                        _t[cx, gy] = 255;
                        _reg[cx, gy] = lo.Id;                   // the checkpoint counts with the zone below
                        _fixedName[(cx, gy)] = lo.Type == 0 ? "checkpoint1" : "checkpoint2";
                        if (!lo.LinksUp.Contains(up.Id)) { lo.LinksUp.Add(up.Id); up.LinksDown.Add(lo.Id); }
                    }
                    else if (up.Type == lo.Type)
                    {
                        _t[cx, gy] = 1;
                        _reg[cx, gy] = lo.Id;
                        if (!lo.LinksSide.Contains(up.Id)) { lo.LinksSide.Add(up.Id); up.LinksSide.Add(lo.Id); }
                    }
                    else continue;
                    lo.Ports.Add((cx, lo.Y0)); up.Ports.Add((cx, up.Y1));
                }
            }
        // side neighbours in a row: one or two corridors through the gap column
        foreach (var r in _regions)
        {
            var right = _regions.FirstOrDefault(o => o.Type == r.Type && o.Y0 == r.Y0 && o.X0 == r.X1 + 2);
            if (right == null) continue;
            int gx = r.X1 + 1;
            int g1 = Rng.Rand(r.Y0 + 1, r.Y0 + 2), g2 = Rng.Rand(r.Y1 - 2, r.Y1 - 1);
            foreach (int gy in Rng.Rand(3) == 1 ? new[] { g1 } : new[] { g1, g2 })
            {
                _t[gx, gy] = 1;
                _reg[gx, gy] = r.Id;
                r.Ports.Add((r.X1, gy)); right.Ports.Add((right.X0, gy));
            }
            r.LinksSide.Add(right.Id); right.LinksSide.Add(r.Id);
        }
        // the start room (as layout 1: under LCZ-1's bottom row), then the gates on the entrance zones' top edges
        {
            var l0 = _regions.First(r => r.Type == 0);
            int sx = Rng.Rand(l0.X0 + 3, l0.X1 - 6), sy = l0.Y1 + 1;
            _t[sx, sy] = 1;
            _reg[sx, sy] = l0.Id;
            _fixedName[(sx, sy)] = "start";
            l0.Ports.Insert(0, (sx, l0.Y1));
            StartCell = (sx, sy);
        }
        var ez = _regions.Where(r => r.Type == 2).OrderBy(_ => Rng.Rand(1000)).ToList();
        for (int i = 0; i < ez.Count; i++)
        {
            var r = ez[i];
            r.Gate = ((char)('A' + i)).ToString();
            int gx = Rng.Rand(r.X0 + 3, r.X1 - 3), gy = r.Y0 - 1;
            _t[gx, gy] = 1;
            _reg[gx, gy] = r.Id;
            r.GateCell = (gx, gy);
            r.Ports.Add((gx, r.Y0));
            _fixedName[(gx, gy)] = r.Gate == "B" ? "exit1" : "gateaentrance";
        }
    }

    bool InnerCell(ZoneRegion r, int x, int y) => x > r.X0 && x < r.X1 && y > r.Y0 && y < r.Y1;

    /// <summary>Grid steps between two carved cells of the region (BFS through carved cells), int.MaxValue if apart.</summary>
    int PathLen(ZoneRegion r, (int x, int y) a, (int x, int y) b, int cap)
    {
        var seen = new Dictionary<(int, int), int> { [a] = 0 };
        var q = new Queue<(int, int)>(); q.Enqueue(a);
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            int d = seen[c];
            if (c == b) return d;
            if (d >= cap) continue;
            foreach (var (dx, dy) in Dirs4)
            {
                var n = (c.Item1 + dx, c.Item2 + dy);
                if (n.Item1 < r.X0 || n.Item1 > r.X1 || n.Item2 < r.Y0 || n.Item2 > r.Y1 || _t[n.Item1, n.Item2] == 0 || seen.ContainsKey(n)) continue;
                seen[n] = d + 1; q.Enqueue(n);
            }
        }
        return int.MaxValue;
    }

    /// <summary>Loops (user 2026-12-18 "too linear"): a short straight run of new corridor (2-4 cells) between two
    /// corridors that are far apart along the existing ones, so a room has two ways round. The new cells touch nothing
    /// sideways (no 2x2 blocks, no accidental junctions).</summary>
    void AddLoops(ZoneRegion r)
    {
        int want = Rng.Rand(2, 4), made = 0;
        for (int attempt = 0; attempt < 600 && made < want; attempt++)
        {
            int x = Rng.Rand(r.X0 + 1, r.X1 - 1), y = Rng.Rand(r.Y0 + 1, r.Y1 - 1);
            if (_t[x, y] == 0 || _fixedName.ContainsKey((x, y))) continue;
            var (dx, dy) = Dirs4[Rng.Rand(0, 3)];
            var cells = new List<(int, int)>();
            int cx = x, cy = y; bool ok = false;
            for (int k = 1; k <= 5; k++)
            {
                cx += dx; cy += dy;
                if (!InnerCell(r, cx, cy)) break;
                if (_t[cx, cy] != 0) { ok = k >= 3 && !_fixedName.ContainsKey((cx, cy)); break; }
                // sideways neighbours must be empty
                if (M1(cx + dy, cy + dx) + M1(cx - dy, cy - dx) != 0) break;
                cells.Add((cx, cy));
            }
            if (!ok || cells.Count < 2) continue;
            if (PathLen(r, (x, y), (cx, cy), 14) < 8) continue;   // already close round: no real loop
            foreach (var c in cells) { _t[c.Item1, c.Item2] = 1; _reg[c.Item1, c.Item2] = r.Id; }
            made++;
        }
        LoopsMade += made;
    }
    public int LoopsMade, BranchesMade;

    /// <summary>Side branches: a 2-3 cell spur off a straight corridor ending in a dead end (a ROOM1 for a named room).</summary>
    void AddBranches(ZoneRegion r)
    {
        int want = Rng.Rand(2, 4), made = 0;
        for (int attempt = 0; attempt < 600 && made < want; attempt++)
        {
            int x = Rng.Rand(r.X0 + 1, r.X1 - 1), y = Rng.Rand(r.Y0 + 1, r.Y1 - 1);
            if (_t[x, y] == 0 || _fixedName.ContainsKey((x, y))) continue;
            bool horiz = M1(x + 1, y) + M1(x - 1, y) == 2 && M1(x, y + 1) + M1(x, y - 1) == 0;
            bool vert = M1(x, y + 1) + M1(x, y - 1) == 2 && M1(x + 1, y) + M1(x - 1, y) == 0;
            if (!horiz && !vert) continue;
            int s = Rng.Rand(2) == 1 ? 1 : -1;
            var (dx, dy) = horiz ? (0, s) : (s, 0);
            int len = Rng.Rand(2, 3);
            var cells = new List<(int, int)>();
            bool ok = true;
            for (int k = 1; k <= len && ok; k++)
            {
                int cx = x + dx * k, cy = y + dy * k;
                if (!InnerCell(r, cx, cy) || _t[cx, cy] != 0) { ok = false; break; }
                if (M1(cx + dy, cy + dx) + M1(cx - dy, cy - dx) != 0) ok = false;
                cells.Add((cx, cy));
            }
            // nothing straight on past the end either
            if (ok) { int ex = x + dx * (len + 1), ey = y + dy * (len + 1); if (_t[ex, ey] != 0) ok = false; }
            if (!ok) continue;
            foreach (var c in cells) { _t[c.Item1, c.Item2] = 1; _reg[c.Item1, c.Item2] = r.Id; }
            made++;
        }
        BranchesMade += made;
    }
}
