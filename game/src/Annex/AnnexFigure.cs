using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// A still CB character model (classd/clerk/guard .b3d) posed in code: one animation frame, then
/// bones turned to sit it down, rest its arms or slump it. Used for people who don't walk about
/// (SCP-014's Robert Chetford, a seated victim). The node's origin is the floor under the figure;
/// it faces local -z like an NPC at yaw 0.
/// </summary>
public partial class AnnexFigure : Node3D
{
    const float K = Units.BlitzToMeters;
    public Node3D Obj = null!;
    /// <summary>Breathing (metres): the body rises and falls this much, slowly (sleepers, the unconscious).</summary>
    public float Breathe;
    Vector3? _objBase;
    float _breathPhase = (float)GD.RandRange(0, 6.28);

    public override void _Process(double delta)
    {
        if (Breathe <= 0) return;
        _objBase ??= Obj.Position;
        _breathPhase += (float)delta * 1.6f;   // ~15 breaths a minute
        var up = (GlobalBasis.Inverse() * Vector3.Up).Normalized();
        float s = Mathf.Sin(_breathPhase);
        Obj.Position = _objBase.Value + up * Breathe * (s * 0.5f + 0.5f) * (s > 0 ? 1 : 0.85f);
    }
    public Skeleton3D? Sk;
    ModelAnimator? _anim;

