using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ScpcbD.Sim.Map;

/// <summary>One zone of the multi-zone facility (docs/multizone-plan.md): a CB-style band of cells.</summary>
public sealed class ZoneRegion
{
    public int Id, Type, Index;           // Type: 0 light, 1 heavy, 2 entrance; Index: n-th of its type (and kind)
    /// <summary>Layout 3: 0 a plain region, 1 a Super Heavy Zone (Type 1), 2 a Living Quarter Zone (Type 2).</summary>
    public int Kind;
    public int X0, Y0, W, H;              // cell rectangle
    public int X1 => X0 + W - 1;
    public int Y1 => Y0 + H - 1;
    /// <summary>Cells on the region's edge that a link (checkpoint, side corridor, gate) joins.</summary>
    public readonly List<(int x, int y)> Ports = new();
    /// <summary>Its gate's letter (entrance zones), and the gate room's cell.</summary>
    public string Gate = "";
    public (int x, int y) GateCell = (-1, -1);
    public readonly List<int> LinksUp = new(), LinksDown = new(), LinksSide = new();
    /// <summary>Where its corridor carve began (layout 2: the reference cell for Connected).</summary>
    public (int x, int y) CarveStart;
    /// <summary>Layout 15: the wings it's divided into, west to east (none in the Entrance Zone and the living quarters).</summary>
    public readonly List<WingPart> Wings = new();
    public Wing WingAt(int x) { if (Wings.Count == 0) return Wing.None; foreach (var w in Wings) if (x <= w.X1) return w.Wing; return Wings[^1].Wing; }
    public string TypeName => Kind == 1 ? "SHCZ" : Kind == 2 ? "LQZ" : Type switch { 0 => "LCZ", 1 => "HCZ", _ => "EZ" };
    /// <summary>Layout 23: the region this is the lower floor of, and the lower floor this one has (-1: none).</summary>
    public int Parent = -1, Sub = -1;
    public bool IsSub => Parent >= 0;
    public string Label => $"{TypeName}-{Index + 1}{(IsSub ? "B" : "")}";
    public override string ToString() => $"{Label} @({X0},{Y0}) {W}x{H}{(Gate != "" ? " gate " + Gate : "")}";
}

public sealed partial class MapGenerator
{
    /// <summary>Build the multi-zone facility instead of CB's 18x18 map (docs/multizone-plan.md).</summary>
    public bool MultiZone;
    /// <summary>Extra regions per zone type (light, heavy, entrance) on top of the seed's roll; null for none.</summary>
    public int[]? ExtraRegions;
    /// <summary>The default for new generators (set from --multizone).</summary>
    public static bool MultiZoneDefault;
    /// <summary>Region size in cells: about CB's band (18 x 6) plus a row for annex rooms.</summary>
    public const int RegionW = 18, RegionH = 7;
    /// <summary>Empty columns either side of the widest tier (2 until 2026-12-12; 4 gives the tram hubs room).
    /// A loaded save sets it back to the one its map was made with.</summary>
    public static int MarginW = 4;
    /// <summary>A loaded save's map width (MapFound's, the layout's + 2) when the save doesn't say its margin:
    /// GenerateLayout falls back to the old margin if the new one doesn't give that width.</summary>
    public static int? ExpectedMapW;

    readonly List<ZoneRegion> _regions = new();
    int[,] _reg = new int[0, 0];
    /// <summary>Cells whose room is fixed before naming (checkpoints, gates): name and owning region.</summary>
    readonly Dictionary<(int, int), string> _fixedName = new();

    /// <summary>The start room's cell on the multi-zone map.</summary>
    public (int x, int y) StartCell = (-1, -1);

    int RegionAt(int x, int y) => x >= 0 && y >= 0 && x < _reg.GetLength(0) && y < _reg.GetLength(1) ? _reg[x, y] : -1;
    int RegionTypeAt(int x, int y) => RegionAt(x, y) is var r and >= 0 ? _regions[r].Type : -1;

    // ---------------------------------------------------------------- the world

    FacilityLayout GenerateMulti(string seed)
    {
        Rng.Seed(BlitzRandom.SeedFromString(seed));
        int nL = Rng.Rand(2, 4), nH = Rng.Rand(2, 3), nE = Rng.Rand(2, 3);
        // a zone too small for its annex rooms on this seed gets one more region (Facility.GenerateLayout's fallback,
        // 2026-12-18: 65 annex modules; a few seeds' two HCZ regions couldn't hold all 38 HCZ rooms)
        if (ExtraRegions is { } ex) { nL = Math.Min(4, nL + ex[0]); nH = Math.Min(4, nH + ex[1]); nE = Math.Min(4, nE + ex[2]); }
        int maxN = Math.Max(nL, Math.Max(nH, nE));
        int tierW = maxN * RegionW + (maxN - 1);
        W = tierW + 2 * MarginW;                        // margin columns each side (tram hubs and annex rooms sit out there)
        H = 2 + 3 * RegionH + 2 + 2;                    // top margin, three tiers with gap rows, bottom margin
        List<(int type, int x0, int y0)>? v2 = null;
        List<(int type, int kind, int col, int row)>? v3 = null;
        if (LayoutVersion >= 3) { v3 = RingSlots(out int w3, out int h3); PlanSubs(seed, v3, ref h3); W = w3; H = h3; v2 = new(); }
        else if (LayoutVersion >= 2) { v2 = ClusterRects(nL, nH, nE, out int w2, out int h2); W = w2; H = h2; }
        _map = new FacilityLayout { Seed = seed, Width = W, Height = H, Grid = new int[W + 2, H + 2], Names = new string[W + 2, H + 2], MultiZone = true };
        _t = _map.Grid;
        _reg = new int[W + 2, H + 2];
        for (int i = 0; i <= W + 1; i++) for (int j = 0; j <= H + 1; j++) { _map.Names[i, j] = ""; _reg[i, j] = -1; }

        // the tiers, entrance at the top (CB's y grows toward light containment)
        var slotOf = new Dictionary<int, (int col, int row)>();
        if (v3 != null)
        {
            var idx3 = new Dictionary<(int, int), int>();
            foreach (var (type, kind, col, row) in v3)
            {
                var (x0, y0) = SlotOrigin(col, row);
                idx3.TryGetValue((type, kind), out int ix); idx3[(type, kind)] = ix + 1;
                var r = new ZoneRegion { Id = _regions.Count, Type = type, Kind = kind, Index = ix, X0 = x0, Y0 = y0, W = V3W, H = V3H };
                _regions.Add(r);
                slotOf[r.Id] = (col, row);
                for (int x = r.X0; x <= r.X1; x++) for (int y = r.Y0; y <= r.Y1; y++) _reg[x, y] = r.Id;
            }
        }
        AddSubs();
        if (v2 != null)
        {
            int[] idx = new int[3];
            foreach (var (type, x0, y0) in v2)
            {
                var r = new ZoneRegion { Id = _regions.Count, Type = type, Index = idx[type]++, X0 = x0, Y0 = y0, W = RegionW, H = RegionH };
                _regions.Add(r);
                for (int x = r.X0; x <= r.X1; x++) for (int y = r.Y0; y <= r.Y1; y++) _reg[x, y] = r.Id;
            }
        }
        int[] counts = v2 != null ? new int[3] : new[] { nL, nH, nE };
        int[] tierY = { 2 + 2 * (RegionH + 1), 2 + (RegionH + 1), 2 };
        for (int type = 0; type < 3; type++)
        {
            int n = counts[type];
            int w = n * RegionW + (n - 1);
            int x0 = MarginW + (tierW - w) / 2;
            for (int i = 0; i < n; i++)
            {
                var r = new ZoneRegion { Id = _regions.Count, Type = type, Index = i, X0 = x0 + i * (RegionW + 1), Y0 = tierY[type], W = RegionW, H = RegionH };
                _regions.Add(r);
                for (int x = r.X0; x <= r.X1; x++) for (int y = r.Y0; y <= r.Y1; y++) _reg[x, y] = r.Id;
            }
        }
        _map.Regions.AddRange(_regions);
        AssignWings(seed); WingsBelow();

        if (v3 != null) LinksV3(slotOf); else if (v2 != null) LinksV2(); else Links();
        // the entrance zone's corridors jog (Bend), all but its biggest region: the zone's tram hub needs a 2x2 block with
        // free cells along a straight corridor, which is just what a bend uses up (200 seeds, EZ hubs unplaced: 18 with every
        // region bent, 10 with none, 13 like this)
        var keepStraight = _regions.Where(q => q.Type == 2).OrderByDescending(q => (q.X1 - q.X0) * (q.Y1 - q.Y0)).FirstOrDefault();
        if (v3 != null) foreach (var r in _regions) CarveLattice(r);   // layout 3: a twisting maze with loops, not CB's bands
        else
        {
            foreach (var r in _regions) { CarveRegion(r); if (r.Type == 2 && (r != keepStraight || v2 != null)) Bend(r); }
            if (v2 != null) foreach (var r in _regions) { AddLoops(r); AddBranches(r); }
        }
        // CB's room-type counts (neighbours), with the checkpoints kept
        for (int y = 1; y <= H; y++)
            for (int x = 1; x <= W; x++)
                if (_t[x, y] > 0 && _t[x, y] < 255) _t[x, y] = M1(x + 1, y) + M1(x - 1, y) + M1(x, y + 1) + M1(x, y - 1);
        foreach (var r in _regions) ForceShapes(r);
        PlaceShafts();

        // the annex, then CB's named rooms over the regions
        var gsw = System.Diagnostics.Stopwatch.StartNew();
        var gprof = new System.Text.StringBuilder();
        long galloc = GC.GetTotalAllocatedBytes();
        void Lap(string what) { long al = GC.GetTotalAllocatedBytes(); gprof.Append($" {what} {gsw.ElapsedMilliseconds}({(al - galloc) >> 20}MB)"); galloc = al; gsw.Restart(); }
        var (r1, r2, r2c, r3, r4) = CountByType();
        Lap("carve");
        PlaceAnnex(seed, r1, r2, r2c, r3, r4);
        Lap("annex");
        CreateMultiRooms();
        Lap("rooms");

        CreateRoom(0, Room1, (W - 1) * 8, 500, 8, "gatea");
        CreateRoom(0, Room1, (W - 1) * 8, 0, (H - 1) * 8, "pocketdimension");
        if (IntroEnabled) CreateRoom(0, Room1, 8, 0, (H - 1) * 8, "173");
        CreateRoom(0, Room1, 8, 800, 0, "dimension1499");

        Lap("extra");
        PreventAllRoomOverlaps();
        Lap("prevent");
        CompensateAnnex();
        Lap("compensate");
        FixRoomOverlaps();
        Lap("fixoverlaps");
        AuditAndFix();   // check 3: every room, every height (MapGenerator.Audit.cs)
        Lap("audit");
        // layout 3: CB's overlap pass swaps rooms between cells, leaving their region tags stale (318 on one map):
        // tag each room by the cell it ends in (layouts 1-2 keep theirs, as their saves were made)
        if (v3 != null)
            foreach (var r in _map.Rooms)
                if (r.Y == 0) r.Region = RegionAt(r.GridX, r.GridY);   // (-1 out of every region: stubs, the margins)
        MultiDoors();
        if (v3 != null) LockShzGates();
        TramHubDoors();
        Lap("doors");
        FinishLayout();
        JoinShafts();
        Lap("finish");
        if (GenProf) Godot.GD.Print("genprof:" + gprof);
        return _map;
    }

