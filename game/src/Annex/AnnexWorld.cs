using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// The facility as the annex SCPs see it once they're out of their rooms (user request 2026-12-09:
/// map-wide behaviour, NPCs included): who's alive and where, how dark a spot is, a route over the
/// facility's waypoints, and a step that slides along walls. All positions are global.
/// </summary>
public static class AnnexWorld
{
    const float K = Units.BlitzToMeters;

    // ---------------------------------------------------------------- the living

    /// <summary>A living target: the player (Npc null) or an NPC.</summary>
    public readonly record struct Prey(Vector3 At, NpcHuman? Npc);

    /// <summary>Everyone alive: the player and the facility's people (the knocked out count; the dead don't).</summary>
    /// <summary>Places where nothing hunts anybody (SCP-134's room): whoever is in one isn't among the living that creatures look for.</summary>
    public static readonly List<System.Func<Vector3, bool>> SafePlaces = new();
    static bool SafeAt(Vector3 at) { foreach (var s in SafePlaces) if (s(at)) return true; return false; }

    public static IEnumerable<Prey> Living(Annex a, bool player = true)
    {
        if (player && a.Player.Huntable && !SafeAt(a.Player.GlobalPosition)) yield return new Prey(a.Player.GlobalPosition, null);
        foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && h.IsInsideTree() && !SafeAt(h.GlobalPosition)) yield return new Prey(h.GlobalPosition, h);
    }

    /// <summary>The floor under someone's feet: the player's origin is 0.3 Blitz units + 5 cm up, an NPC's 0.64 m.</summary>
    public static float FeetY(Prey p) => p.Npc == null ? p.At.Y - 0.3f * K - 0.05f : p.At.Y - 0.64f;

    /// <summary>For something loose in the corridors: not the staff shut in other SCPs' chambers (SCP-017 pressed at a wall after
    /// Dr. Rossi in SCP-020's). The player counts wherever they are.</summary>
    public static System.Func<Prey, bool> OutAndAbout(AnnexModule of) => p => p.Npc == null || !of.A.Modules.Any(m => m != of && m.InsideLocal(m.L(p.At)));

    /// <summary>The nearest living thing to 'from' within 'max' metres (same floor), or null.</summary>
    public static Prey? Nearest(Annex a, Vector3 from, float max, System.Func<Prey, bool>? ok = null)
    {
        // (perf 2026-12-27: how far first, from the tick's own copy of where they are, and only then everything that has to be
        // asked of the engine or the caller: SCP-150's lice alone asked it all of 140 people, every tick, each)
        Prey? best = null; float bd = max;
        float Off(Vector3 p) => Mathf.Abs(p.Y - from.Y) > 3 ? float.MaxValue : new Vector2(p.X - from.X, p.Z - from.Z).Length();
        if (a.Player.Huntable)
        {
            var p = new Prey(a.Player.GlobalPosition, null); float d = Off(p.At);
            if (d < bd && !SafeAt(p.At) && (ok == null || ok(p))) { bd = d; best = p; }
        }
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead) continue;
            var at = h.At; float d = Off(at);
            if (d >= bd || !h.Visible || !h.IsInsideTree() || SafeAt(at)) continue;
            var p = new Prey(at, h);
            if (ok == null || ok(p)) { bd = d; best = p; }
        }
        return best;
    }

    // ---------------------------------------------------------------- light

    sealed class Lamp { public Light3D L = null!; public Vector3 At; public float Range, Power; }
    static readonly Dictionary<(int, int), List<Lamp>> _lamps = new();
    static Node? _litFor;
    const float Cell = 8f;

    /// <summary>Every light in the facility and the annex halls (not inside modules: those have
    /// their own), bucketed by 8 m cells. Built once, the first time it's asked.</summary>
    static void Index(Annex a)
    {
        if (_litFor == a) return;
        _litFor = a; _lamps.Clear();
        // (the engine looks for them: walking 97,000 nodes one by one from here held the first frame up 0.35 s; 2026-12-24)
        void Walk(Node from, bool annex)
        {
            foreach (var n in from.FindChildren("*", "Light3D", true, false)) if (!annex || !InModule(n)) Add(n);
        }
        // module interiors light themselves (017's lamps): skip them
        var roots = new HashSet<Node>(); foreach (var m in a.Modules) if (m.Root != null) roots.Add(m.Root);
        bool InModule(Node n) { for (Node? u = n; u != null && u != a; u = u.GetParent()) if (roots.Contains(u)) return true; return false; }
        void Add(Node n)
        {
            if (n is Light3D l && n is not DirectionalLight3D)
            {
                float range = l is OmniLight3D o ? o.OmniRange : l is SpotLight3D sp ? sp.SpotRange : 0;
                var c = l.LightColor;
                float power = l.LightEnergy * (c.R + c.G + c.B) / 3f;
                if (range > 0.5f && power > 0.05f)
                {
                    var lamp = new Lamp { L = l, At = l.GlobalPosition, Range = range, Power = power };
                    int x0 = Mathf.FloorToInt((lamp.At.X - range) / Cell), x1 = Mathf.FloorToInt((lamp.At.X + range) / Cell);
                    int z0 = Mathf.FloorToInt((lamp.At.Z - range) / Cell), z1 = Mathf.FloorToInt((lamp.At.Z + range) / Cell);
                    for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                    {
                        if (!_lamps.TryGetValue((x, z), out var list)) _lamps[(x, z)] = list = new List<Lamp>();
                        list.Add(lamp);
                    }
                }
            }
        }
        Walk(a.Facility, false);
        Walk(a, true);
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--lightlog") < 0) return;
        int n = 0; foreach (var v in _lamps.Values) n += v.Count;
        // how lit the walkable facility is (waypoints, at chest height): tells what "dark" means here
        var lv = new List<float>();
        try { foreach (var w in a.Facility.GetWaypointGraph(Space(a)).All) lv.Add(LightAt(a, w.G3 + Vector3.Up)); } catch { }
        lv.Sort();
        string pct = lv.Count == 0 ? "-" : string.Join(" ", new[] { 0.1f, 0.25f, 0.5f, 0.75f, 0.9f }.Select(q => $"p{q * 100:0}={lv[(int)(q * (lv.Count - 1))]:0.00}"));
        GD.Print($"AnnexWorld: {n} light-cell entries indexed; light at waypoints {pct}");
    }

    /// <summary>How lit a spot is: ~0 pitch dark, ~1 a lamp right overhead. Lights switched off or
    /// broken don't count.</summary>
    /// <summary>Where SCP-030's UV lamp is (the player carrying one), or null.</summary>
    public static Vector3? UvAt;

    /// <summary>Whether the lights are on round a spot, and so its sockets live (an annex room by its own lamps, streamed in or not).</summary>
    public static bool Mains(Annex a, Vector3 at)
    {
        var m = a.Modules.Find(x => x.Root != null && x.InsideLocal(x.L(at), 0.3f)); if (m == null) return LightAt(a, at) > 0.015f || LightAt(a, at + Vector3.Up) > 0.015f;
        foreach (var n in m.Root.FindChildren("*", "Light3D", true, false)) if (n is Light3D { Visible: true, LightEnergy: > 0.3f } l && (l.GetParent() as Node3D)?.Visible != false && l.GlobalPosition.DistanceTo(at) < 9) return true;
        return false;
    }

    public static float LightAt(Annex a, Vector3 at)
    {
        Index(a);
        float sum = 0;
        sum += 0.6f * AnnexUvLamp.On(at);
        if (UvAt is { } uv && uv.DistanceTo(at) < 4f) { float f = 1 - uv.DistanceTo(at) / 4f; sum += 0.8f * f * f; }
        if (!_lamps.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var list)) return sum;
        foreach (var l in list)
        {
            if (!GodotObject.IsInstanceValid(l.L) || !l.L.Visible || !ScpcbD.World.VisualStreamer.VisibleInTree(l.L)) continue;
            float d = l.At.DistanceTo(at);
            if (d >= l.Range) continue;
            float f = 1 - d / l.Range;
            sum += l.Power * f * f;
        }
        return sum;
    }

    /// <summary>Smashes the nearest light within r of 'at' (SCP-018). True if one went out.</summary>
    public static bool BreakLight(Annex a, Vector3 at, float r)
    {
        Index(a);
        if (!_lamps.TryGetValue((Mathf.FloorToInt(at.X / Cell), Mathf.FloorToInt(at.Z / Cell)), out var list)) return false;
        Lamp? best = null; float bd = r;
        foreach (var l in list) { if (!GodotObject.IsInstanceValid(l.L) || !l.L.Visible) continue; float d = l.At.DistanceTo(at); if (d < bd) { bd = d; best = l; } }
        if (best == null) return false;
        best.L.Visible = false;
        // its glowing sprite (CB light sprites sit beside the light in the room mesh)
        if (best.L.GetParent() is Node3D par)
            foreach (var ch in par.GetChildren())
                if (ch is Sprite3D s && s.GlobalPosition.DistanceTo(best.At) < 0.6f) s.Visible = false;
        Sfx.Play3D(best.L.GetParent() as Node3D ?? a, "SFX\\General\\GlassBreak.ogg", 12, 0.7f);
        return true;
    }

    // ---------------------------------------------------------------- moving

    static PhysicsDirectSpaceState3D Space(Annex a) => a.GetWorld3D().DirectSpaceState;

    /// <summary>Floor height under 'at' (within 3 m down, 1 m up), or at.Y.</summary>
    public static float Floor(Annex a, Vector3 at)
    {
        var sp = Space(a); bool any = Ray.Hit(sp, at + Vector3.Up * 1f, at + Vector3.Down * 3f, out var hit, out _, 1);
        if (any && hit.Y > at.Y - 1.2f) return hit.Y;
        // far down, or nothing at all: a hair's gap between two rooms' floors (under a door, mostly) if there's floor on two sides of it, a
        // foot away (SCP-200 sank through room2pipes' threshold and never got out, 2027-01-01)
        int beside = 0; float best = float.MinValue;
        foreach (var d in new[] { Vector3.Right, Vector3.Left, Vector3.Forward, Vector3.Back })
            if (Ray.Hit(sp, at + d * 0.3f + Vector3.Up * 1f, at + d * 0.3f + Vector3.Down * 1.2f, out var h, out _, 1)) { beside++; best = Mathf.Max(best, h.Y); }
        return beside >= 2 ? best : any ? hit.Y : at.Y;
    }

    /// <summary>One step of 'dist' from 'at' toward 'to', at knee height 'h': blocked by a wall or a
    /// shut door, it slides along it instead. Keeps the floor under it.</summary>
    public static Vector3 Step(Annex a, Vector3 at, Vector3 to, float dist, float h = 0.3f, float radius = 0.25f, Godot.Collections.Array<Rid>? skip = null)
    {
        var dir = new Vector3(to.X - at.X, 0, to.Z - at.Z);
        float len = dir.Length();
        if (len < 0.001f) return at;
        dir /= len;
        float step = Mathf.Min(dist, len);
        var space = Space(a);
        var from = at + Vector3.Up * h;
        if (Ray.Hit(space, from, from + dir * (step + radius), out _, out var n, 1 | DoorNode.DoorLayer, skip))
        {
            // a flight's high bottom step (half a metre in room106's): up it, where there are stairs
            if (WaypointGraph.Tight(at + Vector3.Up * 0.5f) && !Ray.Hits(space, at + Vector3.Up * 0.75f, at + Vector3.Up * 0.75f + dir * (step + radius), 1 | DoorNode.DoorLayer, skip)
                && Ray.Hit(space, at + dir * (radius + 0.05f) + Vector3.Up * 0.75f, at + dir * (radius + 0.05f) + Vector3.Down * 0.2f, out var tread, out _, 1)) return (at + dir * (radius + 0.05f)) with { Y = tread.Y };
            n.Y = 0;
            if (n.LengthSquared() < 0.01f) return at;
            n = n.Normalized();
            var slide = dir - n * dir.Dot(n);
            if (slide.LengthSquared() < 0.01f) return at;
            slide = slide.Normalized();
            if (Ray.Hits(space, from, from + slide * (step + radius), 1 | DoorNode.DoorLayer, skip)) return at;
            dir = slide;
        }
        var p = at + dir * step;
        p.Y = Floor(a, p); if (p.Y < at.Y - 1.2f && to.Y > p.Y + 1) p.Y = at.Y;   // (a seam in a landing, not a way down)
        return p;
    }

    /// <summary>A route over the facility's waypoints from 'from' to 'to' (global points, 'to'
    /// last); doors on the way must pass 'door' (e.g. open, for things that can't work a handle).
    /// Straight to 'to' when it's off the network (the annex) or close.</summary>
    /// <summary>Nothing solid on the straight walk between two points (at knee and at chest height).</summary>
    public static bool Clear(Annex a, Vector3 from, Vector3 to)
    {
        var space = Space(a);
        return !Ray.Hits(space, from + Vector3.Up * 0.3f, to with { Y = to.Y + 0.3f }, 1) && !Ray.Hits(space, from + Vector3.Up, to with { Y = to.Y + 1.0f }, 1);
    }

    static WaypointGraph? _wpOf; static int _wpN; static readonly Dictionary<(int, int), List<(Vector3 at, Waypoint w)>> _wpGrid = new();
    static Waypoint? NearClear(Annex a, WaypointGraph g, Vector3 p)
    {
        var near = new List<(float d, Waypoint w)>();
        // (from a 10 m grid of them: there are some 17,000, and they stand still)
        if (_wpOf != g || _wpN != g.All.Count)
        {
            _wpOf = g; _wpN = g.All.Count; _wpGrid.Clear();
            foreach (var w in g.All) { var c = (Mathf.FloorToInt(w.G3.X / 10), Mathf.FloorToInt(w.G3.Z / 10)); if (!_wpGrid.TryGetValue(c, out var l)) _wpGrid[c] = l = new(); l.Add((w.G3, w)); }
        }
        int gx = Mathf.FloorToInt(p.X / 10), gz = Mathf.FloorToInt(p.Z / 10);
        for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
            if (_wpGrid.TryGetValue((gx + i, gz + j), out var cell))
                foreach (var (at, w) in cell) { if (Mathf.Abs(at.Y - p.Y) > 3) continue; float d = at.DistanceSquaredTo(p); if (d < 100) near.Add((d + WaypointGraph.OffLevel(at.Y - p.Y), w)); }
        if (near.Count == 0) return null;
        near.Sort((x, y) => x.d.CompareTo(y.d));
        // on the same side of a chamber's walls as the thing itself, if there are any (someone in the corridor behind SCP-017's
        // cell had it searching the cell for the way to them)
        AnnexModule? In(Vector3 q) => a.Modules.Find(m => m.InsideLocal(m.L(q), 0f));
        var home = In(p); var same = near.Where(x => In(x.w.G3) == home).Take(6).ToList(); if (same.Count > 0) near = same;
        for (int i = 0; i < near.Count && i < 6; i++) if (near[i].d < 0.25f || Clear(a, p, near[i].w.G3 with { Y = p.Y })) return near[i].w;
        return near[0].w;
    }

    /// <summary>Somewhere it can really get to from 'from' (over the waypoints, through doors that pass 'door'), between 'min' and
    /// 'max' metres off by the way it walks: for an SCP out of its room with no one about, or no way to them. Null: shut in.</summary>
    public static Vector3? Somewhere(Annex a, Vector3 from, System.Func<DoorNode, bool> door, float min = 8, float max = 45)
    {
        WaypointGraph g;
        try { g = a.Facility.GetWaypointGraph(Space(a)); } catch { return null; }
        var s = NearClear(a, g, from);
        if (s == null) return null;
        Points(g); int gen = ++_gen, si = _no[s]; _open.Clear(); _stamp[si] = gen; _cost[si] = 0; _open.Enqueue(si, 0);
        var far = new List<Waypoint>(); var near = new List<Waypoint>();
        while (_open.Count > 0)
        {
            int u = _open.Dequeue(); if (_done[u] == gen) continue; _done[u] = gen; var w = _pts[u];
            float at = _cost[u] * K;
            if (at > max) break;
            if (at >= min) far.Add(w); else if (at > 2) near.Add(w);
            for (int i = 0; i < Waypoint.MaxLinks; i++)
            {
                var c = w.Connected[i];
                if (c == null || c.Door != null && a.Facility.DoorFor(c.Door) is { } dn && !door(dn)) continue;
                int v = Link(u, i, c); float nc = _cost[u] + w.Dist[i];
                if (_stamp[v] == gen && _cost[v] <= nc) continue;
                _stamp[v] = gen; _cost[v] = nc; _open.Enqueue(v, nc);
            }
        }
        // the corridors and the map's own rooms: not another SCP's chamber, nor back into its own
        bool Chamber(Waypoint w) => a.Modules.Any(m => m.InsideLocal(m.L(w.G3), 0.3f));
        far.RemoveAll(Chamber); near.RemoveAll(Chamber);
        var pick = far.Count > 0 ? far : near;
        return pick.Count == 0 ? null : pick[System.Random.Shared.Next(pick.Count)].G3;
    }

    // the points by number, and the searches' kept arrays (main thread only)
    static WaypointGraph? _ptsOf; static Waypoint[] _pts = System.Array.Empty<Waypoint>(); static readonly Dictionary<Waypoint, int> _no = new(); static int[] _links = System.Array.Empty<int>();
    static float[] _cost = System.Array.Empty<float>(); static int[] _par = System.Array.Empty<int>(), _stamp = System.Array.Empty<int>(), _done = System.Array.Empty<int>(); static int _gen; static readonly PriorityQueue<int, float> _open = new();
    static int Points(WaypointGraph g)
    {
        if (_ptsOf == g && _pts.Length == g.All.Count) return _pts.Length;
        _ptsOf = g; _pts = new Waypoint[g.All.Count]; _no.Clear(); int k = 0; foreach (var w in g.All) { _pts[k] = w; _no[w] = k++; }
        _cost = new float[k]; _par = new int[k]; _stamp = new int[k]; _done = new int[k]; _links = new int[k * Waypoint.MaxLinks]; System.Array.Fill(_links, -1); _gen = 0; return k;
    }
    static int Link(int u, int i, Waypoint c) { int x = u * Waypoint.MaxLinks + i, v = _links[x]; if (v < 0 || _pts[v] != c) _links[x] = v = _no[c]; return v; }

    /// <summary>--routecheck: every route against the search as it was before 2026-12-29.</summary>
    static readonly bool RouteCheck = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--routecheck") >= 0; static int _same, _other;
    static void CheckRoute(Annex a, Waypoint s, Waypoint e, Vector3 to, System.Func<DoorNode, bool> door, List<Vector3> got)
    {
        bool Pass(Waypoint w) => w.Door == null || a.Facility.DoorFor(w.Door) is not { } dn || door(dn);
        var cost = new Dictionary<Waypoint, float> { [s] = 0 }; var parent = new Dictionary<Waypoint, Waypoint>(); var open = new PriorityQueue<Waypoint, float>(); open.Enqueue(s, 0); var done = new HashSet<Waypoint>();
        while (open.Count > 0)
        {
            var w = open.Dequeue(); if (w == e) break; if (!done.Add(w)) continue;
            for (int i = 0; i < Waypoint.MaxLinks; i++) { var c = w.Connected[i]; if (c == null || !Pass(c)) continue; float nc = cost[w] + w.Dist[i]; if (cost.TryGetValue(c, out var old) && old <= nc) continue; cost[c] = nc; parent[c] = w; open.Enqueue(c, nc + c.G3.DistanceTo(e.G3) / K); }
        }
        var path = new List<Vector3> { to }; if (parent.ContainsKey(e)) for (var w = e; w != s; w = parent[w]) path.Insert(0, w.G3);
        if (path.SequenceEqual(got)) _same++; else _other++; if ((_same + _other) % 50 == 0 || _other > 0 && _other < 5) GD.Print($"[routecheck] {_same} the same, {_other} not");
    }

    /// <summary>The last Route found no way (it gives the straight line then).</summary>
    public static bool NoWay { get; private set; }

    public static List<Vector3> Route(Annex a, Vector3 from, Vector3 to, System.Func<DoorNode, bool> door, bool lifts = false)
    {
        NoWay = false;
        var straight = new List<Vector3> { to };
        // close and nothing in the way: straight there. A rail, a pit edge or a wall between them (HCZ catwalks, user
        // 2026-12-16: 060-Alpha stuck against the guard rails) goes over the waypoints like any long walk
        if (from.DistanceTo(to) < 5 && Clear(a, from, to)) return straight;
        WaypointGraph g;
        try { g = a.Facility.GetWaypointGraph(Space(a)); } catch { return straight; }
        if (g.All.Count == 0) return straight;
        // it sets out from a point it can walk straight to: the nearest of all can be behind a wall (just outside its own front
        // door SCP-019-2 turned back in for good; user 2026-12-27), and the same at the far end
        var s = NearClear(a, g, from); var e = NearClear(a, g, to);
        if (s == null || e == null) { NoWay = true; return straight; }
        if (s == e) return straight;
        int n = Points(g);
        bool Pass(Waypoint w) => w.Door == null || a.Facility.DoorFor(w.Door) is not { } dn || door(dn);
        // each point once, and as many as the map has (a flat 4000 ran out on the bigger maps, 3900-4500 points: no route to
        // anywhere far, and SCP-070 flew straight at the wall instead; user 2026-12-25)
        // (kept arrays by the points' numbers: tables made anew for some 17,000 points each time were most of what a loose SCP cost)
        int gen = ++_gen; int si = _no[s], ei = _no[e]; _open.Clear();
        _stamp[si] = gen; _cost[si] = 0; _par[si] = -1; _open.Enqueue(si, 0); bool found = false;
        while (_open.Count > 0)
        {
            int u = _open.Dequeue();
            if (u == ei) { found = true; break; }
            if (_done[u] == gen) continue; _done[u] = gen;
            var w = _pts[u];
            for (int i = 0; i < Waypoint.MaxLinks; i++)
            {
                var c = w.Connected[i];
                if (c == null || !Pass(c) || c.Lift != null && (!lifts || !Shafts.Works(c.Lift))) continue;
                int v = Link(u, i, c);
                float nc = _cost[u] + w.Dist[i];
                if (_stamp[v] == gen && _cost[v] <= nc) continue;
                _stamp[v] = gen; _cost[v] = nc; _par[v] = u;
                _open.Enqueue(v, nc + Shafts.Apart(c.B, e.B));
            }
        }
        if (!found) { NoWay = true; return straight; }
        var path = new List<Vector3> { to };
        for (int v = ei; v != si; v = _par[v]) path.Add(_pts[v].G3);
        path.Reverse();
        if (RouteCheck) CheckRoute(a, s, e, to, door, path);
        return path;
    }

    /// <summary>Something that walks the facility after a goal: re-plans every couple of seconds or
    /// when the goal moves away, follows the points, slides along walls between them.</summary>
    public sealed class Walker
    {
        public List<Vector3> Path = new();
        /// <summary>Its last search found no way to the goal: it would only run at the wall in between.</summary>
        public bool NoWay;
        float _replan;
        Vector3 _planned;
        public System.Func<DoorNode, bool> Door = d => d.Open;
        /// <summary>Solid things that don't stop this one (SCP-070's own chains).</summary>
        public Godot.Collections.Array<Rid>? Skip;

        /// <summary>Held up at a door frame or a post it can't slide past, it steps to one side for a moment (SCP-070, SCP-058).</summary>
        public bool Sidestep;
        /// <summary>It works a lift (the humanoid ones); the rest take the stairs.</summary>
        public bool Lifts;
        float _held, _side; Vector3 _sideDir;
        /// <summary>It has hands and knows a button: it opens the plain doors on its way, as SCP-049 does (hostile, humanoid SCPs; user 2027-01-01).
        /// Cards, codes and locks still stop it. The rest go only through open doors, or have a way of their own.</summary>
        public bool Buttons { get => _buttons; init { _buttons = value; if (value) Door = ForHands; } }
        readonly bool _buttons; float _press;
        public static readonly System.Func<DoorNode, bool> ForHands = d => d.Open || d.ByButton;
        void Press(Annex a, Vector3 at, float ft)
        {
            if ((_press -= ft) > 0 || Path.Count == 0) return; _press = 10;
            foreach (var d in AnnexAble.NearDoors(a, at, 1.5f))
            {
                if (d.Open || !d.ByButton || Mathf.Abs(d.GlobalPosition.Y - at.Y) > 1.5f) continue;
                Vector2 p = new(d.GlobalPosition.X, d.GlobalPosition.Z), f = new(at.X, at.Z), g = new(Path[0].X, Path[0].Z); if (p.DistanceTo(f) > 1.3f) continue;
                bool on = p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, f, g)) < 0.7f || Path.Count > 1 && p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, g, new Vector2(Path[1].X, Path[1].Z))) < 0.7f;
                if (on) { d.Use(null, false); _press = 70; return; }
            }
        }

        /// <summary>Moves 'at' toward 'goal' by 'dist' metres. 'canStep' may veto a step (017: into light).</summary>
        bool _failed;
        public Vector3 Advance(Annex a, Vector3 at, Vector3 goal, float dist, float ft, System.Func<Vector3, bool>? canStep = null)
        {
            if (Shafts.All.Count > 0)
            {
                if (Shafts.Carried(at) is { } went) at = went; else if (Shafts.Settle(at) is { } half) at = half;
                if (Path.Count > 0) { if (Lifts && Shafts.Holds(at, Path[0])) return at; if (Shafts.Twin(at, Path[0]) is { } tw) Path[0] = tw; }
            }
            _replan -= ft;
            // a failed search (no way through: an empty path) waits a second before it's tried again: it was re-run every
            // tick - each a whole route search - for every annex SCP whose goal was cut off (stress test 2026-12-18)
            // (one that sidesteps keeps to its way while it gets on along it: between two about as long it turned back every two
            // seconds, for good; 2026-12-25)
            if (_replan <= 0 && Sidestep && _replan > -70 * 20 && Path.Count > 1 && _held <= 0 && _side <= 0 && _planned.DistanceTo(goal) <= 3) { }
            else if (_replan <= 0 || Path.Count == 0 && !_failed || _planned.DistanceTo(goal) > 3)
            {
                _planned = goal;
                Path = Route(a, at, goal, Door, Lifts); NoWay = AnnexWorld.NoWay;
                _failed = Path.Count == 0;
                _replan = _failed ? 70 : 70 * 2;
            }
            while (Path.Count > 1 && new Vector2(Path[0].X - at.X, Path[0].Z - at.Z).Length() < 0.6f) { Path.RemoveAt(0); if (Shafts.Twin(at, Path[0]) is { } tn) Path[0] = tn; }
            if (Path.Count == 0) return at;
            if (_buttons && dist > 0) Press(a, at, ft);
            var next = Step(a, at, Path[0], dist, skip: Skip);
            if (Sidestep && dist > 0.001f)
            {
                if (_side > 0) { _side -= ft; var sd = Step(a, at, at + _sideDir, dist, skip: Skip); if (sd.DistanceTo(at) > dist * 0.3f) next = sd; else _side = 0; }
                else if (new Vector2(next.X - at.X, next.Z - at.Z).Length() > dist * 0.3f) _held = Mathf.Max(0, _held - ft);
                else if ((_held += ft) > 14)
                {
                    // the nearest open direction to the way it's going: half a metre that way, and on
                    var dir = (Path[0] - at) with { Y = 0 };
                    dir = dir.LengthSquared() > 1e-4f ? dir.Normalized() : Vector3.Forward;
                    foreach (float deg in new[] { 50f, -50f, 80f, -80f, 110f, -110f, 145f, -145f })
                    {
                        var sd = dir.Rotated(Vector3.Up, Mathf.DegToRad(deg));
                        if (Space(a).CastHits(Ray.Q(at + Vector3.Up * 0.3f, at + Vector3.Up * 0.3f + sd * 0.8f, 1 | DoorNode.DoorLayer, Skip))) continue;
                        _sideDir = sd; _side = 0.5f / dist * ft; _held = 0; break;
                    }
                }
            }
            if (canStep != null && !canStep(next)) return at;
            return next;
        }
    }

    /// <summary>The next point on the way in or out of a module's room (or past its inner door, at x,z), for something heading for
    /// 'goal': its own front door and inner door are no part of the waypoint net. Just 'goal' when there's nothing to go round.</summary>
    public static Vector3 Via(AnnexModule m, Vector3 at, Vector3 goal, Vector2? inner = null)
    {
        var a = m.L(at); var g = m.L(goal); bool aIn = m.InsideLocal(a), gIn = m.InsideLocal(g);
        bool aBack = aIn && inner is { } i0 && a.Z > i0.Y, gBack = gIn && inner is { } i1 && g.Z > i1.Y;
        Vector3 Thru(Vector2 d, bool toBack) => Mathf.Abs(a.X - d.X) < 0.35f && Mathf.Abs(a.Z - d.Y) < 1.4f ? new Vector3(d.X, a.Y, d.Y + (toBack ? 1.2f : -1.2f)) : new Vector3(d.X, a.Y, d.Y + (toBack ? -1f : 1f));
        if (aBack != gBack && inner is { } d && (aBack || aIn)) return m.W(Thru(d, gBack));
        if (aIn && !gIn) return m.W(Thru(Vector2.Zero, false));
        if (!aIn && gIn && new Vector2(a.X, a.Z).Length() < 9) return m.W(Thru(Vector2.Zero, true));
        return goal;
    }

    /// <summary>The map room at 'at', or failing that (an annex hall, a module) the nearest one within 'max' metres.</summary>
    public static ScpcbD.Sim.Map.RoomInstance? NearestRoom(Annex a, Vector3 at, float max = 20)
    {
        if (a.Facility.RoomAt(at) is { } r) return r;
        ScpcbD.Sim.Map.RoomInstance? best = null; float bd = max;
        foreach (var o in a.Facility.Layout.Rooms)
        {
            var c = new Vector3(o.X * K, o.Y * K, -o.Z * K);
            if (Mathf.Abs(c.Y - at.Y) > 3) continue;
            float d = new Vector2(c.X - at.X, c.Z - at.Z).Length();
            if (d < bd) { bd = d; best = o; }
        }
        return best;
    }

    // ---------------------------------------------------------------- module doors

    /// <summary>Just inside a module's front door (local).</summary>
    public static readonly Vector3 DoorInside = new(0, 0, 0.9f);
    /// <summary>Just outside it (local).</summary>
    public static readonly Vector3 DoorOutside = new(0, 0, -1.3f);

    /// <summary>Whether the module's front door is open (things that can't work doors need that).</summary>
    public static bool FrontOpen(AnnexModule m) => m.Entrance == null || m.Entrance.Open;
}
