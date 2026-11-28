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
        if (File.Exists(absPath))
        {
            // sniff the format: DDS (the forest's tree1.dds) and odd extensions (decalpd6.dc is a JPEG)
            Image? img = LoadImageAny(absPath);
            if (img != null && !img.IsEmpty())
            {
                if (img.IsCompressed()) img.Decompress();
                if (mipmaps && !img.HasMipmaps()) img.GenerateMipmaps();
                tex = ImageTexture.CreateFromImage(img);
                tex.ResourceName = Path.GetFileName(absPath);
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
            img = Image.CreateFromData(img.GetWidth(), img.GetHeight(), false, Image.Format.Rgba8, data);
            t = ImageTexture.CreateFromImage(img);
        }
        return MaskedCache[key] = t;
    }

    public static Image? LoadImageAny(string absPath)
    {
        if (!File.Exists(absPath)) return null;
        var bytes = File.ReadAllBytes(absPath);
        var img = new Image();
        Error err;
        if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) err = img.LoadJpgFromBuffer(bytes);
        else if (bytes.Length > 3 && bytes[0] == 0x89 && bytes[1] == (byte)'P') err = img.LoadPngFromBuffer(bytes);
        else if (bytes.Length > 2 && bytes[0] == (byte)'B' && bytes[1] == (byte)'M') err = img.LoadBmpFromBuffer(bytes);
        else if (bytes.Length > 4 && bytes[0] == (byte)'D' && bytes[1] == (byte)'D' && bytes[2] == (byte)'S') err = img.LoadDdsFromBuffer(bytes);
        else err = img.LoadTgaFromBuffer(bytes);
        if (err != Error.Ok || img.IsEmpty()) { GD.PushWarning($"Could not decode image {absPath}"); return null; }
        if (img.IsCompressed()) img.Decompress();
        return img;
    }

    public static void Clear() { Cache.Clear(); MaskedCache.Clear(); }
}
