using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-173, ported from UpdateNPCs (NPCs.bb, Case NPCtype173). Rates are per 70 Hz tick in
/// Blitz units.
///  - It moves only while the player can't see it: eyes shut (BlinkTimer between -16 and -6)
///    or its model outside the camera's view (EntityInView: a frustum test, walls don't hide it).
///  - Far away (&gt; 50 units) it jumps to a waypoint 15-25 units from the player on each axis;
///    at 12-50 units it hops waypoint to waypoint toward the player (TeleportCloser); closer
///    than 12 it chases at 0.38 units/tick, opens plain doors, and snaps the player's neck
///    inside 0.65 units.
///  - Stone-drag loop at the speed it moved, rattles and horror stings when it's close and seen.
/// </summary>
public partial class Npc173 : CharacterBody3D
{
    const float K = Units.BlitzToMeters;

    public PlayerController Player = null!;
    public Facility Facility = null!;

    public float Speed = 0.38f; // NPCs.ini speed 38 / 100
    public float State, State3, Idle, IdleTimer, DropSpeed, LastDist;
    /// <summary>n\Target: the MTF leader carrying the box (Idle = 2); IsDead once back in its chamber.</summary>
    public Node3D? Target;
    public bool IsDead;
    public float PrevX => _prevX;
    public float PrevZ => _prevZ;
    Node3D? _box;
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;
    public float EnemyX, EnemyY, EnemyZ;
    float _prevX, _prevZ;
    ulong _lastSeen;
    /// <summary>CB yaw in degrees (Blitz convention, same sign as Godot rotation_y).</summary>
    float _yaw;

