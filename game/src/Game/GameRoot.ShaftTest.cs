using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;
using S = ScpcbD.Sim.Map.SubLevelSpecs;

namespace ScpcbD.Game;

/// <summary>Tests of the sub-levels' lifts and stairs: --shaftshots=DIR (pictures of both rooms and down the stairs), --shaftrun (the player on
/// foot down the stairs and back, then down in the lift; a person, SCP-049 and an annex-style walker go down, with the lifts working and not).</summary>
public partial class GameRoot
{
    readonly List<(string what, NpcHuman n)> _shHumans = new(); AnnexWalk? _shWalk; readonly HashSet<NpcHuman> _shDown = new(); bool _shOn; int _shStep, _shT, _shLeg; List<Vector3> _shWay = new();
    sealed class AnnexWalk { public ScpcbD.Annex.AnnexWorld.Walker W = new() { Lifts = CmdArgs.All.Contains("--liftwalker") }; public Vector3 At, Goal; public bool Done; }
    static readonly Vector3[] StairWay = { new(S.LaneA, 8, 4.2f), new(S.LaneA, 8, 1.5f), new(S.LaneA, 6, -3.4f), new(S.LaneB, 6, -3.4f), new(S.LaneB, 4, 1.5f), new(S.LaneA, 4, 1.5f), new(S.LaneA, 2, -3.4f), new(S.LaneB, 2, -3.4f), new(S.LaneB, 0, 1.5f), new(S.LaneA, 0, 1.5f), new(S.LaneA, 0, 4.2f) };

