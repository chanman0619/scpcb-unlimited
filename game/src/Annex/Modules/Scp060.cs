using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-060 "Infernal Occult Skeleton" (Dexanote). Off-site in the article (a Minnesota grove); brought on site as the 1 kg
/// sample kept for burn tests (user 2026-12-13). HCZ: a no-fire checkpoint (the bin of confiscated lighters and matches,
/// the sign, extinguishers), a greenhouse bay with an oak sapling under grow lights, and the round asbestos-lined burn
/// chamber with its chimneys, 24 CO2 jets and the log on a grate.
/// Any fire that reaches the wood - a match, SCP-031's flame projector, SCP-058's stinger, a burning room - brings out
/// SCP-060-Alpha: a fast, burning skeleton that leaps, strangles whoever it catches and leaves fire where it runs.
/// Counters: lure it into the burn chamber and fire the CO2 jets; a fire extinguisher (several blasts). Put down, it's
/// dust; later a new sample is cut from the sapling. Only one at a time.
/// </summary>
public sealed class Scp060 : AnnexModule
{
    public override string Number => "060";
    public override string Title => "Infernal Occult Skeleton";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 12f;
    public override float Depth => 15f;
    public override int EntranceKey => 4;   // the article names no clearance: Keter class default, Level 4

    const float H = 3.4f, CheckZ = 3.2f, GreenZ = 8.2f, ChamberR = 3.0f;
    static readonly Vector3 GrateAt = new(0, 0, 11.6f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum State { Dormant, Burning, Loose, Strangling, Dust }
    State _state = State.Dormant;
    Node3D _log = null!, _skel = null!, _hips = null!, _armL = null!, _armR = null!, _legL = null!, _legR = null!, _kneeL = null!, _kneeR = null!,
        _spine = null!, _head = null!, _elbowL = null!, _elbowR = null!, _footL = null!, _footR = null!;
    Vector3 _hipsAt, _legLAt, _legRAt;
    // doors it burns through (user 2026-12-14): the one it is at, how long it has been at it, the ones already gone
    DoorNode? _melting;
    float _meltT, _doorScan;
    StandardMaterial3D? _hot;
    Node3D? _meltFx;
    readonly HashSet<DoorNode> _melted = new();
    // the guards' fire team (user 2026-12-14): who carries an extinguisher while it's loose, and each one's next burst
    readonly Dictionary<Node3D, (Node3D prop, float cd)> _team = new();
    float _teamScan;
    float _damage;           // blasts taken: Takes puts it down (a player's burst counts 1, a guard's too)
    /// <summary>About one and a half extinguishers' worth of direct hits (user 2026-12-14: "about 1-2 fire extinguishers").</summary>
    const float Takes = 18;
    bool _playerHelped;      // the player blasted it or fired the jets: the achievement
    ScpBody _body = null!;
    AnnexFires.Fire? _logFire;
    CpuParticles3D _flames = null!;
    OmniLight3D _glow = null!;
    readonly AnnexWorld.Walker _walk = new() { Door = _ => true };
    float _stateT, _gait, _trail, _leapT, _slow, _regrowT;
    bool _saplingDead;
    int _hits;
    Vector3 _lastTrail, _leapFrom, _leapTo;
    bool _leaping;
    AnnexWorld.Prey? _prey;
    NpcHuman? _victim;

    /// <summary>The label photo: the parent sapling in its bed under the grow lights - SCP-060 is the oak, not what comes
    /// out of it (user 2026-12-14).</summary>
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.7f, 0, 7.4f), new Vector3(-3.0f, 1.2f, 5.6f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, CheckZ), new Vector3(hw, 0, CheckZ), H, wall, new AnnexKit.Hole(hw + 2.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(2.5f, 0, CheckZ), 0, 4);
        Partition(new Vector3(-hw, 0, GreenZ), new Vector3(hw, 0, GreenZ), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 1.5f, 1.8f, 1.0f, 1.9f, true));
        Door(new Vector3(0, 0, GreenZ), 0, 0).Vertical = true;   // the burn chamber's door: an up/down shutter (user 2026-12-14)
        BuildCheckpoint(hw);
        BuildGreenhouse(hw);
        BuildChamber(hw);
        // SCP-060-Alpha, waiting in the wood
        _skel = Model("skeleton060", GrateAt, 180);
        _hips = (Node3D)_skel.FindChild("Hips", true, false)!;
        _armL = (Node3D)_skel.FindChild("ArmL", true, false)!; _armR = (Node3D)_skel.FindChild("ArmR", true, false)!;
        _legL = (Node3D)_skel.FindChild("LegL", true, false)!; _legR = (Node3D)_skel.FindChild("LegR", true, false)!;
        _kneeL = (Node3D)_skel.FindChild("KneeL", true, false)!; _kneeR = (Node3D)_skel.FindChild("KneeR", true, false)!;
        _spine = (Node3D)_skel.FindChild("Spine", true, false)!; _head = (Node3D)_skel.FindChild("Head", true, false)!;
        _elbowL = (Node3D)_skel.FindChild("ElbowL", true, false)!; _elbowR = (Node3D)_skel.FindChild("ElbowR", true, false)!;
        _footL = (Node3D)_skel.FindChild("FootL", true, false)!; _footR = (Node3D)_skel.FindChild("FootR", true, false)!;
        _hipsAt = _hips.Position; _legLAt = _legL.Position; _legRAt = _legR.Position;
        AnnexExtinguisher.Sprayed += PlayerSprayed;
        _flames = AnnexFx.Fire(_skel, new Vector3(0, 0.9f, 0), new Vector3(0.22f, 0.6f, 0.15f), 120, 0.8f).flames;
        _glow = new OmniLight3D { Position = new Vector3(0, 1.2f, 0), LightColor = new Color(1f, 0.5f, 0.15f), LightEnergy = 1.4f, OmniRange = 5 };
        _skel.AddChild(_glow);
        _skel.Visible = false;
        _body = ScpBody.Make(_skel, "060", 1.8f, 0.3f);
        _body.CollisionLayer = 0;
        _body.OnShot = _ => _slow = 70 * 0.5f;
        NpcHuman.AddThreat(_skel, true, _body, () => _state is State.Loose or State.Strangling).Label = "060-A";
    }

    void BuildCheckpoint(float hw)
    {
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(1f, 0.96f, 0.88f), 0.8f, 6);
        WallMount(Kit.Plate("NO NAKED FLAME\nBEYOND THIS POINT\nSURRENDER ALL LIGHTERS AND MATCHES", new Vector3(-1.4f, 1.7f, CheckZ - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Black), "060 sign");
        // the confiscation bin: a steel box with a slot, lighters and match books in it
        var bin = new Vector3(-hw + 0.5f, 0, 2.2f);
        Kit.Box(bin + new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 0.6f), AnnexMesh.Solid(new Color(0.65f, 0.1f, 0.08f), 0.5f, 0.4f), 1f, true);
        Kit.Plate("LIGHTERS / MATCHES", bin + new Vector3(0.305f, 0.75f, 0), 90, 0.3f, AnnexPlates.Style.Steel);
        Item("Book of Matches", "matches", bin + new Vector3(0, 0.93f, 0));
        foreach (float z in new[] { 0.9f, 2.6f })
        {
            Kit.Box(new Vector3(hw - 0.05f, 1.0f, z), new Vector3(0.1f, 0.02f, 0.25f), AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.6f), 1f, false);
            Item("Fire Extinguisher", "extinguisher", new Vector3(hw - 0.3f, 0.05f, z));
        }
        Model("desk", new Vector3(1.5f, 0, 1.1f), 180, true);
        Doc("Document SCP-060", DocText, new Vector3(1.3f, 0.8f, 1.0f));
        Doc("SCP-060 Burn Test Log", TestLog, new Vector3(1.7f, 0.8f, 1.2f));
    }

    void BuildGreenhouse(float hw)
    {
        // grow lights, soil beds, the sapling
        for (int k = 0; k < 2; k++) Kit.Light(new Vector3(-2.5f + k * 5, H - 0.2f, 5.7f), new Color(0.9f, 0.6f, 1f), 0.7f, 5);
        var soil = AnnexKit.Mat("forestfloor.jpg");
        Kit.Box(new Vector3(-3.0f, 0.2f, 5.7f), new Vector3(3.6f, 0.4f, 2.4f), soil, 1f, true);
        var wood = AnnexKit.Mat("wood.jpg");
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(-3.0f, 0.22f, 5.7f + s * 1.22f), new Vector3(3.7f, 0.44f, 0.06f), wood, 1f, false);
        var bark = AnnexKit.Mat("tree1.jpg");
        var basePt = new Vector3(-3.0f, 0.4f, 5.7f);
        AnnexMesh.Tube(Root, new[] { basePt, basePt + new Vector3(0.05f, 0.7f, 0), basePt + new Vector3(-0.04f, 1.5f, 0.05f) }, t => 0.06f * (1 - t * 0.6f), bark, 10, 8);
        var rng = new System.Random(60);
        foreach (var o in new[] { new Vector3(0.3f, 1.3f, 0.1f), new Vector3(-0.35f, 1.5f, -0.1f), new Vector3(0, 1.8f, 0.05f), new Vector3(0.1f, 1.0f, -0.3f) })
        {
            AnnexMesh.Tube(Root, new[] { basePt + new Vector3(0, o.Y - 0.35f, 0), basePt + o }, _ => 0.018f, bark, 6, 6);
            LeafClump(basePt + o, 0.55f, rng);
        }
        // the sign: on a stake in the bed, at reading height (user 2026-12-14: it was on the bed's edge, too low to read)
        var stake = new Vector3(-1.55f, 0, 4.75f);
        Kit.Box(stake + new Vector3(0, 0.75f, 0.03f), new Vector3(0.05f, 1.5f, 0.05f), wood, 1f, false);
        Kit.Box(stake + new Vector3(0, 1.38f, 0.0f), new Vector3(0.56f, 0.3f, 0.025f), wood, 1f, false);
        Kit.Plate("SCP-060 PARENT SAPLING\nDO NOT REMOVE", stake + new Vector3(0, 1.38f, -0.014f), 180, 0.5f, AnnexPlates.Style.Steel);
        // the CO2 purge button beside the chamber's window
        var btn = new Vector3(hw - 0.05f, 1.3f, GreenZ - 0.8f);
        Kit.Box(btn, new Vector3(0.06f, 0.4f, 0.3f), AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.85f), 0.5f), 1f, false);
        Kit.Cylinder(btn + new Vector3(-0.04f, 0, 0), 0.06f, 0.04f, AnnexMesh.Solid(new Color(0.9f, 0.1f, 0.1f), 0.4f), false).RotationDegrees = new Vector3(0, 0, 90);
        Kit.Plate("CO2 PURGE\nBURN CHAMBER", btn + new Vector3(-0.035f, 0.35f, 0), -90, 0.3f, AnnexPlates.Style.Black);
        Click(btn, 1.5f, Purge);
    }

    void BuildChamber(float hw)
    {
        // a round room of asbestos board inside the square end: a ring of panels, chimneys overhead, the jets
        var board = AnnexMesh.Solid(new Color(0.72f, 0.7f, 0.64f), 0.95f);
        int n = 20;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n;
            if (Mathf.Abs(Mathf.Wrap(a - Mathf.Pi, -Mathf.Pi, Mathf.Pi)) < 0.42f) continue;   // the gap toward the door (-z)
            var c = GrateAt + new Vector3(Mathf.Sin(a) * ChamberR, H / 2, Mathf.Cos(a) * ChamberR);
            Kit.Box(c, new Vector3(ChamberR * Mathf.Tau / n + 0.02f, H, 0.08f), board, 1f, true, null, Mathf.RadToDeg(a));
        }
        Kit.Light(GrateAt + new Vector3(0, H - 0.3f, 0), new Color(1f, 0.85f, 0.7f), 0.6f, 5);
        foreach (var o in new[] { new Vector3(-1.2f, 0, 0.8f), new Vector3(1.3f, 0, -0.5f) })
            Kit.Cylinder(GrateAt + o + new Vector3(0, H - 0.25f, 0), 0.28f, 0.5f, AnnexMesh.Solid(new Color(0.15f, 0.14f, 0.13f), 0.8f, 0.3f), false);
        // the 24 CO2 jets: little nozzles round the wall at two heights
        var nozzle = AnnexMesh.Solid(new Color(0.65f, 0.66f, 0.68f), 0.4f, 0.7f);
        for (int i = 0; i < 24; i++)
        {
            float a = i * Mathf.Tau / 12 + (i >= 12 ? 0.26f : 0);
            var at = GrateAt + new Vector3(Mathf.Sin(a) * (ChamberR - 0.1f), i >= 12 ? 2.5f : 0.6f, Mathf.Cos(a) * (ChamberR - 0.1f));
            Kit.Cylinder(at, 0.025f, 0.12f, nozzle, false).RotationDegrees = new Vector3(90, Mathf.RadToDeg(a), 0);
        }
        // the grate on its stand and the log on it
        var steel = AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.21f), 0.6f, 0.6f);
        for (int k = -3; k <= 3; k++) Kit.Box(GrateAt + new Vector3(k * 0.08f, 0.45f, 0), new Vector3(0.02f, 0.02f, 0.6f), steel, 1f, false);
        foreach (int s in new[] { -1, 1 }) Kit.Box(GrateAt + new Vector3(s * 0.26f, 0.22f, 0), new Vector3(0.04f, 0.44f, 0.5f), steel, 1f, false);
        Kit.Collider(GrateAt + new Vector3(0, 0.23f, 0), new Vector3(0.6f, 0.46f, 0.6f));
        _log = Model("log060", GrateAt + new Vector3(0, 0.46f, 0), 20);
        Click(GrateAt + new Vector3(0, 0.55f, 0), 1.6f, () => Say(_state == State.Dormant ? "A short length of oak log, about a kilo, bark still on. It looks completely ordinary." : "Ash on the grate.", 3));
        ChamberDetail(board);
    }

    /// <summary>The burn chamber in more detail (user 2026-12-14): a steel front with an up/down shutter across the gap
    /// in the ring, firebrick floor scorched round the grate, steel battens over the panel joints and bands top and
    /// bottom, the CO2 manifold rings feeding the jets, a hood and flue over the grate, a warning lamp, sign and
    /// temperature gauge outside, and the bank of CO2 cylinders behind the chamber piped into it.</summary>
    void ChamberDetail(Material board)
    {
        var steel = AnnexMesh.Solid(new Color(0.42f, 0.43f, 0.45f), 0.55f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.16f, 0.16f, 0.17f), 0.6f, 0.5f);
        var soot = AnnexMesh.Solid(new Color(0.05f, 0.045f, 0.04f), 1f);
        // scorch: a see-through smudge, not a hole
        StandardMaterial3D Scorch(float a) => new() { AlbedoColor = new Color(0.07f, 0.05f, 0.04f, a), Roughness = 1, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        var brick = AnnexMesh.Solid(new Color(0.42f, 0.27f, 0.2f), 0.95f);
        Vector3 Ring(float a, float r, float y) => GrateAt + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
        const float gapHalf = 0.471f;   // the gap's half-angle (the panel edges either side of it)
        // the chamber room's own door (GreenZ) is the shutter; its lamp, sign and gauge are on the greenhouse side
        float fz = GreenZ;
        // ---- the floor: firebrick in a disc, scorched black round the grate, a drain grating by the wall
        Kit.Cylinder(GrateAt + new Vector3(0, 0.008f, 0), ChamberR - 0.05f, 0.016f, brick, false);
        for (int k = 0; k < 9; k++)   // the brick courses: thin dark joints across the disc
        {
            float z = -2.4f + k * 0.6f, half = Mathf.Sqrt(Mathf.Max(0, (ChamberR - 0.1f) * (ChamberR - 0.1f) - z * z));
            Kit.Box(GrateAt + new Vector3(0, 0.0175f, z), new Vector3(half * 2, 0.003f, 0.012f), soot, 1f, false);
        }
        Kit.Cylinder(GrateAt + new Vector3(0, 0.0185f, 0), 1.3f, 0.001f, Scorch(0.35f), false);
        Kit.Cylinder(GrateAt + new Vector3(0, 0.0195f, 0), 0.8f, 0.001f, Scorch(0.4f), false);
        Kit.Cylinder(GrateAt + new Vector3(0.35f, 0.0205f, -0.4f), 0.45f, 0.001f, Scorch(0.35f), false);
        var drain = Ring(0.9f, ChamberR - 0.45f, 0.019f);
        for (int k = -2; k <= 2; k++) Kit.Box(drain + new Vector3(k * 0.05f, 0, 0), new Vector3(0.015f, 0.006f, 0.25f), dark, 1f, false);
        // ---- the ring: battens over each panel joint, steel bands at the top and bottom, soot up the inside
        int n = 20;
        for (int i = 0; i < n; i++)
        {
            float a = (i + 0.5f) * Mathf.Tau / n;
            if (Mathf.Abs(Mathf.Wrap(a - Mathf.Pi, -Mathf.Pi, Mathf.Pi)) < gapHalf + 0.05f) continue;
            Kit.Box(Ring(a, ChamberR - 0.055f, H / 2), new Vector3(0.07f, H - 0.02f, 0.03f), steel, 1f, false, null, Mathf.RadToDeg(a));
            if (i % 3 == 0)
                foreach (var (y, hgt, al) in new[] { (0.9f, 1.4f, 0.22f), (1.3f, 0.9f, 0.25f) })
                    Kit.Box(Ring(a + 0.12f, ChamberR - 0.044f - al * 0.01f, y), new Vector3(0.3f, hgt, 0.002f), Scorch(al), 1f, false, null, Mathf.RadToDeg(a + 0.12f));
        }
        List<Vector3> Arc(float r, float y)
        {
            var pts = new List<Vector3>();
            for (int k = 0; k <= 48; k++)
            {
                float a = Mathf.Pi + gapHalf + 0.03f + k * (Mathf.Tau - 2 * gapHalf - 0.06f) / 48;
                pts.Add(Ring(a, r, y));
            }
            return pts;
        }
        AnnexMesh.Tube(Root, Arc(ChamberR - 0.05f, 0.09f), _ => 0.03f, steel, 96, 6);        // the kick band
        AnnexMesh.Tube(Root, Arc(ChamberR - 0.05f, H - 0.12f), _ => 0.03f, steel, 96, 6);    // the top band
        // ---- the CO2 manifold: a ring pipe behind each row of jets, a riser up to the ceiling, valves on it
        var red = AnnexMesh.Solid(new Color(0.6f, 0.1f, 0.08f), 0.5f, 0.3f);
        AnnexMesh.Tube(Root, Arc(ChamberR - 0.12f, 0.6f), _ => 0.022f, red, 96, 8);
        AnnexMesh.Tube(Root, Arc(ChamberR - 0.12f, 2.5f), _ => 0.022f, red, 96, 8);
        var riser = Ring(Mathf.Pi + gapHalf + 0.25f, ChamberR - 0.12f, 0);
        AnnexMesh.Tube(Root, new[] { riser with { Y = 0.6f }, riser with { Y = 2.5f }, riser with { Y = H } }, _ => 0.028f, red, 6, 8);
        foreach (float y in new[] { 1.2f, 3.0f })
        {
            Kit.Cylinder(riser with { Y = y }, 0.045f, 0.08f, dark, false);
            var wheel = AnnexMesh.Inst(new TorusMesh { InnerRadius = 0.05f, OuterRadius = 0.065f, Rings = 16, RingSegments = 6 }, red, Root, riser with { Y = y } + (GrateAt - riser).Normalized() with { Y = 0 } * 0.1f);
            wheel.RotationDegrees = new Vector3(90, Mathf.RadToDeg(Mathf.Pi + gapHalf + 0.25f), 0);
        }
        // a thermocouple probe through the wall, pointed at the grate
        var probeAt = Ring(1.4f, ChamberR - 0.06f, 0.9f);
        AnnexMesh.Tube(Root, new[] { probeAt, probeAt.Lerp(GrateAt + Vector3.Up * 0.6f, 0.35f) }, _ => 0.008f, steel, 4, 6);
        // ---- the hood over the grate, its flue through the ceiling
        var hood = AnnexMesh.Inst(new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.62f, Height = 0.45f, RadialSegments = 20, CapTop = false, CapBottom = false }, dark, Root, GrateAt + new Vector3(0, H - 0.95f, 0));
        hood.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        Kit.Cylinder(GrateAt + new Vector3(0, H - 0.36f, 0), 0.17f, 0.72f, dark, false);
        AnnexMesh.Inst(new TorusMesh { InnerRadius = 0.6f, OuterRadius = 0.64f, Rings = 32, RingSegments = 6 }, steel, Root, GrateAt + new Vector3(0, H - 1.17f, 0));   // the hood's rim
        // ---- outside the front: the warning lamp over the shutter, the sign, the temperature gauge
        var lampAt = new Vector3(0, Annex.DoorHoleH + 0.35f, fz - WallT / 2 - 0.08f);
        Kit.Box(lampAt + new Vector3(0, 0, 0.05f), new Vector3(0.16f, 0.16f, 0.04f), dark, 1f, false);
        AnnexMesh.Ball(Root, lampAt, 0.065f, AnnexMesh.Solid(new Color(0.9f, 0.12f, 0.08f), 0.3f), new Vector3(1, 1, 0.8f));
        WallMount(Kit.Plate("BURN CHAMBER\nCO2 SUPPRESSION\nDO NOT ENTER WHEN LAMP IS LIT", new Vector3(-1.5f, 1.65f, fz - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Caution), "060 chamber sign");
        var gauge = new Vector3(1.1f, 1.5f, fz - WallT / 2 - 0.03f);
        Kit.Cylinder(gauge, 0.11f, 0.05f, dark, false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Cylinder(gauge + new Vector3(0, 0, -0.026f), 0.095f, 0.004f, AnnexMesh.Solid(new Color(0.92f, 0.9f, 0.84f), 0.6f), false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Box(gauge + new Vector3(0.03f, 0.03f, -0.031f), new Vector3(0.006f, 0.08f, 0.003f), AnnexMesh.Solid(new Color(0.7f, 0.05f, 0.05f), 0.5f), 1f, false, null, 0).RotationDegrees = new Vector3(0, 0, -40);
        Kit.Plate("CHAMBER TEMP", gauge + new Vector3(0, 0.17f, 0.015f), 180, 0.22f, AnnexPlates.Style.Black);
        // ---- the CO2 bank: six cylinders chained against the back wall behind the chamber, piped in over the top
        float bz = Depth - 0.25f;
        for (int k = 0; k < 6; k++)
        {
            var c = new Vector3(3.3f + k * 0.42f, 0, bz);
            Kit.Cylinder(c + new Vector3(0, 0.75f, 0), 0.16f, 1.5f, AnnexMesh.Solid(new Color(0.22f, 0.23f, 0.24f), 0.5f, 0.4f), true);
            AnnexMesh.Ball(Root, c + new Vector3(0, 1.5f, 0), 0.16f, AnnexMesh.Solid(new Color(0.22f, 0.23f, 0.24f), 0.5f, 0.4f), new Vector3(1, 0.55f, 1));
            Kit.Cylinder(c + new Vector3(0, 1.62f, 0), 0.04f, 0.1f, steel, false);   // the valve
            Kit.Box(c + new Vector3(0, 0.95f, 0.17f - 0.02f), new Vector3(0.36f, 0.12f, 0.005f), AnnexMesh.Solid(new Color(0.85f, 0.8f, 0.2f), 0.7f), 1f, false);   // the CO2 band
        }
        Kit.Box(new Vector3(3.3f + 2.5f * 0.42f, 1.1f, bz + 0.17f), new Vector3(2.6f, 0.04f, 0.02f), dark, 1f, false);   // the restraining chain bar
        var head = new Vector3(3.3f, 1.75f, bz);
        AnnexMesh.Tube(Root, new[] { head, head + new Vector3(5 * 0.42f, 0, 0) }, _ => 0.025f, red, 4, 8);
        var into = Ring(0.35f, ChamberR + 0.05f, 2.5f);
        AnnexMesh.Tube(Root, new[] { head, new Vector3(head.X, 2.9f, bz), new Vector3(into.X, 2.9f, into.Z + 0.4f), into with { Y = 2.9f } }, _ => 0.025f, red, 24, 8);
        Kit.Plate("CO2 - BURN CHAMBER\nSUPPRESSION BANK", new Vector3(3.3f + 2.5f * 0.42f, 2.1f, Depth - 0.004f), 180, 0.6f, AnnexPlates.Style.Steel);
    }

    // ---------------------------------------------------------------- tick

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode)
        {
            // --photo-bare: no flames (to see the model); --photo-run=k: the run pose at speed k (0..1), frozen at phase 'k' too
            bool bare = System.Array.IndexOf(CmdArgs.All, "--photo-bare") >= 0;
            // the label photo is of the tree: the skeleton only stands for the model checks (--photo-bare / --photo-run)
            if (!bare && !CmdArgs.All.Any(x => x.StartsWith("--photo-run="))) { _skel.Visible = false; _flames.Emitting = false; return; }
            float run = CmdArgs.All.FirstOrDefault(x => x.StartsWith("--photo-run=")) is { } r ? float.Parse(r[12..], System.Globalization.CultureInfo.InvariantCulture) : 0.4f;
            _skel.Visible = true; _skel.Position = GrateAt + new Vector3(0, 0, -0.5f); _flames.Emitting = !bare; _glow.Visible = !bare;
            _gait = CmdArgs.All.FirstOrDefault(x => x.StartsWith("--photo-phase=")) is { } ph ? float.Parse(ph[14..], System.Globalization.CultureInfo.InvariantCulture) : _gait;
            Pose(run / 14, 0); return;
        }
        switch (_state)
        {
            case State.Dormant:
                if (AnnexFires.Near(W(GrateAt), 1.0f) is { } f && f.Source != "060") Ignite("fire reached the wood");
                break;
            case State.Burning:
                _stateT += ft;
                if (_stateT > 70 * 3) Rise();
                break;
            case State.Loose: if (_melting != null) Melt(ft); else Hunt(ft); break;
            case State.Strangling: Strangle(ft); break;
            case State.Dust:
                // SCP-073 near the greenhouse (user card 2026-12-14): the sapling dies, and nothing more is ever cut from it
                if (Scp073.Withers(W(GrateAt))) { if (!_saplingDead) { _saplingDead = true; if (Log) GD.Print("[060] the sapling withered (073)"); } }
                if (!_saplingDead && (_regrowT -= ft) <= 0)
                {
                    _state = State.Dormant; _log.Visible = true;
                    if (Log) GD.Print("[060] a new sample on the grate");
                }
                break;
        }
        foreach (var d in _melted) if (GodotObject.IsInstanceValid(d) && !d.Open) d.Open = true;   // melted: they don't shut again
        FireTeam(ft);
    }

    void Ignite(string why)
    {
        if (_state != State.Dormant) return;
        _state = State.Burning; _stateT = 0;
        _logFire = AnnexFires.Start(Root, W(GrateAt + new Vector3(0, 0.45f, 0)), 0.5f, 8, "060");
        SayNear(W(GrateAt), "The log catches. The flames are the wrong colour - too red, too tall - and something stands up out of them.", 5, 20);
        if (Log) GD.Print($"[060] ignited: {why}");
    }

    void Rise()
    {
        _state = State.Loose; _stateT = 0; _hits = 0; _damage = 0; _playerHelped = false; _glow.LightEnergy = 1.4f;
        _log.Visible = false;
        var g = _skel.GlobalTransform; var world = Root.GetParent();
        if (_skel.GetParent() == Root) { Root.RemoveChild(_skel); world.AddChild(_skel); _skel.GlobalTransform = g; }
        _skel.GlobalPosition = W(GrateAt + new Vector3(0, 0, -0.6f));
        _skel.Visible = true; _flames.Emitting = true; _body.CollisionLayer = 8;
        _lastTrail = _skel.GlobalPosition;
        Sound("SFX\\Horror\\Horror" + Rand(0, 16) + ".ogg", GrateAt + Vector3.Up, 20);
    }

    void Hunt(float ft)
    {
        var at = _skel.GlobalPosition;
        if ((_stateT += ft) % 20 < ft || _prey == null) _prey = AnnexWorld.Nearest(A, at, 50);
        if (_prey is not { } p) { Pose(0, ft); return; }
        float dist = new Vector2(p.At.X - at.X, p.At.Z - at.Z).Length();
        if (_leaping)
        {
            _leapT += ft / 70 / 0.55f;
            var pos = _leapFrom.Lerp(_leapTo, Mathf.Min(1, _leapT));
            pos.Y += Mathf.Sin(Mathf.Min(1, _leapT) * Mathf.Pi) * 1.1f;
            _skel.GlobalPosition = pos;
            LeapPose(_leapT);
            if (_leapT >= 1) _leaping = false;
        }
        else
        {
            float speed = (_slow > 0 ? 2.5f : 5.0f) / 70 * ft;
            if (_slow > 0) _slow -= ft;
            if (dist > 2.5f && dist < 6 && Rng.Next(80) == 0 && Mathf.Abs(p.At.Y - at.Y) < 1 && Reach(at, p.At))
            {
                _leaping = true; _leapT = 0; _leapFrom = at; _leapTo = p.At with { Y = at.Y } + (at - p.At).Normalized() * 0.6f;
                Sound("SFX\\General\\Slash1.ogg", L(at) + Vector3.Up, 8);
            }
            else if (((_doorScan -= ft) <= 0) && (_doorScan = 8) > 0 && DoorAhead(at, p.At, dist) is { } door)
            {
                _melting = door; _meltT = 0;
                if (Log) GD.Print($"[060] melting the door at {door.GlobalPosition:0.0}");
            }
            else
            {
                var next = _walk.Advance(A, at, Via(at, p.At, (CheckZ, 2.5f), (GreenZ, 0f)), speed, ft);
                next.Y = AnnexWorld.Floor(A, next);
                var d = next - at; d.Y = 0;
                if (d.LengthSquared() > 1e-6f) _skel.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
                _skel.GlobalPosition = next;
                Pose(d.Length(), ft);
            }
        }
        // water puts it out: SCP-054's puddles and fountain, anything flooded
        if (AnnexWater.Near(_skel.GlobalPosition))
        {
            Sound("SFX\\General\\Hiss.ogg", L(_skel.GlobalPosition) + Vector3.Up, 12);
            Dust("It runs into the water. A great hiss of steam - and the bones slump into a grey sludge of ash.");
            return;
        }
        // fire where it runs
        if (_skel.GlobalPosition.DistanceTo(_lastTrail) > 4)
        {
            _lastTrail = _skel.GlobalPosition;
            AnnexFires.Start(A, _lastTrail with { Y = AnnexWorld.Floor(A, _lastTrail) }, 0.45f, 12, "060");
        }
        // caught someone: it strangles them
        if (dist < 0.8f && Mathf.Abs(p.At.Y - _skel.GlobalPosition.Y) < 1.5f && Reach(_skel.GlobalPosition, p.At))
        {
            _state = State.Strangling; _stateT = 0; _victim = p.Npc; _yellT = 0;
            if (p.Npc == null)
            {
                Say("Burning bone fingers close round your throat.", 3);
                Sfx.Play2D(Player, "SFX\\SCP\\294\\burn.ogg", 1f);
            }
        }
        // in the burn chamber: the CO2 button will take it
    }

    float _yellT;

    /// <summary>Nothing solid between it and them, chest to chest (user 2026-12-14: it grabbed the player through a wall).</summary>
    bool Reach(Vector3 from, Vector3 to)
    {
        var q = PhysicsRayQueryParameters3D.Create(from + Vector3.Up * 1.2f, to + Vector3.Up * 1.2f, 1 | DoorNode.DoorLayer);
        return A.GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    void Strangle(float ft)
    {
        _stateT += ft;
        GripPose(_stateT / 70);
        if (_victim == null)
        {
            Player.ForceMove = 0;
            AnnexEffects.SpeedThisTick(0.05f);
            A.Ui.Tint(new Color(0.6f, 0.15f, 0.02f, Mathf.Min(0.5f, _stateT / 70 / 4)));
            var to = _skel.GlobalPosition - Player.GlobalPosition; to.Y = 0;
            var dir = to.LengthSquared() > 0.01f ? to.Normalized() : Vector3.Forward;
            var hold = Player.GlobalPosition + dir * 0.55f;
            hold.Y = AnnexWorld.Floor(A, Player.GlobalPosition);
            _skel.GlobalPosition = hold;
            // the burning, and you yelling (user 2026-12-14)
            if (Player.KillTimer >= 0 && (_yellT -= ft) <= 0)
            {
                _yellT = 70 * Rnd(0.6f, 0.95f);
                Sfx.Play2D(Player, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 1f);
                if (Rng.Next(2) == 0) Sfx.Play2D(Player, "SFX\\SCP\\294\\burn.ogg", 0.8f);
                Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f);
            }
            if (_stateT > 70 * 2.8f && Player.KillTimer >= 0)
                Player.KillAs(DeathKind.Choke, _skel.GlobalPosition, "SCP-060-Alpha strangled you with burning hands.\n\nCause of death: asphyxiation and burns.");
            if (Player.KillTimer < 0 && _stateT > 70 * 4) { _state = State.Loose; _prey = null; }
        }
        else
        {
            if (GodotObject.IsInstanceValid(_victim) && !_victim.IsDead) _victim.Hurt(ft * 0.8f);
            if (!GodotObject.IsInstanceValid(_victim) || _victim.IsDead || _stateT > 70 * 6) { _state = State.Loose; _victim = null; _prey = null; }
        }
    }

    /// <summary>The run (user 2026-12-14: "a better running animation"): a sprinter's cycle driven by distance covered -
    /// long strides, the swinging leg folding high under it, the foot planting heel first, arms pumping bent at the
    /// elbow against the legs, the body pitched forward and twisting, bobbing twice a stride. Still: a crouched,
    /// swaying stand, hands hooked.</summary>
    void Pose(float speed, float ft)
    {
        float run = Mathf.Clamp(speed * 14, 0, 1);     // 1 at full speed (5 m/s)
        _gait += speed / 1.9f * Mathf.Tau;              // a stride (two steps) every 1.9 m
        float t = _stateT / 70f;
        void Leg(Node3D leg, Node3D knee, Node3D foot, Vector3 at, float ph)
        {
            float sw = Mathf.Sin(ph), fwd = Mathf.Cos(ph);   // fwd > 0: the leg is swinging forward through the air
            float thigh = Mathf.Lerp(0.12f, 0.15f + 0.85f * sw, run);
            float bend = Mathf.Lerp(0.35f, 0.25f + 1.55f * Mathf.Max(0, fwd) * (0.4f + 0.6f * Mathf.Max(0, sw + 0.5f)), run);
            leg.Position = at;
            leg.Rotation = new Vector3(thigh, 0, 0);
            knee.Rotation = new Vector3(-bend, 0, 0);
            foot.Rotation = new Vector3(Mathf.Lerp(0.2f, 0.35f * Mathf.Max(0, sw) - 0.55f * Mathf.Max(0, -sw) * Mathf.Max(0, -fwd), run), 0, 0);
        }
        float bob = Mathf.Lerp(-0.07f + Mathf.Sin(t * 2.1f) * 0.008f, -0.05f + Mathf.Abs(Mathf.Cos(_gait)) * 0.06f, run);
        _hips.Position = _hipsAt + Vector3.Up * bob;
        Leg(_legL, _kneeL, _footL, _legLAt + Vector3.Up * bob, _gait);
        Leg(_legR, _kneeR, _footR, _legRAt + Vector3.Up * bob, _gait + Mathf.Pi);
        float sw2 = Mathf.Sin(_gait);
        _hips.Rotation = new Vector3(Mathf.Lerp(-0.12f, -0.22f, run), -0.14f * sw2 * run, 0);
        _spine.Rotation = new Vector3(Mathf.Lerp(-0.25f + Mathf.Sin(t * 1.3f) * 0.04f, -0.28f, run), 0.3f * sw2 * run, Mathf.Sin(t * 0.9f) * 0.05f * (1 - run));
        _head.Rotation = new Vector3(Mathf.Lerp(0.3f, 0.42f, run), Mathf.Sin(t * 0.7f) * 0.25f * (1 - run), 0);
        // arms against the legs: the left arm comes forward with the right leg
        _armL.Rotation = new Vector3(Mathf.Lerp(0.45f + Mathf.Sin(t * 1.7f) * 0.08f, 0.2f - 0.95f * sw2, run), 0, -0.25f + 0.1f * run);
        _armR.Rotation = new Vector3(Mathf.Lerp(0.45f + Mathf.Sin(t * 1.7f + 1) * 0.08f, 0.2f + 0.95f * sw2, run), 0, 0.25f - 0.1f * run);
        _elbowL.Rotation = new Vector3(Mathf.Lerp(0.9f, 1.25f + 0.35f * Mathf.Max(0, -sw2), run), 0, 0);
        _elbowR.Rotation = new Vector3(Mathf.Lerp(0.9f, 1.25f + 0.35f * Mathf.Max(0, sw2), run), 0, 0);
    }

    /// <summary>In the air: arms flung forward to grab, legs tucked.</summary>
    void LeapPose(float k)
    {
        float tuck = Mathf.Sin(Mathf.Min(1, k) * Mathf.Pi);
        _hips.Position = _hipsAt; _legL.Position = _legLAt; _legR.Position = _legRAt;
        _hips.Rotation = new Vector3(-0.35f * tuck, 0, 0); _spine.Rotation = new Vector3(-0.3f * tuck, 0, 0); _head.Rotation = new Vector3(0.5f, 0, 0);
        _armL.Rotation = new Vector3(1.6f, 0, -0.15f); _armR.Rotation = new Vector3(1.6f, 0, 0.15f);
        _elbowL.Rotation = _elbowR.Rotation = new Vector3(0.25f, 0, 0);
        _legL.Rotation = new Vector3(0.9f * tuck, 0, 0); _legR.Rotation = new Vector3(0.3f * tuck, 0, 0);
        _kneeL.Rotation = new Vector3(-1.3f * tuck, 0, 0); _kneeR.Rotation = new Vector3(-1.6f * tuck, 0, 0);
    }

    /// <summary>Hands out in front, gripping (a throat, a door).</summary>
    void GripPose(float t)
    {
        _hips.Position = _hipsAt + Vector3.Down * 0.05f; _legL.Position = _legLAt + Vector3.Down * 0.05f; _legR.Position = _legRAt + Vector3.Down * 0.05f;
        _hips.Rotation = new Vector3(-0.1f, 0, 0); _spine.Rotation = new Vector3(-0.2f, Mathf.Sin(t * 9) * 0.06f, 0); _head.Rotation = new Vector3(0.25f, 0, 0);
        _armL.Rotation = new Vector3(1.35f, 0, -0.1f); _armR.Rotation = new Vector3(1.35f, 0, 0.1f);
        _elbowL.Rotation = _elbowR.Rotation = new Vector3(0.45f + Mathf.Sin(t * 13) * 0.05f, 0, 0);
        _legL.Rotation = new Vector3(0.45f, 0, 0); _legR.Rotation = new Vector3(-0.2f, 0, 0);
        _kneeL.Rotation = new Vector3(-0.6f, 0, 0); _kneeR.Rotation = new Vector3(-0.3f, 0, 0);
        _footL.Rotation = new Vector3(0.15f, 0, 0); _footR.Rotation = new Vector3(-0.1f, 0, 0);
    }

    // ---------------------------------------------------------------- doors

    /// <summary>A shut door within reach, between it and what it's after (and nearer than that).</summary>
    DoorNode? DoorAhead(Vector3 at, Vector3 goal, float preyDist)
    {
        var to = goal - at; to.Y = 0;
        if (to.LengthSquared() < 0.01f) return null;
        to = to.Normalized();
        var head = _walk.Path.Count > 0 ? (_walk.Path[0] - at) with { Y = 0 } : to;
        if (head.LengthSquared() > 0.01f) head = head.Normalized();
        foreach (var d in A.Facility.Doors)
        {
            if (d.Open || d.OpenState > 20 || !GodotObject.IsInstanceValid(d)) continue;
            var dp = d.GlobalPosition - at;
            if (Mathf.Abs(dp.Y) > 2) continue;
            dp.Y = 0;
            float dd = dp.Length();
            if (dd > 1.5f || dd > preyDist) continue;
            if (dd > 0.2f && dp.Normalized().Dot(head) < 0.3f && dp.Normalized().Dot(to) < 0.3f) continue;
            return d;
        }
        return null;
    }

    /// <summary>At a shut door: hands flat on it, the steel heating through dull red to yellow-white, sagging - then
    /// it gives, and stays open, scorched. Three seconds (a big door, six).</summary>
    void Melt(float ft)
    {
        var d = _melting!;
        if (!GodotObject.IsInstanceValid(d)) { _melting = null; return; }
        _meltT += ft;
        _stateT += ft;
        float need = 70 * (d.Data.Kind == 1 ? 6 : 3), k = Mathf.Clamp(_meltT / need, 0, 1);
        var at = _skel.GlobalPosition; var dp = d.GlobalPosition - at; dp.Y = 0;
        if (dp.LengthSquared() > 0.01f) _skel.Rotation = new Vector3(0, Mathf.Atan2(-dp.X, -dp.Z), 0);
        if (dp.Length() > 0.75f) { var n = at + dp.Normalized() * Mathf.Min(dp.Length() - 0.7f, 3f / 70 * ft); n.Y = AnnexWorld.Floor(A, n); _skel.GlobalPosition = n; }
        GripPose(_meltT / 70);
        if (_meltT <= ft * 1.01f)
        {
            _hot = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.45f, 0.47f), Metallic = 0.5f, Roughness = 0.5f, EmissionEnabled = true };
            d.SetLeafMaterial(_hot);
            _meltFx = new Node3D();
            A.AddChild(_meltFx);
            _meltFx.GlobalPosition = d.GlobalPosition;
            var fx = AnnexFx.Fire(_meltFx, new Vector3(0, 1.1f, 0), new Vector3(0.5f, 0.7f, 0.05f), 90, 0.5f);
            fx.flames.GlobalRotation = d.GlobalRotation;
            Sound("SFX\\General\\Hiss.ogg", L(d.GlobalPosition) + Vector3.Up, 12, 0.7f);
            SayNear(d.GlobalPosition, "The burning skeleton presses its hands flat to the door. The steel under them starts to glow.", 4, 14);
        }
        // dull red -> orange -> yellow-white, brightening
        var glow = k < 0.5f ? new Color(0.6f, 0.05f, 0.0f).Lerp(new Color(1f, 0.35f, 0.05f), k * 2) : new Color(1f, 0.35f, 0.05f).Lerp(new Color(1f, 0.85f, 0.5f), (k - 0.5f) * 2);
        _hot!.Emission = glow;
        _hot.EmissionEnergyMultiplier = 0.3f + k * 3.2f;
        _hot.AlbedoColor = new Color(0.45f, 0.45f, 0.47f).Lerp(new Color(0.25f, 0.08f, 0.03f), k);
        if (_meltT % 35 < ft) Sound("SFX\\General\\Hiss.ogg", L(d.GlobalPosition) + Vector3.Up, 10, 0.5f + k * 0.4f);
        if (_meltT < need) return;
        // through
        d.Open = true; d.Locked = true; d.AutoClose = false;
        _melted.Add(d);
        var burnt = new StandardMaterial3D { AlbedoColor = new Color(0.09f, 0.07f, 0.06f), Roughness = 0.95f, EmissionEnabled = true, Emission = new Color(0.6f, 0.15f, 0.02f), EmissionEnergyMultiplier = 0.4f };
        d.SetLeafMaterial(burnt);
        if (_meltFx != null) { var fx = _meltFx; fx.GetTree().CreateTimer(6).Timeout += () => { if (GodotObject.IsInstanceValid(fx)) fx.QueueFree(); }; _meltFx = null; }
        AnnexFires.Start(A, d.GlobalPosition with { Y = AnnexWorld.Floor(A, d.GlobalPosition) }, 0.5f, 10, "060");
        SayNear(d.GlobalPosition, "The door sags in its frame, glowing - and the burning thing shoulders through the softened steel.", 4, 14);
        if (Log) GD.Print($"[060] melted through the door at {d.GlobalPosition:0.0}");
        _melting = null; _prey = null; _walk.Path.Clear();
    }

    // ---------------------------------------------------------------- the guards' fire team

    /// <summary>While it's loose every MTF unit and guard nearby carries an extinguisher (user 2026-12-14): those within
    /// 25 m close to a few metres from it, face it and spray, a burst every second or so (half a player's blast each).
    /// When it's down or gone they drop back into their own routine.</summary>
    void FireTeam(float ft)
    {
        bool loose = _state is State.Loose or State.Strangling;
        if (!loose) { if (_team.Count > 0) Disband(); return; }
        var at = _skel.GlobalPosition;
        if ((_teamScan -= ft) <= 0)
        {
            _teamScan = 35;
            foreach (var m in NpcMtf.All)
                if (!m.IsDead && m.GlobalPosition.DistanceTo(at) < 45 && !_team.ContainsKey(m)) Join(m);
            foreach (var h in NpcHuman.All)
                if (h.Role == HumanRole.Guard && !h.IsDead && h.GlobalPosition.DistanceTo(at) < 45 && !_team.ContainsKey(h)) Join(h);
            foreach (var n in _team.Keys.ToList())
                if (!GodotObject.IsInstanceValid(n) || Dead(n) || n.GlobalPosition.DistanceTo(at) > 60) Leave(n);
        }
        foreach (var n in _team.Keys.ToList())
        {
            if (!GodotObject.IsInstanceValid(n)) { _team.Remove(n); continue; }
            var (prop, cd) = _team[n];
            float yaw = n is NpcMtf mt ? Mathf.DegToRad(mt.Angle) : n is NpcHuman hu ? Mathf.DegToRad(hu.Yaw) : 0;
            var basis = new Basis(Vector3.Up, yaw);
            var nozzle = n.GlobalPosition + basis * new Vector3(-0.24f, 0.72f, -0.22f);
            prop.GlobalTransform = new Transform3D(basis * new Basis(Vector3.Right, -0.25f), n.GlobalPosition + basis * new Vector3(-0.24f, 0.45f, -0.12f));
            float dist = n.GlobalPosition.DistanceTo(at);
            var away = (n.GlobalPosition - at) with { Y = 0 };
            var stand = at + (away.LengthSquared() > 0.01f ? away.Normalized() : Vector3.Back) * 2.6f;
            if (dist < 25)
            {
                if (n is NpcMtf m) { m.Override = stand; m.OverrideLook = at; }
                else if (n is NpcHuman h) h.Compel(stand, at);
            }
            cd -= ft;
            if (dist < 3.8f && cd <= 0)
            {
                cd = 70 * Rnd(0.9f, 1.4f);
                var puff = AnnexFx.Steam(A, nozzle.Lerp(at + Vector3.Up, 0.5f), new Vector3(0.35f, 0.35f, 0.35f), 40, 0.5f);
                puff.OneShot = true; puff.Emitting = true;
                puff.GetTree().CreateTimer(3).Timeout += () => { if (GodotObject.IsInstanceValid(puff)) puff.QueueFree(); };
                Sound("SFX\\General\\Hiss.ogg", L(nozzle), 10, 1.1f);
                AnnexFires.Douse(at, 1.2f);
                Blasted(1f, false);
                if (_state == State.Dust) return;
            }
            _team[n] = (prop, cd);
        }
    }

    static bool Dead(Node3D n) => n is NpcMtf m ? m.IsDead : n is NpcHuman h && h.IsDead;

    void Join(Node3D n)
    {
        var prop = AnnexModels.Make("extinguisher")!;
        prop.TopLevel = true;
        n.AddChild(prop);
        _team[n] = (prop, 70 * Rnd(0.3f, 1f));
    }

    void Leave(Node3D n)
    {
        if (_team.TryGetValue(n, out var e) && GodotObject.IsInstanceValid(e.prop)) e.prop.QueueFree();
        _team.Remove(n);
        if (!GodotObject.IsInstanceValid(n)) return;
        if (n is NpcMtf m) { m.Override = null; m.OverrideLook = null; }
        else if (n is NpcHuman h) h.Release();
    }

    void Disband() { foreach (var n in _team.Keys.ToList()) Leave(n); }

    /// <summary>A burst of extinguisher powder caught it: it staggers and slows; three blasts' worth and it's ash.</summary>
    void Blasted(float amount, bool player)
    {
        if (_state is not (State.Loose or State.Strangling)) return;
        _damage += amount; _hits++; _slow = 70 * 1.5f;
        _glow.LightEnergy = 1.4f * (1 - 0.7f * Mathf.Clamp(_damage / Takes, 0, 1));   // the fire on it dies down as it's doused
        if (player) _playerHelped = true;
        if (_state == State.Strangling) { _state = State.Loose; Player.ForceMove = 0; _victim = null; _prey = null; }
        if (_damage >= Takes) Dust(player ? "The last blast of powder takes the fire out of it. The bones fall apart into ash." : "The guards' extinguishers smother it. The bones fall apart into a heap of grey ash.");
        else if (player) Say(_damage < Takes * 0.33f ? "You blast it with the extinguisher. It staggers back, flames guttering - then they climb again."
            : _damage < Takes * 0.75f ? "The flames on it are lower now, patchy. It keeps coming." : "It's barely burning. A few more blasts.", 3);
        if (Log) GD.Print($"[060] blasted ({(player ? "player" : "guard")}) {_damage:0.0}/{Takes}");
    }

    void PlayerSprayed(Vector3 from, Vector3 dir)
    {
        if (_state is State.Loose or State.Strangling && AnnexExtinguisher.Hits(from, dir, _skel.GlobalPosition + Vector3.Up)) Blasted(1, true);
    }

    void Purge()
    {
        Sound("SFX\\General\\Hiss.ogg", GrateAt + Vector3.Up, 14, 1);
        AnnexFx.Steam(Root, GrateAt + new Vector3(0, 1.2f, 0), new Vector3(ChamberR * 0.8f, 1, ChamberR * 0.8f), 140, 0.4f);
        AnnexFires.Douse(W(GrateAt), ChamberR + 0.5f);
        bool inside = _state is State.Loose or State.Strangling && L(_skel.GlobalPosition) is var l && new Vector2(l.X - GrateAt.X, l.Z - GrateAt.Z).Length() < ChamberR;
        if (inside) { _playerHelped = true; Dust("The CO2 jets roar. When the white clears there's nothing on the chamber floor but a heap of grey ash."); return; }
        if (_state == State.Burning) { _state = State.Dormant; _log.Visible = true; Say("The CO2 jets smother the burning log before anything can climb out of it.", 4); return; }
        Say("The CO2 jets roar into an empty chamber.", 3);
    }

    void Dust(string msg)
    {
        _state = State.Dust; _regrowT = 70 * 300; _victim = null; _leaping = false;
        if (_melting != null)
        {
            // put out mid-melt: the door stays shut, scorched where its hands were
            if (GodotObject.IsInstanceValid(_melting)) _melting.SetLeafMaterial(new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.13f, 0.12f), Roughness = 0.9f, Metallic = 0.3f });
            _melting = null; if (_meltFx != null) { _meltFx.QueueFree(); _meltFx = null; }
        }
        Disband();
        if (_playerHelped) Achievements.Give(Achievements.Defeat060);
        _flames.Emitting = false; _skel.Visible = false; _body.CollisionLayer = 0;
        var at = _skel.GlobalPosition;
        AnnexMesh.Ball(A, at with { Y = AnnexWorld.Floor(A, at) + 0.02f }, 0.3f, AnnexMesh.Solid(new Color(0.35f, 0.34f, 0.33f), 1f), new Vector3(1, 0.15f, 1));
        Say(msg, 5);
        if (Log) GD.Print("[060] dust");
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "matches":
            case "flame031":
                if (!PlayerInside || DistTo(GrateAt + Vector3.Up * 0.5f) > 2.2f) return false;
                if (_state != State.Dormant) return false;
                if (item.Data.TempName == "flame031" && !AnnexFlame.Spend(item, (m, t) => Say(m, t))) return true;
                Say(item.Data.TempName == "matches" ? "You strike a match and hold it to the bark." : "You turn the flame projector on the log.", 3);
                Ignite("the player");
                return true;
        }
        return false;
    }

    public override string Describe() => $"{_state}{(_melting != null ? " melting" : "")} at {L(_skel.GlobalPosition):0.0} dmg {_damage:0.0} team {_team.Count} melted {_melted.Count} prey {(_prey?.Npc?.Name ?? (_prey != null ? "player" : "-"))}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "light": Ignite("test"); break;
            case "rise": Ignite("test"); _stateT = 70 * 3; break;
            case "purge": Ignite("test"); _stateT = 70 * 3; Tick(1); Purge(); break;
            case "door": Ignite("test"); _stateT = 70 * 3; Tick(1); Entrance!.Open = false; A.Facility.Doors.First(d => d.Data.Kind == 0 && d.GlobalPosition.DistanceTo(W(new Vector3(2.5f, 0, CheckZ))) < 0.5f).Open = false; break;
            case "guards":
                Ignite("test"); _stateT = 70 * 3; Tick(1);
                for (int i = 0; i < 2; i++) Population.SpawnTest(HumanRole.Guard, W(new Vector3(-2 + i * 4, 0, 6)), "guard", false);
                Player.Teleport(W(new Vector3(-3.2f, 0, 3.8f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi + 0.35f);   // in the greenhouse bay, watching
                break;
            case "water": Ignite("test"); _stateT = 70 * 3; Tick(1); AnnexWater.Spots.Add((W(new Vector3(0, 0, 6)), 1.0f)); break;
        }
    }

    const string DocText = @"Item #: SCP-060 (sample 060-S1, 1 kg)

Object Class: Keter

Special Containment Procedures: No open flame of any kind is permitted beyond the checkpoint. All lighters, matches and other ignition sources are to be surrendered at the bin. The sample is kept on the grate in the burn chamber, which is lined with asbestos board and fitted with 24 CO2 jets. The parent sapling is kept in the greenhouse bay.

Description: SCP-060 is a grove of oak trees. When any part of it is burned, SCP-060-Alpha emerges from the flames: a burning human skeleton which moves quickly, leaps, and attempts to strangle the nearest living person. It sets fire to anything it passes. It can be put down by smothering (CO2) or with extinguishers; it collapses to ash. Only one instance has ever been observed at a time.";

    const string TestLog = @"BURN TEST LOG - SAMPLE 060-S1

Test 1: 10 g shaving, ignited in the chamber. Alpha emerged in 3 s. CO2 purge at 6 s. Ash.
Test 2: as above. Purge delayed to 20 s (deliberate). Alpha reached the chamber wall in 2 s and was already climbing. Purge successful. Jets now on a hair trigger.
Test 3: CANCELLED.

NOTE: somebody brought a lighter past the checkpoint last week. If you're reading this: the bin is RIGHT THERE.";
}
