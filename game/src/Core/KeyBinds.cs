using System;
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
        new("screenshot", "Screenshot", Key.F12),
        new("chat", "Online chat", Key.T),
        new("voice", "Online voice (hold)", Key.X),
    };

    static readonly System.Collections.Generic.Dictionary<string, long> Current = new();

    /// <summary>The bind code of a mouse button (negative, so it can't collide with a key).</summary>
    /// <summary>The binds the controls pages list: co-op's chat and voice only while co-op is offered (GameSettings.CoopOn).</summary>
    public static Bind[] Shown => GameSettings.CoopOn ? All : Array.FindAll(All, b => b.Action is not ("chat" or "voice"));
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

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
    static readonly System.Collections.Generic.Dictionary<string, int> _upTicks = new();

    /// <summary>The Windows virtual-key of a bind, or 0 when there's no sure mapping (then Godot's state is trusted).</summary>
    static int Vk(long k) => k switch
    {
        >= (long)Key.A and <= (long)Key.Z => (int)k,
        >= (long)Key.Key0 and <= (long)Key.Key9 => (int)k,
        (long)Key.Shift => 0x10, (long)Key.Ctrl => 0x11, (long)Key.Alt => 0x12, (long)Key.Space => 0x20,
        (long)Key.Tab => 0x09, (long)Key.Capslock => 0x14,
        -(long)MouseButton.Middle => 0x04, -(long)MouseButton.Xbutton1 => 0x05, -(long)MouseButton.Xbutton2 => 0x06,
        _ => 0,
    };

    /// <summary>
    /// Input.IsActionPressed for a held bind (sprint), checked against the keyboard itself: Windows can lose a
    /// key's release (Ctrl+Shift / Alt+Shift switch the keyboard layout and eat the Shift up; both Shifts held
    /// send one up), and Godot then thinks the key is still down - the player sprinted on after letting go
    /// (user report 2026-12-18). If the OS says the key is up for 2 ticks in a row the action is released.
    /// </summary>
    /// <summary>Tests: sprint held (a test can't press the real key the check below looks for).</summary>
    public static bool TestSprint;

    public static bool Held(string action)
    {
        if (action == "sprint" && (Gamepad.Sprinting || TestSprint)) return true;   // the pad's L3 toggle (or a test's)
        if (!Input.IsActionPressed(action)) { _upTicks[action] = 0; return false; }
        if (!OperatingSystem.IsWindows() || !CmdArgs.Plain) return true;   // test runs press actions themselves (Input.ActionPress)
        int vk = Vk(Get(action));
        if (vk == 0) return true;
        if ((GetAsyncKeyState(vk) & 0x8000) != 0) { _upTicks[action] = 0; return true; }
        int n = _upTicks.TryGetValue(action, out var c) ? c + 1 : 1;
        _upTicks[action] = n;
        if (n < 2) return true;
        Input.ActionRelease(action);
        GD.Print($"[keybind] {action}: the key's release was lost, released it");
        return false;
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
