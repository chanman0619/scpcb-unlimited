using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// Test hook --annex-platecheck (with --annex-set=all): at frame 70, after AnnexSeat has seated the wall mounts (it logs
/// "[seat] NO WALL" / "[seat] OVERHANG" for plates with nothing or only part of a wall behind them), checks every plate a
/// module hangs for being readable where it is (user 2026-12-17): its face must look into open space, not into a wall or a
/// prop right in front of it; it mustn't sit on a door's frame (or where the leaves run); it shouldn't be so high or low
/// it can't be read. One "platecheck" line per suspect, then a summary.
/// </summary>
public partial class Annex
{
    /// <summary>Signs, readouts, camera screens and door buttons against each other, and buttons against the walls beside them
    /// (user 2026-12-23: "the signs and screens need to be aligned better", "one of the doors buttons is in the connecting wall").
    /// --aligncheck=list also prints where every one of them is.</summary>
    void AlignCheck()
    {
        var space = GetWorld3D().DirectSpaceState; bool list = Args.Contains("--aligncheck=list"); int bad = 0;
        foreach (var m in Modules)
        {
            var things = new System.Collections.Generic.List<(string what, Aabb box)>();
            void Add(string what, Node3D n) { var b = n.GlobalTransform * AnnexModule.MeshBox(n); things.Add((what, b)); if (list) GD.Print($"align SCP-{m.Number} {what} at {m.L(b.GetCenter()).ToString("0.00")} size {b.Size.ToString("0.00")}"); }
            foreach (var (n, what) in m.WallMounts) if (GodotObject.IsInstanceValid(n)) Add("\"" + what + "\"", n);
            foreach (var c in m.Root.GetChildren()) if (c is Node3D n && n.HasMeta(Sn.Of("readout")) && !m.WallMounts.Any(w => w.node == n)) Add("readout", n);
            foreach (var cam in SecurityCam.All) if (GodotObject.IsInstanceValid(cam) && cam.ScreenHolder is { } h && GodotObject.IsInstanceValid(h) && m.InsideLocal(m.L(h.GlobalPosition))) Add("camera screen", h);
            foreach (var d in Facility.Doors)
            {
                if (!GodotObject.IsInstanceValid(d) || !m.InsideLocal(m.L(d.GlobalPosition), 0.3f)) continue;
                for (int i = 0; i < 2; i++) if (d.Buttons[i] is { } b)
                {
                    Add("button" + i, b); var box = things[^1].box; var at = box.GetCenter(); var dl = d.GlobalTransform.AffineInverse() * at; var front = (d.GlobalBasis.Z.Normalized() * Mathf.Sign(dl.Z)).Normalized(); var side = front.Cross(Vector3.Up);
                    foreach (int s in new[] { -1, 1 }) { var from = at + front * 0.05f; var hit = space.Cast(PhysicsRayQueryParameters3D.Create(from, from + side * s * 0.16f, 1u)); if (hit.Count > 0) { bad++; GD.Print($"align SCP-{m.Number} button{i} at {m.L(at).ToString("0.00")} is {from.DistanceTo((Vector3)hit["position"]) * 100:0} cm from a side wall"); } }
                    if (space.IntersectPoint(new PhysicsPointQueryParameters3D { Position = at + front * 0.06f, CollisionMask = 1 }).Count > 0) { bad++; GD.Print($"align SCP-{m.Number} button{i} at {m.L(at).ToString("0.00")} is INSIDE a wall"); }
                }
            }
            for (int i = 0; i < things.Count; i++) for (int j = i + 1; j < things.Count; j++) if (things[i].box.Grow(0.015f).Intersects(things[j].box)) { bad++; GD.Print($"align SCP-{m.Number} {things[i].what} overlaps {things[j].what} at {m.L(things[j].box.GetCenter()).ToString("0.00")}"); }
        }
        GD.Print($"align: {bad} suspects");
    }

