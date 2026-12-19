using System.Collections.Generic;
using Godot;

namespace ScpcbD.Core;

/// <summary>
/// Gamepad support (user 2026-12-19: "add gamepad support"). The pad is turned into the inputs the game already reads,
/// so every screen (menus, inventory, S-NAV, documents, keypads) works without its own pad code:
///  - left stick: the move actions (joypad axis events in the InputMap; KeyBinds.Apply keeps them);
///  - right stick: mouse look while the mouse is captured, the mouse cursor otherwise (both as real mouse events);
///  - A / RT: left mouse button (use, pick up, fire, click), B / LT: right mouse button (put away, back, S-NAV control);
///  - X: crouch, Y: inventory, LB: blink, RB: cover ears (hold), L3: sprint (toggle or hold: OPTIONS > GAMEPAD);
///    every button is rebindable (<see cref="Binds"/>, OPTIONS > GAMEPAD > BUTTONS) except the D-pad;
///  - D-pad: mouse wheel in game (items, S-NAV zoom); Start: Esc (pause / close).
/// Menus (user 2026-12-19: "auto detect if a controller is plugged in and allow it to control the menu movement"): the
/// menus register their buttons, tick boxes and sliders each frame (<see cref="Target"/>); the D-pad or the left stick
/// then jumps the cursor to the next one in that direction, and left/right on a slider moves it (<see cref="SliderNudge"/>).
/// A controller being plugged in or pulled out is announced. Added to the tree root once (GameRoot._Ready).
/// </summary>
public partial class Gamepad : Node
{
    public static Gamepad? Instance;
    /// <summary>Sprinting with L3 (KeyBinds.Held asks: the keyboard check there doesn't know the pad).</summary>
    public static bool Sprinting;
    /// <summary>The first connected pad's id, -1 for none.</summary>
    public static int Device => Input.GetConnectedJoypads() is { Count: > 0 } j ? j[0] : -1;
    public static bool Connected => Device >= 0;
    public static string DeviceName => Device is var d and >= 0 ? Input.GetJoyName(d) : "";

    const float LookSpeed = 1100f;    // px/s of mouse motion at full tilt (before the player's sensitivity)
    const float CursorSpeed = 900f;   // px/s of cursor travel at full tilt
    static float Dead => GameSettings.PadDeadzone;
    bool _ltDown, _rtDown, _l3Down;
    Vector2 _cursorRem;

    // ---------------------------------------------------------------- menu targets
    static readonly List<(Rect2 r, bool slider)> _targets = new();
    static ulong _targetsFrame;
    /// <summary>A menu control the pad can jump to (call while drawing it, every frame it's shown).</summary>
    public static void Target(Rect2 r, bool slider = false)
    {
        ulong f = Engine.GetProcessFrames();
        if (f != _targetsFrame) { _targets.Clear(); _targetsFrame = f; }
        _targets.Add((r, slider));
    }
    // a menu redraws only on input, so its list is kept until the game takes the mouse back (_Process clears it then)
    static bool MenuUp => _targets.Count > 0 && Input.MouseMode != Input.MouseModeEnum.Captured;
    /// <summary>-1 / +1 for one frame: the slider under the cursor steps (a slider widget reads and clears it).</summary>
    public static int SliderNudge;
    /// <summary>The slider widget's step for this frame (and clears the nudge), when the cursor is on its bar.</summary>
    public static float Nudge(Rect2 bar, Vector2 mouse, float value)
    {
        if (SliderNudge == 0 || !bar.Grow(6).HasPoint(mouse)) return value;
        value = Mathf.Clamp(value + SliderNudge * 0.05f, 0, 1);
        SliderNudge = 0;
        return value;
    }

    public static void Ensure(Node any)
    {
        if (Instance != null && IsInstanceValid(Instance)) return;
        Instance = new Gamepad { Name = "Gamepad", ProcessMode = ProcessModeEnum.Always };
        any.GetTree().Root.CallDeferred(Node.MethodName.AddChild, Instance);
    }

    public override void _Ready()
    {
        ApplyMap();
        Input.Singleton.JoyConnectionChanged += (dev, connected) =>
        {
            string name = connected ? Input.GetJoyName((int)dev) : "";
            GD.Print($"[gamepad] {(connected ? "connected" : "disconnected")}: {(int)dev} {name}");
            Messages.Show(connected ? $"Controller connected: {name}." + (GameSettings.PadEnabled ? "" : " (Turned off in OPTIONS > GAMEPAD.)") : "Controller disconnected.", 70 * 4);
            if (!connected) { Sprinting = false; _ltDown = _rtDown = false; }
        };
        if (Connected) GD.Print($"[gamepad] found at start: {Device} {DeviceName}");
    }

