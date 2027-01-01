using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Sim.Map;
using S = ScpcbD.Sim.Map.SubLevelSpecs;

namespace ScpcbD.World;

/// <summary>Something that follows points and may take the stairs or the lift: where it's going next (null: nowhere), and whether it knows what a lift is.</summary>
public interface IShaftUser { Vector3? ShaftNext { get; } bool RidesLifts { get; } /// <summary>The point it's making for, given again as it is on this floor's side of the stairs.</summary>
    void ShaftSwap(Vector3 to); }

/// <summary>
/// The two ways between an inner zone and its sub-level, at run time: where each shaft's two rooms are, what is in a cabin or on the stairs, and the
/// moves across (user 2026-12-31: no loading; the lifts as the tunnels' lifts; NPCs and humanoid SCPs ride, everything can use the stairs).
/// </summary>
public sealed class Shaft
{
    public ShaftPlacement P = null!; public Node3D Up = null!, Down = null!; public DoorNode? UpDoor, DownDoor; public float State = -1, Dwell; public bool Broken, PlayerUp, PlayerDown; public int Want; public LeverNode? Breaker; public LiftPanel.Box[] Panels = System.Array.Empty<LiftPanel.Box>(); public LiftMonitor[] Monitors = System.Array.Empty<LiftMonitor>(); public LeverNode? AiLever; /* ticks SCP-079 still has it, holds the car, and before it slams a door again */ public float Ai, Hold, Slam; public bool Fault => Broken || Ai > 0;   // (1: wanted up here, 2: down there)
    Transform3D _u, _d, _ui, _di; public void Place() { _u = Up.GlobalTransform; _d = Down.GlobalTransform; _ui = _u.AffineInverse(); _di = _d.AffineInverse(); }
    public Transform3D Of(bool up) => up ? _u : _d; Transform3D Inv(bool up) => up ? _ui : _di; public DoorNode? Door(bool up) => up ? UpDoor : DownDoor;
    /// <summary>How far it's turned from the upper room's way to the lower one's (degrees).</summary>
    public float Turn => Mathf.RadToDeg(_d.Basis.GetEuler().Y - _u.Basis.GetEuler().Y);
    public static bool InWell(Vector3 l, bool up) { float y = up ? l.Y + S.Fall : l.Y; return l.X > -S.HalfW && l.X < S.LaneB + S.LaneHalf + 0.3f && l.Z > S.Back - 0.2f && l.Z < S.LobbyZ + 0.1f && y > -0.6f && y < S.Fall + 2.6f; }
    public static bool InCar(Vector3 l) => Mathf.Abs(l.X - S.Cabin.X) < S.CabinHalf + 0.05f && l.Z > S.Cabin.Z - S.CabinHalf - 0.05f && l.Z < S.LobbyZ - 0.05f && l.Y > -0.6f && l.Y < 2.8f;
    public bool Here(Vector3 g, bool up, out Vector3 l) { var o = Of(up).Origin; if (Mathf.Abs(g.X - o.X) > 9 || Mathf.Abs(g.Z - o.Z) > 9) { l = default; return false; } l = Inv(up) * g; return true; }
    public Vector3 Carry(Vector3 g, bool down) { var l = Inv(down) * g; const float r = S.CabinHalf - 0.35f; l.X = Mathf.Clamp(l.X, S.Cabin.X - r, S.Cabin.X + r); l.Z = Mathf.Clamp(l.Z, S.Cabin.Z - r, S.Cabin.Z + r); return Of(!down) * l; }
    /// <summary>The same step of the stairs on the other floor's side.</summary>
    public Vector3 Stair(Vector3 l, bool up) => Of(!up) * (l + Vector3.Up * (up ? S.Fall : -S.Fall));
    public Vector3 Car(Vector3 l, bool up) => Of(!up) * l;
}

public static class Shafts
{
    public static readonly List<Shaft> All = new(); static Facility? _of; public static readonly bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--shaftlog") >= 0; public static int Crossings, Rides;

