using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// UpdateAchievementMsg: each unlock slides a 264x84 frame (icon + "Achievement Unlocked - name")
/// in from the bottom-right at 4 px a tick, holds it 7 seconds and slides it back out; newer ones stack
/// above. Scaled by screen height / 768 like CB. Also the icon/locked-image cache the pause menu uses.
/// </summary>
public partial class AchievementPopups : Control
{
    static readonly string? _test = System.Linq.Enumerable.FirstOrDefault(CmdArgs.All, a => a.StartsWith("--achvtest="))?[11..];
    int _testF;
    sealed class Msg { public int Id; public float X, Time = 1; public int Order; }
    readonly List<Msg> _msgs = new();
    int _order;
    Font? _font;
    static readonly Dictionary<int, Texture2D?> Icons = new();
    static Texture2D? _locked, _white, _black;

    public static Texture2D? Icon(int id)
    {
        if (!Icons.TryGetValue(id, out var t))
        {
            var img = Achievements.Info(id).image;
            Icons[id] = t = img == "" ? null
                : img.StartsWith("annex:") ? TextureCache.Load(ProjectSettings.GlobalizePath($"res://assets/annex/{img[6..]}.png"), false)
                : TextureCache.Load(GamePaths.Resolve($"GFX\\menu\\achievements\\{img}.jpg"), false);
        }
        return t;
    }
    public static Texture2D? Locked => _locked ??= TextureCache.Load(GamePaths.Resolve(@"GFX\menu\achievements\achvlocked.jpg"), false);

    /// <summary>DrawFrame: menuwhite edge, menublack inside.</summary>
    public static void Frame(CanvasItem c, Rect2 r, float border)
    {
        _white ??= TextureCache.Load(GamePaths.Resolve(@"GFX\menu\menuwhite.jpg"), false);
        _black ??= TextureCache.Load(GamePaths.Resolve(@"GFX\menu\menublack.jpg"), false);
        if (_white != null) c.DrawTextureRectRegion(_white, r, new Rect2(0, 0, Mathf.Min(r.Size.X, _white.GetWidth()), Mathf.Min(r.Size.Y, _white.GetHeight())));
        else c.DrawRect(r, Colors.White);
        var inner = r.Grow(-border);
        if (_black != null) c.DrawTextureRectRegion(_black, inner, new Rect2(0, 0, Mathf.Min(inner.Size.X, _black.GetWidth()), Mathf.Min(inner.Size.Y, _black.GetHeight())));
        else c.DrawRect(inner, Colors.Black);
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var fontPath = GamePaths.Resolve(@"GFX\font\cour\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; }
        _font ??= ThemeDB.FallbackFont;
    }

    public override void _Process(double delta)
    {
        // --achvtest=<png prefix>: unlock the longest-named ones, shoot the pop-ups, then the pause
        // menu's tooltip for the longest description, and quit
        if (_test != null && !GetTree().Paused | _testF > 0)
        {
            _testF++;
            if (_testF == 60) { Achievements.Give(Achievements.Chess007Expert); Achievements.Give(Achievements.A1123); Achievements.Give(Achievements.Console); }
            if (_testF == 160) GetViewport().GetTexture().GetImage().SavePng(_test + "_popup.png");
            if (_testF == 170 && GetTree().Root.FindChild("PauseMenu", true, false) is PauseMenu pm)
            {
                int longest = 0;
                for (int i = 0; i < Achievements.Max; i++) if (Achievements.Info(i).desc.Length > Achievements.Info(longest).desc.Length) longest = i;
                pm.ShowAchievements(longest);
            }
            if (_testF == 200) { GetViewport().GetTexture().GetImage().SavePng(_test + "_tip.png"); GetTree().Quit(); }
        }
        while (Achievements.Pending.Count > 0) _msgs.Add(new Msg { Id = Achievements.Pending.Dequeue(), Order = _order++ });
        float fps = (float)delta * 70f, scale = GetViewportRect().Size.Y / 768f, width = 264 * scale;
        for (int i = _msgs.Count - 1; i >= 0; i--)
        {
            var m = _msgs[i];
            if (m.Time > 0 && m.Time < 70 * 7) { m.Time += fps; m.X = Mathf.Max(m.X - 4 * fps * scale, -width); }
            else if (m.Time >= 70 * 7) m.Time = -1;
            else if (m.Time == -1) { if (m.X < 0) m.X = Mathf.Min(m.X + 4 * fps * scale, 0); else _msgs.RemoveAt(i); }
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        var screen = GetViewportRect().Size;
        float scale = screen.Y / 768f, w = 264 * scale, h = 84 * scale;
        foreach (var m in _msgs)
        {
            float x = screen.X + m.X, y = screen.Y - h;
            foreach (var o in _msgs) if (o != m && o.Order > m.Order) y -= h;
            Frame(this, new Rect2(x, y, w, h), 3 * scale);
            var icon = new Rect2(x + 10 * scale, y + 10 * scale, 64 * scale, 64 * scale);
            DrawRect(icon, Colors.Black);
            if (Icon(m.Id) is { } t) DrawTextureRect(t, icon, false);
            DrawRect(icon, new Color(50 / 255f, 50 / 255f, 50 / 255f), false, 1);
            // the longest names don't fit at CB's size: step the text down until it sits inside the frame
            string text = "Achievement Unlocked - " + Achievements.Info(m.Id).name;
            float tw = w - 94 * scale, th = h - 18 * scale;
            int size = (int)(16 * scale) + 2;
            while (size > 8 && _font!.GetMultilineStringSize(text, HorizontalAlignment.Left, tw, size).Y > th) size--;
            DrawMultilineString(_font!, new Vector2(x + 84 * scale, y + 8 * scale + size * 0.9f), text,
                HorizontalAlignment.Left, tw, size, -1, Colors.White);
        }
    }
}
