using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>A placed room (CB's Rooms type, layout part only). Blitz world units.</summary>
public sealed class RoomInstance
{
    public int Index;
    public RoomTemplate Template = null!;
    public int Zone;
    /// <summary>The zone instance (MapGenerator regions) on the multi-zone map; -1 on CB's map.</summary>
    public int Region = -1;
    public float X, Y, Z;
    public float Angle;
    // CalculateRoomExtents results (world space, Blitz units)
    public float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
    public RoomInstance?[] Adjacent = new RoomInstance?[4];
    /// <summary>The room at the other end of its lift and stairs (layout 23's shafts).</summary>
    public RoomInstance? Far;
    public DoorInstance?[] AdjDoor = new DoorInstance?[4];
    /// <summary>CB r\RoomDoors (FillRoom-created doors that events refer to).</summary>
    public DoorInstance?[] RoomDoors = new DoorInstance?[8];
    /// <summary>Room position when FillRoom ran (its entities are placed relative to this and
    /// follow the room when CreateMap later turns or moves it).</summary>
    public float FillX, FillY, FillZ;
    /// <summary>r\Objects[i] pivots FillRoom places that events use (Blitz world after generation).</summary>
    public readonly Dictionary<int, Vector3> Objects = new();
    /// <summary>Levers FillRoom creates: the r\Objects index of the handle, its pitch and its yaw
    /// relative to the room (CB r\Levers / lever handle objects).</summary>
    public readonly List<(int obj, float pitch, float yaw)> LeverSpecs = new();
    /// <summary>Waypoints FillRoom creates with CreateWaypoint (in addition to the mesh's).</summary>
    public readonly List<Vector3> Waypoints = new();
    /// <summary>Lights added by AddLight (MaxRoomLights = 32 slots).</summary>
    public int LightCount;
    /// <summary>Generator-side extras for events (e.g. room2offices2 duck spot, forest grid).</summary>
    public readonly Dictionary<string, object> Extra = new();
    /// <summary>CreateDecal calls FillRoom makes: type, Blitz position, pitch, yaw, roll (world after generation).</summary>
    public readonly List<(int type, Vector3 pos, float pitch, float yaw, float roll, float size, bool multiply)> Decals = new();
    public int GridX => (int)MathF.Round(X / 8f, MidpointRounding.ToEven);
    public int GridY => (int)MathF.Round(Z / 8f, MidpointRounding.ToEven);
    public override string ToString() => $"{Template.Name} @({GridX},{GridY}) {Angle}°";
}

/// <summary>A door created by the map (CB's Doors type, layout part only). Blitz world units.</summary>
public sealed class DoorInstance
{
    public int Index;
    public int Level;
    public float X, Y, Z, Angle;
    public RoomInstance? Room;
    public bool Open;
    /// <summary>CB d\dir, the opening animation: 0 normal, 1 big containment, 2 heavy,
    /// 3 elevator, 4 SCP-914 (one leaf). FillRoom sometimes changes it after creation.</summary>
    public int Kind;
    /// <summary>CreateDoor's "big" argument, which picks the meshes.</summary>
    public int Model;
    public int KeyCard;
    public string Code = "";
    public bool AutoClose;
    public bool Locked;
    /// <summary>Ticks a door stays open before closing itself (d\timer; 0 = never).</summary>
    public float Timer;
    public DoorInstance? LinkedDoor;
    public bool MTFClose = true, DisableWaypoint, UseCollisionMesh;
    /// <summary>Up/down leaves (DoorNode.Vertical): no room beside the doorway for them to slide into.</summary>
    public bool Vertical;
    /// <summary>Button world positions (Blitz units) and yaws. Start at CreateDoor's defaults;
    /// FillRoom moves some.</summary>
    public readonly Vector3[] ButtonPos = new Vector3[2];
    public readonly float[] ButtonYaw = new float[2];
    /// <summary>Created by FillRoom: X/Y/Z, Angle and buttons are in the room's fill-time frame
    /// until <see cref="MapGenerator"/> resolves them against the room's final placement.</summary>
    internal bool LocalToRoom;
    /// <summary>FreeEntity'd by FillRoom: button i removed / second leaf removed.</summary>
    public readonly bool[] HasButton = { true, true };
    public bool HasObj2 = true;
}

public sealed class FacilityLayout
{
    public string Seed = "";
    public int Width, Height;
    /// <summary>MapTemp after generation (room shape codes; 255 = checkpoint), then clamped to 0/1 like CB.</summary>
    public int[,] Grid = new int[0, 0];
    public string[,] Names = new string[0, 0];
    public List<RoomInstance> Rooms = new();
    public List<DoorInstance> Doors = new();
    /// <summary>SCP annex rooms the generator carved in (not CB): their cell, the way in (from the
    /// connecting room toward the annex cell) and the room instance standing for them.</summary>
    public List<AnnexPlacement> Annex = new();
    /// <summary>Annex hallway and hub cells (not CB rooms): clusters of SCP modules hang off them.</summary>
    public List<AnnexHallPlacement> Halls = new();
    /// <summary>Tram hubs (TramHubSpecs): one 2x2-cell hall per zone.</summary>
    public List<TramHubPlacement> TramHubs = new();
    /// <summary>The multi-zone facility's zones (empty on CB's map).</summary>
    public bool MultiZone;
    /// <summary>Layout 18: sides of cells with a wall though the cell beyond is carved (an SCP's chamber against a second corridor).</summary>
    public readonly HashSet<(int x, int y, int dx, int dy)> Shut = new();
    public List<ZoneRegion> Regions = new();
    /// <summary>Layout 23: the shafts between the zones and their sub-levels.</summary>
    public readonly List<ShaftPlacement> Shafts = new();

    /// <summary>The zones that can be got to from the first light one without ever going above 'maxType' (0 light, 1 heavy)
    /// or through a Super Heavy one: where whatever lifts the lockdown to the next zones has to be.</summary>
    public static HashSet<int> ReachBelow(List<ZoneRegion> regions, int maxType)
    {
        var seen = new HashSet<int>();
        if (regions.Find(r => r.Type == 0) is not { } first) return seen;
        seen.Add(first.Id);
        var q = new Queue<ZoneRegion>(); q.Enqueue(first);
        while (q.Count > 0)
        {
            var r = q.Dequeue();
            foreach (int id in r.LinksUp.Concat(r.LinksDown).Concat(r.LinksSide))
                if (regions.Find(x => x.Id == id) is { } o && o.Type <= maxType && o.Kind != 1 && seen.Add(id)) q.Enqueue(o);
        }
        return seen;
    }

    bool? _cut008;
    /// <summary>SCP-008's chamber stands in a heavy zone whose only way in is from the Entrance Zone, which its lockdown shuts
    /// (maps before layout 10; user 2026-12-25): that lockdown is off on such a map, or it couldn't be finished.</summary>
    public bool CutOff008 => _cut008 ??= Regions.Count > 0 && CutOff(Rooms, "008", "checkpoint2");

    /// <summary>Room by room from the start: whether 'name' can only be got to through a 'gate' room.</summary>
    public static bool CutOff(List<RoomInstance> rooms, string name, string gate)
    {
        var to = rooms.Find(r => r.Template.Name == name); var start = rooms.Find(r => r.Template.Name == "start") ?? rooms.Find(r => r.Template.Name == "room2closets");
        if (to == null || start == null) return false;
        var seen = new HashSet<RoomInstance> { start }; var q = new Queue<RoomInstance>(); q.Enqueue(start);
        while (q.Count > 0)
            foreach (var o in q.Dequeue() is var cr && cr.Far != null ? cr.Adjacent.Append(cr.Far) : cr.Adjacent)
                if (o != null && o.Template.Name != gate && seen.Add(o)) { if (o == to) return false; q.Enqueue(o); }
        return true;
    }
}

/// <summary>An annex hallway cell (or a hub hall): its zone (0 LCZ, 1 HCZ, 2 EZ) and what each side opens onto.</summary>
public sealed class AnnexHallPlacement
{
    public enum Link { Hall, Entrance, Module }
    public int Gx, Gy, Zone;
    public bool Hub;
    /// <summary>Open sides: grid direction, what's there, and for a module its number and width (m).</summary>
    public readonly List<(int dx, int dy, Link kind, string number, float widthM)> Links = new();
    public RoomInstance? Room;
    public override string ToString() => $"{(Hub ? "hub" : "hall")} @({Gx},{Gy}) [{string.Join(" ", Links.Select(l => $"{l.kind}{(l.number != "" ? "-" + l.number : "")}({l.dx},{l.dy})"))}]";
}

/// <summary>An annex SCP room to place: its number, CB zone index (0 LCZ, 1 HCZ, 2 EZ) and size in metres.</summary>
public sealed record AnnexSpec(string Number, int Zone, float WidthM, float DepthM, string Class = "Euclid")
{
    /// <summary>A set the module builds far below its floor (module-local metres: x across, y up, z inward).</summary>
    public Vector3? RealmMin { get; init; }
    public Vector3? RealmMax { get; init; }
}

public sealed class AnnexPlacement
{
    public string Number = "";
    public int Gx, Gy, Dx, Dy;
    public RoomInstance? Room;
    public override string ToString() => $"SCP-{Number} @({Gx},{Gy}) in ({Dx},{Dy})";
}

/// <summary>
/// Port of CB v1.3.11's CreateMap (MapSystem.bb) plus the parts of CreateRoom, CreateDoor,
/// CalculateRoomExtents and PreventRoomOverlap that shape the layout. It uses the same
/// BlitzRandom sequence, and follows Blitz numeric rules: integer division truncates,
/// float-to-int assignments round to nearest even, and floats are 32-bit.
///
/// CB's CreateRoom calls FillRoom, and CreateDoor draws Rand(8), both inside the generation
/// loop. Their random draws affect later random room choices, so <see cref="FillRoom"/> is
/// invoked at the same point. Until FillRoom is fully ported, rooms chosen by weighted random
/// (not the fixed named ones) will drift from the original game for a given seed.
/// </summary>
public sealed partial class MapGenerator
{
    public const int Room1 = 1, Room2 = 2, Room2C = 3, Room3 = 4, Room4 = 5, ZoneAmount = 3;

    readonly List<RoomTemplate> _templates;
    readonly Func<RoomTemplate, (Vector3 min, Vector3 max)?> _extents;
    public BlitzRandom Rng { get; } = new();

    /// <summary>Called right after each room is created (CB: FillRoom inside CreateRoom).</summary>
    public Action<MapGenerator, RoomInstance>? FillRoom;
    /// <summary>Number of light/spotlight entities (non-zero position) in a template's mesh.</summary>
    public Func<RoomTemplate, int>? TemplateLightCount;
    /// <summary>Items created during generation (FillRoom's CreateItem calls).</summary>
    public ScpcbD.Sim.Items.ItemFactory Items { get; } = new();

    public const int MaxRoomLights = 32;

    /// <summary>AddLight(room, ...): the random draws (sprite roll, flicker) and the slot count.</summary>
    public void AddLight(RoomInstance r)
    {
        if (r.LightCount >= MaxRoomLights) return;
        Rng.Rand(360);
        Rng.Rand(1, 10);
        r.LightCount++;
    }

    /// <summary>CreateItem during generation; items parented to the room follow its final placement.</summary>
    public ScpcbD.Sim.Items.ItemInstance CreateItem(string name, string tempName, float x, float y, float z, RoomInstance? room,
        bool parented = true, int cr = 0, int cg = 0, int cb = 0, float ca = 1f)
    {
        var it = Items.Create(name, tempName, x, y, z, Rng, cr, cg, cb, ca);
        if (parented && room != null && InFillRoom) { it.Room = room; it.LocalToRoom = true; }
        else if (room != null && InFillRoom) it.FollowRoom = room;
        return it;
    }
    public bool IntroEnabled = true;
    /// <summary>Annex SCP rooms to carve into the map (empty: CB's own layout, untouched).</summary>
    public List<AnnexSpec> AnnexSpecs = new();
    public const string AnnexPrefix = "annex_";
    /// <summary>Which of the seed's annex placements to try (Facility retries a crowded map with the next).</summary>
    public int AnnexSalt;
    readonly Dictionary<(int, int), (AnnexSpec spec, int dx, int dy)> _annexAt = new();
    readonly Dictionary<(int, int), int> _stubZone = new();
    /// <summary>An annex hallway cell: zone, hub or not, linked hall neighbours, and the side that opens onto a CB room.</summary>
    sealed class HallCell
    {
        public int Zone;
        public bool Hub;
        public readonly HashSet<(int, int)> Links = new();
        public (int dx, int dy)? Entry;
    }
    readonly Dictionary<(int, int), HallCell> _hallAt = new();
    public const string HallName = AnnexPrefix + "hall";
    static readonly bool DupLog = System.Environment.GetEnvironmentVariable("ANNEXDUP") == "1";
    Random? _annexRng;
    /// <summary>Annex hallway cells laid on this map, modules moved by the overlap pass, modules it placed that had no room.</summary>
    public int HallCells, Relocated, Rescued;
    public static bool IsAnnex(RoomTemplate t) => t.Name.StartsWith(AnnexPrefix);

    FacilityLayout _map = null!; internal string MapSeed => _map.Seed;
    int[,] _t = null!;
    int W, H;

    /// <param name="extents">Raw rmesh-space bounds of a template's drawn mesh (GetMeshExtents
    /// of the room's opaque child), or null if the template disables the overlap check.</param>
    public MapGenerator(List<RoomTemplate> templates, Func<RoomTemplate, (Vector3 min, Vector3 max)?> extents)
    {
        _templates = templates;
        _extents = extents;
    }

    static int RoundInt(float f) => (int)MathF.Round(f, MidpointRounding.ToEven);
    int T(int x, int y) => _t[x, y];
    /// <summary>Layout 18: sides of cells with a wall and no way through, though the cell beyond is carved: an SCP's chamber that stands
    /// against a second corridor (both cells' sides are listed).</summary>
    readonly HashSet<(int x, int y, int dx, int dy)> _shut = new();
    /// <summary>Whether a cell's neighbour that way is carved and open to it (1) or not (0).</summary>
    int Nb(int x, int y, int dx, int dy) => _shut.Count > 0 && _shut.Contains((x, y, dx, dy)) ? 0 : M1(x + dx, y + dy);
    bool On(int x, int y, int dx, int dy) => Nb(x, y, dx, dy) != 0;
    int M1(int x, int y) => x < 0 || y < 0 || x >= _t.GetLength(0) || y >= _t.GetLength(1) ? 0 : Math.Min(_t[x, y], 1);   // edge-safe (annex on the map edge, mapcheck 2026-12-18)

    /// <summary>The zone type of a cell (0 light, 1 heavy, 2 entrance): by row on CB's map, by
    /// region on the multi-zone map (-1 outside every region).</summary>
    int ZoneAt(int x, int y) => MultiZone ? RegionTypeAt(x, y) : RoundInt(GetZone(y));

    float GetZone(int y) => MathF.Min(MathF.Floor((float)(W - y) / W * ZoneAmount), ZoneAmount - 1); // CB uses MapWidth here

    public FacilityLayout Generate(string seed, int mapSize = 18)
    {
        if (MultiZone) return GenerateMulti(seed);
        W = H = mapSize;
        _map = new FacilityLayout { Seed = seed, Width = W, Height = H, Grid = new int[W + 2, H + 2], Names = new string[W + 2, H + 2] };
        _t = _map.Grid;
        for (int i = 0; i <= W + 1; i++) for (int j = 0; j <= H + 1; j++) _map.Names[i, j] = "";

        Rng.Seed(BlitzRandom.SeedFromString(seed));

        // ---- carve hallways ----
        int x = W / 2, y = H - 2, temp = 0, width, height, tempheight = 0;
        for (int i = y; i <= H - 1; i++) _t[x, i] = 1;
        do
        {
            width = Rng.Rand(10, 15);
            if (x > W * 0.6f) width = -width;
            else if (x > W * 0.4f) x -= width / 2;

            if (x + width > W - 3) width = W - 3 - x;
            else if (x + width < 2) width = -x + 2;

            x = Math.Min(x, x + width);
            width = Math.Abs(width);
            for (int i = x; i <= x + width; i++) _t[Math.Min(i, W), y] = 1;

            height = Rng.Rand(3, 4);
            if (y - height < 1) height = y - 1;

            int yhallways = Rng.Rand(4, 5);
            if (GetZone(y - height) != GetZone(y - height + 1)) height--;

            for (int i = 1; i <= yhallways; i++)
            {
                int x2 = Math.Max(Math.Min(Rng.Rand(x, x + width - 1), W - 2), 2);
                while (T(x2, y - 1) != 0 || T(x2 - 1, y - 1) != 0 || T(x2 + 1, y - 1) != 0) x2++;

                if (x2 < x + width)
                {
                    if (i == 1)
                    {
                        tempheight = height;
                        x2 = Rng.Rand(2) == 1 ? x : x + width;
                    }
                    else tempheight = Rng.Rand(1, height);

                    for (int y2 = y - tempheight; y2 <= y; y2++)
                        _t[x2, y2] = GetZone(y2) != GetZone(y2 + 1) ? 255 : 1;

                    if (tempheight == height) temp = x2;
                }
            }
            x = temp;
            y -= height;
        } while (!(y < 2));

        // ---- count rooms per zone ----
        var r1 = new int[3]; var r2 = new int[3]; var r2c = new int[3]; var r3 = new int[3]; var r4 = new int[3];
        for (y = 1; y <= H - 1; y++)
        {
            int zone = RoundInt(GetZone(y));
            for (x = 1; x <= W - 1; x++)
            {
                if (_t[x, y] <= 0) continue;
                temp = M1(x + 1, y) + M1(x - 1, y) + M1(x, y + 1) + M1(x, y - 1);
                if (_t[x, y] < 255) _t[x, y] = temp;
                switch (_t[x, y])
                {
                    case 1: r1[zone]++; break;
                    case 2:
                        if (M1(x + 1, y) + M1(x - 1, y) == 2) r2[zone]++;
                        else if (M1(x, y + 1) + M1(x, y - 1) == 2) r2[zone]++;
                        else r2c[zone]++;
                        break;
                    case 3: r3[zone]++; break;
                    case 4: r4[zone]++; break;
                }
            }
        }

        // ---- force more ROOM1s ----
        for (int i = 0; i <= 2; i++)
        {
            temp = -r1[i] + 5;
            if (temp <= 0) continue;
            int yFrom = (H / ZoneAmount) * (2 - i) + 1;
            int yTo = RoundInt((H / ZoneAmount) * ((2 - i) + 1.0f)) - 2;
            int x2 = 0, y2 = 0;
            for (y = yFrom; y <= yTo; y++)
            {
                for (x = 2; x <= W - 2; x++)
                {
                    if (_t[x, y] == 0 && M1(x + 1, y) + M1(x - 1, y) + M1(x, y + 1) + M1(x, y - 1) == 1)
                    {
                        if (_t[x + 1, y] != 0) { x2 = x + 1; y2 = y; }
                        else if (_t[x - 1, y] != 0) { x2 = x - 1; y2 = y; }
                        else if (_t[x, y + 1] != 0) { x2 = x; y2 = y + 1; }
                        else if (_t[x, y - 1] != 0) { x2 = x; y2 = y - 1; }

                        bool placed = false;
                        if (_t[x2, y2] > 1 && _t[x2, y2] < 4)
                        {
                            switch (_t[x2, y2])
                            {
                                case 2:
                                    if (M1(x2 + 1, y2) + M1(x2 - 1, y2) == 2 || M1(x2, y2 + 1) + M1(x2, y2 - 1) == 2)
                                    { r2[i]--; r3[i]++; placed = true; }
                                    break;
                                case 3: r3[i]--; r4[i]++; placed = true; break;
                            }
                            if (placed)
                            {
                                _t[x2, y2]++;
                                _t[x, y] = 1;
                                r1[i]++;
                                temp--;
                            }
                        }
                    }
                    if (temp == 0) break;
                }
                if (temp == 0) break;
            }
        }

        // ---- force at least one ROOM4 and one ROOM2C per zone ----
        for (int i = 0; i <= 2; i++)
        {
            int zone = 0, temp2 = 0;
            switch (i)
            {
                case 2: zone = 2; temp2 = H / 3; break;
                case 1: zone = H / 3 + 1; temp2 = RoundInt(H * (2.0f / 3.0f) - 1); break;
                case 0: zone = RoundInt(H * (2.0f / 3.0f) + 1); temp2 = H - 2; break;
            }

            if (r4[i] < 1)
            {
                temp = 0;
                for (y = zone; y <= temp2; y++)
                {
                    for (x = 2; x <= W - 2; x++)
                    {
                        if (_t[x, y] == 3)
                        {
                            // Select 0: first neighbourhood that is entirely empty (Blitz Or is bitwise)
                            if ((_t[x + 1, y] | _t[x + 1, y + 1] | _t[x + 1, y - 1] | _t[x + 2, y]) == 0) { _t[x + 1, y] = 1; temp = 1; }
                            else if ((_t[x - 1, y] | _t[x - 1, y + 1] | _t[x - 1, y - 1] | _t[x - 2, y]) == 0) { _t[x - 1, y] = 1; temp = 1; }
                            else if ((_t[x, y + 1] | _t[x + 1, y + 1] | _t[x - 1, y + 1] | _t[x, y + 2]) == 0) { _t[x, y + 1] = 1; temp = 1; }
                            else if ((_t[x, y - 1] | _t[x + 1, y - 1] | _t[x - 1, y - 1] | _t[x, y - 2]) == 0) { _t[x, y - 1] = 1; temp = 1; }
                            if (temp == 1)
                            {
                                _t[x, y] = 4;
                                r4[i]++; r3[i]--; r1[i]++;
                            }
                        }
                        if (temp == 1) break;
                    }
                    if (temp == 1) break;
                }
            }

            if (r2c[i] < 1)
            {
                temp = 0;
                zone++;
                temp2--;
                for (y = zone; y <= temp2; y++)
                {
                    for (x = 3; x <= W - 3; x++)
                    {
                        if (_t[x, y] == 1)
                        {
                            if (_t[x - 1, y] > 0)
                            {
                                if (_t[x, y - 1] + _t[x, y + 1] + _t[x + 2, y] == 0)
                                {
                                    if (_t[x + 1, y - 2] + _t[x + 2, y - 1] + _t[x + 1, y - 1] == 0)
                                    { _t[x, y] = 2; _t[x + 1, y] = 2; _t[x + 1, y - 1] = 1; temp = 1; }
                                    else if (_t[x + 1, y + 2] + _t[x + 2, y + 1] + _t[x + 1, y + 1] == 0)
                                    { _t[x, y] = 2; _t[x + 1, y] = 2; _t[x + 1, y + 1] = 1; temp = 1; }
                                }
                            }
                            else if (_t[x + 1, y] > 0)
                            {
                                if (_t[x, y - 1] + _t[x, y + 1] + _t[x - 2, y] == 0)
                                {
                                    if (_t[x - 1, y - 2] + _t[x - 2, y - 1] + _t[x - 1, y - 1] == 0)
                                    { _t[x, y] = 2; _t[x - 1, y] = 2; _t[x - 1, y - 1] = 1; temp = 1; }
                                    else if (_t[x - 1, y + 2] + _t[x - 2, y + 1] + _t[x - 1, y + 1] == 0)
                                    { _t[x, y] = 2; _t[x - 1, y] = 2; _t[x - 1, y + 1] = 1; temp = 1; }
                                }
                            }
                            else if (_t[x, y - 1] > 0)
                            {
                                if (_t[x - 1, y] + _t[x + 1, y] + _t[x, y + 2] == 0)
                                {
                                    if (_t[x - 2, y + 1] + _t[x - 1, y + 2] + _t[x - 1, y + 1] == 0)
                                    { _t[x, y] = 2; _t[x, y + 1] = 2; _t[x - 1, y + 1] = 1; temp = 1; }
                                    else if (_t[x + 2, y + 1] + _t[x + 1, y + 2] + _t[x + 1, y + 1] == 0)
                                    { _t[x, y] = 2; _t[x, y + 1] = 2; _t[x + 1, y + 1] = 1; temp = 1; }
                                }
                            }
                            else if (_t[x, y + 1] > 0)
                            {
                                if (_t[x - 1, y] + _t[x + 1, y] + _t[x, y - 2] == 0)
                                {
                                    if (_t[x - 2, y - 1] + _t[x - 1, y - 2] + _t[x - 1, y - 1] == 0)
                                    { _t[x, y] = 2; _t[x, y - 1] = 2; _t[x - 1, y - 1] = 1; temp = 1; }
                                    else if (_t[x + 2, y - 1] + _t[x + 1, y - 2] + _t[x + 1, y - 1] == 0)
                                    { _t[x, y] = 2; _t[x, y - 1] = 2; _t[x + 1, y - 1] = 1; temp = 1; }
                                }
                            }
                            if (temp == 1) { r2c[i]++; r2[i]++; }
                        }
                        if (temp == 1) break;
                    }
                    if (temp == 1) break;
                }
            }
        }

        PlaceAnnex(seed, r1, r2, r2c, r3, r4);

        // ---- fixed room assignments ----
        int maxRooms = 55 * W / 20;
        maxRooms = Math.Max(maxRooms, r1[0] + r1[1] + r1[2] + 1);
        maxRooms = Math.Max(maxRooms, r2[0] + r2[1] + r2[2] + 1);
        maxRooms = Math.Max(maxRooms, r2c[0] + r2c[1] + r2c[2] + 1);
        maxRooms = Math.Max(maxRooms, r3[0] + r3[1] + r3[2] + 1);
        maxRooms = Math.Max(maxRooms, r4[0] + r4[1] + r4[2] + 1);
        var mapRoom = new string[Room4 + 2, maxRooms + 1];
        for (int a = 0; a < mapRoom.GetLength(0); a++) for (int b = 0; b < mapRoom.GetLength(1); b++) mapRoom[a, b] = "";

        void Set(string name, int type, int pos, int minPos, int maxPos) => SetRoom(mapRoom, name, type, pos, minPos, maxPos);
        static int Fl(float f) => (int)MathF.Floor(f);

        // zone 1
        int minP = 1, maxP = r1[0] - 1;
        mapRoom[Room1, 0] = "start";
        Set("roompj", Room1, Fl(0.1f * r1[0]), minP, maxP);
        Set("914", Room1, Fl(0.3f * r1[0]), minP, maxP);
        Set("room1archive", Room1, Fl(0.5f * r1[0]), minP, maxP);
        Set("room205", Room1, Fl(0.6f * r1[0]), minP, maxP);

        mapRoom[Room2C, 0] = "lockroom";

        minP = 1; maxP = r2[0] - 1;
        mapRoom[Room2, 0] = "room2closets";
        Set("room2testroom2", Room2, Fl(0.1f * r2[0]), minP, maxP);
        Set("room2scps", Room2, Fl(0.2f * r2[0]), minP, maxP);
        Set("room2storage", Room2, Fl(0.3f * r2[0]), minP, maxP);
        Set("room2gw_b", Room2, Fl(0.4f * r2[0]), minP, maxP);
        Set("room2sl", Room2, Fl(0.5f * r2[0]), minP, maxP);
        Set("room012", Room2, Fl(0.55f * r2[0]), minP, maxP);
        Set("room2store_armory1", Room2, Fl(0.45f * r2[0]), minP, maxP);
        Set("room2scps2", Room2, Fl(0.6f * r2[0]), minP, maxP);
        Set("room1123", Room2, Fl(0.7f * r2[0]), minP, maxP);
        Set("room2elevator", Room2, Fl(0.85f * r2[0]), minP, maxP);

        mapRoom[Room3, Fl(Rng.Rnd(0.2f, 0.8f) * r3[0])] = "room3storage";
        mapRoom[Room2C, Fl(0.5f * r2c[0])] = "room1162";
        mapRoom[Room4, Fl(0.3f * r4[0])] = "room4info";

        // zone 2
        minP = r1[0]; maxP = r1[0] + r1[1] - 1;
        Set("room079", Room1, r1[0] + Fl(0.15f * r1[1]), minP, maxP);
        Set("room106", Room1, r1[0] + Fl(0.3f * r1[1]), minP, maxP);
        Set("008", Room1, r1[0] + Fl(0.4f * r1[1]), minP, maxP);
        Set("room035", Room1, r1[0] + Fl(0.5f * r1[1]), minP, maxP);
        Set("coffin", Room1, r1[0] + Fl(0.7f * r1[1]), minP, maxP);

        minP = r2[0]; maxP = r2[0] + r2[1] - 1;
        mapRoom[Room2, r2[0] + Fl(0.1f * r2[1])] = "room2nuke";
        Set("room2tunnel", Room2, r2[0] + Fl(0.25f * r2[1]), minP, maxP);
        Set("room049", Room2, r2[0] + Fl(0.4f * r2[1]), minP, maxP);
        Set("room2shaft", Room2, r2[0] + Fl(0.6f * r2[1]), minP, maxP);
        Set("testroom", Room2, r2[0] + Fl(0.7f * r2[1]), minP, maxP);
        Set("room2servers", Room2, r2[0] + Fl(0.9f * r2[1]), minP, maxP);
        Set("room2store_armory2", Room2, r2[0] + Fl(0.8f * r2[1]), minP, maxP);

        // CB writes these into fixed slots, and two can land on one slot (513/966 at one HCZ ROOM3;
        // 3servers/3offices/3servers2 at 1, 2 or 4 EZ ROOM3s): one is lost. With annex rooms (which
        // change the counts) a taken slot moves on to the next free one, as SetRoom does.
        bool annexOn = _annexAt.Count > 0;
        void Put(int type, int pos, string name, int lo, int hi)
        {
            if (annexOn && mapRoom[type, pos] != "") SetRoom(mapRoom, name, type, pos, lo, hi);
            else mapRoom[type, pos] = name;
        }
        Put(Room3, r3[0] + Fl(0.3f * r3[1]), "room513", r3[0], r3[0] + r3[1] - 1);
        Put(Room3, r3[0] + Fl(0.6f * r3[1]), "room966", r3[0], r3[0] + r3[1] - 1);
        mapRoom[Room2C, r2c[0] + Fl(0.5f * r2c[1])] = "room2cpit";

        // zone 3
        mapRoom[Room1, r1[0] + r1[1] + r1[2] - 2] = "exit1";
        mapRoom[Room1, r1[0] + r1[1] + r1[2] - 1] = "gateaentrance";
        mapRoom[Room1, r1[0] + r1[1]] = "room1lifts";

        minP = r2[0] + r2[1]; maxP = r2[0] + r2[1] + r2[2] - 1;
        mapRoom[Room2, minP + Fl(0.1f * r2[2])] = "room2poffices";
        Set("room2cafeteria", Room2, minP + Fl(0.2f * r2[2]), minP, maxP);
        Set("room2sroom", Room2, minP + Fl(0.3f * r2[2]), minP, maxP);
        Set("room2servers2", Room2, minP + Fl(0.4f * r2[2]), minP, maxP);
        Set("room2offices", Room2, minP + Fl(0.45f * r2[2]), minP, maxP);
        Set("room2offices4", Room2, minP + Fl(0.5f * r2[2]), minP, maxP);
        Set("room860", Room2, minP + Fl(0.6f * r2[2]), minP, maxP);
        Set("medibay", Room2, minP + Fl(0.7f * r2[2]), minP, maxP);
        Set("room2store_armory3", Room2, minP + Fl(0.65f * r2[2]), minP, maxP);
        Set("room2poffices2", Room2, minP + Fl(0.8f * r2[2]), minP, maxP);
        Set("room2offices2", Room2, minP + Fl(0.9f * r2[2]), minP, maxP);

        mapRoom[Room2C, r2c[0] + r2c[1]] = "room2ccont";
        mapRoom[Room2C, r2c[0] + r2c[1] + 1] = "lockroom2";

        int ez3 = r3[0] + r3[1], ez3Hi = r3[0] + r3[1] + r3[2] - 1;
        Put(Room3, ez3 + Fl(0.3f * r3[2]), "room3servers", ez3, ez3Hi);
        Put(Room3, ez3 + Fl(0.7f * r3[2]), "room3servers2", ez3, ez3Hi);
        Put(Room3, ez3 + Fl(0.5f * r3[2]), "room3offices", ez3, ez3Hi);

        // ---- create rooms ----
        var mapRoomId = new int[Room4 + 2];
        string Pick(int shape, int gx, int gy)
        {
            if (mapRoomId[shape] < maxRooms && _map.Names[gx, gy] == "")
                if (mapRoom[shape, mapRoomId[shape]] != "") _map.Names[gx, gy] = mapRoom[shape, mapRoomId[shape]];
            return _map.Names[gx, gy];
        }

        for (y = H - 1; y >= 1; y--)
        {
            int rowZone = y < H / 3 + 1 ? 3 : (y < H * (2.0f / 3.0f) ? 2 : 1);
            for (x = 1; x <= W - 2; x++)
            {
                // an annex stub corridor: its SCP's zone (it may cross a zone line), a random room
                // of that zone, and none of CB's named rooms (its slot isn't counted)
                bool stubCell = _stubZone.TryGetValue((x, y), out int stubZone);
                int zone = stubCell ? stubZone : rowZone;
                string PickS(int shape) => stubCell ? "" : Pick(shape, x, y);
                if (_hallAt.TryGetValue((x, y), out var hall))
                {
                    CreateRoom(hall.Zone + 1, Room1, x * 8, 0, y * 8, HallName); // built by the annex
                    continue;
                }
                if (_annexAt.ContainsKey((x, y)) && M1(x + 1, y) + M1(x - 1, y) + M1(x, y + 1) + M1(x, y - 1) != 1)
                {
                    // a module cell beside another annex cell (in a cluster): still the module, never a CB corridor
                    CreateRoom(zone, Room1, x * 8, 0, y * 8, _map.Names[x, y]);
                    continue;
                }
                if (_t[x, y] == 255)
                {
                    CreateRoom(zone, Room2, x * 8, 0, y * 8, y > H / 2 ? "checkpoint1" : "checkpoint2");
                }
                else if (_t[x, y] > 0)
                {
                    temp = M1(x + 1, y) + M1(x - 1, y) + M1(x, y + 1) + M1(x, y - 1);
                    RoomInstance? r;
                    switch (temp)
                    {
                        case 1:
                            bool annex = _annexAt.ContainsKey((x, y));
                            r = CreateRoom(zone, Room1, x * 8, 0, y * 8, annex ? _map.Names[x, y] : Pick(Room1, x, y));
                            if (r != null)
                            {
                                if (_t[x, y + 1] != 0) r.Angle = 180;
                                else if (_t[x - 1, y] != 0) r.Angle = 270;
                                else if (_t[x + 1, y] != 0) r.Angle = 90;
                                else r.Angle = 0;
                            }
                            if (!annex) mapRoomId[Room1]++; // CB's forced room1s keep their slots
                            break;
                        case 2:
                            if (_t[x - 1, y] > 0 && _t[x + 1, y] > 0)
                            {
                                r = CreateRoom(zone, Room2, x * 8, 0, y * 8, PickS(Room2));
                                int a = Rng.Rand(2) == 1 ? 90 : 270;
                                if (r != null) r.Angle = a;
                                if (!stubCell) mapRoomId[Room2]++;
                            }
                            else if (_t[x, y - 1] > 0 && _t[x, y + 1] > 0)
                            {
                                r = CreateRoom(zone, Room2, x * 8, 0, y * 8, PickS(Room2));
                                int a = Rng.Rand(2) == 1 ? 180 : 0;
                                if (r != null) r.Angle = a;
                                if (!stubCell) mapRoomId[Room2]++;
                            }
                            else
                            {
                                string name = PickS(Room2C);
                                r = CreateRoom(zone, Room2C, x * 8, 0, y * 8, name);
                                if (r != null)
                                {
                                    if (_t[x - 1, y] > 0 && _t[x, y + 1] > 0) r.Angle = 180;
                                    else if (_t[x + 1, y] > 0 && _t[x, y + 1] > 0) r.Angle = 90;
                                    else if (_t[x - 1, y] > 0 && _t[x, y - 1] > 0) r.Angle = 270;
                                }
                                if (!stubCell) mapRoomId[Room2C]++;
                            }
                            break;
                        case 3:
                            r = CreateRoom(zone, Room3, x * 8, 0, y * 8, Pick(Room3, x, y));
                            if (r != null)
                            {
                                if (_t[x, y - 1] == 0) r.Angle = 180;
                                else if (_t[x - 1, y] == 0) r.Angle = 90;
                                else if (_t[x + 1, y] == 0) r.Angle = 270;
                            }
                            mapRoomId[Room3]++;
                            break;
                        case 4:
                            CreateRoom(zone, Room4, x * 8, 0, y * 8, Pick(Room4, x, y));
                            mapRoomId[Room4]++;
                            break;
                    }
                }
            }
        }

        foreach (var ((ax, ay), a) in _annexAt)
            if (ax < 1 || ax > W - 2)
            {
                var r = CreateRoom(ay < H / 3 + 1 ? 3 : (ay < H * (2.0f / 3.0f) ? 2 : 1), Room1, ax * 8, 0, ay * 8, _map.Names[ax, ay]);
                if (r != null) r.Angle = a.dx == 1 ? 270 : a.dx == -1 ? 90 : a.dy == 1 ? 180 : 0;
            }

        CreateRoom(0, Room1, (W - 1) * 8, 500, 8, "gatea");
        CreateRoom(0, Room1, (W - 1) * 8, 0, (H - 1) * 8, "pocketdimension");
        if (IntroEnabled) CreateRoom(0, Room1, 8, 0, (H - 1) * 8, "173");
        CreateRoom(0, Room1, 8, 800, 0, "dimension1499");

        PreventAllRoomOverlaps();
        CompensateAnnex();
        FixRoomOverlaps();
        AuditAndFix();   // check 3 (MapGenerator.Audit.cs)

        // ---- doors between grid cells ----
        for (int gy = 0; gy <= H; gy++) for (int gx = 0; gx <= W; gx++) _t[gx, gy] = Math.Min(_t[gx, gy], 1);

        const float spacing = 8f;
        const int transition0 = 13, transition1 = 7; // I_Zone\Transition
        for (y = H; y >= 0; y--)
        {
            int zone = y < transition1 - 1 ? 3 : (y < transition0 - 1 ? 2 : 1);
            for (x = W; x >= 0; x--)
            {
                if (_t[x, y] <= 0) continue;
                int big = zone == 2 ? 2 : 0;
                foreach (var r in _map.Rooms)
                {
                    r.Angle = WrapAngle(r.Angle);
                    if (RoundInt(r.X / 8f) != x || RoundInt(r.Z / 8f) != y) continue;

                    int a = (int)r.Angle;
                    bool east = r.Template.Shape switch
                    {
                        RoomShape.Room1 => a == 90,
                        RoomShape.Room2 => a == 90 || a == 270,
                        RoomShape.Room2C => a == 0 || a == 90,
                        RoomShape.Room3 => a == 0 || a == 180 || a == 90,
                        _ => true,
                    };
                    bool isAnnex = AnnexCell(x, y);
                    if (east && x + 1 < W + 1 && _t[x + 1, y] > 0 && !isAnnex && !AnnexCell(x + 1, y))
                    {
                        int open = Math.Max(Rng.Rand(-3, 1), 0);
                        r.AdjDoor[0] = CreateDoor(r.Zone, x * spacing + spacing / 2f, 0, y * spacing, 90, r, open != 0, big);
                    }
                    bool south = r.Template.Shape switch
                    {
                        RoomShape.Room1 => a == 180,
                        RoomShape.Room2 => a == 0 || a == 180,
                        RoomShape.Room2C => a == 180 || a == 90,
                        RoomShape.Room3 => a == 180 || a == 90 || a == 270,
                        _ => true,
                    };
                    if (south && y + 1 < H + 1 && _t[x, y + 1] > 0 && !isAnnex && !AnnexCell(x, y + 1))
                    {
                        int open = Math.Max(Rng.Rand(-3, 1), 0);
                        r.AdjDoor[3] = CreateDoor(r.Zone, x * spacing, 0, y * spacing + spacing / 2f, 0, r, open != 0, big);
                    }
                    break;
                }
            }
        }

        FinishLayout();
        return _map;
    }

    /// <summary>The end of CreateMap shared by both maps: room-local entities resolved, the annex
    /// placements and halls recorded, adjacency.</summary>
    void FinishLayout()
    {
        ResolveRoomLocal();
        DropCoveredSeals();
        DedupeAnnex();
        foreach (var r in _map.Rooms)
            if (IsAnnex(r.Template) && _annexAt.TryGetValue((r.GridX, r.GridY), out var ap) && !_map.Annex.Any(x => x.Number == ap.spec.Number))
                _map.Annex.Add(new AnnexPlacement { Number = ap.spec.Number, Gx = r.GridX, Gy = r.GridY, Dx = ap.dx, Dy = ap.dy, Room = r });
        foreach (var ((hx, hy), hc) in _hallAt.OrderBy(h => h.Key.Item2).ThenBy(h => h.Key.Item1))
        {
            var hp = new AnnexHallPlacement { Gx = hx, Gy = hy, Zone = hc.Zone, Hub = hc.Hub, Room = _map.Rooms.Find(r => r.Template.Name == HallName && r.GridX == hx && r.GridY == hy) };
            foreach (var (dx, dy) in Dirs4)
            {
                if (hc.Links.Contains((dx, dy))) hp.Links.Add((dx, dy, AnnexHallPlacement.Link.Hall, "", 0));
                else if (hc.Entry == (dx, dy)) hp.Links.Add((dx, dy, AnnexHallPlacement.Link.Entrance, "", 0));
                else if (_annexAt.TryGetValue((hx + dx, hy + dy), out var am) && (am.dx, am.dy) == (dx, dy))
                    hp.Links.Add((dx, dy, AnnexHallPlacement.Link.Module, am.spec.Number, am.spec.WidthM));
            }
            _map.Halls.Add(hp);
        }

        _map.Shut.UnionWith(_shut);
        // ---- adjacency ----
        foreach (var r in _map.Rooms)
        {
            r.Angle = WrapAngle(r.Angle);
            Array.Clear(r.Adjacent);
            foreach (var o in _map.Rooms)
            {
                if (r != o)
                {
                    if (o.Z == r.Z)
                    {
                        if (o.X == r.X + 8f) { r.Adjacent[0] = o; r.AdjDoor[0] ??= o.AdjDoor[2]; }
                        else if (o.X == r.X - 8f) { r.Adjacent[2] = o; r.AdjDoor[2] ??= o.AdjDoor[0]; }
                    }
                    else if (o.X == r.X)
                    {
                        if (o.Z == r.Z - 8f) { r.Adjacent[1] = o; r.AdjDoor[1] ??= o.AdjDoor[3]; }
                        else if (o.Z == r.Z + 8f) { r.Adjacent[3] = o; r.AdjDoor[3] ??= o.AdjDoor[1]; }
                    }
                }
                if (r.Adjacent[0] != null && r.Adjacent[1] != null && r.Adjacent[2] != null && r.Adjacent[3] != null) break;
            }
            if (_shut.Count > 0 && r.Y == 0) for (int i = 0; i < 4; i++) if (_shut.Contains((RoundInt(r.X / 8f), RoundInt(r.Z / 8f), i == 0 ? 1 : i == 2 ? -1 : 0, i == 1 ? -1 : i == 3 ? 1 : 0))) r.Adjacent[i] = null;
        }
    }

    /// <summary>Moves FillRoom-created doors and items with their room's final position and turn
    /// (CB parents them to r\obj before CreateMap turns it and PreventRoomOverlap moves it).</summary>
    void ResolveRoomLocal()
    {
        Vector3 Xf(RoomInstance r, Vector3 p) =>
            new Vector3(r.X, r.Y, r.Z) + RotY(p - new Vector3(r.FillX, r.FillY, r.FillZ), r.Angle);
        foreach (var d in _map.Doors)
        {
            if (!d.LocalToRoom || d.Room == null) continue;
            var r = d.Room;
            var p = Xf(r, new Vector3(d.X, d.Y, d.Z));
            d.X = p.X; d.Y = p.Y; d.Z = p.Z;
            d.Angle += r.Angle;
            for (int i = 0; i < 2; i++) { d.ButtonPos[i] = Xf(r, d.ButtonPos[i]); d.ButtonYaw[i] += r.Angle; }
            d.LocalToRoom = false;
        }
        foreach (var r in _map.Rooms)
        {
            foreach (var k in new List<int>(r.Objects.Keys)) r.Objects[k] = Xf(r, r.Objects[k]);
            for (int i = 0; i < r.Decals.Count; i++) { var d = r.Decals[i]; r.Decals[i] = (d.type, Xf(r, d.pos), d.pitch, d.yaw + r.Angle, d.roll, d.size, d.multiply); }
            for (int i = 0; i < r.Waypoints.Count; i++) r.Waypoints[i] = Xf(r, r.Waypoints[i]);
        }
        foreach (var it in Items.Items)
        {
            if (it.FollowRoom is { } fr)
            {
                it.X += fr.X - fr.FillX; it.Y += fr.Y - fr.FillY; it.Z += fr.Z - fr.FillZ;
                it.FollowRoom = null;
                continue;
            }
            if (!it.LocalToRoom || it.Room == null) continue;
            var p = Xf(it.Room, new Vector3(it.X, it.Y, it.Z));
            it.X = p.X; it.Y = p.Y; it.Z = p.Z;
            it.Yaw += it.Room.Angle;
            it.LocalToRoom = false;
        }
    }

    static bool SetRoom(string[,] mapRoom, string name, int type, int pos, int minPos, int maxPos)
    {
        if (maxPos < minPos) return false;
        bool looped = false, canPlace = true;
        while (mapRoom[type, pos] != "")
        {
            pos++;
            if (pos > maxPos)
            {
                if (!looped) { pos = minPos + 1; looped = true; }
                else { canPlace = false; break; }
            }
        }
        if (canPlace) mapRoom[type, pos] = name;
        return canPlace;
    }

    public static float WrapAngle(float a)
    {
        if (float.IsInfinity(a)) return 0f;
        while (a < 0) a += 360;
        while (a >= 360) a -= 360;
        return a;
    }

    // ---------------- CreateRoom / CreateDoor (layout parts) ----------------

    /// <summary>CreateRoom: a named template if it exists, else a commonness-weighted random
    /// template for the zone and shape. Calls FillRoom and computes extents like the original
    /// (before CreateMap applies the room's turn, so first extents are unrotated).</summary>
    public RoomInstance? CreateRoom(int zone, int shape, float x, float y, float z, string name = "")
    {
        RoomTemplate? chosen = null;
        if (name != "")
        {
            name = name.ToLowerInvariant();
            chosen = _templates.Find(rt => rt.Name == name);
        }
        if (chosen == null)
        {
            int total = 0;
            foreach (var rt in _templates)
                for (int i = 0; i <= 4; i++)
                    if (rt.Zones[i] == zone && (int)rt.Shape == shape) { total += rt.Commonness; break; }
            int pick = Rng.Rand(total);
            int acc = 0;
            foreach (var rt in _templates)
            {
                for (int i = 0; i <= 4; i++)
                {
                    if (rt.Zones[i] == zone && (int)rt.Shape == shape)
                    {
                        acc += rt.Commonness;
                        if (pick > acc - rt.Commonness && pick <= acc) { chosen = rt; break; }
                    }
                }
                if (chosen != null) break;
            }
            if (chosen == null) return null;
        }

        var r = new RoomInstance { Index = _map.Rooms.Count, Template = chosen, Zone = zone, X = x, Y = y, Z = z, FillX = x, FillY = y, FillZ = z };
        _map.Rooms.Add(r);
        InFillRoom = true;
        FillRoom?.Invoke(this, r);
        // FillRoom's tail: one AddLight per template light (Rand(360) + Rand(1,10) each, while
        // the room has free light slots).
        int lights = TemplateLightCount?.Invoke(chosen) ?? 0;
        for (int i = 0; i < lights; i++) AddLight(r);
        InFillRoom = false;
        CalculateRoomExtents(r);
        return r;
    }

    /// <summary>CreateDoor's layout-relevant part, including its unconditional Rand(8) draw.</summary>
    /// <summary>Layout 3: may this annex SCP stand in a region of this kind on this attempt? A SHZ SCP: a Super Heavy Zone
    /// first, plain heavy containment second. An LQZ SCP: a Living Quarter Zone first, any other after. Nothing else
    /// goes into either.</summary>
    static bool KindFits(AnnexSpec s, int kind, int attempt)
    {
        if (IsShzSpec(s)) return attempt == 0 ? kind == KindShz : kind == KindNormal;
        if (IsLqzSpec(s)) return attempt == 0 ? kind == KindLqz : kind != KindShz;
        return kind == KindNormal;
    }

    public DoorInstance CreateDoor(int level, float x, float y, float z, float angle, RoomInstance? room,
        bool open = false, int big = 0, int keycard = 0, string code = "", bool useCollisionMesh = false)
    {
        var d = new DoorInstance
        {
            Index = _map.Doors.Count, Level = level, X = x, Y = y, Z = z, Angle = angle, Room = room,
            Open = open, Kind = big, Model = big, KeyCard = keycard, Code = code, UseCollisionMesh = useCollisionMesh,
            LocalToRoom = InFillRoom && room != null,
        };
        // Buttons: placed in world space before the frame turns, then turned with it.
        if (big == 1)
        {
            d.ButtonPos[0] = new Vector3(x, y, z) + RotY(new Vector3(-432f * RMesh.RoomScale, 0.7f, 192f * RMesh.RoomScale), angle);
            d.ButtonPos[1] = new Vector3(x, y, z) + RotY(new Vector3(432f * RMesh.RoomScale, 0.7f, -192f * RMesh.RoomScale), angle);
            d.ButtonYaw[0] = 90 + angle; d.ButtonYaw[1] = 270 + angle;
        }
        else
        {
            d.ButtonPos[0] = new Vector3(x, y, z) + RotY(new Vector3(0.6f, 0.7f, -0.1f), angle);
            d.ButtonPos[1] = new Vector3(x, y, z) + RotY(new Vector3(-0.6f, 0.7f, 0.1f), angle);
            d.ButtonYaw[0] = angle; d.ButtonYaw[1] = 180 + angle;
        }
        // If d\open And big = False And Rand(8) = 1: Blitz evaluates every operand.
        bool r8 = Rng.Rand(8) == 1;
        d.AutoClose = open && big == 0 && r8;
        _map.Doors.Add(d);
        return d;
    }

    /// <summary>Blitz yaw rotation of a vector (left-handed, y up): TFormVector by RotateEntity 0,yaw,0.</summary>
    public static Vector3 RotY(Vector3 v, float yawDeg)
    {
        float a = yawDeg * (MathF.PI / 180f);
        float c = MathF.Cos(a), s = MathF.Sin(a);
        return new Vector3(v.X * c - v.Z * s, v.Y, v.X * s + v.Z * c);
    }

    /// <summary>Rooms created so far (CB "For r2 = Each Rooms" inside FillRoom).</summary>
    public IReadOnlyList<RoomInstance> CurrentRooms => _map.Rooms;

    /// <summary>MapTemp(x, y) during generation, 0 outside the grid.</summary>
    public int CurrentGrid(float fx, float fy)
    {
        int gx = (int)fx, gy = (int)fy;
        return gx >= 0 && gy >= 0 && gx < _t.GetLength(0) && gy < _t.GetLength(1) ? _t[gx, gy] : 0;
    }

    /// <summary>Layout 6+: a checkpoint's "GEAR" seal (CB seals the far side when the grid cell there is empty) that ends
    /// up on another room's door is dropped. CB's check looks at the unturned -z cell at fill time; the multi-zone
    /// layout turns and moves checkpoints afterwards, so the seal landed on the next room's door: two doors in one
    /// frame, the keypad over the button (user report 2026-12-20, seed mq3xbtgwpg33h: 4 doubled checkpoint doors).
    /// Gated on the layout version because saves keep door state by list position.</summary>
    void DropCoveredSeals()
    {
        if (LayoutVersion < 6) return;
        var referenced = new HashSet<DoorInstance>();
        foreach (var r in _map.Rooms) foreach (var rd in r.RoomDoors) if (rd != null) referenced.Add(rd);
        foreach (var d in _map.Doors) if (d.LinkedDoor != null) referenced.Add(d.LinkedDoor);
        int dropped = _map.Doors.RemoveAll(d => d.Code == "GEAR" && !referenced.Contains(d) && d.LinkedDoor == null
            && _map.Doors.Any(o => o != d && MathF.Abs(o.Y - d.Y) < 1f && MathF.Abs(o.X - d.X) < 1f && MathF.Abs(o.Z - d.Z) < 1f));
        if (dropped > 0) for (int i = 0; i < _map.Doors.Count; i++) _map.Doors[i].Index = i;
    }

    /// <summary>True while FillRoom runs: entities it creates are relative to the room.</summary>
    internal bool InFillRoom;

    // ---------------- overlap handling ----------------

    void CalculateRoomExtents(RoomInstance r)
    {
        if (r.Template.Name == HallName)
        {
            float c = _hallAt.TryGetValue((RoundInt(r.X / 8f), RoundInt(r.Z / 8f)), out var hc) && hc.Hub ? HubHalf : HallHalf;
            r.MinX = r.X - c + 0.05f; r.MaxX = r.X + c - 0.05f; r.MinZ = r.Z - c + 0.05f; r.MaxZ = r.Z + c - 0.05f; r.MinY = -0.5f; r.MaxY = 3f;
            return;
        }
        if (IsAnnex(r.Template))
        {
            if (!_annexAt.TryGetValue((RoundInt(r.X / 8f), RoundInt(r.Z / 8f)), out var a)) return;
            var (fmn, fmx) = AnnexFootprint(r.X, r.Z, a.dx, a.dy, a.spec);
            r.MinX = fmn.X; r.MinZ = fmn.Y; r.MaxX = fmx.X; r.MaxZ = fmx.Y; r.MinY = -0.5f; r.MaxY = 3f;
            return;
        }
        if (r.Template.DisableOverlapCheck) return;
        var e = _extents(r.Template);
        if (e == null) return;
        const float shrink = 0.05f;
        var mn = TFormVector(e.Value.min, r.Angle);
        var mx = TFormVector(e.Value.max, r.Angle);
        r.MinX = mn.X + shrink + r.X; r.MinY = mn.Y + shrink; r.MinZ = mn.Z + shrink + r.Z;
        r.MaxX = mx.X - shrink + r.X; r.MaxY = mx.Y - shrink; r.MaxZ = mx.Z - shrink + r.Z;
        if (r.MinX > r.MaxX) (r.MinX, r.MaxX) = (r.MaxX, r.MinX);
        if (r.MinZ > r.MaxZ) (r.MinZ, r.MaxZ) = (r.MaxZ, r.MinZ);
    }

    /// <summary>TFormVector from the room entity (yaw + RoomScale) to world, Blitz yaw matrix.</summary>
    static Vector3 TFormVector(Vector3 v, float yawDeg)
    {
        float a = yawDeg * (MathF.PI / 180f);
        float c = MathF.Cos(a), s = MathF.Sin(a);
        float k = RMesh.RoomScale;
        return new Vector3((v.X * c - v.Z * s) * k, v.Y * k, (v.X * s + v.Z * c) * k);
    }

    /// <summary>Rooms whose bounds still overlap an annex room after PreventRoomOverlap (a test report).</summary>
    public List<(RoomInstance annex, RoomInstance other)> AnnexOverlaps()
    {
        var list = new List<(RoomInstance, RoomInstance)>();
        foreach (var a in _map.Rooms)
            if (IsAnnex(a.Template))
                foreach (var b in _map.Rooms)
                    if (b != a && b.Y == 0 && !b.Template.DisableOverlapCheck && Overlaps(a, b, 0.06f)) list.Add((a, b));
        return list;
    }

    /// <summary>An annex module's floor rectangle in Blitz units: its front wall straddles the edge
    /// between the cell it hangs off and its own cell (door centred on the edge, like CB's), and it
    /// runs DepthM metres into its cell (and beyond, into cells kept empty for it).</summary>
    static (Vector2 min, Vector2 max) AnnexFootprint(float cellX, float cellZ, int dx, int dy, AnnexSpec s)
    {
        const float m = 0.5f;        // metres to Blitz units (BlitzToMeters = 2)
        const float shrink = 0.05f;  // CalculateRoomExtents' shrink
        var d = new Vector2(dx, dy); var p = new Vector2(-dy, dx);
        var edge = new Vector2(cellX, cellZ) - d * 4f;
        var a = edge + d * (0.6f * m) + p * (s.WidthM / 2 * m); // past its front wall and door: the frame shares the edge with the room it hangs off
        var b = edge + d * (s.DepthM * m) - p * (s.WidthM / 2 * m);
        return (Vector2.Min(a, b) + new Vector2(shrink), Vector2.Max(a, b) - new Vector2(shrink));
    }

    /// <summary>
    /// Carves one dead end (a ROOM1 cell) per annex SCP into its zone, branching off a straight
    /// corridor (which becomes a ROOM3) or a ROOM3 (which becomes a ROOM4), where the module's whole
    /// footprint lands on empty cells. Runs after CB's own carving; draws from its own seeded
    /// random so the same seed always gives the same map.
    /// </summary>
    void PlaceAnnex(string seed, int[] r1, int[] r2, int[] r2c, int[] r3, int[] r4)
    {
        if (AnnexSpecs.Count == 0) return;
        var rng = new Random(BlitzRandom.SeedFromString(seed) ^ 0x0A11E8 ^ (AnnexSalt * 7919));
        var used = new HashSet<(int, int)>();
        // layout 3: a gate room stands alone out on the map's edge (its big room reaches about two cells round it)
        if (MultiZone && HasKinds)
            foreach (var g in _regions.Where(g => g.GateCell.x >= 0))
                for (int ax = -2; ax <= 2; ax++) for (int ay = -2; ay <= 2; ay++)
                {
                    int qx = g.GateCell.x + ax, qy = g.GateCell.y + ay;
                    if (qx >= 0 && qy >= 0 && qx <= W + 1 && qy <= H + 1 && _t[qx, qy] == 0) used.Add((qx, qy));
                }
        // layout 3: an SHZ link stays a chamber with a door at each end: nothing may be laid beside it
        foreach (var (gx, gy) in _linkRoom.Count > 0 ? _linkRoom.Keys.ToList() : _shzGate.ToList())   // (layout 7: nor beside a living quarters checkpoint)
            foreach (var (dx, dy) in Dirs4)
                if (_t[gx + dx, gy + dy] == 0) used.Add((gx + dx, gy + dy));
        // cells CB fills after the grid: the pocket dimension and the intro room
        used.Add((W - 1, H - 1)); used.Add((1, H - 1));
        used.UnionWith(AnnexAvoid);
        foreach (var s in _map.Shafts) foreach (var c in new[] { s.UpCell, s.DownCell }) { used.Add(c); foreach (var (dx, dy) in Dirs4) if (_t[c.x + dx, c.y + dy] == 0) used.Add((c.x + dx, c.y + dy)); }   // (a shaft room fills its cell)
        ReserveCbRooms(rng, used, r1, r2, r2c, r3, r4);
        // the start room (CB's first ROOM1 in creation order) reaches far beyond its cell: keep away
        (int x, int y) start = (-9, -9);
        for (int y = H - 1; y >= 1 && start.x < 0; y--)
            for (int x = 1; x <= W - 2; x++)
                if (_t[x, y] == 1 && (!MultiZone || RegionAt(x, y) == 0)) { start = (x, y); break; }
        if (MultiZone && StartCell.x >= 0) start = StartCell;   // layout 2: the start's region isn't always region 0 (mapcheck 2026-12-18)
        // its real bounds (Blitz units), turned like the generator will turn it (toward its corridor)
        var startMin = new Vector2(start.x * 8 - 4, start.y * 8 - 4); var startMax = startMin + new Vector2(8);
        if (start.x > 0 && _templates.Find(t => t.Name == "start") is { } st0 && _extents(st0) is { } se)
        {
            float ang = M1(start.x, start.y + 1) != 0 ? 180 : M1(start.x - 1, start.y) != 0 ? 270 : M1(start.x + 1, start.y) != 0 ? 90 : 0;
            var a = TFormVector(se.min, ang); var b = TFormVector(se.max, ang);
            startMin = Vector2.Min(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z)) + new Vector2(start.x * 8, start.y * 8) - new Vector2(1);
            startMax = Vector2.Max(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z)) + new Vector2(start.x * 8, start.y * 8) + new Vector2(1);
        }
        bool In(int x, int y) => x >= 0 && y >= 0 && x <= W + 1 && y <= H + 1;
        bool Free(int x, int y) => !In(x, y) ? x >= -3 && y >= -3 && x <= W + 4 && y <= H + 4 && !used.Contains((x, y)) : _t[x, y] == 0 && !used.Contains((x, y));
        bool Empty(int x, int y) => !In(x, y) || (_t[x, y] == 0 && !used.Contains((x, y)));
        var dirs = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };

        // biggest first; later retries try other orders
        var order = AnnexSalt < 4 ? AnnexSpecs.OrderByDescending(a => a.WidthM * a.DepthM).ToList() : AnnexSpecs.OrderBy(_ => rng.Next()).ToList();
        _annexRng = rng;

        bool NearBad(int qx, int qy)
        {
            if (qx * 8 + 4 > startMin.X && qx * 8 - 4 < startMax.X && qy * 8 + 4 > startMin.Y && qy * 8 - 4 < startMax.Y) return true;
            for (int ax = qx - 1; ax <= qx + 1; ax++)
                for (int ay = qy - 1; ay <= qy + 1; ay++)
                    if (In(ax, ay) && _t[ax, ay] == 255) return true;
            return false;
        }

        // ---- clusters (user request 2026-12-09): per zone, a wide annex hallway (1-3 cells) off a
        // spare corridor cell, ending in a hub hall; several modules hang off the hub's sides and
        // the hallway's. The hall cells are annex-built (CB counts and names don't see them).
        var clustered = new HashSet<string>();
        // CB's EZ corner rooms (room2ccont above all) reach well past their cells: clusters keep off their neighbours
        var bigCorner = new HashSet<(int, int)>();
        for (int y = 1; y <= H - 1; y++)
            for (int x = 1; x <= W - 2; x++)
            {
                if (_t[x, y] != 2 || ZoneAt(x, y) != 2 || _stubZone.ContainsKey((x, y))) continue;
                if (M1(x + 1, y) + M1(x - 1, y) == 2 || M1(x, y + 1) + M1(x, y - 1) == 2) continue;
                for (int ax = x - 1; ax <= x + 1; ax++) for (int ay = y - 1; ay <= y + 1; ay++) bigCorner.Add((ax, ay));
            }
        // the tram hubs first (one per zone, 2x2 cells): they need the most room
        var hubSw = System.Diagnostics.Stopwatch.StartNew();
        PlaceTramHubs(used, start, rng, r1, r2, r2c, r3, r4, Free, NearBad, bigCorner, order, clustered);
        if (System.Environment.GetEnvironmentVariable("HUBCHECK") == "1") Godot.GD.Print($"tram hub placement {hubSw.ElapsedMilliseconds} ms");
        long tHubs = hubSw.ElapsedMilliseconds; hubSw.Restart();

        foreach (int zone in new[] { 2, 1, 0 })
        {
            if (NoClusters) break;
            // one cluster a zone, of exactly three SCPs of one object class (user design 2026-12-10:
            // most annex rooms stand alone off the halls and junctions); the biggest class first
            // (layout 3: a cluster is of one region kind too, rooted in a region of that kind: SHZ, LQZ or plain)
            bool kindsC = MultiZone && HasKinds;
            int KG(AnnexSpec a) => !kindsC ? 0 : IsShzSpec(a) ? KindShz : IsLqzSpec(a) ? KindLqz : KindNormal;
            var classes = order.Where(a => a.Zone == zone && !clustered.Contains(a.Number)).GroupBy(a => (a.Class, KG(a))).Where(g => g.Count() >= 3)
                .OrderByDescending(g => g.Count()).ThenBy(_ => rng.Next()).Select(g => g.Key).ToList();
            // (layout 15: three of one wing as well, standing in it, where a class has three; else as before)
            var picks = classes.Select(c => (cls: c.Class, kg: c.Item2, wing: Wing.None)).ToList();
            if (HasWings && zone < 2)
                picks.InsertRange(0, order.Where(a => a.Zone == zone && !clustered.Contains(a.Number) && Winged(a)).GroupBy(a => (a.Class, KG(a), Wings.Of(a.Number))).Where(g => g.Count() >= 3)
                    .OrderByDescending(g => g.Count()).ThenBy(_ => rng.Next()).Select(g => g.Key).ToList());
            foreach (var (cls, kg, cw) in picks)
            {
            var zs = order.Where(a => a.Zone == zone && a.Class == cls && KG(a) == kg && !clustered.Contains(a.Number) && (cw == Wing.None || Wings.Of(a.Number) == cw)).OrderBy(_ => rng.Next()).ToList(); // which three: the seed's pick
            int bestKey = -1;
            (int x, int y) bestAt = default; int bdx = 0, bdy = 0;
            List<(int, int)>? bestChain = null;
            List<(AnnexSpec s, int cx, int cy, int dx, int dy, List<(int, int)> cells)>? bestMods = null;
            for (int ny = 1; ny <= H - 1; ny++)
                for (int nx = 1; nx <= W - 2; nx++)
                {
                    int tn = _t[nx, ny];
                    if (tn == 0 || tn == 255 || (nx, ny) == start || used.Contains((nx, ny)) || ZoneAt(nx, ny) != zone) continue;
                    if (kindsC && KindAt(nx, ny) != kg) continue;
                    if (cw != Wing.None && !InWing(zs[0], nx, ny)) continue;
                    bool straight = tn == 2 && (M1(nx + 1, ny) + M1(nx - 1, ny) == 2 || M1(nx, ny + 1) + M1(nx, ny - 1) == 2);
                    bool stub = _stubZone.TryGetValue((nx, ny), out int sz) && sz == zone + 1 && tn is 2 or 3;
                    if (!stub && !((straight && r2[zone] > NeedR2[zone] && R3Ok(zone, r3[zone] + 1)) || (tn == 3 && r3[zone] > NeedR3[zone] && R3Ok(zone, r3[zone] - 1)))) continue;
                    foreach (var (dx, dy) in Dirs4)
                    {
                        var chain = new List<(int, int)>();
                        for (int L = 1; L <= 3; L++)
                        {
                            int hx = nx + dx * L, hy = ny + dy * L;
                            if (hx < 1 || hx > W - 2 || hy < 1 || hy > H - 1 || !Free(hx, hy) || ZoneAt(hx, hy) != zone || NearBad(hx, hy) || bigCorner.Contains((hx, hy))) break;
                            chain.Add((hx, hy));
                            // nothing but the chain (and the corridor it leaves) touches a hall cell
                            bool clear = true;
                            foreach (var (cx0, cy0) in chain)
                                foreach (var (ox, oy) in Dirs4)
                                {
                                    var q = (cx0 + ox, cy0 + oy);
                                    if (chain.Contains(q) || q == (nx, ny)) continue;
                                    if (!Empty(q.Item1, q.Item2)) clear = false;
                                }
                            if (!clear) break;
                            // modules: the hub's three free sides first, then the hallway's sides
                            var claimed = new HashSet<(int, int)>(chain) { (nx, ny) };
                            var rects = new List<(Vector2, Vector2)>();
                            for (int i = 0; i < chain.Count; i++)
                            {
                                var arms = new List<(int, int)> { (-dx, -dy) };
                                if (i < chain.Count - 1) arms.Add((dx, dy));
                                rects.AddRange(HallRects(chain[i].Item1, chain[i].Item2, i == chain.Count - 1, arms));
                            }
                            var slots = new List<((int x, int y) h, int sx, int sy)>();
                            var hub = chain[^1];
                            foreach (var sd in new[] { (dx, dy), (-dy, dx), (dy, -dx) }) slots.Add((hub, sd.Item1, sd.Item2));
                            for (int i = 0; i < chain.Count - 1; i++)
                                foreach (var sd in new[] { (-dy, dx), (dy, -dx) }) slots.Add((chain[i], sd.Item1, sd.Item2));
                            var mods = new List<(AnnexSpec s, int cx, int cy, int dx, int dy, List<(int, int)> cells)>();
                            var taken = new HashSet<int>();
                            foreach (var sp in zs)
                                for (int k = 0; k < slots.Count && mods.Count < 3; k++)
                                {
                                    if (taken.Contains(k)) continue;
                                    var (h, sx, sy) = slots[k];
                                    int tx = h.x + sx, ty = h.y + sy;
                                    if (tx < 0 || tx > W + 1 || ty < 1 || ty > H - 1) continue;
                                    var cells = ModuleCells(sp, tx, ty, sx, sy);
                                    bool ok = true;
                                    foreach (var (qx, qy) in cells)
                                    {
                                        if (!Free(qx, qy) || claimed.Contains((qx, qy)) || NearBad(qx, qy) || bigCorner.Contains((qx, qy))) { ok = false; break; }
                                        foreach (var (ox, oy) in Dirs4)
                                        {
                                            var q = (qx + ox, qy + oy);
                                            if (cells.Contains(q) || claimed.Contains(q)) continue;
                                            if (!Empty(q.Item1, q.Item2)) { ok = false; break; }
                                        }
                                        if (!ok) break;
                                    }
                                    if (!ok) continue;
                                    var fp = AnnexFootprint(tx * 8, ty * 8, sx, sy, sp);
                                    var arm = HallRects(h.x, h.y, h == hub, new[] { (sx, sy) })[1];
                                    if (rects.Any(r => Hit(r, fp)) || mods.Any(m => Hit(AnnexFootprint(m.cx * 8, m.cy * 8, m.dx, m.dy, m.s), arm))) continue;
                                    mods.Add((sp, tx, ty, sx, sy, cells));
                                    claimed.UnionWith(cells);
                                    rects.Add(fp); rects.Add(arm);
                                    taken.Add(k);
                                    break;
                                }
                            if (mods.Count < 3) continue;
                            int key = mods.Count * 1000 + (L == 2 ? 200 : L == 1 ? 100 : 0) + rng.Next(100);
                            if (key > bestKey) { bestKey = key; bestAt = (nx, ny); bdx = dx; bdy = dy; bestChain = new List<(int, int)>(chain); bestMods = mods; }
                        }
                    }
                }
            if (bestChain == null || bestMods == null) continue; // no spot for this class: try the next
            // the corridor it leaves gains a side (a straight -> ROOM3, a ROOM3 -> ROOM4); stubs aren't counted
            if (!_stubZone.ContainsKey(bestAt))
            {
                if (_t[bestAt.x, bestAt.y] == 2) { r2[zone]--; r3[zone]++; } else { r3[zone]--; r4[zone]++; }
            }
            _t[bestAt.x, bestAt.y]++;
            used.Add(bestAt);
            for (int i = 0; i < bestChain.Count; i++)
            {
                var c = bestChain[i];
                _t[c.Item1, c.Item2] = 1;
                used.Add(c);
                var hc = new HallCell { Zone = zone, Hub = i == bestChain.Count - 1, Entry = i == 0 ? (-bdx, -bdy) : null };
                if (i > 0) hc.Links.Add((-bdx, -bdy));
                if (i < bestChain.Count - 1) hc.Links.Add((bdx, bdy));
                _hallAt[c] = hc;
                _map.Names[c.Item1, c.Item2] = HallName;
                HallCells++;
            }
            EnsureHallTemplate();
            foreach (var m in bestMods)
            {
                _t[m.cx, m.cy] = 1;
                foreach (var c in m.cells) used.Add(c);
                _map.Names[m.cx, m.cy] = AnnexPrefix + m.s.Number;
                if (DupLog && _annexAt.Any(kv => kv.Value.spec.Number == m.s.Number && kv.Key != (m.cx, m.cy))) Godot.GD.Print($"annexdup: {m.s.Number} again at {(m.cx, m.cy)} [MapGenerator.cs:{new System.Diagnostics.StackTrace(true).GetFrame(0)?.GetFileLineNumber()}]");
                _annexAt[(m.cx, m.cy)] = (m.s, m.dx, m.dy);
                _annexRegion.Add(RegionAt(bestAt.x, bestAt.y)); AnnexRegionOf[m.s.Number] = RegionAt(bestAt.x, bestAt.y);
                EnsureAnnexTemplate(m.s);
                clustered.Add(m.s.Number);
            }
            ClusterClass.Add($"{ZoneName(zone)} {cls}: {string.Join(",", bestMods.Select(x => x.s.Number))}");
            break; // the zone's one cluster
            }
        }

        // A module with no spot gets a hallway (user request 2026-12-09): annex hall cells, turning
        // as they need, up to 6 long, off a spare corridor cell or an annex hall of its zone, out to
        // free space for it. Hall cells aren't CB's, so they cost CB's rooms nothing.
        bool HallRescue(AnnexSpec s)
        {
            int zone = s.Zone;
            var nodes = new List<(int x, int y, int parent, int dx, int dy, int depth, bool cb)>();
            var seen = new HashSet<(int, int)>();
            // (layout 3: only off a region of a kind that suits it; a hall out in a gap could lead anywhere)
            bool kindsR = MultiZone && HasKinds;
            bool RootKind(int x, int y) => !kindsR || (KindAt(x, y) is var k && k >= 0 && (IsShzSpec(s) ? k != KindLqz : KindFits(s, k, 1)));
            foreach (var c in _hallAt.Where(h => h.Value.Zone == zone).Select(h => h.Key))
                if (RootKind(c.Item1, c.Item2)) nodes.Add((c.Item1, c.Item2, -1, 0, 0, 0, false));
            for (int ny = 1; ny <= H - 1; ny++)
                for (int nx = 1; nx <= W - 2; nx++)
                {
                    int tn = _t[nx, ny];
                    if (tn == 0 || tn == 255 || (nx, ny) == start || used.Contains((nx, ny)) || AnnexCell(nx, ny) || ZoneAt(nx, ny) != zone || !RootKind(nx, ny)) continue;
                    bool straight = tn == 2 && (M1(nx + 1, ny) + M1(nx - 1, ny) == 2 || M1(nx, ny + 1) + M1(nx, ny - 1) == 2);
                    bool stub = _stubZone.TryGetValue((nx, ny), out int sz) && sz == zone + 1 && tn is 2 or 3;
                    if (stub || (straight && r2[zone] > NeedR2[zone] && R3Ok(zone, r3[zone] + 1)) || (tn == 3 && r3[zone] > NeedR3[zone] && R3Ok(zone, r3[zone] - 1)) ||
                        (tn == 2 && !straight && r2c[zone] > NeedR2C[zone] && R3Ok(zone, r3[zone] + 1)) ||
                        (tn == 1 && (r1[zone] > NeedR1[zone] || CanAddDeadEnd(zone, r2, r3, used))))
                        nodes.Add((nx, ny, -1, 0, 0, 0, true));
                }
            nodes = nodes.OrderBy(_ => rng.Next()).ToList();
            int chainFirst(int j) { while (nodes[nodes[j].parent].parent >= 0) j = nodes[j].parent; return j; }
            foreach (var n in nodes) seen.Add((n.x, n.y));
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                var path = new List<(int, int)>();
                for (int j = i; nodes[j].parent >= 0; j = nodes[j].parent) path.Add((nodes[j].x, nodes[j].y));
                int rootIdx = i; while (nodes[rootIdx].parent >= 0) rootIdx = nodes[rootIdx].parent;
                var root = nodes[rootIdx];
                foreach (var d in Dirs4.OrderBy(_ => rng.Next()))
                {
                    int tx = n.x + d.Item1, ty = n.y + d.Item2;
                    if (n.parent < 0 && !n.cb)
                    {
                        var h = _hallAt[(n.x, n.y)];
                        if (h.Links.Contains(d) || h.Entry == d || (_annexAt.TryGetValue((tx, ty), out var am) && (am.dx, am.dy) == d)) continue;
                    }
                    if (seen.Contains((tx, ty)) || path.Contains((tx, ty))) continue;
                    // the module here (not straight off CB's corridor: the normal passes tried that)
                    if (!(n.cb && n.parent < 0) && tx >= 0 && tx <= W + 1 && ty >= 1 && ty <= H - 1)
                    {
                        var cells = ModuleCells(s, tx, ty, d.Item1, d.Item2);
                        var ours = new HashSet<(int, int)>(path) { (n.x, n.y) };
                        bool ok = true;
                        foreach (var (qx, qy) in cells)
                        {
                            if (!Free(qx, qy) || ours.Contains((qx, qy)) || NearBad(qx, qy) || bigCorner.Contains((qx, qy))) { ok = false; break; }
                            foreach (var (ox, oy) in Dirs4)
                            {
                                var q = (qx + ox, qy + oy);
                                if (cells.Contains(q) || ours.Contains(q) || _hallAt.ContainsKey(q) || _annexAt.ContainsKey(q)) continue;
                                if (!Empty(q.Item1, q.Item2)) { ok = false; break; }
                            }
                            if (!ok) break;
                        }
                        if (ok)
                        {
                            var fp = AnnexFootprint(tx * 8, ty * 8, d.Item1, d.Item2, s);
                            foreach (var (c, a) in _annexAt) if (Hit(AnnexFootprint(c.Item1 * 8, c.Item2 * 8, a.dx, a.dy, a.spec), fp)) { ok = false; break; }
                            foreach (var (c, h) in _hallAt) if (HallRects(c.Item1, c.Item2, h.Hub, h.Links).Any(r => Hit(r, fp))) { ok = false; break; }
                        }
                        if (ok)
                        {
                            // lay it: the corridor it leaves (CB's counts), the hall cells root first, the module
                            bool deadEnd = false;
                            if (root.cb && !_stubZone.ContainsKey((root.x, root.y)))
                            {
                                int rx = root.x, ry = root.y;
                                switch (_t[rx, ry])
                                {
                                    case 1:
                                        // a dead end becomes a straight or a corner (its old neighbour and the hall cell)
                                        r1[zone]--; deadEnd = true;
                                        var first = nodes[chainFirst(i)];
                                        if (_t[2 * rx - first.x, 2 * ry - first.y] != 0) r2[zone]++; else r2c[zone]++;
                                        break;
                                    case 2:
                                        bool st = M1(rx + 1, ry) + M1(rx - 1, ry) == 2 || M1(rx, ry + 1) + M1(rx, ry - 1) == 2;
                                        if (st) r2[zone]--; else r2c[zone]--;
                                        r3[zone]++;
                                        break;
                                    default: r3[zone]--; r4[zone]++; break;
                                }
                            }
                            if (root.cb) { _t[root.x, root.y]++; used.Add((root.x, root.y)); }
                            EnsureHallTemplate();
                            var chain = new List<int>();
                            for (int j = i; nodes[j].parent >= 0; j = nodes[j].parent) chain.Insert(0, j);
                            foreach (int j in chain)
                            {
                                var c = nodes[j];
                                var hc = new HallCell { Zone = zone };
                                hc.Links.Add((-c.dx, -c.dy));
                                var p = nodes[c.parent];
                                if (p.parent < 0 && p.cb) { hc.Links.Clear(); hc.Entry = (-c.dx, -c.dy); }
                                else _hallAt[(p.x, p.y)].Links.Add((c.dx, c.dy));
                                _hallAt[(c.x, c.y)] = hc;
                                _t[c.x, c.y] = 1;
                                used.Add((c.x, c.y));
                                _map.Names[c.x, c.y] = HallName;
                                HallCells++;
                            }
                            if (In(tx, ty)) _t[tx, ty] = 1;
                            foreach (var c in cells) used.Add(c);
                            _map.Names[tx, ty] = AnnexPrefix + s.Number;
                            if (DupLog && _annexAt.Any(kv => kv.Value.spec.Number == s.Number && kv.Key != (tx, ty))) Godot.GD.Print($"annexdup: {s.Number} again at {(tx, ty)} [MapGenerator.cs:{new System.Diagnostics.StackTrace(true).GetFrame(0)?.GetFileLineNumber()}]");
                            _annexAt[(tx, ty)] = (s, d.Item1, d.Item2);
                            _annexRegion.Add(RegionAt(root.x, root.y)); AnnexRegionOf[s.Number] = RegionAt(root.x, root.y);
                            EnsureAnnexTemplate(s);
                            Rescued++;
                            if (deadEnd && r1[zone] < NeedR1[zone]) AddDeadEnd(zone, r1, r2, r3, r4, used, rng);
                            return true;
                        }
                    }
                    // or a hall cell on toward free space
                    if (n.depth >= 6 || tx < 1 || tx > W - 2 || ty < 1 || ty > H - 1 || !Free(tx, ty) || ZoneAt(tx, ty) != zone || NearBad(tx, ty) || bigCorner.Contains((tx, ty))) continue;
                    bool clear = true;
                    foreach (var (ox, oy) in Dirs4)
                    {
                        var q = (tx + ox, ty + oy);
                        if (q == (n.x, n.y) || path.Contains(q)) continue;
                        if (!Empty(q.Item1, q.Item2)) { clear = false; break; }
                    }
                    if (!clear) continue;
                    seen.Add((tx, ty));
                    nodes.Add((tx, ty, i, d.Item1, d.Item2, n.depth + 1, false));
                }
            }
            return false;
        }

        // new branch points (user design 2026-12-10): a dead end pushed one cell out leaves a corridor
        // cell for a module to hang off, filled with one of its zone's own junction rooms; one a region
        // (one a zone on CB's map)
        long tClusters = hubSw.ElapsedMilliseconds; hubSw.Restart();
        var pathBuf = new List<(int, int)>(); var cellsBuf = new List<(int, int)>(); var allBuf = new HashSet<(int, int)>();
        long cPass = 0, cCell = 0, cTry = 0, cCand = 0;
        long tRescue = 0;
        var rescueSw = new System.Diagnostics.Stopwatch();
        if (MultiZone) foreach (var reg in _regions) AddBranchPoint(reg.Type, used, start, rng, reg.Id);
        else for (int z = 0; z < 3; z++) AddBranchPoint(z, used, start, rng);

        // layout 15: every SCP that can goes into its own wing first; then those left over, anywhere in their zone
        var winged = new HashSet<string>();
        foreach (bool wingPass in HasWings ? new[] { true, false } : new[] { false })
        foreach (var s0 in order)
        {
            if (clustered.Contains(s0.Number) || winged.Contains(s0.Number)) continue;
            if (wingPass && !Winged(s0)) continue;
            bool placed = false;
            // HCZ hasn't room for all its modules (002, 003, 009, 015-020): one that finds no spot in its
            // own zone, even by a rescue hallway, spills over into the next zone (its own zone first)
            // (layout 3: a SHZ SCP goes to a Super Heavy Zone, or failing that heavy containment; never further)
            bool kinds = MultiZone && HasKinds;
            // (an LQZ SCP: a Living Quarter Zone, then any of the Entrance Zone, then heavy containment)
            int[] zOrder = kinds && IsShzSpec(s0) ? new[] { 1, 1 } : kinds && IsLqzSpec(s0) ? new[] { 2, 2, 1 } : s0.Zone switch { 1 => new[] { 1, 0, 2 }, 0 => LayoutVersion >= 11 ? new[] { 0, 1, 2 } : new[] { 0, 1 }, _ => new[] { 2, 1 } };   // layout 11: light containment is full on some seeds, the Entrance Zone never is
            for (int zAttempt = 0; zAttempt < (wingPass ? 1 : zOrder.Length); zAttempt++)
            {
            int zTry = zOrder[zAttempt];
            if (placed) break;
            var s = s0 with { Zone = zTry };
            // (layout 19: a wing may have two regions; the emptier first)
            var wingRegs = wingPass ? _regions.Where(r => (r.Type, r.Kind) == WingGroup(s0) && r.Wings.Any(w => w.Wing == Wings.Of(s0.Number))).Select(r => r.Id).OrderBy(id => _annexRegion.Count(q => q == id)).ToList() : new List<int>();
            if (wingPass && wingRegs.Count == 0) break;
            for (int grow = 0; grow <= (wingPass ? Math.Min(3, MaxBranchPoints) : MaxBranchPoints) && !placed; grow++)
            {
            // out of spots: give the zone a new branch point and try again (user request 2026-12-09)
            if (grow > 0 && !AddBranchPoint(s.Zone, used, start, rng, wingRegs.Count == 0 ? -1 : wingRegs[(grow - 1) % wingRegs.Count])) break;
            // passes, best first: nothing but its corridor touching the module's cells, a T off a
            // straight corridor or a ROOM3, the shortest corridor stub (0-5 cells) out to free space;
            // then other rooms may sit beside the module's cells; then off spare corners/dead ends too
            // (multi-zone) a pass whose spots are all in regions fuller than the zone's emptiest is kept
            // as a fallback while later passes look for a spot in an emptier region (pass 24 uses it)
            List<(int nx, int ny, int dx, int dy, int cx, int cy, List<(int, int)> cells, List<(int, int)> path)>? fallback = null, widest = null; int widestD = 0;
            int emptiest = MultiZone && _regions.Any(r => r.Type == s.Zone) ? _regions.Where(r => r.Type == s.Zone).Min(r => _annexRegion.Count(x => x == r.Id)) : 0;
            if (wingPass) emptiest = wingRegs.Count > 1 ? _annexRegion.Count(x => x == wingRegs[0]) : int.MaxValue;   // (a wing all in one region: nothing to even out)
            // layout 16: in the loose passes a way in may run beside another chamber's back or side (claimed, but no corridor: no
            // door comes of it); one chamber to each gap in the corridors sent half of light containment's to other zones
            bool besideClaimed = LayoutVersion >= 16 && s.Zone == 0;   // (light only: heavy packed that tight left SCP-106's office no room on 15 maps in 120)
            // layout 18 (user 2026-12-28): and the chamber's own cell may stand against a second corridor, a wall between them
            bool WallOk((int x, int y) q) => In(q.x, q.y) && _t[q.x, q.y] is > 0 and < 255 && !used.Contains(q) && !_fixedName.ContainsKey(q) && !_linkRoom.ContainsKey(q) && !_shzGate.Contains(q) && !HubCell(q.x, q.y) && !_hallAt.ContainsKey(q);
            bool walls = LayoutVersion >= 18 && MultiZone;
            for (int pass = 0; pass < 25 && !placed; pass++)
            {
                int stubLen = pass % 6;
                bool loose = (pass / 6) % 2 == 1, relaxed = pass >= 12;
                var cands = new List<(int nx, int ny, int dx, int dy, int cx, int cy, List<(int, int)> cells, List<(int, int)> path)>();
                bool? canDeadEnd = null;   // the grid doesn't change during one scan: ask once (it scans the whole grid)
                cPass++;
                if (pass == 24) { if ((widest ?? fallback) == null) break; cands = (widest ?? fallback)!; }
                else
                for (int ny = 1; ny <= H - 1; ny++)
                    for (int nx = 1; nx <= W - 2; nx++)
                    {
                        int tn = _t[nx, ny];
                        if (tn == 0 || tn == 255 || (nx, ny) == start || used.Contains((nx, ny)) || ZoneAt(nx, ny) != s.Zone) continue;
                        if (kinds && !KindFits(s0, KindAt(nx, ny), zAttempt)) continue;
                        if (wingPass && !InWing(s0, nx, ny)) continue;
                        bool straight = tn == 2 && (Nb(nx, ny, 1, 0) + Nb(nx, ny, -1, 0) == 2 || Nb(nx, ny, 0, 1) + Nb(nx, ny, 0, -1) == 2);
                        // only a spare cell of its shape: CB places its named rooms by shape and zone
                        bool ok0 = (straight && r2[s.Zone] > NeedR2[s.Zone] && R3Ok(s.Zone, r3[s.Zone] + 1)) || (tn == 3 && r3[s.Zone] > NeedR3[s.Zone] && R3Ok(s.Zone, r3[s.Zone] - 1));
                        // an annex corridor (stub or branch point) isn't one of CB's counted cells: branch off it freely
                        if (_stubZone.TryGetValue((nx, ny), out int sz) && sz == s.Zone + 1 && tn is 2 or 3) ok0 = true;
                        // (a dead end used up is replaced, see AddDeadEnd)
                        if (relaxed) ok0 |= (tn == 2 && !straight && r2c[s.Zone] > NeedR2C[s.Zone] && R3Ok(s.Zone, r3[s.Zone] + 1)) ||
                                            (tn == 1 && (r1[s.Zone] > NeedR1[s.Zone] || (canDeadEnd ??= CanAddDeadEnd(s.Zone, r2, r3, used))));
                        if (!ok0) continue;
                        cCell++;
                        // the way in: k1 cells along d1, then k2 along d2 (one turn at most); the module faces d2
                        foreach (var (d1x, d1y) in dirs)
                        for (int k1 = 0; k1 <= stubLen; k1++)
                        for (int turn = 0; turn < (k1 == 0 ? 1 : 2); turn++)   // straight on, or a turn either way (no array per step: perf)
                        {
                            int dx = k1 == 0 ? d1x : turn == 0 ? -d1y : d1y, dy = k1 == 0 ? d1y : turn == 0 ? d1x : -d1x;
                            int k2 = stubLen + 1 - k1;
                            if (k2 < 1) continue;
                            cTry++;
                            // every path starts with k1 (at least one) cells along d1, each of which must be Free: a
                            // blocked one there rejects the spot below anyway, so skip building it (perf)
                            bool run = true;
                            for (int k = 1; k <= Math.Max(k1, 1) && run; k++) run = Free(nx + d1x * k, ny + d1y * k);
                            if (!run) continue;
                            int px = -dy, py = dx;
                            // (perf 2026-12-16: the path, cells and cell set are reused buffers and every cell is
                            // checked for range and freedom as it's added, so a spot that fails costs no
                            // allocations; the spots accepted, and their order, are as before)
                            var path = pathBuf; path.Clear();
                            for (int k = 1; k <= k1; k++) path.Add((nx + d1x * k, ny + d1y * k));
                            int tx = nx + d1x * k1, ty = ny + d1y * k1;
                            for (int k = 1; k <= k2; k++) path.Add((tx + dx * k, ty + dy * k));
                            int cx = path[^1].Item1, cy = path[^1].Item2;
                            // the stub's corridor cells lie in the grid CB fills (they may cross a zone line:
                            // they keep the SCP's zone); the annex's own cell may also stand in the empty
                            // ring around it (its room is made below)
                            bool inRange = true;
                            foreach (var (qx, qy) in path)
                            {
                                bool own = (qx, qy) == (cx, cy);
                                if (qx < (own ? 0 : 1) || qx > (own ? W + 1 : W - 2) || qy < 1 || qy > H - 1 || !Free(qx, qy)) { inRange = false; break; }
                            }
                            if (!inRange) continue;
                            // the module: its cell, the cell beyond if it's deeper than one, the side cells if wider
                            var cells = cellsBuf; cells.Clear(); cells.Add((cx, cy));
                            bool deep = s.DepthM > 15.8f, wide = s.WidthM / 2 > 8.05f;
                            if (deep) cells.Add((cx + dx, cy + dy));
                            if (wide) { cells.Add((cx + px, cy + py)); cells.Add((cx - px, cy - py)); }
                            if (deep && wide) { cells.Add((cx + dx + px, cy + dy + py)); cells.Add((cx + dx - px, cy + dy - py)); }
                            bool ok = true;
                            for (int ci = 1; ci < cells.Count; ci++) if (!Free(cells[ci].Item1, cells[ci].Item2)) { ok = false; break; }
                            if (!ok) continue;
                            var all = allBuf; all.Clear(); foreach (var c in cells) all.Add(c); foreach (var c in path) all.Add(c);
                            // the entrance cells (stub and module cell) touch only their own corridor, so they
                            // stay a straight corridor and a dead end; in the strict passes nothing else
                            // touches the module's other cells either (CB's big rooms reach past their cells)
                            if (ok)
                                foreach (var (qx, qy) in loose ? (IEnumerable<(int, int)>)path : all)
                                {
                                    foreach (var (ox, oy) in dirs)
                                    {
                                        var q = (qx + ox, qy + oy);
                                        if (all.Contains(q) || q == (nx, ny) && (qx, qy) == path[0]) continue;
                                        if (!Empty(q.Item1, q.Item2) && !(besideClaimed && loose && In(q.Item1, q.Item2) && _t[q.Item1, q.Item2] == 0) && !(walls && loose && (qx, qy) == (cx, cy) && WallOk(q))) { ok = false; break; }
                                    }
                                    if (!ok) break;
                                }
                            // CB's checkpoints and the start room reach well past their cells and never move
                            if (ok)
                                foreach (var (qx, qy) in all)
                                {
                                    if (qx * 8 + 4 > startMin.X && qx * 8 - 4 < startMax.X && qy * 8 + 4 > startMin.Y && qy * 8 - 4 < startMax.Y) { ok = false; break; }
                                    for (int ax = qx - 1; ax <= qx + 1 && ok; ax++)
                                        for (int ay = qy - 1; ay <= qy + 1; ay++)
                                            if (In(ax, ay) && _t[ax, ay] == 255) { ok = false; break; }
                                    if (!ok) break;
                                }
                            if (ok) { cCand++; cands.Add((nx, ny, dx, dy, cx, cy, cells.Concat(path).Distinct().ToList(), new List<(int, int)>(path))); }
                        }
                    }
                if (cands.Count == 0) continue;
                // spread over the zone's regions (multi-zone): the spot in the region with the fewest annex rooms
                // (one whose zone is full: a part for its kind of hazard next door, where there's a choice)
                if (HasWings && !wingPass && Wings.Of(s0.Number) is var ow and not Wing.None && cands.Any(c => RegionAt(c.nx, c.ny) is var rc and >= 0 && _regions[rc].WingAt(c.nx) == ow))
                    cands = cands.Where(c => RegionAt(c.nx, c.ny) is var rc and >= 0 && _regions[rc].WingAt(c.nx) == ow).ToList();
                int RegionLoad(int x, int y) { int reg = RegionAt(x, y); return reg < 0 ? 0 : _annexRegion.Count(r => r == reg); }
                int least = cands.Min(c => RegionLoad(c.nx, c.ny));
                cands = cands.Where(c => RegionLoad(c.nx, c.ny) == least).ToList();
                if (pass < 24 && least > emptiest) { fallback ??= cands; continue; }
                // layout 19: a spot right by another chamber only if no pass has a roomier one
                int Room(int x, int y) => _annexAt.Count == 0 ? 999 : _annexAt.Keys.Min(k => (k.Item1 - x) * (k.Item1 - x) + (k.Item2 - y) * (k.Item2 - y));
                if (LayoutVersion >= 19 && pass < 24)
                {
                    var roomy = cands.Where(c => Room(c.cx, c.cy) >= 5).ToList();
                    if (roomy.Count == 0) { fallback ??= cands; continue; }
                    cands = roomy;
                    // layout 24 (user 2026-12-31): the two floors of a zone with a sub-level have the room to stand them evenly: well apart, or as
                    // far apart as any pass can
                    if (LayoutVersion >= 24 && cands.Any(c => HasTwoFloors(c.nx, c.ny)))
                    {
                        var apart = cands.Where(c => !HasTwoFloors(c.nx, c.ny) || Room(c.cx, c.cy) >= Apart(c.nx, c.ny)).ToList();
                        if (apart.Count == 0) { int most = cands.Max(c => Room(c.cx, c.cy)); if (most > widestD) { widestD = most; widest = cands.Where(c => Room(c.cx, c.cy) == most).ToList(); } continue; }
                        cands = apart;
                    }
                }
                var p = cands[rng.Next(cands.Count)];
                if (LayoutVersion >= 24 && HasTwoFloors(p.nx, p.ny) && _annexAt.Count > 0) { int far = cands.Max(c => Room(c.cx, c.cy)); var best = cands.Where(c => Room(c.cx, c.cy) * 10 >= far * 8).ToList(); p = best[rng.Next(best.Count)]; }
                else
                // layout 19 (user 2026-12-28: SCPs stood quite close together): of eight spots, the one furthest from other chambers
                if (LayoutVersion >= 19 && _annexAt.Count > 0)
                {
                    int far = Room(p.cx, p.cy);
                    for (int k = 0; k < 7; k++) { var o = cands[rng.Next(cands.Count)]; int d = Room(o.cx, o.cy); if (d > far) { far = d; p = o; } }
                }
                // the corridor it hangs off gains an opening
                bool fromStub = _stubZone.ContainsKey((p.nx, p.ny));
                switch (fromStub ? -1 : _t[p.nx, p.ny])
                {
                    case -1: break; // uncounted annex corridor: CB's counts don't change
                    case 1:
                        r1[s.Zone]--;
                        var (fx, fy) = p.path[0];
                        if (On(p.nx, p.ny, p.nx - fx, p.ny - fy)) r2[s.Zone]++; else r2c[s.Zone]++;
                        used.Add((p.nx, p.ny));
                        break;
                    case 2:
                        bool st = Nb(p.nx, p.ny, 1, 0) + Nb(p.nx, p.ny, -1, 0) == 2 || Nb(p.nx, p.ny, 0, 1) + Nb(p.nx, p.ny, 0, -1) == 2;
                        if (st) r2[s.Zone]--; else r2c[s.Zone]--;
                        r3[s.Zone]++;
                        break;
                    default: r3[s.Zone]--; r4[s.Zone]++; break;
                }
                _t[p.nx, p.ny]++;
                // the stub: corridor cells, straight or the one corner (CB picks their rooms)
                for (int k = 0; k < p.path.Count - 1; k++)
                {
                    var (qx, qy) = p.path[k];
                    _t[qx, qy] = 2;
                    _stubZone[(qx, qy)] = s.Zone + 1; // not counted in r2/r2c: CB's named rooms keep their slots
                }
                _t[p.cx, p.cy] = 1;
                if (walls)
                    foreach (var (ox, oy) in dirs)
                    {
                        int qx = p.cx + ox, qy = p.cy + oy;
                        if ((ox, oy) == (-p.dx, -p.dy) || !In(qx, qy) || _t[qx, qy] == 0) continue;
                        _shut.Add((p.cx, p.cy, ox, oy)); _shut.Add((qx, qy, -ox, -oy));
                    }
                foreach (var c in p.cells) used.Add(c);
                _map.Names[p.cx, p.cy] = AnnexPrefix + s.Number;
                if (DupLog && _annexAt.Any(kv => kv.Value.spec.Number == s.Number && kv.Key != (p.cx, p.cy))) Godot.GD.Print($"annexdup: {s.Number} again at {(p.cx, p.cy)} [MapGenerator.cs:{new System.Diagnostics.StackTrace(true).GetFrame(0)?.GetFileLineNumber()}]");
                _annexAt[(p.cx, p.cy)] = (s, p.dx, p.dy);
                _annexRegion.Add(RegionAt(p.nx, p.ny)); AnnexRegionOf[s.Number] = RegionAt(p.nx, p.ny);
                if (wingPass) winged.Add(s0.Number);
                EnsureAnnexTemplate(s);
                placed = true;
                // CB's named dead ends need their cells: replace a dead end that became a corridor
                if (r1[s.Zone] < NeedR1[s.Zone]) AddDeadEnd(s.Zone, r1, r2, r3, r4, used, rng);
            }
            }
            if (!placed && !wingPass) { rescueSw.Restart(); placed = HallRescue(s); tRescue += rescueSw.ElapsedMilliseconds; }
            if (placed && zTry != s0.Zone) AnnexSpilled++;
            }
            if (!placed && !wingPass) AnnexUnplaced.Add(s0.Number);
        }
        if (GenProf) Godot.GD.Print($"placeannex: hubs {tHubs} clusters {tClusters} singles {hubSw.ElapsedMilliseconds - tRescue} rescue {tRescue} | passes {cPass} cells {cCell} tries {cTry} cands {cCand}");
    }

    /// <summary>The region each placed module's corridor is in (multi-zone; -1 on CB's map), in placing order.</summary>
    readonly List<int> _annexRegion = new();
    /// <summary>The region each placed annex SCP branches off (layout 3's mapcheck: SHZ/LQZ kinds).</summary>
    public readonly Dictionary<string, int> AnnexRegionOf = new();
    /// <summary>Annex modules per region id (multi-zone), for --annex-mapcheck.</summary>
    public int AnnexInRegion(int id) => _annexRegion.Count(r => r == id);
    /// <summary>The clusters made (zone, class, SCPs), for --annex-mapcheck.</summary>
    public readonly List<string> ClusterClass = new();
    static string ZoneName(int z) => z switch { 1 => "HCZ", 2 => "EZ", _ => "LCZ" };
    /// <summary>Test switch: no clusters (every module hangs off CB's corridors on its own).</summary>
    public static bool NoClusters;
    /// <summary>Modules placed outside their own zone (theirs was full); reported by --annex-mapcheck.</summary>
    public int AnnexSpilled;
    /// <summary>Cells no SCP's chamber may take on this try (Facility.GenerateLayout: they clashed on an earlier one).</summary>
    public readonly HashSet<(int, int)> AnnexAvoid = new();
    static readonly (int, int)[] Dirs4 = { (1, 0), (-1, 0), (0, 1), (0, -1) };
    /// <summary>Half sizes in Blitz units: a hub hall is 12 m square, a hallway 6 m wide.</summary>
    const float HubHalf = 3f, HallHalf = 1.5f;
    bool AnnexCell(int x, int y) => _annexAt.ContainsKey((x, y)) || _hallAt.ContainsKey((x, y));

    void EnsureAnnexTemplate(AnnexSpec s)
    {
        if (_templates.Find(t => t.Name == AnnexPrefix + s.Number) == null)
            _templates.Add(new RoomTemplate { Id = _templates.Count, Name = AnnexPrefix + s.Number, Description = $"SCP-{s.Number} (annex)", Shape = RoomShape.Room1, Commonness = 0 });
    }

    void EnsureHallTemplate()
    {
        if (_templates.Find(t => t.Name == HallName) == null)
            _templates.Add(new RoomTemplate { Id = _templates.Count, Name = HallName, Description = "Annex hallway", Shape = RoomShape.Room1, Commonness = 0 });
    }

    /// <summary>The grid cells a module takes: its own, the one beyond if it's deeper than a cell, the side ones if wider.</summary>
    static List<(int, int)> ModuleCells(AnnexSpec s, int cx, int cy, int dx, int dy)
    {
        int px = -dy, py = dx;
        var cells = new List<(int, int)> { (cx, cy) };
        bool deep = s.DepthM > 15.8f, wide = s.WidthM / 2 > 8.05f;
        if (deep) cells.Add((cx + dx, cy + dy));
        if (wide) { cells.Add((cx + px, cy + py)); cells.Add((cx - px, cy - py)); }
        if (deep && wide) { cells.Add((cx + dx + px, cy + dy + py)); cells.Add((cx + dx - px, cy + dy - py)); }
        return cells;
    }

    /// <summary>A hall cell's floor rectangles (Blitz units): its core, then one arm per given side out to the cell edge.</summary>
    static List<(Vector2, Vector2)> HallRects(int x, int y, bool hub, IEnumerable<(int, int)> arms)
    {
        float c = hub ? HubHalf : HallHalf;
        var o = new Vector2(x * 8, y * 8);
        var list = new List<(Vector2, Vector2)> { (o - new Vector2(c - 0.05f), o + new Vector2(c - 0.05f)) };
        foreach (var (dx, dy) in arms)
        {
            var d = new Vector2(dx, dy); var p = new Vector2(-dy, dx);
            var a = o + d * c + p * HallHalf; var b = o + d * 4f - p * HallHalf;
            list.Add((Vector2.Min(a, b) + new Vector2(0.05f), Vector2.Max(a, b) - new Vector2(0.05f)));
        }
        return list;
    }

    static bool Hit((Vector2 mn, Vector2 mx) a, (Vector2 mn, Vector2 mx) b) => a.mn.X < b.mx.X && a.mx.X > b.mn.X && a.mn.Y < b.mx.Y && a.mx.Y > b.mn.Y;

    /// <summary>
    /// The overlap pass (user request 2026-12-09), run once CB's rooms stand where they'll stay:
    /// a module whose floor runs into a CB room (CB's big rooms reach past their cells), or one
    /// that found no room at all, is moved to free space reached by new annex hallway cells off an
    /// annex hall of its zone (up to 3 cells). A moved module's old cell becomes a hallway, so the
    /// CB doorway it hung off still leads somewhere.
    /// </summary>
    void CompensateAnnex()
    {
        if (_annexRng == null) return;
        var rng = _annexRng;
        var boxes = new List<(Vector2, Vector2)>();
        var roomCells = new HashSet<(int, int)>();
        foreach (var r in _map.Rooms)
        {
            roomCells.Add((r.GridX, r.GridY));
            if (IsAnnex(r.Template) || r.Y != 0 || r.Template.DisableOverlapCheck || r.MaxX - r.MinX < 0.01f) continue;
            boxes.Add((new Vector2(r.MinX, r.MinZ), new Vector2(r.MaxX, r.MaxZ)));
        }
        bool In(int x, int y) => x >= 0 && y >= 0 && x <= W + 1 && y <= H + 1;
        bool NearCheckpoint(int x, int y)
        {
            for (int ax = x - 1; ax <= x + 1; ax++)
                for (int ay = y - 1; ay <= y + 1; ay++)
                    if (In(ax, ay) && _t[ax, ay] == 255) return true;
            return false;
        }
        (Vector2, Vector2) Fp((int x, int y) c, (AnnexSpec spec, int dx, int dy) a) => AnnexFootprint(c.x * 8, c.y * 8, a.dx, a.dy, a.spec);
        List<(Vector2, Vector2)> HallRectsOf((int x, int y) c, HallCell h)
        {
            var arms = new List<(int, int)>(h.Links);
            if (h.Entry is { } e) arms.Add(e);
            foreach (var d in Dirs4)
                if (_annexAt.TryGetValue((c.x + d.Item1, c.y + d.Item2), out var am) && (am.dx, am.dy) == d) arms.Add(d);
            return HallRects(c.x, c.y, h.Hub, arms);
        }

        bool TryPlace(AnnexSpec spec, (int x, int y)? old, int maxDepth = -1)
        {
            int zone = spec.Zone;
            (AnnexSpec spec, int dx, int dy) oldA = default;
            if (old is { } o0) oldA = _annexAt[o0];
            // everything else of the annex: cells and floor rectangles
            var cellsTaken = new HashSet<(int, int)>();
            var rects = new List<(Vector2, Vector2)>();
            foreach (var (c, a) in _annexAt)
            {
                if (old == c) continue;
                foreach (var q in ModuleCells(a.spec, c.Item1, c.Item2, a.dx, a.dy)) cellsTaken.Add(q);
                rects.Add(Fp(c, a));
            }
            foreach (var (c, h) in _hallAt) rects.AddRange(HallRectsOf(c, h));
            var oldCells = old is { } o1 ? ModuleCells(spec, o1.x, o1.y, oldA.dx, oldA.dy) : new List<(int, int)>();
            bool Taken(int x, int y) => (!oldCells.Contains((x, y)) && ((In(x, y) && _t[x, y] != 0) || roomCells.Contains((x, y)))) || _hallAt.ContainsKey((x, y)) || cellsTaken.Contains((x, y));
            bool Clear((Vector2, Vector2) r) => !boxes.Any(b => Hit(b, r)) && !rects.Any(b => Hit(b, r));

            // search nodes: hall cells (existing, or new ones of this search) with their parent
            var nodes = new List<(int x, int y, int parent, int dx, int dy, int depth, bool isNew, (int, int)? entry)>();
            var seen = new HashSet<(int, int)>();
            if (old is { } oc && !_hallAt.ContainsKey((oc.x - oldA.dx, oc.y - oldA.dy)))
            {
                // hung off a CB room: its cell becomes the hallway the doorway opens onto
                var root = HallRects(oc.x, oc.y, false, new[] { (-oldA.dx, -oldA.dy) });
                if (!root.All(r => !boxes.Any(b => Hit(b, r)))) return false;
                nodes.Add((oc.x, oc.y, -1, 0, 0, 0, true, (-oldA.dx, -oldA.dy)));
                seen.Add((oc.x, oc.y));
            }
            foreach (var c in _hallAt.Where(h => h.Value.Zone == zone).Select(h => h.Key).OrderBy(_ => rng.Next()).OrderBy(c => HasWings && Winged(spec) && !InWing(spec, c.Item1, c.Item2) ? 1 : 0))
            {
                nodes.Add((c.Item1, c.Item2, -1, 0, 0, 0, false, null));
                seen.Add(c);
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                // the new hall cells on the way here
                var path = new List<int>();
                for (int j = i; j >= 0; j = nodes[j].parent) if (nodes[j].isNew) path.Add(j);
                var pathRects = new List<(Vector2, Vector2)>();
                foreach (int j in path)
                {
                    var arms = new List<(int, int)>();
                    if (nodes[j].entry is { } en) arms.Add(en);
                    if (nodes[j].parent >= 0) arms.Add((-nodes[j].dx, -nodes[j].dy));
                    pathRects.AddRange(HallRects(nodes[j].x, nodes[j].y, false, arms));
                }
                bool hub = !n.isNew && _hallAt[(n.x, n.y)].Hub;
                foreach (var d in Dirs4.OrderBy(_ => rng.Next()))
                {
                    int tx = n.x + d.Item1, ty = n.y + d.Item2;
                    if (!n.isNew)
                    {
                        var h = _hallAt[(n.x, n.y)];
                        if (h.Links.Contains(d) || h.Entry == d) continue;
                        if (_annexAt.TryGetValue((tx, ty), out var am) && (am.dx, am.dy) == d && old != (tx, ty)) continue;
                    }
                    else if (n.entry == d || (n.parent >= 0 && d == (-n.dx, -n.dy))) continue;
                    if (seen.Contains((tx, ty))) continue;
                    var arm = HallRects(n.x, n.y, hub, new[] { d })[1];
                    if (!Clear(arm)) continue;
                    // the module, here?
                    if (tx >= 0 && tx <= W + 1 && ty >= 1 && ty <= H - 1)
                    {
                        var cells = ModuleCells(spec, tx, ty, d.Item1, d.Item2);
                        bool ok = cells.All(q => q.Item1 >= -3 && q.Item2 >= -3 && q.Item1 <= W + 4 && q.Item2 <= H + 4 && !Taken(q.Item1, q.Item2) && !NearCheckpoint(q.Item1, q.Item2) && !path.Any(j => (nodes[j].x, nodes[j].y) == q));
                        var fp = AnnexFootprint(tx * 8, ty * 8, d.Item1, d.Item2, spec);
                        if (ok && Clear(fp) && !pathRects.Any(r => Hit(r, fp)) && RealmClear(spec, tx, ty, d.Item1, d.Item2, old))
                        {
                            Apply(spec, old, oldA, nodes, i, d, (tx, ty));
                            return true;
                        }
                    }
                    // or a hallway cell on toward free space
                    if (n.depth >= (maxDepth > 0 ? maxDepth : old == null ? 6 : 3) || tx < 1 || tx > W - 2 || ty < 1 || ty > H - 1 || ZoneAt(tx, ty) != zone) continue;
                    if (Taken(tx, ty) || NearCheckpoint(tx, ty)) continue;
                    var nr = HallRects(tx, ty, false, new[] { (-d.Item1, -d.Item2) });
                    if (!nr.All(Clear)) continue;
                    seen.Add((tx, ty));
                    nodes.Add((tx, ty, i, d.Item1, d.Item2, n.depth + 1, true, null));
                }
            }
            return false;
        }

        void Apply(AnnexSpec spec, (int x, int y)? old, (AnnexSpec spec, int dx, int dy) oldA,
                   List<(int x, int y, int parent, int dx, int dy, int depth, bool isNew, (int, int)? entry)> nodes, int at, (int, int) d, (int x, int y) t)
        {
            RoomInstance? room = null;
            if (old is { } o)
            {
                room = _map.Rooms.Find(r => r.Template.Name == AnnexPrefix + spec.Number && r.GridX == o.x && r.GridY == o.y);
                _annexAt.Remove(o);
                if (In(o.x, o.y)) { _t[o.x, o.y] = 0; _map.Names[o.x, o.y] = ""; }
            }
            EnsureHallTemplate();
            // the new hallway cells, root first
            var chain = new List<int>();
            for (int j = at; j >= 0; j = nodes[j].parent) if (nodes[j].isNew) chain.Insert(0, j);
            foreach (int j in chain)
            {
                var n = nodes[j];
                var hc = new HallCell { Zone = spec.Zone, Entry = n.entry };
                _hallAt[(n.x, n.y)] = hc;
                if (n.parent >= 0)
                {
                    hc.Links.Add((-n.dx, -n.dy));
                    var p = nodes[n.parent];
                    _hallAt[(p.x, p.y)].Links.Add((n.dx, n.dy));
                }
                _t[n.x, n.y] = 1;
                _map.Names[n.x, n.y] = HallName;
                CreateRoom(spec.Zone + 1, Room1, n.x * 8, 0, n.y * 8, HallName);
                HallCells++;
            }
            if (In(t.x, t.y)) { _t[t.x, t.y] = 1; _map.Names[t.x, t.y] = AnnexPrefix + spec.Number; }
            if (DupLog && _annexAt.Any(kv => kv.Value.spec.Number == spec.Number && kv.Key != t)) Godot.GD.Print($"annexdup: {spec.Number} again at {t} [MapGenerator.cs:{new System.Diagnostics.StackTrace(true).GetFrame(0)?.GetFileLineNumber()}]");
            _annexAt[t] = (spec, d.Item1, d.Item2);
            EnsureAnnexTemplate(spec);
            // one room per SCP (user 2026-12-14 found SCP-034 twice): when the cell lookup misses, the room is still the
            // one already placed under that name, moved rather than doubled
            room ??= _map.Rooms.Find(r => r.Template.Name == AnnexPrefix + spec.Number && r.Y == 0);
            if (room != null) { room.X = room.FillX = t.x * 8; room.Z = room.FillZ = t.y * 8; CalculateRoomExtents(room); Relocated++; }
            else { CreateRoom(spec.Zone + 1, Room1, t.x * 8, 0, t.y * 8, AnnexPrefix + spec.Number); Rescued++; }
        }

        // modules running into a CB room
        foreach (var (c, a) in _annexAt.OrderBy(k => k.Key.Item2).ThenBy(k => k.Key.Item1).ToList())
            if (boxes.Any(b => Hit(b, Fp(c, a)))) TryPlace(a.spec, c);
        // modules with no room
        foreach (var num in AnnexUnplaced.ToList())
            if (AnnexSpecs.Find(x => x.Number == num) is { } sp && TryPlace(sp, null)) AnnexUnplaced.Remove(num);

        // the full scan (MapGenerator.Overlaps.cs): any module still in an overlap - with another module, a
        // hallway, a CB room, or through its below-ground set - is moved along new hallway cells; when the short
        // search finds nothing, a longer hallway (up to 6 cells) is tried
        for (int pass = 0; pass < 4; pass++)
        {
            var todo = MapOverlaps().Where(o => o.Module != null).Select(o => o.Module!.Value).Distinct().ToList();
            if (todo.Count == 0) break;
            bool any = false;
            foreach (var c in todo)
            {
                if (!_annexAt.TryGetValue(c, out var a)) continue;
                if (!MapOverlaps().Any(o => o.Module == c)) continue;   // an earlier move cleared it
                if (TryPlace(a.spec, c) || TryPlace(a.spec, c, 6)) { OverlapsFixed++; any = true; }
            }
            if (!any) break;
        }
        DedupeAnnex();
    }

    /// <summary>Duplicates removed from this map (tests).</summary>
    public int AnnexDuplicatesRemoved;

    /// <summary>One of each SCP (user 2026-12-16: "a catch during map generation that stops more than one scp of the
    /// same designation from spawning"). Whatever path put a number in two cells, the cell its room stands in (or else
    /// the first in grid order) keeps it; the others are emptied - no module, no room, no hallway door to it.</summary>
    void DedupeAnnex()
    {
        foreach (var g in _annexAt.GroupBy(kv => kv.Value.spec.Number).Where(g => g.Count() > 1).ToList())
        {
            string name = AnnexPrefix + g.Key;
            var cells = g.Select(kv => kv.Key).OrderBy(c => c.Item2).ThenBy(c => c.Item1).ToList();
            var keep = cells.FirstOrDefault(c => _map.Rooms.Any(r => r.Template.Name == name && r.Y == 0 && RoundInt(r.X / 8f) == c.Item1 && RoundInt(r.Z / 8f) == c.Item2), cells[0]);
            foreach (var c in cells)
            {
                if (c == keep) continue;
                _annexAt.Remove(c);
                _map.Rooms.RemoveAll(r => r.Template.Name == name && r.Y == 0 && RoundInt(r.X / 8f) == c.Item1 && RoundInt(r.Z / 8f) == c.Item2);
                if (c.Item1 >= 0 && c.Item2 >= 0 && c.Item1 < _t.GetLength(0) && c.Item2 < _t.GetLength(1)) { _t[c.Item1, c.Item2] = 0; if (_map.Names[c.Item1, c.Item2] == name) _map.Names[c.Item1, c.Item2] = ""; }
                AnnexDuplicatesRemoved++;
                Godot.GD.Print($"mapgen: SCP-{g.Key} was placed twice; the copy at ({c.Item1},{c.Item2}) was removed (kept ({keep.Item1},{keep.Item2}))");
            }
        }
    }

    /// <summary>How many branch points one module may add to its zone before it gives up.</summary>
    const int MaxBranchPoints = 4;

    /// <summary>
    /// A new branch point for annex modules in a zone that has run out of spare corridor (the EZ's
    /// named rooms take nearly all its straight corridors): a dead end of the zone is pushed one
    /// cell further out into empty space, and the cell it left becomes an uncounted straight
    /// corridor (an annex stub cell) that modules can branch off. CB's dead end keeps its slot; its
    /// room just stands a cell further on. False when no dead end has room to move.
    /// </summary>
    bool AddBranchPoint(int zone, HashSet<(int, int)> used, (int x, int y) start, Random rng, int region = -1)
    {
        var dirs = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
        bool Clear(int x, int y) => x >= 1 && y >= 1 && x <= W - 2 && y <= H - 1 && _t[x, y] == 0 && !used.Contains((x, y));
        var cands = new List<(int x, int y, int dx, int dy)>();
        for (int y = 1; y <= H - 1; y++)
            for (int x = 1; x <= W - 2; x++)
            {
                if (_t[x, y] != 1 || (x, y) == start || used.Contains((x, y)) || _annexAt.ContainsKey((x, y)) || ZoneAt(x, y) != zone || (region >= 0 && RegionAt(x, y) != region)) continue;
                if (_fixedName.ContainsKey((x, y)) || _hallAt.ContainsKey((x, y))) continue;
                // its one neighbour, and the way out away from it
                int n = 0, mx = 0, my = 0;
                foreach (var (ox, oy) in dirs) if (x + ox >= 0 && y + oy >= 0 && On(x, y, ox, oy)) { n++; mx = x + ox; my = y + oy; }
                if (n != 1 || _t[mx, my] == 255) continue;
                int ax0 = x - mx, ay0 = y - my;
                // straight on first (the left cell becomes a straight corridor), else a turn (a corner)
                foreach (var (dx, dy) in new[] { (ax0, ay0), (-ay0, ax0), (ay0, -ax0) })
                {
                int nx = x + dx, ny = y + dy;
                if (!Clear(nx, ny) || ZoneAt(nx, ny) != zone) continue;
                // the moved dead end touches only the new corridor cell; the corridor cell's sides are empty
                bool ok = true;
                foreach (var (ox, oy) in dirs)
                {
                    var q = (nx + ox, ny + oy);
                    if (q == (x, y)) continue;
                    if (q.Item1 >= 0 && q.Item2 >= 0 && q.Item1 <= W + 1 && q.Item2 <= H + 1 && (_t[q.Item1, q.Item2] != 0 || used.Contains(q))) { ok = false; break; }
                }
                // the corridor cell keeps a free side for a module to hang off
                int freeSides = 0;
                foreach (var (ox, oy) in dirs) if ((x + ox, y + oy) != (mx, my) && (x + ox, y + oy) != (nx, ny) && Clear(x + ox, y + oy)) freeSides++;
                if (freeSides == 0) ok = false;
                // checkpoints and the start room reach past their cells
                for (int ax = nx - 1; ax <= nx + 1 && ok; ax++)
                    for (int ay = ny - 1; ay <= ny + 1; ay++)
                        if (ax >= 0 && ay >= 0 && ax <= W + 1 && ay <= H + 1 && (_t[ax, ay] == 255 || (ax, ay) == start)) { ok = false; break; }
                if (ok) cands.Add((x, y, dx, dy));
                }
            }
        if (cands.Count == 0) return false;
        var c = cands[rng.Next(cands.Count)];
        _t[c.x, c.y] = 2;
        _stubZone[(c.x, c.y)] = zone + 1;
        _t[c.x + c.dx, c.y + c.dy] = 1;
        BranchPoints++;
        return true;
    }

    /// <summary>Branch points added on this map (reported by --annex-mapcheck).</summary>
    public int BranchPoints;

    /// <summary>CB's "force more ROOM1s" step for one cell: an empty cell in the zone beside a
    /// straight corridor (-> ROOM3) or a ROOM3 (-> ROOM4) becomes a dead end.</summary>
    void AddDeadEnd(int zone, int[] r1, int[] r2, int[] r3, int[] r4, HashSet<(int, int)> used, Random rng)
    {
        var cands = DeadEndSpots(zone, r2, r3, used);
        if (cands.Count == 0) return;
        var c = cands[rng.Next(cands.Count)];
        if (_t[c.mx, c.my] == 2) { r2[zone]--; r3[zone]++; } else { r3[zone]--; r4[zone]++; }
        _t[c.mx, c.my]++;
        _t[c.x, c.y] = 1;
        r1[zone]++;
        used.Add((c.x, c.y));
    }

    bool CanAddDeadEnd(int zone, int[] r2, int[] r3, HashSet<(int, int)> used) => DeadEndSpots(zone, r2, r3, used).Count > 0;

    /// <summary>The rooms CB names per zone (0 LCZ, 1 HCZ, 2 EZ), by shape: an annex may only use
    /// cells beyond these (LCZ start + roompj 914 1archive 205; 2closets + 9; lockroom 1162; 3storage.
    /// HCZ 079 106 008 035 coffin; 2nuke + 5; 2cpit; 513 966. EZ exit1 gateaentrance 1lifts;
    /// 2poffices + 9; 2ccont lockroom2; 3servers 3servers2 3offices).</summary>
    /// <summary>Enough ROOM3s left for CB's named ones (their slot clashes are resolved in Generate).</summary>
    static bool R3Ok(int zone, int r3) => r3 >= NeedR3[zone];

    static readonly int[] NeedR1 = { 5, 5, 3 }, NeedR2 = { 10, 6, 10 }, NeedR2C = { 2, 1, 2 }, NeedR3 = { 1, 2, 3 };

    List<(int x, int y, int mx, int my)> DeadEndSpots(int zone, int[] r2, int[] r3, HashSet<(int, int)> used)
    {
        var cands = new List<(int x, int y, int mx, int my)>();
        for (int y = 2; y <= H - 2; y++)
        {
            for (int x = 2; x <= W - 2; x++)
            {
                if (_t[x, y] != 0 || used.Contains((x, y)) || ZoneAt(x, y) != zone) continue;
                int n = 0, mx = 0, my = 0; bool nearUsed = false;
                foreach (var (ox, oy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    if (used.Contains((x + ox, y + oy))) nearUsed = true;
                    if (_t[x + ox, y + oy] != 0) { n++; mx = x + ox; my = y + oy; }
                }
                if (n != 1 || nearUsed || _stubZone.ContainsKey((mx, my)) || ZoneAt(mx, my) != zone) continue;
                int tm = _t[mx, my];
                bool straight = tm == 2 && (Nb(mx, my, 1, 0) + Nb(mx, my, -1, 0) == 2 || Nb(mx, my, 0, 1) + Nb(mx, my, 0, -1) == 2);
                if ((straight && r2[zone] > NeedR2[zone] && R3Ok(zone, r3[zone] + 1)) || (tm == 3 && r3[zone] > NeedR3[zone] && R3Ok(zone, r3[zone] - 1))) cands.Add((x, y, mx, my));
            }
        }
        return cands;
    }

    /// <summary>Annex SCPs with no room for them on this map (none expected; reported by the test).</summary>
    public readonly List<string> AnnexUnplaced = new();

    /// <summary>Overlap by more than eps Blitz units on every axis (eps 0.06 = 12 cm, under a wall's thickness: rooms that only touch, as a
    /// module's frame does the room it hangs off, are not counted).</summary>
    static bool Overlaps(RoomInstance a, RoomInstance b, float eps)
    {
        if (a.MaxX <= b.MinX + eps || a.MaxY <= b.MinY + eps || a.MaxZ <= b.MinZ + eps) return false;
        if (a.MinX >= b.MaxX - eps || a.MinY >= b.MaxY - eps || a.MinZ >= b.MaxZ - eps) return false;
        return true;
    }

    static bool Overlaps(RoomInstance a, RoomInstance b)
    {
        if (a.MaxX <= b.MinX || a.MaxY <= b.MinY || a.MaxZ <= b.MinZ) return false;
        if (a.MinX >= b.MaxX || a.MinY >= b.MaxY || a.MinZ >= b.MaxZ) return false;
        return true;
    }

    static bool IsCheckpointOrStart(RoomInstance r) => r.Template.Name is "checkpoint1" or "checkpoint2" or Checkpoints.Shz or Checkpoints.Lqz or "start";
    /// <summary>Rooms the overlap passes never swap: checkpoints and the start, and (layout 3) the gates, which belong on
    /// the map's edge (a swap carried two inward on 40 maps in 100, 2026-12-18).</summary>
    bool Pinned(RoomInstance r) => IsCheckpointOrStart(r) || r.Region >= 0 && r.Region < _regions.Count && _regions[r.Region].IsSub || SubLevelSpecs.Is(r.Template.Name)   // (layout 23: nothing changes floors by a swap)
        // layout 12: the living quarters keep their own rooms (and get no offices by a swap), Super Heavy its own halls
        || (LayoutVersion >= 12 && r.Region >= 0 && r.Region < _regions.Count && (_regions[r.Region].Kind == KindLqz || _regions[r.Region].Kind == KindShz && HallRoomSpecs.Is(r.Template.Name))) || (MultiZone && HasKinds && r.Extra.ContainsKey("gate"))
        // layout 5: the SHZ storerooms stay in their SHZ, and SCP-106's chamber and its office stay side by side
        || (LayoutVersion >= 5 && (StorageRoomSpecs.IsShz(r.Template.Name) || r.Template.Name == StorageRoomSpecs.Office106 || StorageRoomSpecs.IsTramControl(r.Template.Name) || (Office106Placed && r.Template.Name == "room106")));

    /// <summary>CB's PreventRoomOverlap over every room (load time 2026-12-19: each room's tests scanned all ~1,500 rooms,
    /// 0.2-0.45 s a generation attempt). Same passes, same order, same results: the "does anything overlap" scans ask a
    /// grid of the rooms' boxes instead of the whole list.</summary>
    void PreventAllRoomOverlaps()
    {
        _ovGrid = new Dictionary<(int, int), List<RoomInstance>>();
        foreach (var r in _map.Rooms) GridAdd(r);
        try { foreach (var r in _map.Rooms) PreventRoomOverlap(r); }
        finally { _ovGrid = null; }
    }

    Dictionary<(int, int), List<RoomInstance>>? _ovGrid;
    const float OvCell = 8f;

    IEnumerable<(int, int)> GridCells(RoomInstance r)
    {
        for (int x = (int)MathF.Floor(r.MinX / OvCell); x <= (int)MathF.Floor(r.MaxX / OvCell); x++)
            for (int z = (int)MathF.Floor(r.MinZ / OvCell); z <= (int)MathF.Floor(r.MaxZ / OvCell); z++)
                yield return (x, z);
    }
    void GridAdd(RoomInstance r)
    {
        if (_ovGrid == null || r.Template.DisableOverlapCheck) return;
        foreach (var c in GridCells(r)) { if (!_ovGrid.TryGetValue(c, out var l)) _ovGrid[c] = l = new List<RoomInstance>(2); l.Add(r); }
    }
    void GridRemove(RoomInstance r)
    {
        if (_ovGrid == null || r.Template.DisableOverlapCheck) return;
        foreach (var c in GridCells(r)) if (_ovGrid.TryGetValue(c, out var l)) l.Remove(r);
    }
    /// <summary>Does r overlap any room in the grid (rooms taken out of it are not asked)?</summary>
    bool GridOverlaps(RoomInstance r)
    {
        foreach (var c in GridCells(r))
            if (_ovGrid!.TryGetValue(c, out var l))
                foreach (var o in l) if (o != r && Overlaps(r, o)) return true;
        return false;
    }

    void PreventRoomOverlap(RoomInstance r)
    {
        if (r.Template.DisableOverlapCheck || Pinned(r) || IsAnnex(r.Template)) return; // annex cells were chosen clear
        var rooms = _map.Rooms;
        bool grid = _ovGrid != null;
        if (grid) GridRemove(r);   // r moves below; it goes back in at the end, wherever it ends up
        try
        {
            // any other room overlapping r (r itself is out of the grid)
            bool Hit(RoomInstance a)
            {
                if (grid) return GridOverlaps(a);
                foreach (var r2 in rooms) if (r2 != a && !r2.Template.DisableOverlapCheck && Overlaps(a, r2)) return true;
                return false;
            }

            if (!Hit(r)) return;

            bool intersecting = false;
            if (r.Template.Shape == RoomShape.Room2)
            {
                r.Angle += 180;
                CalculateRoomExtents(r);
                if (Hit(r))
                {
                    intersecting = true;
                    r.Angle -= 180;
                    CalculateRoomExtents(r);
                }
            }
            else intersecting = true;
            if (!intersecting) return;

            foreach (var r2 in rooms)
            {
                // never an annex module or hallway (they're Room1-shaped too): swapping one put a CB dead end on a
                // hallway's cell and the hallway somewhere else (found by the full scan, 2026-12-11)
                if (r2 == r || r2.Template.DisableOverlapCheck || IsAnnex(r2.Template)) continue;
                if (r.Template.Shape != r2.Template.Shape || r.Zone != r2.Zone || Pinned(r2)) continue;

                int x = RoundInt(r.X / 8f), y = RoundInt(r.Z / 8f);
                int rot = RoundInt(r.Angle);
                int x2 = RoundInt(r2.X / 8f), y2 = RoundInt(r2.Z / 8f);
                int rot2 = RoundInt(r2.Angle);

                if (grid) GridRemove(r2);
                r.X = x2 * 8f; r.Z = y2 * 8f; r.Angle = rot2; CalculateRoomExtents(r);
                r2.X = x * 8f; r2.Z = y * 8f; r2.Angle = rot; CalculateRoomExtents(r2);

                // r or r2 overlapping any room (each other included)
                bool clash;
                if (grid) clash = Overlaps(r, r2) || GridOverlaps(r) || GridOverlaps(r2);
                else
                {
                    clash = false;
                    foreach (var r3 in rooms)
                    {
                        if (r3.Template.DisableOverlapCheck) continue;
                        if (r3 != r && Overlaps(r, r3)) { clash = true; break; }
                        if (r3 != r2 && Overlaps(r2, r3)) { clash = true; break; }
                    }
                }

                if (clash)
                {
                    r.X = x * 8f; r.Z = y * 8f; r.Angle = rot; CalculateRoomExtents(r);
                    r2.X = x2 * 8f; r2.Z = y2 * 8f; r2.Angle = rot2; CalculateRoomExtents(r2);
                }
                if (grid) GridAdd(r2);
            }
        }
        finally { if (grid) GridAdd(r); }
    }
}
