using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

// What the Heavy Containment event rooms ask of their SCPs: the real one is moved and posed by its room (EvXxx) while the event runs,
// and goes back to its own ways at EvEnd.

public sealed partial class Scp017
{
    bool _ev;
    public bool EvOut => _out && _engulf < 0;
    public Vector3 EvBody => _shadow.GlobalPosition + Vector3.Down;
    /// <summary>It's in a wall, as a shadow the room draws: the middle of it.</summary>
    public void EvAt(Vector3 at) { _ev = true; _shadow.GlobalPosition = at; _shadow.Visible = false; }
    /// <summary>It has the player's shadow: the rest is what it always does.</summary>
    public void EvTake() { if (!_ev) return; _ev = false; _shadow.Visible = true; _roam = true; _g = Player.GlobalPosition + Vector3.Up; _engulf = 0; }
    public void EvEnd(Vector3 to) { if (!_ev) return; _ev = false; _shadow.Visible = true; _roam = true; _g = _stuckAt = to + Vector3.Up; _walk.Path.Clear(); _drift = null; _astray = 70 * 25; _slip = 0; }
}

public sealed partial class Scp023
{
    bool _ev; Vector3 _evHome; float _evSnarl;
    public bool EvOut => _loose;
    public Vector3 EvBody => _dog.GlobalPosition;
    /// <summary>How fast it walks (0 stands), and whom its head comes round to.</summary>
    public float EvPace = 1; public Vector3? EvLook; public float EvSnarl;
    public float EvWent => _travel;
    public bool EvThere => _travel >= _len;
    /// <summary>In a straight line from there to there, whatever is in between.</summary>
    public void EvWalk(Vector3 from, Vector3 to)
    {
        if (!_ev) { _ev = true; _evHome = _dog.GlobalPosition; }
        _from = from; _to = to; _len = new Vector2(to.X - from.X, to.Z - from.Z).Length(); _travel = 0; _lie = 0; _headYaw = 0; _dog.GlobalPosition = _lastScorch = _lastWallProbe = from; EvPace = 1; EvLook = null; EvSnarl = 0;
        var d = to - from; _dog.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
    }
    float EvRoam(float ft)
    {
        float want = 0; if (EvLook is { } at) { var to = at - _dog.GlobalPosition; want = Mathf.Clamp(Mathf.Wrap(Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z)) - Mathf.RadToDeg(_dog.GlobalRotation.Y) + 180, 0, 360) - 180, -88, 88); }
        _headYaw += Mathf.Clamp(want - _headYaw, -1.1f * ft, 1.1f * ft) * 0.9f;
        float step = Mathf.Min(1.15f / 70f * ft * EvPace, _len - _travel); _travel += step; if (step <= 0) return 0; var pos = _from.Lerp(_to, _travel / _len); _dog.GlobalPosition = pos; Burn(pos); return step;
    }
    /// <summary>Over the walk: the head sinks between the shoulders and the jaw comes open as it looks at you.</summary>
    void EvPose(float ft)
    {
        _evSnarl = Mathf.MoveToward(_evSnarl, EvSnarl, ft / 70f * 1.3f); float s = _evSnarl * _evSnarl * (3 - 2 * _evSnarl); if (s <= 0) return; float tr = Mathf.Sin(Time.GetTicksMsec() * 0.045f) * 0.006f * s;
        _head.Position += new Vector3(tr, -0.16f * s, 0.05f * s); _head.Rotation += new Vector3(0.1f * s, 0, tr * 3); _jaw.RotationDegrees += new Vector3(17 * s, 0, 0); _body.Rotation += new Vector3(-0.07f * s, 0, 0); _tail.Rotation += new Vector3(-0.25f * s, 0, 0); _glow.LightEnergy += 1.4f * s;
    }
    public void EvEnd() { if (!_ev) return; _ev = false; _evSnarl = EvSnarl = 0; EvLook = null; _dog.GlobalPosition = _evHome; _travel = _len; _moving = false; _lie = 1; _restT = 70 * Rnd(40, 90); }
}

