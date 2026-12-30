using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The attack helicopter, ported from UpdateNPCs (Case NPCtypeApache). States: 0 idle, 1 circling
/// and watching for the player (within 30 x 30 x 20 units, in sight), 2 attacking the player
/// (hovers 8 above, closes to 6.5, fires inside 20 units when lined up), 3 the same against a
/// point (EnemyX/Y/Z; shots do no damage), 4 crashing toward EnemyX/Y/Z, 5 wrecked.
/// Kept in Blitz coordinates with a pitch/yaw/roll like CB's collider pivot.
/// </summary>
public partial class NpcApache : Node3D
{
    public NpcApache() => ScpNodes.Add(this);
    const float K = Units.BlitzToMeters;

    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    bool RetargetPlayer => true;
    public Facility Facility = null!;
    public int State;
    public float State2, CurrSpeed, Reload, PathTimer, EnemyX, EnemyY, EnemyZ;
    public int PathStatus;
    public float Pitch, Yaw, Roll;
    /// <summary>Collider position (Blitz units).</summary>
    public Vector3 B;
    /// <summary>The exit1 pivot whose distance sets the rotor volume (PlayerRoom\Objects[3]).</summary>
    public Vector3? VolumeRef;

    Node3D _obj = null!, _rotor = null!, _tail = null!;
    AudioStreamPlayer _sound = null!;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b) => Rng.Next(a, b + 1);

    public override void _Ready()
    {
        _obj = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\apache.b3d")) ?? new Node3D();
        AddChild(_obj);
        _rotor = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\apacherotor.b3d")) ?? new Node3D();
        _obj.AddChild(_rotor);
        foreach (int i in new[] { -1, 1 })
        {
            // two faint copies of the blades a few degrees apart: motion blur
            var r2 = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\apacherotor.b3d"));
            if (r2 == null) continue;
            r2.Rotation = new Vector3(0, Mathf.DegToRad(4f * i), 0);
            SetAlpha(r2, 0.5f);
            _rotor.AddChild(r2);
        }
        _tail = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\apacherotor2.b3d")) ?? new Node3D();
        _tail.Position = new Vector3(0, 2.15f, 5.48f); // (0, 2.15, -5.48) in the model's Blitz space
        _obj.AddChild(_tail);
        _sound = new AudioStreamPlayer();
        if (Sfx.Get("SFX\\Character\\Apache\\Propeller.ogg") is AudioStreamOggVorbis s) { s = (AudioStreamOggVorbis)s.Duplicate(); s.Loop = true; _sound.Stream = s; }
        AddChild(_sound);
        Pose();
    }

    static void SetAlpha(Node n, float a)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                if (mi.Mesh.SurfaceGetMaterial(s) is StandardMaterial3D m)
                {
                    var c = (StandardMaterial3D)m.Duplicate();
                    c.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                    c.AlbedoColor = new Color(c.AlbedoColor, a);
                    mi.SetSurfaceOverrideMaterial(s, c);
                }
        foreach (var c in n.GetChildren()) SetAlpha(c, a);
    }

    Basis Rot => ModelBuilder.BlitzEuler(Pitch, Yaw, Roll);
    static Vector3 ToB(Vector3 g) => new(g.X, g.Y, -g.Z);

    /// <summary>MoveEntity collider, x, y, z along its own axes (Blitz units).</summary>
    void Move(float x, float y, float z) => B += ToB(Rot * new Vector3(x, y, -z));

    void Pose()
    {
        GlobalPosition = Units.FromBlitz(B.X, B.Y, B.Z);
        Basis = Rot.Scaled(Vector3.One * 0.6f * K);
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float PitchTo(Vector3 from, Vector3 to) => -Mathf.RadToDeg(Mathf.Atan2(to.Y - from.Y, new Vector2(to.X - from.X, to.Z - from.Z).Length()));
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;

    bool Visible(Vector3 a, Vector3 b) =>
        GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(Units.FromBlitz(a.X, a.Y, a.Z), Units.FromBlitz(b.X, b.Y, b.Z), 1,
            new Godot.Collections.Array<Rid> { Player.GetRid() }));

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.NpcApache");
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && RetargetPlayer) _pl = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl) ?? _pl;
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        const float fps = 1f;
        var pl = Player.GlobalPosition / K * new Vector3(1, 1, -1) + new Vector3(0, 0.3f, 0);
        float dist = B.DistanceTo(pl);
        if (dist < 60)
        {
            float vol = VolumeRef is { } v ? Mathf.Clamp(B.DistanceTo(v) / (8000 * 8f / 2048f), 0, 1) : 1;
            if (!_sound.Playing) _sound.Play();
            _sound.VolumeDb = Mathf.LinearToDb(Mathf.Max(vol * (1 - dist / 25f), 0.0001f));
        }
        else _sound.Stop();

        if (State <= 3 || (State == 4 && State2 < 300))
        {
            _rotor.RotateY(Mathf.DegToRad(20 * fps));
            _tail.RotateX(Mathf.DegToRad(20 * fps));
        }

        switch (State)
        {
            case 0: case 1:
                if (State == 1 && Mathf.Abs(pl.X - B.X) < 30 && Mathf.Abs(pl.Z - B.Z) < 30 && Mathf.Abs(pl.Y - B.Y) < 20
                    && Rand(1, 20) == 1 && Visible(pl, B))
                {
                    State = 2;
                    Sfx.Play3D(this, "SFX\\Alarm\\Alarm3.ogg", 50);
                }
                break;
            case 2: case 3:
            {
                var target = State == 2 ? pl : new Vector3(EnemyX, EnemyY, EnemyZ);
                if (Mathf.Abs(target.X - B.X) < 55 && Mathf.Abs(target.Z - B.Z) < 55 && Mathf.Abs(target.Y - B.Y) < 20)
                {
                    Pitch = CurveAngle(Mathf.Min(Mathf.Wrap(PitchTo(B, target), 0, 360), 40), Pitch, 40);
                    Yaw = CurveAngle(YawTo(B, target), Yaw, 90);
                    B.Y = Units.CurveValue(target.Y + 8, B.Y, 70);
                    float d = new Vector2(target.X - B.X, target.Z - B.Z).Length();
                    CurrSpeed = Units.CurveValue(Mathf.Min(d - 6.5f, 6.5f) * 0.008f, CurrSpeed, 50);
                    Move(0, 0, CurrSpeed * fps);
                    if (PathTimer == 0) { PathStatus = Visible(B, target) ? 1 : 0; PathTimer = Rand(100, 200); }
                    else PathTimer = Mathf.Min(PathTimer - fps, 0);
                    if (PathStatus == 1)
                    {
                        Roll = CurveAngle(0, Roll, 40);
                        if (Reload <= 0 && d < 20)
                        {
                            // gun under the nose, pointed at the target, fires when within 10 degrees
                            var gun = B + ToB(Rot * new Vector3(0, 8.87f * (0.21f / 9f), -8.87f * (1.7f / 9f)));
                            if (Mathf.Wrap(YawTo(gun, target) - Yaw, 0, 360) < 10)
                            {
                                Sfx.Play3D(this, "SFX\\General\\Gunshot2.ogg", 20);
                                if (State == 2)
                                {
                                    string gate = WorldState.EscapeGate != "" ? WorldState.EscapeGate : Facility.PlayerRoom?.Template.Name == "exit1" ? "B" : "A";
                                    string msg = $"\"CH-2 to control. Shot down a runaway Class D at Gate {gate}.\"";
                                    Player.Shot((10 / d) * (1 / d), false, msg, GlobalPosition);
                                }
                                Reload = 5;
                            }
                        }
                    }
                    else Roll = CurveAngle(-20, Roll, 40);
                    Move(-Roll * 0.002f, 0, 0);
                    Reload -= fps;
                }
                break;
            }
            case 4:
                if (State2 < 300)
                {
                    Yaw -= fps * 7;
                    State2 += fps * 0.3f;
                    var target = new Vector3(EnemyX, EnemyY, EnemyZ);
                    var dir = (target - B).Normalized();
                    B += dir * fps * 0.001f * State2;
                    if (B.DistanceTo(target) < 0.3f)
                    {
                        Player.CameraShake = Mathf.Max(Player.CameraShake, 3.0f);
                        Sfx.Play2D(this, $"SFX\\Character\\Apache\\Crash{Rand(1, 2)}.ogg");
                        State = 5;
                    }
                }
                break;
        }
        Pose();
    }
}
