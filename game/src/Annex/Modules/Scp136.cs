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
/// SCP-136 "Naked Doll" (kabu). User-approved card 2026-12-22. HCZ Level 3: a bare concrete room, a crude doll in a locked clear case on a
/// table, a chair. About a minute near it in all and it starts: laughter, a silence, and then a two-metre figure floats at each person in
/// there at walking pace, through anything. Looking at it slows you. Get out, or take the scream. Whoever has had one visit may be
/// followed later, anywhere, and being caught then is fatal. The doll smashed in time comes back new within a metre, and counts from nothing.
/// Hard limit from the card: the figure is a doll grown large, clay under a sack smock; nothing else.
/// </summary>
public sealed class Scp136 : AnnexModule
{
    public override string Number => "136";
    public override string Title => "Naked Doll";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 10f;
    public override float Depth => 11.4f;
    public override int EntranceKey => 3;   // no clearance given: Euclid default, Level 3

    const float H = 4.4f, Enough = 60, Laugh = 5, Silence = 11, Pace = 1.15f, Haunt = 42;
    static readonly Vector3 Table = new(0, 0, 6.4f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    // each player's own: seconds spent near it; what stage of a visit (0 none, 1 laughter, 2 silence, 3 here); the figure's place; the next haunting
    float _dose, _pt, _fx, _fy, _fz, _haunt = -1, _hands; int _ph; bool _seen, _away;
    readonly Node3D[] _fig = new Node3D[4]; Node3D? _doll; Vector3 _dollAt; int _look = -1; float _gone, _smash = -1, _npcT; PlayerController? _smasher;
    readonly Dictionary<NpcHuman, float> _npc = new(); static Scp136? _me;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.75f, -0.42f, Table.Z - 1.05f), Table + new Vector3(0, 0.98f, 0));
    public override float? PhotoFov => 19;

    public override void Build()
    {
        _me = this; float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), con, AnnexKit.Mat("concrete.jpg"), H);
        Kit.Light(Table + new Vector3(0, H - 0.2f, 0), new Color(1f, 0.96f, 0.86f), 3.1f, 10.3f); Kit.Light(new Vector3(-3, H - 0.2f, 1.9f), new Color(0.85f, 0.92f, 1f), 2.1f, 8.0f); Kit.Light(new Vector3(-3.4f, H - 0.2f, 9.6f), new Color(0.85f, 0.92f, 1f), 1.7f, 7.5f); Kit.Light(new Vector3(3.2f, H - 0.2f, 1.9f), new Color(0.85f, 0.92f, 1f), 1.1f, 7.5f); Kit.Light(new Vector3(3.4f, H - 0.2f, 9.6f), new Color(0.85f, 0.92f, 1f), 0.68f, 6.9f);
        // shuttering marks and tie holes: nothing else on these walls
        var line = AnnexMesh.Solid(new Color(0.29f, 0.29f, 0.28f), 1f);
        foreach (int s in new[] { -1, 1 }) { for (int i = 1; i < 5; i++) Kit.Box(new Vector3(s * (hw - 0.004f), H / 2, i * Depth / 5), new Vector3(0.008f, H - 0.01f, 0.014f), line, 1f, false); Kit.Box(new Vector3(s * (hw - 0.0045f), 2.3f, Depth / 2), new Vector3(0.007f, 0.014f, Depth - 0.02f), line, 1f, false); for (int i = 0; i < 5; i++) foreach (float y in new[] { 0.6f, 1.75f, 2.9f, 3.9f }) foreach (float d in new[] { 0.45f, 1.8f }) AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.005f), y, i * Depth / 5 + d), 0.017f, 0.01f, line, new Vector3(0, 0, 90), 12); }
        Model("case136", Table, 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-0.2f, 0, Table.Z - 2.1f), 176, 1f, true);
        // where the last subjects backed up to: scuffs along the bottom of the walls
        var sc = AnnexMesh.Solid(new Color(0.12f, 0.115f, 0.11f), 1f); var r = new Random(136); float U() => (float)r.NextDouble();
        for (int i = 0; i < 26; i++) { bool back = i % 2 == 0; float y = 0.05f + U() * U() * 0.8f; if (back) Kit.Box(new Vector3(-3.6f + U() * 7, y, Depth - 0.003f), new Vector3(0.05f + U() * 0.14f, 0.008f, 0.004f), sc, 1f, false); else Kit.Box(new Vector3(hw - 0.0035f, y, 6.5f + U() * 4.4f), new Vector3(0.005f, 0.008f, 0.05f + U() * 0.14f), sc, 1f, false); }
        Model("desk", new Vector3(3.6f, 0, 0.8f), 180, true); Turn(Doc("Document SCP-136", DocText, new Vector3(3.08f, 0.79f, 0.86f)), 5); Turn(Doc("Incident Reports I-136", Incidents, new Vector3(3.78f, 0.79f, 0.93f)), -4);
        WallMount(Kit.Plate("ONE VISIT IN THIRTY DAYS.\nONE MINUTE.\nCOUNT IT.", new Vector3(-1.75f, 1.75f, WallT + 0.004f), 0, 0.75f, AnnexPlates.Style.Danger), "136 rule");
        var clock = Kit.Readout(new Vector3(3.6f, 2.0f, WallT + 0.055f), 0, 0.9f, 0.24f, new Color(1f, 0.45f, 0.2f), 150); _clock = clock;
        CamFeed(new Vector3(-hw + 0.35f, H + CamFlush, 0.35f), 215, 26, 0, new Vector3(4.02f, 0.78f, 0.62f), 0);
        ClickBox(Table + new Vector3(0, 1.05f, 0), new Vector3(0.3f, 0.28f, 0.3f), 2f, () => Break(false), () => _doll is { Visible: true } && InCase); ClickBox(Table + new Vector3(0, 0.15f, 0), new Vector3(1.3f, 0.2f, 1.3f), 2.2f, () => Break(true), () => _doll is { Visible: true } && !InCase);
        for (int i = 0; i < _fig.Length; i++) { var f = new Node3D { Name = "Figure136_" + i, Visible = false }; f.AddChild(AnnexModels.Make("figure136")!); A.AddChild(f); f.GlobalPosition = W(new Vector3(0, -6, 5)); _fig[i] = f; if (!Annex.PhotoMode) AnnexRoomSync.Spawned.Add(f); }
        NewLook(true);
        AnnexEffects.Debuffs.Add(() => _hands > 0 ? ("paranoid", "Night terrors", _haunt >= 0 && _ph == 3, Mathf.Clamp(_hands / 120, 0, 1)) : null);
        AnnexEffects.CuredAll += () => { _haunt = -1; _hands = 0; _dose = 0; if (_away) End(); };
    }
    Label3D _clock = null!;
    bool InCase => _dollAt.Y > 0.5f;

    /// <summary>A new doll, in a new place: the case, or the floor within a metre of it.</summary>
    void NewLook(bool inCase)
    {
        int k; do k = Rng.Next(5); while (k == _look); _look = k; _doll?.QueueFree(); _dollAt = inCase ? Table + new Vector3(0, 0.817f, 0) : Table + new Vector3(Rnd(-0.45f, 0.45f), 0, (Rng.Next(2) == 0 ? -1 : 1) * Rnd(0.6f, 0.85f));
        _doll = Sent(Model("doll136_" + k, _dollAt, inCase ? Rnd(-20, 20) : Rnd(0, 360))); if (Log) GD.Print($"[136] doll {k} {(inCase ? "in the case" : "on the floor")}");
    }

    void Break(bool floor)
    {
        if (_smash >= 0) return; _smash = 0; _smasher = Player; Say(floor ? "You put your heel on it, and lean." : "Your hand goes into the glove in the side of the case. It fits a little too well. You close it.", 3);
    }
    void Smashed(PlayerController p)
    {
        _smash = -1; _doll!.Visible = false; _gone = 25; Sound("SFX\\General\\BodyFall.ogg", _dollAt, 8); if (Log) GD.Print("[136] smashed");
        foreach (var q in Players.All.ToList()) { using var __f = Players.FocusOn(q); if (_ph < 3) { _dose = 0; if (_ph > 0) Say("The room feels like a room again.", 4); _ph = 0; } }
        using var __g = Players.FocusOn(p); Say("The head comes off. You're holding nothing. There wasn't even any dust.", 5);
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; if (Array.IndexOf(CmdArgs.All, "--annexshow") >= 0) { _fig[0].Visible = true; _fig[0].GlobalPosition = W(new Vector3(-1.6f, 0.15f, 8.3f)); _fig[0].GlobalRotation = new Vector3(0, Mathf.DegToRad(RootYawDeg), 0); return; }   // (screenshots)
        if (_smash >= 0 && _smasher is { } sp)
        {
            using var __f = Players.FocusOn(sp); _smash += dt; A.Ui.Progress("BREAKING IT", Mathf.Clamp(_smash / 2.4f, 0, 1));
            if (sp.KillTimer < 0 || L(sp.GlobalPosition).DistanceTo(_dollAt with { Y = 0.6f }) > 2.7f || _doll is not { Visible: true }) _smash = -1; else if (_smash >= 2.4f) Smashed(sp);
        }
        if (_gone > 0 && (_gone -= dt) <= 0) NewLook(Rng.Next(3) == 0);
        // while a figure is out, the doll isn't there
        bool here = false; foreach (var f in _fig) here |= f.Visible && InsideLocal(L(f.GlobalPosition), 0.5f); if (_doll != null && _gone <= 0 && _doll.Visible == here) _doll.Visible = !here;
        // everybody else goes the same way: they don't last as long
        if ((_npcT += dt) < 1) return; _npcT = 0;
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.KnockedOut > 0 || ScpAttack.NumberOf(h) != null) { _npc.Remove(h); continue; } var l = L(h.GlobalPosition);
            if (!InsideLocal(l)) { if (_npc.TryGetValue(h, out var o) && (o -= 0.3f) > 0) _npc[h] = o; else _npc.Remove(h); continue; }
            float t = _npc[h] = _npc.GetValueOrDefault(h) + 1; if (t > 35) h.Fear = Mathf.Max(h.Fear, t); if (t < Enough + 20) continue;
            _npc.Remove(h); h.Fear = 100; h.KnockOut(); Sfx.Play3D(h, "SFX\\Horror\\Horror2.ogg", 12); SayNear(h, $"{h.DisplayName} backs into the wall, staring at nothing you can see, and goes down stiff as a plank.", 5); if (Log) GD.Print($"[136] took {h.DisplayName}");
        }
    }

    Node3D Mine => _fig[Mathf.PosMod(Player.Slot, _fig.Length)];
    void Hear(string wav, float vol = 1) { if (!Player.CantHear) Sfx.Play2D(Player, AnnexMesh.AssetPath(wav), vol); }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; if (Player.KillTimer < 0) { if (_ph == 3) Mine.Visible = false; _ph = 0; return; }
        var l = PlayerLocal; bool inside = InsideLocal(l) && l.Y is > -1 and < H;
        if (inside && _clock != null) _clock.Text = $"{Mathf.Min(99, _dose):00}";
        if (_hands > 0) { _hands -= dt; Player.CameraShake = Mathf.Max(Player.CameraShake, Mathf.Clamp(_hands / 60, 0.1f, 0.7f)); if (_hands > 30) { Player.RestoreSanity = false; } }
        if (!_away)
        {
            if (inside && _doll is { Visible: true } or null) _dose += inside ? dt : 0; else if (!inside) _dose = Mathf.Max(0, _dose - dt * 0.35f);
            if (_ph == 0 && inside && _dose >= Enough) { _ph = 1; _pt = 0; Hear("laugh136.wav"); if (!Player.CantHear) Say("Somebody laughs. It's close. It isn't at anything funny.", 5); if (Log) GD.Print($"[136] laughter for {Player.Slot}"); }
            else if (_ph is 1 or 2)
            {
                if (!inside) { _ph = 0; _dose = Enough * 0.6f; Say("With the door between you and it, the air loosens.", 4); return; }
                _pt += dt; if (_ph == 1 && _pt > Laugh) { _ph = 2; _pt = 0; Say("Silence.", 3); } else if (_ph == 2 && _pt > Silence) Appear(W(Table + new Vector3(0, 0.15f, 2.2f)), false);
            }
        }
        else if (_ph != 3) End();
        if (_ph == 3) { Come(dt, inside); return; }
        // the ones who've had their visit
        if (_haunt < 0 || !A.InGrid && !_testHaunt) return; if ((_haunt -= dt) > 0) return;
        if (inside || AnnexWorld.SafePlaces.Any(s => s(Player.GlobalPosition))) { _haunt = 20; return; }
        var back = Player.Camera.GlobalBasis.Z with { Y = 0 }; Appear(Player.GlobalPosition + back.Normalized() * 13 + Vector3.Down * 0.3f, true);
    }
    bool _testHaunt;

    void Appear(Vector3 at, bool away)
    {
        _ph = 3; _pt = 0; _away = away; _fx = at.X; _fy = at.Y; _fz = at.Z; var f = Mine; f.GlobalPosition = at; f.Visible = true; Hear("laugh136.wav", 0.8f); if (Log) GD.Print($"[136] figure for {Player.Slot}, {(away ? "far from its room" : "in its room")}");
        Say(away ? "That laugh again. Here. It's coming down the hall behind you, and nobody else has turned round." : "The doll isn't there any more. Something that was the doll is, and its feet don't touch the floor.", 6);
    }
    void End() { Mine.Visible = false; Mine.GlobalPosition = W(new Vector3(0, -6, 5)); _ph = 0; _away = false; _dose = 0; }

    void Come(float dt, bool inside)
    {
        var f = Mine; var at = new Vector3(_fx, _fy, _fz); var to = Player.GlobalPosition + Vector3.Down * 0.25f; _pt += dt; float d = at.DistanceTo(to);
        if (!_away && !inside) { End(); _seen = true; _haunt = Rnd(260, 520); _hands = Mathf.Max(_hands, 25); Say("It stops at the threshold, as if at glass. It keeps on smiling at the place where you were.", 6); if (Log) GD.Print($"[136] {Player.Slot} got out; again in {_haunt:0} s"); return; }
        if (_away && (_pt > Haunt || d > 60)) { End(); _haunt = Rnd(300, 600); Say("You look back. The hall is only a hall.", 5); if (Log) GD.Print($"[136] {Player.Slot} outran it"); return; }
        // straight at you, through whatever is in the way; a shade faster out here
        float v = _away ? Mathf.Lerp(1.5f, 2.35f, Mathf.Clamp(_pt / 25, 0, 1)) : Pace; at = at.MoveToward(to, v * dt); (_fx, _fy, _fz) = (at.X, at.Y, at.Z);
        float t = (float)(Engine.GetPhysicsFrames() / 60.0); f.GlobalPosition = at + Vector3.Up * Mathf.Sin(t * 1.4f) * 0.03f; if (d > 0.05f) f.GlobalRotation = new Vector3(0, Mathf.DegToRad(YawToward(at, to)), 0);
        float look = LookAt(L(at + Vector3.Up * 1.5f)); if (look > 0.72f) { AnnexEffects.SpeedThisTick(Mathf.Lerp(0.75f, 0.42f, (look - 0.72f) / 0.28f)); Player.Sanity = Mathf.Max(-840, Player.Sanity - dt * 45); }
        A.Ui.Vignette(new Color(0.02f, 0, 0), Mathf.Clamp(1 - d / 7, 0, 0.75f)); Player.CameraShake = Mathf.Max(Player.CameraShake, Mathf.Clamp(1.6f - d * 0.25f, 0, 1.6f)); if (_pt % 7 < dt) Hear("laugh136.wav", Mathf.Clamp(1.3f - d / 12, 0.25f, 1));
        if (d > 0.55f) return;
        Hear("scream136.wav"); bool away = _away; End(); if (Log) GD.Print($"[136] caught {Player.Slot} {(away ? "far away" : "in its room")}");
        if (away) { Player.KillAs(DeathKind.Touch, at, "\"Subject D-9341 was found in a corridor, rigid, without a mark on him. Two people nearby had fainted. He had been to see SCP-136 once before.\""); return; }
        _seen = true; _haunt = Rnd(200, 420); _hands = 120; Player.Sanity = -840; Player.CameraShake = 9; ScpcbD.Player.Drinks.BlurTimer = Mathf.Max(ScpcbD.Player.Drinks.BlurTimer, 70 * 9); Player.Injuries = Mathf.Max(Player.Injuries, 0.4f); Say("It screams, once, with its whole face. Then there is only the room, and the noise you're making.", 8);
    }

    public override string[] Afflictions => new[] { "_haunt", "_hands", "_seen" };
    public override string[] PerPlayer => new[] { "_dose", "_pt", "_fx", "_fy", "_fz", "_haunt", "_hands", "_ph", "_seen", "_away" };
    public override string Describe() => $"dose {_dose:0} ph {_ph} t {_pt:0} haunt {_haunt:0} hands {_hands:0} away {_away} fig {(Mine.Visible ? L(Mine.GlobalPosition) : Vector3.Zero):0.0} doll {_look} {(InCase ? "case" : "floor")} {_doll?.Visible}";

    int _tst;
    public override int StepTest => 40;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 136 {arg}: {s}"); _tst++;
        switch (arg)
        {
            case "visit": if (_tst == 1) { _dose = Enough - 1; Player.Teleport(W(new Vector3(0, 0.7f, 3.4f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst % 4 == 0) P(Describe() + $" san {Player.Sanity:0}"); break;
            case "leave": if (_tst == 1) { _dose = Enough - 1; Player.Teleport(W(new Vector3(0, 0.7f, 1.5f)), 0); } if (_tst == 20) Player.Teleport(W(new Vector3(0, 0.7f, -2f)), 0); if (_tst is 4 or 19 or 22) P(Describe()); break;
            case "smash": if (_tst == 1) { _dose = Enough - 1; Player.Teleport(W(Table + new Vector3(0, 0.7f, -1.3f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 4) { P(Describe()); P(A.PressAt(W(Table + new Vector3(0, 1.05f, 0)))); } if (_tst is 9 or 35) P(Describe()); break;
            case "haunt": if (_tst == 1) { _testHaunt = true; _seen = true; _haunt = 1; Player.Teleport(W(new Vector3(0, 0.7f, -2f)), Mathf.DegToRad(RootYawDeg + 90)); } if (_tst % 3 == 0) P(Describe() + $" kill {Player.KillTimer:0}"); break;
            case "cure": if (_tst == 1) { _seen = true; _haunt = 100; _hands = 100; } if (_tst == 3) { P(Describe()); AnnexEffects.CureAll(Player); } if (_tst == 4) P("cured: " + Describe()); break;
            case "npc": if (_tst == 1) { _tn = Human(NpcHuman.Kind.ClassD, new Vector3(1.5f, 0, 8), 0, "D-1360"); _npc[_tn] = Enough + 15; } if (_tst is 3 or 12) P($"down {_tn!.KnockedOut:0} dead {_tn.IsDead} fear {_tn.Fear:0}"); break;
        }
    }
    NpcHuman? _tn;

    const string DocText = @"Item #: SCP-136

Object Class: Euclid

Special Containment Procedures: SCP-136 is kept in an ordinary concrete room, 10 metres on a side. SCP-136-1 is in a locked case of clear plastic on a table in the middle. Cameras need not be watched while nobody is with it.

Since Incident I-136-c, only Class D personnel may go in more than once in any thirty days, unless the Director signs for it.

Description: There are two things we call SCP-136. It has no effect on animals.

SCP-136-1 is a crude doll of clay, wood, metal or cloth, 10 to 30 centimetres long. It is seldom the same doll twice. Nothing we can measure about it is unusual. When it is damaged so far that it no longer looks like a person, it vanishes, and is found again within one metre as another doll.

SCP-136-2 comes to those who stay with the doll too long. First there is laughter. Then the laughter stops. Then the doll is gone, and a figure about two metres tall floats toward whoever is there. If there are several people, each says it is coming for them. It moves at a slow walk, and nothing gets in its way. When it arrives it screams once, and vanishes.

Its mouth is much too wide. Subjects have had night terrors for up to six months. Most can't leave the room unaided.

Note: The doll does not have to be looked at. Being there is enough. Smashing it early appears to start the count again.";

    const string Incidents = @"INCIDENT REPORTS I-136

I-136-a. Dr. Simon went in of his own accord, the fourth person to do so. The viewing was ordinary. Two hours later, in the break room, he dropped his coffee and said it was coming down the hall. Two colleagues held him down, because they took it for nerves. After two minutes everybody in the room fell unconscious. Dr. Simon did not wake up.

    A request for Keter was made. It was refused. It could, the reply says, have been something else.

I-136-b. An agent standing OUTSIDE the door fainted while subjects were being helped out. Three of the subjects were in a coma.

I-136-c. Same again. Second visit, eleven days after the first.

    What the survivors have in common: they had somewhere to run to, and they ran. It does tire. Give it forty seconds or so.

    What the others have in common: somebody held them.";
}
