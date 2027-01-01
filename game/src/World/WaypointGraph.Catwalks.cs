using System.Collections.Generic;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// The ways up and round the catwalk crossroads (HallRooms.Catwalks; user 2027-01-01: "npcs get stuck on the catwalks. scps and
/// npcs should be able to manuever on these catwalks during their search or attacks"). They had points on the floor only: nobody
/// could plan a way up, and whoever got up there pushed against a rail for good. Linked along the walkways only, after
/// the rest: by sight alone a gallery's points join the floor's through the open air.
/// </summary>
public sealed partial class WaypointGraph
{
    /// <summary>Added to a squared distance (metres) when choosing the point someone is at: one on another level comes after
    /// any on their own within reach (the gallery right over someone's head is not where they stand).</summary>
    public static float OffLevel(float dy) => Mathf.Abs(dy) > 1.7f ? 64f : 0f;

    const float G = 0.5f, Y1 = 3.4f + G, Y2 = 5.9f + G;
    /// <summary>Room-local metres (Godot's, as HallRooms builds them). E, W, S: CB-style points the room has already.</summary>
    static readonly (char n, Vector3 at)[] CatwalkPoints =
    {
        // the floor: the flights' feet, and the ways round behind them and the crates into the corners
        ('a', new(5.55f, G, 0.9f)), ('b', new(-5.55f, G, 0.9f)),
        ('1', new(7.05f, G, 0.5f)), ('2', new(7.05f, G, 7.0f)), ('3', new(3.9f, G, 6.9f)), ('4', new(-7.05f, G, 0.5f)), ('5', new(-7.05f, G, 7.0f)), ('6', new(-3.9f, G, 6.9f)),
        ('7', new(7.0f, G, -1.0f)), ('8', new(7.0f, G, -6.9f)), ('9', new(-7.0f, G, -1.0f)), ('0', new(-7.0f, G, -6.9f)),
        // the gallery and its bridge
        ('c', new(5.55f, Y1, 6.95f)), ('d', new(-5.55f, Y1, 6.95f)), ('e', new(7.05f, Y1, 7.05f)), ('f', new(-7.05f, Y1, 7.05f)), ('g', new(7.05f, Y1, -7.05f)), ('h', new(-7.05f, Y1, -7.05f)),
        ('k', new(0, Y1, 7.05f)), ('o', new(0, Y1, -7.05f)), ('m', new(7.05f, Y1, 0)), ('n', new(-7.05f, Y1, 0)), ('p', new(0, Y1, 0)), ('q', new(-5.55f, Y1, 0)),
        // the upper deck
        ('r', new(-5.55f, Y2, -5.1f)), ('s', new(0, Y2, -5.1f)), ('t', new(0, Y2, 0)), ('u', new(0, Y2, 7.0f)),
    };
    static readonly string[] CatwalkLinks =
    {
        "Ea", "Wb", "a1", "12", "23", "3S", "b4", "45", "56", "6S", "17", "78", "49", "90",   // (E and W have hardly a slot left)
        "ac", "bd", "ce", "ck", "kd", "df", "em", "mg", "go", "oh", "hn", "nf", "mp", "pq", "qn", "qr", "rs", "st", "tu",
    };

    void AddCatwalk(RoomInstance r, Transform3D xf)
    {
        var at = new Dictionary<char, Waypoint>();
        foreach (var (n, l) in new[] { ('E', new Vector3(5.4f, G, 0)), ('W', new Vector3(-5.4f, G, 0)), ('S', new Vector3(0, G, 5.4f)) })
            if (All.Find(w => w.Room == r && w.G3.DistanceTo(xf * l) < 0.5f) is { } had) at[n] = had; else GD.PushWarning($"waypoints: {r.Template.Name} has no point {n}");
        foreach (var (n, l) in CatwalkPoints) { var g = xf * l; All.Add(at[n] = new Waypoint { B = new Vector3(g.X, g.Y, -g.Z) / K, Room = r }); }
        foreach (var l in CatwalkLinks)
            if (at.TryGetValue(l[0], out var a) && at.TryGetValue(l[1], out var b) && !Join(a, b)) GD.PushWarning($"waypoints: {r.Template.Name} link {l} has no room");
    }

