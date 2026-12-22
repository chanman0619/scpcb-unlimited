using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-092 "The Best of The 5th Dimension" (rewritten by Quikngruvn, Drewbear, then Voct). Safe; the acquisition log is
/// restricted to Level 4: an Entrance Zone media archive, Level 4. Walls of small numbered lockers, a soundproof listening booth
/// with a 1970s hi-fi CD player, the safe-playback computer, a "ONE INSTANCE AT A TIME - D-CLASS ONLY" sign. The music is an
/// original 70s soul-pop pastiche. Discs (random numbers) in the lockers; a portable CD player.
/// Playing (~37 s, the article's 74 minutes compressed, halved 2026-12-18): everyone in earshot (9 m) stands still and can't stop it,
/// and anyone who walks into earshot during play is caught too - people only: SCPs are not affected (user 2026-12-18). At the end they all say "Wow, that was real cool", and the
/// disc's effect falls on every one of them. The effects (from the article): extra eyes (wide view, night sight); 2D form (slip
/// through closed doors for a minute); quintuple vision; five sneezes a minute (loud); trapped in a film (sepia, slow); boron
/// crystals (heavy, slow); height swap (towering); pentasection (death); Himalia (an icy moon - suffocation); and aging, kept as
/// four effects: 5 YEARS (a child's eye height and pace), 5 MONTHS (floor-level view, a crawl), 5 WEEKS (helpless on your back,
/// crying - an NPC may pick you up and carry you out: a unique ending if they escape; an SCP reaching you = death), 5 DAYS
/// (blind, dead soon after). The archive computer plays a disc safely and names its effect. Approved with changes 2026-12-17.
/// </summary>
public sealed partial class Scp092 : AnnexModule
{
    public override string Number => "092";
    public override string Title => "The Best of The 5th Dimension";
    public override string Zone => "EZ";
    public override string ObjectClass => "Safe";
    public override float Width => 12f;
    public override float Depth => 12f;
    public override int EntranceKey => 4;   // the acquisition log is Level 4
    public override Aabb? Realm => new Aabb(new Vector3(-22f, -42f, -16f), new Vector3(44f, 30f, 44f));

