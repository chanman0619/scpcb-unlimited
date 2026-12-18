using System.Collections.Generic;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Game;

/// <summary>
/// InitCredits / DrawCredits (Main.bb), ported (user 2026-12-18: "port over the credits and add to them the authors of
/// the wikidot articles for the new and old scps"). Shown after an ending (Enter on THE END panel): the "Credits" music,
/// creditsscreen.pt behind (blinking out 1 frame in 300), the lines of assets/credits.txt (CB's Credits.txt with every
/// annex SCP's article added: tools/annex_assets/credits.py) rolling up from below the screen. "*" lines are headings in
/// the bold font; the lines after the "/" line stay, and fade in and out in the middle of the screen once everything
/// else has scrolled off. Any key ends it, then the main menu.
/// </summary>
public partial class CreditsScreen : Control
{
    readonly List<string> _lines = new();
    int _last = -1;              // the line before "/": the end of the rolling part
    Texture2D? _back, _unlimited;
    Font? _font, _fontBold;
    float _scroll;               // CB's (EndingTimer+2000): ticks since the credits started, downward
    float _fade;                 // CB's CreditsTimer
    bool _done;
    static readonly System.Random Rng = new();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Stop;
        var path = ProjectSettings.GlobalizePath("res://assets/credits.txt");
        if (!System.IO.File.Exists(path)) path = GamePaths.Resolve("Credits.txt");
        foreach (var l in System.IO.File.ReadAllText(path).Replace("\r", "").Split('\n')) _lines.Add(l.Replace("\t", "    "));
        if (_lines.Count > 0) _lines.RemoveAt(0);   // "Delete First CreditsLine"
        _last = _lines.FindIndex(l => l.StartsWith("/")) - 1;
        if (_last < 0) _last = _lines.Count - 1;
        // GFX\creditsscreen.pt is a PNG
        var bytes = System.IO.File.ReadAllBytes(GamePaths.Resolve("GFX\\creditsscreen.pt"));
        var img = new Image();
        if (img.LoadPngFromBuffer(bytes) == Error.Ok) _back = ImageTexture.CreateFromImage(img);
        _font = LoadFont("GFX\\font\\cour\\Courier New.ttf");
        _fontBold = LoadFont("GFX\\font\\courbd\\Courier New.ttf") ?? _font;
        _unlimited = ScpcbD.World.TextureCache.Load(ProjectSettings.GlobalizePath("res://assets/menu/unlimited.png"), false);
        AudioDirector.ForcedMusic = 24;   // "Credits": CB's end theme, at once (no fade-out of what was playing)
        AudioDirector.SnapMusic = true;
        GameSettings.MuteEffects = true; GameSettings.SetDeaf(true);   // and nothing else (user 2026-12-18: "cut all other game sounds"): the effects bus off, music on its own bus
    }

    static Font? LoadFont(string rel)
    {
        var p = GamePaths.Resolve(rel);
        if (!System.IO.File.Exists(p)) return null;
        var f = new FontFile(); f.LoadDynamicFont(p); return f;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_done) return;
        _scroll += 1;
        float h = GetViewportRect().Size.Y, ms = h / 1024f;
        float lastY = (-_scroll / 2 + h + 10) + 24 * _last * ms;   // the last rolling line: credits_Y + 24*id*MenuScale
        if (lastY < -24 * ms)
        {
            _fade += 0.5f;
            if (_fade >= 255 && _fade > 500) _fade = -255;
            if (_fade < 0 && _fade >= -1) _fade = -1;
        }
        if (_fade == -1) Finish();
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true }) _fade = -1;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false }) { _fade = -1; GetViewport().SetInputAsHandled(); }
    }

    void Finish()
    {
        if (_done) return;
        _done = true;
        AudioDirector.ForcedMusic = -1;
        GameSettings.MuteEffects = false; GameSettings.SetDeaf(false);
        PauseMenu.QuitToMenu(GetTree());
    }

    public override void _Draw()
    {
        var screen = GetViewportRect().Size;
        float ms = screen.Y / 1024f;
        DrawRect(new Rect2(Vector2.Zero, screen), Colors.Black);
        if (_back != null && Rng.Next(1, 301) > 1)
        {
            DrawTexture(_back, screen / 2 - new Vector2(400, 400));
            // "UNLIMITED" under the backdrop's "CONTAINMENT BREACH", as dim as the logo
            if (_unlimited != null) DrawTexture(_unlimited, screen / 2 - new Vector2(400, 400) + new Vector2(400 - _unlimited.GetWidth() / 2f, 500), new Color(0.42f, 0.42f, 0.42f, 0.9f));
        }
        var f = _font ?? ThemeDB.FallbackFont; var fb = _fontBold ?? f;
        int small = Mathf.Max(10, (int)(21 * ms)), big = Mathf.Max(14, (int)(35 * ms));
        float y0 = -_scroll / 2 + screen.Y + 10;
        void Centre(Font font, int size, string s, float y, Color c)
        {
            float w = font.GetStringSize(s, HorizontalAlignment.Left, -1, size).X;
            DrawString(font, new Vector2(screen.X / 2 - w / 2, y + size * 0.35f), s, HorizontalAlignment.Left, -1, size, c);
        }
        for (int i = 0; i <= _last; i++)
        {
            float y = y0 + 24 * i * ms;
            if (y < -40 || y > screen.Y + 40) continue;
            var l = _lines[i];
            if (l.StartsWith("*")) Centre(fb, big, l[1..], y, Colors.White);
            else Centre(f, small, l.Trim(), y, Colors.White);
        }
        if (_fade != 0)
        {
            float v = Mathf.Clamp(_fade >= 0 ? _fade : -_fade, 0, 255) / 255f;
            if (_fade >= 255) v = 1;
            var c = new Color(v, v, v);
            int n = _lines.Count - (_last + 2);
            for (int i = _last + 2, k = 0; i < _lines.Count; i++, k++)
                Centre(f, small, _lines[i].Trim(), screen.Y / 2 + 24 * (k - n / 2f) * ms, c);
        }
    }
}
