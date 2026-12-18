using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-057 (HLewis and NWalston). Off-site in the article (Site-57 was built round it); brought on site (user 2026-12-13,
/// option B). An HCZ antechamber: the warning sign, D-1021's radio log on a tape, a Level 5 door (standing in for the two
/// O5 approvals) onto a stairwell that goes down a long way. At the bottom, an 18 m stone chamber of monoliths. Step in
/// and the door seals behind you: the stones begin to slide. There is no way out. Keep moving; your stamina drains and
/// doesn't come back down here; when it's gone, or a stone slides into you, you're crushed - as the article. Anyone who
/// followed you in is trapped too. Only living humans set it off. The chamber is a set far below the module (Realm).
/// </summary>
public sealed class Scp057 : AnnexModule
{
    public override string Number => "057";
    public override string Title => "(stone chamber)";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 8f;
    public override float Depth => 9f;
    public override int EntranceKey => 4;   // the antechamber; the stair door itself is Omni only (user 2026-12-14)
    public override Aabb? Realm => new Aabb(new Vector3(-10.5f, -152f, -2f), new Vector3(21f, 9f, 23f));

    const float H = 3.2f, StairZ = 4.2f, DeepY = -150f, Cell = 2.4f, Cz0 = 2.6f;
    const int N = 7;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    sealed class Stone
    {
        public AnimatableBody3D Body = null!; public int X, Z; public Vector3 From, To; public float T = 1;
        public float Dur = 2.2f;   // seconds for this slide
        public bool Charge;        // lunging down a clear row at someone
        public float Delay, Cd;    // the shudder before a lunge; and a rest after one
        public float Hold = -1;    // out of its cell after a squeeze: ticks until it grinds back (-1: in its cell)
    }
    readonly List<Stone> _stones = new();
    readonly bool[,] _occ = new bool[N, N];
    Node3D _deep = null!;
    AnimatableBody3D _seal = null!;
    bool _sealed, _down, _dead;
    float _slideT, _sealT, _fadeT, _cap = 100, _chargeCd;
    bool _achieved;
    float _survT;
    int _goingDown;   // 1 down, -1 up (a fade in progress)
    readonly List<NpcHuman> _trapped = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0, DeepY, 1.6f), new Vector3(0, DeepY + 2.2f, 10f));

    public override void Build()
    {
        float hw = Width / 2;
        var conc = AnnexKit.Mat("concretewall.jpg");
        ShellWithStairwell(AnnexKit.Mat("concretefloor.jpg"), conc, AnnexKit.Mat("ceiling.jpg"));
        Partition(new Vector3(-hw, 0, StairZ), new Vector3(hw, 0, StairZ), H, conc, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, StairZ), 0, 6);   // the stair door: Omni only - the Omni card, SCP-005, a smart wallet holding one (user 2026-12-14)
        Kit.Light(new Vector3(0, H - 0.15f, 2.0f), new Color(1f, 0.9f, 0.75f), 0.6f, 6);
        WallMount(Kit.Plate("SCP-057\nDO NOT ENTER\nTWO O5 SIGNATURES REQUIRED\nTHERE IS NO EXIT", new Vector3(-2.2f, 1.7f, StairZ - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Black), "057 warning");
        Model("desk", new Vector3(2.8f, 0, 1.6f), 180, true);
        Doc("Document SCP-057", DocText, new Vector3(2.6f, 0.8f, 1.5f));
        Doc("Radio Log: D-1021 (transcript)", RadioLog, new Vector3(3.0f, 0.8f, 1.7f));
        Kit.Prop("GFX\\items\\radio.x", new Vector3(2.4f, 0.79f, 1.8f), 30, 1f, false);
        BuildStairHead();
        BuildDeep();
    }

    // the stairwell at the top: past the door a short landing, then the flight going down between masonry walls
    const float WellX = 1.2f, WellZ0 = StairZ + 1.3f, HeadSteps = 10;

    /// <summary>Shell(), but the floor past the stair door is left open where the stairwell goes down.</summary>
    void ShellWithStairwell(Material floor, Material wall, Material ceil)
    {
        float hw = Width / 2;
        WallMat = wall;
        // the floor in three pieces round the well's mouth (x -WellX..WellX, z WellZ0..Depth)
        Kit.Slab(-hw, 0, hw, WellZ0, 0, floor, true);
        Kit.Slab(-hw, WellZ0, -WellX, Depth, 0, floor, true);
        Kit.Slab(WellX, WellZ0, hw, Depth, 0, floor, true);
        Kit.Slab(-hw, 0, hw, Depth, H, ceil, false);
        Kit.Wall(new Vector3(hw, 0, 0), new Vector3(hw, 0, Depth), H, wall);
        Kit.Wall(new Vector3(hw, 0, Depth), new Vector3(-hw, 0, Depth), H, wall);
        Kit.Wall(new Vector3(-hw, 0, Depth), new Vector3(-hw, 0, 0), H, wall);
        Kit.Wall(new Vector3(-hw, 0, WallT), new Vector3(hw, 0, WallT), Mathf.Min(H, Annex.CorrH), wall,
            new[] { new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH) }, WallT, revealMat: OutsideMat);
        Dress(H);
    }

    /// <summary>The head of the stairs (user 2026-12-14: "look like what it looks like when going back up"): the same
    /// masonry walls and granite steps as at the foot, the flight dropping away from a short landing past the door, each
    /// step darker than the last, the gradient card and black veils swallowing it a few steps down.</summary>
    void BuildStairHead()
    {
        var masonry = StoneMat("masonry057.png", "masonry057_n.png", 1.3f);
        var rock = AnnexKit.Mat("rock.jpg");
        var stepTop = AnnexKit.Mat("granite-texture-tileable.png");
        float zEnd = Depth - 0.05f, drop = HeadSteps * 0.2f;
        // the well: masonry walls either side from the door down past the last step, a rock ceiling over the landing
        foreach (int sx in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(sx * (WellX + 0.1f), (H - drop - 2.6f) / 2, (StairZ + zEnd) / 2), new Vector3(0.2f, H + drop + 2.6f, zEnd - StairZ - 0.12f), masonry, 3f, true);
            Kit.Box(new Vector3(sx * (Width / 2 + WellX + 0.2f) / 2, H / 2, (StairZ + zEnd) / 2), new Vector3(Width / 2 - WellX - 0.2f, H, zEnd - StairZ - 0.12f), masonry, 3f, true);   // fill to the side walls
        }
        Kit.Box(new Vector3(0, H - 0.6f, (StairZ + zEnd) / 2), new Vector3(WellX * 2, 1.2f, zEnd - StairZ - 0.12f), masonry, 3f, false);   // a lower vault over the well
        // the landing: worn stone, level with the floor
        Kit.Box(new Vector3(0, -0.044f, (StairZ + 0.06f + WellZ0) / 2), new Vector3(WellX * 2, 0.1f, WellZ0 - StairZ - 0.06f), stepTop, 1f, true);
        // the steps going down: 20 cm each, 35 cm deep
        for (int i = 0; i < HeadSteps; i++)
        {
            float y = -(i + 1) * 0.2f, z = WellZ0 + (i + 0.5f) * 0.35f;
            float lit = Mathf.Pow(Mathf.Max(0, 1 - i / 6.5f), 1.6f);
            var tint = (StandardMaterial3D)stepTop.Duplicate();
            tint.AlbedoColor = new Color(lit * 0.85f, lit * 0.83f, lit * 0.8f);
            Kit.Box(new Vector3(0, y - 0.6f, z), new Vector3(WellX * 2 - 0.01f, 1.2f, 0.35f), tint, 1f, false);
            Kit.Box(new Vector3(0, y - 0.012f, z - 0.16f), new Vector3(WellX * 2 - 0.02f, 0.03f, 0.05f), tint, 1f, false);   // the worn nosing
        }
        Kit.Box(new Vector3(0, -drop - 1.3f, zEnd - 0.2f), new Vector3(WellX * 2, 2.6f, 0.4f), AnnexMesh.Solid(new Color(0, 0, 0), 1f), 1f, false);   // lost in the black
        Kit.Box(new Vector3(0, -drop - 0.65f, (WellZ0 + zEnd) / 2), new Vector3(WellX * 2, 0.1f, zEnd - WellZ0), AnnexMesh.Solid(new Color(0, 0, 0), 1f), 1f, false);
        // walking down them: a ramp (steps snag), the descent fade takes over part way
        float run = HeadSteps * 0.35f, ang = Mathf.Atan2(drop, run), len = Mathf.Sqrt(run * run + drop * drop);
        var ramp = new StaticBody3D { Position = new Vector3(0, -drop / 2 - 0.05f * Mathf.Cos(ang), WellZ0 + run / 2 + 0.05f * Mathf.Sin(ang)), Rotation = new Vector3(-ang, 0, 0) };
        ramp.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(WellX * 2, 0.1f, len) } });
        Root.AddChild(ramp);
        // the dark, as at the foot: the gradient card a little way down, the veils beyond it
        var grad = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath("stairdark057.png")), AlbedoColor = Colors.White,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
        };
        float wellH = H - 1.2f + drop;
        AnnexMesh.Inst(new QuadMesh { Size = new Vector2(WellX * 2 - 0.02f, wellH) }, grad, Root, new Vector3(0, H - 1.2f - wellH / 2, WellZ0 + 1.2f));
        foreach (var (z, a) in new[] { (WellZ0 + 2.1f, 0.45f), (WellZ0 + 2.8f, 0.75f), (WellZ0 + 3.4f, 0.97f) })
        {
            var veil = new StandardMaterial3D
            {
                AlbedoColor = new Color(0, 0, 0, a), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            AnnexMesh.Inst(new QuadMesh { Size = new Vector2(WellX * 2 - 0.02f, wellH) }, veil, Root, new Vector3(0, H - 1.2f - wellH / 2, z));
        }
        Torch(new Vector3(WellX, 1.85f, StairZ + 0.95f), -90);   // on the well's right wall, over the landing
        WallMount(Kit.Plate("STAIRWELL 57-B\n212 STEPS", new Vector3(-WellX + 0.004f, 1.7f, StairZ + 0.8f), 90, 0.45f, AnnexPlates.Style.Steel), "057 stair plate");
        Click(new Vector3(0, -0.6f, WellZ0 + 0.9f), 1.8f, () => Climb(1));
    }

    /// <summary>The bottom of the stairs and the chamber, far below (local y DeepY).</summary>
    void BuildDeep()
    {
        _deep = new Node3D { Name = "Deep", Position = new Vector3(0, DeepY, 0) };
        Root.AddChild(_deep);
        var stone = AnnexKit.Mat("rock.jpg");
        var floor = AnnexKit.Mat("granite-texture-tileable.png");
        var dark = AnnexKit.Mat("concretewall.jpg");
        var masonry = StoneMat("masonry057.png", "masonry057_n.png", 1.3f);
        BuildStairFoot(masonry, stone);
        // the chamber: 18 m square, 6 m high, rough stone, the opening on its near side
        float x0 = -9, x1 = 9, z0 = 1, z1 = 19, h = 6;
        Kit.Room(x0, z0, x1, z1, DeepY, h, floor, masonry, stone, new AnnexKit.Openings().Door(0, 0f, 1.6f, 2.6f), true, 0, 3f);
        // torches round the walls (user 2026-12-14: "instead of lights have torches on the stone parts")
        foreach (float z in new[] { 5.5f, 10f, 14.5f })
        {
            Torch(new Vector3(x0, DeepY + 2.5f, z), 90);
            Torch(new Vector3(x1, DeepY + 2.5f, z), -90);
        }
        foreach (float x in new[] { -4.8f, 4.8f })
        {
            Torch(new Vector3(x, DeepY + 2.5f, z1), 180);
            Torch(new Vector3(x, DeepY + 2.5f, z0), 0);
        }
        // the seal: a stone slab that drops into the opening
        _seal = new AnimatableBody3D { Position = new Vector3(0, DeepY + 4.5f, 1.0f), SyncToPhysics = false };
        _seal.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.9f, 2.8f, 0.5f) }, Position = new Vector3(0, 1.4f, 0) });
        AnnexMesh.Inst(new BoxMesh { Size = new Vector3(1.9f, 2.8f, 0.5f) }, stone, _seal, new Vector3(0, 1.4f, 0));
        Root.AddChild(_seal);
        // the corner pillars (user 2026-12-14): one in each corner cell, floor to ceiling, never moving
        foreach (var (cx, cz) in new[] { (0, 0), (N - 1, 0), (0, N - 1), (N - 1, N - 1) }) CornerPillar(cx, cz, x0, x1, z0, z1, masonry, h);
        // the monoliths: a 7 x 7 grid, about two thirds full, the cell by the opening kept clear
        var rng = new System.Random(57);
        for (int gx = 0; gx < N; gx++)
            for (int gz = 0; gz < N; gz++)
            {
                if (gz == 0 && gx == N / 2) continue;
                if (_occ[gx, gz]) continue;   // a corner pillar
                if (rng.NextDouble() < 0.36) continue;
                AddStone(gx, gz, stone);
            }
    }

    StandardMaterial3D? _monolith;

    /// <summary>A fixed pillar standing in a corner of the room, flush with both walls (user 2026-12-14: "not exactly in
    /// the corners"): square masonry floor to ceiling on a stepped plinth, a capital at the top. The grid's corner cell
    /// next to it is taken for good, so the moving stones never come into it; it counts as stone for a crush.</summary>
    void CornerPillar(int gx, int gz, float x0, float x1, float z0, float z1, Material masonry, float h)
    {
        _occ[gx, gz] = true;
        float sx = gx == 0 ? -1 : 1, sz = gz == 0 ? -1 : 1;
        float wx = sx < 0 ? x0 : x1, wz = sz < 0 ? z0 : z1;   // the corner
        // a box against the corner: 'size' out into the room on each axis, 2 cm back into the walls (hidden in them)
        void Block(float size, float y, float hgt, bool collide, Material m)
        {
            float cx = wx - sx * (size - 0.02f) / 2, cz = wz - sz * (size - 0.02f) / 2;
            Kit.Box(new Vector3(cx, DeepY + y, cz), new Vector3(size + 0.02f, hgt, size + 0.02f), m, 1.5f, collide);
        }
        Block(2.2f, 0.15f, 0.3f, true, masonry);                     // the plinth
        Block(2.05f, 0.38f, 0.16f, true, masonry);                   // its step
        Block(1.9f, 0.46f + (h - 0.92f) / 2, h - 0.92f, true, masonry);   // the shaft
        Block(2.05f, h - 0.38f, 0.16f, false, masonry);              // the capital
        Block(2.2f, h - 0.15f, 0.3f, false, masonry);
        // for crushes: the shaft's footprint
        float c = 1.9f / 2;
        _fixed.Add((new Vector2(wx - sx * c, wz - sz * c), new Vector2(c, c)));
    }

    readonly List<(Vector2 c, Vector2 half)> _fixed = new();

    // ---------------------------------------------------------------- torches

    readonly List<(OmniLight3D light, Node3D flame, float seed)> _torches = new();
    float _torchT;

    /// <summary>A torch in an iron wall bracket: 'at' is the wall face (local), 'yaw' the way it faces out of the wall
    /// (0 = +z). A plate on the wall, an arm, a ring holding a pitch-wrapped stick tipped out, flames on it, and a
    /// warm, flickering light.</summary>
    void Torch(Vector3 at, float yaw)
    {
        var n = new Node3D { Position = at, RotationDegrees = new Vector3(0, yaw, 0) };
        Root.AddChild(n);
        var iron = AnnexMesh.Solid(new Color(0.1f, 0.09f, 0.085f), 0.6f, 0.5f);
        var wood = AnnexMesh.Solid(new Color(0.24f, 0.15f, 0.08f), 0.9f);
        var pitch = AnnexMesh.Solid(new Color(0.06f, 0.045f, 0.035f), 0.85f);
        AnnexMesh.Inst(new BoxMesh { Size = new Vector3(0.1f, 0.22f, 0.02f) }, iron, n, new Vector3(0, -0.05f, 0.012f));                    // the wall plate
        AnnexMesh.Inst(new BoxMesh { Size = new Vector3(0.025f, 0.025f, 0.13f) }, iron, n, new Vector3(0, -0.1f, 0.085f));                   // the arm
        var ring = AnnexMesh.Inst(new TorusMesh { InnerRadius = 0.03f, OuterRadius = 0.042f, Rings = 12, RingSegments = 6 }, iron, n, new Vector3(0, -0.07f, 0.15f));
        ring.RotationDegrees = new Vector3(-20, 0, 0);
        var stick = new Node3D { Position = new Vector3(0, -0.07f, 0.15f), RotationDegrees = new Vector3(20, 0, 0) };
        n.AddChild(stick);
        AnnexMesh.Inst(new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.016f, Height = 0.45f, RadialSegments = 8 }, wood, stick, new Vector3(0, -0.02f, 0));
        AnnexMesh.Inst(new CylinderMesh { TopRadius = 0.034f, BottomRadius = 0.028f, Height = 0.12f, RadialSegments = 8 }, pitch, stick, new Vector3(0, 0.24f, 0));   // the pitch-soaked head
        var tip = stick.Position + stick.Basis * new Vector3(0, 0.3f, 0);
        AnnexFx.Fire(n, tip + new Vector3(0, 0.02f, 0), new Vector3(0.03f, 0.03f, 0.03f), 36, 0.32f);
        // the flame itself: a glowing tongue, orange round a yellow core, that the flicker stretches and sways
        var flame = new Node3D { Position = tip };
        n.AddChild(flame);
        var outer = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.45f, 0.1f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, EmissionEnabled = true, Emission = new Color(1f, 0.45f, 0.1f), EmissionEnergyMultiplier = 2f };
        var inner = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.85f, 0.45f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, EmissionEnabled = true, Emission = new Color(1f, 0.85f, 0.45f), EmissionEnergyMultiplier = 3f };
        AnnexMesh.Inst(new SphereMesh { Radius = 0.045f, Height = 0.2f, RadialSegments = 10, Rings = 6 }, outer, flame, new Vector3(0, 0.08f, 0));
        AnnexMesh.Inst(new CylinderMesh { TopRadius = 0.0f, BottomRadius = 0.04f, Height = 0.14f, RadialSegments = 10 }, outer, flame, new Vector3(0, 0.2f, 0));
        AnnexMesh.Inst(new SphereMesh { Radius = 0.026f, Height = 0.12f, RadialSegments = 8, Rings = 5 }, inner, flame, new Vector3(0, 0.06f, 0.0f));
        var l = new OmniLight3D { Position = tip + new Vector3(0, 0.15f, 0.12f), LightColor = new Color(1f, 0.62f, 0.3f), LightEnergy = 1.1f, OmniRange = 7.5f, OmniAttenuation = 1.3f };
        n.AddChild(l);
        _torches.Add((l, flame, Rnd(0, 100)));
    }

    void Flicker(float ft)
    {
        _torchT += ft / 70;
        foreach (var (l, flame, seed) in _torches)
        {
            float t = _torchT + seed, k = 0.1f * Mathf.Sin(t * 7.3f) + 0.06f * Mathf.Sin(t * 13.1f + 1.3f) + 0.04f * Mathf.Sin(t * 23.7f);
            l.LightEnergy = 1.1f * (0.82f + k);
            flame.Scale = new Vector3(1 - k * 0.6f, 1 + k * 2.2f, 1 - k * 0.6f);
            flame.Rotation = new Vector3(Mathf.Sin(t * 5.1f) * 0.12f, 0, Mathf.Sin(t * 6.7f + 2) * 0.12f);
        }
    }

    /// <summary>A stone texture of ours with its normal map (tex057.py), matte like the rest of CB.</summary>
    static StandardMaterial3D StoneMat(string file, string normal, float bump)
    {
        var m = (StandardMaterial3D)AnnexMesh.Tex(file).Duplicate();
        m.NormalEnabled = true;
        m.NormalTexture = TextureCache.Load(AnnexMesh.AssetPath(normal));
        m.NormalScale = bump;
        return m;
    }

    static StandardMaterial3D MonolithMat()
    {
        var m = StoneMat("monolith057.png", "monolith057_n.png", 1.1f);
        m.Uv1Triplanar = true;   // the round box's own UVs stretch; map it by its local axes instead (1.3 m x 2.6 m a tile)
        m.Uv1Scale = new Vector3(1 / 1.3f, 1 / 2.6f, 1 / 1.3f);
        return m;
    }

    /// <summary>The foot of the stairwell (user 2026-12-14): a short stone passage, and the stairs you came down climbing
    /// back up behind you into the dark - each step darker than the last, then a wall of black (stairdark057). They're
    /// real: walk up into the dark and you climb back out (until the chamber is sealed).</summary>
    void BuildStairFoot(Material masonry, Material rock)
    {
        const float x0 = -1.2f, x1 = 1.2f, zEnd = -6.0f, top = 4.6f;
        Kit.Room(x0, zEnd, x1, 1.0f, DeepY, top, AnnexKit.Mat("concretefloor.jpg"), masonry, rock, null, true, 4, 3f);   // its +z end is the chamber's wall
        Torch(new Vector3(-1.2f, DeepY + 2.2f, -0.6f), 90);
        // twelve stone steps, 20 cm up and 35 cm deep, from z -1.4 back to the top landing at z -5.6
        var stepTop = AnnexKit.Mat("granite-texture-tileable.png");
        for (int i = 0; i < StairSteps; i++)
        {
            float y = (i + 1) * 0.2f, z = StairZ0 - (i + 0.5f) * 0.35f;
            float lit = Mathf.Pow(Mathf.Max(0, 1 - i / 7.5f), 1.6f);   // the light gives out a few steps up
            var tint = (StandardMaterial3D)stepTop.Duplicate();
            tint.AlbedoColor = new Color(lit * 0.85f, lit * 0.83f, lit * 0.8f);
            Kit.Box(new Vector3(0, DeepY + y / 2, z), new Vector3(x1 - x0 - 0.01f, y, 0.35f), tint, 1f, false);
            // a worn nosing on each tread
            Kit.Box(new Vector3(0, DeepY + y - 0.012f, z + 0.16f), new Vector3(x1 - x0 - 0.02f, 0.03f, 0.05f), tint, 1f, false);
        }
        Kit.Box(new Vector3(0, DeepY + 1.2f, zEnd + 0.2f), new Vector3(x1 - x0 - 0.01f, 2.4f, 0.4f), AnnexMesh.Solid(new Color(0, 0, 0), 1f), 1f, false);   // the top landing: lost in the black
        // walking on them: one smooth ramp under the treads (steps would snag), the landing level at the top
        float run = StairSteps * 0.35f, rise = StairSteps * 0.2f, len = Mathf.Sqrt(run * run + rise * rise), ang = Mathf.Atan2(rise, run);
        var ramp = new StaticBody3D { Position = new Vector3(0, DeepY + rise / 2 - 0.05f * Mathf.Cos(ang), StairZ0 - run / 2 - 0.05f * Mathf.Sin(ang)), Rotation = new Vector3(ang, 0, 0) };
        ramp.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(x1 - x0, 0.1f, len) } });
        Root.AddChild(ramp);
        Kit.Collider(new Vector3(0, DeepY + rise / 2, zEnd + 0.2f), new Vector3(x1 - x0, rise, 0.4f));
        // the dark: a gradient card where the stairs start (clear at the floor, black overhead), then black veils deeper in
        var grad = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath("stairdark057.png")), AlbedoColor = Colors.White,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
        };
        AnnexMesh.Inst(new QuadMesh { Size = new Vector2(x1 - x0 - 0.02f, top - 0.02f) }, grad, Root, new Vector3(0, DeepY + top / 2, StairZ0 - 0.9f));
        foreach (var (z, a) in new[] { (StairZ0 - 1.9f, 0.45f), (StairZ0 - 2.8f, 0.75f), (StairZ0 - 3.6f, 0.97f) })
        {
            var veil = new StandardMaterial3D
            {
                AlbedoColor = new Color(0, 0, 0, a), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            AnnexMesh.Inst(new QuadMesh { Size = new Vector2(x1 - x0 - 0.02f, top - 0.02f) }, veil, Root, new Vector3(0, DeepY + top / 2, z));
        }
        Click(new Vector3(0, DeepY + 0.9f, StairZ0 - 0.6f), 1.8f, () => Climb(-1));
    }

    const int StairSteps = 12;
    const float StairZ0 = -1.4f;

    (int, int) CellOf(Vector3 l) => (Mathf.Clamp(Mathf.RoundToInt((l.X + (N - 1) * Cell / 2) / Cell), 0, N - 1), Mathf.Clamp(Mathf.RoundToInt((l.Z - Cz0 - 0.6f) / Cell), 0, N - 1));

    Vector3 CellAt(int gx, int gz) => new(-(N - 1) * Cell / 2 + gx * Cell, DeepY, Cz0 + 0.6f + gz * Cell);

    void AddStone(int gx, int gz, Material mat)
    {
        var b = new AnimatableBody3D { Position = CellAt(gx, gz), SyncToPhysics = false };
        float sh = Rnd(4.8f, 5.6f);
        b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(StoneW, sh, StoneW) }, Position = new Vector3(0, sh / 2, 0) });
        // a hewn block: rounded arrises, its face streaked and tool-marked (monolith057), each one turned a little
        _monolith ??= MonolithMat();
        var mi = AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(StoneW, sh, StoneW), 0.07f, 3), _monolith, b, new Vector3(0, sh / 2, 0));
        mi.RotationDegrees = new Vector3(0, Rnd(-2.5f, 2.5f), 0);
        // a worn cap: the top edge chipped back a few centimetres
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(StoneW - 0.12f, 0.12f, StoneW - 0.12f), 0.05f, 3), _monolith, b, new Vector3(Rnd(-0.03f, 0.03f), sh + 0.04f, Rnd(-0.03f, 0.03f)));
        Root.AddChild(b);
        _stones.Add(new Stone { Body = b, X = gx, Z = gz, From = b.Position, To = b.Position });
        _occ[gx, gz] = true;
    }

    // ---------------------------------------------------------------- the stairs

    void Climb(int dir)
    {
        if (_goingDown != 0) return;
        if (dir < 0 && _sealed) { Say("The stairs are on the other side of the stone.", 3); return; }
        _goingDown = dir; _fadeT = 0;
    }

    void StairFade(float ft)
    {
        _fadeT += ft;
        A.Ui.Fade = _fadeT < 70 ? _fadeT / 70 : Mathf.Max(0, 2 - _fadeT / 70);
        if (_fadeT >= 70 && _fadeT - ft < 70)
        {
            if (_goingDown > 0)
            {
                Player.Teleport(W(new Vector3(0, DeepY + 0.05f, -0.8f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
                Say("Down, and down. You stop counting the flights at eleven. The air is cold and smells of wet stone.", 5);
                _down = true;
            }
            else
            {
                Player.Teleport(W(new Vector3(0, 0, StairZ + 0.6f)), Mathf.DegToRad(RootYawDeg));
                Say("Back up the stairs. Your legs are shaking by the top.", 4);
                Player.Stamina = Mathf.Min(Player.Stamina, 20);
                _down = false;
            }
        }
        if (_fadeT >= 140) { _goingDown = 0; A.Ui.Fade = 0; }
    }

    // ---------------------------------------------------------------- tick

    public override void Tick(float ft)
    {
        Flicker(ft);
        if (Annex.PhotoMode) return;
        if (_goingDown != 0) { StairFade(ft); return; }
        var p = PlayerLocal;
        // walking down the first flight takes you down
        // bounded at the back wall: unbounded, the trigger ran on in a strip out past the module through the map behind
        // it, and a dead-end HCZ room in line with it sent the player down the stairs (user report 2026-12-16)
        if (!_down && p.Z > StairZ + 2.0f && p.Z < Depth + 0.3f && Mathf.Abs(p.X) < 1 && p.Y > -1 && p.Y < 2) Climb(1);
        if (!_down || _dead) { SlideStones(ft); return; }
        // up the stairs into the dark: back out (user 2026-12-14)
        if (!_sealed && p.Z < StairZ0 - 2.3f && p.Z > -6.5f && Mathf.Abs(p.X) < 1.5f && p.Y > DeepY + 0.9f && p.Y < DeepY + 4) { Climb(-1); return; }
        // into the chamber: the stone seals the way
        if (!_sealed && p.Y < DeepY + 3 && p.Y > DeepY - 2 && p.Z > 1.6f && p.Z < Depth + 6 && Mathf.Abs(p.X) < Width && Player.KillTimer >= 0) Seal();
        if (_sealed) Trapped(ft);
        SlideStones(ft);
    }

    void Seal()
    {
        _sealed = true; _sealT = 0; _slideT = 70 * 5;   // a few seconds to take it in before the first stone moves
        _chargeCd = _squeezeCd = 70 * 6;   // ... and no lunges until then either
        _cap = Mathf.Max(Player.Stamina, 60);
        var old = Player.StaminaCap;
        Player.StaminaCap = () => Mathf.Min(old?.Invoke() ?? float.MaxValue, _cap);
        // stone, not steel (user 2026-12-13): a long grinding drag, then the slab's weight landing
        Sound("SFX\\SCP\\173\\StoneDrag.ogg", new Vector3(0, DeepY + 2, 1), 20, 1).Player?.Set("pitch_scale", 0.5f);
        Sound("SFX\\Room\\PocketDimension\\Rumble.ogg", new Vector3(0, DeepY + 2, 1), 24, 0.9f);
        Say("Behind you, a slab of stone drops across the opening with a sound you feel in your teeth. Then the stones around you begin to move.", 6);
        // anyone who followed you in is shut in with you
        foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && InChamber(L(h.GlobalPosition))) _trapped.Add(h);
        if (Log) GD.Print($"[057] sealed, {_trapped.Count} NPCs trapped");
    }

    bool InChamber(Vector3 l) => l.Y < DeepY + 6 && l.Y > DeepY - 1 && l.Z > 1.2f && l.Z < 19 && Mathf.Abs(l.X) < 9;

    void Trapped(float ft)
    {
        _sealT += ft;
        _seal.Position = new Vector3(0, Mathf.Max(DeepY, DeepY + 4.5f - _sealT * 0.15f), 1.0f);
        if (Player.KillTimer < 0) return;
        // the air down here: stamina drains and doesn't come back (its ceiling sinks; sprinting still spends it)
        _cap = Mathf.Max(0, _cap - ft / 70 * 0.85f);
        // the achievement clock (user 2026-12-14): runs from the moment the slab is fully down, while you're alive
        if (_seal.Position.Y <= DeepY + 0.001f && !_dead) _survT += ft;
        if (!_achieved && _survT >= 70 * 60) { _achieved = true; Achievements.Give(Achievements.Survive057); }
        Player.CameraShake = Mathf.Max(Player.CameraShake, 0.3f);
        if (Player.Stamina <= 0.5f && _cap <= 1)
        {
            Crush("Your legs gave out. The stone didn't.");
        }
    }

    /// <summary>How far along the stones are: 0 when the seal drops, 1 after five minutes, easing in (user 2026-12-14:
    /// "build speed more gradually": the first minute barely quicker than the start). Everything about them gets
    /// quicker with it: the slides, the gaps between them, the lunges, how many move at once.</summary>
    float Pace => _sealed ? Mathf.Pow(Mathf.Clamp(_sealT / 70 / 300, 0, 1), 1.7f) : 0;

    /// <summary>The stones slide a cell at a time into empty cells, leaning toward wherever the living are; and a stone
    /// with a clear row between it and the player lunges down it, stopping in the player's cell.</summary>
    void SlideStones(float ft)
    {
        float pace = Pace;
        foreach (var s in _stones)
        {
            s.Cd -= ft;
            if (s.Delay > 0)
            {
                // the shudder before a lunge
                s.Delay -= ft;
                s.Body.Position = s.From + (s.Delay > 0 ? new Vector3(Rnd(-0.025f, 0.025f), 0, Rnd(-0.025f, 0.025f)) : Vector3.Zero);
                if (s.Delay <= 0) Sound("SFX\\SCP\\173\\StoneDrag.ogg", L(s.Body.GlobalPosition) + Vector3.Up * 1.2f, 22, 1f).Player?.Set("pitch_scale", 0.85f);
                continue;
            }
            if (s.T >= 1)
            {
                // squeezed out of its cell: a moment pressed there, then it grinds back to its place
                if (s.Hold >= 0 && (s.Hold -= ft) < 0)
                {
                    s.From = s.Body.Position; s.To = CellAt(s.X, s.Z); s.T = 0; s.Dur = 1.4f; s.Charge = false; s.Hold = -1;
                }
                continue;
            }
            s.T = Mathf.Min(1, s.T + ft / 70 / s.Dur);
            float e = s.Charge ? s.T * s.T : s.T * s.T * (3 - 2 * s.T);   // a lunge gathers speed and slams; a slide eases in and out
            s.Body.Position = s.From.Lerp(s.To, Mathf.Clamp(e, 0, 1));
            if (!_sealed) continue;
            // whoever it runs into is shoved ahead of it; only someone with no room left - another stone, a pillar on
            // the far side - is crushed (user 2026-12-14: "kill the player if smashed between two pillars")
            if (Player.KillTimer >= 0 && PlayerLocal.Y < DeepY + 3 && Shove(s, PlayerLocal) is var (to, crushed))
            {
                bool wall = Mathf.Abs(to.X) > 9 - Body + 0.06f || to.Z < 1 + Body - 0.06f || to.Z > 19 - Body + 0.06f;
                if (crushed && wall) Crush(s.Hold >= 0 ? "A monolith lurched sideways out of its place and crushed you against the wall." : "A monolith ground you into the wall.");
                else if (crushed) Crush(s.Charge && s.Hold >= 0 ? "A monolith lurched sideways out of its place and pinned you against the stone beside it." : s.Charge ? "A monolith lunged down the row and pinned you against another." : "Two monoliths closed on you, and there was no space left between them.");
                else Player.GlobalPosition = W(to);
            }
            foreach (var h in _trapped)
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && Shove(s, L(h.GlobalPosition)) is var (hto, hcrushed))
                {
                    if (hcrushed) h.Hurt(999); else h.GlobalPosition = W(hto);
                }
        }
        if (!_sealed) return;
        Lunge(pace, ft);
        Squeeze(pace, ft);
        if ((_slideT -= ft) > 0) return;
        _slideT = 70 * Mathf.Lerp(2.6f, 0.45f, pace);
        // target: the player's cell
        var (tx, tz) = CellOf(PlayerLocal);
        var moves = new List<(Stone s, int nx, int nz, float score)>();
        foreach (var s in _stones)
        {
            if (s.T < 1 || s.Delay > 0 || s.Hold >= 0) continue;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = s.X + dx, nz = s.Z + dz;
                if (nx < 0 || nz < 0 || nx >= N || nz >= N || _occ[nx, nz]) continue;
                float before = Mathf.Abs(s.X - tx) + Mathf.Abs(s.Z - tz), after = Mathf.Abs(nx - tx) + Mathf.Abs(nz - tz);
                moves.Add((s, nx, nz, (before - after) + Rnd(0, 1.2f)));
            }
        }
        // later on, several stones at once (never two into one cell, never one stone twice)
        int count = 1 + (int)(pace * 3.2f);
        var moved = new HashSet<Stone>();
        foreach (var (st, mx, mz, _) in moves.OrderByDescending(m => m.score))
        {
            if (moved.Count >= count) break;
            if (moved.Contains(st) || _occ[mx, mz]) continue;
            moved.Add(st);
            Move(st, mx, mz, Mathf.Lerp(2.2f, 0.7f, pace), false);
            // a pillar grinding over the floor: SCP-173's stone drag, slowed and deepened for something this heavy
            Sound("SFX\\SCP\\173\\StoneDrag.ogg", L(st.Body.GlobalPosition) + Vector3.Up * 1.2f, 18, 0.9f).Player?.Set("pitch_scale", 0.6f + pace * 0.25f + Rnd(-0.06f, 0.06f));
            Sound("SFX\\Room\\PocketDimension\\Rumble.ogg", L(st.Body.GlobalPosition) + Vector3.Up * 2, 14, 0.35f);
        }
    }

    const float StoneW = 1.3f, Half = StoneW / 2, Body = 0.3f;   // a monolith, its half-width; a person's radius

    /// <summary>If the moving stone overlaps someone at 'l' (local): where they're pushed to - ahead of it along its
    /// travel, or out of its side if it only clipped them - and whether that spot is already taken by stone (crushed).
    /// Out in the ring between the grid and the walls nothing reaches them.</summary>
    (Vector3 to, bool crushed)? Shove(Stone s, Vector3 l)
    {
        var c = s.Body.Position;
        float dx = l.X - c.X, dz = l.Z - c.Z, r = Half + Body;
        if (Mathf.Abs(dx) >= r || Mathf.Abs(dz) >= r) return null;
        var mv = s.To - s.From;
        bool alongX = Mathf.Abs(mv.X) > Mathf.Abs(mv.Z);
        float ahead = alongX ? dx * Mathf.Sign(mv.X) : dz * Mathf.Sign(mv.Z);
        var to = l;
        if (mv.LengthSquared() > 0.01f && ahead >= -0.1f)
        {
            if (alongX) to.X = c.X + Mathf.Sign(mv.X) * (r + 0.01f); else to.Z = c.Z + Mathf.Sign(mv.Z) * (r + 0.01f);
        }
        else if (r - Mathf.Abs(dx) < r - Mathf.Abs(dz)) to.X = c.X + Mathf.Sign(dx == 0 ? 1 : dx) * (r + 0.01f);
        else to.Z = c.Z + Mathf.Sign(dz == 0 ? 1 : dz) * (r + 0.01f);
        return (to, StoneAt(to, s));
    }

    /// <summary>Is there stone (another monolith, a corner pillar) where a person at 'l' would stand?</summary>
    bool StoneAt(Vector3 l, Stone except)
    {
        float r = Half + Body - 0.06f;   // a little give: brushing a stone's face isn't being crushed
        foreach (var o in _stones)
            if (o != except && Mathf.Abs(l.X - o.Body.Position.X) < r && Mathf.Abs(l.Z - o.Body.Position.Z) < r) return true;
        foreach (var (c, h) in _fixed)
            if (Mathf.Abs(l.X - c.X) < h.X + Body - 0.06f && Mathf.Abs(l.Z - c.Y) < h.Y + Body - 0.06f) return true;
        // the walls: shoved into one is no better than into stone
        return Mathf.Abs(l.X) > 9 - Body + 0.06f || l.Z < 1 + Body - 0.06f || l.Z > 19 - Body + 0.06f;
    }

    void Move(Stone st, int mx, int mz, float dur, bool charge)
    {
        _occ[st.X, st.Z] = false; _occ[mx, mz] = true;
        st.X = mx; st.Z = mz; st.From = st.Body.Position; st.To = CellAt(mx, mz); st.T = 0; st.Dur = dur; st.Charge = charge;
    }

    /// <summary>A stone that sees the player straight down its row or column (nothing standing between) lunges at them:
    /// a shudder, then it drives forward to the player's cell and stops there (user 2026-12-14).</summary>
    void Lunge(float pace, float ft)
    {
        if ((_chargeCd -= ft) > 0 || Player.KillTimer < 0 || PlayerLocal.Y > DeepY + 3 || !InChamber(PlayerLocal)) return;
        var p = PlayerLocal;
        var (tx, tz) = CellOf(p);
        if (_occ[tx, tz]) return;
        Stone? best = null; int bestD = int.MaxValue;
        foreach (var s in _stones)
        {
            if (s.T < 1 || s.Delay > 0 || s.Cd > 0) continue;
            int d;
            if (s.X == tx && s.Z != tz)
            {
                if (Mathf.Abs(p.X - CellAt(tx, tz).X) > 0.9f) continue;   // in the lane, not just the column's edge
                int step = Mathf.Sign(tz - s.Z); bool clear = true;
                for (int z = s.Z + step; z != tz; z += step) if (_occ[tx, z]) { clear = false; break; }
                if (!clear) continue;
                d = Mathf.Abs(tz - s.Z);
            }
            else if (s.Z == tz && s.X != tx)
            {
                if (Mathf.Abs(p.Z - CellAt(tx, tz).Z) > 0.9f) continue;
                int step = Mathf.Sign(tx - s.X); bool clear = true;
                for (int x = s.X + step; x != tx; x += step) if (_occ[x, tz]) { clear = false; break; }
                if (!clear) continue;
                d = Mathf.Abs(tx - s.X);
            }
            else continue;
            if (d < bestD) { bestD = d; best = s; }
        }
        if (best == null) return;
        Move(best, tx, tz, Mathf.Max(0.3f, bestD * Mathf.Lerp(0.5f, 0.25f, pace)), true);
        best.Delay = 70 * Mathf.Lerp(0.7f, 0.35f, pace);
        best.Cd = 70 * 5;
        _chargeCd = 70 * Mathf.Lerp(2.5f, 0.9f, pace);
        Sound("SFX\\Room\\PocketDimension\\Rumble.ogg", L(best.Body.GlobalPosition) + Vector3.Up * 2, 18, 0.7f);
        if (Log) GD.Print($"[057] stone lunges {bestD} cells to ({tx},{tz})");
    }

    float _squeezeCd;

    /// <summary>The gaps between the stones aren't safe (user 2026-12-14: "they just need to be able to move over enough
    /// to crush"): a stone with the player standing in the gap beside it - between it and another stone, a corner pillar
    /// or the wall - shudders, then lurches sideways out of its cell to close the gap, and holds there a moment.</summary>
    void Squeeze(float pace, float ft)
    {
        if ((_squeezeCd -= ft) > 0 || Player.KillTimer < 0 || PlayerLocal.Y > DeepY + 3 || !InChamber(PlayerLocal)) return;
        var p = PlayerLocal;
        Stone? best = null; Vector3 bestTo = default; float bestD = 99;
        foreach (var st in _stones)
        {
            if (st.T < 1 || st.Delay > 0 || st.Cd > 0 || st.Hold >= 0) continue;
            var c = st.Body.Position;
            foreach (var d in new[] { Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward })
            {
                bool x = d.X != 0;
                float along = x ? (p.X - c.X) * d.X : (p.Z - c.Z) * d.Z, side = x ? Mathf.Abs(p.Z - c.Z) : Mathf.Abs(p.X - c.X);
                if (side > Half + 0.1f || along < Half || along > Half + 1.8f) continue;
                float gap = GapFrom(st, c, d);
                if (gap > 1.7f || along > Half + gap + 0.05f) continue;   // nothing solid close beyond them (another stone, a pillar, the wall: the ring by the walls is never more than 1.55 m): they can step clear
                if (along < bestD) { bestD = along; best = st; bestTo = c + d * gap; }
            }
        }
        if (best == null) return;
        best.From = best.Body.Position; best.To = bestTo; best.T = 0; best.Charge = true;
        best.Dur = Mathf.Lerp(0.55f, 0.3f, pace);
        best.Delay = 70 * Mathf.Lerp(0.8f, 0.4f, pace);
        best.Hold = 70 * 1.5f;
        best.Cd = 70 * 5;
        _squeezeCd = 70 * Mathf.Lerp(3f, 1.2f, pace);
        Sound("SFX\\Room\\PocketDimension\\Rumble.ogg", L(best.Body.GlobalPosition) + Vector3.Up * 2, 16, 0.6f);
        if (Log) GD.Print($"[057] stone squeezes ({best.X},{best.Z}) {best.To - best.From:0.0}");
    }

    /// <summary>How far stone 'st' at 'c' can move along 'd' before its face meets something solid: another stone that
    /// overlaps its path, a corner pillar, the wall.</summary>
    float GapFrom(Stone st, Vector3 c, Vector3 d)
    {
        bool x = d.X != 0;
        float face = (x ? c.X * d.X : c.Z * d.Z) + Half, gap = 99;
        float lo = (x ? c.Z : c.X) - Half, hi = (x ? c.Z : c.X) + Half;
        void Solid(float near, float a0, float a1) { if (a1 > lo + 0.05f && a0 < hi - 0.05f && near >= face - 0.05f) gap = Mathf.Min(gap, near - face); }
        foreach (var o in _stones)
        {
            if (o == st) continue;
            var oc = o.Body.Position;
            Solid((x ? oc.X * d.X : oc.Z * d.Z) - Half, (x ? oc.Z : oc.X) - Half, (x ? oc.Z : oc.X) + Half);
        }
        foreach (var (fc, h) in _fixed)
            Solid((x ? fc.X * d.X : fc.Y * d.Z) - (x ? h.X : h.Y), (x ? fc.Y : fc.X) - (x ? h.Y : h.X), (x ? fc.Y : fc.X) + (x ? h.Y : h.X));
        // the walls (x -9..9, z 1..19)
        float wall = x ? 9 : (d.Z > 0 ? 19 : -1);
        gap = Mathf.Min(gap, wall - face);
        return Mathf.Max(0, gap);
    }

    void Crush(string why)
    {
        if (_dead) return;
        _dead = true;
        if (Log) GD.Print("[057] crushed");
        Player.KillAs(DeathKind.Crush, null, why + "\n\nSCP-057 has no exit. The chamber was sealed again by the stone.");
    }

    public override string Describe() => $"down {_down} sealed {_sealed} t {_sealT / 70:0}s alive {_survT / 70:0}s pace {Pace:0.00} stamina {Player.Stamina:0} trapped {_trapped.Count}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "down": Player.Teleport(W(new Vector3(0, DeepY + 0.05f, -0.8f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); _down = true; break;
            case "enter": Player.Teleport(W(new Vector3(0, DeepY + 0.05f, 3.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); _down = true; break;
            case "late": Test("enter"); Seal(); _sealT = 70 * 140; break;   // the stones near full speed
            case "wallfront":   // in the ring between the front row and the entrance wall (should be pinned to the wall)
            case "wallside":    // in the ring between the left column and the side wall
            {
                Test("enter"); Seal();
                bool front = arg == "wallfront";
                var st = _stones.Where(x => front ? x.Z == 0 && x.X != N / 2 : x.X == 0 && x.Z > 0 && x.Z < N - 1).First();
                var c = CellAt(st.X, st.Z);
                var at = front ? new Vector3(c.X, DeepY + 0.05f, 1.75f) : new Vector3(-8.55f, DeepY + 0.05f, c.Z);
                Player.Teleport(W(at), Mathf.DegToRad(RootYawDeg));
                GD.Print($"[057] test: by the {(front ? "front" : "side")} wall beside ({st.X},{st.Z})");
                break;
            }
            case "gap":   // standing in the gap between two stones side by side (should be squeezed)
            {
                Test("enter"); Seal();
                var pair = _stones.SelectMany(x => _stones.Where(y => y.Z == x.Z && y.X == x.X + 1).Select(y => (x, y))).First();
                var at = (CellAt(pair.x.X, pair.x.Z) + CellAt(pair.y.X, pair.y.Z)) / 2;
                Player.Teleport(W(at with { Y = DeepY + 0.05f }), Mathf.DegToRad(RootYawDeg));
                GD.Print($"[057] test: in the gap between ({pair.x.X},{pair.x.Z}) and ({pair.y.X},{pair.y.Z})");
                break;
            }
            case "stairs": Player.Teleport(W(new Vector3(0, DeepY + 0.05f, 0.4f)), Mathf.DegToRad(RootYawDeg)); _down = true; break;   // at the stair foot, facing up them
        }
    }

    const string DocText = @"Item #: SCP-057

Object Class: Keter

Special Containment Procedures: SCP-057 is not to be entered. The stairwell door is to remain locked; entry requires the signatures of two O5 Council members (on this site, a Level 5 card stands in for them). Any person who enters is to be considered lost. No retrieval is to be attempted.

Description: SCP-057 is an 18 m square chamber of rough stone, filled with standing monoliths, at the bottom of a long stairwell. When a living human enters, the entrance seals and the monoliths begin to move. They move only while someone living is inside. Every subject has been crushed. Average time to death: 117 minutes (D-1021: 3 h 12 min, the longest).

There is no exit.";

    const string RadioLog = @"RADIO LOG - D-1021 (transcript, excerpts)

00:02  D-1021: Door's shut behind me. That's fine, they said it would. ...They're moving. The stones are moving.
00:31  D-1021: There's a pattern. I think there's a pattern. If you keep moving you can stay ahead of it.
01:10  D-1021: I'm so tired. Why am I this tired. I've done nothing but walk.
02:47  D-1021: I keep thinking there's a gap ahead. There's never a gap ahead.
03:09  D-1021: Tell them it's not the stones. It's the stopping.
03:12  [sound of stone on stone. Carrier signal continues for 40 min.]";
}
