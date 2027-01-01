using System;
using System.IO;
using System.Linq;
using Godot;

namespace ScpcbD.Core;

/// <summary>
/// Crash reports (user 2026-12-21: "add some crash report system"). Nothing is sent anywhere: a report is a text file the
/// player can attach to a bug report.
///   - a .NET exception nobody caught (the game is going down): the report is written there and then;
///   - the game closed any other way without quitting (a native crash, a freeze ended in Task Manager, power off): each
///     running game keeps a small session file up to date with what it's doing (every 5 s); quitting deletes it. One
///     still there at the next start, from a game that isn't running, means that game died: its last state and the end
///     of its log (Godot keeps the last few, user://logs) become a report, and the main menu says where it is.
/// The session check runs in exported builds only (dev test runs are killed by timeouts all the time); --crashtest
/// turns it on in a dev run, --crashtest=managed|hard crashes on purpose 10 s in.
/// </summary>
public partial class CrashReport : Node
{
    static CrashReport? _instance;
    static string _sessionFile = "";
    static readonly DateTime Started = DateTime.Now;
    static bool Watch => OS.HasFeature("template") || CmdArgs.All.Any(a => a.StartsWith("--crashtest"));

    /// <summary>What the game is doing right now (set by GameRoot while a game runs; the menu otherwise).</summary>
    public static Func<string>? State;
    /// <summary>The report made at this start for the last game's crash, for the main menu to show (null: none).</summary>
    public static string? Pending;

