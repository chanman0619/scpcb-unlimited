using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// A Nine-Tailed Fox unit, ported from UpdateMTFUnit (NPCs.bb). Squads of three: a leader that
/// wanders room to room and two that follow it. States: 0 wandering, 1 hunting the player
/// (shoots inside 4 units, rallies nearby units), 2 containing SCP-173 (15 s next to it boxes
/// it; the leader then walks it back to its chamber), 3 scripted path, 4 backing away from
/// SCP-106/049, 5 aiming at a point, 6 shooting the player as SCP-049-2, 7 firing at State2's
/// yaw, 8 keeping clear of SCP-096, 9 shooting SCP-049-2.
/// </summary>
public partial class NpcMtf : CharacterBody3D
{
    const float K = Units.BlitzToMeters, RS = 8f / 2048f, HideDistance = CbAtmosphere.HideDistance;

    public PlayerController Player = null!;
    public Facility Facility = null!;
    /// <summary>The other NPCs the squad reacts to (filled by the event system).</summary>
    public System.Func<IEnumerable<Node3D>> Others = () => System.Array.Empty<Node3D>();
    public Npc173? Scp173;
    public Npc106? Scp106;
    public Npc096? Scp096;
    public System.Func<Npc049?> Scp049 = () => null;
    public static Radio? Radio;
    public static readonly List<NpcMtf> All = new();

