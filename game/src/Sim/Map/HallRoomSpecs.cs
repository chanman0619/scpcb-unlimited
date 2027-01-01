using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>
/// Alternate rooms (user 2026-12-26: "add variation rooms for crossroad rooms like multi-catwalk areas, lowered ceiling with
/// a giant slow moving fan ..., alternate rooms for hallways in every zone, and living quarter rooms that match its zone, no
/// offices in this zone unless they are private rooms"). From layout 12: the generator gives them to ordinary cells (those
/// holding none of CB's named rooms); World.HallRooms builds them, no .rmesh. Room-local coordinates are Godot metres.
/// A shape's openings at angle 0: Room1 +z; Room2 +z and -z; Room3 +x, -x, +z; Room4 all four.
/// </summary>
public static class HallRoomSpecs
{
    public const string Prefix = "hallvar_";
    /// <summary>Region kinds a room is for: any ordinary region of its zone type, a Super Heavy Zone, a Living Quarters Zone.</summary>
    public const int Normal = MapGenerator.KindNormal, Shz = MapGenerator.KindShz, Lqz = MapGenerator.KindLqz;

    /// <param name="Zone">CB zone 1-3, 0 = any.</param>
    /// <param name="W">Chance in a hundred that an ordinary cell of its shape, zone and kind holds it.</param>
    public sealed record Spec(string Name, RoomShape Shape, int Zone, int Kind, int W, string Descr, string Map = "");

    static Spec S(string n, RoomShape s, int z, int k, int w, string d, string map = "") => new(Prefix + n, s, z, k, w, d, map);
    public static readonly Spec[] All =
    {
        // crossroads and junctions: the catwalks and the fan, in every zone but the living quarters
        S("catwalk4", RoomShape.Room4, 0, Normal, 22, "A crossroads under two levels of catwalks."),
        S("fan4", RoomShape.Room4, 0, Normal, 22, "A low, dark crossroads under a giant ventilation fan."),
        S("catwalk3", RoomShape.Room3, 0, Normal, 8, "A junction under two levels of catwalks."),
        S("fan3", RoomShape.Room3, 0, Normal, 8, "A low, dark junction under a giant ventilation fan."),
        S("shzcatwalk4", RoomShape.Room4, 0, Shz, 22, "A Super Heavy crossroads under two levels of catwalks."),
        S("shzfan4", RoomShape.Room4, 0, Shz, 22, "A Super Heavy crossroads under a giant ventilation fan."),
        // hallways
        S("lczglass", RoomShape.Room2, 1, Normal, 9, "A Light Containment corridor between observation windows."),
        S("lczbay", RoomShape.Room2, 1, Normal, 9, "A Light Containment corridor with a waiting bay."),
        S("hcztrench", RoomShape.Room2, 2, Normal, 9, "A Heavy Containment walkway over pipe trenches."),
        S("hczribs", RoomShape.Room2, 2, Normal, 9, "A Heavy Containment corridor braced with steel ribs."),
        S("shzvault", RoomShape.Room2, 2, Shz, 16, "A Super Heavy corridor through armoured frames."),
        S("shzcable", RoomShape.Room2, 2, Shz, 16, "A Super Heavy service corridor lined with cable racks."),
        S("ezgallery", RoomShape.Room2, 3, Normal, 10, "An Entrance Zone gallery with panelled pillars."),
        S("ezwait", RoomShape.Room2, 3, Normal, 10, "An Entrance Zone waiting hall."),
        S("lqzhall", RoomShape.Room2, 3, Lqz, 22, "A Living Quarters corridor of private rooms."),
        S("lqzhall2", RoomShape.Room2, 3, Lqz, 14, "A Living Quarters corridor with alcoves."),
        // living quarters
        S("lqzdorm", RoomShape.Room2, 3, Lqz, 13, "A Living Quarters dormitory.", "DORMITORY"),
        S("lqzcanteen", RoomShape.Room2, 3, Lqz, 10, "A Living Quarters kitchen and dining room.", "DINING"),
        S("lqzlounge", RoomShape.Room2, 3, Lqz, 11, "A Living Quarters lounge.", "LOUNGE"),
        S("lqzwash", RoomShape.Room2, 3, Lqz, 9, "A Living Quarters laundry and washroom.", "LAUNDRY"),
        S("lqzgym", RoomShape.Room2, 3, Lqz, 9, "A Living Quarters gym.", "GYM"),
        S("lqzroom", RoomShape.Room1, 3, Lqz, 55, "A private bedroom."),
        S("lqzsuite", RoomShape.Room1, 3, Lqz, 45, "A senior researcher's private room."),
        S("lqzcommons3", RoomShape.Room3, 3, Lqz, 45, "A Living Quarters common room.", "COMMON ROOM"),
        S("lqzcommons4", RoomShape.Room4, 3, Lqz, 100, "A Living Quarters common room.", "COMMON ROOM"),
    };
    /// <summary>Light containment corners with small storerooms behind Level 1 doors (user 2027-01-01), from layout 25. Openings at angle 0: +z and +x.</summary>
    public static readonly Spec[] Corners =
    {
        S("lczcorner", RoomShape.Room2C, 1, Normal, 12, "A Light Containment corner with a waiting bay and a storeroom."),
        S("lczcornerin", RoomShape.Room2C, 1, Normal, 12, "A Light Containment corner round a storeroom."),
        S("lczcorner2", RoomShape.Room2C, 1, Normal, 9, "A Light Containment corner between two storerooms."),
    };
    public static bool IsCorner(string name) => name.StartsWith(Prefix + "lczcorner");
    /// <summary>The storerooms' doors (the middle, room-local metres; the yaw of a door in a wall along z is 90), and where things may lie on the
    /// shelves of each, chest height.</summary>
    public const float CornerWall = 1.6f, CornerWallT = 0.32f, CornerShelf = 1.05f; public const int CornerKey = 1, CornerKey2 = 65;
    public static IEnumerable<(Vector3 door, float yaw, Vector3[] spots)> Stores(string name)
    {
        float c = CornerWall + CornerWallT / 2, y = CornerShelf + 0.03f;
        if (!name.EndsWith("in")) yield return (new(-c, 0, 0.7f), 90, new Vector3[] { new(-5.08f, y, -1.1f), new(-5.08f, y, -0.1f), new(-5.08f, y, 1.0f), new(-5.08f, y, 2.2f) });
        if (!name.EndsWith("corner")) yield return (new(4.7f, 0, c), 0, new Vector3[] { new(7.48f, y, 2.7f), new(7.48f, y, 3.8f), new(7.48f, y, 4.9f), new(7.48f, y, 6.2f) });
    }
    /// <summary>What else may lie in one: small things. None to two a room, and the Level 2 card CornerKey2 times in a hundred.</summary>
    public static readonly (string name, string temp, int w)[] CornerLoot =
    {
        ("9V Battery", "bat", 5), ("Quarter", "25ct", 4), ("Empty Cup", "emptycup", 2), ("ReVision Eyedrops", "eyedrops", 3), ("First Aid Kit", "firstaid", 2),
        ("Level 1 Key Card", "key1", 2), ("Gas Mask", "gasmask", 1), ("Radio Transceiver", "radio", 1), ("Wallet", "wallet", 1),
    };

