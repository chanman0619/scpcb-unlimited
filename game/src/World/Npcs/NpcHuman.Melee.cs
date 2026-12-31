using System;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Fighting with the hands (user 2026-12-30: "melee animations need to look better for every npc model"). CB's people have no attack
/// animations; these are laid over whatever the body is doing, by where the hands, hips and feet should be, so they fit every rig and size:
/// a stance with the fists up, six blows and a shove that start in the hips and follow through, a rifle's butt, and being hit.
/// A blow lands when the fist does, not when it's thrown.
/// </summary>
public partial class NpcHuman
{
    public enum Blow : byte { Jab, Cross, Hook, Uppercut, Shove, Slash, Stab, Butt }

    /// <summary>A moment of a blow (ticks). Yaw: the striking shoulder brought forward (radians). Lean, Dip: the back bent, the hips lowered (m).
    /// F, S, U: the hand, in arm's lengths from between the shoulders: forward, out to its own side, up. W: how far it is on what it's aimed at.</summary>
    readonly record struct Key(float T, float Yaw, float Lean, float Dip, float F, float S, float U, float W);
    // (the first and last moments are the stance's own: added in Sample)
    static readonly Key[][] Moves =
    {
        /* jab      */ new Key[] { new(4, 0.32f, 0.03f, 0.03f, 0.55f, 0.24f, 0.05f, 0), new(8, 0.98f, 0.16f, 0.04f, 1.2f, 0.05f, 0.1f, 1), new(11, 0.95f, 0.15f, 0.04f, 1.15f, 0.05f, 0.1f, 0.9f), new(18, 0.6f, 0.07f, 0.02f, 0.7f, 0.2f, 0.12f, 0) },
        /* cross    */ new Key[] { new(6, -0.85f, -0.02f, 0.06f, 0.24f, 0.42f, 0.04f, 0), new(11, 0.8f, 0.27f, 0.07f, 1.2f, 0.05f, 0.1f, 1), new(14, 0.9f, 0.3f, 0.07f, 1.15f, -0.05f, 0.08f, 0.85f), new(24, -0.1f, 0.1f, 0.03f, 0.55f, 0.2f, 0.1f, 0) },
        /* hook     */ new Key[] { new(6, -0.35f, 0.05f, 0.09f, 0.3f, 0.75f, -0.08f, 0), new(9, 0.25f, 0.1f, 0.06f, 0.75f, 0.85f, 0.08f, 0.15f), new(12, 1.0f, 0.14f, 0.04f, 0.9f, 0.1f, 0.12f, 1), new(17, 1.35f, 0.12f, 0.04f, 0.62f, -0.5f, 0.1f, 0.1f), new(27, 0.7f, 0.06f, 0.03f, 0.5f, 0.1f, 0.14f, 0) },
        /* uppercut */ new Key[] { new(7, -0.75f, 0.24f, 0.17f, 0.25f, 0.34f, -0.72f, 0), new(10, -0.05f, 0.2f, 0.12f, 0.62f, 0.2f, -0.55f, 0.2f), new(13, 0.75f, 0.02f, 0.0f, 0.8f, 0.05f, 0.2f, 0.9f), new(18, 0.95f, -0.1f, -0.01f, 0.6f, -0.02f, 0.72f, 0), new(28, 0.1f, 0.03f, 0.02f, 0.5f, 0.14f, 0.25f, 0) },
        /* shove    */ new Key[] { new(7, 0, -0.1f, 0.1f, 0.3f, 0.34f, -0.12f, 0), new(12, 0, 0.36f, 0.07f, 1.1f, 0.24f, 0.0f, 0.8f), new(17, 0, 0.42f, 0.07f, 1.15f, 0.24f, 0.02f, 0.7f), new(29, 0, 0.12f, 0.03f, 0.6f, 0.3f, 0.02f, 0) },
        /* slash    */ new Key[] { new(8, -0.8f, -0.1f, 0.02f, 0.05f, 0.6f, 0.75f, 0), new(11, 0.1f, 0.12f, 0.05f, 0.75f, 0.4f, 0.55f, 0.3f), new(13, 0.6f, 0.28f, 0.08f, 0.95f, 0.05f, 0.1f, 1), new(18, 1.05f, 0.42f, 0.1f, 0.5f, -0.6f, -0.6f, 0), new(28, 0.3f, 0.14f, 0.04f, 0.4f, 0.1f, -0.2f, 0) },
        /* stab     */ new Key[] { new(7, -0.85f, 0.08f, 0.09f, -0.12f, 0.36f, -0.55f, 0), new(12, 0.8f, 0.32f, 0.1f, 1.15f, 0.05f, -0.15f, 1), new(16, 0.85f, 0.34f, 0.1f, 1.1f, 0.05f, -0.12f, 1), new(26, -0.1f, 0.1f, 0.04f, 0.4f, 0.24f, -0.3f, 0) },
        /* butt     (both hands keep hold of the rifle: F, S, U are from where they are) */ new Key[] { new(8, -0.75f, -0.08f, 0.06f, -0.22f, 0.08f, 0.12f, 0), new(13, 0.75f, 0.28f, 0.07f, 0.5f, -0.05f, 0.3f, 0), new(17, 0.85f, 0.32f, 0.07f, 0.46f, -0.1f, 0.3f, 0), new(28, 0.1f, 0.08f, 0.02f, 0.1f, 0, 0.06f, 0) },
    };
    static readonly int[] Lands = { 8, 11, 12, 13, 12, 13, 12, 13 }, Lasts = { 28, 36, 38, 40, 42, 40, 38, 40 };

