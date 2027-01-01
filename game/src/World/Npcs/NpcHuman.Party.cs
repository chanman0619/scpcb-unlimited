using System.Collections.Generic;
using Godot;
using System.Linq;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The player's group (user design 2026-12-14). Right-clicking a Class-D with nothing in hand starts a
/// conversation; asking them to come along is a charisma check whose chance grows with the number of
/// achievements the player has earned. Recruits keep a place behind the player (two abreast, single file
/// at doors), find their way round when the player is out of sight, run from SCPs like anyone and come
/// back after, and go for anyone fighting the player. Talking to a recruit again lets the player tell them
/// to wait, to follow again, or to go their own way.
/// </summary>
public partial class NpcHuman
{
    /// <summary>One of the player's group.</summary>
    public bool InParty;
    /// <summary>Told to wait where they are.</summary>
    public bool PartyWait;
    /// <summary>Asked and refused: not again until this many ticks have passed.</summary>
    public float PartyRefusedT;

    public const int PartyMax = 5;

    /// <summary>Lets go of their gun (SCP-061's [Drop weapon]).</summary>
    public void DropWeapon() => DropGun();
    static readonly bool PartyLog = System.Array.IndexOf(CmdArgs.All, "--partylog") >= 0;

    public static System.Collections.Generic.IEnumerable<NpcHuman> Party => All.Where(h => h.InParty && IsInstanceValid(h));
    public static int PartyCount => Party.Count();

    /// <summary>The charisma check's chance: 20% with no achievements, 6% more for each, at most 90%.</summary>
    public static float RecruitChance => Mathf.Min(0.9f, 0.2f + 0.06f * Achievements.Count);

    /// <summary>Right-click with an empty hand: the Class-D the player is looking at, close by, starts a
    /// conversation. Returns true when there was someone to talk to.</summary>
    public static bool TryTalk(ScpcbD.Player.PlayerController pc)
    {
        var cam = pc.Camera;
        var eye = cam.GlobalPosition;
        var fwd = -cam.GlobalTransform.Basis.Z;
        NpcHuman? best = null; float bestDot = Mathf.Cos(Mathf.DegToRad(22));
        // any living person in front, aimed at by the head, the chest or the hips (user 2026-12-19: "some npcs cannot be
        // right clicked" - the chest alone, with a clear line to it, missed people sitting, close, or half behind a desk)
        foreach (var h in All)
        {
            if (!IsInstanceValid(h) || h.IsDead || h.Vanished) continue;
            foreach (float up in new[] { 0.9f, 1.15f, 0.45f })
            {
                var p = h.GlobalPosition + Vector3.Up * up;
                var to = p - eye;
                if (to.Length() > 2.6f) continue;
                float dot = to.Normalized().Dot(fwd);
                if (dot < bestDot || !h.LineOfSight(eye, p)) continue;
                best = h; bestDot = dot;
            }
        }
        if (best == null) return false;
        // only Class-D can be talked into the group: the rest answer instead of ignoring the click
        if (best.CustomTalk == null && (best.Role != HumanRole.ClassD || !best.Autonomous))
        {
            if (!best.Down) { best.FaceTalker = 70 * 3; best.TurnTo(best.PlayerPos, 1); }
            Messages.Show(best.Down ? "They're in no state to talk."
                : best.ScpTag != "" ? "No answer."
                : best.Role == HumanRole.Scientist ? "Researcher: \"Stay away from me. I'm not going anywhere with a Class-D.\""
                : best.Role == HumanRole.Guard ? "The guard doesn't answer. His hand stays on his weapon."
                : "They don't seem to hear you.", 70 * 3);
            return true;
        }
        if (ScpcbD.Annex.Telekill.Mute(pc)) { best.FaceTalker = 70 * 3; best.TurnTo(best.PlayerPos, 1); Messages.Show("You open your mouth. What comes out isn't a word. They wait, politely, for the rest of it. (It's the metal you're carrying.)", 70 * 5); return true; }
        var who = best;
        if (who.Role == HumanRole.ClassD && who.CustomTalk == null && ScpcbD.Player.PlayerGate.Stop("talk", who.Talk)) return true;   // SCP-078
        best.Talk();
        return true;
    }

