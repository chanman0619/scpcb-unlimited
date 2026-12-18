using System.Collections.Generic;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-003 "Biological Motherboard" (Xian, rewritten by thedeadlymoose). HCZ heated cell with the
/// runed tablet (-2) and the mass (-1) behind a window, a temperature readout, and Generator
/// 003-IX in a side room. The breach (on first entry) cuts the generator and the readout falls
/// from 104 °C. Restart it (three breakers in the order on the sign, then the lever) before 35 °C
/// and a radiation burst dusts any growth. Below 35 °C tendrils grow in stages, fill the cell and
/// spill into the corridor, blocking it. Touching them: held, whispers, released shaken; at full
/// growth the third grab kills. Restarting the generator later reverses everything.
/// </summary>
public sealed class Scp003 : AnnexModule
{
    public override int EntranceKey => 3; // no level in the article: Euclid, Level 3
    public override string Number => "003";
    public override string Title => "Biological Motherboard";
    public override string Zone => "HCZ";
    public override float Width => 18f;
    public override float Depth => 20f;

    const float H = 4.5f;
    // layout: corridor z 0..6 across the module; cell x -9..3, z 6..20 (window on the corridor side);
    // generator room x 3..9, z 6..20 (door from the corridor)
    float _temp = 104f;
    bool _breached, _generatorOn = true;
    int _stage;              // growth stage 0..4 (whole part of _grow)
    float _grow;             // growth 0..4, creeping up continuously below 35 °C (one stage per ~25 s)
    int _grabs;
    float _heldTimer;
    Label3D _readout = null!, _genLabel = null!, _scan = null!;
    float _scanT = -1; // seconds since the player stepped through the screening arch (-1: not yet)
    readonly bool[] _breakers = new bool[3];
    readonly int[] _order = { 1, 0, 2 }; // B, A, C
    int _seqPos;
    // the growth: tendrils (035-style tentacles) that each come up at their own point of the growth,
    // and patches of the mass creeping over the floor from the board toward the corridor
    readonly List<(Scp003Tendril t, float at)> _tendrils = new();
    readonly List<(MeshInstance3D m, float at)> _patches = new();
    StaticBody3D _blocker = null!;
    OmniLight3D _cellLight = null!, _burst = null!;
    float _burstT;
    readonly MeshInstance3D[] _breakerMesh = new MeshInstance3D[3];
    readonly LeverNode[] _breakerLever = new LeverNode[3];
    readonly bool[] _breakerWasOn = new bool[3];
    LeverNode _lever = null!;
    bool _leverWasOn;
    float _whisperCd;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-3.2f, 0, 12.6f), new Vector3(-4.8f, 0.6f, 16.6f));

    public override void Build()
    {
        var wall = AnnexKit.Mat("concretewall.jpg");
        var floor = AnnexKit.Mat("concretefloor.jpg");
        var ceil = AnnexKit.Mat("metal3.jpg");
        Shell(floor, wall, ceil, H);
        float hw = Width / 2;
        // corridor/cell wall with window (x -8..-1) and the generator room's door at x 6
        Partition(new Vector3(-hw, 0, 6), new Vector3(hw, 0, 6), H, wall,
            new AnnexKit.Hole(1f, 7f, 1.1f, 2.5f, true),
            new AnnexKit.Hole(15f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(6, 0, 6), 0);
        // cell / generator room divider
        Partition(new Vector3(3, 0, 6), new Vector3(3, 0, Depth), H, wall);
        Kit.Plate("CAUTION\nKEEP CELL ABOVE 35°C", new Vector3(-4.5f, 2.95f, 5.866f), 180, 1.0f, AnnexPlates.Style.Caution);
        Kit.Plate("GENERATOR\n003-IX", new Vector3(6, 2.85f, 5.866f), 180, 0.6f, AnnexPlates.Style.Black);
        _readout = Kit.Readout(new Vector3(-0.2f, 1.75f, 5.868f), 180, 1.1f, 0.4f, new Color(0.4f, 1f, 0.4f));
        Kit.Light(new Vector3(0, H - 0.15f, 3), new Color(1, 0.95f, 0.85f), 1.0f, 12);
        BuildScreening();

        // the cell: heat lamps, tablet, the mass
        _cellLight = Kit.Light(new Vector3(-3, H - 0.15f, 13), new Color(1f, 0.55f, 0.25f), 1.4f, 12);
        // SCP-003-2, the runed tablet, on a plinth; SCP-003-1, the biological motherboard, on the floor
        Kit.Box(new Vector3(-3, 0.45f, 14), new Vector3(1.6f, 0.9f, 1.0f), AnnexKit.Mat("concretewall.jpg", new Color(0.8f, 0.8f, 0.8f)));
        Kit.Box(new Vector3(-3, 0.91f, 14), new Vector3(1.7f, 0.04f, 1.1f), AnnexKit.Mat("metal3.jpg"), collide: false);
        Place("tablet003", new Vector3(-3, 0.9f, 14.1f), 180, true);
        Place("board003", new Vector3(-5.6f, 0, 17.6f), 20, true);
        // the growth (hidden until reached): tendrils come up one by one through each stage, the
        // first in the far end of the cell by the board, the last out in the corridor
        int[] perStage = { 0, 3, 5, 6, 6 };
        for (int st = 1; st <= 4; st++)
            for (int i = 0; i < perStage[st]; i++)
            {
                float x, z;
                if (st < 4) { x = Rnd(-8.3f, 2.3f); z = Rnd(Mathf.Lerp(18, 7.5f, st / 3f), 19.3f); }
                else { x = Rnd(-8.3f, 2.3f); z = Rnd(1.0f, 5.3f); }
                var t = new Scp003Tendril { Owner = this, Player = Player, Facility = Facility, Size = st == 4 ? Rnd(1.0f, 1.25f) : Rnd(0.75f, 1.1f), Local = new Vector3(x, 0, z), ProcessMode = Node.ProcessModeEnum.Pausable };
                A.GetParent().AddChild(t);
                t.GlobalPosition = W(new Vector3(x, 0, z));
                _tendrils.Add((t, st - 1 + (i + Rnd(0.1f, 0.9f)) / perStage[st]));
            }
        // the mass creeping over the floor: circuit-skinned patches spreading out from the board,
        // each growing from nothing at its own point; stacked a few mm apart (never coplanar)
        var skin = AnnexMesh.Tex("board.png", 1f, 1f, 0, new Color(0.6f, 0.68f, 0.48f));
        for (int i = 0; i < 26; i++)
        {
            float at = i / 26f * 4f;
            var from = new Vector3(-5.6f, 0, 17.6f);
            var to = at < 3 ? new Vector3(Rnd(-8f, 2f), 0, Mathf.Lerp(17.5f, 7f, at / 3f)) : new Vector3(Rnd(-8f, 2f), 0, Rnd(1.2f, 5f));
            var pos = at < 0.3f ? from + new Vector3(Rnd(-0.8f, 0.8f), 0, Rnd(-0.8f, 0.8f)) : to;
            float r = Rnd(0.9f, 1.8f);
            // a low flattened dome, mostly under the floor: overlapping patches intersect as lumps
            // instead of stacking as coplanar sheets
            float hgt = Rnd(0.10f, 0.18f);
            var m = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = hgt, RadialSegments = 14, Rings = 6 }, MaterialOverride = skin };
            m.Position = new Vector3(pos.X, -hgt * 0.5f + Rnd(0.02f, 0.045f), pos.Z);
            m.RotationDegrees = new Vector3(0, Rnd(0, 360), 0);
            m.Scale = new Vector3(0.001f, 1, 0.001f);
            m.Visible = false;
            Root.AddChild(m);
            _patches.Add((m, at));
        }
        // stage 4 blocks the corridor past the generator room door
        _blocker = new StaticBody3D { CollisionLayer = 0, CollisionMask = 0 };
        _blocker.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.6f, H, 5.6f) }, Position = new Vector3(-1.5f, H / 2, 3) });
        Root.AddChild(_blocker);
        _burst = Kit.Light(new Vector3(-3, 2, 12), new Color(0.7f, 1f, 0.5f), 0, 30, fixture: false);

        // generator room: the generator, three breakers and the lever
        Place("generator003", new Vector3(6, 0, 16.2f), 0, true);
        _genLabel = Kit.Readout(new Vector3(6.7f, 1.78f, 15.17f), 180, 0.7f, 0.22f, new Color(1, 0.3f, 0.2f));
        _genLabel.Text = "RUNNING";
        _genLabel.Modulate = new Color(0.4f, 1, 0.4f);
        Kit.Light(new Vector3(6, H - 0.15f, 11), new Color(0.9f, 0.95f, 1f), 0.9f, 9);
        Kit.Plate("RESTART PROCEDURE\n1. BREAKERS B - A - C\n2. MAIN LEVER", new Vector3(8.985f, 2.45f, 11), -90, 0.9f, AnnexPlates.Style.White);
        // breakers A-C: CB levers on steel plates, each with a status lamp set into the wall above
        string[] names = { "A", "B", "C" };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            float z = 9.5f + i * 1.2f;
            Kit.Box(new Vector3(8.95f, 1.45f, z), new Vector3(0.06f, 0.55f, 0.4f), AnnexPanel.Cb("dirtymetal.jpg", new Color(0.6f, 0.6f, 0.6f)), collide: false);
            _breakerLever[i] = MakeLever(new Vector3(8.9f, 1.45f, z), on: true);
            _breakerMesh[i] = Kit.Sphere(new Vector3(8.975f, 1.86f, z), 0.04f, AnnexKit.Flat(new Color(0.6f, 0.1f, 0.1f), true), false);
            Kit.Plate(names[i], new Vector3(8.985f, 2.03f, z), -90, 0.14f, AnnexPlates.Style.Steel);
        }
        // CB's lever (leverbase.x / leverhandle.x), on a plate
        Kit.Box(new Vector3(8.95f, 1.2f, 13.6f), new Vector3(0.06f, 0.6f, 0.45f), AnnexMesh.Tex("hazard.png", 1f, 0.7f), collide: false);
        _lever = MakeLever(new Vector3(8.9f, 1.2f, 13.6f), on: true);
        Kit.Plate("MAIN", new Vector3(8.92f, 1.6f, 13.6f), -90, 0.22f, AnnexPlates.Style.Steel);
        Doc("Document SCP-003", DocText, new Vector3(7.5f, 0.05f, 8.5f));
        Item("Level 3 Key Card", "key3", new Vector3(4.2f, 0.05f, 19));
        // touching the growth: a pick spot isn't needed, contact is checked by distance
    }

    const string DocText =
        "Item #: SCP-003\nObject Class: Euclid\n\n" +
        "Special Containment Procedures: SCP-003-1 and SCP-003-2 are kept in a heated cell maintained above 35 °C " +
        "by Generator 003-IX. Should the generator fail, Protocol RESTART applies: reset breakers B, A and C in " +
        "that order, then throw the main lever. The resulting surge fires the cell's radiation emitters, which " +
        "destroy any SCP-003-1 growth.\n\n" +
        "Description: SCP-003-1 is a biological mass resembling a computer motherboard. **Below 35 °C it grows " +
        "rapidly, filling the space around it.** Personnel who touch it report being held, and hearing 'whispering' " +
        "they cannot repeat. SCP-003-2 is a stone tablet with runes; its role is unknown.\n\n" +
        "— original article by Xian, rewritten by thedeadlymoose (CC BY-SA 3.0)";

    Node3D Place(string model, Vector3 at, float yaw, bool collide)
    {
        var m = AnnexModels.Make(model)!;
        m.Position = at; m.RotationDegrees = new Vector3(0, yaw, 0);
        Root.AddChild(m);
        if (collide) AnnexMesh.Collide(m);
        return m;
    }

    void Breaker(int i)
    {
        if (_generatorOn || _breakers[i]) return;
        _breakers[i] = true;
        SetLever(_breakerLever[i], true);
        _breakerMesh[i].MaterialOverride = AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true);
        if (_seqPos >= 0 && _seqPos < 3 && _order[_seqPos] == i) _seqPos++;
        else _seqPos = -99; // wrong order: the lever will trip
    }

    void Lever()
    {
        if (_generatorOn) return;
        SetLever(_lever, true);
        if (_seqPos == 3)
        {
            _generatorOn = true;
            Sfx.Play2D(Player, "SFX\\General\\GeneratorOn.ogg");
            Say("Generator 003-IX restarts with a roar. The cell's emitters flash.", 6);
            _burstT = 90;
            _genLabel.Text = "RUNNING"; _genLabel.Modulate = new Color(0.4f, 1, 0.4f);
        }
        else
        {
            Sfx.Play2D(Player, "SFX\\Door\\DoorSparks.ogg");
            Say("Sparks. The breakers trip back. (Wrong order.)", 5);
            ResetBreakers();
            SetLever(_lever, false);
        }
    }

    /// <summary>The wall's facing for CB's lever (the handle sticks out into the generator room).</summary>
    public static float LeverYaw = 90;

    /// <summary>A real CB lever (LeverNode: leverbase/leverhandle at CB's scale, grab and drag the
    /// handle like the ones in room2sl / room049), mounted on the generator room's east wall.</summary>
    LeverNode MakeLever(Vector3 local, bool on)
    {
        var l = LeverNode.Create(System.Numerics.Vector3.Zero, LeverYaw, on ? 80 : -80);
        Root.AddChild(l);
        l.Position = local;
        Facility.Levers.Add(l);
        return l;
    }

    static void SetLever(LeverNode l, bool on) { l.Pitch = on ? 80 : -80; }

    void ResetBreakers()
    {
        _seqPos = 0;
        for (int i = 0; i < 3; i++) { _breakers[i] = false; SetLever(_breakerLever[i], false); _breakerWasOn[i] = false; _breakerMesh[i].MaterialOverride = AnnexKit.Flat(new Color(0.6f, 0.1f, 0.1f), true); }
    }

    /// <summary>Sets the growth (0..4): tendrils past their point come up (or sink back below it).</summary>
    void SetGrowth(float g, bool instant = false)
    {
        _grow = g;
        _stage = Mathf.Min(4, (int)g);
        foreach (var (t, at) in _tendrils) { if (g > at) t.Emerge(instant); else t.Retract(); }
        _blocker.CollisionLayer = g >= 3.5f ? 1u : 0u;
        if (instant) foreach (var (m, at) in _patches) { float k = PatchScale(at); m.Scale = new Vector3(k, 1, k); m.Visible = k > 0.01f; }
    }

    float PatchScale(float at) => Mathf.Clamp((_grow - at) / 0.8f, 0, 1);

    /// <summary>The parasite screening arch the procedures put before the containment area.</summary>
    void BuildScreening()
    {
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.6f);
        const float Z = 1.7f;
        foreach (float x in new[] { -0.95f, 0.95f })
        {
            Kit.Box(new Vector3(x, 1.25f, Z), new Vector3(0.2f, 2.5f, 0.36f), steel);
            Kit.Box(new Vector3(x - Mathf.Sign(x) * 0.105f, 1.25f, Z), new Vector3(0.01f, 1.9f, 0.22f), AnnexKit.Flat(new Color(0.4f, 0.2f, 0.62f), true));
        }
        Kit.Box(new Vector3(0, 2.6f, Z), new Vector3(2.1f, 0.2f, 0.36f), steel, collide: false);
        // the screening wall: wall to wall, its opening's edges hidden inside the arch's posts and beam
        Partition(new Vector3(-Width / 2, 0, Z), new Vector3(Width / 2, 0, Z), H, AnnexKit.Mat("concretewall.jpg"),
            new AnnexKit.Hole(Width / 2 - 1.0f, 2.0f, 0, 2.65f));
        Kit.Box(new Vector3(0, 2.49f, Z), new Vector3(1.6f, 0.02f, 0.2f), AnnexKit.Flat(new Color(0.4f, 0.2f, 0.62f), true), collide: false);
        Kit.Light(new Vector3(0, 2.3f, Z), new Color(0.6f, 0.35f, 1f), 0.8f, 3.5f, fixture: false);
        _scan = Kit.Readout(new Vector3(0, 2.86f, Z - 0.19f), 180, 0.92f, 0.24f, new Color(0.75f, 0.55f, 1f), 30);
        _scan.Text = "CAT IV+ PARASITE SCAN\nSTEP THROUGH";
        Kit.Plate("ALL PERSONNEL\nPARASITE SCREENING\nBEFORE ENTRY", new Vector3(-2.3f, 1.6f, WallT + 0.004f), 0, 0.7f, AnnexPlates.Style.Caution);
    }

    void TickScreening(float ft, Vector3 pl)
    {
        if (_scanT < 0 && PlayerInside && Mathf.Abs(pl.X) < 0.8f && Mathf.Abs(pl.Z - 1.7f) < 0.25f)
        {
            _scanT = 0;
            Sfx.Play2D(Player, "SFX\\Interact\\ScannerUse1.ogg");
        }
        if (_scanT < 0) return;
        _scanT += ft / 70f;
        _scan.Text = _scanT < 2.5f ? $"SCANNING... {Mathf.Min(100, (int)(_scanT * 40))}%" : "CAT IV+ PARASITES\nNONE DETECTED";
        _scan.Modulate = _scanT < 2.5f ? Colors.White : new Color(0.6f, 1f, 0.6f);
        if (_scanT > 30 && !PlayerInside) { _scanT = -1; _scan.Text = "CAT IV+ PARASITE SCAN\nSTEP THROUGH"; _scan.Modulate = Colors.White; }
    }

    public override void Tick(float ft)
    {
        var pl = PlayerLocal;
        TickScreening(ft, pl);
        if (!_breached && PlayerInside && !Annex.PhotoMode)
        {
            _breached = true; _generatorOn = false;
            ResetBreakers();
            Sfx.Play2D(Player, "SFX\\Room\\Blackout.ogg");
            if (PlayerInside || DistTo(Vector3.Zero) < MsgRange) Say("The lights dip. Somewhere a generator winds down.", 5);
            _genLabel.Text = "OFFLINE"; _genLabel.Modulate = new Color(1, 0.3f, 0.2f);
        }
        if (_breached)
        {
            if (_generatorOn) _temp = Mathf.MoveToward(_temp, 104, 0.05f * ft);
            else _temp = Mathf.Max(18, _temp - 0.0255f * ft); // ~46 s from 104 to 35 (user: 3x faster, 2026-12-08)
        }
        _readout.Text = $"{_temp:0.0} °C";
        _readout.Modulate = _temp < 35 ? new Color(1, 0.3f, 0.2f) : _temp < 50 ? new Color(1, 0.8f, 0.2f) : new Color(0.4f, 1, 0.4f);
        _cellLight.LightEnergy = Mathf.Lerp(0.25f, 1.4f, Mathf.Clamp((_temp - 20) / 80f, 0, 1));

        // levers: the player drags them (CB's UpdateLever); act when one is pulled down
        if (_breached && !_generatorOn)
            for (int i = 0; i < 3; i++)
            {
                bool on = _breakerLever[i].On;
                if (on && !_breakerWasOn[i]) Breaker(i);
                _breakerWasOn[i] = on;
            }
        bool mainOn = _lever.On;
        if (mainOn && !_leverWasOn && _breached) Lever();
        _leverWasOn = _lever.On;
        foreach (var l in _breakerLever) l.Locked = !_breached || _generatorOn;
        _lever.Locked = !_breached || _generatorOn;

        // growth: creeps up continuously below 35 °C (a stage every ~25 s); the burst clears it
        // it stirs while the readout is yellow (below 50 °C) and races once it's red (below 35 °C):
        // a stage every 20 s yellow, every 12.5 s red (user, 2026-12-08)
        if (!_generatorOn && _temp < 50 && _grow < 4)
        {
            float before = _grow;
            float rate = _temp < 35 ? 2f : 1.25f;
            SetGrowth(Mathf.Min(4, _grow + rate * ft / (70f * 25f)));
            if (before < 0.15f && _grow >= 0.15f && PlayerInside) Say("Something is growing in SCP-003's cell.", 5);
        }
        // the floor mass follows the growth smoothly (and shrinks away after the burst)
        foreach (var (m, at) in _patches)
        {
            float k = Mathf.MoveToward(m.Scale.X, PatchScale(at), 0.004f * ft);
            m.Scale = new Vector3(k, 1, k);
            m.Visible = k > 0.01f;
        }
        if (_burstT > 0)
        {
            _burstT -= ft;
            _burst.LightEnergy = (_burstT % 12) > 6 ? 8 : 0;
            if (_burstT <= 0) { _burst.LightEnergy = 0; if (_grow > 0 && PlayerInside) Say("The growth shrivels back into the floor and crumbles to grey dust.", 5); SetGrowth(0); _grabs = 0; }
        }

        // contact with the growth
        if (_heldTimer > 0)
        {
            _heldTimer -= ft;
            Player.CameraShake = 1.5f;
            A.Ui.Tint(new Color(0.15f, 0.2f, 0.05f, 0.35f));
            if (_heldTimer <= 0)
            {
                Player.Playable = true;
                Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 600);
                Player.Sanity -= 450;
                Say("It lets go. The whispering stays in your head for a while.", 6);
                _whisperCd = 70 * 20;
            }
            return;
        }
        if (_whisperCd > 0) { _whisperCd -= ft; if (Rand(1, 700) == 1) Say("...a whisper you can't quite make out...", 3); }
        // walking into a tendril's base gets you grabbed too (the lash reaches further)
        if (_grow > 0 && CanGrab)
            foreach (var (t, _) in _tendrils)
            {
                if (!t.Out) continue;
                if (new Vector2(t.Local.X - pl.X, t.Local.Z - pl.Z).Length() > 0.75f) continue;
                Grab();
                return;
            }
    }

    public bool CanGrab => _heldTimer <= 0 && Player.KillTimer >= 0 && Player.Playable;

    public void Grab()
    {
        _grabs++;
        Sfx.Play2D(Player, "SFX\\SCP\\008\\Voices" + Rand(0, 6) + ".ogg", 0.6f);
        if (_grow >= 4 && _grabs >= 3)
        {
            Player.KillAs(DeathKind.Engulf, null, "Subject D-9341 was found inside SCP-003-1's growth, fully enveloped. Body temperature consistent with the cell's. Cause of death: unknown. The subject's eyes were open.");
            return;
        }
        _heldTimer = 70 * 4;
        Player.Playable = false;
        Say("The growth wraps around your arm and holds you. Something is whispering.", 4);
    }

    public override void Test(string arg)
    {
        if (arg == "fix") { foreach (int i in _order) SetLever(_breakerLever[i], true); SetLever(_lever, true); }
        else if (arg == "wrong") { for (int i = 0; i < 3; i++) SetLever(_breakerLever[i], true); SetLever(_lever, true); }
        else if (arg == "grow") { _breached = true; _generatorOn = false; _temp = 30; ResetBreakers(); SetLever(_lever, false); SetGrowth(4, true); }
        else if (arg == "growing") { _breached = true; _generatorOn = false; _temp = 30; ResetBreakers(); SetLever(_lever, false); SetGrowth(1.5f, true); }
        else if (arg.StartsWith("leveryaw=")) LeverYaw = float.Parse(arg[9..], System.Globalization.CultureInfo.InvariantCulture);
    }

    public override string Describe() => $"temp {_temp:0} gen {(_generatorOn ? "on" : "off")} stage {_stage} seq {_seqPos} grabs {_grabs}";
}
