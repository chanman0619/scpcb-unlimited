using System;
using System.Collections.Generic;
using System.Linq;

namespace ScpcbD.Sim.Map;

/// <summary>
/// Layout 3 of the multi-zone facility: rings (user 2026-12-18). Zones get more expansive further out:
///  - light containment, 3-4 regions, is the core (a 2x2 block at the bottom middle; the start room under it);
///  - heavy containment, 4-5 regions, wraps it in a U (above it and both sides), with SHZs (Super Heavy Zones,
///    2-4 regions) in the U's corners: they join heavy containment only, through Level 4 doors, and hold the
///    annex's Keter and lethal Euclid SCPs (CB's own SCP rooms stay in heavy containment);
///  - the Entrance Zone, 6-8 regions, is the outer U in three clusters with an LQZ (Living Quarter Zone) between
///    each two: Safe office-type SCPs and staff quarters; the gates are on the map's top edge.
/// Zones of different types meet at checkpoints, sideways ones turned 90 degrees; regions of one type (an LQZ
/// counts as the Entrance Zone) by plain corridors.
///
///   slot cols 0..5, rows 0..3 (row 0 at the top)
///   row 0:  E   E   E   E   E   E      the outer U (E = EZ or LQZ)
///   row 1:  E   S   H   H   S   E
///   row 2:  E   H   L   L   H   E
///   row 3:  E   c   L   L   c   E      c: a bottom corner, SHZ, HCZ or empty
///
/// Layout 19 (user 2026-12-28: "a few more zones could spread the thicket a bit"): light is 3x2, so seven columns, and
/// heavy and the Entrance Zone have one slot more above it.
/// </summary>
public sealed partial class MapGenerator
{
    public const int KindNormal = 0, KindShz = 1, KindLqz = 2;
    const int SlotCols = 6, SlotRows = 4;
    /// <summary>Layout 3's region size (user 2026-12-18: "closer but more complex"): squarer than CB's 18 x 6 band, odd both
    /// ways so a node lattice (every second cell) reaches all four edges; slot pitch 14 x 10 keeps it in step across regions.</summary>
    public const int V3W = 13, V3H = 9;

    /// <summary>Annex SCPs held in Super Heavy Zones: every Keter (but those kept elsewhere: SCP-169's is a listening station in the Entrance Zone) and the lethal heavy-containment Euclids.</summary>
    public static readonly HashSet<string> ShzScps = new() { "002", "009", "015", "023", "034", "075", "081", "096" };
    /// <summary>Annex SCPs held in Living Quarter Zones: the Entrance Zone's Safe, office-type ones.</summary>
    public static bool IsShzSpec(AnnexSpec s) => s.Class == "Keter" && s.Zone != 2 || ShzScps.Contains(s.Number);
    public static bool IsLqzSpec(AnnexSpec s) => s.Zone == 2 && s.Class == "Safe";

    /// <summary>Cells of the links into Super Heavy Zones: their doors take a Level 4 keycard.</summary>
    readonly HashSet<(int, int)> _shzGate = new();
    /// <summary>Checkpoints turned sideways (zones side by side): the cell and the way to the higher zone (+1 east, -1 west).</summary>
    readonly Dictionary<(int, int), int> _sideCheckpoint = new();

    bool HasKinds => _regions.Any(r => r.Kind != KindNormal);
    int KindAt(int x, int y) => RegionAt(x, y) is var r and >= 0 ? _regions[r].Kind : -1;

