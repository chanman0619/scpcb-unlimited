using System.Collections.Generic;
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

    static readonly Dictionary<string, Texture2D> Cache = new();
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
    static FontFile Journal => Load(ref _journal, "GFX\\font\\Journal\\Journal.ttf");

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
        s.Clearance = s.Class switch { "Safe" => "2", "Euclid" => "3", "Keter" => "4", _ => "2" };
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

    /// <summary>A rough height estimate for monospace text wrapped at 'width' px.</summary>
    static float TextHeight(string plain, float width, int size, float lineMul = 1.18f)
    {
        float cw = size * 0.6f;
        int perLine = Mathf.Max(8, (int)(width / cw));
        int lines = 0;
        foreach (var l in plain.Split('\n')) lines += Mathf.Max(1, Mathf.CeilToInt(l.Length / (float)perLine));
        return lines * size * lineMul;
    }

    public static Texture2D Render(string title, string text)
    {
        if (Cache.TryGetValue(title, out var t)) return t;
        var spec = Parse(title, text);
        bool sticky = spec.Kind == Kind.Sticky;
        var size = new Vector2I(581, 819); // sticky notes sit small in the middle of a page-sized (transparent) canvas
        var vp = new SubViewport { Size = size, Disable3D = true, TransparentBg = sticky, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
        var root = new Control { Size = size };
        vp.AddChild(root);
        void Tex(string file, Vector2 pos, Vector2 sz, Color? mod = null) =>
            root.AddChild(new TextureRect { Texture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath(file)), Position = pos, Size = sz, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, Modulate = mod ?? Colors.White });
        Label Text(string s, Font f, int px, Color c, Vector2 pos, Vector2 sz, HorizontalAlignment al = HorizontalAlignment.Left)
        {
            var l = new Label { Text = s, Position = pos, Size = sz, HorizontalAlignment = al, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            l.AddThemeFontOverride("font", f); l.AddThemeFontSizeOverride("font_size", px); l.AddThemeColorOverride("font_color", c);
            root.AddChild(l); return l;
        }
        RichTextLabel Rich(string bb, int px, Vector2 pos, Vector2 sz, Color c)
        {
            var r = new RichTextLabel { BbcodeEnabled = true, Text = bb, Position = pos, Size = sz, ScrollActive = false, ClipContents = false, AutowrapMode = TextServer.AutowrapMode.WordSmart };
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
                // the body: the first section in a column beside the photo, the rest full width below
                string first = "", rest = spec.Body;
                bool photo = spec.Photo != "" && System.IO.File.Exists(AnnexMesh.AssetPath($"label{spec.Photo}.png"));
                int px = 15;
                // shrink the type until it all fits on the page
                while (px > 10)
                {
                    float allH = TextHeight(Regex.Replace(spec.Body, @"\*\*", ""), 535, px) + (photo ? 100 : 0) + px * 2.5f;
                    if (allH < 590) break;
                    px--;
                }
                if (photo)
                {
                    // as many words as fit beside the photo (wrapped at the column's width), the rest below
                    int perLine = (int)(300 / (px * 0.6f)), maxLines = (int)(210 / (px * 1.2f));
                    var plain = Bb(spec.Body).Replace("[b]", "\u0001").Replace("[/b]", "\u0002");
                    var col = new StringBuilder(); int lines = 0, cur = 0, pos = 0;
                    while (pos < plain.Length && lines < maxLines)
                    {
                        if (plain[pos] == '\n') { lines++; cur = 0; col.Append('\n'); pos++; continue; }
                        int end = pos; while (end < plain.Length && plain[end] != ' ' && plain[end] != '\n') end++;
                        var word = plain[pos..end];
                        int wl = word.Replace("\u0001", "").Replace("\u0002", "").Replace("[bgcolor=#f3a43bcc]", "").Replace("[/bgcolor]", "").Length;
                        if (cur + wl > perLine) { lines++; cur = 0; if (lines >= maxLines) break; col.Append('\n'); }
                        col.Append(word); cur += wl;
                        if (end < plain.Length && plain[end] == ' ') { col.Append(' '); cur++; end++; }
                        pos = end;
                    }
                    string Fix(string x) => x.Replace("\u0001", "[b]").Replace("\u0002", "[/b]");
                    var colText = Fix(col.ToString().TrimEnd());
                    var restText = Fix(plain[pos..].TrimStart());
                    // a highlight split between the two parts must be closed and reopened
                    if (colText.LastIndexOf("[bgcolor") > colText.LastIndexOf("[/bgcolor]")) { colText += "[/bgcolor]"; restText = "[bgcolor=#f3a43bcc]" + restText; }
                    if (colText.LastIndexOf("[b]") > colText.LastIndexOf("[/b]")) { colText += "[/b]"; restText = "[b]" + restText; }
                    var atlas = new AtlasTexture { Atlas = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath($"label{spec.Photo}.png")), Region = new Rect2(262, 258, 244, 248) };
                    root.AddChild(new TextureRect { Texture = atlas, Position = new Vector2(337, 126), Size = new Vector2(212, 216), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale });
                    Rich(colText, px, new Vector2(20, 124), new Vector2(312, 230), ink);
                    Rich(restText, px, new Vector2(20, 348), new Vector2(540, 600), ink);
                }
                else Rich(Bb(spec.Body), px, new Vector2(20, 124), new Vector2(540, 600), ink);
                if (spec.Credit != "") Text(spec.Credit, Cour, 10, new Color(0.35f, 0.35f, 0.35f), new Vector2(20, 722), new Vector2(540, 16));
                break;
            }
            case Kind.Typed:
            {
                Tex("doc_paper.png", Vector2.Zero, size);
                var lines = spec.Body.Split('\n', 2);
                Text(lines[0], CourBd, 17, ink, new Vector2(36, 40), new Vector2(510, 24));
                root.AddChild(new ColorRect { Color = ink, Position = new Vector2(36, 66), Size = new Vector2(509, 2) });
                string b = lines.Length > 1 ? lines[1].Trim('\n') : "";
                int px = 15; while (px > 10 && TextHeight(b, 509, px) > 700) px--;
                Rich(Bb(b), px, new Vector2(36, 82), new Vector2(509, 720), ink);
                break;
            }
            case Kind.Handwritten:
            {
                Tex("doc_paper.png", Vector2.Zero, size, new Color(1f, 0.98f, 0.93f));
                var l = Text(spec.Body, Journal, 30, new Color(0.08f, 0.1f, 0.3f), new Vector2(40, 50), new Vector2(500, 740));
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
        Cache[title] = tex;
        return tex;
    }
}
