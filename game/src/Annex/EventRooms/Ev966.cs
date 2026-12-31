using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-966's event room. Its ability: you can't see it, and it doesn't let you rest. A corridor with powder spilled on the floor and a night vision
/// camera, its monitor facing whoever comes in. It shows you, from in front, and who's standing behind you. You get tired; footprints come across the
/// powder by themselves; then they stop waiting. A lever at either side blows dry powder down the corridor: it sticks to them, and they can't stand it.
/// </summary>
public sealed class Ev966 : EventRoom
{
    public override string Scp => "966"; public override string Zone => "HCZ";
    internal override bool Known => true;
    /// <summary>Loose: anywhere but in its own cell with the door shut.</summary>
    static bool Loose(Annex a, Npc966 n)
    {
        if (!GodotObject.IsInstanceValid(n) || n.Dead || n.Held) return false; if (a.Facility.FindRoom("room966") is not { } r) return true; var b = n.B;
        return b.X < r.MinX || b.X > r.MaxX || b.Z < r.MinZ || b.Z > r.MaxZ || r.RoomDoors.Any(d => d != null && a.Facility.DoorFor(d)?.Open == true);
    }
    protected override string About => $"966 about: {Npc966.All.Count} loose {Npc966.All.Count(n => Loose(A, n))}";
    protected override bool Out => _test || Npc966.All.Any(n => Loose(A, n));
    protected override Vector3 ScpAt => W(new Vector3(0, -40, 0));   // (nobody sees it go)
    protected override void LetOut(AnnexModule m) => _test = true;
    bool _test; sealed class One { public Npc966 N = null!; public Vector3 P; public float V, Cd, Act, Step; public int S; public bool Foot; }   // 0 follows, 1 comes on, 2 slashes, 3 backs off, 4 powdered, 5 runs, 6 gone
    readonly List<One> _it = new(); readonly List<Npc966> _made = new(); float _t, _blow, _next; int _st, _print, _cuts; readonly MeshInstance3D[] _prints = new MeshInstance3D[44]; float _call; Fader _hiss = null!; static Shader? _nv; CpuParticles3D _cloud = null!;
    const string Nv = @"shader_type spatial; render_mode unshaded, shadows_disabled, cull_disabled; uniform sampler2D feed : source_color, filter_linear; float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment(){ vec2 u = UV; float l = dot(texture(feed, u).rgb, vec3(0.35, 0.45, 0.2)); l = 0.03 + 0.97 * (1.0 - exp(-l * 3.0)); float g = h(floor(u * 260.0) + floor(TIME * 18.0)); l = l * (0.86 + 0.14 * sin(u.y * 640.0)) + (0.035 + 0.05 * l) * (g - 0.5); vec2 c = u - 0.5; l *= 1.0 - 0.95 * dot(c, c); ALBEDO = pow(max(l, 0.0), 1.15) * vec3(0.28, 1.0, 0.36); }";

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.33f), 0.6f, 0.35f); var red = AnnexMesh.Solid(new Color(0.52f, 0.08f, 0.06f), 0.45f); var dark = AnnexMesh.Solid(new Color(0.06f, 0.065f, 0.07f), 0.8f);
        foreach (float z in new[] { 2.0f, 7.8f, 13.6f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.8f, 0.9f, 1f), 0.95f, 8.5f);
        // the two cameras, back to back, and a monitor for each
        for (int i = 0; i < 2; i++)
        {
            bool near = i == 0; float mx = near ? 1.55f : -1.55f, mz = near ? 6.9f : 8.7f; Kit.Box(new Vector3(mx, 0.5f, mz), new Vector3(0.78f, 1.0f, 0.62f), steel, 1f, true); Kit.Box(new Vector3(mx, 1.004f, mz), new Vector3(0.84f, 0.02f, 0.68f), dark, 1f, false); foreach (float y in new[] { 0.3f, 0.68f }) Kit.Box(new Vector3(mx, y, mz + (near ? -0.312f : 0.312f)), new Vector3(0.66f, 0.3f, 0.012f), dark, 1f, false);
            var cam = CamFeed(new Vector3(near ? 0.3f : -0.3f, h - 0.3f + CamFlush, near ? 7.5f : 8.1f), near ? 0 : 180, 21, 0, new Vector3(mx, 1.015f, mz), near ? 180 : 0, 3, 0.012f, 1.5f); if (cam.ScreenHolder?.GetChild(0) is MeshInstance3D sc && sc.MaterialOverride is StandardMaterial3D old) { var m = new ShaderMaterial { Shader = _nv ??= new Shader { Code = Nv } }; m.SetShaderParameter("feed", old.AlbedoTexture); sc.MaterialOverride = m; foreach (var c in cam.ScreenHolder.GetChildren().OfType<MeshInstance3D>().Skip(1)) if (c.Mesh is QuadMesh) c.Visible = false; } foreach (var eye in cam.FindChildren("*", "Camera3D", true, false).OfType<Camera3D>()) eye.Fov = 58;
            Kit.Plate("NIGHT VISION\nCHECK THE SCREEN BEFORE YOU STOP", new Vector3(near ? hw - 0.006f : -hw + 0.006f, 1.85f, near ? 3.0f : 12.6f), near ? -90 : 90, 1f, AnnexPlates.Style.Caution);
        }
        // the powder: two bottles on the wall, a pipe down the ceiling, and what has leaked out of it
        foreach (int s in new[] { -1, 1 }) { AnnexMesh.Cyl(Root, new Vector3(s * 2.2f, h - 0.12f, Depth / 2), 0.035f, Depth - 0.3f, red, new Vector3(90, 0, 0), 12); for (int k = 0; k < 6; k++) { AnnexMesh.Cyl(Root, new Vector3(s * 2.2f, h - 0.2f, 1.6f + k * 2.48f), 0.014f, 0.12f, steel, null, 8); AnnexMesh.Cyl(Root, new Vector3(s * 2.2f, h - 0.28f, 1.6f + k * 2.48f), 0.045f, 0.05f, steel, null, 14, 0.02f); } float bz = s < 0 ? 5.6f : 10.0f; for (int k = 0; k < 2; k++) { var at = new Vector3(s * (hw - 0.17f), 0, bz + k * 0.34f); AnnexMesh.Cyl(Root, at + Vector3.Up * 0.62f, 0.13f, 1.2f, red, null, 22); AnnexMesh.Ball(Root, at + Vector3.Up * 1.22f, 0.13f, red); AnnexMesh.Cyl(Root, at + Vector3.Up * 1.4f, 0.03f, 0.14f, steel, null, 12); AnnexMesh.Cyl(Root, at + Vector3.Up * 2.55f, 0.016f, 2.3f, steel, null, 8); } Kit.Collider(new Vector3(s * (hw - 0.17f), 0.7f, bz + 0.17f), new Vector3(0.3f, 1.4f, 0.62f)); }
        Lever("Powder0", 1, 4.7f, "DRY POWDER", Blow); Lever("Powder1", -1, 10.9f, "DRY POWDER", Blow);
        var talc = new StandardMaterial3D { AlbedoColor = new Color(1f, 1f, 0.97f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, AlbedoTexture = new NoiseDrift().Powder }; int dn = 0; foreach (var (x, z, w, d) in new[] { (-1.6f, 4.3f, 5.6f, 3.4f), (1.8f, 5.0f, 5.2f, 3.2f), (0f, 7.8f, 4.6f, 3.0f), (1.6f, 11.3f, 5.6f, 3.4f), (-1.8f, 10.6f, 5.2f, 3.2f) }) Root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(w, d) }, MaterialOverride = talc, Position = new Vector3(x, 0.0014f + 0.0004f * dn, z), RotationDegrees = new Vector3(0, dn++ * 180, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var sole = new StandardMaterial3D { AlbedoTexture = Foot(), AlbedoColor = new Color(0.12f, 0.12f, 0.12f, 0.8f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, RenderPriority = 1 }; var q = new PlaneMesh { Size = new Vector2(0.15f, 0.34f) }; for (int i = 0; i < _prints.Length; i++) Root.AddChild(_prints[i] = new MeshInstance3D { Name = "Print" + i, Mesh = q, MaterialOverride = sole, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _hiss = Drone("ev966_hiss.wav", new Vector3(0, 3, 7.8f), 24, 0);
        _cloud = new CpuParticles3D { Name = "Powder966", Position = new Vector3(0, h - 0.4f, Depth / 2), Emitting = false, Amount = 190, Lifetime = 2.6f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(2.6f, 0.05f, Depth / 2 - 0.6f), Direction = Vector3.Down, Spread = 28, InitialVelocityMin = 1.2f, InitialVelocityMax = 2.6f, DampingMin = 0.6f, DampingMax = 1f, Gravity = new Vector3(0, -0.4f, 0), AngleMin = 0, AngleMax = 360, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new QuadMesh { Size = Vector2.One * 1.5f, Material = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(ScpcbD.Core.GamePaths.Resolve("GFX\\smoke2.png")), AlbedoColor = new Color(0.8f, 0.82f, 0.8f, 0.3f), VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, CullMode = BaseMaterial3D.CullModeEnum.Disabled } }, ColorRamp = new Gradient { Offsets = new[] { 0f, 0.15f, 0.6f, 1f }, Colors = new[] { new Color(1, 1, 1, 0), Colors.White, new Color(1, 1, 1, 0.6f), new Color(1, 1, 1, 0) } } }; Root.AddChild(_cloud);
    }
    static Texture2D? _ft;
    /// <summary>A long bare foot with too few toes.</summary>
    static Texture2D Foot()
    {
        if (_ft != null) return _ft; const int X = 48, Y = 108; var img = Image.CreateEmpty(X, Y, false, Image.Format.Rgba8); float E(float x, float y, float cx, float cy, float rx, float ry) { float a = (x - cx) / rx, b = (y - cy) / ry; return Mathf.Clamp((1 - a * a - b * b) * 3, 0, 1); }
        for (int y = 0; y < Y; y++) for (int x = 0; x < X; x++) { float a = Mathf.Max(E(x, y, 23, 88, 10, 14), Mathf.Max(E(x, y, 27, 62, 8, 24), E(x, y, 24, 40, 15, 14))); a = Mathf.Max(a, Mathf.Max(E(x, y, 12, 17, 4.5f, 11), Mathf.Max(E(x, y, 24, 13, 4.5f, 12), E(x, y, 36, 18, 4.5f, 11)))); img.SetPixel(x, y, new Color(1, 1, 1, a)); } return _ft = ImageTexture.CreateFromImage(img);
    }

    void Blow() { if (_blow > 0) return; _blow = 6; _cloud.Emitting = true; Hear("ev966_blow.wav", new Vector3(0, 3, 7.8f), 28); if (Now == Phase.Running) After(0.7f, () => { bool any = false; foreach (var o in _it) if (o.S < 4) { o.S = 4; o.Act = 0; any = true; o.N.Call(true, 16); } if (any) Say("The powder settles on the floor, the desks, and on people who weren't there.", 4); }); }
    protected override void Idle(float dt) { _t += dt; if (_blow > 0) { _blow -= dt; if (_blow < 4.2f) _cloud.Emitting = false; } _hiss.Want = _blow > 4.2f ? 1 : 0; }
    protected override void Tell() { for (int i = 0; i < 3; i++) if (i < _it.Count && _it[i].S < 6) Send(i, _it[i].P.X, _it[i].N.HeldDust, _it[i].P.Z); else Send(i, 0, -1, 0); }
    protected override void Hears(bool running) { foreach (var n in Npc966.All) { if (!GodotObject.IsInstanceValid(n)) continue; int k = -1; var at = L(n.GlobalPosition); for (int i = 0; running && i < 3; i++) if (Told(i).Y >= 0 && new Vector2(at.X - Told(i).X, at.Z - Told(i).Z).Length() < 1.6f) k = i; n.HeldSeen(k >= 0, k >= 0 ? Told(k).Y : 0); } }
    protected override void Begin()
    {
        if (!A.GetChildren().OfType<Reflection>().Any()) A.AddChild(new Reflection { Name = "Reflection", Player = Player });   // (you, for the camera: the test wing has none without SCP-013)
        _away = _met = false; _it.Clear(); _st = 0; _cuts = 0; _next = 0; var use = Npc966.All.Where(n => Loose(A, n)).OrderBy(n => n.GlobalPosition.DistanceSquaredTo(Player.GlobalPosition)).Take(3).ToList();
        if (_test) while (use.Count < 3 && ScpcbD.Game.Events.EventSystem.Current is { } ev) { var n = ev.SpawnNpc<Npc966>(ToBlitz(W(In(use.Count - 1, 0.5f, 0.3f))), "SCP-966"); use.Add(n); _made.Add(n); }
        for (int i = 0; i < use.Count; i++) { var o = new One { N = use[i], P = PlayerInside ? In(i == 0 ? -1.3f : i == 1 ? 1.3f : 0.1f, i == 2 ? 0.2f : 0.6f) : Post(i, !Far) }; o.N.Held = true; o.N.HeldDust = 0; o.N.HeldAct = 0; o.N.HeldSpeed = 0; _it.Add(o); Put(o, PlayerLocal, 1); }
    }
    void Put(One o, Vector3 at, float k) { o.N.GlobalPosition = W(o.P + Vector3.Up * 0.3f); o.N.HeldFace(W(at), k); o.N.HeldSpeed = o.V; }
    void Walk(One o, Vector3 to, float v, float dt)
    {
        var d = (to - o.P) with { Y = 0 }; float l = d.Length(); o.V = Mathf.MoveToward(o.V, l < 0.15f ? 0 : v, dt * 4); if (l < 0.02f || o.V <= 0) return; var step = d / l * Mathf.Min(l, o.V * dt); foreach (var q in _it) if (q != o && q.S < 6 && q.P.DistanceTo(o.P) is > 0.01f and < 0.8f) step += (o.P - q.P).Normalized() * 0.6f * dt; o.P = o.S == 5 ? o.P + step : L(AnnexWorld.Step(A, W(o.P), W(o.P + step), step.Length(), 0.35f, 0.25f)) with { Y = 0 };
        if ((o.Step += o.V * dt) > 0.62f) { o.Step = 0; o.Foot = !o.Foot; if (Mathf.Abs(o.P.Z - Depth / 2) < 5.2f) { var p = _prints[_print++ % _prints.Length]; var s = new Vector3(d.Z, 0, -d.X) / l * (o.Foot ? 0.13f : -0.13f); p.Position = (o.P + s) with { Y = 0.0042f + 0.00005f * (_print % 40) }; p.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0); p.Scale = new Vector3(o.Foot ? 1 : -1, 1, 1); p.Visible = true; } }
    }

    /// <summary>Where each of them waits: along the wall to the sides of the door, so that whoever comes in walks in between them.</summary>
    Vector3 Post(int i, bool near) { float along = i == 2 ? 1.5f : 0.75f; return new Vector3(i == 0 ? -1.7f : i == 1 ? 1.7f : -2.5f, 0, near ? along : Depth - along); }
    /// <summary>Whoever goes out again is waited for: they stand on the screen, facing the door (the user found the monitors empty; 2026-12-30).</summary>
    protected override bool Stays => _it.Any(o => o.S < 4 && GodotObject.IsInstanceValid(o.N));
    bool _away, _met; int _lv;
    protected override bool Run(float dt, float ft)
    {
        if (!PlayerInside && _it.Any(o => o.S < 4)) { _away = true; T -= dt; }
        else if (_away && PlayerInside) { _away = false; Far = PlayerLocal.Z > Depth / 2; bool first = !_met; _met = true; if (T > 5) T = 5; _st = 0; foreach (var o in _it) if (o.S < 4) { o.S = 0; o.N.HeldAct = 0; } if (!first) Say("They're still there, on the screen. They waited.", 4); }
        float s0 = T - dt; bool At(float t) => s0 < t && T >= t; var me = PlayerLocal with { Y = 0 }; int n = _it.Count; bool nv = Player.WearingNightVision > 0; if (n == 0) return false; _next -= dt;
        if (At(1.2f)) Say("The monitor is on. It shows this corridor, and you, from in front.", 3.5f); if (At(4.8f)) { Say(nv ? "They're right behind you." : n > 1 ? $"There are {(n == 2 ? "two" : "three")} people standing behind you on the screen." : "There's somebody standing behind you on the screen.", 4); _it[0].N.Call(false, 10); _call = 3.5f; } if (At(8.8f)) Say("You're tired. You could lie down here. Just for a minute.", 4); if (At(12.5f)) { _st = 1; Say("Footprints are coming across the powder. Nobody's making them.", 4); }
        if (PlayerInside && _it.Any(o => o.S < 4 && o.P.DistanceTo(me) < 5)) { if (Player.Wearing714 == 0 && Player.WearingGasMask < 3 && Player.WearingHazmat < 3) { Player.BlinkEffect = Mathf.Max(Player.BlinkEffect, 1.6f); Player.BlinkEffectTimer = Mathf.Max(Player.BlinkEffectTimer, 4); Player.StaminaEffect = Mathf.Max(Player.StaminaEffect, 2); Player.StaminaEffectTimer = Mathf.Max(Player.StaminaEffectTimer, 4); if (T > 4 && Player.Stamina > 14) Player.Stamina -= 5 * dt; } }
        One? close = null; int gone = 0;
        for (int i = 0; i < n; i++)
        {
            var o = _it[i]; if (o.S == 6 || !GodotObject.IsInstanceValid(o.N) || o.N.Dead) { o.S = 6; gone++; continue; } var d = me - o.P; float l = d.Length(); if (o.S < 4 && (close == null || l < close.P.DistanceTo(me))) close = o; o.Cd -= dt; var look = me;
            if (_away && o.S < 4)
            {
                bool nearEnd = me.Z < Depth / 2; o.S = 0; o.N.HeldAct = 0; var post = Post(i, nearEnd); Walk(o, post, 1.3f, dt); Put(o, new Vector3(0, 0, nearEnd ? -2 : Depth + 2), 14); continue;
            }
            switch (o.S)
            {
                case 0:   // a few steps back, each to its own side, always between you and the way you came
                { var back = In(0, 0) - me; back = back.Length() > 1.4f ? back.Normalized() : (Far ? Vector3.Back : Vector3.Forward) * 0.4f; var side = new Vector3(back.Z, 0, -back.X); var goal = me + back * (2.1f + 0.35f * i) + side * (i == 0 ? -1.1f : i == 1 ? 1.1f : 0); if (T > 2) Walk(o, goal with { X = Mathf.Clamp(goal.X, -3.6f, 3.6f), Z = Mathf.Clamp(goal.Z, 0.3f, Depth - 0.3f) }, 1.5f, dt); if (_st == 1 && T > 12.5f + 1.6f * i) o.S = 1; break; }
                case 1: Walk(o, me, l > 1.6f ? 1.45f : 0.9f, dt); if (l < 1.05f && o.Cd <= 0 && _next <= 0 && PlayerInside) { o.S = 2; o.Act = 0; o.V = 0; o.N.HeldAct = 2; _next = 2.4f; o.N.Call(true, 12); } break;
                case 2:
                { float f0 = o.N.Frame; o.V = 0; o.Act += dt; if (o.Act - dt < 0.45f && o.Act >= 0.45f || o.Act - dt < 1.45f && o.Act >= 1.45f) { Sfx.Play3D(o.N, $"SFX\\General\\Slash{Rand(1, 2)}.ogg", 10); if (l < 1.25f && Player.KillTimer >= 0) { _cuts++; Player.HurtBy(ScpcbD.Player.DeathKind.Slash, W(o.P)).Injuries += Rnd(0.35f, 0.6f); Player.CameraShake = 5; if (_cuts == 1) Say("Something opens your sleeve, and the arm in it. There is nobody there.", 4); } } if (o.Act > 1.9f) { o.S = 3; o.Act = 0; o.N.HeldAct = 0; } break; }
                case 3: { o.Act += dt; var away = o.P - d.Normalized() * 1; Walk(o, away with { X = Mathf.Clamp(away.X, -3.6f, 3.6f), Z = Mathf.Clamp(away.Z, 0.3f, Depth - 0.3f) }, 1.3f, dt); if (o.Act > 2) { o.S = 1; o.Cd = 0.6f; } break; }
                case 4: o.V = 0; o.Act += dt; o.N.HeldAct = 1; o.N.HeldDust = Mathf.Min(1, o.Act * 2.2f); if (o.Act > 1.2f + 0.25f * i) { o.S = 5; o.N.HeldAct = 0; } break;
                case 5: { bool near = o.P.Z < Depth / 2; if (MathF.Abs(me.Z - o.P.Z) < 6) near = o.P.Z < me.Z; var door = new Vector3(0, 0, near ? -0.9f : Depth + 0.9f); if (Mathf.Abs(o.P.X) > 0.45f && (near ? o.P.Z < 1.6f : o.P.Z > Depth - 1.6f)) door.Z = near ? 0.9f : Depth - 0.9f; o.Act += dt; Walk(o, door, 3.4f, dt); look = door; if (o.P.Z < -0.6f || o.P.Z > Depth + 0.6f || o.Act > 9) { o.S = 6; o.N.LetGo(Gone()); continue; } break; }
            }
            // round them, not through them: they mustn't be shoved along
            if (o.S == 0) { var off = (o.P - me) with { Y = 0 }; float r = off.Length(); if (r < 1.0f && r > 0.01f) o.P = me + off / r * 1.0f; }
            Put(o, look, o.S == 5 ? 6 : 12);
        }
        // they click to each other, one at a time, whoever is about
        if ((_call -= dt) <= 0 && T > 5) { var who = _it.Where(o => o.S < 2 && GodotObject.IsInstanceValid(o.N)).ToList(); if (who.Count > 0) who[Rand(0, who.Count - 1)].N.Call(false, 9); _call = Rnd(3.5f, 6f); }
        if (gone == n) { Say("Grey shapes go out through the doorway on their toes. The corridor is only a corridor.", 4); return false; } return T < 46 && Player.KillTimer >= 0;
    }
    protected override void End(bool left) { foreach (var o in _it) if (o.S < 6 && GodotObject.IsInstanceValid(o.N)) o.N.LetGo(Gone()); _it.Clear(); }
    protected override void Again() { _test = false; foreach (var n in _made) if (GodotObject.IsInstanceValid(n)) n.QueueFree(); _made.Clear(); foreach (var p in _prints) p.Visible = false; }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("powder") && _it.Any(o => o.S == 1) && T > 16 && _blow <= 0) Blow(); if (arg.Contains("walk") && step == 14) to(5.6f); if (arg.Contains("leave")) { if (T > 9 && _lv == 0) { _lv = 1; Player.Teleport(W(new Vector3(0, 0.7f, -3)), 0); } else if (_lv is > 0 and < 9 && ++_lv == (arg.Contains("long") ? 99 : 8)) Player.Teleport(W(new Vector3(-0.5f, 0.7f, 5.4f)), Mathf.DegToRad(RootYawDeg + 180)); } if (arg.Contains("nv")) Player.WearingNightVision = 1; GD.Print($"[evtest] 966 {T:0.0}s st {_st} {string.Join(" | ", _it.Select(o => $"{o.S} {o.P:0.0} v {o.V:0.0} dust {o.N.HeldDust:0.0} fr {o.N.Frame:0} {o.N.HeldLayers}"))} cuts {_cuts} stam {Player.Stamina:0} inj {Player.Injuries:0.00}"); }
}
