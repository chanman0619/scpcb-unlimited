using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>--catwalkscp=173|049|106|096|0492|ntf[:down] (headless): that one after a player standing on a catwalk crossroads' gallery from
/// the floor below (down: the other way round), looking away from it: does it get to them, and how long it takes.</summary>
public partial class GameRoot
{
    /// <summary>--nametest (headless): what everybody here is called, and any name that looks like Godot's.</summary>
    void NameTestTick()
    {
        if (_frames != 300 || !CmdArgs.All.Contains("--nametest")) return;
        var all = NpcHuman.All.Where(IsInstanceValid).ToList(); var bad = all.Where(h => NpcHuman.MadeUp(h.DisplayName) || h.DisplayName.Contains('_')).ToList();
        foreach (var g in all.GroupBy(h => h.Role)) GD.Print($"[nametest] {g.Key}: {string.Join(", ", g.Select(h => h.DisplayName + (h.DisplayName != h.Name.ToString() ? $" <{h.Name}>" : "")))}");
        GD.Print($"[nametest] {all.Count} people, {bad.Count} garbled: {string.Join(", ", bad.Select(h => h.DisplayName))}; twice: {string.Join(", ", all.GroupBy(h => h.DisplayName).Where(g => g.Count() > 1).Select(g => $"{g.Key} x{g.Count()}"))}"); FastExit.Quit(GetTree());
    }
    Node3D? _cwS; int _cwT; float _cwBest = 99; Vector3 _cwP; Transform3D _cwX;
    void CatwalkScpTick()
    {
        if (_frames < 100 || CmdArgs.All.FirstOrDefault(a => a.StartsWith("--catwalkscp=")) is not { } arg) return;
        var v = arg[13..].Split(':'); bool down = v.Length > 1 && v[1] == "down"; const float M = Units.BlitzToMeters;
        if (_cwS == null)
        {
            var r = _facility.Layout.Rooms.First(r => r.Template.Name == "hallvar_catwalk4"); _cwX = _facility.RoomNodes[r].GlobalTransform;
            Vector3 up = new(0.3f, 3.5f, 7.05f), low = new(0.3f, 0.1f, -2.5f); _cwP = _cwX * (down ? low : up); var s = _cwX * (down ? up : low) + Vector3.Up * 0.6f; var b = new Vector3(s.X, s.Y, -s.Z) / M;
            foreach (var h in NpcHuman.All.Where(h => IsInstanceValid(h) && h.GlobalPosition.DistanceTo(_cwP) < 60).ToList()) h.QueueFree();
            _player.Teleport(_cwP, 0); _facility.PlayerRoom = r;
            if (v[0] != "173" && Scp173 != null) Scp173.Idle = 3;
            switch (v[0])
            {
                case "173": if (_events.Find("alarm") is { } al) { al.State = Mathf.Max(al.State, 2000); al.State2 = 1; } Scp173!.Visible = Scp173.ModelVisible = true; Scp173.Idle = 0; Scp173.IdleTimer = 0; Scp173.PlaceAt(b); _cwS = Scp173; break;
                case "106": Scp106!.State = -10; Scp106.Visible = true; Scp106.B = b; _cwS = Scp106; break;
                case "049": { var n = _events.Spawn049Public(b); n.State = 2; n.Idle = 0; _cwS = n; break; }
                case "0492": { var z = new NpcZombie { Name = "SCP-049-2", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable, State = 1 }; AddChild(z); z.GlobalPosition = s; _cwS = z; break; }
                case "ntf": { var m = _events.SpawnMtf(b); m.Leader = null; _cwS = m; var tb = new Vector3(_cwP.X, _cwP.Y + 0.3f, -_cwP.Z) / M; m.PatrolRooms = _ => new System.Collections.Generic.List<Vector3> { tb }; break; }
                case "096": { var n = new Npc096 { Name = "SCP-096", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable }; AddChild(n); n.PlaceAt(b); n.State = 4; _events.Scp096 = n; _cwS = n; break; }
            }
        }
        if (_cwT < 30 && v[0] == "173") { var s = _cwX * (down ? new Vector3(0.3f, 4.0f, 7.05f) : new Vector3(0.3f, 0.6f, -2.5f)); Scp173!.Idle = 0; Scp173.IdleTimer = 0; Scp173.ModelVisible = true; Scp173.Forget(); Scp173.PlaceAt(new Vector3(s.X, s.Y, -s.Z) / M); }   // (the opening scene moves it about)
        _cwT++; if (!IsInstanceValid(_cwS)) { GD.Print($"[catwalkscp] {arg[13..]}: gone at {_cwT / 70f:0.0} s"); FastExit.Quit(GetTree()); return; }
        var d = _cwS.GlobalPosition - _cwP; var away = -d with { Y = 0 };
        if (_player.KillTimer >= 0) { _player.Teleport(_cwP, away.LengthSquared() > 0.01f ? Mathf.Atan2(-away.X, -away.Z) : 0); _player.BlinkTimer = Mathf.Max(_player.BlinkTimer, 300); }
        float dist = new Vector2(d.X, d.Z).Length() + Mathf.Max(0, Mathf.Abs(d.Y) - 1.2f); _cwBest = Mathf.Min(_cwBest, dist);
        bool dead = _player.KillTimer < 0 || _player.FallTimer < 0, there = v[0] == "ntf" && dist < 2;
        if (_cwT % 140 == 1) GD.Print($"[catwalkscp] t {_cwT / 70} at {_cwX.AffineInverse() * _cwS.GlobalPosition:0.0} dist {dist:0.0}{(_cwS is Npc173 s173 ? " " + s173.CatwalkState : "")}");
        if (!dead && !there && _cwT < 70 * (v[0] == "173" ? 120 : 45)) return;
        GD.Print($"[catwalkscp] {arg[13..]}: {(dead ? "KILLED the player" : there ? "GOT THERE" : "NEVER GOT THERE")} at {_cwT / 70f:0.0} s, nearest {_cwBest:0.0} m"); FastExit.Quit(GetTree());
    }
}
