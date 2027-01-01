using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using S = ScpcbD.Sim.Map.SubLevelSpecs;

namespace ScpcbD.World;

/// <summary>
/// The control panel beside a sub-level lift, one on each floor (user 2026-12-31): when the lift has failed its wiring is put right by hand on either of
/// them. Turn the pieces of wire until the supply reaches the motor, the brake and the doors, then throw the main switch. A live wire that ends in the
/// air shorts: a shock, a bang, and a few pieces knocked round. Nothing stops for it: whatever was coming is still coming.
/// </summary>
public partial class LiftPanel : Control
{
    // ---------------------------------------------------------------- the wiring
    public sealed class Wiring
    {
        public readonly int W, H, Supply; public readonly int[] Out = new int[3]; public readonly int[,] Tile; public bool Solved;
        // the sides of a piece: 1 right, 2 down, 4 left, 8 up
        static readonly (int dx, int dy)[] D = { (1, 0), (0, 1), (-1, 0), (0, -1) };
        public static int Turned(int t) => (t << 1 | t >> 3) & 15;
        public Wiring(int w, int h, int seed)
        {
            W = w; H = h; Tile = new int[w, h]; var g = new System.Random(seed); Supply = g.Next(h);
            var rows = Enumerable.Range(0, h).OrderBy(_ => g.Next()).Take(3).OrderBy(x => x).ToArray(); for (int i = 0; i < 3; i++) Out[i] = rows[i];
            // a tree over every cell, then cut back to what joins the supply and the three outputs
            var seen = new bool[w, h]; var st = new Stack<(int x, int y)>(); st.Push((0, Supply)); seen[0, Supply] = true;
            while (st.Count > 0)
            {
                var (x, y) = st.Peek(); var ways = Enumerable.Range(0, 4).Where(k => In(x + D[k].dx, y + D[k].dy) && !seen[x + D[k].dx, y + D[k].dy]).ToList(); if (ways.Count == 0) { st.Pop(); continue; }
                int d = ways[g.Next(ways.Count)]; int nx = x + D[d].dx, ny = y + D[d].dy; Tile[x, y] |= 1 << d; Tile[nx, ny] |= 1 << (d + 2) % 4; seen[nx, ny] = true; st.Push((nx, ny));
            }
            Tile[0, Supply] |= 4; foreach (int r in Out) Tile[w - 1, r] |= 1;
            for (bool cut = true; cut;) { cut = false; for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (Tile[x, y] is 1 or 2 or 4 or 8) { int d = (int)System.Math.Log2(Tile[x, y]); Tile[x, y] = 0; Tile[x + D[d].dx, y + D[d].dy] &= ~(1 << (d + 2) % 4); cut = true; } }
            // odd lengths of wire in the empty places, and every piece turned
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (Tile[x, y] == 0 && g.NextDouble() < 0.7) Tile[x, y] = g.Next(3) == 0 ? 5 : 3; _right = (int[,])Tile.Clone();
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) for (int k = g.Next(4); k > 0; k--) Tile[x, y] = Turned(Tile[x, y]);
            if (Done) Tile[0, Supply] = Turned(Tile[0, Supply]);
        }
        bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
        public bool Has(int x, int y, int side) => In(x, y) && (Tile[x, y] >> side & 1) == 1;
        /// <summary>The pieces the supply reaches.</summary>
        public HashSet<(int x, int y)> Live()
        {
            var on = new HashSet<(int, int)>(); if (!Has(0, Supply, 2)) return on; var q = new Queue<(int x, int y)>(); q.Enqueue((0, Supply)); on.Add((0, Supply));
            while (q.Count > 0) { var (x, y) = q.Dequeue(); for (int k = 0; k < 4; k++) { int nx = x + D[k].dx, ny = y + D[k].dy; if (Has(x, y, k) && Has(nx, ny, (k + 2) % 4) && on.Add((nx, ny))) q.Enqueue((nx, ny)); } }
            return on;
        }
        public bool Fed(int output, HashSet<(int x, int y)> live) => live.Contains((W - 1, Out[output])) && Has(W - 1, Out[output], 0);
        /// <summary>The ends of live wire that touch nothing.</summary>
        public List<(int x, int y, int side)> Loose(HashSet<(int x, int y)> live)
        {
            var l = new List<(int, int, int)>(); foreach (var (x, y) in live) for (int k = 0; k < 4; k++) { if (!Has(x, y, k) || Has(x + D[k].dx, y + D[k].dy, (k + 2) % 4)) continue; if (k == 2 && x == 0 && y == Supply || k == 0 && x == W - 1 && Out.Contains(y)) continue; l.Add((x, y, k)); } return l;
        }
        public bool Done { get { var v = Live(); return Fed(0, v) && Fed(1, v) && Fed(2, v) && Loose(v).Count == 0; } }
        readonly int[,] _right;
        /// <summary>For the tests: every piece as it was made.</summary>
        public bool Solve() { System.Array.Copy(_right, Tile, Tile.Length); return Done; }
        /// <summary>One piece turned once towards how it was made; false when there are none left to turn.</summary>
        public bool Step() { for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) if (Tile[x, y] != _right[x, y]) { Tile[x, y] = Turned(Tile[x, y]); return true; } return false; }
    }

    // ---------------------------------------------------------------- the screen
    public static LiftPanel? Instance; static readonly Dictionary<string, Wiring> _left = new();
    public ScpcbD.Player.PlayerController Player = null!; public Shaft? At; public System.Action<Shaft>? Fixed;
    Wiring _w = null!; string _key = ""; Vector2 _mouse; Font _font = null!; float _flash, _done = -1, _time, _hurt; string _say = ""; float _sayT; (int x, int y)? _bang; bool _switchDown, _auto; float _autoT; public bool Auto => _auto;
    public static bool Seen(Node3D n, ScpcbD.Player.PlayerController p, float reach, float aim) { var to = n.GlobalPosition + n.GlobalBasis.Z * 0.1f - p.Camera.GlobalPosition; return to.Length() <= reach && to.Normalized().Dot(-p.Camera.GlobalBasis.Z) >= aim; }
    public bool IsOpen => Visible; public Wiring Now => _w;
    static readonly string[] Names = { "MOTOR", "BRAKE", "DOORS" };

    public override void _Ready()
    {
        Instance = this; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop; Visible = false;
        var fp = GamePaths.Resolve(@"GFX\font\cour\Courier New.ttf"); if (System.IO.File.Exists(fp)) { var ff = new FontFile(); ff.LoadDynamicFont(fp); _font = ff; } else _font = ThemeDB.FallbackFont;
    }
    public override void _ExitTree() { if (Instance == this) Instance = null; }
    /// <summary>A new game or a load: nothing half done.</summary>
    public static void Forget() => _left.Clear();

    /// <summary>"auto": SCP-117 does it.</summary>
    public void Open(Shaft s, bool up, bool auto = false)
    {
        At = s; _auto = auto; _autoT = 0.8f; _key = $"{s.P.Sub}/{s.P.Index}/{(up ? 1 : 0)}";
        if (!_left.TryGetValue(_key, out _w!)) { int lv = Mathf.Clamp(ScpcbD.Core.Difficulty.Level, 0, 3); var (w, h) = lv switch { 0 => (4, 3), 1 => (5, 4), 2 => (6, 4), _ => (6, 5) }; _left[_key] = _w = new Wiring(w, h, System.Random.Shared.Next()); }
        _done = -1; _flash = 0; _bang = null; _switchDown = false; _hurt = Player.Injuries; _say = ""; _sayT = 0; Visible = true; Player.Playable = false; Input.MouseMode = Input.MouseModeEnum.Visible; Sfx.Play2D(this, "SFX\\Interact\\PickItem2.ogg"); QueueRedraw();
    }
    public void Close() { if (!Visible) return; Visible = false; At = null; if (Player.KillTimer >= 0) { Player.Playable = true; Input.MouseMode = Input.MouseModeEnum.Captured; } }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion mm) _mouse = mm.Position;
        if (e is InputEventMouseButton { Pressed: true } mb) { _mouse = mb.Position; if (mb.ButtonIndex == MouseButton.Right) Close(); else if (mb.ButtonIndex == MouseButton.Left) Click(); }
        AcceptEvent();
    }
    public override void _Input(InputEvent e) { if (Visible && e.IsActionPressed(Sn.Of("ui_cancel"))) { Close(); GetViewport().SetInputAsHandled(); } }

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: lift panel)");
        if (!Visible) return; float dt = (float)delta; _time += dt; _flash = Mathf.Max(0, _flash - dt * 2.5f); _sayT -= dt;
        // hurt, dead, moved, or somebody else has mended it: hands off the panel
        if (Player.KillTimer < 0 || Player.Injuries > _hurt + (_auto ? 0.35f : 0.15f)) { Close(); return; }
        _hurt = Player.Injuries; if (_done < 0 && At is { Fault: false }) { Close(); return; }
        if (_auto && _done < 0 && (_autoT -= dt) <= 0) { _autoT = 0.07f; if (_w.Step()) Sfx.Play2D(this, "SFX\\Interact\\PickItem1.ogg", 0.25f); else Throw(); }
        if (_done >= 0 && (_done += dt) > 1.3f) { var s = At!; Close(); Fixed?.Invoke(s); return; }
        QueueRedraw();
    }

    // where everything is, on a 1024 x 768 screen
    float U => Size.Y / 768f; float Cell => Mathf.Min(440f / _w.H, 520f / _w.W) * U; Vector2 Mid => Size / 2; Vector2 Org => new(Mid.X - _w.W * Cell / 2 - 20 * U, Mid.Y - _w.H * Cell / 2 - 14 * U);
    Rect2 Tile(int x, int y) => new(Org + new Vector2(x, y) * Cell, Vector2.One * Cell); Rect2 Switch => new(Mid.X - 95 * U, Mid.Y + 250 * U, 190 * U, 52 * U);
    void Click()
    {
        if (_done >= 0 || _auto) return; if (Switch.HasPoint(_mouse)) { Throw(); return; }
        for (int x = 0; x < _w.W; x++) for (int y = 0; y < _w.H; y++) if (_w.Tile[x, y] != 0 && Tile(x, y).HasPoint(_mouse)) { Turn(x, y); return; }
    }
    public void Turn(int x, int y) { _w.Tile[x, y] = Wiring.Turned(_w.Tile[x, y]); Sfx.Play2D(this, "SFX\\Interact\\PickItem1.ogg", 0.35f); }
    /// <summary>The main switch.</summary>
    public void Throw()
    {
        var live = _w.Live(); var loose = _w.Loose(live); Sfx.Play2D(this, "SFX\\Interact\\LeverFlip.ogg", 0.8f);
        if (_w.Done) { _w.Solved = true; _switchDown = true; _done = 0; _left.Remove(_key); _say = "CIRCUIT HOLDS"; _sayT = 9; Sfx.Play2D(this, AnnexMesh.AssetPath("ev149_hum.wav"), 0.6f); return; }
        if (loose.Count == 0) { _say = "NO CIRCUIT: " + string.Join(", ", Enumerable.Range(0, 3).Where(i => !_w.Fed(i, live)).Select(i => Names[i])) + " HAS NO SUPPLY"; _sayT = 4; return; }
        var at = loose[System.Random.Shared.Next(loose.Count)]; _bang = (at.x, at.y); _flash = 1; _say = "SHORT CIRCUIT"; _sayT = 4; Sfx.Play2D(this, AnnexMesh.AssetPath("ev149_zap.wav"), 1f);
        Player.Injuries += 0.12f; _hurt = Player.Injuries; Player.CameraShake = Mathf.Max(Player.CameraShake, 4);
        for (int k = 0; k < 2; k++) { int x = System.Random.Shared.Next(_w.W), y = System.Random.Shared.Next(_w.H); _w.Tile[x, y] = Wiring.Turned(_w.Tile[x, y]); }
    }

    void Text(string s, Vector2 at, int size, Color c, HorizontalAlignment a = HorizontalAlignment.Center) { int px = Mathf.Max(8, (int)(size * U)); float w = _font.GetStringSize(s, HorizontalAlignment.Left, -1, px).X; DrawString(_font, at - new Vector2(a == HorizontalAlignment.Center ? w / 2 : a == HorizontalAlignment.Right ? w : 0, -px * 0.35f), s, HorizontalAlignment.Left, -1, px, c); }
    public override void _Draw()
    {
        if (!Visible || _w == null) return; var live = _w.Live(); var loose = _w.Loose(live).Select(l => (l.x, l.y, l.side)).ToHashSet(); float c = Cell, u = U;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.45f));
        // the open box: steel lip, dark back plate, screws
        var box = new Rect2(Mid - new Vector2(430, 335) * u, new Vector2(860, 670) * u); DrawRect(box.Grow(14 * u), new Color(0.2f, 0.21f, 0.2f)); DrawRect(box.Grow(9 * u), new Color(0.42f, 0.44f, 0.41f)); DrawRect(box, new Color(0.105f, 0.115f, 0.11f));
        foreach (var k in new[] { new Vector2(0, 0), new(1, 0), new(0, 1), new(1, 1) }) { var p = box.Position + new Vector2(k.X * box.Size.X, k.Y * box.Size.Y) + new Vector2(k.X > 0 ? -20 : 20, k.Y > 0 ? -20 : 20) * u; DrawCircle(p, 8 * u, new Color(0.5f, 0.5f, 0.47f)); DrawLine(p - new Vector2(5, 3) * u, p + new Vector2(5, 3) * u, new Color(0.12f, 0.12f, 0.12f), 2 * u); }
        for (int i = 0; i < 26; i++) { float x = box.Position.X + 50 * u + i * 29.5f * u; DrawColoredPolygon(new[] { new Vector2(x, box.Position.Y + 58 * u), new Vector2(x + 14 * u, box.Position.Y + 58 * u), new Vector2(x + 6 * u, box.Position.Y + 68 * u), new Vector2(x - 8 * u, box.Position.Y + 68 * u) }, new Color(0.78f, 0.6f, 0.08f)); }
        Text("LIFT CONTROL - FAULT", new Vector2(Mid.X, box.Position.Y + 34 * u), 26, new Color(0.9f, 0.88f, 0.8f));
        var copper = new Color(0.42f, 0.25f, 0.13f); var hot = new Color(1f, 0.78f, 0.25f); float th = Mathf.Max(3, c * 0.13f); var dirs = new[] { Vector2.Right, Vector2.Down, Vector2.Left, Vector2.Up };
        // the supply and the outputs
        float sy = Tile(0, _w.Supply).GetCenter().Y, lx = Org.X, rx = Org.X + _w.W * c; DrawLine(new Vector2(lx - 46 * u, sy), new Vector2(lx, sy), hot, th); var sup = new Rect2(lx - 104 * u, sy - 26 * u, 60 * u, 52 * u); DrawRect(sup, new Color(0.3f, 0.09f, 0.07f)); DrawRect(sup, new Color(0.65f, 0.2f, 0.15f), false, 2 * u); Text("240V", sup.GetCenter(), 15, Colors.White); Text("SUPPLY", sup.GetCenter() + new Vector2(0, 40 * u), 12, new Color(0.7f, 0.7f, 0.66f));
        for (int i = 0; i < 3; i++) { bool fed = _w.Fed(i, live); float y = Tile(0, _w.Out[i]).GetCenter().Y; DrawLine(new Vector2(rx, y), new Vector2(rx + 34 * u, y), fed ? hot : copper, th); var o = new Rect2(rx + 34 * u, y - 24 * u, 92 * u, 48 * u); DrawRect(o, new Color(0.17f, 0.18f, 0.18f)); DrawRect(o, new Color(0.45f, 0.46f, 0.44f), false, 2 * u); Text(Names[i], o.GetCenter() + new Vector2(-8 * u, 0), 14, Colors.White); DrawCircle(new Vector2(o.End.X - 12 * u, o.Position.Y + 12 * u), 6 * u, fed ? new Color(0.35f, 1f, 0.4f) : new Color(0.45f, 0.08f, 0.06f)); }
        // the pieces
        for (int x = 0; x < _w.W; x++) for (int y = 0; y < _w.H; y++)
        {
            var r = Tile(x, y).Grow(-2 * u); int t = _w.Tile[x, y]; bool over = t != 0 && _done < 0 && r.HasPoint(_mouse); DrawRect(r, t == 0 ? new Color(0.085f, 0.09f, 0.09f) : over ? new Color(0.25f, 0.27f, 0.26f) : new Color(0.175f, 0.19f, 0.185f)); if (t == 0) continue; DrawRect(r, new Color(0.3f, 0.32f, 0.31f), false, Mathf.Max(1, u)); bool on = live.Contains((x, y)); var m = r.GetCenter(); var col = on ? hot.Lerp(Colors.White, 0.15f + 0.12f * Mathf.Sin(_time * 9 + x + y)) : copper;
            for (int k = 0; k < 4; k++) { if ((t >> k & 1) == 0) continue; var end = m + dirs[k] * c * 0.5f; if (on) DrawLine(m, end, hot with { A = 0.22f }, th * 2.3f); DrawLine(m, end, col, th); if (loose.Contains((x, y, k))) { var tip = m + dirs[k] * c * 0.43f; DrawCircle(tip, th * (0.75f + 0.25f * Mathf.Sin(_time * 14)), new Color(1f, 0.32f, 0.12f)); } }
            DrawCircle(m, th * 0.85f, col); DrawCircle(m, th * 0.4f, new Color(0.1f, 0.1f, 0.1f));
        }
        // a short: a flash, and jagged light where it was
        if (_flash > 0 && _bang is { } b) { var m = Tile(b.x, b.y).GetCenter(); var g = System.Random.Shared; for (int i = 0; i < 9; i++) { var p = m; for (int k = 0; k < 5; k++) { var q = p + Vector2.FromAngle(g.NextSingle() * Mathf.Tau) * c * 0.35f; DrawLine(p, q, new Color(0.75f, 0.88f, 1f, _flash), 2.5f * u); p = q; } } DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.8f, 0.9f, 1f, _flash * _flash * 0.5f)); }
        // the main switch
        var sw = Switch; bool so = sw.HasPoint(_mouse) && _done < 0; DrawRect(sw, so ? new Color(0.55f, 0.14f, 0.1f) : new Color(0.4f, 0.1f, 0.075f)); DrawRect(sw, new Color(0.75f, 0.72f, 0.65f), false, 2 * u); Text(_switchDown ? "POWER ON" : "MAIN SWITCH", sw.GetCenter(), 19, Colors.White);
        Text(_sayT > 0 ? _say : _auto ? "SCP-117 IS IN THE CONTACTS" : "TURN THE WIRES TO FEED ALL THREE. LEAVE NO LIVE END LOOSE.", new Vector2(Mid.X, Switch.End.Y + 17 * u), 14, _done >= 0 ? new Color(0.4f, 1f, 0.45f) : _sayT > 0 ? new Color(1f, 0.45f, 0.3f) : new Color(0.68f, 0.68f, 0.63f)); Text("RIGHT CLICK: LEAVE IT", new Vector2(box.End.X - 32 * u, box.Position.Y + 84 * u), 12, new Color(0.5f, 0.5f, 0.48f), HorizontalAlignment.Right);
    }

    // ---------------------------------------------------------------- the panel on the wall
    /// <summary>One of the two: its lamp is green, or red and sparking when the lift has failed.</summary>
    public sealed class Box { public Node3D Node = null!, Good = null!, Bad = null!; public OmniLight3D Spark = null!; public float Next = 2; /* its cover: shut unless somebody's at it */ public Node3D Cover = null!; public bool Open; public float Swing, Left; }
    public static Box Make(Node3D room)
    {
        var n = new Node3D { Name = "LiftPanel", Position = new Vector3(S.BreakerX, 1.35f, S.LobbyZ + S.Face - 0.01f) }; room.AddChild(n); var grey = AnnexMesh.Solid(new Color(0.4f, 0.42f, 0.4f), 0.55f, 0.35f); var dark = AnnexMesh.Solid(new Color(0.06f, 0.065f, 0.065f), 0.7f, 0.1f); var brass = AnnexMesh.Solid(new Color(0.55f, 0.33f, 0.16f), 0.4f, 0.6f); var yellow = AnnexMesh.Solid(new Color(0.75f, 0.58f, 0.08f), 0.6f, 0.1f);
        AnnexMesh.Box(n, new Vector3(0, 0, 0.07f), new Vector3(0.62f, 0.82f, 0.12f), grey); AnnexMesh.Box(n, new Vector3(0, -0.02f, 0.1315f), new Vector3(0.52f, 0.62f, 0.005f), dark);
        foreach (int s in new[] { -1, 1 }) { AnnexMesh.Box(n, new Vector3(s * 0.295f, 0, 0.16f), new Vector3(0.03f, 0.82f, 0.06f), grey); AnnexMesh.Box(n, new Vector3(0, s * 0.395f, 0.16f), new Vector3(0.56f, 0.03f, 0.06f), grey); }
        // its cover, hinged on the left (user 2026-12-31: opens and closes, and starts closed): pressed edge, louvres, a warning, a handle
        var cover = new Node3D { Name = "Cover", Position = new Vector3(-0.312f, 0, 0.196f) }; n.AddChild(cover); const float cw = 0.624f; AnnexMesh.Box(cover, new Vector3(cw / 2, 0, 0.004f), new Vector3(cw, 0.824f, 0.012f), grey); AnnexMesh.Box(cover, new Vector3(cw / 2, 0, 0.013f), new Vector3(cw - 0.09f, 0.73f, 0.008f), AnnexMesh.Solid(new Color(0.44f, 0.46f, 0.44f), 0.5f, 0.35f));
        for (int k = 0; k < 5; k++) foreach (int s in new[] { -1, 1 }) AnnexMesh.Box(cover, new Vector3(cw / 2, s * 0.29f - 0.036f + k * 0.018f, 0.018f), new Vector3(0.3f, 0.007f, 0.006f), dark);
        AnnexMesh.Box(cover, new Vector3(cw / 2, 0.06f, 0.0175f), new Vector3(0.2f, 0.17f, 0.002f), yellow); var bolt = new[] { new Vector3(0.02f, 0.06f, 0), new Vector3(-0.025f, -0.01f, 0), new Vector3(0.015f, 0.005f, 0), new Vector3(-0.02f, -0.065f, 0) }; for (int k = 0; k < 3; k++) { var a = bolt[k]; var q = bolt[k + 1]; AnnexMesh.Box(cover, new Vector3(cw / 2, 0.06f, 0.0195f) + (a + q) / 2, new Vector3(0.014f, a.DistanceTo(q) + 0.008f, 0.002f), dark, new Vector3(0, 0, -Mathf.RadToDeg(Mathf.Atan2(q.X - a.X, q.Y - a.Y)))); }
        AnnexMesh.Box(cover, new Vector3(cw - 0.075f, -0.03f, 0.03f), new Vector3(0.022f, 0.13f, 0.014f), dark); foreach (int s in new[] { -1, 1 }) AnnexMesh.Box(cover, new Vector3(cw - 0.075f, -0.03f + s * 0.052f, 0.022f), new Vector3(0.018f, 0.018f, 0.016f), dark);
        foreach (float y in new[] { 0.27f, -0.27f }) AnnexMesh.Cyl(cover, new Vector3(-0.002f, y, 0.004f), 0.011f, 0.09f, dark);
        for (int i = 0; i < 6; i++) { float x = -0.19f + i * 0.076f; AnnexMesh.Box(n, new Vector3(x, 0.2f, 0.144f), new Vector3(0.045f, 0.06f, 0.02f), i % 2 == 0 ? brass : grey); AnnexMesh.Box(n, new Vector3(x, -0.26f, 0.144f), new Vector3(0.045f, 0.05f, 0.02f), brass); float x2 = -0.19f + (i * 5 + 2) % 6 * 0.076f; AnnexMesh.Tube(n, new[] { new Vector3(x, 0.17f, 0.15f), new Vector3(x + 0.02f, 0.06f, 0.165f + 0.006f * i), new Vector3(x2, -0.1f, 0.165f + 0.006f * i), new Vector3(x2, -0.235f, 0.15f) }, _ => 0.007f, AnnexMesh.Solid(i switch { 0 => new Color(0.6f, 0.08f, 0.06f), 1 => new Color(0.1f, 0.2f, 0.55f), 2 => new Color(0.7f, 0.55f, 0.08f), 3 => new Color(0.1f, 0.4f, 0.14f), 4 => new Color(0.5f, 0.5f, 0.5f), _ => new Color(0.55f, 0.25f, 0.05f) }, 0.5f), 14, 6); }
        AnnexMesh.Box(n, new Vector3(0, 0.35f, 0.1325f), new Vector3(0.52f, 0.05f, 0.005f), yellow);
        Node3D Lamp(Color c, bool on) { var l = new Node3D(); n.AddChild(l); AnnexMesh.Cyl(l, new Vector3(0.22f, 0.45f, 0.08f), 0.035f, 0.06f, new StandardMaterial3D { AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 2.2f }, null, 14); l.Visible = on; return l; }
        var b = new Box { Node = n, Cover = cover, Good = Lamp(new Color(0.2f, 0.9f, 0.3f), true), Bad = Lamp(new Color(1f, 0.12f, 0.06f), false) }; n.AddChild(b.Spark = new OmniLight3D { Position = new Vector3(0, 0, 0.4f), LightColor = new Color(0.65f, 0.8f, 1f), LightEnergy = 0, OmniRange = 4, ShadowEnabled = false }); return b;
    }
    public static void Cover(Box b, bool open) { if (b.Open == open) return; b.Open = open; b.Left = 0; Sfx.Play3D(b.Node, open ? "SFX\\Interact\\PickItem2.ogg" : "SFX\\Interact\\PickItem1.ogg", 6, 0.6f); }
    /// <summary>Each tick, on every machine.</summary>
    public static void Show(Box b, bool broken, Vector3 ear)
    {
        // the cover: swings to where it should be; left open it falls shut a few seconds after everybody's gone
        if (b.Open && b.Node.GlobalPosition.DistanceTo(ear) > 3.2f) { if ((b.Left += 1 / 70f) > 3) Cover(b, false); } else b.Left = 0;
        float to = b.Open ? 1 : 0; if (b.Swing != to) { b.Swing = Mathf.MoveToward(b.Swing, to, 1 / 70f / 0.45f); b.Cover.Rotation = new Vector3(0, -Mathf.DegToRad(118) * Mathf.SmoothStep(0, 1, b.Swing), 0); if (b.Swing == 0) Sfx.Play3D(b.Node, "SFX\\Interact\\Button.ogg", 5, 0.5f); }
        b.Bad.Visible = broken && Time.GetTicksMsec() / 450 % 2 == 0; b.Good.Visible = !broken; b.Spark.LightEnergy = Mathf.MoveToward(b.Spark.LightEnergy, 0, 0.35f); if (!broken || (b.Next -= 1 / 70f) > 0) return; b.Next = 1.5f + System.Random.Shared.NextSingle() * 5;
        if (b.Node.GlobalPosition.DistanceTo(ear) > 18) return; b.Spark.LightEnergy = 2.6f; Sfx.Play3D(b.Node, AnnexMesh.AssetPath("ev149_zap.wav"), 7, 0.35f);
    }
}
