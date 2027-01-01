using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The post-breach population (user design, 2026-11-29): a fixed number of autonomous humans
/// placed when the game starts. Class-D in the Class-D area (the Light Containment rooms nearest
/// the start), guards at stations at the zone checkpoints and the Entrance Zone gates, scientists
/// in Light Containment offices and labs and a few spread through the other zones. Also plans their
/// routes over CB's waypoint network. The annex gets its own small test population.
/// </summary>
public static partial class Population
{
    const float K = Units.BlitzToMeters;
    public static int ClassDCount = 8, GuardCount = 6, ScientistCount = 8;

    /// <summary>
    /// SCP containment cells and other hazardous rooms — spawning a person here would instant-kill
    /// them (the SCP is in the room, or there's a lethal hazard). Random spawn must avoid these.
    /// </summary>
    static readonly System.Collections.Generic.HashSet<string> NoSpawn = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "173", "start", "room1123", "room2storage", "room3storage", "room012", "room205",
        "room2scps", "room860", "roompj", "914", "room1162", "room2scps2", "room2closets",
        "008", "room035", "room049", "room106", "room513", "coffin", "room966", "testroom",
        "room2servers", "room079", "lockroom2", "room2sroom", "room2toilets", "room3servers",
        "pocketdimension", "dimension1499", "medibay", "room2pit",
    };
    static bool Safe(RoomInstance r) => !NoSpawn.Contains(r.Template.Name) && !r.Template.Name.StartsWith("room2tesla");   // nobody starts inside a tesla gate

    static Facility _f = null!;
    static Node _parent = null!;
    static WaypointGraph? _graph;
    static readonly List<Waypoint> _exits = new();
    /// <summary>Off-network wander points (the annex corridor).</summary>
    public static readonly List<Vector3> LooseWander = new();
    static readonly System.Random Rng = new();

    public static WaypointGraph? GraphFor(Node3D n) => Graph(n);
    static WaypointGraph? Graph(Node3D n) => _graph ??= _f?.GetWaypointGraph(n.GetWorld3D().DirectSpaceState);

    /// <summary>Spawns the facility's population (new games; a loaded game rebuilds the saved NPCs).</summary>
    public static void Spawn(Facility f, Node parent, ScpcbD.Player.PlayerController player, ScpcbD.Player.Inventory inv, RoomInstance? start)
    {
        _f = f; _parent = parent; _graph = null; _edgeDoors.Clear(); _exitChoice.Clear();
        NpcHuman.Inventory = inv;
        var rooms = f.Layout.Rooms;
        start ??= f.FindRoom("start") ?? rooms.FirstOrDefault();
        // with the intro on, the room passed in is the intro's own ("173"), out in its little zone off the map: the
        // Class-D then had no rooms to stand in and the guards' "not in the LCZ" rule pointed at the wrong zone (user
        // 2026-12-18: no living Class-D on 0ik4rv7). The population belongs round the facility's start room.
        if (start != null && rooms.Count(r => r.Zone == start.Zone) < 20 && f.FindRoom("start") is { } mapStart && mapStart.Zone != start.Zone) start = mapStart;
        if (start == null) return;
        int lcz = start.Zone;
        int ez = (f.FindRoom("gateaentrance") ?? f.FindRoom("exit1"))?.Zone ?? -1;
        WaypointGraph graph; using (ScpcbD.Core.LoadProf.T("Pop.Graph")) graph = f.GetWaypointGraph(((Node3D)parent).GetWorld3D().DirectSpaceState);
        _graph = graph;
        using (ScpcbD.Core.LoadProf.T("Pop.NarrowDoors")) FindNarrowDoors(f, ((Node3D)parent).GetWorld3D().DirectSpaceState);
        using (ScpcbD.Core.LoadProf.T("Pop.NavOf")) NavOf(graph); // the route planner's index, built while loading rather than on the first plan
        var byRoom = graph.All.Where(w => w.Door == null && w.Room != null).GroupBy(w => w.Room!).ToDictionary(g => g.Key, g => g.ToList());
        Vector3 RoomCentre(RoomInstance r) => new(r.X * K, r.Y * K, -r.Z * K);
        // a room far above/below the start floor reads as a floating person; keep the population on the
        // start's level (a CB facility is a couple of floors; a stray high room is not a valid stand)
        bool NearStart(RoomInstance r) => System.Math.Abs(r.Y - start.Y) < 30;
        Waypoint? Pick(RoomInstance r) => byRoom.TryGetValue(r, out var l) && l.Count > 0 ? l[Rng.Next(l.Count)] : null;
        // place one human, re-picking the room's waypoints until the spot has a floor under it and
        // sits on the start's level (a stray high waypoint would otherwise leave a person floating)
        void Place(NpcHuman.Kind kind, HumanRole role, RoomInstance room, int key, System.Func<string> name, int texture, string? carried = null, string? skin = null)
        {
            // (guards at a checkpoint or gate hold it, whatever they can get to from there)
            bool post = role == HumanRole.Guard && (room.Template.Name.StartsWith("checkpoint") || IsGateRoom(room.Template.Name));
            var fit = post || !byRoom.TryGetValue(room, out var pts) ? null : pts.Where(w => CanLeave(w, StartKey(role, room.Zone == lcz))).ToList();
            for (int a = 0; a < 8; a++)
                if ((fit is { Count: > 0 } ? fit[Rng.Next(fit.Count)] : Pick(room)) is { } w && MakeP(kind, role, w.G3, key, name(), texture, start.Y * K, carried, skin) is { } h) { using (ScpcbD.Core.LoadProf.T("Pop.Loadout")) Loadout(h, room.Zone == lcz); return; }
            GD.Print($"Population: no valid spot for {name()}");
        }

        // the rooms ordinary people start in: no SCP's chamber, and a way out of it with the card they get
        _reach.Clear();
        bool Fit(RoomInstance r, HumanRole role) => Ordinary(r) && byRoom.TryGetValue(r, out var l) && l.Any(w => CanLeave(w, StartKey(role, r.Zone == lcz)));

        // exits the escapees head for
        _guideExit.Clear(); _exits.Clear();
        // every gate: a multi-zone facility has gates A..N, each a gateaentrance or exit1 room
        foreach (var er in rooms.Where(r => IsGateRoom(r.Template.Name)))
            if (Pick(er) is { } ew) _exits.Add(ew);

        // Class-D area: the LCZ rooms nearest the start (not the start room itself, not an SCP cell)
        var lczRooms = rooms.Where(r => r.Zone == lcz && r != start && byRoom.ContainsKey(r) && NearStart(r) && Safe(r)).OrderBy(r => RoomCentre(r).DistanceTo(RoomCentre(start))).ToList();
        var dArea = lczRooms.Where(r => Fit(r, HumanRole.ClassD)).Take(System.Math.Max(4, ClassDCount / 4)).ToList();   // (four rooms held 25 each with 99 of them: one mass brawl, stress test 2027-01-01)
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0)
            GD.Print($"Population: start {start.Template.Name} zone {start.Zone} Y {start.Y}; zone rooms {rooms.Count(r => r.Zone == lcz)}, with waypoints {rooms.Count(r => r.Zone == lcz && byRoom.ContainsKey(r))}, near start {rooms.Count(r => r.Zone == lcz && byRoom.ContainsKey(r) && NearStart(r))}, safe {lczRooms.Count}; zones {string.Join(",", rooms.GroupBy(r => r.Zone).Select(g => $"{g.Key}:{g.Count()}"))}");
        if (dArea.Count > 0) NpcHuman.HoldPoint = Pick(dArea[0])!.G3;
        for (int i = 0; i < ClassDCount && dArea.Count > 0; i++)
        {
            // a couple of the D-class are armed (a knife, or they grabbed an SCP before the lockdown):
            // guards gun those down; the rest get captured and walked back to their cells
            string? carried = i % 4 == 1 ? new[] { "knife", "scalpel", "scp034" }[Rng.Next(3)] : null;
            bool woman = SkinRng.NextDouble() < 0.3;
            Place(woman ? NpcHuman.Kind.Clerk : NpcHuman.Kind.ClassD, HumanRole.ClassD, dArea[i % dArea.Count], 0, () => $"D-{1000 + Rng.Next(9000)}", -1, carried, PickSkin(woman ? "f_d" : "m_d"));
        }

        // guards: two at each checkpoint, one at each gate entrance — never in the LCZ (the player
        // starts there; a guard in their face is an immediate disadvantage)
        // every checkpoint (two guards) and gate entrance (one) in the facility, nearest the start first; the
        // multi-zone map has several of each, and taking one room per name dealt all ten guards round-robin
        // onto the same checkpoint (user report 2026-12-12: "6 mtf guards stacked up at the lcz checkpoint").
        // Guards left over once every post is manned patrol ordinary rooms outside the LCZ.
        var posts = new List<RoomInstance>();
        var postRooms = rooms.Where(r => (r.Template.Name.StartsWith("checkpoint") || IsGateRoom(r.Template.Name)) && byRoom.ContainsKey(r) && NearStart(r) && Safe(r) && r.Zone != lcz)
            .OrderBy(r => RoomCentre(r).DistanceTo(RoomCentre(start))).ToList();
        // layout 7's checkpoints (super heavy, living quarters; a dozen a map): one guard on each of the nearest four, or
        // they would take every guard who patrols
        var inner = postRooms.Where(r => r.Template.Name is Checkpoints.Shz or Checkpoints.Lqz).ToList();
        postRooms.RemoveAll(inner.Contains);
        for (int pass = 0; pass < 2; pass++)
            foreach (var r in postRooms)
                if (pass == 0 || r.Template.Name.StartsWith("checkpoint")) posts.Add(r);
        posts.AddRange(inner.Take(4));
        var patrol = rooms.Where(r => r.Zone != lcz && !posts.Contains(r) && NearStart(r) && Fit(r, HumanRole.Guard)).OrderBy(_ => Rng.Next()).ToList();
        while (posts.Count < GuardCount && patrol.Count > 0) { posts.Add(patrol[0]); patrol.RemoveAt(0); }
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0)
            GD.Print("Population: guard posts " + string.Join(", ", posts.Take(GuardCount).GroupBy(r => r).Select(g => $"{g.Key.Template.Name}({g.Key.X / 8:0},{g.Key.Z / 8:0}) x{g.Count()}")));
        for (int i = 0; i < GuardCount && i < posts.Count; i++)
        {
            // most are site security; some come from the Mobile Task Force units garrisoned at the site
            (string name, string file)? unit = SkinRng.NextDouble() < 0.55 ? null : GuardUnits[SkinRng.Next(GuardUnits.Length)];
            int gi = i + 1;
            Place(NpcHuman.Kind.Guard, HumanRole.Guard, posts[i], 3, () => unit == null ? $"Guard {gi}" : $"{unit.Value.name} Guard {gi}", -1, null, unit == null ? null : $"g_{unit.Value.file}.jpg");
        }

        // scientists: offices and labs in LCZ, a couple in each other zone
        bool Lab(RoomInstance r) => r.Template.Name.Contains("office") || r.Template.Name.Contains("test") || r.Template.Name.Contains("scps") || r.Template.Name.Contains("server") || r.Template.Name.Contains("sroom") || r.Template.Name.Contains("medibay") || r.Template.Name.Contains("cafeteria");
        var sci = rooms.Where(r => r.Zone == lcz && Lab(r) && NearStart(r) && Fit(r, HumanRole.Scientist)).OrderBy(_ => Rng.Next()).Take(ScientistCount / 2).ToList();
        foreach (int z in new[] { 0, 1, 2 }.Where(z => z != lcz))
            sci.AddRange(rooms.Where(r => r.Zone == z && NearStart(r) && Fit(r, HumanRole.Scientist)).OrderBy(r => Lab(r) ? 0 : 1).ThenBy(_ => Rng.Next()).Take(ScientistCount / 4));
        var sciRest = lczRooms.Where(r => Fit(r, HumanRole.Scientist)).ToList();
        while (sci.Count < ScientistCount && sciRest.Count > 0) sci.Add(sciRest[Rng.Next(sciRest.Count)]);
        for (int i = 0; i < ScientistCount && i < sci.Count; i++)
        {
            bool woman = SkinRng.NextDouble() < 0.45;
            Place(woman ? NpcHuman.Kind.Clerk : NpcHuman.Kind.ClassD, HumanRole.Scientist, sci[i], 2 + Rng.Next(2), NewDoctor, -1, null, PickSkin(woman ? "f_s" : "m_s"));
        }

        var humans = NpcHuman.All.Where(h => h.Autonomous).ToList();
        if (humans.Count > 0) GD.Print($"Population: {humans.Count} autonomous humans (hold point {NpcHuman.HoldPoint.ToString("0")}, " +
                 $"spawn Y {humans.Min(h => h.GlobalPosition.Y):0}..{humans.Max(h => h.GlobalPosition.Y):0} m)");
    }

    /// <summary>A small test population for the annex corridor (no waypoint network there).</summary>
    public static void SpawnAnnex(Facility f, Node parent, ScpcbD.Player.Inventory inv, System.Func<Vector3, Vector3> local, float corrLen)
    {
        _f ??= f; _parent ??= parent;
        NpcHuman.Inventory = inv;
        LooseWander.Clear();
        for (float x = -4; x < corrLen - 2; x += 5) { LooseWander.Add(local(new Vector3(x, 0, -1.2f))); LooseWander.Add(local(new Vector3(x, 0, 1.2f))); }
        NpcHuman.HoldPoint = local(new Vector3(-4, 0, 1.5f));
        Make(NpcHuman.Kind.ClassD, HumanRole.ClassD, local(new Vector3(0, 0, 1)), 0, "D-2231", -1);
        Make(NpcHuman.Kind.ClassD, HumanRole.ClassD, local(new Vector3(12, 0, -1)), 0, "D-5810", 6, -1, "knife");
        if (Make(NpcHuman.Kind.Guard, HumanRole.Guard, local(new Vector3(6, 0, 2.2f)), 3, "Guard (annex)", -1) is { } g) Loadout(g, false);
        if (Make(NpcHuman.Kind.ClassD, HumanRole.Scientist, local(new Vector3(20, 0, -1.5f)), 3, "Dr. Hale", 2) is { } s1) Loadout(s1, false);
        if (Make(NpcHuman.Kind.Clerk, HumanRole.Scientist, local(new Vector3(30, 0, 1.5f)), 2, "Dr. Ito", -1) is { } s2) Loadout(s2, true);
    }

    /// <summary>What each role carries from the start, as real items in the pack (user design 2026-12-09):
    /// scientists a Level 2 keycard in the LCZ and a Level 3 elsewhere; guards a Level 3 keycard and a
    /// loaded P90 with spare rounds. Searching the body takes them.</summary>
    public static void Loadout(NpcHuman h, bool inLcz)
    {
        switch (h.Role)
        {
            case HumanRole.Scientist:
                int lvl = inLcz ? 2 : 3;
                h.KeyLevel = lvl;
                Give(h, $"Level {lvl} Key Card", "key" + lvl);
                break;
            case HumanRole.Guard:
                h.KeyLevel = 3;
                Give(h, "Level 3 Key Card", "key3");
                // a loaded P90 and one spare magazine: their ammunition, and anyone's who takes it (user 2026-12-11)
                Give(h, ScpcbD.World.Guns.P90Name, ScpcbD.World.Guns.P90, ScpcbD.World.Guns.P90Mag, 0);
                Give(h, ScpcbD.World.Guns.MagName, ScpcbD.World.Guns.Mag, ScpcbD.World.Guns.P90Mag);
                break;
        }
    }

    /// <summary>Creates an item straight into a pack.</summary>
    public static ItemNode? Give(Node3D holder, string name, string tempName, float state = 0, float state2 = 0, System.Collections.Generic.List<ItemNode>? pack = null)
    {
        if (_f == null) return null;
        var b = holder.GlobalPosition / K;
        var it = _f.SpawnItem(name, tempName, b.X, b.Y, -b.Z);
        it.Data.State = state; it.Data.State2 = state2;
        it.Data.Picked = true; it.Data.Dropped = -1; it.Visible = false;
        if (holder is NpcHuman h) h.Pack.Add(it); else pack?.Add(it);
        return it;
    }

    static readonly string[] Names = { "Harding", "Okafor", "Lindqvist", "Moreau", "Tanaka", "Reyes", "Brandt", "Kowalski", "Mbeki", "Sato", "Castillo", "Weiss",
        "Adeyemi", "Nguyen", "Patel", "Haddad", "Kim", "Oyelaran", "Fernandes", "Novak", "Achebe", "Singh", "Larsen", "Mendoza", "Chen", "Ivanova",
        "Abara", "Bergman", "Costa", "Dubois", "Eriksen", "Farouk", "Gupta", "Hoffmann", "Ishikawa", "Jansen", "Katz", "Lombardi", "Marchetti", "Nakamura", "Osei", "Petrov", "Quigley", "Rahman", "Santos", "Takeda",
        "Ueda", "Varga", "Whitlock", "Yilmaz", "Zielinski", "Aziz", "Bianchi", "Cho", "Delgado", "Falk", "Greer", "Horvat", "Iqbal", "Juarez", "Keller", "Laurent", "Mwangi", "Nilsson", "Orlov", "Park" };
    /// <summary>A scientist's name nobody else here has (two Dr. Chens, and Godot made up a name for the second).</summary>
    static string NewDoctor()
    {
        int at = Rng.Next(Names.Length);
        for (int i = 0; i < Names.Length; i++) { var n = "Dr. " + Names[(at + i) % Names.Length]; if (!NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && h.DisplayName == n)) return n; }
        return "Dr. " + Names[at];
    }
    internal static string SurnameFor(string key) { uint h = 2166136261; foreach (char c in key) h = (h ^ c) * 16777619; return Names[h % (uint)Names.Length]; }

    // ---------------------------------------------------------------- looks (user request 2026-12-09)
    // Faces, skin tones, hair and gender vary (tools/annex_assets/npcvariants.py builds the skins from
    // CB's own textures); guards come from site security or an MTF unit, in that unit's colours.

    static readonly System.Random SkinRng = new();
    static readonly (string name, string file)[] GuardUnits = { ("Nu-7", "nu7"), ("Epsilon-11", "e11"), ("Alpha-1", "a1"), ("Beta-7", "b7"), ("Tau-5", "t5") };
    static readonly Dictionary<string, string[]> _skins = new();

    /// <summary>A random variant skin of a kind (m_d, m_s, f_d, f_s), or null if none were built.</summary>
    internal static string? PickSkin(string kind)
    {
        if (!_skins.TryGetValue(kind, out var list))
        {
            var dir = ScpcbD.Core.GamePaths.Res("res://assets/annex/npc");
            list = System.IO.Directory.Exists(dir) ? System.IO.Directory.GetFiles(dir, kind + "_*.jpg").Select(System.IO.Path.GetFileName).OrderBy(x => x).ToArray()! : System.Array.Empty<string>();
            _skins[kind] = list;
        }
        return list.Length == 0 ? null : list[SkinRng.Next(list.Length)];
    }

    /// <summary>The skin someone of this side and body wears, always the same for one name (saves that didn't keep it).</summary>
    internal static string? SkinFor(HumanRole role, NpcHuman.Kind body, string name)
    {
        if (role == HumanRole.Guard)
        {
            foreach (var (unit, file) in GuardUnits) if (name.StartsWith(unit)) return $"g_{file}.jpg";
            return null;
        }
        if (body == NpcHuman.Kind.Guard || role == HumanRole.None) return null;
        string kind = (body == NpcHuman.Kind.Clerk ? "f_" : "m_") + (role == HumanRole.Scientist ? "s" : "d");
        PickSkin(kind);   // (fills the list)
        uint h = 2166136261; foreach (char c in name) h = (h ^ c) * 16777619;
        var list = _skins[kind];
        return list.Length == 0 ? null : list[(int)(h % (uint)list.Length)];
    }

    static NpcHuman? MakeP(NpcHuman.Kind kind, HumanRole role, Vector3 at, int key, string name, int texture, float startFloorY = -1, string? carried = null, string? skin = null)
    { using var __lp = ScpcbD.Core.LoadProf.T("Pop.Make"); return Make(kind, role, at, key, name, texture, startFloorY, carried, skin); }

    static NpcHuman? Make(NpcHuman.Kind kind, HumanRole role, Vector3 at, int key, string name, int texture, float startFloorY = -1, string? carried = null, string? skin = null)
    {
        if (_parent == null || !GodotObject.IsInstanceValid((GodotObject)_parent)) return null;   // no population this game (--no-population): SCP-056's breach spawns nobody
        // a valid stand needs a floor a short way below the point; a stray high waypoint has none
        var space = ((Node3D)_parent).GetWorld3D().DirectSpaceState;
        var hit = space.Cast(ScpcbD.Core.Ray.Q(at + Vector3.Up * 1.5f, at + Vector3.Down * 6f, 1));
        if (hit.Count == 0) return null;
        var pos = (Vector3)hit["position"] + Vector3.Up * ((kind == NpcHuman.Kind.Guard ? 0.2f : 0.32f) * K);
        // a stand far above/below the start floor reads as a floating person; reject it so the
        // caller re-picks a waypoint on the start's level
        if (startFloorY >= 0 && System.Math.Abs(pos.Y - startFloorY) >= 35 * K) return null;
        var n = new NpcHuman { Type = kind, Name = name, DisplayName = name, Player = (ScpcbD.Player.PlayerController)PlayerRef!, Facility = _f, ProcessMode = Node.ProcessModeEnum.Pausable };
        using (ScpcbD.Core.LoadProf.T("Pop.AddChild")) _parent.AddChild(n);
        if (texture >= 0) n.ChangeTexture(texture);
        if (skin != null) using (ScpcbD.Core.LoadProf.T("Pop.Reskin")) n.Reskin(skin);
        n.GlobalPosition = pos;
        n.Yaw = Rng.Next(360);
        n.Carried = carried;
        using (ScpcbD.Core.LoadProf.T("Pop.Autonomous")) n.MakeAutonomous(role, pos, key);
        return n;
    }

    /// <summary>Test hook (--groupscene): one NPC of a role at a point, with its usual kit.</summary>
    public static NpcHuman? SpawnTest(HumanRole role, Vector3 at, string name, bool inLcz)
    {
        var kind = role switch { HumanRole.Guard => NpcHuman.Kind.Guard, HumanRole.Scientist => NpcHuman.Kind.Clerk, _ => NpcHuman.Kind.ClassD };
        var h = Make(kind, role, at, role == HumanRole.Guard ? 3 : 0, name, -1);
        if (h != null) Loadout(h, inLcz);
        return h;
    }

    /// <summary>Set by the game before spawning.</summary>
    public static Node? PlayerRef;

    // ---------------------------------------------------------------- places

    /// <summary>The nearest gate/exit point (any role), Godot metres; null when there is none.</summary>
    public static Vector3? AnyExit(Vector3 from)
    {
        if (_exits.Count == 0) return null;
        return _exits.OrderBy(w => w.G3.DistanceTo(from)).First().G3;
    }

    /// <summary>The gate a guard takes people out to: the nearest one there is a way to, else the nearest cut off by a
    /// checkpoint (its lockdown can be lifted), else the nearest. (The nearest as the crow flies could be one nobody can
    /// get to: they lifted the lockdown and then stood in SCP-008's chamber.) Chosen at most every 20 s, or as a lockdown lifts.</summary>
    public static Vector3? GuideExit(NpcHuman n)
    {
        if (_exits.Count < 2) return AnyExit(n.GlobalPosition);
        ulong now = Time.GetTicksMsec();
        if (_guideExit.TryGetValue(n, out var c) && now - c.ms < 20000) return c.at;
        var from = n.GlobalPosition;
        Vector3 pick = default; Vector3? near = null; int best = int.MaxValue;
        foreach (var e in _exits.OrderBy(w => w.G3.DistanceTo(from)))
        {
            var (ok, block) = Reach(n, from, e.G3, System.Math.Max(5, n.KeyLevel));   // with the clearance they have once they set off
            int score = ok ? 0 : block?.Room?.Template.Name.StartsWith("checkpoint", System.StringComparison.Ordinal) == true ? 1 : 2;
            if (!ok && WalledOff(n, e.Id)) score = 3;   // (exit1's far side: a few areas behind its own doors)
            if (score < best) { best = score; pick = e.G3; }
            if (score < 3) near ??= e.G3;
            if (best == 0) break;
        }
        _guideExit[n] = (pick, near ?? pick, now);
        return pick;
    }
    static readonly Dictionary<NpcHuman, (Vector3 at, Vector3 near, ulong ms)> _guideExit = new();
    /// <summary>The nearest gate that is open to them, or would be once a checkpoint's lockdown is lifted.</summary>
    public static Vector3 GateOnceLifted(NpcHuman n, Vector3 otherwise) => _guideExit.TryGetValue(n, out var c) ? c.near : otherwise;

    /// <summary>The gate an escapee (scientists and Class-D) heads for, Godot metres: one it can reach
    /// outright if any, else the one whose way is cut at a zone checkpoint/gate door (worth waiting at),
    /// else the nearest. Re-chosen at most every 20 s per person (two A* runs).</summary>
    public static Vector3? ExitFor(NpcHuman n)
    {
        if (n.Role == HumanRole.Guard || _exits.Count == 0) return null;
        ulong now = Time.GetTicksMsec();
        if (_exitChoice.TryGetValue(n, out var c) && now - c.ms < 20000 && c.ver == n.MapVersion) return c.at;
        // map memory (user design 2026-12-17): only the gates this person knows of. None known: explore the edge of
        // what it knows toward the gates, the way the branch signs point - until a checkpoint it knows is nearer the
        // way out than anything left to explore (the signs say "through here"); then it goes for the gates as before
        var known = _exits.Where(e => e.Room == null || n.KnowsRoom(e.Room)).ToList();
        Vector3? frontier = null;
        if (known.Count == 0)
        {
            frontier = Frontier(n, out bool viaCheckpoint);
            if (frontier != null && !viaCheckpoint)
            {
                _exitChoice[n] = (null, frontier, now, n.MapVersion);
                if (NpcHuman.MapLog) GD.Print($"[MAP] {n.Name} knows no gate: exploring toward {RoomAt(frontier.Value)?.Template.Name ?? "?"}");
                return null;
            }
            known = _exits;
        }
        if (known.Count == 1) { _exitChoice[n] = (known[0].G3, null, now, n.MapVersion); return known[0].G3; }
        Vector3 from = n.GlobalPosition, pick = known.OrderBy(w => w.G3.DistanceTo(from)).First().G3;
        int bestScore = int.MaxValue; float bestD = float.MaxValue;
        foreach (var e in known)
        {
            var (_, block) = Reach(n, from, e.G3);
            int score = block == null ? 0 : (block.Room?.Template.Name ?? "") is var rn && (rn.StartsWith("checkpoint") || IsGateRoom(rn)) ? 1 : 2;
            float d = e.G3.DistanceTo(from);
            if (score < bestScore || (score == bestScore && d < bestD)) { bestScore = score; bestD = d; pick = e.G3; }
        }
        _exitChoice[n] = (pick, null, now, n.MapVersion);
        return pick;
    }
    static readonly Dictionary<NpcHuman, (Vector3? at, Vector3? frontier, ulong ms, int ver)> _exitChoice = new();

    /// <summary>Where an escapee who knows no gate goes next (set by <see cref="ExitFor"/>; null when it knows one).</summary>
    public static Vector3? FrontierFor(NpcHuman n)
    {
        if (ExitFor(n) != null) return null;
        return _exitChoice.TryGetValue(n, out var c) ? c.frontier : null;
    }

    /// <summary>
    /// The edge of what someone knows: a room it can get into but doesn't know yet, next to one it does. Scored by
    /// the way there plus how far that room still is from the nearest gate (the branch signs point the way out, so
    /// it drifts toward the gates instead of searching at random), with a little personal randomness. Scientists
    /// keep out of the dangerous chambers. viaCheckpoint: a checkpoint it knows is nearer the way out than any of
    /// that - the signs say to go through it.
    /// </summary>
    static Vector3? Frontier(NpcHuman n, out bool viaCheckpoint)
    {
        viaCheckpoint = false;
        var map = ReachableRooms(n);
        float ExitDist(RoomInstance r) { float b = float.MaxValue; foreach (var e in _exits) b = System.Math.Min(b, new Vector2(e.B.X - r.X, e.B.Z - r.Z).Length()); return b; }
        Vector3? pick = null; float best = float.MaxValue, bestExit = float.MaxValue;
        foreach (var (r, (at, cost)) in map)
        {
            if (n.KnowsRoom(r) || !r.Adjacent.Any(a => a != null && n.KnowsRoom(a))) continue;
            if (n.Role == HumanRole.Scientist && IsDangerRoom(r)) continue;
            float ed = ExitDist(r);
            float sc = cost + ed * 1.5f + (float)Rng.NextDouble() * 200;
            if (sc < best) { best = sc; pick = at; }
            bestExit = System.Math.Min(bestExit, ed);
        }
        float cp = float.MaxValue;
        foreach (var r in _f.Layout.Rooms)
            if (r.Template.Name.StartsWith("checkpoint", System.StringComparison.Ordinal) && n.KnowsRoom(r)) cp = System.Math.Min(cp, ExitDist(r));
        viaCheckpoint = cp < bestExit;
        return pick;
    }

    /// <summary>A place to wander to: a nearby walkable waypoint (local roam), or a loose point (annex).
    /// Always finds one when the network has any, so wanderers don't sit down for lack of a destination.</summary>
    public static Vector3? WanderPoint(NpcHuman n)
    {
        var p = n.GlobalPosition;
        if (LooseWander.Count > 0 && LooseWander.Any(w => w.DistanceTo(p) < 40)) return LooseWander[Rng.Next(LooseWander.Count)];
        // the waypoints within the roaming band (grid lookup; the whole network is thousands of points)
        var near = new List<Waypoint>();
        foreach (var w in WaypointsNear(n, p, 25))
        {
            float d = w.G3.DistanceTo(p);
            if (w.Door == null && d > 4 && d < 25 && Mathf.Abs(w.G3.Y - p.Y) < 6 && (w.Room == null || n.Role != HumanRole.Scientist || !IsDangerRoom(w.Room))) near.Add(w);
        }
        if (near.Count > 0) return near[Rng.Next(near.Count)].G3;
        // none in the band: the nearest walkable waypoint at all (at least 4 m out to avoid in-place)
        var x = Nav(n);
        if (x == null) return null;
        Waypoint? best = null; float bd = float.MaxValue;
        foreach (var w in x.W)
        {
            if (w.Door != null) continue;
            float d = w.G3.DistanceTo(p);
            if (d > 4 && d < bd) { bd = d; best = w; }
        }
        return best?.G3;
    }

    /// <summary>The nearest waypoint to p (not a door's, not on a narrow stair) that takes the caller's test.</summary>
    public static Vector3? NearestNav(Vector3 p, System.Func<Vector3, bool> fits)
    {
        if (NavOf(_graph) is not { } x) return null;
        foreach (var w in x.W.Where(w => w.Door == null && w.G3.DistanceTo(p) < 25 && !WaypointGraph.Tight(w.G3)).OrderBy(w => w.G3.DistanceSquaredTo(p)).Take(24))
            if (fits(w.G3)) return w.G3;
        return null;
    }

    public static Vector3? NearestNav(Vector3 p)
    {
        if (LooseWander.Count > 0 && LooseWander.Any(w => w.DistanceTo(p) < 40)) return LooseWander.OrderBy(w => w.DistanceTo(p)).First();
        if (NavOf(_graph) is not { } x) return null;
        int i = NearestWp(x, p, 12);
        return i >= 0 ? x.W[i].G3 : null;
    }

    // ---------------------------------------------------------------- routes

    static readonly Dictionary<(Waypoint, Waypoint), DoorNode?> _edgeDoors = new();

    /// <summary>A door whose doorway the straight link a-b passes through (cached per link).</summary>
    // the doors on a 4 m grid by position (perf 2026-12-16: EdgeDoor read every door's GlobalPosition for every link,
    // ~10M engine calls building the nav index); candidates come back in _f.Doors order, so the first hit is as before
    static Vector3[] _doorPos = System.Array.Empty<Vector3>();
    static readonly Dictionary<(int, int), List<int>> _doorGrid = new();
    static Facility? _doorGridOf;
    static readonly List<int> _doorCands = new();

    static List<int> DoorsNear(Vector3 p, Vector3 q) => DoorsNear(p, q, 0.6f);

    /// <summary>A door's position by its index in Facility.Doors (cached with the grid; doors don't move).</summary>
    public static Vector3 DoorPos(int i) => _doorPos[i];
    /// <summary>The door grid can be used (a facility population exists; not in the bare --annex test wing).</summary>
    public static bool HasDoorGrid => _f != null;

    /// <summary>Indices of doors in the 4 m grid cells the segment p..q passes through, padded by <paramref name="pad"/>
    /// metres. The list is reused: copy it before the next call.</summary>
    public static List<int> DoorsNear(Vector3 p, Vector3 q, float pad)
    {
        if (_doorGridOf != _f || _doorPos.Length != _f.Doors.Count)
        {
            _doorGridOf = _f; _doorGrid.Clear();
            _doorPos = new Vector3[_f.Doors.Count];
            for (int i = 0; i < _doorPos.Length; i++)
            {
                _doorPos[i] = _f.Doors[i].GlobalPosition;
                var c = ((int)Mathf.Floor(_doorPos[i].X / 4f), (int)Mathf.Floor(_doorPos[i].Z / 4f));
                if (!_doorGrid.TryGetValue(c, out var l)) _doorGrid[c] = l = new();
                l.Add(i);
            }
        }
        _doorCands.Clear();
        // a door counts within 0.55 m of the segment: its cells, padded
        int x0 = (int)Mathf.Floor((Mathf.Min(p.X, q.X) - pad) / 4f), x1 = (int)Mathf.Floor((Mathf.Max(p.X, q.X) + pad) / 4f);
        int z0 = (int)Mathf.Floor((Mathf.Min(p.Z, q.Z) - pad) / 4f), z1 = (int)Mathf.Floor((Mathf.Max(p.Z, q.Z) + pad) / 4f);
        for (int cx = x0; cx <= x1; cx++) for (int cz = z0; cz <= z1; cz++)
            if (_doorGrid.TryGetValue((cx, cz), out var l)) _doorCands.AddRange(l);
        _doorCands.Sort();
        return _doorCands;
    }

    static DoorNode? EdgeDoor(Waypoint a, Waypoint b)
    {
        if (a.Stair && b.Stair || a.Lift != null || b.Lift != null) return null;   // (two floors' rooms, joined: no door between, whatever stands on the line)
        if (_edgeDoors.TryGetValue((a, b), out var hit)) return hit;
        DoorNode? found = null;
        Vector3 p = a.G3, q = b.G3, ab = q - p; ab.Y = 0;
        float len2 = ab.LengthSquared();
        if (len2 > 0.01f)
            foreach (int di in DoorsNear(p, q))
            {
                var d = _f.Doors[di];
                if (d.Data.Kind == 3 && d.IsElevatorDoor != 0) continue;
                var dp = _doorPos[di];
                if (Mathf.Abs(dp.Y - Mathf.Min(p.Y, q.Y)) > 2.5f) continue;
                var rel = dp - p; rel.Y = 0;
                float t = rel.Dot(ab) / len2;
                if (t <= 0.02f || t >= 0.98f) continue;
                var off = rel - ab * t;
                if (off.Length() < 0.55f) { found = d; break; }
            }
        _edgeDoors[(a, b)] = found; _edgeDoors[(b, a)] = found;
        return found;
    }

    /// <summary>The door on link w-c this person can't get through right now, or null: the waypoint's
    /// own door, or one the link runs straight through (CB links waypoints of one room across its
    /// doors, e.g. both sides of a checkpoint). A door standing open is a way through for anyone.</summary>
    static DoorInstance? ShutDoor(NpcHuman n, Waypoint w, Waypoint c)
    {
        var cd = c.Door ?? EdgeDoor(w, c)?.Data;
        if (cd == null) return null;
        var dn = _f.DoorFor(cd);
        bool shut = dn != null ? !(dn.Open && dn.OpenState > 90) && (dn.Locked || cd.Code != "" || cd.KeyCard > n.DoorLevel || cd.Kind == 3) : !n.Passable(cd);
        return shut ? cd : null;
    }

    /// <summary>Extra cost (Blitz units) of stepping into a room this person would rather keep out
    /// of: scientists avoid Keter / dangerous-Euclid chambers, guards the SCP chambers of their zone
    /// (they know what's in them). Class-D don't know what any SCP does: no penalty.</summary>
    static float RoomPenalty(NpcHuman n, Waypoint w, Waypoint c)
    {
        var r = c.Room;
        if (r == null || r == w.Room || n.ToContain) return 0;   // (a squad on its way to put something back goes in where it has to)
        return (n.RemembersDanger(r) ? 60 : 0) + (n.AvoidsChamber(r) ? 200 : 0) + n.Role switch
        {
            HumanRole.Scientist => IsDangerRoom(r) ? 400 : 0,
            HumanRole.Guard => n.KnowsScpRoom(r) ? 400 : 0,
            _ => 0,
        };
    }

    // ---------------------------------------------------------------- what people know about rooms

    /// <summary>Keter and dangerous-Euclid chambers (scientists never search these; user design 2026-12-08).</summary>
    static readonly HashSet<string> DangerRooms = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "173", "lockroom", "lockroom2", "testroom", "room106", "room2pit", "lockroom096", "room2servers",
        "room049", "008", "room035", "room012", "room205", "room966", "room3storage", "room860",
        "room1123", "room513", "coffin", "pocketdimension", "dimension1499", "room2tesla", "room2tesla_lcz", "room2tesla_hcz",
    };
    /// <summary>Safer SCP chambers (Safe / harmless Euclid objects): scientists' preferred places to look.</summary>
    static readonly HashSet<string> SafeScpRooms = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "room2scps", "room2scps2", "914", "room1162", "room2storage", "room2closets", "roompj",
        "room079", "room2cafeteria", "room2sroom", "room3servers", "medibay",
    };
    public static bool IsDangerRoom(RoomInstance r) => DangerRooms.Contains(r.Template.Name);
    public static bool IsScpRoom(RoomInstance r) => DangerRooms.Contains(r.Template.Name) || SafeScpRooms.Contains(r.Template.Name);

    /// <summary>The room a point is in (nearest room centre on its floor), or null.</summary>
    public static RoomInstance? RoomAt(Vector3 p)
    {
        if (_f == null) return null;
        RoomInstance? best = null; float bd = 12 * 12;
        foreach (var r in _f.RoomsBy(p.X / K, -p.Z / K))   // (12 m is less than 12 units)
        {
            var c = new Vector3(r.X * K, r.Y * K, -r.Z * K);
            if (Mathf.Abs(c.Y - p.Y) > 4) continue;
            float d = new Vector2(c.X - p.X, c.Z - p.Z).LengthSquared();
            if (d < bd) { bd = d; best = r; }
        }
        return best;
    }

    /// <summary>A room of this name whose cell the point lies over, at any height (room2sl's monitoring room is 4 m up,
    /// past RoomAt's level check).</summary>
    public static RoomInstance? RoomNamedAt(string name, Vector3 p)
    {
        if (_f == null) return null;
        foreach (var r in _f.Layout.Rooms)
            if (r.Template.Name == name && Mathf.Abs(r.X * K - p.X) < 8.2f && Mathf.Abs(-r.Z * K - p.Z) < 8.2f && p.Y - r.Y * K > -1f && p.Y - r.Y * K < 9f) return r;
        return null;
    }

    /// <summary>SCP chambers in a zone (what a guard posted there knows about).</summary>
    public static HashSet<RoomInstance> ScpRoomsInRegion(int zone, int region) => _f == null ? new() : _f.Layout.Rooms.Where(r => r.Zone == zone && r.Region == region && IsScpRoom(r)).ToHashSet();
    public static IEnumerable<RoomInstance> AllRooms => _f == null ? System.Array.Empty<RoomInstance>() : _f.Layout.Rooms;
    /// <summary>The SCP a chamber holds, when known by name (for what people learn reading a map).</summary>
    public static string? ScpOfRoom(RoomInstance r) => NpcHuman.ScpOfRoom(r);
    public static HashSet<RoomInstance> ScpRoomsInZone(int zone) => _f == null ? new() : _f.Layout.Rooms.Where(r => r.Zone == zone && IsScpRoom(r)).ToHashSet();

    /// <summary>The door that stopped the last partial Route (null when the route was complete).</summary>
    public static DoorInstance? LastBlock;

    /// <summary>
    /// Route variety (user design 2026-12-09: NPCs don't all take the straightest path to a checkpoint):
    /// each NPC sees every link of the network as up to 70% longer than it is, by its own roll that
    /// changes from trip to trip. They still go the way that's open, but where there's a choice of
    /// corridors they spread over them. Guards keep to the shortest way (they know the site).
    /// </summary>
    static float Detour(NpcHuman n, Waypoint a, Waypoint b)
    {
        if (n.Role == HumanRole.Guard) return 1;
        uint h = (uint)n.RouteSeed * 2654435761u ^ (uint)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a) * 40503u ^ (uint)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(b) * 2246822519u;
        h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
        return 1 + (h & 1023) / 1023f * 0.7f;
    }

}
