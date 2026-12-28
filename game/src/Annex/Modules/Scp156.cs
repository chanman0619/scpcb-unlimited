using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-156 "Reanimating Pomegranate" (Oresthin). User-approved card 2026-12-22. LCZ Level 3, refrigerated Storage Unit 19c: a bowl that always
/// holds 181 arils. Eat one and you're dead for half a minute or more: SCPs and guards lose interest. Then you wake as you were. Each one
/// is a longer sleep and worse nerves; the tenth is the last. SCP-049 knows a corpse, and isn't fooled for long.
/// </summary>
public sealed class Scp156 : AnnexModule
{
    public override string Number => "156";
    public override string Title => "Reanimating Pomegranate";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.8f;
    public override float Depth => 10.6f;
    public override int EntranceKey => 3;   // the article: consumption needs Level 3 approval; the card says Level 3

    public const string Temp = "seeds156"; const float H = 3f, Z1 = 5.6f, Fall = 1.6f, Doctor = 10; const int BagOf = 5, Last = 10;
    static readonly Vector3 Table = new(0, 0, 8.7f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    readonly Dictionary<ulong, float> _npc = new();
    // each player's own: the time to the fall, the time left dead, how many eaten, how bad the nerves are, and the health they went down with
    float _fall = -1, _dead = -1, _hurt, _blood, _nerve, _cue = 20, _doc; int _eaten; bool _down;
    public override string[] Afflictions => new[] { "_dead", "_eaten", "_nerve", "_hurt", "_blood" };
    public override string[] PerPlayer => new[] { "_fall", "_dead", "_hurt", "_blood", "_nerve", "_cue", "_doc", "_eaten", "_down" };
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.12f, 0.02f, 7.75f), new Vector3(0, 0.93f, 8.7f));
    public override float? PhotoFov => 40;
    public static void RegisterItems() => ItemTemplates.Register("SCP-156 Arils", Temp, "annexgen:bag156", "annexgen:icon:bag156", "", 1f / Units.BlitzToMeters).Snd(1);

    public override void Build()
    {
        float hw = Width / 2; var tile = AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.82f, 0.8f)); var cold = AnnexKit.Mat("metalpanels.jpg", new Color(0.86f, 0.9f, 0.94f));
        Shell(AnnexKit.Mat("tilefloor.jpg"), tile, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, cold, new AnnexKit.Hole(hw - 1.7f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 0.3f, 2.4f, 0.95f, 2.1f, true));
        Door(new Vector3(-1.7f, 0, Z1), 0, 3);
        foreach (var (x, z) in new[] { (-1.7f, 1.7f), (1.8f, 2.4f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(1f, 0.93f, 0.82f), 1.6f, 6.5f);
        Kit.Light(new Vector3(0, H - 0.12f, 8.2f), new Color(0.82f, 0.92f, 1f), 2.4f, 7f);
        // the recovery room: two beds, two people who are due back
        foreach (var (x, z, n) in new[] { (hw - 0.62f, 1.75f, 0), (hw - 0.62f, 3.85f, 1) })
        {
            Model("patient156", new Vector3(x, 0, z), 90 + 180, true); int k = n;
            ClickBox(new Vector3(x, 0.75f, z), new Vector3(0.6f, 0.3f, 0.4f), 2.1f, () => Say(k == 0 ? "No pulse. Cold hands. The chart at the foot of the bed says: DO NOT MOVE. DUE BACK 16:10." : "The sheet doesn't rise or fall. Somebody has written \"asleep\" on the chart, crossed it out, and written it again.", 6));
        }
        Model("desk", new Vector3(-hw + 0.55f, 0, 2.1f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 2.1f), 86, 1f, true);
        Turn(Doc("Document SCP-156", DocText, new Vector3(-hw + 0.62f, 0.79f, 2.3f)), 84); Turn(Doc("Recovery Chart 156", Chart, new Vector3(-hw + 0.6f, 0.79f, 2.66f)), 97);
        WallMount(Model("calendar156", new Vector3(-hw + 0.004f, 1.62f, 2.1f), -90), "156 calendar");
        ClickBox(new Vector3(-hw + 0.08f, 1.62f, 2.1f), new Vector3(0.08f, 0.3f, 0.24f), 2.2f, () => Say("Two days are ringed in red. The 21st of March, and the 21st of September. Under the second, in small letters: she goes down.", 6));
        WallMount(Kit.Plate("COUNT THEM.\nTHERE ARE 181.\nIF THERE AREN'T, COUNT AGAIN.", new Vector3(1.5f, 2.45f, Z1 - WallT / 2 - 0.014f), 180, 0.95f, AnnexPlates.Style.White), "156 count");
        WallMount(Kit.Plate("STORAGE UNIT 19c    4 C\nKEEP THIS DOOR SHUT", new Vector3(-0.3f, 1.65f, Z1 - WallT / 2 - 0.014f), 180, 0.62f, AnnexPlates.Style.Steel), "156 cold");
        CamFeed(new Vector3(hw - 0.45f, H + CamFlush, Depth - 0.6f), 45, 26, 0, new Vector3(-hw + 0.4f, 0.78f, 1.7f), 90);
        Model("nightstand122", new Vector3(hw - 0.3f, 0, 2.52f), 90, true); Model("drip129", new Vector3(hw - 0.4f, 0, 3.12f), 60); Model("cabinet129", new Vector3(-hw + 0.005f, 1.45f, 3.8f), -90); Model("sink103", new Vector3(-hw + 0.001f, 0, 4.7f), -90); Model("bin125", new Vector3(-hw + 0.3f, 0, 3.4f), 0, true);
        Model("stool121", new Vector3(0.95f, 0, 7.9f), 0, true); Model("trolley150", new Vector3(hw - 0.5f, 0, 6.9f), 90, true); Model("cart101", new Vector3(-hw + 0.6f, 0, 7.3f), -90, true);
        // the cold room
        Model("table156", Table, 0, true); Model("bowl156", Table + new Vector3(0, 0.862f, 0), 0); ClickBox(Table + new Vector3(0, 0.95f, 0), new Vector3(0.24f, 0.14f, 0.24f), 2.1f, Bowl);
        Model("shelf109", new Vector3(-2.7f, 0, Depth - 0.24f), 0, true); Model("shelf109", new Vector3(2.7f, 0, Depth - 0.24f), 0, true); WallMount(Model("chiller156", new Vector3(0, 2.45f, Depth - 0.004f), 0), "156 chiller");
        _hum = Loop("SFX\\Ambient\\Room ambience\\fuelpump.ogg", new Vector3(0, 2.4f, Depth - 0.4f), 6, HumDb);
        AnnexEffects.CuredAll += () => { if (_nerve > 0) Say("The dogs stop, a long way off. You hadn't noticed how long you'd been listening to them.", 6); _nerve = 0; };   // (how many you've had can't be cured)
        AnnexEffects.Debuffs.Add(() => _dead >= 0 || _nerve < 2.5f ? null : ("unnerved", _nerve > 6 ? "One foot in the grave" : "Something howling", _nerve > 6, _nerve / Last));
    }
    const float HumDb = -20; AudioStreamPlayer3D? _hum; Heard? _hh;

    // ---------------------------------------------------------------- the bowl, and eating

    void Bowl()
    {
        var bag = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp);
        if (bag != null) { if (bag.Data.State >= BagOf) { Say("Your bag is full. There are 181 in the bowl. You counted.", 4); return; } bag.Data.State = BagOf; Sound("SFX\\Interact\\PickItem1.ogg", Table + Vector3.Up, 5); Say("You fill the bag again. The bowl is no emptier.", 4); return; }
        if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; }
        var it = Item("SCP-156 Arils", Temp, PlayerLocal + Vector3.Up * 0.3f); it.Data.State = BagOf; Inv.PickItem(it); Say("Five, in a specimen bag. Dark red, and colder than the room. The bowl still holds 181.", 5);
    }
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName != Temp) return false; if (_fall >= 0 || _dead >= 0) return true; if (it.Data.State <= 0) it.Data.State = BagOf;
        if (Offered() is { } h) { if (Feed(h)) Spend(it); return true; }
        Spend(it); _fall = Fall; _eaten++; Sfx.Play2D(Player, AnnexMesh.AssetPath("body_swallow.wav"), 0.8f); Say(_eaten == Last ? "Sweet. You know the way by now." : _eaten == 1 ? "It bursts between your teeth. Sweet, and then very cold." : "Sweet, and then cold. A little colder than the last one.", 3);
        if (Log) GD.Print($"[156] eaten {_eaten}"); return true;
    }
    void Spend(ItemNode it) { if (--it.Data.State <= 0) Inv.RemoveItem(it); }
    NpcHuman? Offered()
    {
        var eye = Player.Camera.GlobalPosition; var look = -Player.Camera.GlobalBasis.Z;
        return NpcHuman.All.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && h.KnockedOut <= 0 && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2 && look.Dot((h.GlobalPosition + Vector3.Up * 0.75f - eye).Normalized()) > 0.9f);
    }
    bool Feed(NpcHuman h)
    {
        if (ScpAttack.NumberOf(h) != null) { Say("You think better of it.", 3); return false; }
        if (h.Role == HumanRole.Guard) { Say("The guard looks at what's in your hand, and then at you.", 4); return false; }
        ulong id = h.GetInstanceId(); int n = _npc.Keys.Count; _npc[id] = 45; h.KnockOut(); h.KnockedOut = 70 * 45; h.Fear = 0; Say($"{Up(h.Described)} eats it, says it's sweet, and falls down dead. Give it a minute.", 6); if (Log) GD.Print($"[156] {h.DisplayName} fed ({n})"); return true;
    }
    static string Up(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s[1..] : s;

    // ---------------------------------------------------------------- dead, and back

    float Sleep => Mathf.Min(60, 27 + _eaten * 3.3f);
    void Drop()
    {
        if (_eaten >= Last) { Player.PlayingDead = false; Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 was found with red juice on his lips and was put to bed in the usual way. He was due back at 16:10. He is not expected.\""); return; }
        _hurt = Player.Injuries; _blood = Player.Bloodloss; _dead = Sleep; _doc = 0; Under(); Sfx.Play3D(Player, "SFX\\General\\BodyFall.ogg", 8); Fx("vision", Player.Slot, Mathf.Max(4, _dead - 7), _eaten); if (Log) GD.Print($"[156] dead for {_dead:0}s");
    }
    /// <summary>Lying there, dead to look at. (Again after a load, or if something stood them up.)</summary>
    void Under() { _down = true; Player.PlayingDead = true; Player.Playable = false; Player.LiePitch = 1.5f; Player.Lying = true; Inv.SelectedItem = null; }
    void Wake()
    {
        _dead = -1; _down = false; Player.PlayingDead = false; Player.Lying = false; Player.Playable = true; Player.Injuries = _hurt; Player.Bloodloss = _blood; Player.BlinkTimer = Player.BlinkFreq; A.Ui.Fade = 0; Fx("wake", Player.Slot); _nerve = _eaten; _cue = 25; Player.CameraShake = 3; Sfx.Play3D(Player, AnnexMesh.AssetPath("gasp156.wav"), 7);
        Say(_eaten switch { 1 => "You sit up. Your mouth tastes of iron. You were dead, and now you aren't, and there's a corridor.", < 4 => "You sit up. It took longer that time. He was closer.", < 7 => "You sit up. Something is howling, and goes on for a moment after you've opened your eyes.", 7 or 8 => "You sit up. He'd put out his hand.", _ => "You sit up. He told you his name. You'd rather not have heard it. Once more, and you won't be coming back." }, 8); if (Log) GD.Print($"[156] awake, eaten {_eaten}");
    }
    public override void AfflictionsRestored() { if (_dead >= 0) Under(); }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return;
        if (Player.KillTimer < 0) { if (_down) { _down = false; Player.PlayingDead = false; Player.Lying = false; } _fall = _dead = -1; _eaten = 0; _nerve = 0; return; }
        if (_fall >= 0) { _fall -= dt; A.Ui.Vignette(Colors.Black, 1 - _fall / Fall); AnnexEffects.SpeedThisTick(0.4f); if (_fall < 0) Drop(); return; }
        if (_dead >= 0)
        {
            _dead -= dt; if (!_down || !Player.PlayingDead) Under(); Player.Injuries = _hurt; Player.Bloodloss = _blood; Player.CameraShake = 0; float since = Sleep - _dead; A.Ui.Fade = since < 2.2f ? since / 2.2f : _dead < 1.6f ? Mathf.Clamp(_dead / 1.6f, 0, 1) : 1;
            Physician(dt); if (_dead < 0 && _down) Wake(); return;
        }
        if (_nerve <= 0) return; _nerve = Mathf.Max(0, _nerve - dt / 240); if (_nerve < 2.5f) return; float bad = Mathf.Clamp((_nerve - 2) / 7, 0, 1); Player.Sanity = Mathf.Min(Player.Sanity, -520 * bad);
        A.Ui.Vines(0.1f + 0.35f * bad); if ((_cue -= dt) > 0) return; _cue = Mathf.Lerp(55, 16, bad) * Rnd(0.7f, 1.3f); if (!Player.CantHear) Sfx.Play2D(Player, AnnexMesh.AssetPath($"howl156_{Rng.Next(2)}.wav"), 0.25f + 0.45f * bad);
    }
    /// <summary>SCP-049 leaves a body alone until he's had a proper look at it: ten seconds beside it, and he isn't fooled.</summary>
    void Physician(float dt)
    {
        if (Game.Events.EventSystem.Current?.Scp049 is not { } d || !GodotObject.IsInstanceValid(d) || !d.Visible || d.GlobalPosition.DistanceTo(Player.GlobalPosition) > 5 || !AnnexWorld.Clear(A, d.GlobalPosition + Vector3.Up * 0.5f, Player.GlobalPosition)) { _doc = Mathf.Max(0, _doc - dt); return; }
        _doc += dt; if (_doc < Doctor) return; _down = false; _dead = -1; Player.PlayingDead = false; Player.Lying = false; A.Ui.Fade = 0; Fx("wake", Player.Slot); if (Log) GD.Print("[156] 049 isn't fooled");
        Player.KillAs(DeathKind.Touch, d.GlobalPosition, "\"SCP-049 was observed kneeling beside Subject D-9341, who had no pulse. SCP-049 is recorded as saying: 'No, no. That is not how it looks.' Subject D-9341 has been reclassified as an instance of SCP-049-2.\"");
    }
    public override void PlayFx(string fx, float[] a) 
    {
        if (Players.Local is not { } me || me.Slot != (int)a[0]) return;   // (a joined player's own machine lays them down and gets them up)
        if (fx == "vision") { me.PlayingDead = true; me.LiePitch = 1.5f; me.Lying = true; AnnexVision.Show(A, me, a[1], (int)a[2]); } else if (fx == "wake") { me.PlayingDead = false; me.Lying = false; AnnexVision.Close(); }
    }

    void People(float dt)
    {
        foreach (var id in _npc.Keys.ToList())
        {
            if (GodotObject.InstanceFromId(id) is not NpcHuman h || !GodotObject.IsInstanceValid(h) || h.IsDead) { _npc.Remove(id); continue; }
            if ((_npc[id] -= dt) > 0) continue; _npc.Remove(id); h.Health = Mathf.Max(h.Health, 70); Sfx.Play3D(h, AnnexMesh.AssetPath("gasp156.wav"), 7); SayNear(h, $"{Up(h.Described)} sits up, breathes in, and asks what day it is.", 5, 5);
        }
        foreach (var p in Players.All) if (Players.Multi && p.PlayingDead && p.KillTimer >= 0) foreach (var q in Players.All) if (q != p && q.KillTimer >= 0 && !q.PlayingDead && q.GlobalPosition.DistanceTo(p.GlobalPosition) < 1.6f && _told.Add((p.Slot, q.Slot))) using (Players.FocusOn(q)) Say("No pulse, and red juice on their lips. They'll be back. Give them a minute.", 6);
        _told.RemoveWhere(t => !Players.All.Any(p => p.Slot == t.Item1 && p.PlayingDead));
    }
    readonly HashSet<(int, int)> _told = new();
    public override void Tick(float ft) { float dt = ft / 70f; Hum(dt); if (!Annex.PhotoMode) People(dt); }
    public override void JoinerTick(float dt) => Hum(dt);
    void Hum(float dt) { _hh ??= new Heard(_hum, HumDb); _hh.Hear(this, dt); }

    public override string Describe() => $"eaten {_eaten} fall {_fall:0.0} dead {_dead:0.0} down {_down} playing {Player.PlayingDead} lying {Player.Lying} nerve {_nerve:0.0} inj {Player.Injuries:0.00} kill {Player.KillTimer:0} npc {_npc.Count} fade {A.Ui.Fade:0.0} bag {Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp)?.Data.State ?? -1:0}";
    int _tst; NpcHuman? _tn; public override int StepTest => 22;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 156 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        ItemNode Bag() => Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp) ?? Give(); ItemNode Give() { var it = Item("SCP-156 Arils", Temp, PlayerLocal + Vector3.Up * 0.3f); it.Data.State = BagOf; Inv.PickItem(it); return it; }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "bowl": if (_tst == 1) Go(Table + new Vector3(0, 0, -1.3f)); if (_tst == 3) { P(A.PressAt(W(Table + new Vector3(0, 0.95f, 0)))); P(Describe()); } if (_tst == 6) { Bag().Data.State = 1; P(A.PressAt(W(Table + new Vector3(0, 0.95f, 0)))); P(Describe()); } break;
            case "eat": if (_tst == 1) { Go(new Vector3(0, 0, 3)); Player.Injuries = 0.8f; } if (_tst == 2) UseItem(Bag()); if (_tst == 7) { _tn = Human(NpcHuman.Kind.Guard, new Vector3(-0.8f, 0, 1.2f), 180, "Agent Cole"); _tn.State = 99; P($"huntable {Player.Huntable} nearest {AnnexWorld.Nearest(A, Player.GlobalPosition, 0.6f)}"); Player.Kill("test", DeathKind.Default); } if (_tst == 9) _dead = 0.5f; if (_tst is 4 or 8 or 12 or 16) P(Describe() + " | " + Messages.Text); break;
            case "tenth": if (_tst == 1) { Go(new Vector3(0, 0, 3)); _eaten = Last - 1; UseItem(Bag()); } if (_tst % 4 == 0) P(Describe()); break;
            case "nerves": if (_tst == 1) { Go(new Vector3(0, 0, 3)); _eaten = 7; _nerve = 7; _cue = 0; } if (_tst == 12) AnnexEffects.CureAll(Player); if (_tst % 5 == 0) P(Describe() + $" sanity {Player.Sanity:0}"); break;
            case "feed": if (_tst == 1) { Go(new Vector3(0, 0, 2)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 3.2f), 0, "D-1560"); _tn.State = 99; Bag(); } if (_tst == 4) { UseItem(Bag()); P(Describe() + $" out {_tn!.KnockedOut:0}"); } if (_tst == 8) foreach (var k in _npc.Keys.ToList()) { _npc[k] = 1; _tn!.KnockedOut = 60; } if (_tst is 12 or 16) P(Describe() + $" out {_tn!.KnockedOut:0} hp {_tn.Health:0} dead {_tn.IsDead}"); break;
        }
    }

    const string Chart = @"RECOVERY ROOM, STORAGE UNIT 19c

