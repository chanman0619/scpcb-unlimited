using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Test hook --annex-propcheck (with --annex-set=all): at frame 60 checks every directional prop in every module for a
/// wrong facing, and prints one "propcheck" line per suspect plus a summary. Fronts were read off the --annex-lineup
/// shots: at yaw 0 every model faces local -z except armchair014, sink, records014 and CB's monitor/keyboard (+z).
///   back-to-wall furniture (lockers, shelves, cabinets...): its front must not be against a wall;
///   desks/consoles: the user side must be clear;   seats: must face the desk/console/table they're pulled up to;
///   monitors/keyboards on a desk: must face the desk's user side;   TVs: screen not against a wall.
/// </summary>
public partial class Annex
{
    enum PropKind { Wall, Work, Seat, Screen, OnDesk }

    static readonly Dictionary<string, (float front, PropKind kind)> PropRules = new()
    {
        ["locker"] = (-1, PropKind.Wall), ["locker010"] = (-1, PropKind.Wall), ["bookcase"] = (-1, PropKind.Wall),
        ["vending"] = (-1, PropKind.Wall), ["sink"] = (1, PropKind.Wall), ["cabinet_a"] = (-1, PropKind.Wall),
        ["records014"] = (1, PropKind.Wall), ["breakerbox"] = (-1, PropKind.Wall), ["lifesupport041"] = (-1, PropKind.Wall),
        ["locker092"] = (1, PropKind.Wall),   // SCP-092's archive lockers: door toward +z
        ["case005"] = (-1, PropKind.Wall), ["case034"] = (-1, PropKind.Wall),
        ["desk"] = (-1, PropKind.Work), ["console"] = (-1, PropKind.Work),
        ["officeseat_a"] = (-1, PropKind.Seat), ["armchair014"] = (1, PropKind.Seat),
        ["tv002"] = (-1, PropKind.Screen),
        ["monitor"] = (1, PropKind.OnDesk), ["keyboard"] = (1, PropKind.OnDesk),   // CB monitor.x: screen toward +z
    };

    static string BaseName(Node n)
    {
        var s = n.Name.ToString().TrimStart('@');
        int at = s.IndexOf('@'); if (at > 0) s = s[..at];
        if (PropRules.ContainsKey(s)) return s;
        return s.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9') is var t && PropRules.ContainsKey(t) ? t : s;
    }

