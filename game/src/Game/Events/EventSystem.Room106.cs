using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// room106, the femur breaker. A lure subject lies in the chamber; with sound transmission on, the
/// button breaks his femur and his screams call SCP-106 (about 36 s later). The magnets hold the
/// containment chamber up: they must be off when SCP-106 arrives (or it breaks out) and back on
/// before it finishes feeding (or it comes for the player). Done right, Contained106 is set.
/// </summary>
public partial class EventSystem
{
    NpcHuman? _lure;
    Node3D? _chamber;
    Node3D? _femurButton;
    AudioStreamPlayer? _106Static, _106Voice;
    bool _soundTransmission, _mouseWasDown;
    float _chamberY;

    void Build106(RoomInstance r)
    {
        if (r.Objects.TryGetValue(6, out var c))
        {
            _chamberY = c.Y;
            _chamber = SolidProp("GFX\\map\\room1062.b3d", new Vector3(c.X, c.Y, c.Z), RS, r.Angle, true);
        }
        if (r.Objects.TryGetValue(4, out var bp))
        {
            _femurButton = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\Button.x"));
            if (_femurButton != null)
            {
                _femurButton.Position = Units.FromBlitz(bp.X, bp.Y, bp.Z);
                _femurButton.Basis = ModelBuilder.BlitzEuler(0, r.Angle, 0).Scaled(Vector3.One * 0.03f * K);
                AddChild(_femurButton);
            }
        }
        // the camera over the chamber, shown on the screen by the levers
        if (r.Objects.TryGetValue(11, out var cp) && r.Objects.TryGetValue(12, out var sp))
        {
            var sc = SecurityCam.Create(new Vector3(cp.X, cp.Y, cp.Z), r.Angle + 45 + 90 + 180, 45, 20);
            sc.Player = Player;
            sc.Close = () => PlayerRoom == r || Dist(r) < 6;
            AddChild(sc);
            float scale = RS * 4.5f * 0.4f;
            var probe = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\monitor.b3d"));
            var mb = probe != null ? MeshBox(probe) : Vector3.One;
            probe?.QueueFree();
            sc.AddScreen(this, new Vector3(sp.X, sp.Y, sp.Z), r.Angle - 10, new Vector2(mb.X, mb.Y) * scale * 0.95f * K, scale);
        }
    }

    /// <summary>UpdateButton + MouseHit1 on a free-standing button: within 0.7 units, in view, clicked.</summary>
    bool ButtonPressed(Node3D button)
    {
        bool down = Input.IsMouseButtonPressed(MouseButton.Left) && Input.MouseMode == Input.MouseModeEnum.Captured;
        bool hit = down && !_mouseWasDown;
        var cam = Player.Camera;
        var to = button.GlobalPosition - cam.GlobalPosition;
        bool close = to.Length() / K < 0.7f + 0.3f && to.Normalized().Dot(-cam.GlobalBasis.Z) > 0.9f;
        if (close && Interaction != null) Interaction.EventHand = button;
        if (close && hit) Sfx.Play3D(button, "SFX\\Interact\\Button.ogg");
        return close && hit;
    }

    /// <summary>Test hook --femurtest[=fail]: plays the containment through by working the levers.</summary>
    public string FemurTest(bool fail, bool talk = false)
    {
        if (Find("room106") is not { } e) return "no room106";
        var r = e.Room;
        var mag = Facility.LeverByObj.GetValueOrDefault((r, 1));
        var tr = Facility.LeverByObj.GetValueOrDefault((r, 3));
        if (tr != null) tr.Pitch = 80;
        if (e.State == 0 && _soundTransmission && (!talk || Engine.GetPhysicsFrames() > 70 * 25)) { e.State = 1; _106Voice = LureSay("SFX\\Room\\106Chamber\\FemurBreaker.ogg"); }
        if (mag != null)
        {
            if (e.State3 > 2300 && e.State3 < 2600) mag.Pitch = -80;          // magnets off before 106 arrives
            if (!fail && e.State3 > 2800) mag.Pitch = 80;                      // back on while it feeds
        }
        return $"femur s {e.State:0} s2 {e.State2:0} s3 {e.State3:0} transmission {_soundTransmission} contained {WorldState.Contained106} 106 {(Scp106 != null ? $"state {Scp106.State:0.0} idle {Scp106.Idle} at {Scp106.B}" : "-")}";
    }

    static readonly bool LogLure = OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--femurtest"));

    /// <summary>The lure subject's audio over the sound transmission.</summary>
    AudioStreamPlayer? LureSay(string file)
    {
        var p = Sfx.Play2D(this, file);
        if (LogLure) GD.Print($"lure says {file} at {Engine.GetPhysicsFrames()}: {(p != null ? $"playing, {p.Stream.GetLength():0.0}s" : "FAILED")}");
        return p;
    }