    const float K = Units.BlitzToMeters;
    const float H = 3.2f, Radius = 9f, PlayTicks = 70 * 37,   /* halved (user 2026-12-18) */ Y0 = -40f;
    static readonly Vector3 Booth = new(3.6f, 0, 9.2f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    static readonly string[] Names = {
        "extra eyes", "2D form", "quintuple vision", "five sneezes a minute", "trapped in a film", "boron crystals", "height swap",
        "pentasection", "Himalia", "aged 5 years", "aged 5 months", "aged 5 weeks", "aged 5 days" };
    const int Eyes = 0, Flat = 1, Five = 2, Sneeze = 3, Film = 4, Boron = 5, Tall = 6, Penta = 7, Himalia = 8, Years = 9, Months = 10, Weeks = 11, Days = 12;

    /// <summary>The effect on the player (-1 none) and how long it has left (ticks; -1 = until cured).</summary>
    public static int Effect = -1;
    public static float EffectT;
    public override string[] Afflictions => new[] { nameof(Effect), nameof(EffectT) };
    public override string[] PerPlayer => new[] { nameof(Effect), nameof(EffectT), nameof(_effectTick), nameof(_cry), nameof(_carrier) };
    /// <summary>What the song did to each player (co-op: each their own; the screen effects only on the one here).</summary>
    public override void PlayerTick(float ft) { if (!Annex.PhotoMode) Effects(ft, ft / 70f); }

    // playback
    bool _playing;
    float _playT;
    Vector3 _centre;
    int _disc;
    bool _safe;            // the archive computer: nobody is caught
    Node3D? _music;
    readonly HashSet<NpcHuman> _caughtNpcs = new();
    readonly HashSet<NpcMtf> _caughtMtf = new();
    bool _playerCaught;
    // the lockers: each has a hinged door that swings; 8 of the 48 hold a disc, lying inside for the player to take
    readonly List<(Node3D locker, Node3D? door, float t, bool open)> _lockers = new();
    readonly HashSet<int> _withDisc = new(), _opened = new();

    // effects
    CanvasLayer? _overlay;
    ShaderMaterial? _overlayMat;
    int _overlayKind = -1;
    OmniLight3D? _nightLight;
    AudioStreamPlayer? _cry;
    float _effectTick;
    NpcHuman? _carrier;
    bool _ended;

    public override (Vector3 eye, Vector3 at) Photo => (Booth + new Vector3(0.1f, 0, -0.75f), Booth + new Vector3(-0.3f, 0.8f, 0.85f));
    public override float? PhotoFov => 52f;   // the whole hi-fi in frame

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        _playing = false; _caughtNpcs.Clear(); _caughtMtf.Clear(); ClearNpcFx(); _opened.Clear(); _lockers.Clear(); _withDisc.Clear(); _carrier = null; _ended = false;
        while (_withDisc.Count < 8) _withDisc.Add(Rand(0, 47));
        Kit.Light(new Vector3(-2, H - 0.15f, 4), new Color(1, 0.97f, 0.9f), 0.9f, 8);
        Kit.Light(new Vector3(2, H - 0.15f, 8), new Color(1, 0.97f, 0.9f), 0.8f, 8);

        // ---- the locker walls (left and back): 3 rows x 8 small numbered lockers each
        int idx = 0;
        foreach (var (x0, z0, yaw, along) in new[] { (-hw + 0.02f, 2.5f, 90f, Vector3.Back), (-hw + 1.2f, Depth - 0.02f, 180f, Vector3.Right) })
            for (int c = 0; c < 8; c++) for (int row = 0; row < 3; row++)
            {
                int k = idx++;
                var at = new Vector3(x0, 0.6f + row * 0.55f, z0) + along * (c * 0.55f);
                var lk = Model("locker092", at, yaw);
                _lockers.Add((lk, lk.FindChild("Door", true, false) as Node3D, 0, false));
                // the locker's floor is solid (map layer) so the disc lies on it instead of dropping through to the room floor;
                // only the floor, not the whole model: the swinging door must not leave a static collider behind
                var deck = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
                deck.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.48f, 0.02f, 0.5f) }, Position = new Vector3(0, 0.01f, 0.25f) });
                lk.AddChild(deck);
                var face = at + (yaw == 90 ? new Vector3(0.45f, 0.25f, 0) : new Vector3(0, 0.25f, -0.45f));
                ClickBox(face, new Vector3(0.45f, 0.45f, 0.45f), 1.6f, () => OpenLocker(k));
            }
        WallMount(Kit.Plate("MEDIA ARCHIVE 092\nONE INSTANCE AT A TIME\nD-CLASS ONLY", new Vector3(hw - 0.004f, 2.2f, 3.5f), 270, 0.7f, AnnexPlates.Style.Caution), "092 sign");

        // ---- the listening booth: glass-fronted, soundproofed, the hi-fi on a shelf, a chair
        var foam = AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 1f);
        Partition(new Vector3(1.4f, 0, 7f), new Vector3(hw, 0, 7f), H, wall, new AnnexKit.Hole(0.4f, 1.6f, 0.9f, 2.1f, Glass: true), new AnnexKit.Hole(2.4f, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Partition(new Vector3(1.4f, 0, 7f), new Vector3(1.4f, 0, Depth - WallT / 2), H, wall);
        // a full CB doorway (it was a 1 m hole the frame didn't fit), up/down leaves: the window is right beside it (user 2026-12-17)
        Door(new Vector3(1.4f + 2.4f + Annex.DoorHoleW / 2, 0, 7f), 0, 0, open: false, mirrorButton: 1).Vertical = true;   // the outer button off the window frame (user 2026-12-17)
        Kit.Box(new Vector3(hw - 0.08f, 1.5f, 9.6f), new Vector3(0.06f, 2.6f, 4.4f), foam, 0.5f, false);
        Model("hifi092", Booth + new Vector3(0, 0.85f, 0.9f), 0);
        Model("desk", Booth + new Vector3(0, 0, 1.0f), 0, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", Booth + new Vector3(0, 0, 0.2f), 180);
        ClickBox(Booth + new Vector3(0, 1.0f, 0.9f), new Vector3(0.5f, 0.25f, 0.35f), 1.4f, HiFi);

        // ---- the safe-playback computer
        Model("desk", new Vector3(hw - 1.2f, 0, 1.4f), 270, true);
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(hw - 0.9f, 0.78f, 1.4f), 270, 1f, false);
        ClickBox(new Vector3(hw - 0.9f, 1.0f, 1.4f), new Vector3(0.3f, 0.35f, 0.4f), 1.4f, Computer);
        Doc("Document SCP-092", DocText, new Vector3(hw - 1.3f, 0.79f, 1.9f));
        Doc("Playback Log 092-H (excerpt)", PlaybackLog, new Vector3(hw - 1.4f, 0.79f, 0.9f));
        if (Annex.PhotoMode) Model("cd092", Booth + new Vector3(-0.3f, 0.79f, 0.85f), 15);   // the label photo: a disc on the booth desk
        if (!Annex.PhotoMode)
        {
            Item("Portable CD Player", "player092", new Vector3(hw - 1.5f, 0.82f, 1.2f));
            BuildHimalia();
            NpcHuman.OnEscaped = OnEscaped;
        }
    }

    public override string Describe() => $"playing {_playing} ({_playT / 70:0}s) disc {_disc} ({Names[_disc]}) caught player {_playerCaught} npcs {_caughtNpcs.Count} mtf {_caughtMtf.Count} affected {_npcFx.Count} effect {(Effect < 0 ? "-" : Names[Effect])} {EffectT / 70:0}s carrier {_carrier?.Name ?? "-"}";

    // ---------------------------------------------------------------- the discs

    void OpenLocker(int k)
    {
        var (lk, door, t, open) = _lockers[k];
        open = !open;
        _lockers[k] = (lk, door, t, open);
        Sfx.Play3D(lk, AnnexMesh.AssetPath(open ? "locker092_open.wav" : "locker092_close.wav"), 6, 0.8f);
        if (!open || !_opened.Add(k)) return;
        if (!_withDisc.Contains(k)) { Say($"Locker {LockerNo(k)}: empty, a dust-free square where a case used to sit.", 3); return; }
        // the disc lies inside: take it like any item
        var g = lk.ToGlobal(new Vector3(0, 0.06f, 0.22f));
        var disc = Facility.SpawnItem("SCP-092 Disc", "cd092", g.X / K, g.Y / K, -g.Z / K);
        disc.Data.State = Rand(0, Names.Length - 1);
        disc.Data.State2 = 0;
        Say($"Locker {LockerNo(k)}: a CD in a plain case. \"THE BEST OF THE 5TH DIMENSION\". A Foundation sticker: 092-{1000 + k * 37 % 9000}.", 4);
    }

    void Lockers(float ft)
    {
        for (int i = 0; i < _lockers.Count; i++)
        {
            var (lk, door, t, open) = _lockers[i];
            float want = open ? 1 : 0;
            if (Mathf.IsEqualApprox(t, want)) continue;
            t = Mathf.MoveToward(t, want, ft / (70 * 0.35f));
            if (door != null) door.RotationDegrees = new Vector3(0, -105 * Mathf.SmoothStep(0, 1, t), 0);
            _lockers[i] = (lk, door, t, open);
        }
    }

    static string LockerNo(int k) => $"{k / 8 + 1}-{k % 8 + 1:00}";

    ItemNode? HeldDisc => Inv.SelectedItem?.Data.TempName == "cd092" ? Inv.SelectedItem : null;
    ItemNode? AnyDisc => HeldDisc ?? Inv.Slots.FirstOrDefault(s => s?.Data.TempName == "cd092");

    void HiFi()
    {
        if (_playing) { Say("You reach for the stop button. Your hand won't do it. You don't want it to.", 3); return; }
        if (AnyDisc is not { } d) { Say("A 1970s-style hi-fi, wood and brushed aluminium, a CD tray that doesn't belong. It's waiting for a disc.", 3); return; }
        Play(d, W(Booth + new Vector3(0, 1, 0.9f)), false);
    }

    void Computer()
    {
        if (AnyDisc is not { } d) { Say("SAFE-PLAYBACK TERMINAL. \"Insert instance. Audio is analysed, never played aloud.\"", 3); return; }
        d.Data.State2 = 1;
        Say($"The drive whirs. The screen scrolls a waveform, then: \"INSTANCE EFFECT: {Names[(int)d.Data.State].ToUpper()}.\" The disc comes back out, warm.", 5);
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "cd092":
                Say(item.Data.State2 > 0 ? $"SCP-092. The archive computer says this one is: {Names[(int)item.Data.State]}." : "SCP-092, unplayed. You'll only know what it does by playing it - or by the archive computer.", 3);
                return true;
            case "player092":
                if (_playing) return true;
                if (AnyDisc is not { } d) { Say("A portable CD player with foam headphones. No disc in it.", 3); return true; }
                Play(d, Player.GlobalPosition, false);
                return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- playback

    void Play(ItemNode disc, Vector3 centre, bool safe)
    {
        _disc = (int)disc.Data.State;
        _centre = centre; _safe = safe;
        _playing = true; _playT = PlayTicks;
        _playerCaught = false; _caughtNpcs.Clear(); _caughtMtf.Clear();
        _music = new Node3D(); Root.AddChild(_music); _music.GlobalPosition = centre;
        var p = new AudioStreamPlayer3D { Stream = Sfx.Get(AnnexMesh.AssetPath($"song092_{_disc}.wav"))   /* every effect has its own tune (sfx092c.py) */, UnitSize = 6, MaxDistance = Radius * 2.2f, VolumeDb = 2, Autoplay = true };
        _music.AddChild(p);
        Say("A soft count-in, a bass line, horns. It's - actually it's good. You stop. Everyone in earshot stops.", 4);
        if (Log) GD.Print($"[092] playing disc {_disc} ({Names[_disc]}) at {centre}");
    }

    static IEnumerable<Node3D> Scps(Node? root)
    {
        if (root == null) yield break;
        foreach (var c in root.GetChildren())
            if (c is Node3D n && n is not NpcHuman && n is not NpcMtf && n.GetType().Name.StartsWith("Npc") && n.Visible) yield return n;
    }

    void Playback(float ft)
    {
        if (!_playing) return;
        _playT -= ft;
        // everyone in earshot is caught - including anyone who walks in
        // ears covered (or deaf) as it plays: it never gets in (user 2026-12-18)
        if (Player.KillTimer >= 0 && !Player.CantHear && Player.GlobalPosition.DistanceTo(_centre) < Radius) _playerCaught = true;
        if (_playerCaught) { Player.Playable = false; Player.CurrSpeed = 0; }
        foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && h.GlobalPosition.DistanceTo(_centre) < Radius && _caughtNpcs.Add(h))
                h.Compel(h.GlobalPosition, _centre);
        foreach (var h in _caughtNpcs) if (GodotObject.IsInstanceValid(h) && !h.IsDead) h.CompelAt = h.GlobalPosition;
        // MTF too (SCPs are not people: the song doesn't touch them, user 2026-12-18)
        foreach (var m in NpcMtf.All)
            if (GodotObject.IsInstanceValid(m) && !m.IsDead && m.Visible && m.GlobalPosition.DistanceTo(_centre) < Radius && _caughtMtf.Add(m))
            { m.ProcessMode = Node.ProcessModeEnum.Disabled; if (Log) GD.Print($"[092] caught {m.Name}"); }
        if (_playT > 0) return;

        // the end: "Wow, that was real cool"
        _playing = false;
        if (_music != null && GodotObject.IsInstanceValid(_music)) _music.QueueFree();
        if (_playerCaught) { Player.Playable = true; Sfx.Play2D(A, AnnexMesh.AssetPath("wow092.wav"), 0.9f); }
        foreach (var h in _caughtNpcs.Where(GodotObject.IsInstanceValid).ToList())
        {
            h.CompelAt = null;
            if (h.IsDead) continue;
            Sfx.Play3D(h, AnnexMesh.AssetPath("wow092.wav"), 10, 0.8f);
            NpcEffect(h, _disc);
        }
        foreach (var m in _caughtMtf.Where(GodotObject.IsInstanceValid).ToList())
        {
            m.ProcessMode = Node.ProcessModeEnum.Inherit;
            if (!m.IsDead) MtfEffect(m, _disc);
        }
        if (_playerCaught)
        {
            Say("\"Wow,\" you hear yourself say, along with everyone else, \"that was real cool.\"", 3);
            Start(_disc);
        }
    }

    void NpcEffect(NpcHuman h, int e)
    {
        string who = h.DisplayName;
        switch (e)
        {
            case Penta: SayNear(h, $"{who} says \"Wow, that was real cool\" - and falls apart into five equal sections.", 5, 15); h.Die(); break;
            case Days: SayNear(h, $"{who} shrinks into a newborn, then into nothing alive.", 5, 15); h.Die(); break;
            case Himalia: SayNear(h, $"{who} is gone - only a breath of freezing air where they stood.", 5, 15); h.Visible = false; h.ProcessMode = Node.ProcessModeEnum.Disabled; h.GlobalPosition += Vector3.Down * 500; break;
            case Weeks: SayNear(h, $"Where {who} stood there's a baby in an oversized uniform, wailing.", 5, 15); break;
            case Months: SayNear(h, $"{who} drops to the floor - a five-month-old, crawling out of a heap of clothes.", 5, 15); break;
            case Years: SayNear(h, $"{who} is a five-year-old now, swamped by their own uniform.", 5, 15); break;
            default: SayNear(h, $"\"Wow, that was real cool,\" says {who} - and something about them is wrong now: {Names[e]}.", 4, 15); break;
        }
        if (!h.IsDead) StartNpcFx(h, e);
    }

    // ---------------------------------------------------------------- the player's effect

    void Start(int e)
    {
        Effect = e; _effectTick = 0;
        EffectT = e switch { Eyes => 70 * 180, Flat => 70 * 60, Five => 70 * 90, Sneeze => 70 * 300, Film => 70 * 120, Boron => 70 * 180, Tall => 70 * 180, Himalia => 70 * 25, Days => 70 * 25, _ => -1 };
        Say(e switch
        {
            Eyes => "Your face itches. Then the world gets wider - you have more eyes now, and the dark isn't dark any more.",
            Flat => "You are suddenly, impossibly thin - a cut-out of yourself. Doors don't seem like much of an obstacle now.",
            Five => "Everything splits into five. You can see it all at once, and none of it clearly.",
            Sneeze => "Your nose tickles. It's going to do that a lot.",
            Film => "The colour drains to sepia, the air flickers, and everything moves like an old film reel.",
            Boron => "Your skin crackles. Dull grey crystals spread over your arms - boron. You're so heavy.",
            Tall => "You and somebody, somewhere, just swapped heights. Your head nearly brushes the ceiling.",
            Penta => "",
            Himalia => "Cold. Black sky, a huge striped planet hanging overhead. Himalia. There's no air.",
            Years => "Your clothes swamp you. Your hands are small. You're five years old.",
            Months => "You flop to the floor. Five months old. You can only crawl.",
            Weeks => "You're on your back. You can't sit up. You're five weeks old, and you start to cry.",
            Days => "Five days old. Your eyes don't work yet. It's very dark, and you're very small.",
            _ => ""
        }, 5);
        if (e == Penta) { Player.KillAs(DeathKind.Slash, null, "Pentasected: five equal sections, each one still humming the chorus."); return; }
        if (e == Himalia) Player.Teleport(W(new Vector3(0, Y0, 6)), Root.GlobalRotation.Y);
        if (e == Weeks) { Player.LiePitch = 1.5f; Player.LieNow(); }
        if (Log) GD.Print($"[092] player effect: {Names[e]}");
    }

    void EndEffect()
    {
        if (Effect == Weeks) { Player.Lying = false; Player.Playable = true; }
        Player.EyeOffset = 0; if (Effect == Eyes) Player.FovOverride = null;   // only the FOV it set (not another module's or photo mode's)
        Overlay(-1);
        if (_nightLight != null && Player.IsLocal) { _nightLight.QueueFree(); _nightLight = null; }
        if (_cry != null) { _cry.QueueFree(); _cry = null; }
        if (_carrier != null && GodotObject.IsInstanceValid(_carrier)) _carrier.CarryingPlayer = false;
        _carrier = null;
        Effect = -1; EffectT = 0;
    }

    void Effects(float ft, float dt)
    {
        if (Effect < 0) return;
        if (Player.KillTimer < 0) { EndEffect(); return; }
        if (EffectT > 0 && (EffectT -= ft) <= 0)
        {
            int was = Effect;
            if (was == Himalia) { Player.KillAs(DeathKind.Freeze, null, "Himalia, a moon of Jupiter. No air. The song was still in your head."); EndEffect(); return; }
            if (was == Days) { WorldState.EndingNotes.Add("SCP-092: aged to five days old by a CD of 1970s soul-pop."); Player.KillAs(DeathKind.Vanish, null, "Five days old, alone in the dark. You didn't last long."); EndEffect(); return; }
            EndEffect();
            Say("Whatever the song did to you has worn off.", 3);
            return;
        }
        _effectTick += ft;
        switch (Effect)
        {
            case Eyes:
                Player.FovOverride = 108;
                if (_nightLight == null && Player.IsLocal) { _nightLight = new OmniLight3D { LightColor = new Color(0.6f, 1f, 0.7f), LightEnergy = 0.8f, OmniRange = 14, ShadowEnabled = false }; Player.Camera.AddChild(_nightLight); }
                break;
            case Flat: Slip(); Overlay(Flat); break;
            case Five: Overlay(Five); break;
            case Sneeze:
                if (_effectTick > 70 * 12)
                {
                    _effectTick = 0;
                    Sfx.Play2D(A, AnnexMesh.AssetPath($"sneeze092_{Rand(0, 2)}.wav"), 0.9f);
                    NpcHuman.Noise(Player.GlobalPosition, 25);
                    Player.CameraShake = Mathf.Max(Player.CameraShake, 0.7f);
                }
                break;
            case Film: Overlay(Film); AnnexEffects.SpeedThisTick(0.6f); break;
            case Boron: AnnexEffects.SpeedThisTick(0.5f); if (!PlayerController.SprintBlocks.Contains(NoSprint)) PlayerController.SprintBlocks.Add(NoSprint); break;
            case Tall: Player.EyeOffset = 0.5f; break;
            case Himalia:
                Overlay(Film);
                Player.Stamina = Mathf.Min(Player.Stamina, 30 * EffectT / (70 * 25));
                if (_effectTick > 70 * 5) { _effectTick = 0; Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 300); }
                break;
            case Years: Player.EyeOffset = -0.5f; AnnexEffects.SpeedThisTick(0.72f); break;
            case Months: Player.EyeOffset = -0.95f; AnnexEffects.SpeedThisTick(0.3f); if (!PlayerController.SprintBlocks.Contains(NoSprint)) PlayerController.SprintBlocks.Add(NoSprint); break;
            case Weeks: Infant(dt); break;
            case Days: A.Ui.Fade = Mathf.Max(A.Ui.Fade, 0.97f); break;
        }
    }

    static bool NoSprint() => Effect is Boron or Months;

    /// <summary>2D form: walk into a closed door and you slide through the gap to its far side.</summary>
    void Slip()
    {
        if (!Player.ForwardHeld) return;
        var fwd = -Player.Camera.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
        var d = Facility.Doors.FirstOrDefault(x => GodotObject.IsInstanceValid(x) && !x.Open && x.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.0f && (x.GlobalPosition - Player.GlobalPosition).Normalized().Dot(fwd) > 0.5f);
        if (d == null) return;
        Player.GlobalPosition += fwd * 1.6f;
        Say("You turn edge-on and slide through the gap under the door.", 2);
    }

    // ---------------------------------------------------------------- five weeks old

    void Infant(float dt)
    {
        Player.Playable = false;
        if (!Player.Lying) { Player.LiePitch = 1.5f; Player.LieNow(); }
        if (_cry == null && Player.IsLocal) { _cry = new AudioStreamPlayer { Stream = LoopWav("cry092.wav"), VolumeDb = -4, Autoplay = true }; A.AddChild(_cry); }
        if (_effectTick > 70 * 3) { _effectTick = 0; NpcHuman.Noise(Player.GlobalPosition, 22); }
        // anything that isn't a person reaching you is the end
        foreach (var s in Scps(NpcHuman.All.FirstOrDefault(GodotObject.IsInstanceValid)?.GetParent()))
            if (s.ProcessMode != Node.ProcessModeEnum.Disabled && s.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.6f)
            { Player.KillAs(DeathKind.Default, null, "Something that wasn't a person found the crying first."); EndEffect(); return; }
        if (_carrier != null)
        {
            if (!GodotObject.IsInstanceValid(_carrier) || _carrier.IsDead || _carrier.KnockedOut > 0)
            {
                _carrier = null;
                Say("You hit the floor. Whoever had you is gone. You cry harder.", 3);
                return;
            }
            var fwd = -_carrier.GlobalBasis.Z; fwd.Y = 0;
            Player.GlobalPosition = _carrier.GlobalPosition + fwd.Normalized() * 0.3f + Vector3.Up * 0.5f;
            Player.EyeOffset = 0.2f;
            return;
        }
        Player.EyeOffset = 0;
        var pick = NpcHuman.All.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.KnockedOut <= 0 && h.Visible
            && h.Type != NpcHuman.Kind.Guard && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2.2f);
        if (pick == null) return;
        _carrier = pick;
        pick.CarryingPlayer = true;
        pick.HeadOut();
        Say($"{pick.DisplayName} scoops you up. \"Hey, hey. It's okay. I've got you. We're getting out of here.\"", 4);
        if (Log) GD.Print($"[092] carried by {pick.Name}");
    }

    void OnEscaped(NpcHuman h)
    {
        if (h != _carrier || _ended || Effect != Weeks) return;
        _ended = true;
        WorldState.EndingNotes.Add($"SCP-092: aged to five weeks old by a CD of 1970s soul-pop, you were carried out of the facility by {h.DisplayName}. What happened to you after that is not in any Foundation file.");
        WorldState.SelectedEnding = "SCP-092";
        if (Log) GD.Print($"[092] carried out by {h.Name}: ending");
        Player.Kill("");
    }

    static AudioStream? LoopWav(string file)
    {
        var s = Sfx.Get(AnnexMesh.AssetPath(file));
        if (s is AudioStreamWav w) { w = (AudioStreamWav)w.Duplicate(); w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); return w; }
        return s;
    }

    // ---------------------------------------------------------------- screen overlays

    const string FiveShader = @"shader_type canvas_item;
