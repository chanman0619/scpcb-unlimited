using System.Linq;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-046 "'Predatory' Holly Bush" (Eskobar). The parent plant is in Kentucky; this is a cutting brought on site to a
/// research greenhouse (user's choice over skipping it). Glass roof and grow lights, benches of control plants, the misting
/// line, the cutting in its big planter with the grass runners creeping out over the floor - and the last Class-D who lay
/// down in front of it.
/// Near it, a badly hurt or low-sanity player is drawn in: the view turns toward it, your feet drift. Reach it and you
/// can lie down: the pain stops, and so does the run. The two competing documents are here: the Euclid "predatory feeding
/// zone" version on the desk, and Dr. Carter's Safe "euphoric passing" version locked in a Level 4 cabinet (Document
/// 046-07 is restricted to Level 4 and above).
/// </summary>
public sealed class Scp046 : AnnexModule
{
    public override string Number => "046";
    public override string Title => "\"Predatory\" Holly Bush";
    public override string ObjectClass => "Euclid";
    public override float Width => 12f;
    public override float Depth => 14f;
    public override int EntranceKey => 3;   // the procedures state none for the site: Euclid class default, Level 3 (046-07 is Level 4)

    const float H = 4.0f;
    static readonly Vector3 Plant = new(0, 0, 9.5f);
    static readonly Vector3 Cabinet = new(5.35f, 0, 1.4f);    // the filing cabinet against the right wall, front to the room (-x)
    static readonly Vector3 Reader = new(5.35f, 1.05f, 1.14f); // its mini keycard reader, on the side facing the door
    static readonly Vector3 LieAt = new(-0.75f, 0, 8.0f);      // where you lie down, beside D-1021, head to the bush
    const float Pull = 8f;                   // how far its pull reaches in here (the parent's is 50 km)
    const float FadeTicks = 70 * 50, SleepTicks = 70 * 300;   // ~50 s drifting off, then five minutes to wake

