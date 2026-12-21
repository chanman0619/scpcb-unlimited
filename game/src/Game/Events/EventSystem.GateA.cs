using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// UpdateEndings' Gate A: the tunnel, walls and turret load, helicopters circle, guards and
/// Nine-Tailed Fox hold the courtyard. With SCP-106 loose (A1) it rises from the ground and walks
/// at the H.I.D. turret, which burns it back down; then the guns turn on the player, who runs for
/// the tunnel, where the Chaos Insurgency's statues appear, the tunnel walls close behind and the
/// bells ring. With SCP-106 contained (A2) the MTF simply walk out and stop the player.
/// </summary>
public partial class EventSystem
{
    readonly NpcApache?[] _gaHeli = new NpcApache?[5];
    readonly NpcMtf?[] _gaMtf = new NpcMtf?[9];
    Prop? _hidBase, _hidGun;
    float _hidYaw, _hidPitch;
    Node3D? _wall13, _wall14;
    float _wall13Yaw, _wall14Yaw;
    Prop? _statue;
    readonly List<Node3D> _gaStatues = new();
    AudioStreamPlayer? _gaSound;
    float _106Sink;
    bool _106Walking;

    /// <summary>A loaded mesh with map collision (EntityType HIT_MAP); <paramref name="moving"/> for walls that turn.</summary>
    Node3D? SolidProp(string cbPath, Vector3 b, float scale, float yaw, bool moving = false, bool visible = true)
    {
        var m = ModelBuilder.Instantiate(GamePaths.Resolve(cbPath));
        if (m == null) return null;
        m.Scale = Vector3.One * scale * K;
        Node3D holder = moving ? new AnimatableBody3D { SyncToPhysics = false, CollisionLayer = 1, CollisionMask = 0 } : new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        holder.Position = Units.FromBlitz(b.X, b.Y, b.Z);
        holder.Rotation = new Vector3(0, Mathf.DegToRad(yaw), 0);
        var faces = new List<Vector3>();
        ModelBuilder.AppendCollisionFaces(m, m.Transform, faces);
        if (faces.Count > 0)
        {
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
            shape.SetFaces(faces.ToArray());
            holder.AddChild(new CollisionShape3D { Shape = shape });
        }
        m.Visible = visible;
        holder.AddChild(m);
        AddChild(holder);
        return holder;
    }

