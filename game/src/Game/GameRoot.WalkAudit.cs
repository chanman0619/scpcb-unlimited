using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>--walkaudit[=name] (headless): floors people can walk to in each kind of room (flooded out from its waypoints over a half-metre
/// grid, every level) that have no waypoint to walk by on their level, and links that cross open air from one level to another.</summary>
public partial class GameRoot
{
    /// <summary>--floormap=name (headless): a room's walkable floor from above, a character each half metre (the height in metres over the
    /// lowest, 0-9 then a-z; '.' none), its points and their links: room-local metres, Godot's z down the page.</summary>
    bool _fmDone;
    void FloorMapTick()
    {
        if (_fmDone || _frames < 90 || CmdArgs.All.FirstOrDefault(a => a.StartsWith("--floormap=")) is not { } arg) return;
        _fmDone = true; var space = GetWorld3D().DirectSpaceState; var g = _facility.GetWaypointGraph(space);
        var q = new PhysicsShapeQueryParameters3D { Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.3f }, CollisionMask = 1 };
        foreach (var name in arg[11..].Split(','))
        {
            var parts = name.Split('@'); var r = _facility.Layout.Rooms.First(x => x.Template.Name == parts[0]); var xf = _facility.RoomNodes[r].GlobalTransform; var inv = xf.AffineInverse();
            float top = parts.Length > 1 ? float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 9, low = parts.Length > 2 ? float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture) : -12;
            GD.Print($"[floormap] {name}: x -14..14 across, z -18..14 down, 0 = y {low:0.0}");
            for (int z = -36; z <= 28; z++)
            {
                var row = new System.Text.StringBuilder();
                for (int x = -28; x <= 28; x++)
                {
                    var p = xf * new Vector3(x * 0.5f, 0, z * 0.5f); float y = xf.Origin.Y + top; char ch = '.';
                    for (int k = 0; k < 12 && y > xf.Origin.Y + low; k++)
                    {
                        var h = space.Cast(Ray.Q(p with { Y = y }, p with { Y = xf.Origin.Y + low }, 1u)); if (h.Count == 0) break;
                        float fy = ((Vector3)h["position"]).Y; q.Transform = new Transform3D(Basis.Identity, p with { Y = fy + 1.1f });
                        if (((Vector3)h["normal"]).Y > 0.7f && space.IntersectShape(q, 1).Count == 0) { int v = Mathf.Clamp(Mathf.RoundToInt((fy - xf.Origin.Y - low) * (top - low > 20 ? 1 : 2)), 0, 35); ch = (char)(v < 10 ? '0' + v : 'a' + v - 10); break; }
                        y = fy - 0.05f;
                    }
                    row.Append(ch);
                }
                GD.Print($"[floormap] {z * 0.5f,5:0.0} {row}");
            }
            foreach (var w in g.All.Where(w => w.Room == r)) GD.Print($"[floormap] pt {inv * w.G3:0.0}{(w.Door != null ? $" DOOR key {w.Door.KeyCard} code '{w.Door.Code}' locked {w.Door.Locked}" : w.Approach != null ? " by door" : "")} -> {string.Join(" ", w.Connected.Where(c => c != null).Select(c => (inv * c!.G3).ToString("0.0")))}");
        }
        FastExit.Quit(GetTree());
    }

    bool _waDone;
    void WalkAuditTick()
    {
        if (_waDone || _frames < 90 || CmdArgs.All.FirstOrDefault(a => a.StartsWith("--walkaudit")) is not { } arg) return;
        _waDone = true; string only = arg.Length > 12 ? arg[12..] : ""; var space = GetWorld3D().DirectSpaceState; var g = _facility.GetWaypointGraph(space);
        var cap = new CapsuleShape3D { Radius = 0.34f, Height = 1.3f }; var q = new PhysicsShapeQueryParameters3D { Shape = cap, CollisionMask = 1 };
        int kinds = 0, bad = 0, air = 0;
        foreach (var k in _facility.Layout.Rooms.Where(r => !MapGenerator.IsAnnex(r.Template) && r.Template.Name.Contains(only)).GroupBy(r => r.Template.Name).OrderBy(k => k.Key))
        {
            var r = k.First(); if (!_facility.RoomNodes.TryGetValue(r, out var node)) continue; kinds++;
            var inv = node.GlobalTransform.AffineInverse(); var wps = g.All.Where(w => w.Room == r).ToList();
            foreach (var w in wps) foreach (var c in w.Connected)
            {
                if (c == null || c.Room != r || c.Id < w.Id && c.Id >= 0 || Mathf.Abs(c.G3.Y - w.G3.Y) < 0.7f || w.Stair || w.Lift != null) continue;
                int holes = 0; for (int i = 1; i < 12; i++) { var p = w.G3.Lerp(c.G3, i / 12f); if (!space.CastHits(Ray.Q(p + Vector3.Up * 0.3f, p + Vector3.Down * 1.5f, 1u))) holes++; }
                if (holes > 1) { air++; GD.Print($"[walkaudit] AIR {k.Key}: {inv * w.G3:0.0} to {inv * c.G3:0.0}, {holes}/11 over nothing"); }
            }
            // flood: cells by (x, z), a list of floor heights each
            const float S = 0.5f; var seen = new Dictionary<(int, int), List<float>>(); var open = new Queue<(int x, int z, float y)>();
            bool Fits(Vector3 p) { q.Transform = new Transform3D(Basis.Identity, p + Vector3.Up * 1.1f); return space.IntersectShape(q, 1).Count == 0; }
            float? Floor(Vector3 p) { var h = space.Cast(Ray.Q(p + Vector3.Up * 0.6f, p + Vector3.Down * 0.6f, 1u)); return h.Count == 0 || ((Vector3)h["normal"]).Y < 0.7f ? null : ((Vector3)h["position"]).Y; }
            void Try(int x, int z, float y)
            {
                if (Mathf.Abs(x) > 24 || Mathf.Abs(z) > 24) return;
                if (seen.TryGetValue((x, z), out var l) && l.Any(v => Mathf.Abs(v - y) < 0.7f)) return;
                var p = node.GlobalTransform * new Vector3(x * S, 0, z * S); p.Y = y; if (Floor(p) is not { } fy) return; p.Y = fy; if (!Fits(p)) return;
                if (l == null) seen[(x, z)] = l = new(); l.Add(fy); open.Enqueue((x, z, fy));
            }
            foreach (var w in wps) { var l = inv * w.G3; Try(Mathf.RoundToInt(l.X / S), Mathf.RoundToInt(l.Z / S), w.G3.Y - 0.3f); }
            while (open.Count > 0 && seen.Count < 6000) { var (x, z, y) = open.Dequeue(); Try(x + 1, z, y); Try(x - 1, z, y); Try(x, z + 1, y); Try(x, z - 1, y); }
            var lone = new List<Vector3>(); int all = 0; var near = g.All.Where(w => w.G3.DistanceTo(node.GlobalPosition) < 24).Select(w => w.G3).ToList();
            foreach (var (c, l) in seen) foreach (float y in l)
            {
                if (Mathf.Abs(c.Item1) > 16 || Mathf.Abs(c.Item2) > 16) continue; all++;
                var p = node.GlobalTransform * new Vector3(c.Item1 * S, 0, c.Item2 * S); p.Y = y;
                if (!near.Any(w => Mathf.Abs(w.Y - y - 0.4f) < 1.3f && w.DistanceTo(p) < 7 && space.CastClear(Ray.Q(p + Vector3.Up * 0.6f, w with { Y = Mathf.Max(w.Y, y + 0.3f) + 0.2f }, 1u)))) lone.Add(new Vector3(c.Item1 * S, y - node.GlobalPosition.Y, c.Item2 * S));
            }
            if (lone.Count < 10) continue;
            bad++; GD.Print($"[walkaudit] LONE {k.Key} x{k.Count()}: {lone.Count} of {all} spots; " + string.Join("; ", lone.GroupBy(v => Mathf.Round(v.Y)).OrderByDescending(v => v.Count()).Take(4).Select(v => $"{v.Count()} at y {v.Average(t => t.Y):0.0}, x {v.Min(t => t.X):0.0}..{v.Max(t => t.X):0.0} z {v.Min(t => t.Z):0.0}..{v.Max(t => t.Z):0.0}")));
        }
        GD.Print($"[walkaudit] {kinds} kinds of room, {bad} with floor no point serves, {air} links through the air"); FastExit.Quit(GetTree());
    }
}