    float _drawn, _offerT, _drawer, _sleepT, _wake;
    int _sleep, _said;                       // 0 awake, 1 lying down and drifting, 2 asleep
    bool _cabinetOpen, _offered;
    Node3D _filing = null!, _drawerNode = null!;
    MeshInstance3D _readerLamp = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.6f, 0, 4.4f), Plant + new Vector3(0, 1.0f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H, null, ceiling: false);
        BuildRoof(hw);
        BuildMisting(hw);
        BuildBenches(hw);
        BuildGrowingArea();
        BuildDesk(hw);
        BuildPotting(hw);
        BuildCabinet();
        Click(Plant + new Vector3(0, 1.1f, 0), 2.2f, AskLieDown, () => _sleep == 0);
    }

    // ---------------------------------------------------------------- the greenhouse

    void BuildRoof(float hw)
    {
        var frame = AnnexMesh.Solid(new Color(0.85f, 0.87f, 0.85f), 0.5f, 0.4f);
        var pane = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.85f, 0.8f, 0.22f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f };
        Kit.Box(new Vector3(0, H + 0.02f, Depth / 2), new Vector3(Width, 0.02f, Depth), pane, 1f, false);
        for (float x = -hw; x <= hw + 0.01f; x += 2f) Kit.Box(new Vector3(x, H + 0.06f, Depth / 2), new Vector3(0.08f, 0.08f, Depth), frame, 1f, false);
        for (float z = 0.2f; z <= Depth; z += 2.3f) Kit.Box(new Vector3(0, H + 0.055f, z), new Vector3(Width - 0.02f, 0.06f, 0.07f), frame, 1f, false);
        Kit.Box(new Vector3(0, H + 0.6f, Depth / 2), new Vector3(Width, 0.02f, Depth), AnnexMesh.Solid(new Color(0.03f, 0.03f, 0.04f), 1f), 1f, false);   // night above the glass
        // a roof vent propped open on its arm, and the shade cloth rolled along the ridge
        Kit.Box(new Vector3(-3f, H + 0.25f, 5.6f), new Vector3(1.9f, 0.03f, 0.9f), pane, 1f, false).RotationDegrees = new Vector3(-20, 0, 0);
        Kit.Box(new Vector3(-3f, H + 0.15f, 5.4f), new Vector3(0.02f, 0.3f, 0.02f), frame, 1f, false);
        Kit.Cylinder(new Vector3(0, H - 0.08f, Depth / 2), 0.07f, Depth - 0.4f, AnnexMesh.Solid(new Color(0.18f, 0.2f, 0.18f), 0.95f), false).RotationDegrees = new Vector3(90, 0, 0);
        // grow-light fixtures on chains: a housing, two magenta tubes, a reflector
        var housing = AnnexMesh.Solid(new Color(0.22f, 0.23f, 0.24f), 0.5f, 0.6f);
        var tube = AnnexMesh.Solid(new Color(1f, 0.75f, 1f), 0.4f, 0, 3f);
        var chain = AnnexMesh.Solid(new Color(0.5f, 0.5f, 0.5f), 0.4f, 0.8f);
        foreach (float x in new[] { -3.5f, 0f, 3.5f })
            for (int k = 0; k < 3; k++)
            {
                float z = 2.6f + k * 4.0f;
                Kit.Box(new Vector3(x, H - 0.6f, z), new Vector3(0.3f, 0.07f, 3.4f), housing, 1f, false);
                Kit.Box(new Vector3(x, H - 0.66f, z), new Vector3(0.34f, 0.04f, 3.36f), AnnexMesh.Solid(new Color(0.8f, 0.8f, 0.82f), 0.3f, 0.8f), 1f, false);
                foreach (int s in new[] { -1, 1 }) Kit.Cylinder(new Vector3(x + s * 0.08f, H - 0.7f, z), 0.018f, 3.2f, tube, false).RotationDegrees = new Vector3(90, 0, 0);
                foreach (int e in new[] { -1, 1 }) Kit.Box(new Vector3(x, H - 0.28f, z + e * 1.5f), new Vector3(0.012f, 0.56f, 0.012f), chain, 1f, false);
                Kit.Light(new Vector3(x, H - 0.8f, z), new Color(1f, 0.8f, 0.95f), 0.5f, 6, false, false);
            }
        // the environmental controller by the door: temperature, humidity, photoperiod
        Kit.Box(new Vector3(-hw + 0.06f, 1.5f, 1.6f), new Vector3(0.1f, 0.6f, 0.45f), housing, 1f, false);
        var ro = Kit.Readout(new Vector3(-hw + 0.115f, 1.58f, 1.6f), 90, 0.38f, 0.26f, new Color(0.5f, 1f, 0.6f), 22);
        ro.Text = "TEMP  22.6 C\nRH    81 %\nLIGHT 16/8 h\nMIST  AUTO";
        Kit.Plate("GREENHOUSE 2\nCLIMATE CONTROL", new Vector3(-hw + 0.004f, 1.98f, 1.6f), 90, 0.32f, AnnexPlates.Style.Steel);
    }

    void BuildMisting(float hw)
    {
        var pipe = AnnexMesh.Solid(new Color(0.6f, 0.6f, 0.62f), 0.4f, 0.6f);
        var brass = AnnexMesh.Solid(new Color(0.7f, 0.55f, 0.25f), 0.35f, 0.8f);
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * (hw - 0.15f);
            Kit.Cylinder(new Vector3(x, H - 0.4f, Depth / 2 + 0.3f), 0.025f, Depth - 1.2f, pipe, false).RotationDegrees = new Vector3(90, 0, 0);
            for (float z = 1.2f; z < Depth - 0.3f; z += 2f) Kit.Box(new Vector3(side * (hw - 0.07f), H - 0.4f, z), new Vector3(0.14f, 0.03f, 0.04f), pipe, 1f, false);   // wall brackets
            for (float z = 2.3f; z < Depth - 0.3f; z += 1f)
            {
                Kit.Cylinder(new Vector3(x, H - 0.47f, z), 0.008f, 0.1f, pipe, false);
                Kit.Cylinder(new Vector3(x, H - 0.53f, z), 0.015f, 0.025f, brass, false);
            }
            // the riser down to the solenoid valve
            Kit.Cylinder(new Vector3(x, (H - 0.4f + 1.3f) / 2, 0.9f), 0.025f, H - 1.7f, pipe, false);
            Kit.Box(new Vector3(side * (hw - 0.1f), 1.2f, 0.9f), new Vector3(0.12f, 0.16f, 0.12f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.6f), 1f, false);
        }
        // the floor drain where the mist runs off
        Kit.Box(new Vector3(0, 0.004f, 5.2f), new Vector3(0.5f, 0.008f, 0.5f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.2f), 0.6f, 0.6f), 1f, false);
        for (int i = 0; i < 7; i++) Kit.Box(new Vector3(-0.21f + i * 0.07f, 0.011f, 5.2f), new Vector3(0.02f, 0.006f, 0.48f), AnnexMesh.Solid(new Color(0.45f, 0.45f, 0.46f), 0.5f, 0.7f), 1f, false);
    }

    /// <summary>Galvanized staging benches down both walls: legs, rails, a slatted top, trays below, rows of control
    /// plants (other hollies, ferns, seedlings) in terracotta pots with stake labels.</summary>
    void BuildBenches(float hw)
    {
        var steel = AnnexMesh.Solid(new Color(0.62f, 0.64f, 0.64f), 0.45f, 0.6f);
        var tray = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.12f), 0.7f);
        var stem = AnnexMesh.Solid(new Color(0.2f, 0.3f, 0.12f), 0.85f);
        var holly = AnnexMesh.Solid(new Color(0.05f, 0.2f, 0.07f), 0.35f);
        var label = AnnexMesh.Solid(new Color(0.95f, 0.95f, 0.92f), 0.8f);
        var rng = new System.Random(4646);
        const float z0 = 3.0f, z1 = 10.6f;
        foreach (float x in new[] { -hw + 0.6f, hw - 0.6f })
        {
            for (float z = z0; z <= z1 + 0.01f; z += (z1 - z0) / 4)
                foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(x + s * 0.4f, 0.42f, z), new Vector3(0.04f, 0.84f, 0.04f), steel, 1f, false);
            foreach (int s in new[] { -1, 1 })
            {
                Kit.Box(new Vector3(x + s * 0.42f, 0.83f, (z0 + z1) / 2), new Vector3(0.04f, 0.06f, z1 - z0 + 0.1f), steel, 1f, false);   // top rails
                Kit.Box(new Vector3(x + s * 0.4f, 0.2f, (z0 + z1) / 2), new Vector3(0.03f, 0.03f, z1 - z0), steel, 1f, false);           // low rails
            }
            for (float z = z0 + 0.05f; z < z1; z += 0.12f)
                Kit.Box(new Vector3(x, 0.855f, z), new Vector3(0.82f, 0.02f, 0.08f), steel, 1f, false);   // slats
            Kit.Collider(new Vector3(x, 0.45f, (z0 + z1) / 2), new Vector3(0.9f, 0.9f, z1 - z0 + 0.1f));
            Kit.Box(new Vector3(x, 0.225f, (z0 + z1) / 2), new Vector3(0.78f, 0.02f, z1 - z0 - 0.1f), steel, 1f, false);   // lower shelf
            for (float z = z0 + 0.5f; z < z1 - 0.3f; z += 1.1f)
            {
                Kit.Box(new Vector3(x, 0.27f, z), new Vector3(0.5f, 0.07f, 0.35f), tray, 1f, false);   // seed trays
                for (int c = 0; c < 6; c++) AnnexMesh.Blob(Root, new Vector3(x - 0.18f + (c % 3) * 0.18f, 0.33f, z - 0.08f + (c / 3) * 0.16f), 0.05f, AnnexMesh.Solid(new Color(0.22f, 0.42f, 0.15f), 0.85f), new Vector3(1, 0.7f, 1), rng.Next(), 0.3f, 6, 8);
            }
            int n = 0;
            for (float z = z0 + 0.35f; z < z1 - 0.2f; z += 0.62f, n++)
            {
                var at = new Vector3(x + Rnd(-0.18f, 0.18f), 0.865f, z);
                Model("pot046", at, Rnd(0, 360), false);
                var top = at + new Vector3(0, 0.27f, 0);
                switch (n % 3)
                {
                    case 0:   // control hollies: ordinary ones
                        for (int b = 0; b < 4; b++)
                        {
                            var tip = top + new Vector3(Rnd(-0.15f, 0.15f), Rnd(0.25f, 0.45f), Rnd(-0.15f, 0.15f));
                            AnnexMesh.Tube(Root, new[] { top, (top + tip) / 2 + new Vector3(0, 0.05f, 0), tip }, _ => 0.008f, stem, 6, 4);
                            for (int l = 0; l < 4; l++) AnnexMesh.Blob(Root, tip + new Vector3(Rnd(-0.08f, 0.08f), Rnd(-0.12f, 0.03f), Rnd(-0.08f, 0.08f)), 0.05f, holly, new Vector3(1.4f, 0.35f, 0.8f), rng.Next(), 0.25f, 6, 8);
                        }
                        break;
                    case 1:   // ferns
                        for (int k = 0; k < 3; k++) LeafClump(top + new Vector3(Rnd(-0.06f, 0.06f), 0.17f + k * 0.05f, Rnd(-0.06f, 0.06f)), 0.38f, rng);
                        break;
                    default:  // a young cutting under a cloche
                        AnnexMesh.Tube(Root, new[] { top, top + new Vector3(0.02f, 0.12f, 0), top + new Vector3(0, 0.2f, 0.02f) }, _ => 0.006f, stem, 6, 4);
                        AnnexMesh.Blob(Root, top + new Vector3(0, 0.2f, 0), 0.06f, holly, new Vector3(1.3f, 0.5f, 1f), rng.Next(), 0.3f, 6, 8);
                        AnnexMesh.Inst(AnnexMesh.Lathe(new[] { new Vector2(0.1f, 0), new Vector2(0.1f, 0.2f), new Vector2(0.06f, 0.29f), new Vector2(0.001f, 0.3f) }, 18),
                            new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.95f, 0.9f, 0.18f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f }, Root, top + new Vector3(0, 0.003f, 0));
                        break;
                }
                var st = Kit.Box(at + new Vector3(0.1f, 0.33f, 0), new Vector3(0.05f, 0.03f, 0.004f), label, 1f, false);
                st.RotationDegrees = new Vector3(-20, 90, 0);
            }
        }
    }

    /// <summary>SCP-046's cutting in its planter on a patch of soil inside a taped line, the runners spreading over the
    /// tiles - and D-1021, who lay down here and is lying here still, breathing, grass growing over him.</summary>
    void BuildGrowingArea()
    {
        var soil = AnnexMesh.Solid(new Color(0.17f, 0.12f, 0.08f), 1f);
        Kit.Box(Plant + new Vector3(0, 0.006f, -0.4f), new Vector3(3.6f, 0.012f, 4.4f), soil, 1f, false);
        var tape = AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.7f);
        var black = AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.7f);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(Plant + new Vector3(s * 1.95f, 0.004f, -0.4f), new Vector3(0.1f, 0.008f, 4.9f), tape, 1f, false);
            Kit.Box(Plant + new Vector3(0, 0.004f, -0.4f + s * 2.45f), new Vector3(4.0f, 0.008f, 0.1f), tape, 1f, false);
        }
        for (int i = 0; i < 12; i++) Kit.Box(Plant + new Vector3(-1.8f + i * 0.33f, 0.0085f, -2.85f), new Vector3(0.1f, 0.003f, 0.1f), black, 1f, false).RotationDegrees = new Vector3(0, 45, 0);
        // the cutting itself
        Model("holly046", Plant, 0, false);
        // solid as its pot and trunk only: a trimesh over every leaf took ~1 s to build and caught the player on twigs
        Kit.Collider(Plant + new Vector3(0, 0.33f, 0), new Vector3(1.3f, 0.66f, 1.3f));
        Kit.Collider(Plant + new Vector3(0, 1.3f, 0), new Vector3(0.3f, 1.3f, 0.3f));
        Kit.Light(Plant + new Vector3(0, 2.9f, -0.8f), new Color(1f, 0.9f, 0.95f), 0.8f, 4.5f, false, false);   // lit for the camera
        // the sign on its stand at the tape line
        var post = AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.6f, 0.4f);
        var sp = Plant + new Vector3(1.6f, 0, -3.05f);
        Kit.Cylinder(sp + new Vector3(0, 0.6f, 0), 0.02f, 1.2f, post, false);
        Kit.Cylinder(sp + new Vector3(0, 0.015f, 0), 0.16f, 0.03f, post, false);
        Kit.Box(sp + new Vector3(0, 1.3f, 0.025f), new Vector3(0.66f, 0.42f, 0.02f), post, 1f, false);
        Kit.Plate("SCP-046 (CUTTING)\nDO NOT LIE DOWN IN THE\nGROWING AREA", sp + new Vector3(0, 1.3f, -0.0005f), 180, 0.62f, AnnexPlates.Style.Caution);
        var grass = AnnexMesh.Solid(new Color(0.25f, 0.35f, 0.12f), 0.9f);
        // runners creeping out over the floor: they lie flat on it (the wander used to lift them into the air)
        for (int i = 0; i < 26; i++)
        {
            float a = Rnd(0, Mathf.Tau);
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var pts = AnnexMesh.Wander(Plant + dir * 0.9f, dir, Rnd(1f, 3.2f), 7, 0.3f, i);
            for (int k = 0; k < pts.Count; k++) pts[k] = pts[k] with { Y = 0.012f };
            AnnexMesh.Tube(Root, pts, t => 0.009f - 0.003f * t, grass, 20, 6, true);
        }
        // the longest reach out to the nearest bench legs and wind up them (user 2026-12-13: not hanging in the air)
        float legX = Width / 2 - 0.6f - 0.4f;   // the benches' inner legs
        foreach (var (lx, lz, up) in new[] { (-legX, 8.7f, 0.55f), (-legX, 10.6f, 0.75f), (legX, 8.7f, 0.7f), (legX, 10.6f, 0.5f), (legX, 6.8f, 0.35f) })
            ClimbLeg(new Vector3(lx, 0, lz), up, grass);
        BuildD1021(grass);
    }

    /// <summary>A runner from the pot across the floor to a bench leg (a 4 cm steel square at leg), then coiling up it to
    /// height up, tight to the steel, ending in a curl of tendril.</summary>
    void ClimbLeg(Vector3 leg, float up, Material mat)
    {
        var from = Plant + (leg - Plant).Normalized() * 0.75f;
        var side = (leg - from).Normalized().Cross(Vector3.Up);
        var pts = new System.Collections.Generic.List<Vector3>();
        int n = 10;
        for (int k = 0; k <= n; k++)   // across the floor, snaking a little, arriving at the leg's foot
        {
            float u = k / (float)n;
            var p = from.Lerp(leg, u) + side * Mathf.Sin(u * 7 + leg.Z) * 0.18f * Mathf.Sin(u * Mathf.Pi);
            pts.Add(p with { Y = 0.012f });
        }
        pts[^1] = leg + new Vector3(0, 0.012f, 0) - (leg - from).Normalized() * 0.035f;
        // round the leg, rising: 0.035 m out from its centre (the square's corners are at 0.028)
        float a0 = Mathf.Atan2(pts[^1].Z - leg.Z, pts[^1].X - leg.X);
        int turns = 24;
        for (int k = 1; k <= turns; k++)
        {
            float u = k / (float)turns, ang = a0 + u * Mathf.Tau * (1.4f + up * 2.2f);
            pts.Add(leg + new Vector3(Mathf.Cos(ang) * 0.034f, 0.012f + up * u, Mathf.Sin(ang) * 0.034f));
        }
        AnnexMesh.Tube(Root, pts, t => 0.01f - 0.005f * t, mat, 120, 6, true);
        // a free tendril curling off the top
        var top = pts[^1];
        var curl = new System.Collections.Generic.List<Vector3>();
        for (int k = 0; k <= 10; k++) { float ang = k * 0.6f; curl.Add(top + new Vector3(Mathf.Cos(ang) * 0.03f * (1 + k * 0.1f), k * 0.008f, Mathf.Sin(ang) * 0.03f * (1 + k * 0.1f))); }
        AnnexMesh.Tube(Root, curl, _ => 0.003f, mat, 20, 4, true);
    }

    void BuildD1021(Material grass)
    {
        var d = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, AnnexMesh.AssetPath("d046.png"));
        d.RotationDegrees = new Vector3(90, 0, 0);   // on his back, head toward the bush (+z)
        Root.AddChild(d);
        d.ArmsDown();
        d.Nod(-6);   // head tipped back a little, face to the glass
        d.Patch("D-1021");
        var head = Plant + new Vector3(0.55f, 0.11f, -1.35f);
        d.Position += head - Root.ToLocal(d.BoneWorld("_head", "head"));
        d.Breathe = 0.006f;   // still breathing: slow and shallow
        // runners over him: across the legs, the waist, the chest, up over one arm. These have been feeding longest: thick,
        // gnarled and wavering, twice the girth of the fresh runners from the pot, rooted into the soil either side
        float x = head.X;
        var rng = new System.Random(1021);
        float R() => (float)rng.NextDouble();
        var vine = AnnexMesh.Solid(new Color(0.21f, 0.28f, 0.11f), 0.9f);
        var bladeM = AnnexModels7.TwoSided(AnnexMesh.Solid(new Color(0.3f, 0.43f, 0.14f), 0.85f));
        var blades = new System.Collections.Generic.List<Transform3D>();
        for (int i = 0; i < 12; i++)
        {
            float z = head.Z - 0.32f - i * 0.125f;
            bool chest = z > head.Z - 0.75f;
            float h = (chest ? 0.27f : 0.2f) + 0.02f, half = (chest ? 0.3f : 0.22f) + 0.02f;
            var a = new Vector3(x - half - 0.14f, -0.02f, z + R() * 0.15f);
            var b = new Vector3(x + half + 0.14f, -0.02f, z - R() * 0.15f);
            float th = 0.017f + R() * 0.008f, wob = 0.025f;
            var pts = new[] { a, new Vector3(x - half - 0.02f, h * 0.55f, (a.Z + z) / 2), new Vector3(x - half * 0.5f, h * 0.95f, z + (R() - 0.5f) * wob), new Vector3(x, h + 0.01f, z + (R() - 0.5f) * wob),
                new Vector3(x + half * 0.5f, h * 0.95f, z + (R() - 0.5f) * wob), new Vector3(x + half + 0.02f, h * 0.55f, (b.Z + z) / 2), b };
            AnnexMesh.Tube(Root, pts, t => th * (1 - 0.35f * Mathf.Abs(t - 0.5f) * 2) * (1 + 0.15f * Mathf.Sin(t * 37 + i)), vine, 40, 10, true);
            // a thinner tendril wound round the main runner
            if (i % 2 == 0)
            {
                var spiral = new System.Collections.Generic.List<Vector3>();
                for (int k = 0; k <= 24; k++)
                {
                    float u = k / 24f;
                    int seg = Mathf.Min((int)(u * (pts.Length - 1)), pts.Length - 2);
                    var p0 = pts[seg].Lerp(pts[seg + 1], u * (pts.Length - 1) - seg);
                    float ang = u * 22;
                    spiral.Add(p0 + new Vector3(0, Mathf.Cos(ang), Mathf.Sin(ang)) * th * 1.3f);
                }
                AnnexMesh.Tube(Root, spiral, _ => 0.005f, vine, 60, 5, true);
            }
            // blades sprouting from it
            for (int k = 0; k < 5; k++)
            {
                var at = pts[1 + rng.Next(5)];
                blades.Add(new Transform3D(new Basis(Vector3.Up, R() * Mathf.Tau) * new Basis(Vector3.Right, R() * 0.6f - 0.3f) * Basis.FromScale(Vector3.One * (0.07f + R() * 0.06f)), at + Vector3.Up * th * 0.6f));
            }
        }
        // the fresh runners from the pot to him: thinner
        for (int i = 0; i < 6; i++)
            AnnexMesh.Tube(Root, new[] { Plant + new Vector3(Rnd(0.1f, 0.8f), 0.6f, -0.55f), Plant + new Vector3(Rnd(0.3f, 0.9f), 0.15f, -0.85f), new Vector3(x + Rnd(-0.25f, 0.25f), 0.03f, head.Z + 0.15f) }, t => 0.009f - 0.003f * t, AnnexMesh.Solid(new Color(0.25f, 0.35f, 0.12f), 0.9f), 16, 6, true);
        // he's sinking into the ground: lumps of turned soil heaped along his sides and round his head, grass rooting in them
        var dirt = AnnexMesh.Solid(new Color(0.2f, 0.15f, 0.09f), 1f);
        for (int i = 0; i < 14; i++)
        {
            int sx = i % 2 == 0 ? -1 : 1;
            float z = head.Z + 0.1f - (i / 2) * 0.27f;
            var c = new Vector3(x + sx * (0.27f + R() * 0.06f), 0.0f, z);
            AnnexMesh.Blob(Root, c, 0.12f, dirt, new Vector3(1.1f + R() * 0.5f, 0.7f, 1.5f), 1021 + i, 0.3f);
            for (int q = 0; q < 6; q++)
                blades.Add(new Transform3D(new Basis(Vector3.Up, R() * Mathf.Tau) * Basis.FromScale(Vector3.One * (0.06f + R() * 0.05f)), c + new Vector3((R() - 0.5f) * 0.2f, 0.03f, (R() - 0.5f) * 0.25f)));
        }
        AnnexModels7.MergeShapes(Root, AnnexModels7.BladeTris(), blades, bladeM);
        ClickBox(new Vector3(x, 0.2f, head.Z - 0.8f), new Vector3(0.35f, 0.2f, 0.9f), 1.8f, () =>
            Say("D-1021. His chest still rises, barely. The skin has gone grey-green and soft, and the grass has rooted into his sleeves. He's smiling.", 6));
    }

    void BuildDesk(float hw)
    {
        Model("desk", new Vector3(-4.2f, 0, 2.0f), -90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-3.3f, 0, 2.0f), 90, 1f, true);
        Doc("Document SCP-046", DocEuclid, new Vector3(-4.3f, 0.79f, 1.7f));
        Doc("046 Addendum (Dr. Carter)", Carter, new Vector3(-4.1f, 0.79f, 2.4f));
        // a lamp, the growth log, a mug, a hygrometer, pens in a cup
        var dark = AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f, 0.4f);
        Kit.Cylinder(new Vector3(-4.55f, 0.77f, 2.65f), 0.07f, 0.02f, dark, false);
        AnnexMesh.Tube(Root, new[] { new Vector3(-4.55f, 0.78f, 2.65f), new Vector3(-4.55f, 1.1f, 2.6f), new Vector3(-4.35f, 1.15f, 2.5f) }, _ => 0.01f, dark, 8, 6);
        Kit.Cylinder(new Vector3(-4.3f, 1.12f, 2.48f), 0.06f, 0.08f, dark, false).RotationDegrees = new Vector3(0, 0, -30);
        Kit.Light(new Vector3(-4.3f, 1.0f, 2.4f), new Color(1f, 0.9f, 0.7f), 0.5f, 2.5f, false, false);
        Kit.Box(new Vector3(-4.0f, 0.775f, 2.05f), new Vector3(0.24f, 0.025f, 0.32f), AnnexMesh.Solid(new Color(0.15f, 0.25f, 0.15f), 0.8f), 1f, false).RotationDegrees = new Vector3(0, 12, 0);
        Kit.Cylinder(new Vector3(-4.45f, 0.81f, 1.35f), 0.04f, 0.09f, AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.82f), 0.5f), false);
        Kit.Cylinder(new Vector3(-4.45f, 0.852f, 1.35f), 0.034f, 0.004f, AnnexMesh.Solid(new Color(0.2f, 0.1f, 0.05f), 0.2f), false);
        Kit.Box(new Vector3(-hw + 0.03f, 1.45f, 2.6f), new Vector3(0.04f, 0.16f, 0.12f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.88f), 0.6f), 1f, false);
        var hy = Kit.Readout(new Vector3(-hw + 0.056f, 1.47f, 2.6f), 90, 0.1f, 0.06f, new Color(0.2f, 0.2f, 0.2f), 10);
        hy.Text = "81%";
    }

    /// <summary>The potting corner at the back left: a bench with sacks of compost, a watering can, trowels, the hose reel.</summary>
    void BuildPotting(float hw)
    {
        var wood = AnnexKit.Mat("wood.jpg");
        var bx = -hw + 0.45f; var bz = Depth - 1.6f;
        Kit.Box(new Vector3(bx, 0.85f, bz), new Vector3(0.8f, 0.05f, 1.8f), wood, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(new Vector3(bx + sx * 0.33f, 0.41f, bz + sz * 0.82f), new Vector3(0.06f, 0.82f, 0.06f), wood, 1f, false);
        Kit.Box(new Vector3(-hw + 0.06f, 1.1f, bz), new Vector3(0.04f, 0.45f, 1.8f), wood, 1f, false);   // splashback
        var sack = AnnexMesh.Solid(new Color(0.25f, 0.35f, 0.2f), 0.9f);
        var rng = new System.Random(461);
        for (int i = 0; i < 3; i++)
            AnnexMesh.Blob(Root, new Vector3(bx + 0.05f, 0.16f, bz - 0.5f + i * 0.5f), 0.22f, sack, new Vector3(1.2f, 0.65f, 0.9f), rng.Next(), 0.12f, 10, 14);
        Kit.Box(new Vector3(bx, 0.95f, bz + 0.3f), new Vector3(0.45f, 0.15f, 0.5f), AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.12f), 0.7f), 1f, false);   // a tub of compost
        Kit.Box(new Vector3(bx, 1.025f, bz + 0.3f), new Vector3(0.43f, 0.01f, 0.48f), AnnexMesh.Solid(new Color(0.17f, 0.12f, 0.08f), 1f), 1f, false);
        // watering can
        var green = AnnexMesh.Solid(new Color(0.2f, 0.45f, 0.25f), 0.6f, 0.2f);
        var can = bx + 0.05f;
        Kit.Cylinder(new Vector3(can, 0.99f, bz - 0.45f), 0.1f, 0.24f, green, false);
        AnnexMesh.Tube(Root, new[] { new Vector3(can + 0.08f, 0.94f, bz - 0.45f), new Vector3(can + 0.2f, 1.06f, bz - 0.45f), new Vector3(can + 0.27f, 1.15f, bz - 0.45f) }, _ => 0.012f, green, 8, 6);
        AnnexMesh.Tube(Root, new[] { new Vector3(can - 0.08f, 1.08f, bz - 0.45f), new Vector3(can - 0.02f, 1.2f, bz - 0.45f), new Vector3(can + 0.08f, 1.1f, bz - 0.45f) }, _ => 0.01f, green, 8, 6);
        // trowel and fork on the splashback
        var steel = AnnexMesh.Solid(new Color(0.6f, 0.6f, 0.62f), 0.4f, 0.7f);
        foreach (int k in new[] { 0, 1 })
        {
            Kit.Box(new Vector3(-hw + 0.1f, 1.2f, bz + 0.5f + k * 0.2f), new Vector3(0.03f, 0.13f, 0.035f), wood, 1f, false);
            Kit.Box(new Vector3(-hw + 0.1f, 1.06f, bz + 0.5f + k * 0.2f), new Vector3(0.01f, 0.15f, 0.07f), steel, 1f, false);
        }
        // the hose reel on the back wall
        var reel = new Vector3(-hw + 1.6f, 1.0f, Depth - 0.12f);
        Kit.Box(reel + new Vector3(0, 0, 0.06f), new Vector3(0.36f, 0.5f, 0.02f), steel, 1f, false);
        Kit.Cylinder(reel, 0.2f, 0.18f, AnnexMesh.Solid(new Color(0.2f, 0.5f, 0.25f), 0.7f), false).RotationDegrees = new Vector3(90, 0, 0);
        foreach (int s in new[] { -1, 1 }) Kit.Cylinder(reel + new Vector3(0, 0, s * 0.1f), 0.24f, 0.012f, steel, false).RotationDegrees = new Vector3(90, 0, 0);
        AnnexMesh.Tube(Root, new[] { reel + new Vector3(0, -0.2f, -0.05f), reel + new Vector3(0.1f, -0.9f, -0.2f), new Vector3(reel.X + 0.6f, 0.02f, reel.Z - 0.6f), new Vector3(reel.X + 1.4f, 0.02f, reel.Z - 0.4f) }, _ => 0.012f, AnnexMesh.Solid(new Color(0.2f, 0.5f, 0.25f), 0.7f), 16, 6);
    }

    /// <summary>The filing cabinet with Document 046-07 in it, locked by a small keycard reader on its side (Level 4).</summary>
    void BuildCabinet()
    {
        _filing = Model("filing046", Cabinet, 90, false);
        Kit.Collider(Cabinet + new Vector3(0, 0.67f, 0), new Vector3(0.62f, 1.34f, 0.48f));
        _drawerNode = _filing.FindChild("Drawer1", true, false) as Node3D ?? _filing;
        Kit.Plate("DOCUMENT 046-07\nLEVEL 4 AND ABOVE", Cabinet + new Vector3(-0.326f, 1.25f, 0), -90, 0.26f, AnnexPlates.Style.Steel);
        // the reader: a small CB keycard slot, a status lamp above it
        Kit.Prop("GFX\\map\\ButtonKeycard.x", Reader, 180, 0.7f, false);
        Kit.Box(Reader + new Vector3(0, 0.15f, 0.005f), new Vector3(0.07f, 0.04f, 0.012f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f), 1f, false);
        _readerLamp = AnnexMesh.Box(Root, Reader + new Vector3(0, 0.15f, -0.003f), new Vector3(0.02f, 0.02f, 0.006f), AnnexMesh.Solid(new Color(1f, 0.15f, 0.1f), 0.4f, 0, 2f));
        Click(Reader, 1.4f, UseReader, () => !_cabinetOpen);
    }

    void UseReader()
    {
        int level = Inv.Slots.Where(i => i != null && i.Data.TempName.StartsWith("key")).Select(i => (int)char.GetNumericValue(i.Data.TempName[^1])).DefaultIfEmpty(0).Max();
        if (level < 4) { Sound("SFX\\Interact\\KeycardUse2.ogg", Reader, 4); Say("A keycard with a higher security clearance is required to open this cabinet.", 4); return; }
        OpenCabinet();
    }

    void OpenCabinet()
    {
        _cabinetOpen = true;
        Sound("SFX\\Interact\\KeycardUse1.ogg", Reader, 4);
        Sound("SFX\\Door\\Door2Open1.ogg", Cabinet + new Vector3(0, 0.9f, 0), 5, 0.4f);
        _readerLamp.MaterialOverride = AnnexMesh.Solid(new Color(0.2f, 1f, 0.3f), 0.4f, 0, 2f);
        // the drawer slides out toward the room; the folder rests on its hanging files
        float y = Cabinet.Y + 1.33f - 0.18f - 0.315f;
        Kit.Collider(new Vector3(Cabinet.X - 0.62f, y + 0.07f, Cabinet.Z), new Vector3(0.4f, 0.02f, 0.36f));
        Doc("Document 046-07", DocSafe, new Vector3(Cabinet.X - 0.62f, y + 0.14f, Cabinet.Z));
    }

    // ---------------------------------------------------------------- lying down

    void AskLieDown()
    {
        if (A.Ui.DialogOpen) return;
        A.Ui.ShowDialog("SCP-046", Vulnerable > 0.05f
            ? "The runners are soft and cool. It would be so easy to lie down. Nothing would hurt."
            : "The grass around it looks soft. There's a hollow in the runners beside the Class-D, about the size of a person.",
            new[] { "Lie down", "Step back" }, k => { A.Ui.CloseDialog(); if (k == 0) LieDown(); else { _offered = false; _offerT = 70 * 30; } });
    }

    void LieDown()
    {
        _sleep = 1; _sleepT = 0; _said = 0; _wake = 0;
        Player.Crouch = false;
        var to = Plant - LieAt;
        Player.Teleport(W(LieAt), Mathf.Atan2(to.X, to.Z) + Mathf.DegToRad(RootYawDeg));   // head to the bush: it leans over the top of your view
        Player.Playable = false;
        Player.Lying = true;
        Sound("SFX\\Character\\D9341\\breath0.ogg", LieAt, 3, 0.5f);
    }

    float _vineT;
    /// <summary>Close by your ears: the runners dragging over cloth, creaking taut round your wrists and throat.</summary>
    void VineSound(float ft, float vol)
    {
        if ((_vineT -= ft) > 0) return;
        _vineT = 70 * Rnd(3.5f, 6f);
        Sound(AnnexMesh.AssetPath($"vines046_{Rand(0, 2)}.wav"), PlayerLocal + Vector3.Up * 0.2f, 4, vol);
    }

    void WakeUp()
    {
        _sleep = 0;
        Player.Lying = false; Player.Playable = true;
        A.Ui.Fade = 0;
        Player.CameraShake = 2;
        _offered = false; _offerT = 70 * 40; _drawn = 0;
        Say("You tear yourself up out of the grass. The runners snap off your wrists like threads. The calm goes - and everything comes back.", 7);
    }

    static readonly (float s, string text)[] Drift =
    {
        (2, "You lie back on the runners. They're soft and cool, and they smell like cut grass."),
        (11, "Through the glass roof, the dark. You can't remember the last time you saw the sky."),
        (20, "The pain is somewhere else now. It belongs to someone else."),
        (29, "Something brushes your fingers. Then your wrists. You don't mind at all."),
        (38, "You've never felt so calm. It's alright. It's all alright."),
        (46, "You close your eyes."),
    };
    static readonly (float s, string text)[] Asleep =
    {
        (3, "Warm. Quiet. Nothing is asked of you here."),   // no hint at the way out (user 2026-12-13)
        (70, "Somewhere, someone is saying a name. It might be yours."),
        (140, "You are lying in long grass. It's summer. It's always going to be summer."),
        (210, "It doesn't hurt. Nothing will ever hurt again."),
        (270, "It's so easy to stay."),
    };

    void TickSleep(float ft)
    {
        _sleepT += ft;
        float sec = _sleepT / 70;
        if (_sleep == 1)
        {
            float p = Mathf.Clamp(_sleepT / FadeTicks, 0, 1);
            A.Ui.Tint(new Color(1f, 0.85f, 0.55f, 0.22f * p));
            A.Ui.Vignette(new Color(0.12f, 0.25f, 0.08f), 0.2f + 0.6f * p);
            A.Ui.Fade = Mathf.Pow(p, 2.2f);
            A.Ui.Vines(Mathf.Clamp(_sleepT / (FadeTicks * 0.9f), 0, 1));   // the runners creep in over your face as you go under
            VineSound(ft, 0.15f + 0.35f * p);   // quieter (user 2026-12-13)
            Player.Injuries = Mathf.Max(0, Player.Injuries - 0.0004f * ft);   // you can't feel it any more
            while (_said < Drift.Length && sec >= Drift[_said].s) Say(Drift[_said++].text, 7);
            if (_sleepT >= FadeTicks) { _sleep = 2; _sleepT = 0; _said = 0; }
            return;
        }
        // asleep: black, five minutes; mashing Blink claws you back up toward the light
        if (Input.IsActionJustPressed("blink")) _wake += Vulnerable > 0.5f ? 0.045f : 0.07f;
        _wake = Mathf.Max(0, _wake - 0.0018f * ft);
        A.Ui.Fade = 1 - _wake * 0.45f;
        A.Ui.Vignette(new Color(0.12f, 0.25f, 0.08f), 0.8f);
        A.Ui.Vines(1);
        // asleep: silence - the vines are only heard while drifting off (user 2026-12-13)
        while (_said < Asleep.Length && sec >= Asleep[_said].s) { A.Ui.Caption(Asleep[_said].text, _said == 0 ? 10 : 7); _said++; }   // over the black
        if (_wake >= 1) { WakeUp(); return; }
        if (_sleepT >= SleepTicks)
        {
            _sleep = 0;
            Player.Lying = false;
            Player.KillAs(ScpcbD.Player.DeathKind.Vanish, null, Report);
        }
    }

    const string Report = @"INCIDENT REPORT 046-11
