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
/// SCP-115 "Miniature Dump Truck" (SpoonOfEvil). User-approved card 2026-12-22. LCZ Level 3 Secure Vehicles Storage: a plastic toy
/// truck that weighs ninety tonnes on a cracked floor plate, a wall with a truck-shaped hole, the doctor's desk with the controller
/// (115-2) locked in its drawer. It wants the drawer key, a battery and diesel. Driven through its small camera view while your body
/// stands where it is. At speed it goes through locked doors (not the big containment doors), over people, and knocks back what
/// can't be hurt. Loud, slow to start and to stop, thirsty, and it doesn't care whose feet they are.
/// </summary>
public sealed partial class Scp115 : AnnexModule
{
    public override string Number => "115";
    public override string Title => "Miniature Dump Truck";
    public override string ObjectClass => "Safe";
    public override float Width => 13f;
    public override float Depth => 15f;
    public override int EntranceKey => 3;

    const float H = 3.8f, Len = 0.32f, Wid = 0.17f, Tank = 100, Vmax = 6.2f;
    public const string RcTemp = "rc115";
    static readonly Vector3 PlateAt = new(0, 0, 8.6f), DeskAt = new(-4.6f, 0, 2.4f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _truck = null!, _drawer = null!; readonly List<Node3D> _wheels = new(); Vector3 _p; float _yaw, _v, _fuel, _hitT, _noiseT, _steer, _pitch, _fy; bool _unlocked;
    AudioStreamPlayer3D? _engine; Node3D _smoke = null!;
    PlayerController? _driver; Vector2 _in;
    readonly HashSet<DoorNode> _smashed = new(); readonly Dictionary<GodotObject, float> _ran = new();
    bool _driving; float _clickT;       // each player's own

    public override (Vector3 eye, Vector3 at) Photo => (PlateAt + new Vector3(-0.75f, 0.0f, -1.0f), PlateAt + new Vector3(0, 0.1f, 0));
    public override float? PhotoFov => 22;

    public static void RegisterItems()
    {
        float S = 1f / Units.BlitzToMeters;
        ItemTemplates.Register("SCP-115-2", RcTemp, "annexgen:rc115", "annexgen:icon:rc115", "", S).Snd(2);
        ItemTemplates.Register("Diesel Can", "fuel115", "annexgen:fuel115", "annexgen:icon:fuel115", "", S).Snd(2);
        ItemTemplates.Register("Premium Diesel", "premium115", "annexgen:premium115", "annexgen:icon:premium115", "", S).Snd(2);   // SCP-914 or Ariel: one fills the tank
        ItemTemplates.Register("Desk Drawer Key", "key115", "annexgen:key087", "annexgen:icon:key087", "", S).Snd(1);
    }

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("concretewall.jpg"), H);
        foreach (var (x, z) in new[] { (-3.2f, 3.4f), (3.2f, 3.4f), (-3.2f, 9f), (3.2f, 9f), (-3.6f, 13f), (3.6f, 13f) }) Kit.Light(new Vector3(x, H - 0.15f, z), new Color(1f, 0.95f, 0.86f), 1.5f, 10);
        // the back bay behind a block wall it has been through
        Partition(new Vector3(-hw, 0, 11.8f), new Vector3(hw, 0, 11.8f), H, wall, new AnnexKit.Hole(hw - 3.6f, 2.4f, 0, 2.6f), new AnnexKit.Hole(hw + 2.2f, 0.62f, 0, 0.5f));
        Model("rubble115", new Vector3(2.51f, 0, 11.8f), 0);
        Model("plate115", PlateAt, 0, true);
        // lanes and bays
        var yel = AnnexMesh.Solid(new Color(0.82f, 0.68f, 0.12f), 0.9f);
        foreach (float x in new[] { -1.9f, 1.9f }) Kit.Box(new Vector3(x, 0.006f, 7.6f), new Vector3(0.1f, 0.012f, 7.4f), yel, 1f, false);
        WallMount(Kit.Plate("SECURE VEHICLES STORAGE\nBAY 115 - AXLE LOAD 90 T", new Vector3(0, 2.95f, 11.8f - WallT / 2 - 0.004f), 180, 1.7f, AnnexPlates.Style.Black), "115 bay");
        WallMount(Kit.Plate("NEWTON'S LAWS APPLY\nDRIVE SLOWLY", new Vector3(3.9f, 1.7f, 11.8f - WallT / 2 - 0.004f), 180, 0.8f, AnnexPlates.Style.Caution), "115 newton");
        // the fuel corner, the workbench
        Model("fuelpump115", new Vector3(hw - 0.4f, 0, 9.8f), 90, true);
        Item("Diesel Can", "fuel115", new Vector3(hw - 1.1f, 0.16f, 9.9f)); Model("pallet115", new Vector3(hw - 1.1f, 0, 10.0f), 6, true); Item("Diesel Can", "fuel115", new Vector3(hw - 1.05f, 0.16f, 10.35f));
        Model("bench117", new Vector3(hw - 0.42f, 0, 5.4f), 90, true); Model("toolboard115", new Vector3(hw - 0.02f, 1.55f, 5.4f), 90);
        Item("9V Battery", "bat", new Vector3(hw - 0.45f, 0.95f, 5.0f)); Item("Desk Drawer Key", "key115", new Vector3(hw - 0.5f, 0.94f, 5.85f));
        Model("tyres115", new Vector3(-hw + 0.7f, 0, 9.9f), 20, true); Model("jack115", new Vector3(-2.9f, 0, 7.2f), 30, true); Model("crate051", new Vector3(-4.4f, 0, 13.6f), 8, true); Model("crate051", new Vector3(4.6f, 0, 13.7f), -12, true); Model("shelf109", new Vector3(-hw + 0.24f, 0, 6.6f), -90, true);
        // Dr. ██████'s desk: the drawer
        Model("desk", DeskAt, -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", DeskAt + new Vector3(1.05f, 0, 0.62f), 70, 1f, true);   // pushed aside, clear of the locked drawer
        // hung under the top on the open side, in a steel case, its brass lock on the front (user 2026-12-23: the lock couldn't be found)
        Model("drawercase115", DeskAt + new Vector3(0.12f, 0.66f, -0.42f), -90);
        _drawer = Model("drawer115", DrawerShut, -90);
        ClickBox(DeskAt + new Vector3(0.38f, 0.66f, -0.42f), new Vector3(0.1f, 0.13f, 0.3f), 2.2f, Drawer);
        Doc("Document SCP-115", DocText, DeskAt + new Vector3(0, 0.79f, 0.25f)); Doc("Memo: Reckless Driving", Memo, DeskAt + new Vector3(-0.05f, 0.79f, 0.62f));

        _truck = new Node3D { Name = "Truck115" }; A.AddChild(_truck);
        if (AnnexModels.Make("truck115") is { } m) { _truck.AddChild(m); foreach (var n in m.FindChildren("Wheel*", "Node3D", true, false)) _wheels.Add((Node3D)n); }
        _smoke = AnnexFx.Steam(_truck, new Vector3(0.06f, 0.24f, -0.05f), new Vector3(0.02f, 0.01f, 0.02f), 14, 0.1f);
        ((CpuParticles3D)_smoke).Emitting = false; foreach (var g in _smoke.FindChildren("*", "GeometryInstance3D", true, false).Append(_smoke).OfType<GeometryInstance3D>()) g.Layers = AnnexHeldView.ViewLayer;   // (it hung in front of the truck's own camera)
        _drawn = new Drawn { Name = "Truck115Drawn", M = this }; A.AddChild(_drawn); _live = this;
        AnnexRoomSync.Glide.Clear(); AnnexRoomSync.Glide[_truck] = t =>
        {
            // a joined player's machine: the host's place for it a dozen times a second (the driver is told more often: Told)
            if (Time.GetTicksMsec() < _toldUntil) return;
            var w = A.GlobalTransform * t; var f = -w.Basis.Z.Normalized();
            _track.Delay = 0.13; _track.Push(Time.GetTicksUsec() / 1e6, new PoseTrack.Pose(w.Origin, Mathf.Atan2(-f.X, -f.Z), Mathf.Asin(Mathf.Clamp(f.Y, -1, 1))));
        };
        _p = W(PlateAt + new Vector3(0, 0.045f, 0)); _yaw = Mathf.DegToRad(RootYawDeg + 25); Place();
        AnnexRoomSync.Spawned.Add(_truck);
        var spot = new Node3D { Position = new Vector3(0, 0.12f, 0) }; _truck.AddChild(spot);
        A.AddClickable(this, spot, 2.6f, Touch, () => _driver == null && !_taken).Takes(i => { if (!IsFuel(i.Data.TempName)) return false; Inv.SelectedItem = i; Touch(); return true; }).Roams = true;
        var s = Sfx.Get(AnnexMesh.AssetPath("diesel115.wav"));
        if (s is AudioStreamWav w) { w = (AudioStreamWav)w.Duplicate(); w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); _engine = new AudioStreamPlayer3D { Stream = w, MaxDistance = 28, UnitSize = 4, VolumeDb = -80, Autoplay = true }; _truck.AddChild(_engine); }
        var prev = Inventory.ExtraCombine;
        Inventory.ExtraCombine = (inv, sel, target) => Charge(sel, target) || prev?.Invoke(inv, sel, target) == true;
    }

    /// <summary>Set down somewhere: no driving there.</summary>
    void Place() { _still = false; _fy = _p.Y; _pitch = 0; _track.Snap(Now, new PoseTrack.Pose(_p, _yaw, 0)); Draw(new PoseTrack.Pose(_p, _yaw, 0)); }

    // ---- how it's drawn (user 2026-12-23: "it stutters a lot"): the physics moves it 70 times a second, or the host's word does
    // for a joined player; the screen shows it in between, and its camera rides on what the screen shows
    readonly PoseTrack _track = new(1.5 / 70); Drawn _drawn = null!; float _roll; PoseTrack.Pose _shown; Transform3D _eye; ulong _toldUntil; float _eyeBack = 0.3f;
    static Scp115? _live;
    /// <summary>SCP-137 has gone into it: the small one isn't anywhere until that's over.</summary>
    bool _taken;
    public static Vector3? FreeAt => _live is { _taken: false, _driver: null } l && GodotObject.IsInstanceValid(l._truck) ? l._p : null;
    public static void Possess() { if (_live is { } l) { l._taken = true; l._truck.Visible = false; } }
    public static void GiveBack(Vector3 at) { if (_live is { _taken: true } l) { l._taken = false; l._truck.Visible = true; l._p = at + Vector3.Up * 0.045f; l.Place(); } }
    static double Now => Engine.GetPhysicsFrames() / 70.0;
    /// <summary>Where the truck's own camera is this frame.</summary>
    public static Transform3D? Eye => _live is { } l && GodotObject.IsInstanceValid(l._drawn) ? l._eye : null;
    /// <summary>Joined player driving: the truck's place by the host's clock.</summary>
    public static void Told(float t, Vector3 at, float yaw, float pitch)
    {
        if (_live is not { } l || !GodotObject.IsInstanceValid(l._drawn)) return;
        if (Time.GetTicksMsec() >= l._toldUntil) l._track.Snap(t, l._shown);
        l._toldUntil = Time.GetTicksMsec() + 400; l._track.Delay = 0.1; l._track.Push(t, new PoseTrack.Pose(at, yaw, pitch));
    }

    /// <summary>Before the screens (AnnexUi) read the camera.</summary>
    sealed partial class Drawn : Node
    {
        public Scp115 M = null!;
        public override void _Ready() => ProcessPriority = -20;
        public override void _Process(double delta) { if (M._track.Any && GodotObject.IsInstanceValid(M._truck)) M.Frame(delta); }
        public override void _ExitTree() { if (_live == M) _live = null; AnnexRoomSync.Glide.Clear(); }
    }

    void Frame(double delta)
    {
        var p = _track.Next(delta);
        if (p != _shown) Draw(p);
        if (JudderLog && (p.At - _lastAt).Length() is var d) { if (d > 0) _judder.Add((delta, d)); _lastAt = p.At; if (_judder.Count >= 240) GD.Print("[115] " + Judder() + $" at {L(p.At):0.0} fps {Engine.GetFramesPerSecond()}"); }
        // the camera a little behind the bed, closer when there's a wall behind it
        var b = new Basis(Vector3.Up, p.Yaw); float want = 0.3f; var top = p.At + Vector3.Up * 0.3f;
        if (_driver != null || Time.GetTicksMsec() < _toldUntil)
        {
            var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(top, top + b.Z * 0.4f, 1 | DoorNode.DoorLayer));
            if (hit.Count > 0) want = Mathf.Clamp(top.DistanceTo((Vector3)hit["position"]) - 0.08f, 0.02f, 0.3f);
        }
        _eyeBack = Mathf.Lerp(_eyeBack, want, 1 - Mathf.Exp(-(want < _eyeBack ? 30 : 6) * (float)delta));
        _eye = new Transform3D(b * new Basis(Vector3.Right, -0.1f + p.Pitch * 0.5f), p.At + b * new Vector3(0, 0.34f, _eyeBack));
    }

    void Draw(PoseTrack.Pose p)
    {
        var f = new Vector3(-Mathf.Sin(p.Yaw), 0, -Mathf.Cos(p.Yaw)); var d = p.At - _shown.At;
        if (d.LengthSquared() < 1) _roll += d.Dot(f) / 0.045f;
        _shown = p;
        float bump = Mathf.Abs(Mathf.Sin(_roll * 0.6f)) * 0.0025f;
        _truck.GlobalTransform = new Transform3D(new Basis(Vector3.Up, p.Yaw) * new Basis(Vector3.Right, p.Pitch), p.At + Vector3.Up * bump);
        for (int i = 0; i < _wheels.Count; i++) _wheels[i].Rotation = new Vector3(-_roll, i < 2 ? _steer * 0.42f : 0, 0);
    }
    // test (--judderlog): how far it moved each drawn frame, for the evenness of it
    static readonly bool JudderLog = Array.IndexOf(CmdArgs.All, "--judderlog") >= 0;
    readonly List<(double dt, float d)> _judder = new(); Vector3 _lastAt;
    /// <summary>Speed drawn from one frame to the next: how much it jumps about, against the speed itself.</summary>
    string Judder()
    {
        var v = _judder.Where(x => x.dt > 0).Select(x => x.d / x.dt).ToList(); _judder.Clear(); if (v.Count < 20) return $"judder: {v.Count} frames";
        double mean = v.Average(), jump = 0; for (int i = 1; i < v.Count; i++) jump += Math.Abs(v[i] - v[i - 1]);
        return $"judder: {v.Count} frames, {mean:0.00} m/s, frame to frame {100 * jump / (v.Count - 1) / Math.Max(mean, 0.01):0.0}% of it";
    }

    // ---------------------------------------------------------------- getting it ready

    void Drawer()
    {
        if (_unlocked) { Say("The drawer is empty except for a sign-out sheet with a lot of angry handwriting on it.", 4); return; }
        if (Inv.SelectedItem?.Data.TempName is not ("key115" or "scp005" or Scp133.Temp)) { Sound("SFX\\Interact\\Button2.ogg", DeskAt + Vector3.Up * 0.7f, 4, 0.5f); Say(KeyInPocket("key115") ? "Locked. You have the key: take it in your hand first." : "Locked. There's a small brass keyhole.", 4); return; }
        _unlocked = true; Slide(); Scp133.Spend(Player, _drawer);
        if (Inv.SelectedItem is { } k && k.Data.TempName == "key115") Inv.RemoveItem(k); Inv.SelectedItem = null;
        var it = Item("SCP-115-2", RcTemp, DrawerShut + new Vector3(0.12f, 0.005f, 0)); it.Data.State = 0;
        Sound("SFX\\Interact\\KeyCardUse1.ogg", DeskAt + Vector3.Up * 0.7f, 4, 0.4f);
        Say("The key turns. In the drawer is a radio controller that somebody has soldered a great deal of extra wire onto. The battery slot is empty.", 6);
    }
    static readonly Vector3 DrawerShut = DeskAt + new Vector3(0.36f, 0.66f, -0.42f);
    void Slide() => _drawer.Position = DrawerShut + new Vector3(0.24f, 0, 0);

    bool Charge(ItemNode sel, ItemNode target)
    {
        if (target.Data.TempName != RcTemp || sel.Data.TempName is not ("bat" or "18vbat")) return false;
        target.Data.State = sel.Data.TempName == "18vbat" ? 200 : 100; Inv.PlayPickSound(sel); Inv.RemoveItem(sel);
        Say("The battery fits. A red light comes on beside the aerial.", 4); return true;
    }

    static bool IsFuel(string t) => t is "fuel115" or "premium115";

    void Touch()
    {
        if (Inv.SelectedItem is { } it && IsFuel(it.Data.TempName))
        {
            if (_fuel > Tank - 10) { Say("Diesel wells up in the little filler. It's full.", 3); return; }
            bool premium = it.Data.TempName == "premium115";
            _fuel = premium ? Tank : Mathf.Min(Tank, _fuel + 55); Inv.RemoveItem(it);
            Sound(AnnexMesh.AssetPath("pour109.wav"), L(_p), 6, 0.7f);
            Say(premium ? "You find the port on its left side and pour. It goes in clear as water, and the needle climbs all the way to full." : "You find the port on its left side and pour. Twenty litres go into a toy the length of your forearm, and there's room for more.", 6);
            if (Log) GD.Print($"[115] fuel {_fuel:0}"); return;
        }
        Say(_fuel <= 0 ? "You try to pick it up. You'd have as much luck with the building. The fuel port is dry." : "You try to pick it up. You'd have as much luck with the building.", 4);
    }

    // ---------------------------------------------------------------- driving

    public override bool UseItem(ItemNode item)
    {
        if (IsFuel(item.Data.TempName)) { Inv.SelectedItem = item; Say(item.Data.TempName == "premium115" ? "Premium diesel. One can should fill the truck's whole tank. The port is on its left side." : "Diesel. It goes in the port on the truck's left side.", 3); return true; }
        if (item.Data.TempName == "key115") { Inv.SelectedItem = item; Say("A small key. The tag says DESK, and under that, DON'T.", 3); return true; }
        if (item.Data.TempName != RcTemp) return false;
        Inv.SelectedItem = item;
        if (item.Data.State <= 0) { Say("Dead. It needs a battery. (Combine it with one.)", 4); return true; }
        if (_driver != null && _driver != Player) { Say("Somebody else has the controls.", 3); return true; }
        Take();
        return true;
    }
    public override bool HeldClick(ItemNode held) { if (held.Data.TempName != RcTemp || _driving) return held.Data.TempName == RcTemp; return UseItem(held); }

    void Take()
    {
        _driving = true; _driver = Player; _clickT = 0.5f; _v = 0;
        Say(_fuel > 0 ? "Somewhere, a very large engine turns over. (Move to drive, click to let go.)" : "The little screen comes on. The fuel needle lies on empty. (Click to let go.)", 6);
        if (Log) GD.Print($"[115] player {Player.Slot} drives, fuel {_fuel:0}");
    }
    void Release() { _driving = false; if (_driver == Player) { _driver = null; _in = Vector2.Zero; } }

    public override void PlayerTick(float ft)
    {
        if (!_driving) return;
        float dt = ft / 70f; _clickT -= dt;
        var rc = Inv.SelectedItem;
        if (Player.KillTimer < 0 || _driver != Player || Inv.InvOpen || rc?.Data.TempName != RcTemp || rc.Data.State <= 0 || _clickT <= 0 && Player.UseHit)
        { if (rc?.Data.TempName == RcTemp && rc.Data.State <= 0) Say("The controller's light goes out.", 3); Release(); return; }
        _in = _test ?? (Player.IsLocal ? Input.GetVector("move_left", "move_right", "move_forward", "move_back") : Player.Cmd.Stick);
        rc.Data.State = Mathf.Max(0, rc.Data.State - dt * 0.28f);
        A.Ui.TruckCam((float)(Now % 3600), _p.X, _p.Y, _p.Z, _yaw, _pitch, Mathf.Abs(_v) * 3.6f, _fuel, rc.Data.State);
    }
    Vector2? _test;

    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (_taken) return;
        if (_driver != null && (!GodotObject.IsInstanceValid(_driver) || _driver.KillTimer < 0)) { _driver = null; _in = Vector2.Zero; }
        bool on = _driver != null && _fuel > 0;
        // ninety tonnes: slow to start, slower to stop
        float want = on ? -_in.Y * (_in.Y < 0 ? Vmax : 2.2f) : 0;
        float acc = on && Mathf.Abs(want) > Mathf.Abs(_v) && want * _v >= 0 ? 1.5f : on && want * _v < 0 ? 3.2f : 1.3f;
        _v = Mathf.MoveToward(_v, want, acc * dt);
        if (on) { _fuel = Mathf.Max(0, _fuel - dt * (0.12f + 0.85f * Mathf.Abs(_in.Y))); if (_fuel <= 0) SayDriver("The engine coughs and dies. Out of diesel."); }
        if (_engine != null) { _engine.VolumeDb = on ? -6 + 6 * Mathf.Abs(_v) / Vmax : -80; _engine.PitchScale = 0.75f + 0.6f * Mathf.Abs(_v) / Vmax; }
        if (((CpuParticles3D)_smoke).Emitting != on) ((CpuParticles3D)_smoke).Emitting = on;
        if ((_noiseT -= dt) <= 0 && on) { _noiseT = 2.5f; NpcHuman.Noise(_p, 8 + 14 * Mathf.Abs(_v) / Vmax); }
        _hitT -= dt;
        foreach (var k in _ran.Keys.ToList()) if ((_ran[k] -= dt) <= 0) _ran.Remove(k);
        // the wheel turns over a moment, not at once, and it turns tighter the slower it goes
        _steer = Mathf.MoveToward(_steer, on ? -_in.X : 0, dt * (Mathf.Abs(_in.X) > 0.05f ? 4.5f : 7f));
        if (Mathf.Abs(_v) >= 0.02f)
        {
            _yaw = Mathf.Wrap(_yaw + _steer * Mathf.Sign(_v) * Mathf.Min(1.9f, Mathf.Abs(_v) * 1.3f) * dt, -Mathf.Pi, Mathf.Pi);
            Drive(dt); Run();
        }
        Settle(dt);
        _track.Push(Now, new PoseTrack.Pose(_p, _yaw, _pitch));
        HoldDoors();
    }

    void SayDriver(string s) { if (_driver is { } d) using (Players.FocusOn(d)) Say(s, 4); }

    const float Climb = 0.26f;      // the highest step it takes
    /// <summary>The floor under a point, no higher than a step above where the truck stands (a shelf over it isn't floor). Null: none for 3 m.</summary>
    float? FloorAt(Vector3 at)
    {
        var top = at with { Y = _fy + Climb }; var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(top, top + Vector3.Down * (3 + Climb), 1));
        return hit.Count > 0 ? ((Vector3)hit["position"]).Y : null;
    }

    void Drive(float dt)
    {
        var f = new Vector3(-Mathf.Sin(_yaw), 0, -Mathf.Cos(_yaw)); var dir = f * Mathf.Sign(_v); var side = new Vector3(f.Z, 0, -f.X);
        float step = Mathf.Abs(_v) * dt; var move = dir * step;
        var space = Root.GetWorld3D().DirectSpaceState;
        foreach (float o in new[] { 0f, -Wid / 2, Wid / 2 })
        {
            var from = _p + Vector3.Up * 0.12f + side * o; float reach = Len / 2 + step + 0.02f;
            var hit = space.IntersectRay(Ray.Q(from, from + dir * reach, 1 | DoorNode.DoorLayer));
            if (hit.Count == 0) continue;
            var n = hit["collider"].AsGodotObject() as Node; DoorNode? d = null;
            for (var q = n; q != null; q = q.GetParent()) if (q is DoorNode dn) { d = dn; break; }
            if (d != null && _smashed.Contains(d)) continue;      // (its leaves are gone, their colliders are still sliding away)
            var at = (Vector3)hit["position"]; var nor = ((Vector3)hit["normal"]) with { Y = 0 };
            // the front of a stair, with a tread it can get up on behind it
            if (d == null && space.IntersectRay(Ray.Q(from + Vector3.Up * (Climb - 0.1f), from + Vector3.Up * (Climb - 0.1f) + dir * (reach + 0.08f), 1 | DoorNode.DoorLayer)).Count == 0
                && FloorAt(at + dir * 0.05f) is { } tread && tread > _fy + 0.02f) continue;
            if (d != null && !d.Open && Mathf.Abs(_v) > 2.4f && d.Data.Kind is not (1 or 3)) { Smash(d); return; }
            float square = nor.LengthSquared() < 0.01f ? 1 : -dir.Dot(nor = nor.Normalized());
            if (square <= 0) continue;
            if (square < 0.72f)
            {
                // a glancing hit: it scrapes along the wall and the wall turns it, losing a little speed
                float into = -move.Dot(nor) - Mathf.Max(0, (from - at).Dot(nor) - Len / 2 * square);
                if (into > 0) move += nor * into;
                var along = (dir - nor * dir.Dot(nor)).Normalized();
                _yaw += Mathf.Sign(dir.Cross(along).Y) * Mathf.Min(dir.AngleTo(along), (0.6f + Mathf.Abs(_v)) * dt);
                if (Mathf.Abs(_v) > 2 && _hitT <= 0) { _hitT = 0.6f; Sound(AnnexMesh.AssetPath("clunk087.wav"), L(_p), 12, 0.5f); }
                _v = Mathf.MoveToward(_v, 0, square * 3.5f * dt);
                continue;
            }
            float hard = Mathf.Abs(_v); _v = 0;
            if (hard > 1.2f && _hitT <= 0)
            {
                _hitT = 0.8f; Sound(AnnexMesh.AssetPath("clunk087.wav"), L(_p), 22, 1f); NpcHuman.Noise(_p, 25);
                foreach (var p in Players.All) if (GodotObject.IsInstanceValid(p) && p.GlobalPosition.DistanceTo(_p) < 9) p.CameraShake = Mathf.Max(p.CameraShake, hard);
                if (d != null) SayDriver(d.Data.Kind is 1 or 3 ? "It hits the containment door like a hammer on an anvil. The door holds." : "Not fast enough. It needs a run-up.");
                if (Log) GD.Print($"[115] stopped by {(d != null ? "door " + d.Name : "a wall")} at {hard:0.0} m/s");
            }
            return;
        }
        // its flanks keep off the walls beside it: nose and tail each pushed out by as much as they're in
        var mid = _p + move + Vector3.Up * 0.12f;
        foreach (float e in new[] { 0.36f, -0.36f })
            foreach (int s in new[] { -1, 1 })
            {
                var from = mid + f * (Len * e); float w = Wid / 2 + 0.012f; var hit = space.IntersectRay(Ray.Q(from, from + side * (s * w), 1));
                if (hit.Count > 0) { float inBy = w - from.DistanceTo((Vector3)hit["position"]); move -= side * (s * Mathf.Min(inBy, 0.8f * dt)); _yaw -= s * Mathf.Sign(e) * Mathf.Min(inBy * 2, 0.8f * dt); }
            }
        var next = _p + move;
        if (FloorAt(next + dir * (Len * 0.4f)) is not { } ahead || ahead < _p.Y - 3) { _v = 0; return; }
        _p = next with { Y = _p.Y };
        // loose things in the way go with it
        foreach (var i in Facility.Items) if (!i.Data.Picked && !i.Flying && i.GlobalPosition is var ip && Mathf.Abs(ip.X - _p.X) < 0.3f && Mathf.Abs(ip.Z - _p.Z) < 0.3f && Mathf.Abs(ip.Y - _p.Y) < 0.4f) { i.GlobalPosition += move; }
    }

    /// <summary>Down on its wheels: the floor under nose and tail, its height and slope eased toward them (stairs, a door's sill, a drop).</summary>
    void Settle(float dt)
    {
        if (Mathf.Abs(_v) < 0.02f && _still) return;
        var f = new Vector3(-Mathf.Sin(_yaw), 0, -Mathf.Cos(_yaw));
        float nose = FloorAt(_p + f * (Len * 0.4f)) ?? _fy, tail = FloorAt(_p - f * (Len * 0.4f)) ?? _fy;
        _fy = Mathf.Max(nose, tail);
        float y = (nose + tail) / 2, slope = Mathf.Clamp(Mathf.Atan2(nose - tail, Len * 0.8f), -0.6f, 0.6f);
        _p.Y = y > _p.Y ? Mathf.Lerp(_p.Y, y, 1 - Mathf.Exp(-16 * dt)) : Mathf.MoveToward(_p.Y, y, dt * 3.5f);
        _pitch = Mathf.Lerp(_pitch, slope, 1 - Mathf.Exp(-12 * dt));
        _still = Mathf.Abs(_v) < 0.02f && Mathf.Abs(y - _p.Y) < 0.001f && Mathf.Abs(slope - _pitch) < 0.002f;
    }
    bool _still;

    void Smash(DoorNode d)
    {
        Break(d); _v *= 0.55f; _smashed.Add(d);
        Sound(AnnexMesh.AssetPath("smash115.wav"), L(d.GlobalPosition), 40, 1f); NpcHuman.Noise(d.GlobalPosition, 40);
        foreach (var p in Players.All) if (GodotObject.IsInstanceValid(p) && p.GlobalPosition.DistanceTo(_p) < 14) p.CameraShake = Mathf.Max(p.CameraShake, 4);
        SayNear(d.GlobalPosition + Vector3.Up, "The door folds up like foil, and the toy drives over it.", 5);
        if (Log) GD.Print($"[115] smashed {d.Name} kind {d.Data.Kind} card {d.Data.KeyCard}");
    }
    void Break(DoorNode d)
    {
        d.Dissolve();
        var w = new Node3D { Name = "DoorWreck115" }; A.AddChild(w); if (AnnexModels.Make("doorwreck115") is { } m) w.AddChild(m);
        w.GlobalPosition = d.GlobalPosition with { Y = AnnexWorld.Floor(A, d.GlobalPosition + Vector3.Up * 0.5f) }; w.GlobalRotation = new Vector3(0, d.GlobalRotation.Y, 0); AnnexRoomSync.Spawned.Add(w);
    }

    /// <summary>Whoever it meets.</summary>
    void Run()
    {
        float v = Mathf.Abs(_v); if (v < 0.8f) return;
        bool At(Vector3 body, float feet) => Mathf.Abs(body.Y - feet - _p.Y) < 0.7f && new Vector2(body.X - _p.X, body.Z - _p.Z).Length() < 0.42f;
        var push = new Vector3(-Mathf.Sin(_yaw), 0, -Mathf.Cos(_yaw)) * Mathf.Sign(_v);
        foreach (var h in NpcHuman.All.ToList())
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && !_ran.ContainsKey(h) && At(h.GlobalPosition, 0.64f))
            {
                _ran[h] = 2; Thud();
                if (ScpAttack.Immune(h)) { h.GlobalPosition += push * 0.5f; continue; }
                h.TakeBullet(v * 38, _driver != null); if (Log) GD.Print($"[115] ran into {h.Name} at {v:0.0}: hp {h.Health:0} dead {h.IsDead}");
            }
        foreach (var m in AnnexVoid.Monsters(A).ToList())
            if (GodotObject.IsInstanceValid(m) && m.Visible && !_ran.ContainsKey(m) && Mathf.Abs(m.GlobalPosition.Y - _p.Y) < 1.6f && new Vector2(m.GlobalPosition.X - _p.X, m.GlobalPosition.Z - _p.Z).Length() < 0.5f)
            {
                _ran[m] = 4; Thud();
                if (m is NpcZombie z) z.TakeBullet(400);
                else if (m is IShootable sh && ScpAttack.Allows(sh.ScpNumber)) sh.Shot(400);
                else { var to = AnnexWorld.Step(A, m.GlobalPosition, m.GlobalPosition + push * 3, 1.6f); m.GlobalPosition = to with { Y = m.GlobalPosition.Y }; AnnexVoid.Stun(m, 6); SayNear(m, "It is thrown down the corridor by a toy truck.", 4, 9); }
                if (Log) GD.Print($"[115] ran into {m.Name}");
            }
        foreach (var p in Players.All)
            if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && !_ran.ContainsKey(p) && At(p.GlobalPosition, 0.66f))
                using (Players.FocusOn(p))
                {
                    _ran[p] = 2; Thud(); p.Injuries += v * 0.5f; p.CameraShake = 6; p.HurtBy(DeathKind.Default, _p);
                    if (p.Injuries > 3.5f) p.KillAs(DeathKind.Default, _p, "Subject D-9341: run over by a ninety-tonne dump truck, length 32 centimetres.");
                    else Say("It goes over your feet. Ninety tonnes do not slow down for feet.", 4);
                }
        void Thud() { _v *= 0.9f; Sound("SFX\\General\\BodyFall.ogg", L(_p), 14, 1f); }
    }

    readonly List<(DoorNode d, bool auto)> _held = new(); float _heldT;
    /// <summary>Parked in a doorway, the door can't shut on it.</summary>
    void HoldDoors()
    {
        if ((_heldT -= 1) > 0) return; _heldT = _driver != null || Mathf.Abs(_v) > 0.01f ? 8 : 40;   // (every door in the facility: seldom while it stands)
        for (int i = _held.Count - 1; i >= 0; i--) if (!GodotObject.IsInstanceValid(_held[i].d) || Far(_held[i].d)) { if (GodotObject.IsInstanceValid(_held[i].d)) _held[i].d.AutoClose = _held[i].auto; _held.RemoveAt(i); }
        foreach (var d in Facility.Doors)
        {
            if (!GodotObject.IsInstanceValid(d) || Far(d) || _smashed.Contains(d)) continue;
            bool known = _held.Exists(h => h.d == d);
            if (!known && !d.Open) continue;
            if (!known) { _held.Add((d, d.AutoClose)); d.AutoClose = false; }
            if (!d.Open) { d.Open = true; Sound(AnnexMesh.AssetPath("clunk087.wav"), L(d.GlobalPosition), 8, 0.6f); }
        }
        bool Far(DoorNode d) { var q = d.GlobalPosition - _p; return new Vector2(q.X, q.Z).Length() > 0.65f || Mathf.Abs(q.Y) > 1.5f; }
    }

    public override string[] Afflictions => Array.Empty<string>();
    public override string[] PerPlayer => new[] { "_driving", "_clickT" };
    // every tick while it's driven or rolling (it ran on every second one past 45 m, in jerks), every second one while it stands far off
    public override IEnumerable<Vector3>? CoastBodies => _driver != null || Mathf.Abs(_v) > 0.01f ? null : new[] { _p };
    public override IEnumerable<Vector3>? LooseBodies => null;   // (its room sends nothing of it: the truck goes on its own, AnnexRoomSync.Spawned)
    public override void SaveLive(Dictionary<string, string> into)
    {
        into["Annex115.s"] = FormattableString.Invariant($"{_p.X};{_p.Y};{_p.Z};{_yaw};{_fuel};{(_unlocked ? 1 : 0)}");
        into["Annex115.d"] = string.Join("|", _smashed.Where(GodotObject.IsInstanceValid).Select(d => FormattableString.Invariant($"{d.GlobalPosition.X};{d.GlobalPosition.Y};{d.GlobalPosition.Z}")));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        static float[] N(string s) => s.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        if (from.TryGetValue("Annex115.s", out var s) && N(s) is { Length: 6 } f) { _p = new Vector3(f[0], f[1], f[2]); _yaw = f[3]; _fuel = f[4]; _unlocked = f[5] == 1; if (_unlocked) Slide(); Place(); }
        if (from.TryGetValue("Annex115.d", out var ds))
            foreach (var one in ds.Split('|', StringSplitOptions.RemoveEmptyEntries))
                if (N(one) is { Length: 3 } g && Facility.Doors.FirstOrDefault(d => GodotObject.IsInstanceValid(d) && !_smashed.Contains(d) && d.GlobalPosition.DistanceTo(new Vector3(g[0], g[1], g[2])) < 0.3f) is { } d2) { _smashed.Add(d2); Break(d2); }
    }
    public override string Describe() => $"truck {L(_p):0.0} v {_v:0.0} fuel {_fuel:0} driver {_driver?.Slot ?? -1} unlocked {_unlocked} smashed {_smashed.Count}";

    int _tst; PlayerController? _jp; Vector3 _walk0; NpcHuman? _tn; NpcZombie? _tz;
    public override int StepTest => 42;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 115 {arg}: {s}");
        _tst++;
        ItemNode Give(string n, string t, float st = 0) { var b = ToBlitz(Player.GlobalPosition); var i = Facility.SpawnItem(n, t, b.X, b.Y, b.Z); i.Data.State = st; Inv.PickItem(i); return i; }
        void Go(Vector3 at, float yaw) { _p = W(at); _yaw = Mathf.DegToRad(RootYawDeg + yaw); _fuel = 100; Place(); Inv.SelectedItem = Give("SCP-115-2", RcTemp, 100); Take(); _test = new Vector2(0, -1); }
        if (_tst == 1) Player.Teleport(W(new Vector3(-4, 0.7f, 5)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "setup":
                if (_tst == 1) { Drawer(); P(Messages.Text); var key = Facility.Items.First(i => i.Data.TempName == "key115"); Inv.PickItem(key); Drawer(); P(Messages.Text); Inv.SelectedItem = key; Inv.OnUsed(); P($"held {Inv.SelectedItem?.Data.TempName} view {Inv.ViewForSelected()}"); Drawer(); var rc = Facility.Items.First(i => i.Data.TempName == RcTemp); Inv.PickItem(rc); UseItem(rc); P(Messages.Text); var bat = Give("9V Battery", "bat"); Inv.Combine(bat, rc); Inv.SelectedItem = Give("Diesel Can", "fuel115"); Touch(); P($"{Describe()} rc {rc.Data.State:0}"); UseItem(rc); P($"driving {_driving}"); } break;
            case "play":      // as a player does it: the key used from the inventory, then a click on the drawer
                if (_tst == 1) { var w = W(DrawerShut); P(A.PressAt(w) + ": " + Messages.Text); var key = Facility.Items.First(i => i.Data.TempName == "key115"); Inv.PickItem(key); P(A.PressAt(w) + ": " + Messages.Text); P(A.UseAt(key, w)); P(A.PressAt(w) + ": " + Messages.Text + $" unlocked {_unlocked}"); var can = Facility.Items.First(i => i.Data.TempName == "fuel115"); Inv.PickItem(can); P(A.UseAt(can, _p + Vector3.Up * 0.12f) + $" fuel {_fuel:0}"); } break;
            case "door" or "slow":
                if (_tst == 1) { Entrance!.Open = false; Entrance.Data.KeyCard = 5; Go(new Vector3(0, 0, arg == "door" ? 9 : 1.4f), 0); }
                if (_tst is 6 or 16 or 40) P($"{Describe()} door open {Entrance!.Open} locked {Entrance.Locked}"); if (_tst == 16) _test = Vector2.Zero; break;
            case "premium":   // one can on an empty tank, then one more
                if (_tst == 1) { for (int k = 0; k < 2; k++) { var can = Give("Premium Diesel", "premium115"); Inv.PickItem(can); P(A.UseAt(can, _p) + ": " + Messages.Text + $" fuel {_fuel} still has it {Inv.Slots.Contains(can)}"); } }
                break;
            case "wall": if (_tst == 1) Go(new Vector3(-2, 0, 6), 90); if (_tst is 12 or 30) P(Describe()); break;
            case "man" or "zombie" or "self":
                if (_tst == 1)
                {
                    if (arg == "man") { _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 4), 0, "D-1150"); _tn.State = 99; }
                    if (arg == "zombie") { _tz = new NpcZombie { Player = Player, Facility = Facility }; A.Facility.AddChild(_tz); _tz.GlobalPosition = W(new Vector3(0, 0.7f, 4)); _tz.Passive = true; _tz.ProcessMode = Node.ProcessModeEnum.Disabled; }
                    if (arg == "self") Player.Teleport(W(new Vector3(0, 0.7f, 4)), 0);
                    Go(new Vector3(0, 0, 8.4f), 0);
                }
                if (_tst == 14) { P($"{Describe()} npc {(_tn == null ? "-" : $"hp {_tn.Health:0} dead {_tn.IsDead}")} zombie {(_tz == null ? "-" : $"hp {_tz.HP:0} dead {_tz.IsDead}")} player injuries {Player.Injuries:0.0} dead {Player.KillTimer < 0}"); _test = Vector2.Zero; } break;
            case "park": if (_tst == 1) { Entrance!.SnapOpen(); Go(Vector3.Zero, 90); _test = Vector2.Zero; } if (_tst == 4) Entrance!.Open = false; if (_tst == 8) P($"door open {Entrance!.Open}"); break;
            case "stairs":    // three 20 cm steps up and down again
                if (_tst == 1) { for (int i = 0; i < 3; i++) Kit.Box(new Vector3(0, 0.1f * (i + 1), 5.4f - i * 0.15f), new Vector3(1.6f, 0.2f * (i + 1), 2.2f - i * 0.6f), AnnexMesh.Solid(new Color(0.4f, 0.4f, 0.4f), 1), 1, true); Go(new Vector3(0, 0, 8.6f), 0); }
                if (_tst < 8) P($"{Describe()} y {L(_p).Y:0.00} pitch {Mathf.RadToDeg(_pitch):0}"); if (_tst == 12) _test = new Vector2(0, -0.6f); break;
            case "scrape":    // along the side wall at 25 degrees
                if (_tst == 1) Go(new Vector3(-2.6f, 0, 14.2f), -115); if (_tst < 7) P($"{Describe()} yaw {Mathf.RadToDeg(_yaw) - RootYawDeg:0}"); break;
            case "circle":    // round and round, keys held: the player with them down too
                if (_tst == 1) { Go(new Vector3(0, 0, 7.6f), 0); _test = new Vector2(1, -1); Input.ActionPress("move_forward"); Input.ActionPress("crouch"); _walk0 = Player.GlobalPosition; }
                if (_tst is 10 or 20) P($"{Describe()} player moved {(_walk0 - Player.GlobalPosition) with { Y = 0 }:0.000} speed {Player.CurrSpeed:0.000} crouch {Player.Crouch}");
                if (_tst == 21) { Release(); } if (_tst == 25) { P($"let go: player moved {((_walk0 - Player.GlobalPosition) with { Y = 0 }).Length():0.00} m"); Input.ActionRelease("move_forward"); } break;
            case "joiner":    // a joined player takes the controls (their machine run with --netstick=1,-1)
                if (_tst == 1 && Players.All.FirstOrDefault(p => !p.IsLocal) is { } jp) { _jp = jp; using (Players.FocusOn(jp)) { jp.GlobalPosition = W(new Vector3(-4, 0.7f, 5)); Go(new Vector3(0, 0, 7.6f), 0); _test = null; } _walk0 = jp.GlobalPosition; }
                if (_tst % 8 == 0 && _jp != null) P($"{Describe()} gear {_jp.Gear} stick {_jp.Cmd.Stick}"); break;
            case "driver":    // the truck looks at whoever drives it
                if (_tst == 1) { Player.Teleport(W(new Vector3(0.5f, 0.7f, 4.6f)), Mathf.DegToRad(RootYawDeg + 170)); Player.PitchDeg = -14; Go(new Vector3(0.1f, 0, 6.6f), -8); _test = Vector2.Zero; } if (_tst == 3 && Players.Multi) { Release(); Inv.SelectedItem = null; Kit.Light(new Vector3(-1.6f, 2.2f, 6.6f), Colors.White, 2, 6); } if (Players.All.FirstOrDefault(p => !p.IsLocal) is { } b2) { b2.Teleport(W(new Vector3(-1.6f, 0.05f, 4.6f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst > 1 && A.GetTree().Root.FindChild("CoopBot2", true, false) is { } cb) cb.ProcessMode = Node.ProcessModeEnum.Disabled; } break;
            case "cam": if (_tst == 1) { Go(PlateAt + new Vector3(0, 0.045f, 0), 8); _test = Vector2.Zero; } break;
            case "hold": if (_tst == 1) Inv.SelectedItem = Give("SCP-115-2", RcTemp, 0); break;
        }
    }

    const string DocText = @"Item #: SCP-115

