using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// Somebody dead who gets up again (user 2026-12-30: "the body should fall and raise from the same corpse, this effect should be on any corpse
/// that is raised from the dead"). SCP-049-2, SCP-088-1 and SCP-008-1 move as CB's zombie models move, but what's seen is the one who died: their own
/// body, clothes and face. The zombie's own model is there unseen, animated as always; this carries its movement over, bone by bone, to a body with
/// another skeleton. It begins as the corpse lies, to the finger, and gets up out of that.
/// The two strings (who it was; how they lay) are plain public fields of the NPC, so saves and co-op have them without more ado.
/// </summary>
public sealed class RisenBody
{
    const float K = Units.BlitzToMeters;
    static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
    static readonly bool Log = Array.IndexOf(CmdArgs.All, "--annexlog") >= 0 || Array.IndexOf(CmdArgs.All, "--risenlog") >= 0;

    // ---------------------------------------------------------------- the two strings

    /// <summary>Who it was: type|model|texture|skin|number|what death has done to them (a <see cref="Skins"/> name). MTF soldiers are type 9.</summary>
    public static string LookOf(Node3D body, string skin) => body switch
    {
        NpcHuman h => $"{h.Look}|{h.DNumber}|{skin}",
        NpcMtf => $"9|GFX\\npcs\\MTF2.b3d||||{skin}",
        _ => "",
    };
    /// <summary>How they lie: the animation frame their body is at, and where the model is.</summary>
    public static string LieOf(Node3D body) => body switch
    {
        NpcHuman h when h.BodyNode is { } o => Lie(h.Frame, o.GlobalTransform),
        NpcMtf m when m.BodyNode is { } o => Lie(m.Frame, o.GlobalTransform),
        _ => "",
    };
    public static string Lie(float frame, Transform3D t) => string.Join(";", new[] { frame, t.Basis.X.X, t.Basis.X.Y, t.Basis.X.Z, t.Basis.Y.X, t.Basis.Y.Y, t.Basis.Y.Z, t.Basis.Z.X, t.Basis.Z.Y, t.Basis.Z.Z, t.Origin.X, t.Origin.Y, t.Origin.Z }.Select(v => v.ToString("R", Ci)));

    // ---------------------------------------------------------------- the parts of a body

    internal enum P { Hips, Spine, Chest, Neck, Head, ClavL, ArmL, ForeL, HandL, ClavR, ArmR, ForeR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR }
    internal const int N = 19;
    static readonly string[][] Names =
    {
        new[] { "bip01_pelvis", "torso", "hips", "pelvis" }, new[] { "bip01_spine", "spine" }, new[] { "bip01_spine2", "chest", "spine2" }, new[] { "bip01_neck", "neck" }, new[] { "bip01_head", "head" },
        new[] { "bip01_l_clavicle", "shoulder_l", "shoulder.l" }, new[] { "bip01_l_upperarm", "upper_arm_l", "upper arm.l", "upper_arm.l" }, new[] { "bip01_l_forearm", "forearm_l", "lower arm.l", "forearm.l" }, new[] { "bip01_l_hand", "hand_l", "hand.l" },
        new[] { "bip01_r_clavicle", "shoulder_r", "shoulder.r" }, new[] { "bip01_r_upperarm", "upper_arm_r", "upper arm.r", "upper_arm.r" }, new[] { "bip01_r_forearm", "forearm_r", "lower arm.r", "forearm.r" }, new[] { "bip01_r_hand", "hand_r", "hand.r" },
        new[] { "bip01_l_thigh", "thigh_l", "upper leg.l", "thigh.l" }, new[] { "bip01_l_calf", "shin_l", "lower leg.l", "shin.l" }, new[] { "bip01_l_foot", "foot_l", "foot.l" },
        new[] { "bip01_r_thigh", "thigh_r", "upper leg.r", "thigh.r" }, new[] { "bip01_r_calf", "shin_r", "lower leg.r", "shin.r" }, new[] { "bip01_r_foot", "foot_r", "foot.r" },
    };
    static readonly string[][] Toes = { new[] { "bip01_l_toe0", "toe_l", "toes.l", "toe.l" }, new[] { "bip01_r_toe0", "toe_r", "toes.r", "toe.r" } };
    static readonly string[][] Fingers = { new[] { "bip01_l_finger0", "f_middle_01_l", "fingers01.l", "finger.l" }, new[] { "bip01_r_finger0", "f_middle_01_r", "fingers01.r", "finger.r" } };
    /// <summary>What each part hangs on, whatever the skeleton says (Bip01's arms hang on its neck and its thighs on its spine; the guard's feet on controls of their own).</summary>
    internal static readonly int[] Hangs = { -1, 0, 1, 2, 3, 2, 5, 6, 7, 2, 9, 10, 11, 0, 13, 14, 0, 16, 17 };

