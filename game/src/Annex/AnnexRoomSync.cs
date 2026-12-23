using System.Collections.Generic;
using System.IO;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Co-op (user 2026-12-21: "i dont see any numbers on the event boards ... make sure all events work for the joiner"):
/// a joined player's machine builds every annex room but runs none of their code, so whatever the SCPs change in their
/// rooms - a board's numbers, a lamp going red, a fan turning, a door of their own swinging, a light dimming - stood still
/// there. The host sends those changes for the rooms near each joined player.
///
/// Both machines build the same rooms from the same seed, so each room's nodes, listed in tree order straight after the
/// build, are the same list on both: a node is its place in that list. What the host has made since (a patch of ice, a
/// merged mesh) isn't in it and isn't sent; what it has freed is left as it was. Things with their own sync stay out:
/// people, doors, items, levers.
/// </summary>
public static class AnnexRoomSync
{
    sealed class Room
    {
        public AnnexModule? M;                                 // (none: something built with the annex that leaves its room)
        public string Key = "";
        public readonly List<Node> Nodes = new();
        public readonly List<Node3D?> Under = new();          // each one's parent when it was built
        public int Sig;
        public ulong[] Built = System.Array.Empty<ulong>();   // each node's state straight after the build (what a joiner has)
        public ulong[] Now = System.Array.Empty<ulong>();
        public ulong NowFrame;
    }
    static readonly Dictionary<string, Room> _rooms = new();
    /// <summary>Host: what each joined player has been sent, per room.</summary>
    static readonly Dictionary<int, Dictionary<string, ulong[]>> _sent = new();
    public static bool Log = System.Array.Exists(ScpcbD.Core.CmdArgs.All, a => a == "--netlog" || a.StartsWith("--netroomsync"));
    public static int Applied, Mismatched;
    /// <summary>Joined player: nodes that take the host's place for them as a step to glide to (SCP-115's truck).</summary>
    public static readonly Dictionary<Node, System.Action<Transform3D>> Glide = new();

    static bool Skip(Node n) => n is ScpcbD.World.DoorNode or ScpcbD.World.ItemNode or ScpcbD.World.LeverNode or CharacterBody3D
        || n.GetType().Namespace == "ScpcbD.World.Npcs";

    /// <summary>Right after the annex is built (both machines): each room's node list and its state.</summary>
    public static void Capture(Annex a)
    {
        _rooms.Clear(); _sent.Clear();
        foreach (var m in a.Modules)
        {
            if (m.Root == null || !GodotObject.IsInstanceValid(m.Root)) continue;
            var r = new Room { M = m, Key = m.Number };
            int sig = 17;
            void Walk(Node n)
            {
                foreach (var c in n.GetChildren())
                {
                    if (Skip(c)) continue;
                    if (c is Node3D)
                    {
                        r.Nodes.Add(c); r.Under.Add(n as Node3D);
                        sig = unchecked(sig * 31 + Stable(c.GetClass()));   // (not string.GetHashCode: that's random per process)
                    }
                    Walk(c);
                }
            }
            Walk(m.Root);
            r.Sig = sig ^ r.Nodes.Count;
            r.Built = new ulong[r.Nodes.Count];
            for (int i = 0; i < r.Nodes.Count; i++) r.Built[i] = Hash(r.Nodes[i], false, r.Under[i]);
            _rooms[m.Number] = r;
        }
        // what a room built outside itself, on the annex, because it goes about the facility (SCP-115's truck, SCP-116, SCP-121's
        // beast, SCP-122's light and figure): the joined player's machine has built the same, so each is mirrored like a room,
        // wherever anyone is. (They were dropped by the Clear below: a joiner never saw them move; 2026-12-23)
        int k = 0;
        foreach (var root in Spawned)
        {
            if (!GodotObject.IsInstanceValid(root) || root.GetParent() != a) continue;
            var r = new Room { Key = $"+{k++}{root.Name}" };
            int sig = 17;
            void Add(Node n, Node3D? under) { if (n is Node3D) { r.Nodes.Add(n); r.Under.Add(under); sig = unchecked(sig * 31 + Stable(n.GetClass())); } foreach (var c in n.GetChildren()) if (!Skip(c)) Add(c, n as Node3D); }
            Add(root, a);
            r.Sig = sig ^ r.Nodes.Count;
            r.Built = new ulong[r.Nodes.Count];
            for (int i = 0; i < r.Nodes.Count; i++) r.Built[i] = Hash(r.Nodes[i], false, r.Under[i]);
            _rooms[r.Key] = r;
        }
        if (Log) GD.Print($"[roomsync] {_rooms.Count} rooms, {Count()} nodes");
        // what the SCPs light up later (a fire, steam, a puff: user 2026-12-21, cover the gaps) isn't in those lists:
        // the host sends it as a prop of its own (EventPropSync)
        Spawned.Clear();
        _annex = a;
        if (!_hooked && a.GetTree() is { } tree) { _hooked = true; tree.NodeAdded += OnAdded; }
    }

