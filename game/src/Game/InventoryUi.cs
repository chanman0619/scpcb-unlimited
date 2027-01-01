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
    // a double click is two quick taps on the same item: press and release in one slot, not held, not dragged
    // (user report 2026-12-18: pressing to drag an item out of the wallet/medical bag/bandolier used it, because
    // any press within 800 ms of the last one counted, on any slot)
    ulong _lastTapMs, _pressMs;
    int _lastTapSlot = -100, _pressSlot;
    Vector2 _lastTapPos, _pressPos;
    const ulong TapMaxMs = 350, DoubleGapMs = 400;
    const float TapMaxMove = 8f;

    NavWaypointDialog? _wpDialog;
    string? _navHeld;   // the S-NAV in hand last frame (its view resets when it's put away)
    Vector2 _navCentre; Rect2 _navClip;   // the last drawn S-NAV screen (for waypoints: its middle)

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _wpDialog = new NavWaypointDialog { Name = "NavWaypointDialog" };
        CallDeferred(Node.MethodName.AddSibling, _wpDialog);
        NavWaypoints.RequestControl = EnterControl;
        _cv = this;
        _navScreen = new NavScreenCanvas { Owner = this, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_navScreen);
        Inv.NavUi = this;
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
        if (t.TempName == ScpcbD.Annex.Scp133.Temp && item.Data.State is >= 1 and < 5) path += $"_{(int)item.Data.State}";   // as many dots as are left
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
            int size = Cur.Length, cols = Inv.OtherOpen.Data.TempName == ScpcbD.World.Guns.Bandolier && size <= 6 ? 3 : 5;   // (SCP-101 as one has 25: nine rows of three ran off the screen)
            if (cols != 5) x0 = screen.X / 2 - (W * cols + Spacing * (cols - 1)) / 2f;
            float y0 = screen.Y / 2 - (H * size / (float)cols + Spacing * (size / (float)cols - 1)) / 2;
            float pitch = H * 2;
            int rows = (size + cols - 1) / cols;
            if (rows > 4) { pitch = Mathf.Min(pitch, (screen.Y - 60) / rows); y0 = (screen.Y - pitch * (rows - 1) - H) / 2; }   // (SCP-101's five rows, on a low screen too)
            return new Vector2(x0 + (n % cols) * (W + Spacing), y0 + (n / cols) * pitch);
        }
        if (n >= Inventory.MaxItemAmount)
        {
            // a worn vest's four, in a column left of the rest (user 2026-12-23)
            int k = n - Inventory.MaxItemAmount; const float gap = Spacing * 0.6f;
            return new Vector2(x0 - W - Spacing * 2, screen.Y / 2 - (Inventory.VestSlots * H + (Inventory.VestSlots - 1) * gap) / 2 + k * (H + gap));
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
        for (int n = 0, k = Inv.OtherOpen != null ? Cur.Length : Inv.OpenSlots; n < k; n++) yield return n;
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
        if (!toThem && box == null && Inv.NotInVest(sel, _mouseSlot) is { } not) { Messages.Show(not, 70 * 5); return; }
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
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: inventory ui)");
        MouseFilter = Inv.InvOpen ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        NavInput((float)delta);
        PlaceNavScreen();
        var screen = GetViewportRect().Size;
        if (Size != screen) { Position = Vector2.Zero; Size = screen; }
        QueueRedraw();
    }

    /// <summary>Network co-op, a joined player: the inventory is the host's; what's done here is sent there.</summary>
    static bool Net => ScpcbD.Game.GameRoot.NetPuppet && ScpcbD.Player.Inventory.NetAct != null;
    /// <summary>The open container's place in the inventory (co-op acts name it by slot).</summary>
    int BoxSlot => Inv.OtherOpen == null ? -1 : System.Array.IndexOf(Inv.Slots, Inv.OtherOpen);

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
            if (Net) ScpcbD.Player.Inventory.NetAct!(Inv.OtherOpen != null ? new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.BoxSort, BoxSlot) : new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.Sort));
            Sfx.Play2D(this, "SFX\\Interact\\Button.ogg");
            return;
        }
        if (mb.Pressed && Inv.SelectedItem == null && EmptyRect() is { } er && er.HasPoint(mb.Position))
        {
            Sfx.Play2D(this, "SFX\\Interact\\Button.ogg");
            if (Net)
            {
                if (Inv.OtherSlots.All(i => i == null)) Messages.Show("The wallet is already empty.", 70 * 3);
                else { ScpcbD.Player.Inventory.NetAct!(new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.BoxEmpty, BoxSlot)); for (int z = 0; z < Inv.OtherSlots.Length; z++) Inv.OtherSlots[z] = null; Inv.SyncContainer(); }
            }
            else if (!Inv.EmptyOther()) Messages.Show("The wallet is already empty.", 70 * 3);
            return;
        }
        if (mb.Pressed)
        {
            _mouseDown = true;
            ulong now = Time.GetTicksMsec();
            bool doubleClick = _mouseSlot != Outside && _mouseSlot == _lastTapSlot && now - _lastTapMs < DoubleGapMs
                && mb.Position.DistanceTo(_lastTapPos) <= TapMaxMove * 2;
            _lastTapSlot = -100;   // used up: a third click starts over
            _pressMs = now; _pressSlot = _mouseSlot; _pressPos = mb.Position;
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
                // co-op: held straight from its pocket (a keycard from the wallet) on the host as well, or the door there
                // sees empty hands (user 2026-12-21)
                if (Net && inBox) ScpcbD.Player.Inventory.NetAct!(new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.BoxSelect, BoxSlot, System.Array.IndexOf(Inv.OtherSlots, item)));
                if (inBox) Inv.CloseContainer();
                Inv.CloseForUse();
                // co-op: a wallet or clipboard opens here, from the host's word on what's in it
                if (Net && !inBox && ScpcbD.Player.Inventory.IsBox(item.Data)) { Inv.OpenContainer(item); return; }
                if (Net && !inBox) { Inv.SelectedItem = null; ScpcbD.Player.Inventory.NetAct!(new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.Use, System.Array.IndexOf(Inv.Slots, item))); return; }
                // out of a container too (user 2026-12-22: Ariel's Tincture from the medical bag was only held, never drunk):
                // in co-op the host does this for BoxSelect
                if (!inBox || !Net) Inv.OnUsed();
            }
            return;
        }

        // Release: drop outside, move to an empty slot, or try to combine.
        if (_mouseDown)
        {
            ulong rel = Time.GetTicksMsec();
            bool tap = _mouseSlot == _pressSlot && rel - _pressMs <= TapMaxMs && mb.Position.DistanceTo(_pressPos) <= TapMaxMove;
            if (tap) { _lastTapSlot = _pressSlot; _lastTapMs = rel; _lastTapPos = mb.Position; }
        }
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
                if (Net)
                {
                    ScpcbD.Player.Inventory.NetAct!(new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.BoxDrop, BoxSlot, System.Array.IndexOf(box, sel)));
                    for (int z = 0; z < box.Length; z++) if (box[z] == sel) box[z] = null;
                    Inv.SyncContainer();
                }
                else Inv.DropFromContainer(sel);
                Inv.CloseContainer();
                Inv.CloseForUse();
                return;
            }
            if (box[_mouseSlot] == null)
            {
                if (Net) ScpcbD.Player.Inventory.NetAct!(new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.BoxMove, BoxSlot, System.Array.IndexOf(box, sel), Slot3: _mouseSlot));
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
                case "vest": case "finevest": case "armour143": case "hazmatsuit": case "hazmatsuit2": case "hazmatsuit3":
                    Messages.Show("Double click on this item to take it off.", 70 * 5);
                    break;
                default:
                    if (Net) ScpcbD.Player.Inventory.NetAct!(new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.Drop, System.Array.IndexOf(Inv.Slots, sel)));
                    else Inv.DropItem(sel);
                    Inv.SelectedItem = null;
                    Inv.ToggleInventory();
                    return;
            }
        }
        else if (Inv.Slots[_mouseSlot] == null && Inv.NotInVest(sel, _mouseSlot) is { } no) Messages.Show(no, 70 * 5);
        else if (Inv.Slots[_mouseSlot] == null)
        {
            if (Net) ScpcbD.Player.Inventory.NetAct!(new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.Move, System.Array.IndexOf(Inv.Slots, sel), _mouseSlot));
            for (int z = 0; z < Inv.Slots.Length; z++) if (Inv.Slots[z] == sel) Inv.Slots[z] = null;
            Inv.Slots[_mouseSlot] = sel;
        }
        else if (Inv.Slots[_mouseSlot] != sel && Net)
        {
            ScpcbD.Player.Inventory.NetAct!(new ScpcbD.Player.PlayerAct(ScpcbD.Player.PlayerActKind.Combine, System.Array.IndexOf(Inv.Slots, sel), _mouseSlot));
            // into a wallet, clipboard, bag or bandolier it'll go: out of its slot now, not back in it until the host's
            // word comes (user 2026-12-21: it showed in its old slot for a moment)
            if (Inv.WillStore(sel, Inv.Slots[_mouseSlot]!)) for (int z = 0; z < Inv.Slots.Length; z++) if (Inv.Slots[z] == sel) Inv.Slots[z] = null;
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
        if (Inv.OtherOpen == null && Inv.OpenSlots > Inventory.MaxItemAmount)
            DrawCentredText("VEST", SlotPos(Inventory.MaxItemAmount) + new Vector2(W / 2f, -18));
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
                    DocCodes.Draw(this, new Rect2(screen / 2 - size / 2, size), sel.Data.Name);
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

    /// <summary>An S-NAV in hand and switched on (and the game running): the arrow keys pan its map (user 2026-12-18).</summary>
    ItemNode? HeldNav() => !Inv.InvOpen && Inv.SelectedItem is { } s && s.Data.TempName is "nav" or "navigator"
        && (s.Data.State > 0 || s.Data.Template.Name == "S-NAV Navigator Ultimate") ? s : null;

    /// <summary>A key with nothing else bound to it (KeyBinds are physical keys).</summary>
    static bool KeyFree(Key k) => !KeyBinds.All.Any(b => KeyBinds.Get(b.Action) == (long)k);

    // ---- control mode (user 2026-12-19): the 310 and Ultimate take the mouse when right clicked. The cursor is our own,
    // moved by the captured mouse's motion and kept inside the S-NAV's screen; pushing past the edge pans the map.
    NavScreenCanvas? _navScreen;
    Vector2 _cur;   // the cursor, from the screen's top-left corner
    NavWaypoints.Stroke? _stroke;
    bool _drawing, _midDown;
    float _midMoved;
    ulong _navDownMs, _navTapMs, _ctrlSince;
    Vector2 _navDownCur, _navTapCur;
    NavWaypoints.Stroke? _tapStroke;
    CanvasItem _cv = null!;   // where the S-NAV's screen is being drawn (its clipped canvas)

    // ---- the co-op global map (user 2026-12-20): G with a 310/Ultimate in hand switches the local map and the global one
    // (everyone's global marks, and where the team is); my global marks go to the others when they change
    bool _gWas;
    double _navSyncT;
    string _navSent = "";

    void NavShareTick(float dt, ItemNode? nav)
    {
        bool coop = ScpcbD.Net.CoopNet.Active && ScpcbD.Net.CoopNet.I != null;
        if (!coop) { if (NavWaypoints.Global) NavWaypoints.SetGlobal(false); _navSent = ""; return; }
        bool canMap = nav != null && NavWaypoints.HasWaypoints(nav.Data.Template.Name) && !ScpcbD.Core.Menus.Paused(GetTree()) && _wpDialog?.IsOpen != true;
        bool g = canMap && KeyFree(Key.G) && Input.IsPhysicalKeyPressed(Key.G) && !ScpcbD.Game.CoopComms.Typing;
        if (g && !_gWas && !_drawing)
        {
            NavWaypoints.SetGlobal(!NavWaypoints.Global);
            Messages.Show(NavWaypoints.Global ? "S-NAV: global map - every player sees what you mark on it." : "S-NAV: your own map.", 70 * 3);
            GD.Print($"[snav] {(NavWaypoints.Global ? "global" : "local")} map");
        }
        _gWas = g;
        if (CmdArgs.All.Contains("--netsnavtest")) NavShareTest();
        _navSyncT -= dt;
        if (_navSyncT > 0 || !NavWaypoints.Global && _navSent != "") return;
        _navSyncT = 0.3;
        var mine = NavWaypoints.MineGlobal();
        if (mine == _navSent) return;
        if (_navSent == "" && mine == "\u001e") { _navSent = mine; return; }   // nothing yet: nothing to say
        _navSent = mine;
        ScpcbD.Net.CoopNet.I!.SendNav(mine);
    }

    // --netsnavtest: switch to the global map, mark a waypoint and a line there, then report what came from the others
    bool _snavMarked, _snavGiven, _snavShot; double _snavT;
    void NavShareTest()
    {
        _snavT += GetProcessDeltaTime();
        // the host holds an S-NAV Ultimate for the screenshot (--netshot-snav=PNG, after the others have marked theirs)
        if (ScpcbD.Net.CoopNet.IsHost && !_snavGiven && _snavT > 5 && Facility != null)
        {
            _snavGiven = true;
            var t = ScpcbD.Sim.Items.ItemTemplates.All.Find(x => x.Name == "S-NAV Navigator Ultimate");
            int free = Inv.FreeSlot();
            if (t != null && free >= 0)
            {
                var b0 = Inv.Player.GlobalPosition / Units.BlitzToMeters;
                var item = Facility.SpawnItem(t.Name, t.TempName, b0.X, b0.Y, -b0.Z);
                item.Data.Picked = true; item.Visible = false;
                Inv.Slots[free] = item; Inv.SelectedItem = item;
            }
        }
        if (_snavGiven && !_snavShot && _snavT > 17 && CmdArgs.All.FirstOrDefault(x => x.StartsWith("--netshot-snav=")) is { } sp)
        { _snavShot = true; GetViewport().GetTexture().GetImage().SavePng(sp[15..]); }
        if (!_snavMarked && _snavT > 8 + ScpcbD.Net.CoopNet.MySlot * 2 && ScpcbD.Player.Players.All.Count >= 2)
        {
            _snavMarked = true;
            NavWaypoints.SetGlobal(true);
            var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
            NavWaypoints.All.Add(new NavWaypoints.Waypoint { X = pb.X + 4, Z = -pb.Z + 4, Y = pb.Y, Colour = 2, Name = $"{ScpcbD.Net.CoopNet.MyName.ToUpperInvariant()} WAS HERE" });
            var k = new NavWaypoints.Stroke { Y = pb.Y, Colour = 1 + ScpcbD.Net.CoopNet.MySlot };
            for (int i = 0; i <= 20; i++) k.Pts.Add(new Vector2(pb.X - 10 + i, -pb.Z + Mathf.Sin(i * 0.5f) * 4f));
            NavWaypoints.Strokes.Add(k);
            GD.Print("[snav] test: marked the global map");
        }
        if (_snavMarked && _snavT > 16 && _snavT < 16 + GetProcessDeltaTime() * 1.5)
            GD.Print($"[snav] test: global map now has {NavWaypoints.All.Count} of mine and " + string.Join(", ", NavWaypoints.Others.Select(o => $"slot {o.Key}: {o.Value.wp.Count} waypoints ({string.Join("/", o.Value.wp.Select(w => w.Name))}), {o.Value.ink.Count} lines")));
    }

    void NavInput(float dt)
    {
        var nav = HeldNav();
        NavShareTick(dt, nav);
        string? held = nav?.Data.Name;
        if (held != _navHeld)
        {
            NavWaypoints.ResetView(); _navHeld = held;
            EndControlState();
            // NAVTEST=zoom,panX,panZ (test): that view, and two waypoints near the player
            if (nav != null && System.Environment.GetEnvironmentVariable("NAVTEST") is { } nt)
            {
                var f = nt.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                NavWaypoints.Zoom = f[0]; NavWaypoints.Pan = new Vector2(f[1], f[2]);
                var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
                NavWaypoints.All.Add(new NavWaypoints.Waypoint { X = pb.X + 8, Z = -pb.Z + 4, Y = pb.Y, Colour = 3, Name = "SAFE ROOM" });
                NavWaypoints.All.Add(new NavWaypoints.Waypoint { X = pb.X - 60, Z = -pb.Z - 30, Y = pb.Y, Colour = 0, Icon = 4, Name = "096" });
                if (f.Length > 3 && f[3] > 0)
                {
                    EnterControl(); _cur += new Vector2(40, 20);
                    var k = new NavWaypoints.Stroke { Y = pb.Y, Colour = 4 };
                    for (int i = 0; i <= 40; i++) k.Pts.Add(new Vector2(pb.X - 30 + i * 2f, -pb.Z + Mathf.Sin(i * 0.4f) * 6f));
                    NavWaypoints.Strokes.Add(k);
                }
            }
        }
        if (nav == null || ScpcbD.Core.Menus.Paused(GetTree()) || _wpDialog?.IsOpen == true) return;
        var d = Vector2.Zero;
        if (KeyFree(Key.Left) && Input.IsPhysicalKeyPressed(Key.Left)) d.X -= 1;
        if (KeyFree(Key.Right) && Input.IsPhysicalKeyPressed(Key.Right)) d.X += 1;
        if (KeyFree(Key.Up) && Input.IsPhysicalKeyPressed(Key.Up)) d.Y += 1;
        if (KeyFree(Key.Down) && Input.IsPhysicalKeyPressed(Key.Down)) d.Y -= 1;
        if (d != Vector2.Zero) NavWaypoints.Pan += d * dt * 40f / NavWaypoints.Zoom;   // Blitz units a second
        if (KeyFree(Key.Home) && Input.IsPhysicalKeyPressed(Key.Home)) NavWaypoints.Pan = Vector2.Zero;
        if (NavWaypoints.Control && _drawing) AddInk();   // the map moving under a held pen
    }

    /// <summary>The mouse wheel with an S-NAV out: zoom (true when it was used). In control mode the wheel zooms
    /// about the cursor instead (see _Input).</summary>
    public bool NavWheel(bool up)
    {
        if (HeldNav() == null) return false;
        NavWaypoints.Zoom = Mathf.Clamp(NavWaypoints.Zoom * (up ? 1.15f : 1f / 1.15f), NavWaypoints.MinZoom, NavWaypoints.MaxZoom);
        return true;
    }

    /// <summary>Right click with a 310/Ultimate out: the mouse goes onto its screen.</summary>
    bool EnterControl()
    {
        var nav = HeldNav();
        if (nav == null || _wpDialog == null || _wpDialog.IsOpen || !NavWaypoints.HasWaypoints(nav.Data.Template.Name)) return false;
        NavWaypoints.Control = true;
        EndControlState();
        _cur = _navClip.Size.X > 0 ? ClampCur(_navCentre - _navClip.Position) : new Vector2(135, 115);
        _ctrlSince = Time.GetTicksMsec();
        Sfx.Play2D(this, "SFX\\Interact\\Button.ogg", 0.5f);
        return true;
    }

    void ExitControl()
    {
        NavWaypoints.Control = false;
        EndControlState();
        Sfx.Play2D(this, "SFX\\Interact\\Button.ogg", 0.35f);
    }

    void EndControlState() { _drawing = false; _stroke = null; _midDown = false; _tapStroke = null; _navTapMs = 0; }

    Vector2 ClampCur(Vector2 c) => new(Mathf.Clamp(c.X, 2, Mathf.Max(2, _navClip.Size.X - 3)), Mathf.Clamp(c.Y, 2, Mathf.Max(2, _navClip.Size.Y - 3)));

    /// <summary>The Blitz point (x east, y north) under a screen point.</summary>
    Vector2 NavWorldAt(Vector2 sp)
    {
        var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
        float sc = 3f * NavWaypoints.Zoom, vx = pb.X + NavWaypoints.Pan.X, vz = -pb.Z + NavWaypoints.Pan.Y;
        return new Vector2(vx - (sp.X - _navCentre.X) / sc, vz + (sp.Y - _navCentre.Y) / sc);
    }

    Vector2 CursorScreen => _navClip.Position + _cur;

    public override void _Input(InputEvent e)
    {
        if (!NavWaypoints.Control || _wpDialog?.IsOpen == true || ScpcbD.Core.Menus.Paused(GetTree())) return;
        var nav = HeldNav();
        if (nav == null || !NavWaypoints.HasWaypoints(nav.Data.Template.Name)) { NavWaypoints.Control = false; EndControlState(); return; }
        switch (e)
        {
            case InputEventMouseMotion mm:
                NavMotion(mm.Relative);
                GetViewport().SetInputAsHandled();
                return;
            case InputEventMouseButton mb:
                NavButton(mb);
                GetViewport().SetInputAsHandled();
                return;
            case InputEventKey { Pressed: true, Echo: false } k when k.PhysicalKeycode is Key.Backspace or Key.Delete && KeyFree(k.PhysicalKeycode):
                {
                    var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
                    if (k.PhysicalKeycode == Key.Backspace)
                    {
                        var last = NavWaypoints.Strokes.LastOrDefault(s => Mathf.Abs(s.Y - pb.Y) < 3f);
                        if (last != null) NavWaypoints.Strokes.Remove(last);
                    }
                    else if (NavWaypoints.Strokes.RemoveAll(s => Mathf.Abs(s.Y - pb.Y) < 3f) > 0) Messages.Show("S-NAV drawing cleared.", 140);
                    _stroke = null; _drawing = false;
                    GetViewport().SetInputAsHandled();
                    return;
                }
        }
    }

    void NavMotion(Vector2 rel)
    {
        float sc = 3f * NavWaypoints.Zoom;
        if (_midDown)   // grab the map and drag it
        {
            NavWaypoints.Pan += new Vector2(rel.X, -rel.Y) / sc;
            _midMoved += rel.Length();
            return;
        }
        var want = _cur + rel;
        var c = ClampCur(want);
        var over = want - c;   // pushed past the edge: the map scrolls that way
        if (over != Vector2.Zero) NavWaypoints.Pan += new Vector2(-over.X, over.Y) / sc;
        _cur = c;
        if (_drawing) AddInk();
    }

    void NavButton(InputEventMouseButton mb)
    {
        ulong now = Time.GetTicksMsec();
        switch (mb.ButtonIndex)
        {
            case MouseButton.Right when mb.Pressed:
                ExitControl();   // the S-NAV stays out
                return;
            case MouseButton.WheelUp or MouseButton.WheelDown when mb.Pressed:
                NavZoomAt(mb.ButtonIndex == MouseButton.WheelUp, CursorScreen);
                return;
            case MouseButton.Middle:
                if (mb.Pressed) { _midDown = true; _midMoved = 0; }
                else
                {
                    _midDown = false;
                    if (_midMoved < 4) { NavWaypoints.Pen = (NavWaypoints.Pen + 1) % NavWaypoints.Palette.Length; Sfx.Play2D(this, "SFX\\Interact\\Button.ogg", 0.3f); }
                }
                return;
            case MouseButton.Left when mb.Pressed:
                if (_navTapMs != 0 && now - _navTapMs < DoubleGapMs && _cur.DistanceTo(_navTapCur) < 10)
                {
                    // a double click: the dot the first click left goes, a waypoint goes down instead
                    if (_tapStroke != null) NavWaypoints.Strokes.Remove(_tapStroke);
                    EndControlState();
                    PlaceWaypointAt(CursorScreen);
                    return;
                }
                if (NavWaypoints.InkCount >= NavWaypoints.MaxInk) { Messages.Show("The S-NAV's drawing memory is full. (DELETE clears it)", 210); return; }
                var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
                _stroke = new NavWaypoints.Stroke { Y = pb.Y, Colour = NavWaypoints.Pen };
                _stroke.Pts.Add(NavWorldAt(CursorScreen));
                NavWaypoints.Strokes.Add(_stroke);
                _drawing = true; _navDownMs = now; _navDownCur = _cur;
                return;
            case MouseButton.Left:
                if (!_drawing) return;
                _drawing = false;
                if (now - _navDownMs < TapMaxMs && _cur.DistanceTo(_navDownCur) < 4) { _navTapMs = now; _navTapCur = _cur; _tapStroke = _stroke; }
                else _navTapMs = 0;
                _stroke = null;
                return;
        }
    }

    /// <summary>The pen's next point, once the cursor's 2 px on from the last.</summary>
    void AddInk()
    {
        if (_stroke == null) return;
        var w = NavWorldAt(CursorScreen);
        if (_stroke.Pts.Count > 0 && _stroke.Pts[^1].DistanceTo(w) * 3f * NavWaypoints.Zoom < 2f) return;
        if (NavWaypoints.InkCount >= NavWaypoints.MaxInk) { _drawing = false; _stroke = null; Messages.Show("The S-NAV's drawing memory is full. (DELETE clears it)", 210); return; }
        _stroke.Pts.Add(w);
    }

    /// <summary>The wheel in control mode: zoom keeping the point under the cursor where it is.</summary>
    void NavZoomAt(bool up, Vector2 sp)
    {
        var w = NavWorldAt(sp);
        NavWaypoints.Zoom = Mathf.Clamp(NavWaypoints.Zoom * (up ? 1.15f : 1f / 1.15f), NavWaypoints.MinZoom, NavWaypoints.MaxZoom);
        float sc = 3f * NavWaypoints.Zoom;
        var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
        NavWaypoints.Pan = new Vector2(w.X + (sp.X - _navCentre.X) / sc - pb.X, w.Y - (sp.Y - _navCentre.Y) / sc + pb.Z);
    }

    /// <summary>A double click in control mode: a waypoint where the cursor is, or the one already there to edit.</summary>
    void PlaceWaypointAt(Vector2 sp)
    {
        if (_wpDialog == null) return;
        var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
        var at = NavWorldAt(sp);
        float s = 3f * NavWaypoints.Zoom;
        var near = NavWaypoints.All.Where(w => Mathf.Abs(w.Y - pb.Y) < 3f).OrderBy(w => new Vector2(w.X, w.Z).DistanceTo(at))
            .FirstOrDefault(w => new Vector2(w.X, w.Z).DistanceTo(at) * s < 12f);
        Sfx.Play2D(this, "SFX\\Interact\\Button.ogg", 0.5f);
        if (near != null) { _wpDialog.Open(near, false); return; }
        int n = NavWaypoints.All.Count;
        _wpDialog.Open(new NavWaypoints.Waypoint { X = at.X, Z = at.Y, Y = pb.Y, Colour = n % NavWaypoints.Palette.Length, Name = $"WP {n + 1}" }, true);
    }

    /// <summary>The S-NAV's geometry on this screen: the device image's middle (x, y), its top-left (xx, yy), the map
    /// screen (clip).</summary>
    bool NavGeom(Vector2 screen, ItemNode sel, out Texture2D img, out float x, out float y, out float xx, out float yy, out Rect2 clip)
    {
        img = TextureCache.LoadMasked(GamePaths.Resolve(sel.Data.Template.ImgPath), 255, 0, 255)!;
        x = y = xx = yy = 0; clip = default;
        if (img == null) return false;
        float iw = img.GetWidth(), ih = img.GetHeight();
        x = screen.X - iw * 0.5f + 20; y = screen.Y - ih * 0.4f - 85;
        xx = x - iw / 2; yy = y - ih / 2 + 85;
        clip = new Rect2(xx + 80, yy + 70, 270, 230);
        return true;
    }

    /// <summary>Keeps the clipped map canvas over the S-NAV's screen (from _Process: no layout changes while drawing).</summary>
    void PlaceNavScreen()
    {
        if (_navScreen == null) return;
        float x = 0, y = 0; Rect2 clip = default;
        bool show = !Inv.InvOpen && Inv.SelectedItem is { } sel && Inv.ViewForSelected() == Inventory.SelectedView.Navigator
            && NavGeom(GetViewportRect().Size, sel, out _, out x, out y, out _, out _, out clip);
        if (show)
        {
            _navScreen.Position = clip.Position; _navScreen.Size = clip.Size;
            _navCentre = new Vector2(x, y); _navClip = clip;
        }
        _navScreen.Visible = show;
        if (show) _navScreen.QueueRedraw();
    }

    void DrawNavigator(Vector2 screen, ItemNode sel)
    {
        if (Facility == null || !NavGeom(screen, sel, out var img, out float x, out float y, out float xx, out float yy, out var clip)) return;
        _nav[4] ??= TextureCache.LoadMasked(GamePaths.Resolve("GFX\\navigator\\batterymeter.png"));
        const float width = 287, height = 256;
        DrawTexture(img, new Vector2(xx, yy));
        string name = sel.Data.Name;
        bool full = name == "S-NAV 310 Navigator" || name == "S-NAV Navigator Ultimate";
        var ink = name == "S-NAV Navigator" ? Color.Color8(100, 0, 0) : Color.Color8(30, 30, 30);
        if (sel.Data.Template.Name == "S-NAV Navigator Ultimate") sel.Data.State = 101;   // no battery: never flat
        if (sel.Data.State <= 0) return;
        if (Electronics.Now > 0.3f) { NavGarbage(xx, yy); return; }
        // the map itself is drawn on the clipped canvas over the screen (DrawNavScreen): nothing spills past its edge
        DrawRect(clip, ink, false, 1);
        if (Time.GetTicksMsec() % 1000 > 300 && !full)
            DrawString(_font ?? ThemeDB.FallbackFont, new Vector2(x - width / 2 + 10, y - height / 2 + 10 + 14), "MAP DATABASE OFFLINE", HorizontalAlignment.Left, -1, 14, ink);
        if (sel.Data.State <= 100)
        {
            float bx = x - width / 2 + 196, by = y - height / 2 + 10;
            DrawRect(new Rect2(bx, by, 80, 20), ink, false, 1);
            if (_nav[4] != null) for (int i = 1; i <= Mathf.CeilToInt(sel.Data.State / 10f); i++) DrawTexture(_nav[4]!, new Vector2(bx + i * 8 - 6, by + 4));
        }
    }

    /// <summary>The S-NAV's screen (DrawGUI "navigator"/"nav"): the explored cells (all of them for the 310 and Ultimate)
    /// as 24px tiles with a border where a neighbour is empty, the player arrow, the Ultimate's life signs, waypoints,
    /// drawings and the control cursor. Drawn on a canvas that clips to the screen.</summary>
    internal void DrawNavScreen(CanvasItem cv)
    {
        var sel = Inv.SelectedItem;
        if (Facility == null || Inv.InvOpen || sel == null || Inv.ViewForSelected() != Inventory.SelectedView.Navigator) return;
        if (sel.Data.State <= 0 || Electronics.Now > 0.3f) return;
        var screen = GetViewportRect().Size;
        if (!NavGeom(screen, sel, out _, out float x, out float y, out _, out _, out var clip)) return;
        _cv = cv;
        cv.DrawSetTransform(-clip.Position);   // draw in screen coordinates
        try { DrawNavMap(sel, x, y, clip); }
        finally { _cv = this; cv.DrawSetTransform(Vector2.Zero); }
    }

    void DrawNavMap(ItemNode sel, float x, float y, Rect2 clip)
    {
        string name = sel.Data.Name;
        bool full = name == "S-NAV 310 Navigator" || name == "S-NAV Navigator Ultimate";
        var ink = name == "S-NAV Navigator" ? Color.Color8(100, 0, 0) : Color.Color8(30, 30, 30);
        var layout = Facility!.Layout;
        var pb = Inv.Player.GlobalPosition / Units.BlitzToMeters;
        // the view (user 2026-12-18): the screen's middle at the player plus the pan, Zoom x CB's 3 px a unit;
        // east draws to the left and north up, as CB's map
        float zoom = NavWaypoints.Zoom, sc = 3f * zoom, tile = 24f * zoom;
        float vx = pb.X + NavWaypoints.Pan.X, vz = -pb.Z + NavWaypoints.Pan.Y;
        Vector2 Scr(float bx, float bz) => new(x - (bx - vx) * sc, y + (bz - vz) * sc);
        int W = layout.Width, H = layout.Height;
        bool Cell(int gx, int gz) => gx >= 0 && gz >= 0 && gx <= W && gz <= H && layout.Grid[gx, gz] > 0 && !NavHidden.Contains((gx, gz));
        // cell g's middle is at Blitz g * 8: the generator builds grid cell (x, y)'s room at (x * 8, y * 8), and MapFound
        // marks floor(X / 8). (This drew cell g at (g - 1) * 8, CB's navigator maths without the +8 its player cell
        // carries: the whole map sat one cell south-east of the truth - user 2026-12-18 "the S-NAV map database is way off")
        int pcx = Mathf.RoundToInt(vx / 8f), pcz = Mathf.RoundToInt(vz / 8f);
        int reach = Mathf.CeilToInt(150f / tile) + 1;
        // which floor (user 2026-12-18: "work with multiple levels"): the room grid is the facility's main floor; anywhere
        // else - off the grid (the intro area), above or below it (stairs, basements), the maintenance tunnels - the map is
        // sketched from the walking network at the player's own height
        var proom = Facility.PlayerRoom;
        bool onGrid = proom != null && proom.Y == 0 && Mathf.Abs(pb.Y - proom.Y) < 1.0f
            && proom.GridX >= 0 && proom.GridY >= 0 && proom.GridX <= W && proom.GridY <= H && layout.Grid[proom.GridX, proom.GridY] > 0;
        string level = onGrid ? "" : proom?.Template.Name == "room2tunnel" && pb.Y >= 7 ? "MAINTENANCE TUNNELS"
            : pb.Y > 1.0f ? "UPPER LEVEL" : pb.Y < -1.0f ? "LOWER LEVEL" : "LOCAL AREA";
        if (System.Environment.GetEnvironmentVariable("NAVDBG") == "1" && Time.GetTicksMsec() % 2000 < 20)
        {
            var pr = Facility.PlayerRoom;
            string G(int gx, int gz) => gx >= 0 && gz >= 0 && gx <= W && gz <= H ? layout.Grid[gx, gz].ToString() : "-";
            GD.Print($"navdbg: player blitz ({vx:0.0},{vz:0.0}) cell ({pcx},{pcz}) grid {G(pcx, pcz)} | +1,+1 {G(pcx + 1, pcz + 1)} -1,-1 {G(pcx - 1, pcz - 1)}; room {pr?.Template.Name} at ({pr?.X},{pr?.Z}) grid ({pr?.GridX},{pr?.GridY}) names {layout.Names[Mathf.Clamp(pcx, 0, W), Mathf.Clamp(pcz, 0, H)]}");
        }
        if (!onGrid) NavSketch(Scr, clip, pb, full, sc, ink);
        else
        {
            // the borders as lines (CB's roomborder pictures are one pixel lines on a 24 px tile: scaled down they faded
            // out and the map vanished when zoomed out - user 2026-12-19), at least a pixel wide at any zoom
            float lw = Mathf.Max(1f, zoom), h = lw / 2;
            var segs = new System.Collections.Generic.List<Vector2>();
            var view = clip.Grow(tile);
            // a wall between two rooms that touch (Shut) belongs to both: one of them draws it, or it is twice as thick as the
            // others (user 2026-12-29). The east and north sides always do, the west and south ones if the room beyond isn't drawn
            bool Drawn(int gx, int gz) => Cell(gx, gz) && (full || Facility.MapFound[gx, gz]);
            for (int x2 = Mathf.Max(0, pcx - reach); x2 <= Mathf.Min(W, pcx + reach); x2++)
                for (int z2 = Mathf.Max(0, pcz - reach); z2 <= Mathf.Min(H, pcz + reach); z2++)
                {
                    if (!Cell(x2, z2) || !(full || Facility.MapFound[x2, z2])) continue;
                    var mid = Scr(x2 * 8f, z2 * 8f);
                    if (!view.HasPoint(mid)) continue;
                    float l = mid.X - tile / 2, t = mid.Y - tile / 2, r = mid.X + tile / 2, b = mid.Y + tile / 2;
                    if (!Cell(x2 + 1, z2) || layout.Shut.Contains((x2, z2, 1, 0))) { segs.Add(new Vector2(l + h, t)); segs.Add(new Vector2(l + h, b)); }   // east: the left side
                    if (!Cell(x2 - 1, z2) || (layout.Shut.Contains((x2, z2, -1, 0)) && !Drawn(x2 - 1, z2))) { segs.Add(new Vector2(r - h, t)); segs.Add(new Vector2(r - h, b)); }
                    if (!Cell(x2, z2 - 1) || layout.Shut.Contains((x2, z2, 0, -1))) { segs.Add(new Vector2(l, t + h)); segs.Add(new Vector2(r, t + h)); }
                    if (!Cell(x2, z2 + 1) || (layout.Shut.Contains((x2, z2, 0, 1)) && !Drawn(x2, z2 + 1))) { segs.Add(new Vector2(l, b - h)); segs.Add(new Vector2(r, b - h)); }
                }
            if (segs.Count > 0) _cv.DrawMultiline(segs.ToArray(), Color.Color8(30, 30, 30), lw);
        }
        DrawInk(Scr, pb, zoom);
        if (Time.GetTicksMsec() % 1000 > 300)
        {
            if (level != "") _cv.DrawString(_font ?? ThemeDB.FallbackFont, new Vector2(clip.Position.X + 4, clip.Position.Y + (full ? 14 : 30)), level, HorizontalAlignment.Left, -1, 12, ink);
        }
        if (name == "S-NAV Navigator Ultimate" || ScpcbD.Annex.Scp155.AllOnNav) NavDots(Scr, clip, pb);
        var font = _font ?? ThemeDB.FallbackFont;
        if (full)
        {
            DrawWaypoints(Scr, clip, pb);
            if (NavWaypoints.Global) DrawTeam(Scr, clip, pb);
            if (ScpcbD.Net.CoopNet.Active)
            {
                // which map: a tag under the top-left corner (G switches)
                string tag = NavWaypoints.Global ? "GLOBAL MAP  [G]" : "LOCAL MAP  [G]";
                var ts = font.GetStringSize(tag, HorizontalAlignment.Left, -1, 11);
                var tr = new Rect2(clip.Position.X + 2, clip.Position.Y + (level != "" ? 18 : 2), ts.X + 6, 13);
                _cv.DrawRect(tr, NavWaypoints.Global ? new Color(0.55f, 0.85f, 0.6f, 0.85f) : new Color(0.75f, 0.8f, 0.7f, 0.8f));
                _cv.DrawString(font, new Vector2(tr.Position.X + 3, tr.End.Y - 2), tag, HorizontalAlignment.Left, -1, 11, ink);
            }
            if (NavWaypoints.Pan != Vector2.Zero && !NavWaypoints.Control)   // the middle
            {
                _cv.DrawLine(new Vector2(x - 6, y), new Vector2(x + 6, y), ink); _cv.DrawLine(new Vector2(x, y - 6), new Vector2(x, y + 6), ink);
            }
        }
        // you: over every other icon on the map (user 2026-12-22)
        if (Time.GetTicksMsec() % 1000 > 300)
        {
            float yaw = Mathf.RadToDeg(Inv.Player.Rotation.Y) - 90;
            var me = Scr(pb.X, -pb.Z);
            Vector2 P(float a, float r) => new(me.X + Mathf.Cos(Mathf.DegToRad(a)) * r, me.Y - Mathf.Sin(Mathf.DegToRad(a)) * r);
            var a1 = P(yaw, 6); var a2 = P(yaw - 140, 5); var a3 = P(yaw + 140, 5);
            if (clip.HasPoint(me))
            {
                // the screen's own colour under it, so it reads over a dot or a waypoint
                _cv.DrawColoredPolygon(new[] { P(yaw, 8.5f), P(yaw - 140, 7.5f), P(yaw + 140, 7.5f) }, new Color(0.75f, 0.8f, 0.7f));
                _cv.DrawLine(a1, a2, ink); _cv.DrawLine(a1, a3, ink); _cv.DrawLine(a2, a3, ink);
            }
            else { var e = EdgePoint(me, clip); _cv.DrawCircle(e, 3f, ink); }   // panned away: a dot on the screen's edge toward you
        }
        if (zoom != 1f || NavWaypoints.Pan != Vector2.Zero)
            _cv.DrawString(font, new Vector2(clip.Position.X + 4, clip.End.Y - 5), $"x{zoom:0.0}" + (NavWaypoints.Pan != Vector2.Zero ? "  HOME: RECENTRE" : ""), HorizontalAlignment.Left, -1, 12, ink);
        if (!full) return;
        if (!NavWaypoints.Control)
        {
            var hint = "RMB: CONTROL";
            var hs = font.GetStringSize(hint, HorizontalAlignment.Left, -1, 11);
            _cv.DrawRect(new Rect2(clip.End.X - hs.X - 7, clip.Position.Y + 2, hs.X + 5, 13), new Color(0.75f, 0.8f, 0.7f, 0.8f));
            _cv.DrawString(font, new Vector2(clip.End.X - hs.X - 4, clip.Position.Y + 12), hint, HorizontalAlignment.Left, -1, 11, ink);
            return;
        }
        // control mode: the pen, the help for a few seconds, the cursor
        var pen = NavWaypoints.Palette[NavWaypoints.Pen].c;
        var sw = new Rect2(clip.End.X - 16, clip.Position.Y + 4, 12, 12);
        _cv.DrawRect(sw, pen); _cv.DrawRect(sw, Colors.Black, false, 1);
        _cv.DrawString(font, new Vector2(sw.Position.X - 30, sw.End.Y - 1), "PEN", HorizontalAlignment.Left, -1, 11, ink);
        if (Time.GetTicksMsec() - _ctrlSince < 7000)
        {
            string[] help = { "LMB: DRAW   2x LMB: WAYPOINT", "MMB DRAG/EDGE: PAN  MMB: PEN", "BKSP: UNDO  DEL: CLEAR  RMB: EXIT" };
            float hy = clip.End.Y - 20 - 12 * (help.Length - 1);
            var bg = new Rect2(clip.Position.X + 2, hy - 11, clip.Size.X - 4, 12 * help.Length + 3);
            _cv.DrawRect(bg, new Color(0.75f, 0.8f, 0.7f, 0.75f));
            for (int i = 0; i < help.Length; i++) _cv.DrawString(font, new Vector2(clip.Position.X + 5, hy + i * 12), help[i], HorizontalAlignment.Left, -1, 11, ink);
        }
        var cp = clip.Position + _cur;
        _cv.DrawArc(cp, 6f, 0, Mathf.Tau, 20, Colors.Black, 3f);
        _cv.DrawArc(cp, 6f, 0, Mathf.Tau, 20, pen, 1.5f);
        _cv.DrawLine(cp + new Vector2(-10, 0), cp + new Vector2(-3, 0), ink, 1.5f); _cv.DrawLine(cp + new Vector2(3, 0), cp + new Vector2(10, 0), ink, 1.5f);
        _cv.DrawLine(cp + new Vector2(0, -10), cp + new Vector2(0, -3), ink, 1.5f); _cv.DrawLine(cp + new Vector2(0, 3), cp + new Vector2(0, 10), ink, 1.5f);
    }

    /// <summary>What's been drawn on this floor's map: a line per stroke, a dot for a tap.</summary>
    void DrawInk(System.Func<float, float, Vector2> scr, Vector3 pb, float zoom)
    {
        float w = Mathf.Clamp(2f * Mathf.Sqrt(zoom), 1.5f, 3f);
        foreach (var k in InkLayers())
        {
            if (Mathf.Abs(k.Y - pb.Y) >= 3f || k.Pts.Count == 0) continue;
            var c = NavWaypoints.Palette[k.Colour].c;
            if (k.Pts.Count == 1) { _cv.DrawCircle(scr(k.Pts[0].X, k.Pts[0].Y), w, c); continue; }
            var pts = new Vector2[k.Pts.Count];
            for (int i = 0; i < pts.Length; i++) pts[i] = scr(k.Pts[i].X, k.Pts[i].Y);
            _cv.DrawPolyline(pts, c, w, true);
        }
    }

    /// <summary>The map off the main floor: the walking network's links at the player's height (within 1.2 units) drawn as
    /// corridors. The plain S-NAV (database offline) shows only what's within 12 units, as it would scan.</summary>
    void NavSketch(System.Func<float, float, Vector2> scr, Rect2 clip, Vector3 pb, bool full, float sc, Color ink)
    {
        var graph = ScpcbD.World.Npcs.Population.GraphFor(Inv.Player);
        if (graph == null) return;
        float view = 200f / sc + 4f, w = Mathf.Max(2f, 1.1f * sc);
        float bz0 = -pb.Z;
        int drawn = 0;
        foreach (var a in graph.All)
        {
            if (Mathf.Abs(a.B.Y - pb.Y) > 1.2f) continue;
            float dx = a.B.X - pb.X, dz = a.B.Z - bz0;
            if (Mathf.Abs(dx) > view + NavWaypoints.Pan.Length() || Mathf.Abs(dz) > view + NavWaypoints.Pan.Length()) continue;
            if (!full && dx * dx + dz * dz > 144) continue;
            var pa = scr(a.B.X, a.B.Z);
            foreach (var c in a.Connected)
            {
                if (c == null || c.GetHashCode() < a.GetHashCode() || Mathf.Abs(c.B.Y - pb.Y) > 1.2f) continue;
                if (ClipSeg(pa, scr(c.B.X, c.B.Z), clip) is { } seg) { _cv.DrawLine(seg.a, seg.b, ink, w); drawn++; }
            }
        }
        if (drawn == 0) _cv.DrawString(_font ?? ThemeDB.FallbackFont, new Vector2(clip.GetCenter().X - 40, clip.GetCenter().Y + 30), "NO MAP DATA", HorizontalAlignment.Left, -1, 12, ink);
    }

    /// <summary>A segment cut to a rectangle (Liang-Barsky), or null if it misses.</summary>
    static (Vector2 a, Vector2 b)? ClipSeg(Vector2 a, Vector2 b, Rect2 r)
    {
        float t0 = 0, t1 = 1; var d = b - a;
        bool Edge(float p, float q)
        {
            if (Mathf.Abs(p) < 1e-6f) return q >= 0;
            float t = q / p;
            if (p < 0) { if (t > t1) return false; if (t > t0) t0 = t; } else { if (t < t0) return false; if (t < t1) t1 = t; }
            return true;
        }
        if (!Edge(-d.X, a.X - r.Position.X) || !Edge(d.X, r.End.X - a.X) || !Edge(-d.Y, a.Y - r.Position.Y) || !Edge(d.Y, r.End.Y - a.Y)) return null;
        return (a + d * t0, a + d * t1);
    }

    System.Collections.Generic.List<Node3D> _navNpcs = new();
    ulong _navNpcsAt;

    /// <summary>The S-NAV Ultimate's life signs (user 2026-12-12, in place of CB's range circles): a dot for
    /// everyone on the screen, red hostile SCPs, orange Class-D, dark blue MTF/guards, light blue scientists,
    /// green harmless SCPs. 3 px per unit, east to the left as the map is drawn.</summary>
    void NavDots(System.Func<float, float, Vector2> scr, Rect2 clip, Vector3 pb)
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
            if (!t.IsActive || !t.Hostile && !t.Nav || !ScpcbD.World.VisualStreamer.VisibleInTree(t.Node)) continue;
            var tb = t.Node.GlobalPosition / Units.BlitzToMeters;
            if (Mathf.Abs(tb.Y - pb.Y) > 3f) continue;
            var ta = scr(tb.X, -tb.Z);
            if (!clip.HasPoint(ta)) continue;
            _cv.DrawCircle(ta, 3.5f, Colors.Black);
            _cv.DrawCircle(ta, 2.6f, red);
            if (t.Label != "") labels.Add((ta, t.Label));
        }
        foreach (var (mn, ml) in ScpcbD.World.Npcs.NavMarks.Shown())
        {
            if (!ScpcbD.World.VisualStreamer.VisibleInTree(mn)) continue;
            var mb = mn.GlobalPosition / Units.BlitzToMeters;
            if (Mathf.Abs(mb.Y - pb.Y) > 3f) continue;
            var ma = scr(mb.X, -mb.Z);
            if (!clip.HasPoint(ma)) continue;
            _cv.DrawCircle(ma, 3.5f, Colors.Black);
            _cv.DrawCircle(ma, 2.6f, red);
            labels.Add((ma, ml));
        }
        // (Omega-7's agents and SCP-076-2 were left out till right beside the player, 2026-12-17 to 25: shown again, user)
        // only SCPs that get about the facility or can hurt the player, no rooms or items (user 2026-12-15):
        // no SCP-079 computer, no contained-SCP room rings
        foreach (var n in _navNpcs)
        {
            if (!IsInstanceValid(n) || !ScpcbD.World.VisualStreamer.VisibleInTree(n)) continue;
            Color? c = n switch
            {
                ScpcbD.World.Npcs.NpcHuman h when h.IsDead || h.PdState > 0 => null,
                ScpcbD.World.Npcs.NpcHuman hv when ScpcbD.Annex.Scp027.Carries(hv) => red,   // SCP-027's host, whoever it is by now
                ScpcbD.World.Npcs.NpcHuman { Is035: true } => red,   // whoever wears the mask (user 2026-12-25: it showed as a Class-D)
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
            var at = scr(nb.X, -nb.Z);
            if (!clip.HasPoint(at)) continue;
            _cv.DrawCircle(at, 3.5f, Colors.Black);
            _cv.DrawCircle(at, 2.6f, c.Value);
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
            _cv.DrawRect(tag, new Color(0.45f, 0.03f, 0.03f, 0.92f));
            _cv.DrawString(font, p, s, HorizontalAlignment.Left, -1, 15, new Color(1f, 0.93f, 0.88f));
            _cv.DrawString(font, p + new Vector2(0.6f, 0), s, HorizontalAlignment.Left, -1, 15, new Color(1f, 0.93f, 0.88f));   // a touch bolder
            drawn.Add((at, s));
        }
    }

    Font? _navBold;

    /// <summary>Where the line from the screen's middle toward p leaves the screen (a bit inside).</summary>
    static Vector2 EdgePoint(Vector2 p, Rect2 clip)
    {
        var c = clip.GetCenter(); var d = p - c;
        float tx = d.X == 0 ? float.MaxValue : (clip.Size.X / 2 - 5) / Mathf.Abs(d.X), ty = d.Y == 0 ? float.MaxValue : (clip.Size.Y / 2 - 5) / Mathf.Abs(d.Y);
        return c + d * Mathf.Min(1, Mathf.Min(tx, ty));
    }

    /// <summary>The waypoints (310 and Ultimate): its marker in its colour with its name (unless hidden); off the screen, a small one on the
    /// edge pointing at it; set on another floor, hollow.</summary>
    void DrawWaypoints(System.Func<float, float, Vector2> scr, Rect2 clip, Vector3 pb)
    {
        var font = _navBold ?? _font ?? ThemeDB.FallbackFont;
        foreach (var (w, owner) in WaypointLayers())
        {
            var c = NavWaypoints.Palette[w.Colour].c;
            var p = scr(w.X, w.Z);
            bool inside = clip.HasPoint(p);
            if (!inside) p = EdgePoint(p, clip);
            float r = inside ? 6f : 4f;
            NavWaypoints.DrawIcon(_cv, w.Icon, p, r, c, Mathf.Abs(w.Y - pb.Y) < 3f);   // set on another floor: an outline
            if (!inside || !w.ShowLabel) continue;
            string label = owner == "" ? w.Name : $"{w.Name} ({owner})";   // someone else's mark on the global map
            var sz = font.GetStringSize(label, HorizontalAlignment.Left, -1, 13);
            var tp = p + new Vector2(9, 5);
            if (tp.X + sz.X > clip.End.X) tp.X = p.X - 9 - sz.X;
            _cv.DrawRect(new Rect2(tp.X - 2, tp.Y - sz.Y * 0.72f, sz.X + 4, sz.Y * 0.86f), new Color(0, 0, 0, 0.7f));
            _cv.DrawString(font, tp, label, HorizontalAlignment.Left, -1, 13, c.Lightened(0.35f));
        }
    }

    /// <summary>The marks on the map being shown: mine, and on the global map everyone else's too.</summary>
    static System.Collections.Generic.IEnumerable<NavWaypoints.Stroke> InkLayers()
    {
        foreach (var k in NavWaypoints.Strokes) yield return k;
        if (!NavWaypoints.Global) yield break;
        foreach (var o in NavWaypoints.Others.Values) foreach (var k in o.ink) yield return k;
    }

    static System.Collections.Generic.IEnumerable<(NavWaypoints.Waypoint w, string owner)> WaypointLayers()
    {
        foreach (var w in NavWaypoints.All) yield return (w, "");
        if (!NavWaypoints.Global) yield break;
        foreach (var (slot, o) in NavWaypoints.Others) foreach (var w in o.wp) yield return (w, ScpcbD.Net.CoopNet.I?.NameOf(slot) ?? "?");
    }

    /// <summary>The global map: where each teammate is - an arrow in their colour with their name (hollow on another floor,
    /// a dot on the edge when off the screen; the dead as a cross).</summary>
    void DrawTeam(System.Func<float, float, Vector2> scr, Rect2 clip, Vector3 pb)
    {
        var font = _navBold ?? _font ?? ThemeDB.FallbackFont;
        foreach (var p in ScpcbD.Player.Players.All)
        {
            if (p == Inv.Player || !IsInstanceValid(p)) continue;
            var c = ScpcbD.Game.CoopComms.SlotColors[Mathf.Clamp(p.Slot, 0, 3)];
            var tb = p.GlobalPosition / Units.BlitzToMeters;
            var at = scr(tb.X, -tb.Z);
            bool sameFloor = Mathf.Abs(tb.Y - pb.Y) < 3f;
            if (!clip.HasPoint(at)) { _cv.DrawCircle(EdgePoint(at, clip), 3.5f, c); continue; }
            if (p.KillTimer < 0) { _cv.DrawLine(at + new Vector2(-4, -4), at + new Vector2(4, 4), c, 2); _cv.DrawLine(at + new Vector2(-4, 4), at + new Vector2(4, -4), c, 2); }
            else
            {
                float yaw = Mathf.RadToDeg(p.Rotation.Y) - 90;
                Vector2 P(float a, float r) => new(at.X + Mathf.Cos(Mathf.DegToRad(a)) * r, at.Y - Mathf.Sin(Mathf.DegToRad(a)) * r);
                var tri = new[] { P(yaw, 7), P(yaw - 140, 6), P(yaw + 140, 6) };
                if (sameFloor) _cv.DrawColoredPolygon(tri, c);
                _cv.DrawPolyline(new[] { tri[0], tri[1], tri[2], tri[0] }, Colors.Black with { A = 0.8f }, 1);
                if (!sameFloor) _cv.DrawPolyline(new[] { tri[0], tri[1], tri[2], tri[0] }, c, 1.5f);
            }
            string name = ScpcbD.Net.CoopNet.I?.NameOf(p.Slot) ?? "";
            var sz = font.GetStringSize(name, HorizontalAlignment.Left, -1, 12);
            var tp = at + new Vector2(-sz.X / 2, -9);
            _cv.DrawRect(new Rect2(tp.X - 2, tp.Y - sz.Y * 0.72f, sz.X + 4, sz.Y * 0.86f), new Color(0, 0, 0, 0.7f));
            _cv.DrawString(font, tp, name, HorizontalAlignment.Left, -1, 12, c);
        }
    }
    static string? NavLabel(Node3D n) => n switch
    {
        ScpcbD.World.Npcs.NpcHuman hv when ScpcbD.Annex.Scp027.Carries(hv) => "027",
        ScpcbD.World.Npcs.NpcHuman { Is035: true } => "035",
        ScpcbD.World.Npcs.NpcHuman { ScpTag: not "" } h => h.ScpTag,
        ScpcbD.World.Npcs.Npc173 => "173", ScpcbD.World.Npcs.Npc106 => "106", ScpcbD.World.Npcs.Npc096 => "096", ScpcbD.World.Npcs.Npc049 => "049", ScpcbD.World.Npcs.NpcZombie z => z.Number,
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

/// <summary>The S-NAV's screen: a canvas the size of it that clips what's drawn on it (user 2026-12-19: nothing spills
/// out of the S-NAV's box).</summary>
public partial class NavScreenCanvas : Control
{
    public InventoryUi Owner = null!;
    public override void _Draw() => Owner.DrawNavScreen(this);
}