Subject D-9341 was found in the SCP-046 research greenhouse at the 06:00 check, lying on his back before the cutting beside D-1021, covered in runners from feet to chin. Decomposition was complete in under two hours, consistent with the file.
The camera shows him lying down unprompted and never trying to rise. Night staff describe his expression as 'happy'.";

    /// <summary>Badly hurt or low on sanity: it calls. Healthy and steady, it's only a holly bush.</summary>
    float Vulnerable => Mathf.Clamp(Mathf.Max((Player.Injuries - 2f) / 2f, Mathf.Max(Player.Bloodloss - 40f, 0) / 40f), 0, 1) + Mathf.Clamp(-(Player.Sanity + 250) / 400f, 0, 1);

    public override void Tick(float ft)
    {
        // the drawer slides out once it's unlocked
        if (_cabinetOpen && _drawer < 1)
        {
            _drawer = Mathf.Min(1, _drawer + 0.02f * ft);
            _drawerNode.Position = _drawerNode.Position with { Z = -0.62f / 2 + 0.01f - 0.42f * Mathf.SmoothStep(0, 1, _drawer) };
        }
        if (_sleep > 0)
        {
            if (Player.KillTimer < 0 || !PlayerInside) { _sleep = 0; Player.Lying = false; Player.Playable = Player.KillTimer >= 0; return; }
            TickSleep(ft);
            return;
        }
        if (!PlayerInside || Player.KillTimer < 0) { _drawn = 0; return; }
        float d = DistTo2D(Plant);
        float v = Mathf.Min(1, Vulnerable);
        if (v <= 0.05f || d > Pull) { _drawn = Mathf.Max(0, _drawn - ft); return; }
        _drawn += ft;
        // the view swings toward it, and your feet drift its way
        var to = W(Plant) - Player.GlobalPosition; to.Y = 0;
        float want = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
        Player.YawDeg = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(Player.YawDeg), Mathf.DegToRad(want), 0.004f * v * ft));
        if (d > 1.3f) Player.GlobalPosition += to.Normalized() * 0.0035f * v * ft;
        A.Ui.Vignette(new Color(0.1f, 0.2f, 0.08f), 0.25f * v);
        if (_drawn > 70 * 4 && (_offerT -= ft) <= 0 && !_offered && d < 3)
        {
            _offered = true; _offerT = 70 * 20;
            Say("The holly smells like summer. You remember lying in long grass as a child. The pain is so far away from here.", 6);
        }
        if (d < 1.4f && !A.Ui.DialogOpen && _offerT <= 70 * 19) AskLieDown();
    }

    public override string Describe() => $"vuln {Vulnerable:0.00} drawn {_drawn / 70:0}s cabinet {(_cabinetOpen ? "open" : "locked")} sleep {_sleep} t {_sleepT / 70:0}s wake {_wake:0.00}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "hurt": Player.Injuries = 3.8f; Player.Teleport(W(Plant + new Vector3(0, 0, -5f))); break;
            case "near": Player.Injuries = 3.8f; Player.Teleport(W(Plant + new Vector3(0, 0, -1.2f))); break;
            case "cabinet": OpenCabinet(); break;
            case "lie": LieDown(); break;
            case "asleep": LieDown(); _sleep = 2; _sleepT = 0; break;
            case "expire": LieDown(); _sleep = 2; _sleepT = SleepTicks - 70; break;
            case "wake": LieDown(); _sleep = 2; _wake = 1; break;
        }
    }

    const string DocEuclid = @"Item #: SCP-046

