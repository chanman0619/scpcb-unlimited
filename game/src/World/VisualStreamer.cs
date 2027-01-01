using System.Collections.Generic;
using Godot;

namespace ScpcbD.World;

/// <summary>
/// Load time (user 2026-12-19). Godot files every shown mesh instance with the renderer the first time it is drawn or
/// anything is freed (~0.1 ms each), and the map has tens of thousands of them: that was 3 s at the end of loading and
/// again on the first frame. Rooms and doors now start hidden, and only the ones within reach of the camera are shown:
/// the camera's far plane (the fog's reach, at most ~56 m) plus a room's size. Hidden nodes still collide, trigger,
/// play sound and run their logic; only drawing stops. Security-camera screens in reach also show what their camera
/// sees. With fog off (far plane 500 m) everything ends up shown. --nostream shows everything from the start.
/// </summary>
public partial class VisualStreamer : Node
{
    public static readonly bool Off = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nostream") >= 0;

    /// <summary>Added to the far plane: the farthest a room's geometry reaches from its origin (2x2 tram hall ~ 32 m).</summary>
    const float Margin = 34f, Hyst = 8f, Cell = 32f;

    sealed class Entry { public Node3D N = null!; public Vector3 P; public float R = Margin; public bool On; public Aabb? Realm; public Transform3D ToLocal; public Aabb? Box; }

    /// <summary>The eye is in (or by) the place this one builds as you go: SCP-087's flights far under its door.</summary>
    static bool InRealm(Entry e, Vector3 eye) => e.Realm is { } r && r.HasPoint(e.ToLocal * eye);
    readonly List<Entry> _realms = new();
    /// <summary>Told of each thing about to be drawn again (AnnexDetail puts its shapes in).</summary>
    public System.Action<Node3D>? Showing;
    /// <summary>Whether a thing can be shown without anything having to be made for it first (AnnexDetail).</summary>
    public System.Func<Node3D, bool>? Ready;
    /// <summary>Places the player may be put down at any moment - the other end of the lift or stairs they're near (Shafts), of the tram they've
    /// called for: what's round them is made ready and shown a little at a time beforehand (freezes, 2026-12-31).</summary>
    public static readonly List<Vector3> Ahead = new(); int _aheadIn; static readonly Dictionary<string, Vector3[]> _ahead = new();
    /// <summary>What a frame may spend on it, in milliseconds (more while the screen is black).</summary>
    public static float AheadMs = 1;
    /// <summary>One kind of way's far ends (null: none now).</summary>
    public static void Expect(string way, params Vector3[]? at)
    {
        bool none = at == null || at.Length == 0; if (none ? !_ahead.Remove(way) : _ahead.TryGetValue(way, out var was) && System.Linq.Enumerable.SequenceEqual(was, at!)) return;
        if (!none) _ahead[way] = at!; Ahead.Clear(); foreach (var a in _ahead.Values) Ahead.AddRange(a);
    }
    public static void ExpectNothing() { _ahead.Clear(); Ahead.Clear(); }
    void LookAhead(float far)
    {
        if (Ahead.Count == 0 || --_aheadIn > 0) return; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(), most = (long)(System.Diagnostics.Stopwatch.Frequency * AheadMs / 1000); bool any = false;
        foreach (var e in _all)
        {
            if (e.On || !IsInstanceValid(e.N)) continue; bool near = false; foreach (var p in Ahead) if (Near(e, p, far)) { near = true; break; }
            if (!near) continue; any = true; if (Ready != null && !Ready(e.N)) continue;
            Show(e); if (System.Diagnostics.Stopwatch.GetTimestamp() - t0 > most) return;
        }
        if (!any) _aheadIn = 20;
    }
    /// <summary>A streamed node's centre and reach.</summary>
    public (Vector3 c, float r)? Where(Node3D n) { foreach (var e in _all) if (e.N == n) return (e.P, e.R); return null; }
    void Show(Entry e) { Showing?.Invoke(e.N); e.On = true; StreamHidden.Remove(e.N); e.N.Visible = true; _shown.Add(e); }

