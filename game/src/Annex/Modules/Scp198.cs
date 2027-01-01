using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-198 "Cup of Joe" (Soulbane). User-approved card 2026-12-22: the case is empty and the scale is ringing. Somewhere on the site one cup, can or bottle isn't one: it's always half full, and nobody's name is on it.
/// Whoever takes hold of it has hold of it for good. It dries them out, and what's in it is the only thing that helps. SCP-500 lets go of it, and so does a machine that makes you again (SCP-914). When its holder dies it's on
/// the nearest table, as something else. The long gripper picks it up; the tray, the arm and the scale end it. What's in it is grey and is never named (card).
/// </summary>
public sealed class Scp198 : AnnexModule
{
    public override string Number => "198";
    public override string Title => "Cup of Joe";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.8f;
    public override float Depth => 9.4f;
    public override int EntranceKey => 3;   // the case key is Level 3

    public const string Grip = "grip198"; const float H = 3.0f, Z1 = 4.3f, Lasts = 260; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly string[] Names = { "Coffee Mug", "Soda Can", "Water Bottle", "Foam Cup", "Shot Glass" }; static readonly Vector3 Case = new(0.9f, 0, 7.3f), Tray = new(-1.35f, 1.02f, Z1), ArmAt = new(-0.35f, 0, 6.9f);
    public override (Vector3 eye, Vector3 at) Photo => (Case + new Vector3(-0.3f, 1.17f, -0.62f), Case + new Vector3(0, 0.985f, 0)); public override float? PhotoFov => 12;
    static string Real(int f) => "cup198" + AnnexModels23.Forms[f]; static bool IsReal(string t) => t.StartsWith("cup198", StringComparison.Ordinal); static bool IsWare(string t) => t.StartsWith("ware198", StringComparison.Ordinal);
    public static void RegisterItems()
    {
        const float S = 1f / Units.BlitzToMeters; for (int f = 0; f < 5; f++) foreach (var t in new[] { "cup198", "ware198" }) { string n = t + AnnexModels23.Forms[f]; ItemTemplates.Register(Names[f], n, "annexgen:" + n, "annexgen:icon:" + n, "", S).Snd(1); }
        ItemTemplates.Register("Remote Gripper", Grip, "annexgen:grip198", "annexgen:icon:grip198", "", S).Snd(2);
    }

    // ---------------------------------------------------------------- you

