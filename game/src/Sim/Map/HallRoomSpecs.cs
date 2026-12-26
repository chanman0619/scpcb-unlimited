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
    static readonly Dictionary<string, Spec> ByName = All.ToDictionary(s => s.Name);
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
        foreach (var s in All)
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
        _ => (name[Prefix.Length..] is "lczglass" or "hczribs" or "shzvault" or "ezgallery" ? 3.4f : 4.5f, -7.8f, 7.8f),
    };
    public static float Height(string name) => IsCatwalk(name) ? 8.4f : IsFan(name) ? 2.9f : Of(name).Kind == Lqz ? 3.2f : Of(name).Zone == 3 ? 3.6f : 3.8f;

    public static (Vector3 min, Vector3 max) Extents(string name)
    {
        var (w, z0, z1) = Size(name);
        // raw rmesh units: z is Blitz's, the other way round from Godot's
        return (new Vector3(-(w + 0.2f), 0, -(z1 + 0.2f)) * RawPerM, new Vector3(w + 0.2f, Height(name), -(z0 - 0.2f)) * RawPerM);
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

    /// <summary>Where people walk (room-local metres).</summary>
    public static Vector2[] Points(string name) => Of(name).Shape switch
    {
        RoomShape.Room4 => new Vector2[] { new(0, 0), new(5.4f, 0), new(-5.4f, 0), new(0, 5.4f), new(0, -5.4f) },
        RoomShape.Room3 => new Vector2[] { new(0, 0), new(5.4f, 0), new(-5.4f, 0), new(0, 5.4f) },
        RoomShape.Room1 => new Vector2[] { new(0, 0), new(0, 5.4f) },
        _ => new Vector2[] { new(0, 0), new(0, 5.2f), new(0, -5.2f) },
    };

    /// <summary>Spots items lie on (room-local metres), what may lie there, and the most a room gets.</summary>
    public static (Vector3[] spots, (string name, string temp, int w)[] loot, int max) Items(string name)
    {
        var none = (System.Array.Empty<Vector3>(), System.Array.Empty<(string, string, int)>(), 0);
        string n = name[Prefix.Length..];
        if (IsCatwalk(name)) return (new Vector3[] { new(0, 5.98f, 7.0f), new(-6.9f, 3.5f, -6.9f), new(6.9f, 3.5f, -6.9f) },
            new[] { ("First Aid Kit", "firstaid", 3), ("9V Battery", "bat", 4), ("Gas Mask", "gasmask", 2), ("Radio Transceiver", "radio", 2), ("Night Vision Goggles", "nvgoggles", 1), ("Ballistic Vest", "vest", 1) }, 1);
        return n switch
        {
            "lqzdorm" => (new Vector3[] { new(-3.6f, 0.62f, -4.6f), new(3.6f, 0.62f, -0.6f), new(-3.6f, 0.62f, 3.4f) },
                new[] { ("Wallet", "wallet", 3), ("Quarter", "25ct", 4), ("ReVision Eyedrops", "eyedrops", 3), ("9V Battery", "bat", 2), ("Level 1 Key Card", "key1", 2), ("Level 2 Key Card", "key2", 1) }, 2),
            "lqzroom" or "lqzsuite" => (new Vector3[] { new(3.6f, 0.8f, 1.1f), new(-1.75f, 0.62f, -3.9f) },
                new[] { ("Wallet", "wallet", 3), ("Quarter", "25ct", 3), ("ReVision Eyedrops", "eyedrops", 3), ("First Aid Kit", "firstaid", 2), ("Level 2 Key Card", "key2", 2), ("Level 3 Key Card", "key3", 1) }, 1),
            "lqzcanteen" => (new Vector3[] { new(-3.9f, 0.98f, -2.2f), new(-3.9f, 0.98f, 0.8f), new(2.9f, 0.8f, 0f) },
                new[] { ("Cup", "cup", 4), ("Empty Cup", "emptycup", 3), ("Quarter", "25ct", 4) }, 2),
            "lqzwash" => (new Vector3[] { new(3.9f, 0.98f, 5.6f) }, new[] { ("First Aid Kit", "firstaid", 2), ("ReVision Eyedrops", "eyedrops", 3), ("Quarter", "25ct", 4) }, 1),
            _ => none,
        };
    }
}