    static readonly string[] Greet =
    {
        "What do you want? Make it quick.",
        "You're D-class too, huh? What now?",
        "Keep your voice down. Something's out there.",
        "Don't come any closer unless you've got a plan.",
        "If you're here to take my stuff, think again.",
    };
    static readonly string[] Yes =
    {
        "...Fine. Better than dying alone. Lead the way.",
        "Alright. You seem to know what you're doing.",
        "Okay, okay. I'm with you. Just don't get us killed.",
        "Sure. Safety in numbers, right?",
    };
    static readonly string[] No =
    {
        "Why would I trust you? Get lost.",
        "No way. You'll get me killed.",
        "I'm doing fine on my own, thanks.",
        "Not a chance. Everybody's out for themselves now.",
    };

    /// <summary>Someone with their own conversation (SCP-069's agent): right-click runs this instead of the Class-D one.</summary>
    public System.Action? CustomTalk;
    /// <summary>Ticks left facing the player after being talked to (held while a dialog is open).</summary>
    public float FaceTalker;

    /// <summary>A recruit's errand (SCP-069's identities visiting "their" office): it goes there by the waypoints, then
    /// ErrandDone runs; null when there's none. Dropped if no route can be found.</summary>
    public Vector3? Errand;
    public System.Action? ErrandDone;

    void Talk()
    {
        if (!Down) FaceTalker = 70 * 5;
        if (CustomTalk != null) { TurnTo(PlayerPos, 1); CustomTalk(); return; }
        var ui = ScpcbD.Annex.Annex.Current?.Ui;
        TurnTo(PlayerPos, 1);
        if (Down) { Messages.Show("They're in no state to talk.", 70 * 3); return; }
        if (_targetPlayer && _goal is Goal.Fight or Goal.Shoot || HostileTimer > 0) { Messages.Show("They're not in a talking mood.", 70 * 3); return; }
        if (InParty && CopyOfPlayer && ui != null) { CopyOrders(ui); return; }
        if (InParty)
        {
            var opts = new[] { PartyWait ? "Come with me." : "Wait here.", "Go your own way.", "Never mind." };
            if (ui == null) { PartyWait = !PartyWait; Messages.Show(PartyWait ? "Class-D: \"I'll wait here.\"" : "Class-D: \"Right behind you.\"", 70 * 3); return; }
            ui.ShowDialog("Class-D", PartyWait ? "Ready when you are." : "What's the plan?", opts, i =>
            {
                if (!IsInstanceValid(this) || IsDead) return;
                if (i == 0) { PartyWait = !PartyWait; Messages.Show(PartyWait ? "Class-D: \"I'll hold here.\"" : "Class-D: \"Right behind you.\"", 70 * 3); SetGoal(Goal.Party); }
                else if (i == 1) { LeaveParty("Class-D: \"Suit yourself. Good luck.\""); }
            });
            return;
        }
        if (PartyRefusedT > 0) { Messages.Show("Class-D: \"I already told you no.\"", 70 * 3); return; }
        if (PartyCount >= PartyMax) { Messages.Show("Your group is as big as it can get.", 70 * 3); return; }
        int pct = CopyOfPlayer ? 100 : Mathf.RoundToInt(RecruitChance * 100);
        string greet = CopyOfPlayer ? "You're... me. Or I'm you. Which of us touched the tree?" : Greet[System.Random.Shared.Next(Greet.Length)];
        if (ui == null) { AskToJoin(); return; }
        ui.ShowDialog(Speaker, greet, new[] { $"\"Come with me. We get out of here together.\" [Charisma {pct}%]", "\"Nothing. Stay safe.\"" }, i =>
        {
            if (i == 0 && IsInstanceValid(this) && !IsDead) AskToJoin();
        });
    }

    /// <summary>The charisma check.</summary>
    void AskToJoin()
    {
        float chance = CopyOfPlayer ? 1 : RecruitChance;
        bool ok = System.Random.Shared.NextDouble() < chance;
        if (PartyLog) GD.Print($"[PARTY] ask {Name}: chance {chance:0.00} ({Achievements.Count} achievements) -> {(ok ? "joins" : "refuses")}");
        if (!ok)
        {
            PartyRefusedT = 70 * 60;
            Messages.Show($"Class-D: \"{No[System.Random.Shared.Next(No.Length)]}\"", 70 * 4);
            return;
        }
        JoinParty();
        Messages.Show(CopyOfPlayer ? $"{Speaker}: \"I was going to say the same thing.\"" : $"Class-D: \"{Yes[System.Random.Shared.Next(Yes.Length)]}\"", 70 * 4);
    }

