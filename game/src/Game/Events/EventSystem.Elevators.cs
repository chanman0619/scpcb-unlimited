using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// UpdateElevators (MapSystem.bb): two elevator doors and two cabin pivots. Closing the open
/// door (or pressing the other floor's button) starts a 500-tick ride; whatever stands inside
/// the 280-unit cabin box (player, NPCs, items) is moved to the other cabin, and the other door
/// opens. Only the ignorerotation = True form is used by the ported events.
/// </summary>
public partial class EventSystem
{
    readonly Dictionary<EventInstance, AudioStreamPlayer?> _elevatorSfx = new();

    const float CabinHalf = 280 * RS;

    static bool InCabin(Vector3 b, Vector3 cabin) =>
        Mathf.Abs(b.X - cabin.X) < CabinHalf + 0.015f && Mathf.Abs(b.Z - cabin.Z) < CabinHalf + 0.015f && Mathf.Abs(b.Y - cabin.Y) < CabinHalf + 0.015f;

    /// <summary>The player's collider centre in Blitz units (feet + 0.3).</summary>
    Vector3 PlayerCollider => PB + new Vector3(0, 0.3f, 0);

    IEnumerable<CharacterBody3D> AllNpcs()
    {
        // from the lists they keep of themselves, never GetChildren: that's every stain and item in the facility, and the lifts ask each tick
        var root = GetParent(); var all = new List<CharacterBody3D>();
        foreach (var n in ScpNodes.Under(root)) if (n is CharacterBody3D cb) all.Add(cb);
        foreach (var h in NpcHuman.All) if (IsInstanceValid(h) && h.GetParent() == root) all.Add(h);
        foreach (var m in NpcMtf.All) if (IsInstanceValid(m) && m.GetParent() == root) all.Add(m);
        if (NpcCheck && ++_npcChecks % 70 == 0)
        {
            var old = new HashSet<CharacterBody3D>(); foreach (var c in root.GetChildren()) if (c is CharacterBody3D cb && cb is not ScpcbD.Player.PlayerController) old.Add(cb);
            GD.Print($"[npccheck] {all.Count} listed, {old.Count} by looking{(old.SetEquals(all) && old.Count == all.Count ? ", the same" : $", MISSING {string.Join(",", System.Linq.Enumerable.Except(old, all).Select(x => x.Name))} EXTRA {string.Join(",", System.Linq.Enumerable.Except(all, old).Select(x => x.Name))}")}");
        }
        return all;
    }
    static readonly bool NpcCheck = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--scpnodescheck") >= 0; int _npcChecks;

    /// <summary>Co-op: every living player standing in the cabin (alone: the player).</summary>
    List<ScpcbD.Player.PlayerController> PlayersInCabin(Vector3 cabin)
    {
        var list = new List<ScpcbD.Player.PlayerController>();
        foreach (var pl in ScpcbD.Player.Players.All.Count > 0 ? ScpcbD.Player.Players.All : new List<ScpcbD.Player.PlayerController> { Player })
            if (pl != null && IsInstanceValid(pl) && pl.KillTimer >= 0 && InCabin(B(pl.GlobalPosition) + new Vector3(0, 0.3f, 0), cabin)) list.Add(pl);
        return list;
    }

    /// <summary>Moves a node from cabin <paramref name="from"/> to cabin <paramref name="to"/>, keeping its offset.</summary>
    static Vector3 CabinMove(Vector3 b, Vector3 from, Vector3 to)
    {
        float x = Mathf.Clamp(b.X - from.X, -CabinHalf + 0.22f, CabinHalf - 0.22f);
        float z = Mathf.Clamp(b.Z - from.Z, -CabinHalf + 0.22f, CabinHalf - 0.22f);
        return new Vector3(to.X + x, 0.1f + to.Y + (b.Y - from.Y), to.Z + z);
    }

