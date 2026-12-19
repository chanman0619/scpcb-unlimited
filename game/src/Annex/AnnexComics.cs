using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Comic books read like documents, a page at a time (user 2026-12-18: "make the scp-095 comic books have actual panels").
/// The art is drawn by tools/annex_assets/comic095.py (assets/annex/comic095/*.png); the pages are laid out here and lettered
/// at runtime - caption boxes, speech balloons, the masthead - so an issue's panels can show what is happening in the run.
/// Pages render once into a SubViewport (as AnnexDocs does) and are re-rendered only when their content changes.
/// </summary>
public static class AnnexComics
{
    /// <summary>One panel: art (a comic095 png, no extension), a caption box (top), a speech balloon (bottom), and a weight for
    /// its width in the row.</summary>
    public sealed record Panel(string Art, string Caption = "", string Balloon = "", float Weight = 1f, bool BalloonTop = false);

    public abstract record Page;
    /// <summary>Panels in rows; each row's height is shared out by RowWeights (default even).</summary>
    public sealed record Panels(Panel[][] Rows, float[]? RowWeights = null, string Header = "") : Page;
    public sealed record Cover(string Art, int Number, string Title, string Blurb, Color Band) : Page;
    /// <summary>The back-page ad for the nine further issues; circled (an index) in pencil, a scrawl in a child's hand.</summary>
    public sealed record Back(string[] Titles, int Circled = -1, string Scrawl = "") : Page;

    /// <summary>Comic items by name: their pages, built when the comic is opened (lost issues change with the run).</summary>
    public static readonly Dictionary<string, Func<List<Page>>> Books = new();

    public static void Reset()
    {
        Books.Clear();
        foreach (var (vp, _) in Icons.Values) if (GodotObject.IsInstanceValid(vp)) vp.QueueFree();   // a new run's issues differ
        Icons.Clear();
    }

