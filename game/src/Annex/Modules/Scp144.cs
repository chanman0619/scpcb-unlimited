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
/// SCP-144 "Tibetan Rope to Heaven" (FritzWillie). User-approved card 2026-12-22. EZ Level 2. A length cut from the rope goes straight up
/// by itself out of an open shaft, and doesn't stop at the roof. You can climb it: thin air, cold, sway, and a grip that gives out. Knots to
/// rest on, and you can slide down any time. Let go and that's that. Whoever reaches the Summit doesn't come back: an ending of its own. In
/// co-op that is one player's ending, as at the gates. The climb is a set far below the module (Realm).
/// </summary>
public sealed class Scp144 : AnnexModule
{
    public override string Number => "144";
    public override string Title => "Tibetan Rope to Heaven";
    public override string Zone => "EZ";
    public override string ObjectClass => "Safe";
    public override float Width => 9f;
    public override float Depth => 10f;
    public override int EntranceKey => 2;   // no clearance given: Safe default, Level 2
    public override Aabb? Realm => new Aabb(new Vector3(-62, -262, -54), new Vector3(124, 122, 124));

    const float H = 4.2f, Tall = 100, Speed = 0.62f, Knot = 6f; const string O2 = "oxygen144", Gloves = "gloves144";
    static readonly Vector3 Foot = new(0, 0, 6.6f), Base = new(0, -256, 6.6f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    // each player's own: how high (metres of rope), grip, air, cold; hands on it at all
    bool _on, _slide, _done; float _h, _grip = 1, _air = 1, _cold, _bottle, _say, _cool, _hand;
    float _t; Node3D _stars = null!, _sky = null!; bool _out; (float, float, Color, Color, float)? _saved;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.9f, -0.1f, 4.9f), new Vector3(0, 0.75f, 6.6f));
    public override float? PhotoFov => 50;
    public static void RegisterItems() { ItemTemplates.Register("Oxygen Bottle", O2, "annexgen:oxygen144", "annexgen:icon:oxygen144", "", 1f / Units.BlitzToMeters).Snd(2); ItemTemplates.Register("Climbing Gloves", Gloves, "annexgen:gloves144", "annexgen:icon:gloves144", "", 1f / Units.BlitzToMeters).Snd(0); }

    /// <summary>What the altimeter would say: the last knots are a great deal further apart than the first.</summary>
    static float Altitude(float h) => 4300 + 34700 * Mathf.Pow(h / Tall, 2.3f);

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.88f, 0.84f, 0.76f)); Shell(AnnexKit.Mat("wood.jpg", new Color(0.7f, 0.55f, 0.42f)), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(-2.6f, H - 0.2f, 7.6f), new Color(1f, 0.92f, 0.78f), 1.5f, 7f); Kit.Light(new Vector3(0, H - 0.2f, 2.3f), new Color(1f, 0.92f, 0.78f), 1.76f, 8.6f); Kit.Light(Foot + new Vector3(0, H - 0.35f, 0), new Color(0.72f, 0.84f, 1f), 2.56f, 8.0f, false, false);
        // the shaft: a square of somewhere else in the ceiling
        Kit.Box(Foot + new Vector3(0, H - 0.012f, 0), new Vector3(1.9f, 0.012f, 1.9f), new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.8f, 0.88f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, 1f, false); var rim = AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.32f), 0.7f); foreach (int s in new[] { -1, 1 }) { Kit.Box(Foot + new Vector3(s * 1.0f, H - 0.09f, 0), new Vector3(0.12f, 0.17f, 2.12f), rim, 1f, false); Kit.Box(Foot + new Vector3(0, H - 0.09f, s * 1.0f), new Vector3(1.87f, 0.17f, 0.12f), rim, 1f, false); }
        // where the rope goes in: a darker place in the light, with no edge to it (user 2026-12-25)
        Dim(Root, Foot + new Vector3(0, H - 0.024f, 0), 1.35f, 0.92f, 1); AnnexFx.Steam(Root, Foot + new Vector3(0, H - 0.5f, 0), new Vector3(0.8f, 0.1f, 0.8f), 40, 0.12f); Model("mount144", Foot, 0, true); Rope(Root, Foot + new Vector3(0, 0.2f, 0), H - 0.22f); ClickBox(Foot + new Vector3(0, 1.3f, 0), new Vector3(0.2f, 0.9f, 0.2f), 2f, Grab);
        Model("coil144", new Vector3(-2.7f, 0, 8.6f), 0); Model("desk", new Vector3(hw - 0.55f, 0, 4.6f), 90, true); Turn(Doc("Document SCP-144", DocText, new Vector3(hw - 0.6f, 0.79f, 4.12f)), -86); Turn(Doc("Observer's Log", Observer, new Vector3(hw - 0.67f, 0.79f, 4.8f)), -94);
        Model("bench144", new Vector3(-hw + 0.45f, 0, 4.4f), -90, true); for (int i = 0; i < 3; i++) Turn(Item("Oxygen Bottle", O2, new Vector3(-hw + 0.4f, 1.0f, 3.95f + i * 0.28f)), -90 + i * 7); Turn(Item("Climbing Gloves", Gloves, new Vector3(-hw + 0.5f, 1.0f, 5.0f)), -82); WallMount(Kit.Plate("ONE CLIMBER AT A TIME.\nREST ON THE KNOTS.\nYOU MAY COME DOWN WHENEVER YOU LIKE.", new Vector3(-1.95f, 1.75f, WallT + 0.004f), 0, 0.95f, AnnexPlates.Style.White), "144 climb"); CamFeed(new Vector3(-hw + 0.4f, H + CamFlush, Depth - 0.4f), 325, 28, 0, new Vector3(hw - 0.4f, 0.78f, 5.0f), -90);
        if (!Annex.PhotoMode) Climb();
    }

    static void Rope(Node3D to, Vector3 at, float len) { var m = AnnexMesh.Solid(new Color(0.55f, 0.45f, 0.29f), 1f); for (int k = 0; k < 3; k++) { int n = Mathf.Clamp((int)(len * 5), 12, 420); var p = new List<Vector3>(); for (int i = 0; i <= n; i++) { float y = len * i / n, a = y * 9 + k * Mathf.Tau / 3; p.Add(at + new Vector3(Mathf.Cos(a) * 0.008f, y, Mathf.Sin(a) * 0.008f)); } AnnexMesh.Tube(to, p.ToArray(), _ => 0.0095f, m, n, 6); } }

    /// <summary>The way up: the rope, its knots, two mountains going down past you, the mist between them, the stars, and the rock.</summary>
    void Climb()
    {
        _sky = new Node3D { Name = "Climb144" }; Root.AddChild(_sky); Rope(_sky, Base, 21); foreach (var q in _sky.GetChildren()) if (q is MeshInstance3D o) for (int i = 1; i < 5; i++) AnnexMesh.Inst(o.Mesh, o.MaterialOverride, _sky, new Vector3(0, i * 21, 0));   // five lengths, one mesh (load time)
        var hemp = AnnexMesh.Solid(new Color(0.48f, 0.38f, 0.24f), 1f); for (float y = Knot; y < Tall - 1; y += Knot) AnnexMesh.Ball(_sky, Base + new Vector3(0, y, 0), 0.055f, hemp, new Vector3(1, 1.3f, 1));
        foreach (var (x, z, r, h, k) in new[] { (-38f, 22f, 27f, 60f, 1), (36f, 34f, 31f, 72f, 2), (12f, -42f, 26f, 44f, 3), (-32f, -34f, 23f, 35f, 4), (46f, -14f, 20f, 38f, 5) }) Mountain(Base + new Vector3(x, -6, z), r, h, k);
        // the monastery's floor, down there
        AnnexMesh.Cyl(_sky, Base + new Vector3(0, -0.3f, 0), 5.5f, 0.5f, AnnexKit.Mat("concretefloor.jpg"), null, 40); Clouds(); _below = Dim(_sky, Base, 3.4f, 0.85f, -5); _above = Dim(_sky, Base, 9f, 0.6f, -5); Kit.Collider(Base + new Vector3(0, -6.5f, 0), new Vector3(110, 1, 110));   // the ground a fall ends on
        // the stars; and, over the last of the rope, the edge of a rock
        _stars = new Node3D { Visible = false }; _sky.AddChild(_stars); var rng = new Random(144); var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); for (int i = 0; i < 900; i++) { float u = (float)rng.NextDouble() * 2 - 1, a = (float)rng.NextDouble() * Mathf.Tau, q = Mathf.Sqrt(1 - u * u); var d = new Vector3(q * Mathf.Cos(a), u, q * Mathf.Sin(a)); var s = d.Cross(Mathf.Abs(u) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var v = s.Cross(d); float z = 0.05f + (float)Math.Pow(rng.NextDouble(), 6) * 0.13f; var c = Colors.White.Lerp(i % 3 == 0 ? new Color(1f, 0.82f, 0.62f) : new Color(0.66f, 0.8f, 1f), (float)rng.NextDouble()); var p = d * 52; foreach (var w in new[] { p + s * z, p + v * z, p - s * z, p - s * z, p - v * z, p + s * z }) { st.SetColor(c); st.AddVertex(w); } }
        AnnexMesh.Inst(st.Commit(), new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true }, _stars);
        Summit(Base + new Vector3(9.5f, Tall + 5, 0)); Rope(_sky, Base + new Vector3(0, 104.5f, 0), 1.5f); _sky.AddChild(new OmniLight3D { Position = Base + new Vector3(-6, Tall - 6, -7), LightColor = new Color(1f, 0.97f, 0.9f), LightEnergy = 12f, OmniRange = 40 });
    }
    /// <summary>A ridged peak, snow lying where it can: high up, and not on the steep faces.</summary>
    void Mountain(Vector3 at, float r, float h, int seed)
    {
        var nz = new FastNoiseLite { Seed = seed * 31, NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex, Frequency = 0.03f, FractalType = FastNoiseLite.FractalTypeEnum.Ridged, FractalOctaves = 5 }; const int N = 60; float Hgt(float x, float z) { float d = Mathf.Sqrt(x * x + z * z) / r; float b = Mathf.Pow(Mathf.Max(0, 1 - d), 1.18f); return h * b * (0.88f + 0.2f * nz.GetNoise2D(x + seed * 50, z)) + (nz.GetNoise2D(x * 2.3f, z * 2.3f + 90) * 1.6f) * Mathf.Min(1, b * 3); }
        Vector3 P(int i, int j) { float x = (i / (float)N * 2 - 1) * r, z = (j / (float)N * 2 - 1) * r; return new Vector3(x, Hgt(x, z), z); } var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            if (a.Y <= 0.01f && b.Y <= 0.01f && c.Y <= 0.01f) return; foreach (var p in new[] { a, b, c }) { const float e = 0.5f; var n = new Vector3(Hgt(p.X - e, p.Z) - Hgt(p.X + e, p.Z), 2 * e, Hgt(p.X, p.Z - e) - Hgt(p.X, p.Z + e)).Normalized(); float snow = Mathf.SmoothStep(0.3f, 0.52f, p.Y / h + 0.35f * nz.GetNoise2D(p.X * 3, p.Z * 3)) * Mathf.SmoothStep(0.17f, 0.3f, n.Y + 0.12f * nz.GetNoise2D(p.X * 5 + 40, p.Z * 5)); float sun = 0.55f + 0.45f * Mathf.Max(0, n.Dot(new Vector3(-0.5f, 0.6f, -0.62f))); var c0 = new Color(0.25f, 0.26f, 0.3f).Lerp(new Color(0.88f, 0.92f, 0.98f), snow) * sun; c0.A = 1; s.SetColor(c0); s.SetNormal(n); s.AddVertex(p); }
        }
        for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { var a = P(i, j); var b = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1); Tri(a, b, c); Tri(a, c, d); } var m = AnnexMesh.Inst(s.Commit(), new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled }, _sky); m.Position = at;
    }
    /// <summary>The rock the rope is tied to: a lump of the world with a flat top, lit by a sun with nothing in front of it.</summary>
    void Summit(Vector3 at)
    {
        const int R = 56, G = 84; var nz = new FastNoiseLite { Seed = 144, Frequency = 0.16f, FractalType = FastNoiseLite.FractalTypeEnum.Ridged, FractalOctaves = 5 }; var sun = new Vector3(-0.62f, 0.05f, -0.78f).Normalized();
        Vector3 P(float th, float ph) { var n = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)); var q = n * 9; float k = 1 + 0.17f * nz.GetNoise3D(q.X, q.Y, q.Z); var v = new Vector3(q.X, q.Y * (q.Y > 0 ? 0.28f : 0.72f), q.Z * 0.92f) * k; return v; }
        var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i <= R; i++) for (int j = 0; j <= G; j++)
        {
            float th = Mathf.Clamp(Mathf.Pi * i / R, 0.002f, Mathf.Pi - 0.002f), ph = Mathf.Tau * j / G; const float e = 0.03f; var p = P(th, ph); var n = (P(th, ph + e) - P(th, ph - e)).Cross(P(Mathf.Min(th + e, Mathf.Pi - 0.001f), ph) - P(Mathf.Max(th - e, 0.001f), ph)).Normalized(); if (n.Dot(p) < 0) n = -n;
            float l = 0.16f + 0.95f * Mathf.Max(0, n.Dot(sun)); var c = new Color(0.55f, 0.51f, 0.47f).Lerp(new Color(0.34f, 0.32f, 0.32f), 0.5f + 0.5f * nz.GetNoise3D(p.X * 3, p.Y * 6, p.Z * 3)) * l; c.A = 1; s.SetColor(c); s.SetNormal(n); s.AddVertex(p);
        }
        for (int i = 0; i < R; i++) for (int j = 0; j < G; j++) { int k = i * (G + 1) + j; foreach (int q in new[] { k, k + 1, k + G + 1, k + 1, k + G + 2, k + G + 1 }) s.AddIndex(q); }
        AnnexMesh.Inst(s.Commit(), new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled }, _sky).Position = at;
    }
    /// <summary>The sea of cloud: many thin torn layers, thickest in the middle, none with an edge you can see.</summary>
    void Clouds()
    {
        const int T = 256; var px = new byte[4][];
        System.Threading.Tasks.Parallel.For(0, 4, k =>   // written as bytes, not pixel by pixel through the engine (load time)
        {
            using var nz = new FastNoiseLite { Seed = 144 + k, Frequency = 0.012f, FractalOctaves = 5 }; var b = new byte[T * T * 4]; System.Array.Fill(b, (byte)255);
            for (int y = 0; y < T; y++) for (int x = 0; x < T; x++) { float e = Mathf.SmoothStep(1f, 0.62f, new Vector2(x - T / 2f, y - T / 2f).Length() / (T / 2f)); b[(y * T + x) * 4 + 3] = e <= 0 ? (byte)0 : (byte)(Mathf.SmoothStep(-0.25f, 0.45f, nz.GetNoise2D(x * 1.6f, y * 1.6f)) * e * 255); }
            px[k] = b;
        });
        for (int k = 0; k < 14; k++)
        {
            if (k < 4) { var im = Image.CreateFromData(T, T, false, Image.Format.Rgba8, px[k]); im.GenerateMipmaps(); _cloud[k] = ImageTexture.CreateFromImage(im); }
            float h = k / 13f, y0 = 7 + h * 17, dens = 0.5f * Mathf.Sin(Mathf.Pi * (h * 0.8f + 0.15f)) + 0.12f; var m = new StandardMaterial3D { AlbedoTexture = _cloud[k % 4], AlbedoColor = new Color(0.8f, 0.85f, 0.92f).Lerp(new Color(0.97f, 0.98f, 1f), h) with { A = dens }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, RenderPriority = k - 20 };
            AnnexMesh.Inst(new PlaneMesh { Size = new Vector2(120, 120) }, m, _sky).Transform = new Transform3D(new Basis(Vector3.Up, k * 2.1f), Base + new Vector3(0, y0, 0));
        }
    }
    static Texture2D? _dimTex; MeshInstance3D _below = null!, _above = null!;
    /// <summary>A soft dark patch round the rope: the hole it comes out of below, and the one it goes into above.</summary>
    static MeshInstance3D Dim(Node3D to, Vector3 at, float size, float dark, int order)
    {
        if (_dimTex == null) { const int T = 128; var im = Image.CreateEmpty(T, T, false, Image.Format.Rgba8); for (int x = 0; x < T; x++) for (int y = 0; y < T; y++) { float q = new Vector2(x - T / 2f + 0.5f, y - T / 2f + 0.5f).Length() / (T / 2f); im.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(1f, 0.18f, q))); } im.GenerateMipmaps(); _dimTex = ImageTexture.CreateFromImage(im); }
        var m = AnnexMesh.Inst(new PlaneMesh { Size = Vector2.One * size }, new StandardMaterial3D { AlbedoTexture = _dimTex, AlbedoColor = new Color(0.025f, 0.035f, 0.05f, dark), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = true, RenderPriority = order }, to); m.Position = at; return m;
    }
    readonly Texture2D[] _cloud = new Texture2D[4];

    // ---------------------------------------------------------------- the climb

    void Grab()
    {
        if (_on || _cool > 0) return; if (Player.Injuries > 2.5f) { Say("Not with these arms. You'd get as far as the ceiling.", 4); return; } foreach (var q in Players.All) if (q != Player) { bool busy; using (Players.FocusOn(q)) busy = _on; if (busy) { Say("The rope is humming. There's somebody on it.", 4); return; } }
        A.Ui.ShowDialog("SCP-144", "A finger's breadth of hemp, going straight up out of a steel plate and into the light. It isn't tied to anything up there. It's perfectly taut.", new[] { "Climb", "Leave it" }, i => { if (i != 0 || _on) return; _on = true; _slide = _done = false; _h = 1.5f; _grip = _air = 1; _cold = 0; _bottle = 0; _hand = Stroke; _say = 5; Player.Crouch = false; Hold(); Say("FORWARD to climb, SPRINT to climb faster and tire faster. Stop at a knot to rest. CROUCH to slide down.", 8); if (Log) GD.Print($"[144] {Player.Slot} starts up"); });
    }
    float Sway(float s) => Mathf.Sin(_t * 0.62f + s) * Mathf.Clamp(_h / 45, 0, 1) * 0.32f;
    void Hold() { Player.GlobalPosition = W(Base + new Vector3(Sway(0), _h, -0.34f + Sway(1.7f))); Player.Velocity = Vector3.Zero; Player.DropSpeed = 0; }
    void Off(bool dead) { _on = _slide = false; _cool = 2; if (!dead) Player.Teleport(W(Foot + new Vector3(0, 0.7f, -1.1f)), Mathf.DegToRad(RootYawDeg)); }
    /// <summary>Where you hang to rest on the nearest knot: the knot in front of your face, in both fists. (It used to count from your
    /// middle, so stopping with a knot in front of you was no rest at all: user 2026-12-25.)</summary>
    float Rest => Mathf.Clamp(Mathf.Round((_h + Reach) / Knot), 1, Mathf.Floor((Tall - 1) / Knot)) * Knot - Reach;
    const float Reach = 0.75f;

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; _cool = Mathf.Max(0, _cool - dt); if (_done && Player.KillTimer < 0) { Hold(); return; } if (!_on) return; if (Player.KillTimer < 0) { _on = false; return; } float thin = Mathf.Clamp((_h - 22) / 70, 0, 1); bool gl = Gloved, up = Player.ForwardHeld && !_slide, near = Mathf.Abs(_h - Rest) < 1.1f, knot = near && !up && !_slide; Player.NoStepsUntil = Time.GetTicksMsec() + 200; if (Player.Crouch) { Player.Crouch = false; _slide = !_slide; if (_slide) Say("You let it run through your hands.", 3); }
        if (_slide) { _h -= dt * 7.5f; if ((_hand += dt) > 0.42f) { _hand = 0; Rasp("ropeslide144", 1, 0.75f); } _grip = Mathf.Max(0.2f, _grip - dt * (gl ? 0.01f : 0.04f)); if (!gl) Player.Injuries = Mathf.Min(2.4f, Player.Injuries + dt * 0.03f); }
        else if (up && _grip > 0) { bool fast = Player.SprintHeld;   // sprint: hand over hand, 1.7 times as fast, and more than twice as hard on the grip (user 2026-12-25)
            _h += dt * (fast ? 1.7f : 1) * Speed * (0.72f + 0.28f * _air) * 1.4f * (1 - 0.7f * Mathf.Cos(_hand / Stroke * Mathf.Tau)); _grip -= dt * (fast ? 2.3f : 1) * (gl ? 0.03f : 0.043f) * (1 + thin * 0.7f + _cold * 0.5f); if ((_hand += dt * (fast ? 1.65f : 1)) >= Stroke) { _hand -= Stroke; Rasp("ropegrab144", 4, 0.8f); if (Rng.Next(4) == 0) Rasp("ropecreak144", 3, 0.5f); } } else { if (_hand is > 0 and < Stroke * 0.6f) Rasp("ropegrab144", 4, 0.45f); _hand = Stroke; if (knot) _h = Mathf.MoveToward(_h, Rest, dt * 0.9f); if (Rng.NextDouble() < dt * 0.22f) Rasp("ropecreak144", 3, 0.6f); _grip += dt * (knot ? 0.2f : -0.018f) * (knot ? 1 - 0.55f * _cold : 1); } _grip = Mathf.Min(_grip, 1);
        if (_bottle > 0) { _bottle -= dt; _air = Mathf.Min(1, _air + dt * 0.3f); if (_bottle <= 0) Say("The bottle hisses out. You let it drop, and don't hear it land.", 5); } else _air = Mathf.Clamp(_air + dt * (thin < 0.04f ? 0.2f : -0.0165f * thin), 0, 1); _cold = Mathf.Clamp(_cold + dt * (thin > 0.1f ? 0.008f : -0.05f), 0, 1); if (_air < 0.35f) { ScpcbD.Player.Drinks.BlurTimer = Mathf.Max(ScpcbD.Player.Drinks.BlurTimer, 40); _grip -= dt * 0.045f * (1 - _air); }
        A.Ui.Progress($"{Altitude(_h):N0} m   {(knot ? "RESTING ON A KNOT   " : near && up ? "KNOT: STOP TO REST   " : "")}GRIP" + (_air < 0.99f ? $"   AIR {_air * 100:0}%" : ""), Mathf.Clamp(_grip, 0, 1)); A.Ui.Vignette(_air < 0.5f ? Colors.Black : new Color(0.7f, 0.85f, 1f), Mathf.Max((0.5f - _air) * 1.5f, _cold * 0.3f)); if (_grip < 0.25f) Player.CameraShake = Mathf.Max(Player.CameraShake, 1.4f * (1 - _grip * 4));
        if ((_say -= dt) < 0) { _say = Rnd(17, 26); Say(_grip < 0.35f ? "Your forearms are stone. The next knot. Stop at the next knot." : _air < 0.4f ? "Breathing doesn't seem to do anything. If you've a bottle, now." : Lines[Mathf.Clamp((int)(_h / Tall * Lines.Length), 0, Lines.Length - 1)], 6); }
        if (_h <= 1.2f) { Off(false); Say("The floor, and a ceiling with a hole in it. Your hands won't quite open.", 5); if (Log) GD.Print("[144] back down"); return; } if (_grip <= 0) { Off(true); if (Log) GD.Print($"[144] fell from {_h:0}"); Player.KillAs(DeathKind.Default, null, $"\"Subject D-9341 let go of SCP-144 at about {Altitude(_h):N0} metres. He came back down through the ceiling some minutes later. The observer has asked for a different desk.\""); return; }
        if (_h >= Tall && !_done) { _done = true; _on = false; if (Log) GD.Print("[144] the summit"); WorldState.EndingNotes.Add("SCP-144: you climbed the rope to the end. It goes over the edge of a rock, and there was somebody there to give you a hand up. The observer logged the rope as going slack for one second, and then taut again. The monks say that everybody who went up will come back one day, and know more. They've added a name."); WorldState.SelectedEnding = "SCP-144"; Player.KillAs(DeathKind.Vanish, null, "A hand comes down over the edge of the rock.\n\nYou take it."); return; }
        Hold();
    }
    const float Stroke = 0.85f; void Rasp(string n, int of, float vol) => Sfx.Play2D(Player, AnnexMesh.AssetPath(of == 1 ? n + ".wav" : $"{n}_{Rng.Next(of)}.wav"), vol);
    static readonly string[] Lines = { "The hole in the ceiling was a good deal deeper than the ceiling.", "Mist. Your sleeves are wet with it. Somewhere underneath, a bell.", "The mist is below you now, flat and white, with two mountains standing in it.", "The mountains are lower than you are. You stop looking at them.", "Nothing moves up here but the rope, and you.", "It's the middle of the day and there are stars.", "You can hear your own blood. There's nothing else to hear.", "Far up there's an edge. The rope goes over it. You had thought that it would be tied." };
    public override bool UseItem(ItemNode it) { if (it.Data.TempName == O2) { if (!_on && Scp151.Breathe(it, "oxygen")) return true; if (!_on) { Say("Twelve breaths, says the label. Better kept for up there.", 4); return true; } if (_bottle > 0) return true; AnnexVoid.RemoveItem(A, it); _bottle = 24; Sfx.Play2D(Player, "SFX\\Interact\\PickItem2.ogg", 0.7f); Say("You get the mask between your teeth, one-handed. The black at the edges goes back where it came from.", 5); return true; } if (it.Data.TempName == Gloves)
        {
            // worn, not held (user 2026-12-25: "just have them equipable by using them"): the item keeps it (State), so it's saved with it
            bool on = it.Data.State <= 0; foreach (var o in Inv.Slots) if (o?.Data.TempName == Gloves) o.Data.State = 0; it.Data.State = on ? 1 : 0; Inv.SelectedItem = null; Sfx.Play2D(Player, "SFX\\Interact\\PickItem0.ogg", 0.7f);
            Say(on ? "You pull the gloves on. Old leather, resin in the palms: they'll hold where your hands wouldn't." : "You pull the gloves off, a finger at a time. They'd rather stay.", 4); return true;
        }
        return false;
    }
    bool Gloved => Inv.Slots.Any(s => s?.Data.TempName == Gloves && s.Data.State > 0);

    // the air out there, as this machine's own player sees it
    void Air()
    {
        var l = Players.Local is { } p ? L(p.GlobalPosition) : Vector3.Zero; bool up = l.Y is < -130 and > -270 && Mathf.Abs(l.X) < 60 && Mathf.Abs(l.Z) < 70; if (CbAtmosphere.Instance is not { } a) return; if (up && !_out) { _saved = a.Outdoor; _out = true; } if (!up) { if (_out) { a.Outdoor = _saved; _out = false; _stars.Visible = false; } return; }
        float h = Mathf.Clamp((l.Y - Base.Y) / Tall, 0, 1); var c = new Color(0.74f, 0.8f, 0.86f).Lerp(new Color(0.3f, 0.5f, 0.8f), Mathf.Clamp((h - 0.12f) / 0.3f, 0, 1)).Lerp(new Color(0.006f, 0.008f, 0.02f), Mathf.Clamp((h - 0.42f) / 0.36f, 0, 1)); float far = Mathf.Lerp(16, 130, Mathf.Clamp((h - 0.06f) / 0.3f, 0, 1)); a.Outdoor = (far * 0.12f, far, c, new Color(0.62f, 0.68f, 0.78f).Lerp(new Color(0.3f, 0.3f, 0.34f), h), 60); Players.Local!.NoStepsUntil = Time.GetTicksMsec() + 200;
        // both holes keep pace with you through the mist, and are lost once the sky itself is dark
        float seen = 1 - Mathf.SmoothStep(0.42f, 0.7f, h); _above.Position = Base with { Y = Mathf.Min(l.Y + 34, Base.Y + Tall - 2) }; _below.Position = Base with { Y = Mathf.Max(l.Y - 26, Base.Y + 0.02f) }; ((StandardMaterial3D)_above.MaterialOverride).AlbedoColor = new Color(0.025f, 0.035f, 0.05f, 0.6f * seen); _above.Visible = _below.Visible = seen > 0.01f; ((StandardMaterial3D)_below.MaterialOverride).AlbedoColor = new Color(0.025f, 0.035f, 0.05f, 0.8f * seen);
        _stars.Visible = h > 0.46f; _stars.Position = l;
    }
    public override void Tick(float ft) { _t += ft / 70f; if (!Annex.PhotoMode) Air(); }
    public override void JoinerTick(float ft) { _t += ft / 70f; Air(); }

    public override string[] PerPlayer => new[] { "_on", "_slide", "_done", "_h", "_grip", "_air", "_cold", "_bottle", "_say", "_cool", "_hand" };
    public override string[] Afflictions => new[] { "_on", "_h", "_grip", "_air", "_cold" };
    public override string Describe() => $"on {_on} h {_h:0.0} ({Altitude(_h):0} m) grip {_grip:0.00} air {_air:0.00} cold {_cold:0.00} slide {_slide} bottle {_bottle:0} at {PlayerLocal:0.0} out {_out}";

    int _tst;
    public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 144 {arg}: {s}"); _tst++; if (_tst == 1) Player.Teleport(W(Foot + new Vector3(0, 0.7f, -1.2f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst == 2) { P(A.PressAt(W(Foot + new Vector3(0, 1.3f, 0)))); A.Ui.CloseDialog(); _on = true; _h = arg == "summit" ? 99.8f : arg == "fall" ? 40 : 20; _grip = arg == "fall" ? 0.1f : 0.8f; _air = 1; Hold(); }
        switch (arg)
        {
            case "climb": case "summit": if (_tst > 2 && _on) { _h += 0.3f; } if (_tst % 4 == 0) P(Describe() + $" kill {Player.KillTimer:0} ending {WorldState.SelectedEnding}"); break;
            case "fall": if (_tst > 2 && _on && _tst < 20) _grip -= 0.02f; if (_tst % 4 == 0) P(Describe() + $" kill {Player.KillTimer:0}"); break;
            case "knot": if (_tst == 3) { _h = 23.6f; _grip = 0.4f; } if (_tst > 2) P(Describe() + $" rest at {Rest:0.00}"); break;
            case "gloves":
                if (_tst == 3) { var g = Item("Climbing Gloves", Gloves, PlayerLocal + Vector3.Up); Inv.PickItem(g); P($"carried {Inv.Slots.Contains(g)} worn {Gloved}"); }
                if (_tst is 4 or 11 or 18) { if (_tst != 4) { var g = Inv.Slots.First(s => s?.Data.TempName == Gloves)!; Inv.SelectedItem = g; Inv.OnUsed(); P($"used: worn {Gloved} marked {Inv.IsWorn(g)} in hand {Inv.SelectedItem != null}"); } _h = 8; _grip = 1; Input.ActionPress("move_forward"); }
                if (_tst is 8 or 15 or 22) { P($"worn {Gloved}: {1 - _grip:0.000} grip for {_h - 8:0.0} m"); Input.ActionRelease("move_forward"); }
                if (_tst == 23) { var g = Inv.Slots.First(s => s?.Data.TempName == Gloves)!; Inv.SelectedItem = g; Inv.OnUsed(); bool w = Gloved; Inv.DropItem(g); P($"worn {w}, dropped: state {g.Data.State} worn {Gloved}"); } break;
            case "pace": if (_tst is 3 or 9) { _h = 6; _grip = 1; Input.ActionPress("move_forward"); KeyBinds.TestSprint = _tst == 9; } if (_tst is 8 or 14) P($"{(_tst == 8 ? "steady" : "fast")}: {_h - 6:0.0} m for {1 - _grip:0.00} grip"); if (_tst == 14) { Input.ActionRelease("move_forward"); KeyBinds.TestSprint = false; } break;
            case "look": if (_tst > 2) { _h = 20; _grip = 1; } break;
            case "slide": if (_tst == 4) Player.Crouch = true; if (_tst % 3 == 0) P(Describe()); break;
            case "air": if (_tst == 3) { _h = 92; _air = 0.2f; Inv.PickItem(Item("Oxygen Bottle", O2, PlayerLocal + Vector3.Up)); } if (_tst == 8) UseItem(Inv.Slots.First(s => s?.Data.TempName == O2)!); if (_tst % 4 == 0) P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-144

Object Class: Safe

Special Containment Procedures: SCP-144 needs one observer, to report on its condition. It is looked after by the monks of the monastery it rises from. Air traffic is kept 70 km away.

The length in this room was cut off at the bottom, with their leave, when the knot was last moved. It went up as soon as it was let go of. It has been bolted down since.

Description: SCP-144 is a thin, taut hemp rope, 1.2 cm across, tied to a ring of jade in the temple floor. It goes straight up. The other end is at about 39 km ('the Summit'), where it runs over the edge of a rock some hundreds of metres wide. Nobody has been able to photograph the far side.

It is about 1400 years old. No rope can carry its own weight over such a length.

It has been rising: about 180 cm a year, and getting faster.

Several times a year a monk climbs a few hundred metres. In all that time only one person has been killed. Several have not come back down. The monks don't count those as the same thing.

Addendum: Six Class D were offered their freedom for reaching the Summit. Four came back, short of breath. One came back quickly. One has not yet returned.";
    const string Observer = @"OBSERVER'S LOG

Mon. Rope taut.
Tue. Rope taut.
Wed. Rope taut. Mist from the hole. I put a bucket under it.

Thu. A visiting monk. He looked at our piece for a long time, and asked where it goes. I said, through the ceiling. He asked if I had LOOKED.

Fri. I looked. It goes on.

Tips, from the four who came down:
 - There's a knot every so often. Hang off it and let your arms come back. Don't rest anywhere else, it isn't rest.
 - You can go hand over hand, if you're in a hurry. Your arms won't thank you.
 - Resin gloves. On the bench.
 - Past the second mountain there isn't enough air. Two bottles, and don't start the first too early.
 - If you've had enough, just slide. Nobody minds.
 - Don't let go to look at your watch.

Sat. Rope went slack for one second at 14:02. Then taut.
Sat. I've decided not to write down what I think that was.";
}
