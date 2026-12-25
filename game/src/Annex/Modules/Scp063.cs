using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-063 "The World's Best TothBrush" (Kain Pathos Crow). Entrance Zone personnel quarters: Dr. ███'s room (bed, desk,
/// wardrobe, locked wall safe) and the en-suite, where the brush sits in its cup, overdue - a 0.6 m ring of warped, dusted
/// sink round it.
/// User-approved card 2026-12-14: the brush destroys dead, inorganic matter it's held to. Hold the use button with it
/// against a shut door (~15 s, any lock: a hole that stays), a safe or locker (~5 s), a corpse (~4 s: SCP-049 gets
/// nothing from it), SCP-173 (concrete: ~20 s of contact in all, and it moves when you blink). Living things are immune;
/// so are walls and floors (it would never stop). Upkeep: brush your teeth with it (use it pointing at nothing) at least
/// every 20 real minutes, or it starts to radiate: every so often an item in the inventory warps to dust. Left on the
/// floor while overdue, a dust ring grows round it and eats what lies there.
/// Brick structure (SCP-064) uses: <see cref="Scrubbing"/>.
/// </summary>
public sealed class Scp063 : AnnexModule
{
    public override string Number => "063";
    public override string Title => "\"The World's Best TothBrush\"";
    public override string Zone => "EZ";
    public override string ObjectClass => "Safe";
    public override float Width => 9f;
    public override float Depth => 10f;
    public override int EntranceKey => 2;   // personnel quarters: Level 2

    const float H = 2.8f, BathZ = 7.4f, BathX = 0.6f, BathDoorX = 1.9f;   // a small en-suite in the back corner
    const float WoodW = 0.94f, WoodH = 2.1f;   // the en-suite's plain wooden door (user 2026-12-15: not a containment door)
    Node3D _woodPivot = null!, _woodLeaf = null!;
    float _woodAng, _woodGoal;
    bool _woodGone;

    /// <summary>A hinged, panelled wooden door in a painted frame, swinging into the bathroom. Click to open or shut;
    /// SCP-063 scrubs it away like any other door.</summary>
    void BuildWoodDoor()
    {
        var wood = AnnexKit.Mat("wood.jpg", new Color(1f, 0.8f, 0.6f));
        var dark = AnnexKit.Mat("wood.jpg", new Color(0.78f, 0.6f, 0.45f));
        var frame = AnnexMesh.Solid(new Color(0.9f, 0.89f, 0.85f), 0.7f);
        var brass = AnnexMesh.Solid(new Color(0.75f, 0.6f, 0.3f), 0.35f, 0.8f);
        float x0 = BathDoorX - WoodW / 2, x1 = BathDoorX + WoodW / 2;
        // the frame: jambs and head lining the hole, casings standing 1 cm proud of each face
        Kit.Box(new Vector3(x0 + 0.02f, WoodH / 2, BathZ), new Vector3(0.04f, WoodH, WallT - 0.004f), frame, 1f, false);
        Kit.Box(new Vector3(x1 - 0.02f, WoodH / 2, BathZ), new Vector3(0.04f, WoodH, WallT - 0.004f), frame, 1f, false);
        Kit.Box(new Vector3(BathDoorX, WoodH - 0.02f, BathZ), new Vector3(WoodW - 0.08f, 0.04f, WallT - 0.004f), frame, 1f, false);
        foreach (float f in new[] { -1f, 1f })
        {
            float z = BathZ + f * (WallT / 2 + 0.006f);
            Kit.Box(new Vector3(x0 - 0.035f, (WoodH + 0.07f) / 2, z), new Vector3(0.07f, WoodH + 0.07f, 0.012f), frame, 1f, false);
            Kit.Box(new Vector3(x1 + 0.035f, (WoodH + 0.07f) / 2, z), new Vector3(0.07f, WoodH + 0.07f, 0.012f), frame, 1f, false);
            Kit.Box(new Vector3(BathDoorX, WoodH + 0.035f, z), new Vector3(WoodW, 0.07f, 0.012f), frame, 1f, false);
        }
        // the leaf, hinged on its left edge, swinging in (+z)
        float lw = WoodW - 0.09f, lh = WoodH - 0.05f;
        _woodPivot = new Node3D { Position = new Vector3(x0 + 0.045f, 0, BathZ + 0.04f) };
        Root.AddChild(_woodPivot);
        _woodLeaf = Kit.Box(new Vector3(lw / 2, 0.01f + lh / 2, 0), new Vector3(lw, lh, 0.042f), wood, 1f, true, _woodPivot);
        // raised panels on both faces, two tall over one short, and a brass knob set each side
        foreach (float f in new[] { -1f, 1f })
        {
            float z = f * 0.025f;
            Kit.Box(new Vector3(lw * 0.27f, 1.38f, z), new Vector3(lw * 0.34f, 1.05f, 0.008f), dark, 1f, false, _woodPivot);
            Kit.Box(new Vector3(lw * 0.73f, 1.38f, z), new Vector3(lw * 0.34f, 1.05f, 0.008f), dark, 1f, false, _woodPivot);
            Kit.Box(new Vector3(lw / 2, 0.42f, z), new Vector3(lw * 0.8f, 0.5f, 0.008f), dark, 1f, false, _woodPivot);
            AnnexMesh.Cyl(_woodPivot, new Vector3(lw - 0.07f, 1.0f, f * 0.045f), 0.008f, 0.04f, brass, new Vector3(90, 0, 0), 10);
            AnnexMesh.Ball(_woodPivot, new Vector3(lw - 0.07f, 1.0f, f * 0.07f), 0.028f, brass);
            Kit.Box(new Vector3(lw - 0.07f, 1.0f, f * 0.0235f), new Vector3(0.06f, 0.15f, 0.003f), brass, 1f, false, _woodPivot);
        }
        // hinges on the frame side
        foreach (float y in new[] { 0.3f, 1.8f }) AnnexMesh.Cyl(_woodPivot, new Vector3(-0.006f, y, 0.022f), 0.009f, 0.1f, brass, null, 10);
        Click(new Vector3(BathDoorX, 1.0f, BathZ), 1.6f, ToggleWood, () => !_woodGone);
    }

