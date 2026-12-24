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

    sealed class Entry { public Node3D N = null!; public Vector3 P; public float R = Margin; public bool On; public Aabb? Realm; public Transform3D ToLocal; }

    /// <summary>The eye is in (or by) the place this one builds as you go: SCP-087's flights far under its door.</summary>
    static bool InRealm(Entry e, Vector3 eye) => e.Realm is { } r && r.HasPoint(e.ToLocal * eye);
    readonly List<Entry> _realms = new();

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
    {
        if (_all.Count == 0) return;
        var cam = GetViewport()?.GetCamera3D();
        if (cam == null) return;
        float far = cam.Far;
        if (far > 200f) { ShowAll(); return; }   // fog off: everything's in sight
        float maxIn = far + _maxR;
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
            float rOut = far + e.R + Hyst;
            foreach (var f in _foci) if (e.P.DistanceSquaredTo(f) < rOut * rOut || InRealm(e, f)) { near = true; break; }
            if (!near) (off ??= new List<Entry>()).Add(e);
        }
        if (off != null) foreach (var e in off) { _shown.Remove(e); e.On = false; if (IsInstanceValid(e.N)) { e.N.Visible = false; StreamHidden.Add(e.N); } }

        // on: hidden ones within reach of a focus
        foreach (var e in _realms)
            if (!e.On && IsInstanceValid(e.N))
                foreach (var f in _foci)
                    if (InRealm(e, f)) { e.On = true; StreamHidden.Remove(e.N); e.N.Visible = true; _shown.Add(e); break; }
        int r = (int)Mathf.Ceil(maxIn / Cell);
        foreach (var f in _foci)
        {
            var (cx, cz) = Key(f);
            for (int x = cx - r; x <= cx + r; x++)
                for (int z = cz - r; z <= cz + r; z++)
                    if (_grid.TryGetValue((x, z), out var l))
                        foreach (var e in l)
                            if (!e.On && e.P.DistanceSquaredTo(f) < (far + e.R + 0.3f) * (far + e.R + 0.3f) && IsInstanceValid(e.N))
                            { e.On = true; StreamHidden.Remove(e.N); e.N.Visible = true; _shown.Add(e); }
        }
    }

    void ShowAll()
    {
        if (_shown.Count == _all.Count) return;
        foreach (var e in _all) if (!e.On) { e.On = true; StreamHidden.Remove(e.N); if (IsInstanceValid(e.N)) e.N.Visible = true; _shown.Add(e); }
    }

    float _maxR = Margin;

    /// <summary>Streams a subtree with its own centre and reach, from the bounds of the meshes in it (annex modules, halls:
    /// their origins can be anywhere in them).</summary>
    /// <param name="realm">The space the node uses beyond what is built now, in its own frame: with the eye in there it is
    /// always shown (SCP-087 is built flight by flight, and past its first flights the whole stairwell went black).</param>
    public void AddBounded(Node3D n, Aabb? realm = null)
    {
        if (Off) return;
        Aabb? box = null;
        void Walk(Node c, Transform3D t)
        {
            if (c is GeometryInstance3D vi && vi.Visible)
            {
                var b = t * vi.GetAabb();
                box = box is { } bb ? bb.Merge(b) : b;
            }
            foreach (var ch in c.GetChildren()) Walk(ch, ch is Node3D n3 ? t * n3.Transform : t);
        }
        var root = n.IsInsideTree() ? n.GlobalTransform : n.Transform;
        Walk(n, root);
        if (box is not { } a) return;
        float reach = a.Size.Length() / 2f + 4f;
        _maxR = Mathf.Max(_maxR, reach);
        Add(n, a.GetCenter(), reach);
        if (realm is { } rl) { var e = _all[^1]; e.Realm = rl.Grow(4); e.ToLocal = root.AffineInverse(); _realms.Add(e); }
    }

    public override void _Notification(int what) { if (what == NotificationPredelete) Clear(); }

    /// <summary>Forget everything (the streamer's nodes are being freed).</summary>
    public void Clear()
    {
        foreach (var e in _all) StreamHidden.Remove(e.N);
        _all.Clear(); _realms.Clear(); _grid.Clear(); _shown.Clear();
    }
}
