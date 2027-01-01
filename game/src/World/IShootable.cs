namespace ScpcbD.World;

/// <summary>Something on the NPC collision layer (8) that bullets can hurt (annex creatures:
/// SCP-019-2). The player's gun calls Shot on the collider it hits.</summary>
public interface IShootable
{
    void Shot(float dmg);
    /// <summary>Which SCP this is, for ScpAttack (the gun only hurts it if the user allowed that number).</summary>
    string ScpNumber => "019";
}

/// <summary>A non-human the player can punch or shove (Melee), e.g. SCP-039's monkeys. Register in All while
/// it lives; Melee only swings at one whose ScpNumber ScpAttack allows.</summary>
public interface IMeleeable
{
    Godot.Node3D Body { get; }
    bool Alive { get; }
    float ChestHeight { get; }
    string ScpNumber { get; }
    void Punched(bool shove, Godot.Vector3 from);
    static readonly System.Collections.Generic.List<IMeleeable> All = new();
}

/// <summary>User rule 2026-12-12: "no scp's should be able to be attacked unless i say so". The player's attacks
/// (gun, SCP-034's knife) do nothing to an SCP unless its number is listed here. Add a number only when the
/// user says that SCP can be attacked.</summary>
public static class ScpAttack
{
    /// <summary>SCP numbers ("019", "049-2") the user has said the player may attack.</summary>
    public static readonly System.Collections.Generic.HashSet<string> Allowed = new()
    {
        "039",   // SCP-039's monkeys (user 2026-12-12: "allow the player to hurt and kill the monkeys")
        "035",   // SCP-035's host (user 2026-12-12: yes, the player may fight it)
        "098",   // SCP-098's crabs (approved card 2026-12-17: "guns and stomping kill them one by one")
        "121",   // SCP-121's furniture beast (approved card 2026-12-22: "killed, it drops everything it ate")
        "160",   // SCP-160 (approved card 2026-12-22: "bullets down it a few minutes")
        "199",   // SCP-199's balloons (approved card 2026-12-22: "pop it")
        "966",   // SCP-966 (user 2026-12-20: "allow players and npcs to kill 966 instances as long as they can see them with
                 // nightvision"): Npc966 takes hits only while it's visible (night vision, within its 15-unit range)
    };

    public static bool Allows(string number) => Allowed.Contains(number);

    /// <summary>The player tried to hurt an SCP the rules keep unhurt (a shot, a punch, a stab): it takes no damage, but
    /// some notice the attempt (SCP-053, SCP-056: an attack on them is a heart attack, as their articles say).</summary>
    public static event System.Action<string>? Attempted;
    public static void Attempt(string number) => Attempted?.Invoke(number);
    public static void ClearAttempted() => Attempted = null;

    /// <summary>The SCP number of a human-shaped NPC, or null for an ordinary person ("SCP-032", "SCP-039-A",
    /// an undying 022-1 walker).</summary>
    public static string? NumberOf(Npcs.NpcHuman h)
    {
        // (by the shown name, not the node name: Godot renames clashing nodes; user report: melee still hit SCP-032)
        if (h.ScpNumber is { } n) return n;
        return h.Undying ? "undying" : null;
    }

    public static bool Immune(Npcs.NpcHuman h) => NumberOf(h) is { } num && !Allows(num);
}
