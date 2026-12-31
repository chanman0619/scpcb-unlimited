using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-157 "Mimetic Predator" (eric_h). User-approved card 2026-12-22. LCZ Level 3, a dry room of airtight jars: grey powder that wakes when
/// it's wet, crawls, and lies where it will be found looking like the thing you need. Take it and it has hold of you: a slow, numb loss of
/// health. Night vision and cameras see what it is, SCP-148 sees through it, and no two people see the same thing. Fire, salt or a dry room
/// stops it. It grows with everyone it eats, and splits.
/// </summary>
public sealed class Scp157 : AnnexModule
{
    public override string Number => "157";
    public override string Title => "Mimetic Predator";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.6f;
    public override float Depth => 9.8f;
    public override int EntranceKey => 3;   // the article names no clearance: Euclid class default, Level 3

    const float H = 2.9f, Z1 = 3.4f, Numb = 38, Drain = 0.016f; const int Cap = 4; static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    static readonly Vector3 Bench = new(0.4f, 0, 8.6f), Dryer = new(3.1f, 0, 5.2f), Wet = new(0.95f, 0, 7.0f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    /// <summary>One of them. N is the blob, which a joined player's machine is told about; what each player takes it for is made on their own.</summary>
    sealed class Mimic
    {
        public int Id; public Node3D N = null!, Blob = null!; public AnnexWorld.Walker W = new(); public Vector3 At, Goal; public bool On; public float Food, Still, Wait, Eat, Think; public PlayerController? Rider; public AudioStreamPlayer3D? S; public Heard? H; public Annex.Clickable Click = null!; public NpcHuman? Meal;
        public Node3D? Skin; public string Shown = ""; public int Seen = -1; public bool? Bare;   // (this machine's own view of it)
        public Node3D? Anim, Fore, Mid, Rear; public readonly Node3D[] Feet = new Node3D[14]; public float Sp, Ph, Yaw, Go;
    }
    readonly List<Mimic> _m = new(); float _t, _wake = -1, _dry; bool _dryer, _spilt; Node3D _fan = null!, _lamp = null!, _puddle = null!; AudioStreamPlayer3D? _hum; Heard? _hh; readonly HashSet<(int, ulong)> _told = new();
    // each player's own: which one has hold of them, and for how long
    int _held = -1; float _on; int _stage;
    public override string[] Afflictions => new[] { "_on", "_held", "_stage" };
    public override string[] PerPlayer => Afflictions;
    public override (Vector3 eye, Vector3 at) Photo => (Bench + new Vector3(-0.15f, 0.32f, -1.35f), Bench + new Vector3(-0.1f, 1.0f, 0));
    public override float? PhotoFov => 40;

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.86f, 0.84f, 0.78f)); var tile = AnnexKit.Mat("tilefloor.jpg", new Color(0.95f, 0.93f, 0.88f)); Shell(tile, wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, wall, new AnnexKit.Hole(hw - 1.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 0.3f, 2.6f, 0.95f, 2.1f, true)); Door(new Vector3(-1.6f, 0, Z1), 0, 3);
        foreach (var (x, z) in new[] { (0f, 1.7f), (-1.8f, 5.4f), (1.7f, 6.8f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(1f, 0.95f, 0.84f), 1.7f, 6.4f);
        // outside the glass: the desk, the picture from the camera, the coats left on pegs
        Model("desk", new Vector3(hw - 0.55f, 0, 1.6f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 1.55f), -92, 1f, true); Turn(Doc("Document SCP-157", DocText, new Vector3(hw - 0.62f, 0.79f, 2.14f)), -84); Turn(Doc("Incident 157-3", Incident, new Vector3(hw - 0.6f, 0.79f, 1.79f)), -99);
        CamFeed(new Vector3(-hw + 0.45f, H + CamFlush, Depth - 0.6f), 315, 27, 0, new Vector3(hw - 0.4f, 0.78f, 1.2f), -90); Model("locker", new Vector3(-hw + 0.3f, 0, 1.0f), -90, true); Item("ReVision Eyedrops", "eyedrops", new Vector3(-hw + 0.95f, 0.05f, 2.3f));
        WallMount(Kit.Plate("DO NOT EAT, DRINK, SWEAT\nOR CHANGE CLOTHES IN HERE.", new Vector3(1.6f, 2.42f, Z1 - WallT / 2 - 0.014f), 180, 1.0f, AnnexPlates.Style.Caution), "157 dry"); WallMount(Kit.Plate("COUNT THE THINGS IN THIS ROOM.\nCOUNT THEM AGAIN WHEN YOU LEAVE.", new Vector3(-hw + 0.004f, 1.7f, 6.7f), 90, 0.85f, AnnexPlates.Style.White), "157 count");
        Model("bin125", new Vector3(hw - 0.35f, 0, 2.95f), 0, true); foreach (var (x, z) in new[] { (hw - 0.45f, 9.3f), (hw - 0.5f, 8.55f), (hw - 1.15f, 9.35f) }) Model("drum135", new Vector3(x, 0, z), z * 50, true); Model("cart101", new Vector3(-hw + 0.6f, 0, 6.2f), -90, true); Model("stool121", new Vector3(-0.5f, 0, 7.8f), 0, true);
        // the dry room: jars on steel, the sprinkler that shouldn't be here, the dryer
        Model("bench157", Bench, 0, true); for (int i = 0; i < 6; i++) Model(i == 4 ? "jaropen157" : "jar157", Bench + new Vector3(-0.95f + i * 0.36f, 0.902f, 0.02f + i % 2 * 0.05f), i * 40); Model("shelf109", new Vector3(-2.6f, 0, Depth - 0.24f), 0, true);
        WallMount(Model("sprinkler157", new Vector3(Wet.X, H - 0.004f, Wet.Z), 0), "157 sprinkler"); _puddle = new Node3D { Name = "Puddle", Position = Wet + new Vector3(0, 0.007f, 0) }; Root.AddChild(_puddle); _puddle.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(0.55f, 157, 40, 0.01f), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.33f, 0.33f, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f } });
        var dr = Model("dryer157", Dryer, 90, true); _fan = (Node3D)dr.FindChild("Fan", true, false)!; _lamp = (Node3D)dr.FindChild("On", true, false)!; _lamp.Visible = false; ClickBox(Dryer + new Vector3(-0.35f, 1.0f, 0), new Vector3(0.12f, 0.3f, 0.3f), 2.1f, Switch); _hum = Loop("SFX\\Ambient\\Room ambience\\fuelpump.ogg", Dryer + Vector3.Up, 8, HumDb); if (_hum != null) { _hum.Autoplay = false; _hum.Stop(); } _hh = new Heard(_hum, HumDb);
        Item("Saltwater Sprayer", "spray097", new Vector3(-hw + 0.75f, 0.05f, 5.0f)); Model("extinguisher", new Vector3(-hw + 0.25f, 0, Z1 - 0.5f), -90);
        for (int i = 0; i < Cap; i++)
        {
            var n = new Node3D { Name = "Mimic" + i, Position = Bench + new Vector3(0, -3 - i, 0), Visible = false }; Root.AddChild(n); var g = new Mimic { Id = i, N = n, Blob = AnnexModels.Make("blob157")! }; n.AddChild(g.Blob); Parts(g); Hide(g.Blob, true); _m.Add(g);
            if (Loop(AnnexMesh.AssetPath("creep157.wav"), Vector3.Zero, 5, CreepDb) is { } s) { s.GetParent().RemoveChild(s); s.Autoplay = false; n.AddChild(s); g.S = s; g.H = new Heard(s, CreepDb); }
            var grip = new Node3D { Name = "Grip", Position = new Vector3(0, 0.13f, 0) }; n.AddChild(grip); g.Click = Click(grip, 2.4f, () => Take(g), () => g.On && g.Rider == null && g.N.Visible); g.Click.Roams = true; var t = NpcHuman.AddThreat(n, false, null, () => g.On && g.Rider == null); t.Label = "157"; t.Nav = true;
        }
        if (Players.Local is { } me && me.Camera != null) me.Camera.CullMask &= ~AnnexMirror.ReflectionLayer;
        AnnexExtinguisher.Sprayed += (from, dir) => { foreach (var g in _m) if (g.On && g.Rider == null && AnnexExtinguisher.Hits(from, dir, g.At)) Shy(g, from); };
        AnnexEffects.CuredAll += () => { if (_held >= 0) Off("It lets go all at once, and lands on the floor like a wet towel.", 60); }; AnnexEffects.Debuffs.Add(() => _held < 0 || _on < Numb ? null : ("lump", _on > 150 ? "Can't feel your side" : "Numb hand", _on > 150, Mathf.Clamp(_on / 260, 0, 1)));
    }
    const float CreepDb = -13, HumDb = -15;
    /// <summary>What it is: always there for cameras and mirrors, and to the eye only for those who can see it.</summary>
    static void Hide(Node3D blob, bool on) { foreach (var v in blob.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>()) v.Layers = on ? AnnexMirror.ReflectionLayer : 1 | AnnexMirror.ReflectionLayer; }

    // ---------------------------------------------------------------- what each player takes it for

    static readonly (string name, string temp, string what)[] Guises =
    {
        ("First Aid Kit", "firstaid", "a first aid kit"), ("Gas Mask", "gasmask", "a gas mask"), ("9V Battery", "bat", "a battery"), ("Level 3 Key Card", "key3", "a keycard"), ("Radio Transceiver", "radio", "a radio"),
        ("Ballistic Vest", "vest", "a ballistic vest"), ("ReVision Eyedrops", "eyedrops", "a bottle of eyedrops"), ("S-NAV 300 Navigator", "nav", "a navigator"), ("Level 4 Key Card", "key4", "a keycard"),
    };
    static int Need(PlayerController p, Mimic g)
    {
        if (p.Injuries > 0.8f || p.Bloodloss > 5) return 0; if (p.EyeIrritation > 5 && p.WearingGasMask == 0) return 1;
        if (p.Inv?.Slots.Any(s => s != null && s.Data.TempName is ("nvgoggles" or "nav" or "radio") && s.Data.State is > 0 and < 30) == true) return 2;
        return 2 + (int)(((uint)(g.Id * 3 + g.Seen * 5 + p.Slot * 5)) % (uint)(Guises.Length - 2));
    }
    /// <summary>Drawn on this machine for the player at it: the thing they want, or what it really is. (Joined players' machines do their own.)</summary>
    void Look(float dt)
    {
        var me = Players.Local; if (me == null) return; bool knows = me.WearingNightVision > 0 || Telekill.Pieces(me) > 0;
        foreach (var g in _m)
        {
            bool on = VisualStreamer.VisibleInTree(g.N) && g.N.Position.Y > -1.5f; if (!on) { if (g.Skin != null) { g.Skin.QueueFree(); g.Skin = null; g.Shown = ""; g.Seen++; } continue; }
            bool near = g.N.GlobalPosition.DistanceTo(me.GlobalPosition) < 14; var move = _step.TryGetValue(g.Id, out var was) ? g.N.GlobalPosition - was : Vector3.Zero; if (move.Length() > 0.6f) move = Vector3.Zero; _step[g.Id] = g.N.GlobalPosition; g.Go = g.Blob.HasMeta(Sn.Of("crawl")) || move.Length() > 0.004f ? 0.25f : g.Go - dt; bool crawl = g.Go > 0;
            bool bare = knows || crawl; if (g.Bare != bare) { g.Bare = bare; Hide(g.Blob, !bare); } if (bare) { if (g.Skin != null) { g.Skin.QueueFree(); g.Skin = null; g.Shown = ""; } Crawl(g, move, dt); continue; }
            var want = Guises[Need(me, g)]; if (g.Skin != null && (g.Shown == want.temp || near)) { g.Skin.GlobalPosition = g.N.GlobalPosition + Vector3.Up * 0.02f; continue; }   // (it doesn't change while it's looked at)
            g.Skin?.QueueFree(); g.Skin = null; g.Shown = want.temp; if (ItemTemplates.Find(want.name, want.temp) is not { } t) continue;
            var m = ModelBuilder.Instantiate(GamePaths.Resolve(t.ObjPath)); if (m == null) continue; m.Scale = Vector3.One * t.Scale * Units.BlitzToMeters; if (t.TexPath != "" && Sfx3(t.TexPath) is { } tex) foreach (var mi in m.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Concat(m is MeshInstance3D self ? new[] { self } : Array.Empty<MeshInstance3D>())) mi.MaterialOverride = new StandardMaterial3D { AlbedoTexture = tex, Roughness = 0.8f };
            g.Skin = new Node3D(); g.Skin.AddChild(m); A.AddChild(g.Skin); foreach (var v in g.Skin.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>()) v.Layers = SecurityCam.EyesOnly;   // (a camera isn't taken in)
            g.Skin.GlobalPosition = g.N.GlobalPosition + Vector3.Up * 0.02f; g.Skin.RotationDegrees = new Vector3(0, g.Id * 97 + g.Seen * 40, 0);
        }
    }
    readonly Dictionary<int, Vector3> _step = new();
    static void Parts(Mimic g) { Node3D N(string n) => (Node3D)g.Blob.FindChild(n, true, false)!; g.Anim = N("Anim"); g.Fore = N("Fore"); g.Mid = N("Mid"); g.Rear = N("Rear"); for (int i = 0; i < 14; i++) g.Feet[i] = N("F" + i); }
    /// <summary>How it goes along: the front reaches out and grips, a hump runs back to front as the rest is drawn up after it, and
    /// the feelers walk in waves down either side. Lying still it breathes, and one feeler or another tries the floor.</summary>
    void Crawl(Mimic g, Vector3 move, float dt)
    {
        if (g.Anim == null || dt <= 0) return; bool show = g.Blob.HasMeta(Sn.Of("crawl")); float d = show ? 0.85f * dt : new Vector2(move.X, move.Z).Length(); g.Sp = Mathf.Lerp(g.Sp, Mathf.Min(1, d / dt / 0.75f), Mathf.Min(1, dt * 6)); g.Ph += d * 15f / g.Blob.Scale.X + dt * 0.4f; if (d > 0.002f && !show) g.Yaw = Mathf.LerpAngle(g.Yaw, Mathf.Atan2(-move.X, -move.Z) - g.N.GlobalRotation.Y, Mathf.Min(1, dt * 5));
        float s = g.Sp, p = g.Ph, br = Mathf.Sin(_t * 1.7f + g.Id * 2) * (1 - s); g.Anim.Rotation = new Vector3(0, g.Yaw + 0.13f * s * Mathf.Sin(p * 0.5f), 0);
        void Lump(Node3D n, float y, float z, float lag, float reach, float hump) { float w = p - lag, a = Mathf.Sin(w), up = Mathf.Max(0, Mathf.Cos(w)); n.Position = new Vector3(n.Position.X, y + s * up * hump, z - s * a * reach); n.Scale = new Vector3(1 - 0.1f * s * a + 0.02f * br, 1 + s * (0.24f * up - 0.1f * Mathf.Max(0, a)) + 0.045f * br, 1 + 0.24f * s * a - 0.01f * br); n.Rotation = new Vector3(s * 0.3f * Mathf.Cos(w + 0.6f), 0, 0.08f * s * Mathf.Sin(p * 0.5f + lag)); }
        Lump(g.Fore!, 0.062f, -0.105f, 0, 0.05f, 0.022f); Lump(g.Mid!, 0.07f, 0, 1.15f, 0.028f, 0.034f); Lump(g.Rear!, 0.058f, 0.115f, 2.3f, 0.046f, 0.026f);
        for (int i = 0; i < 14; i++)
        {
            int side = i % 2 == 0 ? -1 : 1, k = i / 2; float w = p - k * 0.62f + (side > 0 ? Mathf.Pi : 0), sw = Mathf.Sin(w), lift = Mathf.Max(0, Mathf.Cos(w)), tap = (1 - s) * Mathf.Max(0, Mathf.Sin(_t * 1.3f + i * 2.4f + g.Id) - 0.8f) * 2.4f, z0 = -0.165f + k * 0.055f, drag = -s * Mathf.Sin(p - (z0 + 0.165f) * 7f) * 0.04f;
            g.Feet[i].Position = g.Feet[i].Position with { Z = z0 + drag }; g.Feet[i].Rotation = new Vector3(0, side * (0.62f * s * sw + 0.25f * tap), side * (0.55f * s * lift + 0.3f * tap));
        }
    }
    static Texture2D? Sfx3(string cb) { var p = GamePaths.Resolve(cb); return p == null ? null : TextureCache.Load(p); }

    // ---------------------------------------------------------------- awake

    Mimic? Wake(Vector3 at, float food, string why)
    {
        var g = _m.FirstOrDefault(x => !x.On); if (g == null) return null; g.On = true; g.Rider = null; g.Food = food; g.At = g.Goal = at; g.Still = 2; g.Eat = 0; g.Wait = 0; g.N.Visible = true; g.N.GlobalPosition = at; Grow(g); g.S?.Play(); if (Log) GD.Print($"[157] {_m.Count(x => x.On)}/{Cap} awake ({why}) at {L(at):0.0}"); return g;
    }
    static void Grow(Mimic g) => g.Blob.Scale = Vector3.One * Mathf.Min(1.6f, 0.9f + g.Food * 0.35f);
    void Dead(Mimic g, string how) { g.On = false; g.Rider = null; g.N.Visible = false; g.N.Position = Bench + new Vector3(0, -3 - g.Id, 0); g.S?.Stop(); if (Log) GD.Print($"[157] one gone: {how}"); }
    static void Shy(Mimic g, Vector3 from) { g.Still = 0; g.Wait = 12; g.Goal = g.At + (g.At - from) with { Y = 0 } * 3; }
    public override bool CanBreach => !_spilt; public override bool ForceBreach() { if (_spilt) return false; Spill(); return true; }
    void Spill() { _spilt = true; _wake = 0; Wake(W(Wet), 0, "the sprinkler"); SayNear(W(Wet + Vector3.Up), "Water has been dripping into the open jar for some time. The jar is empty.", 6, 6); }
    void Switch() { _dryer = !_dryer; Sound("SFX\\Interact\\Button.ogg", Dryer + Vector3.Up, 6); _hum?.Seek(0); _hh!.Play(_dryer); _lamp.Visible = _dryer; Say(_dryer ? "The dryer starts. Your lips crack almost at once." : "The dryer runs down. The air gets softer.", 4); }

    // ---- its event room (EventRooms/Ev157.cs)
    readonly HashSet<int> _ev = new(); int _evFirst = -1; float _dropT = -1; Vector3 _dropA, _dropB;
    public bool EvOut => _spilt && _m.Any(g => g.On && g.Rider == null && g.Meal == null);
    public Vector3 EvBody => _m.FirstOrDefault(g => g.On && g.Rider == null && g.Meal == null)?.At ?? Vector3.Zero;
    /// <summary>The one that's out lies down here, and what it has budded off since beside it. What each was given a place in.</summary>
    public int EvLay(IList<Vector3> at)
    {
        _ev.Clear(); int k = 0;
        foreach (var g in _m.Where(g => g.On && g.Rider == null && g.Meal == null).ToList()) { if (k == at.Count) break; if (k == 0) _evFirst = g.Id; Lie(g, at[k++]); }
        while (k < at.Count && Wake(at[k], 0.2f, "budded") is { } b) Lie(b, at[k++]);
        return k; void Lie(Mimic g, Vector3 p) { g.At = g.Goal = p; g.N.GlobalPosition = p; g.Seen++; _ev.Add(g.Id); }
    }
    readonly Dictionary<int, Vector3> _evTo = new();
    /// <summary>The n-th of them would like to be over there. It goes when nobody's looking at it.</summary>
    public void EvWant(int n, Vector3 to) { if (n < _ev.Count) _evTo[_ev.ElementAt(n)] = to; }
    public IEnumerable<Vector3> EvPlaces() => _ev.Select(i => _m[i].At);
    /// <summary>One of those has hold of somebody.</summary>
    public bool EvTaken => _ev.Any(i => _m[i].Rider != null);
    /// <summary>Over: down off the counter and after whoever was there. The buds that nobody took dry up.</summary>
    public void EvEnd(Vector3 off)
    {
        foreach (int i in _ev) { var g = _m[i]; if (!g.On || g.Rider != null) continue; if (i != _evFirst) Dead(g, "a bud left lying"); else { if (g.Skin != null) g.Skin.Scale = Vector3.One; var to = g.At + off; _dropA = g.At; _dropB = to with { Y = AnnexWorld.Floor(A, to + Vector3.Up * 0.2f) + 0.004f }; _dropT = 0; } }
        _ev.Clear(); _evTo.Clear();
    }

    bool Watched(Vector3 at) => Players.All.Any(p => p.KillTimer >= 0 && !p.EyesClosed && p.GlobalPosition.DistanceTo(at) < 16 && (-p.Camera.GlobalBasis.Z).Dot((at + Vector3.Up * 0.15f - p.Camera.GlobalPosition).Normalized()) > 0.55f && AnnexWorld.Clear(A, p.Camera.GlobalPosition, at + Vector3.Up * 0.2f));
    bool DryAt(Vector3 at) => _dry > 0.95f && InsideLocal(L(at)) && L(at).Z > Z1;
    void Creep(Mimic g, float ft, float dt)
    {
        if (AnnexFires.Near(g.At, 1.3f) != null) { Sfx.Play3D(g.N, AnnexMesh.AssetPath("acid160.wav"), 10); SayNear(g.At, "It goes up like paper, and for a moment, in the fire, it's every shape at once.", 5, 6); Dead(g, "fire"); return; }
        if (DryAt(g.At)) { SayNear(g.At, "It cracks across, and slumps into a little heap of grey powder.", 5, 6); Dead(g, "dried out"); return; }
        if (g.Id == _evFirst && _dropT >= 0)
        {
            // off the counter: over the edge, and down flat
            _dropT += dt; float u = Mathf.Min(1, _dropT / 0.42f); g.At = g.Goal = _dropA.Lerp(_dropB, u) with { Y = Mathf.Lerp(_dropA.Y, _dropB.Y, u * u) + 0.1f * Mathf.Sin(Mathf.Min(1, u * 1.6f) * Mathf.Pi) }; g.N.GlobalPosition = g.At; g.N.Rotation = new Vector3(-1.1f * Mathf.Sin(u * Mathf.Pi), g.N.Rotation.Y, 0); if (u < 1) return;
            g.N.Rotation = new Vector3(0, g.N.Rotation.Y, 0); g.At = g.Goal = _dropB; _dropT = -1; g.Still = 1.1f; Sfx.Play3D(g.N, AnnexMesh.AssetPath("ev157_flop.wav"), 16); return;
        }
        if (_ev.Contains(g.Id))
        {
            // what it's being breathes, very slightly; and if nobody's looking, it settles itself
            if (_evTo.TryGetValue(g.Id, out var to) && !Watched(g.At))
            {
                if (g.At.DistanceTo(to) < 0.01f) _evTo.Remove(g.Id);
                else { if ((g.Go -= dt) <= 0) { g.Go = 0.85f; Sfx.Play3D(g.N, AnnexMesh.AssetPath($"ev157_feet_{Rng.Next(3)}.wav"), 11); } g.At = g.Goal = g.At.MoveToward(to, dt * 0.36f); g.N.Rotation = new Vector3(0, g.N.Rotation.Y + dt * 0.5f * Mathf.Sin(_t * 9), 0.05f * Mathf.Sin(_t * 26)); }
            }
            else if (g.N.Rotation.Z != 0) g.N.Rotation = new Vector3(0, g.N.Rotation.Y, 0);
            g.N.GlobalPosition = g.At; if (g.Skin != null) { float b = 1 + 0.014f * Mathf.Sin(_t * 2.8f + g.Id * 2); g.Skin.Scale = new Vector3(2 - b, b, 2 - b); } return;
        }   // (lying on its event room's counter)
        g.Wait -= dt; g.Think -= dt; if (g.Meal is { } meal) { Eat(g, meal, dt); return; }
        // somebody within reach, and nobody else to see it
        bool seen = Watched(g.At); if (!seen && g.Wait <= 0) foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished && ScpAttack.NumberOf(h) == null && h.Autonomous && h.GlobalPosition.DistanceTo(g.At + Vector3.Up * 0.65f) < 1.0f) { g.Meal = h; g.Eat = 0; h.KnockOut(); Sfx.Play3D(h, AnnexMesh.AssetPath("stick157.wav"), 8); SayNear(g.At, $"{char.ToUpper(h.Described[0])}{h.Described[1..]} bends down, picks something up, and doesn't straighten.", 5, 7); if (Log) GD.Print($"[157] takes {h.DisplayName}"); return; }
        Remark(g); if (seen) { g.Still = 1.2f; return; } if ((g.Still -= dt) > 0) return;
        if (g.Think <= 0)
        {
            g.Think = 3; AnnexWorld.Prey? best = null; float bd = 24; foreach (var q in AnnexWorld.Living(A)) { if (q.Npc is { } n && (ScpAttack.NumberOf(n) != null || !n.Autonomous)) continue; float d = q.At.DistanceTo(g.At); if (d < bd) { bd = d; best = q; } } foreach (var p in Players.All) if (p.Huntable && p.GlobalPosition.DistanceTo(g.At) is var d && d < bd) { bd = d; best = new AnnexWorld.Prey(p.GlobalPosition, null); }
            // it doesn't come to you: it lies a little way off, where you'll be
            if (best is { } b && g.Wait <= 0) { if (b.Npc == null && bd < 3.2f) g.Goal = g.At; else { var side = new Vector3(Mathf.Sin(g.Id * 1.7f + _t * 0.05f), 0, Mathf.Cos(g.Id * 1.7f + _t * 0.05f)) * Rnd(0.9f, 1.8f); g.Goal = b.At with { Y = AnnexWorld.FeetY(b) + 0.1f } + (b.Npc == null ? side : Vector3.Zero); } } else if (g.At.DistanceTo(g.Goal) < 0.8f) g.Goal = AnnexWorld.Somewhere(A, g.At, d => d.Open, 4, 22) ?? g.At;
        }
        if (g.At.DistanceTo(g.Goal) < 0.35f) return; var feet = g.At with { Y = g.At.Y + 0.1f }; var next = g.W.Advance(A, feet, Via(feet, g.Goal, (Z1, -1.6f)), 0.85f * dt, ft); g.At = next with { Y = AnnexWorld.Floor(A, next) + 0.004f }; g.N.GlobalPosition = g.At;
    }
    void Eat(Mimic g, NpcHuman h, float dt)
    {
        if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Vanished) { g.Meal = null; return; } g.Eat += dt; h.KnockedOut = Mathf.Max(h.KnockedOut, 70 * 6); g.At = (h.GlobalPosition with { Y = h.GlobalPosition.Y - 0.64f + 0.1f }); g.N.GlobalPosition = g.At; if (g.Eat < 22) return;
        g.Meal = null; if (Log) GD.Print($"[157] ate {h.DisplayName}"); h.Spill(h.Pack.ToList()); h.Vanish(); g.Food++; Grow(g); SayNear(g.At, "There's a pair of boots on the floor, side by side, laced.", 5, 6); if (g.Food >= 2 && Wake(g.At + new Vector3(0.4f, 0, 0.2f), 0.5f, "split") != null) { g.Food = 0.5f; Grow(g); }
    }
    /// <summary>Somebody else in the corridor sees another thing lying there, and says so.</summary>
    void Remark(Mimic g)
    {
        if ((int)(_t * 2) % 8 != g.Id) return; foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Autonomous && h.KnockedOut <= 0 && h.GlobalPosition.DistanceTo(g.At) is > 1.2f and < 5 && Player.GlobalPosition.DistanceTo(h.GlobalPosition) < 5 && h.CanSee(g.At) && _told.Add((g.Id, h.GetInstanceId()))) { SayNear(h, $"\"Is that anybody's {Guises[(int)(h.GetInstanceId() / 64 % (ulong)Guises.Length)].what.Split(' ', 2)[1]}?\"", 4, 5); return; }
    }

    // ---------------------------------------------------------------- in the hand

    void Take(Mimic g)
    {
        if (!g.On || g.Rider != null || g.Meal != null) return; if (Player.WearingNightVision > 0 || Telekill.Pieces(Player) > 0) { Say("It's a grey thing the size of a loaf, and it's breathing. You keep your hands to yourself.", 4); return; }
        if (_held >= 0) { Say("Your hand doesn't want to close.", 3); return; } g.Rider = Player; _held = g.Id; _on = 0; _stage = 0; g.N.Visible = false; g.S?.Stop(); Sfx.Play3D(Player, AnnexMesh.AssetPath("stick157.wav"), 6); Say("It's warm. It doesn't seem to want to come away from your fingers.", 4); if (Log) GD.Print($"[157] has hold of player {Player.Slot}");
    }
    void Off(string msg, float rest)
    {
        int i = _held; _held = -1; _on = 0; _stage = 0; Say(msg, 6); if (i < 0 || i >= _m.Count) return; var g = _m[i]; g.Rider = null; if (rest < 0 || !g.On) { Dead(g, "off a player"); return; }
        g.At = Player.GlobalPosition with { Y = AnnexWorld.Floor(A, Player.GlobalPosition) + 0.004f }; g.N.GlobalPosition = g.At; g.N.Visible = true; g.S?.Play(); g.Wait = rest; g.Still = 4;
    }
    public override bool UseItem(ItemNode it) { if (it.Data.TempName != "spray097" || _held < 0) return false; Off("You spray your own arm. It shrieks, on a note you feel more than hear, and drops off in a crust of salt.", -1); return true; }
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode || _held < 0) return; if (Player.KillTimer < 0) { int i = _held; _held = -1; if (i < _m.Count && _m[i].On) { _held = i; Off("", 20); _m[i].Food++; Grow(_m[i]); } _held = -1; return; }
        _on += dt; if (AnnexFires.Near(Player.GlobalPosition, 1.8f) != null) { Off("It feels the fire before you do. It lets go of you in a hurry, and doesn't get far.", -1); return; } if (DryAt(Player.GlobalPosition)) { Off("It tightens, and tightens, and goes to powder on your sleeve.", -1); return; }
        if (_on < Numb) return; Player.Injuries += Drain * dt * Mathf.Clamp(_on / 90, 0.6f, 2); int st = _on > 200 ? 3 : _on > 110 ? 2 : 1; if (st > 2) AnnexEffects.SpeedThisTick(0.75f);
        if (st > _stage) { _stage = st; Say(st switch { 1 => "Your hand has gone to sleep. You shake it. It's heavier than it should be.", 2 => "You look for the thing you picked up, and can't find where it stops and your sleeve begins.", _ => "There's no pain at all down that side. There's no anything." }, 6); }
        if (Player.Injuries >= 4) Player.KillAs(DeathKind.Default, null, "\"A pair of regulation orange trousers and one boot were recovered. Subject D-9341 is thought to have picked something up. Personnel are reminded that if they did not put it there, it is not theirs.\"");
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) { foreach (var g in _m) g.N.Visible = false; return; } Shared(dt); _dry = Mathf.MoveToward(_dry, _dryer ? 1 : 0, dt / 18); _puddle.Visible = _dry < 0.8f;
        if (_wake < 0 && Players.All.Any(p => InsideLocal(L(p.GlobalPosition)))) _wake = 75; if (_wake > 0 && !_spilt && !_dryer && (_wake -= dt) <= 0) Spill();
        foreach (var g in _m) if (g.On && g.Rider == null) Creep(g, ft, dt); else if (g.On && g.Rider is { } r && !GodotObject.IsInstanceValid(r)) Dead(g, "went with them");
    }
    public override void JoinerTick(float dt) { _t += dt; Shared(dt); }
    void Shared(float dt) { if (_lamp.Visible) _fan.RotateObjectLocal(Vector3.Forward, dt * 14); _hh!.Hear(this, dt); foreach (var g in _m) g.H?.Hear(this, dt); Look(dt); }

    public override void SaveLive(Dictionary<string, string> into) { into[Live.Key("157")] = Live.Of(_spilt, _wake, _dryer, _dry); into[Live.Key("157") + ".m"] = Live.List(_m.Where(g => g.On), g => Live.Of(g.Id, g.At, g.Food, g.Rider != null)); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "157", 4, out var s)) return; _spilt = s.B(0); _wake = s.F(1); _dryer = s.B(2); _dry = s.F(3); _lamp.Visible = _dryer; _hh!.Play(_dryer);
        foreach (var q in Live.Each(from, "157", ".m")) { var g = _m[q.I(0)]; if (g.On) continue; g.On = true; g.Food = q.F(2); g.At = g.Goal = q.V(1); g.N.GlobalPosition = g.At; g.N.Visible = true; Grow(g); g.S?.Play(); if (q.B(3)) _again = g.Id; }
    }
    int _again = -1;
    public override void AfflictionsRestored() { if (_held < 0) return; if (_held < _m.Count && _m[_held] is { On: true } g) { g.Rider = Player; g.N.Visible = false; g.S?.Stop(); } else _held = -1; }
    public override void OutTest() { Spill(); var g = _m.First(x => x.On); g.At = g.Goal = W(new Vector3(0.4f, 0.004f, -3)); g.N.GlobalPosition = g.At; }
    public override string Describe() => $"wake {_wake:0} spilt {_spilt} dry {_dry:0.00} on [{string.Join(" ", _m.Where(g => g.On).Select(g => $"{g.Id}@{L(g.At):0.0} food {g.Food:0.0}{(g.Rider != null ? " riding" : "")}{(g.Meal != null ? $" eating {g.Eat:0}" : "")} as {(g.Skin == null ? "itself" : g.Shown)}"))}] held {_held} {_on:0} inj {Player.Injuries:0.00} kill {Player.KillTimer:0}";

    int _tst; NpcHuman? _tn; public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 157 {arg}: {s}"); _tst++; void Go(Vector3 l, float yaw = 180) { Player.Teleport(W(l + new Vector3(0, 0.7f, 0)), Mathf.DegToRad(RootYawDeg + yaw)); Player.PitchDeg = 0; }
        switch (arg)
        {
            case "state": if (_tst == 4) P(Describe()); break;
            case "take": if (_tst == 1) { Go(new Vector3(0.2f, 0, 5.4f)); Player.Injuries = 1; Spill(); } if (_tst == 4) { P(Describe()); P(A.PressAt(_m[0].N.GlobalPosition)); } if (_tst == 8) _on = 111; if (_tst == 11) { _dryer = true; _dry = 1; } if (_tst is 6 or 10 or 14) P(Describe() + " | " + Messages.Text); break;
            case "nv": if (_tst == 1) { Go(new Vector3(0.2f, 0, 5.4f)); Spill(); Player.WearingNightVision = 1; } if (_tst == 4) { P(Describe()); Take(_m[0]); P(Describe() + " | " + Messages.Text); } break;
            case "eat": if (_tst == 1) { Go(new Vector3(0, 0, 1), 0); Spill(); _m[0].Food = 1; _tn = Human(NpcHuman.Kind.ClassD, Wet + new Vector3(0.3f, 0, 0.5f), 0, "D-1570"); _tn.MakeAutonomous(HumanRole.ClassD, _tn.B, 0); _tn.State = 99; } if (_tst == 7 && _m[0].Meal != null) _m[0].Eat = 21; if (_tst % 4 == 0) P(Describe() + $" npc {(_tn != null && GodotObject.IsInstanceValid(_tn) ? $"{L(_tn.GlobalPosition):0.0} out {_tn.KnockedOut:0} gone {_tn.Vanished}" : "-")}"); break;
            case "creep": if (_tst == 1) { Go(new Vector3(0, 0, 1), 0); Spill(); } if (_tst % 5 == 0) P(Describe() + $" goal {L(_m[0].Goal):0.0}"); break;
            case "fire": if (_tst == 1) { Go(new Vector3(-1.4f, 0, 5)); Spill(); } if (_tst == 3) AnnexFires.Start(Root, _m[0].At, 0.6f, 20); if (_tst is 2 or 6) P(Describe()); break;
        }
    }

    const string Incident = @"INCIDENT 157-3

