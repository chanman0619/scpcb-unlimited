using System.Collections.Generic;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// What someone who knows an annex SCP does about it (user 2026-12-29: smarter NPCs, "SCP rules"). Before this everyone
/// ran from all of them alike and nobody ever learnt anything about one. Each rule is what that SCP's own module answers
/// to: SCP-165 feels moving feet at 15 m and still ones at 5, SCP-160 leaves people in company alone, and so on.
/// Learning works as for CB's SCPs (NpcHuman.Scp.cs): by watching, by seeing it kill, by having worked near it.
/// </summary>
public partial class NpcHuman
{
    /// <param name="Tactic">what someone who knows it does</param>
    /// <param name="Shoot">a gun is the answer: anyone armed who knows it stands and fires (guards always did)</param>
    /// <param name="HoldFire">shooting it makes it worse: a guard who knows that doesn't</param>
    /// <param name="Keep">not a killer on sight, but no one who knows it stays within this many metres</param>
    sealed record ScpRule(Tactic Tactic, bool Shoot = false, bool HoldFire = false, float Keep = 0);

    static readonly Dictionary<string, ScpRule> Rules = new()
    {
        ["017"] = new(Tactic.Flee),
        ["200"] = new(Tactic.LookAway),                 // looking at it is what brings it
        ["019"] = new(Tactic.Flee, Shoot: true),        // small and fragile: a bullet kills one
        ["023"] = new(Tactic.LookAway),                 // never meet its eyes
        ["054"] = new(Tactic.Flee),
        ["058"] = new(Tactic.Flee, HoldFire: true),     // guns barely slow it
        ["060"] = new(Tactic.Flee),
        ["070"] = new(Tactic.Flee, HoldFire: true, Keep: 5),   // harmless until shot or in his way
        ["075"] = new(Tactic.Flee),
        ["080"] = new(Tactic.LookAway),                 // watching it puts people to sleep
        ["082"] = new(Tactic.Flee, HoldFire: true),     // guards who shoot him become his meal
        ["088"] = new(Tactic.Flee, HoldFire: true),     // its spray burns whoever shoots at it
        ["121"] = new(Tactic.Flee),
        ["124"] = new(Tactic.Flee, Shoot: true),
        ["140"] = new(Tactic.Flee, Shoot: true),
        ["149"] = new(Tactic.Flee),
        ["160"] = new(Tactic.Together, Shoot: true),    // it takes people on their own
        ["165"] = new(Tactic.Still),                    // it feels moving feet
        ["053"] = new(Tactic.Flee, Keep: 7),            // lingering near her turns people on each other
        ["074"] = new(Tactic.Flee, Keep: 6),
        ["114"] = new(Tactic.Flee, Keep: 13),           // within a dozen metres of her everyone fights
        ["128"] = new(Tactic.Flee, Keep: 12),           // loose things fly
    };
    static ScpRule? RuleFor(string kind) => Rules.TryGetValue(kind, out var r) ? r : null;

    /// <summary>"019-2" is 019, "060-A" is 060: the number an annex threat goes by, "" when it has none.</summary>
    static string KindOf(AnnexThreat t) => t.Label.Length >= 3 && char.IsDigit(t.Label[0]) && char.IsDigit(t.Label[1]) && char.IsDigit(t.Label[2]) ? t.Label[..3] : "";

    /// <summary>The SCP an annex chamber holds, or null.</summary>
    static string? AnnexScpOf(Sim.Map.RoomInstance r)
    {
        var n = r.Template.Name;
        if (!n.StartsWith(Sim.Map.MapGenerator.AnnexPrefix, System.StringComparison.Ordinal) || n.Length < 9) return null;
        return char.IsDigit(n[6]) && char.IsDigit(n[7]) && char.IsDigit(n[8]) ? n.Substring(6, 3) : null;
    }

    /// <summary>A chamber this person knows better than to walk into.</summary>
    public bool AvoidsChamber(Sim.Map.RoomInstance r) => _know is { Count: > 0 } && AnnexScpOf(r) is { } k && Rules.ContainsKey(k) && Knows(k);

    ulong _keepNext;

