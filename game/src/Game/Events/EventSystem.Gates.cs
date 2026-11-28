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
        if (remote != null) DoorNode.RemoteDoorOn = remote.On;
        return false;
    }

    // ---------------------------------------------------------------- room079

    Prop? _079;
    MeshInstance3D? _079Face;
    StandardMaterial3D? _079FaceMat;
    AudioStreamPlayer? _079Voice;

    void Build079(RoomInstance r)
    {
        if (!r.Objects.TryGetValue(0, out var o)) return;
        _079 = MakeProp("GFX\\map\\079.b3d", new Vector3(o.X, o.Y, o.Z), 1.3f, 0, r.Angle + 180);
        if (_079 == null) return;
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
            if (DoorNode.RemoteDoorOn)
            {
                // SCP-079 holds its door shut while it controls the doors
                if (d0 != null && d0.Open && (d0.OpenState > 50 || d0.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 0.5f))
                {
                    d0.OpenState = Mathf.Min(d0.OpenState, 50);
                    d0.Open = false;
                    Sfx.Play2D(this, "SFX\\Door\\DoorError.ogg");
                }
            }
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
            if (_079Voice != null && IsInstanceValid(_079Voice)) _079Voice.Stop();
            _079Voice = Sfx.Play2D(this, "SFX\\SCP\\079\\GateB.ogg");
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

    bool Exit1(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        if (GateDoor(e, Facility.DoorFor(e.Room.RoomDoors[4])))
            e.State2 = Elevator(e, e.State2, 0, 1, 8, 9);
        // UpdateEndings: above ground
        if (PB.Y + 0.3f > 1040 * RS) return Exit1Surface(e);
        return false;
    }

    bool GateAEntrance(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom != r) return false;
        if (!GateDoor(e, Facility.DoorFor(r.RoomDoors[1]))) return false;
        var gatea = Facility.FindRoom("gatea");
        if (gatea == null || !r.Objects.TryGetValue(0, out var c0) || !gatea.Objects.TryGetValue(100, out var c1)) return false;
        var d0 = Facility.DoorFor(r.RoomDoors[0]);
        var d1 = Facility.DoorFor(gatea.RoomDoors[1]);
        if (d0 == null || d1 == null) return false;
        float before = e.State;
        e.State = UpdateElevators(e.State, d0, d1, new Vector3(c0.X, c0.Y, c0.Z), new Vector3(c1.X, c1.Y, c1.Z), e);
        if (!WorldState.Contained106 && e.State < -1.5f && before >= -1.5f)
            Sfx.Play2D(this, "SFX\\SCP\\106\\Laugh.ogg");
        if (PB.DistanceTo(new Vector3(c1.X, c1.Y, c1.Z)) < 4.0f)
        {
            // arrived at Gate A
            d1.Locked = true;
            Facility.PlayerRoom = gatea; PlayerRoom = gatea;
            return true;
        }
        return false;
    }
}
