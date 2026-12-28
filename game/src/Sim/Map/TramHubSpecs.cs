using System.Collections.Generic;
using System.Numerics;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>
/// The tram hub (user design 2026-12-12): a 2x2-cell hall, one per zone, with a decorative tram line along one
/// wall behind a barrier nobody can climb, two Level 3 heavy containment doors through to annex SCP rooms and
/// four ordinary doors out to corridors or other rooms. Shared by the generator (MapGenerator.TramHub.cs), the
/// filler and the builder (World/TramHub.cs), so doors, loot and geometry agree.
///
/// Grid: the hub's cells are (X0..X0+1, Y0..Y0+1). Its 8 edges run clockwise from the north-west:
/// N (y-1) west then east, E (x+1) north then south, S (y+1) east then west, W (x-1) south then north;
/// edge e lies on side e / 2 (0 N, 1 E, 2 S, 3 W). Kinds: 'D' door, 'H' heavy door to an annex room, 'W' wall.
/// The track runs along side TrackSide, whose two edges are always walls.
/// Hub-local Godot metres (the builder): origin at the hub's middle, +x grid east, +z grid north.
/// </summary>
public sealed class TramHubPlacement
{
    public int X0, Y0, Zone, Region = -1, TrackSide;
    public readonly char[] Edges = { 'W', 'W', 'W', 'W', 'W', 'W', 'W', 'W' };
    /// <summary>The annex SCP behind each 'H' edge.</summary>
    public readonly string[] Module = new string[8];
    public readonly List<RoomInstance> Rooms = new();
    public string Code => $"{Zone}{TrackSide}{new string(Edges)}";
    public override string ToString() => $"tram hub {TramHubSpecs.ZoneLabel(Zone)} @({X0},{Y0}) track {"NESW"[TrackSide]} [{new string(Edges)}] {string.Join(",", Module)}";
}

public static class TramHubSpecs
{
    public const string Prefix = "tramhub_";
    public const int HeavyKey = 3;
    /// <summary>How far inside the hub wall the heavy door stands (Blitz units; a 3 m vestibule).</summary>
    public const float HeavyInset = 1.5f;
    public const float HalfM = 16f;

    public static bool Is(string name) => name.StartsWith(Prefix);
    public static string ZoneLabel(int zone) => zone switch { 1 => "HCZ", 2 => "EZ", _ => "LCZ" };

    /// <summary>Template name for one of a hub's four cells (quadrant q = dx + 2 dy).</summary>
    /// <summary>Lower case: CreateRoom looks templates up lower-cased (with the edge letters upper case every
    /// lookup missed and CB's random Room1s stood in the hub's cells).</summary>
    public static string TemplateName(TramHubPlacement h, int q) => $"{Prefix}{h.Code}_{q}".ToLowerInvariant();

    /// <summary>Parse a template name back: zone, track side, edges, quadrant.</summary>
    public static (int zone, int track, string edges, int q) Parse(string name)
    {
        var s = name[Prefix.Length..];
        return (s[0] - '0', s[1] - '0', s.Substring(2, 8).ToUpperInvariant(), s[^1] - '0');
    }

    public static readonly (int dx, int dy)[] SideDir = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    /// <summary>Edge e's hub cell and the cell outside it (grid).</summary>
    public static ((int x, int y) hub, (int x, int y) outside) EdgeCells(int x0, int y0, int e)
    {
        int k = e % 2;
        (int, int) hub = (e / 2) switch
        {
            0 => (x0 + k, y0),
            1 => (x0 + 1, y0 + k),
            2 => (x0 + 1 - k, y0 + 1),
            _ => (x0, y0 + 1 - k),
        };
        var (dx, dy) = SideDir[e / 2];
        return (hub, (hub.Item1 + dx, hub.Item2 + dy));
    }

    /// <summary>A door on edge e, inset Blitz units into the hub: position (Blitz x, z) and CB door angle.</summary>
    public static (float x, float z, float angle) EdgeDoor(int x0, int y0, int e, float inset)
    {
        var (hub, o) = EdgeCells(x0, y0, e);
        float bx = (hub.x + o.x) * 4f, bz = (hub.y + o.y) * 4f;
        var (dx, dy) = SideDir[e / 2];
        bx -= dx * inset; bz -= dy * inset;
        return (bx, bz, dx != 0 ? 90 : 0);
    }

    /// <summary>Edge index in the canonical frame (track along the south wall, side 2).</summary>
    public static int Canonical(int e, int track) => ((e - 2 * track + 4) % 8 + 8) % 8;

    /// <summary>Hub-local rotation (radians, about +y) taking the canonical frame (track south, -z) to the real one.</summary>
    public static float Yaw(int track) => track switch { 0 => System.MathF.PI, 1 => -System.MathF.PI / 2, 3 => System.MathF.PI / 2, _ => 0 };