    static long NowTick => (long)Engine.GetPhysicsFrames();
    Blow _blow; long _blowAt = -1000, _fightUntil = -1000, _hurtAt = -1000, _posedAt; int _combo, _landIn; bool _south, _southSet, _rifle; Action? _land; Node3D? _blowOn; Vector3 _blowUp, _hurtDir, _posedPos; float _stance, _still = 1, _hurtHard, _hurtTurn;
    readonly int[] _leg = { -1, -1, -1, -1, -1, -1, -1, -1 }; int _hips = -1, _back = -1, _skull = -1; Skeleton3D? _legsOf;

    /// <summary>Host: a blow thrown (0-7) or taken (16, 17 hard), for the joined players' machines.</summary>
    public static Action<NpcHuman, byte, Vector3>? BlowHook;

    /// <summary>Starts a punch (or a two-handed shove) at a world point; 'land' is called when it gets there. With a target it follows it.</summary>
    public void StartPunch(Vector3 at, bool shove, Action? land = null, Node3D? on = null)
    {
        if (NowTick - _blowAt > 130) _combo = 0;
        bool blade = PunchSound?.Contains("Slash") == true || PunchInjury >= 0.25f;
        var b = Type == Kind.Guard && Gun != null ? Blow.Butt : shove ? Blow.Shove : blade ? (_combo % 2 == 0 ? Blow.Slash : Blow.Stab) : (_combo % 3) switch { 0 => Blow.Jab, 1 => Blow.Cross, _ => System.Random.Shared.Next(2) == 0 ? Blow.Hook : Blow.Uppercut };
        if (TestBlow >= 0 && b != Blow.Butt) b = (Blow)TestBlow; if (TestBlow >= 0) GD.Print($"[blow] {Engine.GetPhysicsFrames()} {Name} {b}");
        _combo++; _land?.Invoke(); _land = land; _landIn = Lands[(int)b]; _blowOn = on; _blowUp = on != null ? at - on.GlobalPosition : default;
        ShowBlow(b, at); BlowHook?.Invoke(this, (byte)b, at);
    }
    /// <summary>Test (--punchtest=...): always this one.</summary>
    public static int TestBlow = -1;
    void ShowBlow(Blow b, Vector3 at) { _blow = b; _blowAt = NowTick; _punchAt = at; _rifle = b == Blow.Butt; _fightUntil = NowTick + 95; }