public sealed partial class Scp058
{
    bool _ev; Vector3 _evAt; float _evYaw, _evRoll, _evSpeed, _evLook; readonly float[] _evWhip = new float[2]; float _evSting;
    public bool EvOut => _state == State.Hunting && _burnDoors?.Target == null;
    public Vector3 EvBody => Foot;
    public static string EvWord(int i) => Monologue[i % Monologue.Length];
    /// <summary>Where it is, which way it faces and which way up (roll: pi on a ceiling), how fast its legs go (metres a second).</summary>
    public void EvAt(Vector3 at, float yaw, float roll, float speed) { _ev = true; _ceiling = false; _evAt = at; _evYaw = yaw; _evRoll = roll; _evSpeed = speed; _groundY = at.Y; _beast.Visible = true; }
    /// <summary>Its whips: 0 hanging, 1 folded back along its sides, -1 thrown out in front at the height of a head. The tail: 1 over its head.</summary>
    public void EvWhips(float a, float b, float sting = 0) { _evWhip[0] = a; _evWhip[1] = b; _evSting = sting; }
    public void EvHide() => _beast.Visible = false;
    void EvTick(float ft)
    {
        _whipT = 0; _stingT = 0; _beast.GlobalPosition = _evAt; _beast.Rotation = new Vector3(0, _evYaw, _evRoll); Pose(_evSpeed / 70 * ft, ft);
        // running, the legs reach out and gather; standing, it shifts from one to another
        float run = Mathf.Min(1, _evSpeed / 3), tt = _t * 0.05f; for (int i = 0; i < 4; i++) _legs[i].Rotation = new Vector3(Mathf.Sin(_gait * 0.62f + i * 1.6f) * 0.62f * run + Mathf.Sin(tt + i * 1.9f) * 0.09f * (1 - run), 0, (i % 2 == 0 ? -1 : 1) * (0.12f + 0.1f * Mathf.Sin(tt * 0.8f + i)));
        for (int i = 0; i < 2; i++) { float w = _evWhip[i]; float s = i == 0 ? 1 : -1, back = Mathf.Max(0, w), on = Mathf.Max(0, -w), low = -Mathf.Cos(_evRoll); _whips[i].Rotation += new Vector3(low * 0.55f * on + 0.12f * back, s * (2.1f * back + (on > 0 ? (on - 0.7f) * 1.5f : 0)), 0); }
        _stinger.Rotation += new Vector3(-0.75f * _evSting, 0, 0);
    }
    public void EvEnd(Vector3 to) { if (!_ev) return; _ev = false; _beast.Visible = true; _ceiling = false; _beast.GlobalPosition = _goal = _anchor = to; _groundY = to.Y; _beast.Rotation = new Vector3(0, _evYaw, 0); _prey = null; _givenUp = 70 * 25; _still = 0; _walk.Path.Clear(); _whipT = _stingT = 70 * 2; }
}

