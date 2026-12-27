using System.Collections.Generic;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCPs the S-NAV Ultimate shows that are neither people nor on the list NPCs run from (NpcHuman.AnnexThreats): SCP-039's
/// troop, SCP-065's crawler, SCP-068 and its copies, SCP-098's crabs (user 2026-12-25: the SCP-065 mutant never showed). Only
/// the S-NAV reads these, so marking something changes nothing about how anyone behaves.
/// </summary>
public static class NavMarks
{
    static readonly List<(Node3D n, string label, System.Func<bool>? on)> _all = new();
    /// <summary>What the host makes mid-game reaches a joined player as a prop named after it (EventPropSync): name part, label.</summary>
    static readonly (string part, string label)[] FromHost = { ("Crawler065", "065"), ("Giant068", "068"), ("Copy068", "068"), ("Crab098", "098"), ("Scp019-2", "019-2"), ("Swarm027Roaming", "027"), ("Beast121", "121"), ("pod131", "131") };

    public static void Add(Node3D n, string label, System.Func<bool>? on = null)
    {
        _all.RemoveAll(m => !GodotObject.IsInstanceValid(m.n));
        _all.Add((n, label, on));
    }
    public static void Clear() => _all.Clear();
    /// <summary>A joined player's own copy of something the host sends (AnnexRoomSync.DropLocal): only the host's is marked.</summary>
    public static void Drop(Node3D n) { _all.RemoveAll(m => m.n == n); NpcHuman.AnnexThreats.RemoveAll(t => t.Node == n); }

    public static IEnumerable<(Node3D n, string label)> Shown()
    {
        foreach (var (n, l, on) in _all)
            if (GodotObject.IsInstanceValid(n) && n.IsInsideTree() && (on?.Invoke() ?? true)) yield return (n, l);
        if (!ScpcbD.Net.CoopNet.IsClient) yield break;
        foreach (var r in ScpcbD.Game.Events.EventPropSync.Roots)
            foreach (var (part, l) in FromHost)
                if (r.IsInsideTree() && r.Name.ToString().Contains(part) && !r.Name.ToString().Contains("Limbs")) { yield return (r, l); break; }
    }
}
