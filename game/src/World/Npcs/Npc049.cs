using System.Linq;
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
public partial class Npc049 : CharacterBody3D, IShaftUser
{
    public Vector3? ShaftNext => PathStatus == 1 && PathLocation < _path.Length ? _path[PathLocation]?.G3 : null; public bool RidesLifts => true; public void ShaftSwap(Vector3 to) => Shafts.Swap(_path, PathLocation);
    public Npc049() => ScpNodes.Add(this);

    const float K = Units.BlitzToMeters, HideDistance = CbAtmosphere.HideDistance;

    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    bool RetargetPlayer => true;
    public Facility Facility = null!;
    public Inventory? Inv;
    /// <summary>Called instead of Kill() when the player is caught in room049's chamber (EventState = -1).</summary>
    public System.Action? OnCaughtIn049;

    public int State;
    public float State2, State3, PrevState, Idle, Speed = 0.015f, CurrSpeed, Frame, DropSpeed, PathTimer;
    public int PathStatus, PathLocation;
    float _yaw, _blur;
    readonly Waypoint?[] _path = new Waypoint?[21];   // Blitz WayPoints[20]: 21 slots (0..20); CB steps to 20 before resetting

    Node3D _obj = null!;
    ModelAnimator? _anim;
    AudioStreamPlayer3D _hum = null!;
    AudioStreamPlayer3D? _voice;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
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

    public void SetFrame(float f)
    {
        Frame = f;
        if (f < KneelAt) { _anim?.SetFrame(f); return; }
        _anim?.Invalidate(); _anim?.SetFrame(269); Kneel(f - KneelAt); _anim?.Invalidate();
    }

