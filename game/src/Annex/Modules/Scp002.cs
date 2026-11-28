using System.Collections.Generic;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-002 "The Living Room" (Unknown Author; illustration CityToast). HCZ observation corridor
/// and chamber behind an L3 door: the fleshy mass wired to the walls with a valve hatch. Power
/// flickers and X-ray/UV strobes fire in bursts. Alone in the chamber, the view drifts toward the
/// hatch and your steps drag you in; blinking or looking away weakens it, and another person in
/// the chamber stops it. Reaching the hatch: a short walk through the bone-and-hair apartment, then
/// death. Document and loot at the window.
/// </summary>
public sealed class Scp002 : AnnexModule
{
    public override string Number => "002";
    public override string Title => "The Living Room";
    public override string Zone => "HCZ";
    public override float Width => 18f;
    public override float Depth => 22f;

    const float CorrZ = 5f;          // observation corridor depth
    const float H = 6f;
    static readonly Vector3 Hatch = new(0, 1.4f, 17.2f);

    DoorNode _chamberDoor = null!;
    readonly List<OmniLight3D> _lights = new();
    OmniLight3D _strobe = null!;
    AudioStreamPlayer3D? _murmur;
    float _pull;          // 0..100: how strongly it has hold of you
    float _strobeTimer = 300, _flickerTimer;
    int _vision = -1;     // >= 0 while the apartment vision plays
    float _visionT;

