using System;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Getting up off the floor, from however a body lies (user 2027-01-01: "give bodies a better get up animation for all body poses"). It's worked out from the
/// pose itself: on the back they prop themselves on their elbows, sit up and tuck a leg under; on the front or the side they push up onto hands and knees;
/// slumped sitting they lean out over a hand. From there all go by one knee to their feet. Hands and feet stay where they're put down (two-bone IK), so it
/// fits every model (<see cref="RisenBody.Rig"/>) and every pose. Used by those who come round (NpcHuman.Rise) and those who are raised (RisenBody).
/// What it gives, in the space the start was given in (the world): how each part is turned from its standing pose, and where the hips are.
/// </summary>
internal sealed class GetUp
{
    enum From { Back, Front, Seat, Crouch }
    // a pose as numbers, so all of it runs along one smooth curve: places (root space: +z the way they'll face, y over the floor), then turns
    const int Hips = 0, Hand = 3, Elbow = 9, Foot = 15, Knee = 21, Pelvis = 27, Chest = 31, Head = 35, HandQ = 39, FootQ = 47, Upper = 55, Size = 71;   // (Upper: how the upper arms and thighs are turned. Elbow and Knee only say it for the moves)
    sealed class Key { public float T; public float[] V = new float[Size]; }

    readonly RisenBody.Rig _r; readonly Key[] _k; readonly float[] _v = new float[Size]; readonly Basis _root, _refRoot; readonly Vector3 _o; readonly Vector3[] _off = new Vector3[RisenBody.N]; readonly int[] _up = new int[RisenBody.N];
    readonly Quaternion?[] _off0 = new Quaternion?[RisenBody.N];   // what the moves don't have of how they lay (a twisted arm, a bent back): goes over the first of it
    readonly Basis[] _t0 = new Basis[RisenBody.N]; readonly Vector3[] _j = new Vector3[RisenBody.N]; readonly float _thigh, _shin, _upper, _fore; readonly bool _dead; readonly float _seed;
    /// <summary>Out: each part's turn from standing (as the rig was measured), and the middle of the hips.</summary>
    public readonly Basis[] Turn = new Basis[RisenBody.N]; public Vector3 HipsAt;
    /// <summary>Where they'll stand, and which way they'll face.</summary>
    public Vector3 Spot => _o; public Vector3 Face => _root.Z;
    public readonly string How;
    /// <summary>Instead: on this spot, facing this way (a player's body, which is where the player is).</summary>
    public (Vector3 spot, Vector3 face)? Onto;
    /// <summary>Where a part's joint is now.</summary>
    public Vector3 Joint(RisenBody.P p) => _o + _root * _j[(int)p];

    static float S(float u) { u = Mathf.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }
    static Basis F(Vector3 d, Vector3 front) { var y = d.Normalized(); var z = (front - y * front.Dot(y)).Normalized(); return new Basis(y.Cross(z), y, z); }
    /// <summary>A trunk or head leaning that many degrees forward (-90: flat on the back, 90: on the front), and rolled.</summary>
    static Quaternion Lean(float deg, float roll = 0) { float a = Mathf.DegToRad(deg); return (new Basis(Vector3.Up, 0) * F(new(Mathf.Sin(Mathf.DegToRad(roll)), Mathf.Cos(a), Mathf.Sin(a)), new(0, -Mathf.Sin(a), Mathf.Cos(a)))).GetRotationQuaternion(); }
    Vector3 V3(float[] v, int i) => new(v[i], v[i + 1], v[i + 2]);
    static Quaternion Q(float[] v, int i) => new Quaternion(v[i], v[i + 1], v[i + 2], v[i + 3]).Normalized();
    static void Set(float[] v, int i, Vector3 p) { v[i] = p.X; v[i + 1] = p.Y; v[i + 2] = p.Z; }
    static void Set(float[] v, int i, Quaternion q) { v[i] = q.X; v[i + 1] = q.Y; v[i + 2] = q.Z; v[i + 3] = q.W; }