    /// <summary>The hostile SCPs' event rooms (user 2026-12-30: "each seed should have one of each"), from layout 21: bare
    /// hallway cells, each dressed by its own Annex/EventRooms class. Placed by name (MapGenerator.PlaceEventRooms), never by the dice above.</summary>
    public static readonly Spec[] Events =
    {
        S("ev054", RoomShape.Room2, 1, Normal, 0, "A Light Containment wash-down corridor."),
        S("ev080", RoomShape.Room2, 1, Normal, 0, "A Light Containment corridor with a lighting breaker."),
        S("ev098", RoomShape.Room2, 1, Normal, 0, "A Light Containment feed preparation corridor."),
        S("ev137", RoomShape.Room2, 1, Normal, 0, "A Light Containment toy evaluation corridor."),
        S("ev157", RoomShape.Room2, 1, Normal, 0, "A Light Containment issue counter."),
        S("ev056", RoomShape.Room2, 3, Normal, 0, "An Entrance Zone identity check."),
        S("ev082", RoomShape.Room2, 3, Normal, 0, "An Entrance Zone dining corridor."),
        S("ev017", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment lamp test corridor."),
        S("ev023", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment corridor with scorched walls."),
        S("ev019", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment corridor with a floor sensor board and a steam curtain."),
        S("ev060", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment boiler corridor."),
        S("ev008", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment quarantine ward."),
        S("ev075", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment drying corridor."),
        S("ev088", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment observation corridor."),
        S("ev121", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment furniture intake corridor."),
        S("ev058", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment service corridor under a hung ceiling."),
        S("ev149", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment corridor with an insect lure."),
        S("ev153", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment wet corridor full of floor drains."),
        S("ev165", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment corridor under an open vent."),
        S("ev140", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment copying room with a whitewashed wall."),
        S("ev150", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment corridor with a burner strip in the floor."),
        S("ev160", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment corridor under an air shaft."),
        S("ev966", RoomShape.Room2, 2, Normal, 0, "A Heavy Containment corridor with a night vision monitor."),
        S("ev200", RoomShape.Room2, 1, Normal, 0, "A Light Containment ward with its beds pushed to the walls."),
    };
    /// <summary>Built in the test wing only until the user has signed them off (--eventrooms puts them in the map too, for tests).</summary>
    static readonly HashSet<string> Unsigned = new() { };   // (the first 23 signed off by 2026-12-30, ev200 on 2026-12-31)
    /// <summary>The layout an event room came with, if not 21: older saves rebuild their map without it.</summary>
    static readonly Dictionary<string, int> Since = new() { ["ev200"] = 23 };
    static readonly Spec[] _signed = Events.Where(s => !Unsigned.Contains(s.Name[Prefix.Length..]) || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--eventrooms") >= 0).ToArray();
    static Spec[]? _placed; static int _placedFor = -1;
    /// <summary>Those the layout being built has.</summary>
    public static Spec[] EventsPlaced { get { int v = MapGenerator.LayoutVersion; if (_placed == null || _placedFor != v) { _placed = _signed.Where(s => Since.GetValueOrDefault(s.Name[Prefix.Length..]) <= v).ToArray(); _placedFor = v; } return _placed; } }
    public static bool IsEvent(string name) => name.StartsWith(Prefix + "ev");
    static readonly Dictionary<string, Spec> ByName = All.Concat(Corners).Concat(Events).ToDictionary(s => s.Name);
    public static bool Is(string name) => name.StartsWith(Prefix);
    public static Spec Of(string name) => ByName[name];
    public static bool IsFan(string name) => name.EndsWith("fan3") || name.EndsWith("fan4");
    public static bool IsCatwalk(string name) => name.EndsWith("catwalk3") || name.EndsWith("catwalk4");

    /// <summary>CB's rooms that are offices to work in: not in a Living Quarters Zone.</summary>
    public static bool IsOffice(string name) => name.StartsWith("room2offices") || name == "room3offices" || name.StartsWith("room2poffices");
    /// <summary>What an ordinary straight living quarters cell may hold of CB's own when it gets none of the above.</summary>
    public static readonly string[] LqzPlain = { "room2z3", "room2z3_2" };

    /// <summary>The room an ordinary cell gets, or "" for one of CB's by its own dice.</summary>
    public static string Pick(int shape, int zone, int kind, System.Func<int, int> rand100)
    {
        int roll = rand100(100), acc = 0;
        foreach (var s in MapGenerator.LayoutVersion >= 25 ? All.Concat(Corners) : All)
        {
            if ((int)s.Shape != shape || s.Kind != kind || (s.Zone != 0 && s.Zone != zone)) continue;
            acc += s.W;
            if (roll <= acc) return s.Name;
        }
        return kind == Lqz && shape == (int)RoomShape.Room2 ? LqzPlain[roll % LqzPlain.Length] : "";
    }

    const float RawPerM = 2048f / 8f / 2f;
    public const float Half = 8f;

    /// <summary>Half the width (x) and the -z and +z ends, inside the walls.</summary>
    public static (float w, float z0, float z1) Size(string name) => Of(name).Shape switch
    {
        RoomShape.Room4 => (7.8f, -7.8f, 7.8f),
        RoomShape.Room3 => (7.8f, IsFan(name) ? -5f : -7.8f, 7.8f),
        RoomShape.Room1 => (4.5f, -4.4f, 7.8f),
        RoomShape.Room2C => (7.8f, -1.9f, 7.8f),   // (the -x wall: West)
        _ => (name[Prefix.Length..] is "lczglass" or "hczribs" or "shzvault" or "ezgallery" ? 3.4f : 4.5f, -7.8f, 7.8f),
    };
    /// <summary>Where the -x wall is.</summary>
    public static float West(string name) => !IsCorner(name) ? -Size(name).w : name.EndsWith("in") ? -1.9f : -5.4f;
    public static float Height(string name) => IsCatwalk(name) ? 8.4f : IsFan(name) ? 2.9f : Of(name).Kind == Lqz ? 3.2f : Of(name).Zone == 3 ? 3.6f : 3.8f;

    public static (Vector3 min, Vector3 max) Extents(string name)
    {
        var (w, z0, z1) = Size(name);
        // raw rmesh units: z is Blitz's, the other way round from Godot's
        return (new Vector3(West(name) - 0.2f, 0, -(z1 + 0.2f)) * RawPerM, new Vector3(w + 0.2f, Height(name), -(z0 - 0.2f)) * RawPerM);
    }

    public static List<(Vector3, Vector3, Vector3)> FloorTris(string name)
    {
        var (mn, mx) = Extents(name);
        Vector3 a = new(mn.X, 0, mn.Z), b = new(mx.X, 0, mn.Z), c = new(mx.X, 0, mx.Z), d = new(mn.X, 0, mx.Z);
        return new() { (a, b, c), (a, c, d) };
    }

    public static void AddTemplates(List<RoomTemplate> list)
    {
        // no zone of their own: CB's dice never land on them, so the maps of older layouts don't change
        foreach (var s in All)
            if (!list.Exists(t => t.Name == s.Name))
                list.Add(new RoomTemplate { Id = list.Count, Name = s.Name, Description = s.Descr, Shape = s.Shape, Commonness = 1, DisableDecals = true });
    }

    public static void AddCornerTemplates(List<RoomTemplate> list)
    {
        foreach (var s in Corners)
            if (!list.Exists(t => t.Name == s.Name))
                list.Add(new RoomTemplate { Id = list.Count, Name = s.Name, Description = s.Descr, Shape = s.Shape, Commonness = 1, DisableDecals = true });
    }

    /// <summary>After all the others, so that nothing before them changes its place in the list.</summary>
    public static void AddEventTemplates(List<RoomTemplate> list)
    {
        foreach (var s in Events)
            if (!list.Exists(t => t.Name == s.Name))
                list.Add(new RoomTemplate { Id = list.Count, Name = s.Name, Description = s.Descr, Shape = s.Shape, Commonness = 1, DisableDecals = true });
    }

    /// <summary>Where people walk (room-local metres).</summary>
    public static Vector2[] Points(string name) => Of(name).Shape switch
    {
        RoomShape.Room4 => new Vector2[] { new(0, 0), new(5.4f, 0), new(-5.4f, 0), new(0, 5.4f), new(0, -5.4f) },
        RoomShape.Room3 => new Vector2[] { new(0, 0), new(5.4f, 0), new(-5.4f, 0), new(0, 5.4f) },
        RoomShape.Room1 => new Vector2[] { new(0, 0), new(0, 5.4f) },
        RoomShape.Room2C => new Vector2[] { new(0, 0), new(0, 5.4f), new(5.4f, 0) },
        _ => new Vector2[] { new(0, 0), new(0, 5.2f), new(0, -5.2f) },
    };

    /// <summary>The most things lying about in one of these rooms (none, one or two).</summary>
    public const int MaxLoot = 2;

    /// <summary>What may lie in one: what the storage rooms of its zone hold (user 2026-12-27: "the loottables should match storage
    /// rooms in their respective zones"). The living quarters are the Entrance Zone's.</summary>
    public static (string name, string temp, int w)[] Loot(string name, int zone) => (Of(name).Kind == Shz ? new[] { StorageRoomSpecs.ShzVault, StorageRoomSpecs.ShzSupply }
        : zone switch { 1 => new[] { StorageRoomSpecs.Racks, StorageRoomSpecs.Lockers }, 2 => new[] { StorageRoomSpecs.Hazmat, StorageRoomSpecs.Equip }, _ => new[] { StorageRoomSpecs.Archive } }).SelectMany(StorageRoomSpecs.Loot).ToArray();

    /// <summary>Where it may lie (room-local metres): on World.HallRooms' furniture, or on the floor by a wall, out of the way through.</summary>
    public static Vector3[] Spots(string name)
    {
        if (IsCatwalk(name)) return new Vector3[] { new(0, 5.94f, 7.0f), new(-6.9f, 3.44f, -6.9f), new(6.9f, 3.44f, -6.9f), new(-5.35f, 1.5f, -5.65f), new(5.35f, 1.5f, -5.65f) };
        if (IsFan(name)) { float z0 = Size(name).z0 + 0.5f; return new Vector3[] { new(-6.2f, 0.94f, z0), new(6.2f, 0.94f, z0), new(-6.2f, 0.94f, 7.3f), new(6.2f, 0.94f, 7.3f) }; }
        const float F = 0.05f;
        return name[Prefix.Length..] switch
        {
            "lczglass" => new Vector3[] { new(2.95f, F, -2.2f), new(-2.95f, F, 2.2f), new(2.95f, F, 6.6f), new(-2.95f, F, -6.6f) },
            "lczbay" => new Vector3[] { new(4.0f, 0.9f, 3.85f), new(-4.1f, 0.52f, -3.5f), new(-4.1f, 0.52f, 0.66f), new(-4.1f, 0.52f, 2.84f) },
            "hcztrench" => new Vector3[] { new(1.3f, F, -4.5f), new(-1.3f, F, -1.0f), new(1.3f, F, 2.6f), new(-1.3f, F, 5.6f) },
            "hczribs" => new Vector3[] { new(2.8f, F, 0.4f), new(-2.8f, F, -0.4f), new(2.8f, F, -3.9f), new(-2.8f, F, 3.9f) },
            "shzvault" => new Vector3[] { new(2.9f, F, -4.95f), new(-2.9f, F, -1.65f), new(2.9f, F, 1.65f), new(-2.9f, F, 4.95f) },
            "shzcable" => new Vector3[] { new(3.9f, F, -2.45f), new(-3.9f, F, -2.45f), new(3.9f, F, 2.45f), new(-3.9f, F, 2.45f) },
            "ezgallery" => new Vector3[] { new(2.9f, F, -4.8f), new(-2.9f, F, -1.6f), new(2.9f, F, 1.6f), new(-2.9f, F, 4.8f) },
            "ezwait" => new Vector3[] { new(-3.95f, 0.52f, -4.1f), new(-3.95f, 0.52f, 0.2f), new(-3.95f, 0.52f, 4.5f), new(3.95f, 0.52f, -4.1f), new(3.95f, 0.52f, 0.2f) },
            "lqzhall" => new Vector3[] { new(1.95f, F, -3.75f), new(-1.95f, F, 0), new(1.95f, F, 3.75f) },
            "lqzhall2" => new Vector3[] { new(3.95f, 0.48f, -2.4f), new(-3.85f, 0.48f, -2.4f), new(3.5f, F, 5.3f), new(-3.5f, F, -5.3f) },
            "lqzdorm" => new Vector3[] { new(-3.6f, 0.64f, -4.6f), new(3.6f, 0.64f, -4.6f), new(3.6f, 0.64f, -0.6f), new(-3.6f, 0.64f, 3.4f) },
            "lqzcanteen" => new Vector3[] { new(-3.9f, 0.98f, -1.4f), new(-3.9f, 0.98f, 2.4f), new(2.9f, 0.82f, -4.4f), new(2.9f, 0.82f, 0.2f), new(2.9f, 0.82f, 4.8f) },
            "lqzlounge" => new Vector3[] { new(-2.4f, 0.48f, -4.25f), new(-3.2f, 0.78f, 2.55f), new(4.1f, 0.64f, -3.45f) },
            "lqzwash" => new Vector3[] { new(3.9f, 0.98f, 5.7f), new(3.9f, 0.98f, 5.05f), new(-4.05f, 0.74f, 5.2f), new(-4.05f, 0.74f, 6.2f) },
            "lqzgym" => new Vector3[] { new(-4.15f, 0.52f, 5.3f), new(-4.15f, 0.52f, 6.1f), new(2.0f, 0.08f, 4.6f) },
            "lqzroom" => new Vector3[] { new(3.6f, 0.82f, 1.1f), new(-1.8f, 0.64f, -3.95f), new(-4.15f, 0.64f, 3.6f) },
            "lqzsuite" => new Vector3[] { new(3.6f, 0.82f, 1.4f), new(-1.8f, 0.64f, -3.95f), new(-2.5f, 0.48f, 3.35f) },
            "lqzcommons3" or "lqzcommons4" => new Vector3[] { new(-5.55f, 0.48f, 4.95f), new(5.25f, 0.48f, 5.15f), new(-5f, 0.8f, -4.8f), new(5f, 0.8f, -4.8f) },
            _ => System.Array.Empty<Vector3>(),
        };
    }

    /// <summary>What v0.23 and v0.24 put in them: how many spots, the weights' sum, the most a room got. Only counted now, so that the
    /// map's own dice fall as they did (a save rebuilds its map from the seed).</summary>
    public static (int spots, int total, int max) OldItems(string name) => IsCatwalk(name) ? (3, 13, 1) : name[Prefix.Length..] switch
    {
        "lqzdorm" => (3, 15, 2), "lqzroom" or "lqzsuite" => (2, 14, 1), "lqzcanteen" => (3, 11, 2), "lqzwash" => (1, 9, 1), _ => (0, 0, 0),
    };
}