    static readonly Dictionary<ShaftPlacement, LeverNode> _breakers = new();
    static readonly Dictionary<ShaftPlacement, LiftPanel.Box[]> _panels = new(); static readonly Dictionary<ShaftPlacement, (LeverNode lever, LiftMonitor[] screens)> _ai = new();
    /// <summary>Whether each lift runs, kept as a lever out of anybody's reach (up: it does) so that saves and the other machines carry it as they carry every
    /// lever; and the panel on each floor it's mended at (LiftPanel). Made with the map, before a save's levers are set.</summary>
    public static void AddPanels(Facility f)
    {
        _breakers.Clear(); _panels.Clear(); _ai.Clear(); LiftPanel.Forget(); foreach (var p in f.Layout.Shafts) { if (p.Up == null || p.Down == null || !f.RoomNodes.TryGetValue(p.Up, out var u) || !f.RoomNodes.TryGetValue(p.Down, out var d)) continue; var l = LeverNode.Create(System.Numerics.Vector3.Zero, TramNetwork.LineLeverYaw, 80); u.AddChild(l); l.Position = new Vector3(S.BreakerX, 60, S.LobbyZ); l.Visible = false; f.Levers.Add(l); _breakers[p] = l; _panels[p] = new[] { LiftPanel.Make(u), LiftPanel.Make(d) }; var q = LeverNode.Create(System.Numerics.Vector3.Zero, TramNetwork.LineLeverYaw, 80); u.AddChild(q); q.Position = new Vector3(S.BreakerX, 64, S.LobbyZ); q.Visible = false; f.Levers.Add(q); _ai[p] = (q, new[] { LiftMonitor.Make(u, true), LiftMonitor.Make(d, false) }); }
    }

    public static void Build(Facility f)
    {
        All.Clear(); _of = f; Held.Clear(); foreach (var p in f.Layout.Shafts) { if (p.Up == null || p.Down == null || !f.RoomNodes.TryGetValue(p.Up, out var u) || !f.RoomNodes.TryGetValue(p.Down, out var d)) continue; var s = new Shaft { P = p, Up = u, Down = d, UpDoor = p.Up.RoomDoors[0] is { } a ? f.DoorFor(a) : null, DownDoor = p.Down.RoomDoors[0] is { } b ? f.DoorFor(b) : null }; s.Place(); s.Breaker = _breakers.GetValueOrDefault(p); s.Panels = _panels.GetValueOrDefault(p) ?? System.Array.Empty<LiftPanel.Box>(); if (_ai.TryGetValue(p, out var ai)) { s.AiLever = ai.lever; s.Monitors = ai.screens; } All.Add(s); }
        _subZ = float.MaxValue; _floors.Clear(); foreach (var g in f.Layout.Regions) if (g.IsSub) { _floors.Add((g.X0 * 8 - 4, g.Y0 * 8 - 4, g.X1 * 8 + 4, g.Y1 * 8 + 4, All.Where(s => s.P.Sub == g.Id).Select(s => (B(s.Up.GlobalPosition), B(s.Down.GlobalPosition))).ToArray())); _subZ = Mathf.Min(_subZ, g.Y0 * 8 - 4); }
        if (Log) GD.Print($"[shaft] {All.Count} shafts: {string.Join(", ", All.Select(s => $"{f.Layout.Regions[s.P.Parent].Label}/{s.P.Index} at {s.Up.GlobalPosition:0} and {s.Down.GlobalPosition:0}"))}");
    }