    static void Tint(Node n, Color c)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                if (mi.Mesh.SurfaceGetMaterial(s) is BaseMaterial3D m)
                {
                    var d = (BaseMaterial3D)m.Duplicate();
                    d.AlbedoColor = c;
                    mi.SetSurfaceOverrideMaterial(s, d);
                }
        foreach (var ch in n.GetChildren()) Tint(ch, c);
    }

    bool GateA(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom != r) return false;
        bool contained = WorldState.Contained106;
        if (e.State == 0)
        {
            var rb = new Vector3(r.X, r.Y, r.Z);
            SolidProp("GFX\\MAP\\gateatunnel.b3d", rb, RS, r.Angle);
            SolidProp("GFX\\map\\gatea_hitbox1.b3d", rb, RS, r.Angle, false, false);
            _wall13Yaw = _wall14Yaw = r.Angle;
            _wall13 = SolidProp("GFX\\map\\gateawall1.b3d", Obj(e, 13), RS, r.Angle, true);
            _wall14 = SolidProp("GFX\\map\\gateawall2.b3d", Obj(e, 14), RS, r.Angle, true);
            if (_wall13 != null) Tint(_wall13, Color.Color8(25, 25, 25));
            if (_wall14 != null) Tint(_wall14, Color.Color8(25, 25, 25));

            // everyone but SCP-106 and SCP-173 (which goes idle) is removed
            foreach (var c in GetParent().GetChildren())
                // never a player (co-op, 2026-12-21: the others were switched off and dropped under the map when one
                // of them came up into Gate A)
                if (c is CharacterBody3D cb && cb != Player && c is not Npc173 && c is not ScpcbD.Player.PlayerController)
                {
                    var n = (Node3D)c;
                    n.ProcessMode = ProcessModeEnum.Disabled; n.Visible = false; n.GlobalPosition = new Vector3(0, -5000, 0);
                }
            if (Scp173 != null) Scp173.Idle = 1;
            foreach (var m in NpcMtf.All.ToList()) m.QueueFree();

            for (int i = 2; i <= 4; i++) _gaHeli[i] = SpawnApache(new Vector3(r.X, r.Y + 11, r.Z), contained ? 0 : 1, null);
            if (Atmosphere != null) Atmosphere.OutdoorSky = LoadSky("GFX\\map\\sky\\sky");

            var o3 = Obj(e, 3);
            for (int i = 0; i <= 1; i++)
            {
                var o = Obj(e, i + 5) - new Vector3(0, 0.84f, 0);
                var g = SpawnHuman(NpcHuman.Kind.Guard, o);
                g.State = 0; g.Yaw = YawTo(o, o3);
            }
            for (int i = 7; i <= 8; i++)
            {
                var o = Obj(e, i) + new Vector3(0.8f, -0.84f, 0.8f);
                _gaMtf[i] = SpawnMtf(o);
                _gaMtf[i]!.State = 5; _gaMtf[i]!.PrevState = 1; _gaMtf[i]!.Yaw = YawTo(o, o3);
                _gaMtf[i]!.EnemyX = o3.X; _gaMtf[i]!.EnemyY = o3.Y; _gaMtf[i]!.EnemyZ = o3.Z;
            }
            for (int i = 5; i <= 6; i++)
            {
                var o = Obj(e, i + 2) - new Vector3(0, 0.84f, 0);
                _gaMtf[i] = SpawnMtf(o);
                _gaMtf[i]!.State = 5; _gaMtf[i]!.PrevState = 1; _gaMtf[i]!.Yaw = YawTo(o, o3);
                _gaMtf[i]!.EnemyX = o3.X; _gaMtf[i]!.EnemyY = o3.Y; _gaMtf[i]!.EnemyZ = o3.Z;
            }
            if (contained)
            {
                if (Facility.DoorFor(r.RoomDoors[2]) is { } d2) d2.Locked = true;
                _gaMtf[5]!.PlaceAt(Obj(e, 15) + new Vector3(0.2f, 0, 0.2f));
            }

            // the H.I.D. turret: lightgunbase with the gun on top
            var o9 = Obj(e, 9);
            _hidYaw = 48; _hidPitch = 40;
            _hidBase = MakeProp("GFX\\map\\lightgunbase.b3d", new Vector3(o9.X, r.Y + 992 * RS, o9.Z), RS, 0, _hidYaw);
            _hidGun = MakeProp("GFX\\map\\lightgun.b3d", new Vector3(o9.X, r.Y + (992 + 288) * RS, o9.Z - 176 * RS), RS, _hidPitch, _hidYaw);

            Player.YawDeg += r.Angle + 180;
            if (!contained) Sfx.Play2D(this, "SFX\\Ending\\GateA\\106Escape.ogg");
            e.State = 1;
            return false;
        }

        if (Audio != null) Audio.EventMusic = 17;
        e.State += 1;
        if (Atmosphere != null)
        {
            float a = Mathf.Max(Mathf.Sin(Mathf.DegToRad(Player.YawDeg + 90)), 0);
            Atmosphere.Outdoor = (5, 30, Color.Color8((byte)(200 + a * 40), (byte)(200 + a * 20), 200), Color.Color8(140, 140, 140), 30);
        }
        var c3 = Obj(e, 3);
        for (int i = 2; i <= 4; i++)
        {
            if (_gaHeli[i] is not { } h || !IsInstanceValid(h) || h.State >= 2) continue;
            float ang = Mathf.DegToRad(e.State / 10 + 120 * i);
            h.B = new Vector3(c3.X + Mathf.Cos(ang) * 6000 * RS, r.Y + 11, c3.Z + Mathf.Sin(ang) * 6000 * RS);
            h.Pitch = 7; h.Yaw = e.State / 10 + 120 * i; h.Roll = 20;
        }
        if (e.State < 350) return false;
        return contained ? GateAContained(e) : GateA106(e);
    }

    /// <summary>A1: SCP-106 against the H.I.D. turret, then the run for the tunnel.</summary>
    bool GateA106(EventInstance e)
    {
        var r = e.Room;
        var s106 = Scp106;
        var o3 = Obj(e, 3); var o4 = Obj(e, 4);
        if (s106 != null && e.State - 1 < 350)
        {
            // SCP-106 rises at the courtyard's centre
            s106.Idle = true; s106.Visible = true; s106.ProcessMode = ProcessModeEnum.Pausable;
            s106.State = -0.1f; _106Sink = 0; _106Walking = true;
            s106.B = new Vector3(o3.X, o3.Y - 0.3f, o3.Z);
            s106.AnimateExt(110, 110, 0);
            Decals.Spawn(this, 0, new Vector3(o3.X, o3.Y + 0.01f, o3.Z), 90, Rand(360), 0, 0.05f, 0.8f)?.Grow(0.001f);
            Sfx.Play2D(this, "SFX\\Horror\\Horror5.ogg");
            Sfx.Play2D(this, "SFX\\SCP\\106\\Decay0.ogg");
        }
        else if (s106 != null && s106.State < 0)
        {
            var b = s106.B;
            if (_106Walking)
            {
                // CB walks it along a path to the MTF by the gate; straight at the turret's mark here
                float d = new Vector2(o4.X - b.X, o4.Z - b.Z).Length();
                s106.Yaw = YawTo(b, o4);
                if (d >= 0.4f)
                {
                    var dir = new Vector3(o4.X - b.X, 0, o4.Z - b.Z).Normalized();
                    s106.B = b + dir * 0.012f;
                    s106.AnimateExt(284, 333, 0.3f);
                }
                for (int i = 2; i <= 4; i++)
                    if (_gaHeli[i] is { } h && IsInstanceValid(h)) { h.State = 3; h.EnemyX = b.X; h.EnemyY = b.Y + 5; h.EnemyZ = b.Z; }
                for (int i = 5; i <= 8; i++)
                    if (_gaMtf[i] is { } m && IsInstanceValid(m)) { m.State = 5; m.EnemyX = b.X; m.EnemyY = b.Y + 0.4f; m.EnemyZ = b.Z; }
                AimHid(b);
                // corrosion left under it as it walks
                if ((e.State - 1) % 100 <= 50 && e.State % 100 > 50)
                    Decals.Spawn(this, 0, new Vector3(b.X, o3.Y + 0.01f, b.Z), 90, Rand(360), 0, 0.2f, 0.8f)?.Grow(0.004f, 1, 90000);

                if (d < 15 && _gaSound == null) _gaSound = Sfx.Play2D(this, "SFX\\Ending\\GateA\\Franklin.ogg");
                if (d < 0.4f) _106Walking = false;
                else if (d < 8.5f)
                {
                    if (e.State2 == 0) { Sfx.Play2D(this, "SFX\\Ending\\GateA\\HIDTurret.ogg"); e.State2 = 1; }
                    else
                    {
                        e.State2 += 1;
                        if (e.State2 >= 7.5f * 70 && e.State2 < 14.3f * 70)
                        {
                            Player.CameraShake = 0.5f;
                            WorldState.LightFlash = 0.3f + (_hidGun != null && Player.Camera.IsPositionInFrustum(_hidGun.Holder.GlobalPosition) ? 0.5f : 0);
                        }
                    }
                }
            }
            else
            {
                // burnt back into the ground
                if (_106Sink == 0)
                {
                    s106.AnimateExt(259, 259, 0);
                    Sfx.Play3D(s106, "SFX\\Ending\\GateA\\106Retreat.ogg", 35);
                }
                s106.AnimateExt(259, 110, -0.1f, false);
                if ((e.State - 1) % 160 <= 50 && e.State % 160 > 50)
                    Decals.Spawn(this, 0, new Vector3(b.X, o3.Y + 0.01f, b.Z), 90, Rand(360), 0, 0.05f, 0.8f)?.Grow(0.004f, 1, 90000);
                _106Sink += 1;
                s106.B = new Vector3(b.X, Units.CurveValue(o3.Y - _106Sink / 4500f, b.Y, 100), b.Z);
                if (_106Sink > 700)
                {
                    s106.State = 100000;
                    s106.Visible = false;
                    e.State2 = 0;
                    for (int i = 5; i <= 8; i++) if (_gaMtf[i] is { } m && IsInstanceValid(m)) m.State = 1;
                    for (int i = 2; i <= 4; i++) if (_gaHeli[i] is { } h && IsInstanceValid(h)) h.State = 2;
                }
            }
        }

        // the tunnel
        var o11 = Obj(e, 11);
        var pl = PB + new Vector3(0, 0.3f, 0);
        float tunnelDist = new Vector2(pl.X - o11.X, pl.Z - o11.Z).Length();
        bool level = Mathf.Abs(pl.Y - o11.Y) < 1.0f;
        if (e.State3 == 0)
        {
            if (level && tunnelDist < 12)
            {
                if (s106 != null) { s106.State = 100000; s106.Visible = false; }
                var o15 = Obj(e, 15);
                for (int i = 5; i <= 8; i++)
                {
                    if (_gaMtf[i] is not { } m || !IsInstanceValid(m)) continue;
                    m.State = 3;
                    m.PlaceAt(o15 + new Vector3((i - 6) * 0.3f, 0, (i - 6) * 0.3f));
                    m.PathStatus = m.FindPathTo(pl + new Vector3(0, 0.2f, 0));
                    m.PathTimer = 70 * 2;
                    m.LastSeen = 70 * 100;
                }
                if (_gaMtf[5] is { } m5) Sfx.Play3D(m5, "SFX\\Character\\MTF\\ThereHeIs1.ogg", 25);
                if (Facility.DoorFor(r.RoomDoors[2]) is { } d2) d2.Open = true;
                for (int i = 2; i <= 4; i++) { _gaHeli[i]?.QueueFree(); _gaHeli[i] = null; }
                e.State3 = 1;
            }
        }
        else if (e.State3 == 1)
        {
            for (int i = 5; i <= 8; i++)
                if (_gaMtf[i] is { } m && IsInstanceValid(m)) m.State = m.B.DistanceTo(pl) > 4.0f ? 3 : 1;
            if (level && tunnelDist < 7.0f)
            {
                // the Chaos Insurgency's figures at the end of the tunnel
                Prop? Statue(Vector3 at)
                {
                    var p = MakeProp("GFX\\npcs\\s2.b3d", at, 0.32f / 21.3f);
                    if (p != null) { Tint(p.Model, Colors.Black); _gaStatues.Add(p.Holder); }
                    return p;
                }
                _statue = Statue(o11);
                Statue(new Vector3(r.X - 3968 * RS, o11.Y, r.Z - 1920 * RS));
                Statue(new Vector3(r.X - 4160 * RS, o11.Y, r.Z - 1920 * RS));
                Statue(new Vector3(r.X - 4064 * RS, o11.Y, r.Z - 2112 * RS));
                if (_statue != null) Sfx.Play3D(_statue.Holder, "SFX\\Ending\\GateA\\Bell1.ogg", 10);
                Player.CameraShake = 1.0f;
                WorldState.LightFlash = 1.0f;
                e.State3 = 2;
            }
        }
        else
        {
            e.State3 += 1;
            if (_statue != null) _statue.Pose(0, YawTo(o11, pl));
            Player.Stamina = -5;
            if (Player.KillTimer == 0)
            {
                // drawn toward the figures
                float d = pl.DistanceTo(o11);
                if (d < 6.5f)
                {
                    var o0 = new Vector3(r.X, r.Y, r.Z);
                    var p = Player.GlobalPosition / K * new Vector3(1, 1, -1);
                    var np = new Vector3(Units.CurveValue(o11.X, p.X, d * 80), p.Y, Units.CurveValue(o0.Z, p.Z, d * 80));
                    Player.GlobalPosition = Units.FromBlitz(np.X, np.Y, np.Z);
                }
            }
            if (e.State3 > 50 && e.State3 < 230)
            {
                // the tunnel walls swing shut behind the player
                float s = Mathf.Sin(Mathf.DegToRad(e.State3 - 50));
                Player.CameraShake = s * 3;
                _wall13Yaw += s * -0.85f; _wall14Yaw += s * 0.85f;
                if (_wall13 != null) _wall13.Rotation = new Vector3(0, Mathf.DegToRad(_wall13Yaw), 0);
                if (_wall14 != null) _wall14.Rotation = new Vector3(0, Mathf.DegToRad(_wall14Yaw), 0);
                if (Facility.DoorFor(r.RoomDoors[2]) is { } d2)
                {
                    var db = B(d2.GlobalPosition);
                    for (int i = 5; i <= 8; i++)
                        if (_gaMtf[i] is { } m && IsInstanceValid(m))
                        {
                            var mb = m.B;
                            m.PlaceAt(new Vector3(Units.CurveValue(db.X, mb.X, 50), mb.Y, Units.CurveValue(db.Z, mb.Z, 50)));
                        }
                }
            }
            if (e.State3 >= 230)
            {
                if (e.State3 - 1 < 230) _gaSound = Sfx.Play2D(this, "SFX\\Ending\\GateA\\CI.ogg");
                if (!VoicePlaying(_gaSound) && WorldState.SelectedEnding == "")
                {
                    Sfx.Play2D(this, "SFX\\Ending\\GateA\\Bell2.ogg");
                    WorldState.SelectedEnding = "A1";
                    Player.Kill("");
                }
                if (WorldState.SelectedEnding != "")
                {
                    Player.CameraShake = Units.CurveValue(2, Player.CameraShake, 10);
                    WorldState.LightFlash = Units.CurveValue(2, WorldState.LightFlash, 8);
                }
            }
        }
        return false;
    }

    /// <summary>The H.I.D. turret tracks SCP-106.</summary>
    void AimHid(Vector3 target)
    {
        if (_hidBase == null || _hidGun == null) return;
        var g = B(_hidGun.Holder.GlobalPosition);
        _hidYaw = CurveAngle(YawTo(g, target), _hidYaw, 150);
        float pitch = -Mathf.RadToDeg(Mathf.Atan2(target.Y - g.Y, new Vector2(target.X - g.X, target.Z - g.Z).Length()));
        _hidPitch = CurveAngle(pitch, _hidPitch, 200);
        _hidBase.Pose(0, _hidYaw);
        _hidGun.Pose(_hidPitch, _hidYaw);
    }

    /// <summary>A2: SCP-106 is contained, so the MTF walk out and stop the player.</summary>
    bool GateAContained(EventInstance e)
    {
        var r = e.Room;
        var pl = PB + new Vector3(0, 0.3f, 0);
        if (e.State2 == 0)
        {
            e.State2 = 1;
            for (int i = 5; i <= 8; i++)
            {
                if (_gaMtf[i] is not { } m || !IsInstanceValid(m)) continue;
                m.State = 3;
                m.PathStatus = m.FindPathTo(new Vector3(r.X - 1.0f + 2.0f * (i % 2), pl.Y + 0.2f, r.Z - 2.0f * (i % 2)));
                m.PathTimer = 70 * Rand(15, 20);
                m.LastSeen = 70 * 300;
            }
            return false;
        }
        for (int i = 5; i <= 8; i++)
        {
            if (_gaMtf[i] is not { } m || !IsInstanceValid(m)) continue;
            if (m.State == 5) { m.EnemyX = pl.X; m.EnemyY = pl.Y; m.EnemyZ = pl.Z; }
            else if (m.B.DistanceTo(pl) < 6.0f) { m.State = 5; m.CurrSpeed = 0; }
        }
        if (e.State2 <= 1)
        {
            for (int i = 5; i <= 8; i++)
            {
                if (_gaMtf[i] is not { } m || !IsInstanceValid(m)) continue;
                if (m.State == 5)
                {
                    foreach (var o in _gaMtf.Skip(5))
                        if (o != null && IsInstanceValid(o)) { o.State = 5; o.EnemyX = pl.X; o.EnemyY = pl.Y; o.EnemyZ = pl.Z; o.PathTimer = 70 * Rand(7, 10); o.Reload = 2000; }
                    Player.Playable = false;
                    if (e.State2 == 1) { _gaSound = Sfx.Play2D(this, "SFX\\Ending\\GateA\\STOPRIGHTTHERE.ogg"); e.State2 = 2; }
                }
                else { m.LastSeen = 70 * 300; m.Reload = 2000; m.State3 = 70 * 145; }
            }
        }
        else
        {
            if (Audio != null) Audio.EventMusic = 0;
            Player.CurrSpeed = 0;
            if (!VoicePlaying(_gaSound))
            {
                Sfx.Play2D(this, "SFX\\Room\\Intro\\Bang3.ogg");
                WorldState.SelectedEnding = "A2";
                Player.Kill("");
                Player.BlinkTimer = -10;
                return true;
            }
        }
        return false;
    }
}
