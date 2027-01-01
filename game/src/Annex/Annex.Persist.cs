using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// Annex state a save carries besides the player's afflictions (user 2026-12-19, after the save/load state dump showed
/// loose SCPs back in their cells and breach timers re-rolled on every load):
///  - which SCPs were out, and where (Modules/Kept.cs, or the module's own SaveLive; user 2026-12-27). From a save older than
///    that, a module that was loose is broken out again on load (ForceBreach: it leaves its cell again);
///  - their schedules: breach, escape and event timers, so a reload neither brings a breach forward nor puts it off.
/// The module's own randomness is seeded from the map seed (Annex.BuildInGrid), so everything else a module rolls when it
/// builds (codes, hats, which way things start) comes out the same on a load as in the new game.
/// The table names private fields: SaveState warns about any name that no longer exists.
/// </summary>
public partial class Annex
{
    static object? F(AnnexModule m, string field) => m.GetType().GetField(field, AnyField)?.GetValue(m);
    static bool B(AnnexModule m, string field) => F(m, field) is true;
    static string E(AnnexModule m, string field) => F(m, field)?.ToString() ?? "";

    /// <summary>Is the SCP out of its cell now (only clearly loose states: never dead, home or asleep ones).</summary>
    static readonly Dictionary<string, Func<AnnexModule, bool>> OutNow = new()
    {
        ["017"] = m => B(m, "_out"),
        ["023"] = m => B(m, "_loose"),
        ["027"] = m => B(m, "_open"),
        ["053"] = m => B(m, "_loose") && !B(m, "_dead"),
        ["054"] = m => B(m, "_breached"),
        ["058"] = m => E(m, "_state") is "Breaking" or "Hunting" or "Pinned",
        ["059"] = m => B(m, "_breached") && !B(m, "_dead"),
        ["070"] = m => E(m, "_st") is "Stirring" or "Out" or "Eating",
        ["075"] = m => E(m, "_st") is "Awake",
        ["088"] = m => E(m, "_s") is "Rising" or "Roam",
    };

    internal static bool? IsOut(AnnexModule m) => m.Number != "027" && OutNow.TryGetValue(m.Number, out var f) ? f(m) : null;

    bool _loaded;   // this annex came from a save

    /// <summary>Schedule fields (plain numbers) carried across a load.</summary>
    static readonly Dictionary<string, string[]> Schedules = new()
    {
        ["011"] = new[] { "_emergeIn" },
        ["014"] = new[] { "_spring" },
        ["015"] = new[] { "_growT", "_spreadT" },
        ["016"] = new[] { "_zeroT" },
        ["025"] = new[] { "_scarfPlaced" },   // placed on its first tick: without this every load added another scarf
        ["031"] = new[] { "_growT" },
        ["033"] = new[] { "_markT" },
        ["039"] = new[] { "_sabT" },
        ["041"] = new[] { "_nextOut", "_wants" },
        ["044"] = new[] { "_tripT" },
        ["048"] = new[] { "_slipT" },
        ["052"] = new[] { "_minutes" },
        ["053"] = new[] { "_breachT" },
        ["054"] = new[] { "_breachT" },
        ["058"] = new[] { "_timer" },
        ["059"] = new[] { "_breachT" },
        ["069"] = new[] { "_errandAt" },
        ["072"] = new[] { "_flickerT" },
        ["074"] = new[] { "_iwuT" },
        ["077"] = new[] { "_timer" },
        ["081"] = new[] { "_ratSpawnT" },
        ["084"] = new[] { "_flickT" },
        ["088"] = new[] { "_tripAt" },
        ["090"] = new[] { "_nextAlign" },
        ["094"] = new[] { "_npcT" },
        ["097"] = new[] { "_creepT" },
        ["098"] = new[] { "_ambushT" },
    };

    public void SaveState(Dictionary<string, string> into)
    {
        var c = CultureInfo.InvariantCulture;
        int n0 = into.Count;
        AnnexAble.SaveState(into);   // Omega-7: SCP-105 and SCP-076-2
        AnnexScp079.SaveState(into);
        foreach (var m in Modules)
        {
            if (OutNow.TryGetValue(m.Number, out var isOut) && isOut(m)) into[$"AnnexOut.{m.Number}"] = "1";
            long q = System.Diagnostics.Stopwatch.GetTimestamp(); m.SaveLive(into); double qms = (System.Diagnostics.Stopwatch.GetTimestamp() - q) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; if (qms > 3 && ScpcbD.Core.CmdArgs.All.Contains("--savetiming")) GD.Print($"save timing: SCP-{m.Number} {qms:0} ms");
            SaveStaff(m, into);
            if (!Schedules.TryGetValue(m.Number, out var fields)) continue;
            foreach (var name in fields)
            {
                var f = m.GetType().GetField(name, AnyField);
                if (f == null) { GD.PushWarning($"[annex] save: SCP-{m.Number} has no field {name}"); continue; }
                if (f.GetValue(m) is { } v) into[$"AnnexS.{m.Number}.{name}"] = Convert.ToString(v, c) ?? "";
            }
        }
        foreach (var ev in EventRooms) ev.SaveLive(into);
        Recontainment.Save(into);
        OutReport("save");
        GD.Print($"[annex] save: {into.Count - n0} state values ({Modules.Count} modules)");
    }

