using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Guards posted inside an SCP's chamber (user 2026-12-23: "guard npcs in some of these rooms need to be able to path and think
/// like other npcs but they are restricted to just the scp chamber"): the ordinary guard's brain - sight and hearing, shooting,
/// running from what a gun doesn't stop, walking rounds - with every way it plans laid over its room's own floor grid
/// (AnnexModule.RoomPath) and a leash at the room's edge. No groups, no escorts, no errands in the facility. One that ends up
/// outside after all (sent through SCP-120, thrown out) is an ordinary guard from then on.
/// </summary>
public partial class NpcHuman
{
    /// <summary>The chamber it's posted in and stays in (null: goes where it likes).</summary>
    public AnnexModule? Chamber;
    float _postYaw; int _legs; ulong _restUntil, _nextLook; int _outside, _lost; Vector3 _lastSaw;
    static readonly bool ChamberLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--chamberlog") >= 0;

    /// <summary>Doesn't go for the player on sight: the staff of a room (a nurse at her desk used to walk up and hit whoever came to talk, 2026-12-30), and SCP-191's guards.</summary>
    public bool Peaceful;
    /// <summary>Posts a guard in the chamber it stands in: the real brain, held to the room. It faces <paramref name="yaw"/> at its post.</summary>
    public void PostIn(AnnexModule room, float? yaw = null)
    {
        MakeAutonomous(HumanRole.Guard, GlobalPosition, 3);
        Chamber = room; NoGroup = true; Peaceful = Type == Kind.Clerk; State = 0;
        _postYaw = yaw ?? _yaw; _holdYaw = Angle = _yaw = _postYaw;
        _restUntil = Engine.GetPhysicsFrames() + (ulong)System.Random.Shared.Next(70 * 4, 70 * 14);
    }

    const float LeashEdge = 0.55f;
    static Vector3 Held(AnnexModule m, Vector3 l) => new(Mathf.Clamp(l.X, -m.Width / 2 + LeashEdge, m.Width / 2 - LeashEdge), l.Y, Mathf.Clamp(l.Z, LeashEdge, m.Depth - LeashEdge));

    /// <summary>Each brain tick: still in its room? Two seconds well outside it and it's nobody's chamber guard any more.</summary>
    void ChamberTick()
    {
        if (Chamber is not { } m) return;
        if (!IsInstanceValid(m.Root)) { Chamber = null; return; }
        // whoever it was after is gone (out of the room, out of sight): it lets go and has a look where they went
        if (_goal is Goal.Shoot or Goal.Fight && (_targetPlayer || _targetNpc != null))
        {
            bool sees = _targetPlayer ? _seesPlayer : IsInstanceValid(_targetNpc) && _seen.Contains(_targetNpc!);
            var at = _targetPlayer ? PlayerPos : IsInstanceValid(_targetNpc) ? _targetNpc!.P : P;
            if (sees) { _lost = 0; _lastSaw = at; }
            else if (++_lost > (m.InsideLocal(m.L(at)) ? 70 * 15 : 70 * 4))
            {
                if (ChamberLog) GD.Print($"[CHAMBER] {DisplayName} has lost them, last seen at {m.L(_lastSaw):0.0}");
                _lost = 0; _targetPlayer = false; _targetNpc = null; SetGoal(Goal.Hold); _heardAt = _lastSaw; _heardT = 120; _nextLook = 0;
            }
        }
        else _lost = 0;
        if (m.InsideLocal(m.L(P), 2.5f)) { _outside = 0; return; }
        if (++_outside < 140) return;
        if (ChamberLog || PopLog) GD.Print($"[CHAMBER] {DisplayName} is out of SCP-{m.Number}'s chamber at {P:0.0}: an ordinary guard now");
        Chamber = null; NoGroup = false; HomeX = P.X; HomeY = P.Y; HomeZ = P.Z; _postZone = -1; _knownScpRooms = null; _route.Clear(); SetGoal(Goal.Hold);
    }

    bool PlanInside(AnnexModule m, Vector3 goal)
    {
        _route.Clear(); _routeGoal = goal;
        if (m.RoomPath(m.L(P), Held(m, m.L(goal))) is not { Count: > 0 } path) return false;
        _route.AddRange(path);
        return true;
    }

    /// <summary>Walking (or charging) at the edge of its room: how much of the step it takes.</summary>
    float Leash(float want)
    {
        if (Chamber is not { } m || want <= 0) return want;
        float yaw = Mathf.DegToRad(_moveYaw ?? _yaw); var dir = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
        var here = m.L(P); var next = m.L(P + dir * 0.25f);
        float Over(Vector3 l) => (l - Held(m, l) with { Y = l.Y }).Length();
        return Over(next) > 0.001f && Over(next) >= Over(here) ? 0 : want;
    }

