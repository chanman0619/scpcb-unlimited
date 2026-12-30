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
/// UpdateEndings (UpdateEvents.bb), Gate B: on reaching the surface the facility's NPCs are put
/// away, the terrain and sky load and a helicopter circles. Stepping into the courtyard starts the
/// SCP-682 battle: three helicopters fire at it, one is swatted down by its arm, the Alpha
/// Warheads are armed... and either detonate (B2, room2nuke's lever on) or fail, and Nine-Tailed
/// Fox walk the player down (B3).
/// </summary>
public partial class EventSystem
{
    public CbAtmosphere? Atmosphere;
    readonly NpcApache?[] _apache = new NpcApache?[4];
    NpcHuman? _sniper;
    Prop? _682Arm;
    AudioStreamPlayer? _gateBStream, _gateBSiren;

    NpcApache SpawnApache(Vector3 b, int state, Vector3? volumeRef)
    {
        var a = new NpcApache { Name = "Apache", Player = Player, Facility = Facility, B = b, State = state, VolumeRef = volumeRef, ProcessMode = ProcessModeEnum.Pausable };
        GetParent().AddChild(a);
        return a;
    }

    /// <summary>RemoveNPC for everything in the facility (CB frees them; here they are switched off).</summary>
    void PutAwayFacilityNpcs()
    {
        foreach (var c in GetParent().GetChildren())
        {
            if (c is CharacterBody3D cb && cb != Player && c is not ScpcbD.Player.PlayerController || c is Npc106)   // never a player (co-op)
            {
                var n = (Node3D)c;
                n.ProcessMode = ProcessModeEnum.Disabled;
                n.Visible = false;
                n.GlobalPosition = new Vector3(0, -5000, 0);
            }
        }
    }

    static Sky? LoadSky(string cbBase)
    {
        // CB's skybox faces (Blitz +x = left, +z = front) as a cubemap: +X, -X, +Y, -Y, +Z, -Z
        string[] faces = { "_left", "_right", "_up", "_up", "_back", "_front" };
        var imgs = new Godot.Collections.Array<Image>();
        foreach (var f in faces)
        {
            var img = TextureCache.LoadImageAny(GamePaths.Resolve(cbBase + f + ".jpg"));
            if (img == null) return null;
            img.Convert(Image.Format.Rgb8);
            imgs.Add(img);
        }
        var cube = new Cubemap();
        var made = cube.CreateFromImages(imgs); System.GC.KeepAlive(imgs);   // (else the GC may free it mid-call: Core/MeshArrays.cs)
        if (made != Error.Ok) return null;
        var shader = new Shader { Code = "shader_type sky;\nuniform samplerCube cube : source_color;\nvoid sky() { COLOR = texture(cube, EYEDIR).rgb; }\n" };
        var mat = new ShaderMaterial { Shader = shader };
        mat.SetShaderParameter(Sn.Of("cube"), cube);
        return new Sky { SkyMaterial = mat };
    }

    void SurfaceAtmosphere()
    {
        if (Atmosphere == null) return;
        // CameraFogRange 5-45, fog/clear colour warmer when facing one way, ambient 140, range 60
        float angle = Mathf.Max(Mathf.Sin(Mathf.DegToRad(Player.YawDeg)), 0);
        var c = Color.Color8((byte)(200 + angle * 50), (byte)(200 + angle * 30), 200);
        Atmosphere.Outdoor = (5, 45, c, Color.Color8(140, 140, 140), 60);
    }

