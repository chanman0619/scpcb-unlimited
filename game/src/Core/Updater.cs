using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using HttpClient = System.Net.Http.HttpClient;

namespace ScpcbD.Core;

/// <summary>
/// The in-game updater (user 2026-12-19): asks GitHub for the latest release, and on request downloads its installer,
/// checks it against the SHA-256 digest GitHub publishes for the asset, runs it silently over this install (same Inno
/// AppId, per-user, saves in %APPDATA% are untouched) and quits so the files can be replaced. The installer relaunches
/// the game when it's given /RELAUNCH=1.
/// Work runs on the thread pool; the menu polls <see cref="State"/> and the other fields each frame.
/// Test hooks: --fakeversion=X.Y (pretend to be an older build), --updatecheck (print the check and quit),
/// --update-noinstall (download + verify, but don't run the installer).
/// </summary>
public static class Updater
{
    const string Repo = "chanman0619/scpcb-unlimited";
    const string ApiLatest = "https://api.github.com/repos/" + Repo + "/releases/latest";
    public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";

    public enum Phase { Idle, Checking, UpToDate, Available, Downloading, Verifying, Installing, Failed }

    static volatile Phase _state = Phase.Idle;
    public static Phase State => _state;
    /// <summary>What went wrong, for the Failed state.</summary>
    public static string Error { get; private set; } = "";
    public static string LatestVersion { get; private set; } = "";
    public static string Notes { get; private set; } = "";
    /// <summary>The Changelog.txt sections of every release newer than this build (newest first), from the latest
    /// release's tag; when up to date, this build's own section. Empty if it couldn't be fetched.</summary>
    public static string Changes { get; private set; } = "";
    /// <summary>How many versions <see cref="Changes"/> covers (more than one when updates were skipped).</summary>
    public static int ChangeVersions { get; private set; }
    public static string PageUrl { get; private set; } = ReleasesPage;
    public static long DownloadSize { get; private set; }
    static long _downloaded;
    public static long Downloaded => Interlocked.Read(ref _downloaded);
    static string _assetUrl = "", _digest = "", _assetName = "";
    static CancellationTokenSource? _cancel;
    static bool _checkedThisRun;

    /// <summary>This build's version: project.godot's application/config/version (kept equal to the installer's
    /// AppVersion by build-installer.ps1), or --fakeversion= for tests.</summary>
    public static string Current
    {
        get
        {
            var fake = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--fakeversion="));
            if (fake != null) return fake["--fakeversion=".Length..];
            return (string)ProjectSettings.GetSetting("application/config/version", "0.0");
        }
    }

    /// <summary>The installer can be run over this copy: an exported build that the installer put there (its
    /// uninstaller sits beside the exe). Otherwise the menu offers the release page instead.</summary>
    public static bool CanInstall
    {
        get
        {
            if (CmdArgs.All.Contains("--fakeinstall")) return true;   // screenshot test: the installed copy's buttons
            if (OS.HasFeature("editor")) return false;
            var dir = Path.GetDirectoryName(OS.GetExecutablePath())!;
            return Directory.EnumerateFiles(dir, "unins*.exe").Any();
        }
    }

    public static bool Busy => _state is Phase.Checking or Phase.Downloading or Phase.Verifying or Phase.Installing;

    static HttpClient NewClient()
    {
        var c = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("SCPCB-Unlimited-Updater/" + Current);
        return c;
    }

    /// <summary>The menu's check at startup: once per run, and only when the setting is on.</summary>
    public static void CheckOnStartup()
    {
        if (_checkedThisRun || !GameSettings.CheckUpdates) return;
        Check();
    }

