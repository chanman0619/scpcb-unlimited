using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// A co-op player's look (user 2026-12-21: "a character customizer for coop only that lets them change their gender,
/// skin tone, dclass uniform colour"): the body (CB's Class-D, or CB's female clerk model), a skin tone and the
/// uniform's colour. Kept as "f;skin;uniform" ([coop] look), sent to the lobby, and drawn by PlayerAvatar.
/// The body's texture is CB's own, repainted: the uniform's orange (the clerk's white blouse and dark skirt) and the
/// skin, each keeping their shading.
/// </summary>
public readonly record struct CoopLook(bool Female, int Skin, int Uniform, int Face = 0)
{
    public static readonly (string name, Color c)[] Skins =
    {
        ("Default", Color.Color8(226, 170, 140)), ("Pale", Color.Color8(250, 222, 200)), ("Light", Color.Color8(236, 192, 160)), ("Medium", Color.Color8(204, 152, 112)),
        ("Tan", Color.Color8(170, 116, 78)), ("Brown", Color.Color8(124, 82, 54)), ("Dark", Color.Color8(80, 52, 36)),
    };
    public static readonly (string name, Color c)[] Uniforms =
    {
        ("Orange", Color.Color8(206, 122, 40)), ("Red", Color.Color8(170, 32, 28)), ("Yellow", Color.Color8(222, 190, 40)), ("Green", Color.Color8(70, 120, 50)),
        ("Blue", Color.Color8(46, 80, 150)), ("Grey", Color.Color8(130, 130, 128)), ("White", Color.Color8(226, 226, 222)), ("Black", Color.Color8(36, 36, 38)),
    };

    /// <summary>The male body's faces: CB's three Class-D textures (classd1-3).</summary>
    public static readonly string[] Faces = { "Bald", "Dreadlocks", "Goatee" };
    public static CoopLook Default => new(false, 0, 0, 0);
    public override string ToString() => $"{(Female ? 1 : 0)};{Skin};{Uniform};{Face}";
    public static CoopLook Parse(string? s)
    {
        var p = (s ?? "").Split(';');
        if (p.Length < 3 || !int.TryParse(p[1], out var sk) || !int.TryParse(p[2], out var u)) return Default;
        int f = p.Length > 3 && int.TryParse(p[3], out var fv) ? Mathf.Clamp(fv, 0, Faces.Length - 1) : 0;
        return new(p[0] == "1", Mathf.Clamp(sk, 0, Skins.Length - 1), Mathf.Clamp(u, 0, Uniforms.Length - 1), f);
    }

    public string ModelPath => Female ? "GFX\\npcs\\clerk.b3d" : "GFX\\npcs\\classd.b3d";
    public string TexturePath => Female ? "GFX\\npcs\\clerk_d1.jpg" : $"GFX\\npcs\\classd{Face + 1}.jpg";

    static readonly Dictionary<string, Texture2D> _cache = new();

    /// <summary>CB's texture for this body, repainted for this look (the same one when nothing changes); null if missing.</summary>
    public Texture2D? BodyTexture(int suit = 0)
    {
        bool hazmat = suit > 0; var baseTex = TextureCache.Load(GamePaths.Resolve(TexturePath));
        if (baseTex == null) return null;
        if (Skin == 0 && Uniform == 0 && !hazmat && !Female) return baseTex;   // (the clerk always: her blouse becomes the orange uniform)
        string key = ToString() + (suit == 1 ? ";hz" : suit == 2 ? ";iso" : "");
        if (_cache.TryGetValue(key, out var t) && GodotObject.IsInstanceValid(t)) return t;
        var img = baseTex.GetImage();
        if (img == null) return baseTex;
        img = (Image)img.Duplicate();
        if (img.IsCompressed()) img.Decompress();
        img.Convert(Image.Format.Rgb8);
        Repaint(img, suit);
        return _cache[key] = ImageTexture.CreateFromImage(img);
    }

    static float Lum(Color c) => 0.299f * c.R + 0.587f * c.G + 0.114f * c.B;

    /// <summary>What a pixel is: 1 uniform (the shirt / the blouse), 3 the clerk's skirt, 2 skin, 0 anything else
    /// (hair, shoes, buttons, eyes, background). Tuned on CB's two textures (1024 square).</summary>
    int Kind(Color c, int x, int y)
    {
        c.ToHsv(out float h, out float s, out float v);
        float hd = h * 360;
        bool warm = hd <= 40 || hd >= 340;
        if (!Female)
        {
            // classd1: the orange shirt and trousers are strongly saturated; the skin (head, arms, hands) a pale pink
            if (hd is >= 18 and <= 48 && s > 0.5f && v > 0.25f && (y < 460 || x < 420)) return 1;
            float vmin = Face == 0 ? 0.42f : 0.26f;   // the other two faces are darker, with hair (darker still)
            if (y > 440 && v > vmin && s <= (Face == 0 ? 0.5f : 0.62f) && (warm && s > 0.03f || Face == 0 && s <= 0.15f && x > 280)) return 2;
            return 0;
        }
        // clerk_d1: the white blouse (top band), the dark skirt (two pieces), and skin; the red-brown hair is more
        // saturated and stays as it is
        if (y < 400 && s < 0.16f && v > 0.45f) return 1;
        if (v is > 0.012f and < 0.32f && s < 0.35f && y is > 300 and < 580 && (x is > 340 and < 580 || x > 785)) return 3;
        if (warm && s is > 0.12f and <= 0.48f && (v > 0.3f || x < 300 && y > 680 && v > 0.15f)) return 2;
        return 0;
    }

    /// <summary>Skin under a hazmat suit (1, yellow) or a glove (2), by where it lies on the texture (1024 square);
    /// the head is left (the hood covers it).</summary>
    int HazPart(int x, int y) => Female
        ? (x < 300 && y > 700 ? 1 : x > 720 && y > 860 ? 1 : x > 250 && x < 520 && y > 860 ? 2 : 0)
        : (x < 280 && y > 880 ? 2 : y < 720 ? 1 : 0);

    void Repaint(Image img, int suit)
    {
        bool hazmat = suit > 0;
        int w = img.GetWidth(), hgt = img.GetHeight();
        float k = 1024f / w;
        // the reference shades: the average of each kind as CB painted it (the clerk's white blouse and dark skirt apart)
        var sum = new double[4]; var num = new int[4];
        var kinds = new byte[w * hgt];
        for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
            {
                var c = img.GetPixel(x, y);
                int kd = Kind(c, (int)(x * k), (int)(y * k));
                kinds[y * w + x] = (byte)kd;
                if (kd > 0) { sum[kd] += Lum(c); num[kd]++; }
            }
        float Ref(int kd, float dflt) => num[kd] > 0 ? (float)(sum[kd] / num[kd]) : dflt;
        float uRef = Ref(1, 0.5f), sRef = Ref(2, 0.6f), kRef = Ref(3, 0.15f);

        Color hz = suit == 2 ? Color.Color8(214, 224, 230) : Color.Color8(214, 178, 30);   // hazmat yellow; SCP-163's suits are white
        Color uni = hazmat ? hz : Uniform == 0 ? (Female ? Color.Color8(206, 122, 40) : default) : Uniforms[Uniform].c;
        Color? skin = Skin == 0 ? null : Skins[Skin].c;
        for (int y = 0; y < hgt; y++)
            for (int x = 0; x < w; x++)
            {
                int kd = kinds[y * w + x];
                if (kd == 0) continue;
                var c = img.GetPixel(x, y);
                if (kd is 1 or 3)
                {
                    if (uni == default) continue;
                    float r = kd == 3 ? 0.72f + 0.28f * Mathf.Min(Lum(c) / kRef, 2f) : Lum(c) / uRef;
                    img.SetPixel(x, y, new Color(Mathf.Clamp(uni.R * r, 0, 1), Mathf.Clamp(uni.G * r, 0, 1), Mathf.Clamp(uni.B * r, 0, 1)));
                }
                else if (hazmat && HazPart((int)(x * k), (int)(y * k)) is var hp && hp > 0)   // the suit covers arms and legs, gloves on the hands
                {
                    float r = Lum(c) / sRef;
                    var g = hp == 2 ? new Color(0.12f, 0.12f, 0.12f) : hz;
                    img.SetPixel(x, y, new Color(Mathf.Clamp(g.R * r, 0, 1), Mathf.Clamp(g.G * r, 0, 1), Mathf.Clamp(g.B * r, 0, 1)));
                }
                else if (skin is { } sc)
                {
                    float r = Lum(c) / sRef;
                    img.SetPixel(x, y, new Color(Mathf.Clamp(sc.R * r, 0, 1), Mathf.Clamp(sc.G * r, 0, 1), Mathf.Clamp(sc.B * r, 0, 1)));
                }
            }
    }
}
