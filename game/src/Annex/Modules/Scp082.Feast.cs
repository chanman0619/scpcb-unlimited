using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// Fernand at his meal (user 2026-12-30: "scp-082 needs a better eating animation"): he waits for them to stop moving, steps up, gets down on
/// one knee, holds them with one hand and works something loose with the other, and eats it from both hands like a leg of lamb; again, with the
/// other hand; then up, and the back of a hand across his mouth. The same everywhere he eats. On a joined player's machine it runs from
/// one word of the host's (Fx), so nothing has to be sent while it lasts.
/// </summary>
public sealed partial class Scp082
{
    const float FeastWait = 2.9f, Down = 0.95f, Up = 0.9f, Wipe = 1.5f, Course = 3.3f;
    float _ft = -99, _flen; Vector3 _fat, _fat0; int _course = -1, _said; Node3D? _meat; readonly Node3D[] _sinew = new Node3D[4]; readonly (Node3D n, Vector3 v)[] _drops = new (Node3D, Vector3)[12]; float _bend, _nod, _fall; Vector3? _beside; NpcHuman? _body; Vector3 _bodyAt;
    bool Eating => _ft > -50;

    void Feast(float sec) { _s = S.Feast; _t = 70 * sec; _ft = -FeastWait; _flen = Mathf.Max(5.5f, sec - FeastWait); _course = -1; _said = 0; _fall = 0; _beside = null; _body = _prey as NpcHuman; if (_body != null) _body.PoseAlways = true; if (_body == null) _fat0 = _prey?.GlobalPosition ?? Me; }
    int Courses => Mathf.Max(1, Mathf.RoundToInt((_flen - Down - Up - Wipe) / Course));
    float CourseLen => (_flen - Down - Up - Wipe) / Courses;

    /// <summary>Where he helps himself: their chest, near the floor.</summary>
    Vector3 Plate()
    {
        if (_body != null && GodotObject.IsInstanceValid(_body)) { var c = _body.BonePos("Bip01_Spine2") ?? _body.BonePos("Chest") ?? _body.GlobalPosition; return c + Vector3.Up * 0.05f; }
        return _fat0 + Vector3.Down * 0.42f;
    }

    /// <summary>Where he kneels: beside their chest, on the side where you can see his face if there's room there.</summary>
    Vector3 Beside(Vector3 chest)
    {
        var along = _body != null && GodotObject.IsInstanceValid(_body) ? chest - _body.GlobalPosition : chest - Me; along.Y = 0; along = along.LengthSquared() > 0.01f ? along.Normalized() : _f!.Forward3(); var out1 = along.Cross(Vector3.Up).Normalized(); var mid = chest with { Y = Me.Y };
        bool Room(Vector3 d) => new[] { -0.35f, 0.25f }.All(h => { var q = ScpcbD.Core.Ray.Q(mid + Vector3.Up * h, mid + d * 0.95f + Vector3.Up * h, 1 | DoorNode.DoorLayer); return _f!.GetWorld3D().DirectSpaceState.CastClear(q); });
        var see = (mid - Player.GlobalPosition) with { Y = 0 }; var a = out1.Dot(see) > 0 ? out1 : -out1; if (!Room(a)) a = Room(-a) ? -a : (Me - mid with { Y = Me.Y }).Normalized(); if (Log) GD.Print($"[082] kneels at {L(mid + a * 0.6f):0.00}, facing the player {a.Dot(see) > 0}, room {Room(out1)} {Room(-out1)}"); return mid + a * 0.6f;
    }

