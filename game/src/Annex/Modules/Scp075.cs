using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-075 "Corrosive Snail" (rewritten by Aelanna). Euclid, no level or site stated: Heavy Containment, Level 3 (the
/// Euclid default). A bone-dry chamber: the resistant box on its plinth, a wall humidity gauge at 0.4%, humming
/// dehumidifiers, desiccant drums and racks; an airlock with the MOPP-4 (hazmat) locker.
/// User-approved card 2026-12-14: the breach cut the power, so the dehumidifiers are off and the humidity creeps up; at
/// 1% (or with water about) the snail wakes. Awake it's a fast, leaping predator: a hit drenches you in its caustic
/// secretion (heavy damage over time) and dissolves something you're carrying; a hazmat suit only slows the burning;
/// it corrodes through doors in a few seconds. Counters: desiccant packs, thrown (enough hits and it dries out, dormant,
/// safe to carry back); the room's breaker (power back on) stops it waking. SCP-294 asked for "SCP-075" pours a cup of
/// its secretion: poured on a door's lock it melts it; thrown at an SCP it does heavy damage; the cup is safe to carry.
/// </summary>
public sealed partial class Scp075 : AnnexModule
{
    public override string Number => "075";
    public override Node3D? Prowler => _snail;
    public override string Title => "Corrosive Snail";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 10f;
    public override float Depth => 13f;
    public override int EntranceKey => 3;   // Euclid, no level stated: the Level 3 default

    const float H = 3.4f, LockZ = 3.4f;
    const float WakeAt = 1.0f, DryAt = 0.4f, Creep = 0.6f / (70 * 60 * 7);   // ~7 min from dry to waking, unpowered
    const int DryHits = 3;
    static readonly Vector3 PlinthAt = new(0, 0, 9.2f), BoxAt = new(0, 1.0f, 9.2f), BreakerAt = new(-4.87f, 1.35f, 1.6f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum St { Boxed, Awake, Dormant, Carried }
    St _st = St.Boxed;
    bool _power;
    float _humidity = 0.42f;
    Node3D _breaker = null!;
    Label3D _gauge = null!;
    AudioStreamPlayer3D? _hum;
    Node3D _snail = null!;
    Vector3 _g;                      // the snail when out (global)
    AnnexWorld.Walker _walk = new();
    float _leap = -1;                // a leap in the air (0..1)
    Vector3 _leapFrom, _leapTo;
    float _cool, _drench, _dryHits, _doorT, _scan;
    DoorNode? _eating;
    readonly HashSet<DoorNode> _eaten = new();
    ItemNode? _dormantItem;
    NpcHuman.AnnexThreat _threat = null!;
    Node3D? _foot, _head, _shellN, _stalkL, _stalkR;
    float _crawlPh, _idleT, _moved, _trailRun;
    readonly List<(MeshInstance3D m, float age)> _trail = new();
    StandardMaterial3D? _slime;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.9f, 0, 7.4f), BoxAt + new Vector3(0, 0.05f, 0));
    public override float? PhotoFov => 40;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        // ---- the airlock: the MOPP-4 locker, desiccant shelf, the breaker
        Kit.Light(new Vector3(0, H - 0.15f, 1.7f), new Color(1f, 0.97f, 0.92f), 0.9f, 7);
        Partition(new Vector3(-hw, 0, LockZ), new Vector3(hw, 0, LockZ), H, wall,
            new AnnexKit.Hole(hw - 1.0f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 1.6f, 2.4f, 1.1f, 2.1f, true));
        Door(new Vector3(-1.0f, 0, LockZ), 0, 3);
        Model("locker", new Vector3(hw - 0.35f, 0, 0.9f), 90, true);
        Item("Hazmat Suit", "hazmatsuit", new Vector3(hw - 0.5f, 0.02f, 1.7f));
        WallMount(Kit.Plate("MOPP-4 MANDATORY\nBEYOND THIS DOOR", new Vector3(-2.4f, 2.0f, LockZ - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Hazard), "075 mopp");
        var shelf = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.54f), 0.5f, 0.5f);
        Kit.Box(new Vector3(hw - 0.3f, 0.9f, 2.6f), new Vector3(0.5f, 0.04f, 1.0f), shelf, 1f, true);
        for (int i = 0; i < 4; i++) Item("Desiccant Pack", "desiccant075", new Vector3(hw - 0.3f, 0.95f, 2.25f + i * 0.22f));
        _breaker = Model("breakerbox", BreakerAt, -90);
        AnnexEquip.SetBreaker(_breaker, false, true);
        WallMount(Kit.Plate("DEHUMIDIFIERS", new Vector3(-hw + 0.004f, 1.85f, BreakerAt.Z), 90, 0.42f, AnnexPlates.Style.Steel), "075 breaker");
        Click(_breaker, 1.6f, () => SetPower(!_power, true));
        Doc("Document SCP-075", DocText, new Vector3(hw - 0.3f, 0.95f, 3.0f));
        // ---- the chamber: dry, the box on its plinth, the gauge, dehumidifiers, drums
        Kit.Light(new Vector3(0, H - 0.15f, 7.0f), new Color(0.95f, 0.97f, 1f), 1.1f, 9);
        Kit.Light(new Vector3(0, H - 0.15f, 11.0f), new Color(0.95f, 0.97f, 1f), 0.9f, 8);
        var plinth = AnnexMesh.Solid(new Color(0.42f, 0.43f, 0.45f), 0.6f, 0.4f);
        Kit.Box(PlinthAt + new Vector3(0, 0.45f, 0), new Vector3(0.9f, 0.9f, 0.9f), plinth, 1f, true);
        // the resistant box: a clear-walled case with a steel frame and lid
        var frame = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.35f, 0.7f);
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.9f, 0.9f, 0.18f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Kit.Box(BoxAt + new Vector3(0, 0.1375f, 0), new Vector3(0.5f, 0.245f, 0.5f), glass, 1f, false);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(BoxAt + new Vector3(sx * 0.245f, 0.13f, sz * 0.245f), new Vector3(0.02f, 0.27f, 0.02f), frame, 1f, false);
        Kit.Box(BoxAt + new Vector3(0, 0.275f, 0), new Vector3(0.53f, 0.02f, 0.53f), frame, 1f, false);
        Kit.Box(BoxAt + new Vector3(0, 0.005f, 0), new Vector3(0.53f, 0.01f, 0.53f), frame, 1f, false);
        _snail = Model("snail075", BoxAt + new Vector3(0, 0.012f, 0), 30);
        _foot = _snail.GetNodeOrNull<Node3D>("Foot"); _head = _snail.GetNodeOrNull<Node3D>("Head"); _shellN = _snail.GetNodeOrNull<Node3D>("Shell");
        _stalkL = _head?.GetNodeOrNull<Node3D>("StalkL"); _stalkR = _head?.GetNodeOrNull<Node3D>("StalkR");
        DressChamber(hw);
        // the humidity gauge on the back wall
        _gauge = Kit.Readout(new Vector3(0, 2.2f, Depth - 0.03f), 180, 1.4f, 0.5f, new Color(0.5f, 1f, 0.6f), 40);
        // dehumidifiers, desiccant drums, racks of sacks
        var unit = AnnexMesh.Solid(new Color(0.78f, 0.79f, 0.76f), 0.6f, 0.2f);
        var grille = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.22f), 0.6f, 0.4f);
        foreach (float x in new[] { -hw + 0.55f, hw - 0.55f })
        {
            Kit.Box(new Vector3(x, 0.6f, 6.6f), new Vector3(0.7f, 1.2f, 0.9f), unit, 1f, true);
            Kit.Box(new Vector3(x + (x < 0 ? 0.352f : -0.352f), 0.75f, 6.6f), new Vector3(0.006f, 0.6f, 0.6f), grille, 1f, false);
        }
        var drum = AnnexMesh.Solid(new Color(0.2f, 0.3f, 0.55f), 0.6f, 0.3f);
        foreach (var p in new[] { new Vector3(-hw + 0.5f, 0, 11.6f), new Vector3(-hw + 1.15f, 0, 12.2f), new Vector3(-hw + 0.5f, 0, 12.3f) })
        {
            Kit.Cylinder(p + new Vector3(0, 0.45f, 0), 0.3f, 0.9f, drum, true);
            WallMount(Kit.Plate("SILICA\nDESICCANT", p + new Vector3(0, 0.5f, -0.305f), 180, 0.26f, AnnexPlates.Style.White), "075 drum");
        }
        // power: off since the breach
        SetPower(Args("--075power"), false);
        _threat = NpcHuman.AddThreat(_snail, true, null, () => _st == St.Awake);
        _threat.Label = "075";
        // SCP-294: "SCP-075" pours its secretion
        var prev294 = ScpcbD.Game.Scp294Ui.Special;
        ScpcbD.Game.Scp294Ui.Special = (drink, tray) =>
        {
            if (drink.Replace(" ", "").Replace("-", "") is "scp075" or "075" or "corrosivesnail" or "snailsecretion")
            {
                Facility.SpawnItem("Cup of SCP-075 Secretion", "cup075", tray.X, tray.Y, tray.Z);
                return true;
            }
            return prev294?.Invoke(drink, tray);
        };
        AnnexEffects.Debuffs.Add(() => _drench > 0 ? ("corroding", "Caustic burns", true, -1) : null);
    }

    // ---------------------------------------------------------------- the crawl (user 2026-12-16: it slid about rigid)

    /// <summary>A snail's crawl: waves run along the sole, so the body stretches forward and draws its tail after it;
    /// the head probes, the eye-stalks wave and the shell rocks on top. Boxed, it barely moves (stalks only). In a leap
    /// it pulls into its shell. A caustic slime trail is left behind while it's loose.</summary>
    void AnimateSnail(float ft)
    {
        if (_foot == null || _head == null || _shellN == null) return;
        float dt = ft / 70f;
        _idleT += dt;
        bool loose = _st == St.Awake;
        float speed = loose ? Mathf.Clamp(_moved / Mathf.Max(dt, 1e-4f) / 2f, 0, 1) : 0;
        _crawlPh += dt * (1.2f + 9f * speed);
        float wave = Mathf.Sin(_crawlPh);
        float leap = _leap >= 0 ? Mathf.Sin(Mathf.Clamp(_leap, 0, 1) * Mathf.Pi) : 0;
        float stretch = (loose ? 0.1f + 0.05f * speed : 0.03f) * wave;
        _foot.Scale = new Vector3(1 - stretch * 0.3f, 1 - stretch * 0.2f, 1 + stretch) * (1 - 0.25f * leap);
        _head.Position = new Vector3(0.004f * Mathf.Sin(_idleT * 0.9f), 0.045f + 0.006f * Mathf.Sin(_idleT * 1.3f) - 0.02f * leap, -0.09f - 0.02f * stretch / 0.15f + 0.05f * leap);
        _head.RotationDegrees = new Vector3(-6 * Mathf.Sin(_idleT * 1.1f), 14 * Mathf.Sin(_idleT * 0.6f), 0);
        _head.Scale = Vector3.One * (1 - 0.5f * leap);
        _shellN.Position = new Vector3(0, 0.05f + 0.004f * Mathf.Abs(wave) * speed, 0.03f + 0.01f * stretch);
        _shellN.RotationDegrees = new Vector3(4 * Mathf.Sin(_crawlPh * 0.5f) * (0.3f + speed), 0, 5 * Mathf.Sin(_crawlPh) * (0.3f + speed));
        // the eye-stalks: waving, each on its own; they shrink back into the head when it leaps
        float l1 = 1 - leap;
        if (_stalkL != null) { _stalkL.RotationDegrees = new Vector3(-25 + 18 * Mathf.Sin(_idleT * 1.7f), 10 * Mathf.Sin(_idleT * 1.1f), -18 - 10 * Mathf.Sin(_idleT * 0.8f)); _stalkL.Scale = new Vector3(1, Mathf.Max(0.15f, l1), 1); }
        if (_stalkR != null) { _stalkR.RotationDegrees = new Vector3(-25 + 18 * Mathf.Sin(_idleT * 1.5f + 2), 10 * Mathf.Sin(_idleT * 0.9f + 1), 18 + 10 * Mathf.Sin(_idleT * 0.7f + 2)); _stalkR.Scale = new Vector3(1, Mathf.Max(0.15f, l1), 1); }
        // the trail: a glistening grey-green smear every few centimetres, smoking off the floor over half a minute
        if (loose && _leap < 0)
        {
            _trailRun += _moved;
            if (_trailRun > 0.09f && _snail.IsInsideTree())
            {
                _trailRun = 0;
                _slime ??= new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.36f, 0.24f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, Metallic = 0.2f };
                var m = AnnexMesh.Ball(Root, Vector3.Zero, 0.06f, _slime, new Vector3(0.75f, 0.03f, 1.2f));
                m.TopLevel = true;
                m.GlobalPosition = _snail.GlobalPosition + Vector3.Up * 0.004f;
                m.GlobalRotation = _snail.GlobalRotation;
                m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                _trail.Add((m, 0));
                if (_trail.Count > 90) { if (GodotObject.IsInstanceValid(_trail[0].m)) _trail[0].m.QueueFree(); _trail.RemoveAt(0); }
            }
        }
        for (int i = _trail.Count - 1; i >= 0; i--)
        {
            var (m, age) = _trail[i];
            age += dt;
            if (!GodotObject.IsInstanceValid(m) || age > 30) { if (GodotObject.IsInstanceValid(m)) m.QueueFree(); _trail.RemoveAt(i); continue; }
            m.Transparency = Mathf.Clamp((age - 20) / 10f, 0, 1);
            _trail[i] = (m, age);
        }
    }

    // ---------------------------------------------------------------- dressing (user 2026-12-16: "model the chamber more")

    /// <summary>The chamber dressed as a desiccation cell: ducted dehumidifiers with louvres, panels and condensate tanks;
    /// a steel rack of silica sacks; hazard striping round the plinth with acid-etched scars on the floor and the
    /// plinth's edge; dial hygrometers and a thermometer; a camera in the corner; tongs on wall hooks; a sample cart;
    /// rubber seals round the airlock door; floor cable trays to the units.</summary>
    void DressChamber(float hw)
    {
        var steel = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.35f, 0.7f);
        var dark = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.22f), 0.6f, 0.4f);
        var unit = AnnexMesh.Solid(new Color(0.78f, 0.79f, 0.76f), 0.6f, 0.2f);
        var duct = AnnexMesh.Solid(new Color(0.7f, 0.72f, 0.74f), 0.4f, 0.6f);
        var yellow = AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.7f);
        var black = AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.8f);
        var etched = AnnexMesh.Solid(new Color(0.28f, 0.3f, 0.24f), 1f);
        var white = AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.6f);
        var rubber = AnnexMesh.Solid(new Color(0.07f, 0.07f, 0.08f), 0.9f);
        var n = new Node3D { Name = "Dress075" };
        Root.AddChild(n);
        // the dehumidifiers: louvre slats over the grille, a control panel with two dials and a lamp, a condensate tank
        // at the side, a square duct up into the ceiling
        foreach (int sd in new[] { -1, 1 })
        {
            float x = sd * (hw - 0.55f), face = x - sd * 0.352f;
            for (int i = 0; i < 6; i++) AnnexMesh.Box(n, new Vector3(face - sd * 0.012f, 0.5f + i * 0.09f, 6.6f), new Vector3(0.02f, 0.012f, 0.58f), steel, new Vector3(0, 0, sd * 30));
            AnnexMesh.Box(n, new Vector3(face - sd * 0.005f, 1.08f, 6.6f), new Vector3(0.012f, 0.16f, 0.5f), dark);
            foreach (float dz in new[] { -0.14f, 0.02f }) AnnexMesh.Cyl(n, new Vector3(face - sd * 0.014f, 1.08f, 6.6f + dz), 0.04f, 0.008f, white, new Vector3(0, 0, 90), 16);
            AnnexMesh.Cyl(n, new Vector3(face - sd * 0.014f, 1.08f, 6.6f + 0.16f), 0.015f, 0.01f, AnnexMesh.Solid(new Color(0.8f, 0.1f, 0.08f), 0.4f, 0f, 0.6f), new Vector3(0, 0, 90), 12);
            Kit.Box(new Vector3(x, 0.25f, 6.6f + 0.62f), new Vector3(0.5f, 0.5f, 0.3f), AnnexMesh.Solid(new Color(0.85f, 0.87f, 0.9f), 0.3f), 1f, true);   // condensate tank
            AnnexMesh.Box(n, new Vector3(x, 0.52f, 6.6f + 0.62f), new Vector3(0.12f, 0.04f, 0.12f), dark);
            Kit.Box(new Vector3(x + sd * 0.12f, 1.2f + (H - 1.2f) / 2, 6.6f), new Vector3(0.3f, H - 1.2f, 0.3f), duct, 1f, false);
            AnnexMesh.Box(n, new Vector3(x + sd * 0.12f, H - 0.04f, 6.6f), new Vector3(0.38f, 0.04f, 0.38f), steel);   // ceiling flange
            for (int i = 0; i < 3; i++) AnnexMesh.Box(n, new Vector3(x + sd * 0.12f, 1.6f + i * 0.6f, 6.6f), new Vector3(0.32f, 0.03f, 0.32f), steel);   // duct seams
            // a cable tray along the floor from the unit to the wall
            AnnexMesh.Box(n, new Vector3(x + sd * 0.4f, 0.02f, 5.4f), new Vector3(0.1f, 0.04f, 2.0f), steel);
        }
        // the plinth: steel edging, acid-etched scars where it has got loose before, a warning plaque
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            AnnexMesh.Box(n, PlinthAt + new Vector3(sx * 0.455f, 0.45f, sz * 0.455f), new Vector3(0.025f, 0.9f, 0.025f), steel);
        AnnexMesh.Box(n, PlinthAt + new Vector3(0, 0.905f, 0), new Vector3(0.94f, 0.012f, 0.94f), steel);
        AnnexMesh.Box(n, PlinthAt + new Vector3(0.2f, 0.62f, -0.452f), new Vector3(0.18f, 0.22f, 0.004f), etched);   // a corroded run down its face
        WallMount(Kit.Plate("SCP-075\nNO WATER - NO MOISTURE\nWITHIN THIS CHAMBER", PlinthAt + new Vector3(-0.15f, 0.55f, -0.456f), 180, 0.42f, AnnexPlates.Style.Danger), "075 plinth");
        // hazard striping, a 2.4 m square round the plinth (yellow with black bars, a hair off the floor)
        float hs = 1.2f;
        foreach (var (c, sz) in new[] { (new Vector3(0, 0, -hs), new Vector3(2 * hs + 0.1f, 0, 0.1f)), (new Vector3(0, 0, hs), new Vector3(2 * hs + 0.1f, 0, 0.1f)), (new Vector3(-hs, 0, 0), new Vector3(0.1f, 0, 2 * hs - 0.1f)), (new Vector3(hs, 0, 0), new Vector3(0.1f, 0, 2 * hs - 0.1f)) })
        {
            AnnexMesh.Box(n, PlinthAt + c + new Vector3(0, 0.003f, 0), sz with { Y = 0.004f }, yellow);
            bool alongX = sz.X > sz.Z;
            float len = alongX ? sz.X : sz.Z;
            for (float u = -len / 2 + 0.1f; u < len / 2 - 0.05f; u += 0.2f)
                AnnexMesh.Box(n, PlinthAt + c + (alongX ? new Vector3(u, 0.0055f, 0) : new Vector3(0, 0.0055f, u)), new Vector3(0.05f, 0.001f, 0.1f), black, new Vector3(0, alongX ? 45 : -45, 0));
        }
        // acid scars on the floor: old etched patches, a few with pitted edges
        var srng = new System.Random(750);
        foreach (var at in new[] { new Vector3(-1.6f, 0, 8.0f), new Vector3(1.8f, 0, 10.4f), new Vector3(0.6f, 0, 11.8f), new Vector3(-0.9f, 0, 6.0f) })
        {
            AnnexMesh.Ball(n, at + new Vector3(0, 0.002f, 0), 0.3f, etched, new Vector3(1f + (float)srng.NextDouble(), 0.01f, 0.7f + (float)srng.NextDouble() * 0.6f));
            for (int k = 0; k < 4; k++) AnnexMesh.Ball(n, at + new Vector3((float)srng.NextDouble() * 0.6f - 0.3f, 0.003f, (float)srng.NextDouble() * 0.6f - 0.3f), 0.05f, dark, new Vector3(1, 0.02f, 1));
        }
        // the sack rack: a steel shelving unit of white silica sacks along the right wall
        var rackAt = new Vector3(hw - 0.35f, 0, 11.6f);
        foreach (int sz in new[] { -1, 1 }) foreach (float dx in new[] { -0.25f, 0.25f })
            Kit.Box(rackAt + new Vector3(dx, 1.0f, sz * 0.95f), new Vector3(0.04f, 2.0f, 0.04f), steel, 1f, false);
        for (int i = 0; i < 4; i++)
        {
            float y = 0.1f + i * 0.6f;
            Kit.Box(rackAt + new Vector3(0, y, 0), new Vector3(0.54f, 0.03f, 1.94f), steel, 1f, false);
            if (i == 3) continue;
            for (int k = 0; k < 4; k++)
                AnnexMesh.Ball(n, rackAt + new Vector3(0, y + 0.13f, -0.7f + k * 0.47f), 0.22f, white, new Vector3(1.05f, 0.55f, 0.95f));
        }
        Kit.Collider(rackAt + new Vector3(0, 1.0f, 0), new Vector3(0.56f, 2.0f, 1.96f));
        WallMount(Kit.Plate("SILICA GEL\n25 KG SACKS", new Vector3(hw - 0.004f, 2.25f, 11.6f), -90, 0.4f, AnnexPlates.Style.White), "075 rack");
        // dial hygrometers and a thermometer on the side walls
        foreach (var (at, yaw) in new[] { (new Vector3(-hw + 0.02f, 1.6f, 8.0f), 90f), (new Vector3(hw - 0.02f, 1.6f, 9.2f), -90f), (new Vector3(-hw + 0.02f, 1.6f, 10.4f), 90f) })
        {
            var g = new Node3D { Position = at, RotationDegrees = new Vector3(0, yaw, 0) };
            n.AddChild(g);
            AnnexMesh.Cyl(g, new Vector3(0, 0, 0.012f), 0.09f, 0.024f, steel, new Vector3(90, 0, 0), 24);
            AnnexMesh.Cyl(g, new Vector3(0, 0, 0.025f), 0.078f, 0.004f, white, new Vector3(90, 0, 0), 24);
            AnnexMesh.Box(g, new Vector3(-0.025f, -0.02f, 0.029f), new Vector3(0.06f, 0.006f, 0.002f), black, new Vector3(0, 0, 40));   // needle near the bottom of the scale
        }
        var therm = new Node3D { Position = new Vector3(hw - 0.02f, 1.5f, 7.6f), RotationDegrees = new Vector3(0, -90, 0) };
        n.AddChild(therm);
        AnnexMesh.Box(therm, new Vector3(0, 0, 0.01f), new Vector3(0.06f, 0.36f, 0.02f), white);
        AnnexMesh.Cyl(therm, new Vector3(0, -0.02f, 0.022f), 0.005f, 0.26f, AnnexMesh.Solid(new Color(0.8f, 0.1f, 0.1f), 0.3f), null, 8);
        // a security camera high in the far corner, watching the plinth
        var cam = new Node3D { Position = new Vector3(-hw + 0.25f, H - 0.3f, Depth - 0.25f), RotationDegrees = new Vector3(-25, 140, 0) };
        n.AddChild(cam);
        AnnexMesh.Box(cam, new Vector3(0, 0.12f, 0.12f), new Vector3(0.05f, 0.25f, 0.05f), dark);
        AnnexMesh.Box(cam, new Vector3(0, 0, 0), new Vector3(0.12f, 0.11f, 0.26f), white);
        AnnexMesh.Cyl(cam, new Vector3(0, 0, -0.135f), 0.035f, 0.02f, black, new Vector3(90, 0, 0), 14);
        // long-handled tongs on wall hooks by the airlock, a cart of sealed sample jars
        var hooks = new Node3D { Position = new Vector3(-hw + 0.02f, 1.7f, 4.6f) };
        n.AddChild(hooks);
        foreach (float dz in new[] { -0.2f, 0.2f })
        {
            AnnexMesh.Cyl(hooks, new Vector3(0.04f, 0, dz), 0.008f, 0.08f, steel, new Vector3(0, 0, 90), 8);
            AnnexMesh.Box(hooks, new Vector3(0.06f, -0.55f, dz), new Vector3(0.015f, 1.1f, 0.015f), steel);
            AnnexMesh.Box(hooks, new Vector3(0.06f, -1.12f, dz + 0.02f), new Vector3(0.012f, 0.08f, 0.04f), steel, new Vector3(20, 0, 0));
            AnnexMesh.Box(hooks, new Vector3(0.06f, 0.02f, dz), new Vector3(0.03f, 0.14f, 0.03f), rubber);
        }
        var cart = new Vector3(2.6f, 0, 4.4f);
        Kit.Box(cart + new Vector3(0, 0.8f, 0), new Vector3(0.8f, 0.03f, 0.5f), steel, 1f, true);
        Kit.Box(cart + new Vector3(0, 0.3f, 0), new Vector3(0.8f, 0.03f, 0.5f), steel, 1f, false);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(cart + new Vector3(sx * 0.38f, 0.42f, sz * 0.23f), new Vector3(0.025f, 0.84f, 0.025f), steel, 1f, false);
        var jar = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.92f, 0.95f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f };
        for (int i = 0; i < 5; i++)
        {
            var jAt = cart + new Vector3(-0.28f + i * 0.14f, 0.87f, -0.08f + (i % 2) * 0.14f);
            AnnexMesh.Cyl(n, jAt, 0.04f, 0.11f, jar, null, 14);
            AnnexMesh.Cyl(n, jAt + new Vector3(0, 0.065f, 0), 0.043f, 0.02f, i == 2 ? AnnexMesh.Solid(new Color(0.8f, 0.1f, 0.08f), 0.5f) : dark, null, 14);
            if (i % 2 == 0) AnnexMesh.Cyl(n, jAt + new Vector3(0, -0.035f, 0), 0.034f, 0.035f, AnnexMesh.Solid(new Color(0.3f, 0.36f, 0.24f), 0.1f), null, 12);   // secretion samples
        }
        Kit.Box(cart + new Vector3(0, 0.33f, 0), new Vector3(0.5f, 0.04f, 0.36f), AnnexMesh.Solid(new Color(0.35f, 0.38f, 0.42f), 0.5f), 1f, false);   // spare desiccant tray
        // rubber seals round the airlock door, chamber side
        float dx0 = -1.0f;
        foreach (int sx in new[] { -1, 1 }) Kit.Box(new Vector3(dx0 + sx * (Annex.DoorHoleW / 2 + 0.03f), Annex.DoorHoleH / 2, LockZ + WallT / 2 + 0.012f), new Vector3(0.05f, Annex.DoorHoleH, 0.02f), rubber, 1f, false);
        Kit.Box(new Vector3(dx0, Annex.DoorHoleH + 0.03f, LockZ + WallT / 2 + 0.012f), new Vector3(Annex.DoorHoleW + 0.11f, 0.05f, 0.02f), rubber, 1f, false);
    }

    static bool Args(string a) => System.Array.IndexOf(CmdArgs.All, a) >= 0;

    void SetPower(bool on, bool byHand)
    {
        _power = on;
        AnnexEquip.SetBreaker(_breaker, on, !byHand);
        if (byHand) { Sound("SFX\\General\\LightSwitch.ogg", BreakerAt, 4); if (on) Say("The dehumidifiers spin up with a rising whine.", 3); }
        if (on && _hum == null && !Annex.PhotoMode) _hum = Loop("SFX\\General\\GeneratorOn.ogg", new Vector3(0, 1, 6.6f), 8, -14);
        if (_hum != null) _hum.StreamPaused = !on;
    }

    // ---------------------------------------------------------------- the humidity

    void TickHumidity(float ft)
    {
        if (_power) _humidity = Mathf.MoveToward(_humidity, DryAt, ft * Creep * 3);
        else _humidity += ft * Creep;
        TickDamp(ft);
        _gauge.Text = $"REL. HUMIDITY\n{_humidity:0.00} %";
        _gauge.Modulate = _humidity >= 0.8f ? new Color(1f, 0.35f, 0.3f) : _humidity >= 0.6f ? new Color(1f, 0.8f, 0.3f) : new Color(0.5f, 1f, 0.6f);
        if (_st == St.Boxed && _humidity >= WakeAt) Wake();
    }

    void Wake()
    {
        _st = St.Awake;
        _g = W(BoxAt + new Vector3(0, 0.012f, 0));
        _snail.TopLevel = true;
        _snail.GlobalPosition = _g;
        _dryHits = 0;
        SayNear(_g, "Inside the box the snail stirs. A bead of fluid runs down the glass - and the glass sags like warm wax.", 6, 12);
        Sound("SFX\\General\\Hiss.ogg", BoxAt, 8);
        if (Log) GD.Print("[075] awake");
    }

    // ---------------------------------------------------------------- awake

    void TickAwake(float ft)
    {
        if (_ev) return;   // (its event room has it: EventRooms/Hooks.cs)
        float dt = ft / 70f;
        _cool -= ft;
        // the doors it's eating through
        if (_eating != null)
        {
            if (!GodotObject.IsInstanceValid(_eating)) { _eating = null; return; }
            _doorT += ft;
            if ((int)_doorT % 35 == 0) Sound("SFX\\General\\Hiss.ogg", L(_eating.GlobalPosition), 8, 0.6f);
            if (_doorT < 70 * 3) return;
            _eating.Open = true; _eating.Locked = true;
            _eaten.Add(_eating);
            _eating.SetLeafMaterial(AnnexMesh.Solid(new Color(0.32f, 0.33f, 0.2f), 0.9f, 0.3f));
            SayNear(_eating.GlobalPosition, "The door's lock and frame have sloughed away into a steaming grey-green slurry.", 5);
            _eating = null;
            return;
        }
        foreach (var d in _eaten) if (GodotObject.IsInstanceValid(d) && !d.Open) d.Open = true;
        if (_leap >= 0) { TickLeap(ft); return; }
        var prey = AnnexWorld.Nearest(A, _g, 30);
        // SCP-054's water, unless someone's close
        var trail = Trail(ft, prey is { } cl && cl.At.DistanceTo(_g) < 10);
        if (trail != null) prey = null;
        Vector3 goal = trail ?? prey?.At ?? _g;
        // shut doors in its way: it corrodes through
        if ((_scan -= ft) <= 0)
        {
            _scan = 10;
            foreach (var d in Facility.Doors)
            {
                if (d.Open || !GodotObject.IsInstanceValid(d)) continue;
                var dp = d.GlobalPosition - _g; if (Mathf.Abs(dp.Y) > 2) continue; dp.Y = 0;
                if (dp.Length() < 0.9f && goal.DistanceTo(_g) > dp.Length()) { _eating = d; _doorT = 0; return; }
            }
        }
        _walk.Door = d => true;   // it goes through anything (slowly, above)
        var next = _walk.Advance(A, _g, Via(_g, prey is { } pf ? goal with { Y = AnnexWorld.FeetY(pf) } : goal, (LockZ, -1.0f)), 2.0f * dt, ft);   // (round its own airlock wall, not into it)
        if (next.Y - _g.Y > 0.4f) next.Y = _g.Y;   // the floor probe found someone's shoulders, not a step
        var mv = next - _g; mv.Y = 0;
        if (mv.LengthSquared() > 1e-6f) _snail.GlobalRotation = new Vector3(0, Mathf.Atan2(-mv.X, -mv.Z), 0);
        _moved = mv.Length();
        _g = next;
        _snail.GlobalPosition = _g;
        if (prey is { } p && _cool <= 0)
        {
            float d = new Vector2(p.At.X - _g.X, p.At.Z - _g.Z).Length();
            if (d < 3.2f && d > 0.4f && Mathf.Abs(p.At.Y - _g.Y) < 2.5f)
            {
                _leap = 0; _leapFrom = _g; _leapTo = p.At with { Y = AnnexWorld.FeetY(p) };
                Sound("SFX\\General\\Hiss.ogg", L(_g), 6, 0.5f);
            }
        }
    }

    void TickLeap(float ft)
    {
        _leap += ft / 35f;
        float t = Mathf.Clamp(_leap, 0, 1);
        var at = _leapFrom.Lerp(_leapTo, t) + Vector3.Up * (Mathf.Sin(t * Mathf.Pi) * 0.9f);
        _snail.GlobalPosition = at;
        if (_leap < 1) return;
        _leap = -1;
        _g = _leapTo;
        _cool = 70 * 2.5f;
        // who's there
        if (Player.KillTimer >= 0 && Player.GlobalPosition.DistanceTo(_g) < 1.3f) HitPlayer();
        else foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(_g) < 1.2f)
            {
                h.Hurt(55);
                SayNear(h.GlobalPosition, $"{h.DisplayName} screams - the thing has hit them square on, and their clothes are smoking.", 4);
                break;
            }
    }

    void HitPlayer()
    {
        _drench = 70 * 9;
        Sound("SFX\\General\\Hiss.ogg", PlayerLocal, 6);
        Player.CameraShake = 3;
        // one thing you carry dissolves
        var held = Inv.Slots.Where(s => s != null && s.Data.TempName != "hazmatsuit").ToList();
        string lost = "";
        if (held.Count > 0)
        {
            var it = held[Rng.Next(held.Count)]!;
            lost = $" The {it.Data.Name} at your belt fizzes and runs away to nothing.";
            Inv.RemoveItem(it);
        }
        Say((Player.WearingHazmat > 0 ? "It lands on you. The suit's rubber blisters and smokes - it's eating through, slower than skin." : "It lands on you and bursts across your chest. Everything it touches burns.") + lost, 6);
    }

    void TickDrench(float ft)
    {
        if (_drench <= 0 || Player.KillTimer < 0) return;
        _drench -= ft;
        float rate = Player.WearingHazmat > 0 ? 0.35f : 1f;
        Player.Injuries += 0.0028f * ft * rate;
        Player.Bloodloss += 0.02f * ft * rate;
        A.Ui.Vignette(new Color(0.35f, 0.45f, 0.1f), 0.5f);
        if (Player.Injuries >= 5f)
            Player.KillAs(DeathKind.Burn, null, "Subject D-9341: remains recovered in Heavy Containment, partially dissolved. The residue tested positive for the secretion of SCP-075. A cracked pair of the subject's glasses lay next to a dry, coiled snail shell.");
    }

    // ---------------------------------------------------------------- the player's tools

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "desiccant075": return ThrowPack(item);
            case "cup075": return UseCup(item);
            case "scp075":
                if (InsideLocal(PlayerLocal) && DistTo2D(PlinthAt) < 1.8f)
                {
                    Inv.RemoveItem(item);
                    _st = St.Boxed; _humidity = Mathf.Min(_humidity, 0.5f);
                    _snail.TopLevel = false; _snail.Position = BoxAt + new Vector3(0, 0.012f, 0); _snail.Visible = true;
                    Say("You tip the dry little snail back into its box and close the lid.", 4);
                    return true;
                }
                Say("SCP-075, dried out and still. Keep it dry.", 3); Inv.SelectedItem = null;
                return true;
        }
        return false;
    }

    bool ThrowPack(ItemNode pack)
    {
        Inv.SelectedItem = null;
        if (DryTheStep()) { Inv.RemoveItem(pack); Say("You shake the beads out over the water. It draws in from the edges, and the floor is dry.", 4); return true; }
        if (_st != St.Awake) { Say("A sachet of silica gel. DO NOT EAT.", 3); return true; }
        var eye = Player.Camera.GlobalPosition;
        var to = _snail.GlobalPosition + Vector3.Up * 0.05f - eye;
        if (to.Length() > 7 || to.Normalized().Dot(-Player.Camera.GlobalBasis.Z) < 0.9f) { Say("You'd need to throw it right at the snail.", 3); return true; }
        Inv.RemoveItem(pack);
        _dryHits++;
        _cool = Mathf.Max(_cool, 70 * 1.5f);
        if (_dryHits >= DryHits)
        {
            _st = St.Dormant;
            _snail.Visible = false;
            var b = ToBlitz(_g);
            _dormantItem = Facility.SpawnItem("SCP-075", "scp075", b.X, b.Y + 0.1f, b.Z);
            Say("The pack bursts over it. The snail shrinks back into its shell, the foot gone grey and crusted. It doesn't move. Dry, it's harmless.", 6);
            if (Log) GD.Print("[075] dried out");
        }
        else Say("The pack bursts over it in a puff of beads. The snail recoils, its foot puckering - but it's still moving.", 4);
        return true;
    }

    bool UseCup(ItemNode cup)
    {
        Inv.SelectedItem = null;
        // a door: on the lock
        var door = Facility.Doors.Where(d => GodotObject.IsInstanceValid(d) && !d.Open && d.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.8f).OrderBy(d => d.GlobalPosition.DistanceTo(Player.GlobalPosition)).FirstOrDefault();
        if (door != null)
        {
            Inv.RemoveItem(cup);
            door.Locked = false; door.Open = true; door.Locked = true;
            door.SetLeafMaterial(AnnexMesh.Solid(new Color(0.32f, 0.33f, 0.2f), 0.9f, 0.3f));
            _eaten.Add(door);
            SayNear(door.GlobalPosition, "You pour it over the lock. It hisses and spits; the reader, the bolt and half the frame slump into grey-green slurry. The door grinds open and won't shut again.", 6);
            return true;
        }
        // an SCP in front of you: thrown at it
        var eye = Player.Camera.GlobalPosition; var fwd = -Player.Camera.GlobalBasis.Z;
        foreach (var t in NpcHuman.AnnexThreats)
        {
            if (!t.IsActive || t.Target == null) continue;
            var to = t.Node.GlobalPosition + Vector3.Up * 0.4f - eye;
            if (to.Length() > 6 || to.Normalized().Dot(fwd) < 0.85f) continue;
            Inv.RemoveItem(cup);
            t.Target.Shot(250);
            Say("You fling the cup. It splits on impact and the secretion goes everywhere - it screams, or something like screaming, as it eats in.", 5);
            return true;
        }
        Say("A cup of something grey-green. The paper isn't affected; whatever touches it after will be. Pour it on a lock, or throw it at something.", 5);
        return true;
    }

    public override System.Collections.Generic.IEnumerable<Vector3>? CoastBodies => GodotObject.IsInstanceValid(_snail) ? new[] { _snail.GlobalPosition } : System.Array.Empty<Vector3>();   // think-rate LOD: checked to run on elapsed time

    public override void PlayerTick(float ft) { if (!Annex.PhotoMode) TickDrench(ft); }   // each player's own burns

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickHumidity(ft);
        _moved = 0;
        if (_st == St.Awake) TickAwake(ft);
        AnimateSnail(ft);
        if (_st == St.Dormant && _dormantItem != null && GodotObject.IsInstanceValid(_dormantItem) && _dormantItem.Data.Picked) _st = St.Carried;
    }

    public override string[] Afflictions => new[] { "_drench" };   // kept by a save

    /// <summary>Chaos difficulty (and SCP-090 / --stress): out now.</summary>
    public override bool CanBreach => _st == St.Boxed;
    public override bool ForceBreach() { if (!CanBreach) return false; _humidity = WakeAt; return true; }
    public override string Describe() => $"{_st} hum {_humidity:0.00}% power {_power} at {(_st == St.Awake ? L(_g).ToString("0.0") : "-")} dry {_dryHits}/{DryHits} drench {_drench / 70:0.0} eating {(_eating != null)} eaten {_eaten.Count}";

    public override void Test(string arg)
    {
        if (TestTrail(arg)) return;
        switch (arg)
        {
            case "wake": _humidity = WakeAt; Player.Teleport(W(new Vector3(-1.0f, 1.4f, 6.0f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "soon": _humidity = WakeAt - 0.01f; break;
            case "dry":
                _humidity = WakeAt;
                Player.Teleport(W(new Vector3(-1.0f, 1.4f, 6.0f)), Mathf.DegToRad(RootYawDeg + 180));
                for (int i = 0; i < DryHits; i++) { var p = Item("Desiccant Pack", "desiccant075", PlayerLocal + Vector3.Up); if (p != null) Inv.PickItem(p); }
                break;
            case "cup": { var c = Item("Cup of SCP-075 Secretion", "cup075", PlayerLocal + Vector3.Up); if (c != null) Inv.PickItem(c); Player.Teleport(W(new Vector3(-1.0f, 1.4f, LockZ - 1.0f)), Mathf.DegToRad(RootYawDeg + 180)); break; }
            case "walk": _humidity = WakeAt; Player.Teleport(W(new Vector3(3.5f, 0, 5.0f)), Mathf.DegToRad(RootYawDeg + 160)); Player.SetPitch(-0.3f); break;
            case "room": Player.Teleport(W(new Vector3(3.6f, 0, 4.4f)), Mathf.DegToRad(RootYawDeg + 150)); break;
            case "view": Player.Teleport(W(new Vector3(1.0f, 1.4f, 6.4f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        GD.Print($"[075] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-075

Object Class: Euclid

Special Containment Procedures: SCP-075 is kept in a resistant box on a plinth in a chamber held at below 0.5% relative humidity. The chamber's dehumidifiers are to run at all times; a desiccant reserve is kept in the airlock. Personnel entering the chamber must wear MOPP-4 protective equipment. In the event of a power loss, all personnel are to evacuate the wing: SCP-075 becomes active at approximately 1% relative humidity, or on contact with water.

Description: SCP-075 is a snail of an unknown species, approximately 20 cm in length. When dry, SCP-075 is dormant and harmless. When active, SCP-075 secretes a highly corrosive fluid capable of dissolving organic material, plastics and most metals in seconds; it is aggressive, fast, and capable of leaping several metres at a target.

Dormancy can be restored by drying: desiccant applied in sufficient quantity returns SCP-075 to its inactive state within moments.

Note: SCP-294 can produce a sample of the secretion on request. The paper cup is unaffected. Do not ask why we know this.";
}
