using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// Signs and labels drawn once and kept as compressed pictures (user://texstore), not as a drawing surface each: a surface is ~0.9 MB for
/// the whole game, and a facility has over 600 of them (memory, 2026-12-28).
/// </summary>
public partial class LabelStore : Node
{
    const string Version = "1";   // (raise it when the plates' look changes)
    static string Title(string key, int w, int h) => $"label{Version}|{w}x{h}|{key}";

    public static Texture2D? Find(string key, int w, int h) 
    {
        if (TexStore.Off) return null; string t = Title(key, w, h); _used.Add(t);
        if (_ahead.Remove(t, out var a) && a.Result is { } had) return had;
        return TexStore.Named(t) is { } img ? ImageTexture.CreateFromImage(img) : null;
    }

    // the labels the last map had, read in on the other cores while this one's being worked out (load time)
    static readonly HashSet<string> _used = new(); static readonly Dictionary<string, System.Threading.Tasks.Task<ImageTexture?>> _ahead = new();
    const string List = "user://labelprefetch.txt";
    public static void Preload()
    {
        if (TexStore.Off || _ahead.Count > 0) return; TexStore.Init();
        try
        {
            var f = ProjectSettings.GlobalizePath(List); if (!System.IO.File.Exists(f)) return;
            foreach (var l in System.IO.File.ReadAllLines(f)) { var t = l.Replace("\\n", "\n"); if (!_ahead.ContainsKey(t)) _ahead[t] = System.Threading.Tasks.Task.Run(() => TexStore.Named(t) is { } img ? ImageTexture.CreateFromImage(img) : null); }
        }
        catch (Exception) { }
    }
    internal static void LoadDone()
    {
        _ahead.Clear(); if (_used.Count == 0) return;
        try { System.IO.File.WriteAllLines(ProjectSettings.GlobalizePath(List), System.Linq.Enumerable.Select(_used, t => t.Replace("\n", "\\n"))); } catch (Exception) { }
        _used.Clear();
    }

    sealed class Job { public SubViewport Vp = null!; public ImageTexture T = null!; public string Key = ""; public int Wait = 3; }
    readonly List<Job> _jobs = new(); static LabelStore? _me;

    /// <summary>A viewport that draws once: a texture that gets the picture a few frames on, when the viewport goes.</summary>
    public static Texture2D Take(string key, SubViewport vp)
    {
        if (TexStore.Off || DisplayServer.GetName() == "headless" || Engine.GetMainLoop() is not SceneTree tree) return vp.GetTexture();
        if (_me == null || !IsInstanceValid(_me)) { _me = new LabelStore { Name = "LabelStore", ProcessMode = ProcessModeEnum.Always }; tree.Root.CallDeferred(Node.MethodName.AddChild, _me); }
        var blank = Image.CreateEmpty(vp.Size.X, vp.Size.Y, false, Image.Format.L8); blank.Fill(new Color(0.2f, 0.2f, 0.2f));
        var t = ImageTexture.CreateFromImage(blank); blank.Dispose();
        _me._jobs.Add(new Job { Vp = vp, T = t, Key = Title(key, vp.Size.X, vp.Size.Y) }); return t;
    }

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: labels)");
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); int done = 0;
        for (int i = 0; i < _jobs.Count; i++)
        {
            var j = _jobs[i]; if (!IsInstanceValid(j.Vp)) { _jobs.RemoveAt(i--); continue; }
            if (!j.Vp.IsInsideTree() || --j.Wait > 0) continue;
            if (done++ > 0 && (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 250 > System.Diagnostics.Stopwatch.Frequency) break;   // ~4 ms a frame
            var img = j.Vp.GetTexture().GetImage(); _jobs.RemoveAt(i--); j.Vp.QueueFree(); if (img == null || img.IsEmpty()) continue;
            if (img.IsCompressed()) img.Decompress(); img.Convert(Image.Format.Rgba8); img.GenerateMipmaps(); j.T.SetImage(img);
            string key = j.Key; int w = img.GetWidth(), h = img.GetHeight(); var px = img.GetData(); img.Dispose(); var tex = j.T;
            System.Threading.Tasks.Task.Run(() => { var c = TexStore.Keep(key, px, w, h); if (c != null) Callable.From(() => { if (IsInstanceValid(tex)) tex.SetImage(c); }).CallDeferred(); });
        }
    }
}
