using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-128 "Kinetic Energy Entity" (HK-016, rewritten by WrongJohnSilver). User-approved card 2026-12-22. HCZ Level 3: a blast-proof
/// chamber with a free-spinning wheel on a concrete pedestal, an antechamber whose two doors don't face each other, ballistic armour, foam
/// nozzles and an rpm readout. The wheel has jammed, and it roams. In a room with it loose things (dropped items and guns, and the bits
/// it carries round with it) shake, and then fly at the walls and at people: heavy things hurt a lot, small ones are like bullets. Only
/// along a line of sight; people and what they carry are never thrown. Clear the wheel and give it a spin, and it comes home.
/// </summary>
public sealed class Scp128 : AnnexModule
{
    public override string Number => "128";
    public override string Title => "Kinetic Energy Entity";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 11.4f;
    public override float Depth => 15.6f;
    public override int EntranceKey => 3;   // no clearance given: Euclid default, Level 3

    const float H = 4.6f, H1 = 2.9f, Zw = 4.9f, Limit = 4000, Full = 9200, Sight = 11f;
    static readonly Vector3 WheelAt = new(0, 1.55f, 10.4f), DoorAt = new(3.6f, 0, Zw);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _rungs = null!, _blur = null!; float _linger, _rock, _knock; Node3D _rim = null!, _wheel = null!, _wedge = null!; Label3D _rpmL = null!, _statL = null!; Screen _scr = null!; DoorNode _inner = null!;
    readonly List<Node3D> _foamN = new(); readonly List<CpuParticles3D> _foam = new();
    float _rpm, _t, _calm, _foamT, _pull = -1, _next = 5, _roam = 110, _homeT; bool _jam = true, _home;
    Node3D _ent = null!; Vector3 _goal; readonly AnnexWorld.Walker _walk = new() { Door = d => d.Open || !d.Locked && d.Data.KeyCard <= 3 && d.Data.Code == "" };

