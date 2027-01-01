using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

// What the second lot of Heavy Containment event rooms ask of their SCPs (see Hooks.cs).

public sealed partial class Scp149
{
    readonly HashSet<Swarm> _evHeld = new(); readonly List<Swarm> _evAll = new();
    public bool EvOut => _gas < 0 && _sw.Any(s => s.On);
    public Vector3 EvBody => _sw.FirstOrDefault(s => s.On)?.At ?? Vector3.Zero;
    /// <summary>One of its swarms (0 is one that's already loose, the others have just bred), carried by the room: where it is and how big (1 = a whole one).</summary>
    public bool EvAt(int i, Vector3 at, float size)
    {
        while (_evAll.Count <= i)
        {
            var s = _evAll.Count == 0 ? _sw.FirstOrDefault(x => x.On) : null; if (s == null) { s = _sw.FirstOrDefault(x => !x.On); if (s == null || !Hatch(at, "event")) return false; }
            _evAll.Add(s); _evHeld.Add(s); s.Shy = 0; s.Life = 420; s.Hp = 6;
        }
        var w = _evAll[i]; if (!w.On) return false; w.At = at; w.N.GlobalPosition = at; w.N.Visible = size > 0.02f; w.N.Scale = Vector3.One * Mathf.Max(0.02f, size); return true;
    }
    public void EvHide() { if (EvOut) EvAt(0, EvBody, 0); }
    /// <summary>Within reach of the player: it bites, as it always does.</summary>
    public void EvBite(int i, float dt) { if (i >= _evAll.Count || !_evAll[i].On) return; var s = _evAll[i]; s.Bite -= dt; if (s.Bite > 0) return; s.Bite = 2.6f; BiteAt(Player.GlobalPosition); }
    public void EvKill(int i) { if (i < _evAll.Count && _evAll[i].On) { _evAll[i].N.Scale = Vector3.One; Kill(_evAll[i], "zapper"); } }
    public void EvEnd(Vector3 to) { foreach (var s in _evAll) { s.N.Scale = Vector3.One; if (!s.On) continue; s.At = to + Vector3.Up * 1.3f; s.N.GlobalPosition = s.At; s.N.Visible = true; s.Wander = s.At; s.Shy = 5; } _evAll.Clear(); _evHeld.Clear(); }
}

public sealed partial class Scp153
{
    int _evBase = -1; int EvOwn => _evBase >= 0 ? _evBase : _drains.Count;
    public bool EvOut => _placed && _maws.Any(m => m.At >= 0);
    public Vector3 EvBody => _maws.FirstOrDefault(m => m.At >= 0) is { } m ? _drains[m.At].at : Vector3.Zero;
    /// <summary>The room's own drains are among those they may lie under, till EvEnd.</summary>
    public void EvOpen(IReadOnlyList<Node3D> drains) { if (_evBase >= 0) return; _evBase = _drains.Count; foreach (var n in drains) _drains.Add((n.GlobalPosition, n)); }
    /// <summary>The i-th of them is under that drain of the room's now (-1: nowhere).</summary>
    public void EvMaw(int i, int drain)
    {
        if (_evBase < 0 || i >= _maws.Count) return; var m = _maws[i]; if (m.At >= 0) _drains[m.At].n.Visible = true; if (drain < 0) { m.At = -1; m.N.Visible = false; return; }
        m.At = _evBase + drain; m.Shut = 0; m.Move = 9999; m.Passed.Clear(); _drains[m.At].n.Visible = false; m.N.Visible = true; m.N.Scale = Vector3.One; m.N.GlobalPosition = _drains[m.At].at;
    }
    public int EvMaws => _maws.Count;
    /// <summary>Which of the room's drains the i-th is under, -1 for none; and it may be swallowing.</summary>
    public int EvUnder(int i) => _evBase >= 0 && _maws[i].At >= _evBase ? _maws[i].At - _evBase : -1;
    public bool EvFed(int i) => _maws[i].Shut > 0;
    /// <summary>It has the player by the foot.</summary>
    public bool EvHas => _grab >= 0;
    public void EvGape(int i, float k) { if (EvUnder(i) >= 0) _maws[i].N.Scale = new Vector3(1 + 0.75f * k, 1 + 0.5f * k, 1 + 0.75f * k); }
    public void EvGulp(Vector3 at) => Gulp(at);
    public void EvEnd()
    {
        if (_evBase < 0) return; var ours = _maws.Where(m => m.At >= _evBase).ToList(); foreach (var m in ours) { _drains[m.At].n.Visible = true; m.At = -1; m.N.Visible = false; m.N.Scale = Vector3.One; m.Shut = 0; }
        _drains.RemoveRange(_evBase, _drains.Count - _evBase); _evBase = -1; if (_grab >= 0) _grab = -1; foreach (var m in ours) Into(m);
    }
}

