using System;
using System.Buffers.Binary;
using System.IO;
using Godot;

namespace ScpcbD.World;

/// <summary>
/// Textures block-compressed for the graphics card (BC7, a quarter of the memory; 2026-12-28), kept ready made in user://texstore: a
/// texture is decoded, given its mipmaps and compressed once per machine (in the background), and read straight from there ever after. The released game's
/// Godot has no block compressor (it's an editor module), so this has its own: BC7 mode 6, one line of colours a block and sixteen steps
/// along it, alpha included. --no-texstore: as it was before.
/// </summary>
public static class TexStore
{
    public static readonly bool Off = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--no-texstore") >= 0;
    const uint Magic = 0x32374342, Before = 0x31374342;   // "BC72"; "BC71": v0.27's, see Clear0
    static string? _dir;
    static string Dir { get { if (_dir == null) { var d = Array.Find(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--texstore=")) is { } t ? t[11..] : ProjectSettings.GlobalizePath("user://texstore"); Directory.CreateDirectory(d); _dir = d; } return _dir; } }
    /// <summary>On the main thread, before any worker asks.</summary>
    public static void Init() { if (!Off) try { _ = Dir; } catch (Exception e) { GD.PushWarning($"texstore: {e.Message}"); } }

    /// <summary>A file's place in the store: its name, its length and a sample of its bytes, so a changed picture is a new one.</summary>
    static string Place(string path, byte[] raw)
    {
        ulong h = 1469598103934665603UL; void Mix(byte b) => h = (h ^ b) * 1099511628211UL;
        foreach (char c in Path.GetFileName(path).ToLowerInvariant()) Mix((byte)c);
        if (TextureCache.IsMark(path)) Mix(2);   // (made again with their clear part recoloured: TextureCache.Clear)
        for (int i = 0; i < 4; i++) Mix((byte)(raw.Length >> i * 8));
        int step = Math.Max(1, raw.Length / 4096); for (int i = 0; i < raw.Length; i += step) Mix(raw[i]);
        return Path.Combine(Dir, $"{h:x16}.bc7");
    }

    /// <summary>A picture with mipmaps: compressed if it's in the store, else as it is (<paramref name="raw"/>) - then give the texture made of
    /// it to Later. <paramref name="decode"/> gives the picture from its bytes. Any thread.</summary>
    public static Image? Get(string path, byte[] bytes, Func<byte[], Image?> decode, out bool raw)
    {
        raw = false; string? file = null;
        if (!Off)
            try { file = Place(path, bytes); if (File.Exists(file) && Read(file) is { } had) return had; }
            catch (Exception) { file = null; }
        var img = decode(bytes);
        if (img == null || img.IsEmpty()) return img;
        if (!img.HasMipmaps()) img.GenerateMipmaps();
        raw = file != null && Fits(img); return img;
    }
    static bool Fits(Image img) => img.GetWidth() % 4 == 0 && img.GetHeight() % 4 == 0 && img.GetWidth() >= 64 && img.GetHeight() >= 64;   // (some drivers want whole blocks)

    /// <summary>A picture with mipmaps, compressed on the spot (any thread but the main one: a big one takes a good part of a second).</summary>
    public static Image Compressed(Image img)
    {
        if (Off || !Fits(img)) return img; int w = img.GetWidth(), h = img.GetHeight();
        if (!img.HasMipmaps()) img.GenerateMipmaps(); img.Convert(Image.Format.Rgba8); var d = Encode(img.GetData(), w, h); img.Dispose(); return Image.CreateFromData(w, h, true, Image.Format.BptcRgba, d);
    }

    // Pictures not in the store yet (the first game after an install): the game goes on with them as they are, while two quiet threads
    // compress them, put them there and swap them in.
    static readonly System.Collections.Concurrent.BlockingCollection<(string path, Func<byte[], Image?> decode, ImageTexture tex)> Queue = new(); static int _threads;
    public static void Later(string path, Func<byte[], Image?> decode, ImageTexture tex)
    {
        Queue.Add((path, decode, tex));
        while (_threads < 2 && System.Threading.Interlocked.Increment(ref _threads) <= 2)
            new System.Threading.Thread(Work) { IsBackground = true, Priority = System.Threading.ThreadPriority.Lowest, Name = "texstore" }.Start();
    }
    static void Work()
    {
        foreach (var (path, decode, tex) in Queue.GetConsumingEnumerable())
            try
            {
                var bytes = File.ReadAllBytes(path); var file = Place(path, bytes); Image? img = File.Exists(file) ? Read(file) : null;
                if (img == null)
                {
                    img = decode(bytes); if (img == null || img.IsEmpty()) continue; int w = img.GetWidth(), h = img.GetHeight();
                    if (!img.HasMipmaps()) img.GenerateMipmaps(); img.Convert(Image.Format.Rgba8); var d = Encode(img.GetData(), w, h); img.Dispose(); Write(file, d, w, h); img = Image.CreateFromData(w, h, true, Image.Format.BptcRgba, d);
                }
                Callable.From(() => { if (GodotObject.IsInstanceValid(tex)) tex.SetImage(img); img.Dispose(); }).CallDeferred();
            }
            catch (Exception) { }
    }
    public static int Waiting => Queue.Count;

    /// <summary>--fill-textures: every picture the world is made with, compressed now, on all the processor's cores; the installer's last step
    /// (user 2026-12-29), so the first game starts like any other. What's there already is left. False when something couldn't be written.</summary>
    public static bool FillAll()
    {
        if (Off) return true; Init(); var sw = System.Diagnostics.Stopwatch.StartNew(); var files = new System.Collections.Generic.List<string>();
        void Add(string dir, SearchOption deep) { if (Directory.Exists(dir)) foreach (var f in Directory.EnumerateFiles(dir, "*", deep)) if (Picture(f)) files.Add(f); }
        Add(ScpcbD.Core.GamePaths.Res("res://assets/annex"), SearchOption.AllDirectories); Add(ScpcbD.Core.GamePaths.Resolve("GFX"), SearchOption.TopDirectoryOnly);
        foreach (var d in new[] { "map", "items", "npcs", "screens", "895pics" }) Add(ScpcbD.Core.GamePaths.Resolve("GFX\\" + d), SearchOption.AllDirectories);
        int made = 0, had = 0, plain = 0, failed = 0;
        System.Threading.Tasks.Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(files, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering), path =>
        {
            try
            {
                var bytes = File.ReadAllBytes(path); var file = Place(path, bytes); if (File.Exists(file)) { System.Threading.Interlocked.Increment(ref had); return; }
                var img = TextureCache.LoadImageAny(path); if (img == null || img.IsEmpty() || !Fits(img)) { img?.Dispose(); System.Threading.Interlocked.Increment(ref plain); return; }
                int w = img.GetWidth(), h = img.GetHeight(); if (!img.HasMipmaps()) img.GenerateMipmaps(); img.Convert(Image.Format.Rgba8); var px = img.GetData(); img.Dispose();
                Write(file, Encode(px, w, h), w, h); if (File.Exists(file)) System.Threading.Interlocked.Increment(ref made); else System.Threading.Interlocked.Increment(ref failed);
            }
            catch (Exception) { System.Threading.Interlocked.Increment(ref failed); }
        });
        GD.Print($"fill-textures: {files.Count} pictures, {made} compressed, {had} there already, {plain} left as they are, {failed} failed, {sw.Elapsed.TotalSeconds:0.0} s"); return failed == 0;
    }
    static bool Picture(string f) => Path.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tga" or ".dds" or ".dc";

    static string NamedPlace(string name) { ulong h = 1469598103934665603UL; foreach (char c in name) h = (h ^ c) * 1099511628211UL; return Path.Combine(Dir, $"n{h:x16}.bc7"); }
    /// <summary>A picture the game drew itself and put here under a name (LabelStore).</summary>
    public static Image? Named(string name)
    {
        try { var f = NamedPlace(name); return File.Exists(f) ? Read(f) : null; } catch (Exception) { return null; }
    }
    /// <summary>Puts one here (RGBA with mipmaps); gives it back compressed. Any thread.</summary>
    public static Image? Keep(string name, byte[] px, int w, int h) { if (w % 4 != 0 || h % 4 != 0) return null; var d = Encode(px, w, h); Write(NamedPlace(name), d, w, h); return Image.CreateFromData(w, h, true, Image.Format.BptcRgba, d); }

    static Image? Read(string file)
    {
        var b = File.ReadAllBytes(file); if (b.Length <= 16 || BinaryPrimitives.ReadUInt32LittleEndian(b) is var m && m != Magic && m != Before) return null;
        int w = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(4)), h = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(8));
        if (b.Length - 16 != Size(w, h)) return null;
        if (m == Before) { for (int i = 16; i < b.Length; i += 16) Clear0(b.AsSpan(i, 16)); Write(file, b.AsSpan(16).ToArray(), w, h); }
        return Image.CreateFromData(w, h, true, Image.Format.BptcRgba, b.AsSpan(16).ToArray());
    }
    /// <summary>v0.27 stored clear white as white at 1/255 (the ends' shared last bit suits the colour better set), which showed: SCP-106's
    /// pit had the corner of its square on the floor, a grey arrow (user 2026-12-28). As Quant does it now: an end that's as good as clear is clear.</summary>
    static void Clear0(Span<byte> o)
    {
        ulong l = BinaryPrimitives.ReadUInt64LittleEndian(o);
        if ((l >> 49 & 127) == 0) BinaryPrimitives.WriteUInt64LittleEndian(o, l & ~(1UL << 63));
        if ((l >> 56 & 127) == 0) o[8] &= 0xFE;
    }
    static void Write(string file, byte[] data, int w, int h)
    {
        try
        {
            var o = new byte[16 + data.Length];
            BinaryPrimitives.WriteUInt32LittleEndian(o, Magic); BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(4), w); BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(8), h); data.CopyTo(o, 16);
            var tmp = file + "." + System.Environment.ProcessId + "_" + System.Environment.CurrentManagedThreadId; File.WriteAllBytes(tmp, o); File.Move(tmp, file, true);   // (whole or not at all: two games may run)
        }
        catch (Exception) { }   // (disk full, or another game writing it: made again next time)
    }

    static int Size(int w, int h) { int n = 0; while (true) { n += (w + 3) / 4 * ((h + 3) / 4) * 16; if (w == 1 && h == 1) return n; w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); } }

    internal static byte[] Encode(byte[] px, int w, int h)
    {
        var o = new byte[Size(w, h)]; int src = 0, dst = 0;
        Span<float> b = stackalloc float[64];
        while (true)
        {
            for (int by = 0; by < h; by += 4)
                for (int bx = 0; bx < w; bx += 4)
                {
                    for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++)
                        { int s = src + (Math.Min(by + y, h - 1) * w + Math.Min(bx + x, w - 1)) * 4, d = (y * 4 + x) * 4; b[d] = px[s]; b[d + 1] = px[s + 1]; b[d + 2] = px[s + 2]; b[d + 3] = px[s + 3]; }
                    Block(b, o.AsSpan(dst, 16)); dst += 16;
                }
            src += w * h * 4; if (w == 1 && h == 1) return o;
            w = Math.Max(1, w / 2); h = Math.Max(1, h / 2);
        }
    }

    static readonly int[] W4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

    static void Block(ReadOnlySpan<float> p, Span<byte> o)
    {
        Span<float> m = stackalloc float[4], ax = stackalloc float[4], t = stackalloc float[4], e0 = stackalloc float[4], e1 = stackalloc float[4]; Span<float> cv = stackalloc float[16];
        m.Clear(); cv.Clear(); bool solid = true;
        for (int i = 0; i < 64; i += 4) { for (int c = 0; c < 4; c++) m[c] += p[i + c] / 16; if (p[i + 3] < 255) solid = false; }
        for (int i = 0; i < 64; i += 4) for (int a = 0; a < 4; a++) for (int c = a; c < 4; c++) cv[a * 4 + c] += (p[i + a] - m[a]) * (p[i + c] - m[c]);
        for (int a = 1; a < 4; a++) for (int c = 0; c < a; c++) cv[a * 4 + c] = cv[c * 4 + a];
        int big = 0; for (int c = 1; c < 4; c++) if (cv[c * 5] > cv[big * 5]) big = c;
        for (int c = 0; c < 4; c++) ax[c] = cv[big * 4 + c];
        for (int k = 0; k < 5; k++)
        {
            float top = 0; for (int a = 0; a < 4; a++) { t[a] = 0; for (int c = 0; c < 4; c++) t[a] += cv[a * 4 + c] * ax[c]; top = MathF.Max(top, MathF.Abs(t[a])); }
            if (top < 1e-6f) break; for (int a = 0; a < 4; a++) ax[a] = t[a] / top;
        }
        float len = 0; for (int c = 0; c < 4; c++) len += ax[c] * ax[c]; len = MathF.Sqrt(len); if (len > 1e-9f) for (int c = 0; c < 4; c++) ax[c] /= len;
        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < 64; i += 4) { float d = 0; for (int c = 0; c < 4; c++) d += (p[i + c] - m[c]) * ax[c]; lo = MathF.Min(lo, d); hi = MathF.Max(hi, d); }
        for (int c = 0; c < 4; c++) { e0[c] = m[c] + ax[c] * lo; e1[c] = m[c] + ax[c] * hi; }
        Span<int> q = stackalloc int[10], bq = stackalloc int[10], ix = stackalloc int[16], bix = stackalloc int[16]; float best = float.MaxValue;
        for (int pass = 0; pass < 3; pass++)
        {
            Quant(e0, solid, q, 0); Quant(e1, solid, q, 5);
            float err = Index(p, q, ix);
            if (err < best) { best = err; q.CopyTo(bq); ix.CopyTo(bix); } else if (pass > 0) break;
            if (best < 8 || pass == 2) break;
            // the two ends that fit those steps best (least squares)
            float aa = 0, bb = 0, ab = 0; Span<float> pa = t, pb = m; pa.Clear(); pb.Clear();
            for (int i = 0; i < 16; i++) { float wb = W4[ix[i]] / 64f, wa = 1 - wb; aa += wa * wa; bb += wb * wb; ab += wa * wb; for (int c = 0; c < 4; c++) { pa[c] += wa * p[i * 4 + c]; pb[c] += wb * p[i * 4 + c]; } }
            float det = aa * bb - ab * ab; if (MathF.Abs(det) < 1e-4f) break;
            for (int c = 0; c < 4; c++) { e0[c] = (pa[c] * bb - pb[c] * ab) / det; e1[c] = (pb[c] * aa - pa[c] * ab) / det; }
        }
        if (bix[0] >= 8) { for (int c = 0; c < 5; c++) (bq[c], bq[c + 5]) = (bq[c + 5], bq[c]); for (int i = 0; i < 16; i++) bix[i] = 15 - bix[i]; }
        ulong l = 64, u = 0; int at = 7; for (int c = 0; c < 4; c++) { l |= (ulong)bq[c] << at; at += 7; l |= (ulong)bq[c + 5] << at; at += 7; }
        l |= (ulong)bq[4] << 63; u = (ulong)bq[9]; at = 1; u |= (ulong)bix[0] << at; at += 3; for (int i = 1; i < 16; i++) { u |= (ulong)bix[i] << at; at += 4; }
        BinaryPrimitives.WriteUInt64LittleEndian(o, l); BinaryPrimitives.WriteUInt64LittleEndian(o[8..], u);
    }

    /// <summary>An end as four 7-bit values and the shared last bit that suits them best (opaque: always 1, so alpha is a full 255).</summary>
    static void Quant(ReadOnlySpan<float> e, bool solid, Span<int> q, int at)
    {
        float best = float.MaxValue; Span<int> v = stackalloc int[4];
        for (int bit = solid ? 1 : 0; bit < 2; bit++)
        {
            float err = 0; for (int c = 0; c < 4; c++) { v[c] = Math.Clamp((int)MathF.Round((e[c] - bit) / 2), 0, 127); float d = v[c] * 2 + bit - Math.Clamp(e[c], 0, 255); err += d * d; }
            if (err < best) { best = err; for (int c = 0; c < 4; c++) q[at + c] = v[c]; q[at + 4] = bit; }
        }
        if (solid) q[at + 3] = 127; else if (q[at + 3] == 0) q[at + 4] = 0;   // (clear is clear: Clear0)
    }

    static float Index(ReadOnlySpan<float> p, ReadOnlySpan<int> q, Span<int> ix)
    {
        Span<float> pal = stackalloc float[64]; Span<float> d = stackalloc float[4]; float dd = 0;
        for (int c = 0; c < 4; c++)
        {
            int a = q[c] * 2 + q[4], b = q[c + 5] * 2 + q[9]; d[c] = b - a; dd += d[c] * d[c];
            for (int k = 0; k < 16; k++) pal[k * 4 + c] = ((64 - W4[k]) * a + W4[k] * b + 32) >> 6;
        }
        float tot = 0;
        for (int i = 0; i < 16; i++)
        {
            int g = 0; if (dd > 0) { float s = 0; for (int c = 0; c < 4; c++) s += (p[i * 4 + c] - pal[c]) * d[c]; g = Math.Clamp((int)MathF.Round(s / dd * 15), 0, 15); }
            float bestE = float.MaxValue; int bk = g;
            for (int k = Math.Max(0, g - 1); k <= Math.Min(15, g + 1); k++) { float e = 0; for (int c = 0; c < 4; c++) { float x = p[i * 4 + c] - pal[k * 4 + c]; e += x * x; } if (e < bestE) { bestE = e; bk = k; } }
            ix[i] = bk; tot += bestE;
        }
        return tot;
    }
}
