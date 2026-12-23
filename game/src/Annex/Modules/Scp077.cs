using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-077 "Rot Skull" (rewritten by Voct). Euclid; the article names only the guards' clearance: Heavy Containment,
/// Level 3 (the Euclid default). A steel reading cell (the skull on its pedestal, a boom mic, a camera) behind a hatch,
/// and the linguists' office in front: the phonetic whiteboard, the binder of rune transcriptions (some crossed out), the
/// duty rosters, and a "NO POTATO PRODUCTS" notice.
/// User-approved card 2026-12-14: about every 15 minutes it vents SCP-077-1, a green rot that fills only its line of
/// sight - the cell, then out of the open hatch and down the corridor it faces; touching it rots you in seconds. To stop
/// it: read it - match the runes now on the bone to the right transcription in the binder (alone, it buys a few minutes;
/// with one or two Class-D from your group beside you it resets); every reading costs nausea and blur, and maybe a
/// nosebleed. Or turn the skull to face the corner (the gas can't get far), or shut the hatch (it holds a while, then
/// bursts). SCP-294 refuses anything with potato in it while SCP-077 is on site.
/// </summary>
public sealed class Scp077 : AnnexModule
{
    public override string Number => "077";
    public override string Title => "Rot Skull";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 11f;
    public override float Depth => 13f;
    public override int EntranceKey => 3;   // Euclid; only the guards' level is given - the Level 3 default

