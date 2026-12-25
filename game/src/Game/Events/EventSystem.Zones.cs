using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// Zone checkpoints, SCP-008, room2fan and room2offices2, plus UpdateInfect (SCP-008 infection)
/// and the FillRoom props these need (fan, duck, lockdown monitors, 008 lid/window/alarm light).
/// </summary>
public partial class EventSystem
{
    public Interaction? Interaction { get => ScpcbD.Player.Players.Focus?.Act ?? _act; set => _act = value; }
    Interaction? _act;

    // ---------------------------------------------------------------- props

    /// <summary>A model placed in a room: holder at a Blitz position, model scaled and turned.</summary>
    sealed class Prop
    {
        public Node3D Holder = null!, Model = null!;
        public ModelAnimator? Anim;
        public float Frame, Scale;
        public void Pose(float pitch, float yaw, float roll = 0) =>
            Model.Basis = ModelBuilder.BlitzEuler(pitch, yaw, roll).Scaled(Vector3.One * Scale * K);
        public void SetFrame(float f) { Frame = f; Anim?.SetFrame(f); }
        /// <summary>Animate2(entity, AnimTime, start, quit, speed, loop).</summary>
        public void Animate2(float start, float quit, float speed, bool loop = true)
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
        public void Free() => Holder.QueueFree();
    }

    Prop? MakeProp(string cbPath, Vector3 b, float scale, float pitch = 0, float yaw = 0)
    {
        var abs = GamePaths.Resolve(cbPath);
        var m = ModelBuilder.Instantiate(abs);
        if (m == null) return null;
        var p = new Prop { Holder = new Node3D { Position = Units.FromBlitz(b.X, b.Y, b.Z) }, Model = m, Scale = scale };
        p.Holder.AddChild(m);
        AddChild(p.Holder);
        p.Pose(pitch, yaw);
        if (ModelBuilder.GetData(abs) is { } data) p.Anim = ModelAnimator.For(m, data);
        return p;
    }