    /// <summary>Into the player's group: out of any NPC group, no leader, following the player.</summary>
    /// <summary>Moves this NPC to stand at <paramref name="feet"/> (the tram: user 2026-12-17), its route dropped.</summary>
    public void WarpTo(Vector3 feet)
    {
        _pKept = false; GlobalPosition = feet + Vector3.Up * ((Type == Kind.Guard ? 0.2f : 0.32f) * Units.BlitzToMeters);
        Velocity = Vector3.Zero;
        _route.Clear();
    }

    public void JoinParty()
    {
        if (Group is { } g) Leave(this, g, "joined the player");
        _leader = null; _targetNpc = null; _targetPlayer = false; Surrendered = false;
        InParty = true; PartyWait = false;
        _partyLostT = 0;
        SetGoal(Goal.Party);
        if (PartyLog) GD.Print($"[PARTY] {Name} joined ({PartyCount} in the group)");
    }

    public void LeaveParty(string? line = null)
    {
        if (!InParty) return;
        InParty = false; PartyWait = false;
        if (line != null) Shout(line, 70 * 4);
        if (_goal == Goal.Party) SetGoal(Goal.Idle);
        _thinkTimer = 0;
        if (PartyLog) GD.Print($"[PARTY] {Name} left the group" + (line != null ? $": {line}" : ""));
    }

    float _partyLostT; int _pEval; bool _pSees;

    /// <summary>A recruit's decision (from Decide, once fleeing and fights are dealt with): stand up for the
    /// player against anyone fighting them, else keep a place behind them.</summary>
    void DecideParty()
    {
        using var __lq = ScpcbD.Core.LoadProf.T("d.DecideParty");
        if (!CanStay || Detained) { LeaveParty(); return; }
        // somebody is going for the player: go for them (an unarmed recruit doesn't take on a gun)
        foreach (var h in All)
        {
            if (h == this || !IsInstanceValid(h) || h.IsDead || h.Down || !h.FightsPlayer || h.InParty) continue;
            if (h.P.DistanceTo(P) > 12 || !Sees(h)) continue;
            if (h.HasGun && !HasGun) continue;
            _targetNpc = h; _targetPlayer = false;
            SetGoal(HasGun ? Goal.Shoot : Goal.Fight);
            if (PartyLog) GD.Print($"[PARTY] {Name} goes for {h.Name}, who is fighting the player");
            return;
        }
        if (CopyOfPlayer && CopyFetching()) return;
        if (_goal != Goal.Party) SetGoal(Goal.Party);
    }

