using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// A combination padlock held up close, like CB's keypad view (user 2026-12-17: "padlock doors should be treated the same as
/// keypad doors so make some sort of keypad view pop-up"): the game pauses, the mouse is free, and the lock fills the middle
/// of the screen. Click above or below a dial (or scroll over it) to turn it; pull the shackle to try the combination.
/// Right-click or Esc steps back. Any number of dials.
/// </summary>
public partial class AnnexDialLock : Control
{
    int[] _dials = System.Array.Empty<int>();
    string _code = "";
    System.Action? _ok;
    string _title = "";
    string _msg = "";
    float _msgT;
    float _shake;
    bool _open;
    static AnnexDialLock? _instance;
    /// <summary>--annex-test=091:lock: dial this code by simulated clicks, then pull, logging each step.</summary>
    public static string? SelfTest;
    int _testStep, _testWait;

    /// <summary>Opens the lock view: <paramref name="code"/> is the digits; <paramref name="ok"/> runs when they're dialled and the shackle pulled.</summary>
    public static void Show(Annex a, string code, string title, System.Action ok)
    {
        // co-op host, for a joined player: shown on their machine (it came up on the host's screen: user 2026-12-21)
        if (ScpcbD.Player.Players.Focus is { IsLocal: false } p && AnnexUi.Relay is { } relay)
        {
            relay(p, "DialLock", new object?[] { code, title, new System.Action<int>(k => { if (k == 1) ok(); }) });
            return;
        }
        if (_instance == null || !IsInstanceValid(_instance))
        {
            var layer = new CanvasLayer { Layer = 20, ProcessMode = ProcessModeEnum.Always, Name = "DialLock" };
            a.AddChild(layer);
            _instance = new AnnexDialLock { ProcessMode = ProcessModeEnum.Always, MouseFilter = MouseFilterEnum.Stop };
            layer.AddChild(_instance);
            _instance.SetAnchorsPreset(LayoutPreset.FullRect);
        }
        var d = _instance;
        d._code = code; d._ok = ok; d._title = title;
        d._dials = new int[code.Length];
        d._msg = ""; d._open = false; d._shake = 0;
        d.Visible = true;
        ScpcbD.Core.Menus.Pause(d, true);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        d.QueueRedraw();
    }

    public static bool IsOpenNow => _instance != null && IsInstanceValid(_instance) && _instance.Visible;

    void Close()
    {
        Visible = false;
        ScpcbD.Core.Menus.Pause(this, false);
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    Vector2 Centre => GetViewportRect().Size / 2;
    float S => Mathf.Min(GetViewportRect().Size.Y / 720f, GetViewportRect().Size.X / 1280f) * 1.15f;
    float DialW => 70 * S;
    float BodyW => Mathf.Max(260 * S, _dials.Length * DialW + 80 * S);
    Rect2 Body => new(Centre + new Vector2(-BodyW / 2, -40 * S), new Vector2(BodyW, 230 * S));
    Rect2 DialRect(int i)
    {
        float x0 = Centre.X - _dials.Length * DialW / 2 + i * DialW;
        return new Rect2(new Vector2(x0 + 6 * S, Centre.Y + 30 * S), new Vector2(DialW - 12 * S, 100 * S));
    }
    Rect2 ShackleHit => new(Centre + new Vector2(-BodyW * 0.36f, -200 * S), new Vector2(BodyW * 0.72f, 170 * S));

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (SelfTest != null && ++_testWait % 10 == 0) RunSelfTest();
        if (_msgT > 0) { _msgT -= (float)delta; if (_msgT <= 0) _msg = ""; QueueRedraw(); }
        if (_shake > 0) { _shake = Mathf.Max(0, _shake - (float)delta * 3); QueueRedraw(); }
        if (_open && _msgT <= 0) { var ok = _ok; Close(); ok?.Invoke(); }
    }