    /// <summary>The links: every region joins each region it overlaps in the tier above through a
    /// checkpoint in the gap row, its tier neighbours through a corridor in the gap column, and each
    /// entrance zone gets a gate on its top edge.</summary>
    static readonly bool GenProf = System.Environment.GetEnvironmentVariable("GENPROF") == "1";

    void Links()
    {
        foreach (var lo in _regions)
            foreach (var up in _regions.Where(u => u.Type == lo.Type + 1))
            {
                int a = Math.Max(lo.X0, up.X0) + 2, b = Math.Min(lo.X1, up.X1) - 2;
                if (b < a) continue;
                int cx = Rng.Rand(a, b);
                int gy = up.Y1 + 1;                     // the gap row between the tiers
                _t[cx, gy] = 255;
                _reg[cx, gy] = lo.Id;                   // the checkpoint counts with the zone below
                _fixedName[(cx, gy)] = lo.Type == 0 ? "checkpoint1" : "checkpoint2";
                lo.Ports.Add((cx, lo.Y0)); up.Ports.Add((cx, up.Y1));
                lo.LinksUp.Add(up.Id); up.LinksDown.Add(lo.Id);
            }
        foreach (var r in _regions)
        {
            var right = _regions.FirstOrDefault(o => o.Type == r.Type && o.Index == r.Index + 1);
            if (right != null)
            {
                int gy = Rng.Rand(r.Y0 + 1, r.Y1 - 1), gx = r.X1 + 1;
                _t[gx, gy] = 1;
                _reg[gx, gy] = r.Id;
                r.Ports.Add((r.X1, gy)); right.Ports.Add((right.X0, gy));
                r.LinksSide.Add(right.Id); right.LinksSide.Add(r.Id);
            }
        }
        // the start room, as CB's: a dead end below the first light zone's bottom row with its corridor
        // straight above it (the spawn and the intro assume that turn), and the row east of it clear
        // (the room reaches about two cells that way)
        {
            var l0 = _regions.First(r => r.Type == 0);
            int sx = Rng.Rand(l0.X0 + 3, l0.X1 - 6), sy = l0.Y1 + 1;
            _t[sx, sy] = 1;
            _reg[sx, sy] = l0.Id;
            _fixedName[(sx, sy)] = "start";
            l0.Ports.Insert(0, (sx, l0.Y1));   // the carve starts from it
            StartCell = (sx, sy);
        }
        // the gates: Gate A, Gate B, then C, D... to the entrance zones in a seeded order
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

    /// <summary>CB's band carve inside one region: horizontal runs and rises with 3-4 hallways each,
    /// from the bottom port up to the top row; then every other port joined by an L-shaped corridor.</summary>
    void CarveRegion(ZoneRegion r)
    {
        bool In(int x, int y) => x >= r.X0 && x <= r.X1 && y >= r.Y0 && y <= r.Y1;
        var bottom = r.Ports.Where(p => p.y == r.Y1).Select(p => (int?)p.x).FirstOrDefault();
        int x = bottom ?? Rng.Rand(r.X0 + 4, r.X1 - 4), y = r.Y1;
        _t[x, y] = 1;
        r.CarveStart = (x, y);
        int temp = x;
        while (true)
        {
            int width = Rng.Rand(10, 15) * RegionW / 18;
            if (x > r.X0 + RegionW * 0.6f) width = -width;
            else if (x > r.X0 + RegionW * 0.4f) x -= width / 2;
            if (x + width > r.X1 - 1) width = r.X1 - 1 - x;
            else if (x + width < r.X0 + 1) width = -(x - r.X0) + 1;
            x = Math.Min(x, x + width);
            width = Math.Abs(width);
            x = Math.Clamp(x, r.X0 + 1, r.X1 - 1);
            for (int i = x; i <= Math.Min(x + width, r.X1 - 1); i++) _t[i, y] = 1;
            if (y <= r.Y0) break;

            // the Entrance Zone's rows sit further apart, leaving room for Bend's detours (user 2026-12-14: less straight)
            int height = r.Type == 2 ? Rng.Rand(3, 4) : Rng.Rand(2, 3);
            if (y - height < r.Y0) height = y - r.Y0;
            int hallways = Rng.Rand(3, 4);
            for (int i = 1; i <= hallways; i++)
            {
                int x2 = Math.Clamp(Rng.Rand(x, Math.Max(x, x + width - 1)), r.X0 + 1, r.X1 - 1);
                while (x2 < x + width && (_t[x2, y - 1] != 0 || _t[x2 - 1, y - 1] != 0 || _t[x2 + 1, y - 1] != 0)) x2++;
                if (x2 >= x + width && i > 1) continue;
                int th;
                if (i == 1) { th = height; x2 = Math.Clamp(Rng.Rand(2) == 1 ? x : x + width, r.X0 + 1, r.X1 - 1); }
                else th = Rng.Rand(1, height);
                for (int y2 = y - th; y2 <= y; y2++) _t[x2, y2] = 1;
                if (th == height) temp = x2;
            }
            x = temp;
            y -= height;
        }
        // the other ports: an L from each to the nearest carved cell
        foreach (var (px, py) in r.Ports)
        {
            if (_t[px, py] != 0 && Connected(r, px, py)) continue;
            _t[px, py] = 1;
            (int bx, int by) best = (-1, -1); int bd = int.MaxValue;
            for (int cx = r.X0; cx <= r.X1; cx++)
                for (int cy = r.Y0; cy <= r.Y1; cy++)
                {
                    if (_t[cx, cy] == 0 || (cx, cy) == (px, py) || r.Ports.Contains((cx, cy)) && !Connected(r, cx, cy)) continue;
                    int d = Math.Abs(cx - px) + Math.Abs(cy - py);
                    if (d < bd) { bd = d; best = (cx, cy); }
                }
            if (best.bx < 0) continue;
            // step inward first (off the region's edge), then across, then along
            int sx = px, sy = py;
            int stepY = py == r.Y0 ? 1 : py == r.Y1 ? -1 : 0, stepX = px == r.X0 ? 1 : px == r.X1 ? -1 : 0;
            if (In(sx + stepX, sy + stepY) && (stepX != 0 || stepY != 0)) { sx += stepX; sy += stepY; _t[sx, sy] = 1; }
            while (sx != best.bx) { sx += Math.Sign(best.bx - sx); _t[sx, sy] = 1; }
            while (sy != best.by) { sy += Math.Sign(best.by - sy); _t[sx, sy] = 1; }
        }
    }

    /// <summary>
    /// The Entrance Zone, less straight (user 2026-12-14): CB's carving lays long rows joined by rungs. Here some
    /// stretches of a long straight run are lifted one cell aside into a detour (B -> up -> along -> down -> F), so
    /// corridors jog and turn; nothing is disconnected, and a detour only goes where it touches nothing else.
    /// </summary>
    void Bend(ZoneRegion r)
    {
        int bends = 0, want = Math.Max(3, (r.X1 - r.X0) * (r.Y1 - r.Y0) / 12);
        bool Inner(int x, int y) => x > r.X0 && x < r.X1 && y > r.Y0 && y < r.Y1 && !r.Ports.Contains((x, y));
        bool Free(int x, int y) => Inner(x, y) && _t[x, y] == 0;
        for (int attempt = 0; attempt < 1500 && bends < want; attempt++)
        {
            bool horiz = Rng.Rand(2) == 1;
            int x = Rng.Rand(r.X0 + 1, r.X1 - 1), y = Rng.Rand(r.Y0 + 1, r.Y1 - 1);
            int len = Rng.Rand(2, 3);
            (int dx, int dy) along = horiz ? (1, 0) : (0, 1), side = horiz ? (0, Rng.Rand(2) == 1 ? 1 : -1) : (Rng.Rand(2) == 1 ? 1 : -1, 0);
            // B, then len cells to lift, then F: all carved, the lifted ones plain straights (no side links)
            bool ok = true;
            for (int i = 0; i <= len + 1 && ok; i++)
            {
                int cx = x + along.dx * i, cy = y + along.dy * i;
                if (!Inner(cx, cy) || _t[cx, cy] == 0) { ok = false; break; }
                if (i >= 1 && i <= len)
                {
                    if (M1(cx + side.dx, cy + side.dy) + M1(cx - side.dx, cy - side.dy) != 0) ok = false;
                    if (_fixedName.ContainsKey((cx, cy))) ok = false;
                }
            }
            if (!ok) continue;
            // the detour row beside it, from B to F, must be empty, and so must everything around it
            for (int i = 0; i <= len + 1 && ok; i++)
            {
                int cx = x + along.dx * i + side.dx, cy = y + along.dy * i + side.dy;
                if (!Free(cx, cy) || !Free(cx + side.dx, cy + side.dy)) ok = false;
            }
            if (ok && (!Free(x - along.dx + side.dx, y - along.dy + side.dy) || !Free(x + along.dx * (len + 2) + side.dx, y + along.dy * (len + 2) + side.dy))) ok = false;
            if (!ok) continue;
            for (int i = 1; i <= len; i++) _t[x + along.dx * i, y + along.dy * i] = 0;
            for (int i = 0; i <= len + 1; i++) _t[x + along.dx * i + side.dx, y + along.dy * i + side.dy] = 1;
            bends++;
        }
        BendsMade += bends;
    }
    public int BendsMade;

    /// <summary>Is the cell joined (through carved cells inside the region) to the region's main corridor?</summary>
    bool Connected(ZoneRegion r, int x, int y)
    {
        var start = r.Ports.FirstOrDefault(p => p.y == r.Y1);
        if (LayoutVersion >= 2 && (start == default || _t[start.x, start.y] == 0)) start = r.CarveStart;
        if (start == default || _t[start.x, start.y] == 0) return false;
        var seen = new HashSet<(int, int)> { start };
        var q = new Queue<(int, int)>(); q.Enqueue(start);
        while (q.Count > 0)
        {
            var (cx, cy) = q.Dequeue();
            if ((cx, cy) == (x, y)) return true;
            foreach (var (dx, dy) in Dirs4)
            {
                int nx = cx + dx, ny = cy + dy;
                if (nx < r.X0 || nx > r.X1 || ny < r.Y0 || ny > r.Y1 || _t[nx, ny] == 0 || !seen.Add((nx, ny))) continue;
                q.Enqueue((nx, ny));
            }
        }
        return false;
    }

    /// <summary>CB's per-zone forcing, inside one region: at least 5 ROOM1s (dead ends grown off straight
    /// corridors and corners), one ROOM4 and one ROOM2C.</summary>
    void ForceShapes(ZoneRegion g)
    {
        bool Inside(int x, int y) => x >= g.X0 + 1 && x <= g.X1 - 1 && y >= g.Y0 && y <= g.Y1;
        bool Straight(int x, int y) => M1(x + 1, y) + M1(x - 1, y) == 2 || M1(x, y + 1) + M1(x, y - 1) == 2;
        int Count(int shape) => Cells(g).Count(c => ShapeAt(c.x, c.y) == shape);
        // ROOM1s
        // (layout 3, user 2026-12-18: dead ends route back into the maze where they can; only as many are grown back as
        // the zone's named one-door rooms need, shared over its regions, plus one spare)
        int needR1 = 5;
        if (HasKinds)
        {
            int regs = Math.Max(1, _regions.Count(q => q.Type == g.Type && q.Kind != KindShz && !q.IsSub));
            needR1 = g.Kind == KindShz || g.IsSub ? 1 : (Named[g.Type].Count(n => n.Item2 == Room1) + regs - 1) / regs + 1;
        }
        for (int y = g.Y0; y <= g.Y1 && Count(Room1) < needR1; y++)
            for (int x = g.X0 + 1; x <= g.X1 - 1 && Count(Room1) < needR1; x++)
            {
                if (_t[x, y] != 0 || M1(x + 1, y) + M1(x - 1, y) + M1(x, y + 1) + M1(x, y - 1) != 1) continue;
                var (nx, ny) = _t[x + 1, y] != 0 ? (x + 1, y) : _t[x - 1, y] != 0 ? (x - 1, y) : _t[x, y + 1] != 0 ? (x, y + 1) : (x, y - 1);
                if (RegionAt(nx, ny) != g.Id || _t[nx, ny] == 255 || _fixedName.ContainsKey((nx, ny))) continue;
                if (!((_t[nx, ny] == 2 && Straight(nx, ny)) || _t[nx, ny] == 3)) continue;
                _t[nx, ny]++; _t[x, y] = 1; _reg[x, y] = g.Id;
            }
        // a ROOM4
        if (Count(Room4) < 1)
            foreach (var (x, y) in Cells(g).Where(c => _t[c.x, c.y] == 3 && Inside(c.x, c.y)).ToList())
            {
                foreach (var (dx, dy) in Dirs4)
                {
                    int ex = x + dx, ey = y + dy;
                    if (!Inside(ex, ey) || _t[ex, ey] != 0 || (_t[ex + dy, ey + dx] | _t[ex - dy, ey - dx] | _t[ex + dx, ey + dy]) != 0) continue;
                    _t[ex, ey] = 1; _reg[ex, ey] = g.Id; _t[x, y] = 4;
                    break;
                }
                if (_t[x, y] == 4) break;
            }
        // a ROOM2C: a dead end turned into a corner with a stub beside it
        if (Count(Room2C) < 1)
            foreach (var (x, y) in Cells(g).Where(c => _t[c.x, c.y] == 1 && Inside(c.x, c.y) && !_fixedName.ContainsKey(c)).ToList())
            {
                var (bx, by) = Dirs4.First(d => _t[x + d.Item1, y + d.Item2] > 0);
                int fx = x - bx, fy = y - by;                                      // straight on, away from its corridor
                if (!Inside(fx, fy) || _t[fx, fy] != 0) continue;
                foreach (var (sx, sy) in new[] { (fy - y, fx - x), (y - fy, x - fx) }) // either side of that cell
                {
                    int tx = fx + sx, ty = fy + sy;
                    if (!Inside(tx, ty) || _t[tx, ty] != 0 || M1(tx + 1, ty) + M1(tx - 1, ty) + M1(tx, ty + 1) + M1(tx, ty - 1) != 1) continue;
                    if (M1(fx + 1, fy) + M1(fx - 1, fy) + M1(fx, fy + 1) + M1(fx, fy - 1) != 1) continue;
                    _t[x, y] = 2; _t[fx, fy] = 2; _t[tx, ty] = 1;
                    _reg[fx, fy] = g.Id; _reg[tx, ty] = g.Id;
                    return;
                }
            }
    }

    IEnumerable<(int x, int y)> Cells(ZoneRegion g)
    {
        for (int y = 0; y <= H + 1; y++)
            for (int x = 0; x <= W + 1; x++)
                if (_reg[x, y] == g.Id && _t[x, y] > 0) yield return (x, y);
    }

    /// <summary>The CB room shape a carved cell will get (Room1..Room4, Room2C for corners), 0 if none.</summary>
    int ShapeAt(int x, int y)
    {
        if (_t[x, y] <= 0) return 0;
        if (_t[x, y] == 255) return Room2;
        int n = Nb(x, y, 1, 0) + Nb(x, y, -1, 0) + Nb(x, y, 0, 1) + Nb(x, y, 0, -1);
        return n switch
        {
            1 => Room1,
            2 => On(x, y, -1, 0) && On(x, y, 1, 0) || On(x, y, 0, -1) && On(x, y, 0, 1) ? Room2 : Room2C,
            3 => Room3,
            4 => Room4,
            _ => 0,
        };
    }

    (int[] r1, int[] r2, int[] r2c, int[] r3, int[] r4) CountByType()
    {
        var r1 = new int[3]; var r2 = new int[3]; var r2c = new int[3]; var r3 = new int[3]; var r4 = new int[3];
        for (int y = 1; y <= H; y++)
            for (int x = 1; x <= W; x++)
            {
                int t = RegionTypeAt(x, y);
                if (t < 0 || _fixedName.ContainsKey((x, y))) continue;
                switch (ShapeAt(x, y)) { case Room1: r1[t]++; break; case Room2: r2[t]++; break; case Room2C: r2c[t]++; break; case Room3: r3[t]++; break; case Room4: r4[t]++; break; }
            }
        return (r1, r2, r2c, r3, r4);
    }

    // ---------------------------------------------------------------- CB's named rooms

    /// <summary>CB's named rooms by zone type: (name, shape, fraction of that shape's slots; -1 = slot 0
    /// of the first region of the type, i.e. the intro's own rooms).</summary>
    static readonly (string name, int shape, float frac)[][] Named =
    {
        new[]
        {
            ("roompj", Room1, 0.1f), ("914", Room1, 0.3f), ("room1archive", Room1, 0.5f), ("room205", Room1, 0.6f),
            ("lockroom", Room2C, -1f), ("room1162", Room2C, 0.5f),
            ("room2closets", Room2, -1f), ("room2testroom2", Room2, 0.1f), ("room2scps", Room2, 0.2f), ("room2storage", Room2, 0.3f), ("room2gw_b", Room2, 0.4f),
            ("room2sl", Room2, 0.5f), ("room2store_armory1", Room2, 0.45f), ("room012", Room2, 0.55f), ("room2scps2", Room2, 0.6f), ("room1123", Room2, 0.7f), ("room2elevator", Room2, 0.85f),
            ("room3storage", Room3, 0.5f), ("room4info", Room4, 0.3f),
        },
        new[]
        {
            ("room079", Room1, 0.15f), ("room106", Room1, 0.3f), ("008", Room1, 0.4f), ("room035", Room1, 0.5f), ("coffin", Room1, 0.7f),
            ("room2nuke", Room2, 0.1f), ("room2tunnel", Room2, 0.25f), ("room049", Room2, 0.4f), ("room2shaft", Room2, 0.6f), ("testroom", Room2, 0.7f), ("room2store_armory2", Room2, 0.8f), ("room2servers", Room2, 0.9f),
            ("room513", Room3, 0.3f), ("room966", Room3, 0.6f), ("room2cpit", Room2C, 0.5f),
        },
        new[]
        {
            ("room1lifts", Room1, 0.1f),
            ("room2poffices", Room2, 0.1f), ("room2cafeteria", Room2, 0.2f), ("room2sroom", Room2, 0.3f), ("room2servers2", Room2, 0.4f), ("room2offices", Room2, 0.45f),
            ("room2offices4", Room2, 0.5f), ("room860", Room2, 0.6f), ("room2store_armory3", Room2, 0.65f), ("medibay", Room2, 0.7f), ("room2poffices2", Room2, 0.8f), ("room2offices2", Room2, 0.9f),
            ("room2ccont", Room2C, 0.2f), ("lockroom2", Room2C, 0.7f),
            ("room3servers", Room3, 0.3f), ("room3servers2", Room3, 0.7f), ("room3offices", Room3, 0.5f),
        },
    };

    /// <summary>Layout 10's own named rooms, after CB's: the tram control rooms, one per zone type (user 2026-12-25).</summary>
    static readonly (string name, int shape, float frac)[] Named10 =
        { (StorageRoomSpecs.TramControl + "1", Room2, 0.65f), (StorageRoomSpecs.TramControl + "2", Room2, 0.5f), (StorageRoomSpecs.TramControl + "3", Room2, 0.35f) };

    /// <summary>Named rooms the map couldn't fit (no free slot of their shape in any region of their type).</summary>
    public readonly List<string> NamedUnplaced = new();

    /// <summary>The cells in CB's creation order (rows from the bottom, left to right) and what each holds.</summary>
    IEnumerable<(int x, int y)> CreationOrder()
    {
        for (int y = H; y >= 0; y--)
            for (int x = 0; x <= W; x++)
                if (_t[x, y] > 0 || _hallAt.ContainsKey((x, y)) || _annexAt.ContainsKey((x, y))) yield return (x, y);
    }

    /// <summary>Whether a cell takes one of CB's room slots (and which shape): annex, hall, stub and fixed
    /// cells don't.</summary>
    int SlotShape(int x, int y)
    {
        if (_hallAt.ContainsKey((x, y)) || _annexAt.ContainsKey((x, y)) || _hubAt.ContainsKey((x, y)) || _stubZone.ContainsKey((x, y)) || _fixedName.ContainsKey((x, y)) || _t[x, y] == 255) return 0;
        return RegionAt(x, y) < 0 ? 0 : ShapeAt(x, y);
    }

    /// <summary>The cell a dead end (ROOM1) opens onto, or null.</summary>
    (int x, int y)? FrontOf(int x, int y)
    {
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            int nx = x + dx, ny = y + dy;
            if (nx >= 0 && ny >= 0 && nx < W && ny < H && On(x, y, dx, dy)) return (nx, ny);
        }
        return null;
    }

