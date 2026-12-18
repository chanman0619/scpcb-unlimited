using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Sim.Map;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// --navreach: can NPCs get into every SCP room (user 2026-12-15: "make sure npcs can path inside every scp and
/// new scp room")? Three passes, printed as "navreach:" lines:
/// 1. the waypoint network with every door passable: rooms whose points are cut off from the main network;
/// 2. the real planner (a Level 5 card, doors as NPCs see them) from the start room to each SCP room's middle;
/// 3. annex modules: each floor point's way out (the module's exit path) swept with a body, legs that hit a wall.
/// </summary>
public static partial class Population
{
    static bool IsScpRoomCheck(RoomInstance r)
    {
        string n = r.Template.Name;
        if (MapGenerator.IsAnnex(r.Template)) return n != MapGenerator.HallName && !TramHubSpecs.Is(n);
        return n.Any(char.IsDigit) && !n.StartsWith("room2") && !n.StartsWith("room3") && !n.StartsWith("room4") && !n.StartsWith("checkpoint")
            || n is "room2scps" or "room2scps2" or "room2closets" or "room2sl" or "room2servers" or "room2tesla" or "room2ccont" or "room2storage";
    }

    static int GridUsed;
    public static void NavReach(Facility f, NpcHuman probe, PhysicsDirectSpaceState3D space)
    {
        var x = Nav(probe);
        if (x == null) { GD.Print("navreach: no waypoint network"); return; }
        int N = x.W.Length;
        // 1. connectivity, all doors open
        var parent = new int[N]; for (int i = 0; i < N; i++) parent[i] = i;
        int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
        for (int i = 0; i < N; i++) foreach (int c in x.Nb[i]) { int a = Find(i), b = Find(c); if (a != b) parent[a] = b; }
        var size = new Dictionary<int, int>();
        for (int i = 0; i < N; i++) { int r = Find(i); size[r] = size.GetValueOrDefault(r) + 1; }
        int main = size.OrderByDescending(k => k.Value).First().Key;
        GD.Print($"navreach: {N} waypoints, {size.Count} pieces, main {size[main]}");
        int cut = 0;
        foreach (var r in f.Layout.Rooms)
        {
            var mine = Enumerable.Range(0, N).Where(i => x.W[i].Room == r && x.W[i].Door == null).ToList();
            int inMain = mine.Count(i => Find(i) == main);
            if (mine.Count == 0 || inMain < mine.Count)
            {
                if (!IsScpRoomCheck(r) && mine.Count > 0 && inMain > 0) continue;
                cut++;
                GD.Print($"navreach: CUT {r} {(IsScpRoomCheck(r) ? "[SCP]" : "")} {inMain}/{mine.Count} points on the main network");
            }
        }
        // 2. the planner, Level 5, from the start room
        int savedKey = probe.KeyLevel; probe.KeyLevel = 5;
        var start = f.FindRoom("start");
        var from = start != null && x.RoomMids.TryGetValue(start, out var sm) ? x.W[sm[0]].G3 : x.W[0].G3;
        int routed = 0, blocked = 0;
        foreach (var r in f.Layout.Rooms.Where(IsScpRoom))
        {
            Vector3 to;
            var mod = ScpcbD.Annex.Annex.Current?.Modules.Find(m => m.Root != null && m.InsideLocal(m.L(Units.FromBlitz(r.X, 0.3f, r.Z))));
            if (x.RoomMids.TryGetValue(r, out var mids) && mids.Length > 0) to = x.W[mids[0]].G3;
            else to = Units.FromBlitz(r.X, 0.3f, r.Z);
            _budgetCalls = 0; _budgetTicks = 0;
            var route = Route(probe, from, to);
            var end = route is { Count: > 0 } ? route[^1] : from;
            bool ok = route != null && end.DistanceTo(to) < 1.5f && LastBlock == null;
            if (ok) routed++;
            else
            {
                blocked++;
                var bd = LastBlock;
                GD.Print($"navreach: NOROUTE {r} -> ends {end.DistanceTo(to):0.0} m short" + (bd != null ? $", stopped by door #{bd.Index} in {bd.Room?.Template.Name} key {bd.KeyCard} code '{bd.Code}' kind {bd.Kind} locked {bd.Locked} narrow {_narrow.Contains(bd)}" : ""));
            }
        }
        // 3. annex modules: the exit path from every floor point inside, swept with a body (doors are on their own layer)
        var fails = new Dictionary<string, int>();
        int legs = 0, bad = 0, pts = 0, badPts = 0;
        var body = new SphereShape3D { Radius = 0.3f };
        var q = new PhysicsShapeQueryParameters3D { Shape = body, CollisionMask = 1 };
        if (ScpcbD.Annex.Annex.Current is { } an && AnnexRoute != null)
            foreach (var m in an.Modules)
            {
                if (m.Root == null) continue;
                var outside = m.W(new Vector3(0, 0, -1.1f));
                int mp = 0, mb = 0; string? first = null;
                for (int i = 0; i < N; i++)
                {
                    var w = x.W[i];
                    if (!w.Annex || w.Approach != null || !m.InsideLocal(m.L(w.G3))) continue;
                    mp++;
                    _budgetCalls = 0; _budgetTicks = 0;
                    if (GridRoute(probe, w.G3, outside) != null) GridUsed++; else fails[GridFail.Split(' ')[0] + " " + (GridFail.StartsWith("door") ? GridFail : "")] = fails.GetValueOrDefault(GridFail.Split(' ')[0] + " " + (GridFail.StartsWith("door") ? GridFail : "")) + 1;
                    var r = Route(probe, w.G3, outside);
                    if (r == null) continue;
                    var path = new List<Vector3> { w.G3 }; path.AddRange(r);
                    bool pb = false;
                    for (int k = 0; k + 1 < path.Count; k++)
                    {
                        legs++;
                        // the line a body's middle follows, at knee and chest height (sliding along a door frame is fine)
                        float hit = 1;
                        foreach (float h in new[] { 0.45f, 1.1f })
                        {
                            var a = path[k] + Vector3.Up * h; var b = path[k + 1] + Vector3.Up * h;
                            var res = space.IntersectRay(Ray.Q(a, b, 1));
                            if (res.Count > 0) hit = Mathf.Min(hit, ((Vector3)res["position"]).DistanceTo(a) / Mathf.Max(0.01f, a.DistanceTo(b)));
                        }
                        if (hit < 1)
                        {
                            bad++; pb = true;
                            first ??= $"leg {k}/{path.Count - 1} {m.L(path[k]).ToString("0.0")} -> {m.L(path[k + 1]).ToString("0.0")} blocked at {hit:0.00}";
                            break;
                        }
                    }
                    if (pb) mb++;
                }
                pts += mp; badPts += mb;
                if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--navdbg=")) is { } nd && nd[9..] == m.Number)
                    for (int i = 0; i < N; i++)
                    {
                        var w = x.W[i]; var l = m.L(w.G3);
                        if (Mathf.Abs(l.X) > 3 || l.Z < -3 || l.Z > 3.5f || Mathf.Abs(l.Y) > 2) continue;
                        if (w.Approach != null && !w.Annex)
                            foreach (int j in Enumerable.Range(0, N).Where(j => j != i && !x.W[j].Annex).OrderBy(j => x.W[j].B.DistanceTo(w.B)).Take(6))
                                GD.Print($"navdbg {m.Number}:   near {j} {x.W[j].Room?.Template.Name} door {x.W[j].Door?.Index} appr {x.W[j].Approach?.Index} dist {x.W[j].B.DistanceTo(w.B):0.0}u ray {(space.IntersectRay(Ray.Q(w.G3, x.W[j].G3, 1)).Count == 0 ? "clear" : "blocked")} links {x.Nb[j].Length}");
                        GD.Print($"navdbg {m.Number}: wp {i} local {l.ToString("0.00")} door {w.Door?.Index} appr {w.Approach?.Index} annex {w.Annex} room {w.Room?.Template.Name} main {Find(i) == main} -> " + string.Join(", ", x.Nb[i].Select(c => $"{c}@{m.L(x.W[c].G3).ToString("0.0")}")));
                    }
                if (mp == 0) GD.Print($"navreach: MODULE {m.Number}: no floor points inside");
                else if (mb > 0) GD.Print($"navreach: MODULE {m.Number}: {mb}/{mp} points' way out hits a wall, e.g. {first}");
            }
        probe.KeyLevel = savedKey;
        GD.Print($"navreach: annex routes by the floor grid {GridUsed}, by exit paths {pts - GridUsed}");
        GD.Print("navreach: grid misses: " + string.Join("; ", fails.OrderByDescending(k => k.Value).Select(k => $"{k.Key} x{k.Value}")));
        GD.Print($"navreach: done. {cut} rooms cut off; planner {routed} routed, {blocked} not; annex {badPts}/{pts} points blocked ({bad}/{legs} legs)");
    }
}
