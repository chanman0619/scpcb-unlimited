using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// SCP-079's room in the map (user 2026-12-16: "use this room instead of the scbcb 079 room at the bottom of the
/// stairs when 079's room is created"). room079 keeps CB's upper part - the entrance, the long stairs down, the hall
/// with SCP-079's door - but its arched chamber at the bottom of the stairs is cut out of the mesh, and in its place,
/// on its floor, stands the annex's SCP-079 room (Scp079Test: the battery arrays, the tape cabinets, the guard post,
/// the printer), its door where the stairs come down. CB's chamber is 16 x 8 m; the annex room is 8 x 10, so it runs
/// 2 m on south under the neighbouring cell - 2 m under its floor. If a neighbour's own lower level is in that space,
/// CB's chamber stays (Blocked).
/// Coordinates are room-local Godot units (rmesh units x RoomScale x BlitzToMeters, z negated); the module's local
/// frame has its front wall's outer face at z 0, the room running to +z.
/// </summary>
public static class Room079Annex
{
    public const string Room = "room079";
    const float RS = RMesh.RoomScale * Units.BlitzToMeters;

    /// <summary>CB's chamber floor, where its stairs come down.</summary>
    public const float TopY = -705 * RS;
    /// <summary>The bottom of CB's stairs: their centre line (x) and where the chamber's north wall stood (z).</summary>
    public const float StairX = 1460 * RS, WallZ = 10 * RS;
    /// <summary>Where CB's last step's front edge is (room-local z: north of the wall, so negative there).</summary>
    public const float StairFoot = 190 * RS;
    public const float ModuleW = 8f, ModuleD = 10f, ModuleH = 3.4f;
    /// <summary>How high the old opening from the stairs into the chamber goes over the floor: the front is closed to here.</summary>
    public const float OpenTop = 5.4f;

    /// <summary>The room079 the annex room replaced the chamber of (this game), or null.</summary>
    public static RoomInstance? Replaced;

    /// <summary>Whether this game's room079 gets the annex room: the annex SCPs are in the map, and not turned off.</summary>
    public static bool Enabled => Facility.AnnexSpecs != null && !Core.CmdArgs.All.Contains("--cb079");

    /// <summary>Where the module's root goes, room-local: the centre of its front wall's outer face, on its floor.</summary>
    public static Vector3 ModuleAt => new(StairX, TopY, WallZ);

    static Aabb ModuleSpace => new(new Vector3(StairX - ModuleW / 2 - 0.35f, TopY - 0.3f, WallZ - 0.1f), new Vector3(ModuleW + 0.7f, ModuleH + 0.6f, ModuleD + 0.45f));

    /// <summary>In the space the new room takes (room-local).</summary>
    public static bool InSpace(Vector3 local) => ModuleSpace.HasPoint(local);

