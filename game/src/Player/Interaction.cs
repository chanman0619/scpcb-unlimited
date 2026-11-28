using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// Door-button targeting and use, ported from UpdateDoors' ClosestButton search and the
/// MouseUp1 handler in DrawGUI. A button counts when the player stands within 0.7 units of it
/// (horizontally), the door isn't moving, and a 0.6-unit pick from the camera toward the button
/// hits the button first. Releasing the left mouse button presses it.
/// </summary>
public partial class Interaction : Node
{
    public PlayerController Player = null!;
    public Facility Facility = null!;
    public Inventory? Inventory;
    /// <summary>Opens CB's keypad for doors with a code (SelectedDoor).</summary>
    public System.Action<DoorNode, Node3D>? OpenKeypad;

    public DoorNode? ClosestDoor { get; private set; }
    public int ClosestButtonIndex { get; private set; } = -1;
    public Node3D? ClosestButton => ClosestDoor?.ButtonPicks[ClosestButtonIndex];

    bool _armed, _wasCaptured;
    /// <summary>GrabbedEntity: the lever being dragged; ClosestLever: the one under the hand icon.</summary>
    public LeverNode? Grabbed { get; private set; }
    public LeverNode? ClosestLever { get; private set; }
    float _mouseDy, _mouseDx;
    /// <summary>mouse_x_speed_1 for the last tick.</summary>
    public float LastMouseDx { get; private set; }
    /// <summary>mouse_y_speed_1 for the last tick (events that drag things, e.g. the SCP-008 lid).</summary>
    public float LastMouseDy { get; private set; }
    /// <summary>DrawHandIcon set by an event this tick: the hand points at this node.</summary>
    public Node3D? EventHand;
    /// <summary>A readable screen under the crosshair (ScreenViewer).</summary>
    public Node3D? ScreenHand;
    /// <summary>ClosestButton's door when MouseHit1 pressed it this tick (UpdateElevators reads it); events clear it.</summary>
    public DoorNode? PressedDoor;

    void UpdateLevers()
    {
        bool down = Input.IsMouseButtonPressed(MouseButton.Left) && Input.MouseMode == Input.MouseModeEnum.Captured;
        if (!down) Grabbed = null;
        ClosestLever = null;
        var cam = Player.Camera;
        foreach (var l in Facility.Levers)
        {
            float dist = cam.GlobalPosition.DistanceTo(l.Handle.GlobalPosition) / Units.BlitzToMeters;
            if (dist < 0.8f && !l.Locked && cam.IsPositionInFrustum(l.Handle.GlobalPosition))
            {
                // EntityPick(camera, 0.65) hitting the handle's 0.1-radius pick sphere
                var fwd = -cam.GlobalBasis.Z.Normalized();
                var rel = (l.Handle.GlobalPosition - cam.GlobalPosition) / Units.BlitzToMeters;
                float along = rel.Dot(fwd);
                if (along > 0 && along < 0.65f + 0.1f && (rel - fwd * along).Length() < 0.1f) ClosestLever = l;
            }
            l.Tick(Grabbed == l, down, _mouseDy, cam.GlobalPosition);
        }
        LastMouseDy = _mouseDy;
        LastMouseDx = _mouseDx;
        _mouseDy = 0; _mouseDx = 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Interaction", __t);
    }

    void PhysicsBody(double delta)
{
        UpdateLevers();
        ClosestDoor = null;
        ClosestButtonIndex = -1;
        if (Player.Noclip) return;

        float k = Units.BlitzToMeters, best = float.MaxValue;
        var pp = Player.GlobalPosition;
        var from = Player.Camera.GlobalPosition;
        var space = Player.GetWorld3D().DirectSpaceState;

        foreach (var door in Facility.Doors)
        {
            if (door.Moving) continue;
            for (int i = 0; i < 2; i++)
            {
                var pick = door.ButtonPicks[i];
                if (pick == null) continue;
                var bp = pick.GlobalPosition;
                float dx = (pp.X - bp.X) / k, dz = (pp.Z - bp.Z) / k;
                if (Mathf.Abs(dx) >= 1f || Mathf.Abs(dz) >= 1f) continue;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist >= 0.7f || dist >= best) continue;

                var q = PhysicsRayQueryParameters3D.Create(from, from + (bp - from).Normalized() * 0.6f * k,
                    1 | DoorNode.ButtonLayer | DoorNode.DoorLayer, new Godot.Collections.Array<Rid> { Player.GetRid() });
                var hit = space.IntersectRay(q);
                if (hit.Count == 0 || hit["collider"].AsGodotObject() != pick.GetParent()) continue;

                best = dist;
                ClosestDoor = door;
                ClosestButtonIndex = i;
            }
        }
    }

    public override void _Process(double delta) => _wasCaptured = Input.MouseMode == Input.MouseModeEnum.Captured;

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured) { _mouseDy += mm.Relative.Y * 0.1f; _mouseDx += mm.Relative.X * 0.1f; }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } && _wasCaptured && ClosestLever != null) { Grabbed = ClosestLever; return; }
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
        if (mb.Pressed) { _armed = _wasCaptured; return; }
        if (!_armed) return;
        _armed = false;
        if (ClosestDoor == null) return;

        var door = ClosestDoor;
        if (door.Data.Code != "" && Inventory?.SelectedItem?.Data.TempName == "scp005")
        {
            // SCP-005 on a keypad lock: the key finds a hidden keyhole half the time
            Inventory.SelectedItem = null;
            if (door.Locked) { Messages.Show("The key slides in, but the lock is sealed tight.", 70 * 5); return; }
            if (System.Random.Shared.Next(2) == 0) { Messages.Show("The key won't turn.", 70 * 5); return; }
            Messages.Show("The key fits a keyhole you hadn't noticed. The lock clicks open.", 70 * 6);
            PressedDoor = door;
            door.Open = !door.Open;
            return;
        }
        if (door.Data.Code != "")
        {
            if (door.Buttons[ClosestButtonIndex] is { } b) OpenKeypad?.Invoke(door, b);
            return;
        }
        Sfx.Play3D(door.Buttons[ClosestButtonIndex]!, "SFX\\Interact\\Button.ogg");
        PressedDoor = door;
        door.Use(Inventory);
    }
}
