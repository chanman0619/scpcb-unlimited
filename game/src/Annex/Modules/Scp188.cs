using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-188 "The Craftsman" (snorlison). User-approved card 2026-12-22 with one change: DECORATION ONLY. A thumb's end of iridium on a stand in an empty
/// store. Something round it draws: on the walls, in the dust on the floors, on glass in frost. The longer the game goes on the further out of its room the
/// drawings are found (4000 square metres, in the end): branching ones first, then spirals and streamlines, and once in a while something that looks grown.
/// Nothing is meant by any of them, and they do nothing. Each is made by a message, like SCP-023's scorch marks, so a joined player's machine has them too.
/// </summary>
public sealed class Scp188 : AnnexModule
{
    public override string Number => "188";
    public override string Title => "The Craftsman";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8.4f;
    public override float Depth => 9.6f;
    public override int EntranceKey => 2;

    const float H = 3.2f, Z1 = 3.4f; static readonly Vector3 Stand = new(0.5f, 0, 6.7f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Stand + new Vector3(0.035f, 0.445f, -0.2f), Stand + new Vector3(0, 1.018f, 0)); public override float? PhotoFov => 12;

    // ---------------------------------------------------------------- the drawings

    enum On { Wall, Floor, Dust, Frost }
    sealed class Mark { public MeshInstance3D N = null!; public ShaderMaterial M = null!; public Vector3 At, Out; public float Turn, Size, T, Seed; public int Kind; public On Where; public bool Whole; }
    readonly List<Mark> _marks = new(); static Shader? _shader; const int Most = 72; const float Grow = 240, Reach = 35.7f;   // (that far round it: 4000 square metres)
    float _t, _next = 25; int _tries;

    /// <summary>A groove cut in whatever it's on: which drawing (0 branching, 1 a snowflake of branches, 2 spirals, 3 streamlines, 4 a leaf, 5 a shell), and what in (stone, tile, dust, frost). 'grow' goes out from the middle.</summary>
    const string Code = @"shader_type spatial; render_mode depth_draw_never, shadows_disabled, cull_disabled;
uniform int kind = 0; uniform int on = 0; uniform float seed = 0.0; uniform float grow = 1.0; uniform float size = 1.0;
float h2(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7)) + seed) * 43758.5453); }
float n2(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0); return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y); }
mat2 rot(float a){ float c = cos(a), s = sin(a); return mat2(vec2(c, s), vec2(-s, c)); }
float seg(vec2 p, vec2 a, vec2 b){ vec2 q = p - a, d = b - a; return length(q - d * clamp(dot(q, d) / dot(d, d), 0.0, 1.0)); }
float line(float d, float w){ return 1.0 - smoothstep(w * 0.55, w, d); }
float branches(vec2 p, float ang, float shrink, float len, float w){
  float g = 0.0, s = 1.0; for (int i = 0; i < 8; i++) { float d = seg(p, vec2(0.0), vec2(0.0, len)) * s; g = max(g, line(d, w * mix(1.0, 0.42, float(i) / 7.0))); p.y -= len; p.x = abs(p.x); p = rot(ang) * p; p /= shrink; s *= shrink; } return g; }
