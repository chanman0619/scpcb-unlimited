using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// CB's inventory screen (DrawGUI, InvOpen branch): two rows of five 70px slots with 35px
/// spacing, DrawFrame borders, worn/hover outlines, item names under hovered slots, drag and
/// drop between slots, drop outside to throw the item, and double-click to use. While the
/// inventory is closed it draws the selected keycard or document in the middle of the screen.
/// </summary>
public partial class InventoryUi : Control
{
    public Inventory Inv = null!;

    const int W = 70, H = 70, Spacing = 35, Outside = 66;
    Texture2D? _white, _black;
    Font? _font;
    int _fontSize = 16;

    int _mouseSlot = Outside;
    bool _mouseDown;
    ulong _lastClickMs;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        // Must cover the screen to receive clicks (SetAnchorsPreset alone left it 0x0).
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _white = TextureCache.LoadImageAny(GamePaths.Resolve("GFX\\menu\\menuwhite.jpg")) is { } w ? ImageTexture.CreateFromImage(w) : null;
        _black = TextureCache.LoadImageAny(GamePaths.Resolve("GFX\\menu\\menublack.jpg")) is { } b ? ImageTexture.CreateFromImage(b) : null;
        var fontPath = GamePaths.Resolve("GFX\\font\\cour\\Courier New.ttf");
        if (System.IO.File.Exists(fontPath)) { var ff = new FontFile(); ff.LoadDynamicFont(fontPath); _font = ff; }
        _fontSize = Mathf.Max(14, (int)(19 * GetViewport().GetVisibleRect().Size.Y / 1024f) + 4);
    }

    static Texture2D? InvImage(ItemNode item)
    {
        var t = item.Data.Template;
        string path = item.Data.UseInvImg2 && t.InvImg2Path != "" ? t.InvImg2Path : t.InvImgPath;
        return TextureCache.LoadMasked(GamePaths.Resolve(path), 255, 0, 255);
    }

    Vector2 SlotPos(int n)
    {
        var screen = GetViewportRect().Size;
        float x0 = screen.X / 2 - (W * Inventory.MaxItemAmount / 2 + Spacing * (Inventory.MaxItemAmount / 2 - 1)) / 2f;
        float y = screen.Y / 2 - H + (n >= 5 ? H * 2 : 0);
        return new Vector2(x0 + (n % 5) * (W + Spacing), y);
    }

    public Vector2 SlotCentre(int n) => SlotPos(n) + new Vector2(W, H) / 2;

    int SlotAt(Vector2 p)
    {
        for (int n = 0; n < Inventory.MaxItemAmount; n++)
            if (new Rect2(SlotPos(n), new Vector2(W, H)).HasPoint(p)) return n;
        return Outside;
    }

    public override void _Process(double delta)
    {
        MouseFilter = Inv.InvOpen ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        var screen = GetViewportRect().Size;
        if (Size != screen) { Position = Vector2.Zero; Size = screen; }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (!Inv.InvOpen) return;
        if (e is InputEventMouseMotion mm) _mouseSlot = SlotAt(mm.Position);
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
        _mouseSlot = SlotAt(mb.Position);
        AcceptEvent();

        if (mb.Pressed)
        {
            _mouseDown = true;
            ulong now = Time.GetTicksMsec();
            bool doubleClick = now - _lastClickMs < 800;
            _lastClickMs = now;
            if (_mouseSlot == Outside || Inv.SelectedItem != null) return;
            var item = Inv.Slots[_mouseSlot];
            if (item == null) return;
            Inv.SelectedItem = item;
            if (doubleClick)
            {
                Inv.PlayPickSound(item);
                _mouseDown = false;
                Inv.CloseForUse();
                Inv.OnUsed();
            }
            return;
        }

        // Release: drop outside, move to an empty slot, or try to combine.
        _mouseDown = false;
        var sel = Inv.SelectedItem;
        if (sel == null) return;
        if (_mouseSlot == Outside)
        {
            switch (sel.Data.TempName)
            {
                case "vest": case "finevest": case "hazmatsuit": case "hazmatsuit2": case "hazmatsuit3":
                    Messages.Show("Double click on this item to take it off.", 70 * 5);
                    break;
                default:
                    Inv.DropItem(sel);
                    Inv.SelectedItem = null;
                    Inv.ToggleInventory();
                    return;
            }
        }
        else if (Inv.Slots[_mouseSlot] == null)
        {
            for (int z = 0; z < Inv.Slots.Length; z++) if (Inv.Slots[z] == sel) Inv.Slots[z] = null;
            Inv.Slots[_mouseSlot] = sel;
        }
        else if (Inv.Slots[_mouseSlot] != sel)
        {
            // Clipboard/wallet storage and battery swaps come with those items.
            Messages.Show("You cannot combine these two items.", 70 * 5);
        }
        Inv.SelectedItem = null;
    }

    public override void _Draw()
    {
        var screen = GetViewportRect().Size;
        if (!Inv.InvOpen)
        {
            DrawSelected(screen);
            return;
        }

        var mouse = GetLocalMousePosition();
        for (int n = 0; n < Inventory.MaxItemAmount; n++)
        {
            var p = SlotPos(n);
            var item = Inv.Slots[n];
            bool on = _mouseSlot == n;
            if (on) DrawRect(new Rect2(p - Vector2.One, new Vector2(W + 2, H + 2)), new Color(1, 0, 0));
            DrawFrame(p, new Vector2(W, H));
            if (item != null && (Inv.SelectedItem != item || on) && InvImage(item) is { } img)
                DrawTexture(img, p + new Vector2(W / 2f - 32, H / 2f - 32));
            if (item != null && Inv.SelectedItem == null && on)
                DrawCentredText(item.Data.Name, new Vector2(p.X + W / 2f, p.Y + H + Spacing - 15));
        }

        // Dragged item follows the cursor.
        if (Inv.SelectedItem is { } sel && _mouseDown && (_mouseSlot == Outside || Inv.Slots[_mouseSlot] != sel) && InvImage(sel) is { } dimg)
            DrawTexture(dimg, mouse - dimg.GetSize() / 2);
    }

    void DrawSelected(Vector2 screen)
    {
        var sel = Inv.SelectedItem;
        switch (Inv.ViewForSelected())
        {
            case Inventory.SelectedView.CenterInvImage when InvImage(sel!) is { } img:
                DrawTexture(img, screen / 2 - img.GetSize() / 2);
                break;
            case Inventory.SelectedView.Document:
                {
                    var doc = TextureCache.LoadMasked(GamePaths.Resolve(sel!.Data.Template.ImgPath), 255, 0, 255);
                    if (doc == null) break;
                    // ResizeImage2(img, w*MenuScale, h*MenuScale); MenuScale = GraphicHeight/1024.
                    float s = sel.Data.TempName == "ticket" ? 1f : screen.Y / 1024f;
                    var size = doc.GetSize() * s;
                    DrawTextureRect(doc, new Rect2(screen / 2 - size / 2, size), false);
                    break;
                }
        }
    }

    /// <summary>DrawFrame: menuwhite tiled over the rect, menublack tiled 3px inside it.</summary>
    void DrawFrame(Vector2 p, Vector2 size)
    {
        if (_white != null) DrawTextureRect(_white, new Rect2(p, size), true);
        else DrawRect(new Rect2(p, size), Colors.White);
        var inner = new Rect2(p + new Vector2(3, 3), size - new Vector2(6, 6));
        if (_black != null) DrawTextureRect(_black, inner, true);
        else DrawRect(inner, Colors.Black);
    }

    void DrawCentredText(string text, Vector2 centre)
    {
        var font = _font ?? ThemeDB.FallbackFont;
        var sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, _fontSize);
        var pos = new Vector2(centre.X - sz.X / 2, centre.Y + sz.Y / 4);
        DrawString(font, pos + Vector2.One, text, HorizontalAlignment.Left, -1, _fontSize, Colors.Black);
        DrawString(font, pos, text, HorizontalAlignment.Left, -1, _fontSize, Colors.White);
    }
}
