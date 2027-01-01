using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Godot;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// SaveGame's NPC block for the port's NPC classes. Every NPC in the world (SCP-173 and SCP-106 are
/// saved separately) is written with its class, position, its public value fields and properties
/// (State, timers, Frame, Yaw, enums such as a human's Kind), and its owners: every EventSystem field
/// that refers to it (a field, an array slot, a list, or a per-event table entry), found by reflection.
/// Loading frees the NPCs the fresh map made, clears those fields, rebuilds the saved NPCs and puts
/// each back into its owners, so the events carry on with their own NPCs (CB's e\room\NPC[] links).
/// </summary>
public static class NpcSaves
{
    public sealed class NpcSave
    {
        public string Type = "", Name = "";
        public float[] Pos = new float[3];
        public bool Visible = true;
        public Dictionary<string, string> Fields = new(), Props = new();
        public List<string> Owners = new();
        /// <summary>Ids of the items in its pack (ILootable); null in saves from before 2026-12-17.</summary>
        public List<int>? Pack;
        /// <summary>An NTF unit's squad leader: its place in this list (-1: none); null in saves from before 2026-12-25.</summary>
        public int? Lead;
    }

    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly HashSet<string> Skip = new() { "Npc173", "Npc106", "NpcApache", "NpcDummy" };

    static bool IsNpcType(Type t) => t.Namespace == "ScpcbD.World.Npcs" && typeof(Node3D).IsAssignableFrom(t) && !Skip.Contains(t.Name);

    /// <summary>
    /// Every NPC to save. NPCs are spawned as children of the game root or one level below it
    /// (the annex), so only two levels are scanned: the full recursive search walked ~74k nodes
    /// (rooms, models) and cost 100-140 ms per save. <see cref="AllDeep"/> is the full search,
    /// kept to check this one (--savetest prints a warning if they differ).
    /// </summary>
    public static List<Node3D> All(Node root)
    {
        var list = new List<Node3D>();
        foreach (var c in root.GetChildren())
        {
            if (Npc(c) is { } n) { list.Add(n); continue; }
            foreach (var g in c.GetChildren()) if (Npc(g) is { } gn) list.Add(gn);
        }
        return list;
    }

    // the annex's own people (its SCPs' bodies, its staff and corpses) belong to its modules, which a load rebuilds fresh
    // from the seed: saved and freed here, SCP-069 kept ticking its freed body ("disposed object" every tick after a load)
    static bool AnnexOwned(Node3D n) => n is ScpcbD.World.Npcs.NpcHuman h && ScpcbD.Annex.Annex.Current is { } ax && ax.Humans.Contains(h);
    static Node3D? Npc(Node c) => c is Node3D n && IsNpcType(n.GetType()) && !n.IsQueuedForDeletion() && !AnnexOwned(n) ? n : null;

    public static List<Node3D> AllDeep(Node root) =>
        root.FindChildren("*", "", true, false).OfType<Node3D>().Where(n => IsNpcType(n.GetType()) && !n.IsQueuedForDeletion() && !AnnexOwned(n)).ToList();

    static string Key(EventInstance e) => $"{e.Name}@{e.Room.Index}";

    // ---------------------------------------------------------------- owners

