using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The population kept up (user 2026-12-26: "besides the initial spawn of the population using the players settings keep the
/// population at 10 for each faction by randomly spawning a new npc at a random point on the map some distance from the
/// player"; 2026-12-28: "keep the population kept for all factions to its set amount at all times giving random respawns to npcs
/// when they are dead"). Whenever fewer of a faction are left alive in the facility than its setting (ClassDCount and the others,
/// kept in the save), one more turns up in a random ordinary room, well away from every player and out of their sight. Only the host does this; joined players get the new people like any NPC.
/// </summary>
public static partial class Population
{
    /// <summary>How many of a faction this game keeps alive: its setting.</summary>
    public static int KeepAt(HumanRole r) => r switch { HumanRole.ClassD => ClassDCount, HumanRole.Guard => GuardCount, HumanRole.Scientist => ScientistCount, _ => 0 };
    /// <summary>How far from every player a new arrival has to be (metres; a room is about 16 m across).</summary>
    const float ArrivalDistance = 40;
    /// <summary>One arrival at a time, this many ticks apart: a facility short of a dozen people fills up over a minute or so, not in a frame.</summary>
    const int ArrivalEvery = 70 * 3;
    /// <summary>With people always arriving, bodies would pile up without end: past this many, the oldest far from every player goes.</summary>
    const int BodiesKept = 40;

    static float _arrivalT;
    static ulong _arrivalMap;
    static List<(RoomInstance room, List<Waypoint> at)>? _arrivalRooms;
    static readonly List<NpcHuman> _bodies = new();
    static readonly bool ArrivalLog = CmdArgs.All.Contains("--arrivallog");
    static readonly bool ArrivalOff = CmdArgs.All.Contains("--no-arrivals") || CmdArgs.All.Any(a => a.StartsWith("--groupscene=") || a.StartsWith("--containtest="));
    static readonly float ArrivalSpeed = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--arrivalspeed=")) is { } s ? float.Parse(s[15..], System.Globalization.CultureInfo.InvariantCulture) : 1;

    static readonly int PopKill = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--popkill=")) is { } pk ? int.Parse(pk[10..]) : 0; static int _popKillT;
    /// <summary>In the facility and one of the living: not a body, not taken by an SCP, not SCP-035's host.</summary>
    static bool Counts(NpcHuman h, HumanRole role) => GodotObject.IsInstanceValid(h) && !h.IsQueuedForDeletion() && h.Autonomous && h.Role == role && !h.IsDead && !h.Vanished && !h.Is035;
    public static int Alive(HumanRole role) => NpcHuman.All.Count(h => Counts(h, role));

    /// <summary>Once a CB tick on the host.</summary>
    public static void TopUp()
    {
        if (ArrivalOff || _f == null || !GodotObject.IsInstanceValid(_f) || _parent == null || !GodotObject.IsInstanceValid(_parent) || _graph == null) return;
        if (PopKill > 0 && ++_popKillT == 70 * 8)   // --popkill=N: that many of them drop dead at once
            foreach (var h in NpcHuman.All.Where(h => Counts(h, h.Role)).OrderBy(_ => Rng.Next()).Take(PopKill).ToList()) h.Die();
        if ((_arrivalT += ArrivalSpeed) < ArrivalEvery) return;
        _arrivalT = 0;
        TidyBodies();
        // the faction shortest of people first
        var role = HumanRole.None; int most = 0;
        foreach (var r in new[] { HumanRole.ClassD, HumanRole.Guard, HumanRole.Scientist })
            if (KeepAt(r) - Alive(r) is var n && n > most) { most = n; role = r; }
        if (role != HumanRole.None) Arrive(role);
    }

    /// <summary>The rooms (and their waypoints) a new arrival may turn up in, worked out once a map.</summary>
    static List<(RoomInstance room, List<Waypoint> at)> ArrivalRooms(RoomInstance start)
    {
        if (_arrivalRooms == null || _arrivalMap != _f.GetInstanceId())
        {
            _arrivalMap = _f.GetInstanceId();
            // not a gate (they'd walk straight out), not an SCP's chamber
            _arrivalRooms = _graph!.All.Where(w => w.Door == null && w.Room is { } r && Ordinary(r) && !IsGateRoom(r.Template.Name)
                    && System.Math.Abs(r.Y - start.Y) < 30)
                .GroupBy(w => w.Room!).Select(g => (g.Key, g.ToList())).ToList();
        }
        return _arrivalRooms;
    }

    /// <summary>Somewhere a person may turn up, at the start or later: no SCP's chamber, CB's or an annex one (user 2026-12-30:
    /// "a lot of respawned npcs are getting stuck inside scp containment chambers": the starting ones were put in annex rooms).</summary>
    static bool Ordinary(RoomInstance r) => Safe(r) && !IsScpRoom(r) && !MapGenerator.IsAnnex(r.Template);
    /// <summary>The keycard level a new person of a faction can open doors with (what <see cref="Loadout"/> gives them).</summary>
    static int StartKey(HumanRole role, bool inLcz) => role switch { HumanRole.Guard => 3, HumanRole.Scientist => inLcz ? 2 : 3, _ => 0 };

    /// <summary>Fewer rooms than this to walk to and the spot is a pocket: a side room behind a door they can't open, or a
    /// stretch the waypoints don't join to the rest. One spot in six was in one, and whoever turned up there stayed there.</summary>
    const int PocketRooms = 12;
    static readonly HashSet<RoomInstance> _leaveSeen = new();
    static bool CanLeave(Waypoint w, int key)
    {
        if (NavOf(_graph) is not { } x) return true;
        var r = ReachFor(x, key);
        _leaveSeen.Clear();
        foreach (int c in StartComps(x, r, w.Id, key))
            foreach (int a in r.Areas[c])
                foreach (int i in x.AreaWaypoints[a])
                    if (x.W[i].Room is { } q && _leaveSeen.Add(q) && _leaveSeen.Count >= PocketRooms) return true;
        return false;
    }

    static void Arrive(HumanRole role)
    {
        var start = _f.FindRoom("start") ?? _f.Layout.Rooms.FirstOrDefault();
        if (start == null || PlayerRef == null || !GodotObject.IsInstanceValid(PlayerRef)) return;
        var rooms = ArrivalRooms(start);
        if (rooms.Count == 0) return;
        for (int a = 0; a < 12; a++)
        {
            var (room, at) = rooms[Rng.Next(rooms.Count)];
            var w = at[Rng.Next(at.Count)]; var p = w.G3;
            if (!CanLeave(w, StartKey(role, room.Zone == start.Zone))) continue;
            if (Players.NearestDistance(p) < ArrivalDistance || Watched(p)) continue;
            // nobody turns up beside someone else, or beside an SCP that's out
            if (NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(p) < 3)) continue;
            var (kind, key, name, skin, carried) = Someone(role);
            if (Make(kind, role, p, key, name, -1, start.Y * K, carried, skin) is not { } n) continue;
            Loadout(n, room.Zone == start.Zone);
            if (ArrivalLog) GD.Print($"[arrival] {name} ({role}) in {room.Template.Name} zone {room.Zone}, {Players.NearestDistance(n.GlobalPosition):0} m off; now {Alive(HumanRole.ClassD)} Class-D, {Alive(HumanRole.Guard)} guards, {Alive(HumanRole.Scientist)} scientists");
            return;
        }
    }

    /// <summary>A new person of a faction, picked as the first ones are.</summary>
    static (NpcHuman.Kind kind, int key, string name, string? skin, string? carried) Someone(HumanRole role)
    {
        switch (role)
        {
            case HumanRole.Guard:
                (string name, string file)? unit = SkinRng.NextDouble() < 0.55 ? null : GuardUnits[SkinRng.Next(GuardUnits.Length)];
                int no = 1;
                while (NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && h.Role == HumanRole.Guard && h.Name.ToString().EndsWith($"Guard {no}"))) no++;
                return (NpcHuman.Kind.Guard, 3, unit == null ? $"Guard {no}" : $"{unit.Value.name} Guard {no}", unit == null ? null : $"g_{unit.Value.file}.jpg", null);
            case HumanRole.Scientist:
                bool f = SkinRng.NextDouble() < 0.45;
                return (f ? NpcHuman.Kind.Clerk : NpcHuman.Kind.ClassD, 2 + Rng.Next(2), $"Dr. {Names[Rng.Next(Names.Length)]}", PickSkin(f ? "f_s" : "m_s"), null);
            default:
                bool w = SkinRng.NextDouble() < 0.3;
                return (w ? NpcHuman.Kind.Clerk : NpcHuman.Kind.ClassD, 0, $"D-{1000 + Rng.Next(9000)}", PickSkin(w ? "f_d" : "m_d"),
                    Rng.Next(4) == 1 ? new[] { "knife", "scalpel", "scp034" }[Rng.Next(3)] : null);
        }
    }

    /// <summary>A player could see this spot: down a long corridor 40 m isn't out of sight.</summary>
    static bool Watched(Vector3 p)
    {
        var space = ((Node3D)_parent).GetWorld3D().DirectSpaceState;
        foreach (var pl in Players.All)
            if (GodotObject.IsInstanceValid(pl) && pl.GlobalPosition.DistanceTo(p) < 90
                && space.CastClear(Ray.Q(pl.GlobalPosition + Vector3.Up * 0.8f, p + Vector3.Up * 1.2f, 1 | DoorNode.DoorLayer))) return true;
        return false;
    }

    static void TidyBodies()
    {
        _bodies.RemoveAll(b => !GodotObject.IsInstanceValid(b) || b.IsQueuedForDeletion() || !b.IsDead);
        foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && h.Autonomous && h.IsDead && !_bodies.Contains(h)) _bodies.Add(h);
        if (_bodies.Count <= BodiesKept) return;
        // only one nobody would miss: far off, no SCP's victim, and nothing on it but the kit they all start with
        foreach (var b in _bodies)
        {
            if (Players.NearestDistance(b.GlobalPosition) < ArrivalDistance || Watched(b.GlobalPosition) || b.Vanished || !b.Visible) continue;
            if (Annex.Annex.Current is { } ax && ax.Humans.Contains(b)) continue;
            if (b.Carried != null || b.Pack.Any(i => GodotObject.IsInstanceValid(i) && i.Data.TempName is not ("key2" or "key3" or Guns.P90 or Guns.Mag))) continue;
            foreach (var i in b.Pack.Where(i => GodotObject.IsInstanceValid(i)).ToList()) _f.RemoveItem(i);
            b.Pack.Clear(); _bodies.Remove(b);
            if (ArrivalLog) GD.Print($"[arrival] body of {b.Name} cleared, {_bodies.Count} left");
            b.QueueFree();
            return;
        }
    }
}