    /// <summary>Somewhere in the room to run to: the spot furthest from the threat whose way doesn't lead past it.</summary>
    List<Vector3>? ChamberFlee(AnnexModule m)
    {
        var t = m.L(_threat); var me = m.L(P); float here = Flat(me, t);
        foreach (var at in m.RoomSpots(me).OrderByDescending(s => Flat(s, t) - Flat(s, me) * 0.25f).Take(40).Where((_, i) => i % 8 == 0))
        {
            if (Flat(at, t) < here + 0.5f) break;
            if (m.RoomPath(me, at) is { Count: > 0 } r && r.All(p => Flat(m.L(p), t) > Mathf.Min(here, 2.5f) - 0.4f)) return r;
        }
        return null;
    }
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>Nobody to shoot and nothing to run from: hold the post, look into sounds, walk a round of the room.</summary>
    void ChamberRound(AnnexModule m)
    {
        ulong now = Engine.GetPhysicsFrames();
        // a sound (or somebody it just lost sight of): over there to have a look
        if (_heardT > 60 && now > _nextLook && Flat(_heardAt, P) > 2 && m.InsideLocal(m.L(_heardAt), 1.5f))
        {
            _nextLook = now + 70 * 6; SetGoal(Goal.Wander);
            if (PlanInside(m, _heardAt)) { _legs = Mathf.Max(_legs, 1); if (ChamberLog) GD.Print($"[CHAMBER] {DisplayName} goes to look at {m.L(_heardAt):0.0}"); return; }
            SetGoal(Goal.Hold);
        }
        if (_goal is Goal.Wander or Goal.Return && _route.Count > 0) return;       // on the way
        if (_goal != Goal.Hold)
        {
            // there: stand a moment and look about; at the post, facing the way it's posted
            bool home = Flat(P, Home) < 1.2f; SetGoal(Goal.Hold);
            if (home && _legs <= 0) { _holdYaw = Angle = _postYaw; _restUntil = now + (ulong)System.Random.Shared.Next(70 * 10, 70 * 28); }
            else _restUntil = now + (ulong)System.Random.Shared.Next(70 * 2, 70 * 6);
            return;
        }
        if (now < _restUntil || NoPatrol) return;
        if (_legs <= 0) { _legs = Flat(P, Home) < 1.2f ? 2 + System.Random.Shared.Next(3) : 0; }
        else _legs--;
        if (_legs > 0)
        {
            var me = m.L(P);
            // the people in the room, once: every person of the map was placed anew for each spot of the floor (5-25 ms)
            var others = new List<Vector3>(); foreach (var h in All) if (h != this && IsInstanceValid(h) && !h.IsDead) { var o = m.L(h.P); if (m.InsideLocal(o, 1.5f)) others.Add(o); }
            var spots = m.RoomSpots(me).Where(s => Flat(s, me) > 2 && !others.Any(o => Flat(o, s) < 1.4f)).ToList();
            if (spots.Count > 0)
            {
                var to = spots[System.Random.Shared.Next(spots.Count)]; SetGoal(Goal.Wander);
                if (PlanInside(m, m.W(to))) { if (ChamberLog) GD.Print($"[CHAMBER] {DisplayName} walks to {to:0.0} ({_legs} legs left, {_route.Count} points)"); return; }
                SetGoal(Goal.Hold);
            }
            _legs = 0;
        }
        if (Flat(P, Home) >= 1.2f)
        {
            SetGoal(Goal.Return);
            if (PlanInside(m, Home)) return;
            HomeX = P.X; HomeY = P.Y; HomeZ = P.Z; SetGoal(Goal.Hold);          // (cut off from it: posted here from now on)
        }
        _restUntil = now + 70 * 8;
    }
    /// <summary>For the room tests.</summary>
    public string ChamberState => $"{DisplayName} {_goal} at {(Chamber is { } m ? m.L(P).ToString("0.0") : P.ToString("0.0"))} route {_route.Count} legs {_legs} fear {Fear:0} hp {Health:0}{(IsDead ? " DEAD" : "")} pack [{string.Join(",", Pack.Select(i => IsInstanceValid(i) && !i.IsQueuedForDeletion() ? i.Data.TempName : "GONE"))}] gun {HasGun}{(_seesPlayer ? " SEES" : "")}";
    /// <summary>For the room tests: something deadly stands there.</summary>
    public void TestScare(Vector3 at) { _threat = at; _hasThreat = true; Fear = 95; if (_goal != Goal.Flee) SetGoal(Goal.Flee, 70 * 5); }
    public void TestRound() { _restUntil = 0; _thinkTimer = 0; }
}