    public static void Check()
    {
        if (Busy) return;
        _checkedThisRun = true;
        _state = Phase.Checking;
        Error = "";
        Task.Run(async () =>
        {
            try
            {
                using var http = NewClient();
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                using var req = new HttpRequestMessage(HttpMethod.Get, ApiLatest);
                req.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var resp = await http.SendAsync(req, cts.Token);
                if (!resp.IsSuccessStatusCode) throw new Exception($"GitHub answered {(int)resp.StatusCode} {resp.ReasonPhrase}");
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(cts.Token));
                var root = doc.RootElement;
                string tag = root.GetProperty("tag_name").GetString() ?? "";
                LatestVersion = tag.TrimStart('v', 'V');
                Notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
                PageUrl = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? ReleasesPage : ReleasesPage;
                _assetUrl = _digest = _assetName = ""; DownloadSize = 0;
                foreach (var a in root.GetProperty("assets").EnumerateArray())
                {
                    string name = a.GetProperty("name").GetString() ?? "";
                    if (!name.StartsWith("SCPCB-Unlimited-Setup-", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    _assetName = name;
                    _assetUrl = a.GetProperty("browser_download_url").GetString() ?? "";
                    DownloadSize = a.GetProperty("size").GetInt64();
                    _digest = a.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() ?? "" : "";
                    break;
                }
                bool newer = Newer(LatestVersion, Current);
                await FetchChanges(http, tag);
                GD.Print($"update: this {Current}, latest {LatestVersion} ({_assetName}, {DownloadSize / 1048576} MB, digest {(_digest == "" ? "none" : "yes")}) -> {(newer ? "available" : "up to date")}; changelog {Changes.Length} chars, {ChangeVersions} version(s)");
                _state = newer ? Phase.Available : Phase.UpToDate;
            }
            catch (Exception e) { Fail("Couldn't reach GitHub: " + Short(e)); }
        });
    }

    /// <summary>The release's Changelog.txt (raw file at its tag), cut down to the sections newer than this build.
    /// A failure leaves Changes empty: the menu falls back to the release notes.</summary>
    static async Task FetchChanges(HttpClient http, string tag)
    {
        Changes = ""; ChangeVersions = 0;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            string text = await http.GetStringAsync($"https://raw.githubusercontent.com/{Repo}/{Uri.EscapeDataString(tag)}/Changelog.txt", cts.Token);
            (Changes, ChangeVersions) = ChangesSince(text, Current);
        }
        catch (Exception e) { GD.PrintErr("update: no changelog: " + Short(e)); }
    }

    /// <summary>Changelog.txt in CB's layout: version sections headed "vX.Y (date)", separated by lines of dashes.
    /// Returns the sections newer than <paramref name="current"/>, or the first section if none is newer.</summary>
    public static (string text, int count) ChangesSince(string changelog, string current)
    {
        var sections = new System.Collections.Generic.List<(string ver, string body)>();
        System.Text.StringBuilder? cur = null; string ver = "";
        foreach (var raw in changelog.Replace("\r", "").Split('\n'))
        {
            var line = raw.TrimEnd();
            var m = System.Text.RegularExpressions.Regex.Match(line, @"^v(\d+(?:\.\d+)*)\s*\(");
            if (m.Success) { if (cur != null) sections.Add((ver, cur.ToString().Trim())); ver = m.Groups[1].Value; cur = new System.Text.StringBuilder(line + "\n"); continue; }
            if (cur == null) continue;
            if (line.Length >= 10 && line.Trim('-') == "") { sections.Add((ver, cur.ToString().Trim())); cur = null; continue; }
            cur.Append(line).Append('\n');
        }
        if (cur != null) sections.Add((ver, cur.ToString().Trim()));
        var pick = sections.Where(x => Newer(x.ver, current)).ToList();
        if (pick.Count == 0 && sections.Count > 0) return (sections[0].body, 0);
        return (string.Join("\n\n", pick.Select(x => x.body)), pick.Count);
    }

    /// <summary>Is version a later than b? Dotted numbers ("0.10" > "0.9"); anything unparseable is never newer.</summary>
    public static bool Newer(string a, string b)
    {
        static Version? P(string s) { s = s.Trim().TrimStart('v', 'V'); if (!s.Contains('.')) s += ".0"; return Version.TryParse(s, out var v) ? v : null; }
        var va = P(a); var vb = P(b);
        return va != null && vb != null && va > vb;
    }