    /// <summary>Keeps up with the player: a spot behind them while they can be seen, otherwise by the way.</summary>
    float ActParty()
    {
        if (Errand is { } eg)
        {
            if (new Vector2(eg.X - P.X, eg.Z - P.Z).Length() < 1.6f) { Errand = null; _route.Clear(); var cb = ErrandDone; ErrandDone = null; cb?.Invoke(); return 0; }
            if (_gPlanCd > 0) _gPlanCd--;
            if ((_route.Count == 0 || _routeGoal.DistanceTo(eg) > 2.5f) && _gPlanCd <= 0) { _gPlanCd = 70; if (!PlanTo(eg)) { Errand = null; ErrandDone = null; return 0; } }
            _running = false;
            if (_route.Count > 0) return Walk();
            TurnTo(eg, 5);
            return StuckCheck(WalkSpeed);
        }
        if (PartyWait) { LookAround(); return 0; }
        var pp = PlayerPos;
        float toP = new Vector2(pp.X - P.X, pp.Z - P.Z).Length();
        // lost the player for good (a fall, the pocket dimension, a lift ride): back to fending for themselves
        if (toP > 45 || Mathf.Abs(pp.Y - P.Y) > 6) { if ((_partyLostT += 1) > 70 * 40) { LeaveParty(); return 0; } }
        else _partyLostT = 0;
        // far behind: catch up out of sight (user 2026-12-15: only when the player is far enough away, and never where
        // the player can see it go or arrive)
        if (toP > CatchUpDist || Mathf.Abs(pp.Y - P.Y) > 3) { if (++_farT > 70 * 3 && TryCatchUp(pp)) { _farT = 0; return 0; } }
        else _farT = 0;
        int slot = 1, k = 1;
        foreach (var m in Party) { if (m == this) { slot = k; break; } if (!m.PartyWait) k++; }
        if (_gPlanCd > 0) _gPlanCd--;
        if (--_pEval <= 0)
        {
            _pEval = 6 + (int)(GetInstanceId() % 3);
            _pSees = toP < 9 && LineOfSight(P + Vector3.Up * 0.5f, pp + Vector3.Up * 0.5f) && !DoorOnLine(P, pp);
        }
        if (!_pSees || toP > 9)
        {
            if (toP < 1.8f) { _route.Clear(); return 0; }
            if ((_route.Count == 0 || _routeGoal.DistanceTo(pp) > 2.5f) && _gPlanCd <= 0) { _gPlanCd = 70; if (!PlanTo(pp)) _route.Clear(); }
            _running = toP > 6 && Stamina > 20;
            if (_route.Count > 0) return Walk();
            if (toP > 6) return 0;
            TurnTo(pp, 5);
            return StuckCheck(WalkSpeed);
        }
        _route.Clear();
        // the formation hangs off the way the player last WALKED, not where they look: turning on the spot no
        // longer sends everyone running round to their back (user 2026-12-14). Standing still, a recruit who is
        // already close stays where it is.
        TrackPlayerHeading(pp);
        var fwd = _pHeading;
        if (_pStillT > 35 && toP < 3.2f) { _running = false; TurnTo(pp, 6); return 0; }
        var right = new Vector3(-fwd.Z, 0, fwd.X);
        var off = SlotOffset(slot);
        if (NearestDoorDist(pp) < 3f || NearestDoorDist(P) < 2f) off = new Vector2(0, 0.9f * slot);
        var target = pp + right * off.X - fwd * (off.Y + 0.6f);
        var hit = GetWorld3D().DirectSpaceState.Cast(Ray.Q(pp + Vector3.Up * 0.5f, target + Vector3.Up * 0.5f, 1 | DoorNode.DoorLayer));
        if (hit.Count > 0) { var hp = (Vector3)hit["position"]; var back = pp - hp; back.Y = 0; target = new Vector3(hp.X, target.Y, hp.Z) + back.Normalized() * 0.4f; }
        // room for each other (user 2026-12-15: followers stacked into each other and shoved round in circles): a spot
        // another recruit stands on or is heading for moves off it, sideways from the player's line
        foreach (var m in Party)
        {
            if (m == this || m.PartyWait) continue;
            foreach (var o in new[] { m.P, m._pSpot })
            {
                var away = new Vector3(target.X - o.X, 0, target.Z - o.Z);
                float dd = away.Length();
                if (dd >= 0.85f) continue;
                if (dd < 0.05f) away = right * (GetInstanceId() > m.GetInstanceId() ? 1 : -1); 
                target += away.Normalized() * (0.85f - dd);
            }
        }
        _pSpot = target;
        var flat = new Vector3(target.X - P.X, 0, target.Z - P.Z);
        float d = flat.Length();
        // settled: stay put until the spot is well off (no stepping back and forth as the spots shift a little)
        if (d < 0.45f || _pSettled && d < 1.1f) { _pSettled = true; _running = false; TurnTo(pp + fwd * 4, 10); return 0; }
        _pSettled = false;
        TurnTo(target, 5);
        _running = d > 3f && Stamina > 20;
        return StuckCheck(d > 1.2f ? (_running ? 0.03f : 0.019f) : 0.011f);
    }

    Vector3 _pSpot; bool _pSettled; int _farT;
    const float CatchUpDist = 24f;

    /// <summary>A recruit left far behind jumps to a waypoint 5-14 m from the player that the player can't see, when the
    /// player can't see the recruit either, on the same floor and with a way through to the player. Never into the
    /// pocket dimension or 1499.</summary>
    bool TryCatchUp(Vector3 pp)
    {
        return CatchUpCore(pp);
    }
    /// <summary>The same catch-up for a body someone else drives (SCP-010's collared followers): a jump to a spot near
    /// the player, neither end in their sight. False when there's no such spot yet.</summary>
    public bool CatchUpToPlayer() => Player != null && CatchUpCore(PlayerPos);
    public const float CatchUpDistance = CatchUpDist;