    /// <summary>On the stairs with the next point of the way on the other room's: the same step on this side (it walks on, and is moved half way).</summary>
    public static Vector3? Twin(Vector3 at, Vector3 next)
    {
        if (Mathf.Abs(at.X - next.X) < 14 && Mathf.Abs(at.Z - next.Z) < 14) return null;
        foreach (var s in All) for (int i = 0; i < 2; i++) { bool up = i == 0; if (s.Here(at, up, out var l) && Shaft.InWell(l, up) && s.Here(next, !up, out var n) && Shaft.InWell(n, !up)) return s.Stair(n, !up); }
        return null;
    }
    /// <summary>Which of the two rooms something on the stairs ought to be in: its own floor's at either end, a player's in between if one is on them,
    /// else the half it's in. Where it goes, or null.</summary>
    public static Vector3? Settle(Vector3 at)
    {
        foreach (var s in All) for (int i = 0; i < 2; i++)
        {
            bool up = i == 0; if (!s.Here(at, up, out var l) || !Shaft.InWell(l, up)) continue; float y = up ? l.Y + S.Fall : l.Y; bool want;
            if (y < 0.9f) want = false; else if (y > 7.6f) want = true;
            else if (s.PlayerUp || s.PlayerDown) want = up ? s.PlayerUp : !s.PlayerDown;
            else want = up ? y > 3.7f : y > 4.6f;
            if (want == up) return null; Crossings++; return s.Stair(l, up);
        }
        return null;
    }
    /// <summary>A stair point as it is in the other room.</summary>
    public static Waypoint? TwinOf(Facility f, Waypoint w)
    {
        const float K = ScpcbD.Core.Units.BlitzToMeters;
        foreach (var p in f.Layout.Shafts) { if (p.Up == null || p.Down == null || w.Room != p.Up && w.Room != p.Down) continue; bool up = w.Room == p.Up; var (from, to) = up ? (f.RoomNodes[p.Up], f.RoomNodes[p.Down]) : (f.RoomNodes[p.Down], f.RoomNodes[p.Up]); var g = to.GlobalTransform * (from.GlobalTransform.AffineInverse() * w.G3 + Vector3.Up * (up ? S.Fall : -S.Fall)); return new Waypoint { B = new Vector3(g.X, g.Y, -g.Z) / K, Room = w.Room, Stair = true, Twin = w }; }
        return null;
    }
    /// <summary>For those that keep a row of points: the one it's at changed for its twin.</summary>
    public static void Swap(Waypoint?[] path, int at) { if (at >= 0 && at < path.Length && path[at]?.Twin is { } t) path[at] = t; }
    /// <summary>A player past the middle landing: moved to the other room's stairs (null: stay).</summary>
    public static (Vector3 at, float turn)? Past(Vector3 feet)
    {
        foreach (var s in All) for (int i = 0; i < 2; i++) { bool up = i == 0; if (!s.Here(feet, up, out var l) || !Shaft.InWell(l, up)) continue; if (up ? l.Y < -4.35f : l.Y > 4.35f) { Crossings++; return (s.Stair(l, up), up ? s.Turn : -s.Turn); } }
        return null;
    }
    /// <summary>In the car's place on a floor the car has left: it went with it.</summary>
    public static Vector3? Carried(Vector3 at)
    {
        foreach (var s in All) for (int i = 0; i < 2; i++) { bool up = i == 0; if (s.Here(at, up, out var l) && Shaft.InCar(l) && s.Door(up) is { Open: false, OpenState: <= 0 } && s.Door(!up) is { Open: true }) return s.Car(l, up); }
        return null;
    }
    /// <summary>Whether something that rides lifts should stand still: before a shut lift door it wants through, or in the car on its way. Calls the lift as well.</summary>
    public static bool Holds(Vector3 at, Vector3 next)
    {
        foreach (var s in All) for (int i = 0; i < 2; i++)
        {
            bool up = i == 0; if (!s.Here(at, up, out var l) || s.Broken) continue; bool open = s.Door(up) is { Open: true, OpenState: > 120 }; bool nearNext = s.Here(next, up, out var n);
            if (Shaft.InCar(l)) { if (nearNext && !Shaft.InCar(n)) return !open; if (nearNext) return false; if (s.Here(next, !up, out var o) && o.Y > -3) { s.Want = up ? 2 : 1; return true; } return false; }
            if (nearNext && Shaft.InCar(n) && l.Z > S.LobbyZ - 0.2f && l.Z < S.LobbyZ + 2.6f && Mathf.Abs(l.X - S.Cabin.X) < 2.2f) { if (open) return false; s.Want = up ? 1 : 2; return true; }
        }
        return false;
    }
    static Vector3 B(Vector3 g) => new Vector3(g.X, g.Y, -g.Z) / ScpcbD.Core.Units.BlitzToMeters; static float _subZ = float.MaxValue;
    static readonly List<(float x0, float z0, float x1, float z1, (Vector3 up, Vector3 down)[] ways)> _floors = new();
    static int Floor(Vector3 b) { if (b.Z < _subZ) return -1; for (int i = 0; i < _floors.Count; i++) { var f = _floors[i]; if (b.X >= f.x0 && b.X <= f.x1 && b.Z >= f.z0 && b.Z <= f.z1) return i; } return -1; }
    /// <summary>How far apart two places are at least (Blitz points and units): straight across on one floor, by way of a shaft between two.</summary>
    public static float Apart(Vector3 a, Vector3 b)
    {
        if (a.Z < _subZ && b.Z < _subZ) return a.DistanceTo(b); int p = Floor(a), q = Floor(b); if (p == q) return a.DistanceTo(b); float best = float.MaxValue; const float across = 10;
        if (p < 0) { foreach (var (u, d) in _floors[q].ways) best = Mathf.Min(best, a.DistanceTo(u) + across + d.DistanceTo(b)); return best; }
        foreach (var (u, d) in _floors[p].ways) best = Mathf.Min(best, a.DistanceTo(d) + across + (q < 0 ? u.DistanceTo(b) : _floors[q].ways.Min(w => u.DistanceTo(w.up) + across + w.down.DistanceTo(b)))); return best;
    }
    /// <summary>The step from one floor to the other: it parts two areas of the network as a door does.</summary>
    public static bool Between(Waypoint a, Waypoint b) => a.Stair && b.Stair && a.Room != b.Room;
    /// <summary>In the car on its way.</summary>
    public static bool Riding(Vector3 at) => Carried(at) != null;
    /// <summary>The bodies standing at a lift, or in one, this tick.</summary>
    public static readonly HashSet<ulong> Held = new(); public static bool IsHeld(GodotObject o) => Held.Count > 0 && Held.Contains(o.GetInstanceId());

