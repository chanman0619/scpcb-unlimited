using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// CB's keypad (SelectedDoor in DrawGUI): the camera moves 0.22 units in front of the door's
/// keypad and looks at it, the game pauses, and the 3D keypad model itself is the interface.
/// Click regions are laid out like CB's: scaled by the keypad's projected height / 462 (the
/// keypadhud.jpg reference image), a 4x3 grid starting at (44, 249) in that image. Enter checks
/// the code; a wrong code shows a blinking ACCESS DENIED for 3 seconds. Right-click leaves.
/// </summary>
public partial class KeypadUi : Control
{
    public PlayerController Player = null!;
    /// <summary>CB's AccessCode (Maynard's office): entering it is an achievement, as is "7816".</summary>
    public static string AccessCode = "";
    /// <summary>Network co-op (a joined player): the right code goes to the host, which opens the door; true = sent.</summary>
    public static System.Func<ScpcbD.World.DoorNode, string, bool>? NetSubmit;
    public Inventory Inv = null!;

    DoorNode? _door;
    Node3D? _button;
    Transform3D _savedCam;
    string _input = "", _msg = "";
    float _msgTimer;
    float _halfButtonHeight;
    Font? _small, _big;
    int _smallSize, _bigSize;

    const float HudW = 317, HudH = 462;

    public bool IsOpen => _active;
    bool _active;
    string _code = "";
    System.Action? _onOk;

    /// <summary>The global keypad screen, for code locks that aren't doors (an annex cabinet): same model, same screen.</summary>
    public static KeypadUi? Instance;

