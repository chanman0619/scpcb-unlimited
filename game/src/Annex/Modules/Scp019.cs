using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-019 "The Monster Pot" (Sophia Light). An HCZ concrete cell, the vase on a grate over the
/// incinerator, a cold-room readout; the observation room behind plate glass holds the incinerator
/// button and the cooling panel. The breach knocked the cooling out: every few minutes a pack of
/// SCP-019-2 climbs out of the vase - small, fast, fragile, chattering in garbled Greek - and goes
/// for anyone near (a bullet kills one; some are half transparent until seen through night vision;
/// they die on their own after a few minutes). The incinerator burns the cell clean and stops the
/// waves for 30 minutes (later batches stand the fire better). Restoring the cooling slows the
/// waves. Dropping anything into the vase brings them out at once.
/// </summary>
public sealed partial class Scp019 : AnnexModule
{
    public override string Number => "019";
    public override string ObjectClass => "Keter";
    public override string Title => "The Monster Pot";
    public override string Zone => "HCZ";
    public override float Width => 12f;
    public override float Depth => 12f;
    public override int EntranceKey => 4; // Keter, Level 4

    const float H = 4.2f;
    const float Wall = 5f;     // observation z 0..5, cell beyond
    static readonly Vector3 VaseAt = new(0, 0.12f, 8.6f);
    const float DoorX = 4f;

    /// <summary>One SCP-019-2: a body the gun can hit (layer 8).</summary>
    sealed partial class Critter : StaticBody3D, IShootable
    {
        public Scp019 Owner = null!;
        public Vector3 P, Vel;
        public float Life, BiteCd, Hp = 1, Hop, Voice;
        public bool Ghost, Dead;
        public StandardMaterial3D Mat = null!, Bone = null!;
        public readonly List<Node3D> Legs = new();
        public readonly List<float> LegPhase = new();
        public bool Out;          // loose in the facility (G is then its global position)
        public Vector3 G;
        public readonly AnnexWorld.Walker Walk = new() { Door = Works };
        public float Astray, DoorT, Slot;   // the bearing it takes around its prey, so the pack surrounds rather than piles
        public void Shot(float dmg) { if (!Dead) Owner.Kill(this, "shot"); }
    }
    readonly List<Critter> _critters = new();
    System.Func<AnnexWorld.Prey, bool>? _about;
    /// <summary>They jump at the button of an ordinary door, one that isn't locked and wants no card or code.</summary>
    static bool Works(DoorNode d) => d.Open || !d.Locked && d.Data.KeyCard == 0 && d.Data.Code == "" && d.IsElevatorDoor == 0;
    Vector3? _packGoal; float _packT, _logT; int _packs, _doors;   // where the ones outside are off to when there's no one to chase
    DoorNode _cellDoor = null!;
    float _waveT = -1, _calm, _fire = -1, _temp = -4, _biteFlash, _bitT;
    int _batch;
    bool _cooling;
    Label3D _tempReadout = null!, _coolReadout = null!;
    OmniLight3D _fireLight = null!;
    CpuParticles3D _flames = null!, _soot = null!;

