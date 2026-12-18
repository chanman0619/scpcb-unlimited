using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// The build-time check for things mounted on walls (user 2026-12-11: "keycard readers in scp-027 float slightly
/// against the wall, can you build in a hook that checks for these things when building rooms"). Runs once the
/// annex's collision is in the physics space. For every door reader/button in the annex, and anything a module
/// registered with <see cref="AnnexModule.WallMount"/>:
///  - finds its thin axis and the wall behind it (rays from its centre both ways along that axis, ignoring its
///    own door), and moves it so its back sits 1 mm into the wall: no gap you can see past, not buried;
///  - then casts from the four corners of its back face: a corner with no wall behind it means it hangs over an
///    edge, a window or a doorway, and is logged ("[seat] OVERHANG ...") for fixing by hand.
/// Every move is logged ("[seat] ... gap 1.8 cm -> seated"), so a new module's mistakes show up in the console.
/// </summary>
public static class AnnexSeat
{
    const float Reach = 0.35f, Embed = 0.001f, Tolerance = 0.0015f, Front = 0.25f, MaxGap = 0.12f;

    public static void Run(Annex annex)
    {
        var space = annex.GetWorld3D().DirectSpaceState;
        int moved = 0, checkedN = 0, over = 0;
        // each module's world-to-local once (load time 2026-12-15: ToLocal per door per module was ~350 ms)
        var inv = annex.Modules.Where(m => m.Root != null).Select(m => (m, inv: m.Root!.GlobalTransform.AffineInverse())).ToList();
        foreach (var d in annex.Facility.Doors)
        {
            var dp = d.GlobalPosition;
            var mod = inv.FirstOrDefault(x => x.m.InsideLocal(x.inv * dp, 0.5f)).m;
            if (mod == null) continue;
            var skip = Bodies(d);
            for (int i = 0; i < 2; i++)
                if (d.Buttons[i] is { } b)
                {
                    checkedN++;
                    var r = Seat(space, b, skip, $"{mod.Number} door@{mod.Root!.ToLocal(d.GlobalPosition).ToString("0.0")} reader{i}", d.GlobalPosition);
                    if (r.moved) moved++;
                    if (r.overhang) over++;
                }
        }
        foreach (var m in annex.Modules)
            foreach (var (n, what) in m.WallMounts)
                if (GodotObject.IsInstanceValid(n))
                {
                    checkedN++;
                    var r = Seat(space, n, new Godot.Collections.Array<Rid>(Bodies(n)), $"{m.Number} {what}");
                    if (r.moved) moved++;
                    if (r.overhang) over++;
                }
        GD.Print($"[seat] {checkedN} wall-mounted things checked, {moved} reseated, {over} overhanging");
    }

    // the routine "seated" line only with SEATLOG set: ~270 prints a load at ~1.4 ms each (load time 2026-12-15)
    static readonly bool SeatLog = System.Environment.GetEnvironmentVariable("SEATLOG") != null;
    static Godot.Collections.Array<Rid> Bodies(Node n)
    {
        var a = new Godot.Collections.Array<Rid>();
        void Walk(Node x) { if (x is CollisionObject3D co) a.Add(co.GetRid()); foreach (var c in x.GetChildren()) Walk(c); }
        Walk(n);
        return a;
    }

