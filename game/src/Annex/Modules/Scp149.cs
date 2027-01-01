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
/// SCP-149 "The Blood Flies" (Arlecchino). User-approved card 2026-12-22. HCZ Level 4, an insect laboratory behind an airlock. The box is
/// cracked and the tape doesn't hold for ever: a cloud of small flies that comes to warmth, breath and blood. You hear it first. One bite in
/// two takes; about five minutes later there are more flies. Spray, an extinguisher, smoke, cold and a shut door stop them, a hazmat suit
/// keeps them off. Protocol 42-Charlie seals and gasses this part of the zone, with everything in it. Shown as a dark cloud and coughing.
/// </summary>
public sealed partial class Scp149 : AnnexModule
{
    public override string Number => "149";
    public override string Title => "The Blood Flies";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 8.4f;
    public override float Depth => 11f;
    public override int EntranceKey => 4;   // Keter: the article names no clearance; the approved card says Level 4

    public const string Can = "spray149"; const float H = 3f, Z1 = 3.1f, Fatal = 300, NpcFatal = 150, GasReach = 40; const int Cap = 4, Bursts = 10;
    static readonly Vector3 Box = new(0.6f, 0, 8.4f), Lever = new(3.4f, 1.35f, Z1 - 0.07f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    sealed class Swarm { public Node3D N = null!; public CpuParticles3D P = null!; public AudioStreamPlayer3D? S; public AnnexWorld.Walker W = new(); public Vector3 At; public bool On; public float Hp, Bite, Life, Shy; public Vector3 Wander; public float WanderT; }
    readonly List<Swarm> _sw = new(); readonly Dictionary<ulong, float> _npc = new(); readonly List<(DoorNode d, bool locked)> _sealed = new(); float _t, _tape = -1, _gas = -1; Node3D _tapeN = null!, _handle = null!; DoorNode _inner = null!; OmniLight3D _red = null!; AudioStreamPlayer3D? _hum;
    // each player's own
    float _inf = -1, _cue; int _stage;
    public override string[] Afflictions => new[] { "_inf" };
    public override string[] PerPlayer => new[] { "_inf", "_cue", "_stage" };
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.35f, 0.1f, 6.6f), new Vector3(0.62f, 1.34f, 8.4f));
    public override float? PhotoFov => 27;
    public override IEnumerable<Vector3>? LooseBodies => _sw.Where(s => s.On).Select(s => s.At);
    public static void RegisterItems() => ItemTemplates.Register("Insect Spray", Can, "annexgen:spray149", "annexgen:icon:spray149", "", 1f / Units.BlitzToMeters).Snd(1);

    public override void Build()
    {
        float hw = Width / 2; var tile = AnnexKit.Mat("whitewall.jpg", new Color(0.78f, 0.84f, 0.82f)); Shell(AnnexKit.Mat("concretefloor.jpg", new Color(0.85f, 0.9f, 0.88f)), tile, AnnexKit.Mat("ceiling.jpg"), H); Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, tile, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(1.0f, 1.5f, 1.0f, 2.1f, true)); _inner = Door(new Vector3(0, 0, Z1), 0, 4);
        Kit.Light(new Vector3(0, H - 0.12f, 1.6f), new Color(0.86f, 0.96f, 1f), 1.7f, 6.5f); foreach (var (x, z) in new[] { (-1.9f, 5.2f), (1.9f, 5.4f), (-1.8f, 9.1f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.92f, 1f, 0.93f), 2.2f, 7.5f); Kit.Light(Box + new Vector3(0, 1.66f, 0), new Color(1f, 0.87f, 0.6f), 1.1f, 2.4f, false, false); _red = Kit.Light(new Vector3(0, H - 0.2f, 2.4f), new Color(1f, 0.12f, 0.08f), 0, 6f, false, false);
        // the airlock: an air curtain over each door, netting, what you put on and what you take with you
        foreach (var (z, s) in new[] { (0.42f, 1), (Z1 - 0.36f, -1) }) { Kit.Box(new Vector3(0, 2.66f, z), new Vector3(1.7f, 0.22f, 0.3f), AnnexKit.Mat("metal3.jpg", new Color(0.8f, 0.82f, 0.82f)), 1f, false); Kit.Box(new Vector3(0, 2.543f, z), new Vector3(1.56f, 0.012f, 0.08f), AnnexModels12.Dark, 1f, false); } { var net = Model("net149", new Vector3(0, 0, Z1 - 0.6f), 0); _netL = (Node3D)net.FindChild("Left", true, false)!; _netR = (Node3D)net.FindChild("Right", true, false)!; } Loop("SFX\\Ambient\\Room ambience\\fuelpump.ogg", new Vector3(0, 2.6f, 1.6f), 6, -16);
        Model("locker", new Vector3(-hw + 0.3f, 0, 0.95f), -90, true); Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 1.05f, 0.05f, 0.75f)); Model("bench144", new Vector3(hw - 0.45f, 0, 1.25f), 90, true); foreach (float z in new[] { 0.95f, 1.25f }) Item("Insect Spray", Can, new Vector3(hw - 0.42f, 0.86f, z)); _handle = (Node3D)WallMount(Model("lever149", Lever, 0), "149 lever").FindChild("Handle", true, false)!; ClickBox(Lever + new Vector3(0, 0, -0.15f), new Vector3(0.17f, 0.25f, 0.12f), 2f, Charlie);
        WallMount(Kit.Plate("PROTOCOL 42-CHARLIE\nSEALS AND GASSES THIS SECTOR.\nNOBODY OUTSIDE THE AIRLOCK SURVIVES IT.", new Vector3(2.15f, 1.62f, Z1 - WallT / 2 - 0.004f), 180, 1.0f, AnnexPlates.Style.Danger), "149 charlie"); WallMount(Kit.Plate("LISTEN FIRST.\nTHEN OPEN THE DOOR.", new Vector3(-2.3f, 2.42f, Z1 - WallT / 2 - 0.004f), 180, 0.8f, AnnexPlates.Style.Caution), "149 listen");
        // the lab
        _tapeN = (Node3D)Model("box149", Box, 0, true).FindChild("Tape", true, false)!; ClickBox(Box + new Vector3(0.6f, 1.0f, -0.45f), new Vector3(0.16f, 0.16f, 0.06f), 2f, Tape); foreach (var p in new[] { new Vector3(-2.6f, H, 6.0f), new Vector3(2.8f, H, 6.2f), new Vector3(-0.9f, H, 9.8f) }) Model("trap149", p, 40 * p.X);
        Model("bench144", new Vector3(-hw + 0.45f, 0, 5.1f), -90, true); Model("scope149", new Vector3(-hw + 0.45f, 0.852f, 4.6f), -90); Model("scope149", new Vector3(-hw + 0.45f, 0.852f, 5.5f), -80); Model("desk", new Vector3(hw - 0.55f, 0, 4.9f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 4.9f), -94, 1f, true); Turn(Doc("Document SCP-149", DocText, new Vector3(hw - 0.62f, 0.79f, 5.35f)), -85); CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Depth - 0.6f), 315, 26, 0, new Vector3(hw - 0.4f, 0.78f, 4.55f), -90); Turn(Doc("Incident 149-1", Incident, new Vector3(-hw + 0.45f, 0.855f, 5.05f)), 82); Model("shelf109", new Vector3(-2.7f, 0, Depth - 0.24f), 0, true); Model("sink103", new Vector3(-hw + 0.001f, 0, 7.7f), -90); Model("drum135", new Vector3(hw - 0.45f, 0, Depth - 0.5f), 200, true); Model("drum135", new Vector3(hw - 1.15f, 0, Depth - 0.42f), 170, true); Model("bin125", new Vector3(hw - 0.35f, 0, 6.15f), 90, true); Model("extinguisher", new Vector3(-hw + 0.25f, 0, 3.7f), -90);
        WallMount(Kit.Plate("OXYGEN AND NUTRIENT MIST\nEVERY 2 HOURS", new Vector3(Box.X, 2.35f, Depth - 0.004f), 180, 0.9f, AnnexPlates.Style.Steel), "149 mist"); _hum = Loop(AnnexMesh.AssetPath("buzz149.wav"), Box + new Vector3(0, 1.3f, 0), 5, -20);
        { var c = Cloud(70, 0.3f); c.Position = Box + new Vector3(0, 1.3f, 0); c.EmissionBoxExtents = new Vector3(0.58f, 0.32f, 0.32f); Root.AddChild(c); }   // (the ones that stay in)
        for (int i = 0; i < Cap; i++) { var n = new Node3D { Position = Box + Vector3.Up, Visible = false }; Root.AddChild(n); var p = Cloud(190, 0.55f); n.AddChild(p); var g = new Swarm { N = n, P = p }; if (Loop(AnnexMesh.AssetPath("buzz149.wav"), Vector3.Zero, 11, BuzzDb) is { } s) { s.GetParent().RemoveChild(s); s.Autoplay = false; n.AddChild(s); g.S = s; } _sw.Add(g); var t = NpcHuman.AddThreat(n, true, null, () => g.On); t.Label = "149"; t.Nav = true; }
        AnnexExtinguisher.Sprayed += (from, dir) => { foreach (var s in _sw) if (s.On && AnnexExtinguisher.Hits(from, dir, s.At)) Hit(s, 2, (s.At - from).Normalized()); };
        AnnexEffects.CuredAll += () => { if (_inf >= 0) Say("The itching stops. You cough once, and look at what's in your hand, and none of it is moving.", 6); _inf = -1; _stage = 0; }; AnnexEffects.Contagions.Add(new AnnexEffects.Infection("149", new Color(0.45f, 0.1f, 0.08f), () => _inf < 0 ? 0 : _inf > 200 ? 1 : 0.35f, () => _inf < 0 ? 0 : Mathf.Clamp(_inf / Fatal, 0, 1))); AnnexEffects.Debuffs.Add(() => _inf < 60 ? null : ("flies", _inf > 200 ? "Hatching" : "Itching", _inf > 200, _inf / Fatal));
    }
    static StandardMaterial3D? _gasMat; static StandardMaterial3D GasMat { get { if (_gasMat != null) return _gasMat; _gasMat = (StandardMaterial3D)AnnexFx.Sprite("GFX\\smoke2.png", false).Duplicate(); _gasMat.AlbedoColor = new Color(0.72f, 0.7f, 0.3f, 0.16f); return _gasMat; } }
    static QuadMesh? _fly; static CpuParticles3D Cloud(int n, float r)
    {
        _fly ??= new QuadMesh { Size = new Vector2(0.011f, 0.007f), Material = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.035f, 0.03f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, CullMode = BaseMaterial3D.CullModeEnum.Disabled } };
        return new CpuParticles3D { Amount = n, Lifetime = 1.5f, Preprocess = 1.5f, Mesh = _fly, LocalCoords = true, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(r, r * 0.8f, r), Gravity = Vector3.Zero, Direction = Vector3.Up, Spread = 180, InitialVelocityMin = 0.25f, InitialVelocityMax = 0.9f, OrbitVelocityMin = 0, OrbitVelocityMax = 0, TangentialAccelMin = -3, TangentialAccelMax = 3, RadialAccelMin = -2.2f, RadialAccelMax = -0.4f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    // ---------------------------------------------------------------- swarms

    bool Hatch(Vector3 at, string why) { var s = _sw.FirstOrDefault(x => !x.On); if (s == null) return false; s.On = true; s.Hp = 6; s.Bite = 2; s.Life = 420; s.Shy = 0; s.At = at; s.N.GlobalPosition = at; s.N.Visible = true; s.S?.Play(); if (Log) GD.Print($"[149] swarm {_sw.Count(x => x.On)}/{Cap} ({why}) at {L(at):0.0}"); return true; }
    void Kill(Swarm s, string how) { s.On = false; s.N.Visible = false; s.S?.Stop(); if (Log) GD.Print($"[149] swarm gone: {how}"); if (_sw.All(x => !x.On)) SayNear(s.At, "The noise stops. The floor is black with them, and none of it moves.", 5, 7); }
    void Hit(Swarm s, float n, Vector3 away) { s.Hp -= n; s.Shy = 1.6f; s.Wander = s.At + away with { Y = 0 } * 4; if (s.Hp <= 0) Kill(s, "sprayed"); }
    void Tape() { if (_tape > 0) { Say("The tape is holding. It's bulging slightly.", 3); return; } if (_tape < 0) { Say("Three layers of tape over a hole the size of a coin. Something is walking about under it.", 5); return; } _tape = 240; _tapeN.Visible = true; Sound("SFX\\Interact\\PickItem0.ogg", Box + Vector3.Up, 6); Say("You press the tape back down with your thumb and keep your thumb there rather a long time.", 5); }
    public override bool CanBreach => _gas < 0 && _sw.Any(s => !s.On);
    public override bool ForceBreach() { if (!CanBreach) return false; Loose(); return true; }
    void Loose() { _tape = 0; _tapeN.Visible = false; Hatch(W(Box + new Vector3(0.6f, 1.1f, -0.75f)), "the box"); SayNear(W(Box + Vector3.Up), "A corner of the tape lifts. What comes out of it doesn't come out one at a time.", 6, 8); }
    static bool Suited(PlayerController p) => p.WearingHazmat > 0;

    void Fly(Swarm s, float ft, float dt)
    {
        s.Life -= dt; if (s.Life <= 0) { Kill(s, "starved"); return; } if (AnnexFires.Near(s.At, 1.7f) != null) { Kill(s, "smoke"); return; } s.Shy = Mathf.Max(0, s.Shy - dt); s.Bite -= dt; AnnexWorld.Prey? best = null; float bd = 26; foreach (var q in AnnexWorld.Living(A)) { if (q.Npc is { } h && (ScpAttack.NumberOf(h) != null || _npc.ContainsKey(h.GetInstanceId()))) continue; float d = q.At.DistanceTo(s.At); if (q.Npc == null && Players.All.FirstOrDefault(p => p.GlobalPosition.DistanceTo(q.At) < 0.5f) is { } pc) { if (Suited(pc)) d += 14; if (pc.Injuries > 1 || pc.Bloodloss > 0) d *= 0.6f; } if (d < bd) { bd = d; best = q; } }
        Vector3 goal; if (s.Shy > 0) goal = s.Wander; else if (best is { } b) goal = b.At; else { if ((s.WanderT -= dt) < 0) { s.WanderT = Rnd(6, 14); var w = Facility.Waypoints.Select(x => new Vector3(x.X * K, x.Y * K, -x.Z * K)).Where(x => x.DistanceTo(s.At) is > 3 and < 24 && Mathf.Abs(x.Y - s.At.Y) < 2.5f).ToList(); s.Wander = w.Count > 0 ? w[Rng.Next(w.Count)] : s.At; } goal = s.Wander; }
        float fl = AnnexWorld.Floor(A, s.At); if (fl == s.At.Y) fl -= 1.35f; /* no floor under it here (not built at this distance): it keeps its height (it climbed out of the map) */ var feet = new Vector3(s.At.X, fl + 0.1f, s.At.Z); var next = s.W.Advance(A, feet, goal with { Y = AnnexWorld.Floor(A, goal) + 0.1f }, (s.Shy > 0 ? 3.4f : best != null ? 1.75f : 1.1f) * dt, ft); s.At = new Vector3(next.X, Mathf.Lerp(s.At.Y, fl + 1.35f + 0.15f * Mathf.Sin(_t * 1.7f + s.WanderT), Mathf.Min(1, dt * 3)), next.Z); s.N.GlobalPosition = s.At;
        if (best is not { } v || s.Shy > 0 || s.Bite > 0 || new Vector2(v.At.X - s.At.X, v.At.Z - s.At.Z).Length() > 0.95f) return; s.Bite = 2.6f;
        if (v.Npc is { } n) { n.Hurt(2, false); n.Fear = 100; if (Rng.Next(2) == 0) { _npc[n.GetInstanceId()] = 0; if (Log) GD.Print($"[149] {n.DisplayName} bitten"); } }
        else BiteAt(v.At);
    }
    void BiteAt(Vector3 v) { foreach (var p in Players.All) if (p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(v) < 0.5f) { using var f = Players.FocusOn(p); if (Suited(p)) { Say("They settle on the visor, and walk about on it, and look in.", 3); return; } p.Injuries += 0.06f; p.CameraShake = Mathf.Max(p.CameraShake, 1.5f); if (_inf < 0 && Rng.Next(2) == 0) { _inf = 0; _stage = 0; if (Log) GD.Print("[149] player bitten: infected"); } Say("They're on you. Neck, wrists, the corners of your eyes.", 3); return; } }

    // ---------------------------------------------------------------- Protocol 42-Charlie

    void Charlie()
    {
        if (_gas >= 0) { Say("It's already begun.", 3); return; } A.Ui.ShowDialog("PROTOCOL 42-CHARLIE", "Every door within forty metres shuts and stays shut. Then the vents open. The airlock you're standing in is the only place that isn't included.", new[] { "Pull it", "Leave it" }, i => { if (i == 0) Pull(); });
    }
    void Pull()
    {
        _gas = 0; _handle.RotationDegrees = new Vector3(-38, 0, 0); Sound("SFX\\Interact\\LeverFlip.ogg", Lever, 10); Say("ATTENTION. PROTOCOL 42-CHARLIE. THIS SECTOR WILL BE SEALED IN FIFTEEN SECONDS. THANK YOU FOR YOUR SERVICE.", 8); Sound(AnnexMesh.AssetPath("alarm155.wav"), new Vector3(0, 2.5f, 1.5f), 60); if (Log) GD.Print("[149] 42-Charlie pulled");
    }
    bool InLock(Vector3 l) => Mathf.Abs(l.X) < Width / 2 + 0.2f && l.Z > -0.1f && l.Z < Z1;
    void Gas(float dt)
    {
        float was = _gas; _gas += dt; _red.LightEnergy = (int)(_gas * 2) % 2 == 0 ? 2.4f : 0.3f; if (was < 15 && _gas >= 15)
        {
            foreach (var d in Facility.Doors) if (d.GlobalPosition.DistanceTo(Root.GlobalPosition) < GasReach && Mathf.Abs(d.GlobalPosition.Y - Root.GlobalPosition.Y) < 4 && d.Data.Kind != 3 && !d.Gone) { _sealed.Add((d, d.Locked)); d.Open = false; d.Locked = true; } SayNear(W(new Vector3(0, 1.5f, 1.5f)), "Every door in the sector shuts at once. After that, a long breath out, from the ceiling.", 6, GasReach); Fx("gas"); if (Log) GD.Print($"[149] sealed {_sealed.Count} doors");
        }
        if (_gas > 17 && (int)_gas != (int)was)
        {
            bool In(Vector3 p) => p.DistanceTo(Root.GlobalPosition) < GasReach && Mathf.Abs(p.Y - Root.GlobalPosition.Y) < 5 && !InLock(L(p)) && !Scp159.Keeps(p); foreach (var s in _sw) if (s.On && In(s.At)) Kill(s, "gas"); foreach (var h in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && In(h.GlobalPosition) && ScpAttack.NumberOf(h) == null) h.Hurt(_gas > 24 ? 999 : 18, false);
            foreach (var p in Players.All) if (p.KillTimer >= 0 && In(p.GlobalPosition)) { using var f = Players.FocusOn(p); p.Injuries += p.WearingGasMask > 0 || Suited(p) ? 0.3f : 0.75f; p.Stamina = Mathf.Min(p.Stamina, 20); Say("The air is yellow and tastes of coins.", 2); if (p.Injuries >= 4) p.KillAs(DeathKind.Default, null, "\"Protocol 42-Charlie was carried out at the request of Subject D-9341, who was standing on the wrong side of the door. The sector has been aired. SCP-149 has not been heard since.\""); }
        }
        if (_gas > 40) { _gas = -1; _red.LightEnergy = 0; _handle.RotationDegrees = new Vector3(38, 0, 0); foreach (var (d, l) in _sealed) if (GodotObject.IsInstanceValid(d)) d.Locked = l; _sealed.Clear(); SayNear(W(new Vector3(0, 1.5f, 1.5f)), "The fans come on. One after another the locks let go. It's very quiet out there.", 6, 20); if (Log) GD.Print("[149] sector open again"); }
    }
    public override void PlayFx(string fx, float[] a) { if (fx != "gas") return; for (int i = 0; i < 2; i++) { var p = new CpuParticles3D { Amount = 26, Lifetime = 7, OneShot = false, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(2.8f, 0.1f, 2.4f), Direction = Vector3.Down, Spread = 40, Gravity = new Vector3(0, -0.08f, 0), InitialVelocityMin = 0.1f, InitialVelocityMax = 0.3f, ScaleAmountMin = 0.8f, ScaleAmountMax = 1.6f, Mesh = new QuadMesh { Size = Vector2.One, Material = GasMat }, Position = i == 0 ? new Vector3(0, H - 0.3f, 7) : new Vector3(0, 2.6f, -3) }; Root.AddChild(p); var tw = p.CreateTween(); tw.TweenInterval(20); tw.TweenCallback(Callable.From(() => p.Emitting = false)); tw.TweenInterval(8); tw.TweenCallback(Callable.From(p.QueueFree)); } }

    // ---------------------------------------------------------------- the bitten

    // the curtain hangs shut over the door, and is drawn aside for whoever walks up to it (every machine does its own)
    Node3D _netL = null!, _netR = null!; float _netO;
    void Curtain(float dt)
    {
        var at = W(new Vector3(0, 0, Z1 - 0.6f)); bool Near(Vector3 p) => Mathf.Abs(p.Y - at.Y) < 2.2f && new Vector2(p.X - at.X, p.Z - at.Z).Length() < 1.25f;
        bool open = !Annex.PhotoMode && (Players.All.Any(p => Near(p.GlobalPosition)) || NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && Near(h.GlobalPosition)));
        float was = _netO; _netO = Mathf.MoveToward(_netO, open ? 1 : 0, dt * (open ? 2.6f : 1.1f)); if (_netO == was) return; float k = Mathf.Lerp(1, 0.2f, Mathf.SmoothStep(0, 1, _netO)); _netL.Scale = _netR.Scale = new Vector3(k, 1, 1 + (1 - k) * 0.8f);
    }
    public override void JoinerTick(float dt) { Curtain(dt); Walls(dt); }

    const float BuzzDb = -6, HumDb = -20; Heard[]? _heard;
    void Walls(float dt) { _heard ??= _sw.Select(s => new Heard(s.S, BuzzDb)).Append(new Heard(_hum, HumDb)).ToArray(); foreach (var h in _heard) h.Hear(this, dt); }
    void CoughAt(Node3D who) => Sfx.Play3D(who, AnnexMesh.AssetPath($"cough149_{Rng.Next(3)}.wav"), 9, !Players.Multi && WallBetween(who.GlobalPosition + Vector3.Up * 0.6f) ? 0.15f : 0.8f);
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; Curtain(dt); Walls(dt); if (_tape < 0 && Players.All.Any(p => InsideLocal(L(p.GlobalPosition)) && L(p.GlobalPosition).Z > Z1)) _tape = 75; if (_tape > 0 && _gas < 0) { float w = _tape; _tape -= dt; if (w > 20 && _tape <= 20) SayNear(W(Box + Vector3.Up), "The tape on the box is coming away at one corner, a little at a time, as if it were being pushed.", 5, 7); if (_tape <= 0) Loose(); }
        foreach (var s in _sw) if (s.On && !_evHeld.Contains(s)) Fly(s, ft, dt); if (_gas >= 0) Gas(dt);
        foreach (var id in _npc.Keys.ToList())
        {
            if (GodotObject.InstanceFromId(id) is not NpcHuman h || !GodotObject.IsInstanceValid(h) || h.Vanished || h.IsDead && _npc[id] < 60) { _npc.Remove(id); continue; } float w = _npc[id], v = _npc[id] = w + dt; if (w < 60 && v >= 60) { h.SpeedScale = 0.7f; SayNear(h, $"{h.Described} is scratching, and doesn't seem to know it.", 4, 6); } if (v > 60 && !h.IsDead && (int)(v / 9) != (int)(w / 9)) CoughAt(h);
            if (v >= NpcFatal) { _npc.Remove(id); h.SpeedScale = 1; var at = h.GlobalPosition + Vector3.Up * 0.5f; if (!h.IsDead) { SayNear(h, "They cough, and go on coughing, and it goes dark in front of their face. Then there's a cloud, and they're lying under it.", 7, 10); h.Hurt(999, false); } Hatch(at, h.DisplayName); }
        }
    }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode || _inf < 0) return; if (Player.KillTimer < 0) { if (_inf > 60) Hatch(Player.GlobalPosition + Vector3.Up * 0.5f, "player's body"); _inf = -1; return; } _inf += dt; int st = _inf < 60 ? 0 : _inf < 130 ? 1 : _inf < 200 ? 2 : _inf < 255 ? 3 : 4; if (st > _stage) { _stage = st; Say(st switch { 1 => "It itches. It doesn't itch where they bit you.", 2 => "There's a humming in here. You put your fingers in your ears, and it's louder.", 3 => "You cough, and something flies away.", _ => "You can't get a breath in past them." }, 6); }
        if (_stage >= 2) Player.Stamina = Mathf.Min(Player.Stamina, 120 - 25 * _stage); if (_stage >= 3) { AnnexEffects.SpeedThisTick(0.8f); A.Ui.Vignette(new Color(0.05f, 0.02f, 0.02f), 0.3f + 0.5f * (_inf - 200) / 100); } if ((_cue -= dt) < 0 && _stage >= 1) { _cue = Mathf.Lerp(16, 5, _inf / Fatal); if (_stage >= 3) { Sfx.Play3D(Player, AnnexMesh.AssetPath($"cough149_{Rng.Next(3)}.wav"), 14, 0.9f); NpcHuman.Noise(Player.GlobalPosition, 10); Player.CameraShake = Mathf.Max(Player.CameraShake, 2); } else if (_stage == 2 && !Player.CantHear) Sfx.Play2D(Player, AnnexMesh.AssetPath("buzz149.wav"), 0.12f); }
        if (_inf >= Fatal) { _inf = -1; Hatch(Player.GlobalPosition + Vector3.Up * 0.6f, "player"); Player.KillAs(DeathKind.Default, null, "\"Subject D-9341 was found by the sound. The body was light enough for one man to carry. SCP-149 instances now number more than were contained, and the box is to be replaced with a thicker box.\""); }
    }
    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != Can) return false; var from = Player.Camera.GlobalPosition; var dir = -Player.Camera.GlobalBasis.Z; Sfx.Play3D(Player, "SFX\\General\\Hiss.ogg", 6, 0.6f); AnnexHeldView.Spray(); held.Data.State++; int n = 0; foreach (var s in _sw) if (s.On && AnnexExtinguisher.Hits(from, dir, s.At, 3.6f)) { Hit(s, 2, (s.At - from).Normalized()); n++; } if (n > 0) Say("The cloud folds up like a cloth and pulls back.", 2); if (held.Data.State >= Bursts) { Inv.RemoveItem(held); Say("The tin is empty.", 3); } return true;
    }

    static readonly System.Globalization.CultureInfo Ci = System.Globalization.CultureInfo.InvariantCulture;
    public override void SaveLive(Dictionary<string, string> into) => into["Annex149.s"] = FormattableString.Invariant($"{_tape:0};") + string.Join("|", _sw.Where(s => s.On).Select(s => FormattableString.Invariant($"{s.At.X:0.00},{s.At.Y:0.00},{s.At.Z:0.00},{s.Hp:0},{s.Life:0}")));
    public override void LoadLive(Dictionary<string, string> from) { if (!from.TryGetValue("Annex149.s", out var t) || t.Split(';') is not { Length: 2 } f) return; _tape = float.Parse(f[0], Ci); _tapeN.Visible = _tape != 0; foreach (var x in f[1].Split('|', StringSplitOptions.RemoveEmptyEntries)) { var p = x.Split(',').Select(v => float.Parse(v, Ci)).ToArray(); Hatch(new Vector3(p[0], p[1], p[2]), "loaded"); var s = _sw.Last(y => y.On); s.Hp = p[3]; s.Life = p[4]; } }
    public override string Describe() => $"tape {_tape:0} swarms {string.Join(" ", _sw.Where(s => s.On).Select(s => $"{L(s.At):0.0}hp{s.Hp:0}"))} inf {_inf:0} stage {_stage} npc {string.Join(",", _npc.Values.Select(v => v.ToString("0")))} gas {_gas:0} sealed {_sealed.Count} kill {Player.KillTimer:0}";

    int _tst; NpcHuman? _tn; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 149 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "walls": if (_tst == 1) { Go(new Vector3(-1.5f, 0, 5)); Hatch(W(new Vector3(1.5f, 1.4f, 6)), "test"); } if (_tst == 4) { P($"same room: {_sw[0].S?.VolumeDb:0} dB behind {_heard![0].Behind} at {L(_sw[0].At):0.0}"); Go(new Vector3(0, 0, -1.4f)); _sw[0].At = W(new Vector3(1.5f, 1.4f, 8)); } if (_tst == 6) P($"from the corridor: {_sw[0].S?.VolumeDb:0} dB behind {_heard![0].Behind} at {L(_sw[0].At):0.0}"); break;
            case "curtain": if (_tst == 1) Go(new Vector3(-3, 0, 1)); if (_tst == 4) { P($"far: open {_netO:0.00}"); Go(new Vector3(0, 0, Z1 - 1.4f)); } if (_tst == 7) { P($"near: open {_netO:0.00} width {_netL.Scale.X:0.00}"); Go(new Vector3(-3, 0, 1)); } if (_tst == 10) P($"gone: open {_netO:0.00}"); break;
            case "swarm": if (_tst == 1) { Go(new Vector3(-1.5f, 0, 5)); ForceBreach(); } if (_tst == 16) _inf = 58; if (_tst == 18) _inf = 199; if (_tst == 21) _inf = Fatal - 1; if (_tst % 3 == 0) P(Describe() + $" | {Messages.Text}"); break;
            case "spray": if (_tst == 1) { Go(new Vector3(-1.5f, 0, 5)); ForceBreach(); Inv.PickItem(Item("Insect Spray", Can, PlayerLocal + Vector3.Up)); } if (_tst > 5 && _sw.FirstOrDefault(s => s.On) is { } q) { var d = q.At - Player.Camera.GlobalPosition; Player.Teleport(Player.GlobalPosition, Mathf.Atan2(-d.X, -d.Z)); if (Inv.Slots.FirstOrDefault(i => i?.Data.TempName == Can) is { } c) HeldClick(c); } if (_tst % 2 == 0) P(Describe()); break;
            case "npc": if (_tst == 1) { Go(new Vector3(0, 0, 1.5f)); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-1.5f, 0, 6), 0, "D-1490"); _tn.State = 99; _npc[_tn.GetInstanceId()] = 55; } if (_tst == 8) _npc[_tn!.GetInstanceId()] = NpcFatal - 2; if (_tst % 4 == 0) P(Describe() + $" dead {_tn!.IsDead}"); break;
            case "charlie": if (_tst == 1) { Go(new Vector3(0, 0, 1.7f)); Hatch(W(new Vector3(0, 1.3f, 7)), "test"); Hatch(W(new Vector3(0, 1.3f, -4)), "test"); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(-1.5f, 0, 6), 0, "D-1491"); _tn.State = 99; Pull(); } if (_tst == 3) _gas = 13.5f; if (_tst == 18) _gas = 38; if (_tst % 4 == 0) P(Describe() + $" dead {_tn!.IsDead} injuries {Player.Injuries:0.0} doors shut {Facility.Doors.Count(d => d.Locked)}"); break;
            case "tape": if (_tst == 1) { Go(Box + new Vector3(0.4f, 0, -1.4f)); } if (_tst == 3) P(A.PressAt(W(Box + new Vector3(0.6f, 1.0f, -0.45f)))); if (_tst == 4) { _tape = 1; } if (_tst is 5 or 10) P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-149

