using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>A navigation point (CB WayPoints). Position in Blitz world units.</summary>
public sealed class Waypoint
{
    public Vector3 B;
    public RoomInstance? Room;
    public DoorInstance? Door;
    /// <summary>An approach point beside this door (added in front of and behind every doorway).</summary>
    public DoorInstance? Approach;
    /// <summary>Links: CB had five; eight (user 2026-12-11) so a door between two dense SCP-room grids keeps
    /// room for both sides (with five, one side's points filled a door and the far side was cut off).</summary>
    public const int MaxLinks = 8;
    public readonly Waypoint?[] Connected = new Waypoint?[MaxLinks];
    public readonly float[] Dist = new float[MaxLinks];
    public int State;
    /// <summary>A floor point sampled in an SCP room (annex hall or module).</summary>
    public bool Annex;
    /// <summary>On a shaft's stairs or in its car (Shafts.AddPoints), and whose car.</summary>
    public bool Stair; public ShaftPlacement? Lift; public Waypoint? Twin;
    /// <summary>Index in WaypointGraph.All (set by the NPC route planner's index).</summary>
    public int Id = -1;
    public float F, G, H;
    public Waypoint? Parent;
    public Vector3 G3 => new(B.X * Units.BlitzToMeters, B.Y * Units.BlitzToMeters, -B.Z * Units.BlitzToMeters);
}

/// <summary>
/// CB's waypoint network: room waypoints in creation order (FillRoom's own CreateWaypoint calls,
/// then the mesh's), then one 0.18 units above every door frame that doesn't disable it, linked by
/// InitWayPoints (same room or a door, under 7 units apart, in sight with doors hidden, at most
/// five links each), searched by FindPath's A*.
/// </summary>
public sealed partial class WaypointGraph
{
    public readonly List<Waypoint> All = new();
    const float K = Units.BlitzToMeters;