    /// <summary>Rooms bigger than Margin (tunnels far under their own door, the gates' grounds): gone by their box, not their origin.</summary>
    readonly List<Entry> _big = new();

    /// <summary>In reach of an eye that sees <paramref name="far"/> metres.</summary>
    static bool Near(Entry e, Vector3 eye, float far)
    {
        if (e.Box is { } b) return eye.DistanceSquaredTo(eye.Clamp(b.Position, b.End)) < far * far;
        return e.P.DistanceSquaredTo(eye) < (far + e.R) * (far + e.R);
    }

    /// <summary>Once the rooms are complete: those whose geometry reaches past Margin from their origin are streamed by their
    /// real bounds. SCP-939's tunnels go 87 m out from the room's origin, so without night vision's longer view whole
    /// stretches of them weren't drawn (player report 2026-12-26); SCP-049's tunnels and the gates a little too.</summary>
    public void FitBig(System.Func<Node3D, string?> kind)
    {
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nofit") >= 0) return;   // (test: as it was before)
        // rooms of one kind are copies: measured once, in their own space (load time: 0.44 s for 3,300 things)
        var known = new Dictionary<(string, int), Aabb?>();
        Aabb? Of(Node3D n)
        {
            if (kind(n) is not { } k) return Bounds(n);
            var key = (k, n.GetChildCount()); var xf = n.IsInsideTree() ? n.GlobalTransform : n.Transform;
            if (!known.TryGetValue(key, out var local)) known[key] = local = Bounds(n) is { } w ? xf.AffineInverse() * w : null;
            return local is { } l ? xf * l : null;
        }
        foreach (var e in _all)
        {
            if (e.Box != null || e.Realm != null || Of(e.N) is not { } b) continue;
            float worst = 0;
            for (int i = 0; i < 8; i++) worst = Mathf.Max(worst, b.GetEndpoint(i).DistanceTo(e.P));
            if (worst <= e.R) continue;
            _grid[Key(e.P)].Remove(e);
            e.Box = b.Grow(2);
            _big.Add(e);
        }
    }

    static Aabb? Bounds(Node3D n)
    {
        Aabb? box = null;
        void Walk(Node c, Transform3D t)
        {
            if (c is GeometryInstance3D vi && (vi.Visible || vi == n))
            {
                var b = t * vi.GetAabb();
                box = box is { } bb ? bb.Merge(b) : b;
            }
            foreach (var ch in c.GetChildren()) Walk(ch, ch is Node3D n3 ? t * n3.Transform : t);
        }
        Walk(n, n.IsInsideTree() ? n.GlobalTransform : n.Transform);
        return box;
    }

    /// <summary>Nodes hidden only by a streamer: still "out" for game logic.</summary>
    internal static readonly HashSet<Node> StreamHidden = new();

    /// <summary>IsVisibleInTree, but a node hidden only because a streamer has it out of the camera's reach still counts as
    /// shown: game logic (S-NAV, SCPs choosing prey, ...) must see the same world whatever the camera's position.</summary>
    public static bool VisibleInTree(Node n)
    {
        if (!n.IsInsideTree()) return false;
        for (Node? p = n; p != null; p = p.GetParent())
            if (p is Node3D q && !q.Visible && !StreamHidden.Contains(q)) return false;
            else if (p is CanvasItem c && !c.Visible) return false;
        return true;
    }
    /// <summary>A second camera the player is looking through (SCP-115's controller): what is round it is drawn and lit too.</summary>
    public static Vector3? RemoteEye;
    /// <summary>Things that have left the place they still hang under (SCP-053, SCP-075, SCP-017's shadow...), by the node
    /// streamed: with one in reach of the eye that place stays drawn, else it would vanish before the player's eyes
    /// (user 2026-12-27, SCP-027's swarm and SCP-153's drains). Kept by the annex.</summary>
    public readonly Dictionary<Node3D, List<Vector3>> Strays = new();
    bool StrayNear(Node3D n, Vector3 eye, float far)
    {
        if (Strays.Count == 0 || !Strays.TryGetValue(n, out var l)) return false;
        foreach (var p in l) if (p.DistanceSquaredTo(eye) < (far + 4) * (far + 4)) return true;
        return false;
    }

