using System;
using System.Collections.Generic;
using System.Numerics;
using ScpcbD.Formats;
using ScpcbD.Sim.Items;

namespace ScpcbD.Sim.Map;

/// <summary>
/// Port of FillRoom (MapSystem.bb) for map generation: the doors (with their locks, timers,
/// codes, links and button placement), the items, and every random draw in CB's order, so a
/// seed reproduces the original layout and contents. Purely visual setup (meshes, sprites,
/// emitters, security cameras, levers) is left to the presentation layer and events; decal
/// calls are kept only for the random numbers their arguments draw.
///
/// Positions are written exactly as in the Blitz source (r\x + offset * RoomScale, ...); the
/// generator moves them with the room when it is later turned or relocated.
/// </summary>
public sealed class RoomFiller
{
    const float RS = RMesh.RoomScale;

    readonly MapGenerator g;
    RoomInstance r = null!;

    /// <summary>CB's AccessCode (4 digits). CB draws it from the seeded RNG after the loading
    /// screen has drawn a timing-dependent number of values, so it cannot match exactly; it is
    /// derived from the seed here.</summary>
    public int AccessCode;
    /// <summary>The maintenance tunnel door's code, worked out from Maynard's (written on SCP-372's document).</summary>
    public static int TunnelCode(int accessCode) { int t = accessCode * 3 % 10000; return t < 1000 ? t + 1000 : t; }

    /// <summary>Red channel of a forest heightmap image (CB path) for PlaceForest, or null.</summary>
    public Func<string, (int width, int height, Func<int, int, int> red)?>? LoadHeightmap;

    bool _room2gwBrokenDoor;
    float _room2gwX, _room2gwZ;

    public RoomFiller(MapGenerator gen, string seed)
    {
        g = gen;
        var rng = new BlitzRandom(BlitzRandom.SeedFromString(seed));
        for (int i = 0; i < 4; i++) AccessCode += rng.Rand(1, 9) * (int)MathF.Pow(10, i);
    }

    // ---------------------------------------------------------------- Blitz-like helpers

    int Rand(int a, int b = 1) => g.Rng.Rand(a, b);
    float Rnd(float a, float b = 0f) => g.Rng.Rnd(a, b);

    DoorInstance Door(int lvl, float x, float y, float z, float angle, bool open = false, int big = 0, int key = 0, string code = "", bool coll = false)
        => g.CreateDoor(lvl, x, y, z, angle, r, open, big, key, code, coll);

    ItemInstance Item(string name, string temp, float x, float y, float z, bool parented = true, int cr = 0, int cg = 0, int cb = 0)
        => g.CreateItem(name, temp, x, y, z, r, parented, cr, cg, cb);

    /// <summary>CreateDecal: only the argument draws matter here (evaluated left to right).</summary>
    /// <returns>Its index in r.Decals, for DecalSize (de\Size = ... : ScaleSprite).</returns>
    int Decal(float type, float x, float y, float z, float pitch, float yaw, float roll, bool multiply = false)
    {
        r.Decals.Add(((int)type, new Vector3(x, y, z), pitch, yaw, roll, 1f, multiply));
        return r.Decals.Count - 1;
    }

    void DecalSize(int i, float size) { var d = r.Decals[i]; r.Decals[i] = d with { size = size }; }

    /// <summary>PositionEntity(button, x, y, z, True).</summary>
    static void BtnPos(DoorInstance d, int i, float x, float y, float z) => d.ButtonPos[i] = new Vector3(x, y, z);

    /// <summary>PositionEntity(button, x, y, z) without the global flag: in the door frame's
    /// space, which is scaled by RoomScale and turned by the door angle.</summary>
    static void BtnPosLocal(DoorInstance d, int i, float x, float y, float z) =>
        d.ButtonPos[i] = new Vector3(d.X, d.Y, d.Z) + MapGenerator.RotY(new Vector3(x, y, z) * RS, d.Angle);

    /// <summary>RotateEntity(button, 0, yaw, 0[, global]).</summary>
    static void BtnRotate(DoorInstance d, int i, float yaw, bool global) => d.ButtonYaw[i] = global ? yaw : d.Angle + yaw;

    static void BtnTurn(DoorInstance d, int i, float yaw) => d.ButtonYaw[i] += yaw;

    /// <summary>MoveEntity(button, dx, dy, dz): along the button's own axes, in its parent's
    /// (RoomScale) units.</summary>
    static void BtnMove(DoorInstance d, int i, float dx, float dy, float dz) =>
        d.ButtonPos[i] += MapGenerator.RotY(new Vector3(dx, dy, dz) * RS, d.ButtonYaw[i]);

    static void NoButton(DoorInstance d, int i) => d.HasButton[i] = false;

    /// <summary>r\Objects[i] = pivot at a world position (fill-time frame).</summary>
    void Obj(int i, float x, float y, float z) => r.Objects[i] = new Vector3(x, y, z);

    // ---------------------------------------------------------------- FillRoom

    /// <summary>The new storage rooms (StorageRoomSpecs): 1-3 weighted items on distinct shelf spots, and
    /// waypoints down the aisle (no .rmesh to carry any). Room-local metres to Blitz: halved, z flipped.</summary>
    void FillStorage(float x, float y, float z)
    {
        string name = StorageRoomSpecs.As(r.Template.Name);
        if (name == Checkpoints.Lqz)   // through one of its arches
        {
            for (int k = -1; k <= 1; k++) r.Waypoints.Add(new Vector3(x + Checkpoints.ArchX / 2, y + 66 * RS, z + k * 2.6f));
            return;
        }
        if (StorageRoomSpecs.IsArmory(name))
        {
            // the Level 4 door in the partition wall (its middle, at the room's z centre), angle 90: in a wall along z
            float wx = (StorageRoomSpecs.ArmoryWallX + StorageRoomSpecs.ArmoryWallT / 2) / 2;
            Door(r.Zone, x + wx, y, z, 90, false, 0, StorageRoomSpecs.ArmoryKey);
            foreach (var (iname, temp, at) in StorageRoomSpecs.ArmoryStock(name))
            {
                var it = Item(iname, temp, x + at.X / 2, y + at.Y / 2, z - at.Z / 2);
                // stored unloaded, the magazines full: spawned at 0 rounds, a magazine had nothing to load and the
                // guns could never be used (user 2026-12-14: "the p90's in the armory cannot be loaded")
                if (temp == ScpcbD.World.Guns.Mag) it.State = ScpcbD.World.Guns.P90Mag;
            }
            for (int k = -1; k <= 1; k++) r.Waypoints.Add(new Vector3(x - 0.75f / 2, y + 66 * RS, z + k * 2.6f));
            return;
        }
        // the office in front of SCP-106's chamber: its Level 4 card always on the desk (user 2026-12-19)
        if (name == StorageRoomSpecs.Office106)
            foreach (var (iname, temp, at) in StorageRoomSpecs.Office106Stock()) Item(iname, temp, x + at.X / 2, y + at.Y / 2, z - at.Z / 2);
        var spots = new List<Vector3>(StorageRoomSpecs.Spots(name));
        var loot = StorageRoomSpecs.Loot(name);
        int total = 0; foreach (var l in loot) total += l.w;
        int n = Rand(StorageRoomSpecs.MinItems, StorageRoomSpecs.MaxItems);
        for (int i = 0; i < n && spots.Count > 0 && total > 0; i++)
        {
            var s = spots[Rand(0, spots.Count - 1)]; spots.Remove(s);
            int pick = Rand(1, total), acc = 0;
            foreach (var (iname, temp, w) in loot)
            {
                acc += w;
                if (pick > acc) continue;
                Item(iname, temp, x + s.X / 2, y + s.Y / 2, z - s.Z / 2);
                break;
            }
        }
        for (int k = -1; k <= 1; k++) r.Waypoints.Add(new Vector3(x, y + 66 * RS, z + k * 2.6f));
    }

    /// <summary>An alternate hall, junction or living quarters room (HallRoomSpecs): its walking points, and up to two things of
    /// what its zone's storage rooms hold.</summary>
    void FillHallRoom(float x, float y, float z)
    {
        foreach (var p in HallRoomSpecs.Points(r.Template.Name)) r.Waypoints.Add(new Vector3(x + p.X / 2, y + 66 * RS, z - p.Y / 2));
        if (HallRoomSpecs.IsEvent(r.Template.Name)) return;   // (what lies in an event room is its own)
        if (HallRoomSpecs.IsCorner(r.Template.Name)) { FillCorner(x, y, z); return; }
        // the dice its own few things took before 2026-12-27 are still thrown (a spot, a thing, its turn): what comes after is unchanged
        var (old, sum, max) = HallRoomSpecs.OldItems(r.Template.Name);
        int was = max > 0 ? Rand(0, max) : 0;
        for (int i = 0; i < was && i < old; i++) { Rand(0, old - 1 - i); Rand(1, sum); Rand(360); }
        // the loot: dice of its own, from the map's seed and the cell
        var rng = new BlitzRandom(BlitzRandom.SeedFromString(g.MapSeed) ^ (r.GridX * 7919 + r.GridY * 104729 + 12271)); for (int i = 0; i < 4; i++) rng.Rand(2);
        var spots = new List<Vector3>(HallRoomSpecs.Spots(r.Template.Name)); var loot = HallRoomSpecs.Loot(r.Template.Name, r.Zone);
        int total = 0; foreach (var l in loot) total += l.w;
        int n = rng.Rand(0, HallRoomSpecs.MaxLoot);
        for (int i = 0; i < n && spots.Count > 0; i++)
        {
            var s = spots[rng.Rand(0, spots.Count - 1)]; spots.Remove(s);
            int pick = rng.Rand(1, total), acc = 0;
            foreach (var (iname, temp, w) in loot)
            {
                acc += w;
                if (pick > acc) continue;
                var it = g.Items.Create(iname, temp, x + s.X / 2, y + s.Y / 2, z - s.Z / 2, rng); it.Room = r; it.LocalToRoom = true;
                break;
            }
        }
    }

    /// <summary>A light containment corner's storerooms: a Level 1 door on each, small things on the shelves and, more often than not, a Level 2
    /// card (user 2027-01-01). Dice of its own, as the other halls' loot.</summary>
    void FillCorner(float x, float y, float z)
    {
        var rng = new BlitzRandom(BlitzRandom.SeedFromString(g.MapSeed) ^ (r.GridX * 7919 + r.GridY * 104729 + 25013)); for (int i = 0; i < 4; i++) rng.Rand(2);
        int total = 0; foreach (var l in HallRoomSpecs.CornerLoot) total += l.w;
        foreach (var (door, yaw, where) in HallRoomSpecs.Stores(r.Template.Name))
        {
            Door(r.Zone, x + door.X / 2, y, z - door.Z / 2, yaw, false, 0, HallRoomSpecs.CornerKey);
            var spots = new List<Vector3>(where);
            void Put(string iname, string temp) { var s = spots[rng.Rand(0, spots.Count - 1)]; spots.Remove(s); var it = g.Items.Create(iname, temp, x + s.X / 2, y + s.Y / 2, z - s.Z / 2, rng); it.Room = r; it.LocalToRoom = true; }
            if (rng.Rand(100) <= HallRoomSpecs.CornerKey2) Put("Level 2 Key Card", "key2");
            for (int n = rng.Rand(0, 2); n > 0; n--)
            {
                int pick = rng.Rand(1, total), acc = 0;
                foreach (var (iname, temp, w) in HallRoomSpecs.CornerLoot) { acc += w; if (pick > acc) continue; Put(iname, temp); break; }
            }
        }
    }

    /// <summary>A tram hub's loot (its first cell only: the hall is one room's): 3-5 weighted items on distinct spots,
    /// TramHubSpecs' canonical metres turned to the hub's track side, about the hub's middle (8 units south-east of this
    /// cell). Its floor points come from the waypoint graph's floor sampler, like the SCP rooms'.</summary>
    void FillTramHub(float x, float y, float z)
    {
        var (_, track, _, q) = TramHubSpecs.Parse(r.Template.Name);
        if (q != 0) return;
        float yaw = TramHubSpecs.Yaw(track), c = MathF.Cos(yaw), s = MathF.Sin(yaw);
        float hx = x + 4, hz = z + 4;   // the hub's middle in Blitz units (the next cell east and south share it)
        var spots = new List<Vector3>(TramHubSpecs.LootSpots);
        int total = 0; foreach (var l in TramHubSpecs.Loot) total += l.w;
        int n = Rand(3, 5);
        for (int i = 0; i < n && spots.Count > 0; i++)
        {
            var p = spots[Rand(0, spots.Count - 1)]; spots.Remove(p);
            // canonical hub-local metres -> real (rotated about +y) -> Blitz (halved, z flipped)
            float gx = p.X * c + p.Z * s, gz = -p.X * s + p.Z * c;
            int pick = Rand(1, total), acc = 0;
            foreach (var (iname, temp, w) in TramHubSpecs.Loot)
            {
                acc += w;
                if (pick > acc) continue;
                Item(iname, temp, hx + gx / 2, y + p.Y / 2 + 0.02f, hz - gz / 2);
                break;
            }
        }
    }

