using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-049-2, ported from UpdateNPCs (Case NPCtypeZombie). Only updates within 4 units of the
/// player's height. States: 0 lying (719-777), 1 standing up (155-682, 926-935), 2 following
/// (checks sight every 3 s; chases for 5 s after seeing the player, else waypoint paths),
/// 3 swinging (two attacks, each 0.4-1.0 injuries inside 1.1 units and 60 degrees).
/// </summary>
public partial class NpcZombie : CharacterBody3D
{
    const float K = Units.BlitzToMeters;

    public PlayerController Player = null!;
    public Facility Facility = null!;

    public int State;
    public float State2, State3, Speed = 0.008f, CurrSpeed, Frame, DropSpeed, PathTimer;
    public int PathStatus, PathLocation;
    public bool IsDead;
    public float HP = 100;
    float _yaw;
    readonly Waypoint?[] _path = new Waypoint?[20];
    Node3D _obj = null!;
    ModelAnimator? _anim;
    AudioStreamPlayer3D _breath = null!;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b) => Rng.Next(a, b + 1);
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    public float Yaw { get => _yaw; set => _yaw = value; }
    public Vector3 B => new(GlobalPosition.X / K, GlobalPosition.Y / K, -GlobalPosition.Z / K);
    Vector3 PB => new(Player.GlobalPosition.X / K, Player.GlobalPosition.Y / K + 0.3f, -Player.GlobalPosition.Z / K);
    public void PlaceAt(Vector3 b) { GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K; Velocity = Vector3.Zero; DropSpeed = 0; }

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.2f * K } });
        CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        FloorMaxAngle = Mathf.DegToRad(60);
        Speed = 0.8f / 100f;
        var path = GamePaths.Resolve("GFX\\npcs\\zombie1.b3d");
        _obj = ModelBuilder.Instantiate(path) ?? new Node3D();
        _obj.Position = new Vector3(0, -0.2f * K, 0);
        AddChild(_obj);
        if (ModelBuilder.GetData(path) is { } md) _anim = ModelAnimator.For(_obj, md);
        PoseObj();
        _breath = new AudioStreamPlayer3D { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled };
        if (Sfx.Get("SFX\\SCP\\049\\0492Breath.ogg") is AudioStreamOggVorbis s) { s = (AudioStreamOggVorbis)s.Duplicate(); s.Loop = true; _breath.Stream = s; }
        AddChild(_breath);
        SetFrame(107);
    }

    /// <summary>RotateEntity obj, -90, yaw, 0 at scale 0.27/2.5 (the collider carries the yaw).</summary>
    void PoseObj() => _obj.Basis = ModelBuilder.BlitzEuler(-90, 0, 0).Scaled(Vector3.One * (0.27f / 2.5f) * K);

    public void SetFrame(float f) { Frame = f; _anim?.SetFrame(f); }

    void Animate(float start, float quit, float speed, bool loop = true)
    {
        float t = Mathf.Max(Mathf.Min(Frame + speed, quit), start);
        if (loop && t >= quit) t = start;
        SetFrame(t);
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;

    bool Visible(Vector3 a, Vector3 b)
    {
        var q = PhysicsRayQueryParameters3D.Create(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    void Hit(float prev, float at)
    {
        if (!(prev < at && Frame >= at)) return;
        var me = B; var pl = PB;
        if (me.DistanceTo(pl) >= 1.1f) return;
        if (Mathf.Abs(Mathf.Wrap(YawTo(me, pl) - _yaw + 180, 0, 360) - 180) > 60) return;
        Sfx.Play2D(this, $"SFX\\Character\\D9341\\Damage{Rand(6, 9)}.ogg");
        Player.Injuries += Rnd(0.4f, 1.0f);
        Player.DeathMsg = "Subject D-9341. Cause of death: multiple lacerations and severe blunt force trauma caused by an instance of SCP-049-2.";
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead && CollisionLayer != 0) CollisionLayer = 0; // CB EntityType HIT_DEAD: only the map
        const float fps = 1f;
        var me = B; var pl = PB;
        if (Mathf.Abs(pl.Y - me.Y) >= 4.0f) { Velocity = Vector3.Zero; return; }
        float prev = Frame, move = 0;
        if (!IsDead)
        {
            switch (State)
            {
                case 0:
                    Animate(719, 777, 0.2f, false);
                    if (Frame == 777 && Rand(1, 700) == 1 && me.DistanceTo(pl) < 5.0f) SetFrame(719);
                    break;
                case 1:
                    if (Frame >= 682) { Animate(926, 935, 0.3f, false); if (Frame == 935) State = 2; }
                    else Animate(155, 682, 1.5f, false);
                    break;
                case 2:
                    if (State3 < 0)
                    {
                        if (me.DistanceTo(pl) < 5.0f && Visible(pl, me)) State2 = 70 * 5;
                        State3 = 70 * 3;
                    }
                    else State3 -= fps;
                    if (State2 > 0)
                    {
                        if (!_breath.Playing) _breath.Play();
                        _breath.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.6f * (1 - me.DistanceTo(pl) / 6f), 0.0001f));
                        PathStatus = 0;
                        float dist = me.DistanceTo(pl);
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 30);
                        if (dist < 0.7f) { State = 3; SetFrame(Rand(1, 2) == 1 ? 2 : 66); }
                        else
                        {
                            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                            move = CurrSpeed;
                            Animate(936, 1017, CurrSpeed * 60);
                        }
                        State2 -= fps;
                    }
                    else if (PathStatus == 1)
                    {
                        if (PathLocation >= 20 || _path[PathLocation] == null)
                        {
                            if (PathLocation > 18) { PathLocation = 0; PathStatus = 0; }
                            else PathLocation++;
                        }
                        else
                        {
                            var w = _path[PathLocation]!;
                            _yaw = CurveAngle(YawTo(me, w.B), _yaw, 30);
                            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                            move = CurrSpeed;
                            Animate(936, 1017, CurrSpeed * 60);
                            if (me.DistanceTo(w.B) < 0.2f) PathLocation++;
                        }
                    }
                    else
                    {
                        CurrSpeed = 0;
                        Animate(778, 926, 0.1f);
                        PathTimer -= fps;
                        if (PathTimer <= 0)
                        {
                            PathLocation = 0;
                            PathStatus = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(me, pl + new Vector3(0, 0.1f, 0), _path, Visible);
                            PathTimer += 70 * 5;
                        }
                    }
                    if (CurrSpeed > 0.005f && ((prev < 977 && Frame >= 977) || (prev > 1010 && Frame < 940)))
                        Sfx.Play3D(this, $"SFX\\Character\\MTF\\Step{Rand(1, 3)}.ogg", 8, Rnd(0.3f, 0.5f));
                    break;
                case 3:
                    if (Frame < 66)
                    {
                        Animate(2, 65, 0.7f, false);
                        Hit(prev, 23);
                        if (Frame == 65) State = 2;
                    }
                    else
                    {
                        Animate(66, 132, 0.7f, false);
                        Hit(prev, 90);
                        if (Frame == 132) State = 2;
                    }
                    break;
            }
        }
        else Animate(133, 157, 0.5f, false);

        float ya = Mathf.DegToRad(_yaw + 90);
        if (new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f) DropSpeed = Mathf.Max(DropSpeed - 0.005f, -0.2f); else DropSpeed = 0;
        Velocity = new Vector3(Mathf.Cos(ya) * move, DropSpeed, -Mathf.Sin(ya) * move) * K * 70f;
        NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
    }
}
