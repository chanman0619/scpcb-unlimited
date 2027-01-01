using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-054 "Water Nymph" (Unknown Author, rewritten by SimpleCadence). An LCZ fountain room behind a drying airlock (heat
/// lamps, the ten-minute drying bench, the NBC suit locker, the climate panel, the liquid-nitrogen flush controls).
/// In time the climate control fails: the room warms, the fountain runs low and she leaves - through the drains, into
/// the leaks and puddles of the corridors around. She travels from water to water unseen and rises out of a puddle to
/// grab and drown whoever stands in it (she mistrusts men: D-9341 most of all); dry floor is safe. Away from the
/// fountain she must keep moving water to water, and now and then goes home.
/// Counters: silica desiccant packs drive her back from a puddle; the LN2 flush, fired from the airlock with her in the
/// fountain, freezes her solid; or restore the climate panel and refill the fountain from the spring-water tank, and
/// when she next comes home she stays.
/// </summary>
public sealed partial class Scp054 : AnnexModule
{
    public override string Number => "054";
    public override Node3D? Prowler => _nymph;
    public override string Title => "Water Nymph";
    public override string ObjectClass => "Safe";
    public override float Width => 10f;
    public override float Depth => 13f;
    public override int EntranceKey => 2;   // the article names no clearance: Safe class default, Level 2

    const float H = 3.2f, LockZ = 3.4f;
    static readonly Vector3 FountainAt = new(0, 0, 8.2f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum State { Home, Travelling, Waiting, Grabbing, Frozen, Settled, Climbing, Walking, Drowning, Red }
    State _state = State.Home;
    Node3D _nymph = null!, _nymphBody = null!, _water = null!;
    DoorNode _inner = null!;
    Label3D _climate = null!;
    float _breachT = 70 * Rnd(360, 720), _t, _rise, _grabT, _heat;
    bool _breached, _climateOk = true, _refilled = true;
    float _level = 1;
    Node3D _spill = null!, _ice = null!;
    bool _iced;   // the LN2 flush is spent: the fountain is frozen solid, for good
    MeshInstance3D _gauge = null!;
    readonly List<(Vector3 at, Node3D node)> _pools = new();
    bool _fountainWet;
    int _pool = -1, _hops;
    StandardMaterial3D _iceMat = null!;
    // on foot (user 2026-12-14: "allow SCP-054 to path if her chamber is open")
    Node3D _legs = null!, _column = null!, _legL = null!, _legR = null!, _shinL = null!, _shinR = null!, _armL = null!, _armR = null!, _foreL = null!, _foreR = null!;
    Vector3 _homeRot;
    readonly AnnexWorld.Walker _walker = new() { Lifts = true };
    Vector3 _pos, _climbFrom, _climbTo, _grabAt, _wander;
    bool _climbOut, _grabWalking, _hasWander;
    float _openT, _wet, _phase, _climbT, _stepT, _reach;
    NpcHuman? _victim;
    const float Wet = 70 * 90;   // how long she lasts out of water on foot (less when the room's warm)
    static readonly Vector3 RimOut = new(0, 0, 6.3f);   // where she steps down off the fountain's rim, toward the door

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(2.4f, 0, LockZ + 1.2f), FountainAt + new Vector3(0, 1.2f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, LockZ), new Vector3(hw, 0, LockZ), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 2.4f, 1.6f, 1.0f, 1.9f, true));
        _inner = Door(new Vector3(0, 0, LockZ), 0, 2);
        BuildAirlock(hw);
        // the fountain room: green-tiled, warm light, the fountain in the middle, the spring-water tank in a corner
        Kit.Light(new Vector3(0, H - 0.15f, 8.2f), new Color(0.85f, 0.95f, 1f), 1.0f, 8);
        Kit.Light(new Vector3(-3, H - 0.15f, 11.5f), new Color(0.85f, 0.95f, 1f), 0.5f, 5);
        var f = Model("fountain054", FountainAt, 0);
        Kit.Cylinder(FountainAt + new Vector3(0, 0.3f, 0), 1.25f, 0.55f, AnnexMesh.Solid(new Color(0, 0, 0, 0), 1f), true).Visible = false;
        _water = (Node3D)f.FindChild("Water", true, false)!;
        _spill = (Node3D)f.FindChild("Spill", true, false)!;
        _ice = (Node3D)f.FindChild("Ice", true, false)!;
        // the spring-water tank: a steel drum on four legs, banded, a domed top with a vent, a sight glass and a gauge
        var tank = new Vector3(hw - 0.9f, 0, Depth - 0.9f);
        var tankM = AnnexMesh.Solid(new Color(0.75f, 0.78f, 0.8f), 0.35f, 0.7f);
        var dark = AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.45f, 0.7f);
        Kit.Cylinder(tank + new Vector3(0, 1.15f, 0), 0.6f, 1.7f, tankM, true);
        AnnexMesh.Ball(Root, tank + new Vector3(0, 2.0f, 0), 0.6f, tankM, new Vector3(1f, 0.25f, 1f));
        Kit.Cylinder(tank + new Vector3(0, 2.2f, 0), 0.06f, 0.12f, dark, false);
        Kit.Cylinder(tank + new Vector3(0, 2.27f, 0), 0.1f, 0.03f, dark, false);
        foreach (float y in new[] { 0.45f, 1.15f, 1.85f }) AnnexMesh.Torus(Root, tank + new Vector3(0, y, 0), 0.605f, 0.018f, dark);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(tank + new Vector3(sx * 0.4f, 0.17f, sz * 0.4f), new Vector3(0.08f, 0.34f, 0.08f), dark, 1f, false);
        Kit.Plate("SPRING WATER\nSOURCE: ████████", tank + new Vector3(0, 1.3f, -0.61f), 180, 0.4f, AnnexPlates.Style.Steel);
        var sg = tank + new Vector3(-0.42f, 0, -0.45f);   // the sight glass on the front quarter
        Kit.Cylinder(sg + new Vector3(0, 1.15f, 0), 0.025f, 1.3f, AnnexKit.GlassMat, false);
        _gauge = Kit.Cylinder(sg + new Vector3(0, 0.5f + 0.6f, 0), 0.017f, 1.2f, AnnexMesh.Solid(new Color(0.2f, 0.45f, 0.6f), 0.2f), false);
        foreach (float y in new[] { 0.48f, 1.82f }) Kit.Box(sg + new Vector3(0.05f, y, 0.05f), new Vector3(0.12f, 0.04f, 0.04f), dark, 1f, false, null, 45);
        var pg = tank + new Vector3(0.3f, 1.55f, -0.56f);   // the pressure gauge
        Kit.Cylinder(pg, 0.07f, 0.04f, dark, false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Cylinder(pg + new Vector3(0, 0, -0.021f), 0.06f, 0.004f, AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.88f), 0.6f), false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Box(pg + new Vector3(0.015f, 0.01f, -0.025f), new Vector3(0.045f, 0.004f, 0.003f), AnnexMesh.Solid(new Color(0.7f, 0.05f, 0.05f), 0.5f), 1f, false, null, 0).RotationDegrees = new Vector3(0, 0, 30);
        // the outlet valve on its stub, the wheel facing out into the room
        AnnexMesh.Tube(Root, new[] { tank + new Vector3(-0.58f, 0.8f, 0), tank + new Vector3(-0.68f, 0.8f, 0) }, _ => 0.045f, dark, 2, 10);
        Model("valve009", tank + new Vector3(-0.74f, 0.8f, 0), 0, false, 0.55f);
        Click(tank + new Vector3(-0.74f, 0.8f, 0), 1.5f, Refill);
        // a mosaic ring round the fountain, ferns in pots in the corners
        Kit.Cylinder(FountainAt + new Vector3(0, 0.007f, 0), 1.75f, 0.006f, AnnexMesh.Solid(new Color(0.2f, 0.45f, 0.42f), 0.6f), false);
        Kit.Cylinder(FountainAt + new Vector3(0, 0.0105f, 0), 1.6f, 0.005f, AnnexMesh.Solid(new Color(0.82f, 0.78f, 0.66f), 0.7f), false);
        var rng = new System.Random(54);
        foreach (var pot in new[] { new Vector3(-hw + 0.5f, 0, Depth - 0.5f), new Vector3(-hw + 0.5f, 0, LockZ + 0.7f), new Vector3(hw - 0.5f, 0, LockZ + 0.7f) })
        {
            Kit.Cylinder(pot + new Vector3(0, 0.22f, 0), 0.22f, 0.44f, AnnexMesh.Solid(new Color(0.62f, 0.32f, 0.2f), 0.85f), true);
            Kit.Cylinder(pot + new Vector3(0, 0.425f, 0), 0.2f, 0.02f, AnnexKit.Mat("forestfloor.jpg"), false);
            for (int k = 0; k < 6; k++) LeafClump(pot + new Vector3((float)rng.NextDouble() * 0.3f - 0.15f, 0.55f + (float)rng.NextDouble() * 0.35f, (float)rng.NextDouble() * 0.3f - 0.15f), 0.45f, rng);
        }
        AnnexMesh.Tube(Root, new[] { tank + new Vector3(-0.6f, 0.3f, 0), tank + new Vector3(-1.5f, 0.06f, -0.4f), FountainAt + new Vector3(1.25f, 0.06f, 0.6f) }, _ => 0.05f, AnnexMesh.Solid(new Color(0.5f, 0.5f, 0.52f), 0.4f, 0.7f), 18, 8);
        // the floor drains she leaves by
        foreach (var dz in new[] { -1, 1 })
            Kit.Box(new Vector3(dz * 2.8f, 0.002f, 8.2f), new Vector3(0.35f, 0.004f, 0.35f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f, 0.6f), 1f, false);
        // her
        _nymph = Model("nymph054", FountainAt + new Vector3(0, 0.45f, 0), 180);
        _nymphBody = (Node3D)_nymph.FindChild("Body", true, false)!;
        _homeRot = _nymph.Rotation;
        Node3D F(string n) => (Node3D)_nymph.FindChild(n, true, false)!;
        _legs = F("Legs"); _column = F("Column"); _legL = F("LegL"); _legR = F("LegR"); _armL = F("ArmL"); _armR = F("ArmR");
        _shinL = (Node3D)_legL.FindChild("Shin", false, false)!; _shinR = (Node3D)_legR.FindChild("Shin", false, false)!;
        _foreL = (Node3D)_armL.FindChild("Fore", false, false)!; _foreR = (Node3D)_armR.FindChild("Fore", false, false)!;
        _iceMat = AnnexMesh.Solid(new Color(0.75f, 0.88f, 0.95f), 0.25f);
        NpcHuman.AddThreat(_nymph, true, null, () => _state is State.Walking or State.Climbing or State.Drowning or State.Red || _state is State.Waiting or State.Grabbing && _rise > 0.3f).Label = "054";
        _rise = 0.7f;
        BuildRed(hw);
    }

    void BuildAirlock(float hw)
    {
        // heat lamps over the drying bench, the drying sign
        Kit.Light(new Vector3(-2.5f, H - 0.2f, 1.8f), new Color(1f, 0.55f, 0.3f), 0.9f, 4);
        Kit.Box(new Vector3(-2.6f, 0.45f, 2.9f), new Vector3(2.0f, 0.05f, 0.45f), AnnexKit.Mat("wood.jpg"), 1f, true);
        Kit.Collider(new Vector3(-2.6f, 0.22f, 2.9f), new Vector3(2.0f, 0.44f, 0.45f));
        for (int k = 0; k < 3; k++)
            Kit.Box(new Vector3(-3.3f + k * 0.7f, H - 0.08f, 1.8f), new Vector3(0.3f, 0.06f, 0.3f), AnnexMesh.Solid(new Color(1f, 0.4f, 0.15f), 0.4f, 0, 2.5f), 1f, false);
        WallMount(Kit.Plate("DRYING ROOM\n10 MINUTES BEFORE EXIT", new Vector3(-2.6f, 1.9f, LockZ - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Black), "054 drying");
        // the NBC suit locker
        Model("locker", new Vector3(-hw + 0.35f, 0, 1.2f), -90, true);
        Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.9f, 0.05f, 1.2f));
        // the climate panel and the LN2 flush under its guard, by the window
        var panel = new Vector3(hw - 0.5f, 0, 2.2f);      // clear of the wall, so its monitor shows
        Model("console", panel, 90, true);
        _scr = ConsoleScreen(panel, 90, "ENCLOSURE 054", () => $"CLIMATE  {(_climateOk ? "OK" : "FAULT")}\nLN2      {(_iced ? "SPENT" : "CHARGED")}\nDOOR     {(_inner?.Open == true ? "OPEN" : "SEALED")}");
        _climate = Kit.Readout(new Vector3(hw - 0.012f, 1.92f, 1.2f), -90, 0.7f, 0.3f, new Color(0.4f, 1f, 0.6f), 56);
        ClickBox(new Vector3(hw - 0.05f, 1.92f, 1.2f), new Vector3(0.05f, 0.2f, 0.4f), 2f, ClimateClick);
        var ln2 = new Vector3(hw - 0.03f, 1.3f, 2.6f);
        Kit.Box(ln2, new Vector3(0.05f, 0.4f, 0.3f), AnnexMesh.Solid(new Color(0.2f, 0.35f, 0.75f), 0.5f, 0.3f), 1f, false);
        Kit.Cylinder(ln2 + new Vector3(-0.04f, 0, 0), 0.06f, 0.04f, AnnexMesh.Solid(new Color(0.9f, 0.1f, 0.1f), 0.4f), false).RotationDegrees = new Vector3(0, 0, 90);
        Kit.Plate("LN2 FLUSH\nEVACUATE ENCLOSURE FIRST", ln2 + new Vector3(-0.03f, 0.35f, 0), -90, 0.35f, AnnexPlates.Style.Black);
        Click(ln2, 1.7f, Flush);
        // the desiccant packs on a shelf
        var shelf = new Vector3(hw - 0.2f, 1.0f, 0.8f);
        for (int k = 0; k < 3; k++) Item("Silica Desiccant Pack", "silica054", new Vector3(hw - 0.5f - k * 0.1f, 0.9f, 2.95f));
        Doc("Document SCP-054", DocText, new Vector3(hw - 0.85f, 0.9f, 2.6f));
        Doc("Audio Journal 054-A (transcript)", Journal, new Vector3(hw - 0.75f, 0.9f, 2.3f));
        UpdatePanel();
    }

    void UpdatePanel()
    {
        bool redIce = _tainted || _fountainRed || _red;
        _climate.Modulate = redIce ? new Color(1f, 0.3f, 0.25f) : new Color(0.4f, 1f, 0.6f);
        if (redIce) { _climate.Text = _tainted ? $"SCP-009 DETECTED\nFOUNTAIN {Mathf.Min(99, _taintT / 70 / TaintSecs * 100):0}%" : $"SCP-009 DETECTED\n{(_red ? "SUBJECT CONVERTED" : "FOUNTAIN 100%")}"; return; }
        _climate.Text = _climateOk ? $"CLIMATE OK\n{16 + _heat * 14:0}C  RH 92%" : $"CLIMATE FAULT\n{16 + _heat * 14:0}C  RH {92 - _heat * 50:0}%";
    }

    // ---------------------------------------------------------------- controls

    Screen _scr = null!;
    void ClimateClick()
    {
        if (_climateOk) { _scr.Did("CLIMATE NORMAL"); Say("The climate panel reads normal: cool and damp, the way she likes it.", 4); return; }
        _climateOk = true; _scr.Did("CLIMATE RESET");
        Sound("SFX\\Interact\\Button.ogg", new Vector3(Width / 2 - 0.1f, 1.75f, 1.2f), 5);
        Say("You reset the climate control. The compressors kick in somewhere behind the wall. The air starts to cool.", 5);
        if (Log) GD.Print("[054] climate restored");
    }

    void Refill()
    {
        if (_refilled && _level > 0.95f) { Say("The spring-water valve is open. The fountain's full.", 3); return; }
        if (_iced) { Say("The valve turns, but nothing comes. The pipe to the fountain is frozen solid.", 3); return; }
        if (_lamps) { Say("The water flashes to steam as it hits the bowl. The heat lamps are still on.", 3); return; }
        if (_fountainRed) { Say("The fountain is a block of red ice. The spring water won't go near it.", 3); return; }
        _refilled = true;
        Sound("SFX\\General\\Hiss.ogg", new Vector3(Width / 2 - 1.5f, 0.8f, Depth - 0.9f), 8);
        Say("You open the spring-water valve. Water gurgles through the pipe into the fountain.", 4);
    }

    void Flush()
    {
        if (_iced) { Say(_state == State.Frozen ? "The flush is spent. She stands frozen in the fountain." : "The flush is spent. The fountain is frozen solid.", 3); return; }
        if (_inner.Open || PlayerLocal.Z > LockZ) { _scr.Did("FLUSH INHIBITED: NOT SEALED", true); Say("FLUSH INHIBITED: ENCLOSURE NOT SEALED. Close the inner door and get out first.", 4); return; }
        if (FlushRed()) return;
        // she's out in the drains: the flush would only freeze an empty fountain (user 2026-12-13: it has to stop her)
        if (_state is State.Travelling or State.Waiting or State.Grabbing or State.Climbing or State.Walking or State.Drowning) { _scr.Did("FLUSH INHIBITED: SUBJECT OUT", true); Say("FLUSH INHIBITED: SUBJECT NOT IN ENCLOSURE. The panel holds the flush until she's back in the fountain.", 5); return; }
        Sound("SFX\\General\\Hiss.ogg", FountainAt + Vector3.Up, 14, 1f);
        AnnexFx.Steam(Root, FountainAt + new Vector3(0, 1, 0), new Vector3(3, 1, 3), 120, 0.35f); _scr.Did("ENCLOSURE FLUSHED");
        FreezeFountain(); PaintIceOver(); _tainted = _fountainRed = _carries = false;
        // she freezes exactly as she is (risen or sunk, and at least half out so you can see her), and never moves again
        _state = State.Frozen;
        _rise = Mathf.Max(_rise, 0.6f);
        _nymphBody.Scale = new Vector3(1, _rise, 1);
        _nymph.Visible = true;
        foreach (var mi in _nymph.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverride = _iceMat;
        Say("Liquid nitrogen floods the enclosure in a white roar. When it clears the fountain is ice, and she is standing in it, frozen solid.", 6);
        if (Log) GD.Print("[054] frozen");
    }

    /// <summary>The fountain after the flush: the pool and the top bowl turn to ice, the spill hangs frozen, icicles and frost on the stone.</summary>
    void FreezeFountain()
    {
        _iced = true;
        var ice = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.94f, 1f, 0.92f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f, MetallicSpecular = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        foreach (var mi in _water.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverride = ice;
        var sheet = (StandardMaterial3D)ice.Duplicate();
        sheet.AlbedoColor = new Color(0.86f, 0.94f, 1f, 0.4f);   // the frozen spill stays clear enough to see her through
        foreach (var mi in _spill.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverride = sheet;
        foreach (var mi in _water.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.Scale = new Vector3(1, 8, 1);   // a slab, not a film
        _spill.Visible = _level > 0.5f;
        _ice.Visible = true;
    }

    // ---------------------------------------------------------------- tick

    public override void Ridden(Node3D body, float moved, float ft) { Pose(moved, 0, ft); }
    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { Show(FountainAt + new Vector3(0, 0.45f, 0), 0.9f); return; }
        if (!_fountainWet) { _fountainWet = true; AnnexWater.Spots.Add((W(FountainAt), 1.2f)); }
        if (!_breached && _state != State.Frozen && (_breachT -= ft) <= 0) Breach();
        _heat = Mathf.MoveToward(_heat, _climateOk ? 0 : 1, ft / 70 / 120);
        TickRedIce(ft);
        if (_refilled) _level = Mathf.MoveToward(_level, 1, ft / 70 / 30);
        else if (!_lamps && _level > 0.25f) _level = Mathf.MoveToward(_level, 0.25f, ft / 70 / 200 * _heat);
        if (!_iced)
        {
            _water.Position = new Vector3(0, 0.2f + 0.25f * _level, 0);
            _spill.Visible = _level > 0.8f;   // the fountain only runs over when it's full
        }
        _gauge.Scale = new Vector3(1, Mathf.Max(0.05f, _refilled ? 0.35f : 0.9f), 1);
        _gauge.Position = new Vector3(_gauge.Position.X, 0.5f + 0.6f * _gauge.Scale.Y, _gauge.Position.Z);
        if (((int)(_t += ft)) % 35 == 0) UpdatePanel();
        // her chamber open: she climbs out of the fountain and goes walking (a few seconds after the door opens)
        if (_state is State.Home or State.Settled && !_iced && _inner.Open) { if ((_openT += ft) > 70 * 4) ClimbOut(); }
        else if (_state is State.Home or State.Settled) _openT = Mathf.Min(_openT + ft, 0);
        switch (_state)
        {
            case State.Climbing: Climb(ft); break;
            case State.Walking: Walk(ft); break;
            case State.Red: RedWalk(ft); break;
            case State.Drowning: DrownNpc(ft); break;
            case State.Home: Home(ft); break;
            case State.Travelling: Travel(ft); break;
            case State.Waiting: Wait(ft); break;
            case State.Grabbing: Grab(ft); break;
            case State.Frozen: break;   // frozen solid: she doesn't move
            case State.Settled: if (!_melted) Show(FountainAt + new Vector3(0, 0.45f, 0), 0.5f + Mathf.Sin(_t * 0.02f) * 0.2f); break;
        }
    }

    void Show(Vector3 local, float rise)
    {
        PoolForm();
        _nymph.Rotation = _homeRot;
        _rise = Mathf.MoveToward(_rise, rise, 0.02f);
        _nymph.Position = local;
        _nymph.Visible = _rise > 0.02f;
        _nymphBody.Scale = new Vector3(1, Mathf.Max(0.02f, _rise), 1);
    }

    void ShowAt(Vector3 world, float rise, float ft)
    {
        if (!_grabWalking) PoolForm();
        _rise = Mathf.MoveToward(_rise, rise, 0.025f * ft);
        _nymph.GlobalPosition = world;
        _nymph.Visible = _rise > 0.02f;
        _nymphBody.Scale = new Vector3(1, Mathf.Max(0.02f, _rise), 1);
    }

    /// <summary>At home she rises from the fountain now and then; once the room's warm and the water low, she goes.</summary>
    void Home(float ft)
    {
        if (_iced) { _pool = PickPool(W(FountainAt)); _state = State.Travelling; _grabT = 70 * Rnd(10, 20); _nymph.Visible = false; return; }   // frozen over while she was out
        float want = (0.4f + Mathf.Sin(_t * 0.01f) * 0.4f) * Mathf.Clamp(_level * 4, 0, 1);
        Show(FountainAt + new Vector3(0, 0.2f + 0.25f * _level, 0), Mathf.Max(0, want));
        if (!_breached) return;
        if (_climateOk && _level > 0.9f && !_inner.Open)
        {
            _state = State.Settled;
            SayNear(W(FountainAt), "She sinks into the cool fountain with something like a sigh, and stays.", 5);
            if (Log) GD.Print("[054] settled");
            return;
        }
        if ((_grabT -= ft) <= 0 && (_heat > 0.3f || _level < 0.6f)) Leave();
    }

    void Breach()
    {
        _breached = true; _climateOk = false; _refilled = false;
        Sound("SFX\\Room\\Blackout.ogg", new Vector3(Width / 2 - 0.3f, 1.75f, 1.2f), 10);
        SayNear(W(new Vector3(0, 1, 2)), "Somewhere a compressor coughs and dies. The climate panel by the fountain room goes amber.", 5, 20);
        // leaks: water standing in the corridors round the module (broken pipes, the drains backing up)
        var home = Root.GlobalPosition;
        const float K = Units.BlitzToMeters;
        var pts = Facility.Waypoints.Select(b => new Vector3(b.X * K, b.Y * K, -b.Z * K))
            .Where(p => p.DistanceTo(home) is > 8 and < 45 && Mathf.Abs(p.Y - home.Y) < 2).OrderBy(_ => Rng.Next()).ToList();
        var kept = new List<Vector3>();
        foreach (var p in pts) { if (kept.All(k => k.DistanceTo(p) > 6)) kept.Add(p); if (kept.Count >= 10) break; }
        int seed = 540;
        foreach (var p in kept) AddPool(new Vector3(p.X, AnnexWorld.Floor(A, p), p.Z), seed++);
        if (Log) GD.Print($"[054] breach: climate failed, {_pools.Count} puddles");
    }

    void AddPool(Vector3 at, int seed)
    {
        var n = new Node3D { Position = at + new Vector3(0, 0.006f, 0), Rotation = new Vector3(0, Rnd(0, Mathf.Tau), 0) };
        A.AddChild(n);
        n.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(Rnd(0.7f, 1.1f), seed, 32, 0.01f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.28f, 0.3f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.02f, MetallicSpecular = 1f } });
        _pools.Add((at, n)); AnnexRoomSync.Spawned.Add(n);
        AnnexWater.Spots.Add((at, 0.8f));
    }

    void Leave()
    {
        if (_pools.Count == 0) { _grabT = 70 * 30; return; }
        _pool = PickPool(Player.GlobalPosition);
        _state = State.Travelling; _t = 0; _rise = 0; _nymph.Visible = false;
        if (Log) GD.Print($"[054] leaves by the drains for pool {_pool}");
    }

    /// <summary>The next puddle: usually one near the player (she hunts), sometimes any.</summary>
    int PickPool(Vector3 near)
    {
        var order = Enumerable.Range(0, _pools.Count).Where(i => i != _pool && !Scp153.Occupied(_pools[i].at)).OrderBy(i => _pools[i].at.DistanceTo(near)).ToList();
        if (order.Count == 0) return _pool;
        if (Rng.Next(6) == 0 && DoorPool() is >= 0 and var dp && dp != _pool) return dp;   // SCP-075's door
        return Rng.Next(3) == 0 ? order[Rng.Next(order.Count)] : order[Mathf.Min(order.Count - 1, Rng.Next(2))];
    }

    void Travel(float ft)
    {
        _nymph.Visible = false;
        if ((_grabT -= ft) > 0) return;
        if (_pool < 0 || _pool >= _pools.Count) { _state = State.Home; _grabT = 70 * Rnd(40, 80); _openT = -70 * 30; return; }   // back in the fountain by the drains
        _state = State.Waiting; _t = 0; _grabT = 70 * Rnd(25, 50);
        _hops++;
        _nymph.GlobalPosition = _pools[_pool].at;
    }

    /// <summary>In a puddle: invisible, a ripple. Someone stands in it - she rises and takes hold. Time's up: on to the next
    /// (and every few hops, home to the fountain).</summary>
    void Wait(float ft)
    {
        if (_pool < 0 || _pool >= _pools.Count) { _state = State.Home; _grabT = 70 * Rnd(40, 80); _openT = -70 * 30; return; }   // the puddle she was in has gone (dried up, mopped): back in the fountain
        var at = _pools[_pool].at;
        var p = Player.GlobalPosition;
        float d = new Vector2(p.X - at.X, p.Z - at.Z).Length();
        bool close = d < 1.1f && Mathf.Abs(p.Y - at.Y) < 1.5f && Player.KillTimer >= 0 && (!_ev || _evRise > 0.049f);   // (in her event room: the rings on the water first)
        if (_ev && !close) _rise = _evRise; ShowAt(at, close ? 1 : _ev ? _evRise : d < 4 ? 0.06f : 0, ft); if (_ev) EvPose(ft, false);
        if (close && _rise > 0.6f) { _state = State.Grabbing; _grabT = 0; _grabAt = at; _grabWalking = false; Say("A woman of water rises out of the puddle and wraps herself round you. You can't breathe.", 4); Sound("SFX\\General\\Hiss.ogg", L(at) + Vector3.Up, 8); return; }
        // the cold slows her (the climate back on): she lingers less far from home
        if (_ev || (_grabT -= ft) > 0) return;
        _rise = 0;
        if (_hops % 4 == 0 || (_climateOk && _level > 0.9f)) { _state = State.Home; _grabT = 70 * Rnd(40, 80); if (Log) GD.Print("[054] goes home"); return; }
        _pool = PickPool(Player.GlobalPosition);
        _state = State.Travelling; _grabT = 70 * Rnd(5, 12);
    }

    void Grab(float ft)
    {
        var at = _grabAt;
        if (_grabWalking) { Pose(0, 1, ft); _nymph.GlobalPosition = at; _rise = 1; _nymphBody.Scale = Vector3.One; }
        else { ShowAt(at, 1, ft); if (_ev) EvPose(ft, true); }
        Player.ForceMove = 0;
        AnnexEffects.SpeedThisTick(0.05f);
        A.Ui.Tint(new Color(0.1f, 0.3f, 0.4f, Mathf.Min(0.6f, _grabT / 70 / 5)));
        _grabT += ft;
        if (_grabT > 70 * 4.5f)
        {
            if (_grabWalking) { _state = State.Walking; _grabT = 0; _wet = Mathf.Min(_wet + 70 * 20, Wet); }
            else { _state = State.Waiting; _grabT = 70 * 20; }
            Player.KillAs(DeathKind.Choke, at, "Drowned standing up, in a puddle two centimetres deep.\n\nCause of death: drowning. SCP-054.");
        }
    }

    // ---- her event room (EventRooms/Ev054.cs): which of its pools she's in, and how far out of it, is the room's say
    bool _ev; float _evRise; readonly List<Vector3> _evAt = new();
    public bool EvOut => _breached && !_red && !_melted && (_state == State.Home || _state == State.Travelling || _state == State.Waiting);
    /// <summary>In the pools: she comes up turning, arms over her head like something surfacing, opens them towards you, and sways there.</summary>
    float _evSpin, _evT;
    void EvPose(float ft, bool hold)
    {
        float dt = ft / 70, r = Mathf.Clamp(_rise, 0, 1.2f); _evT += dt; var to = Player.GlobalPosition - _nymph.GlobalPosition; float face = Mathf.Atan2(-to.X, -to.Z);
        _evSpin = Mathf.LerpAngle(_evSpin, face, Mathf.Min(1, dt * 5)); _nymph.GlobalRotation = new Vector3(0, _evSpin + (1 - Mathf.Min(r, 1)) * 7.5f, 0);
        float fat = 1 + 0.55f * Mathf.Max(0, 0.6f - r) - 0.12f * Mathf.Max(0, r - 1) * 4 + 0.018f * Mathf.Sin(_evT * 5.1f); _nymphBody.Scale = new Vector3(fat, Mathf.Max(0.02f, r), fat);
        float open = Mathf.Clamp((r - 0.55f) / 0.42f, 0, 1); open = open * open * (3 - 2 * open); float up = Mathf.Lerp(2.85f, hold ? 1.35f : 1.15f, open), sway = Mathf.Sin(_evT * 1.7f), wrap = hold ? 0.55f : 0;
        _armL.Rotation = new Vector3(up + 0.12f * sway, 0, -0.14f + wrap); _armR.Rotation = new Vector3(up - 0.1f * sway, 0, 0.14f - wrap); _foreL.Rotation = new Vector3(0.25f + 0.22f * Mathf.Sin(_evT * 2.3f), 0, wrap); _foreR.Rotation = new Vector3(0.25f + 0.22f * Mathf.Sin(_evT * 2.3f + 1.4f), 0, -wrap);
        _nymphBody.Rotation = new Vector3(-0.1f * open - 0.05f * sway, 0, 0.05f * Mathf.Sin(_evT * 1.1f)); _nymphBody.Position = new Vector3(0.03f * sway, 0, 0);
    }
    public Vector3 EvBody => _nymph.GlobalPosition;
    public bool EvHolds => _state == State.Grabbing;
    /// <summary>Water on the floor at these spots; the pools, to be grown and drained.</summary>
    public List<Node3D> EvPools(IEnumerable<Vector3> at)
    {
        _ev = true; _evRise = 0; _rise = 0; _nymph.Visible = false; _evAt.Clear(); var made = new List<Node3D>(); int seed = 700;
        foreach (var q in at) { var p = q with { Y = AnnexWorld.Floor(A, q) }; AddPool(p, seed++); _evAt.Add(p); made.Add(_pools[^1].node); }
        _pool = _pools.Count - made.Count; _state = State.Waiting; _t = 0; return made;
    }
    public void EvMove(int i) { if (_state != State.Waiting) return; _pool = _pools.FindIndex(q => q.at == _evAt[i]); _rise = 0; _evRise = 0; }
    public void EvRise(float r) => _evRise = r;
    /// <summary>The water has gone from under her: whoever she has hold of can breathe.</summary>
    public void EvLetGo() { if (_state != State.Grabbing) return; _state = State.Waiting; _grabT = 70 * 20; _grabWalking = false; }
    /// <summary>Done: with the pools drained there's nothing left there to be, else they stay, more water to come up in.</summary>
    public void EvEnd(bool drained)
    {
        if (!_ev) return; _ev = false; _nymphBody.Rotation = Vector3.Zero; _nymphBody.Scale = Vector3.One; _nymphBody.Position = Vector3.Zero; if (!drained) { if (_state == State.Waiting) _grabT = 70 * Rnd(5, 12); return; }
        foreach (var at in _evAt) { int i = _pools.FindIndex(q => q.at == at); if (i < 0) continue; if (GodotObject.IsInstanceValid(_pools[i].node)) _pools[i].node.QueueFree(); _pools.RemoveAt(i); AnnexWater.Spots.RemoveAll(s => s.at == at); }
        _pool = -1; _state = State.Travelling; _rise = 0; _nymph.Visible = false; _grabT = 70 * Rnd(20, 40);
    }

    // ---------------------------------------------------------------- on foot

    /// <summary>The column form (in water: the fountain, a puddle): legs hidden, arms reaching.</summary>
    void PoolForm()
    {
        if (_column.Visible && !_legs.Visible) return;
        _column.Visible = true; _legs.Visible = false;
        _armL.Rotation = new Vector3(1.25f, 0, -0.12f); _armR.Rotation = new Vector3(1.25f, 0, 0.12f);
        _foreL.Rotation = _foreR.Rotation = new Vector3(0.25f, 0, 0);
        _nymphBody.Position = Vector3.Zero;
    }

    /// <summary>The walking form: her legs, a stride driven by distance moved, arms swinging - or raised to take hold.</summary>
    void Pose(float moved, float reach, float ft)
    {
        _column.Visible = false; _legs.Visible = true;
        _phase += moved * 5.2f;
        float sw = Mathf.Sin(_phase), k = Mathf.Min(1, moved * 40);
        _legL.Rotation = new Vector3(sw * 0.5f * k, 0, 0);
        _legR.Rotation = new Vector3(-sw * 0.5f * k, 0, 0);
        _shinL.Rotation = new Vector3(-Mathf.Max(0, -Mathf.Cos(_phase)) * 0.75f * k, 0, 0);
        _shinR.Rotation = new Vector3(-Mathf.Max(0, Mathf.Cos(_phase)) * 0.75f * k, 0, 0);
        _reach = Mathf.MoveToward(_reach, reach, ft / 70 * 3);
        float swing = -sw * 0.35f * k * (1 - _reach);
        _armL.Rotation = new Vector3(0.08f + swing + _reach * 1.25f, 0, -0.1f - 0.02f * (1 - _reach));
        _armR.Rotation = new Vector3(0.08f - swing + _reach * 1.25f, 0, 0.1f + 0.02f * (1 - _reach));
        _foreL.Rotation = _foreR.Rotation = new Vector3(0.2f + 0.15f * (1 - _reach), 0, 0);
        _nymphBody.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(_phase)) * 0.025f * k, 0);
    }

    void Face(Vector3 dir)
    {
        if (new Vector2(dir.X, dir.Z).LengthSquared() < 1e-5f) return;
        _nymph.GlobalRotation = new Vector3(0, Mathf.Atan2(-dir.X, -dir.Z), 0);
    }

    void ClimbOut()
    {
        _state = State.Climbing; _climbOut = true; _climbT = 0; _openT = 0;
        _climbFrom = _nymph.GlobalPosition; _climbTo = W(RimOut);
        _wet = Wet * (1 - 0.4f * _heat);
        _hasWander = false;
        SayNear(W(FountainAt), "The water in the fountain stands up. She steps over the rim onto the tiles, dripping, and looks at the open door.", 5, 14);
        Sound("SFX\\General\\Hiss.ogg", FountainAt + Vector3.Up, 8, 0.7f);
        if (Log) GD.Print("[054] climbs out: chamber open");
    }

    void ClimbIn()
    {
        _state = State.Climbing; _climbOut = false; _climbT = 0;
        _climbFrom = _pos; _climbTo = W(FountainAt + new Vector3(0, 0.2f + 0.25f * _level, 0));
        if (Log) GD.Print("[054] climbs back into the fountain");
    }

    /// <summary>Over the rim, in or out: a step up and over, rising out of (or sinking into) the water as she goes.</summary>
    void Climb(float ft)
    {
        _climbT = Mathf.Min(1, _climbT + ft / 70 / 1.6f);
        var p = _climbFrom.Lerp(_climbTo, _climbT) + Vector3.Up * Mathf.Sin(_climbT * Mathf.Pi) * 0.45f;
        if (_climbT < 0) p = _climbFrom;
        _nymph.GlobalPosition = p;
        Face(_climbTo - _climbFrom);
        _nymph.Visible = true;
        _rise = Mathf.MoveToward(_rise, 1, ft / 70 * 1.5f);
        _nymphBody.Scale = new Vector3(1, Mathf.Max(0.05f, _rise), 1);
        Pose(0.012f * ft, 0, ft);
        if (_climbT < 1) return;
        if (_climbOut) { _pos = _climbTo; _state = _red ? State.Red : State.Walking; _walker.Path.Clear(); }
        else { _state = State.Home; _grabT = 70 * Rnd(40, 80); _openT = -70 * 25; PoolForm(); _nymph.Rotation = _homeRot; }
    }

    static bool IsMan(AnnexWorld.Prey p) => p.Npc == null ? !Scp113.IsFemale(Players.Nearest(p.At)) : !p.Npc.Skin.StartsWith("f_");   // she mistrusts men (the player is D-9341, unless SCP-113 has changed that)

    /// <summary>Loose on foot: after the nearest man (she leaves women be), else wandering near her room; drying all the
    /// while. Dry enough, she heads for water: a puddle she can sink into, or home. Doors she can't open stop her.</summary>
    void Walk(float ft)
    {
        float dt = ft / 70;
        _wet -= ft * (1 + _heat);
        if (_wet <= 0) { Collapse(true); return; }
        bool thirsty = _wet < 70 * 25;
        var prey = thirsty ? null : AnnexWorld.Nearest(A, _pos, 22, IsMan);
        Vector3 goal; float speed = 1.35f; int pool = -2;
        if (prey is { } pr) { goal = pr.At; speed = 1.9f; }
        else if (thirsty || !_hasWander || _pos.DistanceTo(_wander) < 1.2f && Rng.Next(3) == 0)
        {
            if (thirsty)
            {
                // the nearest water: home (unless frozen) or a puddle
                goal = W(RimOut); pool = -1; float bd = _iced ? float.MaxValue : _pos.DistanceTo(goal);
                for (int i = 0; i < _pools.Count; i++) { float d = _pools[i].at.DistanceTo(_pos); if (d < bd) { bd = d; goal = _pools[i].at; pool = i; } }
                if (_iced && pool < 0) { Collapse(true); return; }
            }
            else { _wander = PickWander(); _hasWander = true; goal = _wander; }
        }
        else goal = _wander;
        if (pool == -2 && thirsty) goal = W(RimOut);
        float step = speed * dt;
        var before = _pos;
        _pos = MoveToward(goal, step, ft);
        float moved = new Vector2(_pos.X - before.X, _pos.Z - before.Z).Length();
        Face(goal - _pos);
        _nymph.GlobalPosition = _pos; _nymph.Visible = true; _rise = 1; _nymphBody.Scale = Vector3.One;
        float dPrey = prey is { } pp ? new Vector2(pp.At.X - _pos.X, pp.At.Z - _pos.Z).Length() : 99;
        Pose(moved, dPrey < 2.8f ? 1 : 0, ft);
        // wet footprints behind her
        if ((_stepT += moved) > 0.7f) { _stepT = 0; Footprint(); }
        // take hold
        if (prey is { } t && dPrey < 0.85f && Recontainment.Held("054", _pos) > 0 && Mathf.Abs(t.At.Y - _pos.Y) < 1.6f)
        {
            if (t.Npc == null)
            {
                _state = State.Grabbing; _grabT = 0; _grabAt = _pos; _grabWalking = true;
                Say("She steps into you, and through you, and the water closes over your face. You can't breathe.", 4);
                Sound("SFX\\General\\Hiss.ogg", L(_pos) + Vector3.Up, 8);
            }
            else { _state = State.Drowning; _victim = t.Npc; _grabT = 0; SayNear(_pos, $"She wraps herself round {t.Npc.Described}. They thrash, and go still.", 4, 12); }
            return;
        }
        // reached water
        if (thirsty)
        {
            if (pool == -1 && L(_pos).DistanceTo(RimOut) < 0.8f) { ClimbIn(); return; }
            if (pool >= 0 && new Vector2(_pools[pool].at.X - _pos.X, _pools[pool].at.Z - _pos.Z).Length() < 0.6f)
            {
                _pool = pool; _state = State.Waiting; _t = 0; _grabT = 70 * Rnd(25, 50); _rise = 0.6f;
                if (Log) GD.Print($"[054] sinks into puddle {pool}");
            }
        }
    }

    void DrownNpc(float ft)
    {
        var h = _victim;
        Pose(0, 1, ft);
        if (h == null || !GodotObject.IsInstanceValid(h) || h.IsDead) { _state = State.Walking; _victim = null; return; }
        h.GlobalPosition = h.GlobalPosition with { X = _pos.X + (h.GlobalPosition.X - _pos.X) * 0.9f, Z = _pos.Z + (h.GlobalPosition.Z - _pos.Z) * 0.9f };
        if ((_grabT += ft) > 70 * 3.5f)
        {
            h.Die(true);
            _wet = Mathf.Min(_wet + 70 * 20, Wet);
            _state = State.Walking; _victim = null;
            if (Log) GD.Print($"[054] drowned {h.Name}");
        }
    }

    /// <summary>Dried out (or driven off): she slumps into a puddle where she stands and drains away, to come back up
    /// in the fountain later. The puddle stays: water she can rise out of again.</summary>
    void Collapse(bool dry)
    {
        SayNear(_pos, dry ? "She stumbles, thins, and slumps into a spreading puddle. It trickles away into the floor drains." : "", 5, 12);
        AddPool(_pos);
        _state = State.Travelling; _rise = 0; _nymph.Visible = false; _pool = -1;
        _grabT = 70 * Rnd(30, 60);
        _openT = -70 * 30;
        if (Log) GD.Print($"[054] collapses ({(dry ? "dried out" : "desiccant")}), back to the fountain");
    }

    /// <summary>Water someone else spilled (SCP-107's rain, SCP-109): a puddle she can come up in. False when there's no more room for any.</summary>
    public bool AddWater(Vector3 at) { if (_pools.Count >= 26) return false; AddPool(at); return true; }

    void AddPool(Vector3 at)
    {
        at = new Vector3(at.X, AnnexWorld.Floor(A, at), at.Z);
        if (_pools.Any(q => q.at.DistanceTo(at) < 1.5f)) return;
        var n = new Node3D { Position = at + new Vector3(0, 0.006f, 0), Rotation = new Vector3(0, Rnd(0, Mathf.Tau), 0) };
        A.AddChild(n);
        n.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(Rnd(0.7f, 1.0f), 560 + _pools.Count, 32, 0.01f), MaterialOverride = PuddleMat });
        _pools.Add((at, n)); AnnexRoomSync.Spawned.Add(n);
        AnnexWater.Spots.Add((at, 0.8f));
    }

    static StandardMaterial3D? _puddleMat;
    static StandardMaterial3D PuddleMat => _puddleMat ??= new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.28f, 0.3f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.02f, MetallicSpecular = 1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };   // (the mesh faces down: her puddles could never be seen)

    /// <summary>A wet footprint that dries off in half a minute.</summary>
    void Footprint()
    {
        var at = new Vector3(_pos.X, AnnexWorld.Floor(A, _pos) + 0.004f, _pos.Z);
        var n = new MeshInstance3D { Mesh = AnnexMeshX.Puddle(0.16f, Rng.Next(), 12, 0.004f), MaterialOverride = (Material)PuddleMat.Duplicate(), Position = at, Rotation = new Vector3(0, Rnd(0, Mathf.Tau), 0) };
        A.AddChild(n);
        Printed(at);
        var tw = n.CreateTween();
        // (in ten steps, not every frame: each change is sent to the joined players)
        AnnexRoomSync.Spawned.Add(n); var wet = (StandardMaterial3D)n.MaterialOverride; float a0 = wet.AlbedoColor.A;
        for (int i = 9; i >= 0; i--) { float a = a0 * i / 10; tw.TweenInterval(3); tw.TweenCallback(Callable.From(() => wet.AlbedoColor = wet.AlbedoColor with { A = a })); }
        tw.TweenCallback(Callable.From(n.QueueFree));
    }

    /// <summary>Somewhere to wander: a facility waypoint within ~25 m of her room, or a spot in her own room.</summary>
    Vector3 PickWander()
    {
        const float K = Units.BlitzToMeters;
        var home = Root.GlobalPosition;
        var pts = Facility.Waypoints.Select(b => new Vector3(b.X * K, b.Y * K, -b.Z * K)).Where(p => p.DistanceTo(home) < 25 && Mathf.Abs(p.Y - home.Y) < 2).ToList();
        if (pts.Count == 0 || !AnnexWorld.FrontOpen(this)) return W(new Vector3(Rnd(-3, 3), 0, Rnd(LockZ + 1, Depth - 1.5f)));
        return pts[Rng.Next(pts.Count)];
    }

    bool InModule(Vector3 world) { var l = L(world); return InsideLocal(l, 0) || l.Z > -1.0f && l.Z < 0.6f && Mathf.Abs(l.X) < 1.0f; }

    /// <summary>One step toward a world goal: inside her module round the airlock wall through its doorway (and out of the
    /// front door if it's open), outside along the facility's waypoints. Closed doors stop her.</summary>
    Vector3 MoveToward(Vector3 goal, float dist, float ft)
    {
        bool inMod = InModule(_pos), goalIn = InModule(goal);
        if (inMod)
        {
            var target = goalIn ? goal : AnnexWorld.FrontOpen(this) ? W(AnnexWorld.DoorOutside) : W(AnnexWorld.DoorInside);
            return AnnexWorld.Step(A, _pos, Via(_pos, target, (LockZ, 0)), dist);
        }
        if (goalIn)
        {
            var door = W(AnnexWorld.DoorOutside);
            if (new Vector2(door.X - _pos.X, door.Z - _pos.Z).Length() < 0.7f) return AnnexWorld.Step(A, _pos, W(AnnexWorld.DoorInside), dist);
            return _walker.Advance(A, _pos, door, dist * Recontainment.Held("054", _pos), ft);
        }
        return _walker.Advance(A, _pos, goal, dist * Recontainment.Held("054", _pos), ft);
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName == "cup" && item.Data.Name.StartsWith("Cup of red ice") && InsideLocal(PlayerLocal) && DistTo2D(FountainAt) < 2.3f && !_iced)
        {
            Inv.RemoveItem(item);
            if (_level < 0.1f) { Say("You tip the red ice into the empty bowl. It lies there, warm, with nothing to turn.", 4); return true; }
            Say("You tip the red ice into the fountain. It doesn't sink. It spreads.", 5);
            Taint("poured in");
            return true;
        }
        if (item.Data.TempName != "silica054") return false;
        if (_state == State.Red && _pos.DistanceTo(Player.GlobalPosition) < 4) { Inv.RemoveItem(item); Say("The beads bounce off her. There's no water left in her for them to take.", 4); return true; }
        bool onFoot = _state is State.Walking or State.Climbing or State.Drowning || _state == State.Grabbing && _grabWalking;
        bool near = onFoot ? _pos.DistanceTo(Player.GlobalPosition) < 4 : _state is State.Waiting or State.Grabbing && _pools[_pool].at.DistanceTo(Player.GlobalPosition) < 4;
        Inv.RemoveItem(item);
        if (!near) { Say("You tear the pack open and scatter the beads. They rattle on the dry floor and do nothing.", 4); return true; }
        if (onFoot)
        {
            Say(_state == State.Grabbing ? "You rip the desiccant pack open against her. She bursts like a dropped bucket and runs away into the cracks in the floor." : "You throw the beads at her. She hisses, sags, and collapses into a spreading puddle that drains away into the floor.", 5);
            Collapse(false);
            if (Log) GD.Print("[054] on foot, driven off by desiccant");
            return true;
        }
        Say(_state == State.Grabbing ? "You rip the desiccant pack open against her. She hisses like a kettle and lets go, pulling back into the drains." : "You scatter the desiccant beads into the puddle. It shrinks back from them with a hiss.", 5);
        _state = State.Travelling; _rise = 0; _grabT = 70 * Rnd(25, 40);
        _pool = Enumerable.Range(0, _pools.Count).OrderByDescending(i => _pools[i].at.DistanceTo(Player.GlobalPosition)).First();
        if (Log) GD.Print("[054] driven off by desiccant");
        return true;
    }

    public override string Describe() => $"{_state} wet {_wet / 70:0}s at {L(_nymph.GlobalPosition):0.0} pool {_pool}/{_pools.Count} hops {_hops} heat {_heat:0.00} level {_level:0.00} climate {_climateOk} lamps {_lamps} taint {(_tainted ? (_taintT / 70).ToString("0") : "-")}{(_fountainRed ? " FOUNTAIN RED" : "")}{(_red ? " RED" : "")}{(_melted ? " MELTED" : "")} rise {_rise:0.0}";

    public override bool CanBreach => !_breached && !_red && !_melted && _state != State.Frozen;
    public override bool ForceBreach() { if (!CanBreach) return false; _breachT = 1; return true; }

    public override void Test(string arg)
    {
        if (TestRed(arg)) return;
        if (arg == "door075") { if ((_pool = DoorPool()) < 0) { GD.Print("[054] test: SCP-075 isn't there (or awake)"); return; } _state = State.Waiting; _grabT = 70 * 60; _nymph.GlobalPosition = _pools[_pool].at; return; }
        if (arg == "leave075") { _pool = -1; _state = State.Travelling; _grabT = 70 * 200; return; }
        switch (arg)
        {
            case "breach": _breachT = 1; break;
            case "hunt":
                _breachT = 1; Tick(1);
                if (_pools.Count == 0) { GD.Print("[054] test: no puddles in the test wing, use the real map"); break; }
                _pool = 0; _state = State.Waiting; _grabT = 70 * 60; _nymph.GlobalPosition = _pools[0].at;
                Player.Teleport(_pools[0].at + new Vector3(2.5f, 0.2f, 0), 0);
                break;
            case "step": Player.Teleport(_pools[_pool].at + Vector3.Up * 0.2f, 0); break;
            case "walk": _inner.SnapOpen(); Entrance?.SnapOpen(); _openT = 70 * 10; break;   // both doors open: out she comes
            case "walkview": _inner.SnapOpen(); _openT = 70 * 10; Player.Teleport(W(new Vector3(-2.2f, 0, 1.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;   // in the airlock, watching her come through
            case "walkhere": _inner.SnapOpen(); _openT = 70 * 10; Player.Teleport(W(new Vector3(2.5f, 0, LockZ + 1.4f)), 0); break;
            case "freeze": _breachT = 1; Tick(1); _state = State.Home; Player.Teleport(W(new Vector3(Width / 2 - 1, 0, 2.6f)), 0); Flush(); break;
        }
    }

    const string DocText = @"Item #: SCP-054

Object Class: Safe

Special Containment Procedures: SCP-054 is kept in a watertight isolation room with full climate control, furnished with an ornate central fountain. Maintenance personnel are to wear NBC suits and spend ten minutes in the drying room before leaving. Fountain chemistry and water volume are monitored; the fountain is topped up with spring water from ████████ only.

In the event of a breach the area is to be evacuated and the enclosure flushed with liquid nitrogen.

Female personnel are recommended for all duties: SCP-054 mistrusts men.

Description: SCP-054 is approximately 90 L of ordinary water in a roughly female humanoid form. It must return to a body of water periodically to offset evaporation.";

    const string Journal = @"AUDIO JOURNAL 054-A (transcript, Dr. Seskel)

Day 12. Memory evaluation. She recognises me now. She won't come out of the fountain if Dr. ████ is in the room. He says it's because he raised his voice once. I think it's because he's a man.

Day 30. Acid/base trial, three drops of dilute HCl in the fountain. She left the fountain for the first time. Two of the team were hurt before she went back in. Experiments suspended.

Day 31. Note for maintenance: if the compressors fail, she will go looking for water. Anything wet. Leaks, drains, the puddle under the drinking fountain on the corridor. Keep the corridors DRY.

Day 31, later: the desiccant packs work. She hates them.";
}
