using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-113 "The Gender-Switcher" (kabu, rewritten by Robin Sure and thedeadlymoose; photograph "2010 - red jasper" by
/// Doronenko, CC BY-SA 3.0). User-approved card 2026-12-22. An LCZ Level 2 storage lab: a polished red stone in a drawer case,
/// lab gloves that make it safe, a bed for observation, the exposure log. Held in a bare hand it bonds and burns, twenty
/// seconds of nausea, blur and slow steps that can kill somebody already badly hurt, and then the body has changed from one
/// sex to the other (the two bodies of the co-op customizer; the other players see it). Guards who were after them don't know
/// the face until they see it do wrong; SCP-054 takes them as they now are. Again too soon and it can go badly, more likely
/// each time.
/// </summary>
public sealed class Scp113 : AnnexModule
{
    public override string Number => "113";
    public override string Title => "The Gender-Switcher";
    public override string ObjectClass => "Safe";
    public override float Width => 7.6f;
    public override float Depth => 9f;
    public override int EntranceKey => 2;

    const float H = 3f, Lasts = 20, Soon = 600;            // seconds: the change; how long until another is safe
    const string Temp = "stone113";
    static readonly Vector3 CaseAt = new(0, 0, 7.9f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>This player's body is the other of the two they started with.</summary>
    public static bool Switched;
    public static float T = -1, Since = 9999, Burn;        // seconds: into a change (-1 none), since the last one, the burnt hand
    public static int Count;                               // changes close together
    static readonly Dictionary<int, string> _looks = new(); // co-op: the look given out for each slot after a change
    public static void ResetStatics() { Switched = false; T = -1; Since = 9999; Burn = 0; Count = 0; _looks.Clear(); }
    readonly Dictionary<NpcHuman, float> _npc = new();
    bool _held;                                            // per player: had it in a bare hand last tick
    double? _roll;                                         // tests

    public override (Vector3 eye, Vector3 at) Photo => (CaseAt + new Vector3(0.05f, 0, -1.0f), CaseAt + new Vector3(0.145f, 0.91f, -0.33f));
    public override float? PhotoFov => 14;

    /// <summary>The player's body as others see it now.</summary>
    public static bool IsFemale(PlayerController? p)
    {
        if (p == null) return false;
        if (Players.Multi && CoopNet.I is { } net) return net.LookOf(p.Slot).Female;
        using (Players.FocusOn(p)) return Switched;
    }

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(0.97f, 0.99f, 1f), 0.9f, 7);
        Kit.Light(new Vector3(0, H - 0.15f, 6.6f), new Color(0.97f, 0.99f, 1f), 1.1f, 7);
        // the case, one drawer out with the stone on its lining
        Model("drawers113", CaseAt, 0, true);
        Kit.Collider(CaseAt + new Vector3(0.145f, 0.87f, -0.31f), new Vector3(0.24f, 0.04f, 0.2f));   // the open drawer's bottom
        Item("SCP-113", Temp, CaseAt + new Vector3(0.145f, 0.9f, -0.33f));
        WallMount(Kit.Plate("SCP-113\nGLOVES. ALWAYS.", new Vector3(0, 1.75f, Depth - 0.004f), 180, 0.55f, AnnexPlates.Style.Danger), "gloves sign");
        // a work bench with the gloves
        Model("desk", new Vector3(-1.5f, 0, 7.95f), 0, true);
        Item("Insulated Gloves", AnnexGloves.Temp, new Vector3(-1.35f, 0.79f, 7.85f));
        var lamp = new Vector3(-1.95f, 0.77f, 8.1f);
        AnnexMesh.Cyl(Root, lamp + new Vector3(0, 0.012f, 0), 0.075f, 0.024f, AnnexModels12.Dark); AnnexMesh.Tube(Root, new[] { lamp + new Vector3(0, 0.02f, 0), lamp + new Vector3(0.02f, 0.26f, 0.02f), lamp + new Vector3(0.16f, 0.4f, -0.08f) }, _ => 0.008f, AnnexModels12.Steel, 16, 8);
        AnnexMesh.Cyl(Root, lamp + new Vector3(0.18f, 0.385f, -0.1f), 0.06f, 0.07f, AnnexModels12.Dark, new Vector3(18, 0, 0), 20, 0.03f);
        // the observation bed behind a half screen, with its monitor and chair
        Model("bed", new Vector3(hw - 0.75f, 0, 5.2f), 0, true);
        Model("monitor041", new Vector3(hw - 0.45f, 0, 6.75f), -35, true);
        var frame = AnnexModels12.Steel; var cloth = AnnexMesh.Solid(new Color(0.62f, 0.72f, 0.7f), 0.95f);
        for (int i = 0; i < 3; i++)
        {
            float z = 4.35f + i * 0.72f, x = hw - 1.75f + (i % 2) * 0.1f; var yaw = i % 2 == 0 ? 8f : -8f;
            Kit.Box(new Vector3(x, 0.98f, z), new Vector3(0.012f, 1.5f, 0.66f), cloth, 1f, false, null, yaw);
            foreach (float e in new[] { -0.345f, 0.345f }) Kit.Box(new Vector3(x, 0.89f, z + e), new Vector3(0.025f, 1.74f, 0.022f), frame, 1f, false);
        }
        Kit.Volume(new Vector3(hw - 1.7f, 0.9f, 5.07f), new Vector3(0.14f, 1.8f, 2.16f));
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.15f, 0, 3.7f), 160, 1f, true);
        // shelves of sealed sample boxes, a filing cabinet, the log
        Model("shelf109", new Vector3(-hw + 0.24f, 0, 4.9f), -90, true); Model("shelf109", new Vector3(-hw + 0.24f, 0, 5.92f), -90, true);
        Model("sink103", new Vector3(1.75f, 0, Depth - 0.001f), 0); Kit.Volume(new Vector3(1.75f, 0.75f, Depth - 0.24f), new Vector3(0.7f, 0.3f, 0.46f));
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-1.4f, 0, 7.1f), 200, 1f, true);
        Model("cabinet041", new Vector3(-hw + 0.4f, 0, 3.2f), 90, true);
        Model("desk", new Vector3(-hw + 1.3f, 0, 1.0f), 180, true);
        Doc("Document SCP-113", DocText, new Vector3(-hw + 1.05f, 0.79f, 1.05f));
        Doc("SCP-113 Exposure Log", LogText, new Vector3(-hw + 1.6f, 0.79f, 1.0f));

        PlayerController.SprintBlocks.Add(() => T >= 0);
        AnnexEffects.Debuffs.Add(() => T >= 0 ? ("nauseous", "Changing", true, -1) : Burn > 0 ? ("burnt", "Burnt hand", false, -1) : null);
        AnnexEffects.CuredAll += () => { Burn = 0; Count = 0; };
    }

    // ---------------------------------------------------------------- the player

    ItemNode? Stone() => Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp);

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f;
        Since += dt; Burn = Mathf.Max(0, Burn - dt);
        if (Player.NewFace && Time.GetTicksMsec() - NpcHuman.PlayerLastAttackMs < 1000) Player.NewFace = false;
        CoopLook();
        if (Player.KillTimer < 0) { T = -1; _held = false; return; }
        var st = Stone();
        bool bare = st != null && !AnnexGloves.On(Player, Inv);
        if (T >= 0) { Changing(dt); _held = bare; return; }
        if (bare && !_held) { if (Since > 60) Bond(); else Say("The stone is warm in your hand. It does nothing. Not yet.", 4); }
        _held = bare;
    }

    void Bond()
    {
        T = 0; Burn = 240;
        Player.Injuries += 0.35f;
        Player.HurtBy(DeathKind.Default, Player.GlobalPosition);
        Sfx.Play2D(Root, "SFX\\Character\\D9341\\Damage4.ogg", 0.8f);
        Say("It sticks. The stone bonds to your palm with a hiss of skin, and it won't come off.", 6);
        if (Log) GD.Print($"[113] bonds to player {Player.Slot} injuries {Player.Injuries:0.0} since {Since:0} count {Count}");
    }

    void Changing(float dt)
    {
        float t0 = T; T += dt;
        // it can't be put down until it has finished
        if (Stone() == null && Inv.WorldItems.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == Temp && !i.Data.Picked) is { } loose && loose.GlobalPosition.DistanceTo(Player.GlobalPosition) < 4 && Inv.Slots.Any(s => s == null)) Inv.PickItem(loose);
        AnnexEffects.SpeedThisTick(0.5f);
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 2);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 0.3f + T / Lasts * 0.7f);
        if (t0 < 4 && T >= 4) { Say("Your stomach turns over. Pins and needles, everywhere.", 5); if (!Player.CantHear) Sfx.Play2D(Root, $"SFX\\SCP\\294\\Retch{Rand(1, 2)}.ogg"); }
        if (t0 < 12 && T >= 12) { Say("Every nerve you have is ringing. Nothing sits where it did.", 6); if (!Player.CantHear) Sfx.Play2D(Root, "SFX\\Character\\D9341\\breath3.ogg", 0.7f); }
        if (T < Lasts) return;
        T = -1; Since = 0;
        bool soon = Count > 0;
        float bad = soon ? Mathf.Min(0.95f, 0.25f * Mathf.Pow(2, Count - 1)) : 0;
        Count++;
        if (Player.Injuries >= 3.2f || Player.Bloodloss >= 60)
        {
            if (Log) GD.Print("[113] shock");
            Player.KillAs(DeathKind.Default, null, "Subject D-9341 died of shock during exposure to SCP-113. The subject was already badly hurt. SCP-113 has been returned to its drawer, with tongs."); return;
        }
        if ((_roll ?? Rng.NextDouble()) < bad)
        {
            Player.Injuries += 3.4f; Player.Bloodloss = Mathf.Max(Player.Bloodloss, 45);
            Player.DeathMsg = "Subject D-9341 died of internal injuries after repeated exposure to SCP-113 in a short time. The exposure log had recommended against it.";
            Say("Something goes wrong on the way. Something inside you has been put back broken. The stone drops loose.", 7);
            if (Log) GD.Print($"[113] went wrong (chance {bad:0.00})");
            return;
        }
        Switched = !Switched;
        Player.NewFace = true; NpcHuman.PlayerHostile = 0;
        Say($"It stops. The stone comes away. Your hands, when you look at them, are a {(IsFemaleNow() ? "woman's" : "man's")} hands, and they're yours.", 7);
        if (Log) GD.Print($"[113] player {Player.Slot} switched: {Switched} (chance of failure was {bad:0.00})");
    }

    bool IsFemaleNow() => Players.Multi && CoopNet.I is { } n ? !n.LookOf(Player.Slot).Female : Switched;

    /// <summary>Co-op: the look everybody has for this player follows the change (again after a reload or a rejoin).</summary>
    void CoopLook()
    {
        if (!Players.Multi || CoopNet.I is not { } net) return;
        int slot = Player.Slot; string now = net.LookOf(slot).ToString();
        bool applied = _looks.TryGetValue(slot, out var given) && given == now;
        if (Switched == applied) return;
        var look = net.LookOf(slot); look = look with { Female = !look.Female };
        if (Switched) _looks[slot] = look.ToString(); else _looks.Remove(slot);
        net.ChangeLook(slot, look.ToString());
    }

    // ---------------------------------------------------------------- in the hand; on someone else

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != Temp) return false;
        if (!AnnexGloves.On(Player, Inv) && T < 0 && Since > 60) { Inv.SelectedItem = null; Bond(); return true; }
        Inv.SelectedItem = item;
        Say(T >= 0 ? "It won't come off." : "A small polished red stone. Even through the glove it's warm. Click on somebody to press it into their hand.", 4);
        return true;
    }

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Temp || T >= 0) return false;
        var c = Player.Camera; NpcHuman? who = null; float bd = 2f;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Visible || _npc.ContainsKey(h)) continue;
            var d = h.GlobalPosition + Vector3.Up * 0.3f - c.GlobalPosition;
            if (d.Length() < bd && (-c.GlobalBasis.Z).Dot(d.Normalized()) > 0.85f) { bd = d.Length(); who = h; }
        }
        if (who == null) return false;
        Expose(who);
        return true;
    }

    void Expose(NpcHuman h)
    {
        _npc[h] = 0; h.Hurt(8); h.Fear = 100;
        SayNear(h, $"{h.DisplayName} snatches the hand back, but the stone has already done what it does.", 5);
        if (Log) GD.Print($"[113] exposes {h.Name}");
    }

    public override void Tick(float ft)
    {
        foreach (var h in _npc.Keys.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead) { _npc.Remove(h); continue; }
            float t = _npc[h] += ft / 70f;
            h.Stamina = 0;
            if (t < Lasts) continue;
            _npc.Remove(h);
            if (h.Health < 30) { SayNear(h, $"{h.DisplayName}'s knees go. The shock was too much.", 5); h.Hurt(100); continue; }
            bool ok = h.SwitchSex();
            SayNear(h, ok ? $"{h.DisplayName} straightens up slowly, someone else to look at, and touches their own face." : $"{h.DisplayName} straightens up slowly under the uniform, and says nothing about it.", 5);
            if (Log) GD.Print($"[113] {h.Name} switched, model changed {ok}, skin {h.Skin}");
        }
    }

    public override string[] Afflictions => new[] { "Switched", "T", "Since", "Burn", "Count" };
    public override string[] PerPlayer => new[] { "Switched", "T", "Since", "Burn", "Count", "_held" };
    public override string Describe() => $"switched {Switched} t {T:0.0} since {Since:0} count {Count} new face {Player.NewFace}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 113 {arg}: {s}");
        _tst++;
        var st = Facility.Items.First(i => i.Data.TempName == Temp);
        switch (arg)
        {
            case "gloves": if (_tst == 1) { Inv.PickItem(Facility.Items.First(i => i.Data.TempName == AnnexGloves.Temp)); Inv.PickItem(st); } if (_tst == 4) { P(Describe()); _tst = 99; } break;
            case "hold": if (_tst == 1) { Inv.PickItem(Facility.Items.First(i => i.Data.TempName == AnnexGloves.Temp)); Inv.PickItem(st); } if (_tst == 3) Inv.SelectedItem = st; break;
            case "bare":
                if (_tst == 1) { NpcHuman.PlayerHostile = 9999; Inv.PickItem(st); }
                if (_tst == 6) { Inv.DropItem(st); }
                if (_tst is 5 or 8 or 24) P($"{Describe()} have it {Inv.Slots.Contains(st)} female {IsFemale(Player)} hostile {NpcHuman.PlayerHostile:0} disguised {NpcHuman.PlayerDisguised} injuries {Player.Injuries:0.00}");
                if (_tst == 25) { NpcHuman.PlayerLastAttackMs = Time.GetTicksMsec(); }
                if (_tst == 26) P($"after an attack: {Describe()}"); break;
            case "bad": if (_tst == 1) { Count = 1; _roll = 0.2; Since = 100; Inv.PickItem(st); T = 18; } if (_tst == 6) P($"{Describe()} injuries {Player.Injuries:0.0} dead {Player.KillTimer < 0}"); break;
            case "shock": if (_tst == 1) { Player.Injuries = 3.4f; Inv.PickItem(st); } if (_tst == 2) T = 18; if (_tst == 6) P($"dead {Player.KillTimer < 0}"); break;
            case "npc": if (_tst == 1) { _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 4), 0, "D-1130"); Expose(_tn); } if (_tst is 3 or 23) P($"npc hp {_tn!.Health:0} type {_tn.Type} skin '{_tn.Skin}'"); break;
        }
    }

    const string DocText = @"Item #: SCP-113

