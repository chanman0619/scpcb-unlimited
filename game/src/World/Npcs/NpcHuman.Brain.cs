using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>The part an autonomous human plays in the post-breach facility.</summary>
public enum HumanRole { None, ClassD, Scientist, Guard }

/// <summary>
/// Autonomous humans (user design, 2026-11-29): the facility after the breach is populated by
/// Class-D trying to get out, scientists heading for the exits and guards holding stations.
/// Driven by three meters: fear (morale for guards), health (injury) and stamina. Unarmed combat
/// (punch, shove) for everyone; guards order Class-D to stop and escort compliant ones back to the
/// holding area, and shoot those who run, fight or carry weapons/high keycards. Scripted event
/// NPCs (Role None) keep CB's state machine.
/// Everything here works in Godot metres; ticks are CB's 70/s.
/// </summary>
public partial class NpcHuman
{
    // ---------------------------------------------------------------- saved state (public = saved)

    public HumanRole Role;
    /// <summary>An SCP instance in a human body (SCP-022-1): the S-NAV Ultimate shows it red with this number, not as its role.</summary>
    public string ScpTag = "";
    public float Health = 100, Stamina = 100, Fear;
    /// <summary>0..1: how readily this one throws punches.</summary>
    public float Aggression;
    /// <summary>Keycard level it carries (doors it can open).</summary>
    public int KeyLevel;
    /// <summary>What it's carrying (item temp name), null when empty-handed. Guards gun down a
    /// Class-D carrying a weapon or an SCP object and capture the rest (user design, 2026-11-30).</summary>
    public string? Carried;
    /// <summary>Its post (guards) or home area (others), Godot metres.</summary>
    public float HomeX, HomeY, HomeZ;
    /// <summary>Ticks left knocked out (lying down), and whether it has dropped its keycard.</summary>
    public float KnockedOut;
    public bool Looted, Surrendered, Detained;
    /// <summary>Wearing an SCP (an SCP-010 collar): guards and MTF shoot them on sight.</summary>
    public bool WearsScp;
    /// <summary>What it has picked up or been handed (hidden ItemNodes, Picked = true). Searching
    /// the body once it's dead or knocked out gives them to the player (Inventory.LootBody).</summary>
    public readonly List<ItemNode> Pack = new();

    /// <summary>Puts a world item into the pack: hidden, out of reach, carried along.</summary>
    public void Stash(ItemNode it) { it.Data.Picked = true; it.Data.Dropped = -1; it.Visible = false; Pack.Add(it); }

    /// <summary>Drops items on the floor around the body (each becomes an ordinary world item again).</summary>
    public void Spill(IEnumerable<ItemNode> items) => SpillAround(this, Pack, items);

    public List<ItemNode> LootPack => Pack;
    public void RestorePack(IEnumerable<ItemNode> items) { Pack.Clear(); Pack.AddRange(items); _gunChecked = true; }
    public bool CanLoot => IsDead || KnockedOut > 0;
    public Node3D Body => this;
    public void SpillItems(IEnumerable<ItemNode> items) => Spill(items);

    /// <summary>Drops items from a pack onto the floor around a body.</summary>
    public static void SpillAround(Node3D body, List<ItemNode> pack, IEnumerable<ItemNode> items)
    {
        int i = 0;
        foreach (var it in items.ToArray())
        {
            pack.Remove(it);
            float a = i++ * 1.3f + (float)System.Random.Shared.NextDouble() * 0.6f;
            var pos = body.GlobalPosition + new Vector3(Mathf.Cos(a) * 0.35f, 0.25f, Mathf.Sin(a) * 0.35f);
            it.GlobalPosition = pos;
            var b = pos / K;
            it.Data.X = b.X; it.Data.Y = b.Y; it.Data.Z = -b.Z;
            it.Data.Picked = false; it.Data.Dropped = 1; it.Data.DropSpeed = 0;
            it.Visible = true;
            it.Wake();
        }
    }

    /// <summary>An SCP-010 collar comes loose when its wearer dies and falls to the floor.</summary>
    void DropCollar()
    {
        WearsScp = false; Crouching = false;
        var c = GetNodeOrNull<Node3D>("Collar");
        var at = c?.GlobalPosition ?? GlobalPosition + Vector3.Up * 0.5f;
        c?.QueueFree();
        var b = at / K;
        var it = Facility.SpawnItem("SCP-010 Collar", "scp010collar", b.X, b.Y, -b.Z);
        it.Wake();
    }
    /// <summary>Crouched (an SCP-010 puppet copying the player): harder to spot.</summary>
    public bool Crouching;
    /// <summary>SCP-041's broadcast: given an NPC's world position, true when it can hear the player's thoughts.</summary>
    public static System.Func<Vector3, bool>? HearsPlayerThoughts;
    /// <summary>This trip's roll for route variety (Population.Detour).</summary>
    public int RouteSeed = System.Random.Shared.Next();
    /// <summary>Class-D: ticks it stays a target for guards after running, fighting or fleeing an order.</summary>
    public float HostileTimer;

    public bool Autonomous => Role != HumanRole.None;
    public string BrainState => $"{Role} {_goal} hp{Health:0} st{Stamina:0} fear{Fear:0} key{KeyLevel} route{_route.Count} spd{CurrSpeed:0.000}{(KnockedOut > 0 ? " KO" : "")}{(IsDead ? " DEAD" : "")}";
    internal bool Down => KnockedOut > 0 || IsDead;

    // ---------------------------------------------------------------- shared world state

    /// <summary>Where escorted Class-D are taken (the Class-D area), Godot metres.</summary>
    public static Vector3 HoldPoint;
    /// <summary>The player (a Class-D) in guards' eyes: hostile until, detained, last time they hit someone.</summary>
    public static float PlayerHostile { get => Truce ? 0 : Me?.GuardHostile ?? 0; set { if (Me is { } p) p.GuardHostile = value; } }
    public static float PlayerDetainedTimer { get => Me?.GuardDetained ?? 0; set { if (Me is { } p) p.GuardDetained = value; } }
    /// <summary>Co-op: these three are each player's own; they read the focused player's (the NPC's target while it thinks).</summary>
    static ScpcbD.Player.PlayerController? Me => ScpcbD.Player.Players.Focus;
    /// <summary>SCP-034: who the player looks like right now (null = themself, a Class-D). As a guard or a
    /// scientist they aren't ordered about or shot for carrying weapons.</summary>
    public static HumanRole? PlayerDisguise { get => Me?.Disguise; set { if (Me is { } p) p.Disguise = value; } }
    static bool PlayerPassesAsStaff => PlayerDisguise is HumanRole.Guard or HumanRole.Scientist || Me?.Face180 != null;
    /// <summary>SCP-034 (user 2026-12-12: "allow the player or npc pass by groups or other factions that would normally be
    /// hostile to them"): while the player wears a face, nobody who'd be hostile picks them out - until they attack.</summary>
    public static bool PlayerDisguised => (PlayerDisguise != null || Me?.Strange180 == true || Me?.NewFace == true || ScpcbD.Annex.Scp141.Innocent(Me)) && Time.GetTicksMsec() - PlayerLastAttackMs > 3000;

    /// <summary>An NPC wearing a face cut with SCP-034: how everyone else reads it (its real role still drives its own
    /// choices and its group).</summary>
    public HumanRole? Disguise;
    float _disguiseT; NpcHuman? _disguiseDonor;
    public HumanRole Seen => Face180 ?? Disguise ?? Role;
    /// <summary>SCP-180: taken for somebody else (null = no; None = for a thing).</summary>
    public HumanRole? Face180;
    (Kind type, string model, string? tex, string skin)? _ownLook;

    /// <summary>An NPC carrying SCP-034 nicks the first person of another kind it gets close to and wears their face for
    /// three minutes (less if they die), the way the player does: it leaves its group and walks past their side.</summary>
    void Scp034Tick()
    {
        const float dt = 10f / 70;
        if (Disguise != null)
        {
            _disguiseT -= dt;
            bool gone = _disguiseDonor == null || !IsInstanceValid(_disguiseDonor) || _disguiseDonor.IsDead;
            if (_disguiseT <= 0 || gone || IsDead) EndDisguise();
            return;
        }
        if (Carried != "scp034" || Down || Is035) return;
        var mark = _seen.FirstOrDefault(h => IsInstanceValid(h) && !h.IsDead && !h.Down && h.Role != HumanRole.None && h.Role != Role && !h.Is035 && !h.WearsScp && P.DistanceTo(h.P) < 1.4f);
        if (mark == null) return;
        mark.Hurt(4);
        if (Group is { } g) Leave(this, g, "SCP-034");
        Disguise = mark.Role; _disguiseT = 180; _disguiseDonor = mark;
        _ownLook = (Type, _model, _tex, Skin);
        Type = mark.Type; LoadModel(mark._model, mark._tex); if (mark.Skin != "") Reskin(mark.Skin);
        _targetNpc = null; _targetPlayer = false; SetGoal(Goal.Escape);
        Shout($"{DisplayName} nicks {mark.DisplayName} with a black blade, presses it to their own arm, and is suddenly wearing {mark.DisplayName}'s face.", 70 * 5);
        GD.Print($"[034] {Name} wears {mark.Name}'s face ({mark.Role})");
    }

    void EndDisguise()
    {
        Disguise = null; _disguiseDonor = null;
        if (_ownLook is { } o && !IsDead) { Type = o.type; LoadModel(o.model, o.tex); if (o.skin != "") Reskin(o.skin); }
        _ownLook = null;
        GD.Print($"[034] {Name}'s borrowed face fades");
    }
    public static ulong PlayerLastAttackMs;
    /// <summary>A guard is currently giving the player an order (only one at a time).</summary>
    public static NpcHuman? PlayerOrderedBy { get => Me?.OrderedBy; set { if (Me is { } p) p.OrderedBy = value; } }
    /// <summary>Loud noises (gunshots, fights) this second: brains react to them.</summary>
    static readonly List<(Vector3 at, float loud, ulong ms, NpcHuman? brawler)> Noises = new();
    /// <summary>The last few noises (where, how far they carry, when), for annex SCPs that react to sound (SCP-097).</summary>
    public static IReadOnlyList<(Vector3 at, float loud, ulong ms, NpcHuman? brawler)> RecentNoises() => Noises;
    /// <param name="brawler">whose punch it was: that only frightens those who see it (Perceive)</param>
    public static void Noise(Vector3 at, float loudMetres, NpcHuman? brawler = null) { Noises.Add((at, loudMetres, Time.GetTicksMsec(), brawler)); if (Noises.Count > 32) Noises.RemoveAt(0); }

    /// <summary>Item temp names guards treat as weapons in a Class-D's hands, and keycards they won't tolerate.</summary>
    public static readonly HashSet<string> WeaponItems = new() { "scp034", "knife", "scalpel", "usp", "gun", "scp1123", "sword143", ScpcbD.World.Guns.P90 };

    /// <summary>The gun in its pack (a P90), or null.</summary>
    public ItemNode? Gun { get { foreach (var i in Pack) if (ScpcbD.World.Guns.IsGun(i.Data.TempName)) return i; return null; } }
    /// <summary>Has a gun with rounds left (in the magazine or spare).</summary>
    public bool HasGun => Tied190 <= 0 && !ArmBroken && Gun is { } g && (g.Data.State + g.Data.State2 > 0 || Pack.Any(i => ScpcbD.World.Guns.IsMag(i.Data.TempName) && i.Data.State > 0));
    /// <summary>Armed: a gun, a melee weapon or an SCP weapon in hand or pack.</summary>
    public bool Armed
    {
        get
        {
            if (Carried != null && WeaponItems.Contains(Carried)) return true;
            foreach (var i in Pack) if (WeaponItems.Contains(i.Data.TempName)) return true;
            return false;
        }
    }
    static bool HighKey(string t) => t is "key3" or "key4" or "key5" or "key6" or "keyomni";
    static bool CarriesDanger(string? t) => t != null && (WeaponItems.Contains(t) || t.StartsWith("scp", System.StringComparison.OrdinalIgnoreCase) || HighKey(t));
    /// <summary>A Class-D this one will shoot rather than capture: carrying a weapon/SCP/ high key, or already hostile.</summary>
    bool LethalTo(NpcHuman d) => (d.WearsScp && !d.IsDead) || (d.Seen == HumanRole.ClassD && !d.Surrendered && (CarriesDanger(d.Carried) || d.HostileTimer > 0));

    // ---------------------------------------------------------------- brain state (not saved)

    enum Goal { Idle, Wander, Escape, Flee, Fight, Comply, Follow, Hold, Order, Escort, Shoot, Return, Surrender, Explore, Fetch, Loot, Group, Counter, Party, Station, Recall }
    Goal _goal = Goal.Idle;
    float _goalTimer, _thinkTimer = (float)System.Random.Shared.NextDouble() * 20, _attackCd, _reloadCd, _barkCd, _orderTimer, _stuckTimer;
    readonly List<Vector3> _route = new();
    public Vector3? ShaftNext => _route.Count > 0 ? _route[0] : PathStatus == 1 && PathLocation < _path.Length ? _path[PathLocation]?.G3 : null; public bool RidesLifts => true;
    public void ShaftSwap(Vector3 to) { if (_route.Count > 0) _route[0] = to; else Shafts.Swap(_path, PathLocation); }
    /// <summary>Test: the way it means to go (--roomwalk --walklog).</summary>
    public IEnumerable<Vector3> TestRoute => _route;
    Vector3 _routeGoal, _lastPos;
    NpcHuman? _targetNpc;      // fight / order / escort / shoot target (null + _targetPlayer = player)
    bool _targetPlayer;
    /// <summary>Fighting or shooting the player right now.</summary>
    public bool FightsPlayer => _targetPlayer && !IsDead && _goal is Goal.Fight or Goal.Shoot;
    NpcHuman? _leader;         // who a compliant Class-D or a scientist follows
    Vector3 _threat;           // where the scariest thing is
    bool _hasThreat;
    float _lunge;              // punch lunge animation ticks
    bool _running;
    // escaping past doors (user design 2026-11-30 / 2026-12-08): never wait at a door. The door that
    // cut the way out, doors found shut first-hand (when), rooms already searched (the mental map),
    // the room being searched now, and a keycard being fetched
    DoorNode? _cutDoor, _lastLogDoor;
    readonly Dictionary<Sim.Map.DoorInstance, ulong> _knownShut = new();
    readonly HashSet<Sim.Map.RoomInstance> _searched = new();
    // (user design 2026-12-09) Stopped by a checkpoint in lockdown, it reads the monitor there and
    // remembers which room's controls lift it; it then searches rooms it hasn't been in until it finds
    // that one (or goes straight back if it has already been there), works the controls, and heads
    // for the checkpoint again.
    string? _needControl;
    Sim.Map.RoomInstance? _exploreRoom;
    readonly Dictionary<Sim.Map.RoomInstance, int> _exploreTries = new();
    ItemNode? _fetch;
    // gear or a gun it saw but couldn't get to (on a shelf out of reach, behind a barrier, past a locked door): left
    // alone for a minute. Without it the NPC went for the same item again at every think, and each try planned a route
    // that never got there (4-player stress test, user 2026-12-21: ~115 route searches a second from fetches alone)
    readonly Dictionary<ItemNode, ulong> _fetchGaveUp = new();
    ulong _fetchSince; int _fetchPlans;
    bool FetchGaveUp(ItemNode it) => _fetchGaveUp.TryGetValue(it, out var until) && Engine.GetPhysicsFrames() < until;
    void GiveUpFetch()
    {
        if (_fetch != null && IsInstanceValid(_fetch))
        {
            if (_fetchGaveUp.Count > 24) foreach (var k in _fetchGaveUp.Where(kv => Engine.GetPhysicsFrames() >= kv.Value || !IsInstanceValid(kv.Key)).Select(kv => kv.Key).ToList()) _fetchGaveUp.Remove(k);
            _fetchGaveUp[_fetch] = Engine.GetPhysicsFrames() + 70 * 60;
            if (PopLog) GD.Print($"[KIT] {Name} gives up on the {_fetch.Data.Name} for now");
        }
        _fetch = null;
    }
    // guards: the SCP chambers of the zone they're posted in, and that zone (they know what's in them)
    HashSet<Sim.Map.RoomInstance>? _knownScpRooms;
    int _postZone = -1;
    int _postRegion = -1;
    int PostZone => _postZone >= 0 ? _postZone : (_postZone = PostRoom()?.Zone ?? -2);
    /// <summary>The region of the multi-zone map they're posted in (-1 on CB's map, where a zone is one band).</summary>
    int PostRegion { get { if (_postZone < 0) _ = PostZone; return _postRegion; } }
    Sim.Map.RoomInstance? PostRoom() { var r = Population.RoomAt(Home); _postRegion = r?.Region ?? -1; return r; }
    /// <summary>Is this room in the zone they're posted to (on the multi-zone map: the same region; a guard
    /// knows their own wing, not every LCZ of the facility).</summary>
    bool OnPost(Sim.Map.RoomInstance r) => r.Zone == PostZone && r.Region == PostRegion;
    public bool KnowsScpRoom(Sim.Map.RoomInstance r) => Role == HumanRole.Guard && (_knownScpRooms ??= KnownScpRooms()).Contains(r);
    /// <summary>Their own post's chambers, plus every chamber of a zone whose map they've read (NpcHuman.Map.cs).</summary>
    HashSet<Sim.Map.RoomInstance> KnownScpRooms()
    {
        var s = Population.ScpRoomsInRegion(PostZone, PostRegion);
        foreach (var r in Population.AllRooms) if (Population.IsScpRoom(r) && HasZoneMap(r.Zone)) s.Add(r);
        return s;
    }
    static int _plansThisTick; static ulong _planTick;
    static bool PopLog => System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;
    static readonly System.Collections.Generic.HashSet<NpcHuman> _wdiag = new();

    const float VeryFar = 120f;   // metres: past this from every player, a slower think rate (Coasting)
    const float NearPlayer = 45f;   // metres: closer than this, full physics; else cheap travel

    Vector3 Home => new(HomeX, HomeY, HomeZ);
    // (perf 2026-12-27: their own thinking reads this up to a hundred times a tick: read once as it starts, kept till they move
    // themselves or are done thinking - BrainTick; anyone else asking in between gets the live one)
    bool _pKept; Vector3 _pV;
    Vector3 P => _pKept ? _pV : GlobalPosition;
    // perf 2026-12-24: where they were when this tick first asked, for everyone else's "who is near" (140 people asking after 140
    // others: one engine call each a tick, not thousands), and the engine's id for them (it never changes)
    ulong _atF = ulong.MaxValue; Vector3 _atV;
    internal Vector3 At { get { ulong f = ScpcbD.Core.Tick.Frame; if (f != _atF) { _atF = f; _atV = GlobalPosition; } return _atV; } }
    ulong _iid; ulong Iid => _iid != 0 ? _iid : _iid = GetInstanceId();
    Vector3 PlayerPos => Player.GlobalPosition;

    /// <summary>Called by the population when it places this one.</summary>
    public void MakeAutonomous(HumanRole role, Vector3 home, int keyLevel)
    {
        Role = role; KeyLevel = keyLevel;
        HomeX = home.X; HomeY = home.Y; HomeZ = home.Z;
        Aggression = (float)System.Random.Shared.NextDouble() * (role == HumanRole.ClassD ? 1f : 0.5f);
        Speed = 0.015f;
    }

    // ---------------------------------------------------------------- tick

    bool _coasted;   // this tick only coasted: far away and unseen
    void BrainTick(ref float move, float prev)
    {
        _pV = GlobalPosition; _pKept = true;
        try { BrainBody(ref move, prev); } finally { _pKept = false; }
    }

