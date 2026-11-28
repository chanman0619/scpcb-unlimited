using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The human NPCs of UpdateNPCs (NPCs.bb): Class-D/scientists (NPCtypeD), the clerk, and guards.
/// Events drive them by setting State/frames, as in CB.
///  D/clerk: 0 idle (210-235), 1 walk (236-260; State2=1 faster), 2 run (301-319); frames 19 and
///  60 are dead poses.
///  Guard: 1 aim and shoot at the player, 2 shoot animation, 3 follow a path, 4 stand watch and
///  start shooting when the player is in front, 5 follow EnemyX/Z, 7/9 idle, 8 frozen, 10 walk,
///  11 hunt the player, 12 aim, 13 idle 202-244, 14 path then idle; default: idle looking around.
/// </summary>
public partial class NpcHuman : CharacterBody3D
{
    public enum Kind { ClassD, Clerk, Guard }
    const float K = Units.BlitzToMeters;

    public Kind Type;
    public PlayerController Player = null!;
    public Facility Facility = null!;
    public float State, State2, State3, Frame, CurrSpeed, Speed, Angle, PrevState, Reload, DropSpeed, PathTimer;
    public int PathStatus, PathLocation;
    public bool IsDead;
    public float EnemyX, EnemyZ;
    /// <summary>Gravity on/off (CB GravityMult).</summary>
    public bool Gravity = true;
    /// <summary>A MoveEntity an event applies this tick (along the NPC's facing, Blitz units).</summary>
    public float ExtraMove;
    public void MoveLocal(float right, float forward)
    {
        float a = Mathf.DegToRad(_yaw);
        var b = B + new Vector3(right * Mathf.Cos(a) - forward * Mathf.Sin(a), 0, right * Mathf.Sin(a) + forward * Mathf.Cos(a));
        GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K;
    }
    float _yaw;
    readonly Waypoint?[] _path = new Waypoint?[20];

    Node3D _obj = null!;
    ModelAnimator? _anim;
    string _model = "";
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    static readonly string[] DTextures = { "", "gonzales.jpg", "corpse.jpg", "scientist.jpg", "scientist2.jpg", "janitor.jpg", "106victim.jpg", "classd2.jpg", "035victim.jpg" };

    public float Yaw { get => _yaw; set => _yaw = value; }

    /// <summary>Ticks until the next blink, and the blink itself (eyes shut while BlinkShut &gt; 0).</summary>
    public float BlinkTimer = 70 * 8 + (float)System.Random.Shared.NextDouble() * 70 * 6, BlinkShut;
    public const float BlinkFreq = 70 * 11;
    public bool EyesClosed => BlinkShut > 0 || IsDead;
    void UpdateBlink()
    {
        if (BlinkShut > 0) { BlinkShut -= 1; return; }
        BlinkTimer -= 1;
        if (BlinkTimer <= 0) { BlinkShut = 14; BlinkTimer = BlinkFreq * (0.75f + (float)System.Random.Shared.NextDouble() * 0.5f); }
    }
    public Vector3 B => new(GlobalPosition.X / K, GlobalPosition.Y / K, -GlobalPosition.Z / K);
    Vector3 PB => new(Player.GlobalPosition.X / K, Player.GlobalPosition.Y / K, -Player.GlobalPosition.Z / K);
    public void PlaceAt(Vector3 b) { GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K; Velocity = Vector3.Zero; DropSpeed = 0; }

    public static readonly System.Collections.Generic.List<NpcHuman> All = new();
    public override void _ExitTree() => All.Remove(this);

