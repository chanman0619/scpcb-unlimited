using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-096, ported from UpdateNPCs (NPCs.bb, Case NPCtype096). Per 70 Hz tick, Blitz units.
/// States: 0 sitting and crying (936-1263; sometimes stands up into state 5), 1-3 triggered
/// (get up, panic ~60 s - CB: 18 s), 4 chase (run 907-935, attack 2-193 inside 2.8 units, kill inside 1),
/// 5 wandering (walk 1383-1456 / idle 423-471). Seeing its face (it faces you, it is on screen,
/// in sight, your eyes open) triggers it. While chasing unseen it follows waypoint paths and
/// throws doors open on the way.
/// </summary>
public partial class Npc096 : CharacterBody3D
{

    const float K = Units.BlitzToMeters;

    public PlayerController Player = null!;
    public Facility Facility = null!;

    public int State;
    public float State2, State3, Speed = 0.09f, CurrSpeed, Frame, Angle, DropSpeed, PathTimer;
    public int PathStatus, PathLocation;
    ulong _state3Ms;
    bool _lastSeen;
    float _yaw;
    readonly Waypoint?[] _path = new Waypoint?[21];   // Blitz WayPoints[20]: 21 slots (0..20); CB steps to 20 before resetting

    Node3D _obj = null!;
    ModelAnimator? _anim;
    AudioStreamPlayer3D _voice = null!;
    AudioStreamPlayer? _chase;
    string _voiceFile = "";
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    public float Yaw { get => _yaw; set => _yaw = value; }

    // ---- approved adjustments (user 2026-12-17): screens and photos trigger it, ~60 s panic, unstoppable, sits after a kill,
    // and (with its annex cell in the map) it starts in its steel cube instead of CB's random rooms
    /// <summary>Its annex cell is in the map and holds it: CB's random-room spawns (lockroom096, 096spawn, room2servers) stay off.</summary>
    public static bool Celled;
    public static readonly System.Collections.Generic.List<Npc096> All = new();
    public override void _EnterTree() => All.Add(this);
    public override void _ExitTree() => All.Remove(this);
    float _sitT;
    const float PanicTicks = 70 * 60;   // lore: one to two minutes (CB: 18 s)
    // CB's 096Angered.ogg (35.8 s) was timed to CB's 18 s panic: its scream comes ~28 s in. Re-cut (tools/annex_assets/sfx096.py)
    // into a stretched crying body and the closing tail, which starts 6.5 s before the charge so the scream lands on it
    // (user 2026-12-17: "the audio sorta doesnt match up with 60 seconds")
    static readonly string AngeredBody = ScpcbD.Annex.AnnexMesh.AssetPath("angered096_body.wav"), AngeredTail = ScpcbD.Annex.AnnexMesh.AssetPath("angered096_tail.wav");
    const float TailLead = 70 * 6.5f;
    static readonly bool Log096 = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0;

    Vector3 FaceDir { get { float ya = Mathf.DegToRad(_yaw + 90); return new Vector3(Mathf.Cos(ya), 0, -Mathf.Sin(ya)); } }
    Vector3 HeadGlobal => GlobalPosition + Vector3.Up * 1.6f;