    /// <summary>The points on the stairs and in the cars, joined up: into the network after everything else is.</summary>
    public static void AddPoints(WaypointGraph g, Facility f)
    {
        foreach (var p in f.Layout.Shafts)
        {
            if (p.Up == null || p.Down == null || !f.RoomNodes.TryGetValue(p.Up, out var un) || !f.RoomNodes.TryGetValue(p.Down, out var dn)) continue;
            Waypoint Pt(RoomInstance r, Node3D node, float x, float y, float z) { var q = node.GlobalTransform * new Vector3(x, y + 0.52f, z); var w = new Waypoint { B = new Vector3(q.X, q.Y, -q.Z) / ScpcbD.Core.Units.BlitzToMeters, Room = r, Stair = true }; w.Twin = TwinOf(f, w); g.All.Add(w); return w; }
            void Join(Waypoint a, Waypoint b, float d = -1) { if (d < 0) d = a.B.DistanceTo(b.B); foreach (var (q, o) in new[] { (a, b), (b, a) }) for (int k = 0; k < Waypoint.MaxLinks; k++) if (q.Connected[k] == null) { q.Connected[k] = o; q.Dist[k] = d; break; } }
            void Chain(params Waypoint[] w) { for (int i = 1; i < w.Length; i++) Join(w[i - 1], w[i]); }
            Waypoint Lobby(RoomInstance r, Node3D node, float x) { var q = node.GlobalTransform * new Vector3(x, 0.36f, S.LobbyZ + 1.1f); var b = new Vector3(q.X, q.Y, -q.Z) / ScpcbD.Core.Units.BlitzToMeters; return g.All.Where(w => w.Room == r && !w.Stair).OrderBy(w => w.B.DistanceSquaredTo(b)).First(); }
            const float zn = 1.45f, zf = -3.4f; float F = -S.Fall; var (u, d) = (p.Up, p.Down);
            var ut = Pt(u, un, S.LaneA, F + 8, zn); var um = Pt(u, un, S.LaneA, F + 4, zn); Chain(Lobby(u, un, S.LaneA), ut, Pt(u, un, S.LaneA, F + 6, zf), Pt(u, un, S.LaneB, F + 6, zf), Pt(u, un, S.LaneB, F + 4, zn), um);
            var db = Pt(d, dn, S.LaneA, 0, zn); var dm = Pt(d, dn, S.LaneA, 4, zn); Chain(Lobby(d, dn, S.LaneA), db, Pt(d, dn, S.LaneB, 0, zn), Pt(d, dn, S.LaneB, 2, zf), Pt(d, dn, S.LaneA, 2, zf), dm); Join(um, dm, 0.1f);
            var uc = Pt(u, un, S.Cabin.X, 0, S.Cabin.Z); var dc = Pt(d, dn, S.Cabin.X, 0, S.Cabin.Z); uc.Lift = dc.Lift = p; Join(Lobby(u, un, S.Cabin.X), uc); Join(Lobby(d, dn, S.Cabin.X), dc); Join(uc, dc, 4f);   // (the wait counts for as much as the stairs do, near enough: both get used)
        }
    }
    /// <summary>Whether this pair of points is the two ends of a lift that's broken down.</summary>
    public static bool Dead(Waypoint a, Waypoint b) => a.Lift != null && b.Lift != null && !Works(a.Lift);
    /// <summary>On the stairs (feet, metres): how high up them, or null.</summary>
    public static float? OnStairs(Vector3 feet) { foreach (var s in All) for (int i = 0; i < 2; i++) { bool up = i == 0; if (s.Here(feet, up, out var l) && Shaft.InWell(l, up) && l.Z < S.LobbyZ - 0.1f) return up ? l.Y + S.Fall : l.Y; } return null; }
    /// <summary>A body on some stairs: it keeps its feet on them however far off the player is.</summary>
    public static bool Steps(Vector3 at) { foreach (var s in All) for (int i = 0; i < 2; i++) { bool up = i == 0; if (s.Here(at, up, out var l) && Shaft.InWell(l, up)) return true; } return false; }
    public static bool Works(ShaftPlacement p) { foreach (var s in All) if (s.P == p) return !s.Broken; return false; }