    public override void _Ready()
    {
        All.Add(this);
        float radius = Type == Kind.Guard ? 0.2f : 0.32f;
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = radius * K } });
        CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        FloorMaxAngle = Mathf.DegToRad(60);
        Speed = Type == Kind.Guard ? 0.02f : 0.02f;
        LoadModel(Type switch { Kind.Guard => "GFX\\npcs\\guard.b3d", Kind.Clerk => "GFX\\npcs\\clerk.b3d", _ => "GFX\\npcs\\classd.b3d" }, null);
    }

    void LoadModel(string path, string? texture)
    {
        _obj?.QueueFree();
        _model = path;
        var abs = GamePaths.Resolve(path);
        _obj = ModelBuilder.Instantiate(abs) ?? new Node3D();
        var data = ModelBuilder.GetData(abs);
        if (Type == Kind.Guard) _obj.Scale = Vector3.One * (0.29f / 2.5f) * K;
        else
        {
            float w = MeshWidth(_obj);
            _obj.Scale = Vector3.One * (0.5f / Mathf.Max(w, 0.0001f)) * K;
        }
        if (texture != null)
        {
            var tex = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\" + texture));
            var mat = new StandardMaterial3D { AlbedoTexture = tex };
            void Visit(Node n) { if (n is MeshInstance3D mi) mi.MaterialOverride = mat; foreach (var c in n.GetChildren()) Visit(c); }
            Visit(_obj);
        }
        AddChild(_obj);
        _anim = data != null ? ModelAnimator.For(_obj, data) : null;
        float f = Frame; Frame = -1; SetFrame(f);
    }

    static float MeshWidth(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box.Size.X : 1f;
    }

    /// <summary>ChangeNPCTextureID: a Class-D model with another skin (0 Gonzales, 1 corpse,
    /// 2 scientist, 3 scientist 2, 4 janitor, 5 106 victim, 6 Class-D 2, 7 035 victim).</summary>
    /// <summary>Replaces the model (e.g. SCP-035's host, GFX\NPCs\035.b3d), keeping the frame.</summary>
    public void SwapModel(string path) => LoadModel(path, null);

    public void ChangeTexture(int id) => LoadModel("GFX\\npcs\\classd.b3d", DTextures[id + 1]);

    public void SetFrame(float f) { if (Mathf.Abs(Frame - f) < 0.001f) return; Frame = f; _anim?.SetFrame(f); }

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

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;

    bool Visible(Vector3 a, Vector3 b)
    {
        var q = PhysicsRayQueryParameters3D.Create(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    public int FindPath(Vector3 targetB)
    {
        PathLocation = 0;
        PathStatus = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(B, targetB, _path, Visible);
        return PathStatus;
    }

    void Step(int set, float vol0, float vol1)
    {
        string f = set == 2 ? $"SFX\\Character\\MTF\\Step{Rand(0, 2) + 1}.ogg" : set == 1 ? $"SFX\\Step\\Run{Rand(0, 2) + 1}.ogg" : $"SFX\\Step\\Step{Rand(0, 2) + 1}.ogg";
        Sfx.Play3D(this, f, 8f, Rnd(vol0, vol1));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead && CollisionLayer != 0) CollisionLayer = 0; // CB EntityType HIT_DEAD: only the map
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add($"NpcHuman {Name} {Type} s{State} path{PathStatus} dead{IsDead}", __t);
    }

    void PhysicsBody(double delta)
{
        const float fps = 1f;
        UpdateBlink();
        float move = 0;
        float prev = Frame;
        if (Type == Kind.Guard) UpdateGuard(ref move, prev);
        else UpdateD(ref move, prev);
        move += ExtraMove; ExtraMove = 0;

        var me = B; var pl = PB;
        if (Gravity && new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f) DropSpeed = Mathf.Max(DropSpeed - 0.005f * fps, -0.2f);
        else DropSpeed = 0;
        float ya = Mathf.DegToRad(_yaw + 90);
        Velocity = new Vector3(Mathf.Cos(ya) * move, DropSpeed, -Mathf.Sin(ya) * move) * K * 70f;
        if (Velocity != Vector3.Zero) NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;

        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
        // D: obj at y-0.32 turned yaw-180; guard: y-0.2 turned yaw+180.
        _obj.Position = new Vector3(0, (Type == Kind.Guard ? -0.2f : -0.32f) * K, 0);
        _obj.Rotation = new Vector3(0, Mathf.Pi, 0);
    }

    void UpdateD(ref float move, float prev)
    {
        switch ((int)State)
        {
            case 0: CurrSpeed = Units.CurveValue(0, CurrSpeed, 5); Animate(210, 235, 0.1f); break;
            case 1:
                CurrSpeed = State2 == 1 ? Units.CurveValue(Speed * 0.7f, CurrSpeed, 20) : Units.CurveValue(0.015f, CurrSpeed, 5);
                Animate(236, 260, CurrSpeed * 18);
                break;
            case 2: CurrSpeed = Units.CurveValue(0.03f, CurrSpeed, 5); Animate(301, 319, CurrSpeed * 18); break;
        }
        if (State2 != 2 && CurrSpeed > 0.01f)
        {
            if (State == 1 && ((prev < 244 && Frame >= 244) || (prev < 256 && Frame >= 256))) Step(0, 0.3f, 0.5f);
            if (State == 2 && ((prev < 309 && Frame >= 309) || (prev <= 319 && Frame <= 301 && prev > Frame))) Step(1, 0.3f, 0.5f);
        }
        if (Frame == 19 || Frame == 60) IsDead = true;
        move = CurrSpeed;
    }

    void UpdateGuard(ref float move, float prev)
    {
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        switch ((int)State)
        {
            case 1: case 11:
                {
                    if (Frame < 39 || (Frame > 76 && Frame < 245) || (Frame > 248 && Frame < 302) || Frame > 344)
                    {
                        Animate(345, 357, 0.2f, false);
                        if (Frame >= 356) SetFrame(302);
                    }
                    if (Player.KillTimer < 0) { State = 0; break; }
                    bool hunt = State == 11;
                    // ShootAccuracy 0.4 (+0.5 aggressive); at Gate B they see 21 units and aim by how slow you are
                    bool gateB = !hunt && Facility.PlayerRoom?.Template.Name == "exit1";
                    float accuracy = 0.4f + 0.5f * ScpcbD.Core.Difficulty.Aggressive, detect = 11;
                    if (gateB) { detect = 21; accuracy = Rand(1, 8 - ScpcbD.Core.Difficulty.Aggressive * 4) < 2 ? 0.03f : 0; accuracy += 0.5f - Player.CurrSpeed * 20; }
                    bool sees = hunt ? dist < 11 && Visible(me, pl) : dist < detect;
                    if (sees)
                    {
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                        if (Reload == 0)
                        {
                            if (Visible(me + new Vector3(0, 0.8f, 0), pl) || State3 == 1)
                            {
                                string room = Facility.PlayerRoom?.Template.Name ?? "";
                                bool insta = !hunt && room == "start";
                                string msg = room == "start" && !hunt
                                    ? "Subject D-9341. Cause of death: Gunshot wound to the head. The surveillance tapes confirm that the subject was terminated by Agent Ulgrin shortly after the site lockdown was initiated."
                                    : room == "exit1" && !hunt ? "\"Agent G. to control. Eliminated a Class D escapee in Gate B's courtyard.\"" : "";
                                Sfx.Play3D(this, "SFX\\General\\Gunshot.ogg", 35);
                                Player.Shot(hunt ? 1.0f : accuracy, insta, msg);
                                Reload = 7;
                            }
                            else CurrSpeed = Speed;
                        }
                        if (Reload > 0 && Reload <= 7) Animate(245, 248, 0.35f);
                        else if (Frame < 302) Animate(302, 344, 0.35f);
                    }
                    else if (!hunt) { Animate(302, 344, 0.35f); }
                    else FollowPath(ref move, 39, 76, () => { if (PathTimer == 0) FindPath(pl + new Vector3(0, 0.5f, 0)); });
                    break;
                }
            case 2:
                Animate(245, 248, 0.35f);
                if (Reload == 0) { Sfx.Play3D(this, "SFX\\General\\Gunshot.ogg", 20); Reload = 7; }
                break;
            case 3:
                if (PathStatus == 2) { State = 0; CurrSpeed = 0; }
                else if (PathStatus == 1) FollowPath(ref move, 1, 38, null);
                else { CurrSpeed = 0; State = 4; }
                break;
            case 4:
                Animate(77, 201, 0.2f);
                if (Rand(400) == 1) Angle = Rnd(-180, 180);
                _yaw = CurveAngle(Angle + Mathf.Sin(Time.GetTicksMsec() / 50f * Mathf.Pi / 180f) * 2, _yaw, 150);
                if (dist < 15)
                {
                    float d = Mathf.Wrap(YawTo(me, pl) - _yaw, 0, 360);
                    if ((d < 90 || d > 270) && Visible(me, pl)) State = 1;
                }
                break;
            case 5:
                {
                    _yaw = CurveAngle(YawTo(me, new Vector3(EnemyX, me.Y, EnemyZ)) + Angle, _yaw, 20);
                    float d = new Vector2(me.X - EnemyX, me.Z - EnemyZ).Length();
                    Animate(1, 38, CurrSpeed * 40);
                    CurrSpeed = d > 2 || d < 1 ? Units.CurveValue(Speed * Mathf.Sign(d - 1.5f) * 0.75f, CurrSpeed, 10) : Units.CurveValue(0, CurrSpeed, 10);
                    move = CurrSpeed;
                    break;
                }
            case 7: case 9: Animate(77, 201, 0.2f); break;
            case 8: break;
            case 10:
                Animate(1, 38, CurrSpeed * 40);
                CurrSpeed = Units.CurveValue(Speed * 0.7f, CurrSpeed, 20);
                move = CurrSpeed;
                break;
            case 12:
                if (Frame < 39 || (Frame > 76 && Frame < 245) || (Frame > 248 && Frame < 302) || Frame > 344) { Animate(345, 357, 0.2f, false); if (Frame >= 356) SetFrame(302); }
                if (Frame < 345) Animate(302, 344, 0.35f);
                _yaw = CurveAngle(State2 == 1 ? YawTo(me, pl) : Angle, _yaw, 10);
                break;
            case 13: Animate(202, 244, 0.35f); break;
            case 14:
                if (PathStatus == 2) { State = 13; CurrSpeed = 0; }
                else if (PathStatus == 1) FollowPath(ref move, 39, 76, null);
                else { CurrSpeed = 0; State = 13; }
                break;
            default:
                if (Rand(400) == 1) PrevState = Rnd(-30, 30);
                PathStatus = 0;
                Animate(77, 201, 0.2f);
                _yaw = CurveAngle(Angle + PrevState + Mathf.Sin(Time.GetTicksMsec() / 50f * Mathf.Pi / 180f) * 2, _yaw, 50);
                break;
        }
        if (CurrSpeed > 0.01f && ((prev < 5 && Frame >= 5) || (prev < 23 && Frame >= 23) || (prev < 43 && Frame >= 43) || (prev < 61 && Frame >= 61))) Step(2, 0.5f, 0.7f);
        if (Frame > 286.5f && Frame < 288.5f) IsDead = true;
        Reload = Mathf.Max(0, Reload - 1);
    }

    void FollowPath(ref float move, float a0, float a1, System.Action? whenNoPath)
    {
        if (PathStatus == 1)
        {
            if (_path[PathLocation] == null) { if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; } else PathLocation++; return; }
            var w = _path[PathLocation]!;
            _yaw = CurveAngle(YawTo(B, w.B), _yaw, 20);
            Animate(a0, a1, CurrSpeed * 40);
            CurrSpeed = Units.CurveValue(Speed * 0.7f, CurrSpeed, 20);
            move = CurrSpeed;
            if (B.DistanceTo(w.B) < 0.2f) PathLocation++;
        }
        else whenNoPath?.Invoke();
    }
}
