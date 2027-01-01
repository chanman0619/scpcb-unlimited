using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Groups (user design 2026-12-10). People of one kind who meet up (Class-D with Class-D, scientists
/// with scientists) travel together: the leader picks the way as before, the others keep a spot beside
/// and behind it, two abreast, instead of filing along the same waypoints. Three or more and the leader
/// is marked (LeaderMarks: a Class-D's paper sash, a scientist's second coat) and wears a badge in the
/// colour of the best keycard it holds; a better card any member finds by searching or looting is
/// handed to the leader in exchange for theirs. Fleeing, fighting, surrendering or being knocked
/// down takes someone out of the group; looting a body doesn't.
/// </summary>
public sealed class NpcGroup
{
    public HumanRole Role;            // a guard group may take scientists in (and then leads them out)
    public NpcHuman Leader = null!;
    public readonly List<NpcHuman> Members = new();   // the leader first
    public NpcGroup? Rival;           // Class-D groups that met: fighting until one leader is dead
    public NpcHuman? Second;          // SCP-035's group: the Class-D it leads them through (marked, never harmed by it)
    public readonly ulong Born = Time.GetTicksMsec();
    /// <summary>Formed a while ago (two young Class-D groups meeting are one crowd that split up as it formed).</summary>
    public bool Settled => Time.GetTicksMsec() - Born > SettleMs;
    public static readonly ulong SettleMs = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--groupsettle=")) is { } v ? ulong.Parse(v[14..]) : 20000;
    public const int Max = 6, MergeMax = 12;
    public bool Marked => Members.Count >= 3;
    public bool HasScientists => Role == HumanRole.Guard && Members.Exists(m => m.Role == HumanRole.Scientist);
}

public partial class NpcHuman
{
    public NpcGroup? Group;
    static readonly List<NpcGroup> Groups = new();
    static ulong _groupFrame;
    static bool GroupLog => System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--grouplog") >= 0 || PopLog;
    /// <summary>--nogroups: everyone travels alone, as before.</summary>
    static readonly bool NoGroups = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nogroups") >= 0;

    public bool IsGroupLeader => Group != null && Group.Leader == this;
    const float JoinRange = 4.5f, LeaveRange = 14f, MeetRange = 9f;

    /// <summary>Free to join a group: what it is doing is travelling or standing about.</summary>
    bool CanJoin => CanStay && !Down && !Surrendered
        && _goal is Goal.Idle or Goal.Wander or Goal.Escape or Goal.Explore or Goal.Group or Goal.Hold or Goal.Return or Goal.Recall;

    /// <summary>Still one of the group (fights, flights and errands don't break it up; death, giving up,
    /// arrest or turning into something else do).</summary>
    bool CanStay => IsInstanceValid(this) && Autonomous && !IsDead && !Surrendered && !Detained && (!WearsScp || Is035) && !Berserk && !NoGroup;

    /// <summary>Never in a group (an SCP-022-1 walker: a corpse on its feet, whatever body it was).</summary>
    public bool NoGroup;

    /// <summary>Who may be in a group led by <paramref name="role"/>: the same kind, and scientists with guards.</summary>
    static bool Fits(HumanRole role, NpcHuman h) => h.Role == role || (role == HumanRole.Guard && h.Role == HumanRole.Scientist);

    /// <summary>Once every half second (from whichever NPC ticks first): keeps the groups up to date.</summary>
    static readonly List<NpcHuman> _meetWho = new(); static readonly List<Vector3> _meetAt = new();
    static void GroupTick()
    {
        ulong f = ScpcbD.Core.Tick.Frame;
        if (f == _groupFrame || f % 30 != 0) return;
        _groupFrame = f; long q0 = System.Diagnostics.Stopwatch.GetTimestamp(); void Lap(string k) { if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add(k, q0); q0 = System.Diagnostics.Stopwatch.GetTimestamp(); }
        MarkMtfLeaders();
        PartyTick(); Lap("(gt party)");
        if (NoGroups) return;

        SettleFeuds(); // first: a dead leader's group goes to the winner before it would break up
        // members who are gone, changed, or left behind (not in a feud: chasing and running about)
        foreach (var g in Groups.ToList())
        {
            foreach (var m in g.Members.ToList())
                if (!IsInstanceValid(m) || !m.CanStay || !Fits(g.Role, m) || (m != g.Leader && g.Rival == null && IsInstanceValid(g.Leader) && !g.Leader.IsDead && !m.Down && m.P.DistanceTo(g.Leader.P) > (g.Leader.OnContain ? LeaveRange * 2.5f : LeaveRange)))
                    Leave(m, g, !IsInstanceValid(m) ? "gone" : !m.CanStay ? $"dead={m.IsDead} surr={m.Surrendered} det={m.Detained} scp={m.WearsScp} at {m.P.ToString("0")}" : !Fits(g.Role, m) ? "role" : $"left behind {m.P.DistanceTo(g.Leader.P):0}m");
            if (g.Members.Count < 2 || !g.Members.Exists(m => m.Role == g.Role)) { Disband(g); continue; }
            if (!g.Members.Contains(g.Leader)) PickLeader(g);
        }
        Lap("(gt feuds)");
        // meeting up: someone on their own near another it can go with (seen, and close)
        // (each one's place read once: everyone against everyone is 20,000 pairs, and it all falls in one tick)
        _meetWho.Clear(); _meetAt.Clear();
        foreach (var h in All) if (h.CanJoin) { _meetWho.Add(h); _meetAt.Add(h.P); }
        for (int hi = 0; hi < _meetWho.Count; hi++)
        {
            var h = _meetWho[hi]; var hp = _meetAt[hi];
            if (h.Group != null || !h.CanJoin) continue;
            for (int oi = 0; oi < _meetWho.Count; oi++)
            {
                var op = _meetAt[oi];
                if (oi == hi || op.DistanceSquaredTo(hp) > JoinRange * JoinRange || Mathf.Abs(op.Y - hp.Y) > 2) continue;
                var o = _meetWho[oi];
                if (!o.CanJoin) continue;
                var role = o.Group?.Role ?? (o.Seen == HumanRole.Guard || h.Seen == HumanRole.Guard ? HumanRole.Guard : h.Seen);
                if (!Fits(role, h) || !Fits(role, o)) continue;
                if (h.Role == HumanRole.Guard && o.Role == HumanRole.Guard && !h.SameBeat(o)) continue;   // each zone its own squads
                if (o.Group is { } og && og.Members.Count >= (og.Leader.Is035 ? NpcGroup.MergeMax : NpcGroup.Max)) continue;
                if (!h.Sees(o)) continue;
                if (o.Group is { } join) { Join(h, join); PickLeader(join); }
                else
                {
                    var g = new NpcGroup { Role = role };
                    Groups.Add(g);
                    Join(h, g); Join(o, g);
                    PickLeader(g);
                }
                break;
            }
        }
        Lap("(gt join)"); Meetings(); Lap("(gt meetings)");
        foreach (var g in Groups) { PassCards(g); Lap("(gt cards)"); UpdateMarks(g); Lap("(gt marks)"); }
    }

    /// <summary>One line per group, for test logs: leader (card), members with goal and distance to the leader.</summary>
    public static string GroupStatus() => Groups.Count == 0 ? "no groups" : string.Join(" | ", Groups.Select(g =>
        $"{g.Role}:{g.Leader.Name}(k{g.Leader.KeyLevel}{(g.Leader.Down ? ",down" : "")}{(g.Rival != null ? ",FEUD" : "")}) " +
        string.Join(" ", g.Members.Where(m => m != g.Leader && IsInstanceValid(m)).Select(m => $"{m.Name}:{m._goal}@{m.P.DistanceTo(g.Leader.P):0.0}{(m.Down ? "v" : "")}"))));

    /// <summary>Test hooks: the biggest group's leader.</summary>
    public static NpcHuman? BiggestLeader => Groups.OrderByDescending(g => g.Members.Count).FirstOrDefault()?.Leader;

    bool Sees(NpcHuman o) => LineOfSight(P + Vector3.Up * 0.6f, o.P + Vector3.Up * 0.6f);

    /// <summary>The closest pair between two groups (a lone NPC counts as a group of one), if within
    /// <paramref name="range"/> and in sight of each other.</summary>
    static bool Meet(IReadOnlyList<NpcHuman> a, IReadOnlyList<NpcHuman> b, float range)
    {
        NpcHuman? x = null, y = null; float best = range;
        foreach (var m in a) if (!m.Down) foreach (var n in b) if (!n.Down) { float d = m.P.DistanceTo(n.P); if (d < best) { best = d; x = m; y = n; } }
        return x != null && Mathf.Abs(x.P.Y - y!.P.Y) < 2.5f && x.Sees(y);
    }

    /// <summary>What two parties do when they run into each other (user design 2026-12-10):
    /// guards+guards and scientists+scientists merge under a new leader; scientists go over to guards
    /// (who lead them out); Class-D always attack scientists; Class-D take on guards only with a weapon
    /// each, otherwise they run; two Class-D groups fight until one leader is dead, and the winner's
    /// leader takes the other's survivors.</summary>
    static void SettleFeuds()
    {
        // feuds already going: keep everyone at it, and settle it when a leader dies
        foreach (var g in Groups.ToList())
        {
            if (g.Rival is not { } r || !Groups.Contains(g)) continue;
            if (!Groups.Contains(r) || r.Rival != g) { g.Rival = null; continue; }
            bool gLost = !IsInstanceValid(g.Leader) || g.Leader.IsDead, rLost = !IsInstanceValid(r.Leader) || r.Leader.IsDead;
            if (gLost || rLost)
            {
                var (win, lose) = gLost ? (r, g) : (g, r);
                win.Rival = lose.Rival = null;
                if (win.Leader.IsDead) { Disband(lose); continue; } // both dead
                if (GroupLog) GD.Print($"[GROUP] {win.Leader.Name}'s Class-D won the fight: takes {lose.Members.Count(m => m.CanStay)} survivors");
                foreach (var m in lose.Members.ToList()) { lose.Members.Remove(m); m.Group = null; if (m.CanStay) { m._targetNpc = null; if (m._goal == Goal.Fight) m.SetGoal(Goal.Idle); Join(m, win); } }
                Groups.Remove(lose);
                foreach (var m in win.Members) if (m._goal == Goal.Fight && m._targetNpc?.Group == null) { m._targetNpc = null; m.SetGoal(Goal.Idle); }
                PickLeader(win);
                continue;
            }
            if (g.Leader.P.DistanceTo(r.Leader.P) > 30) { g.Rival = r.Rival = null; continue; } // lost each other
            foreach (var m in g.Members) Brawler(m, r);
        }

    }

    static void Meetings()
    {
        // a party: a group, or someone on their own (a merge can empty a group or take a lone one in, so
        // each is looked up again as it's used)
        var parties = Groups.Select(g => (g: (NpcGroup?)g, lone: (NpcHuman?)null)).ToList();
        foreach (var h in All) if (h.Group == null && h.Autonomous && !h.Down && !h.IsDead) parties.Add((null, h));
        // (how far apart two parties stand, before anything else: nearly every pair is nowhere near)
        var spread = parties.Select(p => Spread(p.g, p.lone)).ToList();
        IReadOnlyList<NpcHuman>? Live((NpcGroup? g, NpcHuman? lone) p) =>
            p.g != null ? (Groups.Contains(p.g) && p.g.Members.Count > 0 ? p.g.Members : null) : (p.lone!.Group == null && IsInstanceValid(p.lone) ? new[] { p.lone } : null);
        for (int i = 0; i < parties.Count; i++)
            for (int j = i + 1; j < parties.Count; j++)
            {
                if (!OldCrowd && (parties[i].g == null && parties[j].g == null || spread[i].at.DistanceTo(spread[j].at) > 14f + spread[i].r + spread[j].r)) continue;
                var a = Live(parties[i]); var b = Live(parties[j]);
                if (a == null || b == null) continue;
                if (a.Count < 2 && b.Count < 2) continue; // two people on their own: the joining rules above
                var ga = a[0].Group; var gb = b[0].Group;
                if (ga != null && ga == gb) continue;
                var ra = ga?.Role ?? a[0].Seen; var rb = gb?.Role ?? b[0].Seen;   // a lone face-wearer (SCP-034) reads as who it looks like
                bool dVsGuard = (ra == HumanRole.ClassD && rb == HumanRole.Guard) || (rb == HumanRole.ClassD && ra == HumanRole.Guard);
                if (!Meet(a, b, ra == rb ? JoinRange * 1.5f : dVsGuard ? 14f : MeetRange)) continue;
                if (ra == rb && ra != HumanRole.ClassD) { Merge(a, b); continue; }
                if (ra == HumanRole.ClassD && rb == HumanRole.ClassD)
                {
                    if (ga?.Leader.Is035 == true || gb?.Leader.Is035 == true || a[0].Is035 || b[0].Is035) continue;   // SCP-035 talks them round instead (Decide035)
                    if (ga == null || gb == null || ga.Rival != null || gb.Rival != null) continue;
                    if (ga.Settled && gb.Settled) StartFeud(ga, gb);
                    else if (ga.Members.Count + gb.Members.Count <= NpcGroup.Max) Merge(a, b);
                    continue;
                }
                if (ra == HumanRole.Guard && rb == HumanRole.Scientist) { Merge(a, b); continue; }
                if (rb == HumanRole.Guard && ra == HumanRole.Scientist) { Merge(b, a); continue; }
                if (ra == HumanRole.ClassD || rb == HumanRole.ClassD)
                {
                    var d = ra == HumanRole.ClassD ? a : b; var other = ra == HumanRole.ClassD ? b : a;
                    var ro = ra == HumanRole.ClassD ? rb : ra;
                    if (ro == HumanRole.Scientist) { foreach (var m in d) Attack(m, other); }
                    else if (ro == HumanRole.Guard)
                    {
                        int armed = d.Count(m => !m.Down && (m.Armed || m.WearsScp || CarriesDanger(m.Carried)));
                        int guards = other.Count(m => !m.Down && m.Role == HumanRole.Guard);
                        if (armed >= guards) { foreach (var m in d) Attack(m, other.Where(o => o.Role == HumanRole.Guard).ToList()); }
                        else foreach (var m in d) RunFrom(m, other);
                    }
                }
            }
    }

    /// <summary>One party goes over to (or merges into) another: <paramref name="into"/> keeps its leader if
    /// it's a guard group taking scientists, otherwise a new leader is chosen for the whole.</summary>
    static void Merge(IReadOnlyList<NpcHuman> into, IReadOnlyList<NpcHuman> from)
    {
        if (into.Count + from.Count > NpcGroup.MergeMax) return;
        if (!into.All(m => m.CanStay) && into.Count == 1) return;
        if (into[0].Role == HumanRole.Guard && from[0].Role == HumanRole.Guard && (!into[0].SameBeat(from[0]) || into.Count(m => m.Role == HumanRole.Guard) + from.Count(m => m.Role == HumanRole.Guard) > SquadMax)) return;
        var g = into[0].Group;
        if (g == null)
        {
            if (!into[0].CanJoin) return;
            g = new NpcGroup { Role = into[0].Role }; Groups.Add(g); Join(into[0], g);
        }
        var old = from[0].Group;
        foreach (var m in from.ToList())
        {
            if (!m.CanStay || !Fits(g.Role, m)) continue;
            if (m.Group != null) { m.Group.Members.Remove(m); m.Group = null; }
            if (m._goal == Goal.Follow) { m._leader = null; m.SetGoal(Goal.Idle); }
            Join(m, g);
        }
        if (old != null && old != g) { old.Rival = null; foreach (var m in old.Members.ToList()) Leave(m, old); Groups.Remove(old); }
        if (GroupLog) GD.Print($"[GROUP] merged into {g.Role} group of {g.Members.Count}");
        if (g.Leader is not { _job: { Contain: true } } && g.Members.FirstOrDefault(m => m.OnContain) is { } busy) g.Leader = busy;   // the one with an SCP to put back goes on leading
        PickLeader(g);
    }

    static void StartFeud(NpcGroup a, NpcGroup b)
    {
        a.Rival = b; b.Rival = a;
        if (GroupLog) GD.Print($"[GROUP] Class-D groups of {a.Leader.Name} ({a.Members.Count}) and {b.Leader.Name} ({b.Members.Count}) fight");
        foreach (var m in a.Members) Brawler(m, b);
        foreach (var m in b.Members) Brawler(m, a);
    }

    /// <summary>A feuding Class-D (not already busy fighting or running) goes for the nearest rival on its
    /// feet; when none are, the rival leader lying there.</summary>
    static void Brawler(NpcHuman m, NpcGroup rival)
    {
        if (m.Down || m.IsDead || m._goal is Goal.Fight or Goal.Shoot || (m._goal == Goal.Flee && m._goalTimer > 0)) return;
        var t = rival.Members.Where(o => IsInstanceValid(o) && !o.Down && !o.IsDead).OrderBy(o => o.P.DistanceTo(m.P)).FirstOrDefault()
            ?? (IsInstanceValid(rival.Leader) && !rival.Leader.IsDead ? rival.Leader : null);
        if (t == null || t.P.DistanceTo(m.P) > 20) return;
        m._targetNpc = t; m._targetPlayer = false; m.SetGoal(m.HasGun ? Goal.Shoot : Goal.Fight); m._groupFight = true;
    }

    /// <summary>Goes for the nearest of <paramref name="foes"/> standing.</summary>
    static void Attack(NpcHuman m, IReadOnlyList<NpcHuman> foes)
    {
        if (m.Down || m.IsDead || m.Surrendered || m.Detained || m._goal is Goal.Fight or Goal.Shoot) return;
        var t = foes.Where(o => !o.Down && !o.IsDead).OrderBy(o => o.P.DistanceTo(m.P)).FirstOrDefault();
        if (t == null) return;
        m._targetNpc = t; m._targetPlayer = false; m.HostileTimer = 70 * 20;
        m.SetGoal(m.HasGun ? Goal.Shoot : Goal.Fight); m._groupFight = true;
        if (GroupLog) GD.Print($"[GROUP] {m.Name} attacks {t.Name}");
    }

    static void RunFrom(NpcHuman m, IReadOnlyList<NpcHuman> from)
    {
        if (m.Down || m.IsDead || m.Detained || m.Surrendered || (m._goal == Goal.Flee && m._goalTimer > 0) || m._goal is Goal.Fight or Goal.Shoot) return;
        var c = Vector3.Zero; foreach (var o in from) c += o.P; c /= from.Count;
        m._threat = c; m._hasThreat = true; m.Fear = Mathf.Max(m.Fear, 60);
        m.SetGoal(Goal.Flee, 70 * 6);
        if (GroupLog) GD.Print($"[GROUP] {m.Name} runs from the guards");
    }

    /// <summary>A fight the group started (a feud, a raid on scientists or guards): kept up through fear,
    /// given up only when spent.</summary>
    bool _groupFight;

    /// <summary>The player has a weapon in hand: a gun, a blade or an SCP weapon (WeaponItems).</summary>
    static bool PlayerShowsWeapon => Inventory?.SelectedItem?.Data.TempName is { } t && (WeaponItems.Contains(t) || ScpcbD.World.Guns.IsGun(t) || t == ScpcbD.Annex.Scp127.Temp);

    /// <summary>The player attacked one of the group, unarmed: everyone in it on their feet goes for the
    /// player (scientists too), and keeps at it through fear until the player is down, gone or draws a weapon.</summary>
    void GroupOnPlayer()
    {
        if (Group is not { } g) return;
        if (GroupLog) GD.Print($"[GROUP] the player hit {Name}: the {g.Role} group of {g.Members.Count} turns on them");
        foreach (var m in g.Members)
        {
            if (!IsInstanceValid(m) || m.Down || m.IsDead || !m.CanStay) continue;
            if (m.Role == HumanRole.Guard) PlayerHostile = 70 * 20;
            m._targetPlayer = true; m._targetNpc = null; m._leader = null; m.Surrendered = false;
            m.SetGoal(m.HasGun ? Goal.Shoot : Goal.Fight); m._groupFight = true;
            if (m.Role == HumanRole.ClassD) m.HostileTimer = Mathf.Max(m.HostileTimer, 70 * 10);
        }
    }

    /// <summary>In a Class-D feud: the rival group's leader, while not yet dead (worth finishing off).</summary>
    bool IsRivalLeader(NpcHuman foe) => Group?.Rival is { } r && r.Leader == foe && !foe.IsDead;

    /// <summary>--escortcp with --escgroup: a guard leading a scientist as a group.</summary>
    public static void TestPair(NpcHuman guard, NpcHuman sci) { var g = new NpcGroup { Role = HumanRole.Guard }; Groups.Add(g); Join(guard, g); g.Leader = guard; Join(sci, g); }

    static void Join(NpcHuman h, NpcGroup g)
    {
        if (h.Group == g) return;
        // whatever it was doing one-to-one gives way to the group: following someone, or (a guard)
        // escorting or ordering someone
        if (h._goal is Goal.Follow or Goal.Comply) { h._leader = null; h.SetGoal(Goal.Idle); }
        if (h.Role == HumanRole.Guard && h._goal is Goal.Escort or Goal.Order)
        {
            if (h._targetNpc is { } t && IsInstanceValid(t) && t._leader == h) { t._leader = null; if (t._goal is Goal.Follow or Goal.Comply) t.SetGoal(Goal.Idle); }
            if (PlayerOrderedBy == h) PlayerOrderedBy = null;
            h._targetNpc = null; h._targetPlayer = false; h.SetGoal(Goal.Idle);
        }
        if (g.Members.Count > 0 && g.Members[0] is { } first && IsInstanceValid(first)) { h.Tell(first); first.Tell(h); }
        h.Group = g; g.Members.Add(h);
        if (GroupLog) GD.Print($"[GROUP] {h.Name} joined {g.Role} group of {g.Members.Count}");
    }

    static void Leave(NpcHuman h, NpcGroup g, string why = "")
    {
        g.Members.Remove(h);
        if (IsInstanceValid(h))
        {
            h.Group = null;
            h.ShowLeader(false, 0);
            if (h._goal == Goal.Group) { h.SetGoal(Goal.Idle); h._thinkTimer = 0; }
        }
        if (GroupLog) GD.Print($"[GROUP] {(IsInstanceValid(h) ? h.Name : "?")} left a {g.Role} group ({g.Members.Count} left) {why}");
    }

    static void Disband(NpcGroup g)
    {
        if (g.Rival is { } r) { r.Rival = null; g.Rival = null; }
        foreach (var m in g.Members.ToList()) Leave(m, g);
        Groups.Remove(g);
    }

    /// <summary>The leader: one of the group's own kind (a guard over scientists), the one already leading
    /// while it lives, else whoever holds the best keycard, then the bolder. It goes first in the list.</summary>
    static void PickLeader(NpcGroup g)
    {
        var old = g.Leader;
        bool keep = old != null && IsInstanceValid(old) && g.Members.Contains(old) && !old.IsDead && old.Role == g.Role;
        var best = g.Members.FirstOrDefault(m => m.Is035 && !m.IsDead) ?? (keep ? old! : g.Members.Where(m => m.Role == g.Role).OrderByDescending(m => m.KeyLevel).ThenByDescending(m => m.Down ? 0 : 1).ThenByDescending(m => m.Aggression - m.Fear * 0.01f).First());
        g.Leader = best;
        if (old != null && old != best && IsInstanceValid(old)) best.InheritMap(old);   // the new leader knows what the old one did
        g.Members.Remove(best); g.Members.Insert(0, best);
        if (old != best && old != null && IsInstanceValid(old)) old.ShowLeader(false, 0);
        if (old != best && GroupLog) GD.Print($"[GROUP] {best.Name} leads a {g.Role} group of {g.Members.Count} (key {best.KeyLevel})");
    }

    /// <summary>MTF squads (NpcMtf) of three or more: their leader wears the marked helmet too.</summary>
    static void MarkMtfLeaders()
    {
        foreach (var m in NpcMtf.All)
        {
            if (m.Leader != null || m.IsDead) { m.ShowLeader(false, 0); continue; }
            int n = 1 + NpcMtf.All.Count(o => o.Leader == m && !o.IsDead);
            m.ShowLeader(n >= 3, 0);
        }
    }

    /// <summary>A member holding a better card than the leader hands it over and takes the leader's.</summary>
    static void PassCards(NpcGroup g)
    {
        var lead = g.Leader;
        foreach (var m in g.Members)
        {
            if (m == lead || m.KeyLevel <= lead.KeyLevel) continue;
            var theirs = m.Pack.Where(i => CardLevel(i.Data.TempName) > 0).OrderByDescending(i => CardLevel(i.Data.TempName)).FirstOrDefault();
            if (theirs == null) continue; // a level it was given without a card to show for it
            var mine = lead.Pack.Where(i => CardLevel(i.Data.TempName) > 0).OrderByDescending(i => CardLevel(i.Data.TempName)).FirstOrDefault();
            m.Pack.Remove(theirs); lead.Pack.Add(theirs);
            if (mine != null) { lead.Pack.Remove(mine); m.Pack.Add(mine); }
            int lvl = CardLevel(theirs.Data.TempName);
            m.KeyLevel = m.Pack.Select(i => CardLevel(i.Data.TempName)).DefaultIfEmpty(0).Max();
            lead.KeyLevel = Mathf.Max(lead.Pack.Select(i => CardLevel(i.Data.TempName)).DefaultIfEmpty(0).Max(), lvl);
            if (m.Carried == theirs.Data.TempName) m.Carried = mine?.Data.TempName;
            lead.Carried = theirs.Data.TempName;
            lead._knownShut.Clear(); lead._cutDoor = null; lead._thinkTimer = 0; // new doors open up
            if (GroupLog) GD.Print($"[GROUP] {m.Name} hands {theirs.Data.TempName} to leader {lead.Name}" + (mine != null ? $" for {mine.Data.TempName}" : ""));
        }
    }

    /// <summary>The leader of three or more wears the marks; the badge shows its best card.</summary>
    static void UpdateMarks(NpcGroup g)
    {
        // SCP-035's group: its second wears the marks (035 itself is plain to see)
        var marked = g.Leader.Is035 ? g.Second : g.Leader;
        foreach (var m in g.Members) if (m != marked) m.ShowLeader(false, 0);
        if (marked != null && IsInstanceValid(marked)) marked.ShowLeader(g.Marked, marked.KeyLevel);
    }

    // ---------------------------------------------------------------- moving together

    /// <summary>Where member <paramref name="slot"/> (1..) stands relative to the leader: (across, back), metres.
    /// Two abreast behind the leader, the first beside its shoulder.</summary>
    static Vector2 SlotOffset(int slot)
    {
        int row = (slot - 1) / 2; float side = slot % 2 == 1 ? 1 : -1;
        return new(side * (row == 0 ? 0.95f : 0.5f), 0.55f + row * 1.05f);
    }

    /// <summary>A follower's tick: keep its spot by the leader while it can see it; otherwise follow
    /// the leader's way (round corners, through doors).</summary>
    // follower state: the spot and whether it can be seen are worked out every few frames, not every
    // frame; a re-plan at most once a second (user report 2026-12-10: 9 fps with a crowd stuck at a door
    // frame, each follower re-planning a route it couldn't get every frame)
    Vector3 _gTarget; bool _gSees, _gHazard; int _gEval, _gPlanCd, _gBackoff;

    float ActGroup()
    {
        if (Group is not { } g || g.Leader == this || !IsInstanceValid(g.Leader)) { SetGoal(Goal.Idle); return 0; }
        var lead = g.Leader;
        if (_gPlanCd > 0) _gPlanCd--;
        if (--_gEval <= 0)
        {
            _gEval = 6 + (int)(GetInstanceId() % 3); // spread over frames
            int slot = Mathf.Max(1, g.Members.IndexOf(this));
            float yl = Mathf.DegToRad(lead._yaw);
            var fwd = new Vector3(-Mathf.Sin(yl), 0, -Mathf.Cos(yl));
            var right = new Vector3(-fwd.Z, 0, fwd.X);
            var off = SlotOffset(slot);
            // by a door: single file behind the leader (two abreast, the side spots stood in the wall either side
            // of the frame and the followers clumped at it; user 2026-12-11, room2gw_b's chamber door)
            bool atDoor = NearestDoorDist(lead.P) < 3f || NearestDoorDist(P) < 2f;
            if (atDoor) off = new Vector2(0, 0.8f * slot);
            var target = lead.P + right * off.X - fwd * off.Y;
            // a spot inside a wall comes in to the open side of it
            var from = lead.P + Vector3.Up * 0.5f;
            var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(from, target + Vector3.Up * 0.5f, 1 | DoorNode.DoorLayer));
            if (hit.Count > 0) { var hp = (Vector3)hit["position"]; var back = (from - hp); back.Y = 0; target = new Vector3(hp.X, target.Y, hp.Z) + back.Normalized() * 0.4f; }
            _gTarget = target;
            _gSees = P.DistanceTo(lead.P) < 7 && LineOfSight(P + Vector3.Up * 0.5f, target + Vector3.Up * 0.5f)
                && !DoorOnLine(P, target);   // a doorway between: through its lined-up approach points (the route), not at the frame
            _gHazard = NearHazard();
            // a scientist brought to the gate by its guards goes through
            if (Role == HumanRole.Scientist && lead.Role == HumanRole.Guard && Population.ExitFor(this) is { } gate && P.DistanceTo(gate) < 3.5f) { ReachedGate(); return 0; }
        }
        float toLead = P.DistanceTo(lead.P);
        var flat = new Vector3(_gTarget.X - P.X, 0, _gTarget.Z - P.Z);
        float d = flat.Length();
        bool far = P.DistanceTo(PlayerPos) > NearPlayer;

        // stuck on something (a door frame, another body): back off a moment instead of pushing
        if (_gBackoff > 0) { _gBackoff--; _running = false; return 0; }

        if (!_gSees || far || _gHazard)
        {
            // lost sight of the spot (a corner, a door): take the leader's way there
            if (toLead < 1.6f) { _route.Clear(); return 0; }
            if ((_route.Count == 0 || _routeGoal.DistanceTo(lead.P) > 2.5f) && _gPlanCd <= 0)
            {
                // out of the player's way the follow can be looser: a fresh route every 3 s, not every second
                // (perf 2026-12-17: these re-plans were ~33 routes a second in the stress run)
                _gPlanCd = !far ? 70 : lead.LongTrip ? 40 : lead.Role == HumanRole.Guard ? 80 : 210;   // (being taken out: at 3 s they ran out of route and stood, and the guard with them)
                // (crossing a wide hall the leader can be more than 3 m off every point people walk by, and no way ends there: the squad stood and
                // watched it go on alone. The point it is making for, then, or the nearest one to it; 2026-12-31)
                if (!PlanTo(lead.P) && !(lead._route.Count > 0 && PlanTo(lead._route[0])) && !(Population.NearestNav(lead.P, _ => true) is { } by && PlanTo(by))) _route.Clear();
            }
            _running = toLead > (lead.OnContain && lead._running ? 2.5f : 6);
            if (_route.Count > 0) return Walk();
            // no way found: close by, go straight for the leader; further, wait for it to come back
            if (toLead > 5 || far) return 0;
            TurnTo(lead.P, 5);
            return StuckCheck(WalkSpeed);
        }
        _route.Clear();
        if (d < 0.3f)
        {
            // in place: keep the leader's pace and face its way
            _running = false;
            _yaw = CurveAngle(lead._yaw, _yaw, 10);
            return lead.CurrSpeed > 0.004f ? lead.CurrSpeed : 0;
        }
        TurnTo(_gTarget, 5);
        _running = d > 2.5f && Stamina > 20;
        float speed = d > 1.2f ? (_running ? 0.03f : 0.019f) : Mathf.Max(lead.CurrSpeed, 0.008f) * Mathf.Clamp(d / 0.6f, 0.6f, 1.3f);
        return StuckCheck(speed);
    }

    /// <summary>How far the nearest doorway is (metres, flat); 99 when none is within ~4 m (callers only test
    /// under 3 m). Uses the population's door grid: walking every door, reading each position from the engine,
    /// three times per follower evaluation was most of "(group follow)" (2026-12-16 benchmark).</summary>
    float NearestDoorDist(Vector3 at)
    {
        float best = 99;
        if (!Population.HasDoorGrid)
        {
            foreach (var dn in Facility.Doors)
            {
                var dp0 = dn.GlobalPosition; if (Mathf.Abs(dp0.Y - at.Y) > 2.5f) continue;
                float d0 = new Vector2(dp0.X - at.X, dp0.Z - at.Z).Length(); if (d0 < best) best = d0;
            }
            return best;
        }
        foreach (int i in Population.DoorsNear(at, at, 4f))
        {
            var dp = Population.DoorPos(i); if (Mathf.Abs(dp.Y - at.Y) > 2.5f) continue;
            float d = new Vector2(dp.X - at.X, dp.Z - at.Z).Length(); if (d < best) best = d;
        }
        return best;
    }

    /// <summary>A doorway lies on the way from a to b (its centre within 0.9 m of the line, strictly between).</summary>
    bool DoorOnLine(Vector3 a, Vector3 b)
    {
        var a2 = new Vector2(a.X, a.Z); var ab = new Vector2(b.X, b.Z) - a2; float len2 = ab.LengthSquared();
        if (len2 < 0.04f) return false;
        if (!Population.HasDoorGrid)
        {
            foreach (var dn in Facility.Doors)
            {
                var dp0 = dn.GlobalPosition; if (Mathf.Abs(dp0.Y - a.Y) > 2.5f) continue;
                var rel0 = new Vector2(dp0.X, dp0.Z) - a2; float t0 = rel0.Dot(ab) / len2;
                if (t0 > 0.05f && t0 < 0.95f && (rel0 - ab * t0).Length() < 0.9f) return true;
            }
            return false;
        }
        foreach (int i in Population.DoorsNear(a, b, 1f))
        {
            var dp = Population.DoorPos(i); if (Mathf.Abs(dp.Y - a.Y) > 2.5f) continue;
            var rel = new Vector2(dp.X, dp.Z) - a2;
            float t = rel.Dot(ab) / len2;
            if (t <= 0.05f || t >= 0.95f) continue;
            if ((rel - ab * t).Length() < 0.9f) return true;
        }
        return false;
    }

    /// <summary>Walking into something for a second: stand off for one, and take the route next time.</summary>
    float StuckCheck(float speed)
    {
        if (P.DistanceTo(_lastPos) < 0.005f && CurrSpeed > 0.005f)
        {
            if (++_stuckTimer > 70) { _stuckTimer = 0; _gBackoff = 70; _gSees = false; _gEval = 70; _route.Clear(); }
        }
        else _stuckTimer = 0;
        _lastPos = P;
        return speed;
    }

    float _waitFor;
    /// <summary>A tesla gate or one of 106's holes close by: the follower goes by the route (Walk waits for
    /// the gate and steps round holes) instead of straight for its place.</summary>
    bool NearHazard()
    {
        foreach (var g in ScpcbD.Game.Events.EventSystem.TeslaGates)
        {
            var rel = P - g.Centre;
            if (Mathf.Abs(rel.Y) < 2.5f && Mathf.Abs(rel.Dot(g.Along)) < 5f && Mathf.Abs(rel.Dot(g.Along.Cross(Vector3.Up))) < 3.5f) return true;
        }
        if (Role is HumanRole.Scientist or HumanRole.Guard)
            foreach (var h in ScpcbD.Game.Events.EventSystem.Sinkholes)
                if (Mathf.Abs(h.Y - P.Y) < 2.5f && new Vector2(P.X - h.X, P.Z - h.Z).Length() < 3f * K) return true;
        return false;
    }

    /// <summary>A leader slows for followers who have fallen behind, and stops for one well back (for
    /// up to 5 s at a time: one stuck for good drops out at LeaveRange instead).</summary>
    ulong _waitSince;
    float LeaderPace(float want)
    {
        if (want <= 0) return want;
        float lag = 0;
        if (Group is not { } g) { if (!WardFollows) return want; lag = _ward!.P.DistanceTo(P); }   // a scientist being taken out
        else if (g.Leader != this) return want;
        else foreach (var m in g.Members) if (m != this && IsInstanceValid(m)) lag = Mathf.Max(lag, m.P.DistanceTo(P));
        if (OnContain)   // in a hurry, and they run with it; a few seconds for those who fell behind (by the clock: far from the player it's asked a few times a second only), none when it's nearly there
        {
            if (lag <= 9) _waitSince = 0; else if (lag > 12 && _waitSince == 0) _waitSince = Now;
            bool there = _job is { } j && _jobStep < j.Steps.Count && j.Steps[_jobStep].At is { } at && P.DistanceTo(at) < 7;
            return there ? want : _waitSince > 0 && Now - _waitSince < 210 ? 0 : lag > 6 ? want * 0.6f : want;
        }
        if (lag > 7 && _waitFor < 70 * 5) { _waitFor++; return 0; }
        if (lag <= 7) _waitFor = Mathf.Max(0, _waitFor - 2);
        if (lag > 3.5f) return want * 0.6f;
        return want * 0.9f;
    }

    /// <summary>A group-mate still on the near side of the door just passed (<paramref name="from"/>: the way
    /// it was come through): don't shut it on them.</summary>
    bool GroupMateBehind(Vector3 door, Vector3 from) => Group is { } g && g.Members.Any(m =>
    {
        if (m == this || !IsInstanceValid(m) || m.Down) return false;
        var rel = m.P - door; rel.Y = 0;
        return rel.Length() < 12 && rel.Dot(from) >= 0;
    });
}
