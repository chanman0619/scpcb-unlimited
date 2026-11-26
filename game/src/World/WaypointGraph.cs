using System.Collections.Generic;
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
    public readonly Waypoint?[] Connected = new Waypoint?[5];
    public readonly float[] Dist = new float[5];
    public int State;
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
public sealed class WaypointGraph
{
    public readonly List<Waypoint> All = new();
    const float K = Units.BlitzToMeters;

    public static WaypointGraph Build(Facility f, PhysicsDirectSpaceState3D space)
    {
        var g = new WaypointGraph();
        foreach (var r in f.Layout.Rooms)
        {
            foreach (var w in r.Waypoints) g.All.Add(new Waypoint { B = new Vector3(w.X, w.Y, w.Z), Room = r });
            if (f.RoomNodes.TryGetValue(r, out var node) && node.GetNodeOrNull<Node3D>("Entities") is { } ents)
                foreach (var c in ents.GetChildren())
                    if (c is Node3D m && m.HasMeta("kind") && (string)m.GetMeta("kind") == "waypoint")
                    {
                        var gp = node.Transform * (ents.Transform * m.Position);
                        g.All.Add(new Waypoint { B = new Vector3(gp.X, gp.Y, -gp.Z) / K, Room = r });
                    }
        }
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
            if (!d.DisableWaypoint) g.All.Add(new Waypoint { B = new Vector3(d.X, d.Y + 0.18f, d.Z), Room = room, Door = d });
        }
        g.Link(space);
        return g;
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
                        if (c == a || c == b) continue;
                        var ab = b.B - a.B; float len2 = ab.LengthSquared();
                        float t = len2 > 0 ? Mathf.Clamp((c.B - a.B).Dot(ab) / len2, 0, 1) : 0;
                        if ((a.B + ab * t).DistanceTo(c.B) < 0.2f && t > 0 && t < 1) return true;
                    }
                }
            return false;
        }

        for (int i = 0; i < All.Count; i++)
        {
            var w = All[i];
            for (int j = i + 1; j < All.Count; j++)
            {
                var w2 = All[j];
                if (!(w.Room == w2.Room || w.Door != null || w2.Door != null)) continue;
                float dist = w.B.DistanceTo(w2.B);
                if (dist >= 7.0f) continue;
                // EntityVisible with doors hidden: rooms/props (layer 1) and other waypoints block.
                var q = PhysicsRayQueryParameters3D.Create(w.G3, w2.G3, 1);
                if (space.IntersectRay(q).Count > 0) continue;
                if (BlockedByWaypoint(w, w2)) continue;
                for (int k = 0; k < 5; k++) if (w.Connected[k] == null) { w.Connected[k] = w2; w.Dist[k] = dist; break; }
                for (int k = 0; k < 5; k++) if (w2.Connected[k] == null) { w2.Connected[k] = w; w2.Dist[k] = dist; break; }
            }
        }
    }

    /// <summary>FindPath(n, x, y, z): 0 already there, 1 path found (in <paramref name="path"/>,
    /// up to 20 points, null-padded at the front like CB), 2 no path.</summary>
    public int FindPath(Vector3 fromB, Vector3 toB, Waypoint?[] path, System.Func<Vector3, Vector3, bool> visible)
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
                if (!visible(w.B, temp)) d2 *= 3;
                if (d2 < dist) { dist = d2; start = w; }
            }
        }
        if (start == null) return 2;
        start.State = 1;

        Waypoint? end = null; dist = 400;
        foreach (var w in All)
        {
            float d2 = (toB - w.B).LengthSquared();
            if (d2 < dist) { dist = d2; end = w; }
        }
        if (end == start)
        {
            if (dist < 0.4f) return 0;
            path[0] = end; return 1;
        }
        if (end == null) return 2;

        while (true)
        {
            bool any = false; Waypoint? smallest = null; float best = 10000;
            foreach (var w in All)
                if (w.State == 1) { any = true; if (w.F < best) { best = w.F; smallest = w; } }
            if (smallest != null)
            {
                var w = smallest;
                w.State = 2;
                for (int i = 0; i < 5; i++)
                {
                    var c = w.Connected[i];
                    if (c == null || c.State >= 2) continue;
                    if (c.State == 1)
                    {
                        float gt = w.G + w.Dist[i];
                        if (gt < c.G) { c.G = gt; c.F = c.G + c.H; c.Parent = w; }
                    }
                    else
                    {
                        c.H = Mathf.Abs(c.B.X - end.B.X) + Mathf.Abs(c.B.Z - end.B.Z);
                        c.G = w.G + w.Dist[i];
                        c.F = w.G + w.H; // CB uses the parent's costs here
                        c.Parent = w;
                        c.State = 1;
                    }
                }
            }
            else if (end.State > 0) { start.Parent = null; end.State = 2; break; }
            if (end.State > 0) { start.Parent = null; end.State = 2; break; }
            if (!any) break;
        }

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
            twentieth = twentieth.Parent;
            path[length] = twentieth;
        }
        return 1;
    }
}
