using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// The SCP rooms' shapes on the graphics card only while somebody could see them (memory, 2026-12-28; with a thousand SCPs only the ones
/// round you should cost anything). A mesh made while a chamber is built is put up as one flat, unseen triangle of the same extent, with
/// the same surface and materials, and its real shape is kept in main memory; the shape goes in when an eye comes within reach, a little
/// at a time beforehand, and out again when the chamber has been far off for a while. Nodes, colliders, scripts, sounds: all there all
/// the time, so what an SCP does doesn't depend on where the player is. --no-lazymesh: everything up from the start.
/// </summary>
public partial class AnnexDetail : Node
{
    public static readonly bool Off = VisualStreamer.Off || Array.Exists(ScpcbD.Core.CmdArgs.All, a => a == "--no-lazymesh" || a.StartsWith("--annex-zfight"));
    sealed class Lazy { public ArrayMesh M = null!; public Godot.Collections.Array? Arr; public MeshPack? Pack; public Vector3 Lo, Hi; public volatile MeshPack.Opened? Ready; public volatile bool Asked; public Godot.Collections.Array Full => Arr ?? (Ready ?? Pack!.Unpack()).Arrays(); public bool In, Used, Whole; public int Near; }
    static readonly Dictionary<ulong, Lazy> All = new();
    /// <summary>While chambers are being built: new meshes start as stand-ins.</summary>
    internal static bool Defer;
    static AnnexDetail? _now; static string _doing = ""; static readonly bool Slow = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--detailslow") >= 0;

    sealed class Room { public Node3D Root = null!; public Vector3 C; public float R; public List<Lazy> L = new(); public int At; public bool Want; public double Gone; }
    readonly List<Room> _rooms = new(); readonly Dictionary<Node3D, Room> _of = new();

    // ---------------------------------------------------------------- the meshes

    /// <summary>A mesh from arrays, as a stand-in if chambers are being built and it's worth it.</summary>
    internal static ArrayMesh Make(Godot.Collections.Array arr, MeshPack? pack = null)
    {
        var m = new ArrayMesh();
        if (Defer && !Off && arr[(int)Mesh.ArrayType.Vertex].AsVector3Array() is { Length: >= 48 } v)
        {
            Vector3 lo = v[0], hi = v[0]; foreach (var p in v) { lo = lo.Min(p); hi = hi.Max(p); }
            m.AddArrays(Mesh.PrimitiveType.Triangles, StandIn(lo, hi)); All[m.GetInstanceId()] = new Lazy { M = m, Arr = arr, Pack = pack, Lo = lo, Hi = hi };
        }
        else m.AddArrays(Mesh.PrimitiveType.Triangles, arr);
        return m;
    }

