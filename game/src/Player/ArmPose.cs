using Godot;

namespace ScpcbD.Player;

/// <summary>Both hands of a Class-D or clerk body brought to something held in front of the chest (two bones and a point to
/// reach: shoulder, elbow, wrist), after the animation frame has been set.</summary>
public sealed class ArmPose
{
    readonly Skeleton3D _sk; readonly int[] _r, _l; readonly int _head;
    ArmPose(Skeleton3D sk, int[] r, int[] l, int head) { _sk = sk; _r = r; _l = l; _head = head; }

    public static ArmPose? For(Node3D model)
    {
        if (model.FindChildren("*", "Skeleton3D", true, false) is not { Count: > 0 } all || all[0] is not Skeleton3D sk) return null;
        int B(string end) { for (int i = 0; i < sk.GetBoneCount(); i++) if (sk.GetBoneName(i).EndsWith(end, System.StringComparison.OrdinalIgnoreCase)) return i; return -1; }
        int[] Arm(string s) => new[] { B(s + "_UpperArm"), B(s + "_Forearm"), B(s + "_Hand"), B(s + "_Finger0") };
        var r = Arm("R"); var l = Arm("L");
        for (int i = 0; i < 3; i++) if (r[i] < 0 || l[i] < 0) return null;
        return new ArmPose(sk, r, l, B("_Head"));
    }

    Vector3 At(int b) => (_sk.GlobalTransform * _sk.GetBoneGlobalPose(b)).Origin;

    /// <summary>A bone turned so the line to <paramref name="child"/> points along <paramref name="dir"/> (world).</summary>
    void Point(int b, int child, Vector3 dir)
    {
        dir = _sk.GlobalBasis.Orthonormalized().Inverse() * dir;
        var gb = _sk.GetBoneGlobalPose(b); var cur = _sk.GetBoneGlobalPose(child).Origin - gb.Origin;
        if (cur.LengthSquared() < 1e-10f || dir.LengthSquared() < 1e-10f) return;
        Turn(b, new Basis(new Quaternion(cur.Normalized(), dir.Normalized())));
    }
    void Turn(int b, Basis by)
    {
        int p = _sk.GetBoneParent(b); var gp = p >= 0 ? _sk.GetBoneGlobalPose(p).Basis : Basis.Identity;
        _sk.SetBonePoseRotation(b, (gp.Inverse() * (by * _sk.GetBoneGlobalPose(b).Basis)).GetRotationQuaternion());
    }

    void Reach(int[] a, Vector3 to, Vector3 bend, Vector3 fingers)
    {
        var s = At(a[0]); float u = s.DistanceTo(At(a[1])), f = At(a[1]).DistanceTo(At(a[2]));
        var d = to - s; float n = Mathf.Clamp(d.Length(), Mathf.Abs(u - f) + 0.01f, (u + f) * 0.985f); d = d.Normalized();
        float along = (u * u - f * f + n * n) / (2 * n), off = Mathf.Sqrt(Mathf.Max(0, u * u - along * along));
        var side = (bend - d * bend.Dot(d)).Normalized();
        Point(a[0], a[1], d * along + side * off);
        Point(a[1], a[2], s + d * n - At(a[1]));
        if (a[3] >= 0) Point(a[2], a[3], fingers);
    }

    /// <summary>Sits the body: thighs forward, shins down to the foot ring. Returns the height (world) of its hips.</summary>
    public float Sit(float yaw)
    {
        var f = -new Basis(Vector3.Up, yaw).Z; float hip = 0;
        foreach (var s in new[] { "L", "R" })
        {
            int B(string end) { for (int i = 0; i < _sk.GetBoneCount(); i++) if (_sk.GetBoneName(i).EndsWith(s + end, System.StringComparison.OrdinalIgnoreCase)) return i; return -1; }
            int th = B("_Thigh"), ca = B("_Calf"), fo = B("_Foot"); if (th < 0 || ca < 0 || fo < 0) continue;
            hip = At(th).Y; Point(th, ca, f + Vector3.Down * 0.22f); Point(ca, fo, Vector3.Down - f * 0.1f);
        }
        return hip;
    }

    /// <summary>Holds something <paramref name="wide"/> metres across in both hands before the chest, eyes down on it.
    /// Returns where its middle goes. <paramref name="yaw"/>: the way the body faces.</summary>
    public Transform3D Hold(float yaw, float wide)
    {
        var b = new Basis(Vector3.Up, yaw); var f = -b.Z; var r = b.X;
        float arm = At(_r[0]).DistanceTo(At(_r[1])) + At(_r[1]).DistanceTo(At(_r[2]));
        var mid = (At(_r[0]) + At(_l[0])) / 2 + f * arm * 0.56f + Vector3.Down * arm * 0.55f;
        if ((At(_r[0]) - At(_l[0])).Dot(r) < 0) r = -r;   // (the model's sides are mirrored)
        Reach(_r, mid + r * wide / 2 - f * 0.02f, Vector3.Down + r * 0.55f - f * 0.2f, f * 0.9f - r * 0.12f + Vector3.Up * 0.25f);
        Reach(_l, mid - r * wide / 2 - f * 0.02f, Vector3.Down - r * 0.55f - f * 0.2f, f * 0.9f + r * 0.12f + Vector3.Up * 0.25f);
        if (_head >= 0) Turn(_head, new Basis((_sk.GlobalBasis.Orthonormalized().Inverse() * -b.X).Normalized(), 0.38f));
        return new Transform3D(b * new Basis(Vector3.Right, 0.5f), mid);
    }
}