    /// <summary>Layout 3's regions: (type, kind, slot col, slot row).</summary>
    List<(int type, int kind, int col, int row)> RingSlots(out int w, out int h)
    {
        if (LayoutVersion >= 19) return RingSlots19(out w, out h);
        var list = new List<(int type, int kind, int col, int row)>();
        // light: the 2x2 core; three regions leave the top-right slot out. The bottom row first (LCZ-1, the start, is there)
        int nL = Rng.Rand(3, 4);
        // layout 14: a zone too small for its SCPs gets a slot more (Facility.GenerateLayout). Layouts 3 to 13 asked for it and
        // never got it here: crowded seeds took up to 96 tries
        int[] grow = LayoutVersion >= 14 && ExtraRegions is { } ex ? ex : new int[3];
        if (grow[0] > 0) nL = 4;
        // layout 16 (user 2026-12-27): light always has all four
        if (LayoutVersion >= 16) nL = 4;
        bool startRight = Rng.Rand(2) == 1;
        int gapCol = nL == 4 ? -1 : Rng.Rand(2) == 1 ? 3 : 2;   // three: the top row's left or right slot left out
        list.Add((0, KindNormal, startRight ? 3 : 2, 3));
        list.Add((0, KindNormal, startRight ? 2 : 3, 3));
        if (gapCol != 2) list.Add((0, KindNormal, 2, 2));
        if (gapCol != 3) list.Add((0, KindNormal, 3, 2));
        // heavy: above the core and both sides of its top row; the bottom corners each SHZ, HCZ or empty
        // (heavy 4-5, SHZ 2-4: the eight mixes that keep both in range)
        foreach (var s in new[] { (2, 1), (3, 1), (1, 2), (4, 2) }) list.Add((1, KindNormal, s.Item1, s.Item2));
        var corners = new[] { "EE", "SE", "ES", "SS", "HE", "EH", "HS", "SH" }[Rng.Rand(0, 7)];
        if (grow[1] > 0) corners = corners switch { "EE" => "HS", "SE" => "SH", "ES" => "HS", "SS" => "SS", "HE" => "HS", "EH" => "SH", _ => corners };
        for (int i = 0; i < 2; i++)
        {
            int col = i == 0 ? 1 : 4;
            if (corners[i] == 'H') list.Add((1, KindNormal, col, 3));
            else if (corners[i] == 'S') list.Add((1, KindShz, col, 3));
        }
        list.Add((1, KindShz, 1, 1));
        list.Add((1, KindShz, 4, 1));
        // the outer U: a path round from bottom-left to bottom-right; 6-8 EZ regions in three clusters, an LQZ between each two
        var path = new List<(int c, int r)> { (0, 3), (0, 2), (0, 1), (0, 0), (1, 0), (2, 0), (3, 0), (4, 0), (5, 0), (5, 1), (5, 2), (5, 3) };
        int nE = Rng.Rand(6, 8); if (grow[2] > 0) nE = 8;
        int used = nE + 2;
        int drop = path.Count - used, dropL = drop / 2 + (drop % 2 == 1 && Rng.Rand(2) == 1 ? 1 : 0);
        // the heavy region beside a missing light slot has only the ring left to join: keep the ring's slot beside it
        // (path index 1 is (0,2), the second from the end (5,2))
        if (gapCol == 2) dropL = Math.Min(dropL, 1);
        if (gapCol == 3) dropL = Math.Max(dropL, drop - 1);
        path = path.Skip(dropL).Take(used).ToList();
        int a = 2 + Rng.Rand(0, nE - 6), rest = nE - a, b = 2 + Rng.Rand(0, Math.Max(0, rest - 4)), c = nE - a - b;
        if (c < 2) { b -= 2 - c; c = 2; }
        var seq = Enumerable.Repeat(KindNormal, a).Append(KindLqz).Concat(Enumerable.Repeat(KindNormal, b)).Append(KindLqz).Concat(Enumerable.Repeat(KindNormal, c)).ToList();
        for (int i = 0; i < path.Count; i++) list.Add((2, seq[i], path[i].c, path[i].r));
        w = SlotCols * (V3W + 1) - 1 + 2 * MarginW;
        h = 2 + SlotRows * (V3H + 1) + 1;
        return list;
    }

