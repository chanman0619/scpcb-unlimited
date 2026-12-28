using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>How the player dies on screen (user 2026-12-12: "give every hostile scp a custom player death
/// animation"). Default is CB's head drop; the rest are scripted first-person sequences.</summary>
public enum DeathKind
{
    Default,
    Snap,     // SCP-173: the neck snapped, an instant cut to black
    Sink,     // SCP-106: dragged down through the floor into the corrosion
    Rage,     // SCP-096: seized, lifted, shaken and thrown down, the view washed red
    Touch,    // SCP-049: it turns you to face it; the heart slows and the world greys out
    Zombie,   // SCP-049-2 / SCP-008 / SCP-1499-1: dragged down, clawed at, staring up at it
    Pounce,   // SCP-939 / SCP-023: bowled over backwards, pinned
    Lift,     // SCP-860-2: snatched up off your feet and dropped
    Slash,    // SCP-966 / SCP-1048-A: slashed from every side in the dark, then down
    Whip,     // the tentacles (SCP-035's room, room2offices): knocked sideways off your feet
    Freeze,   // SCP-009: frozen solid where you stand, the view frosting over
    Burn,     // SCP-037 heat, SCP-022's incinerator, SCP-019's fire: white-orange glare, collapse
    Engulf,   // SCP-017 / SCP-003: darkness closes in from every side
    Swarm,    // SCP-019-2 / SCP-027 / SCP-039: many small bites, pulled down under them
    Fuse,     // SCP-031: drawn up into the growth, flesh-pink
    Crush,    // SCP-018 / SCP-004 / SCP-914: one hard blow, a white flash, gone
    Bleed,    // bleeding out (SCP-012, SCP-034, wounds): a slow kneel, the edges reddening
    Choke,    // SCP-015 / SCP-016 / SCP-020 / SCP-025 / gas: struggling for air, the view narrowing
    Vanish,   // SCP-002 / SCP-022 / SCP-026 / SCP-028: the world simply goes away
    Implode,  // SCP-090 solved: the universe collapses inward, a white flash, then nothing (god mode or not)
}

public partial class PlayerController
{
    DeathKind _dk;
    bool _unstoppable;

    /// <summary>The end of everything (SCP-090 solved): kills even in god mode, as the universe collapsing.</summary>
    public void Implode(string deathMsg)
    {
        _unstoppable = true;
        Kill(deathMsg, DeathKind.Implode);
        _unstoppable = false;
    }
    Vector3? _dFrom;
    float _dt, _dSide = 1, _dBaseY;
    /// <summary>A colour over the whole view while dying (the HUD draws it under the black fade).</summary>
    public Color DeathTint;

    DeathKind _hurtKind;
    Vector3 _hurtFrom;
    ulong _deathHurtMs;   // physics frame of the last hostile hit

    /// <summary>Call when a hostile hurts the player: if that hit is the one that kills, the death plays as theirs.</summary>
    public PlayerController HurtBy(DeathKind kind, Vector3 from) { _hurtKind = kind; _hurtFrom = from; _deathHurtMs = Engine.GetPhysicsFrames(); return this; }

    /// <summary>A hostile hit landed this tick or the last.</summary>
    public bool KillingBlow => _deathHurtMs > 0 && Engine.GetPhysicsFrames() - _deathHurtMs <= 1;

    /// <summary>Back from death (SCP-069's Second Chance): alive, unhurt, standing, the death view undone.</summary>
    public void Revive()
    {
        KillTimer = 0; FallTimer = 0; Playable = true; PlayingDead = false; DarkA = 0; DeathTint = new Color(0, 0, 0, 0);
        _dk = DeathKind.Default; _dt = 0; _headDrop = 0; _deathHurtMs = 0;
        Camera.Position = new Vector3(0, 0.6f * K, 0); _pitch = 0; Lying = false; LiePitch = 1.5f; LieEyeRaise = 0; Crouch = false;
        Injuries = 0; Bloodloss = 0; CameraShake = 0; DeathMsg = ""; FovOverride = null;
        ApplyLook(0);
    }

    /// <summary>Kill(msg, kind, from) with the message last, so a call site can be tagged by prefix.</summary>
    public void KillAs(DeathKind kind, Vector3? from, string deathMsg) => Kill(deathMsg, kind, from);

    /// <summary>Kill with a scripted death; 'from' is the killer (the view turns to it where the death calls for that).</summary>
    public void Kill(string deathMsg, DeathKind kind, Vector3? from = null)
    {
        if (KillTimer < 0 || ((GodMode || PlayingDead) && !_unstoppable)) return;
        Kill(deathMsg);
        StartDeath(kind, from);
    }

    /// <summary>Picks the death for a plain Kill(): the SCP that just hurt you, a bleed-out, or CB's head drop.</summary>
    void AutoDeath(bool neckSnap)
    {
        if (neckSnap) StartDeath(DeathKind.Snap, null);
        // only the killing blow itself (user 2026-12-12: the animations play only when the SCP takes you to 0):
        // a hit this tick or the last, not a bleed-out afterwards
        else if (KillingBlow) StartDeath(_hurtKind, _hurtFrom);
        else if (Bloodloss >= 100) StartDeath(DeathKind.Bleed, null);
        else StartDeath(DeathKind.Default, null);
    }

    void StartDeath(DeathKind kind, Vector3? from)
    {
        _dk = kind; _dFrom = from; _dt = 0;
        _dSide = Rand(0, 1) == 0 ? -1 : 1;
        _dBaseY = Camera.Position.Y;
        DeathTint = new Color(0, 0, 0, 0);
        switch (kind)
        {
            case DeathKind.Snap: _yaw += Mathf.DegToRad(_dSide * Rand(80, 100)); break;   // (SCP-173 plays its own snap)
            case DeathKind.Sink: Sfx.Play2D(this, $"SFX\\SCP\\106\\Corrosion{Rand(1, 3)}.ogg"); break;
            case DeathKind.Rage: Sfx.Play2D(this, "SFX\\General\\Slash1.ogg"); break;
            case DeathKind.Touch: Sfx.Play2D(this, "SFX\\Character\\D9341\\Heartbeat.ogg"); break;
            case DeathKind.Pounce: Sfx.Play2D(this, $"SFX\\SCP\\939\\0Attack{Rand(1, 3)}.ogg"); break;
            case DeathKind.Crush: Sfx.Play2D(this, "SFX\\General\\BodyFall.ogg"); break;
            case DeathKind.Bleed: Sfx.Play2D(this, $"SFX\\Character\\D9341\\BloodDrip{Rand(0, 3)}.ogg"); break;
            case DeathKind.Choke: Sfx.Play2D(this, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg"); break;
        }
    }

    // ---------------------------------------------------------------- the sequences

    float DFloor => -0.2f * K;

    void DCamY(float target, float perTick, float fps)
    {
        var cp = Camera.Position;
        cp.Y = Mathf.MoveToward(cp.Y, target, perTick * K * fps);
        Camera.Position = cp;
    }

    void DPitch(float deg, float k, float fps) => _pitch = Mathf.LerpAngle(_pitch, Mathf.DegToRad(deg), Mathf.Min(1, k * fps));

    /// <summary>Turns the view toward the killer.</summary>
    void DFace(float k, float fps, float lookUp = 0)
    {
        if (_dFrom is not { } f) return;
        var d = f - Camera.GlobalPosition;
        float yawT = Mathf.Atan2(-d.X, -d.Z);
        _yaw = Mathf.LerpAngle(_yaw, yawT, Mathf.Min(1, k * fps));
        float h = new Vector2(d.X, d.Z).Length();
        float pitchT = Mathf.Atan2(d.Y + 0.6f, Mathf.Max(0.3f, h)) + Mathf.DegToRad(lookUp);
        _pitch = Mathf.LerpAngle(_pitch, pitchT, Mathf.Min(1, k * fps));
    }

    static float Pulse(float t, float period, float width) => (t % period) < width ? 1 - (t % period) / width : 0;

    void DeathUpdate(float fps)
    {
        _dt += fps;
        float t = _dt, roll = 0;
        float Fade(float start, float len) => Mathf.Clamp((t - start) / len, 0, 1);
        switch (_dk)
        {
            case DeathKind.Snap:
                // a violent twist (the yaw jumped in Kill), the head lolls, black almost at once
                roll = Mathf.Min(1, t / 6) * 35 * _dSide;
                DPitch(-25, 0.2f, fps);
                DCamY(DFloor, 0.02f, fps);
                CameraShake = t < 10 ? 4 : 0;
                DarkA = t < 6 ? 0.6f : 1f;
                break;

            case DeathKind.Sink:
                // held, then pulled straight down through the floor; brown-black corrosion rising over the view
                DFace(0.05f, fps, -10);
                if (t > 25) DCamY(DFloor - 0.9f * K, 0.0035f, fps);
                if (t > 25) DPitch(35, 0.02f, fps);
                CameraShake = 1.5f;
                DeathTint = new Color(0.12f, 0.09f, 0.03f, Fade(0, 140) * 0.85f);
                DarkA = Fade(150, 120);
                break;

            case DeathKind.Rage:
                // seized and hauled up toward its face, shaken, then flung to the floor; red flashes
                if (t < 70)
                {
                    DFace(0.25f, fps, 10);
                    DCamY(_dBaseY + 0.35f * K, 0.01f, fps);
                    CameraShake = 7;
                    roll = Mathf.Sin(t * 0.7f) * 20;
                }
                else
                {
                    DCamY(DFloor, 0.06f, fps);
                    DPitch(70, 0.15f, fps);
                    roll = 30 * _dSide;
                    CameraShake = t < 85 ? 10 : 0;
                }
                DeathTint = new Color(0.6f, 0, 0, Mathf.Max(Pulse(t, 14, 7) * 0.5f, t > 70 ? 0.45f : 0));
                DarkA = Fade(100, 60);
                break;

            case DeathKind.Touch:
                // it holds your gaze; you slump slowly as the colour drains and the heart stops
                DFace(0.04f, fps, 5);
                if (t > 90) { DCamY(DFloor, 0.004f, fps); DPitch(-60, 0.01f, fps); roll = Fade(90, 120) * 25 * _dSide; }
                DeathTint = new Color(0.35f, 0.35f, 0.35f, Fade(0, 180) * 0.7f);
                DarkA = Fade(170, 150);
                break;

            case DeathKind.Zombie:
                // dragged down; on your back, it fills the view, clawing
                DCamY(DFloor, 0.03f, fps);
                if (_dFrom != null) DFace(0.08f, fps, 20); else DPitch(60, 0.05f, fps);
                CameraShake = 3 + Pulse(t, 18, 6) * 6;
                roll = 25 * _dSide;
                DeathTint = new Color(0.5f, 0, 0, Pulse(t, 18, 8) * 0.55f + Fade(0, 200) * 0.3f);
                DarkA = Fade(160, 120);
                break;

            case DeathKind.Pounce:
                // knocked flat on your back, pinned, the view jarred and reddening
                DCamY(DFloor, 0.07f, fps);
                DPitch(75, 0.12f, fps);
                roll = Mathf.Min(1, t / 12) * 20 * _dSide;
                CameraShake = t < 15 ? 9 : 2 + Pulse(t, 22, 6) * 5;
                DeathTint = new Color(0.55f, 0, 0, Mathf.Min(0.6f, Fade(0, 60) * 0.35f + Pulse(t, 22, 8) * 0.3f));
                DarkA = Fade(140, 100);
                break;

            case DeathKind.Lift:
                // snatched up into the dark, then the drop
                if (t < 60) { DCamY(_dBaseY + 1.0f * K, 0.025f, fps); DPitch(-40, 0.08f, fps); CameraShake = 5; roll = Mathf.Sin(t * 0.4f) * 15; }
                else { DCamY(DFloor, 0.12f, fps); DPitch(50, 0.2f, fps); roll = 40 * _dSide; CameraShake = t < 70 ? 12 : 0; }
                DarkA = t < 60 ? Fade(0, 60) * 0.5f : Fade(70, 50);
                break;

            case DeathKind.Slash:
                // claws from every side: the head knocked left and right, red with each one, then down
                if (t < 80)
                {
                    if (Pulse(t, 13, 1.2f) > 0) _dSide = -_dSide;
                    _yaw += Mathf.DegToRad(_dSide * 2.2f * fps);
                    roll = _dSide * 18;
                    CameraShake = 5;
                }
                else { DCamY(DFloor, 0.05f, fps); DPitch(-55, 0.08f, fps); roll = 50 * _dSide; CameraShake = 0; }
                DeathTint = new Color(0.6f, 0, 0, Pulse(t, 13, 6) * 0.6f + Fade(0, 120) * 0.25f);
                DarkA = Fade(110, 80);
                break;

            case DeathKind.Whip:
                // a blow from the side: the world turns on its side as you hit the floor
                roll = Mathf.Min(1, t / 10) * 85 * _dSide;
                DCamY(DFloor, 0.07f, fps);
                _yaw += Mathf.DegToRad(t < 10 ? _dSide * 4 * fps : 0);
                CameraShake = t < 12 ? 10 : 0;
                DeathTint = new Color(1, 1, 1, t < 4 ? 0.7f : 0);
                DarkA = Fade(90, 90);
                break;

            case DeathKind.Freeze:
                // locked in place: no fall, a tremble that stops, frost creeping in, white-blue then dark
                CameraShake = t < 90 ? (90 - t) / 45f : 0;
                DPitch(-8, 0.01f, fps);
                DeathTint = new Color(0.75f, 0.88f, 1f, Fade(0, 160) * 0.75f);
                DarkA = Fade(200, 160);
                break;

            case DeathKind.Burn:
                // a white-orange glare that flickers, the knees go
                CameraShake = 3;
                if (t > 40) { DCamY(DFloor, 0.02f, fps); DPitch(-50, 0.03f, fps); roll = Fade(40, 60) * 30 * _dSide; }
                DeathTint = new Color(1f, 0.55f, 0.15f, Mathf.Min(0.9f, Fade(0, 40) * 0.7f + (float)GD.RandRange(0, 0.15)));
                DarkA = Fade(110, 90);
                break;

            case DeathKind.Engulf:
                // the dark closes in; no struggle, no fall
                DPitch(0, 0.02f, fps);
                CameraShake = 0.5f;
                DarkA = Mathf.Min(1, Fade(0, 70) * 1.2f);
                break;

            case DeathKind.Swarm:
                // a hundred small bites: twitching, pulled down under them
                CameraShake = 4 + Pulse(t, 6, 3) * 4;
                if (t > 30) { DCamY(DFloor, 0.025f, fps); DPitch(-45, 0.03f, fps); }
                roll = Mathf.Sin(t * 1.3f) * 12 + (t > 30 ? 25 * _dSide : 0);
                DeathTint = new Color(0.45f, 0.02f, 0.02f, Pulse(t, 6, 3) * 0.35f + Fade(0, 140) * 0.35f);
                DarkA = Fade(130, 100);
                break;

            case DeathKind.Fuse:
                // drawn forward and up into it, the view softening to flesh-pink
                DFace(0.03f, fps, 15);
                DCamY(_dBaseY + 0.3f * K, 0.003f, fps);
                CameraShake = 1;
                DeathTint = new Color(0.85f, 0.45f, 0.5f, Fade(0, 150) * 0.8f);
                DarkA = Fade(170, 130);
                break;

            case DeathKind.Crush:
                // one blow: white, then nothing
                CameraShake = t < 6 ? 14 : 0;
                DeathTint = new Color(1, 1, 1, t < 5 ? 1 : 0);
                DCamY(DFloor, 0.1f, fps);
                DarkA = t < 5 ? 0 : 1;
                break;

            case DeathKind.Bleed:
                // a slow kneel, then over; red seeping in from the edges
                DCamY(t < 100 ? _dBaseY - 0.3f * K : DFloor, t < 100 ? 0.003f : 0.01f, fps);
                DPitch(t < 100 ? -20 : -65, 0.015f, fps);
                roll = Fade(100, 80) * 30 * _dSide;
                DeathTint = new Color(0.45f, 0, 0, Fade(0, 220) * 0.6f);
                DarkA = Fade(180, 140);
                break;

            case DeathKind.Choke:
                // clawing for air: the head jerks, the view narrows to black
                CameraShake = 2 + Pulse(t, 25, 10) * 4;
                if (t > 60) { DCamY(DFloor, 0.012f, fps); DPitch(-40, 0.02f, fps); roll = Fade(60, 80) * 35 * _dSide; }
                DeathTint = new Color(0.25f, 0.05f, 0.1f, Fade(0, 120) * 0.5f);
                DarkA = Mathf.Min(1, Fade(30, 200) * 1.1f);
                break;

            case DeathKind.Implode:
                // everything is snatched in toward the eye (under half a second), then a loud snap with one white
                // flash, and nothing (user 2026-12-17: the flash faster, with a loud snapping noise)
                FovOverride = Mathf.Lerp(74f, 8f, Mathf.Pow(Fade(0, 28), 2f));
                CameraShake = t < 28 ? Fade(0, 28) * 12 : 0;
                DeathTint = new Color(1, 1, 1, t < 28 ? Fade(0, 28) * 0.5f : t < 46 ? 1 : 0);
                DarkA = t < 46 ? 0 : 1;
                if (t >= 28 && t - fps < 28) Sfx.Play2D(this, ScpcbD.Annex.AnnexMesh.AssetPath("snap090.wav"), 1f);
                if (t >= 46) { FovOverride = null; CameraShake = 0; }
                break;

            case DeathKind.Vanish:
                // no pain, no fall: the world just goes
                DeathTint = new Color(1, 1, 1, Fade(0, 40) * 0.25f);
                DarkA = Fade(30, 50);
                break;
        }
        ApplyLook(roll);
    }
}