    /// <summary>A skeleton stood up straight and measured: which bone is which part, and how each part is turned (a frame: along it, and its front).</summary>
    internal sealed class Rig
    {
        public Skeleton3D Sk = null!; public int[] Bone = new int[N], Parent = null!, Order = null!; public Basis[] Frame = new Basis[N]; public Transform3D[] Ref = null!, RefLocal = null!; public float HipH, Floor; public Vector3 Front; public Basis Rot; /* where each part's joint is, in the carrier's space */ public readonly Vector3[] At = new Vector3[N]; public bool Mirror;
        static int Find(Dictionary<string, int> at, string[] keys) { foreach (var k in keys) if (at.TryGetValue(k, out int b)) return b; return -1; }

        /// <param name="rel">the skeleton in its carrier's space</param>
        /// <param name="floor">the floor's height there</param>
        public static Rig? Measure(Skeleton3D sk, Transform3D rel, float floor)
        {
            var r = new Rig { Sk = sk }; int n = sk.GetBoneCount(); r.Parent = new int[n]; r.Ref = new Transform3D[n]; r.RefLocal = new Transform3D[n]; var at = new Dictionary<string, int>();
            for (int b = 0; b < n; b++) { r.Parent[b] = sk.GetBoneParent(b); r.RefLocal[b] = sk.GetBonePose(b); at.TryAdd(sk.GetBoneName(b).ToString().ToLowerInvariant(), b); }
            var done = new bool[n]; var order = new List<int>(n); void Go(int b) { if (done[b]) return; done[b] = true; if (r.Parent[b] >= 0) Go(r.Parent[b]); order.Add(b); } for (int b = 0; b < n; b++) Go(b); r.Order = order.ToArray();
            foreach (int b in r.Order) r.Ref[b] = r.Parent[b] < 0 ? r.RefLocal[b] : r.Ref[r.Parent[b]] * r.RefLocal[b];
            for (int i = 0; i < N; i++) r.Bone[i] = Find(at, Names[i]);
            // (each part after the one it hangs on: the guard's feet come before his shins in his own skeleton)
            var hang = new int[n]; Array.Fill(hang, -1); for (int i = 1; i < N; i++) if (r.Bone[i] >= 0) { int u = Hangs[i]; while (u > 0 && r.Bone[u] < 0) u = Hangs[u]; hang[r.Bone[i]] = r.Bone[u]; }
            Array.Clear(done); order.Clear(); void Go2(int b) { if (b < 0 || done[b]) return; done[b] = true; Go2(r.Parent[b]); Go2(hang[b]); order.Add(b); } for (int b = 0; b < n; b++) Go2(b); r.Order = order.ToArray();
            Vector3 A(int b) => rel * r.Ref[b].Origin; int[] B = r.Bone; int toeL = Find(at, Toes[0]), toeR = Find(at, Toes[1]), finL = Find(at, Fingers[0]), finR = Find(at, Fingers[1]);
            foreach (P p in new[] { P.Hips, P.Neck, P.Head, P.ArmL, P.ForeL, P.HandL, P.ArmR, P.ForeR, P.HandR, P.ThighL, P.ShinL, P.FootL, P.ThighR, P.ShinR, P.FootR }) if (B[(int)p] < 0) { GD.Print($"[risen] no {p} in {string.Join(",", at.Keys.Take(60))}"); return null; }
            // which way it faces: heel to toe, both feet
            var f = Vector3.Zero; if (toeL >= 0) f += A(toeL) - A(B[(int)P.FootL]); if (toeR >= 0) f += A(toeR) - A(B[(int)P.FootR]); f.Y = 0;
            var across = (A(B[(int)P.ArmL]) - A(B[(int)P.ArmR])) with { Y = 0 }; if (f.LengthSquared() < 1e-8f) f = across.Cross(Vector3.Up); f = f.Normalized(); r.Front = f;
            r.Mirror = across.Dot(Vector3.Up.Cross(f)) < 0;   // (the converted models: the bone called L can be on the body's right)
            Vector3 hips = (A(B[(int)P.ThighL]) + A(B[(int)P.ThighR])) / 2, neck = A(B[(int)P.Neck]); r.HipH = hips.Y - floor;
            Basis F(Vector3 d, Vector3 front) { var y = d.Normalized(); var z = (front - y * front.Dot(y)).Normalized(); return new Basis(y.Cross(z), y, z); }
            Vector3 To(P a, P b) => A(B[(int)b]) - A(B[(int)a]); var trunk = neck - hips;
            Basis Of(P p) => p switch
            {
                P.Hips or P.Spine or P.Chest or P.ClavL or P.ClavR => F(trunk, f), P.Neck => F(To(P.Neck, P.Head) + Vector3.Up * 0.02f, f), P.Head => F(Vector3.Up, f),
                P.ArmL => F(To(P.ArmL, P.ForeL), f), P.ArmR => F(To(P.ArmR, P.ForeR), f), P.ForeL => F(To(P.ForeL, P.HandL), f), P.ForeR => F(To(P.ForeR, P.HandR), f),
                P.HandL => finL < 0 ? F(To(P.ForeL, P.HandL), f) : F(A(finL) - A(B[(int)P.HandL]), f), P.HandR => finR < 0 ? F(To(P.ForeR, P.HandR), f) : F(A(finR) - A(B[(int)P.HandR]), f),
                P.ThighL => F(To(P.ThighL, P.ShinL), f), P.ThighR => F(To(P.ThighR, P.ShinR), f), P.ShinL => F(To(P.ShinL, P.FootL), f), P.ShinR => F(To(P.ShinR, P.FootR), f), _ => F(f, Vector3.Up),
            };
            for (int i = 0; i < N; i++) { r.Frame[i] = Of((P)i); if (B[i] >= 0) r.At[i] = A(B[i]); } r.Floor = floor; r.Rot = rel.Basis.Orthonormalized();
            return r;
        }

