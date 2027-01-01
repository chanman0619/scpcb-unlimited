using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using ScpcbD.Game.Events;
using RoomInstance = ScpcbD.Sim.Map.RoomInstance;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Guards who use their heads (user 2026-12-31: "guards are still too dumb ... react to sights and sounds more", "patrol and join groups just like
/// ntf", "only stand guard at an scp room if they are spawned in there", "patroling the zone they spawned in to attempt to recontain hostile scps",
/// "aware of what it takes to recontain"). Those posted in an SCP's room (<see cref="Chamber"/>) keep to it; every other one
/// <list type="bullet">
/// <item>walks the zone they spawned in, room after room, the one not looked into for longest first; alone, they go and find a squad;</item>
/// <item>goes to see about a noise, a body, a fleeing researcher, or where they lost sight of the player - and looks round there - unless it's
/// a noise that place always makes;</item>
/// <item>calls out what they see: the squad turns on it, others near by come;</item>
/// <item>in a squad of two or more, puts back an SCP one of them has run into, at that SCP's own controls
/// (<see cref="AnnexModule.Recontain"/>; SCP-173 boxed and walked home, SCP-106 by the femur breaker).</item>
/// </list>
/// </summary>
public partial class NpcHuman
{
    static readonly bool GuardLog = PopLog || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--guardlog") >= 0;
    static ulong Now => ScpcbD.Core.Tick.Frame;
    bool Beat => Role == HumanRole.Guard && Autonomous && Chamber == null && !NoGroup && !Peaceful && !InParty && !Down && !WearsScp;
    /// <summary>The SCPs about that would hurt somebody, as the people see them.</summary>
    public static IEnumerable<Node3D> Hostiles() => All.Find(h => IsInstanceValid(h) && !h.ScpProof && h.IsInsideTree())?.Scps() ?? AnnexThreats.Where(t => t.IsActive).Select(t => t.Node);
    bool SameBeat(NpcHuman o) => o.PostZone == PostZone && o.PostRegion == PostRegion;
    public const int SquadMax = 6;
    static int Guards(NpcGroup g) => g.Members.Count(m => m.Role == HumanRole.Guard);
    /// <summary>A new game.</summary>
    public static void ResetGuards() { Sights.Clear(); Found.Clear(); Habits.Clear(); _visited.Clear(); Noises.Clear(); }

    // ---------------------------------------------------------------- something to look into

    Vector3? _lead; ulong _leadUntil; bool _leadGo, _leadRun; int _leadRooms; ulong _noiseMs, _askNext;
    static readonly HashSet<ulong> Found = new();
    /// <summary>Places that were looked into and nothing was wrong: a generator, a clock. Not again for three minutes.</summary>
    static readonly List<(Vector3 at, ulong until)> Habits = new();
    static bool UsedTo(Vector3 at) { Habits.RemoveAll(h => h.until < Now); return Habits.Exists(h => h.at.DistanceTo(at) < 6); }

    /// <summary>Something worth a look at <paramref name="at"/>. A follower tells its leader. <paramref name="rooms"/>: how many rooms round it to search as well.</summary>
    void GiveLead(Vector3 at, bool run, int rooms, string why)
    {
        if (Population.RoomAt(at)?.Template.Name.Contains("tesla") == true) return;   // a tesla gate going off, or what it did to somebody: nobody walks back into it for a look
        if (!Beat) return;
        if (Group is { } g && g.Leader != this) { if (IsInstanceValid(g.Leader) && g.Leader.Role == HumanRole.Guard) g.Leader.GiveLead(at, run, rooms, why); return; }
        if (OnEscort || _job is { Contain: true } || _goal is Goal.Shoot or Goal.Fight or Goal.Flee or Goal.Counter) return;
        float d = P.DistanceTo(at); if (d < 2.5f || d > 55 || Mathf.Abs(at.Y - P.Y) > 4) return;
        if (Population.RoomAt(at) is { } r && RemembersDanger(r)) return;
        if (_lead is { } old && _leadUntil > Now && (old.DistanceTo(at) < 6 || _leadRun && !run)) { _leadUntil = System.Math.Max(_leadUntil, Now + 70 * 15); return; }
        _lead = at; _leadGo = false; _leadRun = run; _leadRooms = rooms; _leadUntil = Now + 70 * 60; _thinkTimer = Mathf.Min(_thinkTimer, 3);
        if (GuardLog) GD.Print($"[GUARD] {Name}: {why} {d:0} m off, goes to look");
        if (!NoBarks && System.Random.Shared.Next(3) == 0) Bark($"SFX\\Character\\MTF\\Searching{1 + System.Random.Shared.Next(6)}.ogg");
    }
    static readonly bool NoBarks = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nobarks") >= 0;
    void DropLead() { if (_lead is { } at) Habits.Add((at, Now + 70 * 180)); _lead = null; _leadGo = false; }

    /// <summary>On the way to it, or looking round where it was.</summary>
    bool FollowLead()
    {
        if (_lead is not { } at) return false;
        if (Now > _leadUntil || Population.RoomAt(at) is { } r && RemembersDanger(r)) { DropLead(); return false; }
        if (!_leadGo)
        {
            SetGoal(Goal.Wander);
            if (!PlanTo(at) || _route.Count == 0) { DropLead(); SetGoal(Goal.Hold, 70 * 3); return false; }
            _leadGo = true; _running = _leadRun && Stamina > 15; return true;
        }
        if (_goal == Goal.Wander && _route.Count > 0) { _running = _leadRun && Stamina > 15; return true; }
        if (_goal != Goal.Hold) { SetGoal(Goal.Hold, 70 * (3 + System.Random.Shared.Next(3))); return true; }
        if (_goalTimer > 0) return true;
        if (_leadRooms-- > 0 && Population.RoomAt(P) is { } here)
        {
            var next = here.Adjacent.Where(a => a != null && !Population.IsScpRoom(a) && !RemembersDanger(a)).OrderBy(_ => System.Random.Shared.Next()).FirstOrDefault();
            if (next != null && Population.ReachableRooms(this).TryGetValue(next, out var v)) { SetGoal(Goal.Wander); if (PlanTo(v.at) && _route.Count > 0) return true; }
        }
        if (GuardLog) GD.Print($"[GUARD] {Name}: nothing here, back to the round");
        DropLead(); SetGoal(Goal.Hold, 70 * 2); return false;
    }

    /// <summary>From Perceive: what a guard makes of what it hears and sees, beyond threats and targets.</summary>
    void Notice()
    {
        if (!Beat) return;
        // noises since the last look: shots, blows, screams, things breaking
        ulong ms = Time.GetTicksMsec(), from = System.Math.Max(_noiseMs, ms > 1500 ? ms - 1500 : 0); _noiseMs = ms; (Vector3 at, float loud)? best = null;
        foreach (var (at, loud, t, _) in Noises) if (t > from && P.DistanceTo(at) is var d && d < loud && d > 2.5f && (best is not { } b || d < P.DistanceTo(b.at))) best = (at, loud);
        if (best is { } n && !UsedTo(n.at))
        {
            _heardAt = n.at; _heardT = 120;
            // a colleague shooting: to what it's shooting at
            var pal = n.loud >= 28 ? All.Find(h => h != this && IsInstanceValid(h) && h.Role == HumanRole.Guard && h._goal == Goal.Shoot && h.P.DistanceTo(n.at) < 2) : null;
            if (pal != null) GiveLead(pal._targetPlayer ? pal.PlayerPos : IsInstanceValid(pal._targetNpc) ? pal._targetNpc!.P : n.at, true, 1, "gunfire, a guard's");
            else GiveLead(n.at, n.loud >= 20, 1, $"a noise ({n.loud:0} m)");
        }
        foreach (var h in _seen)
        {
            if (h.IsDead) { if (P.DistanceTo(h.P) > 3 ? !Found.Contains(h.GetInstanceId()) : Found.Add(h.GetInstanceId())) GiveLead(h.P, false, 2, "a body"); }
            else if (h.Role == HumanRole.Scientist && h._goal == Goal.Flee && h._hasThreat && Now > _askNext) { _askNext = Now + 70 * 20; GiveLead(h._threat, true, 1, $"{h.DisplayName} running from something"); }
        }
    }

    // ---------------------------------------------------------------- the player, seen and lost

    Vector3 _lastKnown, _lastHeading; int _lostT;
    /// <summary>The player in sight: the squad turns on them, and guards within earshot come.</summary>
    void CallOut()
    {
        _lastKnown = PlayerPos; _lostT = 0; if (!Beat) return;
        foreach (var h in All)
        {
            if (h == this || !IsInstanceValid(h) || !h.Beat || h.Player != Player || h._goal is Goal.Shoot or Goal.Fight or Goal.Flee or Goal.Counter) continue;
            if (h.Group != null && h.Group == Group && P.DistanceTo(h.P) < 25) { h._targetNpc = null; h._targetPlayer = true; h._lastKnown = PlayerPos; h._lostT = 0; h.SetGoal(Goal.Shoot); }
            else if (P.DistanceTo(h.P) < 35) h.GiveLead(PlayerPos, true, 2, "a call for help");
        }
        if (GuardLog) GD.Print($"[GUARD] {Name} calls out the player");
    }

    /// <summary>Shooting at a player who's out of sight: they go where they last saw them, not where they are. True when they've lost them.</summary>
    bool Chasing(bool sees, ref Vector3 at)
    {
        if (!_targetPlayer || !Beat) return false;
        if (sees) { if (PlayerPos.DistanceTo(_lastKnown) > 0.05f) _lastHeading = (PlayerPos - _lastKnown).Normalized(); _lastKnown = PlayerPos; _lostT = 0; return false; }
        if (++_lostT < 70) { _lastKnown = PlayerPos; return false; }   // (round the corner they just took)
        at = _lastKnown + Vector3.Up * 1.2f;
        if (_lostT < 70 * 20 && new Vector2(P.X - _lastKnown.X, P.Z - _lastKnown.Z).Length() > 1.5f) return false;
        if (GuardLog) GD.Print($"[GUARD] {Name} lost the player after {_lostT / 70} s");
        _targetPlayer = false; _targetNpc = null; _burst = 0; SetGoal(Goal.Hold, 70);
        Bark($"SFX\\Character\\MTF\\TargetLost{1 + System.Random.Shared.Next(3)}.ogg");
        var on = _lastKnown + _lastHeading * 8; GiveLead(Population.RoomAt(on) != null ? on : _lastKnown, true, 3, "lost the player,");
        return true;
    }

    // ---------------------------------------------------------------- the round

    static readonly Dictionary<RoomInstance, ulong> _visited = new(); ulong _seekNext; int _homeTries;

    /// <summary>Nothing to shoot, run from, look into or put back: on with the round.</summary>
    void GuardRound()
    {
        if (_goal is Goal.Wander or Goal.Return && _route.Count > 0) return;
        var here = Population.RoomAt(P); if (here != null) _visited[here] = Now;
        if (_goal is not (Goal.Hold or Goal.Idle)) { SetGoal(Goal.Hold, 70 * (3 + System.Random.Shared.Next(5))); return; }   // there: a look round
        if (_goalTimer > 0) return;
        if (NoPatrol) { SetGoal(Goal.Hold, 70 * 30); return; }
        // out of their own zone (from taking people to a gate, a chase): back to it
        if (here != null && !OnPost(here))
        {
            SetGoal(Goal.Return);
            if (_homeTries < 4 && PlanTo(Home) && _route.Count > 0) { _homeTries++; return; }
            if (_homeTries++ >= 4) { HomeX = P.X; HomeY = P.Y; HomeZ = P.Z; _postZone = -1; _knownScpRooms = null; _homeTries = 0; if (GuardLog) GD.Print($"[GUARD] {Name} can't get back: this is their zone now"); }
            SetGoal(Goal.Hold, 70 * 15); return;
        }
        _homeTries = 0;
        // on their own: to the nearest of their zone they could go with
        if (Group == null && !NoGroups && Now > _seekNext)
        {
            _seekNext = Now + 70 * 30;
            var mate = All.Where(h => h != this && IsInstanceValid(h) && h.Beat && h.CanJoin && SameBeat(h) && Mathf.Abs(h.P.Y - P.Y) < 4 && P.DistanceTo(h.P) < 90 && (h.Group == null || !h.Group.HasScientists && Guards(h.Group) < SquadMax)).MinBy(h => P.DistanceTo(h.P));
            if (mate != null) { SetGoal(Goal.Wander); if (PlanTo(mate.P) && _route.Count > 0) { if (GuardLog) GD.Print($"[GUARD] {Name} goes to join {mate.Name}, {P.DistanceTo(mate.P):0} m"); return; } }
        }
        var picks = Population.ReachableRooms(this).Where(kv => kv.Key != here && OnPost(kv.Key) && !Population.IsScpRoom(kv.Key) && !RemembersDanger(kv.Key) && kv.Value.cost > 2).OrderBy(kv => kv.Value.cost).Take(14).ToList();
        if (picks.Count > 0)
        {
            var (room, (at, _)) = picks.OrderBy(kv => _visited.GetValueOrDefault(kv.Key)).ThenBy(_ => System.Random.Shared.Next()).First();
            SetGoal(Goal.Wander); _visited[room] = Now;
            if (PlanTo(at) && _route.Count > 0) { if (PopLog) GD.Print($"[PATROL] {Name} -> {room.Template.Name} (squad of {(Group == null ? 1 : Guards(Group))})"); return; }
        }
        SetGoal(Goal.Hold, 70 * 12);
    }

    // ---------------------------------------------------------------- putting SCPs back

    sealed class Sight { public string Kind = ""; public Vector3 Where; public ulong At, Rest; public int Zone, Region, Tries; public NpcHuman? By; public bool Alarm; public ulong Since; }
    static readonly Dictionary<string, Sight> Sights = new();
    static readonly bool NoContain = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nocontain") >= 0;
    float _containCd;

    /// <summary>A guard has seen this one on the loose: for ten minutes the squads of the zone mean to put it back.</summary>
    void Report(Node3D n)
    {
        if (!Beat || NoContain) return;
        string kind = ScpKind(n); if (kind == "" && ThreatFor(n) is { } t) kind = KindOf(t); if (kind == "") return;
        if (!Sights.TryGetValue(kind, out var s)) { Sights[kind] = s = new Sight { Kind = kind, Rest = Now + 70 * 6 }; if (GuardLog) GD.Print($"[CONTAIN] {Name} has seen SCP-{kind} loose"); }
        else if (Now - s.At > 70 * 60) s.Tries = 0;
        s.At = Now; s.Zone = PostZone; s.Region = PostRegion; s.Where = n.GlobalPosition;
    }

    /// <summary>A containment alarm (SCP-037's): every guard in that zone hears of it, seen or not, and one is enough to go. False: it's being seen to.</summary>
    public static void Alarm(string kind, RoomInstance room, Vector3 where)
    {
        if (NoContain) return;
        if (!Sights.TryGetValue(kind, out var s)) { Sights[kind] = s = new Sight { Kind = kind, Alarm = true }; if (GuardLog) GD.Print($"[CONTAIN] alarm: SCP-{kind}"); }
        if (!s.Alarm || Now - s.At > 70 * 30) s.Since = Now;
        s.Alarm = true; s.At = Now; s.Zone = room.Zone; s.Region = room.Region; s.Where = where;
    }
    /// <summary>A researcher who could work the controls themselves: when a zone has no guard to spare (light containment often has none but those
    /// posted in the chambers) somebody has to.</summary>
    bool Hand => Role == HumanRole.Scientist && Autonomous && Chamber == null && !NoGroup && !Peaceful && !InParty && !Down && !Surrendered && !Detained && !WearsScp && DisplayName?.StartsWith("SCP-") != true;
    /// <summary>Who an alarm in this zone is for, by how long it has gone unanswered: its guards at once, its researchers after ten seconds, anybody after twenty.</summary>
    static bool Called(NpcHuman h, Sight s) => h.PostZone == s.Zone ? h.Beat || h.Hand && Now - s.Since > 70 * 10 : (h.Beat || h.Hand) && Now - s.Since > 70 * 20;
    /// <summary>Off to see to an alarm: the nearest of those who could go (a leader for the squad), on their own if need be.</summary>
    bool AnswerAlarm()
    {
        if (Group is { } g && g.Leader != this || OnEscort) return false;
        foreach (var s in Sights.Values)
        {
            if (!s.Alarm || !Called(this, s) || Now < s.Rest || Now - s.At > 70 * 20 || s.By is { } by && IsInstanceValid(by) && by != this && !by.Down && !by.IsDead && by._job is { Contain: true } && !(by.P.DistanceTo(s.Where) is var far && far > 120 && P.DistanceTo(s.Where) < far / 2)) continue;   // (one much nearer goes as well)
            bool Free(NpcHuman h) => Called(h, s) && !h.OnEscort && (h.Group == null || h.Group.Leader == h) && h._job == null && h._goal is not (Goal.Shoot or Goal.Fight or Goal.Flee or Goal.Counter);
            // (one who found no way there leaves it to the next)
            float d = P.DistanceTo(s.Where); if (_alarmNo > Now || d > 220) continue;   // (from further off nobody gets there in time)
            // the nearest first; but not waiting for ever on one who is busy with something after all
            if (All.Count(h => h != this && IsInstanceValid(h) && !h.IsDead && h._alarmNo <= Now && Free(h) && h.P.DistanceTo(s.Where) < d) > (int)((Now - s.Since) / (70 * 4))) continue;
            if (Population.NearestNav(s.Where, _ => true) is not { } at || !PlanTo(at) || _route.Count == 0) { _alarmNo = Now + 70 * 60; if (GuardLog) GD.Print($"[CONTAIN] {Name}: no way to SCP-{s.Kind}, {d:0} m off"); continue; }
            if (Annex.Annex.Current?.Modules.Find(m => m.Number == s.Kind && m.Root != null)?.Recontain(this) is not { } job) continue;
            s.By = this; s.Tries++;
            job.End = (h, done) => { if (s.By == h) s.By = null; s.Rest = Now + 70 * 5; if (!done) h._alarmNo = Now + 70 * 60; if (GuardLog) GD.Print($"[CONTAIN] {h.Name} {(done ? "did what it takes for" : "broke off")} SCP-{s.Kind}"); };
            DropLead(); if (GuardLog) GD.Print($"[CONTAIN] {Name} answers the alarm for SCP-{s.Kind}, {d:0} m off");
            StartStationJob(job); return true;
        }
        return false;
    }
    ulong _alarmNo;
    /// <summary>Test: what the guards of a zone are at, for an alarm nobody answers.</summary>
    public static string AlarmCheck(int zone, Vector3 to) => string.Join("\n", All.Where(h => IsInstanceValid(h) && h.Role is HumanRole.Guard or HumanRole.Scientist && !h.IsDead && h.PostZone == zone && h.Chamber == null).OrderBy(h => h.P.DistanceTo(to)).Select(h => $"   {h.Name} {h.P.DistanceTo(to):0} m {h.Role} hand {h.Hand} post {h.PostRegion} here {Population.RoomAt(h.P)?.Zone} beat {h.Beat} chamber {h.Chamber != null} nogroup {h.NoGroup} peaceful {h.Peaceful} escort {h.OnEscort} follower {h.Group is { } g && g.Leader != h} leader {h.Group?.Leader.Role} goal {h._goal} job {h._job?.Name} no {(h._alarmNo > Now ? "way" : "-")}"));

    /// <summary>A job for this squad: one of theirs loose, nobody on it yet, and something that can be done about it.</summary>
    bool DecideContain()
    {
        if (_job is { Contain: true }) { if (_goal != Goal.Station) SetGoal(Goal.Station); return true; }   // ducked away from something on the way: on with it
        if (!Beat && !Hand || NoContain || Sights.Count == 0 || (_containCd -= 10) > 0) return false; _containCd = 70 * 2;
        if (AnswerAlarm()) return true;
        if (!Beat) return false;
        if (Group is not { } g || g.Leader != this || g.Members.Count(m => m.Role == HumanRole.Guard && !m.Down && m.P.DistanceTo(P) < 14) < 2) { _seekNext = System.Math.Min(_seekNext, Now); return false; }
        foreach (var s in Sights.Values.ToList())
        {
            if (s.Alarm) { if (Now - s.At > 70 * 60) Sights.Remove(s.Kind); continue; }
            if (Now - s.At > 70 * 600) { Sights.Remove(s.Kind); continue; }
            if (s.Zone != PostZone || s.Region != PostRegion || Now < s.Rest || s.Tries >= 6 || s.By is { } by && IsInstanceValid(by) && by != this && !by.Down && !by.IsDead && by._job is { Contain: true }) continue;
            if (s.Kind is not ("173" or "106") && Annex.Annex.Current?.Modules.Find(m => m.Number == s.Kind) is { AtLarge: false }) { Sights.Remove(s.Kind); continue; }
            s.Rest = Now + 70 * 15;
            var job = s.Kind == "106" ? EventSystem.Current?.Femur(this) : s.Kind == "173" ? Hunt173(s) : Annex.Annex.Current?.Modules.Find(m => m.Number == s.Kind && m.Root != null)?.Recontain(this);
            if (job == null) continue;
            s.By = this; s.Tries++;
            job.End = (h, done) => { s.By = null; s.Rest = Now + 70 * (ulong)(done ? 60 : 12); if (GuardLog) GD.Print($"[CONTAIN] {h.Name}'s squad {(done ? "did what it takes for" : "broke off")} SCP-{s.Kind}"); };
            DropLead(); if (GuardLog) GD.Print($"[CONTAIN] {Name}'s squad of {Guards(g)} goes to put SCP-{s.Kind} back ({job.Steps.Count} steps, try {s.Tries})");
            StartStationJob(job); return true;
        }
        return false;
    }

    /// <summary>SCP-173 is put back by boxing it: back to where it was last seen, all eyes open (then BoxIt).</summary>
    StationJob? Hunt173(Sight s)
    {
        if (EventSystem.Current?.Scp173 is not { Idle: < 2 } || Population.NearestNav(s.Where, _ => true) is not { } at) return null;
        return new StationJob { Name = "look for 173", Contain = true }.Step(at, 70 * 4, null);
    }

    /// <summary>It, and the squad round it, have come for this one: they don't run from it.</summary>
    bool StandsTo(Node3D n)
    {
        if (Role != HumanRole.Guard) return false;
        var j = _job ?? (Group is { } g && IsInstanceValid(g.Leader) && g.Leader != this && P.DistanceTo(g.Leader.P) < 14 ? g.Leader._job : null);
        return j is { Contain: true } && (j.Foe == n || j.Foes?.Invoke(n) == true);
    }

    /// <summary>The containment job they're on, or their squad's leader is.</summary>
    StationJob? SquadJob => Role != HumanRole.Guard ? null : _job is { Contain: true } j ? j : Group is { } g && g.Leader != this && IsInstanceValid(g.Leader) && g.Leader._job is { Contain: true } l && P.DistanceTo(g.Leader.P) < 25 ? l : null;

    public bool ToContain => SquadJob != null;
    SpotLight3D? _beam;
    /// <summary>Torches out while the squad is on a job that calls for them.</summary>
    void Beam()
    {
        bool on = SquadJob is { Torches: true } && !Down;
        if (_beam == null) { if (!on) return; _beam = new SpotLight3D { Position = new Vector3(0.2f, 1.2f, -0.3f), SpotRange = 12, SpotAngle = 26, LightEnergy = 2.5f, LightColor = new Color(1f, 0.97f, 0.9f), DistanceFadeEnabled = true, DistanceFadeBegin = 20, DistanceFadeLength = 5 }; AddChild(_beam); }
        if (_beam.Visible != on) _beam.Visible = on;
    }
    /// <summary>How many of a squad sent for this SCP have it in front of them (covering fire, or torches on SCP-017).</summary>
    public static int Covering(string kind, Vector3 at)
    {
        int n = 0; foreach (var h in All) if (h.Role == HumanRole.Guard && !h.IsDead && !h.Down && h.P.DistanceSquaredTo(at) < 196 && h.SquadJob is { } j && j.Name == "contain " + kind && h.LineOfSight(h.P + Vector3.Up * 1.4f, at + Vector3.Up * 0.3f)) n++;
        return n;
    }

    /// <summary>The one they have come to put back: they know what it does and go on to its room past it, and only dodge it when it's
    /// nearly on them (and not with a hand on the controls already, unless it's at arm's length).</summary>
    bool PressesOn(Node3D n, float d, Vector3 eye)
    {
        if (SquadJob is not { } j) return false;
        string kind = ScpKind(n); if (kind == "" && ThreatFor(n) is { } t) kind = KindOf(t);
        if (kind == "" || j.Name != "contain " + kind) return false;
        float near = _job == j && _jobWait > 0 ? Mathf.Min(2, j.Near) : j.Near;
        if (ScpcbD.Annex.Recontainment.Held(kind, n.GlobalPosition) <= 0) near = 0;   // pinned by the squad: they walk past it
        if (d <= near && LineOfSight(eye, n.GlobalPosition + Vector3.Up)) return false;
        Fear = Mathf.Min(Fear, FleeAt - 15); return true;
    }

    /// <summary>On such a job (or with the squad leader who is): through the doors on the way, as with an escort.</summary>
    bool OnContain => Role is HumanRole.Guard or HumanRole.Scientist && !Down && _job is { Contain: true };

    /// <summary>Test (--containtest=NNN[:n]): this one's squad has just seen it.</summary>
    public void TestReport(string kind) { Sights[kind] = new Sight { Kind = kind, At = Now, Zone = PostZone, Region = PostRegion, Where = kind == "173" && EventSystem.Current?.Scp173 is { } s ? s.GlobalPosition : P }; _containCd = 0; }
    public string ContainState => $"{Name} {WatchState} job {StationState} squad {(Group == null ? 1 : Guards(Group))} fear {Fear:0} dead {IsDead}{(_job is { } cj && _jobStep < cj.Steps.Count && (cj.Steps[_jobStep].At ?? cj.Steps[_jobStep].Target?.Invoke()) is { } to ? $" to go {P.DistanceTo(to):0.0} m (route ends {(_route.Count > 0 ? _route[^1].DistanceTo(to) : -1):0.0} off, fails {_jobFails}, t{_jobT:0})" : "")}";
    public bool OnContainJob => OnContain;
    public float FacingYaw => _yaw; public string TouchLog { get { var o = $"at {P:0.00} next {(_route.Count > 0 ? _route[0] : P):0.00} stuck {_stuckTimer:0} cur {CurrSpeed:0.0000}:"; for (int i = 0; i < GetSlideCollisionCount(); i++) { var c = GetSlideCollision(i); var n = c.GetCollider() as Node; o += $" [{n?.GetParent()?.Name}/{n?.Name} n {c.GetNormal():0.00} at {c.GetPosition():0.00}]"; } return o; } }

    // ---------------------------------------------------------------- SCP-173: eyes on it, and the box

    int _box; ulong _boxAt; const int BoxTicks = 70 * 15;
    /// <summary>Two or more guards with it: as the NTF do it, they close in with their eyes on it instead of backing off.</summary>
    Vector3 _boxP; ulong _boxPAt, _boxRound, _boxPlan;
    bool BoxIt(Node3D n, Vector3 at, float d, out float walk)
    {
        walk = 0;
        if (n is not Npc173 { Idle: < 2 } s || !Beat || NoContain || Group is not { } g || g.Leader.Role != HumanRole.Guard || g.HasScientists || Mathf.Abs(at.Y - P.Y) > 2.5f) { _box = 0; return false; }
        bool Sees(NpcHuman m) => m.LineOfSight(m.P + Vector3.Up * 1.5f, at + Vector3.Up * 0.8f);
        var here = g.Members.Where(m => m.Role == HumanRole.Guard && !m.Down && m.P.DistanceTo(at) < 26 && m._goal == Goal.Counter && m._tactic == Tactic.Stare).ToList(); int with = here.Count(Sees);
        if (here.Count < 2 || with < 1 || g.Leader.Down) { _box = 0; return false; }
        // one who can't see it from there, or who gets nowhere going straight at it (something low in between): round by the way people walk,
        // while the others keep their eyes on it (they stood 13 m off it for good; 2026-12-31)
        if (P.DistanceTo(_boxP) > 0.4f) { _boxP = P; _boxPAt = Now; }
        bool seesIt = Sees(this); if (d > 2.6f && here.Any(m => m != this && Sees(m)) && (!seesIt || Now - _boxPAt > 70 * 2)) _boxRound = Now + 70 * 5;
        if (Now < _boxRound && d > 1.5f)
        {
            _moveYaw = null; _running = false; if (_route.Count == 0 || _routeGoal.DistanceTo(at) > 2) { if (Now < _boxPlan) return true; _boxPlan = Now + 70; if (!PlanTo(at)) { _route.Clear(); _boxRound = 0; return true; } }
            walk = Walk(); return true;
        }
        _moveYaw = null; _route.Clear(); _running = false; TurnTo(at, 2);
        bool lead = g.Leader == this; float near = lead ? 1.5f : 2.6f;
        if (d > near) { walk = StuckCheck(0.012f); return true; }
        if (!lead) return true;
        int step = (int)System.Math.Clamp(Now - _boxAt, 1ul, 30ul); _boxAt = Now; bool begin = _box == 0; _box += step;   // (by the clock)
        if (begin && GuardLog) GD.Print($"[CONTAIN] {Name} boxes SCP-173 ({with} watching)");
        if (_box < BoxTicks) return true;
        _box = 0; s.Idle = 2; s.Target = this; Sfx.Play3D(this, $"SFX\\Character\\MTF\\173\\Box{1 + System.Random.Shared.Next(3)}.ogg", 15);
        foreach (var m in g.Members) { m._tactic = Tactic.None; m.SetGoal(Goal.Idle); }
        CarryCage(s); return true;
    }

    /// <summary>The box is theirs: carried already, or a guard with nobody to answer to picks it up where it was left.</summary>
    public bool TakesCage(Npc173 s) { if (_job is { Contain: true, Name: "contain 173" }) return true; if (!Beat || NoContain || Group is { } g && g.Leader != this || OnEscort || _job != null || _goal is Goal.Shoot or Goal.Fight or Goal.Flee) return false; return CarryCage(s); }

    bool CarryCage(Npc173 s)
    {
        if (EventSystem.Current?.Cell173 is not { } cell) return false;
        var j = new StationJob { Name = "contain 173", Contain = true, Foe = s };
        j.Step(cell, 20, h =>
        {
            if (s.Idle != 2 || s.Target != h) return true;
            if (s.GlobalPosition.DistanceTo(h.GlobalPosition) > 6) return false;
            s.Idle = 3; s.Target = null; s.IsDead = true; EventSystem.Current?.ShutCell173();
            Sfx.Play3D(h, $"SFX\\Character\\MTF\\173\\Cont{1 + System.Random.Shared.Next(4)}.ogg", 15); Announcements.Play("SFX\\Character\\MTF\\Announc173Contain.ogg"); return true;
        }, null, 70 * 600);
        j.End = (h, done) => { if (s.Target == h) s.Target = null; if (GuardLog) GD.Print($"[CONTAIN] SCP-173: {(s.Idle == 3 ? "back in its chamber" : "left in its box")}"); };
        s.Target = this; StartStationJob(j); return true;
    }
}