    /// <summary>CB's chamber, in raw rmesh units: what is cut (by triangle centroid / entity position).</summary>
    /// The box starts at x 440, just outside the chamber's west wall (its floor runs 464..2224): from x 200 it also took the
    /// upper stairwell's right wall, pipes, panels and the SCP-079 sign (x 224..304, y 128..704; user 2026-12-17: "079's top
    /// staircase area has no right wall ... potentially fall outside the map").
    static bool InChamber(System.Numerics.Vector3 p) => p.X > 440 && p.X < 2260 && p.Z > -1070 && p.Z < -10 && p.Y > -800 && p.Y < 600;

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
                    if (InSpace(to * Units.FromBlitz(p, RMesh.RoomScale))) { GD.Print($"room079: {o.Template.Name} at ({o.X:0},{o.Z:0}) has a lower level in the annex room's space: CB's chamber stays"); return true; }
        }
        return false;
    }

    public static Transform3D Placement(RoomInstance r) => new(new Basis(Vector3.Up, Mathf.DegToRad(r.Angle)), Units.FromBlitz(r.X, r.Y, r.Z));

    /// <summary>room079's mesh without its chamber: drawn triangles, collision, lights, props and waypoints in it
    /// dropped.</summary>
    public static RMesh Cut(RMesh m)
    {
        static bool Keep(System.Numerics.Vector3[] p, int a, int b, int c) => !InChamber((p[a] + p[b] + p[c]) / 3);
        var o = new RMesh { HasTriggerBoxes = m.HasTriggerBoxes, TriggerBoxes = m.TriggerBoxes };
        foreach (var s in m.Surfaces)
        {
            var idx = new List<int>(s.Indices.Length);
            for (int i = 0; i + 2 < s.Indices.Length; i += 3)
                if (Keep(s.Positions, s.Indices[i], s.Indices[i + 1], s.Indices[i + 2])) { idx.Add(s.Indices[i]); idx.Add(s.Indices[i + 1]); idx.Add(s.Indices[i + 2]); }
                else if (CutLog) LogCut(s.Positions[s.Indices[i]], s.Positions[s.Indices[i + 1]], s.Positions[s.Indices[i + 2]], string.Join(",", s.Textures));
            if (idx.Count == 0) continue;
            o.Surfaces.Add(new RMeshSurface { TextureFlags = s.TextureFlags, Textures = s.Textures, Positions = s.Positions, Uv0 = s.Uv0, Uv1 = s.Uv1, Colors = s.Colors, Indices = idx.ToArray() });
        }
        foreach (var c in m.CollisionSurfaces)
        {
            var idx = new List<int>(c.Indices.Length);
            for (int i = 0; i + 2 < c.Indices.Length; i += 3)
                if (Keep(c.Positions, c.Indices[i], c.Indices[i + 1], c.Indices[i + 2])) { idx.Add(c.Indices[i]); idx.Add(c.Indices[i + 1]); idx.Add(c.Indices[i + 2]); }
            if (idx.Count > 0) o.CollisionSurfaces.Add(new RMeshCollision { Positions = c.Positions, Indices = idx.ToArray() });
        }
        foreach (var e in m.Entities) if (!InChamber(e.Position)) o.Entities.Add(e);
        return o;
    }

    static readonly bool CutLog = Core.CmdArgs.All.Contains("--cut079log");
    /// <summary>--cut079log: a dropped triangle, raw rmesh units, flagged when it reaches outside the chamber box.</summary>
    static void LogCut(System.Numerics.Vector3 a, System.Numerics.Vector3 b, System.Numerics.Vector3 c, string tex)
    {
        var mn = System.Numerics.Vector3.Min(a, System.Numerics.Vector3.Min(b, c)); var mx = System.Numerics.Vector3.Max(a, System.Numerics.Vector3.Max(b, c));
        var n = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(b - a, c - a));
        bool spill = !InChamber(a) || !InChamber(b) || !InChamber(c);
        GD.Print($"cut079 {tex} min ({mn.X:0},{mn.Y:0},{mn.Z:0}) max ({mx.X:0},{mx.Y:0},{mx.Z:0}) n ({n.X:0.0},{n.Y:0.0},{n.Z:0.0}){(spill ? " SPILLS" : "")}");
    }

    /// <summary>Is a Blitz world point in the cut chamber (for the room's waypoints and items)?</summary>
    public static bool InCutChamber(RoomInstance r, float x, float y, float z)
    {
        var local = Placement(r).AffineInverse() * Units.FromBlitz(x, y, z);
        var raw = new System.Numerics.Vector3(local.X / RS, local.Y / RS, -local.Z / RS);   // back to rmesh units
        return InChamber(raw);
    }

    /// <summary>The annex room's front, where CB's stairs come down, built in the module's frame (its front wall's
    /// outer face at z 0, its floor y 0): the front wall the annex gives it is 3 m tall and the module's width, the old
    /// opening into CB's chamber was taller and wider - concrete closes the rest, so nothing shows of the cut-out space
    /// behind; a caged lamp over the door.</summary>
    public static void BuildFront(Node3D moduleRoot)
    {
        var root = new Node3D { Name = "Front079" };
        moduleRoot.AddChild(root);
        var kit = new Annex.AnnexKit(root) { Cage = true };
        var wall = Annex.AnnexKit.Mat("concretewall.jpg");
        float hw = ModuleW / 2;
        // over the front wall, up to the top of the old opening
        kit.Box(new Vector3(0, (3.0f + OpenTop) / 2, -0.13f), new Vector3(ModuleW + 4f, OpenTop - 3.0f, 0.26f), wall, 2f, true);
        // either side of it, floor to top, out past the stairs
        foreach (int sd in new[] { -1, 1 })
            kit.Box(new Vector3(sd * (hw + 1f), OpenTop / 2, -0.13f), new Vector3(2f, OpenTop, 0.26f), wall, 2f, true);
        // the floor at the foot of the stairs went with the chamber's (one big triangle): the bit between the last
        // step and the door, under the step's front edge a little
        kit.Box(new Vector3(0, -0.05f, -(StairFoot - WallZ) / 2), new Vector3(4.8f, 0.1f, StairFoot - WallZ + 0.02f), Annex.AnnexKit.Mat("concretefloor.jpg"), 2f, true);
        kit.Light(new Vector3(0, 3.6f, -1.2f), new Color(1f, 0.92f, 0.8f), 0.8f, 7f);
    }
}
