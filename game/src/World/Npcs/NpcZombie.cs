using System.Linq;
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
public partial class NpcZombie : CharacterBody3D, IShaftUser
{
    public Vector3? ShaftNext => PathStatus == 1 && PathLocation < _path.Length ? _path[PathLocation]?.G3 : null; public bool RidesLifts => true; public void ShaftSwap(Vector3 to) => Shafts.Swap(_path, PathLocation);
    public NpcZombie() => ScpNodes.Add(this);

    const float K = Units.BlitzToMeters;

    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    bool RetargetPlayer => true;
    public Facility Facility = null!;

    public int State;
    public float State2, State3, Speed = 0.008f, CurrSpeed, Frame, DropSpeed, PathTimer;
    public int PathStatus, PathLocation;
    public bool IsDead;
    public float HP = 100;
    /// <summary>Raised by SCP-049 from its own patients: stands where it was made and only turns on whoever provokes it (shot, or bumped into).</summary>
    public bool Passive;
    /// <summary>Someone else leading this one instead of SCP-049 (SCP-088's converts follow it): its Blitz position and
    /// whom it is after (an NpcHuman, the player, or null for no one). Null = no leader now.</summary>
    public System.Func<(Vector3 b, Node? target)?>? Leader;
    /// <summary>A multiply-tint laid over the model (SCP-088-1: scaled, greenish) and a stoop (y scale).</summary>
    public Color? Tint; public float Stoop = 1f;
    bool _provoked;
    /// <summary>What it is, by its name: SCP-088's and SCP-124's are this class too. (The engine numbers a second SCP-088-1 on: SCP-088-2.)</summary>
    public string Number => Name.ToString() is var n && n.Contains("SCP-088") ? "088-1" : n.Contains("SCP-124") ? "124-1" : "049-2";

