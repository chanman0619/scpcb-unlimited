using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.Player;

/// <summary>
/// Everyone playing (co-op, up to <see cref="Max"/>; user 2026-12-20). Single-player has one entry, the local player.
///
/// Most of the game was written for one player and still says "the player". Rather than rewrite every one of those
/// places, the systems that act on a player pick which one first and put it in <see cref="Focus"/> while they run:
/// the event system per event (the player in or nearest the event's room), the annex per module, each NPC per tick
/// (its target), each player during its own tick. Code underneath that asks for "the player" gets the focused one.
/// With no focus set it is the local player, so single-player behaves exactly as before.
/// </summary>
public static class Players
{
    public const int Max = 4;
    public static readonly List<PlayerController> All = new();
    /// <summary>The player at this machine's keyboard and screen (the HUD, the camera, the menus).</summary>
    public static PlayerController? Local;

    static PlayerController? _focus;
    /// <summary>The player the running code is about (see the class summary); the local player when none is set.</summary>
    public static PlayerController? Focus => _focus != null && GodotObject.IsInstanceValid(_focus) ? _focus : Local;
    /// <summary>True when what's running concerns the local player: its screen effects and messages are shown here.</summary>
    public static bool FocusIsLocal => Focus == null || Focus.IsLocal;

    public static bool Multi => All.Count > 1;
    /// <summary>What the host calls the player at this machine, on a machine that joined (-1: this is the host's). Every machine counts its own
    /// players from 0, so a number out of a message from the host is only ever compared through IsMe (2026-12-29: joined players never got
    /// what SCP-156, 165, 168, 174, 178 and 182 show to one player alone).</summary>
    public static int HostSlot = -1;
    public static bool IsMe(float slot) => Local is { } me && (int)slot == (HostSlot >= 0 ? HostSlot : me.Slot);

    public static void Clear() { All.Clear(); Local = null; _focus = null; HostSlot = -1; }

    public static void Add(PlayerController p)
    {
        if (All.Contains(p)) return;
        p.Slot = All.Count;
        All.Add(p);
        if (p.IsLocal && Local == null) Local = p;
        if (!ScpcbD.World.DoorNode.Players.Contains(p)) ScpcbD.World.DoorNode.Players.Add(p);
    }

    public static void Remove(PlayerController p)
    {
        ScpcbD.Annex.AnnexAfflictions.Forget(p);   // (while they still count: their afflictions out of the fields)
        All.Remove(p);
        ScpcbD.World.DoorNode.Players.Remove(p);
        if (Local == p) Local = null;
        if (_focus == p) _focus = null;
        if (_was == p) _was = null;
    }

    /// <summary>Make <paramref name="p"/> "the player" until the returned scope is disposed (scopes nest).</summary>
    public static FocusScope FocusOn(PlayerController? p)
    {
        var prev = _focus;
        if (p != null) { _focus = p; Changed(); }
        return new FocusScope(prev);
    }

    public readonly struct FocusScope : IDisposable
    {
        readonly PlayerController? _prev;
        public FocusScope(PlayerController? prev) => _prev = prev;
        public void Dispose() { _focus = _prev; Changed(); }
    }

    /// <summary>The player the code is about has changed (co-op: AnnexAfflictions puts that player's afflictions in the
    /// annex SCPs' fields).</summary>
    public static Action<PlayerController?>? FocusChanged;
    static PlayerController? _was;
    static void Changed()
    {
        if (FocusChanged == null || All.Count < 2) return;
        var now = Focus;
        if (now == _was) return;
        _was = now;
        FocusChanged(now);
    }

    internal static bool Usable(PlayerController p, bool alive) => GodotObject.IsInstanceValid(p) && p.IsInsideTree() && (!alive || p.KillTimer >= 0);

    /// <summary>The nearest player to a point (Godot metres); alive ones only unless none are.</summary>
    public static PlayerController? Nearest(Vector3 at, bool aliveOnly = true)
    {
        if (All.Count == 1) return All[0];
        PlayerController? best = null; float bd = float.MaxValue;
        foreach (var p in All)
        {
            if (!Usable(p, aliveOnly)) continue;
            float d = p.GlobalPosition.DistanceSquaredTo(at);
            if (d < bd) { bd = d; best = p; }
        }
        return best ?? (aliveOnly ? Nearest(at, false) : Local);
    }

    /// <summary>An NPC's target, or the host's player once the one it had has left the game (v0.18.1: a joiner
    /// leaving freed the player 173 and others were still after, and they threw every frame).</summary>
    public static PlayerController Valid(PlayerController? pl) => pl != null && GodotObject.IsInstanceValid(pl) ? pl : (Local ?? pl)!;