    const float H = 3.2f, CellZ = 5.6f;
    const float Cycle = 70 * 60 * 15, SoloBuy = 70 * 60 * 4, VentFor = 70 * 90, HatchHolds = 70 * 60, GasSpeed = 0.7f / 70f;
    static readonly Vector3 SkullAt = new(0, 1.12f, 10.4f), DeskAt = new(-3.6f, 0, 2.6f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>The rune sets the bone shows (ASCII stand-ins for the carved shapes) and their binder pages.</summary>
    static readonly (string runes, string page, string reading)[] Sets =
    {
        ("|<  X  /|\\", "A-3", "KA-ZOTH-RAEL"), ("<>  ^  |>|", "B-1", "UL-MEKH-SORA"), ("M  /|\\  Y", "B-4", "VEH-ATHUR-NIM"),
        ("X  X  <>", "C-2", "THAAL-UZ-KEM"), ("Y  |<  ^", "C-7", "ORR-SHEBA-LUN"), ("|>|  M  X", "D-5", "NAGH-ESH-TIRU"),
        ("^  <>  |<", "E-1", "MIR-KOTHA-ZEL"), ("/|\\  Y  |>|", "E-6", "SUL-VAAR-OKH"),
    };

    float _timer;                 // ticks until the next venting
    float _vent = -1;             // venting: ticks so far, -1 not venting
    float _reach;                 // how far the gas has got along its line (m from the skull)
    float _cellGas;               // 0..1 how full the cell is
    float _hatchT;                // ticks the shut hatch has held against it
    bool _corner;                 // skull turned to the corner
    int _set;
    DoorNode _hatch = null!;
    Node3D _skull = null!;
    Label3D _runes = null!, _clock = null!;
    readonly List<MeshInstance3D> _beam = new();
    MeshInstance3D _cellFog = null!;
    StandardMaterial3D _fogMat = null!;
    float _rot;                   // the player's rotting (ticks in the gas)
    readonly HashSet<NpcHuman> _rotted = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.4f, 0, SkullAt.Z - 1.4f), SkullAt + new Vector3(0, 0.05f, 0));
    public override float? PhotoFov => 45;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        _timer = Rnd(70 * 60 * 8, Cycle);
        _set = Rng.Next(Sets.Length);
        // ---- the linguists' office
        Kit.Light(new Vector3(-1.5f, H - 0.15f, 2.4f), new Color(1f, 0.96f, 0.88f), 0.9f, 8);
        Model("desk", DeskAt, -90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", DeskAt + new Vector3(0.7f, 0, 0), 90, 1f, false);
        var binder = Model("binder077", DeskAt + new Vector3(0, 0.79f, 0.2f), 10);
        Click(binder, 1.6f, () => A.Ui.ShowDocument("Binder 077-R: Rune Transcriptions", BinderText()));
        Doc("Document SCP-077", DocText, DeskAt + new Vector3(0, 0.79f, -0.35f));
        Doc("Duty Roster 077", Roster, new Vector3(hw - 0.4f, 0.92f, 1.3f));
        Kit.Box(new Vector3(hw - 0.4f, 0.45f, 1.6f), new Vector3(0.6f, 0.9f, 1.2f), AnnexMesh.Solid(new Color(0.4f, 0.41f, 0.43f), 0.5f, 0.6f), 1f, true);
        // the phonetic whiteboard on the -x wall
        // the rune key the linguists keep on the whiteboard (user 2026-12-16: drawn properly): every carved form beside its
        // binder notation, and the reading procedure (whiteboard077.png, tools/annex_assets/runes077.py)
        var wb = new Node3D { Position = new Vector3(-hw + 0.03f, 1.55f, 4.3f), RotationDegrees = new Vector3(0, 90, 0) };
        Root.AddChild(wb);
        var wbFrame = AnnexMesh.Solid(new Color(0.7f, 0.72f, 0.74f), 0.35f, 0.7f);
        AnnexMesh.Box(wb, Vector3.Zero, new Vector3(1.62f, 1.1f, 0.025f), wbFrame);
        var wbFace = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath("whiteboard077.png")), Roughness = 0.35f, MetallicSpecular = 0.6f };
        wb.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.56f, 1.04f) }, MaterialOverride = wbFace, Position = new Vector3(0, 0, 0.017f) });
        AnnexMesh.Box(wb, new Vector3(0, -0.585f, 0.04f), new Vector3(1.5f, 0.02f, 0.07f), wbFrame);   // the pen tray
        foreach (var (dx, c) in new[] { (-0.3f, new Color(0.1f, 0.15f, 0.5f)), (-0.18f, new Color(0.7f, 0.1f, 0.1f)), (-0.05f, new Color(0.1f, 0.1f, 0.1f)) })
            AnnexMesh.Cyl(wb, new Vector3(dx, -0.565f, 0.045f), 0.009f, 0.12f, AnnexMesh.Solid(c, 0.5f), new Vector3(0, 0, 90), 8);
        AnnexMesh.Box(wb, new Vector3(0.3f, -0.56f, 0.045f), new Vector3(0.12f, 0.03f, 0.05f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.9f));   // eraser
        WallMount(wb, "077 whiteboard");
        WallMount(Kit.Plate("NO POTATO PRODUCTS\nIN THIS WING", new Vector3(1.4f, 2.0f, WallT + 0.004f), 0, 0.6f, AnnexPlates.Style.Danger), "077 potato");
        WallMount(Kit.Plate("READING CELL 077\nREADERS: 1 + 2 D-CLASS", new Vector3(-2.2f, 2.3f, CellZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution), "077 cell");
        // the countdown the linguists keep, over the hatch
        _clock = Kit.Readout(new Vector3(0, 2.75f, CellZ - WallT / 2 - 0.03f), 180, 1.3f, 0.3f, new Color(1f, 0.55f, 0.3f), 34);
        // ---- the hatch and the reading cell
        Partition(new Vector3(-hw, 0, CellZ), new Vector3(hw, 0, CellZ), H, AnnexKit.Mat("metal3.jpg"),
            new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 1.8f, 1.6f, 1.2f, 1.9f, true));
        _hatch = Door(new Vector3(0, 0, CellZ), 0, 3);
        var steel = AnnexKit.Mat("metal3.jpg");
        foreach (float x in new[] { -hw + 0.045f, hw - 0.045f }) Kit.Box(new Vector3(x, H / 2, (CellZ + Depth) / 2), new Vector3(0.015f, H - 0.02f, Depth - CellZ - 0.3f), steel, 2f, false);
        Kit.Box(new Vector3(0, H / 2, Depth - 0.02f), new Vector3(Width - 0.1f, H - 0.02f, 0.03f), steel, 2f, false);
        Kit.Light(new Vector3(0, H - 0.15f, 9.0f), new Color(0.92f, 0.95f, 1f), 0.9f, 8);
        // the pedestal, the skull, the boom mic, the camera
        var ped = AnnexMesh.Solid(new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.6f);
        Kit.Cylinder(new Vector3(SkullAt.X, 0.5f, SkullAt.Z), 0.22f, 1.0f, ped, true);
        Kit.Cylinder(new Vector3(SkullAt.X, 1.03f, SkullAt.Z), 0.28f, 0.06f, ped, false);
        _skull = Model("skull077", SkullAt + new Vector3(0, -0.012f, 0), 0);   // its jaw (down to y -0.05) rests on the pedestal top
        ClickBox(SkullAt + new Vector3(0, 0.05f, 0), new Vector3(0.15f, 0.15f, 0.15f), 1.8f, Read);
        ClickBox(new Vector3(SkullAt.X, 0.6f, SkullAt.Z), new Vector3(0.3f, 0.4f, 0.3f), 1.6f, Turn);
        _runes = new Label3D { Position = new Vector3(0, 0.135f, -0.098f), RotationDegrees = new Vector3(0, 180, 0), PixelSize = 0.0007f, FontSize = 40, Modulate = new Color(0.25f, 0.3f, 0.12f), OutlineSize = 0, Billboard = BaseMaterial3D.BillboardModeEnum.Disabled, Text = "" };
        _skull.AddChild(_runes);
        _runes.Visible = false;   // (kept for Describe/tests) the carving shows as drawn glyphs below
        var atlas = TextureCache.Load(AnnexMesh.AssetPath("runes077.png"));
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 0.03f;
            float z = i == 1 ? -0.0805f : -0.0715f;
            var g = new Sprite3D { Texture = atlas, RegionEnabled = true, RegionRect = new Rect2(0, 0, 128, 128), PixelSize = 0.00022f, Modulate = new Color(0.2f, 0.17f, 0.1f), AlphaCut = SpriteBase3D.AlphaCutMode.Discard, Shaded = true, DoubleSided = false,
                Position = new Vector3(x, 0.132f, z - 0.0015f), RotationDegrees = new Vector3(-12, 180 - (i - 1) * 28, 0) };
            _skull.AddChild(g);
            _glyphs[i] = g;
        }
        var dark = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.5f);
        Kit.Cylinder(new Vector3(1.2f, 0.9f, SkullAt.Z), 0.02f, 1.8f, dark, false);
        Kit.Box(new Vector3(0.75f, 1.8f, SkullAt.Z), new Vector3(0.9f, 0.025f, 0.025f), dark, 1f, false);
        Kit.Cylinder(new Vector3(0.32f, 1.62f, SkullAt.Z), 0.035f, 0.32f, AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.6f), false);
        // the camera in the back corner looking at the skull (SecurityCam yaw looks along (-sin, -cos): 67 points it back
        // toward the pedestal; it faced the corner at -140, user 2026-12-16); the monitor stands on the cabinet, not over its edge
        CamFeed(new Vector3(hw - 0.3f, H + CamFlush, Depth - 0.4f), 67, 22, 0, new Vector3(hw - 0.4f, 0.9f, 1.95f), -90);
        DressCell(hw);
        DressOffice(hw);
        // the gas: a cell-filling haze and a beam of rot along the skull's line of sight
        _fogMat = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.45f, 0.1f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        _cellFog = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Width - 0.4f, 1, Depth - CellZ - 0.4f) }, MaterialOverride = _fogMat, Position = new Vector3(0, 0.5f, (CellZ + Depth) / 2), Visible = false };
        Root.AddChild(_cellFog);
        for (int i = 0; i < 30; i++)
        {
            var seg = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.4f, 2.2f, 1.0f) }, MaterialOverride = _fogMat, Visible = false };
            Root.AddChild(seg);
            _beam.Add(seg);
        }
        UpdateRunes();
        // SCP-294 won't make anything with potato in it
        var prev294 = ScpcbD.Game.Scp294Ui.Special;
        ScpcbD.Game.Scp294Ui.Special = (drink, tray) => drink.Contains("potato") || drink.Contains("chips") || drink.Contains("fries") || drink.Contains("vodka") ? false : prev294?.Invoke(drink, tray);
    }

    // ---------------------------------------------------------------- dressing (user 2026-12-16: "model his chamber more")

    /// <summary>The reading cell: floor markings for the reader and the two Class-D, a lectern for the binder, a
    /// "TURN POSITION" arrow by the pedestal, an extraction hood over the skull with its duct, gas detectors with status
    /// lamps, a drain, green rot stains along the skull's line of sight, an eyewash station and a body-bag locker.</summary>
    void DressCell(float hw)
    {
        var n = new Node3D { Name = "Dress077" };
        Root.AddChild(n);
        var steel = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.35f, 0.7f);
        var dark = AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.6f, 0.4f);
        var paint = AnnexMesh.Solid(new Color(0.88f, 0.82f, 0.2f), 0.8f);
        var white = AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.7f);
        var rotStain = AnnexMesh.Solid(new Color(0.15f, 0.19f, 0.08f), 1f);
        // the reader's mark and the two witnesses', painted on the floor in front of the skull
        var reader = SkullAt with { Y = 0 } + new Vector3(0, 0, -1.1f);
        foreach (var (at, label) in new[] { (reader, "READER"), (reader + new Vector3(-0.9f, 0, -0.3f), "D-CLASS"), (reader + new Vector3(0.9f, 0, -0.3f), "D-CLASS") })
        {
            // a painted box round a pair of shoe prints, the role stencilled in front of it (CB's Courier, as paint)
            foreach (int sx in new[] { -1, 1 }) AnnexMesh.Box(n, at + new Vector3(sx * 0.09f, 0.0025f, 0), new Vector3(0.08f, 0.003f, 0.24f), paint);
            foreach (var (c, sz) in new[] { (new Vector3(0, 0, -0.2f), new Vector3(0.5f, 0.003f, 0.03f)), (new Vector3(0, 0, 0.2f), new Vector3(0.5f, 0.003f, 0.03f)), (new Vector3(-0.235f, 0, 0), new Vector3(0.03f, 0.003f, 0.37f)), (new Vector3(0.235f, 0, 0), new Vector3(0.03f, 0.003f, 0.37f)) })
                AnnexMesh.Box(n, at + c + new Vector3(0, 0.002f, 0), sz, paint);
            n.AddChild(FloorText(label, at + new Vector3(0, 0.0045f, -0.33f), 0.0024f));
        }
        // the lectern the binder goes on while reading
        var lec = reader + new Vector3(0.55f, 0, 0.35f);
        Kit.Box(lec + new Vector3(0, 0.5f, 0), new Vector3(0.06f, 1.0f, 0.06f), steel, 1f, false);
        Kit.Box(lec + new Vector3(0, 0.02f, 0), new Vector3(0.4f, 0.04f, 0.4f), steel, 1f, true);
        AnnexMesh.Box(n, lec + new Vector3(0, 1.03f, 0), new Vector3(0.42f, 0.02f, 0.32f), dark, new Vector3(-20, 0, 0));
        AnnexMesh.Box(n, lec + new Vector3(0, 1.02f, -0.15f), new Vector3(0.42f, 0.04f, 0.02f), dark, new Vector3(-20, 0, 0));
        // the turning arrow: a curved yellow arrow round the pedestal and the corner it should face
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.Pi * 0.9f + i * 0.13f;
            AnnexMesh.Box(n, SkullAt with { Y = 0.0025f } + new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f), new Vector3(0.05f, 0.004f, 0.06f), paint, new Vector3(0, -Mathf.RadToDeg(a), 0));
        }
        n.AddChild(FloorText("TURN TO CORNER\nIN EMERGENCY", SkullAt with { Y = 0.0045f } + new Vector3(-0.95f, 0, 0.2f), 0.0018f));
        // the arrow's head at the end of the curve
        float ae = Mathf.Pi * 0.9f + 9 * 0.13f;
        var tip = SkullAt with { Y = 0.0025f } + new Vector3(Mathf.Cos(ae + 0.15f) * 0.5f, 0, Mathf.Sin(ae + 0.15f) * 0.5f);
        foreach (int sd in new[] { -1, 1 }) AnnexMesh.Box(n, tip, new Vector3(0.04f, 0.003f, 0.16f), paint, new Vector3(0, -Mathf.RadToDeg(ae) + sd * 35, 0));
        // an extraction hood over the pedestal on a square duct to the ceiling
        var hood = new Node3D { Position = SkullAt with { Y = H - 0.6f } };
        n.AddChild(hood);
        AnnexMesh.Cyl(hood, Vector3.Zero, 0.42f, 0.3f, steel, null, 4, 0.16f).RotationDegrees = new Vector3(0, 45, 0);
        AnnexMesh.Box(hood, new Vector3(0, 0.3f + 0.15f, 0), new Vector3(0.24f, 0.6f, 0.24f), steel);
        AnnexMesh.Cyl(hood, new Vector3(0, -0.16f, 0), 0.43f, 0.02f, dark, null, 4).RotationDegrees = new Vector3(0, 45, 0);
        // gas detectors on the side walls, a green lamp lit, red dark
        foreach (var (at, yaw) in new[] { (new Vector3(-hw + 0.07f, 1.7f, 8.0f), 90f), (new Vector3(hw - 0.07f, 1.7f, 11.2f), -90f) })
        {
            var d = new Node3D { Position = at, RotationDegrees = new Vector3(0, yaw, 0) };
            n.AddChild(d);
            AnnexMesh.Box(d, new Vector3(0, 0, 0.03f), new Vector3(0.18f, 0.26f, 0.06f), white);
            AnnexMesh.Box(d, new Vector3(0, 0.04f, 0.062f), new Vector3(0.12f, 0.06f, 0.004f), dark);
            AnnexMesh.Cyl(d, new Vector3(-0.04f, -0.07f, 0.064f), 0.014f, 0.01f, AnnexMesh.Solid(new Color(0.1f, 0.9f, 0.2f), 0.3f, 0f, 1.2f), new Vector3(90, 0, 0), 10);
            AnnexMesh.Cyl(d, new Vector3(0.04f, -0.07f, 0.064f), 0.014f, 0.01f, AnnexMesh.Solid(new Color(0.35f, 0.05f, 0.05f), 0.3f), new Vector3(90, 0, 0), 10);
            var lab = new Label3D { Text = "077-1 GAS", FontSize = 30, PixelSize = 0.0012f, Modulate = new Color(0.1f, 0.1f, 0.1f), OutlineSize = 0, Position = new Vector3(0, 0.1f, 0.062f) };
            d.AddChild(lab);
        }
        // a floor drain, and green rot stains on the floor and wall in the skull's line of sight (it faces -z, the hatch)
        Kit.Box(new Vector3(-2.2f, 0.004f, 9.0f), new Vector3(0.3f, 0.008f, 0.3f), dark, 1f, false);
        for (int i = 0; i < 4; i++) Kit.Box(new Vector3(-2.31f + i * 0.075f, 0.0105f, 9.0f), new Vector3(0.02f, 0.002f, 0.28f), steel, 1f, false);   // on the drain plate (top 0.0085)
        var rng = new System.Random(770);
        for (int i = 0; i < 7; i++)
        {
            // flat opaque stains, each a hair above the last so overlaps don't fight
            var at = new Vector3((float)rng.NextDouble() * 1.6f - 0.8f, 0.0015f + i * 0.0016f, SkullAt.Z - 1.9f - i * 0.5f);
            AnnexMesh.Cyl(n, at, 0.16f + (float)rng.NextDouble() * 0.08f, 0.0006f, i % 2 == 0 ? rotStain : AnnexMesh.Solid(new Color(0.2f, 0.24f, 0.11f), 1f), null, 20).Scale = new Vector3(1.3f, 1, 1);
        }
        // eyewash station and a body-bag locker by the hatch
        var eye = new Vector3(hw - 0.12f, 1.1f, CellZ + 0.9f);
        Kit.Box(eye, new Vector3(0.08f, 0.5f, 0.35f), AnnexMesh.Solid(new Color(0.1f, 0.55f, 0.25f), 0.6f), 1f, false);
        AnnexMesh.Cyl(n, eye + new Vector3(-0.1f, -0.12f, 0), 0.06f, 0.04f, AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.1f), 0.6f), null, 16);
        var el = new Label3D { Text = "EYEWASH", FontSize = 28, PixelSize = 0.0012f, Modulate = Colors.White, OutlineSize = 0, Position = eye + new Vector3(-0.042f, 0.15f, 0), RotationDegrees = new Vector3(0, -90, 0) };
        n.AddChild(el);
        Model("locker", new Vector3(-hw + 0.35f, 0, CellZ + 0.75f), 270, true);
        WallMount(Kit.Plate("BODY BAGS\nLEVEL 3 PPE", new Vector3(-hw + 0.06f, 2.05f, CellZ + 0.75f), 90, 0.38f, AnnexPlates.Style.White), "077 bags");
    }

    /// <summary>Floor paint in CB's own face (Courier New Bold, GFX/font/courbd): yellow, matte, lit like the floor,
    /// reading toward the hatch (-z). 'px' is the size of one font pixel in metres.</summary>
    static Label3D FloorText(string text, Vector3 at, float px)
    {
        var l = new Label3D { Text = text, FontSize = 64, PixelSize = px, Modulate = new Color(0.86f, 0.74f, 0.16f), OutlineSize = 0, Shaded = true, DoubleSided = false,
            AlphaCut = Label3D.AlphaCutMode.Discard, Position = at, RotationDegrees = new Vector3(-90, 180, 0), LineSpacing = -6 };
        if (AnnexPlates.Courier is { } f) l.Font = f;
        return l;
    }

    /// <summary>The linguists' office: a bookcase of linguistics references, a filing cabinet, a reel-to-reel recorder on a
    /// side table (every reading is taped), an intercom speaker under the window, a coat rack with hazmat hoods.</summary>
    void DressOffice(float hw)
    {
        var n = new Node3D { Name = "Office077" };
        Root.AddChild(n);
        var steel = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.35f, 0.7f);
        var dark = AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.6f, 0.4f);
        Model("bookcase", new Vector3(-3.8f, 0, 0.45f), 180, true);
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-2.4f, 0, 0.42f), 180, 1f, true);   // a filing cabinet
        // the side table with the reel-to-reel
        var tb = new Vector3(-hw + 0.4f, 0, 1.3f);
        Kit.Box(tb + new Vector3(0, 0.7f, 0), new Vector3(0.6f, 0.03f, 0.7f), steel, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(tb + new Vector3(sx * 0.27f, 0.35f, sz * 0.32f), new Vector3(0.03f, 0.7f, 0.03f), steel, 1f, false);
        var rec = new Node3D { Position = tb + new Vector3(0, 0.715f, 0), RotationDegrees = new Vector3(0, 90, 0) };
        n.AddChild(rec);
        AnnexMesh.Box(rec, new Vector3(0, 0.06f, 0), new Vector3(0.42f, 0.12f, 0.32f), AnnexMesh.Solid(new Color(0.55f, 0.5f, 0.42f), 0.6f));
        foreach (float dx in new[] { -0.11f, 0.11f })
        {
            AnnexMesh.Cyl(rec, new Vector3(dx, 0.125f, -0.03f), 0.085f, 0.01f, dark, null, 24);
            AnnexMesh.Cyl(rec, new Vector3(dx, 0.132f, -0.03f), 0.02f, 0.008f, steel, null, 12);
        }
        for (int i = 0; i < 4; i++) AnnexMesh.Box(rec, new Vector3(-0.09f + i * 0.06f, 0.123f, 0.11f), new Vector3(0.04f, 0.012f, 0.03f), steel);   // keys
        AnnexMesh.Box(rec, new Vector3(0, 0.1f, -0.03f), new Vector3(0.22f, 0.003f, 0.006f), AnnexMesh.Solid(new Color(0.25f, 0.18f, 0.12f), 0.8f));   // the tape between reels
        for (int i = 0; i < 5; i++) AnnexMesh.Box(n, tb + new Vector3(0.18f, 0.74f + i * 0.022f, 0.22f), new Vector3(0.12f, 0.02f, 0.12f), AnnexMesh.Solid(new Color(0.85f, 0.83f, 0.78f), 0.8f));   // boxed tapes
        // the intercom under the observation window
        var ic = new Node3D { Position = new Vector3(2.6f, 1.0f, CellZ - WallT / 2 - 0.005f), RotationDegrees = new Vector3(0, 180, 0) };
        n.AddChild(ic);
        AnnexMesh.Box(ic, new Vector3(0, 0, 0.02f), new Vector3(0.22f, 0.3f, 0.04f), steel);
        for (int i = 0; i < 6; i++) AnnexMesh.Box(ic, new Vector3(0, 0.07f - i * 0.022f, 0.042f), new Vector3(0.15f, 0.008f, 0.004f), dark);
        AnnexMesh.Cyl(ic, new Vector3(0, -0.1f, 0.045f), 0.022f, 0.012f, AnnexMesh.Solid(new Color(0.75f, 0.12f, 0.1f), 0.5f), new Vector3(90, 0, 0), 14);
        // a coat rack with two hazmat hoods by the door
        var cr = new Vector3(hw - 0.4f, 0, 3.6f);
        Kit.Cylinder(cr + new Vector3(0, 0.9f, 0), 0.02f, 1.8f, dark, false);
        Kit.Cylinder(cr + new Vector3(0, 0.02f, 0), 0.2f, 0.04f, dark, false);
        var hoodM = AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.15f), 0.7f);
        foreach (float a in new[] { 0f, 2.2f })
        {
            var h = cr + new Vector3(Mathf.Cos(a) * 0.12f, 1.55f, Mathf.Sin(a) * 0.12f);
            AnnexMesh.Ball(n, h, 0.12f, hoodM, new Vector3(1f, 1.3f, 1f));
            AnnexMesh.Box(n, h + new Vector3(Mathf.Cos(a) * 0.1f, 0.02f, Mathf.Sin(a) * 0.1f), new Vector3(0.12f, 0.1f, 0.12f), AnnexMesh.Solid(new Color(0.6f, 0.75f, 0.8f, 0.6f), 0.1f), new Vector3(0, -Mathf.RadToDeg(a), 0));
        }
    }

    string BinderText()
    {
        var s = "Rune sets observed on SCP-077, with the transcriptions to read aloud. A set changes after every reading.\nRead EXACTLY. Struck-out pages killed their readers.\n\n";
        foreach (var (runes, page, reading) in Sets) s += $"Page {page}:   {runes}\n    read:  {reading}\n\n";
        s += "Page B-2:   X  ^  M\n    read:  ~~GHAL-TEM-ORA~~  (DO NOT USE - see Incident 077-9)\n\nPage D-1:   <>  <>  Y\n    read:  ~~SHEM-ULK-AZA~~  (DO NOT USE)\n";
        return s;
    }

    /// <summary>The binder notation tokens, in the order of the glyphs in runes077.png.</summary>
    static readonly string[] RuneTokens = { "|<", "X", "/|\\", "<>", "^", "|>|", "M", "Y" };
    readonly Sprite3D?[] _glyphs = new Sprite3D?[3];

    void UpdateRunes()
    {
        _runes.Text = Sets[_set].runes;
        var toks = Sets[_set].runes.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < 3 && i < toks.Length; i++)
        {
            int k = System.Array.IndexOf(RuneTokens, toks[i]);
            if (_glyphs[i] is { } g && k >= 0) g.RegionRect = new Rect2(k * 128, 0, 128, 128);
        }
    }

    // ---------------------------------------------------------------- reading it

    void Read()
    {
        if (Player.KillTimer < 0) return;
        var shown = Sets[_set];
        // four transcriptions to choose from, the right one among them
        var picks = Enumerable.Range(0, Sets.Length).Where(i => i != _set).OrderBy(_ => Rng.Next()).Take(3).Append(_set).OrderBy(_ => Rng.Next()).ToList();
        var opts = picks.Select(i => $"Page {Sets[i].page}: \"{Sets[i].reading}\"").Append("Step away").ToArray();
        A.Ui.ShowDialog("", $"The runes cut into the bone read:   {shown.runes}\nWhich transcription do you read aloud?", opts, k =>
        {
            A.Ui.CloseDialog();
            if (k < 0 || k >= picks.Count) return;
            Reading(picks[k] == _set);
        });
    }

    void Reading(bool right)
    {
        // every reading costs something
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 700);
        Drinks.VomitTimer = Mathf.Max(Drinks.VomitTimer, 0);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 2);
        string cost = "The words taste of earth. Your stomach turns over and the room swims.";
        if (Rng.Next(100) < 30) { Player.Injuries = Mathf.Max(Player.Injuries, 0.3f); cost += " Something warm runs from your nose - blood."; }
        if (!right)
        {
            _timer = Mathf.Max(70 * 20, _timer - 70 * 60 * 2);
            Say("The syllables are wrong in your mouth - the skull's jaw creaks, and a breath of green seeps from its nose. You've made it worse. " + cost, 7);
            Sound("SFX\\General\\Hiss.ogg", SkullAt, 6, 0.6f);
            return;
        }
        int readers = A.Humans.Concat(NpcHuman.All).Distinct().Count(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.InParty && h.Role == HumanRole.ClassD && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 5);
        if (readers >= 1) { _timer = Cycle; Say($"You read; {(readers == 1 ? "the Class-D beside you reads" : "the Class-D read")} the responses after you, voices shaking. The runes on the bone fade and re-form. It will be quiet for a long while. " + cost, 8); }
        else { _timer = Mathf.Min(Cycle, _timer + SoloBuy); Say("You read it through alone. The runes fade and re-form - it's quieter, for a few minutes. It wanted more voices than one. " + cost, 8); }
        if (_vent >= 0) { _vent = VentFor; }   // mid-vent: it stops pouring and the gas starts to settle
        _set = (_set + 1 + Rng.Next(Sets.Length - 1)) % Sets.Length;
        UpdateRunes();
        if (Log) GD.Print($"[077] read ({readers} readers) timer {_timer / 70:0}s");
    }

    void Turn()
    {
        _corner = !_corner;
        _skull.RotationDegrees = new Vector3(0, _corner ? 135 : 0, 0);
        Sound("SFX\\Interact\\PickItem0.ogg", SkullAt, 3);
        Say(_corner ? "You turn the skull on its pedestal until it stares into the corner of the cell." : "You turn the skull back to face the hatch.", 3);
    }

    // ---------------------------------------------------------------- the rot

    /// <summary>The gas's line: from the skull toward the hatch (and beyond), or into the corner.</summary>
    Vector3 Facing => _corner ? new Vector3(0.7071f, 0, 0.7071f) : new Vector3(0, 0, -1);

    void TickVent(float ft)
    {
        if (_vent < 0)
        {
            _timer -= ft;
            if (_timer > 0) return;
            _vent = 0; _reach = 0; _hatchT = 0;
            SayNear(W(SkullAt), "The skull's jaw drops open. A thick green fog rolls out of it, low and slow, and the air fills with a smell like a sack of potatoes gone to black slime.", 7, 14);
            Sound("SFX\\General\\Hiss.ogg", SkullAt, 12);
            if (Log) GD.Print("[077] venting");
            return;
        }
        _vent += ft;
        bool pouring = _vent < VentFor;
        float max = _corner ? 2.2f : 60f;
        // the hatch holds the line back, for a while
        float hatchDist = SkullAt.Z - CellZ;
        if (!_corner && !_hatch.Open && _reach >= hatchDist - 0.3f)
        {
            max = hatchDist - 0.3f;
            if (pouring && (_hatchT += ft) > HatchHolds)
            {
                _hatch.Locked = false; _hatch.Open = true;
                SayNear(_hatch.GlobalPosition, "The hatch bulges, then bursts open with a wet crack. The green comes pouring through.", 6, 15);
                Sound("SFX\\Room\\TunnelBurst.ogg", new Vector3(0, 1, CellZ), 14);
            }
        }
        if (!_corner && Entrance != null && !Entrance.Open && _reach > SkullAt.Z) max = Mathf.Min(max, SkullAt.Z - 0.3f);
        _reach = pouring ? Mathf.Min(max, _reach + GasSpeed * ft) : Mathf.Max(0, _reach - GasSpeed * 1.5f * ft);
        _cellGas = pouring ? Mathf.Min(1, _cellGas + ft / (70 * 25)) : Mathf.Max(0, _cellGas - ft / (70 * 30));
        if (!pouring && _reach <= 0 && _cellGas <= 0) { _vent = -1; _timer = Cycle; if (Log) GD.Print("[077] settled"); }
    }

    bool InGas(Vector3 local)
    {
        if (_vent < 0) return false;
        // the cell, up to the gas level
        if (local.Z > CellZ && InsideLocal(local) && local.Y < _cellGas * 2.2f + 0.3f && _cellGas > 0.05f) return true;
        // the line of sight
        var rel = local - SkullAt; rel.Y = 0;
        float along = rel.Dot(Facing);
        if (along < 0 || along > _reach) return false;
        float side = (rel - Facing * along).Length();
        return side < 1.3f + along * 0.04f;
    }

    void DrawGas()
    {
        bool on = _vent >= 0;
        _cellFog.Visible = on && _cellGas > 0.02f;
        if (_cellFog.Visible) { float h = _cellGas * 2.2f + 0.05f; _cellFog.Scale = new Vector3(1, h, 1); _cellFog.Position = new Vector3(0, h / 2, (CellZ + Depth) / 2); }
        for (int i = 0; i < _beam.Count; i++)
        {
            float d = i * 1.0f + 0.5f;
            var seg = _beam[i];
            seg.Visible = on && d < _reach;
            if (!seg.Visible) continue;
            float w = 1.0f + d * 0.08f;
            seg.Position = SkullAt with { Y = 1.1f } + Facing * d;
            seg.Rotation = new Vector3(0, Mathf.Atan2(Facing.X, Facing.Z), 0);
            seg.Scale = new Vector3(w, 1, 1);
        }
        var c = _fogMat.AlbedoColor; c.A = 0.24f + 0.05f * Mathf.Sin(Time.GetTicksMsec() / 400f); _fogMat.AlbedoColor = c;
    }

    void TickRot(float ft)
    {
        if (_vent < 0) { _rot = 0; return; }
        if (Player.KillTimer >= 0 && InGas(PlayerLocal + Vector3.Up * 0.3f))
        {
            if (_rot == 0) Say("It's on your skin. Your hands are going soft and dark at the knuckles.", 4);
            _rot += ft;
            A.Ui.Tint(new Color(0.25f, 0.35f, 0.05f, Mathf.Clamp(_rot / 210f, 0, 0.75f)));
            Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f);
            if (_rot > 70 * 3)
                Player.KillAs(DeathKind.Choke, null, "Subject D-9341: a puddle of black, wet organic matter found in the path of the SCP-077-1 release, smelling strongly of blighted potatoes. Identified by the jumpsuit.");
        }
        else _rot = Mathf.Max(0, _rot - ft * 2);
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || _rotted.Contains(h)) continue;
            if (!InGas(L(h.GlobalPosition) + Vector3.Down * 0.3f)) continue;
            _rotted.Add(h);
            h.Die();
            SayNear(h.GlobalPosition, $"{h.DisplayName} walks into the green and slumps; by the time they hit the floor they're coming apart.", 5);
        }
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickVent(ft);
        TickRot(ft);
        DrawGas();
        _clock.Text = _vent >= 0 ? "VENTING" : $"NEXT READING {(int)(_timer / 70 / 60)}:{(int)(_timer / 70 % 60):00}";
        _clock.Modulate = _vent >= 0 || _timer < 70 * 120 ? new Color(1f, 0.3f, 0.25f) : new Color(1f, 0.6f, 0.3f);
    }

    public override string Describe() => $"timer {_timer / 70:0}s vent {_vent / 70:0.0} reach {_reach:0.0} cell {_cellGas:0.00} hatch {(_hatch.Open ? "open" : $"shut {_hatchT / 70:0}s")} corner {_corner} set {Sets[_set].page} rot {_rot / 70:0.0}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "vent": _timer = 70; _hatch.Open = true; if (Entrance != null) Entrance.Open = true; Player.Teleport(W(new Vector3(2.8f, 1.4f, 2.0f)), Mathf.DegToRad(RootYawDeg + 200)); break;
            case "ventshut": _timer = 70; Player.Teleport(W(new Vector3(2.8f, 1.4f, 2.0f)), Mathf.DegToRad(RootYawDeg + 200)); break;
            case "corner": _timer = 70; Turn(); Player.Teleport(W(new Vector3(-2.5f, 1.4f, CellZ + 1.2f)), Mathf.DegToRad(RootYawDeg + 160)); break;
            case "read": Player.Teleport(W(SkullAt + new Vector3(0, 0.3f, -1.1f)), Mathf.DegToRad(RootYawDeg + 180)); Read(); break;
            case "skull": Kit.Light(SkullAt + new Vector3(0.3f, 0.5f, -0.6f), Colors.White, 1.5f, 3); Player.Teleport(W(SkullAt + new Vector3(-0.35f, -1.12f, -0.6f)), Mathf.DegToRad(RootYawDeg + 150)); Player.SetPitch(-0.3f); break;
            case "skullside": Kit.Light(SkullAt + new Vector3(0.6f, 0.4f, -0.3f), Colors.White, 1.5f, 3); Player.Teleport(W(SkullAt + new Vector3(-0.6f, -1.12f, 0.1f)), Mathf.DegToRad(RootYawDeg + 95)); Player.SetPitch(-0.3f); break;
            case "office": Player.Teleport(W(new Vector3(2.5f, 0, 4.4f)), Mathf.DegToRad(RootYawDeg + 50)); break;
            case "cell": Player.Teleport(W(new Vector3(3.6f, 0, CellZ + 0.8f)), Mathf.DegToRad(RootYawDeg + 150)); break;
            case "view": Player.Teleport(W(new Vector3(0.8f, 1.4f, CellZ + 1.3f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        GD.Print($"[077] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-077

Object Class: Euclid

Special Containment Procedures: SCP-077 is kept on a pedestal in Reading Cell 077, a steel-lined room behind a pressure hatch. At intervals of approximately fifteen minutes SCP-077 must be read: the runes on its surface are matched to the transcriptions in Binder 077-R and read aloud by a qualified linguist and two (2) D-class respondents. Personnel must never stand in SCP-077's line of sight while it is unread. No potato products of any kind are permitted in the wing.

Description: SCP-077 is a human skull covered in runes which change over time. If it is not read, SCP-077 releases SCP-077-1, a dense green gas which travels only along SCP-077's line of sight. Organic matter exposed to SCP-077-1 decays within seconds into a material resembling potatoes affected by late blight.

Readings cause nausea, disorientation and, occasionally, nosebleeds in the readers. Incorrect readings shorten the interval.";

    const string Roster = @"Duty Roster - Reading Cell 077

06:00  Dr. Petrov (lead) + D-1102, D-1187
06:15  Dr. Petrov + D-1102, D-1187
06:30  Dr. Amari + D-1144, D-1190
06:45  Dr. Amari + D-1144, D-1190
07:00  Dr. Amari + D-1190, [D-1144 - medical]
07:15  -- EVACUATED --

Reminder: one voice is not enough. It wants a congregation.";
}
