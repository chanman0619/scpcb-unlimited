using System.Collections.Generic;
using Godot;
using ScpcbD.Formats;
using NQuat = System.Numerics.Quaternion;
using NVec3 = System.Numerics.Vector3;
using NMat = System.Numerics.Matrix4x4;

namespace ScpcbD.World;

/// <summary>
/// Poses a skinned .b3d instance at a (fractional) animation frame, like Blitz's SetAnimTime:
/// each bone's position, rotation and scale channels are interpolated separately between the
/// keys that carry that channel (clamped at the ends); a channel without keys stays at the
/// bone's rest value.
/// </summary>
public sealed class ModelAnimator
{
    sealed class Track
    {
        public (int f, NVec3 v)[] Pos = System.Array.Empty<(int, NVec3)>();
        public (int f, NVec3 v)[] Scl = System.Array.Empty<(int, NVec3)>();
        public (int f, NQuat q)[] Rot = System.Array.Empty<(int, NQuat)>();
        public ModelNode Node = null!;
    }

    readonly Skeleton3D _skeleton;
    readonly Track[] _tracks;
    public float Frame { get; private set; } = -1;
    public int FrameCount { get; }

    ModelAnimator(Skeleton3D sk, Track[] tracks, int frames) { _skeleton = sk; _tracks = tracks; FrameCount = frames; }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ModelNode, Track[]> TrackCache = new();

    /// <summary>Animator for a model instance (null if it has no skinned mesh).</summary>
    public static ModelAnimator? For(Node3D instance, ModelData data)
    {
        var (meshNode, mi) = FindSkinned(data.Root, instance);
        if (meshNode == null || mi == null) return null;
        var sk = mi.GetNodeOrNull<Skeleton3D>("Skeleton");
        if (sk == null) return null;
        // the key tracks depend only on the model data: built once per model, shared (read-only) by every instance
        // (load time 2026-12-15: ~4 ms an NPC, ~100 NPCs a game)
        if (TrackCache.TryGetValue(meshNode, out var cached)) return new ModelAnimator(sk, cached, data.AnimFrames);
        var bones = ModelBuilder.CollectBones(meshNode);
        var tracks = new Track[bones.Count];
        for (int b = 0; b < bones.Count; b++)
        {
            var n = bones[b].node;
            var t = new Track { Node = n };
            if (n.Keys != null)
            {
                var p = new List<(int, NVec3)>(); var s = new List<(int, NVec3)>(); var r = new List<(int, NQuat)>();
                foreach (var k in n.Keys)
                {
                    if (k.Position is { } kp) p.Add((k.Frame, kp));
                    if (k.Scale is { } ks) s.Add((k.Frame, ks));
                    if (k.Rotation is { } kr) r.Add((k.Frame, kr));
                }
                p.Sort((a, c) => a.Item1.CompareTo(c.Item1));
                s.Sort((a, c) => a.Item1.CompareTo(c.Item1));
                r.Sort((a, c) => a.Item1.CompareTo(c.Item1));
                t.Pos = p.ToArray(); t.Scl = s.ToArray(); t.Rot = r.ToArray();
            }
            tracks[b] = t;
        }
        TrackCache.AddOrUpdate(meshNode, tracks);
        return new ModelAnimator(sk, tracks, data.AnimFrames);
    }

    /// <summary>The model's first skinned mesh node and its instance (same naming as the builder).</summary>
    static (ModelNode?, MeshInstance3D?) FindSkinned(ModelNode n, Node3D inst)
    {
        if (inst is MeshInstance3D mi && mi.HasMeta(Sn.Of("skinned"))) return (n, mi);
        int ci = 0;
        foreach (var c in n.Children)
        {
            if (ci >= inst.GetChildCount()) break;
            if (inst.GetChild(ci) is Node3D child)
            {
                var r = FindSkinned(c, child);
                if (r.Item1 != null) return r;
            }
            ci++;
        }
        // The builder may have put the skinned node at the root.
        foreach (var c in inst.GetChildren())
            if (c is MeshInstance3D m && m.HasMeta(Sn.Of("skinned"))) return (n.Mesh != null ? n : FirstMesh(n), m);
        return (null, null);
    }

    static ModelNode? FirstMesh(ModelNode n)
    {
        if (n.Mesh != null) return n;
        foreach (var c in n.Children) { var r = FirstMesh(c); if (r != null) return r; }
        return null;
    }

    static NVec3 Sample((int f, NVec3 v)[] keys, float frame, NVec3 rest)
    {
        if (keys.Length == 0) return rest;
        if (frame <= keys[0].f) return keys[0].v;
        if (frame >= keys[^1].f) return keys[^1].v;
        int i = Upper(keys, frame);
        var (f0, v0) = keys[i - 1]; var (f1, v1) = keys[i];
        return NVec3.Lerp(v0, v1, (frame - f0) / (f1 - f0));
    }

    static NQuat Sample((int f, NQuat q)[] keys, float frame, NQuat rest)
    {
        if (keys.Length == 0) return rest;
        if (frame <= keys[0].f) return keys[0].q;
        if (frame >= keys[^1].f) return keys[^1].q;
        int lo = 0, hi = keys.Length - 1;
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (keys[mid].f <= frame) lo = mid; else hi = mid; }
        var (f0, q0) = keys[lo]; var (f1, q1) = keys[hi];
        return NQuat.Slerp(q0, q1, (frame - f0) / (f1 - f0));
    }

    static int Upper((int f, NVec3 v)[] keys, float frame)
    {
        int lo = 0, hi = keys.Length - 1;
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (keys[mid].f <= frame) lo = mid; else hi = mid; }
        return hi;
    }

    /// <summary>SetAnimTime(entity, frame).</summary>
    /// <summary>Forces the next SetFrame to pose every bone again (after bones were overridden in code).</summary>
    public void Invalidate() => Frame = -1;

    public void SetFrame(float frame)
    {
        if (frame == Frame) return;
        bool all = Frame == -1 || _scl == null; _scl ??= new Vector3[_tracks.Length]; _pos ??= new Vector3[_tracks.Length];
        Frame = frame;
        for (int b = 0; b < _tracks.Length; b++)
        {
            var t = _tracks[b];
            if (t.Pos.Length == 0 && t.Rot.Length == 0 && t.Scl.Length == 0) continue;
            // (asked of the engine only where there's no key to take it from: 2026-12-28)
            var pos = Sample(t.Pos, frame, t.Pos.Length == 0 ? t.Node.Position : default);
            var scl = Sample(t.Scl, frame, t.Scl.Length == 0 ? t.Node.Scale : default);
            var rot = Sample(t.Rot, frame, t.Rot.Length == 0 ? t.Node.Rotation : default);
            var local = NMat.CreateScale(scl) * NMat.CreateFromQuaternion(rot) * NMat.CreateTranslation(pos);
            var g = ModelBuilder.Conv(local);
            // (written only when it changes: most bones only ever turn. Code that moves a bone itself calls Invalidate after)
            if (all || g.Origin != _pos[b]) { _pos[b] = g.Origin; _skeleton.SetBonePosePosition(b, g.Origin); }
            _skeleton.SetBonePoseRotation(b, g.Basis.GetRotationQuaternion());
            var sc = g.Basis.Scale; if (all || !sc.IsEqualApprox(_scl[b])) { _scl[b] = sc; _skeleton.SetBonePoseScale(b, sc); }   // hardly any animation scales a bone
        }
    }
    Vector3[]? _scl, _pos;
}
