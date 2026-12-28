using System.Linq;
using Godot;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// How people notice the player (user 2026-12-17: "make sure stealth works against all mtf, ntf, and other guard
/// factions. I ran against an mtf guard that when faced a corner he was able to see me right away"). Shared by the
/// facility's people (NpcHuman: guards of every unit, Omega-7, scientists, Class-D) and CB's Nine-Tailed Fox teams
/// (NpcMtf), which had no view cone at all and heard every footstep as a sighting.
///
/// Sight needs a clear line and the player in front: a 130-degree cone out to the full range (a little over half of it
/// crouching), peripheral vision to about 100 degrees each side only close by, and someone right against them is
/// felt. Hearing goes all the way round, by the player's noise: sprinting carries about 9 m, walking 5.5 m, crouch
/// walking 1.5 m, standing still nothing (through a wall, half). Someone who only hears turns to look. Once seen, the
/// player stays seen while in sight for a few seconds, wherever they go.
/// </summary>
public static class Stealth
{
    public enum Sense { None, Seen, Heard }

    public const float ConeCos = 0.42f, SideCos = -0.17f;

    /// <summary>How far the player's noise carries, in metres.</summary>
    public static float HearRadius(PlayerController p)
    {
        float v = p.PlayerSoundVolume;
        if (v < 0.3f) return 0;
        return p.Crouch ? v * 0.8f : v * 2.2f;
    }

    /// <summary>What someone at <paramref name="at"/> facing <paramref name="fwd"/> makes of the player.
    /// <paramref name="los"/>: a clear line from their eyes to the player's; <paramref name="range"/>: how far they
    /// see straight ahead (metres); <paramref name="alert"/>: they've had the player in sight in the last moments.</summary>
    public static Sense Check(Vector3 at, Vector3 fwd, PlayerController p, bool los, float range, bool alert)
    {
        if (p.Unhunted) return Sense.None;   // SCP-156: a body
        var to = p.GlobalPosition - at; to.Y = 0;
        float d = to.Length();
        fwd.Y = 0;
        float cos = d < 0.01f || fwd.LengthSquared() < 1e-6f ? 1 : fwd.Normalized().Dot(to / d);
        bool crouch = p.Crouch;
        if (los && d < range)
        {
            if (alert) return Sense.Seen;
            if (cos > ConeCos && d < (crouch ? range * 0.55f : range)) return Sense.Seen;
            if (cos > SideCos && d < (crouch ? 2.5f : 6f)) return Sense.Seen;
            if (d < (crouch ? 0.7f : 1.2f)) return Sense.Seen;
        }
        float hear = HearRadius(p) * (los ? 1 : 0.5f);
        return d < hear ? Sense.Heard : Sense.None;
    }

    public static readonly bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--stealthlog") >= 0;
}

/// <summary>--stealthtest: picks a standing guard and tries the player against him: behind him still, crouch walking
/// and walking, then in front of him; logs what he made of each (then quits).</summary>
public partial class StealthTest : Node
{
    public PlayerController Player = null!;
    int _t = -1, _stage;
    NpcHuman? _g;
    readonly (string name, float dist, bool behind, bool crouch, float noise, string expect)[] _stages =
    {
        ("behind 3 m, standing still", 3f, true, false, 0f, "unseen"),
        ("behind 3 m, crouch walking", 3f, true, true, 1.9f, "unseen"),
        ("beside 4 m, crouched still", 4f, false, true, 0f, "side"),
        ("behind 4 m, walking", 4f, true, false, 2.5f, "heard, turns, sees"),
        ("in front 12 m, standing", 12f, false, false, 0f, "seen"),
    };
    Vector3 _anchor, _fwd;

    /// <summary>Open floor round him (the test stands the player 3-12 m off in four directions).</summary>
    static bool ClearAround(NpcHuman h)
    {
        var f = h.Forward3(); var side = new Vector3(-f.Z, 0, f.X);
        foreach (var at in new[] { h.GlobalPosition - f * 3, h.GlobalPosition - f * 4, h.GlobalPosition - f * 5, h.GlobalPosition + f * 12, h.GlobalPosition + side * 4, h.GlobalPosition + side * 5 })
            if (!h.CanSee(at)) return false;
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (++_t < 600) return;   // the population settles
        if (_g == null)
        {
            foreach (var h in NpcHuman.All)
                if (IsInstanceValid(h) && !h.IsDead && h.Role == HumanRole.Guard && h.Autonomous && h.CurrSpeed < 0.004f && h.WatchState.StartsWith("Hold") && !h.Name.ToString().StartsWith("SCP") && ClearAround(h) && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 4000) { _g = h; break; }
            if (_g == null)
            {
                if (_t > 600 + 70 * 90) { GD.Print($"[stealthtest] no standing guard in open floor ({NpcHuman.All.Count(h => IsInstanceValid(h) && h.Role == HumanRole.Guard)} guards)"); GetTree().Quit(); }
                return;
            }
            _anchor = _g.GlobalPosition; _fwd = _g.Forward3();
            if (!ScpcbD.Core.CmdArgs.All.Contains("--stealthkos")) NpcHuman.PlayerDisguise = HumanRole.Scientist;   // seen or not, they leave the player be (no orders, no escort)
            GD.Print($"[stealthtest] guard {_g.DisplayName} at {_anchor}, facing {_fwd}");
            _t = 1000;
        }
        int st = (_t - 1000) / 210, sub = (_t - 1000) % 210;
        if (st >= _stages.Length) { GD.Print("[stealthtest] done"); GetTree().Quit(); return; }
        var s = _stages[st];
        if (sub == 0)
        {
            // a fresh look each time: the guard's earlier sighting forgotten, back where he stood
            _g!.ForgetPlayer(Mathf.RadToDeg(Mathf.Atan2(-_fwd.X, -_fwd.Z)));
            var side = new Vector3(-_fwd.Z, 0, _fwd.X);
            var at = s.name.StartsWith("beside") ? _anchor + side * s.dist : _anchor + _fwd * (s.behind ? -s.dist : s.dist);
            Player.Teleport(at, 0);
            Player.Crouch = s.crouch;
        }
        Player.PlayerSoundVolume = s.noise;
        if (sub % 30 == 5 && sub < 120) GD.Print($"[stealthtest]   t{sub}: {_g!.WatchState}, yaw {_g.Yaw:0}");
        if (sub == 200)
        {
            var to = Player.GlobalPosition - _g!.GlobalPosition; to.Y = 0;
            float off = Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(_g.Forward3().Dot(to.Normalized()), -1, 1)));
            GD.Print($"[stealthtest] {s.name}: {(_g.SeesPlayerNow ? "SEEN" : "unseen")}, guard now {off:0} deg off facing the player (expected: {s.expect}); line of sight {_g.CanSee(Player.GlobalPosition)}; doing {_g.WatchState}");
        }
    }
}