    /// <summary>Its face is turned toward this point (within 70 degrees) with nothing in between.</summary>
    public bool FaceToward(Vector3 eye)
    {
        var to = eye - HeadGlobal; to.Y = 0;
        if (to.LengthSquared() < 0.01f || Mathf.RadToDeg(to.AngleTo(FaceDir)) > 70) return false;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(eye, HeadGlobal, 1 | DoorNode.DoorLayer));
        return hit.Count == 0;
    }

    /// <summary>A camera feed shows its face on a screen the player is looking at (eyes open, close enough to make it out).</summary>
    bool SeenOnScreen()
    {
        if (Engine.GetPhysicsFrames() % 10 != 5) return false;
        float bt = Player.BlinkTimer;
        if (!(bt < -16 || bt > -6)) return false;
        var cam = Player.Camera;
        foreach (var sc in SecurityCam.All)
        {
            if (!IsInstanceValid(sc) || sc.FeedEye is not { } eye || sc.ScreenGlobal is not { } scr || !sc.ScreenOn) continue;
            if (scr.DistanceTo(cam.GlobalPosition) > 6 || !cam.IsPositionInFrustum(scr)) continue;
            if (!sc.FeedShows(HeadGlobal) || !FaceToward(eye)) continue;
            var los = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(cam.GlobalPosition, scr, 1 | DoorNode.DoorLayer));
            if (los.Count > 0 && ((Vector3)los["position"]).DistanceTo(scr) > 0.3f) continue;
            GD.Print("[096] face seen on a monitor");
            return true;
        }
        return false;
    }

    /// <summary>The player looked at a photograph with its face in it (SCP-105's Polaroids).</summary>
    public void SeenInPicture()
    {
        if (State is not (0 or 5)) return;
        Target = null;
        if (State == 0) Trigger(1, 194); else Trigger(2, Frame >= 422 ? 677 : -1);
        GD.Print("[096] face seen in a photograph");
    }

    /// <summary>Breaks through every door it reaches while chasing: heavy, checkpoint, gate, locked or not.</summary>
    void BreakDoors()
    {
        if (Engine.GetPhysicsFrames() % 4 != 0) return;
        foreach (var d in Facility.Doors)
        {
            if (!IsInstanceValid(d) || d.Open || d.GlobalPosition.DistanceTo(GlobalPosition) > 1.6f) continue;
            d.Locked = false; d.Open = true; d.FastOpen = 1;
            Sfx.Play3D(d, "SFX\\Door\\DoorOpenFast.ogg");
        }
    }
    /// <summary>n\Target: an NPC 096 goes after instead of the player (the room2servers guard).</summary>
    public NpcHuman? Target;
    public bool LastSeen { get => _lastSeen; set => _lastSeen = value; }
    public void AnimateExt(float start, float quit, float speed, bool loop = true) => Animate(start, quit, speed, loop);
    public void SetFrameExt(float f) => SetFrame(f);
    public void Turn(float deg) => _yaw += deg;
    public void MoveForward(float d) { float a = Mathf.DegToRad(_yaw + 90); var b = B + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d; GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K; }
    Vector3 B => new(GlobalPosition.X / K, GlobalPosition.Y / K, -GlobalPosition.Z / K);
    Vector3 PB => new(Player.GlobalPosition.X / K, Player.GlobalPosition.Y / K, -Player.GlobalPosition.Z / K);
    public void PlaceAt(Vector3 b) { GlobalPosition = new Vector3(b.X, b.Y, -b.Z) * K; Velocity = Vector3.Zero; DropSpeed = 0; }

    public override void _Ready()
    {
        Speed *= ScpcbD.Core.Difficulty.SpeedMult; // NPCSpeedChange
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.26f * K } });
        // his body above the sphere (user report 2026-12-12: "096 can walk into walls and onto anything ...
        // he was able to walk onto the windows in the server room"): a capsule from the sphere's middle up to
        // his head, so a ledge with glass or wall above it blocks him instead of being ridden up as a slope,
        // and his torso can't push through walls
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.7f }, Position = new Vector3(0, 0.85f, 0) });
        CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer | 4; // map, doors, the player (CB HIT_PLAYER vs HIT_PLAYER)
        FloorMaxAngle = Mathf.DegToRad(60);
        var path = GamePaths.Resolve("GFX\\npcs\\scp096.b3d");
        _obj = ModelBuilder.Instantiate(path) ?? new Node3D();
        _obj.Scale = Vector3.One * (0.6f / 3.0f) * K; // NPCs.ini scale / 3
        _obj.Position = new Vector3(0, -0.03f * K, 0);
        AddChild(_obj);
        if (ModelBuilder.GetData(path) is { } md) _anim = ModelAnimator.For(_obj, md);
        _voice = new AudioStreamPlayer3D { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled };
        AddChild(_voice);
        SetFrame(936);
    }

    void SetFrame(float f) { Frame = f; _anim?.SetFrame(f); }

    void Animate(float start, float quit, float speed, bool loop = true)
    {
        float t = Mathf.Max(Mathf.Min(Frame + speed, quit), start);
        if (loop && t >= quit) t = start;
        SetFrame(t);
    }

    /// <summary>StreamSound + UpdateStreamSoundOrigin: a looping voice that fades linearly to its range.</summary>
    void Voice(string file, float range, float dist)
    {
        if (_voiceFile != file)
        {
            _voiceFile = file;
            _voice.Stop();
            var s = file == "" ? null : Sfx.Get(file);
            if (s is AudioStreamOggVorbis o) { o = (AudioStreamOggVorbis)o.Duplicate(); o.Loop = true; s = o; }
            else if (s is AudioStreamWav w && file == AngeredBody)
            {
                // the re-cut panic music loops back into its crying section, not the intro
                w = (AudioStreamWav)w.Duplicate(); w.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                w.LoopBegin = (int)(20.5f * w.MixRate); w.LoopEnd = (int)(w.GetLength() * w.MixRate); s = w;
            }
            _voice.Stream = s;
            if (s != null) _voice.Play();
            if (Log096 && file != "") GD.Print($"[096] music {System.IO.Path.GetFileName(file)} at panic {State2 / 70:0.0}s");
        }
        if (_voice.Playing) _voice.VolumeDb = Mathf.LinearToDb(Mathf.Max(1f - dist / range, 0.0001f));
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;

    bool Visible(Vector3 a, Vector3 b)
    {
        var q = ScpcbD.Core.Ray.Q(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    /// <summary>Its face is seen: it faces the player within +-limit degrees, the point is on
    /// screen, there is a line of sight, and the player's eyes are open.</summary>
    bool FaceSeen(float limit, Vector3 projectPointB)
    {
        float delta = Mathf.Wrap(YawTo(B, PB) - _yaw, 0f, 360f);
        if (!(delta < limit || delta > 360 - limit)) return false;
        var cam = Player.Camera;
        var g = new Vector3(projectPointB.X, projectPointB.Y, -projectPointB.Z) * K;
        if (cam.IsPositionBehind(g)) return false;
        var sp = cam.UnprojectPosition(g);
        var vs = GetViewport().GetVisibleRect().Size;
        if (sp.X <= 0 || sp.X >= vs.X || sp.Y <= 0 || sp.Y >= vs.Y) return false;
        if (!Visible(PB, B)) return false;
        float bt = Player.BlinkTimer;
        return bt < -16 || bt > -6;
    }

    /// <summary>Someone of the population looking it in the face (not one who knows better).</summary>
    NpcHuman? NpcSawFace()
    {
        if (ScpPrey.Off || Engine.GetPhysicsFrames() % 10 != 0) return null;
        float ya = Mathf.DegToRad(_yaw + 90);
        var h = NpcHuman.SeesFaceOf(this, new Vector3(Mathf.Cos(ya), 0, -Mathf.Sin(ya)));
        if (h != null && (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--preylog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--learnlog") >= 0)) GD.Print($"[PREY] {h.Name} ({h.Role}) saw SCP-096's face");
        return h;
    }

    void Trigger(int newState, float frame)
    {
        Sfx.Play2D(this, "SFX\\SCP\\096\\Triggered.ogg");
        Voice("", 1, 0);
        if (frame >= 0) SetFrame(frame);
        State = newState;
        State3 = 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Npc096");
        using var __scp = NpcHuman.ScpScope();
        const float fps = 1f;
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        float move = 0;
        if (_sitT > 0) _sitT -= fps;

        switch (State)
        {
            case 0:
                if (dist >= 8 && NpcSawFace() is { } h0) { Target = h0; Trigger(1, 194); break; }
                if (dist < 8)
                {
                    ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A096);
                    Voice("SFX\\Music\\096.ogg", 8, dist);
                    if (State3 == -1)
                    {
                        Animate(936, 1263, 0.1f, false);
                        if (Frame >= 1262.9f) { State = 5; State3 = 0; SetFrame(312); }
                    }
                    else
                    {
                        Animate(936, 1263, 0.1f);
                        if (State3 < 70 * 6) State3 += fps;
                        else State3 = _sitT <= 0 && Rand(1, 5) == 1 ? -1 : 70 * Rand(0, 3);
                    }
                    if (FaceSeen(90, me + new Vector3(0, 0.25f, 0))) { Target = null; Trigger(1, 194); }
                    else if (NpcSawFace() is { } h) { Target = h; Trigger(1, 194); }
                }
                if (State == 0 && SeenOnScreen()) { Target = null; Trigger(1, 194); }
                break;

            case 1: case 2: case 3:
                Voice(State == 3 && State2 > PanicTicks - TailLead ? AngeredTail : AngeredBody, 10, dist);
                if (State == 1)
                {
                    if (Frame < 312) { Animate(193, 311, 0.3f, false); if (Frame > 310.9f) { State = 2; SetFrame(737); } }
                    else if (Frame <= 422) { Animate(312, 422, 0.3f, false); if (Frame > 421.9f) SetFrame(677); }
                    else { Animate(677, 736, 0.3f, false); if (Frame > 735.9f) { State = 2; SetFrame(737); } }
                }
                else if (State == 2)
                {
                    Animate(737, 822, 0.3f, false);
                    if (Frame >= 822) { State = 3; State2 = 0; }
                }
                else
                {
                    State2 += fps;
                    if (State2 > PanicTicks)
                    {
                        Animate(823, 847, Speed * 8, false);
                        if (Frame > 846.9f) { State = 4; Voice("", 1, 0); }
                    }
                    else Animate(737, 822, 0.3f);
                }
                break;

            case 4:
                BreakDoors();
                if (Target != null && !IsInstanceValid(Target)) Target = null;
                if (Target != null) { pl = Target.B; dist = me.DistanceTo(pl); }
                else Voice("SFX\\SCP\\096\\Scream.ogg", 7.5f, dist);
                if (Target == null && _chase == null)
                {
                    _chase = new AudioStreamPlayer();
                    if (Sfx.Get("SFX\\Music\\096Chase.ogg") is AudioStreamOggVorbis cs) { cs = (AudioStreamOggVorbis)cs.Duplicate(); cs.Loop = true; _chase.Stream = cs; }
                    AddChild(_chase);
                    _chase.Play();
                }
                if (_chase != null) _chase.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(8f - dist, 0.6f, 1f));
                if (Player.KillTimer >= 0)
                {
                    if (Time.GetTicksMsec() > _state3Ms)
                    {
                        _lastSeen = Visible(pl, me);
                        _state3Ms = Time.GetTicksMsec() + 3000;
                    }
                    if (_lastSeen)
                    {
                        PathTimer = Mathf.Max(70 * 3, PathTimer);
                        PathStatus = 0;
                        if (dist < 2.8f || Frame < 150)
                        {
                            if (Frame > 193) SetFrame(2);
                            Animate(2, 193, 0.7f);
                            if (dist > 1.0f) CurrSpeed = Units.CurveValue(Speed * 2.0f, CurrSpeed, 15);
                            else if (Target == null)
                            {
                                CurrSpeed = 0;
                                Sfx.Play2D(this, "SFX\\Character\\D9341\\Damage5.ogg");
                                Player.CameraShake = 30;
                                Player.KillAs(DeathKind.Rage, GlobalPosition, "A large amount of blood found in [DATA REDACTED]. DNA indentified as Subject D-9341. Most likely [DATA REDACTED] by SCP-096.");
                            }
                            else if (Target.Autonomous && !Target.IsDead)
                            {
                                // someone of the population who saw its face (user design 2026-12-10)
                                CurrSpeed = 0;
                                ScpPrey.Kill(Target, this, "SFX\\SCP\\096\\Scream.ogg", "saw SCP-096's face");
                                // it sits down where it is for several minutes, crying, then goes docile again
                                Target = null; State = 0; State2 = 0; State3 = 0; SetFrame(936);
                                _sitT = 70 * Rnd(150, 300);
                                Voice("", 1, 0);
                                if (_chase != null) { _chase.QueueFree(); _chase = null; }
                            }
                            else CurrSpeed = 0;
                            _yaw = YawTo(me, pl);
                        }
                        else
                        {
                            _yaw = CurveAngle(YawTo(me, pl), _yaw, 5);
                            if (Frame > 847) CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                            if (Frame < 906) Animate(737, 906, Speed * 8, false);
                            else Animate(907, 935, CurrSpeed * 8);
                        }
                        move = CurrSpeed * fps;
                    }
                    else if (PathStatus == 1)
                    {
                        if (_path[PathLocation] == null)
                        {
                            if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; }
                            else PathLocation++;
                        }
                        else
                        {
                            var w = _path[PathLocation]!;
                            _yaw = CurveAngle(YawTo(me, w.B), _yaw, 5);
                            if (Frame > 847) CurrSpeed = Units.CurveValue(Speed * 1.5f, CurrSpeed, 15);
                            move = CurrSpeed * fps;
                            if (Frame < 906) Animate(737, 906, Speed * 8, false);
                            else Animate(907, 935, CurrSpeed * 8);
                            float d2 = me.DistanceTo(w.B);
                            if (d2 < 0.8f)
                            {
                                if (w.Door != null && Facility.DoorFor(w.Door) is { } door && !door.Open)
                                {
                                    door.Open = true; door.FastOpen = 1;
                                    Sfx.Play3D(door, "SFX\\Door\\DoorOpenFast.ogg");
                                }
                                if (d2 < 0.7f) PathLocation++;
                            }
                        }
                    }
                    else
                    {
                        Animate(737, 822, 0.2f);
                        PathTimer = Mathf.Max(0, PathTimer - fps);
                        if (PathTimer <= 0)
                        {
                            PathLocation = 0;
                            PathStatus = Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(me, pl + new Vector3(0, 0.2f, 0), _path, Visible);
                            PathTimer = 70 * 5;
                        }
                    }
                    if ((dist > 32 || me.Y < -50) && Rand(50) == 1) TeleportCloser();
                }
                else Animate(Mathf.Min(27, Frame), 193, 0.5f); // eating
                break;

            case 5:
                if (dist >= 16 && NpcSawFace() is { } h5) { Target = h5; Trigger(2, Frame >= 422 ? 677 : -1); break; }
                if (dist < 16)
                {
                    if (dist < 4) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A096);
                    Voice("SFX\\Music\\096.ogg", 14, dist);
                    if (Frame >= 422)
                    {
                        State2 += fps;
                        if (State2 > 1000)
                        {
                            if (State2 > 1600) State2 = Rand(0, 500);
                            CurrSpeed = Units.CurveValue(Speed * 0.1f, CurrSpeed, 5);
                            if (Frame < 1382) Animate(1369, 1382, CurrSpeed * 45, false);
                            else Animate(1383, 1456, CurrSpeed * 45);
                            if (Time.GetTicksMsec() > _state3Ms)
                            {
                                _lastSeen = Visible(pl, me);
                                if (!_lastSeen)
                                {
                                    // EntityPick 1.5 ahead: turn away from obstacles.
                                    float a = Mathf.DegToRad(_yaw + 90);
                                    var ahead = me + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.5f;
                                    if (!Visible(me, ahead)) Angle = _yaw + Rnd(80, 110);
                                }
                                _state3Ms = Time.GetTicksMsec() + 3000;
                            }
                            if (_lastSeen) { _yaw = CurveAngle(YawTo(me, pl), _yaw, 130); if (dist < 1.5f) State2 = 0; }
                            else _yaw = CurveAngle(Angle, _yaw, 50);
                        }
                        else if (Frame > 472)
                        {
                            CurrSpeed = Units.CurveValue(Speed * 0.05f, CurrSpeed, 8);
                            Animate(1383, 1469, CurrSpeed * 45, false);
                            if (Frame >= 1468.9f) SetFrame(423);
                        }
                        else
                        {
                            CurrSpeed = Units.CurveValue(0, CurrSpeed, 4);
                            Animate(423, 471, 0.2f);
                        }
                        move = CurrSpeed * fps;
                    }
                    else Animate(312, 422, 0.3f, false);

                    if (FaceSeen(55, new Vector3(me.X, pl.Y + 5.8f * 0.2f - 0.25f, me.Z)))
                    { Target = null; Trigger(2, Frame >= 422 ? 677 : -1); }
                    else if (NpcSawFace() is { } h) { Target = h; Trigger(2, Frame >= 422 ? 677 : -1); }
                }
                else Voice("", 1, 0);
                if (State == 5 && SeenOnScreen()) { Target = null; Trigger(2, Frame >= 422 ? 677 : -1); }
                break;
        }

        // Generic NPC gravity near the player; movement with collision (EntityType HIT_PLAYER).
        if (new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f) DropSpeed = Mathf.Max(DropSpeed - 0.005f, -0.2f); else DropSpeed = 0;
        float ya = Mathf.DegToRad(_yaw + 90);
        var v = new Vector3(Mathf.Cos(ya) * move, DropSpeed, -Mathf.Sin(ya) * move) * K * 70f;
        Velocity = v;
        NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
    }

    void TeleportCloser()
    {
        var me = B; var pl = PB;
        Vector3? best = null; float bestDist = 0;
        foreach (var w in Facility.Waypoints)
        {
            float xt = Mathf.Abs(w.X - me.X), zt = Mathf.Abs(w.Z - me.Z);
            if (xt >= 10 || xt <= 1 || zt >= 10 || zt <= 1) continue;
            float d = pl.DistanceTo(w);
            if (d <= 16) continue;
            if (best == null || d < bestDist) { bestDist = d; best = w; }
        }
        if (best is { } b && b.Y <= 7 && b.Y >= -10) PlaceAt(b + new Vector3(0, 0.15f, 0));
    }
}
