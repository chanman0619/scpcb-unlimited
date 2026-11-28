using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// The in-game menu (Esc): pausemenu.jpg with RESUME, OPTIONS (mouse/invert/volumes),
/// QUIT TO MENU and QUIT GAME. The tree is paused while it's open.
/// </summary>
public partial class PauseMenu : Control
{
    public bool Open { get; private set; }
    /// <summary>Before leaving the game (Keter saves on quit).</summary>
    public System.Action? OnQuit;
    Texture2D? _bg;
    Font? _font;
    bool _options, _achv, _clicked, _held;
    int _achvPage;
    int _dragging = -1;
    Vector2 _mouse;
    float S => GetViewportRect().Size.Y / 1024f;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _bg = TextureCache.LoadImageAny(GamePaths.Resolve(@"GFX\menu\pausemenu.jpg")) is { } i ? ImageTexture.CreateFromImage(i) : null;
        var fontPath = GamePaths.Resolve(@"GFX\font\cour\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; }
        _font ??= ThemeDB.FallbackFont;
    }

    public void Toggle()
    {
        Open = !Open;
        _options = false; _achv = false;
        GetTree().Paused = Open;
        MouseFilter = Open ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        Input.MouseMode = Open ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        if (!Open) GameSettings.Save();
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (!Open) return;
        if (e is InputEventMouseMotion mm) _mouse = mm.Position;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) { _mouse = mb.Position; if (mb.Pressed) _clicked = true; _held = mb.Pressed; if (!mb.Pressed) _dragging = -1; }
        AcceptEvent();
        QueueRedraw();
    }

    void Txt(Vector2 p, string s, bool centre = false, int size = 19)
    {
        int px = (int)(size * S) + 4;
        var sz = _font!.GetStringSize(s, HorizontalAlignment.Left, -1, px);
        DrawString(_font, centre ? p - new Vector2(sz.X / 2, -sz.Y / 4) : p + new Vector2(0, sz.Y * 0.8f), s, HorizontalAlignment.Left, -1, px, Colors.White);
    }

    bool Button(Rect2 r, string label)
    {
        DrawRect(r, Colors.White, false, 2);
        bool over = r.HasPoint(_mouse);
        if (over) DrawRect(r.Grow(-2), new Color(0.15f, 0.15f, 0.15f));
        Txt(r.GetCenter(), label, true, 24);
        if (over && _clicked) { _clicked = false; Sfx.Play2D(this, @"SFX\Interact\Button.ogg"); return true; }
        return false;
    }

    float Slider(int id, Vector2 p, float width, float value)
    {
        var bar = new Rect2(p, new Vector2(width, 20 * S));
        DrawRect(bar, Colors.White, false, 2);
        DrawRect(new Rect2(p.X + value * width - 4 * S, p.Y - 4 * S, 8 * S, 28 * S), Colors.White);
        if (_clicked && bar.Grow(6 * S).HasPoint(_mouse)) { _dragging = id; _clicked = false; }
        if (_dragging == id && _held) value = Mathf.Clamp((_mouse.X - p.X) / width, 0, 1);
        return value;
    }

    /// <summary>The achievements grid: four to a row, three rows a page, the locked image until unlocked,
    /// name and description under the mouse.</summary>
    void DrawAchievements(float x, float y, float w)
    {
        float icon = 80 * S, gap = (w - 4 * icon) / 3;
        int pages = (ScpcbD.Core.Achievements.Max + 11) / 12;
        string? tip = null, tipDesc = null;
        for (int k = 0; k < 12; k++)
        {
            int id = _achvPage * 12 + k;
            if (id >= ScpcbD.Core.Achievements.Max) break;
            var r = new Rect2(x + (k % 4) * (icon + gap), y + (k / 4) * (icon + 20 * S), icon, icon);
            DrawRect(r, Colors.Black);
            bool on = ScpcbD.Core.Achievements.Unlocked[id];
            if ((on ? AchievementPopups.Icon(id) : AchievementPopups.Locked) is { } t) DrawTextureRect(t, r, false);
            DrawRect(r, new Color(0.2f, 0.2f, 0.2f), false, 2);
            if (r.HasPoint(_mouse)) { var info = ScpcbD.Core.Achievements.Info(id); tip = info.name; tipDesc = info.desc; }
        }
        Txt(new Vector2(x + w / 2, y + 330 * S), $"{ScpcbD.Core.Achievements.Count}/{ScpcbD.Core.Achievements.Max} unlocked   page {_achvPage + 1}/{pages}", true, 16);
        if (_achvPage > 0 && Button(new Rect2(x, y + 310 * S, 50 * S, 40 * S), "<")) _achvPage--;
        if (_achvPage < pages - 1 && Button(new Rect2(x + w - 50 * S, y + 310 * S, 50 * S, 40 * S), ">")) _achvPage++;
        if (tip != null)
        {
            var box = new Rect2(_mouse + new Vector2(16, 16), new Vector2(380 * S, 70 * S));
            DrawRect(box, new Color(0, 0, 0, 0.9f)); DrawRect(box, Colors.White, false, 1);
            Txt(box.Position + new Vector2(8, 4), tip, false, 18);
            Txt(box.Position + new Vector2(8, 34 * S), tipDesc ?? "", false, 14);
        }
    }

    public override void _Draw()
    {
        if (!Open) return;
        var screen = GetViewportRect().Size;
        DrawRect(new Rect2(Vector2.Zero, screen), new Color(0, 0, 0, 0.6f));
        var size = (_bg?.GetSize() ?? new Vector2(600, 700)) * S;
        var at = screen / 2 - size / 2;
        if (_bg != null) DrawTextureRect(_bg, new Rect2(at, size), false);
        float x = at.X + 132 * S, y = at.Y + 122 * S, w = 430 * S, h = 60 * S;
        Txt(new Vector2(at.X + size.X / 2, at.Y + 70 * S), _options ? "OPTIONS" : _achv ? "ACHIEVEMENTS" : "PAUSED", true, 40);
        if (_achv)
        {
            DrawAchievements(x, y, w);
            if (Button(new Rect2(x, y + 400 * S, w, h), "BACK")) _achv = false;
        }
        else if (_options)
        {
            Txt(new Vector2(x, y), "Mouse sensitivity:");
            GameSettings.MouseSensitivity = 0.25f + 1.75f * Slider(0, new Vector2(x + 240 * S, y), 180 * S, (GameSettings.MouseSensitivity - 0.25f) / 1.75f);
            Txt(new Vector2(x, y + 50 * S), "Invert mouse Y-axis:");
            var tick = new Rect2(x + 240 * S, y + 50 * S, 20 * S, 20 * S);
            DrawRect(tick, Colors.White, GameSettings.InvertMouse);
            if (_clicked && tick.HasPoint(_mouse)) { GameSettings.InvertMouse = !GameSettings.InvertMouse; _clicked = false; }
            Txt(new Vector2(x, y + 100 * S), "Music volume:");
            GameSettings.MusicVolume = Slider(1, new Vector2(x + 240 * S, y + 100 * S), 180 * S, GameSettings.MusicVolume);
            Txt(new Vector2(x, y + 150 * S), "Sound volume:");
            GameSettings.SoundVolume = Slider(2, new Vector2(x + 240 * S, y + 150 * S), 180 * S, GameSettings.SoundVolume);
            GameSettings.Apply();
            if (Button(new Rect2(x, y + 230 * S, w, h), "BACK")) { _options = false; GameSettings.Save(); }
        }
        else
        {
            if (Button(new Rect2(x, y, w, h), "RESUME")) { _clicked = false; Toggle(); return; }
            if (Button(new Rect2(x, y + 75 * S, w, h), "ACHIEVEMENTS")) { _achv = true; _achvPage = 0; }
            if (Button(new Rect2(x, y + 150 * S, w, h), "OPTIONS")) _options = true;
            if (Button(new Rect2(x, y + 225 * S, w, h), "QUIT TO MENU"))
            {
                OnQuit?.Invoke();
                GameSettings.Launch = false;
                GetTree().Paused = false;
                GetTree().ReloadCurrentScene();
            }
            if (Button(new Rect2(x, y + 300 * S, w, h), "QUIT GAME")) { OnQuit?.Invoke(); GetTree().Quit(); }
        }
        _clicked = false;
    }
}