    // the parts of a side, by the body's own left (0) and right (1), whatever the bones are called
    int Arm(int s) => (s == 0) != _r.Mirror ? (int)RisenBody.P.ArmL : (int)RisenBody.P.ArmR;
    int Leg(int s) => (s == 0) != _r.Mirror ? (int)RisenBody.P.ThighL : (int)RisenBody.P.ThighR;

    /// <param name="turn">how each part is turned now from standing; <paramref name="at"/>: where each part's joint is</param>
    /// <param name="wall">how far there's room from a place along a direction (up to the length asked)</param>
    /// <param name="dead">somebody who shouldn't be: the head lolls, the hands don't help</param>
    public GetUp(RisenBody.Rig r, Basis[] turn, Vector3[] at, float floor, Func<Vector3, Vector3, float>? wall, bool dead, int seed)
    {
        _r = r; _dead = dead; _seed = (seed & 1023) * 0.37f; const int TL = (int)RisenBody.P.ThighL, TR = (int)RisenBody.P.ThighR;
        Array.Copy(turn, _t0, RisenBody.N);
        var mid = (r.At[TL] + r.At[TR]) / 2;
        for (int i = 0; i < RisenBody.N; i++) { int up = RisenBody.Hangs[i]; while (up > 0 && r.Bone[up] < 0) up = RisenBody.Hangs[up]; _up[i] = up; _off[i] = r.Bone[i] < 0 ? Vector3.Zero : i == 0 ? r.At[0] - mid : r.At[i] - r.At[up]; }
        float D(RisenBody.P a, RisenBody.P b) => r.At[(int)a].DistanceTo(r.At[(int)b]);
        _thigh = D(RisenBody.P.ThighL, RisenBody.P.ShinL); _shin = D(RisenBody.P.ShinL, RisenBody.P.FootL); _upper = D(RisenBody.P.ArmL, RisenBody.P.ForeL); _fore = D(RisenBody.P.ForeL, RisenBody.P.HandL);
        _refRoot = new Basis(Vector3.Up.Cross(r.Front), Vector3.Up, r.Front);

        // how do they lie?
        var h = (at[TL] + at[TR]) / 2; var trunk = at[(int)RisenBody.P.Neck] - h; float len = Mathf.Max(0.1f, trunk.Length()); var d = trunk / len; var belly = (turn[(int)RisenBody.P.Spine] * r.Front).Normalized();
        float L = r.HipH; var flat = d with { Y = 0 };
        var from = h.Y - floor > 0.55f * L ? From.Crouch : d.Y > 0.5f ? From.Seat : belly.Y > 0.3f ? From.Back : From.Front;
        var face = from switch { From.Back => -flat, From.Front => flat, _ => belly with { Y = 0 } }; if (face.LengthSquared() < 0.02f) face = belly with { Y = 0 }; if (face.LengthSquared() < 1e-4f) face = Vector3.Forward; face = face.Normalized();
        _root = new Basis(Vector3.Up.Cross(face), Vector3.Up, face);
        float ahead = from switch { From.Front => 0.12f * L / 0.9f, From.Crouch => 0.05f, _ => _thigh }; if (wall != null) ahead = Mathf.Clamp(wall(h with { Y = floor + 0.5f }, face) - 0.3f, Mathf.Min(0.05f, ahead), ahead);
        _o = (h + face * ahead) with { Y = floor }; How = $"{from}";

        // the pose they're in, in those numbers; and the one they'll stand in
        var inv = _root.Inverse(); Key Read(Func<int, Basis> q, Func<int, Vector3> p)
        {
            var k = new Key(); Set(k.V, Hips, (p(TL) + p(TR)) / 2); Basis Fr(int i) => (q(i) * r.Frame[i]).Orthonormalized(); void Q4(int to, int i) => Set(k.V, to, Fr(i).GetRotationQuaternion());
            Q4(Pelvis, 0); Q4(Chest, r.Bone[(int)RisenBody.P.Chest] >= 0 ? (int)RisenBody.P.Chest : (int)RisenBody.P.Spine); Q4(Head, (int)RisenBody.P.Head);
            for (int s = 0; s < 2; s++)
            {
                int a = Arm(s), l = Leg(s); Set(k.V, Hand + 3 * s, p(a + 2)); Set(k.V, Foot + 3 * s, p(l + 2)); Q4(HandQ + 4 * s, a + 2); Q4(FootQ + 4 * s, l + 2);
                var eb = Bend(p(a), p(a + 1), p(a + 2), -Fr(a).Z); var kb = Bend(p(l), p(l + 1), p(l + 2), Fr(l).Z); Set(k.V, Elbow + 3 * s, eb); Set(k.V, Knee + 3 * s, kb);
                Set(k.V, Upper + 4 * s, Plane(p(a + 1) - p(a), (p(a + 2) - p(a)).Cross(eb), -1).GetRotationQuaternion()); Set(k.V, Upper + 8 + 4 * s, Plane(p(l + 1) - p(l), (p(l + 2) - p(l)).Cross(kb), 1).GetRotationQuaternion());
            }
            return k;
        }
        var first = Read(i => inv * (r.Bone[i] < 0 ? turn[_up[i] < 0 ? 0 : _up[i]] : turn[i]), i => inv * (at[i] - _o)); var ri = _refRoot.Inverse(); var last = Read(_ => ri, i => ri * (r.At[i] - (mid with { Y = r.Floor })));
        _k = Keys(from, first, last, L, trunk.Length(), _seed % 2 > 1); foreach (var k in _k) { for (int s = 0; s < 2; s++) { Lift(k.V, Hand + 3 * s, 0.025f); Lift(k.V, Foot + 3 * s, 0.045f); } }
        // the moves' limbs, as turns: between two of them the elbow goes round with the arm and can't flip over as it would after a point in the air
        foreach (var k in _k[1..^1]) { Torso(k.V, -1); for (int s = 0; s < 2; s++) { int a = Arm(s), l = Leg(s); _j[a - 1] = JointOf(a - 1); _j[a] = JointOf(a); _j[l] = JointOf(l); Up(a, Hand + 3 * s, Elbow + 3 * s, _upper, _fore, 0.04f, -1, Upper + 4 * s); Up(l, Foot + 3 * s, Knee + 3 * s, _thigh, _shin, 0.055f, 1, Upper + 8 + 4 * s); } void Up(int p, int end, int pole, float l1, float l2, float fl, int front, int to) { var n = (V3(k.V, end) - _j[p]).Cross(V3(k.V, pole)); var m = Mid(_j[p], V3(k.V, end), l1, l2, ref n, fl); Set(k.V, to, Plane(m - _j[p], n, front).GetRotationQuaternion()); } }
        // (the same turn either way round: the nearer of the two)
        for (int i = 1; i < _k.Length; i++) for (int q = Pelvis; q < Size; q += 4) { float dot = 0; for (int c = 0; c < 4; c++) dot += _k[i].V[q + c] * _k[i - 1].V[q + c]; if (dot < 0) for (int c = 0; c < 4; c++) _k[i].V[q + c] *= -1; }
        // once through from the start: each limb's bend goes on from where it was, no faster than a body could, so it never flips to the other side
        for (_pre = 0; _pre <= Steps; _pre++) Solve(_pre / (float)Steps); _pre = -1;
    }
    static void Lift(float[] v, int i, float y) => v[i + 1] = Mathf.Max(v[i + 1], y);
    static Vector3 Bend(Vector3 a, Vector3 b, Vector3 c, Vector3 else_)
    {
        var l = c - a; if (l.LengthSquared() < 1e-6f) return else_; l = l.Normalized(); var o = b - a; o -= l * o.Dot(l); float w = Mathf.Clamp(o.Length() / 0.06f, 0, 1); return ((o.LengthSquared() > 1e-8f ? o.Normalized() : Vector3.Zero) * w + else_ * (1.05f - w)).Normalized();
    }