Object Class: Safe

Special Containment Procedures: SCP-113 is kept in standard storage. It may be handled with laboratory gloves. No living thing is to be exposed to it without approval. Anyone exposed is to be kept under observation for seven days.

Description: SCP-113 looks like a small, polished piece of red jasper. It isn't jasper.

When it touches bare skin, it changes the sex of whoever it touches, down to the cells. This happens in stages. It bonds to the skin at once, with a mild burn, and cannot be taken off. Nausea and a stinging of the whole body follow. Then the body changes; the last part is described as extremely painful, and people in poor health may die of shock. It then lets go.

The change is permanent. Who a person is does not change. For some people the result has been distressing. For others it has been a great relief.

It can be used again after about a minute. This is not advised: about one second exposure in four goes wrong, with severe injury, and the risk rises steeply with every one after that. Leaving a long time between exposures brings it down.";

    const string LogText = @"SCP-113 EXPOSURE LOG

1. D-1130, male. Bare hand. Mild burn. Change complete. Now female. Asked for a mirror, then for some time alone.

2. D-1130, second exposure, five minutes later, at the subject's own request. Went wrong. Did not survive.

3. D-2771, female. Bare hand. Change complete. Now male. Asked us, very politely, whether there was any way we could be made to keep it like this. There is nothing to keep. It lasts.

4. D-0918, male, recovering from a gunshot wound. Died of shock at nineteen seconds.

Note: the guards on the door did not recognise D-2771 on the way out and asked for a name three times. Badge photographs are to be retaken the same day.";
}