    /// <summary>Joined player: what this machine made while loading the host's game (SCP-124's creatures and plants, a heap, a puddle)
    /// is hidden, as the host sends its own of each: these would stand there twice, and never move or go.</summary>
    public static void DropLocal()
    {
        if (Spawned.Count == 0) return;
        foreach (var n in Spawned)
            if (GodotObject.IsInstanceValid(n)) { n.Visible = false; n.ProcessMode = Node.ProcessModeEnum.Disabled; if (Log) GD.Print($"[roomsync] {n.Name} made here: the host's is shown instead"); }
        Spawned.Clear();
    }

    /// <summary>Particle effects and lights made in the annex after it was built (the host's), in the order they came.</summary>
    public static readonly List<Node3D> Spawned = new();
    static Node? _annex;
    static bool _hooked;
    static void OnAdded(Node n)
    {
        // a flame, steam, a puff of dust or a flash's light, anywhere under the annex (the modules put some on the annex itself)
        if (n is not (CpuParticles3D or GpuParticles3D or Light3D) || _rooms.Count == 0 || ScpcbD.Game.GameRoot.NetPuppet) return;
        if (_annex == null || !GodotObject.IsInstanceValid(_annex) || !_annex.IsAncestorOf(n)) return;
        for (var up = n.GetParent(); up != null && up != _annex; up = up.GetParent())
            if (up is CpuParticles3D or GpuParticles3D or Light3D) return;   // (inside one already sent)
        foreach (var r in _rooms.Values) if (r.Nodes.Contains(n)) return;   // (one of the built ones, moved)
        Spawned.Add((Node3D)n);
        if (Log) GD.Print($"[roomsync] a {n.GetClass()} made in the annex: {n.GetPath()}");
    }
    internal static int Stable(string s) { unchecked { int h = (int)2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; } }
    static int Count() { int n = 0; foreach (var r in _rooms.Values) n += r.Nodes.Count; return n; }

    const byte FXform = 1, FVis = 2, FText = 4, FLight = 8, FMat = 16, FEmit = 32;
    /// <summary>A particle effect's switch (user 2026-12-21: smoke and particles never showed for a joined player - they're
    /// built off and switched on).</summary>
    static bool? Emitting(Node n) => n is CpuParticles3D c ? c.Emitting : n is GpuParticles3D g ? g.Emitting : null;

    static byte Flags(Node n)
    {
        byte f = FXform | FVis;
        if (n is Label3D) f |= FText;
        if (n is Light3D) f |= FLight;
        if (n is GeometryInstance3D { MaterialOverride: StandardMaterial3D }) f |= FMat;
        if (Emitting(n) != null) f |= FEmit;
        return f;
    }

    /// <summary>A node's place as the joined player's copy needs it: there it still hangs where it was built, while here a
    /// creature that has got loose may have been moved onto the annex itself or let go of its parent (SCP-070, SCP-075).</summary>
    static Transform3D Place(Node3D d, bool global, Node3D? under)
    {
        if (global) return d.IsInsideTree() ? d.GlobalTransform : d.Transform;
        if (under != null && (d.TopLevel || d.GetParent() != under) && d.IsInsideTree() && GodotObject.IsInstanceValid(under) && under.IsInsideTree()) return under.GlobalTransform.AffineInverse() * d.GlobalTransform;
        return d.Transform;
    }

    internal static ulong Hash(Node n, bool global = false, Node3D? under = null)
    {
        if (!GodotObject.IsInstanceValid(n) || n is not Node3D d) return 0;
        var h = new System.HashCode();
        var t = Place(d, global, under);
        h.Add(Q(t.Origin.X)); h.Add(Q(t.Origin.Y)); h.Add(Q(t.Origin.Z));
        h.Add(Q(t.Basis.X.X)); h.Add(Q(t.Basis.X.Y)); h.Add(Q(t.Basis.X.Z)); h.Add(Q(t.Basis.Y.X)); h.Add(Q(t.Basis.Y.Y)); h.Add(Q(t.Basis.Y.Z));
        h.Add(Q(t.Basis.Z.X)); h.Add(Q(t.Basis.Z.Y)); h.Add(Q(t.Basis.Z.Z));
        h.Add(d.Visible || ScpcbD.World.VisualStreamer.StreamHidden.Contains(d));
        if (n is Label3D l) { h.Add(l.Text); h.Add(l.Modulate); }
        if (n is Light3D li) { h.Add(Q(li.LightEnergy)); h.Add(li.LightColor); }
        if (Emitting(n) is { } em) h.Add(em);
        if (n is GeometryInstance3D { MaterialOverride: StandardMaterial3D sm }) { h.Add(sm.AlbedoColor); h.Add(sm.Emission); h.Add(Q(sm.EmissionEnergyMultiplier)); }
        return (ulong)(uint)h.ToHashCode() | 1UL << 40;
    }
    static int Q(float v) => Mathf.RoundToInt(v * 500);

