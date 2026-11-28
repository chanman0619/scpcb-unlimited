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
    const float K = Units.BlitzToMeters;

    public Camera3D Camera { get; private set; } = null!;
    public bool Noclip;

    // CB player state
    public float Stamina = 100f, StaminaEffect = 1f;
    /// <summary>CB Sanity: recovers toward 0; below -200 the screen darkens (up to 0.6).</summary>
    public float Sanity;
    public bool RestoreSanity = true;
    public float BlinkTimer, BlinkFreq, BlinkEffect = 1f, EyeIrritation;
    public bool Crouch;
    public float CrouchState, CurrSpeed, Shake, DropSpeed, Injuries, Bloodloss;
    public float CameraShake;
    /// <summary>CB LightBlink: the lights flicker (darkness up to LightBlink*Rnd(0.3,0.8)).</summary>
    public float LightBlink;
    /// <summary>Darkness of the screen overlay this tick (CB darkA): blinking etc.</summary>
    public float DarkA { get; private set; }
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
    /// <summary>Body yaw in Blitz degrees (EntityYaw(Collider)).</summary>
    public float YawDeg { get => Mathf.RadToDeg(_yaw); set => _yaw = Mathf.DegToRad(value); }
    public float PitchDeg { get => -Mathf.RadToDeg(_pitch); set => _pitch = Mathf.Clamp(Mathf.DegToRad(-value), -1.5f, 1.5f); }
    /// <summary>Equipment (CB Wearing* globals): 0 = off, otherwise the item variant.</summary>
    public int WearingGasMask, WearingVest, WearingHazmat, WearingNightVision;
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
    /// <summary>Set by SCP-106's sinkhole while it pulls you through the floor.</summary>
    public bool Sinking;
    public float BlinkEffectTimer, StaminaEffectTimer;
    /// <summary>Stamina cap from carried items (finevest in the inventory: 60).</summary>
    public System.Func<float>? StaminaCap;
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
        if (Injuries > 1f)
        {
            float before = Bloodloss;
            Drinks.BlurTimer = Mathf.Max(Mathf.Max(Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 100f)) * Bloodloss * 30f, Bloodloss * 2 * (2 - CrouchState)), Drinks.BlurTimer);
            if (!ScpEffects.Protected427(this)) Bloodloss = Mathf.Min(Bloodloss + Mathf.Min(Injuries, 3.5f) / 300f, 100);
            if (before <= 60 && Bloodloss > 60) Messages.Show("You are feeling faint from the amount of blood you have lost.", 70 * 4);
        }
        if (Bloodloss > 0)
        {
            if (Rnd(0, 200) < Mathf.Min(Injuries, 4f)) Sfx.Play2D(this, $"SFX\\Character\\D9341\\BloodDrip{Rand(0, 2)}.ogg", Rnd(0, 0.8f));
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

    /// <summary>Shoot's miss with particles on (the helicopter): the bullet carries on past the player,
    /// 2.5 units straight away from the shooter; where it hits there's a ricochet and a bullet hole
    /// (multiplied, fullbright) for 20 seconds.</summary>
    void BulletMiss(Vector3 shooter)
    {
        var mid = (GlobalPosition + Camera.GlobalPosition) / 2;
        var dir = (mid - shooter).Normalized();
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(mid, mid + dir * 2.5f * Units.BlitzToMeters, 1));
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
    public void Kill(string deathMsg, bool neckSnap = false)
    {
        if (KillTimer < 0) return;
        DeathMsg = deathMsg;
        _breath?.Stop();
        _killAnim = Rand(0, 1);
        Sfx.Play2D(this, "SFX\\Character\\D9341\\Damage1.ogg");
        KillTimer = Mathf.Min(-1, KillTimer);
        Playable = false;
        if (neckSnap) _yaw += Mathf.DegToRad(Rand(0, 1) == 1 ? Rand(80, 100) : -Rand(80, 100));
    }

    CollisionShape3D _collider = null!;
    float _yaw, _pitch;
    AudioStreamPlayer? _breath;
    static readonly System.Random Rng = new();
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
    static int Rand(int a, int b) => Rng.Next(a, b + 1);

    public override void _Ready()
    {
        var shape = new CapsuleShape3D { Radius = 0.15f * K, Height = 0.6f * K };
        _collider = new CollisionShape3D { Shape = shape };
        AddChild(_collider);
        CollisionLayer = 4; // players; rooms/props/doors are layer 1, button picks layer 2
        CollisionMask = 1 | DoorNode.DoorLayer | 8; // NPCs are solid (CB HIT_PLAYER vs HIT_PLAYER)
        Camera = new Camera3D { Position = new Vector3(0, 0.6f * K, 0), Near = 0.02f, Far = 120f, Fov = 74f, Current = true };
        AddChild(Camera);
        FloorMaxAngle = Mathf.DegToRad(55);
        FloorSnapLength = 0.1f;
        BlinkFreq = Rnd(455, 665);
        BlinkTimer = BlinkFreq;
    }

    public void Teleport(Vector3 feet, float yaw = 0)
    {
        GlobalPosition = feet + new Vector3(0, 0.3f * K + 0.05f, 0);
        _yaw = yaw; _pitch = 0; Velocity = Vector3.Zero; DropSpeed = 0;
        ApplyLook(0);
    }

    public void SetPitch(float radians) { _pitch = Mathf.Clamp(radians, -1.5f, 1.5f); ApplyLook(0); }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } && Input.MouseMode != Input.MouseModeEnum.Captured)
            Input.MouseMode = Input.MouseModeEnum.Captured;
        else if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            float sens = 0.003f * ScpcbD.Core.GameSettings.MouseSensitivity / (1f + WearingVest); // the vest makes turning heavier
            _yaw -= mm.Relative.X * sens;
            // CB limits pitch to +-70 degrees
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * sens * (InvertMouse ^ ScpcbD.Core.GameSettings.InvertMouse ? -1 : 1), Mathf.DegToRad(-70), Mathf.DegToRad(70));
        }
        else if (e.IsActionPressed("noclip"))
        {
            Noclip = !Noclip;
            _collider.Disabled = Noclip;
        }
        else if (e.IsActionPressed("crouch") && Playable) Crouch = !Crouch; // KeyHit(KEY_CROUCH)
        else if (e.IsActionPressed("blink") && Playable) BlinkTimer = 0;   // KeyHit(KEY_BLINK)
    }

    void ApplyLook(float rollDeg)
    {
        Rotation = new Vector3(0, _yaw, 0);
        float shakeP = CameraShake > 0 ? Mathf.DegToRad(Rnd(-CameraShake, CameraShake)) : 0;
        float shakeY = CameraShake > 0 ? Mathf.DegToRad(Rnd(-CameraShake, CameraShake)) : 0;
        Camera.Rotation = new Vector3(_pitch + shakeP, shakeY, Mathf.DegToRad(-rollDeg));
    }

    public override void _PhysicsProcess(double delta)
    {
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Player", __t);
    }

    void PhysicsBody(double delta)
{
        const float fps = 1f; // FPSfactor at 70 ticks/s
        Drinks.Tick(this);
        ScpEffects.Tick(this);
        // DeafPlayer: SCP-427's locket heals it
        if (Deaf && Scp427Using) { Deaf = false; Messages.Show("Your hearing returns.", 70 * 5); }
        ScpcbD.Core.GameSettings.SetDeaf(Deaf);
        if (Bloodloss > 0) CameraZoom = Mathf.Max(CameraZoom, (Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 20f)) + 1) * Bloodloss * 0.2f);
        // CameraZoom(Camera, zoom): Blitz zoom divides the view's half-width tangent
        float zoom = Mathf.Min(1 + CameraZoom / 400f, 1.1f);
        Camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(74f / 2)) / zoom));
        CameraZoom = Mathf.Max(CameraZoom - 1, 0);
        bool sprintKey = Input.IsActionPressed("sprint");
        var input = Playable ? Input.GetVector("move_left", "move_right", "move_forward", "move_back") : Vector2.Zero;
        if (ForceMove > 0) input = new Vector2(0, -1);
        if (IsZombie) { Crouch = false; sprintKey = false; }
        bool moving = input != Vector2.Zero;

        // ---- stamina
        Stamina = Mathf.Min(Stamina + 0.15f * fps * (CurrSpeed > 0 ? 1f / 1.25f : 1.25f), 100f);
        if (StaminaEffectTimer > 0) StaminaEffectTimer -= fps / 70f; else StaminaEffect = 1f;
        if (StaminaCap != null) Stamina = Mathf.Min(Stamina, StaminaCap());
        if (WearingGasMask == 2 || WearingHazmat == 2) Stamina = Mathf.Min(100, Stamina + (100f - Stamina) * 0.01f * fps);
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
                Stamina -= fps * 0.4f * StaminaEffect;
                if (Stamina <= 0) Stamina = -20f;
            }
            float prev = Shake % 360;
            Shake = (Shake + fps * Mathf.Min(sprint, 1.5f) * 7) % 720;
            if (prev < 180 && Shake % 360 >= 180) Footstep(sprint);
        }
        else if (Noclip)
        {
            if (sprintKey) sprint = 2.5f;
            else if (Input.IsActionPressed("crouch")) sprint = 0.5f;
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
            temp2 /= Mathf.Max((Injuries + 3f) / 3f, 1f);
            if (Injuries > 0.5f) temp2 *= Mathf.Min(Mathf.Sin(Mathf.DegToRad(Shake / 2)) + 1.2f, 1f);
            CurrSpeed = moving ? Units.CurveValue(temp2, CurrSpeed, 20f) : Mathf.Max(Units.CurveValue(0f, CurrSpeed - 0.1f, 1f), 0f);

            var wish = moving ? (GlobalBasis * new Vector3(input.X, 0, input.Y)).Normalized() : Vector3.Zero;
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
        if (Playable && Input.IsActionPressed("blink") && BlinkTimer < -10) BlinkTimer = -10;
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
        Camera.Position = new Vector3(0, (up + 0.6f - CrouchState * 0.3f) * K, 0);
        ApplyLook(roll);
    }

    /// <summary>The KillTimer block of the main loop plus MouseLook's head drop.</summary>
    void UpdateDeath(float fps)
    {
        KillTimer -= fps * 0.8f;
        DarkA = Mathf.Max(0, Mathf.Min(Mathf.Abs(KillTimer / 400f), 1f));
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

    void Footstep(float sprint)
    {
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
