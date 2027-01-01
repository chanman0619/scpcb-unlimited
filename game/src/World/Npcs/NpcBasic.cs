using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Shared plumbing for the simpler NPCs: a CB collider pivot (Blitz position, yaw), a model with
/// its own pitch/yaw/offset, AnimateNPC on a skinned model, sight rays and a few helpers.
/// Movement is in Blitz units per tick; MoveForward walks along the collider's yaw.
/// </summary>
public abstract partial class NpcBasic : CharacterBody3D, IShaftUser
{
    public Vector3? ShaftNext => PathStatus == 1 && PathLocation < Path.Length ? Path[PathLocation]?.G3 : null; public bool RidesLifts => false; public void ShaftSwap(Vector3 to) => Shafts.Swap(Path, PathLocation);
    protected NpcBasic() => ScpNodes.Add(this);

    protected const float K = Units.BlitzToMeters, RS = 8f / 2048f;
    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    bool RetargetPlayer => true;
    public Facility Facility = null!;

    public float State, State2, State3, Frame, CurrSpeed, Speed, Angle, PathTimer, LastDist, Reload, DropSpeed;
    public int PathStatus, PathLocation;
    public bool Idle, IsDead;
    public float Yaw;
    protected Node3D Obj = null!;
    protected ModelAnimator? Anim;
    protected float ObjPitch, ObjYaw, ObjYOffset, ObjScale = 1;
    protected bool UseGravity = true;
    /// <summary>CB applies gravity to SCP-1499-1 at any distance.</summary>
    protected bool AlwaysGravity;
    /// <summary>Set by Tick for this tick when the NPC is out of range and doesn't move.</summary>
    protected bool Dormant;
    protected readonly Waypoint?[] Path = new Waypoint?[21];   // Blitz WayPoints[20]: 21 slots
    protected static readonly System.Random Rng = new();
    static readonly System.Collections.Generic.Dictionary<string, Node3D?> Protos = new();
    protected static int Rand(int a, int b) => Rng.Next(System.Math.Min(a, b), System.Math.Max(a, b) + 1);
    protected static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    public Vector3 B { get { var g = GlobalPosition; return new(g.X / K, g.Y / K, -g.Z / K); } }
    protected Vector3 PB => new(Player.GlobalPosition.X / K, Player.GlobalPosition.Y / K + 0.3f, -Player.GlobalPosition.Z / K);
    public void PlaceAt(Vector3 b) { GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K; Velocity = Vector3.Zero; DropSpeed = 0; }