    // all input here, before the GUI: a HUD control drawn over this layer swallowed the clicks (user 2026-12-17: "the padlock
    // does not work at all")
    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { Close(); GetViewport().SetInputAsHandled(); return; }
        if (e is InputEventMouseButton or InputEventMouseMotion) GetViewport().SetInputAsHandled();
        if (_open || e is not InputEventMouseButton { Pressed: true } mb) return;
        if (mb.ButtonIndex == MouseButton.Right) { Close(); return; }
        for (int i = 0; i < _dials.Length; i++)
        {
            var r = DialRect(i);
            var wide = r.Grow(8 * S);
            if (!wide.HasPoint(mb.Position)) continue;
            int step = mb.ButtonIndex switch
            {
                MouseButton.WheelUp => -1,
                MouseButton.WheelDown => 1,
                MouseButton.Left => mb.Position.Y < r.GetCenter().Y ? -1 : 1,
                _ => 0
            };
            if (step == 0) return;
            _dials[i] = (_dials[i] + step + 10) % 10;
            Sfx.Play2D(this, "SFX\\Interact\\Button.ogg", 0.35f);
            QueueRedraw();
            return;
        }
        if (mb.ButtonIndex == MouseButton.Left && ShackleHit.HasPoint(mb.Position)) Pull();
    }

    void RunSelfTest()
    {
        string code = SelfTest!;
        int i = _testStep / 10, k = _testStep % 10;
        Vector2 at;
        if (i < code.Length)
        {
            if (_dials[i] == code[i] - '0') { _testStep = (i + 1) * 10; return; }
            var r = DialRect(i);
            at = r.GetCenter() + new Vector2(0, r.Size.Y * 0.3f);   // below centre: +1
        }
        else { at = ShackleHit.GetCenter(); SelfTest = null; }
        GD.Print($"[diallock] click at {at} dials {string.Concat(System.Linq.Enumerable.Select(_dials, d => d.ToString()))}");
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
        _testStep++;
    }

    void Pull()
    {
        string got = string.Concat(System.Linq.Enumerable.Select(_dials, d => d.ToString()));
        if (got == _code)
        {
            GD.Print("[diallock] opened");
            _open = true; _msg = "*click*"; _msgT = 0.6f;
            Sfx.Play2D(this, "SFX\\Interact\\PickItem2.ogg", 0.9f);
        }
        else
        {
            _shake = 1; _msg = "The shackle doesn't give."; _msgT = 1.4f;
            Sfx.Play2D(this, "SFX\\Interact\\Button2.ogg", 0.6f);
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Visible) return;
        var size = GetViewportRect().Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, 0.72f));
        float s = S;
        var off = new Vector2(Mathf.Sin(_shake * 40) * 8 * _shake * s, 0);
        var body = Body; body.Position += off;
        var font = ThemeDB.FallbackFont;

        // the shackle: a thick steel arc, lifted when open
        float lift = _open ? 40 * s : 0;
        var sc = Centre + off + new Vector2(0, -40 * s - lift);
        float rad = BodyW * 0.3f;
        DrawArc(sc, rad, Mathf.Pi, Mathf.Tau, 48, new Color(0.62f, 0.64f, 0.68f), 26 * s, true);
        DrawLine(sc + new Vector2(-rad, 0), sc + new Vector2(-rad, 60 * s + lift), new Color(0.62f, 0.64f, 0.68f), 26 * s);
        DrawLine(sc + new Vector2(rad, 0), sc + new Vector2(rad, _open ? 10 * s : 60 * s), new Color(0.62f, 0.64f, 0.68f), 26 * s);

        // the body: brass, a darker rim, the dial window
        DrawRect(body.Grow(6 * s), new Color(0.35f, 0.25f, 0.08f));
        DrawRect(body, new Color(0.78f, 0.6f, 0.22f));
        DrawRect(new Rect2(body.Position + new Vector2(0, 0), new Vector2(body.Size.X, 18 * s)), new Color(0.9f, 0.74f, 0.35f));
        var window = new Rect2(new Vector2(Centre.X - _dials.Length * DialW / 2, Centre.Y + 24 * s) + off, new Vector2(_dials.Length * DialW, 112 * s));
        DrawRect(window, new Color(0.12f, 0.1f, 0.08f));

        for (int i = 0; i < _dials.Length; i++)
        {
            var r = DialRect(i); r.Position += off;
            DrawRect(r, new Color(0.2f, 0.2f, 0.22f));
            DrawRect(new Rect2(r.Position + new Vector2(0, r.Size.Y * 0.32f), new Vector2(r.Size.X, r.Size.Y * 0.36f)), new Color(0.88f, 0.88f, 0.84f));
            int cur = _dials[i];
            DrawCenteredDigit(font, r.GetCenter(), cur, (int)(44 * s), new Color(0.08f, 0.08f, 0.08f));
            DrawCenteredDigit(font, r.GetCenter() - new Vector2(0, r.Size.Y * 0.36f), (cur + 9) % 10, (int)(26 * s), new Color(0.55f, 0.55f, 0.55f));
            DrawCenteredDigit(font, r.GetCenter() + new Vector2(0, r.Size.Y * 0.36f), (cur + 1) % 10, (int)(26 * s), new Color(0.55f, 0.55f, 0.55f));
            // ridges
            for (int k = 0; k < 6; k++) DrawLine(r.Position + new Vector2(r.Size.X - 6 * s, 8 * s + k * 15 * s), r.Position + new Vector2(r.Size.X - 1 * s, 8 * s + k * 15 * s), new Color(0.1f, 0.1f, 0.1f), 2 * s);
        }

        DrawString(font, new Vector2(0, Centre.Y - 260 * s), _title, HorizontalAlignment.Center, size.X, (int)(24 * s), new Color(0.9f, 0.9f, 0.9f));
        DrawString(font, new Vector2(0, Centre.Y + 230 * s), "Click above or below a dial (or scroll) to turn it.  Click the shackle to pull.  Right-click to step back.", HorizontalAlignment.Center, size.X, (int)(17 * s), new Color(0.75f, 0.75f, 0.75f));
        if (_msg != "") DrawString(font, new Vector2(0, Centre.Y + 196 * s), _msg, HorizontalAlignment.Center, size.X, (int)(22 * s), _open ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.55f, 0.45f));
    }

    void DrawCenteredDigit(Font font, Vector2 c, int digit, int px, Color col)
    {
        string t = digit.ToString();
        var sz = font.GetStringSize(t, HorizontalAlignment.Left, -1, px);
        DrawString(font, c + new Vector2(-sz.X / 2, sz.Y * 0.32f), t, HorizontalAlignment.Left, -1, px, col);
    }
}
