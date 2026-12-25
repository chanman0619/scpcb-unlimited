using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// room035 (UpdateEvents Case "room035"): SCP-035 talks to you through the glass from its host
/// body. Opening the gas valves (lever 2) gasses the host; it dies after 35 seconds of it. Pulling
/// the door release (lever 1) lets it walk out of the facility. Once it's gone, the chamber holds
/// tentacles and whispers that sap your sanity, stamina and health. room2offices035: if 035 got
/// out, a corpse with a tentacle growing out of it lies in the offices.
/// </summary>
public partial class EventSystem
{
    NpcHuman? _host035;
    AudioStreamPlayer? _035voice;
    readonly NpcTentacle?[] _tentacles035 = new NpcTentacle?[2];
    AudioStreamPlayer3D? _whisper1, _whisper2;
    CpuParticles3D? _gas035a, _gas035b;

    void Say035(string file)
    {
        if (_035voice != null && IsInstanceValid(_035voice)) _035voice.Stop();
        _035voice = Sfx.Play2D(this, $"SFX\\SCP\\035\\{file}.ogg");
    }

    bool Voice035Playing => _035voice != null && IsInstanceValid(_035voice) && _035voice.Playing;

    void Gas035(EventInstance e, bool on)
    {
        if (on && _gas035a == null)
        {
            // CreateEmitter: speed 0.05, size change 0.007, falling (gravity -0.24), turned 90 (downwards)
            _gas035a = Smoke.Emit(this, Obj(e, 5), new Vector3(0, -1, 0), 0.05f, 0.007f, 15);
            _gas035b = Smoke.Emit(this, Obj(e, 6), new Vector3(0, -1, 0), 0.05f, 0.007f, 15);
        }
        if (_gas035a != null) _gas035a.Emitting = on;
        if (_gas035b != null) _gas035b.Emitting = on;
    }

    bool Room035(EventInstance e)
    {
        var r = e.Room;
        Facility.LeverByObj.TryGetValue((r, 1), out var lever0);
        Facility.LeverByObj.TryGetValue((r, 13), out var lever1);
        var d0 = Facility.DoorFor(r.RoomDoors[0]); var d1 = Facility.DoorFor(r.RoomDoors[1]);
        var d2 = Facility.DoorFor(r.RoomDoors[2]); var d3 = Facility.DoorFor(r.RoomDoors[3]);
        if (PlayerRoom != r)
        {
            if (e.State == 0)
            {
                if (e.Str != "prox" && Dist(r) < 20) { Sfx.Play2D(this, @"SFX\Room\035Chamber\InProximity.ogg"); e.Str = "prox"; }
            }
            else if (e.State < 0)
            {
                for (int i = 0; i <= 1; i++) { _tentacles035[i]?.QueueFree(); _tentacles035[i] = null; }
            }
            return false;
        }

        if (e.State == 0)
        {
            if (PB.DistanceTo(Obj(e, 3)) < 2)
            {
                var o4 = Obj(e, 4);
                _host035 = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(o4.X, 0.5f, o4.Z));
                _host035.SwapModel(@"GFX\NPCs\035.b3d");
                _host035.SetFrame(501);
                _host035.State = 6;
                _host035.Yaw = r.Angle + 270;
                e.State = 1;
            }
            return false;
        }

