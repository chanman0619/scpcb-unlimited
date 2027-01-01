using System;
using System.Collections.Generic;
using System.Linq;

namespace ScpcbD.Sim.Map;

/// <summary>What a part of a containment zone is for (user 2026-12-27): SCPs of one kind of hazard kept together.</summary>
public enum Wing { None = -1, Biological, Dangerous, Cognitive, Anomalous, Sentient }

public static class Wings
{
    public const int Count = 5;
    /// <summary>The SCPs of each, by the hazard sign on their door plates (tools/annex_assets/labels.py): biohazard; violent and
    /// explosive; cognitohazard, memetic and antimemetic; spacetime; sentient. A new SCP has to be added here as well.</summary>
    static readonly Dictionary<Wing, string> Lists = new()
    {
        [Wing.Biological] = "003 006 009 015 016 020 021 027 038 040 046 047 059 065 074 081 088 107 113 124 129 135 143 149 150 156 164 171 189 193 198 199 200",
        [Wing.Dangerous] = "034 039 044 053 057 058 060 063 068 070 072 075 076 082 096 097 098 101 118 121 127 128 137 153 154 157 160 165 169 183 195",
        [Wing.Cognitive] = "010 013 023 025 028 031 033 041 043 048 051 055 061 067 077 078 087 091 092 099 104 122 125 136 139 140 141 142 146 151 152 162 174 178 180 186",
        [Wing.Anomalous] = "004 005 018 022 024 026 037 052 062 064 084 090 093 094 095 109 115 117 119 120 123 132 133 144 145 147 155 159 167 170 175 176 184 185 188 190 192 194",
        [Wing.Sentient] = "002 007 011 014 017 019 030 032 042 054 056 069 073 080 085 086 103 105 111 114 116 126 131 134 138 158 163 168 172 177 179 181 182 187 191 196 197",
    };
    static readonly Dictionary<string, Wing> _of = Lists.SelectMany(kv => kv.Value.Split(' ').Select(n => (n, kv.Key))).ToDictionary(t => t.n, t => t.Key);
    public static Wing Of(string number) => _of.GetValueOrDefault(number, Wing.None);

    /// <summary>CB's own SCP rooms (light and heavy containment; the start room, 173's, stays where it is).</summary>
    public static readonly Dictionary<string, Wing> CbRooms = new()
    {
        ["room012"] = Wing.Cognitive, ["room205"] = Wing.Cognitive, ["room1123"] = Wing.Cognitive, ["room1162"] = Wing.Anomalous, ["914"] = Wing.Anomalous,
        ["roompj"] = Wing.Dangerous, ["room2storage"] = Wing.Anomalous, ["room3storage"] = Wing.Dangerous, ["room2scps"] = Wing.Biological, ["room2scps2"] = Wing.Anomalous,
        ["008"] = Wing.Biological, ["room049"] = Wing.Biological, ["room035"] = Wing.Cognitive, ["room106"] = Wing.Dangerous, ["room513"] = Wing.Cognitive,
        ["coffin"] = Wing.Cognitive, ["room966"] = Wing.Dangerous, ["testroom"] = Wing.Dangerous, ["room079"] = Wing.Sentient, ["room2servers"] = Wing.Dangerous,
    };

    /// <summary>SCPs that can get out of their chambers (counted by the map check only: any number may stand, and be out, together: user 2026-12-27).</summary>
    static readonly HashSet<string> Out = new("017 019 023 027 053 054 058 059 070 075 088 098 114 121 125 128 129 137 140 149 150 153 157 160 165 183".Split(' '));
    public static bool GetsOut(string number) => Out.Contains(number);

    public static string Short(Wing w) => w switch { Wing.Biological => "BIO", Wing.Dangerous => "DANGER", Wing.Cognitive => "COG", Wing.Anomalous => "ANOM", Wing.Sentient => "SENT", _ => "" };
    public static string Title(Wing w) => w == Wing.None ? "" : w.ToString().ToUpperInvariant();
}

/// <summary>One wing's part of a region: the columns X0..X1, the region's whole height.</summary>
public sealed record WingPart(Wing Wing, int X0, int X1);

public sealed partial class MapGenerator
{
    /// <summary>Layout 15 (user 2026-12-27): light, heavy and super heavy containment are laid out in wings. Every zone type has
    /// all five; a region holds one, or two or three side by side when there are fewer regions than wings.</summary>
    bool HasWings => LayoutVersion >= 15 && MultiZone && HasKinds;

