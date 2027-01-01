using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// First-person player ported from CB's MovePlayer, MouseLook and the blink block of the main
/// loop (Main.bb). All rates are per 70 Hz tick in Blitz units, as in CB:
///  - walk 0.018/tick, sprint x2.5 while stamina lasts (-0.4/tick, -20 when emptied),
///    crouch is a toggle that divides speed by (1 + CrouchState); speed eases with
///    CurveValue(.., 20) and stops at once when no key is held
///  - gravity DropSpeed -0.006/tick^2 (capped at -2), landing hard plays a step
///  - head bob from Shake (+7 * min(sprint,1.5) per tick), footstep on every half cycle
///  - blinking: BlinkTimer counts down from BLINKFREQ (Rnd(455,665), normal difficulty) by 0.6
///    a tick, the eyes stay shut from 0 to -20; Space blinks, holding it keeps them shut
/// The collider is CB's ellipsoid (r 0.15, half-height 0.30) as a capsule.
/// For multiplayer this becomes the client side of a server-run player simulation.
/// </summary>
public partial class PlayerController : CharacterBody3D
{
    /// <summary>The player is D-9341 (CB lore): the number on their patch, and on any SCP-038 copy of them.</summary>
    public const string DNumber = "9341";
    /// <summary>Where the player is trying to walk this tick (flat, unit; zero standing): what pushes a
    /// standing NPC aside even when its body stops the player dead (NpcHuman.Nudge).</summary>
    public Vector3 WishDir;
    static readonly StringName ActSprint = "sprint", ActCrouch = "crouch", ActBlink = "blink";
    const float K = Units.BlitzToMeters;

    public Camera3D Camera { get; private set; } = null!;
    public bool Noclip;

    // ---- co-op (user 2026-12-20: up to 4 players)
    /// <summary>At this machine's keyboard and screen. The others are driven through <see cref="Cmd"/> (a bot for
    /// now, the network later): no camera of their own on screen, no HUD, their sounds placed in the world.</summary>
    public bool IsLocal = true;
    /// <summary>Index in <see cref="Players.All"/> (0 = the host).</summary>
    public int Slot;
    /// <summary>This player's sticky CB PlayerRoom (Facility.UpdatePlayerRoom).</summary>
    public ScpcbD.Sim.Map.RoomInstance? Room;
    /// <summary>What a non-local player asks for this tick; one-shot presses are cleared once read.</summary>
    public PlayerInput Cmd;
    /// <summary>SCP-294's drink effects and the like, per player (Drinks reads the focused player's).</summary>
    public readonly DrinkState DrinkFx = new();

