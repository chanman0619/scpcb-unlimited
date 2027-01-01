using System.Collections.Generic;
using System.Linq;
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
    Texture2D? _back, _173, _text, _white, _black, _unlimited;
    Font? _font, _fontBig;
    int _tab; // 0 main, 1 new game, 2 load game, 3 options, 4 new game+, 5 update, 6 co-op, 7 co-op lobby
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
        if (GameRoot.QuitClock.IsRunning) { GD.Print($"quitmenu: menu ready at {GameRoot.QuitClock.ElapsedMilliseconds} ms"); GameRoot.QuitClock.Stop(); if (System.Linq.Enumerable.Any(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--quitmenu-at="))) GetTree().CreateTimer(1).Timeout += () => GetTree().Quit(); }
        TextureCache.StartPrefetch();   // decode last run's game textures in the background while the menu is up
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        GameSettings.MuteEffects = false; GameSettings.SetDeaf(false); GameSettings.Ears(false, 1);
        Texture2D? Img(string p) => TextureCache.LoadImageAny(GamePaths.Resolve(p)) is { } i ? ImageTexture.CreateFromImage(i) : null;
        _back = Img(@"GFX\menu\back.jpg");
        _173 = Img(@"GFX\menu\173back.jpg");
        _text = TextureCache.LoadMasked(GamePaths.Resolve(@"GFX\menu\scptext.jpg"), 0, 0, 0);
        _unlimited = TextureCache.Load(ScpcbD.Core.GamePaths.Res("res://assets/menu/unlimited.png"), false);   // the title (user 2026-12-18): tools/annex_assets/unlimited_logo.py
        _white = Img(@"GFX\menu\menuwhite.jpg");
        _black = Img(@"GFX\menu\menublack.jpg");
        var fontPath = GamePaths.Resolve(@"GFX\font\cour\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; _fontBig = ff; }
        _font ??= ThemeDB.FallbackFont; _fontBig ??= ThemeDB.FallbackFont;
        _name = MakeEdit(GameSettings.LaunchName, 15);
        _seed = MakeEdit(RandomSeed(), 15);
        CoopReady();
        _difficulty = GameSettings.LaunchDifficulty;
        if (System.Linq.Enumerable.FirstOrDefault(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--menudiff=")) is { } md) _difficulty = int.Parse(md[11..]);   // screenshot test
        if (System.Linq.Enumerable.FirstOrDefault(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--menutab=")) is { } t) { if (t == "--menutab=coopbeta") _coopWarn = true; else _tab = int.Parse(t[10..]); }
        if (System.Linq.Enumerable.FirstOrDefault(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--optpage=")) is { } op) _optPage = int.Parse(op[10..]);
        if (System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--menucontrols")) _optPage = 1;
        if (System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--padbinds")) PadBindsOpen = true;   // screenshot hook
        // the update check (user 2026-12-19): --update (the Start menu's "Check for updates" shortcut) opens the
        // UPDATE page and checks now; otherwise one quiet check per run, if the GENERAL option is on
        if (System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--update")) { _tab = 5; Updater.Check(); }
        else Updater.CheckOnStartup();
        if (System.Linq.Enumerable.FirstOrDefault(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--updatescroll=")) is { } us) _notesScroll = int.Parse(us[15..]);   // screenshot test
        // the menu theme loops (CB's LoopSound), at the music volume; it was a one-shot sound, so it stopped
        // after one play (user report 2026-12-09)
        var abs = GamePaths.Resolve(@"SFX\Music\Menu.ogg");
        if (System.IO.File.Exists(abs))
        {
            var ms = AudioStreamOggVorbis.LoadFromFile(abs);
            ms.Loop = true;
            _menuMusic = new AudioStreamPlayer { Stream = ms, Bus = "Music", VolumeDb = Mathf.LinearToDb(Mathf.Max(GameSettings.MusicVolume, 0.0001f)) };
            AddChild(_menuMusic);
            _menuMusic.Play();
        }
    }

    AudioStreamPlayer? _menuMusic;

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

    /// <summary>The New Game tab's (and the lobby's) suggested seed: a random string of letters (either case) and digits.
    /// CB's named seeds (DONTBLINK, larry...) are no longer mixed in (user 2026-12-21: "any random string").</summary>
    static string RandomSeed()
    {
        // 12-15 characters: CB's seed number layers each character one bit up, so short
        // seeds only reach 16,384 maps; this length reaches all 2,097,152 a typed seed can
        const string chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var sb = new System.Text.StringBuilder();
        int len = Rand(12, 15);
        for (int i = 0; i < len; i++) sb.Append(chars[Rand(0, chars.Length - 1)]);
        return sb.ToString();
    }

    static readonly bool PadMenuLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--padmenutest") >= 0;
    public override void _GuiInput(InputEvent e)
    {
        if (PadMenuLog && (e is InputEventMouseButton || e is InputEventMouseMotion mm0 && mm0.Relative.LengthSquared() > 25)) GD.Print($"padmenu: menu got {e.GetType().Name} at {(e as InputEventMouse)!.Position}" + (e is InputEventMouseButton b0 ? $" {b0.ButtonIndex} {b0.Pressed}" : ""));
        if (e is InputEventMouseMotion mm) _mouse = mm.Position;
        // the UPDATE page's change list scrolls with the wheel (clamped where it's drawn)
        if (_tab == 5 && e is InputEventMouseButton { Pressed: true } wb)
        {
            if (wb.ButtonIndex == MouseButton.WheelUp) _notesScroll -= 3;
            if (wb.ButtonIndex == MouseButton.WheelDown) _notesScroll += 3;
        }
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

    int _shotFrames;
    public override void _Process(double delta)
    {
        // --menushot=PATH: the menu as it stands a second in, saved, then quit (tests)
        // --menushot-at=N: at frame N instead, and without quitting when --menushot-stay is given (co-op lobby shots)
        int shotAt = System.Linq.Enumerable.FirstOrDefault(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--menushot-at=")) is { } sa ? int.Parse(sa[14..]) : 90;
        if (++_shotFrames == shotAt && System.Linq.Enumerable.FirstOrDefault(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--menushot=")) is { } ms)
        { GetViewport().GetTexture().GetImage().SavePng(ms[11..]); if (!System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--menushot-stay")) GetTree().Quit(); }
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

    void Text(Vector2 p, string s, bool big = false, bool centre = false, Color? c = null, int px = 0, float maxW = -1)
    {
        var f = big ? _fontBig! : _font!;
        int size = px > 0 ? (int)(px * S) + 4 : (int)((big ? 58 : 19) * S) + 4;
        var sz = f.GetStringSize(s, HorizontalAlignment.Left, -1, size);
        // too wide for its space: a smaller size until it fits
        while (maxW > 0 && sz.X > maxW && size > 8) { size--; sz = f.GetStringSize(s, HorizontalAlignment.Left, -1, size); }
        var at = centre ? p - new Vector2(sz.X / 2, -sz.Y / 4) : p + new Vector2(0, sz.Y * 0.8f);
        DrawString(f, at, s, HorizontalAlignment.Left, -1, size, c ?? Colors.White);
    }

    bool Button(Rect2 r, string label, bool big = true, int px = 0)
    {
        Gamepad.Target(r);
        Frame(r);
        bool over = r.HasPoint(_mouse);
        if (over) DrawRect(r.Grow(-3 * S), new Color(0.12f, 0.12f, 0.12f));
        Text(r.GetCenter(), label, big, true, null, px, r.Size.X - (big ? 44 : 24) * S);   // a long label shrinks to fit its button (with a margin)
        if (over && _clicked) { _clicked = false; Sfx.Play2D(this, @"SFX\Interact\Button.ogg"); return true; }
        return false;
    }

    /// <summary>The last game crashed: where its report is (CrashReport).</summary>
    void CrashNotice(Vector2 screen, string path)
    {
        var r = new Rect2(screen.X - 640 * S, 286 * S, 580 * S, 230 * S);
        Frame(r);
        float tx = r.Position.X + 20 * S, ty = r.Position.Y + 18 * S, tw = r.Size.X - 40 * S;
        Text(new Vector2(tx, ty), "THE GAME CLOSED UNEXPECTEDLY LAST TIME", false, false, new Color(1, 0.35f, 0.3f), 0, tw);
        Text(new Vector2(tx, ty + 36 * S), "A crash report was saved. Please attach it when you", false, false, null, 16, tw);
        Text(new Vector2(tx, ty + 60 * S), "report the bug:", false, false, null, 16, tw);
        Text(new Vector2(tx, ty + 90 * S), System.IO.Path.GetFileName(path), false, false, new Color(0.6f, 0.9f, 0.6f), 16, tw);
        float by = r.End.Y - 66 * S;
        if (Button(new Rect2(tx, by, 260 * S, 48 * S), "OPEN FOLDER", false)) ScpcbD.Core.CrashReport.OpenFolder();
        if (Button(new Rect2(r.End.X - 20 * S - 200 * S, by, 200 * S, 48 * S), "DISMISS", false)) ScpcbD.Core.CrashReport.Pending = null;
    }

    bool _coopWarn, _coopWarnTick;

    /// <summary>Shown when CO-OP is picked from the main menu (user 2026-12-21): co-op is in beta. CONTINUE goes on to the
    /// CO-OP page, BACK returns to the menu; "Do not show again" is saved and skips it from then on.</summary>
    void CoopBetaNotice()
    {
        float x = 159 * S, w = 580 * S;
        var r = new Rect2(x, 286 * S, w, 320 * S);
        Frame(r);
        float tx = r.Position.X + 20 * S, ty = r.Position.Y + 18 * S, tw = r.Size.X - 40 * S;
        Text(new Vector2(tx, ty), "MULTIPLAYER IS IN BETA", false, false, new Color(1, 0.35f, 0.3f), 0, tw);
        string[] lines = { "Multiplayer is still being worked on and", "may not have complete functionality", "yet. Some things may not work for", "every player, and you may run into bugs." };
        for (int i = 0; i < lines.Length; i++) Text(new Vector2(tx, ty + (40 + 24 * i) * S), lines[i], false, false, null, 16, tw);
        Text(new Vector2(tx, ty + 144 * S), "Please report any problems you find.", false, false, null, 16, tw);
        _coopWarnTick = Tick(new Vector2(tx, ty + 184 * S), _coopWarnTick);
        Text(new Vector2(tx + 32 * S, ty + 184 * S), "Do not show again", false, false, null, 16, tw);
        float by = r.End.Y - 66 * S;
        if (Button(new Rect2(tx, by, 200 * S, 48 * S), "BACK", false)) _coopWarn = false;
        if (Button(new Rect2(r.End.X - 20 * S - 240 * S, by, 240 * S, 48 * S), "CONTINUE", false))
        {
            _coopWarn = false;
            if (_coopWarnTick) { GameSettings.CoopBetaHide = true; GameSettings.Save(); }
            _tab = 6;
        }
    }

    bool _advanced = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--menuadvanced") >= 0;

    /// <summary>A label and a number with - and + buttons (0..PopMax).</summary>
    int Stepper(Vector2 p, string label, int value)
    {
        Text(p + new Vector2(0, 4 * S), label + ":");
        var minus = new Rect2(p + new Vector2(190 * S, 0), new Vector2(30 * S, 28 * S));
        var plus = new Rect2(p + new Vector2(280 * S, 0), new Vector2(30 * S, 28 * S));
        if (Button(minus, "-", false)) { value--; StartRepeat(label + "-"); }
        Text(p + new Vector2(250 * S, 14 * S), value.ToString(), false, true);
        if (Button(plus, "+", false)) { value++; StartRepeat(label + "+"); }
        // held down: it keeps going, faster the longer it's held, until the button's let go (user 2026-12-11)
        value += Repeat(label + "-", minus) * -1 + Repeat(label + "+", plus);
        return Mathf.Clamp(value, 0, GameSettings.PopMax);
    }

    string? _repeatKey;
    ulong _repeatStart, _repeatLast;
    double _repeatAcc;
    void StartRepeat(string key) { _repeatKey = key; _repeatStart = _repeatLast = Time.GetTicksMsec(); _repeatAcc = 0; }

    /// <summary>Steps to add this frame for a held stepper button: none for the first 0.35 s, then 8 a second
    /// rising to 40 a second over the next two seconds. Stops when the mouse is let go or leaves the button.</summary>
    int Repeat(string key, Rect2 r)
    {
        if (_repeatKey != key) return 0;
        if (!_held || !r.HasPoint(_mouse)) { _repeatKey = null; return 0; }
        ulong now = Time.GetTicksMsec();
        double dt = (now - _repeatLast) / 1000.0, held = (now - _repeatStart) / 1000.0;
        _repeatLast = now;
        if (held < 0.35) return 0;
        double rate = 8 + 32 * Mathf.Clamp((float)(held - 0.35) / 2f, 0, 1);
        _repeatAcc += dt * rate;
        int n = (int)_repeatAcc;
        _repeatAcc -= n;
        return n;
    }

    bool Tick(Vector2 p, bool on)
    {
        var r = new Rect2(p, new Vector2(20, 20) * S);
        Gamepad.Target(r);
        Frame(r);
        if (on) DrawRect(r.Grow(-5 * S), Colors.White);
        if (r.HasPoint(_mouse) && _clicked) { _clicked = false; Sfx.Play2D(this, @"SFX\Interact\Button.ogg"); return !on; }
        return on;
    }

    float Slider(int id, Vector2 p, float width, float value)
    {
        var bar = new Rect2(p, new Vector2(width, 20 * S));
        Gamepad.Target(bar, true);
        value = Gamepad.Nudge(bar, _mouse, value);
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
        // "UNLIMITED" in the same stencil beside back.jpg's "CONTAINMENT BREACH" (back.jpg pixels, scaled with it)
        if (_back != null && _unlimited != null) DrawTextureRect(_unlimited, new Rect2(new Vector2(728, 196) * S, _unlimited.GetSize() * S), false);
        if (_173 != null && (Time.GetTicksMsec() % (ulong)Mathf.Max(_blinkTimer0, 1)) >= (ulong)Rand(0, (int)_blinkDur0))
            DrawTextureRect(_173, new Rect2(screen - _173.GetSize() * S, _173.GetSize() * S), false);
        if (_blinkTimer1 < _blinkDur1) Text(new Vector2(_strX + Rand(-5, 5), _strY + Rand(-5, 5)) * S, _str, false, true, new Color(0.2f, 0.2f, 0.2f));
        if (_text != null) DrawTextureRect(_text, new Rect2(new Vector2(screen.X / 2 - _text.GetWidth() * S / 2, screen.Y - 20 * S - _text.GetHeight() * S), _text.GetSize() * S), false);

        _name.Visible = _seed.Visible = _tab == 1;
        _coopName.Visible = _tab == 6; _coopAddr.Visible = false;   // co-op is Steam only: no address to type
        _lobbySeed.Visible = _tab == 7 && ScpcbD.Net.CoopNet.IsHost && !_lookOpen;
        if (_lookPrev != null) _lookPrev.RenderTargetUpdateMode = _tab == 7 && _lookOpen ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        _lobbyChat.Visible = _lobbyChatShown && _tab == 7; _lobbyChatShown = false;   // LobbyChat places it each frame it's drawn
        float x = 159 * S, y = 286 * S, w = 400 * S, h = 70 * S;
        if (_tab == 0 && ScpcbD.Core.CrashReport.Pending is { } crash) CrashNotice(screen, crash);
        if (_tab == 0 && _coopWarn)
        {
            CoopBetaNotice();
            VersionTag(screen);
            _clicked = false;
            return;
        }
        if (_tab == 0)
        {
            // NEW GAME+ appears once a run has been beaten (user 2026-12-18); tab 4
            _hasBeaten ??= SaveData.List().Any(s => s.data.Cleared);
            var items = new System.Collections.Generic.List<(string label, int tab)> { ("NEW GAME", 1) };
            if (_hasBeaten == true) items.Add(("NEW GAME+", 4));
            items.Add(("LOAD GAME", 2));
            if (GameSettings.CoopOn) items.Add(("MULTIPLAYER", 6));
            items.AddRange(new[] { ("OPTIONS", 3), ("QUIT", -1) });
            for (int i = 0; i < items.Count; i++)
                if (Button(new Rect2(x, (286 + 100 * i) * S, w, h), items[i].label))
                {
                    if (items[i].tab < 0) ScpcbD.Core.FastExit.Quit(GetTree());
                    else if (items[i].tab == 6 && !GameSettings.CoopBetaHide) { _coopWarn = true; _coopWarnTick = false; }   // the beta notice first
                    else _tab = items[i].tab;
                    _saves = null;
                    if (_tab == 1) _seed.Text = RandomSeed();
                }
            // a newer release on GitHub: a button under the list to the UPDATE page
            if (Updater.State == Updater.Phase.Available
                && Button(new Rect2(x, (286 + 100 * items.Count) * S, w, 50 * S), $"UPDATE AVAILABLE: v{Updater.LatestVersion}", false)) _tab = 5;
            VersionTag(screen);
            _clicked = false;
            return;
        }
        Frame(new Rect2(x, y, w, h));
        if (Button(new Rect2(x + w + 20 * S, y, 580 * S - w - 20 * S, h), _tab == 7 ? "LEAVE" : "BACK", false))
        {
            if (_tab == 3) GameSettings.Save();
            if (_tab == 5 && Updater.State == Updater.Phase.Downloading) Updater.Cancel();   // a download never outlives its page
            _waitBind = null;
            if (_tab == 7) { ScpcbD.Net.CoopNet.Leave(); _tab = 6; _clicked = false; return; }   // LEAVE: back to CO-OP
            if (_tab == 6) { ScpcbD.Net.CoopNet.Leave(); _finder?.Close(); _finder = null; }
            _tab = 0; _clicked = false; return;
        }
        Text(new Vector2(x + w / 2, y + h / 2), _tab switch { 1 => "NEW GAME", 2 => "LOAD GAME", 4 => "NEW GAME+", 5 => "UPDATE", 6 => "MULTIPLAYER", 7 => "LOBBY", _ => "OPTIONS" }, true, true, null, 0, w - 20 * S);
        x = 160 * S; y += h + 20 * S; w = 580 * S;
        switch (_tab)
        {
            case 1:
            {
                h = 370 * S;
                Frame(new Rect2(x, y, w, h));
                Text(new Vector2(x + 20 * S, y + 20 * S), "Name:");
                Place(_name, new Rect2(x + 150 * S, y + 15 * S, 200 * S, 30 * S));
                Text(new Vector2(x + 20 * S, y + 60 * S), "Map seed:");
                Place(_seed, new Rect2(x + 150 * S, y + 55 * S, 200 * S, 30 * S));
                // a fresh random seed on demand (user 2026-12-18)
                if (Button(new Rect2(x + 360 * S, y + 52 * S, 130 * S, 36 * S), "RANDOM", false)) _seed.Text = RandomSeed();
                Text(new Vector2(x + 20 * S, y + 110 * S), "Enable intro sequence:");
                GameSettings.IntroEnabled = Tick(new Vector2(x + 340 * S, y + 110 * S), GameSettings.IntroEnabled);
                Text(new Vector2(x + 20 * S, y + 150 * S), "Difficulty:");
                (string name, Color c)[] diffs = { ("Safe", new Color(0, 1, 0)), ("Euclid", new Color(1, 1, 0)), ("Keter", new Color(1, 0, 0)), ("Chaos", new Color(0.75f, 0.2f, 1f)) };
                for (int i = 0; i < 4; i++)
                {
                    if (Tick(new Vector2(x + 20 * S, y + (180 + 30 * i) * S), _difficulty == i)) _difficulty = i;
                    Text(new Vector2(x + 60 * S, y + (180 + 30 * i) * S), diffs[i].name, false, false, diffs[i].c);
                }
                string sk = KeyBinds.Name(KeyBinds.Get("quick_save"));
                string[] rule = { $"Save anywhere ({sk}).", $"Save at monitors ({sk}).", "Saves on quit only;", "No saves: one run." };
                Text(new Vector2(x + 200 * S, y + 180 * S + 30 * S * _difficulty), rule[_difficulty], false, false, new Color(0.6f, 0.6f, 0.6f));
                if (_difficulty == 2) Text(new Vector2(x + 200 * S, y + 264 * S), "death deletes it.", false, false, new Color(0.6f, 0.6f, 0.6f));
                if (_difficulty == 3)
                {
                    Text(new Vector2(x + 200 * S, y + 300 * S), "Every hostile SCP breaks", false, false, new Color(0.6f, 0.6f, 0.6f));
                    Text(new Vector2(x + 200 * S, y + 324 * S), "out; quitting ends it.", false, false, new Color(0.6f, 0.6f, 0.6f));
                }
                // advanced: the population the map starts with
                if (Button(new Rect2(x, y + h + 20 * S, 200 * S, 70 * S), _advanced ? "ADVANCED  <" : "ADVANCED  >", false)) _advanced = !_advanced;
                if (_advanced)
                {
                    var ar = new Rect2(x + w + 20 * S, y, 360 * S, 230 * S);
                    Frame(ar);
                    Text(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 20 * S), "Population:");
                    GameSettings.PopClassD = Stepper(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 65 * S), "Class-D", GameSettings.PopClassD);
                    GameSettings.PopGuards = Stepper(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 105 * S), "Guards", GameSettings.PopGuards);
                    GameSettings.PopScientists = Stepper(new Vector2(ar.Position.X + 20 * S, ar.Position.Y + 145 * S), "Researchers", GameSettings.PopScientists);
                    if (Button(new Rect2(ar.Position.X + 20 * S, ar.Position.Y + 182 * S, 140 * S, 34 * S), "DEFAULTS", false))
                    { GameSettings.PopClassD = 8; GameSettings.PopGuards = 6; GameSettings.PopScientists = 8; }
                    Text(new Vector2(ar.Position.X + 190 * S, ar.Position.Y + 190 * S), $"{GameSettings.PopClassD + GameSettings.PopGuards + GameSettings.PopScientists} people", false, false, new Color(0.6f, 0.6f, 0.6f));
                }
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
            case 4:
                LoadTab(x, y, w, true);
                break;
            case 5:
                UpdateTab(x, y, w);
                break;
            case 6:
                CoopTab(x, y, w);
                break;
            case 7:
                if (_lookOpen && ScpcbD.Net.CoopNet.I is { Started: false }) CharacterTab(x, y, w);
                else { _lookOpen = false; LobbyTab(x, y, w); }
                break;
            default:
                OptionsTab(x, y, w);
                break;
        }
        _clicked = false;
    }

    int _optPage;          // 0 general, 1 controls
    string? _waitBind;     // the action waiting for its new key

    /// <summary>OPTIONS: GENERAL (mouse, audio) and CONTROLS (the key bindings, click one then press a key).
    /// Each row's control sits in one column, centred on its label (user report 2026-12-09: "the options
    /// menu looks offset" - the tick box overlapped its label and the rows didn't line up).</summary>
    void OptionsTab(float x, float y, float w)
    {
        string[] pages = { "GENERAL", "CONTROLS", "VIDEO", "AUDIO", "GAMEPAD" };
        for (int i = 0; i < pages.Length; i++)
        {
            float tw = Mathf.Min(150 * S, w / pages.Length);
            var tr = new Rect2(x + i * tw, y, tw - 6 * S, 40 * S);
            if (Button(tr, pages[i], false, 14)) { _optPage = i; _waitBind = null; PadBindsOpen = false; Gamepad.Capturing = null; }
            if (_optPage == i) DrawRect(new Rect2(tr.Position.X + 8 * S, tr.End.Y - 7 * S, tr.Size.X - 16 * S, 3 * S), Colors.White);
        }
        y += 55 * S;
        float h = _optPage == 0 ? 180 * S : _optPage == 2 ? 430 * S : _optPage == 3 ? 545 * S : _optPage == 4 ? (PadBindsOpen ? 545 * S : 385 * S) : 570 * S;
        Frame(new Rect2(x, y, w, h));
        float col = x + 330 * S, row = 50 * S;
        // a row's label, top-aligned so its centre is cy
        void Label(float cy, string t) => Text(new Vector2(x + 25 * S, cy - 12 * S), t);
        if (_optPage == 0)
        {
            float cy = y + 40 * S;
            Label(cy, "Mouse sensitivity:");
            GameSettings.MouseSensitivity = 0.25f + 1.75f * Slider(0, new Vector2(col, cy - 10 * S), 200 * S, (GameSettings.MouseSensitivity - 0.25f) / 1.75f);
            cy += row; Label(cy, "Invert mouse Y-axis:");
            GameSettings.InvertMouse = Tick(new Vector2(col, cy - 10 * S), GameSettings.InvertMouse);
            cy += row; Label(cy, "Check for updates:");
            GameSettings.CheckUpdates = Tick(new Vector2(col, cy - 10 * S), GameSettings.CheckUpdates);
            if (Button(new Rect2(col + 40 * S, cy - 16 * S, 150 * S, 32 * S), "CHECK NOW", false)) { GameSettings.Save(); _tab = 5; Updater.Check(); }
            return;
        }
        if (_optPage == 3)
        {
            // AUDIO (user 2026-12-18: "put sound settings in the options menu")
            float cy = y + 40 * S;
            float Vol(int id, float c, float v) { Text(new Vector2(col + 150 * S, c - 12 * S), $"{Mathf.RoundToInt(v * 100)}%"); return Slider(id, new Vector2(col, c - 10 * S), 140 * S, v); }
            Label(cy, "Master volume:");
            GameSettings.MasterVolume = Vol(20, cy, GameSettings.MasterVolume);
            cy += row; Label(cy, "Music volume:");
            GameSettings.MusicVolume = Vol(1, cy, GameSettings.MusicVolume);
            if (_menuMusic != null) _menuMusic.VolumeDb = Mathf.LinearToDb(Mathf.Max(GameSettings.MusicVolume, 0.0001f));
            cy += row; Label(cy, "Sound effects:");
            GameSettings.SoundVolume = Vol(2, cy, GameSettings.SoundVolume);
            cy += row; Label(cy, "Mute in background:");
            GameSettings.MuteUnfocused = Tick(new Vector2(col, cy - 10 * S), GameSettings.MuteUnfocused);
            // co-op voice (user 2026-12-20): push to talk or always on, the microphone, the others' volume, and a test
            if (GameSettings.CoopOn) {
            cy += row; Label(cy, "Online voice:");
            if (Button(new Rect2(col, cy - 16 * S, 200 * S, 32 * S), GameSettings.VoiceAlwaysOn ? "ALWAYS ON" : "PUSH TO TALK", false, 15)) GameSettings.VoiceAlwaysOn = !GameSettings.VoiceAlwaysOn;
            cy += row; Label(cy, "Microphone:");
            if (Button(new Rect2(col, cy - 16 * S, 200 * S, 32 * S), Fit(ScpcbD.Net.Voice.MicName(), 18), false, 13)) ScpcbD.Net.Voice.NextMic();
            cy += row; Label(cy, "Voice volume:");
            GameSettings.VoiceVolume = Vol(21, cy, GameSettings.VoiceVolume);
            cy += row; Label(cy, "Microphone test:");
            var voice = ScpcbD.Net.Voice.Ensure(GetTree());
            voice.KeepTest();
            if (Button(new Rect2(col, cy - 16 * S, 200 * S, 32 * S), voice.MicTest ? "STOP" : "TEST (HEAR YOURSELF)", false, 13)) voice.MicTest = !voice.MicTest;
            // the monitor: its own panel beside the options (room for a proper trace)
            ScpcbD.Net.Voice.DrawScope(this, new Rect2(x + w + 20 * S, cy - 150 * S, 420 * S, 170 * S), _font, S);
            }
            GameSettings.Apply();
            cy += row - 6 * S;
            var grey = new Color(0.6f, 0.6f, 0.6f);
            Text(new Vector2(x + 25 * S, cy - 12 * S), "Hold " + ScpcbD.Core.KeyBinds.Name(ScpcbD.Core.KeyBinds.Get("cover_ears")) + " in game to cover your ears:", false, false, grey);
            Text(new Vector2(x + 25 * S, cy + 10 * S), "silence, and safety from SCPs that", false, false, grey);
            Text(new Vector2(x + 25 * S, cy + 32 * S), "work through sound (key: CONTROLS).", false, false, grey);
            return;
        }
        if (_optPage == 4 && PadBindsOpen)
        {
            float by = y + 28 * S;
            PadBindRows(ref by, 33 * S, Label, (cy, label) => Button(new Rect2(col, cy - 13 * S, 200 * S, 26 * S), label, false, 15),
                (cy, s, inCol) => Text(new Vector2(x + 25 * S, cy - 12 * S), s, false, false, new Color(0.6f, 0.6f, 0.6f), 14));
            if (Button(new Rect2(x + 25 * S, by + 8 * S, 160 * S, 32 * S), "DEFAULTS", false, 15)) { Gamepad.ResetBinds(); Gamepad.Capturing = null; }
            if (Button(new Rect2(x + 200 * S, by + 8 * S, 160 * S, 32 * S), "DONE", false, 15)) { PadBindsOpen = false; Gamepad.Capturing = null; GameSettings.Save(); }
            return;
        }
        if (_optPage == 4)
        {
            float gy = y + 40 * S;
            GamepadRows(ref gy, row - 8 * S, Label, (cy, label) => Button(new Rect2(col, cy - 16 * S, 200 * S, 32 * S), label, false),
                (id, cy, v, t) => { Text(new Vector2(col + 165 * S, cy - 12 * S), t); return Slider(id, new Vector2(col, cy - 10 * S), 150 * S, v); },
                (cy, on) => Tick(new Vector2(col, cy - 10 * S), on), (cy, s, inCol) => Text(new Vector2(inCol ? col : x + 25 * S, cy - 12 * S), inCol ? Clip(s, 13) : s, false, false, inCol ? Colors.White : new Color(0.6f, 0.6f, 0.6f), inCol ? 0 : 14));
            return;
        }
        if (_optPage == 2)
        {
            float vy = y + 40 * S;
            VideoRows(ref vy, row, Label, (cy, label) => Button(new Rect2(col, cy - 16 * S, 200 * S, 32 * S), label, false),
                (id, cy, v, t) => { Text(new Vector2(col + 165 * S, cy - 12 * S), t); return Slider(id, new Vector2(col, cy - 10 * S), 150 * S, v); }, (cy, on) => Tick(new Vector2(col, cy - 10 * S), on));
            return;
        }
        float ky = y + 30 * S;
        foreach (var b in KeyBinds.Shown)
        {
            Label(ky, b.Label + ":");
            bool wait = _waitBind == b.Action;
            if (Button(new Rect2(col, ky - 16 * S, 200 * S, 32 * S), wait ? "Press key/button..." : KeyBinds.Name(KeyBinds.Get(b.Action)), false))
                _waitBind = wait ? null : b.Action;
            ky += (KeyBinds.Shown.Length > 12 ? 34 : 40) * S;   // 14 binds since co-op chat/voice: a little tighter to fit
        }
        if (Button(new Rect2(x + 25 * S, ky, 160 * S, 34 * S), "DEFAULTS", false)) { KeyBinds.ResetDefaults(); _waitBind = null; }
        Text(new Vector2(x + 200 * S, ky + 6 * S), "Esc cancels a bind.", false, false, new Color(0.6f, 0.6f, 0.6f));
    }

    /// <summary>The GAMEPAD page's rows (shared with the pause menu; user 2026-12-19: "add controller settings to the
    /// options menu"): the controller found, on/off, look and cursor speed, invert, deadzone, sprint mode, the layout.</summary>
    public static void GamepadRows(ref float cy, float row, System.Action<float, string> label, System.Func<float, string, bool> cycle,
        System.Func<int, float, float, string, float> slider, System.Func<float, bool, bool> tick, System.Action<float, string, bool> note)
    {
        label(cy, "Controller:");
        note(cy, (Gamepad.Connected ? Gamepad.DeviceName : "none found"), true);
        cy += row; label(cy, "Use controller:");
        bool on = tick(cy, GameSettings.PadEnabled);
        if (on != GameSettings.PadEnabled) { GameSettings.PadEnabled = on; Gamepad.ApplyMap(); }
        cy += row; label(cy, "Look speed:");
        GameSettings.PadLookSens = Mathf.Snapped(0.25f + 2.75f * slider(30, cy, (GameSettings.PadLookSens - 0.25f) / 2.75f, $"{GameSettings.PadLookSens * 100:0}%"), 0.05f);
        cy += row; label(cy, "Invert look Y:");
        GameSettings.PadInvertY = tick(cy, GameSettings.PadInvertY);
        cy += row; label(cy, "Cursor speed:");
        GameSettings.PadCursorSpeed = Mathf.Snapped(0.25f + 2.75f * slider(31, cy, (GameSettings.PadCursorSpeed - 0.25f) / 2.75f, $"{GameSettings.PadCursorSpeed * 100:0}%"), 0.05f);
        cy += row; label(cy, "Deadzone:");
        float dz = Mathf.Snapped(0.05f + 0.35f * slider(32, cy, (GameSettings.PadDeadzone - 0.05f) / 0.35f, $"{GameSettings.PadDeadzone * 100:0}%"), 0.01f);
        if (!Mathf.IsEqualApprox(dz, GameSettings.PadDeadzone)) { GameSettings.PadDeadzone = dz; Gamepad.ApplyMap(); }
        cy += row; label(cy, "Sprint (L3):");
        if (cycle(cy, GameSettings.PadSprintToggle ? "Toggle" : "Hold")) GameSettings.PadSprintToggle = !GameSettings.PadSprintToggle;
        cy += row; label(cy, "Buttons:");
        if (cycle(cy, "REBIND...")) { PadBindsOpen = true; Gamepad.Capturing = null; }
        cy += row;   // (no button guide here: the binds can change - REBIND lists them)
    }

    /// <summary>OPTIONS > GAMEPAD > REBIND: the list of pad actions (shared with the pause menu).</summary>
    public static bool PadBindsOpen;

    /// <summary>The pad's rebind rows: click one, then press a button on the controller (Start cancels).</summary>
    public static void PadBindRows(ref float cy, float row, System.Action<float, string> label, System.Func<float, string, bool> cycle,
        System.Action<float, string, bool> note)
    {
        foreach (var b in Gamepad.Binds)
        {
            label(cy, b.Label + ":");
            bool wait = Gamepad.Capturing == b.Id;
            if (cycle(cy, wait ? "Press a button..." : Gamepad.ButtonName(Gamepad.Get(b.Id)))) Gamepad.Capturing = wait ? null : b.Id;
            cy += row;
        }
        note(cy, Gamepad.Connected ? "Start cancels. The D-pad moves through menus." : "No controller found: plug one in to bind.", false);
        cy += row;
    }

    public static string Clip(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "...";

    /// <summary>The VIDEO page's rows (shared with the pause menu): a click on a value steps it to the next one.</summary>
    public static void VideoRows(ref float cy, float row, System.Action<float, string> label, System.Func<float, string, bool> cycle,
        System.Func<int, float, float, string, float> slider, System.Func<float, bool, bool> tick)
    {
        bool changed = false;
        label(cy, "Display mode:");
        if (cycle(cy, GameSettings.DisplayModeNames[GameSettings.DisplayMode])) { GameSettings.DisplayMode = (GameSettings.DisplayMode + 1) % 3; changed = true; }
        cy += row; label(cy, "Window size:");
        var res = GameSettings.Resolutions[System.Math.Min(GameSettings.ResolutionIndex, GameSettings.MaxResolutionIndex())];
        if (cycle(cy, GameSettings.DisplayMode == 0 ? $"{res.X} x {res.Y}" : "(screen)") && GameSettings.DisplayMode == 0)
        { GameSettings.ResolutionIndex = (GameSettings.ResolutionIndex + 1) % (GameSettings.MaxResolutionIndex() + 1); changed = true; }
        cy += row; label(cy, "VSync:");
        bool vs = tick(cy, GameSettings.VSync); if (vs != GameSettings.VSync) { GameSettings.VSync = vs; changed = true; }
        cy += row; label(cy, "Frame limit:");
        int cap = GameSettings.FpsCaps[GameSettings.FpsCapIndex];
        if (cycle(cy, cap == 0 ? "None" : cap + " fps")) { GameSettings.FpsCapIndex = (GameSettings.FpsCapIndex + 1) % GameSettings.FpsCaps.Length; changed = true; }
        cy += row; label(cy, "Anti-aliasing:");
        if (cycle(cy, GameSettings.AntiAliasNames[GameSettings.AntiAlias])) { GameSettings.AntiAlias = (GameSettings.AntiAlias + 1) % GameSettings.AntiAliasNames.Length; changed = true; }
        cy += row; label(cy, "Brightness:");
        GameSettings.Brightness = 0.5f + slider(10, cy, GameSettings.Brightness - 0.5f, $"{GameSettings.Brightness * 100:0}%");
        if (CbAtmosphere.Instance is { } atmo) GameSettings.ApplyBrightness(atmo.Environment);
        cy += row; label(cy, "Field of view:");
        GameSettings.Fov = Mathf.Round(60f + 40f * slider(11, cy, (GameSettings.Fov - 60f) / 40f, $"{GameSettings.Fov:0}"));
        cy += row; label(cy, "HUD size:");
        GameSettings.HudScale = Mathf.Round((0.5f + 1.5f * slider(12, cy, (GameSettings.HudScale - 0.5f) / 1.5f, $"{GameSettings.HudScale * 100:0}%")) * 20f) / 20f;
        if (changed) GameSettings.ApplyVideo();
    }

    public override void _Input(InputEvent e)
    {
        if (_waitBind == null || !KeyBinds.Capture(_waitBind, e)) return;
        _waitBind = null;
        GetViewport().SetInputAsHandled();
        QueueRedraw();
    }

    List<(string path, SaveData data)>? _saves;
    int _loadPage;

    /// <summary>LOAD GAME: the saves, newest first, five to a page, each with LOAD and DELETE.</summary>
    bool? _hasBeaten;

    /// <summary>ngPlus: the NEW GAME+ tab - only beaten runs, each with the difficulty it would start on.</summary>
    void LoadTab(float x, float y, float w, bool ngPlus = false)
    {
        _saves ??= ngPlus ? SaveData.List().Where(s => s.data.Cleared).ToList() : SaveData.List();
        float h = 430 * S;
        Frame(new Rect2(x, y, w, h));
        if (_saves.Count == 0) { Text(new Vector2(x + w / 2, y + h / 2), ngPlus ? "No beaten runs yet." : "No saved games.", false, true); return; }
        string[] diff = ScpcbD.Core.Difficulty.Names;
        int pages = (_saves.Count + 4) / 5;
        _loadPage = Mathf.Clamp(_loadPage, 0, pages - 1);
        bool coopOnPage = false;
        for (int i = 0; i < 5; i++)
        {
            int k = _loadPage * 5 + i;
            if (k >= _saves.Count) break;
            var (path, sd) = _saves[k];
            float ry = y + (20 + 80 * i) * S;
            Frame(new Rect2(x + 20 * S, ry, w - 40 * S, 70 * S));
            Text(new Vector2(x + 30 * S, ry + 6 * S), sd.Name);
            {
                // the total time played, by the buttons (user 2026-12-14)
                string pt = SaveData.FormatPlayTime(sd.PlayTime);
                int psz = (int)(19 * S) + 4;
                float pw = _font!.GetStringSize(pt, HorizontalAlignment.Left, -1, psz).X;
                float nw = _font.GetStringSize(sd.Name, HorizontalAlignment.Left, -1, psz).X;
                float px = x + w - 250 * S - pw;
                if (px > x + 30 * S + nw + 12 * S) Text(new Vector2(px, ry + 6 * S), pt, false, false, new Color(0.7f, 0.7f, 0.7f));
            }
            Text(new Vector2(x + 30 * S, ry + 36 * S), $"{(sd.Date.Length == 19 ? sd.Date[..16] : sd.Date)}  {diff[Mathf.Clamp(sd.Difficulty, 0, 3)]}{(sd.NewGamePlus > 0 ? $" NG+{sd.NewGamePlus}" : "")}{(ngPlus ? " -> " + diff[Mathf.Min(sd.Difficulty + 1, 3)] : sd.Cleared ? "  BEATEN" : "")}  seed {sd.Seed}", false, false, new Color(0.7f, 0.7f, 0.7f));
            // a beaten run: NEW GAME+ - a fresh facility one difficulty up (Chaos stays Chaos), the inventory carried over
            // a co-op save is continued from a lobby (the host's CREATE LOBBY), where the others can come back to it
            // (it used to write a long note over the row's date line: a tag where LOAD would be, and the how-to under the list)
            if (sd.IsCoop && !ngPlus) { Text(new Vector2(x + w - 190 * S, ry + 20 * S), "MULTIPLAYER", false, true, new Color(0.6f, 0.8f, 1f), 14, 100 * S); coopOnPage = true; }
            if (sd.Cleared && Button(new Rect2(x + w - 240 * S, ry + 6 * S, 100 * S, 28 * S), ngPlus ? "START" : "NG+", false))
            {
                GameSettings.LaunchName = sd.Name;
                GameSettings.LaunchSeed = "";
                GameSettings.LaunchDifficulty = Mathf.Min(sd.Difficulty + 1, 3);
                GameSettings.LaunchNgPlus = path;
                GameSettings.LaunchLoad = "";
                GameSettings.Launch = true;
                GameRoot.LastSeed = null;
                GetTree().ReloadCurrentScene();
                return;
            }
            if (!sd.Cleared && !sd.IsCoop && Button(new Rect2(x + w - 240 * S, ry + 6 * S, 100 * S, 28 * S), "LOAD", false))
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
                _saves = null; _hasBeaten = null;
                return;
            }
        }
        if (pages > 1)
        {
            if (_loadPage > 0 && Button(new Rect2(x, y + h + 20 * S, 60 * S, 50 * S), "<", false)) _loadPage--;
            Text(new Vector2(x + w / 2, y + h + 45 * S), $"Page {_loadPage + 1}/{pages}", false, true);
            if (_loadPage < pages - 1 && Button(new Rect2(x + w - 60 * S, y + h + 20 * S, 60 * S, 50 * S), ">", false)) _loadPage++;
        }
        if (coopOnPage)
        {
            Text(new Vector2(x, y + h + 80 * S), "Multiplayer saves: host from MULTIPLAYER,", false, false, new Color(0.6f, 0.8f, 1f), 16, w);
            Text(new Vector2(x, y + h + 102 * S), "then pick the save under \"Game\".", false, false, new Color(0.6f, 0.8f, 1f), 16, w);
        }
    }

    float _notesScroll;
    string _wrapKey = "";
    List<string> _wrapLines = new();

    /// <summary>Text word-wrapped to a width in the menu font (cached: the change list is redrawn every frame).
    /// Bullet lines ("- ...") continue indented under their text.</summary>
    List<string> Wrapped(string text, float width, int size)
    {
        string key = $"{text.GetHashCode()}:{width}:{size}";
        if (key == _wrapKey) return _wrapLines;
        _wrapKey = key; _wrapLines = new List<string>();
        float W(string t) => _font!.GetStringSize(t, HorizontalAlignment.Left, -1, size).X;
        foreach (var para in text.Replace("\r", "").Split('\n'))
        {
            if (para.Trim() == "") { _wrapLines.Add(""); continue; }
            string indent = para.StartsWith("- ") ? "  " : "";
            string line = "";
            foreach (var word in para.Split(' '))
            {
                string tryLine = line == "" ? word : line + " " + word;
                if (line != "" && W(tryLine) > width) { _wrapLines.Add(line); line = indent + word; }
                else line = tryLine;
            }
            _wrapLines.Add(line);
        }
        return _wrapLines;
    }

    /// <summary>This build's version in the bottom-left corner of the main page.</summary>
    void VersionTag(Vector2 screen) => Text(new Vector2(20 * S, screen.Y - 44 * S), "v" + Updater.Current, false, false, new Color(0.45f, 0.45f, 0.45f));

    /// <summary>UPDATE: the installed and latest versions, the latest release's notes, and the action for the
    /// updater's state (check, download and install, progress with cancel, or the download page).</summary>
    void UpdateTab(float x, float y, float w)
    {
        // wider and taller than the other pages: the change list can run to hundreds of lines
        w = 1000 * S;
        float h = 480 * S;
        Frame(new Rect2(x, y, w, h));
        var grey = new Color(0.7f, 0.7f, 0.7f);
        float tx = x + 25 * S, ty = y + 20 * S;
        Text(new Vector2(tx, ty), $"Installed version: v{Updater.Current}");
        ty += 30 * S;
        var st = Updater.State;
        string status = st switch
        {
            Updater.Phase.Idle => "Not checked yet.",
            Updater.Phase.Checking => "Checking GitHub for a new version...",
            Updater.Phase.UpToDate => $"You have the latest version (v{Updater.LatestVersion}).",
            Updater.Phase.Available => $"Version v{Updater.LatestVersion} is available ({Updater.DownloadSize / 1048576} MB).",
            Updater.Phase.Downloading => $"Downloading v{Updater.LatestVersion}...",
            Updater.Phase.Verifying => "Checking the download...",
            Updater.Phase.Installing => "Starting the installer...",
            _ => "Update failed:",
        };
        Text(new Vector2(tx, ty), status, false, false, st == Updater.Phase.Available ? new Color(1, 1, 0.5f) : Colors.White);
        ty += 30 * S;
        int fs = (int)(16 * S) + 4;
        if (st == Updater.Phase.Failed)
        {
            DrawMultilineString(_font!, new Vector2(tx, ty + fs), Updater.Error, HorizontalAlignment.Left, w - 50 * S, fs, 3, new Color(1, 0.5f, 0.5f));
            ty += 3 * fs * 1.2f;
        }
        if (st is Updater.Phase.Downloading or Updater.Phase.Verifying or Updater.Phase.Installing)
        {
            float f = Updater.DownloadSize > 0 ? Mathf.Clamp((float)Updater.Downloaded / Updater.DownloadSize, 0, 1) : 0;
            var bar = new Rect2(tx, ty + 4 * S, w - 50 * S, 24 * S);
            DrawRect(bar, Colors.White, false, 2);
            DrawRect(new Rect2(bar.Position + new Vector2(4, 4) * S, new Vector2((bar.Size.X - 8 * S) * f, bar.Size.Y - 8 * S)), Colors.White);
            ty += 34 * S;
            Text(new Vector2(tx, ty), $"{Updater.Downloaded / 1048576} / {Updater.DownloadSize / 1048576} MB  ({f * 100:0}%)", false, false, grey);
            ty += 30 * S;
        }
        // the list of changes: Changelog.txt's sections for every version since this one (or this version's own when
        // up to date; the release notes if the changelog couldn't be fetched), wrapped, scrolled with the wheel
        if (st != Updater.Phase.Idle && st != Updater.Phase.Checking && (Updater.Changes != "" || Updater.Notes != ""))
        {
            ty += 4 * S;
            bool newer = Updater.ChangeVersions > 0;
            string head = Updater.Changes == "" ? "Release notes:" : !newer ? $"Changes in v{Updater.Current}:"
                : Updater.ChangeVersions == 1 ? $"Changes in v{Updater.LatestVersion}:" : $"Changes in the {Updater.ChangeVersions} versions since v{Updater.Current}:";
            Text(new Vector2(tx, ty), head);
            ty += 30 * S;
            float lh = fs * 1.2f, listW = w - 70 * S;
            var lines = Wrapped(Updater.Changes != "" ? Updater.Changes : Updater.PlainNotes(), listW, fs);
            int fit = Mathf.Max(1, (int)((y + h - 12 * S - ty) / lh));
            int maxScroll = Mathf.Max(0, lines.Count - fit);
            _notesScroll = Mathf.Clamp(_notesScroll, 0, maxScroll);
            int first = (int)_notesScroll;
            for (int i = 0; i < fit && first + i < lines.Count; i++)
            {
                string l = lines[first + i];
                var c = l.StartsWith("v") && l.Contains(" (") ? Colors.White : l == "BugFixes:" ? new Color(0.85f, 0.85f, 0.85f) : grey;
                DrawString(_font!, new Vector2(tx, ty + lh * i + fs), l, HorizontalAlignment.Left, -1, fs, c);
            }
            if (maxScroll > 0)
            {
                // the scroll bar on the right
                var track = new Rect2(x + w - 30 * S, ty, 8 * S, fit * lh);
                DrawRect(track, new Color(0.3f, 0.3f, 0.3f));
                float th = Mathf.Max(20 * S, track.Size.Y * fit / lines.Count);
                DrawRect(new Rect2(track.Position.X, track.Position.Y + (track.Size.Y - th) * (_notesScroll / maxScroll), track.Size.X, th), Colors.White);
            }
        }
        // the action under the panel
        var br = new Rect2(x, y + h + 20 * S, 330 * S, 60 * S);
        switch (st)
        {
            case Updater.Phase.Idle or Updater.Phase.UpToDate:
                if (Button(br, "CHECK AGAIN", false)) Updater.Check();
                break;
            case Updater.Phase.Available when Updater.CanInstall:
                if (Button(br, "DOWNLOAD AND INSTALL", false)) Updater.DownloadAndInstall(GetTree());
                Text(new Vector2(x + 350 * S, y + h + 22 * S), "Saves and settings are kept. The game closes while", false, false, grey);
                Text(new Vector2(x + 350 * S, y + h + 46 * S), "the installer runs, then starts again.", false, false, grey);
                break;
            case Updater.Phase.Available or Updater.Phase.Failed:
                // not an installed copy (or it failed): the release page, to download by hand
                if (st == Updater.Phase.Failed && Button(br, "TRY AGAIN", false)) Updater.Check();
                if (Button(new Rect2(x + (st == Updater.Phase.Failed ? 350 * S : 0), br.Position.Y, 330 * S, 60 * S), "OPEN DOWNLOAD PAGE", false)) OS.ShellOpen(Updater.PageUrl);
                break;
            case Updater.Phase.Downloading:
                if (Button(br, "CANCEL", false)) Updater.Cancel();
                break;
        }
    }

    static void Place(Control c, Rect2 r) { c.Position = r.Position; c.Size = r.Size; }
}
