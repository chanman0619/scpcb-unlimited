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
/// SCP-143 "The Bladewood Grove" (Kain Pathos Crow). User-approved card 2026-12-22. HCZ Level 4: an indoor garden of cherry trees whose
/// petals are glass and razors. When the air moves they fly, and everyone in the open is cut, unless in a suit from the locker or inside
/// the shelter. The fans can be switched from outside, which makes it a trap. The forge on the far side holds what the wood is good for: a
/// sword, and armour twice as good as a vest and weighs nothing. SCP-076-2 respects the sword.
/// </summary>
public sealed class Scp143 : AnnexModule
{
    public override string Number => "143";
    public override string Title => "The Bladewood Grove";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 13.6f;
    public override float Depth => 20f;
    public override int EntranceKey => 4;   // "Level 4 administrative clearance"

    const float H = 5.6f, Z1 = 3.6f; static readonly Vector3 Fan = new(3.0f, 0, Z1 - 0.62f); public const string Sword = "sword143", Armour = "armour143", Suit = "suit143";
    static readonly Vector3 Hut = new(-3.9f, 0, 11.4f), Forge = new(3.6f, 0, 18.7f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Vector3[] Trees = { new(-4.6f, 0, 6.2f), new(-1.9f, 0, 7.3f), new(2.3f, 0, 6.3f), new(5.0f, 0, 7.6f), new(-1.5f, 0, 10.6f), new(3.6f, 0, 10.2f), new(5.4f, 0, 12.4f), new(1.9f, 0, 13.2f), new(-4.9f, 0, 14.8f), new(-1.9f, 0, 14.6f), new(5.2f, 0, 15.6f), new(-3.3f, 0, 17.9f) };

    float _t, _gust, _next = 34, _wind, _sprink, _cutN; bool _fans = true, _forced; readonly Node3D[] _blades = new Node3D[3]; Node3D _needle = null!; GpuParticles3D _fly = null!, _fall = null!, _rain = null!; AudioStreamPlayer3D? _howl; DoorNode _inner = null!;
    // each player's own
    bool _suit; bool _worn => Player.Bladewood; float _hitT = -1; float _cut, _parries, _peace;
    static Scp143? _me;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.2f, 0.05f, 4.5f), new Vector3(0.2f, 1.9f, 11f));
    public override float? PhotoFov => 62;
    public static void RegisterItems() { void R(string n, string t, int s) => ItemTemplates.Register(n, t, "annexgen:" + t, "annexgen:icon:" + t, "", 1f / Units.BlitzToMeters).Snd(s); R("Bladewood Sword", Sword, 2); R("Bladewood Armour", Armour, 2); R("Cut-Proof Suit", Suit, 2); }

    public override void Build()
    {
        _me = this; Bleeding.Clear(); float hw = Width / 2; var con = AnnexKit.Mat("concretewall.jpg"); Shell(AnnexKit.Mat("concretefloor.jpg"), con, AnnexKit.Mat("concrete.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, AnnexKit.Mat("metalpanels.jpg"), new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 5.4f, 3.2f, 0.9f, 2.4f, true)); _inner = Door(new Vector3(0, 0, Z1), 0, 0);
        // turf, a gravel path to the forge
        Kit.Box(new Vector3(0, 0.02f, (Z1 + Depth) / 2 + 0.06f), new Vector3(Width - 0.02f, 0.04f, Depth - Z1 - 0.16f), AnnexKit.Mat("forestfloor.jpg", new Color(1.9f, 2.1f, 1.5f)), 0.5f, true);
        var gr = AnnexKit.Mat("gravel.jpg"); Vector3[] path = { new(0, 0, 4.3f), new(0.3f, 0, 8.2f), new(0.9f, 0, 11.6f), new(-0.2f, 0, 15.2f), new(1.6f, 0, 17.3f), new(3.2f, 0, 17.6f) }; Ribbon(path, 0.64f, gr);
        foreach (float z in new[] { 6.4f, 10.6f, 14.8f }) foreach (int s in new[] { -1, 1 }) Kit.Light(new Vector3(s * 3.4f, H - 0.3f, z), new Color(1f, 0.95f, 0.84f), 3.24f, 10.5f); foreach (int s in new[] { -1, 1 }) Kit.Light(new Vector3(s * 3.4f, H - 0.3f, 1.8f), new Color(0.9f, 0.95f, 1f), 4.2f, 9.5f); Kit.Light(Forge + new Vector3(0, 1.25f, -0.3f), new Color(1f, 0.45f, 0.15f), 2.16f, 4.4f, false, false);
        for (int i = 0; i < Trees.Length; i++) { Model("tree143_" + i % 3, Trees[i] with { Y = 0.04f }, i * 77); Kit.Collider(Trees[i] + Vector3.Up * 1.2f, new Vector3(0.36f, 2.4f, 0.36f)); }
        Model("hut143", Hut with { Y = 0.04f }, 0, true); Model("forge143", Forge with { Y = 0.04f }, 0, true); Model("bench143", new Vector3(0.6f, 0.04f, 19.4f), 0, true);
        { var sw = Item("Bladewood Sword", Sword, new Vector3(-0.08f, 1.0f, 19.23f)); Turn(sw, -90); Sent(sw); }; { var ar = Item("Bladewood Armour", Armour, new Vector3(1.17f, 1.0f, 19.42f)); Turn(ar, 6); Sent(ar); };
        // three fans high on the far wall
        for (int i = 0; i < 3; i++) { var f = Model("fan143", new Vector3(-4.4f + i * 3.2f, 4.3f, Depth - 0.005f), 0); _blades[i] = (Node3D)f.FindChild("Blades", true, false)!; }
        foreach (float x in new[] { -2.4f, 2.4f }) { AnnexMesh.Cyl(Root, new Vector3(x, H - 0.24f, (Z1 + Depth) / 2), 0.035f, Depth - Z1 - 0.3f, AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.44f), 0.6f), new Vector3(90, 0, 0), 14); for (int i = 0; i < 6; i++) AnnexMesh.Cyl(Root, new Vector3(x, H - 0.31f, 5.2f + i * 2.6f), 0.045f, 0.06f, AnnexMesh.Solid(new Color(0.5f, 0.38f, 0.2f), 0.5f), null, 16, 0.02f); }
        // petals on the ground, under the trees
        var rng = new Random(143); float U() => (float)rng.NextDouble(); for (int m = 0; m < 2; m++) { var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = AnnexModels16b.Petal, InstanceCount = 420 }; for (int i = 0; i < 420; i++) { var t0 = Trees[rng.Next(Trees.Length)]; float a = U() * Mathf.Tau, q = U() * 2.3f; var p = new Vector3(Mathf.Clamp(t0.X + Mathf.Cos(a) * q, -hw + 0.1f, hw - 0.1f), 0.056f + U() * 0.01f, Mathf.Clamp(t0.Z + Mathf.Sin(a) * q, Z1 + 0.3f, Depth - 0.15f)); mm.SetInstanceTransform(i, new Transform3D(Basis.FromEuler(new Vector3(-1.45f + U() * 0.3f, U() * 6.3f, 0)), p)); } Root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = AnnexModels16b.PetalMat(m) }); }
        // blown petals and the sprinklers' rain stop at the walls, the hut, the forge and the trees (user 2026-12-25: they flew out of the
        // room and through the hut), so they're GPU particles, which can collide
        float zn = Z1 + WallT / 2, zm = (zn + Depth) / 2, zl = Depth - zn; void Stop(Vector3 at, Vector3 size) => Root.AddChild(new GpuParticlesCollisionBox3D { Size = size, Position = at });
        const float Th = 2; foreach (int k in new[] { -1, 1 }) Stop(new Vector3(k * (hw + Th / 2), H / 2, zm), new Vector3(Th, H + 2 * Th, zl + 2 * Th));
        Stop(new Vector3(0, H / 2, zn - Th / 2), new Vector3(Width + 2 * Th, H + 2 * Th, Th)); Stop(new Vector3(0, H / 2, Depth + Th / 2), new Vector3(Width + 2 * Th, H + 2 * Th, Th));
        Stop(new Vector3(0, 0.045f - Th / 2, zm), new Vector3(Width + 2 * Th, Th, zl + 2 * Th)); Stop(new Vector3(0, H + Th / 2, zm), new Vector3(Width + 2 * Th, Th, zl + 2 * Th));
        Stop(Hut + new Vector3(0, 1.16f, 0), new Vector3(2.22f, 2.32f, 2.22f));   // (the open doorway too: it's the one safe place)
        Stop(Forge + new Vector3(0, 0.45f, 0), new Vector3(1.3f, 0.9f, 0.9f)); foreach (var t in Trees) Stop(t + Vector3.Up * 1.2f, new Vector3(0.3f, 2.4f, 0.3f));
        GpuParticles3D Blow(int n, float life, Mesh mesh, Material mat, Vector3 at, float size, ParticleProcessMaterial m) { m.EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box; var c = new GpuParticles3D { Amount = n, Lifetime = life, DrawPass1 = mesh, MaterialOverride = mat, ProcessMaterial = m, Position = at, FixedFps = 60, CollisionBaseSize = size, LocalCoords = true, Emitting = false, VisibilityAabb = new Aabb(new Vector3(-hw, -at.Y, zn - at.Z), new Vector3(Width, H, zl)) }; Root.AddChild(c); return c; }
        GpuParticles3D Petals(int n, float life, Vector3 dir, float v0, float v1, float g) => Blow(n, life, AnnexModels16b.BlownPetal, AnnexModels16b.PetalMat(0), new Vector3(0, 2.2f, (Z1 + Depth) / 2), 0.03f, new ParticleProcessMaterial { EmissionBoxExtents = new Vector3(hw - 0.4f, 1.3f, (Depth - Z1) / 2 - 0.5f), Direction = dir, Spread = 28, InitialVelocityMin = v0, InitialVelocityMax = v1, Gravity = new Vector3(0, -g, 0), ParticleFlagRotateY = true, AngleMin = 0, AngleMax = 360, AngularVelocityMin = -300, AngularVelocityMax = 300, ScaleMin = 0.8f, ScaleMax = 1.5f, CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid, CollisionFriction = 0.15f, CollisionBounce = 0.2f });
        _fly = Petals(3600, 1.1f, Vector3.Forward, 7, 12, 1); { var fm = (ParticleProcessMaterial)_fly.ProcessMaterial; fm.ScaleMin = 1; fm.ScaleMax = 2; } _fall = Petals(26, 5, Vector3.Down, 0.2f, 0.5f, 0.12f); _fall.Emitting = true;
        _rain = Blow(420, 0.9f, new BoxMesh { Size = new Vector3(0.006f, 0.1f, 0.006f) }, new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.8f, 0.9f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha }, new Vector3(0, H - 0.4f, (Z1 + Depth) / 2), 0.04f, new ParticleProcessMaterial { EmissionBoxExtents = new Vector3(hw - 0.8f, 0.05f, 7), Direction = Vector3.Down, Spread = 6, InitialVelocityMin = 4, InitialVelocityMax = 5.5f, CollisionMode = ParticleProcessMaterial.CollisionModeEnum.HideOnContact });
        // the airlock: suits, the gauge, the switch
        Model("locker143", new Vector3(-hw + 0.3f, 0, 1.9f), -90, true); ClickBox(new Vector3(-hw + 0.55f, 1.1f, 1.9f), new Vector3(0.12f, 0.7f, 0.7f), 2f, () => { if (Inv.Slots.Any(s => s?.Data.TempName == Suit)) { Say("You have one. The others are for the others.", 4); return; } if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; } Inv.PickItem(Item("Cut-Proof Suit", Suit, PlayerLocal + Vector3.Up * 0.3f)); Say("A heavy grey suit, stitched with something that catches the light. Use it to put it on.", 5); });
        var ga = WallMount(Model("gauge143", new Vector3(1.4f, 1.62f, Z1 - WallT / 2 - 0.003f), 0), "143 gauge"); _needle = (Node3D)ga.FindChild("Needle", true, false)!; Model("console", Fan, 0, true); ConsoleScreen(Fan, 0, "VENTILATION", () => (_fans ? "FANS: TIMER\n" : "FANS: OFF\n") + (_gust > 0 ? "WIND: DANGER" : _forced ? "WIND: STARTING" : "WIND: CALM")); ClickBox(Fan + new Vector3(0, 1.0f, -0.1f), new Vector3(0.85f, 0.2f, 0.35f), 2.2f, Switch);
        WallMount(Kit.Plate("WHEN THE NEEDLE MOVES,\nBE IN THE HUT.", new Vector3(1.4f, 2.12f, Z1 - WallT / 2 - 0.004f), 180, 0.62f, AnnexPlates.Style.Danger), "143 hut"); Model("desk", new Vector3(hw - 0.55f, 0, 1.4f), 90, true); Turn(Doc("Document SCP-143", DocText, new Vector3(hw - 0.6f, 0.79f, 0.92f)), -86); Turn(Doc("Testing Log 143", TestLog, new Vector3(hw - 0.67f, 0.79f, 1.6f)), -94); CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Depth - 0.45f), 325, 28, 0, new Vector3(hw - 0.4f, 0.78f, 1.8f), -90); _howl = Loop(AnnexMesh.AssetPath("wind092.wav"), new Vector3(0, 2.5f, 13), 26, -60);
        AnnexEffects.Debuffs.Add(() => _suit ? ("suit", "Cut-proof suit", false, 1) : null);
    }

    void Switch() { A.Ui.ShowDialog("VENTILATION", "Fans in the grove: " + (_fans ? "on the timer." : "off."), new[] { "Run them now", _fans ? "Turn them off" : "Back to the timer", "Leave it" }, i => { if (i == 0) { _forced = true; _next = 4; Say("Behind the glass the needle lifts. Four seconds.", 4); } else if (i == 1) { _fans = !_fans; _next = 30; if (!_fans) { _gust = 0; _forced = false; } } if (i is 0 or 1) Sound("SFX\\Interact\\Button.ogg", Fan + new Vector3(0, 1.0f, -0.2f), 5); }); }

    bool Garden(Vector3 l) => InsideLocal(l) && l.Z > Z1 + 0.15f; bool Sheltered(Vector3 l) => Mathf.Abs(l.X - Hut.X) < 1.05f && Mathf.Abs(l.Z - Hut.Z) < 1.05f;
    /// <summary>A strip laid along a smooth line through the points, a little uneven at the edges, rounded off at both ends.</summary>
    void Ribbon(Vector3[] p, float half, StandardMaterial3D m)
    {
        const int Per = 14; var c = new System.Collections.Generic.List<Vector3>(); Vector3 At(int i) => p[Mathf.Clamp(i, 0, p.Length - 1)];
        for (int i = 0; i + 1 < p.Length; i++) for (int j = 0; j < Per; j++) c.Add(At(i).CubicInterpolate(At(i + 1), At(i - 1), At(i + 2), j / (float)Per)); c.Add(p[^1]);
        var nz = new FastNoiseLite { Seed = 143, Frequency = 0.6f }; var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles); float run = 0; int n = c.Count;
        for (int i = 0; i < n; i++)
        {
            if (i > 0) run += c[i].DistanceTo(c[i - 1]); var d = (c[Mathf.Min(i + 1, n - 1)] - c[Mathf.Max(i - 1, 0)]).Normalized(); var side = new Vector3(d.Z, 0, -d.X); float e = Mathf.Min(i, n - 1 - i) / 6f, w = half * (e >= 1 ? 1 : Mathf.Sqrt(1 - (1 - e) * (1 - e)));
            foreach (int k in new[] { -1, 1 }) { var q = c[i] + side * k * w * (1 + 0.14f * nz.GetNoise2D(run * 2.4f, k * 40)); q.Y = 0.0455f; s.SetNormal(Vector3.Up); s.SetUV(new Vector2(q.X, q.Z) * 0.8f); s.AddVertex(q); }
        }
        for (int i = 0; i + 1 < n; i++) foreach (int q in new[] { 0, 1, 2, 1, 3, 2 }) s.AddIndex(i * 2 + q); AnnexMesh.Inst(s.Commit(), m, Root);
    }
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; Bleed(dt); bool was = _gust > 0;
        if (_gust > 0) { if ((_gust -= dt) <= 0) { _next = Rnd(42, 80); if (Log) GD.Print("[143] calm"); } } else if (_fans || _forced) { _next -= dt; if (_next <= 0) { _gust = Rnd(9, 14); _forced = false; if (Log) GD.Print("[143] gust"); } }
        float want = _gust > 0 ? 1 : (_fans || _forced) && _next < 4 ? 0.35f : 0; _wind = Mathf.MoveToward(_wind, want, dt * 0.8f); Look(dt); if (_gust > 0 != was) { _fly.Emitting = _gust > 0; } _sprink += dt; bool wet = _sprink % 240 > 215 && _gust <= 0; if (_rain.Emitting != wet) _rain.Emitting = wet;
        if (_wind < 0.8f || (_cutN += dt) < 0.8f) return; _cutN = 0; foreach (var h in NpcHuman.All.ToList()) { if (!GodotObject.IsInstanceValid(h) || h.IsDead || ScpAttack.Immune(h)) continue; var l = L(h.GlobalPosition); if (!Garden(l) || Sheltered(l)) continue; h.Hurt(13); h.Fear = 100; if (h.IsDead && Log) GD.Print($"[143] {h.DisplayName} cut to pieces"); if (Rng.Next(3) == 0) Decals.SpawnOnFloor(h, Rand(15, 16), h.GlobalPosition, 0.1f); }
    }
    void Look(float dt) { foreach (var b in _blades) b.RotateZ(dt * (0.4f + _wind * 16)); _needle.RotationDegrees = new Vector3(0, 0, 130 - 250 * Mathf.Clamp(_wind + 0.03f * Mathf.Sin(_t * 9) * _wind, 0, 1)); if (_howl != null) _howl.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, _wind * 0.9f)); }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; _peace = Mathf.Max(0, _peace - dt); if (_suit && !Inv.Slots.Any(s => s?.Data.TempName == Suit)) _suit = false; if (_suit) AnnexEffects.SpeedThisTick(0.72f); if (Player.KillTimer < 0) { _suit = false; _hitT = -1; return; }
        if (_worn) Brush(dt);
        if (_hitT >= 0)
        {
            float was = _hitT; _hitT += dt; if (was < AnnexHeldView.Raised - 0.06f && _hitT >= AnnexHeldView.Raised - 0.06f) { _swing = (_swing + 1 + Rng.Next(2)) % 3; if (Sfx.Play3D(Player, AnnexMesh.AssetPath($"swing143_{_swing}.wav"), 11, 0.9f) is { } au) au.PitchScale = Rnd(0.94f, 1.06f); }
            if (_hitT >= AnnexHeldView.Lands) { _hitT = -1; if (Armed(Player)) Strike(); }
        }
        var l = PlayerLocal; if (!Garden(l) || Sheltered(l)) return; if (_wind > 0.2f && _wind < 0.8f && _cut <= 0) { _cut = 6; Say("The leaves start to ring, very faintly, like a drawer of glasses. The hut. Now.", 4); } _cut -= dt; if (_wind < 0.8f) return; if (_suit) { if (_cut <= 0) { _cut = 5; Say("They patter on the suit like hail on a tin roof.", 4); } return; }
        Player.Injuries += dt * (_worn ? 0.1f : 0.36f); Player.Bloodloss += dt * (_worn ? 0.8f : 3f); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.2f); A.Ui.Vignette(new Color(0.4f, 0, 0.05f), 0.45f); if (_cut <= 0) { _cut = 1.1f; Sfx.Play2D(Player, "SFX\\General\\Slash1.ogg", 0.5f); Player.HurtBy(DeathKind.Default, W(new Vector3(0, 2, Depth))); if (Log) GD.Print($"[143] cut: injuries {Player.Injuries:0.0}"); } if (Player.Injuries > 4) Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 was in the grove when the fans came on. The remains can be collected when the wind drops, which should be in a couple of days.\"");
    }

    public override bool UseItem(ItemNode it)
    {
        switch (it.Data.TempName)
        {
            case Suit: _suit = !_suit; Say(_suit ? "You climb into the suit. It weighs about what you'd expect." : "You climb out of the suit.", 4); return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- what it's made into

    /// <summary>A bullet on bladewood (PlayerController.Shot): where it hits is what it would be in a ballistic vest, and it does half
    /// as much (user 2026-12-25).</summary>
    public static void BulletOn(PlayerController p, string death)
    {
        int at = Rng.Next(8); float hurt = at < 5 ? Mathf.Lerp(0.1f, 0.5f, Rng.NextSingle()) : at < 7 ? Mathf.Lerp(0.8f, 1.2f, Rng.NextSingle()) : Mathf.Lerp(1.2f, 1.6f, Rng.NextSingle());
        p.Injuries += hurt * 0.5f; if (at is < 5 or 7) p.Stamina *= 0.5f; p.CameraShake = Mathf.Max(p.CameraShake, 2);
        if (Messages.Timer < 64 * 4) Messages.Show(at < 5 ? "A bullet rings off the armour. You'll have the bruise for a while." : at < 7 ? "A bullet finds the gap below the skirt of the armour and cuts your leg." : "A bullet glances off the collar of the armour, and takes some of your neck with it.", 70 * 6);
        if (p.Injuries >= 5 && Rng.Next(3) == 0) p.Kill(death); p.Injuries = Mathf.Min(p.Injuries, 4); Sfx.Play3D(p, AnnexMesh.AssetPath("clang128.wav"), 10, 0.5f); Sfx.Play2D(p, "SFX\\General\\BulletHit.ogg", 0.6f);
    }

    // every edge of the armour is a blade: whoever comes up against it is cut, and goes on bleeding (user 2026-12-25)
    sealed class Wound { public float Left, Since, Tick, Rate; }
    static readonly Dictionary<Node3D, Wound> Bleeding = new(); const float Bleeds = 8, PerSec = 4, Gash = 12, GashRate = 7; float _brush;

    /// <summary>What the sword leaves behind: a wound that empties somebody in a quarter of a minute (user 2026-12-25: "major bleed").
    /// Another cut keeps it open. Toys and furniture have nothing to bleed.</summary>
    static void Open(Node3D n) { if (n is ScpBody { Number: "137" or "121" }) return; if (Log) GD.Print($"[143] {n.Name} bleeds badly"); Bleeding[n] = new Wound { Left = Gash, Rate = GashRate, Tick = 1, Since = 9 }; }

    void Brush(float dt)
    {
        _brush = Mathf.Max(0, _brush - dt); var g = Player.GlobalPosition; bool Near(Node3D n, float r) { var d = n.GlobalPosition - g; return Mathf.Abs(d.Y) < 1.5f && d.X * d.X + d.Z * d.Z < r * r; }
        void Cut(Node3D n)
        {
            if (Bleeding.TryGetValue(n, out var w) && (w.Rate > PerSec || w.Since < 1.2f)) { w.Since = w.Rate > PerSec ? w.Since : 0; w.Left = Mathf.Max(w.Left, Bleeds); return; }   // (still pressed against it: one cut, bleeding on)
            Bleeding[n] = new Wound { Left = Bleeds, Tick = 1, Rate = PerSec }; Sfx.Play3D(n, "SFX\\General\\Slash1.ogg", 8, 0.5f); Drain(n, 6); if (Log) GD.Print($"[143] the armour cuts {n.Name}");
            if (_brush <= 0) { _brush = 45; Say("Somebody comes up against you, and comes away bleeding. Every edge on this armour is a blade.", 5); }
        }
        foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && !ScpAttack.Immune(h) && !h.InParty && Near(h, 0.78f) && ScpcbD.World.VisualStreamer.VisibleInTree(h)) Cut(h);
        foreach (var m in NpcMtf.All.ToList()) if (GodotObject.IsInstanceValid(m) && !m.IsDead && Near(m, 0.78f) && ScpcbD.World.VisualStreamer.VisibleInTree(m)) Cut(m);
        foreach (var c in IMeleeable.All.ToList()) if (c.Body is { } n && GodotObject.IsInstanceValid(n) && c.Alive && c is IShootable && ScpAttack.Allows(c.ScpNumber) && c.ScpNumber != "121" && Near(n, 0.9f) && ScpcbD.World.VisualStreamer.VisibleInTree(n)) Cut(n);
    }
    static void Drain(Node3D n, float d)
    {
        switch (n) { case NpcHuman h: h.Hurt(d, false); break; case NpcMtf m: if (m.Health > d) m.Health -= d; else m.TakeBullet(d); break; case IShootable s: s.Shot(d); break; }
    }
    static void Bleed(float dt)
    {
        foreach (var (n, w) in Bleeding.ToList())
        {
            if (!GodotObject.IsInstanceValid(n) || (w.Left -= dt) <= 0 || n is NpcHuman { IsDead: true } or NpcMtf { IsDead: true } or IMeleeable { Alive: false }) { Bleeding.Remove(n); continue; }
            w.Since += dt; if ((w.Tick -= dt) > 0) continue; bool bad = w.Rate > PerSec; w.Tick = bad ? 0.5f : 1; Drain(n, w.Rate * w.Tick); if (GodotObject.IsInstanceValid(n)) Decals.SpawnOnFloor(n, Rand(15, 16), n.GlobalPosition + new Vector3(Rnd(-0.2f, 0.2f), 0, Rnd(-0.2f, 0.2f)), bad ? Rnd(0.1f, 0.2f) : Rnd(0.05f, 0.11f));
        }
    }

    public static bool Armed(PlayerController p) => p.Inv?.SelectedItem?.Data.TempName == Sword;

    /// <summary>SCP-076-2 strikes at somebody holding the sword: blades meet. True: no harm done. After enough of it he's satisfied.</summary>
    public static bool Duel(PlayerController p, Node3D able)
    {
        if (_me is not { } m) return false; using var __f = Players.FocusOn(p); if (m._peace > 0) return true; if (!Armed(p)) return false; bool facing = (-p.Camera.GlobalBasis.Z).Dot((able.GlobalPosition - p.GlobalPosition).Normalized()) > 0.45f; if (!facing || Rng.NextDouble() > 0.86) { m._parries = Mathf.Max(0, m._parries - 1); return false; }
        AnnexHeldView.Slash(p, true); Sfx.Play3D(p, AnnexMesh.AssetPath("clang128.wav"), 26); NpcHuman.Noise(p.GlobalPosition, 16); p.CameraShake = Mathf.Max(p.CameraShake, 3.5f); p.Stamina = Mathf.Max(0, p.Stamina - 12); m._parries++; if (Log) GD.Print($"[143] parry {m._parries}"); if (m._parries >= 7) { m._parries = 0; m._peace = 240; Say("He steps back and lowers his blade. He's smiling. Able: \"Good. Again, some time.\" He doesn't look at you after that.", 8); if (Log) GD.Print("[143] able is satisfied"); } else if (m._parries == 1) Say("The blades meet. He looks at yours, and then, for the first time, at you.", 5); return true;
    }

    float _sw; int _swing;
    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Sword) return false; float now = Time.GetTicksMsec() / 1000f; if (now - _sw < 0.66f && now >= _sw) return true; _sw = now; AnnexHeldView.Slash(Player); _hitT = 0; return true;
    }

    /// <summary>The blade comes down: raised for a moment first (AnnexHeldView.Kendo), so the cut lands a quarter of a second after the click.</summary>
    void Strike()
    {
        var cam = Player.Camera; var eye = cam.GlobalPosition; var fwd = -cam.GlobalBasis.Z; Node3D? hit = null; float best = 0.66f;
        foreach (var n in NpcHuman.All.Cast<Node3D>().Concat(NpcMtf.All).Concat(IMeleeable.All.OfType<ScpBody>())) { if (!GodotObject.IsInstanceValid(n) || !ScpcbD.World.VisualStreamer.VisibleInTree(n) || n is NpcHuman { IsDead: true } or NpcMtf { IsDead: true } or ScpBody { Alive: false }) continue; var d = n.GlobalPosition + Vector3.Up * (n is ScpBody b ? b.Height * 0.6f : 0.4f) - eye; if (d.Length() > 2.35f) continue; float k = fwd.Dot(d.Normalized()); if (k > best && AnnexWorld.Clear(A, eye, eye + d * 0.8f)) { best = k; hit = n; } }
        if (hit == null) return; Sfx.Play3D(hit, "SFX\\General\\Slash1.ogg", 12); if (Log) GD.Print($"[143] sword hits {hit.Name}"); switch (hit) { case NpcHuman h: if (ScpAttack.NumberOf(h) is { } no) ScpAttack.Attempt(no); if (!ScpAttack.Immune(h)) { h.TakeHit(null, false, Player.GlobalPosition); h.Hurt(58); Decals.SpawnOnFloor(h, Rand(15, 16), h.GlobalPosition, 0.22f); Open(h); } else Say("It rings, and doesn't bite.", 3); break; case NpcMtf m: m.TakeBullet(45); Open(m); NpcHuman.PlayerHostile = 70 * 20; break; case ScpBody b: b.Shot(65); if (b.Alive) Open(b); break; }
    }

    public override void JoinerTick(float ft) { float dt = ft / 70f; _t += dt; Look(dt); }
    public override string[] Afflictions => new[] { "_suit" };
    public override string[] PerPlayer => new[] { "_brush", "_suit", "_hitT", "_cut", "_parries", "_peace", "_sw" };
    public override void SaveLive(Dictionary<string, string> into) => into["Annex143.s"] = FormattableString.Invariant($"{(_fans ? 1 : 0)};{_next:0}");
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex143.s", out var s) || s.Split(';') is not { Length: 2 } f) return; _fans = f[0] == "1"; _next = Mathf.Max(8, float.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture)); }
    public override string Describe() => $"wind {_wind:0.00} gust {_gust:0} next {_next:0} fans {_fans} worn {_worn} suit {_suit} parries {_parries} peace {_peace:0} injuries {Player.Injuries:0.0} blood {Player.Bloodloss:0} at {PlayerLocal:0.0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 143 {arg}: {s}"); _tst++; void Go(Vector3 l, float y = 180) => Player.Teleport(W(l + new Vector3(0, 0.75f, 0)), Mathf.DegToRad(RootYawDeg + y)); ItemNode Get(string n, string t) { Inv.PickItem(Item(n, t, PlayerLocal + Vector3.Up)); return Inv.Slots.First(s => s?.Data.TempName == t)!; }
        switch (arg)
        {
            case "gust": case "suit": case "hut": case "armour": if (_tst == 1) { Go(arg == "hut" ? Hut : new Vector3(0.5f, 0, 9)); _next = 2; if (arg == "suit") UseItem(Get("Cut-Proof Suit", Suit)); if (arg == "armour") { Get("Bladewood Armour", Armour); Inv.SelectedItem = null; Player.WearingVest = PlayerController.BladewoodVest; } } if (_tst % 5 == 0) P(Describe()); break;
            case "npc": if (_tst == 1) { Go(new Vector3(1.5f, 0, 1.6f)); _forced = true; _next = 1; _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0.5f, 0, 9), 0, "D-1430"); } if (_tst % 6 == 0) P(Describe() + $" hp {_tn!.Health:0} dead {_tn.IsDead}"); break;
            case "sword": if (_tst == 1) { _fans = false; _gust = 0; Go(new Vector3(0.5f, 0, 8.2f)); _tn = Human(NpcHuman.Kind.Guard, new Vector3(0.5f, 0, 9.6f), 0, "Guard T"); _tn.State = 99; Inv.SelectedItem = Get("Bladewood Sword", Sword); } if (_tst == 3) HeldClick(Inv.SelectedItem!); if (_tst is > 2 and < 20) { P($"hp {_tn!.Health:0} dead {_tn.IsDead}"); } break;
            case "wear":   // put on and off the way a vest is: used from the inventory, held until it's on
                if (_tst == 1) { _fans = false; Go(new Vector3(1.5f, 0, 1.6f)); PlayerController.TestHold = true; foreach (var o in Inv.Slots.ToArray()) if (o != null) AnnexVoid.RemoveItem(A, o); Inv.PickItem(Item("Bladewood Armour", Armour, PlayerLocal + Vector3.Up)); }
                if (_tst % 6 == 0) P($"holding {Inv.SelectedItem?.Data.TempName ?? "-"} state {Inv.Slots.FirstOrDefault(s => s != null)?.Data.State:0} vest {Player.WearingVest} bladewood {Player.Bladewood} open slots {Inv.OpenSlots} pockets {Inv.Slots.Skip(10).Count(s => s != null)} msg {Messages.Text}");
                if (_tst == 13) { for (int i = 0; i < 12; i++) Inv.PickItem(Item("Coin", "coin", PlayerLocal + Vector3.Up)); Inv.SelectedItem = Inv.Slots.First(s => s?.Data.TempName == Armour); P($"pockets filled {Inv.Slots.Skip(10).Count(s => s != null)}"); Inv.OnUsed(); }
                break;
            case "shot": if (_tst == 1) { _fans = false; Go(new Vector3(1.5f, 0, 1.6f)); { Get("Bladewood Armour", Armour); Inv.SelectedItem = null; Player.WearingVest = PlayerController.BladewoodVest; } } if (_tst == 3) { foreach (int v in new[] { 1, PlayerController.BladewoodVest }) { double sum = 0; const int N = 3000; Player.WearingVest = v; for (int i = 0; i < N; i++) { Player.Injuries = 0; Player.Shot(1, false, "test"); sum += Player.Injuries; } Player.Injuries = 0; P($"vest {v}: {sum / N:0.000} a bullet, melee x{Player.Through(0.6f):0.00}"); } } break;
            case "touch": if (_tst == 1) { _fans = false; Go(new Vector3(1.5f, 0, 1.6f)); Player.WearingVest = PlayerController.BladewoodVest; Get("Bladewood Armour", Armour); Inv.SelectedItem = null; _tn = Human(NpcHuman.Kind.ClassD, new Vector3(1.5f, 0, 2.2f), 0, "D-1431"); _tn.State = 99; } if (_tst == 6) _tn!.GlobalPosition = W(new Vector3(-2.5f, 0.7f, 1.6f)); if (_tst % 3 == 0) P($"hp {_tn!.Health:0} dead {_tn.IsDead} apart {_tn.GlobalPosition.DistanceTo(Player.GlobalPosition):0.00} bleeding {Bleeding.Count}"); break;
            case "duel": if (_tst == 1) { _fans = false; Go(new Vector3(0.5f, 0, 8.2f)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0.5f, 0, 9.4f), 0, "Able stand-in"); _tn.State = 99; Inv.SelectedItem = Get("Bladewood Sword", Sword); } if (_tst is > 2 and < 16) P($"parried {Duel(Player, _tn!)} parries {_parries} peace {_peace:0}"); break;
        }
    }

    const string DocText = @"Item #: SCP-143

