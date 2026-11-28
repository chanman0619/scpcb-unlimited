using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-106, ported from UpdateNPCs (NPCs.bb, Case NPCtypeOldMan). Per 70 Hz tick, Blitz units.
///  - Idles far below the map while State &gt; 0 (counting down from InitNewGame's
///    70*60*Rand(12,17), i.e. 12-17 minutes), then rises out of the floor at the player
///    (frames 110-259) with a corrosion decal and the decay sound.
///  - Chases: straight at the player when visible, far (&gt; 25), or without a path; otherwise
///    along FindPath's waypoint route (re-planned every 10 s). Walk cycle 284-333, idle 334-494.
///  - Inside 0.8 units it grabs (frames 105-110); at frame 110 the player collapses and is taken
///    to the pocket dimension 250 ticks later.
///  - Teleports behind the player when out of sight and &gt; 10 away (every ~5 s on Euclid),
///    and gives up (back under the map) after ~50 s of chasing unseen.
/// Like CB it resets its collider every tick, so it passes through walls and doors.
/// </summary>
public partial class Npc106 : Node3D
{
    const float K = Units.BlitzToMeters;

    public PlayerController Player = null!;
    public Facility Facility = null!;
    public System.Action? OnCatch;

    /// <summary>CB n\Idle: an event drives position and animation (pocket dimension).</summary>
    public bool Idle;
    public float Yaw { get => _yaw; set => _yaw = value; }
    public void AnimateExt(float start, float quit, float speed, bool loop = true) => Animate(start, quit, speed, loop);
    public float State, State3, Speed = 0.012f, CurrSpeed, Frame = 110, PrevY, Reload, PathTimer;
    public int PathStatus, PathLocation;
    readonly Waypoint?[] _path = new Waypoint?[20];
    ulong _lastSeen;
    float _yaw; // Blitz yaw of the collider