uniform sampler2D screen : hint_screen_texture, filter_linear;
void fragment() {
    vec2 uv = SCREEN_UV;
    float pane = floor(uv.x * 5.0);
    vec2 s = vec2(fract(uv.x * 5.0) * 0.6 + 0.2 + (pane - 2.0) * 0.02, uv.y);
    vec3 c = texture(screen, s).rgb;
    float edge = smoothstep(0.0, 0.02, fract(uv.x * 5.0)) * smoothstep(1.0, 0.98, fract(uv.x * 5.0));
    COLOR = vec4(c * edge, 1.0);
}";
    const string FilmShader = @"shader_type canvas_item;
uniform sampler2D screen : hint_screen_texture, filter_linear;
uniform float t;
float h(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233)) + t) * 43758.5453); }
void fragment() {
    vec3 c = texture(screen, SCREEN_UV).rgb;
    float g = dot(c, vec3(0.3, 0.59, 0.11));
    vec3 sep = vec3(g * 1.07, g * 0.87, g * 0.62);
    sep += (h(floor(SCREEN_UV * 400.0)) - 0.5) * 0.12;
    vec2 d = SCREEN_UV - 0.5;
    sep *= 1.0 - dot(d, d) * 1.4;
    sep *= 0.92 + 0.08 * sin(t * 37.0);
    COLOR = vec4(sep, 1.0);
}";
    const string FlatShader = @"shader_type canvas_item;