    /// <summary>Each NPC-holding field of the event system: (owner path, npc).</summary>
    static IEnumerable<(string path, Node3D npc)> Owned(object events)
    {
        foreach (var f in events.GetType().GetFields(Inst | BindingFlags.Static))
        {
            var v = f.GetValue(f.IsStatic ? null : events);
            switch (v)
            {
                case Node3D n when IsNpcType(n.GetType()):
                    yield return ($"{f.Name}", n); break;
                case Array a when a.GetType().GetElementType() is { } et && typeof(Node3D).IsAssignableFrom(et):
                    for (int i = 0; i < a.Length; i++) if (a.GetValue(i) is Node3D an && IsNpcType(an.GetType())) yield return ($"{f.Name}[{i}]", an);
                    break;
                case IList l when v.GetType().IsGenericType && typeof(Node3D).IsAssignableFrom(v.GetType().GetGenericArguments()[0]):
                    foreach (var o in l) if (o is Node3D ln && IsNpcType(ln.GetType())) yield return ($"{f.Name}+", ln);
                    break;
                case IDictionary d when v.GetType().IsGenericType && v.GetType().GetGenericArguments()[0] == typeof(EventInstance):
                    foreach (DictionaryEntry kv in d)
                    {
                        var k = Key((EventInstance)kv.Key);
                        if (kv.Value is Node3D dn && IsNpcType(dn.GetType())) yield return ($"{f.Name}{{{k}}}", dn);
                        else if (kv.Value is Array da)
                            for (int i = 0; i < da.Length; i++) if (da.GetValue(i) is Node3D dan && IsNpcType(dan.GetType())) yield return ($"{f.Name}{{{k}}}[{i}]#{da.Length}", dan);
                    }
                    break;
            }
        }
    }

    // ---------------------------------------------------------------- snapshot helpers

    static bool Plain(Type t) => t == typeof(float) || t == typeof(int) || t == typeof(bool) || t == typeof(string) || t == typeof(double) || t.IsEnum;
    static string Str(object? v) => v switch { null => "", Enum en => Convert.ToInt32(en).ToString(CultureInfo.InvariantCulture), _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "" };
    static object Parse(string s, Type t) => t.IsEnum ? Enum.ToObject(t, int.Parse(s, CultureInfo.InvariantCulture)) : Convert.ChangeType(s, t, CultureInfo.InvariantCulture);

    static IEnumerable<FieldInfo> ValueFields(Type t) => t.GetFields(BindingFlags.Instance | BindingFlags.Public).Where(f => !f.IsInitOnly && Plain(f.FieldType));
    static IEnumerable<PropertyInfo> ValueProps(Type t) => t.GetProperties(BindingFlags.Instance | BindingFlags.Public)
        .Where(p => p.DeclaringType?.Namespace?.StartsWith("ScpcbD") == true && p.CanRead && p.CanWrite && p.SetMethod!.IsPublic && p.GetIndexParameters().Length == 0 && Plain(p.PropertyType));

    // ---------------------------------------------------------------- save / load

