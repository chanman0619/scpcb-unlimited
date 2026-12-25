using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// Use294 (Main.bb): the keypad panel (GFX\294panel.jpg). Number row, three letter rows with
/// dispense (row 2, col 9) and backspace (row 3, col 9), space bar; up to 15 characters shown at
/// (907, 185). Dispensing looks the text up in SCP-294.ini and drops a cup in the machine's tray,
/// or reports OUT OF RANGE. Right-click leaves. The game is paused while it's open.
/// </summary>
public partial class Scp294Ui : Control
{
    public static Scp294Ui? Instance;
    public PlayerController Player = null!;
    public Facility Facility = null!;
    /// <summary>Where cups appear (the room's Objects[1]), set by the event when the panel opens.</summary>
    public Vector3 Tray;
    public System.Action? OnDispensed;

    public bool Open { get; private set; }
    string _input = "";
    Texture2D? _panel;
    Font? _font;
    AudioStreamPlayer? _dispensing;

    public override void _Ready()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _panel = TextureCache.Load(GamePaths.Resolve("GFX\\294panel.jpg"), false);
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; }
    }

    /// <summary>The keypad, on the screen of whoever paid: for a joined player it goes to their machine, what they type comes
    /// back, and the cup is poured here (it used to come up on the host's screen, user 2026-12-24).</summary>
    public void ShowFor(System.Func<bool> ready)
    {
        var pc = Players.Focus; var tray = Tray; var done = OnDispensed;
        if (ScpcbD.Annex.AnnexUi.ForRemote("Scp294", new ScpcbD.Annex.AnnexUi.Keep(a =>
        {
            if (a.Length < 2 || a[0] != 'D' || pc == null) return;
            if (!ready()) { ScpcbD.Annex.AnnexUi.ForRemote("Scp294Said", "", ""); return; }      // somebody else had it meanwhile
            string drink = Scp294.Strip(a.Length > 16 ? a[1..16] : a[1..]);
            bool ok = Pour(pc, Facility, drink, tray, out string snd);
            if (ok) done?.Invoke();
            ScpcbD.Annex.AnnexUi.ForRemote("Scp294Said", ok ? drink : OutOfRange, snd);
        }))) return;
        Show294();
    }

    // co-op, on a joined player's machine: what they typed goes to the host; its word comes back
    System.Action<string>? _toHost;
    bool _asked;
    public void ShowRemote(System.Action<string> toHost) { _toHost = toHost; if (!Open) Show294(); }
    public void Said(string drink, string snd)
    {
        _asked = false; if (!Open) return;
        if (drink == "") { Close(); return; }
        _input = drink; _dispensing = Sfx.Play2D(this, snd); QueueRedraw();
    }
    /// <summary>Test: types a drink and presses dispense.</summary>
    public void TestType(string drink) { _input = drink; Dispense(); }
    const string OutOfRange = "OUT OF RANGE";

    public void Show294()
    {
        Open = true; _input = "";
        Input.MouseMode = Input.MouseModeEnum.Visible;
        ScpcbD.Core.Menus.Pause(this, true);
        QueueRedraw();
    }

    void Close()
    {
        Open = false; _input = ""; _asked = false; _dispensing = null;
        _toHost?.Invoke("C"); _toHost = null;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        ScpcbD.Core.Menus.Pause(this, false);
        QueueRedraw();
    }

    Vector2 PanelPos => GetViewportRect().Size / 2 - (_panel?.GetSize() ?? Vector2.Zero) / 2;

    public override void _Input(InputEvent e)
    {
        if (!Open) return;
        bool busy = _asked || _dispensing != null && IsInstanceValid(_dispensing) && _dispensing.Playing;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } && !busy) { Close(); GetViewport().SetInputAsHandled(); return; }
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb || busy) return;
        GetViewport().SetInputAsHandled();
        var p = mb.Position - PanelPos;
        int xt = (int)Mathf.Floor((p.X - 228) / 35.5f), yt = (int)Mathf.Floor((p.Y - 342) / 36.5f);
        if (yt >= 0 && yt < 5 && xt >= 0 && xt < 10) Sfx.Play2D(this, "SFX\\Interact\\Button.ogg");
        string add = "";
        bool dispense = false;
        const string row1 = "QWERTYUIOP", row2 = "ASDFGHJKL", row3 = "ZXCVBNM- ";
        switch (yt)
        {
            case 0: if (xt >= 0 && xt < 10) add = ((xt + 1) % 10).ToString(); break;
            case 1: if (xt >= 0 && xt < 10) add = row1[xt].ToString(); break;
            case 2: if (xt >= 0 && xt < 9) add = row2[xt].ToString(); else if (xt == 9) dispense = true; break;
            case 3: if (xt >= 0 && xt < 9) add = row3[xt].ToString(); else if (xt == 9 && _input.Length > 0) _input = _input[..^1]; break;
            case 4: add = " "; break;
        }
        _input = (_input + add);
        if (_input.Length > 15) _input = _input[..15];
        if (dispense && _input != "") Dispense();
        QueueRedraw();
    }

    /// <summary>Annex drinks (the typed drink, the tray in Blitz units): true = dispensed by the hook, false = refused
    /// ("OUT OF RANGE"), null = the normal lookup. SCP-075's secretion; SCP-077 makes it refuse anything with potato in it.</summary>
    public static System.Func<string, Vector3, bool?>? Special;

    void Dispense()
    {
        if (_toHost != null) { _asked = true; _toHost("D" + _input); _input = "DISPENSING..."; return; }
        string drink = Scp294.Strip(_input);
        bool ok = Pour(Player, Facility, drink, Tray, out string snd);
        _dispensing = Sfx.Play2D(this, snd);
        _input = ok ? drink : OutOfRange;
    }

    /// <summary>A cup of it in the tray, or false: there's no such drink. snd is what the machine sounds like doing it.</summary>
    static bool Pour(PlayerController who, Facility facility, string drink, Vector3 tray, out string snd)
    {
        snd = "SFX\\SCP\\294\\dispense1.ogg";
        bool? special = drink == "" ? null : Special?.Invoke(drink, tray);
        if (special == true) return true;
        var s = drink == "" || special == false ? null : Scp294.Find(drink);
        if (s == null) { snd = "SFX\\SCP\\294\\outofrange.ogg"; return false; }
        if (s.Get("dispensesound") is { Length: > 0 } own) snd = own;
        if (s.GetInt("explosion") == 1) { WorldState.ExplosionTimer = 135; who.DeathMsg = s.Get("deathmessage"); }
        var (r, g, b, a) = Liquid(s);
        var cup = facility.SpawnItem("Cup", "cup", tray.X, tray.Y, tray.Z, r, g, b, a);
        cup.Data.Name = "Cup of " + drink;
        return true;
    }

    /// <summary>What's in a "Cup of ...", as SpawnItem wants it (a joined player's machine makes the host's cups from their names).</summary>
    public static (int r, int g, int b, float a)? LiquidOf(string cupName) => cupName.StartsWith("Cup of ") && Scp294.Find(Scp294.Strip(cupName)) is { } s ? Liquid(s) : null;
    static (int r, int g, int b, float a) Liquid(ScpcbD.Formats.IniFile.Section s)
    {
        var rgb = s.Get("color", "255,255,255").Split(',');
        int Comp(int i) => rgb.Length > i && int.TryParse(rgb[i].Trim(), out var v) ? v : 255;
        float alpha = s.GetFloat("alpha", 1.0f);
        if (s.GetInt("glow") == 1) alpha = -alpha;
        return (Comp(0), Comp(1), Comp(2), alpha);
    }

    public override void _Process(double delta)
    {
        if (!Open) return;
        if (Player.KillTimer < 0) { Close(); return; }      // co-op: the world goes on behind it
        bool busy = _dispensing != null && IsInstanceValid(_dispensing) && _dispensing.Playing;
        if (busy && _input != "OUT OF RANGE") _input = "DISPENSING...";
        if (_dispensing != null && !busy)
        {
            bool outOfRange = _input == "OUT OF RANGE";
            _dispensing = null;
            if (!outOfRange) { OnDispensed?.Invoke(); Close(); return; }
            _input = "";
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Open || _panel == null) return;
        var at = PanelPos;
        DrawRect(new Rect2(Vector2.Zero, GetViewportRect().Size), Colors.Black); // darkA = 1 behind the panel
        DrawTexture(_panel, at);
        var f = _font ?? ThemeDB.FallbackFont;
        var size = f.GetStringSize(_input, HorizontalAlignment.Left, -1, 18);
        DrawString(f, at + new Vector2(907 - size.X / 2, 185 + 6), _input, HorizontalAlignment.Left, -1, 18, Colors.White);
    }
}