    /// <summary>Comic titles by a number (the item model and icon paths carry the number, not the title).</summary>
    static readonly List<string> Ids = new();
    public static int Id(string title) { int i = Ids.IndexOf(title); if (i < 0) { Ids.Add(title); i = Ids.Count - 1; } return i; }
    /// <summary>The comic's inventory icon: its cover scaled into 64 x 64 like CB's item icons (user 2026-12-19: "in the
    /// inventory menu the comics spill out largely" - the icon was the whole 581 x 819 page, drawn at its own size).</summary>
    public static Texture2D IconTex(int id)
    {
        if (Icons.TryGetValue(id, out var have) && GodotObject.IsInstanceValid(have.vp)) return have.tex;
        var vp = new SubViewport { Size = new Vector2I(64, 64), Disable3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        var cover = CoverTex(id);
        float h = 60, w = h * Size.X / Size.Y;
        vp.AddChild(new ColorRect { Color = new Color(0, 0, 0, 0.85f), Position = new Vector2((64 - w) / 2 + 1, 3), Size = new Vector2(w, h) });   // a shadow
        vp.AddChild(new TextureRect { Texture = cover, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Position = new Vector2((64 - w) / 2, 2), Size = new Vector2(w, h) });
        if (Engine.GetMainLoop() is SceneTree tree) tree.Root.CallDeferred(Node.MethodName.AddChild, vp);
        var tex = vp.GetTexture();
        Icons[id] = (vp, tex);
        return tex;
    }
    static readonly Dictionary<int, (SubViewport vp, Texture2D tex)> Icons = new();

    /// <summary>The comic's cover as drawn in the reader (its first page); the plain cover art while it has no pages.</summary>
    public static Texture2D CoverTex(int id)
    {
        string title = id >= 0 && id < Ids.Count ? Ids[id] : "";
        if (Books.TryGetValue(title, out var book) && book() is { Count: > 0 } pages) return Render($"{title}#0", pages[0]);
        return Art("cover1");
    }

    static readonly Dictionary<string, (string sig, SubViewport vp, Texture2D tex)> Cache = new();
    static readonly Vector2I Size = new(581, 819);
    const int Ss = 2;

    static readonly Color Ink = new(0.08f, 0.06f, 0.07f), Paper = new(0.93f, 0.89f, 0.77f), Caption = new(0.98f, 0.88f, 0.5f);

    static FontFile? _cour, _courBd, _journal;
    static FontFile Load(ref FontFile? f, string cbPath)
    {
        if (f != null) return f;
        f = new FontFile();
        var p = ScpcbD.Core.GamePaths.Resolve(cbPath);
        if (System.IO.File.Exists(p)) f.LoadDynamicFont(p);
        return f;
    }
    static FontFile CourBd => Load(ref _courBd, "GFX\\font\\courbd\\Courier New.ttf");
    static FontFile Hand => AnnexDocs.Journal;
    static FontVariation? _letter, _mast;
    /// <summary>Comic lettering: the CB journal hand, slightly heavier.</summary>
    static Font Letter => _letter ??= new FontVariation { BaseFont = Hand, VariationEmbolden = 0.5f };
    static Font Mast => _mast ??= new FontVariation { BaseFont = CourBd, VariationEmbolden = 0.9f, VariationTransform = new Transform2D(1, 0, -0.18f, 1, 0, 0) };

    /// <summary>A comic page as a texture (cached by 'key'; re-rendered when the page's content differs).</summary>
    public static Texture2D Render(string key, Page page)
    {
        string sig = page.ToString() + (page is Panels ps ? string.Join("|", ps.Rows.SelectMany(r => r).Select(p => p.ToString())) : page is Back b ? string.Join("|", b.Titles) : "");
        if (Cache.TryGetValue(key, out var c) && c.sig == sig) return c.tex;
        if (c.vp != null && GodotObject.IsInstanceValid(c.vp)) c.vp.QueueFree();
        var vp = new SubViewport { Size = Size * Ss, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        var root = new Control { Size = Size, Scale = new Vector2(Ss, Ss) };
        vp.AddChild(root);
        root.AddChild(new ColorRect { Color = Paper, Size = Size });
        switch (page)
        {
            case Panels p: DrawPanels(root, p); break;
            case Cover cv: DrawCover(root, cv); break;
            case Back bk: DrawBack(root, bk); break;
        }
        if (Engine.GetMainLoop() is SceneTree tree) tree.Root.CallDeferred(Node.MethodName.AddChild, vp);
        var tex = vp.GetTexture();
        Cache[key] = (sig, vp, tex);
        return tex;
    }

    static Texture2D Art(string name) => ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath($"comic095/{name}.png"));

    static StyleBoxFlat Box(Color bg, int border = 2, int radius = 0) => new()
    {
        BgColor = bg, BorderColor = Ink, BorderWidthLeft = border, BorderWidthRight = border, BorderWidthTop = border, BorderWidthBottom = border,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        ContentMarginLeft = radius > 0 ? 10 : 5, ContentMarginRight = radius > 0 ? 10 : 5, ContentMarginTop = radius > 0 ? 6 : 3, ContentMarginBottom = radius > 0 ? 6 : 3,
    };

    /// <summary>Lettering in a box sized to fit (width capped at maxW): returns the box's size.</summary>
    static Vector2 Lettered(Control parent, string text, Font font, int px, StyleBoxFlat box, Vector2 pos, float maxW, Color col, bool fromBottom = false, HorizontalAlignment al = HorizontalAlignment.Left)
    {
        float padX = (float)(box.ContentMarginLeft + box.ContentMarginRight), padY = (float)(box.ContentMarginTop + box.ContentMarginBottom);
        float one = font.GetStringSize(text, HorizontalAlignment.Left, -1, px).X;
        float w = Mathf.Min(maxW - padX, one + 2);
        var sz = font.GetMultilineStringSize(text, HorizontalAlignment.Left, w, px);
        var size = new Vector2(w + padX, sz.Y + padY);
        var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = text, HorizontalAlignment = al };
        l.Position = fromBottom ? pos - new Vector2(0, size.Y) : pos; l.Size = size;
        l.AddThemeFontOverride("font", font); l.AddThemeFontSizeOverride("font_size", px); l.AddThemeColorOverride("font_color", col);
        l.AddThemeStyleboxOverride("normal", box);
        parent.AddChild(l);
        return size;
    }