    /// <summary>A Blitz sprite: <paramref name="fixedYaw"/> null = faces the camera (SpriteViewMode 1),
    /// else stays in that plane (mode 2). ScaleSprite(sx, sy) makes it 2sx x 2sy units.</summary>
    MeshInstance3D MakeSprite(string cbTex, Vector3 b, float sx, float sy, float? fixedYaw, bool additive, bool alpha)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve(cbTex)),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            Transparency = additive || alpha ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
            BillboardMode = fixedYaw == null ? BaseMaterial3D.BillboardModeEnum.Enabled : BaseMaterial3D.BillboardModeEnum.Disabled,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DisableFog = additive,
        };
        var s = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2 * sx, 2 * sy) * K }, MaterialOverride = mat };
        s.Position = Units.FromBlitz(b.X, b.Y, b.Z);
        if (fixedYaw is { } y) s.Rotation = new Vector3(0, Mathf.DegToRad(y), 0);
        AddChild(s);
        return s;
    }

    readonly Dictionary<RoomInstance, Prop> _fans = new(), _ducks = new(), _lids = new();
    readonly Dictionary<RoomInstance, float> _fanPitch = new();
    readonly Dictionary<RoomInstance, MeshInstance3D> _glass = new(), _alarmLight = new();
    /// <summary>Monitor2 / Monitor3: CopyEntity shares the surfaces, so one screen material per checkpoint.</summary>
    readonly StandardMaterial3D[] _monitorScreen = new StandardMaterial3D[2];
    bool[] _updateCheckpoint = new bool[2];
    readonly float[] _monitorTimer = new float[2];

    void InitZoneProps()
    {
        foreach (var room in Facility.Layout.Rooms)
            foreach (var (type, pos, pitch, yaw, roll, size, multiply) in room.Decals)
            {
                var dn = Decals.Spawn(this, type, new Vector3(pos.X, pos.Y, pos.Z), pitch, yaw, roll, size, 1, multiply);
                if (ScpcbD.Core.CmdArgs.All.Contains("--logdecals")) GD.Print($"decal {room.Template.Name} type {type} at {pos.ToString("0.00")} size {size:0.00} mul {multiply} node {(dn != null ? "ok" : "NO TEXTURE")}");
            }
        for (int i = 0; i < 2; i++)
            _monitorScreen[i] = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.Black };
        foreach (var r in Facility.Layout.Rooms)
        {
            switch (r.Template.Name)
            {
                case "room2_2" when r.Objects.TryGetValue(0, out var o):
                    if (MakeProp("GFX\\map\\fan.b3d", new Vector3(o.X, o.Y, o.Z), RS, 0, r.Angle) is { } fan) { _fans[r] = fan; _fanPitch[r] = 0; }
                    break;
                case "room2offices2" when r.Extra.TryGetValue("duckSpot", out var spot) && r.Objects.TryGetValue((int)spot, out var d):
                    if (MakeProp("GFX\\npcs\\duck_low_res.b3d", new Vector3(d.X, d.Y, d.Z), 0.07f, 0, r.Angle) is { } duck) _ducks[r] = duck;
                    if (ScpcbD.Core.CmdArgs.All.Contains("--logprops")) GD.Print($"duck in {r} at Objects[{spot}] {d}");
                    break;
                case "checkpoint1":
                case "checkpoint2":
                {
                    int id = r.Template.Name == "checkpoint1" ? 0 : 1;
                    for (int k = 2; k <= 3; k++)
                    {
                        if (!r.Objects.TryGetValue(k, out var mp)) continue;
                        // checkpoint1: [2] turned 180, [3] 0; checkpoint2 the same.
                        var mon = MakeProp("GFX\\map\\monitor_checkpoint.b3d", new Vector3(mp.X, mp.Y, mp.Z), 2 * RS, 0, r.Angle + (k == 2 ? 180 : 0));
                        if (mon != null) PaintScreens(mon.Model, _monitorScreen[id]);
                    }
                    break;
                }
                case "room2sl":
                    BuildRoom2slMonitors(r);
                    break;
                case "room079":
                    Build079(r);
                    break;
                case "room106":
                    Build106(r);
                    break;
                case "914":
                    Build914(r);
                    break;
                case "room012":
                    Build012(r);
                    break;
                case "room205":
                    Build205(r);
                    break;
                case "room2gw": case "room2gw_b": case "room3gw":
                    BuildGateway(r);
                    break;
                case "start":
                    BuildStartCamera(r);
                    break;
                case "173":
                    BuildIntro(r);
                    break;
                case "room860":
                    BuildRoom860(r);
                    break;
                case "coffin":
                    BuildCoffin(r);
                    break;
                case "room1123":
                    Build1123(r);
                    break;
                case "room2testroom2":
                    // the observation window's glass: whole until SCP-173 comes through it (CB only showed it
                    // once the event started, so the window looked broken before; user report 2026-12-09)
                    if (r.Objects.TryGetValue(2, out var tg))
                        _glass[r] = MakeSprite("GFX\\map\\glass.png", new Vector3(tg.X, tg.Y, tg.Z), 182 * RS * 0.5f, 192 * RS * 0.5f, r.Angle + 180, false, true);
                    break;
                case "medibay":
                    SolidProp(@"GFX\map\medibay_props.b3d", new Vector3(r.X, r.Y, r.Z), RS, r.Angle);
                    break;
                case "008":
                {
                    if (r.Objects.TryGetValue(1, out var l) && MakeProp("GFX\\map\\008_2.b3d", new Vector3(l.X, l.Y, l.Z), RS, 89, r.Angle) is { } lid)
                    { lid.Frame = 89; _lids[r] = lid; } // Frame holds the lid's pitch
                    if (r.Objects.TryGetValue(2, out var gp))
                        _glass[r] = MakeSprite("GFX\\map\\glass.png", new Vector3(gp.X, gp.Y, gp.Z), 128 * RS, 97 * RS, r.Angle + 90, false, true);
                    if (r.Objects.TryGetValue(5, out var lp))
                    {
                        var s = MakeSprite("GFX\\light2.jpg", new Vector3(lp.X, lp.Y, lp.Z), 0.02f, 0.02f, null, true, false);
                        s.Visible = false;
                        _alarmLight[r] = s;
                    }
                    break;
                }
            }
        }
    }

    /// <summary>Surfaces 2.. of the monitor whose texture isn't monitortexture.jpg are the screen.</summary>
    static void PaintScreens(Node n, Material screen)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
            for (int s = 1; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                var m = mi.Mesh.SurfaceGetMaterial(s) as StandardMaterial3D;
                if (m?.AlbedoTexture == null || m.AlbedoTexture.ResourceName.ToLowerInvariant() != "monitortexture.jpg")
                    mi.SetSurfaceOverrideMaterial(s, screen);
            }
        foreach (var c in n.GetChildren()) PaintScreens(c, screen);
    }

    static Texture2D? Tex(string cb) => TextureCache.Load(GamePaths.Resolve(cb));

    /// <summary>The room whose controls lift a checkpoint's lockdown, as its monitor tells anyone who
    /// reads it: the light containment one is held from room2sl's lever, the heavy containment one
    /// until SCP-008's container is sealed.</summary>
    /// <summary>Where the controls in a lockdown control room are (Godot): room2sl's lever up in the monitoring room,
    /// SCP-008's container lid. NPCs walk up to this to work them.</summary>
    public static Vector3? ControlPoint(RoomInstance control) =>
        (control.Template.Name switch { "room2sl" => 19, "008" => 1, _ => -1 }) is int o && o >= 0 && control.Objects.TryGetValue(o, out var p)
            ? Units.FromBlitz(p.X, p.Y, p.Z) : null;

    public static string? ControlRoomFor(string checkpoint) => checkpoint switch { "checkpoint1" => "room2sl", "checkpoint2" => "008", _ => null };

    /// <summary>An NPC at the control room works it (NPC design 2026-12-09): pulls 079's lever down
    /// in room2sl, or shuts SCP-008's lid. True if the lockdown is now lifted.</summary>
    public bool NpcLiftLockdown(RoomInstance control)
    {
        string? cp = null;
        if (control.Template.Name == "room2sl" && Find("room2sl") is { } esl)
        {
            if (Facility.LeverByObj.GetValueOrDefault((control, 19)) is { } lever) { lever.Pitch = -80; Sfx.Play3D(lever, "SFX\\Interact\\LeverFlip.ogg"); }
            esl.State3 = 0;
            cp = "checkpoint1";
        }
        else if (control.Template.Name == "008" && Find("008") is { } e8)
        {
            if (_lids.TryGetValue(control, out var lid)) lid.Frame = 35;
            if (e8.State < 2) { e8.State = 2; if (_container008 != null && IsInstanceValid(_container008)) Sfx.Play3D(_container008, "SFX\\Interact\\LeverFlip.ogg"); }
            foreach (var di in control.RoomDoors) if (Facility.DoorFor(di) is { } d) d.Locked = false;
            cp = "checkpoint2";
        }
        if (cp == null) return false;
        foreach (var e in _events)
            if (e.Room?.Template.Name == cp)
            {
                TurnCheckpointMonitorsOff(cp == "checkpoint1" ? 0 : 1);
                foreach (var di in e.Room.RoomDoors) if (Facility.DoorFor(di) is { } d) d.Locked = false;
            }
        ScpcbD.World.Npcs.Population.DoorsChanged();   // whoever lifted it asks for the way out at once
        return true;
    }

    /// <summary>UpdateCheckpointMonitors: the lockdown screen, flashing on MonitorTimer.</summary>
    void UpdateCheckpointMonitors(int id)
    {
        _updateCheckpoint[id] = true;
        var m = _monitorScreen[id];
        m.AlbedoColor = Colors.White;
        m.AlbedoTexture = _monitorTimer[id] < 50 ? Tex("GFX\\map\\LockdownScreen2.jpg") : Tex(id == 0 ? "GFX\\map\\LockdownScreen3.jpg" : "GFX\\map\\LockdownScreen.jpg");
    }

    void TurnCheckpointMonitorsOff(int id)
    {
        _updateCheckpoint[id] = false;
        _monitorTimer[id] = 0;
        _monitorScreen[id].AlbedoTexture = null;
        _monitorScreen[id].AlbedoColor = Colors.Black;
    }

    /// <summary>TimeCheckpointMonitors (main loop).</summary>
    void TimeCheckpointMonitors()
    {
        for (int i = 0; i < 2; i++)
            if (_updateCheckpoint[i]) _monitorTimer[i] = _monitorTimer[i] < 100 ? Mathf.Min(_monitorTimer[i] + 1, 100) : 0;
    }

    float DeltaYawFromPlayer(Vector3 b) => Mathf.Wrap(YawTo(PB, b) - Player.YawDeg, 0, 360);

    // ---------------------------------------------------------------- checkpoint

    readonly Dictionary<EventInstance, Prop?> _scp1048 = new();
    readonly Dictionary<EventInstance, (AudioStreamPlayer3D? a, AudioStreamPlayer3D? b)> _cpDoorSfx = new();

    bool Checkpoint(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom == r)
        {
            // the zone stinger when the player passes through the gate
            // (layout 3: a checkpoint turned sideways has its higher zone east or west: cpSide +1 / -1)
            bool past = r.Extra.TryGetValue("cpSide", out var cs) && cs is int side ? (side > 0 ? PB.X > r.X : PB.X < r.X) : PB.Z < r.Z;
            if (e.State2 == 0 && past)
            {
                Sfx.Play2D(this, r.Template.Name == "checkpoint1" ? "SFX\\Ambient\\ToZone2.ogg" : "SFX\\Ambient\\ToZone3.ogg");
                e.State2 = 1;
            }
            _scp1048.TryGetValue(e, out var m);
            if (e.State3 == 0)
            {
                if (Rand(2) == 1 && Award(ScpcbD.Core.Achievements.A1048) && r.Objects.TryGetValue(0, out var o))
                {
                    m = MakeProp("GFX\\npcs\\scp-1048.b3d", new Vector3(o.X, o.Y, o.Z), 0.05f);
                    m?.SetFrame(267);
                }
                _scp1048[e] = m;
                e.State3 = 1;
            }
            else if (m != null)
            {
                var mb = B(m.Holder.GlobalPosition);
                // PointEntity obj, Collider: RotateEntity -90, yaw, 0 (the model lies on its back)
                if (e.State3 is 1 or 2) m.Pose(-90, YawTo(mb, PB));
                float angle = DeltaYawFromPlayer(mb);
                if (e.State3 == 1) { if (angle < 40 || angle > 320) e.State3 = 2; }
                else if (e.State3 == 2) { m.Animate2(267, 283, 0.3f, false); if (m.Frame >= 283) e.State3 = 3; }
                else if (e.State3 == 3) { m.Animate2(283, 267, -0.2f, false); if (m.Frame <= 267) e.State3 = 4; }
                else if (e.State3 == 4 && angle > 90 && angle < 270)
                {
                    m.Free(); _scp1048[e] = null; e.State3 = 5;
                }
            }
        }

        var d0 = Facility.DoorFor(r.RoomDoors[0]);
        var d1 = Facility.DoorFor(r.RoomDoors[1]);
        if (d0 == null || d1 == null) return false;
        if (r.Template.Name == "checkpoint2")
        {
            // locked down until SCP-008's container is closed
            var e008 = Find("008");
            if (e008 != null)
            {
                if (e008.State == 2 || Facility.Layout.CutOff008)
                {
                    if (d0.Locked) { TurnCheckpointMonitorsOff(1); d0.Locked = false; d1.Locked = false; }
                }
                else if (Dist(r) < 12) { UpdateCheckpointMonitors(1); d0.Locked = true; d1.Locked = true; }
            }
        }
        else if (Find("room2sl") is { } esl && Dist(r) < 12)
        {
            // SCP-079 can lock the light containment checkpoint from room2sl's lever
            if (esl.State3 == 0) { TurnCheckpointMonitorsOff(0); d0.Locked = false; d1.Locked = false; }
            else { UpdateCheckpointMonitors(0); d0.Locked = true; d1.Locked = true; }
        }

        float open = d0.Open ? 1 : 0;
        if (open != e.State)
        {
            _cpDoorSfx[e] = (Sfx.Play3D(d0, "SFX\\Door\\DoorCheckpoint.ogg"), Sfx.Play3D(d1, "SFX\\Door\\DoorCheckpoint.ogg"));
        }
        e.State = open;
        return false;
    }

    // ---------------------------------------------------------------- room2fan / room2offices2

    bool Room2Fan(EventInstance e)
    {
        // State: on/off timer, State2: fan on, State3: fan speed
        var r = e.Room;
        _fans.TryGetValue(r, out var fan);
        if (PlayerRoom == r && fan != null)
        {
            _fanPitch[r] = (_fanPitch[r] + e.State3) % 360;
            fan.Pose(_fanPitch[r], r.Angle);
            // each fan room its own loop: one shared player was started by the room you're in and stopped by every other
            // fan room on the same tick, so it stuttered and restarted (user 2026-12-17: "fan audio does not sound right")
            var loop = _eventLoops.GetValueOrDefault(e);
            if (e.State3 > 0.01f) LoopAt(ref loop, fan.Holder, "SFX\\Ambient\\Room ambience\\Fan.ogg", 5, e.State3 / 4f);
            else loop?.Stop();
            _eventLoops[e] = loop;
            e.State3 = Units.CurveValue(e.State2 * 5, e.State3, 150);
        }
        else if (_eventLoops.GetValueOrDefault(e) is { } far && IsInstanceValid(far) && far.Playing) far.Stop();
        if (Dist(r) < 16)
        {
            if (e.State < 0)
            {
                e.State = Rand(15, 30) * 70;
                float temp = e.State2;
                e.State2 = Rand(0, 1);
                if (PlayerRoom != r) e.State3 = e.State2 * 5;
                else if (fan != null)
                {
                    if (temp == 0 && e.State2 == 1) Sfx.Play3D(fan.Holder, "SFX\\Ambient\\Room ambience\\FanOn.ogg", 8);
                    else if (temp == 1 && e.State2 == 0) Sfx.Play3D(fan.Holder, "SFX\\Ambient\\Room ambience\\FanOff.ogg", 8);
                }
            }
            else e.State -= 1;
        }
        return false;
    }

    bool Room2Offices2(EventInstance e)
    {
        // the rubber duck moves while the player blinks
        if (PlayerRoom != e.Room || Player.BlinkTimer >= -8 || Player.BlinkTimer <= -12) return false;
        if (!_ducks.TryGetValue(e.Room, out var duck)) return false;
        int i = Rand(1, 4);
        if (!e.Room.Objects.TryGetValue(i, out var o)) return false;
        duck.Holder.Position = Units.FromBlitz(o.X, o.Y, o.Z);
        duck.Pose(0, Rnd(360));
        return false;
    }

    // ---------------------------------------------------------------- SCP-008

    AudioStreamPlayer3D? _alarm008;
    Node3D? _container008;

    bool Scp008(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom != r) return false;
        ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A008);
        _lids.TryGetValue(r, out var lid);
        _alarmLight.TryGetValue(r, out var light);
        var c0 = Obj(e, 0);
        if (_container008 == null || !IsInstanceValid(_container008))
        {
            _container008 = new Node3D { Position = Units.FromBlitz(c0.X, c0.Y, c0.Z) };
            AddChild(_container008);
        }
        var d0 = Facility.DoorFor(r.RoomDoors[0]);
        var d1 = Facility.DoorFor(r.RoomDoors[1]);
        var d2 = Facility.DoorFor(r.RoomDoors[2]);
        if (e.State == 0)
        {
            // move SCP-173 into the room if it is far enough away
            if (Scp173 != null && Scp173.Idle < 2 && Scp173.GlobalPosition.DistanceTo(Player.GlobalPosition) / K > CbAtmosphere.HideDistance)
            {
                var s = Obj(e, 3);
                Scp173.PlaceAt(new Vector3(s.X, 0.5f, s.Z));
            }
            e.State = 1;
        }
        else if (e.State == 1)
        {
            LoopAt(ref _alarm008, _container008, "SFX\\Alarm\\Alarm.ogg", 5, 1);
            if (light != null) light.Visible = Time.GetTicksMsec() % 1000 < 500;

            float dist = PB.DistanceTo(c0);
            if (dist < 2.0f)
            {
                if (d0 != null) d0.Locked = true;
                if (d1 != null) d1.Locked = true;
                if (e.State2 == 0)
                {
                    if (_glass.TryGetValue(r, out var glass)) glass.Visible = true;
                    var atk = Obj(e, 4);
                    if (Scp173 != null && B(Scp173.GlobalPosition).DistanceTo(atk) < 3.0f
                        && (Player.BlinkTimer < -10 || !Scp173.ModelInView()) && Scp173.Idle == 0)
                    {
                        // SCP-173 smashes through the window
                        Scp173.PlaceAt(new Vector3(atk.X, 0.5f, atk.Z));
                        if (glass != null) glass.Visible = false;
                        if (Player.WearingHazmat == 0)
                        {
                            Player.Injuries += 0.1f;
                            if (Player.Infect == 0) Player.Infect = 1;
                            Messages.Show("The window shattered and a piece of glass cut your arm.", 70 * 8);
                        }
                        Sfx.Play3D(_container008, "SFX\\General\\GlassBreak.ogg");
                        e.State2 = 1;
                    }
                }
                if (dist < 1.0f && lid != null && InView(_container008.GlobalPosition))
                {
                    // grab the lid and pull it shut
                    if (Interaction != null) Interaction.EventHand = _container008;
                    if (Player.UseDown)
                        lid.Frame = Mathf.Clamp(lid.Frame + Mathf.Clamp(-(Interaction?.LastMouseDy ?? 0), -10, 10), 35, 89);
                }
                if (Player.WearingHazmat == 0 && Player.Bloodloss > 0 && Player.Infect == 0) Player.Infect = 1;
            }
            lid?.Pose(lid.Frame, r.Angle);
            ProtocolG2(e, dist < 2.0f, lid != null && lid.Frame < 40);
            if (lid != null && lid.Frame < 40)
            {
                e.State = 2;
                Sfx.Play2D(this, "SFX\\Interact\\LeverFlip.ogg");
            }
        }
        else
        {
            _alarm008?.Stop();
            if (light != null) light.Visible = false;
            if (d0 != null) d0.Locked = false;
            if (d1 != null) d1.Locked = false;
            if (d2 != null) d2.Locked = false;
            if (lid == null) return true;
            lid.Frame = CurveAngle(1, lid.Frame, 15);
            lid.Pose(lid.Frame, r.Angle);
            if (lid.Frame <= 1.0f) return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- UpdateInfect

    NpcHuman? _infectScientist;
    bool _infectSceneSecond;
    AudioStreamPlayer? _infectVoice;
    // co-op: each player's own SCP-008 infection (it used to run on the host alone; user 2026-12-21, cover the gaps)
    readonly Dictionary<PlayerController, (NpcHuman? sci, bool second, AudioStreamPlayer? voice)> _infectOf = new();
    /// <summary>The infection's screen tint: only the local player's (a joined player's machine works out its own).</summary>
    float InfectHud { set { if (Player.IsLocal) GameHud.InfectAlpha = value; } }

    void UpdateInfect()
    {
        foreach (var pl in Players.All.Count > 0 ? Players.All : _soloList(Player))
        {
            if (!IsInstanceValid(pl)) continue;
            using var __f = Players.FocusOn(pl);
            _infectOf.TryGetValue(pl, out var st);
            (_infectScientist, _infectSceneSecond, _infectVoice) = st;
            UpdateInfectOne();
            if (_infectScientist != null || pl.Infect > 0) _infectOf[pl] = (_infectScientist, _infectSceneSecond, _infectVoice);
            else _infectOf.Remove(pl);
        }
    }

    /// <summary>The joined player's own tint, from the infection the host sends them.</summary>
    internal static float InfectTint(float infect)
    {
        if (infect <= 0) return 0;
        float ms = Time.GetTicksMsec();
        if (infect < 93) return Mathf.Min(Mathf.Pow(infect * 0.2f, 2) / 1000f, 0.5f) * (Mathf.Sin(Mathf.DegToRad(ms / 8f)) + 2);
        return 0.5f * (Mathf.Sin(Mathf.DegToRad(ms / (infect < 94.7f ? 8f : 5f))) + 2);
    }

    void UpdateInfectOne()
    {
        var p = Player;
        string here = PlayerRoom?.Template.Name ?? "";
        bool teleport = here switch
        {
            "room860" => Find("room860")?.State != 1,
            "dimension1499" or "pocketdimension" or "gatea" => false,
            "exit1" => PB.Y <= 1040 * RS,
            _ => true,
        };
        if (p.Infect <= 0 || p.KillTimer < 0) { InfectHud = 0; return; }

        float ms = Time.GetTicksMsec();
        if (p.Infect < 93)
        {
            float temp = p.Infect;
            p.Infect = Mathf.Min(p.Infect + 0.002f, 100);
            InfectHud = Mathf.Min(Mathf.Pow(p.Infect * 0.2f, 2) / 1000f, 0.5f) * (Mathf.Sin(Mathf.DegToRad(ms / 8f)) + 2);
            for (int i = 0; i <= 6; i++)
                if (p.Infect > i * 15 + 10 && temp <= i * 15 + 10) Sfx.Play2D(this, $"SFX\\SCP\\008\\Voices{i}.ogg");
            if (p.Infect > 20 && temp <= 20) Messages.Show("You feel kinda feverish.", 70 * 6);
            else if (p.Infect > 40 && temp <= 40) Messages.Show("You feel nauseated.", 70 * 6);
            else if (p.Infect > 60 && temp <= 60) Messages.Show("The nausea's getting worse.", 70 * 6);
            else if (p.Infect > 80 && temp <= 80) Messages.Show("You feel very faint.", 70 * 6);
            else if (p.Infect >= 91.5f)
            {
                p.BlinkTimer = Mathf.Max(Mathf.Min(-10 * (p.Infect - 91.5f), p.BlinkTimer), -10);
                p.IsZombie = true;
                p.Playable = false;
                if (p.Infect >= 92.7f && temp < 92.7f && teleport && Facility.FindRoom("008") is { } r008
                    && r008.Objects.TryGetValue(7, out var o7) && r008.Objects.TryGetValue(6, out var o6))
                {
                    // wake up in SCP-008's observation room, next to a scientist
                    PutPlayer(o7.X, o7.Y, o7.Z);
                    Facility.PlayerRoom = r008; PlayerRoom = r008;
                    _infectScientist = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(o6.X, o6.Y + 0.2f, o6.Z));
                    _infectScientist.ChangeTexture(3);
                    _infectScientist.State = 6;
                    _infectVoice = Sfx.Play2D(this, "SFX\\SCP\\008\\KillScientist1.ogg");
                    _infectSceneSecond = false;
                    p.Playable = true;
                }
            }
            return;
        }

        {
            float temp = p.Infect;
            p.Infect = Mathf.Min(p.Infect + 0.004f, 100);
            var sci = _infectScientist;
            if (teleport && sci != null && IsInstanceValid(sci))
            {
                var sb = sci.B;
                if (p.Infect < 94.7f)
                {
                    InfectHud = 0.5f * (Mathf.Sin(Mathf.DegToRad(ms / 8f)) + 2);
                    if (p.Infect > 94.5f) p.BlinkTimer = Mathf.Max(Mathf.Min(-50 * (p.Infect - 94.5f), p.BlinkTimer), -10);
                    p.YawDeg = YawTo(PB, sb);
                    sci.Yaw = YawTo(sb, PB);
                    p.ForceMove = 0.75f;
                    p.Injuries = 2.5f; p.Bloodloss = 0;
                    p.Playable = true;
                    sci.Animate(357, 381, 0.3f);
                }
                else if (p.Infect < 98.5f)
                {
                    InfectHud = 0.5f * (Mathf.Sin(Mathf.DegToRad(ms / 5f)) + 2);
                    p.ForceMove = 0;
                    p.Playable = false;
                    p.YawDeg = YawTo(PB, sb);
                    if (temp < 94.7f)
                    {
                        if (_infectVoice != null && IsInstanceValid(_infectVoice)) _infectVoice.Stop();
                        _infectVoice = Sfx.Play2D(this, "SFX\\SCP\\008\\KillScientist2.ogg");
                        p.Kill("Subject D-9341 found ingesting Dr. [REDACTED] at Sector [REDACTED]. Subject was immediately terminated by Nine-Tailed Fox and sent for autopsy. "
                            + "SCP-008 infection was confirmed, after which the body was incinerated.");
                    }
                    if (!_infectSceneSecond) { sci.Animate(13, 19, 0.3f, false); if (sci.Frame >= 19) _infectSceneSecond = true; }
                    else { sci.Animate(19, 13, -0.3f); if (sci.Frame <= 13) _infectSceneSecond = false; }
                }
            }
            else
            {
                p.BlinkTimer = Mathf.Max(Mathf.Min(-10 * (p.Infect - 96), p.BlinkTimer), -10);
                string msg = "";
                if (here is "gatea" or "exit1")
                    msg = $"Subject D-9341 found wandering around Gate {(here == "gatea" ? "A" : "B")}. Subject was immediately terminated by Nine-Tailed Fox and sent for autopsy. "
                        + "SCP-008 infection was confirmed, after which the body was incinerated.";
                else if (here == "dimension1499")
                    msg = "The whereabouts of SCP-1499 are still unknown, but a recon team has been dispatched to investigate reports of a violent attack to a church in the Russian town of [REDACTED].";
                p.Kill(msg);
            }
        }
    }
}