public sealed partial class Scp165
{
    bool _ev, _evBites; float _evSize = 1;
    public bool EvOut => _st == St.Loose && !Held;
    public Vector3 EvBody => _at;
    /// <summary>Where it is, how much of it there is yet (0..1), and whether it's feeding on what it's over.</summary>
    public void EvAt(Vector3 at, float size, bool feeds) { _ev = true; _at = at; _evSize = Mathf.Max(0.02f, size); _evBites = feeds; _n.Visible = size > 0.03f; }
    /// <summary>It's after the player (it takes no notice of anybody who keeps still, unless it was).</summary>
    public void EvAfter(bool yes) => _whom = yes ? "player" : "";
    public static float EvHears(ScpcbD.Player.PlayerController p) => Hears(p);
    public float EvWide => 0.55f + 0.65f * _mass;
    public void EvEnd(Vector3 to) { if (!_ev) return; _ev = false; _evSize = 1; _whom = ""; if (_st == St.Glass) return; _n.Visible = true; _at = _goal = to; _think = 6; _rest = 4; _w.Path.Clear(); }
}

public sealed partial class Scp140
{
    public override void JoinerTick(float dt) { base.JoinerTick(dt); foreach (var m in _men) m.Joined(dt, dt * 70); }
    public string EvMen(Func<Vector3, Vector3> f) => string.Join(" ", _men.Take(3).Select(m => m.Out ? $"{f(m.N.GlobalPosition):0.0}{(m.Held ? "h" : "")}{(m.N.Visible ? "" : "-")}" : "none"));
    public string EvGrip => string.Join(" ", _men.Take(3).Select(m => $"{m.Off * 100:0}"));
    public bool EvOut => _men.Any(m => m.Out && !m.Down && !m.Held);
    public Vector3 EvBody => _men.FirstOrDefault(m => m.Out && !m.Down)?.N.GlobalPosition ?? Vector3.Zero;
    /// <summary>The first so many of its warriors are the room's: the ones who are about, and more of them (there are always more masks).</summary>
    public void EvTake(int n) { for (int i = 0; i < n; i++) { var m = _men[i]; m.EvHome = m.Out && !m.Down ? m.N.GlobalPosition : null; if (!m.Out || m.Down) m.Rise(W(new Vector3(0, -8, 8))); m.Held = true; m.N.Visible = false; } }
    /// <summary>One of them is after somebody: none is taken out from under their eyes, or from behind their back.</summary>
    public bool EvNear(Func<Vector3, bool> watched) => _men.Take(3).Any(m => m.Out && !m.Held && (watched(m.N.GlobalPosition) || ScpcbD.Player.Players.All.Any(p => p.GlobalPosition.DistanceTo(m.N.GlobalPosition) < 16)));
    /// <summary>Where one stands and how it goes; swing 0..1 of a spear thrust (-1 none); flat: 0 a drawing on the wall .. 1 a man; ink: how black he is yet; tall: 1, less as he runs down into it.</summary>
    public void EvPut(int i, Vector3 at, float yaw, float speed, float swing, float flat, float ink, float tall = 1) => _men[i].EvPut(at, yaw, speed, swing, flat, ink, tall);
    public bool EvHeld(int i) => _men[i].Held; public bool EvAlive(int i) => _men[i].Out && !_men[i].Down;
    /// <summary>He's a man now, and does what they do.</summary>
    public void EvFree(int i) => _men[i].EvLoose(null);
    /// <summary>Washed off: he's gone, and it takes the book a while to write another.</summary>
    public void EvGone(int i) { _men[i].EvLoose(null); _men[i].EvVanish(); _spawn = Mathf.Max(_spawn, 90); }
    public Vector3 EvAt(int i) => _men[i].N.GlobalPosition;
    /// <summary>Its part is over: whoever has stepped off the wall goes on from where he stands; whoever was still only drawn is back where he was before, or nowhere.</summary>
    public void EvEnd(Func<int, bool> stepped) { for (int i = 0; i < _men.Count; i++) { var m = _men[i]; if (!m.Held) continue; if (stepped(i)) m.EvLoose(null); else if (m.EvHome is { } h) m.EvLoose(h); else { m.EvLoose(null); m.EvVanish(); _spawn = Mathf.Max(_spawn, 45); } } }
    sealed partial class Warrior
    {
        public bool Held; internal Vector3? EvHome; float _evSp, _evSwing = -1; ShaderMaterial? _ink; static Shader? _inkSh; float _evInk;
        const string InkCode = "shader_type spatial; render_mode unshaded, shadows_disabled; uniform float k = 0.0; void fragment(){ ALBEDO = vec3(0.012, 0.011, 0.014); ALPHA = k; }";
        public void EvPut(Vector3 at, float yaw, float speed, float swing, float flat, float ink, float tall)
        {
            N.Visible = true; N.GlobalPosition = at; _yaw = yaw; N.GlobalRotation = new Vector3(0, yaw, 0); N.Scale = new Vector3(1 + 0.35f * (1 - tall), Mathf.Max(0.02f, tall), Mathf.Max(0.012f, flat)); _evSp = speed; _evSwing = swing;
            if (_ink == null) { _ink = new ShaderMaterial { Shader = _inkSh ??= new Shader { Code = InkCode } }; } if (ink != _evInk) { foreach (var g in N.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>()) g.MaterialOverlay = ink > 0.004f ? _ink : null; _evInk = ink; } _ink.SetShaderParameter("k", ink); _body.CollisionLayer = flat > 0.95f && tall > 0.95f ? 8u : 0u;
        }
        public void EvShow(float dt, float ft)
        {
            if (!N.Visible) return; bool go = _evSp > 0.15f;
            var (a, b, k) = _evSp > 1.7f ? (301f, 319f, 0.32f) : go ? (236f, 260f, 0.62f) : (210f, 235f, 0.12f); if (_fr < a || _fr > b) _fr = a; _fr += k * ft; if (_fr > b) _fr = a; _fig.SetFrame(_fr); Spear(_evSwing < 0 ? -1 : _evSwing * 0.8f, _evSwing >= 0 || _evInk < 0.05f && M.A.Player.GlobalPosition.DistanceTo(N.GlobalPosition) < 4.5f, _evSp, dt); var hb = _fig.BoneWorld("head"); if (hb != Vector3.Zero) _mask.GlobalPosition = hb + N.GlobalBasis * new Vector3(0, 0.105f, -0.105f);
        }
        float _lvl; public float Off;   // (Off: the worse hand's distance from the shaft, for the tests)
        /// <summary>The spear, upright in the right hand; levelled in both for somebody near, and thrust (sw: seconds into it, -1 none). Then the hands to it.</summary>
        void Spear(float sw, bool level, float speed, float dt)
        {
            _lvl = _boss ? 0 : Mathf.MoveToward(_lvl, level ? 1 : 0, dt * 4.5f); float e = Mathf.SmoothStep(0, 1, _lvl), z = _boss ? 1.12f : 1, tilt = speed > 1.7f ? -0.32f : speed > 0.15f ? -0.1f : 0, walk = speed > 0.15f ? 0.05f + 0.015f * Mathf.Sin(_fr * 0.52f) : 0;
            float th = sw < 0 ? 0 : sw < 0.3f ? -0.3f * Mathf.SmoothStep(0, 0.3f, sw) : sw < 0.42f ? Mathf.Lerp(-0.3f, 1, (sw - 0.3f) / 0.12f) : 1 - Mathf.SmoothStep(0.46f, 0.8f, sw);
            var qc = new Quaternion(Vector3.Right, tilt); var ql = new Quaternion(Vector3.Up, 0.14f) * new Quaternion(Vector3.Right, -1.5f);
            // where the right hand is, and how far up the shaft that is
            var ch = N.ToLocal(_fig.BoneWorld("spine2")) with { Y = 0 }; var hc = ch + new Vector3(0.34f, 1.14f, -0.22f) * z; var hl = ch + new Vector3(0.21f, 1.17f, 0.14f - 0.4f * th); var q = qc.Slerp(ql, e); float s = Mathf.Lerp(1.1f * z - walk, 0.62f, e);
            _gear.Basis = new Basis(q); _gear.Position = hc.Lerp(hl, e) - q * Vector3.Up * s; Grasp(true);
        }
        /// <summary>The body behind it and the hands to it, wherever the shaft is (a joined player's machine is only told that). This model's bones are named the
        /// wrong way round: "l" is its right.</summary>
        void Grasp(bool turn)
        {
            var u = _gear.Basis.Y.Normalized(); float e = Mathf.SmoothStep(0.93f, 0.2f, u.Y), z = _boss ? 1.12f : 1; if (turn) { _fig.Turn("spine1", -0.6f * e); _fig.Turn("neck", 0.6f * e); }
            // what he wears goes with him: it stood where he'd have been standing
            var hip = N.ToLocal(_fig.BoneWorld("pelvis")); var up = (N.ToLocal(_fig.BoneWorld("spine2")) - hip).Normalized(); var rq = new Quaternion(new Vector3(0, 0.9995f, -0.033f).Normalized(), up) * new Quaternion(Vector3.Up, -0.4f * e); if (turn) { var rb = new Basis(rq) * Basis.FromScale(new Vector3(1.12f, 1.2f, 1.18f) * z); _robe.Basis = rb; _robe.Position = hip - rb * new Vector3(0, 0.965f, -0.007f); }
            var ax = _gear.GlobalBasis.Y.Normalized(); Vector3 On(float s) => _gear.ToGlobal(new Vector3(0, s, 0));
            Off = _fig.Grip("l", On(Mathf.Lerp((1.14f * z - _gear.Position.Y) / Mathf.Max(0.5f, u.Y), 0.62f, e)), ax, 1); if (e <= 0.01f) return;
            // the left slides along it: as far forward as the arm is long
            var sh = _fig.BoneWorld("r_upperarm"); float l = 1.1f; while (l > 0.76f && On(l).DistanceTo(sh) > 0.57f) l -= 0.02f; float o = _fig.Grip("r", On(l), ax, e); if (e > 0.99f) Off = Mathf.Max(Off, o);
        }
        Vector3 _jAt; float _jSp;
        /// <summary>On a joined player's machine: it's put where it is, and nobody there moves its legs or its hands.</summary>
        public void Joined(float dt, float ft)
        {
            if (!N.IsVisibleInTree()) return; var at = N.GlobalPosition; float v = at.DistanceTo(_jAt) / Mathf.Max(dt, 1e-4f); _jAt = at; if (v < 12) _jSp = Mathf.Lerp(_jSp, v, Mathf.Min(1, dt * 5)); if (N.Rotation.X < -0.1f) { Grasp(false); return; }
            var (a, b, k) = _jSp > 1.7f ? (301f, 319f, 0.32f) : _jSp > 0.15f ? (236f, 260f, 0.62f) : (210f, 235f, 0.12f); if (_fr < a || _fr > b) _fr = a; _fr += k * ft; if (_fr > b) _fr = a; _fig.SetFrame(_fr); Grasp(true);
        }
        public void EvLoose(Vector3? to) { if (!Held) return; var at = to ?? N.GlobalPosition; EvPut(at, _yaw, 0, -1, 1, 0, 1); Held = false; _goal = at; _cd = 1.2f; _swing = -1; _lost = 0; _body.CollisionLayer = 8; }
        public void EvVanish() { Out = false; N.Visible = false; N.GlobalPosition = M.W(new Vector3(0, -8, 8)); }
        public void EvStab(Vector3 at) => Stab(new AnnexWorld.Prey(M.A.Player.GlobalPosition, null), at);
    }
    public void EvStab(int i) => _men[i].EvStab(_men[i].N.GlobalPosition);
}