    /// <summary>Hit from that side: the head goes, and the shoulders after it.</summary>
    internal void Flinch(Vector3 from, bool hard) { var d = P - from; d.Y = 0; d = d.LengthSquared() > 1e-4f ? d.Normalized() : -Forward3(); ShowFlinch(d, hard); BlowHook?.Invoke(this, (byte)(hard ? 17 : 16), d); }
    void ShowFlinch(Vector3 dir, bool hard) { _hurtAt = NowTick; _hurtDir = dir; _hurtHard = hard ? 1.7f : 1; _hurtTurn = NowTick % 2 == 0 ? 1 : -1; }
    /// <summary>Joined player: what the host's one did.</summary>
    public void NetBlow(byte k, Vector3 v) { if (k >= 16) ShowFlinch(v, k == 17); else if (k < Moves.Length) { _blowOn = null; ShowBlow((Blow)k, v); } }
    void NoBlow() { _blowAt = _hurtAt = _fightUntil = -1000; _land = null; _stance = 0; }

    void MeleeTick()
    {
        if (_land == null) return; if (Down) { _land = null; return; }
        if (--_landIn <= 0) { var l = _land; _land = null; l(); }
    }
    bool MeleeShows => !Down && (NowTick - _blowAt < Lasts[(int)_blow] || NowTick - _hurtAt < 30 || _stance > 0 || NowTick < _fightUntil);

    void FindLimbs()
    {
        if (_legsOf == _skel) return; _legsOf = _skel; bool bip = _skel!.FindBone("Bip01_Spine1") >= 0;
        for (int i = 0; i < 2; i++) { string s = i == 0 ? "R" : "L"; int o = i * 4; _leg[o] = _skel.FindBone(bip ? $"Bip01_{s}_Thigh" : $"Upper Leg.{s}"); _leg[o + 1] = _skel.FindBone(bip ? $"Bip01_{s}_Calf" : $"Lower Leg.{s}"); _leg[o + 2] = _skel.FindBone(bip ? $"Bip01_{s}_Foot" : $"Foot.{s}"); _leg[o + 3] = bip ? -1 : _skel.FindBone($"Leg Control.{s}"); }
        for (int i = 0; i < 2; i++) { string s = i == 0 ? "R" : "L"; _fing[i * 2] = _skel.FindBone(bip ? $"Bip01_{s}_Finger0" : $"Fingers01.{s}"); _fing[i * 2 + 1] = bip ? -1 : _skel.FindBone($"Fingers02.{s}"); }
        _hips = _skel.FindBone(bip ? "Bip01_Pelvis" : "Torso"); _back = _skel.FindBone(bip ? "Bip01_Spine1" : "Chest"); _skull = _skel.FindBone(bip ? "Bip01_Head" : "Neck");
    }

    // ---- posing by where things should be (world space), for either rig; also SCP-082's meal
    Vector3 BoneW(int b) => _skel!.GlobalTransform * _skel.GetBoneGlobalPose(b).Origin;
    void ShiftBone(int b, Vector3 by)
    {
        if (b < 0) return; int p = _skel!.GetBoneParent(b); var g = _skel.GetBoneGlobalPose(b); g.Origin += _skel.GlobalTransform.Basis.Inverse() * by;
        _skel.SetBonePosePosition(b, p >= 0 ? _skel.GetBoneGlobalPose(p).AffineInverse() * g.Origin : g.Origin);
    }
    void TurnBone(int b, Vector3 axis, float ang)
    {
        if (b < 0 || Mathf.Abs(ang) < 1e-4f) return; int p = _skel!.GetBoneParent(b); var a = (_skel.GlobalTransform.Basis.Orthonormalized().Inverse() * axis).Normalized();
        SetTurn(b, p, new Basis(a, ang) * _skel.GetBoneGlobalPose(b).Basis);
    }
    void SetTurn(int b, int p, Basis g) => _skel!.SetBonePoseRotation(b, ((p >= 0 ? _skel.GetBoneGlobalPose(p).Basis.Orthonormalized() : Basis.Identity).Inverse() * g.Orthonormalized()).GetRotationQuaternion());
    /// <summary>Two bones bent so that the end gets there (or as near as it reaches), the joint towards 'pole'.</summary>
    void Limb(int b0, int b1, int b2, Vector3 to, Vector3 pole)
    {
        if (b0 < 0 || b1 < 0 || b2 < 0) return; Vector3 s = BoneW(b0), e = BoneW(b1), h = BoneW(b2); float a = s.DistanceTo(e), b = e.DistanceTo(h); var d = to - s; float l = Mathf.Clamp(d.Length(), Mathf.Abs(a - b) + 0.002f, (a + b) * 0.998f); if (a < 1e-4f || b < 1e-4f || d.LengthSquared() < 1e-8f) return;
        d = d.Normalized(); pole = pole - d * pole.Dot(d); if (pole.LengthSquared() < 1e-6f) return; pole = pole.Normalized(); float c = Mathf.Clamp((a * a + l * l - b * b) / (2 * a * l), -1, 1); var inv = _skel!.GlobalTransform.Basis.Inverse();
        Point(b0, b1, (inv * (s + d * a * c + pole * a * Mathf.Sqrt(1 - c * c) - s)).Normalized(), 1); Point(b1, b2, (inv * (s + d * l - BoneW(b1))).Normalized(), 1);
    }
    /// <summary>The bone names' sides are swapped on some of the converted models: +1 if this one really is on the body's right.</summary>
    float SideOf(int b) => (BoneW(b) - GlobalPosition).Dot(Right3()) >= 0 ? 1 : -1;