    Node3D _obj = null!;
    readonly List<Vector3> _boxCorners = new();
    AudioStreamPlayer3D _drag = null!;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b = 0) => a + (float)Rng.NextDouble() * (b - a);

    /// <summary>EntityTexture(Curr173\obj, ...): e.g. SCP-970's GFX\npcs\173h.pt (a JPEG despite the name).</summary>
    public void SetTexture(string cbPath)
    {
        var bytes = System.IO.File.ReadAllBytes(GamePaths.Resolve(cbPath));
        var img = new Image();
        if (img.LoadJpgFromBuffer(bytes) != Error.Ok && img.LoadPngFromBuffer(bytes) != Error.Ok) return;
        img.GenerateMipmaps();
        var mat = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img) };
        void Visit(Node n) { if (n is MeshInstance3D mi) mi.MaterialOverride = mat; foreach (var c in n.GetChildren()) Visit(c); }
        Visit(_obj);
    }

    public override void _Ready()
    {
        Speed *= ScpcbD.Core.Difficulty.SpeedMult; // NPCSpeedChange
        // EntityRadius 0.23, 0.32 (ellipsoid) -> capsule
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.23f * K, Height = 0.64f * K } });
        CollisionLayer = 8; // NPCs
        CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        FloorMaxAngle = Mathf.DegToRad(60);

        _obj = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\npcs\\173_2.b3d")) ?? new Node3D();
        var box = MeshAabb(_obj);
        float scale = 0.35f / Mathf.Max(box.Size.Z, 0.0001f); // scale / MeshDepth
        _obj.Scale = Vector3.One * scale * K;
        AddChild(_obj);
        _obj.Position = new Vector3(0, -0.32f * K, 0);
        _obj.Rotation = new Vector3(0, Mathf.Pi, 0); // RotateEntity obj, 0, yaw - 180, 0
        for (int i = 0; i < 8; i++)
            _boxCorners.Add(new Vector3((i & 1) == 0 ? box.Position.X : box.End.X, (i & 2) == 0 ? box.Position.Y : box.End.Y, (i & 4) == 0 ? box.Position.Z : box.End.Z));
        _boxCorners.Add(box.GetCenter());

        // obj2: the containment box (173box.b3d at RoomScale), shown while boxed
        _box = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\173box.b3d"));
        if (_box != null) { _box.Scale = Vector3.One * (8f / 2048f) * K; _box.Rotation = new Vector3(0, Mathf.Pi, 0); _box.Visible = false; AddChild(_box); }

        _drag = new AudioStreamPlayer3D
        {
            Stream = Sfx.Get("SFX\\SCP\\173\\StoneDrag.ogg"),
            MaxDistance = 10f * K, UnitSize = 3f, AttenuationFilterCutoffHz = 20500f, VolumeDb = -80,
        };
        if (_drag.Stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        AddChild(_drag);
    }

    static Aabb MeshAabb(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box : new Aabb(-Vector3.One / 2, Vector3.One);
    }

    Vector3 B => GlobalPosition / K * new Vector3(1, 1, -1);      // Blitz position of the collider
    Vector3 PB => Player.GlobalPosition / K * new Vector3(1, 1, -1);

    void SetBlitzPos(Vector3 b) => GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K;

    /// <summary>PositionEntity(Curr173\Collider, x, y, z) + ResetEntity, in Blitz units.</summary>
    public void PlaceAt(Vector3 blitz) { SetBlitzPos(blitz); DropSpeed = 0; Velocity = Vector3.Zero; }

    public bool ModelInView() => InView();
    /// <summary>Someone other than the player is watching it (SCP annex: a collared puppet holding a stare).</summary>
    public static System.Func<Npc173, bool>? WatchedByOthers;
    /// <summary>HideEntity/ShowEntity Curr173\obj.</summary>
    public bool ModelVisible { get => _obj.Visible; set => _obj.Visible = value; }
    public float Yaw { get => _yaw; set => _yaw = value; }

    /// <summary>EntityInView(obj, camera): any corner of the model's box inside the view frustum.</summary>
    bool InView()
    {
        var cam = Player.Camera;
        foreach (var c in _boxCorners)
            if (cam.IsPositionInFrustum(_obj.GlobalTransform * c)) return true;
        return false;
    }

    /// <summary>EntityVisible(collider, player collider): nothing on the map layer in between.</summary>
    bool Visible()
    {
        var q = PhysicsRayQueryParameters3D.Create(GlobalPosition, Player.GlobalPosition, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    /// <summary>Debug: what blocks 173's line of sight to the player, or "" when clear.</summary>
    public string SightBlocker()
    {
        var q = PhysicsRayQueryParameters3D.Create(GlobalPosition, Player.GlobalPosition, 1 | DoorNode.DoorLayer);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        return hit.Count == 0 ? "" : ((Node)(GodotObject)hit["collider"]).GetPath() + " @" + ((Vector3)hit["position"] / K).ToString("0.00");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead && CollisionLayer != 0) CollisionLayer = 0; // CB EntityType HIT_DEAD: only the map
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Npc173", __t);
    }

    void PhysicsBody(double delta)
{
        const float fps = 1f;
        if (Idle == 3) return;
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        State3 = 1;
        Vector3 move = Vector3.Zero; // Blitz units this tick

        if (Idle < 2)
        {
            if (IdleTimer > 0.1f) { Idle = 1; IdleTimer = Mathf.Max(IdleTimer - fps, 0.1f); }
            else if (IdleTimer == 0.1f) { Idle = 0; IdleTimer = 0; }

            if (Idle == 0)
            {
                bool temp = false, canMove = true;
                float soundVol = 0;
                if (dist < 15)
                {
                    if (dist < 10 && Visible()) { temp = true; EnemyX = pl.X; EnemyY = pl.Y; EnemyZ = pl.Z; }
                    soundVol = Mathf.Clamp(new Vector2(me.X - _prevX, me.Z - _prevZ).Length() * 2.5f, 0, 1);
                    _drag.VolumeDb = Mathf.LinearToDb(Mathf.Max(State, 0.0001f));
                    if (!_drag.Playing) _drag.Play();
                    _prevX = me.X; _prevZ = me.Z;
                    float bt = Player.BlinkTimer;
                    if ((bt < -16 || bt > -6) && InView()) canMove = false;
                }
                else if (_drag.Playing) _drag.Stop();
                if (canMove && WatchedByOthers?.Invoke(this) == true) canMove = false;

                if (!canMove)
                {
                    if (dist < 3.5f && Time.GetTicksMsec() - _lastSeen > 60000 && temp)
                    {
                        Sfx.Play2D(this, $"SFX\\Horror\\Horror{Rand(3, 4)}.ogg");
                        _lastSeen = Time.GetTicksMsec();
                    }
                    if (dist < 1.5f && Rand(700) == 1) Sfx.Play3D(_obj, $"SFX\\SCP\\173\\Rattle{Rand(0, 2) + 1}.ogg");
                    if (dist < 1.5f && LastDist > 2.0f && temp)
                    {
                        int[] stings = { 1, 2, 9, 10, 14 };
                        Sfx.Play2D(this, $"SFX\\Horror\\Horror{stings[Rand(5) - 1]}.ogg");
                    }
                    LastDist = dist;
                    State = Mathf.Max(0, State - fps / 20f);
                }
                else if (dist > 50)
                {
                    if (Rand(70) == 1)
                        foreach (var w in Facility.Waypoints)
                        {
                            if (Rand(5) != 1) continue;
                            float x = Mathf.Abs(pl.X - w.X), z = Mathf.Abs(pl.Z - w.Z);
                            if (x < 25 && x > 15 && z < 25 && z > 15) { SetBlitzPos(w + new Vector3(0, 0.25f, 0)); break; }
                        }
                }
                else if (dist > 15f * 0.8f)
                {
                    if (Rand(70) == 1) TeleportCloser();
                }
                else
                {
                    State = Units.CurveValue(soundVol, State, 3);
                    if (Rand(20) == 1) TryOpenDoors(me);

                    if (temp)
                    {
                        if (dist < 0.65f)
                        {
                            if (Player.KillTimer >= 0)
                            {
                                string room = Facility.PlayerRoom?.Template.Name ?? "";
                                Player.Kill(room switch
                                {
                                    "lockroom" or "room2closets" or "coffin" => "Subject D-9341. Cause of death: Fatal cervical fracture. The surveillance tapes confirm that the subject was killed by SCP-173.",
                                    "173" => "Subject D-9341. Cause of death: Fatal cervical fracture. According to Security Chief Franklin who was present at SCP-173's containment chamber during the breach, the subject was killed by SCP-173 as soon as the disruptions in the electrical network started.",
                                    "room2doors" => "\"If I'm not mistaken, one of the main purposes of these rooms was to stop SCP-173 from moving further in the event of a containment breach. So, who's brilliant idea was it to put A GODDAMN MAN-SIZED VENTILATION DUCT in there?\"",
                                    _ => "Subject D-9341. Cause of death: Fatal cervical fracture. Assumed to be attacked by SCP-173.",
                                }, neckSnap: true);
                                Idle = 1;
                                Sfx.Play2D(this, $"SFX\\SCP\\173\\NeckSnap{Rand(0, 2) + 1}.ogg");
                            }
                        }
                        else
                        {
                            _yaw = YawTo(pl.X - me.X, pl.Z - me.Z);
                            move += Forward() * Speed * fps;
                        }
                    }
                    else if (EnemyX != 0)
                    {
                        if (new Vector2(me.X - EnemyX, me.Z - EnemyZ).Length() > 0.5f)
                        {
                            _yaw = YawTo(EnemyX - me.X, EnemyZ - me.Z);
                            move += Forward() * Speed * fps;
                            if (Rand(500) == 1) EnemyX = EnemyY = EnemyZ = 0;
                        }
                        else EnemyX = EnemyY = EnemyZ = 0;
                    }
                    else
                    {
                        if (Rand(400) == 1) _yaw = Rnd(360);
                        move += Forward() * Speed * fps;
                    }
                }
            }
        }
        else
        {
            // Idle 2: boxed by the MTF; the box follows its leader (snaps to it when out of sight)
            if (Target != null && IsInstanceValid(Target))
            {
                var tb = Target.GlobalPosition / K * new Vector3(1, 1, -1);
                bool snap = dist > CbAtmosphere.HideDistance * 0.7f && !Visible();
                if (!snap)
                {
                    _yaw = CurveAngle(YawTo(tb.X - me.X, tb.Z - me.Z), _yaw, 10);
                    float d = me.DistanceTo(tb);
                    move += Forward() * 0.016f * fps * Mathf.Clamp((d * 2 - 1.0f) * 0.5f, -0.5f, 1.0f);
                }
                else { PlaceAt(tb + new Vector3(0, 0.3f, 0)); me = B; }
            }
        }
        if (_box != null)
        {
            _box.Visible = Idle == 2;
            float bob = Idle == 2 ? 0.05f + Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() * 0.08f)) * 0.02f : -0.32f;
            _obj.Position = new Vector3(0, bob * K, 0);
            _box.Position = new Vector3(0, (bob - 0.1f) * K, 0);
        }

        // Gravity (generic NPC update): -0.005/tick^2, MaxGravity 0.2, near the player only.
        bool nearPlayer = new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f;
        if (nearPlayer) DropSpeed = Mathf.Max(DropSpeed - 0.005f * fps, -0.2f);
        else DropSpeed = 0;

        Velocity = new Vector3(move.X, DropSpeed, -move.Z) * K * 70f;
        if (Velocity != Vector3.Zero) NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;

        // PositionEntity collider, x, Min(y, 0.35), z
        var after = B;
        if (after.Y > 0.35f) SetBlitzPos(new Vector3(after.X, 0.35f, after.Z));
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
    }

    /// <summary>Blitz yaw facing the (x, z) direction (PointEntity / AlignToVector).</summary>
    static float YawTo(float dx, float dz) => Mathf.RadToDeg(Mathf.Atan2(-dx, dz));

    Vector3 Forward()
    {
        float a = Mathf.DegToRad(_yaw + 90f);
        return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
    }

    void TeleportCloser()
    {
        var me = B; var pl = PB;
        Vector3? best = null; float bestDist = 0;
        foreach (var w in Facility.Waypoints)
        {
            float xt = Mathf.Abs(w.X - me.X);
            if (xt >= 10 || xt <= 1) continue;
            float zt = Mathf.Abs(w.Z - me.Z);
            if (zt >= 10 || zt <= 1) continue;
            float d = pl.DistanceTo(w);
            if (d <= 16 - 8 * ScpcbD.Core.Difficulty.Aggressive) continue;
            if (best == null || d < bestDist) { bestDist = d; best = w; }
        }
        if (best is { } b && (ScpcbD.Core.Difficulty.Aggressive == 1 || (b.Y <= 7 && b.Y >= -10))) SetBlitzPos(b + new Vector3(0, 0.15f, 0));
    }

    void TryOpenDoors(Vector3 me)
    {
        foreach (var d in Facility.Doors)
        {
            if (d.Locked || d.Open || d.Data.Code != "" || d.Data.KeyCard != 0 || d.Moving) continue;
            for (int i = 0; i < 2; i++)
            {
                if (!d.Data.HasButton[i]) continue;
                var bp = d.Data.ButtonPos[i];
                if (Mathf.Abs(me.X - bp.X) < 0.5f && Mathf.Abs(me.Z - bp.Z) < 0.5f)
                {
                    Sfx.Play3D(this, "SFX\\Door\\DoorOpen173.ogg");
                    d.Use(null, false);
                    return;
                }
            }
        }
    }
}
