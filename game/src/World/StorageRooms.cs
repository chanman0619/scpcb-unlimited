using System.Collections.Generic;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Sim.Map;
using S = ScpcbD.Sim.Map.StorageRoomSpecs;

namespace ScpcbD.World;

/// <summary>
/// Builds the procedural storage rooms (Sim/Map/StorageRoomSpecs.cs; user 2026-12-11: "add more storage room types
/// like room2closets") as room prototypes Facility duplicates per placement, like a parsed .rmesh. Each is a
/// straight room through its 16 m cell, doors centred on both ends (CB's doors stand on the cell edges), a clear
/// aisle down the middle (x -1.2..1.2) for the player and NPCs, the storage along the walls. Matte CB textures,
/// no coplanar faces (things on things stand 2+ mm apart). Shelf decks sit where the specs' item spots are.
/// </summary>
public static class StorageRooms
{
    const float L = 7.8f;   // the end walls' inner faces (0.2 m thick to the cell edge)

    public static Node3D Build(string name)
    {
        if (name == Checkpoints.Lqz) return CheckpointRooms.BuildLqz();
        var root = new Node3D { Name = name }; bool low = SubLevelSpecs.IsControl(name); name = S.As(name);   // (a lower tram control room is built as the upper ones are)
        var kit = new AnnexKit(root) { Cage = name is S.Hazmat or S.Equip };
        float w = S.HalfW, h = S.Height(name);
        var (floor, wall, ceil) = name switch
        {
            S.Hazmat or S.Equip => (AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("metal3.jpg")),
            S.Archive => (AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg", new Color(0.85f, 0.82f, 0.75f)), AnnexKit.Mat("ceiling.jpg")),
            S.Armory1 or S.Armory2 or S.Armory3 => (AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg")),
            // the Super Heavy Zone's: bare metal (ShzSkin re-skins CB rooms the same way)
            S.ShzVault or S.ShzSupply => (AnnexKit.Mat("metal3.jpg", new Color(0.75f, 0.75f, 0.78f)), AnnexKit.Mat("metal3.jpg"), AnnexKit.Mat("metal3.jpg", new Color(0.6f, 0.6f, 0.62f))),
            S.TramControl + "1" or S.TramControl + "2" or S.TramControl + "3" => (AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.82f, 0.82f)), AnnexKit.Mat("ceiling.jpg")),
            S.Office106 => (AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg")),
            _ => (AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg")),
        };
        var open = new AnnexKit.Openings().Door(0, 0, Annex.Annex.DoorHoleW, Annex.Annex.DoorHoleH).Door(2, 0, Annex.Annex.DoorHoleW, Annex.Annex.DoorHoleH);
        kit.Room(-w, -L, w, L, 0, h, floor, wall, ceil, open);
        var rng = new System.Random(name.GetHashCode() & 0x7fffffff);
        switch (name)
        {
            case S.Racks: Racks(kit, rng, h); break;
            case S.Lockers: Lockers(kit, rng, h); break;
            case S.Hazmat: Hazmat(kit, rng, h); break;
            case S.Equip: Equip(kit, rng, h); break;
            case S.Archive: Archive(kit, rng, h); break;
            case S.Armory1: case S.Armory2: case S.Armory3: Armory(kit, rng, h); break;
            case S.ShzVault: Vault(kit, rng, h); break;
            case S.ShzSupply: Equip(kit, rng, h); break;   // the equipment store's fittings (same item spots), in SHZ metal
            case S.Office106: Office106(kit, rng, h); break;
            case S.TramControl + "1": case S.TramControl + "2": case S.TramControl + "3": TramControl(kit, name[^1] - '1', h); break;
        }
        // lamps down the aisle
        var lamp = name is S.Hazmat or S.Equip or S.ShzVault or S.ShzSupply ? new Color(0.95f, 0.97f, 1f) : new Color(1f, 0.96f, 0.9f);
        int li = 0;
        foreach (var z in new[] { -4.2f, 0f, 4.2f }) kit.Light(new Vector3(0, h - 0.15f, z), lamp, kit.Cage || S.IsShz(name) ? 1.4f : 0.75f, kit.Cage || S.IsShz(name) ? 10 : 8).Name = $"Omni_{li++}";   // LightStreamer streams "Omni*"
        if (S.IsArmory(name))   // the cage behind the partition gets its own two
            foreach (var z in new[] { -3.6f, 3.6f }) kit.Light(new Vector3(3.1f, h - 0.15f, z), lamp, 0.9f, 7).Name = $"Omni_{li++}";
        // what it is, over each door, facing in
        string title = name switch { S.Racks => "SUPPLY STORAGE", S.Lockers => "LOCKER ROOM", S.Hazmat => "HAZARDOUS MATERIALS", S.Equip => "EQUIPMENT STORE", S.Archive => "RECORDS ARCHIVE", S.ShzVault => "HIGH-VALUE VAULT", S.ShzSupply => "CONTAINMENT SUPPLY", S.Office106 => "SECURITY OFFICE", S.TramControl + "1" or S.TramControl + "2" or S.TramControl + "3" => low ? "LOWER TRAM LINE CONTROL" : "TRAM LINE CONTROL", _ => "SECURITY ARMORY" };
        var style = name is S.Hazmat or S.ShzSupply ? AnnexPlates.Style.Hazard : S.IsArmory(name) || name is S.ShzVault or S.Office106 ? AnnexPlates.Style.Danger : AnnexPlates.Style.Black;
        if (S.IsArmory(name))   // over the armory door itself, on the aisle side
            kit.Plate("ARMORY - LEVEL 4", new Vector3(S.ArmoryWallX - 0.006f, Annex.Annex.DoorHoleH + 0.35f, 0), -90, 1.7f, AnnexPlates.Style.Danger);
        kit.Plate(title, new Vector3(0, Annex.Annex.DoorHoleH + 0.42f, -L + 0.006f), 0, 1.9f, style);
        kit.Plate(title, new Vector3(0, Annex.Annex.DoorHoleH + 0.42f, L - 0.006f), 180, 1.9f, style);
        Merge(root);
        root.AddChild(new Node3D { Name = "Entities" });   // what code reading room markers expects (rmesh rooms have one)
        return root;
    }

    /// <summary>The armory: a Level 4 cage room along +x (x 1.7..4.5) behind a partition wall with a door
    /// (RoomFiller puts the real door in its hole) and two wired-glass windows showing what's inside; the
    /// aisle side a guard post. Steel benches against the back wall carry the stock (StorageRoomSpecs.ArmoryStock).</summary>
    static void Armory(AnnexKit kit, System.Random rng, float h)
    {
        float wx = S.ArmoryWallX, w = S.HalfW;
        var wall = AnnexKit.Mat("whitewall.jpg");
        var holes = new List<AnnexKit.Hole>
        {
            new(L - 5.2f - 1.4f, 2.8f, 1.15f, 2.05f, true),   // window, z -5.2 centre
            new(L - Annex.Annex.DoorHoleW / 2, Annex.Annex.DoorHoleW, 0, Annex.Annex.DoorHoleH),
            new(L + 5.2f - 1.4f, 2.8f, 1.15f, 2.05f, true),   // window, z +5.2 centre
        };
        kit.Wall(new Vector3(wx, 0, -L), new Vector3(wx, 0, L), h, wall, holes, S.ArmoryWallT, 2f, twoSided: true);
        // a dark-grey dado band on the aisle face, 2 mm proud
        var band = Paint(new Color(0.3f, 0.32f, 0.34f));
        foreach (var (z0, z1) in new[] { (-L, -Annex.Annex.DoorHoleW / 2 - 0.02f), (Annex.Annex.DoorHoleW / 2 + 0.02f, L) })
            kit.Box(new Vector3(wx - 0.003f, 0.55f, (z0 + z1) / 2), new Vector3(0.004f, 1.1f, z1 - z0 - 0.02f), band, 1f, false);
        // hazard stripes on the floor in front of the door
        var yel = AnnexKit.Flat(new Color(0.85f, 0.7f, 0.08f)); var blk = AnnexKit.Flat(new Color(0.06f, 0.06f, 0.06f));
        for (int i = 0; i < 8; i++)
            kit.Box(new Vector3(wx - 0.45f, 0.003f, -0.8f + i * 0.2f + 0.1f), new Vector3(0.7f, 0.004f, 0.18f), i % 2 == 0 ? yel : blk, 1f, false);

        var steel = Paint(Grey); var olive = Paint(new Color(0.36f, 0.4f, 0.26f)); var dark = Paint(new Color(0.22f, 0.23f, 0.25f));
        // inside: two steel benches against the back wall (tops 0.92), a shelf above (1.6), pegboard behind
        foreach (var (z0, z1) in new[] { (-6.6f, -1.6f), (1.6f, 6.0f) })
        {
            float zc = (z0 + z1) / 2, len = z1 - z0, bx = w - 0.6f;
            kit.Box(new Vector3(bx, 0.9f, zc), new Vector3(1.1f, 0.04f, len), steel, 1f, false);
            for (float z = z0 + 0.05f; z <= z1 - 0.04f; z += (len - 0.1f) / 2)
                foreach (float dx in new[] { -0.5f, 0.5f })
                    kit.Box(new Vector3(bx + dx, 0.44f, z), new Vector3(0.05f, 0.88f, 0.05f), steel, 1f, false);
            kit.Box(new Vector3(bx, 0.18f, zc), new Vector3(1.0f, 0.03f, len - 0.12f), steel, 1f, false);   // the low shelf
            kit.Collider(new Vector3(bx, 0.46f, zc), new Vector3(1.1f, 0.92f, len));
            kit.Box(new Vector3(w - 0.25f, 1.6f, zc), new Vector3(0.5f, 0.03f, len), steel, 1f, true);
            kit.Box(new Vector3(w - 0.012f, 1.75f, zc), new Vector3(0.02f, 1.3f, len), Paint(new Color(0.5f, 0.47f, 0.4f)), 1f, false);   // pegboard, 2 mm off the wall
        }
        // ammo crates: olive boxes stacked in the corners and under the benches
        foreach (var (cx, cz) in new[] { (2.3f, -7.3f), (2.9f, -7.3f), (2.3f, 7.3f), (2.9f, 7.3f) })
        {
            int n = 1 + rng.Next(3);
            for (int k = 0; k < n; k++)
            {
                kit.Box(new Vector3(cx, 0.15f + k * 0.302f, cz), new Vector3(0.55f, 0.3f, 0.36f), olive, 1f, false);
                kit.Box(new Vector3(cx, 0.15f + k * 0.302f, cz + 0.182f), new Vector3(0.2f, 0.06f, 0.004f), AnnexKit.Flat(new Color(0.85f, 0.75f, 0.2f)), 1f, false);   // the stencil tag
            }
            kit.Collider(new Vector3(cx, n * 0.15f, cz), new Vector3(0.55f, n * 0.3f, 0.36f));
        }
        for (float z = -6.2f; z < -2.0f; z += 0.9f)
            kit.Box(new Vector3(w - 0.6f, 0.35f, z), new Vector3(0.6f, 0.3f, 0.4f), olive, 1f, false);   // on the low shelf (top 0.195)
        // a vest rack: a steel frame with a rail, by the vest bench
        kit.Box(new Vector3(2.4f, 1.75f, 3.8f), new Vector3(0.03f, 0.03f, 2.4f), steel, 1f, false);
        foreach (float z in new[] { 2.6f, 5.0f }) kit.Box(new Vector3(2.4f, 0.875f, z), new Vector3(0.04f, 1.75f, 0.04f), steel, 1f, false);
        kit.Collider(new Vector3(2.4f, 0.875f, 3.8f), new Vector3(0.1f, 1.75f, 2.44f));
        // aisle side: the guard post (desk, chair box, steel cabinet) against the -x wall
        var wood = AnnexKit.Mat("wood.jpg");
        kit.Box(new Vector3(-w + 0.4f, 0.76f, -1.0f), new Vector3(0.75f, 0.04f, 1.6f), wood, 1f, false);
        foreach (var (dx, dz) in new[] { (-0.32f, -0.75f), (0.32f, -0.75f), (-0.32f, 0.75f), (0.32f, 0.75f) })
            kit.Box(new Vector3(-w + 0.4f + dx, 0.37f, -1.0f + dz), new Vector3(0.04f, 0.74f, 0.04f), steel, 1f, false);
        kit.Collider(new Vector3(-w + 0.4f, 0.39f, -1.0f), new Vector3(0.75f, 0.78f, 1.6f));
        kit.Box(new Vector3(-w + 0.3f, 1.0f, 2.2f), new Vector3(0.58f, 2.0f, 0.9f), dark, 1f, true);
        kit.Box(new Vector3(-w + 0.588f, 1.0f, 2.2f), new Vector3(0.004f, 1.9f, 0.02f), AnnexKit.Flat(new Color(0.05f, 0.05f, 0.05f)), 1f, false);
    }

    static StandardMaterial3D Paint(Color c) => AnnexKit.Mat("whitewall.jpg", c);   // metal3 is too dark to carry a paint colour
    static readonly Color Orange = new(1f, 0.58f, 0.18f), Grey = new(0.55f, 0.57f, 0.6f), Card = new(0.62f, 0.47f, 0.3f);

    /// <summary>True when p is within r of an item spot (keep those clear of dressing).</summary>
    static bool NearSpot(string name, Vector3 p, float r = 0.45f)
    {
        foreach (var s in S.Spots(name))
            if (new Vector2(s.X - p.X, s.Z - p.Z).Length() < r && Mathf.Abs(s.Y - p.Y) < 0.5f) return true;
        return false;
    }

    /// <summary>Cardboard boxes along a deck (x0..x1 deep, z0..z1 long, top y), random sizes, gaps between.</summary>
    static void Boxes(AnnexKit kit, System.Random rng, string room, float x0, float x1, float z0, float z1, float y, float maxH, StandardMaterial3D mat, float fill = 0.75f)
    {
        float z = z0 + 0.05f;
        while (z < z1 - 0.3f)
        {
            float len = 0.35f + (float)rng.NextDouble() * 0.45f;
            if (z + len > z1 - 0.03f) break;
            float hh = Mathf.Min(maxH, 0.25f + (float)rng.NextDouble() * 0.4f);
            float dep = Mathf.Min(x1 - x0 - 0.1f, 0.45f + (float)rng.NextDouble() * 0.5f);
            var c = new Vector3((x0 + x1) / 2, y + hh / 2 + 0.002f, z + len / 2);
            if (rng.NextDouble() < fill && !NearSpot(room, c, 0.5f + len / 2))
            {
                kit.Box(c, new Vector3(dep, hh, len), mat, 1f, false);
                // the tape across the top
                kit.Box(c + new Vector3(0, hh / 2 + 0.002f, 0), new Vector3(dep + 0.004f, 0.003f, 0.06f), AnnexKit.Flat(new Color(0.75f, 0.68f, 0.5f)), 1f, false);
            }
            z += len + 0.06f + (float)rng.NextDouble() * 0.12f;
        }
    }

    // ---------------------------------------------------------------- supply racks (LCZ)

    static void Racks(AnnexKit kit, System.Random rng, float h)
    {
        var orange = Paint(Orange); var deck = Paint(new Color(0.42f, 0.44f, 0.46f)); var card = AnnexKit.Mat("wood.jpg", Card);
        float[] levels = { 0.53f, 1.33f, 2.13f };   // beam tops; decks 3 cm on them, so items lie at 0.62 / 1.42
        foreach (int side in new[] { -1, 1 })
        {
            float xi = side * 2.9f, xo = side * 4.3f, x0 = Mathf.Min(xi, xo), x1 = Mathf.Max(xi, xo);
            float[] bays = { -6.6f, -2.2f, 2.2f, 6.6f };
            foreach (var z in bays)
                foreach (var x in new[] { xi, xo })
                    kit.Box(new Vector3(x, 1.5f, z), new Vector3(0.08f, 3f, 0.08f), orange, 1f, false);
            foreach (var y in levels)
            {
                foreach (var x in new[] { xi, xo })
                    kit.Box(new Vector3(x, y - 0.05f, 0), new Vector3(0.06f, 0.1f, 13.1f), orange, 1f, false);
                kit.Box(new Vector3((x0 + x1) / 2, y + 0.015f, 0), new Vector3(x1 - x0 - 0.1f, 0.03f, 13.1f), deck, 2f, true);   // solid: loot lies on it (it fell to the floor, user 2026-12-13)
                Boxes(kit, rng, S.Racks, x0 + 0.05f, x1 - 0.05f, -6.5f, 6.5f, y + 0.03f, 0.7f, card);
            }
            // pallets of boxes on the floor under the bottom deck
            for (float z = -6.2f; z < 6f; z += 1.5f)
            {
                if (rng.NextDouble() < 0.35) continue;
                var pc = new Vector3((x0 + x1) / 2, 0.07f, z + 0.6f);
                kit.Box(pc, new Vector3(1.1f, 0.14f, 1.1f), AnnexKit.Mat("wood.jpg"), 1f, false);
                kit.Box(pc + new Vector3(0, 0.07f + 0.17f, 0), new Vector3(0.95f, 0.34f, 0.95f), card, 1f, false);
            }
            kit.Volume(new Vector3((x0 + x1) / 2, 1.5f, 0), new Vector3(x1 - x0, 3f, 13.3f)); // open shelving: loot on it stays grabbable
        }
        // yellow aisle lines
        var yellow = AnnexKit.Flat(new Color(0.85f, 0.7f, 0.1f));
        foreach (var x in new[] { -2.6f, 2.6f }) kit.Box(new Vector3(x, 0.003f, 0), new Vector3(0.08f, 0.004f, 14.8f), yellow, 1f, false);
        // a rolling ladder at one rack
        var steel = Paint(Grey);
        float lz = 1.1f;
        foreach (var dz in new[] { -0.25f, 0.25f }) kit.Box(new Vector3(-2.55f, 1f, lz + dz), new Vector3(0.05f, 2f, 0.05f), steel, 1f, false);
        for (float y = 0.3f; y < 1.9f; y += 0.3f) kit.Box(new Vector3(-2.55f, y, lz), new Vector3(0.12f, 0.03f, 0.5f), steel, 1f, false);
    }

    // ---------------------------------------------------------------- locker room (LCZ)

    static void Lockers(AnnexKit kit, System.Random rng, float h)
    {
        var body = Paint(new Color(0.62f, 0.72f, 0.82f)); var door = Paint(new Color(0.7f, 0.8f, 0.9f)); var dark = AnnexKit.Flat(new Color(0.08f, 0.08f, 0.09f));
        foreach (int side in new[] { -1, 1 })
        {
            float xb = side * (S.HalfW - 0.25f);   // body centre (0.5 deep, against the wall)
            float face = side * (S.HalfW - 0.5f);  // its front face
            for (float z = -6.75f; z < 6.8f; z += 0.5f)
            {
                kit.Box(new Vector3(xb, 0.95f, z), new Vector3(0.48f, 1.9f, 0.48f), body, 1f, false);
                // the door, 3 mm proud, with three vent slits and a handle
                float fx = face - side * 0.003f;
                kit.Box(new Vector3(fx, 0.97f, z), new Vector3(0.004f, 1.78f, 0.42f), door, 1f, false);
                for (int k = 0; k < 3; k++) kit.Box(new Vector3(fx - side * 0.003f, 1.62f + k * 0.07f, z), new Vector3(0.003f, 0.025f, 0.26f), dark, 1f, false);
                kit.Box(new Vector3(fx - side * 0.02f, 1.0f, z + 0.15f), new Vector3(0.03f, 0.14f, 0.025f), Paint(Grey), 1f, false);
                if (rng.NextDouble() < 0.12)   // a name tag
                    kit.Box(new Vector3(fx - side * 0.003f, 1.4f, z), new Vector3(0.002f, 0.05f, 0.16f), AnnexKit.Flat(new Color(0.9f, 0.88f, 0.8f)), 1f, false);
            }
            kit.Collider(new Vector3(xb, 0.95f, 0), new Vector3(0.5f, 1.9f, 14f));
        }
        // benches either side of the aisle (tops at 0.45: items lie at 0.47)
        var wood = AnnexKit.Mat("wood.jpg"); var steel = Paint(Grey);
        foreach (var (x, z0, z1) in new[] { (-1.6f, -4.6f, 3.2f), (1.6f, -2.4f, 5.2f) })
        {
            float zc = (z0 + z1) / 2, len = z1 - z0;
            kit.Box(new Vector3(x, 0.425f, zc), new Vector3(0.36f, 0.05f, len), wood, 1f, false);
            for (float z = z0 + 0.3f; z <= z1 - 0.25f; z += (len - 0.6f) / 2)
                kit.Box(new Vector3(x, 0.2f, z), new Vector3(0.3f, 0.4f, 0.05f), steel, 1f, false);
            kit.Collider(new Vector3(x, 0.225f, zc), new Vector3(0.36f, 0.45f, len));
        }
    }

    // ---------------------------------------------------------------- hazardous materials (HCZ)

    static void Hazmat(AnnexKit kit, System.Random rng, float h)
    {
        var frame = Paint(new Color(0.75f, 0.68f, 0.15f)); var bar = Paint(new Color(0.5f, 0.5f, 0.48f));
        Color[] drum = { new(0.75f, 0.6f, 0.1f), new(0.15f, 0.3f, 0.6f), new(0.25f, 0.45f, 0.2f), new(0.55f, 0.15f, 0.1f) };
        // two mesh cages per side, drums inside
        foreach (int side in new[] { -1, 1 })
            foreach (var (z0, z1) in new[] { (-7.4f, -2.6f), (-2.2f, 3.2f) })
            {
                float xi = side * 2.6f, xo = side * 4.45f, x0 = Mathf.Min(xi, xo), x1 = Mathf.Max(xi, xo);
                float ch = 2.4f;
                foreach (var z in new[] { z0, z1 }) kit.Box(new Vector3(xi, ch / 2, z), new Vector3(0.07f, ch, 0.07f), frame, 1f, false);
                kit.Box(new Vector3(xi, ch, (z0 + z1) / 2), new Vector3(0.07f, 0.07f, z1 - z0), frame, 1f, false);
                kit.Box(new Vector3(xi, 0.04f, (z0 + z1) / 2), new Vector3(0.07f, 0.08f, z1 - z0), frame, 1f, false);
                for (float z = z0 + 0.12f; z < z1 - 0.05f; z += 0.12f) kit.Box(new Vector3(xi, ch / 2, z), new Vector3(0.012f, ch - 0.1f, 0.012f), bar, 1f, false);
                for (float y = 0.3f; y < ch - 0.1f; y += 0.3f) kit.Box(new Vector3(xi - side * 0.014f, y, (z0 + z1) / 2), new Vector3(0.012f, 0.012f, z1 - z0 - 0.08f), bar, 1f, false);
                // drums: two rows
                for (float z = z0 + 0.45f; z < z1 - 0.4f; z += 0.68f)
                    foreach (var x in new[] { side * 3.25f, side * 3.95f })
                    {
                        if (rng.NextDouble() < 0.18) continue;
                        var col = drum[rng.Next(drum.Length)];
                        kit.Cylinder(new Vector3(x, 0.45f, z), 0.29f, 0.88f, AnnexKit.Mat("metal3.jpg", col), false);
                        kit.Cylinder(new Vector3(x, 0.895f, z), 0.25f, 0.012f, AnnexKit.Mat("metal3.jpg", col.Darkened(0.35f)), false);
                    }
                kit.Collider(new Vector3((x0 + x1) / 2, ch / 2, (z0 + z1) / 2), new Vector3(x1 - x0, ch, z1 - z0));
            }
        // hazard stripes along the cage fronts
        var yel = AnnexKit.Flat(new Color(0.85f, 0.7f, 0.08f)); var blk = AnnexKit.Flat(new Color(0.06f, 0.06f, 0.06f));
        foreach (int side in new[] { -1, 1 })
            for (float z = -7.3f; z < 3.1f; z += 0.4f)
                kit.Box(new Vector3(side * 2.3f, 0.003f, z + 0.1f), new Vector3(0.3f, 0.004f, 0.2f), ((int)((z + 8) / 0.4f) % 2 == 0) ? yel : blk, 1f, false);
        // the steel bench by the far door (top 0.92) and the first-aid shelf
        var steel = Paint(Grey);
        kit.Box(new Vector3(3.7f, 0.9f, 5.25f), new Vector3(1.1f, 0.04f, 2.3f), steel, 1f, false);
        foreach (var (dx, dz) in new[] { (-0.5f, -1.1f), (0.5f, -1.1f), (-0.5f, 1.1f), (0.5f, 1.1f) })
            kit.Box(new Vector3(3.7f + dx, 0.44f, 5.25f + dz), new Vector3(0.05f, 0.88f, 0.05f), steel, 1f, false);
        kit.Collider(new Vector3(3.7f, 0.46f, 5.25f), new Vector3(1.1f, 0.92f, 2.3f));
        kit.Box(new Vector3(-4.12f, 1.29f, 5.6f), new Vector3(0.76f, 0.03f, 1.4f), steel, 1f, true);
        kit.Box(new Vector3(-4.48f, 1.65f, 5.6f), new Vector3(0.03f, 0.7f, 0.5f), AnnexKit.Flat(new Color(0.8f, 0.1f, 0.1f)), 1f, false);   // a first-aid sign board
        // the safety shower by the near door
        kit.Cylinder(new Vector3(-3.6f, 1.6f, -7.55f), 0.04f, 3.2f, AnnexKit.Mat("metal3.jpg", new Color(0.2f, 0.6f, 0.25f)), false);
        kit.Cylinder(new Vector3(-3.6f, 3.1f, -7.2f), 0.18f, 0.06f, AnnexKit.Mat("metal3.jpg", new Color(0.2f, 0.6f, 0.25f)), false);
    }

    // ---------------------------------------------------------------- equipment store (HCZ)

    static void Equip(AnnexKit kit, System.Random rng, float h)
    {
        var steel = Paint(Grey); var wood = AnnexKit.Mat("wood.jpg"); var red = Paint(new Color(0.6f, 0.1f, 0.08f));
        // workbench on the left wall (top 0.92), a vice and a toolbox clear of the item spots
        kit.Box(new Vector3(-3.6f, 0.9f, 0.3f), new Vector3(1.3f, 0.05f, 4.6f), wood, 1f, false);
        foreach (var (dx, dz) in new[] { (-0.55f, -2.2f), (0.55f, -2.2f), (-0.55f, 2.2f), (0.55f, 2.2f) })
            kit.Box(new Vector3(-3.6f + dx, 0.44f, 0.3f + dz), new Vector3(0.06f, 0.88f, 0.06f), steel, 1f, false);
        kit.Collider(new Vector3(-3.6f, 0.46f, 0.3f), new Vector3(1.3f, 0.92f, 4.6f));
        kit.Box(new Vector3(-3.4f, 1.02f, -1.9f), new Vector3(0.22f, 0.15f, 0.18f), steel, 1f, false);   // the vice
        kit.Box(new Vector3(-3.9f, 1.04f, 2.3f), new Vector3(0.3f, 0.2f, 0.55f), red, 1f, false);        // a toolbox
        // a pegboard over it
        kit.Box(new Vector3(-4.47f, 1.7f, 0.3f), new Vector3(0.02f, 1.1f, 3.6f), AnnexKit.Mat("wood.jpg", new Color(0.75f, 0.65f, 0.5f)), 1f, false);
        // parts shelving on the right wall (decks at 0.8, 1.5, 2.2)
        foreach (var (z0, z1) in new[] { (-5.6f, -2.6f), (2.0f, 5.0f) })
        {
            float zc = (z0 + z1) / 2;
            foreach (var z in new[] { z0, z1 }) foreach (var x in new[] { 3.15f, 4.35f })
                kit.Box(new Vector3(x, 1.25f, z), new Vector3(0.05f, 2.5f, 0.05f), steel, 1f, false);
            foreach (var y in new[] { 0.78f, 1.48f, 2.18f })
            {
                kit.Box(new Vector3(3.75f, y, zc), new Vector3(1.25f, 0.03f, z1 - z0 + 0.06f), steel, 1f, false);
                Boxes(kit, rng, S.Equip, 3.25f, 4.25f, z0 + 0.05f, z1 - 0.05f, y + 0.015f, 0.5f, Paint(new Color(0.3f, 0.35f, 0.3f)), 0.6f);
            }
            kit.Volume(new Vector3(3.75f, 1.25f, zc), new Vector3(1.25f, 2.5f, z1 - z0)); // open shelving: loot on it stays grabbable
        }
        // gas bottles chained by the near door
        Color[] gas = { new(0.2f, 0.25f, 0.6f), new(0.6f, 0.6f, 0.62f), new(0.15f, 0.15f, 0.15f) };
        for (int i = 0; i < 5; i++)
        {
            var p = new Vector3(-4.2f, 0.7f, -6.9f + i * 0.32f);
            kit.Cylinder(p, 0.12f, 1.4f, AnnexKit.Mat("metal3.jpg", gas[rng.Next(gas.Length)]), false);
            kit.Cylinder(p + new Vector3(0, 0.75f, 0), 0.04f, 0.1f, steel, false);
        }
        kit.Box(new Vector3(-4.36f, 1.1f, -6.26f), new Vector3(0.02f, 0.03f, 1.6f), steel, 1f, false);   // the chain rail
        kit.Collider(new Vector3(-4.2f, 0.7f, -6.26f), new Vector3(0.3f, 1.4f, 1.6f));
        // tool cage at the far end
        var bar = Paint(new Color(0.5f, 0.5f, 0.48f));
        float cz0 = 5.6f, cz1 = 7.7f;
        for (float x = 1.6f; x < 4.45f; x += 0.12f) kit.Box(new Vector3(x, 1.2f, cz0), new Vector3(0.012f, 2.4f, 0.012f), bar, 1f, false);
        kit.Box(new Vector3(3.03f, 2.4f, cz0), new Vector3(2.9f, 0.06f, 0.06f), steel, 1f, false);
        kit.Volume(new Vector3(3.03f, 1.2f, (cz0 + cz1) / 2), new Vector3(2.9f, 2.4f, cz1 - cz0)); // open shelving: loot on it stays grabbable
        Boxes(kit, rng, S.Equip, 2.2f, 4.3f, cz0 + 0.3f, cz1 - 0.1f, 0f, 0.6f, Paint(new Color(0.35f, 0.3f, 0.25f)), 0.8f);
    }

    // ---------------------------------------------------------------- Super Heavy Zone vault

    /// <summary>Deposit lockers floor to 2.4 m down both walls, a steel counter in front of each (tops 0.92, the item
    /// spots), the aisle clear down the middle.</summary>
    static void Vault(AnnexKit kit, System.Random rng, float h)
    {
        var steel = Paint(new Color(0.5f, 0.52f, 0.55f)); var dark = Paint(new Color(0.22f, 0.23f, 0.25f));
        var lockers = AnnexKit.Mat("metal3.jpg", new Color(0.62f, 0.64f, 0.68f));
        foreach (int side in new[] { -1, 1 })
        {
            // the locker wall: a block 0.6 deep, with the doors' seams as thin dark strips
            float xw = side * 4.2f;
            kit.Box(new Vector3(xw, 1.2f, 0), new Vector3(0.6f, 2.4f, 11.6f), lockers, 1f, true);
            for (float z = -5.6f; z <= 5.65f; z += 0.8f) kit.Box(new Vector3(xw - side * 0.305f, 1.2f, z), new Vector3(0.01f, 2.4f, 0.025f), dark, 1f, false);
            foreach (var y in new[] { 0.6f, 1.2f, 1.8f }) kit.Box(new Vector3(xw - side * 0.305f, y, 0), new Vector3(0.01f, 0.025f, 11.6f), dark, 1f, false);
            // the counter
            float xc = side * 2.55f;
            kit.Box(new Vector3(xc, 0.9f, 0), new Vector3(0.9f, 0.05f, 11.0f), steel, 1f, false);
            kit.Box(new Vector3(xc, 0.44f, 0), new Vector3(0.84f, 0.84f, 10.9f), dark, 1f, false);
            kit.Collider(new Vector3(xc, 0.46f, 0), new Vector3(0.9f, 0.92f, 11.0f));
        }
        // a strongbox or two on the counters, away from the item spots
        foreach (var (x, z) in new[] { (-2.6f, 0.4f), (2.5f, -1.2f), (2.6f, 2.6f) })
            if (rng.NextDouble() < 0.8) kit.Box(new Vector3(x, 1.06f, z), new Vector3(0.5f, 0.28f, 0.36f), dark, 1f, false);
    }

    // ---------------------------------------------------------------- the office in front of SCP-106's chamber

    /// <summary>A desk against each wall with a monitor (tops 0.78), filing cabinets, a chair at each desk, a notice
    /// board; the way through down the middle.</summary>
    /// <summary>A tram control room (user 2026-12-25), a through room like the others: along +x the control bay - the lever's
    /// cabinet in the middle (TramNetwork's), a sloped desk either side of it under the big line board - and along -x the
    /// relay racks and a workbench. A band in the zone's line colour (TramUi's) round the walls.</summary>
    static void TramControl(AnnexKit kit, int zone, float h)
    {
        float w = S.HalfW;
        var colours = new[] { new Color(0.95f, 0.78f, 0.15f), new Color(0.85f, 0.2f, 0.18f), new Color(0.25f, 0.55f, 0.95f) };
        var line = AnnexKit.Flat(colours[zone]); var dark = Paint(new Color(0.2f, 0.21f, 0.22f)); var steel = Paint(Grey); var black = AnnexKit.Flat(new Color(0.03f, 0.035f, 0.035f)); var pale = AnnexKit.Flat(new Color(0.8f, 0.8f, 0.76f));
        foreach (int s in new[] { -1, 1 })
            kit.Box(new Vector3(s * (w - 0.004f), 1.0f, 0), new Vector3(0.006f, 0.14f, 2 * L - 0.02f), line, 1f, false);
        // the desks: a cabinet, a sloped top with rows of switches and lamps
        foreach (int s in new[] { -1, 1 })
        {
            float z = s * 2.0f;
            kit.Box(new Vector3(w - 0.42f, 0.41f, z), new Vector3(0.8f, 0.82f, 2.4f), dark, 1f, false);
            kit.Collider(new Vector3(w - 0.42f, 0.47f, z), new Vector3(0.8f, 0.94f, 2.4f));
            for (int k = 0; k < 4; k++) kit.Box(new Vector3(w - 0.823f, 0.42f, z - 0.9f + k * 0.6f), new Vector3(0.006f, 0.6f, 0.5f), steel, 1f, false);
            // the top in three shallow steps up to the wall
            for (int k = 0; k < 3; k++)
            {
                kit.Box(new Vector3(w - 0.68f + k * 0.26f, 0.845f + k * 0.045f, z), new Vector3(0.258f, 0.05f + k * 0.09f, 2.4f), steel, 1f, false);
                for (int i = 0; i < 11; i++)
                    kit.Box(new Vector3(w - 0.68f + k * 0.26f, 0.877f + k * 0.09f, z - 1.05f + i * 0.21f), k == 2 ? new Vector3(0.05f, 0.016f, 0.05f) : new Vector3(0.09f, 0.014f, 0.1f),
                        k == 2 ? (i % 3 == 0 ? line : pale) : (i + k) % 4 == 0 ? line : black, 1f, false);
            }
            kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(w - 1.45f, 0, z + 0.2f), 90, 1f, false);
        }
        // the line board over them: three lines with their stops, a trunk joining them at one end
        float bx = w - 0.03f;
        kit.Box(new Vector3(bx, 2.3f, 0), new Vector3(0.05f, 1.5f, 6.4f), black, 1f, false);
        foreach (float y in new[] { 1.53f, 3.07f }) kit.Box(new Vector3(bx - 0.01f, y, 0), new Vector3(0.07f, 0.05f, 6.5f), steel, 1f, false);
        foreach (int s in new[] { -1, 1 }) kit.Box(new Vector3(bx - 0.01f, 2.3f, s * 3.225f), new Vector3(0.07f, 1.49f, 0.05f), steel, 1f, false);
        kit.Box(new Vector3(bx - 0.028f, 2.3f, -2.9f), new Vector3(0.006f, 0.9f, 0.04f), pale, 1f, false);
        for (int k = 0; k < 3; k++)
        {
            float y = 2.72f - k * 0.42f; var lc = AnnexKit.Flat(k == zone ? colours[k] : colours[k] * 0.55f);
            kit.Box(new Vector3(bx - 0.03f, y, -0.85f), new Vector3(0.008f, k == zone ? 0.06f : 0.035f, 4.1f), lc, 1f, false);
            for (int i = 0; i < 5; i++) kit.Box(new Vector3(bx - 0.036f, y, -2.4f + i * 0.78f), new Vector3(0.01f, 0.11f, 0.11f), pale, 1f, false);
        }
        // -x: the relay racks, cable trunking from them over the ceiling to the board
        for (int i = 0; i < 5; i++)
        {
            float z = -6.2f + i * 1.35f;
            kit.Box(new Vector3(-w + 0.36f, 1.1f, z), new Vector3(0.68f, 2.2f, 1.2f), dark, 1f, true);
            for (int k = 0; k < 6; k++)
            {
                kit.Box(new Vector3(-w + 0.703f, 0.4f + k * 0.3f, z), new Vector3(0.006f, 0.24f, 1.04f), steel, 1f, false);
                for (int j = 0; j < 6; j++) kit.Box(new Vector3(-w + 0.709f, 0.46f + k * 0.3f, z - 0.4f + j * 0.16f), new Vector3(0.006f, 0.035f, 0.035f), (i * 7 + k * 5 + j * 3) % 5 == 0 ? line : (i + k + j) % 3 == 0 ? pale : black, 1f, false);
            }
            kit.Box(new Vector3(-w + 0.36f, 2.2f + (h - 2.26f) / 2, z), new Vector3(0.14f, h - 2.26f, 0.14f), steel, 1f, false);
        }
        kit.Box(new Vector3(-w + 0.36f, h - 0.13f, -3.5f), new Vector3(0.4f, 0.12f, 6.6f), steel, 1f, false);
        kit.Box(new Vector3(0.08f, h - 0.13f, -2.2f), new Vector3(2 * w - 1.16f, 0.12f, 0.4f), steel, 1f, false);
        kit.Box(new Vector3(w - 0.25f, (h + 3.1f) / 2 - 0.03f, -2.2f), new Vector3(0.12f, h - 3.16f, 0.3f), steel, 1f, false);
        // the workbench (top 0.92): the loot lies here
        kit.Box(new Vector3(-w + 0.6f, 0.9f, 4.4f), new Vector3(1.1f, 0.04f, 3.4f), AnnexKit.Mat("wood.jpg"), 1f, false);
        foreach (float dx in new[] { -0.5f, 0.5f }) foreach (float dz in new[] { -1.62f, 1.62f })
            kit.Box(new Vector3(-w + 0.6f + dx, 0.44f, 4.4f + dz), new Vector3(0.06f, 0.88f, 0.06f), steel, 1f, false);
        kit.Collider(new Vector3(-w + 0.6f, 0.46f, 4.4f), new Vector3(1.1f, 0.92f, 3.4f));
        kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(w - 0.55f, 0, 5.4f), -90, 1f, true);
        kit.Plate("BOTH ZONES' LEVERS MUST BE THROWN\nBEFORE A CAR CAN CROSS BETWEEN THEM", new Vector3(-w + 0.006f, 1.75f, 4.4f), 90, 2.2f, AnnexPlates.Style.Caution);
    }

