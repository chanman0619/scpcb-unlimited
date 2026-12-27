using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Game;

/// <summary>
/// S-NAV view and waypoints (user 2026-12-18): every S-NAV pans with the arrow keys and zooms with the mouse wheel while
/// it's held. The 310 and the Ultimate (the ones with the full map) also have a control mode (user 2026-12-19): right click
/// takes the mouse onto the S-NAV's screen - a cursor kept inside the screen, pushing at its edge (or dragging with the
/// middle button) pans the map, left drag draws on it, a double left click drops a waypoint (or edits the one there), right
/// click leaves the mode with the S-NAV still out. Waypoints and drawings are saved with the game.
/// </summary>
public static class NavWaypoints
{
    public sealed class Waypoint
    {
        public float X, Z, Y;   // Blitz units (X east, Z north, Y the floor it was set on)
        public string Name = "";
        public int Colour;
        public int Icon;
        public bool ShowLabel = true;
    }

    /// <summary>A line drawn on the map: points in Blitz units (x east, y north), on the floor at Y.</summary>
    public sealed class Stroke
    {
        public readonly List<Vector2> Pts = new();
        public float Y;
        public int Colour;
    }

    public static readonly List<Waypoint> All = new();
    public static readonly List<Stroke> Strokes = new();
    public const int MaxInk = 6000;   // points over every stroke (keeps the save small)
    public static int InkCount => Strokes.Sum(s => s.Pts.Count);

    public static readonly (string name, Color c)[] Palette =
    {
        ("RED", new Color(0.9f, 0.12f, 0.1f)), ("ORANGE", new Color(1f, 0.55f, 0.1f)), ("YELLOW", new Color(0.95f, 0.85f, 0.15f)),
        ("GREEN", new Color(0.15f, 0.8f, 0.25f)), ("CYAN", new Color(0.2f, 0.85f, 0.9f)), ("BLUE", new Color(0.2f, 0.35f, 0.95f)),
        ("PURPLE", new Color(0.7f, 0.3f, 0.9f)), ("WHITE", new Color(0.95f, 0.95f, 0.95f)),
    };
    public static readonly string[] Icons = { "DIAMOND", "CIRCLE", "SQUARE", "TRIANGLE", "STAR", "CROSS" };

    // ---- the view (shared by all S-NAVs; reset when the S-NAV is put away)
    public static float Zoom = 1f;
    /// <summary>Where the screen's middle is, relative to the player (Blitz units: x east, y north).</summary>
    public static Vector2 Pan;
    // the map's borders are drawn as lines, so it stays readable zoomed right out (user 2026-12-19: the scaled-down
    // border textures vanished)
    public const float MinZoom = 0.25f, MaxZoom = 3f;
    public static void ResetView() { Zoom = 1f; Pan = Vector2.Zero; Control = false; }

    // ---- control mode
    public static bool Control;
    public static int Pen;   // the drawing colour (a Palette index)

    public static bool HasWaypoints(string itemName) => itemName is "S-NAV 310 Navigator" or "S-NAV Navigator Ultimate";

    /// <summary>Set by the HUD: right click with a waypoint S-NAV in hand (enters control mode).</summary>
    public static System.Func<bool>? RequestControl;

    public static void Reset() { SetGlobal(false); All.Clear(); Strokes.Clear(); _stashWp.Clear(); _stashInk.Clear(); Others.Clear(); ResetView(); Pen = 0; }

    // ---- the co-op global map (user 2026-12-20: "switches between the local players snav map and a global map that every
    // player can see", 310 and Ultimate). Each player has a local layer (their own marks, as ever) and a layer of their
    // own on the global map; the global map shows every player's global layer and where the team is. All/Strokes are
    // always the layer being drawn on: switching swaps them with the other, so the drawing code doesn't change. Each
    // player edits only their own marks, so nobody's drawing overwrites anybody else's (CoopNet carries them).

    public static bool Global { get; private set; }
    static readonly List<Waypoint> _stashWp = new();
    static readonly List<Stroke> _stashInk = new();
    /// <summary>The other players' global layers, by slot.</summary>
    public static readonly Dictionary<int, (List<Waypoint> wp, List<Stroke> ink)> Others = new();

    public static void SetGlobal(bool on)
    {
        if (on == Global) return;
        var w = All.ToList(); All.Clear(); All.AddRange(_stashWp); _stashWp.Clear(); _stashWp.AddRange(w);
        var k = Strokes.ToList(); Strokes.Clear(); Strokes.AddRange(_stashInk); _stashInk.Clear(); _stashInk.AddRange(k);
        Global = on;
    }

    /// <summary>My global layer, as sent to the others.</summary>
    public static string MineGlobal() => Global ? Pack(All, Strokes) : Pack(_stashWp, _stashInk);
    public static string Pack(List<Waypoint> wp, List<Stroke> ink) => Save(wp) + "\u001e" + SaveInk(ink);

