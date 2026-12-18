using Godot;

namespace ScpcbD.Annex;

/// <summary>SCP-097, second pass (user 2026-12-18: "model scp-097's chamber and entities more. make sure wall plates are correct
/// in this room"). The figures are rigged (AnnexModels12.Figure097) and animated: a stomping, arm-waving dance in the ring, a
/// loping stride with arms reaching out when they hunt, a slow shamble back. The greenhouse gets its glazing bars and moonlit
/// roof panes, the dead saltwater sprinkler lines, overgrown potting benches, hanging grow lamps, runners climbing the walls;
/// the offices a desk lamp, a specimen jar, a spare sprayer rack and their door signs.</summary>
public sealed partial class Scp097
{
    static void Rig(Figure f)
    {
        f.Torso = f.N.GetNodeOrNull<Node3D>("Torso");
        f.Head = f.Torso?.GetNodeOrNull<Node3D>("Head");
        f.ArmL = f.Torso?.GetNodeOrNull<Node3D>("ArmL");
        f.ArmR = f.Torso?.GetNodeOrNull<Node3D>("ArmR");
        f.LegL = f.N.GetNodeOrNull<Node3D>("LegL");
        f.LegR = f.N.GetNodeOrNull<Node3D>("LegR");
    }

    /// <summary>Pose the limbs for this tick. Rotation about x: + swings a hanging limb forward (-z, the way it faces).</summary>
    static void Animate(Figure f, float moved)
    {
        if (f.Torso == null) return;
        if (f.Mode == FMode.Dance)
        {
            float t = f.Bob;
            // stomp, stomp: knees up in turn; arms raised high, waving out of step; the trunk sways and twists
            f.LegL!.Rotation = new Vector3(Mathf.Max(0, Mathf.Sin(t)) * 0.7f, 0, 0);
            f.LegR!.Rotation = new Vector3(Mathf.Max(0, Mathf.Sin(t + Mathf.Pi)) * 0.7f, 0, 0);
            f.ArmL!.Rotation = new Vector3(0.3f * Mathf.Sin(t * 0.5f), 0, -(2.2f + 0.5f * Mathf.Sin(t * 1.3f)));
            f.ArmR!.Rotation = new Vector3(0.3f * Mathf.Sin(t * 0.5f + 1), 0, 2.2f + 0.5f * Mathf.Sin(t * 1.3f + Mathf.Pi));
            f.Torso.Rotation = new Vector3(0, Mathf.Sin(t * 0.5f) * 0.4f, Mathf.Sin(t) * 0.15f);
            f.Head!.Rotation = new Vector3(Mathf.Sin(t * 2) * 0.25f, 0, Mathf.Sin(t) * 0.3f);
            return;
        }
        f.Phase += moved * (f.Mode == FMode.Return ? 3.4f : 2.6f);
        float s = Mathf.Sin(f.Phase), c = Mathf.Cos(f.Phase);
        float stride = f.Mode == FMode.Return ? 0.35f : 0.6f;
        f.LegL!.Rotation = new Vector3(s * stride, 0, 0);
        f.LegR!.Rotation = new Vector3(-s * stride, 0, 0);
        f.Torso.Rotation = new Vector3(0, s * 0.12f, c * 0.08f);
        switch (f.Mode)
        {
            case FMode.Hunt:   // arms out ahead, fingers grasping, the head jerking
                f.ArmL!.Rotation = new Vector3(1.3f - s * 0.25f, 0, -0.15f);
                f.ArmR!.Rotation = new Vector3(1.3f + s * 0.25f, 0, 0.15f);
                f.Head!.Rotation = new Vector3(Mathf.Sin(f.Phase * 3) * 0.15f, Mathf.Sin(f.Phase * 1.7f) * 0.3f, 0);
                break;
            case FMode.Flee:   // flailing
                f.ArmL!.Rotation = new Vector3(Mathf.Sin(f.Phase * 2.3f) * 1.2f, 0, -0.6f - Mathf.Abs(c) * 0.8f);
                f.ArmR!.Rotation = new Vector3(Mathf.Sin(f.Phase * 2.3f + 2) * 1.2f, 0, 0.6f + Mathf.Abs(s) * 0.8f);
                f.Head!.Rotation = new Vector3(-0.3f, Mathf.Sin(f.Phase * 4) * 0.5f, 0);
                break;
            default:           // shambling back, arms dangling and swinging
                f.ArmL!.Rotation = new Vector3(-s * 0.4f, 0, -0.1f);
                f.ArmR!.Rotation = new Vector3(s * 0.4f, 0, 0.1f);
                f.Head!.Rotation = new Vector3(0.35f, 0, c * 0.15f);
                break;
        }
    }