    bool Exit1Surface(EventInstance e)
    {
        var r = e.Room;
        if (e.State == 0)
        {
            PutAwayFacilityNpcs();
            foreach (var m in NpcMtf.All.ToList()) m.QueueFree();
            _apache[0] = SpawnApache(new Vector3(r.X, 100, r.Z), 1, Obj(e, 3));
            var o4 = Obj(e, 4);
            _sniper = SpawnHuman(NpcHuman.Kind.Guard, o4 + new Vector3(0, 0.2f, 0));
            _sniper.State = 0; _sniper.State2 = 10; _sniper.Gravity = false;
            var o0 = Obj(e, 0);
            MakeProp("GFX\\map\\exit1terrain.b3d", o0, RS, 0, r.Angle);
            if (Atmosphere != null) Atmosphere.OutdoorSky = LoadSky("GFX\\map\\sky\\sky");
            e.State = 1;
        }
        else
        {
            var a0 = _apache[0]!;
            if (e.State < 2 && WorldState.SelectedEnding == "")
            {
                if (a0.State == 2) { if (Audio != null) Audio.EventMusic = 6; }
                else
                {
                    // circling high above the courtyard
                    e.State2 = (e.State2 + 1) % 3600;
                    float a = Mathf.DegToRad(e.State2 / 10);
                    a0.B = new Vector3(r.X + Mathf.Cos(a) * 6000 * RS, 14000 * RS, r.Z + Mathf.Sin(a) * 6000 * RS);
                    a0.Pitch = 7; a0.Yaw = e.State2 / 10; a0.Roll = 20;
                    if (Audio != null) Audio.EventMusic = 5;
                }
                if (PB.DistanceTo(Obj(e, 10)) < 320 * RS)
                {
                    // into the courtyard: the SCP-682 battle
                    e.State = 2;
                    foreach (int i in new[] { 2, 3 }) if (Facility.DoorFor(r.RoomDoors[i]) is { } d) { d.Open = false; d.Locked = true; }
                    _apache[2] = SpawnApache(Obj(e, 9) + new Vector3(0, 0.5f, 0), 3, Obj(e, 3));
                    _apache[3] = SpawnApache(Obj(e, 7) - new Vector3(0, 2, 0), 3, Obj(e, 3));
                    a0.State = 3;
                    Announcements.PlayNow("SFX\\Ending\\GateB\\682Battle.ogg");
                }
            }
            else
            {
                if (Audio != null) Audio.EventMusic = 6;
                e.State += 1;
                if (e.State < 40 * 70) HoverAt682(Obj(e, 11));
            }
            BattleTimeline(e);
            if (e.State >= 45 * 70)
            {
                if (e.State < 75 * 70)
                {
                    if (_gateBSiren == null) _gateBSiren = Sfx.Play2D(this, "SFX\\Ending\\GateB\\Siren.ogg");
                }
                else if (WorldState.SelectedEnding == "")
                {
                    if (Audio != null) Audio.EventMusic = 66;
                    if (_gateBStream != null && IsInstanceValid(_gateBStream)) _gateBStream.Stop();
                    if (_gateBSiren != null && IsInstanceValid(_gateBSiren)) _gateBSiren.Stop();
                    // the warheads go off only if the remote detonation lever in room2nuke is on
                    if (Find("room2nuke") is { State: 1 })
                    {
                        WorldState.ExplosionTimer = Mathf.Max(WorldState.ExplosionTimer, 0.1f);
                        WorldState.SelectedEnding = "B2";
                    }
                    else
                    {
                        Announcements.PlayNow("SFX\\Ending\\GateB\\AlphaWarheadsFail.ogg");
                        var o18 = Obj(e, 18);
                        for (int i = 0; i <= 1; i++) SpawnMtf(o18 + new Vector3(i * 0.4f, 0.29f, i * 0.4f));
                        var d2 = Facility.DoorFor(r.RoomDoors[2]); var d3 = Facility.DoorFor(r.RoomDoors[3]);
                        if (d2 != null && d3 != null)
                        {
                            var p2 = B(d2.GlobalPosition); var p3 = B(d3.GlobalPosition);
                            SpawnMtf(new Vector3(p2.X, p2.Y + 0.29f, (p2.Z + p3.Z) / 2));
                        }
                        var pl = PB;
                        foreach (var m in NpcMtf.All)
                        {
                            m.LastSeen = 70 * Rnd(30, 35); m.State = 3; m.State2 = 10;
                            m.EnemyX = pl.X; m.EnemyY = pl.Y; m.EnemyZ = pl.Z;
                        }
                        e.State = 85 * 70;
                        WorldState.SelectedEnding = "B3";
                    }
                }
                else if (WorldState.SelectedEnding == "B3" && EndingB3(e)) return true;
            }
            if (e.State > 26.5f * 70) Swat682(e);
        }

        SurfaceAtmosphere();

        // the sniper on the roof opens fire once the helicopter or he can see the player
        if (_sniper != null && IsInstanceValid(_sniper))
        {
            float sd = _sniper.B.DistanceTo(PB);
            if (_sniper.State != 1 && (sd < 15.0f || (_apache[0] is { } h && Visible(h.B, PB + new Vector3(0, 0.3f, 0)))))
            {
                _sniper.State = 1; _sniper.State3 = 1;
            }
            _sniper.State3 = sd < 8.9f || PB.DistanceTo(Obj(e, 5)) < 16.9f ? 0 : 1;
        }
        return false;
    }

