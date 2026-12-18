using Godot;

namespace ScpcbD.Core;

/// <summary>
/// The rebindable keys (CB's options CONTROLS tab: KEY_UP .. KEY_SAVE, plus a quick load the user asked
/// for, 2026-12-09). Each is a Godot input action: <see cref="Apply"/> replaces the action's keyboard
/// key/mouse-button event with the bound input, keeping any joypad events project.godot gives it. Bound keys
/// are physical (by position), so a layout change doesn't move them. A bind can also be a mouse button
/// (middle, side buttons; 2026-12-17) - codes: positive = <see cref="Key"/>, negative = -<see cref="MouseButton"/>.
/// Left/right click and the wheel stay unbindable (they're interact/close and item scrolling).
/// Saved in settings.cfg [keys].
/// </summary>
public static class KeyBinds
{
    public sealed record Bind(string Action, string Label, Key Default);

    public static readonly Bind[] All =
    {
        new("move_forward", "Move forward", Key.W),
        new("move_left", "Strafe left", Key.A),
        new("move_back", "Move backward", Key.S),
        new("move_right", "Strafe right", Key.D),
        new("sprint", "Sprint", Key.Shift),
        new("crouch", "Crouch", Key.Ctrl),
        new("blink", "Manual blink", Key.Space),
        new("inventory", "Inventory", Key.Tab),
        new("cover_ears", "Cover ears (hold)", Key.H),
        new("quick_save", "Quick save", Key.F5),
        new("quick_load", "Quick load", Key.F9),
    };

    static readonly System.Collections.Generic.Dictionary<string, long> Current = new();

    /// <summary>The bind code of a mouse button (negative, so it can't collide with a key).</summary>
    public static long Mouse(MouseButton b) => -(long)b;

    /// <summary>Mouse buttons a bind may take: not left/right click or the wheel.</summary>
    public static bool Bindable(MouseButton b) => b is not (MouseButton.None or MouseButton.Left or MouseButton.Right
        or MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight);

    public static long Get(string action) => Current.TryGetValue(action, out var k) ? k : (long)(System.Array.Find(All, b => b.Action == action)?.Default ?? Key.None);

    public static string Name(long k) => k switch
    {
        0 => "-",
        -(long)MouseButton.Middle => "Mouse 3 (middle)",
        -(long)MouseButton.Xbutton1 => "Mouse 4",
        -(long)MouseButton.Xbutton2 => "Mouse 5",
        < 0 => $"Mouse {-k}",
        _ => OS.GetKeycodeString((Key)k),
    };

    public static void Set(string action, Key k) => Set(action, (long)k);

    public static void Set(string action, long k)
    {
        // a key does one thing: whatever else had it gives it up
        foreach (var b in All)
            if (b.Action != action && Get(b.Action) == k) Current[b.Action] = 0;
        Current[action] = k;
        Apply();
    }

    public static void ResetDefaults()
    {
        Current.Clear();
        Apply();
    }

    public static void Load(ConfigFile cfg)
    {
        Current.Clear();
        foreach (var b in All)
            if (cfg.HasSectionKey("keys", b.Action)) Current[b.Action] = (long)cfg.GetValue("keys", b.Action);
        Apply();
    }

    public static void Save(ConfigFile cfg)
    {
        foreach (var b in All) cfg.SetValue("keys", b.Action, Get(b.Action));
    }

    public static void Apply()
    {
        foreach (var b in All)
        {
            if (!InputMap.HasAction(b.Action)) InputMap.AddAction(b.Action, 0.2f);
            foreach (var ev in InputMap.ActionGetEvents(b.Action))
                if (ev is InputEventKey or InputEventMouseButton) InputMap.ActionEraseEvent(b.Action, ev);
            long k = Get(b.Action);
            if (k > 0) InputMap.ActionAddEvent(b.Action, new InputEventKey { PhysicalKeycode = (Key)k });
            else if (k < 0) InputMap.ActionAddEvent(b.Action, new InputEventMouseButton { ButtonIndex = (MouseButton)(-k) });
        }
    }

    /// <summary>
    /// For a menu waiting on a new bind: turns a key press or a bindable mouse-button press into the
    /// action's new bind. True when the event was used (Esc cancels; it's used but binds nothing).
    /// </summary>
    public static bool Capture(string action, InputEvent e)
    {
        // what the mouse/keyboard really sent while a bind waits (gaming mice differ): godot.log, "[keybind]"
        if (e is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, Echo: false } or InputEventJoypadButton { Pressed: true })
            GD.Print($"[keybind] {action} <- {e.GetType().Name} {e.AsText()}" + (e is InputEventMouseButton m ? $" button {(int)m.ButtonIndex}" : e is InputEventKey k0 ? $" key {k0.Keycode} phys {k0.PhysicalKeycode}" : ""));
        switch (e)
        {
            case InputEventKey { Pressed: true, Echo: false } k:
                if (k.PhysicalKeycode != Key.Escape) Set(action, k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode);
                return true;
            case InputEventMouseButton { Pressed: true } mb when Bindable(mb.ButtonIndex):
                Set(action, Mouse(mb.ButtonIndex));
                return true;
            default:
                return false;
        }
    }
}
