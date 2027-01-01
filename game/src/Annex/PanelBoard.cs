using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>What a containment room's control panel shows just now: a camera, a plan, readings, a trace, what can be pressed and what has been done.</summary>
public sealed class PanelView
{
    public string Title = "", State = "", CamName = ""; /// <summary>0 all well, 1 look at it, 2 bad.</summary>
    public int Level;
    public readonly List<(string name, string text, float fill, int level)> Rows = new(); public readonly List<(string label, string sub, bool on)> Buttons = new(); public IReadOnlyList<string> Log = Array.Empty<string>();
    public SecurityCam? Cam; /// <summary>The trace at the foot: beats a minute (0: a flat line) and how unsteady.</summary>
    public float Rate = -1, Shake; public string TraceName = ""; /// <summary>A plan of the room, drawn over a corner of the picture.</summary>
    public Action<PanelCanvas, Rect2>? Plan;
}

/// <summary>
/// A panel's display, drawn the same on the wall and across the screen (user 2026-12-31: "these panels need more monitoring and an interactive display
/// like the keypads/zone maps"). Everything is laid out on 1200 x 760.
/// </summary>
public partial class PanelCanvas : Control
{
    public const float W = 1200, H = 760; public Func<PanelView>? View; public Vector2 Mouse = new(-1, -1); public int Pressed = -1; public float PressT, Clock; public bool Big;
    readonly List<Rect2> _hit = new(); Font _font = null!; PanelView? _v;
    static readonly Color Bg = new(0.028f, 0.042f, 0.045f), Card = new(0.055f, 0.08f, 0.082f), Edge = new(0.16f, 0.24f, 0.24f), Ink = new(0.82f, 0.9f, 0.86f), Dim = new(0.42f, 0.54f, 0.52f);
    public static Color Of(int level) => level switch { 0 => new Color(0.36f, 0.95f, 0.55f), 1 => new Color(1f, 0.76f, 0.25f), _ => new Color(1f, 0.32f, 0.24f) };
    float S => Mathf.Min(Size.X / W, Size.Y / H); Vector2 Org => (Size - new Vector2(W, H) * S) / 2;
    Vector2 P(float x, float y) => Org + new Vector2(x, y) * S; Rect2 R(Rect2 r) => new(Org + r.Position * S, r.Size * S);

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Linear; var fp = GamePaths.Resolve(@"GFX\font\courbd\Courier New.ttf"); if (System.IO.File.Exists(fp)) { var f = new FontFile(); f.LoadDynamicFont(fp); _font = f; } else _font = ThemeDB.FallbackFont; }
    /// <summary>The button at a place on this control, or -1.</summary>
    public int At(Vector2 m) { var q = (m - Org) / Mathf.Max(0.001f, S); for (int i = 0; i < _hit.Count; i++) if (_hit[i].HasPoint(q)) return i; return -1; }
    public bool Enabled(int i) => _v != null && i >= 0 && i < _v.Buttons.Count && _v.Buttons[i].on;

    public void Rect(Rect2 r, Color c, bool fill = true, float w = 1) { if (fill) DrawRect(R(r), c); else DrawRect(R(r), c, false, Mathf.Max(1, w * S)); }
    public void Line(Vector2 a, Vector2 b, Color c, float w = 2) => DrawLine(P(a.X, a.Y), P(b.X, b.Y), c, Mathf.Max(1, w * S), true);
    public void Dot(Vector2 a, float r, Color c) => DrawCircle(P(a.X, a.Y), r * S, c);
    public void Ring(Vector2 a, float r, Color c, float w = 2) => DrawArc(P(a.X, a.Y), r * S, 0, Mathf.Tau, 40, c, Mathf.Max(1, w * S), true);
    public void Text(string s, float x, float y, int size, Color c, int align = -1, float max = 0)
    {
        int px = Mathf.Max(6, Mathf.RoundToInt(size * S)); float w = _font.GetStringSize(s, HorizontalAlignment.Left, -1, px).X; if (max > 0 && w > max * S) { px = Mathf.Max(6, (int)(px * max * S / w)); w = _font.GetStringSize(s, HorizontalAlignment.Left, -1, px).X; }
        DrawString(_font, P(x, y) - new Vector2(align < 0 ? 0 : align == 0 ? w / 2 : w, -px * 0.34f), s, HorizontalAlignment.Left, -1, px, c);
    }

    public override void _Draw()
    {
        if (View == null) return; var v = _v = View(); _hit.Clear(); DrawRect(new Rect2(Vector2.Zero, Size), Bg); var lv = Of(v.Level);
        Rect(new Rect2(0, 0, W, 66), Card); Text(v.Title, 26, 34, 32, Ink); bool blink = v.Level < 2 || Clock % 0.9f < 0.55f; if (blink) { Dot(new Vector2(W - 34, 33), 11, lv); Text(v.State, W - 58, 34, 28, lv, 1, 520); } Rect(new Rect2(0, 64, W, 3), lv with { A = 0.8f });
        // the camera: live, with its name and the time on it
        var cam = new Rect2(24, 88, 560, 420); Rect(cam, Colors.Black); if (v.Cam?.Feed is { } tex) DrawTextureRectRegion(tex, R(cam), new Rect2(0, 64, 512, 384)); for (int y = 0; y < 60; y++) Rect(new Rect2(cam.Position.X, cam.Position.Y + y * 7, cam.Size.X, 2), new Color(0, 0, 0, 0.16f));
        Rect(cam, Edge, false, 3); if (v.Cam != null) { if (Clock % 1.4f < 0.8f) Dot(cam.Position + new Vector2(22, 24), 7, Of(2)); Text(v.CamName, cam.Position.X + 38, cam.Position.Y + 25, 20, Ink); Text($"{(int)Clock / 3600:00}:{(int)Clock / 60 % 60:00}:{(int)Clock % 60:00}", cam.End.X - 14, cam.Position.Y + 25, 20, Ink, 1); }
        if (v.Plan != null) { var pl = new Rect2(cam.End.X - 196, cam.End.Y - 176, 186, 166); Rect(pl, new Color(0.02f, 0.04f, 0.04f, 0.86f)); Rect(pl, Edge, false, 2); v.Plan(this, pl); }
        // the readings
        float ry = 88, rh = Mathf.Min(78, 420f / Mathf.Max(1, v.Rows.Count)); foreach (var (name, text, fill, level) in v.Rows)
        {
            var r = new Rect2(604, ry, W - 628, rh - 8); Rect(r, Card); Rect(new Rect2(r.Position, new Vector2(5, r.Size.Y)), Of(level)); Text(name, r.Position.X + 20, r.Position.Y + (fill >= 0 ? r.Size.Y * 0.34f : r.Size.Y / 2), 21, Dim); Text(text, r.End.X - 16, r.Position.Y + (fill >= 0 ? r.Size.Y * 0.34f : r.Size.Y / 2), 25, level == 0 ? Ink : Of(level), 1, 340);
            if (fill >= 0) { var b = new Rect2(r.Position.X + 20, r.End.Y - 19, r.Size.X - 36, 9); Rect(b, new Color(0.02f, 0.03f, 0.03f)); Rect(new Rect2(b.Position, new Vector2(b.Size.X * Mathf.Clamp(fill, 0, 1), b.Size.Y)), Of(level)); } ry += rh;
        }
        // the trace, and what has happened
        var tr = new Rect2(24, 526, 560, 104); Rect(tr, Card); if (v.Rate >= 0)
        {
            for (int k = 1; k < 14; k++) Line(tr.Position + new Vector2(k * 40, 0), tr.Position + new Vector2(k * 40, 104), Edge with { A = 0.35f }, 1); Text(v.TraceName, tr.Position.X + 12, tr.Position.Y + 16, 17, Dim); Vector2 was = default; const int N = 186; float head = Clock * 0.22f % 1;
            for (int i = 0; i <= N; i++)
            {
                float x = i / (float)N, age = head - x; if (age < 0) age += 1; float t = Clock - age / 0.22f, y = 0; if (v.Rate > 0) { float b = t * v.Rate / 60, f = b - Mathf.Floor(b); y = f < 0.06f ? -0.25f * Mathf.Sin(f / 0.06f * Mathf.Pi) : f < 0.13f ? 1.3f * Mathf.Sin((f - 0.06f) / 0.07f * Mathf.Pi) : f < 0.19f ? -0.45f * Mathf.Sin((f - 0.13f) / 0.06f * Mathf.Pi) : f is > 0.3f and < 0.46f ? 0.28f * Mathf.Sin((f - 0.3f) / 0.16f * Mathf.Pi) : 0; y += v.Shake * (0.55f * Mathf.Sin(t * 31) * Mathf.Sin(t * 7.3f) + 0.3f * Mathf.Sin(t * 53)); }
                var q = tr.Position + new Vector2(x * tr.Size.X, 62 - Mathf.Clamp(y, -1.2f, 1.5f) * 30); if (i > 0 && age > 0.02f && age < 0.97f) Line(was, q, lv with { A = 1 - age * 0.85f }, 2.5f); was = q;
            }
        }
        else Text(v.TraceName, tr.GetCenter().X, tr.GetCenter().Y, 22, Dim, 0, 520); Rect(tr, Edge, false, 2);
        var lg = new Rect2(604, 526, W - 628, 104); Rect(lg, Card); Rect(lg, Edge, false, 2); for (int i = 0; i < 4 && i < v.Log.Count; i++) Text(v.Log[v.Log.Count - 1 - i], lg.Position.X + 14, lg.Position.Y + 17 + i * 23.5f, 18, i == 0 ? Ink : Dim, -1, lg.Size.X - 28);
        // the buttons
        int n = v.Buttons.Count; float bw = (W - 48 - (n - 1) * 16) / Mathf.Max(1, n); int over = Big ? At(Mouse) : -1; for (int i = 0; i < n; i++)
        {
            var (label, sub, on) = v.Buttons[i]; var b = new Rect2(24 + i * (bw + 16), 648, bw, 92); _hit.Add(b); if (Big && over < 0 && b.HasPoint((Mouse - Org) / Mathf.Max(0.001f, S))) over = i; bool down = Pressed == i && PressT > 0; var c = on ? lv : Dim;
            Rect(b, down ? c with { A = 0.55f } : over == i && on ? new Color(0.13f, 0.22f, 0.21f) : Card); Rect(b, c with { A = on ? 0.95f : 0.4f }, false, over == i && on ? 5 : 3); Text(label, b.GetCenter().X, b.Position.Y + 36, 27, on ? Ink : Dim, 0, bw - 24); Text(sub, b.GetCenter().X, b.Position.Y + 68, 18, Dim, 0, bw - 24);
        }
        if (Big && over >= 0) Dot((Mouse - Org) / S, 0.1f, Colors.White);
    }
}

