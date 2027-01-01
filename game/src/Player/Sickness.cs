using Godot;
using ScpcbD.Core;

namespace ScpcbD.Player;

/// <summary>
/// Being sick from SCP-198 (user 2026-12-31: "a throw up mechanic that causes the player to crouch and kneel over to throw up a decal depending on
/// whats drunken from the scp. with spit being ok"): a queasy moment, then down on one knee with the head over the floor, held there until it's over.
/// This is how the body goes, on whichever machine has the player (theirs, and the co-op host's); the sounds, the spray and the stain are SCP-198's.
/// </summary>
public static class Sickness
{
    public const float Down = 2.4f, Gag = 2.9f, Out = 3.9f, Again = 5.6f, Up = 6.8f, End = 7.7f;
    public static bool Has(PlayerController p) => p.SickT > 0;
    public static void Start(PlayerController p) { if (p.SickT <= 0) { p.SickT = 0.001f; p.SickBefore = p.Crouch; } }
    public static void Stop(PlayerController p) { if (p.SickT <= 0) return; bool held = p.SickT >= Down; p.SickT = 0; p.Kneel = 0; if (held && p.KillTimer >= 0) { p.Playable = true; p.Crouch = p.SickBefore; } }
    static float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.Clamp((x - a) / (b - a), 0, 1));
    public static void Tick(PlayerController p)
    {
        if (p.SickT <= 0) return; if (p.KillTimer < 0) { Stop(p); return; }
        float was = p.SickT, t = p.SickT += 1f / 70f; if (t >= End) { Stop(p); return; }
        if (t < Down) { p.CameraShake = Mathf.Max(p.CameraShake, 0.5f * t / Down); return; }
        p.Playable = false; p.Crouch = true; p.Kneel = S(Down, Down + 0.8f, t) * (1 - S(Up, End, t));
        // each heave throws the head down and lets it come back a little
        float Heave(float at, float w) => t < at ? 0 : Mathf.Exp(-(t - at) / w) * Mathf.Sin(Mathf.Min((t - at) / 0.12f, 1) * Mathf.Pi / 2); float h = 0.5f * Heave(Gag, 0.35f) + Heave(Out, 0.6f) + 0.7f * Heave(Again, 0.4f); p.Heave = h;
        if (p.IsLocal) { float want = 52 + 13 * h; if (t < Up) p.PitchDeg += (want - p.PitchDeg) * 0.09f; else p.PitchDeg += (18 - p.PitchDeg) * 0.05f; }
        if (h > 0.3f) p.CameraShake = Mathf.Max(p.CameraShake, 2.2f * h);
    }
}