    void HoverAt682(Vector3 o11)
    {
        float ms = Time.GetTicksMsec();
        float S(float d) => Mathf.Sin(Mathf.DegToRad(ms / d));
        float C(float d) => Mathf.Cos(Mathf.DegToRad(ms / d));
        void Aim(NpcApache? a, float div, float cdiv, float up)
        {
            if (a == null) return;
            a.EnemyX = o11.X + S(div) * 3; a.EnemyY = o11.Y + C(cdiv) + up; a.EnemyZ = o11.Z + C(div) * 3;
        }
        Aim(_apache[0], 25, 85, 9);
        Aim(_apache[2], 23, 83, 5);
        if (_apache[3] is { State: 3 }) Aim(_apache[3], 20, 80, 3.5f);
    }

    void BattleTimeline(EventInstance e)
    {
        float t = e.State;
        if (!(t > 0.6f * 70 && t < 42.2f * 70)) return;
        float shake = 0;
        if (t < 0.7f * 70) shake = 0.5f;
        else if (t > 3.2f * 70 && t < 3.3f * 70) shake = 0.5f;
        else if (t > 6.1f * 70 && t < 6.2f * 70) shake = 0.5f;
        else if (t < 10.9f * 70 && t < 10.8f * 70) shake = 0.5f; // CB's "t < 10.8 And t < 10.9" (typo kept)
        else if (t > 12.1f * 70 && t < 12.3f * 70) shake = 1.0f;
        else if (t > 13.3f * 70 && t < 13.5f * 70) shake = 1.5f;
        else if (t > 16.5f * 70 && t < 18.5f * 70) shake = 3.0f;
        else if (t > 21.5f * 70 && t < 24.0f * 70) shake = 2.0f;
        else if (t > 25.5f * 70 && t < 27.0f * 70) shake = 2.0f;
        else if (t > 31.0f * 70 && t < 31.5f * 70) shake = 0.5f;
        else if (t > 35.0f * 70 && t < 36.5f * 70)
        {
            shake = 1.5f;
            if (t - 1 <= 35.0f * 70) _gateBStream = Sfx.Play2D(this, "SFX\\Ending\\GateB\\DetonatingAlphaWarheads.ogg");
        }
        else if (t > 39.5f * 70 && t < 39.8f * 70) shake = 1.0f;
        else if (t > 42.0f * 70)
        {
            shake = 0.5f;
            // the helicopters leave
            var o19 = Obj(e, 19);
            if (_apache[0] is { } a0) { a0.EnemyX = o19.X + 4; a0.EnemyY = o19.Y + 4; a0.EnemyZ = o19.Z + 4; }
            if (_apache[2] is { } a2) { a2.EnemyX = o19.X; a2.EnemyY = o19.Y; a2.EnemyZ = o19.Z; }
        }
        if (shake > 0) Player.CameraShake = shake;
    }

    /// <summary>SCP-682's arm rises out of the ground and swats the third helicopter down.</summary>
    void Swat682(EventInstance e)
    {
        var a3 = _apache[3];
        if (a3 == null) return;
        if (_682Arm == null)
        {
            _armYaw = e.Room.Angle + Rnd(-10, 10);
            _682Arm = MakeProp(@"GFX\NPCs\682arm.b3d", new Vector3(a3.B.X, 12192 * RS, a3.B.Z), 0.15f, 0, _armYaw);
            if (_682Arm == null) return;
            _682Arm.Frame = 180; // roll, degrees (TurnEntity 0, 0, 180)
            _682Arm.Pose(0, _armYaw, 180);
            return;
        }
        float roll = Mathf.Wrap(_682Arm.Frame, 0, 360);
        if (roll < 340)
        {
            float before = roll;
            _682Arm.Frame += 5.0f + Mathf.Abs(Mathf.Sin(Mathf.DegToRad(roll))) * 2;
            _682Arm.Pose(0, _armYaw, _682Arm.Frame);
            if (before < 270 && Mathf.Wrap(_682Arm.Frame, 0, 360) >= 270)
            {
                Sfx.Play2D(this, "SFX\\Character\\Apache\\Crash1.ogg");
                var o7 = Obj(e, 7);
                a3.State = 4; a3.State2 = 1;
                a3.EnemyX = o7.X; a3.EnemyY = o7.Y - 2.5f; a3.EnemyZ = o7.Z;
            }
        }
        else _682Arm.Holder.Visible = false;
    }
    float _armYaw;