Object Class: Keter

Special Containment Procedures: SCP-149 is kept in a box of plexiglass, one and a half metres long. Every two hours oxygen and a nutrient mist are let in through the lid. There are to be no other openings. Anybody who finds another opening is to say so.

Everything that goes in goes in through the airlock. Nobody goes in who is bleeding.

Should it get out, the sector is sealed under Protocol 42-Charlie and gassed. This includes staff. By order of O5-12, there are no exceptions, and there's no button for asking.

Description: SCP-149 is a small biting fly, much like a mosquito. It's drawn to warmth, breath and blood.

It needs somewhere to lay. A person will do. About half of those who are bitten notice nothing afterwards. The other half itch. Then they hum. Then they cough, and what they cough flies away.

From the bite to the next generation takes days in the literature. It takes about five minutes here. We've written to the authors of the literature.

One closed door stops all of them. This has been the hardest thing to teach.";

    const string Incident = @"INCIDENT 149-1

A technician (name withheld) dropped a wrench. The wrench hit a corner of the box. The technician wrote in the log: 'small crack, taped it'.

Forty minutes later sub-level 13 reported a problem with the wiring. It hummed.

Sub-levels 12 to 15 were sealed at 02:20. There were people in there. We heard them on the telephones for a while. Then we heard the humming on the telephones.

They're still sealed.

ACTIONS: a better box (requested). A thicker tape (issued).";
}
