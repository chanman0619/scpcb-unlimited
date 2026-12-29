using System.Collections.Generic;
using System.IO;
using Godot;

namespace ScpcbD.World;

/// <summary>Loads original-game textures from disk at runtime, cached by absolute path.</summary>
public static class TextureCache
{
    static readonly Dictionary<string, Texture2D?> Cache = new(System.StringComparer.OrdinalIgnoreCase);
    static ImageTexture? _white;

    public static Texture2D White
    {
        get
        {
            if (_white == null)
            {
                var img = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
                img.Fill(Colors.White);
                _white = ImageTexture.CreateFromImage(img);
            }
            return _white;
        }
    }

    /// <summary>Returns null when the file is missing or unreadable (LoadTexture returning 0 in CB).</summary>
    /// <summary>Textures the SCP annex makes at runtime (inventory icons): paths containing "annexgen:name".</summary>
    public static System.Func<string, Texture2D?>? Procedural;

    public static Texture2D? Load(string absPath, bool mipmaps = true)
    {
        int ag = absPath.IndexOf("annexgen:", System.StringComparison.Ordinal);
        if (ag >= 0) return Procedural?.Invoke(absPath[(ag + 9)..]);
        if (Cache.TryGetValue(absPath, out var t)) return t;
        Texture2D? tex = null;
        if (mipmaps) Used.Add(absPath);
        if (File.Exists(absPath))
        {
            // sniff the format: DDS (the forest's tree1.dds) and odd extensions (decalpd6.dc is a JPEG)
            using var __lp = ScpcbD.Core.LoadProf.T("Tex.Load");
            if (mipmaps && (TakePrefetched(absPath, out var ready) || (ready = LoadStored(absPath)) != null))
            {
                ready!.ResourceName = Path.GetFileName(absPath); NetAssets.Tag(ready, "t:" + absPath); return Cache[absPath] = ready;
            }
            Image? img = LoadImageAny(absPath);
            if (img != null && !img.IsEmpty())
            {
                if (mipmaps && !img.HasMipmaps()) img.GenerateMipmaps();
                tex = ImageTexture.CreateFromImage(img);
                tex.ResourceName = Path.GetFileName(absPath);
                NetAssets.Tag(tex, "t:" + absPath);
                img.Dispose();   // (now, not whenever .NET next cleans up: megabytes each, and it only sees a few bytes; 2026-12-27)
            }
            else GD.PushWarning($"Could not decode texture {absPath}");
        }
        Cache[absPath] = tex;
        return tex;
    }

    static readonly Dictionary<string, Texture2D?> MaskedCache = new(System.StringComparer.OrdinalIgnoreCase);

    /// <summary>LoadImage + MaskImage for 2D HUD images: pixels exactly matching the mask colour
    /// become transparent (Blitz default mask is black; CB items use magenta 255,0,255).
    /// Sniffs the format, since some CB images have odd extensions (bn.it, dh.s).</summary>
    public static Texture2D? LoadMasked(string absPath, byte mr = 0, byte mg = 0, byte mb = 0)
    {
        int ag = absPath.IndexOf("annexgen:", System.StringComparison.Ordinal);
        if (ag >= 0) return Procedural?.Invoke(absPath[(ag + 9)..]);
        string key = $"{absPath}|{mr},{mg},{mb}";
        if (MaskedCache.TryGetValue(key, out var t)) return t;
        var img = LoadImageAny(absPath);
        if (img != null)
        {
            img.Convert(Image.Format.Rgba8);
            var data = img.GetData();
            for (int i = 0; i < data.Length; i += 4)
                if (data[i] == mr && data[i + 1] == mg && data[i + 2] == mb) data[i] = data[i + 1] = data[i + 2] = data[i + 3] = 0;
            var masked = Image.CreateFromData(img.GetWidth(), img.GetHeight(), false, Image.Format.Rgba8, data); img.Dispose();
            t = ImageTexture.CreateFromImage(masked); masked.Dispose();
            NetAssets.Tag(t, $"tm:{absPath}|{mr},{mg},{mb}");
        }
        return MaskedCache[key] = t;
    }

    /// <summary>A texture for the world, with its mipmaps, compressed for the graphics card (TexStore).</summary>
    static ImageTexture? LoadStored(string absPath)
    {
        if (!File.Exists(absPath)) return null; Image? Dec(byte[] b) => Decode(b, absPath);
        var t = Up(TexStore.Get(absPath, File.ReadAllBytes(absPath), Dec, out bool raw), true); if (raw && t != null) TexStore.Later(absPath, Dec, t); return t;
    }

