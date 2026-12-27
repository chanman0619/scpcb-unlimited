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
/// SCP-151 "The Painting" (Agent Thornsmith). User-approved card 2026-12-22. LCZ Level 3, a laboratory hung like a gallery: an oil painting of
/// the sea from underneath. Look for more than two seconds and you've begun to drown; it takes about eight minutes and nothing shows at
/// first. Bottled oxygen buys time, SCP-500 and SCP-006 cure it. It can be covered, or carried and hung where other people pass.
/// </summary>
public sealed class Scp151 : AnnexModule
{
    public override string Number => "151";
    public override string Title => "The Painting";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.6f;
    public override float Depth => 9.6f;
    public override int EntranceKey => 3;   // the article names no clearance: Euclid class default, Level 3

    const float H = 3.1f, Z1 = 3.0f, Drowned = 480, NpcDrowned = 170, Bottle = 130; public const string Pic = "painting151", O2 = "oxygen151";
    static readonly Vector3 Easel = new(1.2f, 0, 7.6f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static Scp151? _me;
    Node3D _pic = null!, _cover = null!; bool _covered, _carried, _hung; Vector3 _at; float _yaw, _t, _npcT; readonly Dictionary<ulong, float> _npc = new(); DoorNode _inner = null!; Annex.Clickable? _click;
    // each player's own
    float _drown = -1, _look, _cue; int _stage; AudioStreamPlayer? _sea;
    public override string[] Afflictions => new[] { "_drown" };
    public override string[] PerPlayer => new[] { "_drown", "_look", "_cue", "_stage", "_sea" };
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.95f, 0.05f, 5.5f), new Vector3(1.2f, 1.42f, 7.6f));
    public override float? PhotoFov => 46;
    public static void RegisterItems() { void R(string n, string t, string m) => ItemTemplates.Register(n, t, "annexgen:" + m, "annexgen:icon:" + m, "", 1f / Units.BlitzToMeters).Snd(2); R("Covered Painting", Pic, "wrapped151"); R("Medical Oxygen", O2, "oxygen144"); }

    public override void Build()
    {
        _me = this; float hw = Width / 2; var white = AnnexKit.Mat("whitewall.jpg", new Color(0.86f, 0.87f, 0.88f)); Shell(AnnexKit.Mat("wood.jpg", new Color(0.5f, 0.4f, 0.32f)), white, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, white, new AnnexKit.Hole(hw - 1.9f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 0.1f, 2.6f, 0.85f, 2.35f, true)); _inner = Door(new Vector3(-1.9f, 0, Z1), 0, 3);
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(0.95f, 0.96f, 1f), 1.9f, 6.5f); Kit.Light(new Vector3(-1.6f, H - 0.15f, 6.2f), new Color(1f, 0.95f, 0.88f), 2.6f, 8f); var spot = new SpotLight3D { Position = new Vector3(1.0f, H - 0.12f, 5.5f), LightColor = new Color(1f, 0.95f, 0.85f), LightEnergy = 3.2f, SpotRange = 5, SpotAngle = 27, SpotAttenuation = 0.7f }; Root.AddChild(spot); spot.LookAtFromPosition(W(spot.Position), W(Easel + new Vector3(0, 1.4f, 0)), Vector3.Up);
        // a track of lamps over an empty wall: the other pictures were ordinary, and were taken away
        AnnexMesh.Cyl(Root, new Vector3(0, H - 0.06f, 5.3f), 0.018f, Width - 0.9f, AnnexModels12.Dark, new Vector3(0, 0, 90), 14); foreach (float x in new[] { -2.4f, -1.0f, 1.0f, 2.5f }) { AnnexMesh.Cyl(Root, new Vector3(x, H - 0.12f, 5.32f), 0.012f, 0.1f, AnnexModels12.Dark, null, 10); AnnexMesh.Cyl(Root, new Vector3(x, H - 0.2f, 5.36f), 0.05f, 0.14f, AnnexModels12.Dark, new Vector3(-50, 0, 0), 24, 0.038f); }
        foreach (float z in new[] { 5.0f, 6.9f }) { Kit.Box(new Vector3(-hw + 0.004f, 1.55f, z), new Vector3(0.008f, 1.1f, 0.85f), AnnexMesh.Tex("plaster146.png", 1, 0.9f, 0, new Color(0.98f, 0.98f, 0.97f)), 1f, false); Kit.Box(new Vector3(-hw + 0.008f, 0.86f, z + 0.58f), new Vector3(0.016f, 0.09f, 0.14f), AnnexModels12.Paper, 1f, false); }
        Model("easel151", Easel, 0, true); _pic = Model("painting151", default, 0); _cover = AnnexModels.Make("cover151")!; _pic.AddChild(_cover); Stand();
        Model("crate051", new Vector3(-hw + 0.34f, 0, 6.9f), -86, true); Model("stool121", new Vector3(-0.35f, 0, 5.9f), 0, true); Model("extinguisher", new Vector3(-hw + 0.25f, 0, 0.75f), -90);
        Model("cabinet151", new Vector3(-2.6f, 0, Depth - 0.24f), 0, true); ClickBox(new Vector3(-2.55f, 1.0f, Depth - 0.5f), new Vector3(0.6f, 0.8f, 0.08f), 2f, () => Say("Locked. The site commander has the key. The site commander isn't answering, and there's sand in the keyhole.", 5));
        Model("bench144", new Vector3(hw - 0.45f, 0, 5.0f), 90, true); for (int i = 0; i < 3; i++) Turn(Item("Medical Oxygen", O2, new Vector3(hw - 0.42f, 0.856f, 4.62f + i * 0.29f)), 90 + i * 8); WallMount(Model("names151", new Vector3(-hw + 0.004f, 1.6f, 3.95f), -90), "151 names"); ClickBox(new Vector3(-hw + 0.1f, 1.6f, 3.95f), new Vector3(0.1f, 0.25f, 0.32f), 2f, () => A.Ui.ShowDocument("NAMES ON THE BACK", NamesText));
        Model("desk", new Vector3(hw - 0.55f, 0, 1.5f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 1.45f), -95, 1f, true); Turn(Doc("Document SCP-151", DocText, new Vector3(hw - 0.62f, 0.79f, 1.95f)), -86); CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Depth - 0.9f), 325, 24, 0, new Vector3(hw - 0.4f, 0.78f, 1.25f), -90);
        WallMount(Kit.Plate("COVER WHEN NOT IN USE.\nIT IS NEVER IN USE.", new Vector3(-0.35f, 1.7f, Z1 - WallT / 2 - 0.004f), 180, 0.62f, AnnexPlates.Style.Caution), "151 cover");
        AnnexEffects.CuredAll += () => { if (_drown >= 0) { _drown = -1; _stage = 0; Say("You cough up a cup of cold salt water, and then there's no more of it.", 6); } }; AnnexEffects.Debuffs.Add(() => _drown < 60 ? null : ("drown", _drown > 330 ? "Drowning" : "Short of breath", _drown > 300, _drown / Drowned));
    }
    void Stand() { _hung = false; _at = Easel + new Vector3(0, 1.42f, 0.022f); _yaw = 0; Put(); }
    void Put() { _pic.Visible = !_carried; _pic.Position = _at; _pic.RotationDegrees = new Vector3(_hung ? 0 : 7, _yaw, 0); _cover.Visible = _covered; if (_click != null) _click.Removed = true; _click = _carried ? null : A.AddClickable(this, _pic, 2.4f, Touch, null); if (_click != null) _click.Roams = true; }

    void Touch() => A.Ui.ShowDialog("THE PAINTING", _covered ? "A cloth, with a picture under it. The cloth moves a little, as if there were a draught." : "Look at the frame. Only at the frame.", new[] { _covered ? "Take the cloth off" : "Cover it", "Take it with you", "Leave it" }, i =>
    {
        if (i == 0) { _covered = !_covered; Put(); Sound("SFX\\Interact\\PickItem0.ogg", _at, 6); Say(_covered ? "You throw the cloth over it with your head turned away." : "The cloth slides off. There's light on the wall behind you, green, and moving.", 5); }
        else if (i == 1) { if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } if (!_covered) Say("You wrap it in its cloth before you lift it.", 4); _covered = true; _carried = true; Put(); Inv.PickItem(Item("Covered Painting", Pic, PlayerLocal + Vector3.Up * 0.3f)); if (Log) GD.Print("[151] taken"); }
    });
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName == O2) return Breathe(it, "medical oxygen"); if (it.Data.TempName != Pic) return false; var cam = Player.Camera; var from = cam.GlobalPosition; var dir = -cam.GlobalBasis.Z; dir.Y = 0; dir = dir.Normalized(); var hit = A.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, from + dir * 1.9f, 1));
        if (hit.Count == 0) { Say("Hold it up to a wall to hang it.", 4); return true; } var n = (Vector3)hit["normal"]; if (Mathf.Abs(n.Y) > 0.2f) { Say("It won't hang there.", 3); return true; } n.Y = 0; n = n.Normalized(); var p = (Vector3)hit["position"]; float fl = AnnexWorld.Floor(A, Player.GlobalPosition); _at = L(new Vector3(p.X, fl + 1.5f, p.Z) + n * 0.04f); _hung = true; _yaw = YawToward(Vector3.Zero, n) - RootYawDeg; _carried = false; _covered = false; Inv.RemoveItem(it); Put(); Sound("SFX\\Interact\\PickItem2.ogg", _at, 8);
        if (InsideLocal(_at) && _at.DistanceTo(Easel + Vector3.Up * 1.4f) < 1.2f) Stand(); Say("You hang it with your eyes shut, take the cloth off by feel, and turn round before you open them.", 6); _look = -2.5f; if (Log) GD.Print($"[151] hung at {_at:0.0} yaw {_yaw:0}"); return true;
    }
    /// <summary>A bottle of oxygen, whichever room it's from: two minutes back. False when it isn't wanted for this.</summary>
    public static bool Breathe(ItemNode it, string what)
    {
        if (_me is not { } m || m._drown < 30) { if (what == "medical oxygen") { Say("A small bottle with a mask. You're breathing perfectly well.", 4); return true; } return false; }
        m._drown = Mathf.Max(20, m._drown - Bottle); m._stage = 0; m.Inv.RemoveItem(it); Sfx.Play2D(m.Player, AnnexMesh.AssetPath("exhale.wav"), 0.8f); Say("You breathe from the bottle until it's empty. The weight on your chest goes back a little way, like a tide.", 6); if (Log) GD.Print($"[151] oxygen: {m._drown:0}"); return true;
    }

    /// <summary>Whether somebody's eyes are on it: in front of it, near enough, nothing between.</summary>
    bool Sees151(Vector3 eye, Vector3 look, float dot) { if (_covered || _carried) return false; var p = W(_at); var to = p - eye; float d = to.Length(); if (d > 13 || d < 0.05f) return false; if ((-_pic.GlobalBasis.Z).Dot(-to / d) < 0.12f || look.Dot(to / d) < dot) return false; return AnnexWorld.Clear(A, eye, p + -_pic.GlobalBasis.Z * 0.12f); }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) { _cover.Visible = false; return; } if ((_npcT -= dt) > 0) return; _npcT = 0.5f; if (_carried && !Players.All.Any(p => p.Inv?.Slots.Any(s => s?.Data.TempName == Pic) == true) && !Facility.Items.Any(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == Pic)) { _carried = false; _covered = true; Stand(); }   // (lost with whoever had it: it's found back on its easel)
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Vanished || ScpAttack.NumberOf(h) != null) continue; ulong id = h.GetInstanceId(); if (_npc.TryGetValue(id, out float w))
            {
                float b = w; w += 0.5f; _npc[id] = w; if (b < 60 && w >= 60) { h.SpeedScale = 0.75f; } if (b < 110 && w >= 110) { h.SpeedScale = 0.5f; SayNear(h, $"{h.Described} stops, leans on the wall and coughs. It sounds wet.", 5, 6); Cough(h); } if (w > 110 && (int)w % 11 == 0 && (int)b != (int)w) Cough(h);
                if (w >= NpcDrowned) { _npc.Remove(id); h.SpeedScale = 1; SayNear(h, "They go down on their knees, and a great deal of sea water comes out of them, and then they're quiet. There's a small shell in it.", 7, 8); h.Hurt(999, false); Puddle(h.GlobalPosition); if (Log) GD.Print($"[151] {h.DisplayName} drowned"); }
            }
            else if (Sees151(h.GlobalPosition + Vector3.Up * 0.85f, -h.GlobalBasis.Z, 0.4f)) { _npc[id] = 0; if (Log) GD.Print($"[151] {h.DisplayName} has looked"); }
        }
    }
    static void Cough(NpcHuman h) => Sfx.Play3D(h, AnnexMesh.AssetPath($"cough149_{Rng.Next(3)}.wav"), 10, 0.8f);
    void Puddle(Vector3 at) { var n = new Node3D(); A.AddChild(n); n.GlobalPosition = new Vector3(at.X, AnnexWorld.Floor(A, at) + 0.007f, at.Z); n.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(0.85f, 151 + Rng.Next(99), 40, 0.01f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.26f, 0.27f, 0.6f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.2f } }); Sent(n); }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; if (Player.KillTimer < 0) { Sea(-80); return; }
        if (!Player.EyesClosed && Sees151(Player.Camera.GlobalPosition, -Player.Camera.GlobalBasis.Z, 0.86f)) { float w = _look; _look += dt; if (w < 0.3f && _look >= 0.3f && _drown < 0) Say("Green water, seen from below. Light coming down in ropes. It's very well done.", 4); if (_look > 2 && _drown < 0) { _drown = 0; _stage = 0; if (Log) GD.Print("[151] looked too long"); } } else _look = _look < 0 ? Mathf.Min(0, _look + dt) : Mathf.Max(0, _look - dt * 2);
        if (_drown < 0) { Sea(-80); return; } _drown += dt; float s = _drown / Drowned; int st = _drown < 75 ? 0 : _drown < 170 ? 1 : _drown < 270 ? 2 : _drown < 365 ? 3 : 4; if (st > _stage) { _stage = st; Say(st switch { 1 => "You can hear the sea. You stop to listen. It stops a moment after you do.", 2 => "You can't get to the bottom of a breath. There's something in the way of it.", 3 => "Your sleeves are dripping. The water on the floor behind you is in the shape of your shoes.", _ => "Everything's gone green, and slow, and a long way up." }, 6); }
        Sea(Mathf.Lerp(-34, -7, Mathf.Clamp((_drown - 60) / 330, 0, 1))); if (_stage >= 2) Player.Stamina = Mathf.Min(Player.Stamina, Mathf.Lerp(75, 12, (s - 0.35f) / 0.65f)); if (_stage >= 3) { A.Ui.Tint(new Color(0.02f, 0.2f, 0.22f, 0.12f + 0.4f * (s - 0.56f) / 0.44f)); A.Ui.Vignette(new Color(0, 0.09f, 0.12f), 0.3f + 0.6f * (s - 0.56f)); } if (_stage >= 4) { AnnexEffects.SpeedThisTick(0.7f); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 60); }
        if (_stage >= 1 && (_cue -= dt) < 0) { _cue = Mathf.Lerp(26, 6, s); if (_stage >= 2 && !Player.CantHear) Sfx.Play2D(Player, AnnexMesh.AssetPath($"cough149_{Rng.Next(3)}.wav"), 0.5f); if (_stage >= 3) Puddle(Player.GlobalPosition); }
        if (_drown >= Drowned) { _drown = -1; Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 was found lying on his back in a dry corridor, forty kilometres from any coast. Cause of death: drowning. The lungs contained four litres of sea water and a small, live crab. The crab has been given a number.\""); }
    }
    void Sea(float db) { if (!Player.IsLocal) return; if (db <= -60) { if (_sea != null && GodotObject.IsInstanceValid(_sea)) _sea.Stop(); return; } if (_sea == null || !GodotObject.IsInstanceValid(_sea)) { if (Sfx.Get(AnnexMesh.AssetPath("sea151.wav"))?.Duplicate() is not AudioStreamWav w) return; w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); _sea = new AudioStreamPlayer { Stream = w }; A.AddChild(_sea); } _sea.VolumeDb = Player.CantHear ? -80 : db; if (!_sea.Playing) _sea.Play(); }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex151.s"] = FormattableString.Invariant($"{(_covered ? 1 : 0)};{(_carried ? 1 : 0)};{(_hung ? 1 : 0)};{_at.X:0.000};{_at.Y:0.000};{_at.Z:0.000};{_yaw:0.0}");
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex151.s", out var s) || s.Split(';') is not { Length: 7 } f) return; float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture); _covered = N(0) > 0; _carried = N(1) > 0; if (N(2) > 0) { _hung = true; _at = new Vector3(N(3), N(4), N(5)); _yaw = N(6); Put(); } else Stand(); }
    public override string Describe() => $"covered {_covered} carried {_carried} hung {_hung} {_at:0.0} drown {_drown:0} look {_look:0.0} stage {_stage} stamina {Player.Stamina:0} npc {string.Join(",", _npc.Values.Select(v => v.ToString("0")))} kill {Player.KillTimer:0}";

    int _tst; NpcHuman? _tn; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 151 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "look": if (_tst == 1) Go(Easel + new Vector3(0, 0, -2.4f)); if (_tst == 12) { Go(new Vector3(-1.9f, 0, 5), 90); _drown = 168; } if (_tst == 15) _drown = 268; if (_tst == 18) _drown = 363; if (_tst == 21) _drown = 477; if (_tst % 3 == 0) P(Describe() + $" | {Messages.Text}"); break;
            case "cover": if (_tst == 1) Go(Easel + new Vector3(0, 0, -1.9f), 160); if (_tst == 2) { P(A.PressAt(W(_at))); A.Ui.CloseDialog(); _covered = true; Put(); } if (_tst % 6 == 0) P(Describe()); break;
            case "hang": if (_tst == 1) { Go(new Vector3(-2.4f, 0, 6.0f), 90); _covered = _carried = true; Put(); Inv.PickItem(Item("Covered Painting", Pic, PlayerLocal + Vector3.Up * 0.3f)); } if (_tst == 4) { UseItem(Inv.Slots.First(s => s?.Data.TempName == Pic)!); P(Describe() + $" has {Inv.Slots.Any(s => s?.Data.TempName == Pic)}"); Go(new Vector3(-2.2f, 0, 4.2f), 180); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-1.2f, 0, 6.0f), 90, "D-1510"); _tn.State = 99; } if (_tst == 9) foreach (var k in _npc.Keys.ToList()) _npc[k] = NpcDrowned - 3; if (_tst % 4 == 0) P(Describe() + $" dead {_tn?.IsDead}"); break;
            case "air": if (_tst == 1) { _drown = 300; Inv.PickItem(Item("Medical Oxygen", O2, PlayerLocal + Vector3.Up)); } if (_tst == 4) UseItem(Inv.Slots.First(s => s?.Data.TempName == O2)!); if (_tst == 10) AnnexEffects.CureAll(Player); if (_tst is 3 or 6 or 12) P(Describe()); break;
        }
    }

    const string NamesText = @"(copied from the back of SCP-151, in the order in which they're written)

Anneke B.
Tomas
Tomas R. (another Tomas)
Lucie
P. Okonjo
Marit, who did the light

(below, in the same paint as the front)

    we all did the water

(below that, in a different hand, in pencil)

    It's lovely. I didn't know you could see the boat from here.";

    const string DocText = @"Item #: SCP-151

Object Class: Euclid

Special Containment Procedures: SCP-151 is to be kept in a locked cabinet, under an opaque cloth. The site commander holds the key. For research it may stand in a locked laboratory. It is to be covered whenever nobody is using it.

Do not use it.

Description: SCP-151 is an oil painting, one metre by one metre thirty. It shows the sea as you'd see it if you were in it, looking up. It isn't signed. There are names on the back.

Nothing happens to somebody who looks at it. They go home. Over the next day they have more and more trouble breathing, and at the end of the day they die. The lungs are full of sea water.

Oxygen helps for as long as there's oxygen.

It was found in an antique shop after a number of drownings, in a state that has no coast.

The names on the back belong to a class of art students who went abroad for a term. None of them has been found. Two were strong swimmers.

Looking at a photograph of it is safe. So we have been told by somebody who had only looked at a photograph.";
}