    sealed class Bit { public Node3D N = null!; public float Mass, R, Ang, Rad, High, Spin; public Vector3 V; public int Mode; public float T; }   // 0 circling, 1 shaking, 2 flying, 3 lying
    readonly List<Bit> _bits = new(); readonly List<(ItemNode it, float t, Vector3 at)> _shake = new(); readonly List<AnnexThrow> _fly = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.1f, 0.05f, 7.2f), WheelAt + new Vector3(0, -0.25f, 0));
    public override float? PhotoFov => 48;

    public override void Build()
    {
        float hw = Width / 2; var steel = AnnexKit.Mat("metalpanels.jpg"); var con = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), steel, AnnexKit.Mat("concrete.jpg"), H);
        // the antechamber: a lower ceiling, and the way on isn't opposite the way in
        Kit.Box(new Vector3(0, H1 + 0.05f, (Zw - WallT / 2) / 2), new Vector3(Width - 0.004f, 0.1f, Zw - WallT / 2 - 0.004f), AnnexKit.Mat("concrete.jpg"), 1f, true);
        Partition(new Vector3(-hw, 0, Zw), new Vector3(hw, 0, Zw), H, con, new AnnexKit.Hole(hw + DoorAt.X - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 3.4f, 2.6f, 1.05f, 1.95f, true));
        _inner = Door(DoorAt, 0, 3); _inner.AutoClose = false;
        Kit.Light(new Vector3(-2.6f, H1 - 0.15f, 2.3f), new Color(1f, 0.97f, 0.9f), 1.1f, 6.5f); Kit.Light(new Vector3(2.8f, H1 - 0.15f, 2.3f), new Color(1f, 0.97f, 0.9f), 1.0f, 6.5f);
        foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { 7.4f, 13.2f }) Kit.Light(new Vector3(s * 3.4f, H - 0.2f, z), new Color(0.92f, 0.97f, 1f), 2.3f, 11f);
        // ribs of thicker plate round the chamber, a grated vent, cages over camera, speaker and lasers
        for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (hw - 0.055f), H / 2, 6.3f + i * 2.7f), new Vector3(0.1f, H - 0.008f, 0.3f), AnnexMesh.Solid(new Color(0.33f, 0.35f, 0.37f), 0.7f, 0.25f), 1f, false);
        foreach (int s in new[] { -1, 1 }) { WallMount(Model("laser128", new Vector3(s * (hw - 0.004f), 1.2f, 8.9f), s * 90), "128 laser"); WallMount(Model("laser128", new Vector3(s * (hw - 0.004f), 2.2f, 11.7f), s * 90), "128 laser b"); }
        CamFeed(new Vector3(-hw + 0.35f, H + CamFlush, Depth - 0.35f), 315, 26, 0, new Vector3(-4.55f, 1.43f, Zw - 0.302f), 180);

        // the wheel
        Model("pedestal128", WheelAt with { Y = 0 }, 0, true); _wheel = Model("wheel128", WheelAt, 0); _rim = (Node3D)_wheel.FindChild("Rim", true, false)!; _rungs = (Node3D)_wheel.FindChild("Rungs", true, false)!; _blur = (Node3D)_wheel.FindChild("Blur", true, false)!;
        _wedge = new Node3D { Position = WheelAt + new Vector3(0.02f, -0.86f, -0.52f), RotationDegrees = new Vector3(38, 18, 8) }; Root.AddChild(_wedge);
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.36f, 0.05f, 0.5f), 0.02f), AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.2f), 0.9f), _wedge); AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.3f, 0.02f, 0.12f), 0.008f), AnnexMesh.Solid(new Color(0.6f, 0.48f, 0.12f), 0.9f), _wedge, new Vector3(0, 0.03f, 0.12f));
        ClickBox(WheelAt + new Vector3(0, -0.55f, -0.75f), new Vector3(0.4f, 0.5f, 0.4f), 2.4f, Unjam, () => _jam); ClickBox(WheelAt + new Vector3(0, 0.1f, -0.7f), new Vector3(0.45f, 0.6f, 0.4f), 2.4f, Push, () => !_jam);
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
        {
            var n = Model("nozzle128", new Vector3(a * 2.6f, H - 0.004f, 10.3f + b * 2.6f), 0); _foamN.Add(n);
            var f = AnnexFx.Steam(Root, new Vector3(a * 2.6f, H - 0.35f, 10.3f + b * 2.6f), Vector3.One * 0.05f, 90, 0.85f); f.Direction = Vector3.Down; f.Spread = 32; f.Gravity = new Vector3(0, -5, 0); f.InitialVelocityMin = 2; f.InitialVelocityMax = 4; f.Lifetime = 1.3f; f.Preprocess = 0; f.ScaleAmountMin = 0.35f; f.ScaleAmountMax = 0.8f; f.Color = new Color(0.98f, 0.97f, 0.9f); f.Emitting = false; _foam.Add(f);
        }
        // the antechamber's fittings
        Model("armour128", new Vector3(-hw + 0.005f, 0, 2.2f), -90, true); Click(new Vector3(-hw + 0.45f, 1.2f, 2.2f), 2f, Armour);
        var co = new Vector3(-2.1f, 0, Zw - WallT / 2 - 0.75f); Model("console", co, 0, true);
        _scr = ConsoleScreen(co, 0, "WHEEL MONITOR", () => $"SPEED   {_rpm:0} RPM\nWHEEL   {(_jam ? "JAMMED" : _rpm < 40 ? "STOPPED" : "TURNING")}\nENTITY  {(_home ? "CONTAINED" : InChamber(_ent.Position) ? "IN CHAMBER" : "AT LARGE")}\nFOAM    {(_foamT > 0 ? "RUNNING" : "READY")}");
        ClickBox(co + new Vector3(0, 1.0f, 0), new Vector3(0.6f, 0.3f, 0.4f), 2f, Foam); WallMount(Kit.Plate("FOAM NOZZLES", new Vector3(co.X, 0.93f, Zw - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Steel), "128 foam");
        _rpmL = Kit.Readout(new Vector3(-2.1f, 2.6f, Zw - WallT / 2 - 0.052f), 180, 1.5f, 0.2f, new Color(1f, 0.55f, 0.2f), 120); _statL = Kit.Readout(new Vector3(-2.1f, 2.3f, Zw - WallT / 2 - 0.052f), 180, 1.5f, 0.13f, new Color(0.7f, 0.9f, 1f), 92);
        Model("desk", new Vector3(hw - 0.5f, 0, 1.5f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.35f, 0, 1.5f), -90, 1f, true);
        Doc("Document SCP-128", DocText, new Vector3(hw - 0.5f, 0.79f, 1.15f)); Doc("SCP-128 Wheel Procedure", Rules, new Vector3(hw - 0.45f, 0.79f, 1.55f)); Doc("SCP-128 Recovery Log", Recovery, new Vector3(hw - 0.55f, 0.79f, 1.95f));
        WallMount(Kit.Plate("NOTHING LOOSE PAST THIS DOOR.\nPENS. KEYS. BADGES. COINS.\nEMPTY YOUR POCKETS.", new Vector3(2.4f, 2.2f, Zw - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Danger), "128 loose");

        // where pockets are emptied, the counter that reads the wheel, its cable; the marks of everything it has thrown
        Model("trays128", new Vector3(0.75f, 0, Zw - WallT / 2 - 0.24f), 0, true); Model("sensor128", WheelAt with { Y = 0 } + new Vector3(-1.25f, 0, 0), 0, true);
        AnnexMesh.Tube(Root, new[] { WheelAt with { Y = 0.012f } + new Vector3(-1.29f, 0, 0.14f), WheelAt with { Y = 0.012f } + new Vector3(-1.5f, 0, 1.2f), WheelAt with { Y = 0.012f } + new Vector3(-1.2f, 0, 3.2f), new Vector3(-1.3f, 0.012f, Depth - 0.03f), new Vector3(-1.3f, 0.5f, Depth - 0.02f), new Vector3(-1.3f, 2.4f, Depth - 0.02f) }, _ => 0.011f, AnnexModels12.Dark, 60, 8);
        AnnexMesh.Torus(Root, WheelAt with { Y = 0.002f }, 2.1f, 0.012f, AnnexMesh.Solid(new Color(0.68f, 0.52f, 0.12f), 0.95f));
        var dr = new Random(1280); var dm = AnnexMesh.Solid(new Color(0.13f, 0.135f, 0.14f), 0.9f); var dh = AnnexMesh.Solid(new Color(0.4f, 0.41f, 0.42f), 0.6f, 0.3f); float U() => (float)dr.NextDouble();
        for (int i = 0; i < 44; i++)
        {
            int side = i % 3 - 1; float q = 0.025f + U() * U() * 0.09f, y = 0.35f + U() * 2.9f; var at = side == 0 ? new Vector3((U() - 0.5f) * (Width - 0.8f), y, Depth) : new Vector3(side * hw, y, 6.6f + (i / 3 % 3) * 2.7f + 0.3f + U() * 1.6f); var sc = side == 0 ? new Vector3(1 + U() * 0.6f, 1, 0.09f) : new Vector3(0.09f, 1, 1 + U() * 0.6f);
            AnnexMesh.Ball(Root, at, q, dm, sc); AnnexMesh.Ball(Root, at + new Vector3(side == 0 ? q * 0.2f : 0, -q * 0.3f, side == 0 ? 0 : q * 0.2f), q * 0.82f, dh, side == 0 ? sc with { Z = 0.13f } : sc with { X = 0.13f });
        }
        _ent = new Node3D { Name = "SCP128", Position = new Vector3(-2.6f, 1.2f, 8.2f) }; Root.AddChild(_ent); if (Annex.PhotoMode) return;
        _ent.Reparent(A, true); _goal = _ent.GlobalPosition; AnnexRoomSync.Spawned.Add(_ent); var th = NpcHuman.AddThreat(_ent, false, null, () => !_home); th.Label = "128"; th.Nav = true;
        var rng = new Random(128); var mt = AnnexMesh.Solid(new Color(0.5f, 0.5f, 0.48f), 0.55f, 0.4f); var dk = AnnexMesh.Solid(new Color(0.16f, 0.17f, 0.18f), 0.9f); var ye = AnnexMesh.Solid(new Color(0.75f, 0.55f, 0.12f), 0.8f); var wh = AnnexMesh.Solid(new Color(0.85f, 0.84f, 0.8f), 0.7f);
        for (int i = 0; i < 12; i++)
        {
            var n = new Node3D { Name = "Bit128" }; A.AddChild(n); AnnexRoomSync.Spawned.Add(n); float m = 0.06f, r = 0.02f;
            switch (i)
            {
                case 0: n.AddChild(AnnexModels.Make("bit128_0")!); m = 1.6f; r = 0.06f; break;                // a spanner
                case 1: n.AddChild(AnnexModels.Make("bit128_1")!); m = 0.9f; r = 0.12f; break;                                            // a hard hat
                case 2: n.AddChild(AnnexModels.Make("bit128_2")!); m = 0.35f; r = 0.05f; break;                      // a mug
                case 3: n.AddChild(AnnexModels.Make("bit128_3")!); m = 6; r = 0.14f; break;   // a toolbox
                case 4: n.AddChild(AnnexModels.Make("bit128_4")!); m = 7; r = 0.12f; break;              // an extinguisher
                default: AnnexMesh.Cyl(n, Vector3.Zero, 0.011f + i % 3 * 0.003f, 0.012f, mt, null, 6); AnnexMesh.Cyl(n, new Vector3(0, 0.024f, 0), 0.006f, 0.045f, mt); break;                                          // bolts
            }
            _bits.Add(new Bit { N = n, Mass = m, R = r, Ang = (float)rng.NextDouble() * Mathf.Tau, Rad = 0.35f + (float)rng.NextDouble() * 0.6f, High = (float)rng.NextDouble() * 1.4f - 0.6f, Spin = 2 + (float)rng.NextDouble() * 5 }); n.GlobalPosition = _ent.GlobalPosition;
        }
    }

    bool InChamber(Vector3 _) { var l = L(_ent.GlobalPosition); return InsideLocal(l) && l.Z > Zw; }
    static bool Chamber(Vector3 l) => l.Z > Zw && l.Z < 15.6f && Mathf.Abs(l.X) < 5.7f && l.Y > -1 && l.Y < 5;

    // ---------------------------------------------------------------- the wheel

    void Unjam()
    {
        if (_pull >= 0) return; _pull = 0; Sound("SFX\\Interact\\LeverFlip.ogg", WheelAt, 9); Say("A plate from somebody's armour is wedged between the rungs and the pedestal. You get both hands on it.", 4);
    }
    void Push()
    {
        if (_home) { Say("It's a blur of yellow and steel, with nobody in it. You keep your hands to yourself.", 4); return; }
        _rpm = Mathf.Max(_rpm, 160); Sound(AnnexMesh.AssetPath("wheel128.wav"), WheelAt, 14, 0.8f); Say("You haul on a rung and let go. The wheel turns, almost without a sound. It'd be hard to resist, if you were what it's for.", 5); if (_homeT <= 0) { _homeT = 60; if (Log) GD.Print("[128] wheel spun: it's on its way home"); }
    }
    void Foam()
    {
        if (_foamT > 0) return; _foamT = 9; _scr.Did(InChamber(default) && !_home ? "FOAM ON: ENTITY SLOWED" : "FOAM ON"); foreach (var f in _foam) f.Emitting = true; Sound(AnnexMesh.AssetPath("hose135.wav"), new Vector3(0, 3, 10.4f), 18); if (InChamber(default)) _calm = 25; if (Log) GD.Print("[128] foam");
    }
    void Armour()
    {
        if (Player.WearingVest > 0) { Say("You're already wearing one.", 3); return; }
        if (Inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 5); return; }
        if (_armour <= 0) { Say("The rest are the wrong size, or have holes in them.", 4); return; }
        _armour--; Inv.PickItem(Item("Ballistic Vest", "vest", PlayerLocal + Vector3.Up * 0.3f)); Say("You take a set of ballistic armour off the rack.", 4);
    }
    int _armour = 2;

    // ---------------------------------------------------------------- the thing itself

    bool Clear(Vector3 a, Vector3 b) => Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(a, b, 1 | DoorNode.DoorLayer)).Count == 0;

    /// <summary>What it throws at: somebody it can see, or a wall.</summary>
    (Vector3 at, bool person) Aim(Vector3 from)
    {
        var who = AnnexWorld.Living(A).Where(p => p.At.DistanceTo(from) < Sight && Clear(from, p.At + Vector3.Up * 0.2f)).ToList();
        if (who.Count > 0 && Rng.NextDouble() < 0.7) return (who[Rng.Next(who.Count)].At + new Vector3(Rnd(-0.35f, 0.35f), Rnd(-0.2f, 0.5f), Rnd(-0.35f, 0.35f)), true);
        return (from + new Vector3(Rnd(-1, 1), Rnd(-0.05f, 0.3f), Rnd(-1, 1)).Normalized() * 8, false);
    }

    void Struck(float mass, float speed, PlayerController? p, NpcHuman? n, Vector3 at)
    {
        // heavy things hurt a lot, small ones are fast
        float d = Mathf.Clamp(0.3f + mass * 0.22f, 0.3f, 1.3f) * Mathf.Clamp(speed / 16, 0.3f, 1.2f);
        if (n != null) { n.Hurt(d * 48); n.Fear = Mathf.Max(n.Fear, 90); Sfx.Play3D(n, "SFX\\General\\BulletHit.ogg", 10); if (Log) GD.Print($"[128] hit {n.DisplayName} {mass:0.0} kg {speed:0} m/s"); return; }
        if (p == null) return; using var __f = Players.FocusOn(p);
        p.Injuries += d * (p.WearingVest > 0 ? 0.4f : 1); p.CameraShake = Mathf.Max(p.CameraShake, 3 + mass); p.HurtBy(DeathKind.Default, at); Sfx.Play2D(p, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 0.8f); if (Log) GD.Print($"[128] hit player {p.Slot} {mass:0.0} kg {speed:0} m/s injuries {p.Injuries:0.0}");
        if (p.Injuries > 4) p.KillAs(DeathKind.Default, at, "\"Cause of death of Subject D-9341: a coffee mug, travelling at 60 metres a second. See SCP-128.\"");
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return;
        // the wheel: driven while it's in it, else running down
        _rpm = _jam ? 0 : _home ? Mathf.MoveToward(_rpm, Full, dt * 900) : Mathf.Max(0, _rpm - dt * 2.5f); WheelTurn(dt);
        if (((int)(_t * 4) & 1) == 0) { _rpmL.Text = _jam ? "0 RPM" : $"{_rpm + (_home ? Rnd(-20, 20) : 0):0} RPM"; _statL.Text = _home && _rpm > Limit ? "CONTAINED" : _jam ? "WHEEL JAMMED - EVACUATE" : "BELOW 4000 - EVACUATE"; }
        if (_pull >= 0)
        {
            _pull += dt; A.Ui.Progress("PULLING IT FREE", Mathf.Clamp(_pull / 4, 0, 1)); _wedge.RotationDegrees = new Vector3(38 + Mathf.Sin(_pull * 21) * 2.5f, 18, 8);
            if (Player.GlobalPosition.DistanceTo(W(WheelAt)) > 3.2f) _pull = -1;
            else if (_pull >= 4) { _pull = -1; _jam = false; _wedge.Position = WheelAt with { Y = 0.03f } + new Vector3(1.3f, 0, -0.9f); _wedge.RotationDegrees = new Vector3(0, 40, 0); Sound("SFX\\General\\BodyFall.ogg", WheelAt, 10); _scr.Did("WHEEL CLEARED"); Say("It comes out with a shriek. The wheel swings free. All it needs is a push.", 5); if (Log) GD.Print("[128] unjammed"); }
        }
        if (_foamT > 0 && (_foamT -= dt) <= 0) foreach (var f in _foam) f.Emitting = false; _calm = Mathf.Max(0, _calm - dt);
        Roam(dt, ft); Bits(dt); Loose(dt);
        for (int i = _fly.Count - 1; i >= 0; i--) { _fly[i].Step(dt); if (_fly[i].Done) _fly.RemoveAt(i); }
    }

    /// <summary>What you see of the wheel. Its rungs are 10 degrees apart, so turned at its real speed they seem to stand still: past
    /// a brisk walk the rungs give way to a blur that goes round (user 2026-12-23: "scp-128's wheel should move if he is in it").
    /// With the wedge in, it heaves to and fro against it.</summary>
    void WheelTurn(float dt)
    {
        float turn = Mathf.Min(_rpm, 45) / 60 * Mathf.Tau * dt; bool inside = _home || _linger > 0;
        if (_jam)
        {
            float to = inside ? Mathf.Sin(_t * 13) * 0.05f + Mathf.Sin(_t * 5.3f) * 0.03f : 0, r = Mathf.MoveToward(_rock, to, dt * 1.6f); turn = r - _rock; _rock = r;
            if (inside) { _wedge.RotationDegrees = new Vector3(38 + _rock * 40, 18, 8 + _rock * 25); if ((_knock -= dt) <= 0) { _knock = Rnd(0.5f, 1.4f); Sound(AnnexMesh.AssetPath("clang128.wav"), WheelAt, 14, 0.45f); } }
        }
        else if (_home && (_knock -= dt) <= 0) { _knock = 2.6f; Sound(AnnexMesh.AssetPath("wheel128.wav"), WheelAt, 12, 0.35f); }
        _rim.RotateObjectLocal(Vector3.Right, turn);
        bool fast = _rpm > 260; if (_blur.Visible != fast) { _blur.Visible = fast; _rungs.Visible = !fast; } if (fast) _blur.RotateObjectLocal(Vector3.Right, Mathf.Min(_rpm / 40, 150) / 60 * Mathf.Tau * dt);
    }

    void Enter()
    {
        _home = true; _homeT = 0; _linger = 0; _scr.Did("ENTITY IN WHEEL"); Sound(AnnexMesh.AssetPath("wheel128.wav"), WheelAt, 18); if (Log) GD.Print("[128] home");
        foreach (var b in _bits) if (b.Mode < 2) { b.Mode = 2; b.V = new Vector3(Rnd(-1, 1), 0.5f, Rnd(-1, 1)); b.T = 0; }
    }

    void Roam(float dt, float ft)
    {
        if (_home) { _ent.GlobalPosition = W(WheelAt); return; }
        var at = _ent.GlobalPosition; float speed = _calm > 0 ? 0.5f : 2.6f;
        // it can't leave the wheel alone: jammed, it gets in and heaves at it a while; free, it stays
        if (_linger > 0)
        {
            if (!_jam) { Enter(); return; }
            _linger -= dt; _ent.GlobalPosition = _linger > 0 ? at.MoveToward(W(WheelAt), dt * 3) : W(new Vector3(-2.2f, 1.2f, 8.4f)); if (_linger <= 0) _goal = W(new Vector3(-3, 1.2f, 7.5f)); return;
        }
        if (_homeT > 0)
        {
            _homeT -= dt; _goal = W(WheelAt with { Y = 0 } + new Vector3(0, 0, -1.4f)); speed = 5.5f;
            var g = W(WheelAt); if (new Vector2(g.X - at.X, g.Z - at.Z).Length() < 2.2f) { Enter(); return; }
            // a door that won't open: it finds its own way after a while, through the vent
            if (_homeT <= 0) { at = W(new Vector3(-2.6f, 1.2f, 8.2f)); _homeT = 10; }
        }
        else if ((_roam -= dt) <= 0 || new Vector2(_goal.X - at.X, _goal.Z - at.Z).Length() < 1)
        {
            if (_roam <= 0 || !Chamber(L(at))) { _roam = Rnd(35, 80); _goal = Next(at); if (Log) GD.Print($"[128] off to {_goal:0}"); }
            else if (Rng.Next(3) == 0 && _pull < 0 && L(at).DistanceTo(WheelAt) < 5) { _linger = Rnd(6, 11); if (Log) GD.Print("[128] at the wheel"); return; }
            else _goal = W(new Vector3(Rnd(-4, 4), 1.2f, Rnd(6, 14)));
        }
        var feet = at with { Y = AnnexWorld.Floor(A, at + Vector3.Down * 0.6f) }; var nx = _walk.Advance(A, feet, AnnexWorld.Via(this, feet, _goal, new Vector2(DoorAt.X, Zw)), speed * dt, ft);
        foreach (var d in Facility.Doors) if (GodotObject.IsInstanceValid(d) && !d.Open && !d.Locked && d.Data.Code == "" && d.Data.KeyCard is >= 0 and <= 3 && d.IsElevatorDoor == 0 && d.GlobalPosition.DistanceTo(feet) < 1.5f) { d.Open = true; Sfx.Play3D(d, "SFX\\Door\\DoorOpenFast.ogg", 14, 1); }
        _ent.GlobalPosition = nx with { Y = nx.Y + 1.2f + Mathf.Sin(_t * 1.3f) * 0.12f };
    }

    Vector3 Next(Vector3 at)
    {
        if (!A.InGrid) { var m = A.Modules[Rng.Next(A.Modules.Count)]; return m.W(new Vector3(Rnd(-2, 2), 0, -2f)); }
        var near = Facility.Layout.Rooms.Where(r => { var c = new Vector3(r.X, r.Y, -r.Z) * K; return Mathf.Abs(c.Y - at.Y) < 2.5f && c.DistanceTo(at) is > 6 and < 38; }).ToList(); if (near.Count == 0) return W(new Vector3(0, 0, -2));
        var g = near[Rng.Next(near.Count)]; return new Vector3(g.X, g.Y, -g.Z) * K;
    }

    /// <summary>The things it has picked up on the way: they go round it, tremble, and are let go at somebody.</summary>
    void Bits(float dt)
    {
        var c = _ent.GlobalPosition; bool near = Players.NearestDistance(c) < 30;
        foreach (var b in _bits)
        {
            b.T += dt; if (!GodotObject.IsInstanceValid(b.N)) continue;
            switch (b.Mode)
            {
                case 0 or 1:
                    b.Ang += dt * (b.Mode == 1 ? 9 : _calm > 0 ? 0.7f : 2.4f) / b.Rad; var to = c + new Vector3(Mathf.Cos(b.Ang) * b.Rad, b.High + Mathf.Sin(_t * 1.7f + b.Ang) * 0.1f, Mathf.Sin(b.Ang) * b.Rad); if (b.Mode == 1) to += new Vector3(Rnd(-1, 1), Rnd(-1, 1), Rnd(-1, 1)) * 0.025f;
                    b.N.GlobalPosition = b.N.GlobalPosition.DistanceTo(to) > 6 ? to : b.N.GlobalPosition.Lerp(to, Mathf.Min(1, dt * 9)); b.N.RotateY(b.Spin * dt); b.N.RotateX(b.Spin * 0.7f * dt);
                    if (b.Mode == 1 && b.T > 1.1f) { var (at, _) = Aim(b.N.GlobalPosition); b.V = (at - b.N.GlobalPosition).Normalized() * (b.Mass > 3 ? 13 : b.Mass > 0.3f ? 19 : 34); b.Mode = 2; b.T = 0; Sfx.Play3D(b.N, AnnexMesh.AssetPath(b.Mass > 0.3f ? "whoosh128.wav" : "ping128.wav"), 14, 0.8f); }
                    break;
                case 2:
                    b.V += Vector3.Down * 9.8f * dt; var p0 = b.N.GlobalPosition; var p1 = p0 + b.V * dt; float sp = b.V.Length();
                    if (sp > 6)
                    {
                        foreach (var p in Players.All) if (Players.Usable(p, false) && p.KillTimer >= 0 && Near(p.GlobalPosition, p0, p1, b.R)) { Struck(b.Mass, sp, p, null, p0); b.V *= -0.15f; p1 = p0; break; }
                        foreach (var n in NpcHuman.All.ToList()) if (GodotObject.IsInstanceValid(n) && !n.IsDead && n.Visible && ScpAttack.NumberOf(n) == null && Near(n.GlobalPosition, p0, p1, b.R)) { Struck(b.Mass, sp, null, n, p0); b.V *= -0.15f; p1 = p0; break; }
                    }
                    var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(p0, p1 + b.V.Normalized() * b.R, 1 | DoorNode.DoorLayer));
                    if (hit.Count > 0)
                    {
                        var nrm = (Vector3)hit["normal"]; p1 = (Vector3)hit["position"] + nrm * b.R; if (sp > 5) { Sfx.Play3D(b.N, AnnexMesh.AssetPath("clang128.wav"), 16, Mathf.Clamp(sp / 20, 0.2f, 1)); NpcHuman.Noise(p0, 9); }
                        b.V = b.V.Bounce(nrm) * 0.35f; if (sp < 1.5f && nrm.Y > 0.6f) { b.Mode = 3; b.T = 0; }
                    }
                    b.N.GlobalPosition = p1; b.N.RotateX(sp * dt); if (b.T > 8) { b.Mode = 3; b.T = 0; }
                    break;
                case 3: if (!_home && b.T > 3 && (b.N.GlobalPosition.DistanceTo(c) < 9 && Clear(c, b.N.GlobalPosition + Vector3.Up * 0.1f) || b.T > 25 && Players.NearestDistance(b.N.GlobalPosition) > 12)) { b.Mode = 0; b.T = 0; } break;
            }
        }
        if (_home || !near || (_next -= dt * (_calm > 0 ? 0.2f : 1)) > 0) return;
        _next = Rnd(1.6f, 4.5f); var ready = _bits.Where(b => b.Mode == 0).ToList(); if (ready.Count == 0 || !AnnexWorld.Living(A).Any(p => p.At.DistanceTo(c) < Sight && Clear(c, p.At + Vector3.Up * 0.2f))) return;
        int k = Math.Min(ready.Count, Rng.Next(1, 4)); for (int i = 0; i < k; i++) { var b = ready[Rng.Next(ready.Count)]; if (b.Mode == 1) continue; b.Mode = 1; b.T = 0; } Sfx.Play3D(_ent, AnnexMesh.AssetPath("rattle128.wav"), 13, 0.9f);
    }
    static bool Near(Vector3 body, Vector3 a, Vector3 b, float r) { var d = b - a; float t = d.LengthSquared() < 1e-6f ? 0 : Mathf.Clamp((body - a).Dot(d) / d.LengthSquared(), 0, 1); var q = a + d * t; return new Vector2(q.X - body.X, q.Z - body.Z).Length() < 0.28f + r && q.Y - body.Y is > -0.75f and < 1.05f; }

    /// <summary>Items lying about where it can see them: a tremble first, then off they go.</summary>
    void Loose(float dt)
    {
        if (_home) { foreach (var (it, _, a) in _shake) if (GodotObject.IsInstanceValid(it)) it.GlobalPosition = a; _shake.Clear(); return; }
        for (int i = _shake.Count - 1; i >= 0; i--)
        {
            var (it, t, at) = _shake[i]; if (!GodotObject.IsInstanceValid(it) || it.Data.Picked || it.Flying) { _shake.RemoveAt(i); continue; }
            t += dt; it.GlobalPosition = at + new Vector3(Rnd(-1, 1), Rnd(0, 1), Rnd(-1, 1)) * 0.012f; if (t < 1.3f) { _shake[i] = (it, t, at); continue; }
            _shake.RemoveAt(i); it.GlobalPosition = at; var from = at + Vector3.Up * 0.12f; var (aim, _) = Aim(from); bool gun = Guns.IsGun(it.Data.TempName) || Scp127.Is(it.Data.TempName); float m = gun ? 2.6f : 0.25f, v = gun ? 15 : 20;
            var f = AnnexThrow.Launch(it, from, (aim - from).Normalized() * v + Vector3.Up * 1.2f, 0.05f, Player); f.Bounce = 0.3f; f.Hit = (p, n) => { Struck(m, v, p, n, from); return true; }; _fly.Add(f); if (Log) GD.Print($"[128] threw {it.Data.Name}");
        }
        if (_calm > 0 || ((int)(_t * 70) % 45) != 0 || _shake.Count > 4) return; var c = _ent.GlobalPosition;
        foreach (var it in Facility.Items) if (GodotObject.IsInstanceValid(it) && !it.IsQueuedForDeletion() && !it.Data.Picked && it.Visible && !it.Flying && !it.TiedDown && it.GlobalPosition.DistanceTo(c) < 7 && Rng.Next(5) == 0 && it.Data.TempName != "adoc" && Clear(c, it.GlobalPosition + Vector3.Up * 0.15f)) { _shake.Add((it, 0, it.GlobalPosition)); if (_shake.Count > 4) break; }
    }

    public override bool CanBreach => _home;
    public override bool ForceBreach() { if (!_home) return false; _jam = true; _home = false; _roam = 5; _wedge.Position = WheelAt + new Vector3(0.02f, -0.86f, -0.52f); _wedge.RotationDegrees = new Vector3(38, 18, 8); return true; }
    public override void SaveLive(Dictionary<string, string> into) { var p = _ent.GlobalPosition; into["Annex128.s"] = FormattableString.Invariant($"{(_jam ? 1 : 0)};{(_home ? 1 : 0)};{_rpm:0};{p.X:0.00};{p.Y:0.00};{p.Z:0.00};{_armour}"); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex128.s", out var s) || s.Split(';') is not { Length: 7 } f) return; float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
        bool jam = N(0) > 0; if (!jam && _jam) { _wedge.Position = WheelAt with { Y = 0.03f } + new Vector3(1.3f, 0, -0.9f); _wedge.RotationDegrees = new Vector3(0, 40, 0); }
        _jam = jam; _home = N(1) > 0; _rpm = N(2); _ent.GlobalPosition = _goal = new Vector3(N(3), N(4), N(5)); _armour = (int)N(6); foreach (var b in _bits) { b.N.GlobalPosition = _ent.GlobalPosition; b.Mode = _home ? 2 : 0; b.V = new Vector3(Rnd(-1, 1), 0, Rnd(-1, 1)); b.T = 0; }
    }
    public override string Describe() => $"at {L(_ent.GlobalPosition):0.0} jam {_jam} rpm {_rpm:0} home {_home} bits {string.Join("", _bits.Select(b => b.Mode))} calm {_calm:0} injuries {Player.Injuries:0.0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 26;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 128 {arg}: {s}");
        _tst++;
        switch (arg)
        {
            case "wheel":
                if (_tst == 1) { PlayerController.GodMode = true; Player.Teleport(W(WheelAt + new Vector3(0, -0.85f, -1.7f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 2) P(A.PressAt(W(WheelAt + new Vector3(0, -0.55f, -0.75f)))); if (_tst == 8) { P(Describe()); P(A.PressAt(W(WheelAt + new Vector3(0, 0.1f, -0.7f)))); } if (_tst is 12 or 25) P(Describe()); break;
            case "strain" or "spin":      // it in the wheel: jammed, it heaves; free, it runs
                if (_tst == 1) { PlayerController.GodMode = true; Player.Teleport(W(WheelAt + new Vector3(-2.7f, -0.85f, -2.2f)), Mathf.DegToRad(RootYawDeg + 229)); _ent.GlobalPosition = W(WheelAt); _linger = 30; if (arg == "spin") _jam = false; }
                P($"rim {_rim.RotationDegrees.X:0.0} {_rim.RotationDegrees.Y:0} rungs {_rungs.Visible} blur {_blur.Visible} {_blur.RotationDegrees.X:0} rpm {_rpm:0}"); break;
            case "hurt": if (_tst == 1) { Player.Teleport(W(new Vector3(2.5f, 0.7f, 8f)), 0); _tn = Human(NpcHuman.Kind.Clerk, new Vector3(3.2f, 0, 12f), 0, "Dr. Test"); _tn.State = 99; var it = Item("Level 1 Key Card", "key1", new Vector3(0, 0.1f, 7.5f)); } if (_tst is 10 or 25) P(Describe() + $" test person dead {_tn!.IsDead}"); break;
            case "roam": if (_tst == 1) { _roam = 1; PlayerController.GodMode = true; Player.Teleport(W(new Vector3(-3, 0.7f, 2)), 0); } if (_tst % 5 == 0) P(Describe()); break;
            case "foam": if (_tst == 1) Player.Teleport(W(new Vector3(-2.1f, 0.7f, 2.9f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst == 2) P(A.PressAt(W(new Vector3(-2.1f, 1.0f, Zw - WallT / 2 - 0.75f)))); if (_tst == 5) P(Describe()); break;
        }
    }

    const string DocText = @"Item #: SCP-128

Object Class: Euclid

Special Containment Procedures: SCP-128 is kept in a windowless chamber with blast-proof doors and walls. The ventilation is that of a clean room: nothing in the air, nothing on the floor. Cameras, speakers and lasers are welded behind grating.

The chamber is entered through an antechamber with a second door. The two are not in line with one another.

In the middle is a freely spinning wheel on a concrete pedestal. SCP-128 keeps it turning. If the speed drops below 4,000 rpm, evacuate, and flood the chamber from the foam nozzles.

Anybody going in wears ballistic armour and carries nothing loose.

Description: SCP-128 is an invisible, intangible entity that moves things. It is noticed only by what it does: objects start to tremble, and then fly.

A small thing can reach 900 metres a second in a tenth of a second. A big one goes more slowly, and does more. It needs to see what it moves. A sheet of paper is enough to stop it.

It does not move people, dead or living, nor what they hold. Plants neither. Staff have reported a light tugging.

It prefers things it hasn't had before.";

    const string Rules = @"WHEEL PROCEDURE

IF THE WHEEL HAS STOPPED:

1. Foam. It gets slow and sulky in foam. That gives you about twenty-five seconds.
2. Armour on. Pockets empty. In.
3. Clear whatever has jammed it.
4. Give the wheel a push and get out of the way.

It will come back by itself. It always has. Wherever it has gone, it can tell when the wheel is turning.

5. Count the bolts afterwards.";

    const string Recovery = @"RECOVERY LOG, MTF MU-13          (notes: Dr. Cordelia Argent)

First approach: abandoned. Everything on our belts went through the windscreen.

Second approach: screens. It can't move what it can't see. It can, however, move the screens.

Third approach: I would like it noted that I was laughed at.

It picks up one toy after another, runs about with it, throws it down, goes on to the next. It does not want to hurt anybody. It is bored. It's a hamster. Give it a wheel.

Result: contained at 0412. It has been running ever since. It seems happy.

(The men call this one 'tranqing the hamster'. No tranquilizer was used at any point.)";
}
