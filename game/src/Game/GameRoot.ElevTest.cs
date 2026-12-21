using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;

namespace ScpcbD.Game;

/// <summary>Test (--netelevtest=room2tunnel|gateaentrance, the host, with a joiner in): both players put in the cabin, the
/// door shut, and where each of them ends up (user 2026-12-21: "test coop players against elevators").</summary>
public partial class GameRoot
{
    (ScpcbD.World.DoorNode here, ScpcbD.World.DoorNode far, Vector3 cabin, Vector3 farCabin)? _elev;
    int _elevAt = -1;

    void ElevTestTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netelevtest=")) is not { } arg) return;
        if (CoopNet.Active && !CoopNet.IsHost) return;
        var bob = _remotes.Values.FirstOrDefault(r => r.Pc != null);   // alone: the player only
        var pc = bob?.Pc;
        if (CoopNet.Active && pc == null) return;
        if (_elevAt < 0) _elevAt = _frames + 70 * 8;   // once they're in
        string name = arg[14..];
        // first into the room itself (its event sets the elevator up the first time a player is in it)
        if (_frames == _elevAt - 70 * 4 && _facility.FindRoom(name) is { } room)
        {
            var at = Units.FromBlitz(room.X, room.Y + 0.4f, room.Z);
            _player.Teleport(at, 0); pc?.Teleport(at + Vector3.Right * 0.5f, 0);
            GD.Print($"[elevtest] into {name} at {room.X:0},{room.Z:0}");
        }
        if (_frames == _elevAt)
        {
            _elev = _events.ElevatorForTest(name);
            if (_elev is not { } el) { GD.Print($"[elevtest] no {name} elevator"); return; }
            if (!el.here.Open) el.here.Use(null, false);
            var c = el.cabin;
            _player.Teleport(Units.FromBlitz(c.X - 0.4f, c.Y - 0.2f, c.Z), _player.Rotation.Y);
            pc?.Teleport(Units.FromBlitz(c.X + 0.4f, c.Y - 0.2f, c.Z), 0);
            GD.Print($"[elevtest] {name}: both in the cabin at {c} (Blitz), door open {el.here.Open}, far cabin {el.farCabin}");
        }
        if (_elev is not { } e2) return;
        if (_frames > _elevAt && _frames % 70 == 0 && _frames < _elevAt + 70 * 18) GD.Print($"[elevtest] t+{(_frames - _elevAt) / 70}s: here door open {e2.here.Open} ({e2.here.OpenState:0}) locked {e2.here.Locked}, far door open {e2.far.Open}, my room {_facility.PlayerRoom?.Template.Name}, me - cabin {(_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)) - e2.cabin}, Bob says {(bob?.Last is { } bl ? new Vector3(bl[0], bl[1], -bl[2]) / Units.BlitzToMeters - e2.farCabin : Vector3.Zero)} from the far cabin");
        if (_frames == _elevAt + 70 * 3) { if (e2.here.Open) e2.here.Use(null, false); GD.Print($"[elevtest] door shut, riding"); }
        if (_frames == _elevAt + 70 * 18)
        {
            Vector3 B(Vector3 g) => new(g.X / Units.BlitzToMeters, g.Y / Units.BlitzToMeters, -g.Z / Units.BlitzToMeters);
            var said = bob?.Last is { } l ? new Vector3(l[0], l[1], l[2]) : Vector3.Zero;
            float dHost = B(_player.GlobalPosition).DistanceTo(e2.farCabin), dBob = pc == null ? -1 : B(pc.GlobalPosition).DistanceTo(e2.farCabin), dSaid = B(said).DistanceTo(e2.farCabin);
            GD.Print($"[elevtest] after the ride: host {dHost:0.0} from the far cabin, Bob's body here {dBob:0.0}, where Bob's machine says he is {dSaid:0.0} (Blitz units; the cabin is 2.2 across)");
        }
    }
}
