using Godot;

namespace ScpcbD.Core;

/// <summary>A node's place in the world, remembered till it moves (for what mostly stands still - doors, items - and the player, read by
/// everything; not for people, who move all the time: telling them of it cost more than it saved) (2026-12-28: asking the engine where things are was a third of all
/// the game logic's time: SCPs look through every door, item and person 70 times a second, and most of those stand still).
/// Exact, not a tick late: the engine tells the node the moment its own transform changes (NotificationLocalTransformChanged, sent
/// from inside the setter). What it doesn't tell is that a PARENT moved: so nothing is remembered while the map is being put
/// together (On), nor for a node hung on something other than where it first stood (carried, ridden).
/// --poscheck compares every answer with the engine's and reports a wrong one; --no-keptpos asks the engine every time.</summary>
public struct KeptPos
{
    static readonly bool Off = System.Array.IndexOf(CmdArgs.All, "--no-keptpos") >= 0;
    static readonly bool Check = System.Array.IndexOf(CmdArgs.All, "--poscheck") >= 0;
    static bool _on; static int _wrong; static long _asked, _kept;
    /// <summary>The map stands (GameRoot, a moment after loading).</summary>
    public static bool On { get => _on; set => _on = value && !Off; }

    Vector3 _v; bool _ok, _away, _told; ulong _home;

    /// <summary>The remembered place, if there is one.</summary>
    public readonly bool Has(Node3D n, out Vector3 at)
    {
        at = _v; if (!_ok || !_on) return false;
        if (Check)
        {
            _asked++; _kept++; var real = n.GlobalPosition;   // (static type Node3D: the engine's own)
            if (real.DistanceSquaredTo(_v) > 1e-8f) { if (_wrong++ < 40) GD.PushError($"[poscheck] {n.GetType().Name} {n.Name} under {n.GetParent()?.Name}: remembered {_v}, is at {real}"); at = real; }
        }
        return true;
    }
    public Vector3 Keep(Node3D n, Vector3 at)
    {
        if (!_on || _away || !n.IsInsideTree()) return at;
        if (!_told) { _told = true; _home = n.GetParent().GetInstanceId(); n.SetNotifyLocalTransform(true); }
        if (Check) _asked++;
        _v = at; _ok = true; return at;
    }
    /// <summary>From the node's _Notification.</summary>
    public void Note(Node3D n, int what)
    {
        if (what == (int)Node3D.NotificationLocalTransformChanged || what == (int)Node3D.NotificationTransformChanged) _ok = false;
        else if (what == (int)Node.NotificationParented || what == (int)Node.NotificationUnparented || what == (int)Node3D.NotificationEnterTree)
        { _ok = false; if (_told) _away = n.GetParent() is not { } p || p.GetInstanceId() != _home; }
    }
    public void Forget() => _ok = false;
    public static string Report() => Check ? $"[poscheck] {_asked} asked, {_kept} remembered, {_wrong} wrong" : "";
}