    // CB player state
    public float Stamina = 100f, StaminaEffect = 1f;
    /// <summary>Times over that everything costs in stamina (SCP-198 full to the brim: 3).</summary>
    public float StaminaUse = 1f;
    /// <summary>Co-op host: stamina the host's game took from a joined player (a punch, a shove), sent to their
    /// machine - which runs their stamina itself - with the vitals, and cleared.</summary>
    // ---- co-op host: what the host's game did to a joined player's body between its own ticks (their machine moves
    // it and reports it back, so a drain, a pull on the view or a shove made here would be lost) - sent to them
    public bool NetTracked;
    public float NudgeStamina, NudgeYaw, NudgePitch, NudgeBlink;
    /// <summary>Eyes held shut here (a blackout's BlinkTimer = -10, set again every tick): the lowest value set, sent as
    /// it is - as a change it piled up (user 2026-12-21: the joiner's eyes went to -1400, then +600).</summary>
    public float NudgeEyes;
    /// <summary>Joined player: the host holds these eyes shut (a blackout) until then - its word comes ~10 times a second
    /// and the blink here would open them again in between.</summary>
    public float HoldEyes; public ulong HoldEyesUntil;
    /// <summary>Every push since they were last moved whole (PushEpoch counts those moves). Their report says how much of it is in
    /// their position; the rest is on its way to them and added here. (Without that, code that puts someone at a set place saw
    /// them back at the old one until their answer came, and pushed again each tick. Pushes never go through a wall or a floor:
    /// a joined player going into SCP-860's forest was pressed through its floor; 2026-12-24)</summary>
    public Vector3 NudgePos; public int PushEpoch;
    bool _hasBase; float _bSt, _bYaw, _bPitch, _bBlink; Vector3 _bPos;
    void NudgeBefore()
    {
        if (!NetTracked || !_hasBase) return;
        NudgeStamina += Stamina - _bSt;
        // (the view the same way as the pushes: a running total, and held here till their report has it. It overshot when it was set each tick,
        // or together with a move; 2026-12-24)
        float dy = Mathf.Wrap(_yaw - _bYaw, -Mathf.Pi, Mathf.Pi), dp = _pitch - _bPitch;
        // (not "!= 0": the wrap gives -9e-8 for no turn at all, and every tick then put their view back to what it was before their report)
        if (Mathf.Abs(dy) > 1e-5f || Mathf.Abs(dp) > 1e-5f) { NudgeYaw += dy; NudgePitch += dp; Cmd.Yaw = _yaw; Cmd.Pitch = _pitch; }
        if (BlinkTimer < 0 && BlinkTimer != _bBlink) NudgeEyes = Mathf.Min(NudgeEyes, BlinkTimer);   // shut: as it is
        else NudgeBlink += BlinkTimer - _bBlink;
        var push = GlobalPosition - _bPos;
        if (push.LengthSquared() > 4 && Moved != null) { NudgePos = Vector3.Zero; NudgeYaw = NudgePitch = 0; PushEpoch++; Moved(this, _yaw); }   // put somewhere else: told whole
        else NudgePos += push;
    }
    void NudgeAfter() { if (!NetTracked) return; _hasBase = true; _bSt = Stamina; _bYaw = _yaw; _bPitch = _pitch; _bBlink = BlinkTimer; _bPos = GlobalPosition; }
    /// <summary>Co-op host: the joined player's own report of their body, taken in without counting as the host's doing.</summary>
    public void NetReport(Vector3 pos, float blink, float? stamina, Vector3 push = default)
    {
        var was = GlobalPosition;
        GlobalPosition = pos;
        if (push.LengthSquared() > 1e-8f && !Noclip) MoveAndCollide(push);   // what's still on its way to them
        if (_hasBase) { _bPos += GlobalPosition - was; _bBlink += blink - BlinkTimer; if (stamina is { } s) _bSt += s - Stamina; }
        BlinkTimer = blink;
        if (stamina is { } s2) Stamina = s2;
    }
    /// <summary>This player's keys, wherever they sit (co-op: a joined player's come with their body's report).</summary>
    public bool SprintHeld => IsLocal ? ScpcbD.Core.KeyBinds.Held("sprint") : Cmd.Sprint;
    public bool ForwardHeld => IsLocal ? Input.IsActionPressed(Sn.Of("move_forward")) : Cmd.FwdHeld;
    /// <summary>Blink pressed just now (one reader: it's taken).</summary>
    public bool TakeBlinkPress() { if (IsLocal) return Input.IsActionJustPressed(Sn.Of("blink")); bool b = Cmd.BlinkTap; Cmd.BlinkTap = false; return b; }
    public void ClearNudges() { NudgeStamina = NudgeBlink = NudgeEyes = 0; }
    /// <summary>CB Sanity: recovers toward 0; below -200 the screen darkens (up to 0.6).</summary>
    public float Sanity;
    public bool RestoreSanity = true;
    public float BlinkTimer, BlinkFreq, BlinkEffect = 1f, EyeIrritation;
    public bool Crouch;
    /// <summary>Being sick (Sickness): seconds into it, whether they were crouching before, how far down on the knee (0..1) and how hard the heave is.</summary>
    public float SickT, Kneel, Heave; public bool SickBefore;
    public float CrouchState, CurrSpeed, Shake, DropSpeed, Injuries, Bloodloss;
    /// <summary>SCP-040's changes: BleedMult scales blood loss (thicker skin), StaminaBonus adds to the stamina cap (bigger lungs).</summary>
    public static float BleedMult { get => Players.Focus?.BleedMultOwn ?? 1f; set { if (Players.Focus is { } p) p.BleedMultOwn = value; } }
    public static float StaminaBonus { get => Players.Focus?.StaminaBonusOwn ?? 0; set { if (Players.Focus is { } p) p.StaminaBonusOwn = value; } }
    /// <summary>Each player's own (co-op): the statics above read the focused player's.</summary>
    public float BleedMultOwn = 1f, StaminaBonusOwn;
    /// <summary>Guards' view of this player (NpcHuman.PlayerHostile / PlayerDetainedTimer / PlayerDisguise, per player).</summary>
    public float GuardHostile, GuardDetained;
    /// <summary>SCP-113: nobody hunting them knows this face yet (until they're seen doing wrong).</summary>
    public bool NewFace;
    public ScpcbD.World.Npcs.HumanRole? Disguise;
    /// <summary>The guard ordering this player about (NpcHuman.PlayerOrderedBy, per player).</summary>
    public ScpcbD.World.Npcs.NpcHuman? OrderedBy;
    void GuardTimers()
    {
        if (GuardHostile > 0) GuardHostile--;
        if (GuardDetained > 0) GuardDetained--;
        if (OrderedBy is { } g && (!IsInstanceValid(g) || g.IsDead || g.KnockedOut > 0)) OrderedBy = null;
    }
    public float CameraShake;
    /// <summary>Sees in the dark as far as night vision goes, without the green (SCP-195).</summary>
    public bool DarkEyes;
    /// <summary>This player's own inventory (co-op: each player carries their own; the screens show the local one's).</summary>
    public ScpcbD.Player.Inventory? Inv;
    PlayerBody? _bodyLoot;
    /// <summary>Co-op: this player's body as a searchable one (see PlayerBody).</summary>
    public PlayerBody BodyLoot => _bodyLoot ??= new PlayerBody(this);
    /// <summary>This player's own hands on doors, buttons and levers.</summary>
    public ScpcbD.Player.Interaction? Act;
    /// <summary>Inventory and keypad commands waiting (co-op: another player's screens; run on their inventory's tick).</summary>
    public readonly System.Collections.Generic.Queue<ScpcbD.Player.PlayerAct> Acts = new();
    /// <summary>CB LightBlink: the lights flicker (darkness up to LightBlink*Rnd(0.3,0.8)).</summary>
    public float LightBlink;
    /// <summary>Darkness of the screen overlay this tick (CB darkA): blinking etc.</summary>
    public float DarkA { get; set; }
    /// <summary>How loud the player is (NPC hearing), decays each tick.</summary>
    public float PlayerSoundVolume;
    public bool Playable = true;
    /// <summary>SCP-008 infection (0..100), IsZombie (no sprint/crouch) and ForceMove (walks the
    /// player forward at this speed factor during the infection's last scene).</summary>
    public float Infect;
    /// <summary>SCP-914 effects: 1:1 mirrors the mouse; fine/very fine make the player superhuman
    /// (triple speed, shaking) until they burn out after 50 s.</summary>
    public bool InvertMouse, SuperMan;
    public float SuperManTimer;
    public bool IsZombie;
    public float ForceMove;
    /// <summary>Walking speed multiplier (SCP annex effects set it each tick).</summary>
    public float SpeedMult = 1f;
    /// <summary>Annex slowness, this player's own (AnnexEffects.Slow / SpeedThisTick go to the focused player: co-op,
    /// user 2026-12-21 - they were one for the whole game, and slowed the host for what happened to a joiner).</summary>
    public float SlowTimerOwn, SlowFactorOwn = 1f, SpeedWantOwn = 1f;
    /// <summary>Seconds SCP-148 has been carried without a break (Telekill).</summary>
    public float TelekillT;
    /// <summary>Faster legs (SCP-150), reset each tick.</summary>
    public float SpeedUpOwn = 1f;
    /// <summary>SCP-150: how much of this player is shell (3: bullets mostly don't matter), medicine that no longer works, and how steady
    /// the gun arm is (times the spread). Set by its module every tick.</summary>
    public int Shell150; public bool NoMedicine; public float Steady = 1f; public float Might;   // (Might: SCP-195, what a punch does on top)
    /// <summary>Things that stop the player sprinting (SCP-098's cut tendon); annex modules add theirs, a new annex clears them.</summary>
    public static readonly System.Collections.Generic.List<System.Func<bool>> SprintBlocks = new();
    /// <summary>Wounds don't slow you (SCP-021's host: the dragon carries the pain).</summary>
    public bool IgnoreInjurySlow;
    /// <summary>Body yaw in Blitz degrees (EntityYaw(Collider)).</summary>
    public float YawDeg { get => Mathf.RadToDeg(_yaw); set => _yaw = Mathf.DegToRad(value); }
    public float PitchDeg { get => -Mathf.RadToDeg(_pitch); set => _pitch = Mathf.Clamp(Mathf.DegToRad(-value), -1.5f, 1.5f); }
    /// <summary>Equipment (CB Wearing* globals): 0 = off, otherwise the item variant.</summary>
    public int WearingGasMask, WearingVest, WearingHazmat, WearingNightVision;
    /// <summary>In one of SCP-163's isolation suits.</summary>
    public bool Isolation;
    /// <summary>Co-op: what this player visibly wears and carries (PlayerGear; the host works it out, joiners are told).</summary>
    public GearBits Gear;
    /// <summary>Ticks left standing still whatever keys are down (their hands and eyes are on something else: SCP-115's controller). Looking round still works.</summary>
    public int HoldFeet;
    /// <summary>Wearing SCP-143's armour: twice a ballistic vest, and it weighs nothing. Worn the way a vest is.</summary>
    public bool Bladewood => WearingVest == BladewoodVest;
    public const int BladewoodVest = 3;
    /// <summary>How much of a blow gets through what's worn: 'vest' with a ballistic vest on, half of that in the bladewood armour
    /// (user 2026-12-25: "twice as strong as the ballistic vest"), all of it with neither.</summary>
    public float Through(float vest) => WearingVest <= 0 ? 1 : Bladewood ? vest * 0.5f : vest;
    /// <summary>No footsteps until then: not on the floor (SCP-144's rope).</summary>
    public ulong NoStepsUntil;
    /// <summary>Wearing1499: 0 off, 1 SCP-1499, 2 the refined one (stamina recovers).</summary>
    public int Wearing1499;
    /// <summary>Wearing714: 0 off, 1 SCP-714, 2 the plain ring.</summary>
    public int Wearing714;
    /// <summary>I_427: the locket open, and how long it has been open (ticks).</summary>
    public bool Scp427Using;
    public float Scp427Timer;
    /// <summary>SCP1025state[0..5]: the diseases from reading SCP-1025.</summary>
    public readonly float[] Scp1025State = new float[6];
    /// <summary>HealTimer (seconds): the syringes' slow healing.</summary>
    public float HealTimer;
    /// <summary>CurrCameraZoom: CameraZoom(1 + z / 400, at most 1.1), falling by one a tick.</summary>
    public float CameraZoom;
    /// <summary>A fixed field of view (the annex label photo's zoom); null = normal.</summary>
    public float? FovOverride;
    /// <summary>Set by SCP-106's sinkhole while it pulls you through the floor.</summary>
    public bool Sinking;
    public float BlinkEffectTimer, StaminaEffectTimer;
    /// <summary>Stamina cap from carried items (finevest in the inventory: 60).</summary>
    public System.Func<float>? StaminaCap;
    /// <summary>The annex SCPs' caps (a lost foot, the stairs' tiredness), about whichever player is in focus. (They hung on the host's
    /// player alone: a joined player ran on with one foot; 2026-12-24)</summary>
    public static readonly System.Collections.Generic.List<System.Func<float>> StaminaCaps = new();
    /// <summary>Joined player: the host's word on it.</summary>
    public float NetStaminaCap = float.MaxValue;
    public float CapNow()
    {
        float c = Mathf.Min(NetStaminaCap, StaminaCap?.Invoke() ?? float.MaxValue);
        if (StaminaCaps.Count > 0) { using var __f = Players.FocusOn(this); foreach (var f in StaminaCaps) c = Mathf.Min(c, f()); }
        return c;
    }
    /// <summary>A hostile NPC or SCP is after the player (GameRoot.UnderThreat).</summary>
    public System.Func<bool>? Threatened;
    bool _threat; int _threatEval; float _hurtSum; ulong _hurtMs;
    /// <summary>The stamina pool: half again as big while nothing is after you (user 2026-12-12: "when not under
    /// attack by a hostile npc or scp max stamina should be 1.5X more"); the usual 100 while something is, or
    /// within 10 s of being hurt. The upgraded gas mask doubles it (user 2026-12-17, in place of CB's near-endless
    /// stamina while wearing it).</summary>
    public float MaxStamina => ((_threat ? 100f : 150f) + StaminaBonus) * (WearingGasMask == 2 ? 2f : 1f);
    public bool UnderThreat => _threat;
    /// <summary>CB KillTimer: 0 alive, negative counting down after death (-360: death menu).</summary>
    public float KillTimer;
    /// <summary>CB FallTimer: negative while collapsing after SCP-106's grab.</summary>
    public float FallTimer;

