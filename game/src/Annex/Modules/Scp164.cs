using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Game.Events;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-164 "Squid Tumors" (Sophia Light). User-approved card 2026-12-22. LCZ Level 3, a cold lab at ten degrees. Touch somebody who has it, or
/// a culture, with an open wound and no gloves on, and a lump comes up on your shoulder. Over ten minutes it learns the arm: it throws things,
/// presses buttons, pulls triggers. It also holds on tighter when something you can't see is near. A dose, SCP-500 or SCP-006 has it off, and
/// the squid does well enough in the tank. Left alone, it lives on what you had.
/// </summary>
public sealed class Scp164 : AnnexModule
{
    public override string Number => "164";
    public override string Title => "Squid Tumors";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.6f;
    public override float Depth => 11f;
    public override int EntranceKey => 3;   // no level in the article: Euclid class default, Level 3

    public const string Dose = "dose164"; const float H = 3f, Z1 = 3.4f, Lump = 90, Arm = 210, Grown = 600; static readonly Vector3 Tank = new(-2.9f, 0, 7.4f), Bench = new(2.2f, 0, 10.5f), Cot = new(-0.4f, 0, 9.9f), Med = new(4.29f, 0, 6.0f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    // each player's own
    float _inf, _next, _warn; int _stage; bool _safe; public override string[] Afflictions => new[] { "_inf", "_stage" }; public override string[] PerPlayer => new[] { "_inf", "_next", "_warn", "_stage", "_safe" };
    float _t, _slow, _patSay; int _inTank = 1, _doses = 3; NpcHuman _pat = null!; readonly List<Node3D> _squid = new(); readonly Dictionary<NpcHuman, float> _sick = new(); AudioStreamPlayer3D? _pump; Heard? _hh; bool _cured;
    public override (Vector3 eye, Vector3 at) Photo => (Tank + new Vector3(0.25f, 0.2f, -1.35f), Tank + new Vector3(0, 1.0f, 0));
    public override float? PhotoFov => 44;
    public static void RegisterItems() => ItemTemplates.Register("Treatment Dose 164", Dose, "annexgen:dose164", "annexgen:icon:dose164", "", 1f / Units.BlitzToMeters).Snd(2);

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.78f, 0.85f, 0.9f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.78f, 0.86f, 0.9f)), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, wall, new AnnexKit.Hole(hw + 1.8f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 3.4f, 3.6f, 0.95f, 2.2f, true)); Door(new Vector3(1.8f, 0, Z1), 0, 3); foreach (var (x, z) in new[] { (0f, 1.7f), (-1.6f, 6.4f), (1.9f, 8.6f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.84f, 0.94f, 1f), 2.1f, 7.5f);
        // outside: gloves and masks
        WallMount(Model("gloves164", new Vector3(hw - 0.004f, 1.35f, 2.2f), 90), "164 gloves"); ClickBox(new Vector3(hw - 0.12f, 1.35f, 2.2f), new Vector3(0.12f, 0.25f, 0.35f), 2.2f, () => { _safe = true; Sound("SFX\\Interact\\PickItem0.ogg", new Vector3(hw - 0.2f, 1.3f, 2.2f), 5); Say("Latex gloves, and a paper mask. They'll do, for this.", 4); });
        Model("desk", new Vector3(-hw + 0.55f, 0, 1.5f), -90, true); Turn(Doc("Document SCP-164", DocText, new Vector3(-hw + 0.62f, 0.79f, 1.7f)), 84); Turn(Doc("Case Notes 164", Case, new Vector3(-hw + 0.6f, 0.79f, 2.06f)), 97); CamFeed(new Vector3(hw - 0.45f, H + CamFlush, Depth - 0.6f), 45, 26, 0, new Vector3(-hw + 0.4f, 0.78f, 1.1f), 90); WallMount(Kit.Plate("10 °C. KEEP IT THAT WAY.\nOPEN CUTS: STAY OUT.", new Vector3(0.58f, 1.98f, Z1 - WallT / 2 - 0.014f), 180, 0.6f, AnnexPlates.Style.Caution), "164 cold");
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 1.5f), 92, 1f, true);
        // the lab
        Model("stool121", new Vector3(2.0f, 0, 9.75f), 0, true); Model("microscope127", Bench + new Vector3(0.93f, 0.901f, 0), 180); Model("sink103", new Vector3(hw - 0.001f, 0, 7.6f), 90); Model("drip129", new Vector3(-1.75f, 0, 10.3f), 20); Model("bin125", new Vector3(hw - 0.35f, 0, 4.4f), 0, true);
        Model("aquarium164", Tank, 0, true); for (int i = 0; i < 4; i++) { var q = Model("squid164", Tank + new Vector3(0, 1.0f, 0), i * 90); q.Visible = i < _inTank; _squid.Add(q); } ClickBox(Tank + new Vector3(0, 1.1f, 0), new Vector3(0.75f, 0.45f, 0.4f), 2.2f, () => Say(_inTank > 1 ? "They come to the glass where your hand is. One of them, you'd swear, a little sooner than the others." : "It hangs in the water by the glass, and looks at you with one flat gold eye.", 5));
        Model("jars164", Bench, 0, true); ClickBox(Bench + new Vector3(0, 1.05f, -0.1f), new Vector3(0.9f, 0.2f, 0.3f), 2.1f, () => { Say("Eight jars in a rack, marked in grease pencil. Something in the third one turns over.", 5); Catch("a culture"); }); Model("medcab164", Med, 90, true); ClickBox(Med + new Vector3(-0.2f, 1.3f, 0), new Vector3(0.2f, 0.4f, 0.35f), 2.2f, TakeDose);
        Model("bed", Cot, 90, true); _pat = Human(NpcHuman.Kind.ClassD, Cot + new Vector3(0, 0, -0.75f), 0, "D-1641"); _pat.State = 99; Seat(); if (Annex.PhotoMode) _pat.Visible = false; Click(_pat, 2.2f, Patient, () => Live.Here(_pat) && !_pat.IsDead).Roams = true;
        _pump = Loop("SFX\\Ambient\\Room ambience\\fuelpump.ogg", Tank + Vector3.Up, 5, PumpDb); _hh = new Heard(_pump, PumpDb); AnnexEffects.CuredAll += () => { if (_inf > 0) Off("It lets go of your shoulder, one arm at a time, and drops."); };
        AnnexEffects.Debuffs.Add(() => _inf < Lump ? null : ("lump", _inf > Grown ? "It's hungry" : _inf > Arm ? "Arm not your own" : "Lump on your shoulder", _inf > Arm, Mathf.Clamp(_inf / Grown, 0, 1)));
    }
    const float PumpDb = -18;
    void Seat() { if (_pat.State != 99) return; _pat.SetFrame(210); var seat = W(Cot + new Vector3(0, 0.62f, -0.3f)); _pat.PoseHook = n => Scp056.SitChair(n, seat); }
    void Patient()
    {
        if (_cured) { Say("D-1641: \"I keep reaching for things with it. With the arm. It was better at it than me.\"", 5); return; } bool has = Inv.Slots.Any(s => s?.Data.TempName == Dose);
        A.Ui.ShowDialog("D-1641", "Don't get close if you've cut yourself. It isn't me, it's my shoulder. It likes people.", has ? new[] { "Give them a dose", "Shake hands", "Leave them" } : new[] { "Shake hands", "Leave them" }, i => { if (has && i == 0) { var d = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Dose); if (d == null) return; Inv.RemoveItem(d); _cured = true; Squid(); Say("D-1641: \"Oh. Oh, that's quiet.\" Something small goes into the tank with a plop.", 6); } else if (i == (has ? 1 : 0)) { Say("They have a firm grip. Then a firmer one. \"Sorry,\" they say, and look at the hand.", 5); Catch("D-1641"); } });
    }
    void TakeDose() { if (_doses <= 0) { Say("Three empty clips.", 3); return; } if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } _doses--; Inv.PickItem(Item("Treatment Dose 164", Dose, PlayerLocal + Vector3.Up * 0.3f)); Say(_doses > 0 ? "You take one course of treatment out of its clip." : "You take the last one.", 4); }
    void Squid() { _inTank = Mathf.Min(4, _inTank + 1); for (int i = 0; i < 4; i++) _squid[i].Visible = i < _inTank; Sound(AnnexMesh.AssetPath("squirm164_1.wav"), Tank + Vector3.Up, 8); }

    // ---------------------------------------------------------------- catching it, and being rid of it

    static bool Open(PlayerController p) => p.Injuries > 0.25f || p.Bloodloss > 5; bool Covered(PlayerController p) => _safe || p.WearingHazmat > 0 || p.Inv?.Slots.Any(s => s?.Data.TempName == Scp162.Gloves) == true;
    void Catch(string from) { if (_inf > 0 || Covered(Player) || !Open(Player)) return; _inf = 0.01f; _stage = 0; _next = 0; if (Log) GD.Print($"[164] player {Player.Slot} caught it from {from}"); }
    void Off(string msg) { bool big = _inf > Lump; _inf = 0; _stage = 0; if (InsideLocal(PlayerLocal) && big) { Squid(); msg += " You put it in the tank. It seems to think that's fair."; } Say(msg, 7); if (Log) GD.Print($"[164] player {Player.Slot} rid of it"); }
    public override bool UseItem(ItemNode it) { if (it.Data.TempName != Dose) return false; if (_inf <= 0) { Say("There's nothing wrong with you that this is for.", 4); return true; } Inv.RemoveItem(it); Off(_inf < Lump ? "It stings, all the way up to the shoulder. Whatever was starting there has stopped." : "It stings. Up at your shoulder something lets go, one arm at a time."); return true; }

    // ---------------------------------------------------------------- the arm

    /// <summary>The nearest thing hunting people that this player can't see, within fifteen metres.</summary>
    bool Unseen()
    {
        var c = Player.Camera; bool Hid(Node3D? n) => n != null && GodotObject.IsInstanceValid(n) && n.Visible && n.IsInsideTree() && n.ProcessMode != Node.ProcessModeEnum.Disabled && n.GlobalPosition.DistanceTo(Player.GlobalPosition) < 15 && Mathf.Abs(n.GlobalPosition.Y - Player.GlobalPosition.Y) < 4 && !((-c.GlobalBasis.Z).Dot((n.GlobalPosition - c.GlobalPosition).Normalized()) > 0.6f && AnnexWorld.Clear(A, c.GlobalPosition, n.GlobalPosition + Vector3.Up * 0.3f));
        if (EventSystem.Current is { } e && (Hid(e.Scp173) || Hid(e.Scp106) || Hid(e.Scp049) || Hid(e.Scp096))) return true; foreach (var m in A.Modules) if (m != this && m.Prowler is { } p && Hid(p)) return true; return false;
    }
    void Twitch()
    {
        _next = Rnd(26, 60) * (_inf > 420 ? 0.65f : 1); Sfx.Play3D(Player, AnnexMesh.AssetPath($"squirm164_{Rand(0, 1)}.wav"), 5); var held = Inv.SelectedItem; string did;
        if (held != null && Guns.IsGun(held.Data.TempName)) { Trigger = Player.Slot; TriggerT = 0.18f; did = "gun"; Say("Your finger closes. You didn't close it.", 4); }
        else if (Facility.Doors.Where(d => GodotObject.IsInstanceValid(d) && !d.Locked && d.Data.KeyCard == 0 && d.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2.4f).OrderBy(d => d.GlobalPosition.DistanceTo(Player.GlobalPosition)).FirstOrDefault() is { } door) { door.Use(null); did = "door"; Say("Your hand goes out and presses the button. It seems pleased.", 4); }
        else if (held != null) { Inv.SelectedItem = null; Inv.DropItem(held); held.GlobalPosition += -Player.Camera.GlobalBasis.Z with { Y = 0 } * 0.7f; did = "throw"; Say("Your arm throws it. It's a good throw.", 4); } else { Player.YawDeg += Rnd(-1, 1) > 0 ? 24 : -24; Player.CameraShake = 2; did = "jerk"; Say("The arm swings out on its own and pulls you half round after it.", 4); } if (Log) GD.Print($"[164] twitch: {did}");
    }
    public static int Trigger = -1; static float TriggerT;
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; if (_safe && !InsideLocal(PlayerLocal, 1.5f)) _safe = false; if (_inf <= 0) return; if (Player.KillTimer < 0) { _inf = 0; return; } _inf += dt; int st = _inf > Grown ? 3 : _inf > Arm ? 2 : _inf > Lump ? 1 : 0;
        if (st > _stage) { _stage = st; if (st == 2) _next = 6; Say(st switch { 1 => "There's a lump on your shoulder, under the cloth. It's about the size of an egg, and it's cold.", 2 => "The lump moves. A moment later, so does your hand.", _ => "You've eaten, and you're starving. Something's been at your share." }, 6); }
        if (st >= 2 && (_next -= dt) <= 0) Twitch(); if (st >= 3) { Player.Injuries += dt * 0.0045f; if (Player.Injuries >= 4) Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 weighed forty-one kilograms. The organism recovered from the left shoulder weighed nine, and was in excellent health.\""); }
        if (st >= 1 && (_warn -= dt) <= 0) { _warn = 1; if (Unseen()) { _warn = 16; Sfx.Play3D(Player, AnnexMesh.AssetPath("squirm164_0.wav"), 5); Say("It takes a tighter hold of your shoulder.", 4); if (Log) GD.Print("[164] warns"); } }
    }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; Swim(dt); if (Annex.PhotoMode) return; _hh!.Play(PlayerInside); _hh.Hear(this, dt); if (Trigger >= 0) { TriggerT -= dt; bool on = TriggerT > 0; foreach (var g in A.GetParent().GetChildren().OfType<PlayerGun>()) if (g.Player.Slot == Trigger) g.ForceTrigger = on; if (!on) Trigger = -1; }
        if ((_slow -= dt) > 0) return; _slow = 1; if (_pat.IsDead || !Live.Here(_pat) || _cured) { } else foreach (var h in NpcHuman.All) if (h != _pat && Live.Here(h) && !h.IsDead && h.Health < 70 && ScpAttack.NumberOf(h) == null && !_sick.ContainsKey(h) && h.GlobalPosition.DistanceTo(_pat.GlobalPosition) < 1.5f) { _sick[h] = 0; h.Sick = true; if (Log) GD.Print($"[164] {h.DisplayName} caught it"); }
        foreach (var (h, s) in _sick.ToList()) { if (!Live.Here(h) || h.IsDead) { _sick.Remove(h); continue; } _sick[h] = s + 1; if (s > 300 && (int)s % 20 == 0) h.Hurt(4, false); }
    }
    void Swim(float dt) { for (int i = 0; i < 4; i++) { if (!_squid[i].Visible) continue; float a = _t * (0.32f + 0.05f * i) + i * 1.7f; var p = new Vector3(0.42f * Mathf.Sin(a), 1.08f + 0.12f * Mathf.Sin(a * 1.7f + i), 0.13f * Mathf.Cos(a * 1.3f)); _squid[i].Position = Tank + p; _squid[i].RotationDegrees = new Vector3(8 * Mathf.Sin(a * 2), Mathf.Cos(a) > 0 ? -90 : 90, 0); _squid[i].Scale = Vector3.One * (1 + 0.05f * Mathf.Sin(_t * 3 + i)); } }
    public override void JoinerTick(float dt) { _t += dt; Swim(dt); _hh!.Play(true); _hh.Hear(this, dt); if (Trigger >= 0) Trigger = -1; }
    public override void SaveLive(Dictionary<string, string> into) { into[Live.Key("164")] = Live.Of(_inTank, _doses, _cured); into[Live.Key("164") + ".sick"] = Live.List(_sick, s => Live.Of(s.Key.Name.ToString(), s.Value)); }
    public override void LoadLive(Dictionary<string, string> from) { if (Live.In(from, "164", 3, out var g)) { _inTank = g.I(0); _doses = g.I(1); _cured = g.B(2); for (int i = 0; i < 4; i++) _squid[i].Visible = i < _inTank; } }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) { foreach (var s in Live.Each(from, "164", ".sick")) if (NpcHuman.All.FirstOrDefault(n => n.Name.ToString() == s.S(0)) is { } n) _sick[n] = s.F(1); }
    public override string Describe() => $"inf {_inf:0.0} stage {_stage} next {_next:0.0} safe {_safe} tank {_inTank} doses {_doses} cured {_cured} sick {_sick.Count} inj {Player.Injuries:0.00} unseen {Unseen()} player {PlayerLocal:0.0}";

    int _tst; NpcHuman? _tn; public override int StepTest => 24;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 164 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 3) { P(A.PressAt(_pat.GlobalPosition + Vector3.Up * 0.4f)); P(Describe()); } break;
            case "catch": if (_tst == 1) { Go(new Vector3(0, 0, 8)); Catch("clean"); P("healthy: " + Describe()); Player.Injuries = 0.6f; _safe = true; Catch("gloved"); P("gloved: " + Describe()); _safe = false; Catch("test"); _inf = Lump - 1; } if (_tst == 4) { P(Describe() + " | " + Messages.Text); _inf = Arm - 0.5f; } if (_tst == 6) { Inv.PickItem(Item("9V Battery", "bat", PlayerLocal)); Inv.SelectedItem = Inv.Slots.First(s => s != null); _next = 0; } if (_tst == 8) { P(Describe() + $" | {Messages.Text} held {Inv.Slots.Count(s => s != null)}"); _inf = Grown; } if (_tst == 14) { P(Describe() + " | " + Messages.Text); TakeDose(); UseItem(Inv.Slots.First(s => s?.Data.TempName == Dose)!); P(Describe() + " | " + Messages.Text); } break;
            case "npc": if (_tst == 1) { Go(new Vector3(0, 0, 7)); _tn = Human(NpcHuman.Kind.ClassD, Cot + new Vector3(0.6f, 0, -1.4f), 0, "D-1649"); _tn.State = 99; _tn.Health = 50; } if (_tst == 4) { P(Describe()); if (_tn != null && _sick.ContainsKey(_tn)) _sick[_tn] = 299; } if (_tst == 23) P(Describe() + $" npc hp {_tn!.Health:0}"); break;
        }
    }

    const string Case = @"CASE NOTES 164

