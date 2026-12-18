using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Sim.Map;
using ScpcbD.Formats;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// room2servers2's lower-level door (CB's x-509, y-768, z-1037) opens onto nothing: the rmesh stops at the cell edge
/// (user 2026-12-14: "make it path with something in map gen"). Behind it this builds a server maintenance room under
/// the neighbouring cell, 6 m below its floor: racks, a repair bench with spare parts. RoomFiller puts its loot and
/// waypoints; if the neighbour has its own lower level in that space, the room is left out and the door locked.
/// Coordinates are the room's own (fill-time) frame in Godot metres: the door at (-3.98, -6.0, +8.1), the room
/// running on along +z.
/// </summary>
public static class ServerBasement
{
    public const string Room = "room2servers2";
    /// <summary>The basement's floor height and its inner box (x0, z0, x1, z1), room-local Godot metres.</summary>
    public const float FloorY = -6.0f, X0 = -6.5f, X1 = -1.5f, Z0 = 8.3f, Z1 = 14.3f, H = 2.9f, DoorX = -3.98f;

    /// <summary>The space the basement takes, walls included, room-local.</summary>
    public static Aabb Space => new(new Vector3(X0 - 0.25f, FloorY - 0.25f, Z0 - 0.2f), new Vector3(X1 - X0 + 0.5f, H + 0.5f, Z1 - Z0 + 0.45f));

    public static bool InSpace(Vector3 local) => Space.Grow(0.05f).HasPoint(local);

    public static Node3D Build()
    {
        var root = new Node3D { Name = "ServerBasement", Position = new Vector3(0, FloorY, 0) };
        var kit = new AnnexKit(root);
        var floor = AnnexKit.Mat("concretefloor.jpg"); var wall = AnnexKit.Mat("concretewall.jpg"); var ceil = AnnexKit.Mat("metal3.jpg");
        var open = new AnnexKit.Openings().Door(0, DoorX, Annex.Annex.DoorHoleW, Annex.Annex.DoorHoleH);
        kit.Room(X0, Z0, X1, Z1, 0, H, floor, wall, ceil, open);

        var rack = AnnexKit.Mat("metal3.jpg", new Color(0.55f, 0.57f, 0.6f));
        var face = AnnexKit.Flat(new Color(0.08f, 0.09f, 0.1f));
        var green = AnnexKit.Flat(new Color(0.2f, 1f, 0.3f), true); var amber = AnnexKit.Flat(new Color(1f, 0.7f, 0.15f), true);
        var steel = AnnexKit.Mat("whitewall.jpg", new Color(0.55f, 0.57f, 0.6f));
        var rng = new System.Random(2027);
        // server racks down the +x wall, 10 cm apart, 5 cm off the wall
        for (int i = 0; i < 5; i++)
        {
            float z = Z0 + 0.95f + i * 1.0f, x = X1 - 0.05f - 0.3f;
            kit.Box(new Vector3(x, 1.0f, z), new Vector3(0.6f, 2.0f, 0.9f), rack, 1f);
            kit.Box(new Vector3(x - 0.302f, 1.0f, z), new Vector3(0.002f, 1.84f, 0.8f), face, 1f, false);   // the dark front, 2 mm proud
            for (int k = 0; k < 7; k++)   // status lights
                kit.Box(new Vector3(x - 0.306f, 0.35f + k * 0.24f, z - 0.3f + (float)rng.NextDouble() * 0.15f), new Vector3(0.004f, 0.018f, 0.018f), rng.Next(4) == 0 ? amber : green, 1f, false);
        }
        // the repair bench along the -x wall (top at 0.92, where RoomFiller's parts lie), a cabinet at the far end
        float bx = X0 + 0.05f + 0.4f;
        kit.Box(new Vector3(bx, 0.9f, 11.3f), new Vector3(0.8f, 0.04f, 2.6f), steel, 1f, false);
        foreach (float bz in new[] { 10.05f, 12.55f })
            foreach (float dx in new[] { -0.34f, 0.34f })
                kit.Box(new Vector3(bx + dx, 0.44f, bz), new Vector3(0.05f, 0.88f, 0.05f), steel, 1f, false);
        kit.Collider(new Vector3(bx, 0.46f, 11.3f), new Vector3(0.8f, 0.92f, 2.6f));
        kit.Box(new Vector3(bx - 0.1f, 1.12f, 12.2f), new Vector3(0.35f, 0.38f, 0.42f), rack, 1f);   // a terminal
        kit.Box(new Vector3(bx + 0.077f, 1.14f, 12.2f), new Vector3(0.002f, 0.26f, 0.34f), AnnexKit.Flat(new Color(0.15f, 0.35f, 0.3f), true), 1f, false);
        kit.Box(new Vector3(X0 + 0.05f + 0.3f, 1.0f, Z1 - 0.05f - 0.45f), new Vector3(0.6f, 2.0f, 0.9f), steel, 1f);   // electrical cabinet
        // cable tray along the ceiling over the racks
        kit.Box(new Vector3(X1 - 0.55f, H - 0.2f, (Z0 + Z1) / 2), new Vector3(0.3f, 0.05f, Z1 - Z0 - 0.1f), steel, 1f, false);
        int li = 0;
        foreach (float z in new[] { 10.0f, 13.0f }) kit.Light(new Vector3(-4.0f, H - 0.15f, z), new Color(0.9f, 0.95f, 1f), 0.8f, 7).Name = $"Omni_{li++}";
        kit.Plate("SERVER MAINTENANCE", new Vector3(DoorX, Annex.Annex.DoorHoleH + 0.2f, Z0 + 0.006f), 0, 1.6f, AnnexPlates.Style.Black);
        return root;
    }

    /// <summary>Does any other room's mesh reach into the basement's space? world: the room's placement.</summary>
    public static bool Blocked(RoomInstance r, IEnumerable<RoomInstance> rooms, System.Func<RoomTemplate, RMesh?> mesh)
    {
        var xf = Placement(r).AffineInverse();
        var here = Units.FromBlitz(r.X, r.Y, r.Z);
        foreach (var o in rooms)
        {
            if (o == r || MapGenerator.IsAnnex(o.Template) || Units.FromBlitz(o.X, o.Y, o.Z).DistanceTo(here) > 30f) continue;
            if (mesh(o.Template) is not { } m) continue;
            var to = xf * Placement(o);
            foreach (var s in m.Surfaces)
                foreach (var p in s.Positions)
                    if (InSpace(to * Units.FromBlitz(p, RMesh.RoomScale))) return true;
        }
        return false;
    }

    static Transform3D Placement(RoomInstance r) => new(new Basis(Vector3.Up, Mathf.DegToRad(r.Angle)), Units.FromBlitz(r.X, r.Y, r.Z));
}