    float UpdateElevators(float state, DoorNode door1, DoorNode door2, Vector3 room1, Vector3 room2, EventInstance e, DoorNode? wanted = null, Shaft? shaft = null)
    {
        // co-op: anyone's press on either of its doors
        var pressed = Interaction?.PressedDoor;
        foreach (var pl in ScpcbD.Player.Players.All) if (pl.Act?.PressedDoor is { } pd && (pd == door1 || pd == door2)) pressed = pd;
        if (wanted != null) pressed = wanted;   // (somebody else's: the sub-levels' lifts)
        door1.IsElevatorDoor = 1;
        door2.IsElevatorDoor = 1;
        if (door1.Open && !door2.Open && door1.OpenState >= 180)
        {
            state = -1;
            door1.Locked = false;
            if (pressed == door2) door1.Use(null, false);
        }
        else if (door2.Open && !door1.Open && door2.OpenState >= 180)
        {
            state = 1;
            door2.Locked = false;
            if (pressed == door1) door2.Use(null, false);
        }
        else if (Mathf.Abs(door1.OpenState - door2.OpenState) < 0.2f)
        {
            door1.IsElevatorDoor = 2;
            door2.IsElevatorDoor = 2;
        }

        door1.Locked = true;
        door2.Locked = true;
        if (door1.Open)
        {
            door1.IsElevatorDoor = 3;
            if (PlayersInCabin(room1).Count > 0) { door1.Locked = false; door1.IsElevatorDoor = 1; }
        }
        if (door2.Open)
        {
            door2.IsElevatorDoor = 3;
            if (PlayersInCabin(room2).Count > 0) { door2.Locked = false; door2.IsElevatorDoor = 1; }
        }

        if (!door1.Open && !door2.Open)
        {
            door1.Locked = true;
            door2.Locked = true;
            if (door1.OpenState == 0 && door2.OpenState == 0)
            {
                bool down = state < 0; // riding from cabin 1 to cabin 2
                var from = down ? room1 : room2;
                var to = down ? room2 : room1;
                var arrive = down ? door2 : door1;
                var leave = down ? door1 : door2;
                state += down ? -1 : 1;
                // co-op (user 2026-12-21): everyone in the cabin rides, not only the player the event is about
                var riders = PlayersInCabin(from);
                bool inside = riders.Contains(Player); if (shaft == null) VisualStreamer.Expect("lift " + e.Name, inside && Mathf.Abs(state) < 499 ? new[] { Units.FromBlitz(to.X, to.Y, to.Z) } : null);
                if (inside)
                {
                    _elevatorSfx.TryGetValue(e, out var chn);
                    if (chn == null || !IsInstanceValid(chn) || !chn.Playing) _elevatorSfx[e] = Sfx.Play2D(this, "SFX\\General\\Elevator\\Moving.ogg");
                }
                foreach (var rp in riders) rp.CameraShake = Mathf.Sin(Mathf.DegToRad(Mathf.Abs(state) / 3f)) * 0.3f;
                if (Mathf.Abs(state) > 500)
                {
                    leave.Locked = true;
                    arrive.Locked = false;
                    state = 0;
                    foreach (var rp in riders)
                    {
                        if (shaft != null)
                        {
                            rp.Shift(shaft.Carry(rp.GlobalPosition, down) + new Vector3(0, 0.03f, 0), Mathf.DegToRad(down ? shaft.Turn : -shaft.Turn)); rp.DropSpeed = 0;
                            if (rp == Player) { Facility.UpdatePlayerRoom(Player.GlobalPosition); Sfx.Play2D(this, $"SFX\\Door\\ElevatorOpen{Rand(1, 3)}.ogg"); }
                            continue;
                        }
                        var np = CabinMove(B(rp.GlobalPosition) + new Vector3(0, 0.3f, 0), from, to) - new Vector3(0, 0.3f, 0);
                        rp.Teleport(Units.FromBlitz(np.X, np.Y, np.Z), rp.YawDeg * Mathf.Pi / 180f);
                        rp.DropSpeed = 0;
                        if (rp == Player) { Facility.UpdatePlayerRoom(Player.GlobalPosition); Sfx.Play2D(this, $"SFX\\Door\\ElevatorOpen{Rand(1, 3)}.ogg"); }
                    }
                    if (riders.Count > 0 && ScpcbD.Net.CoopNet.Log) GD.Print($"[elevator] {e.Name}: carried {string.Join(", ", riders.Select(r => r.Name))}");
                    foreach (var n in AllNpcs())
                    {
                        var nb = B(n.GlobalPosition);
                        if (!InCabin(nb, from)) continue;
                        var t = CabinMove(nb, from, to);
                        n.GlobalPosition = shaft != null ? shaft.Carry(n.GlobalPosition, down) : Units.FromBlitz(t.X, t.Y, t.Z);
                        n.Velocity = Vector3.Zero;
                        if (n is Npc173 s173) s173.IdleTimer = 10;
                    }
                    foreach (var it in Facility.Items)
                    {
                        if (!IsInstanceValid(it) || it.Data.Picked) continue;
                        var ib = B(it.GlobalPosition);
                        if (!InCabin(ib, from)) continue;
                        var t = CabinMove(ib, from, to);
                        it.GlobalPosition = shaft != null ? shaft.Carry(it.GlobalPosition, down) : Units.FromBlitz(t.X, t.Y, t.Z);
                    }
                    arrive.Use(null, false, riders.Count == 0);
                    leave.Open = false;
                    var beep = new Node3D { Position = Units.FromBlitz(from.X, from.Y, from.Z) };
                    AddChild(beep);
                    Sfx.Play3D(beep, "SFX\\General\\Elevator\\Beep.ogg", 4);
                    GetTree().CreateTimer(3).Timeout += beep.QueueFree;
                }
            }
        }
        return state;
    }

