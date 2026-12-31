using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The facility's killers go for people other than the player (user design 2026-12-10): each SCP
/// goes for the nearest human, the player counted. This picks the NPC it's after: someone of the
/// population (not an event's actor) on its floor, nearer to it than the player and within reach.
/// All in Blitz units, as the SCPs' own code is.
/// </summary>
public sealed class ScpPrey
{
    public static readonly bool Off = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--noprey") >= 0;
    static bool Log => System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--preylog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--learnlog") >= 0;

    public NpcHuman? Prey;
    ulong _next;
    readonly string _who;
    public ScpPrey(string who) { _who = who; }

    /// <summary>The NPC to go for now, or null for the player. Re-chosen twice a second.</summary>
    public NpcHuman? Pick(Vector3 scpB, float playerDistB, float rangeB, System.Func<NpcHuman, bool>? ok = null, System.Func<NpcHuman, float>? weight = null)
    {
        if (Off) return null;
        if (Prey != null && (!GodotObject.IsInstanceValid(Prey) || Prey.IsDead || !Prey.IsInsideTree())) Prey = null;
        ulong now = Engine.GetPhysicsFrames();
        if (now < _next)
        {
            if (Prey != null && Prey.B.DistanceTo(scpB) > playerDistB - 0.5f) Prey = null; // the player's nearer now
            return Prey;
        }
        _next = now + 30;
        var was = Prey;
        Prey = null;
        float best = Mathf.Min(rangeB, playerDistB - 1f);
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.ScpProof || !h.Autonomous || h.PdState > 0 || !ScpcbD.World.VisualStreamer.VisibleInTree(h)) continue;
            var hb = h.B;
            if (Mathf.Abs(hb.Y - scpB.Y) > 1.6f) continue;
            float d = hb.DistanceTo(scpB) * (weight?.Invoke(h) ?? 1f);   // SCP-049 rates the sick as nearer
            // the one it's after already keeps it interested further off (it follows them)
            float lim = h == was ? Mathf.Min(rangeB * 2, playerDistB - 1f) : best;
            if (d < Mathf.Max(lim, best) && d < (h == was ? lim : best) && (ok == null || ok(h))) { best = d; Prey = h; }
        }
        if (Log && Prey != was && Prey != null) GD.Print($"[PREY] SCP-{_who} goes for {Prey.Name} ({Prey.Role}) at {best:0.0} (player {playerDistB:0.0})");
        return Prey;
    }

    /// <summary>The SCP kills someone it caught: a sound there, and whoever saw it learns.</summary>
    public static void Kill(NpcHuman h, Node3D scp, string? sfx, string how)
    {
        if (h.IsDead || h.ScpProof) return;
        h.Die(sfx?.Contains("NeckSnap") == true || how.Contains("049"));
        if (sfx != null) Sfx.Play3D(h, sfx, 12);
        if (Log) GD.Print($"[PREY] {NpcHuman.ScpKind(scp)} killed {h.Name} ({h.Role}): {how}");
        NpcHuman.WitnessKill(h, scp);
    }
}
