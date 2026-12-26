using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>
/// Documents laid out like CB's (GFX/items/doc*.jpg): the SCP page with its header fields,
/// Courier New body, bold section headings, orange marker highlights (text between ** **) and the
/// SCP's photo; typed logs on plain paper; handwritten notes in CB's Journal font; sticky notes.
/// Pages are rendered once in an off-screen viewport at CB's size (581x819).
/// </summary>
public static class AnnexDocs
{
    public enum Kind { Scp, Typed, Handwritten, Sticky }

    public sealed class Spec
    {
        public Kind Kind = Kind.Scp;
        public string Title = "", Clearance = "2", Item = "", Class = "", Photo = "", Body = "", Credit = "";
    }

    static readonly Dictionary<string, (string Text, Texture2D Tex, SubViewport Vp)> Cache = new();

    /// <summary>A typed page's heading and what goes under it. The first line is the heading, unless it is a paragraph: then the
    /// title is (user 2026-12-25: "scp-140's pages' text is overlapping itself": a paragraph set as a heading ran over the page).</summary>
    static (string Head, string Body) Heading(string title, string text)
    {
        var l = text.Split('\n', 2);
        if (CourBd.GetStringSize(l[0], HorizontalAlignment.Left, -1, 13).X <= 510) return (l[0], l.Length > 1 ? l[1].Trim('\n') : "");
        return (title, text.Trim('\n'));
    }
    static FontFile? _cour, _courBd, _journal;
    static FontFile Load(ref FontFile? f, string cbPath)
    {
        if (f != null) return f;
        f = new FontFile();
        var p = GamePaths.Resolve(cbPath);
        if (System.IO.File.Exists(p)) f.LoadDynamicFont(p);
        return f;
    }
    static FontVariation? _courHeavy;
    static Font Cour => _courHeavy ??= new FontVariation { BaseFont = Load(ref _cour, "GFX\\font\\cour\\Courier New.ttf"), VariationEmbolden = 0.55f };
    static FontFile CourBd => Load(ref _courBd, "GFX\\font\\courbd\\Courier New.ttf");
    internal static FontFile Journal => Load(ref _journal, "GFX\\font\\Journal\\Journal.ttf");