    /// <summary>Layout 19's regions: light 3x2 in the middle, heavy 5-6, SHZ 2-4, the Entrance Zone 7-9 and two LQZs.</summary>
    List<(int type, int kind, int col, int row)> RingSlots19(out int w, out int h)
    {
        const int cols = 7;
        var list = new List<(int type, int kind, int col, int row)>();
        int[] grow = ExtraRegions ?? new int[3];
        // light: the bottom row first (LCZ-1, the start, is there)
        int first = Rng.Rand(2, 4);
        list.Add((0, KindNormal, first, 3));
        for (int c = 2; c <= 4; c++) if (c != first) list.Add((0, KindNormal, c, 3));
        for (int c = 2; c <= 4; c++) list.Add((0, KindNormal, c, 2));
        foreach (var (c, r) in new[] { (2, 1), (3, 1), (4, 1), (1, 2), (5, 2) }) list.Add((1, KindNormal, c, r));
        var corners = new[] { "EE", "SE", "ES", "SS", "HE", "EH", "HS", "SH" }[Rng.Rand(0, 7)];
        if (grow[1] > 0) corners = corners switch { "EE" or "ES" or "HE" => "HS", "SE" or "EH" => "SH", _ => corners };
        for (int i = 0; i < 2; i++)
        {
            int col = i == 0 ? 1 : 5;
            if (corners[i] == 'H') list.Add((1, KindNormal, col, 3));
            else if (corners[i] == 'S') list.Add((1, KindShz, col, 3));
        }
        list.Add((1, KindShz, 1, 1));
        list.Add((1, KindShz, 5, 1));
        // the outer U, bottom-left round to bottom-right, in three clusters with an LQZ between each two
        var path = new List<(int c, int r)>();
        for (int r = 3; r >= 0; r--) path.Add((0, r));
        for (int c = 1; c < cols - 1; c++) path.Add((c, 0));
        for (int r = 0; r <= 3; r++) path.Add((cols - 1, r));
        int nE = Rng.Rand(7, 9); if (grow[2] > 0) nE = 9;
        int drop = path.Count - (nE + 2), dropL = drop / 2 + (drop % 2 == 1 && Rng.Rand(2) == 1 ? 1 : 0);
        path = path.Skip(dropL).Take(nE + 2).ToList();
        int a = 2 + Rng.Rand(0, nE - 6), b = 2 + Rng.Rand(0, nE - a - 4);   // two at least in each cluster
        for (int i = 0; i < path.Count; i++) list.Add((2, i == a || i == a + b + 1 ? KindLqz : KindNormal, path[i].c, path[i].r));
        w = cols * (V3W + 1) - 1 + 2 * MarginW;
        h = 2 + SlotRows * (V3H + 1) + 1;
        return list;
    }

    static (int x0, int y0) SlotOrigin(int col, int row) => (MarginW + col * (V3W + 1), 2 + row * (V3H + 1));