    // ---------------------------------------------------------------- the moves

    Key[] Keys(From from, Key first, Key last, float L, float T, bool other)
    {
        // a: the side whose hand takes the weight and whose knee goes down; b: whose foot is put down first
        int a = other ? 1 : 0, b = 1 - a; float X(int s) => s == 0 ? 1 : -1; float z0 = first.V[Hips + 2], low = Mathf.Clamp(first.V[Hips + 1], 0.07f, 0.14f);
        float fx = Mathf.Clamp((Mathf.Abs(last.V[Foot]) + Mathf.Abs(last.V[Foot + 3])) / 2, 0.07f, 0.16f), ank = (last.V[Foot + 1] + last.V[Foot + 4]) / 2, m = L / 0.9f; var list = new System.Collections.Generic.List<Key> { first };
        Key New(float t, Key of) { var k = new Key { T = t }; Array.Copy(of.V, k.V, Size); list.Add(k); return k; }
        void Body(Key k, Vector3 hips, float pelvis, float chest, float head, float roll = 0) { Set(k.V, Hips, hips); Set(k.V, Pelvis, Lean(pelvis)); Set(k.V, Chest, Lean(chest, roll * 0.4f)); Set(k.V, Head, Lean(head + (_dead ? 22 : 0), roll + (_dead ? 17 * X(a) : 0))); }
        void Palm(Key k, int s, Vector3 at, Vector3 elbow, float outw = 0.35f) { Set(k.V, Hand + 3 * s, at); Set(k.V, Elbow + 3 * s, elbow.Normalized()); Set(k.V, HandQ + 4 * s, F(new(X(s) * outw, 0, 1), new(-X(s), 0, outw)).GetRotationQuaternion()); }   // flat on the floor
        void Loose(Key k, int s, Vector3 at, Vector3 elbow, float fwd = 0.3f) { Set(k.V, Hand + 3 * s, at); Set(k.V, Elbow + 3 * s, elbow.Normalized()); Set(k.V, HandQ + 4 * s, F(new(0, -1, fwd), new(0, fwd, 1)).GetRotationQuaternion()); }
        void Sole(Key k, int s, Vector3 at, Vector3 knee) { Set(k.V, Foot + 3 * s, at); Set(k.V, Knee + 3 * s, knee.Normalized()); Set(k.V, FootQ + 4 * s, Q(last.V, FootQ + 4 * s)); }
        void Toes(Key k, int s, Vector3 at, Vector3 knee, float flat = 0) { Set(k.V, Foot + 3 * s, at); Set(k.V, Knee + 3 * s, knee.Normalized()); Set(k.V, FootQ + 4 * s, F(new(0, -1, 0.35f - 1.6f * flat), new(0, 0.35f - flat, 1 - flat)).GetRotationQuaternion()); }   // heel up, on the ball of the foot (flat: on the instep)
        void OnKnee(Key k, int s)   // the hand on its own knee, or hanging there if they've no use for it
        {
            var hip = V3(k.V, Hips) + new Vector3(X(s) * 0.09f * m, 0, 0); var n = (V3(k.V, Foot + 3 * s) - hip).Cross(V3(k.V, Knee + 3 * s)); var knee = Mid(hip, V3(k.V, Foot + 3 * s), _thigh, _shin, ref n, 0.05f);
            if (_dead) Loose(k, s, new Vector3(X(s) * 0.3f * m, Mathf.Max(0.05f, knee.Y - 0.2f * m), knee.Z - 0.18f * m), new(X(s) * 0.5f, 0, -1), 0.1f);
            else { Set(k.V, Hand + 3 * s, knee + new Vector3(X(s) * 0.01f, 0.055f, -0.05f) * m); Set(k.V, Elbow + 3 * s, new Vector3(X(s) * 0.9f, 0.1f, -0.7f).Normalized()); Set(k.V, HandQ + 4 * s, F(new(-X(s) * 0.15f, -0.45f, 1), new(-X(s), 0, 0)).GetRotationQuaternion()); }
        }
        Vector3 fb = V3(last.V, Foot + 3 * b), fa = V3(last.V, Foot + 3 * a); float kneel = _thigh * 0.97f + 0.05f;
        void Sit(float t) { var k = New(t, first); Body(k, new(0, low, z0), -24, -6, 12, -5 * X(a)); Palm(k, a, new(X(a) * 0.3f * m, 0.03f, z0 - 0.17f * m), new(X(a) * 0.7f, 0.15f, -1), 0.9f); Sole(k, b, fb with { Z = Mathf.Max(fb.Z, z0 + 0.34f * m) }, new(X(b) * 0.12f, 1, 0.3f)); OnKnee(k, b); Toes(k, a, new(X(a) * 0.1f * m, 0.06f, z0 + 0.36f * m), new(X(a), 0.3f, 0.25f), 0.6f); }
        void Swing(float t) { var k = New(t, first); Body(k, new(X(a) * 0.05f * m, 0.29f * m, z0 * 0.68f), 22, 42, 30, 6 * X(a)); Palm(k, a, new(X(a) * 0.33f * m, 0.03f, z0 * 0.68f + 0.12f * m), new(X(a), 0.2f, -0.5f), 0.7f); Sole(k, b, fb, new(X(b) * 0.2f, 0.6f, 1)); OnKnee(k, b); Toes(k, a, new(X(a) * 0.24f * m, 0.07f, z0 * 0.68f - 0.18f * m), new(X(a), -0.1f, 0.8f), 0.3f); }
        void Kneel(float t) { var k = New(t, first); Body(k, new(X(a) * 0.01f, kneel, -0.15f * m), 8, 26, 16); Sole(k, b, fb, new(X(b) * 0.1f, 0.3f, 1)); OnKnee(k, b); Toes(k, a, new(X(a) * fx * 0.9f, 0.08f, -0.15f * m - _shin * 0.97f), new(X(a) * 0.08f, -0.6f, 1)); Loose(k, a, new(X(a) * 0.25f * m, kneel - 0.06f * m, 0.02f), new(X(a) * 0.5f, 0, -1)); }
        void Push(float t) { var k = New(t, first); Body(k, new(X(b) * 0.02f, 0.74f * L, -0.13f * m), 24, 40, 24); Sole(k, b, fb, new(X(b) * 0.1f, 0.2f, 1)); OnKnee(k, b); Toes(k, a, new(fa.X, ank + 0.06f, -0.3f * m), new(X(a) * 0.1f, 0, 1), 0); Loose(k, a, new(X(a) * 0.27f * m, 0.52f * L, 0.03f), new(X(a) * 0.5f, 0, -1)); }
        void Rise(float t) { var k = New(t, last); Body(k, V3(last.V, Hips) + new Vector3(0, -0.035f * L, -0.03f), 6, 15, 12); for (int s = 0; s < 2; s++) Loose(k, s, V3(last.V, Hand + 3 * s) + new Vector3(0, 0, 0.05f), new(X(s) * 0.3f, 0, -1), 0.15f); }

        switch (from)
        {
            case From.Back:
            {
                var k = New(0.08f, first); Set(k.V, Chest, Lean(-80)); Set(k.V, Head, Lean(-52)); Sole(k, b, new(X(b) * fx, ank, z0 + 0.6f * m), new(X(b) * 0.1f, 1, 0.2f)); for (int s = 0; s < 2; s++) Palm(k, s, new(X(s) * 0.34f * m, 0.03f, z0 - 0.04f), new(X(s) * 0.8f, 0.1f, -1), 0.2f);
                k = New(0.22f, k); Body(k, new(0, low, z0), -66, -46, -14, 4 * X(a)); for (int s = 0; s < 2; s++) Palm(k, s, new(X(s) * 0.3f * m, 0.03f, z0 - 0.06f * m), new(X(s) * 0.35f, -0.5f, -1), 0.1f); Sole(k, b, new(X(b) * fx, ank, z0 + 0.46f * m), new(X(b) * 0.1f, 1, 0.2f)); Toes(k, a, new(X(a) * fx * 1.3f, 0.06f, z0 + 0.66f * m), new(X(a) * 0.7f, 1, 0), 0.5f);
                Sit(0.37f); Swing(0.52f); Kneel(0.64f); Push(0.78f); Rise(0.91f); break;
            }
            case From.Front:
            {
                float hz = z0 + 0.86f * T; var k = New(0.09f, first); Set(k.V, Head, Lean(66)); for (int s = 0; s < 2; s++) Palm(k, s, new(X(s) * 0.27f * m, 0.03f, hz), new(X(s) * 0.7f, 0.7f, -0.7f), 0.15f);
                k = New(0.24f, k); Body(k, new(0, low + 0.01f, z0), 86, 60, 38); for (int s = 0; s < 2; s++) { Palm(k, s, new(X(s) * 0.27f * m, 0.03f, hz), new(X(s) * 0.8f, 0.2f, -0.8f), 0.15f); Toes(k, s, new(X(s) * fx, 0.06f, z0 - (_thigh + _shin) * 0.94f), new(X(s) * 0.3f, -1, 0), 0.9f); }
                k = New(0.40f, k); Body(k, new(0, kneel * 0.98f, z0 - 0.17f * m), 76, 70, 44); for (int s = 0; s < 2; s++) { Palm(k, s, new(X(s) * 0.25f * m, 0.03f, hz), new(X(s) * 0.8f, 0, -0.8f), 0.15f); Toes(k, s, new(X(s) * fx, 0.075f, z0 - 0.17f * m - _shin * 0.97f), new(X(s) * 0.05f, -0.6f, 1), 0.2f); }
                k = New(0.54f, k); Body(k, new(X(a) * 0.04f * m, kneel * 1.04f, z0 - 0.06f * m), 56, 56, 34, 4 * X(a)); Palm(k, a, new(X(a) * 0.25f * m, 0.03f, hz), new(X(a), 0.1f, -0.6f), 0.2f); Loose(k, b, new(X(b) * 0.27f * m, 0.2f * m, hz - 0.05f), new(X(b), 0.2f, -0.8f), 0.6f); Sole(k, b, fb with { Y = ank + 0.05f, Z = fb.Z - 0.1f * m }, new(X(b) * 0.5f, 0.3f, 1));
                Kneel(0.66f); Push(0.79f); Rise(0.91f); break;
            }
            case From.Seat:
            {
                var k = New(0.12f, first); Set(k.V, Head, Lean(18)); Set(k.V, Chest, Q(first.V, Chest).Slerp(Lean(2), 0.45f)); Palm(k, a, new(X(a) * 0.32f * m, 0.03f, z0 - 0.08f * m), new(X(a) * 0.7f, 0.15f, -1), 0.7f); Sole(k, b, new(X(b) * fx, ank, z0 + 0.58f * m), new(X(b) * 0.1f, 1, 0.3f));
                Sit(0.28f); Swing(0.46f); Kneel(0.60f); Push(0.76f); Rise(0.90f); break;
            }
            default: Push(0.45f); Rise(0.8f); break;
        }
        foreach (var k in list) k.T = Mathf.Pow(k.T, 1 / 1.25f);   // (slow to begin with)
        last.T = 1; list.Add(last); return list.ToArray();
    }

