using System.Linq;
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
            // OtherOpen's layout: rows of five, two slot-heights apart, centred on the screen; the bandolier two rows of
            // three (user 2026-12-17: "a 2x3 inventory space")
            int size = Cur.Length, cols = Inv.OtherOpen.Data.TempName == ScpcbD.World.Guns.Bandolier ? 3 : 5;
            if (cols != 5) x0 = screen.X / 2 - (W * cols + Spacing * (cols - 1)) / 2f;
            float y0 = screen.Y / 2 - (H * size / (float)cols + Spacing * (size / (float)cols - 1)) / 2;
            return new Vector2(x0 + (n % cols) * (W + Spacing), y0 + (n / cols) * H * 2);
        }
        float y = screen.Y / 2 - H + (n >= 5 ? H * 2 : 0);
        return new Vector2(x0 + (n % 5) * (W + Spacing), y);
    }

    public Vector2 SlotCentre(int n) => SlotPos(n) + new Vector2(W, H) / 2;

    // ---- an exchange (Inv.TradeSlots): the inventory as usual, the other side's boxes in a column to its right.
    // Their slot ids are TradeBase + i.
    const int TradeBase = 100;
    /// <summary>An exchange is open (its boxes show beside the inventory, or beside a wallet opened during it).</summary>
    bool Trading => Inv.TradeSlots != null;
    System.Collections.Generic.IEnumerable<int> Ids()
    {
        for (int n = 0; n < Cur.Length; n++) yield return n;
        if (Trading) for (int i = 0; i < Inv.TradeSlots!.Length; i++) yield return TradeBase + i;
    }
    ItemNode? At(int id) => id >= TradeBase ? Inv.TradeSlots![id - TradeBase] : Cur[id];
    Vector2 PosOf(int id)
    {
        if (id < TradeBase) return SlotPos(id);
        int i = id - TradeBase, k = Inv.TradeSlots!.Length;
        var screen = GetViewportRect().Size;
        float x = SlotPos(System.Math.Min(4, Cur.Length - 1)).X + W + Spacing * 3;
        float y0 = screen.Y / 2 - (k * H + (k - 1) * Spacing * 0.6f) / 2;
        return new Vector2(x, y0 + i * (H + Spacing * 0.6f));
    }

    /// <summary>The SORT button under the slots: the inventory's, or an open wallet's (user 2026-12-13), not during
    /// an exchange or on the clipboard.</summary>
    Rect2? SortRect()
    {
        if (Trading) return null;
        if (Inv.OtherOpen is { } box)
        {
            if (box.Data.TempName != "wallet" || Cur.Length == 0) return null;
            var first = SlotPos(0); var last = SlotPos(Cur.Length - 1); var end = SlotPos(System.Math.Min(4, Cur.Length - 1));
            return new Rect2((first.X + end.X + W) / 2 - 60, last.Y + H + Spacing + 12, 120, 34);
        }
        var a = SlotPos(5); var b = SlotPos(9);
        float cx = (a.X + b.X + W) / 2, y = a.Y + H + Spacing + 12;
        return new Rect2(cx - 60, y, 120, 34);
    }

    /// <summary>The EMPTY button under an open wallet's SORT button (user 2026-12-16): drops everything in it.</summary>
    Rect2? EmptyRect()
    {
        if (Trading || Inv.OtherOpen is not { Data.TempName: "wallet" } || SortRect() is not { } sr) return null;
        return new Rect2(sr.Position + new Vector2(0, sr.Size.Y + 8), sr.Size);
    }

    /// <summary>Centre of the EMPTY button (tests).</summary>
    public Vector2? EmptyCentre() => EmptyRect()?.GetCenter();

    /// <summary>Centre of the SORT button (tests).</summary>
    public Vector2? SortCentre() => SortRect()?.GetCenter();

    int SlotAt(Vector2 p)
    {
        foreach (int n in Ids())
            if (new Rect2(PosOf(n), new Vector2(W, H)).HasPoint(p)) return n;
        return Outside;
    }

    /// <summary>Release during an exchange: move the dragged item between the inventory and the other side's boxes.</summary>
    void TradeRelease(ItemNode sel)
    {
        Inv.SelectedItem = null;
        if (_mouseSlot == Outside || At(_mouseSlot) == sel) return;
        if (At(_mouseSlot) != null) { Messages.Show("That space is taken.", 70 * 3); return; }
        bool toThem = _mouseSlot >= TradeBase;
        // a wallet (or clipboard) opened during the exchange: its slots stand in for the inventory's
        // (user 2026-12-12: "open the wallet and exchange items from within it with ariel")
        var box = Inv.OtherOpen;
        if (toThem && (Inv.IsWorn(sel) || sel.Data.TempName == "scp030")) { Messages.Show("You can't hand that over.", 70 * 4); return; }
        if (!toThem && box != null && ScpcbD.Player.Inventory.FitsContainer(sel, box) != true)
        {
            Messages.Show(box.Data.TempName == "wallet" ? "That doesn't fit in the wallet." : box.Data.TempName == "medbag" ? ScpcbD.Player.Inventory.MedBagOnly : box.Data.TempName == ScpcbD.World.Guns.Bandolier ? "Only ammunition fits in the bandolier." : "That can't go on the clipboard.", 70 * 4);
            return;
        }
        for (int z = 0; z < Inv.Slots.Length; z++) if (Inv.Slots[z] == sel) Inv.Slots[z] = null;
        var os = Inv.OtherSlots;
        bool fromBox = false;
        for (int z = 0; z < os.Length; z++) if (os[z] == sel) { os[z] = null; fromBox = true; }
        var ts = Inv.TradeSlots!;
        for (int z = 0; z < ts.Length; z++) if (ts[z] == sel) ts[z] = null;
        if (toThem) { ts[_mouseSlot - TradeBase] = sel; if (fromBox) Inv.Forget(sel); }
        else if (box != null) { os[_mouseSlot] = sel; Inv.Remember(sel); box.Data.State = 1; box.Data.UseInvImg2 = false; }
        else Inv.Slots[_mouseSlot] = sel;
        if (box != null) Inv.SyncContainer();
        Inv.PlayPickSound(sel);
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

        if (mb.Pressed && Inv.SelectedItem == null && SortRect() is { } sr && sr.HasPoint(mb.Position))
        {
            if (Inv.OtherOpen != null) Inv.SortOther(); else Inv.SortSlots();
            Sfx.Play2D(this, "SFX\\Interact\\Button.ogg");
            return;
        }
        if (mb.Pressed && Inv.SelectedItem == null && EmptyRect() is { } er && er.HasPoint(mb.Position))
        {
            Sfx.Play2D(this, "SFX\\Interact\\Button.ogg");
            if (!Inv.EmptyOther()) Messages.Show("The wallet is already empty.", 70 * 3);
            return;
        }
        if (mb.Pressed)
        {
            _mouseDown = true;
            ulong now = Time.GetTicksMsec();
            bool doubleClick = now - _lastClickMs < 800;
            _lastClickMs = now;
            if (_mouseSlot == Outside || Inv.SelectedItem != null) return;
            var item = At(_mouseSlot);
            if (item == null) return;
            Inv.SelectedItem = item;
            // during an exchange a double-clicked wallet or clipboard opens beside the other side's boxes
            if (doubleClick && Trading && Inv.OtherOpen == null && _mouseSlot < TradeBase && ScpcbD.Player.Inventory.IsBox(item.Data))
            {
                Inv.PlayPickSound(item);
                _mouseDown = false;
                Inv.OpenContainer(item);
                return;
            }
            if (doubleClick && !Trading)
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
        if (Trading) { TradeRelease(sel); return; }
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
            if (HudProgress >= 0) DrawHudBar(screen, HudProgress);
            return;
        }

        var mouse = GetLocalMousePosition();
        if (Trading)
        {
            var t0 = PosOf(TradeBase);
            DrawCentredText(Inv.TradeTitle, new Vector2(t0.X + W / 2f, t0.Y - 18));
            var s0 = SlotPos(0); var s4 = SlotPos(System.Math.Min(4, Cur.Length - 1));
            float mid = (s0.X + s4.X + W) / 2f;
            if (Inv.OtherOpen is { } open)
                DrawCentredText(open.Data.Template.Name.ToUpperInvariant() + "  (TAB: back to inventory)", new Vector2(mid, s0.Y - 18));
            else if (Inv.Slots.Any(i => i != null && ScpcbD.Player.Inventory.IsBox(i.Data)))
                DrawCentredText("Double-click a wallet to trade from it", new Vector2(mid, s0.Y - 18));
        }
        foreach (int n in Ids())
        {
            var p = PosOf(n);
            var item = At(n);
            bool on = _mouseSlot == n;
            if (item != null && Inv.IsWorn(item)) DrawRect(new Rect2(p - new Vector2(3, 3), new Vector2(W + 6, H + 6)), Color.Color8(200, 200, 200));
            if (on) DrawRect(new Rect2(p - Vector2.One, new Vector2(W + 2, H + 2)), new Color(1, 0, 0));
            DrawFrame(p, new Vector2(W, H));
            if (item != null && (Inv.SelectedItem != item || on) && InvImage(item) is { } img)
                DrawTexture(img, p + new Vector2(W / 2f - 32, H / 2f - 32));
            if (item != null && Inv.SelectedItem == null && on)
                DrawCentredText(ScpcbD.Player.Inventory.NameFilter?.Invoke(ScpcbD.Player.Inventory.ShownName(item.Data)) ?? ScpcbD.Player.Inventory.ShownName(item.Data), new Vector2(p.X + W / 2f, p.Y + H + Spacing - 15));
        }

        if (SortRect() is { } srt)
        {
            bool hot = srt.HasPoint(mouse) && Inv.SelectedItem == null;
            if (hot) DrawRect(new Rect2(srt.Position - Vector2.One, srt.Size + new Vector2(2, 2)), new Color(1, 0, 0));
            DrawFrame(srt.Position, srt.Size);
            DrawCentredText("SORT", srt.GetCenter());
        }
        if (EmptyRect() is { } ert)
        {
            bool hot = ert.HasPoint(mouse) && Inv.SelectedItem == null;
            if (hot) DrawRect(new Rect2(ert.Position - Vector2.One, ert.Size + new Vector2(2, 2)), new Color(1, 0, 0));
            DrawFrame(ert.Position, ert.Size);
            DrawCentredText("EMPTY", ert.GetCenter());
        }

        // Dragged item follows the cursor.
        if (Inv.SelectedItem is { } sel && _mouseDown && (_mouseSlot == Outside || At(_mouseSlot) != sel) && InvImage(sel) is { } dimg)
            DrawTexture(dimg, mouse - dimg.GetSize() / 2);
        Overlay?.Invoke(this, screen);
    }

    /// <summary>Extra drawing over the open inventory screen (annex conditions, e.g. SCP-021's dragon).</summary>
    public static System.Action<InventoryUi, Vector2>? Overlay;

    public Facility? Facility;
    Texture2D? _meter;
    readonly Texture2D?[] _nav = new Texture2D?[5];

    /// <summary>A progress bar under the crosshair for work done with an item in hand (SCP-063 scrubbing, user
    /// 2026-12-14: "puts up a bar like the vest and hazmat suit"): 0..1, or -1 for none.</summary>
    public static float HudProgress = -1;

    void DrawHudBar(Vector2 screen, float k)
    {
        _meter ??= TextureCache.LoadMasked(GamePaths.Resolve("GFX\\blinkmeter.jpg"));
        const int width = 300, height = 20;
        float x = screen.X / 2 - width / 2f, y = screen.Y / 2 + 80;
        DrawRect(new Rect2(x, y, width + 4, height), Colors.White, false, 1);
        int tiles = (int)((width - 2) * Mathf.Clamp(k, 0, 1) / 10);
        if (_meter != null) for (int i = 1; i <= tiles; i++) DrawTexture(_meter, new Vector2(x + 3 + 10 * (i - 1), y + 3));
    }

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
                    PaperOverlay?.Invoke(this, new Rect2(screen / 2 - size / 2, size), sel.Data.Name, "");
                    break;
                }
        }
    }

    /// <summary>The S-NAV (DrawGUI "navigator"/"nav"): the device image bottom-right, the map of
    /// explored cells (all cells for the 310 and Ultimate) as 24px tiles with border pieces where
    /// a neighbour is empty, clipped to the 270x230 screen, the player arrow, and the battery.</summary>
    /// <summary>The S-NAV under interference: the map is gone, the screen crawls with garbage.</summary>
    void NavGarbage(float xx, float yy)
    {
        var font = ThemeDB.FallbackFont;
        var rng = new System.Random((int)(Time.GetTicksMsec() / 120));
        const string glyphs = "#%&@?7$0/\\|=+<>~";
        for (int row = 0; row < 11; row++)
        {
            var sb = new System.Text.StringBuilder();
            for (int c = 0; c < 22; c++) sb.Append(rng.Next(4) == 0 ? ' ' : glyphs[rng.Next(glyphs.Length)]);
            DrawString(font, new Vector2(xx + 88, yy + 88 + row * 19), sb.ToString(), HorizontalAlignment.Left, -1, 16, Color.Color8(30, 30, 30, 200));
        }
    }

    /// <summary>Something drawn over a paper document being read (SCP-085 annotating it): the canvas, the page's rect on
    /// screen, the document's name, its text ("" for CB's picture documents). Shared by AnnexUi's document view.
    /// Cleared per game by Annex.ResetHooks.</summary>
    public static System.Action<CanvasItem, Rect2, string, string>? PaperOverlay;

    /// <summary>Grid cells the S-NAV never draws (SCP-055's room: "the S-NAV never shows it").</summary>
    public static readonly System.Collections.Generic.HashSet<(int, int)> NavHidden = new();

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
        // CB: PlayerRoom (RoomAt only finds a room whose middle is within 4 units, so big rooms like the
        // start room left the screen blank)
        var room = Facility.PlayerRoom ?? Facility.RoomAt(Inv.Player.GlobalPosition);
        // no room under you (an annex chamber: its module stands off its cell's centre, user 2026-12-13): the map
        // centres on where you are instead of going blank
        if (sel.Data.Template.Name == "S-NAV Navigator Ultimate") sel.Data.State = 101;   // no battery: never flat
        if (sel.Data.State <= 0) return;
        if (Electronics.Now > 0.3f) { NavGarbage(xx, yy); return; }

        var layout = Facility.Layout;
        var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
        float rx = room?.X ?? pb.X, rz = room?.Z ?? -pb.Z;
        int px = (int)Mathf.Floor((rx + 8) / 8f + 0.5f), pz = (int)Mathf.Floor((rz + 8) / 8f + 0.5f);
        float cx = x - 12 + (((pb.X - 4f) + 8f) % 8f) * 3, cy = y + 12 - (((-pb.Z - 4f) + 8f) % 8f) * 3;
        var clip = new Rect2(xx + 80, yy + 70, 270, 230);
        int W = layout.Width, H = layout.Height;
        bool Cell(int gx, int gz) => gx >= 0 && gz >= 0 && gx <= W && gz <= H && layout.Grid[gx, gz] > 0 && !NavHidden.Contains((gx, gz));
        for (int x2 = Mathf.Max(0, px - 6); x2 <= Mathf.Min(W, px + 6); x2++)
            for (int z2 = Mathf.Max(0, pz - 6); z2 <= Mathf.Min(H, pz + 6); z2++)
            {
                if (!Cell(x2, z2) || !(full || Facility.MapFound[x2, z2])) continue;
                var at = new Vector2(cx + (px - 1 - x2) * 24 - 12, cy - (pz - 1 - z2) * 24 - 12);
                // CB draws the map into a buffer and copies the 270x230 screen out of it, so the cells on the
                // screen's edge show cut off; skipping every cell not wholly inside (as before, user report
                // 2026-12-12: "doesn't load the surrounding map very well") left only a small patch
                if (!Cell(x2 + 1, z2)) Clipped(_nav[3], at, clip);
                if (!Cell(x2 - 1, z2)) Clipped(_nav[1], at, clip);
                if (!Cell(x2, z2 - 1)) Clipped(_nav[0], at, clip);
                if (!Cell(x2, z2 + 1)) Clipped(_nav[2], at, clip);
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
        if (name == "S-NAV Navigator Ultimate") NavDots(x, y, clip, pb);
        if (sel.Data.State <= 100)
        {
            float bx = x - width / 2 + 196, by = y - height / 2 + 10;
            DrawRect(new Rect2(bx, by, 80, 20), ink, false, 1);
            if (_nav[4] != null) for (int i = 1; i <= Mathf.CeilToInt(sel.Data.State / 10f); i++) DrawTexture(_nav[4]!, new Vector2(bx + i * 8 - 6, by + 4));
        }
    }

    System.Collections.Generic.List<Node3D> _navNpcs = new();
    ulong _navNpcsAt;

    /// <summary>The S-NAV Ultimate's life signs (user 2026-12-12, in place of CB's range circles): a dot for
    /// everyone on the screen, red hostile SCPs, orange Class-D, dark blue MTF/guards, light blue scientists,
    /// green harmless SCPs. 3 px per unit, east to the left as the map is drawn.</summary>
    void NavDots(float x, float y, Rect2 clip, Vector3 pb)
    {
        if (Time.GetTicksMsec() - _navNpcsAt > 500 || _navNpcs.Count == 0)
        {
            _navNpcsAt = Time.GetTicksMsec();
            // two levels down from the game root, as NpcSaves (which leaves out 173 and 106: they save apart)
            _navNpcs = new();
            foreach (var c in Inv.Player.GetParent().GetChildren())
            {
                if (c is Node3D n3) _navNpcs.Add(n3);
                foreach (var g in c.GetChildren()) if (g is Node3D g3 && g3 is CharacterBody3D or ScpcbD.World.Npcs.Npc106 or ScpcbD.World.Npcs.NpcBasic) _navNpcs.Add(g3);
            }
        }
        var red = new Color(0.85f, 0.08f, 0.06f); var orange = new Color(1f, 0.55f, 0.1f);
        var dblue = new Color(0.1f, 0.2f, 0.65f); var lblue = new Color(0.4f, 0.75f, 1f); var green = new Color(0.15f, 0.8f, 0.25f);
        var labels = new System.Collections.Generic.List<(Vector2 at, string s)>();
        if (_navBold == null)
        {
            var bp = GamePaths.Resolve("GFX\\font\\courbd\\Courier New.ttf");
            if (System.IO.File.Exists(bp)) { var bf = new FontFile(); bf.LoadDynamicFont(bp); _navBold = bf; }
        }
        var font = _navBold ?? _font ?? ThemeDB.FallbackFont;
        // the annex's SCPs out and about (SCP-017's shadow, SCP-019's creatures, ...): red, labelled
        foreach (var t in ScpcbD.World.Npcs.NpcHuman.AnnexThreats)
        {
            if (!t.IsActive || !t.Hostile || !t.Node.IsVisibleInTree() || OmegaHidden(t.Node)) continue;
            var tb = t.Node.GlobalPosition / Units.BlitzToMeters;
            if (Mathf.Abs(tb.Y - pb.Y) > 3f) continue;
            var ta = new Vector2(x - (tb.X - pb.X) * 3, y + (-tb.Z + pb.Z) * 3);
            if (!clip.HasPoint(ta)) continue;
            DrawCircle(ta, 3.5f, Colors.Black);
            DrawCircle(ta, 2.6f, red);
            if (t.Label != "") labels.Add((ta, t.Label));
        }
        // only SCPs that get about the facility or can hurt the player, no rooms or items (user 2026-12-15):
        // no SCP-079 computer, no contained-SCP room rings
        foreach (var n in _navNpcs)
        {
            if (!IsInstanceValid(n) || !n.IsVisibleInTree() || OmegaHidden(n)) continue;
            Color? c = n switch
            {
                ScpcbD.World.Npcs.NpcHuman h when h.IsDead || h.PdState > 0 => null,
                ScpcbD.World.Npcs.NpcHuman { ScpTag: "069" or "073" } => green,   // Second Chance, Cain: friendly
                ScpcbD.World.Npcs.NpcHuman { ScpTag: not "" } => red,
                ScpcbD.World.Npcs.NpcHuman h => h.Role switch
                {
                    ScpcbD.World.Npcs.HumanRole.ClassD => orange,
                    ScpcbD.World.Npcs.HumanRole.Scientist => lblue,
                    ScpcbD.World.Npcs.HumanRole.Guard => dblue,
                    _ => null,
                },
                ScpcbD.World.Npcs.NpcMtf m => m.IsDead ? null : dblue,
                ScpcbD.World.Npcs.Npc173 s => s.IsDead ? null : red,
                ScpcbD.World.Npcs.NpcZombie z => z.IsDead ? null : red,
                ScpcbD.World.Npcs.Npc106 s => s.State > 0 ? null : red, // under the map
                ScpcbD.World.Npcs.Npc066 or ScpcbD.World.Npcs.Npc372 => green,
                ScpcbD.World.Npcs.Npc096 or ScpcbD.World.Npcs.Npc049 or ScpcbD.World.Npcs.Npc939 or ScpcbD.World.Npcs.Npc966
                    or ScpcbD.World.Npcs.Npc860 or ScpcbD.World.Npcs.Npc008 or ScpcbD.World.Npcs.Npc5131 or ScpcbD.World.Npcs.Npc1499
                    or ScpcbD.World.Npcs.NpcTentacle or ScpcbD.Annex.Scp003Tendril => red,
                _ => null,
            };
            if (c == null) continue;
            var nb = n.GlobalPosition / Units.BlitzToMeters;
            if (Mathf.Abs(nb.Y - pb.Y) > 3f) continue; // another floor
            var at = new Vector2(x - (nb.X - pb.X) * 3, y + (-nb.Z + pb.Z) * 3);
            if (!clip.HasPoint(at)) continue;
            DrawCircle(at, 3.5f, Colors.Black);
            DrawCircle(at, 2.6f, c.Value);
            if (NavLabel(n) is { } lab) labels.Add((at, lab));
        }
        // which SCP each red (and green) dot is (user 2026-12-14): its number beside it, once per cluster
        // (a pack of SCP-008-1 or SCP-019-2 gets one label), kept inside the screen
        var drawn = new System.Collections.Generic.List<(Vector2 at, string s)>();
        foreach (var (at, s) in labels)
        {
            if (drawn.Any(d => d.s == s && d.at.DistanceTo(at) < 26)) continue;
            var sz = font.GetStringSize(s, HorizontalAlignment.Left, -1, 15);
            var p = at + new Vector2(6, 5);
            if (p.X + sz.X > clip.End.X) p.X = at.X - 5 - sz.X;
            if (p.Y > clip.End.Y - 2) p.Y = at.Y - 3;
            if (p.Y - sz.Y * 0.7f < clip.Position.Y) p.Y = at.Y + 14;
            // a little dark-red tag with light text: thin strokes vanish on the green screen
            var tag = new Rect2(p.X - 2, p.Y - sz.Y * 0.72f, sz.X + 4, sz.Y * 0.86f);
            DrawRect(tag, new Color(0.45f, 0.03f, 0.03f, 0.92f));
            DrawString(font, p, s, HorizontalAlignment.Left, -1, 15, new Color(1f, 0.93f, 0.88f));
            DrawString(font, p + new Vector2(0.6f, 0), s, HorizontalAlignment.Left, -1, 15, new Color(1f, 0.93f, 0.88f));   // a touch bolder
            drawn.Add((at, s));
        }
    }

    Font? _navBold;
    /// <summary>Omega-7 runs dark (user 2026-12-17): its agents and SCP-076-2 don't show on the S-NAV Ultimate until the
    /// player is right beside them. SCP-105 still shows.</summary>
    bool OmegaHidden(Node3D n)
    {
        bool member = n == ScpcbD.Annex.AnnexOmega7.Adrian || n == ScpcbD.Annex.AnnexOmega7.Beatrix || n == ScpcbD.Annex.AnnexAble.Body
            || n is ScpcbD.World.Npcs.NpcHuman { ScpTag: "076" };
        return member && n.GlobalPosition.DistanceTo(Inv.Player.GlobalPosition) > OmegaNavRange;
    }
    const float OmegaNavRange = 6f;   // metres

    static string? NavLabel(Node3D n) => n switch
    {
        ScpcbD.World.Npcs.NpcHuman { ScpTag: not "" } h => h.ScpTag,
        ScpcbD.World.Npcs.Npc173 => "173", ScpcbD.World.Npcs.Npc106 => "106", ScpcbD.World.Npcs.Npc096 => "096", ScpcbD.World.Npcs.Npc049 => "049", ScpcbD.World.Npcs.NpcZombie => "049-2",
        ScpcbD.World.Npcs.Npc939 => "939", ScpcbD.World.Npcs.Npc966 => "966", ScpcbD.World.Npcs.Npc860 => "860-2", ScpcbD.World.Npcs.Npc008 => "008-1", ScpcbD.World.Npcs.Npc5131 => "513-1",
        ScpcbD.World.Npcs.Npc1499 => "1499-1", ScpcbD.World.Npcs.NpcTentacle => "035", ScpcbD.World.Npcs.Npc066 => "066", ScpcbD.World.Npcs.Npc372 => "372", ScpcbD.Annex.Scp003Tendril => "003",
        _ => null,
    };

    /// <summary>A texture drawn at <paramref name="at"/>, only the part inside <paramref name="clip"/>.</summary>
    void Clipped(Texture2D? tex, Vector2 at, Rect2 clip)
    {
        if (tex == null) return;
        var size = tex.GetSize();
        var dst = new Rect2(at, size).Intersection(clip);
        if (dst.Size.X <= 0 || dst.Size.Y <= 0) return;
        DrawTextureRectRegion(tex, dst, new Rect2(dst.Position - at, dst.Size));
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