float cut(vec2 p){
  float r = length(p), a = atan(p.y, p.x);
  if (kind == 0) { float n = 5.0 + floor(h2(vec2(1.0)) * 3.0), k = TAU / n; a = mod(a + k * 0.5, k) - k * 0.5; vec2 q = vec2(sin(a), cos(a)) * r; return branches(q, 0.62 + 0.3 * h2(vec2(2.0)), 0.66, 0.31, 0.011); }
  if (kind == 1) { float k = TAU / 6.0; a = abs(mod(a, k) - k * 0.5); vec2 q = vec2(sin(a), cos(a)) * r; float g = line(q.x, 0.009) * step(r, 0.93); for (int i = 1; i < 9; i++) { float y = float(i) * 0.1, l = (0.34 - abs(float(i) - 4.0) * 0.045) * (0.6 + 0.6 * h2(vec2(float(i), 5.0))); vec2 b = vec2(0.0, y), d = vec2(0.866, 0.5); g = max(g, line(seg(q, b, b + d * l), 0.007)); for (int j = 1; j < 4; j++) { vec2 c = b + d * l * float(j) * 0.27; g = max(g, line(seg(q, c, c + vec2(0.0, 1.0) * l * 0.3 * (1.0 - float(j) * 0.2)), 0.0045)); } } return g; }
  if (kind == 2) { float n = 5.0 + floor(h2(vec2(3.0)) * 5.0), b = 2.6 + 1.6 * h2(vec2(4.0)); float x = fract((a * n + log(max(r, 0.004)) * b * 3.0) / TAU) - 0.5, w = r * 6.2831 / n * 0.42; float g = line(abs(x) * w * 2.2, 0.012); x = fract((-a * n * 2.0 + log(max(r, 0.004)) * b * 3.0) / TAU) - 0.5; g = max(g, line(abs(x) * w * 1.1, 0.0045) * step(0.3, r)); return max(g * step(0.05, r) * step(r, 0.9), max(line(abs(r - 0.93), 0.01), line(abs(r - 0.05), 0.01))); }
  if (kind == 3) { vec2 q = p * 1.6; q += 0.5 * vec2(n2(p * 1.7 + 9.0), n2(p * 1.7 + 31.0)); float v = n2(q * 1.25) + p.x * 0.35, f = abs(fract(v * 15.0) - 0.5), w = fwidth(v * 15.0) * 0.5; vec2 e = vec2(0.004, 0.0); float gr = length(vec2(n2((q + e) * 1.25) - n2((q - e) * 1.25), n2((q + e.yx) * 1.25) - n2((q - e.yx) * 1.25))) / 0.008 + 0.35; return line(f / (15.0 * gr), 0.0075) * smoothstep(0.97, 0.9, r); }
  if (kind == 4) { float wd = 0.44 * pow(clamp(1.0 - p.y * p.y / 0.81, 0.0, 1.0), 0.7) * (1.0 - 0.3 * p.y); float g = line(abs(abs(p.x) - wd), 0.012) * step(abs(p.y), 0.9); g = max(g, line(abs(p.x + 0.02 * sin(p.y * 4.0)), 0.014) * step(-0.99, p.y) * step(p.y, 0.88)); float in_ = step(abs(p.x), wd) * step(abs(p.y), 0.9), v = p.y - abs(p.x) * 0.85 + abs(p.x) * abs(p.x) * 0.6; g = max(g, line(abs(fract(v * 7.0) - 0.5) / 7.0, 0.009) * in_); float u = fract(v * 7.0 + 0.5); g = max(g, line(abs(fract(abs(p.x) * 13.0 + floor(v * 7.0 + 0.5) * 0.37 + u * 0.4) - 0.5) / 13.0, 0.0035) * in_); return g; }
  float th = a / TAU, lr = log(max(r, 0.01) / 0.9) / log(3.1); float x = fract(lr - th), turn = floor(lr - th) + th; float g = line(min(x, 1.0 - x) * r * 1.13, 0.013) * step(r, 0.93); float ch = fract((turn * 13.0) + (x - 0.5) * (x - 0.5) * 2.4); g = max(g, line(min(ch, 1.0 - ch) * r * 0.48, 0.007) * step(turn, -0.35) * step(r, 0.93)); return g;
}
void fragment(){
  vec2 p = (UV - 0.5) * 2.0; p.y = -p.y; float r = length(p), wob = n2(p * 5.0 + 3.0);
  // cut by hand, or by something as patient: the edge isn't perfect
  vec2 q = p + (vec2(n2(p * 38.0), n2(p * 38.0 + 17.0)) - 0.5) * 0.004; float g = cut(q), e = 0.006 / size, gx = cut(q + vec2(e, 0.0)) - g, gy = cut(q + vec2(0.0, e)) - g, front = grow * 1.12 - 0.12 * wob, here = smoothstep(front, front - 0.05, r) * smoothstep(1.0, 0.95, r); float far = smoothstep(0.03, 0.006, fwidth(p.x));
  float rim = clamp((gy - gx) * 0.9, 0.0, 1.0), grit = n2(p * 90.0);
  vec3 c; float al;
  if (on == 3) { float hoar = n2(p * 60.0) * n2(p * 23.0); float halo = smoothstep(0.7, 0.0, r / max(front, 0.01)) * 0.16; c = vec3(0.86, 0.93, 1.0); al = clamp(g * 0.8 + halo + g * hoar + rim * 0.3, 0.0, 0.92); ROUGHNESS = 0.6; }
  else if (on == 2) { float film = (0.34 + 0.2 * n2(p * 9.0) + 0.12 * grit) * smoothstep(0.98, 0.72, r); c = mix(vec3(0.44, 0.42, 0.38), vec3(0.6, 0.58, 0.53), rim); al = clamp(film * (1.0 - g) + rim * 0.35, 0.0, 0.8); ROUGHNESS = 1.0; }
  else { c = mix(vec3(0.055, 0.052, 0.048) * (0.7 + 0.6 * grit), vec3(0.62, 0.6, 0.56), clamp(rim - g * 0.6, 0.0, 1.0)); al = clamp(g * 0.86 + rim * 0.42, 0.0, 0.9) * (0.82 + 0.18 * grit); ROUGHNESS = 1.0; }
  ALBEDO = c; SPECULAR = 0.1; ALPHA = al * here;
}";

    static readonly CultureInfo Num = CultureInfo.InvariantCulture;
    Mark Draw(Vector3 at, Vector3 n, float turn, float size, int kind, On where, float seed, float t)
    {
        var m = new ShaderMaterial { Shader = _shader ??= new Shader { Code = Code } }; m.SetShaderParameter("kind", kind); m.SetShaderParameter("on", (int)where); m.SetShaderParameter("seed", seed); m.SetShaderParameter("size", size);
        var q = new MeshInstance3D { Name = "Mark188", Mesh = new QuadMesh { Size = Vector2.One * size * 2 }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; Root.GetParent().AddChild(q);
        var x = (Mathf.Abs(n.Y) > 0.7f ? Vector3.Right : Vector3.Up.Cross(n)).Normalized(); x = x.Rotated(n, turn); q.GlobalTransform = new Transform3D(new Basis(x, n.Cross(x).Normalized(), n), at + n * 0.007f); q.VisibilityRangeEnd = 45;
        var k = new Mark { N = q, M = m, At = at, Out = n, Turn = turn, Size = size, Kind = kind, Where = where, Seed = seed, T = t }; _marks.Add(k); Step(k, 0); return k;
    }
    void Step(Mark m, float dt) { if (m.Whole) return; m.T += dt; m.M.SetShaderParameter("grow", Mathf.Sqrt(Mathf.Clamp(m.T / Grow, 0, 1))); m.Whole = m.T >= Grow; }
    void Steps(float dt) { for (int i = _marks.Count - 1; i >= 0; i--) { var m = _marks[i]; if (m.Whole) continue; if (!GodotObject.IsInstanceValid(m.N)) { _marks.RemoveAt(i); continue; } Step(m, dt); } }
    public override void PlayFx(string fx, float[] a) { if (fx == "mark" && a.Length >= 11) Draw(new Vector3(a[0], a[1], a[2]), new Vector3(a[3], a[4], a[5]), a[6], a[7], (int)a[8], (On)(int)a[9], a[10], 0); }
    public override void JoinerTick(float dt) => Steps(dt);

    /// <summary>Somewhere further out: from its own door along the halls, a few straight looks one after another, and then a clear piece of wall or floor.</summary>
    bool Further(float far)
    {
        var space = A.GetWorld3D().DirectSpaceState; var home = W(new Vector3(0, 0, -1.3f)); var p = home with { Y = AnnexWorld.Floor(A, home + Vector3.Up * 0.5f) + 1.35f }; int hops = Rand(1, 2 + (int)(far / 6));
        for (int i = 0; i < hops; i++)
        {
            float a = Rnd(0, Mathf.Tau); var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); float l = 14; using (var hit = space.IntersectRay(Ray.Q(p, p + d * l, 1))) if (hit.Count > 0) l = p.DistanceTo((Vector3)hit["position"]); l = (l - 0.6f) * Rnd(0.4f, 1); if (l < 0.3f) continue;
            var to = p + d * l; if ((to - home).Length() > far || !Ray.Hits(space, to, to + Vector3.Down * 1.7f, 1)) continue; p = to;
        }
        bool floor = Rnd(0, 1) < 0.4f; Vector3 at, n; if (floor) { using var hit = space.IntersectRay(Ray.Q(p, p + Vector3.Down * 2, 1)); if (hit.Count == 0) return false; at = (Vector3)hit["position"]; n = ((Vector3)hit["normal"]).Normalized(); if (n.Y < 0.995f) return false; n = Vector3.Up; }
        else { float a = Rnd(0, Mathf.Tau); using var hit = space.IntersectRay(Ray.Q(p, p + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 5, 1 | DoorNode.DoorLayer)); if (hit.Count == 0 || hit["collider"].As<Node>() is not StaticBody3D or AnimatableBody3D) return false;   // (never on a door: the drawing stayed in the air when it slid away, user 2026-12-30)
            at = (Vector3)hit["position"]; n = ((Vector3)hit["normal"]).Normalized(); if (Mathf.Abs(n.Y) > 0.02f) return false; n = (n with { Y = 0 }).Normalized(); at.Y += Rnd(-0.15f, 0.35f); }
        // its own room's front is where the sign is; and not on top of each other
        if (InsideLocal(L(at), 0.4f) || _marks.Any(m => m.At.DistanceTo(at) < 2.4f)) return false; var x = floor ? Vector3.Right : Vector3.Up.Cross(n).Normalized(); var y = n.Cross(x);
        // as big as the flat goes, all the way round
        float size = 0; foreach (float s in floor ? new[] { 1.1f, 0.8f, 0.55f } : new[] { 0.95f, 0.7f, 0.5f, 0.36f }) { bool ok = true; for (int k = 0; k < 12 && ok; k++) { float b = k * Mathf.Tau / 12; var o = at + (x * Mathf.Cos(b) + y * Mathf.Sin(b)) * s; using var h1 = space.IntersectRay(Ray.Q(o + n * 0.25f, o - n * 0.06f, 1 | DoorNode.DoorLayer)); ok = h1.Count > 0 && h1["collider"].As<Node>() is not AnimatableBody3D && Mathf.Abs(((Vector3)h1["position"] - o).Dot(n)) < 0.012f && ((Vector3)h1["normal"]).Dot(n) > 0.99f && !Ray.Hits(space, at + n * 0.12f, o + n * 0.12f, 1); } if (ok) { size = s; break; } } if (size == 0) return false;
        // branching ones to begin with; the others when it has had time to think
        float w = Rnd(0, 1), old = Mathf.Clamp(_t / 1500, 0, 1); int kind = w < 0.05f + 0.07f * old ? Rand(4, 5) : w < 0.15f + 0.4f * old ? Rand(2, 3) : Rand(0, 1); var on = floor ? Rnd(0, 1) < 0.5f ? On.Dust : On.Floor : On.Wall;
        string under = ""; if (Log) { using var u = space.IntersectRay(Ray.Q(at + n * 0.2f, at - n * 0.1f, 1 | DoorNode.DoorLayer)); if (u.Count != 0) under = u["collider"].As<Node>().GetType().Name; }
        Fx("mark", at.X, at.Y, at.Z, n.X, n.Y, n.Z, kind == 4 && !floor ? Rnd(-0.5f, 0.5f) : Rnd(0, Mathf.Tau), size, kind, (int)on, Rnd(0, 40)); if (Log) GD.Print($"[188] on {under} {_marks.Count}: drawing {kind} in {on} at {at:0.0}, {at.DistanceTo(home):0} m from its door, {size:0.00}"); return true;
    }
    float Far => Mathf.Min(Reach, 7 + _t / 42);   // (all of it after about twenty minutes)

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; Steps(dt); if (Annex.PhotoMode || (_next -= dt) > 0) return; if (_marks.Count(m => !m.N.HasMeta("own")) >= Most) { _next = 60; return; }
        if (Further(Far)) { _next = Rnd(14, 26); _tries = 0; } else _next = ++_tries % 12 == 0 ? 5 : 0.35f;
    }

    // ---------------------------------------------------------------- Storage Unit J6-455

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.79f, 0.75f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.6f, 0.6f, 0.58f)), w, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, w, new AnnexKit.Hole(hw - 2.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 0.5f, 3.4f, 1.0f, 2.2f, true)); Door(new Vector3(-2.4f, 0, Z1), 0, 2).Vertical = true;
        Kit.Light(new Vector3(0.6f, H - 0.12f, 1.7f), new Color(1f, 0.95f, 0.86f), 3.2f, 7.5f); Kit.Light(new Vector3(-1.9f, H - 0.12f, 6.4f), new Color(0.94f, 0.96f, 1f), 3.0f, 7f); Kit.Light(new Vector3(1.9f, H - 0.12f, 6.4f), new Color(0.94f, 0.96f, 1f), 3.4f, 7f);
        // the front: the surveyors' desk, and what the farmer's boy photographed
        Model("desk", new Vector3(hw - 0.55f, 0, 1.75f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.45f, 0, 1.75f), -92, 1f, true); Turn(Doc("Document SCP-188", DocText, new Vector3(hw - 0.62f, 0.79f, 2.05f)), -86); Turn(Doc("Survey of Site Assets", Survey, new Vector3(hw - 0.6f, 0.79f, 1.5f)), -95);
        for (int i = 0; i < 3; i++) WallMount(Model("photo188" + "abc"[i], new Vector3(-hw + 0.004f, 1.62f, 0.95f + i * 0.78f), -90), "188 photo " + i); ClickBox(new Vector3(-hw + 0.05f, 1.62f, 1.73f), new Vector3(0.05f, 0.27f, 1.12f), 2.4f, () => Say("Indiana, in the twenties. A field of wheat, three mornings running. The stalks aren't broken. Every one of them has been plaited with its neighbours.", 8));
        WallMount(Model("wheat188", new Vector3(1.75f, 1.62f, WallT + 0.004f), 180), "188 wheat"); ClickBox(new Vector3(1.75f, 1.62f, WallT + 0.05f), new Vector3(0.22f, 0.5f, 0.05f), 2.3f, () => Say("A plait of it, from the middle of the field. It was still growing.", 5));
        WallMount(Kit.Plate("STORAGE UNIT J6-455\nKEEP THIS ROOM EMPTY AND CLEAN", new Vector3(1.2f, 2.52f, Z1 - WallT / 2 - 0.014f), 180, 1.3f, AnnexPlates.Style.White), "188 unit"); WallMount(Kit.Plate("SEEN SOMETHING PRETTY?\nWHERE, WHEN, HOW BIG. THEN CLEAN IT OFF.", new Vector3(-1.95f, 1.75f, WallT + 0.014f), 0, 0.95f, AnnexPlates.Style.Caution), "188 seen");
        Human(NpcHuman.Kind.Clerk, new Vector3(1.55f, 0, 2.45f), -20, "Surveyor Adeyemi").PostIn(this, -20);
        // the store
        Model("stand188", Stand, 0); Kit.Collider(Stand + new Vector3(0, 0.5f, 0), new Vector3(0.36f, 1.0f, 0.36f)); ClickBox(Stand + new Vector3(0, 1.02f, 0), new Vector3(0.12f, 0.05f, 0.12f), 2.2f, () => Say(_look++ % 2 == 0 ? "A plain little cylinder, as long as the end of your thumb. It weighs as much as a tin of beans. It's stone cold, and it isn't doing anything." : "You watch it for a while. It isn't doing anything. There's a fresh curl in the dust by your shoe.", 7));
        foreach (float z in new[] { 5.0f, 7.4f }) { Model("rack188", new Vector3(-hw + 0.26f, 0, z), -90); Kit.Collider(new Vector3(-hw + 0.26f, 1, z), new Vector3(0.46f, 2, 1.82f)); } Model("cart188", new Vector3(hw - 0.5f, 0, 4.6f), 8); Kit.Collider(new Vector3(hw - 0.5f, 0.5f, 4.6f), new Vector3(0.5f, 1.0f, 0.86f)); ClickBox(new Vector3(hw - 0.5f, 0.6f, 4.6f), new Vector3(0.26f, 0.5f, 0.42f), 2.2f, () => Say("Cloths, sprays, a floor pad. The pad has been worn right down on one side. Under where the trolley stands there's a new one starting.", 6));
        // where it has had the longest: the walls are cut all over, there are years in it
        void Own(Vector3 l, Vector3 n, float turn, float size, int kind, On on, float seed) { var m = Draw(W(l), Root.GlobalBasis * n, turn, size, kind, on, seed, Grow); m.N.SetMeta("own", true); }
        float bz = Depth, by = 1.58f; Own(new Vector3(0.5f, by, bz), Vector3.Forward, 0, 1.35f, 1, On.Wall, 3); Own(new Vector3(-2.25f, by, bz), Vector3.Forward, 0.4f, 1.3f, 2, On.Wall, 7); Own(new Vector3(3.02f, by, bz), Vector3.Forward, 0, 1.1f, 4, On.Wall, 11);
        Own(new Vector3(hw, by, 8.15f), Vector3.Left, 0.2f, 1.25f, 3, On.Wall, 15); Own(new Vector3(hw, by, 5.65f), Vector3.Left, 0, 1.15f, 0, On.Wall, 21); Own(new Vector3(0.5f, 0, 6.7f), Vector3.Up, 0, 1.75f, 0, On.Floor, 5); Own(new Vector3(-2.2f, 0, 6.3f), Vector3.Up, 0.7f, 1.2f, 5, On.Dust, 9); Own(new Vector3(3.2f, 0, 8.4f), Vector3.Up, 1.7f, 0.95f, 2, On.Dust, 13);
        foreach (var (x, y, s, k, sd) in new[] { (0.35f, 1.55f, 0.5f, 1, 2f), (1.35f, 1.72f, 0.42f, 1, 6f), (2.3f, 1.5f, 0.46f, 0, 8f) }) Own(new Vector3(x, y, Z1 + 0.012f), Vector3.Back, sd, s, k, On.Frost, sd);
    }
    int _look;

    // ---------------------------------------------------------------- saves and tests

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("188")] = Live.Of(_t, _next) + "|" + string.Join("|", _marks.Where(m => GodotObject.IsInstanceValid(m.N) && !m.N.HasMeta("own")).Select(m => string.Join(";", new[] { m.At.X, m.At.Y, m.At.Z, m.Out.X, m.Out.Y, m.Out.Z, m.Turn, m.Size, m.Kind, (int)m.Where, m.Seed, m.T }.Select(v => v.ToString("0.###", Num)))));
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue(Live.Key("188"), out var s)) return; for (int i = _marks.Count - 1; i >= 0; i--) if (!GodotObject.IsInstanceValid(_marks[i].N)) _marks.RemoveAt(i); else if (!_marks[i].N.HasMeta("own")) { _marks[i].N.QueueFree(); _marks.RemoveAt(i); }
        var part = s.Split('|'); var h = part[0].Split(';'); _t = float.Parse(h[0], Num); _next = float.Parse(h[1], Num); foreach (var q in part.Skip(1)) { var v = q.Split(';'); if (v.Length < 12) continue; var f = v.Select(x => float.Parse(x, Num)).ToArray(); Draw(new Vector3(f[0], f[1], f[2]), new Vector3(f[3], f[4], f[5]).Normalized(), f[6], f[7], (int)f[8], (On)(int)f[9], f[10], f[11]); }
    }
    public override string Describe() => $"t {_t:0} reach {Far:0} m, {_marks.Count(m => !m.N.HasMeta("own"))} drawings outside ({_marks.Count(m => !m.Whole)} still growing), furthest {(_marks.Count == 0 ? 0 : _marks.Max(m => m.At.DistanceTo(W(Vector3.Zero)))):0} m";
    int _tst; public override int StepTest => 60;
    public override void Test(string arg)
    {
        _tst++; if (arg is "old" or "all") { if (_tst == 1) { _t = 1500; int n = 0; for (int i = 0; i < 6000 && n < Most; i++) if (Further(Far)) n++; foreach (var m in _marks) Step(m, Grow); var c = _marks.Where(m => !m.N.HasMeta("own")).ToList(); GD.Print($"[cross] 188 {arg}: {n} made; kinds {string.Join(" ", c.GroupBy(m => m.Kind).OrderBy(g => g.Key).Select(g => g.Key + ":" + g.Count()))}; on {string.Join(" ", c.GroupBy(m => m.Where).Select(g => g.Key + ":" + g.Count()))}"); } }
        else if (_tst == 1) _next = 0; GD.Print($"[cross] 188 {arg}: {Describe()}");
    }

    // ---------------------------------------------------------------- papers

    const string DocText = "Item #: SCP-188\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-188 is kept in Storage Unit J6-455. The unit is otherwise empty. All staff on this site are asked to look out for ornament of any kind that they did not put there, and to report it. The Survey of Site Assets is carried out every two weeks, and any new work is photographed, measured, and removed where it can be.\n\nDescription: SCP-188 is a solid cylinder of iridium, 2.56 cm long and 1 cm in radius, with a mass of 181.43 g. It is not radioactive, magnetic, warm, or remarkable.\n\nWithin about 4000 square metres of it, patterns appear. They have been found cut into stone and floor tile, laid out in dust, and grown in frost on the inside of windows. Nobody has seen one being made. Filming a surface doesn't prevent it: the pattern is found on some other surface.\n\nAt first they branch. After some months in one place they curl, and run like water. A few look like living things, or the insides of them.\n\nAttempts to stop it: a Faraday cage (the cage was engraved); grinding it to powder (the powder arranged itself, very prettily, and in the morning was a cylinder); melting (as above).\n\nIt was found in Indiana, in the 1920s, in the middle of a field of wheat that had been braided.\n\nNo message has been found in any of it.";
    const string Survey = "SURVEY OF SITE ASSETS (fortnightly)\nUnit J6 and the halls round it\n\n- Hall outside J6: a sort of fern, 80 cm, in the concrete. Filled.\n- Hall outside J6: the same fern, next to the filling.\n- Staff kitchen window: frost flowers. It was 21 degrees in there. Wiped.\n- Lift lobby floor: spiral, 1.1 m, in dust. Swept. (Took me ten minutes to make myself.)\n- Behind the vending machine: a leaf. Every vein. Who's it FOR, behind there?\n- My desk, underside. Small one. I've left it.\n\nQ: has anybody tried just giving it something to do?\nA: What do you think it's doing?   - K. Adeyemi";
}
