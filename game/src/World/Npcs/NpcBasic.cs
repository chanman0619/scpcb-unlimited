using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Shared plumbing for the simpler NPCs: a CB collider pivot (Blitz position, yaw), a model with
/// its own pitch/yaw/offset, AnimateNPC on a skinned model, sight rays and a few helpers.
/// Movement is in Blitz units per tick; MoveForward walks along the collider's yaw.
/// </summary>
public abstract partial class NpcBasic : CharacterBody3D
{
    protected const float K = Units.BlitzToMeters, RS = 8f / 2048f;
    public PlayerController Player = null!;
    public Facility Facility = null!;

    public float State, State2, State3, Frame, CurrSpeed, Speed, Angle, PathTimer, LastDist, Reload, DropSpeed;
    public int PathStatus, PathLocation;
    public bool Idle, IsDead;
    public float Yaw;
    protected Node3D Obj = null!;
    protected ModelAnimator? Anim;
    protected float ObjPitch, ObjYOffset, ObjScale = 1;
    protected bool UseGravity = true;
    protected readonly Waypoint?[] Path = new Waypoint?[20];
    protected static readonly System.Random Rng = new();
    protected static int Rand(int a, int b) => Rng.Next(System.Math.Min(a, b), System.Math.Max(a, b) + 1);
    protected static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    public Vector3 B => new(GlobalPosition.X / K, GlobalPosition.Y / K, -GlobalPosition.Z / K);
    protected Vector3 PB => new(Player.GlobalPosition.X / K, Player.GlobalPosition.Y / K + 0.3f, -Player.GlobalPosition.Z / K);
    public void PlaceAt(Vector3 b) { GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K; Velocity = Vector3.Zero; DropSpeed = 0; }

    protected void LoadModel(string cbPath, float scale, float radius = 0.2f, bool collide = true)
    {
        if (collide)
        {
            AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = radius * K } });
            CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer;
        }
        else { CollisionLayer = 0; CollisionMask = 1; AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = radius * K } }); }
        FloorMaxAngle = Mathf.DegToRad(60);
        var abs = GamePaths.Resolve(cbPath);
        Obj = ModelBuilder.Instantiate(abs) ?? new Node3D();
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

    public void SetFrame(float f) { Frame = f; Anim?.SetFrame(f); }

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
        GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer,
            new Godot.Collections.Array<Rid> { GetRid(), Player.GetRid() })).Count == 0;

    protected bool InView(Vector3 b) => Player.Camera.IsPositionInFrustum(new Vector3(b.X, b.Y, -b.Z) * K);

    /// <summary>Moves along the collider yaw by <paramref name="dist"/> Blitz units this tick (with collision).</summary>
    protected float Move;
    protected void MoveForward(float dist) => Move += dist;

    protected int FindPath(Vector3 target)
    {
        PathLocation = 0;
        return Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(B, target, Path, Visible);
    }

    /// <summary>Per-tick AI; positions are applied after it.</summary>
    protected abstract void Tick();

    public override void _PhysicsProcess(double delta)
    {
        Move = 0;
        Tick();
        float ya = Mathf.DegToRad(Yaw + 90);
        var me = B; var pl = PB;
        if (UseGravity && new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f) DropSpeed = Mathf.Max(DropSpeed - 0.005f, -0.2f); else DropSpeed = 0;
        Velocity = new Vector3(Mathf.Cos(ya) * Move, DropSpeed, -Mathf.Sin(ya) * Move) * K * 70f;
        NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;
        Rotation = Vector3.Zero;
        Obj.Position = new Vector3(0, ObjYOffset * K, 0);
        Obj.Basis = ModelBuilder.BlitzEuler(ObjPitch, Yaw, 0).Scaled(Vector3.One * ObjScale * K);
    }
}