    /// <summary>Download the installer, verify it, run it and quit the game (the tree is needed for the quit).</summary>
    public static void DownloadAndInstall(SceneTree tree)
    {
        if (_state != Phase.Available || _assetUrl == "") return;
        _state = Phase.Downloading;
        Interlocked.Exchange(ref _downloaded, 0);
        _cancel = new CancellationTokenSource();
        var token = _cancel.Token;
        Task.Run(async () =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "SCPCB-Unlimited-Update");
            string file = Path.Combine(dir, _assetName);
            try
            {
                Directory.CreateDirectory(dir);
                foreach (var old in Directory.EnumerateFiles(dir)) try { File.Delete(old); } catch { }
                using (var http = NewClient())
                using (var resp = await http.GetAsync(_assetUrl, HttpCompletionOption.ResponseHeadersRead, token))
                {
                    if (!resp.IsSuccessStatusCode) throw new Exception($"download failed: {(int)resp.StatusCode} {resp.ReasonPhrase}");
                    if (resp.Content.Headers.ContentLength is long len && len > 0) DownloadSize = len;
                    await using var src = await resp.Content.ReadAsStreamAsync(token);
                    await using var dst = new FileStream(file, FileMode.Create, System.IO.FileAccess.Write, FileShare.None, 1 << 16, true);
                    var buf = new byte[1 << 16];
                    int n;
                    while ((n = await src.ReadAsync(buf, token)) > 0)
                    {
                        await dst.WriteAsync(buf.AsMemory(0, n), token);
                        Interlocked.Add(ref _downloaded, n);
                    }
                }
                _state = Phase.Verifying;
                long size = new FileInfo(file).Length;
                if (DownloadSize > 0 && size != DownloadSize) throw new Exception($"the download is incomplete ({size} of {DownloadSize} bytes)");
                if (_digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                {
                    string want = _digest[7..].ToLowerInvariant();
                    string got;
                    await using (var fs = File.OpenRead(file)) got = Convert.ToHexString(await SHA256.HashDataAsync(fs, token)).ToLowerInvariant();
                    if (got != want) throw new Exception("the download doesn't match GitHub's checksum");
                    GD.Print("update: sha256 ok " + got);
                }
                else GD.Print("update: no digest published, size checked only");
                if (CmdArgs.All.Contains("--update-noinstall")) { GD.Print("update: verified " + file + " (--update-noinstall: not run)"); _state = Phase.Available; return; }
                _state = Phase.Installing;
                // /SILENT: a progress window only; the installer finds this install by its AppId and closes us if we
                // are somehow still open (/CLOSEAPPLICATIONS); /RELAUNCH=1 starts the new version when it's done
                var psi = new System.Diagnostics.ProcessStartInfo(file, "/SILENT /NORESTART /CLOSEAPPLICATIONS /RELAUNCH=1") { UseShellExecute = true };
                System.Diagnostics.Process.Start(psi);
                GD.Print("update: installer started, quitting");
                Callable.From(() => { GameSettings.Save(); FastExit.Quit(tree); }).CallDeferred();
            }
            catch (OperationCanceledException) { try { File.Delete(file); } catch { } _state = Phase.Available; GD.Print("update: download cancelled"); }
            catch (Exception e) { try { File.Delete(file); } catch { } Fail(Short(e)); }
        });
    }

    public static void Cancel() => _cancel?.Cancel();

    static void Fail(string msg) { Error = msg; _state = Phase.Failed; GD.PrintErr("update: " + msg); }

    static string Short(Exception e)
    {
        while (e.InnerException != null && e is HttpRequestException or AggregateException) e = e.InnerException;
        return e is TaskCanceledException ? "timed out" : e.Message;
    }

    /// <summary>The release notes as plain lines for the menu: markdown emphasis and code ticks dropped, headings and
    /// list bullets kept as text.</summary>
    public static string PlainNotes()
    {
        var s = Notes.Replace("\r", "").Replace("**", "").Replace("`", "").Replace("__", "");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\[([^\]]+)\]\([^)]+\)", "$1");   // [text](url) -> text
        s = System.Text.RegularExpressions.Regex.Replace(s, @"^#+\s*", "", System.Text.RegularExpressions.RegexOptions.Multiline);
        // the release page's title line and "Install:" paragraph are for the download page, not someone updating
        var paras = s.Split("\n\n").Select(p => p.Trim())
            .Where(p => p != "" && !p.StartsWith("Install:") && !p.StartsWith("SCP - Containment Breach Unlimited v"));
        return string.Join("\n\n", paras);
    }

    /// <summary>--updatecheck: run the check, print it and quit (test hook, no window needed).</summary>
    public static async void RunCheckAndQuit(SceneTree tree)
    {
        Check();
        while (Busy) await Task.Delay(100);
        GD.Print($"updatecheck: state={State} current={Current} latest={LatestVersion} canInstall={CanInstall} error={Error}");
        if (CmdArgs.All.Contains("--update-noinstall") && State == Phase.Available)
        {
            DownloadAndInstall(tree);
            long last = -1;
            while (Busy) { await Task.Delay(2000); if (Downloaded / 52428800 != last) { last = Downloaded / 52428800; GD.Print($"updatecheck: {State} {Downloaded / 1048576}/{DownloadSize / 1048576} MB"); } }
            GD.Print($"updatecheck: after download state={State} error={Error}");
        }
        Callable.From(() => tree.Quit()).CallDeferred();
    }
}
