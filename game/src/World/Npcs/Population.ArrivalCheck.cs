using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.World.Npcs;

/// <summary>
/// --arrivalcheck (headless): every spot a new arrival may turn up at (Population.TopUp.cs), room kind by room kind, with how
/// many of them lie in an SCP module or can't be walked out of with each faction's card; then everyone alive, where they
/// stand and how far they can get. User 2026-12-30: "a lot of respawned npcs are getting stuck inside scp containment chambers".
/// </summary>
public static partial class Population
{
    static int RoomsFrom(NavIndex x, int wp, int key)
    {
        var r = ReachFor(x, key);
        return StartComps(x, r, wp, key).SelectMany(c => r.Areas[c]).SelectMany(a => x.AreaWaypoints[a]).Select(i => x.W[i].Room).Where(q => q != null).Distinct().Count();
    }

    public static void ArrivalCheck()
    {
        var x = NavOf(_graph); if (x == null) return;
        var start = _f.FindRoom("start") ?? _f.Layout.Rooms[0];
        bool Module(Vector3 p) => ScpcbD.Annex.Annex.Current?.Modules.Any(m => m.Root != null && m.InsideLocal(m.L(p), 0.3f)) == true;
        var memo = new Dictionary<(int, int), int>();
        int From(int wp, int key) { var k = (x.Area[wp], key); return memo.TryGetValue(k, out int n) ? n : memo[k] = RoomsFrom(x, wp, key); }
        var rooms = ArrivalRooms(start);
        int all = 0, mod = 0, d = 0, s = 0, g = 0;
        foreach (var kind in rooms.GroupBy(r => r.room.Template.Name).OrderBy(k => k.Key))
        {
            var at = kind.SelectMany(r => r.at).ToList();
            int m = at.Count(w => Module(w.G3)), c0 = at.Count(w => From(w.Id, 0) < 6), c2 = at.Count(w => From(w.Id, 2) < 6), c3 = at.Count(w => From(w.Id, 3) < 6);
            all += at.Count; mod += m; d += c0; s += c2; g += c3;
            if (m + c0 + c2 + c3 > 0) GD.Print($"arrivalcheck: {kind.Key} x{kind.Count()}: {at.Count} spots, {m} in an SCP module, shut in: {c0} Class-D, {c2} scientist, {c3} guard");
        }
        foreach (var role in new[] { HumanRole.ClassD, HumanRole.Scientist, HumanRole.Guard })
            GD.Print($"arrivalcheck: in use for {role}: {rooms.Sum(q => q.at.Count(w => CanLeave(w, StartKey(role, q.room.Zone == start.Zone))))} of {all} spots, in {rooms.Count(q => q.at.Any(w => CanLeave(w, StartKey(role, q.room.Zone == start.Zone))))} rooms");
        GD.Print($"arrivalcheck: {rooms.Count} rooms, {all} spots, {mod} in an SCP module, shut in: {d} Class-D, {s} scientist, {g} guard");
        // the pockets: what is in each, and the doors that shut it in, for a Level 5 card too (still shut then: locked, coded, narrow or never linked)
        foreach (int key in new[] { 0, 5 })
        {
            var r = ReachFor(x, key);
            var spots = rooms.SelectMany(q => q.at).Where(w => From(w.Id, key) < 6).GroupBy(w => r.Comp[x.Area[w.Id]]).OrderByDescending(q => q.Count()).ToList();
            GD.Print($"arrivalcheck: key {key}: {spots.Count} pockets, {spots.Sum(q => q.Count())} spots; regions by rooms: " + string.Join(" ", Enumerable.Range(0, r.Areas.Length).Select(c => r.Areas[c].SelectMany(a => x.AreaWaypoints[a]).Select(i => x.W[i].Room).Distinct().Count()).OrderByDescending(n => n).Take(25)));
            foreach (var q in spots.Take(45))
                GD.Print($"arrivalcheck: pocket key{key} {q.Count()} spots in {string.Join(",", q.Select(w => w.Room!.Template.Name).Distinct().Take(5))} e.g. {q.First().G3.ToString("0.0")} off centre {(q.First().G3 - new Vector3(q.First().Room!.X * K, q.First().Room!.Y * K, -q.First().Room!.Z * K)).ToString("0.0")} | holds {string.Join(",", r.Areas[q.Key].SelectMany(a => x.AreaWaypoints[a]).Select(i => x.W[i].Room?.Template.Name).Distinct().Take(8))} | shut by {string.Join(" ", r.Edge[q.Key].Select(e => e.door).Distinct().Take(6).Select(d => $"{d.Room?.Template.Name}/k{d.KeyCard}{(_f.DoorFor(d)?.Locked == true ? "L" : "")}{(d.Code != "" ? "C" : "")}{(d.Kind == 3 ? "E" : "")}{(_narrow.Contains(d) ? "N" : "")}"))}");
        }
        foreach (var h in NpcHuman.All.Where(h => Counts(h, h.Role) && h.Role != HumanRole.None))
        {
            int a = NearestWp(x, h.GlobalPosition, 8), b = NearestWp(x, new Vector3(h.HomeX, h.HomeY, h.HomeZ), 8);
            string Of(int w) => w < 0 ? "off the network" : $"{x.W[w].Room?.Template.Name}{(Module(x.W[w].G3) ? " [module]" : "")}{(x.W[w].Room is { } r && IsScpRoom(r) ? " [chamber]" : "")} {From(w, h.DoorLevel)} rooms";
            GD.Print($"arrivalcheck: who {h.Name} {h.Role} key{h.DoorLevel} {h.GoalName} at {h.GlobalPosition.ToString("0")} {Of(a)} | came in at {Of(b)}, {h.GlobalPosition.DistanceTo(new Vector3(h.HomeX, h.HomeY, h.HomeZ)):0} m");
        }
    }
}