    /// <summary>Layout 3's links between 4-neighbour slots.</summary>
    void LinksV3(Dictionary<int, (int col, int row)> slotOf)
    {
        var at = slotOf.ToDictionary(kv => kv.Value, kv => _regions[kv.Key]);
        foreach (var p in _regions.Where(q => !q.IsSub))
        {
            var (pc, pr) = slotOf[p.Id];
            foreach (var (dc, dr) in new[] { (1, 0), (0, 1) })
            {
                if (!at.TryGetValue((pc + dc, pr + dr), out var q)) continue;
                bool vertical = dr == 1;   // q is below p
                // what joins them
                bool shz = p.Kind == KindShz || q.Kind == KindShz;
                if (shz)
                {
                    var other = p.Kind == KindShz ? q : p;
                    if (other.Type != 1 || other.Kind == KindShz) continue;   // a SHZ joins heavy containment only
                    var shzReg = p.Kind == KindShz ? p : q;
                    if (shzReg.LinksSide.Count > 0 && Rng.Rand(3) != 1) continue;   // one way in, sometimes two
                }
                int lo = Math.Min(p.Type, q.Type), hi = Math.Max(p.Type, q.Type);
                if (hi - lo > 1) continue;   // light never meets the Entrance Zone directly
                var low = p.Type <= q.Type ? p : q;      // a checkpoint counts with the lower zone
                var high = low == p ? q : p;
                if (vertical)
                {
                    int ax = Math.Max(p.X0, q.X0) + 2, bx = Math.Min(p.X1, q.X1) - 2, gy = p.Y1 + 1;
                    var xs = lo == hi && !shz && Rng.Rand(2) == 1 ? new[] { Rng.Rand(ax, ax + (bx - ax) / 3), Rng.Rand(bx - (bx - ax) / 3, bx) } : new[] { Rng.Rand(ax, bx) };
                    xs = xs.Select(x => Node(x, p.X0)).Distinct().ToArray();
                    foreach (int cx in xs) Join(p, q, low, high, cx, gy, lo != hi && !shz, 0, shz);
                    foreach (int cx in xs) { p.Ports.Add((cx, p.Y1)); q.Ports.Add((cx, q.Y0)); }
                }
                else
                {
                    int gx = p.X1 + 1;
                    var ys = lo == hi && !shz && Rng.Rand(2) == 1 ? new[] { Rng.Rand(p.Y0 + 1, p.Y0 + 3), Rng.Rand(p.Y1 - 3, p.Y1 - 1) } : new[] { Rng.Rand(p.Y0 + 1, p.Y1 - 1) };
                    ys = ys.Select(y => Node(y, p.Y0)).Distinct().ToArray();
                    foreach (int gy in ys) Join(p, q, low, high, gx, gy, lo != hi && !shz, high == q ? 1 : -1, shz);
                    foreach (int gy in ys) { p.Ports.Add((p.X1, gy)); q.Ports.Add((q.X0, gy)); }
                }
            }
        }
        // the start room under LCZ-1 (the first light region, in the bottom row)
        {
            var l0 = _regions.First(r => r.Type == 0);
            int sx = Node(Rng.Rand(l0.X0 + 3, l0.X1 - 6), l0.X0), sy = l0.Y1 + 1;
            _t[sx, sy] = 1;
            _reg[sx, sy] = l0.Id;
            _fixedName[(sx, sy)] = "start";
            l0.Ports.Insert(0, (sx, l0.Y1));
            StartCell = (sx, sy);
        }
        // the gates (user 2026-12-18: one in every Entrance Zone region; the living quarters have none): on the map's
        // top edge for the top row, on its left or right edge for the side columns
        var ez = _regions.Where(r => r.Type == 2 && r.Kind == KindNormal && !r.IsSub).OrderBy(_ => Rng.Rand(1000)).ToList();
        for (int i = 0; i < ez.Count; i++)
        {
            var r = ez[i];
            var (col, row) = slotOf[r.Id];
            r.Gate = ((char)('A' + i)).ToString();
            int gx, gy;
            if (row == 0) { gx = Node(Rng.Rand(r.X0 + 3, r.X1 - 3), r.X0); gy = r.Y0 - 1; r.Ports.Add((gx, r.Y0)); }
            else
            {
                gy = Node(Rng.Rand(r.Y0 + 2, r.Y1 - 2), r.Y0);
                gx = col == 0 ? r.X0 - 1 : r.X1 + 1;
                r.Ports.Add((col == 0 ? r.X0 : r.X1, gy));
            }
            _t[gx, gy] = 1;
            _reg[gx, gy] = r.Id;
            r.GateCell = (gx, gy);
            _fixedName[(gx, gy)] = r.Gate == "B" ? "exit1" : "gateaentrance";
        }
    }

    /// <summary>A coordinate moved onto the lattice (an even step from the region's edge), rounding up.</summary>
    public int PortRescues, DeadEndsRouted, DeadEndsKept;
    static int Node(int v, int origin) => origin + ((v - origin + 1) / 2) * 2;