    public void Fill(MapGenerator gen, RoomInstance room)
    {
        r = room;
        float x = r.X, y = r.Y, z = r.Z;
        DoorInstance d, d2;
        ItemInstance it;
        if (SubLevelSpecs.Is(r.Template.Name))
        {
            var lift = Door(r.Zone, x + SubLevelSpecs.Cabin.X / 2, y, z - SubLevelSpecs.LobbyZ / 2, 0, r.Template.Name == SubLevelSpecs.Up, 3); lift.AutoClose = false; lift.Locked = true; lift.DisableWaypoint = true; r.RoomDoors[0] = lift;
            if (MapGenerator.LayoutVersion >= 24) Item("Fire Extinguisher", "extinguisher", x + SubLevelSpecs.RackX / 2, y + (SubLevelSpecs.RackY + 0.03f) / 2, z - (SubLevelSpecs.LobbyZ + SubLevelSpecs.Face + 0.13f) / 2);
            foreach (var (wx, wz) in new[] { (0f, 6.2f), (SubLevelSpecs.StairDoorX, SubLevelSpecs.LobbyZ + 1.1f), (SubLevelSpecs.Cabin.X, SubLevelSpecs.LobbyZ + 1.1f) }) r.Waypoints.Add(new Vector3(x + wx / 2, y + 66 * RS, z - wz / 2));
            return;
        }
        if (HallRoomSpecs.Is(r.Template.Name)) { FillHallRoom(x, y, z); return; }
        if (StorageRoomSpecs.Is(r.Template.Name)) { FillStorage(x, y, z); return; }
        if (TramHubSpecs.Is(r.Template.Name)) { FillTramHub(x, y, z); return; }
        switch (r.Template.Name)
        {
            case "room860":
                d = Door(r.Zone, x + 928 * RS, 0, z + 640 * RS, 0, false, 0, 0, "ABCD");
                d = Door(r.Zone, x + 928 * RS, 0, z - 640 * RS, 0, true, 0, 0, "ABCD");
                d.AutoClose = false;
                d = Door(r.Zone, x + 416 * RS, 0, z - 640 * RS, 0, false, 0, 1);
                d = Door(r.Zone, x + 416 * RS, 0, z + 640 * RS, 0, false, 0, 1);
                Obj(2, x + 184 * RS, 0, z);          // the wooden door frame
                Obj(3, x + 112 * RS, 0, z + 0.05f);  // the door, both faces
                Obj(4, x + 256 * RS, 0, z - 0.05f);
                {
                    var fr = ForestGen.Generate(this, g.Rng);
                    r.Extra["forest"] = fr;
                    ForestGen.Place(this, g, fr, LoadHeightmap);
                }
                Item("Document SCP-860-1", "paper", x + 672 * RS, y + 176 * RS, z + 335 * RS);
                Item("Document SCP-860", "paper", x + 1152 * RS, y + 176 * RS, z - 384 * RS);
                break;

            case "lockroom":
            case "lockroom3":
                {
                    bool locked = r.Template.Name == "lockroom3";
                    d = Door(r.Zone, x - 736 * RS, 0, z - 104 * RS, 0, true);
                    d.Timer = 70 * 5; d.AutoClose = false; d.Open = false; d.Locked = locked;
                    BtnPos(d, 0, x - 288 * RS, 0.7f, z - 640 * RS); // unparented first, so global
                    NoButton(d, 1);
                    d2 = Door(r.Zone, x + 104 * RS, 0, z + 736 * RS, 270, true);
                    d2.Timer = 70 * 5; d2.AutoClose = false; d2.Open = false; d2.Locked = locked;
                    BtnPos(d2, 0, x + 640 * RS, 0.7f, z + 288 * RS);
                    BtnRotate(d2, 0, 90, true);
                    NoButton(d2, 1);
                    d.LinkedDoor = d2; d2.LinkedDoor = d;
                    if (!locked)
                    {
                        // CB's two decontamination gas vents in the ceiling (CreateEmitter, type 0)
                        Obj(10, x - 175 * RS, 370 * RS, z + 656 * RS);
                        Obj(11, x - 655 * RS, 370 * RS, z + 240 * RS);
                    }
                    break;
                }

            case "lockroom2":
                for (int i = 0; i <= 5; i++)
                {
                    // CB never assigns the 2nd and 3rd CreateDecal to de: all three sizes land on the first,
                    // and the blood drops stay at 1.0
                    int de = Decal(Rand(2, 3), x + Rnd(-392, 520) * RS, 3 * RS + Rnd(0, 0.001f), z + Rnd(-392, 520) * RS, 90, Rnd(360), 0);
                    DecalSize(de, Rnd(0.3f, 0.6f));
                    Decal(Rand(15, 16), x + Rnd(-392, 520) * RS, 3 * RS + Rnd(0, 0.001f), z + Rnd(-392, 520) * RS, 90, Rnd(360), 0);
                    DecalSize(de, Rnd(0.1f, 0.6f));
                    Decal(Rand(15, 16), x + Rnd(-0.5f, 0.5f), 3 * RS + Rnd(0, 0.001f), z + Rnd(-0.5f, 0.5f), 90, Rnd(360), 0);
                    DecalSize(de, Rnd(0.1f, 0.6f));
                }
                break;

            case "gatea":
                r.RoomDoors[2] = d = Door(r.Zone, x - 4064 * RS, y - 1280 * RS, z + 3952 * RS, 0, false);
                d.AutoClose = false; d.Open = false;
                d2 = Door(r.Zone, x, y, z - 1024 * RS, 0, false);
                d2.AutoClose = false; d2.Open = false; d2.Locked = true;
                d2 = Door(r.Zone, x - 1440 * RS, y - 480 * RS, z + 2328 * RS, 0, false, 0, 2);
                d2.AutoClose = false; d2.Open = false; d2.Locked = false; // SelectedEnding <> "A2"
                BtnPos(d2, 0, x - 1320 * RS, d2.ButtonPos[0].Y, z + 2288 * RS);
                BtnPos(d2, 1, x - 1584 * RS, d2.ButtonPos[0].Y, z + 2488 * RS);
                BtnRotate(d2, 1, 90, true);
                d2 = Door(r.Zone, x - 1440 * RS, y - 480 * RS, z + 4352 * RS, 0, false, 0, 2);
                d2.AutoClose = false; d2.Open = false; d2.Locked = false;
                BtnPos(d2, 0, x - 1320 * RS, d2.ButtonPos[0].Y, z + 4384 * RS);
                BtnRotate(d2, 0, 180, true);
                BtnPos(d2, 1, x - 1584 * RS, d2.ButtonPos[0].Y, z + 4232 * RS);
                BtnRotate(d2, 1, 90, true);
                foreach (var r2 in g.CurrentRooms)
                {
                    if (r2.Template.Name == "gateaentrance")
                    {
                        r.RoomDoors[1] = d = Door(0, x + 1544 * RS, y, z - 64 * RS, 90, false, 3);
                        d.AutoClose = false; d.Open = false;
                        BtnPos(d, 0, x + 1584 * RS, d.ButtonPos[0].Y, z + 80 * RS);
                        BtnPos(d, 1, x + 1456 * RS, d.ButtonPos[1].Y, z - 208 * RS);
                        // CB stores this on gateaentrance (r2\Objects[1]); kept here so it moves with gatea
                        Obj(100, x + 1848 * RS, y + 240 * RS, z - 64 * RS);
                        // once: the multi-zone map has a gateaentrance per later gate (C, D...), all riding up to this
                        // one cabin; a door each stacked doors in the cabin, only one of which the ride opened (user 2026-12-14)
                        break;
                    }
                }
                // Gate A ending (UpdateEndings "gatea")
                Obj(3, x + 1216 * RS, y, z + 2112 * RS);            // where SCP-106 surfaces
                Obj(4, x, y + 96 * RS, z + 6400 * RS);             // the H.I.D. turret's mark
                Obj(5, x + 1784 * RS, y + 2124 * RS, z + 4512 * RS); // guards on the walls
                Obj(6, x - 5048 * RS, y + 1912 * RS, z + 4656 * RS);
                Obj(7, x + 1824 * RS, y + 224 * RS, z + 7056 * RS);  // MTF
                Obj(8, x - 1824 * RS, y + 224 * RS, z + 7056 * RS);
                Obj(9, x + 2624 * RS, y + 992 * RS, z + 6157 * RS);  // the H.I.D. turret
                Obj(11, x - 4064 * RS, y - 1248 * RS, z - 1696 * RS); // the end of the tunnel
                Obj(13, x - 4308 * RS, y - 1045 * RS, z + 544 * RS);  // tunnel walls that close
                Obj(14, x - 3820 * RS, y - 1045 * RS, z + 544 * RS);
                Obj(15, x - 3568 * RS, y - 1089 * RS, z + 4944 * RS); // tunnel entrance (MTF)
                break;

            case "gateaentrance":
                r.RoomDoors[0] = d = Door(0, x + 744 * RS, 0, z + 512 * RS, 90, true, 3);
                d.AutoClose = false; d.Open = true;
                BtnPos(d, 1, x + 688 * RS, d.ButtonPos[1].Y, z + 368 * RS);
                BtnPos(d, 0, x + 784 * RS, d.ButtonPos[0].Y, z + 656 * RS);
                r.RoomDoors[1] = d = Door(r.Zone, x, 0, z - 360 * RS, 0, false, 1, 5);
                d.Kind = 1; d.AutoClose = false; d.Open = false;
                BtnPos(d, 1, x + 416 * RS, r.RoomDoors[0]!.ButtonPos[1].Y, z - 576 * RS);
                BtnRotate(d, 1, r.Angle - 90, true);
                BtnPos(d, 0, x, 20, z);
                Obj(0, x + 1048 * RS, 0, z + 512 * RS); // lower elevator cabin (the upper one is gatea's Objects[100])
                break;

            case "exit1":
                r.RoomDoors[4] = d = Door(r.Zone, x, 0, z - 320 * RS, 0, false, 1, 5);
                d.Kind = 1; d.AutoClose = false; d.Open = false;
                BtnPos(d, 1, x + 352 * RS, 0.7f, z - 528 * RS);
                BtnRotate(d, 1, r.Angle - 90, true);
                BtnPos(d, 0, x, 7, z);
                r.RoomDoors[0] = d = Door(0, x + 720 * RS, 0, z + 1432 * RS, 0, true, 3);
                d.AutoClose = false; d.Open = true;
                BtnMove(d, 0, 0, 0, 22 * RS); BtnMove(d, 1, 0, 0, 22 * RS);
                r.RoomDoors[1] = d = Door(0, x - 5424 * RS, 10784 * RS, z - 1380 * RS, 0, false, 3);
                d.AutoClose = false; d.Open = false;
                BtnMove(d, 0, 0, 0, 22 * RS); BtnMove(d, 1, 0, 0, 22 * RS);
                r.RoomDoors[2] = d = Door(0, x + 4352 * RS, 10784 * RS, z - 492 * RS, 0, false);
                d.AutoClose = false; d.Open = false;
                r.RoomDoors[3] = d = Door(0, x + 4352 * RS, 10784 * RS, z + 500 * RS, 0, false);
                d.AutoClose = false; d.Open = false;
                r.RoomDoors[5] = d = Door(0, x + 3248 * RS, 9856 * RS, z + 6400 * RS, 0, false, 0, 0, "ABCD");
                d.AutoClose = false; d.Open = false;
                d = Door(0, x + 3072 * RS, 9856 * RS, z + 5800 * RS, 90, false, 0, 3);
                d.AutoClose = false; d.Open = false;
                Obj(8, x + 720 * RS, 0, z + 1744 * RS);              // lower elevator cabin
                Obj(9, x - 5424 * RS, 10784 * RS, z - 1068 * RS);   // upper elevator cabin (surface)
                // Gate B surface (UpdateEndings)
                Obj(0, x + 4356 * RS, 9767 * RS, z + 2588 * RS);        // terrain origin
                Obj(3, x - 7680 * RS, 10992 * RS, z - 27048 * RS);      // far point for the helicopter's volume
                Obj(4, x + 5203.36f * RS, 12128 * RS, z - 1739.19f * RS); // the sniper
                Obj(5, x + 4363.02f * RS, 10536 * RS, z + 2766.16f * RS); // catwalk (sniper can't hit)
                Obj(6, x + 5192 * RS, 12192 * RS, z - 1760 * RS);
                Obj(7, x + 5192 * RS, 12192 * RS, z - 4352 * RS);       // second helicopter / crash point
                Obj(10, x + 4352 * RS, 10778 * RS, z + 1344 * RS);      // trigger: the 682 battle starts
                Obj(11, x + 2816 * RS, 11024 * RS, z - 2816 * RS);      // where the helicopters fire at 682
                Obj(14, x + 3536 * RS, 10256 * RS, z + 5512 * RS);
                Obj(15, x + 3536 * RS, 10256 * RS, z + 5824 * RS);
                Obj(16, x + 3856 * RS, 10256 * RS, z + 5512 * RS);
                Obj(17, x + 3856 * RS, 10256 * RS, z + 5824 * RS);
                Obj(18, x + 3250 * RS, 9896 * RS, z + 6623 * RS);       // MTF spawn (ending B3)
                Obj(19, x + 3808 * RS, 12320 * RS, z - 13568 * RS);     // where the helicopters leave to
                break;

            case "roompj":
                Item("Document SCP-372", "paper", x + 800 * RS, y + 176 * RS, z + 1108 * RS);
                it = Item("Radio Transceiver", "radio", x + 800 * RS, y + 112 * RS, z + 944 * RS);
                it.State = 80;
                d = Door(r.Zone, x, y, z - 368 * RS, 0, true, 1, 2);
                d.AutoClose = false;
                BtnPos(d, 0, x - 496 * RS, 0.7f, z - 272 * RS);
                BtnTurn(d, 0, 90);
                break;

            case "room079":
                d = Door(r.Zone, x, -448 * RS, z + 1136 * RS, 0, false, 1, 4);
                d.Kind = 1; d.AutoClose = false; d.Open = false;
                BtnPos(d, 1, x + 224 * RS, -250 * RS, z + 918 * RS);
                BtnPos(d, 0, x - 240 * RS, -250 * RS, z + 1366 * RS);
                r.RoomDoors[0] = d = Door(r.Zone, x + 1456 * RS, -448 * RS, z + 976 * RS, 0, false, 1, 3);
                d.Kind = 1; d.AutoClose = false; d.Open = false;
                BtnPos(d, 1, x + 1760 * RS, -250 * RS, z + 1236 * RS);
                BtnTurn(d, 0, -90 - 90);
                BtnPos(d, 0, x + 1760 * RS, -240 * RS, z + 740 * RS);
                BtnTurn(d, 1, 90 - 90);
                Door(0, x + 1144 * RS, -448 * RS, z + 704 * RS, 90, false, 0, -1);
                Obj(0, x + 1856 * RS, -560 * RS, z - 672 * RS); // SCP-079's computer (079.b3d, turned 180)
                Obj(2, x + 1184 * RS, -448 * RS, z + 1792 * RS); // the dead guard
                DecalSize(Decal(3, x + 1184 * RS, -448 * RS + 0.01f, z + 1792 * RS, 90, Rnd(360), 0), 0.5f);
                break;

            case "checkpoint1":
            case "checkpoint2":
                {
                    bool one = r.Template.Name == "checkpoint1";
                    float s = one ? 1 : -1;
                    int key = one ? 3 : 5;
                    r.RoomDoors[0] = d = Door(0, x + s * 48 * RS, 0, z - s * 128 * RS, 0, false, 0, key);
                    if (one)
                    {
                        BtnPos(d, 0, x - 152 * RS, d.ButtonPos[0].Y, z - 352 * RS);
                        BtnPos(d, 1, x - 152 * RS, d.ButtonPos[1].Y, z + 96 * RS);
                    }
                    else
                    {
                        BtnPos(d, 0, x + 152 * RS, d.ButtonPos[0].Y, z - 96 * RS);
                        BtnPos(d, 1, x + 152 * RS, d.ButtonPos[1].Y, z + 352 * RS);
                    }
                    r.RoomDoors[1] = d2 = Door(0, x - s * 352 * RS, 0, z - s * 128 * RS, 0, false, 0, key);
                    d2.LinkedDoor = d; d.LinkedDoor = d2;
                    d.Timer = 70 * 5; d2.Timer = 70 * 5;
                    // Objects[0]: SCP-1048's spot; [2]/[3]: the lockdown monitors (positions only).
                    if (one) { Obj(0, x + 720 * RS, 120 * RS, z + 333 * RS); Obj(2, x - 152 * RS, 384 * RS, z + 124 * RS); Obj(3, x - 152 * RS, 384 * RS, z - 380 * RS); }
                    else { Obj(0, x - 720 * RS, 120 * RS, z + 464 * RS); Obj(2, x + 152 * RS, 384 * RS, z + 380 * RS); Obj(3, x + 152 * RS, 384 * RS, z - 124 * RS); }
                    if (g.CurrentGrid(MathF.Floor(x / 8f), MathF.Floor(z / 8f) - 1) == 0)
                        Door(r.Zone, x, 0, z - 4, 0, false, 0, 0, "GEAR");
                    break;
                }

            case Checkpoints.Shz:
                // checkpoint2's two lanes, in step, but heavy containment doors and a Level 4 card
                r.RoomDoors[0] = d = Door(r.Zone, x - 48 * RS, 0, z + 128 * RS, 0, false, 2, 4);
                BtnPos(d, 0, x + 152 * RS, d.ButtonPos[0].Y, z - 96 * RS);
                BtnPos(d, 1, x + 152 * RS, d.ButtonPos[1].Y, z + 352 * RS);
                r.RoomDoors[1] = d2 = Door(r.Zone, x + 352 * RS, 0, z + 128 * RS, 0, false, 2, 4);
                d2.LinkedDoor = d; d.LinkedDoor = d2;
                d.Timer = 70 * 5; d2.Timer = 70 * 5;
                break;

            case "room2testroom2":
                Obj(0, x - 640 * RS, 0.5f, z - 912 * RS);
                Obj(1, x - 669 * RS, 0.5f, z - 16 * RS);
                Obj(2, x - 632 * RS, 224 * RS, z - 208 * RS); // the observation window's glass
                r.RoomDoors[0] = d = Door(r.Zone, x - 240 * RS, 0, z + 640 * RS, 90, false, 0, 1);
                d.AutoClose = false; d.Open = false;
                d = Door(r.Zone, x - 512 * RS, 0, z + 384 * RS, 0, false, 0);
                d.AutoClose = false; d.Open = false;
                Item("Level 2 Key Card", "key2", x - 914 * RS, y + 137 * RS, z + 61 * RS);
                Item("S-NAV 300 Navigator", "nav", x - 312 * RS, y + 264 * RS, z + 176 * RS);
                break;

            case "room2storage":
                r.RoomDoors[0] = Door(r.Zone, x - 1288 * RS, 0, z, 270);
                r.RoomDoors[1] = Door(r.Zone, x - 760 * RS, 0, z, 270);
                r.RoomDoors[2] = Door(r.Zone, x - 264 * RS, 0, z, 270);
                r.RoomDoors[3] = Door(r.Zone, x + 264 * RS, 0, z, 270);
                r.RoomDoors[4] = Door(r.Zone, x + 760 * RS, 0, z, 270);
                r.RoomDoors[5] = Door(r.Zone, x + 1288 * RS, 0, z, 270);
                for (int i = 0; i <= 5; i++)
                {
                    d = r.RoomDoors[i]!;
                    BtnMove(d, 0, 0, 0, -8); BtnMove(d, 1, 0, 0, -8);
                    d.AutoClose = false; d.Open = false;
                }
                Item("Document SCP-939", "paper", x + 352 * RS, y + 176 * RS, z + 256 * RS);
                Item("9V Battery", "bat", x + 352 * RS, y + 112 * RS, z + 448 * RS);
                Item("Empty Cup", "emptycup", x - 672 * RS, 240 * RS, z + 288 * RS);
                Item("Level 1 Key Card", "key1", x - 672 * RS, y + 240 * RS, z + 224 * RS);
                break;

            case "room2sroom":
                d = Door(r.Zone, x + 1440 * RS, 224 * RS, z + 32 * RS, 90, false, 0, 4);
                d.AutoClose = false; d.Open = false;
                Item("Some SCP-420-J", "420", x + 1776 * RS, y + 400 * RS, z + 427 * RS);
                Item("Some SCP-420-J", "420", x + 1808 * RS, y + 400 * RS, z + 435 * RS);
                Item("Level 5 Key Card", "key5", x + 2232 * RS, y + 392 * RS, z + 387 * RS);
                Item("Nuclear Device Document", "paper", x + 2248 * RS, y + 440 * RS, z + 372 * RS);
                Item("Radio Transceiver", "radio", x + 2240 * RS, y + 320 * RS, z + 128 * RS);
                break;

            case "room2shaft":
                Obj(1, x + 1344 * RS, -752 * RS, z - 384 * RS); // dead guard
                Obj(2, x + 1181 * RS, y + 180 * RS, z - 512 * RS); // the broken elevator button
                d = Door(r.Zone, x + 1552 * RS, y, z + 552 * RS, 0, false, 0);
                BtnPos(d, 0, d.ButtonPos[0].X, d.ButtonPos[0].Y, z + 518 * RS);
                BtnPos(d, 1, d.ButtonPos[1].X, d.ButtonPos[1].Y, z + 575 * RS);
                d.AutoClose = false; d.Open = false;
                d = Door(r.Zone, x + 256 * RS, y, z + 744 * RS, 90, false, 0, 2);
                d.AutoClose = false; d.Open = false;
                Item("Level 3 Key Card", "key3", x + 1119 * RS, y + 233 * RS, z + 494 * RS);
                Item("First Aid Kit", "firstaid", x + 1035 * RS, y + 145 * RS, z + 56 * RS);
                Item("9V Battery", "bat", x + 1930 * RS, y + 97 * RS, z + 256 * RS);
                Item("9V Battery", "bat", x + 1061 * RS, y + 161 * RS, z + 494 * RS);
                Item("ReVision Eyedrops", "eyedrops", x + 1930 * RS, y + 225 * RS, z + 128 * RS);
                DecalSize(Decal(3, x + 1334 * RS, -796 * RS + 0.01f, z - 220 * RS, 90, Rnd(360), 0), 0.25f);
                Obj(0, x + 1560 * RS, y, z + 250 * RS); // pocket dimension exit point
                break;

            case "room2poffices":
                d = Door(r.Zone, x + 240 * RS, 0, z + 448 * RS, 90, false, 0, 0, AccessCode.ToString());
                BtnPos(d, 0, x + 248 * RS, d.ButtonPos[0].Y, d.ButtonPos[0].Z);
                BtnPos(d, 1, x + 232 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                d.AutoClose = false; d.Open = false;
                d = Door(r.Zone, x - 496 * RS, 0, z, 90, false, 0, 0, "ABCD");
                BtnPos(d, 0, x - 488 * RS, d.ButtonPos[0].Y, d.ButtonPos[0].Z);
                BtnPos(d, 1, x - 504 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                d.AutoClose = false; d.Open = false; d.Locked = true;
                d = Door(r.Zone, x + 240 * RS, 0, z - 576 * RS, 90, false, 0, 0, "7816");
                BtnPos(d, 0, x + 248 * RS, d.ButtonPos[0].Y, d.ButtonPos[0].Z);
                BtnPos(d, 1, x + 232 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                d.AutoClose = false; d.Open = false;
                Item("Mysterious Note", "paper", x + 736 * RS, y + 224 * RS, z + 544 * RS);
                Item("Ballistic Vest", "vest", x + 608 * RS, y + 112 * RS, z + 32 * RS);
                Item("Incident Report SCP-106-0204", "paper", x + 704 * RS, y + 183 * RS, z - 576 * RS);
                Item("Journal Page", "paper", x + 912 * RS, y + 176 * RS, z - 160 * RS);
                Item("First Aid Kit", "firstaid", x + 912 * RS, y + 112 * RS, z - 336 * RS);
                break;

            case "room2poffices2":
                d = Door(r.Zone, x + 240 * RS, 0, z + 48 * RS, 270, false, 0, 3);
                BtnPos(d, 0, x + 224 * RS, d.ButtonPos[0].Y, z + 176 * RS);
                BtnPos(d, 1, x + 256 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                d.AutoClose = false; d.Open = false;
                r.RoomDoors[0] = d = Door(r.Zone, x - 432 * RS, 0, z, 90, false, 0, 0, "1234");
                BtnPos(d, 0, x - 416 * RS, d.ButtonPos[0].Y, z + 176 * RS);
                NoButton(d, 1);
                d.AutoClose = false; d.Open = false; d.Locked = true;
                Obj(0, x - 808 * RS, 1.0f, z - 72 * RS);
                Decal(0, x - 808 * RS, 0.005f, z - 72 * RS, 90, Rand(360), 0);
                DecalSize(Decal(2, x - 808 * RS, 0.01f, z - 72 * RS, 90, Rand(360), 0), 0.3f);
                Decal(0, x - 432 * RS, 0.01f, z, 90, Rand(360), 0);
                Item("Dr. L's Burnt Note", "paper", x - 688 * RS, 1.0f, z - 16 * RS);
                Item("Dr L's Burnt Note", "paper", x - 808 * RS, 1.0f, z - 72 * RS);
                Item("The Modular Site Project", "paper", x + 622 * RS, y + 125 * RS, z - 73 * RS);
                break;

            case "room2elevator":
                Obj(0, x + 888 * RS, 240 * RS, z);
                Obj(1, x + 1024 * RS - 0.01f, 120 * RS, z);
                r.RoomDoors[0] = d = Door(r.Zone, x + 448 * RS, 0, z, 90, false, 3);
                BtnPos(d, 1, x + 416 * RS, d.ButtonPos[1].Y, z - 208 * RS);
                BtnPos(d, 0, x + 480 * RS, d.ButtonPos[0].Y, z + 184 * RS);
                d.AutoClose = false; d.Open = true; d.Locked = true;
                break;

            case "room2cafeteria":
                Obj(0, x + 1847 * RS, -240 * RS, z - 321 * RS); // SCP-294's keypad
                Obj(1, x + 1780 * RS, -248 * RS, z - 276 * RS); // its cup tray
                Item("cup", "cup", x - 508 * RS, -187 * RS, z + 284 * RS, true, 240, 175, 70);
                Item("cup", "cup", x + 1412 * RS, -187 * RS, z - 716 * RS, true, 87, 62, 45);
                Item("Empty Cup", "emptycup", x - 540 * RS, -187 * RS, z + 124 * RS);
                Item("Quarter", "25ct", x - 447 * RS, y - 334 * RS, z + 36 * RS);
                Item("Quarter", "25ct", x + 1409 * RS, y - 334 * RS, z - 732 * RS);
                break;

            case "room2nuke":
                // levers 0/1 and 2/3 (warhead), elevator cabins 4/5, dead Class-D 6
                for (int n = 0; n <= 1; n++) { Obj(n * 2, x - 975 * RS, y + 1712 * RS, z - (502 - 132 * n) * RS); Obj(n * 2 + 1, x - 975 * RS, y + 1712 * RS, z - (502 - 132 * n) * RS); }
                r.LeverSpecs.Add((1, 10, -90)); r.LeverSpecs.Add((3, 10, -90));
                Obj(4, x + 1496 * RS, 240 * RS, z);
                Obj(5, x + 984 * RS, 1744 * RS, z);
                Obj(6, x + 1110 * RS, y + 36 * RS, z - 208 * RS);
                d = Door(r.Zone, x + 576 * RS, 0, z + 152 * RS, 90, false, 0, 5);
                d.AutoClose = false; d.Open = false; d.HasObj2 = false;
                BtnPos(d, 0, x + 602 * RS, d.ButtonPos[0].Y, z + 20 * RS);
                BtnPos(d, 1, x + 550 * RS, d.ButtonPos[1].Y, z + 20 * RS);
                d = Door(r.Zone, x - 544 * RS, 1504 * RS, z + 738 * RS, 90, false, 0, 5);
                d.AutoClose = false; d.Open = false;
                BtnPos(d, 0, d.ButtonPos[0].X, d.ButtonPos[0].Y, z + 608 * RS);
                BtnPos(d, 1, d.ButtonPos[1].X, d.ButtonPos[1].Y, z + 608 * RS);
                r.RoomDoors[0] = d = Door(r.Zone, x + 1192 * RS, 0, z, 90, true, 3);
                d.AutoClose = false; d.Open = true;
                r.RoomDoors[1] = d = Door(r.Zone, x + 680 * RS, 1504 * RS, z, 90, false, 3);
                d.AutoClose = false; d.Open = false;
                Item("Nuclear Device Document", "paper", x - 768 * RS, y + 1684 * RS, z - 768 * RS);
                Item("Ballistic Vest", "vest", x - 944 * RS, y + 1652 * RS, z - 656 * RS);
                break;

            case "room2tunnel":
                {
                    r.RoomDoors[0] = d = Door(r.Zone, x + 264 * RS, 0, z + 656 * RS, 90, true, 3);
                    d.AutoClose = false; d.Open = true;
                    BtnPos(d, 1, x + 224 * RS, 0.7f, z + 480 * RS);
                    BtnPos(d, 0, x + 304 * RS, 0.7f, z + 832 * RS);
                    // the elevator cabins at room level (CB's r\Objects[2]/[4]); the tunnel-level ones (3/5) come from the
                    // tunnel generator. Without these neither elevator ever ran (user 2026-12-16)
                    Obj(2, x + 552 * RS, 240 * RS, z + 656 * RS);
                    Obj(4, x - 552 * RS, 240 * RS, z - 656 * RS);
                    r.RoomDoors[2] = d = Door(r.Zone, x - 264 * RS, 0, z - 656 * RS, 90, true, 3);
                    d.AutoClose = false; d.Open = true;
                    BtnPos(d, 0, x - 224 * RS, 0.7f, z - 480 * RS);
                    BtnPos(d, 1, x - 304 * RS, 0.7f, z - 832 * RS);
                    int temp = TunnelCode(AccessCode);
                    d = Door(0, x, y, z, 0, false, 1, 0, temp.ToString());
                    BtnPos(d, 0, x + 224 * RS, y + 0.7f, z - 384 * RS);
                    BtnRotate(d, 0, -90, true);
                    BtnPos(d, 1, x - 224 * RS, y + 0.7f, z + 384 * RS);
                    BtnRotate(d, 1, 90, true);
                    Decal(0, x + 64 * RS, 0.005f, z + 144 * RS, 90, Rand(360), 0);
                    Item("Scorched Note", "paper", x + 64 * RS, y + 144 * RS, z - 384 * RS);
                    break;
                }

            case "008":
                Obj(0, x + 292 * RS, 130 * RS, z + 516 * RS);  // the container
                Obj(1, x + 292 * RS, 151 * RS, z + 576 * RS);  // the lid (r\Levers[0])
                Obj(2, x - 176 * RS, 224 * RS, z + 448 * RS);  // the window sprite
                Obj(3, x - 445 * RS, 120 * RS, z + 544 * RS);  // SCP-173 spawn point
                Obj(4, x + 67 * RS, 120 * RS, z + 464 * RS);   // SCP-173 attack point
                Obj(5, x - 158 * RS, 368 * RS, z + 298 * RS);  // alarm light sprite
                Obj(6, x + 160 * RS, 672 * RS, z - 384 * RS);  // zombie-scene scientist
                Obj(7, x, 672 * RS, z + 352 * RS);             // zombie-scene player spot
                d = Door(r.Zone, x + 296 * RS, 0, z - 672 * RS, 180, true, 0, 4);
                d.AutoClose = false;
                BtnPos(d, 1, x + 164 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                NoButton(d, 0); d.HasObj2 = false;
                r.RoomDoors[0] = d;
                d2 = Door(r.Zone, x + 296 * RS, 0, z - 144 * RS, 0, false);
                d2.AutoClose = false;
                BtnPos(d2, 0, x + 432 * RS, d2.ButtonPos[0].Y, z - 480 * RS);
                BtnRotate(d2, 0, -90, true);
                BtnPos(d2, 1, x + 164 * RS, d2.ButtonPos[0].Y, z - 128 * RS);
                d2.HasObj2 = false;
                r.RoomDoors[1] = d2;
                d.LinkedDoor = d2; d2.LinkedDoor = d;
                d = Door(r.Zone, x - 384 * RS, 0, z - 672 * RS, 0, false, 0, 4);
                d.AutoClose = false; d.Locked = true; r.RoomDoors[2] = d;
                Item("Hazmat Suit", "hazmatsuit", x - 76 * RS, 0.5f, z - 396 * RS);
                Item("Document SCP-008", "paper", x - 245 * RS, y + 192 * RS, z + 368 * RS);
                break;

            case "room035":
                d = Door(r.Zone, x - 296 * RS, 0, z - 672 * RS, 180, true, 0, 5);
                d.AutoClose = false; d.Locked = true; r.RoomDoors[0] = d;
                BtnPos(d, 1, x - 164 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                NoButton(d, 0); d.HasObj2 = false;
                d2 = Door(r.Zone, x - 296 * RS, 0, z - 144 * RS, 0, false);
                d2.AutoClose = false; d2.Locked = true; r.RoomDoors[1] = d2;
                BtnPos(d2, 0, x - 432 * RS, d2.ButtonPos[0].Y, z - 480 * RS);
                BtnRotate(d2, 0, 90, true);
                NoButton(d2, 1); d2.HasObj2 = false;
                r.RoomDoors[2] = d = Door(r.Zone, x + 384 * RS, 0, z - 672 * RS, 180, false, 0, 5);
                d.AutoClose = false;
                r.RoomDoors[3] = d = Door(0, x + 768 * RS, 0, z + 512 * RS, 90, false, 0, 0, "5731");
                d.AutoClose = false;
                r.RoomDoors[0]!.LinkedDoor = d2; d2.LinkedDoor = r.RoomDoors[0];
                // levers (gas valves 1, door release... keyed 1 and 13 since Objects[3] is reused)
                Obj(1, x + 210 * RS, y + 224 * RS, z - 208 * RS);
                Obj(13, x + 210 * RS, y + 224 * RS, z - (208 - 76) * RS);
                r.LeverSpecs.Add((1, -80, -90)); r.LeverSpecs.Add((13, -80, -90));
                Obj(3, x + 456 * RS, 0.5f, z + 400 * RS);   // in front of the glass
                Obj(4, x - 576 * RS, 0.5f, z + 640 * RS);   // the host's spot
                Obj(5, x - 272 * RS, 424 * RS, z + 624 * RS); // gas vents
                Obj(6, x - 272 * RS, 424 * RS, z + 112 * RS);
                Obj(7, x - 720 * RS, 0.5f, z + 880 * RS);   // the chamber's corners
                Obj(8, x + 176 * RS, 0.5f, z - 144 * RS);
                Item("SCP-035 Addendum", "paper", x + 248 * RS, y + 220 * RS, z + 576 * RS);
                Item("Radio Transceiver", "radio", x - 544 * RS, 0.5f, z + 704 * RS);
                Item("SCP-500-01", "scp500", x + 1168 * RS, 224 * RS, z + 576 * RS);
                Item("Metal Panel", "scp148", x - 360 * RS, 0.5f, z + 644 * RS);
                Item("Document SCP-035", "paper", x + 1168 * RS, 104 * RS, z + 608 * RS);
                break;

            case "room513":
                d = Door(r.Zone, x - 704 * RS, 0, z + 304 * RS, 0, false, 0, 2);
                d.AutoClose = false;
                BtnPos(d, 0, d.ButtonPos[0].X, d.ButtonPos[0].Y, z + 288 * RS);
                BtnPos(d, 1, d.ButtonPos[1].X, d.ButtonPos[1].Y, z + 320 * RS);
                Item("SCP-513", "scp513", x - 32 * RS, y + 196 * RS, z + 688 * RS);
                Item("Blood-stained Note", "paper", x + 736 * RS, 1.0f, z + 48 * RS);
                Item("Document SCP-513", "paper", x - 480 * RS, 104 * RS, z - 176 * RS);
                break;

            case "room966":
                Door(r.Zone, x - 400 * RS, 0, z, -90, false, 0, 3);
                Door(r.Zone, x, 0, z - 480 * RS, 180, false, 0, 3);
                it = Item("Night Vision Goggles", "nvgoggles", x + 320 * RS, 0.5f, z + 704 * RS);
                it.State = 300;
                Obj(0, x, 0.5f, z + 512 * RS);           // SCP-966 spawns
                Obj(1, x + 64 * RS, 0.5f, z - 640 * RS);
                Obj(2, x, 0.5f, z);
                break;

            case "room3storage":
                {
                    Obj(0, x, 240 * RS, z + 752 * RS);
                    Obj(1, x + 5840 * RS, -5392 * RS, z + 1360 * RS);
                    Obj(2, x + 608 * RS, 240 * RS, z - 624 * RS);
                    Obj(3, x - 456 * RS, -5392 * RS, z - 1136 * RS);
                    Obj(4, x + 2128 * RS, -5550 * RS, z + 2048 * RS);
                    Obj(5, x + 2128 * RS, -5550 * RS, z - 1136 * RS);
                    Obj(6, x + 3824 * RS, -5550 * RS, z - 1168 * RS);
                    Obj(7, x + 3760 * RS, -5550 * RS, z + 2048 * RS);
                    Obj(8, x + 4848 * RS, -5550 * RS, z + 112 * RS);
                    Obj(9, x + 592 * RS, -5550 * RS, z + 6352 * RS);
                    Obj(10, x + 2928 * RS, -5550 * RS, z + 6352 * RS);
                    Obj(11, x + 2928 * RS, -5550 * RS, z + 5200 * RS);
                    Obj(12, x + 592 * RS, -5550 * RS, z + 5200 * RS);
                    Obj(13, x + 1136 * RS, -5550 * RS, z + 2944 * RS);
                    Obj(14, x + 1104 * RS, -5550 * RS, z + 1184 * RS);
                    Obj(15, x - 464 * RS, -5550 * RS, z + 1216 * RS);
                    Obj(16, x - 432 * RS, -5550 * RS, z + 2976 * RS);
                    // levers 20/21 and 22/23 open the storage door (RoomDoors[4])
                    Obj(20, x + 3101 * RS, y - 5461 * RS, z + 6568 * RS); Obj(21, x + 3101 * RS, y - 5461 * RS, z + 6568 * RS);
                    Obj(22, x + 1209 * RS, y - 5461 * RS, z + 3164 * RS); Obj(23, x + 1209 * RS, y - 5461 * RS, z + 3164 * RS);
                    r.LeverSpecs.Add((21, -10, -180)); r.LeverSpecs.Add((23, -10, -180));
                    r.RoomDoors[0] = d = Door(r.Zone, x, 0, z + 448 * RS, 0, true, 3);
                    d.AutoClose = false; d.Open = true;
                    BtnPos(d, 1, x - 160 * RS, 0.7f, z + 480 * RS);
                    BtnPos(d, 0, x + 160 * RS, 0.7f, z + 416 * RS);
                    r.RoomDoors[1] = d = Door(r.Zone, x + 5840 * RS, -5632 * RS, z + 1048 * RS, 0, false, 3);
                    d.AutoClose = false; d.Open = false;
                    BtnPos(d, 0, x + 6000 * RS, d.ButtonPos[0].Y, z + 1008 * RS);
                    BtnPos(d, 1, x + 5680 * RS, d.ButtonPos[1].Y, z + 1088 * RS);
                    r.RoomDoors[2] = d = Door(r.Zone, x + 608 * RS, 0, z - 312 * RS, 0, true, 3);
                    d.AutoClose = false; d.Open = true;
                    BtnPos(d, 1, x + 448 * RS, 0.7f, z - 272 * RS);
                    BtnPos(d, 0, x + 768 * RS, 0.7f, z - 352 * RS);
                    r.RoomDoors[3] = d = Door(r.Zone, x - 456 * RS, -5632 * RS, z - 824 * RS, 0, false, 3);
                    d.AutoClose = false; d.Open = false;
                    BtnPos(d, 0, x - 280 * RS, d.ButtonPos[0].Y, z - 864 * RS);
                    BtnPos(d, 1, x - 632 * RS, d.ButtonPos[1].Y, z - 784 * RS);
                    float hx = 0, hz = 0;
                    switch (Rand(3))
                    {
                        case 1: hx = 2312; hz = -952; break;
                        case 2: hx = 3032; hz = 1288; break;
                        case 3: hx = 2824; hz = 2808; break;
                    }
                    Item("Black Severed Hand", "hand2", x + hx * RS, -5596 * RS + 1.0f, z + hz * RS);
                    it = Item("Night Vision Goggles", "nvgoggles", x + 1936 * RS, y - 5496 * RS, z - 944 * RS);
                    it.State = 450;
                    DecalSize(Decal(3, x + hx * RS, -5632 * RS + 0.01f, z + hz * RS, 90, Rnd(360), 0), 0.5f);
                    r.RoomDoors[4] = d = Door(r.Zone, x + 56 * RS, y - 5632 * RS, z + 6344 * RS, 90, false, 2);
                    d.AutoClose = false; d.Open = false;
                    NoButton(d, 0); NoButton(d, 1);
                    d = Door(r.Zone, x + 1157 * RS, y - 5632 * RS, z + 660 * RS, 0, false, 2);
                    d.Locked = true; d.Open = false; d.AutoClose = false; NoButton(d, 0); NoButton(d, 1);
                    d = Door(r.Zone, x + 234 * RS, y - 5632 * RS, z + 5239 * RS, 90, false, 2);
                    d.Locked = true; d.Open = false; d.AutoClose = false; NoButton(d, 0); NoButton(d, 1);
                    d = Door(r.Zone, x + 3446 * RS, y - 5632 * RS, z + 6369 * RS, 90, false, 2);
                    d.Locked = true; d.Open = false; d.AutoClose = false; NoButton(d, 0); NoButton(d, 1);
                    break;
                }

            case "room049":
                Obj(0, x + 640 * RS, 240 * RS, z + 656 * RS);      // upper elevator 1
                Obj(1, x + 3211 * RS, -3280 * RS, z + 1824 * RS);  // lower elevator 1
                Obj(2, x - 672 * RS, 240 * RS, z - 93 * RS);       // upper elevator 2
                Obj(3, x - 2766 * RS, -3280 * RS, z - 1277 * RS);  // lower elevator 2
                Obj(4, x + 528 * RS, -3440 * RS, z + 96 * RS);     // zombie 1
                Obj(5, x + 64 * RS, -3440 * RS, z - 1000 * RS);    // zombie 2
                // levers: 6/7 power feed, 8/9 generator
                Obj(6, x + 852 * RS, y - 3374 * RS, z - 854 * RS); Obj(7, x + 852 * RS, y - 3374 * RS, z - 854 * RS);
                Obj(8, x - 834 * RS, y - 3400 * RS, z + 1093 * RS); Obj(9, x - 834 * RS, y - 3400 * RS, z + 1093 * RS);
                r.LeverSpecs.Add((7, 81, 90)); r.LeverSpecs.Add((9, -11, 0));
                Obj(10, x - 832 * RS, y - 3484 * RS, z + 1572 * RS); // fuel pump sound
                Obj(11, x + 2642 * RS, y - 3516 * RS, z + 1822 * RS); // map document spots
                Obj(12, x - 2666 * RS, y - 3516 * RS, z - 1792 * RS);
                r.RoomDoors[0] = d = Door(r.Zone, x + 330 * RS, 0, z + 656 * RS, 90, true, 3);
                d.AutoClose = false; d.Open = true;
                BtnPos(d, 1, x + 288 * RS, 0.7f, z + 512 * RS);
                BtnPos(d, 0, x + 368 * RS, 0.7f, z + 840 * RS);
                r.RoomDoors[1] = d = Door(r.Zone, x + 2898 * RS, -3520 * RS, z + 1824 * RS, 90, false, 3);
                d.AutoClose = false; d.Open = false;
                BtnPos(d, 1, x + 2881 * RS, d.ButtonPos[1].Y, z + 1663 * RS);
                BtnPos(d, 0, x + 2936 * RS, d.ButtonPos[0].Y, z + 2009 * RS);
                r.RoomDoors[2] = d = Door(r.Zone, x - 672 * RS, 0, z - 408 * RS, 0, true, 3);
                d.AutoClose = false; d.Open = true;
                BtnPos(d, 0, x - 487 * RS, 0.7f, z - 447 * RS);
                BtnPos(d, 1, x - 857 * RS, 0.7f, z - 369 * RS);
                r.RoomDoors[3] = d = Door(r.Zone, x - 2766 * RS, -3520 * RS, z - 1592 * RS, 0, false, 3);
                d.AutoClose = false; d.Open = false;
                BtnPos(d, 0, x - 2581 * RS, d.ButtonPos[0].Y, z - 1631 * RS);
                BtnPos(d, 1, x - 2951 * RS, d.ButtonPos[1].Y, z - 1553 * RS);
                r.RoomDoors[4] = d = Door(r.Zone, x + 272 * RS, -3552 * RS, z + 104 * RS, 90, false);
                d.AutoClose = false; d.Open = true; d.Locked = true;
                r.RoomDoors[5] = d = Door(r.Zone, x + 264 * RS, -3520 * RS, z - 1824 * RS, 90, false);
                d.AutoClose = false; d.Open = true; d.Locked = true;
                r.RoomDoors[6] = d = Door(r.Zone, x - 264 * RS, -3520 * RS, z + 1824 * RS, 90, false);
                d.AutoClose = false; d.Open = true; d.Locked = true;
                Door(0, x, 0, z, 0, false, 2, -2);
                Item("Document SCP-049", "paper", x - 608 * RS, y - 3332 * RS, z + 876 * RS);
                Item("Level 4 Key Card", "key4", x - 512 * RS, y - 3412 * RS, z + 864 * RS);
                Item("First Aid Kit", "firstaid", x + 385 * RS, y - 3412 * RS, z + 271 * RS);
                d = Door(r.Zone, x - 272 * RS, y - 3552 * RS, z + 98 * RS, 90, true, 1);
                d.AutoClose = false; d.Open = true; d.MTFClose = false; d.Locked = true;
                NoButton(d, 0); NoButton(d, 1);
                d = Door(r.Zone, x - 2990 * RS, y - 3520 * RS, z - 1824 * RS, 90, false, 2);
                d.Locked = true; d.DisableWaypoint = true;
                d = Door(r.Zone, x - 896 * RS, y, z - 640 * RS, 90, false, 2);
                d.Locked = true; d.DisableWaypoint = true;
                break;

            case "room012":
                d = Door(r.Zone, x + 264 * RS, 0, z + 672 * RS, 270, false, 0, 3);
                BtnPos(d, 0, x + 224 * RS, d.ButtonPos[0].Y, z + 540 * RS);
                BtnPos(d, 1, x + 304 * RS, d.ButtonPos[1].Y, z + 840 * RS);
                r.RoomDoors[0] = d = Door(r.Zone, x - 512 * RS, -768 * RS, z - 336 * RS, 0, false, 0);
                d.AutoClose = false; d.Open = false; d.Locked = true;
                BtnPos(d, 0, x + 176 * RS, -512 * RS, z - 364 * RS);
                NoButton(d, 1);
                Obj(0, x + 240 * RS, y - 512 * RS, z - 364 * RS); Obj(1, x + 240 * RS, y - 512 * RS, z - 364 * RS);
                r.LeverSpecs.Add((1, 10, -180));
                Obj(2, x - 360 * RS, -130 * RS, z + 456 * RS);   // the lowering platform (room012_2.b3d) with 012 (room012_3.b3d)
                Obj(3, x - 43.5f * RS, -574 * RS, z - 362 * RS);  // the blinking light
                Item("Document SCP-012", "paper", x - 56 * RS, y - 576 * RS, z - 408 * RS);
                Item("Severed Hand", "hand", x - 784 * RS, -576 * RS + 0.3f, z + 640 * RS);
                DecalSize(Decal(3, x - 784 * RS, -768 * RS + 0.01f, z + 640 * RS, 90, Rnd(360), 0), 0.5f);
                break;

            case "room2servers":
                // levers: 0/1 power switch, 2/3 generator fuel pump, 4/5 generator on/off
                Obj(0, x - 1260 * RS, y + 234 * RS, z + 750 * RS); Obj(1, x - 1260 * RS, y + 234 * RS, z + 750 * RS);
                Obj(2, x - 920 * RS, y + 164 * RS, z + 898 * RS); Obj(3, x - 920 * RS, y + 164 * RS, z + 898 * RS);
                Obj(4, x - 837 * RS, y + 152 * RS, z + 886 * RS); Obj(5, x - 837 * RS, y + 152 * RS, z + 886 * RS);
                r.LeverSpecs.Add((1, 81, -180)); r.LeverSpecs.Add((3, -81, -180)); r.LeverSpecs.Add((5, -81, -180));
                Obj(6, x - 320 * RS, 0.5f, z);
                Obj(7, x - 1328 * RS, 0.5f, z + 528 * RS);
                Obj(8, x - 1376 * RS, 0.5f, z + 32 * RS);
                Obj(9, x - 848 * RS, 0.5f, z + 576 * RS);
                d = Door(0, x, 0, z, 0, false, 2, 0);
                d.Locked = true;
                r.RoomDoors[0] = d = Door(r.Zone, x - 208 * RS, 0, z - 736 * RS, 90, true, 0, 0, "", true);
                d.AutoClose = false;
                r.RoomDoors[1] = d = Door(r.Zone, x - 208 * RS, 0, z + 736 * RS, 90, true, 0, 0, "", true);
                d.AutoClose = false;
                r.RoomDoors[2] = d = Door(r.Zone, x - 672 * RS, 0, z - 1024 * RS, 0, false, 0, 0, "GEAR");
                d.AutoClose = false; d.DisableWaypoint = true;
                NoButton(d, 0); NoButton(d, 1);
                break;

            case "room3servers":
                Obj(0, x + 736 * RS, -512 * RS, z - 400 * RS); Obj(1, x - 552 * RS, -512 * RS, z - 528 * RS); Obj(2, x + 736 * RS, -512 * RS, z + 272 * RS);
                Obj(3, x + 928 * RS, -640 * RS, z + 704 * RS); // the duck
                Item("9V Battery", "bat", x - 132 * RS, y - 368 * RS, z - 648 * RS);
                if (Rand(2) == 1) Item("9V Battery", "bat", x - 76 * RS, y - 368 * RS, z - 648 * RS);
                if (Rand(2) == 1) Item("9V Battery", "bat", x - 196 * RS, y - 368 * RS, z - 648 * RS);
                Item("S-NAV 300 Navigator", "nav", x + 124 * RS, y - 368 * RS, z - 648 * RS);
                break;

            case "room3servers2":
                Obj(0, x - 504 * RS, -512 * RS, z + 271 * RS); Obj(1, x + 628 * RS, -512 * RS, z + 271 * RS); Obj(2, x - 532 * RS, -512 * RS, z - 877 * RS);
                Item("Document SCP-970", "paper", x + 960 * RS, y - 448 * RS, z + 251 * RS);
                Item("Gas Mask", "gasmask", x + 954 * RS, y - 504 * RS, z + 235 * RS);
                break;

            case "testroom":
                for (int xt = 0; xt <= 1; xt++) for (int zt = -1; zt <= 1; zt++) Obj(xt * 3 + zt + 1, x + (-236 + 280 * xt) * RS, -700 * RS, z + 384 * zt * RS); // gas vents
                Obj(6, x + 754 * RS, y - 1248 * RS, z); // the warning trigger
                Door(0, x + 720 * RS, 0, z, 0, false, 2, -1);
                Door(0, x - 624 * RS, -1280 * RS, z, 90, true);
                Item("Document SCP-682", "paper", x + 656 * RS, y - 1200 * RS, z - 16 * RS);
                break;

            case "room2closets":
                Obj(0, x - 1120 * RS, -256 * RS, z + 896 * RS);
                Obj(1, x - 1232 * RS, -256 * RS, z - 160 * RS);
                Item("Document SCP-1048", "paper", x + 736 * RS, y + 176 * RS, z + 736 * RS);
                Item("Gas Mask", "gasmask", x + 736 * RS, y + 176 * RS, z + 544 * RS);
                Item("9V Battery", "bat", x + 736 * RS, y + 176 * RS, z - 448 * RS);
                if (Rand(2) == 1) Item("9V Battery", "bat", x + 730 * RS, y + 176 * RS, z - 496 * RS);
                if (Rand(2) == 1) Item("9V Battery", "bat", x + 740 * RS, y + 176 * RS, z - 560 * RS);
                Item("Level 1 Key Card", "key1", x + 736 * RS, y + 240 * RS, z + 752 * RS);
                Item("Clipboard", "clipboard", x + 736 * RS, y + 224 * RS, z - 480 * RS, parented: false);
                it = Item("Incident Report SCP-1048-A", "paper", x + 736 * RS, y + 224 * RS, z - 480 * RS, parented: false);
                it.Hidden = true;
                d = Door(0, x - 240 * RS, 0, z, 90, false);
                BtnPos(d, 0, x - 230 * RS, d.ButtonPos[0].Y, d.ButtonPos[0].Z);
                BtnPos(d, 1, x - 250 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                d.Open = false; d.AutoClose = false;
                break;

            case "room2_2":
                Obj(0, x - 248 * RS, 528 * RS, z); // the fan
                break;

            case "room2offices":
                Item("Document SCP-106", "paper", x + 404 * RS, y + 145 * RS, z + 559 * RS);
                Item("Level 2 Key Card", "key2", x - 156 * RS, y + 151 * RS, z + 72 * RS);
                Item("S-NAV 300 Navigator", "nav", x + 305 * RS, y + 153 * RS, z + 944 * RS);
                Item("Notification", "paper", x - 137 * RS, y + 153 * RS, z + 464 * RS);
                break;

            case "room2offices2":
                Item("Level 1 Key Card", "key1", x - 368 * RS, y - 48 * RS, z + 80 * RS);
                Item("Document SCP-895", "paper", x - 800 * RS, y - 48 * RS, z + 368 * RS);
                if (Rand(2) == 1) Item("Document SCP-860", "paper", x - 800 * RS, y - 48 * RS, z - 464 * RS);
                else Item("SCP-093 Recovered Materials", "paper", x - 800 * RS, y - 48 * RS, z - 464 * RS);
                it = Item("S-NAV 300 Navigator", "nav", x - 336 * RS, y - 48 * RS, z - 480 * RS);
                it.State = 28;
                Obj(1, x - 808 * RS, -72 * RS, z - 40 * RS);
                Obj(2, x - 488 * RS, 160 * RS, z + 700 * RS);
                Obj(3, x - 488 * RS, 160 * RS, z - 668 * RS);
                Obj(4, x - 572 * RS, 350 * RS, z - 4 * RS);
                r.Extra["duckSpot"] = Rand(1, 4);
                break;

            case "room2offices3":
                if (Rand(2) == 1) Item("Mobile Task Forces", "paper", x + 744 * RS, y + 240 * RS, z + 944 * RS);
                else Item("Security Clearance Levels", "paper", x + 680 * RS, y + 240 * RS, z + 944 * RS);
                Item("Object Classes", "paper", x + 160 * RS, y + 240 * RS, z + 568 * RS);
                Item("Document", "paper", x - 1440 * RS, y + 624 * RS, z + 152 * RS);
                Item("Radio Transceiver", "radio", x - 1184 * RS, y + 480 * RS, z - 800 * RS);
                for (int i = 0, n = Rand(0, 1); i <= n; i++)
                    Item("ReVision Eyedrops", "eyedrops", x - 1529 * RS, y + 563 * RS, z - 572 * RS + i * 0.05f);
                Item("9V Battery", "bat", x - 1545 * RS, y + 603 * RS, z - 372 * RS);
                if (Rand(2) == 1) Item("9V Battery", "bat", x - 1540 * RS, y + 603 * RS, z - 340 * RS);
                if (Rand(2) == 1) Item("9V Battery", "bat", x - 1529 * RS, y + 603 * RS, z - 308 * RS);
                r.RoomDoors[0] = d = Door(r.Zone, x - 1056 * RS, 384 * RS, z + 290 * RS, 90, true);
                d.AutoClose = false; d.Open = true;
                BtnPos(d, 0, d.ButtonPos[0].X, d.ButtonPos[0].Y, z + 161 * RS);
                BtnPos(d, 1, d.ButtonPos[1].X, d.ButtonPos[1].Y, z + 161 * RS);
                break;

            case "start":
                Obj(0, x + 272 * RS, 0, z + 400 * RS);      // IntroDesk.b3d
                Obj(1, x + 448 * RS, 0, z + 192 * RS);      // IntroDrawer.b3d
                Obj(2, x + 40 * RS, 460 * RS, z + 1072 * RS);
                Obj(3, x - 80 * RS, 100 * RS, z + 526 * RS);
                Obj(4, x - 128 * RS, 100 * RS, z + 320 * RS);
                Obj(5, x + 660 * RS, 100 * RS, z + 526 * RS);
                Obj(6, x + 700 * RS, 100 * RS, z + 320 * RS);
                Obj(7, x + 1472 * RS, 100 * RS, z + 912 * RS);
                r.RoomDoors[1] = d = Door(r.Zone, x + 4000 * RS, 384 * RS, z + 1696 * RS, 90, true, 1);
                d.Locked = false; d.AutoClose = false; d.Kind = 1; d.Open = true;
                NoButton(d, 0); NoButton(d, 1);
                d.MTFClose = false;
                r.RoomDoors[2] = d = Door(r.Zone, x + 2704 * RS, 384 * RS, z + 624 * RS, 90, false);
                d.AutoClose = false; d.Open = false;
                NoButton(d, 0); NoButton(d, 1);
                d.MTFClose = false;
                d = Door(r.Zone, x + 1392 * RS, 384 * RS, z + 64 * RS, 90, true);
                d.AutoClose = false; d.MTFClose = false; d.Locked = true;
                d = Door(r.Zone, x - 640 * RS, 384 * RS, z + 64 * RS, 90, false);
                d.Locked = true; d.AutoClose = false;
                d = Door(r.Zone, x + 1280 * RS, 384 * RS, z + 312 * RS, 180, true);
                d.Locked = true; d.AutoClose = false;
                BtnPos(d, 0, x + 1120 * RS, d.ButtonPos[0].Y, z + 328 * RS);
                BtnPos(d, 1, x + 1120 * RS, d.ButtonPos[1].Y, z + 296 * RS);
                d.HasObj2 = false;
                d.MTFClose = false;
                d = Door(r.Zone, x, 0, z + 1184 * RS, 0, false);
                d.Locked = true;
                Decal(0, x + 272 * RS, 0.005f, z + 262 * RS, 90, Rand(360), 0);
                Decal(0, x + 456 * RS, 0.005f, z + 135 * RS, 90, Rand(360), 0);
                break;

            case "room2scps":
                d = Door(r.Zone, x + 264 * RS, 0, z, 90, true, 0, 3);
                d.AutoClose = false; d.Open = false;
                BtnPos(d, 0, x + 320 * RS, d.ButtonPos[0].Y, d.ButtonPos[0].Z);
                BtnPos(d, 1, x + 224 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                d = Door(r.Zone, x - 264 * RS, 0, z, 270, true, 0, 3);
                d.AutoClose = false; d.Open = false;
                BtnPos(d, 0, x - 320 * RS, d.ButtonPos[0].Y, d.ButtonPos[0].Z);
                BtnPos(d, 1, x - 224 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                r.RoomDoors[1] = d = Door(r.Zone, x - 560 * RS, 0, z - 272 * RS, 0, true, 0, 3); d.AutoClose = false; d.Open = false;
                r.RoomDoors[2] = d = Door(r.Zone, x + 560 * RS, 0, z - 272 * RS, 180, true, 0, 3); d.AutoClose = false; d.Open = false;
                r.RoomDoors[3] = d = Door(r.Zone, x + 560 * RS, 0, z + 272 * RS, 180, true, 0, 3); d.AutoClose = false; d.Open = false;
                r.RoomDoors[4] = d = Door(r.Zone, x - 560 * RS, 0, z + 272 * RS, 0, true, 0, 3); d.AutoClose = false; d.Open = false;
                Item("SCP-714", "scp714", x - 552 * RS, y + 220 * RS, z - 760 * RS);
                Item("SCP-1025", "scp1025", x + 552 * RS, y + 224 * RS, z - 758 * RS);
                Item("SCP-860", "scp860", x + 568 * RS, y + 178 * RS, z + 760 * RS);
                Item("Document SCP-714", "paper", x - 728 * RS, y + 288 * RS, z - 360 * RS);
                Item("Document SCP-427", "paper", x - 608 * RS, y + 66 * RS, z + 636 * RS);
                // the trail of blood drops
                (float dx, float dz)[] drops = { (-64, -516), (-96, -388), (-128, -292), (-128, -132), (-160, -36), (-192, 28), (-384, 28),
                    (-448, 92), (-480, 124), (-512, 156), (-544, 220), (-544, 380), (-544, 476), (-544, 572), (-544, 636) };
                for (int i = 0; i <= 14; i++)
                {
                    int de = Decal(Rand(15, 16), x + drops[i].dx * RS, 0.005f, z + drops[i].dz * RS, 90, Rand(360), 0);
                    DecalSize(de, Rnd(i > 10 ? 0.2f : 0.1f, i > 10 ? 0.25f : 0.17f));
                }
                break;

            case "room205":
                r.RoomDoors[1] = d = Door(r.Zone, x + 128 * RS, 0, z + 640 * RS, 90, true, 0, 3);
                d.AutoClose = false; d.Open = false;
                r.RoomDoors[0] = d = Door(r.Zone, x - 1392 * RS, -128 * RS, z - 384 * RS, 0, true, 0, 3, "", true);
                d.AutoClose = false; d.Open = false;
                NoButton(d, 0); NoButton(d, 1);
                Obj(0, x - 1536 * RS, y + 730 * RS, z + 192 * RS);  // SCP-205's lamp and its figures (turned -90)
                Obj(1, x - 1716 * RS, y + 160 * RS, z + 176 * RS);  // the big viewing screen (turned 90)
                Obj(2, x - 1152 * RS, y + 900 * RS, z + 176 * RS);  // the chamber camera (angle 90)
                break;

            case "endroom":
                r.RoomDoors[0] = d = Door(r.Zone, x, 0, z + 1136 * RS, 0, false, 1, 6);
                d.AutoClose = false; d.Open = false;
                NoButton(d, 0); NoButton(d, 1);
                break;

            case "endroomc":
                d = Door(r.Zone, x + 1024 * RS, 0, z, 0, false, 2, 0, "");
                d.Open = false; d.AutoClose = false; d.Locked = true;
                break;

            case "coffin":
                d = Door(r.Zone, x, 0, z - 448 * RS, 0, false, 1, 2);
                d.AutoClose = false; d.Open = false;
                BtnPos(d, 0, x - 384 * RS, 0.7f, z - 280 * RS);
                Item("Document SCP-895", "paper", x - 688 * RS, y + 133 * RS, z - 304 * RS);
                Item("Level 3 Key Card", "key3", x + 240 * RS, y - 1456 * RS, z + 2064 * RS);
                it = Item("Night Vision Goggles", "nvgoggles", x + 280 * RS, y - 1456 * RS, z + 2164 * RS);
                it.State = 400;
                Obj(3, x - 800 * RS, y + 180 * RS, z - 336 * RS); // the camera feed lever
                r.LeverSpecs.Add((3, 10, 0));
                Obj(0, x, -1320 * RS, z + 2304 * RS);
                Obj(1, x + 96 * RS, -1532 * RS, z + 2016 * RS);   // SCP-895
                Obj(4, x - 320 * RS, y + 704 * RS, z + 288 * RS); // the camera
                Obj(5, x - 800 * RS, 288 * RS, z - 340 * RS);     // its screen
                break;

            case "room2doors":
                Obj(0, x - 832 * RS, 0.5f, z);
                d = Door(r.Zone, x, 0, z + 528 * RS, 0, true);
                d.AutoClose = false;
                BtnPos(d, 0, x - 832 * RS, 0.7f, z + 160 * RS);
                BtnPos(d, 1, x + 160 * RS, 0.7f, z + 536 * RS);
                d2 = Door(r.Zone, x, 0, z - 528 * RS, 180, true);
                d2.AutoClose = false; NoButton(d2, 0);
                BtnPos(d2, 1, x + 160 * RS, 0.7f, z - 536 * RS);
                d2.LinkedDoor = d; d.LinkedDoor = d2;
                d.Open = false; d2.Open = true;
                break;

            case "914":
                r.RoomDoors[2] = d = Door(r.Zone, x, 0, z - 368 * RS, 0, false, 1, 2);
                d.Kind = 1; d.AutoClose = false; d.Open = false;
                BtnPos(d, 0, x - 496 * RS, 0.7f, z - 272 * RS);
                BtnTurn(d, 0, 90);
                d = Door(r.Zone, x - 624 * RS, 0, z + 528 * RS, 180, true);
                d.HasObj2 = false; NoButton(d, 0); NoButton(d, 1);
                d.Kind = 4;
                r.RoomDoors[0] = d; d.AutoClose = false;
                d = Door(r.Zone, x + 816 * RS, 0, z + 528 * RS, 180, true);
                d.HasObj2 = false; NoButton(d, 0); NoButton(d, 1);
                d.Kind = 4;
                r.RoomDoors[1] = d; d.AutoClose = false;
                Obj(0, x, y + 190 * RS, z + 374 * RS); // the key (914key.x)
                Obj(1, x, y + 230 * RS, z + 374 * RS); // the setting knob (914knob.x)
                Obj(2, x - 712 * RS, 0.5f, z + 640 * RS); // intake booth
                Obj(3, x + 728 * RS, 0.5f, z + 640 * RS); // output booth
                Item("Addendum: 5/14 Test Log", "paper", x + 954 * RS, y + 228 * RS, z + 127 * RS);
                Item("First Aid Kit", "firstaid", x + 960 * RS, y + 112 * RS, z - 40 * RS);
                Item("Dr. L's Note", "paper", x - 928 * RS, 160 * RS, z - 160 * RS);
                break;

            case "173":
                Fill173(x, y, z);
                break;

            case "room2ccont":
                d = Door(r.Zone, x + 64 * RS, 0, z + 368 * RS, 180, false, 0, 2);
                d.AutoClose = false; d.Open = false;
                Item("Note from Daniel", "paper", x - 400 * RS, 1040 * RS, z + 115 * RS);
                // levers 0/1 primary lighting, 2/3 secondary lighting, 4/5 remote door control
                for (int n = 0; n <= 2; n++)
                {
                    Obj(n * 2, x - 240 * RS, y + 1104 * RS, z + (632 - 64 * n) * RS);
                    Obj(n * 2 + 1, x - 240 * RS, y + 1104 * RS, z + (632 - 64 * n) * RS);
                    r.LeverSpecs.Add((n * 2 + 1, 10, -270));
                }
                break;

            case "room106":
                Obj(10, x, y, z - 720 * RS); // pocket dimension exit point
                // levers 0/1 magnets (up = on), 2/3 sound transmission (down = off)
                for (int n = 0; n <= 2; n += 2)
                {
                    Obj(n, x - (555 - 81 * (n / 2)) * RS, y - 576 * RS, z + 3040 * RS);
                    Obj(n + 1, x - (555 - 81 * (n / 2)) * RS, y - 576 * RS, z + 3040 * RS);
                }
                r.LeverSpecs.Add((1, 81, -180)); r.LeverSpecs.Add((3, -81, -180));
                Obj(4, x - 146 * RS, y - 576 * RS, z + 3045 * RS);   // the femur breaker button
                Obj(5, x + 1088 * RS, 1104 * RS, z + 1888 * RS);     // the lure subject (turned 180)
                Obj(6, x + 784 * RS, -980 * RS, z + 720 * RS);       // SCP-106's chamber (room1062.b3d)
                Obj(11, x + 768 * RS, y + 1392 * RS, z + 1696 * RS); // the security camera over the lure
                Obj(12, x - 272 * RS, -544 * RS, z + 3020 * RS);     // its screen (turned -10)
                Item("Level 5 Key Card", "key5", x - 752 * RS, y - 592 * RS, z + 3026 * RS);
                Item("Dr. Allok's Note", "paper", x - 416 * RS, y - 576 * RS, z + 2492 * RS);
                Item("Recall Protocol RP-106-N", "paper", x + 268 * RS, y - 576 * RS, z + 2593 * RS);
                d = Door(r.Zone, x - 968 * RS, -764 * RS, z + 1392 * RS, 0, false, 0, 4); d.AutoClose = false; d.Open = false;
                d = Door(r.Zone, x, 0, z - 464 * RS, 0, false, 0, 4); d.AutoClose = false; d.Open = false;
                d = Door(r.Zone, x - 624 * RS, -1280 * RS, z, 90, false, 0, 4); d.AutoClose = false; d.Open = false;
                break;

            case "room1archive":
                for (int xt = 0; xt <= 1; xt++)
                    for (int yt = 0; yt <= 2; yt++)
                        for (int zt = 0; zt <= 2; zt++)
                        {
                            string name = "9V Battery", temp = "bat";
                            int chance = Rand(-10, 100);
                            if (chance < 0) break; // Exit: leaves the zt loop
                            if (chance < 40)
                            {
                                name = "Document SCP-" + Rand(1, 6) switch { 1 => "1123", 2 => "1048", 3 => "939", 4 => "682", 5 => "079", _ => "096" };
                                temp = "paper";
                            }
                            else if (chance < 45) { int k = Rand(1, 2); name = $"Level {k} Key Card"; temp = "key" + k; }
                            else if (chance < 50) { name = "First Aid Kit"; temp = "firstaid"; }
                            else if (chance < 60) { name = "9V Battery"; temp = "bat"; }
                            else if (chance < 70) { name = MapGenerator.LayoutVersion >= 2 && Rand(4) == 1 ? "S-NAV 310 Navigator" : "S-NAV 300 Navigator"; temp = "nav"; }   // the 310 too (user 2026-12-18)
                            else if (chance < 85) { name = "Radio Transceiver"; temp = "radio"; }
                            else if (chance < 95) { name = "Clipboard"; temp = "clipboard"; }
                            else
                            {
                                name = Rand(1, 3) switch { 1 => "Playing Card", 2 => "Mastercard", _ => "Origami" };
                                temp = "misc";
                            }
                            float ix = (-672f + 864f * xt) * RS;
                            float iy = (96f + 96f * yt) * RS;
                            float iz = (480f - 352f * zt + Rnd(-96f, 96f)) * RS;
                            Item(name, temp, x + ix, iy, z + iz);
                        }
                r.RoomDoors[0] = Door(r.Zone, x, y, z - 528 * RS, 0, false, 0, 6);
                break;

            case "room2test1074":
                r.RoomDoors[0] = d = Door(r.Zone, x, y, z, 0, false, 0, 0, ""); d.Locked = true;
                r.RoomDoors[1] = d = Door(r.Zone, x + 336 * RS, y, z + 671 * RS, 90, true, 0, 3); d.AutoClose = false;
                r.RoomDoors[2] = d = Door(r.Zone, x + 336 * RS, y, z - 800 * RS, 90, true, 0, 3); d.AutoClose = false;
                r.RoomDoors[3] = Door(r.Zone, x + 672 * RS, y, z, 0, false, 0);
                Item("Document SCP-1074", "paper", x + 300 * RS, y + 20 * RS, z + 671 * RS);
                break;

            case "room1123":
                Item("Document SCP-1123", "paper", x + 511 * RS, y + 125 * RS, z - 936 * RS);
                Item("SCP-1123", "1123", x + 832 * RS, y + 166 * RS, z + 784 * RS);
                Item("Leaflet", "paper", x - 816 * RS, y + 704 * RS, z + 888 * RS);
                Item("Gas Mask", "gasmask", x + 457 * RS, y + 150 * RS, z + 960 * RS);
                d = Door(r.Zone, x + 832 * RS, 0, z + 367 * RS, 0, false, 0, 3);
                BtnPos(d, 0, x + 956 * RS, d.ButtonPos[0].Y, z + 352 * RS);
                BtnPos(d, 1, x + 713 * RS, d.ButtonPos[1].Y, z + 384 * RS);
                d.HasObj2 = false;
                d = Door(r.Zone, x + 280 * RS, 0, z - 607 * RS, 90, false, 0);
                d = Door(r.Zone, x + 280 * RS, 512 * RS, z - 607 * RS, 90, false, 0);
                NoButton(d, 1);
                r.RoomDoors[0] = d;
                Obj(3, x + 832 * RS, y + 166 * RS, z + 784 * RS);
                Obj(4, x - 648 * RS, y + 592 * RS, z + 692 * RS);  // where the memory starts
                Obj(5, x + 828 * RS, y + 592 * RS, z + 592 * RS);
                Obj(6, x - 76 * RS, y + 620 * RS, z + 744 * RS);   // the officer
                Obj(7, x - 640 * RS, y + 620 * RS, z - 864 * RS);
                Obj(8, x - 272 * RS, 512 * RS, z + 288 * RS);       // wooden door frames and doors
                Obj(9, x - 272 * RS, 512 * RS, z + (288 - 70) * RS);
                Obj(10, x - 272 * RS, 512 * RS, z + 736 * RS);
                Obj(11, x - 272 * RS, 512 * RS, z + (736 - 70) * RS);
                Obj(12, x - 592 * RS, 512 * RS, z - 704 * RS);
                Obj(13, x - (592 + 70) * RS, 512 * RS, z - 704 * RS);
                break;

            case "pocketdimension":
                Item("Burnt Note", "paper", x, 0.5f, z + 3.5f, parented: false);
                // Area meshes far from the hub: 8 = throne/trench/exit rooms, 11 = pillar room,
                // 12-16 = pillar-room spots (106 stands on 13-15, 16 is the way back).
                Obj(8, x, y, z + 32f);
                Obj(11, x, y, z + 64f);
                Obj(12, x, y + 200 * RS, z + 64f);
                Obj(13, x + 390 * RS, y + 200 * RS, z + 64f + 272 * RS);
                Obj(14, x + 838 * RS, y + 200 * RS, z + 64f - 551 * RS);
                Obj(15, x - 139 * RS, y + 200 * RS, z + 64f + 1201 * RS);
                Obj(16, x - 1238 * RS, y - 1664 * RS, z + 64f + 381 * RS);
                r.RoomDoors[0] = Door(0, x, 2048 * RS, z + 32f - 1024 * RS, 0, false);
                r.RoomDoors[1] = Door(0, x, 2048 * RS, z + 32f + 1024 * RS, 180, false);
                // the floor marks, multiplied onto the floor (EntityBlend 2, fullbright, no fog)
                DecalSize(Decal(18, x - 1536 * RS, 0.02f, z + 608 * RS + 32f, 90, 0, 0, multiply: true), Rnd(0.8f, 0.8f));
                for (int i = 1; i <= 8; i++)
                {
                    float angle = (i - 1) * (360f / 8f);
                    if (i < 6)
                        DecalSize(Decal(i + 7, x + MathF.Cos(angle * MathF.PI / 180f) * 512 * RS * 3, 0.02f, z + MathF.Sin(angle * MathF.PI / 180f) * 512 * RS * 3, 90, angle - 90, 0, multiply: true), Rnd(0.5f, 0.5f));
                }
                break;

            case "room3z3":
                break;

            case "room3tunnel":
                Obj(0, x - 190 * RS, 4 * RS, z + 190 * RS);
                break;

            case "room2toilets":
                Obj(0, x + 1040 * RS, 192 * RS, z);
                Obj(1, x + 1530 * RS, 0.5f, z + 512 * RS);
                Obj(2, x + 1535 * RS, y + 150 * RS, z + 512 * RS);
                break;

            case "room2pit":
                Obj(6, x + 640 * RS, 8 * RS, z - 896 * RS);
                Obj(7, x - 864 * RS, -400 * RS, z - 632 * RS);
                break;

            case "room2_4":
                Obj(6, x + 640 * RS, 8 * RS, z - 896 * RS);
                break;

            case "room2tesla":
            case "room2tesla_lcz":
            case "room2tesla_hcz":
                Obj(0, x - 114 * RS, 0, z);
                Obj(1, x + 114 * RS, 0, z);
                Obj(2, x, 0, z);
                Obj(3, x, 0.8f, z); // the beam sprite
                r.Waypoints.Add(new Vector3(x, y + 66 * RS, z + 292 * RS));
                r.Waypoints.Add(new Vector3(x, y + 66 * RS, z - 284 * RS));
                Obj(4, x - 32 * RS, 568 * RS, z); // warning light
                Obj(5, x, 0, z - 800 * RS);
                Obj(6, x, 0, z + 800 * RS);
                break;

            case "room1lifts":
                Obj(0, x + 96 * RS, y + 160 * RS, z + 64 * RS); // the two elevator call buttons
                Obj(1, x - 96 * RS, y + 160 * RS, z + 64 * RS);
                break;

            case "room2servers2":
                d = Door(r.Zone, x + 264 * RS, 0, z + 672 * RS, 270, false, 0, 3);
                BtnPos(d, 0, x + 224 * RS, d.ButtonPos[0].Y, z + 510 * RS);
                BtnPos(d, 1, x + 304 * RS, d.ButtonPos[1].Y, z + 840 * RS);
                Door(r.Zone, x - 512 * RS, -768 * RS, z - 336 * RS, 0, false, 0, 3);
                Door(r.Zone, x - 509 * RS, -768 * RS, z - 1037 * RS, 0, false, 0, 3);
                it = Item("Night Vision Goggles", "nvgoggles", x + 56.0154f * RS, y - 648 * RS, z + 749.638f * RS);
                it.State = 200;
                it.Yaw = r.Angle + Rand(245); // RotateEntity(collider, 0, r\angle + Rand(245), 0)
                // the server maintenance room behind the lower door (World/ServerBasement; Godot metres there, x/2, -z/2
                // here): spare parts on its bench, and waypoints so NPCs can go in
                Item("9V Battery", "bat", x - 3.03f, y - 2.53f, z - 5.25f);
                if (Rand(2) == 1) Item("9V Battery", "bat", x - 3.0f, y - 2.53f, z - 5.45f);
                if (Rand(3) == 1) Item("S-NAV 300 Navigator", "nav", x - 3.03f, y - 2.53f, z - 5.75f);
                else Item("Radio Transceiver", "radio", x - 3.03f, y - 2.53f, z - 5.75f);
                if (Rand(4) == 1) Item("Level 3 Key Card", "key3", x - 3.0f, y - 2.53f, z - 6.15f);
                foreach (float wz in new[] { 4.6f, 5.6f, 6.6f }) r.Waypoints.Add(new Vector3(x - 1.99f, y - 3.0f + 66 * RS, z - wz));
                break;

            case "room3pit":
                Obj(0, x + 704 * RS, 112 * RS, z - 416 * RS); // the duck / SCP-1048 spot
                break;

            case "tunnel2":
                Obj(0, x, 544 * RS, z + 512 * RS); Obj(1, x, 544 * RS, z - 512 * RS); // smoke vents
                break;

            case "room2pipes":
                Obj(0, x + 368 * RS, 0, z); Obj(1, x - 368 * RS, 0, z);
                Obj(2, x + 224 * RS - 0.005f, 192 * RS, z); Obj(3, x - 224 * RS + 0.005f, 192 * RS, z);
                break;

            case "room2gw":
            case "room2gw_b":
                if (r.Template.Name == "room2gw_b")
                {
                    Obj(2, x - 156.825f * RS, -37.3458f * RS, z + 121.364f * RS); // dead guard
                    Obj(0, x + 280 * RS, y + 345 * RS, z - 340 * RS);           // steam leak
                    DecalSize(Decal(3, x - 156.825f * RS, -37.3458f * RS, z + 121.364f * RS, 90, Rnd(360), 0), 0.5f);
                }
                r.RoomDoors[0] = d = Door(r.Zone, x + 336 * RS, 0, z - 382 * RS, 0, false, 0);
                BtnPos(d, 0, x + 580.822f * RS, d.ButtonPos[0].Y, z - 606.679f * RS);
                BtnPos(d, 1, x + 580.822f * RS, d.ButtonPos[1].Y, z - 606.679f * RS);
                d.Kind = 0; d.AutoClose = false; d.Open = true; d.Locked = true; d.MTFClose = false;
                r.RoomDoors[1] = d = Door(r.Zone, x + 336 * RS, 0, z + 462 * RS, 180, false, 0);
                BtnPos(d, 0, x + 580.822f * RS, d.ButtonPos[0].Y, z - 606.679f * RS);
                BtnPos(d, 1, x + 580.822f * RS, d.ButtonPos[1].Y, z - 606.679f * RS);
                d.Kind = 0; d.AutoClose = false; d.Open = true; d.Locked = true; d.MTFClose = false;
                if (r.Template.Name == "room2gw")
                {
                    Obj(0, x + 344 * RS, 128 * RS, z); // the decontamination trigger
                    bool bdTemp = _room2gwBrokenDoor && _room2gwX == x && _room2gwZ == z;
                    bool roll = Rand(1, 2) == 1; // Blitz And/Or evaluate every operand
                    if ((!_room2gwBrokenDoor && roll) || bdTemp)
                    {
                        _room2gwBrokenDoor = true; _room2gwX = x; _room2gwZ = z;
                        r.RoomDoors[1]!.HasObj2 = false;
                        r.Extra["brokenDoor"] = true;
                    }
                }
                break;

            case "room3gw":
                d = Door(r.Zone, x - 728 * RS, 0, z - 458 * RS, 0, false, 0, 3);
                d.AutoClose = false; d.Open = false; d.Locked = false;
                d = Door(r.Zone, x - 223 * RS, 0, z - 736 * RS, -90, false, 0, 3);
                d.AutoClose = false; d.Open = false; d.Locked = false;
                r.RoomDoors[0] = d = Door(r.Zone, x - 459 * RS, 0, z + 339 * RS, 90, false, 0);
                BtnPos(d, 0, x + 580.822f * RS, d.ButtonPos[0].Y, z - 606.679f * RS);
                BtnPos(d, 1, x + 580.822f * RS, d.ButtonPos[1].Y, z - 606.679f * RS);
                d.Kind = 0; d.AutoClose = false; d.Open = true; d.Locked = true; d.MTFClose = false;
                r.RoomDoors[1] = d = Door(r.Zone, x + 385 * RS, 0, z + 339 * RS, 270, false, 0);
                BtnPos(d, 0, x + 580.822f * RS, d.ButtonPos[0].Y, z - 606.679f * RS);
                BtnPos(d, 1, x + 580.822f * RS, d.ButtonPos[1].Y, z - 606.679f * RS);
                d.Kind = 0; d.AutoClose = false; d.Open = true; d.Locked = true; d.MTFClose = false;
                d.HasObj2 = false;
                Obj(0, x - 48 * RS, 128 * RS, z + 320 * RS);
                break;

            case "room1162":
                Door(r.Zone, x + 248 * RS, 0, z - 736 * RS, 90, false, 0, 2);
                Obj(0, x + 1012 * RS, y + 128 * RS, z - 640 * RS); // the hole
                Item("Document SCP-1162", "paper", x + 863.227f * RS, y + 152 * RS, z - 953.231f * RS);
                break;

            case "room2scps2":
                Obj(0, x + 576 * RS, y + 160 * RS, z + 632 * RS); // Emily
                r.RoomDoors[0] = d = Door(r.Zone, x + 288 * RS, y, z + 576 * RS, 90, false, 0, 3);
                d.Open = false; d.Locked = true;
                Door(r.Zone, x + 777 * RS, y, z + 671 * RS, 90, false, 0, 4);
                Door(r.Zone, x + 556 * RS, y, z + 296 * RS, 0, false, 0, 3);
                Item("SCP-1499", "scp1499", x + 600 * RS, y + 176 * RS, z - 228 * RS);
                Item("Document SCP-1499", "paper", x + 840 * RS, y + 260 * RS, z + 224 * RS);
                Item("Document SCP-500", "paper", x + 1152 * RS, y + 224 * RS, z + 336 * RS);
                Item("Emily Ross' Badge", "badge", x + 364 * RS, y + 5 * RS, z + 716 * RS);
                break;

            case "room3offices":
                d = Door(r.Zone, x + 736 * RS, 0, z + 240 * RS, 0, false, 0, 3);
                BtnPos(d, 0, x + 892 * RS, d.ButtonPos[0].Y, z + 224 * RS);
                BtnPos(d, 1, x + 892 * RS, d.ButtonPos[1].Y, z + 255 * RS);
                d.HasObj2 = false;
                break;

            case "room2offices4":
                d = Door(0, x - 240 * RS, 0, z, 90, false);
                BtnPos(d, 0, x - 230 * RS, d.ButtonPos[0].Y, d.ButtonPos[0].Z);
                BtnPos(d, 1, x - 250 * RS, d.ButtonPos[1].Y, d.ButtonPos[1].Z);
                d.Open = false; d.AutoClose = false;
                Item("Sticky Note", "paper", x - 991 * RS, y - 242 * RS, z + 904 * RS);
                break;

            case "room2sl":
                r.RoomDoors[0] = d = Door(r.Zone, x + 480 * RS, y, z - 640 * RS, 90, false, 0, 3);
                d.AutoClose = false;
                BtnPos(d, 0, x + 576 * RS, d.ButtonPos[0].Y, z - 480 * RS);
                BtnRotate(d, 0, 270, false);
                r.RoomDoors[1] = d = Door(r.Zone, x + 544 * RS, y + 480 * RS, z + 256 * RS, 270, false, 0, 3);
                d.AutoClose = false; d.HasObj2 = false;
                d = Door(r.Zone, x + 1504 * RS, y + 480 * RS, z + 960 * RS, 0);
                d.AutoClose = false; d.Locked = true;
                // monitor wall: 0-2 (yaw 105), 3-5, 6, 8, 9-11 (yaw 90), 12-14 (yaw 75); 7 is 049's spawn
                for (int i = 0; i <= 2; i++) Obj(i, x - 207.94f * RS, y + (648 + 112 * i) * RS, z - 60.0686f * RS);
                for (int i = 3; i <= 5; i++) Obj(i, x - 231.489f * RS, y + (648 + 112 * (i - 3)) * RS, z + 95.7443f * RS);
                for (int i = 6; i <= 8; i += 2) Obj(i, x - 231.489f * RS, y + (648 + 112 * (i - 6)) * RS, z + 255.744f * RS);
                for (int i = 9; i <= 11; i++) Obj(i, x - 231.489f * RS, y + (648 + 112 * (i - 9)) * RS, z + 415.744f * RS);
                for (int i = 12; i <= 14; i++) Obj(i, x - 208.138f * RS, y + (648 + 112 * (i - 12)) * RS, z + 571.583f * RS);
                Obj(7, x, y + 100 * RS, z - 800 * RS);
                Obj(15, x + 700 * RS, y + 700 * RS, z + 256 * RS);
                Obj(16, x - 60 * RS, y + 700 * RS, z + 200 * RS);
                Obj(17, x - 48 * RS, y + 540 * RS, z + 656 * RS);
                // checkpoint lockdown lever (Levers[0])
                Obj(18, x - 49 * RS, y + 689 * RS, z + 912 * RS); Obj(19, x - 49 * RS, y + 689 * RS, z + 912 * RS);
                r.LeverSpecs.Add((19, 10, -180));
                Obj(22, x - 231.489f * RS, y + 760 * RS, z + 255.744f * RS); // the security camera's screen (sc\ScrObj)
                Obj(23, x - 159 * RS, y + 384 * RS, z - 929 * RS); // the security camera (angle 315, pitch 20)
                break;

            case "medibay":
                Item("First Aid Kit", "firstaid", x - 506 * RS, y + 192 * RS, z - 322 * RS);
                Item("Syringe", "syringe", x - 333 * RS, y + 100 * RS, z + 97.3f * RS);
                Item("Syringe", "syringe", x - 340 * RS, y + 100 * RS, z + 52.3f * RS);
                Item("Insulin Ampoule", "insulin081", x - 336 * RS, y + 100 * RS, z + 75f * RS);   // SCP-081's stage 1-2 treatment (with 081 in the map, 2026-12-17)
                r.RoomDoors[0] = Door(r.Zone, x - 264 * RS, y - 0 * RS, z + 640 * RS, 90, false, 0, 3);
                Obj(1, x - 762 * RS, y, z - 346 * RS);
                Obj(2, x - 762 * RS + 126 * RS, y, z - 346 * RS);
                Obj(3, x - 820 * RS, y, z - 318.399f * RS); // where SCP-008-1 lies
                break;

            case "room2cpit":
                d = Door(r.Zone, x - 256 * RS, 0, z - 752 * RS, 90, false, 2, 3);
                d.Locked = true; d.Open = false; d.AutoClose = false; d.MTFClose = false; d.DisableWaypoint = true;
                BtnPos(d, 0, x - 240 * RS, d.ButtonPos[0].Y, d.ButtonPos[0].Z);
                Item("Dr L's Note", "paper", x - 160 * RS, 32 * RS, z - 353 * RS);
                break;
        }
    }

    void Fill173(float x, float y, float z)
    {
        DoorInstance d;
        Obj(0, x + 40 * RS, 460 * RS, z + 1072 * RS);   // the balcony guard
        Obj(1, x - 80 * RS, 100 * RS, z + 526 * RS);    // the two Class-Ds' starting spots
        Obj(2, x - 128 * RS, 100 * RS, z + 320 * RS);
        Obj(3, x + 660 * RS, 100 * RS, z + 526 * RS);   // where they walk to
        Obj(4, x + 700 * RS, 100 * RS, z + 320 * RS);
        Obj(5, x + 1472 * RS, 100 * RS, z + 912 * RS);  // SCP-173
        r.RoomDoors[1] = d = Door(r.Zone, x + 288 * RS, 0, z + 384 * RS, 90, false, 1);
        d.AutoClose = false; d.Kind = 1; d.Open = false;
        NoButton(d, 0); NoButton(d, 1);
        DecalSize(Decal(Rand(4, 5), x + 1472 * RS, 0.002f, z + 912 * RS, 90, Rnd(360), 0), 1.2f); // at r\Objects[5]
        for (int xt = 0; xt <= 1; xt++)
            for (int zt = 0; zt <= 1; zt++)
            {
                int de = Decal(Rand(4, 6), x + 700 * RS + xt * 700 * RS + Rnd(-0.5f, 0.5f), Rnd(0.001f, 0.0018f), z + 600 * zt * RS + Rnd(-0.5f, 0.5f), 90, Rnd(360), 0);
                DecalSize(de, Rnd(0.5f, 0.8f));
                Rnd(0.8f, 1.0f); // de\Alpha, never applied with EntityAlpha
            }
        r.RoomDoors[2] = d = Door(r.Zone, x - 1008 * RS, 0, z - 688 * RS, 90, true, 0, 0, "", true);
        d.AutoClose = false; d.Open = false; d.Locked = true;
        NoButton(d, 0); NoButton(d, 1);
        r.RoomDoors[3] = d = Door(r.Zone, x - 2320 * RS, 0, z - 1248 * RS, 90, true);
        d.AutoClose = false; d.Open = true; d.Locked = true;
        r.RoomDoors[4] = d = Door(r.Zone, x - 4352 * RS, 0, z - 1248 * RS, 90, true);
        d.AutoClose = false; d.Open = true; d.Locked = true;
        r.RoomDoors[7] = d = Door(r.Zone, x - 3712 * RS, -385 * RS, z - 128 * RS, 0, true);
        d.AutoClose = false; d.Open = true;
        d = Door(r.Zone, x - 3712 * RS, -385 * RS, z - 2336 * RS, 0, false);
        d.Locked = true; d.DisableWaypoint = true;
        d = Door(r.Zone, x - 6864 * RS, 0, z - 1248 * RS, 90, true);
        d.AutoClose = false; d.Locked = true;
        d = Door(r.Zone, x - 5856 * RS, 0, z - 1504 * RS, 0, false);
        d.Locked = true; d.DisableWaypoint = true;
        d = Door(r.Zone, x - 2432 * RS, 0, z - 1000 * RS, 0, false);
        BtnPos(d, 0, x - 2592 * RS, d.ButtonPos[0].Y, z - 1016 * RS);
        BtnPos(d, 1, x - 2592 * RS, d.ButtonPos[0].Y, z - 984 * RS);
        d.Locked = true; d.DisableWaypoint = true;
        for (int zt = 0; zt <= 1; zt++)
        {
            d = Door(r.Zone, x - 5760 * RS, 0, z + (320 + 896 * zt) * RS, 0, false);
            d.Locked = true; d.DisableWaypoint = true;
            d = Door(r.Zone, x - 8288 * RS, 0, z + (320 + 896 * zt) * RS, 0, false);
            d.Locked = true;
            if (zt == 0) d.Open = true; else d.DisableWaypoint = true;
            for (int xt = 0; xt <= 2; xt++)
            {
                d = Door(r.Zone, x - (7424f - 512f * xt) * RS, 0, z + (1008f - 480f * zt) * RS, zt == 0 ? 180 : 0, false);
                d.Locked = true; d.HasObj2 = false; NoButton(d, 0); NoButton(d, 1); d.DisableWaypoint = true;
            }
            for (int xt = 0; xt <= 4; xt++)
            {
                d = Door(r.Zone, x - (5120f - 512f * xt) * RS, 0, z + (1008f - 480f * zt) * RS, zt == 0 ? 180 : 0, false);
                d.Locked = true; d.HasObj2 = false; NoButton(d, 0); NoButton(d, 1); d.DisableWaypoint = true;
                if (xt == 2 && zt == 1) r.RoomDoors[6] = d;
            }
        }
        Item("Class D Orientation Leaflet", "paper", x - (2914 + 1024) * RS, 170 * RS, z + 40 * RS, parented: false);
    }
}