    void ToggleWood()
    {
        if (Inv.SelectedItem?.Data.TempName == "brush063") { StartScrub(_woodPivot, "wood"); return; }
        bool open = _woodGoal < 1;
        _woodGoal = open ? 95 : 0;
        Sfx.Play3D(_woodPivot, open ? "SFX\\Door\\WoodenDoorOpen.ogg" : "SFX\\Door\\WoodenDoorClose.ogg", 6, 0.9f);
    }

    void TickWood(float ft)
    {
        if (_woodGone || Mathf.IsEqualApprox(_woodAng, _woodGoal)) return;
        _woodAng = Mathf.MoveToward(_woodAng, _woodGoal, ft * 3.2f);
        _woodPivot.RotationDegrees = new Vector3(0, -_woodAng, 0);
    }
    const float Overdue = 70 * 60 * 20;   // 20 real minutes, in 1/70 s ticks
    static readonly Vector3 SafeAt = new(-4.5f + 0.02f, 1.4f, 3.6f), CupAt = new(2.6f, 1.07f, 9.88f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>What the brush is being held against right now (for other modules: 064's bricks).</summary>
    public static Node3D? Scrubbing;

    ItemNode? _brush;
    float _since;           // ticks since the teeth were last brushed
    float _warpT;
    float _scrubT, _173T;
    Node3D? _target;
    string _targetKind = "";
    bool _safeOpen;
    Node3D _safeDoor = null!;
    MeshInstance3D? _ring;
    float _ringR;
    readonly HashSet<DoorNode> _holes = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.6f, 0, 8.5f), CupAt + new Vector3(0, -0.3f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        // ---- the bedroom
        Kit.Light(new Vector3(0, H - 0.15f, 3.0f), new Color(1f, 0.93f, 0.82f), 0.8f, 7);
        Kit.Box(new Vector3(0.5f, 0.005f, 3.2f), new Vector3(2.6f, 0.01f, 1.8f), AnnexMesh.Solid(new Color(0.35f, 0.18f, 0.15f), 1f), 1f, false);   // a rug
        Model("bed", new Vector3(hw - 1.1f, 0, 4.4f), 180, true);
        Model("desk", new Vector3(-hw + 0.7f, 0, 1.4f), -90, true);
        Model("chair048", new Vector3(-hw + 1.3f, 0, 1.4f), 90, true);   // facing the desk
        Model("bookcase", new Vector3(hw - 0.3f, 0, 1.4f), 90, true);
        Model("cabinet041", new Vector3(-hw + 0.35f, 0, 5.4f), 90, true);   // the wardrobe
        // the wall safe: a steel door set in the wall, a dial
        var steel = AnnexMesh.Solid(new Color(0.35f, 0.36f, 0.38f), 0.5f, 0.6f);
        // the body: a hollow steel box (back, top, bottom, sides), so what's inside shows once the door is gone
        var inner = AnnexMesh.Solid(new Color(0.5f, 0.5f, 0.52f), 0.6f, 0.3f);
        Kit.Light(SafeAt + new Vector3(0.12f, 0.12f, 0), new Color(1f, 0.95f, 0.85f), 0.12f, 0.32f, false, false);
        Kit.Collider(SafeAt + new Vector3(0.12f, -0.235f, 0), new Vector3(0.24f, 0.03f, 0.6f));   // the floor of the safe: what's in it stays in it
        Kit.Box(SafeAt + new Vector3(0.015f, 0, 0), new Vector3(0.03f, 0.5f, 0.6f), inner, 1f, false);
        foreach (int sy in new[] { -1, 1 }) Kit.Box(SafeAt + new Vector3(0.12f, sy * 0.235f, 0), new Vector3(0.24f, 0.03f, 0.6f), inner, 1f, false);
        foreach (int sz in new[] { -1, 1 }) Kit.Box(SafeAt + new Vector3(0.12f, 0, sz * 0.285f), new Vector3(0.24f, 0.44f, 0.03f), inner, 1f, false);
        _safeDoor = Kit.Box(SafeAt + new Vector3(0.25f, 0, 0), new Vector3(0.03f, 0.46f, 0.56f), steel, 1f, false);
        var dial = Kit.Cylinder(SafeAt + new Vector3(0.275f, 0.05f, 0.1f), 0.05f, 0.03f, AnnexMesh.Solid(new Color(0.7f, 0.7f, 0.72f), 0.4f, 0.8f), false);
        dial.RotationDegrees = new Vector3(0, 0, 90);
        dial.Reparent(_safeDoor, true);   // the dial goes with the door
        Click(SafeAt + new Vector3(0.3f, 0, 0), 1.5f, ClickSafe, () => !_safeOpen);
        Doc("Document SCP-063", DocText, new Vector3(-hw + 0.7f, 0.79f, 1.2f));
        // ---- the en-suite: a small tiled bathroom in the back corner (sink and mirror, toilet, shower)
        var tile = AnnexKit.Mat("whitewall.jpg");
        Partition(new Vector3(BathX, 0, BathZ), new Vector3(hw, 0, BathZ), H, tile, new AnnexKit.Hole(BathDoorX - BathX - WoodW / 2, WoodW, 0, WoodH));
        Partition(new Vector3(BathX, 0, BathZ), new Vector3(BathX, 0, Depth), H, tile);
        BuildWoodDoor();
        Kit.Light(new Vector3(2.6f, H - 0.15f, 8.7f), new Color(0.95f, 0.98f, 1f), 0.7f, 4);
        var wtile = AnnexMesh.Tex("tilefloor.jpg", 1f, 0.5f, 0, new Color(0.92f, 0.95f, 0.97f));
        float bx0 = BathX + WallT / 2, bz0 = BathZ + WallT / 2, bw = hw - bx0;
        // tiles to 1.4 m on all four walls, a small-tile floor
        Kit.Box(new Vector3((bx0 + hw) / 2, 0.71f, Depth - 0.012f), new Vector3(bw - 0.02f, 1.38f, 0.006f), wtile, 1f, false);
        Kit.Box(new Vector3(hw - 0.012f, 0.71f, (bz0 + Depth) / 2), new Vector3(0.006f, 1.38f, Depth - bz0 - 0.02f), wtile, 1f, false);
        Kit.Box(new Vector3(bx0 + 0.012f, 0.71f, (bz0 + Depth) / 2), new Vector3(0.006f, 1.38f, Depth - bz0 - 0.02f), wtile, 1f, false);
        Kit.Box(new Vector3((bx0 + hw) / 2, 0.004f, (bz0 + Depth) / 2), new Vector3(bw - 0.02f, 0.008f, Depth - bz0 - 0.02f), AnnexMesh.Tex("tilefloor.jpg", 3f, 0.5f, 0, new Color(0.75f, 0.8f, 0.85f)), 1f, false);
        var porcelain = AnnexMesh.Solid(new Color(0.95f, 0.95f, 0.93f), 0.3f);
        var chrome = AnnexMesh.Solid(new Color(0.78f, 0.79f, 0.82f), 0.3f, 0.8f);
        // the sink, the mirror over it in a steel frame, a strip light
        Model("sink", new Vector3(CupAt.X, 0, Depth - 0.3f), 180, true);
        Kit.Box(new Vector3(CupAt.X, 1.55f, Depth - 0.027f), new Vector3(0.6f, 0.75f, 0.006f), AnnexKit.GlassMat, 1f, false);   // the mirror
        Kit.Box(new Vector3(CupAt.X, 1.55f, Depth - 0.02f), new Vector3(0.64f, 0.79f, 0.006f), chrome, 1f, false);
        Kit.Box(new Vector3(CupAt.X, 2.0f, Depth - 0.05f), new Vector3(0.5f, 0.06f, 0.08f), AnnexMesh.Solid(new Color(1f, 0.98f, 0.92f), 0.4f, 0, 1.5f), 1f, false);
        // the toilet: pedestal, bowl, seat and lid, cistern, flush button, a roll holder
        var wc = new Vector3(1.35f, 0, Depth - 0.4f);
        Kit.Box(wc + new Vector3(0, 0.2f, 0.02f), new Vector3(0.24f, 0.4f, 0.34f), porcelain, 1f, true);
        Kit.Cylinder(wc + new Vector3(0, 0.36f, -0.06f), 0.19f, 0.12f, porcelain, false);
        Kit.Cylinder(wc + new Vector3(0, 0.43f, -0.06f), 0.195f, 0.025f, porcelain, false);
        Kit.Box(wc + new Vector3(0, 0.62f, -0.02f), new Vector3(0.34f, 0.36f, 0.03f), porcelain, 1f, false).RotationDegrees = new Vector3(-12, 0, 0);   // lid up
        Kit.Box(wc + new Vector3(0, 0.62f, 0.27f), new Vector3(0.42f, 0.42f, 0.18f), porcelain, 1f, false);
        Kit.Cylinder(wc + new Vector3(0, 0.835f, 0.27f), 0.03f, 0.012f, chrome, false);
        Kit.Cylinder(new Vector3(bx0 + 0.07f, 0.72f, wc.Z - 0.1f), 0.055f, 0.1f, AnnexMesh.Solid(new Color(0.97f, 0.97f, 0.95f), 0.95f), false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Box(new Vector3(bx0 + 0.02f, 0.78f, wc.Z - 0.1f), new Vector3(0.02f, 0.02f, 0.16f), chrome, 1f, false);
        // the shower: a tray in the corner, a glass screen, the riser and head, the mixer, a drain
        const float sx0 = 3.55f;
        Kit.Box(new Vector3((sx0 + hw) / 2, 0.07f, Depth - 0.75f), new Vector3(hw - sx0 - 0.05f, 0.14f, 1.46f), porcelain, 1f, true);
        Kit.Cylinder(new Vector3((sx0 + hw) / 2, 0.1415f, Depth - 0.75f), 0.05f, 0.003f, chrome, false);
        Kit.Box(new Vector3(sx0, 1.1f, Depth - 0.82f), new Vector3(0.012f, 1.95f, 1.3f), AnnexKit.GlassMat, 1f, true);
        Kit.Box(new Vector3(sx0, 2.08f, Depth - 0.82f), new Vector3(0.03f, 0.03f, 1.34f), chrome, 1f, false);
        Kit.Box(new Vector3(hw - 0.4f, 1.35f, Depth - 0.03f), new Vector3(0.025f, 1.3f, 0.025f), chrome, 1f, false);
        Kit.Cylinder(new Vector3(hw - 0.4f, 2.0f, Depth - 0.12f), 0.09f, 0.03f, chrome, false);
        Kit.Box(new Vector3(hw - 0.4f, 2.0f, Depth - 0.07f), new Vector3(0.02f, 0.02f, 0.1f), chrome, 1f, false);
        Kit.Box(new Vector3(hw - 0.4f, 1.1f, Depth - 0.03f), new Vector3(0.16f, 0.08f, 0.05f), chrome, 1f, false);
        // a towel rail with a towel, a bath mat, a pedal bin, the extractor grille
        Kit.Box(new Vector3(bx0 + 0.06f, 1.1f, 8.35f), new Vector3(0.02f, 0.02f, 0.6f), chrome, 1f, false);
        Kit.Box(new Vector3(bx0 + 0.07f, 0.85f, 8.35f), new Vector3(0.05f, 0.5f, 0.45f), AnnexMesh.Solid(new Color(0.55f, 0.68f, 0.82f), 1f), 1f, false);
        Kit.Box(new Vector3(3.0f, 0.012f, 8.5f), new Vector3(0.7f, 0.01f, 0.45f), AnnexMesh.Solid(new Color(0.5f, 0.62f, 0.78f), 1f), 1f, false);
        Kit.Cylinder(new Vector3(2.05f, 0.16f, Depth - 0.2f), 0.12f, 0.32f, chrome, false);
        Kit.Box(new Vector3(3.3f, H - 0.006f, 8.0f), new Vector3(0.25f, 0.008f, 0.25f), AnnexMesh.Tex("grate.png", 0.5f, 0.6f), 1f, false);
        // the glass shelf the brush cup stands on (solid: the brush rests in the cup)
        Kit.Collider(CupAt + new Vector3(0, -0.012f, -0.02f), new Vector3(0.5f, 0.02f, 0.2f));
        // ---- the bedroom's back alcove: a dresser, a laundry basket, an armchair
        Model("cabinet041", new Vector3(-hw + 0.35f, 0, 8.6f), 90, true);
        Kit.Cylinder(new Vector3(-0.3f, 0.25f, Depth - 0.35f), 0.22f, 0.5f, AnnexMesh.Solid(new Color(0.62f, 0.55f, 0.42f), 1f), true);
        Model("chair048", new Vector3(-2.0f, 0, 8.4f), 200, true);
        Kit.Box(new Vector3(-2.2f, 0.005f, 8.9f), new Vector3(1.8f, 0.01f, 1.2f), AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.4f), 1f), 1f, false);
        // the dust ring round the cup: warped, pitted, greyed sink and tile
        var dust = AnnexMesh.Solid(new Color(0.55f, 0.54f, 0.52f), 1f);
        Kit.Cylinder(new Vector3(CupAt.X, 0.0095f, CupAt.Z - 0.3f), 0.6f, 0.003f, dust, false);
        // the glass shelf over the sink, its front edge greyed and pitted where the bristles hang over it
        Kit.Box(CupAt + new Vector3(0, -0.012f, -0.02f), new Vector3(0.5f, 0.02f, 0.2f), AnnexKit.GlassMat, 1f, false);
        Kit.Box(CupAt + new Vector3(0, -0.0005f, -0.02f), new Vector3(0.3f, 0.003f, 0.19f), dust, 1f, false);
        // the cup: a glass tumbler (the brush shows through it), a thick base and a rolled rim
        Kit.Cylinder(CupAt + new Vector3(0, 0.055f, 0), 0.042f, 0.11f, AnnexKit.GlassMat, false);
        Kit.Cylinder(CupAt + new Vector3(0, 0.008f, 0), 0.0435f, 0.014f, AnnexMesh.Solid(new Color(0.8f, 0.86f, 0.86f), 0.2f), false);
        AnnexMesh.Torus(Root, CupAt + new Vector3(0, 0.11f, 0), 0.042f, 0.0035f, AnnexMesh.Solid(new Color(0.85f, 0.9f, 0.9f), 0.15f), null);
        // a hidden rest just under the cup's rim: the brush stands in the cup, handle well up out of it, instead of
        // dropping to the bottom out of sight (user 2026-12-15: "make SCP-063 more visible in the cup")
        Kit.Collider(CupAt + new Vector3(0, 0.095f, 0), new Vector3(0.05f, 0.01f, 0.05f));
        _brush = Item("SCP-063", "brush063", CupAt + new Vector3(0, 0.13f, 0));
        if (_brush != null) _brush.RotationDegrees = new Vector3(62, 200, 0);   // leaning on the rim, bristles out toward the room
        WallMount(Kit.Plate("SCP-063\nBRUSH TEETH TWICE DAILY", new Vector3(CupAt.X - 0.65f, 1.65f, Depth - 0.012f), 180, 0.4f, AnnexPlates.Style.Steel), "063 note");
    }

