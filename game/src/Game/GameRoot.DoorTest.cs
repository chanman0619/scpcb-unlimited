using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>--doortest=200|080|0492|049 (headless, with --god): sent through shut doors, from one side to the other: eight with a plain button, which
/// it should open and walk through, and four that want a card, which it shouldn't.</summary>
public partial class GameRoot
{
    List<(DoorNode d, Vector3 a, Vector3 b)>? _dt; int _dtI = -1, _dtT, _dtOk, _dtBad; Node3D? _dtS; bool _dtOpened; float _dtBest;
    void DoorTestTick()
    {
        // --doorsnear: every door within 25 m of the player a second into the game, and what stops it
        if (_frames == 70 && CmdArgs.All.Contains("--doorsnear"))
        {
            GD.Print($"[doors] player at {_player.GlobalPosition:0.0} in {_facility.PlayerRoom?.Template.Name}; {AnnexScp079.Describe()}");
            for (int i = 0; i < _facility.Doors.Count; i++) if (_facility.Doors[i] is { Locked: true } l) GD.Print($"[locked] {i} {l.Data.Room?.Template.Name ?? "-"} at {l.GlobalPosition:0} {(l.Open ? "open" : "shut")} card {l.Data.KeyCard} linked {l.LinkedDoor != null} lift {l.IsElevatorDoor} made locked {l.Data.Locked}");
            foreach (var d in _facility.Doors.Where(d => IsInstanceValid(d) && d.GlobalPosition.DistanceTo(_player.GlobalPosition) < 25).OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)))
                GD.Print($"[doors] {d.GlobalPosition.DistanceTo(_player.GlobalPosition):0.0} m at {d.GlobalPosition:0.0}: {(d.Open ? "open" : "shut")}{(d.Locked ? " LOCKED" : "")} card {d.Data.KeyCard} code '{d.Data.Code}' lift {d.IsElevatorDoor} kind {d.Data.Kind} linked {d.LinkedDoor != null} buttons {d.Data.HasButton[0]}/{d.Data.HasButton[1]} room {d.Data.Room?.Template.Name ?? "-"}, in {_facility.RoomAt(d.GlobalPosition + d.GlobalBasis.Z)?.Template.Name ?? "-"} | {_facility.RoomAt(d.GlobalPosition - d.GlobalBasis.Z)?.Template.Name ?? "-"}");
        }
        // --pairs: every airlock and lockroom door of the map: built so, and now
        if (_frames == 70 && CmdArgs.All.Contains("--pairs"))
            for (int i = 0; i < _facility.Doors.Count; i++) if (_facility.Doors[i] is { LinkedDoor: { } o } d && d.Data.Room?.Template.Name is "room2doors" or "lockroom")
                GD.Print($"[pair] {i} {_facility.Doors.IndexOf(o)} {d.Data.Room?.Template.Name} built {(d.Data.Open ? "open" : "shut")} {d.Data.Timer} now {(d.Open ? "open" : "shut")} {d.Timer} {(d.Locked ? "LOCKED" : "free")} zone {d.Data.Room?.Zone}");
        // --doorlist: every door as built, in order
        if (_frames == 70 && CmdArgs.All.Contains("--doorlist"))
            for (int i = 0; i < _facility.Doors.Count; i++) { var d = _facility.Doors[i]; GD.Print($"[dl];{i};{d.Data.Room?.Template.Name};{d.Data.Timer};{(d.Data.Open ? 1 : 0)};{(d.Data.Locked ? 1 : 0)};{(d.Data.AutoClose ? 1 : 0)};{d.GlobalPosition.X:0.0},{d.GlobalPosition.Y:0.0},{d.GlobalPosition.Z:0.0}"); }
        // --hubbreach: everything in a chamber off a tram hall let out; is the hall's Level 3 door open for it, and its own?
        if (CmdArgs.All.Contains("--hubbreach") && ScpcbD.Annex.Annex.Current is { } hx && _frames is 200 or 1600)
        {
            int all = 0, good = 0, bad = 0, off = 0; foreach (var m in hx.Modules) if (m is not EventRoom && m.Root != null && Recontainment.HubDoorOf(hx, m) is { } hd)
            {
                all++; if (_frames == 200) { if (hd.Open) off++; if (m.CanBreach) m.ForceBreach(); m.OutTest(); continue; }
                bool lo = Recontainment.Loose(m); if (lo) { if (hd.Open) good++; else bad++; } else if (hd.Open) off++;
                if (lo || m.CanBreach || hd.Open) GD.Print($"[hubbreach] SCP-{m.Number} out {lo}: tram door {(hd.Open ? "open" : "SHUT")}, own door {(m.Entrance == null ? "none" : m.Entrance.Open ? "open" : "SHUT")} (card {m.Entrance?.Data.KeyCard})");
            }
            GD.Print($"[hubbreach] t{_frames}: {all} chambers off tram halls; out with the door open {good}, out with it shut {bad}, in with it open {off}");
        }
        // --zombies: what each of them is, whom it follows and how loud it can be here
        if (_frames is 120 or 600 && CmdArgs.All.Contains("--zombies"))
            foreach (var z in ScpNodes.InTree().OfType<NpcZombie>()) GD.Print($"[zombies] t{_frames} {z.Name}: SCP-{z.Number}, leader {z.Leader != null}, {z.GlobalPosition.DistanceTo(_player.GlobalPosition):0} m off, sounds {string.Join(" ", z.GetChildren().OfType<AudioStreamPlayer3D>().Select(s => $"{(s.Playing ? "on" : "off")} up to {s.MaxDistance:0} m"))}");
        // --wrecktest: one half of every airlock and lockroom wrecked, the other half worked by a player's button, a person and SCP-049's way: it stays open
        if (_frames == 90 && CmdArgs.All.Contains("--wrecktest"))
        {
            int n = 0, shut = 0, dead = 0; foreach (var d in _facility.Doors.Where(d => IsInstanceValid(d) && d.LinkedDoor != null && d.Data.Room?.Template.Name is "room2doors" or "lockroom" && !d.Stuck && !d.LinkedDoor.Stuck && !d.Locked && !d.LinkedDoor.Locked).ToList())
            {
                if (d.Stuck || d.LinkedDoor!.Stuck) continue; var o = d.LinkedDoor; d.Wreck(); n++;
                for (int i = 0; i < 4; i++) { bool was = o.Open; o.Use(null, false); if (o.Open == was) dead++; if (!d.Open) shut++; } o.Open = false; o.NpcOpen(false); if (!o.Open) dead++; if (!d.Open) shut++; d.Open = false; d.SnapClosed(); if (!d.Open) shut++;
            }
            GD.Print($"[wrecktest] {n} wrecked: shut again {shut} times, other half dead {dead} times");
        }
        if (_frames < 300 || CmdArgs.All.FirstOrDefault(a => a.StartsWith("--doortest=")) is not { } arg) return;
        string kind = arg[11..]; const float M = Units.BlitzToMeters; var m200 = Annex.Annex.Current?.Modules.OfType<Annex.Scp200>().FirstOrDefault(); var m080 = Annex.Annex.Current?.Modules.OfType<Annex.Scp080>().FirstOrDefault();
        // (080 stands off from anyone within three metres)
        Vector3 Stand(Vector3 a, Vector3 b) => b + Vector3.Up * 0.05f + (kind == "080" ? ((b - a) with { Y = 0 }).Normalized() * 5 : Vector3.Zero);
        if (_dt == null)
        {
            var all = new List<(DoorNode d, Vector3 a, Vector3 b)>();
            foreach (var w in _facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All)
            {
                if (w.Door == null || _facility.DoorFor(w.Door) is not { Open: false, Locked: false } d || d.IsElevatorDoor != 0 || d.Data.Code != "" || d.LinkedDoor != null) continue;
                var at = w.G3; var n = w.Connected.Where(c => c != null && c.Door == null && Mathf.Abs(c.G3.Y - at.Y) < 0.5f && c.G3.DistanceTo(at) is > 0.8f and < 5).Select(c => c!.G3).ToList();
                var z = d.GlobalBasis.Z with { Y = 0 }; var a = n.Where(p => (p - at).Dot(z) > 0.6f).OrderByDescending(p => p.DistanceTo(at)).ToList(); var b = n.Where(p => (p - at).Dot(z) < -0.6f).OrderByDescending(p => p.DistanceTo(at)).ToList();
                if (a.Count > 0 && b.Count > 0 && b[0].DistanceTo(at) > 1.9f) all.Add((d, a[0], b[0]));
            }
            var rng = new System.Random(5); all = all.OrderBy(_ => rng.Next()).ToList(); bool Lit((DoorNode d, Vector3 a, Vector3 b) x) => kind != "080" || m080!.TestGo(x.a, x.b);
            var plain = all.Where(x => x.d.ByButton && Lit(x)).Take(8).ToList(); var card = all.Where(x => x.d.Data.KeyCard > 0 && Lit(x)).Take(4).ToList();
            GD.Print($"[doortest] {kind}: {all.Count(x => x.d.ByButton)} button doors and {all.Count(x => x.d.Data.KeyCard > 0)} card doors on the map; trying {plain.Count} and {card.Count}"); _dt = plain.Concat(card).ToList();
            foreach (var h in NpcHuman.All.Where(IsInstanceValid).ToList()) h.Vanish(); if (Scp173 != null) Scp173.Idle = 3;
        }
        if (_dtI >= 0 && _dtI < _dt.Count)
        {
            var (d, a, b) = _dt[_dtI]; bool card = d.Data.KeyCard > 0; var at = kind == "200" ? m200!.EvBody : kind == "080" ? m080!.NavAt : _dtS!.GlobalPosition; _player.BlinkTimer = 400; _player.Teleport(Stand(a, b), 0);
            _dtT++; _dtOpened |= d.Open; var z = (b - a) with { Y = 0 }; float past = (at - d.GlobalPosition).Dot(z.Normalized()); _dtBest = Mathf.Max(_dtBest, past); bool thru = _dtOpened && _dtBest > 0.6f;
            if (CmdArgs.All.Contains("--doorwhy") && _dtT == 60)
                foreach (var w in _facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All.Where(w => w.G3.DistanceTo(d.GlobalPosition) < 6))
                    GD.Print($"[wp] {_dtI} {w.G3:0.00}{(w.Door != null ? $" DOOR {(_facility.DoorFor(w.Door) is { } wd ? $"open {wd.Open} button {wd.ByButton}" : "-")}" : "")} to player {w.G3.DistanceTo(_player.GlobalPosition):0.00} links {string.Join(" ", w.Connected.Where(c => c != null).Select(c => $"{c!.G3:0.0}"))}");
            if (CmdArgs.All.Contains("--doorwhy") && _dtT % 35 == 5 && _dtS is not NpcZombie) GD.Print($"[doorwhy] {_dtI} t{_dtT} at {at:0.00} door {d.GlobalPosition:0.00} open {d.Open} {d.OpenState:0} a {a:0.00} b {b:0.00} player {_player.GlobalPosition:0.00}");
            if (CmdArgs.All.Contains("--doorwhy") && _dtT % 70 == 5 && _dtS is NpcZombie dz) GD.Print($"[doorwhy] {_dtI} {dz.Why()} door {d.GlobalPosition} a {a} b {b} player {_player.GlobalPosition}");
            if (_dtT < 70 * (card ? 6 : 14) && !(thru && !card)) return; bool ok = card ? !_dtOpened : thru; if (ok) _dtOk++; else _dtBad++;
            GD.Print($"[doortest] {kind} {(card ? "card " + d.Data.KeyCard : "button")} door in {_facility.RoomAt(a)?.Template.Name ?? "-"}: {(_dtOpened ? "opened" : "stayed shut")}, from {a.DistanceTo(d.GlobalPosition):0.0} m, got {_dtBest:0.0} m past it in {_dtT / 70f:0.0} s: {(ok ? "right" : "WRONG")}");
            if (_dtS != null) { if (_events.Scp049 == _dtS) _events.Scp049 = null; _dtS.QueueFree(); _dtS = null; } d.SnapClosed();
        }
        if (++_dtI >= _dt.Count) { GD.Print($"[doortest] {kind}: {_dtOk} right, {_dtBad} wrong"); FastExit.Quit(GetTree()); return; }
        {
            var (_, a, b) = _dt[_dtI]; _dtT = 0; _dtOpened = false; _dtBest = -9; _player.Teleport(Stand(a, b), 0); _facility.PlayerRoom = _facility.RoomAt(b) ?? _facility.PlayerRoom; var s = a + Vector3.Up * 0.6f;
            if (kind == "200") m200!.TestGo(a, b); else if (kind == "080") m080!.TestGo(a, b);
            else if (kind == "0492") { var zo = new NpcZombie { Name = "SCP-049-2", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable, State = 2 }; AddChild(zo); zo.GlobalPosition = s; _dtS = zo; }
            else { var n = _events.Spawn049Public(new Vector3(s.X, s.Y, -s.Z) / M); n.State = 2; n.Idle = 0; _dtS = n; }
        }
    }
}
