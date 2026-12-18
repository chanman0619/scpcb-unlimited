using System.Collections.Generic;
using ScpcbD.Sim.Items;

namespace ScpcbD.Sim.Map;

/// <summary>An event bound to a room (CB Events). Behaviour lives in the game layer.</summary>
public sealed class EventInstance
{
    public string Name = "";
    public RoomInstance Room = null!;
    public float State, State2, State3;
    public string Str = "";
    public override string ToString() => $"{Name} @ {Room.Template.Name}#{Room.Index}";
}

/// <summary>
/// The rest of InitNewGame after CreateMap, in CB's order, because it keeps drawing from the
/// same seeded generator: SCP-106's first timer, the random floor decals of every room, the two
/// documents a no-intro start puts in the inventory, the player's starting turn, then InitEvents.
/// </summary>
public sealed class GameInit
{
    public float Curr106State;
    /// <summary>Starting yaw turn added to the player (TurnEntity Collider, 0, Rand(160,200), 0).</summary>
    public int StartTurn;
    public readonly List<ItemInstance> StartInventory = new();
    public readonly List<EventInstance> Events = new();

    /// <summary>SelectedDifficulty\aggressiveNPCs (0 on Safe/Euclid, 1 on Keter).</summary>
    public int AggressiveNpcs;
    /// <summary>Chaos: the aggressive event odds scaled past Keter's (1 otherwise).</summary>
    public float AggroScale = 1;

    readonly MapGenerator g;
    readonly FacilityLayout map;
    BlitzRandom R => g.Rng;

    GameInit(MapGenerator gen, FacilityLayout layout) { g = gen; map = layout; }

    public static GameInit Run(MapGenerator gen, FacilityLayout layout, bool introEnabled, int aggressiveNpcs = 0, float aggroScale = 1)
    {
        var gi = new GameInit(gen, layout) { AggressiveNpcs = aggressiveNpcs, AggroScale = aggroScale };
        gi.RunInternal(introEnabled);
        return gi;
    }

    void RunInternal(bool intro)
    {
        // Curr173 / Curr106 = CreateNPC(...): no draws; Curr106\State = 70*60*Rand(12,17)
        Curr106State = 70 * 60 * R.Rand(12, 17);

        foreach (var r in map.Rooms)
        {
            if (!r.Template.DisableDecals)
            {
                if (R.Rand(4) == 1) { R.Rand(2, 3); R.Rnd(-2, 2); R.Rnd(-2, 2); R.Rand(360); R.Rnd(0.1f, 0.4f); R.Rnd(0.85f, 0.95f); }
                if (R.Rand(4) == 1) { R.Rnd(-2, 2); R.Rnd(-2, 2); R.Rand(360); R.Rnd(0.5f, 0.7f); R.Rnd(0.7f, 0.85f); }
            }
            if (r.Template.Name == "start" && !intro)
            {
                var a = g.Items.Create("Class D Orientation Leaflet", "paper", 1, 1, 1, R); a.Picked = true; a.Template.Found = true;
                var b = g.Items.Create("Document SCP-173", "paper", 1, 1, 1, R); b.Picked = true; b.Template.Found = true;
                StartInventory.Add(a); StartInventory.Add(b);
            }
        }

        StartTurn = R.Rand(160, 200);
        InitEvents();
        // the multi-zone map has a gate per entrance zone (A, B, C...): CreateEvent gives only the first
        // room of each name its event, so every other gate room gets its own (C and on share the Gate A
        // surface; there is one exit1, Gate B)
        foreach (var r in map.Rooms)
            if (r.Template.Name is "gateaentrance" or "exit1" && !HasEvent(r))
                Events.Add(new EventInstance { Name = r.Template.Name, Room = r });
        // InitNewGame, after InitEvents: the warhead lever counts as on, room106's state, and
        // SCP-079 starts with the light containment checkpoint locked (room2sl's lever up).
        foreach (var e in Events)
        {
            if (e.Name == "room2nuke") e.State = 1;
            if (e.Name == "room106") e.State2 = 1;
            if (e.Name == "room2sl") e.State3 = 1;
        }
    }

    // ---------------------------------------------------------------- InitEvents

    bool HasEvent(RoomInstance r) => Events.Exists(e => e.Room == r);