    /// <summary>Start the collapse (FallTimer = Min(-1, FallTimer)); the head drops like on death.</summary>
    public void Fall()
    {
        if (FallTimer < 0 || KillTimer < 0) return;
        FallTimer = -1;
        _killAnim = Rand(0, 1);
        _headDrop = 0;
        Playable = false;
    }

    /// <summary>Shoot(..., hitProb, instaKill) from a guard's gun (Main.bb): hit chances, the vest's
    /// protection, wound messages, Injuries capped at 4.</summary>
    public void Shot(float hitProb, bool instaKill, string deathMsg, Vector3? missFrom = null)
    {
        if (KillTimer < 0) return;
        if (instaKill) { Kill(deathMsg); Sfx.Play2D(this, "SFX\\General\\BulletHit.ogg"); return; }
        if (Rnd(0, 1) > hitProb) { if (missFrom is { } f) BulletMiss(f); return; }
        if (ScpcbD.Annex.Scp150.Deflects(this)) { Sfx.Play3D(this, ScpcbD.Annex.AnnexMesh.AssetPath("shell150.wav"), 10, 0.7f); if (Messages.Timer < 64 * 4) Messages.Show("A bullet cracks off your shoulder. It leaves a mark, and then the mark goes.", 70 * 4); return; }
        if (Bladewood) { ScpcbD.Annex.Scp143.BulletOn(this, deathMsg); return; }
        string msg = "";
        if (WearingVest > 0)
        {
            if (WearingVest == 1)
                switch (Rand(1, 8))
                {
                    case 1: case 2: case 3: case 4: case 5: Stamina = 0; msg = "A bullet penetrated your vest, making you gasp."; Injuries += Rnd(0.1f, 0.5f); break;
                    case 6: msg = "A bullet hit your left leg."; Injuries += Rnd(0.8f, 1.2f); break;
                    case 7: msg = "A bullet hit your right leg."; Injuries += Rnd(0.8f, 1.2f); break;
                    default: Stamina = 0; msg = "A bullet struck your neck, making you gasp."; Injuries += Rnd(1.2f, 1.6f); break;
                }
            else if (Rand(1, 10) == 1) { Stamina -= 1; msg = "A bullet hit your chest. The vest absorbed some of the damage."; Injuries += Rnd(0.8f, 1.1f); }
            else { msg = "A bullet hit your chest. The vest absorbed most of the damage."; Injuries += Rnd(0.1f, 0.5f); }
            if (Injuries >= 5 && Rand(1, 3) == 1) Kill(deathMsg);
        }
        else
            switch (Rand(1, 6))
            {
                case 1: Kill(deathMsg); break;
                case 2: msg = "A bullet hit your left leg."; Injuries += Rnd(0.8f, 1.2f); break;
                case 3: msg = "A bullet hit your right leg."; Injuries += Rnd(0.8f, 1.2f); break;
                case 4: msg = "A bullet hit your right shoulder."; Injuries += Rnd(0.8f, 1.2f); break;
                case 5: msg = "A bullet hit your left shoulder."; Injuries += Rnd(0.8f, 1.2f); break;
                default: msg = "A bullet hit your right shoulder."; Injuries += Rnd(2.5f, 4.0f); break;
            }
        if (msg != "" && Messages.Timer < 64 * 4) Messages.Show(msg, 70 * 6);
        Injuries = Mathf.Min(Injuries, 4f);
        Sfx.Play2D(this, "SFX\\General\\BulletHit.ogg");
    }

