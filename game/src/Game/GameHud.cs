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
    public Camera3D Camera = null!;

    Label _msg = null!, _msgShadow = null!;
    TextureRect _hand = null!;

    public override void _Ready()
    {
        Font? font = null;
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); font = ff; }

        _msgShadow = MakeLabel(font, Colors.Black);
        _msg = MakeLabel(font, Colors.White);

        _hand = new TextureRect { Texture = LoadMasked("GFX\\handsymbol.png"), Visible = false, Size = new Vector2(64, 64) };
        AddChild(_hand);
    }

    /// <summary>LoadImage: Blitz2D images use pure black (0,0,0) as the default mask colour.</summary>
    static Texture2D? LoadMasked(string cbPath, Color? mask = null)
    {
        var abs = GamePaths.Resolve(cbPath);
        if (!System.IO.File.Exists(abs)) return null;
        var img = Image.LoadFromFile(abs);
        img.Decompress();
        img.Convert(Image.Format.Rgba8);
        var m = mask ?? Colors.Black;
        int mr = (int)(m.R * 255), mg = (int)(m.G * 255), mb = (int)(m.B * 255);
        for (int y = 0; y < img.GetHeight(); y++)
            for (int x = 0; x < img.GetWidth(); x++)
            {
                var c = img.GetPixel(x, y);
                if (c.R8 == mr && c.G8 == mg && c.B8 == mb) img.SetPixel(x, y, new Color(0, 0, 0, 0));
            }
        return ImageTexture.CreateFromImage(img);
    }

    Label MakeLabel(Font? font, Color c)
    {
        var l = new Label { HorizontalAlignment = HorizontalAlignment.Center, Modulate = c };
        if (font != null) l.AddThemeFontOverride("font", font);
        l.AddThemeFontSizeOverride("font_size", Mathf.Max(14, (int)(19 * GetViewport().GetVisibleRect().Size.Y / 1024f) + 4));
        AddChild(l);
        return l;
    }

    public override void _PhysicsProcess(double delta) => Messages.Tick();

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
        var btn = Interaction.ClosestButton;
        _hand.Visible = btn != null;
        if (btn != null)
        {
            var local = Camera.GlobalTransform.AffineInverse() * btn.GlobalPosition;
            float yaw = Mathf.Clamp(Mathf.Atan2(local.X, -local.Z), -Mathf.Pi / 2, Mathf.Pi / 2);
            float pitch = Mathf.Clamp(Mathf.Atan2(local.Y, new Vector2(local.X, local.Z).Length()), -Mathf.Pi / 2, Mathf.Pi / 2);
            _hand.Position = new Vector2(screen.X / 2 + Mathf.Sin(yaw) * screen.X / 3 - 32, screen.Y / 2 - Mathf.Sin(pitch) * screen.Y / 3 - 32);
        }
    }
}
