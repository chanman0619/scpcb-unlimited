using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Items;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// The smaller room events: the pit ducks and SCP-1048's drawing, room3servers, room4's catwalk,
/// the tunnel smoke and blackout, testroom's gas, SCP-106's tunnel, victim, sinkhole, end room
/// and pipe-room walk-throughs, Emily's scream, and the dead guards.
/// </summary>
public partial class EventSystem
{
    Vector3 RoomB(EventInstance e) => new(e.Room.X, e.Room.Y, e.Room.Z);
    static readonly System.Collections.Generic.Dictionary<EventInstance, Prop?> _eventProps = new();
    readonly System.Collections.Generic.Dictionary<EventInstance, AudioStreamPlayer3D?> _eventLoops = new();
    readonly System.Collections.Generic.Dictionary<EventInstance, AudioStreamPlayer3D?> _eventSounds = new();

    NpcHuman DeadGuard(Vector3 at, float yaw, float frame)
    {
        var g = SpawnHuman(NpcHuman.Kind.Guard, at);
        g.Yaw = yaw; g.SetFrame(frame); g.State = 8;
        return g;
    }

    // ---------------------------------------------------------------- room3pitduck

    bool Room3PitDuck(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        _eventProps.TryGetValue(e, out var duck);
        if (duck == null)
        {
            var o0 = Obj(e, 0);
            duck = MakeProp("GFX\\npcs\\duck_low_res.b3d", o0, 0.07f, 0, YawTo(o0, RoomB(e)));
            if (duck != null) Tint(duck.Model, Colors.White); // duck1.png is the default texture
            _eventProps[e] = duck;
            return false;
        }
        // a saxophone plays when it's not being watched
        if (!InView(duck.Holder.GlobalPosition))
        {
            e.State += 1;
            if (Rand(200) == 1 && e.State > 300)
            {
                e.State = 0;
                _eventSounds[e] = Sfx.Play3D(duck.Holder, "SFX\\SCP\\Joke\\Saxophone.ogg", 6);
            }
        }
        else if (_eventSounds.GetValueOrDefault(e) is { } s && IsInstanceValid(s)) s.Stop();
        return false;
    }

    // ---------------------------------------------------------------- room3pit1048

