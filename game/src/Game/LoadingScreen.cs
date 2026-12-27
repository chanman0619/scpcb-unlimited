using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// DrawLoading (Main.bb): a random entry of Loadingscreens\loadingscreens.ini over loadingback.jpg
/// (unless it disables the background), placed by its align x/y, the "LOADING - n %" line, a
/// blink-meter progress bar, the entry's title and the text line for the current percentage (CB
/// steps through text1..textN as loading goes), and at 100 % "PRESS ANY KEY TO CONTINUE" with
/// Horror8. The CWM entry garbles itself as in CB.
/// </summary>
public partial class LoadingScreen : Control
{
    sealed class Entry
    {
        public string Title = "", Image = "";
        public string? Dir;   // null: CB's Loadingscreens folder; else the annex's own (assets/loadingscreens)
        public int AlignX, AlignY; // 0 centre, 1 right/bottom, 2 left/top
        public bool NoBackground;
        public List<string> Text = new();
    }

    Entry _e = null!;
    Texture2D? _img, _back, _meter;
    Font _font = null!;
    int _percent, _textIndex;
    string _cwmLine = "";
    public bool Done { get; private set; }
    /// <summary>Co-op: shown where "PRESS ANY KEY TO CONTINUE" goes while the others load (GameRoot.LoadWait).</summary>
    public string? Waiting { get => _waiting; set { if (_waiting != value) { _waiting = value; QueueRedraw(); } } }
    string? _waiting;
    static readonly System.Random Rng = new();