    /// <summary>MovePlayer's bleeding: Injuries above 1 drain blood; over 60 you faint into a crouch,
    /// at 100 you die.</summary>
    void UpdateBleeding()
    {
        if (GodMode) { Injuries = Bloodloss = Infect = 0; }
        // 0 health from a hostile's blow: the hit that takes you to 5 wounds kills outright, as that SCP's kill
        // (user 2026-12-12: the death animations play when the SCP takes you to 0 health)
        if (KillTimer >= 0 && Injuries >= 5f && KillingBlow) { Kill(DeathMsg); return; }
        if (Injuries > 1f)
        {
            float before = Bloodloss;
            Drinks.BlurTimer = Mathf.Max(Mathf.Max(Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 100f)) * Bloodloss * 30f, Bloodloss * 2 * (2 - CrouchState)), Drinks.BlurTimer);
            if (!ScpEffects.Protected427(this)) Bloodloss = Mathf.Min(Bloodloss + Mathf.Min(Injuries, 3.5f) / 300f * BleedMult, 100);
            if (before <= 60 && Bloodloss > 60) Messages.Show("You are feeling faint from the amount of blood you have lost.", 70 * 4);
        }
        if (Bloodloss > 0)
        {
            if (Rnd(0, 200) < Mathf.Min(Injuries, 4f))
            {
                // a drop of blood on the floor under you (CB: blooddrop decal 15/16, sized by the injuries)
                var at = GlobalPosition + new Vector3(Rnd(-0.1f, 0.1f), 0, Rnd(-0.1f, 0.1f));
                ScpcbD.World.Decals.SpawnOnFloor(this, Rand(15, 16), at, Rnd(0.03f, 0.08f) * Mathf.Min(Mathf.Max(Injuries, 0.5f), 3f));
                Sfx.Play2D(this, $"SFX\\Character\\D9341\\BloodDrip{Rand(0, 2)}.ogg", Rnd(0, 0.8f));
            }
            if (Bloodloss > 60) Crouch = true;
            if (Bloodloss >= 100) Kill(DeathMsg);
        }
    }

    /// <summary>MoveToPocketDimension: end the fall at a new spot with the eyes shut.</summary>
    public void EndFall(Vector3 feet)
    {
        FallTimer = 0;
        Teleport(feet);
        BlinkTimer = -10;
        Injuries += 0.5f;
        Playable = true;
        Camera.Position = new Vector3(0, 0.6f * K, 0);
    }
    public string DeathMsg = "";
    /// <summary>Network co-op: dead and watching someone else (no fade to black).</summary>
    public bool Spectating;

    /// <summary>Shoot's miss with particles on (the helicopter): the bullet carries on past the player,
    /// 2.5 units straight away from the shooter; where it hits there's a ricochet and a bullet hole
    /// (multiplied, fullbright) for 20 seconds.</summary>
    void BulletMiss(Vector3 shooter)
    {
        var mid = (GlobalPosition + Camera.GlobalPosition) / 2;
        var dir = (mid - shooter).Normalized();
        var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(mid, mid + dir * 2.5f * Units.BlitzToMeters, 1));
        if (hit.Count == 0) return;
        var at = (Vector3)hit["position"]; var n = (Vector3)hit["normal"];
        var b = (at + n * 0.001f * Units.BlitzToMeters) / Units.BlitzToMeters;
        if (Decals.Spawn(GetParent(), Rand(13, 14), new Vector3(b.X, b.Y, -b.Z), 0, 0, 0, 1, 1, multiply: true) is { } d)
        {
            d.Rot = Basis.LookingAt(n, Mathf.Abs(n.Y) > 0.9f ? Vector3.Forward : Vector3.Up);
            d.ApplyScale();
            d.Lifetime = 70 * 20;
            Sfx.Play3D(d, "SFX\\General\\BulletMiss.ogg", 0.4f, Rnd(0.8f, 1.0f));
        }
    }
    int _killAnim;
    float _headDrop;

    /// <summary>Kill(): death sound, KillTimer starts, the head drops (KillAnim 0 or 1 picks the
    /// fall direction). <paramref name="neckSnap"/> turns the view 80-100 degrees like SCP-173.</summary>
    /// <summary>Rewrites the death screen text (annex conditions, e.g. SCP-013); must be idempotent.</summary>
    public static System.Func<string, string>? DeathFilter;

    /// <summary>God mode (user 2026-12-17, for stress tests): nothing kills you, wounds, blood loss and infection
    /// stay at 0. --god starts with it on; F6 toggles it.</summary>
    public static bool GodMode = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--god") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--stress") >= 0;   // a stress run keeps the player alive throughout (user 2026-12-18)

    public void Kill(string deathMsg, bool neckSnap = false)
    {
        if (KillTimer < 0 || ((GodMode || PlayingDead) && !_unstoppable)) return;
        DeathMsg = DeathFilter?.Invoke(deathMsg) ?? deathMsg;
        // the breath sound frees itself when it finishes: stopping a freed one threw and aborted the death half-way
        // (user 2026-12-12: SCP-037's nova didn't kill them after they'd been running)
        if (_breath != null && IsInstanceValid(_breath)) _breath.Stop();
        _killAnim = Rand(0, 1);
        Sfx.Play2D(this, "SFX\\Character\\D9341\\Damage1.ogg");
        KillTimer = Mathf.Min(-1, KillTimer);
        Playable = false;
        AutoDeath(neckSnap);   // the scripted death (PlayerController.Death); Kill(msg, kind) overrides it
    }

    CollisionShape3D _collider = null!;
    float _yaw, _pitch;
    /// <summary>On your back on the floor, looking at the ceiling (SCP-046); no looking about while it's set.</summary>
    public bool Lying;
    /// <summary>SCP-156: dead as far as anybody can tell. Nothing hunts a body, and nothing done to it kills it again.</summary>
    public bool PlayingDead;
    /// <summary>Alive, and to be seen to be: what a hunter asks before it goes after a player.</summary>
    public bool Huntable => KillTimer >= 0 && !Unhunted;
    /// <summary>SCP-159: behind its sign, where nothing can get in.</summary>
    public bool Sealed;
    /// <summary>SCP-180: nobody can say who this is; the guard or scientist they're taken for; and something else near by that is taken for them.</summary>
    public float Hair189;   // SCP-189: how far it has grown (0: none)
    public bool Strange180, Decoyed, Hat180; public ScpcbD.World.Npcs.HumanRole? Face180;
    public bool Unhunted => PlayingDead || Sealed || InFoam || Lost167 || Lost184;
    /// <summary>In SCP-171's foam (nothing but SCP-106 comes for them), or somewhere inside SCP-167 (nothing does).</summary>
    public bool InFoam, Lost167, Lost184;
    /// <summary>Metres added to the eye height (SCP-092's aging: a child's or an infant's view; negative = lower).</summary>
    public float EyeOffset;
    /// <summary>Metres the eye is lowered by sitting on something (SCP-142's stool: the body stands on the seat, the eye comes down).</summary>
    public float SeatDrop;
    /// <summary>Lies down at once, the eye already at lying height and looking at <see cref="LiePitch"/> (a bed: user
    /// 2026-12-15 "have it start at bed height instead of above the bed"), instead of sinking from standing height.</summary>
    public void LieNow() { Lying = true; _lieT = 1; _pitch = LiePitch; }
    /// <summary>How far (m) the lying eye sits above its usual floor-level height: the head propped on a pillow.</summary>
    public float LieEyeRaise;
    /// <summary>Where the eyes turn when lying: 1.5 = up at the ceiling (on the floor, in a scanner); a bed's rest
    /// looks down the body to the foot of the bed.</summary>
    public float LiePitch = 1.5f;
    float _lieT;
    AudioStreamPlayer? _breath;
    /// <summary>Out of breath, and heard to be.</summary>
    public bool Panting => _breath != null && IsInstanceValid(_breath) && _breath.Playing;
    static readonly System.Random Rng = new();
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
    static int Rand(int a, int b) => Rng.Next(a, b + 1);

    /// <summary>Where it is: remembered till it moves (Core/KeptPos.cs).</summary>
    public new Vector3 GlobalPosition { get => _kept.Has(this, out var v) ? v : _kept.Keep(this, base.GlobalPosition); set { base.GlobalPosition = value; _kept.Forget(); } }
    ScpcbD.Core.KeptPos _kept;
    public override void _Notification(int what) => _kept.Note(this, what);
    public override void _Ready()
    {
        var shape = new CapsuleShape3D { Radius = 0.15f * K, Height = 0.6f * K };
        _collider = new CollisionShape3D { Shape = shape };
        AddChild(_collider);
        CollisionLayer = 4; // players; rooms/props/doors are layer 1, button picks layer 2
        CollisionMask = 1 | DoorNode.DoorLayer | 8 | DoorNode.PlayerOnlyLayer; // NPCs are solid (CB HIT_PLAYER vs HIT_PLAYER)
        Camera = new Camera3D { Position = new Vector3(0, 0.6f * K, 0), Near = 0.02f, Far = 120f, Fov = 74f, Current = IsLocal };
        AddChild(Camera);
        FloorMaxAngle = Mathf.DegToRad(55);
        FloorSnapLength = 0.1f;
        BlinkFreq = Rnd(455, 665);
        BlinkTimer = BlinkFreq;
    }

    /// <summary>Co-op (the host): another player's body was moved by the game - an elevator, the tram, the pocket dimension
    /// (user 2026-12-21). Their own machine has to be told, or it puts them straight back.</summary>
    public static System.Action<PlayerController, float>? Moved;

    public void Teleport(Vector3 feet, float yaw = 0)
    {
        var to = feet + new Vector3(0, 0.3f * K + 0.05f, 0);
        // any deliberate move of a co-op joiner goes to them (it was > 1.5 m only: short moves were lost to their own position)
        bool jump = !IsLocal && Moved != null && IsInsideTree() && GlobalPosition.DistanceTo(to) > 0.05f;
        GlobalPosition = to;
        _yaw = yaw; _pitch = 0; Velocity = Vector3.Zero; DropSpeed = 0;
        ApplyLook(0);
        if (jump) { NudgePos = Vector3.Zero; NudgeYaw = NudgePitch = 0; Cmd.Yaw = _yaw; Cmd.Pitch = _pitch; PushEpoch++; Moved!(this, yaw); if (_hasBase) { _bPos = GlobalPosition; _bYaw = _yaw; _bPitch = _pitch; } }   // (sent whole: not a nudge)
    }

    /// <summary>To the same place elsewhere (a stairwell's other half, a lift's other floor): turned with it, still looking and walking as they were.</summary>
    public void Shift(Vector3 to, float turn)
    {
        bool jump = !IsLocal && Moved != null && IsInsideTree(); GlobalPosition = to; _yaw += turn; Velocity = Velocity.Rotated(Vector3.Up, turn); ApplyLook(0);
        if (jump) { NudgePos = Vector3.Zero; NudgeYaw = NudgePitch = 0; Cmd.Yaw = _yaw; Cmd.Pitch = _pitch; PushEpoch++; Moved!(this, _yaw); }
    }

    /// <summary>Scripted moves (SCP-044's climb into the breech): no collision, position set from outside.</summary>
    public void SetNoclip(bool on) { Noclip = on; _collider.Disabled = on; }

    /// <summary>The eye at its height now (EyeOffset), without waiting for the next frame (the tree may be paused).</summary>
    public void ApplyEyeNow() => Camera.Position = new Vector3(0, 0.6f * K + EyeOffset, 0);

    public float Pitch => _pitch;
    public void SetPitch(float radians) { _pitch = Mathf.Clamp(radians, -1.5f, 1.5f); ApplyLook(0); }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!IsLocal) return;
        if (ScpcbD.Core.Menus.Shared && ScpcbD.Core.Menus.LocalOpen && e is not InputEventKey { Keycode: Key.F6 }) return;   // co-op: a screen is up, the world isn't paused
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F6 })
        {
            GodMode = !GodMode;
            ScpcbD.Core.Messages.Show(GodMode ? "God mode ON (F6)" : "God mode OFF (F6)", 140);
            return;
        }
        if (e is InputEventMouseButton { Pressed: true } && Input.MouseMode != Input.MouseModeEnum.Captured)
            Input.MouseMode = Input.MouseModeEnum.Captured;
        else if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured && !Lying)
        {
            float sens = 0.003f * ScpcbD.Core.GameSettings.MouseSensitivity / (1f + (Bladewood ? 0 : WearingVest)); // the vest makes turning heavier
            _yaw -= mm.Relative.X * sens;
            // CB limits pitch to +-70 degrees
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * sens * (InvertMouse ^ ScpcbD.Core.GameSettings.InvertMouse ? -1 : 1), Mathf.DegToRad(-70), Mathf.DegToRad(70));
        }
        else if (e.IsActionPressed(Sn.Of("noclip")) && OS.IsDebugBuild())   // a dev key: not in the released game
        {
            Noclip = !Noclip;
            _collider.Disabled = Noclip;
        }
        else if (e.IsActionPressed(Sn.Of("crouch")) && Playable && HoldFeet <= 0) Crouch = !Crouch; // KeyHit(KEY_CROUCH)
        else if (e.IsActionPressed(Sn.Of("blink")) && Playable) BlinkTimer = 0;   // KeyHit(KEY_BLINK)
    }

    void ApplyLook(float rollDeg)
    {
        Rotation = new Vector3(0, _yaw, 0);
        float shakeP = CameraShake > 0 ? Mathf.DegToRad(Rnd(-CameraShake, CameraShake)) : 0;
        float shakeY = CameraShake > 0 ? Mathf.DegToRad(Rnd(-CameraShake, CameraShake)) : 0;
        Camera.Rotation = new Vector3(_pitch + shakeP, shakeY, Mathf.DegToRad(-rollDeg));
    }

    /// <summary>The use button (left click) this tick: held, and gone down this tick. The local mouse for the local
    /// player (captured, no screen up), the commands for another; world controls (annex click spots, event buttons,
    /// 914's knob) read the focused player's instead of the mouse, so anyone can work them.</summary>
    public bool UseDown { get; private set; }
    public bool UseHit { get; private set; }
    bool _useWas;
    /// <summary>Test hook: the local use button is down (headless there is no mouse to press).</summary>
    public static bool TestHold, TestWalk;
    void UpdateUse()
    {
        bool down = IsLocal
            ? TestHold || Input.IsMouseButtonPressed(MouseButton.Left) && Input.MouseMode == Input.MouseModeEnum.Captured && !ScpcbD.Core.Menus.Paused(GetTree())
            : Cmd.UseHeld || Cmd.UsePress;
        UseHit = (down && !_useWas) || (!IsLocal && Cmd.UsePress);
        UseDown = down; _useWas = down;
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.PlayerController");
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        UpdateUse();
        NudgeBefore();
        using (Players.FocusOn(this)) PhysicsBody(delta);
        NudgeAfter();
        Cmd.CrouchToggle = Cmd.BlinkPress = Cmd.UsePress = false;
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Player", __t);
    }

    void PhysicsBody(double delta)
{
        const float fps = 1f; // FPSfactor at 70 ticks/s
        Drinks.Tick(this); Sickness.Tick(this);
        ScpEffects.Tick(this);
        GuardTimers();
        // DeafPlayer: SCP-427's locket heals it
        if (Deaf && Scp427Using) { Deaf = false; Messages.Show("Your hearing returns.", 70 * 5); }
        if (IsLocal) ScpcbD.Core.GameSettings.SetDeaf(Deaf);
        // not gated on Playable: SCP-061 takes your body and covering your ears is how you get it back
        EarsCovered = KillTimer >= 0 && (IsLocal
            ? (Input.IsActionPressed(Sn.Of("cover_ears")) && !ScpcbD.Game.CoopComms.Typing) || (_testEars && (_testEarsUntil <= 0 || (long)Engine.GetPhysicsFrames() < _testEarsUntil))
            : Cmd.CoverEars);
        if (IsLocal) ScpcbD.Core.GameSettings.Ears(EarsCovered || EarMuffs, 1f / 70f);
        else
        {
            if (Cmd.HasLook && !Lying) { _yaw = Cmd.Yaw; _pitch = Mathf.Clamp(Cmd.Pitch, Mathf.DegToRad(-70), Mathf.DegToRad(70)); }
            if (Cmd.CrouchToggle && Playable && HoldFeet <= 0) Crouch = !Crouch;
            if (Cmd.BlinkPress && Playable) BlinkTimer = 0;
        }
        if (_testEars && Engine.GetPhysicsFrames() % 70 == 0) GD.Print($"ears: covered {EarsCovered} muffle {ScpcbD.Core.GameSettings.EarMuffle:0.00} speakers {AudioServer.GetBusVolumeDb(0):0} dB, sfx muted {AudioServer.IsBusMute(1)}");
        if (Bloodloss > 0) CameraZoom = Mathf.Max(CameraZoom, (Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 20f)) + 1) * Bloodloss * 0.2f);
        // CameraZoom(Camera, zoom): Blitz zoom divides the view's half-width tangent
        float zoom = Mathf.Min(1 + CameraZoom / 400f, 1.1f);
        Camera.Fov = FovOverride ?? Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(ScpcbD.Core.GameSettings.Fov / 2)) / zoom));   // options: field of view (CB 74)
        CameraZoom = Mathf.Max(CameraZoom - 1, 0);
        bool sprintKey = IsLocal ? ScpcbD.Core.KeyBinds.Held(ActSprint) : Cmd.Sprint;
        var input = !Playable || (IsLocal && ScpcbD.Core.Menus.Paused(GetTree())) ? Vector2.Zero : IsLocal && TestWalk ? new Vector2(0, -1) : IsLocal ? Input.GetVector(Sn.Of("move_left"), Sn.Of("move_right"), Sn.Of("move_forward"), Sn.Of("move_back")) : Cmd.Move.LimitLength(1);
        if (ForceMove > 0) input = new Vector2(0, -1);
        if (HoldFeet > 0) { HoldFeet--; input = Vector2.Zero; sprintKey = false; }
        if (IsZombie) { Crouch = false; sprintKey = false; }
        if (SprintBlocks.Count > 0 && SprintBlocks.Exists(f => f())) sprintKey = false;   // SCP-098's cut tendon
        if (IsLocal && ScpcbD.Game.GameRoot.NetPuppet && ScpcbD.Annex.AnnexEffects.NetNoSprint) sprintKey = false;   // co-op: the host's say
        bool moving = input != Vector2.Zero;

        // ---- stamina
        if (--_threatEval <= 0)
        {
            _threatEval = 10;
            float hurt = Injuries + Bloodloss;
            if (hurt > _hurtSum + 0.001f) _hurtMs = Time.GetTicksMsec();
            _hurtSum = hurt;
            _threat = (_hurtMs != 0 && Time.GetTicksMsec() - _hurtMs < 10000) || Threatened?.Invoke() == true;
        }
        // the super gas mask: twice the bar (MaxStamina) and it refills half as fast again (user 2026-12-19)
        float regen = WearingGasMask == 2 ? 1.5f : 1f;
        Stamina = Mathf.Min(Stamina + 0.15f * fps * regen * (CurrSpeed > 0 ? 1f / 1.25f : 1.25f), Mathf.Max(Stamina, MaxStamina));
        if (Stamina > MaxStamina) Stamina = Mathf.Max(MaxStamina, Stamina - 1.5f * fps);   // something's after you: the extra drains away in a second
        if (StaminaEffectTimer > 0) StaminaEffectTimer -= fps / 70f; else StaminaEffect = 1f;
        Stamina = Mathf.Min(Stamina, CapNow());
        if (WearingHazmat == 2 && Stamina < MaxStamina) Stamina = Mathf.Min(MaxStamina, Stamina + (MaxStamina - Stamina) * 0.01f * fps);
        if (WearingHazmat == 1) Stamina = Mathf.Min(60, Stamina);
        if (sprintKey) UpdateBreath();

        // ---- crouch
        float crouchTarget = Crouch ? 1f : 0f;
        CrouchState = Mathf.Abs(CrouchState - crouchTarget) < 0.001f ? crouchTarget : Units.CurveValue(crouchTarget, CrouchState, 10f);

        float sprint = 1f, speed = 0.018f * SpeedMult;
        if (SuperMan)
        {
            speed *= 3;
            SuperManTimer += fps;
            CameraShake = Mathf.Sin(Mathf.DegToRad(SuperManTimer / 5f)) * (SuperManTimer / 1500f);
            if (SuperManTimer > 70 * 50 && KillTimer >= 0)
                Kill("A Class D jumpsuit found in [DATA REDACTED]. Upon further examination, the jumpsuit was found to be filled with 12.5 kilograms of blue ash-like substance. "
                    + "Chemical analysis of the substance remains non-conclusive. Most likely related to SCP-914.");
        }
        if (!Noclip && moving)
        {
            if (!Crouch && sprintKey && Stamina > 0f)
            {
                sprint = 2.5f;
                Stamina -= fps * 0.4f * StaminaEffect * StaminaUse;
                if (Stamina <= 0) Stamina = -20f;
            }
            float prev = Shake % 360;
            Shake = (Shake + fps * Mathf.Min(sprint, 1.5f) * 7) % 720;
            if (prev < 180 && Shake % 360 >= 180) Footstep(sprint);
        }
        else if (Noclip)
        {
            if (sprintKey) sprint = 2.5f;
            else if (IsLocal ? Input.IsActionPressed(ActCrouch) : Cmd.CrouchHeld) sprint = 0.5f;
        }

        float temp2 = speed * sprint / (1f + CrouchState);

        if (Sinking)
        {
            // a sinkhole moves the collider itself (PositionEntity in CB, no collision against the floor)
            Velocity = Vector3.Zero; DropSpeed = 0;
        }
        else if (Noclip)
        {
            Shake = 0; CurrSpeed = 0; CrouchState = 0; Crouch = false;
            var dir = Camera.GlobalBasis * new Vector3(input.X, 0, input.Y);
            if (moving) GlobalPosition += dir.Normalized() * temp2 * 3f * 70f * K * (float)delta;
            Velocity = Vector3.Zero;
        }
        else
        {
            if (!IgnoreInjurySlow) temp2 /= Mathf.Max((Injuries + 3f) / 3f, 1f);
            if (Injuries > 0.5f && !IgnoreInjurySlow) temp2 *= Mathf.Min(Mathf.Sin(Mathf.DegToRad(Shake / 2)) + 1.2f, 1f);
            CurrSpeed = moving ? Units.CurveValue(temp2, CurrSpeed, 20f) : Mathf.Max(Units.CurveValue(0f, CurrSpeed - 0.1f, 1f), 0f);

            var wish = moving ? (GlobalBasis * new Vector3(input.X, 0, input.Y)).Normalized() : Vector3.Zero;
            WishDir = wish;
            var v = wish * CurrSpeed * (ForceMove > 0 ? ForceMove : 1f) * 70f * K;
            v.Y = DropSpeed * 70f * K;
            Velocity = v;
            // stairs: step up like CB's ellipsoid collider instead of stopping at each step
            if (ScpcbD.World.Npcs.NpcMotion.Slide(this)) DropSpeed = 0;
            if (IsOnFloor())
            {
                if (DropSpeed < -0.07f) { Footstep(1f); PlayerSoundVolume = Mathf.Max(3f, PlayerSoundVolume); }
                DropSpeed = 0;
            }
            else DropSpeed = Mathf.Clamp(DropSpeed - 0.006f * fps, -2f, 0f);
        }

        if (KillTimer < 0) { UpdateDeath(fps); return; }
        if (FallTimer < 0)
        {
            FallTimer -= fps;
            float dark = DarkA;
            HeadDrop();
            DarkA = Mathf.Max(dark, Mathf.Min(Mathf.Abs(FallTimer / 400f), 1f));
            return;
        }

        UpdateBleeding();

        // ---- blinking (KeyDown keeps the eyes shut)
        if (Playable && (IsLocal ? Input.IsActionPressed(ActBlink) && !ScpcbD.Game.CoopComms.Typing : Cmd.BlinkHeld) && BlinkTimer < -10) BlinkTimer = -10;
        UpdateBlink(fps);
        Sanity = Mathf.Max(-850, Sanity);
        if (Sanity < 0)
        {
            if (RestoreSanity) Sanity = Mathf.Min(Sanity + fps, 0);
            if (Sanity < -200) DarkA = Mathf.Max(DarkA, Mathf.Min((-Sanity - 200) / 700f, 0.6f));
        }
        RestoreSanity = true;

        PlayerSoundVolume = Units.CurveValue(0f, PlayerSoundVolume, 5f);
        CameraShake = Mathf.Max(CameraShake - fps / 10f, 0);

        // ---- camera: MouseLook's bob (up) and injury roll
        float up = Mathf.Sin(Mathf.DegToRad(Shake)) / (20f + CrouchState * 20f) * 0.6f;
        float roll = Mathf.Clamp(Mathf.Sin(Mathf.DegToRad(Shake / 2)) * 2.5f * Mathf.Min(Injuries + 0.25f, 3f), -8f, 8f);
        Camera.Position = new Vector3(0, (up + 0.6f - CrouchState * 0.3f) * K + EyeOffset - SeatDrop - Kneel * (0.17f + 0.05f * Heave) * K, 0);
        if (Lying || _lieT > 0)
        {
            // lying on the back (SCP-046): the eye sinks to the floor and turns to the ceiling; getting up reverses it
            _lieT = Mathf.Clamp(_lieT + (Lying ? 0.006f : -0.012f), 0, 1);
            float e = Mathf.SmoothStep(0, 1, _lieT);
            Camera.Position = Camera.Position.Lerp(new Vector3(0, -0.22f * K + LieEyeRaise, 0), e);
            if (Lying) _pitch = Mathf.LerpAngle(_pitch, LiePitch, 0.02f);
            roll *= 1 - e;
        }
        ApplyLook(roll);
    }

    /// <summary>The KillTimer block of the main loop plus MouseLook's head drop.</summary>
    void UpdateDeath(float fps)
    {
        KillTimer -= fps * 0.8f;
        if (_dk != DeathKind.Default) { DeathUpdate(fps); return; }
        DarkA = Spectating ? 0 : Mathf.Max(0, Mathf.Min(Mathf.Abs(KillTimer / 400f), 1f));
        HeadDrop();
    }

    void HeadDrop()
    {
        // Head falls to the floor, pitching 90 degrees (KillAnim picks forward/back).
        float floorY = 0.05f * K;
        var cp = Camera.Position;
        if (cp.Y > -0.25f * K + floorY)
        {
            _headDrop -= 0.002f;
            cp.Y = Mathf.Max(cp.Y + _headDrop * K * 4f, -0.25f * K + floorY);
            Camera.Position = cp;
        }
        float target = Mathf.DegToRad(_killAnim == 0 ? -90f + 40f : 90f - 40f);
        _pitch = Mathf.LerpAngle(_pitch, target, 1f / 20f);
        ApplyLook(0);
    }

    void UpdateBlink(float fps)
    {
        float dark = 0f;
        if (HoldEyesUntil > Time.GetTicksMsec()) BlinkTimer = HoldEyes;
        if (BlinkTimer < 0)
        {
            if (BlinkTimer > -5) dark = Mathf.Max(dark, Mathf.Sin(Mathf.DegToRad(Mathf.Abs(BlinkTimer * 18f))));
            else if (BlinkTimer > -15) dark = 1f;
            else dark = Mathf.Max(dark, Mathf.Abs(Mathf.Sin(Mathf.DegToRad(BlinkTimer * 18f))));
            if (BlinkTimer <= -20)
            {
                BlinkFreq = ScpcbD.Core.Difficulty.Other switch { ScpcbD.Core.Difficulty.Easy => Rnd(490, 700), ScpcbD.Core.Difficulty.Hard => Rnd(420, 630), _ => Rnd(455, 665) };
                BlinkTimer = BlinkFreq;
            }
            BlinkTimer -= fps;
        }
        else
        {
            BlinkTimer -= fps * 0.6f * BlinkEffect;
            if (EyeIrritation > 0) BlinkTimer -= Mathf.Min(EyeIrritation / 100f + 1f, 4f) * fps;
        }
        EyeIrritation = Mathf.Max(0, EyeIrritation - fps);
        if (BlinkEffectTimer > 0) BlinkEffectTimer -= fps / 70f; else BlinkEffect = 1f;
        LightBlink = Mathf.Max(LightBlink - fps / 35f, 0);
        if (LightBlink > 0) dark = Mathf.Min(Mathf.Max(dark, LightBlink * Rnd(0.3f, 0.8f)), 1f);
        DarkA = dark;
    }

    /// <summary>True while the eyes are shut (what SCP-173 and friends check).</summary>
    public bool EyesClosed => BlinkTimer < -3 && BlinkTimer > -20;

    /// <summary>CurrStepSFX: 0 the floor's own steps, 1 the pocket dimension, 2 the forest.</summary>
    public int CurrStepSFX;
    /// <summary>DeafPlayer (SCP-066's Ninth): sound effects silenced until SCP-500 or SCP-427 cures it.</summary>
    public bool Deaf;
    /// <summary>Hands over the ears (hold the "Cover ears" bind, default H; user 2026-12-18): every sound shut out and no
    /// SCP that works through hearing reaches you - 061's program, 092's record, 094's hum, 066's Ninth, 058's tape,
    /// 1048-A's shriek. No hands free meanwhile: nothing held, nothing picked up or used.</summary>
    public bool EarsCovered;
    /// <summary>Deaf or covering: what hearing-driven effects check.</summary>
    public bool CantHear => Deaf || EarsCovered || EarMuffs;
    /// <summary>Ear defenders on (SCP-185's): no hearing, and both hands free.</summary>
    public bool EarMuffs;
    static readonly bool _testEars = System.Array.Exists(ScpcbD.Core.CmdArgs.All, a => a == "--holdears" || a.StartsWith("--holdears="));   // test: ears held covered
    /// <summary>--holdears=N: covered until physics frame N, then let go (0: held throughout).</summary>
    static readonly long _testEarsUntil = System.Array.Find(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--holdears=")) is { } he ? long.Parse(he[11..]) : 0;

    void Footstep(float sprint)
    {
        if (Time.GetTicksMsec() < NoStepsUntil) return;
        if (CurrStepSFX == 1 || CurrStepSFX == 2)
        {
            Sfx.Play2D(this, CurrStepSFX == 1 ? $@"SFX\Step\StepPD{Rand(1, 3)}.ogg" : $@"SFX\Step\StepForest{Rand(1, 3)}.ogg", 1f - (Crouch ? 0.4f : 0f));
            return;
        }
        // GetStepSound picks metal/normal from the floor texture (materials.ini); normal for now.
        string path = sprint == 1f ? $"SFX\\Step\\Step{Rand(0, 7) + 1}.ogg" : $"SFX\\Step\\Run{Rand(0, 7) + 1}.ogg";
        PlayerSoundVolume = Mathf.Max(sprint == 1f ? 4f : 2.5f - (Crouch ? 0.6f : 0f), PlayerSoundVolume);
        Sfx.Play2D(this, path, 1f - (Crouch ? 0.6f : 0f));
    }

    void UpdateBreath()
    {
        bool idle = _breath == null || !IsInstanceValid(_breath) || !_breath.Playing;
        if (Stamina < 5)
        {
            if (idle) _breath = Sfx.Play2D(this, "SFX\\Character\\D9341\\breath0.ogg");
        }
        else if (Stamina < 50 && idle)
        {
            _breath = Sfx.Play2D(this, $"SFX\\Character\\D9341\\breath{Rand(1, 3)}.ogg", Mathf.Min((70f - Stamina) / 70f, 1f));
        }
    }
}
