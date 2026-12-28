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
/// SCP-163 "An Old Castaway" (Flah). User-approved card 2026-12-22. LCZ Level 2. Somebody from a very long way away, two metres tall on eight
/// legs, who sees only ultraviolet and claps its small hands for yes and its big ones for no. Bring it a clean air filter and it will mend
/// and better what you carry; touch what it came in and it puts you out. It stays at home (the user).
/// </summary>
public sealed class Scp163 : AnnexModule
{
    public override string Number => "163";
    public override string Title => "An Old Castaway";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 9.4f;
    public override float Depth => 13.6f;
    public override int EntranceKey => 2;   // no level in the article: Safe class default, Level 2

    public const string Filter = "filter163"; const float H = 3f, Z1 = 3.2f, Z2 = 8.4f, DoorX = 1.6f, Work = 34; const int Jobs = 3; static readonly Vector3 Bench = new(-2.6f, 0, 13.1f), Craft = new(2.5f, 0, 11.9f), Seat = new(-1.7f, 0, 6.2f), Easel = new(3.7f, 0, 5.4f), Vent = new(4.69f, 1.5f, 7.3f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    Node3D _n = null!, _body = null!, _paint = null!, _dirty = null!; readonly Node3D[] _leg = new Node3D[8], _small = new Node3D[2], _big = new Node3D[2]; DoorNode _inner = null!; Annex.Clickable _click = null!; AudioStreamPlayer3D? _hum; Heard? _hh;
    float _t, _clapT, _step, _yaw, _cross, _job, _tap; int _clap, _done, _asked, _game; bool _trust; Vector3 _pos = Seat, _goal = Seat, _seen; string _name = "", _temp = "";
    Node3D _rack = null!; bool _suit; public override string[] PerPlayer => new[] { "_suit" };
    public override (Vector3 eye, Vector3 at) Photo => (Seat + new Vector3(1.1f, 0.45f, -2.3f), Seat + new Vector3(0, 0.95f, 0));
    public override float? PhotoFov => 50;
    public static void RegisterItems() => ItemTemplates.Register("Clean Air Filter", Filter, "annexgen:filter163", "annexgen:icon:filter163", "", 1f / Units.BlitzToMeters).Snd(1);

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.86f, 0.85f, 0.9f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.86f, 0.86f, 0.92f)), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, wall, new AnnexKit.Hole(hw + DoorX - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 3.4f, 3.2f, 0.95f, 2.2f, true)); _inner = Door(new Vector3(DoorX, 0, Z1), 0); Partition(new Vector3(-hw, 0, Z2), new Vector3(hw, 0, Z2), H, wall, new AnnexKit.Hole(hw + DoorX - 1.1f, 2.2f, 0, 2.5f));
        Kit.Light(new Vector3(0, H - 0.12f, 1.6f), new Color(0.95f, 0.97f, 1f), 1.7f, 6.4f); foreach (var (x, z) in new[] { (-1.8f, 5.6f), (2.6f, 6.2f), (-1.8f, 10.8f), (2.4f, 11.2f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.82f, 0.79f, 1f), 1.6f, 6.6f);
        // the airlock: suits, and the cupboard the filters come from
        _rack = Model("suits163", new Vector3(-hw + 0.004f, 0, 1.7f), -90); Kit.Collider(new Vector3(-hw + 0.24f, 1.05f, 1.7f), new Vector3(0.46f, 2.1f, 1.7f)); ClickBox(new Vector3(-hw + 0.38f, 1.2f, 1.7f), new Vector3(0.3f, 0.8f, 0.85f), 2.2f, () => { _suit = !_suit; Sound("SFX\\Interact\\PickItem2.ogg", new Vector3(-hw + 0.5f, 1, 1.7f), 6); Say(_suit ? "You zip yourself into an isolation suit. It's as much for the other party as for you." : "You hang the suit up again.", 5); });
        Model("desk", new Vector3(hw - 0.55f, 0, 1.4f), 90, true); Turn(Doc("Document SCP-163", DocText, new Vector3(hw - 0.62f, 0.79f, 1.96f)), -84); Turn(Doc("Escort's Notes 163", Notes, new Vector3(hw - 0.6f, 0.79f, 1.6f)), -97); Item("Clean Air Filter", Filter, new Vector3(hw - 0.5f, 0.05f, 2.5f)); WallMount(Kit.Plate("SMALL HANDS: YES\nBIG HANDS: NO", new Vector3(0.25f, 1.98f, Z1 - WallT / 2 - 0.014f), 180, 0.6f, AnnexPlates.Style.Steel), "163 hands"); CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Z2 - 0.7f), 315, 26, 0, new Vector3(hw - 0.42f, 0.78f, 1.0f), -90);
        // the sitting room: seats for two shapes, the games, the easel, the filter unit that needs changing
        Model("table002", new Vector3(-1.7f, 0, 4.75f), 90, true); Model("board163", new Vector3(-1.7f, 0.46f, 4.75f), 12); ClickBox(new Vector3(-1.7f, 0.55f, 4.75f), new Vector3(0.35f, 0.14f, 0.35f), 2.2f, Play); Model("stool163", new Vector3(-3.3f, 0, 7.0f), 0, true); Model("armchair002", new Vector3(-3.7f, 0, 4.7f), -90, true); Model("games163", new Vector3(-hw + 0.2f, 0, 6.0f), -90, true);
        _paint = (Node3D)Model("easel163", Easel, 140, true).FindChild("Uv", true, false)!; _paint.Visible = false; ClickBox(Easel + new Vector3(0, 1.25f, 0), new Vector3(0.45f, 0.5f, 0.4f), 2.3f, () => Say(AnnexUvLamp.On(W(Easel + new Vector3(0, 1.3f, 0))) > 0.04f ? "A hillside. Things like trees, folding their leaves away. Two suns, one of them small. It's been painted by somebody who has stood there." : "A blank canvas. The brushes beside it are wet.", 6));
        _dirty = (Node3D)WallMount(Model("vent163", Vent, 90), "163 vent").FindChild("Dirty", true, false)!; ClickBox(Vent + new Vector3(-0.1f, 0, 0), new Vector3(0.12f, 0.35f, 0.4f), 2.2f, Change);
        Model("stool121", new Vector3(hw - 1.35f, 0, 1.6f), 0, true); Model("floorlamp126", new Vector3(-hw + 0.4f, 0, 3.75f), 0, true); Model("toolboard115", new Vector3(Bench.X, 1.7f, Depth - 0.02f), 0);
        Model("trolley150", new Vector3(hw - 0.5f, 0, 9.4f), 90, true); Model("shelf133", new Vector3(hw - 0.22f, 0, 12.9f), 90, true); Model("cart101", new Vector3(-0.4f, 0, 12.8f), 15, true); Model("bookshelf114", new Vector3(-hw + 0.2f, 0, 7.75f), -90, true); foreach (var (x, z) in new[] { (-0.6f, 4.3f), (-2.7f, 5.5f) }) Model("cushion114", new Vector3(x, 0, z), x * 40);
        // the workshop
        Model("bench144", Bench, 0, true); Model("craft163", Craft, -20, true); ClickBox(Craft + new Vector3(0, 0.95f, 0), new Vector3(1.0f, 0.85f, 1.0f), 2.5f, Wreck); foreach (var (at, a) in new[] { (new Vector3(-hw + 0.45f, 0, 10.2f), 10f), (new Vector3(-hw + 0.5f, 0, 11.2f), -14f) }) Model("crate133", at, a, true); WallMount(Kit.Plate("163-1. NOT YOURS.", new Vector3(hw - 0.004f, 1.9f, 11.9f), -90, 0.7f, AnnexPlates.Style.Caution), "163 craft");
        _n = Model("castaway163", Seat, 180); _body = (Node3D)_n.FindChild("Body", true, false)!; for (int i = 0; i < 8; i++) _leg[i] = (Node3D)_n.FindChild("Leg" + i, true, false)!; for (int i = 0; i < 2; i++) { _small[i] = (Node3D)_n.FindChild("Small" + i, true, false)!; _big[i] = (Node3D)_n.FindChild("Big" + i, true, false)!; _big[i].Visible = false; }
        var grip = new Node3D { Position = new Vector3(0, 1.1f, 0), Name = "Grip" }; _n.AddChild(grip); _click = Click(grip, 2.7f, Talk); if (Loop(AnnexMesh.AssetPath("hum163.wav"), Vector3.Up, 6, HumDb) is { } s) { s.GetParent().RemoveChild(s); s.Autoplay = false; _n.AddChild(s); _hum = s; } _hh = new Heard(_hum, HumDb);
    }
    const float HumDb = -14;

    // ---------------------------------------------------------------- talking to it

    void Clap(bool yes) { Fx("clap", yes ? 1 : 2); if (Log) GD.Print($"[163] {(yes ? "yes" : "NO")}"); }
    public override void PlayFx(string fx, float[] a) { if (fx != "clap") return; _clap = (int)a[0]; _clapT = 1.5f; Sound(AnnexMesh.AssetPath(_clap == 1 ? "clap163_yes.wav" : "clap163_no.wav"), _n.Position + Vector3.Up, _clap == 1 ? 8 : 16); }
    static readonly (string q, bool yes)[] Asks = { ("Are you all right?", true), ("Do you want to go home?", true), ("Can you go home?", false), ("Can you see my face?", false), ("Are you lonely?", true), ("Am I doing this right?", false) };
    void Talk()
    {
        if (_cross > 0) { Clap(false); Say("The big hands come out from between its legs, and meet. It isn't pleased with you.", 4); return; } if (!_suit) { Clap(false); Say("It backs away, and points a small hand at the airlock, and at the suits.", 5); return; }
        if (_job > 0) { Say("It holds up one small hand, not turning round. Wait.", 3); return; } var a = Asks[_asked % Asks.Length]; var opt = new List<(string, Action)> { ($"\"{a.q}\"", () => { _asked++; Clap(a.yes); }) }; if (Inv.Slots.Any(s => s?.Data.TempName == Filter) && !_trust) opt.Add(("Hold out the clean filter", () => { Clap(true); Say("It takes your sleeve between two fingers and leads you to the unit on the wall.", 5); }));
        if (_trust && _done < Jobs) opt.Add(("Show it something of yours", Show)); opt.Add(("Leave it be", () => { })); A.Ui.ShowDialog("", _trust ? "It turns its flat, clear side to you. All the way round it, the eye is looking at you, and at everything else." : "It turns towards you, or that's what you take it for. The gills along its side are working hard.", opt.Select(o => o.Item1).ToArray(), i => { if (i >= 0 && i < opt.Count) opt[i].Item2(); });
    }
    /// <summary>What it makes of a thing: the same, better. Null: it can't see what's wrong with it.</summary>
    static (string name, string temp)? Better(ItemNode it) => (it.Data.Template.Name, it.Data.TempName) switch
    {
        (_, "gasmask") => ("Gas Mask", "supergasmask"), (_, "nvgoggles") => ("Night Vision Goggles", "finenvgoggles"), ("S-NAV 300 Navigator", _) or ("S-NAV Navigator", _) => ("S-NAV 310 Navigator", "nav"), (_, "radio") => ("Radio Transceiver", "fineradio"), (_, "vest") => ("Heavy Ballistic Vest", "finevest"), (_, "firstaid") => ("Small First Aid Kit", "finefirstaid"), (_, "eyedrops") => ("Eyedrops", "fineeyedrops"), _ => null,
    };
    void Show()
    {
        var mine = Inv.Slots.Where(s => s != null && Better(s) != null).Select(s => s!).Take(7).ToList(); if (mine.Count == 0) { Clap(false); Say("It looks over what you're carrying. There's nothing there it could do anything for.", 5); return; }
        A.Ui.ShowDialog("", "It holds out both small hands.", mine.Select(m => m.Data.Name).Append("Nothing").ToArray(), i => { if (i < 0 || i >= mine.Count || _job > 0 || !Inv.Slots.Contains(mine[i])) return; var b = Better(mine[i])!.Value; _name = b.name; _temp = b.temp; Inv.RemoveItem(mine[i]); _job = Work; _done++; Clap(true); Say("It carries it off to the workshop at arm's length, like something it's found.", 5); if (Log) GD.Print($"[163] job {_name} {_temp}"); });
    }
    void Change()
    {
        if (_trust) { Say("The needle's in the clean part of the dial.", 4); return; } var f = Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Filter); if (f == null) { Say("The filter behind the grille is black. It's a while since anybody changed it.", 5); return; } Inv.RemoveItem(f); _trust = true; _dirty.Visible = false; Sound("SFX\\Interact\\PickItem1.ogg", Vent, 7); Clap(true); Say("The clean one slides in. Behind you there's a long breath out, and then small hands clapping, and clapping.", 6);
    }
    void Play() { if (_cross > 0 || !_suit) { Say("A game's been left half way through. It looks as though white is losing.", 4); return; } _game++; Clap(_game % 3 == 0); Say(_game % 3 == 0 ? "You win. It claps its small hands. You have a feeling it saw that coming nine moves ago." : "It takes your last piece, looks at it, and gives it back to you.", 5); }
    void Wreck()
    {
        Clap(false); _cross = 45; _goal = Craft + new Vector3(-1.5f, 0, -0.6f); Say("Big hands meet with a noise like a plank breaking. You're picked up, not roughly, and put outside. The door shuts.", 6); foreach (var p in Players.All) if (p.KillTimer >= 0 && L(p.GlobalPosition).Z > Z1 && InsideLocal(L(p.GlobalPosition))) p.Teleport(W(new Vector3(0.2f, 0.7f, 1.5f)), Mathf.DegToRad(RootYawDeg + 180)); _inner.Open = false; _inner.Locked = true; if (Log) GD.Print("[163] put everybody out");
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) { Pose(dt, false); return; } if (_cross > 0 && (_cross -= dt) <= 0) { _inner.Locked = false; _goal = Seat; SayNear(_inner, "The inner door unlocks.", 4); }
        if (_job > 0)
        {
            _goal = Bench + new Vector3(0.1f, 0, -1.15f); if (new Vector2(_pos.X - _goal.X, _pos.Z - _goal.Z).Length() < 0.2f) { _yaw = Mathf.LerpAngle(_yaw, Mathf.Pi, dt * 3); if ((_tap -= dt) <= 0) { _tap = 4.4f; Sound(AnnexMesh.AssetPath("tinker163.wav"), Bench + Vector3.Up, 9); } if ((_job -= dt) <= 0) { Item(_name, _temp, Bench + new Vector3(0.1f, 0.95f, -0.12f)).Data.State = _temp is "nav" or "fineradio" ? 100 : _temp == "finenvgoggles" ? 1000 : 0; Clap(true); SayNear(W(_pos), "It steps back from the bench so that you can see what's on it.", 5, 9); _goal = Seat; if (Log) GD.Print($"[163] made {_name} {_temp}"); } }
        }
        Move(dt); bool moved = _pos.DistanceTo(_seen) > 0.0005f; _seen = _pos; _n.Position = _pos; _n.Rotation = new Vector3(0, _yaw, 0); _paint.Visible = AnnexUvLamp.On(W(Easel + new Vector3(0, 1.3f, 0))) > 0.04f; Pose(dt, moved); _hh!.Play(PlayerInside); _hh.Hear(this, dt);
    }
    void Move(float dt)
    {
        if (_goal == Seat && _job <= 0 && _cross <= 0 && _suit && PlayerLocal is var l && l.Z > Z1 && l.Z < Z2 && l.DistanceTo(_pos) > 0.5f) { var d0 = l - _pos; _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(-d0.X, -d0.Z), dt * 2); }
        var to = _goal; bool here = _pos.Z < Z2, there = _goal.Z < Z2; if (here != there) to = Mathf.Abs(_pos.X - DoorX) > 0.35f && Mathf.Abs(_pos.Z - Z2) > 0.6f ? new Vector3(DoorX, 0, Z2 + (here ? -1.0f : 1.0f)) : new Vector3(DoorX, 0, Z2 + (here ? 1.0f : -1.0f)); var d = (to - _pos) with { Y = 0 }; if (d.Length() < 0.06f) return; _pos = _pos.MoveToward(to with { Y = 0 }, dt * 0.95f); _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(-d.X, -d.Z), Mathf.Min(1, dt * 4));
    }
    void Pose(float dt, bool walking)
    {
        _t += dt; if (walking) _step += dt * 6; for (int i = 0; i < 8; i++) { float ph = _step + (i % 2) * Mathf.Pi + i * 0.4f; _leg[i].RotationDegrees = new Vector3(walking ? 9 * Mathf.Sin(ph) : 1.2f * Mathf.Sin(_t * 1.3f + i), _leg[i].RotationDegrees.Y, 0); } float br = 1 + 0.018f * Mathf.Sin(_t * (_trust ? 1.4f : 3.1f)); _body.Scale = new Vector3(br, 1, br); _body.Position = new Vector3(0, 0.015f * Mathf.Sin(_t * 1.3f), 0);
        if (_clapT > 0) _clapT -= dt; float k = _clapT > 0 ? Mathf.Abs(Mathf.Sin(_clapT * (_clap == 1 ? 13 : 4.2f))) : 1; bool tinker = _job > 0 && !walking; for (int i = 0; i < 2; i++) { float s = i == 0 ? 1 : -1; _small[i].RotationDegrees = new Vector3(tinker ? 8 * Mathf.Sin(_t * 9 + i * 2) : 0, s * (_clapT > 0 && _clap == 1 ? 24 * k - 13 : 14), 0); _big[i].Visible = _clapT > 0 && _clap == 2; _big[i].RotationDegrees = new Vector3(0, s * (34 * k - 16), 0); }
    }
    public override void JoinerTick(float dt) { bool moved = _n.Position.DistanceTo(_seen) > 0.0005f; _seen = _n.Position; Pose(dt, moved); _hh!.Play(true); _hh.Hear(this, dt); }
    public override void PlayerTick(float ft) { if (_suit && !InsideLocal(PlayerLocal, 1)) { _suit = false; Say("You leave the isolation suit behind, on its rail.", 4); } Player.Isolation = _suit; if (_rack.FindChild("SuitA", true, false) is Node3D a) a.Visible = !Players.All.Any(p => p.Isolation); }
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("163")] = Live.Of(_trust, _done, _asked, _job, _name, _temp, _cross, _pos, _yaw, _suit);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "163", 10, out var s)) return; _trust = s.B(0); _dirty.Visible = !_trust; _done = s.I(1); _asked = s.I(2); _job = s.F(3); _name = s.S(4); _temp = s.S(5); _cross = s.F(6); _pos = s.V(7); _yaw = s.F(8); _suit = s.B(9); if (_cross > 0) _inner.Locked = true; }
    public override string Describe() => $"trust {_trust} suit {_suit} job {_job:0.0} {_temp} done {_done} cross {_cross:0} at {_pos:0.0} goal {_goal:0.0} player {PlayerLocal:0.0} paint {_paint.Visible}";

    int _tst; public override int StepTest => 48;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 163 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 3) { P(A.PressAt(W(_pos + new Vector3(0, 1.1f, 0)))); P(Describe() + " | " + Messages.Text); } break;
            case "fix": if (_tst == 1) { Go(new Vector3(2.8f, 0, 6.5f)); _suit = true; Inv.PickItem(Item("Clean Air Filter", Filter, PlayerLocal)); Inv.PickItem(Item("Radio Transceiver", "radio", PlayerLocal)); } if (_tst == 2) { Change(); P(Describe() + " | " + Messages.Text); var r = Inv.Slots.First(s => s?.Data.TempName == "radio")!; var b = Better(r)!.Value; (_name, _temp) = b; Inv.RemoveItem(r); _job = Work; } if (_tst == 14) { P(Describe()); _job = 2; } if (_tst is 18 or 23) P(Describe() + $" | {Messages.Text} | items {string.Join(",", Facility.Items.Where(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && InsideLocal(L(i.GlobalPosition)) && L(i.GlobalPosition).Z > Z2).Select(i => i.Data.TempName + $"@{L(i.GlobalPosition):0.0}"))}"); break;
            case "wreck": if (_tst == 1) { Go(new Vector3(1.6f, 0, 10f)); _suit = true; } if (_tst == 2) Wreck(); if (_tst is 3 or 20) P(Describe() + $" | {Messages.Text} locked {_inner.Locked}"); if (_tst == 18) _cross = 0.5f; break;
        }
    }

    const string Notes = @"ESCORT'S NOTES 163