    public override float? PhotoFov => 45;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.2f, 0, 3.8f), VaseAt + new Vector3(0, 0.55f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, wall,
            new AnnexKit.Hole(hw - 2.2f, 4.4f, 1.0f, 2.3f, true),
            new AnnexKit.Hole(hw + DoorX - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _cellDoor = Door(new Vector3(DoorX, 0, Wall), 0, keycard: 4);
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(1f, 0.97f, 0.92f), 1.3f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 8.6f), new Color(0.85f, 0.92f, 1f), 1.4f, 9);
        Kit.Light(new Vector3(-3.5f, H - 0.15f, 10.5f), new Color(0.85f, 0.92f, 1f), 0.8f, 7);

        // the pit: a grate over the burners, the vase on it
        var grate = AnnexMesh.Tex("grate.png", 1.2f, 0.6f, 0.7f);
        Kit.Box(new Vector3(0, 0.06f, VaseAt.Z), new Vector3(3.0f, 0.12f, 3.0f), grate, 1f, true);
        var steel = AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.7f);
        foreach (float sx in new[] { -1f, 1f })
        {
            Kit.Box(new Vector3(sx * 1.55f, 0.07f, VaseAt.Z), new Vector3(0.1f, 0.14f, 3.2f), steel, 1f, false);
            Kit.Box(new Vector3(0, 0.072f, VaseAt.Z + sx * 1.55f), new Vector3(3.0f, 0.144f, 0.1f), steel, 1f, false);
        }
        BuildVase();
        Click(VaseAt + new Vector3(0, 0.5f, 0), 1.6f, () => Say(_waveT >= 0 && _calm <= 0 ? "A tall clay vase, sealed with a lid. Something inside is scratching." : "A tall clay vase on the grate. It's quiet - for now.", 4));
        // the burners under the grate, and their fire
        _fireLight = new OmniLight3D { Position = VaseAt + new Vector3(0, 0.4f, 0), LightColor = new Color(1f, 0.5f, 0.15f), LightEnergy = 0, OmniRange = 9 };
        Root.AddChild(_fireLight);
        // the burners' fire: flames boiling up through the whole grate, soot rolling under the ceiling
        (_flames, _soot) = AnnexFx.Fire(Root, VaseAt with { Y = 0.1f }, new Vector3(1.4f, 0.05f, 1.4f), 700, 2.8f); // up through the grate
        _tempReadout = Kit.Readout(new Vector3(-4.2f, 2.6f, Wall + WallT / 2 + 0.02f), 0, 1.0f, 0.3f, new Color(0.4f, 0.8f, 1f), 40);
        Kit.Plate("SCP-019\nMONSTER POT", new Vector3(-4.2f, 3.1f, Wall + WallT / 2 + 0.004f), 0, 0.5f, AnnexPlates.Style.Black);

        // the observation room: incinerator button, cooling panel, readouts
        Model("console", new Vector3(-1.2f, 0, Wall - 0.75f), 0, true);
        _scr = ConsoleScreen(new Vector3(-1.2f, 0, Wall - 0.75f), 0, "CELL 019", () => $"TEMP     {_temp:0} C\nCOOLING  {(_cooling ? "ON" : "FAULT")}\nBURNERS  {(_fire >= 0 ? "FIRING" : "READY")}");
        var btnAt = new Vector3(-0.7f, 1.02f, Wall - 0.85f);
        Kit.Box(btnAt + new Vector3(0, -0.02f, 0), new Vector3(0.22f, 0.04f, 0.22f), AnnexMesh.Tex("hazard.png", 1f, 0.8f), 1f, false);
        Kit.Cylinder(btnAt + new Vector3(0, 0.02f, 0), 0.07f, 0.05f, AnnexKit.Flat(new Color(0.85f, 0.15f, 0.05f), false, 0.3f), false);
        Click(btnAt, 1.3f, Incinerate, () => _fire < 0);
        Kit.Plate("INCINERATOR", new Vector3(-0.7f, 2.45f, Wall - WallT / 2 - 0.004f), 180, 0.45f, AnnexPlates.Style.Danger);
        var panelAt = new Vector3(hw - 0.06f, 1.4f, 2.6f);
        _coolBox = Model("breakerbox", panelAt + new Vector3(-0.065f, 0, 0), 90);   // panel toward the room, back on the wall
        Click(panelAt, 1.4f, ToggleCooling);
        _coolReadout = Kit.Readout(panelAt + new Vector3(-0.06f, 0.55f, 0), -90, 0.8f, 0.25f, new Color(1f, 0.4f, 0.3f), 36);
        Kit.Plate("CELL COOLING", panelAt + new Vector3(-0.06f, 0.85f, 0), -90, 0.45f, AnnexPlates.Style.Steel);
        // the papers, on a shelf on the wall beside the console (on its sloped top they sank into it, or fell off)
        var shelfAt = new Vector3(-2.66f, 0.95f, Wall - WallT / 2 - 0.17f); var shelfMat = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.45f), 0.6f, 0.4f);
        Kit.Box(shelfAt, new Vector3(0.84f, 0.03f, 0.34f), shelfMat, 1f, true); foreach (int s in new[] { -1, 1 }) Kit.Box(shelfAt + new Vector3(s * 0.34f, -0.065f, 0.04f), new Vector3(0.02f, 0.1f, 0.26f), shelfMat, 1f, false);
        Turn(Doc("Document SCP-019", DocText, shelfAt + new Vector3(0.21f, 0.035f, 0)), 176);
        Turn(Doc("Recovered Inscription", Inscription, shelfAt + new Vector3(-0.21f, 0.035f, 0)), 187);
        Kit.Plate("DO NOT ENTER\nDURING ACTIVITY", new Vector3(DoorX + 1.5f, 1.6f, Wall - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Danger); // clear of the reader (door x - 1.2)
        UpdateCooling();
    }

    void BuildVase()
    {
        var clay = AnnexMesh.Solid(new Color(0.72f, 0.44f, 0.27f), 0.85f);
        var prof = new[] { new Vector2(0.14f, 0), new Vector2(0.2f, 0.08f), new Vector2(0.3f, 0.35f), new Vector2(0.32f, 0.6f), new Vector2(0.24f, 0.85f), new Vector2(0.13f, 1.0f), new Vector2(0.11f, 1.12f), new Vector2(0.16f, 1.18f), new Vector2(0.001f, 1.2f) };
        // SCP-019 is solid: you can't walk through the vase (its lathe shape is its collider)
        var vase = new Node3D { Name = "Vase", Position = VaseAt };
        Root.AddChild(vase);
        AnnexMesh.Inst(AnnexMesh.Lathe(prof, 24), clay, vase, Vector3.Zero);
        AnnexMesh.Collide(vase);
        // a black band of figures round the belly
        var band = AnnexMesh.Solid(new Color(0.08f, 0.06f, 0.05f), 0.85f);
        AnnexMesh.Cyl(Root, VaseAt + new Vector3(0, 0.55f, 0), 0.3225f, 0.12f, band, null, 24);
        AnnexMesh.Cyl(Root, VaseAt + new Vector3(0, 1.205f, 0), 0.17f, 0.03f, AnnexMesh.Solid(new Color(0.45f, 0.3f, 0.2f), 0.9f), null, 18); // the lid
    }

    // ---------------------------------------------------------------- SCP-019-2

    void Wave(int count)
    {
        _batch++;
        Sound("SFX\\SCP\\1499\\Triggered.ogg", VaseAt + Vector3.Up, 12, 0.6f);
        for (int i = 0; i < count; i++) Spawn();
        if (PlayerInside) Say(_batch == 1 ? "The vase's lid rattles - and things begin climbing out of it." : "Scratching from the vase. More of them are coming out.", 4);
    }

    void Spawn()
    {
        var c = new Critter { Owner = this, Name = $"Scp019-2_{Engine.GetPhysicsFrames()}_{GD.Randi() % 100000}", CollisionLayer = 8, CollisionMask = 0 };
        c.P = VaseAt + new Vector3(Rnd(-0.15f, 0.15f), 1.15f, Rnd(-0.15f, 0.15f));
        c.Vel = new Vector3(Rnd(-2, 2), 2.5f, Rnd(-2, 2));
        c.Life = 70 * Rnd(150, 240);
        c.Ghost = Rand(0, 3) == 0;
        c.Hp = _batch >= 3 ? 2 : 1;
        c.Slot = Rnd(0, Mathf.Tau);
        c.Mat = new StandardMaterial3D { AlbedoTexture = AnnexMesh.Tex("skin.png", 1f, 0.8f).AlbedoTexture, AlbedoColor = new Color(0.75f, 0.62f, 0.58f, c.Ghost ? 0.3f : 1f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.7f };
        c.Bone = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.8f, 0.66f, c.Mat.AlbedoColor.A), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.5f };
        BuildBody(c);
        c.Position = c.P;
        Root.AddChild(c); Sent(c);   // (joined players: they were never told of it; 2026-12-24)
        _critters.Add(c);
        NpcHuman.AddThreat(c, true, c, () => !c.Dead).Label = "019-2";
    }

    /// <summary>No two SCP-019-2 alike: a lean, hunched, hairless thing on two or three pairs of
    /// jointed legs, a long skull with a lipless jaw of teeth, a ridge of spines, a whip tail. Size,
    /// proportions and leg count vary per instance. Forward is -Z.</summary>
    void BuildBody(Critter c)
    {
        float k = Rnd(0.8f, 1.35f), len = Rnd(0.9f, 1.25f);
        c.Scale = Vector3.One * k;
        c.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.2f }, Position = new Vector3(0, 0.18f, 0) });
        MeshInstance3D Part(Mesh m, Material mat, Vector3 at, Vector3 rot = default, Vector3? scale = null, Node3D? parent = null)
        {
            var mi = new MeshInstance3D { Mesh = m, MaterialOverride = mat, Position = at, RotationDegrees = rot, Scale = scale ?? Vector3.One };
            (parent ?? c).AddChild(mi);
            return mi;
        }
        Mesh Ball(float r) => new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 12, Rings = 6 };
        Mesh Rod(float r0, float r1, float h) => new CylinderMesh { TopRadius = r0, BottomRadius = r1, Height = h, RadialSegments = 6, Rings = 1 };
        // spine: haunch -> ribcage -> shoulders, arched
        float hy = 0.22f;
        Part(Ball(0.1f), c.Mat, new Vector3(0, hy, 0.12f * len), default, new Vector3(1.05f, 0.85f, 1.2f));
        Part(Ball(0.115f), c.Mat, new Vector3(0, hy + 0.04f, -0.02f * len), default, new Vector3(1f, 0.9f, 1.3f));
        Part(Ball(0.095f), c.Mat, new Vector3(0, hy + 0.06f, -0.15f * len), default, new Vector3(1.15f, 0.85f, 1.1f));
        // neck and head
        var head = new Node3D { Name = "Head", Position = new Vector3(0, hy + 0.1f, -0.25f * len) };
        c.AddChild(head);
        Part(Rod(0.035f, 0.05f, 0.14f), c.Mat, new Vector3(0, hy + 0.07f, -0.2f * len), new Vector3(-60, 0, 0));
        Part(Ball(0.07f), c.Mat, new Vector3(0, 0.01f, 0), default, new Vector3(1f, 0.8f, 1.6f), head);       // skull
        Part(Ball(0.05f), c.Mat, new Vector3(0, -0.035f, -0.07f), new Vector3(12, 0, 0), new Vector3(0.9f, 0.45f, 1.6f), head); // jaw, hanging open
        Part(new BoxMesh { Size = new Vector3(0.07f, 0.012f, 0.09f) }, AnnexKit.Flat(new Color(0.25f, 0.05f, 0.05f)), new Vector3(0, -0.02f, -0.07f), new Vector3(6, 0, 0), null, head); // mouth
        for (int t = 0; t < 7; t++)
        {
            float u = t / 6f - 0.5f;
            Part(Rod(0.0f, 0.006f, 0.03f), c.Bone, new Vector3(u * 0.07f, -0.008f, -0.1f + Mathf.Abs(u) * 0.06f), new Vector3(180, 0, 0), null, head); // upper teeth
            Part(Rod(0.0f, 0.005f, 0.024f), c.Bone, new Vector3(u * 0.06f, -0.036f, -0.11f + Mathf.Abs(u) * 0.06f), default, null, head);           // lower
        }
        var eye = AnnexKit.Flat(new Color(1f, 0.8f, 0.25f), true);
        int eyes = Rand(0, 3) == 0 ? 3 : 2; // some have a third
        for (int e = 0; e < eyes; e++)
        {
            float ex = eyes == 3 && e == 2 ? 0 : (e == 0 ? -1 : 1) * 0.038f;
            Part(Ball(0.014f), eye, new Vector3(ex, eyes == 3 && e == 2 ? 0.05f : 0.03f, -0.085f), default, null, head);
        }
        // spines down the back
        int spines = Rand(4, 7);
        for (int q = 0; q < spines; q++)
            Part(Rod(0f, 0.014f, Rnd(0.05f, 0.09f)), c.Bone, new Vector3(0, hy + 0.14f - q * 0.01f, (-0.12f + q * 0.26f / spines) * len), new Vector3(20, 0, 0));
        // tail: tapering segments curling up
        Vector3 tp = new(0, hy, 0.22f * len);
        float pitch = 70;
        for (int q = 0; q < 4; q++)
        {
            float l = 0.1f - q * 0.012f;
            var rad = Mathf.DegToRad(pitch);
            var d = new Vector3(0, Mathf.Cos(rad), Mathf.Sin(rad)) * l;
            Part(Rod(0.02f - q * 0.004f, 0.024f - q * 0.004f, l), c.Mat, tp + d / 2, new Vector3(pitch, 0, 0));
            tp += d; pitch -= 18;
        }
        // legs: hip pivot (swings while running) -> thigh out and down -> shin back to the floor, claws
        int pairs = Rand(0, 2) == 0 ? 3 : 2;
        for (int g = 0; g < pairs; g++)
        {
            float z = (pairs == 2 ? (g == 0 ? -0.13f : 0.12f) : -0.14f + g * 0.13f) * len;
            foreach (float sx in new[] { -1f, 1f })
            {
                var hip = new Node3D { Position = new Vector3(sx * 0.08f, hy, z) };
                c.AddChild(hip);
                c.Legs.Add(hip);
                c.LegPhase.Add((g + (sx > 0 ? 1 : 0)) % 2 * Mathf.Pi);
                // thigh: up and out to a knee above the body line, like a crouching insect
                Part(Rod(0.012f, 0.02f, 0.14f), c.Mat, new Vector3(sx * 0.06f, 0.04f, 0), new Vector3(0, 0, -sx * 55), null, hip);
                // shin: knee down to the floor
                Part(Rod(0.007f, 0.013f, 0.27f), c.Mat, new Vector3(sx * 0.14f, -0.05f, 0), new Vector3(0, 0, sx * 18), null, hip);
                Part(Rod(0f, 0.008f, 0.04f), c.Bone, new Vector3(sx * 0.17f, -0.2f, -0.015f), new Vector3(-70, 0, 0), null, hip); // claw
            }
        }
    }

    void Kill(Critter c, string how)
    {
        if (c.Dead) return;
        if (how == "fire" && c.Hp > 1 && Rand(0, 1) == 0) { c.Hp--; return; } // later batches stand the fire better
        c.Dead = true;
        c.RotationDegrees = new Vector3(0, 0, 160);
        c.CollisionLayer = 0;
        if (how == "fire") c.Mat.AlbedoColor = new Color(0.06f, 0.05f, 0.04f, 1f);
        Sound($"SFX\\SCP\\1499\\Idle{Rand(1, 4)}.ogg", c.P, 5, 0.3f).Player?.Set("pitch_scale", 1.8f);
        var t = Root.GetTree().CreateTimer(20);
        t.Timeout += () => { if (GodotObject.IsInstanceValid(c)) c.QueueFree(); };
    }

    bool InCell(Vector3 p) => p.Z > Wall + WallT / 2;

    void MoveCritter(Critter c, float ft)
    {
        float dt = ft / 70f;
        c.Life -= ft;
        if (c.Life <= 0) { Kill(c, "age"); return; }
        // the nearest living thing, the player or anyone else (map-wide, user request 2026-12-09)
        var prey = AnnexWorld.Nearest(A, c.Out ? c.G : W(c.P), 30, _about ??= AnnexWorld.OutAndAbout(this));
        if (c.Out) { MoveOutside(c, prey, ft); return; }
        Vector3? preyL = null;
        if (prey is { } pr0 && InsideLocal(L(pr0.At)) is var inside && inside) preyL = L(pr0.At);
        // prey outside and the way out open: make for the front door (through the cell door if need be)
        // (or no one near at all: they don't sit in an open cell; user 2026-12-27: "does not path once breached")
        bool leaving = preyL == null && AnnexWorld.FrontOpen(this);
        var me = preyL ?? (leaving ? AnnexWorld.DoorInside : c.P);
        var to = new Vector3(me.X - c.P.X, 0, me.Z - c.P.Z);
        // they may only leave the cell by the door, and only while it's open
        bool canChase = (preyL != null || leaving) && (InCell(me) == InCell(c.P) || _cellDoor.Open);
        // each goes for its own side of the prey (a ring that closes in), not the same point
        var ring = preyL == null ? me : me + new Vector3(Mathf.Sin(c.Slot), 0, Mathf.Cos(c.Slot)) * Mathf.Clamp(to.Length() * 0.5f, 0.45f, 1.5f);
        Vector3 goal = canChase ? (InCell(me) != InCell(c.P) ? new Vector3(DoorX, 0, Wall) : ring) : c.P + new Vector3(Mathf.Sin(c.Life * 0.02f), 0, Mathf.Cos(c.Life * 0.017f));
        var dir = new Vector3(goal.X - c.P.X, 0, goal.Z - c.P.Z);
        if (dir.Length() > 0.05f) dir = dir.Normalized();
        // and they keep apart: push off any packmate closer than a body length
        var push = Vector3.Zero;
        foreach (var o in _critters)
        {
            if (o == c || o.Dead || o.Out || !GodotObject.IsInstanceValid(o)) continue;
            var d = new Vector3(c.P.X - o.P.X, 0, c.P.Z - o.P.Z);
            float dl = d.Length(), min = 0.3f * (c.Scale.X + o.Scale.X) + 0.05f;
            if (dl >= min) continue;
            if (dl < 0.001f) d = new Vector3(Mathf.Sin(c.Slot), 0, Mathf.Cos(c.Slot)); else d /= dl;
            push += d * (min - dl) / min;
        }
        if (push != Vector3.Zero) dir = (dir + push * 2.5f).Normalized();
        float speed = canChase ? 3.2f : 0.8f;
        c.Vel.X = Mathf.Lerp(c.Vel.X, dir.X * speed, 0.1f);
        c.Vel.Z = Mathf.Lerp(c.Vel.Z, dir.Z * speed, 0.1f);
        c.Vel.Y -= 9.8f * dt;
        var p = c.P + c.Vel * dt;
        float floor = Mathf.Abs(p.X) < 1.6f && Mathf.Abs(p.Z - VaseAt.Z) < 1.6f ? 0.12f : 0;
        if (p.Y < floor) { p.Y = floor; c.Vel.Y = canChase && Rand(0, 25) == 0 ? 2.2f : 0; }
        float hw = Width / 2 - 0.25f;
        p.X = Mathf.Clamp(p.X, -hw, hw);
        p.Z = Mathf.Clamp(p.Z, WallT + 0.25f, Depth - 0.25f);
        // the partition: through the door gap only, while open
        bool crossing = InCell(c.P) != (p.Z > Wall);
        if (crossing && !(_cellDoor.Open && Mathf.Abs(p.X - DoorX) < 0.6f)) p.Z = c.P.Z;
        if (!InCell(c.P) && p.Z > Wall - WallT / 2 - 0.25f && !(_cellDoor.Open && Mathf.Abs(p.X - DoorX) < 0.6f)) p.Z = Wall - WallT / 2 - 0.25f;
        if (InCell(c.P) && p.Z < Wall + WallT / 2 + 0.25f && !(_cellDoor.Open && Mathf.Abs(p.X - DoorX) < 0.6f)) p.Z = Wall + WallT / 2 + 0.25f;
        // never inside one another, even mid-jump: the same push applied straight to the position
        foreach (var o in _critters)
        {
            if (o == c || o.Dead || o.Out || !GodotObject.IsInstanceValid(o)) continue;
            var d = new Vector3(p.X - o.P.X, 0, p.Z - o.P.Z);
            float dl = d.Length(), min = 0.28f * (c.Scale.X + o.Scale.X);
            if (dl < min && Mathf.Abs(p.Y - o.P.Y) < 0.4f) p += (dl < 0.001f ? new Vector3(Mathf.Sin(c.Slot), 0, Mathf.Cos(c.Slot)) : d / dl) * (min - dl) * 0.5f;
        }
        c.P = p;
        c.Position = p + new Vector3(0, 0.02f * Mathf.Abs(Mathf.Sin(c.Life * 0.5f)), 0);
        Animate(c, new Vector2(c.Vel.X, c.Vel.Z).Length(), ft);
        if (to.Length() > 0.1f && canChase) c.Rotation = new Vector3(0, Mathf.Atan2(-dir.X, -dir.Z), 0);
        // out through the front door after prey beyond it
        if (leaving && new Vector2(c.P.X - AnnexWorld.DoorInside.X, c.P.Z - AnnexWorld.DoorInside.Z).Length() < 0.7f)
        {
            c.Out = true;
            c.G = W(AnnexWorld.DoorOutside);
            c.G.Y = AnnexWorld.Floor(A, c.G);
            if (PopLog) GD.Print($"[019] an instance left the cell after {(prey is { } pw ? pw.Npc?.Name ?? "the player" : "no one")}");
        }
        // bites
        c.BiteCd -= ft;
        if (preyL != null && canChase && to.Length() < 0.65f && c.BiteCd <= 0) Bite(c, prey!.Value);
    }

    static readonly bool PopLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;

    /// <summary>Loose in the facility: after the nearest living thing along the corridors (open doors
    /// only), back into the cell if that's where the prey went.</summary>
    void MoveOutside(Critter c, AnnexWorld.Prey? prey, float ft)
    {
        if (c.Held) return;   // (its event room has it)
        float dt = ft / 70f;
        var from = c.G;
        if (c.Walk.NoWay && prey != null && c.Astray <= 0) c.Astray = 70 * 8;   // a shut door between them: on with the pack, and another look later
        if (prey is { } pr && (c.Astray -= ft) <= 0)
        {
            var toP = new Vector3(pr.At.X - c.G.X, 0, pr.At.Z - c.G.Z);
            var ring = pr.At + new Vector3(Mathf.Sin(c.Slot), 0, Mathf.Cos(c.Slot)) * Mathf.Clamp(toP.Length() * 0.5f, 0.45f, 1.5f);
            c.G = c.Walk.Advance(A, c.G, ring, 3.2f * dt, ft);
            c.BiteCd -= ft;
            if (toP.Length() < 0.65f && c.BiteCd <= 0) Bite(c, pr);
        }
        else
        {
            // nobody about, or no way to them: the pack scurries on along the corridors together
            if (_packGoal is not { } pg || (_packT -= ft) <= 0 || new Vector2(pg.X - c.G.X, pg.Z - c.G.Z).Length() < 1.5f)
            { _packGoal = AnnexWorld.Somewhere(A, c.G, c.Walk.Door); _packT = 70 * 25 * 6; _packs++; }
            if (_packGoal is { } go && !(c.Walk.NoWay && c.Walk.Path.Count <= 1))
                c.G = c.Walk.Advance(A, c.G, go, 1.9f * dt * (0.85f + 0.3f * c.Slot / Mathf.Tau), ft);
            else
            {
                if (c.Walk.NoWay && Rand(0, 200) == 0) { c.Walk.NoWay = false; c.Walk.Path.Clear(); _packGoal = null; }
                c.G = AnnexWorld.Step(A, c.G, c.G + new Vector3(Mathf.Sin(c.Life * 0.013f + c.Slot), 0, Mathf.Cos(c.Life * 0.011f + c.Slot)), 0.8f * dt);
            }
        }
        if ((c.DoorT -= ft) <= 0)
        {
            c.DoorT = 20;
            foreach (var d in AnnexAble.NearDoors(A, c.G, 1.4f)) if (!d.Open && Works(d) && d.GlobalPosition.DistanceTo(c.G) < 1.4f) { d.Open = true; _doors++; Sfx.Play3D(d, "SFX\\Door\\DoorOpenFast.ogg", 14, 1); }
        }
        // keep apart from the others out here too
        foreach (var o in _critters)
        {
            if (o == c || o.Dead || !o.Out || !GodotObject.IsInstanceValid(o)) continue;
            var d = new Vector3(c.G.X - o.G.X, 0, c.G.Z - o.G.Z);
            float dl = d.Length(), min = 0.28f * (c.Scale.X + o.Scale.X);
            if (dl < min) c.G += (dl < 0.001f ? new Vector3(Mathf.Sin(c.Slot), 0, Mathf.Cos(c.Slot)) : d / dl) * (min - dl) * 0.5f;
        }
        var mv = c.G - from;
        float sp = new Vector2(mv.X, mv.Z).Length() / Mathf.Max(dt, 0.0001f);
        c.GlobalPosition = c.G + new Vector3(0, 0.02f * Mathf.Abs(Mathf.Sin(c.Life * 0.5f)), 0);
        if (sp > 0.05f) c.GlobalRotation = new Vector3(0, Mathf.Atan2(-mv.X, -mv.Z), 0);
        Animate(c, sp, ft);
        // wandered back in through the front door
        var l = L(c.G);
        if (InsideLocal(l) && l.Z > 0.4f) { c.Out = false; c.P = l with { Y = 0 }; c.Vel = Vector3.Zero; c.Walk.Path.Clear(); }
    }

    void Animate(Critter c, float speed, float ft)
    {
        // scuttle: legs swing in alternating pairs, faster with speed
        for (int l = 0; l < c.Legs.Count; l++)
            c.Legs[l].RotationDegrees = new Vector3(Mathf.Sin(c.Life * 0.45f + c.LegPhase[l]) * Mathf.Min(speed * 12, 32), 0, 0);
        // night vision shows the half-there ones plainly
        c.Mat.AlbedoColor = c.Mat.AlbedoColor with { A = c.Ghost && Player.WearingNightVision == 0 ? 0.3f : 1f };
        c.Bone.AlbedoColor = c.Bone.AlbedoColor with { A = c.Mat.AlbedoColor.A };
        // chatter
        if ((c.Voice -= ft) <= 0)
        {
            c.Voice = 70 * Rnd(4, 10);
            var s = Sfx.Play3D(c, $"SFX\\SCP\\1499\\Idle{Rand(1, 4)}.ogg", 6, 0.35f);
            if (s != null) s.PitchScale = Rnd(1.6f, 2.1f);
        }
    }

    void Bite(Critter c, AnnexWorld.Prey pr)
    {
        c.BiteCd = 70 * 0.9f;
        if (pr.Npc is { } h)
        {
            h.Hurt(9);
            Sfx.Play3D(h, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 8, 0.7f);
            if (h.IsDead && PopLog) GD.Print($"[019] {h.Name} was killed by SCP-019-2");
            return;
        }
        if (Player.KillTimer < 0) return;
        Player.HurtBy(DeathKind.Swarm, c.Out ? c.G : W(c.P)).Injuries += 0.09f;
        Player.Bloodloss += 1.5f;
        Player.CameraShake = Mathf.Max(Player.CameraShake, 3);
        Sfx.Play2D(Root, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 0.8f);
        _bitT = 70 * 20;
        if (_biteFlash <= 0) Say("Something small and fast sinks its teeth into your leg!", 3);
        _biteFlash = 70 * 6;
    }

    // ---------------------------------------------------------------- the controls

    Screen _scr = null!;
    void Incinerate()
    {
        _scr.Did("INCINERATOR FIRED", true);
        _fire = 0;
        Sound("SFX\\General\\Hiss.ogg", VaseAt, 14, 1f);
        Sfx.Play2D(Root, "SFX\\Interact\\Button.ogg");
        Say("You slam the button. With a roar, flame boils up through the grate and fills the cell.", 5);
    }

    void ToggleCooling()
    {
        _cooling = !_cooling; _scr.Did(_cooling ? "COOLING RESET" : "COOLING CUT", !_cooling);
        Sfx.Play2D(Root, "SFX\\Interact\\LeverFlip.ogg");
        Say(_cooling ? "You reset the cooling breakers. Compressors thud into life somewhere above the cell." : "You cut the cell cooling.", 4);
        UpdateCooling();
    }

    void UpdateCooling() { _coolReadout.Text = _cooling ? "COOLING: ON" : "COOLING: FAULT"; AnnexEquip.SetBreaker(_coolBox, _cooling); }
    Node3D _coolBox = null!;

    public override System.Collections.Generic.IEnumerable<Vector3>? CoastBodies => System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(_critters, c => GodotObject.IsInstanceValid(c)), c => c.GlobalPosition);   // think-rate LOD: checked to run on elapsed time

    public override void Tick(float ft)
    {
        if (PopLog && (_logT -= ft) <= 0) { _logT = 70 * 4; var o = _critters.Where(c => !c.Dead && c.Out && GodotObject.IsInstanceValid(c)).ToList(); GD.Print($"[019] {_critters.Count(c => !c.Dead)} alive, {o.Count} out, goals {_packs}, doors {_doors}, no way {o.Count(c => c.Walk.NoWay)}: {string.Join(" ", o.Take(3).Select(c => $"{L(c.G):0.0}->{(_packGoal is { } pq ? L(pq).ToString("0") : "-")} path {string.Join(" ", c.Walk.Path.Take(4).Select(q => L(q).ToString("0.0")))}"))}"); }
        bool inside = PlayerInside;
        if (inside && _waveT < 0) _waveT = 70 * 25; // the first pack not long after you arrive
        // the cell temperature: swinging wildly with the cooling out, steady with it on
        float want = _cooling ? -4 : 6 + 9 * Mathf.Sin(Time.GetTicksMsec() / 9000f);
        _temp = Mathf.Lerp(_temp, _fire >= 0 ? 420 : want, _fire >= 0 ? 0.02f : 0.005f);
        _tempReadout.Text = $"CELL {_temp:0} C";
        if (_calm > 0) _calm -= ft;
        else if (_waveT > 0 && (_waveT -= ft) <= 0)
        {
            _waveT = 70 * Rnd(120, 200) * (_cooling ? 2.5f : 1);
            if (_critters.Count(c => !c.Dead) < 14) Wave(Rand(4, 7));
        }
        // the incinerator
        if (_fire >= 0)
        {
            _fire += ft;
            bool burning = _fire < 70 * 6;
            // only on a change: setting Emitting again restarts the emitter, and every particle is
            // reborn each tick (they never rose or turned from their first colour)
            if (_flames.Emitting != burning) _flames.Emitting = burning;
            if (_soot.Emitting != _fire < 70 * 7) _soot.Emitting = _fire < 70 * 7;
            _fireLight.LightEnergy = burning ? 3f + Mathf.Sin(_fire * 0.4f) : Mathf.Max(0, _fireLight.LightEnergy - 0.05f * ft);
            if (burning)
            {
                foreach (var c in _critters.Where(c => !c.Dead && InCell(c.P)).ToList()) if (Rand(0, 20) == 0) Kill(c, "fire");
                if (inside && InCell(PlayerLocal) && Player.KillTimer >= 0)
                    Player.KillAs(DeathKind.Burn, null, "Subject D-9341 was in the SCP-019 cell when the incinerator was fired. Remains recovered from the grate with those of several SCP-019-2 instances.");
            }
            else if (_fire > 70 * 8)
            {
                _fire = -1;
                _calm = 70 * 60 * 30; // half an hour of quiet, then it starts again
                _waveT = 70 * 60;
                if (inside) Say("The flames die back. The cell is black with soot, and the vase is silent.", 5);
            }
        }
        foreach (var c in _critters.ToList())
        {
            if (!GodotObject.IsInstanceValid(c)) { _critters.Remove(c); continue; }
            if (!c.Dead && Scp032.Wards(c.Out ? c.G : W(c.P))) { Kill(c, "032"); continue; } // SCP-032: they collapse near her
            if (!c.Dead) MoveCritter(c, ft);
        }
        if (_biteFlash > 0) _biteFlash -= ft;
        // bleeding out after their bites: say what did it
        if (_bitT > 0 && Player.KillTimer >= 0)
        {
            _bitT -= ft;
            const string msg = "Subject D-9341 found dead near the SCP-019 containment cell, covered in small bite wounds. Several SCP-019-2 instances were feeding on the body when the recovery team arrived.";
            if (_bitT > 0 && Player.DeathMsg == "") Player.DeathMsg = msg;
            else if (_bitT <= 0 && Player.DeathMsg == msg) Player.DeathMsg = "";
        }
    }

    public override bool HeldClick(ItemNode held)
    {
        if (!PlayerInside || DistTo(VaseAt + Vector3.Up) > 1.6f) return false;
        Inv.RemoveItem(held);
        Say($"You drop the {held.Data.Name} into the vase. For a moment, nothing. Then a furious scrabbling from inside.", 5);
        _calm = 0;
        Wave(Rand(8, 11));
        return true;
    }

    /// <summary>Chaos difficulty (and SCP-090 / --stress): out now.</summary>
    public override bool CanBreach => _waveT < 0 || _waveT > 70 * 5;
    public override bool ForceBreach() { if (!CanBreach) return false; _waveT = 1; _cellDoor.Open = true; if (Entrance != null) Entrance.Open = true; return true; }   // (both doors forced: shut in, they got nowhere)
    public override string Describe() => $"019-2 alive {_critters.Count(c => !c.Dead)} batch {_batch} next {(_calm > 0 ? "calm " + _calm / 70 : _waveT / 70):0}s temp {_temp:0} cooling {_cooling}{(_fire >= 0 ? " FIRE" : "")}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "wave": Wave(5); break;
            case "fire": Wave(5); Incinerate(); break;
            case "breach": ForceBreach(); break;
            case "opendoor": Wave(5); _cellDoor.Locked = false; _cellDoor.Open = true; break;
            case "loose": Wave(6); _cellDoor.Locked = false; _cellDoor.Open = true; if (Entrance != null) { Entrance.Locked = false; Entrance.Open = true; } break;
        }
    }

    const string DocText = @"Item #: SCP-019

Object Class: Keter

Special Containment Procedures: SCP-019 is kept in a 3 m x 3 m x 4 m concrete cell held at -4 C, on a grate over an incinerator. Every SCP-019-2 that emerges is to be burned. The cell is to be incinerated at the first sign of activity; observation is from behind the plate glass only.

Description: SCP-019 is a large earthenware vase, sealed by a lid that cannot be removed by any means tried. At irregular intervals, creatures (designated SCP-019-2) emerge from it. No two are alike. Most are small and fragile, aggressive and short-lived, and many have been heard speaking a corrupted form of Ancient Greek. Raising the cell temperature makes emergences far more frequent.

After each incineration, emergences stop for some time. Later batches have proven increasingly resistant to fire.

Any object placed inside SCP-019 results in an immediate, large emergence.";

    const string Inscription = @"TRANSLATION OF THE BAND AROUND SCP-019 (partial)

""...and what is shut in is not lessened by the shutting.
Feed it, and it gives back.
Warm it, and it wakes.
Burn what comes, and it sleeps, but it dreams of the fire,
and what it dreams of it learns to bear...""

(Translator's note: the last line is repeated three times, each time in a slightly different hand.)";
}