    public static List<NpcSave> Save(Node root, object events)
    {
        var owners = Owned(events).GroupBy(x => x.npc).ToDictionary(g => g.Key, g => g.Select(x => x.path).ToList());
        var all = All(root);
        var list = new List<NpcSave>();
        foreach (var n in all)
        {
            var t = n.GetType();
            var s = new NpcSave { Type = t.FullName!, Name = n.Name, Pos = new[] { n.GlobalPosition.X, n.GlobalPosition.Y, n.GlobalPosition.Z }, Visible = n.Visible };
            foreach (var f in ValueFields(t)) s.Fields[f.Name] = Str(f.GetValue(n));
            foreach (var p in ValueProps(t)) { try { s.Props[p.Name] = Str(p.GetValue(n)); } catch (Exception) { } }
            if (owners.TryGetValue(n, out var o)) s.Owners = o;
            if (n is ScpcbD.World.Npcs.NpcHuman me) { s.Props["Look"] = me.OwnLook; s.Fields["Type"] = me.OwnLook[..me.OwnLook.IndexOf('|')]; }
            if (n is ScpcbD.World.Npcs.ILootable lp) s.Pack = lp.LootPack.Where(i => GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion()).Select(i => i.Data.Id).ToList();
            // a class's own static handle on it (Npc5131.Current)
            foreach (var sf in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                if (ReferenceEquals(sf.GetValue(null), n)) s.Owners.Add("static:" + sf.Name);
            if (n is ScpcbD.World.Npcs.NpcMtf mu) s.Lead = mu.Leader is { } ld && GodotObject.IsInstanceValid(ld) ? all.IndexOf(ld) : -1;
            list.Add(s);
        }
        return list;
    }

    /// <summary>Every item id in any pack of the world's NPCs, the annex's own people included (they aren't
    /// saved: their modules rebuild them with fresh loadouts, so their saved pack items have to go on load).</summary>
    public static string PackedIds(Node root, bool search = false) => string.Join(",", (search ? root.FindChildren("*", "", true, false).OfType<ScpcbD.World.Npcs.ILootable>() : ScpcbD.World.Npcs.ILootable.InWorld)
        .Where(l => l is Node nn && GodotObject.IsInstanceValid(nn) && !nn.IsQueuedForDeletion()).SelectMany(l => l.LootPack).Where(i => GodotObject.IsInstanceValid(i)).Select(i => i.Data.Id).Distinct().OrderBy(i => i));

    public static void Load(Node root, object events, List<NpcSave> saved, int layout, IReadOnlyDictionary<int, ItemNode> items, Action<ItemNode> removeItem)
    {
        // what the events' own people wear on the fresh map, for saves from before looks were kept (v0.26)
        var worn = new Dictionary<string, string>();
        foreach (var (path, npc) in Owned(events)) if (npc is ScpcbD.World.Npcs.NpcHuman h && GodotObject.IsInstanceValid(h)) worn[path] = h.Look;
        // the fresh map's NPCs go, and every event's hold on them
        foreach (var n in All(root).ToList()) { n.GetParent()?.RemoveChild(n); n.QueueFree(); }
        foreach (var f in events.GetType().GetFields(Inst | BindingFlags.Static))
        {
            var v = f.GetValue(f.IsStatic ? null : events);
            if (f.FieldType.IsAssignableTo(typeof(Node3D)) && v is Node3D n && IsNpcType(n.GetType()) && !f.IsInitOnly) f.SetValue(f.IsStatic ? null : events, null);
            else if (v is Array a && a.GetType().GetElementType() is { } et && typeof(Node3D).IsAssignableFrom(et)) Array.Clear(a);
            else if (v is IList l && v.GetType().IsGenericType && typeof(Node3D).IsAssignableFrom(v.GetType().GetGenericArguments()[0])) l.Clear();
            else if (v is IDictionary d && v.GetType().IsGenericType && v.GetType().GetGenericArguments()[0] == typeof(EventInstance))
            {
                var vt = v.GetType().GetGenericArguments()[1];
                if (typeof(Node3D).IsAssignableFrom(vt) || (vt.IsArray && typeof(Node3D).IsAssignableFrom(vt.GetElementType()))) d.Clear();
            }
        }
        var evByKey = ((IEnumerable<EventInstance>)events.GetType().GetField("_events", Inst)!.GetValue(events)!).ToDictionary(Key);
        var parent = ((Node)events).GetParent();
        var annexNames = ScpcbD.Annex.Annex.Current is { } ax ? ax.Humans.Where(h => GodotObject.IsInstanceValid(h)).Select(h => h.Name.ToString()).ToHashSet() : new HashSet<string>();
        var units = new Dictionary<int, (ScpcbD.World.Npcs.NpcMtf m, int? lead)>();
        for (int si = 0; si < saved.Count; si++)
        {
            var s = saved[si];
            var t = typeof(NpcSaves).Assembly.GetType(s.Type);
            // saves from before annex people were left out: theirs (standing inside the annex) would come back as
            // copies beside the fresh ones the rebuilt annex made
            // (matched by name: the in-map annex rooms aren't inside InAnnex's bounds, so Agent ███, SCP-027-02 and the
            // rest came back twice; user 2026-12-16)
            // (saves of layout 5 and later never hold annex people: there the name rule only lost facility people with the same name,
            // a "Dr. Lindqvist" and an event's "Guard", with all they carried)
            if (t == typeof(ScpcbD.World.Npcs.NpcHuman) && s.Owners.Count == 0 && (layout < 5 && annexNames.Contains(s.Name) || s.Name.StartsWith("SCP-"))) continue;   // SCP-056, -076-2, -105 come later
            if (t == null || Activator.CreateInstance(t) is not Node3D n) continue;
            // the links SpawnHuman/SpawnNpc give them, by name
            foreach (var name in new[] { "Player", "Facility", "Scp173", "Scp106", "Scp096" })
            {
                var src = events.GetType().GetField(name, Inst)?.GetValue(events) ?? events.GetType().GetProperty(name, Inst)?.GetValue(events);
                if (src == null) continue;
                if (t.GetField(name, BindingFlags.Instance | BindingFlags.Public) is { } tf && tf.FieldType.IsInstanceOfType(src)) tf.SetValue(n, src);
                else if (t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public) is { CanWrite: true } tp && tp.PropertyType.IsInstanceOfType(src)) tp.SetValue(n, src);
            }
            n.Name = s.Name;
            n.ProcessMode = Node.ProcessModeEnum.Pausable;
            ApplyFields(n, t, s); // before _Ready: a human's Kind picks its model
            parent.AddChild(n);
            ApplyFields(n, t, s);
            foreach (var p in ValueProps(t)) if (s.Props.TryGetValue(p.Name, out var pv)) { try { p.SetValue(n, Parse(pv, p.PropertyType)); } catch (Exception) { } }
            if (n is ScpcbD.World.Npcs.NpcHuman hm && !s.Props.ContainsKey("Look"))
            {
                if (s.Owners.Select(o => worn.GetValueOrDefault(o)).FirstOrDefault(l => l != null && l[0] == hm.Look[0]) is { } was) hm.Look = was;
                else hm.GuessLook();
            }
            n.GlobalPosition = new Vector3(s.Pos[0], s.Pos[1], s.Pos[2]);
            if (n is CharacterBody3D cb) cb.Velocity = Vector3.Zero;
            n.Visible = s.Visible;
            if (s.Fields.TryGetValue("Frame", out var fr))
                (t.GetMethod("SetFrame", Inst, new[] { typeof(float) }) ?? t.GetMethod("SetFrameExt", Inst, new[] { typeof(float) }))?.Invoke(n, new object[] { float.Parse(fr, CultureInfo.InvariantCulture) });
            foreach (var o in s.Owners) Attach(events, evByKey, o, n);
            if (n is ScpcbD.World.Npcs.ILootable lp && s.Pack != null)
            {
                // anything it made for itself on the way in (MTF kit in _Ready) goes; the saved pack comes back
                var keep = s.Pack.Where(items.ContainsKey).Select(id => items[id]).ToList();
                foreach (var made in lp.LootPack.Except(keep).ToList()) removeItem(made);
                lp.RestorePack(keep);
            }
            // up to v0.27.1 whoever SCP-088, SCP-049, SCP-008 or SCP-092 turned or took was only hidden, and walked about unseen after a
            // load (user 2026-12-28). Alive among the others: seen again. A body something got up from, or far below the map: gone
            if (n is ScpcbD.World.Npcs.NpcHuman { Visible: false, Vanished: false } un && s.Owners.Count == 0)
            {
                bool below = s.Pos[1] < -100;
                GD.Print($"[load] {un.Name} was hidden: {(below || un.IsDead ? "gone" : "seen again")}");
                if (below) un.Vanish(); else if (un.IsDead) un.Turned(); else un.Visible = true;
            }
            if (n is ScpcbD.World.Npcs.NpcMtf mu)
            {
                units[si] = (mu, s.Lead); mu.Restored();
                (events as ScpcbD.Game.Events.EventSystem)?.Relink(mu);
            }
        }
        // the squad behind its leader again (they came back as three loners); older saves don't say who led: the first of them
        var first = units.OrderBy(x => x.Key).Select(x => x.Value.m).FirstOrDefault(m => !m.IsDead && m.Unit == "Nine-Tailed Fox");
        foreach (var (m, lead) in units.Values)
            m.Leader = lead is { } li ? units.TryGetValue(li, out var l) ? l.m : null : m != first && m.Unit == "Nine-Tailed Fox" ? first : null;
    }