    static readonly HashSet<int> _have = new(); /// <summary>It has this player's right hand: nothing that needs two.</summary>
    public static bool Has(PlayerController p) => _have.Contains(p.Slot);
    float _dry, _form1, _sips, _sip, _warn, _fill, _tell, _tunnel, _what; public override string[] Afflictions => new[] { "_dry", "_form1", "_sips", "_fill", "_tunnel", "_what" }; public override string[] PerPlayer => new[] { "_dry", "_form1", "_sips", "_sip", "_warn", "_fill", "_tell", "_tunnel", "_what", "_sick", "_ate", "_much" };
    float _sick, _ate, _much;   // being sick (Sickness): seconds into it, of what, and how much of it
    /// <summary>Seconds from empty to the brim: Safe, Euclid, Keter, Chaos (user 2026-12-31: "fill rate should depend on the difficulty").</summary>
    static readonly float[] FillSecs = { 240, 180, 120, 75 }; static float FillTime => FillSecs[Difficulty.Level];
    void TellFill() { _tell = 5; Fx("fill", Player.Slot, _fill, 1 / FillTime, _what); }
    void Fuse(int f)
    {
        _dry = 0.01f; _form1 = f; _sips = 0; _sip = 1.5f; _warn = 0; _form = f; _item = null; _fill = 0.12f; _have.Add(Player.Slot); Refill(); Inv.SelectedItem = null; var p = Player.GlobalPosition; Fx("hold", Player.Slot, f, p.X, p.Y, p.Z); TellFill(); Player.CameraShake = 6; Player.Injuries += 0.15f;
        Say($"It isn't hot, and it burns. You try to put the {Names[f].ToLowerInvariant()} down and your hand comes with it. There's no line any more between the two. What was in it has gone, and something else is coming up from the bottom. (Right click to drink.)", 9); if (Log) GD.Print($"[198] fused to player {Player.Slot} as {Names[f]}");
    }
    void Free(string how, bool moves = true, bool ended = false) { if (_dry <= 0) return; _dry = 0; _fill = 0; Player.StaminaUse = 1; _have.Remove(Player.Slot); Fx("hold", Player.Slot, ended ? -2 : -1, 0, 0, 0); if (how != "") Say(how, 7); if (moves) Reappear(Player.GlobalPosition); }
    /// <summary>A drink, whenever they like and however much there is (user 2026-12-31: "the player should be able to drink it at anytime"); it says what it was.</summary>
    void Sip()
    {
        if (_sip > 0 || _sick > 0) return; float had = _fill; var c = Hand198.In[(int)_what]; _sip = 1.6f; _sips++; _dry = had > 0.25f ? 0.01f : Mathf.Max(0.01f, _dry * (1 - 3 * had)); _fill = 0; Player.StaminaUse = 1; Player.Injuries = Mathf.Max(0, Player.Injuries - 0.35f * had); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * Mathf.Min(16, 7 + 1.5f * _sips)); _tunnel = Mathf.Min(1, _tunnel + 0.24f);   // (every drink: a blur, and the edges closer in than the last left them; user 2026-12-31)
        Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f); AnnexEffects.Slow(0.7f, 70 * 2.5f); if (Log) GD.Print($"[198] drank {c.name}, {had:0.00} full");
        var p = Player.GlobalPosition; Fx("sip", p.X, p.Y, p.Z, Player.Slot); Say(had < 0.05f ? $"There's only a film on the bottom. You lick it off. It's {c.name}." : had < 0.25f ? $"{c.drink} There's hardly a mouthful." : c.drink + (had >= 1 ? " Your legs come back to you." : _sips == 1 ? " Your mouth stops cracking." : ""), 6); if (_what != Spit && had >= 0.05f) { _sick = 0.001f; _ate = _what; _much = had; Fx("sick", Player.Slot); } Refill(); TellFill();
    }
    const int Spit = 0;   // the one thing that stays down (user 2026-12-31)
    /// <summary>It comes back up: down on one knee, a dry heave, then all of it, then the last of it. The body is Sickness's; here are what's heard and what's left on the floor.</summary>
    void Sick(float dt)
    {
        if (_sick <= 0) return; if (Player.KillTimer < 0) { _sick = 0; return; } float was = _sick; _sick += dt; bool At(float t) => was < t && _sick >= t; int n = (int)_ate;
        if (At(Sickness.Down)) Say("Your stomach turns over. You go down on one knee.", 5);
        if (At(Sickness.Gag)) Heave(0, n);
        if (At(Sickness.Out)) { Heave(1, n); Stain(n, 0.17f + 0.13f * _much, 0.5f); if (Log) GD.Print($"[198] sick: {Hand198.In[n].name}, pitch {Player.PitchDeg:0} crouch {Player.Crouch} kneel {Player.Kneel:0.00} playable {Player.Playable}"); }
        if (At(Sickness.Again)) { Heave(2, n); Stain(n, 0.07f + 0.04f * _much, 0.66f); Say($"It comes up the way it went down. {Up[n]}", 6); }
        if (Shots != null) foreach (float s in new[] { 2.9f, 4.05f, 4.5f, 6.4f, 7.6f }) if (At(s)) Player.GetViewport().GetTexture().GetImage().SavePng($"{Shots}/sick_{n}_{s:0.00}.png");
        if (_sick >= Sickness.End) { _sick = 0; if (Log) GD.Print($"[198] over: playable {Player.Playable} crouch {Player.Crouch}"); }
    }
    static readonly string? Shots = Array.Find(CmdArgs.All, x => x.StartsWith("--sickshots="))?[12..];   // (test pictures)
    static readonly string[] Up = { "", "It's mostly water, and it stings your nose.", "There's more blood on the floor than was in the cup.", "It burns more on the way out.", "It hangs from your lip and you have to pull it off.", "It's still warm.", "You keep your eyes shut.", "Pink, with bubbles in it.", "First the one, and then the other.", "A thin red-brown pool, going out along the floor." };
    void Heave(int k, int n) { var p = Player.Camera.GlobalPosition; float y = Mathf.DegToRad(Player.YawDeg); Fx("heave", p.X, p.Y, p.Z, y, k, n, Player.Slot, Mathf.DegToRad(Player.PitchDeg)); }
    void Stain(int n, float size, float ahead)
    {
        var from = Player.GlobalPosition; var f = -Player.GlobalBasis.Z; f.Y = 0; f = f.Normalized(); var hit = Player.GetWorld3D().DirectSpaceState.Cast(Ray.Q(from, from + f * (ahead + 0.3f), 1)); if (hit.Count > 0) ahead = Mathf.Max(0.05f, from.DistanceTo((Vector3)hit["position"]) - 0.3f);
        var d = Decals.SpawnOnFloor(Player, 20 + n, from + f * ahead, 0.03f)?.Grow(0.005f, size); if (d != null) d.From = null;   // (nobody else's machine makes this one: tell them all)
    }
    void Spray(Vector3 at, float yaw, float down, int n, bool much)
    {
        var c = Hand198.In[n].body; var m = new StandardMaterial3D { AlbedoColor = c.Lightened(0.12f), Roughness = 0.25f }; var ball = new SphereMesh { Radius = 0.0055f, Height = 0.05f, RadialSegments = 6, Rings = 4, Material = m }; var fwd = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw)); var look = fwd * Mathf.Cos(down) + Vector3.Down * Mathf.Sin(down); var chin = fwd * -Mathf.Sin(down) + Vector3.Down * Mathf.Cos(down);   // (out of the mouth, which is under the eyes whichever way the head hangs)
        var q = new CpuParticles3D { Mesh = ball, ParticleFlagAlignY = true, Amount = much ? 420 : 60, Lifetime = 0.7f, OneShot = true, Explosiveness = much ? 0.25f : 0.5f, Direction = look, Spread = much ? 9 : 6, InitialVelocityMin = 1.4f, InitialVelocityMax = 2.5f, Gravity = new Vector3(0, -9.8f, 0), ScaleAmountMin = 0.35f, ScaleAmountMax = 1.7f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.018f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        A.GetParent().AddChild(q); q.GlobalPosition = at + look * 0.07f + chin * 0.12f; q.Emitting = true; q.Finished += q.QueueFree;
    }
    /// <summary>It never comes back as what it was.</summary>
    void Refill() { int was = (int)_what; do _what = Rand(0, Hand198.In.Length - 1); while ((int)_what == was); }
    /// <summary>The right button with nothing held (Inventory; a joiner's comes over the wire). False: they haven't got it.</summary>
    public static bool Drink(PlayerController p) { if (_me is not { } m || !GodotObject.IsInstanceValid(m.Root) || !Has(p) || p.KillTimer < 0) return false; using var f = Players.FocusOn(p); m.Sip(); return true; }
    /// <summary>A machine has made them again from the beginning (SCP-914), without it.</summary>
    public static void Remade(PlayerController p) { if (_me is { } m && GodotObject.IsInstanceValid(m.Root) && Has(p)) { using var f = Players.FocusOn(p); m.Free("You look at your hand. It's only a hand. In the booth behind you nothing is left of it."); } }
    static Scp198? _me;
    bool Idle => Player.Act is { } a && a.ClosestButton == null && a.ClosestLever == null && a.EventHand == null && Inv.ClosestItem == null && Inv.SelectedItem == null && !Inv.InvOpen;
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return;
        Sick(dt);
        if (_tunnel > 0) { if (Player.KillTimer < 0) _tunnel = 0; else { _tunnel = Mathf.Max(0, _tunnel - dt * (_dry > 0 ? 0.0012f : 0.006f)); A.Ui.Vignette(Colors.Black, 0.12f + 0.88f * _tunnel); } }
        if (_dry <= 0)
        {
            var got = Inv.Slots.FirstOrDefault(i => i != null && IsReal(i.Data.TempName)); if (got == null || Player.KillTimer < 0) return; int f = Array.FindIndex(AnnexModels23.Forms, x => got.Data.TempName.EndsWith(x)); bool tongs = Inv.SelectedItem?.Data.TempName == Grip; var g = Inv.SelectedItem; AnnexVoid.RemoveItem(A, got); _item = null; _form = f;
            if (tongs) { g!.Data.State = f + 1; Say($"The jaws close on the {Names[f].ToLowerInvariant()}. It weighs what it should. You hold the pole at the far end.", 6); if (Log) GD.Print($"[198] {Names[f]} in the gripper"); } else Fuse(f); return;
        }
        if (Player.KillTimer < 0) { Free("", true, true); return; }
        _have.Add(Player.Slot); _sip -= dt; bool was = _fill >= 1; _fill = Mathf.Min(1, _fill + dt / FillTime); bool brim = _fill >= 1; Player.StaminaUse = brim ? 3 : 1; if ((_tell -= dt) <= 0 || brim && !was) TellFill(); if (brim) _dry += dt; float k = _dry / Lasts;   // (thirst only starts at the brim)
        if (brim && !was) { Say($"It's full to the brim with {Hand198.In[(int)_what].name}, and standing a little over it. Your legs have gone heavy. (Right click to drink.)", 6); if (Log) GD.Print("[198] full to the brim"); }  if (k > 0.35f) { Player.Injuries += 0.006f * (k + 0.2f) * dt * 3; AnnexEffects.SpeedThisTick(1 - 0.35f * Mathf.Min(1, k)); }
        if (k > 0.35f && _warn < 1) { _warn = 1; Say("Your tongue sticks to the roof of your mouth. (Right click to drink.)", 6); } else if (k > 0.75f && _warn < 2) { _warn = 2; Say("The skin on your arms has gone loose. It's still full. It doesn't spill.", 6); } if (k < 0.3f) _warn = 0;
        if (_sip <= 0 && Player.UseHit && Idle) Sip(); if (k >= 1) { Free(""); Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 weighed thirty-one kilograms. The right hand was empty. Staff are reminded not to bring drinks within one hundred metres of the containment room, and to look for what was in it.\""); }
    }

    // ---------------------------------------------------------------- where it is

    int _form; bool _home = true, _tray, _placed, _out; ItemNode? _item; NpcHuman? _npc; float _npcT, _look = 6, _swing = -1;
    string Where => _home ? "on its scale" : _tray ? "in the tray" : _npc != null ? "in somebody's hand" : _item is { } i && GodotObject.IsInstanceValid(i) ? $"loose at {i.GlobalPosition:0.0}" : _have.Count > 0 ? "in a player's hand" : "gripped or nowhere";
    /// <summary>A flat top at table height near here (a desk, a shelf, a crate), or null.</summary>
    Vector3? Top(Vector3 near, float r, Random g)
    {
        var sp = A.GetWorld3D().DirectSpaceState; float fl = AnnexWorld.Floor(A, near + Vector3.Up * 0.2f);
        for (int i = 0; i < 46; i++)
        {
            float a = (float)g.NextDouble() * Mathf.Tau, d = r * Mathf.Sqrt((float)g.NextDouble()); var p = new Vector3(near.X + Mathf.Cos(a) * d, fl + 1.5f, near.Z + Mathf.Sin(a) * d); var h = sp.Cast(Ray.Q(p, p + Vector3.Down * 1.05f, 1)); if (h.Count == 0) continue; var at = (Vector3)h["position"]; if (((Vector3)h["normal"]).Y < 0.98f || at.Y - fl is < 0.5f or > 1.25f) continue; bool flat = true;
            foreach (var o in new[] { new Vector3(0.07f, 0, 0), new Vector3(-0.07f, 0, 0), new Vector3(0, 0, 0.07f), new Vector3(0, 0, -0.07f) }) { var q = sp.Cast(Ray.Q(at + o + Vector3.Up * 0.2f, at + o + Vector3.Down * 0.05f, 1)); if (q.Count == 0 || Mathf.Abs(((Vector3)q["position"]).Y - at.Y) > 0.006f) { flat = false; break; } }
            if (flat && AnnexWorld.Clear(A, near with { Y = fl + 1.4f }, at + Vector3.Up * 0.25f)) return at + Vector3.Up * 0.01f;
        }
        return null;
    }
    ItemNode Put(string name, string temp, Vector3 world) { var b = ToBlitz(world); return Facility.SpawnItem(name, temp, b.X, b.Y, b.Z); }
    /// <summary>It lets go, and is on a table close by as something else.</summary>
    void Reappear(Vector3 near)
    {
        _npc = null; int was = _form; _form = (_form + Rand(1, 4)) % 5; var at = Top(near, 4.5f, Rng) ?? Top(near, 9, Rng) ?? near with { Y = AnnexWorld.Floor(A, near) + 0.02f }; _item = Put(Names[_form], Real(_form), at); if (Log) GD.Print($"[198] {Names[was]} is now {Names[_form]} at {at:0.0}, {at.DistanceTo(near):0.0} m off");
    }
    /// <summary>Cured of it, whoever had it: it's one of the cups lying about the place from now on, any of them (user 2026-12-31: "on a cure all scp scp-198 should go into a random cup item
    /// from the item pool"). Not one in a pocket. With none left it's on a table close by, as when it lets go.</summary>
    void IntoACup(Vector3 near)
    {
        var cups = Facility.Items.Where(i => GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion() && !i.Data.Picked && (IsWare(i.Data.TempName) || i.Data.TempName is "cup" or "emptycup")).ToList(); if (cups.Count == 0) { Reappear(near); return; }
        var c = cups[Rand(0, cups.Count - 1)]; string was = c.Data.TempName; var at = c.GlobalPosition; int f = Array.FindIndex(AnnexModels23.Forms, x => was.EndsWith(x)); _npc = null; _form = f < 0 ? 3 : f; AnnexVoid.RemoveItem(A, c); _item = Put(Names[_form], Real(_form), at);   // (one of SCP-294's is a foam cup)
        if (Log) GD.Print($"[198] cured: it's in {was} now, one of {cups.Count} cups, at {at:0.0}, {at.DistanceTo(near):0} m off");
    }
    static bool Plain(RoomInstance r) { string n = r.Template.Name.ToLowerInvariant(); return !TramHubSpecs.Is(r.Template.Name) && !MapGenerator.IsAnnex(r.Template) && !new[] { "gate", "exit", "tunnel", "forest", "pocket", "dimension", "173", "106", "860", "tesla", "elevator", "shaft", "checkpoint", HallRoomSpecs.Prefix.ToLowerInvariant() }.Any(n.Contains); }
    // a bit each tick (all at once it stopped the game just after a load); a save in the middle finishes it first
    IEnumerator<int>? _placing;
    void PlaceStep(bool all = false) { if (_placing == null) return; do { if (!_placing.MoveNext()) { _placing = null; return; } } while (all); }
    void Place() { _placed = true; _placing = PlaceSome().GetEnumerator(); }
    IEnumerable<int> PlaceSome()
    {
        var g = new Random(((A.Facility.Layout?.Seed ?? "").Aggregate(1980, (h, c) => h * 31 + c)) & 0x7fffffff); var spots = new List<Vector3>();
        if (!A.InGrid) { spots.AddRange(new[] { W(new Vector3(2.95f, 0.775f, 1.35f)), W(new Vector3(2.75f, 0.775f, 1.75f)), W(new Vector3(3.2f, 0.775f, 2.05f)) }); }
        else { WaypointGraph gr; try { gr = A.Facility.GetWaypointGraph(A.GetWorld3D().DirectSpaceState); } catch { yield break; } yield return 0; var rooms = gr.All.Where(w => w.Room != null && w.Door == null && w.Approach == null && Plain(w.Room)).GroupBy(w => w.Room!).OrderBy(x => x.Key.GridX * 100 + x.Key.GridY).ToList(); for (int i = rooms.Count - 1; i > 0; i--) { int j = g.Next(i + 1); (rooms[i], rooms[j]) = (rooms[j], rooms[i]); } foreach (var r in rooms) { yield return 0; if (spots.Count >= 18) break; foreach (var w in r.Take(4)) if (Top(w.G3, 3.2f, g) is { } t) { spots.Add(t); break; } } }
        if (spots.Count == 0) { spots.Add(W(new Vector3(2.95f, 0.775f, 1.35f))); } foreach (var at in spots) { int f = g.Next(5); Put(Names[f], "ware198" + AnnexModels23.Forms[f], at); yield return 0; } if (Log) GD.Print($"[198] {spots.Count} ordinary cups about the place; it is in its case");   // (it starts in the case: user 2026-12-31, "the cup was not inside the box")
    }

    // ---------------------------------------------------------------- them

    void Others(float dt)
    {
        if (_npc is { } h)
        {
            if (!Live.Here(h) || h.IsDead) { Reappear(GodotObject.IsInstanceValid(h) ? h.GlobalPosition : W(Case)); return; } _npcT += dt; h.Hurt(dt * h.MaxHealth / 110f, false); if ((_look -= dt) < 0) { _look = Rnd(9, 16); SayNear(h, _npcT < 20 ? $"{h.DisplayName} is shaking one hand, hard, and what's in it doesn't fall." : Rand(0, 1) == 0 ? $"{h.DisplayName}: \"Water. Has anybody got... no. No, not that.\"" : $"{h.DisplayName} drinks, and is sick, and drinks.", 5); if (_npcT > 20 && Rand(0, 2) == 0) { h.Health = Mathf.Min(h.MaxHealth, h.Health + 12); var p = h.GlobalPosition; Fx("sip", p.X, p.Y, p.Z); } } return;
        }
        if (_item is not { } it || !GodotObject.IsInstanceValid(it) || it.Data.Picked || (_look -= dt) > 0) return; _look = 5; var at = it.GlobalPosition; var who = NpcHuman.All.FirstOrDefault(n => Live.Here(n) && !n.IsDead && !n.Vanished && !n.Undying && n.Autonomous && n.Chamber == null && ScpAttack.NumberOf(n) == null && n.GlobalPosition.DistanceTo(at) < 1.9f && AnnexWorld.Clear(A, n.GlobalPosition, at + Vector3.Up * 0.15f)); if (who == null || Rand(0, 2) != 0) return;
        AnnexVoid.RemoveItem(A, it); _item = null; _npc = who; _npcT = 0; var q = who.GlobalPosition; Fx("npc", q.X, q.Y, q.Z); who.Fear = 60; SayNear(who, $"{who.DisplayName} picks up a {Names[_form].ToLowerInvariant()} on the way past, and screams.", 6); if (Log) GD.Print($"[198] {who.DisplayName} has it");
    }

    // ---------------------------------------------------------------- the room

    readonly Node3D[] _cups = new Node3D[5], _trayCups = new Node3D[5]; Node3D _lid = null!, _base = null!, _sh = null!, _el = null!, _wr = null!; Label3D _read = null!; AudioStreamPlayer3D? _bell; float _armT = -1;
    void AtTray()
    {
        if (_armT >= 0) { Say("The arm is moving. You keep your hands on this side.", 3); return; }
        if (_tray && _dry <= 0) { _tray = false; Fx("taken"); if (Inv.SelectedItem is { } h && h.Data.TempName == Grip && h.Data.State < 1) { h.Data.State = _form + 1; Say($"The jaws close on the {Names[_form].ToLowerInvariant()}. It weighs what it should. You hold the pole at the far end.", 6); } else Fuse(_form); return; }
        if (_dry > 0) { Say("You put your hand in the tray and hold it there. The jaws on the other side open, and wait, and close on nothing. It can't have the one without the other.", 7); return; }
        var g = Inv.SelectedItem; if (g?.Data.TempName != Grip || g.Data.State < 1) { Say(_home ? "The tray is empty. It's back where it belongs." : "A steel tray through the wall, with a ring painted on it. HANDS OUT, it says. The gripper on the rack is as long as your arm.", 6); return; } _form = Mathf.Clamp((int)g.Data.State - 1, 0, 4); g.Data.State = 0; Fx("tray", _form); Say("You slide the pole through and open the jaws. It stands on the ring as if somebody had just put it down.", 6);
    }
    void Work() { if (_armT >= 0) return; if (_home) { Say("The arm lifts its head, looks at the case, and puts it down again.", 4); return; } if (!_tray) { Say("TRAY EMPTY, says the panel. The bell goes on ringing.", 4); return; } Fx("arm"); Say("The arm comes round, takes it by the rim, and doesn't mind at all.", 5); }

    // the panel (user 2026-12-31: "the robot arm panel does not work. these panels need more monitoring and an interactive display")
    bool _empty; SecurityCam _cam = null!; readonly List<string> _log = new(); void Note(string s) { _log.Add($"{(int)_t / 60:00}:{(int)_t % 60:00}  {s}"); if (_log.Count > 12) _log.RemoveAt(0); }
    void Press(int b) { switch (b) { case 0: if (_home) { if (_armT < 0) Fx("out"); } else Work(); break; case 1: if (_armT < 0) Fx("try"); break; case 2: Hush(); break; } }
    static readonly (float t, string s)[] Steps = { (0, "TURNING TO TRAY"), (1.3f, "AT THE TRAY"), (1.7f, "LIFTING"), (2.4f, "OVER THE CASE"), (3.4f, "LOWERING"), (4.1f, "RELEASED"), (4.8f, "RETURNING") }, StepsOut = { (0, "TURNING TO CASE"), (1.2f, "OPENING THE LID"), (2.0f, "GRIPPING"), (2.3f, "LIFTING"), (3.0f, "TURNING TO TRAY"), (4.0f, "LOWERING"), (4.6f, "RELEASED"), (5.1f, "RETURNING") };
    PanelView Panel()
    {
        bool idle = _armT < 0, held = Held; bool on = _home && !held; float lid = (_lid.Position.Y - 0.935f) / 0.62f; var v = new PanelView { Title = "SCP-198  REMOTE HANDLING", State = held ? "IN GRIPPER" : _home ? "SECURE" : _tray ? "IN TRAY" : "NOT IN CASE", Level = on ? 0 : held || _tray ? 1 : 2, Cam = _cam, CamName = "CAM 1  CHAMBER", Log = _log, TraceName = on ? "SCALE: STEADY AT 0.412 kg" : "SCALE: NO LOAD", Rate = 0, Shake = idle ? 0.03f : 0.22f };
        v.Rows.Add(("SCALE", on ? "0.412 kg" : "0.000 kg", on ? 1 : 0, on ? 0 : held || _tray ? 1 : 2)); v.Rows.Add(("CASE LID", lid < 0.02f ? "CLOSED" : lid > 0.98f ? "OPEN" : "MOVING", -1, lid < 0.02f ? 0 : 1)); v.Rows.Add(("TRAY", _tray && !held ? Names[_form].ToUpperInvariant() : "EMPTY", -1, _tray && !held ? 1 : 0)); v.Rows.Add(("GRIPPER", held ? "HOLDING" : "OPEN", -1, held ? 1 : 0)); v.Rows.Add(("ARM", idle ? "PARKED" : (_out ? StepsOut : Steps).Last(x => _armT >= x.t).s, idle ? 0 : Mathf.Clamp(_armT / 6, 0, 1), idle ? 0 : 1)); v.Rows.Add(("ALARM", _home || _tray ? "SILENT" : _hush ? "MUTED" : "RINGING", -1, _home ? 0 : _hush ? 1 : 2));
        v.Buttons.Add((_home ? "BRING TO TRAY" : "COLLECT FROM TRAY", !idle ? "ARM IS MOVING" : _home ? "TAKE IT OUT OF THE CASE" : _tray ? "PUT IT IN THE CASE" : "NOTHING IN THE TRAY", idle && (_tray || _home))); v.Buttons.Add(("TEST THE ARM", idle ? "A ROUND WITH NOTHING IN IT" : "ARM IS MOVING", idle)); v.Buttons.Add((_hush ? "ALARM ON" : "MUTE ALARM", _home || _tray ? "NOTHING TO REPORT" : _hush ? "IT IS MUTED" : "THE LAMP STAYS LIT", !_home && !_tray));
        // from above: tray, case, and where the arm is over them
        v.Plan = (c, r) =>
        {
            Vector2 At(Vector3 p) => r.Position + new Vector2(r.Size.X * (0.55f - (p.X - ArmAt.X) * 0.27f), r.Size.Y * (0.31f - (p.Z - ArmAt.Z) * 0.24f)); var ink = new Color(0.45f, 0.6f, 0.58f); var gold = new Color(1f, 0.72f, 0.2f); Vector2 a = At(ArmAt), cs = At(Case), tr = At(Tray with { Z = Z1 + 0.35f }); var tip = At(_wr.IsInsideTree() ? L(_wr.GlobalPosition) : ArmAt);
            c.Ring(a, 14, ink); c.Rect(new Rect2(cs - new Vector2(15, 15), new Vector2(30, 30)), PanelCanvas.Of(_home ? 0 : 2), false, 3); c.Text("CASE", cs.X, cs.Y - 26, 14, ink, 0); c.Rect(new Rect2(tr - new Vector2(16, 8), new Vector2(32, 16)), PanelCanvas.Of(_tray ? 1 : 0), _tray && !held, 3); c.Text("TRAY", tr.X, tr.Y - 19, 14, ink, 0); c.Line(a, tip, gold, 6); c.Dot(tip, 7, gold); if (held) c.Dot(tip, 4, new Color(0.9f, 0.95f, 0.92f));
        }; return v;
    }
    void Hush() { _hush = !_hush; Say(_hush ? "You turn the bell off. The light goes on turning." : "You turn the bell back on.", 3); Fx("hush", _hush ? 1 : 0); } bool _hush;
    bool Held => _armT >= 0 && !_empty && (_out ? _armT is >= 2.2f and < 4.6f : _armT is >= 1.7f and < 4.1f);
    void Show() { for (int f = 0; f < 5; f++) { _cups[f].Visible = Annex.PhotoMode ? f == 0 : _home && f == _form && !Held; _trayCups[f].Visible = !Annex.PhotoMode && _tray && f == _form && !Held; _handCups[f].Visible = Held && f == _form; } } readonly Node3D[] _handCups = new Node3D[5];
    /// <summary>The arm: rest, round to the tray, up, over the case, down, and home. Angles of base, shoulder, elbow, wrist by the second.</summary>
    static readonly (float t, Vector4 q)[] Arm = { (0, new(150, 38, -78, 10)), (1.3f, new(-21, 8, -38, 30)), (1.7f, new(-21, -2, -34, 36)), (2.4f, new(-21, 34, -58, 24)), (3.4f, new(-108, 32, -52, 20)), (4.1f, new(-108, 6, -26, 20)), (4.8f, new(-108, 36, -60, 24)), (6.0f, new(150, 38, -78, 10)) };
    static readonly (float t, Vector4 q)[] ArmOut = { (0, new(150, 38, -78, 10)), (1.4f, new(-108, 36, -60, 24)), (2.2f, new(-108, 6, -26, 20)), (3.0f, new(-108, 34, -56, 22)), (4.0f, new(-21, -2, -34, 36)), (4.6f, new(-21, 8, -38, 30)), (5.1f, new(-21, 34, -58, 24)), (6.4f, new(150, 38, -78, 10)) };
    void Pose(float t) { var Arm = _out ? ArmOut : Scp198.Arm; int i = 0; while (i < Arm.Length - 2 && Arm[i + 1].t < t) i++; float k = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - Arm[i].t) / (Arm[i + 1].t - Arm[i].t), 0, 1)); var q = Arm[i].q.Lerp(Arm[i + 1].q, k); _base.RotationDegrees = new Vector3(0, q.X, 0); _sh.RotationDegrees = new Vector3(q.Y, 0, 0); _el.RotationDegrees = new Vector3(q.Z, 0, 0); _wr.RotationDegrees = new Vector3(q.W, 0, 0); _lid.Position = new Vector3(0, 0.935f + 0.62f * Mathf.SmoothStep(0, 1, Mathf.Clamp(_out ? Mathf.Min((t - 0.5f) / 0.7f, (4.1f - t) / 0.8f) : Mathf.Min((t - 2.4f) / 0.7f, (5.9f - t) / 0.8f), 0, 1)), 0); }
    void Machine(float dt) { if (_armT >= 0) { float was = _armT; _armT += dt; float end = _out ? 6.4f : 6; Pose(Mathf.Min(_armT, end)); if (_out && was < 2.2f && _armT >= 2.2f) Note("SCALE READS 0.000 kg. HANDLING"); if (_out && was < 4.6f && _armT >= 4.6f) { _home = false; _tray = true; Note("IN THE TRAY. HANDS OUT"); } if (!_out && was < 4.1f && _armT >= 4.1f && !_empty) { _tray = false; _home = true; Note("SCALE READS 0.412 kg. ALARM RESET"); } if (_armT > end) { _armT = -1; _out = false; if (_empty) Note("TEST COMPLETE. NO FAULTS"); _empty = false; } Show(); } _t += dt; bool ring = !_home && !_tray && !Annex.PhotoMode; if (_bell != null) { bool on = ring && !_hush; _ring!.Play(on); _ring.Hear(this, dt); } _lamp.LightEnergy = ring ? 1.6f * (0.5f + 0.5f * Mathf.Sin(_t * 6)) : 0; string s = _home && !Held ? "0.412 kg\nSECURE" : ring ? "0.000 kg\nPROTOCOL 198" : "0.000 kg\nHANDLING"; if (_read.Text != s) { _read.Text = s; _read.Modulate = _home ? new Color(0.4f, 1, 0.5f) : new Color(1, 0.35f, 0.25f); } }
    float _t; OmniLight3D _lamp = null!; Heard? _ring;   /* the bell, muffled through a wall or a shut door (user 2026-12-31) */

    public override void Tick(float ft) { float dt = ft / 70f; Machine(dt); if (Annex.PhotoMode) return; if (!_placed && _t > 1) Place(); PlaceStep(); if (!_home && !_tray) Others(dt); if (_item is { } i && !GodotObject.IsInstanceValid(i)) _item = null; }
    public override void JoinerTick(float dt) => Machine(dt);
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "fill": if (Players.IsMe((int)a[0])) { AnnexHeldView.Fill = a[1]; AnnexHeldView.FillRate = a[2]; AnnexHeldView.Contents = (int)a[3]; } break;
            case "hold": if (Players.IsMe((int)a[0])) { AnnexHeldView.Fused = a[1] < 0 ? null : Real((int)a[1]); AnnexHeldView.FusedToTheEnd = a[1] == -2; AnnexHeldView.SipFor = -1; } if (a[1] < 0) _have.Remove((int)a[0]); else { _have.Add((int)a[0]); Sound(AnnexMesh.AssetPath("fuse198.wav"), L(new Vector3(a[2], a[3] + 0.3f, a[4])), 9); } break;
            case "sick": foreach (var p in Players.All) if (Players.HostSlot >= 0 ? Players.IsMe(a[0]) : p.Slot == (int)a[0]) Sickness.Start(p); break;
            case "heave": { var at = new Vector3(a[0], a[1], a[2]); int k = (int)a[4]; Sound(k == 1 ? "SFX\\SCP\\294\\Vomit.ogg" : $"SFX\\SCP\\294\\Retch{(k == 0 ? 1 : 2)}.ogg", L(at), 11); if (k > 0) Spray(at, a[3], a[7], (int)a[5], k == 1); break; }
            case "npc": Sound(AnnexMesh.AssetPath("fuse198.wav"), L(new Vector3(a[0], a[1], a[2])), 9); Sound(NpcHuman.ScreamOf(false), L(new Vector3(a[0], a[1] + 0.4f, a[2])), 24); break;
            case "sip": if (a.Length > 3 && Players.IsMe((int)a[3])) AnnexHeldView.SipFor = 0; Sound(AnnexMesh.AssetPath("sip198.wav"), L(new Vector3(a[0], a[1] + 0.4f, a[2])), 6); break;
            case "tray": _form = (int)a[0]; _tray = true; Sound("SFX\\Interact\\PickItem2.ogg", Tray, 6); Show(); Note($"TRAY LOADED: {Names[_form].ToUpperInvariant()}"); break; case "taken": _tray = false; Show(); Note("TAKEN FROM TRAY. ALARM"); Sound("SFX\\Interact\\PickItem2.ogg", Tray, 6); break; case "try": case "arm": case "out": _armT = 0; _empty = fx == "try"; _out = fx == "out"; Note(_empty ? "ARM TEST STARTED" : _out ? "BRINGING IT TO THE TRAY" : "COLLECTING FROM TRAY"); Sound(AnnexMesh.AssetPath("arm198.wav"), ArmAt + Vector3.Up, 14); break; case "hush": _hush = a[0] > 0; Note(_hush ? "ALARM MUTED" : "ALARM ON"); break;
        }
    }

    public override void Build()
    {
        _me = this; Hand198.Preload(); _have.Clear(); AnnexHeldView.Fused = null; AnnexHeldView.FusedToTheEnd = false; float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.74f, 0.76f, 0.76f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.62f, 0.64f, 0.65f)), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, wall, new AnnexKit.Hole(hw + Tray.X - 0.24f, 0.48f, 1.0f, 1.32f), new AnnexKit.Hole(hw - 0.75f, 2.6f, 1.0f, 2.2f, true)); Kit.Collider(new Vector3(Tray.X, 1.16f, Z1), new Vector3(0.48f, 0.3f, 0.05f));
        Kit.Light(new Vector3(0, H - 0.12f, 2.1f), new Color(1f, 0.97f, 0.9f), 1.6f, 7f); Kit.Light(new Vector3(-1.4f, H - 0.12f, 6.9f), new Color(0.88f, 0.95f, 1f), 1.4f, 7f); Kit.Light(new Vector3(1.6f, H - 0.12f, 7.4f), new Color(0.88f, 0.95f, 1f), 1.4f, 7f);
        // behind the glass: the case, the scale, the arm. Nobody goes in
        var cs = Model("case198", Case, 0); _lid = (Node3D)cs.FindChild("Lid", true, false)!; if (Annex.PhotoMode) { _lid.Visible = false; Model("cup198mug", Case + new Vector3(0, 0.935f, 0), 35); }   /* for its plate: where it ought to be */ _read = Kit.Readout(Case + new Vector3(0, 0.886f, -0.33f), 180, 0.19f, 0.04f, new Color(1, 0.35f, 0.25f), 18); var ar = Model("arm198", ArmAt, 0); _base = (Node3D)ar.FindChild("Base", true, false)!; _sh = (Node3D)ar.FindChild("Shoulder", true, false)!; _el = (Node3D)ar.FindChild("Elbow", true, false)!; _wr = (Node3D)ar.FindChild("Wrist", true, false)!; Kit.Collider(Case + new Vector3(0, 0.7f, 0), new Vector3(0.76f, 1.4f, 0.76f)); Kit.Collider(ArmAt + new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.9f, 0.5f));
        Model("tray198", Tray + new Vector3(0, -0.015f, 0), 90); for (int f = 0; f < 5; f++) { _cups[f] = Model(Real(f), Case + new Vector3(0, 0.934f, 0), 25); _trayCups[f] = Model(Real(f), Tray + new Vector3(0, 0.012f, 0), 25); _handCups[f] = AnnexModels.Make(Real(f))!; _handCups[f].Name = "Held" + f; _wr.AddChild(_handCups[f]); _handCups[f].Position = new Vector3(0, -0.05f, -0.17f); } Pose(0); Show();
        foreach (float x in new[] { -3.2f, 3.2f }) Model("locker", new Vector3(x, 0, Depth - 0.35f), 0, true); _cam = CamFeed(new Vector3(-hw + 0.5f, H - 0.3f + CamFlush, Z1 + 0.6f), 215, 28, 0, new Vector3(hw - 0.42f, 0.78f, 2.75f), -90); _lamp = Kit.Light(new Vector3(-2.6f, 2.5f, 3.6f), new Color(1f, 0.25f, 0.12f), 0, 6f, false, false); AnnexMesh.Cyl(Root, new Vector3(-2.6f, 2.55f, Z1 - 0.2f), 0.07f, 0.13f, AnnexMesh.Solid(new Color(0.75f, 0.12f, 0.06f), 0.3f, 0, 0.6f), new Vector3(90, 0, 0), 24);
        _bell = Loop(AnnexMesh.AssetPath("alarm198.wav"), new Vector3(-2.6f, 2.5f, Z1 - 0.3f), 16, -12); if (_bell != null) { _bell.Autoplay = false; _bell.Stop(); } _ring = new Heard(_bell, -12);
        // the chamber: cable trunking from the pedestals to a control cabinet, a painted ring nobody crosses, the arm's reach marked out, spare cases on a shelf
        var paint = AnnexMesh.Solid(new Color(0.72f, 0.54f, 0.08f), 0.8f); var trunk = AnnexKit.Mat("metal.jpg", new Color(0.4f, 0.42f, 0.44f)); var mid = (Case + ArmAt) / 2;
        for (int i = 0; i < 40; i++) { float t = Mathf.Tau * i / 40; if (i % 2 == 0) Kit.Box(new Vector3(mid.X + Mathf.Sin(t) * 1.75f, 0.003f, mid.Z + Mathf.Cos(t) * 1.75f), new Vector3(0.26f, 0.006f, 0.07f), paint, 1f, false, null, Mathf.RadToDeg(t)); }
        foreach (var q in new[] { Case, ArmAt }) Kit.Box(new Vector3(q.X, 0.03f, (q.Z + Depth) / 2 + 0.2f), new Vector3(0.14f, 0.06f, Depth - q.Z - 0.42f), trunk, 1f, false); Kit.Box(new Vector3(mid.X, 0.95f, Depth - 0.2f), new Vector3(1.5f, 1.9f, 0.36f), trunk, 1f, true); foreach (int k in new[] { -1, 1 }) { Kit.Box(new Vector3(mid.X + k * 0.37f, 0.98f, Depth - 0.385f), new Vector3(0.7f, 1.7f, 0.012f), AnnexKit.Mat("metal3.jpg", new Color(0.55f, 0.57f, 0.6f)), 1f, false); Kit.Box(new Vector3(mid.X + k * 0.06f, 1.0f, Depth - 0.4f), new Vector3(0.02f, 0.16f, 0.03f), paint, 1f, false); for (int i = 0; i < 4; i++) Kit.Box(new Vector3(mid.X + k * (0.2f + 0.1f * i), 1.62f, Depth - 0.395f), new Vector3(0.03f, 0.03f, 0.012f), AnnexKit.Flat(i % 3 == 0 ? new Color(0.1f, 0.6f, 0.15f) : new Color(0.7f, 0.4f, 0.05f), true, 1f), 1f, false); }
        // this side: the tray, the panel, the gripper on its rack, a desk
        ClickBox(Tray + new Vector3(0, 0.12f, -0.16f), new Vector3(0.24f, 0.16f, 0.12f), 2.2f, AtTray); Board(new Vector3(-2.66f, 1.45f, Z1 - WallT / 2), 180, 0.98f, Panel, Press); Note("SCALE READS 0.412 kg. SECURE");
        WallMount(Kit.Plate("HANDS OUT OF THE TRAY.\nUSE THE GRIPPER.", new Vector3(Tray.X, 1.62f, Z1 - WallT / 2 - 0.02f), 180, 0.75f, AnnexPlates.Style.Caution), "198 tray"); WallMount(Kit.Plate("NO DRINKS\nWITHIN 100 METRES", new Vector3(-2.3f, 1.8f, WallT + 0.02f), 0, 1.1f, AnnexPlates.Style.Danger), "198 drinks");
        Model("bin198", new Vector3(-3.35f, 0, 0.85f), 0, true); Kit.Box(new Vector3(-hw + 0.17f, 0.98f, 2.6f), new Vector3(0.3f, 0.03f, 0.95f), AnnexKit.Mat("metal.jpg"), 1f, true); Turn(Item("Remote Gripper", Grip, new Vector3(-hw + 0.18f, 1.0f, 2.6f)), 0); WallMount(Kit.Plate("GRIPPER: HOLD IT, THEN PICK UP", new Vector3(-hw + 0.014f, 1.4f, 2.6f), 90, 0.8f, AnnexPlates.Style.White), "198 gripper");
        Model("desk", new Vector3(hw - 0.55f, 0, 1.6f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.45f, 0, 1.6f), -94, 1f, true); Model("desk", new Vector3(hw - 0.55f, 0, 3.05f), 90, true); Turn(Doc("Document SCP-198", DocText, new Vector3(hw - 0.68f, 0.79f, 1.02f)), -84); Turn(Doc("Containment Protocol 198", Protocol, new Vector3(hw - 0.62f, 0.79f, 3.4f)), -97);
        for (int k = 0; k < 2; k++) { Kit.Box(new Vector3(hw - 0.15f, 1.55f + k * 0.42f, 1.7f), new Vector3(0.28f, 0.025f, 1.5f), AnnexKit.Mat("metal.jpg"), 1f, false); foreach (float z in new[] { 1.1f, 2.3f }) Kit.Box(new Vector3(hw - 0.13f, 1.49f + k * 0.42f, z), new Vector3(0.22f, 0.1f, 0.02f), AnnexKit.Mat("metal.jpg"), 1f, false); } for (int i = 0; i < 6; i++) Kit.Prop("GFX\\map\\Props\\boxfile_" + (i % 2 == 0 ? "a" : "b") + ".x", new Vector3(hw - 0.15f, 1.563f + (i > 3 ? 0.42f : 0), 1.15f + (i % 4) * 0.13f + (i > 3 ? 0.55f : 0)), 90, 1f, false);
        Model("extinguisher", new Vector3(-hw + 0.2f, 0, 1.65f), 90);
        AnnexEffects.CuredAll += () => { _tunnel = 0; _sick = 0; if (_dry <= 0) return; Free("Your fingers open. There's nothing in them, and nothing wrong with them. Somewhere in the facility, one of the cups has just changed.", false); IntoACup(Player.GlobalPosition); };
        AnnexEffects.Debuffs.Add(() => _dry <= 0 ? null : ("fatigued", _fill >= 1 ? "Full to the brim: stamina x3" : "SCP-198 is filling", _fill >= 1, _fill >= 1 ? Mathf.Clamp(1 - _dry / Lasts, 0, 1) : _fill));
    }

    public override bool UseItem(ItemNode it)
    {
        string t = it.Data.TempName; if (IsWare(t)) { Inv.SelectedItem = null; AnnexVoid.RemoveItem(A, it); Player.Stamina = 100; Say(t.EndsWith("shot") ? "Warm, and rough, and exactly what it says it is." : "You look for the maker's name, and it's there. You drink it. It's stale, and it's the best thing that has happened today.", 5); var p = Player.GlobalPosition; Fx("sip", p.X, p.Y, p.Z); return true; }
        if (t != Grip) return false; Say(it.Data.State >= 1 ? $"There's a {Names[Mathf.Clamp((int)it.Data.State - 1, 0, 4)].ToLowerInvariant()} in the jaws, half full. It goes in the tray, at SCP-198's room." : "A long-handled gripper. Keep it in your hand while you pick something up, and it's the gripper that picks it up.", 6); return true;
    }

    public override void SaveLive(Dictionary<string, string> into) { PlaceStep(true); bool put = _armT >= 0 && !_empty && !_out;   /* (on its way into the case: there) */ into[Live.Key("198")] = Live.Of(_form, _home || put, _tray && !put, _placed, _npc != null, _npc?.GlobalPosition ?? Vector3.Zero, _hush); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "198", 7, out var s)) return; _form = s.I(0); _home = s.B(1); _out = _empty = false; _tray = s.B(2); _placed = s.B(3); if (_placed) _placing = null; _hush = s.B(6); _npc = null; _armT = -1; Pose(0); Show(); if (s.B(4)) _lost = s.V(5);
    }
    Vector3? _lost;
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) { _item = Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && IsReal(i.Data.TempName)); if (_lost is { } at) { _npc = NpcHuman.All.Where(n => Live.Here(n) && !n.IsDead).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(at)).FirstOrDefault(n => n.GlobalPosition.DistanceTo(at) < 2); if (_npc == null) Reappear(at); _lost = null; } }
    public override void AfflictionsRestored() { if (_dry > 0) { Fx("hold", Player.Slot, (int)_form1, 0, -99, 0); TellFill(); } else if (Has(Player)) Fx("hold", Player.Slot, -1, 0, 0, 0); }
    public override string Describe() => $"{Names[_form]} {Where} fill {_fill:0.00} in {FillTime:0} s, use x{Player.StaminaUse:0} stam {Player.Stamina:0} dry {_dry:0} sips {_sips} tunnel {_tunnel:0.00} blur {Drinks.BlurTimer:0} inj {Player.Injuries:0.00} kill {Player.KillTimer:0} has {Has(Player)} view {AnnexHeldView.Fused ?? "-"} arm {_armT:0.0} npc {_npc?.DisplayName ?? "-"} {_npc?.Health:0}";

    int _tst; NpcHuman? _tn; public override int StepTest => 34;
    public override void Test(string arg)
    {
        void P() => GD.Print($"[cross] 198 {arg} {_tst}: {Describe()} | {Messages.Text}"); _tst++; if (_tst == 2 && arg is not ("out" or "panel" or "home2")) { _home = false; Show(); _item = Put(Names[0], Real(0), W(new Vector3(2.95f, 0.775f, 1.35f))); } if (_tst == 1) Player.Teleport(W(new Vector3(-1.35f, 0.7f, 3.0f)), Root.GlobalRotation.Y + Mathf.Pi); void Take() { if (_item is { } i) Inv.PickItem(i); }
        switch (arg)
        {
            case "hold": if (_tst == 3) Take(); if (_tst == 6) _fill = 0.995f; if (_tst == 9) Sip(); if (_tst is 10 or 11) { _fill = 0.8f; Sip(); } if (_tst == 13) AnnexEffects.CureAll(Player); if (_tst == 18) Take(); if (_tst == 21) Remade(Player); break;
            case "sick": if (_tst == 3) Take(); if (_tst > 4 && (_tst - 5) % 10 == 0) { _what = new[] { 0, 2, 6 }[Mathf.Min(2, (_tst - 5) / 10)]; _fill = 0.9f; Drink(Player); } if (_tst > 4 && (_tst - 5) % 10 == 9) GD.Print($"[198] after: playable {Player.Playable} crouch {Player.Crouch} kneel {Player.Kneel:0.00} stains {CbDecal.Live.Count(d => d.Id > 20 && d.Id < 30)}"); break;
            case "die": if (_tst == 3) Take(); if (_tst == 5) { _fill = 1; _dry = Lasts - 1; } break;
            case "escape": if (_tst == 3) Take(); if (_tst == 5) { WorldState.EscapeGate = "A"; WorldState.SelectedEnding = "A1"; Player.KillTimer = -1; } if (_tst == 6) Player.KillTimer = -400; if (_tst > 6) GD.Print($"[198] to the end {AnnexHeldView.FusedToTheEnd} achieved {Achievements.Unlocked[Achievements.Road198]}"); break;
            case "fill": if (_tst == 3) Take(); if (_tst % 6 == 0 && _tst > 3) { _fill = _tst / 30f; TellFill(); } break;
            case "home": if (_tst == 3) { var g = Item("Remote Gripper", Grip, new Vector3(-1.3f, 1, 2.6f)); Inv.PickItem(g); Inv.SelectedItem = g; } if (_tst == 4) Take(); if (_tst == 6) AtTray(); if (_tst == 8) Work(); break;
            case "npc": if (_tst == 3 && _item is { } it) { var l = L(it.GlobalPosition); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(l.X - 1.2f, 0, l.Z), 0, "D-1980"); _npc = _tn; AnnexVoid.RemoveItem(A, it); _item = null; } if (_tst == 12) _tn!.Hurt(400, false); break;
            case "tray": if (_tst == 3) { _form = 0; Fx("tray", 0); } if (_tst == 5) Press(0); break;
            case "bell": if (_tst is 1 or 9) Player.Teleport(W(new Vector3(-2.6f, 0, 2.6f)), 0); if (_tst == 5) Player.Teleport(W(new Vector3(-2.6f, 0, -4f)), 0); if (_tst is 4 or 8 or 12) GD.Print($"[bell] step {_tst} at {L(Player.GlobalPosition):0.0} {_bell?.VolumeDb:0.0} dB bus {_bell?.Bus} cut {_bell?.AttenuationFilterCutoffHz:0} playing {_bell?.Playing}"); break;
            case "out": if (_tst == 3) Press(0); if (_tst == 11) AtTray(); if (_tst is 13 or 16 or 19 or 22 or 25) { if (_tst > 13) _fill = _tst == 16 ? 0.03f : _tst == 19 ? 0.15f : _tst == 22 ? 0.6f : 1; Drink(Player); } if (_tst == 28) AnnexEffects.CureAll(Player); break;
            case "panel": if (_tst == 3) Boards[0].Use(); if (_tst == 4) { GD.Print($"[panel] open {PanelUi.Showing} playable {Player.Playable}"); PanelUi.Now!.Push(1); } if (_tst == 12) Hush(); if (_tst == 13) { _form = 0; Fx("tray", 0); } if (_tst == 15) PanelUi.Now?.Push(0); if (_tst is 9 or 14 or 18 or 27) { var v = Panel(); GD.Print($"[panel] {v.State} | {string.Join(", ", v.Rows.Select(x => x.name + " " + x.text))} | {string.Join(", ", v.Buttons.Select(x => x.label + (x.on ? "+" : "-")))} | {v.Log[^1]} | bell {_bell?.Playing} {_bell?.VolumeDb:0} dB"); } break;
            case "place": if (_tst == 4) foreach (var i in Facility.Items) if (IsReal(i.Data.TempName) || IsWare(i.Data.TempName)) GD.Print($"[198] {i.Data.TempName} at {i.GlobalPosition:0.0}"); break;
        }
        P();
    }

    const string DocText = "Item #: SCP-198\n\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-198 is kept in a locked case, half a metre on each side, under constant video surveillance. The key is held at Level 3. The case stands on a digital scale wired to an alarm. SCP-198 is moved only by remote means. No drink, and nothing that could hold one, comes within 100 metres of this room.\n\nDescription: SCP-198 is a drinks container. It has been a foam cup, a beer glass, several cans, a shot glass and a plastic bottle. At last inspection it was a white porcelain mug with blue stripes. It carries no maker's mark, and it is always about half full.\n\nWithin a few seconds of being held by a living person it joins itself to the hand. Gloves make no difference. It can't be cut away. What it held disappears and is replaced from the bottom up by something else, which subjects have asked us not to describe.\n\nThe subject dries out. Food and drips do not help. The contents of SCP-198 do, for a time, and it refills. Without them nobody has lasted a day. With them, seventy hours.\n\nWhen the subject dies it lets go. In three cases out of four it is then found on a table or a shelf close by, as something else.\n\nAddendum: Two members of staff have been lost to it outside this room. One was reaching for his own iced tea.";
    const string Protocol = "CONTAINMENT PROTOCOL 198\n\nIf the scale reads zero:\n\n1. Put down whatever you are drinking. If you can't put it down, tell somebody.\n\n2. Nobody touches a cup, can, glass or bottle until this is over. Look at it. Is there a maker's name? Is it full, or empty? Then it's a cup. HALF FULL, NO NAME: that's the one.\n\n3. Use the long gripper. Hold it while you pick the thing up. Bring it here, put it in the tray, and let the arm have it.\n\n4. If someone is attached to it, do not try to pull. SCP-500 has worked. So did SCP-914, on a man nobody had authorised to go near it. He says it was worth it.\n\n(in biro)  the green mug in the break room is MINE. it says WORLD'S BEST DAD. please stop shooting at it";
}