public sealed partial class Scp150
{
    bool _evHid;
    public bool EvOut => _out && _lice.Any(l => l.On);
    public Vector3 EvBody => _lice.FirstOrDefault(l => l.On)?.At ?? Vector3.Zero;
    /// <summary>They're in somebody, for now.</summary>
    public void EvHide() { _evHid = true; foreach (var l in _lice) l.N.Visible = false; }
    /// <summary>And out of him: all six, about that spot, and after whoever is nearest.</summary>
    public void EvSpill(Vector3 at) { _evHid = false; for (int i = 0; i < _lice.Count; i++) { var l = _lice[i]; l.On = l.N.Visible = true; float a = i * Mathf.Tau / _lice.Count; l.At = at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (0.12f + 0.05f * (i % 3)); l.N.GlobalPosition = l.At; } }
    public string EvWhere(Func<Vector3, Vector3> f) => string.Join(" ", _lice.Where(l => l.On).Select(l => $"{f(l.At):0.0}"));
    public int EvLeft => _evHid ? 6 : _lice.Count(l => l.On);
    public int EvBurn(Func<Vector3, bool> where) { int k = 0; foreach (var l in _lice) if (l.On && !_evHid && where(l.At)) { l.On = false; l.N.Visible = false; k++; } return k; }
    public void EvEnd(Vector3 to) { if (!_evHid) return; _evHid = false; for (int i = 0; i < 3; i++) { var l = _lice[i]; l.On = l.N.Visible = true; l.At = to + new Vector3(0.2f * i - 0.2f, 0, 0); l.N.GlobalPosition = l.At; } }
}