    // ---------------------------------------------------------------- binds
    /// <summary>A rebindable pad action (user 2026-12-19: "can you rebind controls for the controller as well?"). Code: a
    /// JoyButton, or <see cref="LT"/> / <see cref="RT"/> for the triggers, or -1 for none. Saved in settings.cfg [gamepad].</summary>
    public sealed record Bind(string Id, string Label, int Default);
    public const int LT = 100, RT = 101, None = -1;
    public static readonly Bind[] Binds =
    {
        new("use", "Use / click", (int)JoyButton.A),
        new("fire", "Fire / click", RT),
        new("back", "Put away", (int)JoyButton.B),
        new("back2", "Right click", LT),
        new("crouch", "Crouch", (int)JoyButton.X),
        new("inventory", "Inventory", (int)JoyButton.Y),
        new("blink", "Blink", (int)JoyButton.LeftShoulder),
        new("cover_ears", "Cover ears", (int)JoyButton.RightShoulder),
        new("sprint", "Sprint", (int)JoyButton.LeftStick),
        new("pause", "Pause / close", (int)JoyButton.Start),
        new("quick_save", "Quick save", (int)JoyButton.Back),
        new("quick_load", "Quick load", None),
        new("screenshot", "Screenshot", (int)JoyButton.Misc1),
    };
    static readonly Dictionary<string, int> Current = new();
    public static int Get(string id) => Current.TryGetValue(id, out var c) ? c : System.Array.Find(Binds, b => b.Id == id)?.Default ?? None;
    public static void Set(string id, int code)
    {
        foreach (var b in Binds) if (b.Id != id && Get(b.Id) == code) Current[b.Id] = None;   // a button does one thing
        Current[id] = code;
    }
    public static void ResetBinds() => Current.Clear();
    public static void LoadBinds(ConfigFile cfg)
    {
        Current.Clear();
        foreach (var b in Binds) if (cfg.HasSectionKey("gamepad", "bind_" + b.Id)) Current[b.Id] = (int)cfg.GetValue("gamepad", "bind_" + b.Id);
    }
    public static void SaveBinds(ConfigFile cfg) { foreach (var b in Binds) cfg.SetValue("gamepad", "bind_" + b.Id, Get(b.Id)); }
    public static string ButtonName(int code) => code switch
    {
        None => "-", LT => "LT", RT => "RT",
        (int)JoyButton.A => "A", (int)JoyButton.B => "B", (int)JoyButton.X => "X", (int)JoyButton.Y => "Y",
        (int)JoyButton.Back => "View / Back", (int)JoyButton.Start => "Menu / Start", (int)JoyButton.Guide => "Guide",
        (int)JoyButton.LeftStick => "L3 (left stick)", (int)JoyButton.RightStick => "R3 (right stick)",
        (int)JoyButton.LeftShoulder => "LB", (int)JoyButton.RightShoulder => "RB",
        (int)JoyButton.Misc1 => "Share", (int)JoyButton.Touchpad => "Touchpad",
        >= (int)JoyButton.Paddle1 and <= (int)JoyButton.Paddle4 => $"Paddle {code - (int)JoyButton.Paddle1 + 1}",
        _ => $"Button {code}",
    };
    /// <summary>The pad action waiting for a new button (OPTIONS > GAMEPAD > BUTTONS), or null.</summary>
    public static string? Capturing;

