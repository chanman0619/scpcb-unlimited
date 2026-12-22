using System.Collections.Generic;
using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>Whether something hostile is after the player (the bigger stamina pool is for when nothing is):
/// a free SCP-173, 106 out after them, an MTF unit, or a hostile SCP close by (12 m) and in sight; a human
/// fighting or shooting them.</summary>
public partial class GameRoot
{
    readonly List<Node3D> _threatScps = new();
    bool _threatHooked;
    static bool IsThreatScp(Node n) => n is Npc049 or Npc096 or Npc939 or NpcZombie or Npc008 or Npc1499 or Npc860 or Npc966 or NpcTentacle or Npc066;
    void ThreatNodeAdded(Node n) { if (IsThreatScp(n) && !_threatScps.Contains((Node3D)n)) _threatScps.Add((Node3D)n); }

    bool UnderThreat() => UnderThreat(_player);

    /// <summary>Whether something hostile is on this player (co-op: each player's own - it used to test the host's
    /// position for everyone, so SCP-106 chasing a joined player cut the host's stamina, and joiners never had any).</summary>
    bool UnderThreat(ScpcbD.Player.PlayerController pl)
    {
        var p = pl.GlobalPosition;
        var eye = pl.Camera.GlobalPosition;
        bool Near(Node3D n, float m) => IsInstanceValid(n) && n.IsInsideTree() && n.GlobalPosition.DistanceTo(p) < m
            && GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(eye, n.GlobalPosition + Vector3.Up, 1)).Count == 0;
        if (Scp173 is { } s173 && s173.Idle == 0 && Near(s173, 12)) return true;
        if (Scp106 is { } s106 && !s106.Idle && s106.State <= 0 && (s106.ChasesPlayer || s106.PlayerDistance < 8) && (s106.Player == pl || !ScpcbD.Player.Players.Multi)) return true;
        foreach (var h in NpcHuman.All) if (h.FightsPlayer && h.GlobalPosition.DistanceTo(p) < 15) return true;
        foreach (var m in NpcMtf.All) if (!m.IsDead && Near(m, 15)) return true;
        // the other SCPs: kept up to date as they enter the tree. The old way searched the whole tree every 2 s
        // (FindChildren over ~97k nodes: a stall every 2 s, "Player" 87 ms/s in the 2026-12-16 benchmark)
        if (!_threatHooked)
        {
            _threatHooked = true;
            GetTree().NodeAdded += ThreatNodeAdded;
            foreach (var n in GetTree().Root.FindChildren("*", "CharacterBody3D", true, false)) ThreatNodeAdded(n);
        }
        _threatScps.RemoveAll(n => !IsInstanceValid(n));
        foreach (var n in _threatScps)
        {
            if (!n.IsInsideTree()) continue;
            if (n is Npc096 s096 && s096.State is 0 or 5) continue;   // crying or wandering: not after anyone
            if (Near(n, 12)) return true;
        }
        return false;
    }
}
