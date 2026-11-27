using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// In-game HUD: CB's message line (Msg/MsgTimer at screen centre + 200 px, Courier New, fading
/// over its last 510 ticks) and the hand icon that points toward the targeted button.
/// </summary>
public partial class GameHud : CanvasLayer
{
    public Interaction Interaction = null!;
    public Inventory Inventory = null!;
    public PlayerController Player = null!;
    public Camera3D Camera = null!;

    Label _msg = null!, _msgShadow = null!;
    ColorRect _dark = null!;
    TextureRect _gasOverlay = null!, _nvOverlay = null!, _infectOverlay = null!;
    /// <summary>EntityTexture(NVOverlay, ...): null = NightVisionOverlay.jpg, else e.g. one of SCP-895's pictures.</summary>
    public static string? NvTexture;
    string? _nvTexShown;
    /// <summary>EntityAlpha InfectOverlay (0 hides it).</summary>
    public static float InfectAlpha;

    TextureRect MulOverlay(string cbPath)
    {
        var r = new TextureRect
        {
            Texture = TextureCache.Load(GamePaths.Resolve(cbPath), false),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Mul },
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        r.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(r);
        return r;
    }
    Label _death = null!;
    TextureRect _hand = null!, _hand2 = null!;

    public override void _Ready()
    {
        Font? font = null;
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); font = ff; }

        // Blink darkness first so everything else draws over it (CB's Dark sprite sits in front of the camera).
        _dark = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _dark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_dark);
        // Gas mask / hazmat and night vision overlays: full-screen multiply sprites (EntityBlend 2).
        _gasOverlay = MulOverlay("GFX\\GasmaskOverlay.jpg");
        _nvOverlay = MulOverlay("GFX\\NightVisionOverlay.jpg");
        // InfectOverlay: additive full-screen sprite (EntityBlend 3) whose alpha UpdateInfect sets.
        _infectOverlay = MulOverlay("GFX\\InfectOverlay.jpg");
        _infectOverlay.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        AddChild(new StatusBars { Name = "Bars", Hud = this });

        _msgShadow = MakeLabel(font, Colors.Black);
        _msg = MakeLabel(font, Colors.White);

        _death = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        if (font != null) _death.AddThemeFontOverride("font", font);
        _death.AddThemeFontSizeOverride("font_size", 18);
        AddChild(_death);

        _hand = new TextureRect { Texture = LoadMasked("GFX\\handsymbol.png"), Visible = false, Size = new Vector2(64, 64) };
        AddChild(_hand);
        _hand2 = new TextureRect { Texture = LoadMasked("GFX\\handsymbol2.png"), Visible = false, Size = new Vector2(64, 64) };
        AddChild(_hand2);
    }

    /// <summary>LoadImage: Blitz2D images use pure black (0,0,0) as the default mask colour.</summary>
    static Texture2D? LoadMasked(string cbPath) => TextureCache.LoadMasked(GamePaths.Resolve(cbPath));

    Label MakeLabel(Font? font, Color c)
    {
        var l = new Label { HorizontalAlignment = HorizontalAlignment.Center, Modulate = c };
        if (font != null) l.AddThemeFontOverride("font", font);
        l.AddThemeFontSizeOverride("font_size", Mathf.Max(14, (int)(19 * GetViewport().GetVisibleRect().Size.Y / 1024f) + 4));
        AddChild(l);
        return l;
    }

    public override void _PhysicsProcess(double delta) { if (!GetTree().Paused) Messages.Tick(); } // FPSfactor 0 while paused

    public override void _Process(double delta)
    {
        var screen = GetViewport().GetVisibleRect().Size;
        _dark.Color = new Color(0, 0, 0, Player.DarkA);
        _gasOverlay.Visible = Player.WearingGasMask > 0 || Player.WearingHazmat > 0 || Player.Wearing1499 > 0;
        _nvOverlay.Visible = Player.WearingNightVision > 0;
        if (NvTexture != _nvTexShown)
        {
            _nvTexShown = NvTexture;
            _nvOverlay.Texture = TextureCache.Load(GamePaths.Resolve(NvTexture ?? @"GFX\NightVisionOverlay.jpg"));
        }
        _infectOverlay.Visible = InfectAlpha > 0;
        _infectOverlay.Modulate = new Color(1, 1, 1, Mathf.Min(InfectAlpha, 1));
        _nvOverlay.Modulate = Player.WearingNightVision switch { 2 => Color.Color8(0, 100, 255), 3 => Color.Color8(255, 0, 0), _ => Color.Color8(0, 255, 0) };
        // Death menu (CB: MenuOpen once KillTimer < -360): YOU DIED + DeathMSG.
        _death.Visible = Player.KillTimer < -360 && WorldState.SelectedEnding == "";
        if (_death.Visible)
        {
            _death.Size = new Vector2(Mathf.Min(600, screen.X - 40), screen.Y);
            _death.Position = new Vector2((screen.X - _death.Size.X) / 2, 0);
            _death.Text = "YOU DIED\n\n" + Player.DeathMsg + "\n\n[R] restart this seed";
        }

        float a = Mathf.Min(Messages.Timer / 2f, 255f) / 255f;
        _msg.Visible = _msgShadow.Visible = Messages.Timer > 0;
        if (_msg.Visible)
        {
            _msg.Text = _msgShadow.Text = Messages.Text;
            _msg.Size = _msgShadow.Size = new Vector2(screen.X, 0);
            _msg.Position = new Vector2(0, screen.Y / 2 + 200 - _msg.Size.Y / 2);
            _msgShadow.Position = _msg.Position + Vector2.One;
            _msg.Modulate = new Color(1, 1, 1, a);
            _msgShadow.Modulate = new Color(0, 0, 0, a);
        }

        // Hand icon: offset toward the button by the sine of the yaw/pitch difference (clamped to 90).
        bool gui = !Inventory.InvOpen && !GetTree().Paused; // no hand icons in the inventory or keypad
        PlaceHand(_hand, gui ? (Interaction.ClosestButton ?? Interaction.Grabbed?.Handle ?? Interaction.ClosestLever?.Handle ?? Interaction.EventHand ?? Interaction.ScreenHand) : null, screen);
        PlaceHand(_hand2, gui ? Inventory.ClosestItem : null, screen);
    }

    /// <summary>CB's HUD bars (DrawGUI, HUDenabled): blink meter at (80, H-95) and stamina at
    /// (80, H-55), 204x20 white outlines filled with 10px meter tiles, icons in 30x30 boxes.</summary>
    partial class StatusBars : Control
    {
        public GameHud Hud = null!;
        Texture2D? _blinkMeter, _staminaMeter, _blinkIcon, _sprintIcon, _crouchIcon;

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            Texture2D? L(string p) => TextureCache.LoadMasked(GamePaths.Resolve(p));
            _blinkMeter = L("GFX\\blinkmeter.jpg"); _staminaMeter = L("GFX\\staminameter.jpg");
            _blinkIcon = L("GFX\\blinkicon.png"); _sprintIcon = L("GFX\\sprinticon.png"); _crouchIcon = L("GFX\\sneakicon.png");
        }

        public override void _Process(double delta) => QueueRedraw();

        public override void _Draw()
        {
            var p = Hud.Player;
            var screen = GetViewportRect().Size;
            const int width = 204, height = 20;
            float x = 80, y = screen.Y - 95;
            Bar(x, y, width, height, (int)((width - 2) * (p.BlinkTimer / p.BlinkFreq) / 10), _blinkMeter);
            IconBox(x, y, _blinkIcon, p.EyeIrritation > 0);
            y = screen.Y - 55;
            Bar(x, y, width, height, (int)((width - 2) * (p.Stamina / 100f) / 10), _staminaMeter);
            IconBox(x, y, p.Crouch ? _crouchIcon : _sprintIcon, false);
        }

        void Bar(float x, float y, int w, int h, int tiles, Texture2D? tile)
        {
            DrawRect(new Rect2(x, y, w, h), Colors.White, false, 1);
            if (tile == null) return;
            for (int i = 1; i <= tiles; i++) DrawTexture(tile, new Vector2(x + 3 + 10 * (i - 1), y + 3));
        }

        void IconBox(float x, float y, Texture2D? icon, bool irritated)
        {
            if (irritated) DrawRect(new Rect2(x - 53, y - 3, 36, 36), Color.Color8(200, 0, 0));
            DrawRect(new Rect2(x - 50, y, 30, 30), Colors.Black);
            DrawRect(new Rect2(x - 51, y - 1, 32, 32), Colors.White, false, 1);
            if (icon != null) DrawTexture(icon, new Vector2(x - 50, y));
        }
    }

    void PlaceHand(TextureRect hand, Node3D? target, Vector2 screen)
    {
        hand.Visible = target != null;
        if (target == null) return;
        var local = Camera.GlobalTransform.AffineInverse() * target.GlobalPosition;
        float yaw = Mathf.Clamp(Mathf.Atan2(local.X, -local.Z), -Mathf.Pi / 2, Mathf.Pi / 2);
        float pitch = Mathf.Clamp(Mathf.Atan2(local.Y, new Vector2(local.X, local.Z).Length()), -Mathf.Pi / 2, Mathf.Pi / 2);
        hand.Position = new Vector2(screen.X / 2 + Mathf.Sin(yaw) * screen.X / 3 - 32, screen.Y / 2 - Mathf.Sin(pitch) * screen.Y / 3 - 32);
    }
}