    readonly Dictionary<(int, int), List<Entry>> _grid = new();
    readonly List<Entry> _all = new();
    readonly HashSet<Entry> _shown = new();
    readonly List<Vector3> _foci = new();
    public int Total => _all.Count;
    public int Shown => _shown.Count;

    /// <summary>Hides a node and streams it from now on (its origin is taken as its centre).</summary>
    public void Add(Node3D n, Vector3 globalPos, float reach = Margin)
    {
        if (Off) return;
        n.Visible = false;
        StreamHidden.Add(n);
        var e = new Entry { N = n, P = globalPos, R = reach };
        _all.Add(e);
        var k = Key(globalPos);
        if (!_grid.TryGetValue(k, out var l)) _grid[k] = l = new List<Entry>();
        l.Add(e);
    }

    // last in the frame: a camera moved (or teleported) earlier in the frame is seen before anything is drawn
    public VisualStreamer() { ProcessPriority = int.MaxValue; }

    static (int, int) Key(Vector3 p) => ((int)Mathf.Floor(p.X / Cell), (int)Mathf.Floor(p.Z / Cell));

    readonly List<Vector3> _was = new(); float _farWas; int _lookIn;
    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: visuals)");
        if (_all.Count == 0) return;
        var cam = GetViewport()?.GetCamera3D();
        if (cam == null) return;
        float far = cam.Far;
        if (far > 200f) { ShowAll(); return; }   // fog off: everything's in sight
        LookAhead(far); float maxIn = far + _maxR;
        _foci.Clear();
        _foci.Add(cam.GlobalPosition);
        if (RemoteEye is { } re) _foci.Add(re);
        foreach (var sc in SecurityCam.All)
            if (IsInstanceValid(sc) && sc.ScreenGlobal is { } s && sc.FeedEye is { } eye && s.DistanceSquaredTo(cam.GlobalPosition) < far * far) _foci.Add(eye);

        // the eyes all but where they were at the last look: nothing has changed (things added since wait a few frames at most)
        bool same = _foci.Count == _was.Count && Mathf.Abs(far - _farWas) < 0.1f && --_lookIn > 0;
        for (int i = 0; same && i < _foci.Count; i++) same = _foci[i].DistanceSquaredTo(_was[i]) < 0.04f;
        if (same) return;
        _was.Clear(); _was.AddRange(_foci); _farWas = far; _lookIn = 12;

        // off: shown ones now out of every focus's reach (with hysteresis)
        List<Entry>? off = null;
        foreach (var e in _shown)
        {
            bool near = false;
            foreach (var f in _foci) if (Near(e, f, far + Hyst) || InRealm(e, f) || StrayNear(e.N, f, far + Hyst)) { near = true; break; }
            if (!near) foreach (var p in Ahead) if (Near(e, p, far + Hyst)) { near = true; break; }
            if (!near) (off ??= new List<Entry>()).Add(e);
        }
        if (off != null) foreach (var e in off) { _shown.Remove(e); e.On = false; if (IsInstanceValid(e.N)) { e.N.Visible = false; StreamHidden.Add(e.N); } }

        // on: hidden ones within reach of a focus
        foreach (var e in _realms)
            if (!e.On && IsInstanceValid(e.N))
                foreach (var f in _foci)
                    if (InRealm(e, f)) { Show(e); break; }
        foreach (var e in _big)
            if (!e.On && IsInstanceValid(e.N))
                foreach (var f in _foci)
                    if (Near(e, f, far + 0.3f)) { Show(e); break; }
        if (Strays.Count > 0)
            foreach (var e in _all)
                if (!e.On && Strays.ContainsKey(e.N) && IsInstanceValid(e.N))
                    foreach (var f in _foci)
                        if (StrayNear(e.N, f, far + 0.3f)) { Show(e); break; }
        int r = (int)Mathf.Ceil(maxIn / Cell);
        foreach (var f in _foci)
        {
            var (cx, cz) = Key(f);
            for (int x = cx - r; x <= cx + r; x++)
                for (int z = cz - r; z <= cz + r; z++)
                    if (_grid.TryGetValue((x, z), out var l))
                        foreach (var e in l)
                            if (!e.On && Near(e, f, far + 0.3f) && IsInstanceValid(e.N))
                                Show(e);
        }
    }

    void ShowAll()
    {
        if (_shown.Count == _all.Count) return;
        foreach (var e in _all) if (!e.On && IsInstanceValid(e.N)) Show(e);
    }

    float _maxR = Margin;

    /// <summary>Streams a subtree with its own centre and reach, from the bounds of the meshes in it (annex modules, halls:
    /// their origins can be anywhere in them).</summary>
    /// <param name="realm">The space the node uses beyond what is built now, in its own frame: with the eye in there it is
    /// always shown (SCP-087 is built flight by flight, and past its first flights the whole stairwell went black).</param>
    public void AddBounded(Node3D n, Aabb? realm = null)
    {
        if (Off) return;
        var root = n.IsInsideTree() ? n.GlobalTransform : n.Transform;
        if (Bounds(n) is not { } a) return;
        float reach = a.Size.Length() / 2f + 4f;
        _maxR = Mathf.Max(_maxR, reach);
        Add(n, a.GetCenter(), reach);
        if (realm is { } rl) { var e = _all[^1]; e.Realm = rl.Grow(4); e.ToLocal = root.AffineInverse(); _realms.Add(e); }
    }

    /// <summary>Test (--streamcheck): everything streamed whose drawn geometry reaches further from its centre than the
    /// streamer thinks. Standing out there it isn't drawn at all, unless the view is long enough (night vision goggles:
    /// player report 2026-12-26, SCP-939's tunnels).</summary>
    public List<string> Audit()
    {
        var bad = new List<string>();
        foreach (var e in _all)
        {
            if (!IsInstanceValid(e.N)) continue;
            float worst = 0; Vector3 at = default; string what = "";
            void Walk(Node c)
            {
                if (c is MeshInstance3D { Mesh: not null } or MultiMeshInstance3D { Multimesh: not null })
                {
                    var g = (GeometryInstance3D)c; var b = g.GlobalTransform * g.GetAabb();
                    for (int i = 0; i < 8; i++)
                    {
                        var q = b.GetEndpoint(i); float d = e.Box is { } bx ? e.R + q.DistanceTo(q.Clamp(bx.Position, bx.End)) : q.DistanceTo(e.P);
                        if (d > worst) { worst = d; at = q - e.P; what = c.Name; }
                    }
                }
                foreach (var ch in c.GetChildren()) Walk(ch);
            }
            Walk(e.N);
            if (worst > e.R + 0.5f && e.Realm == null) bad.Add($"{e.N.Name}: reach {e.R:0} m, geometry out to {worst:0} m ({what}, {at:0})");
        }
        return bad;
    }

    public override void _Notification(int what) { if (what == NotificationPredelete) Clear(); }

    /// <summary>Forget everything (the streamer's nodes are being freed).</summary>
    public void Clear()
    {
        foreach (var e in _all) StreamHidden.Remove(e.N);
        _all.Clear(); _realms.Clear(); _big.Clear(); _grid.Clear(); _shown.Clear();
    }
}
