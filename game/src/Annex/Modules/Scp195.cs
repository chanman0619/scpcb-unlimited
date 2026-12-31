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
/// SCP-195 "A 'Medicinal Whiskey'" (tunedtoadeadchannel). User-approved card 2026-12-22: a case of seventeen dusty bottles. For about three minutes you hear footsteps through walls, see people glowing
/// in the dark, run further and hit like a cart; and your hands go for anybody who comes near, whoever they are. Then it's over, and there's a bit less of you, for good: more with every bottle.
/// Only SCP-500 or SCP-006 gives it back. Staff who find the case drink, and turn on their own. The people the firm bought and sold are named in the historian's notes, as history.
/// </summary>
public sealed class Scp195 : AnnexModule
{
    public override string Number => "195";
    public override string Title => "A \"Medicinal Whiskey\"";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.0f;
    public override float Depth => 9.2f;
    public override int EntranceKey => 4;   // two Level 4 approvals

    public const string Bottle = "whiskey195"; const float H = 3.1f, Lasts = 180; static readonly Vector3 Table = new(-0.9f, 0, 6.6f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Table + new Vector3(-0.35f, 0.65f, -0.85f), Table + new Vector3(0, 0.9f, 0)); public override float? PhotoFov => 24;
    public static void RegisterItems() => ItemTemplates.Register("SCP-195", Bottle, "annexgen:whiskey195", "annexgen:icon:whiskey195", "", 1f / Units.BlitzToMeters).Snd(1);

    // ---------------------------------------------------------------- you