        if (e.State > 0)
        {
            var n = _host035;
            if (n == null || !IsInstanceValid(n)) return false;
            if (e.State == 1)
            {
                if (PB.DistanceTo(Obj(e, 3)) < 1.2f && InView(n.GlobalPosition + new Vector3(0, 0.5f * K, 0)) && Award(ScpcbD.Core.Achievements.A035))
                {
                    Sfx.Play2D(this, @"SFX\SCP\035\GetUp.ogg");
                    e.State = 1.5f;
                }
                return false;
            }
            if (d3 != null && d3.Open) e.State2 = Mathf.Max(e.State2, 1);
            if (lever0 != null) lever0.Locked = e.State2 == 20;
            if (lever0 == null || !lever0.On)
            {
                bool gas = lever1 != null && lever1.On;
                if (gas || (e.State3 > 25 * 70 && e.State3 < 50 * 70))
                {
                    Gas035(e, gas);
                    if (e.State3 > -30 * 70)
                    {
                        float before = Mathf.Abs(e.State3);
                        e.State3 = before + 1;
                        if (e.State3 > 1 && e.State3 - 1 <= 1) { n.State = 0; Say035("Gased1"); }
                        else if (e.State3 > 15 * 70 && e.State3 < 25 * 70)
                        {
                            if (e.State3 - 1 <= 15 * 70) { Say035("Gased2"); n.SetFrame(553); }
                            n.State = 6;
                            n.Animate(553, 529, -0.12f, false);
                        }
                        else if (e.State3 > 25 * 70 && e.State3 < 35 * 70)
                        {
                            n.State = 6;
                            n.Animate(529, 524, -0.08f, false);
                        }
                        else if (e.State3 > 35 * 70)
                        {
                            if (n.State == 6)
                            {
                                Player.Sanity = -150 * Mathf.Sin(Mathf.DegToRad(n.Frame - 524)) * 9;
                                n.Animate(524, 553, 0.08f, false);
                                if (n.Frame >= 553) n.State = 0;
                            }
                            if (e.State3 - 1 <= 35 * 70)
                            {
                                Say035("GasedKilled1");
                                Sfx.Play2D(this, @"SFX\SCP\035\KilledGetUp.ogg");
                                e.State = 60 * 70;
                            }
                        }
                    }
                }
                else
                {
                    // gas valves closed
                    if (n.State == 6)
                    {
                        if (n.Frame >= 501 && n.Frame <= 523) { n.Animate(501, 523, 0.08f, false); if (n.Frame >= 523) n.State = 0; }
                        if (n.Frame >= 524 && n.Frame <= 553) { n.Animate(524, 553, 0.08f, false); if (n.Frame >= 553) n.State = 0; }
                    }
                    Gas035(e, false);
                    if (n.State == 0)
                    {
                        n.Yaw = CurveAngle(YawTo(n.B, PB), n.Yaw, 15);
                        if (Rand(500) == 1)
                        {
                            n.State2 = n.B.DistanceTo(Obj(e, 4)) > 2 ? 1 : 0;
                            n.State = 1;
                        }
                    }
                    else if (n.State == 1)
                    {
                        float target;
                        if (n.State2 == 1)
                        {
                            target = YawTo(n.B, Obj(e, 4));
                            if (n.B.DistanceTo(Obj(e, 4)) < 0.2f) n.State = 0;
                        }
                        else
                        {
                            target = r.Angle - 180;
                            if (n.B.DistanceTo(Obj(e, 4)) > 2) n.State = 0;
                        }
                        n.Yaw = CurveAngle(target, n.Yaw, 15);
                    }
                    if (e.State3 > 0)
                    {
                        e.State3 = -e.State3;
                        if (e.State3 < -35 * 70) { Say035("GasedKilled2"); e.State = 60 * 70; }
                        else
                        {
                            if (e.State3 < -20 * 70) Say035("GasedStop2");
                            else { e.State3 = -21 * 70; Say035("GasedStop1"); }
                            e.State = 61 * 70;
                        }
                    }
                    else Monologue(e);
                }
            }
            else
            {
                // the door release: SCP-035 walks out
                if (e.State2 < 10)
                {
                    if (d2 != null) { d2.Open = false; d2.Locked = true; }
                    if (d1 != null && d0 != null && !d1.Open)
                    {
                        d0.Locked = false; d1.Locked = false;
                        d1.Use(null, false);
                        d0.Locked = true; d1.Locked = true;
                    }
                    if (e.State3 == 0) Say035("Escape");
                    else if (Mathf.Abs(e.State3) > 35 * 70) Say035("KilledEscape");
                    else Say035("GasedEscape");
                    e.State2 = 20;
                }
                if (e.State2 == 20 && d0 != null && d1 != null)
                {
                    float dist = n.B.DistanceTo(B(d0.GlobalPosition));
                    n.State = 1;
                    if (dist > 2.5f) n.Yaw = CurveAngle(YawTo(n.B, B(d1.GlobalPosition)), n.Yaw, 15);
                    else if (dist > 0.7f)
                    {
                        if (Voice035Playing) { n.State = 0; n.Yaw = CurveAngle(YawTo(n.B, PB), n.Yaw, 15); }
                        else n.Yaw = CurveAngle(YawTo(n.B, B(d0.GlobalPosition)), n.Yaw, 15);
                    }
                    else
                    {
                        // out of its area (user design 2026-12-12): it walks the facility on the NPC brain as SCP-035's host
                        n.MakeAutonomous(HumanRole.ClassD, n.GlobalPosition, 2);
                        n.Become035(freed: true);
                        _host035 = null;
                        e.State = -1; e.State2 = 0; e.State3 = 0;
                        d0.Locked = false; d1.Locked = false;
                        if (d2 != null) d2.Locked = false;
                        d1.Use(null, false);
                        foreach (var d in Facility.Doors)
                            if (d.Data.Kind == 2 && Mathf.Abs(r.X - d.GlobalPosition.X / K) < 4.5f && Mathf.Abs(r.Z + d.GlobalPosition.Z / K) < 4.5f)
                            { d.Use(null, false); break; }
                    }
                }
            }
            return false;
        }