    /// <summary>My own global layer put back (a co-op save loaded, or the host returning it to a player who came back).</summary>
    public static void SetMineGlobal(string data)
    {
        int cut = data.IndexOf('\u001e');
        var wp = Global ? All : _stashWp; var ink = Global ? Strokes : _stashInk;
        wp.Clear(); ink.Clear();
        Parse(cut < 0 ? data : data[..cut], wp);
        if (cut >= 0) ParseInk(data[(cut + 1)..], ink);
    }

    /// <summary>A player's global layer packed for a co-op save ("" if they marked nothing).</summary>
    public static string OthersPacked(int slot) => Others.TryGetValue(slot, out var l) && (l.wp.Count > 0 || l.ink.Count > 0) ? Pack(l.wp, l.ink) : "";

    /// <summary>Someone's global layer arrived.</summary>
    public static void SetOthers(int slot, string data)
    {
        int cut = data.IndexOf('\u001e');
        var wp = new List<Waypoint>(); var ink = new List<Stroke>();
        Parse(cut < 0 ? data : data[..cut], wp);
        if (cut >= 0) ParseInk(data[(cut + 1)..], ink);
        Others[slot] = (wp, ink);
    }

    // the save keeps the local layer, whichever is up
    public static string SaveLocal() => Global ? Save(_stashWp) : Save();
    public static string SaveLocalInk() => Global ? SaveInk(_stashInk) : SaveInk();

    /// <summary>Waypoints handed over by something else (SCP-155's door codes): onto my own map, in place of any of the same name.</summary>
    public static string PackList(List<Waypoint> wp) => Save(wp);
    public static void Give(string packed) { var got = new List<Waypoint>(); Parse(packed, got); var mine = Global ? _stashWp : All; mine.RemoveAll(w => got.Any(g => g.Name == w.Name)); mine.AddRange(got); }

    static readonly System.Globalization.CultureInfo Ci = System.Globalization.CultureInfo.InvariantCulture;
    static string F(float v) => v.ToString("0.#", Ci);

    public static string Save() => Save(All);

    static string Save(List<Waypoint> list) => string.Join("|", list.Select(w =>
        string.Join(";", w.X.ToString("0.###", Ci), w.Z.ToString("0.###", Ci), w.Y.ToString("0.###", Ci), w.Colour, Clean(w.Name), w.Icon, w.ShowLabel ? 1 : 0)));

    public static void Load(string s) { SetGlobal(false); _stashWp.Clear(); _stashInk.Clear(); Others.Clear(); Parse(s, All); }

    static void Parse(string s, List<Waypoint> into)
    {
        into.Clear();
        foreach (var part in s.Split('|', System.StringSplitOptions.RemoveEmptyEntries))
        {
            var f = part.Split(';');
            if (f.Length < 5) continue;
            if (!float.TryParse(f[0], System.Globalization.NumberStyles.Float, Ci, out float x) || !float.TryParse(f[1], System.Globalization.NumberStyles.Float, Ci, out float z)
                || !float.TryParse(f[2], System.Globalization.NumberStyles.Float, Ci, out float y) || !int.TryParse(f[3], out int c)) continue;
            var w = new Waypoint { X = x, Z = z, Y = y, Colour = Mathf.Clamp(c, 0, Palette.Length - 1), Name = f[4] };
            if (f.Length > 5 && int.TryParse(f[5], out int ic)) w.Icon = Mathf.Clamp(ic, 0, Icons.Length - 1);
            if (f.Length > 6) w.ShowLabel = f[6] != "0";
            into.Add(w);
        }
    }

    /// <summary>The drawings: "y;colour;x,z x,z ..." per stroke, joined by '|'.</summary>
    public static string SaveInk() => SaveInk(Strokes);

    static string SaveInk(List<Stroke> list) => string.Join("|", list.Where(k => k.Pts.Count > 0).Select(k =>
        $"{F(k.Y)};{k.Colour};" + string.Join(" ", k.Pts.Select(p => F(p.X) + "," + F(p.Y)))));

    public static void LoadInk(string s) { SetGlobal(false); ParseInk(s, Strokes); }