    void ShaftTestTick()
    {
        string? dir = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--shaftshots="))?[13..]; string? only = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--shaftrun="))?[11..]; bool run = only != null || CmdArgs.All.Contains("--shaftrun"); if (!_shOn) { _shOn = true; _shStep = only is "npc" or "049" or "049broken" ? 5 : only == "broken" ? 6 : 0; } if (only is "npc" or "049" or "049broken" && _shStep > 5 || only is "player" && _shStep > 4) { FastExit.Quit(GetTree()); return; } if (dir == null && !run || _frames < 100) return;
        if (Shafts.All.Count == 0) { GD.Print("[shafttest] no shafts on this map"); FastExit.Quit(GetTree()); return; }
        var s = Shafts.All[0]; ScpcbD.Player.PlayerController.GodMode = true; if (dir != null) Shots(s, dir); else Run(s);
    }

    void Shots(Shaft s, string dir)
    {
        // (room, feet, yaw: 0 looks at -z, pitch)
        (bool up, Vector3 at, float yaw, float pitch)[] v = { (true, new(1.5f, 0, 7.2f), 15, 0), (true, new(-5, 0, 4.6f), 0, 0), (true, new(S.LaneA, 0, 1.9f), 0, -22), (true, new(S.LaneA, -2, -3.8f), -100, -10), (true, new(-2.2f, -2, -4.2f), 150, -25), (true, new(S.LaneA, -4, 1.4f), -80, 0), (false, new(S.LaneA, 4, 1.4f), -80, 0), (false, new(S.LaneB, 4, 1.4f), 20, 12),
            (false, new(S.LaneA, 2, -4.2f), 180, 20), (false, new(S.LaneB, 0, 1.7f), 0, 10), (false, new(-2, 0, 1.8f), 100, 0), (true, new(S.Cabin.X, 0, 4.4f), 0, 0), (true, new(S.Cabin.X, 0, -1.2f), 180, 0), (false, new(1.5f, 0, 7.2f), 15, 0), (true, new(-3.6f, -2, -3.4f), 180, -50) };
        // --shaftviews=u:x,y,z,yaw,pitch;d:...: these instead
        if (CmdArgs.All.FirstOrDefault(q => q.StartsWith("--shaftviews=")) is { } sv) v = sv[13..].Split(';').Select(q => { var n = q[2..].Split(',').Select(k => float.Parse(k, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return (q[0] == 'u', new Vector3(n[0], n[1], n[2]), n[3], n[4]); }).ToArray();
        int i = (_frames - 100) / 50, f = (_frames - 100) % 50; if (i >= v.Length) { FastExit.Quit(GetTree()); return; } var (up, at, yaw, pitch) = v[i]; var t = s.Of(up);
        // --paneltest: the lift fails and its panel is clicked: the cover swings open, then its wiring comes up
        if (CmdArgs.All.Contains("--paneltest") && i == 0) { if (f == 1) { s.Broken = true; if (s.Breaker is { } bk) { bk.Pitch = -80; bk.Refresh(); } } if (f is 20 or 23) { Input.MouseMode = Input.MouseModeEnum.Captured; Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = f == 20 }); } if (f is 10 or 40) GD.Print($"[paneltest] f {f}: cover {s.Panels[0].Swing:0.00} open {s.Panels[0].Open} wiring {LiftPanel.Instance?.IsOpen} fault {s.Fault}"); }
        if (CmdArgs.All.Contains("--paneltest") && i == 1 && f == 10) GD.Print($"[paneltest] later: cover {s.Panels[0].Swing:0.00} wiring {LiftPanel.Instance?.IsOpen}");
        if (CmdArgs.All.Contains("--coveropen")) foreach (var b in s.Panels) b.Open = true;
        if (i == 0 && f == 1 && CmdArgs.All.Contains("--shaftmeasure"))
        {
            var inv = s.Of(true).AffineInverse(); void M(Node n, string path) { if (n is MeshInstance3D mi && mi.Mesh != null) { var bb = inv * mi.GlobalTransform * mi.GetAabb(); if (bb.Position.Z < 3 && bb.End.Z > 1.9f && bb.End.X > 1.8f && bb.Size.Z < 1.6f) GD.Print($"[measure] {path}/{n.Name} x {bb.Position.X:0.00}..{bb.End.X:0.00} y {bb.Position.Y:0.00}..{bb.End.Y:0.00} z {bb.Position.Z:0.000}..{bb.End.Z:0.000}"); } foreach (var c in n.GetChildren()) M(c, path + "/" + n.Name); }
            M(s.UpDoor!, ""); M(s.Up, "");
        }
        if (f == 0) _player.Teleport(t * (at + Vector3.Up * 0.62f), t.Basis.GetEuler().Y + Mathf.DegToRad(yaw)); if (f == 3) _player.SetPitch(Mathf.DegToRad(pitch));
        if (f == 45) { System.IO.Directory.CreateDirectory(dir); GetViewport().GetTexture().GetImage().SavePng($"{dir}/shaft_{i:00}.png"); GD.Print($"[shafttest] {i}: feet {s.Of(up).AffineInverse() * (_player.GlobalPosition - Vector3.Up * 0.6f):0.0} wanted {at:0.0}"); }
    }

    void Next(string said) { GD.Print($"[shafttest] {_shT / 70f:0.0} s: {said}"); _shStep++; _shT = 0; _shLeg = 0; }
    Vector3 Global(Shaft s, Vector3 l, bool up) => s.Of(up) * (l + (up ? Vector3.Down * S.Fall : Vector3.Zero));
    void Run(Shaft s)
    {
        _shT++; float half = 0.6f; var feet = _player.GlobalPosition - Vector3.Up * half; bool below = s.Here(feet, false, out _); var here = s.Of(!below).AffineInverse() * feet; if (!below) here.Y += S.Fall;
        switch (_shStep)
        {
            case 0: case 2:   // on foot: down, then up
                bool down = _shStep == 0; var way = down ? StairWay : StairWay.Reverse().ToArray();
                if (_shT == 1) { _shLeg = 1; if (down) _player.Teleport(Global(s, way[0], true) + Vector3.Up * 0.65f, 0); ScpcbD.Player.PlayerController.TestWalk = true; }
                if (_shT < 20) return; var to = way[_shLeg]; if (new Vector2(to.X - here.X, to.Z - here.Z).Length() < 0.35f && ++_shLeg == way.Length) { ScpcbD.Player.PlayerController.TestWalk = false; Next($"player walked {(down ? "down" : "up")} the stairs, ends {(below ? "below" : "above")} at {here:0.0}"); return; }
                var g = Global(s, to, !below) - feet; float want = Mathf.Atan2(-g.X, -g.Z); _player.Shift(_player.GlobalPosition, Mathf.Wrap(want - Mathf.DegToRad(_player.YawDeg), -Mathf.Pi, Mathf.Pi));
                if (_shT > 70 * 60) { ScpcbD.Player.PlayerController.TestWalk = false; Next($"PLAYER STUCK at {here:0.00} on the way to {to:0.0}"); } break;
            case 1: case 3: if (_shT > 30) Next("next"); break;
            case 4:   // the lift: from inside, its door pressed shut
                if (_shT == 1) _player.Teleport(s.Of(true) * new Vector3(S.Cabin.X, 0.65f, S.Cabin.Z), 0); if (_shT == 60) { s.UpDoor!.Use(null, false); }
                if (_shT > 60 && below && s.DownDoor!.Open) Next($"player rode the lift down, at {here:0.0}"); else if (_shT > 70 * 25) Next($"PLAYER'S LIFT DIDN'T COME DOWN: state {s.State:0} up {s.UpDoor!.Open} {s.UpDoor.OpenState:0} down {s.DownDoor!.Open}"); break;
            case 5:   // others, the lifts working
            case 6:   // and broken down
                bool only049 = CmdArgs.All.Any(a => a.StartsWith("--shaftrun=049")), broken = _shStep == 6 || CmdArgs.All.Contains("--shaftrun=049broken");
                if (_shT == 1)
                {
                    foreach (var q in Shafts.All) { q.Broken = broken; if (q.Breaker is { } qb) { qb.Pitch = broken ? -80 : 80; qb.Refresh(); } } _player.Teleport(s.Of(false) * new Vector3(0, 0.65f, 7f), 0); foreach (var h in _shHumans) if (IsInstanceValid(h.n)) h.n.QueueFree(); _shHumans.Clear();
                    var to2 = s.Of(false) * new Vector3(-1, 0.8f, 5.5f);
                    if (!only049) foreach (var (role, x) in new[] { (HumanRole.ClassD, -2f), (HumanRole.Scientist, 3.4f) }) { var n = _events.SpawnHuman(role == HumanRole.Scientist ? NpcHuman.Kind.Clerk : NpcHuman.Kind.ClassD, Vector3.Zero); n.GlobalPosition = s.Of(true) * new Vector3(x, 0.8f, 5.5f); n.MakeAutonomous(role, n.GlobalPosition, 3); _shHumans.Add((role.ToString(), n)); }
                    _shWalk = new AnnexWalk { At = s.Of(true) * new Vector3(0, 0.1f, 6), Goal = to2 }; if (only049) { var d = _events.Spawn049Public(Vector3.Zero); d.GlobalPosition = s.Of(true) * new Vector3(2.5f, 0.8f, 6); }
                }
                var goal = s.Of(false) * new Vector3(-1, 0.8f, 5.5f);
                if (_shT >= 40 && _shT % 35 == 5) foreach (var (what, n) in _shHumans) { if (n.GlobalPosition.DistanceTo(goal) < 2.5f) { if (_shDown.Add(n)) GD.Print($"[shafttest] {_shT / 70f:0.0} s: {what} is down"); continue; } if (n.NextRoutePoint != null && n.GoalName == "Wander" && _shT > 40) continue; var r = Population.Route(n, n.GlobalPosition, goal); if (_shT == 40) GD.Print($"[shafttest] {what}: {(r == null ? "NO ROUTE" : string.Join(" ", r.Select(p => $"{p:0}")))}"); if (r != null) n.GoVia(r.ToArray()); }
                if (_shWalk is { Done: false } w && ScpcbD.Annex.Annex.Current is { } ax) { w.At = w.W.Advance(ax, w.At, w.Goal, 0.03f, 1); if (w.At.DistanceTo(w.Goal) < 1.5f) { w.Done = true; GD.Print($"[shafttest] {_shT / 70f:0.0} s: walker is down"); } }
                if (_events.Scp049 is { } o) { o.Idle = 0; if (_shT == 20) o.GlobalPosition = s.Of(true) * new Vector3(2.5f, 0.8f, 6); if (o.PathStatus != 1 && _shT % 35 == 5) { o.State = 2; o.PathStatus = o.FindPathTo(new Vector3(goal.X, goal.Y, -goal.Z) / Units.BlitzToMeters); } }
                if (_shT % 350 == 0) GD.Print($"[shafttest] {_shT / 70f:0} s: {string.Join("; ", _shHumans.Select(h => $"{h.what} {Where(s, h.n.GlobalPosition)} {h.n.WatchState}"))}; 049 {(_events.Scp049 is { } q0 ? $"{Where(s, q0.GlobalPosition)} state {q0.State} path {q0.PathStatus}/{q0.PathLocation} next {q0.ShaftNext:0.0} spd {q0.CurrSpeed:0.000} held {Shafts.IsHeld(q0)}" : "-")}; walker {(_shWalk != null ? Where(s, _shWalk.At) : "-")}; rides {Shafts.Rides} crossings {Shafts.Crossings}");
                if (_shT > 70 * (CmdArgs.All.Contains("--liftwalker") ? 70 : 32)) Next("done"); break;   // (a wait for the car, and a ride: 40 s and more)
            default: FastExit.Quit(GetTree()); break;
        }
    }
    static string Where(Shaft s, Vector3 g) => s.Here(g, true, out var l) ? $"up {l:0.0}" : s.Here(g, false, out l) ? $"DOWN {l:0.0}" : $"off {g:0}";
}
