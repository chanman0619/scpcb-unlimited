using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.World.Npcs;

/// <summary>
/// What a person knows of the facility's layout (user design 2026-12-17: "if a npc leader encounters a map they
/// memorize it and use that to help their escape or containment depending on their role"). Partial knowledge:
///  - Rooms walked through, and the ones their doorways lead into, are known.
///  - Role starting knowledge: scientists know the zone they're posted in; Class-D only their cell block (the rooms
///    around where they were held). Guards know the whole facility for routing (user 2026-12-14: "mtf guards should
///    always know ... the entire map").
///  - A leader (or someone on their own) who reads a zone map board, or passes an S-NAV lying on the floor, learns
///    that whole zone at once. Escapees then head straight for gates they now know; guards learn that zone's SCP
///    chambers (they keep out of them and know what they hold) beyond the ones on their own post.
///  - When a leader is replaced, the new one takes over what the old one knew. Kept in <see cref="MapMemory"/>,
///    which is saved with the game.
/// Without a known gate, an escapee explores the edge of what it knows, leaning toward the gates the way the
/// branch signs point (Population.ExitFor).
/// </summary>
public partial class NpcHuman
{
    /// <summary>Saved form: "z1,2|g1:0|r12,15,..." (whole zones read off maps | zone:region known by role | rooms).
    /// Empty = not worked out yet (role starting knowledge is added on first use).</summary>
    public string MapMemory = "";

    HashSet<int>? _mapRooms, _mapZones;
    string? _mapParsed;
    HashSet<long>? _mapRegions;
    /// <summary>Bumped whenever something new is learned: the exit choice is re-made.</summary>
    public int MapVersion;
    int _mapTick = System.Random.Shared.Next(70);
    public static bool MapLog => System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--maplog") >= 0;
    /// <summary>Test hook --omnimap: everyone knows everything (the old behaviour).</summary>
    public static readonly bool OmniMap = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--omnimap") >= 0;

    static long RegionKey(int zone, int region) => ((long)zone << 32) | (uint)(region + 1);

    void MapInit()
    {
        // a load sets MapMemory after the person is made: re-read it when it isn't what was last read or written
        if (_mapRooms != null && ReferenceEquals(MapMemory, _mapParsed)) return;
        _mapRooms = new(); _mapZones = new(); _mapRegions = new();
        if (MapMemory != "")
        {
            foreach (var part in MapMemory.Split('|'))
            {
                if (part.Length < 1) continue;
                var body = part[1..];
                switch (part[0])
                {
                    case 'z': foreach (var t in body.Split(',', System.StringSplitOptions.RemoveEmptyEntries)) _mapZones.Add(int.Parse(t, CultureInfo.InvariantCulture)); break;
                    case 'r': foreach (var t in body.Split(',', System.StringSplitOptions.RemoveEmptyEntries)) _mapRooms.Add(int.Parse(t, CultureInfo.InvariantCulture)); break;
                    case 'g':
                        foreach (var t in body.Split(',', System.StringSplitOptions.RemoveEmptyEntries))
                        { var zr = t.Split(':'); _mapRegions.Add(RegionKey(int.Parse(zr[0], CultureInfo.InvariantCulture), int.Parse(zr[1], CultureInfo.InvariantCulture))); }
                        break;
                }
            }
            _mapParsed = MapMemory; MapVersion++;
            return;
        }
        // role starting knowledge
        if (Role == HumanRole.Scientist && PostRoom() is { } post) _mapRegions.Add(RegionKey(post.Zone, post.Region));
        else if (Role == HumanRole.ClassD && Population.RoomAt(Home) is { } cell)
        {
            // the cell block: the room they were held in and the rooms two doorways out
            var ring = new List<RoomInstance> { cell };
            _mapRooms.Add(cell.Index);
            for (int step = 0; step < 2; step++)
            {
                var next = new List<RoomInstance>();
                foreach (var r in ring)
                    foreach (var a in r.Adjacent)
                        if (a != null && _mapRooms.Add(a.Index)) next.Add(a);
                ring = next;
            }
        }
        SaveMap();
    }

    void SaveMap()
    {
        string z = string.Join(",", _mapZones!.OrderBy(v => v));
        string g = string.Join(",", _mapRegions!.Select(k => $"{(int)(k >> 32)}:{(int)(uint)k - 1}"));
        string r = string.Join(",", _mapRooms!.OrderBy(v => v));
        MapMemory = $"z{z}|g{g}|r{r}";
        _mapParsed = MapMemory;
        MapVersion++;
    }

