using System.Collections.Generic;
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

    public readonly ItemNode?[] Slots = new ItemNode?[MaxItemAmount];
    public ItemNode? SelectedItem;
    public bool InvOpen { get; private set; }
    public ItemNode? ClosestItem { get; private set; }

    static readonly System.Random Rng = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        // MovePlayer: a heavy (fine) vest anywhere in the inventory caps stamina at 60.
        Player.StaminaCap = () => System.Array.Exists(Slots, s => s?.Data.TempName == "finevest") ? 60f : 100f;
    }

    // ---------------------------------------------------------------- UpdateItems: ClosestItem

    public override void _PhysicsProcess(double delta)
    {
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Inventory", __t);
    }

    void PhysicsBody(double delta)
{
        if (GetTree().Paused) return;
        UpdateSelectedItem();
        ClosestItem = null;
        var cam = Player.Camera;
        float best = float.MaxValue, k = Units.BlitzToMeters;
        var space = Player.GetWorld3D().DirectSpaceState;
        foreach (var it in WorldItems)
        {
            if (it.Data.Picked) continue;
            float dist = cam.GlobalPosition.DistanceTo(it.GlobalPosition) / k;
            if (dist >= 1.2f || dist >= best) continue;
            if (!cam.IsPositionInFrustum(it.GlobalPosition)) continue; // EntityInView
            // EntityVisible: nothing on the map layer between camera and item.
            // (aimed a little above the item: its origin lies on the surface it rests on, where CB's
            // collider sphere sits a radius higher, so a paper on a desk isn't hidden by the desk)
            var target = it.GlobalPosition + new Vector3(0, 0.03f * k, 0);
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(cam.GlobalPosition, target, ItemNode.MapMask));
            if (hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(target) > 0.25f * k) continue; // collision hulls stand proud of the visible desks
            best = dist;
            ClosestItem = it;
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("inventory") && (InvOpen || !GetTree().Paused)) { ToggleInventory(); GetViewport().SetInputAsHandled(); return; }
        if (InvOpen || GetTree().Paused) return;
        if (e is InputEventMouseButton { Pressed: true } mb && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            if (mb.ButtonIndex == MouseButton.Left && ClosestItem != null) PickItem(ClosestItem); // MouseHit1
            else if (mb.ButtonIndex == MouseButton.Right && SelectedItem != null) SelectedItem = null; // MouseHit2
        }
    }

    // ---------------------------------------------------------------- open / close

    public void ToggleInventory()
    {
        InvOpen = !InvOpen;
        SelectedItem = null;
        GetTree().Paused = InvOpen;
        Input.MouseMode = InvOpen ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
        if (InvOpen) Input.WarpMouse(GetViewport().GetVisibleRect().Size / 2);
    }

    /// <summary>Close after a double-click "use" (the selected item stays selected).</summary>
    public void CloseForUse()
    {
        InvOpen = false;
        GetTree().Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    public static string PickSfx(ItemTemplate t) => $"SFX\\Interact\\PickItem{t.Sound}.ogg";

    public void PlayPickSound(ItemNode item)
    {
        if (item.Data.Template.Sound != 66) Sfx.Play2D(this, PickSfx(item.Data.Template));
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
        int free = System.Array.IndexOf(Slots, null);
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
                    if (s.Data.TempName is "vest" or "finevest") { Messages.Show("You are not able to wear a vest and a hazmat suit at the same time.", 70 * 5); return; }
                }
                SelectedItem = item;
                break;
            case "vest": case "finevest":
                foreach (var s in Slots)
                {
                    if (s == null) continue;
                    if (s.Data.TempName is "vest" or "finevest") { Messages.Show("You are not able to wear two vests at the same time.", 70 * 5); return; }
                    if (s.Data.TempName.StartsWith("hazmatsuit")) { Messages.Show("You are not able to wear a vest and a hazmat suit at the same time.", 70 * 5); return; }
                }
                SelectedItem = item;
                break;
        }

        PlayPickSound(item);
        item.Data.Picked = true;
        item.Data.Dropped = -1;
        item.Data.Template.Found = true;
        Slots[free] = item;
        item.Visible = false;
    }

    // ---------------------------------------------------------------- DropItem

    public void DropItem(ItemNode item)
    {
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
            case "vest": case "finevest": Player.WearingVest = 0; break;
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
        "vest" => Player.WearingVest == 1, "finevest" => Player.WearingVest == 2,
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
            case "key1": case "key2": case "key3": case "key4": case "key5": case "key6":
            case "keyomni": case "scp860": case "hand": case "hand2": case "25ct":
                return SelectedView.CenterInvImage;
            case "paper": case "ticket": case "badge": case "oldpaper":
                return SelectedItem.Data.Template.ImgPath != "" ? SelectedView.Document : SelectedView.None;
            case "vest": case "finevest": case "hazmatsuit": case "hazmatsuit2": case "hazmatsuit3":
            case "firstaid": case "finefirstaid": case "firstaid2":
                return SelectedView.Progress;
            case "nav":
                return SelectedView.Navigator;
            case "radio": case "18vradio": case "fineradio": case "veryfineradio":
                return SelectedView.Radio;
            default:
                return SelectedView.None;
        }
    }

    static readonly System.Collections.Generic.HashSet<string> Usable = new()
    {
        "key1", "key2", "key3", "key4", "key5", "key6", "keyomni", "scp860", "hand", "hand2", "25ct",
        "paper", "ticket", "badge", "oldpaper", "vest", "finevest", "hazmatsuit", "hazmatsuit2", "hazmatsuit3",
        "firstaid", "finefirstaid", "firstaid2", "veryfinefirstaid", "nav", "gasmask", "supergasmask", "gasmask3",
        "nvgoggles", "supernv", "finenvgoggles", "eyedrops", "fineeyedrops", "supereyedrops", "scp500",
        "radio", "18vradio", "fineradio", "veryfineradio",
    };

    /// <summary>Runs once when an item is double-clicked; items whose use isn't ported yet say so.</summary>
    public void OnUsed()
    {
        if (SelectedItem == null) return;
        if (Usable.Contains(SelectedItem.Data.TempName)) return;
        Messages.Show($"(Using \"{SelectedItem.Data.Name}\" isn't ported yet.)", 70 * 4);
        SelectedItem = null;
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
    public void Combine(ItemNode sel, ItemNode target)
    {
        string msg = "You cannot combine these two items.";
        string tn = target.Data.TempName, name = target.Data.Template.Name;
        void Swap(float state, string m) { PlayPickSound(sel); RemoveItem(sel); target.Data.State = state; msg = m; }
        switch (sel.Data.TempName)
        {
            case "battery": case "bat":
                if (name is "S-NAV Navigator" or "S-NAV 300 Navigator" or "S-NAV 310 Navigator") Swap(100, "You replaced the navigator's battery.");
                else if (name == "S-NAV Navigator Ultimate") msg = "There seems to be no place for batteries in this navigator.";
                else if (name == "Radio Transceiver")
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
                else if (name == "Radio Transceiver")
                {
                    if (tn is "fineradio" or "veryfineradio") msg = "There seems to be no place for batteries in this radio.";
                    else if (tn == "18vradio") Swap(100, "You replaced the radio's battery.");
                    else return; // CB says nothing for a plain radio
                }
                break;
        }
        Messages.Show(msg, 70 * 5);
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
        for (int i = 0; i < Slots.Length; i++) if (Slots[i] == item) Slots[i] = null;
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
                    else { p.Wearing1499 = tn == "scp1499" ? 1 : 2; Toggle1499?.Invoke(p.Wearing1499); }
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

            case "vest": case "finevest":
                p.CurrSpeed = Units.CurveValue(0, p.CurrSpeed, 5f);
                it.Data.State = Mathf.Min(it.Data.State + 1f / (2f + (tn == "finevest" ? 0.5f : 0f)), 100);
                if (it.Data.State >= 100)
                {
                    if (p.WearingVest > 0) { Messages.Show("You removed the vest.", 70 * 5); p.WearingVest = 0; DropItem(it); }
                    else
                    {
                        Messages.Show(tn == "vest" ? "You put on the vest and feel slightly encumbered." : "You put on the vest and feel heavily encumbered.", 70 * 5);
                        p.WearingVest = tn == "vest" ? 1 : 2;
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

            case "eyedrops":
                if (CanUseItem(false, false, false)) { p.BlinkEffect = 0.6f; p.BlinkEffectTimer = Rng.Next(20, 31); RemoveItem(it); } else SelectedItem = null;
                break;
            case "fineeyedrops":
                if (CanUseItem(false, false, false)) { p.BlinkEffect = 0.4f; p.BlinkEffectTimer = Rng.Next(30, 41); p.Bloodloss = Mathf.Max(p.Bloodloss - 1, 0); RemoveItem(it); } else SelectedItem = null;
                break;
            case "supereyedrops":
                if (CanUseItem(false, false, false)) { p.BlinkEffect = 0f; p.BlinkEffectTimer = 60; RemoveItem(it); } else SelectedItem = null;
                break;

            case "scp500":
                if (CanUseItem(false, false, true))
                {
                    Messages.Show(p.Infect > 0 ? "You swallowed the pill. Your nausea is fading." : "You swallowed the pill.", 70 * 7);
                    p.Infect = 0;
                    p.Stamina = 100;
                    if (p.StaminaEffect > 1f) { p.StaminaEffect = 1f; p.StaminaEffectTimer = 0; }
                    RemoveItem(it);
                }
                else SelectedItem = null;
                break;

            case "nav":
                if (it.Data.State <= 100) it.Data.State = Mathf.Max(0, it.Data.State - 0.005f);
                break;
        }
    }

    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    void FinishFirstAid(ItemNode it)
    {
        var p = Player;
        string tn = it.Data.TempName;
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
    public int SelectedKeyLevel()
    {
        if (SelectedItem == null) return 0;
        return SelectedItem.Data.TempName switch
        {
            "key1" => 1, "key2" => 2, "key3" => 3, "key4" => 4, "key5" => 5, "key6" => 6,
            _ => -1,
        };
    }
}
