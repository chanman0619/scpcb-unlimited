using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

// What can be done with the things off SCP-167's shelf, and with what's found inside (user 2026-12-28: "treasure in the maze should be more
// interactable. the red paint and twine should also be more interactable items").
// Paint: hold the button and move: a brush, on any wall or floor, in there or out here. What's painted in a room is there whenever the room is.
// Twine: tied by hand, paid out behind you, tied off, taken up again. Out here it goes across a passage at shin height.
// The clay idol looks at whoever holds it; in there, it looks at the way out.
public sealed partial class Scp167
{
    // ---------------------------------------------------------------- paint

    readonly record struct Dab(int Key, Vector3 P, Vector3 N, float R);
    const int MostDabs = 4000, CellDabs = 1200; const float DabCost = 0.025f; readonly List<Dab> _dabs = new(); readonly HashSet<int> _dabKeys = new(), _dabIds = new(); int _dabNext, _dabSend; float _dabSendT; MultiMeshInstance3D? _wet;
    int Key(string path) => (int)(Hash(path, 99) & 0x3FFFFF) + 1;   // (0: out here)
    static Mesh? _dabMesh;
    static Mesh DabMesh()
    {
        if (_dabMesh != null) return _dabMesh; const int N = 96; var im = Image.CreateEmpty(N, N, true, Image.Format.Rgba8); var g = new FastNoiseLite { Seed = 167, Frequency = 0.07f }; var hair = new FastNoiseLite { Seed = 5, Frequency = 0.33f };
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1, d = Mathf.Sqrt(u * u + v * v) + 0.16f * g.GetNoise2D(x, y) + 0.1f * hair.GetNoise2D(x * 0.25f, y * 2.4f); float k = 0.86f + 0.2f * hair.GetNoise2D(x * 0.2f, y * 2.4f); im.SetPixel(x, y, new Color(0.56f * k, 0.045f * k, 0.035f * k, d < 0.8f ? 1 : 0)); }
        im.GenerateMipmaps(); return _dabMesh = new QuadMesh { Size = Vector2.One, Material = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(im), Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor, AlphaScissorThreshold = 0.5f, Roughness = 0.5f, MetallicSpecular = 0.35f } };
    }
    static MultiMeshInstance3D Wet(int cap) => new() { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = DabMesh(), InstanceCount = cap, VisibleInstanceCount = 0 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    static void Put(MultiMesh m, Dab d, float off)
    {
        int i = m.VisibleInstanceCount; if (i >= m.InstanceCount) return; var z = d.N; var x = (Mathf.Abs(z.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(z).Normalized(); var b = new Basis(x, z.Cross(x), z).Rotated(z, d.R).Scaled(Vector3.One * (0.085f + 0.012f * Mathf.Sin(d.R * 7)));
        m.SetInstanceTransform(i, new Transform3D(b, d.P + z * (off + i % 7 * 0.0003f))); m.VisibleInstanceCount = i + 1;
    }
    void AddDab(Dab d, bool show = true)
    {
        _dabs.Add(d); _dabKeys.Add(d.Key); if (!show) return; if (d.Key == 0) { if (_wet == null) { _wet = Wet(MostDabs); _wet.SetMeta(AnnexRoomSync.OwnAnim, true); A.AddChild(_wet); } Put(_wet.Multimesh, d, 0.005f); } else foreach (var m in _in) m.Wetted(d);
    }
    void Repaint() { _dabKeys.Clear(); if (_wet != null) _wet.Multimesh.VisibleInstanceCount = 0; var all = _dabs.ToList(); _dabs.Clear(); foreach (var d in all) AddDab(d); }
    void Dabbed(float[] a) { if (_dabIds.Add((int)a[0])) AddDab(new Dab((int)a[1], new Vector3(a[2], a[3], a[4]), new Vector3(a[5], a[6], a[7]), a[8])); }
    void SendDab(int i) { var d = _dabs[i]; Fx("dab", i, d.Key, d.P.X, d.P.Y, d.P.Z, d.N.X, d.N.Y, d.N.Z, d.R); }

    sealed class Brush { public Vector3 P, N; public int Key = -1; public ulong At; }
    readonly Dictionary<int, Brush> _brush = new(); bool _wetSound;
    bool Painting(PlayerController p) => _sweep > 0 && p.Inv?.SelectedItem?.Data.TempName == PaintT || p.KillTimer >= 0 && p.UseDown && p.Inv is { InvOpen: false } inv && inv.SelectedItem is { } it && it.Data.TempName == PaintT && it.Data.State < Cans && inv.ClosestItem == null;
    static (Vector3 p, Vector3 n)? Surface(PlayerController p, float far)
    {
        var eye = p.Camera.GlobalPosition; var h = p.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(eye, eye - p.Camera.GlobalBasis.Z * far, 1 | DoorNode.DoorLayer, new Godot.Collections.Array<Rid> { p.GetRid() })); if (h.Count == 0) return null;
        for (Node? n = h["collider"].As<Node>(); n != null; n = n.GetParent()) if (n is DoorNode or CharacterBody3D) return null; return ((Vector3)h["position"], (Vector3)h["normal"]);
    }
    void Stroke()
    {
        if (_sweep > 0) { _sweep--; Player.YawDeg += Mathf.Cos(_sweep * 0.2f) * 1.6f; Player.PitchDeg += Mathf.Sin(_sweep * 0.4f) * 1.5f; }   // (the test's own hand)
        if (!_brush.TryGetValue(Player.Slot, out var b)) _brush[Player.Slot] = b = new Brush(); if (!Painting(Player) || Player.Act?.EventHand != null || Player.Act?.ClosestDoor != null || Surface(Player, 2.3f) is not { } s) { b.Key = -1; return; }
        var m = Of(Player); string? path = m is { On: true } ? m.Cur : null; int key = path != null ? Key(path) : 0; var o = path != null ? m!.At + Offset(path) : Vector3.Zero; var at = s.p - o; if (path == null && s.p.Y < -200 && s.p.X > 2000) return;
        bool on = b.Key == key && b.N.Dot(s.n) > 0.99f && b.P.DistanceTo(at) < 0.7f && Time.GetTicksMsec() - b.At < 400; b.At = Time.GetTicksMsec(); float d = on ? b.P.DistanceTo(at) : 0; if (on && d < 0.028f) return; var it = Player.Inv!.SelectedItem!; int n = on ? Mathf.Clamp(Mathf.CeilToInt(d / 0.032f), 1, 24) : 1; bool first = path is not (null or "") && !Marked(path); var from = b.P;
        for (int i = 1; i <= n && it.Data.State < Cans; i++) { if (_dabs.Count >= MostDabs) { _dabs.RemoveRange(0, 400); Repaint(); } it.Data.State += DabCost; var p = on ? from.Lerp(at, i / (float)n) : at; int id = _dabNext++; Fx("dab", id, key, p.X, p.Y, p.Z, s.n.X, s.n.Y, s.n.Z, Rnd(0, 6.28f)); }
        b.P = at; b.N = s.n; b.Key = key; if (!on) Sfx.Play3D(Player, AnnexMesh.AssetPath("paint167.wav"), 4); if (first) Say("It'll still be here if you come back to this one.", 3); if (it.Data.State >= Cans) Say("The brush drags, and is dry. That was the last of the paint.", 4);
    }
    /// <summary>To whoever joined after it was painted: everything, a little at a time, over and over.</summary>
    void Resend(float dt) { if (!Players.Multi || _dabs.Count == 0 || (_dabSendT -= dt) > 0) return; _dabSendT = 0.05f; for (int k = 0; k < 3; k++) { _dabSend = (_dabSend + 1) % _dabs.Count; var d = _dabs[_dabSend]; int id = _dabNext - _dabs.Count + _dabSend; FxRelay?.Invoke(Number, "dab", new[] { id, d.Key, d.P.X, d.P.Y, d.P.Z, d.N.X, d.N.Y, d.N.Z, d.R }); } }

    // ---------------------------------------------------------------- twine, out here: a line across the way

    sealed class Trip { public Vector3 P, Q; public Node3D N = null!; public Annex.Clickable C = null!; public float New = 1.2f; }
    readonly List<Trip> _trips = new(); readonly Dictionary<int, Vector3> _pins = new(); readonly List<(Node3D n, float t, Node.ProcessModeEnum was)> _down = new();
    void TieOutside(ItemNode held)
    {
        if (held.Data.State >= Reel) { Say("There's no twine left on it.", 3); return; } if (Surface(Player, 2.6f) is not { } s || Mathf.Abs(s.n.Y) > 0.3f) { Say($"Click a wall with it to tie one end there, and the wall across from it for the other. {Reel - (int)held.Data.State} lengths left.", 5); return; }
        var at = s.p + s.n * 0.004f; at.Y = AnnexWorld.Floor(A, s.p + s.n * 0.15f) + 0.21f; if (!_pins.TryGetValue(Player.Slot, out var p) || p.DistanceTo(at) > 7) { _pins[Player.Slot] = at; Sfx.Play3D(Player, AnnexMesh.AssetPath("stick157.wav"), 4); Say("One end tied, at the height of a shin. Now the other side.", 4); return; }
        if (p.DistanceTo(at) < 0.6f) { Say("Not to itself. The other side of the way.", 3); return; } _pins.Remove(Player.Slot); var d = (at - p).Normalized(); if (Mathf.Abs(at.Y - p.Y) > 0.5f || A.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(p + d * 0.05f, at - d * 0.05f, 1 | DoorNode.DoorLayer)).Count > 0) { Say("There's something in between. The twine comes away again.", 4); return; }
        held.Data.State++; String(p, at); Sfx.Play3D(Player, AnnexMesh.AssetPath("stick157.wav"), 4); Say("Taut. You'd have to be looking for it.", 4);
    }
    void String(Vector3 p, Vector3 q)
    {
        float len = p.DistanceTo(q); var n = Sent(AnnexModels.Make(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"line167_{len:0.00}"))!); A.AddChild(n); n.GlobalPosition = (p + q) / 2; var x = (q - p) / len; var z = x.Cross(Vector3.Up).Normalized(); n.GlobalBasis = new Basis(x, z.Cross(x), z); var t = new Trip { P = p, Q = q, N = n }; _trips.Add(t);
        t.C = A.AddClickable(this, n, 1.9f, () => { if (Player.Inv?.Slots.FirstOrDefault(i => i?.Data.TempName == TwineT) is { } ball) ball.Data.State = Mathf.Max(0, ball.Data.State - 1); Cut(t); Say("You untie it, and wind it up.", 3); }, () => _trips.Contains(t)); t.C.Roams = true; t.C.Half = new Vector3(len / 2, 0.05f, 0.05f);
    }
    void Cut(Trip t) { _trips.Remove(t); t.C.Removed = true; if (GodotObject.IsInstanceValid(t.N)) { AnnexRoomSync.Spawned.Remove(t.N); t.N.QueueFree(); } }
    void Trips(float dt)
    {
        for (int i = _down.Count - 1; i >= 0; i--) { var (n, t, was) = _down[i]; if (!GodotObject.IsInstanceValid(n)) { _down.RemoveAt(i); continue; } if ((t -= dt) > 0) { if (n is NpcHuman h) { if (h.IsDead) { h.ModelTilt = null; _down.RemoveAt(i); continue; } float k = Mathf.SmoothStep(0, 1, Mathf.Min(1, Mathf.Min((2.6f - t) * 3.5f, t * 1.6f))); h.SpeedScale = 0; h.ModelTilt = new Vector3(-1.35f * k, 0, 0); h.ModelShift = Vector3.Down * 0.05f * k; } _down[i] = (n, t, was); continue; } _down.RemoveAt(i); if (n is NpcHuman g) { g.ModelTilt = null; g.ModelShift = Vector3.Zero; g.SpeedScale = 1; } else n.ProcessMode = was; }
        foreach (var t in _trips.ToList())
        {
            if ((t.New -= dt) > 0) continue; bool Over(Vector3 at, float r) { if (Mathf.Abs(at.Y - t.P.Y) > 1.6f) return false; var a = new Vector2(t.P.X, t.P.Z); var b = new Vector2(t.Q.X, t.Q.Z); var c = new Vector2(at.X, at.Z); return Geometry2D.GetClosestPointToSegment(c, a, b).DistanceTo(c) < r; }
            Node3D? who = null; foreach (var h in NpcHuman.All) if (!h.IsDead && !h.Vanished && h.At.DistanceSquaredTo(t.P) < 60 && Over(h.At, 0.17f)) { who = h; break; } if (who == null) foreach (var m in AnnexVoid.Monsters(A)) if (GodotObject.IsInstanceValid(m) && m.Visible && m is not (Npc106 or Npc173 or Npc966) && Over(m.GlobalPosition, 0.2f)) { who = m; break; }
            if (who == null) { if (Players.All.FirstOrDefault(p => p.KillTimer >= 0 && p.CurrSpeed > 0.045f && !p.Crouch && Over(p.GlobalPosition, 0.14f)) is not { } pl) continue; Cut(t); pl.CameraShake = Mathf.Max(pl.CameraShake, 5); pl.Stamina = Mathf.Max(0, pl.Stamina - 25); Sfx.Play3D(pl, AnnexMesh.AssetPath("clatter168.wav"), 9); NpcHuman.Noise(pl.GlobalPosition, 7); using (Players.FocusOn(pl)) Say("Something catches your shin, and gives. Twine.", 4); continue; }
            Cut(t); _down.Add((who, who is NpcHuman ? 2.6f : 1.7f, who.ProcessMode)); if (who is not NpcHuman) who.ProcessMode = Node.ProcessModeEnum.Disabled; Sfx.Play3D(who, AnnexMesh.AssetPath("clatter168.wav"), 14); NpcHuman.Noise(who.GlobalPosition, 8); SayNear(who.GlobalPosition, who is NpcHuman q ? $"The twine catches. {Cap(q.Described)} goes down full length." : "The twine catches it round the legs. It stumbles, and stops to work out why.", 4, 9); if (Log) GD.Print($"[167] tripped {who.Name}");
        }
    }
    static string Cap(string s) => s.Length > 0 ? char.ToUpper(s[0]) + s[1..] : s;

    // ---------------------------------------------------------------- each machine for its own eyes: the light, the strand behind you

    Node3D? _strand; readonly List<Node3D> _seg = new();
    void Eyes()
    {
        if (Root.GetViewport()?.GetCamera3D() is not { } cam || !cam.IsInsideTree()) return; var at = cam.GlobalPosition; Cell? here = null; bool far = at.Y < -200 && at.X > 2000; foreach (var m in _in) foreach (var c in m.Cells) { bool on = far && c.N.Visible && Mathf.Abs(at.X - c.N.GlobalPosition.X) <= Pitch / 2 && Mathf.Abs(at.Z - c.N.GlobalPosition.Z) <= Pitch / 2; if (c.L.Visible != on) c.L.Visible = on; if (on) here = c; }
        Here = here; bool show = here is { Strand: true } && Players.Local?.Inv?.Slots.Any(i => i?.Data.TempName == TwineT) == true; if (_strand == null) { if (!show) return; _strand = new Node3D(); _strand.SetMeta(AnnexRoomSync.OwnAnim, true); A.AddChild(_strand); for (int i = 0; i < 18; i++) { var g = new Node3D(); _strand.AddChild(g); g.AddChild(new MeshInstance3D { Mesh = StrandMesh, MaterialOverride = Rope, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); _seg.Add(g); } }
        if (_strand.Visible != show) _strand.Visible = show; if (!show) return; var me = Players.Local!; float fl = here!.N.GlobalPosition.Y; var dir = Dir[here.Back]; var side = new Vector3(-dir.Z, 0, dir.X); var s = here.N.GlobalPosition + dir * (In + 0.05f) + (here.Tied ? side * -0.7f + Vector3.Up * 1.15f : Vector3.Up * 0.006f); bool held = me.Inv!.SelectedItem?.Data.TempName == TwineT && !me.Inv.InvOpen;
        var e = held ? at + cam.GlobalBasis * new Vector3(0.13f, -0.21f, -0.42f) : at + Vector3.Down * 0.75f - new Vector3(-cam.GlobalBasis.Z.X, 0, -cam.GlobalBasis.Z.Z).Normalized() * 0.2f; float run = new Vector2(e.X - s.X, e.Z - s.Z).Length(), up0 = here.Tied ? Mathf.Min(0.35f, 0.8f / Mathf.Max(run, 0.1f)) : 0, up1 = Mathf.Min(0.6f, 1.1f / Mathf.Max(run, 0.1f)); Vector3 At(float u) { var p = s.Lerp(e, u); float y = fl + 0.006f; if (u < up0) y += (s.Y - y) * Mathf.Pow(1 - u / up0, 2.2f); if (u > 1 - up1) y = Mathf.Max(y, fl + 0.006f + (e.Y - fl) * Mathf.Pow((u - 1 + up1) / up1, 1.9f)); p.Y = y; float w = 0.16f * Mathf.Sin(u * 7.3f) * Mathf.Sin(u * Mathf.Pi) * Mathf.Min(1, run / 3); return p + side * w * Mathf.Abs(dir.Dot((e - s).Normalized())); }
        var a = s; for (int i = 0; i < _seg.Count; i++) { var b = At((i + 1f) / _seg.Count); var d = b - a; float l = d.Length(); _seg[i].Visible = l > 0.002f; if (l > 0.002f) { var y = d / l; var x = (Mathf.Abs(y.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(y).Normalized(); _seg[i].GlobalTransform = new Transform3D(new Basis(x, y * (l + 0.004f), x.Cross(y)), (a + b) / 2); } a = b; }
    }
    static readonly CylinderMesh StrandMesh = new() { TopRadius = 0.0055f, BottomRadius = 0.0055f, Height = 1, RadialSegments = 8, Rings = 1 };
    static Cell? Here;
    /// <summary>The idol in the hand (AnnexHeldView): its face to whoever holds it, or in there to the doorway that leads out.</summary>
    public static void Turned(Node3D view, PlayerController p)
    {
        if (view.FindChild("idol167*", true, false) is not Node3D m) return; float want = 0; if (Here is { } c && GodotObject.IsInstanceValid(c.N)) { var to = c.N.GlobalPosition + Dir[c.Back] * In - p.Camera.GlobalPosition; to = p.Camera.GlobalBasis.Inverse() * to; want = Mathf.Atan2(-to.X, -to.Z) + Mathf.Pi; } m.Rotation = new Vector3(0, Mathf.LerpAngle(m.Rotation.Y, want + Mathf.Pi, 0.05f), 0);
    }
    /// <summary>The ball in the hand gets smaller.</summary>
    public static void Wound(Node3D view, float used) { if (view.FindChild("twine167*", true, false) is Node3D m) m.Scale = Vector3.One * Mathf.Lerp(1, 0.42f, Mathf.Clamp(used / Reel, 0, 1)); }
    float _say; public override void JoinerTick(float dt) { Eyes(); if (Log && (_say -= dt) < 0) { _say = 4; GD.Print($"[167] joiner's eyes: {Describe()}"); } if (Players.Local is { } me && Painting(me)) AnnexHeldView.Scrubbing = 1; }
}
