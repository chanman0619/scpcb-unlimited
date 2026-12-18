using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>SCP-093, second modelling pass (user 2026-12-18: "scp-093 starts outside its glass box. model this chamber and the
/// other worlds that 093 can take you to more"). The disc now lies on the case's felt (the table and the case base collide);
/// the chamber gets its harness locker, the mirror's cover, cable trays, intercoms and a clock; each world is dressed out,
/// and two dead ends are fixed: the green farmhouse hatch really leads down to the bunker (and the watchers are gone when you
/// come back up), and the red world's ring of walls has its doorway from the arrival mirror.</summary>
public sealed partial class Scp093
{
    /// <summary>The green world's hatch has been used: the field's watchers are gone.</summary>
    bool _greenDown;

    // wall-hung models sit 4 mm proud of the wall face (no coplanar backs)
    const float Proud = 0.004f;

    static float Face(Vector3 dir) => Mathf.RadToDeg(Mathf.Atan2(-dir.X, -dir.Z));   // yaw that turns a -z-facing model toward dir

    /// <summary>The case: its base is solid so the disc lies on the felt instead of dropping through to the floor.</summary>
    void CaseCollider()
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.3f, 0.064f, 0.3f) }, Position = CaseAt + new Vector3(0, 0.032f, 0) });
        Root.AddChild(body);
    }

    void DressChamber(float hw)
    {
        float back = Depth;
        float obsFace = ObsZ + WallT / 2;   // the partition's chamber-side face
        // spare harnesses on the back wall, left of the case, and the mirror's grey cover folded by the tape square
        Model("harnesslocker093", new Vector3(-4.6f, 0, back - 0.25f - Proud), 0);
        Model("tarp093", new Vector3(-2.3f, 0, 13.7f), 20);
        // cable trays under the ceiling along the back wall (the camera, lights and winch feeds)
        foreach (float x in new[] { -1.6f, 1.6f }) Model("tray093", new Vector3(x, H - 0.002f, back - 0.8f), 0);
        // intercoms either side of the partition, a clock over the observation desk
        Model("intercom093", new Vector3(5.8f, 1.5f, obsFace + Proud), 180);
        Model("intercom093", new Vector3(0.1f, 1.45f, ObsZ - WallT / 2 - Proud), 0);
        Model("clock093", new Vector3(-3f, 2.55f, WallT + Proud), 180);   // the module front wall stands at z WallT
        // the observation desk: a keyboard by the monitor, box files
        Kit.Prop("GFX\\map\\Props\\keyboard.x", new Vector3(-3.4f, 0.78f, ObsZ - 0.85f), 180, 1f, false);
        Kit.Prop("GFX\\map\\Props\\boxfile_a.x", new Vector3(-2.95f, 0.78f, ObsZ - 0.45f), 175, 1f, false);   // on the desk (x -3.8..-2.2), between the monitor and the papers
        WallMount(Kit.Plate("NO REFLECTIVE ITEMS\nPAST THIS POINT\nWATCHES - BADGES - PHONES", new Vector3(5.8f, 2.15f, obsFace + Proud), 0, 0.55f, AnnexPlates.Style.Caution), "093 reflective");
    }

    // ------------------------------------------------------------------ blue: the dying landscape, the tunnel, the shelter

    void DetailBlue(float cx)
    {
        var rng = new System.Random(9301);
        // low grey hills against the walls, so the rock walls read as rising ground
        foreach (var (x, z, s) in new[] { (-10.5f, 2f, 1.2f), (-11f, 7.5f, 1.4f), (10.8f, 11.2f, 1.1f), (-9.2f, 11.8f, 1.0f), (11f, 3f, 1.3f), (4.5f, 12.2f, 0.9f) })
            Model("mound093", new Vector3(cx + x, Y0, z), rng.Next(0, 359), false, s);
        Model("deadtree093", new Vector3(cx - 3.5f, Y0, 6.5f), 40);
        Model("deadtree093", new Vector3(cx - 9.5f, Y0, 10f), 200);
        // a dead power line: two poles, a sagging wire
        var p1 = new Vector3(cx + 4.5f, Y0, 5.5f); var p2 = new Vector3(cx - 7.5f, Y0, 2.2f);
        Model("pole093", p1, 75, true); Model("pole093", p2, 75, true);
        var wire = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.7f);
        var a = p1 + new Vector3(0, 7.43f, 0); var b = p2 + new Vector3(0, 7.43f, 0);
        for (int k = 0; k < 6; k++)   // six straight spans dipping to a 1.2 m sag
        {
            float t0 = k / 6f, t1 = (k + 1) / 6f;
            var q0 = a.Lerp(b, t0) + Vector3.Down * 4.8f * t0 * (1 - t0);
            var q1 = a.Lerp(b, t1) + Vector3.Down * 4.8f * t1 * (1 - t1);
            Seg(q0, q1, 0.008f, wire);
        }
        Model("car093", new Vector3(cx - 7f, Y0, 7.6f), 30, true);
        foreach (var (x, z) in new[] { (3f, 2.6f), (-2f, 10.2f), (5.5f, 9.8f), (-6f, 5f), (8.2f, 5.2f) }) Model("rock093", new Vector3(cx + x, Y0, z), rng.Next(0, 359), true);
        for (int k = 0; k < 46; k++)
        {
            float x = (float)rng.NextDouble() * 22 - 11, z = 1.2f + (float)rng.NextDouble() * 11.4f;
            if (Mathf.Abs(x) < 1.4f) continue;   // the path from the mirror to the hole stays clear
            Model("tuft093", new Vector3(cx + x, Y0, z), rng.Next(0, 359));
        }
        // the ladder standing up out of the hole
        Model("ladder093", new Vector3(cx, Y0 - 1.6f, 11.9f), 0);
        // the tunnel: timber frames, a bulb on its flex
        foreach (float z in new[] { 13.6f, 14.6f, 15.6f, 16.5f }) Model("timber093", new Vector3(cx, Y0, z), 0);
        Model("bulb093", new Vector3(cx, Y0 + 2.4f - 0.002f, 15.1f), 0);
        Kit.Light(new Vector3(cx, Y0 + 1.65f, 15.1f), new Color(1f, 0.8f, 0.55f), 0.5f, 4, false, false);
        // the shelter: a shelf of tins and boxes, a table and chair, a slop bucket, tally marks scratched in the wall
        Model("cans093", new Vector3(cx + 6f - 0.21f - Proud, Y0, 20f), 90, true);
        for (int k = 0; k < 5; k++) Model("cereal093", new Vector3(cx + 4.6f + (k % 3) * 0.22f, Y0 + (k / 3) * 0.302f, 23.6f), (k * 7) % 11);
        Model("woodtable093", new Vector3(cx - 1.5f, Y0, 20.4f), 0, true);
        Model("woodchair093", new Vector3(cx - 1.5f, Y0, 19.6f), 180, true);
        AnnexMesh.Cyl(Root, new Vector3(cx + 5f, Y0 + 0.2f, 17.7f), 0.18f, 0.4f, AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.5f), null, 14, 0.2f);
        var scratch = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.12f), 1f);
        for (int g = 0; g < 9; g++)
        {
            float z0 = 18.2f + (g % 5) * 0.35f, y0 = 1.25f + (g / 5) * 0.4f;
            for (int k = 0; k < 4; k++) Kit.Box(new Vector3(cx - 6f + 0.002f + Proud, Y0 + y0, z0 + k * 0.05f), new Vector3(0.004f, 0.25f, 0.012f), scratch, 1, false);
            Kit.Box(new Vector3(cx - 6f + 0.004f + Proud, Y0 + y0, z0 + 0.075f), new Vector3(0.004f, 0.3f, 0.012f), scratch, 1, false, null, 0).RotationDegrees = new Vector3(55, 0, 0);
        }
    }

    /// <summary>A straight thin rod between two local points.</summary>
    void Seg(Vector3 from, Vector3 to, float r, Material mat)
    {
        var mi = AnnexMesh.Cyl(Root, (from + to) / 2, r, from.DistanceTo(to), mat, null, 6);
        var dir = (to - from).Normalized();
        var axis = Vector3.Up.Cross(dir);
        if (axis.LengthSquared() > 1e-6f) mi.Basis = new Basis(axis.Normalized(), Vector3.Up.AngleTo(dir));
    }

    // ------------------------------------------------------------------ green: the farm, the hatch, the 1950s bunker

    void DetailGreen(float cx)
    {
        // the field: split-rail fences either side of the track, rows of dry corn, a well, a water tower, a couple of live trees
        foreach (float x in new[] { -9.5f, -6.5f, -3.5f, 3.5f, 6.5f, 9.5f }) Model("fence093", new Vector3(cx + x, Y0, 6.6f), 0, true);
        for (int k = 0; k < 5; k++) { Model("corn093", new Vector3(cx - 9.6f, Y0, 17.5f + k), 0); Model("corn093", new Vector3(cx + 9.9f, Y0, 17.5f + k), 0); }
        Model("well093", new Vector3(cx - 8f, Y0, 11f), 0, true);
        Model("watertank093", new Vector3(cx + 9.4f, Y0, 11.5f), 10, true);
        var leaf = AnnexMesh.Solid(new Color(0.22f, 0.4f, 0.18f), 1f);
        var bark = AnnexMesh.Solid(new Color(0.3f, 0.22f, 0.15f), 0.95f);
        foreach (var (x, z) in new[] { (-10.6f, 14.6f), (10.4f, 22.6f), (-3f, 22.9f) })
        {
            AnnexMesh.Cyl(Root, new Vector3(cx + x, Y0 + 1.6f, z), 0.2f, 3.2f, bark, null, 10, 0.14f);
            var placed = new System.Collections.Generic.List<(Vector3, float)>();
            foreach (var (dx, dy, dz, r) in new[] { (0f, 3.6f, 0f, 1.4f), (0.8f, 3.2f, 0.4f, 1.0f), (-0.7f, 3.3f, -0.5f, 1.1f), (0.1f, 4.4f, 0.2f, 0.9f) })
                AnnexMesh.Leaf(Root, placed, new Vector3(cx + x + dx, Y0 + dy, z + dz), r, leaf);
        }
        // the farmhouse: stove, table and chairs with the radio, a bed
        Model("stove093", new Vector3(cx - 3.8f, Y0, 14.6f), 0, true);
        Model("woodtable093", new Vector3(cx - 1.2f, Y0, 11f), 0, true);
        Model("woodchair093", new Vector3(cx - 1.2f, Y0, 10.2f), 180, true);
        Model("woodchair093", new Vector3(cx - 1.2f, Y0, 11.8f), 0, true);
        Model("radio093", new Vector3(cx - 0.8f, Y0 + 0.787f, 11.1f), 180);
        Model("bed", new Vector3(cx - 4f, Y0, 9.8f), 90, true);
        // the hatch is the way down: the bunker's ladder brings you back up
        Click(new Vector3(cx + 3, Y0 + 0.2f, 13.5f), 1.6f, () =>
        {
            Sfx.Play3D(Player, "SFX\\Interact\\LeverFlip.ogg", 5);
            Player.Teleport(W(new Vector3(cx + 3, Y0, 16.0f)), Root.GlobalRotation.Y + Mathf.Pi);
            if (!_greenDown)
            {
                _greenDown = true;
                foreach (var (n, w) in _watchers) if (w == 1 && GodotObject.IsInstanceValid(n)) n.Visible = false;
            }
            Say("You heave the hatch up and climb down a cold steel ladder into the dark.", 3);
        });
        Model("ladder093", new Vector3(cx + 3, Y0, 15.2f + 0.035f), 0);   // against the shaft's back wall
        Click(new Vector3(cx + 3, Y0 + 1.4f, 15.35f), 1.6f, () =>
        {
            Player.Teleport(W(new Vector3(cx + 3, Y0, 12.4f)), Root.GlobalRotation.Y);
            Say(_greenDown ? "You climb back up into the farmhouse. Through the window the field is empty - no one is standing in it any more." : "You climb back up into the farmhouse.", 4);
        });
        // the bunker: bunks, tins, water drums, a fallout-shelter notice
        Model("bunk093", new Vector3(cx - 4.5f, Y0, 19.0f), 0, true);
        Model("bunk093", new Vector3(cx + 4.45f, Y0, 21.4f), 0, true);
        Model("cans093", new Vector3(cx + 3.6f, Y0, 23.5f - 0.21f - Proud), 0, true);
        var drum = AnnexMesh.Solid(new Color(0.25f, 0.3f, 0.2f), 0.6f, 0.3f);
        foreach (var (x, z) in new[] { (-4.4f, 22.9f), (-3.75f, 22.95f) }) Kit.Cylinder(new Vector3(cx + x, Y0 + 0.45f, z), 0.29f, 0.9f, drum);
        WallMount(Kit.Plate("FALLOUT SHELTER\nCAPACITY 6 PERSONS\nWATER 1 GAL PER PERSON PER DAY", new Vector3(cx - 5 + Proud, Y0 + 1.8f, 21.6f), 90, 0.7f, AnnexPlates.Style.White), "093 shelter");
        Model("bulb093", new Vector3(cx, Y0 + 2.6f - 0.002f, 20.2f), 0);
    }

    // ------------------------------------------------------------------ violet: the empty city, floor 74

    void DetailViolet(float cx)
    {
        // street lamps down both pavements, a dim violet glow under each
        foreach (var (x, z) in new[] { (-5.5f, 3f), (5.5f, 3f), (-5.5f, 10.4f), (5.5f, 10.6f), (-5.5f, 19.5f) })
        {
            float yaw = x < 0 ? -90 : 90;
            Model("streetlamp093", new Vector3(cx + x, Y0, z), yaw, true);
            Kit.Light(new Vector3(cx + x + (x < 0 ? 0.9f : -0.9f), Y0 + 4.1f, z), new Color(0.75f, 0.6f, 1f), 0.6f, 7, false, false);
        }
        Model("car093", new Vector3(cx - 3.5f, Y0, 6f), 5, true);
        Model("car093", new Vector3(cx + 1.8f, Y0, 12.5f), 172, true);
        Model("hydrant093", new Vector3(cx - 5.8f, Y0, 7.5f), 0, true);
        Model("parkbench093", new Vector3(cx - 5.6f, Y0, 16.2f), -90, true);
        Model("planter093", new Vector3(cx + 5.2f, Y0, 8.1f), 0, true);
        // window grids on the tower faces along the street, a few faintly lit
        var dark = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.08f), 0.2f, 0.3f);
        var lit = AnnexMesh.Solid(new Color(0.45f, 0.35f, 0.6f), 0.3f, 0, 0.6f);
        var rng = new System.Random(9302);
        void Windows(float faceX, float sign, float z0, float z1)
        {
            for (float y = 1.6f; y < 8.2f; y += 1.7f)
                for (float z = z0; z <= z1 + 0.01f; z += 1.4f)
                    Kit.Box(new Vector3(cx + faceX + sign * (0.002f + Proud), Y0 + y, z), new Vector3(0.004f, 1.0f, 0.8f), rng.NextDouble() < 0.12 ? lit : dark, 1, false);
        }
        Windows(-6.5f, 1, 3.8f, 8.0f);
        Windows(6.5f, -1, 3.8f, 8.0f);
        Windows(-6.5f, 1, 14.8f, 21.0f);
        // floor 74: lift doors, an eye chart, the medicine cabinet, the couch, the doctor's chair, a plant
        Model("elevator093", new Vector3(cx + 6.5f, Y0, 14f + Proud), 180);
        WallMount(Kit.Plate("E\nF P\nT O Z\nL P E D\nP E C F D\nE D F C Z P", new Vector3(cx + 9.4f, Y0 + 1.5f, 14f + Proud), 0, 0.4f, AnnexPlates.Style.White), "093 eye chart");
        Model("medcab093", new Vector3(cx + 11.5f - Proud, Y0 + 1.2f, 19.6f), 90);
        Model("exambed093", new Vector3(cx + 10.6f, Y0, 18.6f), 0, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(cx + 9f, Y0, 23.2f), 180);
        Model("planter093", new Vector3(cx + 4.9f, Y0, 22.8f), 0, true, 0.7f);
    }

    // ------------------------------------------------------------------ yellow: floor -115

    void DetailYellow(float cx)
    {
        for (int r = 0; r < 4; r++) for (int c = 0; c < 5; c++)
        {
            float x = cx - 9 + c * 4.2f, z = 5 + r * 4.2f;
            if (c == 2 && r == 0) continue;
            // each cubicle: chair, an old monitor and keyboard, box files; one in three abandoned mid-task (the chair pushed back)
            bool left = (r * 5 + c) % 3 == 0;
            Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(x + (left ? 0.3f : 0), Y0, z + (left ? 1.6f : 1.15f)), left ? 25 : 0);
            Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(x - 0.2f, Y0 + 0.78f, z + 0.3f), 0, 1f, false);
            Kit.Prop("GFX\\map\\Props\\keyboard.x", new Vector3(x - 0.2f, Y0 + 0.78f, z + 0.62f), 0, 1f, false);
            if ((r + c) % 2 == 0) Kit.Prop("GFX\\map\\Props\\boxfile_a.x", new Vector3(x + 0.5f, Y0 + 0.78f, z + 0.3f), 5, 1f, false);
        }
        // filing along the back wall, the stairwell door down to -116, exit signs, a clock that has stopped
        foreach (float x in new[] { -10.4f, -9.6f, -8.8f, 1.2f, 2.0f }) Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(cx + x, Y0, 24f - 0.3f), 0);
        Kit.Box(new Vector3(cx - 4.5f, Y0 + 1.05f, 24f - 0.002f - Proud), new Vector3(1.0f, 2.1f, 0.004f), AnnexMesh.Solid(new Color(0.42f, 0.4f, 0.32f), 0.7f, 0.2f), 1, false);
        WallMount(Kit.Plate("STAIRS\nFLOOR -116  v", new Vector3(cx - 4.5f, Y0 + 2.45f, 24f - Proud), 180, 0.5f, AnnexPlates.Style.White), "093 -116");
        Model("exit093", new Vector3(cx - 4.5f, Y0 + 2.85f, 24f - Proud), 0);
        Model("exit093", new Vector3(cx - 12f + Proud, Y0 + 2.6f, 12f), -90);
        Model("clock093", new Vector3(cx + 4f, Y0 + 2.4f, Proud), 180);
        Model("cooler086", new Vector3(cx + 11.4f, Y0, 1.0f), 90, true);
    }

    // ------------------------------------------------------------------ red: the round room

    void DetailRed(float cx)
    {
        var red = AnnexMesh.Solid(new Color(0.35f, 0.06f, 0.05f), 0.8f);
        // the outer walls round the slab (nothing to walk off), and a frame round the ring's doorway from the mirror
        Kit.Wall(new Vector3(cx - 11, Y0, 0), new Vector3(cx + 11, Y0, 0), 4, red);
        Kit.Wall(new Vector3(cx + 11, Y0, 0), new Vector3(cx + 11, Y0, 24), 4, red);
        Kit.Wall(new Vector3(cx + 11, Y0, 24), new Vector3(cx - 11, Y0, 24), 4, red);
        Kit.Wall(new Vector3(cx - 11, Y0, 24), new Vector3(cx - 11, Y0, 0), 4, red);
        var frame = AnnexMesh.Solid(new Color(0.15f, 0.03f, 0.03f), 0.6f, 0.3f);
        foreach (float x in new[] { -1.45f, 1.45f }) Kit.Box(new Vector3(cx + x, Y0 + 1.4f, 2.5f), new Vector3(0.2f, 2.8f, 0.42f), frame);
        Kit.Box(new Vector3(cx, Y0 + 2.9f, 2.5f), new Vector3(3.1f, 0.2f, 0.42f), frame);
        // six old computers in a ring round the console, cables running in to it across the floor
        var cable = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.7f);
        var centre = new Vector3(cx, Y0, 12);
        for (int k = 0; k < 6; k++)
        {
            float a = Mathf.Pi / 6 + k * Mathf.Tau / 6;
            var at = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 5.5f;
            Model("crtdesk093", at, Face(centre - at), true);
            var from = at + (centre - at).Normalized() * 0.4f + Vector3.Up * 0.02f;
            Seg(from, centre + (at - centre).Normalized() * 0.62f + Vector3.Up * 0.02f, 0.015f, cable);
            Kit.Light(at + Vector3.Up * 1.0f + (centre - at).Normalized() * 0.4f, new Color(1f, 0.2f, 0.15f), 0.25f, 2.5f, false, false);
        }
        // copies of the disc littering the floor
        var disc = AnnexMesh.Solid(new Color(0.85f, 0.2f, 0.15f), 0.1f, 0.3f);
        var rng = new System.Random(9305);
        for (int k = 0; k < 34; k++)
        {
            float a = (float)rng.NextDouble() * Mathf.Tau, rr = 1.2f + (float)rng.NextDouble() * 7.4f;
            var p = centre + new Vector3(Mathf.Cos(a) * rr, 0.006f + (k % 3) * 0.003f, Mathf.Sin(a) * rr);
            if (p.DistanceTo(new Vector3(cx, Y0, 2.5f)) < 1.8f) continue;
            AnnexMesh.Cyl(Root, p, 0.075f, 0.008f, disc, new Vector3(0, rng.Next(0, 359), 0), 16);
        }
        // a ring of red lamps under the ceiling
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.Tau / 8;
            AnnexMesh.Cyl(Root, centre + new Vector3(Mathf.Cos(a) * 7f, 3.97f, Mathf.Sin(a) * 7f), 0.12f, 0.04f, AnnexMesh.Solid(new Color(1f, 0.2f, 0.12f), 0.3f, 0, 1.4f), null, 14);
        }
    }

    // ---------------------------------------------------------------- the inhabitants' poses (user 2026-12-18)

    /// <summary>A torso-giant hauling itself along: one arm reaches while the other drags, the body lurching with each pull.</summary>
    void GiantPose(Node3D n, float dt)
    {
        float ph = (float)(Time.GetTicksMsec() / 1000.0 * 1.4) + n.GetInstanceId() % 7;
        if (n.GetNodeOrNull<Node3D>("Arms/ArmL") is { } l) l.Rotation = new Vector3(0.22f * Mathf.Sin(ph), 0, 0.05f * Mathf.Sin(ph));
        if (n.GetNodeOrNull<Node3D>("Arms/ArmR") is { } r) r.Rotation = new Vector3(-0.22f * Mathf.Sin(ph), 0, 0.05f * Mathf.Sin(ph));
        if (n.GetNodeOrNull<Node3D>("Body") is { } b) { b.Position = new Vector3(0, 0.04f * Mathf.Abs(Mathf.Sin(ph)), 0); b.Rotation = new Vector3(0.04f * Mathf.Sin(ph * 2), 0, 0.05f * Mathf.Sin(ph)); }
        if (n.GetNodeOrNull<Node3D>("Body/Head") is { } h) h.Rotation = new Vector3(0, 0.15f * Mathf.Sin(ph * 0.5f), 0.1f * Mathf.Sin(ph * 0.7f));
    }

    /// <summary>A watcher: the body turns slowly to you, the head at once (as far as a neck can), and it breathes.</summary>
    void WatcherPose(Node3D n, Vector3 pg, float dt)
    {
        var d = pg - n.GlobalPosition; d.Y = 0;
        if (d.LengthSquared() < 0.01f) return;
        float want = Mathf.Atan2(-d.X, -d.Z), cur = n.GlobalRotation.Y;
        n.GlobalRotation = n.GlobalRotation with { Y = Mathf.LerpAngle(cur, want, Mathf.Min(1, dt * 0.6f)) };
        float t = (float)(Time.GetTicksMsec() / 1000.0) + n.GetInstanceId() % 11;
        if (n.GetNodeOrNull<Node3D>("Body") is { } b) b.Scale = new Vector3(1, 1 + 0.006f * Mathf.Sin(t * 1.3f), 1);
        if (n.GetNodeOrNull<Node3D>("Body/Head") is { } h)
        {
            float yaw = Mathf.Clamp(Mathf.AngleDifference(n.GlobalRotation.Y, want), -1.2f, 1.2f);
            float pitch = Mathf.Clamp(Mathf.Atan2(pg.Y + 1.5f - h.GlobalPosition.Y, Mathf.Sqrt(d.LengthSquared())), -0.5f, 0.5f);
            h.Rotation = new Vector3(pitch, yaw, 0.08f * Mathf.Sin(t * 0.4f));
        }
    }
}
