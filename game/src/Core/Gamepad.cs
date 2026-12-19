using Godot;

namespace ScpcbD.Core;

/// <summary>
/// Gamepad support (user 2026-12-19: "add gamepad support"). The pad is turned into the inputs the game already reads,
/// so every screen (menus, inventory, S-NAV, documents, keypads) works without its own pad code:
///  - left stick: the move actions (joypad axis events in the InputMap; KeyBinds.Apply keeps them);
///  - right stick: mouse look while the mouse is captured, the mouse cursor otherwise (both as real mouse events);
///  - A / RT: left mouse button (use, pick up, fire, click), B / LT: right mouse button (put away, back, S-NAV control);
///  - X: crouch, Y: inventory, LB: blink, RB: cover ears (hold), L3: sprint (toggle, off when the stick is let go);
///  - D-pad up/down: mouse wheel (items, S-NAV zoom), D-pad left/right: wheel too; Start: Esc (pause / close).
/// Added to the tree root once (GameRoot._Ready) and kept across scene reloads.
/// </summary>
public partial class Gamepad : Node
{
    public static Gamepad? Instance;
    /// <summary>Sprint toggled on with L3 (KeyBinds.Held asks: the keyboard check there doesn't know the pad).</summary>
    public static bool Sprinting;

    const float Dead = 0.18f;
    const float LookSpeed = 1100f;    // px/s of mouse motion at full tilt (before the player's sensitivity)
    const float CursorSpeed = 900f;   // px/s of cursor travel at full tilt
    bool _ltDown, _rtDown;
    Vector2 _cursorRem;

    public static void Ensure(Node any)
    {
        if (Instance != null && IsInstanceValid(Instance)) return;
        Instance = new Gamepad { Name = "Gamepad", ProcessMode = ProcessModeEnum.Always };
        any.GetTree().Root.CallDeferred(Node.MethodName.AddChild, Instance);
    }

    public override void _Ready()
    {
        // joypad events for the actions the game polls or reads as events
        void Add(string action, InputEvent e) { if (!InputMap.HasAction(action)) InputMap.AddAction(action, 0.2f); InputMap.ActionAddEvent(action, e); }
        Add("move_forward", new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = -1 });
        Add("move_back", new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = 1 });
        Add("move_left", new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = -1 });
        Add("move_right", new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 1 });
        foreach (var a in new[] { "move_forward", "move_back", "move_left", "move_right" }) InputMap.ActionSetDeadzone(a, Dead);
        Add("crouch", new InputEventJoypadButton { ButtonIndex = JoyButton.X });
        Add("inventory", new InputEventJoypadButton { ButtonIndex = JoyButton.Y });
        Add("blink", new InputEventJoypadButton { ButtonIndex = JoyButton.LeftShoulder });
        Add("cover_ears", new InputEventJoypadButton { ButtonIndex = JoyButton.RightShoulder });
    }

    public override void _Input(InputEvent e)
    {
        switch (e)
        {
            case InputEventJoypadButton b:
                switch (b.ButtonIndex)
                {
                    case JoyButton.A: Mouse(MouseButton.Left, b.Pressed); break;
                    case JoyButton.B: Mouse(MouseButton.Right, b.Pressed); break;
                    case JoyButton.Start: Key(Godot.Key.Escape, b.Pressed); break;
                    case JoyButton.LeftStick: if (b.Pressed) Sprinting = !Sprinting; break;
                    case JoyButton.DpadUp: case JoyButton.DpadLeft: if (b.Pressed) Wheel(MouseButton.WheelUp); break;
                    case JoyButton.DpadDown: case JoyButton.DpadRight: if (b.Pressed) Wheel(MouseButton.WheelDown); break;
                }
                break;
            case InputEventJoypadMotion m when m.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight:
                {
                    bool down = m.AxisValue > 0.5f, right = m.Axis == JoyAxis.TriggerRight;
                    ref bool was = ref right ? ref _rtDown : ref _ltDown;
                    if (down != was) { was = down; Mouse(right ? MouseButton.Left : MouseButton.Right, down); }
                    break;
                }
        }
    }

    public override void _Process(double delta)
    {
        if (Input.GetConnectedJoypads().Count == 0) { Sprinting = false; return; }
        float dt = (float)delta;
        // sprint toggle lapses once the left stick is let go
        var move = new Vector2(Input.GetJoyAxis(0, JoyAxis.LeftX), Input.GetJoyAxis(0, JoyAxis.LeftY));
        if (move.Length() < Dead) Sprinting = false;

        var look = new Vector2(Input.GetJoyAxis(0, JoyAxis.RightX), Input.GetJoyAxis(0, JoyAxis.RightY));
        float len = look.Length();
        if (len < Dead) { _cursorRem = Vector2.Zero; return; }
        // a curve: fine aim near the middle, quick turns at full tilt
        float k = (len - Dead) / (1 - Dead);
        var v = look / len * k * k;
        if (Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            var rel = v * LookSpeed * dt;
            Input.ParseInputEvent(new InputEventMouseMotion { Relative = rel, ScreenRelative = rel, Device = -1, Position = GetViewport().GetMousePosition() });
        }
        else
        {
            _cursorRem += v * CursorSpeed * dt;
            var step = new Vector2(Mathf.Floor(_cursorRem.X), Mathf.Floor(_cursorRem.Y));
            if (step == Vector2.Zero) return;
            _cursorRem -= step;
            var vp = GetViewport();
            var size = vp.GetVisibleRect().Size;
            var p = (vp.GetMousePosition() + step).Clamp(Vector2.Zero, size - Vector2.One);
            vp.WarpMouse(p);   // sends the motion event itself
        }
    }

    /// <summary>A mouse button press or release at the cursor, as if from the mouse.</summary>
    void Mouse(MouseButton btn, bool pressed)
    {
        var p = GetViewport().GetMousePosition();
        var mask = Input.GetMouseButtonMask();
        var bit = btn == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right;
        mask = pressed ? mask | bit : mask & ~bit;
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = btn, Pressed = pressed, Position = p, GlobalPosition = p, ButtonMask = mask, Device = -1 });
    }

    void Wheel(MouseButton btn)
    {
        var p = GetViewport().GetMousePosition();
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = btn, Pressed = true, Position = p, GlobalPosition = p, Factor = 1, Device = -1 });
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = btn, Pressed = false, Position = p, GlobalPosition = p, Factor = 1, Device = -1 });
    }

    static void Key(Key k, bool pressed) =>
        Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = pressed, Device = -1 });
}
