using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Sim;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// The maintenance tunnels (UpdateEvents Case "room2tunnel"): the elevators in room2tunnel go up
/// to a maze generated the first time you enter, from its own seed (GenerateSeedNumber of the map
/// seed): a 19x19 grid of 2-unit tunnel pieces at y = 8 above the room (mt1/mt2/mt2c/mt3/mt4, the
/// two elevator ends and the generator room with SCP-500-01 and night vision goggles). Going up
/// brings two SCP-966 instances and SCP-106 out of the floor by the nearer elevator.
/// </summary>
public partial class EventSystem
{
    const int GridSz = 19;

    sealed class TunnelGrid
    {
        public readonly int[] Grid = new int[GridSz * GridSz];
        public readonly int[] Angles = new int[GridSz * GridSz];
        public readonly Node3D?[] Entities = new Node3D?[GridSz * GridSz];
        public readonly Waypoint?[] Waypoints = new Waypoint?[GridSz * GridSz];
    }

    readonly Dictionary<EventInstance, TunnelGrid> _tunnels = new();
    static readonly string[] TunnelMeshes = { "mt1", "mt2", "mt2c", "mt3", "mt4", "mt_elevator", "mt_generator" };
    readonly Dictionary<string, Node3D?> _tunnelProtos = new();

    // the tunnel pieces' prototypes live outside the tree: freed with the scene (they were orphaned on every load)
    public override void _ExitTree()
    {
        foreach (var p in _tunnelProtos.Values) if (p != null && IsInstanceValid(p)) p.Free();
        _tunnelProtos.Clear();
    }

    bool InTunnels(EventInstance e, Vector3 b) =>
        b.Y >= 8 && b.Y <= 12 && b.X >= e.Room.X - 6 && b.X <= e.Room.X + 2 * GridSz + 6 && b.Z >= e.Room.Z - 6 && b.Z <= e.Room.Z + 2 * GridSz + 6;

    /// <summary>The first lines of the event: inside the maze's box, PlayerRoom is room2tunnel.</summary>
    void TunnelPlayerRoom()
    {
        var pc = PC;
        if (pc.Y < 8 || pc.Y > 12) return;
        foreach (var e in _events)
            if (e.Name == "room2tunnel" && InTunnels(e, pc)) { PlayerRoom = e.Room; Facility.PlayerRoom = e.Room; return; }
    }

    Node3D? TunnelPiece(int i)
    {
        string name = TunnelMeshes[i];
        if (!_tunnelProtos.TryGetValue(name, out var proto))
        {
            var path = GamePaths.Resolve($"GFX\\map\\{name}.rmesh");
            proto = System.IO.File.Exists(path) ? RMeshBuilder.Build(RMesh.Load(path), path, name) : null;
            _tunnelProtos[name] = proto;
        }
        return proto?.Duplicate() as Node3D;
    }