    public static WaypointGraph Build(Facility f, PhysicsDirectSpaceState3D space)
    {
        if (f.MapKey != "" && f.MapKey == _keptKey && FromKept(f) is { } had) { if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--keptcheck") >= 0) CheckKept(had, BuildNew(f, space)); return had; }
        var g = BuildNew(f, space); Keep(g, f); return g;
    }

    // ---- the last map's network, for a reload of it (its links are thousands of rays at the same walls: 0.8 s)
    static string _keptKey = ""; static (Vector3 b, int room, int door, int approach, bool annex, int[] to, float[] dist)[] _kept = System.Array.Empty<(Vector3, int, int, int, bool, int[], float[])>();

    static (bool stair, int lift)[] _keptStair = System.Array.Empty<(bool, int)>();
    static void Keep(WaypointGraph g, Facility f)
    {
        _keptKey = ""; if (f.MapKey == "") return;
        var rooms = new Dictionary<RoomInstance, int>(); for (int i = 0; i < f.Layout.Rooms.Count; i++) rooms[f.Layout.Rooms[i]] = i;
        var doors = new Dictionary<DoorInstance, int>(); for (int i = 0; i < f.Layout.Doors.Count; i++) doors[f.Layout.Doors[i]] = i;
        var at = new Dictionary<Waypoint, int>(); for (int i = 0; i < g.All.Count; i++) at[g.All[i]] = i;
        var k = new (Vector3, int, int, int, bool, int[], float[])[g.All.Count];
        for (int i = 0; i < k.Length; i++)
        {
            var w = g.All[i]; var to = new int[Waypoint.MaxLinks];
            for (int j = 0; j < to.Length; j++) if (w.Connected[j] is not { } c) to[j] = -1; else if (at.TryGetValue(c, out int n)) to[j] = n; else return;
            int R(RoomInstance? r) => r == null ? -1 : rooms.GetValueOrDefault(r, -2); int D(DoorInstance? d) => d == null ? -1 : doors.GetValueOrDefault(d, -2);
            k[i] = (w.B, R(w.Room), D(w.Door), D(w.Approach), w.Annex, to, (float[])w.Dist.Clone()); if (k[i].Item2 == -2 || k[i].Item3 == -2 || k[i].Item4 == -2) return;
        }
        _keptStair = g.All.Select(w => (w.Stair, w.Lift == null ? -1 : f.Layout.Shafts.IndexOf(w.Lift))).ToArray();
        _kept = k; _keptKey = f.MapKey;
    }

    static WaypointGraph? FromKept(Facility f)
    {
        var g = new WaypointGraph(); var rs = f.Layout.Rooms; var ds = f.Layout.Doors;
        foreach (var k in _kept)
        {
            if (k.room >= rs.Count || k.door >= ds.Count || k.approach >= ds.Count) return null;
            var w = new Waypoint { B = k.b, Room = k.room < 0 ? null : rs[k.room], Door = k.door < 0 ? null : ds[k.door], Approach = k.approach < 0 ? null : ds[k.approach], Annex = k.annex };
            k.dist.CopyTo(w.Dist, 0); g.All.Add(w);
        }
        for (int i = 0; i < _kept.Length; i++) for (int j = 0; j < Waypoint.MaxLinks; j++) if (_kept[i].to[j] is >= 0 and var n) g.All[i].Connected[j] = g.All[n];
        for (int i = 0; i < _kept.Length; i++) { g.All[i].Stair = _keptStair[i].stair; if (_keptStair[i].lift >= 0) g.All[i].Lift = f.Layout.Shafts[_keptStair[i].lift]; else if (g.All[i].Stair) g.All[i].Twin = Shafts.TwinOf(f, g.All[i]); }
        return g;
    }

    /// <summary>--keptcheck: the kept network against one worked out again.</summary>
    static void CheckKept(WaypointGraph a, WaypointGraph b)
    {
        int bad = System.Math.Abs(a.All.Count - b.All.Count), n = System.Math.Min(a.All.Count, b.All.Count);
        var ia = new Dictionary<Waypoint, int>(); var ib = new Dictionary<Waypoint, int>(); for (int i = 0; i < a.All.Count; i++) ia[a.All[i]] = i; for (int i = 0; i < b.All.Count; i++) ib[b.All[i]] = i;
        for (int i = 0; i < n; i++)
        {
            var p = a.All[i]; var q = b.All[i]; bool same = p.B.DistanceTo(q.B) < 0.001f && p.Room == q.Room && p.Door == q.Door && p.Approach == q.Approach && p.Annex == q.Annex;
            for (int j = 0; j < Waypoint.MaxLinks && same; j++) same = (p.Connected[j] is { } c ? ia[c] : -1) == (q.Connected[j] is { } d ? ib[d] : -1);
            if (!same && bad++ < 5) GD.Print($"[kept] point {i} differs: {p.B} in {p.Room?.Template.Name} / {q.B} in {q.Room?.Template.Name}");
        }
        GD.Print($"[kept] waypoints {n}, {bad} differ");
    }

    /// <summary>--bodycheck: solid things the physics engine hasn't got where they are yet (added at the map's middle, then moved): the network would be worked out round where they aren't.</summary>
    static void BodyCheck(Facility f)
    {
        int n = 0, off = 0; var todo = new Stack<Node>(); todo.Push(f.GetParent());
        while (todo.Count > 0)
        {
            var q = todo.Pop(); foreach (var c in q.GetChildren()) todo.Push(c);
            if (q is not StaticBody3D b || (b.CollisionLayer & 1) == 0) continue; n++;
            var at = PhysicsServer3D.BodyGetState(b.GetRid(), PhysicsServer3D.BodyState.Transform).AsTransform3D();
            if (at.Origin.DistanceTo(b.GlobalPosition) < 0.02f) continue;
            if (off++ < 30) GD.Print($"[body] {b.GetPath()} is at {b.GlobalPosition:0.0}, physics has it at {at.Origin:0.0}: {string.Join(" ", b.GetChildren().OfType<CollisionShape3D>().Take(3).Select(s => s.Shape is BoxShape3D x ? x.Size.ToString() : s.Shape?.GetType().Name))}");
        }
        GD.Print($"[body] {n} solid things, {off} not where physics has them");
    }

    static WaypointGraph BuildNew(Facility f, PhysicsDirectSpaceState3D space)
    {
        var g = new WaypointGraph();
        _tight.Clear(); _narrow.Clear();
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--bodycheck") >= 0) BodyCheck(f);
        foreach (var r in f.Layout.Rooms)
        {
            foreach (var w in r.Waypoints) g.All.Add(new Waypoint { B = new Vector3(w.X, w.Y, w.Z), Room = r });
            if (f.RoomNodes.TryGetValue(r, out var node) && node.GetNodeOrNull<Node3D>("Entities") is { } ents)
                foreach (var c in ents.GetChildren())
                    if (c is Node3D m && m.HasMeta(Sn.Of("kind")) && (string)m.GetMeta(Sn.Of("kind")) == "waypoint")
                    {
                        var gp = node.Transform * (ents.Transform * m.Position);
                        g.All.Add(new Waypoint { B = new Vector3(gp.X, gp.Y, -gp.Z) / K, Room = r });
                    }
        }
        foreach (var r in f.Layout.Rooms) if (r.Template.Name == Servers) g.PlaceServers(r);
        using (ScpcbD.Core.LoadProf.T("WG.AnnexPoints")) AddAnnexPoints(g, f, space);
        var __dp = ScpcbD.Core.LoadProf.T("WG.DoorPoints");
        foreach (var d in f.Layout.Doors)
        {
            var room = d.Room;
            if (room == null)
            {
                float best = 30;
                foreach (var r in f.Layout.Rooms)
                {
                    float x = Mathf.Abs(r.X - d.X), z = Mathf.Abs(r.Z - d.Z);
                    if (x < 20 && z < 20 && x * x + z * z < best) { best = x * x + z * z; room = r; }
                }
            }
            if (d.DisableWaypoint) continue;
            float dx = d.X, dz = d.Z;
            g.All.Add(new Waypoint { B = new Vector3(dx, d.Y + 0.18f, dz), Room = room, Door = d });
            // approach points in front of and behind the doorway (not in CB): NPCs line up with the
            // door before going through instead of cutting across its frame (user report 2026-12-09:
            // room2gw_b has no waypoints of its own, so NPCs walked door to door into the wall corners)
            var along = MapGenerator.RotY(new System.Numerics.Vector3(0, 0, 0.62f), d.Angle);
            foreach (float side in new[] { 1f, -1f })
            {
                var at = new Vector3(dx + along.X * side, d.Y + 0.18f, dz + along.Z * side);
                var from = new Vector3(dx, d.Y + 0.18f, dz) * new Vector3(K, K, -K);
                var to = at * new Vector3(K, K, -K);
                if (space.CastHits(ScpcbD.Core.Ray.Q(from, to + (to - from).Normalized() * 0.4f, 1))) continue; // a wall right there
                RoomInstance? ar = null; float abest = 99;
                foreach (var r in f.Layout.Rooms)
                {
                    float x = Mathf.Abs(r.X - at.X), z = Mathf.Abs(r.Z - at.Z);
                    if (x < 4.2f && z < 4.2f && Mathf.Abs(r.Y - at.Y) < 3 && x + z < abest) { abest = x + z; ar = r; }
                }
                // inside an SCP room (a module's door, an airlock's): one of its points, so it joins that room's grid
                RoomInstance? inAnnex = null;
                foreach (var r in f.Layout.Rooms)
                    if (MapGenerator.IsAnnex(r.Template) && at.X > r.MinX - 0.1f && at.X < r.MaxX + 0.1f && at.Z > r.MinZ - 0.1f && at.Z < r.MaxZ + 0.1f) { inAnnex = r; break; }
                g.All.Add(new Waypoint { B = at, Room = inAnnex ?? ar ?? room, Approach = d, Annex = inAnnex != null });
            }
        }
        __dp.Dispose();
        using (ScpcbD.Core.LoadProf.T("WG.Link")) g.Link(space);
        foreach (var r in f.Layout.Rooms) if (r.Template.Name == Servers) g.LinkServers(r);
        foreach (var r in f.Layout.Rooms) if (HallRoomSpecs.Is(r.Template.Name) && HallRoomSpecs.IsCatwalk(r.Template.Name) && f.RoomNodes.TryGetValue(r, out var cw)) g.AddCatwalk(r, cw.GlobalTransform);
        using (ScpcbD.Core.LoadProf.T("WG.Narrow")) g.FindNarrow(space);
        Shafts.AddPoints(g, f);
        return g;
    }

    /// <summary>
    /// The SCP rooms (annex halls and modules) have no waypoints of their own (user 2026-12-11: "npc pathing
    /// breaks once it enters a new scp room"): walkable floor points sampled over each one's footprint every
    /// 1.5 units (3 m), kept where there's floor near ground level, headroom and body room. Linked to each
    /// other across annex rooms by sight with the annex's doors as they stand (a shut module door is no way
    /// through), and to the CB door between a hall and its CB room like any room's points.
    /// </summary>
    static void AddAnnexPoints(WaypointGraph g, Facility f, PhysicsDirectSpaceState3D space)
    {
        var body = new SphereShape3D { Radius = 0.42f };
        var q = new PhysicsShapeQueryParameters3D { Shape = body, CollisionMask = 1 };
        int added = 0;
        foreach (var r in f.Layout.Rooms)
        {
            bool hub = TramHubSpecs.Is(r.Template.Name);   // a tram hub's cells: sampled like an annex hall's (no .rmesh points)
            if ((!MapGenerator.IsAnnex(r.Template) && !hub) || (!hub && (r.MaxX <= r.MinX || r.MaxZ <= r.MinZ))) continue;
            const float step = 1.5f;
            // a hall: its whole 8-unit cell (its extents are the corridor's middle only, which left the stretch
            // joining the next cell without points - the chain of halls broke there); a module: its footprint
            float x0 = r.MinX, x1 = r.MaxX, z0 = r.MinZ, z1 = r.MaxZ;
            if (r.Template.Name == MapGenerator.HallName || hub) { x0 = r.X - 4; x1 = r.X + 4; z0 = r.Z - 4; z1 = r.Z + 4; }
            for (float x = x0 + 0.25f; x < x1; x += step)
                for (float z = z0 + 0.25f; z < z1; z += step)
                {
                    var top = new Vector3(x, 1.2f, z) * new Vector3(K, K, -K);
                    var hit = space.Cast(ScpcbD.Core.Ray.Q(top, top + Vector3.Down * 3.4f, 1));
                    if (hit.Count == 0) continue;
                    var fl = (Vector3)hit["position"];
                    if (Mathf.Abs(fl.Y) > 1.0f || ((Vector3)hit["normal"]).Y < 0.8f) continue;   // only floors near ground level
                    if (space.CastHits(ScpcbD.Core.Ray.Q(fl + Vector3.Up * 0.1f, fl + Vector3.Up * 1.9f, 1))) continue;   // under something
                    q.Transform = new Transform3D(Basis.Identity, fl + Vector3.Up * 0.95f);
                    if (space.IntersectShape(q, 1).Count > 0) continue;   // in a prop or a wall
                    g.All.Add(new Waypoint { B = new Vector3(fl.X / K, fl.Y / K + 0.18f, -fl.Z / K), Room = r, Annex = true });
                    added++;
                }
        }
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--navlog") >= 0) GD.Print($"waypoints: {added} annex floor points");
    }

    void Link(PhysicsDirectSpaceState3D space)
    {
        // Spatial hash of waypoints (4-unit cells) for the 0.2-radius blocking test.
        var cells = new Dictionary<(int, int), List<Waypoint>>();
        (int, int) Cell(Vector3 b) => ((int)Mathf.Floor(b.X / 4f), (int)Mathf.Floor(b.Z / 4f));
        foreach (var w in All) { var c = Cell(w.B); if (!cells.TryGetValue(c, out var l)) cells[c] = l = new(); l.Add(w); }

        bool BlockedByWaypoint(Waypoint a, Waypoint b)
        {
            var (ax, az) = Cell(a.B); var (bx, bz) = Cell(b.B);
            for (int cx = Mathf.Min(ax, bx) - 1; cx <= Mathf.Max(ax, bx) + 1; cx++)
                for (int cz = Mathf.Min(az, bz) - 1; cz <= Mathf.Max(az, bz) + 1; cz++)
                {
                    if (!cells.TryGetValue((cx, cz), out var l)) continue;
                    foreach (var c in l)
                    {
                        if (c == a || c == b || c.Annex) continue;   // the SCP rooms' dense grid points don't block (one 0.2 from a door's approach cut the module off)
                        var ab = b.B - a.B; float len2 = ab.LengthSquared();
                        float t = len2 > 0 ? Mathf.Clamp((c.B - a.B).Dot(ab) / len2, 0, 1) : 0;
                        if ((a.B + ab * t).DistanceTo(c.B) < 0.2f && t > 0 && t < 1) return true;
                    }
                }
            return false;
        }

        // pairs within 7 units only (perf 2026-12-16: every pair of ~4,500 points was 10M tests): a 7-unit grid, each
        // point's later neighbours from its 3x3 cells in index order, so links fill their slots just as before
        var near7 = new Dictionary<(int, int), List<int>>();
        (int, int) Cell7(Vector3 b) => ((int)Mathf.Floor(b.X / 7f), (int)Mathf.Floor(b.Z / 7f));
        for (int i = 0; i < All.Count; i++) { var c = Cell7(All[i].B); if (!near7.TryGetValue(c, out var l)) near7[c] = l = new(); l.Add(i); }
        var later = new List<int>();
        for (int i = 0; i < All.Count; i++)
        {
            var w = All[i];
            later.Clear();
            var (c7x, c7z) = Cell7(w.B);
            for (int ox = -1; ox <= 1; ox++) for (int oz = -1; oz <= 1; oz++)
                if (near7.TryGetValue((c7x + ox, c7z + oz), out var l)) foreach (int j0 in l) if (j0 > i) later.Add(j0);
            later.Sort();
            foreach (int j in later)
            {
                var w2 = All[j];
                bool approachPair = (w.Approach != null && (w2.Door == w.Approach || w2.Approach == w.Approach)) || (w2.Approach != null && w.Door == w2.Approach);
                bool annexPair = w.Annex && w2.Annex;
                // an approach point joins the CB points in sight too, whichever room they're filed under (navreach 2026-12-15: the
                // point outside SCP-067's door was filed under room3_3 by its centre and linked to nothing but the door)
                bool approachOut = (w.Approach != null && !w.Annex && !w2.Annex) || (w2.Approach != null && !w2.Annex && !w.Annex);
                if (!(w.Room == w2.Room || annexPair || w.Door != null || w2.Door != null || approachPair || approachOut)) continue;
                float dist = w.B.DistanceTo(w2.B);
                if (dist >= 7.0f) continue;
                // an SCP room's grid point: to its four neighbours only, and to a door only from close by (else a
                // door's links all went to one side's many points within 7 units)
                if ((w.Annex && w2.Door != null || w2.Annex && w.Door != null) && dist > 2.2f) continue;
                if (annexPair && w.Door == null && w2.Door == null && (dist > (w.Approach != null || w2.Approach != null ? 3.5f : 1.6f) || space.CastHits(ScpcbD.Core.Ray.Q(w.G3, w2.G3, 1 | DoorNode.DoorLayer)))) continue;   // grid neighbours only (and diagonals), not through a shut annex door
                // EntityVisible with doors hidden: rooms/props (layer 1) and other waypoints block.
                var q = ScpcbD.Core.Ray.Q(w.G3, w2.G3, 1);
                // up or down a flight of stairs the floor-level line runs into the steps: a link still, if a body's
                // height above it is clear and there's floor under it all the way (room2sl's monitoring room: user
                // 2026-12-14 "npcs cannot path to the lever")
                if (space.CastHits(q) && !(Mathf.Abs(w.G3.Y - w2.G3.Y) > 0.4f && StairLink(space, w.G3, w2.G3))) continue;
                if (!OldAir && !w.Annex && !w2.Annex && Mathf.Abs(w.G3.Y - w2.G3.Y) > 0.7f && OverNothing(space, w.G3, w2.G3)) continue;
                // a link through a doorway must be wide enough for a body, not just a line: two more
                // rays half a body-width to each side (else a diagonal clips the frame)
                if ((w.Door != null || w2.Door != null) && !approachPair && !Wide(space, w.G3, w2.G3)) continue;
                if (BlockedByWaypoint(w, w2)) continue;
                for (int k = 0; k < Waypoint.MaxLinks; k++) if (w.Connected[k] == null) { w.Connected[k] = w2; w.Dist[k] = dist; break; }
                for (int k = 0; k < Waypoint.MaxLinks; k++) if (w2.Connected[k] == null) { w2.Connected[k] = w; w2.Dist[k] = dist; break; }
            }
        }
        // a door's outside approach point left with nothing but its door (an SCP room on the spare arm of a CB corridor
        // room, whose own points are further than 7 units off: SCP-067 in seed a1, navreach 2026-12-15): linked to the
        // nearest CB point it can see with room for a body, up to 16 units off, so the room isn't cut off
        int bridged = 0;
        var added = new List<Waypoint>();
        foreach (var w in All)
        {
            if (w.Approach == null || w.Annex) continue;
            int n = 0; foreach (var c in w.Connected) if (c != null && c.Door == null) n++;
            if (n > 0) continue;
            Waypoint? best = null; float bd = 16f;
            foreach (var w2 in All)
            {
                if (w2 == w || w2.Annex || w2.Door == w.Approach || w2.Approach == w.Approach || w2.Room != null && MapGenerator.IsAnnex(w2.Room.Template)) continue;
                float dist = w.B.DistanceTo(w2.B);
                if (dist >= bd || Mathf.Abs(w.B.Y - w2.B.Y) > 1f) continue;
                var up = Vector3.Up * 0.45f;
                if (space.CastHits(ScpcbD.Core.Ray.Q(w.G3 + up, w2.G3 + up, 1)) || !Wide(space, w.G3 + up, w2.G3 + up, 0.25f)) continue;
                int free = 0; foreach (var c in w2.Connected) if (c == null) free++;
                if (free == 0) continue;
                best = w2; bd = dist;
            }
            if (best == null && WalkOut(space, w) is { } made) { added.Add(made); bridged++; continue; }
            if (best == null)
            {
                if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--navlog") >= 0)
                {
                    int near = 0, ray = 0, wide = 0, full = 0, yy = 0;
                    foreach (var w2 in All)
                    {
                        if (w2 == w || w2.Annex || w2.Door == w.Approach || w2.Approach == w.Approach || w.B.DistanceTo(w2.B) >= 16f) continue;
                        near++;
                        if (Mathf.Abs(w.B.Y - w2.B.Y) > 1f) { yy++; continue; }
                        if (space.CastHits(ScpcbD.Core.Ray.Q(w.G3, w2.G3, 1))) { ray++; continue; }
                        if (!Wide(space, w.G3, w2.G3)) { wide++; continue; }
                        full++;
                    }
                    GD.Print($"waypoints: approach of door #{w.Approach.Index} ({w.Room?.Template.Name}) unbridged: {near} near, {yy} other floor, {ray} walled, {wide} narrow, {full} full");
                }
                continue;
            }
            for (int k = 0; k < Waypoint.MaxLinks; k++) if (w.Connected[k] == null) { w.Connected[k] = best; w.Dist[k] = bd; break; }
            for (int k = 0; k < Waypoint.MaxLinks; k++) if (best.Connected[k] == null) { best.Connected[k] = w; best.Dist[k] = bd; break; }
            bridged++;
        }
        All.AddRange(added);
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--navlog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--navreach") >= 0) GD.Print($"waypoints: {bridged} door approach points bridged to the corridor ({added.Count} new points)");
    }

    /// <summary>From an orphaned approach point, straight out from its door (0.5 units a step, up to 8, while a body
    /// fits): the first spot that sees a CB point within 7 units gets a new waypoint linking the two.</summary>
    Waypoint? WalkOut(PhysicsDirectSpaceState3D space, Waypoint w)
    {
        var door = w.Approach!;
        var dir = new Vector3(w.B.X - door.X, 0, w.B.Z - door.Z);
        if (dir.LengthSquared() < 1e-4f) return null;
        dir = dir.Normalized();
        var up = Vector3.Up * 0.45f;
        var prev = w.B;
        for (float t = 0.5f; t <= 8f; t += 0.5f)
        {
            var b = w.B + dir * t;
            var g = new Vector3(b.X * K, b.Y * K, -b.Z * K);
            var pg = new Vector3(prev.X * K, prev.Y * K, -prev.Z * K);
            if (space.CastHits(ScpcbD.Core.Ray.Q(pg + up, g + up, 1))) return null;   // a wall: give up
            prev = b;
            foreach (var w2 in All)
            {
                if (w2 == w || w2.Annex || w2.Approach == door || w2.Door == door || w2.Room != null && MapGenerator.IsAnnex(w2.Room.Template)) continue;
                float dist = b.DistanceTo(w2.B);
                if (dist >= 7f || Mathf.Abs(b.Y - w2.B.Y) > 1f) continue;
                if (space.CastHits(ScpcbD.Core.Ray.Q(g + up, w2.G3 + up, 1)) || !Wide(space, g + up, w2.G3 + up, 0.25f)) continue;
                int free = 0; foreach (var c in w2.Connected) if (c == null) free++;
                if (free == 0) continue;
                var nw = new Waypoint { B = b, Room = w.Room };
                nw.Connected[0] = w; nw.Dist[0] = t; nw.Connected[1] = w2; nw.Dist[1] = dist;
                for (int k = 0; k < Waypoint.MaxLinks; k++) if (w.Connected[k] == null) { w.Connected[k] = nw; w.Dist[k] = t; break; }
                for (int k = 0; k < Waypoint.MaxLinks; k++) if (w2.Connected[k] == null) { w2.Connected[k] = nw; w2.Dist[k] = dist; break; }
                return nw;
            }
        }
        return null;
    }

    /// <summary>
    /// Is the doorway too narrow for an NPC (a Class-D's collision sphere is 1.28 m across)? Rays 0.6 m
    /// each way through the doorway, at three heights, measuring the clear width out from the middle
    /// (room geometry and props only: the door's own panels slide away). A doorway whose passage the
    /// door's angle doesn't give (blocked both ways in the middle, open across) is not counted narrow:
    /// it's an opening the probe can't read, not a squeeze (doorsweep 2026-12-10).
    /// </summary>
    static BoxShape3D? _wideBox;
    static PhysicsShapeQueryParameters3D? _wideQ;

    public static bool NarrowDoorway(PhysicsDirectSpaceState3D space, DoorInstance d, float need = 1.28f)
    {
        var al = MapGenerator.RotY(new System.Numerics.Vector3(0, 0, 1), d.Angle);
        var along = new Vector3(al.X, 0, -al.Z).Normalized();
        var side = along.Cross(Vector3.Up);
        var c = new Vector3(d.X, d.Y, -d.Z) * K;
        bool Clear(Vector3 dir, Vector3 step, float off)
        {
            var o = c + step * off;
            foreach (float h in new[] { 0.3f, 1.0f, 1.6f })
                if (space.CastHits(ScpcbD.Core.Ray.Q(o + Vector3.Up * h - dir * 0.6f, o + Vector3.Up * h + dir * 0.6f, 1))) return false;
            return true;
        }
        // load time (2026-12-19): one box over every ray the width search below would cast (0.65 m each side of the
        // middle once it's wide enough, 0.6 m along, 0.3-1.6 m up). Nothing in it: every one of those rays is clear,
        // so the search would find it wide enough; anything in it, the search runs as ever
        _wideBox ??= new BoxShape3D { Size = new Vector3(0.67f * 2, 0.67f * 2, 0.62f * 2) };
        _wideQ ??= new PhysicsShapeQueryParameters3D { Shape = _wideBox, CollisionMask = 1 };
        _wideQ.Transform = new Transform3D(new Basis(side, Vector3.Up, along), c + Vector3.Up * 0.95f);
        if (need <= 1.28f && space.IntersectShape(_wideQ, 1).Count == 0) return false;
        // the middle blocked: narrow, unless it's open across (the passage isn't where the angle says)
        if (!Clear(along, side, 0)) return !Clear(side, along, 0);
        // the clear width out from the middle each way (5 cm steps), stopping once it's wide enough
        float l = 0, r = 0;
        while (l + r < need && (r < 1 || l < 1))
        {
            bool grew = false;
            if (r < 1 && Clear(along, side, r + 0.05f)) { r += 0.05f; grew = true; }
            if (l < 1 && l + r < need && Clear(along, side, -(l + 0.05f))) { l += 0.05f; grew = true; }
            if (!grew) break;
        }
        return l + r < need - 0.06f; // within a step of the sphere: it slides through
    }

    // ---------------------------------------------------------------- room3servers2
    // (user 2026-12-22: "omega-7 has issues pathing room3server2"; --roomwalk: nobody could cross it.) An upper corridor
    // round the west and south, a server floor 4.6 m under it, stairs at the north and east. CB's points sit off the
    // aisles' middles, and by sight alone they linked from the corridor out over the racks to the north stairs' landing,
    // round a wall's corner, and down the east aisle, which a Class-D doesn't fit. Its points are put on the walkways'
    // middles and linked along them only.
    const string Servers = "room3servers2";
    /// <summary>name, CB's point (room-local metres: x, y, z toward CB's north), where it goes.</summary>
    static readonly (char n, Vector3 was, Vector3 now)[] ServerPoints =
    {
        ('A', new(6.51f, 0.50f, -0.75f), new(6.25f, 0.50f, -1.0f)), ('B', new(6.01f, -2.00f, -6.75f), new(6.2f, -2.00f, -6.7f)),
        ('C', new(0.25f, -4.13f, -6.75f), new(-0.3f, -4.13f, -6.65f)), ('D', new(4.84f, -4.25f, -4.38f), new(4.75f, -4.25f, -4.6f)),
        ('F', new(4.91f, -4.25f, 2.12f), new(4.2f, -4.25f, 1.9f)), ('G', new(-3.94f, -4.25f, 2.12f), new(-4.0f, -4.25f, 1.9f)),
        ('H', new(0.44f, -4.25f, 2.37f), new(0.25f, -4.25f, 1.9f)), ('I', new(0.50f, -2.63f, 7.12f), new(0.25f, -2.63f, 7.1f)),
        ('J', new(-6.75f, 0.38f, 7.12f), new(-6.9f, 0.38f, 7.1f)), ('K', new(-7.00f, 0.38f, 0.12f), new(-7.0f, 0.38f, 0.1f)),
        ('L', new(-7.05f, 0.38f, -6.57f), new(-6.95f, 0.38f, -6.6f)), ('M', new(-1.81f, 0.38f, -6.63f), new(-1.81f, 0.38f, -6.65f)),
        ('N', new(-7.03f, -4.25f, 2.12f), new(-7.0f, -4.25f, 1.9f)), ('O', new(-7.00f, -4.25f, -6.16f), new(-7.0f, -4.25f, -6.5f)),
        ('P', new(-4.16f, -4.25f, -6.85f), new(-4.0f, -4.25f, -6.5f)),
    };
    /// <summary>The walkways; w, s, e: the points inside the west, south and east doors.</summary>
    static readonly string[] ServerLinks = { "JK", "KL", "Kw", "wL", "wJ", "LM", "Ms", "eA", "AB", "BC", "CP", "PO", "ON", "NG", "GP", "GH", "HF", "HI", "IJ" };

    static Transform3D RoomFrame(RoomInstance r) => new(new Basis(Vector3.Up, Mathf.DegToRad(r.Angle)), Units.FromBlitz(r.X, r.Y, r.Z));
    readonly Dictionary<(RoomInstance, char), Waypoint> _servers = new();

    void PlaceServers(RoomInstance r)
    {
        var xf = RoomFrame(r);
        foreach (var (n, was, now) in ServerPoints)
        {
            var at = xf * (was * new Vector3(1, 1, -1));
            var w = All.Find(q => q.Room == r && q.G3.DistanceTo(at) < 0.4f);
            if (w == null) { GD.PushWarning($"waypoints: {Servers} has no point {n}"); continue; }
            var g = xf * (now * new Vector3(1, 1, -1));
            w.B = new Vector3(g.X, g.Y, -g.Z) / K;
            _servers[(r, n)] = w;
        }
    }

    /// <summary>Passages a wide NPC only gets through slimmed (NpcHuman.SlimIn): each a room's frame and a box in it.</summary>
    static readonly List<(Transform3D inv, Aabb box)> _tight = new();
    public static bool Tight(Vector3 g)
    {
        foreach (var (inv, box) in _tight) if (box.HasPoint(inv * g)) return true;
        if (_narrow.TryGetValue(NarrowCell(g), out var l)) foreach (var (inv, box) in l) if (box.HasPoint(inv * g)) return true;
        return false;
    }

    void LinkServers(RoomInstance r)
    {
        var inv = RoomFrame(r).AffineInverse();
        _tight.Add((inv, new Aabb(new Vector3(-7.4f, -4f, -8f), new Vector3(8.6f, 6f, 2.4f))));   // the north stairs, a metre wide
        _tight.Add((inv, new Aabb(new Vector3(5.3f, -4f, 0.8f), new Vector3(2.2f, 6f, 6.8f))));   // the east stairs' upper flight: as steep a bottom step
        var mine = new Dictionary<char, Waypoint>();
        foreach (var (k, w) in _servers) if (k.Item1 == r) mine[k.Item2] = w;
        foreach (var w in All)
        {
            if (w.Approach == null) continue;
            var l = inv * w.G3;
            if (Mathf.Abs(l.Y) > 1.5f || Mathf.Abs(l.X) > 7.6f || Mathf.Abs(l.Z) > 7.6f) continue;
            if (l.X < -5) mine['w'] = w; else if (l.X > 5) mine['e'] = w; else if (l.Z > 5) mine['s'] = w;
        }
        // what sight alone linked between them goes; the walkways go in (their doors' own links stay)
        var set = new HashSet<Waypoint>(mine.Values);
        foreach (var w in set)
            for (int k = 0; k < Waypoint.MaxLinks; k++)
                if (w.Connected[k] is { } c && set.Contains(c)) { w.Connected[k] = null; w.Dist[k] = 0; }
        static bool Put(Waypoint a, Waypoint b)
        {
            for (int k = 0; k < Waypoint.MaxLinks; k++) if (a.Connected[k] == null) { a.Connected[k] = b; a.Dist[k] = a.B.DistanceTo(b.B); return true; }
            return false;
        }
        foreach (var l in ServerLinks)
            if (mine.TryGetValue(l[0], out var a) && mine.TryGetValue(l[1], out var b) && !(Put(a, b) && Put(b, a))) GD.PushWarning($"waypoints: {Servers} link {l} has no room");
    }

    /// <summary>A walkable slope between two waypoints on different levels: no steeper than 45 degrees, clear at chest
    /// height, and floor under the line all the way, close beneath it (not a drop off a landing or balcony)
    /// and without a step in it no one could take (server racks' tops under a line down from room3servers2's corridor passed
    /// for stairs: user 2026-12-22).</summary>
    static bool StairLink(PhysicsDirectSpaceState3D space, Vector3 a, Vector3 b)
    {
        float run = new Vector2(b.X - a.X, b.Z - a.Z).Length(), rise = Mathf.Abs(b.Y - a.Y);
        if (rise > run * 1.0f + 0.3f) return false;
        var up = Vector3.Up * 0.9f;
        if (space.CastHits(ScpcbD.Core.Ray.Q(a + up, b + up, 1))) return false;
        int n = Mathf.Max(4, (int)(run / 0.4f));
        float last = 0;
        for (int i = 1; i < n; i++)
        {
            var p = a.Lerp(b, i / (float)n);
            var h = space.Cast(ScpcbD.Core.Ray.Q(p + up, p + Vector3.Down * 1.4f, 1));
            if (h.Count == 0 || ((Vector3)h["normal"]).Y < 0.5f) return false;
            float y = ((Vector3)h["position"]).Y;
            if (i > 1 && Mathf.Abs(y - last) > 0.75f) return false;
            last = y;
        }
        return true;
    }

    /// <summary>Is a body-wide corridor clear between two points (centre ray plus one each side)?</summary>
    public static bool Wide(PhysicsDirectSpaceState3D space, Vector3 a, Vector3 b, float half = 0.32f)
    {
        var d = b - a; d.Y = 0;
        if (d.LengthSquared() < 1e-4f) return true;
        var side = d.Normalized().Cross(Vector3.Up) * half;
        foreach (float s in new[] { 1f, -1f })
            if (space.CastHits(ScpcbD.Core.Ray.Q(a + side * s, b + side * s, 1))) return false;
        return true;
    }

    /// <summary>FindPath(n, x, y, z): 0 already there, 1 path found (in <paramref name="path"/>,
    /// up to 20 points, null-padded at the front like CB), 2 no path.</summary>
    /// <summary>Test: search as CB did (--pathcompare).</summary>
    public static bool CbCosts;
    /// <summary>Test: the length of the last way found (Blitz units).</summary>
    public static float LastLength;

    /// <summary>A spot (Blitz) a walker can get away from: itself, if a point nearby has a clear line to it; else the nearest
    /// point, in its own room for choice. The middle of a room can be solid: the lockroom's, where the squad came in inside
    /// the walls (user 2026-12-25). Arriving: with room for a body too. Stuck: not where it is, whatever can see it.</summary>
    public Vector3 Walkable(PhysicsDirectSpaceState3D space, Vector3 b, RoomInstance? room, bool arriving = false, bool stuck = false)
    {
        const float K = Units.BlitzToMeters;
        var near = new List<(float d, Waypoint w)>();
        foreach (var w in All)
        {
            if (Mathf.Abs(w.B.Y - b.Y) > 1.5f) continue;
            float d = new Vector2(w.B.X - b.X, w.B.Z - b.Z).Length();
            if (d < 12) near.Add((d, w));
        }
        if (near.Count == 0) return b;
        near.Sort((p, q) => p.d.CompareTo(q.d));
        var to = new Vector3(b.X, b.Y, -b.Z) * K;
        // (from the point to the spot: a wall's faces only stop a ray from outside)
        // and not up on something: a squad dropped onto the machinery in the middle of room3gw never got down
        var under = space.Cast(Ray.Q(to, to + Vector3.Down * 4, 1u));
        float floor = under.Count == 0 ? float.MinValue : ((Vector3)under["position"]).Y;
        bool Fits(Waypoint w)
        {
            if (!arriving) return true;
            var q = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = 0.35f }, Transform = new Transform3D(Basis.Identity, new Vector3(to.X, w.G3.Y + 0.2f, to.Z)), CollisionMask = 1u };
            return space.IntersectShape(q, 1).Count == 0;
        }
        if (!stuck) foreach (var (_, w) in near.Take(40)) if (floor < w.G3.Y + 0.25f && space.CastClear(Ray.Q(w.G3 + Vector3.Up * 0.2f, to, 1u)) && Fits(w)) return b;
        bool Good(Waypoint w) => w.Door == null && w.Connected[0] != null;
        var at = near.FirstOrDefault(x => Good(x.w) && x.w.Room == room).w ?? near.FirstOrDefault(x => Good(x.w)).w;
        return at == null ? b : at.B + new Vector3(0, 0.15f, 0);
    }

    public int FindPath(Vector3 fromB, Vector3 toB, Waypoint?[] path, System.Func<Vector3, Vector3, bool> visible, System.Func<Waypoint, bool>? blocked = null, bool withEnd = false, bool lifts = false)
    {
        foreach (var w in All) { w.State = 0; w.F = w.G = w.H = 0; w.Parent = null; }
        System.Array.Clear(path);

        var temp = fromB + new Vector3(0, 0.15f, 0);
        Waypoint? start = null; float dist = 350;
        foreach (var w in All)
        {
            float d2 = (w.B - temp).LengthSquared();
            if (d2 < dist)
            {
                float dy = (w.B.Y - temp.Y) * K;
                // (on a flight of stairs under a gallery, the point just overhead is through its floor)
                if (!visible(w.B, temp)) { d2 *= 3; if (Mathf.Abs(dy) > 0.8f) dy = 9; }
                d2 += OffLevel(dy) / (K * K);
                if (d2 < dist) { dist = d2; start = w; }
            }
        }
        if (start == null) return 2;
        start.State = 1;

        Waypoint? end = null; dist = 400;
        foreach (var w in All)
        {
            float d2 = (toB - w.B).LengthSquared(); if (d2 >= dist) continue;
            d2 += OffLevel((w.B.Y - toB.Y) * K) / (K * K);
            if (d2 < dist) { dist = d2; end = w; }
        }
        if (end == start)
        {
            if (dist < 0.4f) return 0;
            path[0] = end; return 1;
        }
        if (end == null) return 2;

        // the open list as a priority queue (stale entries skipped): CB scanned every waypoint for the lowest F
        // each step, which on a multi-zone map (thousands of points) took 300 ms a search when the target was
        // unreachable - and SCP-106 searched every frame while it saw the player (user 2026-12-11: "very low fps")
        var open = new PriorityQueue<Waypoint, float>();
        open.Enqueue(start, start.F);
        while (end.State <= 0 && open.TryDequeue(out var w, out float pf))
        {
            if (w.State != 1 || pf != w.F) continue;   // closed already, or queued again with a better F
            w.State = 2;
            for (int i = 0; i < Waypoint.MaxLinks; i++)
            {
                var c = w.Connected[i];
                if (c == null || c.State >= 2) continue;
                if (c.Lift != null && (!lifts || !Shafts.Works(c.Lift))) continue;   // (the stairs, for whatever can't work a lift)
                if (blocked != null && blocked(c)) continue;   // a door this walker can't open (SCP-049: keycard, code, locked)
                if (c.State == 1)
                {
                    float gt = w.G + w.Dist[i];
                    if (gt < c.G) { c.G = gt; c.F = c.G + c.H; c.Parent = w; open.Enqueue(c, c.F); }
                }
                else
                {
                    c.H = Shafts.All.Count > 0 && Shafts.Apart(c.B, end.B) is var h && h < c.B.DistanceTo(end.B) - 0.01f ? h : Mathf.Abs(c.B.X - end.B.X) + Mathf.Abs(c.B.Z - end.B.Z);
                    c.G = w.G + w.Dist[i];
                    // its own costs (CB took its parent's, and settled for the first way it came upon: NTF went right round
                    // the facility instead of through room3servers2, user 2026-12-22)
                    c.F = CbCosts ? w.G + w.H : c.G + c.H;
                    c.Parent = w;
                    c.State = 1;
                    open.Enqueue(c, c.F);
                }
            }
        }
        if (end.State > 0) { start.Parent = null; end.State = 2; LastLength = end.G; }

        if (end.State <= 0) return 2;
        int length = 0;
        Waypoint? curr = end, twentieth = end;
        do
        {
            length++;
            curr = curr!.Parent;
            if (length > 20) twentieth = twentieth!.Parent;
        } while (curr != null);
        while (twentieth != null)
        {
            length = Mathf.Min(length - 1, 19);
            // CB leaves the last point out: a walker stops one short of it, in room3servers2 up to 7 m (user 2026-12-22)
            if (withEnd) { path[length] = twentieth; twentieth = twentieth.Parent; continue; }
            twentieth = twentieth.Parent;
            path[length] = twentieth;
        }
        return 1;
    }
}