        // SCP-035 has left: the chamber
        Gas035(e, lever1 != null && lever1.On);
        bool inside = false;
        var o7 = Obj(e, 7); var o8 = Obj(e, 8); var pl = PB;
        if (pl.X > Mathf.Min(o7.X, o8.X) && pl.X < Mathf.Max(o7.X, o8.X) && pl.Z > Mathf.Min(o7.Z, o8.Z) && pl.Z < Mathf.Max(o7.Z, o8.Z))
        {
            var o4 = Obj(e, 4);
            _tentacles035[0] ??= SpawnNpc<NpcTentacle>(new Vector3(o4.X, 0, o4.Z), "Tentacle");
            _tentacles035[0]!.PlaceAt(new Vector3(o4.X, 0, o4.Z));
            if (_tentacles035[0]!.State > 0) _tentacles035[1] ??= SpawnNpc<NpcTentacle>(new Vector3(r.X, 0, r.Z), "Tentacle");
            Player.Stamina = Units.CurveValue(Mathf.Min(60, Player.Stamina), Player.Stamina, 20);
            inside = true;
            e.State2 = Mathf.Min(e.State2 + 1f / 6000f, 1);
            e.State3 = Units.CurveValue(e.State2, e.State3, 50);
            if (Player.Wearing714 == 0 && Player.WearingHazmat < 3 && Player.WearingGasMask < 3)
            {
                Player.Sanity -= 1.1f;
                Drinks.BlurTimer = Mathf.Sin(Mathf.DegToRad(Time.GetTicksMsec() / 10f)) * Mathf.Abs(Player.Sanity);
            }
            Player.Injuries += Player.WearingHazmat == 0 ? 1f / 5000f : 1f / 10000f;
            if (Player.KillTimer < 0 && Player.Bloodloss >= 100)
                Player.DeathMsg = "Class D Subject D-9341 found dead inside SCP-035's containment chamber. The subject exhibits heavy hemorrhaging of blood vessels around the eyes and inside the mouth and nose. Sent for autopsy.";
        }
        if (_tentacles035[1] is { } t1)
        {
            t1.PlaceAt(new Vector3(r.X, 0, r.Z));
            float angle = Mathf.Wrap(t1.Yaw - r.Angle, 0, 360);
            if (angle > 90) t1.Yaw = angle < 225 ? r.Angle - 89 - 180 : r.Angle - 1;
        }
        if (!inside)
        {
            e.State2 = Mathf.Max(e.State2 - 1f / 2000f, 0);
            e.State3 = Mathf.Max(e.State3 - 1f / 100f, 0);
        }
        bool hear = e.State3 > 0 && Player.Wearing714 == 0 && Player.WearingHazmat < 3 && Player.WearingGasMask < 3;
        LoopAt(ref _whisper1, RoomAnchor(e), @"SFX\Room\035Chamber\Whispers1.ogg", 10, hear ? e.State3 : 0);
        LoopAt(ref _whisper2, RoomAnchor(e), @"SFX\Room\035Chamber\Whispers2.ogg", 10, hear ? (e.State3 - 0.5f) * 2 : 0);
        return false;
    }

    /// <summary>SCP-035's lines while you stand at the glass with the valves closed.</summary>
    void Monologue(EventInstance e)
    {
        float before = e.State;
        e.State += 1;
        bool Crossed(float t) => e.State > t * 70 && before <= t * 70;
        if (Crossed(4)) { Say035("Help1"); e.State = 10 * 70; }
        else if (Crossed(20)) Say035("Help2");
        else if (Crossed(40)) Say035("Idle1");
        else if (Crossed(50)) Say035("Idle2");
        else if (Crossed(80))
        {
            if (e.State2 != 0) e.State = 130 * 70; // the player already opened the closet
            else if (e.State3 < -30 * 70) Say035("GasedCloset");
            else if (e.State3 == 0) Say035("Closet1");
            else Say035("GasedCloset");
        }
        else if (e.State > 80 * 70)
        {
            if (e.State2 != 0) e.State = Mathf.Max(e.State, 100 * 70);
            if (Crossed(110))
            {
                if (e.State2 != 0) { Say035("Closet2"); e.State = 130 * 70; }
                else Say035("Idle3");
            }
            else if (Crossed(125)) Say035(e.State2 != 0 ? "Closet2" : "Idle4");
            else if (Crossed(150)) Say035("Idle5");
            else if (Crossed(200)) Say035("Idle6");
        }
    }

    /// <summary>room2offices035: SCP-035's last host and the tentacle growing out of it.</summary>
    NpcHuman? _035victim;
    NpcTentacle? _035victimTentacle;
    bool Room2Offices035(EventInstance e)
    {
        var e035 = _events.Find(x => x.Name == "room035");
        if (e035 == null || e035.State >= 0) return false;
        var r = e.Room;
        if (Dist(r) < 8)
        {
            if (_035victim == null)
            {
                _035victim = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(r.X, 0.5f, r.Z));
                _035victim.Yaw = r.Angle + 180;
                _035victim.MoveLocal(0, -0.5f);
                _035victim.State = 3;
                _035victim.ChangeTexture(7);
                _035victim.SetFrame(19);
            }
            if (_035victimTentacle == null && _035victim.B.DistanceTo(PB) < 2.5f)
            {
                var vb = _035victim.B;
                float a = Mathf.DegToRad(r.Angle + 90);
                _035victimTentacle = SpawnNpc<NpcTentacle>(new Vector3(vb.X + Mathf.Cos(a) * 0.6f, 0, vb.Z + Mathf.Sin(a) * 0.6f), "Tentacle");
                _035victimTentacle.Yaw = r.Angle;
            }
        }
        else if (Dist(r) > 15 && _035victimTentacle != null)
        {
            _035victimTentacle.QueueFree();
            _035victimTentacle = null;
        }
        return false;
    }
}