    internal bool PoseReady { get { if (_skel == null) return false; FindLimbs(); return _hips >= 0 && _back >= 0 && _arm[2] >= 0 && _leg[2] >= 0; } }
    internal void PoseHips(Vector3 by) => ShiftBone(_hips, by);
    internal void PoseBack(Vector3 axis, float ang) => TurnBone(_back, axis, ang);
    internal void PoseHead(Vector3 axis, float ang) => TurnBone(_skull, axis, ang);
    internal Vector3 PoseSkull => BoneW(_skull >= 0 ? _skull : _neckBone);
    int ArmOn(float side) => SideOf(_arm[0]) == side ? 0 : 3;
    int LegOn(float side) => SideOf(_leg[0]) == side ? 0 : 4;
    internal Vector3 HandAt(float side) => BoneW(_arm[ArmOn(side) + 2]);
    internal void HandTo(float side, Vector3 to, Vector3 pole, float w) { int o = ArmOn(side); if (w > 0) Limb(_arm[o], _arm[o + 1], _arm[o + 2], BoneW(_arm[o + 2]).Lerp(to, w), pole); }
    internal (Vector3 hip, Vector3 foot, float thigh, float calf) LegAt(float side) { int o = LegOn(side); Vector3 a = BoneW(_leg[o]), b = BoneW(_leg[o + 1]), c = BoneW(_leg[o + 2]); return (a, c, a.DistanceTo(b), b.DistanceTo(c)); }
    internal void FootTo(float side, Vector3 to, Vector3 pole, bool flat) => FootTo(LegOn(side), to, pole, flat ? _skel!.GetBoneGlobalPose(_leg[LegOn(side) + 2]).Basis : null);
    void FootTo(int o, Vector3 to, Vector3 pole, Basis? flat)
    {
        // (the guard's feet hang off bones of their own, not off his legs)
        if (_leg[o + 3] >= 0) { ShiftBone(_leg[o + 3], to - BoneW(_leg[o + 2])); Limb(_leg[o], _leg[o + 1], _leg[o + 2], to, pole); return; }
        Limb(_leg[o], _leg[o + 1], _leg[o + 2], to, pole); if (flat is { } fb) SetTurn(_leg[o + 2], _leg[o + 1], fb);
    }

    readonly int[] _fing = { -1, -1, -1, -1 };
    /// <summary>The fingers folded in towards the palm (which faces the body's middle), the hand straight on the wrist.</summary>
    void Fist(int o, float w)
    {
        if (w <= 0.01f) return; int hand = _arm[o + 2], i = o == 0 ? 0 : 2, f1 = _fing[i], f2 = _fing[i + 1]; if (f1 < 0) return; float side = SideOf(_arm[o]); var fore = (BoneW(hand) - BoneW(_arm[o + 1])).Normalized();
        var inv = _skel!.GlobalTransform.Basis.Inverse(); Point(hand, f1, (inv * fore).Normalized(), w * 0.8f); var palm = -Right3().Normalized() * side; var ax = fore.Cross(palm - fore * palm.Dot(fore)); if (ax.LengthSquared() < 1e-4f) return; ax = ax.Normalized();
        TurnBone(f1, ax, 1.35f * w); if (f2 >= 0) TurnBone(f2, ax, 1.2f * w);
    }