    /// <summary>How a length of a limb is turned that lies along x in the limb's plane (normal n); front 1: it bends forward (a knee), -1: back (an elbow).</summary>
    static Basis Plane(Vector3 x, Vector3 n, int front) { x = x.Normalized(); if (n.LengthSquared() < 1e-10f) n = x.Cross(Mathf.Abs(x.Y) < 0.9f ? Vector3.Up : Vector3.Back); return F(x, n.Normalized().Cross(x) * front); }
    /// <summary>The joint between, of a limb from a to b bending in the plane n; if that takes it under the floor, the plane is turned just as far as it takes.</summary>
    static Vector3 Mid(Vector3 a, Vector3 b, float l1, float l2, ref Vector3 n, float floor)
    {
        var d = b - a; float dist = Mathf.Clamp(d.Length(), Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.999f); d = d.LengthSquared() < 1e-8f ? Vector3.Down : d.Normalized();
        float c = (l1 * l1 + dist * dist - l2 * l2) / (2 * dist), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - c * c)); var at = a + d * c; var o = n.Cross(d); if (o.LengthSquared() < 1e-9f) o = d.Cross(Mathf.Abs(d.Y) < 0.9f ? Vector3.Up : Vector3.Back); o = o.Normalized();
        var up = Vector3.Up - d * d.Y; if (up.LengthSquared() > 1e-4f && h > 0.01f) { float uy = up.Length(); up /= uy; float need = Mathf.Lerp(-1, Mathf.Clamp((floor - at.Y) / (h * uy), -1, 1), S((uy - 0.08f) / 0.35f)), has = o.Dot(up); if (has < need) { var side = o - up * has; side = side.LengthSquared() < 1e-6f ? up.Cross(d) : side.Normalized(); o = up * need + side * Mathf.Sqrt(Mathf.Max(0, 1 - need * need)); } }
        n = d.Cross(o); return at + o * h;
    }

    // ---------------------------------------------------------------- along them

    /// <summary>A curve through all of it that never overshoots and doesn't stop at each key (Fritsch-Carlson).</summary>
    void Sample(float u)
    {
        int i = 0; while (i < _k.Length - 2 && u >= _k[i + 1].T) i++; Key A = _k[i], B = _k[i + 1]; float h = B.T - A.T, t = Mathf.Clamp((u - A.T) / h, 0, 1), t2 = t * t, t3 = t2 * t;
        float h0 = i > 0 ? A.T - _k[i - 1].T : 0, h1 = i < _k.Length - 2 ? _k[i + 2].T - B.T : 0;
        static float Slope(float d0, float d1, float h0, float h1) => d0 * d1 <= 0 ? 0 : 3 * (h0 + h1) / ((2 * h1 + h0) / d0 + (h1 + 2 * h0) / d1);
        for (int c = 0; c < Size; c++)
        {
            float a = A.V[c], b = B.V[c], d = (b - a) / h, ma = h0 > 0 ? Slope((a - _k[i - 1].V[c]) / h0, d, h0, h) : 0, mb = h1 > 0 ? Slope(d, (_k[i + 2].V[c] - b) / h1, h, h1) : 0;
            _v[c] = (2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * h * ma + (-2 * t3 + 3 * t2) * b + (t3 - t2) * h * mb;
        }
    }

    const int Steps = 160; int _pre = -1; readonly Vector3[,] _n = new Vector3[4, Steps + 1]; readonly float[] _low = new float[4];
    float _from, _to, _at; Basis _inv, _stand;
    Basis Of(int p, Quaternion q) => new Basis(q) * _r.Frame[p].Inverse();
    Vector3 JointOf(int p) => p == 0 ? _hip + Turn[0] * _off[0] : _j[_up[p]] + Turn[_up[p]] * _off[p];
    Vector3 _hip;
    void Blend(int p)
    {
        _off0[p] ??= (Turn[p].Inverse() * (_inv * _t0[p])).Orthonormalized().GetRotationQuaternion(); if (_from > 0) Turn[p] *= new Basis(Quaternion.Identity.Slerp(_off0[p]!.Value, _from));
        if (_to > 0) Turn[p] = new Basis(Turn[p].GetRotationQuaternion().Slerp(_stand.GetRotationQuaternion(), _to));
    }
    /// <summary>The trunk and the head (u below 0: as the numbers say, nothing else).</summary>
    void Torso(float[] v, float u)
    {
        Quaternion pel = Q(v, Pelvis), che = Q(v, Chest), head = Q(v, Head); var T = Turn; _hip = V3(v, Hips); const int Sp = (int)RisenBody.P.Spine, Ch = (int)RisenBody.P.Chest, Ne = (int)RisenBody.P.Neck, He = (int)RisenBody.P.Head;
        if (_dead && u >= 0) { float w = S(u / 0.1f) * S((1 - u) / 0.15f), n = u * 21 + _seed; head = (new Quaternion(Vector3.Back, 0.1f * w * (Mathf.Sin(n * 1.7f) + 0.6f * Mathf.Sin(n * 4.1f))) * head).Normalized(); che = (new Quaternion(Vector3.Up, 0.05f * w * Mathf.Sin(n * 1.3f)) * che).Normalized(); }
        T[0] = Of(0, pel); T[Sp] = Of(Sp, pel.Slerp(che, 0.5f)); T[Ch] = Of(Ch, che); T[He] = Of(He, head); { var c = T[Ch].GetRotationQuaternion(); var h = T[He].GetRotationQuaternion(); T[Ne] = new Basis(c.Slerp(h, 0.5f * (1 - S((Mathf.RadToDeg(c.AngleTo(h)) - 70) / 70)))); } T[(int)RisenBody.P.ClavL] = T[(int)RisenBody.P.ClavR] = T[Ch];
        for (int p = 0; p <= He; p++) { if (u >= 0) Blend(p); _j[p] = JointOf(p); }
    }

    /// <summary>u: 0 as they lay, 1 standing.</summary>
    public void Solve(float u)
    {
        u = Mathf.Clamp(u, 0, 1); _at = u * Steps; Sample(u); var v = _v; var T = Turn; _from = 1 - S(u / 0.22f); _to = S((u - 0.78f) / 0.22f); _inv = _root.Inverse(); _stand = _refRoot.Inverse(); Torso(v, u);
        for (int s = 0; s < 2; s++)
        {
            int a = Arm(s), l = Leg(s); Blend(a - 1); _j[a - 1] = JointOf(a - 1); _j[a] = JointOf(a); _j[l] = JointOf(l); Limb(a, V3(v, Hand + 3 * s), Q(v, Upper + 4 * s), _upper, _fore, 0.04f, -1); Limb(l, V3(v, Foot + 3 * s), Q(v, Upper + 8 + 4 * s), _thigh, _shin, 0.055f, 1);
            T[a + 2] = Of(a + 2, Q(v, HandQ + 4 * s)); T[l + 2] = Of(l + 2, Q(v, FootQ + 4 * s)); foreach (int p in stackalloc[] { a, a + 1, a + 2, l, l + 1, l + 2 }) { Blend(p); _j[p] = JointOf(p); }
        }
        void Limb(int p, Vector3 end, Quaternion q, float l1, float l2, float floor, int front)
        {
            var f = new Basis(q); int w = (front < 0 ? 0 : 2) + (p == Arm(0) || p == Leg(0) ? 0 : 1); var n = f.Y.Cross(f.Z * front).Normalized(); var d = (end - _j[p]).Normalized();
            if (_pre > 0)
            {
                var was = _n[w, _pre - 1]; was -= d * was.Dot(d); var to = n - d * n.Dot(d); if (was.LengthSquared() > 1e-5f) { was = was.Normalized(); float weight = Mathf.Clamp(to.Length() * 3, 0, 1); n = to.LengthSquared() < 1e-5f ? was : was.Rotated(d, Mathf.Clamp(was.SignedAngleTo(to.Normalized(), d), -0.11f, 0.11f) * weight); }
            }
            else if (_pre < 0) { int k = Mathf.Min((int)_at, Steps - 1); n = _n[w, k].Lerp(_n[w, k + 1], _at - k); }
            else { var n0 = n; _low[w] = Mathf.Min(floor, Mid(_j[p], end, l1, l2, ref n0, -9).Y); }
            var m = Mid(_j[p], end, l1, l2, ref n, Mathf.Lerp(_low[w], floor, 1 - _from)); if (_pre >= 0) _n[w, _pre] = n;
            T[p] = Plane(m - _j[p], n, front) * _r.Frame[p].Inverse(); T[p + 1] = Plane(end - m, n, front) * _r.Frame[p + 1].Inverse();
        }
        for (int p = 0; p < RisenBody.N; p++) T[p] = (_root * T[p]).Orthonormalized(); HipsAt = _o + _root * _hip;
        if (Onto is { } to2) { float w = S((u - 0.45f) / 0.5f); var r = new Basis(Vector3.Up, Mathf.AngleDifference(Mathf.Atan2(Face.X, Face.Z), Mathf.Atan2(to2.face.X, to2.face.Z)) * w); for (int p = 0; p < RisenBody.N; p++) T[p] = r * T[p]; HipsAt = _o + r * (HipsAt - _o) + (to2.spot - _o) * w; }
    }
}
