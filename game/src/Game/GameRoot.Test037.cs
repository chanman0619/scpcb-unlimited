using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>--test037 (headless): its door open with an NPC inside and the player in light containment; the player at the door; the shield
/// running out with the player back in light; then with them in its zone. Prints what it does in each.</summary>
public partial class GameRoot
{
    int _t037;
    /// <summary>--guards037 (headless): the coils failing with the whole site populated and the player in that zone: do the guards get there in time?</summary>
    void Guards037()
    {
        var m = ScpcbD.Annex.Annex.Current!.Modules.OfType<Scp037>().First(); int s = _t037++; ScpcbD.Player.PlayerController.GodMode = true; _player.PlayingDead = true;
        if (s == 0) { m.OutTest(); var g = m.W(new Vector3(0, 0.8f, -3)); _player.Teleport(g, 0); _facility.PlayerRoom = _facility.RoomAt(g); }
        if (s % 1400 == 0) GD.Print($"[t037] {s / 70} s: {m.Describe()}, alarm heard by {m.AlarmHeard} (player in its section: {_facility.RoomAt(_player.GlobalPosition)?.Region == _facility.RoomAt(m.W(new Vector3(0, 1, 2)))?.Region})");
        if (s % 1400 == 0) foreach (var h in ScpcbD.World.Npcs.NpcHuman.All) if (IsInstanceValid(h) && h.StationJobName == "contain 037") GD.Print($"[t037]   {h.ContainState} at {h.GlobalPosition:0.0} in {_facility.RoomAt(h.GlobalPosition)?.Template.Name} st {h.Stamina:0}");
        if (s == 700) GD.Print("[t037] guards of the zone:\n" + ScpcbD.World.Npcs.NpcHuman.AlarmCheck(_facility.RoomAt(m.W(new Vector3(0, 1, 2)))!.Zone, m.W(Vector3.Zero)));
        if (s % 1400 == 10) { var at = _facility.RoomAt(m.W(new Vector3(0, 1, 2)))!; bool same = s / 1400 % 2 == 1; var to = _facility.Layout.Rooms.Where(r => r.Zone == at.Zone && (r.Region == at.Region) != same && r.Y == 0 && r.Template.Name.StartsWith("room2")).Select(r => Units.FromBlitz(r.X, r.Y, r.Z) + Vector3.Up * 0.8f).OrderByDescending(g => g.DistanceTo(m.W(Vector3.Zero))).First(); _player.Teleport(to, 0); _facility.PlayerRoom = _facility.RoomAt(to); }
        bool burst = m.Describe().Contains("burst True"); if (m.Failing && !burst && s < 70 * 330) return;
        GD.Print($"[t037] guards: {(burst ? "TOO LATE" : m.Failing ? "NOBODY CAME" : "FIXED")} at {s / 70} s: {m.Describe()}"); FastExit.Quit(GetTree());
    }
    void Test037Tick()
    {
        if (_frames >= 200 && CmdArgs.All.Contains("--guards037")) { Guards037(); return; }
        if (_frames < 120 || !CmdArgs.All.Contains("--test037")) return;
        var m = ScpcbD.Annex.Annex.Current!.Modules.OfType<Scp037>().First(); int s = _t037++; if (s > 70 * 42) { FastExit.Quit(GetTree()); return; }
        var here = _facility.RoomAt(m.W(new Vector3(0, 1, 2)))!; var light = _facility.Layout.Rooms.Where(r => r.Zone != here.Zone && r.Y == 0 && r.Template.Name.StartsWith("room2")).OrderBy(r => r.Zone).First();
        if (s == 0) GD.Print("[t037] zones " + string.Join(" ", _facility.Layout.Rooms.GroupBy(r => r.Zone).Select(g => $"{g.Key}:{g.Count()}")));
        void Go(Vector3 g) { _player.Teleport(g, 0); _facility.PlayerRoom = _facility.RoomAt(g); }
        var lcz = Units.FromBlitz(light.X, light.Y, light.Z) + Vector3.Up * 0.8f; var inHcz = _facility.Layout.Rooms.Where(r => r.Zone == here.Zone && r.Y == 0 && r.Template.Name.StartsWith("room2")).Select(r => Units.FromBlitz(r.X, r.Y, r.Z) + Vector3.Up * 0.8f).OrderByDescending(g => g.DistanceTo(m.W(Vector3.Zero))).First();
        void Coil(float coil, float shield) { foreach (var (n, v) in new[] { ("_coil", coil), ("_shieldT", shield) }) typeof(Scp037).GetField(n, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(m, v); }
        if (s == 0) { GD.Print($"[t037] chamber zone {here.Zone} {here.Template.Name}, light {light.Zone} {light.Template.Name}"); m.Entrance!.Open = true; Go(lcz); var h = NpcHuman.All.First(x => x.Role == HumanRole.Scientist && !x.IsDead); h.GlobalPosition = m.W(new Vector3(0, 0.7f, 2)); h.ProcessMode = ProcessModeEnum.Disabled; }
        if (s < 70 * 41) { _player.Injuries = 0; }
        if (s == 70 * 8) { GD.Print("[t037] 1 NPC inside, player in light: " + m.Describe()); Go(m.W(new Vector3(0, 0.8f, -1.2f))); m.Entrance!.Open = true; }
        if (s == 70 * 12) { GD.Print("[t037] 2 player at the door: " + m.Describe()); Coil(20, 70 * 5); }
        if (s == 70 * 14) { Coil(20, 70 * 5); GD.Print("[t037] 3 shield cut to 5 s, player off to light: " + m.Describe()); Go(lcz); }
        if (s == 70 * 28) { GD.Print($"[t037] 4 after 14 s in light: {m.Describe()}, kill {_player.KillTimer:0}"); Go(inHcz); }
        if (s == 70 * 41) GD.Print($"[t037] 5 after 13 s in its zone, {inHcz.DistanceTo(m.W(Vector3.Zero)):0} m away: {m.Describe()}, kill {_player.KillTimer:0}");
    }
}