    /// <summary>A load (after LoadAfflictions, before the first annex tick): schedules back, then loose SCPs out again.</summary>
    public void LoadState(Dictionary<string, string> from)
    {
        var c = CultureInfo.InvariantCulture;
        int restored = 0, broken = 0;
        _loaded = true;
        AnnexAble.LoadState(from);
        AnnexScp079.LoadState(from);
        foreach (var m in Modules)
        {
            if (Schedules.TryGetValue(m.Number, out var fields))
                foreach (var name in fields)
                {
                    if (!from.TryGetValue($"AnnexS.{m.Number}.{name}", out var v) || m.GetType().GetField(name, AnyField) is not { } f) continue;
                    try { f.SetValue(m, Convert.ChangeType(v, f.FieldType, c)); restored++; }
                    catch (Exception e) { GD.PushWarning($"[annex] load: SCP-{m.Number}.{name}: {e.Message}"); }
                }
            // breached when saved (a save from before SCPs kept their place, Modules/Kept.cs): out again (ForceBreach after the schedules, which it would otherwise be overwritten by)
            if (from.ContainsKey($"AnnexOut.{m.Number}") && !from.ContainsKey(Live.Key(m.Number)) && OutNow.TryGetValue(m.Number, out var isOut) && !isOut(m) && m.CanBreach && m.ForceBreach()) broken++;
            try { m.LoadLive(from); }
            catch (Exception e) { GD.PushWarning($"[annex] load: SCP-{m.Number} live state: {e.Message}"); }
        }
        foreach (var ev in EventRooms) ev.LoadLive(from);
        Recontainment.Load(from);
        GD.Print($"[annex] load: {restored} schedule values restored, {broken} SCPs out again ({Modules.Count} modules, {from.Keys.Count(k => k.StartsWith("AnnexS."))} saved values)");
    }

