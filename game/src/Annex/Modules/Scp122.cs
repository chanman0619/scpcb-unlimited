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
/// SCP-122 "no more monsters." (Dr Kondraki, rewritten by Anonymous, then by Ecronak, Luxaiko and AnAnomalousWriter).
/// User-approved card 2026-12-22. LCZ Level 4: a bedroom with an empty bed (its child was evacuated before the breach and never
/// appears), the star night light on the nightstand, backup batteries, a camera with a flicker counter, sealed records. The star
/// can be carried. While it's lit, fear drains out of everyone near it. It eats batteries, and it flickers; at every flicker a tall
/// winged figure (122-2) stands in the dark at the edge of the bearer's sight, nearer each time. If it dies in your hands, it
/// reaches you, unless the star is dropped or powered again in time.
/// </summary>
public sealed class Scp122 : AnnexModule
{
    public override string Number => "122";
    public override string Title => "no more monst\u0258rs.";
    public override string ObjectClass => "Thaumiel";
    public override float Width => 7f;
    public override float Depth => 10f;
    public override int EntranceKey => 4;

    const float H = 2.7f, RoomZ = 3.6f, Full = 210;       // seconds of light in a fresh battery, new
    public const string Temp = "star122";
    static readonly Vector3 StandAt = new(1.55f, 0, 9.35f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    ItemNode _star = null!; OmniLight3D _light = null!; Node3D _angel = null!; Label3D _count = null!;
    float _wear, _flickT = 40, _off, _angelT, _death = -1, _stepT; int _flicks, _seen;
    PlayerController? _bearer; NpcHuman? _npcBearer;
    readonly Dictionary<NpcHuman, float> _calm = new();

    public override (Vector3 eye, Vector3 at) Photo => (StandAt + new Vector3(-0.35f, -0.55f, -1.5f), StandAt + new Vector3(0, 0.62f, 0));
    public override float? PhotoFov => 17;

    public static void RegisterItems() => ItemTemplates.Register("SCP-122", Temp, "annexgen:star122", "annexgen:icon:star122", "", 1f / Units.BlitzToMeters).Snd(1);

    static readonly StandardMaterial3D StarMat = new() { AlbedoColor = new Color(0.72f, 0.82f, 0.55f), EmissionEnabled = true, Emission = new Color(0.45f, 0.7f, 0.3f), EmissionEnergyMultiplier = 0.35f, Roughness = 1 };
    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        // papered in the child's room: night blue halfway up
        var blue = AnnexMesh.Solid(new Color(0.3f, 0.38f, 0.52f), 0.95f); var rail = AnnexMesh.Solid(new Color(0.85f, 0.83f, 0.78f), 0.9f);
        Partition(new Vector3(-hw, 0, RoomZ), new Vector3(hw, 0, RoomZ), H, wall, new AnnexKit.Hole(hw - 1.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(-1.6f, 0, RoomZ), 0);
        float len = Depth - RoomZ - WallT / 2 - 0.02f, mid = (Depth + RoomZ + WallT / 2) / 2;
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * (hw - 0.006f), 0.65f, mid), new Vector3(0.012f, 1.3f, len), blue, 1f, false); Kit.Box(new Vector3(s * (hw - 0.012f), 1.325f, mid), new Vector3(0.024f, 0.05f, len), rail, 1f, false); }
        Kit.Box(new Vector3(0, 0.65f, Depth - 0.006f), new Vector3(Width - 0.05f, 1.3f, 0.012f), blue, 1f, false); Kit.Box(new Vector3(0, 1.325f, Depth - 0.012f), new Vector3(Width - 0.05f, 0.05f, 0.024f), rail, 1f, false);
        Kit.Light(new Vector3(0, H - 0.15f, 1.7f), new Color(1f, 0.97f, 0.92f), 0.8f, 6);
        Kit.Light(new Vector3(-1.2f, H - 0.15f, 6.4f), new Color(0.75f, 0.82f, 1f), 0.35f, 7);

        // the observation room: monitor and flicker counter, the records, spare batteries
        CamFeed(new Vector3(-hw + 0.35f, H + CamFlush, RoomZ + 0.5f), 220, 24, 0, new Vector3(1.6f, 1.7f, RoomZ - WallT / 2 - 0.01f), 180);
        // glow stars somebody stuck on the ceiling over the bed, not quite in patterns
        for (int i = 0; i < 26; i++)
        {
            float a = i * 2.39996f, r = 0.32f * Mathf.Sqrt(i + 0.6f), s = 0.035f + i * 7 % 5 * 0.008f;
            foreach (int q in new[] { 0, 1 }) Root.AddChild(new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(s * 1.7f, s * 1.5f, 0.004f) }, MaterialOverride = StarMat, Position = new Vector3(-0.2f + Mathf.Cos(a) * r, H - 0.006f - q * 0.005f, 7.9f + Mathf.Sin(a) * r * 0.8f), RotationDegrees = new Vector3(90, i * 41 + q * 180, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        Model("desk", new Vector3(1.6f, 0, RoomZ - WallT / 2 - 0.42f), 0, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(1.6f, 0, 2.2f), 180, 1f, true);
        Kit.Box(new Vector3(2.62f, 1.7f, RoomZ - WallT / 2 - 0.03f), new Vector3(0.44f, 0.26f, 0.06f), AnnexModels12.Dark, 1f, false);
        _count = Kit.Readout(new Vector3(2.62f, 1.68f, RoomZ - WallT / 2 - 0.063f), 180, 0.34f, 0.12f, new Color(1f, 0.6f, 0.2f), 64);
        WallMount(Kit.Plate("FLICKERS SINCE POWER-ON", new Vector3(2.62f, 1.95f, RoomZ - WallT / 2 - 0.004f), 180, 0.44f, AnnexPlates.Style.White), "122 counter");
        Doc("Document SCP-122", DocText, new Vector3(1.3f, 0.79f, RoomZ - WallT / 2 - 0.5f));
        Doc("SCP-122 Use Records (Level 4)", Records, new Vector3(1.85f, 0.79f, RoomZ - WallT / 2 - 0.45f));
        Model("cabinet041", new Vector3(hw - 0.3f, 0, 1.1f), 90, true);
        Model("shelf109", new Vector3(-hw + 0.24f, 0, 1.5f), -90, true);
        Item("9V Battery", "bat", new Vector3(-hw + 0.26f, 0.95f, 1.3f)); Item("9V Battery", "bat", new Vector3(-hw + 0.26f, 0.95f, 1.46f));
        Doc("Evacuation Slip 122-1", Slip, new Vector3(1.95f, 0.79f, RoomZ - WallT / 2 - 0.68f));

        // the bedroom: the bed made, a nightstand, a toy shelf, a rug, drawings
        Model("bed122", new Vector3(0.35f, 0, 8.85f), 0, true);
        Model("nightstand122", StandAt, 0, true);
        Model("toyshelf122", new Vector3(-hw + 0.2f, 0, 7.4f), -90, true);
        Model("rug122", new Vector3(-0.9f, 0, 6.6f), 0);
        Model("dresser122", new Vector3(hw - 0.27f, 0, 6.2f), 90, true);
        Model("drawings122", new Vector3(-hw + 0.03f, 1.7f, 5.4f), -90);
        Model("battbox122", new Vector3(StandAt.X + 0.55f, 0, Depth - 0.14f), 0, true);
        WallMount(Kit.Plate("DO NOT UNPLUG", new Vector3(StandAt.X + 0.55f, 0.95f, Depth - 0.018f), 180, 0.34f, AnnexPlates.Style.Danger), "122 unplug");
        _star = Item("SCP-122", Temp, StandAt + new Vector3(0, 0.56f, -0.03f)); Turn(_star, 0); _star.Data.State = 100;

        _light = new OmniLight3D { Name = "StarLight122", LightColor = new Color(1f, 0.86f, 0.5f), LightEnergy = 1.3f, OmniRange = 6.5f }; A.AddChild(_light);
        _angel = new Node3D { Name = "Angel122", Visible = false }; A.AddChild(_angel);
        if (AnnexModels.Make("angel122") is { } m) _angel.AddChild(m);
        AnnexRoomSync.Spawned.Add(_light); AnnexRoomSync.Spawned.Add(_angel);
        var prev = Inventory.ExtraCombine;
        Inventory.ExtraCombine = (inv, sel, target) => Charge(sel, target) || prev?.Invoke(inv, sel, target) == true;
    }

    ItemNode? Star() => GodotObject.IsInstanceValid(_star) && !_star.IsQueuedForDeletion() ? _star : Facility.Items.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion() && i.Data.TempName == Temp) is { } s ? _star = s : null;
    /// <summary>On its nightstand it runs off the wall.</summary>
    bool Plugged(ItemNode s) => !s.Data.Picked && L(s.GlobalPosition).DistanceTo(StandAt + new Vector3(0, 0.56f, 0)) < 0.4f;

    bool Charge(ItemNode sel, ItemNode target)
    {
        if (target.Data.TempName != Temp || sel.Data.TempName is not ("bat" or "18vbat")) return false;
        bool strong = sel.Data.TempName == "18vbat";
        Inv.PlayPickSound(sel); Inv.RemoveItem(sel);
        target.Data.State = strong ? 200 : 100; _wear += 0.35f;
        Say(_death >= 0 ? "The battery clicks home. The star comes on, and there is nothing in front of you. There never was." : "You change the star's battery. It glows warmer.", 5);
        if (Log) GD.Print($"[122] battery: {target.Data.State:0} wear {_wear:0.00} saved {_death >= 0}");
        _death = -1; _seen = Mathf.Min(_seen, 2); Hide();
        return true;
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != Temp) return false;
        if (item != _star && item.Data.State > 0) { _star = item; _death = -1; Hide(); }   // a copy (SCP-038): the one in hand is the one that shines
        Inv.SelectedItem = item;
        Say(item.Data.State > 0 ? $"A plastic star, warm in your hand. {(item.Data.State > 60 ? "It's bright." : item.Data.State > 25 ? "It's getting dimmer." : "It won't last much longer.")} (Combine it with a battery to change it.)" : "It's dark. It needs a battery. Now.", 5);
        return true;
    }

    // ---------------------------------------------------------------- the light

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { if (Star() is { } ps) { _light.GlobalPosition = W(L(ps.GlobalPosition) + new Vector3(-0.1f, 0.25f, -0.45f)); _light.LightEnergy = 0.35f; SetGlow(ps, true); } return; }
        float dt = ft / 70f;
        var s = Star();
        if (s == null) { _light.Visible = false; Hide(); return; }
        _bearer = s.Data.Picked ? Players.All.FirstOrDefault(p => GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && p.Inv is { } i && Array.IndexOf(i.Slots, s) >= 0) : null;
        bool plugged = Plugged(s), carried = s.Data.Picked, stowed = carried && _bearer == null;
        if (plugged && s.Data.State < 100) s.Data.State = 100;
        else if (!plugged && !stowed && s.Data.State > 0) s.Data.State = Mathf.Max(0, s.Data.State - dt * 100 / Full * (1 + _wear));
        bool lit = s.Data.State > 0;
        // the flicker: oftener as the charge drops and the parts wear
        if (_off > 0) { _off -= dt; if (_off <= 0) Hide(); }
        else if (lit && !plugged && !stowed && (_flickT -= dt) <= 0)
        {
            _flickT = Mathf.Lerp(7, 34, Mathf.Clamp(s.Data.State / 100, 0, 1)) / (1 + _wear * 0.5f) * Rnd(0.8f, 1.2f);
            Flicker(s);
        }
        bool shine = lit && _off <= 0 && !stowed;
        if (_light.Visible != shine) _light.Visible = shine;
        if (shine)
        {
            _light.GlobalPosition = _bearer != null ? _bearer.GlobalPosition + _bearer.GlobalBasis * new Vector3(0.18f, 0.15f, -0.35f) : s.GlobalPosition + Vector3.Up * 0.14f;
            _light.LightEnergy = 0.35f + 0.95f * Mathf.Clamp(s.Data.State / 60f, 0, 1);
            Comfort(_light.GlobalPosition, dt);
        }
        if (!carried || _bearer != null) SetGlow(s, shine);
        _count.Text = $"{_flicks:000}";
        Dark(s, lit, dt);
    }

    static void SetGlow(ItemNode s, bool on) { if (s.Model.FindChild("Lit", true, false) is Node3D g && g.Visible != on) g.Visible = on; }

    /// <summary>Everyone near it is less afraid.</summary>
    void Comfort(Vector3 at, float dt)
    {
        foreach (var p in Players.All)
            if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(at) < 8)
                using (Players.FocusOn(p))
                {
                    p.Sanity = Mathf.Min(0, p.Sanity + dt * 70);
                    Drinks.BlurTimer = Mathf.Max(0, Drinks.BlurTimer - dt * 140);
                    Scp053.Soothe += dt * 6; Scp114.Soothe += dt * 5;
                }
        foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Fear > 0 && h.GlobalPosition.DistanceTo(at) < 10) h.Fear = Mathf.Max(0, h.Fear - dt * 25);
    }

    void Flicker(ItemNode s)
    {
        _off = Rnd(0.35f, 0.6f); _flicks++;
        Sound(AnnexMesh.AssetPath("flick122.wav"), L(_light.GlobalPosition), 5, 0.5f);
        var who = _bearer ?? Players.Nearest(_light.GlobalPosition);
        if (who == null || who.GlobalPosition.DistanceTo(_light.GlobalPosition) > 9) return;
        _seen++;
        float want = Mathf.Max(2.6f, 11f - _seen * 1.5f);
        Stand(who, want, true);
        if (Log) GD.Print($"[122] flicker {_flicks}: stands {want:0.0} m from player {who.Slot}, charge {s.Data.State:0}");
    }

    /// <summary>122-2 in the dark: at the edge of what the player sees (or straight ahead at the end), as far off as the room lets it.</summary>
    void Stand(PlayerController who, float want, bool edge)
    {
        var eye = who.Camera.GlobalPosition; var f = -who.Camera.GlobalBasis.Z with { Y = 0 }; f = f.LengthSquared() < 0.01f ? Vector3.Forward : f.Normalized();
        Vector3 best = who.GlobalPosition; float bd = -1;
        foreach (float a in edge ? new[] { 27f, -27f, 33f, -33f, 15f, -15f } : new[] { 0f, 12f, -12f })
        {
            var d = f.Rotated(Vector3.Up, Mathf.DegToRad(a)); var from = who.GlobalPosition;
            var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, from + d * (want + 0.6f), 1 | DoorNode.DoorLayer));
            float r = hit.Count > 0 ? Mathf.Min(want, from.DistanceTo((Vector3)hit["position"]) - 0.6f) : want;
            if (r > bd + 0.4f) { bd = r; best = from + d * r; }
        }
        if (bd < 1.1f) { Hide(); return; }
        float fy = AnnexWorld.Floor(A, best);
        _angel.GlobalPosition = best with { Y = fy };
        var to = eye - best; _angel.Rotation = new Vector3(0, Mathf.Atan2(-to.X, -to.Z), 0);
        _angel.Visible = true;
    }
    void Hide() { if (_angel.Visible) _angel.Visible = false; }

    /// <summary>The star has gone out in someone's hands.</summary>
    void Dark(ItemNode s, bool lit, float dt)
    {
        if (lit || _bearer is not { } p)
        {
            if (_death >= 0) { _death = -1; Hide(); if (!lit) SayNear(s.GlobalPosition, "You let go of it. The dark in front of you is only dark again.", 5); }
            return;
        }
        using var __f = Players.FocusOn(p);
        if (_death < 0) { _death = 0; _stepT = 0; Say("The star goes out.", 4); if (!p.CantHear) Sfx.Play2D(Root, "SFX\\Character\\D9341\\Heartbeat.ogg"); }
        float was = _death; _death += dt;
        A.Ui.Vignette(Colors.Black, Mathf.Clamp(_death / 6f, 0, 0.95f));
        p.LightBlink = Mathf.Max(p.LightBlink, 0.6f + _death * 0.06f);
        if ((_stepT -= dt) <= 0) { _stepT = 1.1f; Stand(p, Mathf.Max(1.2f, 7.5f - _death * 0.95f), false); if (!p.CantHear) Sfx.Play2D(Root, "SFX\\Character\\D9341\\Heartbeat.ogg", 0.8f); }
        if (was < 2 && _death >= 2) Say("It's coming. Drop the star, or give it a battery.", 4);
        if (_death < 7.5f) return;
        _death = -1; Hide();
        if (Log) GD.Print("[122] reached the bearer");
        p.KillAs(DeathKind.Vanish, null, "Subject D-9341 was found sitting against a wall in an unlit corridor with SCP-122 in both hands. Cause of death: none found. The star's battery was flat. Staff are reminded that it must never, under any circumstances, go dark.");
    }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex122.s"] = FormattableString.Invariant($"{_wear};{_flicks};{_seen};{_flickT};{(Star() == null ? -1 : _death)}");
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex122.s", out var s)) return;
        var f = s.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); if (f.Length < 5) return;
        (_wear, _flicks, _seen, _flickT, _death) = (f[0], (int)f[1], (int)f[2], f[3], f[4]);
        _star = null!; Star();
    }
    public override string Describe() => $"charge {Star()?.Data.State ?? -1:0} wear {_wear:0.00} flicks {_flicks} seen {_seen} dark {_death:0.0} angel {_angel.Visible} light {_light.Visible}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 42;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 122 {arg}: {s}");
        _tst++;
        var st = Star();
        if (_tst == 1) Player.Teleport(W(new Vector3(-0.8f, 0.7f, 5.4f)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "calm":
                if (_tst == 1) { Inv.PickItem(st!); Inv.SelectedItem = st; Player.Sanity = -500; Drinks.BlurTimer = 900; _tn = Human(NpcHuman.Kind.Clerk, new Vector3(-1, 0, 7.4f), 0, "Dr. Test"); _tn.Fear = 80; }
                if (_tst == 13) P($"sanity {Player.Sanity:0} blur {Drinks.BlurTimer:0} npc fear {_tn!.Fear:0} charge {st!.Data.State:0.0}"); break;
            case "flicker": if (_tst == 1) { Inv.PickItem(st!); Inv.SelectedItem = st; } if (_tst % 6 == 2) { _flickT = 0; } if (_tst % 6 == 3) P($"seen {_seen} angel {_angel.Visible} at {_angel.GlobalPosition.DistanceTo(Player.GlobalPosition):0.0} m off {_off:0.0}"); break;
            case "dark" or "drop" or "save":
                if (_tst == 1) { Inv.PickItem(st!); st!.Data.State = 0.2f; }
                if (_tst == 6) { P($"dark {_death:0.0} angel {_angel.Visible}"); if (arg == "drop") Inv.DropItem(st!); if (arg == "save") { var b = ToBlitz(Player.GlobalPosition); var i = Facility.SpawnItem("9V Battery", "bat", b.X, b.Y, b.Z); Inv.PickItem(i); Inv.Combine(i, st!); } }
                if (_tst == 40) P($"dead {Player.KillTimer < 0} dark {_death:0.0} angel {_angel.Visible} charge {st?.Data.State:0}"); break;
            case "plug": if (_tst == 1) { Inv.PickItem(st!); st!.Data.State = 40; } if (_tst == 3) { Inv.DropItem(st!); st!.GlobalPosition = W(StandAt + new Vector3(0, 0.56f, 0)); st.Data.X = ToBlitz(st.GlobalPosition).X; } if (_tst == 8) P($"plugged {Plugged(st!)} charge {st!.Data.State:0}"); break;
            case "figure": if (_tst == 1) { Player.Teleport(W(new Vector3(-0.8f, 0.7f, 4.6f)), Mathf.DegToRad(RootYawDeg + 180)); } _off = 3; _light.Visible = false; Stand(Player, 3.2f, false); break;
            case "hold": if (_tst == 1) { Inv.PickItem(st!); Inv.SelectedItem = st; } break;
        }
    }

    const string DocText = @"Item #: SCP-122                                       LEVEL 1/122

