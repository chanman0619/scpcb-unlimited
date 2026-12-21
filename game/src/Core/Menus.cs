using Godot;

namespace ScpcbD.Core;

/// <summary>
/// Screens that stop the game (inventory, keypad, documents, S-NAV control, tram panel, 294, pause menu...).
/// Alone they pause the scene tree, as always. In co-op the world keeps running for everyone else: the screen is the
/// local player's alone, and only their own body stops taking input (user 2026-12-20, co-op phase 1).
/// </summary>
public static class Menus
{
    /// <summary>A screen of the local player's is up.</summary>
    public static bool LocalOpen { get; private set; }

    /// <summary>Co-op: screens don't pause the world.</summary>
    public static bool Shared => ScpcbD.Player.Players.Multi;

    /// <summary>Opens (true) or closes (false) a screen: pauses the tree alone, only flags the local player in co-op.</summary>
    public static void Pause(Node any, bool on)
    {
        LocalOpen = on;
        var tree = any.GetTree();
        if (tree == null) return;
        tree.Paused = on && !Shared;
    }

    /// <summary>Is the game stopped for the local player (a screen is up, or the tree is paused)?</summary>
    public static bool Paused(SceneTree? tree) => (tree?.Paused ?? false) || (Shared && LocalOpen);

    /// <summary>A new game or a load: no screen is up.</summary>
    public static void Reset() => LocalOpen = false;
}
