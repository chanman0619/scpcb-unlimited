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

    /// <summary>The slots on screen: the inventory, or the open clipboard/wallet (OtherOpen).</summary>
    ItemNode?[] Cur => Inv.OtherOpen != null ? Inv.OtherSlots : Inv.Slots;

    Vector2 SlotPos(int n)
    {
        var screen = GetViewportRect().Size;
        float x0 = screen.X / 2 - (W * Inventory.MaxItemAmount / 2 + Spacing * (Inventory.MaxItemAmount / 2 - 1)) / 2f;
        if (Inv.OtherOpen != null)
        {
            // OtherOpen's layout: rows of five, two slot-heights apart, centred on the screen
            int size = Cur.Length;
            float y0 = screen.Y / 2 - (H * size / 5f + Spacing * (size / 5f - 1)) / 2;
            return new Vector2(x0 + (n % 5) * (W + Spacing), y0 + (n / 5) * H * 2);
        }
        float y = screen.Y / 2 - H + (n >= 5 ? H * 2 : 0);
        return new Vector2(x0 + (n % 5) * (W + Spacing), y);
    }

    public Vector2 SlotCentre(int n) => SlotPos(n) + new Vector2(W, H) / 2;

    int SlotAt(Vector2 p)
    {
        for (int n = 0; n < Cur.Length; n++)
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
            var item = Cur[_mouseSlot];
            if (item == null) return;
            Inv.SelectedItem = item;
            if (doubleClick)
            {
                Inv.PlayPickSound(item);
                _mouseDown = false;
                bool inBox = Inv.OtherOpen != null;
                if (inBox) Inv.CloseContainer();
                Inv.CloseForUse();
                if (!inBox) Inv.OnUsed();
            }
            return;
        }

        // Release: drop outside, move to an empty slot, or try to combine.
        _mouseDown = false;
        var sel = Inv.SelectedItem;
        if (sel == null) return;
        if (Inv.OtherOpen != null)
        {
            var box = Inv.OtherSlots;
            if (_mouseSlot == Outside)
            {
                Inv.SelectedItem = null;
                Inv.DropFromContainer(sel);
                Inv.CloseContainer();
                Inv.CloseForUse();
                return;
            }
            if (box[_mouseSlot] == null)
            {
                for (int z = 0; z < box.Length; z++) if (box[z] == sel) box[z] = null;
                box[_mouseSlot] = sel;
                Inv.SyncContainer();
            }
            else if (box[_mouseSlot] != sel) Messages.Show("You cannot combine these two items.", 70 * 5);
            Inv.SelectedItem = null;
            return;
        }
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
            // Clipboard/wallet storage isn't ported yet; batteries are.
            Inv.Combine(sel, Inv.Slots[_mouseSlot]!);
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
        var cur = Cur;
        for (int n = 0; n < cur.Length; n++)
        {
            var p = SlotPos(n);
            var item = cur[n];
            bool on = _mouseSlot == n;
            if (item != null && Inv.IsWorn(item)) DrawRect(new Rect2(p - new Vector2(3, 3), new Vector2(W + 6, H + 6)), Color.Color8(200, 200, 200));
            if (on) DrawRect(new Rect2(p - Vector2.One, new Vector2(W + 2, H + 2)), new Color(1, 0, 0));
            DrawFrame(p, new Vector2(W, H));
            if (item != null && (Inv.SelectedItem != item || on) && InvImage(item) is { } img)
                DrawTexture(img, p + new Vector2(W / 2f - 32, H / 2f - 32));
            if (item != null && Inv.SelectedItem == null && on)
                DrawCentredText(ScpcbD.Player.Inventory.NameFilter?.Invoke(item.Data.Name) ?? item.Data.Name, new Vector2(p.X + W / 2f, p.Y + H + Spacing - 15));
        }

        // Dragged item follows the cursor.
        if (Inv.SelectedItem is { } sel && _mouseDown && (_mouseSlot == Outside || cur[_mouseSlot] != sel) && InvImage(sel) is { } dimg)
            DrawTexture(dimg, mouse - dimg.GetSize() / 2);
    }

    public Facility? Facility;
    Texture2D? _meter;
    readonly Texture2D?[] _nav = new Texture2D?[5];

    void DrawSelected(Vector2 screen)
    {
        var sel = Inv.SelectedItem;
        switch (Inv.ViewForSelected())
        {
            case Inventory.SelectedView.Progress:
                {
                    if (InvImage(sel!) is { } img) DrawTexture(img, screen / 2 - img.GetSize() / 2);
                    _meter ??= TextureCache.LoadMasked(GamePaths.Resolve("GFX\\blinkmeter.jpg"));
                    const int width = 300, height = 20;
                    float x = screen.X / 2 - width / 2f, y = screen.Y / 2 + 80;
                    DrawRect(new Rect2(x, y, width + 4, height), Colors.White, false, 1);
                    int tiles = (int)((width - 2) * (sel!.Data.State / 100f) / 10);
                    if (_meter != null) for (int i = 1; i <= tiles; i++) DrawTexture(_meter, new Vector2(x + 3 + 10 * (i - 1), y + 3));
                    break;
                }
            case Inventory.SelectedView.Navigator:
                DrawNavigator(screen, sel!);
                break;
            case Inventory.SelectedView.Radio:
                DrawRadio(screen, sel!);
                break;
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

    /// <summary>The S-NAV (DrawGUI "navigator"/"nav"): the device image bottom-right, the map of
    /// explored cells (all cells for the 310 and Ultimate) as 24px tiles with border pieces where
    /// a neighbour is empty, clipped to the 270x230 screen, the player arrow, and the battery.</summary>
    void DrawNavigator(Vector2 screen, ItemNode sel)
    {
        var img = TextureCache.LoadMasked(GamePaths.Resolve(sel.Data.Template.ImgPath), 255, 0, 255);
        if (img == null || Facility == null) return;
        for (int i = 0; i < 4; i++) _nav[i] ??= TextureCache.LoadMasked(GamePaths.Resolve($"GFX\\navigator\\roomborder{i}.png"), 255, 0, 255);
        _nav[4] ??= TextureCache.LoadMasked(GamePaths.Resolve("GFX\\navigator\\batterymeter.png"));
        float iw = img.GetWidth(), ih = img.GetHeight();
        float x = screen.X - iw * 0.5f + 20, y = screen.Y - ih * 0.4f - 85;
        const float width = 287, height = 256;
        float xx = x - iw / 2, yy = y - ih / 2 + 85;
        DrawTexture(img, new Vector2(xx, yy));
        string name = sel.Data.Name;
        bool full = name == "S-NAV 310 Navigator" || name == "S-NAV Navigator Ultimate";
        var ink = name == "S-NAV Navigator" ? Color.Color8(100, 0, 0) : Color.Color8(30, 30, 30);
        var room = Facility.RoomAt(Inv.Player.GlobalPosition);
        if (sel.Data.State <= 0 || room == null) return;

        var layout = Facility.Layout;
        int px = (int)Mathf.Floor((room.X + 8) / 8f + 0.5f), pz = (int)Mathf.Floor((room.Z + 8) / 8f + 0.5f);
        var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
        float cx = x - 12 + (((pb.X - 4f) + 8f) % 8f) * 3, cy = y + 12 - (((-pb.Z - 4f) + 8f) % 8f) * 3;
        var clip = new Rect2(xx + 80, yy + 70, 270, 230);
        int W = layout.Width, H = layout.Height;
        bool Cell(int gx, int gz) => gx >= 0 && gz >= 0 && gx <= W && gz <= H && layout.Grid[gx, gz] > 0;
        for (int x2 = Mathf.Max(0, px - 6); x2 <= Mathf.Min(W, px + 6); x2++)
            for (int z2 = Mathf.Max(0, pz - 6); z2 <= Mathf.Min(H, pz + 6); z2++)
            {
                if (!Cell(x2, z2) || !(full || Facility.MapFound[x2, z2])) continue;
                var at = new Vector2(cx + (px - 1 - x2) * 24 - 12, cy - (pz - 1 - z2) * 24 - 12);
                if (!clip.Encloses(new Rect2(at, new Vector2(24, 24)))) continue;
                if (!Cell(x2 + 1, z2) && _nav[3] != null) DrawTexture(_nav[3]!, at);
                if (!Cell(x2 - 1, z2) && _nav[1] != null) DrawTexture(_nav[1]!, at);
                if (!Cell(x2, z2 - 1) && _nav[0] != null) DrawTexture(_nav[0]!, at);
                if (!Cell(x2, z2 + 1) && _nav[2] != null) DrawTexture(_nav[2]!, at);
            }
        DrawRect(clip, ink, false, 1);
        if (Time.GetTicksMsec() % 1000 > 300)
        {
            if (!full) DrawString(_font ?? ThemeDB.FallbackFont, new Vector2(x - width / 2 + 10, y - height / 2 + 10 + 14), "MAP DATABASE OFFLINE", HorizontalAlignment.Left, -1, 14, ink);
            float yaw = Mathf.RadToDeg(Inv.Player.Rotation.Y) - 90;
            Vector2 P(float a, float r) => new(x + Mathf.Cos(Mathf.DegToRad(a)) * r, y - Mathf.Sin(Mathf.DegToRad(a)) * r);
            var a1 = P(yaw, 6); var a2 = P(yaw - 140, 5); var a3 = P(yaw + 140, 5);
            DrawLine(a1, a2, ink); DrawLine(a1, a3, ink); DrawLine(a2, a3, ink);
        }
        if (sel.Data.State <= 100)
        {
            float bx = x - width / 2 + 196, by = y - height / 2 + 10;
            DrawRect(new Rect2(bx, by, 80, 20), ink, false, 1);
            if (_nav[4] != null) for (int i = 1; i <= Mathf.CeilToInt(sel.Data.State / 10f); i++) DrawTexture(_nav[4]!, new Vector2(bx + i * 8 - 6, by + 4));
        }
    }

    public Radio? Radio;
    FontFile? _digi;

    /// <summary>The radio HUD: radioHUD.png bottom-right, battery bars, "CHN", the channel digit
    /// (DS-Digital 60) and the scrolling channel name (DS-Digital 22), all in (30,30,30).</summary>
    void DrawRadio(Vector2 screen, ItemNode sel)
    {
        var img = TextureCache.LoadMasked(GamePaths.Resolve(sel.Data.Template.ImgPath), 255, 0, 255);
        if (img == null) return;
        float x = screen.X - img.GetWidth(), y = screen.Y - img.GetHeight();
        DrawTexture(img, new Vector2(x, y));
        if (sel.Data.State <= 0 || Radio?.Shown != sel) return;
        if (_digi == null)
        {
            var path = GamePaths.Resolve(@"GFX\font\DS-DIGI\DS-Digital.ttf");
            if (System.IO.File.Exists(path)) { _digi = new FontFile(); _digi.LoadDynamicFont(path); }
        }
        Font f = (Font?)_digi ?? ThemeDB.FallbackFont;
        float scale = screen.Y / 1024f;
        int small = Mathf.Max(8, (int)(22 * scale)), big = Mathf.Max(12, (int)(60 * scale));
        var ink = Color.Color8(30, 30, 30);
        x += 66; y += 419;
        if (sel.Data.State <= 100)
            for (int i = 0; i <= 4; i++)
            {
                var r = new Rect2(x, y + 8 * i, 43 - i * 6, 4);
                if (Mathf.Ceil(sel.Data.State / 20f) > 4 - i) DrawRect(r, ink); else DrawRect(r, ink, false, 1);
            }
        DrawString(f, new Vector2(x + 60, y + small * 0.8f), "CHN", HorizontalAlignment.Left, -1, small, ink);
        // AAText(x+97, y+16, digit, centred both ways)
        var ds = f.GetStringSize(Radio.Digit, HorizontalAlignment.Left, -1, big);
        DrawString(f, new Vector2(x + 97 - ds.X / 2, y + 16 + f.GetAscent(big) / 2 - 2), Radio.Digit, HorizontalAlignment.Left, -1, big, ink);
        if (Radio.Text != "") DrawString(f, new Vector2(x + 32, y + 33 + small * 0.8f), Radio.Text, HorizontalAlignment.Left, -1, small, ink);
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