public sealed partial class Scp019
{
    sealed partial class Critter { public bool Held; }
    readonly List<Critter> _ev = new();
    IEnumerable<Critter> Loose019 => _critters.Where(c => GodotObject.IsInstanceValid(c) && !c.Dead && c.Out);
    public bool EvOut => Loose019.Any();
    public Vector3 EvBody => Loose019.FirstOrDefault()?.G ?? Vector3.Zero;
    /// <summary>Test: some of them out in the corridor by its door.</summary>
    public void EvLetOut() { for (int i = 0; i < 4; i++) { Spawn(); var c = _critters[^1]; c.Out = true; c.G = W(new Vector3(-1.2f + 0.8f * i, 0, -1.2f)); } }
    /// <summary>That many of them for the room: the ones that are loose, and as many more as it takes (there are always more). The last few are the
    /// kind that are hardly there. They wait, held, out of sight.</summary>
    public int EvPack(int n, int ghosts)
    {
        _ev.Clear(); _ev.AddRange(Loose019.Take(n)); while (_ev.Count < n) { Spawn(); _ev.Add(_critters[^1]); }
        for (int i = 0; i < n; i++) { var c = _ev[i]; c.Out = c.Held = true; c.Hp = 1; c.Life = 70 * 200; c.Ghost = i >= n - ghosts; c.Visible = false; c.Vel = Vector3.Zero; c.Walk.Path.Clear(); c.Walk.NoWay = false; c.Astray = 0; c.BiteCd = 70; } return n;
    }
    /// <summary>One of them, carried: where it is, which way it faces, how fast its legs go.</summary>
    public void EvPut(int i, Vector3 at, Vector3 rot, float speed, bool solid = true) { if (!Good(i)) return; var c = _ev[i]; uint ly = solid ? 8u : 0u; if (c.CollisionLayer != ly) c.CollisionLayer = ly; c.Visible = true; c.G = c.GlobalPosition = at; c.GlobalRotation = rot; c.Life += 1; Animate(c, speed, 1); }
    public void EvFree(int i) { if (Good(i)) _ev[i].Held = false; }
    bool Good(int i) => i < _ev.Count && GodotObject.IsInstanceValid(_ev[i]) && !_ev[i].Dead;
    public bool EvAlive(int i) => Good(i);
    public Vector3? EvSeen(int i) => Good(i) && _ev[i].Visible ? _ev[i].G : null;
    /// <summary>It bites the player, if it's had time to since the last.</summary>
    public bool EvBite(int i, float ft) { if (!Good(i) || (_ev[i].BiteCd -= ft) > 0) return false; Bite(_ev[i], new AnnexWorld.Prey(Player.GlobalPosition, null)); return true; }
    public bool EvGhost(int i) => Good(i) && _ev[i].Ghost;
    public int EvKill(Func<Vector3, bool> where) { int k = 0; for (int i = 0; i < _ev.Count; i++) if (Good(i) && _ev[i].Visible && where(_ev[i].G)) { Kill(_ev[i], "steam"); k++; } return k; }
    public void EvEnd() { foreach (var c in _ev) if (GodotObject.IsInstanceValid(c)) { if (c.Held && !c.Dead) { c.Dead = true; c.CollisionLayer = 0; c.QueueFree(); } c.Held = false; if (!c.Dead) c.CollisionLayer = 8; c.Visible = true; } _ev.Clear(); }
}