public sealed partial class Scp160
{
    bool _ev, _evNet; float _evTilt; Vector3 _evHome;   // where it was before the room had it: it can't fly out of there under the ducts
    /// <summary>Come round after the net: not while anybody is near enough to see it go; then back where it came from.</summary>
    bool EvAwake() { if (!_evNet) return true; if (ScpcbD.Player.Players.All.Any(p => p.GlobalPosition.DistanceTo(_n.GlobalPosition) < 20)) return false; _evNet = false; _n.GlobalPosition = _evHome; _at = _evHome; _goal = _evHome; return true; }
    public bool EvOut => _out && _st is St.Roam or St.Launch or St.Rise && _out;
    public Vector3 EvBody => _n.GlobalPosition;
    /// <summary>Where it is, which way it faces (degrees), how far it's tipped forward (degrees, down is minus).</summary>
    public void EvAt(Vector3 at, float yaw, float tilt) { if (!_ev) _evHome = _n.GlobalPosition; _ev = true; _evNet = false; _n.Visible = true; _n.GlobalPosition = at; _yaw = yaw; _evTilt = tilt; _st = tilt < -25 ? St.Dive : St.Roam; }
    public void EvHide(Vector3 at) { EvAt(at, _yaw, 0); _n.Visible = false; }
    /// <summary>It has come down on somebody: what's within reach of it is hit, as ever.</summary>
    public void EvStrike() { _pc = Player; Strike(); }
    /// <summary>Tangled up: down it comes, for as long as it stays down.</summary>
    public void EvDown() { _ev = false; _evNet = true; Shot(99999); }
    public bool EvFell => _st >= St.Down;
    public void EvEnd(Vector3 to) { if (!_ev) return; _ev = false; _n.Visible = true; if (_st >= St.Down) return; _n.GlobalPosition = to + Vector3.Up * 2f; _at = to + Vector3.Up * 0.1f; _goal = _n.GlobalPosition; _st = St.Roam; _s = 0; _think = 8; _pc = null; _npc = null; _w.Path.Clear(); }
}