    public override void Build()
    {
        var concrete = AnnexKit.Mat("concretewall.jpg");
        var floor = AnnexKit.Mat("concretefloor.jpg");
        var ceil = AnnexKit.Mat("metal3.jpg");
        Shell(floor, concrete, ceil, H);
        // window wall between the corridor and the chamber, with the L3 door at the right end
        float hw = Width / 2;
        Partition(new Vector3(-hw, 0, CorrZ), new Vector3(hw, 0, CorrZ), H, concrete,
            new AnnexKit.Hole(3f, 7f, 1.1f, 2.6f, true),          // observation window (x -6 .. 1)
            new AnnexKit.Hole(hw * 2 - 4.4f, Annex.DoorHoleW, 0, Annex.DoorHoleH)); // door at x ~ 6
        _chamberDoor = Door(new Vector3(hw - 4.4f + Annex.DoorHoleW / 2, 0, CorrZ), 0, keycard: 3);
        Kit.Sign("SCP-002 — OBSERVATION", new Vector3(-2.5f, 3.0f, CorrZ - 0.12f), 180, 0.004f);
        Kit.Sign("NO PERSONNEL MAY ENTER ALONE", new Vector3(hw - 3.05f, 3.3f, CorrZ - 0.12f), 180, 0.0032f, new Color(1, 0.4f, 0.3f));
        // corridor lights + a console under the window
        _lights.Add(Kit.Light(new Vector3(-4, H - 0.2f, 2.5f), new Color(0.9f, 0.95f, 1f), 1.0f, 9));
        _lights.Add(Kit.Light(new Vector3(4, H - 0.2f, 2.5f), new Color(0.9f, 0.95f, 1f), 1.0f, 9));
        Kit.Box(new Vector3(-2.5f, 0.5f, CorrZ - 0.6f), new Vector3(6.5f, 1.0f, 0.9f), AnnexKit.Mat("metalpanels.jpg"));
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-4, 1.0f, CorrZ - 0.6f), 180, 1f, false);
        Doc("Document SCP-002", DocText, new Vector3(-1.5f, 1.03f, CorrZ - 0.6f));
        Item("First Aid Kit", "firstaid", new Vector3(0.5f, 1.05f, CorrZ - 0.6f));

        // the mass: a lumpy, veined room-sized growth filling the back of the chamber
        var flesh = AnnexKit.Flat(new Color(0.45f, 0.16f, 0.14f));
        var flesh2 = AnnexKit.Flat(new Color(0.55f, 0.24f, 0.2f));
        Kit.Sphere(new Vector3(0, 2.6f, 20.5f), 4.2f, flesh, true);
        Kit.Sphere(new Vector3(-4.5f, 1.8f, 19.5f), 2.6f, flesh2, true);
        Kit.Sphere(new Vector3(4.2f, 2.1f, 19.8f), 2.9f, flesh, true);
        Kit.Sphere(new Vector3(-1.8f, 4.6f, 19f), 2.0f, flesh2, false);
        Kit.Sphere(new Vector3(2.4f, 0.6f, 17.9f), 1.2f, flesh2, true);
        // cables from the mass to the walls
        var cable = AnnexKit.Mat("cable_black.jpg");
        for (int i = 0; i < 6; i++)
        {
            float x = -7 + i * 2.8f;
            var c = Kit.Cylinder(new Vector3(x, 3.5f + (i % 2) * 1.2f, 19f), 0.06f, 6f, cable, false);
            c.Rotation = new Vector3(Mathf.DegToRad(80), 0, Mathf.DegToRad(i * 11 - 30));
        }
        // the valve hatch
        var hatch = Kit.Cylinder(Hatch, 0.75f, 0.25f, AnnexKit.Mat("dirtymetal.jpg"), false);
        hatch.Rotation = new Vector3(Mathf.DegToRad(90), 0, 0);
        Kit.Cylinder(Hatch + new Vector3(0, 0, -0.18f), 0.35f, 0.1f, AnnexKit.Mat("metal.jpg"), false).Rotation = new Vector3(Mathf.DegToRad(90), 0, 0);
        // chamber lights and the strobe array
        _lights.Add(Kit.Light(new Vector3(-5, H - 0.3f, 11), new Color(1f, 0.92f, 0.85f), 0.9f, 10));
        _lights.Add(Kit.Light(new Vector3(5, H - 0.3f, 11), new Color(1f, 0.92f, 0.85f), 0.9f, 10));
        _strobe = Kit.Light(new Vector3(0, H - 0.4f, 13), new Color(0.75f, 0.6f, 1f), 0f, 18);
        _murmur = Loop("SFX\\Radio\\static.ogg", Hatch, 6f, -14);
        AnnexEffects.CuredAll += () => _pull = 0;
    }

    const string DocText =
        "Item #: SCP-002\nObject Class: Euclid\n\n" +
        "Special Containment Procedures: SCP-002 is to remain connected to a suitable power supply at all times, " +
        "in order to keep it in a recharging state. In case of a power outage, the emergency X-ray and UV strobes " +
        "are to be fired in bursts until power is restored.\n\n" +
        "No personnel are to enter SCP-002 alone. Two persons of Level 3 clearance or higher must be present, and " +
        "the hatch is never to be opened.\n\n" +
        "Description: SCP-002 is a tumorous, fleshy mass about 60 cubic metres in volume, with a round valve hatch " +
        "leading to its inner chamber: a living room of furniture made from bone, skin and hair. Personnel who " +
        "enter alone are drawn to the hatch. They are later listed as missing, and a new item of furniture is " +
        "catalogued inside.\n\n" +
        "— SCP Foundation (original article: Unknown Author; illustration: CityToast; CC BY-SA 3.0)";

    bool InChamber(Vector3 local) => local.Z > CorrZ + 0.2f && local.Z < Depth && Mathf.Abs(local.X) < Width / 2;

    bool SomeoneElseInChamber()
    {
        foreach (var h in A.Humans)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && InChamber(L(h.GlobalPosition))) return true;
        return false;
    }

    public override void Tick(float ft)
    {
        var pl = PlayerLocal;
        bool near = DistTo(new Vector3(0, 1, 11)) < 25;
        if (!near && _vision < 0) return;

        // power flicker and strobe bursts
        _flickerTimer -= ft;
        if (_flickerTimer <= 0)
        {
            _flickerTimer = Rnd(4, 40);
            bool off = Rand(1, 6) == 1;
            foreach (var l in _lights) l.LightEnergy = off ? 0.05f : Rnd(0.75f, 1.05f);
        }
        _strobeTimer -= ft;
        if (_strobeTimer <= 0)
        {
            int ph = (int)(-_strobeTimer / 6f);
            _strobe.LightEnergy = ph % 2 == 0 ? 6f : 0f;
            if (ph == 0 && InChamber(pl)) Sfx.Play2D(Player, "SFX\\Door\\DoorSparks.ogg", 0.4f);
            if (-_strobeTimer > 70) { _strobeTimer = Rnd(70 * 15, 70 * 35); _strobe.LightEnergy = 0; }
        }

        if (_vision >= 0) { Vision(ft); return; }
        if (Player.KillTimer < 0) return;

        if (InChamber(pl) && !SomeoneElseInChamber())
        {
            float look = LookAt(Hatch);
            float gain = 0.12f;
            if (Player.EyesClosed) gain = -0.6f;
            else if (look < 0.35f) gain = -0.15f;
            _pull = Mathf.Clamp(_pull + gain * ft, 0, 100);
        }
        else _pull = Mathf.Max(0, _pull - 0.8f * ft);

        if (_murmur != null) _murmur.VolumeDb = Mathf.Lerp(-22, 2, _pull / 100f);
        if (_pull > 5)
        {
            float t = _pull / 100f;
            // the view drifts toward the hatch
            var to = W(Hatch) - Player.Camera.GlobalPosition;
            float want = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
            float cur = Player.YawDeg;
            Player.YawDeg = cur + Mathf.Wrap(want - cur, -180, 180) * 0.012f * t * ft;
            // steps slow and drag you in
            AnnexEffects.SpeedThisTick(Mathf.Lerp(1f, 0.35f, t));
            if (_pull > 35)
            {
                var dir = new Vector3(to.X, 0, to.Z).Normalized();
                Player.GlobalPosition += dir * 0.012f * t * ft;
            }
            if (_pull > 60) A.Ui.Tint(new Color(0.25f, 0.05f, 0.03f, (t - 0.6f) * 0.8f));
            if (Rand(1, 600) == 1) Say(_pull > 60 ? "You hear a television murmuring behind the hatch." : "Something about the hatch draws your attention.", 4);
        }
        if (DistTo(Hatch with { Y = pl.Y }) < 1.3f && InChamber(pl)) StartVision();
    }

    void StartVision()
    {
        _vision = 0; _visionT = 0;
        Player.Playable = false;
        Sfx.Play2D(Player, "SFX\\Door\\DoorOpen079.ogg", 0.7f);
    }

    static readonly string[] Lines =
    {
        "The hatch turns by itself. Warm air spills out.",
        "A living room. The carpet is soft, and coarse, like hair.",
        "A lamp of fingers. A sofa of stretched skin. A bookshelf of vertebrae.",
        "The television shows static. Someone is breathing in the armchair.",
        "There's an empty space by the wall, just your size.",
    };

    void Vision(float ft)
    {
        _visionT += ft;
        A.Ui.Fade = Mathf.Clamp(_visionT / 140f, 0, 0.92f);
        A.Ui.Tint(new Color(0.3f, 0.08f, 0.04f, 0.5f));
        int line = (int)(_visionT / 210f);
        if (line != _vision && line < Lines.Length) { _vision = line; A.Ui.Caption(Lines[line], 3.2f); }
        if (_visionT > 210f * Lines.Length)
        {
            _vision = -1; A.Ui.Fade = 0; _pull = 0;
            Player.Playable = true;
            Player.Kill(FurnitureMessage());
        }
    }

    static string FurnitureMessage()
    {
        string[] pieces = { "a footstool upholstered in tanned skin", "a floor lamp with a shade of woven hair", "a side table set on four femurs", "an armchair, its back still warm" };
        return "Subject D-9341 is listed as missing following unsupervised exposure to SCP-002. " +
               $"A new item of furniture was catalogued inside SCP-002: {pieces[Rng.Next(pieces.Length)]}.";
    }

    public override string Describe() => $"pull {_pull:0}";
}
