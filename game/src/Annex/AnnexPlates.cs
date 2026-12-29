using System.Collections.Generic;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>
/// Wall plates in CB's sign style (GFX/map/miscsigns*.jpg): bold condensed lettering on a plate
/// with a border and screws. Rendered once per text/style in an off-screen viewport.
/// Styles: black (yellow lettering, CB's commonest), caution (black on yellow), danger (white on
/// red), hazard (black plate in a yellow/black striped border), white (office), steel (engraved
/// equipment labels).
/// </summary>
public static class AnnexPlates
{
    public enum Style { Black, Caution, Danger, Hazard, White, Steel }

    static readonly Dictionary<string, (Texture2D tex, float aspect)> Cache = new();
    static Font? _font;

    static Font PlateFont => _font ??= new SystemFont
    {
        FontNames = new[] { "Impact", "Haettenschweiler", "Arial Black", "Arial Narrow", "Arial" },
        FontWeight = 800, Antialiasing = TextServer.FontAntialiasing.Gray,
    };

    static (Color bg, Color fg, Color border) Colors(Style s) => s switch
    {
        Style.Caution => (new Color(0.96f, 0.78f, 0.08f), new Color(0.06f, 0.06f, 0.06f), new Color(0.06f, 0.06f, 0.06f)),
        Style.Danger => (new Color(0.62f, 0.07f, 0.06f), new Color(0.97f, 0.95f, 0.92f), new Color(0.97f, 0.95f, 0.92f)),
        Style.White => (new Color(0.92f, 0.91f, 0.88f), new Color(0.1f, 0.1f, 0.1f), new Color(0.25f, 0.25f, 0.25f)),
        Style.Steel => (new Color(0.55f, 0.57f, 0.58f), new Color(0.08f, 0.08f, 0.09f), new Color(0.32f, 0.33f, 0.35f)),
        _ => (new Color(0.07f, 0.07f, 0.07f), new Color(0.98f, 0.8f, 0.12f), new Color(0.98f, 0.8f, 0.12f)),
    };

    /// <summary>The plate texture and its width/height ratio. Lines are split on '\n'.</summary>
    public static (Texture2D tex, float aspect) Get(string text, Style style)
    {
        string key = style + "|" + text;
        if (Cache.TryGetValue(key, out var c)) return c;
        var lines = text.Split('\n');
        const int W = 512, pad = 34;
        var font = PlateFont;
        // the biggest size at which the longest line fits
        int size = 120;
        foreach (var l in lines)
        {
            // (halving the range, not two points at a time: up to 53 measurings a line, for every plate in the facility; load time 2026-12-24)
            bool Fits(int s) => font.GetStringSize(l, HorizontalAlignment.Left, -1, s).X <= W - pad * 2;
            if (size <= 14 || Fits(size)) continue;
            int lo = 14, hi = size;   // hi doesn't fit; lo does, or is as small as it goes
            while (hi - lo > 2) { int mid = lo + (hi - lo) / 4 * 2; if (Fits(mid)) lo = mid; else hi = mid; }
            size = lo;
        }
        int lineH = (int)(size * 1.08f);
        int H = (Mathf.Max(lineH * lines.Length + pad * 2 - 10, 90) + 3) / 4 * 4;
        if (LabelStore.Find(key, W, H) is { } done) return Cache[key] = (done, (float)W / H);
        var (bg, fg, border) = Colors(style);

        var vp = new SubViewport { Size = new Vector2I(W, H), TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Once, Disable3D = true };
        var root = new Control { Size = new Vector2(W, H) };
        vp.AddChild(root);
        if (style == Style.Hazard)
        {
            var stripes = new TextureRect { Texture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("hazard.png")), StretchMode = TextureRect.StretchModeEnum.Tile, Size = new Vector2(W, H), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
            stripes.Scale = Vector2.One; root.AddChild(stripes);
            var inner = new ColorRect { Color = bg, Position = new Vector2(18, 18), Size = new Vector2(W - 36, H - 36) };
            root.AddChild(inner);
        }
        else
        {
            var panel = new Panel { Size = new Vector2(W, H) };
            var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border, CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10 };
            sb.SetBorderWidthAll(style == Style.Steel ? 3 : 6);
            sb.SetExpandMarginAll(-8);
            panel.AddThemeStyleboxOverride("panel", sb);
            root.AddChild(panel);
            // screws in the corners
            foreach (var p in new[] { new Vector2(16, 16), new Vector2(W - 16, 16), new Vector2(16, H - 16), new Vector2(W - 16, H - 16) })
            {
                var screw = new Panel { Position = p - new Vector2(5, 5), Size = new Vector2(10, 10) };
                var ss = new StyleBoxFlat { BgColor = new Color(0.55f, 0.55f, 0.55f), CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5, BorderColor = new Color(0.2f, 0.2f, 0.2f) };
                ss.SetBorderWidthAll(1);
                screw.AddThemeStyleboxOverride("panel", ss);
                root.AddChild(screw);
            }
        }
        var label = new Label
        {
            Text = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Size = new Vector2(W, H), Position = Vector2.Zero,
        };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", fg);
        label.AddThemeConstantOverride("line_spacing", -(int)(size * 0.12f));
        if (style == Style.Steel) { label.AddThemeColorOverride("font_shadow_color", new Color(1, 1, 1, 0.35f)); label.AddThemeConstantOverride("shadow_offset_y", 2); }
        root.AddChild(label);
        // a little grime over everything
        var grime = new TextureRect { Texture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("paint.png")), Size = new Vector2(W, H), StretchMode = TextureRect.StretchModeEnum.Tile, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            Modulate = new Color(0.35f, 0.32f, 0.28f, 0.22f) };
        root.AddChild(grime);
        if (Engine.GetMainLoop() is SceneTree tree) tree.Root.CallDeferred(Node.MethodName.AddChild, vp);
        var res = (LabelStore.Take(key, vp), (float)W / H);
        Cache[key] = res;
        return res;
    }

    static FontFile? _courier;
    /// <summary>CB's Courier New Bold (GFX/font/courbd), the game's own text face, for painted and enamel signs.</summary>
    public static FontFile? Courier
    {
        get
        {
            if (_courier != null) return _courier;
            var p = GamePaths.Resolve("GFX\\font\\courbd\\Courier New.ttf");
            if (!System.IO.File.Exists(p)) return null;
            _courier = new FontFile(); _courier.LoadDynamicFont(p);
            return _courier;
        }
    }

    static FontFile? _digital;
    /// <summary>CB's DS-Digital font (GFX/font/DS-DIGI), for LCD readouts.</summary>
    public static FontFile? Digital
    {
        get
        {
            if (_digital != null) return _digital;
            var p = GamePaths.Resolve("GFX\\font\\DS-DIGI\\DS-Digital.TTF");
            if (!System.IO.File.Exists(p)) return null;
            _digital = new FontFile(); _digital.LoadDynamicFont(p);
            return _digital;
        }
    }
}