public sealed partial class Scp200
{
    public bool EvOut => _out && _st is St.Roam or St.Back && _out;
    public Vector3 EvBody => _n.GlobalPosition;
    /// <summary>The player has it in sight, eyes open.</summary>
    public bool EvSeen => !Player.EyesClosed && Sees(L(_n.GlobalPosition + _n.GlobalBasis.Y * 1.1f), 22);
    /// <summary>Where it is, which way it faces, how far round it hangs (180: from the ceiling), how far its wings are open.</summary>
    public void EvAt(Vector3 at, float yaw, float roll, float open, float low = 0) { _ev = true; _lowTo = low; _n.Visible = true; _at = at; _yaw = yaw; _n.GlobalPosition = at; _n.GlobalRotationDegrees = new Vector3(0, yaw, roll); _openTo = open; _st = St.Roam; }
    /// <summary>Whoever it takes in its event room (all machines).</summary>
    public AnnexFigure? EvMan; const float EvManFront = 1;
    public void EvDo(Sculpt200.Act a) => Fx("act", (int)a);
    public void EvStrike() { _pc = Player; _npc = null; Hit(); }
    public void EvEnd(Vector3 to) { if (!_ev) return; _ev = false; _act = Sculpt200.Act.None; _at = _was = _goal = to; _n.GlobalPosition = to; _st = St.Roam; _s = 99; _cool = 8; _think = 6; _pc = null; _npc = null; _w.Path.Clear(); }
}