    public int Percent
    {
        get => _percent;
        set
        {
            _percent = Mathf.Clamp(value, 0, 100);
            while (_e.Text.Count > 0 && _percent > 100f / _e.Text.Count * (_textIndex + 1) && _textIndex < _e.Text.Count - 1) _textIndex++;
            if (_percent == 100 && _e.Title != "CWM") Sfx.Play2D(this, @"SFX\Horror\Horror8.ogg");
            if (_percent == 100 && _e.Title == "CWM") Sfx.Play2D(this, @"SFX\SCP\990\cwm2.cwm");
            QueueRedraw();
        }
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        var fontPath = GamePaths.Resolve(@"GFX\font\cour\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; }
        else _font = ThemeDB.FallbackFont;
        _e = Pick();
        _img = TextureCache.Load(_e.Dir != null ? System.IO.Path.Combine(_e.Dir, _e.Image) : GamePaths.Resolve($"Loadingscreens\\{_e.Image}"), false);
        _back = TextureCache.Load(GamePaths.Resolve(@"Loadingscreens\loadingback.jpg"), false);
        _meter = TextureCache.Load(GamePaths.Resolve(@"GFX\blinkmeter.jpg"), false);
        if (_e.Title == "CWM") { _cwmLine = CwmLine(); Sfx.Play2D(this, @"SFX\SCP\990\cwm1.cwm"); }
    }

    static Entry Pick()
    {
        var list = new List<Entry>();
        // CB's screens, then one for each annex SCP (user 2026-12-13), drawn the same way
        var annexDir = ScpcbD.Core.GamePaths.Res("res://assets/loadingscreens");
        foreach (var (path, dir) in new[] { (GamePaths.Resolve(@"Loadingscreens\loadingscreens.ini"), (string?)null), (System.IO.Path.Combine(annexDir, "annex.ini"), annexDir) })
            if (System.IO.File.Exists(path))
            foreach (var s in ScpcbD.Formats.IniFile.Load(path).Sections)
            {
                if (s.Name.StartsWith("SCP-") && ScpcbD.Annex.Annex.NotInMap.Contains(s.Name[4..])) continue;   // one still being tested: nothing of it in the game yet
                var e = new Entry { Title = s.Name, Dir = dir, Image = s.Get("image path"), NoBackground = s.Get("disablebackground").ToLowerInvariant() == "true" };
                e.AlignX = s.Get("align x").ToLowerInvariant() switch { "right" => 1, "left" => 2, _ => 0 };
                e.AlignY = s.Get("align y").ToLowerInvariant() switch { "bottom" => 1, "top" => 2, _ => 0 };
                for (int i = 1; s.Get($"text{i}") is { Length: > 0 } t; i++) e.Text.Add(t);
                list.Add(e);
            }
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--loadentry=")) is { } ls && list.Find(x => x.Title == ls[12..]) is { } forced) return forced;   // a test: that entry
        return list.Count > 0 ? list[Rng.Next(list.Count)] : new Entry { Title = "", Text = { "" } };
    }

    /// <summary>The CWM screen's one line: a date or time 1 in 5, else one of CB's thirteen.</summary>
    static string CwmLine()
    {
        if (Rng.Next(5) == 0) return Rng.Next(2) == 0 ? "It will happen on " + System.DateTime.Now.ToString("dd MMM yyyy") + "." : System.DateTime.Now.ToString("HH:mm:ss");
        string[] l = { "A very fine radio might prove to be useful.", "ThIS PLaCE WiLL BUrN", "You cannot control it.", "eof9nsd3jue4iwe1fgj", "YOU NEED TO TRUST IT",
            "Look my friend in the eye when you address him, isn't that the way of the gentleman?", "???____??_???__????n?", "Jorge has been expecting you.", "Jorge has been expecting you.",
            "???????????", "Make her a member of the midnight crew.", "oncluded that coming here was a mistake. We have to turn back.", "This alloy contains the essence of my life." };
        return l[Rng.Next(l.Length)];
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_percent == 100 && (e is InputEventKey { Pressed: true } || e is InputEventMouseButton { Pressed: true })) Done = true;
        AcceptEvent();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_percent == 100 && e is InputEventKey { Pressed: true }) Done = true;
    }

    public override void _Process(double delta) { if (_e.Title == "CWM") QueueRedraw(); }

    void Txt(Vector2 centre, string s, int size, bool shadow = true)
    {
        var sz = _font.GetStringSize(s, HorizontalAlignment.Left, -1, size);
        var at = centre - new Vector2(sz.X / 2, -sz.Y / 4);
        if (shadow) DrawString(_font, at + Vector2.One, s, HorizontalAlignment.Left, -1, size, Colors.Black);
        DrawString(_font, at, s, HorizontalAlignment.Left, -1, size, Colors.White);
    }

    void Row(Vector2 topLeft, float width, string s, int size)
    {
        DrawMultilineString(_font, topLeft + Vector2.One + new Vector2(0, size), s, HorizontalAlignment.Center, width, size, -1, Colors.Black);
        DrawMultilineString(_font, topLeft + new Vector2(0, size), s, HorizontalAlignment.Center, width, size, -1, Colors.White);
    }

    public override void _Draw()
    {
        var sc = GetViewportRect().Size;
        DrawRect(new Rect2(Vector2.Zero, sc), Colors.Black);
        if (!_e.NoBackground && _back != null) DrawTextureRect(_back, new Rect2(sc / 2 - _back.GetSize() / 2, _back.GetSize()), false);
        if (_img != null)
        {
            var s = _img.GetSize();
            float x = _e.AlignX switch { 0 => sc.X / 2 - s.X / 2, 1 => sc.X - s.X, _ => 0 };
            float y = _e.AlignY switch { 0 => sc.Y / 2 - s.Y / 2, 1 => sc.Y - s.Y, _ => 0 };
            DrawTextureRect(_img, new Rect2(x, y, s.X, s.Y), false);
        }
        // the bar: a 304x20 outline filled with blink-meter blocks, 10 px apart
        float bw = 300, bx = sc.X / 2 - bw / 2, by = sc.Y / 2 + 30 - 100;
        DrawRect(new Rect2(bx, by, bw + 4, 20), Colors.White, false, 1);
        if (_meter != null)
            for (int i = 1; i <= (int)((bw - 2) * (_percent / 100f) / 10); i++) DrawTextureRect(_meter, new Rect2(bx + 3 + 10 * (i - 1), by + 3, _meter.GetWidth(), _meter.GetHeight()), false);
        if (_e.Title == "CWM")
        {
            var t = new string(Enumerable.Range(0, Rng.Next(3, 11)).Select(_ => (char)Rng.Next(48, 123)).ToArray());
            Txt(new Vector2(sc.X / 2, sc.Y / 2 + 80), t, 40);
            var chars = _cwmLine.ToCharArray();
            for (int i = 0; i < Rng.Next(10, 16) && chars.Length > 1; i++) chars[Rng.Next(chars.Length - 1)] = (char)Rng.Next(130, 251);
            Row(new Vector2(sc.X / 2 - 200, sc.Y / 2 + 120), 400, new string(chars), 18);
        }
        else
        {
            Txt(new Vector2(sc.X / 2, sc.Y / 2 + 80), _e.Title, 40);
            if (_e.Text.Count > 0) Row(new Vector2(sc.X / 2 - 200, sc.Y / 2 + 120), 400, _e.Text[Mathf.Min(_textIndex, _e.Text.Count - 1)], 18);
        }
        Txt(new Vector2(sc.X / 2, sc.Y / 2 - 100), $"LOADING - {_percent} %", 18);
        if (_waiting != null) Txt(new Vector2(sc.X / 2, sc.Y - 50), _waiting, 18, false);
        else if (_percent == 100) Txt(new Vector2(sc.X / 2, sc.Y - 50), "PRESS ANY KEY TO CONTINUE", 18, false);
    }
}