    public int State;
    public float State2, State3, PrevState, Idle, Reload, LastSeen, LastDist, Speed = 0.015f, CurrSpeed, Angle, Frame,
                 PathTimer, PathX, PathZ, EnemyX, EnemyY, EnemyZ, BlinkTimer = 1, DropSpeed;
    public int PathStatus, PathLocation;
    public NpcMtf? Leader;
    public Node3D? Target;
    public bool IsDead;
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
        All.Add(this);
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.2f * K } });
        CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        FloorMaxAngle = Mathf.DegToRad(60);
        Speed = 2.0f / 100f * ScpcbD.Core.Difficulty.SpeedMult; // NPCSpeedChange
        var path = GamePaths.Resolve("GFX\\npcs\\MTF2.b3d");
        _obj = ModelBuilder.Instantiate(path) ?? new Node3D();
        AddChild(_obj);
        if (ModelBuilder.GetData(path) is { } md) _anim = ModelAnimator.For(_obj, md);
        _breath = new AudioStreamPlayer3D { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled };
        if (Sfx.Get("SFX\\Character\\MTF\\Breath.ogg") is AudioStreamOggVorbis s) { s = (AudioStreamOggVorbis)s.Duplicate(); s.Loop = true; _breath.Stream = s; }
        AddChild(_breath);
    }

    public override void _ExitTree() => All.Remove(this);

    public void SetFrame(float f) { Frame = f; _anim?.SetFrame(f); }

    void Animate(float start, float quit, float speed, bool loop = true)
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

    /// <summary>FinishWalking: plays the walk cycle out to whichever end is nearer.</summary>
    void FinishWalking(float start, float end, float speed)
    {
        float centre = (end - start) / 2;
        if (Frame >= centre) Animate(start, end, speed, false); else Animate(end, start, -speed, false);
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;
    static float DeltaYaw(float fromYaw, Vector3 from, Vector3 to) => Mathf.Wrap(YawTo(from, to) - fromYaw + 180, 0, 360) - 180;

    bool Visible(Vector3 a, Vector3 b)
    {
        var q = PhysicsRayQueryParameters3D.Create(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    /// <summary>PlayMTFSound: from the unit, and over a radio tuned to channel 4.</summary>
    public void PlayMtfSound(string file)
    {
        Sfx.Play3D(this, file, 8);
        Radio?.Relay(file, file.EndsWith("Beep.ogg"));
    }

    /// <summary>MeNPCSeesPlayer for an MTF unit: 0 no, 1 seen, 2 heard.</summary>
    int SeesPlayer()
    {
        if (BlinkTimer <= 0) return 0;
        var me = B; var pl = PB;
        if (me.DistanceTo(pl) > 8.0f - Player.CrouchState + Player.PlayerSoundVolume) return 0;
        float dy = Mathf.Abs(DeltaYaw(_yaw, me, pl));
        if (Player.PlayerSoundVolume > 1.0f)
        {
            bool vis = Visible(me, pl);
            if (dy > 60 && vis) return 1;
            if (!vis) return 2;
        }
        else if (dy > 60) return 0;
        return Visible(me, pl) ? 1 : 0;
    }

    /// <summary>OtherNPCSeesMeNPC: the other one is within 6 units and facing this unit.</summary>
    bool SeenBy(Vector3 otherB, float otherYaw) =>
        otherB.DistanceTo(B) < 6.0f && Mathf.Abs(DeltaYaw(otherYaw, otherB, B)) < 60;

    static Vector3 BOf(Node3D n) => new(n.GlobalPosition.X / K, n.GlobalPosition.Y / K, -n.GlobalPosition.Z / K);

    public int FindPathTo(Vector3 target) => FindPath(target);

    int FindPath(Vector3 target)
    {
        PathLocation = 0;
        return Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(B, target, _path, Visible);
    }

    /// <summary>After FindPath: skip the first waypoint when the second one is more straight ahead.</summary>
    void SkipBehind()
    {
        if (PathStatus != 1) return;
        while (PathLocation < 20 && _path[PathLocation] == null) PathLocation++;
        if (PathLocation < 19 && _path[PathLocation] is { } w && _path[PathLocation + 1] is { } w2 && w.Door == null
            && Mathf.Abs(DeltaYaw(_yaw, B, w.B)) > Mathf.Abs(DeltaYaw(_yaw, B, w2.B)))
            PathLocation++;
    }

    float _move;
    void Forward(float speed) => _move += speed;

    void FaceCollider(Vector3 at) { _yaw = YawTo(B, at); Angle = CurveAngle(_yaw, Angle, 20); }

    void LookAround()
    {
        CurrSpeed = 0;
        if (Rand(1, 35) == 1) _yaw = Rnd(0, 360);
        FinishWalking(488, 522, Speed * 26);
        Angle = CurveAngle(_yaw, Angle, 20);
    }

    /// <summary>The waypoint walk shared by most states; opens doors within <paramref name="doorDist"/>.</summary>
    void WalkPath(float doorDist = 1.0f)
    {
        if (PathLocation >= 20 || _path[PathLocation] == null)
        {
            if (PathLocation > 18) { PathLocation = 0; PathStatus = 0; } else PathLocation++;
            return;
        }
        var w = _path[PathLocation]!;
        var me = B;
        float prevDist = me.DistanceTo(w.B);
        FaceCollider(w.B);
        CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
        Forward(CurrSpeed);
        Animate(488, 522, CurrSpeed * 26);
        var next = me + new Vector3(-Mathf.Sin(Mathf.DegToRad(_yaw)), 0, Mathf.Cos(Mathf.DegToRad(_yaw))) * CurrSpeed;
        float newDist = next.DistanceTo(w.B);
        if (newDist < doorDist && w.Door != null && Facility.DoorFor(w.Door) is { } door)
        {
            if (!door.Open)
            {
                Sfx.Play3D(door, w.Door.Kind == 1 ? "SFX\\Door\\BigDoorOpen1.ogg" : $"SFX\\Door\\DoorOpen{Rand(1, 3)}.ogg");
                PlayMtfSound("SFX\\Character\\MTF\\Beep.ogg");
            }
            door.Open = true;
            if (w.Door.MTFClose) door.TimerState = 70 * 5;
        }
        if (newDist < 0.2f || (prevDist < newDist && prevDist < 1.0f)) PathLocation++;
    }

    Vector3? RandomFarRoom(Node3D? avoid = null)
    {
        var me = B;
        foreach (var r in Facility.Layout.Rooms)
        {
            if (!((Mathf.Abs(r.X - me.X) > 12 || Mathf.Abs(r.Z - me.Z) > 12) && Rand(1, Mathf.Max(4 - (int)Mathf.Abs(r.Z - me.Z) / 8, 2)) == 1)) continue;
            if (avoid != null && new Vector3(r.X, r.Y, r.Z).DistanceTo(BOf(avoid)) <= 6) continue;
            return new Vector3(r.X, 0.1f, r.Z);
        }
        return null;
    }

    void Spot(int state, Vector3 at, float state2, string? sound, Node3D? target = null)
    {
        State = state;
        EnemyX = at.X; EnemyY = at.Y; EnemyZ = at.Z;
        State2 = state2; State3 = 0; PathTimer = 0; PathStatus = 0;
        if (target != null) Target = target;
        if (sound != null) PlayMtfSound(sound);
    }

    /// <summary>The threat checks at the end of states 0 and 1 (SCP-173, 106, 096, 049, 049-2).</summary>
    void CheckThreats(bool hunting)
    {
        var s173 = Scp173;
        if (s173 != null && s173.Idle < 2)
        {
            var b173 = BOf(s173);
            float vol = Mathf.Clamp(new Vector2(b173.X - s173.PrevX, b173.Z - s173.PrevZ).Length() * 2.5f, 0, 1);
            if ((SeenBy(b173, s173.Yaw) || (vol > 0 && b173.DistanceTo(B) < 6)) && (Visible(B, b173) || vol > 0))
                Spot(2, b173, 70 * 15, hunting ? "SFX\\Character\\MTF\\173\\Spotted3.ogg" : $"SFX\\Character\\MTF\\173\\Spotted{Rand(1, 2)}.ogg");
        }
        if (Scp106 is { } s106 && s106.State <= 0)
        {
            var b = s106.B;
            if ((SeenBy(b, s106.Yaw) || b.DistanceTo(B) < 3.0f) && Visible(B, b))
                Spot(4, b, 70 * 15, hunting ? (Leader == null ? "SFX\\Character\\MTF\\106\\Spotted4.ogg" : null) : $"SFX\\Character\\MTF\\106\\Spotted{Rand(1, 3)}.ogg", s106);
        }
        if (Scp096 is { } s096 && IsInstanceValid(s096))
        {
            var b = BOf(s096);
            if (SeenBy(b, s096.Yaw) && Visible(B, b))
                Spot(8, b, 70 * 15, !hunting || Leader == null ? $"SFX\\Character\\MTF\\096\\Spotted{Rand(1, 2)}.ogg" : null);
        }
        foreach (var o in Others())
        {
            if (o is Npc049 s049 && IsInstanceValid(s049))
            {
                var b = s049.B;
                if (SeenBy(b, s049.Yaw) && Visible(B, b)) { Spot(4, b, 70 * 15, $"SFX\\Character\\MTF\\049\\Spotted{Rand(1, 5)}.ogg", s049); break; }
            }
            else if (o is NpcZombie z && IsInstanceValid(z) && !z.IsDead)
            {
                var b = z.B;
                if (SeenBy(b, z.Yaw) && Visible(B, b)) { Spot(9, b, 70 * 15, "SFX\\Character\\MTF\\049\\Player0492_1.ogg", z); Reload = 70 * 5; break; }
            }
        }
    }

    /// <summary>Shoot at the player (CB's Shoot with the unit's hit chance).</summary>
    void FireAtPlayer(float hitProb, string deathMsg)
    {
        Sfx.Play3D(this, "SFX\\General\\Gunshot.ogg", 15);
        bool wasAlive = Player.KillTimer >= 0;
        Player.Shot(hitProb, false, deathMsg);
        Reload = 7;
        if (wasAlive && Player.KillTimer < 0 && State == 1)
        {
            Player.DeathMsg = "Subject D-9341. Terminated by Nine-Tailed Fox.";
            PlayMtfSound($"SFX\\Character\\MTF\\Targetterminated{Rand(1, 4)}.ogg");
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (IsDead && CollisionLayer != 0) CollisionLayer = 0; // CB EntityType HIT_DEAD: only the map
        const float fps = 1f;
        _move = 0;
        if (IsDead) { BlinkTimer = -1; SetFrame(532); _breath.Stop(); PoseObj(); return; }
        var me = B; var pl = PB;
        float playerDist = me.DistanceTo(pl), dist = playerDist;

        BlinkTimer -= fps;
        if (BlinkTimer <= -5)
        {
            if (State == 2 && Scp173 != null && SeenBy(BOf(Scp173), Scp173.Yaw)) PlayMtfSound("SFX\\Character\\MTF\\173\\BLINKING.ogg");
            BlinkTimer = 70 * Rnd(10, 15);
        }
        Reload -= fps;
        float prevFrame = Frame;
        if (State != 1) PrevState = 0;
        if (!_breath.Playing) _breath.Play();
        _breath.VolumeDb = Mathf.LinearToDb(Mathf.Max(1 - dist / 10f, 0.0001f));

        if (Idle > 0)
        {
            FinishWalking(488, 522, 0.015f * 26);
            Idle = Mathf.Max(Idle - fps, 0);
        }
        else
        {
            switch (State)
            {
                case 0: Wander(); CheckThreats(false); break;
                case 1: Hunt(playerDist); break;
                case 2: Contain173(); break;
                case 3: ScriptedPath(dist); break;
                case 4: BackAway(); break;
                case 5:
                    if (dist < HideDistance) Animate(346, 351, 0.2f, false);
                    var t = new Vector3(EnemyX, EnemyY, EnemyZ);
                    if (Mathf.Abs(t.X - me.X) < 55 && Mathf.Abs(t.Z - me.Z) < 55 && Mathf.Abs(t.Y - me.Y) < 20)
                    {
                        _yaw = CurveAngle(YawTo(me, t), _yaw, 30);
                        if (PathTimer == 0) { PathStatus = Visible(me, t) ? 1 : 0; PathTimer = Rand(100, 200); }
                        else PathTimer = Mathf.Min(PathTimer - fps, 0);
                    }
                    Angle = _yaw;
                    break;
                case 6:
                    _yaw = CurveAngle(YawTo(me, pl), _yaw, 20);
                    Angle = _yaw;
                    Animate(346, 351, 0.2f, false);
                    if (Reload <= 0 && Player.KillTimer == 0 && Visible(me, pl) && Mathf.Abs(DeltaYaw(_yaw, me, pl)) < 50)
                        FireAtPlayer(0.9f, Player.DeathMsg);
                    break;
                case 7:
                    Animate(346, 351, 0.2f, false);
                    _yaw = CurveAngle(State2, _yaw, 20);
                    Angle = _yaw;
                    if (Reload <= 0) { Sfx.Play3D(this, "SFX\\General\\Gunshot.ogg", 20); Reload = 7; }
                    break;
                case 8: Avoid096(); break;
                case 9: Shoot0492(); break;
            }

            if (CurrSpeed > 0.01f && ((prevFrame > 500 && Frame < 495) || (prevFrame < 505 && Frame >= 505)))
                Sfx.Play3D(this, $"SFX\\Character\\MTF\\Step{Rand(1, 3)}.ogg", 8, Rnd(0.5f, 0.7f));

            if (State is not (3 or 5 or 6 or 7))
            {
                if (Leader != null && IsInstanceValid(Leader))
                {
                    if (BOf(Leader).DistanceTo(B) < 0.7f)
                    {
                        // step aside from the leader
                        FaceCollider(BOf(Leader));
                        float a = Mathf.DegToRad(_yaw - 45);
                        Nudge(this, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.01f);
                    }
                }
                else
                {
                    foreach (var o in All)
                        if (o != this && !o.IsDead && Mathf.Abs(DeltaYaw(_yaw, B, o.B)) < 80 && o.B.DistanceTo(B) < 0.7f)
                        {
                            float a = Mathf.DegToRad(_yaw + 90);
                            Nudge(o, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.01f);
                        }
                }
            }
            if (State is not (6 or 7) && B.Y < -10) TeleportCloser();
        }

        float ya = Mathf.DegToRad(_yaw + 90);
        if (new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f) DropSpeed = Mathf.Max(DropSpeed - 0.005f, -0.03f); else DropSpeed = 0;
        Velocity = new Vector3(Mathf.Cos(ya) * _move, DropSpeed, -Mathf.Sin(ya) * _move) * K * 70f;
        NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;
        Rotation = Vector3.Zero;
        PoseObj();
    }

    /// <summary>TranslateEntity in Blitz units (x, z).</summary>
    static void Nudge(Node3D n, Vector3 d) => n.GlobalPosition += new Vector3(d.X, 0, -d.Z) * K;

    /// <summary>RotateEntity obj, -90, Angle, 0 at y - 0.15, scale 0.29 / 2.5.</summary>
    void PoseObj()
    {
        _obj.Position = new Vector3(0, -0.15f * K, 0);
        _obj.Basis = ModelBuilder.BlitzEuler(-90, Angle, 0).Scaled(Vector3.One * (0.29f / 2.5f) * K);
    }

    // ---------------------------------------------------------------- states

    void Wander()
    {
        Speed = 0.015f;
        var me = B;
        if (PathTimer <= 0)
        {
            Vector3? to = null;
            if (Leader != null && IsInstanceValid(Leader)) PathStatus = FindPath(BOf(Leader) + new Vector3(0, 0.1f, 0));
            else
            {
                if (Scp173 == null || Scp173.Idle != 2) to = RandomFarRoom();
                else
                {
                    var b173 = BOf(Scp173);
                    bool away = b173.DistanceTo(me) > 4.0f && !Visible(me, b173);
                    if (!away && Facility.FindRoom("start") is { } start)
                    {
                        // walk the boxed SCP-173 back into its chamber
                        var cage = new Vector3(start.X + 4736 * RS, 0.5f, start.Z + 1692 * RS);
                        float d = new Vector2(cage.X - me.X, cage.Z - me.Z).Length();
                        bool inChamber = d < 3.5f;
                        if (Scp173.Idle == 3 && d > 4.0f && Facility.DoorFor(start.RoomDoors[1]) is { Open: true } sd) sd.Use(null, false);
                        if (d > 1.6f && !inChamber) to = new Vector3(cage.X, 0.1f, cage.Z);
                        else if (d > 1.6f) { PathX = cage.X; PathZ = cage.Z; }
                        else
                        {
                            Scp173.Idle = 3;
                            Scp173.Target = null;
                            Scp173.IsDead = true;
                            PlayMtfSound($"SFX\\Character\\MTF\\173\\Cont{Rand(1, 4)}.ogg");
                            Announcements.Play("SFX\\Character\\MTF\\Announc173Contain.ogg");
                        }
                    }
                    else if (away) to = new Vector3(b173.X, 0.1f, b173.Z);
                }
                if (PathX == 0 && to is { } t) PathStatus = FindPath(t);
            }
            SkipBehind();
            PathTimer = 70 * Rnd(6, 10);
        }
        else if (PathTimer <= 70 * 2.5f && Leader == null) { PathTimer -= 1; LookAround(); }
        else if (PathStatus == 2) { PathTimer -= 2; LookAround(); }
        else if (PathStatus == 1) { WalkPath(); PathTimer -= 1; }
        else if (PathX != 0)
        {
            var at = new Vector3(PathX, 0.5f, PathZ);
            FaceCollider(at);
            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
            Forward(CurrSpeed);
            Animate(488, 522, CurrSpeed * 26);
            if (new Vector2(me.X - PathX, me.Z - PathZ).Length() < 0.2f) { PathX = PathZ = 0; PathTimer = 70 * Rnd(6, 10); }
        }
        else
        {
            PathTimer -= 2;
            if (Leader == null || !IsInstanceValid(Leader)) { if (Rand(1, 35) == 1) _yaw = Rnd(0, 360); FinishWalking(488, 522, Speed * 26); CurrSpeed = 0; }
            else if (BOf(Leader).DistanceTo(me) > 1.0f)
            {
                _yaw = YawTo(me, BOf(Leader));
                CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                Forward(CurrSpeed);
                Animate(488, 522, CurrSpeed * 26);
            }
            else { if (Rand(1, 35) == 1) _yaw = Rnd(0, 360); FinishWalking(488, 522, Speed * 26); CurrSpeed = 0; }
            Angle = CurveAngle(_yaw, Angle, 20);
        }

        int seen = SeesPlayer();
        if (seen > 0)
        {
            if (LastSeen > 0 && LastSeen < 70 * 15) { if (seen < 2) PlayMtfSound($"SFX\\Character\\MTF\\ThereHeIs{Rand(1, 6)}.ogg"); }
            else if (seen == 1) PlayMtfSound($"SFX\\Character\\MTF\\Stop{Rand(1, 6)}.ogg");
            else PlayMtfSound($"SFX\\Character\\MTF\\ClassD{Rand(1, 4)}.ogg");
            LastSeen = 70 * Rnd(30, 40);
            LastDist = 1;
            var pl = PB;
            Spot(1, pl, 70 * 15 * seen, null);
            Reload = 200 - 100 * ScpcbD.Core.Difficulty.Aggressive;
        }
    }

    void Hunt(float playerDist)
    {
        Speed = 0.015f;
        State2 -= 1;
        var me = B; var pl = PB;
        if (SeesPlayer() == 1)
        {
            if (playerDist < 4.0f)
            {
                float angle = YawTo(me, pl);
                _yaw = CurveAngle(angle, _yaw, 10);
                Angle = _yaw;
                if (Reload <= 0 && Player.KillTimer == 0 && Visible(me, pl + new Vector3(0, 0.3f, 0)))
                {
                    float d = Mathf.Wrap(angle - _yaw, 0, 360);
                    if (d < 5 || d > 355) FireAtPlayer(5.0f / playerDist, "Subject D-9341. Died of blood loss after being shot by Nine-Tailed Fox.");
                }
                foreach (var o in All)
                    if (o != this && o.State == 0 && o.B.DistanceTo(me) < 6.0f)
                    {
                        // rally the nearby units
                        PrevState = 1;
                        o.LastSeen = 70 * Rnd(30, 40); o.LastDist = 1;
                        o.State = 1; o.EnemyX = pl.X; o.EnemyY = pl.Y; o.EnemyZ = pl.Z;
                        o.State2 = State2; o.PathTimer = 0; o.PathStatus = 0; o.Reload = 200 - 100 * ScpcbD.Core.Difficulty.Aggressive; o.PrevState = 0;
                    }
                if (PrevState == 1) { SetFrame(423); PrevState = 2; }
                else if (PrevState == 2)
                {
                    CurrSpeed = Units.CurveValue(0, CurrSpeed, 20);
                    if (Frame > 200) { Animate(423, 463, 0.4f, false); if (Frame > 462.9f) SetFrame(78); }
                    else Animate(78, 193, 0.2f, false);
                }
                else
                {
                    CurrSpeed = Units.CurveValue(0, CurrSpeed, 20);
                    if (Frame > 958) { Animate(1374, 1383, 0.3f, false); if (Frame > 1382.9f) SetFrame(78); }
                    else Animate(78, 193, 0.2f, false);
                }
            }
            else
            {
                FaceCollider(new Vector3(EnemyX, EnemyY, EnemyZ));
                CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                Forward(CurrSpeed);
                Animate(488, 522, CurrSpeed * 26);
            }
        }
        else
        {
            LastSeen -= 1;
            if (Reload <= 7) Reload = 7;
            if (PathTimer <= 0) { PathStatus = FindPath(new Vector3(EnemyX, EnemyY + 0.1f, EnemyZ)); PathTimer = 70 * Rnd(6, 10); }
            else if (PathTimer <= 70 * 2.5f) { PathTimer -= 1; LookAround(); }
            else if (PathStatus == 2) { PathTimer -= 2; LookAround(); }
            else if (PathStatus == 1) { WalkPath(); PathTimer -= 1; }
            else
            {
                var enemy = new Vector3(EnemyX, EnemyY, EnemyZ);
                if (new Vector2(me.X - EnemyX, me.Z - EnemyZ).Length() < 0.2f || !Visible(enemy, me))
                {
                    if (Rand(1, 35) == 1) _yaw = Rnd(0, 360);
                    FinishWalking(488, 522, Speed * 26);
                    if (Rand(1, 35) == 1)
                        foreach (var w in Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All)
                            if (Rand(1, 3) == 1 && w.B.DistanceTo(me) < 6.0f) { EnemyX = w.B.X; EnemyY = w.B.Y; EnemyZ = w.B.Z; PathTimer = 0; break; }
                    PathTimer -= 1;
                }
                else
                {
                    FaceCollider(enemy);
                    CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                    Forward(CurrSpeed);
                    Animate(488, 522, CurrSpeed * 26);
                }
            }
            if (Leader == null && LastSeen < 70 * 30 && LastSeen + 1 >= 70 * 30 && Rand(1, 2) == 1)
                PlayMtfSound($"SFX\\Character\\MTF\\Searching{Rand(1, 6)}.ogg");
        }
        if (State2 <= 0 && State2 + 1 > 0)
        {
            if (Leader == null)
            {
                PlayMtfSound($"SFX\\Character\\MTF\\Targetlost{Rand(1, 3)}.ogg");
                if (WorldState.MtfCameraCheckTimer == 0 && Rand(1, 15 - 7 * ScpcbD.Core.Difficulty.Aggressive) == 1)
                {
                    Announcements.Play("SFX\\Character\\MTF\\AnnouncCameraCheck.ogg");
                    WorldState.MtfCameraCheckTimer = 1;
                }
            }
            State = 0;
        }
        if (State == 1) CheckThreats(true);
    }

    void Contain173()
    {
        var s = Scp173;
        if (s == null || s.Idle == 2) { State = 0; return; }
        foreach (var o in All) if (o != this) o.State = 2;
        var me = B; var b173 = BOf(s);
        float d = new Vector2(me.X - b173.X, me.Z - b173.Z).Length();
        if (d < 5.0f)
        {
            if (s.Idle != 2) s.Idle = 1;
            State2 = 70 * 15;
            PathTimer = 0;
            float tempDist = Leader != null ? 2.0f : 1.0f;
            FaceCollider(b173);
            if (d < tempDist)
            {
                if (Leader == null)
                {
                    State3 += 1;
                    if (State3 >= 70 * 15)
                    {
                        s.Idle = 2;
                        s.Target = this;
                        PlayMtfSound($"SFX\\Character\\MTF\\173\\Box{Rand(1, 3)}.ogg");
                    }
                }
                FinishWalking(488, 522, Speed * 26);
            }
            else
            {
                CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                Forward(CurrSpeed);
                Animate(488, 522, CurrSpeed * 26);
            }
        }
        else
        {
            if (s.Idle != 2) s.Idle = 0;
            if (PathTimer <= 0) { PathStatus = FindPath(b173 + new Vector3(0, 0.1f, 0)); PathTimer = 70 * Rnd(6, 10); }
            else if (PathTimer <= 70 * 2.5f) { PathTimer -= 1; LookAround(); }
            else if (PathStatus == 1) { WalkPath(); PathTimer -= 1; }
            else { PathTimer -= 2; LookAround(); }
        }
    }

    void ScriptedPath(float dist)
    {
        Angle = Units.CurveValue(0, Angle, 40);
        var me = B;
        if (PathStatus == 2) { State = 5; CurrSpeed = 0; }
        else if (PathStatus == 1)
        {
            if (PathLocation >= 20 || _path[PathLocation] == null)
            {
                if (PathLocation > 18) { PathLocation = 0; PathStatus = 0; if (LastSeen > 0) State = 5; }
                else PathLocation++;
            }
            else
            {
                var w = _path[PathLocation]!;
                if (w.Door != null && Facility.DoorFor(w.Door) is { Open: false } door)
                {
                    door.Open = true; door.TimerState = 8 * 70;
                    PlayMtfSound("SFX\\Character\\MTF\\Beep.ogg");
                }
                if (dist < HideDistance * 0.7f)
                {
                    float d2 = me.DistanceTo(w.B);
                    _yaw = CurveAngle(YawTo(me, w.B), _yaw, 10);
                    if (Idle == 0)
                    {
                        CurrSpeed = Units.CurveValue(Speed * Mathf.Clamp(d2, 0.1f, 1.0f), CurrSpeed, 20);
                        Forward(CurrSpeed);
                        if (d2 < 0.5f) PathLocation++;
                    }
                }
                else if (Rand(1, 20) == 1) { PlaceAt(w.B + new Vector3(0, 0.25f, 0)); PathLocation++; }
            }
        }
        else { CurrSpeed = 0; State = 5; }

        if (Idle == 0 && PathStatus == 1)
        {
            if (dist < HideDistance)
            {
                if (Frame > 959) { Animate(1376, 1383, 0.2f, false); if (Frame > 1382.9f) SetFrame(488); }
                else Animate(488, 522, CurrSpeed * 30);
            }
        }
        else
        {
            if (dist < HideDistance)
            {
                if (LastSeen > 0) Animate(78, 312, 0.2f);
                else if (Frame < 962) { if (Frame > 487) SetFrame(463); Animate(463, 487, 0.3f, false); if (Frame > 486.9f) SetFrame(962); }
                else Animate(962, 1259, 0.3f);
            }
            CurrSpeed = Units.CurveValue(0, CurrSpeed, 20);
        }
        Angle = _yaw;
    }

    (Vector3 b, float yaw)? TargetPose() => Target switch
    {
        Npc106 s106 when IsInstanceValid(s106) => (s106.B, s106.Yaw),
        Npc049 s049 when IsInstanceValid(s049) => (s049.B, s049.Yaw),
        NpcZombie z when IsInstanceValid(z) => (z.B, z.Yaw),
        _ => null,
    };

    void BackAway()
    {
        Speed = 0.03f;
        State2 -= 1;
        if (State2 <= 0 || TargetPose() is not { } tp) { State = 0; return; }
        var me = B;
        if (SeenBy(tp.b, tp.yaw)) State2 = 70 * 15;
        float td = tp.b.DistanceTo(me);
        if (td > HideDistance && State2 > 70) State2 = 70;
        if (td < 3.0f && State3 >= 0) State3 = 70 * 5;
        if (State3 > 0)
        {
            PathStatus = 0; PathLocation = 0;
            Speed = 0.02f;
            FaceCollider(tp.b);
            CurrSpeed = Units.CurveValue(-Speed, CurrSpeed, 20);
            Forward(CurrSpeed);
            Animate(522, 488, CurrSpeed * 26);
            PathTimer = 1;
            State3 = Mathf.Max(State3 - 1, 0);
            // EntityPick 1.0 behind: a wall stops the retreat
            float a = Mathf.DegToRad(_yaw + 90 + 180);
            if (!Visible(me, me + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)))) State3 = -70 * 2;
        }
        else if (State3 < 0) State3 = Mathf.Min(State3 + 1, 0);

        if (PathTimer <= 0)
        {
            if (Leader != null && IsInstanceValid(Leader)) PathStatus = FindPath(BOf(Leader) + new Vector3(0, 0.1f, 0));
            else if (RandomFarRoom(Target) is { } to) PathStatus = FindPath(to);
            SkipBehind();
            PathTimer = 70 * 10;
        }
        else if (PathStatus == 1) { WalkPath(2.0f); PathTimer -= 1; }
        else PathTimer = 0;
    }

    void Avoid096()
    {
        Speed = 0.015f;
        var me = B;
        if (PathTimer <= 0)
        {
            if (Leader != null && IsInstanceValid(Leader)) PathStatus = FindPath(BOf(Leader) + new Vector3(0, 0.1f, 0));
            else if (RandomFarRoom() is { } to) PathStatus = FindPath(to);
            SkipBehind();
            PathTimer = 70 * Rnd(6, 10);
        }
        else if (PathTimer <= 70 * 2.5f && Leader == null) { PathTimer -= 1; CurrSpeed = 0; FinishWalking(488, 522, Speed * 26); Angle = CurveAngle(_yaw, Angle, 20); }
        else if (PathStatus == 2) { PathTimer -= 2; CurrSpeed = 0; FinishWalking(488, 522, Speed * 26); Angle = CurveAngle(_yaw, Angle, 20); }
        else if (PathStatus == 1) { WalkPath(); PathTimer -= 1; }
        else
        {
            PathTimer -= 2;
            if (Leader != null && IsInstanceValid(Leader) && BOf(Leader).DistanceTo(me) > 1.0f)
            {
                _yaw = YawTo(me, BOf(Leader));
                CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                Forward(CurrSpeed);
                Animate(488, 522, CurrSpeed * 26);
            }
            else { FinishWalking(488, 522, Speed * 26); CurrSpeed = 0; }
            Angle = CurveAngle(_yaw, Angle, 20);
        }
        if (Scp096 == null || !IsInstanceValid(Scp096) || !Visible(me, BOf(Scp096)) || BOf(Scp096).DistanceTo(me) > 6.0f) State = 0;
    }

    void Shoot0492()
    {
        if (Target is not NpcZombie z || !IsInstanceValid(z) || z.IsDead) { Target = null; State = 0; return; }
        var me = B; var zb = z.B;
        if (Visible(me, zb))
        {
            _yaw = CurveAngle(YawTo(me, zb), _yaw, 20);
            Angle = _yaw;
            if (zb.DistanceTo(me) < 1.3f) State3 = 70 * 2;
            if (State3 > 0)
            {
                PathStatus = 0; PathLocation = 0;
                Speed = 0.02f;
                CurrSpeed = Units.CurveValue(-Speed, CurrSpeed, 20);
                Forward(CurrSpeed);
                Animate(522, 488, CurrSpeed * 26);
                PathTimer = 1;
                State3 = Mathf.Max(State3 - 1, 0);
            }
            else { State3 = 0; Animate(346, 351, 0.2f, false); }
            if (Reload <= 0 && Mathf.Abs(DeltaYaw(_yaw, me, zb)) < 50)
            {
                Sfx.Play3D(this, "SFX\\General\\Gunshot.ogg", 15);
                if (z.HP > 0) z.HP = Mathf.Max(z.HP - Rand(5, 10), 0);
                else
                {
                    z.SetFrame(133);
                    z.IsDead = true;
                    Target = null;
                    State = 0;
                    return;
                }
                Reload = 7;
            }
            PathStatus = 0;
        }
        else if (PathTimer <= 0)
        {
            PathStatus = FindPath(zb);
            SkipBehind();
            PathTimer = 70 * 10;
        }
        else if (PathStatus == 1) { WalkPath(); PathTimer -= 1; }
        else PathTimer = 0;
    }

    void TeleportCloser()
    {
        var me = B; var pl = PB;
        Waypoint? best = null; float bestDist = 0;
        foreach (var w in Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All)
        {
            if (w.Door != null) continue;
            float xt = Mathf.Abs(w.B.X - me.X), zt = Mathf.Abs(w.B.Z - me.Z);
            if (xt >= 10 || xt <= 1 || zt >= 10 || zt <= 1) continue;
            float d = pl.DistanceTo(w.B);
            if (d <= 16) continue;
            if (best == null || d < bestDist) { bestDist = d; best = w; }
        }
        if (best != null && best.B.Y <= 7 && best.B.Y >= -10) { PlaceAt(best.B + new Vector3(0, 0.15f, 0)); PathStatus = 0; PathTimer = 0; PathLocation = 0; }
    }
}
