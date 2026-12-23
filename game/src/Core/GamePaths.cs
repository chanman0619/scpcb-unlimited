using System;
using System.IO;
using Godot;

namespace ScpcbD.Core;

/// <summary>
/// Finds the original SCP:CB install, whose assets are loaded at runtime rather than copied
/// into the project. Search order: --data=&lt;dir&gt; command-line argument, SCPCB_DATA
/// environment variable, then "SCP - Containment Breach v1.3.11" next to the project
/// (in the editor) or next to the executable (in exported builds).
/// </summary>
public static class GamePaths
{
    const string DefaultFolder = "SCP - Containment Breach v1.3.11";
    static string? _root;

    public static string DataRoot => _root ??= Locate();

    /// <summary>A project file (res://...) as a real path on disk, for code that reads it with System.IO. In the
    /// editor that's the project folder; in an exported build res:// is packed into the .pck, so the installer ships
    /// game/assets loose as "assets" next to the executable and this points there.</summary>
    public static string Res(string resPath)
    {
        if (OS.HasFeature("editor") || !resPath.StartsWith("res://")) return ProjectSettings.GlobalizePath(resPath);
        return Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, resPath["res://".Length..]);
    }

    static string Locate()
    {
        foreach (var arg in ScpcbD.Core.CmdArgs.All)
            if (arg.StartsWith("--data=")) return Check(arg[7..]);

        var env = System.Environment.GetEnvironmentVariable("SCPCB_DATA");
        if (!string.IsNullOrEmpty(env)) return Check(env);

        string baseDir = OS.HasFeature("editor")
            ? ProjectSettings.GlobalizePath("res://")
            : Path.GetDirectoryName(OS.GetExecutablePath())!;
        foreach (var candidate in new[] { Path.Combine(baseDir, DefaultFolder), Path.Combine(baseDir, "..", DefaultFolder) })
            if (Directory.Exists(Path.Combine(candidate, "GFX"))) return Path.GetFullPath(candidate);

        throw new DirectoryNotFoundException(
            $"SCP:CB data not found. Put '{DefaultFolder}' next to the game, set SCPCB_DATA, or pass --data=<dir>.");
    }

    static string Check(string dir)
    {
        dir = Path.GetFullPath(dir);
        if (!Directory.Exists(Path.Combine(dir, "GFX")))
            throw new DirectoryNotFoundException($"'{dir}' does not look like an SCP:CB install (no GFX folder).");
        return dir;
    }

    /// <summary>Resolves a CB-style relative path (backslashes, any case) against the data root.</summary>
    public static string Resolve(string cbPath) => Resolve(DataRoot, cbPath);

    public static string Resolve(string baseDir, string cbPath)
    {
        var p = Path.Combine(baseDir, cbPath.Replace('\\', Path.DirectorySeparatorChar));
        if (OperatingSystem.IsWindows() || File.Exists(p) || Directory.Exists(p)) return p;   // (Windows takes any case: no look at the disk)
        return ResolveCaseInsensitive(baseDir, cbPath) ?? p;
    }

    // Original assets assume a case-insensitive filesystem; needed for Linux dedicated servers.
    static string? ResolveCaseInsensitive(string baseDir, string cbPath)
    {
        string cur = baseDir;
        foreach (var part in cbPath.Split('\\', '/', StringSplitOptions.RemoveEmptyEntries))
        {
            string? next = null;
            if (Directory.Exists(cur))
                foreach (var e in Directory.EnumerateFileSystemEntries(cur))
                    if (string.Equals(Path.GetFileName(e), part, StringComparison.OrdinalIgnoreCase)) { next = e; break; }
            if (next == null) return null;
            cur = next;
        }
        return cur;
    }
}
