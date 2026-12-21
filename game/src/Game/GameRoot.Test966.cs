using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>
/// Test hooks for killable SCP-966 and NPC gear looting (user 2026-12-20):
///   --966kill=player     night vision on, SCP-966 4 m ahead, a P90 emptied into it (with --gun=200,30)
///   --966kill=nonv       the same without night vision: no harm done
///   --966kill=npc        the nearest guard gets night vision and stands 6 m from a SCP-966
///   --kittest            gear on the floor round the nearest NPC (two batteries, two first aid kits): it takes one each
/// Logs "966 test:" / "kit test:" lines (add --poplog for the NPCs' own [SHOOT966] / [KIT] lines).
/// </summary>
public partial class GameRoot
{
    Npc966? _t966;
    NpcHuman? _tNpc;

    void Test966()
    {
        var mode = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--966kill="))?[10..];
        bool kit = ScpcbD.Core.CmdArgs.All.Contains("--kittest");
        if (mode == null && !kit) return;
        var fwd = -_player.Camera.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
        Vector3 B(Vector3 g) => new(g.X / Units.BlitzToMeters, g.Y / Units.BlitzToMeters, -g.Z / Units.BlitzToMeters);

        // --966kill=cell: in room966 by its cells, standing still with night vision: they should turn on the player in a few
        // seconds (user report 2026-12-20: they never did), and their idle sounds play once each
        if (mode == "cell")
        {
            if (_frames == 60 && _events.Find("room966") is { } ev)
            {
                var o = ev.Room.Objects.TryGetValue(0, out var o0) ? o0 : new System.Numerics.Vector3(ev.Room.X, ev.Room.Y, ev.Room.Z);
                var at = Units.FromBlitz(o.X, ev.Room.Y + 0.05f, o.Z);
                _player.Teleport(at + new Vector3(0.8f, 0, 0), 0);
                _facility.PlayerRoom = ev.Room;
                _player.WearingNightVision = 1;
                GD.Print($"966 test: in room966 by its cell at {at:0.0}");
            }
            if (_frames > 60 && _frames % 70 == 0)
                GD.Print($"966 test: t {_frames / 70}s inj {_player.Injuries:0.00} kill {_player.KillTimer:0} 966s: {string.Join(" | ", Npc966.All.Select(n => $"state {n.State:0} s3 {n.State3:0} d {n.GlobalPosition.DistanceTo(_player.GlobalPosition):0.0}m"))}");
            return;
        }
        if (mode != null && _frames == 120)
        {
            _player.WearingNightVision = mode == "nonv" ? 0 : 1;
            var at = _player.GlobalPosition + fwd * (mode == "npc" ? 5 : 4);
            _t966 = _events.SpawnNpc<Npc966>(B(at) + new Vector3(0, 0.3f, 0), "SCP-966");
            if (mode == "npc")
            {
                _tNpc = NpcHuman.All.Where(h => h.Autonomous && !h.IsDead && h.Role == HumanRole.Guard && h.HasGun)
                    .OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (_tNpc != null)
                {
                    _tNpc.WarpTo(_player.GlobalPosition + fwd * 1.5f + Vector3.Down * 0.6f);
                    var nv = _facility.SpawnItem("Night Vision Goggles", "nvgoggles", 0, 0, 0);
                    _tNpc.Stash(nv);
                }
                GD.Print($"966 test: guard {(_tNpc == null ? "NONE" : _tNpc.Name)} with night vision {_tNpc?.HasNightVision}");
            }
            GD.Print($"966 test: spawned at {at.DistanceTo(_player.GlobalPosition):0.0} m, night vision {_player.WearingNightVision}");
        }
        if (mode == "npc" && _frames == 150 && _t966 != null && IsInstanceValid(_t966)) _t966.SetPhysicsProcess(false);   // held still for the guard
        if (mode is "player" or "nonv" && _frames == 150 && _t966 != null && IsInstanceValid(_t966))
        {
            // aim at its body: the gun's ray goes from the camera along the view
            var to = _t966.GlobalPosition - _player.Camera.GlobalPosition;
            _player.SetPitch(-Mathf.Atan2(-to.Y, new Vector2(to.X, to.Z).Length()));
            _t966.SetPhysicsProcess(false);   // held still while it's shot at
            if (ScpcbD.Core.CmdArgs.All.Contains("--966side")) _t966.Yaw = Mathf.RadToDeg(_player.Camera.GlobalRotation.Y);   // falls across the view
        }
        if (_t966 != null && IsInstanceValid(_t966) && _t966.Dead && !_t966.IsPhysicsProcessing()) { _t966.SetPhysicsProcess(true); GD.Print($"966 test: died at frame {_frames}"); }   // its death plays
        if (_t966 != null && IsInstanceValid(_t966) && _frames % 10 == 0 && _frames > 200 && _frames < 360)
        {
            float lo = 1e9f, hi = -1e9f; var c = Vector3.Zero; int n = 0;
            foreach (var mi in _t966.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            {
                var bb = mi.GlobalTransform * mi.GetAabb();
                lo = Mathf.Min(lo, bb.Position.Y); hi = Mathf.Max(hi, bb.End.Y); c += bb.GetCenter(); n++;
            }
            if (n > 0) GD.Print($"966 body: frame {_frames} dead {_t966.Dead} mesh y {lo:0.00}..{hi:0.00} centre {(c / n - _player.GlobalPosition) with { Y = 0 }:0.00} from the player, origin y {_t966.GlobalPosition.Y:0.00}");
        }
        if (mode != null && _frames > 120 && _frames % 70 == 0)
            GD.Print($"966 test: t {_frames / 70}s 966 {(_t966 == null || !IsInstanceValid(_t966) || _t966.Dead ? "DEAD" : $"hp {_t966.Hp:0} seen {_t966.SeenByPlayer}")} last hit {_gun.LastHit}" +
                     (_tNpc != null ? $" guard ammo {_tNpc.Gun?.Data.State} goal {_tNpc.GoalName}" : ""));

        if (kit && _frames == 120)
        {
            _tNpc = NpcHuman.All.Where(h => h.Autonomous && !h.IsDead).OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            if (_tNpc == null) { GD.Print("kit test: no NPC"); return; }
            var c = _tNpc.GlobalPosition;
            string[] items = { "nvgoggles:Night Vision Goggles", "nav:S-NAV 300 Navigator", "radio:Radio Transceiver", "bat:9V Battery", "bat:9V Battery", "firstaid:First Aid Kit", "firstaid:First Aid Kit" };
            for (int i = 0; i < items.Length; i++)
            {
                var p = items[i].Split(':');
                float a = i * Mathf.Tau / items.Length;
                var at = c + new Vector3(Mathf.Cos(a) * 2.2f, -0.5f, Mathf.Sin(a) * 2.2f);
                _facility.SpawnItem(p[1], p[0], at.X / Units.BlitzToMeters, at.Y / Units.BlitzToMeters, -at.Z / Units.BlitzToMeters);
            }
            GD.Print($"kit test: {items.Length} items round {_tNpc.Name} ({_tNpc.Role}), pack before: {string.Join(",", _tNpc.Pack.Select(i => i.Data.TempName))}");
        }
        if (kit && _tNpc != null && _frames > 120 && _frames % 140 == 0)
            GD.Print($"kit test: t {_frames / 70}s {_tNpc.Name} goal {_tNpc.GoalName} pack: {string.Join(",", _tNpc.Pack.Where(IsInstanceValid).Select(i => i.Data.TempName))}");
    }
}
