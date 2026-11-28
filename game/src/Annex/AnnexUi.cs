using System;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>
/// The annex's screen layer: a dialog box with numbered replies (keys 1-4, Esc closes), a text
/// document reader (click or Esc closes), a full-screen tint that modules request each tick, a
/// fade-to-black, and a centred caption for visions.
/// </summary>
public partial class AnnexUi : CanvasLayer
{
    public PlayerController Player = null!;

    PanelContainer _dialog = null!, _doc = null!;
    Label _dialogText = null!, _docText = null!, _docTitle = null!, _caption = null!;
    ColorRect _tint = null!, _fade = null!;
    Action<int>? _onPick;
    int _options;
    public bool DialogOpen => _dialog.Visible;
    public bool DocOpen => _doc.Visible;

    Color _tintWant; float _tintA;
    /// <summary>Fade to black: 0 clear .. 1 black.</summary>
    public float Fade;
    float _captionTimer;

    public override void _Ready()
    {
        Layer = 5;
        Font? font = null;
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); font = ff; }

        _tint = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _tint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_tint);
        _fade = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_fade);

        _caption = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _caption.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _caption.OffsetLeft = -420; _caption.OffsetRight = 420; _caption.OffsetTop = -120; _caption.OffsetBottom = 120;
        Style(_caption, font, 22);
        AddChild(_caption);

        _dialog = Panel(new Color(0.05f, 0.05f, 0.05f, 0.88f));
        _dialog.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        _dialog.OffsetLeft = -430; _dialog.OffsetRight = 430; _dialog.OffsetTop = -330; _dialog.OffsetBottom = -110;
        _dialogText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        Style(_dialogText, font, 17);
        _dialog.AddChild(_dialogText);
        AddChild(_dialog);

        _doc = Panel(new Color(0.93f, 0.91f, 0.84f, 0.98f));
        _doc.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _doc.OffsetLeft = -360; _doc.OffsetRight = 360; _doc.OffsetTop = -330; _doc.OffsetBottom = 330;
        var vb = new VBoxContainer();
        _docTitle = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        Style(_docTitle, font, 20, Colors.Black);
        _docText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        Style(_docText, font, 14, new Color(0.1f, 0.1f, 0.1f));
        var hint = new Label { Text = "[click or Esc to close]", HorizontalAlignment = HorizontalAlignment.Right };
        Style(hint, font, 12, new Color(0.3f, 0.3f, 0.3f));
        vb.AddChild(_docTitle); vb.AddChild(_docText); vb.AddChild(hint);
        _doc.AddChild(vb);
        AddChild(_doc);
        _dialog.Visible = _doc.Visible = false;
    }

    static PanelContainer Panel(Color bg)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = new Color(0.5f, 0.5f, 0.5f), ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 14, ContentMarginBottom = 14 };
        sb.SetBorderWidthAll(2);
        p.AddThemeStyleboxOverride("panel", sb);
        return p;
    }

    static void Style(Label l, Font? f, int size, Color? c = null)
    {
        if (f != null) l.AddThemeFontOverride("font", f);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", c ?? new Color(0.9f, 0.9f, 0.9f));
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
    }

    /// <summary>A line from someone, with numbered replies (empty = just "[1] ..." to continue).</summary>
    public void ShowDialog(string speaker, string text, string[] options, Action<int>? onPick)
    {
        _onPick = onPick;
        _options = options.Length;
        var s = speaker != "" ? $"{speaker}:\n\"{text}\"\n" : text + "\n";
        for (int i = 0; i < options.Length; i++) s += $"\n  [{i + 1}] {options[i]}";
        if (options.Length == 0) s += "\n  [1] ...";
        _dialogText.Text = s;
        _dialog.Visible = true;
    }

    public void CloseDialog() { _dialog.Visible = false; _onPick = null; }

    public void ShowDocument(string title, string body)
    {
        _docTitle.Text = title;
        _docText.Text = body;
        _doc.Visible = true;
    }

    /// <summary>Request a full-screen tint for this tick; the strongest request wins.</summary>
    public void Tint(Color c) { if (c.A > _tintWant.A) _tintWant = c; }

    public void Caption(string text, float seconds) { _caption.Text = text; _captionTimer = seconds; }

    public override void _Process(double delta)
    {
        _tintA = Mathf.MoveToward(_tintA, _tintWant.A, (float)delta * 2.5f);
        _tint.Color = new Color(_tintWant.R, _tintWant.G, _tintWant.B, _tintA);
        _tintWant = new Color(_tintWant.R, _tintWant.G, _tintWant.B, 0);
        _fade.Color = new Color(0, 0, 0, Mathf.Clamp(Fade, 0, 1));
        if (_captionTimer > 0) _captionTimer -= (float)delta;
        _caption.Modulate = new Color(1, 1, 1, Mathf.Clamp(_captionTimer, 0, 1));
        // walking away closes a dialog
        if (_dialog.Visible && Player.KillTimer < 0) CloseDialog();
    }

    public override void _Input(InputEvent e)
    {
        if (_doc.Visible && (e is InputEventMouseButton { Pressed: true } || e is InputEventKey { Pressed: true, Keycode: Key.Escape }))
        {
            _doc.Visible = false;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!_dialog.Visible || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        int n = k.Keycode switch { Key.Key1 => 1, Key.Key2 => 2, Key.Key3 => 3, Key.Key4 => 4, Key.Key5 => 5, Key.Escape => -1, _ => 0 };
        if (n == 0) return;
        if (n > Mathf.Max(_options, 1)) return;
        var pick = _onPick;
        CloseDialog();
        GetViewport().SetInputAsHandled();
        pick?.Invoke(n == -1 ? -1 : n - 1);
    }
}
