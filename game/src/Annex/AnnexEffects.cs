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
    /// (Each player's own: these read and write the focused player's - co-op.)
    public static float SlowTimer { get => Who?.SlowTimerOwn ?? 0; set { if (Who is { } p) p.SlowTimerOwn = value; } }
    public static float SlowFactor { get => Who?.SlowFactorOwn ?? 1f; set { if (Who is { } p) p.SlowFactorOwn = value; } }
    static PlayerController? Who => ScpcbD.Player.Players.Focus;
    /// <summary>Raised when something cures every condition (SCP-006).</summary>
    public static event Action? CuredAll;
    /// <summary>A new annex starts with no listeners (the last game's modules are freed).</summary>
    public static void ClearCuredAll() { CuredAll = null; Bandaged = null; }
    /// <summary>A first aid kit has been used by the player in focus (SCP-192's breaks, SCP-193's cold).</summary>
    public static event Action? Bandaged;
    public static void Bandage() => Bandaged?.Invoke();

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

    // ---------------------------------------------------------------- co-op: a joined player's annex HUD

    /// <summary>Joined player: the annex afflictions the host has on them (their own modules are untouched), for the HUD.</summary>
    public static readonly List<(string icon, string label, bool severe, float build)> NetDebuffs = new();
    public static readonly List<(string scp, Color colour, float severity, float build)> NetBio = new();
    public static bool NetNoSprint;

    /// <summary>Host: what the annex has done to <paramref name="p"/>, as their HUD shows it (with p in focus: their
    /// own afflictions in the modules' fields - AnnexAfflictions), and whether something stops them sprinting.</summary>
    public static void WriteHud(System.IO.BinaryWriter w, PlayerController p)
    {
        using var __f = Players.FocusOn(p);
        w.Write(PlayerController.SprintBlocks.Exists(f => { try { return f(); } catch { return false; } }));
        var list = new List<(string icon, string label, bool severe, float build)>();
        if (Scp059.Radiation is { } rad) list.Add(("radiation", "Radiation", rad.infected, rad.build));
        if (Scp053.Level > 1) list.Add(("paranoid", "Paranoid", Scp053.Level > 70, Mathf.Clamp(Scp053.Level / 100f, 0, 1)));
        foreach (var d in Debuffs) { try { if (d() is { } x) list.Add(x); } catch { } }
        w.Write((byte)Math.Min(list.Count, 255));
        foreach (var x in list.GetRange(0, Math.Min(list.Count, 255))) { w.Write(x.icon); w.Write(x.label); w.Write(x.severe); w.Write(x.build); }
        var bio = new List<(Infection inf, float sev, float build)>();
        foreach (var c in Contagions)
        {
            float sev, b;
            try { sev = c.Severity(); b = c.Build(); } catch { continue; }
            if (sev > 0) bio.Add((c, sev, b));
        }
        w.Write((byte)bio.Count);
        foreach (var (c, sev, b) in bio) { w.Write(c.Scp); w.Write(c.Colour.R); w.Write(c.Colour.G); w.Write(c.Colour.B); w.Write(sev); w.Write(b); }
    }

    /// <summary>Joined player: the host's WriteHud.</summary>
    public static void ReadHud(System.IO.BinaryReader r)
    {
        NetNoSprint = r.ReadBoolean();
        NetDebuffs.Clear();
        for (int i = r.ReadByte(); i > 0; i--) NetDebuffs.Add((r.ReadString(), r.ReadString(), r.ReadBoolean(), r.ReadSingle()));
        NetBio.Clear();
        for (int i = r.ReadByte(); i > 0; i--) NetBio.Add((r.ReadString(), new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle(), r.ReadSingle()));
    }

    public static void Slow(float factor, float ticks) { SlowFactor = Mathf.Min(SlowFactor, factor); SlowTimer = Mathf.Max(SlowTimer, ticks); }
    /// <summary>Per-tick movement multiplier requests (the focused player's); the smallest wins.</summary>
    public static void SpeedThisTick(float mult) { if (Who is { } p) p.SpeedWantOwn = Mathf.Min(p.SpeedWantOwn, mult); }

    /// <summary>New game or load: the afflictions held in statics start clean (the modules' own statics too, even
    /// the ones whose module isn't in this game's map); a load then restores what its save had (Annex.SaveAfflictions).</summary>
    public static void ResetStatics()
    {
        foreach (var p in ScpcbD.Player.Players.All) { p.SlowTimerOwn = 0; p.SlowFactorOwn = 1f; p.SpeedWantOwn = 1f; p.SpeedUpOwn = 1f; p.TelekillT = 0; p.Shell150 = 0; p.NoMedicine = false; p.Steady = 1f; }
        PlayerController.BleedMult = 1f; PlayerController.StaminaBonus = 0;
        Scp053.Level = 0;
        Scp059.Radiation = null;
        Scp072.FootLost = false;
        Scp074.Lump = 0;
        Scp078.Exposed = -1;
        Scp080.Nightmares = false;
        Scp104.Cursed = false; Scp101.ArmLost = false; Scp113.ResetStatics();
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
        Telekill.Tick(p, ft);
        float mult = p.SpeedWantOwn;
        if (p.SlowTimerOwn > 0) { p.SlowTimerOwn -= ft; mult = Mathf.Min(mult, Mathf.Lerp(1f, p.SlowFactorOwn, Mathf.Clamp(p.SlowTimerOwn / 700f, 0.3f, 1f))); }
        else p.SlowFactorOwn = 1f;
        p.SpeedMult = mult * p.SpeedUpOwn;
        p.SpeedWantOwn = 1f; p.SpeedUpOwn = 1f; p.Steady = 1f; p.Might = 0;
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
        p.SlowTimerOwn = 0; p.SlowFactorOwn = 1f;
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
            case "key095":
                Messages.Show("A small key for a filing cabinet.", 70 * 4);
                return true;
            case "key068" or "key087" or "key115" or "seeds124" or "fuel115" or "premium115":
                return true;      // their own rooms say what they're for; away from them they're simply held (Inventory.HeldIcons)
            case "scp010collar":
                Messages.Show("A heavy collar with a locking clasp. Sneak up behind someone to fit it.", 70 * 5);
                return true;
        }
        return false;
    }
}