    bool Room106(EventInstance e)
    {
        var r = e.Room;
        bool mouseDown = Input.IsMouseButtonPressed(MouseButton.Left);
        if (_soundTransmission)
        {
            if (e.State == 1) e.State3 = Mathf.Min(e.State3 + 1, 4000);
            if (!VoicePlaying(_106Static)) _106Static = Sfx.Play2D(this, "SFX\\Radio\\static.ogg");
        }
        var o5 = Obj(e, 5);
        if (_lure == null)
        {
            _lure = SpawnHuman(NpcHuman.Kind.ClassD, o5 + new Vector3(0, 0.1f, 0));
            _lure.Gravity = false;
        }
        if (PlayerRoom != r)
        {
            if (PlayerRoom?.Template.Name is "pocketdimension" or "dimension1499") { _106Static?.Stop(); _106Voice?.Stop(); }
            _mouseWasDown = mouseDown;
            return false;
        }
        if (Audio != null) Audio.EventMusic = 66;

        // the lure subject strapped to the chair, twitching
        _lure.State = 6;
        if (_lure.State2 == 0) { _lure.Animate(17, 19, 0.01f, false); if (_lure.Frame >= 19) _lure.State2 = 1; }
        else { _lure.Animate(19, 17, -0.01f, false); if (_lure.Frame <= 17) _lure.State2 = 0; }
        _lure.PlaceAt(o5 + new Vector3(0, 0.1f, 0));
        _lure.Yaw = r.Angle + 180;

        var magnets = Facility.LeverByObj.GetValueOrDefault((r, 1));
        var transmission = Facility.LeverByObj.GetValueOrDefault((r, 3));
        float before = e.State2;
        if (magnets != null)
        {
            // the magnet lever only moves while the chamber is settled at either end
            float cy = _chamber != null ? _chamber.GlobalPosition.Y / K : _chamberY;
            magnets.Locked = cy < -990 * RS && cy > -1275 * RS; // locked while the chamber moves
            e.State2 = magnets.On ? 1 : 0;
        }
        if (e.State2 != before) Sfx.Play2D(this, e.State2 == 0 ? "SFX\\Room\\106Chamber\\MagnetDown.ogg" : "SFX\\Room\\106Chamber\\MagnetUp.ogg");

        if (e.State3 > 3200 || e.State3 < 2500 || e.State != 1) _soundTransmission = transmission?.On ?? false;
        if (!_soundTransmission)
        {
            if (_106Voice != null && IsInstanceValid(_106Voice)) _106Voice.Stop();
            if (_106Static != null && IsInstanceValid(_106Static)) _106Static.Stop();
        }

        var s106 = Scp106;
        if (e.State == 0)
        {
            if (_soundTransmission && Rand(100) == 1 && !VoicePlaying(_106Voice))
                _106Voice = LureSay($"SFX\\Character\\LureSubject\\Idle{Rand(1, 6)}.ogg");
            if (_soundTransmission && _femurButton != null && ButtonPressed(_femurButton))
            {
                e.State = 1; // the femur breaker
                if (_106Voice != null && IsInstanceValid(_106Voice)) _106Voice.Stop();
                _106Voice = LureSay("SFX\\Room\\106Chamber\\FemurBreaker.ogg");
            }
        }
        else if (e.State == 1)
        {
            if (_soundTransmission && e.State3 < 2000 && !VoicePlaying(_106Voice))
                _106Voice = LureSay("SFX\\Character\\LureSubject\\Sniffling.ogg");
            if (e.State3 >= 2500 && s106 != null)
            {
                var o6 = _chamber != null ? B(_chamber.GlobalPosition) : Obj(e, 6);
                void BreakOut()
                {
                    s106.Idle = false; s106.Visible = true;
                    s106.B = o6;
                    WorldState.Contained106 = false;
                    s106.State = -11;
                    e.State = 2;
                }
                if (e.State2 == 1 && e.State3 - 1 < 2500) { BreakOut(); _mouseWasDown = mouseDown; return false; }
                if (Audio != null) Audio.EventMusic = 10;
                // SCP-106 rises in the chamber to feed on the lure subject
                s106.B = new Vector3(o5.X, (700 + 108 * (Mathf.Min(e.State3 - 2500, 800) / 320f)) * RS, o5.Z);
                s106.Yaw = r.Angle + 180 + 180;
                s106.State = -11;
                s106.AnimateExt(206, 250, 0.1f);
                s106.Idle = true; s106.Visible = true;
                if (e.State3 - 1 < 2500)
                {
                    if (_106Voice != null && IsInstanceValid(_106Voice)) _106Voice.Stop();
                    _106Voice = LureSay("SFX\\Character\\LureSubject\\106Bait.ogg");
                    // SCP-106's corrosion fading in on the chamber's ceiling
                    var c5 = Obj(e, 5);
                    Decals.Spawn(this, 0, new Vector3(c5.X, 936 * RS, c5.Z), 90, 0, Rnd(0, 360), 0.1f)?.Grow(0.003f, 1, 90000).Fade(0.01f, 0.005f);
                }
                else if (e.State3 > 3200)
                {
                    if (e.State2 == 1) WorldState.Contained106 = true; // magnets back on: trapped
                    else { BreakOut(); _mouseWasDown = mouseDown; return false; }
                }
            }
        }

        // the chamber rides the magnets
        if (_chamber != null)
        {
            var cb = B(_chamber.GlobalPosition);
            float ms = Time.GetTicksMsec();
            float target = e.State2 == 1 ? -980 * RS + Mathf.Sin(Mathf.DegToRad(ms * 0.04f)) * 0.07f : -1280 * RS;
            _chamber.GlobalPosition = Units.FromBlitz(cb.X, Units.CurveValue(target, cb.Y, 200), cb.Z);
        }
        _mouseWasDown = mouseDown;
        return false;
    }
}