    public static AnnexFigure Make(string cbPath, float frame = 210, Color? tint = null, string? texture = null)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Figure.Make");
        var f = new AnnexFigure { Name = "Figure" };
        var abs = GamePaths.Resolve(cbPath);
        f.Obj = ModelBuilder.Instantiate(abs) ?? new Node3D();
        float w = MeshWidth(f.Obj);
        f.Obj.Scale = Vector3.One * (0.5f / Mathf.Max(w, 0.0001f)) * K;
        // guard.b3d carries its P90 and its own rig, so its mesh width is no guide: CB (and NpcHuman) scale it by a
        // fixed 0.29/2.5 (user 2026-12-13: SCP-056 as a guard was tiny)
        if (cbPath.EndsWith("guard.b3d", System.StringComparison.OrdinalIgnoreCase)) f.Obj.Scale = Vector3.One * (0.29f / 2.5f) * K;
        f.Obj.Rotation = new Vector3(0, Mathf.Pi, 0);
        f.AddChild(f.Obj);
        var data = ModelBuilder.GetData(abs);
        f._anim = data != null ? ModelAnimator.For(f.Obj, data) : null;
        f._anim?.SetFrame(frame);
        f.Sk = Find(f.Obj);
        Texture2D? tex = texture != null ? TextureCache.Load(GamePaths.Resolve(texture)) : null;
        if (tint != null || tex != null)
            foreach (var mi in Self(f.Obj).OfType<MeshInstance3D>())
                for (int s = 0; s < mi.GetSurfaceOverrideMaterialCount(); s++)
                    if (mi.GetActiveMaterial(s) is BaseMaterial3D bm)
                    {
                        var c = (BaseMaterial3D)bm.Duplicate();
                        if (tint is { } t) c.AlbedoColor = t;
                        if (tex != null && c is StandardMaterial3D sm) sm.AlbedoTexture = tex;
                        c.Roughness = 1; c.MetallicSpecular = 0.1f;
                        mi.SetSurfaceOverrideMaterial(s, c);
                    }
        if (CmdArgs.All.Contains("--figlog") && f.Sk != null)
            GD.Print($"figure {cbPath}: bones " + string.Join(",", Enumerable.Range(0, f.Sk.GetBoneCount()).Select(f.Sk.GetBoneName)));
        return f;
    }

    /// <summary>Hanging in the air, not stood stiff (SCP-070 in flight, user 2026-12-14): from the idle frame, the
    /// legs dangle a little back with the knees bent and swing out of step; the arms hang slack, out from the sides
    /// and trailing. phase drives the swing; k (0..1) how far into the pose.</summary>
    public void Dangle(float phase, float k, float nod = 0)
    {
        if (Sk == null) return;
        // re-sample the idle frame every call (SetFrame skips an unchanged frame, and the bones turned below would
        // then pile up frame on frame: user 2026-12-14 "his head was just spinning")
        _flip = !_flip;
        _anim?.SetFrame(_flip ? 210f : 210.0001f);
        var f = Forward();
        var side = Vector3.Up.Cross(f).Normalized();
        foreach (var (sd, ph, sgn) in new[] { ("l", 0f, 1f), ("r", 2.3f, -1f) })
        {
            int thigh = Bone($"{sd}_thigh", $"upper leg.{sd}", $"thigh.{sd}"), calf = Bone($"{sd}_calf", $"lower leg.{sd}", $"calf.{sd}", $"shin.{sd}"), foot = Bone($"{sd}_foot", $"foot.{sd}");
            float sw = Mathf.Sin(phase + ph);
            Aim(thigh, calf, Vector3.Down - f * (0.25f + 0.22f * sw) * k + f * 0.1f * k);
            Aim(calf, foot, Vector3.Down - f * (0.75f + 0.3f * sw) * k);
            if (foot >= 0) { int toe = Bone($"{sd}_toe", $"toe.{sd}"); Aim(foot, toe, f * 0.5f + Vector3.Down * (0.6f + 0.2f * k)); }
            int up = Bone($"{sd}_upperarm", $"upper arm.{sd}"), fore = Bone($"{sd}_forearm", $"lower arm.{sd}"), hand = Bone($"{sd}_hand", $"hand.{sd}");
            float aw = Mathf.Sin(phase * 0.9f + ph + 1);
            var outw = side * sgn;
            var o = up >= 0 ? P(up) : Vector3.Zero; var sp = Bone("spine2", "spine1", "spine");
            if (sp >= 0 && up >= 0) { var d = P(up) - P(sp); d.Y = 0; if (d.LengthSquared() > 1e-6f) outw = d.Normalized(); }
            Aim(up, fore, Vector3.Down + outw * (0.15f + 0.25f * k) - f * (0.25f + 0.12f * aw) * k);
            Aim(fore, hand, Vector3.Down + outw * 0.1f * k - f * (0.1f - 0.25f * k) + f * 0.15f * aw * k);
        }
        if (nod != 0) Nod(nod);
    }
    bool _flip;

    /// <summary>Swings both arms from where they are toward dir (skeleton space), spread out sideways by spread; k 0..1
    /// blends from the current pose. Call after a pose that re-samples the frame (Dangle), or the turn piles up.</summary>
    public void Reach(Vector3 dir, float k, float spread = 0.4f)
    {
        if (Sk == null || k <= 0.001f) return;
        var side = Vector3.Up.Cross(Forward()).Normalized();
        foreach (var (sd, sgn) in new[] { ("l", 1f), ("r", -1f) })
        {
            int up = Bone($"{sd}_upperarm", $"upper arm.{sd}"), fore = Bone($"{sd}_forearm", $"lower arm.{sd}"), hand = Bone($"{sd}_hand", $"hand.{sd}");
            if (up < 0 || fore < 0) continue;
            var cur = (P(fore) - P(up)).Normalized();
            // outward = from the spine to this shoulder (a fixed side vector put the left arm across to the right)
            var outw = side * sgn; int sp = Bone("spine2", "spine1", "spine");
            if (sp >= 0) { var d = P(up) - P(sp); d.Y = 0; if (d.LengthSquared() > 1e-6f) outw = d.Normalized(); }
            var want = (dir.Normalized() + outw * spread).Normalized();
            Aim(up, fore, cur.Lerp(want, k));
            if (hand >= 0) { var cf = (P(hand) - P(fore)).Normalized(); Aim(fore, hand, cf.Lerp((want + dir.Normalized() * 0.5f).Normalized(), k)); }
        }
    }

    /// <summary>Both hands flat against something (world points for the wrists), fingers up, elbows down and out: k 0..1 from the pose it's in. Call after a
    /// pose that re-samples the frame. a is the hand on its -x side in the world's terms of <paramref name="across"/>, b the other.</summary>
    public void HandsTo(Vector3 a, Vector3 b, Vector3 across, float k)
    {
        if (Sk == null || k <= 0.001f) return; var inv = Sk.GlobalTransform.AffineInverse(); var upS = (Sk.GlobalBasis.Inverse() * Vector3.Up).Normalized(); var ac = (Sk.GlobalBasis.Inverse() * across).Normalized();
        int l = Bone("l_upperarm", "upper arm.l"), r = Bone("r_upperarm", "upper arm.r"); if (l < 0 || r < 0) return; bool swap = P(l).Dot(ac) > P(r).Dot(ac);
        foreach (var (sd, w, sgn) in new[] { (swap ? "r" : "l", a, -1f), (swap ? "l" : "r", b, 1f) })
        {
            int up = Bone($"{sd}_upperarm", $"upper arm.{sd}"), fore = Bone($"{sd}_forearm", $"lower arm.{sd}"), hand = Bone($"{sd}_hand", $"hand.{sd}"), fing = Bone($"{sd}_finger0", $"fingers01.{sd}"); if (fore < 0 || hand < 0) continue;
            var t = inv * w; var s0 = P(up); float la = s0.DistanceTo(P(fore)), lb = P(fore).DistanceTo(P(hand)); var st = t - s0; float d = Mathf.Clamp(st.Length(), Mathf.Abs(la - lb) + 0.001f, la + lb - 0.001f); st = st.Normalized();
            float x = (la * la - lb * lb + d * d) / (2 * d), y = Mathf.Sqrt(Mathf.Max(0, la * la - x * x)); var pole = -upS + ac * sgn * 0.55f; pole = (pole - st * pole.Dot(st)).Normalized(); var el = s0 + st * x + pole * y;
            Aim(up, fore, (P(fore) - s0).Normalized().Lerp((el - s0).Normalized(), k)); Aim(fore, hand, (P(hand) - P(fore)).Normalized().Lerp((s0 + st * d - P(fore)).Normalized(), k)); if (fing >= 0) Aim(hand, fing, (P(fing) - P(hand)).Normalized().Lerp(upS, k));
        }
    }
    /// <summary>Turns a bone and all it carries about the upright (radians, as seen in the world). Adds up: only after a pose that re-samples the frame.</summary>
    public void Turn(string bone, float rad)
    {
        int b = Bone(bone); if (Sk == null || b < 0 || Mathf.Abs(rad) < 1e-4f) return; var q = new Quaternion((Sk.GlobalBasis.Inverse() * Vector3.Up).Normalized(), Sk.GlobalBasis.Determinant() < 0 ? -rad : rad); int p = Sk.GetBoneParent(b);
        var pg = p >= 0 ? Sk.GetBoneGlobalPose(p).Basis.GetRotationQuaternion() : Quaternion.Identity; Sk.SetBonePoseRotation(b, (pg.Inverse() * q * Sk.GetBoneGlobalPose(b).Basis.GetRotationQuaternion()).Normalized());
    }
    /// <summary>One hand round a shaft: the palm at a world point of it, the fingers closed over it. k 0..1 from the pose it's in; call after a pose that
    /// re-samples the frame. Returns how far the palm is short of it (m).</summary>
    public float Grip(string sd, Vector3 at, Vector3 shaft, float k)
    {
        if (Sk == null || k <= 0.001f) return 0; int up = Bone($"{sd}_upperarm"), fore = Bone($"{sd}_forearm"), hand = Bone($"{sd}_hand"), fing = Bone($"{sd}_finger0"), nub = Bone($"{sd}_finger0nub"), sp = Bone("spine2"); if (up < 0 || fore < 0 || hand < 0 || fing < 0 || sp < 0) return 0;
        var t = Sk.GlobalTransform.AffineInverse() * at; var ax = (Sk.GlobalBasis.Inverse() * shaft).Normalized(); var upS = (Sk.GlobalBasis.Inverse() * Vector3.Up).Normalized(); var s0 = P(up); var outw = s0 - P(sp); outw = (outw - upS * outw.Dot(upS)).Normalized();
        // the palm is most of the way to the knuckles, and the hand lies across the shaft
        float palm = P(hand).DistanceTo(P(fing)) * 0.8f; var reach = (t - s0).Normalized(); var across = reach - ax * reach.Dot(ax); across = across.LengthSquared() < 0.01f ? -outw : across.Normalized(); var wr = t - across * palm;
        float la = s0.DistanceTo(P(fore)), lb = P(fore).DistanceTo(P(hand)); var st = wr - s0; float d = Mathf.Clamp(st.Length(), Mathf.Abs(la - lb) + 0.001f, (la + lb) * 0.995f); st = st.Normalized(); float x = (la * la - lb * lb + d * d) / (2 * d), y = Mathf.Sqrt(Mathf.Max(0, la * la - x * x));
        var pole = -upS + outw * 0.5f; pole = (pole - st * pole.Dot(st)).Normalized(); var el = s0 + st * x + pole * y;
        Aim(up, fore, (P(fore) - s0).Normalized().Lerp((el - s0).Normalized(), k)); Aim(fore, hand, (P(hand) - P(fore)).Normalized().Lerp((s0 + st * d - P(fore)).Normalized(), k)); Aim(hand, fing, (P(fing) - P(hand)).Normalized().Lerp(across, k));
        if (nub >= 0) { var over = across.Cross(ax).Normalized(); if (over.Dot(-outw) < 0) over = -over; Aim(fing, nub, (P(nub) - P(fing)).Normalized().Lerp((over - across * 0.35f).Normalized(), k)); }
        return (P(hand) + across * palm - t).Length() * Sk.GlobalBasis.Scale.X;
    }
    /// <summary>How it stands, for a body that's to get up from there (RisenBody.Lie).</summary>
    public string LieAt(float frame) => ScpcbD.World.Npcs.RisenBody.Lie(frame, Obj.GlobalTransform);

    /// <summary>Poses the model at a frame of its CB animation (walk cycles and the like).</summary>
    public void SetFrame(float frame) => _anim?.SetFrame(frame);

    static Skeleton3D? Find(Node n)
    {
        if (n is Skeleton3D s) return s;
        foreach (var c in n.GetChildren()) if (Find(c) is { } f) return f;
        return null;
    }

    /// <summary>A bone whose name contains one of the keys (case-insensitive), or -1.</summary>
    // the lookups, cached (perf 2026-12-17: every animated figure asked dozens of times a tick, lower-casing every
    // bone name each time - SCP-088 cost up to ~56 ms a second in the stress run)
    Skeleton3D? _boneSk;
    string[] _lowNames = System.Array.Empty<string>();
    readonly System.Collections.Generic.Dictionary<string, int> _boneCache = new();

    public int Bone(params string[] keys)
    {
        if (Sk == null) return -1;
        if (_boneSk != Sk)
        {
            _boneSk = Sk; _boneCache.Clear();
            _lowNames = new string[Sk.GetBoneCount()];
            for (int b = 0; b < _lowNames.Length; b++) _lowNames[b] = Sk.GetBoneName(b).ToLowerInvariant();
        }
        string key = keys.Length == 1 ? keys[0] : string.Join("\u0001", keys);
        if (_boneCache.TryGetValue(key, out int hit)) return hit;
        int found = -1;
        for (int b = 0; b < _lowNames.Length && found < 0; b++)
            foreach (var k in keys) if (_lowNames[b].Contains(k.ToLowerInvariant())) { found = b; break; }
        _boneCache[key] = found;
        return found;
    }

    /// <summary>Skeleton-space position of a bone.</summary>
    Vector3 P(int b) => Sk!.GetBoneGlobalPose(b).Origin;

    /// <summary>Turns a bone so the line to its child bone points along dir (skeleton space).</summary>
    void Aim(int bone, int child, Vector3 dir)
    {
        if (Sk == null || bone < 0 || child < 0) return;
        var from = (P(child) - P(bone)).Normalized();
        if (from.LengthSquared() < 1e-6f) return;
        var q = new Quaternion(from, dir.Normalized());
        var g = q * Sk.GetBoneGlobalPose(bone).Basis.GetRotationQuaternion();
        int p = Sk.GetBoneParent(bone);
        var pg = p >= 0 ? Sk.GetBoneGlobalPose(p).Basis.GetRotationQuaternion() : Quaternion.Identity;
        Sk.SetBonePoseRotation(bone, (pg.Inverse() * g).Normalized());
    }

    /// <summary>Turns a bone (first match of each key list) so the line to its child points along a world direction.</summary>
    public void AimWorld(string[] bone, string[] child, Vector3 worldDir)
    {
        if (Sk == null) return;
        Aim(Bone(bone), Bone(child), (Sk.GlobalBasis.Inverse() * worldDir).Normalized());
    }

    /// <summary>The way the figure faces, in skeleton space (from its feet: heel to toe).</summary>
    Vector3 Forward()
    {
        int foot = Bone("l_foot", "foot.l"), toe = Bone("l_toe", "toe.l");
        if (foot < 0 || toe < 0) return Vector3.Back;
        var d = P(toe) - P(foot); d.Y = 0;
        return d.LengthSquared() < 1e-6f ? Vector3.Back : d.Normalized();
    }

    /// <summary>Sits the figure (in the tree): thighs forward, shins down, forearms out along the chair's arms;
    /// then lowers it so the seat of the trousers is at seatH (m) above the origin.</summary>
    public void Seat(float seatH = 0.48f, bool armsOnRests = true)
    {
        if (Sk == null) return;
        var fwd = Forward();
        var down = Vector3.Down;
        foreach (var side in new[] { "l", "r" })
        {
            int thigh = Bone($"{side}_thigh", $"upper leg.{side}"), calf = Bone($"{side}_calf", $"lower leg.{side}"), foot = Bone($"{side}_foot", $"foot.{side}");
            Aim(thigh, calf, fwd + down * 0.08f);
            Aim(calf, foot, down + fwd * 0.12f);
            if (!armsOnRests) continue;
            int up = Bone($"{side}_upperarm", $"upper arm.{side}"), fore = Bone($"{side}_forearm", $"lower arm.{side}"), hand = Bone($"{side}_hand", $"hand.{side}");
            // upper arms hanging close to the body, forearms along the chair's arms
            Aim(up, fore, down + fwd * 0.08f);
            Aim(fore, hand, fwd + down * 0.3f);
        }
        // drop the body so the thighs rest at seat height
        int lt = Bone("l_thigh", "upper leg.l");
        if (lt >= 0)
        {
            // (call once the figure is in the tree: world heights)
            float hipY = (Sk.GlobalTransform * P(lt)).Y - GlobalPosition.Y;
            Obj.Position += Vector3.Down * (hipY - (seatH + 0.07f));
        }
    }

    /// <summary>Arms straight down by the sides, hands at the hips (in the figure's own frame: lying on its back
    /// it's arms along the body).</summary>
    public void ArmsDown()
    {
        if (Sk == null) return;
        int spine = Bone("spine2", "spine1", "spine");
        foreach (var side in new[] { "l", "r" })
        {
            int up = Bone($"{side}_upperarm", $"upper arm.{side}"), fore = Bone($"{side}_forearm", $"lower arm.{side}"), hand = Bone($"{side}_hand", $"hand.{side}");
            if (up < 0 || fore < 0) continue;
            var o = spine >= 0 ? P(up) - P(spine) : Vector3.Zero; o.Y = 0;
            var outw = o.LengthSquared() > 1e-6f ? o.Normalized() : Vector3.Zero;
            Aim(up, fore, Vector3.Down + outw * 0.1f);
            Aim(fore, hand, Vector3.Down + outw * 0.02f);
            int fing = Bone($"{side}_finger0", $"finger.{side}");
            if (hand >= 0 && fing >= 0) Aim(hand, fing, Vector3.Down);
        }
    }

    /// <summary>World position of the first bone matching one of the keys (the figure's origin if none).</summary>
    public Vector3 BoneWorld(params string[] keys)
    {
        int b = Bone(keys);
        return Sk == null || b < 0 ? GlobalPosition : Sk.GlobalTransform * P(b);
    }

    /// <summary>World basis of a bone (to put things on a face or a hand whatever way the figure lies).</summary>
    public Basis BoneBasis(params string[] keys)
    {
        int b = Bone(keys);
        return Sk == null || b < 0 ? GlobalBasis : (Sk.GlobalTransform * Sk.GetBoneGlobalPose(b)).Basis.Orthonormalized();
    }

    /// <summary>Puts a Class-D number patch (DPatch, the male orange jumpsuit layout) on the figure, as NpcHuman does.</summary>
    public void Patch(string number)
    {
        var pass = ScpcbD.World.Npcs.DPatch.Material(number, ScpcbD.World.Npcs.DPatch.Layout.Male);
        if (pass == null) return;
        foreach (var mi in Self(Obj).OfType<MeshInstance3D>())
            if (mi.Mesh != null)
                for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                    if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is StandardMaterial3D sm && sm.AlbedoTexture != null)
                    { var c = (StandardMaterial3D)sm.Duplicate(); c.NextPass = pass; mi.SetSurfaceOverrideMaterial(i, c); }
    }

    /// <summary>Tips the head (degrees, + = chin down).</summary>
    public void Nod(float deg)
    {
        int head = Bone("_head", "head");
        if (Sk == null || head < 0) return;
        Sk.SetBonePoseRotation(head, Sk.GetBonePoseRotation(head) * new Quaternion(Vector3.Right, Mathf.DegToRad(deg)));
    }

    static System.Collections.Generic.IEnumerable<Node> Self(Node n) => new[] { n }.Concat(n.FindChildren("*", "", true, false));

    static float MeshWidth(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box.Size.X : 1f;
    }
}