    /// <summary>Host, a few times a second: the rooms near each joined player, what's changed in them since they were last
    /// told, as one event each.</summary>
    public static void Tick(IEnumerable<(int peer, Player.PlayerController pc)> joiners, System.Action<int, byte[]> send, System.Func<byte> evId)
    {
        if (_rooms.Count == 0) return;
        ulong frame = Engine.GetPhysicsFrames();
        foreach (var (peer, pc) in joiners)
        {
            if (!GodotObject.IsInstanceValid(pc)) continue;
            if (!_sent.TryGetValue(peer, out var sent)) _sent[peer] = sent = new();
            foreach (var r in _rooms.Values)
            {
                var m = r.M;
                if (m == null) { if (!GodotObject.IsInstanceValid(r.Nodes[0])) continue; }   // (it goes about: always sent, only what's changed)
                else if (!GodotObject.IsInstanceValid(m.Root)) continue;
                else if (m.L(pc.GlobalPosition) is var lp && (Mathf.Abs(lp.X) > m.Width / 2 + 14 || lp.Z < -14 || lp.Z > m.Depth + 14))   // within 14 m of its footprint, at any height (024's studio, 087's shaft)
                {
                    // out of its room and near them (user 2026-12-22: SCP-054's red form, SCP-075 on her trail)
                    bool near = false;
                    if (m.LooseBodies is { } bodies) foreach (var b in bodies) if (b.DistanceTo(pc.GlobalPosition) < 30) { near = true; break; }
                    if (!near) continue;
                }
                if (r.NowFrame != frame)
                {
                    if (r.Now.Length != r.Nodes.Count) r.Now = new ulong[r.Nodes.Count];
                    for (int i = 0; i < r.Nodes.Count; i++) r.Now[i] = Hash(r.Nodes[i], false, r.Under[i]);
                    r.NowFrame = frame;
                }
                if (!sent.TryGetValue(r.Key, out var had)) sent[r.Key] = had = (ulong[])r.Built.Clone();
                using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
                int n = 0; long countAt = -1;
                for (int i = 0; i < r.Nodes.Count; i++)
                {
                    ulong now = r.Now[i];
                    if (now == 0 || now == had[i]) continue;   // (freed here: left as it was there)
                    if (n == 0) { w.Write(evId()); w.Write(r.Key); w.Write(r.Sig); countAt = ms.Position; w.Write((ushort)0); }
                    Write(w, i, r.Nodes[i], false, r.Under[i]);
                    had[i] = now;
                    if (++n >= 600) break;   // (the rest next time)
                }
                if (n == 0) continue;
                w.Flush();
                ms.Position = countAt; w.Write((ushort)n); w.Flush();
                send(peer, ms.ToArray());
                if (Log) GD.Print($"[roomsync] SCP-{r.Key}: {n} changes to peer {peer} ({ms.Length} bytes)");
            }
        }
    }

