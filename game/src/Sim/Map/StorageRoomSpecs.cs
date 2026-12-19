using System.Collections.Generic;
using System.Numerics;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>
/// New storage rooms (user 2026-12-11: "add more storage room types like room2closets"). Straight two-door
/// rooms (ROOM2) the generator picks for ordinary corridor cells like CB's own, by commonness, built
/// procedurally by World.StorageRooms (no .rmesh) and filled here: loot on their shelves, waypoints down the
/// aisle. One table shared by the builder and the filler, so the items always lie on a shelf that exists.
/// Room-local coordinates are Godot metres: the room runs along z (its doors at z = +-8), x across.
/// </summary>
public static class StorageRoomSpecs
{
    public const string Prefix = "room2store_";
    public const string Racks = Prefix + "racks", Lockers = Prefix + "lockers", Hazmat = Prefix + "hazmat", Equip = Prefix + "equip", Archive = Prefix + "archive";
    /// <summary>The armories (user 2026-12-11: "one per zone ... guard vests, p90s, and ammo ... keycard level 4"):
    /// a corridor room like the others, the armory itself a locked cage room along its +x side behind a Level 4
    /// door, so through traffic is never cut off. Commonness 0: the generator places exactly one per zone type
    /// as a named room (MapGenerator Named / the classic map's Set calls).</summary>
    public const string Armory1 = Prefix + "armory1", Armory2 = Prefix + "armory2", Armory3 = Prefix + "armory3";
    public static bool IsArmory(string name) => name is Armory1 or Armory2 or Armory3;
    /// <summary>The armory's partition wall (its aisle face) and its door, Godot room-local metres.</summary>
    public const float ArmoryWallX = 1.5f, ArmoryWallT = 0.32f;   // thicker than the door leaves (0.245 m) so they slide inside it (user 2026-12-14: it clipped)
    public const int ArmoryKey = 4;

    /// <summary>Name, CB zone (1 LCZ, 2 HCZ, 3 EZ), commonness (CB's own straight rooms: ~345 per LCZ, 465 HCZ,
    /// 300 EZ), description.</summary>
    public static readonly (string name, int zone, int common, string descr)[] All =
    {
        (Racks, 1, 25, "A supply storeroom: pallet racking of crates and boxes."),
        (Lockers, 1, 20, "A staff locker room."),
        (Hazmat, 2, 35, "Hazardous materials storage: drums in mesh cages."),
        (Equip, 2, 25, "An equipment store: tool cages, gas bottles, spare parts."),
        (Archive, 3, 25, "A records archive: shelving and filing cabinets."),
        (Armory1, 1, 0, "A security armory (Level 4)."),
        (Armory2, 2, 0, "A security armory (Level 4)."),
        (Armory3, 3, 0, "A security armory (Level 4)."),
    };

    public static bool Is(string name) => name.StartsWith(Prefix);

    /// <summary>CB's raw .rmesh units per metre: the generator's extents and floor plan are in those.</summary>
    const float RawPerM = 2048f / 8f / 2f;
    public const float HalfW = 4.5f, HalfL = 8f;

    public static void AddTemplates(List<RoomTemplate> list)
    {
        foreach (var (name, zone, common, descr) in All)
        {
            if (list.Exists(t => t.Name == name)) continue;
            var t = new RoomTemplate { Id = list.Count, Name = name, Description = descr, Shape = RoomShape.Room2, Commonness = common, DisableDecals = true };
            t.Zones[0] = zone;
            list.Add(t);
        }
    }

    /// <summary>Extents in raw rmesh units (what Facility.Extents gives CB rooms).</summary>
    public static (Vector3 min, Vector3 max) Extents() =>
        (new Vector3(-(HalfW + 0.2f), 0, -HalfL) * RawPerM, new Vector3(HalfW + 0.2f, 4.2f, HalfL) * RawPerM);

    /// <summary>The floor as two triangles in raw rmesh units (the generator's floor-plan overlap test).</summary>
    public static List<(Vector3, Vector3, Vector3)> FloorTris()
    {
        float w = (HalfW + 0.2f) * RawPerM, l = HalfL * RawPerM;
        Vector3 a = new(-w, 0, -l), b = new(w, 0, -l), c = new(w, 0, l), d = new(-w, 0, l);
        return new() { (a, b, c), (a, c, d) };
    }

    public static float Height(string name) => name is Hazmat or Equip ? 4.2f : name == Archive ? 3.4f : IsArmory(name) ? 3.6f : 3.8f;

