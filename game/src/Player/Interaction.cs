using System.Linq;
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
    public Node3D? EventHand { get => _eventHand; set { _eventHand = value; if (value != null) _eventAt = ScpcbD.Core.Tick.Frame; } }
    Node3D? _eventHand; ulong _eventAt;
    /// <summary>A readable screen under the crosshair (ScreenViewer).</summary>
    public Node3D? ScreenHand;
    /// <summary>ClosestButton's door when MouseHit1 pressed it this tick (UpdateElevators reads it); events clear it.</summary>
    public DoorNode? PressedDoor;

    /// <summary>Test: whether the hand is on this lever.</summary>
    public bool HandOn(LeverNode l) { UpdateLevers(); return ClosestLever == l; }
    void UpdateLevers()
    {
        bool down = Player.IsLocal ? Input.IsMouseButtonPressed(MouseButton.Left) && Input.MouseMode == Input.MouseModeEnum.Captured : Player.Cmd.UseHeld;
        if (!Player.IsLocal) { _mouseDx = Player.Cmd.DragX; _mouseDy = Player.Cmd.DragY; }
        if (!down) Grabbed = null;
        ClosestLever = null; float aim = 1;
        // looked at as loosely as every other thing with a hand, unless a button, an item or something else to use is there as well: then only right on the handle
        bool other = ClosestDoor != null || Inventory?.ClosestItem != null || _eventAt > 0 && ScpcbD.Core.Tick.Frame - _eventAt <= 2;
        var cam = Player.Camera;
        foreach (var l in Facility.Levers)
        {
            float dist = cam.GlobalPosition.DistanceTo(l.Handle.GlobalPosition) / Units.BlitzToMeters;
            if (dist < 0.8f && cam.IsPositionInFrustum(l.Handle.GlobalPosition))
            {
                // EntityPick(camera, 0.65) hitting the handle's pick sphere (CB: 0.1 radius; a little wider here, the one nearest the crosshair, and a locked lever has its hand too: user 2026-12-30)
                var fwd = -cam.GlobalBasis.Z.Normalized();
                var rel = (l.Handle.GlobalPosition - cam.GlobalPosition) / Units.BlitzToMeters;
                float along = rel.Dot(fwd);
                float off = (rel - fwd * along).Length(); if (along > 0 && (off < 0.15f && along < 0.65f + 0.1f || !other && along > 0.76f * rel.Length()) && off < aim) { aim = off; ClosestLever = l; }
            }
            l.Tick(Grabbed == l, down, _mouseDy, cam.GlobalPosition);
        }
        LastMouseDy = _mouseDy;
        LastMouseDx = _mouseDx;
        _mouseDy = 0; _mouseDx = 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Interaction");
        using var __focus = Players.FocusOn(Player.IsLocal ? null : Player);
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (!Player.IsLocal) RemoteUse();
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Interaction", __t);
    }

    /// <summary>A gun out: both hands are on it, so no door button is in reach (user 2026-12-22) - no hand icon, and a click
    /// beside one fires. Every player's own (co-op: the host reads each one's held item).</summary>
    bool GunInHand => Inventory?.SelectedItem is { } s && (ScpcbD.World.Guns.IsGun(s.Data.TempName) || s.Data.TempName is ScpcbD.Annex.TranqGun.Gun or ScpcbD.Annex.FlameGun.Gun or ScpcbD.Annex.Scp127.Temp);

    void PhysicsBody(double delta)
{
        UpdateLevers();
        ClosestDoor = null;
        ClosestButtonIndex = -1;
        if (Player.Noclip || GunInHand) return;

        float k = Units.BlitzToMeters, best = float.MaxValue;
        var pp = Player.GlobalPosition;
        var from = Player.Camera.GlobalPosition;
        var space = Player.GetWorld3D().DirectSpaceState;

        // button positions cached (user 2026-12-13 playtest: reading ~1,400 GlobalPositions through the engine every tick
        // was ~1 ms of each physics step); buttons sit on door frames, which never move
        if (_btnPos == null || _btnPos.Length != Facility.Doors.Count * 2)
        {
            _btnPos = new Vector3[Facility.Doors.Count * 2];
            for (int d = 0; d < Facility.Doors.Count; d++)
                for (int i = 0; i < 2; i++) _btnPos[d * 2 + i] = Facility.Doors[d].ButtonPicks[i]?.GlobalPosition ?? new Vector3(float.MaxValue, 0, float.MaxValue);
        }
        for (int di = 0; di < Facility.Doors.Count; di++)
        {
            var door = Facility.Doors[di];
            for (int i = 0; i < 2; i++)
            {
                var bp = _btnPos[di * 2 + i];
                if (Mathf.Abs(pp.X - bp.X) >= k || Mathf.Abs(pp.Z - bp.Z) >= k) continue;
                var pick = door.ButtonPicks[i];
                if (pick == null || door.Moving) continue;
                bp = pick.GlobalPosition;
                float dx = (pp.X - bp.X) / k, dz = (pp.Z - bp.Z) / k;
                if (Mathf.Abs(dx) >= 1f || Mathf.Abs(dz) >= 1f) continue;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist >= 0.7f || dist >= best) continue;

                if (!CanPick(space, from, pick, Player.GetRid(), door.Data.ButtonYaw[i])) continue;

                best = dist;
                ClosestDoor = door;
                ClosestButtonIndex = i;
            }
        }
    }

    /// <summary>CB's EntityPick(pivot pointed at the button, 0.6): the pick ray must reach this button within 0.6
    /// units. Walls block it, except within a quarter unit of the button: HCZ's heavy-door buttons sit right
    /// where the narrow tunnel rooms meet the door wall, and the ray from anywhere the player can stand grazes
    /// that corner (user report 2026-12-12: no hand on some HCZ door buttons; --buttonsweep found 36 on one map).</summary>
    Vector3[]? _btnPos;

    public static bool CanPick(PhysicsDirectSpaceState3D space, Vector3 from, CollisionShape3D pick, Rid exclude, float? buttonYawDeg = null)
    {
        float k = Units.BlitzToMeters;
        var bp = pick.GlobalPosition;
        var dir = (bp - from).Normalized();
        var ex = new Godot.Collections.Array<Rid> { exclude };
        using var hit = space.IntersectRay(ScpcbD.Core.Ray.Q(from, from + dir * 0.6f * k, DoorNode.ButtonLayer | DoorNode.DoorLayer, ex));
        if (hit.Count == 0 || hit["collider"].AsGodotObject() != pick.GetParent()) return false;
        // not from behind the wall it's mounted on (user 2026-12-13: readers through a wall). Refused only when two
        // signs agree: a wall face found right behind the button, and that wall lying behind its yaw (the facing CB
        // gave it). On a map the two agree for ~1260 of 1364 buttons; the rest have a frame or ledge in the way or a
        // yaw that's off, and are left as they were rather than made unpressable.
        if (!NoMountCheck && BehindMount(space, bp, from, exclude, (pick.GetParent() as Node3D)?.GlobalBasis))
        {
            if (buttonYawDeg is not { } yd) return false;
            var front = new Vector3(Mathf.Sin(Mathf.DegToRad(yd)), 0, Mathf.Cos(Mathf.DegToRad(yd)));
            if (MountBack(bp).Dot(front) < -0.7f) return false;
        }
        var at = (Vector3)hit["position"];
        float clearTo = Mathf.Max(0, from.DistanceTo(at) - 0.25f * k);
        return clearTo <= 0 || space.CastClear(ScpcbD.Core.Ray.Q(from, from + dir * clearTo, 1u, ex));
    }

    static readonly System.Collections.Generic.Dictionary<Vector3I, Vector3> _mounts = new();
    /// <summary>Debug: the cached into-the-wall direction for a mount at p (zero if none found).</summary>
    public static Vector3 MountBack(Vector3 p) => _mounts.TryGetValue(new Vector3I(Mathf.RoundToInt(p.X * 50), Mathf.RoundToInt(p.Y * 50), Mathf.RoundToInt(p.Z * 50)), out var b) ? b : new Vector3(9, 9, 9);

    /// <summary>A wall-mounted button / reader / switch at p: finds the wall it's fixed to (the nearest wall within
    /// 0.2 m, horizontally, with open air on the other side) and says whether the eye is on the far side of that wall
    /// (user 2026-12-13: readers on the other side of a wall could be used through it - the pick allows walls within
    /// a few tenths of the button, for the HCZ corner cases, and a thin wall is thinner than that). Cached by position.</summary>
    static readonly bool NoMountCheck = System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--nomountcheck");   // debug: the old pick, for comparing
    public static bool BehindMount(PhysicsDirectSpaceState3D space, Vector3 p, Vector3 eye, Rid exclude, Basis? axes = null)
    {
        if (NoMountCheck) return false;
        var key = new Vector3I(Mathf.RoundToInt(p.X * 50), Mathf.RoundToInt(p.Y * 50), Mathf.RoundToInt(p.Z * 50));
        if (!_mounts.TryGetValue(key, out var back))
        {
            back = Vector3.Zero;
            var ex = new Godot.Collections.Array<Rid> { exclude };
            // the wall it's fixed to is right behind it (door buttons sit 5 cm off it): probe its own axes if known,
            // else eight ways round, only 10 cm out - farther, and a side wall or door frame gets taken for it
            const float Reach = 0.1f;
            float bestD = Reach;
            var dirs = new System.Collections.Generic.List<Vector3>();
            if (axes is { } b)
                foreach (var ax in new[] { b.Z, -b.Z, b.X, -b.X }) { var hz = ax with { Y = 0 }; if (hz.LengthSquared() > 1e-4f) dirs.Add(hz.Normalized()); }
            else for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; dirs.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); }
            foreach (var d in dirs)
            {
                var h = space.Cast(ScpcbD.Core.Ray.Q(p, p + d * Reach, 1u, ex));
                // only a face turned toward the button counts: a button set into a thick wall otherwise "finds" the back
                // of the wall's own front face, on the side the player stands
                if (h.Count == 0 || ((Vector3)h["normal"]).Dot(d) > -0.3f) continue;
                float dist = p.DistanceTo((Vector3)h["position"]);
                if (dist >= bestD) continue;
                var o = space.Cast(ScpcbD.Core.Ray.Q(p, p - d * Reach, 1u, ex));
                if (o.Count > 0 && ((Vector3)o["normal"]).Dot(-d) < -0.3f) continue;   // walls both sides: a gap, no telling
                bestD = dist;
                back = d;   // into the wall
            }
            if (back != Vector3.Zero) back = back.Normalized();
            _mounts[key] = back;
        }
        return back != Vector3.Zero && (eye - p).Dot(back) > 0.02f;
    }

    public override void _Process(double delta) => _wasCaptured = Input.MouseMode == Input.MouseModeEnum.Captured;

    /// <summary>Another player's use button (co-op): what a left click does for the local player - take the item in
    /// front of them, else grab a lever, else press the door button.</summary>
    void RemoteUse()
    {
        if (!Player.UseHit || Player.KillTimer < 0 || Player.EarsCovered) return;
        if (ScpcbD.Net.CoopNet.Log) GD.Print($"[net] remote use (player {Player.Slot + 1}) at {Player.GlobalPosition:0.00} cam {Player.Camera.GlobalPosition:0.00} pitch {Player.Camera.Rotation.X:0.00}: item {Player.Inv?.ClosestItem?.Data.TempName ?? "-"} lever {ClosestLever != null} door {(ClosestDoor == null ? "-" : ClosestDoor.GlobalPosition.ToString("0.0") + " open " + ClosestDoor.Open)}");
        if (Player.Inv?.ClosestItem is { } it) { Player.Inv.PickItem(it); if (ScpcbD.Net.CoopNet.Log) GD.Print($"[net] remote use: {it.Data.TempName} #{it.Data.Id} picked {it.Data.Picked}, pockets [{string.Join(",", Player.Inv.Slots.Where(s => s != null).Select(s => s!.Data.TempName))}]"); return; }
        if (Player.Inv?.ClosestBody is { } body) { Player.Inv.LootBody(body); return; }   // a joiner searching a body
        if (ClosestLever != null) { Grab(ClosestLever); return; }
        Press();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Player.IsLocal) return;
        if (ScpcbD.Core.Menus.Shared && ScpcbD.Core.Menus.LocalOpen) return;
        if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured) { _mouseDy += mm.Relative.Y * 0.1f; _mouseDx += mm.Relative.X * 0.1f; }
        if (ScpcbD.Game.GameRoot.NetPuppet)
        {
            // co-op client: the click goes to the host, which presses for us; a keypad's screen is ours, its code goes there
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } && _wasCaptured && ClosestDoor is { } kd && kd.Data.Code != ""
                && kd.Buttons[ClosestButtonIndex] is { } kb && !(Inventory?.SelectedItem?.Data.TempName is "scp005" or "hack117" or "holes133")) OpenKeypad?.Invoke(kd, kb);
            return;
        }
        if (Player.EarsCovered && e is InputEventMouseButton) return;   // no hands free
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } && _wasCaptured && ClosestLever != null) { Grab(ClosestLever); return; }
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
        if (mb.Pressed) { _armed = _wasCaptured; return; }
        if (!_armed) return;
        _armed = false;
        Press();
    }

    void Grab(LeverNode l) { if (l.Locked) { Messages.Show("The lever won't move.", 70 * 3); return; } Grabbed = l; }

    /// <summary>Presses the door button in reach (the release of a left click), with this player's held item.</summary>
    public void Press()
    {
        if (ClosestDoor == null) return;

        var door = ClosestDoor;
        // a scrambled reader or keypad (SCP-033): the panel shows garbage and the door stays as it is
        if ((door.Data.Code != "" || door.Data.KeyCard != 0) && Electronics.Jammed(door))
        {
            Sfx.Play3D(door.Buttons[ClosestButtonIndex]!, "SFX\\Interact\\Button2.ogg");
            Messages.Show(door.Data.Code != "" ? "The keypad's display is full of a symbol you can't read. None of the keys respond." : "The reader's light flickers through colours it shouldn't have and it won't take the card. Something you're near is scrambling it.", 70 * 4);
            return;
        }
        if (ScpcbD.Annex.Scp180.Refuses(Player, door)) { Sfx.Play3D(door.Buttons[ClosestButtonIndex]!, "SFX\\Interact\\KeyCardUse2.ogg"); Messages.Show("The camera over the reader looks at you for some time. NO MATCH.", 70 * 5); return; }
        if (ScpcbD.Annex.Scp133.Drill(Player, door, door.Buttons[ClosestButtonIndex])) return;
        if (door.Data.Code != "" && ScpcbD.Annex.Scp117.Hack(Player, door)) return;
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
            // the keypad screen is the local player's (a remote one's comes over the wire with its code)
            if (door.Buttons[ClosestButtonIndex] is { } b && Player.IsLocal) OpenKeypad?.Invoke(door, b);
            return;
        }
        Sfx.Play3D(door.Buttons[ClosestButtonIndex]!, "SFX\\Interact\\Button.ogg");
        PressedDoor = door;
        door.Use(Inventory);
        if (ScpcbD.Net.CoopNet.Log && !Player.IsLocal) GD.Print($"[net] remote press: door #{Facility?.Doors.IndexOf(door)} at {door.GlobalPosition:0.00} now open {door.Open} locked {door.Locked} card {door.Data.KeyCard} hook {door.UseHook != null} room {Player.Room?.Template.Name} msg '{Messages.Text}'");
    }
}