    Node3D _obj = null!;
    ModelAnimator? _anim;
    MeshInstance3D _eyes = null!;
    AudioStreamPlayer3D _breath = null!;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b = 0) => a + (float)Rng.NextDouble() * (b - a);

    public Vector3 B { get => new(Position.X / K, Position.Y / K, -Position.Z / K); set => Position = new Vector3(value.X, value.Y, -value.Z) * K; }
    Vector3 PB => new(Player.GlobalPosition.X / K, Player.GlobalPosition.Y / K, -Player.GlobalPosition.Z / K);

    public override void _Ready()
    {
        Speed *= ScpcbD.Core.Difficulty.SpeedMult; // NPCSpeedChange
        var path = GamePaths.Resolve("GFX\\npcs\\106_2.b3d");
        _obj = ModelBuilder.Instantiate(path) ?? new Node3D();
        _obj.Scale = Vector3.One * (0.25f / 2.2f) * K; // NPCs.ini scale / 2.2
        AddChild(_obj);
        if (ModelBuilder.GetData(path) is { } md) _anim = ModelAnimator.For(_obj, md);

        // obj2: the glowing eyes seen beyond the fog (0.03-scale sprite, additive).
        _eyes = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.06f, 0.06f) * K },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\npcs\\oldmaneyes.jpg")),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                DisableFog = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
            Visible = false,
        };
        AddChild(_eyes);

        _breath = new AudioStreamPlayer3D { Stream = Sfx.Get("SFX\\SCP\\106\\Breathing.ogg"), MaxDistance = 8 * K, UnitSize = 3, VolumeDb = Mathf.LinearToDb(0.8f), AttenuationFilterCutoffHz = 20500 };
        if (_breath.Stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        AddChild(_breath);
        SetFrame(110);
    }

    void SetFrame(float f) { if (Mathf.Abs(Frame - f) < 0.001f && _anim?.Frame >= 0) return; Frame = f; _anim?.SetFrame(f); }

    /// <summary>AnimateNPC(n, start, quit, speed, loop).</summary>
    void Animate(float start, float quit, float speed, bool loop = true)
    {
        float t;
        if (speed > 0)
        {
            t = Mathf.Max(Mathf.Min(Frame + speed, quit), start);
            if (loop && t >= quit) t = start;
        }
        else
        {
            if (start < quit) (start, quit) = (quit, start);
            if (loop) { t = Frame + speed; if (t < quit) t = start; else if (t > start) t = quit; }
            else t = Mathf.Max(Mathf.Min(Frame + speed, start), quit);
        }
        SetFrame(t);
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float CurveAngle(float target, float old, float smooth)
    {
        float diff = Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f;
        return old + diff / smooth;
    }

    bool InView(Vector3 godot) => Player.Camera.IsPositionInFrustum(godot);

    bool Visible(Vector3 aB, Vector3 bB)
    {
        var q = PhysicsRayQueryParameters3D.Create(new Vector3(aB.X, aB.Y, -aB.Z) * K, new Vector3(bB.X, bB.Y, -bB.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    void MoveForward(float d)
    {
        float a = Mathf.DegToRad(_yaw + 90f);
        B += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d;
    }

    string RoomName => Facility.PlayerRoom?.Template.Name ?? "";

    public override void _PhysicsProcess(double delta)
    {
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Npc106", __t);
    }

    void PhysicsBody(double delta)
{
        const float fps = 1f;
        if (Idle) { Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0); _eyes.Visible = false; if (_breath.Playing) _breath.Stop(); return; }
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        string room = RoomName;
        bool attacking = State <= 0;

        if (attacking)
        {
            if (me.Y < pl.Y - 20f - 0.55f)
            {
                // Rise out of the floor under the player, the corrosion spreading where it comes up.
                if (Facility.PlayerRoom is not { Template.DisableDecals: true })
                    Decals.Spawn(GetParent(), 0, new Vector3(pl.X, 0.01f, pl.Z), 90, Rand(0, 360), 0, 0.05f, 0.8f)?.Grow(0.001f);
                PrevY = pl.Y;
                SetFrame(110);
                if (room != "coffin") B = new Vector3(pl.X, pl.Y - 15, pl.Z);
                Sfx.Play2D(this, "SFX\\SCP\\106\\Decay0.ogg");
                me = B; dist = me.DistanceTo(pl);
            }
            if (Rand(500) == 1) Sfx.Play3D(this, $"SFX\\SCP\\106\\Corrosion{Rand(0, 2) + 1}.ogg");
            if (!_breath.Playing) _breath.Play();

            if (State > -10)
            {
                if (Frame < 259)
                {
                    B = new Vector3(me.X, PrevY - 0.15f, me.Z);
                    _yaw = Units.CurveValue(YawTo(me, pl), _yaw, 100f);
                    Animate(110, 259, 0.15f, false);
                }
                else State = -10;
            }
            else
            {
                bool visible = dist < 8 && Visible(me + new Vector3(0, 0.3f, 0), pl);
                if (visible)
                {
                    if (room != "gatea") PathTimer = 0;
                    if (InView(GlobalPosition + Vector3.Up)) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A106);
                    if (InView(GlobalPosition + Vector3.Up) && Time.GetTicksMsec() - _lastSeen > 60000)
                    {
                        Sfx.Play2D(this, "SFX\\Horror\\Horror6.ogg");
                        _lastSeen = Time.GetTicksMsec();
                    }
                }
                else State -= fps;

                if (dist > 0.8f)
                {
                    if ((dist > 25 || room == "pocketdimension" || visible || PathStatus != 1) && room != "gatea")
                    {
                        if (dist > 40 || room == "pocketdimension") B += new Vector3(0, ((pl.Y - 0.14f) - me.Y) / 50f, 0);
                        CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                        if (Player.KillTimer >= 0) WalkCycle(); else CurrSpeed = 0;
                        PathTimer = Mathf.Max(PathTimer - fps, 0);
                        if (PathTimer <= 0) { PathStatus = FindPath(pl); PathTimer = 70 * 10; }
                    }
                    else
                    {
                        if (PathTimer <= 0) { PathStatus = FindPath(pl); PathTimer = 70 * 10; CurrSpeed = 0; }
                        else
                        {
                            PathTimer = Mathf.Max(PathTimer - fps, 0);
                            if (PathStatus == 2) CurrSpeed = 0;
                            else if (PathStatus == 1)
                            {
                                while (_path[PathLocation] == null)
                                {
                                    if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; break; }
                                    PathLocation++;
                                    if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; break; }
                                }
                                if (PathStatus == 1 && _path[PathLocation] is { } w)
                                {
                                    B += new Vector3(0, ((w.B.Y - 0.11f) - me.Y) / 50f, 0);
                                    float d2 = me.DistanceTo(w.B);
                                    _yaw = CurveAngle(YawTo(me, w.B), _yaw, Mathf.Min(20f, d2 * 10f));
                                    CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 10);
                                    WalkCycle();
                                    if (d2 < 0.2f) PathLocation++;
                                }
                            }
                            else
                            {
                                if (State3 == 0) Animate(334, 494, 0.3f);
                                CurrSpeed = Units.CurveValue(0, CurrSpeed, 10);
                            }
                        }
                    }
                }
                else if (room != "gatea")
                {
                    CurrSpeed = dist > 0.5f ? Units.CurveValue(Speed * 2.5f, CurrSpeed, 10) : 0;
                    Animate(105, 110, 0.15f, false);
                    if (Player.KillTimer >= 0 && Player.FallTimer >= 0)
                    {
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                        if (Mathf.CeilToInt(Frame) == 110)
                        {
                            Sfx.Play2D(this, "SFX\\Character\\D9341\\Damage2.ogg");
                            Sfx.Play2D(this, "SFX\\Horror\\Horror5.ogg");
                            if (room == "pocketdimension")
                                Player.Kill("Subject D-9341. Body partially decomposed by what is assumed to be SCP-106's \"corrosion\" effect. Body disposed of via incineration.");
                            else
                            {
                                Sfx.Play2D(this, "SFX\\SCP\\106\\Laugh.ogg");
                                Player.Fall();
                            }
                        }
                    }
                }
            }

            MoveForward(CurrSpeed * fps);

            if (State <= Rand(-3500, -3000) && !InView(GlobalPosition + Vector3.Up) && dist > 5)
            {
                State = Rand(22000, 27000);
                B = new Vector3(0, 500, 0);
            }
            if (Player.FallTimer < -250f)
            {
                OnCatch?.Invoke(); // MoveToPocketDimension
                State = 250;
            }
            if (Reload == 0 && dist > 10 && room != "pocketdimension" && room != "gatea" && State < -5 && !InView(GlobalPosition + Vector3.Up))
            {
                // Pick 5 units behind the player; appear there, facing them, 2 units further back.
                var back = Player.GlobalBasis.Z.Normalized();
                var from = Player.GlobalPosition;
                var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + back * 5 * K, 1 | DoorNode.DoorLayer));
                if (hit.Count > 0)
                {
                    var hp = (Vector3)hit["position"];
                    B = new Vector3(hp.X / K, hp.Y / K, -hp.Z / K);
                    _yaw = YawTo(B, pl);
                    MoveForward(-2);
                    Sfx.Play3D(this, "SFX\\SCP\\106\\Laugh.ogg");
                    Sfx.Play3D(this, $"SFX\\SCP\\106\\WallDecay{Rand(0, 2) + 1}.ogg");
                    PathTimer = 0;
                    Reload = 70 * 10f / (ScpcbD.Core.Difficulty.Other + 1);
                }
            }
            Reload = Mathf.Max(0, Reload - fps);
        }
        else
        {
            // Idling under the map.
            if (_breath.Playing) _breath.Stop();
            CurrSpeed = 0;
            B += new Vector3(0, ((pl.Y - 30) - me.Y) / 200f, 0);
            Frame = 110;
            if (Facility.PlayerRoom is { } pr && !pr.Template.DisableDecals && pr.Template.Name != "gatea") State -= fps * (1 + ScpcbD.Core.Difficulty.Aggressive);
        }

        // obj follows the collider (0.15 lower), turned to its yaw; the eyes sit at its head.
        _obj.Position = new Vector3(0, -0.15f * K, 0);
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
        // RotateEntity obj2, yaw-180; MoveEntity obj2, 0, 8.6*0.11, -1.5*0.11 => 0.165 ahead of the head.
        _eyes.Position = _obj.Position + new Vector3(0, 8.6f * 0.11f * K, -1.5f * 0.11f * K);
        float fogFar = 6f * 1.5f; // CameraFogFar * LightVolume (approx.)
        if (!attacking || room == "pocketdimension" || room == "gatea" || dist < fogFar * 0.6f) _eyes.Visible = false;
        else
        {
            _eyes.Visible = true;
            ((StandardMaterial3D)_eyes.MaterialOverride).AlbedoColor = new Color(1, 1, 1, Mathf.Min(dist - fogFar * 0.6f, 1f));
        }
    }

    void WalkCycle()
    {
        float prev = Frame;
        Animate(284, 333, CurrSpeed * 43);
        if ((prev <= 286 && Frame > 286) || (prev <= 311 && Frame > 311))
            Sfx.Play3D(this, $"SFX\\Step\\StepPD{Rand(0, 2) + 1}.ogg", 6f, Rnd(0.8f, 1f));
    }

    int FindPath(Vector3 targetB)
    {
        PathLocation = 0;
        var graph = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState);
        return graph.FindPath(B, targetB, _path, (a, b) => Visible(a, b));
    }
}
