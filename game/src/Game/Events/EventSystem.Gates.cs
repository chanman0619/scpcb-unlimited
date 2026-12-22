using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// The way out. room2ccont's levers (lighting, remote door control); room079, where SCP-079 talks
/// to the player once remote door control is off and, when it is switched back on, unlocks both
/// gates; and the gate entrances (exit1 for Gate B, gateaentrance for Gate A), whose big doors
/// refuse to open until then and whose elevators lead up to the surface.
/// </summary>
public partial class EventSystem
{
    /// <summary>The console's "unlockexits": both gates unlocked, their doors open, remote door control on.</summary>
    public void UnlockExits()
    {
        foreach (var e in _events)
        {
            if (e.Name == "gateaentrance") { e.State3 = 1; if (Facility.DoorFor(e.Room.RoomDoors[1]) is { } d) d.Open = true; }
            if (e.Name == "exit1") { e.State3 = 1; if (Facility.DoorFor(e.Room.RoomDoors[4]) is { } d) d.Open = true; }
        }
        DoorNode.RemoteDoorOn = true;
    }

    // ---------------------------------------------------------------- room2ccont

    bool Room2ccont(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom != r) return false;
        var secondary = Facility.LeverByObj.GetValueOrDefault((r, 3));
        var remote = Facility.LeverByObj.GetValueOrDefault((r, 5));
        // EntityPick(Camera, 1.5) on the secondary lighting lever: something shuts it off
        if (secondary != null && e.State == 0)
        {
            var cam = Player.Camera;
            var to = secondary.Handle.GlobalPosition - cam.GlobalPosition;
            if (to.Length() / K < 1.5f && to.Normalized().Dot(-cam.GlobalBasis.Z) > 0.985f)
            {
                e.State = 1;
                Sfx.Play2D(this, "SFX\\Horror\\Horror7.ogg");
                Sfx.Play2D(this, "SFX\\Interact\\LeverFlip.ogg");
            }
        }
        if (secondary != null)
        {
            bool prev = e.State2 == 1;
            e.State2 = secondary.On ? 1 : 0;
            if (prev != secondary.On && e.State > 0) Sfx.Play3D(secondary, "SFX\\General\\LightSwitch.ogg");
            if (e.State > 0 && e.State < 200)
            {
                e.State += 1;
                secondary.Pitch = Units.CurveValue(-85, secondary.Pitch, 5);
            }
        }
        // (user 2026-12-14: SCP-079 crashed or unplugged no longer takes remote door control with it - the lever is then
        // the only thing between you and the gates)
        if (remote != null) DoorNode.RemoteDoorOn = remote.On;
        return false;
    }

    // ---------------------------------------------------------------- room079

    Prop? _079;
    /// <summary>SCP-079's computer, for the S-NAV Ultimate's red "079" (user 2026-12-14: it didn't show).</summary>
    public static Node3D? Scp079Node;
    MeshInstance3D? _079Face;
    StandardMaterial3D? _079FaceMat;
    AudioStreamPlayer? _079Voice;

    void Build079(RoomInstance r)
    {
        // the annex's SCP-079 room is under this one (Room079Annex): its computer is SCP-079, not CB's
        if (ScpcbD.World.Room079Annex.Replaced == r) return;
        if (!r.Objects.TryGetValue(0, out var o)) return;
        _079 = MakeProp("GFX\\map\\079.b3d", new Vector3(o.X, o.Y, o.Z), 1.3f, 0, r.Angle + 180);
        if (_079 == null) return;
        Scp079Node = _079.Holder;
        // the face sprite: child of the model at (0.082, 0.119, 0.010), turned 13, moved 0.022 out
        _079FaceMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        _079Face = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.18f, 0.145f) * 1.3f * K }, MaterialOverride = _079FaceMat, Visible = false };
        var basis = ModelBuilder.BlitzEuler(0, r.Angle + 180 + 13, 0);
        var local = ModelBuilder.BlitzEuler(0, r.Angle + 180, 0) * (new Vector3(0.082f, 0.119f, -0.010f) * 1.3f * K) + basis * new Vector3(0, 0, 0.022f * 1.3f * K);
        _079Face.Basis = basis;
        _079Face.Position = local;
        _079.Holder.AddChild(_079Face);
    }

    void Show079Face(int pic)
    {
        if (_079Face == null || _079FaceMat == null) return;
        _079FaceMat.AlbedoTexture = TextureCache.Load(GamePaths.Resolve(pic == 0 ? "GFX\\AIface.jpg" : "GFX\\AIface2.jpg"));
        _079Face.Visible = true;
    }

    bool VoicePlaying(AudioStreamPlayer? p) => p != null && IsInstanceValid(p) && p.Playing;

    bool Room079(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom == r)
        {
            if (e.State == 0)
            {
                var o2 = Obj(e, 2);
                var g = SpawnHuman(NpcHuman.Kind.Guard, o2 + new Vector3(0, 0.5f, 0));
                g.Yaw = YawTo(o2, new Vector3(r.X, 0, r.Z));
                g.SetFrame(288);
                g.State = 8;
                e.State = 1;
            }
            if (Audio != null) Audio.EventMusic = 4;
            var d0 = Facility.DoorFor(r.RoomDoors[0]);
            var ai = Obj(e, 0);
            bool gone079 = ScpcbD.Annex.AnnexScp079.Dead || ScpcbD.Player.Electronics.Crashed079;
            if (DoorNode.RemoteDoorOn && !gone079)
            {
                // SCP-079 holds its door shut while it controls the doors
                if (d0 != null && d0.Open && (d0.OpenState > 50 || d0.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 0.5f))
                {
                    d0.OpenState = Mathf.Min(d0.OpenState, 50);
                    d0.Open = false;
                    Sfx.Play2D(this, "SFX\\Door\\DoorError.ogg");
                }
            }
            else if (gone079) { if (_079Face != null) _079Face.Visible = false; if (_079Voice != null && IsInstanceValid(_079Voice)) _079Voice.Stop(); }
            else if (e.State < 10000)
            {
                if (e.State == 1) e.State = 2;
                else if (e.State == 2)
                {
                    if (PB.DistanceTo(ai) < 3.0f && Award(ScpcbD.Core.Achievements.A079))
                    {
                        e.State = 3;
                        e.State2 = 1;
                        _079Voice = Sfx.Play2D(this, "SFX\\SCP\\079\\Speech.ogg");
                    }
                }
                else if (e.State < 2000)
                {
                    if (VoicePlaying(_079Voice))
                    {
                        if (Rand(3) == 1) Show079Face(0);
                        else if (Rand(10) == 1 && _079Face != null) _079Face.Visible = false;
                    }
                    else
                    {
                        _079Voice = null;
                        Show079Face(1);
                        e.State += 1;
                    }
                }
                else if (PB.DistanceTo(ai) < 2.5f)
                {
                    e.State = 10001;
                    if (_079Voice != null && IsInstanceValid(_079Voice)) _079Voice.Stop();
                    _079Voice = Sfx.Play2D(this, "SFX\\SCP\\079\\Refuse.ogg");
                }
            }
            else
            {
                if (_079Voice != null)
                {
                    if (!VoicePlaying(_079Voice)) { _079Voice = null; Show079Face(1); }
                    else if (Rand(3) == 1) Show079Face(0);
                    else if (Rand(10) == 1 && _079Face != null) _079Face.Visible = false;
                }
            }
        }

        if (e.State2 == 1 && DoorNode.RemoteDoorOn)
        {
            // remote door control back on: SCP-079 opens the gates
            // (unplugged or crashed it says nothing; the gates are free all the same: user 2026-12-22)
            if (_079Voice != null && IsInstanceValid(_079Voice)) _079Voice.Stop();
            if (!ScpcbD.Annex.AnnexScp079.Dead && !ScpcbD.Player.Electronics.Crashed079)
            {
                // over the intercom, to everyone (co-op: only the player the event was about heard it)
                using (ScpcbD.Player.Players.FocusOn(ScpcbD.Player.Players.Local)) _079Voice = Sfx.Play2D(this, "SFX\\SCP\\079\\GateB.ogg");
                foreach (var p in ScpcbD.Player.Players.All.ToArray()) if (!p.IsLocal) ScpcbD.Core.Announcements.PlayFor(p, "SFX\\SCP\\079\\GateB.ogg");
            }
            if (System.Array.Exists(ScpcbD.Core.CmdArgs.All, x => x.StartsWith("--gate079"))) GD.Print($"gate079 gates freed, voice {VoicePlaying(_079Voice)}");
            e.State2 = 2;
            foreach (var e2 in _events) if (e2.Name is "exit1" or "gateaentrance") e2.State3 = 1;
        }
        return false;
    }

    // ---------------------------------------------------------------- gate entrances

    /// <summary>The gate's big door: locked without remote door control, and until SCP-079 has
    /// unlocked the gates it slams back shut. Returns true once the way is open.</summary>
    bool GateDoor(EventInstance e, DoorNode? door)
    {
        if (door == null) return false;
        if (!DoorNode.RemoteDoorOn) { door.Locked = true; return false; }
        door.Locked = false;
        // SCP-079 dead or crashed: nothing holds the gates once remote door control is on
        if (e.State3 == 0 && (ScpcbD.Annex.AnnexScp079.Dead || ScpcbD.Player.Electronics.Crashed079)) e.State3 = 1;
        if (e.State3 == 0)
        {
            if (door.Open && (door.OpenState > 50 || door.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 0.5f))
            {
                door.OpenState = Mathf.Min(door.OpenState, 50);
                door.Open = false;
                Sfx.Play3D(door, "SFX\\Door\\DoorError.ogg");
            }
            return false;
        }
        return true;
    }

    /// <summary>SCP-096 is after the player (not idle in its room, State 0/5).</summary>
    bool Hunting096 => Scp096 != null && IsInstanceValid(Scp096) && Scp096.State != 0 && Scp096.State != 5;

    AudioStreamPlayer? _slam096;

    /// <summary>Update096ElevatorEvent: with SCP-096 hunting, stepping into the gate elevator jams it. It
    /// appears outside the doors, slams them for seven seconds while they stay a crack open, then they
    /// burst open and it comes in.</summary>
    float Elevator096(float state, DoorNode? d, System.Numerics.Vector3 elevator)
    {
        if (d == null || Scp096 is not { } s) return state;
        float prev = state;
        if (state < 0) { state = 0; prev = 0; }
        if (d.OpenState == 0 && !d.Open)
        {
            var pc = PB + new Vector3(0, 0.3f, 0);
            float reach = 280 * RS + 0.015f;
            if (Mathf.Abs(pc.X - elevator.X) <= reach && Mathf.Abs(pc.Z - elevator.Z) <= reach && Mathf.Abs(pc.Y - elevator.Y) <= reach)
            {
                d.Locked = true;
                if (state == 0)
                {
                    // TeleportEntity to the door frame, face the elevator, step back half a unit
                    var f = B(d.GlobalPosition);
                    float yaw = Mathf.RadToDeg(Mathf.Atan2(-(elevator.X - f.X), elevator.Z - f.Z));
                    var back = new Vector3(Mathf.Sin(Mathf.DegToRad(yaw)), 0, -Mathf.Cos(Mathf.DegToRad(yaw))) * 0.5f;
                    s.PlaceAt(new Vector3(f.X + back.X, f.Y + 1.0f, f.Z + back.Z));
                    s.Yaw = yaw;
                    s.State = 6;
                    s.SetFrameExt(0);
                    state += 1.4f;
                }
            }
        }
        if (state > 0)
        {
            if (prev == 0) _slam096 = Sfx.Play2D(this, "SFX\\SCP\\096\\ElevatorSlam.ogg");
            if (state > 70 * 1.9f && state < 70 * 2 + 1) Player.CameraShake = 7;
            else if (state > 70 * 4.2f && state < 70 * 4.25f + 1) Player.CameraShake = 1;
            else if (state > 70 * 5.9f && state < 70 * 5.95f + 1) Player.CameraShake = 1;
            else if (state > 70 * 7.25f && state < 70 * 7.3f + 1)
            {
                Player.CameraShake = 1;
                d.FastOpen = 1; d.Open = true;
                s.State = 4; s.LastSeen = true;
            }
            else if (state > 70 * 8.1f && state < 70 * 8.15f + 1) Player.CameraShake = 1;
            if (state <= 70 * 8.1f) d.OpenState = Mathf.Min(d.OpenState, 20);
            state += 1.4f;
        }
        return state;
    }

    /// <summary>--096elevator: SCP-096 hunting from far off, the player standing in the Gate A entrance elevator.</summary>
    public void Test096Elevator(int frame)
    {
        var r = Facility.FindRoom("gateaentrance");
        if (r == null || !r.Objects.TryGetValue(0, out var c0)) return;
        if (frame == 60)
        {
            var s = Spawn096(new Vector3(r.X + 6, 0.5f, r.Z + 6));
            s.State = 4;
            Player.Teleport(Units.FromBlitz(c0.X, c0.Y + 0.05f, c0.Z), 0);
            Facility.DoorFor(r.RoomDoors[0])?.SnapClosed();
            if (Find("gateaentrance") is { } ge) ge.State3 = 1; // gate unlocked
            Facility.PlayerRoom = r; GD.Print($"096el room centre ({r.X},{r.Y},{r.Z})");
        }
        if (frame > 60 && frame % 35 == 0 && Find("gateaentrance") is { } e && Scp096 is { } n && Facility.DoorFor(r.RoomDoors[0]) is { } d)
            GD.Print($"096el t={frame}: ev {e.State:0} 096 state {n.State} at {B(n.GlobalPosition).ToString("0.0")} door open {d.Open} openstate {d.OpenState:0} locked {d.Locked} shake {Player.CameraShake:0.0} room {PlayerRoom?.Template.Name} pb {PB.ToString("0.00")} c0 ({c0.X:0.00},{c0.Y:0.00},{c0.Z:0.00}) remote {DoorNode.RemoteDoorOn} st3 {e.State3}");
    }

    bool Exit1(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        // the gate's big door is its own lock; the elevator always runs once the player can reach it (user 2026-12-18)
        GateDoor(e, Facility.DoorFor(e.Room.RoomDoors[4]));
        {
            if (Hunting096 && e.Room.Objects.TryGetValue(8, out var el)) e.State2 = Elevator096(e.State2, Facility.DoorFor(e.Room.RoomDoors[0]), el);
            else e.State2 = Elevator(e, e.State2, 0, 1, 8, 9);
        }
        // UpdateEndings: above ground
        if (PB.Y + 0.3f > 1040 * RS) { WorldState.EscapeGate = WorldState.GateLetter(e.Room); return Exit1Surface(e); }
        return false;
    }

    bool GateAEntrance(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom != r) return false;
        // the gate's big door is its own lock; the elevator always runs once the player can reach it (user 2026-12-18)
        GateDoor(e, Facility.DoorFor(r.RoomDoors[1]));
        var gatea = Facility.FindRoom("gatea");
        if (gatea == null || !r.Objects.TryGetValue(0, out var c0) || !gatea.Objects.TryGetValue(100, out var c1)) return false;
        var d0 = Facility.DoorFor(r.RoomDoors[0]);
        var d1 = Facility.DoorFor(gatea.RoomDoors[1]);
        if (d0 == null || d1 == null) return false;
        float before = e.State;
        if (Hunting096) e.State = Elevator096(e.State, d0, c0);
        else e.State = UpdateElevators(e.State, d0, d1, new Vector3(c0.X, c0.Y, c0.Z), new Vector3(c1.X, c1.Y, c1.Z), e);
        if (!WorldState.Contained106 && e.State < -1.5f && before >= -1.5f)
            Sfx.Play2D(this, "SFX\\SCP\\106\\Laugh.ogg");
        if (PB.DistanceTo(new Vector3(c1.X, c1.Y, c1.Z)) < 4.0f)
        {
            // arrived at Gate A (or C, D...: they share its surface)
            d1.Locked = true;
            WorldState.EscapeGate = WorldState.GateLetter(r);
            Facility.PlayerRoom = gatea; PlayerRoom = gatea;
            return true;
        }
        return false;
    }
}
