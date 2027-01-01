using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World.Npcs;
using Ax = ScpcbD.Annex.Annex;
using ScpcbD.Annex;

namespace ScpcbD.Game;

public partial class GameRoot
{
    static readonly string[] _contain = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--containtest="))?[14..].Split(',') ?? System.Array.Empty<string>();
    readonly Dictionary<string, (List<NpcHuman> squad, string last, int outAt, bool was)> _ct = new();
    readonly List<(string, Vector3)> _ctReach = new();
    NpcHuman? _ctWalker;
    /// <summary>How far it is on foot with every door open to them (the nearest rooms can be a long way round).</summary>
    float WalkTo(Vector3 from, Vector3 to)
    {
        if (_ctWalker == null) { _ctWalker = Population.SpawnTest(HumanRole.Guard, from, "walker", false); if (_ctWalker == null) return 0; _ctWalker.KeyLevel = 5; }
        Population.TestFreshBudget(); if (Population.Route(_ctWalker, from, to) is { Count: > 0 } r) { float w = from.DistanceTo(r[0]); for (int k = 1; k < r.Count; k++) w += r[k - 1].DistanceTo(r[k]); return w + r[^1].DistanceTo(to) * 10; }
        return 9999;
    }

    /// <summary>--containtest=017,054,173,106 [--containsquad=3] [--containat=ROOMS] [--again=SECONDS] [--rep079=N]: nobody else in the facility; each of these let
    /// out, a squad of guards a room or two away who have seen it. Logs what they do until it's in, and it getting out again. Ends when all of them have been in (and out again, with --again).</summary>
    void ContainTest()
    {
        if (_contain.Length == 0) return;
        ScpcbD.Player.PlayerController.GodMode = true; if (_frames > 400) _player.PlayingDead = true;
        int size = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--containsquad=")) is { } cs ? int.Parse(cs[15..]) : 3;
        if (_frames == 100 && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--rep079=")) is { } rp) AnnexScp079.Stand(int.Parse(rp[9..]));
        bool Loose(string n) => n == "173" ? Scp173 is { Idle: < 3 } : n == "106" ? !WorldState.Contained106 : Ax.Current?.Modules.Find(m => m.Number == n) is { } lm && (lm.AtLarge == true || lm is Scp037 { Failing: true });
        if (_frames == 420) foreach (var n in _contain) if (Ax.Current?.Modules.Find(x => x.Number == n) is { } m0) { if (m0.Entrance != null) { m0.Entrance.Locked = false; m0.Entrance.Open = true; } if (m0.CanBreach) m0.ForceBreach(); m0.OutTest(); }
        if (_frames == 600)
            foreach (var n in _contain)
            {
                var m = Ax.Current?.Modules.Find(x => x.Number == n); Vector3 at;
                if (n == "173") at = Scp173!.GlobalPosition; else if (n == "106") { var r6 = _facility.FindRoom("room106")!; at = Units.FromBlitz(r6.X, 0.3f, r6.Z); }
                else if (m == null) { GD.Print($"[ct] no SCP-{n} on this map"); continue; }
                else at = m.W(new Vector3(0, 0.3f, -2.5f));
                int skip = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--containat=")) is { } ca ? int.Parse(ca[12..]) : 1;
                var room = _facility.Layout.Rooms.Where(r => !Population.IsScpRoom(r) && Mathf.Abs(Units.FromBlitz(r.X, r.Y, r.Z).Y - at.Y) < 3 && Units.FromBlitz(r.X, r.Y, r.Z).DistanceTo(at) > 12).OrderBy(r => Units.FromBlitz(r.X, r.Y, r.Z).DistanceTo(at)).Skip(skip).Take(40).Select(r => (r, c: Population.NearestNav(Units.FromBlitz(r.X, r.Y, r.Z) + Vector3.Up * 0.3f, _ => true) ?? Units.FromBlitz(r.X, r.Y, r.Z))).Select(x => (x.r, w: WalkTo(x.c, at))).OrderBy(x => x.w).First().r;
                var c = Population.NearestNav(Units.FromBlitz(room.X, room.Y, room.Z) + Vector3.Up * 0.3f, _ => true) ?? Units.FromBlitz(room.X, room.Y, room.Z);
                // (the nearest room can be half the site away on foot: the last 22 m of the way from it, then)
                if (_ctWalker != null && n != "173") { Population.TestFreshBudget(); if (Population.Route(_ctWalker, c, at) is { Count: > 1 } way) { float back = 0; int k = way.Count - 1; while (k > 0 && back < 22) { back += way[k].DistanceTo(way[k - 1]); k--; } if (way[^1].DistanceTo(at) < 4 && way[k].DistanceTo(at) > 6) c = way[k]; } }
                var sq = new List<NpcHuman>();
                for (int i = 0; i < size; i++) if (Population.SpawnTest(HumanRole.Guard, c + new Vector3(i * 0.7f - 0.7f, 0.1f, (i % 2) * 0.7f), $"g{n}-{i}", false) is { } h) sq.Add(h);
                _ct[n] = (sq, "", 0, false); GD.Print($"[ct] SCP-{n} let out (loose {Loose(n)}), {sq.Count} guards in {room.Template.Name}, {c.DistanceTo(at):0} m off, {WalkTo(c, at):0} m on foot");
                if (n == "173" && _facility.Layout.Rooms.Where(r => r != room && Mathf.Abs(r.Y - room.Y) < 100).OrderBy(r => Units.FromBlitz(r.X, r.Y, r.Z).DistanceTo(c)).First() is { } by) { Scp173!.PlaceAt(new Vector3(by.X, by.Y + 0.3f, by.Z)); Scp173.Idle = 0; Scp173.ModelVisible = true; if (_events.Find("alarm") is { } al) { al.State = Mathf.Max(al.State, 2000); al.State2 = 1; } } _ctReach.Add((n, c));
            }
        if (_frames == 600 && _ctWalker != null) { _ctWalker.QueueFree(); _ctWalker = null; }
        if (_frames == 800)
            foreach (var (n, c) in _ctReach)
            {
                var g = _ct[n].squad.Find(h => IsInstanceValid(h)); if (g == null) continue; int k = g.KeyLevel; g.KeyLevel = 5;
                var j = n == "106" ? ScpcbD.Game.Events.EventSystem.Current?.Femur(g) : Ax.Current?.Modules.Find(x => x.Number == n)?.Recontain(g); if (j == null) GD.Print($"[ct] reach {n}: nothing to be done now");
                else for (int i = 0; i < j.Steps.Count; i++) if ((j.Steps[i].At ?? j.Steps[i].Target?.Invoke()) is { } to) GD.Print($"[ct] reach {n} (door {(Ax.Current?.Modules.Find(x => x.Number == n)?.Entrance is { } en ? $"#{en.Data.Index} at {en.GlobalPosition:0.0} locked {en.Locked} open {en.Open} key {en.Data.KeyCard}" : "-")}) step {i + 1} at {to:0.0} in the room {Ax.Current?.Modules.Find(x => x.Number == n)?.L(to):0.0}: {Population.ReachTest(g, c, to)}");
                if (n == "106" && CmdArgs.All.Contains("--points")) Population.DumpPoints(g, j?.Steps[0].At ?? c, 26);
                g.KeyLevel = k;
            }
        if (_frames < 620 || _frames % 70 != 0) return;
        foreach (var (n, (sq, last, outAt, was)) in _ct.ToList())
        {
            bool loose = Loose(n); var lead = sq.Find(h => IsInstanceValid(h) && h.OnContainJob) ?? sq.Find(h => IsInstanceValid(h) && h.IsGroupLeader && !h.IsDead) ?? sq.Find(h => IsInstanceValid(h) && !h.IsDead);
            if (loose && _frames is > 690 && _frames % 1400 == 0 && !sq.Exists(h => IsInstanceValid(h) && !h.IsDead && h.OnContainJob)) lead?.TestReport(n);
            if (_frames == 700) lead?.TestReport(n);
            string now = $"{(loose ? "loose" : "IN")} alive {sq.Count(h => IsInstanceValid(h) && !h.IsDead)} {lead?.ContainState} at {lead?.GlobalPosition.ToString("0.0")}";
            if (n == "173" && _frames % 350 == 0 && Scp173 is { } st && lead != null) GD.Print($"[ct] {_frames / 70}s 173 itself: idle {st.Idle} at {st.GlobalPosition:0.0} {lead.GlobalPosition.DistanceTo(st.GlobalPosition):0.0} m off, shown {st.Visible}/{st.ModelVisible}, seen by {string.Join(" ", sq.Where(h => IsInstanceValid(h) && !h.IsDead && h.CanSee(st.GlobalPosition)).Select(h => h.Name + ":" + h.GoalTactic))} listed {lead.ScpListed(st)} touch {lead.TouchLog}");
            string mates = string.Join(" ", sq.Where(h => h != lead && IsInstanceValid(h)).Select(h => $"[{h.Name} {(h.IsDead ? "dead" : h.WatchState)} {h.GlobalPosition.DistanceTo(lead?.GlobalPosition ?? Vector3.Zero):0.0}m]"));
            if (_frames % 700 == 0 && lead is { OnContainJob: true }) foreach (var h in sq) if (h != lead && IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(lead.GlobalPosition) is > 9 and < 40) GD.Print($"[ct] {_frames / 70}s {h.Name} behind at {h.GlobalPosition:0.0} {h.GoalTactic}: {Population.ReachTest(h, h.GlobalPosition, lead.GlobalPosition)}");
            string key = now[..System.Math.Max(0, now.IndexOf(" fear", System.StringComparison.Ordinal) is var k && k > 0 ? k : now.Length)];
            if (key != last && _frames % 350 == 0 || (key + last) is { } kk && kk.Contains("step") && System.Text.RegularExpressions.Regex.Match(key, "job.*squad \\d").Value != System.Text.RegularExpressions.Regex.Match(last, "job.*squad \\d").Value) GD.Print($"[ct] {_frames / 70}s {n}: {now} {mates} | {Ax.Current?.Modules.Find(x => x.Number == n)?.Describe()}");
            if (was && !loose) GD.Print($"[ct] {_frames / 70}s *** SCP-{n} CONTAINED");
            if (!was && loose && outAt > 0) GD.Print($"[ct] {_frames / 70}s *** SCP-{n} OUT AGAIN");
            _ct[n] = (sq, key, was && !loose ? _frames : outAt, loose);
        }
        if (_frames % 2100 == 0) GD.Print($"[ct] {_frames / 70}s {Recontainment.Describe()}");
        if (_ct.Count > 0 && _ct.Values.All(c => c.outAt > 0 && !c.was && _frames > c.outAt + 350) && !CmdArgs.All.Any(x => x.StartsWith("--again="))) { GD.Print($"[ct] {_frames / 70}s all in: done"); GetTree().Quit(); }
    }
}
