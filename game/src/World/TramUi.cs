using System.Collections.Generic;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// The tram console's screen (user 2026-12-18: "a pop-up window like the map that can be clicked to go where the player
/// wants to go", "all text in a CB format"): CB's menu frames (menuwhite/menublack) and Courier New, the game paused and
/// the cursor free, as at a keypad. Every station on the line, by zone; one that can't be reached is greyed with the
/// reason. Click a station to ride; right-click or Esc closes.
/// </summary>
public partial class TramUi : Control
{
    public sealed class Stop { public string Label = "", Zone = "", Why = ""; public bool Here, Ok, Lqz; public int ZoneIdx; public object Key = null!; }

    List<Stop> _stops = new();
    string _title = "", _status = "";
    System.Action<object>? _pick;
    Texture2D? _white, _black;
    Font? _font;
    Vector2 _mouse;
    bool _clicked;
    public bool IsOpen => Visible;
    public static TramUi? Instance;
    /// <summary>Test (--tramui): the open screen saved here, then quit.</summary>
    public static string? ShotPath;
    int _shotFrames;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        _white = Img(@"GFX\menu\menuwhite.jpg");
        _black = Img(@"GFX\menu\menublack.jpg");
        var fp = GamePaths.Resolve(@"GFX\font\cour\Courier New.ttf");
        if (System.IO.File.Exists(fp)) { var ff = new FontFile(); ff.LoadDynamicFont(fp); _font = ff; }
        _font ??= ThemeDB.FallbackFont;
    }

    static Texture2D? Img(string rel)
    {
        var p = GamePaths.Resolve(rel);
        if (!System.IO.File.Exists(p)) return null;
        var im = Image.LoadFromFile(p);
        return im == null ? null : ImageTexture.CreateFromImage(im);
    }

    System.Func<int, int, bool> _through = (_, _) => false;
    /// <param name="through">Whether a car can cross between two zone types.</param>
    public void Open(string title, string status, List<Stop> stops, System.Func<int, int, bool> through, System.Action<object> pick)
    {
        _title = title; _status = status; _stops = stops; _pick = pick; _through = through;
        Visible = true;
        ScpcbD.Core.Menus.Pause(this, true);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sfx.Play2D(this, "SFX\\Interact\\PickItem0.ogg");
        QueueRedraw();
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        ScpcbD.Core.Menus.Pause(this, false);
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) { _mouse = mm.Position; QueueRedraw(); }
        if (e is InputEventMouseButton mb && mb.Pressed)
        {
            _mouse = mb.Position;
            if (mb.ButtonIndex == MouseButton.Right) { Close(); return; }
            if (mb.ButtonIndex == MouseButton.Left) { _clicked = true; QueueRedraw(); }
        }
        AcceptEvent();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (ShotPath != null && ++_shotFrames == 30) { GetViewport().GetTexture().GetImage().SavePng(ShotPath); GetTree().Quit(); }
        if (Input.IsActionJustPressed(Sn.Of("ui_cancel"))) Close();
    }

    float S => Size.Y / 768f;   // CB's menus are laid out for 1024x768
    void Frame(Rect2 r)
    {
        if (_white != null) DrawTextureRectRegion(_white, r, new Rect2(0, 0, Mathf.Min(r.Size.X, _white.GetWidth()), Mathf.Min(r.Size.Y, _white.GetHeight())));
        else DrawRect(r, Colors.White);
        var inner = r.Grow(-3 * S);
        if (_black != null) DrawTextureRectRegion(_black, inner, new Rect2(0, 0, Mathf.Min(inner.Size.X, _black.GetWidth()), Mathf.Min(inner.Size.Y, _black.GetHeight())));
        else DrawRect(inner, Colors.Black);
    }
    void Text(Vector2 p, string s, int size, Color c, bool centre = false)
    {
        int px = Mathf.Max(8, (int)(size * S));
        var sz = _font!.GetStringSize(s, HorizontalAlignment.Left, -1, px);
        var at = centre ? new Vector2(p.X - sz.X / 2, p.Y) : p;
        DrawString(_font, at, s, HorizontalAlignment.Left, -1, px, c);
    }

    // the lines' colours, as on the station signs: Light Containment yellow, Heavy red, Entrance blue; the living
    // quarters' stops on the Entrance line ringed green
    static readonly Color[] LineC = { new(0.95f, 0.78f, 0.15f), new(0.85f, 0.2f, 0.18f), new(0.25f, 0.55f, 0.95f) };
    static readonly Color LqzC = new(0.3f, 0.8f, 0.45f), Grey = new(0.42f, 0.42f, 0.42f);

    /// <summary>A transit map (user 2026-12-18: "look more like a tram map"): one coloured line per zone, its stations as
    /// stops along it, the interchange between the lines at the left (dashed while the line is locked out).</summary>
    public override void _Draw()
    {
        if (!Visible) return;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.6f));
        var lines = new List<(int zone, string name, List<Stop> stops)>();
        foreach (var s in _stops) { int gi = lines.FindIndex(g => g.zone == s.ZoneIdx); if (gi < 0) lines.Add((s.ZoneIdx, s.Zone, new List<Stop> { s })); else lines[gi].stops.Add(s); }
        lines.Sort((a, b) => a.zone.CompareTo(b.zone));
        float w = Mathf.Min(Size.X - 40 * S, 900 * S), lineGap = 150 * S;
        float h = 165 * S + lines.Count * lineGap + 20 * S;
        var win = new Rect2((Size.X - w) / 2, Mathf.Max(10, (Size.Y - h) / 2), w, h);
        Frame(win);
        Text(new Vector2(win.GetCenter().X, win.Position.Y + 46 * S), _title, 30, Colors.White, true);
        Text(new Vector2(win.GetCenter().X, win.Position.Y + 78 * S), _status, 15, new Color(0.75f, 0.75f, 0.75f), true);
        float x0 = win.Position.X + 150 * S, x1 = win.End.X - 50 * S, ix = win.Position.X + 105 * S;
        float y0 = win.Position.Y + 175 * S;
        float lw = 9 * S, rStop = 11 * S;
        object? picked = null;
        // the interchange: a trunk joining the lines at the left
        if (lines.Count > 1)
        {
            float ya = y0, yb = y0 + (lines.Count - 1) * lineGap;
            // each stretch of it solid once a car can cross there
            bool open = true;
            for (int k = 0; k + 1 < lines.Count; k++)
            {
                float y1 = ya + k * lineGap, y2 = y1 + lineGap;
                if (_through(lines[k].zone, lines[k + 1].zone)) { DrawLine(new Vector2(ix, y1), new Vector2(ix, y2), new Color(0.85f, 0.85f, 0.85f), lw * 0.7f); continue; }
                open = false;
                for (float y = y1; y < y2; y += 18 * S) DrawLine(new Vector2(ix, y), new Vector2(ix, Mathf.Min(y + 9 * S, y2)), Grey, lw * 0.7f);
            }
            // light straight to entrance, heavy's lever not set: a way round heavy's line
            if (!open && lines.Count == 3 && _through(lines[0].zone, lines[2].zone))
                DrawPolyline(new[] { new Vector2(ix, ya), new Vector2(ix - 26 * S, ya + 26 * S), new Vector2(ix - 26 * S, yb - 26 * S), new Vector2(ix, yb) }, new Color(0.85f, 0.85f, 0.85f), lw * 0.7f);
            Text(new Vector2(ix, yb + 46 * S), open ? "INTERCHANGE" : "INTERCHANGE LOCKED", 11, open ? new Color(0.8f, 0.8f, 0.8f) : new Color(0.8f, 0.3f, 0.25f), true);
        }
        for (int li = 0; li < lines.Count; li++)
        {
            var (zone, name, stops) = lines[li];
            float y = y0 + li * lineGap;
            var c = LineC[Mathf.Clamp(zone, 0, 2)];
            Text(new Vector2(win.Position.X + 22 * S, y - 60 * S), name + " LINE", 15, c);
            // the line itself, from the interchange to its last stop
            DrawLine(new Vector2(ix, y), new Vector2(x1, y), c, lw);
            if (lines.Count > 1) { DrawCircle(new Vector2(ix, y), rStop * 0.9f, Colors.White); DrawCircle(new Vector2(ix, y), rStop * 0.55f, Colors.Black); }
            float step = stops.Count > 1 ? (x1 - x0) / (stops.Count - 1) : 0;
            for (int i = 0; i < stops.Count; i++)
            {
                var s = stops[i];
                var p = new Vector2(stops.Count > 1 ? x0 + i * step : (x0 + x1) / 2, y);
                var hit = new Rect2(p - new Vector2(Mathf.Max(step / 2, 40 * S), 22 * S), new Vector2(Mathf.Max(step, 80 * S), 70 * S));
                bool over = hit.HasPoint(_mouse) && !s.Here;
                // the stop: white with the line's colour round it; a station that can't be reached hollow and grey
                var ring = s.Lqz ? LqzC : c;
                if (s.Here) { DrawCircle(p, rStop * 1.9f, new Color(1f, 0.85f, 0.3f, 0.35f)); }
                DrawCircle(p, rStop * (over && s.Ok ? 1.3f : 1f), s.Ok || s.Here ? ring : Grey);
                DrawCircle(p, rStop * 0.6f, s.Ok || s.Here ? Colors.White : new Color(0.1f, 0.1f, 0.1f));
                var tc = s.Here ? new Color(1f, 0.85f, 0.3f) : s.Ok ? (over ? Colors.White : new Color(0.85f, 0.85f, 0.85f)) : Grey;
                // labels alternate above and below so neighbours never touch
                bool above = i % 2 == 0;
                Text(new Vector2(p.X, above ? y - 22 * S : y + 36 * S), s.Label, 16, tc, true);
                string sub = s.Here ? "YOU ARE HERE" : s.Why;
                if (sub != "") Text(new Vector2(p.X, above ? y - 40 * S : y + 52 * S), sub, 10, s.Here ? tc : new Color(0.8f, 0.3f, 0.25f), true);
                if (over && _clicked) picked = s;
            }
        }
        Text(new Vector2(win.GetCenter().X, win.End.Y - 16 * S), "Click a station to ride.  Right-click or Esc to close.", 12, new Color(0.6f, 0.6f, 0.6f), true);
        if (_clicked) { _clicked = false; if (picked is Stop ps) { Sfx.Play2D(this, "SFX\\Interact\\Button.ogg"); if (ps.Ok) { Close(); _pick?.Invoke(ps.Key); } else _status = $"{ps.Label}: {ps.Why}"; QueueRedraw(); } }
    }
}
