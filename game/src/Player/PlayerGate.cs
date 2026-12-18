namespace ScpcbD.Player;

/// <summary>
/// Something between the player and what they reach for (SCP-078's guilt: every door and item takes a long moment, and at
/// the end nothing can be done at all). Doors, item uses and talking ask <see cref="Stop"/> first: a true answer means
/// the gate took the action over (it may run it later, through <see cref="Bypass"/>) or refused it.
/// </summary>
public static class PlayerGate
{
    /// <summary>(what: "door", "item", "talk"; the action) - true if the gate took it.</summary>
    public static System.Func<string, System.Action, bool>? Gate;
    static bool _bypass;

    public static bool Stop(string what, System.Action act) => !_bypass && Gate?.Invoke(what, act) == true;

    /// <summary>Runs an action the gate held back, without asking the gate again.</summary>
    public static void Bypass(System.Action act)
    {
        _bypass = true;
        try { act(); } finally { _bypass = false; }
    }
}