    /// <summary>Opens the keypad for a code lock on something other than a door; <paramref name="ok"/> runs on the right code.</summary>
    public void OpenCode(string code, Node3D button, System.Action ok)
    {
        // co-op host, for a joined player: their machine shows it, held at the same panel
        if (ScpcbD.Player.Players.Focus is { IsLocal: false } p && ScpcbD.Annex.AnnexUi.Relay is { } relay)
        {
            var b = button.GlobalTransform;
            relay(p, "CodePad", new object?[] { code, b.Origin.X, b.Origin.Y, b.Origin.Z, b.Basis.Z.X, b.Basis.Z.Y, b.Basis.Z.Z,
                new System.Action<int>(k => { if (k == 1) ok(); }) });
            return;
        }
        _door = null; _code = code; _onOk = ok;
        Begin(button);
    }
    /// <summary>Test aid: outline the click cells.</summary>
    public static bool DebugCells;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        var path = GamePaths.Resolve("GFX\\font\\DS-DIGI\\DS-Digital.TTF");
        if (System.IO.File.Exists(path)) { var ff = new FontFile(); ff.LoadDynamicFont(path); _small = _big = ff; }
        float h = GetViewport().GetVisibleRect().Size.Y;
        _smallSize = Mathf.Max(10, (int)(22 * h / 1024f) + 6);
        _bigSize = Mathf.Max(20, (int)(60 * h / 1024f) + 10);
        // MeshHeight(ButtonOBJ) * 0.015: half the height of the plain button at scale 0.03.
        var btn = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\Button.x"));
        if (btn != null)
        {
            float meshH = MeshHeight(btn);
            _halfButtonHeight = meshH * 0.015f * Units.BlitzToMeters;
            btn.Free();
        }
        else _halfButtonHeight = 0.08f;
    }

    static float MeshHeight(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box.Size.Y : 1f;
    }

    public void Open(DoorNode door, Node3D button)
    {
        _door = door; _code = door.Data.Code; _onOk = null;
        Begin(button);
    }

    void Begin(Node3D button)
    {
        _active = true; _button = button;
        _input = ""; _msg = ""; _msgTimer = 0;
        Inv.SelectedItem = null;
        var cam = Player.Camera;
        _savedCam = cam.Transform;
        var b = button.GlobalTransform;
        var pos = b.Origin + b.Basis.Z.Normalized() * 0.22f * Units.BlitzToMeters;
        cam.GlobalTransform = _view = new Transform3D(Basis.Identity, pos).LookingAt(b.Origin, Vector3.Up);
        ProcessPriority = 1000;   // after the player's own camera work
        ScpcbD.Core.Menus.Pause(this, true);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        MouseFilter = MouseFilterEnum.Stop;
    }

    Transform3D _view;

    void Close()
    {
        _active = false; _door = null; _button = null; _onOk = null;
        Player.Camera.Transform = _savedCam;
        ScpcbD.Core.Menus.Pause(this, false);
        Input.MouseMode = Input.MouseModeEnum.Captured;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Top-left of the reference image on screen and its scale.</summary>
    (Vector2 origin, float scale) Layout()
    {
        var cam = Player.Camera;
        var c = _button!.GlobalPosition;
        float top = cam.UnprojectPosition(c + Vector3.Up * _halfButtonHeight).Y;
        float bottom = cam.UnprojectPosition(c - Vector3.Up * _halfButtonHeight).Y;
        float scale = (bottom - top) / HudH;
        var screen = GetViewportRect().Size;
        return (new Vector2(screen.X / 2 - HudW * scale / 2, screen.Y / 2 - HudH * scale / 2), scale);
    }

    public override void _Process(double delta)
    {
        var screen = GetViewportRect().Size;
        if (Size != screen) { Position = Vector2.Zero; Size = screen; }
        if (!_active) return;
        // co-op doesn't pause the world, so the player's camera went straight back to their eyes and the keypad was drawn
        // tiny, at the far button (user 2026-12-21: "keypads do not show for the joiner"): held at the panel each frame
        if (ScpcbD.Core.Menus.Shared) Player.Camera.GlobalTransform = _view;
        if (_msg != "")
        {
            _msgTimer -= (float)delta * 70f; // FPSfactor2: real time
            if (_msgTimer <= 0) { _msg = ""; Close(); QueueRedraw(); return; }
        }
        QueueRedraw();
    }

    /// <summary>Screen centre of keypad cell <paramref name="key"/> ((n+1)+i*4, 1..12).</summary>
    public Vector2 CellCentre(int key)
    {
        var (o, s) = Layout();
        int n = (key - 1) % 4, i = (key - 1) / 4;
        return new Vector2(o.X + 44 * s + (int)(58.5f * s * n) + 27 * s, o.Y + 249 * s + 67 * s * i + 32 * s);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (!_active || e is not InputEventMouseButton mb) return;
        AcceptEvent();
        if (mb.ButtonIndex == MouseButton.Right && mb.Pressed) { Close(); QueueRedraw(); return; }
        if (mb.ButtonIndex != MouseButton.Left || mb.Pressed || _msg != "") return; // MouseUp1

        var (o, s) = Layout();
        float x = o.X + 44 * s, y = o.Y + 249 * s;
        for (int n = 0; n <= 3; n++)
            for (int i = 0; i <= 2; i++)
            {
                var cell = new Rect2(x + (int)(58.5f * s * n), y + 67 * s * i, 54 * s, 65 * s);
                if (!cell.HasPoint(mb.Position)) continue;
                Sfx.Play2D(this, "SFX\\Interact\\Button.ogg");
                int key = (n + 1) + i * 4;
                switch (key)
                {
                    case 1: case 2: case 3: _input += key; break;
                    case 4: _input += "0"; break;
                    case 5: case 6: case 7: _input += key - 1; break;
                    case 8:
                        if (_input == _code)
                        {
                            if (_code == AccessCode) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Maynard);
                            else if (_code == "7816") ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Harp);
                            Sfx.Play2D(this, "SFX\\Interact\\ScannerUse1.ogg");
                            var d = _door; var ok = _onOk;
                            Close();
                            if (d != null && NetSubmit?.Invoke(d, _code) != true) { d.Locked = false; d.Use(Inv); }
                            ok?.Invoke();
                        }
                        else
                        {
                            Sfx.Play2D(this, "SFX\\Interact\\ScannerUse2.ogg");
                            _msg = "ACCESS DENIED";
                            _msgTimer = 210;
                            _input = "";
                        }
                        break;
                    case 9: case 10: case 11: _input += key - 2; break;
                    case 12: _input = ""; break;
                }
                if (_input.Length > 4) _input = _input[..4];
                QueueRedraw();
                return;
            }
    }

    public override void _Draw()
    {
        if (!_active || _button == null) return;
        var (o, s) = Layout();
        float cx = GetViewportRect().Size.X / 2;
        if (DebugCells)
        {
            DrawRect(new Rect2(o, new Vector2(HudW, HudH) * s), Colors.Yellow, false);
            for (int key = 1; key <= 12; key++) { var c = CellCentre(key); DrawRect(new Rect2(c - new Vector2(27, 32) * s, new Vector2(54, 65) * s), Colors.Cyan, false); }
        }
        if (_msg != "")
        {
            if (_msgTimer % 70 < 35) DrawCentred(_msg, new Vector2(cx, o.Y + 124 * s), _small, _smallSize);
        }
        else
        {
            DrawCentred("ACCESS CODE: ", new Vector2(cx, o.Y + 70 * s), _small, _smallSize);
            DrawCentred(_input, new Vector2(cx, o.Y + 124 * s), _big, _bigSize);
        }
    }

    void DrawCentred(string text, Vector2 centre, Font? font, int size)
    {
        font ??= ThemeDB.FallbackFont;
        var sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        var asc = font.GetAscent(size);
        DrawString(font, new Vector2(centre.X - sz.X / 2, centre.Y - sz.Y / 2 + asc), text, HorizontalAlignment.Left, -1, size, Colors.White);
    }
}