public sealed partial class Scp060
{
    bool _ev; float _evYaw, _evSpeed, _evBorn = 1, _evGrip, _evBack; Vector3 _evAt;
    public bool EvOut => _state == State.Loose && _melting == null && !_leaping;
    public Vector3 EvBody => _skel.GlobalPosition;
    public Node3D EvSkeleton => _skel;
    public bool EvGripping => _state == State.Strangling;
    /// <summary>Where it is and how it moves (metres a second); born: 0 folded up on the floor .. 1 on its feet; grip: hands out for you; back: bent back, howling.</summary>
    public void EvAt(Vector3 at, float yaw, float speed, float born = 1, float grip = 0, float back = 0) { _ev = true; _evAt = at; _evYaw = yaw; _evSpeed = speed; _evBorn = born; _evGrip = grip; _evBack = back; _skel.Visible = true; _flames.Emitting = born > 0.12f; _flames.Color = new Color(1, 0.4f, 0.22f); }
    public void EvHide() { _ev = true; _skel.Visible = false; _flames.Emitting = false; }
    /// <summary>Test: its log set alight.</summary>
    public void EvLetOut() => Ignite("test");
    void EvTick(float ft)
    {
        _stateT += ft; if (!_skel.Visible) return; _skel.GlobalPosition = _evAt; _skel.Rotation = new Vector3(0, _evYaw, 0); Pose(_evSpeed / 70 * ft, ft); float f = 1 - _evBorn, s = _stateT / 70;
        if (_evGrip > 0) { float g = _evGrip; _armL.Rotation = _armL.Rotation.Lerp(new Vector3(1.45f + 0.06f * Mathf.Sin(s * 11), 0, -0.12f), g); _armR.Rotation = _armR.Rotation.Lerp(new Vector3(1.45f + 0.06f * Mathf.Sin(s * 13), 0, 0.12f), g); _elbowL.Rotation = _elbowL.Rotation.Lerp(new Vector3(0.3f, 0, 0), g); _elbowR.Rotation = _elbowR.Rotation.Lerp(new Vector3(0.3f, 0, 0), g); }
        if (_evBack > 0) { float b = _evBack, tr = 0.05f * Mathf.Sin(s * 38) * b; _spine.Rotation += new Vector3(0.75f * b, tr, 0); _head.Rotation += new Vector3(0.55f * b, 0, tr); _armL.Rotation += new Vector3(-0.8f * b, 0, -0.7f * b); _armR.Rotation += new Vector3(-0.8f * b, 0, 0.7f * b); }
        if (f <= 0) return;
        // folded: down on its knees with its skull on the floor; and up out of it, the back last
        float legs = Mathf.Clamp(f * 1.5f, 0, 1), back2 = Mathf.Clamp(f * 1.15f, 0, 1), down = 0.62f * legs; _hips.Position += Vector3.Down * down; _legL.Position += Vector3.Down * down; _legR.Position += Vector3.Down * down; _hips.Rotation += new Vector3(-0.75f * back2, 0, 0); _spine.Rotation += new Vector3(-0.95f * back2, 0, 0.12f * Mathf.Sin(s * 7) * f); _head.Rotation += new Vector3(-0.5f * back2, 0, 0.2f * Mathf.Sin(s * 5) * f);
        _legL.Rotation += new Vector3(1.25f * legs, 0, 0); _legR.Rotation += new Vector3(0.95f * legs, 0, 0); _kneeL.Rotation += new Vector3(-1.75f * legs, 0, 0); _kneeR.Rotation += new Vector3(-1.9f * legs, 0, 0); _armL.Rotation += new Vector3(0.7f * f, 0, -0.35f * f); _armR.Rotation += new Vector3(0.9f * f, 0, 0.35f * f);
    }
    /// <summary>It has reached the player: the rest is what it always does.</summary>
    public void EvGrab() { if (!_ev) return; _ev = false; _state = State.Strangling; _stateT = 0; _victim = null; _yellT = 0; Say("Burning bone fingers close round your throat.", 3); Sfx.Play2D(Player, "SFX\\SCP\\294\\burn.ogg", 1f); }
    /// <summary>Water has reached it.</summary>
    public void EvDrown(string msg) { if (!_ev) return; _ev = false; _playerHelped = true; Dust(msg); }
    public void EvEnd(Vector3 to) { _flames.Color = Colors.White; if (!_ev) return; _ev = false; if (_state != State.Loose) return; _skel.Visible = _flames.Emitting = true; _skel.GlobalPosition = _lastTrail = to; _prey = null; _walk.Path.Clear(); _slow = 70 * 6; }
}