    /// <summary>Test (--netelevtest=room2tunnel|gateaentrance): the elevator's door on the floor where the cabin is, the
    /// far door, and both cabins (Blitz units).</summary>
    public (DoorNode here, DoorNode far, Vector3 cabin, Vector3 farCabin)? ElevatorForTest(string name)
    {
        if (Find(name) is not { } e) return null;
        var r = e.Room;
        DoorNode? d1, d2; System.Numerics.Vector3 o1, o2;
        if (name == "gateaentrance")
        {
            var gatea = Facility.FindRoom("gatea");
            if (gatea == null || !r.Objects.TryGetValue(0, out o1) || !gatea.Objects.TryGetValue(100, out o2)) return null;
            d1 = Facility.DoorFor(r.RoomDoors[0]); d2 = Facility.DoorFor(gatea.RoomDoors[1]);
        }
        else
        {
            if (!r.Objects.TryGetValue(2, out o1) || !r.Objects.TryGetValue(3, out o2)) return null;
            d1 = Facility.DoorFor(r.RoomDoors[0]); d2 = Facility.DoorFor(r.RoomDoors[1]);
        }
        if (d1 == null || d2 == null) return null;
        var c1 = new Vector3(o1.X, o1.Y, o1.Z); var c2 = new Vector3(o2.X, o2.Y, o2.Z);
        return d2.Open && !d1.Open ? (d2, d1, c2, c1) : (d1, d2, c1, c2);
    }

    /// <summary>UpdateElevators for room doors [a],[b] and room objects [oa],[ob].</summary>
    float Elevator(EventInstance e, float state, int a, int b, int oa, int ob)
    {
        var r = e.Room;
        var d1 = Facility.DoorFor(r.RoomDoors[a]);
        var d2 = Facility.DoorFor(r.RoomDoors[b]);
        if (d1 == null || d2 == null || !r.Objects.TryGetValue(oa, out var o1) || !r.Objects.TryGetValue(ob, out var o2)) return state;
        return UpdateElevators(state, d1, d2, new Vector3(o1.X, o1.Y, o1.Z), new Vector3(o2.X, o2.Y, o2.Z), e);
    }

    // ---------------------------------------------------------------- room2nuke, room3storage

