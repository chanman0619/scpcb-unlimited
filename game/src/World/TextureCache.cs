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
    public static Texture2D? Load(string absPath, bool mipmaps = true)
    {
        if (Cache.TryGetValue(absPath, out var t)) return t;
        Texture2D? tex = null;
        if (File.Exists(absPath))
        {
            var img = Image.LoadFromFile(absPath);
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

    public static void Clear() => Cache.Clear();
}