    /// <summary>Does this person know where this room is and how it joins up?</summary>
    public bool KnowsRoom(RoomInstance r)
    {
        if (Role == HumanRole.Guard || OmniMap) return true;
        MapInit();
        return _mapRooms!.Contains(r.Index) || _mapZones!.Contains(r.Zone) || _mapRegions!.Contains(RegionKey(r.Zone, r.Region));
    }

    /// <summary>Has this person read a map of this zone (a board or an S-NAV)?</summary>
    public bool HasZoneMap(int zone) { MapInit(); return _mapZones!.Contains(zone); }

    /// <summary>Decision makers memorise maps: a group's leader, or someone on their own.</summary>
    bool Leads => Group == null || Group.Leader == this;

    /// <summary>The new leader of a group takes over what the old one knew.</summary>
    public void InheritMap(NpcHuman from)
    {
        if (from == this) return;
        MapInit(); from.MapInit();
        int before = _mapRooms!.Count + _mapZones!.Count * 1000 + _mapRegions!.Count * 100;
        _mapRooms.UnionWith(from._mapRooms!); _mapZones.UnionWith(from._mapZones!); _mapRegions.UnionWith(from._mapRegions!);
        if (_mapRooms.Count + _mapZones.Count * 1000 + _mapRegions.Count * 100 == before) return;
        SaveMap();
        if (MapLog) GD.Print($"[MAP] {Name} takes over what {from.Name} knew of the layout ({MapMemory.Length} chars)");
    }

    /// <summary>Once a second: the room it's in (and where its doorways lead), a zone map board in sight, an S-NAV on the floor.</summary>
    void MapTick()
    {
        if (--_mapTick > 0) return;
        _mapTick = 70;
        if (OmniMap || IsDead || Down) return;
        MapInit();
        bool changed = false;
        if (Role != HumanRole.Guard && Population.RoomAt(P) is { } here)
        {
            if (_mapRooms!.Add(here.Index)) changed = true;
            foreach (var a in here.Adjacent) if (a != null && _mapRooms.Add(a.Index)) changed = true;
        }
        if (Leads)
        {
            foreach (var (board, zone) in ZoneMaps.Spots)
                if (IsInstanceValid(board) && board.GlobalPosition is var at && !_mapZones!.Contains(zone) && at.DistanceTo(P + Vector3.Up * 1.2f) < 4.5f && LineOfSight(P + Vector3.Up * 1.5f, at))
                { ReadMap(zone, "the zone map on the wall"); changed = false; }
            foreach (var it in Facility.Items)
                if (IsInstanceValid(it) && !it.Data.Picked && it.Data.TempName.StartsWith("nav", System.StringComparison.Ordinal)
                    && it.GlobalPosition.DistanceSquaredTo(P) < 2.5f * 2.5f && Population.RoomAt(P) is { } navRoom && !_mapZones!.Contains(navRoom.Zone))
                { ReadMap(navRoom.Zone, "an S-NAV on the floor"); changed = false; break; }
        }
        if (changed) SaveMap();
    }

    void ReadMap(int zone, string from)
    {
        _mapZones!.Add(zone);
        SaveMap();
        // the board marks the chambers with their SCP numbers: staff put a name to what's kept there
        if (Role != HumanRole.ClassD)
            foreach (var r in Population.ScpRoomsInZone(zone))
                if (Population.ScpOfRoom(r) is { } k) Learn(k, 0.3f, "read it off a map");
        if (Role == HumanRole.Guard) _knownScpRooms = null;   // rebuilt with this zone's chambers
        string zn = zone switch { 1 => "light containment", 2 => "heavy containment", 3 => "the entrance zone", _ => "this zone" };
        if (MapLog) GD.Print($"[MAP] {Name} ({Role}{(Group != null ? ", leads " + Group.Members.Count : "")}) memorised {zn} from {from}");
        if (P.DistanceTo(PlayerPos) < 5 && LineOfSight(Player.Camera.GlobalPosition, P + Vector3.Up * 1.2f))
            Shout(Role switch
            {
                HumanRole.Guard => $"{DisplayName} studies the map: \"Right. I know where everything's held down here now.\"",
                HumanRole.Scientist => $"{DisplayName} traces a route on the map with a finger: \"There. That's the way out.\"",
                _ => $"{DisplayName} stares at the map, lips moving: \"...left, then the checkpoint. Got it.\"",
            }, 70 * 4);
    }
}
