using System;
using System.Collections.Generic;
using System.Numerics;
using ScpcbD.Formats;

namespace ScpcbD.Sim.Map;

/// <summary>A placed room (CB's Rooms type, layout part only). Blitz world units.</summary>
public sealed class RoomInstance
{
    public int Index;
    public RoomTemplate Template = null!;
    public int Zone;
    public float X, Y, Z;
    public float Angle;
    // CalculateRoomExtents results (world space, Blitz units)
    public float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
    public RoomInstance?[] Adjacent = new RoomInstance?[4];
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
public sealed class MapGenerator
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
        return it;
    }
    public bool IntroEnabled = true;

    FacilityLayout _map = null!;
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
    int M1(int x, int y) => Math.Min(_t[x, y], 1);

    float GetZone(int y) => MathF.Min(MathF.Floor((float)(W - y) / W * ZoneAmount), ZoneAmount - 1); // CB uses MapWidth here

    public FacilityLayout Generate(string seed, int mapSize = 18)
    {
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

        mapRoom[Room3, r3[0] + Fl(0.3f * r3[1])] = "room513";
        mapRoom[Room3, r3[0] + Fl(0.6f * r3[1])] = "room966";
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
        Set("room2poffices2", Room2, minP + Fl(0.8f * r2[2]), minP, maxP);
        Set("room2offices2", Room2, minP + Fl(0.9f * r2[2]), minP, maxP);

        mapRoom[Room2C, r2c[0] + r2c[1]] = "room2ccont";
        mapRoom[Room2C, r2c[0] + r2c[1] + 1] = "lockroom2";

        mapRoom[Room3, r3[0] + r3[1] + Fl(0.3f * r3[2])] = "room3servers";
        mapRoom[Room3, r3[0] + r3[1] + Fl(0.7f * r3[2])] = "room3servers2";
        mapRoom[Room3, r3[0] + r3[1] + Fl(0.5f * r3[2])] = "room3offices";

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
            int zone = y < H / 3 + 1 ? 3 : (y < H * (2.0f / 3.0f) ? 2 : 1);
            for (x = 1; x <= W - 2; x++)
            {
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
                            r = CreateRoom(zone, Room1, x * 8, 0, y * 8, Pick(Room1, x, y));
                            if (r != null)
                            {
                                if (_t[x, y + 1] != 0) r.Angle = 180;
                                else if (_t[x - 1, y] != 0) r.Angle = 270;
                                else if (_t[x + 1, y] != 0) r.Angle = 90;
                                else r.Angle = 0;
                            }
                            mapRoomId[Room1]++;
                            break;
                        case 2:
                            if (_t[x - 1, y] > 0 && _t[x + 1, y] > 0)
                            {
                                r = CreateRoom(zone, Room2, x * 8, 0, y * 8, Pick(Room2, x, y));
                                int a = Rng.Rand(2) == 1 ? 90 : 270;
                                if (r != null) r.Angle = a;
                                mapRoomId[Room2]++;
                            }
                            else if (_t[x, y - 1] > 0 && _t[x, y + 1] > 0)
                            {
                                r = CreateRoom(zone, Room2, x * 8, 0, y * 8, Pick(Room2, x, y));
                                int a = Rng.Rand(2) == 1 ? 180 : 0;
                                if (r != null) r.Angle = a;
                                mapRoomId[Room2]++;
                            }
                            else
                            {
                                string name = Pick(Room2C, x, y);
                                r = CreateRoom(zone, Room2C, x * 8, 0, y * 8, name);
                                if (r != null)
                                {
                                    if (_t[x - 1, y] > 0 && _t[x, y + 1] > 0) r.Angle = 180;
                                    else if (_t[x + 1, y] > 0 && _t[x, y + 1] > 0) r.Angle = 90;
                                    else if (_t[x - 1, y] > 0 && _t[x, y - 1] > 0) r.Angle = 270;
                                }
                                mapRoomId[Room2C]++;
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

        CreateRoom(0, Room1, (W - 1) * 8, 500, 8, "gatea");
        CreateRoom(0, Room1, (W - 1) * 8, 0, (H - 1) * 8, "pocketdimension");
        if (IntroEnabled) CreateRoom(0, Room1, 8, 0, (H - 1) * 8, "173");
        CreateRoom(0, Room1, 8, 800, 0, "dimension1499");

        foreach (var r in _map.Rooms) PreventRoomOverlap(r);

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
                    if (east && x + 1 < W + 1 && _t[x + 1, y] > 0)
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
                    if (south && y + 1 < H + 1 && _t[x, y + 1] > 0)
                    {
                        int open = Math.Max(Rng.Rand(-3, 1), 0);
                        r.AdjDoor[3] = CreateDoor(r.Zone, x * spacing, 0, y * spacing + spacing / 2f, 0, r, open != 0, big);
                    }
                    break;
                }
            }
        }

        ResolveRoomLocal();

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
        }
        return _map;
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

    /// <summary>True while FillRoom runs: entities it creates are relative to the room.</summary>
    internal bool InFillRoom;

    // ---------------- overlap handling ----------------

    void CalculateRoomExtents(RoomInstance r)
    {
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

    static bool Overlaps(RoomInstance a, RoomInstance b)
    {
        if (a.MaxX <= b.MinX || a.MaxY <= b.MinY || a.MaxZ <= b.MinZ) return false;
        if (a.MinX >= b.MaxX || a.MinY >= b.MaxY || a.MinZ >= b.MaxZ) return false;
        return true;
    }

    static bool IsCheckpointOrStart(RoomInstance r) => r.Template.Name is "checkpoint1" or "checkpoint2" or "start";

    void PreventRoomOverlap(RoomInstance r)
    {
        if (r.Template.DisableOverlapCheck || IsCheckpointOrStart(r)) return;
        var rooms = _map.Rooms;

        bool intersecting = false;
        foreach (var r2 in rooms)
            if (r2 != r && !r2.Template.DisableOverlapCheck && Overlaps(r, r2)) { intersecting = true; break; }
        if (!intersecting) return;

        intersecting = false;
        if (r.Template.Shape == RoomShape.Room2)
        {
            r.Angle += 180;
            CalculateRoomExtents(r);
            foreach (var r2 in rooms)
            {
                if (r2 != r && !r2.Template.DisableOverlapCheck && Overlaps(r, r2))
                {
                    intersecting = true;
                    r.Angle -= 180;
                    CalculateRoomExtents(r);
                    break;
                }
            }
        }
        else intersecting = true;
        if (!intersecting) return;

        intersecting = true;
        foreach (var r2 in rooms)
        {
            if (r2 == r || r2.Template.DisableOverlapCheck) continue;
            if (r.Template.Shape != r2.Template.Shape || r.Zone != r2.Zone || IsCheckpointOrStart(r2)) continue;

            int x = RoundInt(r.X / 8f), y = RoundInt(r.Z / 8f);
            int rot = RoundInt(r.Angle);
            int x2 = RoundInt(r2.X / 8f), y2 = RoundInt(r2.Z / 8f);
            int rot2 = RoundInt(r2.Angle);

            intersecting = false;
            r.X = x2 * 8f; r.Z = y2 * 8f; r.Angle = rot2; CalculateRoomExtents(r);
            r2.X = x * 8f; r2.Z = y * 8f; r2.Angle = rot; CalculateRoomExtents(r2);

            foreach (var r3 in rooms)
            {
                if (r3.Template.DisableOverlapCheck) continue;
                if (r3 != r && Overlaps(r, r3)) { intersecting = true; break; }
                if (r3 != r2 && Overlaps(r2, r3)) { intersecting = true; break; }
            }

            if (intersecting)
            {
                r.X = x * 8f; r.Z = y * 8f; r.Angle = rot; CalculateRoomExtents(r);
                r2.X = x2 * 8f; r2.Z = y2 * 8f; r2.Angle = rot2; CalculateRoomExtents(r2);
                intersecting = false;
            }
        }
    }
}