public sealed partial class Scp121
{
    bool _ev; float _evSpeed, _evSize = -1, _evBits = 1, _evHead;
    public bool EvOut => _awake && !_dead && _charge < 0;
    public Vector3 EvBody => _p;
    public bool EvHostile => Hostile;
    /// <summary>Test: how it feels about people.</summary>
    public void EvMood(float m) => _mood = m;
    public float EvFull => Mathf.Max(0.62f, Size);
    /// <summary>Where it is, which way it looks, how fast it goes; size and how many of its pieces are on it yet (0..1); the head down (1) or up (-1).</summary>
    public void EvAt(Vector3 at, float yaw, float speed, float size, float bits = 1, float head = 0) { _ev = true; _p = at; _yaw = yaw; _evSpeed = speed; _evSize = size; _evBits = bits; _evHead = head; _beast.Visible = true; }
    public void EvHide() { _ev = true; _beast.Visible = false; _body.CollisionLayer = 0; }
    public void EvHurt() => _hurtT = 0.35f;
    void EvTick(float ft)
    {
        if (_shield.CollisionLayer != 0) _shield.CollisionLayer = 0; _body.CollisionLayer = _beast.Visible && _evBits >= 1 ? 8u : 0u; if (!_beast.Visible) return; for (int i = 0; i < _bits.Count; i++) { bool v = i < _evBits * _bits.Count + 0.01f; if (_bits[i].Visible != v) _bits[i].Visible = v; }
        Gait(_evSpeed / 70 * ft, ft); if (_evSpeed > 3) for (int i = 0; i < _legs.Count; i++) _legs[i].Rotation *= 1.35f; _head.Rotation += new Vector3(-0.5f * _evHead, 0, 0); Place(); if (_evSize > 0) _beast.Scale = Vector3.One * _evSize;
    }
    public void EvEnd(Vector3 to) { if (!_ev) return; _ev = false; _evSize = -1; if (_dead) return; _beast.Visible = true; _body.CollisionLayer = 8; _p = _goal = to; _food = null; _hitT = 4; _walk.Path.Clear(); Grow(0); Place(); }
}

public sealed partial class Scp075
{
    bool _ev;
    public bool EvOut => _st == St.Awake && _leap < 0 && _eating == null;
    public Vector3 EvBody => _g;
    public void EvLetOut() { if (_st == St.Boxed) Wake(); }
    /// <summary>Where it is, stood on what (up) and going which way; how fast; shut: how far drawn into its shell.</summary>
    public void EvAt(Vector3 at, Vector3 up, Vector3 fwd, float speed, float dt, float shut = 0)
    {
        _ev = true; _g = at; _moved = speed * dt; _leap = shut > 0.01f ? shut * 0.5f : -1; _snail.Visible = true; var z = -(fwd - up * fwd.Dot(up)); if (z.LengthSquared() < 1e-6f) z = up.Cross(Vector3.Right); z = z.Normalized(); _snail.GlobalTransform = new Transform3D(new Basis(up.Cross(z).Normalized(), up, z), at);
    }
    public void EvHide() { _ev = true; _snail.Visible = false; _moved = 0; }
    public void EvHit() => HitPlayer();
    /// <summary>Buried in silica: dry, drawn in, and an item.</summary>
    public void EvDry(string msg) { _ev = false; _leap = -1; _st = St.Dormant; _snail.Visible = false; var b = ToBlitz(_g); _dormantItem = Facility.SpawnItem("SCP-075", "scp075", b.X, b.Y + 0.1f, b.Z); Say(msg, 6); if (Log) GD.Print("[075] dried out"); }
    public void EvEnd(Vector3 to) { if (!_ev) return; _ev = false; _leap = -1; _cool = 70 * 4; if (_st != St.Awake) return; _snail.Visible = true; _g = to; _snail.GlobalBasis = Basis.Identity; _snail.GlobalPosition = to; _walk = new(); }
}

