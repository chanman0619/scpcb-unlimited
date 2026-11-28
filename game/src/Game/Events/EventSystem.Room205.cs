using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Game.Events;

/// <summary>
/// room205: SCP-205, "Shadow Lamps", watched on a big camera screen. Once the door is opened the
/// cycle plays: the woman sits, lies down, stands; one, two, three shadow figures appear and the
/// screen flickers between stages. Walking into the chamber breaks the cycle: the figures turn,
/// the light dies, and something beats the player to death in the dark.
/// </summary>
public partial class EventSystem
{
    readonly Prop?[] _205 = new Prop?[7]; // 3, 4, 5 demons, 6 the woman
    SecurityCam? _205Cam;

    void Build205(RoomInstance r)
    {
        if (!r.Objects.TryGetValue(0, out var o0)) return;
        string[] models = { "", "", "", "205_demon1", "205_demon2", "205_demon3", "205_woman" };
        for (int i = 3; i <= 6; i++)
        {
            _205[i] = MakeProp($"GFX\\npcs\\{models[i]}.b3d", new Vector3(o0.X, o0.Y, o0.Z), 0.05f, -90, r.Angle - 90);
            if (_205[i] != null) _205[i]!.Holder.Visible = false;
        }
        if (r.Objects.TryGetValue(2, out var cp) && r.Objects.TryGetValue(1, out var sp))
        {
            _205Cam = SecurityCam.Create(new Vector3(cp.X, cp.Y, cp.Z), r.Angle + 90, 0, 0);
            _205Cam.Player = Player;
            _205Cam.RenderInterval = 0;
            _205Cam.Close = () => PlayerRoom == r || Dist(r) < 6;
            AddChild(_205Cam);
            _205Cam.AddScreen(this, new Vector3(sp.X, sp.Y, sp.Z), r.Angle + 90, new Vector2(896, 896) * RS * K, 0, overlay: false, monitor: false, zoom: 1.5f);
        }
    }

    void Show205(params int[] which)
    {
        for (int i = 3; i <= 6; i++) if (_205[i] != null) _205[i]!.Holder.Visible = System.Array.IndexOf(which, i) >= 0;
    }

    void Anim205(int i, float start, float quit, float speed, bool loop = true) => _205[i]?.Animate2(start, quit, speed, loop);

    bool Room205(EventInstance e)
    {
        var r = e.Room;
        var screen = _205Cam?.ScreenHolder;
        if (PlayerRoom != r) { Show205(); return false; }
        if (e.State == 0)
        {
            Show205(6);
            _205[6]?.SetFrame(526);
            if (Facility.DoorFor(r.RoomDoors[1]) is { Open: true }) { e.State = 1; ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A205); }
            return false;
        }
        if (Audio != null) Audio.EventMusic = 16;
        if (e.State < 65)
        {
            if (new Vector2(PB.X - Obj(e, 0).X, PB.Z - Obj(e, 0).Z).Length() < 2.0f)
            {
                // inside the chamber: the cycle breaks
                Sfx.Play2D(this, "SFX\\SCP\\205\\Enter.ogg");
                e.State = Mathf.Max(e.State, 65);
                Show205(3, 4, 5);
                _205[3]?.SetFrame(492); _205[4]?.SetFrame(434); _205[5]?.SetFrame(434);
                if (Facility.DoorFor(r.RoomDoors[0]) is { } d0) d0.Open = false;
            }
            if (e.State > 7 && Rand(0, 300) == 1 && Facility.DoorFor(r.RoomDoors[0]) is { } d) d.Open = !d.Open;
            e.State2 += 1;
        }
        if (screen != null) screen.Visible = true;
        switch ((int)e.State)
        {
            case 1: Show205(6); Anim205(6, 526, 530, 0.2f); if (e.State2 > 20 * 70) e.State += 1; break; // sitting
            case 3: Show205(6); Anim205(6, 377, 525, 0.2f); if (e.State2 > 30 * 70) e.State += 1; break; // lying down
            case 5:
                Show205(6); Anim205(6, 228, 376, 0.2f); // standing
                if (e.State2 > 40 * 70) { e.State += 1; if (_205[6] != null) Sfx.Play3D(_205[6]!.Holder, "SFX\\SCP\\205\\Horror.ogg", 10, 0.3f); }
                break;
            case 7:
                Show205(6, 5); Anim205(5, 500, 648, 0.2f); // the first figure
                if (e.State2 > 60 * 70) { e.State += 1; if (_205[6] != null) Sfx.Play3D(_205[6]!.Holder, "SFX\\SCP\\205\\Horror.ogg", 10, 0.5f); }
                break;
            case 9:
                Show205(6, 5, 4); Anim205(4, 2, 200, 0.2f); Anim205(5, 4, 125, 0.2f); // the second
                if (e.State2 > 80 * 70) { e.State += 1; Sfx.Play2D(this, "SFX\\SCP\\205\\Horror.ogg"); }
                break;
            case 11:
                Show205(6, 5, 4, 3); Anim205(3, 2, 226, 0.2f); Anim205(4, 2, 200, 0.2f); Anim205(5, 4, 125, 0.2f); // the third
                if (e.State2 > 85 * 70) e.State += 1;
                break;
            case 13:
                Show205(6, 5, 4, 3);
                if (_205[6] is { Frame: not 227 } w) w.SetFrame(227);
                Anim205(3, 2, 491, 0.05f); Anim205(4, 197, 433, 0.05f); Anim205(5, 2, 433, 0.05f);
                break;
            case 66:
                Anim205(3, 492, 534, 0.1f, false); Anim205(4, 434, 466, 0.1f, false); Anim205(5, 434, 494, 0.1f, false);
                if (_205[3] is { Frame: > 533 })
                {
                    e.State = 67; e.State2 = 0; e.State3 = 0;
                    if (screen != null) screen.Visible = false;
                }
                break;
            case 67:
                // in the dark: blows from nowhere
                if (screen != null) screen.Visible = false;
                if (Rand(1, 150) == 1)
                {
                    Player.DeathMsg = "The SCP-205 cycle seems to have resumed its normal course after the anomalies observed during [REDACTED]. The body of subject D-9341 was discovered inside the chamber. "
                        + "The subject exhibits signs of blunt force trauma typical for personnel who have entered the chamber when the lights are off.";
                    Player.Injuries += Rnd(0.4f, 0.8f);
                    Sfx.Play2D(this, $"SFX\\Character\\D9341\\Damage{Rand(3, 4)}.ogg");
                    Player.CameraShake = 0.5f;
                    e.State2 = Rnd(-0.1f, 0.1f); e.State3 = Rnd(-0.1f, 0.1f);
                    if (Player.Injuries > 5.0f) Player.Kill(Player.DeathMsg);
                }
                Player.GlobalPosition += new Vector3(e.State2, 0, -e.State3) * K; // TranslateEntity Collider
                e.State2 = Units.CurveValue(e.State2, 0, 10);
                e.State3 = Units.CurveValue(e.State3, 0, 10);
                break;
            default:
                // between stages the screen flickers
                if (screen != null) screen.Visible = Rand(1, 3) != 1;
                e.State3 += 1;
                if (e.State3 > 50)
                {
                    if (screen != null) screen.Visible = true;
                    e.State += 1;
                    e.State3 = 0;
                }
                break;
        }
        return false;
    }
}
