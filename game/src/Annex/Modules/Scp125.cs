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
/// SCP-125 "Contagious Reflection" (Agent Circeus). User-approved card 2026-12-22. HCZ Level 3: a dark room of dulled metal watched in
/// infrared, padded mirror boxes under fine mesh, face meshes by the door, a bin for reflective things. It is out: a black dot 17 mm
/// across that lives only in reflections and hops between mirrors, windows, monitors and wet floors. Look at its surface for a couple of
/// seconds and it's in your eye; more dots come over several minutes, until there's hardly anything between them. It passes to people you
/// look at closely; they stumble, and the armed ones shoot wildly. A face mesh or night vision protects, and shut eyes (hold the blink
/// key) keep it from spreading (user 2026-12-22). SCP-500 or 006 cures it. It runs from light: chase it into a mirror box, shut the lid.
/// </summary>
public sealed class Scp125 : AnnexModule
{
    public const string Mesh = "mask125", Lamp = "lamp125";
    public override string Number => "125";
    public override string Title => "Contagious Reflection";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8.4f;
    public override float Depth => 11.6f;
    public override int EntranceKey => 3;   // no clearance given: Euclid default, Level 3

    const float H = 2.8f, Zd = 3.7f, Look = 2f, Blind = 300f, Near = 5.5f;
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    sealed class Spot { public Func<Transform3D?> At = null!; public Vector2 Half; public int Box = -1; }
    sealed class MirrorBox { public Vector3 At; public float Yaw; public Node3D Lid = null!; public bool Open; public float T; }
    readonly List<Spot> _spots = new(); readonly MirrorBox[] _box = new MirrorBox[3]; Node3D _dot = null!; Spot? _cur; Vector2 _uv; float _t, _hop = 6, _gatherT, _chased, _npcT; int _held = -1; Label3D _ir = null!; SpotLight3D? _beam; int _run;
    float _dots, _stare, _flash; bool _mesh;                       // each player's own
    readonly Dictionary<NpcHuman, (float t, float shot)> _eyes = new(); readonly Dictionary<NpcHuman, float> _facing = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.9f, -0.12f, 8.05f), new Vector3(-1.87f, 1.09f, 10.4f));
    public override float? PhotoFov => 14;

    public static void RegisterItems()
    {
        const float S = 1f / Units.BlitzToMeters;
        ItemTemplates.Register("Face Mesh", Mesh, "annexgen:mask125", "annexgen:icon:mask125", "", S).Snd(0);
        ItemTemplates.Register("Hand Lamp", Lamp, "annexgen:lamp125", "annexgen:icon:lamp125", "", S).Snd(1);
    }

    public override void Build()
    {
        float hw = Width / 2; var dull = AnnexMesh.Solid(new Color(0.3f, 0.305f, 0.31f), 1); var floor = AnnexKit.Mat("concretefloor.jpg");
        Shell(floor, AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("concrete.jpg"), H);
        Partition(new Vector3(-hw, 0, Zd), new Vector3(hw, 0, Zd), H, AnnexKit.Mat("concretewall.jpg"), new AnnexKit.Hole(hw + 1.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(1.4f, 0, Zd), 0);
        Kit.Light(new Vector3(-0.8f, H - 0.15f, 1.8f), new Color(1f, 0.9f, 0.75f), 1.0f, 6.5f); foreach (var (x, z) in new[] { (-2f, 8f), (2.2f, 9f) }) Kit.Light(new Vector3(x, H - 0.15f, z), new Color(0.78f, 0.45f, 0.36f), 2.5f, 9f);
        if (Annex.PhotoMode) Kit.Light(new Vector3(-1.9f, 2.2f, 8.2f), new Color(1, 1, 1), 0.9f, 5);
        // dulled plates along the walls: nothing in here gives anything back
        for (int i = 0; i < 5; i++) foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (hw - 0.02f), 1.1f, Zd + 0.95f + i * 1.45f), new Vector3(0.03f, 1.8f, 1.36f), dull, 1f, false);
        for (int i = 0; i < 5; i++) Kit.Box(new Vector3(-hw + 0.9f + i * 1.65f, 1.3f, Depth - 0.02f), new Vector3(1.56f, 2.2f, 0.03f), dull, 1f, false);

        // the boxes: two stand open and empty, the third had it in
        for (int i = 0; i < 3; i++)
        {
            var (at, yaw) = i switch { 0 => (new Vector3(-1.9f, 0, Depth - 1.2f), 0f), 1 => (new Vector3(1.0f, 0, Depth - 1.2f), 0f), _ => (new Vector3(hw - 0.9f, 0, 7.2f), 90f) };
            Model("box125", at, yaw, true); var b = new MirrorBox { At = at, Yaw = yaw, Open = true, T = 1 }; var turn = new Node3D { Position = at + new Vector3(0, 1.36f, -0.235f).Rotated(Vector3.Up, Mathf.DegToRad(yaw)), RotationDegrees = new Vector3(0, yaw, 0) }; Root.AddChild(turn);
            b.Lid = AnnexModels.Make("lid125")!; turn.AddChild(b.Lid); _box[i] = b; int k = i; var cl = ClickBox(at + new Vector3(0, 1.25f, 0), new Vector3(0.36f, 0.42f, 0.36f), 2f, () => Lid(k));
            WallMount(Kit.Plate($"{(char)('A' + i)}", at + new Vector3(0, 0.62f, -0.17f).Rotated(Vector3.Up, Mathf.DegToRad(yaw)), yaw + 180, 0.12f, AnnexPlates.Style.White), "125 box" + i);
            var mir = new Vector3(0, 1.06f, 0.1f).Rotated(Vector3.Up, Mathf.DegToRad(yaw)) + at; var basis = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(yaw + 180), 0)); _spots.Add(new Spot { Half = new Vector2(0.16f, 0.16f), Box = i, At = () => Root.GlobalTransform * new Transform3D(basis, mir) });
        }
        Pose(1);
        _dot = AnnexModels.Make("dot125")!; if (Annex.PhotoMode) { Root.AddChild(_dot); _dot.Position = new Vector3(-1.87f, 1.09f, Depth - 1.2f + 0.095f); _dot.RotationDegrees = new Vector3(0, 180, 0); }
        // the front: meshes on their rail, the bin, the infrared picture
        WallMount(Model("maskrail125", new Vector3(-hw + 0.005f, 1.62f, 2.3f), -90), "125 rail"); Kit.Box(new Vector3(-hw + 0.28f, 0.9f, 2.3f), new Vector3(0.45f, 0.03f, 1.3f), AnnexKit.Mat("wood.jpg"), 1f, true); foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(-hw + 0.28f, 0.44f, 2.3f + s * 0.58f), new Vector3(0.4f, 0.88f, 0.04f), AnnexKit.Mat("wood.jpg"), 1f, false);
        for (int i = 0; i < 2; i++) Item("Face Mesh", Mesh, new Vector3(-hw + 0.28f, 0.92f, 2.0f + i * 0.34f)); Turn(Item("Hand Lamp", Lamp, new Vector3(-hw + 0.28f, 0.92f, 2.72f)), 30);
        Model("bin125", new Vector3(-0.72f, 0, Zd - WallT / 2 - 0.32f), 0, true); WallMount(Kit.Plate("NO REFLECTIVE OBJECTS\nGLASSES - PENS - WATCHES - PHONES", new Vector3(-0.72f, 1.6f, Zd - WallT / 2 - 0.004f), 180, 0.75f, AnnexPlates.Style.Caution), "125 bin");
        WallMount(Model("irmon125", new Vector3(-1.9f, 1.6f, Zd - WallT / 2 - 0.004f), 0), "125 ir"); _ir = new Label3D { Position = new Vector3(-1.9f + 0.265f, 1.62f, Zd - WallT / 2 - 0.004f - 0.2275f), RotationDegrees = new Vector3(0, 180, 0), PixelSize = 0.0008f, FontSize = 46, Width = 0.54f / 0.0008f, AutowrapMode = TextServer.AutowrapMode.WordSmart, OutlineSize = 0, Shaded = false, DoubleSided = false, Modulate = new Color(0.55f, 0.8f, 0.6f), HorizontalAlignment = HorizontalAlignment.Left }; if (AnnexPlates.Courier is { } cf) _ir.Font = cf; Root.AddChild(_ir);
        Model("desk", new Vector3(hw - 0.5f, 0, 1.6f), 90, true); Doc("Document SCP-125", DocText, new Vector3(hw - 0.5f, 0.79f, 1.25f)); Doc("SCP-125 Protocol 125-b", Protocol, new Vector3(hw - 0.45f, 0.79f, 1.85f));
        // the second modelling pass (user 2026-12-23)
        Model("curtain125", new Vector3(0.5f, 0, Zd + WallT / 2 + 0.12f), 0); Model("ircam125", new Vector3(-3.65f, 0, 4.35f), 210, true); Model("paint125", new Vector3(-3.6f, 0, 0.55f), 90, true);
        Kit.Box(new Vector3(-2.75f, 1.6f, Zd - WallT / 2 - 0.035f), new Vector3(0.18f, 0.24f, 0.07f), AnnexModels12.Dark, 1f, false); AnnexMesh.Tube(Root, new[] { new Vector3(-2.25f, 1.6f, Zd - WallT / 2 - 0.06f), new Vector3(-2.45f, 1.56f, Zd - WallT / 2 - 0.04f), new Vector3(-2.66f, 1.6f, Zd - WallT / 2 - 0.04f) }, _ => 0.009f, AnnexModels12.Dark, 14, 8); AnnexMesh.Cyl(Root, new Vector3(-2.75f, (1.72f + H) / 2, Zd - WallT / 2 - 0.02f), 0.014f, H - 1.72f, AnnexMesh.Solid(new Color(0.35f, 0.36f, 0.37f), 0.7f, 0.2f), null, 14);
        for (int i = 0; i < 5; i++) foreach (int s in new[] { -1, 1 }) foreach (int a in new[] { -1, 1 }) foreach (float y in new[] { 0.28f, 1.1f, 1.92f }) AnnexMesh.Ball(Root, new Vector3(s * (hw - 0.036f), y, Zd + 0.95f + i * 1.45f + a * 0.62f), 0.013f, dull, new Vector3(0.6f, 1, 1));
        for (int i = 0; i < 5; i++) foreach (int a in new[] { -1, 1 }) foreach (float y in new[] { 0.28f, 1.3f, 2.32f }) AnnexMesh.Ball(Root, new Vector3(-hw + 0.9f + i * 1.65f + a * 0.72f, y, Depth - 0.036f), 0.013f, dull, new Vector3(1, 1, 0.6f));
        if (Annex.PhotoMode) return;
        A.AddChild(_dot); AnnexRoomSync.Spawned.Add(_dot); _dot.Visible = false; var th = NpcHuman.AddThreat(_dot, false, null, () => _held < 0 && _cur != null); th.Label = "125"; th.Nav = true;
        AnnexEffects.Contagions.Add(new("125", new Color(0.2f, 0.2f, 0.24f), () => _dots <= 0 ? 0 : _dots > 50 ? 1 : 0.3f, () => Mathf.Clamp(_dots / 100, 0, 1)));
        AnnexEffects.Debuffs.Add(() => _dots <= 0 ? null : ("blurred", "Dots in your eyes", _dots > 50, Mathf.Clamp(_dots / 100, 0, 1))); AnnexEffects.CuredAll += () => { _dots = 0; _stare = 0; };
    }

    // ---------------------------------------------------------------- where it can be

    (int, int, int) _from;
    void Gather()
    {
        // (the same mirrors and screens as last time: keep the list, it took 7 ms to make)
        var now = (AnnexKit.Shiny.Count(s => GodotObject.IsInstanceValid(s.n)), SecurityCam.All.Count(c => GodotObject.IsInstanceValid(c) && c.ScreenHolder != null), AnnexWater.Spots.Aggregate(17, (h, s) => System.HashCode.Combine(h, s.at)));
        if (now == _from) return; _from = now;
        _spots.RemoveAll(s => s.Box < 0);
        foreach (var (n, at, face, half) in AnnexKit.Shiny) if (GodotObject.IsInstanceValid(n)) { var b = Basis.LookingAt(-face, Mathf.Abs(face.Y) > 0.9f ? Vector3.Forward : Vector3.Up); _spots.Add(new Spot { Half = half, At = () => GodotObject.IsInstanceValid(n) && n.IsInsideTree() ? (n.GlobalTransform * new Transform3D(b, at)).Orthonormalized() : null }); }
        foreach (var c in SecurityCam.All) { var cam = c; if (GodotObject.IsInstanceValid(cam) && cam.ScreenHolder != null) _spots.Add(new Spot { Half = new Vector2(0.15f, 0.11f), At = () => GodotObject.IsInstanceValid(cam) && cam.ScreenHolder is { } h && GodotObject.IsInstanceValid(h) && cam.ScreenGlobal is { } g ? new Transform3D(h.GlobalBasis.Orthonormalized(), g) : null }); }
        foreach (var (at, r) in AnnexWater.Spots) { var p = at; _spots.Add(new Spot { Half = Vector2.One * r * 0.5f, At = () => new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2), p) }); }
        if (Log && _run++ == 0) GD.Print($"[125] {_spots.Count} surfaces");
    }

    Vector3 Face(Transform3D t) { var z = t.Basis.Z.Normalized(); return z; }
    Vector3? Where() => _cur?.At() is { } t ? t.Origin + t.Basis.X.Normalized() * _uv.X + t.Basis.Y.Normalized() * _uv.Y + Face(t) * 0.006f : null;

    /// <summary>Off to another reflection. Chased, it goes away from the light, and by preference toward its boxes.</summary>
    void Hop(PlayerController? from)
    {
        var at = Where() ?? W(new Vector3(0, 1.2f, 9)); var home = W(new Vector3(0, 1, 9)); var me = from ?? Players.Nearest(at); bool atHome = L(at) is var l && InsideLocal(l) && l.Z > Zd;
        var all = _spots.Where(s => s != _cur && !(s.Box >= 0 && !_box[s.Box].Open)).Select(s => (s, p: s.At()?.Origin)).Where(x => x.p != null).Select(x => (x.s, p: x.p!.Value, d: x.p.Value.DistanceTo(at))).Where(x => Mathf.Abs(x.p.Y - at.Y) < 5).ToList(); if (all.Count == 0) return;
        Spot pick;
        if (from != null && atHome && _chased >= 2) pick = all.OrderBy(x => x.s.Box >= 0 ? 0 : 1).ThenBy(x => -x.p.DistanceTo(from.GlobalPosition)).First().s;     // nowhere left but a box
        else if (from != null)
        {
            // kept at it, it only ever goes nearer home; from the last surface on the way, into a box
            float here = at.DistanceTo(home); var on = _chased >= 1.5f ? all.Where(x => x.s.Box < 0 && x.p.DistanceTo(home) < here - 1).ToList() : all.Where(x => x.s.Box < 0 || atHome).ToList();
            pick = on.Count > 0 ? on.OrderBy(x => x.d * 0.6f + x.p.DistanceTo(home) * 0.3f - Mathf.Min(8, x.p.DistanceTo(from.GlobalPosition))).First().s : all.OrderBy(x => x.s.Box >= 0 ? 0 : 1).ThenBy(x => x.d).First().s;
        }
        else { var near = all.Where(x => x.d < 16 && x.s.Box < 0).OrderBy(x => (me != null ? x.p.DistanceTo(me.GlobalPosition) : 0) + Rnd(0, 12)).ToList(); pick = near.Count > 0 ? near[0].s : all.OrderBy(x => x.d).First().s; }
        _cur = pick; _uv = new Vector2(Rnd(-1, 1) * pick.Half.X, Rnd(-1, 1) * pick.Half.Y); _rest = 0; if (from != null) _chased++;
        // quick: nobody near, it takes its time; near somebody it hardly stays anywhere (user 2026-12-23: "doesnt appear to be very fast")
        _hop = from != null ? Rnd(3, 5) : Players.NearestDistance(Where() ?? at) < 22 ? Rnd(1.3f, 3.4f) : Rnd(6, 14);
        if (from == null && Players.NearestDistance(at) < 9) Sfx.Play3D(_dot, AnnexMesh.AssetPath("flit125.wav"), 5, 0.25f);
        if (Log) GD.Print($"[125] hop to {(pick.Box >= 0 ? "box " + pick.Box : "surface")} {L(Where() ?? default):0.0}{(from != null ? $", chased {_chased}" : "")}");
    }

    void Pose(float dt) { foreach (var b in _box) if (b != null) { b.T = Mathf.MoveToward(b.T, b.Open ? 1 : 0, dt * 3); b.Lid.RotationDegrees = new Vector3(Mathf.SmoothStep(0, 1, b.T) * 112, 0, 0); } }

    void Lid(int k)
    {
        var b = _box[k]; b.Open = !b.Open; Sound("SFX\\Interact\\PickItem2.ogg", b.At + Vector3.Up * 1.2f, 6, 0.6f);
        if (!b.Open && _cur?.Box == k) { _held = k; _chased = 0; Say("You bring the padded lid down. Through the mesh, a black dot runs once round the inside of the box, and stops.", 6); if (Log) GD.Print($"[125] shut in box {k}"); }
        else if (b.Open && _held == k) { _held = -1; _hop = 4; Say("You lift the lid. There's a dot on the mirror. Then there isn't.", 5); if (Log) GD.Print("[125] let out"); }
    }

    // ---------------------------------------------------------------- the lamp and the mesh

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName == Mesh) { _mesh = !_mesh; Inv.SelectedItem = null; Say(_mesh ? "You pull the mesh down over your face. Everything goes a shade darker." : "You push the mesh back off your face.", 4); return true; }
        if (item.Data.TempName != Lamp) return false; Inv.SelectedItem = item; Say("The lamp is on. Point it at whatever you want gone.", 4); return true;
    }
    bool Protected => _mesh || Player.WearingNightVision > 0;

    /// <summary>In the player's sight: within so many degrees of where they look, close enough, nothing between.</summary>
    bool Watching(PlayerController p, Vector3 at, float range, float cos)
    {
        var e = p.Camera.GlobalPosition; var d = at - e; float len = d.Length(); if (len > range || len < 0.01f || (-p.Camera.GlobalBasis.Z).Dot(d / len) < cos) return false;
        return Root.GetWorld3D().DirectSpaceState.CastClear(Ray.Q(e, at - d / len * 0.12f, 1 | DoorNode.DoorLayer));
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; Pose(dt); if (Annex.PhotoMode) return;
        if ((_gatherT -= dt) <= 0) { _gatherT = 25; var keep = _cur?.At()?.Origin; bool boxed = _cur?.Box >= 0; var was = _from; Gather(); if (_from != was && _cur != null && !boxed && keep is { } k) _cur = _spots.OrderBy(s => s.At()?.Origin.DistanceTo(k) ?? 999).First(); }
        if (_cur == null) { _cur = _held >= 0 ? _spots.First(s => s.Box == _held) : _spots.Where(s => s.Box < 0).OrderBy(s => s.At()?.Origin.DistanceTo(W(new Vector3(0, 1, -3))) ?? 999).FirstOrDefault() ?? _spots[0]; _uv = Vector2.Zero; }
        _chased = Mathf.Max(0, _chased - dt * 0.09f);
        // it looks about: creeps, and turns toward whoever is near
        if (Where() is { } at && _cur.At() is { } tr)
        {
            var who = Players.Nearest(at); var aim = who != null && who.GlobalPosition.DistanceTo(at) < 6 ? new Vector2((who.Camera.GlobalPosition - tr.Origin).Dot(tr.Basis.X.Normalized()), (who.Camera.GlobalPosition - tr.Origin).Dot(tr.Basis.Y.Normalized())) : new Vector2(Mathf.Sin(_t * 0.4f), Mathf.Cos(_t * 0.31f)) * _cur.Half;
            aim = new Vector2(Mathf.Clamp(aim.X, -_cur.Half.X, _cur.Half.X), Mathf.Clamp(aim.Y, -_cur.Half.Y, _cur.Half.Y));
            // darts: a dash across the glass, a moment's stop, off again; every other one toward whoever is looking
            if ((_rest -= dt) <= 0) { _rest = Rnd(0.14f, 0.5f); _dash = Rng.Next(2) == 0 ? aim : new Vector2(Rnd(-1, 1) * _cur.Half.X, Rnd(-1, 1) * _cur.Half.Y); }
            _uv = _uv.MoveToward(_dash, dt * 1.2f); _dot.Visible = true; _dot.GlobalTransform = new Transform3D(tr.Basis.Orthonormalized(), at);
        }
        else { _dot.Visible = false; if (_held < 0) _hop = Mathf.Min(_hop, 0.5f); }
        _eyed -= dt; if (_held < 0 && (_hop -= dt) <= 0 && _eyed <= 0 && !(_cur.Box >= 0 && _chased > 0.5f)) Hop(null);
        // the light of whoever carries the lamp
        var bearer = Players.All.FirstOrDefault(p => Players.Usable(p, false) && p.KillTimer >= 0 && p.Inv?.SelectedItem?.Data.TempName == Lamp && !p.Inv.InvOpen);
        if (bearer != null)
        {
            if (_beam == null) { _beam = new SpotLight3D { SpotRange = 13, SpotAngle = 24, LightEnergy = 2.4f, LightColor = new Color(1f, 0.95f, 0.82f), SpotAngleAttenuation = 0.8f }; A.AddChild(_beam); }
            _beam.Visible = true; _beam.GlobalTransform = bearer.Camera.GlobalTransform.TranslatedLocal(new Vector3(0.14f, -0.15f, -0.58f)); _flash -= dt;
            if (_held < 0 && _flash <= 0 && Where() is { } w && Watching(bearer, w, 11, 0.975f)) { _flash = 0.4f; Sfx.Play3D(_dot, AnnexMesh.AssetPath("flit125.wav"), 6, 0.5f); Hop(bearer); }
        }
        else if (_beam != null) _beam.Visible = false;
        string pic = _held >= 0 ? $"BOX {(char)('A' + _held)}:  1 OBJECT\nCONTAINED" : _cur?.Box >= 0 ? $"BOX {(char)('A' + _cur.Box)}:  1 OBJECT\nLID OPEN" : "BOX A:  EMPTY\nBOX B:  EMPTY\nBOX C:  EMPTY\n\nBREACH 125-b"; if (_ir.Text != "IR CAM 3\n----------\n" + pic) _ir.Text = "IR CAM 3\n----------\n" + pic;
        Eyes(dt);
    }

    /// <summary>People who have it: they feel their way about, and those with a gun shoot at what they think they see.</summary>
    void Eyes(float dt)
    {
        if ((_npcT += dt) < 0.25f) return; float sd = _npcT; _npcT = 0; var dotAt = _held < 0 ? Where() : null;
        if (dotAt is { } da) foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && !_eyes.ContainsKey(h) && !h.HasNightVision && ScpAttack.NumberOf(h) == null && h.GlobalPosition.DistanceTo(da) < 2.6f && Rng.Next(60) == 0 && AnnexWorld.Clear(A, h.GlobalPosition + Vector3.Down * 0.6f, da with { Y = h.GlobalPosition.Y - 0.6f })) { Catch(h); break; }
        foreach (var (h, e) in _eyes.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead) { _eyes.Remove(h); continue; } float t = e.t + sd, shot = e.shot - sd; h.SpeedScale = 0.55f; h.Fear = Mathf.Max(h.Fear, 20);
            if (shot <= 0)
            {
                shot = Rnd(3, 9); if (h.Type == NpcHuman.Kind.Guard || h.HasGun) Wild(h); else if (Rng.Next(3) == 0 && h.GlobalPosition.DistanceTo(Players.Nearest(h.GlobalPosition)?.GlobalPosition ?? Vector3.One * 999) < 8) using (Players.FocusOn(Players.Nearest(h.GlobalPosition))) SayNear(h.GlobalPosition, "\"There's spots. There's spots in everything!\"", 4);
            }
            if (t > 240) { _eyes.Remove(h); h.SpeedScale = 0.8f; } else _eyes[h] = (t, shot);
        }
    }
    void Catch(NpcHuman h) { _eyes[h] = (0, Rnd(4, 8)); Sfx.Play3D(h, AnnexMesh.AssetPath("flit125.wav"), 6, 0.5f); if (Log) GD.Print($"[125] {h.DisplayName} has it"); }
    void Wild(NpcHuman h)
    {
        var from = h.GlobalPosition + Vector3.Up * 0.45f; float a = Rnd(0, Mathf.Tau); var dir = new Vector3(Mathf.Cos(a), Rnd(-0.08f, 0.08f), Mathf.Sin(a)); Sfx.Play3D(h, "SFX\\General\\Gunshot.ogg", 35, 1); NpcHuman.Noise(from, 30);
        var hit = Root.GetWorld3D().DirectSpaceState.Cast(Ray.Q(from, from + dir * 30, 1 | DoorNode.DoorLayer)); float len = hit.Count > 0 ? from.DistanceTo((Vector3)hit["position"]) : 30;
        foreach (var p in Players.All) if (Players.Usable(p, false) && p.KillTimer >= 0) { var d = p.GlobalPosition - from; float t = d.Dot(dir); if (t > 0 && t < len && (from + dir * t).DistanceTo(p.GlobalPosition) < 0.5f) using (Players.FocusOn(p)) p.Shot(1, false, "\"Subject D-9341 was shot by a security officer who could not have seen him. Protocol 125-b applies to the whole corridor.\"", from); }
        foreach (var n in NpcHuman.All.ToList()) if (n != h && GodotObject.IsInstanceValid(n) && !n.IsDead && ScpAttack.NumberOf(n) == null) { var d = n.GlobalPosition - from; float t = d.Dot(dir); if (t > 0 && t < len && (from + dir * t).DistanceTo(n.GlobalPosition) < 0.4f) { n.Hurt(25); break; } }
        if (Log) GD.Print($"[125] {h.DisplayName} shoots at nothing");
    }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Player.KillTimer < 0 || Annex.PhotoMode) return; bool shut = Player.EyesClosed;
        if (_mesh) { if (!Inv.Slots.Any(i => i?.Data.TempName == Mesh)) _mesh = false; else A.Ui.Tint(new Color(0.02f, 0.02f, 0.02f, 0.34f)); }
        if (_dots <= 0)
        {
            bool seen = _held < 0 && !Protected && !shut && Where() is { } w && Watching(Player, w, Near, 0.95f);
            // or from a partner who has it
            if (!seen && !Protected && !shut && Players.Multi) foreach (var p in Players.All) if (p != Player && Players.Usable(p, false) && _mates.TryGetValue(p, out var m) && m > 5 && Watching(Player, p.Camera.GlobalPosition, 1.8f, 0.97f)) seen = true;
            if (seen) _eyed = 0.3f;      // it stays for whoever is looking at it
            _stare = seen ? _stare + dt : Mathf.Max(0, _stare - dt); if (seen && _stare > 0.4f && _stare - dt <= 0.4f) Say("Something small and black, just there. It's looking at you.", 3);
            if (_stare >= Look) { _stare = 0; _dots = 1; if (!Player.CantHear) Sfx.Play2D(Player, AnnexMesh.AssetPath("flit125.wav"), 0.8f); Say("The dot jumps. You blink, and it's still there, wherever you look.", 6); if (_cur?.Box < 0) Hop(null); if (Log) GD.Print($"[125] in player {Player.Slot}'s eye"); }
        }
        _mates[Player] = _dots; if (_dots <= 0) return;
        if (!shut) { _dots = Mathf.Min(100, _dots + dt * 100 / Blind); }        // closed eyes: nothing to be reflected in
        A.Ui.Dots125(shut ? 0.0001f : 0.03f + _dots / 100 * 0.97f);
        if (_dots > 60) AnnexEffects.SpeedThisTick(1 - (_dots - 60) / 160);
        if (Protected || shut) return;
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && !_eyes.ContainsKey(h) && !h.HasNightVision && ScpAttack.NumberOf(h) == null && Watching(Player, h.GlobalPosition + Vector3.Up * 0.85f, 2.3f, 0.95f)) { float f = (_facing.TryGetValue(h, out var x) ? x : 0) + dt; _facing[h] = f; if (f < Look) break; _facing.Remove(h); Catch(h); Say("They flinch, and rub one eye. Then the other.", 4); break; }
    }
    readonly Dictionary<PlayerController, float> _mates = new(); float _rest, _eyed; Vector2 _dash;

    public override bool CanBreach => _held >= 0;
    public override bool ForceBreach() { if (_held < 0) return false; _box[_held].Open = true; _held = -1; _hop = 1; return true; }
    public override string[] Afflictions => new[] { "_dots", "_mesh" };
    public override string[] PerPlayer => new[] { "_dots", "_mesh", "_stare" };
    public override void SaveLive(Dictionary<string, string> into) { var p = Where() ?? W(new Vector3(0, 1, -3)); into["Annex125.s"] = FormattableString.Invariant($"{_held};{string.Join("", _box.Select(b => b.Open ? 1 : 0))};{p.X:0.00};{p.Y:0.00};{p.Z:0.00}"); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex125.s", out var s) || s.Split(';') is not { Length: 5 } f) return; float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
        _held = (int)N(0); for (int i = 0; i < 3; i++) { _box[i].Open = f[1][i] == '1'; } Pose(9); Gather(); _gatherT = 25; var at = new Vector3(N(2), N(3), N(4)); _cur = _held >= 0 ? _spots.First(x => x.Box == _held) : _spots.OrderBy(x => x.At()?.Origin.DistanceTo(at) ?? 999).First(); _uv = Vector2.Zero;
    }
    public override string Describe() => $"dot {(_held >= 0 ? "held in " + _held : Where() is { } w ? L(w).ToString("0.0") : "-")} box {_cur?.Box} chased {_chased:0.0} dots {_dots:0.0} stare {_stare:0.0} mesh {_mesh} spots {_spots.Count} people {_eyes.Count}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 18;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 125 {arg}: {s}");
        void Stand(Vector3 g, float back = 1.6f) { if (_cur?.At() is not { } t) return; var n = Face(t) with { Y = 0 }; n = n.LengthSquared() < 0.01f ? Vector3.Back : n.Normalized(); var e = g + n * back; float fy = AnnexWorld.Floor(A, e) + 0.02f; Player.Teleport(e with { Y = fy }, 0); var d = (g - Player.Camera.GlobalPosition).Normalized(); Player.Teleport(e with { Y = fy }, Mathf.Atan2(-d.X, -d.Z)); Player.SetPitch(Mathf.Asin(d.Y)); }
        _tst++;
        switch (arg)
        {
            case "look" or "mask":
                if (_tst == 1) { _hop = 99; if (arg == "mask") { Inv.PickItem(Item("Face Mesh", Mesh, PlayerLocal + Vector3.Up * 0.3f)); UseItem(Inv.Slots.First(i => i?.Data.TempName == Mesh)!); } } if (_tst is >= 2 and < 7 && _dots <= 0 && Where() is { } w) Stand(w); if (_tst is 7 or 14) P(Describe());
                if (_tst == 4 && Where() is { } q && _cur?.At() is { } ct) { var e = Player.Camera.GlobalPosition; var h = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(e, q, 1 | DoorNode.DoorLayer)); P($"eye {L(e):0.0} dot {L(q):0.0} face {Face(ct):0.0} aim {(-Player.Camera.GlobalBasis.Z).Dot((q - e).Normalized()):0.00} blocked {(h.Count > 0 ? L((Vector3)h["position"]).ToString("0.0") + " " + (h["collider"].AsGodotObject() as Node)?.GetPath() : "no")}"); }
                if (_tst == 14) _dots = 80; if (_tst == 17) P(Describe()); break;
            case "npc": if (_tst == 1) { _dots = 10; Player.Teleport(W(new Vector3(0, 0.7f, 6)), Mathf.DegToRad(RootYawDeg + 180)); _tn = Human(NpcHuman.Kind.Guard, new Vector3(0, 0, 7.6f), 0, "Guard"); _tn.State = 99; Player.SetPitch(-0.02f); } if (_tst is 6 or 17) P(Describe()); break;
            case "chase": if (_tst == 1) { _hop = 99; Inv.PickItem(Item("Hand Lamp", Lamp, PlayerLocal + Vector3.Up * 0.3f)); Inv.SelectedItem = Inv.Slots.First(i => i?.Data.TempName == Lamp); _mesh = true; } if (_tst >= 2 && _tst < 15 && _cur?.Box < 0 && Where() is { } g) Stand(g, 2.2f); P(Describe()); if (_cur?.Box >= 0 && _box[_cur.Box].Open) { P(A.PressAt(W(_box[_cur.Box].At + new Vector3(0, 1.25f, 0)))); P(Describe()); } break;
        }
    }

    const string DocText = @"Item #: SCP-125