    float _high, _toll, _last, _hands, _shake; public override string[] Afflictions => new[] { "_high", "_toll" }; public override string[] PerPlayer => new[] { "_high", "_toll", "_last", "_hands", "_shake" };
    void Drink(ItemNode it)
    {
        if (Player.WearingGasMask > 0 || Player.WearingHazmat > 0) { Say("Not through a mask.", 3); return; } AnnexVoid.RemoveItem(A, it); Fx("drink", Player.GlobalPosition.X, Player.GlobalPosition.Y, Player.GlobalPosition.Z); bool more = _high > 0; _high = Mathf.Min(Lasts * 1.5f, _high + Lasts); _toll++; _last = Player.Injuries; _hands = 3;
        Say(more ? "You can hear your own heart. You can hear everybody's." : "Two spoonfuls, it says. You've had the bottle. It tastes of iron and burnt sugar, and then the lights get very bright, and you can hear somebody walking about, three rooms away.", 8); if (Log) GD.Print($"[195] player {Player.Slot} drinks: high {_high:0} toll {_toll}");
    }
    void Cure() { if (_high <= 0 && _toll <= 0) return; bool had = _toll > 0; _high = 0; _toll = 0; if (had) Say("Something you'd got used to not having comes back. Your hands are still.", 6); }
    public override bool UseItem(ItemNode it) { if (it.Data.TempName != Bottle) return false; Inv.SelectedItem = null; Drink(it); return true; }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Player.KillTimer < 0) { return; } if (_toll > 0)
        {
            // there's less of you: what hurts, hurts more, and you never quite mend
            float extra = Player.Injuries - _last; if (extra > 0.02f && extra < 3) Player.Injuries += extra * Mathf.Min(1.2f, 0.3f * _toll); Player.Injuries = Mathf.Max(Player.Injuries, Mathf.Min(0.95f, 0.22f * _toll)); _last = Player.Injuries;
        }
        if (_high > 0)
        {
            _high -= dt; Player.StaminaEffect = 0.25f; Player.StaminaEffectTimer = Mathf.Max(Player.StaminaEffectTimer, 5); Player.Might = 45; if ((_hands -= dt) <= 0) Hands(); if (_high <= 0) { Say(_toll > 1 ? "It goes out of you like water out of a bath. There's less left behind than there was last time." : "It goes out of you like water out of a bath. Your hands won't keep still. You don't think that all of you is coming back.", 9); Player.Stamina = Mathf.Min(Player.Stamina, 15); }
        }
        else if (_toll > 0) { Player.Steady = Mathf.Max(Player.Steady, 1 + 0.7f * _toll); if ((_shake -= dt) <= 0) { _shake = Rnd(5, 12); Player.CameraShake = Mathf.Max(Player.CameraShake, 0.7f + 0.4f * _toll); } }
    }
    /// <summary>They go for whoever's nearest, and you find out about it with everybody else.</summary>
    void Hands()
    {
        _hands = 0.4f; var me = Player.GlobalPosition; NpcHuman? n = NpcHuman.All.Where(h => Live.Here(h) && !h.IsDead && !h.Vanished && !h.Undying && h.GlobalPosition.DistanceTo(me) < 1.55f && AnnexWorld.Clear(A, me, h.GlobalPosition)).OrderBy(h => h.GlobalPosition.DistanceSquaredTo(me)).FirstOrDefault(); var q = Players.All.FirstOrDefault(p => p != Player && p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(me) < 1.45f);
        if (n == null && q == null) return; _hands = Rnd(1.0f, 1.6f); Fx("strike", me.X, me.Y, me.Z); Player.CameraShake = Mathf.Max(Player.CameraShake, 3); if (n != null) { n.TakeHit(null, false, me); if (GodotObject.IsInstanceValid(n) && !n.IsDead) n.Hurt(30, false); if (Log) GD.Print($"[195] hands: {n.DisplayName} {n.Health:0}"); } else { float a = q!.GlobalPosition.X; using (Players.FocusOn(q)) { q.Injuries += 0.45f; q.CameraShake = 8; Say("They hit you. They look as surprised as you are.", 4); } if (Log) GD.Print($"[195] hands: player {q.Slot}"); } Say(Of("Your hand has already done it.", "You didn't decide to do that.", "Your hands know somebody's there before you do."), 3);
    }
    static string Of(params string[] s) => s[Rand(0, s.Length - 1)];

    // ---------------------------------------------------------------- what you see and hear

    float _glow, _pulse, _step; readonly Dictionary<ulong, Vector3> _wasAt = new(); bool _drunk;
    void Sense(float dt, bool high)
    {
        // user 2026-12-30: whole bodies outlined through the walls, a colour for each kind; and in the dark, as far as night vision goes
        var me = Players.Local; bool on = high && me != null && me.KillTimer >= 0 && !Annex.PhotoMode; _glow = Mathf.MoveToward(_glow, on ? 1 : 0, dt * 0.9f); if (me != null) me.DarkEyes = on; BodyOutline.Show(A, me, _glow, dt);
        if (on && me != null)
        {
            if ((_step -= dt) <= 0) { _step = 0.36f; int heard = 0; foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished) { var at = h.GlobalPosition; float d = at.DistanceTo(me.GlobalPosition); if (d > 30) continue; ulong id = h.GetInstanceId(); if (_wasAt.TryGetValue(id, out var o) && o.DistanceTo(at) is > 0.12f and < 3 && d > 3 && heard++ < 3) Sound($"SFX\\Step\\Step{Rand(1, 4)}.ogg", L(at + Vector3.Down * 0.5f), 16, 0.7f); _wasAt[id] = at; } }
            if ((_pulse -= dt) <= 0) { _pulse = 0.96f; Sound(AnnexMesh.AssetPath("heart195.wav"), L(me.GlobalPosition), 3, 0.5f); }
        }
        if (on != _drunk) { _drunk = on; if (!on) _wasAt.Clear(); }
    }

    // ---------------------------------------------------------------- them

    sealed class Drunk { public NpcHuman H = null!; public float T, Next; } readonly List<Drunk> _them = new(); int _left = 17; readonly Node3D?[] _b = new Node3D?[17]; float _tempt = 6;
    void Ply(NpcHuman h) { if (_left <= 0) return; Bottles(_left - 1); _them.Add(new Drunk { H = h, T = Lasts, Next = 3 }); h.Health = h.MaxHealth = Mathf.Max(h.MaxHealth, 180); var p = h.GlobalPosition; Fx("drink", p.X, p.Y, p.Z); SayNear(h, Of($"{h.DisplayName}: \"Oh, that's... oh. Can you hear that? Can you hear ALL of that?\"", $"{h.DisplayName} drinks it standing up, all of it, and puts the bottle down very carefully."), 6); if (Log) GD.Print($"[195] {h.DisplayName} drinks"); }
    void Rage(float dt)
    {
        for (int i = _them.Count - 1; i >= 0; i--)
        {
            var d = _them[i]; if (!Live.Here(d.H) || d.H.IsDead) { _them.RemoveAt(i); continue; } d.T -= dt; if (d.T <= 0) { d.H.MaxHealth = 55; d.H.Health = Mathf.Min(d.H.Health, 55); d.H.StandDown(); SayNear(d.H, $"{d.H.DisplayName} looks at their hands, and sits down where they are.", 5); _them.RemoveAt(i); continue; } if ((d.Next -= dt) > 0) continue; d.Next = 2.2f; var at = d.H.GlobalPosition; if (d.H.InParty) d.H.LeaveParty();
            var foe = NpcHuman.All.Where(h => h != d.H && Live.Here(h) && !h.IsDead && !h.Vanished && !h.Undying && h.GlobalPosition.DistanceTo(at) < 11 && AnnexWorld.Clear(A, at, h.GlobalPosition)).OrderBy(h => h.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault(); var p = Players.All.Where(q => q.KillTimer >= 0 && q.GlobalPosition.DistanceTo(at) < 8 && AnnexWorld.Clear(A, at, q.GlobalPosition)).OrderBy(q => q.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault();
            if (foe != null && (p == null || foe.GlobalPosition.DistanceTo(at) <= p.GlobalPosition.DistanceTo(at))) { d.H.Attack(foe); if (foe.GlobalPosition.DistanceTo(at) < 1.7f) { foe.Hurt(14, false); Fx("strike", at.X, at.Y, at.Z); } } else if (p != null) using (Players.FocusOn(p)) d.H.AttackPlayer(berserk: true);
        }
    }
    void Tempted(float dt) { if ((_tempt -= dt) > 0) return; _tempt = 5; if (_left <= 0) return; var h = NpcHuman.All.FirstOrDefault(n => Live.Here(n) && !n.IsDead && !n.Undying && n.Autonomous && n.Chamber != this && !_them.Any(d => d.H == n) && n.GlobalPosition.DistanceTo(W(Table)) < 2.6f); if (h != null) Ply(h); }

    void Bottles(int left) => Fx("left", left);
    void Take() { if (_left <= 0) { Say("Straw, and twenty-four empty places.", 3); return; } if (Inv.Slots.All(x => x != null)) { Say("You can't carry any more.", 3); return; } Bottles(_left - 1); var i = Item("SCP-195", Bottle, Table + new Vector3(0, 1.2f, -0.6f)); Inv.PickItem(i); Say("You wipe the dust off with your thumb. The glass is warm on one side.", 5); }
    public override void Tick(float ft) { float dt = ft / 70f; if (Annex.PhotoMode) return; Rage(dt); Tempted(dt); if (Players.Local is { } me) { using var f = Players.FocusOn(me); Sense(dt, _high > 0); } if ((_tell -= dt) <= 0) { _tell = 1; foreach (var p in Players.All) if (p != Players.Local) using (Players.FocusOn(p)) Fx("high", p.Slot, _high > 0 ? 1 : 0); } }
    float _tell; bool _mine; public override void JoinerTick(float dt) => Sense(dt, _mine);
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "high": if (Players.IsMe((int)a[0])) { _mine = a[1] > 0; if (Log && _mine) GD.Print($"[195] joined player: outlined {BodyOutline.Count} ({BodyOutline.Colours}) dark {Players.Local?.DarkEyes}"); } break;
            case "left": _left = (int)a[0]; for (int i = 0; i < 17; i++) if (_b[i] is { } b) b.Visible = i < _left; break;
            case "drink": Sound(AnnexMesh.AssetPath("drink195.wav"), L(new Vector3(a[0], a[1] + 0.4f, a[2])), 5); break;
            case "strike": Sound($"SFX\\General\\Slash{Rand(1, 2)}.ogg", L(new Vector3(a[0], a[1] + 0.3f, a[2])), 8, 0.7f); break;
        }
    }

    // ---------------------------------------------------------------- the locker room

    public override void Build()
    {
        BodyOutline.Ready(Root, new Vector3(0, 0.002f, Depth - 0.3f));         float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.74f, 0.7f, 0.62f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.64f, 0.6f, 0.52f)), w, AnnexKit.Mat("ceiling.jpg"), H); Kit.Light(new Vector3(-0.9f, H - 0.12f, 6.0f), new Color(1f, 0.92f, 0.78f), 3.8f, 7.5f); Kit.Light(new Vector3(0.6f, H - 0.12f, 2.2f), new Color(1f, 0.92f, 0.78f), 3.2f, 7f);
        Model("table190", Table, 0); Kit.Collider(Table + new Vector3(0, 0.3775f, 0), new Vector3(1.5f, 0.755f, 0.85f)); var c = Model("case195", Table + new Vector3(0, 0.757f, 0.05f), 0); Kit.Collider(Table + new Vector3(0, 0.88f, 0.05f), new Vector3(0.62f, 0.24f, 0.42f)); for (int i = 0; i < 17; i++) _b[i] = c.FindChild("B" + i, true, false) as Node3D; ClickBox(Table + new Vector3(0, 0.95f, 0.0f), new Vector3(0.32f, 0.16f, 0.26f), 2.3f, Take);
        Turn(Doc("Document SCP-195", DocText, Table + new Vector3(0.52f, 0.76f, -0.15f)), 12); WallMount(Kit.Plate("RESPIRATORS ON BEFORE A CORK COMES OUT.\nTWO SIGNATURES. LEVEL 4. BOTH OF THEM SOBER.", new Vector3(-0.9f, 2.05f, Depth - 0.014f), 180, 1.7f, AnnexPlates.Style.Danger), "195 two");
        for (int i = 0; i < 4; i++) Model("locker", new Vector3(hw - 0.35f, 0, 3.3f + i * 0.93f), 90, true); Model("bench195", new Vector3(1.75f, 0, 4.8f), 90); Kit.Collider(new Vector3(1.75f, 0.23f, 4.8f), new Vector3(0.5f, 0.46f, 1.9f)); WallMount(Model("masks195", new Vector3(-hw + 0.004f, 1.6f, 4.4f), -90), "195 masks"); ClickBox(new Vector3(-hw + 0.1f, 1.55f, 4.4f), new Vector3(0.1f, 0.2f, 0.65f), 2.2f, Mask);
        Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.5f, 0.05f, 5.7f)); WallMount(Model("poster195", new Vector3(-hw + 0.004f, 1.65f, 2.3f), -90), "195 poster"); ClickBox(new Vector3(-hw + 0.05f, 1.65f, 2.3f), new Vector3(0.05f, 0.54f, 0.39f), 2.6f, () => A.Ui.ShowPicture(AnnexMesh.Tex("poster195.jpg").AlbedoTexture, "Found on the inside of a barn door. Undated. The two gentlemen have been reported in eleven counties, over ninety years, and always look about forty."));
        Model("desk", new Vector3(hw - 0.55f, 0, 1.75f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.45f, 0, 1.75f), -90, 1f, true); Turn(Doc("The Historian's Notes", Notes, new Vector3(hw - 0.62f, 0.79f, 2.0f)), -84); Turn(Doc("Interview 195-4", Interview, new Vector3(hw - 0.6f, 0.79f, 1.4f)), -97);
        var g = Human(NpcHuman.Kind.Guard, new Vector3(1.0f, 0, 7.6f), 200, "Officer Sandoval"); g.PostIn(this, 200); if (Annex.PhotoMode) g.Visible = false; WallMount(Kit.Plate("COUNT THE BOTTLES.\nTHEN COUNT THE STAFF.", new Vector3(-1.75f, 1.75f, WallT + 0.014f), 0, 1.0f, AnnexPlates.Style.Caution), "195 count");
        AnnexEffects.CuredAll += Cure; AnnexEffects.Debuffs.Add(() => _high > 0 ? ("paranoid", "Restored", false, Mathf.Clamp(_high / Lasts, 0, 1)) : null); AnnexEffects.Debuffs.Add(() => _toll > 0 && _high <= 0 ? ("fatigued", _toll > 1 ? $"Worn thin x{_toll:0}" : "Worn thin", _toll > 2, -1) : null);
    }
    int _masks = 2; void Mask() { if (_masks <= 0) { Say("The other two have perished. The rubber comes away on your fingers.", 4); return; } if (Inv.Slots.All(x => x != null)) { Say("You can't carry any more.", 3); return; } _masks--; Inv.PickItem(Item("Gas Mask", "gasmask", new Vector3(-Width / 2 + 0.5f, 1.4f, 4.4f))); }

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("195")] = Live.Of(_left, _masks);
    public override void LoadLive(Dictionary<string, string> from) { _them.Clear(); if (!Live.In(from, "195", 2, out var s)) return; Bottles(Mathf.Clamp(s.I(0), 0, 17)); _masks = s.I(1); } public override void AfflictionsRestored() => _last = Player.Injuries;
    public override string Describe() => $"high {_high:0} toll {_toll} hurt {Player.Injuries:0.00} steady {Player.Steady:0.0} might {Player.Might:0} left {_left} outlined {BodyOutline.Count} ({BodyOutline.Colours}) dark {Player.DarkEyes} them {string.Join(",", _them.Where(d => Live.Here(d.H)).Select(d => $"{d.H.DisplayName} {d.T:0} hp {d.H.Health:0}"))} folk {string.Join(",", _row.Where(GodotObject.IsInstanceValid).Select(h => $"{h.Health:0}{(h.IsDead ? "x" : "")}"))}";
    int _tst; readonly List<NpcHuman> _row = new(); public override int StepTest => 35;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 195 {arg}: {s}"); _tst++; if (_tst == 1) Player.Teleport(W(Table + new Vector3(0, 0.7f, -1.4f)), Root.GlobalRotation.Y + Mathf.Pi); NpcHuman Man(int k, Vector3 at) { var h = Human((NpcHuman.Kind)k, at, 0, "Test" + _row.Count); h.MakeAutonomous(k == 2 ? HumanRole.Guard : k == 1 ? HumanRole.Scientist : HumanRole.ClassD, h.GlobalPosition, 3); _row.Add(h); return h; } ItemNode B() { Take(); return Inv.Slots.First(x => x?.Data.TempName == Bottle)!; }
        switch (arg)
        {
            case "drink": if (_tst == 2) Drink(B()); if (_tst == 6) Man(1, new Vector3(0.2f, 0, 3.6f)); if (_tst == 30) _high = 1; if (_tst == 40) Player.Injuries += 0.5f; if (_tst == 44) AnnexEffects.CureAll(Player); break;
            case "npc": if (_tst == 1) Player.Teleport(W(new Vector3(-3, 0.7f, 1)), Root.GlobalRotation.Y + Mathf.Pi); if (_tst == 2) { Man(0, new Vector3(-2.2f, 0, 5.4f)); Man(0, new Vector3(-0.5f, 0, 4.2f)); Man(1, new Vector3(0.5f, 0, 3.6f)); } if (_tst == 4) Ply(_row[0]); if (_tst == 60) foreach (var d in _them) d.T = 1; break;
        }
        P($"{Describe()} | {Messages.Text}");
    }

    const string DocText = "Item #: SCP-195\n\nObject Class: Euclid\n\nSpecial Containment Procedures: The seventeen remaining bottles of SCP-195 are kept in a locked room. Written approval from two Level 4 staff is needed to open one. Anybody working on it wears a respirator and a full suit.\n\nDescription: SCP-195 is a spirit of about 45% alcohol, in brown glass, with a hand-printed label. It was sold door to door, after dark, through the southern states from around 1850 on. The label promises to restore \"the Blood, the Eye & the Arm\". For two to four minutes, it does.\n\nA person who drinks it sees in the dark, hears through walls, tires slowly and is much stronger than they should be. They also attack whoever comes within reach. They don't choose to, and afterwards most of them can't say why.\n\nThen it wears off. Something is used up that doesn't come back. Every dose takes more, and by the end the drinker will do anything for another. Most of the case histories stop at the fourth or fifth bottle.\n\nMedicine has no effect on this. SCP-500 does.\n\nHeld at Site-1279.";
    const string Notes = "FROM THE PAPERS OF THE LATE MR. T. ██████, LOCAL HISTORIAN, ALABAMA\n(given to us by his son)\n\nThe firm that bottled this had another business first. It bought and sold people. I have the ledger. It's in a good clear hand, with the prices ruled off in red.\n\nFrom 1851 there are entries with no buyer. \"To the warehouse\", it says, and that's all it says, and none of them is ever in the ledger again. I counted sixty-three. The whiskey starts in the same year.\n\nI don't know what was done there, and I won't guess. The ledger gives first names and ages. I've copied them out on the sheets that follow, so that they're written down somewhere for a better reason.\n\nEsther, 31. Prince, 19. Dinah, 40. Moses, 26. Little Joe, 22...\n\n[Four pages. The Foundation has kept all four. They're the only part of this file which isn't classified, and anybody may ask to see them.]\n\nTwo men called on me on Tuesday, after dark, about \"a family matter\". One tall and fair, one dark, with a stoop. Very bright eyes. I didn't ask them in.";
    const string Interview = "INTERVIEW 195-4\nSubject: a Mr. Renfield, \"assistant to the gentlemen\"\n\nQ: How long have you worked for them?\nA: I carry the case.\nQ: Since when?\nA: It was a cart, when I started.\nQ: You've drunk it yourself?\nA: (Holds out his hands. They're shaking.) They give me a spoonful on Sundays. I'm very well looked after.\nQ: Where are they now?\nA: They heard you start the car, sir. They heard you put your shoes on.\n\n[The room was found to be empty when the lights came back. The case had been left behind. Seven bottles were gone.]";
}