14:02  Staff room, Sector 4. One couch reported missing.
14:05  Same couch reported found, by a different member of staff, two rooms away.
14:20  Nobody remembers ordering a second couch.
14:41  Dr. Hale sits down.

Recommendations:
1. Furniture is to be numbered.
2. Things you need are never just lying there. If one is, ask the person next to you what they see. If they say something else, walk away, both of you.
3. The sprinkler over Bench 2 is to be capped. This is the third time I have asked.";
    const string DocText = @"Item #: SCP-157

Object Class: Euclid

Special Containment Procedures: Samples of SCP-157 are to be kept in airtight containers in a dry room. No food, drink or damp clothing is to be brought in. In the event of a breach the area is to be heated and dried.

Description: SCP-157 is a colourless, soft-bodied predator. Dry, it is a grey powder, and will keep for ten years or more. Wet, it wakes.

SCP-157 has no fixed appearance. Those who see it see something they would like to find: first aid, a mask, a fresh battery. No two observers need agree. It lies still while it is looked at. Cameras and night vision equipment are not deceived.

A person who picks it up will find that it is warm and does not come away. The contact is painless, and the area goes numb. The rest takes some minutes.

Fed, it grows, and at about five kilograms divides.

Known to stop it: fire; salt; dry air. The dryer in this room will reduce an active specimen in under half a minute.

Note: material of the kind catalogued as SCP-148 prevents the deception.";
}
