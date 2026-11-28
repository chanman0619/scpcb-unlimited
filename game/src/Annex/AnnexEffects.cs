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

    public static void Slow(float factor, float ticks) { SlowFactor = Mathf.Min(SlowFactor, factor); SlowTimer = Mathf.Max(SlowTimer, ticks); }
    public static void SpeedThisTick(float mult) => _speedWant = Mathf.Min(_speedWant, mult);

    public static void Tick(PlayerController p, float ft)
    {
        float mult = _speedWant;
        if (SlowTimer > 0) { SlowTimer -= ft; mult = Mathf.Min(mult, Mathf.Lerp(1f, SlowFactor, Mathf.Clamp(SlowTimer / 700f, 0.3f, 1f))); }
        else SlowFactor = 1f;
        p.SpeedMult = mult;
        _speedWant = 1f;
    }

    public static void CureAll(PlayerController p)
    {
        p.Injuries = 0; p.Bloodloss = 0; p.Infect = 0; p.Sanity = 0;
        if (p.Deaf) p.Deaf = false;
        for (int i = 0; i < p.Scp1025State.Length; i++) p.Scp1025State[i] = 0;
        p.BlinkEffect = 1f; p.BlinkEffectTimer = 0; p.StaminaEffect = 1f; p.StaminaEffectTimer = 0;
        p.Stamina = 100; p.EyeIrritation = 0;
        Drinks.BlurTimer = 0; Drinks.VomitTimer = 0; Drinks.DeathTimer = 0; Drinks.CameraShakeTimer = 0;
        SlowTimer = 0; SlowFactor = 1f;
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