    /// <summary>Test (--posedump=path): the posed figures as plain triangles, to be drawn without a window.</summary>
    public static void PoseDump(string path, params Node3D[] who)
    {
        var sb = new System.Text.StringBuilder(); var ci = System.Globalization.CultureInfo.InvariantCulture;
        for (int w = 0; w < who.Length; w++)
            foreach (var mi in who[w].FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.IsVisibleInTree() || true))
            {
                if (mi.Mesh is not ArrayMesh am) continue;
                var sk = mi.GetNodeOrNull<Skeleton3D>(mi.Skeleton); var skin = mi.Skin;
                for (int s = 0; s < am.GetSurfaceCount(); s++)
                {
                    var arr = am.SurfaceGetArrays(s); var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var idx = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
                    if (idx.Length == 0) idx = Enumerable.Range(0, v.Length).ToArray();
                    var g = new Vector3[v.Length];
                    if (sk != null && skin != null)
                    {
                        var bo = arr[(int)Mesh.ArrayType.Bones].AsInt32Array(); var we = arr[(int)Mesh.ArrayType.Weights].AsFloat32Array(); int per = bo.Length / v.Length;
                        var m = Enumerable.Range(0, skin.GetBindCount()).Select(b => sk.GetBoneGlobalPose(skin.GetBindBone(b) is >= 0 and var bb ? bb : sk.FindBone(skin.GetBindName(b))) * skin.GetBindPose(b)).ToArray();
                        for (int i = 0; i < v.Length; i++) { var q = Vector3.Zero; for (int k = 0; k < per; k++) q += m[bo[i * per + k]] * v[i] * we[i * per + k]; g[i] = sk.GlobalTransform * q; }
                    }
                    else for (int i = 0; i < v.Length; i++) g[i] = mi.GlobalTransform * v[i];
                    foreach (int i in idx) sb.Append(string.Create(ci, $"{w} {g[i].X:0.0000} {g[i].Y:0.0000} {g[i].Z:0.0000}\n"));
                }
                if (sk != null && w == 0) for (int b = 0; b < sk.GetBoneCount(); b++) { var o = sk.GlobalTransform * sk.GetBoneGlobalPose(b).Origin; sb.Append(string.Create(ci, $"bone {b} {sk.GetBoneName(b)} {sk.GetBoneParent(b)} {o.X:0.000} {o.Y:0.000} {o.Z:0.000}\n")); }
            }
        System.IO.File.WriteAllText(path, sb.ToString()); GD.Print($"[pose] {path}");
    }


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
        var q = ScpcbD.Core.Ray.Q(new Vector3(a.X, a.Y, -a.Z) * K, new Vector3(b.X, b.Y, -b.Z) * K, 1 | DoorNode.DoorLayer);
        return GetWorld3D().DirectSpaceState.CastClear(q);
    }

    /// <summary>MeNPCSeesPlayer: 0 no, 1 seen, 2 heard.</summary>
    int SeesPlayer(bool disableSoundOnCrouch = false)
    {
        if (Player.Unhunted || Player.Decoyed) return 0;   // SCP-156 (its room decides how long he's fooled)
        var me = B; var pl = PB;
        if (Shafts.Apart(me, pl) > 8.0f - Player.CrouchState + Player.PlayerSoundVolume) return 0;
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
        _snagT = 0; _snagAt = B;
        // (user 2026-12-14: "give scp-049 better pathing") routes round the doors it can't open instead of walking up
        // to one, giving up and re-planning the same way
        return Facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).FindPath(B, target, _path, Visible, Shut, lifts: true);
    }
    static float Flat(Vector3 a, Vector3 b) => Mathf.Abs(a.Y - b.Y) > 1.5f ? a.DistanceTo(b) : new Vector2(a.X - b.X, a.Z - b.Z).Length();
    bool Shut(Waypoint w) => w.Door != null && Facility.DoorFor(w.Door) is { } d && d.IsElevatorDoor == 0 && CantOperate(d);
    // stuck on something while following a path: re-plan (CB just pushed on until the path timed out)
    float _snagT; Vector3 _snagAt; Vector3? _lastSnag;
    static readonly bool PathLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--049path") >= 0;

    readonly ScpPrey _prey = new("049");
    /// <summary>Who it's after this tick: a person (NpcHuman), the player, or null. Its SCP-049-2 instances go for the same
    /// one (user 2026-12-16: "anyone 049 targets they will target as well").</summary>
    public Node3D? Target;
    float _hesitate;
    /// <summary>Ticks left at the body it's working on (public: saved with it). Five minutes each (user 2026-12-26: "always stop
    /// at a dead body and be occupied with it for 5 minutes as he will raise it back from the dead").</summary>
    public float Surgery;
    static readonly float SurgeryTime = 70 * (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--049surgery=")) is { } sg ? float.Parse(sg[13..], System.Globalization.CultureInfo.InvariantCulture) : 300);
    /// <summary>How far off a body in sight draws it (Blitz units), and how near it works.</summary>
    const float BodySight = 6, BodyReach = 0.45f;
    float _lookT, _bodyStuck; Vector3 _bodyAt;
    /// <summary>Bodies it couldn't get to.</summary>
    readonly System.Collections.Generic.HashSet<ulong> _cant = new();
    bool _testLav = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--049lavender") >= 0;
    Node3D? _patient;

    /// <summary>The Pestilence: the sick and the hurt look twice as near to it.</summary>
    static float Pestilence(NpcHuman h) => h.Sick || h.Health < h.MaxHealth * 0.6f ? 0.5f : 1f;

    /// <summary>A sprig of lavender held out at it (selected in the inventory, within 2.5 units): it stops, unsure, for
    /// a few seconds. The sprig wilts - one use each.</summary>
    bool Lavender(Vector3 me, float dist)
    {
        if (_hesitate > 0)
        {
            _hesitate -= 1;
            CurrSpeed = 0; _hum.Stop();
            Animate(269, 345, 0.2f);
            return true;
        }
        // --049lavender: the player is handed a sprig (test)
        if (_testLav && Inv != null && dist < 6f) { _testLav = false; var t = Facility.SpawnItem("Lavender Sprig", "lavender049", PB.X, PB.Y, -PB.Z); Inv.PickItem(t); Inv.SelectedItem = t; GD.Print("[049] test: lavender in hand"); }
        if (Inv?.SelectedItem is not { } it || it.Data.TempName != "lavender049" || dist > 2.5f || SeesPlayer() != 1) return false;
        Inv.RemoveItem(it);
        _hesitate = 70 * 5;
        StopVoice();
        Say($"SFX\\SCP\\049\\Searching{Rand(1, 6)}.ogg");
        ScpcbD.Core.Messages.Show("SCP-049 stops dead at the scent of the lavender and draws back, uncertain. The sprig wilts in your hand.", 70 * 5);
        GD.Print("[049] lavender: hesitating");
        return true;
    }

    static Vector3 BodyB(Node3D n) => new(n.GlobalPosition.X / K, n.GlobalPosition.Y / K, -n.GlobalPosition.Z / K);
    static bool IsBody(Node3D n) => IsInstanceValid(n) && ScpcbD.Game.Events.EventSystem.Current?.Rising(n) != true && !n.IsQueuedForDeletion() && n.Visible && n switch { NpcHuman h => h.IsDead && !h.Vanished, NpcMtf m => m.IsDead, _ => false };

    /// <summary>The nearest body within <paramref name="range"/>, on its floor and in its sight. Not the annex rooms' own dead while they're in there:
    /// their modules keep them.</summary>
    Node3D? FindBody(Vector3 me, float range)
    {
        var ax = ScpcbD.Annex.Annex.Current;
        Node3D? best = null;
        // (NpcHuman.All leaves some out while an SCP is acting; the dead aren't among those)
        foreach (var n in NpcHuman.All.Cast<Node3D>().Concat(NpcMtf.All))
        {
            if (!IsBody(n) || _cant.Contains(n.GetInstanceId()) || n is NpcHuman h && ax != null && ax.Humans.Contains(h) && Population.RoomAt(h.GlobalPosition)?.Template.Name.StartsWith("annex") != false) continue;
            var b = BodyB(n); float d = me.DistanceTo(b);
            if (d >= range || Mathf.Abs(b.Y - me.Y) > 0.8f || !Visible(me + new Vector3(0, 0.3f, 0), b + new Vector3(0, 0.25f, 0))) continue;
            best = n; range = d;
        }
        return best;
    }

    /// <summary>A body in sight: it walks to it and works on it for five minutes, whoever else is about, and then the body
    /// gets up as SCP-049-2.</summary>
    bool Body(Vector3 me, ref float move, float prev)
    {
        if (_patient != null && !IsBody(_patient)) { _patient = null; Surgery = 0; }
        if (_patient == null && (_lookT -= 1) <= 0)
        {
            _lookT = 20;
            _patient = FindBody(me, Surgery > 0 ? 1.5f : BodySight);   // (a loaded game: the one it was at)
            if (_patient == null) Surgery = 0;
            _bodyStuck = 0; _bodyAt = me;
        }
        if (Frame > KneelAt && Surgery <= 0)
        {
            // done with it: up on its feet again first
            CurrSpeed = 0; float up = Mathf.Min(Frame, KneelAt + KneelDown) - 1.3f;
            SetFrame(up > KneelAt ? up : 269);
            return true;
        }
        if (_patient is not { } p) return false;
        var b = BodyB(p);
        _yaw = CurveAngle(YawTo(me, b), _yaw, 10);
        PathStatus = 0; PathTimer = 0; State2 = 0;
        float gap = new Vector2(b.X - me.X, b.Z - me.Z).Length();
        if (Surgery <= 0 && gap > BodyReach && !(gap < 0.75f && _bodyStuck > 50))   // (held up just short of it: from there, then)
        {
            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
            move = CurrSpeed;
            Animate(Mathf.Max(Mathf.Min(Frame, 358), 346), 393, CurrSpeed * 38);
            Step(prev);
            if (me.DistanceTo(_bodyAt) > 0.3f) { _bodyAt = me; _bodyStuck = 0; }
            else if ((_bodyStuck += 1) > 70 * 3) { _cant.Add(p.GetInstanceId()); _patient = null; }   // something in the way
            return true;
        }
        _hum.Stop();
        CurrSpeed = 0;
        SetFrame(Frame < KneelAt ? KneelAt : Frame + 1 >= KneelAt + KneelDown + KneelLoop ? KneelAt + KneelDown : Frame + 1);
        if (Surgery <= 0)
        {
            Surgery = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--049quick") >= 0 ? 280 : SurgeryTime; PrevState = 1;
            if (p is NpcHuman own) ScpcbD.Annex.Annex.Current?.Humans.Remove(own);   // (the annex's people are left out of saves: this body has to be there after a load)
            if (!VoicePlaying) Say($"SFX\\SCP\\049\\Searching{Rand(1, 6)}.ogg");
            GD.Print($"[049] at a body: {p.Name}");
        }
        if ((Surgery -= 1) > 0) return true;
        Surgery = 0; _patient = null;
        if (ScpcbD.Game.Events.EventSystem.Current?.RaiseZombie(p, "dead") is { } z) z.Passive = true;   // the corpse itself gets up (RisenBody)
        GD.Print($"[049] the cure: {p.Name} rises as 049-2");
        return true;
    }

    /// <summary>Someone nearer than the player in sight (user design 2026-12-10): walks to them, and
    /// its touch kills them ("the cure"). True while it's busy with someone.</summary>
    bool HuntPrey(Vector3 me, float playerDist, ref float move, float prev)
    {
        var prey = _prey.Pick(me, playerDist, 10, h => Visible(me + new Vector3(0, 0.3f, 0), h.B + new Vector3(0, 0.3f, 0)), Pestilence);
        if (prey == null) return false;
        Target = prey;
        var pb = prey.B + new Vector3(0, 0.3f, 0);
        float d = me.DistanceTo(pb);
        if (!_hum.Playing) _hum.Play();
        _hum.VolumeDb = Mathf.LinearToDb(Mathf.Max(1 - playerDist / 10f, 0.0001f));
        if (PrevState <= 1 && !VoicePlaying) { Say($"SFX\\SCP\\049\\Spotted{Rand(1, 7)}.ogg"); PrevState = 2; }
        PathStatus = 0;
        _yaw = CurveAngle(YawTo(me, pb), _yaw, 10);
        if (d < 0.6f)
        {
            Say($"SFX\\SCP\\049\\Kidnap{Rand(1, 2)}.ogg");
            ScpPrey.Kill(prey, this, "SFX\\Horror\\Horror13.ogg", "touched by SCP-049");
            _prey.Prey = null; PrevState = 1;
            _patient = prey; Surgery = 0; _bodyStuck = 0;   // and then the cure, always
            CurrSpeed = 0;
        }
        else
        {
            CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
            move = CurrSpeed;
            if (d < 3.0f) Animate(Mathf.Max(Mathf.Min(Frame, 428), 387), 463, CurrSpeed * 38);
            else Animate(Mathf.Max(Mathf.Min(Frame, 358), 346), 393, CurrSpeed * 38);
        }
        Step(prev);
        return true;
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
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Npc049");
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && RetargetPlayer) _pl = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl) ?? _pl;
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        using var __scp = NpcHuman.ScpScope();
        Target = null;
        const float fps = 1f;
        if (_tpCd > 0) _tpCd -= fps;
        float prev = Frame;
        var me = B; var pl = PB;
        float dist = Shafts.Apart(me, pl);
        float move = 0;

        if (Idle > 0.1f)
        {
            if (Facility.PlayerRoom?.Template.Name != "room049") Idle = Mathf.Max(Idle - (1 + ScpcbD.Core.Difficulty.Aggro) * fps, 0.1f);
            DropSpeed = 0;
            _hum.Stop(); StopVoice();
            PlaceAt(new Vector3(0, -500, 0));
            Velocity = Vector3.Zero;
            return;
        }
        if (Idle == 0.1f && PlayerReachable() && Facility.PlayerRoom is { } proom)
        {
            if (ReturnRoom(proom) is not { } back) return;   // nowhere but beside a player: not yet
            PlaceAt(new Vector3(back.X, 0.5f, back.Z));
            Idle = 0;
            me = B; dist = Shafts.Apart(me, pl);
        }

        switch (State)
        {
            case 0: break;
            case 1:
                if (Frame >= 538) { Animate(659, 538, -0.45f, false); if (Frame <= 538.1f) SetFrame(37); }
                else { Animate(37, 269, 0.7f, false); if (Frame > 268.9f) State = 2; }
                break;
            case 2:
                if (Idle == 0 && Lavender(me, dist)) break;
                if (Idle == 0 && Body(me, ref move, prev)) break;
                if (Idle == 0 && HuntPrey(me, dist, ref move, prev)) break;
                if (Player.Unhunted || Player.Decoyed) { State2 = 0; if (ReferenceEquals(Target, Player)) Target = null; }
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
                        Target = Player;
                        _yaw = CurveAngle(YawTo(me, pl), _yaw, 10);
                        // level distance: the player's point rides 0.3 higher and the colliders stop it ~0.4 off, so a 3D
                        // 0.5 was never reached and it couldn't hurt anyone (user 2026-12-14)
                        if (Flat(me, pl) < 0.55f && Mathf.Abs(me.Y - pl.Y) < 1.2f) Touch();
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
                        // CB waited 3-5 s here; a short pause reads as it listening, then it goes
                        if (PathTimer > 70 * (1.5f - 0.5f * ScpcbD.Core.Difficulty.Aggressive)) Replan(me, pl);
                        Animate(269, 345, 0.2f);
                    }
                    Step(prev);
                }
                else if (Idle == 0)
                {
                    _hum.Stop();
                    if (PlayerReachable(true))
                    {
                        // (user 2026-12-19: "put cooldowns on scp 049 and 966's stalk teleports") one jump closer a
                        // minute at most; on cooldown it waits a few seconds and looks again
                        if (_tpCd > 0) Idle = 5 * 70;
                        else if (Rand(1, 3 - ScpcbD.Core.Difficulty.Other) == 1) { TeleportCloser(); _tpCd = TeleportCooldown; }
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
                            float d2 = Flat(me, w.B);   // level distance: its collider rides ~0.5 above the waypoints, so it circled them forever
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
        if (new Vector2(me.X - pl.X, me.Z - pl.Z).Length() < 15f * 0.7f || Shafts.Steps(GlobalPosition)) DropSpeed = Mathf.Max(DropSpeed - 0.005f, -0.2f); else DropSpeed = 0;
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
            Player.HurtBy(ScpcbD.Player.DeathKind.Touch, GlobalPosition);
            OnCaughtIn049();
        }
        else Player.KillAs(ScpcbD.Player.DeathKind.Touch, GlobalPosition, "An active instance of SCP-049-2 was discovered in [REDACTED]. Terminated by Nine-Tailed Fox.");
        State = 3;
    }

    float FollowPath(Vector3 me, bool talk)
    {
        // the end of a (20-point) path: plan the next leg straight away instead of standing for seconds
        if (PathLocation >= 20) { PathLocation = 0; PathStatus = 0; PathTimer = 70 * 99; return 0; }
        while (_path[PathLocation] == null)
        {
            if (PathLocation > 18) { PathLocation = 0; PathStatus = 0; PathTimer = 70 * 99; return 0; }
            PathLocation++;
        }
        var w = _path[PathLocation]!;
        if ((_snagT += 1) > 70 * 2)
        {
            if (new Vector2(me.X - _snagAt.X, me.Z - _snagAt.Z).Length() < 0.25f)
            {
                // caught on something: first try the next point along; caught again in the same spot, and nobody
                // watching, it is simply there (CB's 049 already steps closer out of sight)
                bool again = _lastSnag is { } ls && new Vector2(me.X - ls.X, me.Z - ls.Z).Length() < 0.6f;
                _lastSnag = me; _snagT = 0; _snagAt = me;
                var cam = Player.Camera;
                bool watched = cam.IsPositionInFrustum(GlobalPosition + Vector3.Up) && Visible(PB + new Vector3(0, 0.5f, 0), me + new Vector3(0, 0.5f, 0));
                if (again && !watched && !SeenThere(w.B) && !WithPlayer(w.B)) { PlaceAt(w.B + new Vector3(0, 0.15f, 0)); PathLocation++; if (PathLog) GD.Print($"[049] snagged twice at {me}, unseen: stepped onto the waypoint"); return 0; }
                if (PathLocation < 19 && _path[PathLocation + 1] != null) { PathLocation++; if (PathLog) GD.Print($"[049] snagged at {me}, trying the next point"); return 0; }
                if (PathLog) GD.Print($"[049] snagged at {me}, re-planning");
                PathStatus = 0; PathTimer = 70 * 99; return 0;
            }
            _snagT = 0; _snagAt = me;
        }
        // close doors behind
        if (PathLocation > 0 && _path[PathLocation - 1] is { Door: { } pd } pw && Facility.DoorFor(pd) is { } prevDoor
            && prevDoor.IsElevatorDoor == 0 && pw.B.DistanceTo(me) > 0.3f && prevDoor.Data.MTFClose && prevDoor.Open
            && (prevDoor.Data.HasButton[0] || prevDoor.Data.HasButton[1]))
            prevDoor.Use(null, false);
        CurrSpeed = Units.CurveValue(Speed, CurrSpeed, 20);
        _yaw = CurveAngle(YawTo(me, w.B), _yaw, 10);
        float d2 = Flat(me, w.B);   // level distance: its collider rides ~0.5 above the waypoints, so it circled them forever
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
        if (PathLog) GD.Print($"[049] replan to player: {(PathStatus == 1 ? $"{System.Linq.Enumerable.Count(_path, w => w != null)} points" : PathStatus == 0 ? "there" : "no path")}");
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
                if (_path[1] != null && _path[2] == null && Flat(_path[1]!.B, me) < 0.4f) { PathLocation = 0; PathStatus = 0; }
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

    /// <summary>Would the player see SCP-049 standing at this point (Blitz coordinates)? Its out-of-sight jumps (the
    /// snag step onto the next waypoint, TeleportCloser) checked only where it was, not where it landed, so it could
    /// pop into view in front of the player (user report 2026-12-16).</summary>
    bool SeenThere(Vector3 b)
    {
        var g = new Vector3(b.X, b.Y, -b.Z) * K;
        var cam = Player.Camera;
        if (!cam.IsPositionInFrustum(g + Vector3.Up) && !cam.IsPositionInFrustum(g + Vector3.Up * 0.3f)) return false;
        return Visible(PB + new Vector3(0, 0.5f, 0), b + new Vector3(0, 0.5f, 0)) || Visible(PB + new Vector3(0, 0.5f, 0), b + new Vector3(0, 1.4f, 0));
    }

    /// <summary>Is this point (Blitz coordinates) in the same room as a player, or within a room's width of one? He never
    /// jumps there (user 2026-12-22).</summary>
    bool WithPlayer(Vector3 b)
    {
        var room = Facility.RoomAt(new Vector3(b.X, b.Y, -b.Z) * K);
        foreach (var p in ScpcbD.Player.Players.All)
        {
            if (!IsInstanceValid(p) || p.KillTimer < 0) continue;
            var g = p.GlobalPosition / K;
            if (new Vector3(g.X, g.Y, -g.Z).DistanceTo(b) < 6) return true;
            if (room == null || Facility.RoomAt(p.GlobalPosition) is not { } pr) continue;
            if (pr == room || HubName(pr) is { } h && h == HubName(room)) return true;
        }
        return false;
    }
    /// <summary>A tram hub is one hall of four cells (tramhub_..._1 to _4).</summary>
    static string? HubName(ScpcbD.Sim.Map.RoomInstance r) =>
        ScpcbD.Sim.Map.TramHubSpecs.Is(r.Template.Name) ? r.Template.Name[..r.Template.Name.LastIndexOf('_')] : null;

    /// <summary>Where he comes back from his absence: two rooms from the player. CB took the first neighbour of the first
    /// neighbour, which could be the player's own room.</summary>
    ScpcbD.Sim.Map.RoomInstance? ReturnRoom(ScpcbD.Sim.Map.RoomInstance from)
    {
        foreach (var a in from.Adjacent)
            if (a != null)
                foreach (var a2 in a.Adjacent)
                    if (a2 != null && a2 != from && new Vector3(a2.X, 0.5f, a2.Z) is var at && !WithPlayer(at) && !SeenThere(at)) return a2;
        return null;
    }
    /// <summary>--049return: from every room of the map, where would he come back to, and by CB's rule?</summary>
    /// <summary>Test (--netround): a joined player stands in the room he'd come back to: does he choose another? And of the
    /// map's waypoints, how many beside any player would he still jump to?</summary>
    public string TestCoop(ScpcbD.Player.PlayerController other)
    {
        int n = 0, bad = 0, moved = 0; var k0 = Player.GlobalPosition; var k1 = other.GlobalPosition;
        foreach (var r in Facility.Layout.Rooms)
        {
            if (r.Y != 0 || !System.Array.Exists(r.Adjacent, a => a != null)) continue;
            Player.GlobalPosition = new Vector3(r.X, 0.5f, -r.Z) * K; other.GlobalPosition = new Vector3(0, 100, 0);
            if (ReturnRoom(r) is not { } first) continue;
            n++; other.GlobalPosition = new Vector3(first.X, 0.5f, -first.Z) * K;
            var second = ReturnRoom(r);
            if (second == first) bad++; else if (second != null) moved++;
        }
        Player.GlobalPosition = k0; other.GlobalPosition = k1;
        return $"{n} rooms: with a teammate in the room he'd pick, picks it anyway {bad}, another {moved}, waits {n - bad - moved}";
    }
    public void TestReturn()
    {
        int n = 0, none = 0, oldSame = 0, bad = 0; var keep = Player.GlobalPosition;
        foreach (var r in Facility.Layout.Rooms)
        {
            if (r.Y != 0 || !System.Array.Exists(r.Adjacent, a => a != null)) continue;
            Player.GlobalPosition = new Vector3(r.X, 0.5f, -r.Z) * K; n++;
            var first = System.Array.Find(r.Adjacent, a => a != null)!;
            if (System.Array.Find(first.Adjacent, a => a != null) == r) oldSame++;
            if (ReturnRoom(r) is not { } to) { none++; continue; }
            if (to == r || Facility.RoomAt(new Vector3(to.X, 0.5f, -to.Z) * K) == Facility.RoomAt(Player.GlobalPosition)) bad++;
        }
        Player.GlobalPosition = keep;
        GD.Print($"049return: {n} rooms; CB's rule put him in the player's own room from {oldSame}; now {bad}, and waits in {none}");
    }

    /// <summary>Ticks between stalk teleports (TeleportCloser), and the time left.</summary>
    const float TeleportCooldown = 60 * 70;
    float _tpCd;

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
            if (d <= 16 || SeenThere(w.B) || WithPlayer(w.B)) continue;
            if (best == null || d < bestDist) { bestDist = d; best = w; }
        }
        if (best != null && best.B.Y <= 7 && best.B.Y >= -10)
        {
            PlaceAt(best.B + new Vector3(0, 0.15f, 0));
            PathStatus = 0; PathTimer = 0; PathLocation = 0;
        }
    }
}
