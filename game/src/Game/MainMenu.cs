using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// UpdateMainMenu (Menu.bb): back.jpg with SCP-173 flickering in the corner and the stray lines
/// ("DON'T BLINK", "NIL"...), the scptext logo, and the tabs: the four main buttons, NEW GAME
/// (name, map seed, intro, difficulty, START), LOAD GAME and OPTIONS. Laid out in CB's 1024-high
/// menu units (MenuScale = screen height / 1024).
/// </summary>
public partial class MainMenu : Control
{
    Texture2D? _back, _173, _text, _white, _black;
    Font? _font, _fontBig;
    int _tab; // 0 main, 1 new game, 2 load game, 3 options
    float _blinkTimer0 = 5000, _blinkDur0 = 300, _blinkTimer1 = 750, _blinkDur1 = 20;
    float _strX, _strY;
    string _str = "";
    LineEdit _name = null!, _seed = null!;
    int _difficulty;
    Vector2 _mouse;
    bool _clicked, _held;
    int _dragging = -1;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b) => Rng.Next(a, b + 1);

    float S => GetViewportRect().Size.Y / 1024f;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GameSettings.SetDeaf(false);
        Texture2D? Img(string p) => TextureCache.LoadImageAny(GamePaths.Resolve(p)) is { } i ? ImageTexture.CreateFromImage(i) : null;
        _back = Img(@"GFX\menu\back.jpg");
        _173 = Img(@"GFX\menu\173back.jpg");
        _text = TextureCache.LoadMasked(GamePaths.Resolve(@"GFX\menu\scptext.jpg"), 0, 0, 0);
        _white = Img(@"GFX\menu\menuwhite.jpg");
        _black = Img(@"GFX\menu\menublack.jpg");
        var fontPath = GamePaths.Resolve(@"GFX\font\cour\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; _fontBig = ff; }
        _font ??= ThemeDB.FallbackFont; _fontBig ??= ThemeDB.FallbackFont;
        _name = MakeEdit(GameSettings.LaunchName, 15);
        _seed = MakeEdit(RandomSeed(), 15);
        _difficulty = GameSettings.LaunchDifficulty;
        if (System.Linq.Enumerable.FirstOrDefault(OS.GetCmdlineUserArgs(), a => a.StartsWith("--menutab=")) is { } t) _tab = int.Parse(t[10..]);
        Sfx.Play2D(this, @"SFX\Music\Menu.ogg");
    }

    LineEdit MakeEdit(string text, int max)
    {
        var e = new LineEdit { Text = text, MaxLength = max, Visible = false };
        var sb = new StyleBoxFlat { BgColor = Colors.Black, BorderColor = Colors.White };
        sb.SetBorderWidthAll(2);
        e.AddThemeStyleboxOverride("normal", sb);
        e.AddThemeStyleboxOverride("focus", sb);
        if (_font != null) e.AddThemeFontOverride("font", _font);
        AddChild(e);
        return e;
    }

    /// <summary>The New Game tab's suggested seed: one of CB's words, or random letters and digits.</summary>
    static string RandomSeed()
    {
        string[] named = { "NIL", "NO", "d9341", "5CP_I73", "DONTBLINK", "CRUNCH", "die", "HTAED", "rustledjim", "larry", "JORGE", "dirtymetal", "whatpumpkin" };
        if (Rand(1, 15) <= named.Length) return named[Rand(0, named.Length - 1)];
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < Rand(4, 8); i++) sb.Append(Rand(1, 3) == 1 ? (char)('0' + Rand(0, 9)) : (char)Rand(97, 122));
        return sb.ToString();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) _mouse = mm.Position;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            _mouse = mb.Position;
            if (mb.Pressed) _clicked = true;
            _held = mb.Pressed;
            if (!mb.Pressed) _dragging = -1;
            ReleaseFocusUnlessEdit();
        }
    }

    void ReleaseFocusUnlessEdit()
    {
        foreach (var le in new[] { _name, _seed })
            if (!le.GetGlobalRect().HasPoint(_mouse)) le.ReleaseFocus();
    }

    public override void _Process(double delta)
    {
        float fps = (float)delta * 70f;
        _blinkTimer1 -= fps;
        if (_blinkTimer1 < 0)
        {
            _blinkTimer1 = Rand(700, 800); _blinkDur1 = Rand(10, 35);
            _strX = Rand(700, 1000); _strY = Rand(100, 600);
            _str = Rand(0, 22) switch
            {
                0 or 2 or 3 => "DON'T BLINK", 4 or 5 => "Secure. Contain. Protect.", 6 or 7 or 8 => "You want happy endings? Fuck you.",
                9 or 10 or 11 => "Sometimes we would have had time to scream.", 12 or 19 => "NIL", 13 => "NO",
                14 => "black white black white black white gray", 15 => "Stone does not care", 16 => "9341",
                17 => "It controls the doors", 18 => "e8m106]af173o+079m895w914", 20 => "It has taken over everything",
                21 => "The spiral is growing", 22 => "\"Some kind of gestalt effect due to massive reality damage.\"", _ => "",
            };
        }
        if (Rand(1, 300) == 1) { _blinkTimer0 = Rand(4000, 8000); _blinkDur0 = Rand(200, 500); }
        QueueRedraw();
    }

    // ---------------------------------------------------------------- drawing helpers (DrawFrame, DrawButton, DrawTick, SlideBar)

    void Frame(Rect2 r)
    {
        if (_white != null) DrawTextureRectRegion(_white, r, new Rect2(0, 0, Mathf.Min(r.Size.X, _white.GetWidth()), Mathf.Min(r.Size.Y, _white.GetHeight())));
        else DrawRect(r, Colors.White);
        var inner = r.Grow(-3 * S);
        if (_black != null) DrawTextureRectRegion(_black, inner, new Rect2(0, 0, Mathf.Min(inner.Size.X, _black.GetWidth()), Mathf.Min(inner.Size.Y, _black.GetHeight())));
        else DrawRect(inner, Colors.Black);
    }

    void Text(Vector2 p, string s, bool big = false, bool centre = false, Color? c = null)
    {
        var f = big ? _fontBig! : _font!;
        int size = (int)((big ? 58 : 19) * S) + 4;
        var sz = f.GetStringSize(s, HorizontalAlignment.Left, -1, size);
        var at = centre ? p - new Vector2(sz.X / 2, -sz.Y / 4) : p + new Vector2(0, sz.Y * 0.8f);
        DrawString(f, at, s, HorizontalAlignment.Left, -1, size, c ?? Colors.White);
    }

    bool Button(Rect2 r, string label, bool big = true)
    {
        Frame(r);
        bool over = r.HasPoint(_mouse);
        if (over) DrawRect(r.Grow(-3 * S), new Color(0.12f, 0.12f, 0.12f));
        Text(r.GetCenter(), label, big, true);
        if (over && _clicked) { _clicked = false; Sfx.Play2D(this, @"SFX\Interact\Button.ogg"); return true; }
        return false;
    }

    bool Tick(Vector2 p, bool on)
    {
        var r = new Rect2(p, new Vector2(20, 20) * S);
        Frame(r);
        if (on) DrawRect(r.Grow(-5 * S), Colors.White);
        if (r.HasPoint(_mouse) && _clicked) { _clicked = false; Sfx.Play2D(this, @"SFX\Interact\Button.ogg"); return !on; }
        return on;
    }

    float Slider(int id, Vector2 p, float width, float value)
    {
        var bar = new Rect2(p, new Vector2(width, 20 * S));
        DrawRect(bar, Colors.White, false, 2);
        float x = p.X + value * width;
        DrawRect(new Rect2(x - 4 * S, p.Y - 4 * S, 8 * S, 28 * S), Colors.White);
        if (_clicked && bar.Grow(6 * S).HasPoint(_mouse)) { _dragging = id; _clicked = false; }
        if (_dragging == id && _held) value = Mathf.Clamp((_mouse.X - p.X) / width, 0, 1);
        return value;
    }

    public override void _Draw()
    {
        var screen = GetViewportRect().Size;
        DrawRect(new Rect2(Vector2.Zero, screen), Colors.Black);
        if (_back != null) DrawTextureRect(_back, new Rect2(Vector2.Zero, _back.GetSize() * S), false);
        if (_173 != null && (Time.GetTicksMsec() % (ulong)Mathf.Max(_blinkTimer0, 1)) >= (ulong)Rand(0, (int)_blinkDur0))
            DrawTextureRect(_173, new Rect2(screen - _173.GetSize() * S, _173.GetSize() * S), false);
        if (_blinkTimer1 < _blinkDur1) Text(new Vector2(_strX + Rand(-5, 5), _strY + Rand(-5, 5)) * S, _str, false, true, new Color(0.2f, 0.2f, 0.2f));
        if (_text != null) DrawTextureRect(_text, new Rect2(new Vector2(screen.X / 2 - _text.GetWidth() * S / 2, screen.Y - 20 * S - _text.GetHeight() * S), _text.GetSize() * S), false);

        _name.Visible = _seed.Visible = _tab == 1;
        float x = 159 * S, y = 286 * S, w = 400 * S, h = 70 * S;
        if (_tab == 0)
        {
            string[] labels = { "NEW GAME", "LOAD GAME", "OPTIONS", "QUIT" };
            for (int i = 0; i < 4; i++)
                if (Button(new Rect2(x, (286 + 100 * i) * S, w, h), labels[i]))
                {
                    if (i == 3) GetTree().Quit();
                    else _tab = i + 1;
                    _saves = null;
                    if (_tab == 1) _seed.Text = RandomSeed();
                }
            _clicked = false;
            return;
        }
        Frame(new Rect2(x, y, w, h));
        if (Button(new Rect2(x + w + 20 * S, y, 580 * S - w - 20 * S, h), "BACK", false))
        {
            if (_tab == 3) GameSettings.Save();
            _tab = 0; _clicked = false; return;
        }
        Text(new Vector2(x + w / 2, y + h / 2), _tab switch { 1 => "NEW GAME", 2 => "LOAD GAME", _ => "OPTIONS" }, true, true);
        x = 160 * S; y += h + 20 * S; w = 580 * S;
        switch (_tab)
        {
            case 1:
            {
                h = 330 * S;
                Frame(new Rect2(x, y, w, h));
                Text(new Vector2(x + 20 * S, y + 20 * S), "Name:");
                Place(_name, new Rect2(x + 150 * S, y + 15 * S, 200 * S, 30 * S));
                Text(new Vector2(x + 20 * S, y + 60 * S), "Map seed:");
                Place(_seed, new Rect2(x + 150 * S, y + 55 * S, 200 * S, 30 * S));
                Text(new Vector2(x + 20 * S, y + 110 * S), "Enable intro sequence:");
                GameSettings.IntroEnabled = Tick(new Vector2(x + 340 * S, y + 110 * S), GameSettings.IntroEnabled);
                Text(new Vector2(x + 20 * S, y + 150 * S), "Difficulty:");
                (string name, Color c)[] diffs = { ("Safe", new Color(0, 1, 0)), ("Euclid", new Color(1, 1, 0)), ("Keter", new Color(1, 0, 0)) };
                for (int i = 0; i < 3; i++)
                {
                    if (Tick(new Vector2(x + 20 * S, y + (180 + 30 * i) * S), _difficulty == i)) _difficulty = i;
                    Text(new Vector2(x + 60 * S, y + (180 + 30 * i) * S), diffs[i].name, false, false, diffs[i].c);
                }
                string[] rule = { "Save anywhere (F5).", "Save at monitors (F5).", "Saves on quit only;", };
                Text(new Vector2(x + 200 * S, y + 180 * S + 30 * S * _difficulty), rule[_difficulty], false, false, new Color(0.6f, 0.6f, 0.6f));
                if (_difficulty == 2) Text(new Vector2(x + 200 * S, y + 270 * S), "death deletes it.", false, false, new Color(0.6f, 0.6f, 0.6f));
                if (Button(new Rect2(x + 420 * S, y + h + 20 * S, 160 * S, 70 * S), "START", false))
                {
                    GameSettings.LaunchName = _name.Text == "" ? "untitled" : _name.Text;
                    GameSettings.LaunchSeed = _seed.Text;
                    GameSettings.LaunchDifficulty = _difficulty;
                    GameSettings.Launch = true;
                    GameSettings.LaunchLoad = "";
                    GameRoot.LastSeed = null;
                    GameSettings.Save();
                    GetTree().ReloadCurrentScene();
                }
                break;
            }
            case 2:
                LoadTab(x, y, w);
                break;
            default:
            {
                h = 300 * S;
                Frame(new Rect2(x, y, w, h));
                Text(new Vector2(x + 20 * S, y + 30 * S), "Mouse sensitivity:");
                GameSettings.MouseSensitivity = 0.25f + 1.75f * Slider(0, new Vector2(x + 310 * S, y + 30 * S), 200 * S, (GameSettings.MouseSensitivity - 0.25f) / 1.75f);
                Text(new Vector2(x + 20 * S, y + 80 * S), "Invert mouse Y-axis:");
                GameSettings.InvertMouse = Tick(new Vector2(x + 310 * S, y + 80 * S), GameSettings.InvertMouse);
                Text(new Vector2(x + 20 * S, y + 130 * S), "Music volume:");
                GameSettings.MusicVolume = Slider(1, new Vector2(x + 310 * S, y + 130 * S), 200 * S, GameSettings.MusicVolume);
                Text(new Vector2(x + 20 * S, y + 180 * S), "Sound volume:");
                GameSettings.SoundVolume = Slider(2, new Vector2(x + 310 * S, y + 180 * S), 200 * S, GameSettings.SoundVolume);
                GameSettings.Apply();
                break;
            }
        }
        _clicked = false;
    }

    List<(string path, SaveData data)>? _saves;
    int _loadPage;

    /// <summary>LOAD GAME: the saves, newest first, five to a page, each with LOAD and DELETE.</summary>
    void LoadTab(float x, float y, float w)
    {
        _saves ??= SaveData.List();
        float h = 430 * S;
        Frame(new Rect2(x, y, w, h));
        if (_saves.Count == 0) { Text(new Vector2(x + w / 2, y + h / 2), "No saved games.", false, true); return; }
        string[] diff = { "Safe", "Euclid", "Keter" };
        int pages = (_saves.Count + 4) / 5;
        _loadPage = Mathf.Clamp(_loadPage, 0, pages - 1);
        for (int i = 0; i < 5; i++)
        {
            int k = _loadPage * 5 + i;
            if (k >= _saves.Count) break;
            var (path, sd) = _saves[k];
            float ry = y + (20 + 80 * i) * S;
            Frame(new Rect2(x + 20 * S, ry, w - 40 * S, 70 * S));
            Text(new Vector2(x + 30 * S, ry + 6 * S), sd.Name);
            Text(new Vector2(x + 30 * S, ry + 36 * S), $"{sd.Date}  {diff[Mathf.Clamp(sd.Difficulty, 0, 2)]}  seed {sd.Seed}", false, false, new Color(0.7f, 0.7f, 0.7f));
            if (Button(new Rect2(x + w - 240 * S, ry + 6 * S, 100 * S, 28 * S), "LOAD", false))
            {
                GameSettings.LaunchLoad = path;
                GameSettings.Launch = true;
                GameRoot.LastSeed = null;
                GetTree().ReloadCurrentScene();
                return;
            }
            if (Button(new Rect2(x + w - 130 * S, ry + 6 * S, 100 * S, 28 * S), "DELETE", false))
            {
                DirAccess.RemoveAbsolute(path);
                _saves = null;
                return;
            }
        }
        if (pages > 1)
        {
            if (_loadPage > 0 && Button(new Rect2(x, y + h + 20 * S, 60 * S, 50 * S), "<", false)) _loadPage--;
            Text(new Vector2(x + w / 2, y + h + 45 * S), $"Page {_loadPage + 1}/{pages}", false, true);
            if (_loadPage < pages - 1 && Button(new Rect2(x + w - 60 * S, y + h + 20 * S, 60 * S, 50 * S), ">", false)) _loadPage++;
        }
    }

    static void Place(Control c, Rect2 r) { c.Position = r.Position; c.Size = r.Size; }
}
