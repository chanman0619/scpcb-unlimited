using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-049, ported from UpdateNPCs (NPCs.bb, Case NPCtype049). States: 0 scripted, 1 looking
/// around before waking, 2 active (hunts within 30 units: walks at the player while it can see
/// them or for 2 s after, otherwise follows waypoint paths, opening doors it may use and
/// closing them behind it; a touch kills), 3 the kill, 4 on room4's catwalk, 5 room2sl.
/// Idle &gt; 0.1 parks it under the map; at 0.1 it re-enters two rooms from the player.
/// </summary>
public partial class Npc049 : CharacterBody3D
{
    const float K = Units.BlitzToMeters, HideDistance = CbAtmosphere.HideDistance;

    public PlayerController Player = null!;
    public Facility Facility = null!;
    public Inventory? Inv;
    /// <summary>Called instead of Kill() when the player is caught in room049's chamber (EventState = -1).</summary>
    public System.Action? OnCaughtIn049;

    public int State;
    public float State2, State3, PrevState, Idle, Speed = 0.015f, CurrSpeed, Frame, DropSpeed, PathTimer;
    public int PathStatus, PathLocation;
    float _yaw, _blur;
    readonly Waypoint?[] _path = new Waypoint?[20];

    Node3D _obj = null!;
    ModelAnimator? _anim;
    AudioStreamPlayer3D _hum = null!;
    AudioStreamPlayer3D? _voice;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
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
        Speed = 1.5f / 100f * ScpcbD.Core.Difficulty.SpeedMult; // NPCs.ini speed / 100, NPCSpeedChange
        var path = GamePaths.Resolve("GFX\\npcs\\scp-049.b3d");
        _obj = ModelBuilder.Instantiate(path) ?? new Node3D();
        _obj.Scale = Vector3.One * 1.2f * K; // NPCs.ini scale
        _obj.Position = new Vector3(0, -0.22f * K, 0);
        AddChild(_obj);
        if (ModelBuilder.GetData(path) is { } md) _anim = ModelAnimator.For(_obj, md);
        _hum = new AudioStreamPlayer3D { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled };
        if (Sfx.Get("SFX\\Horror\\Horror12.ogg") is AudioStreamOggVorbis h) { h = (AudioStreamOggVorbis)h.Duplicate(); h.Loop = true; _hum.Stream = h; }
        AddChild(_hum);
    }

    public void SetFrame(float f) { Frame = f; _anim?.SetFrame(f); }

    /// <summary>AnimateNPC.</summary>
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

    bool VoicePlaying => _voice != null && IsInstanceValid(_voice) && _voice.Playing;
    public void Say(string file)
    {
        if (_voice != null && IsInstanceValid(_voice)) _voice.Stop();
        _voice = Sfx.Play3D(_obj, file, 10);
    }
    void StopVoice() { if (_voice != null && IsInstanceValid(_voice)) _voice.Stop(); }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));
    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;

    bool Visible(Vector3 a, Vector3 b)
    {
        var q = PhysicsRayQueryParameters3D.Create(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }

    /// <summary>MeNPCSeesPlayer: 0 no, 1 seen, 2 heard.</summary>
    int SeesPlayer(bool disableSoundOnCrouch = false)
    {
        var me = B; var pl = PB;
        if (me.DistanceTo(pl) > 8.0f - Player.CrouchState + Player.PlayerSoundVolume) return 0;
        float dy = Mathf.Abs(Mathf.Wrap(YawTo(me, pl) - _yaw + 180, 0, 360) - 180);
        if (Player.PlayerSoundVolume > 1.0f)
        {
            bool vis = Visible(me, pl);
            if (dy > 60 && vis) return 1;
            if (!vis) return disableSoundOnCrouch && Player.Crouch ? 0 : 2;
        }
        else if (dy > 60) return 0;
        return Visible(me, pl) ? 1 : 0;
    }

    /// <summary>PlayerInReachableRoom.</summary>
    bool PlayerReachable(bool canSpawnIn049Chamber = false)
    {
        var rn = Facility.PlayerRoom?.Template.Name ?? "";
        if (rn is "pocketdimension" or "gatea" or "dimension1499" or "173") return false;
        if (rn == "exit1" && PB.Y > 1040 * 8f / 2048f) return false;
        if (!canSpawnIn049Chamber && rn == "room049" && PB.Y <= -2848 * 8f / 2048f) return false;
        return true;
    }

    public float Reload, PathX, PathZ;
    public bool VoicePlayingPublic => VoicePlaying;
    public Vector3? CurrentWaypoint => PathLocation < 20 ? _path[PathLocation]?.B : null;
    public int FindPathTo(Vector3 target) => FindPath(target);
    /// <summary>MeNPCSeesPlayer(n, disablesoundoncrouch).</summary>
    public int SeesPlayerPublic(bool disableSoundOnCrouch) => SeesPlayer(disableSoundOnCrouch);

    int FindPath(Vector3 target)
    {
        PathLocation = 0;
        return Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(B, target, _path, Visible);
    }

    void Step(float prev)
    {
        if (CurrSpeed <= 0.005f) return;
        if ((prev < 361 && Frame >= 361) || (prev < 377 && Frame >= 377) || (prev < 431 && Frame >= 431) || (prev < 447 && Frame >= 447))
            Sfx.Play3D(this, $"SFX\\SCP\\049\\Step{Rand(1, 3)}.ogg", 8, Rnd(0.8f, 1.0f));
    }

    static bool CantOperate(DoorNode d) => (d.Locked || d.Data.KeyCard != 0 || d.Data.Code != "") && !d.Open;

    public override void _PhysicsProcess(double delta)
    {
        const float fps = 1f;
        float prev = Frame;
        var me = B; var pl = PB;
        float dist = me.DistanceTo(pl);
        float move = 0;

        if (Idle > 0.1f)
        {
            if (Facility.PlayerRoom?.Template.Name != "room049") Idle = Mathf.Max(Idle - (1 + ScpcbD.Core.Difficulty.Aggressive) * fps, 0.1f);
            DropSpeed = 0;
            _hum.Stop(); StopVoice();
            PlaceAt(new Vector3(0, -500, 0));
            Velocity = Vector3.Zero;
            return;
        }
        if (Idle == 0.1f && PlayerReachable() && Facility.PlayerRoom is { } proom)
        {
            foreach (var a in proom.Adjacent)
            {
                if (a == null) continue;
                foreach (var a2 in a.Adjacent) if (a2 != null) { PlaceAt(new Vector3(a2.X, 0.5f, a2.Z)); break; }
                break;
            }
            Idle = 0;
            me = B; dist = me.DistanceTo(pl);
        }

        switch (State)
        {
            case 0: break;
            case 1:
                if (Frame >= 538) { Animate(659, 538, -0.45f, false); if (Frame <= 538.1f) SetFrame(37); }
                else { Animate(37, 269, 0.7f, false); if (Frame > 268.9f) State = 2; }
                break;
            case 2:
                if (dist < HideDistance * 2 && Idle == 0 && PlayerReachable(true))
                {
                    if (!_hum.Playing) _hum.Play();
                    _hum.VolumeDb = Mathf.LinearToDb(Mathf.Max(1 - dist / 10f, 0.0001f));
                    int sees = SeesPlayer();
                    if (sees == 1 || State2 > 0)
                    {
                        ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A049);
                        if (PrevState <= 1 && !VoicePlaying) { Say($"SFX\\SCP\\049\\Spotted{Rand(1, 7)}.ogg"); PrevState = 2; }
                        PathStatus = 0; PathTimer = 0; PathLocation = 0;
                        if (sees == 1) State2 = 70 * 2;
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                        if (dist < 0.5f) Touch();
                        else
                        {
                            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                            move = CurrSpeed * fps;
                            if (PrevState == 3) PrevState = 2;
                            if (dist < 3.0f) Animate(Mathf.Max(Mathf.Min(Frame, 428), 387), 463, CurrSpeed * 38);
                            else if (Frame > 428) { Animate(Mathf.Min(Frame, 463), 498, CurrSpeed * 38, false); if (Frame > 497.9f) SetFrame(358); }
                            else Animate(Mathf.Max(Mathf.Min(Frame, 358), 346), 393, CurrSpeed * 38);
                        }
                    }
                    else if (PathStatus == 1) move = FollowPath(me, true);
                    else
                    {
                        PathTimer += fps;
                        if (PathTimer > 70 * (5 - 2 * ScpcbD.Core.Difficulty.Aggressive)) Replan(me, pl);
                        Animate(269, 345, 0.2f);
                    }
                    Step(prev);
                }
                else if (Idle == 0)
                {
                    _hum.Stop();
                    if (PlayerReachable(true))
                    {
                        if (Rand(1, 3 - ScpcbD.Core.Difficulty.Other) == 1) TeleportCloser();
                        else Idle = 60 * 70;
                    }
                }
                break;
            case 3:
                Animate(537, 660, 0.7f, false);
                var c = new Vector3(Units.CurveValue(pl.X, me.X, 20), me.Y, Units.CurveValue(pl.Z, me.Z, 20));
                PlaceAt(c);
                _yaw = CurveAngle(Player.YawDeg - 180, _yaw, 40);
                break;
            case 5: // room2sl
            {
                if (!_hum.Playing) _hum.Play();
                _hum.VolumeDb = Mathf.LinearToDb(Mathf.Max(1 - dist / 10f, 0.0001f));
                int sees = SeesPlayer(true);
                if (sees == 1)
                {
                    State = 2; PathStatus = 0; PathLocation = 0; PathTimer = 0; State3 = 0; State2 = 70 * 2; PrevState = 0;
                    Sfx.Play2D(this, "SFX\\Room\\Room2SL049Spawn.ogg");
                }
                else if (sees == 2 && State3 > 0) PathStatus = FindPath(pl);
                else
                {
                    if (State3 == 6)
                    {
                        if (dist > HideDistance) { State = 2; PathStatus = 0; PathLocation = 0; PathTimer = 0; State3 = 0; PrevState = 0; }
                        else if (PathStatus != 1) PathStatus = FindPath(pl);
                    }
                    if (PathStatus == 1)
                    {
                        if (PathLocation >= 20 || _path[PathLocation] == null)
                        {
                            if (PathLocation > 18) { PathLocation = 0; PathStatus = 0; } else PathLocation++;
                        }
                        else
                        {
                            var w = _path[PathLocation]!;
                            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
                            _yaw = CurveAngle(YawTo(me, w.B), _yaw, 10);
                            move = CurrSpeed;
                            // closes doors behind it, opens the ones ahead (079 lets it through)
                            if (PathLocation > 0 && _path[PathLocation - 1] is { Door: { KeyCard: 0 } pd } pw
                                && Facility.DoorFor(pd) is { Open: true } back && pw.B.DistanceTo(me) > 0.3f) back.Use(null, false);
                            float d2 = me.DistanceTo(w.B);
                            if (d2 < 0.6f && w.Door != null && Facility.DoorFor(w.Door) is { Open: false } ahead) ahead.Use(null, false);
                            if (d2 < 0.2f) PathLocation++;
                            Animate(Mathf.Max(Mathf.Min(Frame, 358), 346), 393, CurrSpeed * 38);
                        }
                    }
                    else switch ((int)PrevState)
                    {
                        case 0: Animate(269, 345, 0.2f); break;
                        case 1: Animate(661, 891, 0.4f, false); break;
                        case 2: Animate(892, 1119, 0.4f, false); break;
                    }
                }
                Step(prev);
                break;
            }
            case 4:
                if (dist < 8.0f)
                {
                    Animate(18, 19, 0.05f);
                    _yaw = CurveAngle(YawTo(me, pl), _yaw, 45);
                    State3 = 1;
                }
                else if (dist > HideDistance * 0.8f && State3 > 0)
                {
                    State = 2; State3 = 0;
                    foreach (var r in Facility.Layout.Rooms)
                        if (new Vector3(r.X, r.Y, r.Z).DistanceTo(me) < 4.0f) { PlaceAt(new Vector3(r.X, 0.1f, r.Z)); break; }
                }
                break;
        }

        float ya = Mathf.DegToRad(_yaw + 90);
        if (new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f) DropSpeed = Mathf.Max(DropSpeed - 0.005f, -0.2f); else DropSpeed = 0;
        Velocity = new Vector3(Mathf.Cos(ya) * move, DropSpeed, -Mathf.Sin(ya) * move) * K * 70f;
        NpcMotion.Slide(this);
        if (IsOnFloor()) DropSpeed = 0;
        Rotation = new Vector3(0, Mathf.DegToRad(_yaw), 0);
        State2 = Mathf.Max(State2 - fps, 0);
    }

    /// <summary>Within 0.5 units: strips a hazmat suit in four pulls, otherwise kills.</summary>
    void Touch()
    {
        if (Player.WearingHazmat > 0)
        {
            float before = _blur;
            _blur += 2.5f;
            if (_blur > 250 && before <= 250 && PrevState != 3)
            {
                StopVoice();
                Sfx.Play2D(this, "SFX\\SCP\\049\\TakeOffHazmat.ogg");
                PrevState = 3;
            }
            else if (_blur >= 500 && Inv != null)
            {
                foreach (var it in Inv.Slots)
                {
                    if (it == null || !it.Data.TempName.Contains("hazmatsuit") || Player.WearingHazmat >= 3) continue;
                    if (it.Data.State2 < 3) { it.Data.State2 += 1; _blur = 260; Player.CameraShake = 2; }
                    else { Inv.RemoveItem(it); Player.WearingHazmat = 0; }
                    break;
                }
            }
            return;
        }
        if (Player.Wearing714 != 0)
        {
            float before = _blur;
            _blur += 2.5f;
            ScpcbD.Player.Drinks.BlurTimer = _blur;
            if (_blur > 250 && before <= 250 && PrevState != 3)
            {
                StopVoice();
                Sfx.Play2D(this, "SFX\\SCP\\049\\714Equipped.ogg");
                PrevState = 3;
            }
            else if (_blur >= 500) Player.Wearing714 = 0;
            return;
        }
        Player.CameraZoom = 20;
        ScpcbD.Player.Drinks.BlurTimer = 500;
        Sfx.Play2D(this, "SFX\\Horror\\Horror13.ogg");
        Say($"SFX\\SCP\\049\\Kidnap{Rand(1, 2)}.ogg");
        if (Facility.PlayerRoom?.Template.Name == "room049" && OnCaughtIn049 != null)
        {
            Player.DeathMsg = "Three (3) active instances of SCP-049-2 discovered in the tunnel outside SCP-049's containment chamber. Terminated by Nine-Tailed Fox.";
            OnCaughtIn049();
        }
        else Player.Kill("An active instance of SCP-049-2 was discovered in [REDACTED]. Terminated by Nine-Tailed Fox.");
        State = 3;
    }

    float FollowPath(Vector3 me, bool talk)
    {
        if (PathLocation >= 20) { PathLocation = 0; PathStatus = 0; return 0; }
        while (_path[PathLocation] == null)
        {
            if (PathLocation > 18) { PathLocation = 0; PathStatus = 0; return 0; }
            PathLocation++;
        }
        var w = _path[PathLocation]!;
        // close doors behind
        if (PathLocation > 0 && _path[PathLocation - 1] is { Door: { } pd } pw && Facility.DoorFor(pd) is { } prevDoor
            && prevDoor.IsElevatorDoor == 0 && pw.B.DistanceTo(me) > 0.3f && prevDoor.Data.MTFClose && prevDoor.Open
            && (prevDoor.Data.HasButton[0] || prevDoor.Data.HasButton[1]))
            prevDoor.Use(null, false);
        CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
        _yaw = CurveAngle(YawTo(me, w.B), _yaw, 10);
        float d2 = me.DistanceTo(w.B);
        if (d2 < 0.6f)
        {
            bool ok = true;
            if (w.Door != null && Facility.DoorFor(w.Door) is { } door && door.IsElevatorDoor == 0)
            {
                if (CantOperate(door)) ok = false;
                else if (!door.Open && (door.Data.HasButton[0] || door.Data.HasButton[1])) door.Use(null, false);
            }
            if (d2 < 0.2f && ok) PathLocation++;
            else if (d2 < 0.5f && !ok) { PathStatus = 0; PathTimer = 0; }
        }
        Animate(Mathf.Max(Mathf.Min(Frame, 358), 346), 393, CurrSpeed * 38);
        if (talk)
        {
            if (PrevState == 0 && !VoicePlaying) { Say(Rand(30) == 1 ? "SFX\\SCP\\049\\Searching7.ogg" : $"SFX\\SCP\\049\\Searching{Rand(1, 6)}.ogg"); PrevState = 1; }
            if (Rand(600) == 1 && !VoicePlaying) PrevState = 0;
            if (PrevState > 1) PrevState = 1;
        }
        return CurrSpeed;
    }

    void Replan(Vector3 me, Vector3 pl)
    {
        PathStatus = FindPath(pl);
        PathTimer = 0; State3 = 0;
        var proom = Facility.PlayerRoom;
        if (proom == null) return;
        Vector3 Centre(Sim.Map.RoomInstance r) => new(r.X, 0.5f, r.Z);
        if (PathStatus != 1)
        {
            var closest = proom; float cd = Centre(proom).DistanceTo(me);
            foreach (var a in proom.Adjacent) if (a != null && Centre(a).DistanceTo(me) < cd) { cd = Centre(a).DistanceTo(me); closest = a; }
            PathStatus = FindPath(Centre(closest));
        }
        while ((int)State3 < 3)
        {
            if (PathStatus == 1)
            {
                if (_path[1] != null && _path[2] == null && _path[1]!.B.DistanceTo(me) < 0.4f) { PathLocation = 0; PathStatus = 0; }
                if (_path[0] != null && _path[1] == null) { PathLocation = 0; PathStatus = 0; }
            }
            if (PathStatus != 1)
            {
                float cd = 100; var closest = proom;
                foreach (var a in proom.Adjacent)
                {
                    if (a == null) continue;
                    float d = Centre(a).DistanceTo(me);
                    if (d >= cd) continue;
                    cd = d;
                    foreach (var a2 in a.Adjacent) if (a2 != null && a2 != proom) { closest = a2; break; }
                }
                PathStatus = FindPath(Centre(closest));
            }
            if (PathStatus == 1)
            {
                if (_path[1] is { Door: { } d1 } && Facility.DoorFor(d1) is { } door1 && CantOperate(door1))
                {
                    // skip the waypoints behind a door it can't open, if the path is behind it
                    float baseDy = Mathf.Abs(Mathf.Wrap(YawTo(me, _path[1]!.B) - _yaw + 180, 0, 360) - 180);
                    while (true)
                    {
                        if (PathLocation > 19) { PathLocation = 0; PathStatus = 0; break; }
                        PathLocation++;
                        if (PathLocation < 20 && _path[PathLocation] is { } w
                            && Mathf.Abs(Mathf.Wrap(YawTo(me, w.B) - _yaw + 180, 0, 360) - 180) > 45 - baseDy) { State3 = 3; break; }
                    }
                }
                else State3 = 3;
            }
            State3 += 1;
        }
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
        if (best != null && best.B.Y <= 7 && best.B.Y >= -10)
        {
            PlaceAt(best.B + new Vector3(0, 0.15f, 0));
            PathStatus = 0; PathTimer = 0; PathLocation = 0;
        }
    }
}