    /// <summary>One of the annex's people whole, for the module that brings them back on a load: their record and the ids of
    /// what they carry.</summary>
    public static NpcSave PersonOut(ScpcbD.World.Npcs.NpcHuman n)
    {
        var s = SaveOne(n); s.Props["Look"] = n.OwnLook; s.Fields["Type"] = n.OwnLook[..n.OwnLook.IndexOf('|')];
        s.Pack = n.Pack.Where(i => GodotObject.IsInstanceValid(i) && !i.IsQueuedForDeletion()).Select(i => i.Data.Id).ToList();
        return s;
    }

    /// <summary>That record back on a body the module made: everything but its name. With <paramref name="items"/> null, what
    /// it carries is left alone.</summary>
    public static void PersonIn(ScpcbD.World.Npcs.NpcHuman n, NpcSave s, IReadOnlyDictionary<int, ItemNode>? items)
    {
        var t = n.GetType();
        ApplyFields(n, t, s);
        foreach (var p in ValueProps(t)) if (s.Props.TryGetValue(p.Name, out var v)) { try { p.SetValue(n, Parse(v, p.PropertyType)); } catch (Exception) { } }
        n.GlobalPosition = new Vector3(s.Pos[0], s.Pos[1], s.Pos[2]); n.Velocity = Vector3.Zero; n.Visible = s.Visible;
        n.SetFrame(n.Frame);
        if (items == null || s.Pack == null) return;
        foreach (var made in n.Pack.Where(i => GodotObject.IsInstanceValid(i) && !s.Pack.Contains(i.Data.Id)).ToList()) n.Facility.RemoveItem(made);
        n.RestorePack(s.Pack.Where(items.ContainsKey).Select(id => items[id]));
    }