    /// <summary>From Perceive, for every annex SCP in sight that they don't run from outright: learning it by watching,
    /// and walking off from the ones that are only bad to be near.</summary>
    void WatchThreat(Node3D n, float d)
    {
        if (ThreatFor(n) is not { } t || KindOf(t) is not { Length: > 0 } kind || RuleFor(kind) is not { } rule) return;
        Learn(kind, _seenKinds.Add(kind) ? 0.08f : 0.004f, "watching it");
        if (rule.Keep <= 0 || t.Hostile || d > rule.Keep || !Knows(kind) || InParty || Down || Surrendered || Chamber != null || CompelAt != null) return;
        if (Group is { } g && g.Leader != this) return;   // where the leader goes
        if (_goal is not (Goal.Idle or Goal.Wander or Goal.Escape or Goal.Explore or Goal.Recall or Goal.Hold or Goal.Return)) return;
        // at most every 20 s: when the only way on goes past it, past it they go
        if (ScpcbD.Core.Tick.Frame < _keepNext) return;
        _keepNext = ScpcbD.Core.Tick.Frame + 70 * 20;
        RememberDanger(n.GlobalPosition);
        StartCounter(Tactic.Avoid, n);
    }

    /// <summary>Whether a gun is this one's answer to it.</summary>
    bool WouldShoot(AnnexThreat t)
    {
        if (t.Target == null || !HasGun) return false;
        var kind = KindOf(t); var rule = RuleFor(kind);
        if (Role == HumanRole.Guard) return !(rule is { HoldFire: true } && Knows(kind));
        return rule is { Shoot: true } && Knows(kind) && !Surrendered;
    }

    ulong _slipNext;
    /// <summary>A way off from it, for someone who knows it. Cornered with it close: round it, 1.4 m clear and at a run,
    /// rather than stand in the corner and wait for it.</summary>
    void FleeOrSlip(Vector3 at, float d)
    {
        int denied = Population.BudgetDenied;
        var ft = FleeTarget();
        if (ft == null && Population.BudgetDenied == denied && d < 9 && ScpcbD.Core.Tick.Frame >= _slipNext && Stamina > 25)
        {
            _slipNext = ScpcbD.Core.Tick.Frame + 70 * 3;
            if ((FleeTarget(1.0f) ?? FleeTarget(0f)) is { } past)
            {
                ft = BendAround(past, at, 1.4f); _running = true;
                if (PlanLog) GD.Print($"[SLIP] {Name} ({Role}) is cornered at {d:0.0} m: round it and out");
            }
        }
        if (ft != null) { _route.Clear(); _route.AddRange(ft); _routeGoal = ft[^1]; }
    }

    ulong _stillSince;

    /// <summary>SCP-165: feet planted while it's further off than it can feel a still body; closer than that, or after a
    /// long wait with it still about, run (it only goes at a walk).</summary>
    float ActStill(Vector3 at, float d)
    {
        ulong now = ScpcbD.Core.Tick.Frame;
        if (_stillSince == 0 || now - _stillSince > 70 * 90) _stillSince = now;
        if (d > 6.5f && d < 16 && now - _stillSince < 70 * 25)
        {
            _route.Clear(); _running = false; TurnTo(at, 8);
            return 0;
        }
        _running = d < 10 && Stamina > 10;
        if (FleeDue(210)) FleeOrSlip(at, d);
        return Walk();
    }

    /// <summary>SCP-160: to the nearest other person on their feet, and stay by them. Nobody about: run.</summary>
    float ActTogether(Vector3 at)
    {
        NpcHuman? mate = null; float bd = 20;
        if (Health >= 60)   // (it goes for the bleeding in any company)
            foreach (var h in _seen)
                if (IsInstanceValid(h) && !h.Down && h.Seen == Seen) { float dm = P.DistanceTo(h.At); if (dm < bd) { bd = dm; mate = h; } }
        if (mate != null && bd < 3) { _route.Clear(); _running = false; TurnTo(at, 6); return 0; }
        _running = Stamina > 10;
        if (FleeDue(100))
        {
            if (mate != null) PlanTo(mate.P);
            else FleeOrSlip(at, P.DistanceTo(at));
        }
        return Walk();
    }
}