    static (int type, int kind) WingGroup(AnnexSpec s) => IsShzSpec(s) ? (1, KindShz) : (s.Zone, KindNormal);
    bool Winged(AnnexSpec s) => HasWings && Wings.Of(s.Number) != Wing.None && WingGroup(s).type < 2;

    void AssignWings(string seed)
    {
        if (!HasWings) return;
        var rng = new Random(BlitzRandom.SeedFromString(seed) ^ 0x3A17C9);   // (its own dice: the rest of the map rolls as it would)
        foreach (var (type, kind) in new[] { (0, KindNormal), (1, KindNormal), (1, KindShz) })
        {
            var regs = _regions.Where(r => r.Type == type && r.Kind == kind && !r.IsSub).ToList();
            int n = regs.Count; if (n == 0) continue;
            var need = new float[Wings.Count];
            foreach (var s in AnnexSpecs) if (WingGroup(s) == (type, kind) && Wings.Of(s.Number) is var w and not Wing.None) need[(int)w]++;
            for (int w = 0; w < need.Length; w++) need[w] = MathF.Max(need[w], 1);
            if (n > Wings.Count) { ShareWings(regs, need, rng); continue; }
            // every way of sharing the wings out, three to a region at most: one of the evenest
            var ways = new List<(int[] at, float worst)>();
            int total = 1; for (int w = 0; w < Wings.Count; w++) total *= n;
            for (int code = 0; code < total; code++)
            {
                var at = new int[Wings.Count]; var load = new float[n]; var cnt = new int[n];
                for (int w = 0, c = code; w < Wings.Count; w++, c /= n) { at[w] = c % n; load[at[w]] += need[w]; cnt[at[w]]++; }
                if (cnt.Any(c => c > 3) || (n <= Wings.Count && cnt.Any(c => c == 0))) continue;
                ways.Add((at, load.Max()));
            }
            if (ways.Count == 0) continue;
            float best = ways.Min(q => q.worst);
            var good = ways.Where(q => q.worst <= best * 1.1f).ToList();
            var pick = good[rng.Next(good.Count)].at;
            for (int i = 0; i < n; i++) SetParts(regs[i], Enumerable.Range(0, Wings.Count).Where(w => pick[w] == i).OrderBy(_ => rng.Next()).ToList(), need);
        }
    }

    static void SetParts(ZoneRegion g, List<int> mine, float[] need)
    {
        float sum = mine.Sum(w => need[w]); int x = g.X0;
        for (int k = 0; k < mine.Count; k++)
        {
            int left = mine.Count - k - 1;   // each part four columns wide at least
            int w = left == 0 ? g.X1 - x + 1 : Math.Clamp((int)MathF.Round(g.W * need[mine[k]] / sum), 4, g.X1 - x + 1 - left * 4);
            g.Wings.Add(new WingPart((Wing)mine[k], x, x + w - 1)); x += w;
        }
    }

    /// <summary>Layout 19: more regions than wings. A wing may take two regions, side by side (its SCPs shared between them), and a
    /// region hold two wings: the evenest of many tries, the simpler the better.</summary>
    static void ShareWings(List<ZoneRegion> regs, float[] need, Random rng)
    {
        int n = regs.Count;
        bool Beside(ZoneRegion a, ZoneRegion b) => (a.X0 == b.X0 && Math.Abs(a.Y0 - b.Y0) == V3H + 1) || (a.Y0 == b.Y0 && Math.Abs(a.X0 - b.X0) == V3W + 1);
        List<int>[]? best = null; float bestScore = float.MaxValue;
        for (int t = 0; t < 20000; t++)
        {
            var at = new List<int>[n]; var of = new int[Wings.Count]; var one = new int[Wings.Count]; bool ok = true; int parts = 0;
            for (int i = 0; i < n; i++)
            {
                at[i] = new List<int> { rng.Next(Wings.Count) };
                if (rng.Next(3) == 0) { int o = rng.Next(Wings.Count); if (o != at[i][0]) at[i].Add(o); }
                foreach (int w in at[i])
                {
                    if (of[w] == 1 && !Beside(regs[one[w]], regs[i])) ok = false;
                    of[w]++; one[w] = i; parts++;
                }
            }
            if (!ok || of.Any(c => c is 0 or > 2)) continue;
            float score = at.Max(p => p.Sum(w => need[w] / of[w])) + parts * 0.5f;
            if (score < bestScore) { bestScore = score; best = at; }
        }
        // (heavy's regions aren't all neighbours; should no try do: a wing each, the largest again in what's left)
        best ??= Enumerable.Range(0, n).Select(i => new List<int> { i < Wings.Count ? i : Enumerable.Range(0, Wings.Count).OrderByDescending(w => need[w]).ElementAt((i - Wings.Count) % Wings.Count) }).ToArray();
        for (int i = 0; i < n; i++) SetParts(regs[i], best[i], need);
    }