    void FeastTick(NpcHuman f, float dt)
    {
        if (!Eating) return; float was = _ft; _ft += dt;
        if (_ft < 0)
        {
            // they're still falling; then a step up to them
            // (dropped from as high as he had them: a dead one doesn't always finish falling by itself)
            if (_body != null && GodotObject.IsInstanceValid(_body) && _body.IsDead && _body.GlobalPosition.Y > Me.Y + 0.01f) { _fall += 9.8f * dt; _body.GlobalPosition = _body.GlobalPosition with { Y = Mathf.Max(Me.Y, _body.GlobalPosition.Y - _fall * dt) }; }
            var p = Plate(); if (Log && was < -0.02f && _ft >= -0.02f) GD.Print($"[082] eating: him {L(Me):0.00} them {L(_body?.GlobalPosition ?? _fat0):0.00} chest {L(p):0.00}"); if (_ft < -FeastWait + 0.75f) return; _beside ??= Beside(p);
            if (Flat(_beside.Value, Me) > 0.12f && _ft < -0.35f) Walk(f, _beside.Value, 0.02f); else TurnTo(f, p, 0.16f); return;
        }
        if (was < 0) { var p = Plate(); _bodyAt = _body != null && GodotObject.IsInstanceValid(_body) ? _body.GlobalPosition : default; Fx("feast", _flen, p.X, p.Y, p.Z); _ft = 0; }
        TurnTo(f, _fat, 0.15f); if (_ft >= _flen) return;
        // what's pulled at moves
        if (_body != null && GodotObject.IsInstanceValid(_body) && _body.IsDead) { var (c, _) = Now(); float j = Tug(c); _body.GlobalPosition = _bodyAt + (Me - _bodyAt with { Y = Me.Y }).Normalized() * 0.035f * j + Vector3.Up * 0.012f * j; }
    }
    public override void PlayFx(string fx, float[] a) { if (fx != "feast") return; _flen = a[0]; _fat = new Vector3(a[1], a[2], a[3]); _ft = 0; _course = -1; _said = 0; if (Log) GD.Print($"[082] the meal begins: {_flen:0.0} s, at {L(_fat):0.00}"); }
    /// <summary>Joined player: his meal, by our own clock.</summary>
    public override void JoinerTick(float dt)
    {
        if (!Eating) return; if (!Alive) { StopFeast(); return; } _ft += dt; if (_ft > _flen) { StopFeast(); return; } FeastLook(dt); if (_f!.PoseHook == null) _f.PoseHook = FeastPose;
    }
    void StopFeast()
    {
        if (!Eating) return; _ft = -99; _bend = _nod = 0; if (_f != null && GodotObject.IsInstanceValid(_f) && _f.PoseHook == FeastPose) _f.PoseHook = null; if (_meat != null) _meat.Visible = false; foreach (var s in _sinew) if (s != null) s.Visible = false; foreach (var d in _drops) if (d.n != null) d.n.Visible = false;
        if (_body != null && GodotObject.IsInstanceValid(_body)) { _body.PoseAlways = false; if (_bodyAt != default) _body.GlobalPosition = _bodyAt; } _body = null; _bodyAt = default;
    }

