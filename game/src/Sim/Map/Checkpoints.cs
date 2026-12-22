using System.Collections.Generic;
using System.Linq;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>
/// The checkpoints of layout 7 (user 2026-12-22): the way into a Super Heavy Containment Zone (SHCZ) is a checkpoint -
/// CB's checkpoint room in the zone's bare metal, its two lanes shut by heavy containment doors that take a Level 4 card -
/// and the way between the Entrance Zone and a Living Quarters Zone is a security hall with walk-through metal detectors
/// (World/CheckpointRooms.cs, World/MetalDetectors.cs). In both, room-local +z (Godot) is the way in.
/// </summary>
public static class Checkpoints
{
    public const string Shz = "checkpoint_shz", Lqz = "checkpoint_lqz";
    /// <summary>The detector arches' middles across the hall (room-local metres, at z 0) and their clear width.</summary>
    public const float ArchX = 0.85f, ArchW = 1.0f;

    public static void AddTemplates(List<RoomTemplate> list)
    {
        if (list.Exists(t => t.Name == Shz) || list.Find(t => t.Name == "checkpoint2") is not { } cp) return;
        var t = new RoomTemplate
        {
            Id = list.Count, Name = Shz, Description = "The checkpoint into a Super Heavy Containment Zone.", MeshPath = cp.MeshPath, Shape = cp.Shape,
            Commonness = 0, Large = cp.Large, DisableDecals = cp.DisableDecals, UseLightCones = cp.UseLightCones, DisableOverlapCheck = cp.DisableOverlapCheck,
        };
        t.Zones[0] = 2;
        list.Add(t);
    }
}

public sealed partial class MapGenerator
{
    /// <summary>Layout 7: link cells that hold a checkpoint of their own: the room, and the way in from the cell.</summary>
    readonly Dictionary<(int x, int y), (string name, int dx, int dy)> _linkRoom = new();
    public int LinkRooms;
    public readonly List<string> LinkProblems = new();

    /// <summary>The angle that turns a room's local +z (Godot; Blitz -z) toward a grid direction.</summary>
    static int AngleToward(int dx, int dy) => dx > 0 ? 90 : dx < 0 ? 270 : dy > 0 ? 180 : 0;

    void AddLinkRoom(int cx, int cy, string name, ZoneRegion inner)
    {
        // the gap cell is one step from the inner region's edge
        int dx = cx < inner.X0 ? 1 : cx > inner.X1 ? -1 : 0, dy = dx != 0 ? 0 : cy < inner.Y0 ? 1 : -1;
        _linkRoom[(cx, cy)] = (name, dx, dy);
        _fixedName[(cx, cy)] = name;
    }

    RoomInstance? CreateLinkRoom(int x, int y, int zone)
    {
        var (name, dx, dy) = _linkRoom[(x, y)];
        bool straight = _t[x + dx, y + dy] > 0 && _t[x - dx, y - dy] > 0, sides = _t[x + dy, y + dx] > 0 || _t[x - dy, y - dx] > 0;
        if (!straight || sides) LinkProblems.Add($"{name}@({x},{y}) {(straight ? "opened at the side" : "a dead end")}");
        var r = CreateRoom(zone, Room2, x * 8, 0, y * 8, name);
        if (r != null) { r.Angle = AngleToward(dx, dy); LinkRooms++; }
        return r;
    }
}