Object Class: Euclid

Special Containment Procedures: The land surrounding the parent plant has been purchased and fenced, with barricades and lethal traps. All personnel working within 50 km are screened for life-threatening illness and self-destructive tendencies. Injured personnel are evacuated beyond the 50 km radius. Vegetation and animals are destroyed before they reach the outer perimeter. Changes to these procedures require O5 approval.

(Site note: the cutting held here is to be kept in the research greenhouse. Injured staff are NOT to enter.)

Description: SCP-046 is a holly bush of unusual size. Persons with fatal illness or self-destructive inclinations within its range are drawn to it - many report it 'came to them in a dream' - and lie down in front of it, where they are covered by runners resembling Bermuda grass. Victims report calm and euphoria. Decomposition is complete within approximately two hours.";

    const string Carter = @"ADDENDUM 046-2

There is no evidence whatsoever that SCP-046 is 'predatory'. Every subject who has gone to it was dying, and every subject described relief. We are fencing off a hospice and calling it a trap.

- Dr. Edward Carter

ADDENDUM 046-3: Dr. Carter has been reassigned. Unauthorized edits to this file will result in demotion. Reclassification ordered by O5 command.";

    const string DocSafe = @"DOCUMENT 046-07 (LEVEL 4)

Item #: SCP-046

Object Class: Safe

Special Containment Procedures: The land around SCP-046 is to be cordoned off, marked and fenced, guarded by no fewer than ten personnel with minimal armament. Patients with terminal diseases may be permitted entry after psychological screening. Class-D personnel selected for termination may be exposed. Non-Foundation persons may visit where Foundation needs do not take priority.

Description: SCP-046 is a holly bush approximately 5 m in diameter and 30 m tall, surrounded by a 20 m clearing. Persons who lie down before it report calm and euphoria, and pass peacefully.";
}
