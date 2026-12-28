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
/// SCP-172 "The Gearman" (Dr Gears). User-approved card 2026-12-22: a clockwork man in 1860s dress, run down in his iron box. Wound with
/// the key round his neck he says good day in Russian and then in English, and comes along, for eight minutes a winding. The module in his
/// chest is his trade: engineer (locks, and mending things), medic, soldier; those three in his cabinet, the caretaker and the king
/// hidden about the site. A few hard knocks break him for good. Guards ask him, politely, to come home. He's quite sure he's a man.
/// </summary>
public sealed class Scp172 : AnnexModule
{
    public override string Number => "172";
    public override string Title => "The Gearman";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.6f;
    public override float Depth => 7.8f;
    public override int EntranceKey => 4;   // the article: overseen by at least one class 4 operative

    const float H = 3f, Full = 480; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static readonly Vector3 Box = new(-2.6f, 0.04f, 7.35f), Home = new(-1.6f, 0, 5.4f);
    static readonly (string id, string name, string look)[] Mods = { ("engineer", "Module: Engineer", "a toothed wheel"), ("medic", "Module: Medic", "a cross"), ("soldier", "Module: Soldier", "crossed sabres"), ("caretaker", "Module: Caretaker", "a kettle"), ("king", "Module: King", "a crown") };
    static string Tmp(int i) => "mod172" + Mods[i].id; static int Of(string temp) { for (int i = 0; i < 5; i++) if (Tmp(i) == temp) return i; return -1; }
    public override (Vector3 eye, Vector3 at) Photo => (Box + new Vector3(0.35f, 0.02f, -2.2f), Box + new Vector3(0, 1.62f, 0));
    public override float? PhotoFov => 38;
    public static void RegisterItems() { for (int i = 0; i < 5; i++) ItemTemplates.Register(Mods[i].name, Tmp(i), "annexgen:" + Tmp(i), "annexgen:icon:" + Tmp(i), "", 1f / Units.BlitzToMeters).Snd(2); }

    NpcHuman? _him; Node3D _doorL = null!, _doorR = null!; bool _open, _met, _placed, _gone; float _spring, _t, _open01, _care, _shot, _led, _ledCd, _mend, _say = 40, _lastHp = 100; int _mod = -1; readonly bool[] _took = new bool[3];

