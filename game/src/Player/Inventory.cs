using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Items;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// The player's items (CB Inventory(), SelectedItem, InvOpen, ClosestItem) with PickItem,
/// DropItem and the in-world part of item use. The inventory screen is <see cref="ScpcbD.Game.InventoryUi"/>.
/// Opening the inventory pauses the tree (CB sets FPSfactor to 0).
/// </summary>
public partial class Inventory : Node
{
    public const int MaxItemAmount = 10;

    public PlayerController Player = null!;
    public List<ItemNode> WorldItems = null!;

    public readonly ItemNode?[] Slots = new ItemNode?[MaxItemAmount + VestSlots];   // the last four only with a vest on: OpenSlots, FreeSlot()

    /// <summary>
    /// The inventory screen's SORT button (user 2026-12-12: "puts items of the same type next to each
    /// other"): items grouped by kind (keycards, documents, batteries, radios, navigators, medical, weapons,
    /// SCP items, then the rest by template), alike items side by side, empty slots last. Nothing is lost
    /// or changed but the order; what's selected or worn stays so.
    /// </summary>
    public void SortSlots()
    {
        // the pockets and the vest's four each within themselves (user 2026-12-24: sorting pulled everything out of the vest)
        SortSlots(new System.Span<ItemNode?>(Slots, 0, MaxItemAmount)); SortSlots(new System.Span<ItemNode?>(Slots, MaxItemAmount, VestSlots));
    }
    /// <summary>The same sort on an open wallet's pockets (user 2026-12-13); written back when it closes.</summary>
    public void SortOther() { if (OtherOpen != null) SortSlots(OtherSlots); }

    static void SortSlots(System.Span<ItemNode?> slots)
    {
        var items = new System.Collections.Generic.List<ItemNode>();
        foreach (var s in slots) if (s != null) items.Add(s);
        int Rank(string t) => t switch
        {
            _ when t.StartsWith("key") || t == "smartwallet" => 0,
            "paper" or "oldpaper" or "ticket" or "badge" or "clipboard" or "wallet" or "medbag" => 1,
            "bandolier" => 6,
            "bat" or "18vbat" or "killbat" or "coarsebat" => 2,
            _ when t.Contains("radio") => 3,
            _ when t.StartsWith("nav") => 4,
            "firstaid" or "finefirstaid" or "veryfinefirstaid" or "firstaid2" or "syringe" or "finesyringe" or "veryfinesyringe" or "eyedrops" or "fineeyedrops" or "supereyedrops" or "pill" => 5,
            "p90" or "p90mag" or "knife" or "scp034" => 6,
            "vest" or "finevest" or "veryfinevest" or "armour143" or "hazmatsuit" or "hazmatsuit2" or "hazmatsuit3" or "gasmask" or "supergasmask" or "gasmask3" or "nvgoggles" or "supernv" or "finenvgoggles" => 7,
            _ when t.StartsWith("scp") => 8,
            _ => 9,
        };
        // stable: keep the current order inside each kind
        var sorted = new System.Collections.Generic.List<(ItemNode it, int idx)>();
        for (int i = 0; i < items.Count; i++) sorted.Add((items[i], i));
        sorted.Sort((a, b) =>
        {
            string ta = a.it.Data.TempName, tb = b.it.Data.TempName;
            int c = Rank(ta).CompareTo(Rank(tb));
            if (c == 0) c = string.CompareOrdinal(ta, tb);
            if (c == 0) c = string.CompareOrdinal(a.it.Data.Name, b.it.Data.Name);
            return c != 0 ? c : a.idx.CompareTo(b.idx);
        });
        slots.Clear();
        for (int i = 0; i < sorted.Count; i++) slots[i] = sorted[i].it;
    }
    public ItemNode? SelectedItem;
    /// <summary>When something was last picked up, or taken in hand (ms). The mouse press that did it is still down on the
    /// next tick, and must not work the item as well (user 2026-12-22: SCP-104 and SCP-123 flew off as they were equipped).</summary>
    public ulong HandsBusyMs { get; private set; }
    public bool InvOpen { get; private set; }
    public ItemNode? ClosestItem { get; private set; }