        int[]? _part;
        /// <summary>Puts a body getting up on this skeleton, which stands at <paramref name="sk"/>; the bones between the parts go from how they lay to how they stand (k).</summary>
        public void Write(GetUp g, Transform3D sk, Transform3D[] lay, float k, Transform3D[] o)
        {
            if (_part == null) { _part = new int[Parent.Length]; Array.Fill(_part, -1); for (int i = 0; i < N; i++) if (Bone[i] >= 0) _part[Bone[i]] = i; }
            var inv = sk.Basis.Orthonormalized().Inverse(); var si = sk.AffineInverse(); var at = new Vector3[N]; var mid = (At[(int)P.ThighL] + At[(int)P.ThighR]) / 2;
            foreach (int b in Order)
            {
                int par = Parent[b], i = _part[b];
                if (i < 0) { var l = new Transform3D(new Basis(lay[b].Basis.Orthonormalized().GetRotationQuaternion().Slerp(RefLocal[b].Basis.Orthonormalized().GetRotationQuaternion(), k)).Scaled(RefLocal[b].Basis.Scale), lay[b].Origin.Lerp(RefLocal[b].Origin, k)); o[b] = par < 0 ? l : o[par] * l; }
                else
                {
                    int up = Hangs[i]; while (up > 0 && Bone[up] < 0) up = Hangs[up]; at[i] = i == 0 ? g.HipsAt + g.Turn[0] * (At[0] - mid) : at[up] + g.Turn[up] * (At[i] - At[up]);
                    o[b] = new Transform3D(inv * g.Turn[i] * Rot * Ref[b].Basis, si * at[i]);
                }
                var w = par < 0 ? o[b] : o[par].AffineInverse() * o[b]; Sk.SetBonePosePosition(b, w.Origin); Sk.SetBonePoseRotation(b, w.Basis.Orthonormalized().GetRotationQuaternion());
            }
        }
    }

