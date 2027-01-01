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

/// <summary>
/// SCP-183 "Weaver" (HK-016). User-approved card 2026-12-22, as written. Nobody has seen it, and it has never gone for anybody. It strings
/// monofilament across the halls round where it is, a new thread when nobody's looking; all there is to see of one is a glint, unless there's
/// smoke or powder in the air. Plucked notes say how near it is working. Go through one slowly and it's a nick (stoop, and the high ones go
/// over you); run into one and that's all. Cutters or a bullet snap them, guards and monsters walk into them too. It moves on an area at a
/// time, and food in its hatch brings it home. No thread shuts a way off: any can be walked through, or cut.
/// The user, 2026-12-29: it stays in its chamber until its breach timer lets it out, and then it walks; it's a dot on the S-NAV Ultimate and nothing
/// to look at; its threads hang at any angle and height, and stir now and then while it plays on them; what they do to people sounds like it.
/// </summary>
public sealed partial class Scp183 : AnnexModule
{
    public override string Number => "183";
    public override string Title => "\"Weaver\"";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.4f;
    public override float Depth => 10.6f;
    public override int EntranceKey => 3;   // the article gives no level: Euclid default, Level 3

    public const string Can = "smoke183", Cut = "cutters183"; const float H = 3.8f, Z1 = 4.2f; const int Most = 15; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Vector3 Home = new(0.6f, 0, 7.6f), Hatch = new(2.95f, 1.12f, Z1);
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.6f, -0.1f, 5.1f), new Vector3(1.4f, 1.3f, 9.4f)); public override float? PhotoFov => 60;
    public static void RegisterItems() { const float S = 1f / Units.BlitzToMeters; ItemTemplates.Register("Smoke Canister", Can, "annexgen:smoke183", "annexgen:icon:smoke183", "", S).Snd(2); ItemTemplates.Register("Wire Cutters", Cut, "annexgen:cutters183", "annexgen:icon:cutters183", "", S).Snd(2); }
    static bool Food(string t) => t is "sandwich119" or "cupcake066" or "ration081" or "cereal093" or "fish098" or "apple026" or "lettuce111" or "tray070" or "fruit124" or "rot119";

    sealed class Wire { public int Id; public Vector3 A, B, FromA, FromB, ToA, ToB; public float Life, H, Move, Quiver; public MeshInstance3D N = null!; public ShaderMaterial M = null!; public float Blood; public int Hits; public bool Told; public float Lit; public Vector3 Mid => (A + B) / 2; }
    readonly List<Wire> _w = new(); readonly List<(Vector3 at, float r, float t)> _smoke = new(); int _nextId = 1;
    sealed class Site { public Vector3 A, B, Stand; public float H, T; public bool There; }
    /// <summary>Where it is (its feet), the part of the map it's working in, and how long until it gets out.</summary>
    Vector3 _area, _at; bool _out, _back; float _t, _spin = 6, _move = 240, _breachT = Rnd(200, 380), _backT, _song, _play, _still, _told; int _note = 2, _on; Vector3 _stillAt; Site? _site; readonly AnnexWorld.Walker _walk = new() { Door = Works, Sidestep = true }; Vector3? _glide; Node3D _me = null!; DoorNode _inner = null!; int _fedN; bool Shut => !_inner.Open && !_out;

    public override void Build()
    {
        float hw = Width / 2; var st = AnnexKit.Mat("metalpanels.jpg", new Color(1.0f, 1.03f, 1.06f)); Shell(AnnexKit.Mat("metal3.jpg", new Color(0.8f, 0.82f, 0.84f)), st, AnnexKit.Mat("metalpanels.jpg", new Color(0.75f, 0.77f, 0.8f)), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, st, new AnnexKit.Hole(hw - 2.7f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 1.1f, 3.0f, 1.05f, 2.25f, true)); _inner = Door(new Vector3(-2.7f, 0, Z1), 0, 3);
        Kit.Light(new Vector3(0, H - 0.12f, 1.9f), new Color(0.92f, 0.97f, 1f), 6.2f, 8.5f); foreach (float x in new[] { -2.2f, 2.2f }) Kit.Light(new Vector3(x, H - 0.12f, 7.6f), new Color(0.82f, 0.9f, 1f), 5.6f, 9f);
        // the listening booth
        Model("listen183", new Vector3(0.4f, 0, Z1 - WallT / 2 - 0.42f), 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(0.3f, 0, Z1 - 1.5f), 176, 1f, true); ClickBox(new Vector3(0.75f, 0.92f, Z1 - 0.6f), new Vector3(0.22f, 0.13f, 0.18f), 2.2f, Listen);
        Turn(Doc("Document SCP-183", DocText, new Vector3(-0.25f, 0.8f, Z1 - 0.62f)), 5); Turn(Doc("Listening Log 183", LogText, new Vector3(0.18f, 0.8f, Z1 - 0.66f)), -7);
        var rk = Model("canisters183", new Vector3(hw - 0.3f, 0, 1.7f), 90, true); for (int i = 0; i < 4; i++) Turn(Item("Smoke Canister", Can, new Vector3(hw - 0.3f, i < 2 ? 0.92f : 1.32f, 1.7f + (i % 2 == 0 ? -0.22f : 0.12f))), 90); Turn(Item("Wire Cutters", Cut, new Vector3(hw - 0.3f, 0.5f, 1.66f)), 80);
        Model("hatch183", new Vector3(Hatch.X, Hatch.Y, Z1), 0); ClickBox(new Vector3(Hatch.X, Hatch.Y, Z1 - 0.2f), new Vector3(0.26f, 0.2f, 0.08f), 2.2f, Feed);
        WallMount(Kit.Plate("IT WILL NOT HURT YOU.\nWHAT IT MAKES WILL.\nWALK. DO NOT RUN.", new Vector3(-1.4f, 1.75f, Z1 - WallT / 2 - 0.014f), 180, 0.5f, AnnexPlates.Style.Danger), "183 walk"); WallMount(Kit.Plate("SMOKE BEFORE ENTRY\nTWO CANISTERS. WAIT ONE MINUTE.", new Vector3(hw - 0.014f, 2.05f, 1.7f), -90, 0.9f, AnnexPlates.Style.Caution), "183 smoke first");
        WallMount(Model("map183", new Vector3(-hw + 0.004f, 1.65f, 2.2f), -90), "183 map"); ClickBox(new Vector3(-hw + 0.05f, 1.65f, 2.2f), new Vector3(0.05f, 0.45f, 0.7f), 2.4f, () => Say("Every pin is a place somebody walked into one. They're all in corridors. It likes corridors: there's something to tie to on both sides.", 6));
        // the chamber: bare steel, two microphones, and what it has left behind
        foreach (float x in new[] { -2.9f, 3.3f }) Model("mic183", new Vector3(x, 0, Depth - 0.9f), x < 0 ? 30 : -30, true); Model("snips183", new Vector3(-1.2f, 0, 8.9f), 18); Model("dish183", new Vector3(Hatch.X, 0, Z1 + 0.5f), 0); foreach (var (x, y, z, yaw) in new[] { (-hw + 0.004f, 1.5f, 6.6f, -90f), (hw - 0.004f, 1.1f, 8.4f, 90f), (1.4f, 1.8f, Depth - 0.004f, 0f) }) WallMount(Model("score183", new Vector3(x, y, z), yaw), "183 marks");
        _me = new Node3D { Name = "Weaver183", Position = Home + Vector3.Up }; Root.AddChild(_me); _me.SetMeta(AnnexRoomSync.OwnAnim, true); _at = W(Home); _out = false; AnnexExtinguisher.Sprayed += Powder; var th = NpcHuman.AddThreat(_me, false);   // (on the S-NAV Ultimate all the time; there's nothing on it to be seen)
        th.Label = "183"; th.Nav = true;
        if (!Annex.PhotoMode) { _shader ??= new Shader { Code = Thread }; var sm = new ShaderMaterial { Shader = _shader }; sm.SetShaderParameter("amb", 0f); var sw = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.001f, BottomRadius = 0.001f, Height = 0.02f, RadialSegments = 4, Rings = 1 }, MaterialOverride = sm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(0, H - 0.02f, Z1 + 0.3f), Name = "Swatch183" }; sw.SetMeta(AnnexRoomSync.OwnAnim, true); Root.AddChild(sw); }   // (nothing to see: it has the shader made ready while the player's still on the way)
        if (Annex.PhotoMode) foreach (var (a, b, h) in new[] { (new Vector3(-hw + WallT, 0, 6.8f), new Vector3(hw - WallT, 0, 8.2f), 1.2f), (new Vector3(-hw + WallT, 0, 8.9f), new Vector3(hw - WallT, 0, 7.0f), 1.0f), (new Vector3(-2.6f, 0, Depth - WallT), new Vector3(2.4f, 0, Z1 + WallT), 1.45f), (new Vector3(-hw + WallT, 0, 9.6f), new Vector3(3.4f, 0, Depth - WallT), 1.7f) }) Add(W(a + Vector3.Up * h), W(b + Vector3.Up * (h + 0.1f)), 1.2f, 9999).M.SetShaderParameter("lit", 1f);
    }

    // ---------------------------------------------------------------- threads

    /// <summary>Nothing but a glint, where the thread lies square to your eye and there's a light to catch; the whole of it in smoke, or once somebody's been through it.</summary>
    const string Thread = @"shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, blend_mix, depth_draw_never; uniform float lit = 0.0; uniform float blood = 0.0; uniform float amb = 0.5; uniform float quiver = 0.0; varying vec3 wp; varying vec3 dir;