    /// <summary>Canonical edge e's middle on the hub wall (hub-local Godot metres, canonical frame) and its inward normal.</summary>
    public static (Vector2 at, Vector2 inward) CanonicalEdge(int e)
    {
        int k = e % 2;
        return (e / 2) switch
        {
            0 => (new Vector2(k == 0 ? -8 : 8, HalfM), new Vector2(0, -1)),
            1 => (new Vector2(HalfM, k == 0 ? 8 : -8), new Vector2(-1, 0)),
            2 => (new Vector2(k == 0 ? 8 : -8, -HalfM), new Vector2(0, 1)),
            _ => (new Vector2(-HalfM, k == 0 ? -8 : 8), new Vector2(1, 0)),
        };
    }

    // ---- layout of the canonical hall (track south): the trench, the platform barrier
    public const float TrackZ0 = -16f, TrackZ1 = -9.4f, PlatformEdgeZ = -9.4f, TrackDepth = 1.2f, Height = 7f;

    /// <summary>Loot spots (canonical hub-local metres; y = the surface): the platform benches, the kiosk counter (north-west
    /// corner, either side of the monitor and keyboard), the crates' lids by the west wall's middle, the floor. Each one
    /// stands on its surface's collider, never inside it (an item starting inside a collider falls through it: user
    /// report 2026-12-21, loot under the benches and inside the crates). Clear of every edge's door and heavy-door vestibule (the
    /// walls' +-8 m stretches) and of the power room (north-east corner).</summary>
    public static readonly Vector3[] LootSpots =
    {
        new(-10.5f, 0.46f, -4.85f), new(-4.5f, 0.46f, -4.85f), new(4.5f, 0.46f, -4.85f), new(10.5f, 0.46f, -4.85f),
        new(-15.3f, 1.0f, 13.1f), new(-13.1f, 1.0f, 13.1f), new(-14.8f, 0.645f, -0.7f), new(-14.6f, 0.245f, 0.9f),
        new(0.4f, 0.02f, 3.2f), new(-2.0f, 0.02f, 9.0f),
    };

    // ---- the hall (World/TramHub.cs builds it; World/TramNetwork.cs runs it)
    /// <summary>The walls' inner faces (0.2 m thick to the cell edges, the doors centred in them).</summary>
    public const float Inner = 15.9f;
    /// <summary>The track's middle (canonical z) and the parked car's half length.</summary>
    public const float TrackMidZ = -11.0f, CarHalfL = 6.5f;
    /// <summary>The power room (north-east corner) and the console at the platform edge.</summary>
    public static readonly Vector3 PowerRoomMin = new(12.4f, 0, 12.4f), ConsoleAt = new(0, 0, -8.55f);
    /// <summary>Where a rider steps off at a hub: on the platform, facing the console.</summary>
    public static readonly Vector3 ArrivalAt = new(0, 0, -6.6f);
    /// <summary>The power lever on the power room's east wall.</summary>
    public static readonly Vector3 PowerLeverAt = new(Inner - 0.145f, 1.3f, 14.1f);

    public static readonly (string name, string temp, int w)[] Loot =
    {
        ("9V Battery", "bat", 6), ("Radio Transceiver", "radio", 3), ("S-NAV 300 Navigator", "nav", 2), ("S-NAV 310 Navigator", "nav", 1), ("First Aid Kit", "firstaid", 3),
        ("Gas Mask", "gasmask", 2), ("Level 2 Key Card", "key2", 2), ("Quarter", "25ct", 4),   // no Level 3 or higher cards (user 2026-12-19)
        ("Cup", "cup", 2), ("Ballistic Vest", "vest", 1), ("Empty Cup", "emptycup", 2), ("Night Vision Goggles", "nvgoggles", 1),
        ("Wallet", "wallet", 2), ("Medical Bag", "medbag", 1),   // user 2026-12-14
    };

    public static void EnsureTemplate(List<RoomTemplate> list, string name, int zone)
    {
        if (list.Exists(t => t.Name == name)) return;
        var t = new RoomTemplate { Id = list.Count, Name = name, Description = "Tram hub", Shape = RoomShape.Room1, Commonness = 0, DisableDecals = true, DisableOverlapCheck = true };
        t.Zones[0] = zone + 1;
        list.Add(t);
    }

    const float RawPerM = 2048f / 8f / 2f;
    public static (Vector3 min, Vector3 max) Extents() => (new Vector3(-8, -TrackDepth, -8) * RawPerM, new Vector3(8, Height, 8) * RawPerM);
    public static List<(Vector3, Vector3, Vector3)> FloorTris()
    {
        float w = 8 * RawPerM;
        Vector3 a = new(-w, 0, -w), b = new(w, 0, -w), c = new(w, 0, w), d = new(-w, 0, w);
        return new() { (a, b, c), (a, c, d) };
    }
}