    static void Office106(AnnexKit kit, System.Random rng, float h)
    {
        var wood = AnnexKit.Mat("wood.jpg"); var steel = Paint(new Color(0.55f, 0.56f, 0.58f));
        foreach (var (x, z0, yaw) in new[] { (-3.55f, -2.0f, 90f), (3.55f, 2.4f, -90f) })
        {
            kit.Box(new Vector3(x, 0.76f, z0), new Vector3(1.2f, 0.04f, 3.2f), wood, 1f, false);
            foreach (var (dx, dz) in new[] { (-0.55f, -1.5f), (0.55f, -1.5f), (-0.55f, 1.5f), (0.55f, 1.5f) })
                kit.Box(new Vector3(x + dx, 0.37f, z0 + dz), new Vector3(0.05f, 0.74f, 0.05f), steel, 1f, false);
            kit.Collider(new Vector3(x, 0.39f, z0), new Vector3(1.2f, 0.78f, 3.2f));
            float sx = Mathf.Sign(x);
            kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(x + sx * 0.35f, 0.78f, z0 + 0.5f), yaw, 1f, false);
            kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(x - sx * 1.0f, 0, z0 + 0.3f), sx > 0 ? 90 : -90, 1f, false);
        }
        foreach (var z in new[] { 5.49f, 6.31f }) kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-3.95f, 0, z), 90, 1f, true);
        foreach (var z in new[] { -6.31f, -5.49f }) kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(3.95f, 0, z), -90, 1f, true);
        // the warning by the chamber end
        kit.Plate("SCP-106 - DO NOT ENTER WITHOUT AUTHORISATION", new Vector3(-4.49f, 1.9f, 3.6f), 90, 2.2f, AnnexPlates.Style.Danger);
    }

    // ---------------------------------------------------------------- records archive (EZ)

    static void Archive(AnnexKit kit, System.Random rng, float h)
    {
        var steel = Paint(new Color(0.62f, 0.63f, 0.6f));
        var boxA = AnnexKit.Mat("wood.jpg", new Color(0.72f, 0.66f, 0.55f)); var boxB = AnnexKit.Mat("metal3.jpg", new Color(0.3f, 0.38f, 0.5f));
        // tall shelving both walls, z -3.2..7.2 (decks 0.45, 1.05, 1.65, 2.25)
        foreach (int side in new[] { -1, 1 })
        {
            float xi = side * 2.95f, xo = side * 4.4f, x0 = Mathf.Min(xi, xo), x1 = Mathf.Max(xi, xo);
            for (float z = -3.2f; z <= 7.25f; z += 2.6125f)
                foreach (var x in new[] { xi, xo }) kit.Box(new Vector3(x, 1.25f, z), new Vector3(0.05f, 2.5f, 0.05f), steel, 1f, false);
            foreach (var y in new[] { 0.43f, 1.03f, 1.63f, 2.23f })
            {
                kit.Box(new Vector3((x0 + x1) / 2, y, 2f), new Vector3(x1 - x0, 0.03f, 10.45f), steel, 1f, true);   // solid: loot lies on it
                Boxes(kit, rng, S.Archive, x0 + 0.1f, x1 - 0.1f, -3.1f, 7.1f, y + 0.015f, 0.32f, rng.NextDouble() < 0.5 ? boxA : boxB, 0.85f);
            }
            kit.Volume(new Vector3((x0 + x1) / 2, 1.25f, 2f), new Vector3(x1 - x0, 2.5f, 10.5f)); // open shelving: loot on it stays grabbable
        }
        // the clerk's desk at the near end (top 0.78), a chair, a monitor and filing cabinets
        var wood = AnnexKit.Mat("wood.jpg");
        kit.Box(new Vector3(-3.3f, 0.76f, -5.7f), new Vector3(2.0f, 0.04f, 1.2f), wood, 1f, false);
        foreach (var (dx, dz) in new[] { (-0.95f, -0.55f), (0.95f, -0.55f), (-0.95f, 0.55f), (0.95f, 0.55f) })
            kit.Box(new Vector3(-3.3f + dx, 0.37f, -5.7f + dz), new Vector3(0.05f, 0.74f, 0.05f), steel, 1f, false);
        kit.Collider(new Vector3(-3.3f, 0.39f, -5.7f), new Vector3(2.0f, 0.78f, 1.2f));
        kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-4.0f, 0.78f, -5.85f), 90, 1f, false);
        kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-2.9f, 0, -4.6f), 180, 1f, false);
        foreach (var z in new[] { -7.41f, -6.59f })
            kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(3.9f, 0, z), -90, 1f, true);
    }

    // ---------------------------------------------------------------- merge

    /// <summary>Merges the room's static box meshes into one per material and vertex format (a room is a few
    /// thousand faces in a few hundred nodes otherwise; it's duplicated for every placement). Works on the
    /// prototype outside the scene tree, so transforms are accumulated by hand.</summary>
    internal static void Merge(Node3D root) => ScpcbD.Annex.AnnexMesh.MergeStatic(root, prune: true);   // the bake's fast arrays (load time 2026-12-19)
}
