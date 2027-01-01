using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Remembering and planning (user 2026-12-29: NPCs "as smart as the player", first step). People keep in mind what they
/// have seen on the way - keycards, guns, first aid, gear, bodies nobody has searched, a guard, rooms where something
/// was killing people - and go back for it when they need it, instead of searching room after room at random:
///  - the way out needs a better card: the nearest one they remember, a body that may have one, SCP-914 for a scientist
///    who knows where it is, or a guard they saw;
///  - hurt: the first aid kit they carry is used, or a remembered one fetched;
///  - Class-D (and frightened scientists) without a gun go back for one they saw.
/// They only know what they saw: something taken since is found gone. People who join up tell each other.
/// A plan only takes them to the place; picking up, searching a body and the machines are the ordinary code there.
/// </summary>
public partial class NpcHuman
{
    // ---------------------------------------------------------------- what's lying about, by place (shared by everyone)

    const float UsefulCell = 10f;
    static readonly Dictionary<(int, int), List<ItemNode>> _useful = new();
    static readonly Stack<List<ItemNode>> _usefulSpare = new();
    static ulong _usefulNext; static Facility? _usefulOf;

    static bool Useful(string t) => CardLevel(t) > 0 || KitOf(t) != Kit.None || ScpcbD.World.Guns.IsGun(t);

    /// <summary>The loose cards, guns and gear of the map in 10 m cells, sorted out once a second for everyone (each
    /// person used to go through all the map's items on their own).</summary>
    Dictionary<(int, int), List<ItemNode>> UsefulItems()
    {
        ulong now = ScpcbD.Core.Tick.Frame;
        if (_usefulOf == Facility && now < _usefulNext && _usefulNext - now <= 70) return _useful;
        _usefulOf = Facility; _usefulNext = now + 70;
        foreach (var l in _useful.Values) { l.Clear(); _usefulSpare.Push(l); }
        _useful.Clear();
        foreach (var it in Facility.Items)
        {
            if (!IsInstanceValid(it) || it.Data.Picked || !Useful(it.Data.TempName)) continue;
            var at = it.At; var c = ((int)Mathf.Floor(at.X / UsefulCell), (int)Mathf.Floor(at.Z / UsefulCell));
            if (!_useful.TryGetValue(c, out var l)) _useful[c] = l = _usefulSpare.Count > 0 ? _usefulSpare.Pop() : new();
            l.Add(it);
        }
        return _useful;
    }

    static readonly List<ItemNode> _nearItems = new();
    /// <summary>The useful loose items in the cells round this person (up to 10 m off for certain). Reused list.</summary>
    List<ItemNode> UsefulNear()
    {
        _nearItems.Clear();
        var map = UsefulItems(); var p = P;
        int cx = (int)Mathf.Floor(p.X / UsefulCell), cz = (int)Mathf.Floor(p.Z / UsefulCell);
        for (int i = cx - 1; i <= cx + 1; i++)
            for (int j = cz - 1; j <= cz + 1; j++)
                if (map.TryGetValue((i, j), out var l)) _nearItems.AddRange(l);
        return _nearItems;
    }

    // ---------------------------------------------------------------- memory

    /// <summary>Saved: ids of the things it remembers seeing.</summary>
    public string SeenItems = "";
    string _seenParsed = "";
    readonly Dictionary<ItemNode, (Vector3 at, ulong when)> _recall = new();
    readonly Dictionary<NpcHuman, (Vector3 at, ulong when)> _bodies = new();
    readonly HashSet<NpcHuman> _bodiesDone = new();
    readonly Dictionary<RoomInstance, ulong> _danger = new();
    Vector3? _guardAt; ulong _guardWhen;
    const int RecallMax = 24;
    const ulong RecallTicks = 70 * 60 * 15, DangerTicks = 70 * 90;
    static bool PlanLog => PopLog || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--planlog") >= 0;
    /// <summary>--noplan: as before 2026-12-29, for comparing.</summary>
    static readonly bool NoPlan = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--noplan") >= 0;

    int _rememberCd = System.Random.Shared.Next(4);