    /// <summary>Whether a corridor cell is in this SCP's wing.</summary>
    bool InWing(AnnexSpec s, int x, int y) => RegionAt(x, y) is var r and >= 0 && (_regions[r].Type, _regions[r].Kind) == WingGroup(s) && _regions[r].WingAt(x) == Wings.Of(s.Number);

    /// <summary>Layout 18: a cell of its wing kept for each of CB's SCP rooms before the chambers take the corridors (SCP-914 stood in the
    /// Biological wing: its own had no dead end left; user 2026-12-28).</summary>
    readonly Dictionary<string, (int x, int y)> _cbCell = new();
    void ReserveCbRooms(Random rng, HashSet<(int, int)> used, int[] r1, int[] r2, int[] r2c, int[] r3, int[] r4)
    {
        _cbCell.Clear();
        if (LayoutVersion < 18 || !HasWings) return;
        bool Mine(int x, int y, int type, Wing w) => x >= 1 && y >= 1 && x <= W - 2 && y <= H - 1 && RegionAt(x, y) is var g and >= 0 && _regions[g].Type == type && !_regions[g].IsSub && _regions[g].Kind == KindNormal && _regions[g].WingAt(x) == w;
        for (int type = 0; type < 2; type++)
            foreach (var (name, shape, _) in Named[type])
            {
                if (name == "room106" || !Wings.CbRooms.TryGetValue(name, out var wing)) continue;   // (SCP-106's goes where its office fits)
                var cells = new List<(int x, int y)>(); var grow = new List<(int x, int y, int nx, int ny)>();
                for (int y = 1; y <= H - 1; y++)
                    for (int x = 1; x <= W - 2; x++)
                    {
                        if (!Mine(x, y, type, wing) || used.Contains((x, y))) continue;
                        if (_t[x, y] > 0) { if (SlotShape(x, y) == shape && !_linkRoom.ContainsKey((x, y)) && !_shzGate.Contains((x, y))) cells.Add((x, y)); continue; }
                        if (shape != Room1 || Dirs4.Sum(d => M1(x + d.Item1, y + d.Item2)) != 1) continue;
                        var (dx, dy) = Dirs4.First(d => M1(x + d.Item1, y + d.Item2) == 1); int nx = x + dx, ny = y + dy;
                        if (Mine(nx, ny, type, wing) && !used.Contains((nx, ny)) && SlotShape(nx, ny) is Room2 or Room3 && !_linkRoom.ContainsKey((nx, ny)) && !_shzGate.Contains((nx, ny))) grow.Add((x, y, nx, ny));
                    }
                if (cells.Count == 0 && grow.Count > 0)
                {
                    var g = grow[rng.Next(grow.Count)];
                    if (_t[g.nx, g.ny] == 2) { r2[type]--; r3[type]++; } else { r3[type]--; r4[type]++; }
                    _t[g.nx, g.ny]++; _t[g.x, g.y] = 1; _reg[g.x, g.y] = RegionAt(g.nx, g.ny); r1[type]++;
                    cells.Add((g.x, g.y));
                }
                if (cells.Count == 0) continue;
                var c = cells[rng.Next(cells.Count)]; _cbCell[name] = c; used.Add(c);
            }
    }