/// <summary>The panel on the wall: a lit display in a steel frame, redrawn while somebody is near enough to read it. Using it brings it up across the screen.</summary>
public partial class PanelBoard : Node3D
{
    public AnnexModule Owner_ = null!; public int Index; public Func<PanelView> View = null!; public Action<int> Press = null!; SubViewport _vp = null!; PanelCanvas _c = null!; int _t; float _clock; OmniLight3D _glow = null!;
    public static PanelBoard Make(AnnexModule owner, int index, Vector3 at, float yaw, float width, Func<PanelView> view, Action<int> press)
    {
        var b = new PanelBoard { Name = "Panel" + index, Position = at, RotationDegrees = new Vector3(0, yaw, 0), Owner_ = owner, Index = index, View = view, Press = press }; float h = width * PanelCanvas.H / PanelCanvas.W; var steel = AnnexMesh.Solid(new Color(0.33f, 0.35f, 0.35f), 0.45f, 0.5f); var dark = AnnexMesh.Solid(new Color(0.07f, 0.075f, 0.075f), 0.6f, 0.2f);
        AnnexMesh.Box(b, new Vector3(0, 0, 0.03f), new Vector3(width + 0.1f, h + 0.1f, 0.06f), steel); AnnexMesh.Box(b, new Vector3(0, 0, 0.0605f), new Vector3(width + 0.03f, h + 0.03f, 0.005f), dark); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) AnnexMesh.Cyl(b, new Vector3(s * (width / 2 + 0.032f), t * (h / 2 + 0.032f), 0.062f), 0.008f, 0.006f, dark, new Vector3(90, 0, 0), 12);
        // a lip underneath with its cable run into the wall
        AnnexMesh.Box(b, new Vector3(0, -h / 2 - 0.075f, 0.045f), new Vector3(width * 0.5f, 0.05f, 0.09f), steel); AnnexMesh.Tube(b, new[] { new Vector3(width * 0.2f, -h / 2 - 0.1f, 0.04f), new Vector3(width * 0.2f, -h / 2 - 0.22f, 0.04f), new Vector3(width * 0.2f, -h / 2 - 0.28f, -0.01f) }, _ => 0.011f, dark, 14, 10);
        b._vp = new SubViewport { Size = new Vector2I(840, 532), Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled }; b.AddChild(b._vp); b._vp.AddChild(b._c = new PanelCanvas { Size = new Vector2(840, 532), View = view });
        b.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(width, h) }, Position = new Vector3(0, 0, 0.0645f), MaterialOverride = new StandardMaterial3D { AlbedoTexture = b._vp.GetTexture(), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        b.AddChild(b._glow = new OmniLight3D { Position = new Vector3(0, 0, 0.35f), LightColor = new Color(0.5f, 0.95f, 0.8f), LightEnergy = 0.35f, OmniRange = 1.6f, ShadowEnabled = false }); return b;
    }
    public override void _Process(double delta)
    {
        _clock += (float)delta; if (++_t % 9 != 0 || GetViewport()?.GetCamera3D() is not { } cam || PanelUi.Showing) return; float d = cam.GlobalPosition.DistanceSquaredTo(GlobalPosition); if (d > 81 && _t > 60 || !cam.IsPositionInFrustum(GlobalPosition) && _t > 60) return;
        _c.Clock = Time.GetTicksMsec() / 1000f; View().Cam?.Watch(); _c.QueueRedraw(); _vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
    /// <summary>Somebody uses it: on their own machine (co-op), and what they press comes back here.</summary>
    public void Use()
    {
        var who = Owner_.PanelUser; if (AnnexUi.ForRemote("Panel", Owner_.Number, Index, new AnnexUi.Keep(ans => { if (ans.Length > 1 && ans[0] == 'P' && int.TryParse(ans[1..], out int i)) Press(i); else who.Playable = true; }))) { who.Playable = false; return; }
        PanelUi.Open(this, who, Press, null);
    }
}

