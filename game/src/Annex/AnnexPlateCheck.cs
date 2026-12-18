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
    void PlateCheck()
    {
        var space = GetWorld3D().DirectSpaceState;
        int bad = 0, seen = 0;
        foreach (var m in Modules)
            foreach (var (n, what) in m.WallMounts)
            {
                if (!GodotObject.IsInstanceValid(n) || !n.Name.ToString().StartsWith("Plate")) continue;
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
                    if (space.IntersectRay(qc).Count > 0) { why += $"{(sx < 0 ? "left" : "right")} edge covered; "; }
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
        GD.Print($"platecheck: {seen} plates in {Modules.Count} modules, {bad} suspects");
    }
}
