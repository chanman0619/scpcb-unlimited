using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Game.Events;

namespace ScpcbD.World.Npcs;

/// <summary>
/// What people know about the facility's SCPs, and what they do about them (user design 2026-12-10).
///
/// Knowledge (0..1 per SCP, KnowsAt = enough to counter it) grows the longer someone watches an SCP
/// and jumps when they see it kill. Scientists and guards start out knowing the SCPs contained in the
/// region they work in. Someone who knows an SCP uses its counter:
/// <list type="bullet">
/// <item>173: stare at it and back away; people watching it together take turns blinking.</item>
/// <item>096: never look at its face, walk away.</item>
/// <item>939: it hunts by sound: walk, keep quiet.</item>
/// <item>106: run early, through a tesla gate if there's one near, so the gate drives it off.</item>
/// <item>the rest: run early and keep their distance.</item>
/// </list>
/// Someone who doesn't know it freezes a moment staring at it (which sets 096 off and, briefly, holds
/// 173), then runs, loudly. A Class-D or scientist group whose leader doesn't know it splits up, each
/// running their own way; a group whose leader knows it stays together and does what the leader says.
/// </summary>
public partial class NpcHuman
{
    /// <summary>Saved: "173=0.62;106=0.1".</summary>
    public string ScpKnowledge = "";
    Dictionary<string, float>? _know;
    public const float KnowsAt = 0.5f;
    static bool LearnLog => System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--learnlog") >= 0 || PopLog;

    Dictionary<string, float> KnowMap
    {
        get
        {
            if (_know != null) return _know;
            _know = new();
            foreach (var p in ScpKnowledge.Split(';', System.StringSplitOptions.RemoveEmptyEntries))
                if (p.Split('=') is { Length: 2 } kv && float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) _know[kv[0]] = v;
            return _know;
        }
    }

    /// <summary>Test hook: replaces what it knows ("" = nothing; "173=1;106=1").</summary>
    public void SetKnowledge(string s) { ScpKnowledge = s; _know = null; _knowInit = true; _seenKinds.Clear(); }
    public string GoalText => _goal == Goal.Counter ? (_gawk > 0 ? "Gawk" : "Counter:" + _tactic) : _goal + (_tactic != Tactic.None ? ":" + _tactic : "");

    /// <summary>How the player would describe them in a message ("a Class-D", "a scientist", "a guard").</summary>
    public string Described => IsDead ? "the body" : Role switch
    {
        HumanRole.Scientist => "a researcher", HumanRole.Guard => "a guard", HumanRole.ClassD => "a Class-D",
        _ => Type == Kind.Guard ? "a guard" : "a Class-D",
    };

    /// <summary>Test hook: the SCP list is re-read now (it's cached for 2 s).</summary>
    public static void RefreshScps() => _scpCacheMs = 0;
    public float Know(string kind) => kind != "" && KnowMap.TryGetValue(kind, out var v) ? v : 0;
    public bool Knows(string kind) => Know(kind) >= KnowsAt;

