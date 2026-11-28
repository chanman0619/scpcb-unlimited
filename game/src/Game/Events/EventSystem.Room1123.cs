using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// SCP-1123 (UpdateEvents Case "room1123" and PickItem's Case "1123"): touching the skull in its
/// chamber throws you into a memory upstairs: wounded in a house, an officer at the door, a dash
/// through the rooms, the attic door, a beating, an execution, and back. Touching it anywhere else
/// kills you.
/// </summary>
public partial class EventSystem
{
    readonly Dictionary<int, Node3D> _1123 = new();
    float _1123PrevInjuries, _1123PrevBloodloss;
    NpcHuman? _officer;
    AudioStreamPlayer3D? _officerVoice;

    /// <summary>The player's collider (CB Collider), 0.3 above the feet.</summary>
    Vector3 PC => PB + new Vector3(0, 0.3f, 0);

    public static bool Force1123Click;

    void Touch1123()
    {
        if (Player.Wearing714 == 1) return;
        if (PlayerRoom?.Template.Name != "room1123")
        {
            WorldState.LightFlash = 7;
            Sfx.Play2D(this, @"SFX\SCP\1123\Touch.ogg");
            Player.Kill("Subject D-9341 was shot dead after attempting to attack a member of Nine-Tailed Fox. Surveillance tapes show that the subject had been wandering around the site approximately 9 minutes prior, shouting the phrase \"get rid of the four pests\" in chinese. SCP-1123 was found in [REDACTED] nearby, suggesting the subject had come into physical contact with it. How exactly SCP-1123 was removed from its containment chamber is still unknown.");
            return;
        }
        if (_events.Find(x => x.Name == "room1123") is not { } e) return;
        if (e.State == 0)
        {
            WorldState.LightFlash = 3;
            Sfx.Play2D(this, @"SFX\SCP\1123\Touch.ogg");
        }
        e.State = Mathf.Max(1, e.State);
    }

    /// <summary>The forest door frames and doors (door_frame.b3d / door.b3d, scaled per axis) and the invisible 1123_hb hitbox.</summary>
    void Build1123(RoomInstance r)
    {
        Node3D? Piece(string path, Vector3 b, Vector3 scale, float localYaw, bool solid, bool moving)
        {
            var m = ModelBuilder.Instantiate(GamePaths.Resolve(path));
            if (m == null) return null;
            m.Scale = scale * K;
            Node3D holder = !solid ? new Node3D() : moving ? new AnimatableBody3D { SyncToPhysics = false, CollisionLayer = 1, CollisionMask = 0 } : new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
            holder.Position = Units.FromBlitz(b.X, b.Y, b.Z);
            holder.Rotation = new Vector3(0, Mathf.DegToRad(localYaw + r.Angle), 0);
            holder.AddChild(m);
            if (solid)
            {
                var faces = new List<Vector3>();
                ModelBuilder.AppendCollisionFaces(m, m.Transform, faces);
                if (faces.Count > 0)
                {
                    var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
                    shape.SetFaces(faces.ToArray());
                    holder.AddChild(new CollisionShape3D { Shape = shape });
                }
            }
            AddChild(holder);
            return holder;
        }
        Vector3 O(int i) => r.Objects.TryGetValue(i, out var v) ? new Vector3(v.X, v.Y, v.Z) : new Vector3(r.X, r.Y, r.Z);
        var frame = new Vector3(45, 45, 80) * RS; var door = new Vector3(46, 45, 46) * RS;
        Piece(@"GFX\map\forest\door_frame.b3d", O(8), frame, 90, false, false);
        Piece(@"GFX\map\forest\door_frame.b3d", O(10), frame, 90, false, false);
        Piece(@"GFX\map\forest\door_frame.b3d", O(12), frame, 0, false, false);
        if (Piece(@"GFX\map\forest\door.b3d", O(9), door, 10, true, true) is { } d9) _1123[9] = d9;
        if (Piece(@"GFX\map\forest\door.b3d", O(11), door, 90, true, true) is { } d11) _1123[11] = d11;
        if (Piece(@"GFX\map\forest\door.b3d", O(13), door, 0, true, true) is { } d13) _1123[13] = d13;
        if (Piece(@"GFX\map\1123_hb.b3d", new Vector3(r.X, r.Y, r.Z), Vector3.One * RS, 0, true, false) is { } hb)
            foreach (var c in hb.GetChildren()) if (c is Node3D n3 && n3 is not CollisionShape3D) n3.Visible = false;
    }

    float DoorYaw1123(EventInstance e, int i) => _1123.TryGetValue(i, out var d) ? Mathf.Wrap(Mathf.RadToDeg(d.Rotation.Y) - e.Room.Angle, -180, 180) : 0;
    void SetDoorYaw1123(EventInstance e, int i, float yaw) { if (_1123.TryGetValue(i, out var d)) d.Rotation = new Vector3(0, Mathf.DegToRad(yaw + e.Room.Angle), 0); }