    /// <summary>How far into which course (seconds, at Course's own pace; -1 while he's getting down or up).</summary>
    (float c, int n) Now() { float t = _ft - Down; if (t < 0 || _ft >= _flen - Up - Wipe) return (-1, 0); int n = Mathf.Min(Courses - 1, (int)(t / CourseLen)); return ((t - n * CourseLen) / CourseLen * Course, n); }
    static float E(float a, float b, float t) { t = Mathf.Clamp((t - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    /// <summary>Three pulls, each harder, and the last one gives.</summary>
    static float Tug(float c) => c is < 0.5f or > 1.35f ? 0 : c < 0.75f ? 0.55f * Mathf.Sin((c - 0.5f) / 0.25f * Mathf.Pi) : c < 1.0f ? 0.8f * Mathf.Sin((c - 0.75f) / 0.25f * Mathf.Pi) : E(1.0f, 1.2f, c) * (1 - E(1.22f, 1.34f, c)) * 1.25f;
    /// <summary>Three bites: 0..1 at each.</summary>
    static float Bite(float c) { float b = 0; foreach (float at in Bites) b = Mathf.Max(b, 1 - Mathf.Abs(c - at) / 0.14f); return Mathf.Clamp(b, 0, 1); }
    static readonly float[] Bites = { 1.85f, 2.2f, 2.55f };
    const float Rip = 1.22f, Gulp = 2.95f;

    /// <summary>What's in his hands, the strings of it, the drops, and the noises (each machine its own; the sounds are the host's).</summary>
    void FeastLook(float dt)
    {
        if (_meat == null || !GodotObject.IsInstanceValid(_meat))
        {
            var flesh = AnnexMesh.Solid(new Color(0.34f, 0.05f, 0.045f), 0.32f); var fat = AnnexMesh.Solid(new Color(0.62f, 0.44f, 0.36f), 0.5f); var wet = AnnexMesh.Solid(new Color(0.24f, 0.015f, 0.015f), 0.2f);
            _meat = new Node3D { Name = "Meat082", Visible = false }; A.AddChild(_meat); AnnexMesh.Blob(_meat, Vector3.Zero, 0.062f, flesh, new Vector3(1.5f, 0.8f, 0.95f), 821, 0.3f); AnnexMesh.Blob(_meat, new Vector3(0.035f, 0.02f, 0.012f), 0.036f, fat, new Vector3(1.4f, 0.5f, 0.9f), 822, 0.3f);
            for (int i = 0; i < 3; i++) AnnexMesh.Tube(_meat, new[] { new Vector3(-0.05f + i * 0.045f, -0.03f, 0.01f * i), new Vector3(-0.055f + i * 0.05f, -0.075f, 0.012f), new Vector3(-0.045f + i * 0.045f, -0.11f - 0.02f * (i % 2), 0.0f) }, u => 0.008f * (1.1f - u), wet, 8, 6);
            for (int i = 0; i < _sinew.Length; i++) { _sinew[i] = new Node3D { Name = "Sinew082_" + i, Visible = false }; A.AddChild(_sinew[i]); AnnexMesh.Tube(_sinew[i], new[] { new Vector3(0, 0, 0), new Vector3(0.008f, 0.33f, 0), new Vector3(-0.006f, 0.66f, 0.006f), new Vector3(0, 1, 0) }, u => 0.011f - 0.026f * u * (1 - u), i % 2 == 0 ? flesh : wet, 12, 6); }
            for (int i = 0; i < _drops.Length; i++) { var d = new Node3D { Name = "Drop082_" + i, Visible = false }; A.AddChild(d); AnnexMesh.Ball(d, Vector3.Zero, 0.008f + 0.007f * (i % 3), wet); _drops[i] = (d, default); }
        }
        var f = _f!; if (_ft < 0 || !f.PoseReady) return; var (c, n) = Now(); float side = n % 2 == 0 ? 1 : -1; var fw = f.Forward3(); var rt = fw.Cross(Vector3.Up).Normalized(); float k = f.ModelScale;
        if (n != _course && c >= 0) { _course = n; _said = 0; if (Log) GD.Print($"[082] course {n + 1} of {Courses}: hands {f.HandAt(1).DistanceTo(_fat):0.00} {f.HandAt(-1).DistanceTo(_fat):0.00} m from it, posed by {(f.PoseHook == null ? "nobody" : f.PoseHook.Method.Name)}"); }
        void Once(int bit, bool when, System.Action act) { if (when && (_said & 1 << bit) == 0) { _said |= 1 << bit; act(); } }
        bool host = _s == S.Feast && !ScpcbD.Game.GameRoot.NetPuppet; var hand = f.HandAt(side) + fw * 0.05f * k; var mouth = Mouth(f);
        Once(6, c > 0.5f, () => { if (Log) GD.Print($"[082] takes hold: hand {f.HandAt(side).DistanceTo(_fat):0.00} m from it, him {Flat(Me, _fat):0.00} m, seen {f.CamSeen}"); });
        Once(0, c > 0.55f, () => { if (host) Sfx.Play3D(f, AnnexMesh.AssetPath("feast082_pull.wav"), 14, 0.8f); });
        Once(1, c > Rip, () => { Spatter(hand, 9, 1.5f); if (host) { Sfx.Play3D(f, AnnexMesh.AssetPath($"feast082_rip{Rand(0, 2)}.wav"), 18, 1f); Decals.SpawnOnFloor(f, Rand(15, 16), _fat + fw * -Rnd(0.05f, 0.3f) + rt * Rnd(-0.35f, 0.35f) + Vector3.Up * 0.3f, Rnd(0.02f, 0.045f)); } });
        for (int b = 0; b < 3; b++) Once(2 + b, c > Bites[b], () => { Spatter(mouth, 3, 0.4f); if (host) Sfx.Play3D(f, AnnexMesh.AssetPath($"feast082_chew{Rand(0, 3)}.wav"), 14, 0.9f); });
        Once(5, c > Gulp, () => { if (host) Sfx.Play3D(f, AnnexMesh.AssetPath("feast082_gulp.wav"), 12, 0.8f); });
        // the piece: in the pulling hand, then between both; smaller at every bite
        _meat.Visible = c is > Rip and < 2.6f; if (_meat.Visible)
        {
            var mid = c > 1.7f ? (f.HandAt(1) + f.HandAt(-1)) / 2 + (Vector3.Up * 0.085f + fw * 0.01f) * k : hand.Lerp((f.HandAt(1) + f.HandAt(-1)) / 2 + (Vector3.Up * 0.085f + fw * 0.01f) * k, E(1.45f, 1.7f, c)); float left = c < Bites[0] ? 1 : c < Bites[1] ? 0.78f : 0.52f;
            _meat.GlobalTransform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(-fw.X, -fw.Z)) * new Basis(Vector3.Back, 0.25f * Mathf.Sin(_ft * 7)), mid) * new Transform3D(Basis.FromScale(Vector3.One * k * 1.15f * left), Vector3.Zero);
        }
        for (int i = 0; i < _sinew.Length; i++)
        {
            // (strings between the hand and what it's pulling at, thinner the further; the last lets go a moment after)
            bool on = c > 0.62f && c < Rip - 0.02f * (3 - i) + 0.03f; _sinew[i].Visible = on; if (!on) continue; var a = _fat + (rt * (i - 1.5f) * 0.035f + fw * (i % 2) * 0.03f); var d = hand - a; float l = d.Length(); if (l < 0.03f) { _sinew[i].Visible = false; continue; }
            var y = d / l; var x = y.Cross(fw).Normalized(); float thin = Mathf.Clamp(0.24f / l, 0.45f, 1.3f); _sinew[i].GlobalTransform = new Transform3D(new Basis(x * thin, y * l, x.Cross(y) * thin), a);
        }
        for (int i = 0; i < _drops.Length; i++) { var (d, v) = _drops[i]; if (!d.Visible) continue; v.Y -= 9.8f * dt; d.GlobalPosition += v * dt; _drops[i] = (d, v); if (d.GlobalPosition.Y < f.LegAt(1).foot.Y - 0.08f * k) d.Visible = false; }
    }
    int _drop; void Spatter(Vector3 at, int n, float hard) { for (int i = 0; i < n; i++) { int j = _drop++ % _drops.Length; _drops[j].n.GlobalPosition = at + new Vector3(Rnd(-0.03f, 0.03f), 0, Rnd(-0.03f, 0.03f)); _drops[j].n.Visible = true; _drops[j].v = new Vector3(Rnd(-0.6f, 0.6f), Rnd(0.2f, 1.3f), Rnd(-0.6f, 0.6f)) * hard; } }
    /// <summary>His mouth, wherever his head has got to.</summary>
    Vector3 Mouth(NpcHuman f) { float s = Mathf.Sin(_nod), c = Mathf.Cos(_nod); var fw = f.Forward3(); return f.PoseSkull + (fw * (0.13f * c - 0.035f * s) + Vector3.Up * (-0.035f * c - 0.13f * s)) * f.ModelScale; }

    /// <summary>His body, through all of it.</summary>
    public void FeastPose(NpcHuman n)
    {
        if (_ft < 0 || _ft > _flen || !n.PoseReady) { _bend = _nod = 0; return; }
        Vector3 f = n.Forward3(), r = f.Cross(Vector3.Up).Normalized(), up = Vector3.Up; float k = n.ModelScale, end = _flen - Up - Wipe, kneel = E(0, Down, _ft) * (1 - E(end, end + Up, _ft)); var (c, course) = Now(); float side = course % 2 == 0 ? 1 : -1;

        // down on the left knee, the right foot planted
        var L0 = n.LegAt(-1); var R0 = n.LegAt(1); float drop = Mathf.Max(0, L0.hip.Y - L0.foot.Y - L0.thigh + 0.02f * k) * kneel;
        // the back: over the body to take hold, hauling against it, upright to eat, the head back to swallow
        float tug = Tug(c), take = c < 0 ? 0 : E(0, 0.45f, c) * (1 - E(1.2f, 1.6f, c)) + E(3.0f, 3.3f, c) * 0.35f * (course < Courses - 1 ? 1 : 0), eat = c < 0 ? 0 : E(1.4f, 1.75f, c) * (1 - E(2.7f, 3.0f, c)), bite = Bite(c), chew = c is > 1.8f and < 3.0f ? Mathf.Sin(c * 26) : 0;
        _bend = (0.2f * kneel + 0.92f * take - 0.5f * Mathf.Max(0, tug) + 0.1f * eat + 0.12f * bite) + (c < 0 ? 0.55f * Mathf.Sin(kneel * Mathf.Pi) * 0.5f : 0);
        n.PoseHips(-up * drop + f * (0.05f * kneel - 0.05f * tug) * k); n.PoseBack(up.Cross(f), _bend); n.PoseBack(up, side * (0.3f * take - 0.35f * tug)); n.PoseBack(f, 0.03f * chew * eat);
        float swallow = c < 0 ? 0 : E(2.7f, 2.9f, c) * (1 - E(3.05f, 3.25f, c)); float nod = 0.25f * take + 0.2f * eat + 0.2f * bite - 0.5f * swallow + 0.035f * chew; n.PoseHead(up.Cross(f), nod); _nod = _bend + nod; n.PoseHead(up, bite * 0.4f * side * Mathf.Sin(c * 34)); n.PoseHead(f, eat * 0.1f * side);

        // the hands
        var knee = n.LegAt(1).hip + (f * 0.36f - up * 0.02f) * k; var mouth = Mouth(n);
        foreach (float s in new[] { 1f, -1f })
        {
            bool pulls = s == side; var rest = s > 0 ? knee + r * 0.02f * k + up * 0.1f * k : n.LegAt(-1).hip + (f * 0.2f - r * 0.1f - up * 0.12f) * k; var to = rest; float w = kneel;
            if (c >= 0)
            {
                var hold = _fat + r * s * (pulls ? 0.03f : 0.17f) * k + up * (pulls ? 0.02f : 0.05f); var hauled = hold.Lerp(mouth + r * s * 0.1f - up * 0.3f * k, 0.72f * Mathf.Clamp(tug, 0, 1.1f)); var lips = mouth + (r * s * 0.08f - up * 0.1f + f * (0.045f + 0.05f * (1 - bite))) * k;
                to = rest.Lerp(pulls ? hauled : hold, E(0.02f, 0.5f, c)); if (c > Rip) { float g = E(Rip, 1.7f, c); to = (pulls ? hold.Lerp(mouth - up * 0.3f * k, 0.8f) : hold).Lerp(lips, g) + f * Mathf.Sin(g * Mathf.Pi) * 0.12f * k; } to = to.Lerp(rest, E(2.65f, 3.1f, c));
            }
            var pole = -up * 0.7f + r * s * (0.7f - 0.2f * eat) - f * 0.2f;
            if (s > 0 && _ft > end + Up * 0.6f)
            {
                // up again: the back of the hand across his mouth, a tug at the front of the tunic
                float q = _ft - end - Up * 0.6f, wipe = E(0, 0.45f, q) * (1 - E(1.15f, 1.6f, q)); to = n.HandAt(1).Lerp(mouth + (f * 0.045f + r * Mathf.Lerp(-0.1f, 0.13f, E(0.45f, 1.05f, q)) - up * 0.07f) * k, 1); w = Mathf.Max(kneel, wipe); pole = r + up * 0.15f - f * 0.1f;
            }
            n.HandTo(s, to, pole, w);
        }
        if (kneel <= 0.001f) return;
        var hip = n.LegAt(-1).hip; n.FootTo(-1, L0.foot.Lerp(new Vector3(hip.X, L0.foot.Y, hip.Z) + (-f * L0.calf * 0.93f - r * 0.03f * k), E(0.1f, 0.9f, kneel)), f * 0.6f - up, false); n.FootTo(1, R0.foot + (f * 0.3f + r * 0.05f) * k * kneel, f + r * 0.3f, true);
    }
}