    protected void LoadModel(string cbPath, float scale, float radius = 0.2f, bool collide = true)
    {
        if (collide)
        {
            AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = radius * K } });
            CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        }
        else { CollisionLayer = 0; CollisionMask = 1; AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = radius * K } }); }
        FloorMaxAngle = Mathf.DegToRad(60);
        var abs = GamePaths.Resolve(cbPath);
        // one parsed model per path, duplicated for each NPC (SCP-1499-1 spawns one a tick)
        if (!Protos.TryGetValue(abs, out var proto)) Protos[abs] = proto = ModelBuilder.Instantiate(abs);
        Obj = proto?.Duplicate() as Node3D ?? new Node3D();
        AddChild(Obj);
        ObjScale = scale;
        if (ModelBuilder.GetData(abs) is { } md) Anim = ModelAnimator.For(Obj, md);
    }

    /// <summary>Scale that makes the model <paramref name="width"/> units wide (0.35 / MeshWidth).</summary>
    protected static float WidthScale(Node3D model, float width)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(model, Transform3D.Identity);
        return any ? width / Mathf.Max(box.Size.X, 0.0001f) : 1;
    }

    public void SetFrame(float f) { Frame = f; Anim?.SetFrame(f); Posed(f); }
    /// <summary>After the model is posed (a body laid over it: RisenBody).</summary>
    protected virtual void Posed(float f) { }

    /// <summary>AnimateNPC / Animate2.</summary>
    public void Animate(float start, float quit, float speed, bool loop = true)
    {
        float t;
        if (speed > 0) { t = Mathf.Max(Mathf.Min(Frame + speed, quit), start); if (loop && t >= quit) t = start; }
        else
        {
            if (start < quit) (start, quit) = (quit, start);
            if (loop) { t = Frame + speed; if (t < quit) t = start; else if (t > start) t = quit; }
            else t = Mathf.Max(Mathf.Min(Frame + speed, start), quit);
        }
        SetFrame(t);
    }

    protected static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    protected static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;
    protected static float WrapAngle(float a) => Mathf.Wrap(a, 0, 360);

    protected bool Visible(Vector3 a, Vector3 b) =>
        GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer,
            new Godot.Collections.Array<Rid> { GetRid(), Player.GetRid() }));

    protected bool InView(Vector3 b) => Player.Camera.IsPositionInFrustum(new Vector3(b.X, b.Y, -b.Z) * K);

    /// <summary>Moves along the collider yaw by <paramref name="dist"/> Blitz units this tick (with collision).</summary>
    protected float Move;
    protected void MoveForward(float dist) => Move += dist;

    protected float DeltaYawToPlayer() => Mathf.Abs(Mathf.Wrap(YawTo(B, PB) - Yaw + 180, 0, 360) - 180);

    /// <summary>MeNPCSeesPlayer: 0 no, 1 seen, 2 heard.</summary>
    protected int SeesPlayer(bool disableSoundOnCrouch = false)
    {
        if (Player.Unhunted || Player.Decoyed) return 0;   // SCP-156
        var me = B; var pl = PB;
        if (me.DistanceTo(pl) > 8.0f - Player.CrouchState + Player.PlayerSoundVolume) return 0;
        float dy = DeltaYawToPlayer();
        if (Player.PlayerSoundVolume > 1.0f)
        {
            bool vis = Visible(me, pl);
            if (dy > 60 && vis) return 1;
            if (!vis) return disableSoundOnCrouch && Player.Crouch ? 0 : 2;
        }
        else if (dy > 60) return 0;
        return Visible(me, pl) ? 1 : 0;
    }

    /// <summary>PlayerInReachableRoom.</summary>
    protected bool PlayerReachable()
    {
        var rn = Facility.PlayerRoom?.Template.Name ?? "";
        if (rn is "pocketdimension" or "gatea" or "dimension1499" or "173") return false;
        if (rn == "exit1" && PB.Y > 1040 * RS) return false;
        return true;
    }

    /// <summary>Follows Path one waypoint at a time (opening plain doors); false when it gave up.</summary>
    protected void FollowPath(float speed, float smooth = 20)
    {
        if (PathLocation >= 20 || Path[PathLocation] == null)
        {
            if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; } else PathLocation++;
            return;
        }
        var w = Path[PathLocation]!;
        Yaw = CurveAngle(YawTo(B, w.B), Yaw, smooth);
        CurrSpeed = Units.CurveValue(speed, CurrSpeed, 20);
        MoveForward(CurrSpeed);
        float d2 = B.DistanceTo(w.B);
        if (d2 < 0.6f)
        {
            bool ok = true;
            if (w.Door != null && Facility.DoorFor(w.Door) is { } door && door.IsElevatorDoor == 0)
            {
                if (door.Locked || w.Door.KeyCard > 0 || w.Door.Code != "") ok = false;
                else if (!door.Open) door.Use(null, false);
            }
            if (d2 < 0.2f && ok) PathLocation++;
            else if (d2 < 0.5f && !ok) { PathStatus = 0; PathTimer = 0; }
        }
    }

    /// <summary>TeleportCloser: jump to the free waypoint 1-10 units away (on each axis) that's closest to
    /// the player while still over 16 units from them.</summary>
    protected void TeleportCloser()
    {
        Waypoint? best = null; float bestDist = 0;
        var me = B; var pl = PB;
        foreach (var w in Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All)
        {
            if (w.Door != null) continue;
            float x = Mathf.Abs(w.B.X - me.X), z = Mathf.Abs(w.B.Z - me.Z);
            if (x >= 10 || x <= 1 || z >= 10 || z <= 1) continue;
            float d = pl.DistanceTo(w.B);
            if (d <= 16 - 8 * ScpcbD.Core.Difficulty.Aggressive) continue;
            if (best == null || d < bestDist) { best = w; bestDist = d; }
        }
        if (best != null && (ScpcbD.Core.Difficulty.Aggressive == 1 || (best.B.Y <= 7 && best.B.Y >= -10)))
        {
            PlaceAt(best.B + new Vector3(0, 0.15f, 0));
            PathStatus = 0; PathTimer = 0; PathLocation = 0;
        }
    }

    protected int FindPath(Vector3 target)
    {
        PathLocation = 0;
        return Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(B, target, Path, Visible);
    }

    /// <summary>Per-tick AI; positions are applied after it.</summary>
    protected abstract void Tick();

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.NpcBasic");
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && RetargetPlayer) _pl = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl) ?? _pl;
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("NpcBasic", __t);
    }

    void PhysicsBody(double delta)
{
        Move = 0;
        Dormant = false;
        Tick();
        if (Dormant) return; // hidden far away: no collision work at all
        float ya = Mathf.DegToRad(Yaw + 90);
        var me = B; var pl = PB;
        if (UseGravity && (AlwaysGravity || new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f || Shafts.Steps(GlobalPosition))) DropSpeed = Mathf.Max(DropSpeed - 0.005f, -0.2f); else DropSpeed = 0;
        Velocity = new Vector3(Mathf.Cos(ya) * Move, DropSpeed, -Mathf.Sin(ya) * Move) * K * 70f;
        NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;
        Rotation = Vector3.Zero;
        PlaceObj();
    }
    protected void PlaceObj()
    {
        Obj.Position = new Vector3(0, ObjYOffset * K, 0);
        Obj.Basis = ModelBuilder.BlitzEuler(ObjPitch, Yaw + ObjYaw, 0).Scaled(Vector3.One * ObjScale * K);
    }
}
