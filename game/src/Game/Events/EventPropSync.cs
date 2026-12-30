using System.Collections.Generic;
using System.IO;
using Godot;

namespace ScpcbD.Game.Events;

/// <summary>
/// Co-op (user 2026-12-21: "make sure all events work for the joiner"): the events run on the host only, and what they
/// build as they go - SCP-012's platform and switch, the pocket dimension's trench, the 1499 dimension, a gate's scenery,
/// the gas vents - is made under the host's EventSystem, so a joined player never had it. The host sends each such prop
/// to the joined players as a packed scene (once, and again if its make-up changes), then the changes to it the way
/// AnnexRoomSync sends the annex rooms'. Left out: anything with code of its own (doors, NPCs, items, levers - their
/// own sync), sounds (sent as sounds), cameras and screens (this machine's), and the joined player's own event visuals.
/// </summary>
public static class EventPropSync
{
    sealed class Prop
    {
        public int Id;
        public Node3D Root = null!;
        public int Shape;                         // the make-up last sent (types and children, in order)
        public bool Global;                       // made somewhere else (an annex room's effect): sent where it is in the world
        public readonly List<Node> Nodes = new();
        public ulong[] Now = System.Array.Empty<ulong>();
    }
    static readonly Dictionary<Node, Prop> _props = new();
    static readonly Dictionary<int, Dictionary<int, ulong[]>> _sent = new();   // peer -> prop -> states sent
    static readonly Dictionary<int, int> _shapeSent = new();                   // (peer << 20 | prop) -> shape sent
    static int _nextId = 1;
    public static readonly bool Log = System.Array.Exists(ScpcbD.Core.CmdArgs.All, a => a == "--netlog" || a.StartsWith("--neteventprops"));
    public const byte OpAdd = 0, OpStates = 1, OpRemove = 2, OpInitStates = 3;

    // ---- the props both machines build at the start (EventSystem._Ready: InitZoneProps, the same on both from the seed):
    // matched by their place in this list, only their changes sent
    sealed class InitProp { public Node3D Root = null!; public readonly List<Node> Nodes = new(); public int Sig; public ulong[] Built = System.Array.Empty<ulong>(); }
    static readonly List<InitProp> _init = new();
    static readonly HashSet<Node> _initSet = new();
    static readonly Dictionary<int, ulong[]> _initSent = new();   // peer -> every init prop node's state, flattened

    /// <summary>Both machines, at the end of EventSystem._Ready: the props built so far.</summary>
    public static void CaptureInit(EventSystem es)
    {
        _init.Clear(); _initSet.Clear(); _initSent.Clear(); _props.Clear(); _sent.Clear(); _shapeSent.Clear(); _mine.Clear();
        foreach (var c in es.GetChildren())
        {
            if (c is not Node3D r || Skip(c) || Own(c)) continue;
            var ip = new InitProp { Root = r };
            ip.Nodes.Add(r);
            int shape = 17 + ScpcbD.Annex.AnnexRoomSync.Stable(r.GetClass());
            ListStable(r, ip.Nodes, ref shape);
            ip.Sig = shape ^ ip.Nodes.Count;
            ip.Built = new ulong[ip.Nodes.Count];
            for (int i = 0; i < ip.Nodes.Count; i++) ip.Built[i] = ScpcbD.Annex.AnnexRoomSync.Hash(ip.Nodes[i]);
            _init.Add(ip); _initSet.Add(r);
        }
        if (Log) GD.Print($"[eventprops] {_init.Count} props built at the start (both machines)");
    }
    static void ListStable(Node n, List<Node> into, ref int shape)
    {
        foreach (var c in n.GetChildren())
        {
            if (Skip(c)) continue;
            into.Add(c);
            shape = unchecked(shape * 31 + ScpcbD.Annex.AnnexRoomSync.Stable(c.GetClass()));
            ListStable(c, into, ref shape);
        }
    }

