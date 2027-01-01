using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>Whether something hostile is after the player (the bigger stamina pool is for when nothing is):
/// a free SCP-173, 106 out after them, an MTF unit, or a hostile SCP close by (12 m) and in sight; a human
/// fighting or shooting them.</summary>
public partial class GameRoot
{
    static readonly bool ThreatCheck = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--scpnodescheck") >= 0; ulong _threatChecked;
    static bool IsThreatScp(Node n) => n is Npc049 or Npc096 or Npc939 or NpcZombie or Npc008 or Npc1499 or Npc860 or Npc966 or NpcTentacle or Npc066;

    bool UnderThreat() => UnderThreat(_player);

    /// <summary>Whether something hostile is on this player (co-op: each player's own - it used to test the host's
    /// position for everyone, so SCP-106 chasing a joined player cut the host's stamina, and joiners never had any).</summary>
    bool UnderThreat(ScpcbD.Player.PlayerController pl)
    {
        var p = pl.GlobalPosition;
        var eye = pl.Camera.GlobalPosition;
        bool Near(Node3D n, float m) => IsInstanceValid(n) && n.IsInsideTree() && n.GlobalPosition.DistanceTo(p) < m
            && GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(eye, n.GlobalPosition + Vector3.Up, 1));
        if (Scp173 is { } s173 && s173.Idle == 0 && Near(s173, 12)) return true;
        if (Scp106 is { } s106 && !s106.Idle && s106.State <= 0 && (s106.ChasesPlayer || s106.PlayerDistance < 8) && (s106.Player == pl || !ScpcbD.Player.Players.Multi)) return true;
        foreach (var h in NpcHuman.All) if (h.FightsPlayer && h.GlobalPosition.DistanceTo(p) < 15) return true;
        foreach (var m in NpcMtf.All) if (!m.IsDead && Near(m, 15)) return true;
        // the other SCPs, from the list they keep of themselves. (The first look used to search the whole tree, 300,000 nodes: a 170 ms
        // freeze, just as the player had got away from SCP-106 or SCP-173, which are asked about first; user's playtest 2026-12-31)
        if (ThreatCheck && Engine.GetPhysicsFrames() - _threatChecked > 350) { _threatChecked = Engine.GetPhysicsFrames(); var a = ScpNodes.InTree().Where(IsThreatScp).ToHashSet(); var b = GetTree().Root.FindChildren("*", "CharacterBody3D", true, false).Where(IsThreatScp).Cast<Node3D>().ToHashSet(); GD.Print($"[threatcheck] {a.Count} listed, {b.Count} by looking{(a.SetEquals(b) ? ", the same" : ": NOT the same " + string.Join(",", b.Except(a).Concat(a.Except(b)).Select(x => x.Name)))}"); }
        foreach (var n in ScpNodes.InTree())
        {
            if (!IsThreatScp(n)) continue;
            if (n is Npc096 s096 && s096.State is 0 or 5) continue;   // crying or wandering: not after anyone
            if (Near(n, 12)) return true;
        }
        return false;
    }
}