Object Class: Safe

Special Containment Procedures: SCP-115-1 is stored in Secure Vehicles Storage. Access is limited to staff of Level 3 or above. SCP-115-2 is kept in a locked drawer of Dr. ██████'s desk and is not to be used without Dr. ██████'s explicit approval. Whoever signs it out will bring it back.

Description: SCP-115-1 is a toy dump truck of cheap plastic. It weighs about 90 tonnes, as the real vehicle would. Nobody knows how: it is plastic all the way through.

It also moves under its own power, and does everything a real dump truck can, only smaller. It can carry or tow about 120 tonnes. It is driven with SCP-115-2, a much modified radio controller, although SCP-115-1 has no receiver. SCP-115-2 needs ordinary batteries.

SCP-115-1 needs diesel. There is a small port on its left side. It uses as much as the real thing, and where it keeps it is not known.

It was found on a building site in ████████, where nobody had been able to move it.";

    const string Memo = @"To everyone who has ever signed out 115-2:

I would like to remind you of NEWTON'S LAWS.

It is thirty centimetres long. It weighs ninety tonnes. It does not stop when you let go of the stick. It does not stop when it meets a wall. It does not stop when it meets a door, as the people who used to have a door on the east side of the store can tell you.

It stops for a containment door. We found that out as well.

Whoever drew a face on the hole in the wall: very funny.

- Dr. ██████

P.S. The key is not kept on the workbench. The key had BETTER not be kept on the workbench.";
}