    /// <summary>The lift whose panel somebody is looking at from near by, when there's something wrong with it.</summary>
    public static Shaft? FaultSeen(ScpcbD.Player.PlayerController p) { var eye = p.Camera.GlobalPosition; foreach (var s in All) if (s.Fault) foreach (var b in s.Panels) if (LiftPanel.Seen(b.Node, p, 1.9f, 0.86f)) return s; return null; }

    // ---- saved
    public static string Save() => string.Join(";", All.Select(s => $"{s.P.Sub}/{s.P.Index}={(s.DownDoor is { Open: true } || s.State > 0 ? 1 : 0)},{(s.Broken ? 1 : 0)},{(int)s.Ai}")); static string _saved = "";
    public static void Load(string t) => _saved = t; public static void Restore() { foreach (var q in _saved.Split(';', System.StringSplitOptions.RemoveEmptyEntries)) { var a = q.Split('=', ','); if (All.Find(s => $"{s.P.Sub}/{s.P.Index}" == a[0]) is not { } s) continue; s.Broken = a[2] == "1"; if (s.Breaker is { } bl) { bl.Pitch = s.Broken ? -80 : 80; bl.Refresh(); } s.Ai = a.Length > 3 && int.TryParse(a[3], out int left) ? left : 0; if (s.AiLever is { } al) { al.Pitch = s.Ai > 0 ? -80 : 80; al.Refresh(); } bool low = a[1] == "1"; if (s.UpDoor != null) s.UpDoor.Open = !low; if (s.DownDoor != null) s.DownDoor.Open = low; s.State = low ? 1 : -1; } _saved = ""; }
}
