using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>Test (--nettunnels[=room], host and joiner; player report 2026-12-22 "939's tunnels do not work"): every place
/// under or over the map that is reached by an elevator (SCP-939's storage area, the maintenance tunnels, SCP-049's),
/// both elevators of each: the joined player rides alone while the host stays upstairs, and what the event does with
/// them down there. Alone (no co-op) the player rides. The joiner's side logs what its own machine has under its feet.</summary>
public partial class GameRoot
{
    static readonly string? TunnelArg = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--nettunnels"));
    readonly List<(RoomInstance r, int up, int low, int upObj, int lowObj)> _tt = new();
    int _ttI = -1, _ttT; string _ttNote = ""; Vector3[] _tt939 = System.Array.Empty<Vector3>(); bool _ttBad;

    static Vector3 Bz(Vector3 g) => new(g.X / Units.BlitzToMeters, g.Y / Units.BlitzToMeters, -g.Z / Units.BlitzToMeters);
    static Vector3 Bz(System.Numerics.Vector3 o) => new(o.X, o.Y, o.Z);

    /// <summary>What is under a player's feet here: metres to the floor and what it belongs to.</summary>
    string Underfoot(Vector3 at)
    {
        var h = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(at + Vector3.Up * 0.5f, at + Vector3.Down * 6, 1u));
        if (h.Count == 0) return "NO FLOOR";
        var n = h["collider"].AsGodotObject() as Node; string own = "?";
        for (var q = n; q != null; q = q.GetParent()) if (q.Name.ToString().StartsWith("Tunnel") || q.HasMeta("room_index") || q is DoorNode) { own = q.Name; break; }
        return $"floor {((Vector3)h["position"]).Y - at.Y:0.00} m [{own}]";
    }

    /// <summary>Test (--tunnellook[=DIR]): the player stood at every spot below or above the floor in each place reached by an
    /// elevator, without night vision: is the room drawn there? With DIR a picture of each (needs a window). --nofit = before the fix.</summary>
    List<(RoomInstance r, Vector3 at)>? _tl; int _tlT, _tlBad;
    void TunnelLookTick()
    {
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--tunnellook")) is not { } arg || _frames < 60) return;
        if (_tl == null)
        {
            _tl = new();
            foreach (var r in _facility.Layout.Rooms.Where(r => r.Template.Name is "room3storage" or "room049" or "room2tunnel"))
            {
                foreach (var w in r.Waypoints) if (Mathf.Abs(w.Y - r.Y) > 4) _tl.Add((r, new Vector3(w.X, w.Y, w.Z)));
                foreach (var (k, o) in r.Objects) if (o.Y - r.Y < -10 && (r.Template.Name != "room3storage" || k is >= 1 and <= 16)) _tl.Add((r, Bz(o)));
            }
        }
        int i = _tlT / 90, t = _tlT++ % 90;
        if (i >= _tl.Count) { GD.Print($"[tunnellook] {_tl.Count} spots, {_tlBad} where the room isn't drawn"); GetTree().Quit(); return; }
        var (room, at) = _tl[i];
        if (t == 0)
        {
            var space = GetWorld3D().DirectSpaceState; var g = Units.FromBlitz(at.X, at.Y + 0.3f, at.Z);
            // facing the longest way ahead
            float best = -1, yaw = 0;
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.Pi / 8; var h = space.IntersectRay(ScpcbD.Core.Ray.Q(g + Vector3.Up, g + Vector3.Up - new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 40, 1u));
                float d = h.Count == 0 ? 0 : ((Vector3)h["position"]).DistanceTo(g + Vector3.Up);
                if (d > best) { best = d; yaw = a; }
            }
            _player.Teleport(g, yaw); _player.PitchDeg = -4;
        }
        _player.WearingNightVision = 0; _player.BlinkTimer = 500;
        if (t != 80) return;
        bool drawn = _facility.RoomNodes[room].Visible;
        if (!drawn) _tlBad++;
        GD.Print($"[tunnellook] {i:00} {room.Template.Name}#{room.Index} at {at:0.0}: {(drawn ? "drawn" : "NOT DRAWN")}, view {_player.Camera.Far:0} m");
        if (arg.Contains('=')) GetViewport().GetTexture().GetImage().SavePng($"{arg[13..]}/{i:00}_{room.Template.Name}.png");
    }

    void TunnelTestTick()
    {
        if (TunnelArg == null) return;
        if (CoopNet.IsClient)
        {
            if (_frames % 140 == 0 && Mathf.Abs(_player.GlobalPosition.Y) > 6)
            {
                var here = _player.GlobalPosition;
                int vis = GetTree().Root.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Count(m => m.IsVisibleInTree() && (m.GlobalTransform * m.GetAabb()).Grow(1).HasPoint(here));
                GD.Print($"[tunnels] JOINER at {Bz(here):0.0} room {_player.Room?.Template.Name}, {Underfoot(here)}, {vis} meshes round it");
            }
            return;
        }
        var pc = CoopNet.Active ? _remotes.Values.FirstOrDefault(r => r.Pc != null)?.Pc : _player;
        if (pc == null || _frames < (CoopNet.Active ? 500 : 150)) return;
        if (_ttI < 0)
        {
            string? only = TunnelArg.Contains('=') ? TunnelArg[(TunnelArg.IndexOf('=') + 1)..] : null;
            int side = -1;   // =room/2: only that elevator
            if (only != null && only.Contains('/')) { side = int.Parse(only[(only.IndexOf('/') + 1)..]); only = only[..only.IndexOf('/')]; }
            foreach (var r in _facility.Layout.Rooms)
            {
                if (only != null && r.Template.Name != only) continue;
                if (r.Template.Name is "room3storage" or "room049") { _tt.Add((r, 0, 1, 0, 1)); _tt.Add((r, 2, 3, 2, 3)); }
                else if (r.Template.Name == "room2tunnel") { _tt.Add((r, 0, 1, 2, 3)); _tt.Add((r, 2, 3, 4, 5)); }
            }
            if (side >= 0) _tt.RemoveAll(q => q.up != side);
            GD.Print($"[tunnels] seed '{_facility.Layout.Seed}': {string.Join(" ", _tt.Select(x => $"{x.r.Template.Name}#{x.r.Index}/{x.up}"))}");
            _ttI = 0; _ttT = 0;
        }
        if (_ttI >= _tt.Count) { if (_ttT++ == 0) { GD.Print($"[tunnels] done: {(_ttBad ? "PROBLEMS" : "all good")}"); } if (_ttT == 70 && CmdArgs.All.Contains("--nettunnels-quit")) GetTree().Quit(); return; }
        var c = _tt[_ttI]; int t = _ttT++;
        var mid = Units.FromBlitz(c.r.X, c.r.Y + 0.2f, c.r.Z);
        DoorNode? D(int i) => _facility.DoorFor(c.r.RoomDoors[i]);
        string tag = $"{c.r.Template.Name}#{c.r.Index} elevator {c.up}";
        void Bad(string s) { _ttBad = true; GD.Print($"[tunnels] BAD {tag}: {s}"); }
        if (t == 0) { _player.Teleport(mid, 0); if (pc != _player) pc.Teleport(mid + Vector3.Right * 0.4f, 0); }
        if (t == 100)
        {
            var up = D(c.up); var low = D(c.low);
            if (up == null || low == null || !c.r.Objects.ContainsKey(c.upObj) || !c.r.Objects.ContainsKey(c.lowObj)) { Bad($"not set up: doors {up != null}/{low != null} cabins {c.r.Objects.ContainsKey(c.upObj)}/{c.r.Objects.ContainsKey(c.lowObj)}"); _ttI++; _ttT = 0; return; }
            if (!up.Open) { low.Open = false; up.Open = true; }
        }
        if (t == 130) { var a = Bz(c.r.Objects[c.upObj]); pc.Teleport(Units.FromBlitz(a.X, a.Y - 0.6f, a.Z), 0); }
        if (t == 160) { var up = D(c.up)!; if (up.Open) up.Use(null, false); if (up.Open) Bad($"upper door won't shut (locked {up.Locked})"); }
        if (t > 160 && t < 1100)
        {
            var far = Bz(c.r.Objects[c.lowObj]);
            if (Bz(pc.GlobalPosition).DistanceTo(far) < 2) { _ttNote = $"rode in {(t - 160) / 70f:0.0} s"; _ttT = 1200; }
            else if (t == 1099) { Bad($"never arrived: rider at {Bz(pc.GlobalPosition):0.0}, cabin {far:0.0}, player rooms {_player.Room?.Template.Name}/{pc.Room?.Template.Name}, doors {D(c.up)!.Open}/{D(c.low)!.Open}"); _ttI++; _ttT = 0; }
            return;
        }
        if (t is >= 1200 and < 1240 && t % 4 == 0 && pc.GlobalPosition.Y < Units.FromBlitz(0, Bz(c.r.Objects[c.lowObj]).Y - 2, 0).Y) GD.Print($"[tunnels] {tag}: falling t {t} at {Bz(pc.GlobalPosition):0.0}, {Underfoot(pc.GlobalPosition)}");
        // down there (1200+): out of the cabin's door, and is the place alive?
        if (c.r.Template.Name == "room3storage")
        {
            var n9 = GetChildren().OfType<ScpcbD.World.Npcs.Npc939>().Where(n => n.Room == c.r).ToList();
            if (t == 1340) _tt939 = n9.Select(n => n.GlobalPosition).ToArray();
            if (t == 1340 && !_facility.DoorFor(c.r.RoomDoors[4])!.Open && _facility.LeverByObj.TryGetValue((c.r, 21), out var lv)) { lv.Pitch = 80; lv.Refresh(); GD.Print($"[tunnels] {tag}: lever thrown, on {lv.On}"); }
            // the host off upstairs: next door
            if (t == 1550)
            {
                int moved = n9.Where((n, i) => i < _tt939.Length && n.GlobalPosition.DistanceTo(_tt939[i]) > 0.3f).Count();
                string s = $"939s {n9.Count} [{string.Join(" ", n9.Select(n => n.State.ToString("0")))}] moved {moved}; lever door {(D(4)?.Open == true ? "open" : "SHUT")}";
                if (n9.Count != 3 || moved == 0 || D(4)?.Open != true) Bad(s); else GD.Print($"[tunnels] {tag}: {s}");
                if (pc != _player && c.r.Adjacent.FirstOrDefault(a => a != null) is { } nx) _player.Teleport(Units.FromBlitz(nx.X, nx.Y + 0.2f, nx.Z), 0);
                _tt939 = n9.Select(n => n.GlobalPosition).ToArray();
            }
            if (t == 1760 && pc != _player)
            {
                int moved = n9.Where((n, i) => i < _tt939.Length && n.GlobalPosition.DistanceTo(_tt939[i]) > 0.3f).Count();
                string s = $"host next door ({_player.Room?.Template.Name}): 939s [{string.Join(" ", n9.Select(n => n.State.ToString("0")))}] moved {moved}";
                if (moved == 0) Bad(s); else GD.Print($"[tunnels] {tag}: {s}");
            }
        }
        if (t == 1500)
        {
            var b = Bz(pc.GlobalPosition); var far = Bz(c.r.Objects[c.lowObj]);
            string s = $"{_ttNote}, now {b:0.0} (cabin {far:0.0}) room {pc.Room?.Template.Name}#{pc.Room?.Index}, {Underfoot(pc.GlobalPosition)}, lower door open {D(c.low)!.Open}";
            if (pc.Room != c.r || b.DistanceTo(far) > 3 || Underfoot(pc.GlobalPosition) == "NO FLOOR" || !D(c.low)!.Open) Bad(s); else GD.Print($"[tunnels] {tag}: {s}");
        }
        if (t >= (c.r.Template.Name != "room3storage" ? 1505 : pc == _player ? 1555 : 1800)) { _ttI++; _ttT = 0; }
    }
}