    bool Room3Pit1048(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        _eventProps.TryGetValue(e, out var p);
        if (p == null)
        {
            if (e.State >= 3) return true;
            // SCP-1048 holding a drawing (one of 20, the inventory's "Drawing" gets the same picture)
            string img = $"GFX\\items\\1048\\1048_{Rand(1, 20)}.jpg";
            if (ItemTemplates.Find("Drawing", "paper") is { } t) t.ImgPath = img;
            p = MakeProp("GFX\\npcs\\scp-1048pp.b3d", Obj(e, 0), 0.05f, -90);
            p?.SetFrame(414);
            _eventProps[e] = p;
            return false;
        }
        var b = B(p.Holder.GlobalPosition);
        p.Pose(-90, YawTo(b, PB));
        if (e.State == 0)
        {
            if (b.DistanceTo(PB) < 3.0f && InView(p.Holder.GlobalPosition)) { e.State = 1; ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A1048); }
        }
        else if (e.State == 1) { p.Animate2(1, 205, 0.5f, false); if (p.Frame >= 205) e.State = 2; }
        else if (e.State == 2)
        {
            p.Animate2(205, 353, 1.0f);
            if (b.DistanceTo(PB) < 1.5f)
            {
                if (Interaction != null) Interaction.EventHand = p.Holder;
                if (ClickedThisTick())
                {
                    if (Inventory != null && Inventory.FreeSlot() < 0) Messages.Show("You cannot carry any more items.", 70 * 5);
                    else
                    {
                        var item = Facility.SpawnItem("Drawing", "paper", b.X, b.Y, b.Z);
                        Inventory?.PickItem(item);
                        p.Free(); _eventProps[e] = null;
                        e.State = 3;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    bool _clickWas;
    /// <summary>MouseHit1: the left button went down this tick.</summary>
    bool ClickedThisTick() => Player.UseHit;   // the event's player's click (co-op: not only the local mouse)

    // ---------------------------------------------------------------- room3servers

    bool Room3Servers(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        if (e.State3 == 0 && Scp173 != null && Scp173.Idle == 0 && Player.BlinkTimer < -10)
        {
            // SCP-173 waits by one of the server rows
            var o = Obj(e, Rand(0, 2));
            Scp173.PlaceAt(o);
            e.State3 = 1;
        }
        if (e.Room.Template.Name != "room3servers" || !e.Room.Objects.ContainsKey(3)) return false;
        _eventProps.TryGetValue(e, out var duck);
        if (duck == null) { _eventProps[e] = duck = MakeProp("GFX\\npcs\\duck_low_res.b3d", Obj(e, 3), 0.07f, 0, e.Room.Angle); if (duck == null) return false; }
        // a duck floating in the flooded basement, turning to face you while you blink
        if (Player.BlinkTimer < -8 && Player.BlinkTimer > -12) duck.Pose(0, YawTo(B(duck.Holder.GlobalPosition), B(Player.Camera.GlobalPosition)));
        if (e.State2 == 0) { e.State = Units.CurveValue(0, e.State, 15); if (Rand(800) == 1) e.State2 = 1; }
        else { e.State += 0.5f; if (e.State > 360) e.State = 0; if (Rand(1200) == 1) e.State2 = 0; }
        var db = B(duck.Holder.GlobalPosition);
        duck.Holder.GlobalPosition = Units.FromBlitz(db.X, -608 * RS + 0.05f + Mathf.Sin(Mathf.DegToRad(e.State + 270)) * 0.05f, db.Z);
        return false;
    }

    // ---------------------------------------------------------------- room4

    ulong _room4Next;
    bool Room4(EventInstance e)
    {
        if (Time.GetTicksMsec() < _room4Next) return false;
        _room4Next = Time.GetTicksMsec() + 5000;
        if (PlayerRoom == e.Room || Dist(e.Room) >= 16) return false;
        if (Scp049 is { State: 2 } n && IsInstanceValid(n) && n.GlobalPosition.DistanceTo(Player.GlobalPosition) / K > 16)
        {
            // SCP-049 waits on the catwalk
            var local = MapGenerator.RotY(new System.Numerics.Vector3(368, 528, 176) * RS, e.Room.Angle);
            n.PlaceAt(new Vector3(e.Room.X + local.X, local.Y, e.Room.Z + local.Z));
            n.PathStatus = 0; n.State = 4; n.State2 = 0; n.State3 = 0;
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- tunnels

    bool Tunnel2Smoke(EventInstance e)
    {
        if (PlayerRoom != e.Room || Dist(e.Room) >= 3.5f) return false;
        Sfx.Play3D(RoomAnchor(e), "SFX\\Room\\TunnelBurst.ogg");
        for (int i = 0; i <= 1; i++) Smoke.Emit(this, Obj(e, i), new Vector3(0, -1, 0), 0.06f, 0.007f, 10, 4);
        return true;
    }

    bool Tunnel2(EventInstance e)
    {
        if (PlayerRoom == e.Room)
        {
            if (Scp173 != null && Scp173.Idle > 1) return true;
            if (e.State == 0 && Dist(e.Room) < 3.5f)
            {
                Sfx.Play2D(this, "SFX\\General\\LightSwitch.ogg");
                e.State = 1;
            }
        }
        if (e.State > 0 && e.State < 200)
        {
            // the lights die; something moves in the dark
            Player.BlinkTimer = -10;
            if (e.State > 30)
            {
                Player.LightBlink = 1.0f;
                if (e.State - 1 <= 30) Sfx.Play2D(this, "SFX\\ambient\\general\\ambient3.ogg");
            }
            if (e.State - 1 <= 100 && e.State > 100)
            {
                Sfx.Play2D(this, "SFX\\ambient\\general\\ambient6.ogg");
                if (Scp173 != null) { Scp173.PlaceAt(new Vector3(e.Room.X, 0.6f, e.Room.Z)); Scp173.Idle = 1; }
            }
            Player.LightBlink = 1.0f;
            e.State += 1;
        }
        else if (e.State != 0)
        {
            Player.BlinkTimer = Player.BlinkFreq;
            if (Scp173 != null) Scp173.Idle = 0;
            return true;
        }
        return false;
    }

    bool Tunnel106(EventInstance e)
    {
        var s = Scp106;
        if (s == null) return true;
        float d = Dist(e.Room);
        if (e.State == 0)
        {
            if (d < 5.0f && d > 0)
            {
                if (s.State >= 0) e.State = 1;
                else if (s.State <= -10 && s.GlobalPosition.DistanceTo(Player.GlobalPosition) / K > 5 && !InView(s.GlobalPosition)) { e.State = 1; e.State2 = 1; }
            }
            else if (WorldState.Contained106) return true;
        }
        else if (e.State == 1)
        {
            if (d < 3.0f || Rand(7000) == 1)
            {
                e.State = 2;
                Decals.Spawn(this, 0, new Vector3(e.Room.X, 445 * RS, e.Room.Z), -90, Rand(360), 0, Rnd(0.5f, 0.7f), Rnd(0.7f, 0.85f));
                Sfx.Play2D(this, "SFX\\Horror\\Horror10.ogg");
            }
            else if (d > 8.0f)
            {
                s.Idle = false;
                if (Rand(5) != 1) s.State = -10000;
                return true;
            }
        }
        else
        {
            if (e.State2 == 1 && Audio != null) Audio.EventMusic = 10;
            e.State += 1;
            var pl = PB;
            if (e.State <= 180)
            {
                // SCP-106 drops through the ceiling
                s.B = new Vector3(e.Room.X, pl.Y + 0.3f + 1.0f - Mathf.Min(Mathf.Sin(Mathf.DegToRad(e.State)) * 1.5f, 1.1f) - 0.15f, e.Room.Z);
                s.Yaw = YawTo(s.B, pl);
                s.AnimateExt(55, 104, 0.1f);
                s.Idle = true; s.State = 1; s.Visible = true;
            }
            else if (e.State < 300)
            {
                s.Idle = false; s.State = -10;
                s.B = new Vector3(e.Room.X, -3.0f, e.Room.Z);
                s.PathTimer = 70 * 10; s.PathStatus = 0; s.PathLocation = 0;
                Decals.Spawn(this, 0, new Vector3(e.Room.X, 0.01f, e.Room.Z), 90, Rand(360), 0, 0.05f, 0.8f)?.Grow(0.01f);
                e.State = 300;
            }
            else if (e.State < 800)
            {
                if (s.B.Y >= pl.Y + 0.3f - 0.05f) return true;
                var sb = s.B;
                s.B = new Vector3(sb.X, sb.Y + ((pl.Y + 0.3f - 0.11f) - sb.Y) / 50f, sb.Z);
                if (s.B.Y < -0.1f) s.CurrSpeed = 0;
            }
            else return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- SCP-106's victims

    readonly System.Collections.Generic.Dictionary<EventInstance, NpcHuman> _victims = new();

    bool Victim106(EventInstance e)
    {
        if (WorldState.Contained106) return false;
        if (PlayerRoom == e.Room && e.State == 0)
        {
            Decals.Spawn(this, 0, new Vector3(e.Room.X, 799 * RS, e.Room.Z), -90, Rand(360), 0, 0.05f, 0.8f)?.Grow(0.0015f);
            Sfx.Play3D(RoomAnchor(e), "SFX\\SCP\\106\\Decay3.ogg", 15);
            e.State = 1;
        }
        if (e.State <= 0) return false;
        _victims.TryGetValue(e, out var n);
        if (n == null) e.State += 1;
        if (e.State <= 200) return false;
        if (n == null)
        {
            // a body falls out of the ceiling
            // CB spawns it at 900 (above the 800 ceiling) and Blitz's one-sided collision lets it fall
            // through; our room collision is double-sided, so start it just under the ceiling instead
            n = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(e.Room.X, e.Room.Y + 700 * RS, e.Room.Z));
            n.Yaw = Rnd(0, 360);
            n.ChangeTexture(5);
            n.State = 6;
            // a Level 2 keycard on him, found by searching the body (user request 2026-12-09)
            ScpcbD.World.Npcs.Population.Give(n, "Level 2 Key Card", "key2");
            _victims[e] = n;
            Sfx.Play2D(this, "SFX\\Horror\\Horror0.ogg");
            Sfx.Play3D(n, "SFX\\SCP\\106\\Decay2.ogg", 15);
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--logevents") && Engine.GetPhysicsFrames() % 30 == 0) GD.Print($"106victim s{e.State:0} body at {n.B} visible {n.Visible} dead {n.IsDead} state {n.State} frame {n.Frame:0.0} player {PB}");
        if (n.B.Y > 0.35f)
        {
            n.Animate(1, 10, 0.12f, false);
            float dist = n.GlobalPosition.DistanceTo(Player.GlobalPosition) / K;
            if (dist < 0.8f)
            {
                var away = (Player.GlobalPosition - n.GlobalPosition); away.Y = 0;
                Player.GlobalPosition += away.Normalized() * (0.8f - dist) * (0.8f - dist) * K;
            }
        }
        else
        {
            e.State += 1;
            n.Animate(11, 19, 0.25f, false);
            if (!e.Str.StartsWith("fell"))
            {
                Sfx.Play2D(this, "SFX\\General\\BodyFall.ogg");
                Decals.Spawn(this, 0, new Vector3(e.Room.X, 0.001f, e.Room.Z), 90, Rand(360), 0, 0.4f, 0.8f);
                e.Str = "fell";
            }
            if (e.State > 400) return true;
        }
        return false;
    }

    AudioStreamPlayer3D? _sinkholeLoop;
    /// <summary>Where SCP-106's corrosion has eaten through the floor (Godot centre of each hole): NPCs fall in too.</summary>
    public static readonly List<Vector3> Sinkholes = new();
    readonly HashSet<EventInstance> _sinkholeKnown = new();

    bool Sinkhole106(EventInstance e)
    {
        if (e.State >= 1 && _sinkholeKnown.Add(e))
        {
            var c = Units.FromBlitz(e.Room.X, e.Room.Y, e.Room.Z);
            Sinkholes.Add(c);
            // a loaded game from before decals were saved: the hole is there but its mark isn't
            if (!CbDecal.Live.Any(d => d.Id == 0 && IsInstanceValid(d) && new Vector2(d.GlobalPosition.X - c.X, d.GlobalPosition.Z - c.Z).Length() < 2f * Units.BlitzToMeters))
                Decals.Spawn(this, 0, new Vector3(e.Room.X, 0.01f, e.Room.Z), 90, Rand(360), 0, 2.5f);
        }
        if (e.State == 0)
        {
            Decals.Spawn(this, 0, new Vector3(e.Room.X + Rnd(-0.5f, 0.5f), 0.01f, e.Room.Z + Rnd(-0.5f, 0.5f)), 90, Rand(360), 0, 2.5f);
            e.State = 1;
            return false;
        }
        if (PlayerRoom != e.Room) { e.State2 = 0; return false; }
        Player.Sinking = false;
        LoopAt(ref _sinkholeLoop, RoomAnchor(e), "SFX\\Room\\Sinkhole.ogg", 4.5f, 1.5f);
        var pl = PB;
        float dist = new Vector2(pl.X - e.Room.X, pl.Z - e.Room.Z).Length();
        if (dist < 2.0f)
        {
            // the floor gives way into SCP-106's corrosion
            Player.CurrSpeed = Units.CurveValue(0, Player.CurrSpeed, Mathf.Max(dist * 50, 1));
            Player.CrouchState = (2.0f - dist) / 2.0f;
            Player.Sinking = dist < 0.5f;
            if (dist < 0.5f)
            {
                if (e.State2 == 0) Sfx.Play2D(this, "SFX\\Room\\SinkholeFall.ogg");
                float x = Units.CurveValue(e.Room.X, pl.X, 10), y = Units.CurveValue(e.Room.Y - e.State2, pl.Y, 25), z = Units.CurveValue(e.Room.Z, pl.Z, 10);
                Player.GlobalPosition = Units.FromBlitz(x, y, z);
                Player.DropSpeed = 0;
                e.State2 = Mathf.Min(e.State2 + 1f / 200f, 2.0f);
                Player.LightBlink = Mathf.Min(e.State2 * 5, 10);
                if (e.State2 >= 2.0f) { Player.Sinking = false; Scp106?.OnCatch?.Invoke(); e.State2 = 0; }
            }
        }
        return false;
    }

    bool EndRoom106(EventInstance e)
    {
        if (WorldState.Contained106 || Scp106 is not { } s) return false;
        var r = e.Room;
        _victims.TryGetValue(e, out var n);
        var d0 = Facility.DoorFor(r.RoomDoors[0]);
        if (e.State == 0)
        {
            float d = Dist(r);
            if (d < 8 && d > 0)
            {
                if (s.State < 0) return true;
                // a janitor shut in the end room
                var at = d0 != null ? B(d0.GlobalPosition) : RoomB(e);
                n = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(at.X, 0.5f, at.Z));
                n.ChangeTexture(4);
                n.Yaw = YawTo(n.B, RoomB(e));
                n.MoveLocal(0, 0.5f);
                _victims[e] = n;
                if (d0 != null) d0.Open = false;
                Sfx.Play3D(RoomAnchor(e), "SFX\\Door\\EndroomDoor.ogg", 15);
                e.State = 1;
            }
            return false;
        }
        if (n == null) return true;
        if (e.State == 1)
        {
            if (PlayerRoom == r)
            {
                n.State = 1;
                e.State = 2;
                if (_eventLoops.GetValueOrDefault(e) is { } l && IsInstanceValid(l)) l.Stop();
                Sfx.Play2D(this, "SFX\\Character\\Janitor\\106Abduct.ogg");
            }
            else if (Dist(r) < 8)
            {
                var loop = _eventLoops.GetValueOrDefault(e);
                LoopAt(ref loop, n, "SFX\\Character\\Janitor\\Idle.ogg", 15, 1);
                _eventLoops[e] = loop;
            }
            // out of earshot: the janitor's calling stops (it used to loop on at its last volume wherever the player went)
            else if (_eventLoops.GetValueOrDefault(e) is { } far && IsInstanceValid(far) && far.Playing) far.Stop();
        }
        else if (e.State == 2)
        {
            if (n.B.DistanceTo(RoomB(e)) < 1.5f)
            {
                Decals.Spawn(this, 0, new Vector3(r.X, 0.01f, r.Z), 90, Rand(360), 0, 0.05f)?.Grow(0.008f, 1, 10000);
                e.State = 3;
            }
        }
        else
        {
            // SCP-106 rises in the middle of the room and drags the janitor down
            float dist = new Vector2(n.B.X - r.X, n.B.Z - r.Z).Length();
            s.Idle = true; s.Visible = true;
            s.B = new Vector3(r.X, 0, r.Z);
            s.Yaw = YawTo(s.B, n.B);
            // the player can't hold him off or stand in his way, and he makes for the middle: pushed off his line he walked past it
            // and the scene never ended
            n.CollisionMask &= ~4u;
            if (n.State == 1 && dist >= 0.4f) n.Yaw = YawTo(n.B, RoomB(e));
            if (dist < 0.4f || n.State == 6)
            {
                // through the floor: his body still met it and was put back on top each tick, so he stood stuck on SCP-106 till he
                // was gone (user report 2026-12-28; CB's ResetEntity lets him through)
                n.CollisionLayer = 0; n.CollisionMask = 0; n.Gravity = false;
                if (n.State == 1) n.SetFrame(41);
                e.State += 0.5f;
                n.State = 6;
                n.CurrSpeed = Units.CurveValue(0, n.CurrSpeed, 25);
                n.PlaceAt(new Vector3(Units.CurveValue(r.X, n.B.X, 25), 0.3f - e.State / 70f, Units.CurveValue(r.Z, n.B.Z, 25)));
                n.Animate(41, 58, 0.1f, false);
                if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0 && (int)(e.State * 2) % 20 == 0) GD.Print($"[106end] {e.State:0.0} janitor {n.B:0.00}");
                s.AnimateExt(206, 112, -1.0f, false);
            }
            else s.AnimateExt(112, 206, 1.5f, false);
            Player.CurrSpeed = Mathf.Min(Player.CurrSpeed - Player.CurrSpeed * (0.15f / Mathf.Max(n.GlobalPosition.DistanceTo(Player.GlobalPosition) / K, 0.01f)), Player.CurrSpeed);
            if (e.State > 100)
            {
                s.B = new Vector3(s.B.X, -100, s.B.Z);
                s.Idle = false;
                if (PB.DistanceTo(RoomB(e)) < 2.5f) s.State = -0.1f;
                n.QueueFree();
                return true;
            }
        }
        return false;
    }

    bool Pipes106(EventInstance e)
    {
        if (WorldState.Contained106 || Scp106 is not { } s) return false;
        if (e.State == 0) { if (PlayerRoom == e.Room) e.State = 1; return false; }
        float before = e.State;
        e.State += 0.7f;
        var o0 = Obj(e, 0); var o1 = Obj(e, 1);
        float len = o0.DistanceTo(o1);
        float y = PB.Y + 0.3f - 0.15f;
        Vector3 Along(float f) => new(o0.X + (o1.X - o0.X) * f, y, o0.Z + (o1.Z - o0.Z) * f);
        if (e.State < 50)
        {
            // walks to the middle of the pipe room
            s.Idle = true; s.Visible = true;
            s.B = Along(0.5f * (e.State / 50f));
            s.Yaw = YawTo(o0, o1);
            s.AnimateExt(284, 333, 0.02f * 35);
        }
        else if (e.State < 200)
        {
            // looks around
            s.Idle = true;
            s.AnimateExt(334, 494, 0.2f);
            s.B = Along(0.5f);
            s.Yaw = Units.CurveValue(e.State, s.Yaw, 30);
            if (s.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 4.0f && Mathf.Wrap(YawTo(s.B, PB) - s.Yaw, 0, 360) < 80)
            {
                s.State = -11; s.Idle = false;
                Sfx.Play2D(this, "SFX\\Horror\\Horror10.ogg");
                e.State = 260;
            }
        }
        else if (e.State < 250)
        {
            // and leaves
            s.Idle = true;
            s.B = Along((e.State - 150) / 100f);
            s.Yaw = YawTo(o0, o1);
            s.AnimateExt(284, 333, 0.02f * 35);
        }
        if (e.State / 250f > 0.3f && before / 250f <= 0.3f)
        {
            Sfx.Play2D(this, "SFX\\Horror\\Horror6.ogg");
            Decals.Spawn(this, 0, Obj(e, 2), 0, e.Room.Angle - 90, Rnd(0, 360), 0.1f)?.Grow(0.003f, 1, 90000).Fade(0.01f, 0.005f);
        }
        if (e.State / 250f > 0.65f && before / 250f <= 0.65f)
            Decals.Spawn(this, 0, Obj(e, 3), 0, e.Room.Angle + 90, Rnd(0, 360), 0.1f)?.Grow(0.003f, 1, 90000).Fade(0.01f, 0.005f);
        if (e.State > 250) { s.Idle = false; return true; }
        return false;
    }

    // ---------------------------------------------------------------- testroom (SCP-682's old test chamber)

    bool TestRoom(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        _eventProps.TryGetValue(e, out var p);
        if (e.State == 0)
        {
            // SCP-1048 crawls across the floor below
            var pl = PB;
            var local = MapGenerator.RotY(new System.Numerics.Vector3(pl.X - e.Room.X, 0, pl.Z - e.Room.Z), -e.Room.Angle);
            float side = local.Z == 0 ? -1 : -Mathf.Sign(local.Z);
            var at = MapGenerator.RotY(new System.Numerics.Vector3(-720, 0, 816 * side) * RS, e.Room.Angle);
            p = MakeProp("GFX\\npcs\\scp-1048.b3d", new Vector3(e.Room.X + at.X, 0, e.Room.Z + at.Z), 0.05f, -90, e.Room.Angle - 90);
            p?.SetFrame(297);
            _eventProps[e] = p;
            e.State = 1;
        }
        if (e.State > 0 && PB.DistanceTo(Obj(e, 6)) < 2.5f)
        {
            // the gas
            Sfx.Play2D(this, "SFX\\SCP\\079\\TestroomWarning.ogg");
            for (int i = 0; i <= 5; i++) Smoke.Emit(this, Obj(e, i), new Vector3(0, -1, 0), 0.042f, 0.0025f, 5);
            e.State = -e.State;
        }
        if (p != null)
        {
            p.Animate2(284, 295, 0.3f);
            // MoveEntity 0, -0.008, 0 with the model pitched -90: it crawls along its own length
            var fwd = p.Model.Basis * new Vector3(0, -1, 0);
            p.Holder.GlobalPosition += fwd.Normalized() * 0.008f * K;
            var lb = MapGenerator.RotY(new System.Numerics.Vector3(B(p.Holder.GlobalPosition).X - e.Room.X, 0, B(p.Holder.GlobalPosition).Z - e.Room.Z), -e.Room.Angle) / RS;
            if (Mathf.Abs(lb.X) > 725) { p.Free(); _eventProps[e] = null; e.State *= 2; }
        }
        return e.State == -2;
    }

    // ---------------------------------------------------------------- dead guards, Emily, the broken elevator

    bool Room4Tunnels(EventInstance e)
    {
        float d = Dist(e.Room);
        if (d >= 10 || d <= 0) return false;
        var local = MapGenerator.RotY(new System.Numerics.Vector3(1, 0, 1), 0);
        var n = SpawnHuman(NpcHuman.Kind.ClassD, new Vector3(e.Room.X + 1, 0.5f, e.Room.Z + 1));
        n.ChangeTexture(1); // body1.jpg
        n.Yaw = e.Room.Angle - Rand(20, 60);
        n.SetFrame(19); n.State = 8;
        return true;
    }

    AudioStreamPlayer3D? _gwAlarm;
    CpuParticles3D? _gwSteam;
    bool Room2GwB(EventInstance e)
    {
        if (Dist(e.Room) >= 8) { if (_gwSteam != null) _gwSteam.Emitting = false; _gwAlarm?.Stop(); return false; }
        if (e.State == 0)
        {
            var o2 = Obj(e, 2);
            DeadGuard(o2 + new Vector3(0, 0.5f, 0), YawTo(o2, RoomB(e)), 288);
            _gwSteam = Smoke.Emit(this, Obj(e, 0), new Vector3(-Mathf.Sin(Mathf.DegToRad(e.Room.Angle - 90)), 0.86f, Mathf.Cos(Mathf.DegToRad(e.Room.Angle - 90))), 0.01f, 0.004f, 10, 0, Smoke.SmokeWhite); // steam: CB particle image 6
            e.State = 1;
        }
        if (_gwSteam != null) _gwSteam.Emitting = true;
        LoopAt(ref _gwAlarm, RoomAnchor(e), "SFX\\Alarm\\Alarm4.ogg", 5, 1);
        return false;
    }

    AudioStreamPlayer3D? _emily;
    bool Room2Scps2(EventInstance e)
    {
        if (Dist(e.Room) >= 15) return false;
        if (WorldState.Contained106 || (Scp106 != null && Scp106.State < 0)) e.State = 2;
        var d0 = Facility.DoorFor(e.Room.RoomDoors[0]);
        if (e.State < 2)
        {
            if (e.State == 0)
            {
                // Emily's scream behind the locked door, and the stain under it
                _emily = Sfx.Play3D(Anchor(e, 0), "SFX\\Character\\Scientist\\EmilyScream.ogg", 100);
                Decals.Spawn(this, 0, new Vector3(Obj(e, 0).X, e.Room.Y + 2 * RS, Obj(e, 0).Z), 90, Rand(360), 0, 0.5f, 0.8f);
                e.State = 1;
            }
            else if (_emily == null || !IsInstanceValid(_emily) || !_emily.Playing)
            {
                e.State = 2;
                if (d0 != null) d0.Locked = false;
            }
            return false;
        }
        if (d0 != null) d0.Locked = false;
        if (e.Str != "stain") Decals.Spawn(this, 0, new Vector3(Obj(e, 0).X, e.Room.Y + 2 * RS, Obj(e, 0).Z), 90, Rand(360), 0, 0.5f, 0.8f);
        return true;
    }

    Node3D? _shaftButton;
    bool Room2Shaft(EventInstance e)
    {
        if (e.State == 0)
        {
            var o1 = Obj(e, 1);
            DeadGuard(o1 + new Vector3(0, 0.5f, 0), e.Room.Angle + 180, 286);
            var bp = Obj(e, 2);
            _shaftButton = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\Button.x"));
            if (_shaftButton != null)
            {
                _shaftButton.Position = Units.FromBlitz(bp.X, bp.Y, bp.Z);
                _shaftButton.Basis = ModelBuilder.BlitzEuler(0, e.Room.Angle + 270, 0).Scaled(Vector3.One * 0.03f * K);
                AddChild(_shaftButton);
            }
            e.State = 1;
        }
        if (PlayerRoom == e.Room && _shaftButton != null && ButtonPressed(_shaftButton))
        {
            Messages.Show("The elevator appears to be broken.", 5 * 70);
            Sfx.Play3D(_shaftButton, "SFX\\Interact\\Button2.ogg");
        }
        return false;
    }

    readonly System.Collections.Generic.Dictionary<EventInstance, Node3D[]> _liftButtons = new();

    /// <summary>room1lifts: both elevators are out of order.</summary>
    bool Room1Lifts(EventInstance e)
    {
        if (!_liftButtons.TryGetValue(e, out var buttons))
        {
            buttons = new Node3D[2];
            for (int i = 0; i <= 1; i++)
            {
                var bp = Obj(e, i);
                var b = ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\Button.x")) ?? new Node3D();
                b.Position = Units.FromBlitz(bp.X, bp.Y, bp.Z);
                b.Basis = ModelBuilder.BlitzEuler(0, e.Room.Angle, 0).Scaled(Vector3.One * 0.03f * K);
                AddChild(b);
                buttons[i] = b;
            }
            _liftButtons[e] = buttons;
        }
        if (PlayerRoom != e.Room) return false;
        foreach (var b in buttons)
            if (ButtonPressed(b))
            {
                Messages.Show("The elevator appears to be broken.", 5 * 70);
                Sfx.Play3D(b, @"SFX\Interact\Button2.ogg");
            }
        return false;
    }
}
