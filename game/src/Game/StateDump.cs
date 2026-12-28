using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Godot;

namespace ScpcbD.Game;

/// <summary>
/// --statedump (with --loadchain=N): a text dump of the game's state right after a save and again just after loading
/// that save (user 2026-12-19: "check anything that does not cross over during save and reload"). Diff
/// user://statedump_save{k}.txt against user://statedump_load{k+1}.txt: every line that differs is state the save
/// doesn't carry (or carries wrongly). Covers every mutable static field in the assembly, every annex module's own
/// fields, the levers, doors, NPCs and items.
/// </summary>
public static class StateDump
{
    public static bool On => ScpcbD.Core.CmdArgs.All.Contains("--statedump");
    static readonly CultureInfo C = CultureInfo.InvariantCulture;

    static string? Fmt(object? v) => v switch
    {
        null => "null",
        float f => float.IsFinite(f) ? MathF.Round(f, 2).ToString(C) : f.ToString(C),
        double d => double.IsFinite(d) ? Math.Round(d, 2).ToString(C) : d.ToString(C),
        Vector3 v3 => $"({MathF.Round(v3.X, 1).ToString(C)},{MathF.Round(v3.Y, 1).ToString(C)},{MathF.Round(v3.Z, 1).ToString(C)})",
        string s => s.Length > 80 ? s[..80] + "..." : s,
        Enum e => e.ToString(),
        IConvertible c => Convert.ToString(c, C),
        System.Collections.ICollection col => $"count {col.Count}",
        GodotObject g => GodotObject.IsInstanceValid(g) ? g.GetType().Name : "freed",
        _ => null,
    };

    static IEnumerable<string> Fields(object? target, Type t, BindingFlags flags, string prefix)
    {
        foreach (var f in t.GetFields(flags | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (f.IsLiteral || f.IsInitOnly || f.Name.Contains("k__BackingField") && f.FieldType.IsSubclassOf(typeof(Delegate))) continue;
            if (typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
            object? v;
            try { v = f.GetValue(target); } catch { continue; }
            if (Fmt(v) is { } s) yield return $"{prefix}{f.Name.Replace("k__BackingField", "").Trim('<', '>')} = {s}";
        }
    }

    public static void Write(string tag, Node root, World.Facility facility)
    {
        var lines = new List<string>();
        // statics: every type in the game's assembly
        foreach (var t in typeof(StateDump).Assembly.GetTypes().Where(t => !t.IsGenericTypeDefinition).OrderBy(t => t.FullName))
            lines.AddRange(Fields(null, t, BindingFlags.Static, $"static {t.FullName}."));
        // annex modules: their own fields (base classes included, up to AnnexModule)
        if (ScpcbD.Annex.Annex.Current is { } ax)
            for (int i = 0; i < ax.Modules.Count; i++)
            {
                var m = ax.Modules[i];
                for (var t = m.GetType(); t != null && t != typeof(Node3D) && t != typeof(Node); t = t.BaseType)
                    lines.AddRange(Fields(m, t, BindingFlags.Instance, $"annex {i}.{m.Number} {t.Name}."));
            }
        for (int i = 0; i < facility.Levers.Count; i++)
        {
            var l = facility.Levers[i];
            lines.Add($"lever {i} {(GodotObject.IsInstanceValid(l) ? (l.On ? "on" : "off") + " at " + Fmt(l.GlobalPosition) : "freed")}");
        }
        for (int i = 0; i < facility.Doors.Count; i++)
        {
            var d = facility.Doors[i];
            lines.Add($"door {i} open {d.Open} locked {d.Locked} at {Fmt(d.GlobalPosition)} in {facility.RoomAt(d.GlobalPosition)?.Template.Name ?? "?"} parent {d.GetParent()?.Name}");
        }
        var npcs = NpcSaves.AllDeep(root);
        lines.Add($"npcs {npcs.Count}");
        foreach (var g in npcs.GroupBy(n => n.GetType().Name).OrderBy(g => g.Key)) lines.Add($"npc type {g.Key} x{g.Count()}");
        foreach (var n in npcs.OrderBy(n => n.Name.ToString()))
        {
            string dead = n.GetType().GetProperty("IsDead")?.GetValue(n) is bool b ? (b ? " dead" : " alive") : "";
            lines.Add($"npc {n.GetType().Name} {n.Name}{dead}{(n is ScpcbD.World.Npcs.NpcHuman h ? $" {h.Role} look {h.Look}" : "")} at {Fmt(n.GlobalPosition)}");
        }
        lines.Add($"items {facility.Items.Count}");
        foreach (var g in facility.Items.GroupBy(it => it.Data.Template.Name).OrderBy(g => g.Key)) lines.Add($"item {g.Key} x{g.Count()} visible {g.Count(x => x.Visible)}");
        string path = ProjectSettings.GlobalizePath($"user://statedump_{tag}.txt");
        System.IO.File.WriteAllLines(path, lines);
        GD.Print($"statedump: {lines.Count} lines -> {path}");
    }
}