Day 1. It clapped at me. Small hands. I clapped back. I think I've agreed to something.

Day 6. It mended the door motor, the kettle and Dr. Reyes's hearing aid. Nobody had asked it to do the kettle. The kettle now boils in four seconds and we're not allowed to use it.

Day 11. It doesn't know we have faces.

Day 19. It painted something. We couldn't see it without the lamp. It stood and looked at it for seven minutes and then knocked it over and went and sat in the corner. We left it alone.

Day 20. It's painting again.

Day 34. The filter's late. It doesn't complain. You have to know what to listen for.";
    const string DocText = @"Item #: SCP-163

Object Class: Safe

Special Containment Procedures: SCP-163 lives in four rooms behind an airlock. The air is filtered, and the filter is to be changed every week. Isolation suits are to be worn inside, for its sake as well as ours. Cleared staff may help it with repairs and play board games with it.

It may leave when it likes, in its own suit, with an escort. It hasn't asked to for some time.

SCP-163-1 is not to be taken apart, switched on or moved by anybody, for any reason.

Description: SCP-163 is an intelligent being from somewhere else. It's two metres tall, with eight legs, clear skin, and a single eye that goes all the way round. It sees only in the ultraviolet. A lamp will show you what it has painted.

It has two pairs of hands. It claps the small ones for yes and the large ones for no. It doesn't speak.

SCP-163-1 is what it came in. By the wear on it, it had been travelling for a very long time, and it was damaged before it got here.

It has been told that we're looking for others. It clapped its small hands. That was some years ago.";
}
