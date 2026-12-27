using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-049 down on one knee over a body while it works (user 2026-12-27: "give scp-049 an animation for kneeling over a dead
/// body"). scp-049.b3d has no such animation, so it is posed here on its own bones: from KneelAt on, its frame number is the
/// time into this one, which is also how a joined player gets it (they are sent the frame).
/// </summary>
public partial class Npc049
{
    const float KneelAt = 5000, KneelDown = 75, KneelLoop = 2520;

    Skeleton3D? _sk;
    int _bArm, _bHip, _bSpine, _bNeck, _bHeadA, _bHead; readonly int[,] _leg = new int[2, 4], _hand = new int[2, 4];

    bool Bones()
    {
        if (_sk != null) return true;
        foreach (var n in _obj.FindChildren("*", "Skeleton3D", true, false)) if (n is Skeleton3D s && s.FindBone("Bone_019") >= 0) { _sk = s; break; }
        if (_sk == null) return false;
        int B(string n) => _sk.FindBone(n);
        _bArm = B("Armature"); _bHip = B("Bone"); _bSpine = B("Bone_001"); _bNeck = B("Bone_012"); _bHeadA = B("Bone_018"); _bHead = B("Bone_019");
        string[,] l = { { "Bone_005", "Bone_007", "Bone_009", "Bone_011" }, { "Bone_004", "Bone_006", "Bone_008", "Bone_010" } }, h = { { "Bone_013", "Bone_014", "Bone_020", "Bone_024" }, { "Bone_016", "Bone_017", "Bone_036", "Bone_040" } };
        for (int s = 0; s < 2; s++) for (int i = 0; i < 4; i++) { _leg[s, i] = B(l[s, i]); _hand[s, i] = B(h[s, i]); }
        return true;
    }

    Vector3 At(int bone) => _sk!.GlobalTransform * _sk.GetBoneGlobalPose(bone).Origin;

    /// <summary>Turns a bone so that the line to its child points along a world direction (by w).</summary>
    void Aim(int bone, int child, Vector3 dir, float w = 1)
    {
        var inv = _sk!.GlobalTransform.Basis.Orthonormalized().Inverse();
        var g = _sk.GetBoneGlobalPose(bone);
        var now = (_sk.GetBoneGlobalPose(child).Origin - g.Origin).Normalized(); var want = (inv * dir).Normalized();
        if (now.LengthSquared() < 0.5f || want.LengthSquared() < 0.5f || now.Dot(want) < -0.9999f) return;
        var turn = Quaternion.Identity.Slerp(new Quaternion(now, want), w);
        int par = _sk.GetBoneParent(bone);
        var pq = par < 0 ? Quaternion.Identity : _sk.GetBoneGlobalPose(par).Basis.GetRotationQuaternion();
        _sk.SetBonePoseRotation(bone, (pq.Inverse() * (turn * g.Basis.GetRotationQuaternion())).Normalized());
    }

    /// <summary>Two bones to a point, the joint between them bent toward 'pole'.</summary>
    void Reach(int a, int b, int c, Vector3 to, Vector3 pole)
    {
        var pa = At(a); float l1 = pa.DistanceTo(At(b)), l2 = At(b).DistanceTo(At(c));
        var line = to - pa; float d = Mathf.Clamp(line.Length(), Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.004f); line = line.Normalized();
        float x = (l1 * l1 - l2 * l2 + d * d) / (2 * d), y = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
        var side = (pole - line * pole.Dot(line)).Normalized();
        var mid = pa + line * x + side * y;
        Aim(a, b, mid - pa); Aim(b, c, pa + line * d - At(b));
    }

    void Kneel(float t)
    {
        if (!Bones()) return;
        float s = Mathf.Clamp(t / KneelDown, 0, 1), w = s * s * (3 - 2 * s), work = Mathf.Max(0, t - KneelDown);
        // the hands and the bend come after the knee
        float s2 = Mathf.Clamp(s * 1.5f - 0.5f, 0, 1), w2 = s2 * s2 * (3 - 2 * s2);
        float Wave(float period, float phase = 0) => Mathf.Sin((work / period + phase) * Mathf.Tau) * w2;
        var f = (-GlobalBasis.Z with { Y = 0 }).Normalized(); var up = Vector3.Up;
        float floor = Mathf.Min(At(_leg[0, 3]).Y, At(_leg[1, 3]).Y) - 0.09f;
        var foot0 = At(_leg[0, 2]); var foot1 = At(_leg[1, 2]); var hip = (At(_leg[0, 0]) + At(_leg[1, 0])) / 2;
        // down with the hips
        var sinkTo = new Vector3(0, Mathf.Lerp(hip.Y, floor + 0.37f + 0.004f * Wave(140), w) - hip.Y, 0) + f * (0.04f * w);
        int par = _sk!.GetBoneParent(_bArm); var pg = par < 0 ? Transform3D.Identity : _sk.GetBoneGlobalPose(par);
        _sk.SetBonePosePosition(_bArm, _sk.GetBonePosePosition(_bArm) + (_sk.GlobalTransform.Basis * pg.Basis).Inverse() * sinkTo);
        // the first leg goes back onto its knee, toes tucked; the other foot is set down in front
        var h0 = At(_leg[0, 0]); var h1 = At(_leg[1, 0]);
        var k0 = (h0 - f * 0.31f) with { Y = floor + 0.27f }; var k1 = (h1 + f * 0.3f) with { Y = foot1.Y };
        float lift = Mathf.Sin(Mathf.Pi * w) * 0.05f;
        Reach(_leg[0, 0], _leg[0, 1], _leg[0, 2], foot0.Lerp(k0, w) + up * lift * 0.4f, f - up * 0.6f * w);
        Reach(_leg[1, 0], _leg[1, 1], _leg[1, 2], foot1.Lerp(k1, w) + up * lift, f + up * 0.4f * w);
        Aim(_leg[0, 2], _leg[0, 3], -up * 0.95f + f * 0.15f, w); Aim(_leg[1, 2], _leg[1, 3], -up * 0.9f + f * 0.4f, w);
        // bent over it, the mask down to what the hands are doing
        var r = f.Cross(up).Normalized();
        Aim(_bHip, _bSpine, up * (0.62f + 0.02f * Wave(210)) + f * 0.78f + r * 0.03f * Wave(280), w2);
        Aim(_bSpine, _bNeck, up * 0.4f + f * 0.92f + r * 0.05f * Wave(280, 0.1f), w2);
        Aim(_bHeadA, _bHead, up * (0.42f + 0.06f * Wave(360)) + f * 0.9f + r * 0.12f * Wave(504), w2);
        // one hand holds and presses, now and then lifting off for the next cut; the other draws back and forth
        float off = Mathf.Max(0, Mathf.Sin(work / 420 * Mathf.Tau) - 0.72f) / 0.28f * w2;
        for (int i = 0; i < 2; i++)
        {
            var sh = At(_hand[i, 0]); var out0 = (sh - At(_bNeck)) with { Y = 0 }; out0 = (out0 - f * out0.Dot(f)).Normalized();
            var target = (GlobalPosition + f * (0.66f + (i == 0 ? 0.05f * Wave(70) : 0.012f * Wave(105) - 0.06f * off)) + out0 * (0.085f + (i == 0 ? 0.015f * Wave(84) : 0.05f * off)))
                with { Y = floor + 0.33f + (i == 0 ? 0.012f * Wave(35) : 0.012f * Wave(105, 0.3f) + 0.16f * off) };
            Reach(_hand[i, 0], _hand[i, 1], _hand[i, 2], At(_hand[i, 2]).Lerp(target, w2), out0 * 0.9f - f * 0.35f + up * 0.35f);
            Aim(_hand[i, 2], _hand[i, 3], f * 0.55f - up * 0.75f - out0 * 0.25f, w2);
        }
    }
}