    /// <summary>CB's own SCP rooms trade places with a same-shaped cell of their wing, where it has a free one.</summary>
    void WingCbRooms(Dictionary<(int reg, int shape), List<(int x, int y)>> slots)
    {
        if (!HasWings) return;
        foreach (var (name, wing) in Wings.CbRooms.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var at = slots.SelectMany(k => k.Value.Select(c => (c, k.Key))).FirstOrDefault(t => _map.Names[t.c.x, t.c.y] == name);
            if (at.Key.shape == 0) continue;
            int type = _regions[at.Key.reg].Type;
            bool Right((int x, int y) c, int reg) => _regions[reg].Type == type && _regions[reg].Kind == KindNormal && _regions[reg].WingAt(c.x) == wing;
            if (Right(at.c, at.Key.reg)) continue;
            var to = slots.Where(k => k.Key.shape == at.Key.shape).SelectMany(k => k.Value.Where(c => Right(c, k.Key.reg))).Where(c => !_fixedName.ContainsKey(c)).ToList();
            // an ordinary cell, or failing that one of CB's rooms with no SCP in it
            var free = to.Where(c => _map.Names[c.x, c.y] == "").ToList();
            to = free.Count > 0 ? free : to.Where(c => _map.Names[c.x, c.y] is var o && !Wings.CbRooms.ContainsKey(o) && o is not ("room2closets" or "lockroom" or "room2sl") && !StorageRoomSpecs.IsTramControl(o)).ToList();
            if (to.Count == 0 && !_cbCell.ContainsKey(name)) continue;
            var t2 = _cbCell.TryGetValue(name, out var kept) && (to.Contains(kept) || slots.TryGetValue((RegionAt(kept.x, kept.y), at.Key.shape), out var ks) && ks.Contains(kept) && !Wings.CbRooms.ContainsKey(_map.Names[kept.x, kept.y])) ? kept : to.Count == 0 ? default : to[Rng.Rand(0, to.Count - 1)];
            if (t2 == default) continue;
            (_map.Names[t2.x, t2.y], _map.Names[at.c.x, at.c.y]) = (name, _map.Names[t2.x, t2.y]);
        }
    }

    /// <summary>Layout 18: the overlap passes swap rooms without a look at the wings. One of CB's SCP rooms left outside its own trades
    /// places with a same-shaped room there, where neither then runs into anything.</summary>
    void BringHome()
    {
        if (LayoutVersion < 18 || !HasWings) return;
        // CB's own overlap pass trades rooms' places and leaves each with the other's region
        foreach (var r in _map.Rooms) if (r.Y == 0 && !IsAnnex(r.Template) && RegionAt(r.GridX, r.GridY) is var at and >= 0) r.Region = at;
        var reach = FacilityLayout.ReachBelow(_regions, 1);
        bool Home(RoomInstance r, Wing w) => r.Region >= 0 && r.Region < _regions.Count && !_regions[r.Region].IsSub && _regions[r.Region].Kind == KindNormal && _regions[r.Region].WingAt(r.GridX) == w;
        for (int round = 0; round < 2; round++)
        foreach (var (name, wing) in Wings.CbRooms.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var r = _map.Rooms.FirstOrDefault(q => q.Y == 0 && q.Template.Name == name);
            if (r == null || !Movable(r) || Home(r, wing)) continue;
            int before = AnnexProblemCount();
            // (a room that is itself in its own wing stays there; SCP-008's must be reachable without passing the lockdown it ends)
            foreach (var o in _map.Rooms.Where(q => q != r && Movable(q) && q.Template.Shape == r.Template.Shape && q.Zone == r.Zone && Home(q, wing) && (name != "008" || reach.Contains(q.Region))
                         && !_stubZone.ContainsKey((q.GridX, q.GridY)) && q.Template.Name is not ("room2closets" or "lockroom" or "room2sl" or "008") && !(Wings.CbRooms.TryGetValue(q.Template.Name, out var qw) && Home(q, qw)))
                         .OrderBy(q => _cbCell.TryGetValue(name, out var k) && k == (q.GridX, q.GridY) ? 0 : q.Template.Commonness > 0 ? 1 : 2).ThenBy(q => MathF.Abs(q.X - r.X) + MathF.Abs(q.Z - r.Z)).Take(40).ToList())
            {
                bool Fits(RoomInstance a)
                {
                    if (Clash(a) < MinSharedM2) return true;
                    if (a.Template.Shape != Formats.RoomShape.Room2) return false;
                    a.Angle = WrapAngle(a.Angle + 180); CalculateRoomExtents(a); return Clash(a) < MinSharedM2;
                }
                float ra = r.Angle, oa = o.Angle;
                Swap(r, o);
                if (Fits(r) && Fits(o) && AnnexProblemCount() <= before) { RoomsSwapped++; break; }
                Swap(r, o); r.Angle = ra; o.Angle = oa; CalculateRoomExtents(r); CalculateRoomExtents(o);
            }
        }
    }

