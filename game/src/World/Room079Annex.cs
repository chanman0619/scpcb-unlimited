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
    public const float ModuleW = 8f, ModuleD = 10f, ModuleH = 3.4f;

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

    /// <summary>room079's own materials for the annex room (user 2026-12-22: "give this room the same textures as the
    /// original"), at the size CB's mesh lays them: the chamber's tile floor, white plaster and bare concrete vault.</summary>
    public static Material Floor => Scaled("tilefloor.jpg", 2.8f);
    public static Material Wall => Scaled("white.jpg", 1.6f);
    public static Material Ceiling => Scaled("concretefloor.jpg", 2.0f);
    static readonly Dictionary<string, StandardMaterial3D> _mats = new();
    static Material Scaled(string tex, float metres)
    {
        if (_mats.TryGetValue(tex, out var m) && GodotObject.IsInstanceValid(m)) return m;
        m = (StandardMaterial3D)Annex.AnnexKit.Mat(tex).Duplicate();
        m.Uv1Scale = Vector3.One * (2f / metres);   // the kit lays a texture every 2 m
        return _mats[tex] = m;
    }

    /// <summary>The annex room's front, where CB's stairs come down, built in the module's frame (its front wall's
    /// outer face at z 0, its floor y 0). CB's chamber was wider than its stairs and ran 1.2 m on past their foot, so with
    /// it cut away that strip lay open to nothing on both sides (user 2026-12-22: "cuts open walls and floors around its
    /// doorway area"): a lobby closes it - walls from the stairwell's own to the front wall, the floor, a ceiling at the
    /// stairwell's opening - and the wall over the door goes up to it. The landing's observation window looked into the
    /// chamber: steel shutters are down over it.</summary>
    public static void BuildFront(Node3D moduleRoot)
    {
        var root = new Node3D { Name = "Front079" };
        moduleRoot.AddChild(root);
        var kit = new Annex.AnnexKit(root) { Cage = true };
        // raw rmesh units to the module's frame
        static float X(float x) => x * RS - StairX;
        static float Y(float y) => y * RS - TopY;
        static float Z(float z) => -z * RS - WallZ;   // (rmesh z runs the other way: the front wall is at raw z -10)
        // the stairwell: its walls' inner faces, where they end, the underside of the beam over its opening
        float x0 = X(1168) + 0.004f, x1 = X(1752) - 0.004f, zEnd = Z(160), top = Y(-32) - 0.004f;
        const float T = 0.2f;
        // over the front wall, up to the ceiling
        kit.Box(new Vector3((x0 + x1) / 2, (3.0f + top) / 2, -0.13f), new Vector3(x1 - x0 + 2 * T - 0.01f, top - 3.0f, 0.26f), Wall, 2f, true);
        // either side
        kit.Box(new Vector3(x0 - T / 2, top / 2, zEnd / 2), new Vector3(T, top + 0.09f, -zEnd - 0.01f), Wall, 2f, true);
        kit.Box(new Vector3(x1 + T / 2, top / 2, zEnd / 2), new Vector3(T, top + 0.09f, -zEnd - 0.01f), Wall, 2f, true);
        kit.Box(new Vector3((x0 + x1) / 2, top + T / 2, zEnd / 2), new Vector3(x1 - x0 + 2 * T + 0.01f, T, -zEnd), Ceiling, 2f, true);
        // the floor went with the chamber's (one big triangle): up to CB's last step, under its front edge a little
        kit.Box(new Vector3((x0 + x1) / 2, -0.05f, Z(190) / 2), new Vector3(x1 - x0 + 2 * T + 0.01f, 0.1f, -Z(190)), Floor, 2f, true);
        kit.Light(new Vector3(0, 3.6f, -1.2f), new Color(1f, 0.92f, 0.8f), 0.8f, 7f);
        // the observation window's shutters: behind the glass, slats across, both panes
        float w0 = X(456), w1 = X(1130), wy0 = Y(-350), wy1 = Y(-130), wz = Z(150);
        var steel = Annex.AnnexKit.Mat("dirtymetal.jpg");
        kit.Box(new Vector3((w0 + w1) / 2, (wy0 + wy1) / 2, wz + 0.05f), new Vector3(w1 - w0, wy1 - wy0, 0.06f), steel, 2f, true);
        for (float y = wy0 + 0.06f; y < wy1; y += 0.12f)
            kit.Box(new Vector3((w0 + w1) / 2, y, wz + 0.012f), new Vector3(w1 - w0, 0.085f, 0.03f), steel, 2f, false);
    }
}