    // ---------------------------------------------------------------- making it

    readonly Node3D _host, _drv; readonly Rig _d, _h; readonly Skeleton3D _dsk; public readonly Node3D Model; readonly Transform3D _hRel; readonly Basis _hRot; readonly float _floor;
    readonly int[] _part, _from = new int[N];   // bone -> part of the person; and which of the zombie's parts moves each
    readonly Transform3D[] _g; readonly Basis[] _dRefInv = new Basis[N]; readonly float _lie0, _lie1, _end; readonly Transform3D[]? _start; readonly Transform3D _startRel; bool _up;

    static Transform3D Rel(Node3D n, Node3D top) { var t = Transform3D.Identity; for (Node? c = n; c is Node3D c3 && c3 != top; c = c.GetParent()) t = c3.Transform * t; return t; }
    static Skeleton3D? Skel(Node n) => n as Skeleton3D ?? n.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() as Skeleton3D;

    /// <summary>Puts <paramref name="look"/>'s body on an NPC whose own model (driver) is animated by <paramref name="anim"/>; that one is no longer drawn.</summary>
    /// <param name="stand">a frame of the zombie's where it stands</param>
    /// <param name="lie0">from here ..</param><param name="lie1">.. to here in its getting up, the corpse's pose turns into the zombie's</param><param name="end">the last frame of getting up</param>
    public static RisenBody? Make(Node3D host, Node3D driver, ModelAnimator anim, string look, string lie, float stand, float lie0, float lie1, float end)
    {
        float lying = 0; var p = look.Split('|'); if (p.Length < 6 || p[1] == "" || !int.TryParse(p[0], out int type)) return null;
        try
        {
            var model = Dress(type, p[1], p[2], p[3], p[4], p[5], out var hum, out var pall); if (model == null || hum == null) return null; host.AddChild(model); model.Name = "Risen"; model.Position = new Vector3(0, driver.Position.Y, 0);
            var hs = Skel(model); var ds = Skel(driver); if (hs == null || ds == null) { model.QueueFree(); return null; }
            Transform3D[]? start = null; Transform3D rel = Transform3D.Identity;
            if (lie != "" && lie.Split(';').Select(v => float.Parse(v, Ci)).ToArray() is { Length: 13 } l)
            {
                hum.SetFrame(l[0]); lying = l[11]; int n = hs.GetBoneCount(); start = new Transform3D[n]; for (int b = 0; b < n; b++) start[b] = hs.GetBonePose(b);
                rel = new Transform3D(new Basis(new Vector3(l[1], l[2], l[3]), new Vector3(l[4], l[5], l[6]), new Vector3(l[7], l[8], l[9])), new Vector3(l[10], l[11], l[12])) * Rel(hs, model);
            }
            hum.SetFrame(type is 2 ? 77 : type is 9 ? 962 : 210); float was = anim.Frame; anim.SetFrame(stand); float floor = driver.Position.Y;
            var h = Rig.Measure(hs, Rel(hs, host), floor); var d = Rig.Measure(ds, Rel(ds, host), floor); anim.Invalidate(); if (was >= 0) anim.SetFrame(was);
            if (h == null || d == null) { model.QueueFree(); return null; }
            var r = new RisenBody(host, driver, model, h, d, floor, start, rel, lie0, lie1, end) { _pall = pall, _floorY = lying };
            foreach (var n in driver.FindChildren("*", "GeometryInstance3D", true, false).Prepend(driver)) if (n is GeometryInstance3D gi) gi.Layers = 0;
            if (Log) GD.Print($"[risen] {host.Name}: {look} (hips {h.HipH:0.00} m, the zombie's {d.HipH:0.00}; facing {h.Front:0.0} / {d.Front:0.0}, mirrored {h.Mirror} / {d.Mirror}) from {(start == null ? "nothing" : "a body")}");
            return r;
        }
        catch (Exception e) { GD.Print($"[risen] {host.Name}: {look}: {e.Message}"); return null; }
    }

