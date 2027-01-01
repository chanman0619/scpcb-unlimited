using System.Linq;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>A loud noise that isn't a player's (a man calling, a telephone): what hunts by ear comes to see. SCP-939 goes for the spot
/// itself, SCP-173 looks there next. People hear <see cref="NpcHuman.Noise"/> already. Only what isn't on somebody's heels.</summary>
public static class AnnexNoise
{
    public static int Draw(Annex a, Vector3 at, float range)
    {
        int n = 0; const float K = ScpcbD.Core.Units.BlitzToMeters; var b = new Vector3(at.X / K, at.Y / K, -at.Z / K);
        foreach (var c in ScpNodes.Under(a.Facility))
        {
            if (c is not Node3D m || !m.IsInsideTree() || m.GlobalPosition.DistanceTo(at) > range || Mathf.Abs(m.GlobalPosition.Y - at.Y) > 5) continue;
            if (c is Npc939 { State: 1 or 2 } d && !d.IgnorePlayer) { d.State = 3; d.LastSeen = 10 * 70; d.EnemyX = b.X; d.EnemyZ = b.Z; n++; }
            else if (c is Npc173 s && s.Idle == 0 && s.EnemyX == 0) { s.EnemyX = b.X; s.EnemyY = b.Y; s.EnemyZ = b.Z; n++; }
        }
        return n;
    }
}
