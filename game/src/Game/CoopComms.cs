using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;

namespace ScpcbD.Game;

/// <summary>
/// The co-op chat in the game (user 2026-12-20: "a global chat in the bottom right that is coop only ... T"). T opens a
/// line at the bottom right, Enter sends it to everyone, Esc cancels; lines fade after a while. Typing counts as a
/// screen being up (Menus), so the body stands still and the keys go to the text. The history is CoopNet's, shared
/// with the lobby's chat. Who's talking (Voice) shows above it.
/// </summary>
public partial class CoopComms : CanvasLayer
{
    const double LineLife = 12, FadeTime = 2;
    Control _draw = null!;
    LineEdit _edit = null!;
    Font _font = null!;
    bool _typing;

    public static readonly Color[] SlotColors = { new(1f, 0.85f, 0.4f), new(0.5f, 0.85f, 1f), new(0.6f, 1f, 0.55f), new(1f, 0.6f, 0.85f) };

    public static bool Typing { get; private set; }

    static double Now => Time.GetTicksMsec() / 1000.0;

    public override void _Ready()
    {
        Layer = 60;
        ProcessMode = ProcessModeEnum.Always;
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; } else _font = ThemeDB.FallbackFont;
        _draw = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _draw.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _draw.Draw += DrawChat;
        AddChild(_draw);
        _edit = new LineEdit { MaxLength = 150, Visible = false, PlaceholderText = "Say something (Enter sends, Esc cancels)", ContextMenuEnabled = false };
        _edit.AddThemeFontOverride("font", _font);
        _edit.AddThemeFontSizeOverride("font_size", 16);
        _edit.AddThemeColorOverride("font_color", Colors.White);
        var box = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.75f), BorderColor = new Color(1, 1, 1, 0.8f), ContentMarginLeft = 6, ContentMarginRight = 6 };
        box.SetBorderWidthAll(1);
        _edit.AddThemeStyleboxOverride("normal", box);
        _edit.AddThemeStyleboxOverride("focus", box);
        AddChild(_edit);
        Voice.Ensure(GetTree());
        GD.Print($"[comms] chat ({KeyBinds.Name(KeyBinds.Get("chat"))}) ready; voice: {(GameSettings.VoiceAlwaysOn ? "always on" : "hold " + KeyBinds.Name(KeyBinds.Get("voice")))}");
    }

    public override void _ExitTree()
    {
        if (_typing) Close(false);
        Typing = false;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_typing || !e.IsActionPressed(Sn.Of("chat")) || e.IsEcho()) return;
        if (GetTree().Paused || Menus.LocalOpen) return;   // another screen is up
        Open();
        GetViewport().SetInputAsHandled();
    }

    public override void _Input(InputEvent e)
    {
        if (!_typing || e is not InputEventKey { Pressed: true } k) return;
        if (k.Keycode is Key.Enter or Key.KpEnter) { Close(true); GetViewport().SetInputAsHandled(); }
        else if (k.Keycode == Key.Escape) { Close(false); GetViewport().SetInputAsHandled(); }
    }

    void Open()
    {
        _typing = Typing = true;
        Menus.Pause(this, true);
        _edit.Text = "";
        _edit.Visible = true;
        _edit.CallDeferred(Control.MethodName.GrabFocus);
        _draw.QueueRedraw();
    }

    void Close(bool send)
    {
        if (send) CoopNet.I?.SendChat(_edit.Text);
        _edit.ReleaseFocus();
        _edit.Visible = false;
        _typing = Typing = false;
        Menus.Pause(this, false);
        _draw.QueueRedraw();
    }

    Rect2 Box()
    {
        var vs = _draw.Size;
        float w = Mathf.Min(460, vs.X * 0.4f);
        return new Rect2(vs.X - w - 20, vs.Y - 260, w, 200);
    }

    void DrawChat()
    {
        var r = Box();
        if (_typing) _draw.DrawRect(r, new Color(0, 0, 0, 0.45f));
        double now = Now;
        DrawLines(_draw, _font, r, 15, 19, l => _typing ? 1f : (float)Mathf.Clamp((LineLife + FadeTime - (now - l.At)) / FadeTime, 0, 1));
        // who's talking: above the box
        float ty = r.Position.Y - 6;
        foreach (var (s, label) in Talkers())
        {
            float tw = _font.GetStringSize(label, HorizontalAlignment.Left, -1, 15).X;
            var p = new Vector2(r.End.X - tw - 8, ty);
            _draw.DrawString(_font, p + new Vector2(1, 1), label, HorizontalAlignment.Left, -1, 15, Colors.Black);
            _draw.DrawString(_font, p, label, HorizontalAlignment.Left, -1, 15, SlotColors[Mathf.Clamp(s, 0, 3)]);
            ty -= 19;
        }
        if (_typing) { _edit.Position = new Vector2(r.Position.X, r.End.Y + 6); _edit.Size = new Vector2(r.Size.X, 30); }
    }

    /// <summary>Who's talking now (me first), as "(( name ))" labels.</summary>
    public static List<(int slot, string label)> Talkers()
    {
        var list = new List<(int, string)>();
        var v = Voice.I; var net = CoopNet.I;
        if (v == null || net == null) return list;
        if (v.Talking) list.Add((CoopNet.MySlot, $"(( {CoopNet.MyName} - talking ))"));
        foreach (var m in net.Members) if (m.Slot != CoopNet.MySlot && v.Heard(m.Slot)) list.Add((m.Slot, $"(( {m.Name} ))"));
        return list;
    }

    /// <summary>The chat history, newest at the bottom of <paramref name="r"/>, wrapped to it (shared with the lobby's chat).</summary>
    public static void DrawLines(CanvasItem c, Font font, Rect2 r, int size, float lh, System.Func<CoopNet.ChatLine, float> alpha)
    {
        float y = r.End.Y - 8;
        int shown = 0;
        for (int li = CoopNet.ChatLog.Count - 1; li >= 0 && shown < 12; li--)
        {
            var l = CoopNet.ChatLog[li];
            float a = alpha(l);
            if (a <= 0) continue;
            shown++;
            string head = l.Name + ":";
            var rows = Wrap(font, $"{head} {l.Text}", r.Size.X - 16, size);
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                if (y < r.Position.Y + lh) return;
                var p = new Vector2(r.Position.X + 8, y);
                c.DrawString(font, p + new Vector2(1, 1), rows[i], HorizontalAlignment.Left, -1, size, new Color(0, 0, 0, a));
                if (i == 0 && rows[0].StartsWith(head))
                {
                    // the name in the player's colour, the words in white
                    c.DrawString(font, p, head, HorizontalAlignment.Left, -1, size, SlotColors[Mathf.Clamp(l.Slot, 0, 3)] with { A = a });
                    float hw = font.GetStringSize(head + " ", HorizontalAlignment.Left, -1, size).X;
                    if (rows[0].Length > head.Length + 1) c.DrawString(font, p + new Vector2(hw, 0), rows[0][(head.Length + 1)..], HorizontalAlignment.Left, -1, size, new Color(1, 1, 1, a));
                }
                else c.DrawString(font, p, rows[i], HorizontalAlignment.Left, -1, size, new Color(1, 1, 1, a));
                y -= lh;
            }
        }
    }

    static List<string> Wrap(Font font, string s, float width, int size)
    {
        var rows = new List<string>();
        string cur = "";
        foreach (var w in s.Split(' '))
        {
            string next = cur == "" ? w : cur + " " + w;
            if (cur != "" && font.GetStringSize(next, HorizontalAlignment.Left, -1, size).X > width) { rows.Add(cur); cur = w; }
            else cur = next;
        }
        if (cur != "") rows.Add(cur);
        return rows;
    }

    public override void _Process(double delta)
    {
        TestTick();
        _draw.QueueRedraw();   // fading lines and talk markers
    }

    // --netchattest: the box opened with some text in it for a moment (and --netshot-chat=PNG taken then)
    double _t0 = -1;
    bool _typedTest, _shot;

    void TestTick()
    {
        if (!CmdArgs.All.Contains("--netchattest")) return;
        if (_t0 < 0) { if (ScpcbD.Player.Players.All.Count < 2) return; _t0 = Now; }
        double t = Now - _t0;
        if (t > 9 && t < 12 && !_typing && !_typedTest) { _typedTest = true; Open(); _edit.Text = "typing a test line..."; }
        if (_typing && _typedTest && t >= 11 && !_shot && CmdArgs.All.FirstOrDefault(x => x.StartsWith("--netshot-chat=")) is { } sp) { _shot = true; GetViewport().GetTexture().GetImage().SavePng(sp[15..]); }
        if (_typing && _typedTest && t >= 12) { Close(false); GD.Print($"[comms] chat box test: opened and closed, local screen flag {Menus.LocalOpen}"); }
    }
}