    void BrainBody(ref float move, float prev)
    {
        _coasted = false;
        long __g = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        using (ScpcbD.Core.LoadProf.T("h.group")) GroupTick(); ChamberTick();
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("(group tick)", __g);
        if (_attackCd > 0) _attackCd--;
        if (OpenCheckpointsAt > 0 && Engine.GetPhysicsFrames() == (ulong)OpenCheckpointsAt) TestOpenCheckpoints();
        if (_reloadCd > 0) _reloadCd--;
        if (_barkCd > 0) _barkCd--;
        if (HostileTimer > 0) HostileTimer--;
        // a guard's fall ends slumped sitting (287); lying dead is 288, the pose of CB's placed dead guards like the one on
        // SCP-079's stairs (user 2026-12-14)
        if (IsDead) { if (Rising) { RiseTick(false); return; } if (Type == Kind.Guard) { if (Frame < 288) { Animate(249, 287, 0.3f, false); if (Frame >= 286.9f) SetFrame(288); } } else Animate(1, 19, 0.25f, false); return; }
        if (KnockedOut > 0)
        {
            KnockedOut--;
            // (hit again on their way up: back down they go)
            if (KnockedOut > RiseTicks) { if (Rising) RiseTick(false); else LieTick(); }
            else { KnockedOut = Mathf.Max(KnockedOut, 1); if ((Rising || LieTick()) && RiseTick(true)) KnockedOut = 0; }
            CurrSpeed = 0;
            if (KnockedOut <= 0) { Health = Mathf.Max(Health, KnockoutAt + 10); Fear = 80; Surrendered = false; }
            return;
        }
        // meters
        Stamina = Mathf.Min(100, Stamina + (_running ? SquadJob != null ? -0.08f : -0.25f : 0.12f));
        if (Stamina <= 0) _running = false;
        Fear = Mathf.Clamp(Fear - 0.04f, 0, 100);
        if (Health < MaxHealth && Health > 0) Health = Mathf.Min(MaxHealth, Health + 0.003f);

        // think-rate LOD (stress test 2026-12-18, user-approved): out of view and over 45 m from the player, two ticks in
        // three only coast - timers count, the route is walked at the current pace - and the third thinks and acts in full.
        // Never for SCPs or Omega-7 (SCP-105 thinks over long distances: user 2026-12-18), nor mid-fight or at a tesla gate
        if (Coasting()) { CoastTick(ref move); _coasted = true; return; }
        bool __p = ScpcbD.Core.Prof.On; long __t0 = __p ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        MapTick();
        if (--_thinkTimer <= 0) { _thinkTimer = 10; using (ScpcbD.Core.LoadProf.T("npc.perceive")) Perceive(); if (CopyOfPlayer) CopyThink(); if (__p) { ScpcbD.Core.Prof.Add("(npc perceive)", __t0); __t0 = System.Diagnostics.Stopwatch.GetTimestamp(); } using (ScpcbD.Core.LoadProf.T("npc.decide")) { var __was = _goal; long __d = ScpcbD.Core.LoadProf.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0; _dMs = 0; _dm = System.Diagnostics.Stopwatch.GetTimestamp(); _dk = 0; Decide(); DM(-1); if (__d != 0 && System.Diagnostics.Stopwatch.GetElapsedTime(__d).TotalMilliseconds > 5) GD.Print($"[slowdecide] after {_dWorst} ({_dMs:0.0}) {Name} {Role} {__was}>{_goal} {System.Diagnostics.Stopwatch.GetElapsedTime(__d).TotalMilliseconds:0.0} ms, group {Group?.Members.Count ?? 0}, party {InParty}, cut {_cutDoor != null}, control {_needControl != null}"); } if (__p) { ScpcbD.Core.Prof.Add("(npc decide)", __t0); __t0 = System.Diagnostics.Stopwatch.GetTimestamp(); } }
        using (ScpcbD.Core.LoadProf.T(ScpcbD.Core.LoadProf.On ? ActName[(int)_goal] : "")) Act(ref move);
        // a sound behind them: someone standing about turns to look (on the move, their path has their facing)
        if (_heardT > 0) { _heardT--; if (!_seesPlayer && CurrSpeed < 0.004f && !Down) TurnTo(_heardAt, 5); }
        if (__p) ScpcbD.Core.Prof.Add(ScpcbD.Core.Prof.Detail ? "(npc act " + _goal + ")" : "(npc act)", __t0);

        // animation
        float spd = CurrSpeed;
        if (_lunge > 0) _lunge--;
        if (Type == Kind.Guard)
        {
            if (_goal == Goal.Shoot && _reloadCd > 28) Animate(245, 248, 0.35f);
            else if (_goal is Goal.Shoot or Goal.Order && spd < 0.004f) { if (Frame < 302 || Frame > 344) SetFrame(302); Animate(302, 344, 0.35f); }
            else if (spd < 0.004f) Animate(77, 201, 0.2f);
            else if (_running) Animate(39, 76, spd * 40);
            else Animate(1, 38, spd * 40);
            if (spd > 0.004f && ((prev < 5 && Frame >= 5) || (prev < 23 && Frame >= 23) || (prev < 43 && Frame >= 43) || (prev < 61 && Frame >= 61))) Step(2, 0.4f, 0.6f);
        }
        else
        {
            if (Crouching) { if (spd < 0.004f) Animate(366, 381, 0.05f, false); else Animate(382, 406, spd * 18); }   // (SCP-038's D-9341, sneaking with the player)
            else if (spd < 0.004f) Animate(210, 235, 0.1f);
            else if (_running) Animate(301, 319, spd * 18);
            else Animate(236, 260, spd * 18);
            if (!Crouching && spd > 0.004f && (((prev < 244 && Frame >= 244) || (prev < 256 && Frame >= 256)) || ((prev < 309 && Frame >= 309) || (prev <= 319 && Frame <= 301 && prev > Frame && _running)))) Step(_running ? 1 : 0, 0.3f, 0.5f);
        }
    }

    // ---------------------------------------------------------------- perception

    readonly List<NpcHuman> _seen = new();
    bool _seesPlayer;
    public bool SeesPlayerNow => _seesPlayer;
    /// <summary>For --stealthtest: as if the player had never been there.</summary>
    public void ForgetPlayer(float yaw) { _seesPlayer = false; _playerAlertT = 0; _heardT = 0; _yaw = _holdYaw = Angle = yaw; }
    int _playerAlertT, _heardT;   // ticks: still tracking the player after a sighting; turning to a sound
    Vector3 _heardAt;