    RisenBody(Node3D host, Node3D drv, Node3D model, Rig h, Rig d, float floor, Transform3D[]? start, Transform3D startRel, float lie0, float lie1, float end)
    {
        _host = host; _drv = drv; Model = model; _h = h; _d = d; _dsk = d.Sk; _floor = floor; _start = start; _startRel = startRel; _lie0 = lie0; _lie1 = lie1; _end = end; _hRel = Rel(h.Sk, host); _hRot = _hRel.Basis.Orthonormalized();
        var dRot = Rel(_dsk, host).Basis.Orthonormalized(); _part = Enumerable.Repeat(-1, h.Parent.Length).ToArray(); _g = new Transform3D[h.Parent.Length];
        for (int i = 0; i < N; i++)
        {
            if (h.Bone[i] >= 0) _part[h.Bone[i]] = i; int j = i;
            if (h.Mirror != d.Mirror) j = (P)i switch { P.ClavL or P.ArmL or P.ForeL or P.HandL => i + 4, P.ClavR or P.ArmR or P.ForeR or P.HandR => i - 4, P.ThighL or P.ShinL or P.FootL => i + 3, P.ThighR or P.ShinR or P.FootR => i - 3, _ => i };
            if (d.Bone[j] < 0) j = (P)i is P.Spine ? (int)P.Hips : (int)P.Chest; if (d.Bone[j] < 0) j = (int)P.Hips; _from[i] = j;
            // the zombie's bone, undone from where it stood: what's left is the part's own frame turning with it
            _dRefInv[i] = (dRot * d.Ref[d.Bone[j]].Basis.Orthonormalized()).Inverse() * d.Frame[j] * h.Frame[i].Inverse();
        }
        for (int s = 0; s < 2 && start != null; s++) { }
        _sg = new Transform3D[h.Parent.Length]; if (start != null) foreach (int b in h.Order) _sg[b] = h.Parent[b] < 0 ? start[b] : _sg[h.Parent[b]] * start[b];
    }
    float _floorY; readonly Transform3D[] _sg; GetUp? _rise; int _fade; readonly Basis[] _was = new Basis[N]; Vector3 _wasHips; const int FadeFor = 34;
    /// <summary>How a body lies (a skeleton's pose in the world), for <see cref="GetUp"/>.</summary>
    internal static GetUp RiseOf(Rig h, Transform3D sk, Func<int, Transform3D> bone, float floor, Node3D? host, bool dead, int seed)
    {
        var t = new Basis[N]; var at = new Vector3[N]; var sr = sk.Basis.Orthonormalized(); var hr = h.Rot.Inverse();
        for (int i = 0; i < N; i++) { int b = h.Bone[i]; if (b < 0) { t[i] = Basis.Identity; continue; } var g = bone(b); t[i] = (sr * g.Basis.Orthonormalized() * h.Ref[b].Basis.Orthonormalized().Inverse() * hr).Orthonormalized(); at[i] = sk * g.Origin; }
        for (int i = 1; i < N; i++) if (h.Bone[i] < 0) { int u = Hangs[i]; while (u > 0 && h.Bone[u] < 0) u = Hangs[u]; t[i] = t[u]; at[i] = at[u]; }
        float Room(Vector3 a, Vector3 d) { if (host == null || !host.IsInsideTree() || host.GetWorld3D()?.DirectSpaceState is not { } sp) return 9; var hit = sp.IntersectRay(ScpcbD.Core.Ray.Q(a, a + d * 1.2f, 1)); return hit.Count == 0 ? 9 : a.DistanceTo((Vector3)hit["position"]); }
        return new GetUp(h, t, at, floor, Room, dead, seed);
    }
    ShaderMaterial? _pall; float _shown = -1;

