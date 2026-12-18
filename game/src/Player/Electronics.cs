using Godot;

namespace ScpcbD.Player;

/// <summary>
/// Anomalous interference with electronics (SCP-033's sheet, later 037's EM burst): what the player
/// carries and the readers, keypads and screens nearby. Sources set <see cref="Interference"/> every
/// physics frame they're active (it decays on its own); doors ask <see cref="Jammed"/>.
/// </summary>
public static class Electronics
{
    /// <summary>0 = clean, 1 = everything electronic is garbage (S-NAV, radio).</summary>
    public static float Interference;
    static ulong _setFrame;

    public static void Set(float v)
    {
        ulong f = Engine.GetPhysicsFrames();
        if (_setFrame != f) { _setFrame = f; Interference = 0; }
        Interference = Mathf.Max(Interference, v);
    }

    /// <summary>The value this frame (0 if no source set it this frame or the last).</summary>
    public static float Now => Engine.GetPhysicsFrames() - _setFrame <= 1 ? Interference : 0;

    /// <summary>Sources that scramble a door's card reader / keypad (any true = jammed).</summary>
    public static readonly System.Collections.Generic.List<System.Func<ScpcbD.World.DoorNode, bool>> Jams = new();
    public static bool Jammed(ScpcbD.World.DoorNode d) { foreach (var j in Jams) if (j(d)) return true; return false; }

    /// <summary>SCP-079 crashed (SCP-033 carried into its chamber): no more remote door control.</summary>
    public static bool Crashed079;
}
