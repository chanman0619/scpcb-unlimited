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
        [Wing.Biological] = "003 006 009 015 016 020 021 027 038 040 046 047 059 065 074 081 088 107 113 124 129 135 143 149 150 156 164 171",
        [Wing.Dangerous] = "034 039 044 053 057 058 060 063 068 070 072 075 076 082 096 097 098 101 118 121 127 128 137 153 154 157 160 165 169",
        [Wing.Cognitive] = "010 013 023 025 028 031 033 041 043 048 051 055 061 067 077 078 087 091 092 099 104 122 125 136 139 140 141 142 146 151 152 162 174",
        [Wing.Anomalous] = "004 005 018 022 024 026 037 052 062 064 084 090 093 094 095 109 115 117 119 120 123 132 133 144 145 147 155 159 167 170 175 176",
        [Wing.Sentient] = "002 007 011 014 017 019 030 032 042 054 056 069 073 080 085 086 103 105 111 114 116 126 131 134 138 158 163 168 172 177",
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
    static readonly HashSet<string> Out = new("017 019 023 027 053 054 058 059 070 075 088 098 114 121 125 128 129 137 140 149 150 153 157 160 165".Split(' '));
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
            var regs = _regions.Where(r => r.Type == type && r.Kind == kind).ToList();
            int n = regs.Count; if (n == 0) continue;
            var need = new float[Wings.Count];
            foreach (var s in AnnexSpecs) if (WingGroup(s) == (type, kind) && Wings.Of(s.Number) is var w and not Wing.None) need[(int)w]++;
            for (int w = 0; w < need.Length; w++) need[w] = MathF.Max(need[w], 1);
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
            for (int i = 0; i < n; i++)
            {
                var g = regs[i];
                var mine = Enumerable.Range(0, Wings.Count).Where(w => pick[w] == i).OrderBy(_ => rng.Next()).ToList();
                float sum = mine.Sum(w => need[w]); int x = g.X0;
                for (int k = 0; k < mine.Count; k++)
                {
                    int left = mine.Count - k - 1;   // each part four columns wide at least
                    int w = left == 0 ? g.X1 - x + 1 : Math.Clamp((int)MathF.Round(g.W * need[mine[k]] / sum), 4, g.X1 - x + 1 - left * 4);
                    g.Wings.Add(new WingPart((Wing)mine[k], x, x + w - 1)); x += w;
                }
            }
        }
    }

    /// <summary>Whether a corridor cell is in this SCP's wing.</summary>
    bool InWing(AnnexSpec s, int x, int y) => RegionAt(x, y) is var r and >= 0 && (_regions[r].Type, _regions[r].Kind) == WingGroup(s) && _regions[r].WingAt(x) == Wings.Of(s.Number);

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
            if (to.Count == 0) continue;
            var t2 = to[Rng.Rand(0, to.Count - 1)];
            (_map.Names[t2.x, t2.y], _map.Names[at.c.x, at.c.y]) = (name, _map.Names[t2.x, t2.y]);
        }
    }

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