    /// <summary>(user 2026-12-19: "in front of 106's chamber always put a high security office that contains a level 4
    /// keycard") SCP-106's chamber goes to a dead end of its region whose way out is a free straight cell, and that cell
    /// becomes the office (StorageRoomSpecs.Office106). The chamber trades places with whatever was in that dead end.</summary>
    void PlaceOffice106(Dictionary<(int reg, int shape), List<(int x, int y)>> slots)
    {
        OfficeUnplaced = null; Office106Placed = false;
        (int x, int y)? at = null;
        for (int x = 0; x < W && at == null; x++) for (int y = 0; y < H; y++) if (_map.Names[x, y] == "room106") { at = (x, y); break; }
        if (at is not { } c106) { OfficeUnplaced = "no room106"; return; }
        int reg = RegionAt(c106.x, c106.y);
        // a straight cell CB would fill: a region slot, or a branch stub's corridor cell
        bool FreeFront((int x, int y) c) => FrontOf(c.x, c.y) is { } f && ShapeAt(f.x, f.y) == Room2 && _map.Names[f.x, f.y] == ""
            && (SlotShape(f.x, f.y) == Room2 ? RegionAt(f.x, f.y) == RegionAt(c.x, c.y) : _stubZone.ContainsKey(f) && !_hallAt.ContainsKey(f) && !_annexAt.ContainsKey(f) && !_hubAt.ContainsKey(f) && !_fixedName.ContainsKey(f) && _t[f.x, f.y] != 255);
        var cand = new List<(int x, int y)> { c106 };
        // then the other dead ends of the same region, then of heavy containment's other (non-SHZ) regions
        foreach (var g in _regions.Where(q => q.Type == _regions[reg].Type && q.Kind != KindShz).OrderBy(q => q.Id == reg ? 0 : 1))
            if (slots.TryGetValue((g.Id, Room1), out var l)) cand.AddRange(l.Where(p => p != c106 && !_fixedName.ContainsKey(p)));
        // layout 12: first the dead ends where the chamber, bigger than its cell, runs into no SCP's room or hall (they are placed
        // already; it was the commonest reason for making the whole map again)
        if (LayoutVersion >= 18 && HasWings && Try(cand.Where(c => Clear106(c.x, c.y) && RegionAt(c.x, c.y) is var g and >= 0 && _regions[g].Kind == KindNormal && _regions[g].WingAt(c.x) == Wing.Dangerous).ToList(), true)) return;
        if (LayoutVersion >= 12 && Try(cand.Where(c => Clear106(c.x, c.y)).ToList(), true)) return;
        if (Try(cand, false)) return;
        bool Try(List<(int x, int y)> list, bool clear)
        {
        foreach (var c in list)
        {
            if (!FreeFront(c)) continue;
            if (c != c106) (_map.Names[c.x, c.y], _map.Names[c106.x, c106.y]) = ("room106", _map.Names[c.x, c.y]);
            var f = FrontOf(c.x, c.y)!.Value;
            _map.Names[f.x, f.y] = StorageRoomSpecs.Office106;
            Office106Placed = true;
            return true;
        }
        // none free: a straight slot holding another named room, which moves to a free straight slot of its type's regions
        foreach (var c in list)
        {
            if (FrontOf(c.x, c.y) is not { } f || SlotShape(f.x, f.y) != Room2 || RegionAt(f.x, f.y) != RegionAt(c.x, c.y)) continue;
            string moved = _map.Names[f.x, f.y];
            if (moved == "" || moved == "room106" || StorageRoomSpecs.IsShz(moved)) continue;
            int type = _regions[RegionAt(f.x, f.y)].Type;
            (int x, int y)? to = null;
            foreach (var g in _regions.Where(q => q.Type == type && q.Kind != KindShz))
                if (slots.TryGetValue((g.Id, Room2), out var l) && l.FirstOrDefault(p => _map.Names[p.x, p.y] == "" && p != f) is var p2 && p2 != default) { to = p2; break; }
            if (to is not { } t2) continue;
            _map.Names[t2.x, t2.y] = moved;
            if (c != c106) (_map.Names[c.x, c.y], _map.Names[c106.x, c106.y]) = ("room106", _map.Names[c.x, c.y]);
            _map.Names[f.x, f.y] = StorageRoomSpecs.Office106;
            Office106Placed = true;
            return true;
        }
        // still none (every dead end opens onto a junction or corner, ~2 maps in 100): a dead end with open ground beyond it
        // grows a cell - the dead end turns straight and becomes the office, the chamber goes on the new end
        bool Empty(int x, int y) => x >= 1 && y >= 1 && x < W && y < H && _t[x, y] == 0 && !_hallAt.ContainsKey((x, y)) && !_annexAt.ContainsKey((x, y)) && !_hubAt.ContainsKey((x, y));
        foreach (var c in list)
        {
            if (FrontOf(c.x, c.y) is not { } f || _stubZone.ContainsKey(c) || _fixedName.ContainsKey(c)) continue;
            int dx = c.x - f.x, dy = c.y - f.y;
            var n = (x: c.x + dx, y: c.y + dy);
            if (!Empty(n.x, n.y) || !Empty(n.x + dx, n.y + dy) || !Empty(n.x + dy, n.y + dx) || !Empty(n.x - dy, n.y - dx)) continue;
            if (clear && !Clear106(n.x, n.y, Room1AngleFrom(-dx, -dy))) continue;
            if (RegionAt(n.x, n.y) is var rn && rn >= 0 && rn != RegionAt(c.x, c.y)) continue;
            string old = _map.Names[c.x, c.y];
            _t[n.x, n.y] = 1;
            _reg[n.x, n.y] = RegionAt(c.x, c.y);
            if (c != c106) _map.Names[c106.x, c106.y] = old == "room106" ? "" : old;
            _map.Names[c.x, c.y] = StorageRoomSpecs.Office106;
            _map.Names[n.x, n.y] = "room106";
            Office106Placed = true;
            return true;
        }
        return false;
        }
        OfficeUnplaced = "no dead end with a free straight cell in front";
    }
    public string? OfficeUnplaced;

