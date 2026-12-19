using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Game;

/// <summary>
/// S-NAV view and waypoints (user 2026-12-18): every S-NAV pans with the arrow keys and zooms with the mouse wheel while
/// it's held; the 310 and the Ultimate (the ones with the full map) also take waypoints - right click drops one at the
/// middle of the screen (or edits the one there), with a name and a colour. Waypoints are saved with the game.
/// </summary>
public static class NavWaypoints
{
    public sealed class Waypoint
    {
        public float X, Z, Y;   // Blitz units (X east, Z north, Y the floor it was set on)
        public string Name = "";
        public int Colour;
    }

    public static readonly List<Waypoint> All = new();
    public static readonly (string name, Color c)[] Palette =
    {
        ("RED", new Color(0.9f, 0.12f, 0.1f)), ("ORANGE", new Color(1f, 0.55f, 0.1f)), ("YELLOW", new Color(0.95f, 0.85f, 0.15f)),
        ("GREEN", new Color(0.15f, 0.8f, 0.25f)), ("CYAN", new Color(0.2f, 0.85f, 0.9f)), ("BLUE", new Color(0.2f, 0.35f, 0.95f)),
        ("PURPLE", new Color(0.7f, 0.3f, 0.9f)), ("WHITE", new Color(0.95f, 0.95f, 0.95f)),
    };

    // ---- the view (shared by all S-NAVs; reset when the S-NAV is put away)
    public static float Zoom = 1f;
    /// <summary>Where the screen's middle is, relative to the player (Blitz units: x east, y north).</summary>
    public static Vector2 Pan;
    public const float MinZoom = 0.45f, MaxZoom = 2.6f;
    public static void ResetView() { Zoom = 1f; Pan = Vector2.Zero; }

    public static bool HasWaypoints(string itemName) => itemName is "S-NAV 310 Navigator" or "S-NAV Navigator Ultimate";

    /// <summary>Set by the HUD: right click with a waypoint S-NAV in hand.</summary>
    public static System.Func<bool>? RequestPlace;

    public static void Reset() { All.Clear(); ResetView(); }

    public static string Save() => string.Join("|", All.Select(w =>
        string.Join(";", w.X.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), w.Z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
            w.Y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), w.Colour, Clean(w.Name))));

    public static void Load(string s)
    {
        All.Clear();
        foreach (var part in s.Split('|', System.StringSplitOptions.RemoveEmptyEntries))
        {
            var f = part.Split(';');
            if (f.Length < 5) continue;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (!float.TryParse(f[0], System.Globalization.NumberStyles.Float, ci, out float x) || !float.TryParse(f[1], System.Globalization.NumberStyles.Float, ci, out float z)
                || !float.TryParse(f[2], System.Globalization.NumberStyles.Float, ci, out float y) || !int.TryParse(f[3], out int c)) continue;
            All.Add(new Waypoint { X = x, Z = z, Y = y, Colour = Mathf.Clamp(c, 0, Palette.Length - 1), Name = f[4] });
        }
    }

    public static string Clean(string s)
    {
        s = new string(s.Where(ch => ch != '|' && ch != ';' && !char.IsControl(ch)).ToArray()).Trim().ToUpperInvariant();
        return s.Length > 14 ? s[..14] : s;
    }
}

/// <summary>The little panel for naming and colouring a waypoint (opens over the game, which pauses like the inventory).</summary>
public partial class NavWaypointDialog : PanelContainer
{
    NavWaypoints.Waypoint? _wp;
    bool _isNew;
    LineEdit _name = null!;
    readonly List<Button> _swatches = new();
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
        _name = new LineEdit { PlaceholderText = "NAME", MaxLength = 14, CustomMinimumSize = new Vector2(260, 0) };
        _name.TextSubmitted += _ => Close(true);
        v.AddChild(_name);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        v.AddChild(row);
        for (int i = 0; i < NavWaypoints.Palette.Length; i++)
        {
            int k = i;
            var b = new Button { CustomMinimumSize = new Vector2(28, 28), ToggleMode = true, TooltipText = NavWaypoints.Palette[i].name };
            var st = new StyleBoxFlat { BgColor = NavWaypoints.Palette[i].c };
            var sel = new StyleBoxFlat { BgColor = NavWaypoints.Palette[i].c, BorderColor = Colors.White };
            sel.SetBorderWidthAll(3);
            b.AddThemeStyleboxOverride("normal", st); b.AddThemeStyleboxOverride("hover", st);
            b.AddThemeStyleboxOverride("pressed", sel); b.AddThemeStyleboxOverride("hover_pressed", sel);
            b.Pressed += () => Pick(k);
            row.AddChild(b);
            _swatches.Add(b);
        }
        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        buttons.AddThemeConstantOverride("separation", 12);
        v.AddChild(buttons);
        var ok = new Button { Text = "OK", CustomMinimumSize = new Vector2(90, 0) }; ok.Pressed += () => Close(true);
        var del = new Button { Text = "DELETE", CustomMinimumSize = new Vector2(90, 0) }; del.Pressed += Delete;
        var cancel = new Button { Text = "CANCEL", CustomMinimumSize = new Vector2(90, 0) }; cancel.Pressed += () => Close(false);
        buttons.AddChild(ok); buttons.AddChild(del); buttons.AddChild(cancel);
    }

    void Pick(int k)
    {
        if (_wp == null) return;
        _wp.Colour = k;
        for (int i = 0; i < _swatches.Count; i++) _swatches[i].SetPressedNoSignal(i == k);
    }

    public void Open(NavWaypoints.Waypoint wp, bool isNew)
    {
        _wp = wp; _isNew = isNew;
        if (isNew) NavWaypoints.All.Add(wp);
        _name.Text = wp.Name;
        Pick(wp.Colour);
        _wasPaused = GetTree().Paused; _wasMouse = Input.MouseMode;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Visible = true;
        ResetSize();
        var vp = GetViewportRect().Size;
        Position = new Vector2((vp.X - Size.X) / 2, vp.Y * 0.3f);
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
        if (_wp == null) { Finish(); return; }
        if (!keep && _isNew) NavWaypoints.All.Remove(_wp);
        else if (keep)
        {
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
        GetTree().Paused = _wasPaused;
        Input.MouseMode = _wasMouse;
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { Close(false); GetViewport().SetInputAsHandled(); }
    }
}