Object Class: Euclid

Special Containment Procedures: SCP-125 is kept on polished supports of silver-plated brass, each in a padded box, covered with a fine nylon mesh that takes away at least a quarter of the light. The room is dark. All metal in it is dulled. It is watched in infrared and ultraviolet only.

Nobody enters without a mesh over the face. Nothing reflective goes in: no metal pens, no glasses, no laptop computers.

SCP-125 may not be photographed or filmed.

Description: SCP-125 is a black circle, 17.2 mm across, that exists in reflections. From wherever it is looked at, it is a circle. It gives off weak X-rays.

It can move over any one continuous reflecting surface, but not across a scratch, a frosted patch or a sharp corner. It can jump from one surface to another that is reflected in it. A surface must be larger than 2.32 square centimetres to support it.

It is aware, and avoids what threatens it. This includes light, noise, and being told off.

It looks for living eyes. In an eye it shrinks to a tenth of its size, and multiplies. The person sees dots. In five to nine days they see nothing else.

(In this building it has been taking minutes. - Night shift)";

    const string Protocol = @"PROTOCOL 125-b: IF ANYBODY REPORTS BLACK DOTS

1. Level 2 breach alert. Call Eta-10 and Chi-7.

2. Do not look at it. Do not look at anybody who has looked at it. If you have, SHUT YOUR EYES and keep them shut: it can't spread in the dark.

3. Mesh on. Night vision also works.

4. To get it back: take the hand lamp. It runs from the light, from one shiny thing to the next, and if you keep at it, it runs home. The only shiny things we have left in the room are in the boxes. When it's in a box, drop the lid.

5. Common reflecting surfaces: windows, screens, wet floors. You.";
}