    bool Room1123(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        var r = e.Room;
        if (e.State == 1)
        {
            _1123PrevInjuries = Player.Injuries;
            _1123PrevBloodloss = Player.Bloodloss;
            _officer = SpawnHuman(NpcHuman.Kind.ClassD, Obj(e, 6));
            _officer.SwapModel(@"GFX\npcs\naziofficer.b3d");
            _officer.State = 3;
            var o4 = Obj(e, 4);
            PutPlayer(o4.X, o4.Y, o4.Z);
            Player.CameraShake = 1;
            Drinks.BlurTimer = 1200;
            Player.Injuries = 1;
            e.State = 2;
        }
        else if (e.State == 2)
        {
            e.State2 += 1;
            if (_officer != null) _officer.Yaw = YawTo(_officer.B, PB);
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 100);
            if (e.State2 > 200 && e.State2 - 1 <= 200) Sfx.Play2D(this, @"SFX\Music\1123.ogg");
            if (e.State2 > 1000)
            {
                if (e.Str == "") { Sfx.Play2D(this, @"SFX\Door\1123DoorOpen.ogg"); e.Str = "dooropen"; }
                SetDoorYaw1123(e, 11, CurveAngle(10, DoorYaw1123(e, 11), 40));
                if (_officer != null)
                {
                    if (e.State2 >= 1040 && e.State2 - 1 < 1040) Sfx.Play3D(_officer, @"SFX\SCP\1123\Officer1.ogg");
                    else if (e.State2 >= 1400 && e.State2 - 1 < 1400) Sfx.Play3D(_officer, @"SFX\SCP\1123\Officer2.ogg");
                    _officer.State = 3;
                    _officer.Animate(3, 26, 0.2f);
                }
                if (PC.DistanceTo(Obj(e, 4)) > 392 * RS)
                {
                    // you run, and black out
                    Player.BlinkTimer = -10;
                    Drinks.BlurTimer = 500;
                    var o5 = Obj(e, 5);
                    PutPlayer(o5.X, o5.Y, o5.Z);
                    Player.YawDeg = r.Angle + 180;
                    e.State = 3;
                }
            }
        }
        else if (e.State == 3)
        {
            var d0 = Facility.DoorFor(r.RoomDoors[0]);
            if (d0 != null && d0.OpenState > 160)
            {
                Sfx.Play2D(this, @"SFX\Music\1123.ogg");
                _officer?.PlaceAt(Obj(e, 7));
                e.State = 4;
            }
        }
        else if (e.State == 4)
        {
            var local = MapGenerator.RotY(new System.Numerics.Vector3(PB.X - r.X, 0, PB.Z - r.Z), -r.Angle) / RS;
            if (local.X < 256 && local.Z > -480 && Facility.DoorFor(r.RoomDoors[0]) is { } d0) d0.Open = false;
            if (Mathf.Abs(DoorYaw1123(e, 13)) < 0.001f)
            {
                if (PC.DistanceTo(Obj(e, 12)) < 1.0f || Force1123Click)
                {
                    if (Interaction != null) Interaction.EventHand = Anchor(e, 12);
                    if (ClickedThisTick() || Force1123Click)
                    {
                        Force1123Click = false;
                        SetDoorYaw1123(e, 13, 1);
                        SetDoorYaw1123(e, 11, 90);
                        Sfx.Play2D(this, @"SFX\SCP\1123\Horror.ogg");
                    }
                }
                else ClickedThisTick();
            }
            else
            {
                SetDoorYaw1123(e, 13, CurveAngle(90, DoorYaw1123(e, 13), 40));
                if (DoorYaw1123(e, 13) > 30 && _officer != null)
                {
                    _officer.State = 3;
                    _officer.Yaw = YawTo(_officer.B, PB);
                    _officer.Animate(27, 54, 0.5f, false);
                    if (_officer.Frame >= 54)
                    {
                        e.State = 5; e.State2 = 0;
                        PutPlayer(r.X, 0.3f, r.Z);
                        Player.BlinkTimer = -10;
                        Drinks.BlurTimer = 500;
                        Player.Injuries = 1.5f;
                        Player.Bloodloss = 70;
                    }
                }
            }
        }
        else if (e.State == 5)
        {
            e.State2 += 1;
            if (e.State2 > 500)
            {
                // the execution
                SetDoorYaw1123(e, 9, 90);
                SetDoorYaw1123(e, 13, 0);
                var o8 = Obj(e, 8); var o12 = Obj(e, 12); var o5 = Obj(e, 5);
                float x = (o8.X + o12.X) / 2, y = o5.Y, z = (o8.Z + o12.Z) / 2;
                PutPlayer(x, y, z);
                if (_officer != null) _officer.PlaceAt(new Vector3((x + o12.X) / 2, y + 0.2f, (z + o12.Z) / 2));
                Player.Injuries = 1.5f;
                Player.Bloodloss = 70;
                Player.BlinkTimer = -10;
                Decals.Spawn(this, 3, new Vector3(x, 512 * RS + 0.0005f, z), 90, Rand(360), 0, 0.5f);
                if (_officer != null) _officerVoice = Sfx.Play3D(_officer, @"SFX\SCP\1123\Officer3.ogg", 7);
                e.State = 6;
            }
        }
        else if (e.State == 6)
        {
            if (_officer != null)
            {
                _officer.Yaw = YawTo(_officer.B, PB);
                _officer.Animate(75, 128, 0.04f);
            }
            if (_officerVoice == null || !IsInstanceValid(_officerVoice) || !_officerVoice.Playing)
            {
                Sfx.Play2D(this, @"SFX\SCP\1123\Gunshot.ogg");
                e.State = 7;
            }
        }
        else if (e.State == 7)
        {
            // back in the chamber
            PutPlayer(r.X, 0.3f, r.Z);
            WorldState.LightFlash = 6;
            Drinks.BlurTimer = 500;
            Player.Injuries = _1123PrevInjuries;
            Player.Bloodloss = _1123PrevBloodloss;
            SetDoorYaw1123(e, 9, 0);
            Player.Crouch = false;
            if (Inventory != null)
                for (int i = 0; i < Inventory.Slots.Length; i++)
                    if (Inventory.Slots[i] is { } it && it.Data.Template.Name == "Leaflet") { Inventory.RemoveItem(it); break; }
                ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A1123);
            _officer?.QueueFree(); _officer = null;
            return true;
        }
        return false;
    }
}