    bool Room2Nuke(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom == r)
        {
            e.State2 = Elevator(e, e.State2, 0, 1, 4, 5);
            e.State = Facility.LeverByObj.TryGetValue((r, 1), out var l1) && l1.On ? 1 : 0;
        }
        if (e.State3 == 0)
        {
            // a dead Class-D by the elevator
            var o = Obj(e, 6);
            var n = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(o.X, 0.5f, o.Z));
            n.Yaw = r.Angle + 90;
            n.State = 3;
            n.SetFrame(40);
            n.IsDead = true;
            n.ChangeTexture(1); // body2.jpg
            e.State3 = 1;
        }
        return false;
    }

    readonly Dictionary<EventInstance, Npc939[]> _939s = new();

    /// <summary>room3storage: two elevators down to Storage Area 6, where three SCP-939 patrol
    /// (pivots 5-7, 10-12, 14-16); two levers open the far door; the pit below is fatal.</summary>
    /// <summary>The player down in a room3storage's Storage Area 6: below the elevator shafts, within its pivots' span.</summary>
    bool InStorageArea(RoomInstance r) => InStorageArea(r, PB);
    static bool InStorageArea(RoomInstance r, Vector3 p)
    {
        if (p.Y + 0.3f >= -4600 * RS || p.Y < -7000 * RS) return false;
        float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
        foreach (var (k, o) in r.Objects)
        {
            if (k < 1 || k > 23 || o.Y > -4000 * RS) continue;   // the lower elevators, the 939 pivots, the levers
            x0 = Mathf.Min(x0, o.X); x1 = Mathf.Max(x1, o.X); z0 = Mathf.Min(z0, o.Z); z1 = Mathf.Max(z1, o.Z);
        }
        return x0 <= x1 && p.X > x0 - 4 && p.X < x1 + 4 && p.Z > z0 - 4 && p.Z < z1 + 4;
    }

    bool Room3Storage(EventInstance e)
    {
        var r = e.Room;
        _939s.TryGetValue(e, out var n);
        void Park() { if (n != null) foreach (var x in n) x.State = 66; }
        // down in Storage Area 6 the player is this room's, whatever the room search last settled on: far below
        // every room it can stick to another one (a save in the tunnels said "start"), and then the elevators, the
        // section levers and the 939s all stood still (user 2026-12-16: "trapped again")
        if (PlayerRoom != r && InStorageArea(r)) { Facility.PlayerRoom = r; PlayerRoom = r; }
        // (co-op: the others down there too - each one's own room)
        foreach (var pl in ScpcbD.Player.Players.All) if (pl.Room != r && ScpcbD.Player.Players.Usable(pl, true) && InStorageArea(r, B(pl.GlobalPosition))) pl.Room = r;
        if (PlayerRoom != r) { Park(); return false; }
        e.State2 = Elevator(e, e.State2, 0, 1, 0, 1);
        e.State3 = Elevator(e, e.State3, 2, 3, 2, 3);
        if (PB.Y + 0.3f >= -4600 * RS) { e.State = 0; Park(); return false; }
        ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A939);

        if (Audio != null) Audio.EventMusic = 7;
        if (n == null)
        {
            // QuickLoadEvents: three instances
            n = new Npc939[3];
            for (int i = 0; i < 3; i++)
            {
                n[i] = new Npc939 { Name = $"SCP-939-{(i == 0 ? 53 : i == 1 ? 89 : 96)}", Player = Player, Facility = Facility, Room = r, Voice = i, ProcessMode = ProcessModeEnum.Pausable };
                GetParent().AddChild(n[i]);
            }
            _939s[e] = n;
        }
        if (e.State == 0)
        {
            (int obj, int s2, int prev)[] spots = { (4, 5, 7), (9, 10, 12), (13, 14, 16) };
            for (int i = 0; i < 3; i++)
            {
                var o = Obj(e, spots[i].obj);
                n[i].PlaceAt(o + new Vector3(0, 0.2f, 0));
                n[i].State = 2; n[i].State2 = spots[i].s2; n[i].PrevState = spots[i].prev;
            }
            e.State = 1;
        }
        // parked (State 66) while the player was elsewhere, or saved parked: back on patrol now the player is down here
        foreach (var x in n) if (x.State >= 66) { x.State = 2; x.Velocity = Vector3.Zero; }
        var door = Facility.DoorFor(r.RoomDoors[4]);
        var l0 = Facility.LeverByObj.GetValueOrDefault((r, 21));
        var l1 = Facility.LeverByObj.GetValueOrDefault((r, 23));
        if (door != null)
        {
            if (!door.Open && ((l0?.On ?? false) || (l1?.On ?? false)))
            {
                door.Open = true;
                Sfx.Play3D(door, "SFX\\Door\\Door2Open1_dist.ogg", 400);
            }
            if (l0 != null) l0.Locked = door.Open;
            if (l1 != null) l1.Locked = door.Open;
        }
        n[0].IgnorePlayer = false; n[2].IgnorePlayer = false;
        switch (Facility.CheckTriggers(r, Player))
        {
            case "939-1_fix": n[0].IgnorePlayer = true; break;
            case "939-3_fix": n[2].IgnorePlayer = true; break;
        }
        // the pit, for whoever falls in it
        foreach (var pl in ScpcbD.Player.Players.All.Count > 0 ? ScpcbD.Player.Players.All.ToArray() : new[] { Player })
            if (pl.Room == r && B(pl.GlobalPosition).Y + 0.3f < -6400 * RS && pl.KillTimer >= 0 && pl.FallTimer >= 0)
                using (ScpcbD.Player.Players.FocusOn(pl))
                {
                    Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\Impact.ogg");
                    pl.Kill("");
                }
        return false;
    }
}
