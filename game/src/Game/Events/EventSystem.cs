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
/// UpdateEvents (UpdateEvents.bb): runs every assigned event each tick. Ported so far:
/// lockroom173, room2doors173, testroom173, room2offices3 and room2tesla (player part).
/// Unported events stay assigned (so seeds keep CB's assignment) but do nothing yet.
/// </summary>
public partial class EventSystem : Node3D
{
    public Facility Facility = null!;
    public PlayerController Player = null!;
    public Npc173? Scp173;

    readonly List<EventInstance> _events = new();
    readonly Dictionary<EventInstance, Node3D> _visuals = new();
    public RoomInstance? PlayerRoom { get; private set; }
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b = 0) => a + (float)Rng.NextDouble() * (b - a);
    const float RS = 8f / 2048f, K = Units.BlitzToMeters;

    public static bool DebugTesla = OS.GetCmdlineUserArgs().Contains("--tesla");
    public static readonly HashSet<string> Ported = new() { "lockroom173", "room2doors173", "testroom173", "room2offices3", "room2tesla" };

    public override void _Ready()
    {
        _events.AddRange(Facility.Init.Events);
        if (OS.GetCmdlineUserArgs().Contains("--tesla"))
            foreach (var e in _events) if (e.Name == "room2tesla") GD.Print($"event {e}: objects {e.Room.Objects.Count} obj2 {(e.Room.Objects.TryGetValue(2, out var o) ? o.ToString() : "-")}");
    }

    Vector3 PB => B(Player.GlobalPosition);
    static Vector3 B(Vector3 g) => new(g.X / K, g.Y / K, -g.Z / K);
    static Vector3 G(System.Numerics.Vector3 b) => new(b.X * K, b.Y * K, -b.Z * K);

    /// <summary>r\dist: the larger of the x and z distances from the player to the room centre.</summary>
    float Dist(RoomInstance r) { var p = PB; return Mathf.Max(Mathf.Abs(p.X - r.X), Mathf.Abs(p.Z - r.Z)); }

    float Dist2D(Vector3 b, System.Numerics.Vector3 o) => new Vector2(b.X - o.X, b.Z - o.Z).Length();

    bool InView(Vector3 godot) => Player.Camera.IsPositionInFrustum(godot);

    public override void _PhysicsProcess(double delta)
    {
        Facility.UpdatePlayerRoom(Player.GlobalPosition);
        PlayerRoom = Facility.PlayerRoom;
        if (PlayerRoom != null)
        {
            int gx = (int)Mathf.Floor(PlayerRoom.X / 8f), gz = (int)Mathf.Floor(PlayerRoom.Z / 8f);
            if (gx >= 0 && gz >= 0 && gx < Facility.MapFound.GetLength(0) && gz < Facility.MapFound.GetLength(1)) Facility.MapFound[gx, gz] = true;
        }
        for (int i = _events.Count - 1; i >= 0; i--)
        {
            var e = _events[i];
            bool remove = e.Name switch
            {
                "lockroom173" => Lockroom173(e),
                "room2doors173" => Room2Doors173(e),
                "testroom173" => Testroom173(e),
                "room2offices3" => Room2Offices3(e),
                "room2tesla" => Room2Tesla(e),
                _ => false,
            };
            if (remove) RemoveEvent(e);
        }
    }

    void RemoveEvent(EventInstance e)
    {
        _events.Remove(e);
        if (_visuals.Remove(e, out var v)) v.QueueFree();
    }

    // ---------------------------------------------------------------- SCP-173 placements

    bool Lockroom173(EventInstance e)
    {
        if (Scp173 == null) return false;
        float d = Dist(e.Room);
        if (d >= 6 || d <= 0) return false;
        if (Scp173.Idle > 1) return true;
        bool seen = InView(Scp173.GlobalPosition);
        if (!seen || Scp173.GlobalPosition.DistanceTo(Player.GlobalPosition) / K > 15)
        {
            float a = Mathf.DegToRad(225 - 90 + e.Room.Angle);
            Scp173.PlaceAt(new Vector3(e.Room.X + Mathf.Cos(a) * 2, 0.6f, e.Room.Z + Mathf.Sin(a) * 2));
            return true;
        }
        return false;
    }

    bool Room2Doors173(EventInstance e)
    {
        if (Scp173 == null || PlayerRoom != e.Room || e.State != 0 || Scp173.Idle != 0) return false;
        if (Scp173.ModelInView()) return false;
        var o = e.Room.Objects[0];
        Scp173.PlaceAt(new Vector3(o.X, 0.5f, o.Z));
        return true;
    }

    bool Testroom173(EventInstance e)
    {
        if (Scp173 == null || PlayerRoom != e.Room || Scp173.Idle != 0) return false;
        if (e.State == 0)
        {
            var door = Facility.DoorFor(e.Room.RoomDoors[0]);
            if (door != null && door.Open)
            {
                var o = e.Room.Objects[0];
                Scp173.PlaceAt(new Vector3(o.X, 0.5f, o.Z));
                e.State = 1;
            }
            return false;
        }
        // (CB also shows the observation-window glass sprite here.)
        e.State += 1;
        var o1 = e.Room.Objects[1];
        float dist = PB.DistanceTo(new Vector3(o1.X, o1.Y, o1.Z));
        if (dist < 1.0f) e.State = Mathf.Max(e.State, 70 * 12);
        else if (dist > 1.4f && e.State > 70 * 12 && Player.BlinkTimer <= -10)
        {
            var o0 = e.Room.Objects[0];
            if (B(Scp173.GlobalPosition).DistanceTo(new Vector3(o0.X, o0.Y, o0.Z)) > 5.0f) return true;
            Sfx.Play3D(Scp173, "SFX\\General\\GlassBreak.ogg");
            Scp173.PlaceAt(new Vector3(o1.X, 0.5f, o1.Z));
            return true;
        }
        return false;
    }

    bool Room2Offices3(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        e.State += 1;
        if (e.State <= 700) return false;
        var door = Facility.DoorFor(e.Room.RoomDoors[0]);
        if (door == null) return true;
        var dp = door.GlobalPosition + Vector3.Up * 1.0f;
        if (dp.DistanceTo(Player.GlobalPosition) / K > 0.5f && !InView(dp))
        {
            door.Open = false;
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- tesla gate

    sealed partial class TeslaVisual : Node3D
    {
        public MeshInstance3D Beam = null!, Light = null!;
        public Node3D Hum = null!;
        public AudioStreamPlayer3D? HumChn;
        public StandardMaterial3D BeamMat = null!;
    }

    TeslaVisual Tesla(EventInstance e)
    {
        if (_visuals.TryGetValue(e, out var v)) return (TeslaVisual)v;
        var r = e.Room;
        var t = new TeslaVisual { Name = $"Tesla{r.Index}" };
        var beamMat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\map\\tesla.jpg")),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DisableFog = true,
        };
        t.BeamMat = beamMat;
        // Blitz sprites are 2x2 units at scale 1; SpriteViewMode 2 keeps it in the room's plane.
        t.Beam = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) * K }, MaterialOverride = beamMat, Visible = false };
        t.Beam.Position = G(r.Objects[3]);
        t.Beam.Rotation = new Vector3(0, Mathf.DegToRad(r.Angle), 0);
        t.AddChild(t.Beam);
        var lightMat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\light2.jpg")),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            AlbedoColor = new Color(1, 0.2f, 0.2f),
        };
        t.Light = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.06f, 0.06f) * K }, MaterialOverride = lightMat, Visible = false };
        t.Light.Position = G(r.Objects[4]);
        t.AddChild(t.Light);
        t.Hum = new Node3D { Position = G(r.Objects[3]) };
        t.AddChild(t.Hum);
        AddChild(t);
        _visuals[e] = t;
        return t;
    }

    void PlayTesla(TeslaVisual t, string file)
    {
        if (t.HumChn != null && IsInstanceValid(t.HumChn)) t.HumChn.Stop();
        t.HumChn = Sfx.Play3D(t.Hum, file, 4.0f, 0.5f);
    }

    bool Room2Tesla(EventInstance e)
    {
        var r = e.Room;
        if (!r.Objects.ContainsKey(3)) return false;
        float dist = Dist(r);
        if (dist > 12 && !_visuals.ContainsKey(e)) return false; // nothing to show or hear yet
        var t = Tesla(e);
        var p = PB;
        if (DebugTesla && dist < 3 && Engine.GetPhysicsFrames() % 20 == 0) GD.Print($"tesla dbg {e}: dist {dist:0.00} p {p} state {e.State} d2 {Dist2D(p, r.Objects[2]):0.00}");
        bool temp = !(e.State2 > 70 * 3.5f && e.State2 < 70 * 90);
        ulong ms = Time.GetTicksMsec();

        if (temp && p.Y > r.Y && p.Y < 4.0f)
        {
            if (e.State == 0)
            {
                if (dist < 8)
                {
                    t.Beam.Visible = false;
                    t.Light.Visible = ms % 1500 < 800;
                    if (t.HumChn == null || !IsInstanceValid(t.HumChn) || !t.HumChn.Playing) PlayTesla(t, "SFX\\Room\\Tesla\\Idle.ogg");
                    for (int i = 0; i <= 2; i++)
                    {
                        if (Dist2D(p, r.Objects[i]) < 300 * RS && Player.KillTimer >= 0)
                        {
                            Player.PlayerSoundVolume = Mathf.Max(8f, Player.PlayerSoundVolume);
                            PlayTesla(t, "SFX\\Room\\Tesla\\WindUp.ogg");
                            e.State = 1;
                            break;
                        }
                    }
                }
                else t.Light.Visible = false;
            }
            else
            {
                e.State += 1;
                if (e.State <= 40)
                {
                    t.Beam.Visible = false;
                    t.Light.Visible = ms % 100 < 50;
                }
                else
                {
                    if (e.State - 1 <= 40)
                    {
                        if (dist < 2) Sfx.Play2D(this, "SFX\\Room\\Tesla\\Shock.ogg");
                        else Sfx.Play3D(t.Hum, "SFX\\Room\\Tesla\\Shock.ogg");
                    }
                    if (e.State < 70)
                    {
                        if (Player.KillTimer >= 0)
                            for (int i = 0; i <= 2; i++)
                                if (Dist2D(p, r.Objects[i]) < 250 * RS)
                                {
                                    Player.CameraShake = 1.0f;
                                    Player.Kill("Subject D-9341 killed by the Tesla gate at [REDACTED].");
                                }
                        t.Beam.Visible = false;
                        t.Light.Visible = false;
                        if (Rand(5) < 5)
                        {
                            t.BeamMat.Uv1Offset = new Vector3(0, Rnd(0, 1.0f), 0); // PositionTexture 0, Rnd(0,1)
                            t.Beam.Visible = true;
                        }
                    }
                    else
                    {
                        if (e.State - 1 < 70) PlayTesla(t, "SFX\\Room\\Tesla\\PowerUp.ogg");
                        t.Beam.Visible = false;
                        if (e.State > 150) e.State = 0;
                    }
                }
            }
        }
        else t.Light.Visible = false;
        return false;
    }
}