    /// <summary>The node's mesh bounds in its own space.</summary>
    static Aabb? LocalBox(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null && mi.Visible) { var bb = t * mi.Mesh.GetAabb(); box = any ? box.Merge(bb) : bb; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3 && c is not CollisionObject3D) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box : null;
    }

    static (bool moved, bool overhang) Seat(PhysicsDirectSpaceState3D space, Node3D n, Godot.Collections.Array<Rid> skip, string label, Vector3? wallSide = null)
    {
        Aabb? __lb = LocalBox(n);
        if (__lb is not { } lb) return (false, false);
        var gt = n.GlobalTransform;
        // the thin horizontal axis of the thing is the one pointing at its wall
        var ax = gt.Basis.X * lb.Size.X; var az = gt.Basis.Z * lb.Size.Z;
        bool useX = ax.Length() < az.Length();
        var axis = (useX ? gt.Basis.X : gt.Basis.Z).Normalized();
        var centre = gt * lb.GetCenter();
        // the half-depth in world units along that axis, and the two in-plane half extents
        float half = (useX ? ax : az).Length() / 2;
        var u = (useX ? gt.Basis.Z * lb.Size.Z : gt.Basis.X * lb.Size.X) / 2;
        var v = gt.Basis.Y * lb.Size.Y / 2;

        // rays that only see front faces: one starting inside a wall otherwise "hits" the face it leaves by
        Vector3? Hit(Vector3 from, Vector3 dir, float len)
        {
            var q = PhysicsRayQueryParameters3D.Create(from, from + dir * len, 1, skip);
            q.HitBackFaces = false; q.HitFromInside = false;
            var r = space.IntersectRay(q);
            return r.Count > 0 ? (Vector3)r["position"] : null;
        }
        // which way is the wall: toward the door's plane for a door reader, else the side nearer a wall
        Vector3 back;
        if (wallSide is { } ws) back = (ws - centre).Dot(axis) >= 0 ? axis : -axis;
        else
        {
            var hp = Hit(centre + axis * -Front, axis, Reach + Front); var hn = Hit(centre - axis * -Front, -axis, Reach + Front);
            float dp = hp is { } a1 ? a1.DistanceTo(centre) : float.MaxValue, dn = hn is { } a2 ? a2.DistanceTo(centre) : float.MaxValue;
            back = dp <= dn ? axis : -axis;
        }
        // from in front of it, back toward the wall: the first face met is the wall's
        var from0 = centre - back * Front;
        if (System.Environment.GetEnvironmentVariable("SEATLOG") == "3")
        {
            var q = PhysicsRayQueryParameters3D.Create(from0, from0 + back * (Front + Reach), 1, skip); q.HitBackFaces = false; q.HitFromInside = false;
            var r = space.IntersectRay(q);
            if (r.Count > 0) { var co = (Node)r["collider"]; GD.Print($"[seat?] {label} centre ray hits {co.GetPath()} at {((Vector3)r["position"] - centre).Dot(back):0.000}"); }
        }
        if (Hit(from0, back, Front + Reach) is not { } wallHit) { GD.Print($"[seat] NO WALL  {label}: nothing within {Reach * 100:0} cm behind it"); return (false, true); }
        float dist = (wallHit - centre).Dot(back);
        if (System.Environment.GetEnvironmentVariable("SEATLOG") == "1") GD.Print($"[seat?] {label} box {lb.Size} half {half:0.000} dist {dist:0.000} centre {centre}");
        float gap = dist - half;   // >0: a gap between its back and the wall; <0: its back is inside the wall
        bool moved = false;
        if (gap > MaxGap) { GD.Print($"[seat] FAR      {label}: the wall is {gap * 100:0.0} cm behind it (a hole or the wrong wall?) - left alone"); return (false, true); }
        if (Mathf.Abs(gap + Embed) > Tolerance)   // floating, or sunk into the wall: either way, back to flush
        {
            float shift = gap + Embed;
            n.GlobalPosition += back * shift;
            centre += back * shift;
            if (SeatLog) GD.Print($"[seat] {label}: gap {gap * 100:0.0} cm -> seated");
            moved = true;
        }
        // the corners of its back face must all have wall behind them
        bool overhang = false; string missing = "";
        var backC = centre + back * (half - 0.004f);
        foreach (var (su, sv) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
        {
            var c = backC + u * su * 0.9f + v * sv * 0.9f;
            if (Hit(c, back, 0.02f) == null) { overhang = true; missing += (su > 0 ? "+u" : "-u") + (sv > 0 ? "+v " : "-v "); }
        }
        if (overhang) GD.Print($"[seat] OVERHANG {label}: part of its back has no wall behind it (an edge, window or doorway); corners {missing}at {centre.ToString("0.00")}, wall-side {back.ToString("0.0")}");
        return (moved, overhang);
    }
}
