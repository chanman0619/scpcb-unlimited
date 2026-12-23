using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-109 "Infinite Canteen" (Proxtown). User-approved card 2026-12-22. LCZ Level 3, Non-Critical Storage Unit 7: shelves, the
/// canteen upright on its moulded pedestal, a memo banning "Chug!", an okra plant. It never empties. In the hand: a click is a
/// sip (stamina back, small wounds slowly close, illness eased but never cured), crouched it's poured out (a puddle for SCP-054
/// that draws SCP-075, a fire put out, SCP-107 filled). Too much too fast and it comes back up. Class-D may start chanting,
/// loudly. It doesn't flood anything.
/// </summary>
public sealed class Scp109 : AnnexModule
{
    public override string Number => "109";
    public override string Title => "Infinite Canteen";
    public override string ObjectClass => "Euclid";
    public override float Width => 7f;
    public override float Depth => 8f;
    public override int EntranceKey => 3;

    const float H = 3f;
    const string Temp = "canteen109";
    static readonly Vector3 PedAt = new(0, 0, 6.5f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    float _belly, _sick, _wet;        // each player's own
    float _chantT;

    public override (Vector3 eye, Vector3 at) Photo => (PedAt + new Vector3(-0.35f, 0, -1.15f), PedAt + new Vector3(0, 1.1f, 0));
    public override float? PhotoFov => 17;

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.2f), new Color(1f, 0.95f, 0.88f), 0.9f, 7);
        Kit.Light(new Vector3(0, H - 0.15f, 6f), new Color(1f, 0.97f, 0.92f), 1f, 7);
        // the moulded pedestal: a block with the canteen's shape sunk in the top
        Kit.Box(PedAt + new Vector3(0, 0.03f, 0), new Vector3(0.5f, 0.06f, 0.44f), AnnexModels12.Dark, 1f, true);
        Kit.Box(PedAt + new Vector3(0, 0.51f, 0), new Vector3(0.38f, 0.9f, 0.32f), AnnexMesh.Solid(new Color(0.45f, 0.45f, 0.42f), 0.95f), 1f, true);
        var mould = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.23f), 0.9f);
        Kit.Box(PedAt + new Vector3(0, 0.975f, 0), new Vector3(0.34f, 0.03f, 0.28f), mould, 1f, true);
        foreach (int s in new[] { -1, 1 }) { AnnexMesh.Box(Root, PedAt + new Vector3(s * 0.135f, 1.01f, 0), new Vector3(0.05f, 0.04f, 0.27f), mould); AnnexMesh.Box(Root, PedAt + new Vector3(0, 1.015f, s * 0.088f), new Vector3(0.22f, 0.05f, 0.09f), mould); }
        Turn(Item("SCP-109", Temp, PedAt + new Vector3(0, 1.0f, 0)), 0);
        WallMount(Kit.Plate("NON-CRITICAL STORAGE\nUNIT 7", new Vector3(0, 2.2f, Depth - 0.004f), 180, 0.8f, AnnexPlates.Style.White), "unit sign");
        WallMount(Kit.Plate("RETURN UPRIGHT\nCAP CLOSED", new Vector3(1.1f, 1.5f, Depth - 0.004f), 180, 0.42f, AnnexPlates.Style.Caution), "cap sign");

        foreach (float z in new[] { 3.0f, 5.3f }) { Model("shelf109", new Vector3(-hw + 0.24f, 0, z), -90, true); Model("shelf109", new Vector3(hw - 0.24f, 0, z), 90, true); Model("shelf109", new Vector3(-hw + 0.24f, 0, z + 1.02f), -90, true); Model("shelf109", new Vector3(hw - 0.24f, 0, z + 1.02f), 90, true); }
        Model("crate051", new Vector3(-2.2f, 0, 7.3f), 12, true); Model("crate051", new Vector3(2.4f, 0, 7.35f), -8, true);
        Model("desk", new Vector3(2.4f, 0, 1.0f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(2.4f, 0, 1.85f), 0, 1f, true);
        Model("okra109", new Vector3(2.95f, 0.765f, 0.95f), 20);
        Doc("Document SCP-109", DocText, new Vector3(2.1f, 0.79f, 1.1f));
        Doc("Memo: Conduct Around SCP-109", Memo, new Vector3(2.55f, 0.79f, 1.15f));

        PlayerController.SprintBlocks.Add(() => _sick > 0);
        AnnexEffects.Debuffs.Add(() => _sick > 0 ? ("nauseous", "Waterlogged", _sick > 70 * 25, -1) : null);
        AnnexEffects.CuredAll += () => { _sick = 0; _belly = 0; };
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != Temp) return false;
        Inv.SelectedItem = item;
        Say("The canteen sloshes, nearly full. Click to drink (hold to keep drinking), crouch and click to pour it out.", 4);
        return true;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Temp || _drinkT >= 0 || _pourT >= 0) return false;
        if (Player.Crouch) StartPour();
        else if (_sick > 0) Say("You can't face another mouthful.", 2);
        else _drinkT = 0;
        return true;
    }

    // user 2026-12-22 "give scp-109 a better drinking animation": the cork comes out, the canteen goes up to the mouth, three
    // swallows, and back down. Holding the button keeps drinking. Seconds, -1 = not; the view (AnnexHeldView) follows them.
    float _drinkT = -1, _pourT = -1;
    public const float CorkAt = 0.45f, SipAt = 1.2f, SipEnd = 2.05f, DrinkEnd = 3.1f, PourAt = 0.5f, PourEnd = 1.7f;

    /// <summary>One tick of drinking; true when a mouthful goes down. The joined player's own machine runs it too, for the view.</summary>
    public static bool DrinkStep(ref float t, float dt, bool more)
    {
        float was = t; t += dt;
        bool sip = was < SipAt && t >= SipAt;
        if (was < SipEnd && t >= SipEnd && more) t = SipAt - 0.05f;
        if (t >= DrinkEnd) t = -1;
        return sip;
    }

    void Drinking(float dt)
    {
        if (_drinkT < 0 && _pourT < 0) return;
        if (Player.KillTimer < 0 || Inv.InvOpen || Inv.SelectedItem?.Data.TempName != Temp) { _drinkT = _pourT = -1; return; }
        if (_pourT >= 0)
        {
            float was = _pourT; _pourT += dt;
            if (was < 0.15f && _pourT >= 0.15f) Cork();
            if (was < PourAt && _pourT >= PourAt) Pour();
            if (_pourT >= PourEnd) _pourT = -1;
            AnnexHeldView.Drive(Player, "pour", _pourT);
            return;
        }
        float t0 = _drinkT;
        if (DrinkStep(ref _drinkT, dt, Player.UseDown && _sick <= 0)) Sip();
        if (t0 < CorkAt && _drinkT >= CorkAt) Cork();
        AnnexHeldView.Drive(Player, "drink", _drinkT);
    }
    void Cork() { if (!Player.CantHear) Sound(AnnexMesh.AssetPath("cork109.wav"), PlayerLocal + Vector3.Up * 0.6f, 4, 0.6f); }

    void Sip()
    {
        Sound(AnnexMesh.AssetPath("gulp109.wav"), PlayerLocal + Vector3.Up * 0.6f, 5, 0.7f);
        Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 1.2f);
        _belly += 1;
        Player.Stamina = Mathf.Min(100, Player.Stamina + 35);
        _wet = Mathf.Min(_wet + 70 * 20, 70 * 60);
        if (Player.Infect > 1) Player.Infect = Mathf.Max(1, Player.Infect - 3);   // eased, never cured
        if (_belly < 4) Say("Cold, clean, a little metallic. You feel better.", 3);
        else if (_belly < 6) Say("You're full. There's a lot of it in there.", 3);
        else
        {
            _sick = 70 * 40; _belly = 3; _wet = 0;
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 14);
            if (!Player.CantHear) Sfx.Play2D(Root, $"SFX\\SCP\\294\\Retch{Rand(1, 2)}.ogg");   // (CB's own vomiting bleeds: far too much for water)
            Say("Too much, too fast. Your stomach turns over.", 4);
            if (Log) GD.Print("[109] too much");
        }
        Chant();
    }

    /// <summary>Class-D near enough to see it can't help themselves.</summary>
    void Chant()
    {
        if (_belly < 2 || _chantT > 0) return;
        var h = NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.KnockedOut <= 0 && n.Type == NpcHuman.Kind.ClassD && n.GlobalPosition.DistanceTo(Player.GlobalPosition) < 8 && AnnexWorld.Clear(A, n.GlobalPosition + Vector3.Down * 0.6f, Player.GlobalPosition + Vector3.Down * 0.6f)).OrderBy(n => n.GlobalPosition.DistanceTo(Player.GlobalPosition)).FirstOrDefault();
        if (h == null) return;
        _chantT = 70 * 25;
        SayNear(h, $"{h.DisplayName}: \"Chug! Chug! Chug! CHUG!\"", 4);
        NpcHuman.Noise(h.GlobalPosition, 18);
        Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 6);
        if (Log) GD.Print($"[109] {h.Name} chants");
    }

    void StartPour() => _pourT = 0;

    void Pour()
    {
        var eye = Player.Camera.GlobalPosition; var to = eye - Player.Camera.GlobalBasis.Z * 2.4f;
        var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(eye, to, 1));
        var at = hit.Count > 0 ? (Vector3)hit["position"] : to;
        at -= (at - eye).Normalized() * 0.1f;
        at.Y = AnnexWorld.Floor(A, at with { Y = Mathf.Min(at.Y, Player.GlobalPosition.Y) });
        Sound(AnnexMesh.AssetPath("pour109.wav"), L(at), 8, 0.8f);
        bool fire = AnnexFires.Near(at, 0.8f) != null;
        AnnexPour.Water(A, at, 0.6f);
        Say(fire ? "The water goes over the fire in one long pour, and it goes out." : "You tip it out. It pours for as long as you hold it. The canteen isn't any lighter.", 4);
        if (Log) GD.Print($"[109] poured at {L(at):0.0}, fires {AnnexFires.All.Count(f => !f.Out)}");
    }

    public override void Tick(float ft) => _chantT -= ft;

    public override void PlayerTick(float ft)
    {
        Drinking(ft / 70f);
        _sick = Mathf.Max(0, _sick - ft); _belly = Mathf.Max(0, _belly - ft / (70 * 14));
        if (_wet <= 0 || Player.KillTimer < 0) return;
        _wet -= ft;
        // small wounds close over a minute or so; it does nothing for a bad one
        if (Player.Injuries is > 0 and < 1.5f) Player.Injuries = Mathf.Max(0, Player.Injuries - ft * 0.00022f);
        if (Player.Infect > 1 && Player.Infect < 60) Player.Infect -= ft * 0.0016f;   // (CB's own rise is about 0.002 a tick)
    }

    public override string[] Afflictions => new[] { "_sick" };
    public override string[] PerPlayer => new[] { "_belly", "_sick", "_wet", "_drinkT", "_pourT" };
    public override string Describe() => $"belly {_belly:0.0} sick {_sick / 70:0} wet {_wet / 70:0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 109 {arg}: {s}");
        _tst++;
        var c = Facility.Items.First(i => i.Data.TempName == Temp);
        if (_tst == 1) { Inv.PickItem(c); UseItem(c); }
        switch (arg)
        {
            case "sip": if (_tst == 1) { Player.Stamina = 10; Player.Injuries = 0.5f; Player.Infect = 20; } if (_tst == 2) HeldClick(c); if (_tst is 5 or 12) P($"stamina {Player.Stamina:0} injuries {Player.Injuries:0.000} infect {Player.Infect:0.0} still have it {Inv.Slots.Contains(c)}"); break;
            case "chug":
                if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.7f, 3)), Mathf.DegToRad(RootYawDeg + 180)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(1.2f, 0, 4.4f), 0, "D-1090"); }
                if (_tst == 6) PlayerController.TestHold = true; if (_tst == 18) PlayerController.TestHold = false; if (_tst == 18) P($"sick {_sick / 70:0} blur {Drinks.BlurTimer:0} chanted {_chantT > 0} sprint blocked {PlayerController.SprintBlocks.Any(b => b())}"); break;
            case "pour":
                if (_tst == 1) { Player.Teleport(W(new Vector3(0, 0.7f, 3)), Mathf.DegToRad(RootYawDeg)); Player.PitchDeg = 45; AnnexFires.Start(A, W(new Vector3(0, 0, 1.8f)), 0.4f, 60, "test"); }
                if (_tst == 3) { P($"fires {AnnexFires.All.Count(f => !f.Out)}"); StartPour(); }
                if (_tst == 6) P($"fires {AnnexFires.All.Count(f => !f.Out)} water {AnnexWater.Spots.Count}");
                break;
            case "hold": break;
        }
    }

    const string DocText = @"Item #: SCP-109

Object Class: Euclid (raised from Safe)

Special Containment Procedures: SCP-109 is kept in Non-Critical Storage Unit 7 and needs no active monitoring. It is only to be removed for transport to a research area, by staff of Level 3 or above. It is to be put back upright on its moulded pedestal with the cap firmly closed.

Description: SCP-109 is a United States Army canteen from about 1899, tin, in a heavy cotton cover with a black leather strap. When opened it is nearly full of water. However much is taken out, it stays nearly full, and its weight stays at 3.16 kg.

The water is faintly blue-grey and always 19 °C. It contains a little tin. People who drink it say it is very good. In tests it has helped the sick and the injured along, though it has cured nothing that would not have got better by itself.

Addendum 109-2: Dr. ████████ may use SCP-109 to water the okra plant in the office on Fridays.";

    const string Memo = @"MEMO
From: Dr. Klein
To: All guards, Light Containment

It has come to my attention that new Class-D are being dared to finish the canteen.

Nobody is going to finish the canteen. It is bottomless. That is the entire point of it. What happens is that they are sick, on my floor, and then somebody dares the next one.

Guards will discourage this.

Guards will ALSO not stand in a ring chanting ""Chug!"". You know who you are. It is unprofessional, and it can be heard from the checkpoint.";
}