uniform sampler2D screen : hint_screen_texture, filter_linear;
void fragment() {
    vec3 c = texture(screen, SCREEN_UV).rgb;
    vec3 flat = floor(c * 5.0) / 5.0;
    COLOR = vec4(flat, 1.0);
}";

    void Overlay(int kind)
    {
        if (!Player.IsLocal) return;   // co-op: drawn on this screen only
        if (kind == _overlayKind) { _overlayMat?.SetShaderParameter("t", (float)(Time.GetTicksMsec() % 100000) / 1000f); return; }
        _overlay?.QueueFree(); _overlay = null; _overlayMat = null; _overlayKind = kind;
        if (kind < 0) return;
        _overlay = new CanvasLayer { Layer = 5 };
        _overlayMat = new ShaderMaterial { Shader = new Shader { Code = kind switch { Five => FiveShader, Flat => FlatShader, _ => FilmShader } } };
        var rect = new ColorRect { Material = _overlayMat, MouseFilter = Control.MouseFilterEnum.Ignore };
        rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _overlay.AddChild(rect);
        A.AddChild(_overlay);
    }

    // ---------------------------------------------------------------- Himalia

    void BuildHimalia()
    {
        var ice = AnnexMesh.Solid(new Color(0.78f, 0.82f, 0.86f), 0.35f, 0.05f);
        Kit.Box(new Vector3(0, Y0 - 0.25f, 6), new Vector3(40, 0.5f, 40), ice, 4, true);
        var black = AnnexMesh.Solid(new Color(0.005f, 0.005f, 0.01f), 1f);
        Kit.Box(new Vector3(0, Y0 + 28, 6), new Vector3(42, 0.2f, 42), black, 4, false);
        foreach (var (c, s) in new[] { (new Vector3(-20.5f, Y0 + 14, 6), new Vector3(0.2f, 28, 42)), (new Vector3(20.5f, Y0 + 14, 6), new Vector3(0.2f, 28, 42)),
                                       (new Vector3(0, Y0 + 14, -15.5f), new Vector3(42, 28, 0.2f)), (new Vector3(0, Y0 + 14, 27.5f), new Vector3(42, 28, 0.2f)) })
            Kit.Box(c, s, black, 4, true);
        for (int k = 0; k < 12; k++)
            AnnexMesh.Ball(Root, new Vector3(Rnd(-18, 18), Y0 + Rnd(-0.3f, 0.1f), Rnd(-12, 25)), Rnd(0.4f, 1.4f), ice, new Vector3(1.4f, 0.5f, 1));
        var jupiter = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.7f, 0.5f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AnnexMesh.BallHi(Root, new Vector3(-6, Y0 + 20, 24), 7f, jupiter);
        for (int b = 0; b < 4; b++) AnnexMesh.Torus(Root, new Vector3(-6, Y0 + 17.5f + b * 1.7f, 24), 7f - Mathf.Abs(b - 1.5f) * 0.6f, 0.25f, AnnexMesh.Solid(new Color(0.65f, 0.42f, 0.28f), 1f, 0, 0.3f));
        Kit.Light(new Vector3(-6, Y0 + 12, 14), new Color(1f, 0.85f, 0.7f), 1.0f, 30, false, false);
        Kit.Light(new Vector3(0, Y0 + 5, 6), new Color(0.6f, 0.7f, 0.9f), 0.5f, 20, false, false);
    }

    // ---------------------------------------------------------------- tick

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        float dt = ft / 70f;
        Playback(ft);
        NpcFx(ft);
        Lockers(ft);
    }

    public override void Test(string arg)
    {
        if (arg.StartsWith("fx") && int.TryParse(arg[2..], out int e) && e >= 0 && e < Names.Length) { EndEffect(); Start(e); }
        // "npc<N>": the three nearest people brought in front of the player, given disc N's effect (checking how it looks)
        if (arg.StartsWith("npc") && int.TryParse(arg[3..], out int ne) && ne >= 0 && ne < Names.Length)
        {
            var cam = Player.Camera;
            var fwd = -cam.GlobalBasis.Z with { Y = 0 };
            int k = 0;
            foreach (var h in NpcHuman.All.Where(x => GodotObject.IsInstanceValid(x) && !x.IsDead && x.Visible).OrderBy(x => x.GlobalPosition.DistanceTo(Player.GlobalPosition)).Take(3).ToList())
            {
                h.GlobalPosition = Player.GlobalPosition + fwd.Normalized() * 3f + cam.GlobalBasis.X * (k - 1) * 1.1f;
                h.CompelAt = h.GlobalPosition; h.Compel(h.GlobalPosition, ne == Months ? h.GlobalPosition + cam.GlobalBasis.X * 5 : Player.GlobalPosition);
                NpcEffect(h, ne); k++;
            }
        }
        else switch (arg)
        {
            case "booth": Player.Teleport(W(Booth + new Vector3(0, 0, -1)), Root.GlobalRotation.Y + Mathf.Pi); break;
            case "play":
                var d = Facility.SpawnItem("SCP-092 Disc", "cd092", 0, 0, 0); d.Data.State = Rand(0, Names.Length - 1); Inv.PickItem(d);
                Play(d, Player.GlobalPosition, false); _playT = 70 * 5; break;
            case "cure": EndEffect(); break;
        }
        GD.Print($"[092] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-092

Object Class: Safe

Special Containment Procedures: Instances of SCP-092 are kept in the numbered lockers of Media Archive 092. Only one instance may be removed at a time, and only for testing. Playback is restricted to the soundproof listening booth, with D-class subjects only. Unidentified instances are to be analysed with the safe-playback terminal, which never plays audio aloud. The acquisition log is restricted to Level 4.

Description: SCP-092 is a compact disc titled ""The Best of The 5th Dimension"", in a plain case. Many instances exist. Each holds the same 74 minutes of 1970s soul-pop. The track listing printed on the case does not match what plays.

Anyone who hears an instance play is unable to stop listening or to move away until it ends. At the end every listener says ""Wow, that was real cool"" in unison, then undergoes one of a range of effects. Each instance always causes the same effect. Recorded effects include extra eyes, a two-dimensional body, quintuple vision, compulsive sneezing, the appearance of being trapped in an old film, boron crystal growth, the exchange of height with another person, rapid aging or de-aging, and a single case where the subject was found on Himalia, a moon of Jupiter.

Note: playback near hostile entities has been proposed as a containment tool. The proposal is under review.";

    const string PlaybackLog = @"Playback Log 092-H (excerpt)

Instance 092-3311. Subject D-6610 in the booth. Ends with ""Wow, that was real cool."" Subject now has eleven eyes and reports seeing ""in the dark, all around"". Effect wore off after three hours.

Instance 092-1459. Subject D-6611. Subject reduced to the apparent age of five years. Walks and speaks like a five-year-old. Effect permanent.

Instance 092-0880. Subject D-6612. Subject reduced to an infant of about five weeks. Cried throughout recovery. Agent Halvorsen carried the subject out of the booth without being told to and has asked to be told what happens to them.

Instance 092-2075. Booth door left open. Dr. Varga, passing in the corridor, stopped outside and listened to the end. Both Dr. Varga and the subject sneezed five times a minute for the rest of the day.

Instance 092-4999. Subject D-6614 was not in the booth at the end of the track. Located by spectrometry on Himalia. Not recoverable.";
}