    static void DrawPanels(Control root, Panels p)
    {
        const float M = 22, G = 12;
        float top = M;
        if (p.Header != "")
        {
            var h = new Label { Text = p.Header, Position = new Vector2(M, 10), Size = new Vector2(Size.X - 2 * M, 26), HorizontalAlignment = HorizontalAlignment.Center };
            h.AddThemeFontOverride("font", Mast); h.AddThemeFontSizeOverride("font_size", 18); h.AddThemeColorOverride("font_color", new Color(0.75f, 0.15f, 0.1f));
            root.AddChild(h);
            top = 40;
        }
        var weights = p.RowWeights ?? p.Rows.Select(_ => 1f).ToArray();
        float avail = Size.Y - top - M - G * (p.Rows.Length - 1), sum = weights.Sum();
        float y = top;
        for (int r = 0; r < p.Rows.Length; r++)
        {
            float rh = avail * weights[r] / sum;
            var row = p.Rows[r];
            float aw = Size.X - 2 * M - G * (row.Length - 1), ws = row.Sum(x => x.Weight), x = M;
            foreach (var pan in row)
            {
                float pw = aw * pan.Weight / ws;
                DrawPanel(root, pan, new Rect2(x, y, pw, rh));
                x += pw + G;
            }
            y += rh + G;
        }
    }

    static void DrawPanel(Control root, Panel p, Rect2 r)
    {
        var clip = new Control { Position = r.Position, Size = r.Size, ClipContents = true };
        root.AddChild(clip);
        clip.AddChild(new TextureRect { Texture = Art(p.Art), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, Size = r.Size });
        var frame = new Godot.Panel { Size = r.Size };
        frame.AddThemeStyleboxOverride("panel", new StyleBoxFlat { DrawCenter = false, BorderColor = Ink, BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3 });
        clip.AddChild(frame);
        if (p.Caption != "") Lettered(clip, p.Caption.ToUpperInvariant(), CourBd, 10, Box(Caption), new Vector2(4, 4), r.Size.X * 0.8f, Ink);
        if (p.Balloon != "")
        {
            var bx = Box(new Color(0.99f, 0.98f, 0.95f), 2, 14);
            float maxW = r.Size.X * 0.78f;
            Vector2 at = p.BalloonTop ? new Vector2(r.Size.X * 0.2f, p.Caption != "" ? 40 : 8) : new Vector2(r.Size.X * 0.06f, r.Size.Y - 14);
            var sz = Lettered(clip, p.Balloon, Letter, 16, bx, at, maxW, Ink, !p.BalloonTop, HorizontalAlignment.Center);
            // the tail, toward the speaker below
            var bl = !p.BalloonTop ? at - new Vector2(0, sz.Y) : at;
            float tx = bl.X + sz.X * 0.6f, ty = bl.Y + sz.Y - 2;
            if (ty + 12 < r.Size.Y)
            {
                clip.AddChild(new Polygon2D { Polygon = new[] { new Vector2(tx - 9, ty), new Vector2(tx + 9, ty), new Vector2(tx + 14, ty + 18) }, Color = Ink });
                clip.AddChild(new Polygon2D { Polygon = new[] { new Vector2(tx - 6, ty - 1), new Vector2(tx + 6, ty - 1), new Vector2(tx + 11, ty + 13) }, Color = new Color(0.99f, 0.98f, 0.95f) });
            }
        }
    }