    public static string Folder => OS.HasFeature("template")
        ? Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "crash reports")
        : ProjectSettings.GlobalizePath("user://crash_reports");

    static string SessionDir => ProjectSettings.GlobalizePath("user://sessions");

    public static void Ensure(Node any)
    {
        if (_instance != null && IsInstanceValid(_instance)) return;
        _instance = new CrashReport { Name = "CrashReport", ProcessMode = ProcessModeEnum.Always };
        any.GetTree().Root.CallDeferred(Node.MethodName.AddChild, _instance);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Managed(e.ExceptionObject as Exception, "unhandled exception (the game closed)");
        FastExit.BeforeExit += CleanExit;
        if (!Watch) return;
        try
        {
            Directory.CreateDirectory(SessionDir);
            foreach (var f in Directory.GetFiles(SessionDir, "*.txt"))
            {
                if (int.TryParse(Path.GetFileNameWithoutExtension(f), out int pid) && pid != OS.GetProcessId() && Alive(pid)) continue;   // another game, still running
                if (pid == OS.GetProcessId()) { File.Delete(f); continue; }
                Pending = FromSession(f) ?? Pending;
                File.Delete(f);
            }
            _sessionFile = Path.Combine(SessionDir, OS.GetProcessId() + ".txt");
            WriteSession();
        }
        catch (Exception e) { GD.PrintErr("crash report: " + e.Message); }
    }

    static bool Alive(int pid)
    {
        // the same number can be a different program by now: only a game counts
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById(pid);
            return !p.HasExited && (p.ProcessName.Contains("SCPCB", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Contains("Godot", StringComparison.OrdinalIgnoreCase));
        }
        catch { return false; }
    }

    double _t;
    int _crashAt = -1;

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: crash report)");
        _t += delta;
        if (_t >= 5) { _t = 0; WriteSession(); }
        if (_crashAt < 0 && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--crashtest=")) is { } ct) _crashAt = (int)Engine.GetProcessFrames() + 600;
        if (_crashAt > 0 && (int)Engine.GetProcessFrames() == _crashAt)
        {
            string how = CmdArgs.All.First(a => a.StartsWith("--crashtest="))[12..];
            GD.Print($"crashtest: {how}");
            if (how == "managed") new System.Threading.Thread(() => throw new InvalidOperationException("crash test")).Start();
            else OS.Kill(OS.GetProcessId());   // dies without quitting, as a native crash would
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest || what == NotificationPredelete) CleanExit();
    }

    /// <summary>The game is quitting properly: no crash.</summary>
    static void CleanExit()
    {
        try { if (_sessionFile != "" && File.Exists(_sessionFile)) File.Delete(_sessionFile); } catch { }
        _sessionFile = "";
    }

    static void WriteSession()
    {
        if (_sessionFile == "") return;
        try
        {
            string state;
            try { state = State?.Invoke() ?? "main menu"; } catch (Exception e) { state = "(state unavailable: " + e.Message + ")"; }
            File.WriteAllText(_sessionFile,
                $"started {Started:yyyy-MM-dd HH:mm:ss}\nlast seen alive {DateTime.Now:yyyy-MM-dd HH:mm:ss}\nversion {Updater.Current}\n" +
                $"fps {Engine.GetFramesPerSecond()}  memory {OS.GetStaticMemoryUsage() / 1048576} MB\n{state}\n");
        }
        catch { }
    }

    /// <summary>The last game didn't quit: its session file and the end of its log.</summary>
    static string? FromSession(string session)
    {
        var info = File.ReadAllText(session);
        var seen = File.GetLastWriteTime(session);
        // its log: Godot renamed it at this start (godot<date>.log); the one written last before or around the session's end
        string logs = ProjectSettings.GlobalizePath("user://logs");
        string? log = Directory.Exists(logs)
            ? Directory.GetFiles(logs, "godot*.log").Where(f => Path.GetFileName(f) != "godot.log")
                .OrderBy(f => Math.Abs((File.GetLastWriteTime(f) - seen).TotalSeconds)).FirstOrDefault()
            : null;
        return Write("the game closed without quitting (a crash or a freeze)", info, null, log);
    }

    static void Managed(Exception? ex, string what)
    {
        try
        {
            string state;
            try { state = State?.Invoke() ?? "main menu"; } catch { state = "(state unavailable)"; }
            Write(what, $"version {Updater.Current}\n{state}\n", ex, ProjectSettings.GlobalizePath("user://logs/godot.log"));
            CleanExit();   // reported already: not again at the next start
        }
        catch { }
    }

    static string? Write(string what, string state, Exception? ex, string? log)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, $"crash {DateTime.Now:yyyy-MM-dd HH-mm-ss}.txt");
            using var w = new StreamWriter(path);
            w.WriteLine("SCP - Containment Breach Unlimited - crash report");
            w.WriteLine($"What happened: {what}");
            w.WriteLine($"Report made {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            w.WriteLine();
            w.WriteLine("---- the game at the time");
            w.WriteLine(state.TrimEnd());
            w.WriteLine();
            w.WriteLine("---- this computer");
            w.WriteLine($"{OS.GetName()} {OS.GetVersion()}, {OS.GetProcessorName()} ({OS.GetProcessorCount()} threads)");
            w.WriteLine($"graphics: {RenderingServer.GetVideoAdapterVendor()} {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterApiVersion()})");
            var mem = OS.GetMemoryInfo();
            if (mem.ContainsKey("physical")) w.WriteLine($"memory: {(long)mem["physical"] / 1048576} MB");
            if (ex != null)
            {
                w.WriteLine();
                w.WriteLine("---- the error");
                w.WriteLine(ex.ToString());
            }
            if (log != null && File.Exists(log))
            {
                w.WriteLine();
                w.WriteLine($"---- the end of the log ({Path.GetFileName(log)})");
                string[] lines;
                using (var fs = new FileStream(log, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs)) lines = sr.ReadToEnd().Split('\n');
                foreach (var l in lines.Skip(Math.Max(0, lines.Length - 400))) w.WriteLine(l.TrimEnd('\r'));
            }
            GD.Print($"crash report written: {path}");
            return path;
        }
        catch (Exception e) { GD.PrintErr("crash report: " + e.Message); return null; }
    }

    /// <summary>The main menu's OPEN FOLDER.</summary>
    public static void OpenFolder()
    {
        Directory.CreateDirectory(Folder);
        OS.ShellOpen(Folder);
    }
}