    static readonly System.Random Rng = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        // MovePlayer: a heavy (fine) vest anywhere in the inventory caps stamina at 60.
        Player.StaminaCap = () => System.Array.Exists(Slots, s => s?.Data.TempName == "finevest") ? 60f : float.MaxValue;
    }

    // ---------------------------------------------------------------- UpdateItems: ClosestItem

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Inventory");
        using var __focus = Players.FocusOn(Player.IsLocal ? null : Player);
        while (!Player.IsLocal && Player.Acts.Count > 0) Apply(Player.Acts.Dequeue());
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        if (Engine.GetPhysicsFrames() % 35 == 0) CheckTrifoldCards();
        if (Player.EarsCovered && SelectedItem != null) SelectedItem = null;   // both hands over the ears
        VestCheck();
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Inventory", __t);
    }

    /// <summary>"Lotta Money in this Shit" (user 2026-12-16): a Trifold Wallet carried with all 15 pockets holding
    /// keycards (any level, Omni included). Checked twice a second, also while the inventory is open.</summary>
    /// <summary>Another player's inventory command (co-op), with the same rules as the local screens: a double-click
    /// "use", a drag out of the window to drop, a drag onto another slot to move or combine, a keypad entry.</summary>
    /// <summary>Network co-op (a joined player): an inventory action to send to the host, which keeps the real inventory.</summary>
    public static System.Action<PlayerAct>? NetAct;

    public void Apply(PlayerAct a)
    {
        if (Player.KillTimer < 0) return;
        ItemNode? At(int i) => i >= 0 && i < Slots.Length ? Slots[i] : null;
        var it = At(a.Slot);
        if (CommandLog) GD.Print($"[act] player {Player.Slot}: {a.Kind} {it?.Data.TempName ?? "-"}{(a.Slot2 >= 0 ? " -> " + (At(a.Slot2)?.Data.TempName ?? "slot " + a.Slot2) : "")}{(a.Code != "" ? " code " + a.Code : "")}");
        switch (a.Kind)
        {
            case PlayerActKind.Select: if (it != null) SelectedItem = it; break;
            case PlayerActKind.Deselect: if (SelectedItem == null) ScpcbD.Annex.Scp198.Drink(Player); SelectedItem = null; break;
            case PlayerActKind.Use:
                if (it == null) break;
                if (IsBox(it.Data)) break;   // opened on their own screen; what they do inside comes as Box* acts
                using (Sfx.QuietFor(Player)) PlayPickSound(it);   // (their own screen played it already)
                SelectedItem = it; OnUsed();
                break;
            case PlayerActKind.Drop:
                if (it == null) break;
                if (it.Data.TempName is "vest" or "finevest" or "armour143" or "hazmatsuit" or "hazmatsuit2" or "hazmatsuit3") { Messages.Show("Double click on this item to take it off.", 70 * 5); break; }
                if (SelectedItem == it) SelectedItem = null;
                DropItem(it);
                break;
            case PlayerActKind.Move:
                if (it == null || a.Slot2 < 0 || a.Slot2 >= OpenSlots || Slots[a.Slot2] != null) break;
                if (NotInVest(it, a.Slot2) is { } no) { Messages.Show(no, 70 * 5); break; }
                Slots[a.Slot] = null; Slots[a.Slot2] = it;
                break;
            case PlayerActKind.Combine:
                if (it == null || At(a.Slot2) is not { } target || target == it) break;
                SelectedItem = it; Combine(it, target); SelectedItem = null;
                break;
            case PlayerActKind.Sort: SortSlots(); break;
            case PlayerActKind.BoxMove:
                WithBox(it, () =>
                {
                    if (a.Slot2 < 0 || a.Slot2 >= OtherSlots.Length || a.Slot3 < 0 || a.Slot3 >= OtherSlots.Length || OtherSlots[a.Slot2] is not { } m || OtherSlots[a.Slot3] != null) return;
                    OtherSlots[a.Slot2] = null; OtherSlots[a.Slot3] = m;
                });
                break;
            case PlayerActKind.BoxDrop:
                WithBox(it, () => { if (a.Slot2 >= 0 && a.Slot2 < OtherSlots.Length && OtherSlots[a.Slot2] is { } d) DropFromContainer(d); });
                break;
            case PlayerActKind.BoxEmpty: WithBox(it, () => EmptyOther()); break;
            case PlayerActKind.BoxSort: WithBox(it, SortOther); break;
            case PlayerActKind.BoxSelect:
            {
                // a keycard (or anything) double-clicked in the wallet: held from its pocket, as on the local screen
                ItemNode? held = null;
                WithBox(it, () => { if (a.Slot2 >= 0 && a.Slot2 < OtherSlots.Length) held = OtherSlots[a.Slot2]; });
                if (held != null) { SelectedItem = held; OnUsed(); }
                break;
            }
            case PlayerActKind.Code:
                if (Player.Act?.ClosestDoor is not { } door || door.Data.Code == "") break;
                if (a.Code == door.Data.Code)
                {
                    Sfx.Play3D(door, "SFX\\Interact\\ScannerUse1.ogg");
                    door.Locked = false; door.Use(this);
                }
                else { Sfx.Play3D(door, "SFX\\Interact\\ScannerUse2.ogg"); Messages.Show("ACCESS DENIED", 70 * 3); }
                break;
        }
    }

    // co-op: a dead player keeps their items on the body, as dead NPCs do (PlayerBody: the living can search it)

    static readonly bool CommandLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--mpactlog") >= 0;

    void CheckTrifoldCards()
    {
        if (ScpcbD.Core.Achievements.Unlocked[ScpcbD.Core.Achievements.LottaMoney]) return;
        foreach (var w in Slots)
        {
            if (w == null || w.Data.Name != "Trifold Wallet") continue;
            if (w == OtherOpen) SyncContainer();
            int cards = 0;
            foreach (var d in Contents(w.Data)) if (IsCard(d) || d.TempName == "keyomni") cards++;
            if (cards >= 15) { ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.LottaMoney); return; }
        }
    }

    readonly Godot.Collections.Array<Rid> _seeExclude = new();

    readonly List<ItemNode> _near = new();
    Vector3 _nearAt; int _nearIn;
    /// <summary>How far round the camera the near list reaches (metres): pick-up range (1.2 Blitz = 2.4 m) plus how far
    /// a player or a falling item can go before the next gather.</summary>
    const float NearR = 4.5f;

    public static bool ReachLog;
    /// <summary>Test: whether the hand is on this item from where the player stands.</summary>
    public bool HandOn(ItemNode it) { _nearIn = 0; PhysicsBody(0); return ClosestItem == it; }
    void PhysicsBody(double delta)
{
        if (Player.IsLocal ? ScpcbD.Core.Menus.Paused(GetTree()) : GetTree().Paused) return;   // the local screen stops only the local hands
        // a joined player's held item does its work on the host (wearing, healing, messages, sounds come back from there):
        // doing it here as well put a gas mask on twice, dropped a vest that was still worn, doubled sounds
        if (!(Player.IsLocal && ScpcbD.Game.GameRoot.NetPuppet)) UpdateSelectedItem();
        ClosestItem = null;
        var cam = Player.Camera;
        float best = float.MaxValue, k = Units.BlitzToMeters; var fwd = -cam.GlobalBasis.Z.Normalized();
        var space = Player.GetWorld3D().DirectSpaceState;
        // the items within a few metres, gathered 7 times a second (every item in the facility, every tick, for every
        // player was the 4-player stress test's third biggest cost: user 2026-12-21); a moved item is at most 10 ticks late
        if (--_nearIn <= 0 || _nearAt.DistanceSquaredTo(cam.GlobalPosition) > 1f)
        {
            _nearIn = 10; _nearAt = cam.GlobalPosition; _near.Clear();
            float r2 = NearR * NearR;
            foreach (var w in WorldItems) if (!w.Data.Picked && w.GlobalPosition.DistanceSquaredTo(_nearAt) < r2) _near.Add(w);
        }
        foreach (var it in _near)
        {
            if (!IsInstanceValid(it) || it.Data.Picked || it.TiedDown) continue;
            float dist = cam.GlobalPosition.DistanceTo(it.GlobalPosition) / k;
            if (dist >= 1.2f) continue;
            // the one looked straight at first, then the nearest (user 2026-12-30, a hand for every item: in a row or a pile only the nearest ever had it)
            var toIt = it.GlobalPosition - cam.GlobalPosition; float off = toIt.Cross(fwd).Length(); float score = toIt.Dot(fwd) > 0 && off < 0.12f ? off - 10 : dist;
            if (score >= best) continue;
            if (!cam.IsPositionInFrustum(it.GlobalPosition)) continue; // EntityInView
            // EntityVisible: nothing on the map layer between camera and item.
            // (aimed a little above the item: its origin lies on the surface it rests on, where CB's
            // collider sphere sits a radius higher, so a paper on a desk isn't hidden by the desk)
            var target = it.GlobalPosition + new Vector3(0, 0.03f * k, 0);
            var hit = space.IntersectRay(ScpcbD.Core.Ray.Q(cam.GlobalPosition, target, ItemNode.MapMask));
            // open shelving (AnnexKit.Volume) is solid to walk into but not to look through
            if (hit.Count > 0 && hit["collider"].As<GodotObject>() is Node hn && hn.HasMeta(ScpcbD.Annex.AnnexKit.SeeThroughMeta))
            {
                _seeExclude.Clear(); _seeExclude.Add((Rid)hit["rid"]);
                hit = space.IntersectRay(ScpcbD.Core.Ray.Q(cam.GlobalPosition, target, ItemNode.MapMask, _seeExclude));
            }
            if (ReachLog) GD.Print($"[reach] {it.Data.Name}: dist {dist:0.00} hit {(hit.Count > 0 ? ((Node)hit["collider"]).GetPath() + " at " + ((Vector3)hit["position"]) / k + " dist " + ((Vector3)hit["position"]).DistanceTo(target) / k : "none")}");
            if (hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(target) > 0.25f * k)   // collision hulls stand proud of the visible desks
            {
                // over the edge of what it lies in or behind (a deep shelf, an open box): clear to just above it, and from there down on to it
                var over = target + new Vector3(0, 0.3f, 0);
                if (space.CastHits(ScpcbD.Core.Ray.Q(cam.GlobalPosition, over, ItemNode.MapMask)) || space.CastHits(ScpcbD.Core.Ray.Q(over, target, ItemNode.MapMask))) continue;
            }
            best = score;
            ClosestItem = it;
        }
        // a body with something on it (dead or knocked out) can be searched
        ClosestBody = null;
        if (ClosestItem != null) return;
        float bb = 1.5f;
        void Consider(ScpcbD.World.Npcs.ILootable h)
        {
            if (!IsInstanceValid(h.Body) || !h.CanLoot || !ScpcbD.World.VisualStreamer.VisibleInTree(h.Body)) return; // any body can be searched, even an empty one
            var at = h.Body.GlobalPosition;
            float dist = cam.GlobalPosition.DistanceTo(at) / k;
            if (dist >= bb || !cam.IsPositionInFrustum(at)) return;
            var aim = at + Vector3.Up * 0.25f;
            if (space.CastHits(ScpcbD.Core.Ray.Q(cam.GlobalPosition, aim, ItemNode.MapMask))) return; // not through walls
            bb = dist; ClosestBody = h;
        }
        foreach (var h in ScpcbD.World.Npcs.NpcHuman.All) Consider(h);
        foreach (var m in ScpcbD.World.Npcs.NpcMtf.All) Consider(m);
        foreach (var p in Players.All) if (p != Player && p.KillTimer < 0) Consider(p.BodyLoot);   // co-op: a dead teammate
    }

    /// <summary>A searchable body under the hand icon (see LootBody).</summary>
    public ScpcbD.World.Npcs.ILootable? ClosestBody;

    /// <summary>Searching a body: everything in its pack goes into your slots; what doesn't fit falls beside it.</summary>
    public void LootBody(ScpcbD.World.Npcs.ILootable h)
    {
        var got = new List<string>(); var left = new List<ItemNode>();
        foreach (var it in h.LootPack.ToArray())
        {
            h.LootPack.Remove(it);
            if (FreeSlot() < 0) { left.Add(it); continue; }
            it.GlobalPosition = h.Body.GlobalPosition;
            it.Data.Picked = false;
            PickItem(it);
            if (it.Data.Picked) got.Add(it.Data.Name); else left.Add(it);
        }
        if (h is PlayerBody pb) pb.Taken(left);   // a teammate's: the rest stays in their pockets
        else if (left.Count > 0) { h.LootPack.AddRange(left); h.SpillItems(left); }
        if (h is ScpcbD.World.Npcs.NpcHuman nh) nh.PackChanged(); else if (h is ScpcbD.World.Npcs.NpcMtf nm) nm.PackChanged();
        string msg = got.Count > 0 ? "You search the body and take: " + string.Join(", ", got) + "." : "You search the body but find nothing.";
        if (left.Count > 0) msg += h is PlayerBody ? $" You can't carry {(left.Count == 1 ? "the rest" : "everything")}; it stays on them." : $" You can't carry {(left.Count == 1 ? "the rest" : "everything")}; it falls beside the body.";
        Messages.Show(msg, 70 * 5);
    }

    /// <summary>The HUD's inventory screen (the S-NAV's zoom goes through it).</summary>
    public ScpcbD.Game.InventoryUi? NavUi;

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Player.IsLocal) return;   // another player's: their commands come over the wire (Use/Pick/Drop called directly)
        if (e.IsActionPressed(Sn.Of("inventory")) && (InvOpen || !ScpcbD.Core.Menus.Paused(GetTree()))) { ToggleInventory(); GetViewport().SetInputAsHandled(); return; }
        if (InvOpen || ScpcbD.Core.Menus.Paused(GetTree()) || Player.EarsCovered) return;
        if (ScpcbD.Game.GameRoot.NetPuppet)
        {
            // co-op client: the host picks things up for us; putting the held item away goes there too
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } && Input.MouseMode == Input.MouseModeEnum.Captured && SelectedItem != null
                && !ScpcbD.Game.NavWaypoints.HasWaypoints(SelectedItem.Data.Template.Name))
            { SelectedItem = null; NetAct?.Invoke(new PlayerAct(PlayerActKind.Deselect)); }
            else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } && Input.MouseMode == Input.MouseModeEnum.Captured && SelectedItem == null && ScpcbD.Annex.AnnexHeldView.Fused != null) NetAct?.Invoke(new PlayerAct(PlayerActKind.Deselect));   // (a drink from SCP-198)
            return;
        }
        if (e is InputEventMouseButton { Pressed: true } mb && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            if (mb.ButtonIndex == MouseButton.Left && ClosestItem != null) PickItem(ClosestItem); // MouseHit1
            else if (mb.ButtonIndex == MouseButton.Left && ClosestBody != null) LootBody(ClosestBody);
            // the S-NAV 310 / Ultimate: right click takes the mouse onto its screen (control mode) instead of putting it away
            // (user 2026-12-19; it used to drop a waypoint at the middle)
            else if (mb.ButtonIndex == MouseButton.Right && SelectedItem is { } navSel && ScpcbD.Game.NavWaypoints.HasWaypoints(navSel.Data.Template.Name)
                && ScpcbD.Game.NavWaypoints.RequestControl?.Invoke() == true) GetViewport().SetInputAsHandled();
            else if (mb.ButtonIndex == MouseButton.Right && SelectedItem != null) SelectedItem = null; // MouseHit2
            else if (mb.ButtonIndex == MouseButton.Right && ScpcbD.Annex.Scp198.Drink(Player)) GetViewport().SetInputAsHandled();
            // any S-NAV: the wheel zooms its map
            else if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && NavUi?.NavWheel(mb.ButtonIndex == MouseButton.WheelUp) == true) GetViewport().SetInputAsHandled();
            // an empty hand: talk to the Class-D in front of you (the player's group, user 2026-12-14)
            else if (mb.ButtonIndex == MouseButton.Right && (ScpcbD.World.Npcs.NpcHuman.TryTalk(Player) || ScpcbD.World.Npcs.Npc066.TryPluck(Player))) GetViewport().SetInputAsHandled();
        }
    }

    // ---------------------------------------------------------------- open / close

    // ---------------------------------------------------------------- containers (clipboard, wallet)

    /// <summary>OtherOpen: the clipboard or wallet whose pockets are on screen.</summary>
    public ItemNode? OtherOpen { get; private set; }
    /// <summary>The open container's slots (its SecondInv, as the item nodes kept hidden while stored).</summary>
    public ItemNode?[] OtherSlots { get; private set; } = System.Array.Empty<ItemNode?>();
    readonly System.Collections.Generic.Dictionary<ScpcbD.Sim.Items.ItemInstance, ItemNode> _stored = new();

    ItemNode? NodeFor(ScpcbD.Sim.Items.ItemInstance d)
    {
        if (_stored.TryGetValue(d, out var n)) return n;
        foreach (var w in WorldItems) if (w.Data == d) return _stored[d] = w;
        return null;
    }

    public void OpenContainer(ItemNode c)
    {
        OtherOpen = c;
        OtherSlots = new ItemNode?[c.Data.InvSlots];
        for (int i = 0; i < OtherSlots.Length; i++) OtherSlots[i] = c.Data.SecondInv[i] is { } d ? NodeFor(d) : null;
        InvOpen = true;
        SelectedItem = null;
        ScpcbD.Core.Menus.Pause(this, true);
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Writes the slots back into SecondInv and, if it's now empty, shows the empty clipboard.</summary>
    public void SyncContainer()
    {
        if (OtherOpen is not { } c) return;
        bool empty = true;
        for (int i = 0; i < OtherSlots.Length; i++)
        {
            c.Data.SecondInv[i] = OtherSlots[i]?.Data;
            if (OtherSlots[i] is { } n)
            {
                string tn = n.Data.TempName;
                // a wallet with only coins, keys or SCP-860/714 in it counts as empty (it closes flat)
                if (c.Data.TempName != "wallet" || (tn != "25ct" && tn != "coin" && tn != "key" && tn != "scp860" && tn != "scp714")) empty = false;
            }
        }
        if (empty && c.Data.TempName == "clipboard") c.Data.UseInvImg2 = true;
    }

    /// <summary>Co-op (the host, for another player): <paramref name="box"/>'s pockets bound as OtherSlots for one
    /// change and written back - without the screen, which only their own machine shows (and which would pause here).</summary>
    void WithBox(ItemNode? box, System.Action change)
    {
        if (box == null || !IsBox(box.Data) || OtherOpen != null) return;
        OtherOpen = box;
        box.Data.EnsureSlots();
        OtherSlots = new ItemNode?[box.Data.InvSlots];
        for (int i = 0; i < OtherSlots.Length; i++) OtherSlots[i] = box.Data.SecondInv[i] is { } d ? NodeFor(d) : null;
        change();
        CloseContainer();
    }

    /// <summary>Co-op (a joined player): the host's word on the open container's contents, put on screen.</summary>
    public void RefreshOther()
    {
        if (OtherOpen is not { } c || SelectedItem != null) return;
        for (int i = 0; i < OtherSlots.Length; i++) OtherSlots[i] = i < c.Data.SecondInv.Length && c.Data.SecondInv[i] is { } d ? NodeFor(d) : null;
    }

    public void CloseContainer()
    {
        SyncContainer();
        OtherOpen = null;
        OtherSlots = System.Array.Empty<ItemNode?>();
    }

    /// <summary>Whether an item may go in a clipboard or wallet: null = not a storable item at all.</summary>
    /// <summary>Two wallets made into one (SCP-914 on fine or very fine, or Ariel): what was in either goes into
    /// <paramref name="into"/>'s pockets; anything past its room is set down at <paramref name="spillAt"/> (blitz units).</summary>
    public static void MergeContents(ItemInstance into, IEnumerable<ItemInstance> from, List<ItemNode> world, Vector3 spillAt)
    {
        int k = 0;
        foreach (var inst in from.ToList())
        {
            while (k < into.InvSlots && into.SecondInv[k] != null) k++;
            if (k < into.InvSlots) { into.SecondInv[k] = inst; into.State = 1; continue; }
            var n = world.FirstOrDefault(w => w.Data == inst);
            if (n == null) continue;
            n.Data.Picked = false; n.Visible = true;
            n.Data.X = spillAt.X; n.Data.Y = spillAt.Y; n.Data.Z = spillAt.Z;
            n.SyncFromData(); n.Wake();
        }
    }

    /// <summary>What a container holds.</summary>
    public static IEnumerable<ItemInstance> Contents(ItemInstance box)
    {
        for (int i = 0; i < box.InvSlots && i < box.SecondInv.Length; i++) if (box.SecondInv[i] is { } d) yield return d;
    }

    /// <summary>A keycard proper (key0..key6).</summary>
    public static bool IsCard(ItemInstance d) => d.TempName.Length == 4 && d.TempName.StartsWith("key") && char.IsDigit(d.TempName[3]);
    public static int CardLevel(ItemInstance d) => d.TempName[3] - '0';
    /// <summary>Holds items the player can open (the Smart Wallet holds its one card shut: user 2026-12-14).</summary>
    public static bool IsBox(ItemInstance d) => d.InvSlots > 0 && d.TempName is not ("smartwallet" or StorageClip.Temp) && !IsVest(d.TempName);   // the storage clipboard reads as a binder (StorageClip)
    /// <summary>The card a Smart Wallet reads, if any.</summary>
    public static ItemInstance? SmartCard(ItemInstance w) => w.TempName == "smartwallet" && w.SecondInv[0] is { } c && IsCard(c) ? c : null;
    /// <summary>How an item's name reads in the inventory (a Smart Wallet shows its clearance).</summary>
    public static string ShownName(ItemInstance d) => d.TempName == "smartwallet"
        ? (SmartCard(d) is { } c ? $"{d.Name} (Level {(CardLevel(c) == 6 ? "Omni" : CardLevel(c).ToString())})" : $"{d.Name} (no card)")
        : d.TempName == ScpcbD.Annex.Scp158.SoulTemp && ScpcbD.Annex.Scp158.LabelOf(d.State2) is { Length: > 0 } soul ? $"{d.Name} ({soul})" : d.Name;

    public static bool IsMedkit(ItemNode n) => n.Data.TempName is "firstaid" or "finefirstaid" or "veryfinefirstaid" or "firstaid2";
    /// <summary>What the medical bag takes: first aid kits, the medical SCPs (user 2026-12-17: "medical scps like scp-005
    /// and scp-006") and Ariel's Tincture (user 2026-12-22).</summary>
    public static bool MedBagFits(ItemNode n) => IsMedkit(n) || n.Data.TempName is "scp500" or "scp500death" or "scp005" or "scp006" or "scp427" or "tincture030";
    /// <summary>"the First Aid Kit", but "Ariel's Tincture" and "SCP-005".</summary>
    static string The(ItemNode n) => n.Data.TempName == "tincture030" || n.Data.Template.Name.StartsWith("SCP-") ? n.Data.Template.Name : "the " + n.Data.Template.Name;
    public const string MedBagOnly = "Only first aid kits, Ariel's Tincture and medical SCPs (SCP-005, SCP-006, SCP-427, SCP-500) fit in the medical bag.";

    /// <summary>Everything to hand: the inventory's slots and whatever its bandoliers hold (reloading draws on both).</summary>
    public System.Collections.Generic.List<ItemNode> SlotsAndPouches()
    {
        var all = new System.Collections.Generic.List<ItemNode>();
        foreach (var s in Slots)
        {
            if (s == null) continue;
            all.Add(s);
            if (s.Data.TempName == ScpcbD.World.Guns.Bandolier)
                foreach (var d in Contents(s.Data)) if (NodeFor(d) is { } n) all.Add(n);
        }
        return all;
    }

    public static bool? FitsContainer(ItemNode sel, ItemNode box)
    {
        // the bandolier takes ammunition and nothing else (user 2026-12-17)
        if (box.Data.TempName == ScpcbD.World.Guns.Bandolier) return ScpcbD.World.Guns.IsAmmo(sel.Data.TempName);
        // the medical bag takes first aid kits and nothing else (user 2026-12-14)
        if (box.Data.TempName == "medbag") return MedBagFits(sel);
        string b = sel.Data.TempName, b2 = sel.Data.Template.Name;
        bool card = b2 is "Playing Card" or "Mastercard";
        bool clip = box.Data.TempName == "clipboard";
        // "adoc": the annex rooms' SCP documents go on the clipboard like CB's papers (user 2026-12-19: "not all documents
        // can be added to the clipboard")
        if (b is not ("paper" or "adoc" or "key0" or "key1" or "key2" or "key3" or "key4" or "key5" or "key6" or "misc" or "oldpaper" or "badge" or "ticket" or "25ct" or "coin" or "key" or "scp860")) return null;
        return clip ? (b is not ("misc" or "25ct" or "coin" or "key" or "scp860" or "scp714")) || card
                    : (b is not ("misc" or "paper" or "oldpaper" or "adoc")) || card;
    }

    /// <summary>An item now held in the open container (or taken out of it).</summary>
    public void Remember(ItemNode n) => _stored[n.Data] = n;
    public void Forget(ItemNode n) => _stored.Remove(n.Data);

    /// <summary>Dragging an item onto a clipboard or wallet in the inventory (DrawGUI's combine).</summary>
    bool StoreIn(ItemNode sel, ItemNode box)
    {
        string b = sel.Data.TempName;
        bool clip = box.Data.TempName == "clipboard", bag = box.Data.TempName == "medbag", band = box.Data.TempName == ScpcbD.World.Guns.Bandolier;
        if (FitsContainer(sel, box) is not { } fits) return false;
        if (!fits) { Messages.Show(bag ? MedBagOnly : band ? "Only ammunition fits in the bandolier." : "You cannot combine these two items.", 70 * 5); return true; }
        for (int c = 0; c < box.Data.InvSlots; c++)
        {
            if (box.Data.SecondInv[c] != null) continue;
            box.Data.SecondInv[c] = sel.Data;
            _stored[sel.Data] = sel;
            box.Data.State = 1;
            box.Data.UseInvImg2 = false;
            for (int i = 0; i < Slots.Length; i++) if (Slots[i] == sel) { Slots[i] = null; PlayPickSound(sel); }
            Messages.Show(bag ? $"You put {The(sel)} into the medical bag." : band ? $"You slide the {sel.Data.Template.Name} into a pouch of the bandolier." : clip
                ? (b is "paper" or "oldpaper" or "adoc" ? "This document was added to the clipboard." : b == "badge" ? $"{sel.Data.Template.Name} was added to the clipboard." : $"The {sel.Data.Template.Name} was added to the clipboard.")
                : $"You put {sel.Data.Template.Name} into the wallet.", 70 * 5);
            Stored?.Invoke(this, sel, box);
            return true;
        }
        Messages.Show(bag ? "The medical bag is full." : band ? "Every pouch of the bandolier is full." : clip ? "The paperclip is not strong enough to hold any more items." : $"The {box.Data.Template.Name.ToLowerInvariant()} is full.", 70 * 5);
        return true;
    }

    /// <summary>Whether combining <paramref name="sel"/> with <paramref name="box"/> will put it in there (a co-op
    /// player's screen moves it at once rather than wait for the host).</summary>
    public bool WillStore(ItemNode sel, ItemNode box)
    {
        if (box.Data.TempName == StorageClip.Temp)
            return StorageClip.Accepts(sel.Data) && !StorageClip.Holds(box.Data, sel.Data.Name) && StorageClip.FreeSlot(box.Data) >= 0;
        if (box.Data.TempName is not ("clipboard" or "wallet" or "medbag" or "bandolier") || box.Data.InvSlots <= 0) return false;
        if (FitsContainer(sel, box) != true) return false;
        box.Data.EnsureSlots();
        for (int c = 0; c < box.Data.InvSlots; c++) if (box.Data.SecondInv[c] == null) return true;
        return false;
    }

    /// <summary>An item taken out of the open container and dropped in the world.</summary>
    /// <summary>The open wallet's EMPTY button: everything in it dropped on the floor. False when it held nothing.</summary>
    public bool EmptyOther()
    {
        if (OtherOpen == null) return false;
        var items = new List<ItemNode>();
        foreach (var it in OtherSlots) if (it != null) items.Add(it);
        foreach (var it in items) DropFromContainer(it);
        return items.Count > 0;
    }

    public void DropFromContainer(ItemNode item)
    {
        for (int i = 0; i < OtherSlots.Length; i++) if (OtherSlots[i] == item) OtherSlots[i] = null;
        _stored.Remove(item.Data);
        SyncContainer();
        DropItem(item);
    }

    // ---------------------------------------------------------------- exchange (SCP-030's three boxes)

    /// <summary>An exchange open beside the inventory: someone else's boxes (SCP-030 has three). Items in them stay
    /// hidden item nodes, like a clipboard's; whoever opened it gets OnClose when the inventory closes.</summary>
    public ItemNode?[]? TradeSlots { get; private set; }
    public string TradeTitle { get; private set; } = "";
    System.Action? _onTradeClose;

    public void OpenTrade(ItemNode?[] slots, string title, System.Action onClose)
    {
        if (OtherOpen != null) CloseContainer();
        TradeSlots = slots; TradeTitle = title; _onTradeClose = onClose;
        InvOpen = true;
        SelectedItem = null;
        ScpcbD.Core.Menus.Pause(this, true);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Input.WarpMouse(GetViewport().GetVisibleRect().Size / 2);
    }

    public void EndTrade()
    {
        if (TradeSlots == null) return;
        var cb = _onTradeClose;
        TradeSlots = null; _onTradeClose = null;
        cb?.Invoke();
    }

    public void ToggleInventory()
    {
        // a wallet opened during an exchange closes back to the exchange
        if (OtherOpen != null && TradeSlots != null) { CloseContainer(); InvOpen = true; SelectedItem = null; return; }
        if (OtherOpen != null) { CloseContainer(); InvOpen = true; }
        if (InvOpen && TradeSlots != null)
        {
            InvOpen = false; SelectedItem = null;
            ScpcbD.Core.Menus.Pause(this, false);
            Input.MouseMode = Input.MouseModeEnum.Captured;
            EndTrade();
            return;
        }
        InvOpen = !InvOpen;
        SelectedItem = null;
        ScpcbD.Core.Menus.Pause(this, InvOpen);
        Input.MouseMode = InvOpen ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        if (InvOpen) Input.WarpMouse(GetViewport().GetVisibleRect().Size / 2);
    }

    /// <summary>Close after a double-click "use" (the selected item stays selected).</summary>
    public void CloseForUse()
    {
        HandsBusyMs = Time.GetTicksMsec();
        EndTrade();
        InvOpen = false;
        ScpcbD.Core.Menus.Pause(this, false);
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public static string PickSfx(ItemTemplate t) => $"SFX\\Interact\\PickItem{t.Sound}.ogg";

    public void PlayPickSound(ItemNode item)
    {
        if (item.Data.Template.Sound == 66) return;
        // another player's (co-op): heard where they stand, and sent to them as their own (it used to play in 2D on the
        // host's speakers, as if the host had picked it up)
        if (!Player.IsLocal) { Sfx.Play3D(Player, PickSfx(item.Data.Template), 4f); return; }
        Sfx.Play2D(this, PickSfx(item.Data.Template));
    }

    // ---------------------------------------------------------------- PickItem

    /// <summary>Set by the event system: what touching SCP-1123 does.</summary>
    public static System.Action? Touch1123;
    /// <summary>Set by the event system: SCP-1499 put on (1/2) or taken off (0).</summary>
    public static System.Action<int>? Toggle1499;
    /// <summary>Set by the event system: SCP-513 rung (creates SCP-513-1 once).</summary>
    public static System.Action? Ring513;

    public void PickItem(ItemNode item)
    {
        if (item.TiedDown) return;   // strapped down (a joined player's own screen does not know it)
        int free = FreeSlot(); bool vestOnly = free >= 0 && NotInVest(item, free) != null; if (vestOnly) free = -1;   // (the pockets come first: only the vest has room)
        if (free < 0 && IntoWallet(item)) return;
        if (free < 0 && IntoStorageClip(item)) return;
        if (free < 0 && IntoClipboard(item)) return;
        if (free < 0 && IntoMedBag(item)) return;
        if (free < 0 && IntoBandolier(item)) return;
        if (vestOnly) { Messages.Show("Your pockets are full, and the medical bag is too big for the vest's.", 70 * 5); return; }
        if (free < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; }

        switch (item.Data.TempName)
        {
            case "1123":
                // Touching SCP-1123 outside its room kills; inside it starts the room1123 event.
                // CB never picks it up either way.
                Touch1123?.Invoke();
                return;
            case "veryfinevest":
                Messages.Show("The vest is too heavy to pick up.", 70 * 6);
                return;
            case "firstaid": case "finefirstaid": case "veryfinefirstaid": case "firstaid2":
                item.Data.State = 0;
                break;
            case "hazmatsuit": case "hazmatsuit2": case "hazmatsuit3":
                foreach (var s in Slots)
                {
                    if (s == null) continue;
                    if (s.Data.TempName.StartsWith("hazmatsuit")) { Messages.Show("You are not able to wear two hazmat suits at the same time.", 70 * 5); return; }
                    if (s.Data.TempName is "vest" or "finevest" or "armour143") { Messages.Show("You are not able to wear a vest and a hazmat suit at the same time.", 70 * 5); return; }
                }
                SelectedItem = item;
                break;
            case "vest": case "finevest": case "armour143":
                foreach (var s in Slots)
                {
                    if (s == null) continue;
                    if (s.Data.TempName is "vest" or "finevest" or "armour143") { Messages.Show("You are not able to wear two vests at the same time.", 70 * 5); return; }
                    if (s.Data.TempName.StartsWith("hazmatsuit")) { Messages.Show("You are not able to wear a vest and a hazmat suit at the same time.", 70 * 5); return; }
                }
                SelectedItem = item;
                break;
        }

        HandsBusyMs = Time.GetTicksMsec();
        PlayPickSound(item);
        switch (item.Data.TempName)
        {
            case "scp148": ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A148); break;
            case "scp513": ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A513); break;
            case "scp860": ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A860); break;
            case "key6": ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Omni); break;
            case "nav" or "navigator" when item.Data.Template.Name == "S-NAV Navigator Ultimate": ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.SNav); break;
        }
        item.Data.Picked = true;
        item.Data.Dropped = -1;
        item.Data.Template.Found = true;
        Slots[free] = item;
        item.Visible = false;
        if (StorageClip.IsDoc(item.Data)) DocumentTaken?.Invoke(item.Data);
    }

    /// <summary>Puts a document into a Storage Clipboard (one copy of each document, by name). From the inventory
    /// (combining) it comes out of its slot; picked up off the floor (fromSlot false) it goes straight in.</summary>
    public bool FileDocument(ItemNode doc, ItemNode box, bool fromSlot)
    {
        if (!StorageClip.Accepts(doc.Data)) { if (fromSlot) Messages.Show("That can't be filed in the storage clipboard.", 70 * 5); return false; }
        // one of each (user 2026-12-19: a message when the same type goes in again)
        if (StorageClip.Holds(box.Data, doc.Data.Name)) { if (fromSlot) Messages.Show($"{doc.Data.Name} is already in the storage clipboard.", 70 * 5); return false; }
        int c = StorageClip.FreeSlot(box.Data);
        if (c < 0) { if (fromSlot) Messages.Show("The storage clipboard is full.", 70 * 5); return false; }
        box.Data.SecondInv[c] = doc.Data;
        _stored[doc.Data] = doc;
        box.Data.State = 1;
        for (int i = 0; i < Slots.Length; i++) if (Slots[i] == doc) Slots[i] = null;
        if (SelectedItem == doc) SelectedItem = null;
        PlayPickSound(doc);
        doc.Data.Picked = true; doc.Data.Dropped = -1; doc.Data.Template.Found = true; doc.Visible = false;
        Messages.Show($"{doc.Data.Name} was filed in the storage clipboard ({StorageClip.Count(box.Data)} filed).", 70 * 5);
        if (StorageClip.IsDoc(doc.Data)) DocumentTaken?.Invoke(doc.Data);
        return true;
    }

    /// <summary>Pockets full: a document picked up is filed in a carried Storage Clipboard that doesn't have it yet.</summary>
    bool IntoStorageClip(ItemNode item)
    {
        if (!StorageClip.Accepts(item.Data)) return false;
        foreach (var s in Slots)
            if (s != null && s.Data.TempName == StorageClip.Temp && FileDocument(item, s, false)) return true;
        return false;
    }

    /// <summary>A document came into the player's hands (picked up, or filed straight into the storage clipboard):
    /// the every-document achievement counts these (GameRoot).</summary>
    public static event System.Action<ItemInstance>? DocumentTaken;
    public static void ClearDocumentTaken() => DocumentTaken = null;

    /// <summary>Pockets full: anything a wallet takes goes straight into a carried wallet with room - keycards (user
    /// 2026-12-13), and quarters, coins, Mastercards, playing cards, badges and tickets (user 2026-12-21): the same list
    /// as putting it in by hand (FitsContainer).</summary>
    bool IntoWallet(ItemNode item)
    {
        foreach (var w in Slots)
        {
            if (w == null || w.Data.TempName != "wallet" || w.Data.SecondInv == null) continue;
            if (FitsContainer(item, w) != true) continue;
            for (int c = 0; c < w.Data.InvSlots; c++)
            {
                if (w.Data.SecondInv[c] != null) continue;
                w.Data.SecondInv[c] = item.Data;
                _stored[item.Data] = item;
                w.Data.State = 1;
                w.Data.UseInvImg2 = false;
                PlayPickSound(item);
                if (item.Data.TempName == "key6") ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Omni);
                item.Data.Picked = true;
                item.Data.Dropped = -1;
                item.Data.Template.Found = true;
                item.Visible = false;
                Messages.Show($"Your hands are full: the {item.Data.Template.Name} went into the wallet.", 70 * 5);
                Stored?.Invoke(this, item, w); return true;
            }
        }
        return false;
    }

    /// <summary>A full inventory and a clipboard carried: a document picked up goes onto the clipboard (user 2026-12-19:
    /// "have documents automatically go to the clipboard if the inventory is full and they have a clipboard").</summary>
    bool IntoClipboard(ItemNode item) => item.Data.TempName is "paper" or "oldpaper" or "adoc"
        && IntoCarried(item, "clipboard", "Your hands are full: the document went onto the clipboard.");

    /// <summary>A full inventory and a medical bag with room: first aid kits and medical SCPs go into it (user 2026-12-19:
    /// "if the players inventory is full and they have a medical bag with free space automatically put medical items into
    /// the bag").</summary>
    bool IntoMedBag(ItemNode item)
    {
        if (!MedBagFits(item)) return false;
        if (item.Data.TempName is "firstaid" or "finefirstaid" or "veryfinefirstaid" or "firstaid2") item.Data.State = 0;   // as PickItem does
        return IntoCarried(item, "medbag", $"Your hands are full: {The(item)} went into the medical bag.");
    }

    /// <summary>A full inventory and a bandolier with a free pouch: ammunition goes into it (user 2026-12-21: "the same
    /// change that the wallet and clipboards have").</summary>
    bool IntoBandolier(ItemNode item) => ScpcbD.World.Guns.IsAmmo(item.Data.TempName)
        && IntoCarried(item, ScpcbD.World.Guns.Bandolier, $"Your hands are full: the {item.Data.Template.Name} went into the bandolier.");

    /// <summary>The picked-up item into the first carried container of this kind that takes it and has a free slot.</summary>
    bool IntoCarried(ItemNode item, string containerTemp, string msg)
    {
        foreach (var w in Slots)
        {
            if (w == null || w.Data.TempName != containerTemp || w.Data.SecondInv == null) continue;
            if (FitsContainer(item, w) != true) continue;
            for (int c = 0; c < w.Data.InvSlots; c++)
            {
                if (w.Data.SecondInv[c] != null) continue;
                w.Data.SecondInv[c] = item.Data;
                _stored[item.Data] = item;
                w.Data.State = 1;
                w.Data.UseInvImg2 = false;
                PlayPickSound(item);
                item.Data.Picked = true;
                item.Data.Dropped = -1;
                item.Data.Template.Found = true;
                item.Visible = false;
                Messages.Show(msg, 70 * 5);
                if (StorageClip.IsDoc(item.Data)) DocumentTaken?.Invoke(item.Data);
                return true;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- DropItem

    /// <summary>Every item the player drops (SCP-038 watches for one landing on its roots). CB's it\Dropped flag lasts a
    /// single tick and room970's event clears it every frame, so it can't be read once the item has fallen.</summary>
    public static event System.Action<ItemNode>? Dropped;
    /// <summary>Something was put into a storage item (SCP-101 bites): the inventory, the thing, the storage item.</summary>
    public static System.Action<Inventory, ItemNode, ItemNode>? Stored;
    /// <summary>A new game's annex starts with no listeners: the last game's modules (freed) stayed subscribed, and the
    /// first drop in a second game threw inside them, leaving the item stuck to the cursor (user 2026-12-13).</summary>
    public static void ClearDropped() => Dropped = null;

    public void DropItem(ItemNode item)
    {
        if (ScpcbD.Annex.Scp142.Afraid(Player)) { Messages.Show("You hold it out over the floor. Things that go down don't come back. Your hand closes again.", 70 * 5); return; }
        if (ScpcbD.Annex.Scp174.Clings(Player, item)) return;   // SCP-174 isn't so easily put down
        // each listener on its own: one failing must never stop the item leaving the hand
        if (Dropped != null)
            foreach (var d in Dropped.GetInvocationList())
                try { ((System.Action<ItemNode>)d)(item); }
                catch (System.Exception ex) { GD.PushError($"Inventory.Dropped listener {d.Method.DeclaringType?.Name}: {ex.Message}"); }
        PlayPickSound(item);
        var cam = Player.Camera;
        // PositionEntity at camera, RotateEntity(pitch, yaw+Rnd(-20,20)), MoveEntity(0,-0.1,0.1),
        // then RotateEntity(0, yaw+Rnd(-110,110)).
        float yaw = Player.Rotation.Y + Mathf.DegToRad((float)(Rng.NextDouble() * 40 - 20));
        var basis = Basis.FromEuler(new Vector3(cam.Rotation.X, yaw, 0), EulerOrder.Yxz);
        var pos = cam.GlobalPosition + basis * new Vector3(0, -0.1f, -0.1f) * Units.BlitzToMeters;
        item.GlobalPosition = pos;
        item.Rotation = new Vector3(0, Player.Rotation.Y + Mathf.DegToRad((float)(Rng.NextDouble() * 220 - 110)), 0);
        var b = pos / Units.BlitzToMeters;
        item.Data.X = b.X; item.Data.Y = b.Y; item.Data.Z = -b.Z;
        item.Data.Yaw = Mathf.RadToDeg(item.Rotation.Y);
        item.Data.DropSpeed = 0;
        item.Data.Picked = false;
        item.Data.Dropped = 1;
        item.Visible = true;
        item.Wake();
        for (int i = 0; i < Slots.Length; i++) if (Slots[i] == item) Slots[i] = null;
        switch (item.Data.TempName)
        {
            case "gasmask": case "supergasmask": case "gasmask3": Player.WearingGasMask = 0; break;
            case "hazmatsuit": case "hazmatsuit2": case "hazmatsuit3": Player.WearingHazmat = 0; break;
            case "gloves144": case "scp178": item.Data.State = 0; break;
            case "vest": case "finevest": case "armour143": StowVest(item); Player.WearingVest = 0; break;
            case "nvgoggles": if (Player.WearingNightVision == 1) Player.WearingNightVision = 0; break;
            case "supernv": if (Player.WearingNightVision == 2) Player.WearingNightVision = 0; break;
            case "finenvgoggles": if (Player.WearingNightVision == 3) Player.WearingNightVision = 0; break;
        }
    }

    /// <summary>Whether the item in a slot is currently worn (inventory outline).</summary>
    public bool IsWorn(ItemNode item) => item.Data.TempName switch
    {
        "gasmask" => Player.WearingGasMask == 1, "supergasmask" => Player.WearingGasMask == 2, "gasmask3" => Player.WearingGasMask == 3,
        "hazmatsuit" => Player.WearingHazmat == 1, "hazmatsuit2" => Player.WearingHazmat == 2, "hazmatsuit3" => Player.WearingHazmat == 3,
        "vest" => Player.WearingVest == 1, "finevest" => Player.WearingVest == 2, "armour143" => Player.Bladewood,
        "gloves144" or "scp178" => item.Data.State > 0, "scp714" => Player.Wearing714 == 1, "scp427" => Player.Scp427Using,
        "scp1499" => Player.Wearing1499 == 1, "super1499" => Player.Wearing1499 == 2,
        "nvgoggles" => Player.WearingNightVision == 1, "supernv" => Player.WearingNightVision == 2, "finenvgoggles" => Player.WearingNightVision == 3,
        _ => false,
    };

    // ---------------------------------------------------------------- selected item (in world)

    public enum SelectedView { None, CenterInvImage, Document, Progress, Navigator, Radio }

    /// <summary>What the HUD draws for the selected item while the inventory is closed.</summary>
    public SelectedView ViewForSelected()
    {
        if (SelectedItem == null || InvOpen) return SelectedView.None;
        switch (SelectedItem.Data.TempName)
        {
            case "key0": case "key1": case "key2": case "key3": case "key4": case "key5": case "key6":
            case "keyomni": case "scp860": case "hand": case "hand2": case "25ct": case "coin": case "smartwallet":
                return SelectedView.CenterInvImage;
            case "paper": case "ticket": case "badge": case "oldpaper": case "scp1025":
                return SelectedItem.Data.Template.ImgPath != "" ? SelectedView.Document : SelectedView.None;
            case "vest": case "finevest": case "armour143": case "hazmatsuit": case "hazmatsuit2": case "hazmatsuit3":
            case "firstaid": case "finefirstaid": case "firstaid2": case "scp1499": case "super1499":
                return SelectedView.Progress;
            case "nav":
                return SelectedView.Navigator;
            case "radio": case "18vradio": case "fineradio": case "veryfineradio":
                return SelectedView.Radio;
            default:
                return HeldIcons.Contains(SelectedItem.Data.TempName) && SelectedItem.Data.Template.InvImgPath != "" ? SelectedView.CenterInvImage : SelectedView.None;
        }
    }

    /// <summary>Annex items used the way a keycard is: using one takes it in hand and shows its picture, a click on the lock (or
    /// the soil, or the filler) uses it (user 2026-12-23: "all key items should be usable in the format as keycards").</summary>
    static readonly System.Collections.Generic.HashSet<string> HeldIcons = new()
    { "key068", "key087", "key095", "key115", "scp005", "scp004key", "seeds124", "fuel115", "premium115",
      "scp033", "bat", "18vbat", "killbat", "coarsebat" };   // (not SCP-133: its sheet is seen in the hand, and the picture covered what it was held up to)

    /// <summary>Whether CB's own code does something when this item is used (SCP-119 only ages usable things).</summary>
    public static bool CanUse(string temp) => Usable.Contains(temp);
    static readonly System.Collections.Generic.HashSet<string> Usable = new()
    {
        "key0", "key1", "key2", "key3", "key4", "key5", "key6", "smartwallet", "keyomni", "scp860", "hand", "hand2", "25ct",
        "paper", "ticket", "badge", "oldpaper", "vest", "finevest", "armour143", "hazmatsuit", "hazmatsuit2", "hazmatsuit3",
        "firstaid", "finefirstaid", "firstaid2", "veryfinefirstaid", "nav", "gasmask", "supergasmask", "gasmask3",
        "nvgoggles", "supernv", "finenvgoggles", "eyedrops", "fineeyedrops", "supereyedrops", "scp500",
        "radio", "18vradio", "fineradio", "veryfineradio",
        "cup", "scp513", "scp1499", "super1499",
        "scp714", "ring", "scp427", "scp1025", "syringe", "finesyringe", "veryfinesyringe",
        "cigarette", "420", "420s", "pill", "scp500death", "key", "coin",
    };

    /// <summary>Runs once when an item is double-clicked; an item with no use of its own says what it is.</summary>
    /// <summary>SCP annex item uses (src/Annex): return true when the item was handled.</summary>
    public static System.Func<Inventory, ItemNode, bool>? ExtraUse;
    /// <summary>Network co-op (the host): a cure-all used over a dead teammate revives them; true = handled.</summary>
    public static System.Func<Inventory, ItemNode, bool>? ReviveUse;
    /// <summary>Changes how item names read in the inventory (SCP-008 dementia garbles them).</summary>
    public static System.Func<string, string>? NameFilter;
    /// <summary>SCP-500 was swallowed (annex conditions it cures).</summary>
    public static System.Action? On500;

    /// <summary>Test (--annex-useaudit): the items that have no use of their own.</summary>
    public static System.Collections.Generic.HashSet<string>? NoUse;

    public void OnUsed()
    {
        HandsBusyMs = Time.GetTicksMsec();
        if (SelectedItem == null) return;
        { var sel = SelectedItem; if (PlayerGate.Stop("item", () => { SelectedItem = sel; OnUsed(); })) { SelectedItem = null; return; } }   // SCP-078
        // the annex first: a room may take any item (044's open breech swallows a wallet, a P90 or a magazine as well)
        if (ReviveUse?.Invoke(this, SelectedItem) == true) { SelectedItem = null; return; }
        if (ExtraUse?.Invoke(this, SelectedItem) == true) return;
        if (SelectedItem == null) return;
        if (SelectedItem.Data.TempName == "smartwallet")
        {
            if (SmartCard(SelectedItem.Data) == null) { Messages.Show("The smart wallet has no keycard to read. Combine a keycard with it.", 70 * 5); SelectedItem = null; }
            return;   // held like a keycard, for the next reader
        }
        if (IsBox(SelectedItem.Data)) { var c = SelectedItem; OpenContainer(c); return; }
        if (ScpcbD.World.Guns.IsGun(SelectedItem.Data.TempName) || SelectedItem.Data.TempName == ScpcbD.Annex.Scp127.Temp) return; // held in both hands: see PlayerGun
        if (ScpcbD.World.Guns.IsMag(SelectedItem.Data.TempName))
        {
            Messages.Show($"A P90 magazine, {SelectedItem.Data.State:0} rounds. Hold a P90 and press R to load it.", 70 * 4);
            SelectedItem = null; return;
        }
        if (Usable.Contains(SelectedItem.Data.TempName)) return;
        NoUse?.Add(SelectedItem.Data.TempName == "misc" ? SelectedItem.Data.Name : SelectedItem.Data.TempName);
        Messages.Show(ScpcbD.Annex.AnnexItemLooks.Of(SelectedItem.Data), 70 * 5);
        if (!ScpcbD.Annex.AnnexItemLooks.Held(SelectedItem.Data.TempName)) SelectedItem = null;   // things that are used from the hand stay in it
    }

    /// <summary>CanUseItem(canUseWithHazmat, canUseWithGasMask, canUseWithEyewear). The eyewear
    /// branch only shows its message; CB never returns False there.</summary>
    bool CanUseItem(bool withHazmat, bool withGasMask, bool withEyewear)
    {
        var p = Player;
        if (!withHazmat && p.WearingHazmat > 0) { Messages.Show("You can't use that item while wearing a hazmat suit.", 70 * 5); return false; }
        if (!withGasMask && p.WearingGasMask > 0) { Messages.Show("You can't use that item while wearing a gas mask.", 70 * 5); return false; }
        if (!withEyewear && p.WearingNightVision > 0) Messages.Show("You can't use that item while wearing headgear.", 70 * 5);
        return true;
    }

    /// <summary>Dropping the selected item onto another slot (DrawGUI's combine block): batteries
    /// into navigators, radios and night vision goggles.</summary>
    /// <summary>SCP annex combinations (e.g. a battery into SCP-010-1): return true when handled.</summary>
    public static System.Func<Inventory, ItemNode, ItemNode, bool>? ExtraCombine;

    public void Combine(ItemNode sel, ItemNode target)
    {
        if (ExtraCombine?.Invoke(this, sel, target) == true) return;
        if (target.Data.TempName is "clipboard" or "wallet" or "medbag" or "bandolier" && target.Data.InvSlots > 0 && StoreIn(sel, target)) return;
        if (target.Data.TempName == "smartwallet") { LoadSmart(sel, target); return; }
        if (target.Data.TempName == StorageClip.Temp) { FileDocument(sel, target, true); return; }
        string msg = "You cannot combine these two items.";
        string tn = target.Data.TempName, name = target.Data.Template.Name;
        void Swap(float state, string m) { PlayPickSound(sel); RemoveItem(sel); target.Data.State = state; msg = m; }
        switch (sel.Data.TempName)
        {
            case "battery": case "bat":
                if (name is "S-NAV Navigator" or "S-NAV 300 Navigator" or "S-NAV 310 Navigator") Swap(100, "You replaced the navigator's battery.");
                else if (name == "S-NAV Navigator Ultimate") msg = "There seems to be no place for batteries in this navigator.";
                else if (name is "Radio Transceiver" or "O5 Radio")
                {
                    if (tn is "fineradio" or "veryfineradio") msg = "There seems to be no place for batteries in this radio.";
                    else if (tn == "18vradio") msg = "The battery does not fit inside this radio.";
                    else Swap(100, "You replaced the radio's battery.");
                }
                else if (name == "Night Vision Goggles")
                {
                    if (tn is "nvgoggles" or "supernv") Swap(1000, "You replaced the goggles' battery.");
                    else msg = "There seems to be no place for batteries in these night vision goggles.";
                }
                break;
            case "18vbat":
                if (name is "S-NAV Navigator" or "S-NAV 300 Navigator" or "S-NAV 310 Navigator") msg = "The battery does not fit inside this navigator.";
                else if (name == "S-NAV Navigator Ultimate") msg = "There seems to be no place for batteries in this navigator.";
                else if (name is "Radio Transceiver" or "O5 Radio")
                {
                    if (tn is "fineradio" or "veryfineradio") msg = "There seems to be no place for batteries in this radio.";
                    else if (tn == "18vradio") Swap(100, "You replaced the radio's battery.");
                    else return; // CB says nothing for a plain radio
                }
                break;
        }
        Messages.Show(msg, 70 * 5);
    }

    /// <summary>A keycard combined with the Smart Wallet becomes its clearance; the card it read before comes back
    /// out into the new card's pocket (user 2026-12-14).</summary>
    void LoadSmart(ItemNode sel, ItemNode w)
    {
        if (!IsCard(sel.Data)) { Messages.Show("The smart wallet only reads keycards.", 70 * 5); return; }
        int slot = System.Array.IndexOf(Slots, sel);
        var old = w.Data.SecondInv[0];
        w.Data.SecondInv[0] = sel.Data;
        _stored[sel.Data] = sel;
        if (slot >= 0) Slots[slot] = null;
        sel.Data.Picked = true; sel.Visible = false;
        if (old != null && NodeFor(old) is { } on)
        {
            _stored.Remove(old);
            if (slot >= 0) PutInSlot(on, slot);
            else { int f = FreeSlot(); if (f >= 0) PutInSlot(on, f); else DropItem(on); }
        }
        PlayPickSound(sel);
        int lv = CardLevel(sel.Data);
        Messages.Show($"The smart wallet copies the {sel.Data.Template.Name}" + (old != null ? $" and gives back the {old.Template.Name}." : ".")
            + $" Clearance: {(lv == 6 ? "Omni" : "Level " + lv)}.", 70 * 5);
    }

    /// <summary>Inventory(i) = it : it\Picked = True (an item created straight into a slot).</summary>
    public void PutInSlot(ItemNode item, int i)
    {
        Slots[i] = item;
        item.Data.Picked = true;
        item.Visible = false;
    }

    public void RemoveItem(ItemNode item)
    {
        if (IsVest(item.Data.TempName)) SpillVest(item);
        for (int i = 0; i < Slots.Length; i++) if (Slots[i] == item) Slots[i] = null;
        // used up out of a container (a first aid kit taken from the medical bag): gone from its pocket too
        foreach (var c in Slots)
            if (c != null && c.Data.InvSlots > 0)
                for (int k = 0; k < c.Data.SecondInv.Length; k++) if (c.Data.SecondInv[k] == item.Data) c.Data.SecondInv[k] = null;
        for (int k = 0; k < OtherSlots.Length; k++) if (OtherSlots[k] == item) OtherSlots[k] = null;
        _stored.Remove(item.Data);
        if (SelectedItem == item) SelectedItem = null;
        WorldItems.Remove(item);
        item.QueueFree();
    }

    /// <summary>The in-world part of DrawGUI's SelectedItem block, one tick at a time.</summary>
    void UpdateSelectedItem()
    {
        var it = SelectedItem;
        if (it == null || InvOpen) return;
        var p = Player;
        string tn = it.Data.TempName;
        switch (tn)
        {
            case "gasmask": case "supergasmask": case "gasmask3":
                if (p.WearingHazmat == 0)
                {
                    if (p.WearingGasMask > 0) Messages.Show("You removed the gas mask.", 70 * 5);
                    else
                    {
                        Messages.Show(tn == "supergasmask" ? "You put on the gas mask and you can breathe easier." : "You put on the gas mask.", 70 * 5);
                        p.WearingNightVision = 0;
                    }
                    int v = tn == "gasmask3" ? 3 : tn == "supergasmask" ? 2 : 1;
                    p.WearingGasMask = p.WearingGasMask == 0 ? v : 0;
                }
                else Messages.Show("You need to take off the hazmat suit in order to put on the gas mask.", 70 * 5);
                SelectedItem = null;
                break;

            case "scp513":
                Sfx.Play2D(p, @"SFX\SCP\513\Bell1.ogg");
                Ring513?.Invoke();
                SelectedItem = null;
                break;

            case "scp1499": case "super1499":
                if (p.WearingHazmat > 0)
                {
                    Messages.Show("You are not able to wear SCP-1499 and a hazmat suit at the same time.", 70 * 5);
                    SelectedItem = null;
                    break;
                }
                // putting it on or off takes a moment (CB fills a bar to 100)
                p.CurrSpeed = Units.CurveValue(0, p.CurrSpeed, 5);
                it.Data.State = Mathf.Min(it.Data.State + 1, 100);
                if (it.Data.State >= 100)
                {
                    PlayPickSound(it);
                    if (p.Wearing1499 > 0) { p.Wearing1499 = 0; Toggle1499?.Invoke(0); }
                    else { p.Wearing1499 = tn == "scp1499" ? 1 : 2; Toggle1499?.Invoke(p.Wearing1499); ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A1499); }
                    it.Data.State = 0;
                    SelectedItem = null;
                }
                break;

            case "nvgoggles": case "supernv": case "finenvgoggles":
                {
                    int v = tn == "supernv" ? 2 : tn == "finenvgoggles" ? 3 : 1;
                    if (p.WearingHazmat == 0)
                    {
                        if (p.WearingNightVision == v) Messages.Show("You removed the goggles.", 70 * 5);
                        else { Messages.Show("You put on the goggles.", 70 * 5); p.WearingGasMask = 0; p.WearingNightVision = 0; }
                        p.WearingNightVision = p.WearingNightVision == v ? 0 : v;
                    }
                    else Messages.Show("You need to take off the hazmat suit in order to put on the goggles.", 70 * 5);
                    SelectedItem = null;
                    break;
                }

            case "vest": case "finevest": case "armour143":
                p.CurrSpeed = Units.CurveValue(0, p.CurrSpeed, 5f);
                it.Data.State = Mathf.Min(it.Data.State + 1f / (2f + (tn == "finevest" ? 0.5f : 0f)), 100);
                if (it.Data.State >= 100)
                {
                    if (p.WearingVest > 0) { Messages.Show(p.Bladewood ? "You unlace the armour." : "You removed the vest.", 70 * 5); DropItem(it); }
                    else
                    {
                        Messages.Show(tn == "armour143" ? "Plates of grey wood, laced in red. You buckle it on and wait for the weight. There isn't any." : tn == "vest" ? "You put on the vest and feel slightly encumbered." : "You put on the vest and feel heavily encumbered.", 70 * 5);
                        p.WearingVest = tn == "vest" ? 1 : tn == "armour143" ? PlayerController.BladewoodVest : 2;
                        UnstowVest(it);
                        PlayPickSound(it);
                    }
                    it.Data.State = 0;
                    SelectedItem = null;
                }
                break;

            case "hazmatsuit": case "hazmatsuit2": case "hazmatsuit3":
                if (p.WearingVest != 0) break;
                p.CurrSpeed = Units.CurveValue(0, p.CurrSpeed, 5f);
                it.Data.State = Mathf.Min(it.Data.State + 1f / 4f, 100);
                if (it.Data.State >= 100)
                {
                    if (p.WearingHazmat > 0) { Messages.Show("You removed the hazmat suit.", 70 * 5); p.WearingHazmat = 0; DropItem(it); }
                    else
                    {
                        p.WearingHazmat = tn == "hazmatsuit" ? 1 : tn == "hazmatsuit2" ? 2 : 3;
                        PlayPickSound(it);
                        Messages.Show("You put on the hazmat suit.", 70 * 5);
                        p.WearingGasMask = 0; p.WearingNightVision = 0;
                    }
                    it.Data.State = 0;
                    SelectedItem = null;
                }
                break;

            case "firstaid": case "finefirstaid": case "firstaid2":
                if (p.Bloodloss == 0 && p.Injuries == 0)
                {
                    Messages.Show("You do not need to use a first aid kit right now.", 70 * 5);
                    SelectedItem = null;
                    break;
                }
                if (p.NoMedicine) { Messages.Show("The bandage won't stick, and the needle won't go in. There's nothing under there that needs it.", 70 * 6); SelectedItem = null; break; }   // SCP-150
                if (!CanUseItem(false, true, true)) { SelectedItem = null; break; }
                p.CurrSpeed = Units.CurveValue(0, p.CurrSpeed, 5f);
                p.Crouch = true;
                it.Data.State = Mathf.Min(it.Data.State + 1f / 5f, 100);
                if (it.Data.State >= 100) { FinishFirstAid(it); }
                break;

            case "veryfinefirstaid":
                if (CanUseItem(false, false, true))
                {
                    switch (Rng.Next(1, 6))
                    {
                        case 1: p.Injuries = 3.5f; Messages.Show("You started bleeding heavily.", 70 * 7); break;
                        case 2: p.Injuries = 0; p.Bloodloss = 0; Messages.Show("Your wounds are healing up rapidly.", 70 * 7); break;
                        case 3: p.Injuries = Mathf.Max(0, p.Injuries - Rnd(0.5f, 3.5f)); p.Bloodloss = Mathf.Max(0, p.Bloodloss - Rnd(10, 100)); Messages.Show("You feel much better.", 70 * 7); break;
                        case 4: p.Bloodloss = 0; Messages.Show("You feel nauseated.", 70 * 7); break;
                        case 5: p.BlinkTimer = -10; p.Injuries = 2.5f; Messages.Show("You started bleeding heavily.", 70 * 7); break; // (pocket dimension teleport not ported)
                    }
                    RemoveItem(it);
                }
                else SelectedItem = null;
                break;

            case "cup":
                if (CanUseItem(false, false, true))
                {
                    if (Drinks.Drink(p, it.Data.Name, it.Data.State))
                    {
                        // the cup becomes an Empty Cup in the same slot
                        if (ScpcbD.Sim.Items.ItemTemplates.Find("Empty Cup", "emptycup") is { } et) { it.Data.Template = et; it.Data.Name = et.Name; }
                        if (it.Model.GetNodeOrNull<Node3D>("Liquid") is { } liq) liq.Visible = false;
                    }
                    SelectedItem = null;
                }
                else SelectedItem = null;
                break;

            case "scp714":
                if (p.Wearing714 == 1) { Messages.Show("You removed the ring.", 70 * 5); p.Wearing714 = 0; }
                else { Messages.Show("You put on the ring.", 70 * 5); p.Wearing714 = 1; ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A714); }
                SelectedItem = null;
                break;
            case "ring":
                if (p.Wearing714 == 2) { Messages.Show("You removed the ring.", 70 * 5); p.Wearing714 = 0; }
                else { Messages.Show("You put on the ring.", 70 * 5); p.Wearing714 = 2; }
                SelectedItem = null;
                break;
            case "scp427":
                if (p.Scp427Using) { Messages.Show("You closed the locket.", 70 * 5); p.Scp427Using = false; }
                else { Messages.Show("You opened the locket.", 70 * 5); p.Scp427Using = true; ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A427); }
                SelectedItem = null;
                break;
            case "scp1025":
                ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A1025);
                // one of six pages, chosen the first time the book is read
                if (it.Data.Template.ImgPath == "")
                {
                    it.Data.State = Rng.Next(0, 6);
                    it.Data.Template.ImgPath = $@"GFX\items\1025\1025_{(int)it.Data.State}.jpg";
                }
                if (p.Wearing714 == 0) p.Scp1025State[(int)it.Data.State] = Mathf.Max(1, p.Scp1025State[(int)it.Data.State]);
                break;
            case "syringe":
                if (CanUseItem(false, true, true))
                {
                    p.HealTimer = 30; p.StaminaEffect = 0.5f; p.StaminaEffectTimer = 20;
                    Messages.Show("You injected yourself with the syringe and feel a slight adrenaline rush.", 70 * 8);
                    RemoveItem(it);
                }
                else SelectedItem = null;
                break;
            case "finesyringe":
                if (CanUseItem(false, true, true))
                {
                    p.HealTimer = Rnd(20, 40); p.StaminaEffect = Rnd(0.5f, 0.8f); p.StaminaEffectTimer = Rnd(20, 30);
                    Messages.Show("You injected yourself with the syringe and feel an adrenaline rush.", 70 * 8);
                    RemoveItem(it);
                }
                else SelectedItem = null;
                break;
            case "veryfinesyringe":
                if (CanUseItem(false, true, true))
                {
                    switch (Rng.Next(1, 4))
                    {
                        case 1:
                            p.HealTimer = Rnd(40, 60); p.StaminaEffect = 0.1f; p.StaminaEffectTimer = 30;
                            Messages.Show("You injected yourself with the syringe and feel a huge adrenaline rush.", 70 * 8); break;
                        case 2:
                            p.SuperMan = true;
                            Messages.Show("You injected yourself with the syringe and feel a humongous adrenaline rush.", 70 * 8); break;
                        default:
                            Drinks.VomitTimer = 30;
                            Messages.Show("You injected yourself with the syringe and feel a pain in your stomach.", 70 * 8); break;
                    }
                    RemoveItem(it);
                }
                else SelectedItem = null;
                break;
            case "key":
                // SCP-1162's Lost Key (CB Case "key"): a memory, once
                if (it.Data.State == 0)
                {
                    Sfx.Play2D(Player, $"SFX\\SCP\\1162\\NostalgiaCancer{Rng.Next(6, 11)}.ogg");
                    Messages.Show("\"Isn't this the key to that old shack? The one where I... No, it can't be.\"", 70 * 10);
                }
                it.Data.State = 1;
                SelectedItem = null;
                break;
            case "coin":
                // SCP-1162's coin (CB Case "coin"): a memory the first time, then it's just held up to look at
                if (it.Data.State == 0) Sfx.Play2D(Player, $"SFX\\SCP\\1162\\NostalgiaCancer{Rng.Next(1, 6)}.ogg");
                it.Data.State = 1;
                break;
            case "cigarette":
                if (CanUseItem(false, false, true))
                {
                    if (it.Data.State == 0)
                    {
                        bool gone = false;
                        string msg = Rng.Next(1, 7) switch
                        {
                            1 => "\"I don't have anything to light it with. Umm, what about that... Nevermind.\"",
                            2 => "You are unable to get lit.",
                            3 => (gone = true) ? "\"I quit that a long time ago.\"" : "",
                            4 => "\"Even if I wanted one, I have nothing to light it with.\"",
                            5 => "\"Could really go for one now... Wish I had a lighter.\"",
                            _ => (gone = true) ? "\"Don't plan on starting, even at a time like this.\"" : "",
                        };
                        Messages.Show(msg, 70 * 5);
                        it.Data.State = 1;
                        if (gone) { RemoveItem(it); break; }
                    }
                    else Messages.Show("You are unable to get lit.", 70 * 5);
                }
                SelectedItem = null;
                break;
            case "420":
                if (CanUseItem(false, false, true))
                {
                    if (p.Wearing714 == 1) Messages.Show("\"DUDE WTF THIS SHIT DOESN'T EVEN WORK\"", 70 * 5);
                    else
                    {
                        Messages.Show("\"MAN DATS SUM GOOD ASS SHIT\"", 70 * 5);
                        p.Injuries = Mathf.Max(p.Injuries - 0.5f, 0);
                        Drinks.BlurTimer = 500;
                        ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A420);
                        Sfx.Play2D(p, @"SFX\Music\420J.ogg");
                    }
                    RemoveItem(it);
                }
                else SelectedItem = null;
                break;
            case "420s":
                if (CanUseItem(false, false, true))
                {
                    if (p.Wearing714 == 1) Messages.Show("\"DUDE WTF THIS SHIT DOESN'T EVEN WORK\"", 70 * 6);
                    else
                    {
                        Messages.Show("\"UH WHERE... WHAT WAS I DOING AGAIN... MAN I NEED TO TAKE A NAP...\"", 70 * 6);
                        p.Kill("Subject D-9341 found in a comatose state in [DATA REDACTED]. The subject was holding what appears to be a cigarette while smiling widely. Chemical analysis of the cigarette has been inconclusive, although it seems to contain a high concentration of an unidentified chemical whose molecular structure is remarkably similar to that of tetrahydrocannabinol.");
                    }
                    RemoveItem(it);
                }
                else SelectedItem = null;
                break;
            case "pill":
                if (CanUseItem(false, false, true)) { Messages.Show("You swallowed the pill.", 70 * 7); RemoveItem(it); }
                SelectedItem = null;
                break;
            case "scp500death":
                if (CanUseItem(false, false, true))
                {
                    Messages.Show("You swallowed the pill.", 70 * 7);
                    if (p.Scp427Timer < 70 * 360) p.Scp427Timer = 70 * 360;
                    RemoveItem(it);
                }
                SelectedItem = null;
                break;

            case "eyedrops":
                if (CanUseItem(false, false, false)) { if (p.Wearing714 == 1) { RemoveItem(it); break; } p.BlinkEffect = 0.6f; p.BlinkEffectTimer = Rng.Next(20, 31); RemoveItem(it); } else SelectedItem = null;
                break;
            case "fineeyedrops":
                if (CanUseItem(false, false, false)) { if (p.Wearing714 == 1) { RemoveItem(it); break; } p.BlinkEffect = 0.4f; p.BlinkEffectTimer = Rng.Next(30, 41); p.Bloodloss = Mathf.Max(p.Bloodloss - 1, 0); RemoveItem(it); } else SelectedItem = null;
                break;
            case "supereyedrops":
                if (CanUseItem(false, false, false)) { if (p.Wearing714 == 1) { RemoveItem(it); break; } p.BlinkEffect = 0f; p.BlinkEffectTimer = 60; RemoveItem(it); } else SelectedItem = null;
                break;

            case "scp500":
                if (CanUseItem(false, false, true))
                {
                    On500?.Invoke();
                    ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A500);
                    bool hurt = p.Injuries > 0.1f || p.Bloodloss > 1 || p.Infect > 0 || p.Deaf;
                    // a cure-all (user 2026-12-12): every wound and every affliction, the annex's included
                    ScpcbD.Annex.AnnexEffects.CureAll(p);
                    Messages.Show(hurt ? "You swallowed the pill. The pain drains out of you; every wound closes and the sickness lifts." : "You swallowed the pill.", 70 * 7);
                    RemoveItem(it);
                }
                else SelectedItem = null;
                break;

            case "nav":
                // the Ultimate has no battery at all (user 2026-12-14: it never runs out), however it was made
                if (it.Data.Template.Name == "S-NAV Navigator Ultimate") { it.Data.State = 101; break; }
                if (it.Data.State <= 100) it.Data.State = Mathf.Max(0, it.Data.State - 0.005f);
                break;
        }
    }

    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    void FinishFirstAid(ItemNode it)
    {
        var p = Player;
        string tn = it.Data.TempName; ScpcbD.Annex.AnnexEffects.Bandage();
        string msg;
        if (tn == "finefirstaid")
        {
            p.Bloodloss = 0;
            p.Injuries = Mathf.Max(0, p.Injuries - 2f);
            msg = p.Injuries == 0 ? "You bandaged the wounds and took a painkiller. You feel fine."
                : p.Injuries > 1f ? "You bandaged the wounds and took a painkiller, but you were not able to stop the bleeding."
                : "You bandaged the wounds and took a painkiller, but you still feel sore.";
        }
        else
        {
            p.Bloodloss = Mathf.Max(0, p.Bloodloss - Rng.Next(10, 21));
            if (p.Injuries >= 2.5f) { msg = "The wounds were way too severe to staunch the bleeding completely."; p.Injuries = Mathf.Max(2.5f, p.Injuries - Rnd(0.3f, 0.7f)); }
            else if (p.Injuries > 1f)
            {
                p.Injuries = Mathf.Max(0.5f, p.Injuries - Rnd(0.5f, 1f));
                msg = p.Injuries > 1f ? "You bandaged the wounds but were unable to staunch the bleeding completely." : "You managed to stop the bleeding.";
            }
            else
            {
                msg = p.Injuries > 0.5f ? "You took a painkiller, easing the pain slightly." : "You took a painkiller, but it still hurts to walk.";
                p.Injuries = 0.5f;
            }
            if (tn == "firstaid2")
                switch (Rng.Next(1, 7))
                {
                    case 4: p.BlinkEffect = 0.6f; p.BlinkEffectTimer = Rng.Next(20, 31); break;
                    case 5: p.Bloodloss = 0; p.Injuries = 0; msg = "You bandaged the wounds. The bleeding stopped completely and you feel fine."; break;
                    case 6: msg = "You bandaged the wounds and blood started pouring heavily through the bandages."; p.Injuries = 3.5f; break;
                    case 3: msg = "You feel nauseated."; break;
                    // 1 (SuperMan) and 2 (inverted mouse) not ported yet
                }
        }
        Messages.Show(msg, 70 * 5);
        RemoveItem(it);
    }
    /// <summary>Keycard level of the selected item for UseDoor: 1-6, -1 for anything else, 0 for none.</summary>
    public int SelectedKeyLevel() => SelectedItem == null ? 0 : KeyLevelOf(SelectedItem);
    /// <summary>Keycard level of any item (1-6, -1 for non-cards): SCP-005 and an Omni-set smart wallet count as 6.</summary>
    public int KeyLevelOf(ItemNode item)
    {
        var SelectedItem = item;
        return SelectedItem.Data.TempName switch
        {
            "key0" => 0, "key1" => 1, "key2" => 2, "key3" => 3, "key4" => 4, "key5" => 5, "key6" => 6,
            "scp005" => 6, // SCP-005 opens any keycard lock (annex)
            "smartwallet" => SmartCard(SelectedItem.Data) is { } c ? CardLevel(c) : -1,
            _ => -1,
        };
    }
}