    /// <summary>Shot by the player.</summary>
    public void TakeBullet(float dmg)
    {
        if (IsDead) return;
        HP = Mathf.Max(HP - dmg, 0);
        Sfx.Play3D(this, "SFX\\General\\BulletHit.ogg", 10);
        if (HP <= 0) { SetFrame(133); IsDead = true; }
    }
    float _yaw;
    readonly Waypoint?[] _path = new Waypoint?[21];   // Blitz WayPoints[20]: 21 slots (0..20); CB steps to 20 before resetting
    Node3D _obj = null!;
    ModelAnimator? _anim;
    AudioStreamPlayer3D _breath = null!;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b) => Rng.Next(a, b + 1);
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    public float Yaw { get => _yaw; set => _yaw = value; }
    public Vector3 B { get { var g = GlobalPosition; return new(g.X / K, g.Y / K, -g.Z / K); } }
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
        _breath = new AudioStreamPlayer3D { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled, MaxDistance = 6f * Units.BlitzToMeters, VolumeDb = Mathf.LinearToDb(0.6f) };   // (fades with the distance from whoever listens, not from whoever it is after: it was heard all over the map, user 2027-01-01)
        if (Sfx.Get("SFX\\SCP\\049\\0492Breath.ogg") is AudioStreamOggVorbis s) { s = (AudioStreamOggVorbis)s.Duplicate(); s.Loop = true; _breath.Stream = s; }
        AddChild(_breath);
        if (Body != "" && _anim != null) _risen = RisenBody.Make(this, _obj, _anim, Body, BodyLie, 930, 155, 330, 682);
        SetFrame(_risen != null && State == 1 ? 155 : 107);
    }

    /// <summary>RotateEntity obj, -90, yaw, 0 at scale 0.27/2.5 (the collider carries the yaw).</summary>
    void PoseObj() => _obj.Basis = ModelBuilder.BlitzEuler(-90, 0, 0).Scaled(Vector3.One * (0.27f / 2.5f) * K);

    /// <summary>Lays Tint and Stoop on the model (call after adding to the tree).</summary>
    public void ApplyTint()
    {
        if (Tint is not { } c || _obj == null) return;
        var m = new StandardMaterial3D { BlendMode = BaseMaterial3D.BlendModeEnum.Mul, AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        if (_risen != null) return;   // (its own body has its own pallor, and its own height)
        foreach (var n in _obj.FindChildren("*", "GeometryInstance3D", true, false)) ((GeometryInstance3D)n).MaterialOverlay = m;
        if (Stoop != 1) _obj.Basis = _obj.Basis.Scaled(new Vector3(1.06f, Stoop, 1.06f));   // squat and broad
    }

    /// <summary>Whose body this is, and how they lay (RisenBody): "" for CB's own.</summary>
    public string Body = "", BodyLie = "";
    RisenBody? _risen; public RisenBody? Risen => _risen;
    /// <summary>Lies down over the corpse it gets up from (once, when it's made), in its first frame of getting up.</summary>
    public void LieOver(float floorY)
    {
        if (_risen == null) return; _yaw = 0; Rotation = Vector3.Zero; _anim?.SetFrame(400); if (_risen.Over(floorY) is not { } o) return;
        var at = o.at with { Y = floorY + 0.21f * K }; _yaw = o.yaw; Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0); GlobalPosition = at; Velocity = Vector3.Zero; DropSpeed = 0; State = 1; SetFrame(155);
    }
    public void SetFrame(float f) { Frame = f; _anim?.SetFrame(f); _risen?.Pose(f, IsDead); }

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
        var q = ScpcbD.Core.Ray.Q(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.CastClear(q);
    }

    readonly ScpPrey _prey = new("049-2");
    NpcHuman? _tgt;
    bool _led;
    /// <summary>Tests: who it's after (null: the player or no one) and whether SCP-049 is leading it.</summary>
    public string LeadInfo => $"led {_led} tgt {(_tgt != null ? _tgt.Name : "-")} chase {State2 > 0}";

    // (button doors, as SCP-049 opens them: it was a man, and its hands still know how; user 2027-01-01. Cards, codes and locks stop it)
    /// <summary>A shut button door right in front of it, between it and where it's going, though its path doesn't name it (some rooms' points, room3pit's,
    /// are linked past the door): opens it.</summary>
    void PressAhead(Vector3 me, Vector3 goal)
    {
        var to = (goal - me) with { Y = 0 }; if (to.LengthSquared() < 0.01f) return; to = to.Normalized();
        foreach (var d in Facility.Doors)
        {
            if (!IsInstanceValid(d) || d.Open || !d.ByButton) continue; var g = d.GlobalPosition; var off = new Vector3(g.X / K, g.Y / K, -g.Z / K) - me;
            if (Mathf.Abs(off.Y) > 0.6f || (off with { Y = 0 }).Length() is not (> 0.05f and < 0.8f) || (off with { Y = 0 }).Normalized().Dot(to) < 0.6f) continue;
            d.Use(null, false); return;
        }
    }
    internal string Why() => $"at {GlobalPosition} state {State} path {PathStatus} {PathLocation}/{_path.Length} timer {PathTimer:0} [{string.Join(" ", _path.Take(5).Select(w => w == null ? "-" : $"{w.G3:0.0}{(w.Door != null ? "D" : "")}"))}]";
    int _jam; Vector3 _jamAt;
    bool Shut(Waypoint w) => w.Door != null && Facility.DoorFor(w.Door) is { Open: false } d && d.IsElevatorDoor == 0 && !d.ByButton;
    /// <summary>At a doorway on its way: opens it. False: it can't, and looks for another way.</summary>
    bool Press(Waypoint w, Vector3 me)
    {
        if (w.Door == null || me.DistanceTo(w.B) >= 0.6f || Facility.DoorFor(w.Door) is not { Open: false } d || d.IsElevatorDoor != 0) return true;
        if (!d.ByButton) { PathStatus = 0; PathTimer = 70; return false; }
        d.Use(null, false); return true;
    }

    /// <summary>Walking after SCP-049 with nothing to go for: straight at it when it's in sight, else along the waypoints;
    /// stops about 1.8 units off.</summary>
    void FollowLeader(Vector3 me, Vector3 leadB)
    {
        _breath.Stop();
        float d = new Vector2(leadB.X - me.X, leadB.Z - me.Z).Length();
        float move = 0, prev = Frame;
        if (d > 1.8f)
        {
            if (Visible(leadB + new Vector3(0, 0.3f, 0), me + new Vector3(0, 0.3f, 0))) { PathStatus = 0; _yaw = CurveAngle(YawTo(me, leadB), _yaw, 25); }
            else
            {
                PathTimer -= 1;
                if (PathStatus != 1 && PathTimer <= 0)
                {
                    PathLocation = 0;
                    PathStatus = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(me, leadB + new Vector3(0, 0.1f, 0), _path, Visible, Shut, lifts: true); PressAhead(me, leadB);
                    PathTimer = 70 * 3;
                }
                if (PathStatus == 1 && PathLocation < 20 && _path[PathLocation] is { } w)
                {
                    _yaw = CurveAngle(YawTo(me, w.B), _yaw, 25);
                    if (Press(w, me) && me.DistanceTo(w.B) < 0.25f) PathLocation++;
                }
                else { PathStatus = 0; _yaw = CurveAngle(YawTo(me, leadB), _yaw, 25); }
            }
            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
            move = CurrSpeed;
            Animate(936, 1017, CurrSpeed * 60);
            if (CurrSpeed > 0.005f && ((prev < 977 && Frame >= 977) || (prev > 1010 && Frame < 940)))
                Sfx.Play3D(this, $"SFX\\Character\\MTF\\Step{Rand(1, 3)}.ogg", 8, Rnd(0.3f, 0.5f));
        }
        else { CurrSpeed = Units.CurveValue(0, CurrSpeed, 10); Animate(778, 926, 0.1f); }
        float ya = Mathf.DegToRad(_yaw + 90);
        DropSpeed = IsOnFloor() ? 0 : Mathf.Max(DropSpeed - 0.005f, -0.2f);
        Velocity = new Vector3(Mathf.Cos(ya) * move, DropSpeed, -Mathf.Sin(ya) * move) * K * 70f;
        NpcMotion.Slide(this);
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
    }

    void Hit(float prev, float at)
    {
        if (!(prev < at && Frame >= at)) return;
        var me = B; var pl = PB;
        if (_tgt != null && IsInstanceValid(_tgt) && !_tgt.IsDead)
        {
            var tb = _tgt.B + new Vector3(0, 0.3f, 0);
            if (me.DistanceTo(tb) >= 1.1f) return;
            Sfx.Play3D(_tgt, $"SFX\\Character\\D9341\\Damage{Rand(6, 9)}.ogg", 10);
            _tgt.Hurt(Rnd(22, 38));
            if (_tgt.IsDead) NpcHuman.WitnessKill(_tgt, this);
            return;
        }
        if (Shafts.Apart(me, pl) >= 1.1f) return;
        if (Mathf.Abs(Mathf.Wrap(YawTo(me, pl) - _yaw + 180, 0, 360) - 180) > 60) return;
        Sfx.Play2D(this, $"SFX\\Character\\D9341\\Damage{Rand(6, 9)}.ogg");
        Player.HurtBy(DeathKind.Zombie, GlobalPosition).Injuries += Rnd(0.4f, 1.0f);
        Player.DeathMsg = $"Subject D-9341. Cause of death: multiple lacerations and severe blunt force trauma caused by an instance of SCP-{Number}.";
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.NpcZombie");
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && RetargetPlayer) _pl = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl) ?? _pl;
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        using var __scp = NpcHuman.ScpScope();
        if (IsDead && CollisionLayer != 0) CollisionLayer = 0; // CB EntityType HIT_DEAD: only the map
        const float fps = 1f;
        var me = B; var pl = PB;
        // someone nearer than the player (user design 2026-12-10)
        // SCP-049 leads them (user 2026-12-16): whoever it's after, they're after; otherwise they keep a couple of metres
        // behind it. Only while it's near and on their floor - out of its reach they go about as before.
        var lead = ScpcbD.Game.Events.EventSystem.Current?.Scp049;
        Vector3? follow = null;
        (Vector3 b, Node? target)? ld = null;
        if (Leader != null) ld = Leader();
        else if (lead != null && IsInstanceValid(lead) && lead.IsInsideTree()) ld = (lead.B, lead.Target);
        if (ld is { } L && !IsDead && State >= 2)
        {
            var lb = L.b;
            if (Mathf.Abs(lb.Y - me.Y) < 2.5f && new Vector2(lb.X - me.X, lb.Z - me.Z).Length() < 25f)
            {
                if (L.target is NpcHuman lh && IsInstanceValid(lh) && !lh.IsDead && !lh.ScpProof) { _tgt = lh; _provoked = true; State2 = Mathf.Max(State2, 70 * 2); }
                else if (L.target is PlayerController) { _tgt = null; _provoked = true; State2 = Mathf.Max(State2, 70 * 2); }
                else { _tgt = null; if (State2 <= 0) follow = lb; }
                _led = true;
            }
            else _led = false;
        }
        else _led = false;
        if (!_led) _tgt = !IsDead && !(Passive && !_provoked) ? _prey.Pick(me, Shafts.Apart(me, pl), 8) : null;
        if (_tgt != null) pl = _tgt.B + new Vector3(0, 0.3f, 0);
        if (follow is { } fl) { FollowLeader(me, fl); return; }
        if (Mathf.Abs(pl.Y - me.Y) >= 4.0f) { Velocity = Vector3.Zero; return; }
        float prev = Frame, move = 0;
        if (!IsDead)
        {
            switch (State)
            {
                case 0:
                    Animate(719, 777, 0.2f, false);
                    if (Frame == 777 && Rand(1, 700) == 1 && Shafts.Apart(me, pl) < 5.0f) SetFrame(719);
                    break;
                case 1:
                    if (Frame >= 682) { Animate(926, 935, 0.3f, false); if (Frame == 935) State = 2; }
                    else Animate(155, 682, 1.5f, false);
                    break;
                case 2:
                    if (Passive && !_provoked)
                    {
                        if (HP < 100 || Shafts.Apart(me, pl) < 0.75f) { _provoked = true; State2 = 70 * 5; }
                        else { Animate(926, 935, 0.02f); _breath.Stop(); break; }
                    }
                    if (State3 < 0)
                    {
                        if (Shafts.Apart(me, pl) < 5.0f && Visible(pl, me)) State2 = 70 * 5;
                        State3 = 70 * 3;
                    }
                    else State3 -= fps;
                    if (State2 > 0)
                    {
                        if (!_breath.Playing) _breath.Play();
                        PathStatus = 0;
                        float dist = Shafts.Apart(me, pl);
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 30);
                        if (dist < 0.7f) { State = 3; SetFrame(Rand(1, 2) == 1 ? 2 : 66); }
                        else
                        {
                            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                            move = CurrSpeed;
                            Animate(936, 1017, CurrSpeed * 60);
                            // straight at them, but caught on a door frame or a corner: half a second without getting anywhere, and it takes the path
                            // round instead, before looking again
                            _jam = CurrSpeed > Speed * 0.5f && me.DistanceTo(_jamAt) < CurrSpeed * 0.2f ? _jam + 1 : 0;
                            if (_jam >= 35) { _jam = 0; State2 = 0; State3 = 70 * 3; PathTimer = 0; }
                        }
                        _jamAt = me;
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
                            if (Press(w, me) && me.DistanceTo(w.B) < 0.2f) PathLocation++;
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
                            PathStatus = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(me, pl + new Vector3(0, 0.1f, 0), _path, Visible, Shut, lifts: true); PressAhead(me, pl);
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
        if (new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f || Shafts.Steps(GlobalPosition)) DropSpeed = Mathf.Max(DropSpeed - 0.005f, -0.2f); else DropSpeed = 0;
        Velocity = new Vector3(Mathf.Cos(ya) * move, DropSpeed, -Mathf.Sin(ya) * move) * K * 70f;
        NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
    }
}