    public static Image? LoadImageAny(string absPath) => File.Exists(absPath) ? Decode(File.ReadAllBytes(absPath), absPath) : null;

    /// <summary>A stain on the floor (Decals): SCP-106's, blood. The pictures are white wherever they're clear.</summary>
    internal static bool IsMark(string path) => Path.GetFileName(path) is var n && n.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)
        && (n.StartsWith("decal", System.StringComparison.OrdinalIgnoreCase) || n.StartsWith("blooddrop", System.StringComparison.OrdinalIgnoreCase));

    /// <summary>The clear part in the mark's own colour: the smaller sizes and the compression mix neighbours, and the white came through as
    /// light boxes round SCP-106's stains (user 2026-12-28).</summary>
    static Image Clear(Image img)
    {
        img.Convert(Image.Format.Rgba8); int w = img.GetWidth(), h = img.GetHeight(); var d = img.GetData(); long r = 0, g = 0, b = 0, t = 0;
        for (int i = 0; i < d.Length; i += 4) { int a = d[i + 3]; r += d[i] * a; g += d[i + 1] * a; b += d[i + 2] * a; t += a; }
        if (t == 0) return img;
        for (int i = 0; i < d.Length; i += 4) if (d[i + 3] < 8) { d[i] = (byte)(r / t); d[i + 1] = (byte)(g / t); d[i + 2] = (byte)(b / t); }
        var o = Image.CreateFromData(w, h, false, Image.Format.Rgba8, d); img.Dispose(); return o;
    }

    static Image? Decode(byte[] bytes, string absPath)
    {
        var img = new Image();
        Error err;
        if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) err = img.LoadJpgFromBuffer(bytes);
        else if (bytes.Length > 3 && bytes[0] == 0x89 && bytes[1] == (byte)'P') err = img.LoadPngFromBuffer(bytes);
        else if (bytes.Length > 2 && bytes[0] == (byte)'B' && bytes[1] == (byte)'M') err = img.LoadBmpFromBuffer(bytes);
        else if (bytes.Length > 4 && bytes[0] == (byte)'D' && bytes[1] == (byte)'D' && bytes[2] == (byte)'S') err = img.LoadDdsFromBuffer(bytes);
        else err = img.LoadTgaFromBuffer(bytes);
        if (err != Error.Ok || img.IsEmpty()) { GD.PushWarning($"Could not decode image {absPath}"); return null; }
        if (img.IsCompressed()) img.Decompress();
        return IsMark(absPath) ? Clear(img) : img;
    }

    /// <summary>
    /// Load for many textures at once: decoding and mipmaps on worker threads, the textures made on this
    /// one. The rooms' textures went through Load one by one, about 1.4 s of every map load.
    /// </summary>
    public static void Preload(IEnumerable<string> absPaths, bool mipmaps = true)
    {
        var todo = new List<string>();
        var seen = new HashSet<string>();
        foreach (var p in absPaths)
            if (!p.Contains("annexgen:") && !Cache.ContainsKey(p) && seen.Add(p) && File.Exists(p)) todo.Add(p);
        var made = new ImageTexture?[todo.Count];
        var pre = new System.Threading.Tasks.Task<ImageTexture?>?[todo.Count];
        for (int i = 0; i < todo.Count; i++) if (mipmaps) { Used.Add(todo[i]); if (Pending.Remove(todo[i], out var task)) pre[i] = task; }
        System.Threading.Tasks.Parallel.For(0, todo.Count, i =>
        {
            if (pre[i] is { } task) try { made[i] = task.Result; } catch { }
            made[i] ??= (mipmaps ? LoadStored(todo[i]) : Up(LoadImageAny(todo[i]), false));
        });
        for (int i = 0; i < todo.Count; i++)
        {
            if (made[i] is not { } tex) continue; // Load will retry and warn
            tex.ResourceName = Path.GetFileName(todo[i]);
            NetAssets.Tag(tex, "t:" + todo[i]);
            Cache[todo[i]] = tex;
        }
    }

    /// <summary>For the memory report: what the caches hold that isn't compressed.</summary>
    internal static string Census()
    {
        var by = new Dictionary<string, (int n, double mb)>(); var big = new List<(double mb, string n)>();
        foreach (var c in new[] { Cache, MaskedCache }) foreach (var (k, t) in c)
            if (t is ImageTexture it && GodotObject.IsInstanceValid(it))
            {
                var f = it.GetFormat(); double mb = (double)it.GetWidth() * it.GetHeight() * (f == Image.Format.BptcRgba ? 1 : 4) * (c == Cache ? 1.33 : 1) / 1048576; var o = by.GetValueOrDefault((c == Cache ? "" : "masked ") + f);
                by[(c == Cache ? "" : "masked ") + f] = (o.n + 1, o.mb + mb); if (f != Image.Format.BptcRgba) big.Add((mb, $"{Path.GetFileName(k)} {it.GetWidth()}x{it.GetHeight()}"));
            }
        big.Sort((a, b) => b.mb.CompareTo(a.mb)); var s = ""; foreach (var (k, o) in by) s += $"{k} {o.n} = {o.mb:0} MB; "; for (int i = 0; i < 12 && i < big.Count; i++) s += $"{big[i].n} {big[i].mb:0.0}, ";
        return s;
    }

    public static void Clear() { Cache.Clear(); MaskedCache.Clear(); }

    // ---------------------------------------------------------------- prefetch (load time, 2026-12-15)
    // Decoding + mipmapping the ~300 textures a game uses took ~1.7 s of the load on the main thread. The paths a load
    // used are kept in user://texprefetch.txt; the next run decodes them on worker threads from the main menu on (or
    // from the start of a direct --seed load), so the load itself only makes the textures.

    static readonly Dictionary<string, System.Threading.Tasks.Task<ImageTexture?>> Pending = new(System.StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> Used = new(System.StringComparer.OrdinalIgnoreCase);
    static bool _prefetchStarted;
    const string PrefetchList = "user://texprefetch.txt";

    /// <summary>Starts decoding last run's textures in the background (once per run; --no-texprefetch turns it off).</summary>
    public static void StartPrefetch()
    {
        if (_prefetchStarted || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--no-texprefetch") >= 0) return;
        _prefetchStarted = true; TexStore.Init();
        var list = ProjectSettings.GlobalizePath(PrefetchList);
        if (!File.Exists(list)) return;
        string[] lines;
        try { lines = File.ReadAllLines(list); } catch (System.Exception) { return; }   // another copy of the game is writing it: only a head start is lost
        foreach (var line in lines)
        {
            var p = line.Trim();
            if (p.Length == 0 || Cache.ContainsKey(p) || Pending.ContainsKey(p) || !File.Exists(p)) continue;
            Pending[p] = System.Threading.Tasks.Task.Run(() =>
            {
                return LoadStored(p);
            });
        }
    }

    /// <summary>A picture as a texture, on whatever thread this is (the engine puts it on the graphics card from there).</summary>
    static ImageTexture? Up(Image? img, bool mipmaps)
    {
        if (img == null || img.IsEmpty()) return null;
        if (mipmaps && !img.HasMipmaps()) img.GenerateMipmaps();
        var t = ImageTexture.CreateFromImage(img); img.Dispose(); return t;
    }

    static bool TakePrefetched(string absPath, out ImageTexture? img)
    {
        img = null;
        if (!Pending.Remove(absPath, out var task)) return false;
        try { img = task.Result; } catch { return false; }
        return img != null;
    }

    /// <summary>At most this many paths are kept: this run's first, then the last runs' (2026-12-19: the list only ever
    /// grew, ~2,800 paths over every seed played, and each one is decoded and held in memory on every launch).</summary>
    const int PrefetchMax = 900;

    /// <summary>Saves the prefetch list (called when a load finishes): the textures this load used, then the ones last
    /// runs used, up to PrefetchMax. Decodes this load never asked for are dropped.</summary>
    public static void SavePrefetchList()
    {
        // the images go as their tasks finish (left to .NET they stayed for the whole game: up to half a gigabyte; 2026-12-27)
        foreach (var task in Pending.Values) task.ContinueWith(t => { if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) t.Result?.Dispose(); });
        Pending.Clear();
        if (Used.Count == 0) return;
        try
        {
            var list = ProjectSettings.GlobalizePath(PrefetchList);
            var keep = new List<string>();
            var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var u in Used) if (seen.Add(u)) keep.Add(u);
            if (File.Exists(list))
                foreach (var l in File.ReadAllLines(list))
                {
                    if (keep.Count >= PrefetchMax) break;
                    var p = l.Trim();
                    if (p.Length > 0 && seen.Add(p) && File.Exists(p)) keep.Add(p);
                }
            if (keep.Count > PrefetchMax) keep.RemoveRange(PrefetchMax, keep.Count - PrefetchMax);
            File.WriteAllLines(list, keep);
        }
        catch (System.Exception e) { GD.PushWarning($"texprefetch list not saved: {e.Message}"); }
    }
}