    void PlateCheck()
    {
        var space = GetWorld3D().DirectSpaceState;
        int bad = 0, seen = 0;
        foreach (var m in Modules)
            foreach (var (n, what) in m.WallMounts)
            {
                if (!GodotObject.IsInstanceValid(n) || !n.HasMeta(Sn.Of("plate"))) continue;
                seen++;
                var box = n.GetChildren().OfType<MeshInstance3D>().Select(c => c.Mesh).OfType<BoxMesh>().FirstOrDefault();
                var size = box?.Size ?? new Vector3(0.5f, 0.3f, 0.01f);
                var c0 = n.GlobalPosition;
                var front = n.GlobalBasis.Z.Normalized();
                var l = m.L(c0);
                string why = "";
                // the face into open space
                var excl = new Godot.Collections.Array<Rid>();
                var q = PhysicsRayQueryParameters3D.Create(c0 + front * 0.02f, c0 + front * 0.7f, 1u | DoorNode.DoorLayer);
                var hit = space.IntersectRay(q);
                if (hit.Count > 0) why += $"face blocked {c0.DistanceTo((Vector3)hit["position"]):0.00} m in front ({((Node)hit["collider"]).Name}); ";
                // corners of the face too: half of it behind a corner is unreadable
                foreach (float sx in new[] { -0.45f, 0.45f })
                {
                    var corner = c0 + n.GlobalBasis.X.Normalized() * sx * size.X;
                    var qc = PhysicsRayQueryParameters3D.Create(corner + front * 0.02f, corner + front * 0.35f, 1u | DoorNode.DoorLayer);
                    if (space.CastHits(qc)) { why += $"{(sx < 0 ? "left" : "right")} edge covered; "; }
                }
                // on a door's frame or where its leaves run
                foreach (var d in Facility.Doors)
                {
                    if (!GodotObject.IsInstanceValid(d) || d.GlobalPosition.DistanceTo(c0) > 4) continue;
                    var dl = d.GlobalTransform.AffineInverse() * c0;
                    float half = 0.7f * (d.Data.Kind * 2 + 1) + 0.12f + size.X / 2;
                    float top = (d.Data.Kind == 0 ? 2.55f : 3.4f) + size.Y / 2;
                    if (Mathf.Abs(dl.X) < half && dl.Y - d.GlobalPosition.Y < top && Mathf.Abs(dl.Z) < 0.4f) { why += $"on a door frame (door at {m.L(d.GlobalPosition).ToString("0.0")}); "; break; }
                }
                float y = l.Y;
                if (y - size.Y / 2 < 0.35f) why += $"too low ({y:0.00} m); ";
                if (y + size.Y / 2 > 3.4f) why += $"too high ({y:0.00} m); ";
                if (why == "") continue;
                bad++;
                GD.Print($"platecheck SCP-{m.Number} \"{what}\" at ({l.X:0.0}, {l.Y:0.0}, {l.Z:0.0}): {why.TrimEnd(' ', ';')}");
            }
        // every wall mount and readout, plate or not: seen from in front of it, is a wall in the way? A sign hung on the corridor's face
        // of the front wall (z 0) looks into the wall's empty middle, so the checks above pass it (user 2026-12-25: 136-145's signs)
        foreach (var m in Modules)
        {
            var mounts = m.WallMounts.Where(w => GodotObject.IsInstanceValid(w.node)).Select(w => (n: w.node, w.what)).ToList();
            foreach (var c in m.Root.GetChildren()) if (c is Node3D r && r.HasMeta(Sn.Of("readout")) && !mounts.Any(w => w.n == r)) mounts.Add((r, "readout"));
            foreach (var (n, what) in mounts)
            {
                seen++;
                float s = n.HasMeta(Sn.Of("plate")) || n.HasMeta(Sn.Of("readout")) ? 1 : -1;   // annex wall models face -z
                var f = n.GlobalBasis.Z.Normalized() * s; var c0 = n.GlobalPosition; var l = m.L(c0);
                var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(c0 + f * 0.6f, c0 + f * 0.005f, 1u));
                string why = hit.Count > 0 && c0.DistanceTo((Vector3)hit["position"]) > 0.03f ? $"behind {((Node)hit["collider"]).Name}, {c0.DistanceTo((Vector3)hit["position"]):0.00} m in front of it" : l.Z < 0.2f && m.InsideLocal(l) ? "on the corridor side of the front wall" : "";
                if (why == "") continue;
                bad++; GD.Print($"platecheck SCP-{m.Number} \"{what}\" at ({l.X:0.0}, {l.Y:0.0}, {l.Z:0.00}): {why}");
            }
        }
        GD.Print($"platecheck: {seen} plates in {Modules.Count} modules, {bad} suspects");
        AlignCheck();
    }
}
