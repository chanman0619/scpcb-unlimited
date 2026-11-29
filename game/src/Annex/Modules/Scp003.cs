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
    int _stage;              // growth stage 0..4
    float _growTimer;
    int _grabs;
    float _heldTimer;
    Label3D _readout = null!, _genLabel = null!;
    readonly bool[] _breakers = new bool[3];
    readonly int[] _order = { 1, 0, 2 }; // B, A, C
    int _seqPos;
    readonly List<Node3D>[] _growth = { new(), new(), new(), new(), new() };
    StaticBody3D _blocker = null!;
    OmniLight3D _cellLight = null!, _burst = null!;
    float _burstT;
    readonly MeshInstance3D[] _breakerMesh = new MeshInstance3D[3];
    readonly Node3D[] _breakerLever = new Node3D[3];
    Node3D _lever = null!;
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
        Kit.Light(new Vector3(0, H - 0.2f, 3), new Color(1, 0.95f, 0.85f), 1.0f, 12);

        // the cell: heat lamps, tablet, the mass
        _cellLight = Kit.Light(new Vector3(-3, H - 0.3f, 13), new Color(1f, 0.55f, 0.25f), 1.4f, 12);
        // SCP-003-2, the runed tablet, on a plinth; SCP-003-1, the biological motherboard, on the floor
        Kit.Box(new Vector3(-3, 0.45f, 14), new Vector3(1.6f, 0.9f, 1.0f), AnnexKit.Mat("concretewall.jpg", new Color(0.8f, 0.8f, 0.8f)));
        Kit.Box(new Vector3(-3, 0.91f, 14), new Vector3(1.7f, 0.04f, 1.1f), AnnexKit.Mat("metal3.jpg"), collide: false);
        Place("tablet003", new Vector3(-3, 0.9f, 14.1f), 180, true);
        Place("board003", new Vector3(-5.6f, 0, 17.6f), 20, true);
        Kit.LabelPlate("003", new Vector3(-8.35f, 1.75f, 5.866f), 180);
        // the growth stages (hidden until reached): tendrils rising from the floor and the mass
        for (int s = 1; s <= 4; s++)
        {
            int n = s * 5;
            for (int i = 0; i < n; i++)
            {
                float x, z;
                if (s < 4) { x = Rnd(-8.5f, 2.5f); z = Rnd(Mathf.Lerp(18, 7, s / 3f), 19.5f); }
                else { x = Rnd(-8.5f, 8.5f); z = Rnd(0.8f, 5.6f); }
                var c = AnnexModels.Tendril003(s * 100 + i, Rnd(H * 0.6f, H * 1.05f));
                c.Position = new Vector3(x, 0, z);
                c.Visible = false;
                Root.AddChild(c);
                _growth[s].Add(c);
            }
        }
        // stage 4 blocks the corridor past the generator room door
        _blocker = new StaticBody3D { CollisionLayer = 0, CollisionMask = 0 };
        _blocker.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.6f, H, 5.6f) }, Position = new Vector3(-1.5f, H / 2, 3) });
        Root.AddChild(_blocker);
        _burst = Kit.Light(new Vector3(-3, 2, 12), new Color(0.7f, 1f, 0.5f), 0, 30);

        // generator room: the generator, three breakers and the lever
        Place("generator003", new Vector3(6, 0, 16.2f), 0, true);
        _genLabel = Kit.Readout(new Vector3(6.7f, 1.78f, 15.17f), 180, 0.7f, 0.22f, new Color(1, 0.3f, 0.2f));
        _genLabel.Text = "RUNNING";
        _genLabel.Modulate = new Color(0.4f, 1, 0.4f);
        Kit.Light(new Vector3(6, H - 0.2f, 11), new Color(0.9f, 0.95f, 1f), 0.9f, 9);
        Kit.Plate("RESTART PROCEDURE\n1. BREAKERS B - A - C\n2. MAIN LEVER", new Vector3(8.985f, 2.45f, 11), -90, 0.9f, AnnexPlates.Style.White);
        // breakers A-C: CB levers on steel plates, each with a status lamp set into the wall above
        string[] names = { "A", "B", "C" };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            float z = 9.5f + i * 1.2f;
            Kit.Box(new Vector3(8.95f, 1.45f, z), new Vector3(0.06f, 0.55f, 0.4f), AnnexPanel.Cb("dirtymetal.jpg", new Color(0.6f, 0.6f, 0.6f)), collide: false);
            Kit.Prop("GFX\\map\\leverbase.x", new Vector3(8.9f, 1.45f, z), -90, LeverScale, false);
            _breakerLever[i] = Kit.Prop("GFX\\map\\leverhandle.x", new Vector3(8.9f, 1.45f, z), -90, LeverScale, false) ?? new Node3D();
            _breakerMesh[i] = Kit.Sphere(new Vector3(8.975f, 1.86f, z), 0.04f, AnnexKit.Flat(new Color(0.6f, 0.1f, 0.1f), true), false);
            Kit.Plate(names[i], new Vector3(8.985f, 2.03f, z), -90, 0.14f, AnnexPlates.Style.Steel);
            Click(_breakerLever[i], 2.0f, () => Breaker(idx));
        }
        // CB's lever (leverbase.x / leverhandle.x), on a plate
        Kit.Box(new Vector3(8.95f, 1.2f, 13.6f), new Vector3(0.06f, 0.6f, 0.45f), AnnexMesh.Tex("hazard.png", 1f, 0.7f), collide: false);
        Kit.Prop("GFX\\map\\leverbase.x", new Vector3(8.9f, 1.2f, 13.6f), -90, LeverScale, false);
        _lever = Kit.Prop("GFX\\map\\leverhandle.x", new Vector3(8.9f, 1.2f, 13.6f), -90, LeverScale, false) ?? new Node3D();
        Kit.Plate("MAIN", new Vector3(8.92f, 1.6f, 13.6f), -90, 0.22f, AnnexPlates.Style.Steel);
        Click(new Vector3(8.7f, 1.2f, 13.6f), 1.6f, Lever);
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
        if (_generatorOn) { Say("The breaker is already set."); return; }
        Sfx.Play2D(Player, "SFX\\Interact\\LeverFlip.ogg");
        if (_breakers[i]) return;
        _breakers[i] = true;
        SetLever(_breakerLever[i], true);
        _breakerMesh[i].MaterialOverride = AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true);
        if (_seqPos >= 0 && _seqPos < 3 && _order[_seqPos] == i) _seqPos++;
        else _seqPos = -99; // wrong order: the lever will trip
    }

    void Lever()
    {
        Sfx.Play2D(Player, "SFX\\Interact\\LeverFlip.ogg");
        _lever.Rotation = new Vector3(_lever.Rotation.X == 0 ? Mathf.DegToRad(-70) : 0, _lever.Rotation.Y, 0);
        if (_generatorOn) { Say("The generator is running."); return; }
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
        }
    }

    /// <summary>CB scales its levers with ScaleEntity 0.04 (not RoomScale like other props).</summary>
    const float LeverScale = 0.04f / ScpcbD.Formats.RMesh.RoomScale;

    static void SetLever(Node3D handle, bool down) => handle.Rotation = new Vector3(down ? Mathf.DegToRad(-70) : 0, handle.Rotation.Y, 0);

    void ResetBreakers()
    {
        _seqPos = 0;
        for (int i = 0; i < 3; i++) { _breakers[i] = false; SetLever(_breakerLever[i], false); _breakerMesh[i].MaterialOverride = AnnexKit.Flat(new Color(0.6f, 0.1f, 0.1f), true); }
    }

    void SetStage(int s)
    {
        _stage = s;
        for (int i = 1; i <= 4; i++) foreach (var n in _growth[i]) n.Visible = i <= s;
        _blocker.CollisionLayer = s >= 4 ? 1u : 0u;
    }

    public override void Tick(float ft)
    {
        var pl = PlayerLocal;
        if (!_breached && PlayerInside && !Annex.PhotoMode)
        {
            _breached = true; _generatorOn = false;
            ResetBreakers();
            Sfx.Play2D(Player, "SFX\\Room\\Blackout.ogg");
            Say("The lights dip. Somewhere a generator winds down.", 5);
            _genLabel.Text = "OFFLINE"; _genLabel.Modulate = new Color(1, 0.3f, 0.2f);
        }
        if (_breached)
        {
            if (_generatorOn) _temp = Mathf.MoveToward(_temp, 104, 0.05f * ft);
            else _temp = Mathf.Max(18, _temp - 0.0085f * ft); // ~2.3 minutes from 104 to 35
        }
        _readout.Text = $"{_temp:0.0} °C";
        _readout.Modulate = _temp < 35 ? new Color(1, 0.3f, 0.2f) : _temp < 50 ? new Color(1, 0.8f, 0.2f) : new Color(0.4f, 1, 0.4f);
        _cellLight.LightEnergy = Mathf.Lerp(0.25f, 1.4f, Mathf.Clamp((_temp - 20) / 80f, 0, 1));

        // growth: one stage every ~25 s below 35 °C; the burst (or the generator later) clears it
        if (!_generatorOn && _temp < 35)
        {
            _growTimer += ft;
            if (_growTimer > 70 * 25 && _stage < 4) { _growTimer = 0; SetStage(_stage + 1); if (_stage == 1) Say("Something is growing in SCP-003's cell.", 5); }
        }
        if (_burstT > 0)
        {
            _burstT -= ft;
            _burst.LightEnergy = (_burstT % 12) > 6 ? 8 : 0;
            if (_burstT <= 0) { _burst.LightEnergy = 0; if (_stage > 0) Say("The growth crumbles to grey dust.", 5); SetStage(0); _grabs = 0; }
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
        if (_stage > 0 && Player.KillTimer >= 0)
        {
            foreach (var list in _growth)
                foreach (var n in list)
                {
                    if (!n.Visible) continue;
                    var d = new Vector2(n.Position.X - pl.X, n.Position.Z - pl.Z).Length();
                    if (d > 0.55f) continue;
                    Grab();
                    return;
                }
        }
    }

    void Grab()
    {
        _grabs++;
        Sfx.Play2D(Player, "SFX\\SCP\\008\\Voices" + Rand(0, 6) + ".ogg", 0.6f);
        if (_stage >= 4 && _grabs >= 3)
        {
            Player.Kill("Subject D-9341 was found inside SCP-003-1's growth, fully enveloped. Body temperature consistent with the cell's. Cause of death: unknown. The subject's eyes were open.");
            return;
        }
        _heldTimer = 70 * 4;
        Player.Playable = false;
        Say("The growth wraps around your arm and holds you. Something is whispering.", 4);
    }

    public override void Test(string arg)
    {
        if (arg == "fix") { Breaker(1); Breaker(0); Breaker(2); Lever(); }
        else if (arg == "wrong") { Breaker(0); Breaker(1); Breaker(2); Lever(); }
        else if (arg == "grow") { _breached = true; _generatorOn = false; _temp = 30; SetStage(4); }
    }

    public override string Describe() => $"temp {_temp:0} gen {(_generatorOn ? "on" : "off")} stage {_stage} seq {_seqPos} grabs {_grabs}";
}