    bool _knowInit;
    void Perceive()
    {
        if (!_knowInit) { _knowInit = true; StartKnowledge(); }
        _seen.Clear();
        _hasThreat = false;
        float bestScare = 0;
        var P = this.P; var eye = P + Vector3.Up * 1.5f;
        // other humans
        _cast.Clear(); _castAt = ScpcbD.Core.Tick.Frame;
        foreach (var h in Around(P))
        {
            if (h == this || !IsInstanceValid(h)) continue;
            float d = P.DistanceTo(h.At);
            if (d > SightRange || !ClearTo(eye, h)) continue;
            _seen.Add(h);
            if (h.IsDead && d < 10) StatFear("body", Role == HumanRole.Guard ? 0.3f : 1.2f);
            if (h.IsDead && d < 10) Fear = Mathf.Min(100, Fear + (Role == HumanRole.Guard ? 0.3f : 1.2f));
        }
        // a scientist is spooked by a nearby agitated or armed D-class; a guard is their protection, never a threat
        if (Role == HumanRole.Scientist)
            foreach (var h in _seen)
                if (h.Seen == HumanRole.ClassD && !h.Down)
                {
                    float d = P.DistanceTo(h.P);
                    if (d < 14 && (h.HostileTimer > 0 || CarriesDanger(h.Carried) || (h.Aggression > 0.6f && d < 9)))
                    { float sc = 14f - d; if (sc > bestScare) { bestScare = sc; _threat = h.P; _hasThreat = true; } StatFear("Class-D near", sc * 0.5f); Fear = Mathf.Min(100, Fear + sc * 0.5f); }
                }
        // sight and hearing (World/Npcs/Stealth.cs): in front of them, close at their side, or heard and turned to
        StatLooks++;
        bool wasSeen = _seesPlayer;
        _seesPlayer = false;
        if (Player.KillTimer >= 0 && P.DistanceTo(PlayerPos) < 22)
        {
            bool los = LineOfSight(eye, Player.Camera.GlobalPosition);
            var sense = Stealth.Check(P, Forward3(), Player, los, 22, _playerAlertT > 0 || FightsPlayer);
            _seesPlayer = sense == Stealth.Sense.Seen;
            if (_seesPlayer) _playerAlertT = 210;   // ~3 s of keeping track once seen
            else if (sense == Stealth.Sense.Heard) { _heardAt = PlayerPos; _heardT = 120; if (Role == HumanRole.Guard && !Truce && !PlayerPassesAsStaff && !PlayerDisguised) GiveLead(PlayerPos, false, 1, "footsteps"); }
            if (Stealth.Log && _seesPlayer != wasSeen)
            {
                var toP = PlayerPos - P; toP.Y = 0;
                float off = Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(Forward3().Dot(toP.Normalized()), -1, 1)));
                GD.Print($"[stealth] {DisplayName} ({Role}) {(_seesPlayer ? "SEES" : "lost")} the player at {toP.Length():0.0} m, {off:0} deg off their facing{(Player.Crouch ? ", crouching" : "")}");
            }
            if (Stealth.Log && sense == Stealth.Sense.Heard && _heardT == 120) GD.Print($"[stealth] {DisplayName} hears something ({P.DistanceTo(PlayerPos):0.0} m, noise {Player.PlayerSoundVolume:0.0})");
        }
        if (_playerAlertT > 0) _playerAlertT -= 10;
        // SCP-041: an armed one near the patient hears the player's thoughts - knows where they are, seen or not
        if (!_seesPlayer && Player.Huntable && HasGun && HearsPlayerThoughts?.Invoke(GlobalPosition) == true) _seesPlayer = true;
        // SCP-113: a face nobody knows, until a guard sees it do something wrong
        if (_seesPlayer && Role == HumanRole.Guard && Player.NewFace && PlayerMisbehaving())
        {
            Player.NewFace = false; PlayerHostile = Mathf.Max(PlayerHostile, 70 * 20);
            Shout("Guard: \"Hey! That one too!\"", 70 * 3);
        }
        // SCPs (any non-human NPC of the facility nearby and visible)
        foreach (var n in Scps())
        {
            if (n is Npc173 { ModelVisible: false }) continue;   // held out of sight by an event (the 173 hallway scene): nothing there to see
            float d = P.DistanceTo(n.GlobalPosition);
            // a guard knows the SCPs of the zone they're posted in (user design 2026-12-08): aware of
            // one nearby without seeing it, and steadier about it (they know the protocol)
            bool known = Role == HumanRole.Guard && d < 24 && Population.RoomAt(n.GlobalPosition) is { } sr && OnPost(sr);
            // someone who knows this SCP spots it further off (they know what to look for)
            bool trained = Knows(ScpKind(n));
            if (d > (known || trained ? 24 : 16)) continue;
            if (!known && !LineOfSight(eye, n.GlobalPosition + Vector3.Up)) continue;
            bool eyes = Role == HumanRole.Guard && (!known || LineOfSight(eye, n.GlobalPosition + Vector3.Up)); if (eyes) Report(n);
            if (StandsTo(n) || PressesOn(n, d, eye)) continue;
            float scare = Mathf.Max(0, 16 - d) * (Role == HumanRole.Guard ? (known ? 0.35f : 0.7f) : 1.4f);
            if (trained && ThreatFor(n) is { Hostile: false }) scare = 0;   // they know it does nothing by itself
            StatFear(n.GetType().Name, scare); Fear = Mathf.Min(100, Fear + scare);
            if (scare > bestScare) { bestScare = scare; _threat = n.GlobalPosition; _hasThreat = true; }
            WatchThreat(n, d);
            if (scare > 0 && HostileScp(n) || ThreatFor(n) is { Hostile: true }) RememberDanger(n.GlobalPosition);
            // a hostile SCP on the loose that they can see (or a guard knows is close): everyone runs,
            // guards included (user design 2026-12-09); a pistol or a P90 doesn't stop these
            if (!Fearless && RunsFrom(n) && (d < (trained ? 22 : 14) && (!known || d < 9 || LineOfSight(eye, n.GlobalPosition + Vector3.Up))))
            {
                // knowing it (or a leader who does): its counter; not knowing it: a frozen moment, then flight
                if (_goal is not (Goal.Surrender) && !Surrendered && CompelAt == null && ReactToScp(n, d))
                {
                    _threat = n.GlobalPosition; _hasThreat = true; bestScare = 999;
                    if (_goal is Goal.Fight or Goal.Shoot or Goal.Order or Goal.Escort or Goal.Hold or Goal.Return or Goal.Loot or Goal.Fetch) { _targetNpc = null; _targetPlayer = false; }
                    continue;
                }
                Fear = Mathf.Max(Fear, FleeAt + 6); _threat = n.GlobalPosition; _hasThreat = true; bestScare = 999;
                if (_goal is Goal.Fight or Goal.Shoot or Goal.Order or Goal.Escort or Goal.Hold or Goal.Return or Goal.Loot or Goal.Fetch) { _targetNpc = null; _targetPlayer = false; }
                if (_goal != Goal.Flee && _goal != Goal.Surrender && !Surrendered && CompelAt == null)
                {
                    SetGoal(Goal.Flee, 70 * 6);
                    if (PopLog) GD.Print($"[FLEE] {Name} ({Role}) runs from {n.GetType().Name} at {d:0.0} m");
                }
            }
        }
        ShootAnnexThreat(eye);
        Remember(eye);
        Notice(); if (Role == HumanRole.Guard) Beam();
        // noises
        ulong now = Time.GetTicksMsec();
        foreach (var (at, loud, ms, brawler) in Noises)
        {
            if (brawler != null && !OldCrowd)
            {
                // a fist fight: only who sees it, and isn't in it or with them (with 99 Class-D every punch scared everyone within ten metres,
                // through walls, the fighters too: one brawl sent seventy running at once, stress test 2027-01-01). Class-D are used to
                // fights: on edge, no more
                if (now - ms >= 160 || brawler == this || _goal is Goal.Fight or Goal.Shoot || Group != null && Group == brawler.Group || !_seen.Contains(brawler) || P.DistanceTo(at) >= loud) continue;
                if (Role == HumanRole.ClassD) { Fear = Mathf.Max(Fear, Mathf.Min(FleeAt - 10, Fear + 6)); continue; }
            }
            if (now - ms < 160 && P.DistanceTo(at) < loud) { StatFear($"noise {loud:0}", 12); Fear = Mathf.Min(100, Fear + (Role == HumanRole.Guard ? 4 : 12)); if (!_hasThreat) { _threat = at; _hasThreat = Role != HumanRole.Guard; } }
        }
        // a guard shooting nearby is a threat to Class-D
        if (Role == HumanRole.ClassD)
            foreach (var h in _seen)
                if (h.Role == HumanRole.Guard && !h.Down && h._goal == Goal.Shoot && (h._targetNpc == this || h._targetNpc == null)) { StatFear("guard shooting", 6); _threat = h.P; _hasThreat = true; Fear = Mathf.Min(100, Fear + 6); }
    }

    /// <summary>The SCPs that roam the map and kill: everyone runs from these.</summary>
    static bool HostileScp(Node3D n) => n is Npc173 or Npc106 or Npc096 or Npc049 or NpcZombie or Npc008 or Npc939 || n.GetType().Name == "Npc966";

    static readonly List<Node3D> ScpCache = new();
    static ulong _scpCacheMs;
    IEnumerable<Node3D> Scps()
    {
        if (ScpProof) return System.Array.Empty<Node3D>();   // it pays them no attention either
        ulong now = Time.GetTicksMsec();
        if (now - _scpCacheMs > 2000)
        {
            _scpCacheMs = now;
            ScpCache.Clear();
            // the facility's own (not by who asks: staff who hang under an SCP's room found none there, and then nobody saw SCP-173 or SCP-106 for two seconds)
            var root = ScpcbD.Game.Events.EventSystem.Current?.Scp173 is { } any && IsInstanceValid(any) ? any.GetParent() : GetParent();
            if (root != null)
                foreach (var c in ScpNodes.Under(root))
                    if (c is Node3D n3 && n3.Visible && n3.GetType().Namespace == "ScpcbD.World.Npcs" && n3 is not NpcHuman && n3 is not NpcMtf
                        && n3.GetType().Name is not ("NpcApache" or "NpcTentacle" or "NpcDummy" or "NpcBasic") && n3.GlobalPosition.Y > -20)
                        ScpCache.Add(n3);
            // the annex SCPs loose in the facility
            foreach (var t in AnnexThreats) if (t.IsActive) ScpCache.Add(t.Node);
        }
        // the cache lives 2 s: something in it may have been freed since (SCP-035's mask picked up)
        if (ScpCache.Exists(n => !IsInstanceValid(n))) ScpCache.RemoveAll(n => !IsInstanceValid(n));
        return ScpCache;
    }

    bool LineOfSight(Vector3 a, Vector3 b)
    {
        var q = ScpcbD.Core.Ray.Q(a, b, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.CastClear(q);
    }

    // ---------------------------------------------------------------- decisions

    float FleeAt => Role switch { HumanRole.Guard => 88, HumanRole.Scientist => 45, _ => 60 };

    T Timed<T>(string name, System.Func<NpcHuman, T> f) { using var __lp = ScpcbD.Core.LoadProf.T(name); return f(this); }
    static readonly bool DMOn = ScpcbD.Core.LoadProf.On; static long _dm; static int _dk, _dWorst; static double _dMs;
    static void DM(int k) { if (!DMOn) return; long n = System.Diagnostics.Stopwatch.GetTimestamp(); double ms = (n - _dm) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; if (ms > _dMs) { _dMs = ms; _dWorst = _dk; } _dm = n; _dk = k; }
    void Decide()
    {
        DM(1); if (Is035 && Decide035()) return;
        DM(2); if (_shunT > 0 && (_shunT -= 10f / 70) <= 0) NoGroup = false;   // the scare from SCP-035 has worn off
        Scp034Tick();
        DM(3); if (_needControl != null && _goal is not (Goal.Flee or Goal.Fight or Goal.Shoot or Goal.Surrender) && TryLiftLockdown()) return;
        DM(4); if (_goalTimer > 0) _goalTimer -= 10;
        // badly hurt and still being hurt: give up
        DM(5); if (Role != HumanRole.Guard && !Is035 && !Berserk && !_groupFight && Health < 35 && Fear > 50 && !(Role == HumanRole.ClassD && _targetPlayer && _goal is Goal.Fight or Goal.Shoot)) { SetGoal(Goal.Surrender); Surrendered = true; return; }
        DM(6); if (Surrendered && Health >= 40) Surrendered = false;

        DM(7); if (TreatSelf()) return;
        DM(8); if (_goal == Goal.Counter && _goalTimer > 0) return; // working a counter (or frozen at a sight)
        DM(9); if (Role == HumanRole.Guard && InParty && Chamber == null)
        {
            _targetPlayer = false;
            if (_goal is Goal.Shoot or Goal.Fight && TargetValid()) return;
            DecideParty(); return;
        }
        DM(10); if (Role == HumanRole.Guard) { DecideGuard(); return; }

        // fight back against whoever is beating on us, or run
        DM(11); if (_goal == Goal.Fight && _targetNpc is { } foe && ((foe.Down && !IsRivalLeader(foe)) || foe.IsDead || P.DistanceTo(foe.P) > (Group != null ? 14 : 6))) { _targetNpc = null; SetGoal(Goal.Idle); }
        DM(12); if (_goal is Goal.Fight or Goal.Shoot && _targetPlayer && (!Player.Huntable || P.DistanceTo(PlayerPos) > 12)) { _targetPlayer = false; SetGoal(Goal.Idle); }
        // a Class-D who's been hit by the player keeps hitting back (user design 2026-12-09); other fights break off when spent or scared
        DM(13); if (_groupFight && _targetPlayer && PlayerShowsWeapon) _groupFight = false; // the player drew a weapon: ordinary nerve again
        bool grudge = ((Role == HumanRole.ClassD || Berserk) && _targetPlayer) || _groupFight;
        DM(14); if (_goal == Goal.Fight && !grudge && (Stamina < 15 || Fear > FleeAt + 15)) SetGoal(Goal.Flee, 70 * 6);
        DM(15); if (_goal == Goal.Fight && HasGun) SetGoal(Goal.Shoot);
        DM(16); if (_goal is Goal.Fight or Goal.Shoot) return;
        // SCP-914, SCP-030: a machine job (user 2026-12-20; NpcHuman.Stations.cs)
        DM(17); if (_goal is not (Goal.Flee or Goal.Surrender or Goal.Comply or Goal.Follow) && DecideStation()) return;

        // a guard's order
        DM(18); if (_goal == Goal.Comply || _goal == Goal.Follow)
        {
            if (_leader == null || _leader.Down || !IsInstanceValid(_leader)) { _leader = null; SetGoal(Goal.Idle); }
            return;
        }
        // scientists: a guard protects them, so they follow a guard they can see (even with a D nearby)
        // instead of fleeing; D-class and others run from D-class, SCPs and gunfire (but never from guards)
        DM(19); if (Role == HumanRole.Scientist)
        {
            var g = _seen.Find(x => x.Seen == HumanRole.Guard && !x.Down && P.DistanceTo(x.P) < 16);
            if (g != null && Fear > 12)
            {
                // with groups: go over to the guard (and bring the rest of our group); it leads us out
                if (!NoGroups && g.CanJoin && Group?.Leader != g) { Merge(new[] { g.Group?.Leader ?? g }, (IReadOnlyList<NpcHuman>?)Group?.Members.ToList() ?? new[] { this }); if (Group != null) { SetGoal(Goal.Group); return; } }
                if (Group == null) { _leader = g; SetGoal(Goal.Follow); return; }
            }
        }
        // following a leader who knows the SCP: do as told, no panic (user design 2026-12-10)
        DM(20); if (_tactic != Tactic.None && _goal == Goal.Group && Group is { } og && og.Leader != this && IsInstanceValid(og.Leader) && !og.Leader.Down) return;
        DM(21); if (_hasThreat && Fear > FleeAt) { SetGoal(Goal.Flee, 70 * 5); return; }
        DM(22); if (_goal == Goal.Flee && _goalTimer > 0) return;
        // one of the player's group (NpcHuman.Party.cs)
        DM(23); if (InParty) { DecideParty(); return; }

        // a body nearby with something worth taking (user design 2026-12-09): a Class-D goes through
        // its pockets once nobody in authority is watching (and right after knocking someone down)
        // everyone else only for gear (user 2026-12-20), and openly
        DM(24); if (_goal != Goal.Loot && (Role != HumanRole.ClassD || !_seen.Exists(g => g.Seen == HumanRole.Guard && !g.Down)) && FindLoot(10) is { } body)
        {
            _lootBody = body; SetGoal(Goal.Loot, 70 * 15);
            var bp = body.Body.GlobalPosition;
            if (!PlanTo(bp)) { _route.Clear(); _route.Add(bp); }
            if (PopLog) GD.Print($"[LOOT] {Name} goes to search {body.Body.Name}");
            return;
        }
        DM(25); if (_goal == Goal.Loot && _goalTimer > 0 && _lootBody != null) return;
        // gear lying nearby (night vision, S-NAV, radio, a battery, a first aid kit): anyone picks it up
        DM(26); if (_goal != Goal.Fetch && FindKit(10) is { } kit)
        {
            SetGoal(Goal.Fetch); _fetch = kit; _routeGoal = kit.GlobalPosition;
            if (!PlanTo(kit.GlobalPosition)) { _route.Clear(); _route.Add(kit.GlobalPosition); }
            if (PopLog) GD.Print($"[KIT] {Name} goes for the {kit.Data.Name}");
            return;
        }
        // a gun on the floor nearby: Class-D (and scared scientists) arm themselves with it
        DM(27); if ((Role == HumanRole.ClassD || (Role == HumanRole.Scientist && Fear > 20)) && !HasGun && _goal != Goal.Fetch && FindGun(10) is { } gun)
        {
            SetGoal(Goal.Fetch); _fetch = gun; _routeGoal = gun.GlobalPosition;
            if (!PlanTo(gun.GlobalPosition)) { _route.Clear(); _route.Add(gun.GlobalPosition); }
            return;
        }
        // Class-D: violence on scientists (rob for a keycard) and on armed guards they've crossed with,
        // never on unarmed people — so a D robs a lone scientist only when no guard is watching
        DM(28); if (Role == HumanRole.ClassD && Aggression > (_cutDoor != null ? 0.45f : 0.7f) && Fear < 40 && Stamina > 40 && KeyLevel < 3)
            foreach (var h in _seen)
                if (h.Seen == HumanRole.Scientist && !h.Down && P.DistanceTo(h.P) < 9 && !_seen.Exists(g => g.Role == HumanRole.Guard && !g.Down))
                { _targetNpc = h; _targetPlayer = false; SetGoal(Goal.Fight); Bark(null); return; }
        // in a group and not its leader: keep a place beside it (NpcHuman.Group.cs)
        DM(29); if (Group is { } grp && grp.Leader != this && !(_goal == Goal.Fetch && _fetch != null && IsInstanceValid(_fetch) && _route.Count > 0))
        { if (_goal != Goal.Group) SetGoal(Goal.Group); return; }
        DM(30); if (_goal == Goal.Recall && _route.Count > 0) return;   // on the way to something remembered (NpcHuman.Plan.cs)
        DM(31); if (_goal is not Goal.Fetch && DecidePlan()) return;
        DM(32); if (_goal is Goal.Wander or Goal.Escape && _route.Count > 0) return;
        DM(33); if (_goal == Goal.Idle && _goalTimer > 0) return;
        DM(34); if (PopLog && Role != HumanRole.Guard && _wdiag.Add(this))
        {
            var wpt = Population.WanderPoint(this);
            var ext = Population.ExitFor(this);
            System.Func<System.Nullable<Vector3>, string> rr = t => t is { } tp ? (Population.Route(this, P, tp) is { } r ? r.Count + "pts" : "NONE") : "n/a";
            GD.Print($"[W] {Name} role={Role} key={KeyLevel} wp={(wpt is { } w ? w.ToString("0") : "null")} Rwp={rr(wpt)} ex={(ext is { } e ? e.ToString("0") : "null")} Rex={rr(ext)}");
        }
        DM(35); if (Detained && Role == HumanRole.ClassD) { SetGoal(Goal.Idle, 70 * 10); if (P.DistanceTo(HoldPoint) > 6) PlanTo(HoldPoint); return; }
        DM(36); if (_goal == Goal.Fetch && _fetch != null && IsInstanceValid(_fetch) && _route.Count > 0) return;
        DM(37); if (DecideExplore()) return;
        // head for the way out (design: every human is actively trying to reach a route to the gate);
        // a little wander keeps it from reading as a lockstep march, and a full idle only when stuck.
        // SetGoal must come BEFORE PlanTo: it clears the route on a goal change, so planning first
        // handed the NPC a route that SetGoal immediately wiped (why most Class-D never moved).
        DM(38); var ext2 = Timed("d.exit", Population.ExitFor);
        // no gate known yet (map memory, NpcHuman.Map.cs): look round the edge of what it knows, toward the way out
        DM(39); if (ext2 == null && Role != HumanRole.Guard && Timed("d.frontier", Population.FrontierFor) is { } edge)
        { SetGoal(Goal.Escape); if (PlanTo(edge)) return; }
        DM(40); if (ext2 is { } exit)
        {
            if (_cutKept is { } kept && IsInstanceValid(kept) && Now < _cutUntil && !kept.Open && P.DistanceTo(_exploreFrom) < 12 && (KnownShut(kept) || Crowded(kept))) { _cutDoor = kept; if (StartExplore()) return; }   // looked a moment ago
            SetGoal(Goal.Escape);
            bool ok = PlanTo(exit);
            if (ok && _cutDoor == null) return;                       // a way out: go
            // cut off: a door already found shut (or with someone stood stuck at it) isn't worth
            // walking back to; work through the mental map instead. A door not yet tried, try it.
            if (_cutDoor != null && (KnownShut(_cutDoor) || Crowded(_cutDoor))) { _cutKept = _cutDoor; _cutUntil = Now + 70 * 8; if (StartExplore()) return; }
            else if (ok) return;
        }
        DM(41); var wp2 = Timed("d.wander", Population.WanderPoint);
        DM(42); if (wp2 is { } wp) { SetGoal(Goal.Wander); if (PlanTo(wp)) return; }
        DM(43); if (PopLog && Role == HumanRole.ClassD)
        {
            string es = ext2 is { } ve ? ve.ToString("0") : "null";
            string ws = wp2 is { } vw ? vw.ToString("0") : "null";
            float dExt = ext2 is { } pe ? P.DistanceTo(pe) : -1;
            float dWp = wp2 is { } pw ? P.DistanceTo(pw) : -1;
            GD.Print($"[IDLE] {Name} ext={es} wp={ws} dExt={dExt:0.0} dWp={dWp:0.0}");
        }
        SetGoal(Goal.Idle, 70 * (3 + System.Random.Shared.Next(8)));
    }

    void DecideGuard()
    {
        using var __lq = ScpcbD.Core.LoadProf.T("d.DecideGuard");
        DM(44); if (_hasThreat && Fear > FleeAt) { _targetNpc = null; _targetPlayer = false; SetGoal(Goal.Flee, 70 * 5); return; }
        DM(45); if (_goal == Goal.Flee && _goalTimer > 0) return;
        // 1) lethal: a Class-D carrying a weapon/SCP/high key, one already hostile, or a hostile
        //    player — guards gun those down instead of capturing (user design, 2026-11-30)
        DM(46); if (_goal != Goal.Shoot || !TargetValid())
        {
            NpcHuman? lethal = null; float best = 999;
            foreach (var h in _seen)
                if ((h.Seen == HumanRole.ClassD || h.WearsScp) && !h.Down && LethalTo(h) && P.DistanceTo(h.P) < best) { best = P.DistanceTo(h.P); lethal = h; }
            bool playerHostile = _seesPlayer && (PlayerIsHostile() || ShootsPlayerOnSight);
            if (playerHostile && P.DistanceTo(PlayerPos) < best) { _targetNpc = null; _targetPlayer = true; SetGoal(Goal.Shoot); CallOut(); Bark("SFX\\Character\\MTF\\ThereHeIs" + (1 + System.Random.Shared.Next(5)) + ".ogg"); return; }
            if (lethal != null) { _targetNpc = lethal; _targetPlayer = false; SetGoal(Goal.Shoot); return; }
        }
        DM(47); if (_goal == Goal.Shoot) { if (!TargetValid() || (_targetPlayer && !PlayerIsHostile() && PlayerHostile <= 0 && !ShootsPlayerOnSight)) { SetGoal(Goal.Return); _targetPlayer = false; _targetNpc = null; } return; }
        DM(48); if (Chamber is { } room) { ChamberRound(room); return; }   // posted in an SCP's room (NpcHuman.Chamber.cs)
        DM(49); if (_goal is Goal.Order or Goal.Escort) return;
        DM(50); if (_needControl != null && _goal is Goal.Idle or Goal.Hold or Goal.Return && GuardGoToControls()) return;
        // on the way to the controls that lift a lockdown, or to a keycard they know is lying somewhere
        DM(51); if (_goal is Goal.Explore or Goal.Fetch && (_needControl != null || _fetch != null))
        {
            if (_route.Count > 0) return;
            if (_goal == Goal.Fetch) GiveUpFetch(); else _fetch = null;
            if (_needControl != null && GuardGoToControls()) return;
            if (PopLog) GD.Print($"[KNOWS] {Name} {_goal} ended at {Population.RoomAt(P)?.Template.Name ?? "-"} (route empty)");
            // the trip to the controls came to nothing: back to the post for now, not straight at the checkpoint again
            if (_needControl != null) _escortRest = Engine.GetPhysicsFrames() + 70 * 120;
            _needControl = null; _fetch = null; SetGoal(Goal.Idle);
        }
        // in a group: a follower keeps its place; a leader with scientists in tow takes them to a gate
        DM(52); if (Group is { } grp)
        {
            if (grp.Leader != this) { if (_job is { Contain: true }) EndJob(false); if (_goal != Goal.Group) SetGoal(Goal.Group); return; }
            if (grp.HasScientists && !EscortResting && Population.GuideExit(this) is { } safe)
            {
                if (P.DistanceTo(safe) <= 3) SetGoal(Goal.Hold);   // there: hold the gate while they go through
                else if ((_goal != Goal.Escape || _route.Count == 0) && !LeadOut(safe)) goto post;
                return;
            }
        }

        post:
        // gear lying about or on a body (NpcHuman.Gear.cs), then SCP-914 / SCP-030 (NpcHuman.Stations.cs): user 2026-12-20
        DM(53); if (DecideContain()) return;
        if (_job == null && FollowLead()) return;
        if (_goal != Goal.Escape && GearUp()) return;   // a guard on post (Hold) steps away for it too
        DM(54); if (_goal != Goal.Escape && DecideStation()) return;

        // 2) help scientists escape: escort a scared/fleeing scientist out to the nearest gate; only if
        //    no other guard already has them (guards protect staff and the way out, design 2026-11-30)
        DM(55); if (Group == null && !EscortResting && Population.GuideExit(this) is { } exit)
        {
            // (one who already follows this guard too: they came over for protection, and the two just stood there)
            var sci = WardFollows ? _ward : All.Find(s => s.Seen == HumanRole.Scientist && !s.Down && s._leader == this && s._goal == Goal.Follow && P.DistanceTo(s.P) < 20)   // behind their back too
                ?? _seen.Find(s => s.Seen == HumanRole.Scientist && !s.Down
                && (s._leader == this && s._goal == Goal.Follow || s._leader == null && (s.Fear > 35 || s._goal == Goal.Flee || s._goal == Goal.Escape))
                && P.DistanceTo(s.P) < 20 && !All.Exists(g => g != this && g._targetNpc == s));
            if (sci != null)
            {
                _targetNpc = sci; _targetPlayer = false; _toExit = true; _escortWait = 0; sci.SetGoal(Goal.Follow); sci._leader = this; _ward = sci;
                // the way out cut by a lockdown or a door above their card: sort that first, the scientist in tow
                if (LeadOut(exit))
                {
                    if (_goal == Goal.Escape) { SetGoal(Goal.Escort); PlanTo(exit); }
                    return;
                }
                _targetNpc = null;   // no way for now: back to the post, the scientist with them
            }
        }

        // 3) capture a loose, clean Class-D: order them, then escort them back to their cells
        DM(56); if (_seesPlayer && !Truce && !PlayerPassesAsStaff && !PlayerDisguised && PlayerOrderedBy == null && PlayerDetainedTimer <= 0 && P.DistanceTo(PlayerPos) < 14)
        { _targetPlayer = true; _targetNpc = null; _toExit = false; PlayerOrderedBy = this; _orderTimer = 70 * 5; SetGoal(Goal.Order); Order(); return; }
        foreach (var h in _seen)
            if (h.Seen == HumanRole.ClassD && !h.Down && !h.Surrendered && !h.Detained && !LethalTo(h) && h._leader == null && (h.Group == null || NoGroups) && P.DistanceTo(h.P) < 12 && !All.Exists(g => g != this && g._targetNpc == h))
            { _targetNpc = h; _targetPlayer = false; _toExit = false; _orderTimer = 70 * 5; SetGoal(Goal.Order); Order(); return; }

        // 4) the round of their zone (NpcHuman.Guard.cs)
        DM(57); GuardRound();
    }

    static readonly bool NoPatrol = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nopatrol") >= 0;

    /// <summary>The --annex test wing played by hand: guards leave the player alone, whatever they do (user 2026-12-29: "disable targeting for guards in
    /// the scp annex"). --annex-guards puts them back; the automatic tests keep them, unless given --annex-truce. Never in a real game.</summary>
    public static readonly bool Truce = ScpcbD.Core.CmdArgs.All is var ar && (System.Array.IndexOf(ar, "--annex-truce") >= 0 || System.Array.Exists(ar, a => a == "--annex" || a.StartsWith("--annex="))
        && !System.Array.Exists(ar, a => a == "--annex-guards" || a.StartsWith("--annex-test") || a.StartsWith("--annex-shots") || a.StartsWith("--annex-photo")));
    bool TargetValid() => _targetPlayer ? Player.Huntable && !(Truce && Role == HumanRole.Guard && !Berserk) : _targetNpc != null && IsInstanceValid(_targetNpc) && !_targetNpc.Down;

    /// <summary>Guards shoot to kill on sight (user 2026-12-17: "change brain function for players making them shoot to
    /// kill on sight"): a guard who sees the player opens fire, no challenge, no orders, no escort back to the cells.
    /// Passing as staff (a guard's or scientist's clothes) or SCP-034's borrowed face still fools them, until the player
    /// attacks someone. --guardscapture brings back CB-style capture (stop, hands up, escorted back).</summary>
    public static bool KillOnSight = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--guardscapture") < 0;
    bool ShootsPlayerOnSight => KillOnSight && !Peaceful && !Truce && Role == HumanRole.Guard && !PlayerPassesAsStaff && !PlayerDisguised;

    bool PlayerIsHostile()
    {
        if (PlayerDisguised || Truce) return false;
        if (Chamber != null && Type == Kind.Clerk) return false;   // (posted staff aren't guards: they don't fight anybody)
        if (PlayerHostile > 0) return true;
        return false;
    }

    /// <summary>What a guard sees the player doing right now that makes them a target.</summary>
    bool PlayerMisbehaving()
    {
        if (PlayerPassesAsStaff) return Time.GetTicksMsec() - PlayerLastAttackMs < 3000;   // one of us: only an attack gives it away
        if (Player.CurrSpeed > 0.03f) return true;                                     // running
        if (Time.GetTicksMsec() - PlayerLastAttackMs < 3000) return true;              // just hit someone
        if (Inventory?.SelectedItem?.Data.TempName is { } t && (WeaponItems.Contains(t) || HighKey(t))) return true;
        return false;
    }

    /// <summary>The player's inventory (for what they're holding), set by the population.</summary>
    public static ScpcbD.Player.Inventory? Inventory { get => ScpcbD.Player.Players.Focus?.Inv ?? _inv; set => _inv = value; }
    static ScpcbD.Player.Inventory? _inv;

    /// <summary>Never starts a fight (SCP-056, user 2026-12-14: "should not attempt to harm any player or npc unless
    /// they attack first"): it only fights back at whoever hurt it, for half a minute after.</summary>
    public bool OnlyRetaliates;
    NpcHuman? _provoker;
    bool _provokedByPlayer;
    ulong _provokedUntil;

    bool MayAttack()
    {
        if (!OnlyRetaliates) return true;
        if (Time.GetTicksMsec() > _provokedUntil) return false;
        return _targetPlayer ? _provokedByPlayer : _targetNpc != null && _targetNpc == _provoker;
    }

    void SetGoal(Goal g, float timer = 0, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        if (StatsOn && g == Goal.Flee && _goal != Goal.Flee) StatFlee(line);
        if (g is Goal.Fight or Goal.Shoot && !MayAttack()) { g = Goal.Wander; _targetNpc = null; _targetPlayer = false; _groupFight = false; }
        if (g == Goal.Shoot && !HasGun) g = Goal.Fight;
        if (_goal != g) { _route.Clear(); _stuckTimer = 0; if (g == Goal.Hold) { _holdYaw = _yaw; Angle = _yaw; } if (g == Goal.Fetch) { _fetchSince = Engine.GetPhysicsFrames(); _fetchPlans = 0; } }
        if (g is not (Goal.Fight or Goal.Shoot)) _groupFight = false;
        _goal = g; _goalTimer = timer;
        if (g is not (Goal.Flee or Goal.Counter or Goal.Group)) { _tactic = Tactic.None; _panicked = false; }
        if (g != Goal.Flee) _splitBias = -1;
        if (g != Goal.Counter) { _moveYaw = null; _gawk = 0; }
        _running = g is Goal.Flee or Goal.Fight or Goal.Shoot && Stamina > 10;
        if (g == Goal.Shoot) _running = false;
    }

    void Bark(string? sfx)
    {
        if (_barkCd > 0) return;
        _barkCd = 70 * 4;
        if (sfx != null) Sfx.Play3D(this, sfx, 14, 0.9f);
    }

    void Order()
    {
        Bark("SFX\\Character\\MTF\\Stop" + (1 + System.Random.Shared.Next(6)) + ".ogg");
        if (_targetPlayer) Shout("Guard: \"Stop! Hands where I can see them!\"", 70 * 4);
    }

    // ---------------------------------------------------------------- acting

    static readonly bool NoLod = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nolod") >= 0;
    ulong _farTill; bool _veryFar;
    bool Coasting()
    {
        if (NoLod || CamSeen || ScpTag != "" || ScpcbD.Annex.AnnexOmega7.IsMember(this)) return false;
        if (_goal is Goal.Fight or Goal.Shoot or Goal.Counter || _tesla != null || _lunge > 0) return false;
        // (well past the line at the last look: the same for the next ten ticks, no one closes ten metres in that)
        if (ScpcbD.Core.Tick.Frame < _farTill) return (ScpcbD.Core.Tick.Frame + Iid) % (_veryFar ? 6ul : 3ul) != 0;
        // (co-op: from whichever player is nearest - the one it's about can be a far-off leader it follows)
        float d2 = ScpcbD.Player.Players.Multi ? ScpcbD.Player.Players.NearestDistance(GlobalPosition) is var nd ? nd * nd : 0 : P.DistanceSquaredTo(PlayerPos);
        if (d2 < NearPlayer * NearPlayer) return false;
        // very far from everyone (over 120 m: 4-player stress test, user 2026-12-21: four players spread out keep far more of
        // the population near someone): one tick in six thinks, the rest coast
        ulong k = ScpcbD.Core.Tick.Frame + Iid;
        _veryFar = d2 > VeryFar * VeryFar;
        if (d2 > (NearPlayer + 10) * (NearPlayer + 10)) _farTill = ScpcbD.Core.Tick.Frame + 10;
        return _veryFar ? k % 6 != 0 : k % 3 != 0;
    }
    void CoastTick(ref float move)
    {
        if (_thinkTimer > 1) _thinkTimer--;   // (a decision falling due waits for the next full tick)
        if (_heardT > 0) _heardT--;
        float mv = Mathf.Max(0, CurrSpeed);
        if (mv > 0 && _route.Count > 0) using (ScpcbD.Core.LoadProf.T("h.farmove")) FarMove(mv);
        move = 0;
    }

    void Act(ref float move)
    {
        long __c = ScpcbD.Core.Prof.Detail ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        CloseBehind();
        if (ScpcbD.Core.Prof.Detail) ScpcbD.Core.Prof.Add("(npc closebehind)", __c);
        if (TeslaSafety()) { move = 0; return; }
        if (TreatTick()) { CurrSpeed = 0; move = 0; return; }
        float want = 0;
        switch (_goal)
        {
            case Goal.Idle: case Goal.Hold: case Goal.Surrender:
                if (_goal == Goal.Hold) LookAround();
                if (_route.Count > 0) want = Walk();
                break;
            case Goal.Wander: case Goal.Escape: case Goal.Return:
                want = Walk();
                if (_route.Count == 0 && _goal == Goal.Escape && _cutDoor != null)
                {
                    // got as far as the door that cuts the way out: it's shut. Remember it and move on
                    _knownShut[_cutDoor.Data] = Time.GetTicksMsec();
                    if (_cutDoor.Locked && _needControl == null && _cutDoor.Data.Room is { } cpr2 && ScpcbD.Game.Events.EventSystem.ControlRoomFor(cpr2.Template.Name) is { } ctl2)
                    { _needControl = ctl2; if (PopLog) GD.Print($"[MONITOR] {Name} read the lockdown screen at {cpr2.Template.Name}: lifted from {ctl2}"); }
                    if (PopLog) GD.Print($"[SHUT] {Name} found door #{_cutDoor.Data.Index} in {_cutDoor.Data.Room?.Template.Name} shut");
                    SetGoal(Goal.Idle); _thinkTimer = 0; break;
                }
                if (_route.Count == 0 && _goal == Goal.Escape && Population.ExitFor(this) is { } gate && P.DistanceTo(gate) < 2.5f) { ReachedGate(); break; }
                if (_route.Count == 0) { if (PopLog && Role == HumanRole.ClassD) { float dExt2 = Population.ExitFor(this) is { } e ? P.DistanceTo(e) : -1; GD.Print($"[ROUTEDONE] {Name} dGoal={P.DistanceTo(_routeGoal):0.0} dExt={dExt2:0.0}"); } SetGoal(_goal == Goal.Return ? Goal.Hold : Goal.Idle, 70 * (2 + System.Random.Shared.Next(6))); }
                break;
            case Goal.Flee:
                if (FleeDue(140))
                {
                    if (FleeTarget() is { } ft) { _route.Clear(); _route.AddRange(ft); _routeGoal = ft[^1]; }
                    else
                    {
                        var away = (P - _threat); away.Y = 0;
                        var to = P + (away.LengthSquared() > 0.01f ? away.Normalized() : -Forward()) * 14;
                        PlanTo(Population.NearestNav(to) ?? to);
                    }
                }
                want = Walk();
                break;
            case Goal.Fight:
                if (_targetNpc != null && IsInstanceValid(_targetNpc)) want = Brawl(_targetNpc.P, _targetNpc, false);
                else if (_targetPlayer) want = Brawl(PlayerPos, null, true);
                break;
            case Goal.Comply:
                TurnTo(_leader?.P ?? P);
                break;
            case Goal.Follow:
                if (_leader != null && IsInstanceValid(_leader))
                {
                    float d = P.DistanceTo(_leader.P);
                    if (d > 2.4f) { if (_route.Count == 0 || _routeGoal.DistanceTo(_leader.P) > 3) PlanTo(_leader.P); want = Walk(); }
                    else TurnTo(_leader.P);
                }
                break;
            case Goal.Explore:
                want = Walk();
                // (there already, without having gone anywhere: shut in. A moment before it all gets worked out again - a 6 ms search for the
                // way out ten times a second from one person behind a locked door; 2027-01-01)
                if (_route.Count == 0 && _thinkTimer > 2 && P.DistanceTo(_exploreFrom) > 1) _thinkTimer = 2;
                break;
            case Goal.Fetch:
                want = Walk();
                if (_fetch == null || !IsInstanceValid(_fetch) || !Facility.Items.Contains(_fetch) || _fetch.Data.Picked) { _fetch = null; SetGoal(Goal.Idle); break; }
                if (new Vector2(_fetch.GlobalPosition.X - P.X, _fetch.GlobalPosition.Z - P.Z).Length() < 1.3f) PickUpCard(_fetch);
                // the route ran out short of it, or it's taking too long / too many re-plans: not reachable from here
                else if (_route.Count == 0 || _fetchPlans > 6 || Engine.GetPhysicsFrames() - _fetchSince > 70 * 25) { GiveUpFetch(); SetGoal(Goal.Idle, 70); }
                break;
            case Goal.Recall: want = ActRecall(); break;
            case Goal.Loot: want = ActLoot(); break;
            case Goal.Counter: want = ActCounter(); break;
            case Goal.Group: { long __a = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0; want = ActGroup(); if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("(group follow)", __a); break; }
            case Goal.Party: want = ActParty(); break;
            case Goal.Station: want = ActStation(); break;   // a machine job (NpcHuman.Stations.cs)
            case Goal.Order: want = ActOrder(); break;
            case Goal.Escort: want = ActEscort(); if (_toExit) want = LeaderPace(want); break;
            case Goal.Shoot: want = ActShoot(); break;
        }
        if (_goal is Goal.Escape or Goal.Wander or Goal.Explore or Goal.Return or Goal.Recall || OnContain) want = LeaderPace(want);
        want = Leash(want); if (want <= 0 && Chamber != null && _route.Count > 0 && Leash(1) <= 0) _route.Clear();   // (its room ends here)
        if (Health < 50) want *= 0.75f;
        if (Crouching && CopyOfPlayer) want = Mathf.Min(want, 0.012f);
        CurrSpeed = Units.CurveValue(want, CurrSpeed, 8);
        move = Mathf.Max(0, CurrSpeed);
        if (_lunge > 0) move += 0.012f;
        if (P.DistanceTo(PlayerPos) > NearPlayer && move > 0) { long __f = ScpcbD.Core.Prof.Detail ? System.Diagnostics.Stopwatch.GetTimestamp() : 0; FarMove(move); move = 0; if (ScpcbD.Core.Prof.Detail) ScpcbD.Core.Prof.Add("(npc farmove)", __f); }
    }

    Vector3 Forward() { float y = Mathf.DegToRad(_yaw); return new Vector3(-Mathf.Sin(y), 0, -Mathf.Cos(y)); }
    void TurnTo(Vector3 at, float smooth = 8) { var d = at - P; if (d.X * d.X + d.Z * d.Z < 0.0004f) return; _yaw = CurveAngle(Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)), _yaw, smooth); }
    /// <summary>A guard at their post glances about: within 75 degrees either side of the way the post faces, now and
    /// then (it turned to any direction every four seconds or so: nobody could ever get behind one; user 2026-12-17).</summary>
    void LookAround() { if (System.Random.Shared.Next(_lead != null ? 60 : Role == HumanRole.Guard && Chamber == null ? 150 : 420) == 0) Angle = _holdYaw + ((float)System.Random.Shared.NextDouble() * 2 - 1) * 75; _yaw = CurveAngle(Angle, _yaw, 60); }
    float _holdYaw;
    float WalkSpeed => (_running && SpeedScale >= 1 ? 0.03f : 0.015f) * SpeedScale;

    /// <summary>Follows the route (Godot points); returns the speed wanted. Opens doors on the way.</summary>
    float Walk()
    {
        if (_route.Count == 0 || Shafts.IsHeld(this)) return 0;
        SlimIn(WaypointGraph.Tight(P));
        var next = _route[0];
        var flat = new Vector3(next.X - P.X, 0, next.Z - P.Z);
        if (flat.Length() < (_route.Count == 1 ? 0.6f : 0.5f)) { _route.RemoveAt(0); return WalkSpeed; }
        long __w = ScpcbD.Core.Prof.Detail ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        if (!TeslaClear()) return 0;
        if (ScpcbD.Core.Prof.Detail) { ScpcbD.Core.Prof.Add("(walk tesla)", __w); __w = System.Diagnostics.Stopwatch.GetTimestamp(); }
        if (!OpenDoorsAhead()) { if (ScpcbD.Core.Prof.Detail) ScpcbD.Core.Prof.Add("(walk doors)", __w); return 0; }
        if (ScpcbD.Core.Prof.Detail) { ScpcbD.Core.Prof.Add("(walk doors)", __w); __w = System.Diagnostics.Stopwatch.GetTimestamp(); }
        if (AvoidHoles()) next = _route[0];
        if (ScpcbD.Core.Prof.Detail) ScpcbD.Core.Prof.Add("(walk holes)", __w);
        TurnTo(next, 5);
        // stuck (blocked by a body or a wall corner): re-plan after a while
        // judged by progress toward the next point, not by standing still: sliding along a wall it never stood still,
        // so a leader snagged on room2gw_b's chamber corner walked in place for minutes with its group behind it
        // (user 2026-12-12). No nearer by 0.3 m in 3 s: re-plan from here without that point
        if (_route.Count > 0)
        {
            float dn = new Vector2(_route[0].X - P.X, _route[0].Z - P.Z).Length();
            if (dn < _progBest - 0.3f || _route[0] != _progPoint) { _progBest = dn; _progPoint = _route[0]; _stuckTimer = 0; }
            else if (CurrSpeed > 0.003f && ++_stuckTimer > 210)
            {
                _stuckTimer = 0; _progBest = float.MaxValue;
                var bad = _route[0]; var g = _routeGoal;
                if (PopLog) GD.Print($"[UNSTICK] {Name} no nearer {bad.ToString("0.0")} in 3 s: re-planning");
                PlanTo(g);
                if (_route.Count > 0 && _route[0].DistanceTo(bad) < 0.5f) _route.RemoveAt(0);
                else if (_route.Count > 1 && _route[1].DistanceTo(bad) < 0.5f) _route.RemoveRange(0, 2);
                ThroughDoorway(bad);
                // pressed into a corner (room3pit: the railing and the door frame beside it): a step back off it first, or the same line leads into it again
                var off = Vector3.Zero; for (int i = 0; i < GetSlideCollisionCount(); i++) { var cn = GetSlideCollision(i).GetNormal(); if (Mathf.Abs(cn.Y) < 0.5f) off += cn; } off.Y = 0;
                if (off.Length() > 0.3f && _route.Count > 0) _route.Insert(0, P + off.Normalized() * 0.95f);
            }
        }
        _lastPos = P;
        return WalkSpeed;
    }

    /// <summary>Stuck beside a doorway the way leads through (pressed against its frame: a point well to the side beyond it,
    /// as at the entrance checkpoint's far end): line up with the middle of the doorway, then through it.</summary>
    void ThroughDoorway(Vector3 toward)
    {
        if (_route.Count > 0) toward = _route[0];
        foreach (var d in Facility.Doors)
        {
            if (!IsInstanceValid(d) || d.Data.Kind == 3) continue;
            var dp = d.GlobalPosition; var me = P;
            if (Mathf.Abs(dp.Y - me.Y) > 2 || new Vector2(dp.X - me.X, dp.Z - me.Z).Length() > 1.8f) continue;
            var nz = d.GlobalBasis.Z; nz.Y = 0; nz = nz.Normalized();
            float s0 = (me - dp).Dot(nz), s1 = (toward - dp).Dot(nz);
            if (Mathf.Abs(s1) < 0.8f || s0 * s1 > 0 && Mathf.Abs(s0) > 0.6f) continue;   // not through this one, or past it already
            var mid = new Vector3(dp.X, me.Y, dp.Z); float far = Mathf.Sign(s1);
            _route.Insert(0, mid + nz * far * 1.0f);
            _route.Insert(0, mid - nz * far * 0.8f);
            if (PopLog) GD.Print($"[UNSTICK] {Name} lines up with door #{d.Data.Index}");
            return;
        }
    }

    /// <summary>
    /// Scientists and guards know what SCP-106's corrosion is and keep clear of it (user design
    /// 2026-12-09); Class-D don't. A leg of the route that passes too close to a hole gets a point
    /// beside the hole, on the side the way is open.
    /// </summary>
    bool AvoidHoles()
    {
        if (Role is not (HumanRole.Scientist or HumanRole.Guard) || _route.Count == 0) return false;
        var holes = ScpcbD.Game.Events.EventSystem.Sinkholes;
        if (holes.Count == 0) return false;
        // route points in a hole (a junction's middle waypoint) are skipped; a goal in one stops at its edge
        foreach (var h in holes)
            while (_route.Count > 0 && Mathf.Abs(h.Y - _route[0].Y) < 2.5f && new Vector2(_route[0].X - h.X, _route[0].Z - h.Z).Length() < 0.95f * K)
            {
                if (_route.Count > 1) { _route.RemoveAt(0); continue; }
                var away = new Vector2(P.X - h.X, P.Z - h.Z); if (away.LengthSquared() < 1e-4f) away = Vector2.Right;
                away = away.Normalized() * (1.05f * K);
                _route[0] = new Vector3(h.X + away.X, _route[0].Y, h.Z + away.Y);
                break;
            }
        if (_route.Count == 0) return false;
        var a = P; var b = _route[0];
        foreach (var h in holes)
        {
            if (Mathf.Abs(h.Y - a.Y) > 2.5f) continue;
            var ab = new Vector2(b.X - a.X, b.Z - a.Z); var ah = new Vector2(h.X - a.X, h.Z - a.Z);
            float len2 = ab.LengthSquared(); if (len2 < 1e-4f) continue;
            float t = Mathf.Clamp(ah.Dot(ab) / len2, 0, 1);
            var closest = new Vector2(a.X, a.Z) + ab * t;
            float clearM = 0.95f * K;
            if (closest.DistanceTo(new Vector2(h.X, h.Z)) >= clearM - 0.05f) continue;
            // a point beside the hole, perpendicular to the way, on whichever side isn't wall
            var perp = new Vector2(-ab.Y, ab.X).Normalized();
            Vector3? pick = null;
            foreach (float side in new[] { Mathf.Sign(perp.Dot(closest - new Vector2(h.X, h.Z))) is var sg && sg != 0 ? sg : 1f, 0f })
            {
                float sd = side == 0 ? -Mathf.Sign(perp.Dot(closest - new Vector2(h.X, h.Z)) + 1e-3f) : side;
                var p2 = new Vector3(h.X + perp.X * sd * (clearM + 0.15f), P.Y, h.Z + perp.Y * sd * (clearM + 0.15f));
                if (LineOfSight(P + Vector3.Up * 0.3f, p2 + Vector3.Up * 0.3f)) { pick = p2; break; }
            }
            if (pick is not { } pp || pp.DistanceTo(b) < 0.3f) return false;
            if (new Vector2(pp.X - P.X, pp.Z - P.Z).Length() < 0.4f) return false;
            _route.Insert(0, pp);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Somewhere to run to: a waypoint 8-30 m off that is further from the threat, whose route never
    /// passes closer to it than they already are (a point straight away from it was often behind a
    /// wall, and the way round led past the SCP). Null when nothing qualifies.
    /// </summary>
    /// <param name="pass">how close a route may pass the threat (null: its distance now, up to 4 m, less half a metre)</param>
    /// <summary>Time for a fleeing NPC to look for a new way: its route ran out, or <paramref name="period"/> ticks since
    /// the last look - never twice within half a second. The old tests (route empty, or "_goalTimer % 140 &lt; 10")
    /// searched on 10 ticks in a row every 2 s, and every tick while no way was found, up to 6 route searches each:
    /// the late-game route load of the 2026-12-16 playtest (~180k search steps/s).</summary>
    bool FleeDue(int period)
    {
        ulong now = Engine.GetPhysicsFrames();
        if (now < _fleeNext) return false;
        if (_route.Count > 0 && now - _fleeLast < (ulong)period) return false;
        _fleeLast = now; _fleeNext = now + 35;
        return true;
    }
    ulong _fleeLast, _fleeNext;

    List<Vector3>? FleeTarget(float? pass = null)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("d.FleeTarget");
        if (Chamber is { } room) return ChamberFlee(room);
        if (Population.GraphFor(this) is not { } g) return null;
        float here = new Vector2(P.X - _threat.X, P.Z - _threat.Z).Length();
        var cands = new List<(float score, Vector3 at)>();
        foreach (var w in Population.WaypointsNear(this, P, 30))
        {
            var at = w.G3;
            if (Mathf.Abs(at.Y - P.Y) > 2.5f) continue;
            float dn = P.DistanceTo(at); if (dn < 8 || dn > 30) continue;
            float dt = new Vector2(at.X - _threat.X, at.Z - _threat.Z).Length();
            if (dt < here + 4) continue;
            float bias = 0;
            // a group that split up in panic: each runs its own way
            if (_splitBias >= 0) { var dir = new Vector2(at.X - P.X, at.Z - P.Z).Normalized(); var want = Vector2.FromAngle(Mathf.DegToRad(_splitBias)); bias = dir.Dot(want) * 8; }
            cands.Add((dt - dn * 0.4f + bias + (float)System.Random.Shared.NextDouble() * 3, at));
        }
        cands.Sort((x, y) => y.score.CompareTo(x.score));
        int tries = 0;
        foreach (var (_, at) in cands)
        {
            if (++tries > 6) break;
            int denied = Population.BudgetDenied;
            var r = Population.Route(this, P, at);
            if (Population.BudgetDenied != denied) return null;   // out of this frame's search budget: try again later
            if (r == null || r.Count == 0) continue;
            float keep = pass ?? Mathf.Min(here, 4f) - 0.5f;
            bool ok = true;
            var prev = P;
            foreach (var pt in r)
            {
                // closest approach of each leg to the threat
                var ab = new Vector2(pt.X - prev.X, pt.Z - prev.Z); var ah = new Vector2(_threat.X - prev.X, _threat.Z - prev.Z);
                float t = ab.LengthSquared() > 1e-4f ? Mathf.Clamp(ah.Dot(ab) / ab.LengthSquared(), 0, 1) : 0;
                if ((new Vector2(prev.X, prev.Z) + ab * t).DistanceTo(new Vector2(_threat.X, _threat.Z)) < keep) { ok = false; break; }
                prev = pt;
            }
            if (ok) return r;
        }
        return null;
    }

    /// <summary>Far from the player: glide along the route without physics.</summary>
    void FarMove(float move)
    {
        if (_route.Count == 0 || Shafts.IsHeld(this)) return;
        AvoidHoles();
        var next = _route[0];
        var d = next - P; d.Y = 0;
        float step = move * K;
        // up or down stairs to another level (room2sl's monitoring room): climb with the route instead of sliding along
        // underneath it at the old height (user 2026-12-14). Waypoints sit ~0.3 m under a standing body's origin.
        float wantY = next.Y + 0.3f, dy = wantY - GlobalPosition.Y;
        float climb = Mathf.Abs(dy) > 0.45f ? dy * Mathf.Min(1f, step / Mathf.Max(d.Length(), 0.01f)) : 0f;
        _pKept = false;   // walked on: whatever asks after this reads it live
        if (d.Length() <= step) { GlobalPosition = new Vector3(next.X, GlobalPosition.Y + (Mathf.Abs(dy) > 0.45f ? dy : 0), next.Z); _route.RemoveAt(0); }
        else GlobalPosition += d.Normalized() * step + Vector3.Up * climb;
    }

    // ---------------------------------------------------------------- tesla gates
    // (user design 2026-12-09) Walking up to a gate sets it off; a sensible person waits just outside
    // the arc for the discharge and runs through while it recharges. Some misjudge it and go while it
    // is still winding up, panicking people far more often, and the arc kills them.

    ScpcbD.Game.Events.EventSystem.TeslaGate? _tesla;
    float _teslaSide, _teslaWait;
    bool _teslaGo, _teslaRash;
    static readonly bool TeslaAllRash = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--teslarash") >= 0;
    static readonly bool TeslaNpcLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--teslanpc") >= 0;

    /// <summary>Anyone at a gate that's winding up or firing who isn't already running it gets out of
    /// reach by the nearer side (followers drifted into the arc beside a waiting leader, 2026-12-10).
    /// True while doing so.</summary>
    bool TeslaSafety()
    {
        foreach (var g in ScpcbD.Game.Events.EventSystem.TeslaGates)
        {
            int st = g.State;
            if (st < 1 || st >= 70) continue;
            var rel = P - g.Centre;
            if (Mathf.Abs(rel.Y) > 2.5f || Mathf.Abs(rel.Dot(g.Along.Cross(Vector3.Up))) > 3.2f) continue;
            float sN = rel.Dot(g.Along);
            if (Mathf.Abs(sN) >= g.HalfArc + 0.5f) continue;
            if (_tesla == g && _teslaGo) return false;
            float side = _tesla == g ? _teslaSide : (sN >= 0 ? 1 : -1);
            if (Mathf.Abs(sN) < g.HalfArc) side = sN >= 0 ? 1 : -1; // inside: whichever way is shorter
            GlobalPosition += g.Along * side * (Mathf.Abs(sN) < g.HalfArc ? 0.05f : 0.025f);
            _yaw = CurveAngle(Mathf.RadToDeg(Mathf.Atan2(-g.Along.X * side, -g.Along.Z * side)), _yaw, 4);
            _running = Mathf.Abs(sN) < g.HalfArc;
            return true;
        }
        return false;
    }

    /// <summary>False while waiting for a tesla gate ahead on the route.</summary>
    bool TeslaClear()
    {
        if (_tesla == null)
        {
            if (_route.Count == 0) return true;
            var me = P;   // (P reads the engine's transform: once, not once per gate)
            foreach (var g in ScpcbD.Game.Events.EventSystem.TeslaGates)
            {
                var rel = me - g.Centre;
                if (Mathf.Abs(rel.Y) > 2.5f || rel.X * rel.X + rel.Z * rel.Z > 25f) continue;
                float sNear = rel.Dot(g.Along);
                float side = Mathf.Abs(rel.Dot(g.Along.Cross(Vector3.Up)));
                if (Mathf.Abs(sNear) > 2.8f || side > 3.2f) continue;
                float s0 = (_route[0] - g.Centre).Dot(g.Along);
                // the way goes through the arc: the next point is across it, or in it
                bool through = Mathf.Sign(s0) != Mathf.Sign(sNear) || Mathf.Abs(s0) < g.HalfArc + 0.2f;
                if (!through) continue;
                _tesla = g; _teslaSide = Mathf.Sign(sNear); _teslaGo = false; _teslaWait = 0;
                // (user 2026-12-14: "a lot of runs of just droves of d-class running into the tesla gate": scared, fleeing
                // Class-D gambled two times in three; now about one in five at worst)
                float rash = 0.04f + (Fear > 60 ? 0.06f : 0) + (_goal == Goal.Flee ? 0.08f : 0) + (_goal is Goal.Fight or Goal.Shoot ? 0.05f : 0);
                _teslaRash = TeslaAllRash || System.Random.Shared.NextDouble() < rash;
                // leading SCP-106 through on purpose (or following someone who is): timed, not rushed
                if (_tactic == Tactic.Lure && !TeslaAllRash) _teslaRash = false;
                if (TeslaNpcLog) GD.Print($"[TESLA] {Name} approaching gate {g.E.Room.Template.Name} ({(_teslaRash ? "rash" : "careful")})");
                break;
            }
            if (_tesla == null) return true;
        }
        var gate = _tesla;
        float sNow = (P - gate.Centre).Dot(gate.Along);
        // through (past the arc on the far side), or wandered off
        if ((Mathf.Sign(sNow) != _teslaSide && Mathf.Abs(sNow) > gate.HalfArc + 0.3f) || Mathf.Abs(sNow) > 3.6f || IsDead)
        {
            if (TeslaNpcLog && !IsDead && Mathf.Abs(sNow) <= 3.6f) GD.Print($"[TESLA] {Name} made it through");
            _tesla = null; return true;
        }
        if (_teslaGo)
        {
            _running = true;
            // committed: across, whatever a re-plan says (fleers turned back in the arc, 2026-12-10)
            if (_route.Count == 0 || (_route[0] - gate.Centre).Dot(gate.Along) * _teslaSide > 0 && Mathf.Abs((_route[0] - gate.Centre).Dot(gate.Along)) > Mathf.Abs(sNow))
                _route.Insert(0, new Vector3(gate.Centre.X, P.Y, gate.Centre.Z) - gate.Along * _teslaSide * (gate.HalfArc + 1.0f) + (P - gate.Centre - gate.Along * sNow) with { Y = 0 });
            return true;
        }
        int st = gate.State;
        // it just fired: through while it recharges, if early enough to be across before the next shot
        // (setting off at 113 of 125 got a whole group behind a guard killed, 2026-12-10)
        bool go = st >= 70 && st < 90;
        // thinks it can beat the wind-up - only tried right as it starts (from tick 30 of 40 it was certain death; past
        // ~10 nobody can be across in time): later in the wind-up even the rash wait
        if (_teslaRash && st >= 1 && st < 10) go = true;
        if (Mathf.Abs(sNow) < gate.HalfArc && st >= 1 && st < 70) go = true; // caught in it: run
        // at the edge as it winds up or fires: a step back out of reach (running in from the edge killed
        // the followers of a 106 lure, 2026-12-10)

        if (st == 0 && (_teslaWait += 1) > 70 * 3) go = true;             // it isn't going off: walk on
        if (go)
        {
            _teslaGo = true; _running = true;
            if (TeslaNpcLog) GD.Print($"[TESLA] {Name} goes for it at gate state {st} (s {sNow:0.00}, arc {gate.HalfArc:0.00}, goal {_goal})");
            return true;
        }
        // keep walking up to the edge of the arc (that sets it off), then wait there
        if (Mathf.Abs(sNow) > gate.HalfArc + 0.5f && st == 0) return true;
        TurnTo(gate.Centre, 6);
        return false;
    }

    DoorNode? _passDoor;
    Vector3 _passFrom;
    float _passTimer;

    /// <summary>Remembers the door being walked through, and which side it was approached from.</summary>
    void NotePass(DoorNode door)
    {
        if (_passDoor == door) return;
        _passDoor = door; _passTimer = 70 * 15;
        _passFrom = P - door.GlobalPosition; _passFrom.Y = 0;
    }

    /// <summary>
    /// Shuts the door behind once through it (user design 2026-12-09: NPCs always close doors behind
    /// them). Only a door it could open itself (so a lift, a gate or a locked door stays as it is), and
    /// not in someone's face: nobody else (nor the player) near the doorway.
    /// </summary>
    void CloseBehind()
    {
        if (_passDoor == null) return;
        var door = _passDoor;
        if (!IsInstanceValid(door) || (_passTimer -= 1) <= 0) { _passDoor = null; return; }
        var rel = P - door.GlobalPosition; rel.Y = 0;
        if (rel.Dot(_passFrom) >= 0 || rel.Length() < 1.6f) return; // not through yet
        _passDoor = null;
        if (!door.Open || door.OpenState < 170 || !CanOpen(door) || door.IsElevatorDoor > 0 || door.Timer > 0 || door.Data.Kind != 0 && door.Data.Kind != 2) return;
        var dp = door.GlobalPosition;
        if (PlayerPos.DistanceTo(dp) < 2.6f) return;
        foreach (var h in All)
            if (h != this && !h.Down && h.P.DistanceTo(dp) < 2.6f) return;
        if (GroupMateBehind(dp, _passFrom)) return; // the rest of the group still to come through
        if (_counterScp is Npc173 s173 && IsInstanceValid(s173) && s173.GlobalPosition.DistanceTo(dp) < 1.3f) return;   // it's in the doorway
        door.Open = false;
        if (PopLog) GD.Print($"[CLOSE] {Name} closed door #{door.Data.Index} behind them");
    }

    /// <summary>Opens a closed door just ahead if this one may; false while waiting for it.</summary>
    // Door positions, cached: doors never move, and asking the engine for each one's GlobalPosition,
    // for every door, for every walking NPC, every tick cost ~10 ms a frame once the annex's doors were
    // in the list (spikes to 9 fps on seed 60rs9zc). Rebuilt when the list changes.
    static List<DoorNode>? _doorList;
    static int _doorCount = -1;
    static Vector3[] _doorPos = System.Array.Empty<Vector3>();
    static Vector3[] DoorPositions(List<DoorNode> doors)
    {
        if (!ReferenceEquals(doors, _doorList) || doors.Count != _doorCount)
        {
            _doorList = doors; _doorCount = doors.Count;
            _doorPos = new Vector3[doors.Count];
            for (int i = 0; i < doors.Count; i++) _doorPos[i] = doors[i].GlobalPosition;
        }
        return _doorPos;
    }

    bool OpenDoorsAhead()
    {
        var doors = Facility.Doors;
        var pos = DoorPositions(doors);
        var me = P;
        for (int di = 0; di < pos.Length; di++)
        {
            var dp = pos[di];
            float dx = dp.X - me.X, dz = dp.Z - me.Z;
            if (dx * dx + dz * dz > 2.2f * 2.2f) continue;
            var door = doors[di];
            float d = new Vector2(dx, dz).Length();
            var fwd = Forward();
            if (new Vector2(dp.X - P.X, dp.Z - P.Z).Normalized().Dot(new Vector2(fwd.X, fwd.Z)) < 0.3f) continue;
            // only a door the path actually goes through (its doorway lies on the line to the next
            // point), not one beside the corridor: a side door used to stop escapees dead
            if (_route.Count > 0 && Mathf.Abs(dp.Y - P.Y) < 2.5f)
            {
                var a = new Vector2(P.X, P.Z); var ab = new Vector2(_route[0].X, _route[0].Z) - a;
                var rel = new Vector2(dp.X, dp.Z) - a;
                float t = ab.LengthSquared() > 0.01f ? Mathf.Clamp(rel.Dot(ab) / ab.LengthSquared(), 0, 1.5f) : 0;
                if ((rel - ab * t).Length() > 0.8f) continue;
            }
            // an elevator beside the way (SCP-049's corridor): nobody rides them, so only one the next point lies behind stops them
            if (door.Data.Kind == 3 && _route.Count > 0)
            {
                var nz = door.GlobalBasis.Z;
                float s0 = (me - dp).Dot(nz), s1 = (_route[0] - dp).Dot(nz);
                if (s0 * s1 > 0) continue;
                var cross = me.Lerp(_route[0], Mathf.Abs(s0 - s1) < 0.001f ? 0 : s0 / (s0 - s1)) - dp; cross.Y = 0;
                if (cross.Length() > 1.0f) continue;   // past the doorway, not through it (a corner beyond the elevator)
            }
            long __n = ScpcbD.Core.Prof.Detail ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            NotePass(door);
            if (ScpcbD.Core.Prof.Detail) { ScpcbD.Core.Prof.Add("(door notepass)", __n); __n = System.Diagnostics.Stopwatch.GetTimestamp(); }
            if (door.Open) return door.OpenState > 150 || d > 1.4f;
            bool __can = CanOpen(door);
            if (ScpcbD.Core.Prof.Detail) { ScpcbD.Core.Prof.Add("(door canopen)", __n); __n = System.Diagnostics.Stopwatch.GetTimestamp(); }
            // waiting at a door it can't open: being stood right in front of it is the point
            if (!__can && door.Locked && _needControl == null && door.Data.Room is { } cpr
                && ScpcbD.Game.Events.EventSystem.ControlRoomFor(cpr.Template.Name) is { } ctl)
            {
                _needControl = ctl;
                if (PopLog) GD.Print($"[MONITOR] {Name} read the lockdown screen at {cpr.Template.Name}: lifted from {ctl}");
                if (P.DistanceTo(PlayerPos) < 6) Messages.Show($"{DisplayName}: \"It's in lockdown. Screen says it's controlled from {(ctl == "008" ? "the SCP-008 containment" : "the surveillance room")}.\"", 70 * 4);
            }
            if (!__can) { if (PopLog && _lastLogDoor != door) { _lastLogDoor = door; GD.Print($"[BLOCK] {Name} goal={_goal} blocked by door #{door.Data.Index} in {door.Data.Room?.Template.Name} wpdisabled={door.Data.DisableWaypoint} key={door.Data.KeyCard} lock={door.Locked} kind={door.Data.Kind} code={door.Data.Code} (myKey={KeyLevel})"); } _route.Clear(); return false; }
            // pressing the button properly: on a linked pair (checkpoint, lockroom) this shuts the other side
            if (door.NpcMustWait) return false; // someone's coming through the other side: wait for them
            door.NpcOpen();
            if (ScpcbD.Core.Prof.Detail) ScpcbD.Core.Prof.Add("(door npcopen)", __n);
            if (PopLog) GD.Print($"[DOOR] {Name} goal={_goal} opening door{(door.LinkedDoor != null ? " (interlocked)" : "")}");
            return false;
        }
        return true;
    }

    /// <summary>
    /// Exploring the mental map (user design 2026-12-08): on arriving in a room, search it for a
    /// better keycard; go back to the way out the moment the door that cut it opens or a card
    /// opens it. True when it acted.
    /// </summary>
    bool DecideExplore()
    {
        using var __lq = ScpcbD.Core.LoadProf.T("d.DecideExplore");
        if (_goal != Goal.Explore) return false;
        if (_cutDoor != null && IsInstanceValid(_cutDoor) && ((_cutDoor.Open && _cutDoor.OpenState > 90) || CanOpen(_cutDoor)))
        {
            if (PopLog) GD.Print($"[OPENED] {Name} heard door #{_cutDoor.Data.Index} is open, heading out");
            _knownShut.Remove(_cutDoor.Data); _exploreRoom = null; SetGoal(Goal.Idle);
            return false;
        }
        if (_route.Count > 0) return true;
        if (TryLiftLockdown()) return false;
        if (_exploreRoom != null) { _searched.Add(_exploreRoom); if (PopLog) GD.Print($"[SEARCHED] {Name} searched {_exploreRoom.Template.Name}"); }
        _exploreRoom = null;
        if (FindCard(KeyLevel + 1, 14) is { } card)
        {
            if (PopLog) GD.Print($"[FETCH] {Name} found {card.Data.TempName}");
            SetGoal(Goal.Fetch); _fetch = card; _routeGoal = card.GlobalPosition;
            if (!PlanTo(card.GlobalPosition)) { _route.Clear(); _route.Add(card.GlobalPosition); }
            return true;
        }
        SetGoal(Goal.Idle);
        return false; // falls through to the way out: still cut, it picks the next room
    }

    /// <summary>Stood in the room whose controls lift the lockdown it read about: works them, forgets
    /// the shut checkpoint and goes back for the way out.</summary>
    bool TryLiftLockdown()
    {
        using var __lq = ScpcbD.Core.LoadProf.T("d.TryLiftLockdown");
        if (_needControl == null || Population.RoomNamedAt(_needControl, P) is not { } here) return false;
        // in the room: the controls themselves (room2sl's lever is up in the monitoring room) - walk to them
        // (user 2026-12-14: "npcs cannot path to the lever to shutdown the checkpoint lockdown")
        if (ScpcbD.Game.Events.EventSystem.ControlPoint(here) is { } cp && (new Vector2(cp.X - P.X, cp.Z - P.Z).Length() > 1.8f || Mathf.Abs(cp.Y - P.Y) > 2.6f))
        {
            if (_goal == Goal.Explore && _exploreRoom == here && _route.Count > 0 && _routeGoal.DistanceTo(cp) < 0.5f) return false;   // on the way
            SetGoal(Goal.Explore); _exploreRoom = here;
            if (PlanTo(cp) && Population.LastBlock == null && _route.Count > 0)
            {
                if (PopLog) GD.Print($"[CONTROL] {Name} in {here.Template.Name}, walking to the controls ({P.DistanceTo(cp):0.0} m) from {P} via {_route.Count} pts: {string.Join(" ", _route.Select(r => r.ToString("0.0")))}");
                return true;
            }
            var blk = Population.LastBlock is { } bi ? Facility.DoorFor(bi) : null;
            if (_plansThisTick > 12) return true;   // no plan this tick: try again next
            if (PopLog) GD.Print($"[CONTROL] {Name} can't get to the controls in {here.Template.Name}{(blk != null ? $": door #{blk.Data.Index} needs key {blk.Data.KeyCard} (has {KeyLevel})" : "")}");
            // a guard knows where a card for that door lies; anyone else gives this room up for now
            if (blk != null && Role == HumanRole.Guard) { _cutDoor = blk; if (GuardClearWay()) return true; }
            _needControl = null; _searched.Add(here); _route.Clear(); SetGoal(Goal.Idle);
            return true;
        }
        bool done = ScpcbD.Game.Events.EventSystem.Current?.NpcLiftLockdown(here) == true;
        if (PopLog) GD.Print($"[CONTROL] {Name} worked the controls in {here.Template.Name}: lockdown {(done ? "lifted" : "unchanged")}");
        _needControl = null; _knownShut.Clear(); _exploreRoom = null;
        _searched.Add(here);
        SetGoal(Goal.Idle);
        return true;
    }

    /// <summary>
    /// Guards know the facility (user 2026-12-14: "mtf guards should always know what is needed to unlock checkpoints
    /// as well as know the entire map"). A way out cut by a checkpoint in lockdown: they know which room's controls
    /// lift it without reading the screen there, and walk straight to it. Cut by a door above their card: they know
    /// where the nearest keycard that opens it lies, anywhere in reach, and fetch it. True when it set off.
    /// </summary>
    DoorNode? _noCardDoor; ulong _noCardUntil;
    bool GuardClearWay()
    {
        using var __lq = ScpcbD.Core.LoadProf.T("d.GuardClearWay");
        if (Role != HumanRole.Guard || _cutDoor is not { } d || !IsInstanceValid(d)) return false;
        if (d.Locked && d.Data.Room is { } cpr && ScpcbD.Game.Events.EventSystem.ControlRoomFor(cpr.Template.Name) is { } ctl)
        {
            if (_needControl != ctl)
            {
                _needControl = ctl;
                if (PopLog) GD.Print($"[KNOWS] {Name} knows {cpr.Template.Name} is lifted from {ctl}");
                if (P.DistanceTo(PlayerPos) < 10) Shout($"{DisplayName}: \"Checkpoint's in lockdown. We lift it from {(ctl == "008" ? "SCP-008's containment" : "the surveillance room")}, this way.\"", 70 * 4);
            }
            return GuardGoToControls();
        }
        if (!d.Locked && d.Data.Code == "" && d.Data.KeyCard > DoorLevel)
        {
            // no card it could reach for this door a moment ago: not again for a minute (up to six route searches a think,
            // every think: ~70 a second from guards waiting at card doors - 4-player stress test, user 2026-12-21)
            if (_noCardDoor == d && Engine.GetPhysicsFrames() < _noCardUntil) return false;
            // the nearest card that opens it which they can actually walk to (no other door in the way)
            var cards = Facility.Items.Where(it => IsInstanceValid(it) && !it.Data.Picked && CardLevel(it.Data.TempName) >= d.Data.KeyCard
                    && !All.Any(h => h != this && h._fetch == it) && !FetchGaveUp(it)).OrderBy(it => it.GlobalPosition.DistanceSquaredTo(P)).Take(6).ToList();
            SetGoal(Goal.Fetch);
            foreach (var card in cards)
            {
                if (!PlanTo(card.GlobalPosition) || Population.LastBlock != null || _route.Count == 0 || _route[^1].DistanceTo(card.GlobalPosition) > 2.5f) continue;
                _fetch = card;
                if (PopLog) GD.Print($"[KNOWS] {Name} knows a {card.Data.TempName} lies {P.DistanceTo(card.GlobalPosition):0} m off for door #{d.Data.Index}");
                return true;
            }
            if (PopLog) GD.Print($"[KNOWS] {Name} knows no card it can reach for door #{d.Data.Index} ({cards.Count} looked at)");
            _noCardDoor = d; _noCardUntil = Engine.GetPhysicsFrames() + 70 * 60;
            _route.Clear(); SetGoal(Goal.Idle);
        }
        return false;
    }

    /// <summary>A guard heads straight for the nearest room whose controls lift the lockdown (they know the map).</summary>
    bool GuardGoToControls()
    {
        if (_needControl == null) return false;
        Sim.Map.RoomInstance? best = null; Vector3 at = default; float bc = float.MaxValue;
        foreach (var (r, (wp, cost)) in Population.ReachableRooms(this))
            if (r.Template.Name == _needControl && cost < bc) { bc = cost; best = r; at = wp; }
        Sim.Map.DoorInstance? cut = null;
        if (best == null)   // further off than that search goes
            foreach (var r in Facility.Layout.Rooms)
                if (r.Template.Name == _needControl && Population.WayInto(this, r) is { } way) { if (way.reach) { best = r; at = way.at; bc = P.DistanceTo(at); break; } cut = way.block; }
        if (best == null) { if (PopLog) GD.Print($"[KNOWS] {Name} can't reach {_needControl}{(cut != null ? $": door #{cut.Index} in {cut.Room?.Template.Name} key {cut.KeyCard} locked {Facility.DoorFor(cut)?.Locked}" : "")}"); _needControl = null; return false; }
        SetGoal(Goal.Explore); _exploreRoom = best;
        if (!PlanTo(at)) { _exploreRoom = null; return false; }   // into the room; once there TryLiftLockdown walks to the controls
        if (PopLog) GD.Print($"[KNOWS] {Name} heading for the controls in {best.Template.Name} ({bc:0} m)");
        return true;
    }

    bool KnownShut(DoorNode d) => _knownShut.TryGetValue(d.Data, out var t) && Time.GetTicksMsec() - t < 90000;
    /// <summary>Someone's already stood stuck at it: plainly shut, no point joining them.</summary>
    bool Crowded(DoorNode d) => All.Any(h => h != this && h.Role != HumanRole.Guard && !h.Down && h.CurrSpeed < 0.004f && h.P.DistanceTo(d.GlobalPosition) < 4);

    /// <summary>
    /// Picks the next room of the mental map to search for a better keycard: reachable, not yet
    /// searched, not one somebody else is already searching. Class-D don't know what the SCPs do and
    /// go for the chambers first (that's where the good cards are); scientists never pick a Keter /
    /// dangerous-Euclid chamber and lean to the safe ones and offices.
    /// </summary>
    Vector3 _exploreFrom; DoorNode? _cutKept; ulong _cutUntil;
    bool StartExplore()
    {
        using var __lp = ScpcbD.Core.LoadProf.T("d.StartExplore");
        var map = Population.ReachableRooms(this);
        Sim.Map.RoomInstance? pick = null; Vector3 at = default; float bs = float.MaxValue;
        foreach (var (r, (wp, cost)) in map)
        {
            // the control room it has already been in (it knows it now) is worth a second visit
            if (_searched.Contains(r) && !(_needControl != null && r.Template.Name == _needControl)) continue;
            if (Role == HumanRole.Scientist && Population.IsDangerRoom(r)) continue;
            if (AvoidsChamber(r) && !(_needControl != null && r.Template.Name == _needControl)) continue;   // they know what's in there
            float sc = cost;
            if (RemembersDanger(r)) sc += 200;
            if (_needControl != null && r.Template.Name == _needControl) sc -= 100000; // been told where to go
            else if (Role == HumanRole.Scientist && r.Template.Name.Contains("office")) sc *= 0.7f;
            sc += 80 * All.Count(h => h != this && h._exploreRoom == r);
            sc += (float)System.Random.Shared.NextDouble() * 15;
            if (sc < bs) { bs = sc; pick = r; at = wp; }
        }
        if (pick == null)
        {
            // searched everywhere it can reach: memory fades, go round again (cards get dropped, doors open)
            if (PopLog) GD.Print($"[MAPDONE] {Name} searched all {_searched.Count} reachable rooms");
            _searched.Clear(); _knownShut.Clear(); _exploreTries.Clear();
            return false;
        }
        _exploreRoom = pick; _exploreFrom = P;
        // a search that keeps getting interrupted (fleeing, a guard's order) counts as done after 3 goes
        if ((_exploreTries[pick] = _exploreTries.GetValueOrDefault(pick) + 1) >= 3) { _searched.Add(pick); _exploreTries.Remove(pick); }
        SetGoal(Goal.Explore);
        if (!PlanTo(at)) { _exploreRoom = null; SetGoal(Goal.Idle, 35); return true; }
        if (PopLog) GD.Print($"[EXPLORE] {Name} ({Role}) -> {pick.Template.Name}{(Population.IsScpRoom(pick) ? " (SCP chamber)" : "")}, {map.Count} rooms known, {_searched.Count} searched");
        return true;
    }

    /// <summary>Made it to the gate: out of the facility. Leaves once the player isn't watching
    /// (a person popping out of existence in view reads as a bug); until then waits at the gate.</summary>
    void ReachedGate()
    {
        bool watched = !CarryingPlayer && P.DistanceTo(PlayerPos) < 30 && LineOfSight(Player.Camera.GlobalPosition, P + Vector3.Up * 1.2f);
        if (watched) { SetGoal(Goal.Idle, 70 * 2); return; }
        Escaped++;
        OnEscaped?.Invoke(this);
        GD.Print($"Population: {Name} ({Role}) escaped through the gate ({Escaped} so far)");
        if (PlayerOrderedBy == this) PlayerOrderedBy = null;
        QueueFree();
    }
    /// <summary>How many of the population got out this game.</summary>
    public static int Escaped;
    /// <summary>Someone got out through a gate (SCP-092's carried infant ending listens).</summary>
    public static System.Action<NpcHuman>? OnEscaped;
    /// <summary>Carrying the player (SCP-092's five-week-old): reaches the gate even in plain view, and heads out.</summary>
    public bool CarryingPlayer;
    /// <summary>Drop whatever it was doing and make for the way out.</summary>
    public void HeadOut() { _targetNpc = null; _targetPlayer = false; SetGoal(Goal.Escape); }

    /// <summary>The best keycard actually in a pack (0: none). The leader badge shows this, not the key level.</summary>
    public static int BestCard(IEnumerable<ItemNode> pack) { int b = 0; foreach (var i in pack) if (GodotObject.IsInstanceValid(i)) b = System.Math.Max(b, CardLevel(i.Data.TempName)); return b; }

    /// <summary>Its pockets were gone through (user 2026-12-11: "a stolen leaders keycard should disappear from his
    /// person once taken"): the badge shows what is left, and without the card it no longer opens those doors.</summary>
    public void PackChanged()
    {
        int best = BestCard(Pack);
        if (best < KeyLevel) KeyLevel = best;
        _marks?.SetCard(_marks.Visible ? best : 0);
    }

    static int CardLevel(string t) => t == "keyomni" ? 6 : t.Length == 4 && t.StartsWith("key") && char.IsDigit(t[3]) ? t[3] - '0' : 0;

    /// <summary>A keycard on the floor within reach that opens a door needing this level.</summary>
    ItemNode? FindCard(int need, float range = 22)
    {
        ItemNode? best = null; float bd = range;
        foreach (var it in Facility.Items)
        {
            if (!IsInstanceValid(it) || it.Data.Picked || CardLevel(it.Data.TempName) < System.Math.Max(need, 1)) continue;
            float d = it.GlobalPosition.DistanceTo(P);
            if (d < bd && Mathf.Abs(it.GlobalPosition.Y - P.Y) < 3 && !All.Any(h => h != this && h._fetch == it)) { bd = d; best = it; }
        }
        return best;
    }

    ILootable? _lootBody;

    /// <summary>What an NPC takes off a body: gear (one each: night vision, S-NAV, radio, battery, first aid kit:
    /// NpcHuman.Gear.cs); a Class-D also better keycards, guns, weapons.</summary>
    bool Wants(ItemNode it)
    {
        var t = it.Data.TempName;
        if (WantsKit(it)) return true;
        if (Role != HumanRole.ClassD) return false;
        if (CardLevel(t) > KeyLevel) return true;
        if (ScpcbD.World.Guns.IsGun(t)) return !HasGun && it.Data.State + it.Data.State2 > 0;
        if (ScpcbD.World.Guns.IsMag(t)) return Gun != null && it.Data.State > 0;   // ammunition for the gun they carry
        if (WeaponItems.Contains(t)) return !Armed;
        return false;   // first aid: one, as gear (WantsKit)
    }

    /// <summary>The nearest body in sight (a human or MTF, dead or knocked out) carrying something it wants.</summary>
    ILootable? FindLoot(float range)
    {
        using var __lq = ScpcbD.Core.LoadProf.T("d.FindLoot");
        ILootable? best = null; float bd = range;
        void Try(ILootable l)
        {
            if (l == this || !IsInstanceValid(l.Body) || !l.CanLoot) return;
            float d = l.Body.GlobalPosition.DistanceTo(P);
            if (d >= bd || Mathf.Abs(l.Body.GlobalPosition.Y - P.Y) > 2.5f) return;
            bool any = false; foreach (var it in l.LootPack) if (Wants(it)) { any = true; break; }
            if (!any || LootClaimed(l)) return;
            if (!LineOfSight(P + Vector3.Up * 1.5f, l.Body.GlobalPosition + Vector3.Up * 0.3f)) return;
            bd = d; best = l;
        }
        foreach (var h in All) if (h.CanLoot) Try(h);   // (the living first: a field each, no asking the engine)
        foreach (var m in NpcMtf.All) Try(m);
        return best;
    }

    /// <summary>Walks to the body, kneels a moment, and takes what it wants.</summary>
    float ActLoot()
    {
        var l = _lootBody;
        if (l == null || !IsInstanceValid(l.Body) || !l.CanLoot) { _lootBody = null; SetGoal(Goal.Idle); return 0; }
        var at = l.Body.GlobalPosition;
        if (new Vector2(at.X - P.X, at.Z - P.Z).Length() > 1.0f)
        {
            if (_route.Count == 0) _route.Add(at);
            return Walk();
        }
        TurnTo(at, 4);
        if (_goalTimer > 70 * 13) return 0; // a couple of seconds going through the pockets
        var took = new List<string>();
        foreach (var it in l.LootPack.ToArray())
        {
            if (!Wants(it)) continue;
            l.LootPack.Remove(it);
            if (l is NpcHuman lh) lh.PackChanged(); else if (l is NpcMtf lm) lm.PackChanged();
            Stash(it);
            int lvl = CardLevel(it.Data.TempName);
            if (lvl > 0) { KeyLevel = Mathf.Max(KeyLevel, lvl); Carried ??= it.Data.TempName; }
            if (ScpcbD.World.Guns.IsGun(it.Data.TempName) || WeaponItems.Contains(it.Data.TempName)) Carried = it.Data.TempName;
            took.Add(it.Data.TempName);
        }
        if (took.Count > 0) Sfx.Play3D(this, "SFX\\Interact\\PickItem2.ogg", 6);
        if (PopLog) GD.Print($"[LOOTED] {Name} took {string.Join(",", took)} from {l.Body.Name} (key now {KeyLevel})");
        _lootBody = null; _cutDoor = null; _knownShut.Clear(); SetGoal(Goal.Idle);
        return 0;
    }

    // plain loops, no lambdas: a lambda capturing the loop variable made the compiler allocate a closure per item
    // per call (FindGun walks all ~700 map items): 2.6 MB/s of the 7.5 MB/s garbage on seed test19 (2026-12-16)
    bool LootClaimed(ILootable l) { foreach (var h in All) if (h != this && h._lootBody == l) return true; return false; }
    bool FetchClaimed(ItemNode it) { foreach (var h in All) if (h != this && h._fetch == it) return true; return false; }

    /// <summary>A loaded gun lying in sight nearby (one dropped by a dead guard), or null.</summary>
    ItemNode? FindGun(float range)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("d.FindGun");
        var P = this.P;
        ItemNode? best = null; float bd = range;
        foreach (var it in UsefulNear())
        {
            if (!IsInstanceValid(it) || it.Data.Picked || !ScpcbD.World.Guns.IsGun(it.Data.TempName) || it.Data.State + it.Data.State2 <= 0) continue;
            var ip = it.At; float d = ip.DistanceTo(P);
            if (d < bd && Mathf.Abs(ip.Y - P.Y) < 3 && !FetchClaimed(it) && !FetchGaveUp(it) && LineOfSight(P + Vector3.Up * 1.5f, it.GlobalPosition + Vector3.Up * 0.2f)) { bd = d; best = it; }
        }
        return best;
    }

    void PickUpCard(ItemNode card)
    {
        if (KitOf(card.Data.TempName) != Kit.None)
        {
            // gear: in the pack (worn or carried, not shown)
            Stash(card);
            Sfx.Play3D(this, "SFX\\Interact\\PickItem2.ogg", 6);
            if (PopLog) GD.Print($"[KIT] {Name} took {card.Data.TempName}");
            _fetch = null; SetGoal(Goal.Idle);
            return;
        }
        if (ScpcbD.World.Guns.IsGun(card.Data.TempName))
        {
            // a gun: armed from now on (guards see a Class-D carrying it as lethal)
            Stash(card);
            Carried = card.Data.TempName;
            Sfx.Play3D(this, "SFX\\Interact\\PickItem2.ogg", 6);
            if (PopLog) GD.Print($"[PICKUP] {Name} took a gun ({card.Data.State}+{card.Data.State2} rounds)");
            _fetch = null; SetGoal(Goal.Idle);
            return;
        }
        int lvl = CardLevel(card.Data.TempName);
        KeyLevel = Mathf.Max(KeyLevel, lvl);
        // carried in the open: a guard who sees a Class-D with a high card treats them as a threat
        Carried ??= card.Data.TempName;
        Stash(card);
        Sfx.Play3D(this, "SFX\\Interact\\PickItem2.ogg", 6);
        if (PopLog) GD.Print($"[PICKUP] {Name} took {card.Data.TempName} (key now {KeyLevel})");
        _fetch = null; _cutDoor = null; _knownShut.Clear(); SetGoal(Goal.Idle);
    }

    bool CanOpen(DoorNode door) => !door.Locked && door.Data.Code == "" && door.Data.KeyCard <= DoorLevel && door.Data.Kind != 3 && !(NoKeyDoors && door.Data.KeyCard != 0);

    // ---------------------------------------------------------------- combat

    /// <summary>Plans a real route to a point and walks it (test hooks); returns the planned points.</summary>
    public List<Vector3> TestGo(Vector3 goal) { SetGoal(Goal.Wander, 70 * 120); PlanTo(goal); return new List<Vector3>(_route); }
    public int RouteLeft => _route.Count;
    public Vector3? NextRoutePoint => _route.Count > 0 ? _route[0] : null;
    float _progBest = float.MaxValue; Vector3 _progPoint;
    public Vector3 RouteNext => _route.Count > 0 ? _route[0] : P;
    public string GoalName => _goal.ToString();
    /// <summary>Test hook --guardwatch: route left, goal timer, far (cheap travel) or near.</summary>
    public string WatchState => $"{_goal} t{_goalTimer:0} route {_route.Count} {(P.DistanceTo(PlayerPos) > NearPlayer ? "far" : "near")} spd {CurrSpeed:0.0000}{(_cutDoor != null ? " cut#" + _cutDoor.Data.Index : "")}{(_needControl != null ? " ctl " + _needControl : "")}{(Group != null ? (Group.Leader == this ? " LEAD" : " in-grp") : "")}{(Detained ? " det" : "")}";

    /// <summary>Walks to a point by way of the given points (test hooks).</summary>
    public void GoVia(params Vector3[] pts) { SetGoal(Goal.Wander, 70 * 60); _route.Clear(); _route.AddRange(pts); _routeGoal = pts[^1]; }

    /// <summary>Starts a fist fight with another human (test hooks, scripted fights).</summary>
    public void Attack(NpcHuman foe) { _targetNpc = foe; _targetPlayer = false; _leader = null; SetGoal(Goal.Fight); }
    /// <summary>Goes for the player with fists (or a blade: see PunchInjury) - scripted attackers (annex).</summary>
    public void AttackPlayer(bool berserk = false) { Berserk |= berserk; _targetNpc = null; _targetPlayer = true; _leader = null; SetGoal(Goal.Fight); }
    /// <summary>Never flees or surrenders a fight with the player (a scripted, deranged attacker).</summary>
    public bool Berserk;
    /// <summary>Injuries one landed punch gives the player (a knife: more), and its sound.</summary>
    public float PunchInjury = 0.07f;
    public string? PunchSound;

    /// <summary>Close in and throw punches (or a shove when cornered). Returns wanted speed.</summary>
    float Brawl(Vector3 at, NpcHuman? foe, bool player)
    {
        float d = new Vector2(at.X - P.X, at.Z - P.Z).Length();
        TurnTo(at, 4); if (d < 2.6f) _fightUntil = NowTick + 25;
        if (d > 1.1f) { _running = Stamina > 10; if (_route.Count == 0 || _routeGoal.DistanceTo(at) > 1.5f) { _route.Clear(); _route.Add(at); _routeGoal = at; } return WalkSpeed; }
        // at arm's length: stop dead (no sliding into them), and step back out of their body if too close
        _route.Clear(); CurrSpeed = 0;
        if (d < 0.9f && d > 0.001f)
        {
            var back = new Vector3(P.X - at.X, 0, P.Z - at.Z) / d * Mathf.Min(0.03f, 0.95f - d);
            if (LineOfSight(P + Vector3.Up, P + back * 4 + Vector3.Up)) GlobalPosition += back;
        }
        if (_attackCd <= 0 && Stamina > 8)
        {
            bool shove = System.Random.Shared.NextDouble() < 0.25;
            _attackCd = shove ? 70 : 45;
            _lunge = 8;
            StartPunch(player ? PlayerPos + Vector3.Up * 0.75f : foe != null ? foe.P + Vector3.Up * (foe.Type == Kind.Guard ? 1.0f : 0.78f) : P + Forward() + Vector3.Up * 0.6f, shove, () =>
            {
                // (it lands when the fist gets there: stepped back out of its reach by then, it doesn't)
                if (player ? P.DistanceTo(PlayerPos) > 1.9f : foe == null || !IsInstanceValid(foe) || foe.IsDead || P.DistanceTo(foe.P) > 1.9f) return;
                if (player) HitPlayer(shove); else foe!.TakeHit(this, shove, P);
            }, player ? Player : foe);
            Stamina -= shove ? 15 : 10;
            Noise(P, 10, this);
        }
        return 0;
    }

    void HitPlayer(bool shove)
    {
        if (!Player.Huntable) return;
        Sfx.Play3D(this, "SFX\\Character\\D9341\\Damage" + (1 + System.Random.Shared.Next(9)) + ".ogg", 8, 0.9f);
        if (PunchSound != null) Sfx.Play3D(this, PunchSound, 8, 1f);
        Player.CameraShake = Mathf.Max(Player.CameraShake, shove ? 6 : 4);
        Player.Stamina = Mathf.Max(0, Player.Stamina - (shove ? 25 : 8));
        if (!shove) Player.Injuries += PunchInjury;
        else
        {
            // pushed back 0.7 m if there's room for the player's body there: walls and doors both stop it
            // (user report 2026-12-10: a shove put the player through a shut door)
            var away = PlayerPos - P; away.Y = 0; away = away.Normalized();
            var to = PlayerPos + away * 0.7f;
            var space = GetWorld3D().DirectSpaceState;
            bool clear = true;
            foreach (float h in new[] { 0.4f, 1.0f, 1.6f })
                if (space.CastHits(ScpcbD.Core.Ray.Q(PlayerPos + Vector3.Up * h, to + away * 0.4f + Vector3.Up * h, 1 | DoorNode.DoorLayer))) { clear = false; break; }
            if (clear) Player.GlobalPosition = to;
        }
    }

    /// <summary>Health at which a beating knocks this one out; at 0 it dies and stays dead
    /// (user design 2026-12-09: like the player's own health, not a knockout that always wears off).</summary>
    public const float KnockoutAt = 25;

    /// <summary>A punch or shove lands on this one (from an NPC or the player). A body that's been
    /// knocked out can still be beaten: at 0 health it dies.</summary>
    public void TakeHit(NpcHuman? from, bool shove, Vector3 fromPos)
    {
        if (IsDead) return;
        if (from == null) HitByPlayer();
        if (DamageHook?.Invoke(shove ? 3 : 11, from, from == null) == true) return;   // SCP-073's reflection, SCP-076's own hit points
        if (from == null && ScpcbD.World.ScpAttack.Immune(this)) return;   // the player can't hurt an SCP (user rule), by any route
        Sfx.Play3D(this, "SFX\\Character\\D9341\\Damage" + (1 + System.Random.Shared.Next(9)) + ".ogg", 8, 0.8f);
        if (!Autonomous || Undying) { if (from == null) Messages.Show("They don't react.", 70 * 2); return; }
        if (KnockedOut <= 0) Flinch(fromPos, shove);
        float dmg = shove ? 3 : 8 + (float)System.Random.Shared.NextDouble() * 6;
        Health -= dmg;
        if (KnockedOut > 0)
        {
            if (Health <= 0) Die();
            return;
        }
        Stamina = Mathf.Max(0, Stamina - (shove ? 20 : 6));
        Fear = Mathf.Min(100, Fear + (Role == HumanRole.Guard ? 3 : 9));
        if (shove)
        {
            var away = P - fromPos; away.Y = 0;
            var to = P + away.Normalized() * 0.8f;
            if (LineOfSight(P + Vector3.Up, to + Vector3.Up)) { _pKept = false; GlobalPosition = to; }
        }
        if (Health <= 0) { Die(); return; }
        if (Health <= KnockoutAt && !Is035) { KnockOut(); return; }
        if (Is035 && from == null) { HurtByPlayer035(); return; }
        if (Is035 && from != null && from.Role != HumanRole.ClassD) { _targetNpc = from; _targetPlayer = false; SetGoal(HasGun ? Goal.Shoot : Goal.Fight); return; }
        ReactToAttack(from, fromPos);
    }

    /// <summary>Attacked (hit or shot) by an NPC or, with from null, the player: guards treat it as an
    /// attack on staff; others fight back or run.</summary>
    void ReactToAttack(NpcHuman? from, Vector3 fromPos)
    {
        if (OnlyRetaliates)
        {
            // it was attacked: now, and only at them, it fights back
            _provoker = from; _provokedByPlayer = from == null; _provokedUntil = Time.GetTicksMsec() + 30000;
            _targetPlayer = from == null; _targetNpc = from; _leader = null; Surrendered = false;
            SetGoal(HasGun ? Goal.Shoot : Goal.Fight);
            return;
        }
        // (user design 2026-12-10) the player hits one of a group with no weapon in sight: the whole group turns on them
        if (from == null && Group != null && !PlayerShowsWeapon) { GroupOnPlayer(); return; }
        if (Role == HumanRole.Guard)
        {
            if (from == null) PlayerHostile = 70 * 20;
            else if (from.Role == HumanRole.ClassD) from.HostileTimer = 70 * 20;
            if (_goal != Goal.Shoot) { _targetPlayer = from == null; _targetNpc = from; SetGoal(HasGun ? Goal.Shoot : Goal.Fight); }
            return;
        }
        _targetPlayer = from == null; _targetNpc = from; _leader = null;
        // (user design 2026-12-09) a Class-D always hits back; a scientist only fights with a weapon
        // (a gun, a blade, an SCP weapon) and otherwise always runs
        bool fight = Role switch
        {
            HumanRole.ClassD => true,
            HumanRole.Scientist => Armed,
            _ => Fear < FleeAt && Stamina > 20 && Aggression > 0.3f,
        };
        if (fight) { Surrendered = false; SetGoal(HasGun ? Goal.Shoot : Goal.Fight); }
        else { _threat = fromPos; _hasThreat = true; SetGoal(Goal.Flee, 70 * 8); }
        if (Role == HumanRole.ClassD) HostileTimer = Mathf.Max(HostileTimer, from == null ? 0 : 70 * 10);
    }

    /// <summary>Going down: the gun falls out of their hands onto the floor beside them.</summary>
    void DropGun()
    {
        if (Gun is { } g) { Spill(new[] { g }); if (Carried == g.Data.TempName) Carried = null; }
    }

    /// <summary>Killed: falls and stays down for good (the pack stays on the body to be searched).</summary>
    public void Die(bool quiet = false)
    {
        if (IsDead || Undying || (ScpProof && ScpActing > 0)) return;   // no SCP kills it
        if (Spared?.Invoke() == true) { Health = Mathf.Max(Health, 25); return; }
        if (System.Environment.GetEnvironmentVariable("DEATHLOG") == "1") GD.Print($"deathlog: {Name} ({Role}) dies at {GlobalPosition} in {Facility?.RoomAt(GlobalPosition)?.Template.Name ?? "?"}\n{System.Environment.StackTrace}");
        bool out_ = KnockedOut > 0;
        Health = 0; IsDead = true; KnockedOut = 0; CurrSpeed = 0; _route.Clear(); _goal = Goal.Idle; Surrendered = false;
        ShowLid();   // eyes shut
        // fall over from the first frame of the fall (user report 2026-12-09: from a standing frame the
        // animation clamped straight to its last frame, so bodies dropped flat at once)
        NoBlow(); ReachR = ReachL = null; CompelAt = null;
        if (!RiseBroken()) SetFrame(Type == Kind.Guard ? 249 : 1);
        Sfx.Play3D(this, "SFX\\General\\BodyFall.ogg", 10);
        if (!quiet && !out_) Scream();
        DropGun();
        ScpcbD.World.Decals.SpawnOnFloor(this, System.Random.Shared.Next(15, 17), GlobalPosition, 0.25f + (float)System.Random.Shared.NextDouble() * 0.2f);
        if (Is035) Died035();
        OnDied?.Invoke(this);
    }

    /// <summary>Never runs from an SCP (SCP-073: nothing in the facility can hurt him for long).</summary>
    public bool Fearless;

    /// <summary>Damage about to land (amount, the NPC that did it or null, whether the player did it): return true to
    /// take it over (SCP-073 reflects it onto the attacker; SCP-076-2 counts its own hit points).</summary>
    public System.Func<float, NpcHuman?, bool, bool>? DamageHook;

    /// <summary>Any human's death (SCP-069 follows the most recent one). Cleared per game by Annex.ResetHooks.</summary>
    public static System.Action<NpcHuman>? OnDied;
    /// <summary>About to die: true and it doesn't happen (SCP-181).</summary>
    public System.Func<bool>? Spared;

    /// <summary>Beaten unconscious: falls, drops a keycard if it carries one, comes round later.</summary>
    public void KnockOut()
    {
        DropGun();
        Health = Mathf.Max(Health, 1); KnockedOut = 70 * 25; CurrSpeed = 0; _route.Clear(); _goal = Goal.Idle; Surrendered = false;
        NoBlow(); ReachR = ReachL = null; CompelAt = null;
        if (!RiseBroken()) SetFrame(Type == Kind.Guard ? 249 : 1);
        Sfx.Play3D(this, "SFX\\General\\BodyFall.ogg", 10);
        if (!Looted && KeyLevel > 0)
        {
            Looted = true;
            int lvl = Mathf.Clamp(KeyLevel, 1, 5);
            KeyLevel = 0;
            // whoever was robbing them takes the card; with no robber it falls to the floor
            var robber = All.FirstOrDefault(h => h._targetNpc == this && h.Role == HumanRole.ClassD && h._goal == Goal.Fight);
            var card = Pack.Where(i => CardLevel(i.Data.TempName) > 0).OrderByDescending(i => CardLevel(i.Data.TempName)).FirstOrDefault();
            if (robber != null)
            {
                robber.KeyLevel = Mathf.Max(robber.KeyLevel, lvl); robber.Carried ??= "key" + lvl;
                if (card != null) { Pack.Remove(card); PackChanged(); }
                else { var b0 = B; card = Facility.SpawnItem($"Level {lvl} Key Card", "key" + lvl, b0.X, b0.Y, b0.Z); }
                robber.Stash(card);
                robber._targetNpc = null; robber._cutDoor = null; robber._knownShut.Clear(); robber.SetGoal(Goal.Idle);
            }
            // nobody robbing them: the card stays on the body, to be found by searching it
            // (user report 2026-12-09: it used to fall out, leaving nothing to search)
            else if (card == null) { var b = B; var nc = Facility.SpawnItem($"Level {lvl} Key Card", "key" + lvl, b.X, b.Y, b.Z); Stash(nc); }
            if (robber == null) KeyLevel = lvl;
        }
    }

    /// <summary>Shot: by an NPC, or by the player (who then gets the same reaction as a punch would).</summary>
    public void TakeBullet(float dmg, bool byPlayer = false)
    {
        if (IsDead) return;
        if (byPlayer) HitByPlayer();
        if (DamageHook?.Invoke(dmg, byPlayer ? null : All.FirstOrDefault(h => h._targetNpc == this && h.HasGun && !h.IsDead), byPlayer) == true) { Sfx.Play3D(this, "SFX\\General\\BulletHit.ogg", 10); return; }
        if (byPlayer && ScpcbD.World.ScpAttack.Immune(this)) { Sfx.Play3D(this, "SFX\\General\\BulletHit.ogg", 10); return; }
        if (Undying) { Sfx.Play3D(this, "SFX\\General\\BulletHit.ogg", 10); return; }
        Health -= dmg;
        Fear = 100;
        Sfx.Play3D(this, "SFX\\General\\BulletHit.ogg", 10);
        if (System.Random.Shared.Next(3) == 0) ScpcbD.World.Decals.SpawnOnFloor(this, System.Random.Shared.Next(15, 17), GlobalPosition + new Vector3(Rnd(-0.3f, 0.3f), 0, Rnd(-0.3f, 0.3f)), 0.08f + (float)System.Random.Shared.NextDouble() * 0.1f);
        if (Health <= 0) { Die(); return; }
        if (KnockedOut > 0) return;
        if (byPlayer && Is035) { HurtByPlayer035(); return; }
        if (byPlayer && Autonomous) { ReactToAttack(null, PlayerPos); return; }
        else if (Role == HumanRole.ClassD && !Is035 && Health < 40) { Surrendered = true; SetGoal(Goal.Surrender); HostileTimer = 0; }
    }

    // ---------------------------------------------------------------- guard duties

    float ActOrder()
    {
        _orderTimer -= 1;
        var at = _targetPlayer ? PlayerPos : _targetNpc!.P;
        if (!TargetValid()) { EndOrder(); return 0; }
        float d = P.DistanceTo(at);
        TurnTo(at, 6);
        if (_targetPlayer)
        {
            if (Player.CurrSpeed < 0.008f) _orderTimer = Mathf.Min(_orderTimer, 70 * 5 - 1) - 1.5f; // standing still counts down faster
            if (PlayerMisbehaving() || d > 16) { PlayerHostile = 70 * 20; Shout("Guard: \"Subject non-compliant! Opening fire!\"", 70 * 3); EndOrder(); SetGoal(Goal.Shoot); _targetPlayer = true; return 0; }
            if (_orderTimer <= 70 * 2 && Player.CurrSpeed < 0.008f)
            {
                Shout("Guard: \"Good. Now follow me. Stay close.\"", 70 * 4);
                SetGoal(Goal.Escort); _escortWait = 0; PlanTo(HoldPoint); return 0;
            }
            if (_orderTimer <= 0) { PlayerHostile = 70 * 20; Shout("Guard: \"I said stop!\"", 70 * 3); EndOrder(); SetGoal(Goal.Shoot); _targetPlayer = true; }
            return d > 4 ? WalkSpeed : 0;
        }
        // an NPC Class-D: comply or not, by fear, health, stamina and nerve
        var dc = _targetNpc!;
        if (dc._goal != Goal.Comply && dc._goal != Goal.Follow)
        {
            float will = dc.Fear * 0.6f + (100 - dc.Health) * 0.4f + (100 - dc.Stamina) * 0.2f - dc.Aggression * 40;
            if (will > 15 || dc.Surrendered) { dc._leader = this; dc.SetGoal(Goal.Comply); }
            else if (dc.Aggression > 0.7f && d < 3) { dc._targetNpc = this; dc._targetPlayer = false; dc.SetGoal(Goal.Fight); dc.HostileTimer = 70 * 20; EndOrder(); return 0; }
            else { dc.HostileTimer = 70 * 20; dc._threat = P; dc._hasThreat = true; dc.SetGoal(Goal.Flee, 70 * 6); EndOrder(); return 0; }
        }
        if (d < 4) { dc.SetGoal(Goal.Follow); dc._leader = this; SetGoal(Goal.Escort); PlanTo(HoldPoint); return 0; }
        return WalkSpeed;
    }

    // ---- taking scientists out (user 2026-12-22: "guards escorting scientists get stuck at the ez checkpoint since i
    // guess they dont know they need to contain scp-008"). They knew, but SCP-008's chamber takes a Level 4 card and the
    // checkpoint a Level 5, and theirs is a 3; and one that locked with them on the way was never looked at again
    NpcHuman? _ward;       // the scientist this guard is taking out on their own (a group's leader has the group)
    ulong _escortRest;     // no way through a moment ago: back to the post until this tick
    bool EscortResting => Engine.GetPhysicsFrames() < _escortRest;
    bool WardFollows => _ward != null && IsInstanceValid(_ward) && !_ward.Down && _ward._leader == this;
    bool OnEscort => Role == HumanRole.Guard && !Down && (WardFollows || Group is { HasScientists: true } g && g.Leader == this);
    /// <summary>On an errand that may cross the whole map (Population.Route searches as far as it takes).</summary>
    public bool LongTrip => OnEscort || OnContain;
    /// <summary>The clearance the doors see: a guard getting staff out is let through up to Level 5 (the checkpoints, the
    /// way to SCP-008's canister), and so are the people with them. The card they carry, and drop, stays what it is.</summary>
    public int DoorLevel
    {
        get
        {
            if (KeyLevel >= 5) return KeyLevel;
            if (OnContain || Group is { } cg && IsInstanceValid(cg.Leader) && cg.Leader.OnContain && P.DistanceTo(cg.Leader.P) < 25) return 5;
            var l = Group is { } g && g.HasScientists ? g.Leader : _goal == Goal.Follow ? _leader : this;
            return l != null && IsInstanceValid(l) && l.OnEscort && (l == this || P.DistanceTo(l.P) < 25) ? 5 : KeyLevel;
        }
    }

    /// <summary>Sets off for the gate with whoever is in tow; a way out cut by a lockdown or a card door is cleared first.
    /// False when there is no way at all: they go back to the post for two minutes rather than stand at the door (one
    /// "found the checkpoint shut" 355 times in a minute).</summary>
    bool LeadOut(Vector3 exit)
    {
        SetGoal(Goal.Escape); _cutDoor = null;
        bool planned = PlanTo(exit);
        if (_cutDoor == null && planned && ShorterByControls(exit)) return true;
        if (_cutDoor == null) return planned || _deadEndGoal.DistanceTo(exit) >= 2 || Engine.GetPhysicsFrames() >= _deadEndUntil;   // on the way (or not this tick: asked again)
        if (GuardClearWay()) return true;
        if (PopLog) GD.Print($"[ESCORT] {Name} has no way out past door #{_cutDoor?.Data.Index} in {_cutDoor?.Data.Room?.Template.Name}: back to the post. {Population.ReachReport(this)}");
        _escortRest = Engine.GetPhysicsFrames() + 70 * 120;
        _route.Clear(); SetGoal(Goal.Idle);
        return false;
    }

    /// <summary>The way out goes a long way round (back through light containment to another checkpoint) while a checkpoint
    /// nearer by is in lockdown: lifting it is the shorter trip, so that's where they go.</summary>
    bool ShorterByControls(Vector3 exit)
    {
        float way = 0; var p = P;
        foreach (var q in _route) { way += p.DistanceTo(q); p = q; }
        var gate = Population.GateOnceLifted(this, exit);
        if (way < P.DistanceTo(gate) * 1.6f + 60) return false;
        string? ctl = null; float cd = float.MaxValue;
        foreach (var r in Facility.Layout.Rooms)
        {
            if (!r.Template.Name.StartsWith("checkpoint", System.StringComparison.Ordinal) || ScpcbD.Game.Events.EventSystem.ControlRoomFor(r.Template.Name) is not { } c) continue;
            float d = P.DistanceTo(ScpcbD.Core.Units.FromBlitz(r.X, r.Y, r.Z));
            if (d < cd && r.RoomDoors.Any(di => di != null && Facility.DoorFor(di)?.Locked == true)) { cd = d; ctl = c; }
        }
        if (ctl == null) return false;
        float trip = float.MaxValue;
        foreach (var r in Facility.Layout.Rooms)
            if (r.Template.Name == ctl && Population.WayInto(this, r) is { reach: true } w) trip = Mathf.Min(trip, (P.DistanceTo(w.at) + w.at.DistanceTo(gate)) * 1.4f);
        if (PopLog) GD.Print($"[KNOWS] {Name}: {way:0} m to a gate {P.DistanceTo(exit):0} m off, nearest {P.DistanceTo(gate):0} m, {(trip > 1e9f ? "no way to " + ctl : $"{trip:0} m")} by {ctl}");
        if (trip > way * 0.8f) return false;
        _needControl = ctl;
        if (PopLog) GD.Print($"[KNOWS] {Name}: {way:0} m round, about {trip:0} m by lifting the lockdown from {ctl}");
        if (GuardGoToControls()) return true;
        SetGoal(Goal.Escape); PlanTo(exit);
        return false;
    }

    float _escortWait; Vector3 _heldAt;
    bool _toExit;   // escorting to the gate (a scientist) rather than back to the cells (a Class-D)
    float ActEscort()
    {
        if (!TargetValid()) { EndOrder(); SetGoal(Goal.Return); return 0; }
        var at = _targetPlayer ? PlayerPos : _targetNpc!.P;
        float d = P.DistanceTo(at);
        // a scientist I'm escorting out to the gate (help them escape)
        if (_toExit && !_targetPlayer)
        {
            var s = _targetNpc!;
            var exit = Population.GuideExit(this) ?? Home;
            if (P.DistanceTo(exit) < 4)
            {
                Shout("Guard: \"Go, now! Out the door!\"", 70 * 4);
                s.SetGoal(Goal.Idle, 70 * 40); s._leader = null; s.Fear = 25;
                EndOrder(); SetGoal(Goal.Return); PlanTo(Home);
                return 0;
            }
            // no route forward (a door I can't open blocks the way): help as far as I can, then let
            // them keep trying on their own and head back to the post
            // (first: a checkpoint that went into lockdown on the way - to its controls, or round by another one)
            if (_route.Count == 0)
            {
                _ward = s;
                // held up again and again on the same spot: something the route can't see. Enough for now
                bool same = P.DistanceTo(_heldAt) < 3;
                _escortWait = same ? _escortWait + 1 : 0; if (!same) _heldAt = P;
                if (_escortWait < 12 && LeadOut(exit))
                {
                    if (_goal == Goal.Escape) { SetGoal(Goal.Escort); PlanTo(exit); }
                    return 0;
                }
                // back to the post, the scientist with them (left at the door, one was shut in SCP-008's chamber)
                _escortRest = Engine.GetPhysicsFrames() + 70 * 120; _escortWait = 0;
                _targetNpc = null; SetGoal(Goal.Return); PlanTo(Home);
                return 0;
            }
            if (s._goal != Goal.Follow) { s._leader = this; s.SetGoal(Goal.Follow); }
            if (_routeGoal.DistanceTo(exit) > 3) PlanTo(exit);
            return Walk();
        }
        if (_targetPlayer && (PlayerMisbehaving() || d > 14)) { PlayerHostile = 70 * 20; Shout("Guard: \"Stop running!\"", 70 * 3); EndOrder(); SetGoal(Goal.Shoot); _targetPlayer = true; return 0; }
        if (!_targetPlayer && (_targetNpc!._goal != Goal.Follow || d > 14)) { _targetNpc.HostileTimer = 70 * 20; EndOrder(); SetGoal(Goal.Shoot); return 0; }
        if (P.DistanceTo(HoldPoint) < 3 || _route.Count == 0)
        {
            if (_targetPlayer) { Shout("Guard: \"Stay here.\"", 70 * 3); PlayerDetainedTimer = 70 * 90; }
            else { _targetNpc!.Detained = true; _targetNpc.SetGoal(Goal.Idle, 70 * 30); _targetNpc._leader = null; }
            EndOrder(); SetGoal(Goal.Return); PlanTo(Home);
            return 0;
        }
        // wait up if they fall behind
        if (d > 5) { TurnTo(at); _escortWait++; if (_escortWait % 280 == 1 && _targetPlayer) Shout("Guard: \"Keep up.\"", 70 * 2); return 0; }
        return Walk();
    }

    void EndOrder()
    {
        if (PlayerOrderedBy == this) PlayerOrderedBy = null;
        if (_targetNpc != null && IsInstanceValid(_targetNpc) && _targetNpc._leader == this) { _targetNpc._leader = null; if (_targetNpc._goal is Goal.Comply or Goal.Follow) _targetNpc.SetGoal(Goal.Idle); }
        _goal = Goal.Idle;
    }

    int _burst;
    /// <summary>Taking aim (the held gun points level).</summary>
    public bool Aiming => _goal == Goal.Shoot;
    float _gunReload;

    /// <summary>Shooting with the gun in its pack (a guard's P90, or one a Class-D or scientist picked up):
    /// three-round bursts, the magazine runs dry and is reloaded from the spare rounds; with no rounds
    /// left at all it goes at the target with its fists.</summary>
    float ActShoot()
    {
        if (!TargetValid())
        {
            if (_targetPlayer && Role == HumanRole.Guard) Bark("SFX\\Character\\MTF\\TargetTerminated" + (2 + System.Random.Shared.Next(3)) + ".ogg");
            SetGoal(Role == HumanRole.Guard ? Goal.Return : Goal.Idle); _targetPlayer = false; _targetNpc = null; _burst = 0; return 0;
        }
        var gun = Gun;
        if (gun == null || gun.Data.State + gun.Data.State2 <= 0) { _burst = 0; SetGoal(Goal.Fight); return 0; }
        var at = _targetPlayer ? Player.Camera.GlobalPosition : _targetNpc!.P + Vector3.Up * 1.2f;
        float d = P.DistanceTo(at);
        TurnTo(at, 5);
        bool los = LineOfSight(P + Vector3.Up * 1.5f, at);
        if (Chasing(los && d < 24, ref at)) return 0;
        if (!los || d > 24) { _burst = 0; if (_route.Count == 0 || _routeGoal.DistanceTo(at) > 4) PlanTo(at); return Walk(); }
        if (Role == HumanRole.Guard && _targetPlayer && PlayerHostile <= 0 && !PlayerMisbehaving() && !ShootsPlayerOnSight) { SetGoal(Goal.Return); _targetPlayer = false; return 0; }
        if (gun.Data.State <= 0)
        {
            // reload: a couple of seconds with the gun down
            _burst = 0;
            if (_gunReload <= 0) { _gunReload = 70 * 2.5f; Sfx.Play3D(this, "SFX\\Interact\\PickItem2.ogg", 8); }
            if (--_gunReload <= 0)
            {
                // out of spare rounds: a magazine from the pack
                if (gun.Data.State2 <= 0) ScpcbD.World.Guns.TakeMag(gun, Pack.ToArray(), m => { Pack.Remove(m); m.QueueFree(); });
                int take = (int)Mathf.Min(ScpcbD.World.Guns.P90Mag, gun.Data.State2);
                gun.Data.State += take; gun.Data.State2 -= take;
            }
            return 0;
        }
        if (_reloadCd <= 0 && _burst <= 0) { _burst = 3; _reloadCd = 35; }
        if (_burst > 0 && (int)_reloadCd % 5 == 0) { _burst--; FireRound(gun, d); }
        return 0;
    }

    void FireRound(ItemNode gun, float d)
    {
        gun.Data.State--;
        Sfx.Play3D(this, System.Random.Shared.Next(2) == 0 ? "SFX\\General\\Gunshot.ogg" : "SFX\\General\\Gunshot2.ogg", 35);
        Noise(P, 30);
        if (_targetPlayer)
        {
            // three rounds a burst: each one less likely to land than CB's single guard shot
            float acc = Mathf.Clamp(0.55f - d / 50f + 0.2f * Difficulty.Aggro - Player.CurrSpeed * 6, 0.05f, 0.9f) * 0.45f;
            string by = Role == HumanRole.Guard ? "Shot by site security while resisting detainment." : $"Shot by {(Role == HumanRole.ClassD ? "an armed Class-D" : "a member of staff")} with a stolen P90.";
            Player.Shot(acc, false, "Subject D-9341. Cause of death: multiple gunshot wounds. " + by);
        }
        else if (_targetNpc!.MissHim) { }   // SCP-196: everybody in uniform has been told to miss
        else if (System.Random.Shared.NextDouble() < Mathf.Clamp(0.6f - d / 35f, 0.08f, 0.6f)) _targetNpc!.TakeBullet(ScpcbD.World.Guns.RoundDamage());
    }

    // ---------------------------------------------------------------- navigation

    /// <summary>Test hook --pop-opencp=frame: at that physics frame, lift the lockdown and open both
    /// doors of every checkpoint (as if someone with a card came through), to watch waiting escapees go.</summary>
    static readonly long OpenCheckpointsAt = System.Array.Find(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--pop-opencp=")) is { } oa && long.TryParse(oa[13..], out var of) ? of : 0;
    static bool _cpOpened;
    /// <summary>--levertest: told the lockdown is lifted from this room (as if it read the checkpoint's screen).</summary>
    public void TestNeedControl(string room) { _needControl = room; _thinkTimer = 0; }
    /// <summary>--escsnag: pressed against a door frame, the way's points through the doorway gone (as a re-plan left it).</summary>
    public void TestSnag(Vector3 at) { GlobalPosition = at; while (_route.Count > 1 && _route[0].DistanceTo(at) < 4.5f) _route.RemoveAt(0); GD.Print($"[escsnag] {Name} at {at}, next {(_route.Count > 0 ? _route[0] : Vector3.Zero)}"); }
    /// <summary>The next points of its way (the log line of one who keeps losing the floor).</summary>
    public string TestWay => string.Join(" > ", _route.Take(5).Select(p => $"{p:0.0}"));
    public string TestLeader => _leader is { } l && IsInstanceValid(l) ? l.Name + (l.ProcessMode == ProcessModeEnum.Disabled ? " (frozen)" : "") : "-";
    /// <summary>--escortcp: whatever it was doing, dropped (it was just set down somewhere else).</summary>
    public void TestForget() { _route.Clear(); _leader = null; _targetNpc = null; _targetPlayer = false; _needControl = null; _fetch = null; _cutDoor = null; _ward = null; _escortRest = 0; _lead = null; _leadGo = false; _containCd = 0; _seekNext = 0; _box = 0; _knownShut.Clear(); _goal = Goal.Idle; _thinkTimer = 0; }
    /// <summary>--guardcp: this guard heads for the way out now; true if a lockdown or a card door cut it and they set off to clear it.</summary>
    public bool TestClearWay()
    {
        if (Population.GuideExit(this) is not { } exit) return false;
        SetGoal(Goal.Escape); PlanTo(exit);
        if (PopLog) GD.Print($"[TEST] {Name} way out cut by {(_cutDoor == null ? "nothing" : $"door #{_cutDoor.Data.Index} in {_cutDoor.Data.Room?.Template.Name} lock={_cutDoor.Locked} key={_cutDoor.Data.KeyCard}")}");
        return GuardClearWay();
    }
    void TestOpenCheckpoints()
    {
        if (_cpOpened) return; _cpOpened = true;
        foreach (var d in Facility.Doors)
            if (d.Data.Room?.Template.Name.StartsWith("checkpoint") == true) { d.Locked = false; d.Timer = 0; d.Open = true; }
        GD.Print("[TEST] checkpoints opened");
    }

    /// <summary>Plans a route to a Godot point over CB's waypoint network (doors it can't open are
    /// walls); off the network (the annex) it walks straight. False if there's no way.</summary>
    /// <summary>
    /// SCP-010's puppets (brain off, driven by the remote) walking to a point the way NPCs do (user 2026-12-13: "give
    /// the puppets better pathing"): along a waypoint route, opening doors their card opens, re-planning when the
    /// goal moves or they snag. Turns them along the route; false while held up (a door opening, a tesla gate).
    /// </summary>
    public bool PuppetWalk(Vector3 goal)
    {
        // stress test 2026-12-18: puppets re-planned nearly every tick - standing at their goal (an empty route asked for
        // a new one) or trailing a moving target (it moved 1.5 m) - 5400 route searches in 12 rooms, 18 fps. Arrived: no
        // search. A moving target: the route's last point follows it, a fresh search at most every 20 ticks
        ulong now = Engine.GetPhysicsFrames();
        if (_route.Count == 0 && new Vector2(goal.X - P.X, goal.Z - P.Z).Length() < 0.8f) { CurrSpeed = 0.016f; return true; }
        bool moved = _routeGoal.DistanceTo(goal) > 1.5f;
        // SCP-105 keeps re-planning as she always did: she works over long distances (user 2026-12-18)
        bool throttle = ScpTag != "105";
        if (throttle && moved && _route.Count > 0 && now - _puppetPlanAt < 20) { _route[^1] = goal; _routeGoal = goal; moved = false; }
        if (throttle && _route.Count == 0 && now - _puppetPlanAt < 20) { _route.Add(goal); _routeGoal = goal; }
        if (_route.Count == 0 || moved || --_puppetReplan <= 0)
        {
            _puppetReplan = 70; _puppetPlanAt = now;
            // the route search deferred (this tick's budget spent): keep the route it has rather than a straight line
            // through the walls (2026-12-17 playtest: SCP-105 pressed into a door frame on a straight line to her lead)
            bool deferred = _plansThisTick >= 12 && _planTick == Engine.GetPhysicsFrames();
            if (!PlanTo(goal) || _route.Count == 0)
            {
                if (deferred && _route.Count > 0) _puppetReplan = 5;
                else { _route.Clear(); _route.Add(goal); _routeGoal = goal; }
            }
        }
        CurrSpeed = 0.016f;   // Walk's snag check only counts time spent trying to move
        return Walk() > 0 || _route.Count == 0;
    }
    int _puppetReplan; ulong _puppetPlanAt;

    Vector3 _deadEndGoal; ulong _deadEndUntil;
    static readonly string[] NavByKeys = System.Enum.GetNames(typeof(Goal)).Select(g => "(nav by " + g + ")").ToArray();
    /// <summary>Spike-log key naming what this NPC was doing when it asked for a route.</summary>
    public string NavByKey => NavByKeys[(int)_goal];
    bool PlanTo(Vector3 goal)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("d.PlanTo");
        ulong tick = Engine.GetPhysicsFrames();
        if (tick != _planTick) { _planTick = tick; _plansThisTick = 0; }
        // a frame in which the whole population re-plans at once (their idle timers all expire together)
        // would spike the frame. The excess is deferred to the next frame and keeps its current route
        // rather than being handed a wall-ignoring straight line (that collided with a door within a
        // couple of frames and dropped the NPC straight back to Idle, so most Class-D never escaped).
        if (++_plansThisTick > 12) return false;
        if (Chamber is { } room) return PlanInside(room, goal);
        if (ToContain && Annex.Annex.Current is { } an && an.Modules.Find(m => m.Root != null && m.InsideLocal(m.L(P))) is { } cell && cell.InsideLocal(cell.L(goal)) && cell.RoomPath(cell.L(P), cell.L(goal), true) is { Count: > 0 } across && across[^1].DistanceTo(goal) < 1.8f) { _route.Clear(); _routeGoal = goal; _route.AddRange(across); return true; }   // both in the SCP's room: across its floor
        // the same goal came back as a route that ends where it stands (a shut door, a lockdown) a moment ago: don't
        // ask again every think (2026-12-16 playtest: ~290 route searches/s from NPCs re-planning dead ends)
        ulong nowTick = Engine.GetPhysicsFrames();
        if (nowTick < _deadEndUntil && goal.DistanceTo(_deadEndGoal) < 2)
        {
            if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Times["(nav deadend skips)"] = ScpcbD.Core.Prof.Times.GetValueOrDefault("(nav deadend skips)") + 1;
            return false;
        }
        if (_goal == Goal.Fetch) _fetchPlans++;
        _route.Clear();
        // a new trip (not a re-plan of the same one): a new roll of which ways look longer
        if (goal.DistanceTo(_routeGoal) > 6) RouteSeed = System.Random.Shared.Next();
        _routeGoal = goal;
        var path = Population.Route(this, P, goal);
        if (path == null) return false;
        // no headway: the route stops within a step of here while the goal is further off
        var endAt = path.Count > 0 ? path[^1] : P;
        if (new Vector2(endAt.X - P.X, endAt.Z - P.Z).Length() < 1.5f && new Vector2(goal.X - P.X, goal.Z - P.Z).Length() > 3f)
        { _deadEndGoal = goal; _deadEndUntil = nowTick + 70 * 3 + (ulong)System.Random.Shared.Next(70); }
        _route.AddRange(path);
        SkipPassed();
        if (_goal == Goal.Escape)
        {
            var bd = Population.LastBlock is { } bi ? Facility.DoorFor(bi) : null;
            if (bd != null && bd != _cutDoor && PopLog) GD.Print($"[CUT] {Name} escape cut by door #{bd.Data.Index} in {bd.Data.Room?.Template.Name} key={bd.Data.KeyCard} lock={bd.Locked} (myKey={KeyLevel})");
            _cutDoor = bd;
        }
        return _route.Count > 0;
    }

    /// <summary>A route starts from the path point nearest the body, often one it has just left: standing between that and
    /// the next, it's on its way already and goes on, not back (user 2026-12-22, room3servers2, points 7 m apart: SCP-105,
    /// re-planning every second, walked two metres on and two back for good).</summary>
    void SkipPassed()
    {
        while (_route.Count > 1)
        {
            var a = _route[0]; var ab = _route[1] - a; var ap = P - a;
            var flat = new Vector2(ab.X, ab.Z); float len2 = flat.LengthSquared();
            if (len2 < 0.04f) return;
            float t = new Vector2(ap.X, ap.Z).Dot(flat) / len2;
            if (t <= 0.02f || t > 1) return;
            var at = a + ab * t;
            if (new Vector2(P.X - at.X, P.Z - at.Z).Length() > 0.6f || Mathf.Abs(P.Y - at.Y) > 1.2f) return;
            _route.RemoveAt(0);
        }
    }

    CollisionShape3D? _bodyShape; SphereShape3D? _roundBody; CapsuleShape3D? _slimBody; bool _slim, _steep;
    /// <summary>In a passage a wide body (a Class-D's, a clerk's: 1.28 m across) doesn't fit, it goes as slim as a guard's,
    /// its feet and middle where they were (WaypointGraph.Tight).</summary>
    void SlimIn(bool tight)
    {
        // a slim body meets the edge of those stairs' 25 cm bottom step at 66 degrees
        if (tight != _steep) { _steep = tight; FloorMaxAngle = Mathf.DegToRad(tight ? 72 : 60); }
        if (tight == _slim || _bodyShape == null || _roundBody == null || _roundBody.Radius <= 0.41f) return;
        _slim = tight;
        _slimBody ??= new CapsuleShape3D { Radius = 0.4f, Height = _roundBody.Radius * 2 };
        _bodyShape.Shape = tight ? _slimBody : _roundBody;
    }

    /// <summary>Doors on the way that this NPC can't open block the route.</summary>
    public bool Passable(Sim.Map.DoorInstance d) => !d.Locked && d.Code == "" && d.KeyCard <= DoorLevel && d.Kind != 3 && !(NoKeyDoors && d.KeyCard != 0);
    /// <summary>Only plain button doors: no keycard reader, no hand scanner (SCP-022's walking dead, user 2026-12-11).</summary>
    /// <summary>An NPC's spoken line on screen, only when the player is near enough to hear it (user 2026-12-11).</summary>
    void Shout(string text, float ticks)
    {
        if (GlobalPosition.DistanceTo(PlayerPos) <= ShoutRange) Messages.Show(text, ticks);
    }
    public const float ShoutRange = 6f;   // only very close (user 2026-12-14)
    public bool NoKeyDoors;
}