    /// <summary>The maintenance tunnels from the map's seed. geometryOnly (a co-op joiner, 2026-12-21: the host builds the
    /// tunnels when someone first goes up, and a joiner riding the elevator up fell through a floor that wasn't there on
    /// their machine): the same pieces in the same places, without the items, doors and waypoints the host's game owns.
    /// Every random draw still happens, so the maze comes out the same.</summary>
    TunnelGrid GenerateTunnels(EventInstance e, bool geometryOnly = false)
    {
        var r = e.Room;
        var tg = new TunnelGrid();
        var g = tg.Grid;
        var rng = new BlitzRandom(BlitzRandom.SeedFromString(Facility.Layout.Seed));
        int Rnd01() => rng.Rand(0, 1);

        int dir = Rnd01() << 1;
        int ix = GridSz / 2 + rng.Rand(-2, 2), iy = GridSz / 2 + rng.Rand(-2, 2);
        g[ix + iy * GridSz] = 1;
        if (dir == 2) g[ix + 1 + iy * GridSz] = 1; else g[ix - 1 + iy * GridSz] = 1;
        int count = 2;
        while (count < 100)
        {
            int steps = rng.Rand(1, 5) << rng.Rand(1, 2);
            for (int i = 1; i <= steps; i++)
            {
                bool ok = true;
                switch (dir)
                {
                    case 0: if (ix < GridSz - 2 - i % 2) ix++; else ok = false; break;
                    case 1: if (iy < GridSz - 2 - i % 2) iy++; else ok = false; break;
                    case 2: if (ix > 1 + i % 2) ix--; else ok = false; break;
                    case 3: if (iy > 1 + i % 2) iy--; else ok = false; break;
                }
                if (!ok) break;
                if (g[ix + iy * GridSz] == 0) { g[ix + iy * GridSz] = 1; count++; }
            }
            dir += (Rnd01() << 1) - 1;
            while (dir < 0) dir += 4;
            while (dir > 3) dir -= 4;
        }
        int G(int i) => i >= 0 && i < g.Length ? g[i] : 0;
        int B(bool v) => v ? 1 : 0;
        // count each cell's neighbours (CB updates the grid in place while it counts)
        for (iy = 0; iy < GridSz; iy++)
            for (ix = 0; ix < GridSz; ix++)
                if (g[ix + iy * GridSz] > 0)
                    g[ix + iy * GridSz] = B(G(ix + (iy + 1) * GridSz) > 0) + B(G(ix + (iy - 1) * GridSz) > 0) + B(G(ix + 1 + iy * GridSz) > 0) + B(G(ix - 1 + iy * GridSz) > 0);
        // the generator room: off the first column that has a tunnel
        int maxX = GridSz - 1;
        for (ix = 0; ix <= maxX; ix++)
        {
            bool canRetry = false;
            for (iy = 0; iy < GridSz; iy++)
            {
                if (G(ix + 1 + iy * GridSz) <= 0) continue;
                maxX = ix;
                if (G(ix + 1 + (iy + 1) * GridSz) < 3 && G(ix + 1 + (iy - 1) * GridSz) < 3)
                {
                    canRetry = true;
                    if (Rnd01() == 1)
                    {
                        g[ix + 1 + iy * GridSz]++;
                        g[ix + iy * GridSz] = 7;
                        canRetry = false;
                        break;
                    }
                }
            }
            if (canRetry) ix--;
        }
        // the two elevator ends: straight pieces with no junction next to them
        int firstX = -1, firstY = -1, lastX = -1, lastY = -1;
        for (iy = 0; iy < GridSz; iy++)
            for (ix = 0; ix < GridSz; ix++)
            {
                if (g[ix + iy * GridSz] != 2) continue;
                bool straight = (G(ix + 1 + iy * GridSz) > 0 && G(ix - 1 + iy * GridSz) > 0) || (G(ix + (iy + 1) * GridSz) > 0 && G(ix + (iy - 1) * GridSz) > 0);
                if (!straight) continue;
                bool quiet = G(ix - 1 + iy * GridSz) < 3 && G(ix + 1 + iy * GridSz) < 3 && G(ix + (iy - 1) * GridSz) < 3 && G(ix + (iy + 1) * GridSz) < 3
                          && G(ix - 1 + (iy - 1) * GridSz) < 1 && G(ix + 1 + (iy - 1) * GridSz) < 1 && G(ix - 1 + (iy + 1) * GridSz) < 1;
                if (!quiet) continue;
                if (firstX == -1 || firstY == -1) { firstX = ix; firstY = iy; }
                lastX = ix; lastY = iy;
            }

        var waypoints = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState);
        for (iy = 0; iy < GridSz; iy++)
            for (ix = 0; ix < GridSz; ix++)
            {
                int idx = ix + iy * GridSz;
                if (g[idx] <= 0) continue;
                int mesh = 0, angle = 0;
                switch (g[idx])
                {
                    case 1: case 7:
                        mesh = g[idx] - 1;
                        angle = G(ix + 1 + iy * GridSz) > 0 ? 1 : G(ix - 1 + iy * GridSz) > 0 ? 3 : G(ix + (iy + 1) * GridSz) > 0 ? 2 : 0;
                        break;
                    case 2:
                        if ((ix == firstX && iy == firstY) || (ix == lastX && iy == lastY)) g[idx] = 6;
                        if (G(ix + 1 + iy * GridSz) > 0 && G(ix - 1 + iy * GridSz) > 0) { mesh = g[idx] - 1; angle = Rnd01() * 2 + 1; }
                        else if (G(ix + (iy + 1) * GridSz) > 0 && G(ix + (iy - 1) * GridSz) > 0) { mesh = g[idx] - 1; angle = Rnd01() * 2; }
                        else
                        {
                            mesh = g[idx];
                            int ia = G(ix + (iy + 1) * GridSz), ib = G(ix + (iy - 1) * GridSz), ic = G(ix + 1 + iy * GridSz), id = G(ix - 1 + iy * GridSz);
                            angle = ia > 0 && ic > 0 ? 0 : ia > 0 && id > 0 ? 1 : ib > 0 && ic > 0 ? 3 : 2;
                        }
                        if (ix == firstX && iy == firstY) g[idx] = 5;
                        break;
                    case 3:
                    {
                        mesh = 3;
                        int ia = G(ix + (iy + 1) * GridSz), ib = G(ix + (iy - 1) * GridSz), ic = G(ix + 1 + iy * GridSz), id = G(ix - 1 + iy * GridSz);
                        angle = ia > 0 && ic > 0 && id > 0 ? 1 : ib > 0 && ic > 0 && id > 0 ? 3 : ic > 0 && ia > 0 && ib > 0 ? 0 : 2;
                        break;
                    }
                    case 4: mesh = 4; angle = rng.Rand(0, 3); break;
                }
                tg.Angles[idx] = angle;
                float yaw = angle * 90f;
                float tx = r.X + ix * 2f, tz = r.Z + iy * 2f;
                var piece = TunnelPiece(Mathf.Clamp(mesh, 0, 6));
                if (piece != null)
                {
                    piece.Position = Units.FromBlitz(tx, 8, tz);
                    piece.Rotation = new Vector3(0, Mathf.DegToRad(yaw), 0);
                    piece.Visible = false;
                    piece.Name = $"Tunnel{r.Index}_{idx}";   // (co-op: a joined player builds its own - EventPropSync leaves these)
                    AddChild(piece);
                    tg.Entities[idx] = piece;
                }
                float cs = Mathf.Cos(Mathf.DegToRad(yaw)), sn = Mathf.Sin(Mathf.DegToRad(yaw));
                if (g[idx] == 7 && geometryOnly) { rng.Rand(360); rng.Rand(360); }   // CreateItem's turns
                else if (g[idx] == 7)
                {
                    // the generator room's SCP-500-01 and night vision goggles (CreateItem turns each with a Rand)
                    var pill = Facility.ItemFactory.Create("SCP-500-01", "scp500", tx + cs * -208 * RS - sn * 1226 * RS, 8 + 80 * RS, tz + sn * -208 * RS + cs * 1226 * RS, rng);
                    Facility.AddItemNodePublic(pill);
                    var nv = Facility.ItemFactory.Create("Night Vision Goggles", "nvgoggles", tx - sn * 504 * RS + cs * 16 * RS, 8 + 80 * RS, tz + cs * 504 * RS + sn * 16 * RS, rng);
                    Facility.AddItemNodePublic(nv);
                }
                if (g[idx] == 5 || g[idx] == 6)
                {
                    // an elevator end: its door, and the pivot inside the cabin
                    var d = new DoorInstance
                    {
                        Index = -1, Level = r.Zone, X = tx + cs * 240 * RS, Y = 8, Z = tz + sn * 240 * RS, Angle = yaw + 90, Room = r, Kind = 3, Model = 3,
                    };
                    d.ButtonPos[0] = new System.Numerics.Vector3(d.X, d.Y, d.Z) + MapGenerator.RotY(new System.Numerics.Vector3(0.6f, 0.7f, -0.1f), d.Angle) + new System.Numerics.Vector3(cs * 0.05f, 0, sn * 0.05f);
                    d.ButtonPos[1] = new System.Numerics.Vector3(d.X, d.Y, d.Z) + MapGenerator.RotY(new System.Numerics.Vector3(-0.6f, 0.7f, 0.1f), d.Angle);
                    d.ButtonYaw[0] = d.Angle; d.ButtonYaw[1] = 180 + d.Angle;
                    rng.Rand(8); // CreateDoor's "Rand(8) = 1" auto-close draw
                    if (geometryOnly) goto next;
                    var cabin = new System.Numerics.Vector3(tx + cs * 552 * RS, 8 + 240 * RS, tz + sn * 552 * RS);
                    int doorSlot = g[idx] == 6 ? 1 : 3, partner = g[idx] == 6 ? 0 : 2, cabinObj = g[idx] == 6 ? 3 : 5, endObj = g[idx] == 6 ? 1 : 0;
                    if (r.RoomDoors[doorSlot] == null)
                    {
                        d.Open = !(Facility.DoorFor(r.RoomDoors[partner])?.Open ?? false);
                        r.RoomDoors[doorSlot] = d;
                        Facility.AddRuntimeDoor(d);
                    }
                    if (!r.Objects.ContainsKey(cabinObj))
                    {
                        r.Objects[cabinObj] = cabin;
                        r.Objects[endObj] = new System.Numerics.Vector3(tx, 8, tz);
                    }
                }
                next:
                if (geometryOnly) continue;
                // waypoints along the tunnels (with CB's one-sided links where its loops check the wrong node)
                var w = new Waypoint { B = new Vector3(tx, 8.2f, tz), Room = r };
                waypoints.All.Add(w);
                tg.Waypoints[idx] = w;
                void Link(Waypoint a, Waypoint b2, bool bugged)
                {
                    float dist = a.B.DistanceTo(b2.B);
                    for (int i = 0; i <= 3; i++)
                    {
                        if (a.Connected[i] == b2) break;
                        if (a.Connected[i] == null) { a.Connected[i] = b2; a.Dist[i] = dist; break; }
                    }
                    for (int i = 0; i <= 3; i++)
                    {
                        if (b2.Connected[i] == a) break;
                        if ((bugged ? a : b2).Connected[i] == null) { b2.Connected[i] = a; b2.Dist[i] = dist; break; }
                    }
                }
                if (iy < GridSz - 1 && tg.Waypoints[ix + (iy + 1) * GridSz] is { } up) Link(w, up, false);
                if (iy > 0 && tg.Waypoints[ix + (iy - 1) * GridSz] is { } down) Link(w, down, true);
                if (ix > 0 && tg.Waypoints[ix - 1 + iy * GridSz] is { } left) Link(w, left, true);
                if (ix < GridSz - 1 && tg.Waypoints[ix + 1 + iy * GridSz] is { } right) Link(w, right, true);
            }
        if (geometryOnly) return tg;
        if (firstX >= 0) r.Objects[0] = new System.Numerics.Vector3(r.X + firstX * 2f, 8, r.Z + firstY * 2f);
        if (lastX >= 0) r.Objects[1] = new System.Numerics.Vector3(r.X + lastX * 2f, 8, r.Z + lastY * 2f);
        // items already lying in the tunnels' box are lifted clear of the new floor
        foreach (var it in Facility.Items)
        {
            var ib = new Vector3(it.Data.X, it.Data.Y, it.Data.Z);
            if (!it.Data.Picked && InTunnels(e, ib)) { it.Data.Y += 0.3f; it.GlobalPosition += new Vector3(0, 0.3f * K, 0); }
        }
        return tg;
    }

    /// <summary>A co-op joiner (no events of its own): the tunnels' pieces built and shown as the host's game does.</summary>
    void JoinerTunnels()
    {
        foreach (var e in _events)
        {
            if (e.Name != "room2tunnel") continue;
            _tunnels.TryGetValue(e, out var tg);
            if (PlayerRoom != e.Room) { if (tg != null) foreach (var n in tg.Entities) if (n != null) n.Visible = false; continue; }
            if (tg == null) { _tunnels[e] = tg = GenerateTunnels(e, geometryOnly: true); GD.Print("[net] the maintenance tunnels built here"); }
            bool up = PC.Y > 4;
            foreach (var n in tg.Entities) if (n != null) n.Visible = up;
        }
    }

    bool Room2Tunnel(EventInstance e)
    {
        var r = e.Room;
        _tunnels.TryGetValue(e, out var tg);
        // shown to the player at this screen when they are up there (co-op: the event may be about somebody else)
        if (tg != null)
        {
            var me = ScpcbD.Player.Players.Local ?? Player;
            bool shown = InTunnels(e, B(me.GlobalPosition) + new Vector3(0, 0.3f, 0));
            foreach (var n in tg.Entities) if (n != null) n.Visible = shown;
        }
        if (PlayerRoom != r) return false;
        if (tg == null) _tunnels[e] = tg = GenerateTunnels(e);

        bool up = PC.Y > 4;
        if (up)
        {
            if (Audio != null) Audio.EventMusic = 7;
            if (e.State == 0)
            {
                e.State = 2;
                int end = PC.DistanceTo(Obj(e, 0)) < PC.DistanceTo(Obj(e, 1)) ? 0 : 1;
                var o = Obj(e, end);
                if (!WorldState.Contained106 && Scp106 is { } s)
                {
                    // SCP-106 comes up through the floor by the nearer elevator
                    Decals.Spawn(this, 0, new Vector3(o.X, o.Y + 0.05f, o.Z), 90, Rand(360), 0, 0.05f, 0.8f)?.Grow(0.001f);
                    s.B = new Vector3(o.X, PC.Y - 3, o.Z);
                    s.AnimateExt(110, 110, 0, false);
                    s.State = -0.1f;
                    s.PrevY = PC.Y;
                }
                for (int i = 0; i <= 1; i++)
                {
                    Waypoint? spawn = null;
                    for (int x = (int)(i * (GridSz * GridSz / 5f)); x <= GridSz * GridSz - 1; x++)
                        if (Rand(2) == 1 && tg.Waypoints[x] != null) { spawn = tg.Waypoints[x]; break; }
                    if (spawn != null) SpawnNpc<Npc966>(spawn.B, "SCP-966");
                }
            }
        }
        e.State2 = Elevator(e, e.State2, 0, 1, 2, 3);
        e.State3 = Elevator(e, e.State3, 2, 3, 4, 5);
        return false;
    }
}