    static float Smooth01(float u) { u = Mathf.Clamp(u, 0, 1); return u * u * (3 - 2 * u); }
    /// <summary>The blow at that moment: a smooth curve through its keys, from the stance and back to it.</summary>
    static Key Sample(Blow b, float t, Key rest)
    {
        var m = Moves[(int)b]; int n = m.Length; Key K(int i) => i < 0 ? rest with { T = 0 } : i >= n ? rest with { T = Lasts[(int)b] } : m[i]; int k = -1; while (k < n - 1 && m[k + 1].T <= t) k++;
        Key a = K(k - 1), p = K(k), q = K(k + 1), z = K(k + 2); if (k < 0) a = p; if (k >= n - 1) z = q; float d = Mathf.Max(0.01f, q.T - p.T), u = Mathf.Clamp((t - p.T) / d, 0, 1), u2 = u * u, u3 = u2 * u;
        float C(float va, float vp, float vq, float vz) { float m0 = (vq - va) / Mathf.Max(0.01f, q.T - a.T) * d, m1 = (vz - vp) / Mathf.Max(0.01f, z.T - p.T) * d; return (2 * u3 - 3 * u2 + 1) * vp + (u3 - 2 * u2 + u) * m0 + (3 * u2 - 2 * u3) * vq + (u3 - u2) * m1; }
        return new Key(t, C(a.Yaw, p.Yaw, q.Yaw, z.Yaw), C(a.Lean, p.Lean, q.Lean, z.Lean), C(a.Dip, p.Dip, q.Dip, z.Dip), C(a.F, p.F, q.F, z.F), C(a.S, p.S, q.S, z.S), C(a.U, p.U, q.U, z.U), Mathf.Clamp(C(a.W, p.W, q.W, z.W), 0, 1));
    }