    /// <summary>
    /// Layout 3's corridors (user 2026-12-18: CB's bands read as "straight lines in a lot of directions"; wanted "closer but
    /// more complex"): a maze on a lattice of nodes every second cell, so no two corridors run side by side and merge.
    /// A growing tree from the region's ports, turning more often than not (never more than two segments straight on),
    /// covers about three quarters of the nodes (the rest are pockets for dead ends and annex rooms); then extra links
    /// between neighbouring nodes make loops, so most places can be reached two ways.
    /// </summary>
    void CarveLattice(ZoneRegion r)
    {
        int nx = (r.W + 1) / 2, ny = (r.H + 1) / 2;
        var on = new bool[nx, ny];
        var lastDir = new int[nx, ny]; var run = new int[nx, ny];
        var edges = new HashSet<(int, int, int, int)>();
        (int, int) Cell(int i, int j) => (r.X0 + 2 * i, r.Y0 + 2 * j);
        (int i, int j) NodeOf((int x, int y) c) => (Math.Clamp((c.x - r.X0) / 2, 0, nx - 1), Math.Clamp((c.y - r.Y0) / 2, 0, ny - 1));
        var ports = r.Ports.Select(NodeOf).Distinct().ToList();
        var startN = ports.Count > 0 ? ports[0] : (nx / 2, ny / 2);
        // a pocket for the region's tram hub: one interior node left out (its 3 x 3 cells stay free, corridors round it)
        // (two neighbouring nodes: 5 x 3 free cells; one left too little room on 7 maps in 30)
        var blockedSet = new HashSet<(int, int)>();
        if (r.Kind != KindShz && nx > 3 && ny > 2)
        {
            for (int t = 0; t < 30; t++)
            {
                var b = (Rng.Rand(1, nx - 3), Rng.Rand(1, ny - 2));
                var b2 = (b.Item1 + 1, b.Item2);
                if (b != startN && b2 != startN && !ports.Contains(b) && !ports.Contains(b2)) { blockedSet.Add(b); blockedSet.Add(b2); break; }
            }
        }
        var live = new List<(int i, int j)> { startN };
        on[startN.Item1, startN.Item2] = true; lastDir[startN.Item1, startN.Item2] = -1;
        int target = (int)(nx * ny * (0.68f + Rng.Rand(0, 12) / 100f)), count = 1;
        var dirs = new (int di, int dj)[] { (1, 0), (0, 1), (-1, 0), (0, -1) };
        bool PortsDone() => ports.All(p => on[p.Item1, p.Item2]);
        int guard = 0;
        while (live.Count > 0 && (count < target || !PortsDone()) && guard++ < 5000)
        {
            // mostly the newest node (long winding passages), sometimes an older one (branches)
            int k = Rng.Rand(0, 3) == 0 ? Rng.Rand(0, live.Count - 1) : live.Count - 1;
            var (ci, cj) = live[k];
            var opts = new List<int>();
            for (int d = 0; d < 4; d++)
            {
                int ni = ci + dirs[d].di, nj = cj + dirs[d].dj;
                if (ni < 0 || nj < 0 || ni >= nx || nj >= ny || on[ni, nj] || blockedSet.Contains((ni, nj))) continue;
                if (d == lastDir[ci, cj] && run[ci, cj] >= 2) continue;   // two segments straight at most
                opts.Add(d);
            }
            if (opts.Count == 0) { live.RemoveAt(k); continue; }
            // prefer a turn: a straight-on option is kept only one time in three when there's another
            int pick;
            var turns = opts.Where(d => d != lastDir[ci, cj]).ToList();
            pick = turns.Count > 0 && Rng.Rand(0, 2) != 0 ? turns[Rng.Rand(0, turns.Count - 1)] : opts[Rng.Rand(0, opts.Count - 1)];
            int ti = ci + dirs[pick].di, tj = cj + dirs[pick].dj;
            on[ti, tj] = true; count++;
            lastDir[ti, tj] = pick; run[ti, tj] = pick == lastDir[ci, cj] ? run[ci, cj] + 1 : 1;
            edges.Add((ci, cj, ti, tj));
            live.Add((ti, tj));
        }
        // a port the tree didn't reach (it ran out of turns in a corner): a path over the lattice to the nearest node in
        foreach (var pn in ports.Where(p => !on[p.Item1, p.Item2]).ToList())
        {
            var prev = new Dictionary<(int, int), (int, int)>();
            var q = new Queue<(int, int)>(); q.Enqueue(pn); prev[pn] = pn;
            (int, int)? hit = null;
            while (q.Count > 0 && hit == null)
            {
                var c = q.Dequeue();
                foreach (var (di, dj) in dirs)
                {
                    var n = (c.Item1 + di, c.Item2 + dj);
                    if (n.Item1 < 0 || n.Item2 < 0 || n.Item1 >= nx || n.Item2 >= ny || prev.ContainsKey(n) || blockedSet.Contains(n)) continue;
                    prev[n] = c;
                    if (on[n.Item1, n.Item2]) { hit = n; break; }
                    q.Enqueue(n);
                }
            }
            if (hit == null) continue;
            for (var c = hit.Value; c != pn; c = prev[c])
            {
                var b = prev[c];
                edges.Add((c.Item1, c.Item2, b.Item1, b.Item2));
                if (!on[b.Item1, b.Item2]) { on[b.Item1, b.Item2] = true; count++; }
            }
            PortRescues++;
        }
        // loops: links between neighbouring nodes already in, about one in four of those possible
        var cands = new List<(int, int, int, int)>();
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < ny; j++)
                foreach (var (di, dj) in new[] { (1, 0), (0, 1) })
                {
                    int ti = i + di, tj = j + dj;
                    if (ti >= nx || tj >= ny || !on[i, j] || !on[ti, tj] || edges.Contains((i, j, ti, tj)) || edges.Contains((ti, tj, i, j))) continue;
                    cands.Add((i, j, ti, tj));
                }
        int loops = Math.Max(2, cands.Count / 4);
        foreach (var e in cands.OrderBy(_ => Rng.Rand(0, 10000)).Take(loops)) { edges.Add(e); LoopsMade++; }
        // dead ends (user 2026-12-18): each routes back into the region's maze where it can, the shortest way through nodes
        // not yet used (never the hub's pocket, never out of the region), to any node but the one it hangs off; one that
        // has no such way stays a dead end. A port's node counts its link outside as a way out.
        var deg = new int[nx, ny];
        foreach (var (i, j, ti, tj) in edges) { deg[i, j]++; deg[ti, tj]++; }
        foreach (var p in ports) deg[p.Item1, p.Item2]++;
        var ends = new List<(int, int)>();
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) if (on[i, j] && deg[i, j] == 1) ends.Add((i, j));
        foreach (var de in ends.OrderBy(_ => Rng.Rand(0, 10000)))
        {
            if (deg[de.Item1, de.Item2] != 1) continue;   // an earlier route already joined it
            var parent = edges.Where(e => (e.Item1, e.Item2) == de || (e.Item3, e.Item4) == de).Select(e => (e.Item1, e.Item2) == de ? (e.Item3, e.Item4) : (e.Item1, e.Item2)).FirstOrDefault();
            var prev = new Dictionary<(int, int), (int, int)> { [de] = de };
            var q = new Queue<(int, int)>(); q.Enqueue(de);
            (int, int)? hit = null;
            while (q.Count > 0 && hit == null)
            {
                var c = q.Dequeue();
                foreach (var (di, dj) in dirs)
                {
                    var n = (c.Item1 + di, c.Item2 + dj);
                    if (n.Item1 < 0 || n.Item2 < 0 || n.Item1 >= nx || n.Item2 >= ny || prev.ContainsKey(n) || blockedSet.Contains(n)) continue;
                    if (c == de && n == parent) continue;
                    prev[n] = c;
                    if (on[n.Item1, n.Item2]) { hit = n; break; }
                    q.Enqueue(n);
                }
            }
            if (hit == null) { DeadEndsKept++; continue; }
            for (var c = hit.Value; c != de; c = prev[c])
            {
                var b = prev[c];
                edges.Add((c.Item1, c.Item2, b.Item1, b.Item2));
                deg[c.Item1, c.Item2]++; deg[b.Item1, b.Item2]++;
                if (!on[b.Item1, b.Item2]) on[b.Item1, b.Item2] = true;
            }
            DeadEndsRouted++;
        }
        // carve
        void Set((int x, int y) c) { _t[c.x, c.y] = 1; _reg[c.x, c.y] = r.Id; }
        for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) if (on[i, j]) Set(Cell(i, j));
        foreach (var (i, j, ti, tj) in edges) { var a = Cell(i, j); var b = Cell(ti, tj); Set(((a.Item1 + b.Item1) / 2, (a.Item2 + b.Item2) / 2)); }
        r.CarveStart = Cell(startN.Item1, startN.Item2);
        // a port whose node was never reached (the guard): join it straight to the nearest carved node
        foreach (var p in r.Ports) if (_t[p.x, p.y] == 0) Set(p);
    }

    /// <summary>One link cell in the gap between two regions: a checkpoint (sideDir: 0 upright, +-1 turned toward the
    /// higher zone east or west), a corridor, or a Level 4 corridor into a SHZ.</summary>
    void Join(ZoneRegion p, ZoneRegion q, ZoneRegion low, ZoneRegion high, int cx, int cy, bool checkpoint, int sideDir, bool shz)
    {
        if (checkpoint)
        {
            _t[cx, cy] = 255;
            _reg[cx, cy] = low.Id;
            _fixedName[(cx, cy)] = low.Type == 0 ? "checkpoint1" : "checkpoint2";
            if (sideDir != 0) _sideCheckpoint[(cx, cy)] = sideDir;
            if (!low.LinksUp.Contains(high.Id)) { low.LinksUp.Add(high.Id); high.LinksDown.Add(low.Id); }
            return;
        }
        _t[cx, cy] = 1;
        var owner = shz ? (p.Kind == KindShz ? q : p) : p;   // a SHZ link cell is heavy containment's (its doors are the lock)
        _reg[cx, cy] = owner.Id;
        if (shz) _shzGate.Add((cx, cy));
        if (LayoutVersion >= 7)
        {
            if (shz) AddLinkRoom(cx, cy, Checkpoints.Shz, p.Kind == KindShz ? p : q);
            else if ((p.Kind == KindLqz) != (q.Kind == KindLqz)) AddLinkRoom(cx, cy, Checkpoints.Lqz, p.Kind == KindLqz ? p : q);
        }
        if (!p.LinksSide.Contains(q.Id)) { p.LinksSide.Add(q.Id); q.LinksSide.Add(p.Id); }
    }

    /// <summary>After MultiDoors: each SHZ link is an interlock chamber (user 2026-12-18): the heavy doors at both ends
    /// take a Level 4 keycard, open and shut together (linked in step), and each has one reader, on its outer face;
    /// the buttons inside the chamber are taken out.</summary>
    void LockShzGates()
    {
        foreach (var cell in _shzGate)
        {
            var ends = new List<DoorInstance>();
            foreach (var d in _map.Doors)
            {
                // a door on this cell's edge: half a cell from its centre along one axis
                float dx = d.X - cell.Item1 * 8f, dz = d.Z - cell.Item2 * 8f;
                bool onEdge = (MathF.Abs(MathF.Abs(dx) - 4f) < 0.2f && MathF.Abs(dz) < 0.2f) || (MathF.Abs(MathF.Abs(dz) - 4f) < 0.2f && MathF.Abs(dx) < 0.2f);
                if (onEdge) ends.Add(d);
            }
            // layout 7: a checkpoint stands here, and its own two doors are the lock (RoomFiller): the ends are plain heavy doors
            if (_linkRoom.ContainsKey(cell))
            {
                foreach (var d in ends) { d.Kind = 2; d.Model = 2; }
                var cp = _map.Rooms.FirstOrDefault(r => r.Y == 0 && r.GridX == cell.Item1 && r.GridY == cell.Item2 && r.Template.Name == Checkpoints.Shz);
                int locks = cp == null ? 0 : _map.Doors.Count(d => d.Room == cp && d.KeyCard == 4 && d.Kind == 2 && d.LinkedDoor != null);
                ShzDoors += locks;
                if (ends.Count != 2 || locks != 2) ShzBadChambers++;
                continue;
            }
            foreach (var d in ends)
            {
                d.KeyCard = 4;
                d.Kind = 2; d.Model = 2;      // CB's heavy containment door
                d.Open = false;
                d.AutoClose = false;
                // the reader inside the chamber goes: the button nearer the cell's centre
                var c = new System.Numerics.Vector3(cell.Item1 * 8f, d.Y, cell.Item2 * 8f);
                int inner = System.Numerics.Vector3.Distance(d.ButtonPos[0], c) < System.Numerics.Vector3.Distance(d.ButtonPos[1], c) ? 0 : 1;
                d.HasButton[inner] = false;
                ShzDoors++;
            }
            if (ends.Count == 2) { ends[0].LinkedDoor = ends[1]; ends[1].LinkedDoor = ends[0]; }
            else
            {
                ShzBadChambers++;
                if (LeakLog) Godot.GD.Print($"shzchamber ({cell.Item1},{cell.Item2}) doors {ends.Count} t {_t[cell.Item1, cell.Item2]} nbrs E{_t[cell.Item1 + 1, cell.Item2]} W{_t[cell.Item1 - 1, cell.Item2]} S{_t[cell.Item1, cell.Item2 + 1]} N{_t[cell.Item1, cell.Item2 - 1]} annexE {AnnexCell(cell.Item1 + 1, cell.Item2)} annexW {AnnexCell(cell.Item1 - 1, cell.Item2)} annexS {AnnexCell(cell.Item1, cell.Item2 + 1)} annexN {AnnexCell(cell.Item1, cell.Item2 - 1)} hub {HubCell(cell.Item1 + 1, cell.Item2)}{HubCell(cell.Item1 - 1, cell.Item2)}{HubCell(cell.Item1, cell.Item2 + 1)}{HubCell(cell.Item1, cell.Item2 - 1)}");
            }
        }
    }
    public int ShzBadChambers;
    public int ShzDoors;
    static readonly bool LeakLog = System.Environment.GetEnvironmentVariable("LEAKLOG") == "1";

    /// <summary>Mapcheck: a SHZ room joined to anything but its own region and its link cells.</summary>
    int ShzLeaks()
    {
        int n = 0;
        if (LeakLog)
        {
            var bad = _map.Rooms.Where(r => r.Y == 0 && r.Region >= 0 && RegionAt(r.GridX, r.GridY) >= 0 && r.Region != RegionAt(r.GridX, r.GridY)).ToList();
            Godot.GD.Print($"region mismatch {bad.Count}: " + string.Join(" ", bad.Take(8).Select(r => $"{r.Template.Name}@({r.GridX},{r.GridY}) tag {r.Region} grid {RegionAt(r.GridX, r.GridY)} x{r.X} z{r.Z}")));
        }
        if (LeakLog) foreach (var g in _regions) Godot.GD.Print($"region {g.Id} {g.Label} {g.X0}..{g.X1} x {g.Y0}..{g.Y1} links side {string.Join(",", g.LinksSide)}");
        foreach (var r in _map.Rooms)
        {
            if (r.Region < 0 || r.Region >= _regions.Count || _regions[r.Region].Kind != KindShz) continue;
            foreach (var o in r.Adjacent)
                if (o != null && o.Region >= 0 && o.Region != r.Region && !_shzGate.Contains((o.GridX, o.GridY)))   // (region -1: its own annex rooms and stubs)
                {
                    n++;
                    if (LeakLog && n <= 6) Godot.GD.Print($"shzleak {r.Template.Name}@({r.GridX},{r.GridY}) reg {r.Region} -> {o.Template.Name}@({o.GridX},{o.GridY}) reg {o.Region}");
                }
        }
        return n;
    }
}