/// <summary>The panel across the screen. The game goes on behind it: being hurt, walking off or a right click leaves it.</summary>
public partial class PanelUi : Control
{
    static PanelUi? _i; PanelCanvas _c = null!; PanelBoard? _b; PlayerController _p = null!; Action<int> _press = null!; Action? _left; float _hurt; public static bool Showing => _i is { } u && IsInstanceValid(u) && u.Visible; public static PanelUi? Now => Showing ? _i : null;
    public static void Open(PanelBoard b, PlayerController p, Action<int> press, Action? left)
    {
        if (_i == null || !IsInstanceValid(_i)) { var cl = new CanvasLayer { Layer = 41 }; b.GetTree().CurrentScene.AddChild(cl); cl.AddChild(_i = new PanelUi { Name = "PanelUi" }); }
        var u = _i; if (u.Visible) u.Leave(); u._b = b; u._p = p; u._press = press; u._left = left; u._hurt = p.Injuries; u._c.View = b.View; u.Visible = true; p.Playable = false; Input.MouseMode = Input.MouseModeEnum.Visible; Sfx.Play2D(u, "SFX\\Interact\\Button.ogg", 0.6f);
    }
    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop; Visible = false; AddChild(_c = new PanelCanvas { Big = true }); }
    public override void _ExitTree() { if (_i == this) _i = null; }
    void Leave() { if (!Visible) return; Visible = false; _b = null; _left?.Invoke(); _left = null; if (_p.KillTimer >= 0) { _p.Playable = true; Input.MouseMode = Input.MouseModeEnum.Captured; } }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouse m) _c.Mouse = m.Position - _c.Position; if (e is InputEventMouseButton { Pressed: true } mb) { if (mb.ButtonIndex == MouseButton.Right) Leave(); else if (mb.ButtonIndex == MouseButton.Left) Push(_c.At(_c.Mouse)); } AcceptEvent();
    }
    public void Push(int i) { if (i < 0) return; if (!_c.Enabled(i)) { Sfx.Play2D(this, "SFX\\Interact\\Button2.ogg", 0.5f); return; } _c.Pressed = i; _c.PressT = 0.25f; Sfx.Play2D(this, "SFX\\Interact\\Button.ogg", 0.8f); _press(i); }
    public override void _Input(InputEvent e) { if (Visible && e.IsActionPressed(Sn.Of("ui_cancel"))) { Leave(); GetViewport().SetInputAsHandled(); } }
    public override void _Process(double delta)
    {
        if (!Visible) return; if (_b == null || !IsInstanceValid(_b) || _p.KillTimer < 0 || _p.Injuries > _hurt + 0.15f || _p.GlobalPosition.DistanceTo(_b.GlobalPosition) > 4.5f) { Leave(); return; } _hurt = _p.Injuries;
        // a frame of steel round it, a good part of the screen
        var size = new Vector2(PanelCanvas.W, PanelCanvas.H) * Mathf.Min(Size.X * 0.9f / PanelCanvas.W, Size.Y * 0.88f / PanelCanvas.H); _c.Size = size; _c.Position = (Size - size) / 2; _c.Clock = Time.GetTicksMsec() / 1000f; _c.PressT -= (float)delta; _c.View?.Invoke().Cam?.Watch(); _c.QueueRedraw(); QueueRedraw();
    }
    public override void _Draw() { DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.55f)); var r = new Rect2(_c.Position, _c.Size); DrawRect(r.Grow(22), new Color(0.2f, 0.215f, 0.215f)); DrawRect(r.Grow(19), new Color(0.36f, 0.38f, 0.375f)); DrawRect(r.Grow(5), new Color(0.04f, 0.045f, 0.045f)); foreach (var k in new[] { new Vector2(0, 0), new(1, 0), new(0, 1), new(1, 1) }) DrawCircle(r.Position + new Vector2(k.X * r.Size.X, k.Y * r.Size.Y) + new Vector2(k.X > 0 ? 12 : -12, k.Y > 0 ? 12 : -12), 4, new Color(0.12f, 0.13f, 0.13f)); }
}
