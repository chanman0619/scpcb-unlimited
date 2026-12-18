using Godot;

namespace ScpcbD.Core;

/// <summary>Quitting the game without Godot's teardown (user 2026-12-12: speed up quit times). A full facility leaves
/// ~12,000 objects for the engine to free one by one at exit, with a leak warning each: about 150 s with nothing on
/// screen. Everything worth keeping (settings, saves) is written as it changes or by the caller first, so the process
/// just ends. --slowquit keeps the normal exit (for leak hunting).</summary>
public static class FastExit
{
    /// <summary>What normally runs as the tree is torn down (_ExitTree) and must not be skipped: save data, log files.</summary>
    public static event System.Action? BeforeExit;

    public static void Quit(SceneTree tree)
    {
        if (System.Array.IndexOf(CmdArgs.All, "--slowquit") >= 0) { tree.Quit(); return; }
        try { BeforeExit?.Invoke(); } catch (System.Exception e) { GD.PrintErr("quit: " + e); }
        GD.Print("quit: fast exit");
        System.Console.Out.Flush();
        OS.Kill(OS.GetProcessId());
    }
}