    /// <summary>
    /// Reads the annex's document text format: "Item #: SCP-002" / "Object Class: Euclid" lines,
    /// paragraphs, a closing "— credit" line. Kind from the title: notes and sheets are handwritten
    /// or typed.
    /// </summary>
    public static Spec Parse(string title, string text)
    {
        var s = new Spec { Title = title, Body = text };
        string t = title.ToLowerInvariant();
        if (t.Contains("sticky")) s.Kind = Kind.Sticky;
        else if (t.Contains("note")) s.Kind = Kind.Handwritten;
        else if (!text.StartsWith("Item #")) s.Kind = Kind.Typed;
        if (s.Kind != Kind.Scp) return s;
        var body = new StringBuilder();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.StartsWith("Item #:")) { s.Item = line[7..].Trim(); continue; }
            if (line.StartsWith("Object Class:")) { s.Class = line[13..].Trim(); continue; }
            if (line.StartsWith("— ")) { s.Credit = line[2..].Trim(); continue; }
            body.Append(line).Append('\n');
        }
        s.Body = body.ToString().Trim('\n');
        var m = Regex.Match(s.Item, @"SCP-(\d+)");
        if (m.Success) s.Photo = m.Groups[1].Value;
        s.Clearance = s.Class switch { "Safe" => "2", "Euclid" => "3", "Keter" or "Thaumiel" => "4", _ => "2" };
        return s;
    }

    /// <summary>Body text to BBCode: section headings bold, **marked** text highlighted.</summary>
    static string Bb(string body)
    {
        var sb = new StringBuilder();
        foreach (var para in body.Split("\n\n"))
        {
            var p = para;
            var h = Regex.Match(p, @"^(Special Containment Procedures|Description|Addendum[^:]*|Note|Recovery[^:]*|Interview[^:]*):");
            if (h.Success) p = "[b]" + h.Groups[1].Value + ":[/b]\n" + p[h.Length..].TrimStart();
            sb.Append(p).Append("\n\n");
        }
        var s = sb.ToString().TrimEnd();
        return Regex.Replace(s, @"\*\*(.+?)\*\*", "[bgcolor=#f3a43bcc]$1[/bgcolor]", RegexOptions.Singleline);
    }

    static string StripBb(string bb) => Regex.Replace(bb, @"\[/?(b|bgcolor[^\]]*)\]", "");

    /// <summary>Height of BBCode text wrapped at 'width' in the page's typewriter face.</summary>
    static float Measure(string bb, float width, int px) =>
        Cour.GetMultilineStringSize(StripBb(bb), HorizontalAlignment.Left, width, px).Y;

    /// <summary>The longest run of whole words that fits in width x height; open [b]/[bgcolor] tags
    /// are closed at the split and reopened after it.</summary>
    static (string col, string rest) SplitColumn(string bb, float width, float height, int px)
    {
        var cuts = new List<int>();
        for (int k = 0; k < bb.Length; k++) if (bb[k] == ' ' || bb[k] == '\n') cuts.Add(k);
        cuts.Add(bb.Length);
        int lo = -1, hi = cuts.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (Measure(bb[..cuts[mid]], width, px) <= height) lo = mid; else hi = mid - 1;
        }
        if (lo < 0) return ("", bb);
        string col = bb[..cuts[lo]].TrimEnd(), rest = bb[cuts[lo]..].TrimStart(' ', '\n');
        // a heading left alone at the foot of the column goes down with its paragraph
        var head = Regex.Match(col, @"\n*\[b\][^\[]*:\[/b\]$");
        if (head.Success && rest != "") { rest = col[head.Index..].TrimStart('\n') + "\n" + rest; col = col[..head.Index].TrimEnd(); }
        foreach (var (open, close) in new[] { ("[bgcolor", "[/bgcolor]"), ("[b]", "[/b]") })
            if (col.LastIndexOf(open) > col.LastIndexOf(close))
            {
                int o = col.LastIndexOf(open), e = col.IndexOf(']', o);
                rest = col[o..(e + 1)] + rest; col += close;
            }
        return (col, rest);
    }

    /// <summary>A rough height estimate for monospace text wrapped at 'width' px.</summary>
    static float TextHeight(string plain, float width, int size, float lineMul = 1.18f)
    {
        float cw = size * 0.6f;
        int perLine = Mathf.Max(8, (int)(width / cw));
        int lines = 0;
        foreach (var l in plain.Split('\n')) lines += Mathf.Max(1, Mathf.CeilToInt(l.Length / (float)perLine));
        return lines * size * lineMul;
    }

    /// <summary>
    /// A document's pages (user 2026-12-18: "multi layered documents" you flip through): split where the text has a form
    /// feed ("\f"), and wherever a page would overflow - the type used to shrink past legibility and run off the sheet.
    /// Pages after the first carry the first line (or the title) with "(cont.)" and read as typed sheets.
    /// </summary>
    public static List<string> Pages(string title, string text)
    {
        var pages = new List<string>();
        foreach (var chunk in text.Split('\f'))
        {
            var spec = Parse(title, chunk.Trim('\n'));
            string head = spec.Kind == Kind.Scp ? spec.Item != "" ? spec.Item : title : Heading(title, chunk.TrimStart('\n')).Head;
            bool Fits(string t, bool first) => spec.Kind switch
            {
                Kind.Scp when first => Measure(Bb(Parse(title, t).Body), 532, 13) <= (spec.Photo != "" ? 470 : 560),
                Kind.Handwritten => Journal.GetMultilineStringSize(t, HorizontalAlignment.Left, 500, 20).Y + 4 * t.Split('\n').Length <= 720,
                Kind.Sticky => true,
                _ => TextHeight(t, 509, 13) <= 690,
            };
            string rest = chunk.Trim('\n');
            bool first = true;
            while (rest != "")
            {
                if (Fits(rest, first)) { pages.Add(rest); break; }
                // whole paragraphs while they fit (a single long paragraph is cut at a line)
                var paras = rest.Split("\n\n");
                int n = 1;
                while (n < paras.Length && Fits(string.Join("\n\n", paras.Take(n + 1)), first)) n++;
                string page = string.Join("\n\n", paras.Take(n)), left = string.Join("\n\n", paras.Skip(n));
                if (!Fits(page, first))
                {
                    var lines = page.Split('\n');
                    int m = 1;
                    while (m < lines.Length && Fits(string.Join("\n", lines.Take(m + 1)), first)) m++;
                    if (m >= lines.Length) { pages.Add(page); page = ""; }
                    else { left = string.Join("\n", lines.Skip(m)) + (left != "" ? "\n\n" + left : ""); page = string.Join("\n", lines.Take(m)); }
                }
                if (page != "") pages.Add(page);
                if (left == "" || left == rest) { if (left == rest && left != "") pages.Add(left); break; }
                rest = (spec.Kind == Kind.Handwritten ? "" : $"{head} (cont.)\n") + left;
                if (spec.Kind == Kind.Scp) spec = new Spec { Kind = Kind.Typed };
                first = false;
            }
        }
        return pages.Count == 0 ? new List<string> { "" } : pages;
    }

    public static Texture2D Render(string title, string text, string? key = null)
    {
        key ??= title;
        if (Cache.TryGetValue(key, out var had))
        {
            if (had.Text == text) return had.Tex;
            if (GodotObject.IsInstanceValid(had.Vp)) had.Vp.QueueFree();   // the same paper with new writing on it
        }
        var spec = Parse(title, text);
        bool sticky = spec.Kind == Kind.Sticky;
        var size = new Vector2I(581, 819); // sticky notes sit small in the middle of a page-sized (transparent) canvas
        // drawn at twice the page's size (user 2026-12-17: "some of the documents are barely legible": a 581 px page
        // stretched to a 1080p screen blurred the small type); the layout below stays in page units
        const int Ss = 2;
        var vp = new SubViewport { Size = size * Ss, Disable3D = true, TransparentBg = sticky, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        var root = new Control { Size = size, Scale = new Vector2(Ss, Ss) };
        vp.AddChild(root);
        void Tex(string file, Vector2 pos, Vector2 sz, Color? mod = null) =>
            root.AddChild(new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Texture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath(file)), Position = pos, Size = sz, Modulate = mod ?? Colors.White });
        Label Text(string s, Font f, int px, Color c, Vector2 pos, Vector2 sz, HorizontalAlignment al = HorizontalAlignment.Left)
        {
            // wrap mode before the size, or the unwrapped line width becomes its minimum width and it runs off the page
            var l = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Text = s, HorizontalAlignment = al };
            l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", px); l.AddThemeColorOverride("font_color", c);
            l.Position = pos; l.Size = sz;
            root.AddChild(l); return l;
        }
        RichTextLabel Rich(string bb, int px, Vector2 pos, Vector2 sz, Color c)
        {
            var r = new RichTextLabel { AutowrapMode = TextServer.AutowrapMode.WordSmart, BbcodeEnabled = true, Text = bb, ScrollActive = false, ClipContents = false, Position = pos, Size = sz };
            r.AddThemeFontOverride("normal_font", Cour); r.AddThemeFontOverride("bold_font", CourBd);
            r.AddThemeFontSizeOverride("normal_font_size", px); r.AddThemeFontSizeOverride("bold_font_size", px);
            r.AddThemeColorOverride("default_color", c);
            root.AddChild(r); return r;
        }
        var ink = new Color(0.03f, 0.03f, 0.03f);
        switch (spec.Kind)
        {
            case Kind.Scp:
            {
                Tex("doc_template.png", Vector2.Zero, size);
                // field values, right-aligned in CB's typewriter face
                Text(spec.Clearance, Cour, 14, ink, new Vector2(470, 14), new Vector2(76, 20), HorizontalAlignment.Right);
                Text(spec.Item, Cour, 14, ink, new Vector2(440, 39), new Vector2(106, 20), HorizontalAlignment.Right);
                Text(spec.Class, Cour, 14, ink, new Vector2(440, 64), new Vector2(106, 20), HorizontalAlignment.Right);
                // the body: as much as fits in a column beside the photo (measured in the page's own font),
                // the rest full width below it; the type shrinks until everything fits above the credit
                bool photo = spec.Photo != "" && System.IO.File.Exists(AnnexMesh.AssetPath($"label{spec.Photo}.png"));
                const float Top = 124, ColW = 312, FullW = 540, PhotoBottom = 126 + 216, Bottom = 712;
                var bb = Bb(spec.Body);
                string colText = "", restText = bb; float restY = Top; int px = 15;
                for (; px >= 11; px--)   // (not below 11: smaller was unreadable)
                {
                    float colH = 0; colText = ""; restText = bb; restY = Top;
                    if (photo)
                    {
                        (colText, restText) = SplitColumn(bb, ColW - 8, PhotoBottom - Top - 4, px);
                        colH = Measure(colText, ColW - 8, px);
                        restY = restText == "" ? Top + colH : Mathf.Max(Top + colH, PhotoBottom) + px * 0.6f;
                    }
                    float restH = restText == "" ? 0 : Measure(restText, FullW - 8, px);
                    if (restY + restH <= Bottom) break;
                }
                if (photo)
                {
                    var atlas = new AtlasTexture { Atlas = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath($"label{spec.Photo}.png")), Region = new Rect2(262, 258, 244, 248) };
                    // ExpandMode before Size: otherwise the texture's own size is the minimum and it spills over the text
                    var pic = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Texture = atlas };
                    pic.Position = new Vector2(337, 126); pic.Size = new Vector2(212, 216);
                    root.AddChild(pic);
                    if (colText != "") Rich(colText, px, new Vector2(20, Top), new Vector2(ColW, PhotoBottom - Top), ink);
                }
                if (restText != "") Rich(restText, px, new Vector2(20, restY), new Vector2(FullW, Bottom - restY + 10), ink);
                if (spec.Credit != "")
                {
                    int cpx = 11; while (cpx > 9 && Cour.GetStringSize(spec.Credit, HorizontalAlignment.Left, -1, cpx).X > 540) cpx--;
                    Text(spec.Credit, Cour, cpx, new Color(0.35f, 0.35f, 0.35f), new Vector2(20, 720), new Vector2(540, 24));
                }
                break;
            }
            case Kind.Typed:
            {
                Tex("doc_paper.png", Vector2.Zero, size);
                var (head, b) = Heading(title, spec.Body);
                int tpx = 17; while (tpx > 11 && CourBd.GetStringSize(head, HorizontalAlignment.Left, -1, tpx).X > 508) tpx--;
                Text(head, CourBd, tpx, ink, new Vector2(36, 40), new Vector2(510, 24));
                root.AddChild(new ColorRect { Color = ink, Position = new Vector2(36, 66), Size = new Vector2(509, 2) });
                int px = 15; while (px > 12 && TextHeight(b, 509, px) > 700) px--;
                Rich(Bb(b), px, new Vector2(36, 82), new Vector2(509, 720), ink);
                break;
            }
            case Kind.Handwritten:
            {
                Tex("doc_paper.png", Vector2.Zero, size, new Color(1f, 0.98f, 0.93f));
                // whole sheet: the hand shrinks until it fits on the page
                var hand = Regex.Replace(spec.Body, @"\n{3,}", "\n\n");
                int hpx = 30; while (hpx > 18 && Journal.GetMultilineStringSize(hand, HorizontalAlignment.Left, 500, hpx).Y + 4 * hand.Split('\n').Length > 720) hpx--;
                var l = Text(hand, Journal, hpx, new Color(0.08f, 0.1f, 0.3f), new Vector2(40, 50), new Vector2(500, 740));
                l.AddThemeConstantOverride("line_spacing", 4);
                l.Rotation = Mathf.DegToRad(-1.2f);
                break;
            }
            case Kind.Sticky:
            {
                var bg = new Panel { Size = new Vector2(420, 420), Position = (size - new Vector2I(420, 420)) / 2 };
                var sb = new StyleBoxFlat { BgColor = new Color(0.98f, 0.9f, 0.42f), ShadowColor = new Color(0, 0, 0, 0.25f), ShadowSize = 6 };
                bg.AddThemeStyleboxOverride("panel", sb);
                root.AddChild(bg);
                var o = (Vector2)(size - new Vector2I(420, 420)) / 2;
                root.AddChild(new ColorRect { Color = new Color(0.93f, 0.84f, 0.35f), Size = new Vector2(420, 46), Position = o });
                var l = Text(spec.Body, Journal, 40, new Color(0.08f, 0.1f, 0.3f), o + new Vector2(30, 70), new Vector2(360, 330));
                l.Rotation = Mathf.DegToRad(-2f);
                break;
            }
        }
        if (Engine.GetMainLoop() is SceneTree tree) tree.Root.CallDeferred(Node.MethodName.AddChild, vp);
        var tex = vp.GetTexture();
        Cache[key] = (text, tex, vp);
        return tex;
    }
}
