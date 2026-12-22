using System.Collections.Generic;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Game;

/// <summary>
/// What CB writes onto a document's picture while the game runs (Main.bb, Case "paper": AAText into the item's image):
/// Dr. Maynard's access code on the Burnt Note, and the maintenance tunnel door's code on SCP-372's document. The papers
/// were shown bare (player report 2026-12-22: neither note gave its code). Also a co-op player's own designation on
/// their orientation leaflet. Drawn over the page wherever a paper is read: in the hand and in the Storage Clipboard.
/// Positions are pixels of the original pictures (581 x 819).
/// </summary>
public static class DocCodes
{
    public const string BurntNote = "Burnt Note", Doc372 = "Document SCP-372";
    static readonly Dictionary<string, Font?> Fonts = new();

    static Font FontAt(string path)
    {
        if (!Fonts.TryGetValue(path, out var f))
        {
            var fp = GamePaths.Resolve(path);
            if (System.IO.File.Exists(fp)) { var ff = new FontFile(); if (ff.LoadDynamicFont(fp) == Error.Ok) f = ff; }
            Fonts[path] = f;
        }
        return f ?? ThemeDB.FallbackFont;
    }
    static Font Courier => FontAt(@"GFX\font\cour\Courier New.ttf");
    static Font Bold => FontAt(@"GFX\font\courbd\Courier New.ttf");
    static Font Journal => FontAt(@"GFX\font\Journal\Journal.ttf");

    /// <summary>The code written on this paper, or null.</summary>
    public static string? CodeOn(string item) => KeypadUi.AccessCode == "" ? null
        : item == BurntNote ? KeypadUi.AccessCode
        : item == Doc372 && int.TryParse(KeypadUi.AccessCode, out int ac) ? ScpcbD.Sim.Map.RoomFiller.TunnelCode(ac).ToString() : null;

    public static bool Writes(string item) => CodeOn(item) != null || ScpcbD.Game.Events.EventSystem.LeafletDesignation(item) != null;

    /// <summary>Draws it over the page shown at <paramref name="page"/>.</summary>
    public static void Draw(CanvasItem ci, Rect2 page, string item)
    {
        float s = page.Size.Y / 819f;
        if (CodeOn(item) is { } code)
        {
            if (item == BurntNote) Centred(ci, Bold, code, page.Position + new Vector2(277, 469) * s, 34 * s, new Color(0, 0, 0));
            else Centred(ci, Journal, code, page.Position + new Vector2(383, 734) * s, 58 * s, Color.Color8(37, 45, 137));
        }
        if (ScpcbD.Game.Events.EventSystem.LeafletDesignation(item) is { } des) Leaflet(ci, page.Position, s, des);
    }

    /// <summary>AAText(x, y, text, True, True): centred both ways.</summary>
    static void Centred(CanvasItem ci, Font f, string text, Vector2 at, float size, Color ink)
    {
        int fs = Mathf.Max(8, Mathf.RoundToInt(size));
        var w = f.GetStringSize(text, HorizontalAlignment.Left, -1, fs);
        ci.DrawString(f, at + new Vector2(-w.X / 2, (f.GetAscent(fs) - f.GetDescent(fs)) / 2), text, HorizontalAlignment.Left, -1, fs, ink);
    }

    /// <summary>A co-op player's own orientation leaflet (user 2026-12-21): their designation over CB's "D-9341", in the
    /// box at 184..397 x 424..458 of docORI.jpg (581 x 819), on the paper's grey, in Courier New like the original.</summary>
    static void Leaflet(CanvasItem ci, Vector2 at, float s, string des)
    {
        ci.DrawRect(new Rect2(at + new Vector2(185, 425) * s, new Vector2(212, 33) * s), new Color(0.898f, 0.898f, 0.898f));
        var font = Courier;
        int fs = Mathf.Max(8, (int)(24 * s));
        while (fs > 8 && font.GetStringSize(des, HorizontalAlignment.Left, -1, fs).X > 200 * s) fs--;
        ci.DrawString(font, at + new Vector2(185 * s, 441 * s + fs * 0.35f), des, HorizontalAlignment.Center, 212 * s, fs, new Color(0.22f, 0.22f, 0.22f));
    }
}
