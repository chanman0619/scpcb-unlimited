using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The NPC route planner, in two levels (user request 2026-12-10: route planning was the biggest cost
/// left, 100-400 ms a second in spikes, and a route that couldn't be had cost the most, flooding every
/// waypoint the NPC could reach).
///
/// The waypoint network is cut at every door into areas (stretches walkable without passing one). The
/// waypoints at the cuts are portals. A route is first planned over the portals only, which says which
/// areas to go through and, when the goal can't be reached, which shut doors are in the way, at the
/// cost of a few hundred steps at most; then the waypoint route is searched inside those areas only.
/// All searches use reusable arrays (no garbage). The costs are the old ones (Blitz units, each NPC's
/// detour roll, the room penalties), so where NPCs choose to go is unchanged.
/// </summary>
public static partial class Population
{
    sealed class NavIndex
    {
        public WaypointGraph Graph = null!;
        public Waypoint[] W = null!;
        public int[] Area = null!;
        public int AreaCount;
        /// <summary>Two-way links (CB's builder caps each point at five, so some links exist from one
        /// end only; a link is a clear line of sight, walkable either way): neighbours, lengths (Blitz),
        /// the door crossed stepping along each (null: none), and the index of the link back.</summary>
        public int[][] Nb = null!;
        public float[][] Nd = null!;
        public DoorInstance?[][] Ng = null!;
        public int[][] Back = null!;
        public List<int>[] AreaPortals = null!;
        public List<int>[] AreaWaypoints = null!;
        public readonly Dictionary<(int, int), List<int>> Grid = new();
        /// <summary>Each room's plain (not door) waypoints, nearest its middle first.</summary>
        public readonly Dictionary<RoomInstance, int[]> RoomMids = new();
        /// <summary>Every step from one area into the next: from which point, the two areas, the doors either way (-1: none).</summary>
        public (int u, int au, int ac, int door, int back)[]? Cross; public DoorInstance[] CrossDoors = System.Array.Empty<DoorInstance>();
        public const float Cell = 4f; // metres

        public (int, int) CellOf(Vector3 g) => ((int)Mathf.Floor(g.X / Cell), (int)Mathf.Floor(g.Z / Cell));
    }

    static NavIndex? _nav;
    public static bool NavLog => System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--navlog") >= 0;

    static NavIndex? Nav(NpcHuman n) => NavOf(Graph(n));

    static NavIndex? NavOf(WaypointGraph? g)
    {
        if (g == null) return null;
        if (_nav != null && _nav.Graph == g) return _nav;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var x = new NavIndex { Graph = g, W = g.All.ToArray() };
        int N = x.W.Length;
        for (int i = 0; i < N; i++) x.W[i].Id = i;
        var nb = new List<int>[N]; var nd = new List<float>[N];
        for (int i = 0; i < N; i++) { nb[i] = new(); nd[i] = new(); }
        for (int i = 0; i < N; i++)
            for (int k = 0; k < Waypoint.MaxLinks; k++)
                if (x.W[i].Connected[k] is { } c)
                {
                    if (!nb[i].Contains(c.Id)) { nb[i].Add(c.Id); nd[i].Add(x.W[i].Dist[k]); }
                    if (!nb[c.Id].Contains(i)) { nb[c.Id].Add(i); nd[c.Id].Add(x.W[i].Dist[k]); }
                }
        x.Nb = new int[N][]; x.Nd = new float[N][]; x.Ng = new DoorInstance?[N][]; x.Back = new int[N][];
        for (int i = 0; i < N; i++)
        {
            x.Nb[i] = nb[i].ToArray(); x.Nd[i] = nd[i].ToArray();
            x.Ng[i] = new DoorInstance?[x.Nb[i].Length];
            for (int k = 0; k < x.Nb[i].Length; k++) { var c = x.W[x.Nb[i][k]]; x.Ng[i][k] = c.Door ?? EdgeDoor(x.W[i], c)?.Data; }
        }
        for (int i = 0; i < N; i++)
        {
            x.Back[i] = new int[x.Nb[i].Length];
            for (int k = 0; k < x.Nb[i].Length; k++) x.Back[i][k] = System.Array.IndexOf(x.Nb[x.Nb[i][k]], i);
        }
        var parent = new int[N];
        for (int i = 0; i < N; i++) parent[i] = i;
        int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
        // free links (no door either way) join waypoints into one area
        for (int i = 0; i < N; i++)
            for (int k = 0; k < x.Nb[i].Length; k++)
            {
                int c = x.Nb[i][k];
                if (x.Ng[i][k] != null || x.Ng[c][x.Back[i][k]] != null || Shafts.Between(x.W[i], x.W[c])) continue;
                int a = Find(i), b = Find(c);
                if (a != b) parent[a] = b;
            }
        var areaOf = new Dictionary<int, int>();
        x.Area = new int[N];
        for (int i = 0; i < N; i++)
        {
            int r = Find(i);
            if (!areaOf.TryGetValue(r, out int a)) { a = areaOf.Count; areaOf[r] = a; }
            x.Area[i] = a;
        }
        x.AreaCount = areaOf.Count;
        x.AreaPortals = new List<int>[x.AreaCount];
        x.AreaWaypoints = new List<int>[x.AreaCount];
        for (int a = 0; a < x.AreaCount; a++) { x.AreaPortals[a] = new(); x.AreaWaypoints[a] = new(); }
        for (int i = 0; i < N; i++)
        {
            x.AreaWaypoints[x.Area[i]].Add(i);
            var w = x.W[i];
            bool portal = false;
            foreach (int c in x.Nb[i]) if (x.Area[c] != x.Area[i]) portal = true;
            if (portal) x.AreaPortals[x.Area[i]].Add(i);
            var cell = x.CellOf(w.G3);
            if (!x.Grid.TryGetValue(cell, out var l)) x.Grid[cell] = l = new();
            l.Add(i);
        }
        var byRoom = new Dictionary<RoomInstance, List<int>>();
        for (int i = 0; i < N; i++)
            if (x.W[i].Door == null && x.W[i].Room is { } r) { if (!byRoom.TryGetValue(r, out var l)) byRoom[r] = l = new(); l.Add(i); }
        foreach (var (r, l) in byRoom)
        {
            var mid = new Vector3(r.X * K, 0, -r.Z * K);
            l.Sort((p, q) => Flat(x.W[p].G3, mid).CompareTo(Flat(x.W[q].G3, mid)));
            x.RoomMids[r] = l.ToArray();
        }
        _nav = x;
        if (System.Environment.GetEnvironmentVariable("NAVHASH") == "1")
        {
            // one hash of every link and the door on it, to prove a nav change leaves the graph alone
            ulong h = 1469598103934665603UL;
            void Mix(long v) { h = (h ^ (ulong)v) * 1099511628211UL; }
            for (int i = 0; i < N; i++) for (int k = 0; k < x.Nb[i].Length; k++) { Mix(i); Mix(x.Nb[i][k]); Mix(x.Ng[i][k]?.Index ?? -1); Mix(System.BitConverter.SingleToInt32Bits(x.Nd[i][k])); }
            GD.Print($"navhash {h:x16} areas {x.AreaCount}");
        }
        int portals = 0; foreach (var l in x.AreaPortals) portals += l.Count;
        GD.Print($"Population nav: {N} waypoints in {x.AreaCount} areas, {portals} portals ({(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0} ms)");
        return x;
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>The nearest waypoint within <paramref name="max"/> metres (grid lookup).</summary>
    static int NearestWp(NavIndex x, Vector3 p, float max)
    {
        var (cx, cz) = x.CellOf(p);
        int r = (int)Mathf.Ceil(max / NavIndex.Cell);
        int best = -1; float bd = float.MaxValue;   // (its own level first)
        for (int i = cx - r; i <= cx + r; i++)
            for (int j = cz - r; j <= cz + r; j++)
                if (x.Grid.TryGetValue((i, j), out var l))
                    foreach (int w in l) { var g = x.W[w].G3; float d = g.DistanceSquaredTo(p); if (d >= max * max) continue; d += WaypointGraph.OffLevel(g.Y - p.Y); if (d < bd) { bd = d; best = w; } }
        return best;
    }

    /// <summary>Waypoints within <paramref name="radius"/> metres of a point (flee-point candidates).</summary>
    public static IEnumerable<Waypoint> WaypointsNear(NpcHuman n, Vector3 p, float radius)
    {
        var x = Nav(n);
        if (x == null) yield break;
        var (cx, cz) = x.CellOf(p);
        int r = (int)Mathf.Ceil(radius / NavIndex.Cell);
        for (int i = cx - r; i <= cx + r; i++)
            for (int j = cz - r; j <= cz + r; j++)
                if (x.Grid.TryGetValue((i, j), out var l))
                    foreach (int w in l) yield return x.W[w];
    }

    /// <summary>Is this door shut to this person right now (the old ShutDoor test)?</summary>
    static bool Shut(NpcHuman n, DoorInstance cd) => Shut(n.DoorLevel, cd);

    /// <summary>Doorways too narrow for an NPC's collision sphere (room2storage's closets): never routed
    /// through, whatever the door's state (filled at load by <see cref="FindNarrowDoors"/>).</summary>
    static readonly HashSet<DoorInstance> _narrow = new();

    static void FindNarrowDoors(Facility f, PhysicsDirectSpaceState3D space)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        _narrow.Clear();
        foreach (var d in f.Layout.Doors)
            if (f.DoorFor(d) is { Dummy: true } || !d.DisableWaypoint && d.Kind != 3 && WaypointGraph.NarrowDoorway(space, d)) _narrow.Add(d);
        GD.Print($"Population nav: {_narrow.Count} doorways too narrow for NPCs ({(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0} ms)" + (NavLog ? ": " + string.Join(", ", _narrow.Select(d => $"#{d.Index} {d.Room?.Template.Name}")) : ""));
    }

    static bool Shut(int key, DoorInstance cd)
    {
        if (_narrow.Contains(cd)) return true;
        var dn = _f.DoorFor(cd);
        return dn != null ? !(dn.Open && dn.OpenState > 90) && (dn.Locked || cd.Code != "" || cd.KeyCard > key || cd.Kind == 3)
                          : cd.Locked || cd.Code != "" || cd.KeyCard > key || cd.Kind == 3;
    }

    // ---------------------------------------------------------------- reachability, per keycard level
    /// <summary>Which areas join up for someone with a given keycard, with the doors as they are now
    /// (rebuilt at most once a second), and the shut doors on the edge of each joined-up region. A
    /// route that can't be had is known at once, without searching everything reachable.</summary>
    sealed class Reachability
    {
        public int[] Comp = null!;
        public List<int>[] Areas = null!;
        public List<(int at, DoorInstance door)>[] Edge = null!;
        public ulong Ms;
        public NavIndex? Of; public bool[] Doors = System.Array.Empty<bool>();   // the map and the shut doors it was worked out from
        /// <summary>Partial routes worked out already: (region, goal waypoint) to (furthest point, wait point, door).</summary>
        public readonly Dictionary<(int, int), (int best, int wait, DoorInstance? door)> Partial = new();
    }
    static readonly Dictionary<int, Reachability> _reach = new();
    const ulong ReachMs = 1000;

    static bool[] _shutNow = System.Array.Empty<bool>();
    static (int u, int au, int ac, int door, int back)[] Crossings(NavIndex x)
    {
        var no = new Dictionary<DoorInstance, int>(); var l = new List<(int, int, int, int, int)>();
        int No(DoorInstance? d) { if (d == null) return -1; if (!no.TryGetValue(d, out int i)) no[d] = i = no.Count; return i; }
        foreach (var portals in x.AreaPortals)
            foreach (int u in portals)
                for (int k = 0; k < x.Nb[u].Length; k++)
                    if (x.Area[x.Nb[u][k]] != x.Area[u]) l.Add((u, x.Area[u], x.Area[x.Nb[u][k]], No(x.Ng[u][k]), No(x.Ng[x.Nb[u][k]][x.Back[u][k]])));
        x.CrossDoors = new DoorInstance[no.Count]; foreach (var (d, i) in no) x.CrossDoors[i] = d;
        return l.ToArray();
    }

    static Reachability ReachFor(NavIndex x, int key)
    {
        ulong now = Time.GetTicksMsec();
        if (_reach.TryGetValue(key, out var r) && now - r.Ms < ReachMs && r.Comp.Length == x.AreaCount) return r;
        long t0 = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        using var __lp = ScpcbD.Core.LoadProf.T("nav.reachmap");
        int A = x.AreaCount;
        var parent = new int[A];
        for (int i = 0; i < A; i++) parent[i] = i;
        int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
        var shut = new List<(int at, DoorInstance door)>();
        // (the crossings between areas, listed once, and each door asked once: 4 ms of every reach map was looking them up again)
        x.Cross ??= Crossings(x);
        if (_shutNow.Length < x.CrossDoors.Length) _shutNow = new bool[x.CrossDoors.Length];
        for (int i = 0; i < x.CrossDoors.Length; i++) _shutNow[i] = Shut(key, x.CrossDoors[i]);
        // no door between areas changed since: the map stands, and everything worked out from it (the furthest point toward
        // each goal: 10-20 ms for a far one, thrown away every second before)
        if (r != null && r.Of == x && r.Comp.Length == A && System.MemoryExtensions.SequenceEqual<bool>(r.Doors, System.MemoryExtensions.AsSpan(_shutNow, 0, x.CrossDoors.Length))) { r.Ms = now; return r; }
        foreach (var (u, au, ac, dn, bn) in x.Cross)
            {
                {
                    if (dn >= 0 && _shutNow[dn]) { var door = x.CrossDoors[dn]; if (!_narrow.Contains(door)) shut.Add((u, door)); continue; }
                    // join only where it can be crossed both ways: a doorway's own waypoint is gated on
                    // the way in but free on the way out, and must not join the rooms either side of a
                    // shut door (someone standing in it is handled by StartComps)
                    if (bn >= 0 && _shutNow[bn]) continue;
                    int p = Find(au), q = Find(ac);
                    if (p != q) parent[p] = q;
                }
            }
        r ??= new Reachability();
        r.Partial.Clear(); r.Of = x; r.Doors = _shutNow[..x.CrossDoors.Length];
        r.Comp = new int[A];
        var ids = new Dictionary<int, int>();
        for (int i = 0; i < A; i++)
        {
            int root = Find(i);
            if (!ids.TryGetValue(root, out int id)) { id = ids.Count; ids[root] = id; }
            r.Comp[i] = id;
        }
        r.Areas = new List<int>[ids.Count];
        r.Edge = new List<(int, DoorInstance)>[ids.Count];
        for (int i = 0; i < ids.Count; i++) { r.Areas[i] = new(); r.Edge[i] = new(); }
        for (int i = 0; i < A; i++) r.Areas[r.Comp[i]].Add(i);
        foreach (var (at, door) in shut) r.Edge[r.Comp[x.Area[at]]].Add((at, door));
        r.Ms = now;
        _reach[key] = r;
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("(nav reachmap)", t0);
        return r;
    }

    static readonly List<int> _startComps = new();
    static readonly List<(int at, DoorInstance door)> _edges = new();
    /// <summary>The joined-up regions someone at waypoint <paramref name="a"/> can get into: its own,
    /// plus those one free step out of its area (standing in a doorway, they can step out either side).</summary>
    static List<int> StartComps(NavIndex x, Reachability r, int a, int key)
    {
        _startComps.Clear();
        _startComps.Add(r.Comp[x.Area[a]]);
        foreach (int u in x.AreaPortals[x.Area[a]])
        {
            for (int k = 0; k < x.Nb[u].Length; k++)
                if (x.Area[x.Nb[u][k]] != x.Area[u] && !(x.Ng[u][k] is { } d && Shut(key, d)))
                {
                    int cc = r.Comp[x.Area[x.Nb[u][k]]];
                    if (!_startComps.Contains(cc)) _startComps.Add(cc);
                }
        }
        return _startComps;
    }

    /// <summary>The shut door most worth waiting at on the way to <paramref name="to"/>: a zone
    /// checkpoint or gate (the escape corridor, user design 2026-11-30: it opens when the lockdown lifts
    /// or someone with a card comes by), else the one nearest the goal.</summary>
    static int WaitDoor(NavIndex x, List<(int at, DoorInstance door)> blocked, Vector3 nearest, Vector3 to, out DoorInstance? door)
    {
        float bdd = float.MaxValue; int wait = -1; door = null;
        foreach (var (at, d) in blocked)
        {
            bool corridor = CorridorDoor(d);
            float cost = x.W[at].G3.DistanceTo(nearest) + (corridor ? 0 : 400) + x.W[at].G3.DistanceTo(to) * 0.25f;
            if (cost < bdd) { bdd = cost; door = d; wait = at; }
        }
        return wait;
    }

    // ---------------------------------------------------------------- search scratch (main thread only)
    static float[] _cost = System.Array.Empty<float>();
    static int[] _par = System.Array.Empty<int>(), _stamp = System.Array.Empty<int>(), _areaStamp = System.Array.Empty<int>();
    static int _gen, _areaGen;
    static string _why = "";
    static readonly PriorityQueue<int, float> _open = new();
    static readonly List<(int at, DoorInstance door)> _blocked = new();
    static readonly List<int> _reached = new();
    public static long NavSteps; // test hooks: search steps taken

    static void Scratch(int n, int areas)
    {
        if (_cost.Length < n) { _cost = new float[n]; _par = new int[n]; _stamp = new int[n]; }
        if (_areaStamp.Length < areas) _areaStamp = new int[areas];
    }

    /// <summary>
    /// The coarse search: from waypoint <paramref name="a"/> over the portals toward waypoint
    /// <paramref name="b"/> (or everywhere, with b = -1). Marks the areas on the way (or all those
    /// reached) with <see cref="_areaGen"/>; fills <see cref="_blocked"/> with the shut doors met.
    /// Returns whether b was reached. Costs and parents are left in the scratch arrays.
    /// </summary>
    static bool PortalSearch(NavIndex x, NpcHuman n, int a, int b, int limit = 3000)
    {
        using var __lp = ScpcbD.Core.LoadProf.T(b < 0 ? "nav.everywhere" : "nav.coarse");
        Scratch(x.W.Length, x.AreaCount);
        _gen++; _blocked.Clear(); _reached.Clear(); _open.Clear();
        _stamp[a] = _gen; _cost[a] = 0; _par[a] = -1;
        _open.Enqueue(a, 0);
        int goalArea = b >= 0 ? x.Area[b] : -1;
        var bg = b >= 0 ? x.W[b].B : Vector3.Zero;
        int steps = 0; bool found = false; _why = "empty";
        while (_open.TryDequeue(out int u, out float pri))
        {
            if (steps++ > limit) { _why = "limit"; break; }
            if (u == b) { found = true; break; }
            if (_cost[u] + (b >= 0 ? Shafts.Apart(x.W[u].B, bg) : 0) < pri - 0.001f) continue; // stale entry
            _reached.Add(u);
            var wu = x.W[u];
            int au = x.Area[u];
            void Relax(int v, float nc)
            {
                if (_stamp[v] == _gen && _cost[v] <= nc) return;
                _stamp[v] = _gen; _cost[v] = nc; _par[v] = u;
                _open.Enqueue(v, nc + (b >= 0 ? Shafts.Apart(x.W[v].B, bg) : 0));
            }
            // across this area: to its other portals, and to the goal if it's here
            foreach (int p in x.AreaPortals[au])
                if (p != u) Relax(p, _cost[u] + wu.B.DistanceTo(x.W[p].B) * Detour(n, wu, x.W[p]) + RoomPenalty(n, wu, x.W[p]));
            if (au == goalArea) Relax(b, _cost[u] + wu.B.DistanceTo(bg));
            // through a doorway into the next area
            for (int k = 0; k < x.Nb[u].Length; k++)
            {
                var c = x.W[x.Nb[u][k]];
                if (x.Area[c.Id] == au) continue;
                if (x.Ng[u][k] is { } door && Shut(n, door)) { if (!_narrow.Contains(door)) _blocked.Add((u, door)); continue; }
                if (Shafts.Dead(wu, c)) continue;
                Relax(c.Id, _cost[u] + x.Nd[u][k] * Detour(n, wu, c) + RoomPenalty(n, wu, c));
            }
        }
        NavSteps += steps;
        if (ScpcbD.Core.Prof.Detail) ScpcbD.Core.Prof.Times["(nav coarse k)"] = ScpcbD.Core.Prof.Times.GetValueOrDefault("(nav coarse k)") + steps / 1000.0;
        _areaGen++;
        if (found) { for (int v = b; v >= 0; v = _par[v]) _areaStamp[x.Area[v]] = _areaGen; }
        else foreach (int v in _reached) _areaStamp[x.Area[v]] = _areaGen;
        _areaStamp[x.Area[a]] = _areaGen;
        return found;
    }

    /// <summary>The fine search: A* over waypoints from a to b inside the marked areas (all, with
    /// <paramref name="anywhere"/>). Returns whether b was reached; the path is left in _par.</summary>
    static bool WaypointSearch(NavIndex x, NpcHuman n, int a, int b, bool anywhere, int limit = 6000)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("nav.fine");
        _gen++; _open.Clear();
        _stamp[a] = _gen; _cost[a] = 0; _par[a] = -1;
        _open.Enqueue(a, 0);
        var bg = x.W[b].B;
        int steps = 0;
        while (_open.TryDequeue(out int u, out float pri))
        {
            if (steps++ > limit) break;
            if (u == b) { NavSteps += steps; if (ScpcbD.Core.Prof.Detail) ScpcbD.Core.Prof.Times["(nav fine k)"] = ScpcbD.Core.Prof.Times.GetValueOrDefault("(nav fine k)") + steps / 1000.0; return true; }
            if (_cost[u] + Shafts.Apart(x.W[u].B, bg) < pri - 0.001f) continue;
            var wu = x.W[u];
            for (int k = 0; k < x.Nb[u].Length; k++)
            {
                var c = x.W[x.Nb[u][k]];
                int v = c.Id;
                if (!anywhere && _areaStamp[x.Area[v]] != _areaGen) continue;
                if (x.Ng[u][k] is { } door && Shut(n, door) || Shafts.Dead(wu, c)) continue;
                float nc = _cost[u] + x.Nd[u][k] * Detour(n, wu, c) + RoomPenalty(n, wu, c);
                if (_stamp[v] == _gen && _cost[v] <= nc) continue;
                _stamp[v] = _gen; _cost[v] = nc; _par[v] = u;
                _open.Enqueue(v, nc + Shafts.Apart(c.B, bg));
            }
        }
        NavSteps += steps;
        if (ScpcbD.Core.Prof.Detail) ScpcbD.Core.Prof.Times["(nav fine fail k)"] = ScpcbD.Core.Prof.Times.GetValueOrDefault("(nav fine fail k)") + steps / 1000.0;
        return false;
    }

    /// <summary>
    /// A route from one Godot point to another; doors the NPC can't open are walls. Off the network
    /// (or both ends close together) it's a straight line. When the goal is cut off, the route goes as
    /// far as it can, to the shut door most worth waiting at (a zone checkpoint or gate), and
    /// <see cref="LastBlock"/> names that door.
    /// </summary>
    public static List<Vector3>? Route(NpcHuman n, Vector3 from, Vector3 to)
    {
        // a frame's budget for route searches (user 2026-12-13 playtest: a panicking crowd planned 26 routes, 13k search
        // steps, in one frame for 60-120 ms hitches). Past it a request gets null ("not now"): callers keep the route
        // they have and ask again on a later frame, as PlanTo's per-tick cap already did
        // per drawn frame, not per physics tick: a slow frame runs up to 4 ticks back to back, and a 3 ms budget each
        // let a catch-up frame spend 12 ms on routes (2026-12-16 spikes.log: 16 route plans in one 70 ms hitch)
        ulong frame = Engine.GetProcessFrames();
        if (frame != _budgetFrame) { _budgetFrame = frame; _budgetTicks = 0; _budgetCalls = 0; }
        if (_budgetCalls >= 2 && _budgetTicks > BudgetTicks) { BudgetDenied++; return null; }
        _budgetCalls++;
        long b0 = System.Diagnostics.Stopwatch.GetTimestamp();
        long t0 = ScpcbD.Core.Prof.On ? b0 : 0;
        using var __lp = ScpcbD.Core.LoadProf.T("nav.route");
        try { return RouteInner(n, from, to); }
        finally
        {
            _budgetTicks += System.Diagnostics.Stopwatch.GetTimestamp() - b0;
            if (ScpcbD.Core.Prof.On)
            {
                ScpcbD.Core.Prof.Add("(nav route)", t0);
                ScpcbD.Core.Prof.Times["(nav calls)"] = ScpcbD.Core.Prof.Times.GetValueOrDefault("(nav calls)") + 1;
                if (n != null) { var k = n.NavByKey; ScpcbD.Core.Prof.Times[k] = ScpcbD.Core.Prof.Times.GetValueOrDefault(k) + 1; }
                if (NavWho && n != null && n.NavByKey == "(nav by " + System.Environment.GetEnvironmentVariable("NAVWHOKEY") + ")") { var st = new System.Diagnostics.StackTrace(false); string who = string.Join("<", Enumerable.Range(2, 3).Select(i => st.GetFrame(i)?.GetMethod()?.Name ?? "?")); _navWho[who] = _navWho.GetValueOrDefault(who) + 1; if (++_navWhoN % 40 == 0) GD.Print("[navwho] " + string.Join(" | ", _navWho.OrderByDescending(kv => kv.Value).Take(6).Select(kv => $"{kv.Key} {kv.Value}"))); }
                ScpcbD.Core.Prof.Times["(nav ksteps)"] = ScpcbD.Core.Prof.Times.GetValueOrDefault("(nav ksteps)") + NavSteps / 1000.0; NavSteps = 0;
            }
        }
    }

    public static void TestFreshBudget() { _budgetTicks = 0; _budgetCalls = 0; }
    static ulong _budgetFrame; static long _budgetTicks; static int _budgetCalls;
    // NAVWHO=1 NAVWHOKEY=<Goal>: counts who asks for routes while in that goal (method chain), printed every 40 calls
    static readonly bool NavWho = System.Environment.GetEnvironmentVariable("NAVWHO") == "1";
    static readonly Dictionary<string, int> _navWho = new(); static int _navWhoN;
    static readonly long BudgetTicks = System.Diagnostics.Stopwatch.Frequency * 3 / 1000;   // 3 ms
    /// <summary>Route requests turned away by the frame budget (for the spike log).</summary>
    public static int BudgetDenied;

    /// <summary>Annex modules have no waypoints: the annex gives the leg out of the module <c>from</c> is in (head)
    /// and the leg into the one <c>to</c> is in (tail); the facility's own route joins them. Null outside modules.</summary>
    public static System.Func<Vector3, Vector3, (List<Vector3> head, List<Vector3> tail)?>? AnnexRoute, AnnexGridRoute;

    /// <summary>Whether either end is inside an annex SCP's room.</summary>
    public static System.Func<Vector3, Vector3, bool>? AnnexAt;

    static List<Vector3>? RouteInner(NpcHuman n, Vector3 from, Vector3 to)
    {
        // the grid's way first when it's an SCP room's floor at either end: working out the exit path beforehand, to throw it
        // away, was 5-20 ms a time (hundreds of rays)
        if (AnnexAt?.Invoke(from, to) == true && GridRoute(n, from, to) is { } gr) return gr;
        using var __la = ScpcbD.Core.LoadProf.T("nav.annex");
        if (AnnexRoute?.Invoke(from, to) is { } ar)
        {
            // an SCP room's own floor grid first (its points are linked round its walls and furniture): the module's
            // exit path is straight lines door to door, and from a corner a quarter of them ran into a wall or a desk
            // (navreach 2026-12-15: 190 of 840 points). The exit path stays for points the grid doesn't join up.
            // the grid covers both ends but doesn't join them (a sealed chamber, a shut door): as far as it goes, not the
            // exit path's straight lines through the chamber wall (SCP-003's sealed cell, navreach 2026-12-15)
            // (a few rooms have floor the network isn't joined to although nothing is in the way, no door either: somebody in there never got out, and
            // the squads sent to put SCPs back walked round half the site. By the room's own floor grid then, where that gets there.)
            if ((Hole(n, from) || Hole(n, to)) && AnnexGridRoute?.Invoke(from, to) is { } gridWay) ar = gridWay;
            else if (Nav(n) is { } nx && NearestWp(nx, from, 2.2f) >= 0 && NearestWp(nx, to, 2.2f) >= 0) return RouteCore(n, from, to);
            var a0 = ar.head.Count > 0 ? ar.head[^1] : from;
            var b0 = ar.tail.Count > 0 ? ar.tail[0] : to;
            var mid = ar.head.Count > 0 && ar.tail.Count > 0 && a0.DistanceTo(b0) < 0.5f ? new List<Vector3>() : RouteCore(n, a0, b0) ?? new List<Vector3> { b0 };
            var all = new List<Vector3>(ar.head); all.AddRange(mid);
            if (ar.tail.Count > 0) { if (mid.Count > 0 && mid[^1].DistanceTo(ar.tail[0]) < 0.3f) mid.RemoveAt(mid.Count - 1); all.AddRange(ar.tail); }
            all.Add(to);
            return all;
        }
        return RouteCore(n, from, to);
    }

    /// <summary>A waypoint route that really gets there (no door in the way, ends at the goal, every leg clear for a
    /// body), or null.</summary>
    public static string GridFail = "";
    static List<Vector3>? GridRoute(NpcHuman n, Vector3 from, Vector3 to)
    {
        var r = RouteCore(n, from, to);
        if (r == null || r.Count == 0 || LastBlock != null || r[^1].DistanceTo(to) > 0.6f)
        { GridFail = r == null ? "null" : LastBlock != null ? $"door #{LastBlock.Index} key {LastBlock.KeyCard} code '{LastBlock.Code}' locked {LastBlock.Locked}" : $"ends {r[^1].DistanceTo(to):0.0} m short ({r.Count} pts)"; LastBlock = null; return null; }
        var sp = n.GetWorld3D().DirectSpaceState;
        var prev = from;
        foreach (var pt in r)
        {
            if (sp.CastHits(ScpcbD.Core.Ray.Q(prev + Vector3.Up * 0.45f, pt + Vector3.Up * 0.45f, 1))
                || sp.CastHits(ScpcbD.Core.Ray.Q(prev + Vector3.Up * 1.1f, pt + Vector3.Up * 1.1f, 1))) { GridFail = $"leg into a wall at {pt.ToString("0.0")}"; return null; }
            prev = pt;
        }
        return r;
    }

    static List<Vector3>? RouteCore(NpcHuman n, Vector3 from, Vector3 to)
    {
        var straight = new List<Vector3> { to };
        LastBlock = null;
        var x = Nav(n);
        if (x == null || x.W.Length == 0) return straight;
        int a, b; using (ScpcbD.Core.LoadProf.T("nav.near")) { a = NearestWp(x, from, 8); b = NearestWp(x, to, 8); }
        if (a < 0 || b < 0) return straight;
        // close by: straight there, if the straight line is clear (navreach 2026-12-15: from just inside an SCP room's door
        // to just outside it the line cut the wall beside the frame)
        if (a == b || from.DistanceTo(to) < 4 && n.GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(from + Vector3.Up * 0.45f, to + Vector3.Up * 0.45f, 1))) return straight;

        var reach = ReachFor(x, n.DoorLevel);
        var comps = StartComps(x, reach, a, n.DoorLevel);
        bool joined = comps.Contains(reach.Comp[x.Area[b]]);
        bool full = joined && PortalSearch(x, n, a, b);
        // reachable, but the search stopped at its step limit: that read as "cut off" and sent them to stand at a shut
        // checkpoint (user 2026-12-22). A guard taking people out gets the whole search: few of them, few trips
        bool far = n.LongTrip;
        if (joined && !full && far && _why == "limit")
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            full = PortalSearch(x, n, a, b, 40000);
            if (NavLog) GD.Print($"[NAV] {n.Name}: long way out, {(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms{(full ? "" : ", not found")}");
        }
        int target = b;
        if (!full)
        {
            // cut off by a door they can't open yet: still push as far toward the goal as the
            // passable doors allow (design: actively head for the gate, stop at the last reachable
            // point) instead of giving up and idling
            // the same for everyone in this region heading for this goal: worked out once per map
            var key = (comps.Count == 1 ? comps[0] : -1 - comps[0] * 64 - comps.Count, b);
            if (!reach.Partial.TryGetValue(key, out var part))
            {
                using var __pp = ScpcbD.Core.LoadProf.T("nav.partial");
                int best0 = -1; float bd = float.MaxValue;
                _edges.Clear();
                foreach (int ca in comps)
                {
                    foreach (int ar in reach.Areas[ca])
                        foreach (int w in x.AreaWaypoints[ar]) { float d = Shafts.Apart(x.W[w].B, x.W[b].B); if (d < bd) { bd = d; best0 = w; } }
                    _edges.AddRange(reach.Edge[ca]);
                }
                DoorInstance? door0 = null;
                int wait0 = best0 < 0 ? -1 : WaitDoor(x, _edges, x.W[best0].G3, x.W[b].G3, out door0);
                part = (best0, wait0, door0);
                reach.Partial[key] = part;
            }
            int best = part.best;
            if (best < 0) return straight;
            int wait = part.wait; LastBlock = part.door;
            target = wait >= 0 ? wait : best;
            if (target == a) return new List<Vector3> { x.W[a].G3 };
            // the corridor of areas to it (a directed search: it's known to be reachable)
            if (!PortalSearch(x, n, a, target))
            {
                if (NavLog) GD.Print($"[NAV] {n.Name}: reach map out of date ({_why}, {Time.GetTicksMsec() - reach.Ms} ms old)");
                return new List<Vector3> { x.W[a].G3 };
            }
        }
        if (!WaypointSearch(x, n, a, target, false, far ? 40000 : 6000))
        {
            // the areas' straight-line costs misled the coarse search (rare): search everywhere
            if (NavLog) GD.Print($"[NAV] {n.Name}: fine search outside the corridor");
            // nowhere: stay on the network (a straight line at the goal walks them into walls)
            if (!WaypointSearch(x, n, a, target, true)) { if (NavLog) GD.Print($"[NAV] {n.Name}: no waypoint route at all"); return new List<Vector3> { x.W[a].G3 }; }
        }
        using var __pt = ScpcbD.Core.LoadProf.T("nav.tail");
        var path = full ? new List<Vector3> { to } : new List<Vector3>();
        for (int w = target; w != a && w >= 0; w = _par[w]) path.Insert(0, x.W[w].G3);
        // the start waypoint is left out (they're usually beside it), but when it's a corner the
        // straight leg to the next one cuts the wall and they grind against it: keep it then
        var aw = x.W[a];
        if (path.Count > 0 && from.DistanceTo(aw.G3) > 0.4f)
        {
            var sp = n.GetWorld3D().DirectSpaceState; var up = Vector3.Up * 0.3f;
            // (the foot of the server room's stairs is kept: the line up from beside it passes over the stair's side, a body doesn't)
            bool stairFoot = aw.Room?.Template.Name == "room3servers2" && Mathf.Abs(path[0].Y - aw.G3.Y) > 1f;
            if (stairFoot || !WaypointGraph.Wide(sp, from + up, path[0] + up, 0.28f) || sp.CastHits(ScpcbD.Core.Ray.Q(from + up, path[0] + up, 1))) path.Insert(0, aw.G3);
        }
        // the waypoint nearest the goal can lie beyond it (a door past the goal): skip it when the
        // goal is in plain reach from the point before (no overshoot and walk back)
        if (full && path.Count >= 2)
        {
            var before = path.Count >= 3 ? path[^3] : from;
            var space = n.GetWorld3D().DirectSpaceState;
            var lift = Vector3.Up * 0.3f;
            if (before.DistanceTo(to) < before.DistanceTo(path[^2]) + path[^2].DistanceTo(to) - 0.5f && WaypointGraph.Wide(space, before + lift, to + lift) && space.CastClear(ScpcbD.Core.Ray.Q(before + lift, to + lift, 1)))
                path.RemoveAt(path.Count - 2);
        }
        return path;
    }

    /// <summary>Can this person get from one point to another, and if not, which door stops them
    /// (the coarse search only: for choosing between exits)?</summary>
    public static (bool reach, DoorInstance? block) Reach(NpcHuman n, Vector3 from, Vector3 to, int level = -1)
    {
        long t0 = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        using var __lp = ScpcbD.Core.LoadProf.T("nav.reach");
        try { return ReachInner(n, from, to, level < 0 ? n.DoorLevel : level); }
        finally { if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("(nav reach)", t0); }
    }

    static (bool reach, DoorInstance? block) ReachInner(NpcHuman n, Vector3 from, Vector3 to, int level)
    {
        var x = Nav(n);
        if (x == null) return (true, null);
        int a = NearestWp(x, from, 8), b = NearestWp(x, to, 8);
        if (a < 0 || b < 0 || a == b) return (true, null);
        var reach = ReachFor(x, level);
        var comps = StartComps(x, reach, a, level);
        if (comps.Contains(reach.Comp[x.Area[b]])) return (true, null);
        _edges.Clear();
        foreach (int ca in comps) _edges.AddRange(reach.Edge[ca]);
        WaitDoor(x, _edges, to, to, out var block);
        return (false, block);
    }

    /// <summary>
    /// The person's mental map: every room it can get into from where it stands with the cards it has,
    /// with a waypoint near each room's middle and the cost to get there (Blitz units). From the coarse
    /// search over the portals: an area's cost is that of the cheapest way into it.
    /// </summary>
    public static Dictionary<RoomInstance, (Vector3 at, float cost)> ReachableRooms(NpcHuman n)
    {
        long t0 = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        using var __lp = ScpcbD.Core.LoadProf.T("nav.rooms");
        try { return ReachableInner(n); }
        finally { if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("(nav rooms)", t0); }
    }

    static Dictionary<RoomInstance, (Vector3 at, float cost)> ReachableInner(NpcHuman n)
    {
        var res = new Dictionary<RoomInstance, (Vector3 at, float cost)>();
        var x = Nav(n);
        if (x == null) return res;
        int a = NearestWp(x, n.GlobalPosition, 8);
        if (a < 0) return res;
        PortalSearch(x, n, a, -1, 4000);
        // the cheapest way into each area reached
        var entry = new Dictionary<int, (int wp, float cost)>();
        foreach (int v in _reached)
        {
            int ar = x.Area[v];
            if (!entry.TryGetValue(ar, out var e) || _cost[v] < e.cost) entry[ar] = (v, _cost[v]);
        }
        entry[x.Area[a]] = (a, 0);
        foreach (var (r, mids) in x.RoomMids)
            foreach (int m in mids)
                if (entry.TryGetValue(x.Area[m], out var e))
                {
                    res[r] = (x.W[m].G3, e.cost + x.W[e.wp].B.DistanceTo(x.W[m].B) + (x.W[e.wp].Room != r ? RoomPenalty(n, x.W[e.wp], x.W[m]) : 0));
                    break;
                }
        return res;
    }

    /// <summary>A waypoint shut in with a handful of areas, even for a Level 5 card: no lockdown lifted opens the way to it.</summary>
    static bool WalledOff(NpcHuman n, int wp)
    {
        var x = Nav(n); if (x == null) return false;
        var r = ReachFor(x, System.Math.Max(5, n.KeyLevel));
        return r.Areas[r.Comp[x.Area[wp]]].Count < 40;
    }

    /// <summary>Test log: the region someone is in and the shut doors round it.</summary>
    public static string ReachReport(NpcHuman n)
    {
        var x = Nav(n); if (x == null) return "";
        int a = NearestWp(x, n.GlobalPosition, 8); if (a < 0) return "off the network";
        var r = ReachFor(x, n.DoorLevel); var cs = StartComps(x, r, a, n.DoorLevel).ToList();
        return $"level {n.DoorLevel}, at {x.W[a].Room?.Template.Name}, areas {cs.Sum(c => r.Areas[c].Count)}, shut: " + string.Join(" ", cs.SelectMany(c => r.Edge[c]).Select(e => e.door).Distinct().Take(14)
            .Select(d => $"#{d.Index}:{d.Room?.Template.Name}/k{d.KeyCard}{(_f.DoorFor(d)?.Locked == true ? "L" : "")}{(d.Code != "" ? "C" : "")}{(d.Kind == 3 ? "E" : "")}")) + " || gates: " + string.Join("; ", _exits.Select(e =>
            {
                int c = r.Comp[x.Area[e.Id]];
                return $"{e.Room?.Template.Name} {(cs.Contains(c) ? "open" : "cut")} areas {r.Areas[c].Count} by " + string.Join(" ", r.Edge[c].Select(q => q.door).Distinct().Take(8).Select(d => $"#{d.Index}:{d.Room?.Template.Name}/k{d.KeyCard}{(_f.DoorFor(d)?.Locked == true ? "L" : "")}"));
            }));
    }

    /// <summary>A spot on a piece of the network that's joined to nothing, by a door or otherwise.</summary>
    static bool Hole(NpcHuman n, Vector3 at)
    {
        var x = Nav(n); if (x == null) return false; int w = NearestWp(x, at, 2.2f); if (w < 0) return false;
        var r = ReachFor(x, 5); int c = r.Comp[x.Area[w]]; return r.Areas[c].Count < 40 && r.Edge[c].Count == 0;
    }

    /// <summary>Test: whether somebody gets from one point to another, and the shut doors round where they're going.</summary>
    public static string ReachTest(NpcHuman n, Vector3 from, Vector3 to)
    {
        var x = Nav(n); if (x == null) return "no network"; int a = NearestWp(x, from, 8), b = NearestWp(x, to, 8); if (a < 0 || b < 0) return $"off the network ({a}, {b})";
        var r = ReachFor(x, n.DoorLevel); var cs = StartComps(x, r, a, n.DoorLevel); int c = r.Comp[x.Area[b]]; TestFreshBudget(); var rt = Route(n, from, to); string way = rt == null ? "no route" : $"{rt.Count} legs, {rt.Zip(rt.Skip(1), (p, q) => p.DistanceTo(q)).Sum() + from.DistanceTo(rt[0]):0} m, grid: {GridFail}, ends {string.Join(" ", rt.TakeLast(9).Select(p => p.ToString("0.0")))}, straight to {string.Join(" ", (RouteCore(n, from, AnnexGridRoute?.Invoke(from, to) is { tail: { Count: > 0 } tl } ? tl[0] : to) ?? new()).TakeLast(4).Select(p => p.ToString("0.0")))}"; if (cs.Contains(c)) return "reached: " + way; if ((Hole(n, from) || Hole(n, to)) && AnnexGridRoute?.Invoke(from, to) is { } gw) return $"reached by the room's own floor ({gw.head.Count}+{gw.tail.Count} legs)";
        return $"CUT OFF (level {n.DoorLevel}; their end {x.W[b].G3.DistanceTo(to):0.0} m off it, {r.Areas[c].Count} areas) by " + string.Join(" ", r.Edge[c].Select(q => q.door).Distinct().Take(8).Select(d => $"#{d.Index}:{d.Room?.Template.Name} key {d.KeyCard} code '{d.Code}' kind {d.Kind} {(_f.DoorFor(d) is { } dn ? $"locked {dn.Locked} open {dn.Open} {dn.Name} at {dn.GlobalPosition:0.0}" : "no node")}"));
    }

    /// <summary>Test: every point people walk by around a spot, the bit of the map it belongs to and what it's joined to.</summary>
    public static void DumpPoints(NpcHuman n, Vector3 at, float within)
    {
        var x = Nav(n); if (x == null) return; var r = ReachFor(x, n.DoorLevel);
        for (int i = 0; i < x.W.Length; i++) if (new Vector2(x.W[i].G3.X - at.X, x.W[i].G3.Z - at.Z).Length() < within) GD.Print($"[pt] {i} {x.W[i].G3:0.0} part {r.Comp[x.Area[i]]}{(x.W[i].Door != null ? " door" : "")} -> {string.Join(" ", x.Nb[i])}");
        var sp = n.GetWorld3D().DirectSpaceState;
        for (int i = 0; i < x.W.Length; i++) if (x.Nb[i].Count() == 0 && new Vector2(x.W[i].G3.X - at.X, x.W[i].G3.Z - at.Z).Length() < within)
            for (int k = 0; k < x.W.Length; k++) if (k != i && x.W[k].G3.DistanceTo(x.W[i].G3) < 7) foreach (float u in new[] { 0f, 0.3f, 0.9f }) { var h = sp.IntersectRay(ScpcbD.Core.Ray.Q(x.W[i].G3 + Vector3.Up * u, x.W[k].G3 + Vector3.Up * u, 1)); if (h.Count > 0) GD.Print($"[pt] {i} to {k} at +{u}: hits {(h["collider"].AsGodotObject() as Node)?.GetPath()} at {(Vector3)h["position"]:0.00} n {(Vector3)h["normal"]:0.00}"); else GD.Print($"[pt] {i} to {k} at +{u}: clear"); }
    }

    /// <summary>A lockdown was lifted: the reach maps (kept a moment) are out of date now, not when they next run out.</summary>
    public static void DoorsChanged() { _reach.Clear(); _guideExit.Clear(); }

    /// <summary>A spot in a room, and whether this person can get there (the door that stops them if not): by the
    /// joined-up regions, so however far off it is (ReachableRooms stops after a number of steps, short of the far
    /// side of a big map).</summary>
    public static (Vector3 at, bool reach, DoorInstance? block)? WayInto(NpcHuman n, RoomInstance room)
    {
        var x = Nav(n);
        if (x == null) return null;
        foreach (var (r, mids) in x.RoomMids)
            if (r == room)
            {
                (Vector3, bool, DoorInstance?)? cut = null;
                foreach (int m in mids)
                {
                    var (ok, block) = Reach(n, n.GlobalPosition, x.W[m].G3);
                    if (ok) return (x.W[m].G3, true, null);
                    cut ??= (x.W[m].G3, false, block);
                }
                return cut;
            }
        return null;
    }

    static bool IsGateRoom(string name) => name is "gateaentrance" or "exit1";

    static readonly Dictionary<DoorInstance, bool> _corridorDoor = new();
    /// <summary>New scene: drops what the last map's doors and people left in the static tables.</summary>
    public static void ResetMapCaches() { _corridorDoor.Clear(); _exitChoice.Clear(); }
    /// <summary>A zone checkpoint or gate door (on the escape corridor).</summary>
    static bool CorridorDoor(DoorInstance d)
    {
        if (_corridorDoor.TryGetValue(d, out bool c)) return c;
        string rn = d.Room?.Template.Name ?? "";
        return _corridorDoor[d] = rn.StartsWith("checkpoint", System.StringComparison.Ordinal) || IsGateRoom(rn);
    }
}
