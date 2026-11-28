using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-939, ported from UpdateNPCs (Case NPCtype939). Only active inside room3storage (State 66
/// elsewhere). States: 0 idle, 1 alerted (stops and listens), 2 patrolling the room's pivots
/// State2..PrevState (luring with voices), 3 attacking (runs at the last heard position, two
/// claw strikes for 1.5-2.5 injuries), 5 after a kill. It hunts by sound: the player's noise,
/// or being within 1.5 units, sets it off; crouching and walking slowly keeps you hidden.
/// </summary>
public partial class Npc939 : CharacterBody3D
{
    const float K = Units.BlitzToMeters;

    public PlayerController Player = null!;
    public Facility Facility = null!;
    public RoomInstance Room = null!;
    /// <summary>n\ID Mod 3: which voice set it uses.</summary>
    public int Voice;
    public bool IgnorePlayer;

    public int State;
    public float State2, State3, PrevState, Reload, LastSeen, Speed = 0.04f, CurrSpeed, Frame, EnemyX, EnemyZ;
    float _yaw;
    Node3D _obj = null!;
    ModelAnimator? _anim;
    AudioStreamPlayer3D? _voice;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b) => Rng.Next(a, b + 1);
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    public float Yaw { get => _yaw; set => _yaw = value; }
    public Vector3 B => new(GlobalPosition.X / K, GlobalPosition.Y / K, -GlobalPosition.Z / K);
    Vector3 PB => new(Player.GlobalPosition.X / K, Player.GlobalPosition.Y / K + 0.3f, -Player.GlobalPosition.Z / K);
    public void PlaceAt(Vector3 b) { GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K; Velocity = Vector3.Zero; }

    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.3f * K } });
        CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        FloorMaxAngle = Mathf.DegToRad(60);
        Speed = 4.0f / 100f * ScpcbD.Core.Difficulty.SpeedMult; // NPCSpeedChange
        var path = GamePaths.Resolve("GFX\\NPCs\\scp-939.b3d");
        _obj = ModelBuilder.Instantiate(path) ?? new Node3D();
        AddChild(_obj);
        if (ModelBuilder.GetData(path) is { } md) _anim = ModelAnimator.For(_obj, md);
        PoseObj();
    }

    void PoseObj()
    {
        _obj.Position = new Vector3(0, -0.28f * K, 0);
        _obj.Basis = ModelBuilder.BlitzEuler(-90, 0, 0).Scaled(Vector3.One * (0.5f / 2.5f) * K);
    }

    void SetFrame(float f) { Frame = f; _anim?.SetFrame(f); }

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

    bool VoicePlaying => _voice != null && IsInstanceValid(_voice) && _voice.Playing;
    void Say(string file) => _voice = Sfx.Play3D(this, file, 10);

    public override void _PhysicsProcess(double delta)
    {
        const float fps = 1f;
        if (Facility.PlayerRoom?.Template.Name != "room3storage") State = 66;
        if (State >= 66) { Velocity = Vector3.Zero; return; }
        var me = B; var pl = PB;
        float move = 0, prevFrame = Frame;

        switch (State)
        {
            case 0: Animate(290, 405, 0.1f); break;
            case 1:
                if (Frame >= 644 && Frame < 683)
                {
                    CurrSpeed = Units.CurveValue(Speed * 0.05f, CurrSpeed, 10);
                    Animate(644, 683, 28 * CurrSpeed * 4, false);
                    if (Frame >= 682) SetFrame(175);
                }
                else
                {
                    CurrSpeed = Units.CurveValue(0, CurrSpeed, 5);
                    Animate(175, 297, 0.22f, false);
                    if (Frame >= 296) State = 2;
                }
                LastSeen = 0;
                move = CurrSpeed;
                break;
            case 2:
            {
                State2 = Mathf.Max(State2, PrevState - 3);
                if (!Room.Objects.TryGetValue((int)State2, out var wp)) break;
                var w = new Vector3(wp.X, wp.Y, wp.Z);
                float d = me.DistanceTo(w);
                CurrSpeed = Units.CurveValue(Speed * 0.3f * Mathf.Min(d, 1.0f), CurrSpeed, 10);
                move = CurrSpeed;
                Animate(644, 683, 28 * CurrSpeed);
                if ((prevFrame < 664 && Frame >= 664) || (prevFrame > 673 && Frame < 654))
                {
                    Sfx.Play3D(this, $"SFX\\Step\\SCP\\StepSCP{Rand(1, 4)}.ogg", 12);
                    if (Rand(1, 10) == 1 && !VoicePlaying) Say($"SFX\\SCP\\939\\{Voice}Lure{Rand(1, 10)}.ogg");
                }
                _yaw = CurveAngle(YawTo(me, w), _yaw, 20);
                if (d < 0.4f)
                {
                    State2 += 1;
                    if (State2 > PrevState) State2 = PrevState - 3;
                    State = 1;
                }
                break;
            }
            case 3:
                if (Visible(pl, me)) { EnemyX = pl.X; EnemyZ = pl.Z; LastSeen = 10 * 7; }
                if (LastSeen > 0)
                {
                    float enemyDist = new Vector2(EnemyX - me.X, EnemyZ - me.Z).Length();
                    if (Frame >= 18 && Frame < 68)
                    {
                        CurrSpeed = Units.CurveValue(0, CurrSpeed, 5);
                        Animate(18, 68, 0.5f);
                        if ((prevFrame < 24 && Frame >= 24) || (prevFrame < 57 && Frame >= 57))
                        {
                            if (enemyDist < 1.5f)
                            {
                                Sfx.Play2D(this, "SFX\\General\\Slash1.ogg");
                                Player.Injuries += Rnd(1.5f, 2.5f) - Player.WearingVest * 0.5f;
                            }
                            else SetFrame(449);
                        }
                        if (Player.Injuries > 4.0f && Player.KillTimer >= 0)
                        {
                            Player.Kill("\"All four (4) escaped SCP-939 specimens have been captured and recontained successfully. "
                                + "Three (3) of them made quite a mess at Storage Area 6. A cleaning team has been dispatched.\"");
                            State = 5;
                        }
                    }
                    else if (LastSeen == 10 * 7)
                    {
                        CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                        Animate(449, 464, 6 * CurrSpeed);
                        if ((prevFrame < 452 && Frame >= 452) || (prevFrame < 459 && Frame >= 459))
                            Sfx.Play3D(this, $"SFX\\Step\\RunMetal{Rand(1, 8)}.ogg", 12);
                        if (enemyDist < 1.1f) SetFrame(18);
                    }
                    else
                    {
                        CurrSpeed = Units.CurveValue(0, CurrSpeed, 5);
                        Animate(175, 297, 5 * CurrSpeed);
                    }
                    _yaw = CurveAngle(YawTo(me, new Vector3(EnemyX, me.Y, EnemyZ)), _yaw, 15);
                    move = CurrSpeed;
                    LastSeen -= fps;
                }
                else State = 2;
                break;
            case 5:
                if (Frame < 68) Animate(18, 68, 0.5f, false);
                else Animate(464, 473, 0.5f, false);
                break;
        }

        if (State < 3 && !IgnorePlayer)
        {
            float dist = me.DistanceTo(pl);
            if (dist < 4.0f && Visible(pl, me)) dist -= 1;
            if (Player.PlayerSoundVolume * 1.2f > dist || dist < 1.5f)
            {
                if (State3 == 0)
                {
                    Say($"SFX\\SCP\\939\\{Voice}Attack{Rand(1, 3)}.ogg");
                    Sfx.Play2D(this, "SFX\\SCP\\939\\attack.ogg");
                    State3 = 1;
                }
                State = 3;
            }
            else if (Player.PlayerSoundVolume * 1.6f > dist)
            {
                if (State != 1 && Reload <= 0)
                {
                    Say($"SFX\\SCP\\939\\{Voice}Alert{Rand(1, 3)}.ogg");
                    SetFrame(175);
                    Reload = 70 * 3;
                }
                State = 1;
            }
            Reload -= fps;
        }

        float ya = Mathf.DegToRad(_yaw + 90);
        Velocity = new Vector3(Mathf.Cos(ya) * move, -0.2f, -Mathf.Sin(ya) * move) * K * 70f;
        NpcMotion.Slide(this);
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
    }
}