    /// <summary>For the map check: light containment's SCPs that stand in another zone.</summary>
    public string LightOut() => string.Join(" ", _annexAt.Where(k => (AnnexSpecs.Find(q => q.Number == k.Value.spec.Number) ?? k.Value.spec) is var sp && sp.Zone == 0 && !IsShzSpec(sp) && RegionTypeAt(k.Key.Item1, k.Key.Item2) > 0).Select(k => k.Value.spec.Number));

    /// <summary>For the map check: how thick the SCPs stand - by zone type: the average and most in a region, and how many cells to the next one's.</summary>
    public string Crowd()
    {
        var o = new List<string>();
        for (int t = 0; t < 3; t++)
        {
            var regs = _regions.Where(r => r.Type == t).ToList(); if (regs.Count == 0) continue;
            var n = regs.Select(r => _annexAt.Keys.Count(k => (RegionAt(k.Item1, k.Item2) is var a and >= 0 ? a : AnnexRegionOf.GetValueOrDefault(_annexAt[k].spec.Number, -1)) == r.Id)).ToList();
            var near = _annexAt.Keys.Where(k => RegionTypeAt(k.Item1, k.Item2) == t).Select(k => _annexAt.Keys.Where(q => q != k).Min(q => MathF.Sqrt((q.Item1 - k.Item1) * (q.Item1 - k.Item1) + (q.Item2 - k.Item2) * (q.Item2 - k.Item2)))).ToList();
            o.Add(FormattableString.Invariant($"{ZoneName(t)} {regs.Count} areas avg {n.Average():0.0} most {n.Max()} next {(near.Count > 0 ? near.Average() : 0):0.00} touching {near.Count(d => d < 1.5f)}"));
        }
        return string.Join(" | ", o);
    }

    /// <summary>For the map check: CB's SCP rooms that aren't in their wing.</summary>
    public string CbStrays() => string.Join(" ", _map.Rooms.Where(r => r.Y == 0 && Wings.CbRooms.TryGetValue(r.Template.Name, out var w) && RegionAt(r.GridX, r.GridY) is var g and >= 0 && _regions[g].WingAt(r.GridX) != w).Select(r => r.Template.Name));

    /// <summary>For the map check: of each zone's SCPs, how many stand in it, and where the rest went.</summary>
    public string Homes() => string.Join(" ", _annexAt.Select(k => (home: (AnnexSpecs.Find(q => q.Number == k.Value.spec.Number) ?? k.Value.spec).Zone, at: RegionTypeAt(k.Key.Item1, k.Key.Item2) is var t and >= 0 ? t : AnnexRegionOf.TryGetValue(k.Value.spec.Number, out int rg) && rg >= 0 ? _regions[rg].Type : -1))
        .GroupBy(t => t).OrderBy(g => g.Key.home).ThenBy(g => g.Key.at).Select(g => $"{g.Key.home}>{g.Key.at}:{g.Count()}"));

    /// <summary>For the map check: how many SCPs of each wing stand in it, of how many; and how many that get out are in the
    /// fullest part.</summary>
    public (int[] inside, int[] of, int cbIn, int cbOf, int mostOut) WingCount()
    {
        var a = new int[Wings.Count]; var b = new int[Wings.Count]; int ci = 0, co = 0; var outs = new Dictionary<(int, Wing), int>();
        if (!HasWings) return (a, b, 0, 0, 0);
        foreach (var (c, m) in _annexAt)
        {
            int reg = RegionAt(c.Item1, c.Item2); if (reg < 0) reg = AnnexRegionOf.GetValueOrDefault(m.spec.Number, -1);
            if (reg < 0) continue;
            var here = _regions[reg].WingAt(c.Item1);
            if (Wings.GetsOut(m.spec.Number)) outs[(reg, here)] = outs.GetValueOrDefault((reg, here)) + 1;
            var s = AnnexSpecs.Find(q => q.Number == m.spec.Number) ?? m.spec;
            if (!Winged(s)) continue;
            int w = (int)Wings.Of(s.Number); b[w]++; if ((int)here == w) a[w]++;
        }
        foreach (var r in _map.Rooms) if (Wings.CbRooms.TryGetValue(r.Template.Name, out var w) && r.Y == 0 && RegionAt(r.GridX, r.GridY) is var g and >= 0) { co++; if (_regions[g].WingAt(r.GridX) == w) ci++; }
        return (a, b, ci, co, outs.Count == 0 ? 0 : outs.Where(k => k.Key.Item2 != Wing.None).Select(k => k.Value).DefaultIfEmpty(0).Max());
    }
}
