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
/// SCP-189 "Hair-Imitating Parasite" (Leicontis). User design 2026-12-22: an infection that only shows. It puts hair on whoever has it, and the hair moves;
/// it does them no harm at all. Caught by touching somebody who has it, the brush, or the head in the test room; it goes from person to person out in the
/// halls too. A suit keeps it off, and so does a guard's helmet. Treatment 189-A under the airlock's shower gets rid of it, or a pair of clippers.
/// The other players see it on you, and so does a mirror.
/// </summary>
public sealed class Scp189 : AnnexModule
{
    public override string Number => "189";
    public override string Title => "Hair-Imitating Parasite";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 9.2f;
    public override float Depth => 11.4f;
    public override int EntranceKey => 3;   // the article gives no level; suits and an airlock: Level 3

    public const string Brush = "brush189", Clippers = "clippers189", Agent = "agent189"; const float H = 3.2f, Z1 = 4.8f, Z2 = 7.3f, X1 = -1.3f, Dx = -2.9f, GrowSecs = 50; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Vector3 Table = new(1.6f, 0, 7.3f), Under = new(Dx, 0, 6.05f);
    public override (Vector3 eye, Vector3 at) Photo => (Table + new Vector3(-0.1f, 0.32f, -0.52f), Table + new Vector3(0, 1.02f, 0)); public override float? PhotoFov => 30;
    public static void RegisterItems() { const float S = 1f / Units.BlitzToMeters; ItemTemplates.Register("Hairbrush", Brush, "annexgen:brush189", "annexgen:icon:brush189", "", S).Snd(1); ItemTemplates.Register("Hair Clippers", Clippers, "annexgen:clippers189", "annexgen:icon:clippers189", "", S).Snd(1); ItemTemplates.Register("Treatment 189-A", Agent, "annexgen:agent189", "annexgen:icon:agent189", "", S).Snd(1); }

    // ---------------------------------------------------------------- you