    static float Room1AngleFrom(int dx, int dy) => dy == 1 ? 180 : dx == -1 ? 270 : dx == 1 ? 90 : 0;   // as Room1Angle, the way out given

    /// <summary>SCP-106's chamber in this dead end would touch no annex room or hallway.</summary>
    bool Clear106(int x, int y, float? angle = null)
    {
        if (_templates.Find(t => t.Name == "room106") is not { } rt || _extents(rt) is not { } e) return true;
        float a = angle ?? Room1Angle(x, y);
        var p = TFormVector(e.min, a); var q = TFormVector(e.max, a);
        var box = (new Vector2(MathF.Min(p.X, q.X) + x * 8, MathF.Min(p.Z, q.Z) + y * 8), new Vector2(MathF.Max(p.X, q.X) + x * 8, MathF.Max(p.Z, q.Z) + y * 8));
        foreach (var (c, m) in _annexAt) if (Deep(AnnexFootprint(c.Item1 * 8, c.Item2 * 8, m.dx, m.dy, m.spec), box)) return false;
        foreach (var (c, h) in _hallAt) foreach (var r in HallRectsAt(c, h)) if (Deep(r, box)) return false;
        return true;
    }
    bool Office106Placed;

    /// <summary>(user 2026-12-19) each Super Heavy Zone region: one high-value vault and one containment supply store, on
    /// free straight cells (a region keeps at least two of them for ordinary rooms).</summary>
    void PlaceShzStorage(Dictionary<(int reg, int shape), List<(int x, int y)>> slots)
    {
        foreach (var g in _regions.Where(q => q.Kind == KindShz))
        {
            if (!slots.TryGetValue((g.Id, Room2), out var l)) continue;
            var free = l.Where(c => _map.Names[c.x, c.y] == "").ToList();
            var names = new[] { StorageRoomSpecs.ShzVault, StorageRoomSpecs.ShzSupply };
            for (int i = 0; i < names.Length && free.Count > 2; i++)
            {
                var c = free[Rng.Rand(0, free.Count - 1)];
                free.Remove(c);
                _map.Names[c.x, c.y] = names[i];
            }
        }
    }

