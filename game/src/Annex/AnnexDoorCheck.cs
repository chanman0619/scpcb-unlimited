using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Test hook --annex-doorcheck (with --annex-set=all): at frame 62 checks every sliding door (CB's normal kind) in every
/// module for a pocket to slide into: the leaves run sideways about a leaf's width each way, so wall must stand on both sides
/// of the frame along that run. Where there isn't (a short partition, a window or corner beside the door), the leaves slide
/// out into the open - those want the up/down variant (DoorNode.Vertical) (user 2026-12-17).
/// </summary>
public partial class Annex
{
    void DoorCheck()
    {
        var space = GetWorld3D().DirectSpaceState;
        int bad = 0, seen = 0;
        foreach (var d in Facility.Doors.ToList())
        {
            if (!GodotObject.IsInstanceValid(d) || d.Data.Kind != 0 || d.Vertical) continue;   // up/down leaves need no pocket
            var m = Modules.FirstOrDefault(x => x.InsideLocal(x.L(d.GlobalPosition), 0.3f));
            if (m == null) continue;
            seen++;
            var across = d.GlobalBasis.X.Normalized(); across.Y = 0; across = across.Normalized();
            var normal = across.Cross(Vector3.Up).Normalized();
            string missing = "";
            foreach (float side in new[] { -1f, 1f })
                foreach (float off in new[] { 0.95f, 1.25f, 1.5f })
                {
                    var p = d.GlobalPosition + across * side * off + Vector3.Up * 1.2f;
                    var q = PhysicsRayQueryParameters3D.Create(p + normal * 0.35f, p - normal * 0.35f, 1);
                    var q2 = PhysicsRayQueryParameters3D.Create(p - normal * 0.35f, p + normal * 0.35f, 1);
                    if (space.IntersectRay(q).Count == 0 && space.IntersectRay(q2).Count == 0) { missing += $"{(side < 0 ? "L" : "R")}{off:0.00} "; }
                }
            if (missing == "") continue;
            bad++;
            var l = m.L(d.GlobalPosition);
            GD.Print($"doorcheck SCP-{m.Number} door at ({l.X:0.0}, {l.Z:0.0}): no wall for the leaves at {missing.Trim()} - make it Vertical (up/down)?");
        }
        GD.Print($"doorcheck: {seen} sliding doors in {Modules.Count} modules, {bad} without a pocket");
    }
}