    static void DrawCover(Control root, Cover c)
    {
        root.AddChild(new TextureRect { Texture = Art(c.Art), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Size = Size });
        float sx = Size.X / 1000f, sy = Size.Y / 1366.7f;
        void Text(string s, Font f, int px, Color col, Rect2 at, HorizontalAlignment al = HorizontalAlignment.Center, int outline = 0, float rot = 0)
        {
            var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = s, HorizontalAlignment = al, VerticalAlignment = VerticalAlignment.Center, Rotation = rot };   // wrap mode before the size
            l.Position = at.Position; l.Size = at.Size;
            l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", px); l.AddThemeColorOverride("font_color", col);
            if (outline > 0) { l.AddThemeColorOverride("font_outline_color", Ink); l.AddThemeConstantOverride("outline_size", outline); }
            root.AddChild(l);
        }
        // the issue box
        Text($"No.\n{c.Number}", Mast, 22, Ink, new Rect2(30 * sx, 40 * sy, 200 * sx, 140 * sy));
        Text("10¢", Mast, 16, new Color(0.75f, 0.15f, 0.1f), new Rect2(30 * sx, 170 * sy, 200 * sx, 60 * sy));
        // the masthead
        Text("THE ATOMIC ADVENTURES OF", Mast, 15, new Color(0.98f, 0.95f, 0.85f), new Rect2(250 * sx, 30 * sy, 720 * sx, 60 * sy), HorizontalAlignment.Center, 4);
        Text("RONNIE\nRAY-GUN", Mast, 36, new Color(0.98f, 0.82f, 0.25f), new Rect2(250 * sx, 80 * sy, 720 * sx, 175 * sy), HorizontalAlignment.Center, 10);
        // the title banner and the blurb burst
        Text(c.Title.ToUpperInvariant(), Mast, 20, Ink, new Rect2(30 * sx, (1366.7f - 165) * sy, 940 * sx, 155 * sy));
        if (c.Blurb != "")
        {
            var burst = new Polygon2D { Color = new Color(0.98f, 0.95f, 0.85f), Position = new Vector2(Size.X - 100, 245) };
            var pts = new Vector2[18];
            for (int k = 0; k < 18; k++) { float a = k * Mathf.Tau / 18; float rr = k % 2 == 0 ? 92 : 70; pts[k] = new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr * 0.8f); }
            burst.Polygon = pts;
            var edge = new Line2D { Points = pts.Append(pts[0]).ToArray(), Width = 2, DefaultColor = Ink, Position = burst.Position };
            root.AddChild(burst); root.AddChild(edge);
            Text(c.Blurb.ToUpperInvariant(), Letter, 17, new Color(0.75f, 0.15f, 0.1f), new Rect2(burst.Position - new Vector2(60, 44), new Vector2(120, 88)), HorizontalAlignment.Center, 0, -0.12f);
        }
        root.AddChild(new ColorRect { Color = new Color(0.4f, 0.3f, 0.15f, 0.06f), Size = Size });   // age
    }

    static void DrawBack(Control root, Back b)
    {
        root.AddChild(new TextureRect { Texture = Art("back"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Size = Size });
        float sx = Size.X / 1000f, sy = Size.Y / 1366.7f;
        Label T(string s, Font f, int px, Color col, Rect2 at, int outline = 0)
        {
            var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = s, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            l.Position = at.Position; l.Size = at.Size;
            l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", px); l.AddThemeColorOverride("font_color", col);
            if (outline > 0) { l.AddThemeColorOverride("font_outline_color", Ink); l.AddThemeConstantOverride("outline_size", outline); }
            root.AddChild(l); return l;
        }
        T("COMING SOON!\nNINE ALL-NEW ADVENTURES!", Mast, 22, new Color(0.98f, 0.82f, 0.25f), new Rect2(40 * sx, 40 * sy, 920 * sx, 190 * sy), 6);
        for (int i = 0; i < 9 && i < b.Titles.Length; i++)
        {
            int r = i / 3, k = i % 3;
            var c = new Vector2((70 + k * 300 + 130) * sx, (290 + r * 330 + 140) * sy);
            T(b.Titles[i].ToUpperInvariant(), CourBd, 10, Ink, new Rect2(c - new Vector2(62, 46), new Vector2(124, 92)));
            if (i == b.Circled)
            {
                var pts = new Vector2[33];
                for (int j = 0; j <= 32; j++) { float a = j * Mathf.Tau / 30 - 0.4f; pts[j] = c + new Vector2(Mathf.Cos(a) * (88 + j * 0.4f), Mathf.Sin(a) * (72 + j * 0.3f)); }
                root.AddChild(new Line2D { Points = pts, Width = 2.2f, DefaultColor = new Color(0.35f, 0.35f, 0.38f, 0.85f) });
            }
        }
        T("ASK YOUR NEWSDEALER - ONLY 10¢ EACH!", CourBd, 13, Ink, new Rect2(40 * sx, (1366.7f - 150) * sy, 920 * sx, 110 * sy));
        if (b.Scrawl != "")
        {
            var l = T(b.Scrawl, Hand, 30, new Color(0.15f, 0.2f, 0.5f, 0.9f), new Rect2(Size.X * 0.42f, Size.Y - 130, 260, 50));
            l.Rotation = -0.08f;
        }
        root.AddChild(new ColorRect { Color = new Color(0.4f, 0.3f, 0.15f, 0.08f), Size = Size });
    }

    /// <summary>The panels as plain text (what the scanner reads; the document text behind a comic item).</summary>
    public static string Text(string title, List<Page> pages)
    {
        var sb = new System.Text.StringBuilder(title).Append("\n\n");
        int n = 1;
        foreach (var pg in pages)
            if (pg is Panels ps)
                foreach (var pan in ps.Rows.SelectMany(r => r))
                {
                    sb.Append($"PANEL {n++}: ");
                    if (pan.Caption != "") sb.Append(pan.Caption).Append(' ');
                    if (pan.Balloon != "") sb.Append('"').Append(pan.Balloon).Append('"');
                    sb.Append('\n');
                }
        return sb.ToString().TrimEnd();
    }
}