    static readonly bool OldAir = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--oldair") >= 0;
    /// <summary>A line from one level to another that leaves the floor behind: seen from a balcony or a catwalk over its rail, not a
    /// flight of stairs (people stood against the rail of it for good).</summary>
    static bool OverNothing(PhysicsDirectSpaceState3D space, Vector3 a, Vector3 b)
    {
        int holes = 0; float last = float.NaN; float run = new Vector2(b.X - a.X, b.Z - a.Z).Length(); int n = Mathf.Max(6, (int)(run / 0.4f));
        for (int i = 1; i < n; i++)
        {
            var p = a.Lerp(b, i / (float)n); var h = space.Cast(ScpcbD.Core.Ray.Q(p + Vector3.Up * 0.9f, p + Vector3.Down * 1.5f, 1));
            if (h.Count == 0) { if (++holes > n / 4) return true; continue; }
            float y = ((Vector3)h["position"]).Y; if (Mathf.Abs(y - last) > 0.9f) return true; last = y;   // (off one flight onto the next)
        }
        return false;
    }

    // Flights of stairs a wide body (1.28 m) doesn't fit: room106's ways down and the like, where people jammed between the walls.
    static readonly Dictionary<(int, int), List<(Transform3D inv, Aabb box)>> _narrow = new();
    static (int, int) NarrowCell(Vector3 g) => (Mathf.FloorToInt(g.X / 8), Mathf.FloorToInt(g.Z / 8));
    void FindNarrow(PhysicsDirectSpaceState3D space)
    {
        var q = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = 0.62f }, CollisionMask = 1 }; int n = 0;
        foreach (var w in All) foreach (var c in w.Connected)
        {
            if (c == null || w.Annex || c.Annex) continue; var a = w.G3; var b = c.G3; if (b.Y - a.Y < 0.7f) continue;   // (from the lower end: each once)
            var d = (b - a) with { Y = 0 }; float run = d.Length(); if (run < 0.5f) continue;
            bool fits = true;
            for (float t = 0.3f; t < run - 0.3f && fits; t += 0.4f)
            {
                var p = a.Lerp(b, t / run); var h = space.Cast(ScpcbD.Core.Ray.Q(p + Vector3.Up * 0.9f, p + Vector3.Down * 1.5f, 1)); if (h.Count == 0) continue;
                // (over the step's edge: on a slope the ball touches the tread before it)
                q.Transform = new Transform3D(Basis.Identity, p with { Y = ((Vector3)h["position"]).Y + 1.05f }); fits = space.IntersectShape(q, 1).Count == 0;
            }
            if (fits) continue; n++;
            var inv = new Transform3D(Basis.LookingAt(d / run, Vector3.Up), a).AffineInverse();   // (-z along the flight)
            var box = new Aabb(new Vector3(-1.1f, -1.2f, -run - 0.9f), new Vector3(2.2f, b.Y - a.Y + 3, run + 1.8f));
            var (x0, z0) = NarrowCell(new Vector3(Mathf.Min(a.X, b.X) - 1.5f, 0, Mathf.Min(a.Z, b.Z) - 1.5f)); var (x1, z1) = NarrowCell(new Vector3(Mathf.Max(a.X, b.X) + 1.5f, 0, Mathf.Max(a.Z, b.Z) + 1.5f));
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { if (!_narrow.TryGetValue((x, z), out var l)) _narrow[(x, z)] = l = new(); l.Add((inv, box)); }
        }
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--navlog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--stairwalk") >= 0) GD.Print($"waypoints: {n} narrow flights of stairs");
    }

    static bool Join(Waypoint a, Waypoint b)
    {
        int i = System.Array.IndexOf(a.Connected, null), j = System.Array.IndexOf(b.Connected, null); if (i < 0 || j < 0) return false;
        a.Connected[i] = b; b.Connected[j] = a; a.Dist[i] = b.Dist[j] = a.B.DistanceTo(b.B); return true;
    }
}
