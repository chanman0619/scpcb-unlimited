using System.Collections.Generic;
using System;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// Player conditions shared by annex modules: slowness (catatonia, being dragged), and the
/// "cure everything" that SCP-006 gives (modules subscribe to clear their own conditions).
/// </summary>
public static class AnnexEffects
{
    /// <summary>Ticks of slowed movement left, and how slow (0..1 speed).</summary>
    public static float SlowTimer, SlowFactor = 1f;
    /// <summary>Per-tick movement multiplier requests; the smallest wins.</summary>
    static float _speedWant = 1f;
    /// <summary>Raised when something cures every condition (SCP-006).</summary>
    public static event Action? CuredAll;
    /// <summary>A new annex starts with no listeners (the last game's modules are freed).</summary>
    public static void ClearCuredAll() => CuredAll = null;

    /// <summary>A contagious infection the player can carry (user 2026-12-13: "a biohazard debuff when infected with
    /// a contagious scp"). Severity: 0 clean, else above 0.5 = severe (a red box). Build: 0..1 toward its end, drawn
    /// round the biohazard icon in the SCP's own colour (user 2026-12-14).</summary>
    public sealed record Infection(string Scp, Color Colour, Func<float> Severity, Func<float> Build);

    /// <summary>The colours of the biohazard SCPs' build-up lines (each its own; blue is the single-cause default).</summary>
    public static readonly Color Colour008 = Color.Color8(80, 220, 90), Colour016 = Color.Color8(225, 80, 225),
        Colour020 = Color.Color8(245, 165, 40), Colour047 = Color.Color8(255, 95, 125);

    /// <summary>HUD debuffs from modules (icon name under assets/hud/debuff_*.png, label, severe, build 0..1 or -1 for none);
    /// null = not now. Modules add theirs in Build; a new game clears the list.</summary>
    public static readonly List<Func<(string icon, string label, bool severe, float build)?>> Debuffs = new();

    /// <summary>Modules add theirs in Build; a new game clears the list.</summary>
    public static readonly List<Infection> Contagions = new();
    public static float Contagion()
    {
        float worst = 0;
        foreach (var c in Contagions) { try { worst = MathF.Max(worst, c.Severity()); } catch { } }
        return worst;
    }

    public static void Slow(float factor, float ticks) { SlowFactor = Mathf.Min(SlowFactor, factor); SlowTimer = Mathf.Max(SlowTimer, ticks); }
    public static void SpeedThisTick(float mult) => _speedWant = Mathf.Min(_speedWant, mult);

    /// <summary>New game or load: the afflictions held in statics start clean (the modules' own statics too, even
    /// the ones whose module isn't in this game's map); a load then restores what its save had (Annex.SaveAfflictions).</summary>
    public static void ResetStatics()
    {
        SlowTimer = 0; SlowFactor = 1f; _speedWant = 1f;
        PlayerController.BleedMult = 1f; PlayerController.StaminaBonus = 0;
        Scp053.Level = 0;
        Scp059.Radiation = null;
        Scp072.FootLost = false;
        Scp074.Lump = 0;
        Scp078.Exposed = -1;
        Scp080.Nightmares = false;
    }

    /// <summary>The global affliction values a save keeps (with each module's own, Annex.SaveAfflictions).</summary>
    public static void Save(System.Collections.Generic.Dictionary<string, string> into)
    {
        var c = System.Globalization.CultureInfo.InvariantCulture;
        into["Annex.g.SlowTimer"] = SlowTimer.ToString(c); into["Annex.g.SlowFactor"] = SlowFactor.ToString(c);
        into["Annex.g.BleedMult"] = PlayerController.BleedMult.ToString(c); into["Annex.g.StaminaBonus"] = PlayerController.StaminaBonus.ToString(c);
        into["Annex.g.053"] = Scp053.Level.ToString(c);
    }

    public static void Load(System.Collections.Generic.Dictionary<string, string> from)
    {
        var c = System.Globalization.CultureInfo.InvariantCulture;
        float F(string k, float def) => from.TryGetValue("Annex.g." + k, out var v) && float.TryParse(v, System.Globalization.NumberStyles.Float, c, out var f) ? f : def;
        SlowTimer = F("SlowTimer", 0); SlowFactor = F("SlowFactor", 1);
        PlayerController.BleedMult = F("BleedMult", 1); PlayerController.StaminaBonus = F("StaminaBonus", 0);
        Scp053.Level = F("053", 0);
    }

    public static void Tick(PlayerController p, float ft)
    {
        float mult = _speedWant;
        if (SlowTimer > 0) { SlowTimer -= ft; mult = Mathf.Min(mult, Mathf.Lerp(1f, SlowFactor, Mathf.Clamp(SlowTimer / 700f, 0.3f, 1f))); }
        else SlowFactor = 1f;
        p.SpeedMult = mult;
        _speedWant = 1f;
    }

    /// <summary>A cure-all (SCP-500, SCP-006 - user 2026-12-12: "should heal all wounds and cure all debuffs"):
    /// wounds, blood loss, infection, sanity, hearing, SCP-1025 diseases, eye/stamina effects, drink effects,
    /// slowness, and every annex affliction listening on CuredAll.</summary>
    public static void CureAll(PlayerController p)
    {
        p.Injuries = 0; p.Bloodloss = 0; p.Infect = 0; p.Sanity = 0;
        if (p.Deaf) p.Deaf = false;
        for (int i = 0; i < p.Scp1025State.Length; i++) p.Scp1025State[i] = 0;
        p.BlinkEffect = 1f; p.BlinkEffectTimer = 0; p.StaminaEffect = 1f; p.StaminaEffectTimer = 0;
        p.Stamina = 100; p.EyeIrritation = 0;
        Drinks.BlurTimer = 0; Drinks.VomitTimer = 0; Drinks.DeathTimer = 0; Drinks.CameraShakeTimer = 0;
        SlowTimer = 0; SlowFactor = 1f;
        p.CameraShake = 0;
        if (PlayerController.BleedMult > 1f) PlayerController.BleedMult = 1f;     // only harmful changes are undone
        if (PlayerController.StaminaBonus < 0) PlayerController.StaminaBonus = 0;  // (040's gifts stay)
        CuredAll?.Invoke();
    }

    /// <summary>Annex items with no module-specific use.</summary>
    public static bool UseItem(Annex a, Inventory inv, ItemNode item)
    {
        var p = a.Player;
        switch (item.Data.TempName)
        {
            case "scp006":
                CureAll(p);
                Messages.Show("You drank the water. It tastes faintly of minerals and spring air. Every ache in your body is gone.", 70 * 8);
                inv.RemoveItem(item);
                return true;
            case "cupcake066":
                // SCP-066's gift: wounds and stamina restored (user-approved card 2026-12-14)
                p.Injuries = Mathf.Max(0, p.Injuries - 1.5f); p.Bloodloss = Mathf.Max(0, p.Bloodloss - 30); p.Stamina = 100;
                Messages.Show("You eat the cupcake. It's still warm, and far too sweet - and you feel wonderful.", 70 * 5);
                inv.RemoveItem(item);
                return true;
            case "scp005":
                Messages.Show("An ornate key. It seems to fit any lock you hold it up to.", 70 * 5);
                return true; // stays selected: use it on a door
            case "scp004key":
                Messages.Show($"A rusted key stamped \"{item.Data.Name}\".", 70 * 5);
                return true;
            case "scp010collar":
                Messages.Show("A heavy collar with a locking clasp. Sneak up behind someone to fit it.", 70 * 5);
                return true;
        }
        return false;
    }
}