    static Godot.Collections.Array StandIn(Vector3 lo, Vector3 hi)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = new[] { lo, hi, lo }; a[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Up, Vector3.Up, Vector3.Up }; a[(int)Mesh.ArrayType.TexUV] = new Vector2[3];
        return a;
    }

    /// <summary>The new surface in before the old one goes, so the materials set on it for one node stay.</summary>
    static void Swap(Lazy l, bool full)
    {
        if (l.In == full || l.Whole || !GodotObject.IsInstanceValid(l.M)) return;
        var mat = l.M.SurfaceGetMaterial(0); long p0 = Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        l.M.AddArrays(Mesh.PrimitiveType.Triangles, full ? l.Full : StandIn(l.Lo, l.Hi));
        if (mat != null) l.M.SurfaceSetMaterial(1, mat);
        l.M.SurfaceRemove(0); l.In = full; l.Ready = null; l.Asked = false;
        if (Prof.On) { Prof.Add(full ? "(shapes in)" : "(shapes out)", p0); double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - p0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; if (ms > 8 && Slow) GD.Print($"[detail] {ms:0.0} ms {(full ? "in" : "out")}: {_doing} mesh of {(l.Pack != null ? l.Pack.Bytes / 1024 : -1)} KB packed, extent {(l.Hi - l.Lo)}"); }
    }

    /// <summary>The arrays of a mesh that may be a stand-in just now.</summary>
    /// <summary>--itemcheck: everything outside the chambers that's still a stand-in (SCP-131's pods were, in v0.27), and any inside one that no chamber looks after.</summary>
    internal static List<string> Strays()
    {
        var o = new List<string>(); if (_now == null || !IsInstanceValid(_now)) return o;
        void Go(Node n, Room? room)
        {
            if (n is Node3D r && _now._of.TryGetValue(r, out var rm)) room = rm;
            if ((n is MeshInstance3D mi ? mi.Mesh : n is MultiMeshInstance3D mm ? mm.Multimesh?.Mesh : null) is { } m && All.TryGetValue(m.GetInstanceId(), out var l) && !l.In && (room == null || !room.L.Contains(l)))
                o.Add((room == null ? "" : "[" + room.Root.Name + "] ") + n.GetParent()?.GetParent()?.Name + "/" + n.GetParent()?.Name + "/" + n.Name);
            foreach (var c in n.GetChildren()) Go(c, room);
        }
        Go(_now.GetTree().Root, null); return o;
    }
    internal static bool StandInNow(Mesh m) => All.TryGetValue(m.GetInstanceId(), out var l) && !l.In;
    internal static Godot.Collections.Array? ArraysOf(Mesh m) => All.Count > 0 && All.TryGetValue(m.GetInstanceId(), out var l) ? l.Full : null;

    /// <summary>For anything about to read, copy or send a mesh itself, or show it somewhere other than its chamber: whole, from now on.</summary>
    public static void Fill(Mesh? m) { if (m != null && All.Count > 0 && All.TryGetValue(m.GetInstanceId(), out var l)) { Swap(l, true); l.Whole = true; All.Remove(m.GetInstanceId()); } }
    internal static bool Whole(Mesh? m) { Fill(m); return true; }
    public static void FillTree(Node? n)
    {
        if (n == null || All.Count == 0) return;
        if (n is MeshInstance3D mi) Fill(mi.Mesh); else if (n is MultiMeshInstance3D mm) Fill(mm.Multimesh?.Mesh);
        foreach (var c in n.GetChildren()) FillTree(c);
    }

    // ---------------------------------------------------------------- the rooms

    /// <summary>The chambers are up and streamed: whose meshes are whose. Any that isn't only in chambers (an item's, one a script holds
    /// on to for later) is made whole at once.</summary>
    internal static void Take(Annex a, VisualStreamer st)
    {
        if (Off) { if (Walk) a.AddChild(new AnnexDetail { Name = "AnnexDetail" }); return; }
        foreach (var l in All.Values) { l.Used = false; l.Near = 0; }
        var d = new AnnexDetail { Name = "AnnexDetail", ProcessPriority = int.MaxValue - 1 };
        foreach (var m in a.Modules)
        {
            if (m.Root == null || !IsInstanceValid(m.Root) || st.Where(m.Root) is not { } w) continue;
            var r = new Room { Root = m.Root, C = w.c, R = w.r }; var seen = new HashSet<Lazy>();
            void Walk(Node n)
            {
                var me = n is MeshInstance3D mi ? mi.Mesh : n is MultiMeshInstance3D mm ? mm.Multimesh?.Mesh : null;
                if (me != null && All.TryGetValue(me.GetInstanceId(), out var l) && seen.Add(l)) { l.Used = true; r.L.Add(l); }
                foreach (var c in n.GetChildren()) Walk(c);
            }
            Walk(m.Root); d._rooms.Add(r); d._of[m.Root] = r;
        }
        a.AddChild(d); _now = d; st.Showing = d.Shown; st.Ready = d.Whole;
    }

    /// <summary>The first frames are done (merges, first ticks): what hasn't a chamber is made whole, and what appears from now on too.</summary>
    internal static void LoadDone()
    {
        if (Off || _now == null || !IsInstanceValid(_now)) return;
        // held outside the chambers as well?
        void Walk(Node n)
        {
            if (n is Node3D r && _now._of.ContainsKey(r)) return;
            if (n is MeshInstance3D mi) Fill(mi.Mesh); else if (n is MultiMeshInstance3D mm) Fill(mm.Multimesh?.Mesh);
            foreach (var c in n.GetChildren()) Walk(c);
        }
        Walk(_now.GetTree().Root);
        foreach (var l in new List<Lazy>(All.Values)) if (!l.Used) Fill(l.M);
        _now.GetTree().NodeAdded += _now.Added; _now._hooked = true;
        GD.Print($"annex detail: {_now._rooms.Count} rooms, {State()}");
        _now.PackAll();
    }

    /// <summary>The shapes waiting in main memory, packed small on a worker thread once the game runs: a fifth and less of what they were.</summary>
    void PackAll()
    {
        var todo = new List<Lazy>(All.Values); int at = 0;
        // read out of the engine here, a little a frame; packed there; swapped in here
        void Next()
        {
            if (!IsInstanceValid(this) || !IsInsideTree()) return;
            var batch = new List<(Lazy l, MeshPack.Raw r)>(); long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (; at < todo.Count && batch.Count < 400 && System.Diagnostics.Stopwatch.GetTimestamp() - t0 < System.Diagnostics.Stopwatch.Frequency / 700; at++)
                if (todo[at] is { Pack: not null } had) had.Arr = null; else if (todo[at] is { Whole: false, Arr: { } arr } l && MeshPack.Read(arr) is { } r) batch.Add((l, r));
            if (batch.Count == 0) { if (at < todo.Count) Callable.From(Next).CallDeferred(); else { todo.Clear(); Packed = true; } return; }
            System.Threading.Tasks.Task.Run(() =>
            {
                var done = new MeshPack[batch.Count]; for (int i = 0; i < done.Length; i++) done[i] = MeshPack.Make(batch[i].r);
                Callable.From(() => { for (int i = 0; i < done.Length; i++) { batch[i].l.Pack = done[i]; batch[i].l.Arr = null; } Next(); }).CallDeferred();
            });
        }
        Next();
    }
    internal static bool Packed;
    bool _hooked;
    public override void _ExitTree() { if (_hooked) GetTree().NodeAdded -= Added; _hooked = false; if (_now == this) _now = null; }

    /// <summary>Copied, or moved out of its chamber, or put up later with a mesh it had by: whole.</summary>
    void Added(Node n) { if (n is MeshInstance3D { Mesh: ArrayMesh m }) Fill(m); }

    void Near(Room r, bool on)
    {
        if (r.Want == on) return; r.Want = on; r.At = 0;
        foreach (var l in r.L) { l.Near += on ? 1 : -1; if (l.Near <= 0) { l.Asked = false; l.Ready = null; } }
    }

    /// <summary>The streamer is about to draw a chamber: all of it, now.</summary>
    void Shown(Node3D root)
    {
        if (!_of.TryGetValue(root, out var r)) return;
        _doing = root.Name + " (at once)"; Near(r, true); r.Gone = 0; long s0 = System.Diagnostics.Stopwatch.GetTimestamp(); int put = 0;
        // what isn't unpacked yet: on every core at once (freezes, 2026-12-31: a second and more on arriving somewhere by lift or tram)
        List<Lazy>? todo = null; for (int i = r.At; i < r.L.Count; i++) if (r.L[i] is { Near: > 0, In: false, Whole: false, Arr: null, Pack: not null, Ready: null } q) (todo ??= new()).Add(q);
        if (todo is { Count: > 1 }) System.Threading.Tasks.Parallel.For(0, todo.Count, i => todo[i].Ready = todo[i].Pack!.Unpack());
        for (; r.At < r.L.Count; r.At++) if (r.L[r.At] is { Near: > 0, In: false, Whole: false } l) { Swap(l, true); put++; }
        if (Slow && put > 0) GD.Print($"[detail] {(System.Diagnostics.Stopwatch.GetTimestamp() - s0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0} ms at once: {root.Name}, {put} meshes");
    }

    static readonly bool Walk = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--detailwalk") >= 0; int _wf, _bad; float _worst; double _all; int _over; long _was; 
    /// <summary>--detailwalk: the player set down outside each chamber in turn (the hard case: no warning): is all of it there at once, and what did the frame cost?</summary>
    void WalkTick(Annex a)
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp(); float ms = _was == 0 ? 0 : (now - _was) * 1000f / System.Diagnostics.Stopwatch.Frequency; _was = now; _wf++;
        if (_wf < 120) return; if (_wf > 122) { _worst = Mathf.Max(_worst, ms); _all += ms; if (ms > 50) { _over++; if (ms > 150) GD.Print($"detailwalk: {ms:0} ms at SCP-{a.Modules[Math.Min((_wf - 121) / 16, a.Modules.Count - 1)].Number} frame {(_wf - 121) % 16}"); } }
        int i = (_wf - 120) / 16; if (i >= a.Modules.Count) { GD.Print($"detailwalk: {a.Modules.Count} chambers, {_bad} not whole when drawn, worst frame {_worst:0} ms, {_over} over 50 ms, average {_all / (_wf - 122):0.0} ms; {State()}"); ScpcbD.Core.MemProf.Report("walked", GetTree().Root); GetTree().Quit(); return; }
        var m = a.Modules[i];
        if ((_wf - 120) % 16 == 0) a.Player.Teleport(m.W(new Vector3(0, 0.1f, -1.5f)), 0);
        if ((_wf - 120) % 16 >= 3) foreach (var r in _rooms) if (IsInstanceValid(r.Root) && r.Root.Visible) foreach (var l in r.L) if (!l.In && !l.Whole) { _bad++; GD.Print($"detailwalk: {r.Root.Name} drawn but not whole"); break; }
    }

    /// <summary>The next few of a room's shapes, unpacked on another core.</summary>
    static void Ask(Room r)
    {
        List<Lazy>? todo = null; for (int i = r.At, n = 0; i < r.L.Count && n < 64; i++) if (r.L[i] is { Near: > 0, In: false, Whole: false, Arr: null, Pack: not null, Ready: null } l) { n++; if (!l.Asked) { l.Asked = true; (todo ??= new()).Add(l); } }
        if (todo != null) System.Threading.Tasks.Task.Run(() => { foreach (var l in todo) if (l.Asked) l.Ready = l.Pack!.Unpack(); });
    }
    /// <summary>Everything of this chamber is on the card (or it isn't one): it can be shown for nothing.</summary>
    bool Whole(Node3D root) { if (!_of.TryGetValue(root, out var r)) return true; if (!r.Want) return false; for (; r.At < r.L.Count; r.At++) if (r.L[r.At] is { Near: > 0, In: false, Whole: false }) return false; return true; }

    int _tick;
    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: detail)");
        if (Walk && Annex.Current is { } wa) WalkTick(wa);
        var cam = GetViewport()?.GetCamera3D(); if (cam == null) return;
        if (_tick++ % 8 == 0)
        {
            var eye = cam.GlobalPosition; float far = Mathf.Min(cam.Far, 200f);
            foreach (var r in _rooms)
            {
                if (!IsInstanceValid(r.Root)) continue;
                float d = r.C.DistanceTo(eye) - r.R - far; foreach (var q in VisualStreamer.Ahead) d = Mathf.Min(d, r.C.DistanceTo(q) - r.R - far);
                if (r.Root.Visible || d < 25) { Near(r, true); r.Gone = 0; }
                else if (r.Want && d > 45 && (r.Gone += delta * 8) > 20) Near(r, false);
            }
        }
        // a little each frame: in for those coming up, out for those left behind
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(), most = (long)(System.Diagnostics.Stopwatch.Frequency * (VisualStreamer.Ahead.Count > 0 ? 1.5f * VisualStreamer.AheadMs : 1) / 1000);
        foreach (var r in _rooms)
            for (; r.At < r.L.Count; r.At++)
            {
                var l = r.L[r.At]; if (l.In == l.Near > 0) continue;
                // unpacked on another core first; this one only hands it to the graphics card
                if (l.Near > 0 && l is { Arr: null, Whole: false, Pack: not null, Ready: null }) { Ask(r); break; }
                _doing = r.Root.Name; Swap(l, l.Near > 0); if (System.Diagnostics.Stopwatch.GetTimestamp() - t0 > most) { r.At++; return; }
            }
    }

    /// <summary>--detailcheck: every chamber made whole as if someone stood in it, then what's drawn, solid and lit in each, to compare two
    /// ways of loading the same map (a line a chamber).</summary>
    internal static void Check(Annex a)
    {
        if (Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--detailcheck") < 0) return;
        foreach (var m in a.Modules)
        {
            if (m.Root == null || !IsInstanceValid(m.Root)) continue; _now?.Shown(m.Root);
            long tris = 0, nodes = 0, shapes = 0; double area = 0, sum = 0; uint mats = 0; int thin = 0;
            void Walk(Node n, Transform3D t)
            {
                nodes++;
                if (n is Node3D n3) t *= n3.Transform;
                if (n is MeshInstance3D { Mesh: { } me } mi && mi.Skin == null)
                {
                    for (int k = 0; k < me.GetSurfaceCount(); k++)
                    {
                        var arr = AnnexMesh.Arrays(me, k); var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var ix = arr[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array ? arr[(int)Mesh.ArrayType.Index].AsInt32Array() : null;
                        int c = ix?.Length ?? v.Length; tris += c / 3; for (int i = 0; i + 2 < c; i += 3) { Vector3 p = v[ix?[i] ?? i], q = v[ix?[i + 1] ?? i + 1], r = v[ix?[i + 2] ?? i + 2]; area += (q - p).Cross(r - p).Length(); }
                        if (me is ArrayMesh am && (am.SurfaceGetArrayIndexLen(k) is var il and > 0 ? il : am.SurfaceGetArrayLen(k)) != c) thin++;   // (what's on the card isn't the whole shape)
                        if (mi.GetActiveMaterial(k) is StandardMaterial3D sm) mats += (uint)sm.AlbedoColor.ToRgba32() + (uint)(sm.AlbedoTexture?.GetWidth() ?? 0) * 31 + (uint)(sm.EmissionEnergyMultiplier * 7) + (uint)sm.Transparency;
                    }
                    var b = t * me.GetAabb(); sum += b.Position.Length() + b.Size.Length();
                }
                if (n is CollisionShape3D { Shape: { } sh } cs) { shapes++; sum += t.Origin.Length() + (sh is BoxShape3D bx ? bx.Size.Length() : sh is ConcavePolygonShape3D cc ? cc.GetFaces().Length : 0); }
                if (n is Light3D li) sum += li.LightEnergy + li.LightColor.R * 3 + li.LightColor.G;
                foreach (var c in n.GetChildren()) Walk(c, t);
            }
            Walk(m.Root, Transform3D.Identity);
            GD.Print($"detailcheck {m.Number}: nodes {nodes} tris {tris} area {area:0.0} shapes {shapes} mats {mats} sum {sum:0.0} thin {thin}");
        }
    }

    /// <summary>For the memory report.</summary>
    internal static string State() { int n = 0, up = 0; long bytes = 0; foreach (var l in All.Values) { n++; if (l.In) up++; bytes += l.Pack?.Bytes ?? 0; } return $"{up} of {n} chamber meshes on the card, packed {bytes / 1048576.0:0.0} MB"; }
}