    /// <summary>Ending B3: the Nine-Tailed Fox close in; once one is within 3 units, they surround
    /// the player and, after a few seconds, shoot.</summary>
    bool EndingB3(EventInstance e)
    {
        HoverAt682(Obj(e, 11));
        if (Facility.DoorFor(e.Room.RoomDoors[5]) is { } d5) d5.Open = true;
        var pl = PB;
        if (e.State3 == 0)
            foreach (var m in NpcMtf.All)
            {
                if (m.State == 5)
                {
                    m.State = 3;
                    m.PathStatus = m.FindPathTo(pl);
                    m.PathTimer = 70 * Rand(15, 20);
                    m.LastSeen = 70 * 300;
                }
                if (m.B.DistanceTo(pl) < 3.0f) { m.State = 5; m.PathStatus = 0; m.PathTimer = 0; m.CurrSpeed = 0; }
            }
        foreach (var m in NpcMtf.All)
        {
            if (m.State == 5 && m.B.DistanceTo(pl) < 3.0f && e.State3 == 0)
            {
                Sfx.Play2D(this, "SFX\\Ending\\GateB\\PlayerDetect.ogg");
                e.State3 += 1;
                foreach (var m2 in NpcMtf.All) { m2.State = 5; m2.PathStatus = 0; m2.PathTimer = 0; m2.CurrSpeed = 0; }
                break;
            }
        }
        if (e.State3 > 0 && e.State3 <= 500)
        {
            e.State3 += 1;
            Player.Playable = false;
            foreach (var m in NpcMtf.All) { m.EnemyX = pl.X; m.EnemyY = pl.Y; m.EnemyZ = pl.Z; }
        }
        else if (e.State3 > 500)
        {
            if (Audio != null) Audio.EventMusic = 0;
            Player.CurrSpeed = 0;
            Sfx.Play2D(this, "SFX\\Ending\\GateB\\Gunshot.ogg");
            Player.Kill("");
            Player.BlinkTimer = -10;
            foreach (var m in NpcMtf.All.ToList()) m.QueueFree();
            return true;
        }
        return false;
    }

    /// <summary>The Alpha Warheads (ExplosionTimer): rumble, then the flash, then death.</summary>
    void UpdateExplosion()
    {
        ref float t = ref WorldState.ExplosionTimer;
        if (t <= 0) return;
        t += 1;
        float was = t - 1;
        if (t < 140 && was < 5) t = 5;
        // co-op: the warheads take everyone in the facility, not just the host (user 2026-12-21, cover the gaps)
        foreach (var pl in Players.All.Count > 0 ? Players.All.ToList() : new List<PlayerController> { Player })
        {
            if (!IsInstanceValid(pl)) continue;
            using var __f = Players.FocusOn(pl);
            Explode(t, was);
        }
        if (t >= 140) WorldState.LightFlash = Mathf.Min((t - 140) / 10f, 5);
        if (t > 500) t = 0;
    }

    /// <summary>A sound in the focused player's head that isn't theirs alone (the warheads): straight to their machine,
    /// not played where they stand for everyone near them too.</summary>
    void Head(string path)
    {
        if (!Player.IsLocal && ScpcbD.Core.Announcements.SendNow is { } send) send(Player, path);
        else using (Players.FocusOn(Players.Local)) Sfx.Play2D(this, path);
    }

    /// <summary>The warheads on the player in focus (t this tick, was last tick's).</summary>
    void Explode(float t, float was)
    {
        if (t < 140)
        {
            if (was < 5)
            {
                Head("SFX\\Ending\\GateB\\Nuke1.ogg");
                Player.CameraShake = 10;
            }
            Player.CameraShake = Units.CurveValue(t / 60f, Player.CameraShake, 50);
        }
        else
        {
            Player.CameraShake = Mathf.Min(t / 20f, 20);
            if (was < 140)
            {
                Player.BlinkTimer = 1;
                Head("SFX\\Ending\\GateB\\Nuke2.ogg");
            }
            if (t > 160 && Player.KillTimer >= 0) Player.Kill("");
        }
    }
}
