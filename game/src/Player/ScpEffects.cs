using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// The lasting effects of SCP items, once per tick (Main.bb): SCP-714's caps on stamina and sanity,
/// SCP-427 (Use427: healing while the locket is open, then the transformation past six minutes),
/// SCP-1025's diseases (the end of UpdateInfect... the SCP1025state loop) and the syringes' HealTimer.
/// </summary>
public static class ScpEffects
{
    static readonly System.Random Rng = new();
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
    // each player's own (one set for all: a joined player without the locket stopped the host's every tick; 2026-12-24)
    sealed class Chn { public AudioStreamPlayer? A427, B427, Cough; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlayerController, Chn> _chn = new();

    /// <summary>I_427\Using Or I_427\Timer &gt;= 6 minutes: no bleeding, no disease progression.</summary>
    public static bool Protected427(PlayerController p) => p.Scp427Using || p.Scp427Timer >= 70 * 360;

    static bool Playing(AudioStreamPlayer? a) => a != null && GodotObject.IsInstanceValid(a) && a.Playing;

    static void Cough(PlayerController p)
    {
        var ch = _chn.GetOrCreateValue(p); if (!Playing(ch.Cough)) ch.Cough = Sfx.Play2D(p, $"SFX\\Character\\D9341\\Cough{Rng.Next(1, 4)}.ogg");
    }

    public static void Tick(PlayerController p)
    {
        if (p.Wearing714 != 0)
        {
            p.Stamina = Mathf.Min(p.Stamina, 10);
            p.Sanity = Mathf.Max(-850, p.Sanity);
        }
        if (p.HealTimer > 0)
        {
            p.HealTimer -= 1f / 70f;
            p.Bloodloss = Mathf.Min(p.Bloodloss + 2f / 400f, 100);
            p.Injuries = Mathf.Max(p.Injuries - 1f / 70f / 30f, 0);
        }
        Use427(p);
        Diseases(p);
    }

    static void Use427(PlayerController p)
    {
        float prev = p.Scp427Timer; var ch = _chn.GetOrCreateValue(p);
        if (p.Scp427Timer < 70 * 360)
        {
            if (p.Scp427Using)
            {
                p.Scp427Timer += 1;
                if (p.Injuries > 0) p.Injuries = Mathf.Max(p.Injuries - 0.0005f, 0);
                if (p.Bloodloss > 0 && p.Injuries <= 1) p.Bloodloss = Mathf.Max(p.Bloodloss - 0.001f, 0);
                if (p.Infect > 0) p.Infect = Mathf.Max(p.Infect - 0.001f, 0);
                for (int i = 0; i < 6; i++) if (p.Scp1025State[i] > 0) p.Scp1025State[i] = Mathf.Max(p.Scp1025State[i] - 0.001f, 0);
                if (!Playing(ch.A427)) ch.A427 = Sfx.Play2D(p, @"SFX\SCP\427\Effect.ogg");
                if (p.Scp427Timer >= 70 * 180 && !Playing(ch.B427)) ch.B427 = Sfx.Play2D(p, @"SFX\SCP\427\Transform.ogg");
                if (prev < 70 * 60 && p.Scp427Timer >= 70 * 60) Messages.Show("You feel refreshed and energetic.", 70 * 5);
                else if (prev < 70 * 180 && p.Scp427Timer >= 70 * 180) Messages.Show("You feel gentle muscle spasms all over your body.", 70 * 5);
            }
            else { if (Playing(ch.A427)) ch.A427!.Stop(); if (Playing(ch.B427)) ch.B427!.Stop(); }
            return;
        }
        // past six minutes there's no stopping it
        if (prev - 1 < 70 * 360 && p.Scp427Timer >= 70 * 360) Messages.Show("Your muscles are swelling. You feel more powerful than ever.", 70 * 5);
        else if (prev - 1 < 70 * 390 && p.Scp427Timer >= 70 * 390) Messages.Show("You can't feel your legs. But you don't need legs anymore.", 70 * 5);
        p.Scp427Timer += 1;
        if (!Playing(ch.A427)) ch.A427 = Sfx.Play2D(p, @"SFX\SCP\427\Effect.ogg");
        if (!Playing(ch.B427)) ch.B427 = Sfx.Play2D(p, @"SFX\SCP\427\Transform.ogg");
        if (Rnd(0, 200) < 2)
        {
            Decals.SpawnOnFloor(p, 20, p.GlobalPosition + new Vector3(Rnd(-0.1f, 0.1f), 0, Rnd(-0.1f, 0.1f)), Rnd(0.03f, 0.08f) * 2);
            Sfx.Play2D(p, $"SFX\\Character\\D9341\\BloodDrip{Rng.Next(0, 3)}.ogg", Rnd(0, 0.8f));
            Drinks.BlurTimer = 800;
        }
        if (p.Scp427Timer >= 70 * 420)
        {
            if (p.KillTimer >= 0) p.Kill("\"Requesting support from MTF Nu-7. We need more firepower to take this thing down.\"");
        }
        else if (p.Scp427Timer >= 70 * 390) p.Crouch = true;
    }

    /// <summary>SCP-1025: cold, chickenpox, lung cancer, appendicitis, asthma, cardiac arrest.</summary>
    static void Diseases(PlayerController p)
    {
        var s = p.Scp1025State;
        if (s[0] > 0) { if (Rng.Next(1, 1001) == 1) Cough(p); p.Stamina -= 0.3f; }
        if (s[1] > 0 && Rng.Next(1, 9001) == 1 && Messages.Text == "") Messages.Show("Your skin is feeling itchy.", 70 * 4);
        if (s[2] > 0) { if (Rng.Next(1, 801) == 1) Cough(p); p.Stamina -= 0.1f; }
        if (s[3] > 0)
        {
            if (!Protected427(p)) s[3] += 0.0005f;
            if (s[3] > 20) { if (s[3] - 1 <= 20) Messages.Show("The pain in your stomach is becoming unbearable.", 70 * 4); p.Stamina -= 0.3f; }
            else if (s[3] > 10 && s[3] - 1 <= 10) Messages.Show("Your stomach is aching.", 70 * 4);
        }
        if (s[4] > 0 && p.Stamina < 35)
        {
            if (Rng.Next(1, (int)(140 + p.Stamina * 8) + 1) == 1) Cough(p);
            p.CurrSpeed = Units.CurveValue(0, p.CurrSpeed, 10 + p.Stamina * 15);
        }
        if (s[5] > 0)
        {
            if (!Protected427(p)) s[5] += 0.35f;
            if (s[5] > 110)
            {
                Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 500);
                if (s[5] > 140 && p.KillTimer >= 0)
                    p.Kill("\"He died of a cardiac arrest after reading SCP-1025, that's for sure. Is there such a thing as psychosomatic cardiac arrest, or does SCP-1025 have some anomalous properties we are not yet aware of?\"");
            }
        }
    }
}
