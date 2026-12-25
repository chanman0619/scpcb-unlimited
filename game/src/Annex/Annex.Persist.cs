using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Annex state a save carries besides the player's afflictions (user 2026-12-19, after the save/load state dump showed
/// loose SCPs back in their cells and breach timers re-rolled on every load):
///  - which SCPs were out: a module that was loose when saved is broken out again on load (ForceBreach: it leaves its
///    cell again rather than standing where it was saved);
///  - their schedules: breach, escape and event timers, so a reload neither brings a breach forward nor puts it off.
/// The module's own randomness is seeded from the map seed (Annex.BuildInGrid), so everything else a module rolls when it
/// builds (codes, hats, which way things start) comes out the same on a load as in the new game.
/// The table names private fields: SaveState warns about any name that no longer exists.
/// </summary>
public partial class Annex
{
    static object? F(AnnexModule m, string field) => m.GetType().GetField(field, AnyField)?.GetValue(m);
    static bool B(AnnexModule m, string field) => F(m, field) is true;
    static string E(AnnexModule m, string field) => F(m, field)?.ToString() ?? "";

    /// <summary>Is the SCP out of its cell now (only clearly loose states: never dead, home or asleep ones).</summary>
    static readonly Dictionary<string, Func<AnnexModule, bool>> OutNow = new()
    {
        ["017"] = m => B(m, "_out"),
        ["023"] = m => B(m, "_loose"),
        ["027"] = m => B(m, "_open"),
        ["053"] = m => B(m, "_loose") && !B(m, "_dead"),
        ["054"] = m => B(m, "_breached"),
        ["058"] = m => E(m, "_state") is "Breaking" or "Hunting" or "Pinned",
        ["059"] = m => B(m, "_breached") && !B(m, "_dead"),
        ["070"] = m => E(m, "_st") is "Stirring" or "Out" or "Eating",
        ["075"] = m => E(m, "_st") is "Awake",
        ["088"] = m => E(m, "_s") is "Rising" or "Roam",
    };

    /// <summary>Schedule fields (plain numbers) carried across a load.</summary>
    static readonly Dictionary<string, string[]> Schedules = new()
    {
        ["011"] = new[] { "_emergeIn" },
        ["014"] = new[] { "_spring" },
        ["015"] = new[] { "_growT", "_spreadT" },
        ["016"] = new[] { "_zeroT" },
        ["025"] = new[] { "_scarfPlaced" },   // placed on its first tick: without this every load added another scarf
        ["031"] = new[] { "_growT" },
        ["033"] = new[] { "_markT" },
        ["039"] = new[] { "_sabT" },
        ["041"] = new[] { "_nextOut", "_wants" },
        ["044"] = new[] { "_tripT" },
        ["048"] = new[] { "_slipT" },
        ["052"] = new[] { "_minutes" },
        ["053"] = new[] { "_breachT" },
        ["054"] = new[] { "_breachT" },
        ["058"] = new[] { "_timer" },
        ["059"] = new[] { "_breachT" },
        ["069"] = new[] { "_errandAt" },
        ["072"] = new[] { "_flickerT" },
        ["074"] = new[] { "_iwuT" },
        ["077"] = new[] { "_timer" },
        ["081"] = new[] { "_ratSpawnT" },
        ["084"] = new[] { "_flickT" },
        ["088"] = new[] { "_tripAt" },
        ["090"] = new[] { "_nextAlign" },
        ["094"] = new[] { "_npcT" },
        ["097"] = new[] { "_creepT" },
        ["098"] = new[] { "_ambushT" },
    };

    public void SaveState(Dictionary<string, string> into)
    {
        var c = CultureInfo.InvariantCulture;
        int n0 = into.Count;
        AnnexAble.SaveState(into);   // Omega-7: SCP-105 and SCP-076-2
        AnnexScp079.SaveState(into);
        foreach (var m in Modules)
        {
            if (OutNow.TryGetValue(m.Number, out var isOut) && isOut(m)) into[$"AnnexOut.{m.Number}"] = "1";
            m.SaveLive(into);
            if (!Schedules.TryGetValue(m.Number, out var fields)) continue;
            foreach (var name in fields)
            {
                var f = m.GetType().GetField(name, AnyField);
                if (f == null) { GD.PushWarning($"[annex] save: SCP-{m.Number} has no field {name}"); continue; }
                if (f.GetValue(m) is { } v) into[$"AnnexS.{m.Number}.{name}"] = Convert.ToString(v, c) ?? "";
            }
        }
        GD.Print($"[annex] save: {into.Count - n0} state values ({Modules.Count} modules)");
    }

    /// <summary>A load (after LoadAfflictions, before the first annex tick): schedules back, then loose SCPs out again.</summary>
    public void LoadState(Dictionary<string, string> from)
    {
        var c = CultureInfo.InvariantCulture;
        int restored = 0, broken = 0;
        AnnexAble.LoadState(from);
        AnnexScp079.LoadState(from);
        foreach (var m in Modules)
        {
            if (Schedules.TryGetValue(m.Number, out var fields))
                foreach (var name in fields)
                {
                    if (!from.TryGetValue($"AnnexS.{m.Number}.{name}", out var v) || m.GetType().GetField(name, AnyField) is not { } f) continue;
                    try { f.SetValue(m, Convert.ChangeType(v, f.FieldType, c)); restored++; }
                    catch (Exception e) { GD.PushWarning($"[annex] load: SCP-{m.Number}.{name}: {e.Message}"); }
                }
            // breached when saved: out again (ForceBreach after the schedules, which it would otherwise be overwritten by)
            if (from.ContainsKey($"AnnexOut.{m.Number}") && OutNow.TryGetValue(m.Number, out var isOut) && !isOut(m) && m.CanBreach && m.ForceBreach()) broken++;
            try { m.LoadLive(from); }
            catch (Exception e) { GD.PushWarning($"[annex] load: SCP-{m.Number} live state: {e.Message}"); }
        }
        GD.Print($"[annex] load: {restored} schedule values restored, {broken} SCPs out again ({Modules.Count} modules, {from.Keys.Count(k => k.StartsWith("AnnexS."))} saved values)");
    }

    /// <summary>The people the modules keep (LoadPeople). SCP-010 last: anyone may be wearing its collars.</summary>
    public void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ScpcbD.World.ItemNode> items)
    {
        foreach (var m in Modules.OrderBy(m => m.Number == "010"))
        {
            try { m.LoadPeople(from, items); }
            catch (Exception e) { GD.PushWarning($"[annex] load: SCP-{m.Number}'s people: {e}"); }
        }
    }

    /// <summary>The seed for one module's randomness: the map seed and the SCP's number (stable across runs, unlike
    /// string.GetHashCode).</summary>
    internal static int ModuleSeed(string mapSeed, string what)
    {
        unchecked { int h = 17; foreach (char ch in mapSeed + "/annex/" + what) h = h * 31 + ch; return h; }
    }
}