    static readonly (string action, InputEvent e)[] Map =
    {
        ("move_forward", new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = -1 }),
        ("move_back", new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = 1 }),
        ("move_left", new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = -1 }),
        ("move_right", new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 1 }),
    };

    /// <summary>The left stick's move events in or out of the InputMap (OPTIONS > GAMEPAD > Use controller), and the
    /// deadzone. (The buttons go through <see cref="Binds"/>.)</summary>
    public static void ApplyMap()
    {
        foreach (var (action, e) in Map)
        {
            if (!InputMap.HasAction(action)) InputMap.AddAction(action, 0.2f);
            bool has = InputMap.ActionHasEvent(action, e);
            if (GameSettings.PadEnabled && !has) InputMap.ActionAddEvent(action, e);
            else if (!GameSettings.PadEnabled && has) InputMap.ActionEraseEvent(action, e);
            InputMap.ActionSetDeadzone(action, GameSettings.PadDeadzone);
        }
    }

    public override void _Input(InputEvent e)
    {
        if (!GameSettings.PadEnabled) return;
        int code = None; bool pressed = false;
        switch (e)
        {
            case InputEventJoypadButton b:
                // the D-pad stays fixed: menu movement, or the wheel in game
                switch (b.ButtonIndex)
                {
                    case JoyButton.DpadUp: if (b.Pressed && Capturing == null) Dir(new Vector2(0, -1), MouseButton.WheelUp); return;
                    case JoyButton.DpadDown: if (b.Pressed && Capturing == null) Dir(new Vector2(0, 1), MouseButton.WheelDown); return;
                    case JoyButton.DpadLeft: if (b.Pressed && Capturing == null) Dir(new Vector2(-1, 0), MouseButton.WheelUp); return;
                    case JoyButton.DpadRight: if (b.Pressed && Capturing == null) Dir(new Vector2(1, 0), MouseButton.WheelDown); return;
                }
                code = (int)b.ButtonIndex; pressed = b.Pressed;
                break;
            case InputEventJoypadMotion m when m.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight:
                {
                    bool down = m.AxisValue > 0.5f, right = m.Axis == JoyAxis.TriggerRight;
                    ref bool was = ref right ? ref _rtDown : ref _ltDown;
                    if (down == was) return;
                    was = down; code = right ? RT : LT; pressed = down;
                    break;
                }
            default: return;
        }
        if (Capturing != null)
        {
            // the next press is the new button; Start cancels (unless Start is being bound to pause)
            if (pressed)
            {
                if (code == (int)JoyButton.Start && Capturing != "pause") GD.Print("[gamepad] bind cancelled");
                else { Set(Capturing, code); GD.Print($"[gamepad] {Capturing} <- {ButtonName(code)}"); }
                Capturing = null;
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        foreach (var bnd in Binds)
        {
            if (Get(bnd.Id) != code) continue;
            switch (bnd.Id)
            {
                case "use" or "fire": Mouse(MouseButton.Left, pressed); break;
                case "back" or "back2": Mouse(MouseButton.Right, pressed); break;
                case "pause": Key(Godot.Key.Escape, pressed); break;
                case "sprint":
                    _l3Down = pressed;
                    if (GameSettings.PadSprintToggle) { if (pressed) Sprinting = !Sprinting; }
                    else Sprinting = pressed;
                    break;
                default: Input.ParseInputEvent(new InputEventAction { Action = bnd.Id, Pressed = pressed }); break;   // crouch, inventory, blink...
            }
        }
    }

    /// <summary>A D-pad press (or a left-stick push in a menu): in a menu, to the next control that way (or a slider
    /// step); otherwise the wheel, as before.</summary>
    void Dir(Vector2 d, MouseButton wheel)
    {
        if (Input.MouseMode != Input.MouseModeEnum.Captured && MenuUp) { MenuMove(d); return; }
        Wheel(wheel);
    }

    void MenuMove(Vector2 d)
    {
        var at = Cursor;
        int over = _targets.FindIndex(t => t.r.Grow(6).HasPoint(at));
        // on a slider: left/right moves it
        if (over >= 0 && _targets[over].slider && d.Y == 0)
        {
            SliderNudge = (int)d.X;
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });   // the menu redraws
            return;
        }
        int best = -1; float bestScore = float.MaxValue;
        for (int i = 0; i < _targets.Count; i++)
        {
            if (i == over) continue;
            var c = _targets[i].r.GetCenter();
            var off = c - at;
            if (over < 0) { float s0 = off.Length(); if (s0 < bestScore) { bestScore = s0; best = i; } continue; }   // nothing selected: the nearest
            float along = off.Dot(d), side = Mathf.Abs(off.Dot(new Vector2(-d.Y, d.X)));
            if (along < 4) continue;
            float s = along + side * 2.5f;
            if (s < bestScore) { bestScore = s; best = i; }
        }
        if (best < 0) return;
        MoveCursor(_targets[best].r.GetCenter());
    }

    float _stickRepeat; Vector2 _stickDir;

    public override void _Process(double delta)
    {
        if (Input.MouseMode == Input.MouseModeEnum.Captured) _targets.Clear();
        if (!GameSettings.PadEnabled || !Connected) { if (!Connected) Sprinting = false; return; }
        int dev = Device;
        float dt = (float)delta;
        var move = new Vector2(Input.GetJoyAxis(dev, JoyAxis.LeftX), Input.GetJoyAxis(dev, JoyAxis.LeftY));
        // a toggled sprint lapses once the left stick is let go
        if (move.Length() < Dead && GameSettings.PadSprintToggle) Sprinting = false;
        if (!GameSettings.PadSprintToggle) Sprinting = _l3Down;

        // the left stick steps through a menu like the D-pad: once on a push, then repeating while held
        if (Input.MouseMode != Input.MouseModeEnum.Captured && MenuUp && move.Length() > 0.6f)
        {
            var d = Mathf.Abs(move.X) > Mathf.Abs(move.Y) ? new Vector2(Mathf.Sign(move.X), 0) : new Vector2(0, Mathf.Sign(move.Y));
            if (d != _stickDir) { _stickDir = d; _stickRepeat = 0.4f; MenuMove(d); }
            else if ((_stickRepeat -= dt) <= 0) { _stickRepeat = 0.13f; MenuMove(d); }
        }
        else _stickDir = Vector2.Zero;

        var look = new Vector2(Input.GetJoyAxis(dev, JoyAxis.RightX), Input.GetJoyAxis(dev, JoyAxis.RightY));
        float len = look.Length();
        if (len < Dead) { _cursorRem = Vector2.Zero; return; }
        // a curve: fine aim near the middle, quick turns at full tilt
        float k = (len - Dead) / (1 - Dead);
        var v = look / len * k * k;
        if (Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            if (GameSettings.PadInvertY) v.Y = -v.Y;
            var rel = v * LookSpeed * GameSettings.PadLookSens * dt;
            Input.ParseInputEvent(new InputEventMouseMotion { Relative = rel, ScreenRelative = rel, Device = -1, Position = GetViewport().GetMousePosition() });
        }
        else
        {
            _cursorRem += v * CursorSpeed * GameSettings.PadCursorSpeed * dt;
            var step = new Vector2(Mathf.Floor(_cursorRem.X), Mathf.Floor(_cursorRem.Y));
            if (step == Vector2.Zero) return;
            _cursorRem -= step;
            var vp = GetViewport();
            var size = vp.GetVisibleRect().Size;
            MoveCursor((Cursor + step).Clamp(Vector2.Zero, size - Vector2.One));
        }
    }

    /// <summary>The OS cursor moved there, and a motion event sent for it (a warp only reports itself while the window has
    /// focus; the menus track the cursor from motion events).</summary>
    void MoveCursor(Vector2 p)
    {
        var vp = GetViewport();
        var from = vp.GetMousePosition();
        vp.WarpMouse(p);
        _cursor = p;
        Input.ParseInputEvent(new InputEventMouseMotion { Position = p, GlobalPosition = p, Relative = p - from, ButtonMask = Input.GetMouseButtonMask() });
    }
    Vector2? _cursor;
    /// <summary>Where the pad last put the cursor (the OS position lags a warp by a frame, or ignores it unfocused).</summary>
    Vector2 Cursor
    {
        get
        {
            var os = GetViewport().GetMousePosition();
            if (_cursor is not { } c) return os;
            if (!GetWindow().HasFocus() || os.DistanceTo(c) < 3) return c;
            _cursor = null;   // the real mouse has moved since
            return os;
        }
    }

    /// <summary>A mouse button press or release at the cursor, as if from the mouse.</summary>
    void Mouse(MouseButton btn, bool pressed)
    {
        var p = Cursor;
        var mask = Input.GetMouseButtonMask();
        var bit = btn == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right;
        mask = pressed ? mask | bit : mask & ~bit;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = btn, Pressed = pressed, Position = p, GlobalPosition = p, ButtonMask = mask });
    }

    void Wheel(MouseButton btn)
    {
        var p = Cursor;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = btn, Pressed = true, Position = p, GlobalPosition = p, Factor = 1, Device = -1 });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = btn, Pressed = false, Position = p, GlobalPosition = p, Factor = 1, Device = -1 });
    }

    static void Key(Key k, bool pressed) =>
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = pressed, Device = -1 });
}