public sealed partial class Scp088
{
    bool _ev; float _evSpeed, _evPose, _evYaw; Vector3 _evAt; Vector3? _evAim;
    public bool EvOut => _s == S.Roam && _spitT < 0;
    public Vector3 EvBody => _fig.GlobalPosition;
    public bool EvBusy => _spitT >= 0;
    /// <summary>Test: up out of his case and about.</summary>
    public void EvLetOut() { _breakerOn = false; _tripped = true; _temp = Wake + 1; if (_s == S.Dormant) WakeUp(); _s = S.Roam; _goal = _fig.GlobalPosition; }
    /// <summary>Where he is, which way he faces, how fast he's going; pose: 1 reared back, -1 head thrust out.</summary>
    public void EvAt(Vector3 at, float yaw, float speed, float pose = 0) { _ev = true; _evAt = at; _evYaw = yaw; _evSpeed = speed; _evPose = pose; _fig.Visible = true; _body.CollisionLayer = 8; }
    /// <summary>Both hands out to that (somebody's face), 0..1.</summary>
    public void EvHold(Vector3 at, float k) { _evHand = at; _evGrip = k; }
    Vector3 _evHand; float _evGrip;
    public void EvHide() { _ev = true; _fig.Visible = false; _evSpeed = 0; _evAt = _fig.GlobalPosition; _body.CollisionLayer = 0; }
    public void EvSpit(Vector3? at) { if (_spitT >= 0) return; _evAim = at; _spitAt = new AnnexWorld.Prey(at ?? Player.GlobalPosition, null); _spitT = 0; _spitGone = false; Sfx.Play3D(_fig, AnnexMesh.AssetPath("spitwind088.wav"), 14, 1f); }
    public void EvTouch(float dist, float ft) { _prey = new AnnexWorld.Prey(Player.GlobalPosition, null); Touch(dist, ft); }
    /// <summary>Whether he could hit the player with it from where he is.</summary>
    public bool EvSees => Wall(Mouth, Player.Camera.GlobalPosition + Vector3.Down * 0.25f) == null;
    /// <summary>What he made of somebody: the body that lies there gets up, and follows him.</summary>
    public ScpcbD.World.Npcs.NpcZombie? EvRaise(string look, string lie, Vector3 at, float floor) { if (ScpcbD.Game.Events.EventSystem.Current?.RaiseZombie(look, lie, at, floor) is not { } z) return null; z.Name = "SCP-088-1"; z.Passive = false; Lead(z); return z; }
    void EvTick(float ft, float dt)
    {
        if (!_fig.Visible) return; _fig.GlobalPosition = _evAt; if (_spitT >= 0) { SpitTick(ft); return; } _fig.GlobalRotation = new Vector3(0, _evYaw, 0); bool moving = _evSpeed > 0.02f;
        if (moving) { _frame += _evSpeed * dt / K * 60f; if (_frame < 936 || _frame > 1017) _frame = 936 + Mathf.PosMod(_frame - 936, 81); } else { _frame += 0.12f * ft; if (_frame < 778 || _frame > 926) _frame = 778; }
        _fig.SetFrame(_frame); _gait = Mathf.MoveToward(_gait, moving ? 1 : 0.6f, 0.05f * ft); Carriage(moving ? (_frame - 936) / 81f * Mathf.Tau : _clock * 0.02f, _gait, _evPose == 0 ? null : _evPose);
        if (_evGrip > 0.01f) foreach (var s in new[] { "l", "r" })
        {
            string u = "upper_arm_" + s, f = "forearm_" + s, h = "hand_" + s; Vector3 a = _fig.BoneWorld(u), b = _fig.BoneWorld(f), c = _fig.BoneWorld(h), side = (a - _fig.BoneWorld("chest")) with { Y = 0 }; var mid = (a + _evHand) / 2 + Vector3.Down * 0.12f + side.Normalized() * 0.1f;
            _fig.AimWorld(new[] { u }, new[] { f }, (b - a).Normalized().Lerp((mid - a).Normalized(), _evGrip)); b = _fig.BoneWorld(f); _fig.AimWorld(new[] { f }, new[] { h }, (c - b).Normalized().Lerp((_evHand + side.Normalized() * 0.07f - b).Normalized(), _evGrip));
        }
    }
    public void EvEnd(Vector3 to) { if (!_ev) return; _ev = false; _evAim = null; _spitT = -1; _fig.Visible = true; _body.CollisionLayer = 8; if (_s != S.Roam) return; _fig.GlobalPosition = _goal = to; _prey = null; _preyT = 70; _sprayT = 70 * 6; _touchT = 70 * 3; _walk.Path.Clear(); }
}