    internal static void Write(BinaryWriter w, int i, Node n, bool global = false, Node3D? under = null)
    {
        var d = (Node3D)n;
        byte f = Flags(n);
        w.Write(i); w.Write(f);
        var t = Place(d, global, under);
        w.Write(t.Origin.X); w.Write(t.Origin.Y); w.Write(t.Origin.Z);
        var q = t.Basis.GetRotationQuaternion(); var s = t.Basis.Scale;
        w.Write(q.X); w.Write(q.Y); w.Write(q.Z); w.Write(q.W); w.Write(s.X); w.Write(s.Y); w.Write(s.Z);
        w.Write(d.Visible || ScpcbD.World.VisualStreamer.StreamHidden.Contains(d));
        if (n is Label3D l) { w.Write(l.Text); W(w, l.Modulate); }
        if (n is Light3D li) { w.Write(li.LightEnergy); W(w, li.LightColor); }
        if (n is GeometryInstance3D { MaterialOverride: StandardMaterial3D sm }) { W(w, sm.AlbedoColor); W(w, sm.Emission); w.Write(sm.EmissionEnergyMultiplier); w.Write(sm.EmissionEnabled); w.Write(sm.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded); }
        if (Emitting(n) is { } on) w.Write(on);
    }
    static void W(BinaryWriter w, Color c) { w.Write(c.R); w.Write(c.G); w.Write(c.B); w.Write(c.A); }
    static Color C(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    /// <summary>Joined player: a room's changes from the host.</summary>
    public static void Apply(BinaryReader r)
    {
        string num = r.ReadString(); int sig = r.ReadInt32(); int n = r.ReadUInt16();
        _rooms.TryGetValue(num, out var room);
        bool ok = room != null && room.Sig == sig;
        if (!ok && Mismatched++ < 20) GD.PushWarning($"[roomsync] SCP-{num}: this machine's room isn't the host's ({(room == null ? "missing" : $"{room.Nodes.Count} nodes")}) - not mirrored");
        ApplyStates(r, n, ok ? room!.Nodes : null);
        if (Log && ok) GD.Print($"[roomsync] SCP-{num}: {n} changes applied");
    }

    /// <summary>Joined player: n node states (Write's) onto a node list (null: read and dropped).</summary>
    internal static void ApplyStates(BinaryReader r, int n, List<Node>? nodes)
    {
        bool ok = nodes != null;
        for (int k = 0; k < n; k++)
        {
            int i = r.ReadInt32(); byte f = r.ReadByte();
            var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var q = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var sc = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            bool vis = r.ReadBoolean();
            string? text = null; Color mod = default, lc = default, alb = default, em = default; float le = 0, ee = 0; bool emOn = false, unshaded = false;
            if ((f & FText) != 0) { text = r.ReadString(); mod = C(r); }
            if ((f & FLight) != 0) { le = r.ReadSingle(); lc = C(r); }
            if ((f & FMat) != 0) { alb = C(r); em = C(r); ee = r.ReadSingle(); emOn = r.ReadBoolean(); unshaded = r.ReadBoolean(); }
            bool? emit = (f & FEmit) != 0 ? r.ReadBoolean() : null;
            if (!ok || i < 0 || i >= nodes!.Count || !GodotObject.IsInstanceValid(nodes[i]) || nodes[i] is not Node3D d) continue;
            var place = new Transform3D(new Basis(q).Scaled(sc), pos);
            if (Glide.TryGetValue(d, out var glide)) glide(place); else d.Transform = place;   // (one that draws itself smoothly between updates)
            if (!ScpcbD.World.VisualStreamer.StreamHidden.Contains(d)) d.Visible = vis;
            if (text != null && d is Label3D l) { if (Log && l.Text != text) GD.Print($"[roomsync] board '{l.Text.Replace('\n', ' ')}' -> '{text.Replace('\n', ' ')}'"); l.Text = text; l.Modulate = mod; }
            if ((f & FLight) != 0 && d is Light3D li) { li.LightEnergy = le; li.LightColor = lc; }
            if ((f & FMat) != 0 && d is GeometryInstance3D g)
            {
                // SCP-054 in red ice: the colour alone would lose its rock texture, so its own material goes on here
                if (alb == Scp054.RedColor)
                {
                    if (!g.HasMeta("beforeRed")) g.SetMeta("beforeRed", g.MaterialOverride is { } was ? Variant.From(was) : Variant.From(0));
                    g.MaterialOverride = Scp054.RedMat;
                    Applied++; continue;
                }
                if (g.HasMeta("beforeRed")) { g.MaterialOverride = g.GetMeta("beforeRed").Obj as Material; g.RemoveMeta("beforeRed"); }
                // their own material (the built one may be shared with other meshes)
                if (g.MaterialOverride is not StandardMaterial3D sm || !sm.HasMeta("mirror"))
                {
                    sm = g.MaterialOverride is StandardMaterial3D o ? (StandardMaterial3D)o.Duplicate() : new StandardMaterial3D();
                    sm.SetMeta("mirror", true);
                    g.MaterialOverride = sm;
                }
                sm.AlbedoColor = alb; sm.Emission = em; sm.EmissionEnergyMultiplier = ee; sm.EmissionEnabled = emOn;
                if (unshaded) sm.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
                if (alb.A < 0.999f) sm.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            }
            if (emit is { } eo) { if (d is CpuParticles3D cp) cp.Emitting = eo; else if (d is GpuParticles3D gp) gp.Emitting = eo; }
            Applied++;
        }
    }
}