    /// <summary>The bones above and between the parts keep how they stood; the parts turn as the zombie's do, each about where it joins the one it hangs on.</summary>
    public void Pose(float frame, bool dead = false)
    {
        if (!GodotObject.IsInstanceValid(Model)) return; if (frame < _lie0 || frame >= _end || dead) _up = true;
        float k = _up || _start == null ? 1 : Mathf.SmoothStep(0, 1, Mathf.Clamp((frame - _lie0) / (_lie1 - _lie0), 0, 1));
        float u = _up ? 1 : Mathf.Clamp((frame - _lie0) / (_end - _lie0), 0, 1); if (!_up && _start != null && _rise == null) _rise = RiseOf(_h, _startRel, b => _sg[b], FloorAt, _host, true, (int)(_startRel.Origin.X * 31) ^ (int)(_startRel.Origin.Z * 57));
        bool rising = !_up && _rise != null; if (rising) { _rise!.Solve(u); k = Mathf.SmoothStep(0, 1, Mathf.Clamp(u / 0.3f, 0, 1)); _fade = FadeFor; } else if (_fade > 0) _fade--;
        float drive = rising ? Mathf.SmoothStep(0, 1, Mathf.Clamp((u - 0.84f) / 0.16f, 0, 1)) : 1, fade = rising || _fade <= 0 ? 1 : Mathf.SmoothStep(0, 1, 1 - _fade / (float)FadeFor); var hostInv = _host.GlobalBasis.Orthonormalized().Inverse();
        // what death has done to them comes over them as they lie there, not at once
        float pw = _up || _start == null ? 1 : Mathf.Clamp((frame - _lie0) / (_lie1 - _lie0), 0, 1); if (_pall != null && Mathf.Abs(pw - _shown) > 0.004f) { _shown = pw; _pall.SetShaderParameter("power", pw); }
        var dRel = Rel(_dsk, _host); var dRot = dRel.Basis.Orthonormalized(); var inv = _hRot.Inverse(); var sk = _h.Sk; int hipB = _h.Bone[0];
        Vector3 Drv(int part) => dRel * _dsk.GetBoneGlobalPose(_d.Bone[part]).Origin;
        var hips = (Drv((int)P.ThighL) + Drv((int)P.ThighR)) / 2; hips.Y = _floor + (hips.Y - _floor) * _h.HipH / _d.HipH; var refHips = (_h.Ref[_h.Bone[(int)P.ThighL]].Origin + _h.Ref[_h.Bone[(int)P.ThighR]].Origin) / 2;
        if (rising) hips = (_host.GlobalTransform.AffineInverse() * _rise!.HipsAt).Lerp(hips, drive); else if (fade < 1) hips = _wasHips.Lerp(hips, fade); if (rising) _wasHips = hips;
        var turn = _turn; float low = 1e9f; var hrInv = _hRel.AffineInverse();
        foreach (int b in _h.Order)
        {
            int par = _h.Parent[b], part = _part[b]; var local = k < 1 && part < 0 ? new Transform3D(_start![b].Basis.Orthonormalized().Slerp(_h.RefLocal[b].Basis.Orthonormalized(), k).Scaled(_h.RefLocal[b].Basis.Scale), _start[b].Origin.Lerp(_h.RefLocal[b].Origin, k)) : _h.RefLocal[b];
            if (part < 0) { _g[b] = par < 0 ? local : _g[par] * local; continue; }
            var now = (inv * (dRot * _dsk.GetBoneGlobalPose(_d.Bone[_from[part]]).Basis.Orthonormalized() * _dRefInv[part]) * _hRot).Orthonormalized();
            if (rising) { if (drive < 1) now = new Basis((inv * hostInv * _rise!.Turn[part] * _hRot).Orthonormalized().GetRotationQuaternion().Slerp(now.GetRotationQuaternion(), drive)); _was[part] = now; }
            else if (fade < 1) now = new Basis(_was[part].GetRotationQuaternion().Slerp(now.GetRotationQuaternion(), fade));
            turn[part] = now; Vector3 at;
            if (part == 0)
            {
                at = hrInv * hips;
                at -= now * (refHips - _h.Ref[b].Origin);
            }
            else { int up = Hangs[part]; while (up > 0 && _h.Bone[up] < 0) up = Hangs[up]; int ub = _h.Bone[up]; at = _g[ub].Origin + turn[up] * (_h.Ref[b].Origin - _h.Ref[ub].Origin); }
            _g[b] = new Transform3D(now * _h.Ref[b].Basis, at); low = Mathf.Min(low, (_hRel * at).Y - (part is (int)P.FootL or (int)P.FootR ? 0.05f : 0.07f));
        }
        // nothing of it goes through the floor
        var lift = !rising && low >= -1e8f || low < _floor - 0.12f ? hrInv.Basis * new Vector3(0, Mathf.Max(0, _floor - low) * drive, 0) : Vector3.Zero;
        foreach (int b in _h.Order)
        {
            int par = _h.Parent[b]; var g = _g[b]; if (_part[b] < 0 && par < 0) continue; if (_part[b] < 0 && k >= 1 && _set) continue;
            var l = (par < 0 ? Transform3D.Identity : _g[par]).AffineInverse() * g; if (b == hipB) l.Origin += (par < 0 ? Basis.Identity : _g[par].Basis.Inverse()) * lift;
            sk.SetBonePosePosition(b, l.Origin); sk.SetBonePoseRotation(b, l.Basis.Orthonormalized().GetRotationQuaternion()); if (!_set) sk.SetBonePoseScale(b, l.Basis.Scale);
        }
        _set = k >= 1;
    }
    bool _set; readonly Basis[] _turn = new Basis[N];

