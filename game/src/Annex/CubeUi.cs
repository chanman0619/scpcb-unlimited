using System;
using System.Collections.Generic;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-090 in your hands (user 2026-12-17: "using the item will bring up a cube render of it, click and drag can move
/// the faces like a real rubiks cube"): a 4 x 4 x 4 puzzle cube rendered in its own little 3D world. Drag across a face
/// to turn the slice under the cursor the way you dragged (any of the four slices on every axis, like the real thing);
/// drag the background to turn the cube round to look at it; right-click or Esc puts it away. It comes scrambled and
/// keeps its state between uses. Each finished turn calls <see cref="Twisted"/>.
/// Faces (as the item model): 0 top +y, 1 bottom -y, 2 -z, 3 +z, 4 -x, 5 +x.
/// </summary>
public partial class CubeUi : Control
{
    const int N = 4;
    const float Half = N / 2f;   // the cube spans -Half..Half (one unit per cubie)

    SubViewport _vp = null!;
    Camera3D _cam = null!;
    Node3D _root = null!;
    readonly List<Node3D> _cubies = new();
    readonly List<(MeshInstance3D mesh, int colour)> _stickers = new();
    float _yaw = -35, _pitch = 28;
    Label _help = null!;
    public Font? TextFont;

    /// <summary>A turn has been completed.</summary>
    public Action? Twisted;
    /// <summary>Every face is one symbol: called once, after the turn that solved it (its own turns included).</summary>
    public Action? Solved;
    Action? _closed;

    // the drag in progress
    bool _down, _decided;
    Vector2 _from;
    Vector3? _hit;   // cube-local point on the surface under the press
    // the turn being animated
    readonly List<(Node3D n, Transform3D start)> _turning = new();
    Vector3 _axis; float _angle, _target;
    readonly Random _rng = new();
    // SCP-090 turns one of its own layers every 2.8 s while it is held (per the article). These turns are its own,
    // so they don't count as the holder's twists.
    const float SelfTurnEvery = 2.8f;
    float _selfT;
    bool _selfTurn;

    public bool Open => Visible;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        AddChild(new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1 });
        var box = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1 };
        AddChild(box);
        _vp = new SubViewport { OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, HandleInputLocally = false };
        box.AddChild(_vp);
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(1, 1, 1), AmbientLightEnergy = 0.55f };
        _vp.AddChild(new WorldEnvironment { Environment = env });
        _cam = new Camera3D { Fov = 32, Position = new Vector3(0, 0, 13.5f) };
        _vp.AddChild(_cam);
        var sun = new DirectionalLight3D { LightEnergy = 1.1f };
        sun.RotationDegrees = new Vector3(-40, -30, 0);
        _vp.AddChild(sun);
        _root = new Node3D();
        _vp.AddChild(_root);
        Build();
        // 8-15 random turns (user 2026-12-17), never left solved by turns that undo each other
        do Scramble(_rng.Next(8, 16)); while (IsSolved());
        _help = new Label { Text = "Drag across a face to turn it.   Drag outside the cube to turn it round.   Right-click or Esc: put it away.", HorizontalAlignment = HorizontalAlignment.Center, AnchorLeft = 0, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetTop = -60, OffsetBottom = -30 };
        if (TextFont != null) _help.AddThemeFontOverride("font", TextFont);
        _help.AddThemeFontSizeOverride("font_size", 18);
        _help.AddThemeColorOverride("font_color", new Color(0.85f, 0.85f, 0.85f));
        AddChild(_help);
        ApplyView();
    }

    void Build()
    {
        var core = new StandardMaterial3D { AlbedoColor = new Color(0.04f, 0.04f, 0.04f), Roughness = 0.5f };
        var coreMesh = new BoxMesh { Size = Vector3.One * 0.97f, Material = core };
        for (int x = 0; x < N; x++)
            for (int y = 0; y < N; y++)
                for (int z = 0; z < N; z++)
                {
                    bool outside = x == 0 || y == 0 || z == 0 || x == N - 1 || y == N - 1 || z == N - 1;
                    if (!outside) continue;
                    var c = new Node3D { Position = new Vector3(x, y, z) - Vector3.One * (Half - 0.5f) };
                    c.AddChild(new MeshInstance3D { Mesh = coreMesh });
                    void Sticker(Vector3 normal, int face)
                    {
                        // a flat etched tile facing out (see AnnexModels11.Cube090)
                        var m = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(0.9f, 0.9f) }, MaterialOverride = AnnexModels11.Sticker090Mat(face),
                            Basis = normal == Vector3.Down ? new Basis(Vector3.Right, Mathf.Pi) : new Basis(new Quaternion(Vector3.Up, normal)), Position = normal * 0.502f };
                        c.AddChild(m);
                        _stickers.Add((m, face));
                    }
                    if (y == N - 1) Sticker(Vector3.Up, 0);
                    if (y == 0) Sticker(Vector3.Down, 1);
                    if (z == 0) Sticker(Vector3.Forward, 2);
                    if (z == N - 1) Sticker(Vector3.Back, 3);
                    if (x == 0) Sticker(Vector3.Left, 4);
                    if (x == N - 1) Sticker(Vector3.Right, 5);
                    _root.AddChild(c);
                    _cubies.Add(c);
                }
    }

    /// <summary>Random slice turns, applied at once (no animation).</summary>
    public void Scramble(int moves)
    {
        for (int k = 0; k < moves; k++)
        {
            int axis = _rng.Next(3), layer = _rng.Next(N), dir = _rng.Next(2) * 2 - 1;
            BeginTurn(axis, layer, dir);
            FinishTurn(false);
        }
    }

    public void Begin(Action? closed)
    {
        _closed = closed;
        Visible = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _down = false;
        _selfT = 0;
    }

    public void Close()
    {
        if (!Visible) return;
        if (_turning.Count > 0) FinishTurn(true);
        Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        var cb = _closed; _closed = null;
        cb?.Invoke();
    }

    void ApplyView() => _root.Rotation = new Vector3(Mathf.DegToRad(_pitch), Mathf.DegToRad(_yaw), 0);

    // ------------------------------------------------------------------ input

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape } or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            GetViewport().SetInputAsHandled();
            Close();
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mb)
        {
            AcceptEvent();
            if (mb.Pressed) { _down = true; _decided = false; _from = mb.Position; _hit = Pick(mb.Position); }
            else _down = false;
            return;
        }
        if (e is InputEventMouseMotion mm && _down)
        {
            AcceptEvent();
            if (_hit == null)
            {
                _yaw += mm.Relative.X * 0.4f;
                _pitch = Mathf.Clamp(_pitch + mm.Relative.Y * 0.4f, -80, 80);
                ApplyView();
                return;
            }
            if (_decided || _turning.Count > 0) return;
            var drag = mm.Position - _from;
            if (drag.Length() < 12) return;
            _decided = true;
            DecideTurn(_hit.Value, drag);
        }
    }

    /// <summary>The cube-local point under a screen position (null: the background).</summary>
    Vector3? Pick(Vector2 screen)
    {
        var p = screen * (Vector2)_vp.Size / Size;
        var o = _cam.ProjectRayOrigin(p); var d = _cam.ProjectRayNormal(p);
        var inv = _root.GlobalTransform.AffineInverse();
        var lo = inv * o; var ld = (inv.Basis * d).Normalized();
        // the slab test against -Half..Half on every axis
        float t0 = float.NegativeInfinity, t1 = float.PositiveInfinity;
        for (int a = 0; a < 3; a++)
        {
            if (Mathf.Abs(ld[a]) < 1e-6f) { if (Mathf.Abs(lo[a]) > Half) return null; continue; }
            float ta = (-Half - lo[a]) / ld[a], tb = (Half - lo[a]) / ld[a];
            t0 = Mathf.Max(t0, Mathf.Min(ta, tb)); t1 = Mathf.Min(t1, Mathf.Max(ta, tb));
        }
        if (t0 > t1 || t1 < 0) return null;
        return lo + ld * t0;
    }

    Vector2 Screen(Vector3 local) => _cam.UnprojectPosition(_root.GlobalTransform * local) * Size / (Vector2)_vp.Size;

    void DecideTurn(Vector3 h, Vector2 drag)
    {
        // the face pressed: the axis the point sits furthest out on
        int ni = Mathf.Abs(h.X) >= Mathf.Abs(h.Y) && Mathf.Abs(h.X) >= Mathf.Abs(h.Z) ? 0 : Mathf.Abs(h.Y) >= Mathf.Abs(h.Z) ? 1 : 2;
        var n = Vector3.Zero; n[ni] = Mathf.Sign(h[ni]);
        // which way along the face the drag went: the in-face axis whose screen direction best matches it
        Vector3 best = Vector3.Zero; float bestScore = 0;
        for (int a = 0; a < 3; a++)
        {
            if (a == ni) continue;
            var t = Vector3.Zero; t[a] = 1;
            var sp = Screen(h + t * 0.6f) - Screen(h);
            if (sp.LengthSquared() < 1e-4f) continue;
            float s = sp.Normalized().Dot(drag.Normalized());
            if (Mathf.Abs(s) > Mathf.Abs(bestScore)) { bestScore = s; best = t * Mathf.Sign(s); }
        }
        if (best == Vector3.Zero) return;
        // turning about n x d moves the surface under the cursor along d
        var r = n.Cross(best);
        int k = Mathf.Abs(r.X) > 0.5f ? 0 : Mathf.Abs(r.Y) > 0.5f ? 1 : 2;
        int layer = Mathf.Clamp(Mathf.FloorToInt(h[k] + Half), 0, N - 1);
        BeginTurn(k, layer, Mathf.Sign(r[k]));
    }

    // ------------------------------------------------------------------ turning

    void BeginTurn(int axis, int layer, int dir)
    {
        _turning.Clear();
        float at = layer - (Half - 0.5f);
        foreach (var c in _cubies)
            if (Mathf.Abs(c.Position[axis] - at) < 0.25f) _turning.Add((c, c.Transform));
        _axis = Vector3.Zero; _axis[axis] = 1;
        _angle = 0; _target = dir * Mathf.Pi / 2;
    }

    void FinishTurn(bool notify)
    {
        var rot = new Transform3D(new Basis(_axis, _target), Vector3.Zero);
        foreach (var (n, start) in _turning)
        {
            var t = rot * start;
            // snapped to the grid, so errors never build up
            var b = t.Basis;
            for (int i = 0; i < 3; i++) b[i] = new Vector3(Mathf.Round(b[i].X), Mathf.Round(b[i].Y), Mathf.Round(b[i].Z));
            var p = t.Origin;
            n.Transform = new Transform3D(b, new Vector3(Mathf.Round(p.X * 2) / 2, Mathf.Round(p.Y * 2) / 2, Mathf.Round(p.Z * 2) / 2));
        }
        _turning.Clear();
        if (notify && !_selfTurn) Twisted?.Invoke();
        _selfTurn = false;
        if (notify && IsSolved()) Solved?.Invoke();
    }

    public override void _Process(double delta)
    {
        if (Visible && _turning.Count == 0 && !_down && (_selfT += (float)delta) >= SelfTurnEvery)
        {
            _selfT = 0;
            BeginTurn(_rng.Next(3), _rng.Next(N), _rng.Next(2) * 2 - 1);
            _selfTurn = true;
            ScpcbD.World.Sfx.Play2D(this, AnnexMesh.AssetPath($"chessmove{_rng.Next(3)}.wav"), 0.35f);   // a soft click as it turns
        }
        if (_turning.Count == 0) return;
        _angle = Mathf.MoveToward(_angle, _target, (float)delta * Mathf.Pi * 2.8f);
        var rot = new Transform3D(new Basis(_axis, _angle), Vector3.Zero);
        foreach (var (n, start) in _turning) n.Transform = rot * start;
        if (Mathf.IsEqualApprox(_angle, _target)) FinishTurn(true);
    }

    /// <summary>The colours on each face, in the item model's layout (cell = row * 4 + column; rows along z for the top
    /// and bottom, along y for the sides; columns along x, or z for the x faces), so the item and the monitor match.</summary>
    public bool IsSolved()
    {
        var f = Faces();
        for (int a = 0; a < 6; a++)
            for (int i = 1; i < 16; i++)
                if (f[a, i] != f[a, 0]) return false;
        return true;
    }

    /// <summary>Co-op: every cubie's place and turn (the cube's whole state), to carry it between machines. The cubies
    /// are made in the same order everywhere.</summary>
    public byte[] State()
    {
        using var ms = new System.IO.MemoryStream(); using var w = new System.IO.BinaryWriter(ms);
        foreach (var c in _cubies)
        {
            var t = c.Transform;
            for (int i = 0; i < 3; i++) { w.Write((sbyte)Mathf.Round(t.Basis[i].X)); w.Write((sbyte)Mathf.Round(t.Basis[i].Y)); w.Write((sbyte)Mathf.Round(t.Basis[i].Z)); }
            w.Write((sbyte)Mathf.Round(t.Origin.X * 2)); w.Write((sbyte)Mathf.Round(t.Origin.Y * 2)); w.Write((sbyte)Mathf.Round(t.Origin.Z * 2));
        }
        w.Flush();
        return ms.ToArray();
    }

    public void SetState(byte[] s)
    {
        if (s.Length != _cubies.Count * 12) return;
        if (_turning.Count > 0) { _turning.Clear(); }
        for (int k = 0; k < _cubies.Count; k++)
        {
            int o = k * 12;
            var b = new Basis(new Vector3((sbyte)s[o], (sbyte)s[o + 1], (sbyte)s[o + 2]), new Vector3((sbyte)s[o + 3], (sbyte)s[o + 4], (sbyte)s[o + 5]), new Vector3((sbyte)s[o + 6], (sbyte)s[o + 7], (sbyte)s[o + 8]));
            _cubies[k].Transform = new Transform3D(b, new Vector3((sbyte)s[o + 9], (sbyte)s[o + 10], (sbyte)s[o + 11]) / 2f);
        }
    }

    public int[,] Faces()
    {
        var f = new int[6, N * N];
        var inv = _root.GlobalTransform.AffineInverse();
        foreach (var (m, colour) in _stickers)
        {
            var p = inv * m.GlobalPosition;
            int ni = Mathf.Abs(p.X) >= Mathf.Abs(p.Y) && Mathf.Abs(p.X) >= Mathf.Abs(p.Z) ? 0 : Mathf.Abs(p.Y) >= Mathf.Abs(p.Z) ? 1 : 2;
            int face = ni switch { 1 => p.Y > 0 ? 0 : 1, 2 => p.Z < 0 ? 2 : 3, _ => p.X < 0 ? 4 : 5 };
            float u = ni == 0 ? p.Z : p.X, v = ni == 1 ? p.Z : p.Y;
            int col = Mathf.Clamp(Mathf.FloorToInt(u + Half), 0, N - 1), row = Mathf.Clamp(Mathf.FloorToInt(v + Half), 0, N - 1);
            f[face, row * N + col] = colour;
        }
        return f;
    }
}