D-1622. Lump, left shoulder, month two. Reports that the arm 'fidgets'. Has started winning at cards.

D-1630. Refused treatment. Said that it warns him. Asked what about. Said: 'What have you got?' Transferred out of the same corridor as [REMOVED] the following day, at his own request, forty minutes before.

D-1641. Volunteered for observation. Polite. The arm isn't.

Removed organisms go in the tank. They do well. One of them comes to the glass for Dr. Imre and nobody else. It was hers.";
    const string DocText = @"Item #: SCP-164

Object Class: Euclid

Special Containment Procedures: Cultures of SCP-164 are to be kept under Class-3 biohazard procedures, clearly marked, at 10 degrees Celsius. It isn't very infectious. Latex gloves and a face mask are generally enough. Anybody who catches it is to be treated as soon as it shows.

Description: SCP-164 is a tumour that can be caught, through the blood or, less often, by touch.

In three cases out of four that's all it is. In the fourth, something grows inside it. It isn't human. It's a squid, of a species nobody has described, and it's quite healthy, and if it's taken out and put in seawater it swims off.

While it's in place it may join itself to the nerves nearest to it. Patients report movements they didn't make.

Untreated, it goes on growing for as long as there's something to grow on.

Treatment works at nearly every stage. There are three courses in the cabinet.";
}