    public override void Build()
    {
        float hw = Width / 2; Shell(AnnexKit.Mat("wood.jpg", new Color(0.95f, 0.85f, 0.75f)), AnnexKit.Mat("whitewall.jpg", new Color(0.62f, 0.6f, 0.5f)), AnnexKit.Mat("ceiling.jpg", new Color(0.8f, 0.76f, 0.7f)), H);
        foreach (var (x, z, e) in new[] { (-1.7f, 5.6f, 1.9f), (1.8f, 5.4f, 1.8f), (0f, 1.9f, 1.8f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(1f, 0.85f, 0.64f), e, 8f);
        Model("rug002", new Vector3(0, 0, 4.4f), 0); Model("crate172", new Vector3(Box.X, 0, Box.Z), 0); foreach (int s in new[] { -1, 1 }) Kit.Collider(new Vector3(Box.X + s * 0.41f, 1.07f, Box.Z), new Vector3(0.04f, 2.14f, 0.7f)); Kit.Collider(new Vector3(Box.X, 1.07f, Box.Z + 0.33f), new Vector3(0.8f, 2.14f, 0.04f));
        Model("drafting172", new Vector3(0.1f, 0, Depth - 0.75f), 0, true); Model("stool121", new Vector3(0.2f, 0, Depth - 1.55f), 0, true); Model("bench172", new Vector3(hw - 0.004f, 0, 5.3f), 90); Kit.Collider(new Vector3(hw - 0.33f, 0.45f, 5.3f), new Vector3(0.66f, 0.9f, 1.8f)); Model("bookshelf114", new Vector3(-hw + 0.004f, 0, 5.2f), -90); Kit.Collider(new Vector3(-hw + 0.17f, 1f, 5.2f), new Vector3(0.34f, 2f, 1f)); Model("armchair002", new Vector3(-hw + 0.65f, 0, 3.6f), -68, true); Model("floorlamp126", new Vector3(-hw + 0.35f, 0, 2.7f), 0);
        var cab = WallMount(Model("modcab172", new Vector3(2.2f, 1.5f, Depth - 0.004f), 0), "172 cabinet"); _doorL = (Node3D)cab.FindChild("DoorL", true, false); _doorR = (Node3D)cab.FindChild("DoorR", true, false); ClickBox(new Vector3(2.2f, 1.5f, Depth - 0.2f), new Vector3(0.45f, 0.31f, 0.06f), 2.2f, () => Say(Awake ? "Locked. He's looking at the lock too, and then, politely, at you." : "Locked, and the key isn't on the shelf. Whoever opens this for them, it isn't done with a key.", 6), () => !_open);
        for (int i = 0; i < 3; i++) { int k = i; var m = Model(Tmp(i), new Vector3(2.2f + 0.16f * (1 - i), 1.5f - 0.18f, Depth - 0.105f), 0); m.Name = "Peg" + i; ClickBox(new Vector3(2.2f + 0.16f * (1 - i), 1.5f - 0.11f, Depth - 0.105f), new Vector3(0.06f, 0.08f, 0.06f), 2f, () => { if (Inv.FreeSlot() < 0) { Say("You cannot carry any more items.", 4); return; } _took[k] = true; m.Visible = false; Inv.PickItem(Item(Mods[k].name, Tmp(k), PlayerLocal + Vector3.Up * 0.3f)); }, () => _open && !_took[k]); _peg[i] = m; }
        Model("desk", new Vector3(hw - 0.55f, 0, 2.2f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 2.2f), -88, 1f, true); Turn(Doc("Document SCP-172", DocText, new Vector3(hw - 0.6f, 0.79f, 2.45f)), -84); Turn(Doc("Document 172-2", Modules172, new Vector3(hw - 0.62f, 0.79f, 1.92f)), -97);
        WallMount(Kit.Plate("SCP-172\nHE IS NOT TO BE TOLD.\n(HE HAS BEEN TOLD. HE LAUGHED.)", new Vector3(-1.9f, 1.65f, WallT + 0.014f), 0, 0.8f, AnnexPlates.Style.White), "172 told"); WallMount(Kit.Plate("MODULES: O5 AUTHORIZATION ONLY", new Vector3(2.2f, 2.03f, Depth - 0.014f), 180, 0.7f, AnnexPlates.Style.Danger), "172 modules");
        _him = Human(NpcHuman.Kind.ClassD, Box, 0, "SCP-172"); _him.Reskin("gear172.jpg"); _him.CustomTalk = Talk; _him.Health = _him.MaxHealth = 60; Stop();
    }
    readonly Node3D[] _peg = new Node3D[3]; bool Awake => _him != null && _spring > 0 && !_him.IsDead; string He => "SCP-172";

    // ---------------------------------------------------------------- winding

    /// <summary>Run down: he stands as he was, and nothing in him moves.</summary>
    void Stop() { if (_him == null) return; _spring = 0; _him.LeaveParty(); _him.Role = HumanRole.None; _him.State = 99; _him.CurrSpeed = 0; _him.Anchored = true; _him.NoGroup = true;   // (NoGroup keeps them out of the player's party too)
        }
    void Start() { if (_him == null) return; _him.Anchored = false; _him.NoGroup = false; _him.State = 0; _him.MakeAutonomous(HumanRole.Scientist, W(Home), 4); _him.JoinParty(); }
    void Wind()
    {
        if (_him == null || _him.IsDead) return; bool first = !_met, was = _spring > 0; _spring = Full; _met = true; Sfx.Play3D(_him, AnnexMesh.AssetPath("wind172.wav"), 9); if (Log) GD.Print($"[172] wound, was running {was}"); if (was) { Say("A dozen turns. \"Oh,\" says SCP-172. \"Thank you. I was rather tired.\"", 6); return; }
        Start(); Say(first ? "\"Zdravstvuyte!\" He sees your face, and presses a hand to his chest. Something clicks. \"Good day! I'm so sorry. Have you seen the boy? No? No matter.\"" : "\"Good day! I must have dropped off.\" He straightens his necktie. \"Where were we going?\"", 9);
    }

    // ---------------------------------------------------------------- talking to him

    void Talk()
    {
        if (_him == null) return; if (_him.IsDead) { Say("Wheels, silk, broken glass. A little spring goes on turning for a while.", 6); return; } var o = new List<(string t, Action a)>(); if (!Awake) { o.Add(("Wind him up. (The key's on the chain round his neck.)", Wind)); if (Inv.Slots.Any(s => s != null && Of(s.Data.TempName) >= 0)) o.Add(("Open the hatch in his chest.", Hatch)); o.Add(("Leave him.", () => { })); A.Ui.ShowDialog("SCP-172", "He stands with his chin on his chest. No breath. There's a keyhole at the back of his collar.", o.Select(x => x.t).ToArray(), i => { if (i >= 0 && i < o.Count) o[i].a(); }); return; }
        if (_led > 0) o.Add(("Stay with me.", () => { _led = 0; _ledCd = 240; _him.Errand = null; _him.PartyWait = false; Say("\"Gladly. I only didn't like to seem rude.\"", 5); })); else o.Add((_him.PartyWait ? "Come with me, please." : "Wait here, please.", () => { _him.PartyWait = !_him.PartyWait; Say(_him.PartyWait ? "\"Of course. I shall stand just here.\"" : "\"Of course! After you.\"", 4); }));
        if (_mod == 0) { o.Add(("Would you open that door?", OpenDoor)); if (Inv.Slots.Any(Flat)) o.Add(("Could you mend my things?", Mend)); } if (_mod == 1) o.Add(("I'm hurt.", Doctor)); if (!_open && _him.GlobalPosition.DistanceTo(W(new Vector3(2.2f, 0, 7f))) < 5) o.Add(("Could you open the cabinet?", () => { _open = true; Sound(AnnexMesh.AssetPath("pick172.wav"), new Vector3(2.2f, 1.5f, Depth - 0.2f), 6); Say("He puts two fingers to the lock and it's open. \"They will keep losing the key,\" he says. \"I made them another. They lost that.\"", 8); }));
        if (Inv.Slots.Any(s => s != null && Of(s.Data.TempName) >= 0)) o.Add((_mod < 0 ? "Hold still a moment. (Put a module in.)" : $"Hold still a moment. (Change the {Mods[_mod].id}.)", Hatch)); if (_spring < Full * 0.7f) o.Add(("Let me wind you.", Wind)); o.Add(("Do you know what you are?", () => Say(Rng.Next(3) switch { 0 => "\"A Russian, I believe. A bachelor. A little stiff in the mornings.\"", 1 => "\"They showed me a photograph once of the inside of a clock, and said it was me. Doctors have the oddest humour.\"", _ => "\"A man, I hope! What an idea.\" He laughs. It lasts exactly as long as it did last time.\"".TrimEnd('"') }, 8))); o.Add(("Nothing, thank you.", () => { }));
        string mood = _spring < 60 ? "\"Forgive me. I'm so very... tired.\"" : _mod switch { 0 => "\"Good day! What a beautiful lock you have on that door.\"", 1 => "\"Good day! Tongue out, please. No? Later, then.\"", 2 => "\"Sir.\" He's standing straighter than he was.", 3 => "\"There you are. Have you eaten?\"", 4 => "\"You may speak.\"", _ => "\"Good day! How may I be of use?\"" }; A.Ui.ShowDialog("SCP-172", mood, o.Select(x => x.t).ToArray(), i => { if (i >= 0 && i < o.Count && Awake) o[i].a(); });
    }
    void Hatch()
    {
        var have = Inv.Slots.Where(s => s != null && Of(s!.Data.TempName) >= 0).Select(s => s!).ToList(); var o = have.Select(s => s.Data.Name).ToList(); if (_mod >= 0) o.Add("Only take this one out."); o.Add("Shut it again."); A.Ui.ShowDialog("SCP-172", "A little door under the shirt front, and more moving parts behind it than you can look at. In the middle there's a round socket" + (_mod >= 0 ? $" with a drum in it. The sign on its band is {Mods[_mod].look}." : ", empty."), o.ToArray(), i =>
        {
            if (_him == null || i < 0 || i >= have.Count + (_mod >= 0 ? 1 : 0)) return; int old = _mod; if (i < have.Count && have[i] is { } it && GodotObject.IsInstanceValid(it)) { _mod = Of(it.Data.TempName); Inv.RemoveItem(it); } else _mod = -1; if (old >= 0) Inv.PickItem(Item(Mods[old].name, Tmp(old), PlayerLocal + Vector3.Up * 0.3f)); Sfx.Play3D(_him, AnnexMesh.AssetPath("module172.wav"), 7); if (Log) GD.Print($"[172] module {(_mod < 0 ? "none" : Mods[_mod].id)}");
            Say(!Awake ? "It seats itself with a click." : _mod switch { 0 => "Click. His eyes go to the nearest hinge. \"Now who,\" he says, \"hung THAT?\"", 1 => "Click. He takes your wrist, and counts under his breath.", 2 => "Click. He looks at the door, then the other door, and moves you a little to the left.", 3 => "Click. \"You look done in,\" he says. \"Sit. No? Then I'll come along.\"", 4 => "Click. He grows about an inch. \"We are pleased,\" he says.", _ => "He blinks. \"I had something to do,\" he says. \"I'm sure I did.\"" }, 6);
        });
    }
    static bool Flat(ItemNode? s) => s != null && s.Data.TempName is "bat" or "18vbat" or "nvgoggles" or "supernv" or "radio" or "nav" or "nav310" or "navulti" && s!.Data.State < 60;
    void Mend() { int n = 0; foreach (var s in Inv.Slots) if (Flat(s)) { s!.Data.State = 100; n++; } _mend = 60; Sfx.Play3D(_him!, AnnexMesh.AssetPath("module172.wav"), 7); Say(n > 1 ? "He has them open, and shut, and back in your hands. \"I took the liberty,\" he says, \"of a small spring.\"" : "He has it open, and shut, and back in your hand. \"I took the liberty,\" he says, \"of a small spring.\"", 6); }
    void Doctor()
    {
        if (_care > 0) { Say("\"Rest a little first. I've done what there is to do.\"", 5); return; } if (Player.Injuries < 0.2f && Player.Bloodloss < 5) { Say("\"But there's nothing the matter with you! Fresh air. Cabbage.\"", 5); return; } _care = 100; Player.Injuries = Mathf.Max(0, Player.Injuries - 1.6f); Player.Bloodloss = Mathf.Max(0, Player.Bloodloss - 45); Sfx.Play3D(_him!, AnnexMesh.AssetPath("module172.wav"), 6); Say("Small, neat stitches, faster than you can follow. \"There. As good as new,\" he says, as if that were an ordinary thing to be.", 7);
    }
    /// <summary>The door you're looking at, or the nearest: he walks to it, and no lock holds him. Glue does.</summary>
    void OpenDoor()
    {
        var eye = Player.Camera.GlobalPosition; var look = -Player.Camera.GlobalBasis.Z; DoorNode? best = null; float bs = 0; foreach (var d in A.Facility.Doors) { if (d.Gone || d.Open || d.IsElevatorDoor > 0 || d.Data.Kind == 3) continue; var to = d.GlobalPosition + Vector3.Up - eye; float l = to.Length(); if (l > 14) continue; float s = look.Dot(to / l) * 2 - l * 0.08f; if (best == null || s > bs) { best = d; bs = s; } }
        if (best == null) { Say("\"Which door? They're all quite open.\"", 4); return; } if (best.UseHook != null && Scp170.Sealed(best)) { Say("He runs a thumb down where the crack was. \"No,\" he says, very quietly. \"This isn't a lock. Who did this?\"", 7); return; } var h = _him!; h.PartyWait = false; Say("\"With pleasure.\"", 3); var side = (h.GlobalPosition - best.GlobalPosition).Dot(best.GlobalBasis.Z) > 0 ? 1 : -1; var at = best.GlobalPosition + best.GlobalBasis.Z * side * 0.9f; int go = ++_go; h.Errand = at; h.ErrandDone = () => { if (go != _go || !GodotObject.IsInstanceValid(best) || !Awake) return; Sfx.Play3D(best, AnnexMesh.AssetPath("pick172.wav"), 8); best.Locked = best.Data.Locked = false; best.Open = true; if (best.LinkedDoor is { } l2) { l2.Locked = l2.Data.Locked = false; l2.Open = true; } SayNear(h, "Two fingers, a click. \"After you.\"", 4, 9); if (Log) GD.Print($"[172] opened door {A.Facility.Doors.IndexOf(best)}"); };
    }
    int _go;

    // ---------------------------------------------------------------- what he does on his own

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (_t > 1.4f && !_placed && !Annex.PhotoMode) { _placed = true; Hide(); } float o = Mathf.MoveToward(_open01, _open ? 1 : 0, dt * 1.6f); if (o != _open01) { _open01 = o; float a = Mathf.SmoothStep(0, 1.9f, o); _doorL.Rotation = new Vector3(0, a, 0); _doorR.Rotation = new Vector3(0, -a, 0); }
        if (_him == null || !GodotObject.IsInstanceValid(_him)) return; var h = _him; if (h.IsDead) { if (!_gone) Break(); return; } if (h.Health < _lastHp - 0.5f) { _lastHp = h.Health; Sfx.Play3D(h, AnnexMesh.AssetPath("crack172.wav"), 12); SayNear(h, h.Health < 22 ? "Something in him has come off its spindle. \"It's nothing,\" says SCP-172. \"It's nothing. It's nothing.\"" : "Glass breaks, inside him. \"I say,\" says SCP-172, holding his side. \"How very clumsy of me.\"", 6, 12); } _lastHp = Mathf.Max(_lastHp, h.Health);
        if (_spring <= 0) return; float was = _spring; _spring -= dt; h.Fear = 0; h.Stamina = 100; h.SpeedScale = _spring < 60 ? Mathf.Lerp(0.35f, 1, _spring / 60) : 1; if (was >= 60 && _spring < 60) SayNear(h, "\"I'm a little... tired,\" says SCP-172. His steps have a tick in them.", 6, 12); if (_spring <= 0) { Stop(); Sfx.Play3D(h, AnnexMesh.AssetPath("stop172.wav"), 9); SayNear(h, "SCP-172 stops, one hand half raised. The key on his chain swings, and hangs still.", 7, 14); if (Log) GD.Print("[172] ran down"); return; }
        _care = Mathf.Max(0, _care - dt); _ledCd -= dt; var by = Nearest(h); if (!h.InParty && _led <= 0 && by != null && by.GlobalPosition.DistanceTo(h.GlobalPosition) < 6) h.JoinParty(); if ((_say -= dt) < 0) { _say = Rnd(70, 130); if (_led <= 0) SayNear(h, Idle(), 6, 7); }
        Guards(h, dt); if (_mod == 2 && (_shot -= dt) < 0) { _shot = 0.35f; Soldier(h); } if (_mod == 3) foreach (var p in Players.All) if (p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(h.GlobalPosition) < 6) { p.Sanity = Mathf.MoveToward(p.Sanity, 0, dt * 5); p.Stamina = Mathf.Min(p.MaxStamina, p.Stamina + dt * 4); p.Bloodloss = Mathf.Max(0, p.Bloodloss - dt * 0.25f); } if (_mod == 4) foreach (var g in NpcHuman.All) if (!g.IsDead && g.Role == HumanRole.Guard && g.GlobalPosition.DistanceTo(h.GlobalPosition) < 9 && g.StandDown()) SayNear(g, "The guard lowers their weapon, and looks as surprised as you are. \"...Your Majesty,\" they say.", 6, 12);
    }
    static PlayerController? Nearest(Node3D n) => Players.All.Where(p => p.KillTimer >= 0).OrderBy(p => p.GlobalPosition.DistanceSquaredTo(n.GlobalPosition)).FirstOrDefault();
    string Idle() => _mod switch { 0 => "SCP-172 stops to listen to a wall. \"There's a bearing going, in there,\" he says. \"Eleven years, perhaps twelve.\"", 1 => "\"You ought to sleep,\" says SCP-172. \"Everybody here ought to sleep.\"", 2 => "SCP-172 goes round the corner first. Then he nods.", 3 => "SCP-172 has straightened a picture, picked up a cup, and found nowhere to put it.", 4 => "\"We don't care for this wallpaper,\" says SCP-172. There isn't any wallpaper.", _ => Rng.Next(3) switch { 0 => "\"He was playing with a hoop,\" says SCP-172. \"The boy. I only sat down for a moment.\"", 1 => "SCP-172 hums. It's a tune with eleven notes, and then the same eleven.", _ => "\"What a great many doors,\" says SCP-172, pleased." } };
    /// <summary>A guard who meets him asks him to come home, and he's too well brought up to say no.</summary>
    void Guards(NpcHuman h, float dt)
    {
        if (_led > 0) { _led -= dt; if (_led <= 0) h.Errand = null; return; } if (_ledCd > 0 || _mod == 4 || !h.InParty) return; foreach (var g in NpcHuman.All) { if (g.IsDead || g.Role != HumanRole.Guard || g.KnockedOut > 0 || g.InParty || g.GlobalPosition.DistanceTo(h.GlobalPosition) > 4.5f || !AnnexWorld.Clear(A, g.GlobalPosition + Vector3.Up * 0.6f, h.GlobalPosition + Vector3.Up * 0.6f)) continue; _ledCd = 300; if (h.GlobalPosition.DistanceTo(W(Home)) < 7) return; _led = 200; int go = ++_go; h.Errand = W(Home); h.ErrandDone = () => { if (go != _go) return; _led = 0; h.PartyWait = true; }; SayNear(h, "\"Sir? You shouldn't be out here, sir. Would you mind going back to your room?\" \"Of course,\" says SCP-172. \"How thoughtless of me.\"", 8, 14); if (Log) GD.Print("[172] sent home"); return; }
    }
    /// <summary>The soldier: a little pistol that was in his sleeve. It hurts people who fight you, and gives the others something to think about.</summary>
    void Soldier(NpcHuman h)
    {
        var eye = h.GlobalPosition + Vector3.Up * 0.6f; bool Clear(Node3D n) => AnnexWorld.Clear(A, eye, n.GlobalPosition + Vector3.Up * 0.4f); foreach (var n in NpcHuman.All) if (n != h && !n.IsDead && n.FightsPlayer && !n.InParty && n.GlobalPosition.DistanceTo(eye) < 13 && Clear(n)) { Shoot(h, n); n.Hurt(14); _shot = 1.1f; return; }
        foreach (var t in NpcHuman.AnnexThreats) if (t.Hostile && t.IsActive && t.Target != null && t.Node.GlobalPosition.DistanceTo(eye) < 11 && Clear(t.Node)) { Shoot(h, t.Node); t.Target.Shot(12); _shot = 1.3f; return; } foreach (var m in AnnexVoid.Monsters(A)) if (GodotObject.IsInstanceValid(m) && m.Visible && !AnnexVoid.Holds(m) && m is Npc049 or Npc939 or NpcZombie or Npc966 or Npc860 && m.GlobalPosition.DistanceTo(eye) < 9 && Clear(m)) { Shoot(h, m); AnnexVoid.Stun(m, 1.4f); _shot = 4.2f; return; }
    }
    void Shoot(NpcHuman h, Node3D at) { h.Yaw = YawToward(h.GlobalPosition, at.GlobalPosition); h.ReachR = at.GlobalPosition + Vector3.Up * 0.5f; var tw = A.CreateTween(); tw.TweenInterval(0.6f); tw.TweenCallback(Callable.From(() => { if (GodotObject.IsInstanceValid(h)) h.ReachR = null; })); Sfx.Play3D(h, AnnexMesh.AssetPath("pistol172.wav"), 26); if (Log) GD.Print($"[172] shot at {at.Name}"); }
    void Break() { _gone = true; _spring = 0; var b = Sent(AnnexModels.Make("gears172")!); A.AddChild(b); b.GlobalPosition = new Vector3(_him!.GlobalPosition.X, AnnexWorld.Floor(A, _him.GlobalPosition) + 0.002f, _him.GlobalPosition.Z); Sfx.Play3D(_him, AnnexMesh.AssetPath("break172.wav"), 18); SayNear(_him, "He comes apart like a dropped clock. Wheels run off across the floor. \"Good day,\" says something in the middle of it. \"Good day. Good d\"", 9, 16); if (Log) GD.Print("[172] broken"); if (_mod >= 0) { var it = A.Facility.SpawnItem(Mods[_mod].name, Tmp(_mod), _him.GlobalPosition.X / K, _him.GlobalPosition.Y / K, -(_him.GlobalPosition.Z + 0.4f) / K); _ = it; } }

    /// <summary>The caretaker and the king: beside some papers, wherever the seed says, one well away from the other.</summary>
    void Hide()
    {
        if (!A.InGrid) { for (int i = 3; i < 5; i++) Item(Mods[i].name, Tmp(i), new Vector3(1.2f + (i - 3) * 0.3f, 0.05f, 1.1f)); return; } var papers = A.Facility.Items.Where(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && !i.Data.Hidden && i.Data.TempName == "paper" && A.Facility.RoomAt(i.GlobalPosition) is { } r && !Sim.Map.MapGenerator.IsAnnex(r.Template)).OrderBy(i => i.Data.Id).ToList(); if (papers.Count < 2) return; int h = Math.Abs((A.Facility.Layout?.Seed ?? "").Aggregate(1720, (a, c) => a * 31 + c)); int p0 = h % papers.Count, p1 = (p0 + papers.Count / 2) % papers.Count;
        foreach (var (k, p) in new[] { (3, p0), (4, p1) }) { var at = papers[p].GlobalPosition + new Vector3(-0.12f, 0.06f, 0.06f); A.Facility.SpawnItem(Mods[k].name, Tmp(k), at.X / K, at.Y / K, -at.Z / K); GD.Print($"[172] {Mods[k].id} in {A.Facility.RoomAt(at)?.Template.Name} at {at:0.0}"); }
    }

    public override void SaveLive(Dictionary<string, string> into) { into[Live.Key("172")] = Live.Of(_spring, _mod, _open, _met, _placed, _gone, _took[0], _took[1], _took[2], _care, _ledCd); into[Live.Key("172") + ".him"] = Live.Person(_him); }
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "172", 11, out var s)) return; _spring = s.F(0); _mod = s.I(1); _open = s.B(2); _met = s.B(3); _placed = s.B(4); _gone = s.B(5); for (int i = 0; i < 3; i++) { _took[i] = s.B(6 + i); _peg[i].Visible = !_took[i]; } _care = s.F(9); _ledCd = s.F(10); }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        if (!Live.Back(this, from, ".him", ref _him, items) || _him == null) return; _him.CustomTalk = Talk; _lastHp = _him.Health; if (_him.IsDead) return; if (_spring > 0) { bool wait = _him.PartyWait, inn = _him.InParty; float s = _spring; Start(); _spring = s; if (inn) _him.PartyWait = wait; } else { Stop(); }
    }
    public override void OutTest() { _spring = Full; Start(); _him!.WarpTo(Player.GlobalPosition + new Vector3(0.6f, 0, 0.6f)); }
    public override string Describe() => $"spring {_spring:0} mod {(_mod < 0 ? "-" : Mods[_mod].id)} open {_open} him {(_him == null ? "-" : $"{L(_him.GlobalPosition):0.0} hp {_him.Health:0} party {_him.InParty} wait {_him.PartyWait} dead {_him.IsDead} speed {_him.SpeedScale:0.00} {_him.BrainState}")} led {_led:0} care {_care:0} | {Messages.Text}";
    int _tst; public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 172 {arg}: {s}"); _tst++; if (_tst == 1) { Player.Teleport(W(new Vector3(-0.6f, 0.7f, 4.6f)), Mathf.DegToRad(RootYawDeg + 180)); Wind(); _him!.WarpTo(W(Home)); }
        switch (arg)
        {
            case "walk": if (_tst == 6) Player.Teleport(W(new Vector3(0, 0.7f, -3)), 0); break; case "down": if (_tst == 4) _spring = 8; if (_tst == 24) Wind(); break; case "medic": if (_tst == 3) { _mod = 1; Player.Injuries = 2; Doctor(); P($"injuries {Player.Injuries:0.0}"); } break; case "break": if (_tst == 3) _him!.Hurt(25); if (_tst == 6) _him!.Hurt(60); break;
            case "door": if (_tst == 3) { _mod = 0; if (Entrance != null) { Entrance.Open = false; Entrance.SnapClosed(); Entrance.Locked = Entrance.Data.Locked = true; } Player.Teleport(W(new Vector3(0, 0.7f, 3)), Mathf.DegToRad(RootYawDeg)); } if (_tst == 5) OpenDoor(); if (_tst > 5) P($"entrance open {Entrance?.Open} locked {Entrance?.Locked}"); break;
            case "soldier": if (_tst == 3) { _mod = 2; var n = Human(NpcHuman.Kind.ClassD, new Vector3(1.6f, 0, 3.2f), 0, "D-1720"); n.MakeAutonomous(HumanRole.ClassD, n.GlobalPosition, 0); n.AttackPlayer(true); } break;
            case "guard": if (_tst == 3) { Player.Teleport(W(new Vector3(0, 0.7f, -6)), 0); _him!.WarpTo(W(new Vector3(0.8f, 0, -6))); var g = Human(NpcHuman.Kind.Guard, new Vector3(2.5f, 0, -5), 0, "Guard 172"); g.MakeAutonomous(HumanRole.Guard, g.GlobalPosition, 3); } break; case "talk": if (_tst == 3) Talk(); if (_tst == 5) P($"dialog {A.Ui.DialogOpen}"); break;
        }
        if (_tst % 4 == 0) P(Describe());
    }

    const string DocText = "Item #: SCP-172\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-172 has a furnished study, and is given what he reasonably asks for. An operative with Level 4 clearance is present whenever anybody sees him. If he is found outside he is asked to stop, and taken back. Once run down, he is put into his box until he is next wound.\n\nDescription: SCP-172 looks like a man of 34, 185 cm tall, with black hair and a moustache. He weighs 175 kg. He dresses as people did in the 1860s, and wears a large key on a long chain.\n\nInside, he is clockwork: more than eighteen million parts, brass, steel, glass and silk. **He is wound at the back of the neck.** He is friendly, obedient, and a little repetitive. He can take apart, copy and improve any machine he touches. No lock holds him.\n\nHe is also **very fragile**.\n\nHe believes that he is a man, and nothing we have shown him has changed his mind.\n\n— original article: Dr Gears (CC BY-SA 3.0)";
    const string Modules172 = "DOCUMENT 172-2: MODULES (extract)\n\nForty-six so far. He has made three of them since he came to us. They go in at the chest. They change what he can do, and a little of who he is.\n\nENGINEER   Locks. Anything with a battery. Goes on about hinges.\nMEDIC   Sews better than our surgeons.\nSOLDIER   There is a pistol in the left sleeve. We've looked. It is only there while this one is in.\nCARETAKER   Made everybody in the room feel looked after. Mislaid.\nKING   The guards saluted. All of them. Afterwards they couldn't say why. Mislaid, and I would like to know by whom.\n\nWithout one he's only good company.\n\nA full winding is meant to last eight hours. He was dropped in October. Now it's about EIGHT MINUTES.\n\n- The key to the cabinet is lost again. Ask him.";
}
