using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
namespace ScpcbD.Game;

/// <summary>
/// Test (user 2026-12-21, "test all and cover gaps"), --netgaps on every machine, best with three joiners:
///  f600  a fire lit in the annex beside the first joiner (their machine should show it: --netfx counts it);
///  f690  god mode off everywhere (it clears infection);
///  f700  the first joiner infected to 61% (dementia: their tint and garbled names, their machine's own);
///  f1000 the second joiner (else the first) by a Gate A entrance, the host far away: the MTF come for them, the
///        intercom on every joiner (--sfxlog);
///  f1400 the first joiner to 92.6%: they wake in SCP-008's observation room;
///  f1900 the warheads: everyone dies, the joiners' screens white out.
/// Each machine logs its own side every 140 frames ("[gaps]").
/// </summary>
public partial class GameRoot
{
    static readonly bool GapsTest = CmdArgs.All.Contains("--netgaps");
    double _gapsFrameMs; int _gapsFrames;

    void NetGapsTick()
    {
        if (!GapsTest) return;
        if (_frames == 690) { ScpcbD.Player.PlayerController.GodMode = false; GD.Print("[gaps] god mode off"); }
        _gapsFrameMs += GetProcessDeltaTime() * 1000; _gapsFrames++;
        if (!CoopNet.IsHost)
        {
            if (_frames % 140 == 0)
                GD.Print($"[gaps] f{_frames} joiner slot {CoopNet.MySlot}: infect {_player.Infect:0.0} tint {GameHud.InfectAlpha:0.00} garble {(ScpcbD.Player.Inventory.NameFilter != null)} "
                    + $"flash {WorldState.LightFlash:0.0} shake {_player.CameraShake:0.0} room {_player.Room?.Template.Name} dead {_player.KillTimer < 0} | {ScpcbD.Game.Events.EventPropSync.Census()}");
            return;
        }
        var js = _remotes.Values.Where(r => r.Pc != null && IsInstanceValid(r.Pc)).OrderBy(r => r.Slot).Select(r => r.Pc!).ToList();
        if (_frames % 700 == 0)
        {
            GD.Print($"[gaps] f{_frames} host: {js.Count} joiners, {_gapsFrameMs / Mathf.Max(1, _gapsFrames):0.0} ms a frame, props sent {ScpcbD.Game.Events.EventPropSync.HostProps}, annex effects {ScpcbD.Annex.AnnexRoomSync.Spawned.Count}");
            _gapsFrameMs = 0; _gapsFrames = 0;
        }
        if (js.Count == 0) return;
        var j1 = js[0]; var j2 = js.Count > 1 ? js[1] : js[0];
        if (_frames == 600 && ScpcbD.Annex.Annex.Current is { } an)
        {
            var at = j1.GlobalPosition - j1.GlobalBasis.Z * 2f;
            ScpcbD.Annex.AnnexFires.Start(an, at, 0.6f, 25, "test");
            GD.Print($"[gaps] host: a fire lit by player {j1.Slot} at {at:0.0}");
        }
        if (_frames == 700) { j1.Infect = 61; GD.Print($"[gaps] host: player {j1.Slot} infected (61)"); }
        if (_frames == 1000 && _facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == "gateaentrance") is { } ge)
        {
            var near = _facility.Layout.Rooms.Where(x => x != ge && x.Y == 0 && Mathf.Abs(x.Z - ge.Z) < 20).OrderBy(x => new Vector2(x.X - ge.X, x.Z - ge.Z).LengthSquared()).FirstOrDefault();
            if (near != null)
            {
                j2.Teleport(Units.FromBlitz(near.X, 0.3f, near.Z), 0);
                GD.Print($"[gaps] host: player {j2.Slot} to {near.Template.Name} by Gate A's entrance (mtf timer {WorldState.MtfTimer:0})");
            }
        }
        if (_frames == 1400) { j1.Infect = 92.6f; GD.Print($"[gaps] host: player {j1.Slot} at 92.6"); }
        if (_frames == 1900) { WorldState.ExplosionTimer = 1; GD.Print("[gaps] host: the warheads"); }
        if (_frames % 140 == 0)
            foreach (var p in js.Prepend(_player))
                GD.Print($"[gaps] f{_frames} host sees player {p.Slot}: infect {p.Infect:0.0} room {p.Room?.Template.Name} dead {p.KillTimer < 0} shake {p.CameraShake:0.0} | mtf {WorldState.MtfTimer:0} ({ScpcbD.World.Npcs.NpcMtf.All.Count} soldiers)");
    }
}