    internal static float? TestFloor; float FloorAt => TestFloor ?? _floorY;
    /// <summary>Where its carrier has to be, and how far round (degrees), for the zombie to stand where this body will get to its feet. Null: there's no corpse.</summary>
    public (float yaw, Vector3 at)? Over(float floorY)
    {
        if (_start == null) return null; _floorY = floorY; _rise = RiseOf(_h, _startRel, b => _sg[b], floorY, _host, true, (int)(_startRel.Origin.X * 31) ^ (int)(_startRel.Origin.Z * 57)); var f = _rise.Face; if (Log) GD.Print($"[risen] {_host.Name}: off their {_rise.How}");
        float y = Mathf.Atan2(f.X, f.Z) - Mathf.Atan2(_d.Front.X, _d.Front.Z); var mid = (_d.At[(int)P.ThighL] + _d.At[(int)P.ThighR]) / 2; var o = new Basis(Vector3.Up, y) * mid; return (Mathf.RadToDeg(y), new Vector3(_rise.Spot.X - o.X, 0, _rise.Spot.Z - o.Z));
    }
    /// <summary>Test: how far the drawn body's hips are from the corpse's.</summary>
    public string Gap() { var a = _h.Sk.GlobalTransform * _h.Sk.GetBoneGlobalPose(_h.Bone[(int)P.Head]).Origin; if (_start == null) return $"head {a:0.00}"; var s = _startRel * _sg[_h.Bone[(int)P.Head]].Origin; return $"head {a:0.00} was {s:0.00}, {a.DistanceTo(s):0.00} m"; }