    void ClickSafe()
    {
        if (Inv.SelectedItem?.Data.TempName == "brush063") { StartScrub(_safeDoor, "safe"); return; }
        Say("A wall safe. The dial doesn't give, and nobody left the combination lying about. The door is only steel, though.", 4);
    }

    // ---------------------------------------------------------------- scrubbing

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "brush063") return false;
        var t = FindTarget(out string kind);
        if (t == null) return false;   // nothing it acts on: others (064's bricks) get a look
        if (kind == "living") { Say("You hold the bristles to them. Nothing happens - it won't touch anything alive.", 4); return true; }
        StartScrub(t, kind);
        return true;
    }

    void StartScrub(Node3D t, string kind)
    {
        if (_target != t) _scrubT = 0;
        _target = t; _targetKind = kind; Scrubbing = t;
        if (Log) GD.Print($"[063] scrub {kind}");
        Say("You press the bristles to it and start to scrub. Stay close and keep the brush in your hand.", 3);
    }

    /// <summary>Whatever SCP-063 destroys goes to dust (user 2026-12-14): a cloud of grey dust over its whole shape
    /// that sinks and thins, a fall of grit, a dry crumbling sound, and a heap of dust left on the floor under it.</summary>
    void Dust(Vector3 center, Basis basis, Vector3 half, float pileR)
    {
        var host = (Node3D)A;
        var sprite = AnnexFx.Sprite("GFX\\smoke2.png", false);
        var cloud = new CpuParticles3D
        {
            OneShot = true, Explosiveness = 0.85f, Amount = 180, Lifetime = 3.2f, LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = half,
            Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 0.05f, InitialVelocityMax = 0.4f, Gravity = new Vector3(0, -0.35f, 0),
            DampingMin = 0.5f, DampingMax = 1.2f, ScaleAmountMin = 0.5f, ScaleAmountMax = 1.0f, ScaleAmountCurve = new Curve(),
            Mesh = new QuadMesh { Size = new Vector2(0.4f, 0.4f), Material = sprite },
            ColorRamp = new Gradient { Colors = new[] { new Color(0.62f, 0.6f, 0.57f, 0.85f), new Color(0.55f, 0.53f, 0.5f, 0) }, Offsets = new[] { 0f, 1f } },
        };
        cloud.ScaleAmountCurve.AddPoint(new Vector2(0, 0.6f)); cloud.ScaleAmountCurve.AddPoint(new Vector2(1, 2.2f));
        var grit = new CpuParticles3D
        {
            OneShot = true, Explosiveness = 0.6f, Amount = 260, Lifetime = 1.4f, LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = half,
            Direction = Vector3.Down, Spread = 25, InitialVelocityMin = 0.1f, InitialVelocityMax = 0.6f, Gravity = new Vector3(0, -6f, 0),
            ScaleAmountMin = 0.5f, ScaleAmountMax = 1.2f,
            Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.012f, 0.012f), Material = AnnexMesh.Solid(new Color(0.5f, 0.48f, 0.45f), 1f) },
        };
        foreach (var p in new[] { cloud, grit })
        {
            host.AddChild(p);
            p.GlobalTransform = new Transform3D(basis.Orthonormalized(), center);
            p.Emitting = true;
            p.GetTree().CreateTimer(5).Timeout += p.QueueFree;
        }
        // the heap on the floor below: a low mound with a few clumps, grown in as the grit lands
        var floorY = center.Y - half.Y;
        var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(center, center + Vector3.Down * 4, 1));
        if (hit.Count > 0) floorY = ((Vector3)hit["position"]).Y;
        var pile = new Node3D { Name = "Dust063" };
        host.AddChild(pile);
        pile.GlobalPosition = new Vector3(center.X, floorY, center.Z);
        pile.GlobalBasis = basis.Orthonormalized();
        var dust = AnnexMesh.Solid(new Color(0.58f, 0.56f, 0.53f), 1f);
        var sx = Mathf.Max(0.5f, half.X / Mathf.Max(half.Z, 0.05f));
        AnnexMesh.Ball(pile, Vector3.Zero, pileR, dust, new Vector3(Mathf.Clamp(sx, 0.6f, 1.6f), 0.18f, Mathf.Clamp(1 / sx, 0.6f, 1.6f)));
        var rng = new System.Random((int)(center.X * 100));
        for (int i = 0; i < 6; i++)
            AnnexMesh.Ball(pile, new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * pileR * 1.2f, pileR * (0.12f + (float)rng.NextDouble() * 0.15f), dust, new Vector3(1, 0.5f, 1));
        pile.Scale = new Vector3(1, 0.01f, 1);
        pile.CreateTween().TweenProperty(pile, "scale", Vector3.One, 1.4f).SetDelay(0.3f);
        // gone after 30 s (user 2026-12-14): it settles flat and is swept away by the draughts
        var tw = pile.CreateTween();
        tw.TweenInterval(27);
        tw.TweenProperty(pile, "scale", new Vector3(1.3f, 0.01f, 1.3f), 3f);
        tw.TweenCallback(Callable.From(pile.QueueFree));
        Sfx.Play3D(pile, AnnexMesh.AssetPath("dust063.wav"), 10, 1f);
    }

    /// <summary>SCP-173 wherever the game keeps it (the game root's, or the test wing's).</summary>
    ScpcbD.World.Npcs.Npc173? Find173()
    {
        if (_173 != null && GodotObject.IsInstanceValid(_173)) return _173;
        for (Node? n = Root; n != null; n = n.GetParent()) if (n is ScpcbD.Game.GameRoot gr && gr.Scp173 != null) return _173 = gr.Scp173;
        return _173 = Root.GetTree().Root.FindChildren("*", "CharacterBody3D", true, false).OfType<ScpcbD.World.Npcs.Npc173>().FirstOrDefault();
    }
    ScpcbD.World.Npcs.Npc173? _173;
    ScpcbD.Game.GameRoot? GameRootOf() { for (Node? n = Root; n != null; n = n.GetParent()) if (n is ScpcbD.Game.GameRoot gr) return gr; return null; }

    Node3D? FindTarget(out string kind)
    {
        kind = "";
        var cam = Player.Camera; var eye = cam.GlobalPosition; var fwd = -cam.GlobalBasis.Z;
        bool Ahead(Vector3 p, float r) { var d = p - eye; return d.Length() < r && d.Normalized().Dot(fwd) > 0.75f; }
        if (Find173() is { } s && !s.IsDead && s.Visible && Ahead(s.GlobalPosition + Vector3.Up, 1.6f)) { kind = "173"; return s; }
        foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && h.Visible && Ahead(h.GlobalPosition + Vector3.Up * (h.IsDead ? 0.2f : 1f), 1.8f))
            { kind = h.IsDead ? "corpse" : "living"; return h; }
        if (!_safeOpen && Ahead(W(SafeAt), 1.7f)) { kind = "safe"; return _safeDoor; }
        if (!_woodGone && _woodAng < 20 && Ahead(W(new Vector3(BathDoorX, 1.1f, BathZ)), 1.7f)) { kind = "wood"; return _woodPivot; }
        foreach (var d in Facility.Doors)
            if (GodotObject.IsInstanceValid(d) && !d.Open && d.OpenState < 20 && !_holes.Contains(d) && Ahead(d.GlobalPosition + Vector3.Up * 1.2f, 1.7f))
            { kind = "door"; return d; }
        return null;
    }

    void TickScrub(float ft)
    {
        if (_target == null) return;
        // one click starts it; it carries on while the brush stays in hand and the player stays at the target
        bool holding = _forceHold || Inv.SelectedItem?.Data.TempName == "brush063" && Player.KillTimer >= 0 && !Inv.InvOpen;
        bool valid = GodotObject.IsInstanceValid(_target) && _target.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2.6f;
        if (holding && valid) AnnexHeldView.Scrubbing = 3;   // the brush works back and forth in the hand
        if (!holding || !valid) { if (_target != null && !_forceHold) Say("You stop scrubbing.", 2); _target = null; Scrubbing = null; _forceHold = false; ScpcbD.Game.InventoryUi.HudProgress = -1; return; }
        if (_targetKind == "173") _173T += ft; else _scrubT += ft;
        float need = 70 * _targetKind switch { "door" => 15f, "wood" => 8f, "safe" => 5f, "corpse" => 4f, "173" => 20f, _ => 5f };
        float done = _targetKind == "173" ? _173T : _scrubT;
        // bristles on a hard surface (user 2026-12-14: not the tooth-brushing sound), one pass every 0.9 s
        if ((int)(done / 63) != (int)((done - ft) / 63) || done <= ft) Sfx.Play3D(_target, AnnexMesh.AssetPath("scrub063.wav"), 5, 0.7f);
        ScpcbD.Game.InventoryUi.HudProgress = done / need;
        if (done < need) return;
        ScpcbD.Game.InventoryUi.HudProgress = -1;
        var t = _target; _target = null; Scrubbing = null; _scrubT = 0; _forceHold = false;
        switch (_targetKind)
        {
            case "door":
                var d = (DoorNode)t;
                _holes.Add(d);
                d.Open = true; d.Locked = true; d.AutoClose = false;
                d.SetLeafMaterial(new StandardMaterial3D { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0, 0, 0, 0) });
                Dust(d.GlobalPosition + Vector3.Up * 1.1f, d.GlobalBasis, new Vector3(0.75f, 1.1f, 0.06f), 0.55f);
                Say("The last of the door sifts away as fine grey dust. A clean, person-shaped hole remains.", 5);
                break;
            case "wood":
                _woodGone = true;
                Dust(_woodPivot.GlobalPosition + _woodPivot.GlobalBasis * new Vector3(0.42f, 1.03f, 0), _woodPivot.GlobalBasis, new Vector3(0.42f, 1.03f, 0.03f), 0.5f);
                _woodPivot.QueueFree();
                Say("The last of the door sifts away as fine grey dust. A clean, door-shaped hole remains.", 5);
                break;
            case "safe":
                _safeOpen = true; _safeDoor.Visible = false;
                Dust(_safeDoor.GlobalPosition, Root.GlobalBasis, new Vector3(0.03f, 0.23f, 0.28f), 0.22f);
                Item("Level 4 Key Card", "key4", SafeAt + new Vector3(0.13f, -0.2f, -0.1f));
                Doc("Letter, unsent", Letter, SafeAt + new Vector3(0.13f, -0.2f, 0.12f));
                Say("The safe door crumbles under the bristles. Inside: a keycard and a folded letter.", 5);
                break;
            case "corpse":
                Dust(t.GlobalPosition + Vector3.Up * 0.2f, t.GlobalBasis, new Vector3(0.4f, 0.18f, 0.9f), 0.5f);
                ((NpcHuman)t).Vanish();
                Say("You scrub the body. It goes to dust and then to nothing - clothes, blood and all.", 5);
                break;
            case "173":
                _173T = 0;
                var s = (ScpcbD.World.Npcs.Npc173)t;
                Dust(s.GlobalPosition + Vector3.Up * 1.0f, s.GlobalBasis, new Vector3(0.3f, 1.0f, 0.3f), 0.6f);
                s.IsDead = true; s.Visible = false; s.ProcessMode = Node.ProcessModeEnum.Disabled;
                Say("The concrete of SCP-173 slumps, sifts, and pours away round your feet in a heap of grey dust.", 6);
                ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Brush173);
                break;
        }
        if (Log) GD.Print($"[063] destroyed {_targetKind}");
    }

    // ---------------------------------------------------------------- upkeep

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "brush063") return false;
        Inv.SelectedItem = item;
        if (FindTarget(out _) != null) { Say("Click with the brush in hand, close to it, to scrub it.", 3); return true; }
        // pointing at nothing: you brush your teeth
        _since = 0;
        Sound("SFX\\Character\\D9341\\Breath0.ogg", PlayerLocal + Vector3.Up * 1.5f, 3, 2.2f);
        Say("You brush your teeth. The bristles are startlingly soft. Your teeth feel cleaner than they ever have.", 5);
        Inv.SelectedItem = null;
        return true;
    }

    bool Owned => Inv.Slots.Any(s => s?.Data.TempName == "brush063");

    public override void Tick(float ft)
    {
        TickScrub(ft);
        TickWood(ft);
        var brush = Inv.WorldItems.FirstOrDefault(i => i.Data.TempName == "brush063" && GodotObject.IsInstanceValid(i));
        bool owned = Owned;
        if (!owned && brush == null) return;
        if (owned || _since > 0) _since += ft;   // the clock starts when it's first taken from the cup
        if (_since < Overdue) { if (_ring != null) { _ring.QueueFree(); _ring = null; _ringR = 0; } return; }
        if (owned)
        {
            if ((_warpT += ft) < 70 * 45) return;
            _warpT = 0;
            var victims = Inv.Slots.Where(s => s != null && s.Data.TempName != "brush063").ToList();
            if (victims.Count == 0) return;
            var v = victims[Rng.Next(victims.Count)]!;
            Inv.RemoveItem(v);
            Say($"Your {v.Data.Name} feels gritty... it crumbles to grey dust in your pocket. The brush wants cleaning teeth.", 6);
            if (Log) GD.Print($"[063] warped {v.Data.Name}");
        }
        else if (brush != null)
        {
            // on the floor: a ring of dust spreads round it
            _ringR = Mathf.Min(2.5f, _ringR + ft / 70 * 0.01f);
            if (_ring == null)
            {
                _ring = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = 0.004f }, MaterialOverride = AnnexMesh.Solid(new Color(0.55f, 0.54f, 0.52f), 1f) };
                A.AddChild(_ring); AnnexRoomSync.Spawned.Add(_ring);
            }
            _ring.GlobalPosition = brush.GlobalPosition with { Y = AnnexWorld.Floor(A, brush.GlobalPosition) + 0.003f };
            _ring.Scale = new Vector3(_ringR, 1, _ringR);
            foreach (var i in Inv.WorldItems.ToList())
                if (i != brush && GodotObject.IsInstanceValid(i) && i.GlobalPosition.DistanceTo(brush.GlobalPosition) < _ringR)
                { Inv.WorldItems.Remove(i); i.QueueFree(); }
        }
    }

    public override string Describe() => $"since {_since / 70:0}s target {_targetKind} scrub {_scrubT / 70:0.0} 173 {_173T / 70:0.0} holes {_holes.Count} safe {_safeOpen}" + (_brush != null && GodotObject.IsInstanceValid(_brush) ? $" brush@{L(_brush.GlobalPosition):0.00}" : " brush gone");

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "overdue": Inv.PickItem(Item("SCP-063", "brush063", PlayerLocal + Vector3.Up)); Inv.PickItem(Item("9V Battery", "bat", PlayerLocal + Vector3.Up)); _since = Overdue; _warpT = 70 * 44; break;
            case "woodopen": _woodGoal = 95; break;
            case "door":
                {
                    var b = Item("SCP-063", "brush063", PlayerLocal + Vector3.Up); Inv.PickItem(b); Inv.SelectedItem = b;
                    StartScrub(_woodPivot, "wood"); _scrubT = 70 * 15; TickScrubForce();
                    break;
                }
            // SCP-173 set down in front of you, brush in hand: scrub it (keep your eyes on it: it moves when you blink);
            // "173fast" holds it still and starts you 1 s from done
            case "173":
            case "173fast":
                {
                    var b = Item("SCP-063", "brush063", PlayerLocal + Vector3.Up); Inv.PickItem(b); Inv.SelectedItem = b;
                    Player.Teleport(W(new Vector3(0.5f, 0.2f, 2.2f)), Mathf.DegToRad(RootYawDeg + 180)); Player.PitchDeg = -10;
                    var s = Find173();
                    if (s == null)
                    {
                        // the test wing runs without SCP-173 (no --annex-scps): bring one in for this
                        s = new ScpcbD.World.Npcs.Npc173 { Name = "SCP-173", Player = Player, Facility = Facility, ProcessMode = Node.ProcessModeEnum.Pausable };
                        GameRootOf()?.AddChild(s);
                        if (s.GetParent() == null) Root.GetTree().CurrentScene.AddChild(s);
                        if (GameRootOf() is { } gr0 && gr0.Scp173 == null) gr0.Scp173 = s;
                        _173 = s;
                    }
                    s.IsDead = false; s.Visible = true; s.ProcessMode = Node.ProcessModeEnum.Pausable;
                    s.Idle = arg == "173fast" ? 3 : 0; s.IdleTimer = 0;
                    s.GlobalPosition = W(new Vector3(0.5f, 0.05f, 3.3f)); s.Velocity = Vector3.Zero; s.DropSpeed = 0;
                    if (arg == "173fast") { StartScrub(s, "173"); _173T = 70 * 19; TickScrubForce(); }
                    break;
                }
            case "safelook": Player.Teleport(W(new Vector3(SafeAt.X + 1.0f, 0.2f, SafeAt.Z)), Mathf.DegToRad(RootYawDeg + 90)); Player.PitchDeg = 0; break;
            case "safe": { var b = Item("SCP-063", "brush063", PlayerLocal + Vector3.Up); Inv.PickItem(b); Inv.SelectedItem = b; StartScrub(_safeDoor, "safe"); _scrubT = 70 * 5; TickScrubForce(); break; }
        }
        GD.Print($"[063] test {arg}: {Describe()}");
    }

    /// <summary>Test only: complete the current scrub without the mouse held.</summary>
    void TickScrubForce()
    {
        var keep = _target; if (keep == null) return;
        Player.GlobalPosition = keep.GlobalPosition + (Player.GlobalPosition - keep.GlobalPosition).Normalized() * 1.2f;
        _forceHold = true;
    }
    bool _forceHold;

    const string DocText = @"Item #: SCP-063

Object Class: Safe

Special Containment Procedures: SCP-063 is to be kept in Dr. ███'s personal bathroom, in a cup with a minimum of other objects around it. SCP-063 is to be used by Dr. ███ for dental hygiene at least twice daily. SCP-063 is not to be held against walls or floors.

Description: SCP-063 is a pale blue plastic toothbrush, 19 cm long, with the words ""The World's Best TothBrush"" in raised letters down the handle. Any inanimate, non-living matter brought into contact with the bristles is destroyed, leaving fine grey dust; the effect is not stopped by any material yet tested. Living tissue, including teeth and gums, is unaffected.

The rate of destruction is constant. Placed against a wall or floor, SCP-063 would continue until stopped; for this reason it is never set down against structural surfaces.

When not used for its intended purpose for an extended period, SCP-063 begins to affect objects near it without contact, in a slowly widening radius.";

    const string Letter = @"[A folded letter, unsent]

M -

I keep the brush in the cup like they told me. Twice a day, every day, eleven years. I don't think anybody upstairs understands that it isn't a containment procedure, it's a habit, and habits are the only thing that keep that thing quiet.

If I'm ever late back, someone has to brush their teeth with it. I'm serious. Tell them.

- ███";
}