    /// <summary>Layout 10: a room that lifts a lockdown (SCP-008's chamber: the Entrance Zone's checkpoints; the surveillance
    /// room: heavy containment's) stands where the player can get before that lockdown. One placed in a zone only reached
    /// from beyond it trades places with a room of the same shape that isn't (user 2026-12-25: SCP-008 in a heavy zone with
    /// no way in but from the Entrance Zone, a map nobody could finish).</summary>
    public List<string> LockedOut() => !MultiZone ? new() : new[] { ("008", "checkpoint2"), ("room2sl", "checkpoint1"), (StorageRoomSpecs.TramControl + "1", "checkpoint1"), (StorageRoomSpecs.TramControl + "2", "checkpoint2") }
        .Where(t => FacilityLayout.CutOff(_map.Rooms, t.Item1, t.Item2)).Select(t => t.Item1)
        .Concat(_map.Rooms.Where(r => StorageRoomSpecs.IsTramControl(r.Template.Name) && r.Region >= 0 && _regions[r.Region].Kind == KindShz).Select(r => r.Template.Name + " (SHCZ)")).ToList();   // (nor behind its Level 4 doors)

    void KeepInReach(string name, int shape, int type)
    {
        (int x, int y)? at = null;
        for (int x = 0; x < W && at == null; x++) for (int y = 0; y < H; y++) if (_map.Names[x, y] == name) { at = (x, y); break; }
        if (at is not { } c) return;
        var ok = FacilityLayout.ReachBelow(_regions, type);
        if (ok.Contains(RegionAt(c.x, c.y))) return;
        var to = CreationOrder().Where(p => SlotShape(p.x, p.y) == shape && RegionTypeAt(p.x, p.y) == type && ok.Contains(RegionAt(p.x, p.y)) && _regions[RegionAt(p.x, p.y)].Kind == KindNormal
            && _map.Names[p.x, p.y] is not ("room106" or StorageRoomSpecs.Office106 or "room2closets" or "008" or "room2sl") && !StorageRoomSpecs.IsTramControl(_map.Names[p.x, p.y])).ToList();
        if (to.Count == 0) return;
        // one that holds no named room of its own first
        var t = to.OrderBy(p => _map.Names[p.x, p.y] == "" ? 0 : 1).ThenBy(p => (p.x * 31 + p.y * 17) % 13).First();
        (_map.Names[t.x, t.y], _map.Names[c.x, c.y]) = (name, _map.Names[t.x, t.y]);
    }

