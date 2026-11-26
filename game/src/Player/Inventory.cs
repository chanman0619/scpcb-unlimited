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

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    // ---------------------------------------------------------------- UpdateItems: ClosestItem

    public override void _PhysicsProcess(double delta)
    {
        if (GetTree().Paused) return;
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
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(cam.GlobalPosition, it.GlobalPosition, ItemNode.MapMask));
            if (hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(it.GlobalPosition) > 0.05f * k) continue;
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

    public void PickItem(ItemNode item)
    {
        int free = System.Array.IndexOf(Slots, null);
        if (free < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; }

        switch (item.Data.TempName)
        {
            case "1123":
                // Touching SCP-1123 outside its room kills; inside it starts the room1123 event.
                // Neither is ported yet, and CB never picks it up either way.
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
        item.Visible = true;
        item.Wake();
        for (int i = 0; i < Slots.Length; i++) if (Slots[i] == item) Slots[i] = null;
    }

    // ---------------------------------------------------------------- selected item (in world)

    public enum SelectedView { None, CenterInvImage, Document }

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
            default:
                return SelectedView.None;
        }
    }

    /// <summary>Runs once when an item is double-clicked; items whose use isn't ported yet say so.</summary>
    public void OnUsed()
    {
        if (SelectedItem == null) return;
        if (ViewForSelected() != SelectedView.None) return;
        Messages.Show($"(Using \"{SelectedItem.Data.Name}\" isn't ported yet.)", 70 * 4);
        SelectedItem = null;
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