    /// <summary>From Perceive, every fourth look: what lies in sight within 10 m, bodies, and where a guard was.</summary>
    void Remember(Vector3 eye)
    {
        if (NoPlan || !Autonomous || --_rememberCd > 0) return;
        _rememberCd = 4;
        ulong now = ScpcbD.Core.Tick.Frame;
        if (!ReferenceEquals(SeenItems, _seenParsed)) RecallSaved(now);
        bool changed = false;
        foreach (var it in UsefulNear())
        {
            if (!GodotObject.IsInstanceValid(it) || _recall.ContainsKey(it) || !it.Visible) continue;   // (taken away since it was listed)
            var at = it.At;
            if (at.DistanceTo(P) > 10 || Mathf.Abs(at.Y - P.Y) > 3 || !LineOfSight(eye, at + Vector3.Up * 0.2f)) continue;
            _recall[it] = (at, now); changed = true;
            if (PlanLog) GD.Print($"[SAW] {Name} ({Role}) notes a {it.Data.TempName} in {Population.RoomAt(at)?.Template.Name ?? "?"}");
        }
        if (_recall.Count > RecallMax) { _recall.Remove(_recall.OrderBy(k => k.Value.when).First().Key); changed = true; }
        if (changed) SaveRecall();
        foreach (var h in _seen)
        {
            if (h.Role == HumanRole.Guard && !h.Down) { _guardAt = h.At; _guardWhen = now; }
            if (Role == HumanRole.ClassD && h.Down && !_bodiesDone.Contains(h) && !_bodies.ContainsKey(h) && WorthSearching(h)) _bodies[h] = (h.At, now);
        }
    }

    /// <summary>Something on them this person would take (as FindLoot): people went one after another to bodies already
    /// emptied, or whose card lay beside them (2026-12-29: 52 trips in a run, one of them for anything).</summary>
    bool WorthSearching(ILootable l) { if (!l.CanLoot) return false; foreach (var it in l.LootPack) if (IsInstanceValid(it) && Wants(it)) return true; return false; }

    void SaveRecall() => SeenItems = _seenParsed = string.Join(",", _recall.Keys.Where(k => IsInstanceValid(k)).Select(k => k.Data.Id.ToString(CultureInfo.InvariantCulture)));