    bool CatchUpCore(Vector3 pp)
    {
        var cam = Player?.Camera;
        if (cam == null || !IsInstanceValid(cam)) return false;
        string pr = Population.RoomAt(pp)?.Template.Name ?? "";
        if (pr is "pocketdimension" or "dimension1499") return false;
        bool Seen(Vector3 at)
        {
            foreach (float h in new[] { 0.3f, 1.0f, 1.7f })
            {
                var q = at + Vector3.Up * h;
                if (cam.IsPositionInFrustum(q) && cam.GlobalPosition.DistanceTo(q) < 60 && LineOfSight(cam.GlobalPosition, q)) return true;
            }
            return false;
        }
        if (Seen(P)) return false;
        // waypoints near the player, and (in an annex room, which has none) the corridor outside its entrance
        var cands = new List<Vector3>();
        foreach (var w in Population.WaypointsNear(this, pp, 28))
        {
            if (w.Door != null) continue;
            string rn = w.Room?.Template.Name ?? "";
            if (rn is "pocketdimension" or "dimension1499") continue;
            cands.Add(w.G3);
        }
        if (ScpcbD.Annex.Annex.Current is { } ax)
            foreach (var m in ax.Modules)
                if (m.InsideLocal(m.L(pp))) { cands.Add(m.W(new Vector3(0, 0, -1.1f))); cands.Add(m.W(new Vector3(0, 0, 1.2f))); }
        // nearest out of sight 5-14 m off with a way through; then out to 28 m; then without the way through (a locked
        // door the player went through: user 2026-12-19 "scp-069 still does not warp to the player when they are far
        // enough" - a hall too open to hide in within 14 m, an annex room with no waypoints, a keycard door)
        Vector3? best = null; float bestD = float.MaxValue;
        foreach (var (maxD, needReach) in new[] { (14f, true), (28f, true), (28f, false) })
        {
            foreach (var at in cands)
            {
                float d = new Vector2(at.X - pp.X, at.Z - pp.Z).Length();
                if (d < 5 || d > maxD || d >= bestD || Mathf.Abs(at.Y - pp.Y) > 1.5f) continue;
                var body = at + Vector3.Up * 0.3f;
                if (Seen(body)) continue;
                if (All.Any(o => o != this && IsInstanceValid(o) && !o.IsDead && o.P.DistanceTo(body) < 0.9f)) continue;
                if (needReach && !Population.Reach(this, at, pp).reach) continue;
                best = at; bestD = d;
            }
            if (best != null) break;
        }
        if (best is not { } bp) return false;
        var to = bp + Vector3.Up * 0.3f;
        if (PartyLog) GD.Print($"[PARTY] {Name} catches up: {P.DistanceTo(pp):0} m behind, out of sight to {to.ToString("0.0")} ({bestD:0.0} m from the player)");
        _pKept = false; GlobalPosition = to; Velocity = Vector3.Zero;
        _route.Clear(); _stuckTimer = 0; _pSettled = false; _lastPos = to;
        return true;
    }

    static Vector3 _pAnchor, _pHeading = new(0, 0, -1);
    static float _pStillT;
    static ulong _pHeadFrame;
    /// <summary>Once per physics frame: the player's walking heading (kept while they stand still) and how long
    /// they have stood still (ticks).</summary>
    static void TrackPlayerHeading(Vector3 pp)
    {
        ulong f = Engine.GetPhysicsFrames();
        if (f == _pHeadFrame) return;
        _pHeadFrame = f;
        var d = new Vector3(pp.X - _pAnchor.X, 0, pp.Z - _pAnchor.Z);
        if (d.Length() > 0.25f) { if (d.Length() < 3f) _pHeading = d.Normalized(); _pAnchor = pp; _pStillT = 0; }
        else _pStillT++;
    }

    /// <summary>Every half second: recruits who died, turned on the player or were taken away drop out;
    /// refusals wear off.</summary>
    static void PartyTick()
    {
        foreach (var h in All)
        {
            if (!IsInstanceValid(h)) continue;
            if (h.PartyRefusedT > 0) h.PartyRefusedT -= 35;
            if (!h.InParty) continue;
            if (h.IsDead) { h.InParty = false; continue; }
            if (h._targetPlayer && h._goal is Goal.Fight or Goal.Shoot) h.LeaveParty();
        }
    }
}