Bed 1   down 15:22   due 16:10
Bed 2   down 15:40   due 16:31   (fifth time; allow extra)

They look dead because they are dead. Please stop calling the morgue.

Do not close their eyes for them. They complain about it afterwards.

If one of them wakes and asks for the dogs to be let in, say that there aren't any dogs. Do this even if you can hear them.

Nobody gets a tenth. I don't care who signs it.";
    const string DocText = @"Item #: SCP-156

Object Class: Euclid

Special Containment Procedures: SCP-156 is to be kept in a bowl in refrigerated Storage Unit 19c. The arils are to be counted daily. There are 181. Consumption requires the approval of personnel with Level 3 clearance.

Description: SCP-156 is a collection of pomegranate arils, always 181 of them. If any are eaten, lost or destroyed, others take their place in the bowl when nobody is looking at it.

A person who swallows one dies. There is no pulse, no breath and no reflex, and no examination has found any difference from an ordinary death. Between half a minute and an hour later they get up again in the state of health in which they lay down.

Subjects describe the same place: a dim field, a tree without leaves, and a pale man some way off who has seen them. Each time, the sleep is longer, and he is nearer.

Subjects who have been several times are easily startled. They report dogs, and dead plants at the edge of sight.

No subject has returned from the tenth.

Note: It works on what hunts you as well as on doctors. Most of them won't touch a body. SCP-049 will come and have a look, and he has seen more bodies than you have.";
}