    /// <summary>The people the modules keep (LoadPeople). SCP-010 last: anyone may be wearing its collars.</summary>
    public void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ScpcbD.World.ItemNode> items)
    {
        foreach (var m in Modules.OrderBy(m => m.Number == "010"))
        {
            try { m.LoadPeople(from, items); }
            catch (Exception e) { GD.PushWarning($"[annex] load: SCP-{m.Number}'s people: {e}"); }
            try { LoadStaff(m, from, items); }
            catch (Exception e) { GD.PushWarning($"[annex] load: SCP-{m.Number}'s staff people: {e}"); }
        }
        OutReport("load");
    }

    // ---------------------------------------------------------------- the people each chamber starts with

    // Made anew with their chamber on every load, so a guard killed in there stood at his post again (user 2026-12-27:
    // SCP-124's). The ones who have died since, or are gone, are kept by their place in the chamber's list; the living are at
    // their posts as they were made. A person their SCP's own code keeps (Live.Back) is left to it.
    readonly List<(string number, ScpcbD.World.Npcs.NpcHuman n, bool alive)> _staff = new();
    int _staffSeen;
    internal readonly HashSet<ScpcbD.World.Npcs.NpcHuman> KeptByScp = new();

    /// <summary>Straight after a chamber is built: whoever it made.</summary>
    internal void Staffed(AnnexModule m)
    {
        for (; _staffSeen < Humans.Count; _staffSeen++) _staff.Add((m.Number, Humans[_staffSeen], !Humans[_staffSeen].IsDead));
    }

    void SaveStaff(AnnexModule m, Dictionary<string, string> into)
    {
        var list = new List<string>(); int i = -1;
        foreach (var (num, n, alive) in _staff)
        {
            if (num != m.Number) continue;
            i++;
            bool gone = !Live.Here(n) || !Humans.Contains(n);   // (out of the list: a body SCP-049 took over, which the save's own people have)
            if (gone || alive && n.IsDead) list.Add(Live.Of(i, gone ? "" : Live.Person(n)));
        }
        if (list.Count > 0) into[$"Annex{m.Number}.staff"] = string.Join("|", list);
    }

    void LoadStaff(AnnexModule m, Dictionary<string, string> from, IReadOnlyDictionary<int, ScpcbD.World.ItemNode> items)
    {
        if (!from.TryGetValue($"Annex{m.Number}.staff", out var s)) return;
        var mine = _staff.Where(x => x.number == m.Number).Select(x => x.n).ToList();
        foreach (var g in s.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => new Live.Got(x)))
        {
            if (g.Count < 2 || g.I(0) >= mine.Count || mine[g.I(0)] is not { } n || !Live.Here(n) || KeptByScp.Contains(n)) continue;
            if (Live.Person(g.S(1)) is { } p) { ScpcbD.Game.NpcSaves.PersonIn(n, p, items); continue; }
            foreach (var it in n.Pack.ToList()) if (IsInstanceValid(it)) Facility.RemoveItem(it);
            Humans.Remove(n); n.QueueFree();
        }
    }

    /// <summary>The check (--killstaff): how the chambers' people are.</summary>
    void StaffReport(string tag)
    {
        var at = new Dictionary<string, int>();
        foreach (var (num, n, alive) in _staff)
        {
            int k = at[num] = at.GetValueOrDefault(num, -1) + 1;
            bool here = Live.Here(n);
            GD.Print(here ? FormattableString.Invariant($"[staff] {tag}|{num}.{k} {n.DisplayName}|{(n.IsDead ? "dead" : "alive")}|{n.GlobalPosition.X:0.0},{n.GlobalPosition.Y:0.0},{n.GlobalPosition.Z:0.0}|pack {n.Pack.Count(IsInstanceValid)} st {n.State} fr {n.Frame:0}|{(alive ? "" : "made dead")}") : $"[staff] {tag}|{num}.{k}|gone|||");
        }
    }
    static readonly bool KillLog = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--killstaff") >= 0;
    void KillStaff()
    {
        foreach (var (_, n, alive) in _staff.ToList()) if (alive && Live.Here(n)) { if (!n.IsDead) n.Die(true); if (!n.IsDead) n.Hurt(999, false); }
    }

    // ---------------------------------------------------------------- the check (--outall --loadchain=1 --lcat=N)

    static readonly bool OutLog = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--outcheck") >= 0 || Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--outall") >= 0;

    /// <summary>--outall: every SCP out of its cell (once, 6 s in; not after a load), its doors open.</summary>
    void OutAll()
    {
        ScpcbD.Player.PlayerController.GodMode = true;
        foreach (var m in Modules)
        {
            if (m.Entrance != null) { m.Entrance.Locked = false; m.Entrance.Open = true; }
            try { if (m.CanBreach) m.ForceBreach(); m.OutTest(); } catch (Exception e) { GD.PushWarning($"[out] SCP-{m.Number}: {e}"); }
        }
        if (InGrid) OutBase();
    }

    /// <summary>The game's own: the ones that sit in their rooms put out in corridors, the ones an event brings brought.</summary>
    void OutBase()
    {
        if (ScpcbD.Game.Events.EventSystem.Current is not { } ev) return;
        var outside = Modules.Where((_, i) => i % 9 == 4).Select(m => m.W(new Vector3(0, 0.4f, -2.5f))).ToList();
        Vector3 At(int i) => outside[i % outside.Count];
        Vector3 Bz(Vector3 g) => AnnexModule.ToBlitz(g);
        ev.Spawn049Public(Bz(At(0))); ev.SpawnZombiePublic(Bz(At(1)));
        ev.SpawnNpc<ScpcbD.World.Npcs.Npc966>(Bz(At(2)), "SCP-966"); ev.SpawnNpc<ScpcbD.World.Npcs.Npc008>(Bz(At(3)), "SCP-008-1");
        foreach (var n in GetTree().Root.FindChildren("*", "", true, false).OfType<Node3D>())
        {
            if (n is ScpcbD.World.Npcs.Npc096) n.GlobalPosition = At(4);
            if (n is ScpcbD.World.Npcs.Npc173) n.GlobalPosition = At(5);
        }
    }

    /// <summary>Where every SCP is and what it's doing: one line each at the save, right after the load and 3 s on.</summary>
    void OutReport(string tag)
    {
        if (KillLog) StaffReport(tag);
        if (!OutLog) return;
        var c = CultureInfo.InvariantCulture;
        var seen = new Dictionary<string, int>();
        void P(string key, Vector3 p, string what)
        {
            int k = seen.TryGetValue(key, out var q) ? q + 1 : 0; seen[key] = k;
            var home = Modules.Find(m => key.Contains(m.Number));
            GD.Print(string.Create(c, $"[out] {tag}|{key}#{k}|{p.X:0.0},{p.Y:0.0},{p.Z:0.0}|{(home != null ? home.InsideLocal(home.L(p), 0.3f) ? "in" : "out" : "-")}|{what}"));
        }
        foreach (var t in ScpcbD.World.Npcs.NpcHuman.AnnexThreats.Where(t => GodotObject.IsInstanceValid(t.Node) && t.Node.IsInsideTree())) P("scp " + t.Label, t.Node.GlobalPosition, t.IsActive ? "active" : "idle");
        foreach (var (n, l) in ScpcbD.World.Npcs.NavMarks.Shown()) P("mark " + l, n.GlobalPosition, "");
        foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && (h.ScpTag != "" || h.DisplayName.StartsWith("SCP-") || h.DisplayName.StartsWith("Patient 129")))) P($"person {(h.ScpTag != "" ? h.ScpTag : h.DisplayName)}", h.GlobalPosition, h.IsDead ? "dead" : "alive");
        foreach (var n in ScpcbD.Game.NpcSaves.AllDeep(GetTree().Root).Where(n => n is not ScpcbD.World.Npcs.NpcHuman)) P(n.GetType().Name, n.GlobalPosition, n.GetType().GetField("State")?.GetValue(n)?.ToString() ?? "");
        foreach (var n in GetTree().Root.FindChildren("*", "", true, false).OfType<Node3D>().Where(n => n.GetType().Name is "Npc173" or "Npc106")) P(n.GetType().Name, n.GlobalPosition, "");
        // out of its room but still under the room's node: not drawn once the room isn't
        foreach (var (n, l) in NpcHuman.AnnexThreats.Where(t => t.IsActive).Select(t => (t.Node, t.Label)).Concat(NavMarks.Shown()))
            if (GodotObject.IsInstanceValid(n) && n.IsInsideTree() && Modules.FirstOrDefault(m => m.Root.IsAncestorOf(n)) is { } home && home.Root.GlobalPosition.DistanceTo(n.GlobalPosition) is > 12 and var off) GD.Print($"[tied] {tag} {l} {n.Name} {off:0} m from its room, drawn {n.IsVisibleInTree()} eye {(GetViewport().GetCamera3D() is { } eye ? eye.GlobalPosition.DistanceTo(n.GlobalPosition) : -1):0} m");
        foreach (var m in Modules) try { GD.Print($"[out] {tag}|state {m.Number}|||{m.Describe()}"); } catch (ObjectDisposedException) { }   // (a joined player: a body the host has replaced)
    }

    /// <summary>The check (--straycheck): each SCP under its room's node is held 90 m from the room with the player beside it;
    /// is the room (and so the SCP) drawn? --nostrays: as it was before VisualStreamer.Strays.</summary>
    static readonly bool StrayLog = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--straycheck") >= 0, NoStrays = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nostrays") >= 0;
    List<(Node3D n, string label, AnnexModule m)>? _strayList;
    void StrayCheck()
    {
        ScpcbD.Player.PlayerController.GodMode = true;
        _strayList ??= NpcHuman.AnnexThreats.Select(t => (t.Node, t.Label)).Concat(NavMarks.Shown()).Where(t => IsInstanceValid(t.Item1) && t.Item1.IsInsideTree())
            .Select(t => (t.Item1, t.Item2, Modules.FirstOrDefault(m => m.Root.IsAncestorOf(t.Item1))!)).Where(t => t.Item3 != null).DistinctBy(t => t.Item1).ToList();
        int k = (_frame - 600) / 40, f = (_frame - 600) % 40;
        if (k >= _strayList.Count) { GD.Print($"[stray] done {_strayList.Count}"); GetTree().Quit(); return; }
        var (n, l, m) = _strayList[k];
        if (!IsInstanceValid(n) || !n.IsInsideTree()) return;
        var at = m.Root.GlobalPosition + new Vector3(90, 1, 0);
        float back = n.GlobalPosition.DistanceTo(at);   // (large: its own code took it home again since the last frame)
        Player.GlobalPosition = at; n.GlobalPosition = at + new Vector3(2, 0, 0);
        if (f == 39) GD.Print($"[stray] {l} room drawn {m.Root.Visible} was {back:0} m off, under {n.GetParent().Name} far {GetViewport().GetCamera3D()?.Far:0} eye {GetViewport().GetCamera3D()?.GlobalPosition.DistanceTo(at):0.0}");
    }

    /// <summary>The seed for one module's randomness: the map seed and the SCP's number (stable across runs, unlike
    /// string.GetHashCode).</summary>
    internal static int ModuleSeed(string mapSeed, string what)
    {
        unchecked { int h = 17; foreach (char ch in mapSeed + "/annex/" + what) h = h * 31 + ch; return h; }
    }
}