    static void ParseInk(string s, List<Stroke> into)
    {
        into.Clear();
        foreach (var part in s.Split('|', System.StringSplitOptions.RemoveEmptyEntries))
        {
            var f = part.Split(';');
            if (f.Length < 3 || !float.TryParse(f[0], System.Globalization.NumberStyles.Float, Ci, out float y) || !int.TryParse(f[1], out int c)) continue;
            var k = new Stroke { Y = y, Colour = Mathf.Clamp(c, 0, Palette.Length - 1) };
            foreach (var pt in f[2].Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
            {
                var xz = pt.Split(',');
                if (xz.Length == 2 && float.TryParse(xz[0], System.Globalization.NumberStyles.Float, Ci, out float px) && float.TryParse(xz[1], System.Globalization.NumberStyles.Float, Ci, out float pz))
                    k.Pts.Add(new Vector2(px, pz));
            }
            if (k.Pts.Count > 0) into.Add(k);
        }
    }

    public static string Clean(string s)
    {
        s = new string(s.Where(ch => ch != '|' && ch != ';' && !char.IsControl(ch)).ToArray()).Trim().ToUpperInvariant();
        return s.Length > 14 ? s[..14] : s;
    }

    /// <summary>A waypoint's mark (map and dialog): its shape at p, radius r, filled (or an outline: set on another floor).</summary>
    public static void DrawIcon(CanvasItem cv, int icon, Vector2 p, float r, Color c, bool filled)
    {
        Vector2[] Poly(int n, float rr, float a0) => Enumerable.Range(0, n).Select(i => p + new Vector2(Mathf.Cos(a0 + i * Mathf.Tau / n), Mathf.Sin(a0 + i * Mathf.Tau / n)) * rr).ToArray();
        Vector2[] pts = icon switch
        {
            1 => Poly(14, r * 0.9f, 0),
            2 => new[] { p + new Vector2(-r, -r) * 0.8f, p + new Vector2(r, -r) * 0.8f, p + new Vector2(r, r) * 0.8f, p + new Vector2(-r, r) * 0.8f },
            3 => Poly(3, r * 1.1f, -Mathf.Pi / 2),
            4 => Enumerable.Range(0, 10).Select(i => p + new Vector2(Mathf.Cos(-Mathf.Pi / 2 + i * Mathf.Pi / 5), Mathf.Sin(-Mathf.Pi / 2 + i * Mathf.Pi / 5)) * (i % 2 == 0 ? r * 1.2f : r * 0.5f)).ToArray(),
            _ => new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0) },
        };
        if (icon == 5)
        {
            float k = r * 0.8f;
            cv.DrawLine(p + new Vector2(-k, -k), p + new Vector2(k, k), Colors.Black, 5f); cv.DrawLine(p + new Vector2(-k, k), p + new Vector2(k, -k), Colors.Black, 5f);
            cv.DrawLine(p + new Vector2(-k, -k), p + new Vector2(k, k), c, filled ? 3f : 1.5f); cv.DrawLine(p + new Vector2(-k, k), p + new Vector2(k, -k), c, filled ? 3f : 1.5f);
            return;
        }
        var closed = pts.Append(pts[0]).ToArray();
        cv.DrawPolyline(closed, Colors.Black, 3.5f);
        if (filled) cv.DrawColoredPolygon(pts, c);
        else cv.DrawPolyline(closed, c, 1.5f);
    }
}

/// <summary>A small square button showing one waypoint shape (the dialog's icon row).</summary>
public partial class NavIconButton : Button
{
    public int Icon;
    public System.Func<Color>? Tint;
    public override void _Draw()
    {
        if (ButtonPressed) DrawRect(new Rect2(Vector2.Zero, Size), Colors.White, false, 2);
        NavWaypoints.DrawIcon(this, Icon, Size / 2, Size.X * 0.3f, Tint?.Invoke() ?? Colors.White, true);
    }
}

/// <summary>The panel for customising a waypoint: name, colour, shape, whether its name shows on the map. Opens over the
/// game, which pauses like the inventory. Esc or right click cancels.</summary>
public partial class NavWaypointDialog : PanelContainer
{
    NavWaypoints.Waypoint? _wp;
    bool _isNew;
    LineEdit _name = null!;
    CheckBox _label = null!;
    Button _del = null!;
    readonly List<Button> _swatches = new();
    readonly List<NavIconButton> _icons = new();
    int _colour, _icon;
    bool _wasPaused;
    Input.MouseModeEnum _wasMouse;

    public bool IsOpen => Visible;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        var sb = new StyleBoxFlat { BgColor = new Color(0.06f, 0.07f, 0.06f, 0.95f), BorderColor = new Color(0.55f, 0.6f, 0.5f), ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 12, ContentMarginBottom = 12 };
        sb.SetBorderWidthAll(2);
        AddThemeStyleboxOverride("panel", sb);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        AddChild(v);
        v.AddChild(new Label { Text = "S-NAV WAYPOINT", HorizontalAlignment = HorizontalAlignment.Center });
        _name = new LineEdit { PlaceholderText = "NAME", MaxLength = 14, CustomMinimumSize = new Vector2(280, 0) };
        _name.TextSubmitted += _ => Close(true);
        v.AddChild(_name);