    /// <summary>After a load: the ids back to the items themselves.</summary>
    void RecallSaved(ulong now)
    {
        _recall.Clear();
        var ids = new HashSet<int>();
        foreach (var s in SeenItems.Split(',', System.StringSplitOptions.RemoveEmptyEntries)) if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) ids.Add(v);
        if (ids.Count > 0) foreach (var it in Facility.Items) if (IsInstanceValid(it) && ids.Contains(it.Data.Id)) _recall[it] = (it.At, now);
        SaveRecall();
    }

    /// <summary>Something here was killing people: for a minute and a half they'd rather go another way.</summary>
    void RememberDanger(Vector3 at)
    {
        if (NoPlan || Population.RoomAt(at) is not { } r) return;
        if (PlanLog && !_danger.ContainsKey(r)) GD.Print($"[DANGER] {Name} ({Role}) will keep out of {r.Template.Name}");
        _danger[r] = ScpcbD.Core.Tick.Frame + DangerTicks;
    }
    public bool RemembersDanger(RoomInstance r) => _danger.Count > 0 && _danger.TryGetValue(r, out var until) && ScpcbD.Core.Tick.Frame < until;

    /// <summary>People who join up tell each other what they've seen.</summary>
    void Tell(NpcHuman o)
    {
        if (NoPlan) return;
        int n = 0;
        foreach (var (k, v) in _recall) if (IsInstanceValid(k) && o._recall.Count < RecallMax && o._recall.TryAdd(k, v)) n++;
        foreach (var (k, v) in _danger) if (!o._danger.TryGetValue(k, out var u) || u < v) o._danger[k] = v;
        if (n == 0) return;
        o.SaveRecall();
        if (PlanLog) GD.Print($"[TOLD] {Name} tells {o.Name} about {n} things");
    }

    // ---------------------------------------------------------------- first aid

    int _treat;

    /// <summary>Hurt, out of danger and carrying first aid: a few seconds seeing to it. True while at it.</summary>
    bool TreatSelf()
    {
        using var __lp = ScpcbD.Core.LoadProf.T("d.TreatSelf");
        if (_treat > 0) return true;
        if (NoPlan || Health >= 60 || Health <= 0 || _hasThreat || Is035 || Undying || _goal is Goal.Counter or Goal.Flee) return false;
        if (FirstAid() == null) return false;
        _treat = 70 * 4; _route.Clear();
        return true;
    }
    ItemNode? FirstAid() { foreach (var i in Pack) if (IsInstanceValid(i) && KitOf(i.Data.TempName) == Kit.Medkit) return i; return null; }

    /// <summary>A tick of it (from Act); dropped as soon as something comes at them.</summary>
    bool TreatTick()
    {
        if (_treat <= 0) return false;
        if (_hasThreat || Down || _goal is Goal.Flee or Goal.Fight or Goal.Shoot or Goal.Counter or Goal.Surrender) { _treat = 0; return false; }
        if (--_treat > 0) return true;
        if (FirstAid() is { } kit)
        {
            Pack.Remove(kit); Facility.RemoveItem(kit);
            Health = Mathf.Min(MaxHealth, Health + 55);
            if (PlanLog) GD.Print($"[AID] {Name} ({Role}) uses first aid: {Health:0} health");
        }
        return false;
    }

    // ---------------------------------------------------------------- planning

    Vector3 _recallAt; ItemNode? _recallItem; NpcHuman? _recallBody; string _recallWhy = "";
    ulong _planNext;
    readonly Dictionary<string, ulong> _planFailed = new();

    /// <summary>
    /// Weighs everything they remember that would help against how far off it is, and sets out for the best they can get
    /// to. A point is worth about two metres of walking. True when they set out.
    /// </summary>
    bool DecidePlan()
    {
        using var __lp = ScpcbD.Core.LoadProf.T("d.DecidePlan");
        if (NoPlan || Role == HumanRole.Guard || InParty || Detained || Chamber != null || Group is { } g && g.Leader != this) return false;
        ulong now = ScpcbD.Core.Tick.Frame;
        if (now < _planNext) return false;
        _planNext = now + 140;

        // what the way out needs: a card for the door that cut it (0: not cut by a card door)
        int need = _cutDoor is { } cd && IsInstanceValid(cd) && !cd.Locked && !cd.Open && cd.Data.Code == "" && cd.Data.KeyCard > KeyLevel ? cd.Data.KeyCard : 0;
        bool cut = _cutDoor != null;
        var opts = new List<(float score, string key, string why, Vector3 at, ItemNode? it, NpcHuman? body)>();
        void Add(float worth, string key, string why, Vector3 at, ItemNode? it = null, NpcHuman? body = null)
        {
            if (_planFailed.TryGetValue(key, out var until) && now < until) return;
            float d = P.DistanceTo(at);
            if (Population.RoomAt(at) is { } r && RemembersDanger(r)) worth -= 40;
            if (worth - d * 0.5f is > 0 and var s) opts.Add((s, key, why, at, it, body));
        }

        List<ItemNode>? stale = null;
        foreach (var (it, (at, when)) in _recall)
        {
            if (!IsInstanceValid(it) || now - when > RecallTicks || Pack.Contains(it)) { (stale ??= new()).Add(it); continue; }
            var t = it.Data.TempName;
            int lvl = CardLevel(t);
            if (lvl > KeyLevel) Add(need > 0 ? lvl >= need ? 110 : 60 : cut ? 50 : 18, "i" + it.Data.Id, $"a {t}", at, it);
            else if (KitOf(t) is var k && k == Kit.Medkit && !Carries(k)) Add(Health < 60 ? 90 : 12, "i" + it.Data.Id, "first aid", at, it);
            else if (k != Kit.None && k != Kit.Medkit && !Carries(k)) Add(12, "i" + it.Data.Id, $"a {t}", at, it);
            else if (ScpcbD.World.Guns.IsGun(t) && !HasGun && (Role == HumanRole.ClassD || Fear > 20)) Add(35, "i" + it.Data.Id, "a gun", at, it);
        }
        if (stale != null) { foreach (var it in stale) _recall.Remove(it); SaveRecall(); }

        if (Role == HumanRole.ClassD)
        {
            List<NpcHuman>? gone = null;
            foreach (var (b, (at, when)) in _bodies)
            {
                if (!IsInstanceValid(b) || now - when > RecallTicks) { (gone ??= new()).Add(b); continue; }
                if (LootClaimed(b) || BodyClaimed(b)) continue;   // somebody's on the way there already (never crowd: user 2026-12-08)
                // staff carry cards; one of their own, less likely
                Add((b.Role == HumanRole.ClassD ? 15 : 40) + (need > 0 || cut ? 30 : 0), "b" + b.Iid, $"{b.DisplayName}'s body", at, null, b);
            }
            if (gone != null) foreach (var b in gone) _bodies.Remove(b);
        }
        else if (Role == HumanRole.Scientist && cut)
        {
            // staff know what SCP-914 is for: a card a level or two short is worth the trip (its planner takes over there)
            if (need > 0 && KeyLevel > 0 && need - KeyLevel <= 2 && Pack.Any(i => IsInstanceValid(i) && CardLevel(i.Data.TempName) > 0))
                foreach (var r in Population.AllRooms)
                    if (r.Template.Name == "914" && KnowsRoom(r) && Population.WayInto(this, r) is { reach: true } w) { Add(80, "914", "SCP-914", w.at); break; }
            // a guard gets staff out through the checkpoints
            if (_guardAt is { } ga && now - _guardWhen < 70 * 60 * 5) Add(75, "guard", "the guard they saw", ga);
        }
        if (opts.Count == 0) return false;

        opts.Sort((a, b) => b.score.CompareTo(a.score));
        int tries = 0;
        foreach (var o in opts)
        {
            if (++tries > 4) break;
            if (P.DistanceTo(o.at) < 2.5f && o.it == null) { _planFailed[o.key] = now + 70 * 120; continue; }
            if (o.it != null && (FetchClaimed(o.it) || All.Exists(h => h != this && h._goal == Goal.Recall && h._recallItem == o.it))) continue;
            if (!Population.Reach(this, P, o.at).reach) { _planFailed[o.key] = now + 70 * 45; continue; }
            int denied = Population.BudgetDenied;
            var was = _goal;
            SetGoal(Goal.Recall);
            if (!PlanTo(o.at) || _route.Count == 0)
            {
                // no way there after all; or no search left this tick, and then it's asked again
                if (Population.BudgetDenied == denied && _plansThisTick <= 12) _planFailed[o.key] = now + 70 * 45;
                SetGoal(was == Goal.Recall ? Goal.Idle : was);
                return false;
            }
            _recallAt = o.at; _recallItem = o.it; _recallBody = o.body; _recallWhy = o.why;
            _planFailed[o.key] = now + 70 * 60;   // (not the same trip again and again)
            if (PlanLog) GD.Print($"[PLAN] {Name} ({Role}, key {KeyLevel}, hp {Health:0}{(need > 0 ? $", way out needs {need}" : cut ? ", way out cut" : "")}) goes back for {o.why}, {P.DistanceTo(o.at):0} m");
            return true;
        }
        return false;
    }

    bool BodyClaimed(NpcHuman b) { foreach (var h in All) if (h != this && h._goal == Goal.Recall && h._recallBody == b) return true; return false; }
    /// <summary>Test (--schurt).</summary>
    public void TestHurt(float health) { Health = health; Fear = 0; _thinkTimer = 0; }

    /// <summary>Goal.Recall: on the way to something remembered. In sight of the place, the ordinary code takes over.</summary>
    float ActRecall()
    {
        float d = new Vector2(_recallAt.X - P.X, _recallAt.Z - P.Z).Length();
        bool there = d < 1.5f || d < 5f && LineOfSight(P + Vector3.Up * 1.5f, _recallAt + Vector3.Up * 0.3f);
        if (!there && _route.Count > 0) return Walk();
        if (!there) { if (PlanLog) GD.Print($"[PLAN] {Name} didn't get to {_recallWhy} ({d:0.0} m short)"); SetGoal(Goal.Idle, 35); return 0; }
        _thinkTimer = 0;
        if (_recallItem is { } it)
        {
            bool still = IsInstanceValid(it) && !it.Data.Picked && it.At.DistanceTo(_recallAt) < 3;
            _recall.Remove(it); SaveRecall(); _recallItem = null;
            if (still)
            {
                SetGoal(Goal.Fetch); _fetch = it;
                if (!PlanTo(it.GlobalPosition)) { _route.Clear(); _route.Add(it.GlobalPosition); _routeGoal = it.GlobalPosition; }
                return 0;
            }
            if (PlanLog) GD.Print($"[PLAN] {Name} finds {_recallWhy} gone");
        }
        if (_recallBody is { } b) { _bodies.Remove(b); _bodiesDone.Add(b); _recallBody = null; }
        if (_recallWhy == "SCP-914") _stationCd = 0;
        if (_recallWhy == "the guard they saw") _guardAt = null;
        SetGoal(Goal.Idle);
        return 0;
    }
}