    /// <summary>One NPC's record (co-op: sent to a joined player when it appears).</summary>
    public static NpcSave SaveOne(Node3D n)
    {
        var t = n.GetType();
        var s = new NpcSave { Type = t.FullName!, Name = n.Name, Pos = new[] { n.GlobalPosition.X, n.GlobalPosition.Y, n.GlobalPosition.Z }, Visible = n.Visible };
        foreach (var f in ValueFields(t)) s.Fields[f.Name] = Str(f.GetValue(n));
        foreach (var p in ValueProps(t)) { try { s.Props[p.Name] = Str(p.GetValue(n)); } catch (Exception) { } }
        return s;
    }

    /// <summary>Makes an NPC from its record under <paramref name="parent"/> (co-op: the host's new NPC on a joined
    /// player's machine; it gets no event links: the host runs it).</summary>
    public static Node3D? SpawnOne(Node parent, object events, NpcSave s)
    {
        var t = typeof(NpcSaves).Assembly.GetType(s.Type);
        if (t == null || Activator.CreateInstance(t) is not Node3D n) return null;
        foreach (var name in new[] { "Player", "Facility", "Scp173", "Scp106", "Scp096" })
        {
            var src = events.GetType().GetField(name, Inst)?.GetValue(events) ?? events.GetType().GetProperty(name, Inst)?.GetValue(events);
            if (src == null) continue;
            if (t.GetField(name, BindingFlags.Instance | BindingFlags.Public) is { } tf && tf.FieldType.IsInstanceOfType(src)) tf.SetValue(n, src);
            else if (t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public) is { CanWrite: true } tp && tp.PropertyType.IsInstanceOfType(src)) tp.SetValue(n, src);
        }
        n.Name = s.Name;
        ApplyFields(n, t, s);
        parent.AddChild(n);
        ApplyFields(n, t, s);
        if (n is ScpcbD.World.Npcs.NpcHuman) foreach (var p in ValueProps(t)) if (s.Props.TryGetValue(p.Name, out var pv)) { try { p.SetValue(n, Parse(pv, p.PropertyType)); } catch (Exception) { } }   // (number, name, clothes)
        n.GlobalPosition = new Vector3(s.Pos[0], s.Pos[1], s.Pos[2]);
        n.Visible = s.Visible;
        return n;
    }

    /// <summary>What shows of a person, onto a joiner's copy of them (co-op).</summary>
    public static void Dress(Node3D n, NpcSave s)
    {
        if (n is not ScpcbD.World.Npcs.NpcHuman h) return;
        if (s.Props.TryGetValue("Look", out var look)) h.Look = look;
        if (s.Props.TryGetValue("DNumber", out var no) && no != "" && no != h.DNumber) h.DNumber = no;
    }

    static void ApplyFields(Node3D n, Type t, NpcSave s)
    {
        foreach (var f in ValueFields(t))
            if (s.Fields.TryGetValue(f.Name, out var v)) { try { f.SetValue(n, Parse(v, f.FieldType)); } catch (Exception) { } }
    }

    /// <summary>Put an NPC back at an owner path: "field", "field[i]", "field+", "field{event@room}", "field{event@room}[i]".</summary>
    static void Attach(object events, Dictionary<string, EventInstance> evByKey, string path, Node3D n)
    {
        if (path.StartsWith("static:")) { n.GetType().GetField(path[7..], BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(null, n); return; }
        int len = 4;
        if (path.IndexOf('#') is var hash and >= 0) { len = int.Parse(path[(hash + 1)..], CultureInfo.InvariantCulture); path = path[..hash]; }
        int brace = path.IndexOf('{'), bracket = path.IndexOf('[');
        string name = path[..(brace >= 0 ? brace : bracket >= 0 ? bracket : path.EndsWith('+') ? path.Length - 1 : path.Length)];
        var f = events.GetType().GetField(name, Inst | BindingFlags.Static);
        if (f == null) return;
        object? target = f.IsStatic ? null : events;
        var v = f.GetValue(target);
        int Slot(string p) { int b = p.LastIndexOf('['); return int.Parse(p[(b + 1)..^1], CultureInfo.InvariantCulture); }
        if (brace >= 0)
        {
            int close = path.IndexOf('}');
            if (v is not IDictionary d || !evByKey.TryGetValue(path[(brace + 1)..close], out var e)) return;
            // the room its event gave it (SCP-939's patrol pivots): never saved, so a loaded 939 had none and froze
            // in the tunnels (user report 2026-12-16)
            if (n.GetType().GetField("Room", BindingFlags.Instance | BindingFlags.Public) is { } rf && rf.FieldType == typeof(RoomInstance) && rf.GetValue(n) == null)
                rf.SetValue(n, e.Room);
            var vt = v.GetType().GetGenericArguments()[1];
            if (vt.IsArray)
            {
                if (d[e] is not Array arr) { arr = Array.CreateInstance(vt.GetElementType()!, Math.Max(len, Slot(path) + 1)); d[e] = arr; }
                int i = Slot(path);
                if (i < arr.Length && vt.GetElementType()!.IsInstanceOfType(n)) arr.SetValue(n, i);
            }
            else if (vt.IsInstanceOfType(n)) d[e] = n;
        }
        else if (bracket >= 0) { if (v is Array a && Slot(path) < a.Length && a.GetType().GetElementType()!.IsInstanceOfType(n)) a.SetValue(n, Slot(path)); }
        else if (path.EndsWith('+')) { if (v is IList l) l.Add(n); }
        else if (f.FieldType.IsInstanceOfType(n) && !f.IsInitOnly) f.SetValue(target, n);
    }
}