    // ---------------------------------------------------------------- the body itself

    static Node3D? Dress(int type, string path, string tex, string skin, string number, string dead, out ModelAnimator? anim, out ShaderMaterial? pall)
    {
        anim = null; pall = null; var abs = GamePaths.Resolve(path); var o = ModelBuilder.Instantiate(abs); if (o == null || ModelBuilder.GetData(abs) is not { } data) return null;
        NpcHuman.DressBody(o, type, path, tex, skin, number); anim = ModelAnimator.For(o, data);
        o.Basis = type == 9 ? ModelBuilder.BlitzEuler(-90, 0, 0).Scaled(Vector3.One * (0.29f / 2.5f) * K) : new Basis(Vector3.Up, Mathf.Pi).Scaled(o.Scale);
        var m = pall = Skins.For(dead); foreach (var n in o.FindChildren("*", "MeshInstance3D", true, false).Prepend(o)) if (n is MeshInstance3D mi) { mi.MaterialOverlay = m; mi.ExtraCullMargin = 1; }
        return o;
    }

    /// <summary>What it does to a face: laid over the clothes and the skin alike.</summary>
    static class Skins
    {
        static Shader? _s;
        const string Code = @"shader_type spatial; render_mode unshaded, blend_mul, depth_draw_never, shadows_disabled;
uniform vec3 tone = vec3(0.8); uniform vec3 blot = vec3(0.5); uniform float amount = 0.5; uniform float scaled = 0.0; uniform float power = 1.0; uniform sampler2D hide : source_color, repeat_enable;
float h(vec2 p){ return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); } float n(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h(i), h(i + vec2(1, 0)), f.x), mix(h(i + vec2(0, 1)), h(i + vec2(1, 1)), f.x), f.y); }
void fragment(){ float b = 0.6 * n(UV * 9.0) + 0.3 * n(UV * 23.0 + 4.0) + 0.1 * n(UV * 61.0); vec3 c = mix(tone, blot, smoothstep(0.45, 0.72, b) * amount); if (scaled > 0.0) { vec3 t = texture(hide, UV * 2.0).rgb; c *= mix(vec3(1.0), clamp(t * 2.6, 0.0, 1.15), scaled * smoothstep(0.3, 0.55, b + 0.12)); } ALBEDO = mix(vec3(1.0), c, smoothstep(0.0, 0.35, power * 1.35 - 0.35 * b * 2.0)); }";
        public static ShaderMaterial? For(string name)
        {
            if (name == "") return null;
            var s = new ShaderMaterial { Shader = _s ??= new Shader { Code = Code } }; void Set(Color tone, Color blot, float amount, float scaled = 0) { s.SetShaderParameter("tone", new Vector3(tone.R, tone.G, tone.B)); s.SetShaderParameter("blot", new Vector3(blot.R, blot.G, blot.B)); s.SetShaderParameter("amount", amount); s.SetShaderParameter("scaled", scaled); }
            switch (name)
            {
                case "scales": Set(new(0.74f, 0.82f, 0.66f), new(0.5f, 0.56f, 0.42f), 0.55f, 0.75f); s.SetShaderParameter("hide", TextureCache.Load(ScpcbD.Annex.AnnexMesh.AssetPath("skin088.png"))); break;   // SCP-088-1
                case "sick": Set(new(0.84f, 0.7f, 0.62f), new(0.5f, 0.2f, 0.17f), 0.85f); break;   // SCP-008-1
                case "soil": Set(new(0.62f, 0.55f, 0.45f), new(0.34f, 0.27f, 0.2f), 0.9f); break;   // SCP-124-1
                default: Set(new(0.76f, 0.8f, 0.76f), new(0.5f, 0.46f, 0.5f), 0.75f); break;   // SCP-049-2
            }
            return s;
        }
    }
}
