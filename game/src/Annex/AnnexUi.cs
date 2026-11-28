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
    ColorRect _tint = null!, _fade = null!, _vignette = null!;
    ShaderMaterial _vigMat = null!;
    Color _vigColor; float _vigWant, _vigA;
    Action<int>? _onPick;
    int _options;
    public bool DialogOpen => _dialog.Visible;
    public bool DocOpen => _doc.Visible;

    Color _tintWant; float _tintA;
    Font? _font;
    sealed class MeterRow { public Control Root = null!; public Label Name = null!, Status = null!; public TextureRect Bar = null!, Icon = null!; public ReferenceRect Frame = null!; public float Seen; }
    readonly System.Collections.Generic.List<MeterRow> _meters = new();
    PanelContainer _remote = null!, _prompt = null!;
    Label _remoteText = null!, _promptTitle = null!;
    LineEdit _promptEdit = null!;
    float _remoteSeen;
    System.Action<string>? _promptDone;
    public bool PromptOpen => _prompt.Visible;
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
        // a vignette that creeps in from the screen edges (SCP-009's frost)
        _vigMat = new ShaderMaterial { Shader = new Shader { Code = @"shader_type canvas_item;
uniform vec4 tint : source_color = vec4(0.7, 0.0, 0.05, 1.0);
uniform float amount = 0.0;
float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898,78.233))) * 43758.5453); }
void fragment(){
    vec2 d = UV - 0.5; d.x *= 1.6;
    float r = length(d);
    float edge = smoothstep(0.95 - amount * 0.85, 1.05 - amount * 0.6, r + (h(floor(UV * 90.0)) - 0.5) * 0.08 * amount);
    COLOR = vec4(tint.rgb * (0.7 + 0.3 * h(floor(UV * 160.0))), edge * clamp(amount * 1.5, 0.0, 0.95));
}" } };
        _vignette = new ColorRect { Material = _vigMat, MouseFilter = Control.MouseFilterEnum.Ignore };
        _vignette.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_vignette);
        _fade = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_fade);

        _caption = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _caption.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _caption.OffsetLeft = -420; _caption.OffsetRight = 420; _caption.OffsetTop = -120; _caption.OffsetBottom = 120;
        Style(_caption, font, 22);
        AddChild(_caption);

        _font = font;
        _remote = Panel(new Color(0.02f, 0.06f, 0.03f, 0.85f));
        _remote.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        _remote.OffsetLeft = -560; _remote.OffsetTop = -96; _remote.OffsetRight = -16; _remote.OffsetBottom = -16;
        _remoteText = new Label();
        Style(_remoteText, font, 14, new Color(0.5f, 1f, 0.6f));
        _remote.AddChild(_remoteText);
        _remote.Visible = false;
        AddChild(_remote);

        _prompt = Panel(new Color(0.05f, 0.05f, 0.05f, 0.92f));
        _prompt.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _prompt.OffsetLeft = -260; _prompt.OffsetRight = 260; _prompt.OffsetTop = -60; _prompt.OffsetBottom = 60;
        var pv = new VBoxContainer();
        _promptTitle = new Label();
        Style(_promptTitle, font, 16);
        _promptEdit = new LineEdit { MaxLength = 24, CustomMinimumSize = new Vector2(480, 34) };
        if (font != null) _promptEdit.AddThemeFontOverride("font", font);
        _promptEdit.AddThemeFontSizeOverride("font_size", 18);
        _promptEdit.TextSubmitted += t => ClosePrompt(true);
        var ph = new Label { Text = "[Enter] confirm   [Esc] cancel" };
        Style(ph, font, 12, new Color(0.6f, 0.6f, 0.6f));
        pv.AddChild(_promptTitle); pv.AddChild(_promptEdit); pv.AddChild(ph);
        _prompt.AddChild(pv);
        _prompt.Visible = false;
        AddChild(_prompt);

        _dialog = Panel(new Color(0.05f, 0.05f, 0.05f, 0.88f));
        _dialog.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        _dialog.OffsetLeft = -360; _dialog.OffsetRight = 470; _dialog.OffsetTop = -470; _dialog.OffsetBottom = -250;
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

    TextureRect? _docPage;

    /// <summary>Shows a document as a CB-style page (AnnexDocs), centred and scaled to the screen like CB's.</summary>
    public void ShowDocument(string title, string body)
    {
        var tex = AnnexDocs.Render(title, body);
        if (_docPage == null)
        {
            _docPage = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
            _docPage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _docPage.OffsetTop = 24; _docPage.OffsetBottom = -24;
            AddChild(_docPage);
        }
        _docPage.Texture = tex;
        _docPage.Visible = true;
        _doc.Visible = true;
        _doc.Modulate = new Color(1, 1, 1, 0); // the old text panel stays only as the open/close state
    }

    /// <summary>Request a full-screen tint for this tick; the strongest request wins.</summary>
    public void Tint(Color c) { if (c.A > _tintWant.A) _tintWant = c; }

    /// <summary>Request an edge vignette for this tick (0..1 how far it has crept in).</summary>
    public void Vignette(Color c, float amount) { if (amount > _vigWant) { _vigWant = amount; _vigColor = c; } }

    /// <summary>
    /// A controlled NPC's meter row for this frame, stacked above the player's meters: its name and
    /// status in its own colour, its blink bar tinted that colour (the player's stays white).
    /// frac = share of its blink interval left (0 = eyes shut).
    /// </summary>
    public void NpcMeter(int row, string name, Color color, float frac, string status)
    {
        while (_meters.Count <= row) _meters.Add(MakeRow(_meters.Count));
        var m = _meters[row];
        m.Seen = 0.2f;
        m.Name.Text = name;
        m.Name.AddThemeColorOverride("font_color", color);
        m.Status.Text = status;
        m.Frame.BorderColor = color;
        m.Icon.Modulate = color;
        m.Bar.Size = new Vector2(Mathf.Floor(200 * Mathf.Clamp(frac, 0, 1) / 10f) * 10, 16);
        m.Bar.Modulate = frac <= 0 ? color.Darkened(0.6f) : color;
    }

    /// <summary>Kept for single-NPC callers: row 0 in white-blue.</summary>
    public void NpcBlink(string name, float frac) => NpcMeter(0, name, new Color(0.6f, 0.85f, 1f), frac, "");

    MeterRow MakeRow(int i)
    {
        var m = new MeterRow();
        m.Root = new Control { Position = new Vector2(28, 566 - i * 52), Size = new Vector2(420, 46), MouseFilter = Control.MouseFilterEnum.Ignore };
        m.Name = new Label { Position = new Vector2(52, -2) };
        Style(m.Name, _font, 14);
        m.Status = new Label { Position = new Vector2(262, 21) };
        Style(m.Status, _font, 12, new Color(0.75f, 0.75f, 0.75f));
        m.Frame = new ReferenceRect { Position = new Vector2(51, 19), Size = new Vector2(206, 22), BorderWidth = 2, EditorOnly = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        m.Bar = new TextureRect { Position = new Vector2(54, 22), Size = new Vector2(200, 16), Texture = ScpcbD.World.TextureCache.Load(GamePaths.Resolve("GFX" + System.IO.Path.DirectorySeparatorChar + "BlinkMeter.jpg")), StretchMode = TextureRect.StretchModeEnum.Tile, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore };
        m.Icon = new TextureRect { Position = new Vector2(0, 14), Size = new Vector2(32, 32), Texture = ScpcbD.World.TextureCache.LoadMasked(GamePaths.Resolve("GFX" + System.IO.Path.DirectorySeparatorChar + "BlinkIcon.png")), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = Control.MouseFilterEnum.Ignore };
        m.Root.AddChild(m.Name); m.Root.AddChild(m.Frame); m.Root.AddChild(m.Bar); m.Root.AddChild(m.Icon); m.Root.AddChild(m.Status);
        AddChild(m.Root);
        return m;
    }

    /// <summary>The held remote's screen for this frame (bottom right).</summary>
    public void RemoteScreen(string text, Color color)
    {
        _remoteSeen = 0.2f;
        _remoteText.Text = text;
        _remoteText.AddThemeColorOverride("font_color", color.Lightened(0.2f));
    }

    /// <summary>Ask for a line of text (e.g. a name). The game stops taking movement while it's open.</summary>
    public void Prompt(string title, string initial, System.Action<string> done)
    {
        _promptTitle.Text = title;
        _promptEdit.Text = initial;
        _promptDone = done;
        _prompt.Visible = true;
        Player.Playable = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _promptEdit.CallDeferred(Control.MethodName.GrabFocus);
        _promptEdit.CallDeferred(LineEdit.MethodName.SelectAll);
    }

    void ClosePrompt(bool ok)
    {
        if (!_prompt.Visible) return;
        _prompt.Visible = false;
        Player.Playable = true;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        var cb = _promptDone; _promptDone = null;
        if (ok) cb?.Invoke(_promptEdit.Text);
    }

    public void Caption(string text, float seconds) { _caption.Text = text; _captionTimer = seconds; }

    public override void _Process(double delta)
    {
        _tintA = Mathf.MoveToward(_tintA, _tintWant.A, (float)delta * 2.5f);
        _tint.Color = new Color(_tintWant.R, _tintWant.G, _tintWant.B, _tintA);
        _tintWant = new Color(_tintWant.R, _tintWant.G, _tintWant.B, 0);
        _fade.Color = new Color(0, 0, 0, Mathf.Clamp(Fade, 0, 1));
        _vigA = Mathf.MoveToward(_vigA, _vigWant, (float)delta * 0.8f);
        _vigMat.SetShaderParameter("amount", _vigA);
        _vigMat.SetShaderParameter("tint", _vigColor);
        _vigWant = 0;
        if (_captionTimer > 0) _captionTimer -= (float)delta;
        foreach (var m in _meters) { m.Seen -= (float)delta; m.Root.Visible = m.Seen > 0; }
        _remoteSeen -= (float)delta;
        _remote.Visible = _remoteSeen > 0;
        _caption.Modulate = new Color(1, 1, 1, Mathf.Clamp(_captionTimer, 0, 1));
        // walking away closes a dialog
        if (_dialog.Visible && Player.KillTimer < 0) CloseDialog();
    }

    public override void _Input(InputEvent e)
    {
        if (_prompt.Visible)
        {
            if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { ClosePrompt(false); GetViewport().SetInputAsHandled(); }
            return;
        }
        if (_doc.Visible && (e is InputEventMouseButton { Pressed: true } || e is InputEventKey { Pressed: true, Keycode: Key.Escape }))
        {
            _doc.Visible = false;
            if (_docPage != null) _docPage.Visible = false;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!_dialog.Visible || e is not InputEventKey { Pressed: true, Echo: false } k) return;
        int n = k.Keycode switch { >= Key.Key1 and <= Key.Key9 => (int)(k.Keycode - Key.Key0), >= Key.Kp1 and <= Key.Kp9 => (int)(k.Keycode - Key.Kp0), Key.Escape => -1, _ => 0 };
        if (n == 0) return;
        if (n > Mathf.Max(_options, 1)) return;
        var pick = _onPick;
        CloseDialog();
        GetViewport().SetInputAsHandled();
        pick?.Invoke(n == -1 ? -1 : n - 1);
    }
}