Object Class: Euclid

Special Containment Procedures: SCP-143 is a plantation of some 300 trees in a closed valley. Twelve of them are kept here, indoors, for study. They're watered twice a day by sprinkler. Nobody enters without Level 4 clearance, or stands under them without protective gear. Nobody is to be inside when they shed.

Description: The trees look like Japanese cherries. They bear no fruit and grow only from cuttings.

The petals are pale pink, faintly translucent, and feel like smooth glass. The edges are as sharp as razors.

Wood and petals are harder than almost anything known. They stand up to 1800 degrees. They're fifteen percent lighter than aluminium, and still they bend as wood does. At about 1500 degrees two pieces can be joined. They make excellent armour, and excellent blades.

The first trees grew in Nara and were kept by a family of swordsmiths, who called them jinki no kodachi: the Bladewood Grove. The family still looks after them. The government says there are no trees.

Document 143-A: We lost three staff today. They were picking up petals when a gust came through. It stayed windy all day. We'll fetch what's left when it drops.";
    const string TestLog = @"TESTING LOG 143

- Suit, layered, stitched with petal thread: holds. Heavy.
- Ordinary clothing: does not hold.
- Shelter hut: holds. Fits four who like each other.
- The fans were put in to dry the leaves after watering. They run on a timer. WHY do they run on a timer?
- They can be switched from out here. It has been pointed out what that amounts to.

FORGE. At the far end, because the smoke has to go out that way. Mr. A. has finished the breastplate: 9 mm at four metres, no mark. He has also made the other thing. It took him a year. He asks that it be used by somebody who'll stand still.

- Shown to SCP-076-2 through glass. SCP-076-2 bowed. We hadn't known that it did that.";
}