    /// <summary>An armory's contents, every one placed (not drawn from a table): (name, template, spot).
    /// Spots: the two steel benches against the back wall (tops 0.92) and the shelf above them (1.62).</summary>
    public static (string name, string temp, Vector3 at)[] ArmoryStock(string name)
    {
        const string P90 = "P90", P90T = "p90", Mag = "P90 Magazine", MagT = "p90mag", Vest = "Ballistic Vest", VestT = "vest";
        var list = new List<(string, string, Vector3)>
        {
            (P90, P90T, new(3.85f, 0.95f, -5.6f)),
            (Mag, MagT, new(3.85f, 0.95f, -4.5f)), (Mag, MagT, new(3.85f, 0.95f, -4.1f)), (Mag, MagT, new(3.85f, 0.95f, -3.7f)),
            (Vest, VestT, new(3.85f, 0.95f, 2.4f)), (Vest, VestT, new(3.85f, 0.95f, 3.6f)),
        };
        if (name != Armory1)   // heavy containment and the entrance zone are better stocked
        {
            list.Add((P90, P90T, new(3.85f, 0.95f, -2.6f)));
            list.Add((Mag, MagT, new(4.1f, 1.65f, -4.0f)));
        }
        list.Add(("Bandolier", "bandolier", new(4.1f, 1.65f, 0.6f)));   // on the shelf (user 2026-12-17)
        if (name == Armory2) list.Add(("Heavy Ballistic Vest", "finevest", new(3.85f, 0.95f, 4.8f)));
        else list.Add((Vest, VestT, new(3.85f, 0.95f, 4.8f)));
        return list.ToArray();
    }

    /// <summary>Shelf spots items may lie on (Godot metres, room-local).</summary>
    public static Vector3[] Spots(string name) => name switch
    {
        // the racks' lowest two decks, both sides
        Racks => new Vector3[] { new(-3.6f, 0.62f, -4.5f), new(-3.6f, 0.62f, 1.2f), new(3.6f, 0.62f, -2.4f), new(3.6f, 0.62f, 4.6f), new(-3.6f, 1.42f, 3.3f), new(3.6f, 1.42f, -5.2f) },
        // the benches down the middle, and the locker tops' shelf
        Lockers => new Vector3[] { new(-1.6f, 0.47f, -3.5f), new(-1.6f, 0.47f, 2.6f), new(1.6f, 0.47f, -1.2f), new(1.6f, 0.47f, 4.4f), new(-1.6f, 0.47f, 0.2f) },
        // the steel bench by the far door, and the first-aid shelf
        Hazmat => new Vector3[] { new(3.7f, 0.94f, 5.2f), new(3.7f, 0.94f, 6.1f), new(-3.9f, 1.32f, 5.6f), new(3.7f, 0.94f, 4.4f) },
        // the workbench and the parts shelving
        Equip => new Vector3[] { new(-3.6f, 0.94f, -1.0f), new(-3.6f, 0.94f, 0.4f), new(3.7f, 0.82f, -4.2f), new(3.7f, 0.82f, 3.4f), new(-3.6f, 0.94f, 1.6f) },
        // the clerk's desk and the shelving rows
        Archive => new Vector3[] { new(-3.2f, 0.8f, -5.6f), new(-2.6f, 0.8f, -5.4f), new(3.4f, 0.47f, -2.0f), new(-3.4f, 0.47f, 2.0f), new(3.4f, 0.47f, 4.0f) },
        Armory1 or Armory2 or Armory3 => System.Array.ConvertAll(ArmoryStock(name), s => s.at),
        _ => System.Array.Empty<Vector3>(),
    };

    /// <summary>What may lie there: (name, item template, weight).</summary>
    public static (string name, string temp, int w)[] Loot(string name) => name switch
    {
        Racks => new[] { ("9V Battery", "bat", 6), ("First Aid Kit", "firstaid", 3), ("Medical Bag", "medbag", 1), ("Gas Mask", "gasmask", 2), ("Radio Transceiver", "radio", 2), ("S-NAV 300 Navigator", "nav", 1), ("S-NAV 310 Navigator", "nav", 1), ("Night Vision Goggles", "nvgoggles", 1) },
        Lockers => new[] { ("Quarter", "25ct", 5), ("Empty Cup", "emptycup", 3), ("Wallet", "wallet", 2), ("9V Battery", "bat", 3), ("Level 1 Key Card", "key1", 2), ("ReVision Eyedrops", "eyedrops", 2), ("Ballistic Vest", "vest", 1) },
        Hazmat => new[] { ("Gas Mask", "gasmask", 5), ("Hazmat Suit", "hazmatsuit", 2), ("First Aid Kit", "firstaid", 3), ("Medical Bag", "medbag", 2), ("Syringe", "syringe", 2) },
        Equip => new[] { ("9V Battery", "bat", 6), ("Radio Transceiver", "radio", 3), ("S-NAV 300 Navigator", "nav", 2), ("Night Vision Goggles", "nvgoggles", 2), ("Ballistic Vest", "vest", 1) },
        Archive => new[] { ("Wallet", "wallet", 1), ("Object Classes", "paper", 3), ("Security Clearance Levels", "paper", 3), ("Mobile Task Forces", "paper", 3), ("Level 2 Key Card", "key2", 1), ("Quarter", "25ct", 2) },
        _ => System.Array.Empty<(string, string, int)>(),
    };

    /// <summary>How many items a room gets: 1-3.</summary>
    public const int MinItems = 1, MaxItems = 3;
}