    /// <summary>Keeps an NPC's target unless another player is clearly closer (2 m), so it doesn't flick between two
    /// players standing together.</summary>
    public static PlayerController? Retarget(Vector3 at, PlayerController? current, Func<PlayerController, bool>? among)
    {
        if (among == null || All.Count <= 1) return Retarget(at, current);
        // only the players it can reach (another level of the same room); none: as usual
        PlayerController? n = null; float bd = float.MaxValue;
        foreach (var p in All)
            if (Usable(p, true) && among(p) && p.GlobalPosition.DistanceSquaredTo(at) is var d && d < bd) { bd = d; n = p; }
        if (n == null) return Retarget(at, current);
        if (current == null || n == current || !Usable(current, true) || !among(current)) return n;
        return n.GlobalPosition.DistanceTo(at) + 2f < current.GlobalPosition.DistanceTo(at) ? n : current;
    }

    public static PlayerController? Retarget(Vector3 at, PlayerController? current)
    {
        if (All.Count <= 1) return All.Count == 1 ? All[0] : current;
        var n = Nearest(at);
        if (current == null || n == null || n == current || !Usable(current, true)) return n ?? current;
        return n.GlobalPosition.DistanceTo(at) + 2f < current.GlobalPosition.DistanceTo(at) ? n : current;
    }

    /// <summary>Anyone in the room (each player's sticky CB PlayerRoom).</summary>
    public static bool AnyIn(RoomInstance? r)
    {
        if (r == null) return false;
        foreach (var p in All) if (p.Room == r && Usable(p, false)) return true;
        return false;
    }

    /// <summary>The player an event in room <paramref name="r"/> is about: someone in it (the nearest to its centre),
    /// otherwise the nearest player to it.</summary>
    public static PlayerController? For(RoomInstance r)
    {
        if (All.Count <= 1) return Local ?? (All.Count == 1 ? All[0] : null);
        var c = ScpcbD.Core.Units.FromBlitz(r.X, r.Y, r.Z);
        PlayerController? inside = null, near = null; float bi = float.MaxValue, bn = float.MaxValue;
        foreach (var p in All)
        {
            if (!Usable(p, false)) continue;
            float d = p.GlobalPosition.DistanceSquaredTo(c);
            if (p.KillTimer < 0) d += 1e6f;   // the living before the dead
            if (p.Room == r && d < bi) { bi = d; inside = p; }
            if (d < bn) { bn = d; near = p; }
        }
        return inside ?? near ?? Local;
    }

    /// <summary>The nearest distance (m) from a point to any living player.</summary>
    public static float NearestDistance(Vector3 at)
    {
        float bd = float.MaxValue;
        foreach (var p in All) if (Usable(p, true)) bd = Mathf.Min(bd, p.GlobalPosition.DistanceTo(at));
        return bd;
    }
}

/// <summary>What a player is asking to do this tick: from the keyboard for the local player, from a bot or (later)
/// the network for the others.</summary>
/// <summary>What another player does with their inventory or a keypad (co-op): the commands their inventory screen
/// and keypad screen send, run by the host on that player's own inventory.</summary>
public enum PlayerActKind { Select, Deselect, Use, Drop, Combine, Move, Code, Sort, BoxMove, BoxDrop, BoxEmpty, BoxSort, BoxSelect }

/// <summary>One such command: slots are inventory indices; Code is a keypad entry for the door in reach.</summary>
/// The Box* kinds work inside the wallet or clipboard in Slot: BoxMove its pocket Slot2 to Slot3, BoxDrop its pocket Slot2,
/// BoxSelect takes pocket Slot2 in hand (a keycard used straight from the wallet).
public readonly record struct PlayerAct(PlayerActKind Kind, int Slot = -1, int Slot2 = -1, string Code = "", int Slot3 = -1);

public struct PlayerInput
{
    /// <summary>Move_left/right (X) and forward/back (Y), as Input.GetVector gives them.</summary>
    public Vector2 Move;
    /// <summary>Co-op: a joined player's movement keys as they hold them, for something they steer (SCP-115); their body is moved by their own machine.</summary>
    public Vector2 Stick;
    public bool Sprint, CrouchHeld, BlinkHeld, CoverEars;
    /// <summary>Pressed this tick (one-shot).</summary>
    public bool CrouchToggle, BlinkPress;
    /// <summary>The use button (left click): pressed this tick, and held (levers).</summary>
    public bool UsePress, UseHeld;
    /// <summary>The reload key (R), pressed.</summary>
    public bool Reload;
    /// <summary>Co-op (a joined player's keys, for the host's SCPs): forward held, and blink pressed (kept until taken).</summary>
    public bool FwdHeld, BlinkTap;
    /// <summary>Mouse movement while dragging something held (a lever, 914's knob, a lid), in the local mouse's units.</summary>
    public float DragX, DragY;
    /// <summary>Where to look, radians (absolute; remote players send their own view).</summary>
    public float Yaw, Pitch;
    public bool HasLook;
}
