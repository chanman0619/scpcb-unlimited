using Godot;

namespace ScpcbD.Core;

/// <summary>The user command-line args, read once (OS.GetCmdlineUserArgs builds a new string array on every call,
/// and the test-flag checks call it dozens of times a frame).</summary>
public static class CmdArgs
{
    public static readonly string[] All = OS.GetCmdlineUserArgs();

    /// <summary>Switches that choose how the game plays rather than set up a test: with only these the
    /// game still opens on the main menu and loads through the loading screen.</summary>
    static readonly string[] Options = { "--multizone", "--cbmap", "--no-spikelog", "--menu", "--annexlog", "--update", "--update-noinstall", "--fakeinstall", "--padmenutest", "--padbinds" };

    /// <summary>No test arguments: a plain launch (the menu, the loading screen, quit to menu).</summary>
    public static readonly bool Plain = System.Linq.Enumerable.All(All, a => System.Array.IndexOf(Options, a) >= 0
        || a.StartsWith("--menutab=") || a.StartsWith("--optpage=") || a.StartsWith("--menudiff=") || a.StartsWith("--menushot=") || a.StartsWith("--fakeversion=") || a.StartsWith("--updatescroll="));   // menu screenshot hooks
}