    /// <summary>Host: the start-up props' changes since each joined player was last told.</summary>
    static void TickInit(IReadOnlyCollection<int> peers, System.Action<int, byte[]> send, byte evId)
    {
        if (_init.Count == 0) return;
        var now = new ulong[_init.Count][];
        for (int k = 0; k < _init.Count; k++)
        {
            var ip = _init[k];
            var a = now[k] = new ulong[ip.Nodes.Count];
            for (int i = 0; i < a.Length; i++) a[i] = ScpcbD.Annex.AnnexRoomSync.Hash(ip.Nodes[i]);
        }
        foreach (var peer in peers)
        {
            if (!_initSent.TryGetValue(peer, out var flat))
            {
                int total = 0; foreach (var ip in _init) total += ip.Nodes.Count;
                flat = _initSent[peer] = new ulong[total];
                int o = 0; foreach (var ip in _init) { System.Array.Copy(ip.Built, 0, flat, o, ip.Built.Length); o += ip.Built.Length; }
            }
            int off = 0;
            for (int k = 0; k < _init.Count; k++)
            {
                var ip = _init[k]; var a = now[k];
                using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
                int n = 0; long countAt = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i] == 0 || a[i] == flat[off + i]) continue;
                    if (n == 0) { w.Write(evId); w.Write(OpInitStates); w.Write(k); w.Write(ip.Sig); countAt = ms.Position; w.Write((ushort)0); }
                    ScpcbD.Annex.AnnexRoomSync.Write(w, i, ip.Nodes[i]);
                    flat[off + i] = a[i];
                    if (++n >= 600) break;
                }
                off += a.Length;
                if (n == 0) continue;
                w.Flush(); ms.Position = countAt; w.Write((ushort)n); w.Flush();
                send(peer, ms.ToArray());
                if (Log) GD.Print($"[eventprops] start-up prop {k} ({ip.Root.Name}): {n} changes to peer {peer}");
            }
        }
    }

    /// <summary>Joiner-side event visuals of its own (EventSystem.Joiner*), and things that aren't props.</summary>
    static bool Own(Node n) { var s = n.Name.ToString(); return s.StartsWith("Joiner") || s.StartsWith("NetProp") || s.StartsWith("IntroCoopCells") || s.StartsWith("Tunnel"); }

    /// <summary>Kept out of a prop (with all under it): code of its own, sound, a camera or screen, UI.</summary>
    static bool Skip(Node n) => n.GetScript().VariantType != Variant.Type.Nil
        || n is AudioStreamPlayer or AudioStreamPlayer3D or Camera3D or SubViewport or SubViewportContainer or CanvasItem or CanvasLayer or Timer;

    static void List(Node n, List<Node> into, ref int shape)
    {
        foreach (var c in n.GetChildren())
        {
            if (Skip(c)) continue;
            into.Add(c);
            int kids = 0; foreach (var k in c.GetChildren()) if (!Skip(k)) kids++;   // (not a sound starting or ending on it: the whole prop went again each time)
            shape = unchecked(shape * 31 + c.GetClass().GetHashCode() + kids);
            List(c, into, ref shape);
        }
    }

    /// <summary>Host, every few ticks: new and changed props to every joined player in the game, and their changes.</summary>
    public static void Tick(EventSystem es, IReadOnlyCollection<int> peers, System.Action<int, byte[]> send, byte evId)
    {
        if (peers.Count == 0) return;
        TickInit(peers, send, evId);
        // what's there now (made since the start: the joined players don't have these)
        var seen = new HashSet<Node>();
        foreach (var c in es.GetChildren())
        {
            if (c is not Node3D r || Skip(c) || Own(c) || _initSet.Contains(c)) continue;
            seen.Add(c);
            if (!_props.TryGetValue(c, out var p)) _props[c] = p = new Prop { Id = _nextId++, Root = r };
            p.Nodes.Clear(); int shape = 17 + r.GetClass().GetHashCode(); List(r, p.Nodes, ref shape);
            p.Shape = shape == 0 ? 1 : shape;
            p.Now = new ulong[p.Nodes.Count + 1];
            p.Now[0] = ScpcbD.Annex.AnnexRoomSync.Hash(r);
            for (int i = 0; i < p.Nodes.Count; i++) p.Now[i + 1] = ScpcbD.Annex.AnnexRoomSync.Hash(p.Nodes[i]);
        }
        // the effects the annex SCPs have lit since their rooms were built (sent the same way, where they stand)
        var spawned = ScpcbD.Annex.AnnexRoomSync.Spawned;
        spawned.RemoveAll(x => !GodotObject.IsInstanceValid(x));
        foreach (var r in spawned)
        {
            if (!r.IsInsideTree()) continue;
            seen.Add(r);
            if (!_props.TryGetValue(r, out var p)) _props[r] = p = new Prop { Id = _nextId++, Root = r, Global = true };
            p.Nodes.Clear(); int shape = 17 + r.GetClass().GetHashCode(); List(r, p.Nodes, ref shape);
            p.Shape = shape == 0 ? 1 : shape;
            p.Now = new ulong[p.Nodes.Count + 1];
            p.Now[0] = ScpcbD.Annex.AnnexRoomSync.Hash(r, true);
            for (int i = 0; i < p.Nodes.Count; i++) p.Now[i + 1] = ScpcbD.Annex.AnnexRoomSync.Hash(p.Nodes[i]);
        }
        // gone
        foreach (var (n, p) in new List<KeyValuePair<Node, Prop>>(_props))
        {
            if (seen.Contains(n)) continue;
            _props.Remove(n);
            foreach (var peer in peers)
            {
                if (!_shapeSent.Remove(peer << 20 | p.Id)) continue;
                using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
                w.Write(evId); w.Write(OpRemove); w.Write(p.Id); w.Flush();
                send(peer, ms.ToArray());
                if (_sent.TryGetValue(peer, out var s)) s.Remove(p.Id);
            }
            if (Log) GD.Print($"[eventprops] #{p.Id} gone");
        }
        foreach (var peer in peers)
        {
            if (!_sent.TryGetValue(peer, out var sent)) _sent[peer] = sent = new();
            foreach (var p in _props.Values)
            {
                int key = peer << 20 | p.Id;
                if (!_shapeSent.TryGetValue(key, out var had) || had != p.Shape)
                {
                    if (Pack(p) is not { } bytes) continue;
                    using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
                    w.Write(evId); w.Write(OpAdd); w.Write(p.Id); w.Write(p.Root.Name.ToString()); w.Write(p.Nodes.Count); w.Write(bytes.Length); w.Write(bytes); w.Flush();
                    send(peer, ms.ToArray());
                    _shapeSent[key] = p.Shape;
                    sent[p.Id] = (ulong[])p.Now.Clone();   // (sent as it is)
                    if (Log) GD.Print($"[eventprops] #{p.Id} {p.Root.Name}: {p.Nodes.Count + 1} nodes, {bytes.Length / 1024} KB to peer {peer}");
                    continue;
                }
                var last = sent[p.Id];
                if (last.Length != p.Now.Length) { sent[p.Id] = last = new ulong[p.Now.Length]; }
                using var ms2 = new MemoryStream(); using var w2 = new BinaryWriter(ms2);
                int n = 0; long countAt = 0;
                for (int i = 0; i < p.Now.Length; i++)
                {
                    if (p.Now[i] == 0 || p.Now[i] == last[i]) continue;
                    if (n == 0) { w2.Write(evId); w2.Write(OpStates); w2.Write(p.Id); countAt = ms2.Position; w2.Write((ushort)0); }
                    ScpcbD.Annex.AnnexRoomSync.Write(w2, i, i == 0 ? p.Root : p.Nodes[i - 1], i == 0 && p.Global);
                    last[i] = p.Now[i];
                    if (++n >= 600) break;
                }
                if (n == 0) continue;
                w2.Flush(); ms2.Position = countAt; w2.Write((ushort)n); w2.Flush();
                send(peer, ms2.ToArray());
            }
        }
    }

    /// <summary>A joined player left (or came back): everything again next time.</summary>
    public static void Forget(int peer)
    {
        _sent.Remove(peer); _initSent.Remove(peer);
        foreach (var k in new List<int>(_shapeSent.Keys)) if (k >> 20 == peer) _shapeSent.Remove(k);
    }

    static byte[]? Pack(Prop p)
    {
        Node? copy = null;
        try
        {
            copy = p.Root.Duplicate((int)(Node.DuplicateFlags.Groups | Node.DuplicateFlags.UseInstantiation));
            if (p.Global && copy is Node3D c3) { c3.Transform = p.Root.GlobalTransform; c3.Visible = ScpcbD.Annex.AnnexRoomSync.Shown(p.Root, true); }   // (it goes under the joined player's EventSystem)
            StripAs(p.Root, copy);
            Strip(copy);
            ScpcbD.World.NetAssets.Strip(copy);   // the game's own meshes and textures go as names
            Own(copy, copy);
            var ps = new PackedScene(); ScpcbD.Annex.AnnexDetail.FillTree(copy);
            if (ps.Pack(copy) != Error.Ok) return null;
            string tmp = $"user://netprop_tx{System.Environment.ProcessId}.scn";   // (two games on one computer: not each other's)
            if (ResourceSaver.Save(ps, tmp, ResourceSaver.SaverFlags.Compress) != Error.Ok) return null;
            var bytes = Godot.FileAccess.GetFileAsBytes(tmp); DirAccess.RemoveAbsolute(tmp);
            if (Log && bytes.Length > 100 * 1024) GD.Print($"[eventprops] {p.Root.Name} is big: {Describe(copy)}");
            return bytes;
        }
        catch (System.Exception ex) { GD.PushWarning($"[eventprops] couldn't pack {p.Root.Name}: {ex.Message}"); return null; }
        finally { copy?.Free(); }
    }
    static string Describe(Node n)
    {
        var parts = new List<string>();
        void W(Node x)
        {
            if (x is MeshInstance3D mi) parts.Add($"{x.Name}:{mi.Mesh?.GetType().Name}{(mi.Mesh?.HasMeta(Sn.Of("cbsrc")) == true ? "(tag)" : "")} tex[{Tex(mi.MaterialOverride)}{(mi.Mesh is PrimitiveMesh pm ? Tex(pm.Material) : "")}{(mi.Mesh is ArrayMesh am && am.GetSurfaceCount() > 0 ? Tex(am.SurfaceGetMaterial(0)) : "")}]");
            if (x is CollisionShape3D cs) parts.Add($"{x.Name}:{cs.Shape?.GetType().Name}");
            foreach (var c in x.GetChildren()) W(c);
        }
        static string Tex(Material? m) => m is BaseMaterial3D b && b.AlbedoTexture is { } t ? $"{t.GetType().Name} {t.GetWidth()}x{t.GetHeight()} {(t.HasMeta(Sn.Of("cbsrc")) ? "tag" : "untagged " + t.ResourceName)} " : "";
        W(n);
        return string.Join("; ", parts);
    }
    /// <summary>What <see cref="List"/> leaves out of the host's list goes from the copy too: the copy has no scripts, so a node kept out for
    /// its script went along, and every state after it was put on the wrong node there.</summary>
    static void StripAs(Node from, Node copy)
    {
        if (from.GetChildCount() != copy.GetChildCount()) return;
        for (int i = from.GetChildCount() - 1; i >= 0; i--)
        {
            Node f = from.GetChild(i), c = copy.GetChild(i);
            if (Skip(f)) { copy.RemoveChild(c); c.Free(); } else StripAs(f, c);
        }
    }
    static void Strip(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            if (Skip(c)) { n.RemoveChild(c); c.Free(); continue; }
            Strip(c);
        }
    }
    static void Own(Node n, Node owner) { foreach (var c in n.GetChildren()) { c.Owner = owner; Own(c, owner); } }

    // ---------------------------------------------------------------- the joined player's side

    static readonly Dictionary<int, (Node3D root, List<Node> nodes)> _mine = new();
    static int _initMismatch;

    public static void Apply(EventSystem es, BinaryReader r)
    {
        byte op = r.ReadByte(); int id = r.ReadInt32();
        if (op == OpInitStates)
        {
            int sig = r.ReadInt32(); int cnt = r.ReadUInt16();
            bool ok = id >= 0 && id < _init.Count && _init[id].Sig == sig && GodotObject.IsInstanceValid(_init[id].Root);
            if (!ok && _initMismatch++ < 10) GD.PushWarning($"[eventprops] start-up prop {id}: not the host's here ({(id < _init.Count ? _init[id].Root.Name : "none")})");
            ScpcbD.Annex.AnnexRoomSync.ApplyStates(r, cnt, ok ? _init[id].Nodes : null);
            if (Log && ok) GD.Print($"[eventprops] start-up prop {id} ({_init[id].Root.Name}): {cnt} changes applied");
            return;
        }
        if (op == OpRemove)
        {
            if (_mine.Remove(id, out var gone) && GodotObject.IsInstanceValid(gone.root)) gone.root.QueueFree();
            if (Log) GD.Print($"[eventprops] #{id} removed");
            return;
        }
        if (op == OpAdd)
        {
            string name = r.ReadString(); int count = r.ReadInt32(); var bytes = r.ReadBytes(r.ReadInt32());
            if (_mine.Remove(id, out var old) && GodotObject.IsInstanceValid(old.root)) old.root.QueueFree();
            string tmp = $"user://netprop_rx{System.Environment.ProcessId}.scn";
            using (var f = Godot.FileAccess.Open(tmp, Godot.FileAccess.ModeFlags.Write)) f.StoreBuffer(bytes);
            if (ResourceLoader.Load(tmp, "PackedScene", ResourceLoader.CacheMode.Ignore) is not PackedScene ps || ps.Instantiate() is not Node3D root)
            { GD.PushWarning($"[eventprops] #{id} {name}: couldn't unpack"); return; }
            DirAccess.RemoveAbsolute(tmp);
            int missing = ScpcbD.World.NetAssets.Restore(root);
            if (missing > 0) GD.PushWarning($"[eventprops] #{id} {name}: {missing} meshes/textures not found here");
            root.Name = $"NetProp{id}_{name}";
            es.AddChild(root);
            var nodes = new List<Node>(); int shape = 0;
            List(root, nodes, ref shape);
            _mine[id] = (root, nodes);
            if (nodes.Count != count) GD.PushWarning($"[eventprops] #{id} {name}: {nodes.Count} nodes here, {count} on the host");
            if (Log) GD.Print($"[eventprops] #{id} {name}: {nodes.Count + 1} nodes, {bytes.Length / 1024} KB");
            return;
        }
        int n = r.ReadUInt16();
        List<Node>? list = null;
        if (_mine.TryGetValue(id, out var m) && GodotObject.IsInstanceValid(m.root)) { list = new List<Node>(m.nodes.Count + 1) { m.root }; list.AddRange(m.nodes); }
        ScpcbD.Annex.AnnexRoomSync.ApplyStates(r, n, list);
    }

    /// <summary>Joined player: the props the host has sent.</summary>
    public static IEnumerable<Node3D> Roots { get { foreach (var v in _mine.Values) if (GodotObject.IsInstanceValid(v.root)) yield return v.root; } }

    /// <summary>Test: how many props this machine has from the host.</summary>
    public static string Census() => $"{_mine.Count} props from the host" + (_mine.Count > 0 ? ": " + string.Join(", ", System.Linq.Enumerable.Select(_mine.Values, v => v.root.Name.ToString())) : "");
    public static int HostProps => _props.Count;
}