void vertex(){ dir = normalize(MODEL_MATRIX[1].xyz); wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; float d = distance(wp, CAMERA_POSITION_WORLD); vec3 c = (MODEL_MATRIX * vec4(0.0, VERTEX.y, 0.0, 1.0)).xyz; float u = VERTEX.y + 0.5; wp = c + (wp - c) * clamp(d * (0.55 + lit * 0.7), 1.0, 9.0) + normalize(MODEL_MATRIX[2].xyz) * quiver * (sin(PI * u) * sin(TIME * 47.0) + 0.45 * sin(2.0 * PI * u) * sin(TIME * 71.0)); VERTEX = (inverse(MODEL_MATRIX) * vec4(wp, 1.0)).xyz; }
void fragment(){ vec3 v = normalize(CAMERA_POSITION_WORLD - wp); float k = abs(dot(v, normalize(dir))); float s = pow(clamp(1.0 - k, 0.0, 1.0), 70.0); float g = fract(sin(dot(floor(wp * 9.0), vec3(12.9, 78.2, 37.7))) * 43758.5); float tw = 0.5 + 0.5 * sin(TIME * (1.0 + g * 2.0) + g * 40.0); float a = s * (0.35 + 0.65 * tw) * amb + clamp(quiver * 16.0, 0.0, 0.3) * (0.4 + 0.6 * g) * amb; ALBEDO = mix(vec3(0.86, 0.93, 1.0) * (1.0 + lit * 0.9), vec3(0.35, 0.02, 0.02), blood * 0.85); ALPHA = clamp(a + lit * 0.95 + blood * 0.5 * step(0.35, g), 0.0, 1.0); }";
    static Shader? _shader; static CylinderMesh? _strand;
    Wire Add(Vector3 a, Vector3 b, float h, float life, int id = 0)
    {
        _shader ??= new Shader { Code = Thread }; _strand ??= new CylinderMesh { TopRadius = 0.0013f, BottomRadius = 0.0013f, Height = 1, RadialSegments = 4, Rings = 24 }; var m = new ShaderMaterial { Shader = _shader }; float amb = Mathf.Clamp(0.25f + AnnexWorld.LightAt(A, (a + b) / 2) * 0.9f, 0.3f, 1); m.SetShaderParameter("amb", amb);
        var n = new MeshInstance3D { Mesh = _strand, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Name = "Thread183" }; A.AddChild(n);
        var w = new Wire { Id = id == 0 ? _nextId++ : id, A = a, B = b, H = h, Life = life, N = n, M = m }; _w.Add(w); Stretch(w); return w;
    }
    static void Stretch(Wire w) { var d = w.B - w.A; float l = Mathf.Max(d.Length(), 0.01f); d /= l; var x = Mathf.Abs(d.Y) < 0.9f ? d.Cross(Vector3.Up).Normalized() : d.Cross(Vector3.Right).Normalized(); w.N.GlobalTransform = new Transform3D(new Basis(x, d * l, x.Cross(d)), w.Mid); }
    void Drop(Wire w) { _w.Remove(w); if (GodotObject.IsInstanceValid(w.N)) w.N.QueueFree(); }
    void Snap(Wire w) { if (!_w.Contains(w)) return; Fx("snap", w.Id); if (Log) GD.Print($"[183] thread {w.Id} snapped, {_w.Count} left"); }
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "add": Add(new Vector3(a[1], a[2], a[3]), new Vector3(a[4], a[5], a[6]), a[7], a[8], (int)a[0]); break;
            case "snap": if (_w.FirstOrDefault(w => w.Id == (int)a[0]) is { } s) { At("snap183.wav", s.Mid, 12); Drop(s); } break;
            case "gone": if (_w.FirstOrDefault(w => w.Id == (int)a[0]) is { } g) Drop(g); break;
            // (0 a nick, 1 a cut, 2 right through)
            case "blood": if (_w.FirstOrDefault(w => w.Id == (int)a[0]) is { } b) { b.Blood = 1; b.M.SetShaderParameter("blood", 1f); b.Quiver = 0.02f; } At((int)a[1] switch { 0 => $"nick183_{Rng.Next(2)}.wav", 1 => $"cut183_{Rng.Next(3)}.wav", _ => $"sever183_{Rng.Next(2)}.wav" }, new Vector3(a[2], a[3], a[4]), (int)a[1] switch { 0 => 8, 1 => 14, _ => 22 }); break;
            // a note, on the thread it's played on
            case "note": if (_w.FirstOrDefault(w => w.Id == (int)a[1]) is { } o) { o.Quiver = Mathf.Max(o.Quiver, 0.006f + 0.004f * a[2]); At($"pluck183_{(int)a[0]}.wav", o.Mid, 26); } break;
            // one that it moves: both ends go along what they're tied to
            case "draw": if (_w.FirstOrDefault(w => w.Id == (int)a[0]) is { } q) { q.FromA = q.A; q.FromB = q.B; q.ToA = new(a[1], a[2], a[3]); q.ToB = new(a[4], a[5], a[6]); q.Move = 1; At($"draw183_{Rng.Next(2)}.wav", q.Mid, 14); } break;
            case "at": _glide = new Vector3(a[0], a[1], a[2]); if (a[3] > 0) _me.GlobalPosition = _glide.Value; break;
            case "smoke": Cloud(new Vector3(a[0], a[1], a[2]), a[3], a[4], a[5] > 0); break;
        }
    }
    void At(string wav, Vector3 at, float range) { var n = new Node3D(); A.AddChild(n); n.GlobalPosition = at; Sfx.Play3D(n, AnnexMesh.AssetPath(wav), range); n.GetTree().CreateTimer(5).Timeout += n.QueueFree; }

    /// <summary>Somewhere it can walk to from there: over the map's points, or by eye in a hall that has none (the annex's own).</summary>
    Vector3? Spot(Vector3 from, float min, float max)
    {
        if (AnnexWorld.Somewhere(A, from, Works, min, max) is { } p) return p; var sp = A.GetWorld3D().DirectSpaceState; for (int i = 0; i < 12; i++) { float an = Rnd(0, Mathf.Tau); var o = from + Vector3.Up * 0.9f; var d = new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)); var h = sp.Cast(Ray.Q(o, o + d * Mathf.Min(max, 14), 1 | DoorNode.DoorLayer)); float far = (h is { Count: > 0 } ? h.Position.DistanceTo(o) : Mathf.Min(max, 14)) - 0.7f; if (far < Mathf.Min(min, 3)) continue; var q = o + d * Rnd(Mathf.Min(min, 3), far); if (A.Modules.Any(m => m.InsideLocal(m.L(q), 0.3f))) continue; float fl = AnnexWorld.Floor(A, q); if (Mathf.Abs(fl - from.Y) < 0.6f) return q with { Y = fl }; } return null;
    }
    /// <summary>Anybody who'd see a thread being strung there (or be standing in it).</summary>
    bool Seen(Vector3 c) => Players.All.Any(q => q.KillTimer >= 0 && (q.GlobalPosition.DistanceTo(c) < (_out ? 3 : 1.4f) || _out && q.GlobalPosition.DistanceTo(c) < 24 && (-q.Camera.GlobalBasis.Z).Dot(q.Camera.GlobalPosition.DirectionTo(c)) > 0.45f && AnnexWorld.Clear(A, q.Camera.GlobalPosition, c)));
    /// <summary>From a point in the open, along a line both ways to whatever's there to tie to. Any slope will do; not across a door.</summary>
    bool Tie(Vector3 at, Vector3 d, out Vector3 a, out Vector3 b)
    {
        a = b = default; var sp = A.GetWorld3D().DirectSpaceState; if (sp.Cast(Ray.Q(at, at + d * 5, 1 | DoorNode.DoorLayer)) is not { Count: > 0 } l || sp.Cast(Ray.Q(at, at - d * 5, 1 | DoorNode.DoorLayer)) is not { Count: > 0 } r) return false; a = l.Position; b = r.Position; float w = a.DistanceTo(b); var (p, q) = (a, b);
        return w is > 1.1f and < 6.6f && Mathf.Abs(l.Normal.Dot(d)) > 0.2f && Mathf.Abs(r.Normal.Dot(d)) > 0.2f && !A.Facility.Doors.Any(o => GodotObject.IsInstanceValid(o) && (o.GlobalPosition.DistanceTo(p) < 1.0f || o.GlobalPosition.DistanceTo(q) < 1.0f || o.GlobalPosition.DistanceTo(at) < 1.0f));
    }
    /// <summary>Somewhere for one more, near where it's working: level, leaning, or all but upright, from the ankles to the ceiling.</summary>
    Site? Look183()
    {
        for (int t = 0; t < 5; t++)
        {
            Vector3 c; if (!_out) c = W(new Vector3(Rnd(-3.4f, 3.4f), 0.2f, Rnd(Z1 + 0.6f, Depth - 0.7f))); else if (Spot(_area, 1.5f, 16) is { } p) c = p; else return null;
            float fl = AnnexWorld.Floor(A, c + Vector3.Up * 0.3f); bool high = Rng.Next(5) == 0; var at = new Vector3(c.X, fl + (high ? Rnd(1.8f, 2.5f) : Rnd(0.3f, 1.7f)), c.Z); if (_w.Any(w => w.Mid.DistanceTo(at) < 1.5f)) continue;
            for (int i = 0; i < 9; i++) { float an = Rnd(0, Mathf.Tau), up = Mathf.Sin(i % 2 == 0 ? Rnd(-0.45f, 0.45f) : Rnd(-1.45f, 1.45f)); var d = new Vector3(Mathf.Cos(an) * Mathf.Sqrt(1 - up * up), up, Mathf.Sin(an) * Mathf.Sqrt(1 - up * up)); if (!Tie(at, d, out var a, out var b)) continue; return new Site { A = a, B = b, H = at.Y - fl, Stand = new Vector3(c.X, fl, c.Z), T = 50 }; }
        }
        return null;
    }
    void String(Site s) { Fx("add", _nextId, s.A.X, s.A.Y, s.A.Z, s.B.X, s.B.Y, s.B.Z, s.H, Rnd(220, 340)); _nextId = Mathf.Max(_nextId, _w[^1].Id + 1); if (Log) GD.Print($"[183] thread {_w[^1].Id} at {(s.A + s.B) / 2:0.0}, {s.A.DistanceTo(s.B):0.0} m, {s.H:0.00} up, {Mathf.RadToDeg(Mathf.Asin(Mathf.Abs((s.B - s.A).Normalized().Y))):0} degrees; {_w.Count} up"); PlayOn(_w[^1]); }
    void PlayOn(Wire w) { _on = w.Id; _play = Rnd(7, 16); _song = Rnd(0.4f, 1.2f); _still = 0; if (Rng.Next(3) == 0) _told = Rnd(1.5f, 5); else _told = -1; }
    /// <summary>It takes hold of the one it's playing on, and shifts it.</summary>
    void Draw(Wire w)
    {
        var d = (w.B - w.A).Normalized(); for (int i = 0; i < 6; i++) { var n = (d + new Vector3(Rnd(-0.3f, 0.3f), Rnd(-0.3f, 0.3f), Rnd(-0.3f, 0.3f))).Normalized(); if (n.Dot(d) > 0.995f || !Tie(w.Mid + new Vector3(Rnd(-0.1f, 0.1f), Rnd(-0.12f, 0.12f), Rnd(-0.1f, 0.1f)), n, out var a, out var b)) continue; if (a.DistanceSquaredTo(w.B) > b.DistanceSquaredTo(w.B)) (a, b) = (b, a); if (a.DistanceTo(w.B) > 1.6f || b.DistanceTo(w.A) > 1.6f) continue; Fx("draw", w.Id, b.X, b.Y, b.Z, a.X, a.Y, a.Z); if (Log) GD.Print($"[183] draws thread {w.Id} along"); return; }
    }

    // ---------------------------------------------------------------- going through one

    const float Near = 0.2f;
    /// <summary>How near a thread comes to somebody standing at p: to the line up through them, from the shins to 'top' above their feet.</summary>
    static float Gap(Wire w, Vector3 p, float feet, float top)
    {
        Vector3 a = new(p.X, feet + 0.12f, p.Z), u = new(0, top - 0.12f, 0), v = w.B - w.A, r = a - w.A; float uu = u.LengthSquared(), vv = v.LengthSquared(), uv = u.Dot(v), ur = u.Dot(r), vr = v.Dot(r), den = uu * vv - uv * uv, s = den > 1e-6f ? Mathf.Clamp((uv * vr - ur * vv) / den, 0, 1) : 0, t = (uv * s + vr) / vv;
        if (t < 0) { t = 0; s = Mathf.Clamp(-ur / uu, 0, 1); } else if (t > 1) { t = 1; s = Mathf.Clamp((uv - ur) / uu, 0, 1); } return (r + u * s - v * t).Length();
    }
    /// <summary>Did that step take them into it?</summary>
    static bool Crosses(Wire w, Vector3 p, Vector3 q, float feet, float top = 1.68f) { float half = w.A.DistanceTo(w.B) / 2 + 1.6f; return w.Mid.DistanceSquaredTo(q) < half * half && Gap(w, q, feet, top) < Near && Gap(w, p, feet, top) >= Near; }
    Vector3 _was; float _grace;
    public override string[] PerPlayer => new[] { "_was", "_grace" };
    /// <summary>Each player's own steps (the host's machine runs this for all of them).</summary>
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; var p = Player.GlobalPosition; var was = _was; _was = p; _grace -= dt; if (Player.KillTimer < 0 || _w.Count == 0 || was == default || was.DistanceSquaredTo(p) > 4) return; var eye = Player.Camera.GlobalPosition; float feet = p.Y - 0.65f;
        foreach (var w in _w)
        {
            if (_grace <= 0 && Crosses(w, was, p, feet)) { float v = new Vector2(p.X - was.X, p.Z - was.Z).Length() / Mathf.Max(dt, 1e-4f); if (Player.CrouchState > 0.5f && !Crosses(w, was, p, feet, 1.0f)) { if (!w.Told) { w.Told = true; Say("Something passes over your back, and takes a few hairs.", 4); } continue; } Through(w, v); break; }
            if (w.Told || w.Life > 9000) continue; var m = w.Mid; if (m.DistanceSquaredTo(eye) < 14 && (-Player.Camera.GlobalBasis.Z).Dot(eye.DirectionTo(m)) > 0.8f) { w.Told = true; if (Rng.Next(3) == 0) Say(Pick("Something glints across the way ahead, and it's gone.", "A line of light, as thin as a hair. Then nothing.", "There's a bead of water hanging in the air."), 4); }
        }
    }
    static string Pick(params string[] s) => s[Rng.Next(s.Length)];
    void Through(Wire w, float v)
    {
        _grace = 0.8f; w.Told = true; if (Log) GD.Print($"[183] you cross thread {w.Id} at {v:0.0} m/s"); int how = v > 3.6f ? 2 : v < 1.7f ? 0 : 1; Slice(w, how, Player, Player.GlobalPosition);
        if (v > 3.6f) { Player.Injuries += 6; Player.KillAs(DeathKind.Snap, w.Mid, "Subject D-9341: found in the corridor by the cleaning staff. Cause of death: a single thread of SCP-183's, at a run. Staff are reminded to walk."); return; }
        bool slow = v < 1.7f; Player.Injuries += slow ? 0.18f : 0.7f; Player.HurtBy(DeathKind.Bleed, w.Mid); Player.CameraShake = Mathf.Max(Player.CameraShake, slow ? 1 : 3); Say(slow ? "A thin cold line across your chest. You stop, and lean back, and it's only a nick." : "Something opens your sleeve, and the arm under it, without a sound. It would have been worse if you'd been running.", 5);
    }

    /// <summary>The sound of it, and what comes out.</summary>
    void Slice(Wire w, int how, Node3D who, Vector3 at)
    {
        Fx("blood", w.Id, how, at.X, at.Y + 0.3f, at.Z); int n = how == 0 ? 2 : how == 1 ? 6 : 13; float far = how == 0 ? 0.15f : how == 1 ? 0.55f : 1.3f; for (int i = 0; i < n; i++) { float a = Rnd(0, Mathf.Tau), d = Rnd(0, far); World.Decals.SpawnOnFloor(who, Rand(15, 16), at + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d), Rnd(0.04f, 0.09f) * (1 + how * 0.7f)); }
        if (how == 2) World.Decals.SpawnOnFloor(who, 3, at, Rnd(0.35f, 0.5f));
    }

    readonly Dictionary<ulong, Vector3> _prev = new(); readonly List<NpcHuman> _near = new();
    /// <summary>The people, and what isn't people. Those who see it done to somebody else go slower.</summary>
    void Others()
    {
        long f = (long)Core.Tick.Frame; if (f % 35 == 0) { _near.Clear(); foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && _w.Any(w => (w.Mid).DistanceSquaredTo(h.GlobalPosition) < 81)) _near.Add(h); if (_prev.Count > 200) _prev.Clear(); } if (f % 3 != 0) return;
        foreach (var h in _near)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.KnockedOut > 0) continue; var p = h.GlobalPosition; var id = h.GetInstanceId(); if (!_prev.TryGetValue(id, out var was)) { _prev[id] = p; continue; } _prev[id] = p; if (was.DistanceSquaredTo(p) > 1) continue;
            for (int i = _w.Count - 1; i >= 0; i--) { var w = _w[i]; if (!Crosses(w, was, p, p.Y - 0.64f)) continue; float v = was.DistanceTo(p) * 70 / 3; h.Hurt(v > 3.2f ? 70 : 16); w.Hits++; Slice(w, h.IsDead ? 2 : v > 3.2f ? 1 : 0, h, p); if (Log) GD.Print($"[183] {h.DisplayName} crosses thread {w.Id} at {v:0.0} m/s, hp {h.Health:0}"); SayNear(h, h.IsDead ? $"{h.DisplayName} runs a few steps further than he should have been able to, and falls." : $"{h.DisplayName} stops, and looks at the blood on their hands, and can't see what did it.", 5, 10); if (w.Hits > 1 || h.IsDead) Snap(w); break; }
        }
        if (f % 6 == 0) foreach (var m in AnnexVoid.Monsters(A)) { if (!m.Visible || AnnexVoid.Holds(m) || m is Npc173 or Npc106) continue; var id = m.GetInstanceId(); var p = m.GlobalPosition; bool had = _prev.TryGetValue(id, out var was); _prev[id] = p; if (!had || was.DistanceSquaredTo(p) > 4) continue; foreach (var w in _w) if (Crosses(w, was, p, p.Y - 0.6f)) { AnnexVoid.Stun(m, 4); if (Log) GD.Print($"[183] {m.Name} crosses thread {w.Id}"); Slice(w, 1, m, p); Snap(w); break; } }
    }

    // ---------------------------------------------------------------- what helps

    /// <summary>A bullet's way (PlayerGun, and the guards'): any thread it passes close to goes.</summary>
    public static void Bullet(Vector3 from, Vector3 to) { if (Annex.Current?.Modules.FirstOrDefault(m => m is Scp183) is not Scp183 me) return; foreach (var w in me._w.ToList()) { var g = Geometry3D.GetClosestPointsBetweenSegments(from, to, w.A, w.B); if (g[0].DistanceTo(g[1]) < 0.12f) me.Snap(w); } }
    void Powder(Vector3 from, Vector3 dir) { if (Root == null || !GodotObject.IsInstanceValid(Root)) return; Fx("smoke", from.X + dir.X * 2, from.Y + dir.Y * 2, from.Z + dir.Z * 2, 3.2f, 20, 0); }
    void Cloud(Vector3 at, float r, float t, bool puffs)
    {
        _smoke.Add((at, r, t)); if (!puffs) return; var n = new Node3D(); A.AddChild(n); n.GlobalPosition = at + Vector3.Up * 0.7f; n.AddChild(Haze(r, t));
        Sfx.Play3D(n, "SFX\\General\\Hiss.ogg", 10, 0.8f); n.GetTree().CreateTimer(t + 4).Timeout += n.QueueFree;
    }
    static GradientTexture2D? _puff;
    /// <summary>White smoke lying in the room: big soft puffs, faint one by one.</summary>
    static CpuParticles3D Haze(float r, float t)
    {
        _puff ??= new GradientTexture2D { Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.98f, 0.5f), Gradient = new Gradient { Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.45f), new Color(1, 1, 1, 0) }, Offsets = new[] { 0, 0.45f, 1 } } };
        var m = Smoke.Puff(_puff, 0.8f, true);
        var p = new CpuParticles3D { Mesh = new QuadMesh { Size = Vector2.One * 3.4f, Material = m }, Amount = 46, Lifetime = 9, Explosiveness = 0.1f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = r * 0.45f, Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 0.05f, InitialVelocityMax = 0.25f, Gravity = Vector3.Zero, AngleMin = -180, AngleMax = 180, ScaleAmountMin = 0.7f, ScaleAmountMax = 1.2f, Color = new Color(0.62f, 0.64f, 0.66f, 0.16f), ColorRamp = new Gradient { Colors = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.8f), new Color(1, 1, 1, 0) }, Offsets = new[] { 0, 0.12f, 0.6f, 1 } } };
        p.TreeEntered += () => p.GetTree().CreateTimer(Mathf.Max(1, t - 9)).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.Emitting = false; }; return p;
    }
    public override bool UseItem(ItemNode it)
    {
        if (it.Data.TempName == Can) { AnnexVoid.RemoveItem(A, it); var at = Player.GlobalPosition + Vector3.Down * 0.4f - Player.Camera.GlobalBasis.Z with { Y = 0 } * 1.6f; Fx("smoke", at.X, at.Y, at.Z, 6.5f, 45, 1); Say(_w.Any(w => (w.Mid).DistanceTo(at) < 8) ? "White smoke, along the floor and up the walls. And lines in it: straight, bright, at the height of your throat." : "White smoke, along the floor and up the walls. There's nothing in it.", 6); return true; }
        if (it.Data.TempName != Cut) return false; Snip(); return true;
    }
    public override bool HeldClick(ItemNode held) { if (held.Data.TempName != Cut) return false; Snip(); return true; }
    void Snip()
    {
        var eye = Player.Camera.GlobalPosition; var to = eye - Player.Camera.GlobalBasis.Z * 2.1f; Wire? best = null; float bd = 0.55f; foreach (var w in _w) { var g = Geometry3D.GetClosestPointsBetweenSegments(eye, to, w.A, w.B); float d = g[0].DistanceTo(g[1]); if (d < bd) { bd = d; best = w; } }
        if (best == null) { Say("You close the cutters on nothing. If there's one here, it isn't where you're looking.", 4); Sfx.Play2D(Player, AnnexMesh.AssetPath("snip183.wav"), 0.5f); return; } Sfx.Play2D(Player, AnnexMesh.AssetPath("snip183.wav")); Snap(best); Say(Pick("It parts with a small high note.", "A tick, and something light falls across your hand and is gone."), 3);
    }
    void Feed()
    {
        var f = Inv.Slots.FirstOrDefault(s => s != null && Food(s.Data.TempName)); if (f == null) { Say("A steel drawer, for food. About four kilograms a day, says the label: meat, fruit, bread, anything. It's empty.", 5); return; } string n = f.Data.Name; AnnexVoid.RemoveItem(A, f); _fedN++; Sound("SFX\\Interact\\PickItem2.ogg", Hatch, 6); Return(); Say($"You put the {n.ToLowerInvariant()} in the drawer and push it through. {(_back ? "Somewhere the music stops." : "The music stops. Something that you can't see is eating.")}", 7);
    }
    void Return() { if (_out) { _back = true; _backT = 150; _site = null; _play = 0; } else _breachT = Mathf.Max(_breachT, Rnd(300, 600)); foreach (var w in _w) w.Life = Mathf.Min(w.Life, Rnd(10, 60)); if (Log) GD.Print($"[183] fed: {(_out ? "on its way home" : "it stays in")}"); }
    void Listen()
    {
        Sfx.Play2D(Player, AnnexMesh.AssetPath($"pluck183_{Rng.Next(5)}.wav"), 0.6f); if (!_out) { Say(Shut ? "It's on the other side of the glass, with the door shut. Five notes, over and over, and never the same way twice." : "It's in there. Five notes, very soft. The door's open.", 6); return; } var d = _me.GlobalPosition - Player.GlobalPosition; float m = new Vector2(d.X, d.Z).Length(), a = Mathf.RadToDeg((-Player.Camera.GlobalBasis.Z with { Y = 0 }).SignedAngleTo(d with { Y = 0 }, Vector3.Up)); Say($"You put the headphones on. A long way off, somebody's tuning a harp. About {Mathf.Round(m / 5) * 5:0} metres, {(Mathf.Abs(a) < 40 ? "straight ahead" : Mathf.Abs(a) > 140 ? "behind you" : a > 0 ? "to your left" : "to your right")}. {_w.Count} threads up, by the sound of it.", 8);
    }

    public override bool CanBreach => !_out;
    public override bool ForceBreach() { if (_out) return false; Go(); return true; }
    /// <summary>Doors it can work: like anybody's hand on the button.</summary>
    static bool Works(DoorNode d) => d.Open || !d.Locked && d.Data.KeyCard == 0 && d.Data.Code == "" && d.IsElevatorDoor == 0;
    void Go() { _out = true; _back = false; _site = null; _play = 0; _inner.Open = true; if (Entrance is { } e) e.Open = true; _area = Spot(W(DoorAt), 6, 20) ?? W(new Vector3(0, 0, -3)); _move = Rnd(200, 320); _spin = 4; if (Log) GD.Print($"[183] out, making for {_area:0.0}"); }
    void In() { _out = _back = false; _at = W(Home); _site = null; _breachT = Rnd(300, 600); _inner.Open = false; _spin = 12; _walk.Path.Clear(); if (Log) GD.Print("[183] home, and the door's shut"); }
    static readonly Vector3 DoorAt = new(0, 0.3f, -1.2f); static readonly Vector2 InnerAt = new(-2.7f, Z1);

    /// <summary>One step toward 'to': about the chamber, or by the halls and through the doors like anything else on foot. True once it's there.</summary>
    bool Walk(Vector3 to, float dt, float ft)
    {
        const float V = 1.35f; if (!_out) { var h = L(to); to = W(new Vector3(Mathf.Clamp(h.X, -Width / 2 + 0.4f, Width / 2 - 0.4f), 0, Mathf.Clamp(h.Z, Z1 + 0.5f, Depth - 0.4f))); _at = _at.MoveToward(to, V * dt); }
        else { _at = _walk.Advance(A, _at, AnnexWorld.Via(this, _at, to, InnerAt), V * dt, ft); if ((long)Core.Tick.Frame % 10 == 0) foreach (var d in AnnexAble.NearDoors(A, _at, 1.4f)) if (!d.Open && Works(d) && d.GlobalPosition.DistanceTo(_at + Vector3.Up) < 1.6f) { d.Open = true; Sfx.Play3D(d, "SFX\\Door\\DoorOpen1.ogg", 14, 1); if (Log) GD.Print($"[183] opens a door at {d.GlobalPosition:0.0}"); } }
        return new Vector2(_at.X - to.X, _at.Z - to.Z).Length() < 0.7f;
    }
    bool Leaving => _out && !_back && InsideLocal(L(_at), 0.3f);
    void Work(float dt, float ft)
    {
        // held up: nothing for twelve seconds although it wants to be somewhere
        if (_at.DistanceTo(_stillAt) > 0.4f || _play > 0 || _site is null or { There: true } && !_back && !Leaving) { _stillAt = _at; _still = 0; } else if ((_still += dt) > 12) { _still = 0; if (Log) GD.Print($"[183] can't get to {(_back ? "its room" : $"{_site?.Stand:0.0}")} from {_at:0.0}"); _site = null; if (_out && !_back) _area = Spot(_at, 3, 25) ?? _at; }
        if (_back) { if ((long)Core.Tick.Frame % 20 == 0) foreach (var o in new[] { Entrance, _inner }) if (o is { Open: false } && o.GlobalPosition.DistanceTo(_at + Vector3.Up) < 2.2f) o.Open = true; if (Walk(W(Home), dt, ft) && InsideLocal(L(_at)) || (_backT -= dt) <= 0) In(); return; }
        if (_play > 0)
        {
            // playing
            _play -= dt; if (_w.FirstOrDefault(w => w.Id == _on) is not { } o) { _play = 0; return; } if (_told > 0 && (_told -= dt) <= 0 && o.Move <= 0) { Draw(o); _song = Mathf.Max(_song, 1.6f); }
            if ((_song -= dt) <= 0) { _song = Rng.Next(6) == 0 ? Rnd(1.0f, 2.2f) : Rnd(0.2f, 0.7f); _note = Mathf.Clamp(_note + Rng.Next(-2, 3), 0, 4); if (Players.NearestDistance(_at) < 40) Fx("note", _note, o.Id, Rng.NextSingle()); } return;
        }
        if (_site != null)
        {
            _site.T -= dt; if (_site.T <= 0) { _site = null; return; } if (!_site.There && !(_site.There = Walk(_site.Stand, dt, ft))) return; if (Seen((_site.A + _site.B) / 2)) return; var s = _site; _site = null; String(s); return;
        }
        if (Leaving) { Walk(_area, dt, ft); return; }
        // what next: one more thread, or one that's up already
        if ((_spin -= dt) > 0) return; int most = _out ? Most : 6, live = _w.Count; _spin = live < most / 2 ? Rnd(2, 6) : Rnd(6, 14); if (live < most && (live < most / 2 || Rng.Next(2) == 0)) { _site = Look183(); if (_site == null && _out) _area = Spot(_at, 3, 25) ?? _area; return; }
        var near = _w.Where(w => w.Mid.DistanceTo(_at) < 16 && (_out || InsideLocal(L(w.Mid)))).ToList(); if (near.Count == 0) return; var g = near[Rng.Next(near.Count)]; if (g.Mid.DistanceTo(_at) < 2.6f) { PlayOn(g); return; } _go = g.Id; _site = null; _goT = 30;
    }
    int _go; float _goT;
    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; Look(dt); for (int i = _w.Count - 1; i >= 0; i--) if ((_w[i].Life -= dt) <= 0) Fx("gone", _w[i].Id); if (_w.Count > 0) Others();
        if (!_out) { if ((_breachT -= dt) <= 0) Go(); } else if (!_back && (_move -= dt) <= 0) { _move = Rnd(200, 320); if (Spot(_area, 14, 42) is { } n) { _area = n; if (Log) GD.Print($"[183] moves on to {_area:0.0}"); } }
        if (_go != 0 && !_back) { if ((_goT -= dt) <= 0 || _w.FirstOrDefault(w => w.Id == _go) is not { } g) _go = 0; else if (Walk(g.Mid with { Y = _at.Y }, dt, ft) || g.Mid.DistanceTo(_at + Vector3.Up) < 1.8f) { _go = 0; PlayOn(g); } } else { _go = 0; Work(dt, ft); }
        var me = _at + Vector3.Up; if (_me.GlobalPosition != me) _me.GlobalPosition = me; if ((long)Core.Tick.Frame % 35 == 0 && (_glide ?? default).DistanceSquaredTo(me) > 0.04f) Fx("at", me.X, me.Y, me.Z, 0);
    }
    public override void JoinerTick(float dt) { Look(dt); if (_glide is { } g) _me.GlobalPosition = _me.GlobalPosition.DistanceTo(g) > 6 ? g : _me.GlobalPosition.MoveToward(g, 1.6f * dt); }
    void Look(float dt)
    {
        _t += dt; for (int i = _smoke.Count - 1; i >= 0; i--) { var (at, r, t) = _smoke[i]; if ((t -= dt) <= 0) _smoke.RemoveAt(i); else _smoke[i] = (at, r, t); }
        foreach (var w in _w) { if (w.Quiver > 0) { w.Quiver = w.Quiver < 0.0004f ? 0 : w.Quiver * Mathf.Exp(-dt * 2.6f); w.M.SetShaderParameter("quiver", w.Quiver); } if (w.Move > 0) { w.Move = Mathf.Max(0, w.Move - dt / 1.8f); float k = Mathf.SmoothStep(0, 1, 1 - w.Move); w.A = w.FromA.Lerp(w.ToA, k); w.B = w.FromB.Lerp(w.ToB, k); w.Quiver = Mathf.Max(w.Quiver, 0.005f); Stretch(w); } }
        foreach (var w in _w) { if (_smoke.Count == 0 && w.Lit <= 0) continue; float want = 0; foreach (var (at, r, t) in _smoke) { var q = Geometry3D.GetClosestPointToSegment(at, w.A, w.B); float d = q.DistanceTo(at); want = Mathf.Max(want, Mathf.Clamp((r - d) / 1.5f, 0, 1) * Mathf.Clamp(t / 4, 0, 1)); } float now = Mathf.MoveToward(w.Lit, want, dt * 0.7f); if (now != w.Lit) { w.Lit = now; w.M.SetShaderParameter("lit", now); } }
    }

    public override void SaveLive(Dictionary<string, string> into) { into[Live.Key("183")] = Live.Of(_out, _back, _backT, _move, _area, _at, _breachT, _nextId); into[Live.Key("183") + ".w"] = Live.List(_w, w => Live.Of(w.Id, w.Move > 0 ? w.ToA : w.A, w.Move > 0 ? w.ToB : w.B, w.H, w.Life, w.Blood)); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "183", 8, out var s)) return; _site = null; _play = 0; _go = 0; _out = s.B(0); _back = s.B(1); _backT = s.F(2); _move = s.F(3); _area = s.V(4); _at = s.V(5); _breachT = s.F(6); foreach (var w in _w.ToList()) Drop(w); foreach (var g in Live.Each(from, "183", ".w")) { var w = Add(g.V(1), g.V(2), g.F(3), g.F(4), g.I(0)); w.Blood = g.F(5); w.M.SetShaderParameter("blood", w.Blood); } _nextId = s.I(7); _me.GlobalPosition = _at + Vector3.Up;
    }
    public override void OutTest() { if (!_out) Go(); _at = _area; for (int i = 0; i < 6; i++) if (Look183() is { } s) String(s); }
    public override string Describe() => $"out {_out} area {_area:0} threads {_w.Count} bloody {_w.Count(w => w.Blood > 0)} lit {_w.Count(w => w.Lit > 0.3f)} back {_back} breach {_breachT:0} at {L(_at):0.0} dot {L(_me.GlobalPosition):0.0} {(_play > 0 ? $"plays {_on}" : _site != null ? "to a site" : _go != 0 ? "to a thread" : "-")} move {_move:0} door {(_inner.Open ? "open" : "shut")} me {Player.Injuries:0.00} dead {Player.KillTimer < 0} | {Messages.Text}";

    int _tst; Wire? _tw; public override int StepTest => 35; NpcHuman? _man;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 183 {arg}: {s}"); _tst++; if (_tst == 1) { foreach (var g in NpcHuman.All.Where(h => h.Role == HumanRole.Guard).ToList()) g.Vanish(); _breachT = arg == "breach" ? 6 : 9999; float hy = arg == "crouch" ? 1.3f : 1.1f; Player.Teleport(W(new Vector3(0, 0.7f, 5.2f)), Mathf.DegToRad(RootYawDeg + 180)); if (arg is not ("out" or "feed" or "breach" or "play" or "web")) { _tw = Add(W(new Vector3(-Width / 2 + WallT, hy, 7.4f)), W(new Vector3(Width / 2 - WallT, hy, 7.4f)), hy, 999); } _spin = arg is "out" or "breach" or "play" ? 1 : 9999; if (arg == "out") Go(); }
        void Walk(float v) { if (_tst < 3 || _tst > 14) return; var l = PlayerLocal; for (int i = 0; i < 1; i++) { _was = W(new Vector3(0, l.Y, 7.4f - Near - v / 140)); Player.GlobalPosition = W(new Vector3(0, l.Y, 7.4f - Near + v / 140)); } _grace = 0; PlayerTick(1); _tst = 15; }
        switch (arg)
        {
            case "slow": Walk(1.2f); P(Describe()); break; case "walk": Walk(2.6f); P(Describe()); break; case "run": Walk(5); P(Describe()); break; case "crouch": Player.CrouchState = 1; Walk(1.2f); P(Describe()); break;
            case "cut": if (_tst == 2) { Player.Teleport(W(new Vector3(0, 0.7f, 6.2f)), Mathf.DegToRad(RootYawDeg + 180)); Player.SetPitch(-0.35f); } if (_tst == 4) Snip(); if (_tst < 6) P(Describe()); break;
            case "smoke": if (_tst == 3) { var it = Item("Smoke Canister", Can, PlayerLocal + Vector3.Up); Inv.PickItem(it); UseItem(it); } if (_tst % 5 == 0) P(Describe()); break;
            case "shot": if (_tst == 3) Bullet(W(new Vector3(0, 1.6f, 5)), W(new Vector3(0, 0.9f, 8.2f))); if (_tst < 6) P(Describe()); break;
            case "man": if (_tst == 2) { _man = Human(NpcHuman.Kind.Clerk, new Vector3(1, 0, 6.3f), 180, "Clerk 183"); _man.State = 99; _near.Add(_man); } if (_tst > 2 && _man is { IsDead: false }) { var z = 6.3f + _tst * 0.15f; _man.GlobalPosition = W(new Vector3(1, 0.65f, z)); } if (_tst % 6 == 0) P($"{Describe()} man {L(_man?.GlobalPosition ?? default):0.0} hp {_man?.Health:0}"); break;
            case "feed": if (_tst == 2) { Go(); _at = W(new Vector3(0, 0, -2)); for (int i = 0; i < 5; i++) if (Look183() is { } s) String(s); } if (_tst == 5) { Inv.PickItem(Item("Ration Bar", "ration081", PlayerLocal + Vector3.Up)); P(Describe()); Feed(); P(Describe()); } if (_tst == 8) { _inner.Open = false; Listen(); } if (_tst % 10 == 0) P(Describe()); break;
            case "web": if (_tst == 2) { _spin = 9999; for (int i = 0; i < 12 && _w.Count < 9; i++) if (Look183() is { } q) String(q); _play = 0; Player.Teleport(W(new Vector3(-3.6f, 0.7f, 1.2f)), 0); } if (_tst == 3) Fx("smoke", W(new Vector3(0, 0, 7.4f)).X, 0.6f, W(new Vector3(0, 0, 7.4f)).Z, 9, 60, 0); if (_tst > 8 && _tst % 6 == 0 && _w.Count > 0) { Fx("note", 2, _w[_tst / 6 % _w.Count].Id, 1); Draw(_w[_tst / 6 % _w.Count]); } break;
            case "play": case "breach": _spin = Mathf.Min(_spin, 2); if (_tst % 4 == 0) P(Describe()); break;
            case "out": _spin = Mathf.Min(_spin, 0.6f); if (_tst % 5 == 0) { Listen(); P(Describe()); } break;
        }
    }

    const string DocText = "Item #: SCP-183\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-183 is kept in a steel-lined, soundproofed chamber, with microphones, and listened to at all times. It is given about four kilograms of food a day through the hatch. It isn't particular. If the music stops for more than an hour, or is heard anywhere else, all staff on this level are to walk.\n\nNobody goes in without filling the chamber with smoke first and cutting what it shows.\n\nDescription: SCP-183 hasn't been seen, by eye or by any camera, in any light. We know that it's there by what it makes and by what it eats.\n\nIt makes thread: a single filament, a few hundredths of a millimetre through and stronger than anything of ours, drawn tight between two walls. A thread left alone lasts some hours and then is gone. It ties them where people walk. We don't believe that it means anything by this; it ties them there when there aren't any people, too.\n\nIt has never touched anyone. It has killed eleven.\n\nWhile it works there's music, plucked, on five notes. Nearer is louder. It's rather lovely. Please don't go and look for it.";
    const string LogText = "LISTENING LOG 183\n\n02:10  Playing. Same as ever.\n02:55  Stopped. Ate.\n03:20  Playing. Something new in it, going up at the end.\n04:05  Tap on the glass from my side with a pen, five notes. It stopped for a bit. Then it did them back.\n04:06  I'm not supposed to do that.\n05:30  Playing.\n\n01:15  Playing. Did it again. It did them back, and added one.\n\n03:40  Quiet. Too quiet. Hatch untouched since noon.\n03:52  Playing. Further off than it should be.\n03:53  That isn't coming from the microphones.\n03:54  Door's open. I shut it, I know I shut it.\n\nI'm going to walk to the phone. I'm going to walk.";
}