    float _hair, _treat, _itch; public override string[] Afflictions => new[] { "_hair", "_treat" }; public override string[] PerPlayer => new[] { "_hair", "_treat", "_itch" };
    static bool Covered(PlayerController p) => p.WearingHazmat > 0 || p.Isolation;
    void Catch(string how) { if (_hair > 0 || Player.KillTimer < 0) return; if (Covered(Player)) { Say("It winds round your glove, looking for a way in. There isn't one.", 5); return; } _hair = 0.02f; _itch = Rnd(9, 14); if (Log) GD.Print($"[189] player {Player.Slot} has it: {how}"); }
    bool Cure(string s) { if (_hair <= 0) return false; _hair = 0; _treat = 0; Player.Hair189 = 0; Say(s, 7); return true; }
    public override void AfflictionsRestored() => Player.Hair189 = _hair;

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (_treat > 0) _treat -= dt; if (_hair > 0) { _hair = Mathf.Min(1, _hair + dt / GrowSecs); if (Player.KillTimer >= 0 && (_itch -= dt) <= 0) { _itch = Rnd(55, 110); Say(_hair < 0.4f ? "Something moves on the top of your head. It isn't unpleasant." : Of("There's no draught in here. Your hair is moving all the same.", "A lock of your hair comes round in front of your eyes, has a look, and goes back.", "It curls round your ear, and settles.", "All of it stands up, slowly, and lies down again. You didn't do that."), 5); } }
        Player.Hair189 = _hair; if (_hair > 0 || Player.KillTimer < 0 || Covered(Player) || (Tick70 + Player.Slot * 7) % 35 != 0) return;
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && h.Hair189 > 0.3f && !h.Vanished && Touch(h.GlobalPosition) && Rnd(0, 1) < 0.22f) { Catch(h.DisplayName); return; }
        foreach (var p in Players.All) if (p != Player && p.Hair189 > 0.3f && p.KillTimer >= 0 && Touch(p.GlobalPosition) && Rnd(0, 1) < 0.22f) { Catch("player " + p.Slot); return; }
    }
    bool Touch(Vector3 o) { var d = o - Player.GlobalPosition; return Mathf.Abs(d.Y) < 1.2f && new Vector2(d.X, d.Z).Length() < 1.12f; }
    static long Tick70 => (long)Core.Tick.Frame; static string Of(params string[] s) => s[Rand(0, s.Length - 1)];

    // ---------------------------------------------------------------- everybody else

    static int SeedOf(NpcHuman h) { int s = 17; foreach (char c in h.DisplayName) s = s * 31 + c; return s & 0x7fffffff; }
    static bool Wants(NpcHuman h) => GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && h.Type != NpcHuman.Kind.Guard && ScpAttack.NumberOf(h) == null;
    public void Give(NpcHuman h) { if (h.Hair189 > 0 || !Wants(h)) return; h.Hair189 = 0.02f; Fx("npc", h.GlobalPosition.X, h.GlobalPosition.Y, h.GlobalPosition.Z, h.Hair189, SeedOf(h) % 100000); if (Log) GD.Print($"[189] {h.DisplayName} has it"); }
    void Clean(NpcHuman h) { h.Hair189 = h.Treated189 = 0; Shed(h); Fx("npc", h.GlobalPosition.X, h.GlobalPosition.Y, h.GlobalPosition.Z, 0, 0); if (Log) GD.Print($"[189] {h.DisplayName} is rid of it"); }
    static void Shed(NpcHuman h) { if (h.HairOn != null && GodotObject.IsInstanceValid(h.HairOn)) h.HairOn.QueueFree(); h.HairOn = null; }
    /// <summary>Whoever has it wears it, however they came by it: just now, from a save, or by the host's word.</summary>
    static void Wear(NpcHuman h, float dt) { if (h.HairOn == null || !GodotObject.IsInstanceValid(h.HairOn) || h.HairOn.IsQueuedForDeletion()) h.GrowHair(SeedOf(h)); if (h.Hair189 < 1) { h.Hair189 = Mathf.Min(1, h.Hair189 + dt / GrowSecs); AnnexHair.Grow(h.HairOn, h.Hair189); } }
    readonly List<NpcHuman> _has = new(); float _say = 20, _again = 8;
    void Look(float dt) { _has.Clear(); foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && h.Hair189 > 0) { Wear(h, dt); _has.Add(h); } }
    public override void JoinerTick(float dt) { if (Tick70 % 20 == 0) Look(20 / 70f); }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx == "water") { Spray(a[0] > 0); return; } if (fx != "npc" || a.Length < 5) return; var at = new Vector3(a[0], a[1], a[2]);
        var h = NpcHuman.All.Where(n => GodotObject.IsInstanceValid(n) && n.GlobalPosition.DistanceTo(at) < 1.6f && (a[3] > 0 || n.Hair189 > 0)).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault(); if (h == null) return; if (a[3] > 0) h.Hair189 = Mathf.Max(h.Hair189, a[3]); else { h.Hair189 = 0; Shed(h); }
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (_spray > 0 && (_spray -= dt) <= 0) Fx("water", 0); if (_spray > 0 && _spray < 2.2f && _spray + dt >= 2.2f) Rinse(); if (Annex.PhotoMode || Tick70 % 35 != 0) return; Look(0.5f);
        foreach (var h in _has.ToList())
        {
            if (h.Treated189 > 0 && (h.Treated189 -= 0.5f) <= 0) { SayNear(h, $"It comes off {h.DisplayName}'s head all at once, and lies on the floor, and stops.", 5); Clean(h); continue; }
            if (h.IsDead || h.Hair189 < 0.3f) continue; foreach (var o in NpcHuman.All) if (o != h && Wants(o) && o.Hair189 <= 0 && o.GlobalPosition.DistanceTo(h.GlobalPosition) < 0.8f && Rnd(0, 1) < 0.05f) { Give(o); break; }
        }
        if ((_again -= 0.5f) <= 0 && Players.Multi) { _again = 8; foreach (var h in _has) if (GodotObject.IsInstanceValid(h)) FxRelay?.Invoke(Number, "npc", new[] { h.GlobalPosition.X, h.GlobalPosition.Y, h.GlobalPosition.Z, h.Hair189, 0f }); }
        if ((_say -= 0.5f) > 0) return; _say = Rnd(24, 44); var t = _has.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.KnockedOut <= 0 && h.Autonomous && h.Hair189 > 0.6f && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 5);
        if (t != null) SayNear(t, $"{t.DisplayName}: \"{(t.Type == NpcHuman.Kind.ClassD ? Of("I've been bald eleven years. Look at this!", "It likes that. When you scratch it. Go on.", "Don't stare. It stares back.") : Of("Is it me, or is it windy?", "I only came in for the kettle, and now I've got this.", "It's stopped falling in my eyes. It asks first."))}\"", 5);
    }

    // ---------------------------------------------------------------- the things that get rid of it

    float _spray; CpuParticles3D? _water; AudioStreamPlayer3D? _rush;
    void Pull() { if (_spray > 0) return; _spray = 6; Fx("water", 1); }
    void Spray(bool on)
    {
        if (_water == null || !GodotObject.IsInstanceValid(_water)) { _water = new CpuParticles3D { Name = "Water189", Amount = 260, Lifetime = 0.55f, Emitting = false, Position = Under + new Vector3(0, 2.5f, 0), EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.09f, 0.01f, 0.38f), Direction = Vector3.Down, Spread = 14, InitialVelocityMin = 2.6f, InitialVelocityMax = 3.6f, Gravity = Vector3.Down * 9.8f, Mesh = new BoxMesh { Size = new Vector3(0.006f, 0.085f, 0.006f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.92f, 0.98f, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha } } }; Root.AddChild(_water); }
        _water.Emitting = on; if (_rush == null || !GodotObject.IsInstanceValid(_rush)) _rush = Loop(AnnexMesh.AssetPath("shower081.wav"), Under + Vector3.Up * 2, 7); if (_rush != null) { if (on) _rush.Play(); else _rush.Stop(); } if (on) Sound("SFX\\General\\Hiss.ogg", Under + Vector3.Up * 2, 6, 0.8f);
    }
    bool In(Vector3 l) => Mathf.Abs(l.X - Under.X) < 0.75f && Mathf.Abs(l.Z - Under.Z) < 0.95f;
    void Rinse()
    {
        foreach (var p in Players.All) if (p.KillTimer >= 0 && In(L(p.GlobalPosition))) using (Players.FocusOn(p)) { if (_hair <= 0) { _treat = 0; Say("You're wet through. It smells of swimming baths.", 4); } else if (_treat > 0) Cure("It lets go. It goes down the grating in one piece, and it doesn't look back."); else Say("It enjoys that. It'll take more than water: there's something for it in a brown bottle on the bench.", 6); }
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && h.Treated189 > 0 && In(L(h.GlobalPosition))) Clean(h);
    }
    public override bool UseItem(ItemNode it)
    {
        switch (it.Data.TempName)
        {
            case Brush: if (_hair > 0) Say("You brush it. It brushes back.", 4); else { Say(Covered(Player) ? "You'd have to take the suit off for that." : "You run it through your hair, or over where your hair would be. One of the hairs in it doesn't come out again.", 6); if (!Covered(Player)) Catch("the brush"); } return true;
            case Agent: if (_hair <= 0) Say("The label says: rub well in, stand under the shower, do not be sentimental about it. You haven't got it.", 6); else { _treat = 180; Say("You rub it in. It holds perfectly still. Now for the shower, before it dries: three minutes, the label says.", 7); } Sound("SFX\\Interact\\PickItem0.ogg", PlayerLocal, 3); return true;
            case Clippers: Sfx.Play2D(Player, AnnexMesh.AssetPath("clip189.wav"), 0.8f); if (!Cure("You take it all off. The pieces crawl a little way, in different directions, and stop. Your head's cold.")) Say("There's nothing on your head that shouldn't be there.", 4); return true;
        }
        return false;
    }
    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName is not (Agent or Clippers or Brush)) return false; var eye = Player.Camera.GlobalPosition; var dir = -Player.Camera.GlobalBasis.Z; NpcHuman? best = null; float bd = 2.3f;
        foreach (var h in NpcHuman.All) { if (!GodotObject.IsInstanceValid(h) || h.Vanished || h.IsDead || !h.IsVisibleInTree()) continue; for (int i = 0; i < 3; i++) { var d = h.GlobalPosition + Vector3.Up * (i * 0.4f - 0.1f) - eye; float l = d.Length(); if (l < bd && d.Dot(dir) > 0.93f * l && AnnexWorld.Clear(A, eye, eye + d * 0.9f)) { bd = l; best = h; } } }
        if (best == null) return false; if (held.Data.TempName == Brush) { if (!Wants(best)) { Say("Not through that helmet.", 3); return true; } SayNear(best, best.Hair189 > 0 ? $"{best.DisplayName}: \"It's had its hundred strokes today, thanks.\"" : $"{best.DisplayName}: \"What are you... oh. Oh, that's rather nice.\"", 5); Give(best); return true; }
        if (best.Hair189 <= 0) { Say("Theirs is only hair.", 3); return true; } if (held.Data.TempName == Clippers) { Sfx.Play3D(best, AnnexMesh.AssetPath("clip189.wav"), 6); SayNear(best, $"{best.DisplayName}: \"Aw. I was getting used to it.\"", 5); Clean(best); } else { best.Treated189 = 20; SayNear(best, $"{best.DisplayName}: \"Ooh, that's cold. It doesn't like that.\"", 5); } return true;
    }

    // ---------------------------------------------------------------- the lab, the airlock, the test room

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.74f, 0.78f, 0.77f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.7f, 0.73f, 0.72f)), w, AnnexKit.Mat("ceiling.jpg"), H);
        float dh = hw + Dx - Annex.DoorHoleW / 2; Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, w, new AnnexKit.Hole(dh, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 0.4f, 3.8f, 1.0f, 2.2f, true)); Partition(new Vector3(-hw, 0, Z2), new Vector3(X1, 0, Z2), H, w, new AnnexKit.Hole(dh, Annex.DoorHoleW, 0, Annex.DoorHoleH)); Partition(new Vector3(X1, 0, Z1), new Vector3(X1, 0, Z2), H, w, new AnnexKit.Hole(0.75f, 1.0f, 1.1f, 2.1f, true));
        Door(new Vector3(Dx, 0, Z1), 0, 3).Vertical = true; Door(new Vector3(Dx, 0, Z2), 0, 0).Vertical = true;
        Kit.Light(new Vector3(-1.9f, H - 0.12f, 2.5f), new Color(0.95f, 0.97f, 1f), 3.2f, 7.5f); Kit.Light(new Vector3(2.1f, H - 0.12f, 2.5f), new Color(0.95f, 0.97f, 1f), 3.2f, 7.5f); Kit.Light(new Vector3(Dx + 1.1f, H - 0.12f, 6.05f), new Color(0.8f, 0.95f, 1f), 1.6f, 4f); Kit.Light(new Vector3(1.7f, H - 0.12f, 6.8f), new Color(1f, 0.96f, 0.88f), 3.6f, 7.5f); Kit.Light(new Vector3(-1.6f, H - 0.12f, 9.6f), new Color(1f, 0.96f, 0.88f), 2.8f, 7f);
        // the lab
        Model("bench189", new Vector3(hw - 0.36f, 0, 2.7f), 90); Kit.Collider(new Vector3(hw - 0.36f, 0.445f, 2.7f), new Vector3(0.7f, 0.89f, 1.8f)); Model("stool121", new Vector3(hw - 1.1f, 0, 2.5f), 20, true); Turn(Item("Treatment 189-A", Agent, new Vector3(hw - 0.3f, 0.895f, 3.3f)), 70); Turn(Item("Treatment 189-A", Agent, new Vector3(hw - 0.46f, 0.895f, 3.22f)), 120); Turn(Item("Hair Clippers", Clippers, new Vector3(hw - 0.55f, 0.895f, 1.95f)), 60);
        ClickBox(new Vector3(hw - 0.36f, 1.08f, 2.4f), new Vector3(0.18f, 0.18f, 0.14f), 2.2f, () => A.Ui.ShowPicture(AnnexMesh.Tex("slide189.jpg").AlbedoTexture, "Two of these are hair.")); foreach (float x in new[] { -3.95f, -3.1f }) Model("freezer189", new Vector3(x + 0.0f, 0, WallT + 0.42f), 180, true); ClickBox(new Vector3(-3.5f, 1.1f, WallT + 0.7f), new Vector3(0.8f, 0.9f, 0.1f), 2.2f, () => Say("Trays of it, each labelled with a name and a date. At minus forty it lies flat, like anybody's.", 6));
        Model("desk", new Vector3(-hw + 0.55f, 0, 3.0f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.45f, 0, 3.0f), 92, 1f, true); Turn(Doc("Document SCP-189", DocText, new Vector3(-hw + 0.62f, 0.79f, 2.7f)), 86); Turn(Doc("Notes on 189-31", Notes, new Vector3(-hw + 0.6f, 0.79f, 3.3f)), 97);
        WallMount(Kit.Plate("SUITS BEYOND THIS DOOR.\nSHOWER ON THE WAY OUT. EVERY TIME.", new Vector3(-1.45f, 1.7f, Z1 - WallT / 2 - 0.014f), 180, 0.62f, AnnexPlates.Style.Danger), "189 suits"); WallMount(Kit.Plate("DO NOT BORROW COMBS", new Vector3(2.0f, 1.75f, WallT + 0.014f), 0, 0.8f, AnnexPlates.Style.Caution), "189 combs");
        Item("Hazmat Suit", "hazmatsuit", new Vector3(-0.3f, 0.05f, 4.2f)); Item("Hazmat Suit", "hazmatsuit", new Vector3(0.35f, 0.05f, 4.2f)); Human(NpcHuman.Kind.Clerk, new Vector3(1.7f, 0, 3.6f), 0, "Dr. Wickham").PostIn(this, 0);
        // the airlock
        Model("shower189", new Vector3(-hw + 0.03f, 0, 6.05f), -90); var pull = new Vector3(-hw + 0.1f, 1.2f, 6.05f); ClickBox(pull, new Vector3(0.12f, 0.12f, 0.14f), 2.3f, Pull); WallMount(Kit.Plate("189-A IN. PULL. COUNT TO TEN.", new Vector3(-hw + 0.014f, 1.75f, 6.05f + 0.55f), 90, 0.5f, AnnexPlates.Style.White), "189 pull");
        // the test room: the head, the brush, and somebody who volunteered
        Model("table190", Table, 0); Kit.Collider(Table + new Vector3(0, 0.3775f, 0), new Vector3(1.5f, 0.755f, 0.85f)); Model("head189", Table + new Vector3(0, 0.756f, 0), 12); _wig = AnnexHair.ForDisplay(3); Root.AddChild(_wig); var hb = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(12), 0)); _wig.Transform = new Transform3D(hb, Table + new Vector3(0, 0.756f, 0) + hb * _wig.Position);
        ClickBox(Table + new Vector3(0, 1.0f, 0), new Vector3(0.14f, 0.2f, 0.14f), 2.1f, () => { if (_hair > 0) Say("They've met. They wave.", 4); else { Say(Covered(Player) ? "It pushes up against your glove like a cat." : "It pushes up against your hand like a cat. When you take your hand away, some of it comes too.", 6); if (!Covered(Player)) Catch("the head"); } });
        Turn(Item("Hairbrush", Brush, Table + new Vector3(0.45f, 0.757f, -0.12f)), 35); Model("cot189", new Vector3(3.9f, 0, 10.2f), 0, true); Model("locker", new Vector3(-hw + 0.35f, 0, 10.6f), -90, true); foreach (float x in new[] { -1.2f, -0.3f }) Model("chair177", new Vector3(x, 0, 10.7f), 178 + x * 4, true);
        _man = Human(NpcHuman.Kind.ClassD, new Vector3(2.6f, 0, 9.6f), 25, "D-4189"); _man.State = 99; _man.SetFrame(210); _man.Hair189 = 1; _man.CustomTalk = Talk; if (Annex.PhotoMode) _man.Visible = false;
        WallMount(Kit.Plate("VOLUNTEER: DO NOT TOUCH.\nHE KEEPS ASKING. STILL NO.", new Vector3(1.2f, 1.75f, Depth - 0.014f), 180, 0.95f, AnnexPlates.Style.White), "189 volunteer");
    }
    NpcHuman? _man; Node3D _wig = null!;
    void Talk() => A.Ui.ShowDialog("D-4189", _hair > 0 ? "Hey! Yours is coming in lovely." : "Feel that. Go on, it doesn't bite. They said it'd be somebody's hair for a week, and I said, well, it's more than I've had since I was thirty.", new[] { _hair > 0 ? "How do I get it off?" : "Touch it.", "What does it do?", "I'll leave you to it." }, k =>
    {
        if (k == 1) Say("D-4189: \"Moves about. Has a look at people. That's all. Eats a bit of what comes off your scalp, the doctor says. I've had worse lodgers.\"", 8); else if (k == 0 && _hair > 0) Say("D-4189: \"Brown bottle on the bench, then stand under the water. Or there's clippers. I won't have clippers in here.\"", 8); else if (k == 0) { Say(Covered(Player) ? "It pats your glove." : "It takes hold of your finger, quite gently. It's warm.", 5); if (!Covered(Player)) Catch("D-4189"); }
    });

    // ---------------------------------------------------------------- saves and tests

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("189")] = Live.Of(string.Join("/", A.Humans.Where(h => GodotObject.IsInstanceValid(h) && h.Hair189 > 0 && h != _man).Select(h => h.DisplayName)), _man != null && GodotObject.IsInstanceValid(_man) && _man.Hair189 > 0);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "189", 2, out var s)) return; var n = s.S(0).Split('/', StringSplitOptions.RemoveEmptyEntries).ToHashSet(); foreach (var h in A.Humans) if (GodotObject.IsInstanceValid(h) && h != _man && n.Contains(h.DisplayName)) h.Hair189 = 1; if (!s.B(1) && _man != null) { _man.Hair189 = 0; Shed(_man); } }
    public override string Describe() => $"hair {_hair:0.00} treat {_treat:0} shown {Player.Hair189:0.00} gear {Player.Gear.HasFlag(GearBits.Hair)} people {string.Join(", ", NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && h.Hair189 > 0).Select(h => $"{h.DisplayName} {h.Hair189:0.0}{(h.HairOn != null && GodotObject.IsInstanceValid(h.HairOn) ? "" : " NOT WORN")}"))} spray {_spray:0.0}";
    int _tst; readonly List<PlayerAvatar> _me = new(); public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 189 {arg}: {s}"); _tst++; ItemNode Get(string n, string t) { var i = Inv.Slots.FirstOrDefault(x => x?.Data.TempName == t); if (i == null) { i = Item(n, t, PlayerLocal + Vector3.Up); Inv.PickItem(i); } return i; }
        void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.SetPitch(0); }
        switch (arg)
        {
            // the brush, then the bottle and the shower
            case "wash": if (_tst == 1) { Go(Under); UseItem(Get("Hairbrush", Brush)); } if (_tst == 4) Pull(); if (_tst == 18) UseItem(Get("Treatment 189-A", Agent)); if (_tst == 19) Pull(); P($"{Describe()} | {Messages.Text}"); break;
            case "clip": if (_tst == 1) { Go(new Vector3(0, 0, 3)); Catch("test"); } if (_tst == 5) UseItem(Get("Hair Clippers", Clippers)); P($"{Describe()} | {Messages.Text}"); break;
            case "suit": if (_tst == 1) { Go(new Vector3(0, 0, 3)); Player.WearingHazmat = 1; Catch("test"); P($"{Describe()} | {Messages.Text}"); Player.WearingHazmat = 0; } break;
            // from the volunteer to you and to a crowd (a guard's helmet keeps it off)
            case "spread": if (_tst == 1) { Go(new Vector3(2.0f, 0, 9.2f)); for (int i = 0; i < 6; i++) { var h = Human((NpcHuman.Kind)(i % 3), new Vector3(1.0f + i % 3 * 0.55f, 0, 8.6f + i / 3 * 0.6f), 0, $"Test{i} {(NpcHuman.Kind)(i % 3)}"); h.State = 99; } _man!.State = 99; _man.GlobalPosition = W(new Vector3(1.6f, 0.64f, 9.0f)); } if (_tst % 4 == 0) P($"man {_man!.GlobalPosition.DistanceTo(Player.GlobalPosition):0.00} m kill {Player.KillTimer} "+$"{Describe()} | {Messages.Text}"); break;
            case "touch": if (_tst == 1) Player.Teleport(_man!.GlobalPosition + new Vector3(0, 0.02f, 0.75f), 0); P($"{(_man!.GlobalPosition - Player.GlobalPosition):0.00} {Describe()} | {Messages.Text}"); break;
            // everybody who can have it, and both players' bodies, side by side
            case "show": if (_tst == 1) { for (int i = 0; i < 6; i++) { var h = Human(i % 2 == 0 ? NpcHuman.Kind.ClassD : NpcHuman.Kind.Clerk, new Vector3(-2.9f + i * 0.75f, 0, 8.7f), 0, "Look" + i); h.State = 99; h.Hair189 = 1; } for (int b = 0; b < 2; b++) { var q = PlayerAvatar.Preview(Root, "Me" + b, new CoopLook(b == 1, b, 0)); q.Position = new Vector3(1.6f + b * 0.75f, 0.75f, 8.7f); q.PreviewGear = GearBits.Hair; _me.Add(q); } } break;
            default: P(Describe()); break;
        }
    }

    // ---------------------------------------------------------------- papers

    const string DocText = "Item #: SCP-189\n\nObject Class: Safe\n\nSpecial Containment Procedures: Specimens of SCP-189 are kept in sealed cabinets below freezing. Anybody working with a live one wears a sealed suit, and goes through a chemical shower on the way out. Combs, brushes, hats and towels are not to be shared. An infested person is treated with agent 189-A and then rinsed; it takes minutes.\n\nDescription: SCP-189 is a parasitic worm that lives in the follicles of mammals and looks, to anyone, like the hair that used to be there. Under a light microscope it's hair. Under an electron microscope it has eyes.\n\nIt's passed on by touch. The young take two or three days to grow in a natural case; the laboratory strain, 189-31, takes under a minute. Over eighty per cent of the follicles may be taken before the host notices anything, and most hosts never do. They tend to say that their hair has never looked better.\n\nIt takes no more from the host than hair does. The present strain has been observed to do no harm of any kind.\n\nIt moves. In a new host it moves only when nobody's looking. In 189-31 it no longer troubles to wait.\n\nDiscovery: reported by a dog owner who noticed that the dog's coat was turning to look at the door before the dog did.";
    const string Notes = "189-31\n(Dr. I. Wickham, team lead)\n\n- It'll take a bald head. In fact it seems to like one.\n- It prefers company. Two hosts sat side by side ended up plaited together. Scissors.\n- It can tell who's talking.\n- Helmets stop it. Suits stop it. Being careful doesn't.\n\nGot rid of by: 189-A and a rinse, or cut it all off. The cut ends don't root.\n\nD-4189 has asked if he can keep his. I've said I'll think about it. It had its head on one side when I said it.\n\nTO WHOEVER HAS BEEN USING THE BRUSH IN THE TEST ROOM: that is what it's THERE for. That's why it's IN there.";
}