    void DressGreenhouse(float hw)
    {
        const float Proud = 0.004f;
        var steel = AnnexMesh.Solid(new Color(0.3f, 0.33f, 0.32f), 0.6f, 0.4f);
        float z0 = GreenZ + WallT / 2, z1 = BackZ - WallT / 2;
        // glazing bars under the roof and moonlit panes between them
        var pane = AnnexMesh.Solid(new Color(0.35f, 0.42f, 0.5f), 0.2f, 0, 0.18f);
        for (float z = GreenZ + 1.0f; z < BackZ - 0.5f; z += 2f)
            Kit.Box(new Vector3(0, H - 0.05f, z), new Vector3(Width - 0.02f, 0.08f, 0.06f), steel, 1f, false);
        foreach (float x in new[] { -4f, 0f, 4f }) Kit.Box(new Vector3(x, H - 0.13f, (z0 + z1) / 2), new Vector3(0.06f, 0.08f, z1 - z0 - 0.02f), steel, 1f, false);
        for (float z = GreenZ + 2.0f; z < BackZ - 1f; z += 4f)
            foreach (float x in new[] { -6f, -2f, 2f, 6f }) Kit.Box(new Vector3(x, H - 0.006f, z), new Vector3(3.6f, 0.004f, 1.8f), pane, 1f, false);
        // glazing columns down the side walls
        foreach (float s in new[] { -1f, 1f }) for (float z = GreenZ + 1.0f; z < BackZ - 0.5f; z += 2f)
            Kit.Box(new Vector3(s * (hw - 0.03f - Proud), H / 2, z), new Vector3(0.06f, H - 0.01f, 0.08f), steel, 1f, false);
        // the dead saltwater sprinkler lines along both walls, a rose every 2 m
        var pipe = AnnexMesh.Solid(new Color(0.55f, 0.5f, 0.42f), 0.5f, 0.5f);
        foreach (float s in new[] { -1f, 1f })
        {
            float x = s * (hw - 0.18f);
            AnnexMesh.Cyl(Root, new Vector3(x, 2.6f, (z0 + z1) / 2), 0.035f, z1 - z0 - 0.02f, pipe, new Vector3(90, 0, 0), 10);
            for (float z = GreenZ + 2f; z < BackZ - 0.5f; z += 2f)
            {
                AnnexMesh.Cyl(Root, new Vector3(x, 2.52f, z), 0.012f, 0.12f, pipe, null, 8);
                AnnexMesh.Cyl(Root, new Vector3(x, 2.45f, z), 0.04f, 0.03f, pipe, null, 12, 0.02f);
            }
        }
        // grow lamps hanging over the maze, dead
        var housing = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.2f), 0.6f, 0.3f);
        foreach (var (x, z) in new[] { (-4f, 7f), (4f, 7f), (-4f, 13f), (4f, 13f) })
        {
            foreach (float dx in new[] { -0.5f, 0.5f }) AnnexMesh.Cyl(Root, new Vector3(x + dx, H - 0.45f, z), 0.006f, 0.7f, steel, null, 6);
            Kit.Box(new Vector3(x, H - 0.85f, z), new Vector3(1.2f, 0.1f, 0.3f), housing, 1f, false);
            Kit.Box(new Vector3(x, H - 0.902f, z), new Vector3(1.1f, 0.004f, 0.24f), AnnexMesh.Solid(new Color(0.4f, 0.35f, 0.45f), 0.3f), 1f, false);
        }
        // overgrown potting benches in the side strips, pots knocked over
        var bench = AnnexMesh.Solid(new Color(0.38f, 0.28f, 0.18f), 0.85f);
        var rng = new System.Random(9707);
        foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { 7.0f, 13.0f })
        {
            float x = s * (hw - 0.3f - Proud - 0.02f);
            Kit.Box(new Vector3(x, 0.8f, z), new Vector3(0.5f, 0.04f, 1.6f), bench, 1f, true);
            foreach (float dz in new[] { -0.75f, 0.75f }) foreach (float dx in new[] { -0.2f, 0.2f }) Kit.Box(new Vector3(x + dx, 0.39f, z + dz), new Vector3(0.04f, 0.78f, 0.04f), bench, 1f, false);
            for (int k = 0; k < 3; k++) Model("pot046", new Vector3(x + (float)(rng.NextDouble() - 0.5) * 0.2f, 0.822f, z - 0.5f + k * 0.5f), rng.Next(0, 359));
            LeafClump(new Vector3(x, 0.9f, z), 0.55f, rng);
        }
        // runners climbing the walls and spilling under the greenhouse door into the office
        foreach (var at in new[] { new Vector3(-hw + 0.2f, 0.4f, 5.2f), new Vector3(-hw + 0.2f, 1.2f, 10f), new Vector3(hw - 0.2f, 0.6f, 9.5f), new Vector3(hw - 0.2f, 1.5f, 15.5f), new Vector3(-hw + 0.2f, 0.8f, 15f), new Vector3(1.5f, 0.3f, BackZ - 0.3f), new Vector3(-2.5f, 1.0f, BackZ - 0.3f) })
            LeafClump(at, 0.6f, rng);
        LeafClump(new Vector3(0.9f, 0.1f, GreenZ - 0.35f), 0.3f, rng);

        // the front office: a desk lamp, a specimen jar with a sprig of 097 in brine on the cabinet
        Kit.Prop("GFX\\map\\Props\\lamp1.x", new Vector3(-4.6f, 0.78f, 2.3f), 0, 1f, false);
        var jar = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.85f, 0.8f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        AnnexMesh.Cyl(Root, new Vector3(-6.0f, 0.97f, 1.0f), 0.09f, 0.22f, jar, null, 16);
        AnnexMesh.Tube(Root, new[] { new Vector3(-6.0f, 0.88f, 1.0f), new Vector3(-5.97f, 0.97f, 1.02f), new Vector3(-6.02f, 1.05f, 0.98f) }, _ => 0.008f, AnnexKit.Mat("forestfloor.jpg", new Color(0.35f, 0.5f, 0.25f)), 8, 5);
        Kit.Box(new Vector3(-6.0f, 0.83f, 1.0f), new Vector3(0.5f, 0.06f, 0.4f), bench, 1f, true);   // a small shelf bracket under it
        Kit.Box(new Vector3(-6.0f, 0.4f, 1.0f), new Vector3(0.06f, 0.78f, 0.06f), bench, 1f, false);
        // the back office: a rack of spare sprayers on the wall, its door sign
        Kit.Box(new Vector3(2.2f, 1.2f, Depth - 0.15f - Proud), new Vector3(1.2f, 0.04f, 0.3f), steel, 1f, true);
        for (int k = 0; k < 3; k++) Model("spray097", new Vector3(1.8f + k * 0.4f, 1.22f + 0.07f, Depth - 0.15f - Proud), 90);
        WallMount(Kit.Plate("SALTWATER SPRAYERS\nSCALD - DO NOT DRINK", new Vector3(2.2f, 1.7f, Depth - Proud), 180, 0.5f, AnnexPlates.Style.Caution), "097 sprayers");
        WallMount(Kit.Plate("DR. BRIDGE\nBOTANY - LEVEL 3", new Vector3(0f, 2.3f, BackZ + WallT / 2 + Proud), 0, 0.5f, AnnexPlates.Style.White), "097 bridge");
        WallMount(Kit.Plate("GREENHOUSE 097\nKEEP THIS DOOR SHUT", new Vector3(0f, 2.3f, BackZ - WallT / 2 - Proud), 180, 0.5f, AnnexPlates.Style.Caution), "097 back door");
    }
}