    /// <summary>The prop's meshes' box in its own space.</summary>
    static Aabb LocalBox(Node3D p)
    {
        Aabb? box = null;
        var inv = p.GlobalTransform.AffineInverse();
        foreach (var mi in p.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
        {
            if (mi.Mesh == null) continue;
            var b = inv * mi.GlobalTransform * mi.Mesh.GetAabb();
            box = box is { } a ? a.Merge(b) : b;
        }
        return box ?? new Aabb(new Vector3(-0.2f, 0, -0.2f), new Vector3(0.4f, 0.4f, 0.4f));
    }

    /// <summary>Part of another checked model (a console's own monitor and keyboard).</summary>
    static bool InsideRuleProp(Node n, Node root)
    {
        for (var a = n.GetParent(); a != null && a != root; a = a.GetParent()) if (PropRules.ContainsKey(BaseName(a))) return true;
        return false;
    }

    string _lastHit = "";

    void PropCheck()
    {
        var space = GetWorld3D().DirectSpaceState;
        int bad = 0, seen = 0;
        foreach (var m in Modules)
        {
            var props = m.Root.FindChildren("*", "Node3D", true, false).Cast<Node3D>()
                .Where(n => PropRules.ContainsKey(BaseName(n)) && !InsideRuleProp(n, m.Root)).ToList();
            var seats = props.Where(o => PropRules[BaseName(o)].kind == PropKind.Seat).ToList();
            Vector3 Front(Node3D p) { var f = p.GlobalBasis * new Vector3(0, 0, PropRules[BaseName(p)].front); f.Y = 0; return f.Normalized(); }
            // distance to the nearest solid along dir, from just outside the prop's box at a height inside it
            float Clear(Node3D p, Vector3 dir, float range)
            {
                var b = LocalBox(p);
                var c = p.GlobalTransform * b.GetCenter();
                c.Y = p.GlobalPosition.Y + b.Position.Y + b.Size.Y * 0.45f;
                var ld = p.GlobalBasis.Inverse() * dir;
                float half = Mathf.Abs(ld.X) * b.Size.X / 2 + Mathf.Abs(ld.Z) * b.Size.Z / 2;
                // from the prop's own centre (its own bodies excluded), so a prop touching a wall still sees it; the gap is
                // measured from the box face
                var q = PhysicsRayQueryParameters3D.Create(c, c + dir * (half + range));
                var own = new Godot.Collections.Array<Rid>();
                foreach (var b2 in p.FindChildren("*", "CollisionObject3D", true, false)) own.Add(((CollisionObject3D)b2).GetRid());
                // chairs pulled up to a desk don't count as the desk being against something
                foreach (var st in seats) foreach (var b3 in st.FindChildren("*", "CollisionObject3D", true, false)) own.Add(((CollisionObject3D)b3).GetRid());
                q.Exclude = own;
                var hit = space.IntersectRay(q);
                if (hit.Count > 0) _lastHit = ((Node)hit["collider"]).GetPath().ToString();
                return hit.Count == 0 ? range : c.DistanceTo((Vector3)hit["position"]) - half;
            }
            void Flag(Node3D p, string why)
            {
                bad++;
                if (Args.Contains("--propcheck-tree")) { var chain = ""; for (Node? a = p; a != null && a != m.Root; a = a.GetParent()) chain = a.Name + "/" + chain; GD.Print("  tree " + chain + "  last hit " + _lastHit); }
                var l = m.L(p.GlobalPosition);
                GD.Print($"propcheck SCP-{m.Number} {BaseName(p)} at ({l.X:0.0}, {l.Y:0.00}, {l.Z:0.0}) yaw {Mathf.RadToDeg(p.GlobalRotation.Y) - Mathf.RadToDeg(m.Root.GlobalRotation.Y):0}: {why}");
            }
            var work = props.Where(p => PropRules[BaseName(p)].kind == PropKind.Work).ToList();
            foreach (var p in props)
            {
                seen++;
                var (_, kind) = PropRules[BaseName(p)];
                var f = Front(p);
                switch (kind)
                {
                    case PropKind.Wall:
                    {
                        float fr = Clear(p, f, 1f), bk = Clear(p, -f, 1f);
                        if (fr < 0.25f && bk > fr + 0.05f) Flag(p, $"front against a wall ({fr:0.00} m) with its back free ({bk:0.00} m): turned around?");
                        break;
                    }
                    case PropKind.Work:
                    {
                        float fr = Clear(p, f, 1f), bk = Clear(p, -f, 1f);
                        if (fr < 0.3f && bk > fr + 0.3f) Flag(p, $"user side against a wall ({fr:0.00} m), back free ({bk:0.00} m): turned around?");
                        break;
                    }
                    case PropKind.Screen:
                        if (Clear(p, f, 1f) < 0.3f) Flag(p, "screen faces a wall");
                        break;
                    case PropKind.Seat:
                    {
                        var near = work.Concat(props.Where(o => BaseName(o) is "tv002")).Where(o => o != p)
                            .OrderBy(o => o.GlobalPosition.DistanceTo(p.GlobalPosition)).FirstOrDefault();
                        if (near != null && near.GlobalPosition.DistanceTo(p.GlobalPosition) < 1.6f)
                        {
                            var to = near.GlobalPosition - p.GlobalPosition; to.Y = 0;
                            float ang = Mathf.RadToDeg(f.AngleTo(to.Normalized()));
                            if (ang > 65) Flag(p, $"faces {ang:0} deg away from the {BaseName(near)} beside it");
                            // the seat should be on the desk's user side
                            if (PropRules[BaseName(near)].kind == PropKind.Work && Front(near).Dot(-to) < -0.2f) Flag(p, $"on the back side of the {BaseName(near)}");
                        }
                        else if (Clear(p, f, 1f) < 0.3f) Flag(p, "faces a wall");
                        break;
                    }
                    case PropKind.OnDesk:
                    {
                        var desk = work.OrderBy(o => o.GlobalPosition.DistanceTo(p.GlobalPosition)).FirstOrDefault();
                        if (desk != null && new Vector2(desk.GlobalPosition.X - p.GlobalPosition.X, desk.GlobalPosition.Z - p.GlobalPosition.Z).Length() < 1.2f)
                        { if (f.Dot(Front(desk)) < 0.3f) Flag(p, $"doesn't face the {BaseName(desk)}'s user side"); }
                        else if (p.GetParent() == m.Root && Clear(p, f, 1f) < 0.2f) Flag(p, "faces a wall");   // (a console's own parts are baked under anonymous nodes)
                        break;
                    }
                }
            }
        }
        GD.Print($"propcheck: {seen} directional props in {Modules.Count} modules, {bad} suspects");
    }
}
