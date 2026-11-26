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
    public Camera3D Camera = null!;

    Label _msg = null!, _msgShadow = null!;
    TextureRect _hand = null!, _hand2 = null!;

    public override void _Ready()
    {
        Font? font = null;
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); font = ff; }

        _msgShadow = MakeLabel(font, Colors.Black);
        _msg = MakeLabel(font, Colors.White);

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
        PlaceHand(_hand, gui ? Interaction.ClosestButton : null, screen);
        PlaceHand(_hand2, gui ? Inventory.ClosestItem : null, screen);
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