Object Class: Thaumiel

Special Containment Procedures: Under no circumstances is SCP-122 to lose power. At least one backup supply is kept connected. It is serviced regularly to reduce flickering, and a camera in the room counts the flickers.

Description: SCP-122 is a plastic night light in the shape of a star, made between 1960 and 1980. While it is lit, people around it feel calm, comforted and safe. It eases stress, fear, paranoia and panic, and has cut staff turnover at the site that holds it by nine tenths.

Its parts are no longer made. It dims and flickers more every year.

While it is not lit, SCP-122 [REDACTED].

For anything further see the Level 4 file.";

    const string Records = @"SCP-122 USE RECORDS                    LEVEL 4/122 - DECLASSIFIED COPY

2017 - One instance of dimming. Subject reports an angel standing beside the door all night. Says it was beautiful.

2020 - Two instances of dimming, one of flickering. The angel stood at the foot of the bed. Subject says its smile was very wide.

2022 - Four instances of flickering. The angel sat in front of the bed and watched.

ANALYSIS: It is nearer after every flicker. We had assumed that SCP-122 brings it. We now think that SCP-122 is what keeps it where it is, and that what people feel in that light is not kindness. It is the absence of the thing that is there when the light is off.

RECOMMENDATION: Keep it lit. If it goes out in your hands, let go of it. Do not wait to see what it wants.";

    const string Slip = @"EVACUATION SLIP

Subject 122-1 taken off site by car, 21:40, with Nurse Oduya and a blanket. Arrived 23:15. Asleep on arrival. Fine.

SCP-122 had to stay on its supply.

The subject asked us to leave the light on ""for whoever is there next"".";
}