    public void Learn(string kind, float amount, string why = "")
    {
        if (kind == "" || amount <= 0) return;
        float was = Know(kind), now = Mathf.Min(1, was + amount);
        if (now == was) return;
        KnowMap[kind] = now;
        ScpKnowledge = string.Join(";", KnowMap.Select(k => $"{k.Key}={k.Value.ToString("0.###", CultureInfo.InvariantCulture)}"));
        if (LearnLog && was < KnowsAt && now >= KnowsAt) GD.Print($"[LEARN] {Name} ({Role}) has learnt how to deal with SCP-{kind}{(why != "" ? " (" + why + ")" : "")}");
    }

    /// <summary>Which SCP a node is ("" for things there's nothing to learn about).</summary>
    public static string ScpKind(Node3D n) => n switch
    {
        Npc173 => "173", Npc106 => "106", Npc096 => "096", Npc049 => "049", NpcZombie => "049-2", Npc008 => "008", Npc939 => "939",
        Npc966 => "966",
        _ => ThreatFor(n) is { } t && KindOf(t) is var k && Rules.ContainsKey(k) ? k : "",   // the annex's (NpcHuman.Rules.cs)
    };

    /// <summary>Containment rooms and the SCP each holds (what the staff working near them know).</summary>
    public static string? ScpOfRoom(Sim.Map.RoomInstance r) => RoomScp.TryGetValue(r.Template.Name, out var k) ? k : AnnexScpOf(r) is { } a && Rules.ContainsKey(a) ? a : null;
    static readonly Dictionary<string, string> RoomScp = new(System.StringComparer.OrdinalIgnoreCase)
    {
        ["173"] = "173", ["room106"] = "106", ["coffin106"] = "106", ["lockroom096"] = "096", ["room2servers"] = "096",
        ["room049"] = "049", ["room3storage"] = "939", ["room966"] = "966", ["008"] = "008",
    };

    /// <summary>Starting knowledge when placed: staff know the SCPs of their own region (and LCZ staff,
    /// 173, contained near the start); everyone has heard something.</summary>
    void StartKnowledge()
    {
        if (Role == HumanRole.Guard) foreach (var k in Rules.Keys.Concat(new[] { "173", "106", "096", "049", "049-2", "939", "966", "008" })) if (!Knows(k)) Learn(k, KnowsAt + 0.1f - Know(k), "training");   // guards are drilled in all of them (user 2026-12-31)
        if (ScpKnowledge != "") return;
        if (Role is HumanRole.Scientist or HumanRole.Guard && PostRoom() is { } home)
        {
            foreach (var r in Population.ScpRoomsInRegion(home.Zone, home.Region))
                if (RoomScp.TryGetValue(r.Template.Name, out var k)) Learn(k, Role == HumanRole.Scientist ? 0.7f : 0.6f);
            foreach (var r in Population.AllRooms)
                if (r.Zone == home.Zone && r.Region == home.Region && AnnexScpOf(r) is { } ak && Rules.ContainsKey(ak)) Learn(ak, Role == HumanRole.Scientist ? 0.7f : 0.6f);
            if (home.Zone == 1) Learn("173", 0.6f); // CB zones: 1 = light containment
            if (home.Zone == 2 && Know("049") > 0) Learn("049-2", 0.6f);
        }
        if (LearnLog && ScpKnowledge != "") GD.Print($"[LEARN] {Name} ({Role}) starts knowing {ScpKnowledge}");
    }

    // ---------------------------------------------------------------- reacting

    enum Tactic { None, Stare, LookAway, Quiet, Lure, Flee, Still, Together, Avoid }
    static Tactic TacticFor(string kind) => kind switch { "173" => Tactic.Stare, "096" => Tactic.LookAway, "939" => Tactic.Quiet, "106" => Tactic.Lure, _ => RuleFor(kind)?.Tactic ?? Tactic.Flee };

    Tactic _tactic;
    Node3D? _counterScp;
    int _gawk;              // ticks left frozen staring at something new
    bool _panicked;         // ran in a panic (loud)
    float? _moveYaw;        // walking a different way than facing (backing off from 173)
    int _blinkHold;
    readonly HashSet<string> _seenKinds = new();

    /// <summary>Running in a panic, shouting: what SCP-939 hears.</summary>
    public bool Loud => !IsDead && ((_running && CurrSpeed > 0.02f && _tactic != Tactic.Quiet) || _panicked && _goal == Goal.Flee);

    /// <summary>Who's deciding what to do about this SCP: the group leader if it knows it (its
    /// people do as they're told), else this one if it knows it, else nobody (panic).</summary>
    NpcHuman? Orderer(string kind)
    {
        if (Group is { } g && Role != HumanRole.Guard && IsInstanceValid(g.Leader) && !g.Leader.Down && g.Leader.Knows(kind)) return g.Leader;
        return Knows(kind) ? this : null;
    }

    /// <summary>
    /// Called from Perceive for a killer SCP in sight (or one a guard knows is close). Learns from
    /// watching it and picks what to do. Returns true when it handled the reaction (a counter, a
    /// gawk or obeying the leader); false leaves the ordinary flight to the caller.
    /// </summary>
    /// <summary>For tests: what it's doing and whether it can see a point.</summary>
    public string GoalTactic => _goal.ToString() + (_goal == Goal.Counter ? "/" + _tactic : "");
    public bool ScpListed(Node3D n) => Scps().Contains(n);
    public bool CanSee(Vector3 at) => LineOfSight(P + Vector3.Up * 1.5f, at + Vector3.Up);

    bool ReactToScp(Node3D n, float d)
    {
        string kind = ScpKind(n);
        if (kind == "") return false;
        // guards near each other who weren't together yet: together at the sight of it
        if (kind == "173" && Role == HumanRole.Guard && Beat && !NoContain && !NoGroups && Group == null && CanStay && !Down
            && All.Where(h => h != this && IsInstanceValid(h) && h.Role == HumanRole.Guard && h.Beat && !h.Down && h.CanStay && SameBeat(h) && h.P.DistanceTo(P) < 8 && (h.Group == null || h.Group.Leader.Role == HumanRole.Guard && !h.Group.HasScientists && Guards(h.Group) < SquadMax)).MinBy(h => h.P.DistanceTo(P)) is { } mate)
        {
            if (mate.Group == null) { var ng = new NpcGroup { Role = HumanRole.Guard }; Groups.Add(ng); Join(mate, ng); }
            Join(this, mate.Group!); PickLeader(mate.Group!);
        }
        bool boxers = kind == "173" && Role == HumanRole.Guard && Beat && !NoContain && Group is { } bg && bg.Leader.Role == HumanRole.Guard && !bg.HasScientists && Guards(bg) >= 2;
        if (boxers) Fear = Mathf.Min(Fear, 60);   // a squad has come to box it
        if (kind == "173" && !boxers && Engine.GetPhysicsFrames() < _stareUntil) return false;   // gave up a standoff with it: just keep away
        bool first = _seenKinds.Add(kind);
        Learn(kind, first ? 0.08f : 0.004f, "watching it");
        var boss = Orderer(kind);
        if (boss != null)
        {
            var t = TacticFor(kind);
            if (boss == this)
            {
                StartCounter(t, n);
                // a leader who knows it gives orders: its people do the same instead of panicking
                if (Group is { } g && g.Leader == this && Role != HumanRole.Guard)
                    foreach (var m in g.Members)
                        if (m != this && !m.Down && m._goal != Goal.Counter) m.Obey(t, n);
            }
            else Obey(t, n);
            return true;
        }
        // nobody knows: the first sight freezes them a moment, staring (Act counts it down), then they run
        if (first && Role != HumanRole.Guard && d > 1.0f) { _gawk = 50 + System.Random.Shared.Next(60); _counterScp = n; _tactic = Tactic.None; SetGoal(Goal.Counter, 70 * 3); return true; }
        if (_goal == Goal.Counter && _gawk > 0) return true;
        // a group with nobody who knows what to do breaks up, everyone for themselves
        if (Group is { } pg && Role != HumanRole.Guard) PanicSplit(pg, kind);
        _panicked = true;
        if (System.Random.Shared.Next(4) == 0) Noise(P, 14); // shouting
        return false;
    }

    void Obey(Tactic t, Node3D n)
    {
        // moving tactics: keep with the leader (it's doing it); staring: stare too
        // luring: each goes through the gate on their own ahead of the leader, who stays back as the bait
        if (t is Tactic.Stare or Tactic.Lure or Tactic.Still or Tactic.Together) StartCounter(t, n);
        else { _tactic = t; _counterScp = n; _panicked = false; if (Group != null && _goal != Goal.Group) SetGoal(Goal.Group); _running = t is Tactic.Lure or Tactic.Flee; }
    }

    /// <summary>Test (--stareforce): they hold a stare on it.</summary>
    public void TestStare(Node3D n) { StartCounter(Tactic.Stare, n); BlinkTimer = Mathf.Min(BlinkTimer, 100); }
    void StartCounter(Tactic t, Node3D n)
    {
        bool fresh = _goal != Goal.Counter || _tactic != t;
        _tactic = t; _counterScp = n; _panicked = false; _gawk = 0;
        if (fresh)
        {
            SetGoal(Goal.Counter, 70 * 4);
            _running = t is Tactic.Lure or Tactic.Flee;
            if (PopLog || LearnLog) GD.Print($"[COUNTER] {Name} ({Role}{(IsGroupLeader ? ", leader" : Group != null ? ", member" : "")}) {t} against SCP-{ScpKind(n)} at {P.DistanceTo(n.GlobalPosition):0.0} m");
        }
        else _goalTimer = Mathf.Max(_goalTimer, 70 * 4);
    }

    static void PanicSplit(NpcGroup g, string kind)
    {
        if (LearnLog || GroupLog) GD.Print($"[PANIC] {g.Leader.Name}'s group ({g.Members.Count}) splits up at SCP-{kind}: nobody knows what to do");
        var members = g.Members.ToList();
        Disband(g);
        foreach (var m in members)
        {
            if (m.Down) continue;
            m._panicked = true;
            m._threat = m._threat == Vector3.Zero ? m.P : m._threat;
            m.Fear = Mathf.Max(m.Fear, m.FleeAt + 10);
            m.SetGoal(Goal.Flee, 70 * (5 + System.Random.Shared.Next(4)));
            m._splitBias = (float)System.Random.Shared.NextDouble() * 360;
        }
    }
    float _splitBias = -1;
    Vector3 _stareAnchor; int _stareStill; ulong _stareUntil;

    /// <summary>Someone besides this NPC has eyes on it (another starer facing it, or the player looking its way).</summary>
    bool OthersWatch173(Node3D scp)
    {
        var at = scp.GlobalPosition + Vector3.Up * 0.8f;
        foreach (var h in All)
        {
            if (h == this || !IsInstanceValid(h) || h.Down || h.EyesClosed || h._goal != Goal.Counter || h._tactic != Tactic.Stare || h._counterScp != scp) continue;
            if (h.P.DistanceTo(scp.GlobalPosition) < 20) return true;
        }
        var cam = Player?.Camera;
        if (cam != null && IsInstanceValid(cam) && cam.IsPositionInFrustum(at) && cam.GlobalPosition.DistanceTo(at) < 20
            && LineOfSight(cam.GlobalPosition, at)) return true;
        return false;
    }

    /// <summary>Goal.Counter: freezing at a new sight, or working the counter tactic.</summary>
    float ActCounter()
    {
        var n = _counterScp;
        if (n == null || !IsInstanceValid(n) || !n.Visible) { _gawk = 0; SetGoal(Goal.Idle); return 0; }
        var at = n.GlobalPosition;
        float d = P.DistanceTo(at);
        if (_gawk > 0)
        {
            // frozen: staring at it
            TurnTo(at, 4);
            if (--_gawk == 0) { _threat = at; _hasThreat = true; Fear = Mathf.Max(Fear, FleeAt + 8); _panicked = true; SetGoal(Goal.Flee, 70 * 6); }
            return 0;
        }
        if (_goalTimer > 0) _goalTimer--;
        if (_tactic == Tactic.Avoid && d > (RuleFor(ScpKind(n))?.Keep ?? 8) + 3) { _tactic = Tactic.None; SetGoal(Goal.Idle); _thinkTimer = 0; return 0; }
        bool sees = d < 26 && LineOfSight(P + Vector3.Up * 1.5f, at + Vector3.Up);
        if (sees) _goalTimer = Mathf.Max(_goalTimer, 70 * 3);
        if (_goalTimer <= 0 || d > 30) { _tactic = Tactic.None; SetGoal(Goal.Idle); _thinkTimer = 0; return 0; }
        _threat = at; _hasThreat = true;
        switch (_tactic)
        {
            case Tactic.Stare:
            {
                if (BoxIt(n, at, d, out float closer)) return closer;
                // eyes on it, backing slowly out of the room along a route away from it, and the door shut behind
                // them once through (user 2026-12-13: five people stood staring at it in a room; they only gave
                // way under 7 m). A follower backs after its leader.
                TurnTo(at, 2);
                _running = false;
                // stuck staring (user 2026-12-15: Class-D stood still facing 173 and a row of them blocked the hallway):
                // not 0.6 m further in 3 s, or nowhere left to back off to. Somebody else has eyes on it, or it's well off:
                // turn and walk away (they don't stare at it again for a while); alone and close, keep backing off.
                if (P.DistanceTo(_stareAnchor) > 0.6f) { _stareAnchor = P; _stareStill = 0; } else _stareStill++;
                if (_stareStill > 70 * 3 && (d > 7f || OthersWatch173(n)))
                {
                    if (PopLog) GD.Print($"[STARE] {Name} stuck staring at 173 ({d:0.0} m, others watching {OthersWatch173(n)}): walks away");
                    _stareUntil = Engine.GetPhysicsFrames() + 70 * 15; _stareStill = 0; _moveYaw = null; _tactic = Tactic.None;
                    _threat = at; _hasThreat = true; _panicked = false;
                    SetGoal(Goal.Flee, 70 * 6);
                    return 0;
                }
                if (Group is { } g && g.Leader != this && IsInstanceValid(g.Leader) && !g.Leader.Down && g.Leader._goal == Goal.Counter)
                {
                    if (P.DistanceTo(g.Leader.P) <= 1.6f) { _moveYaw = null; return 0; }
                    var lv = g.Leader.P - P; lv.Y = 0;
                    _moveYaw = Mathf.RadToDeg(Mathf.Atan2(-lv.X, -lv.Z));
                    return 0.008f;
                }
                // a way out: past it if need be (watched, it can't move), stepping around it where the way
                // runs through where it stands (it's often on a room's middle waypoint, every way out through it)
                if (_route.Count == 0 && FleeDue(140) && (FleeTarget(1.0f) ?? FleeTarget(0f)) is { } ft)
                { _route.Clear(); _route.AddRange(BendAround(ft, at, 1.3f)); _routeGoal = _route[^1]; }
                if (_route.Count == 0) { if (PopLog && Engine.GetPhysicsFrames() % 70 == 0) GD.Print($"[STARE] {Name} has no way out (FleeTarget null)"); _moveYaw = null; return 0; }
                float w = Walk();   // the walker opens doors on the way and marks them to close behind (CloseBehind)
                if (_route.Count > 0) { var dv = _route[0] - P; dv.Y = 0; if (dv.LengthSquared() > 1e-4f) _moveYaw = Mathf.RadToDeg(Mathf.Atan2(-dv.X, -dv.Z)); }
                TurnTo(at, 2);      // the walker turned it toward the way; eyes back on it
                return Mathf.Min(w, 0.008f);   // slowly (~1.1 m/s)
            }
            case Tactic.Still: return ActStill(at, d);
            case Tactic.Together: return ActTogether(at);
            case Tactic.LookAway:
            case Tactic.Quiet:
            case Tactic.Avoid:
            {
                _running = false;
                if (FleeDue(140)) { if (_tactic == Tactic.Avoid) FleeOrSlip(at, d); else if (FleeTarget() is { } ft) { _route.Clear(); _route.AddRange(ft); _routeGoal = ft[^1]; } }
                if (_route.Count == 0) return 0;
                float w = Walk();
                // never facing 096 (or SCP-023, SCP-080) while going: walk the route, head turned away
                if (_tactic == Tactic.LookAway && _route.Count > 0)
                {
                    var away = P - at; away.Y = 0;
                    var dir = _route[0] - P; dir.Y = 0;
                    if (dir.Normalized().Dot(-away.Normalized()) > 0.35f) { _moveYaw = Mathf.RadToDeg(Mathf.Atan2(-dir.X, -dir.Z)); TurnTo(P + away, 3); }
                    else _moveYaw = null;
                }
                return w;
            }
            case Tactic.Lure:
            {
                // keep well away; through a tesla gate if one's near (it drives 106 off as it follows)
                _running = Stamina > 10;
                bool bait = Group == null || IsGroupLeader;
                if (!bait && _luring)
                {
                    // a follower: through the gate first (timed, see TeslaClear), then wait clear of it
                    _running = false;
                    if (_route.Count == 0) { TurnTo(at, 6); return 0; }
                    return Walk();
                }
                if (FleeDue(210))
                {
                    // searched once (it was run twice); turned away by the frame's route budget, nothing changes this time
                    int denied = Population.BudgetDenied;
                    var tl = TeslaLure(at);
                    var r = tl ?? FleeTarget();
                    if (Population.BudgetDenied == denied || r != null) _luring = tl != null;
                    if (r != null) { _route.Clear(); _route.AddRange(r); _routeGoal = r[^1]; }
                }
                if (_luring)
                {
                    // bait: it must follow, so wait while it's still coming up out of the floor or has
                    // fallen behind, and keep just ahead of it (4-9 m) the rest of the way
                    float d2 = new Vector2(P.X - at.X, P.Z - at.Z).Length();
                    bool rising = n is Npc106 r106 && r106.State > -10;
                    if (d2 > 4 && (rising || d2 > 9) && _tesla == null) { TurnTo(at, 6); _running = false; return 0; }
                    _running = d2 < 5.5f && Stamina > 10;
                }
                return Walk();
            }
            default:
                _running = Stamina > 10;
                if (FleeDue(140)) FleeOrSlip(at, d);
                return Walk();
        }
    }

    /// <summary>The route with any point within <paramref name="r"/> of <paramref name="at"/> pushed out to
    /// that distance, sideways to the way it's going, on the side with more room; a leg passing close
    /// gets a point inserted beside it.</summary>
    List<Vector3> BendAround(List<Vector3> route, Vector3 at, float r)
    {
        var o = new List<Vector3>(route.Count + 2);
        var prev = P;
        var a2 = new Vector2(at.X, at.Z);
        foreach (var pt in route)
        {
            var ab = new Vector2(pt.X - prev.X, pt.Z - prev.Z);
            float len2 = ab.LengthSquared();
            float t = len2 > 1e-4f ? Mathf.Clamp((a2 - new Vector2(prev.X, prev.Z)).Dot(ab) / len2, 0, 1) : 1;
            var near = new Vector2(prev.X, prev.Z) + ab * t;
            if (near.DistanceTo(a2) < r && len2 > 1e-4f)
            {
                var fw = ab.Normalized(); var side = new Vector2(-fw.Y, fw.X);
                var off = near - a2; if (off.LengthSquared() > 1e-4f && off.Dot(side) < 0) side = -side;
                // the side with more room
                float Room(Vector2 sd) { var from = at + Vector3.Up * 0.8f; var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(from, from + new Vector3(sd.X, 0, sd.Y) * (r + 0.6f), 1u)); return hit.Count == 0 ? r + 0.6f : ((Vector3)hit["position"] - from).Length(); }
                float here = Room(side), there = Room(-side);
                if (there > here + 0.2f) { side = -side; here = there; }
                var p2 = a2 + side * Mathf.Min(r, here - 0.4f);
                o.Add(new Vector3(p2.X, Mathf.Lerp(prev.Y, pt.Y, t), p2.Y));
                if (t > 0.98f && pt.DistanceTo(at) < r) { prev = pt; continue; }   // the point itself was on it: replaced
            }
            o.Add(pt);
            prev = pt;
        }
        return o;
    }

    /// <summary>A route out through a tesla gate within reach whose far side is away from the SCP.</summary>
    List<Vector3>? TeslaLure(Vector3 scp)
    {
        foreach (var t in EventSystem.TeslaGates.OrderBy(t => t.Centre.DistanceTo(P)))
        {
            if (t.Centre.DistanceTo(P) > 36 || Mathf.Abs(t.Centre.Y - P.Y) > 3) break;
            // the side of the gate further from the SCP
            var a = t.Centre + t.Along * 5; var b = t.Centre - t.Along * 5;
            var far = a.DistanceTo(scp) > b.DistanceTo(scp) ? a : b;
            if (far.DistanceTo(scp) < P.DistanceTo(scp)) continue;
            if (Population.Route(this, P, far) is { Count: > 0 } r && KeepsClear(r, scp, 3.5f))
            {
                if (LearnLog && _tesLog != t) { _tesLog = t; GD.Print($"[LURE] {Name} leads SCP-106 through the tesla gate at {t.Centre.ToString("0")}"); }
                return r;
            }
        }
        return null;
    }
    EventSystem.TeslaGate? _tesLog;
    bool _luring;

    /// <summary>A route whose legs never pass within the given distance of a point (beyond where they start).</summary>
    bool KeepsClear(List<Vector3> r, Vector3 threat, float keep)
    {
        keep = Mathf.Min(keep, new Vector2(P.X - threat.X, P.Z - threat.Z).Length() - 0.5f);
        var prev = P;
        foreach (var pt in r)
        {
            var ab = new Vector2(pt.X - prev.X, pt.Z - prev.Z); var ah = new Vector2(threat.X - prev.X, threat.Z - prev.Z);
            float t = ab.LengthSquared() > 1e-4f ? Mathf.Clamp(ah.Dot(ab) / ab.LengthSquared(), 0, 1) : 0;
            if ((new Vector2(prev.X, prev.Z) + ab * t).DistanceTo(new Vector2(threat.X, threat.Z)) < keep) return false;
            prev = pt;
        }
        return true;
    }

    // ---------------------------------------------------------------- 173 and 096 checks

    static ulong _watchFrame; static readonly Dictionary<Node3D, bool> _watched = new();

    /// <summary>Someone (an NPC with eyes open, facing it, with a clear view) is looking at it: 173 can't move.</summary>
    public static bool Watching(Node3D scp)
    {
        ulong f = Engine.GetPhysicsFrames();
        if (f != _watchFrame) { _watchFrame = f; _watched.Clear(); }
        if (_watched.TryGetValue(scp, out var w)) return w;
        w = false;
        var at = scp.GlobalPosition + Vector3.Up * 0.8f;
        foreach (var h in All)
        {
            if (!IsInstanceValid(h) || h.Down || h.EyesClosed || !ScpcbD.World.VisualStreamer.VisibleInTree(h)) continue;
            var to = at - (h.At + Vector3.Up * 1.5f);
            float d = to.Length();
            if (d > 20 || d < 0.01f) continue;
            if (h.Forward3().Dot(new Vector3(to.X, 0, to.Z).Normalized()) < 0.55f) continue;
            if (!h.LineOfSight(h.P + Vector3.Up * 1.5f, at)) continue;
            w = true; break;
        }
        _watched[scp] = w;
        return w;
    }

    /// <summary>A staring NPC holds a blink while it's the only one with eyes on 173 (up to 3 s).</summary>
    bool HoldBlink()
    {
        if (_goal != Goal.Counter || _tactic != Tactic.Stare || _counterScp == null || _blinkHold > 210) { _blinkHold = 0; return false; }
        foreach (var h in All)
            if (h != this && !h.Down && !h.EyesClosed && h._goal == Goal.Counter && h._tactic == Tactic.Stare && h._counterScp == _counterScp) { _blinkHold = 0; return false; }
        _blinkHold++;
        return true;
    }

    /// <summary>An NPC who can see 096's face (facing it, eyes open, clear view, inside its reach): the one it goes for.</summary>
    public static NpcHuman? SeesFaceOf(Node3D scp, Vector3 face, float range = 16)
    {
        var at = scp.GlobalPosition + Vector3.Up * 1.4f;
        face.Y = 0; face = face.Normalized();
        foreach (var h in All)
        {
            if (!IsInstanceValid(h) || h.Down || h.EyesClosed || !h.Autonomous) continue;
            var to = at - (h.At + Vector3.Up * 1.5f);
            float d = to.Length();
            if (d > range || d < 0.01f) continue;
            var flat = new Vector3(to.X, 0, to.Z).Normalized();
            if (h.Forward3().Dot(flat) < 0.75f) continue;       // looking at it
            if (face.Dot(-flat) < 0.2f) continue;               // its face toward them
            if (!h.LineOfSight(h.P + Vector3.Up * 1.5f, at)) continue;
            return h;
        }
        return null;
    }

    /// <summary>Killed by an SCP: whoever saw it learns what it does (and is terrified).</summary>
    public static void WitnessKill(NpcHuman victim, Node3D scp)
    {
        string kind = ScpKind(scp);
        foreach (var h in All)
        {
            if (h == victim || !IsInstanceValid(h) || h.Down || !h.Autonomous) continue;
            float d = h.P.DistanceTo(victim.P);
            if (d > 22 || !h.LineOfSight(h.P + Vector3.Up * 1.5f, victim.P + Vector3.Up)) continue;
            h.Fear = Mathf.Min(100, h.Fear + 40);
            h.Learn(kind, 0.3f, $"saw it kill {(victim is NpcHuman vh ? vh.DisplayName : victim.Name.ToString())}");
            h._threat = scp.GlobalPosition; h._hasThreat = true; h._thinkTimer = 0;
        }
    }
}