    /// <summary>CreateEvent(eventname, roomname, id, prob): with prob 0, the id-th matching room
    /// (counting from 1, so 0 and 1 both mean the first) that has no event yet; otherwise every
    /// matching room without an event gets it with probability prob (one Rnd per room).</summary>
    EventInstance? CreateEvent(string name, string room, int id, float prob = 0f)
    {
        if (prob == 0f)
        {
            int i = 0;
            foreach (var r in map.Rooms)
            {
                if (room != "" && room != r.Template.Name) continue;
                bool taken = HasEvent(r);
                i++;
                if (i >= id && !taken)
                {
                    var e = new EventInstance { Name = name, Room = r };
                    Events.Add(e);
                    return e;
                }
            }
        }
        else
        {
            foreach (var r in map.Rooms)
            {
                if (room != "" && room != r.Template.Name) continue;
                bool taken = HasEvent(r);
                if (R.Rnd(0f, 1f) < prob && !taken) Events.Add(new EventInstance { Name = name, Room = r });
            }
        }
        return null;
    }

    void InitEvents()
    {
        float ag = AggressiveNpcs * AggroScale;
        CreateEvent("173", "173", 0);
        CreateEvent("alarm", "start", 0);
        CreateEvent("pocketdimension", "pocketdimension", 0);
        CreateEvent("tunnel106", "tunnel", 0, 0.07f + 0.1f * ag);
        if (R.Rand(3) < 3) CreateEvent("lockroom173", "lockroom", 0);
        CreateEvent("lockroom173", "lockroom", 0, 0.3f + 0.5f * ag);
        CreateEvent("room2trick", "room2", 0, 0.15f);
        CreateEvent("1048a", "room2", 0, 0.25f);   // was 1.0 (every free room2): far too many bears on the big map (user 2026-12-13)
        CreateEvent("room2storage", "room2storage", 0);
        CreateEvent("lockroom096", "lockroom2", 0);
        CreateEvent("endroom106", "endroom", R.Rand(0, 1));
        CreateEvent("room2poffices2", "room2poffices2", 0);
        CreateEvent("room2fan", "room2_2", 0, 1.0f);
        CreateEvent("room2elevator2", "room2elevator", 0);
        CreateEvent("room2elevator", "room2elevator", R.Rand(1, 2));
        CreateEvent("room3storage", "room3storage", 0, 0);
        CreateEvent("tunnel2smoke", "tunnel2", 0, 0.2f);
        CreateEvent("tunnel2", "tunnel2", R.Rand(0, 2), 0);
        CreateEvent("tunnel2", "tunnel2", 0, 0.2f * ag);
        CreateEvent("room2doors173", "room2doors", 0, 0.5f + 0.4f * ag);
        CreateEvent("room2offices2", "room2offices2", 0, 0.7f);
        CreateEvent("room2closets", "room2closets", 0);
        CreateEvent("room2cafeteria", "room2cafeteria", 0);
        CreateEvent("room3pitduck", "room3pit", 0);
        CreateEvent("room3pit1048", "room3pit", 1);
        CreateEvent("room2offices3", "room2offices3", 0, 1.0f);
        CreateEvent("room2servers", "room2servers", 0);
        CreateEvent("room3servers", "room3servers", 0);
        CreateEvent("room3servers", "room3servers2", 0);
        CreateEvent("room3tunnel", "room3tunnel", 0, 0.08f);
        CreateEvent("room4", "room4", 0);
        if (R.Rand(5) < 5)
        {
            switch (R.Rand(3))
            {
                case 1: CreateEvent("682roar", "tunnel", R.Rand(0, 2), 0); break;
                case 2: CreateEvent("682roar", "room3pit", R.Rand(0, 2), 0); break;
                case 3: CreateEvent("682roar", "room2z3", 0, 0); break;
            }
        }
        CreateEvent("testroom173", "room2testroom2", 0, 1.0f);
        CreateEvent("room2tesla", "room2tesla", 0, 0.9f);
        CreateEvent("room2nuke", "room2nuke", 0, 0);
        if (R.Rand(5) < 5) CreateEvent("coffin106", "coffin", 0, 0);
        else CreateEvent("coffin", "coffin", 0, 0);
        CreateEvent("checkpoint", "checkpoint1", 0, 1.0f);
        CreateEvent("checkpoint", "checkpoint2", 0, 1.0f);
        CreateEvent("room3door", "room3", 0, 0.1f);
        CreateEvent("room3door", "room3tunnel", 0, 0.1f);
        if (R.Rand(2) == 1)
        {
            CreateEvent("106victim", "room3", R.Rand(1, 2));
            CreateEvent("106sinkhole", "room3_2", R.Rand(2, 3));
        }
        else
        {
            CreateEvent("106victim", "room3_2", R.Rand(1, 2));
            CreateEvent("106sinkhole", "room3", R.Rand(2, 3));
        }
        CreateEvent("106sinkhole", "room4", R.Rand(1, 2));
        CreateEvent("room079", "room079", 0, 0);
        CreateEvent("room049", "room049", 0, 0);
        CreateEvent("room012", "room012", 0, 0);
        CreateEvent("room035", "room035", 0, 0);
        CreateEvent("008", "008", 0, 0);
        CreateEvent("room106", "room106", 0, 0);
        CreateEvent("pj", "roompj", 0, 0);
        CreateEvent("914", "914", 0, 0);
        CreateEvent("buttghost", "room2toilets", 0, 0);
        CreateEvent("toiletguard", "room2toilets", 1, 0);
        CreateEvent("room2pipes106", "room2pipes", R.Rand(0, 3));
        CreateEvent("room2pit", "room2pit", 0, 0.4f + 0.4f * ag);
        CreateEvent("testroom", "testroom", 0);
        CreateEvent("room2tunnel", "room2tunnel", 0);
        CreateEvent("room2ccont", "room2ccont", 0);
        CreateEvent("gateaentrance", "gateaentrance", 0);
        CreateEvent("gatea", "gatea", 0);
        CreateEvent("exit1", "exit1", 0);
        CreateEvent("room205", "room205", 0);
        CreateEvent("room860", "room860", 0);
        CreateEvent("room966", "room966", 0);
        CreateEvent("room1123", "room1123", 0, 0);
        CreateEvent("room2tesla", "room2tesla_lcz", 0, 0.9f);
        CreateEvent("room2tesla", "room2tesla_hcz", 0, 0.9f);
        CreateEvent("room4tunnels", "room4tunnels", 0);
        CreateEvent("room_gw", "room2gw", 0, 1.0f);
        CreateEvent("dimension1499", "dimension1499", 0);
        CreateEvent("room1162", "room1162", 0);
        CreateEvent("room2scps2", "room2scps2", 0);
        CreateEvent("room_gw", "room3gw", 0, 1.0f);
        CreateEvent("room2sl", "room2sl", 0);
        CreateEvent("medibay", "medibay", 0);
        CreateEvent("room2shaft", "room2shaft", 0);
        CreateEvent("room1lifts", "room1lifts", 0);
        CreateEvent("room2gw_b", "room2gw_b", R.Rand(0, 1));
        CreateEvent("096spawn", "room4pit", 0, 0.6f + 0.2f * ag);
        CreateEvent("096spawn", "room3pit", 0, 0.6f + 0.2f * ag);
        CreateEvent("096spawn", "room2pipes", 0, 0.4f + 0.2f * ag);
        CreateEvent("096spawn", "room2pit", 0, 0.5f + 0.2f * ag);
        CreateEvent("096spawn", "room3tunnel", 0, 0.6f + 0.2f * ag);
        CreateEvent("096spawn", "room4tunnels", 0, 0.7f + 0.2f * ag);
        CreateEvent("096spawn", "tunnel", 0, 0.6f + 0.2f * ag);
        CreateEvent("096spawn", "tunnel2", 0, 0.4f + 0.2f * ag);
        CreateEvent("096spawn", "room3z2", 0, 0.7f + 0.2f * ag);
        CreateEvent("room2pit", "room2_4", 0, 0.4f + 0.4f * ag);
        CreateEvent("room2offices035", "room2offices", 0);
        CreateEvent("room2pit106", "room2pit", 0, 0.07f + 0.1f * ag);
        CreateEvent("room1archive", "room1archive", 0, 1.0f);
    }
}