    void ApplyFight()
    {
        if (!PoseReady) return; if (!_southSet) { _southSet = true; _south = GetInstanceId() / 8 % 5 == 0; }   // (one in five leads with the right)
        long now = NowTick; int gone = (int)Mathf.Clamp(now - _posedAt, 0, 12);
        if (gone > 0) { float v = (GlobalPosition - _posedPos).Length() / gone; _still = Mathf.MoveToward(_still, v < 0.006f ? 1 : 0, 0.12f * gone); _stance = Mathf.MoveToward(_stance, now < _fightUntil ? 1 : 0, 0.085f * gone); _posedAt = now; _posedPos = GlobalPosition; }
        float t = now - _blowAt; bool blow = t < Lasts[(int)_blow]; if (PunchHold && t > Lands[(int)_blow]) { t = Lands[(int)_blow]; blow = true; }
        float w = Mathf.Max(Smooth01(_stance), blow ? Smooth01(t / 5) * Smooth01((Lasts[(int)_blow] - t) / 9) : 0);
        Vector3 f = Forward3(), r = Right3().Normalized(), up = Vector3.Up; float size = ModelScale, lead = _south ? 1 : -1, h = _blow is Blow.Jab or Blow.Hook ? lead : -lead;
        // the stance: side on, fists up, the weight between the feet, never quite still
        float bob = Mathf.Sin(now * 0.16f + GetInstanceId() % 9); var on = new Key(0, 0.45f * (h == lead ? 1 : -1), 0.09f, 0.05f + 0.008f * bob, h == lead ? 0.82f : 0.56f, 0.2f, h == lead ? 0.0f : 0.1f, 0);
        if (_blow == Blow.Butt) on = on with { F = 0, S = 0, U = 0 }; if (_blow == Blow.Shove && blow) on = on with { S = 0.28f };
        var k = blow ? Sample(_blow, t, on) : on; float yaw = k.Yaw * h; if (_blow == Blow.Shove && blow) yaw = lead * 0.45f * (1 - Smooth01(t / 7) * Smooth01((Lasts[4] - t) / 12));
        // being hit: a snap away from it, and slowly back
        float ht = now - _hurtAt, hurt = ht < 30 ? _hurtHard * (ht < 4 ? Smooth01(ht / 4) : Mathf.Pow(1 - (ht - 4) / 26, 1.7f)) : 0;

        Vector3 fr = BoneW(_leg[2]), fl = BoneW(_leg[6]); Basis br = _skel!.GetBoneGlobalPose(_leg[2]).Basis, bl = _skel.GetBoneGlobalPose(_leg[6]).Basis; float legs = Mathf.Max(w, Mathf.Min(1, hurt)) * _still, drive = Mathf.Clamp(k.Lean, -0.1f, 0.4f) * 0.45f;
        if (legs > 0.001f) ShiftBone(_hips, ((f * drive - up * k.Dip) * w + (_hurtDir * 0.07f - up * 0.02f) * hurt) * _still * size);
        TurnBone(_back, up, yaw * w); TurnBone(_back, up.Cross(f), k.Lean * w); TurnBone(_skull, up, -yaw * 0.85f * w); TurnBone(_skull, up.Cross(f), 0.1f * w);
        if (hurt > 0.001f) { TurnBone(_back, up.Cross(_hurtDir), 0.24f * hurt); TurnBone(_back, up, 0.22f * _hurtTurn * hurt); TurnBone(_skull, up.Cross(_hurtDir), 0.32f * hurt); TurnBone(_skull, up, 0.45f * _hurtTurn * hurt); }

        if (blow && _blowOn != null && IsInstanceValid(_blowOn) && t <= Lands[(int)_blow]) _punchAt = _blowOn.GlobalPosition + _blowUp;
        var mid = (BoneW(_arm[0]) + BoneW(_arm[3])) / 2; bool rifle = _rifle || Type == Kind.Guard && Autonomous && Gun != null;
        for (int o = 0; o < 6 && w > 0.001f; o += 3)
        {
            float side = SideOf(_arm[o]); bool hits = side == h || _blow is Blow.Shove or Blow.Butt; var was = BoneW(_arm[o + 2]); float arm = BoneW(_arm[o]).DistanceTo(BoneW(_arm[o + 1])) + BoneW(_arm[o + 1]).DistanceTo(was); Vector3 to, pole = up * -0.75f + r * side * 0.45f - f * 0.25f;
            if (rifle) { if (!blow) continue; to = was + (f * k.F + r * h * k.S + up * k.U) * arm; }
            else if (blow && hits)
            {
                to = mid + (f * k.F + r * side * k.S + up * k.U) * arm; var goal = _punchAt + (_blow == Blow.Shove ? r * side * 0.13f : _blow is Blow.Uppercut or Blow.Jab or Blow.Cross ? up * 0.12f : Vector3.Zero); to = to.Lerp(goal, k.W);
                if (_blow == Blow.Hook) pole = r * side + up * (0.35f * Smooth01(t / 8)) - f * 0.2f; else if (_blow == Blow.Slash) pole = r * side + up * 0.3f - f * 0.3f;
            }
            else { bool front = side == lead; to = mid + (f * (front ? 0.82f : 0.56f) + r * side * 0.2f + up * ((front ? 0.0f : 0.1f) + 0.02f * bob)) * arm; }
            if (hurt > 0) to = to.Lerp(PoseSkull + (f * 0.2f + r * side * 0.12f) * size, 0.35f * Mathf.Min(1, hurt));   // (a hand going up to it)
            Limb(_arm[o], _arm[o + 1], _arm[o + 2], was.Lerp(to, w), pole);
            if (!rifle) Fist(o, blow && _blow == Blow.Shove && hits ? w * (1 - Smooth01(t / 6) * Smooth01((Lasts[4] - t) / 10)) : w);
        }
        if (legs <= 0.001f) return;
        for (int i = 0; i < 2; i++)
        {
            int o = i * 4; float side = SideOf(_leg[o]); bool front = side == lead; var foot = i == 0 ? fr : fl;
            var to = foot + (f * (front ? 0.17f + Mathf.Max(0, drive) * 0.9f : -0.19f) + r * side * 0.05f) * size * w * _still - _hurtDir * (front ? 0 : -0.1f) * Mathf.Max(0, _hurtHard - 1) * Mathf.Min(1, hurt) * size * _still;
            FootTo(o, to, f + r * side * 0.25f, i == 0 ? br : bl);
        }
    }
}