        v.AddChild(new Label { Text = "COLOUR" });
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        v.AddChild(row);
        for (int i = 0; i < NavWaypoints.Palette.Length; i++)
        {
            int k = i;
            var b = new Button { CustomMinimumSize = new Vector2(28, 28), ToggleMode = true, TooltipText = NavWaypoints.Palette[i].name, FocusMode = FocusModeEnum.None };
            var st = new StyleBoxFlat { BgColor = NavWaypoints.Palette[i].c };
            var sel = new StyleBoxFlat { BgColor = NavWaypoints.Palette[i].c, BorderColor = Colors.White };
            sel.SetBorderWidthAll(3);
            b.AddThemeStyleboxOverride("normal", st); b.AddThemeStyleboxOverride("hover", st);
            b.AddThemeStyleboxOverride("pressed", sel); b.AddThemeStyleboxOverride("hover_pressed", sel);
            b.Pressed += () => PickColour(k);
            row.AddChild(b);
            _swatches.Add(b);
        }

        v.AddChild(new Label { Text = "MARKER" });
        var irow = new HBoxContainer();
        irow.AddThemeConstantOverride("separation", 6);
        v.AddChild(irow);
        for (int i = 0; i < NavWaypoints.Icons.Length; i++)
        {
            int k = i;
            var b = new NavIconButton { Icon = i, CustomMinimumSize = new Vector2(38, 38), ToggleMode = true, TooltipText = NavWaypoints.Icons[i], FocusMode = FocusModeEnum.None,
                Tint = () => NavWaypoints.Palette[_colour].c };
            b.Pressed += () => PickIcon(k);
            irow.AddChild(b);
            _icons.Add(b);
        }

        _label = new CheckBox { Text = "SHOW NAME ON MAP", FocusMode = FocusModeEnum.None };
        v.AddChild(_label);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 12);
        v.AddChild(buttons);
        var ok = new Button { Text = "OK", CustomMinimumSize = new Vector2(90, 0) }; ok.Pressed += () => Close(true);
        _del = new Button { Text = "DELETE", CustomMinimumSize = new Vector2(90, 0) }; _del.Pressed += Delete;
        var cancel = new Button { Text = "CANCEL", CustomMinimumSize = new Vector2(90, 0) }; cancel.Pressed += () => Close(false);
        buttons.AddChild(ok); buttons.AddChild(_del); buttons.AddChild(cancel);
    }

    void PickColour(int k)
    {
        _colour = k;
        for (int i = 0; i < _swatches.Count; i++) _swatches[i].SetPressedNoSignal(i == k);
        foreach (var b in _icons) b.QueueRedraw();
    }

    void PickIcon(int k)
    {
        _icon = k;
        for (int i = 0; i < _icons.Count; i++) { _icons[i].SetPressedNoSignal(i == k); _icons[i].QueueRedraw(); }
    }

    /// <summary>Opens on a waypoint; a new one is only added to the map when OK is pressed.</summary>
    public void Open(NavWaypoints.Waypoint wp, bool isNew)
    {
        _wp = wp; _isNew = isNew;
        _name.Text = wp.Name;
        _label.ButtonPressed = wp.ShowLabel;
        _del.Visible = !isNew;
        PickColour(wp.Colour);
        PickIcon(wp.Icon);
        _wasPaused = ScpcbD.Core.Menus.Paused(GetTree()); _wasMouse = Input.MouseMode;
        ScpcbD.Core.Menus.Pause(this, true);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Visible = true;
        ResetSize();
        var vp = GetViewportRect().Size;
        Position = new Vector2((vp.X - Size.X) / 2, vp.Y * 0.25f);
        _name.GrabFocus();
        _name.SelectAll();
    }

    void Delete()
    {
        if (_wp != null) NavWaypoints.All.Remove(_wp);
        Messages.Show("Waypoint removed.", 140);
        Finish();
    }

    void Close(bool keep)
    {
        if (_wp != null && keep)
        {
            if (_isNew) NavWaypoints.All.Add(_wp);
            _wp.Colour = _colour; _wp.Icon = _icon; _wp.ShowLabel = _label.ButtonPressed;
            string n = NavWaypoints.Clean(_name.Text);
            _wp.Name = n == "" ? $"WP {NavWaypoints.All.IndexOf(_wp) + 1}" : n;
            Messages.Show($"Waypoint \"{_wp.Name}\" set.", 140);
        }
        Finish();
    }

    void Finish()
    {
        _wp = null;
        Visible = false;
        _name.ReleaseFocus();
        ScpcbD.Core.Menus.Pause(this, _wasPaused);
        Input.MouseMode = _wasMouse;
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        // Esc or right click: back to the S-NAV, nothing changed (user 2026-12-19)
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape } || e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        { Close(false); GetViewport().SetInputAsHandled(); }
    }
}
