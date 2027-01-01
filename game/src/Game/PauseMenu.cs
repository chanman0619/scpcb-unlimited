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
    /// <summary>The death menu (CB's DrawMenu with KillTimer &lt; 0; user 2026-12-18: "replace the restart seed screen with
    /// the original you died screen"): YOU DIED, difficulty / save / map seed, LOAD GAME (greyed with no save, as on
    /// Keter), QUIT TO MENU, then the death message. Esc doesn't close it.</summary>
    public bool Death { get; private set; }
    public System.Func<bool>? CanLoad;
    public System.Action? LoadGame;
    public string DeathMsg = "", InfoDifficulty = "", InfoSave = "", InfoSeed = "";
    bool _canLoad;

    public void ShowDeath()
    {
        ScpcbD.World.Facility.Ahead();   // (a load is likely next)
        if (Death) return;
        Death = true;
        _canLoad = CanLoad?.Invoke() ?? false;
        if (!Open) Toggle();
        _options = false; _achv = false;
    }
    Texture2D? _bg;
    Font? _font;
    bool _options, _achv, _clicked, _held;
    int _optPage;          // 0 general, 1 controls
    string? _waitBind;     // the action waiting for its new key

    /// <summary>While a binding waits, the next key or mouse-button press is the new bind (Esc cancels; see KeyBinds.Capture), and nothing else sees it.</summary>
    // the Audio page's microphone monitor moves on its own: redraw every frame while it's up (else only on input)
    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: pause menu)");
        if (Open && _options && _optPage == 3) QueueRedraw();
    }

    public override void _Input(InputEvent e)
    {
        if (!Open || _waitBind == null || !KeyBinds.Capture(_waitBind, e)) return;
        _waitBind = null;
        GetViewport().SetInputAsHandled();
        QueueRedraw();
    }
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

    /// <summary>Test hook (--achvtest): open on the achievements page with one's tooltip showing.</summary>
    public int ForceTip = -1;
    /// <summary>Test hook (--pauseoptions=page): open the menu on OPTIONS.</summary>
    public void ShowOptions(int page)
    {
        if (!Open) Toggle();
        _options = true; _optPage = page;
        QueueRedraw();
    }

    public void ShowAchievements(int id)
    {
        if (!Open) Toggle();
        _achv = true; _achvPage = id / 12; ForceTip = id;
        QueueRedraw();
    }

    public void Toggle()
    {
        ScpcbD.World.Facility.Ahead();
        Open = !Open;
        _options = false; _achv = false; _waitBind = null;
        ScpcbD.Core.Menus.Pause(this, Open);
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

    void Txt(Vector2 p, string s, bool centre = false, int size = 19, float maxW = -1)
    {
        int px = (int)(size * S) + 4;
        var sz = _font!.GetStringSize(s, HorizontalAlignment.Left, -1, px);
        // too wide for its space (a long save name): a smaller size until it fits
        while (maxW > 0 && sz.X > maxW && px > 8) { px--; sz = _font.GetStringSize(s, HorizontalAlignment.Left, -1, px); }
        DrawString(_font, centre ? p - new Vector2(sz.X / 2, -sz.Y / 4) : p + new Vector2(0, sz.Y * 0.8f), s, HorizontalAlignment.Left, -1, px, Colors.White);
    }

    /// <summary>The biggest font size from 'start' down to 'min' at which the wrapped text fits the area ('min' if none does).</summary>
    int Fit(string s, Vector2 area, int start, int min)
    {
        int px = start;
        while (px > min && _font!.GetMultilineStringSize(s, HorizontalAlignment.Left, area.X, px).Y > area.Y) px--;
        return px;
    }

    bool Button(Rect2 r, string label, int size = 24)
    {
        Gamepad.Target(r);
        DrawRect(r, Colors.White, false, 2);
        bool over = r.HasPoint(_mouse);
        if (over) DrawRect(r.Grow(-2), new Color(0.15f, 0.15f, 0.15f));
        Txt(r.GetCenter(), label, true, size, r.Size.X - 8 * S);   // a long label shrinks to fit its button
        if (over && _clicked) { _clicked = false; Sfx.Play2D(this, @"SFX\Interact\Button.ogg"); return true; }
        return false;
    }

    bool Tick(Vector2 p, bool on)
    {
        var tb = new Rect2(p, new Vector2(20, 20) * S);
        Gamepad.Target(tb);
        DrawRect(tb, Colors.White, false, 2);
        if (on) DrawRect(tb.Grow(-5 * S), Colors.White);
        if (_clicked && tb.HasPoint(_mouse)) { _clicked = false; return !on; }
        return on;
    }

    float Slider(int id, Vector2 p, float width, float value)
    {
        var bar = new Rect2(p, new Vector2(width, 20 * S));
        Gamepad.Target(bar, true);
        value = Gamepad.Nudge(bar, _mouse, value);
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
            if (id == ForceTip) _mouse = r.GetCenter();
            if (r.HasPoint(_mouse)) { var info = ScpcbD.Core.Achievements.Info(id); tip = info.name; tipDesc = info.desc; }
        }
        Txt(new Vector2(x + w / 2, y + 330 * S), $"{ScpcbD.Core.Achievements.Count}/{ScpcbD.Core.Achievements.Max} unlocked   page {_achvPage + 1}/{pages}", true, 16);
        if (_achvPage > 0 && Button(new Rect2(x, y + 310 * S, 50 * S, 40 * S), "<")) _achvPage--;
        if (_achvPage < pages - 1 && Button(new Rect2(x + w - 50 * S, y + 310 * S, 50 * S, 40 * S), ">")) _achvPage++;
        if (tip != null)
        {
            // sized to its text, the description wrapped, kept on screen (long ones used to run out of it)
            float bw = 420 * S, pad = 8 * S;
            int tpx = (int)(18 * S) + 4, dpx = (int)(14 * S) + 4;
            var tSize = _font!.GetMultilineStringSize(tip, HorizontalAlignment.Left, bw - 2 * pad, tpx);
            var dSize = _font.GetMultilineStringSize(tipDesc ?? "", HorizontalAlignment.Left, bw - 2 * pad, dpx);
            var box = new Rect2(_mouse + new Vector2(16, 16), new Vector2(bw, tSize.Y + dSize.Y + pad * 3));
            var scr = GetViewportRect().Size;
            box.Position = new Vector2(Mathf.Min(box.Position.X, scr.X - box.Size.X - 4), Mathf.Min(box.Position.Y, scr.Y - box.Size.Y - 4));
            DrawRect(box, new Color(0, 0, 0, 0.9f)); DrawRect(box, Colors.White, false, 1);
            DrawMultilineString(_font, box.Position + new Vector2(pad, pad + tpx * 0.8f), tip, HorizontalAlignment.Left, bw - 2 * pad, tpx, -1, Colors.White);
            DrawMultilineString(_font, box.Position + new Vector2(pad, pad * 2 + tSize.Y + dpx * 0.8f), tipDesc ?? "", HorizontalAlignment.Left, bw - 2 * pad, dpx, -1, new Color(0.85f, 0.85f, 0.85f));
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
        Txt(new Vector2(at.X + size.X / 2, at.Y + 70 * S), _options ? "OPTIONS" : _achv ? "ACHIEVEMENTS" : Death ? "YOU DIED" : "PAUSED", true, 40);
        if (Death)
        {
            Txt(new Vector2(x, y - 10 * S), "Difficulty: " + InfoDifficulty, maxW: w);
            Txt(new Vector2(x, y + 14 * S), "Save: " + InfoSave, maxW: w);
            Txt(new Vector2(x, y + 38 * S), "Map seed: " + InfoSeed, maxW: w);
            float by = y + 104 * S;
            if (_canLoad) { if (Button(new Rect2(x, by, w, h), "LOAD GAME")) { _clicked = false; LoadGame?.Invoke(); return; } }
            else
            {
                var r = new Rect2(x, by, w, h);
                DrawRect(r, new Color(0.3f, 0.3f, 0.3f), false, 2);
                int px = (int)(24 * S) + 4;
                var sz = _font!.GetStringSize("LOAD GAME", HorizontalAlignment.Left, -1, px);
                DrawString(_font, r.GetCenter() - new Vector2(sz.X / 2, -sz.Y / 4), "LOAD GAME", HorizontalAlignment.Left, -1, px, new Color(0.2f, 0.2f, 0.2f));
            }
            if (Button(new Rect2(x, by + 80 * S, w, h), "QUIT TO MENU")) { _clicked = false; QuitToMenu(GetTree()); return; }
            // RowText(DeathMSG, x, y + 80, 390, 600): wrapped under the buttons
            // always on the screen (user 2026-12-19: "make sure text always fits inside game over screens"): under the
            // buttons when it fits there at a readable size, else in a framed box of its own beside the panel (the long
            // reports: SCP-037's runs to 1,500 characters), the size stepping down to fit; cut short at a word only
            // when even that can't hold it
            var scr = GetViewportRect().Size;
            int px0 = (int)(19 * S) + 4, minPx = (int)(12 * S) + 3;
            Rect2 area = new(x, by + 80 * S + h + 14 * S, w, at.Y + size.Y - 40 * S - (by + 80 * S + h + 14 * S));
            int dpx = Fit(DeathMsg, area.Size, px0, minPx);
            if (_font!.GetMultilineStringSize(DeathMsg, HorizontalAlignment.Left, area.Size.X, dpx).Y > area.Size.Y)
            {
                float pad = 16 * S, bx = at.X + size.X + 12 * S, bw = Mathf.Min(size.X, scr.X - bx - 12 * S);
                if (bw >= 220 * S)
                {
                    var box = new Rect2(bx, at.Y, bw, size.Y);
                    DrawRect(box, new Color(0, 0, 0, 0.85f)); DrawRect(box, Colors.White, false, 2);
                    area = new Rect2(bx + pad, at.Y + pad, bw - 2 * pad, size.Y - 2 * pad);
                    dpx = Fit(DeathMsg, area.Size, px0, minPx);
                }
            }
            string shown = DeathMsg;
            if (_font.GetMultilineStringSize(shown, HorizontalAlignment.Left, area.Size.X, dpx).Y > area.Size.Y)
            {
                var words = DeathMsg.Split(' ');
                int lo = 0, hi = words.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (_font.GetMultilineStringSize(string.Join(' ', words, 0, mid) + "...", HorizontalAlignment.Left, area.Size.X, dpx).Y <= area.Size.Y) lo = mid; else hi = mid - 1;
                }
                shown = string.Join(' ', words, 0, lo).TrimEnd(',', ';', ' ') + "...";
            }
            DrawMultilineString(_font, area.Position + new Vector2(0, dpx * 0.8f), shown, HorizontalAlignment.Left, area.Size.X, dpx, -1, Colors.White);
            _clicked = false;
            return;
        }
        if (_achv)
        {
            DrawAchievements(x, y, w);
            if (Button(new Rect2(x, y + 400 * S, w, h), "BACK")) _achv = false;
        }
        else if (_options)
        {
            // GENERAL and CONTROLS, laid out like the main menu's: one control column, rows centred
            string[] pages = { "GENERAL", "CONTROLS", "VIDEO", "AUDIO", "GAMEPAD" };
            for (int i = 0; i < pages.Length; i++)
            {
                float tw = w / pages.Length;
                var tr = new Rect2(x + i * tw, y - 10 * S, tw - 6 * S, 40 * S);
                if (Button(tr, pages[i], 12)) { _optPage = i; _waitBind = null; MainMenu.PadBindsOpen = false; Gamepad.Capturing = null; }
                if (_optPage == i) DrawRect(new Rect2(tr.Position.X + 8 * S, tr.End.Y - 7 * S, tr.Size.X - 16 * S, 3 * S), Colors.White);
            }
            float col = x + 290 * S, cy = y + 70 * S, cw = w - 290 * S;
            void Label(float c, string t) => Txt(new Vector2(x, c - 12 * S), t);
            if (_optPage == 0)
            {
                Label(cy, "Mouse sensitivity:");
                GameSettings.MouseSensitivity = 0.25f + 1.75f * Slider(0, new Vector2(col, cy - 10 * S), cw, (GameSettings.MouseSensitivity - 0.25f) / 1.75f);
                cy += 50 * S; Label(cy, "Invert mouse Y-axis:");
                GameSettings.InvertMouse = Tick(new Vector2(col, cy - 10 * S), GameSettings.InvertMouse);
                if (Button(new Rect2(x, y + 260 * S, w, h), "BACK")) { _options = false; _waitBind = null; GameSettings.Save(); }
            }
            else if (_optPage == 3)
            {
                // AUDIO (user 2026-12-18: "put sound settings in the options menu")
                float Vol(int id, float c, float v) { Txt(new Vector2(col + cw - 52 * S, c - 12 * S), $"{Mathf.RoundToInt(v * 100)}%"); return Slider(id, new Vector2(col, c - 10 * S), cw - 62 * S, v); }
                const float r = 37;   // rows a little tighter than the other pages: co-op voice added four
                Label(cy, "Master volume:");
                GameSettings.MasterVolume = Vol(20, cy, GameSettings.MasterVolume);
                cy += r * S; Label(cy, "Music volume:");
                GameSettings.MusicVolume = Vol(1, cy, GameSettings.MusicVolume);
                cy += r * S; Label(cy, "Sound effects:");
                GameSettings.SoundVolume = Vol(2, cy, GameSettings.SoundVolume);
                cy += r * S; Label(cy, "Mute in background:");
                GameSettings.MuteUnfocused = Tick(new Vector2(col, cy - 10 * S), GameSettings.MuteUnfocused);
                if (GameSettings.CoopOn) {
                cy += r * S; Label(cy, "Online voice:");
                if (Button(new Rect2(col, cy - 12 * S, cw, 26 * S), GameSettings.VoiceAlwaysOn ? "ALWAYS ON" : "PUSH TO TALK", 15)) GameSettings.VoiceAlwaysOn = !GameSettings.VoiceAlwaysOn;
                cy += r * S; Label(cy, "Microphone:");
                if (Button(new Rect2(col, cy - 12 * S, cw, 26 * S), ScpcbD.Net.Voice.MicName() is var mn && mn.Length > 16 ? mn[..14] + ".." : mn, 13)) ScpcbD.Net.Voice.NextMic();
                cy += r * S; Label(cy, "Voice volume:");
                GameSettings.VoiceVolume = Vol(21, cy, GameSettings.VoiceVolume);
                cy += r * S; Label(cy, "Microphone test:");
                var voice = ScpcbD.Net.Voice.Ensure(GetTree());
                voice.KeepTest();
                if (Button(new Rect2(col, cy - 12 * S, cw, 26 * S), voice.MicTest ? "STOP" : "TEST", 15)) voice.MicTest = !voice.MicTest;
                // the monitor: beside the panel, where there's room for a proper trace
                ScpcbD.Net.Voice.DrawScope(this, new Rect2(x + w + 50 * S, cy - 150 * S, 380 * S, 160 * S), _font, S);
                }
                GameSettings.Apply();
                if (Button(new Rect2(x, y + 405 * S, w, h), "BACK")) { _options = false; _waitBind = null; GameSettings.Save(); }
            }
            else if (_optPage == 4 && MainMenu.PadBindsOpen)
            {
                col = x + 215 * S; cw = w - 215 * S;
                cy = y + 48 * S;
                MainMenu.PadBindRows(ref cy, 25 * S, Label, (c, label) => Button(new Rect2(col, c - 11 * S, cw, 22 * S), label, 13),
                    (c, s, inCol) => Txt(new Vector2(x, c - 10 * S), s, false, 12, w));
                if (Button(new Rect2(x, y + 405 * S, w / 2 - 5 * S, h), "DEFAULTS", 18)) { Gamepad.ResetBinds(); Gamepad.Capturing = null; }
                if (Button(new Rect2(x + w / 2 + 5 * S, y + 405 * S, w / 2 - 5 * S, h), "DONE", 18)) { MainMenu.PadBindsOpen = false; Gamepad.Capturing = null; GameSettings.Save(); }
            }
            else if (_optPage == 4)
            {
                col = x + 215 * S; cw = w - 215 * S;
                cy = y + 58 * S;
                MainMenu.GamepadRows(ref cy, 38 * S, Label, (c, label) => Button(new Rect2(col, c - 14 * S, cw, 28 * S), label, 16),
                    (id, c, v, t) => { Txt(new Vector2(col + cw - 52 * S, c - 12 * S), t); return Slider(id, new Vector2(col, c - 10 * S), cw - 62 * S, v); },
                    (c, on) => Tick(new Vector2(col, c - 10 * S), on), (c, s, inCol) => Txt(new Vector2(inCol ? col : x, c - 12 * S), inCol ? MainMenu.Clip(s, 16) : s, false, inCol ? 16 : 13, inCol ? cw : w));
                if (Button(new Rect2(x, y + 405 * S, w, h), "BACK")) { _options = false; _waitBind = null; GameSettings.Save(); }
            }
            else if (_optPage == 2)
            {
                bool TickBox(float c, bool on) => Tick(new Vector2(col, c - 10 * S), on);
                // a wider value column than GENERAL's ("1280 x 720" spilled out of the box)
                col = x + 215 * S; cw = w - 215 * S;
                MainMenu.VideoRows(ref cy, 41 * S, Label, (c, label) => Button(new Rect2(col, c - 14 * S, cw, 28 * S), label),
                    (id, c, v, t) => { Txt(new Vector2(col + cw - 52 * S, c - 12 * S), t); return Slider(id, new Vector2(col, c - 10 * S), cw - 62 * S, v); }, TickBox);
                if (Button(new Rect2(x, y + 405 * S, w, h), "BACK")) { _options = false; _waitBind = null; GameSettings.Save(); }
            }
            else
            {
                cy = y + 46 * S;
                foreach (var b in KeyBinds.Shown)
                {
                    Label(cy, b.Label + ":");
                    bool wait = _waitBind == b.Action;
                    // 14 binds since co-op chat/voice: rows a little tighter so DEFAULTS/BACK stay inside the panel
                    bool many = KeyBinds.Shown.Length > 12;
                    if (Button(new Rect2(col, cy - (many ? 11 : 12) * S, cw, (many ? 22 : 24) * S), wait ? "Press key/button..." : KeyBinds.Name(KeyBinds.Get(b.Action))))
                        _waitBind = wait ? null : b.Action;
                    cy += (many ? 25 : 28) * S;
                }
                if (Button(new Rect2(x, cy, 150 * S, h), "DEFAULTS")) { KeyBinds.ResetDefaults(); _waitBind = null; }
                if (Button(new Rect2(x + 170 * S, cy, w - 170 * S, h), "BACK")) { _options = false; _waitBind = null; GameSettings.Save(); }
            }
        }
        else
        {
            if (Button(new Rect2(x, y, w, h), "RESUME")) { _clicked = false; Toggle(); return; }
            if (Button(new Rect2(x, y + 75 * S, w, h), "ACHIEVEMENTS")) { _achv = true; _achvPage = 0; }
            if (Button(new Rect2(x, y + 150 * S, w, h), "OPTIONS")) _options = true;
            if (Button(new Rect2(x, y + 225 * S, w, h), "QUIT TO MENU"))
            {
                OnQuit?.Invoke();
                QuitToMenu(GetTree());
            }
            if (Button(new Rect2(x, y + 300 * S, w, h), "QUIT GAME")) { OnQuit?.Invoke(); ScpcbD.Core.FastExit.Quit(GetTree()); }
        }
        _clicked = false;
    }

    /// <summary>QUIT TO MENU: back to the main menu whatever the game was launched with (it reloaded straight
    /// into the same seed when launched with test arguments; user report 2026-12-11), the old seed forgotten.</summary>
    public static void QuitToMenu(SceneTree tree)
    {
        GameSettings.Launch = false;
        GameSettings.BackToMenu = true;
        ScpcbD.Net.CoopNet.Leave();
        GameRoot.LastSeed = null;
        tree.Paused = false; ScpcbD.Core.Menus.Reset();
        tree.ReloadCurrentScene();
    }
}