    /// <summary>Layout 21: one event room of each hostile SCP (HallRoomSpecs.Events) on a free straight cell of its zone: an ordinary
    /// region the player can reach early, one to a region while there are enough of them, never next to each other. Dice of its own.</summary>
    void PlaceEventRooms(Dictionary<(int reg, int shape), List<(int x, int y)>> slots)
    {
        var rng = new BlitzRandom(BlitzRandom.SeedFromString(MapSeed) ^ 0x5CE7); for (int i = 0; i < 4; i++) rng.Rand(2);
        var used = new Dictionary<int, int>(); var at = new List<(int x, int y)>();
        foreach (var sp in HallRoomSpecs.EventsPlaced)
        {
            var reach = FacilityLayout.ReachBelow(_regions, sp.Zone - 1);
            var free = _regions.Where(g => g.Type == sp.Zone - 1 && slots.ContainsKey((g.Id, Room2)))
                .SelectMany(g => slots[(g.Id, Room2)].Where(c => _map.Names[c.x, c.y] == "" && g.GateCell != c && !AnnexAvoid.Contains(c)).Select(c => (c, g, d: rng.Rand(1, 100000)))).ToList();
            // a door at either end: none is made towards an annex hall or a tram hub
            bool Doors((int x, int y) c) { foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) if (_t[c.x + dx, c.y + dy] > 0 && (AnnexCell(c.x + dx, c.y + dy) || HubCell(c.x + dx, c.y + dy))) return false; return true; }
            if (free.Any(q => Doors(q.c))) free.RemoveAll(q => !Doors(q.c));
            if (free.Count == 0) { NamedUnplaced.Add(sp.Name); continue; }
            var best = free.OrderBy(q => q.g.Kind == KindNormal ? 0 : 1).ThenBy(q => reach.Contains(q.g.Id) ? 0 : 1).ThenBy(q => at.Any(a => Math.Abs(a.x - q.c.x) + Math.Abs(a.y - q.c.y) < 3) ? 1 : 0)
                .ThenBy(q => used.GetValueOrDefault(q.g.Id)).ThenBy(q => q.d).First();
            _map.Names[best.c.x, best.c.y] = sp.Name; used[best.g.Id] = used.GetValueOrDefault(best.g.Id) + 1; at.Add(best.c);
        }
    }

    void CreateMultiRooms()
    {
        // each region's slots per shape, in creation order
        var slots = new Dictionary<(int reg, int shape), List<(int x, int y)>>();
        foreach (var (x, y) in CreationOrder())
        {
            int s = SlotShape(x, y);
            if (s == 0 || SubCell(x, y) && KindAt(x, y) != KindShz) continue;   // (nothing CB names, and no event, on a lower floor)
            var k = (RegionAt(x, y), s);
            if (!slots.TryGetValue(k, out var l)) slots[k] = l = new();
            l.Add((x, y));
        }
        // the named rooms: each to one region of its type, spread round the regions in a seeded order
        for (int type = 0; type < 3; type++)
        {
            var regs = _regions.Where(r => r.Type == type && r.Kind != KindShz && !r.IsSub).ToList();
            var order = regs.OrderBy(_ => Rng.Rand(1000)).ToList();
            int turn = 0;
            foreach (var (name, shape, frac) in LayoutVersion >= 10 ? Named[type].Append(Named10[type]) : Named[type])
            {
                var tryRegs = frac < 0 ? new List<ZoneRegion> { regs[0] } : order.Skip(turn).Concat(order.Take(turn)).ToList();
                if (LayoutVersion >= 12 && HallRoomSpecs.IsOffice(name)) tryRegs = tryRegs.Where(g => g.Kind != KindLqz).ToList();   // nobody works in the living quarters (user 2026-12-26)
                else if (frac >= 0 && (name.Contains("offices") || name.Contains("cafeteria"))) tryRegs = tryRegs.OrderBy(g => g.Kind == KindLqz ? 0 : 1).ToList();
                else if (frac >= 0) tryRegs = tryRegs.OrderBy(g => g.Kind == KindLqz ? 1 : 0).ToList();   // the rest: living quarters last
                turn = (turn + 1) % order.Count;
                bool placed = false;
                foreach (var g in tryRegs)
                {
                    if (!slots.TryGetValue((g.Id, shape), out var l) || l.Count == 0) continue;
                    int pos = frac < 0 ? 0 : Math.Min((int)MathF.Floor(frac * l.Count), l.Count - 1);
                    // SetRoom: the next free slot on, wrapping round
                    for (int k = 0; k < l.Count && !placed; k++)
                    {
                        var c = l[(pos + k) % l.Count];
                        if (_map.Names[c.x, c.y] != "" || LayoutVersion >= 21 && AnnexAvoid.Contains(c)) continue;
                        _map.Names[c.x, c.y] = name;
                        placed = true;
                    }
                    if (placed) break;
                }
                if (!placed) NamedUnplaced.Add(name);
            }
        }
        foreach (var ((x, y), n) in _fixedName) _map.Names[x, y] = n;
        WingCbRooms(slots);
        if (LayoutVersion >= 5) { PlaceOffice106(slots); PlaceShzStorage(slots); }
        if (LayoutVersion >= 10) { KeepInReach("008", Room1, 1); KeepInReach("room2sl", Room2, 0); KeepInReach(StorageRoomSpecs.TramControl + "1", Room2, 0); KeepInReach(StorageRoomSpecs.TramControl + "2", Room2, 1); }

        if (LayoutVersion >= 21) PlaceEventRooms(slots);
        NameLowControls();

        // create, cell by cell in CB's order
        foreach (var (x, y) in CreationOrder())
        {
            int reg = RegionAt(x, y);
            int zone = reg >= 0 ? _regions[reg].Type + 1 : 1;
            if (_stubZone.TryGetValue((x, y), out int sz)) zone = sz;
            RoomInstance? r;
            if (_hallAt.TryGetValue((x, y), out var hall)) { r = CreateRoom(hall.Zone + 1, Room1, x * 8, 0, y * 8, HallName); Tag(r, reg); continue; }
            if (_hubAt.TryGetValue((x, y), out var hub)) { r = CreateRoom(hub.hub.Zone + 1, Room1, x * 8, 0, y * 8, TramHubSpecs.TemplateName(hub.hub, hub.q)); if (r != null) r.Angle = 0; Tag(r, reg); continue; }
            if (_annexAt.TryGetValue((x, y), out var am))
            {
                r = CreateRoom(zone, Room1, x * 8, 0, y * 8, _map.Names[x, y]);
                if (r != null && Nb(x, y, 1, 0) + Nb(x, y, -1, 0) + Nb(x, y, 0, 1) + Nb(x, y, 0, -1) == 1) r.Angle = Room1Angle(x, y);
                else if (r != null && (x < 1 || x > W - 2)) r.Angle = am.dx == 1 ? 270 : am.dx == -1 ? 90 : am.dy == 1 ? 180 : 0;
                Tag(r, reg);
                continue;
            }
            if (_t[x, y] == 255)
            {
                r = CreateRoom(zone, Room2, x * 8, 0, y * 8, _map.Names[x, y]);   // angle 0, as CB's (the higher zone north)
                // layout 3: zones side by side, the checkpoint turned so the higher zone's end faces it
                if (r != null && _sideCheckpoint.TryGetValue((x, y), out int sd)) { r.Angle = LayoutVersion >= 7 ? AngleToward(sd, 0) : sd > 0 ? 270 : 90; r.Extra["cpSide"] = sd; }   // (before 7 it stood back to front: each side's sign named the zone you were in)
                // the zone past it is a living quarters: its sign says so (CheckpointRooms)
                if (r != null && KindAt(x + (_sideCheckpoint.TryGetValue((x, y), out int s2) ? s2 : 0), y - (s2 == 0 ? 1 : 0)) == KindLqz) r.Extra["cpHigh"] = KindLqz;
                Tag(r, reg); continue;
            }
            if (_linkRoom.ContainsKey((x, y))) { Tag(CreateLinkRoom(x, y, zone), reg); continue; }
            string name = _map.Names[x, y];
            // layout 12: an ordinary cell may hold one of the alternate rooms, by its region's kind
            if (LayoutVersion >= 12 && name == "" && reg >= 0 && (!_stubZone.ContainsKey((x, y)) || _regions[reg].Kind == KindLqz) && _regions[reg].GateCell != (x, y))
                name = HallRoomSpecs.Pick(ShapeAt(x, y), zone, _regions[reg].Kind, n => Rng.Rand(n));
            switch (ShapeAt(x, y))
            {
                case Room1:
                    r = CreateRoom(zone, Room1, x * 8, 0, y * 8, name);
                    if (r != null) r.Angle = Room1Angle(x, y);
                    break;
                case Room2:
                    r = CreateRoom(zone, Room2, x * 8, 0, y * 8, name);
                    if (r != null) r.Angle = On(x, y, -1, 0) && On(x, y, 1, 0) ? (Rng.Rand(2) == 1 ? 90 : 270) : (Rng.Rand(2) == 1 ? 180 : 0);
                    break;
                case Room2C:
                    r = CreateRoom(zone, Room2C, x * 8, 0, y * 8, name);
                    if (r != null)
                    {
                        if (On(x, y, -1, 0) && On(x, y, 0, 1)) r.Angle = 180;
                        else if (On(x, y, 1, 0) && On(x, y, 0, 1)) r.Angle = 90;
                        else if (On(x, y, -1, 0) && On(x, y, 0, -1)) r.Angle = 270;
                    }
                    break;
                case Room3:
                    r = CreateRoom(zone, Room3, x * 8, 0, y * 8, name);
                    if (r != null)
                    {
                        if (!On(x, y, 0, -1)) r.Angle = 180;
                        else if (!On(x, y, -1, 0)) r.Angle = 90;
                        else if (!On(x, y, 1, 0)) r.Angle = 270;
                    }
                    break;
                case Room4: r = CreateRoom(zone, Room4, x * 8, 0, y * 8, name); break;
                default: r = null; break;
            }
            Tag(r, reg);
            if (r != null && reg >= 0 && _regions[reg].GateCell == (x, y))
            {
                r.Extra["gate"] = _regions[reg].Gate;
                // layout 3: facing its own region whatever else stands near (gates on the side edges too)
                if (HasKinds) { var g = _regions[reg]; r.Angle = y < g.Y0 ? 180 : x < g.X0 ? 90 : x > g.X1 ? 270 : 0; }   // as Room1Angle: its corridor S 180, E 90, W 270
            }
        }
    }

    float Room1Angle(int x, int y) => On(x, y, 0, 1) ? 180 : On(x, y, -1, 0) ? 270 : On(x, y, 1, 0) ? 90 : 0;   // edge-safe

    static void Tag(RoomInstance? r, int reg) { if (r != null) r.Region = reg; }

    /// <summary>Doors between carved cells, as CB's loop (east and south of each room), heavy zones
    /// getting CB's big doors.</summary>
    void MultiDoors()
    {
        for (int gy = 0; gy <= H + 1; gy++) for (int gx = 0; gx <= W + 1; gx++) _t[gx, gy] = Math.Min(_t[gx, gy], 1);
        const float spacing = 8f;
        var byCell = new Dictionary<(int, int), RoomInstance>();
        foreach (var r in _map.Rooms) if (r.Y == 0) byCell.TryAdd((RoundInt(r.X / 8f), RoundInt(r.Z / 8f)), r);
        // (an event room's doors start shut: opening one is what sets it off)
        bool EventCell(int cx, int cy) => LayoutVersion >= 21 && byCell.TryGetValue((cx, cy), out var er) && HallRoomSpecs.IsEvent(er.Template.Name);
        for (int y = H; y >= 0; y--)
            for (int x = W; x >= 0; x--)
            {
                if (_t[x, y] <= 0 || !byCell.TryGetValue((x, y), out var r)) continue;
                r.Angle = WrapAngle(r.Angle);
                int big = RegionTypeAt(x, y) == 1 ? 2 : 0;
                int a = (int)r.Angle;
                bool east = r.Template.Shape switch
                {
                    Formats.RoomShape.Room1 => a == 90,
                    Formats.RoomShape.Room2 => a == 90 || a == 270,
                    Formats.RoomShape.Room2C => a == 0 || a == 90,
                    Formats.RoomShape.Room3 => a == 0 || a == 180 || a == 90,
                    _ => true,
                };
                bool isAnnex = AnnexCell(x, y) || HubCell(x, y);
                if (east && _t[x + 1, y] > 0 && !isAnnex && !AnnexCell(x + 1, y) && !HubCell(x + 1, y))
                {
                    int open = Math.Max(Rng.Rand(-3, 1), 0);
                    r.AdjDoor[0] = CreateDoor(r.Zone, x * spacing + spacing / 2f, 0, y * spacing, 90, r, open != 0 && !EventCell(x, y) && !EventCell(x + 1, y), big);
                }
                bool south = r.Template.Shape switch
                {
                    Formats.RoomShape.Room1 => a == 180,
                    Formats.RoomShape.Room2 => a == 0 || a == 180,
                    Formats.RoomShape.Room2C => a == 180 || a == 90,
                    Formats.RoomShape.Room3 => a == 180 || a == 90 || a == 270,
                    _ => true,
                };
                if (south && _t[x, y + 1] > 0 && !isAnnex && !AnnexCell(x, y + 1) && !HubCell(x, y + 1))
                {
                    int open = Math.Max(Rng.Rand(-3, 1), 0);
                    r.AdjDoor[3] = CreateDoor(r.Zone, x * spacing, 0, y * spacing + spacing / 2f, 0, r, open != 0 && !EventCell(x, y) && !EventCell(x, y + 1), big);
                }
            }
    }

    // ---------------------------------------------------------------- checks

    /// <summary>Layout problems for --multizone-mapcheck: regions or gates the start can't reach, CB named
    /// rooms missing or doubled.</summary>
    /// <summary>Layout 3: SHZ SCPs that found no room in a Super Heavy Zone and stand in heavy containment instead.</summary>
    public readonly List<string> ShzSpill = new();
    public List<string> MultiProblems()
    {
        var list = new List<string>();
        var start = _map.Rooms.FirstOrDefault(r => r.Template.Name == "start");
        if (start == null) { list.Add("no start room"); return list; }
        var seen = new HashSet<RoomInstance> { start };
        var q = new Queue<RoomInstance>(); q.Enqueue(start);
        while (q.Count > 0)
        {
            var r = q.Dequeue();
            foreach (var o in r.Adjacent)
                if (o != null && seen.Add(o)) q.Enqueue(o);
            if (r.Far is { } far && seen.Add(far)) q.Enqueue(far);
        }
        SubProblems(list, seen);
        foreach (var g in _regions)
            if (!_map.Rooms.Any(r => r.Region == g.Id && seen.Contains(r))) list.Add($"{g.Label} unreachable");
        foreach (var g in _regions.Where(g => g.Gate != ""))
            if (!_map.Rooms.Any(r => r.Region == g.Id && r.Extra.ContainsKey("gate") && seen.Contains(r))) list.Add($"Gate {g.Gate} unreachable");
        var unreached = _map.Rooms.Count(r => r.Y == 0 && r.Region >= 0 && !seen.Contains(r) && !IsAnnex(r.Template) && r.Template.Name != HallName);
        if (unreached > 0) list.Add($"{unreached} rooms cut off");
        foreach (var n in NamedUnplaced) list.Add($"{n} not placed");
        if (LayoutVersion >= 21) foreach (var s in HallRoomSpecs.EventsPlaced) if (_map.Rooms.Count(r => r.Template.Name == s.Name && seen.Contains(r) && r.Zone == s.Zone) is var k && k != 1) list.Add($"{s.Name} x{k}");
        if (LayoutVersion >= 21) foreach (var r in _map.Rooms.Where(r => HallRoomSpecs.IsEvent(r.Template.Name)))
            if (!_map.Rooms.Any(o => o.Template.Name.StartsWith("annex_") && MathF.Abs(o.X - r.X) + MathF.Abs(o.Z - r.Z) < 8.2f) && _map.Doors.Count(d => MathF.Abs(d.Y - r.Y) < 1 && MathF.Abs(MathF.Abs(d.X - r.X) + MathF.Abs(d.Z - r.Z) - 4) < 0.2f && !d.Open) is var ds && ds != 2) list.Add($"{r.Template.Name} has {ds} shut doors");
        if (LayoutVersion >= 12)
            foreach (var r in _map.Rooms.Where(r => HallRoomSpecs.IsOffice(r.Template.Name) && r.Region >= 0 && _regions[r.Region].Kind == KindLqz)) list.Add($"office {r.Template.Name} in {_regions[r.Region].Label}");
        foreach (var n in LockedOut()) list.Add($"{n} cut off in {(_map.Rooms.Find(r => r.Template.Name == n) is { Region: >= 0 } lk0 ? _regions[lk0.Region].Label : "?")}");
        if (HasKinds)
        {
            // layout 3: a SHZ is joined to heavy containment only (through its Level 4 links), and holds only SHZ SCPs;
            // a living quarter holds only Safe office-type ones
            if (ShzLeaks() is > 0 and var lk) list.Add($"SHZ leaks {lk}");
            if (OfficeUnplaced != null) list.Add($"106 office: {OfficeUnplaced}");
            list.AddRange(LinkProblems);
            if (LinkRooms != _linkRoom.Count) list.Add($"{_linkRoom.Count - LinkRooms} link checkpoints missing");
            if (_shzGate.Count > 0 && ShzDoors == 0) list.Add("SHZ doors unlocked");
            if (ShzBadChambers > 0) list.Add($"SHZ chambers without two doors: {ShzBadChambers}");
            foreach (var spec in AnnexSpecs)
            {
                if (!AnnexRegionOf.TryGetValue(spec.Number, out int rg) || rg < 0 || rg >= _regions.Count) continue;
                int k = _regions[rg].Kind;
                if (k == KindShz && !IsShzSpec(spec)) list.Add($"{spec.Number} in SHZ");
                if (k == KindLqz && !IsLqzSpec(spec)) list.Add($"{spec.Number} in LQZ");
                if (IsShzSpec(spec) && k != KindShz) ShzSpill.Add(spec.Number);
            }
        }
        foreach (var grp in _map.Rooms.Where(r => r.Template.Commonness == 0 && !IsAnnex(r.Template) && !SubLevelSpecs.Is(r.Template.Name) && r.Template.Name is not ("checkpoint1" or "checkpoint2" or Checkpoints.Shz or Checkpoints.Lqz or "gateaentrance" or HallName) && !TramHubSpecs.Is(r.Template.Name) && !StorageRoomSpecs.IsShz(r.Template.Name)).GroupBy(r => r.Template.Name))
            if (grp.Count() > 1) list.Add($"{grp.Key} x{grp.Count()}");
        return list;
    }
}
