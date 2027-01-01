using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// What a group leader wears (user design 2026-12-10): Class-D a white toilet-paper sash, scientists a
/// second lab coat over the first, MTF a marked helmet band, and every leader holding a keycard a badge
/// on the chest in that card's colour. Built in code, sized from the model, and hung off the skeleton's
/// bones so they move with the animation.
/// </summary>
public sealed class LeaderMarks
{
    public enum Style { Sash, Coat, Helmet, GuardHelmet, Bandana, Glasses, Strap, Vest, HeavyVest, Hood }

    readonly Node3D _mark, _badgeRoot;
    readonly MeshInstance3D _badge;
    readonly StandardMaterial3D _badgeMat;
    int _badgeLevel = -1;

    /// <summary>The keycard colours, taken from CB's keycard textures (the coloured stripe).</summary>
    public static Color CardColor(int level) => level switch
    {
        1 => Color.Color8(235, 235, 12),
        2 => Color.Color8(235, 188, 12),
        3 => Color.Color8(236, 143, 11),
        4 => Color.Color8(236, 105, 11),
        5 => Color.Color8(237, 16, 12),
        _ => Color.Color8(17, 16, 250),   // omni
    };

    readonly Node3D? _extra;
    LeaderMarks(Node3D mark, Node3D badgeRoot, MeshInstance3D badge, StandardMaterial3D badgeMat, Node3D? extra = null) { _mark = mark; _badgeRoot = badgeRoot; _badge = badge; _badgeMat = badgeMat; _extra = extra; }

    public bool Visible
    {
        get => _mark.Visible;
        set { if (!GodotObject.IsInstanceValid(_mark)) return; _mark.Visible = value; _badgeRoot.Visible = value; if (_extra != null && GodotObject.IsInstanceValid(_extra)) _extra.Visible = value; }
    }

    /// <summary>The badge alone: something else is on their head.</summary>
    public void Bare() { if (GodotObject.IsInstanceValid(_mark)) _mark.Visible = false; }

    /// <summary>Shows the badge for the best card held (0 = none).</summary>
    public void SetCard(int level)
    {
        if (level == _badgeLevel) return;
        _badgeLevel = level;
        _badge.Visible = level > 0;
        if (level <= 0) return;
        // the card itself (user 2026-12-11: "model the highest level keycard they carry on them instead of just a solid
        // block colour"): CB's own keycard art on the face of a card-sized plastic body, clipped on at the top
        var size = ((BoxMesh)_badge.Mesh).Size;
        _badgeMat.AlbedoColor = new Color(0.86f, 0.86f, 0.84f); _badgeMat.EmissionEnabled = false; _badgeMat.Metallic = 0; _badgeMat.Roughness = 0.5f;
        if (_face == null)
        {
            // unshaded, the card's own colours exactly, and only its top half (the level colour and the big digit; the
            // bottom is white small print): lit plus a white glow it washed out to near-white, so yellow, orange
            // and red cards looked alike (user 2026-12-11: "too lightened ... hard to tell what badge")
            _faceMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.82f, 0.82f, 0.82f),
                Uv1Scale = new Vector3(1, 0.56f, 1), Uv1Offset = new Vector3(0, 0.02f, 0) };
            _face = new MeshInstance3D { Name = "CardFace", Mesh = new QuadMesh { Size = new Vector2(size.X, size.Y) * 0.97f }, MaterialOverride = _faceMat,
                Position = new Vector3(0, 0, -(size.Z / 2 + 0.0015f)), RotationDegrees = new Vector3(0, 180, 0) };   // the quad faces +z: turned to the front (-z)
            _badge.AddChild(_face);
            // the clip: a dark strap over the top edge
            var clip = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(size.X * 0.22f, size.Y * 0.35f, size.Z * 1.6f) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.08f, 0.09f), Roughness = 0.6f }, Position = new Vector3(0, size.Y * 0.5f, 0) };
            _badge.AddChild(clip);
        }
        string tex = level is >= 1 and <= 5 ? $"GFX\\items\\keycard{level}.jpg" : "GFX\\items\\keycardomni.jpg";
        _faceMat!.AlbedoTexture = ScpcbD.World.TextureCache.Load(ScpcbD.Core.GamePaths.Resolve(tex));
    }

    MeshInstance3D? _face;
    StandardMaterial3D? _faceMat;

    /// <summary>Helmet band height above the head bone and radius, as fractions of body height (--leadertune).</summary>
    public static float HelmetUp = 0.052f, HelmetR = 0.047f;
    /// <summary>The fitted helmet band: its middle as a fraction of the way from the head bone to the crown, its width (of body height).</summary>
    public static float NeckR = 0.07f;
    public static float BandAt = 0.62f, BandW = 0.03f, AmmoLift = 0.3f;
    /// <summary>The site guard's bulkier helmet and armour: band height/radius and how far out the badge sits (--guardtune).</summary>
    public static float GuardUp = 0.09f, GuardR = 0.066f, GuardBulk = 1.6f, GuardBadgeUp = 0.1f;

    /// <summary>Test hook (--leadershot): a style to use on every NPC look-test whatever the model.</summary>
    public static Style? TestStyle;

    static readonly System.Collections.Generic.Dictionary<(ulong, int), Godot.Collections.Array> _read = new();
    /// <summary>A body's corners: read back from the graphics card once (it waits for that: 27 ms a leader, 2026-12-31).</summary>
    static Godot.Collections.Array Arrays(ArrayMesh m, int si) { var k = (m.GetInstanceId(), si); if (!_read.TryGetValue(k, out var a)) { if (_read.Count > 80) _read.Clear(); _read[k] = a = m.SurfaceGetArrays(si); } return a; }
    /// <summary>At the end of a load: the bodies of everyone about and of the MTF read beforehand.</summary>
    public static void Warm()
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); int had = _read.Count;
        void Body(Node3D? o) { if (o == null || !GodotObject.IsInstanceValid(o)) return; foreach (var n in o.FindChildren("*", "Skeleton3D", true, false)) if (n.GetParent() is MeshInstance3D { Mesh: ArrayMesh m }) for (int i = 0; i < m.GetSurfaceCount(); i++) Arrays(m, i); }
        var mtf = ScpcbD.World.ModelBuilder.Instantiate(ScpcbD.Core.GamePaths.Resolve("GFX\\npcs\\MTF2.b3d")); Body(mtf); mtf?.Free();
        foreach (var h in NpcHuman.All) Body(h);
        GD.Print($"load: {_read.Count - had} bodies read in {(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000 / System.Diagnostics.Stopwatch.Frequency} ms");
    }
    /// <summary>Near enough to a player that anybody could see them; until then they needn't be made.</summary>
    public static bool Seeable(Vector3 at) { foreach (var p in ScpcbD.Player.Players.All) if (GodotObject.IsInstanceValid(p) && p.GlobalPosition.DistanceSquaredTo(at) < 70 * 70) return true; return ScpcbD.Player.Players.All.Count == 0; }

    static int Bone(Skeleton3D sk, params string[] hints)
    {
        foreach (var h in hints)
            for (int i = 0; i < sk.GetBoneCount(); i++)
                if (sk.GetBoneName(i).Contains(h, System.StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    /// <summary>
    /// Builds the marks on <paramref name="model"/> (hidden until <see cref="Visible"/> is set).
    /// <paramref name="worldForward"/>: the way the NPC faces, to find its front in the skeleton.
    /// </summary>
    public static LeaderMarks? Attach(Node3D model, Vector3 worldForward, Style style)
    {
        if (TestStyle is { } ts && style != Style.Helmet) style = ts;
        if (model.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() is not Skeleton3D sk) return null;
        int chest = Bone(sk, "Spine2", "Chest", "Spine1", "Spine");
        int head = Bone(sk, "Bip01_Head", "Head");
        int pelvis = Bone(sk, "Pelvis", "Torso", "hips");
        if (chest < 0 || head < 0) return null;
        var toSk = sk.GlobalTransform.AffineInverse();
        // the body's axes in skeleton space
        var up = (toSk.Basis * Vector3.Up).Normalized();
        var front = (toSk.Basis * worldForward); front -= up * front.Dot(up); front = front.Normalized();
        var right = front.Cross(up).Normalized();
        var chestP = sk.GetBoneGlobalPose(chest);
        var headP = sk.GetBoneGlobalPose(head);
        // height from the meshes' lowest point to the head bone (about 90% of standing height)
        float low = float.MaxValue;
        foreach (var mi in sk.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Append(sk.GetParent() as MeshInstance3D).Where(m => m != null))
        {
            var ab = mi!.GetAabb();
            var xf = toSk * mi.GlobalTransform;
            for (int i = 0; i < 8; i++) low = Mathf.Min(low, (xf * ab.GetEndpoint(i)).Dot(up));
        }
        float H = (headP.Origin.Dot(up) - (low == float.MaxValue ? headP.Origin.Dot(up) - 1 : low)) / 0.9f;
        if (H <= 0) return null;

        var root = new Node3D { Name = "LeaderMark", Visible = false };
        var bodyBasis = new Basis(right, up, -front); // mark space: x right, y up, -z front (Godot convention)
        int attachBone = style is Style.Helmet or Style.GuardHelmet or Style.Glasses ? head : chest;
        var boneP = attachBone == head ? headP : chestP;
        var ba = new BoneAttachment3D { BoneName = sk.GetBoneName(attachBone), Name = "LeaderAttach" };
        sk.AddChild(ba);
        ba.AddChild(root);

        // the torso centre: between the chest bone and the pelvis, nudged forward a little
        Vector3 torso = pelvis >= 0 ? chestP.Origin.Lerp(sk.GetBoneGlobalPose(pelvis).Origin, 0.35f) : chestP.Origin - up * 0.08f * H;
        float hw = 0.115f * H, hd = 0.075f * H * (style == Style.GuardHelmet ? GuardBulk : 1); // torso half width, half depth

        Vector3 center; Mesh mesh; Material mat;
        switch (style)
        {
            case Style.Sash:
                center = (pelvis >= 0 ? chestP.Origin.Lerp(sk.GetBoneGlobalPose(pelvis).Origin, 0.12f) : chestP.Origin) + front * 0.005f * H;
                mesh = Ring(hw * 1.15f, hd * 1.2f, 0.06f * H, tilt: 52f);
                mat = PaperMat();
                break;
            case Style.Coat:
                center = chestP.Origin + up * 0.1f * H;
                mesh = Coat(hw * 1.15f, hd * 1.35f, 0.4f * H);
                mat = CoatMat();
                break;
            case Style.Glasses:
                // scientist leaders (user 2026-12-11, in place of the long coat): round glasses you can't see through
                center = Eyes(sk, head, pelvis, up, front, right, H, out float gH);
                mesh = GlassesMesh(gH);
                mat = null!;   // the mesh carries its own lens and rim materials
                break;
            case Style.GuardHelmet:
                center = headP.Origin + up * GuardUp * H;
                mesh = Ring(GuardR * H, GuardR * 1.12f * H, 0.03f * H, tilt: 0f);
                mat = HelmetMat();
                break;
            default:
                center = headP.Origin + up * HelmetUp * H;
                mesh = Ring(HelmetR * H, HelmetR * 1.12f * H, 0.026f * H, tilt: 0f);
                mat = HelmetMat();
                break;
        }
        Node3D mark = root;
        // MTF and guard leaders (user 2026-12-11, replacing the helmet band): a red bandana knotted round the
        // neck and a bandolier of rifle rounds over the shoulder and across the chest
        if (style is Style.Helmet or Style.GuardHelmet && sk.GetParent() is MeshInstance3D gb && gb.Mesh is ArrayMesh gm)
        {
            var pel = pelvis >= 0 ? sk.GetBoneGlobalPose(pelvis).Origin : chestP.Origin - up * 0.25f * H;
            var ammo = Shell(gb, gm, sk, Style.Sash, up, front, right, chestP.Origin, pel, headP.Origin, H, ammoLift: AmmoLift);
            var scarf = Shell(gb, gm, sk, Style.Bandana, up, front, right, chestP.Origin, pel, headP.Origin, H);
            if (ScpcbD.Core.CmdArgs.All.Contains("--leaderdbg")) GD.Print($"[leader] {gb.Name}: ammo {ammo != null} scarf {scarf != null} bones {string.Join(",", Enumerable.Range(0, sk.GetBoneCount()).Select(sk.GetBoneName))}");
            if (ammo != null || scarf != null)
            {
                ba.RemoveChild(root); root.QueueFree();
                var holder = new Node3D { Name = "LeaderMark", Visible = false };
                gb.AddChild(holder);
                foreach (var (m, mt) in new[] { (ammo, (Material)AmmoMat()), (scarf, BandanaMat()) })
                {
                    if (m == null) continue;
                    // a skinned copy is culled by its bind-pose bounds: use the body's (the MTF's bind pose is far off)
                    var mi = new MeshInstance3D { Mesh = m, MaterialOverride = mt, Skin = gb.Skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = gb.GetAabb().Grow(gb.GetAabb().GetLongestAxisSize()) };
                    holder.AddChild(mi);
                    mi.Skeleton = mi.GetPathTo(sk);
                    if (ScpcbD.Core.CmdArgs.All.Contains("--leaderdbg")) GD.Print($"[leader] shell {m.GetSurfaceCount()} surf, aabb {m.GetAabb()} body aabb {gb.GetAabb()} skel {mi.Skeleton} binds {gb.Skin?.GetBindCount()} bones {sk.GetBoneCount()}");
                }
                // the bandana's knot-ends: a cloth triangle hanging on the chest under the chin
                var flapRoot = new Node3D();
                var baF = new BoneAttachment3D { BoneName = sk.GetBoneName(chest), Name = "LeaderFlap" };
                sk.AddChild(baF); baF.AddChild(flapRoot);
                float Hf = pelvis >= 0 && (headP.Origin - pel).Dot(up) > 0 ? (headP.Origin - pel).Dot(up) / 0.48f : H;
                // just under the chin, out in front of the neck (the band's front, measured on the body)
                var neckAt = headP.Origin - up * 0.07f * Hf + front * 0.065f * Hf * (style == Style.GuardHelmet ? 1.25f : 1f);
                flapRoot.Transform = chestP.AffineInverse() * new Transform3D(bodyBasis, neckAt);
                var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
                float fw = 0.055f * Hf, fh = 0.08f * Hf;
                foreach (var (p, uv) in new[] { (new Vector3(-fw, 0, 0), new Vector2(0, 0)), (new Vector3(fw, 0, 0), new Vector2(1, 0)), (new Vector3(0, -fh, -0.012f * H), new Vector2(0.5f, 1)) })
                { st.SetNormal(Vector3.Forward); st.SetUV(uv); st.AddVertex(p); }
                flapRoot.AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = BandanaMat(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                if (style == Style.Helmet)   // the MTF's collar hides a skin-hugging band: a loose knotted cowl over it
                    flapRoot.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = NeckR * Hf, BottomRadius = NeckR * 1.35f * Hf, Height = 0.06f * Hf, RadialSegments = 16, CapTop = false, CapBottom = false },
                        Position = new Vector3(0, 0.02f * Hf, 0.06f * Hf), MaterialOverride = BandanaMat(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
                holder.TreeExiting += () => { if (GodotObject.IsInstanceValid(baF)) baF.QueueFree(); };
                var flapHolder = flapRoot;
                mark = holder;
                // badge as before, below
                var bm = new StandardMaterial3D { AlbedoColor = CardColor(3), EmissionEnabled = true, Metallic = 0.6f, Roughness = 0.35f };
                var bdg = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.045f, 0.03f, 0.006f) * Hf }, MaterialOverride = bm, Visible = false };
                float hdf = 0.075f * Hf * (style == Style.GuardHelmet ? GuardBulk : 1);
                var bAt = chestP.Origin + up * (style == Style.GuardHelmet ? GuardBadgeUp : 0.06f) * Hf + front * hdf * 1.3f + right * (0.05f * Hf);   // right chest, clear of the bandolier
                var bRoot = new Node3D { Name = "Badge", Visible = false };
                var ba3 = new BoneAttachment3D { BoneName = sk.GetBoneName(chest), Name = "LeaderBadge" };
                sk.AddChild(ba3); ba3.AddChild(bRoot);
                bRoot.Transform = chestP.AffineInverse() * new Transform3D(bodyBasis, bAt);
                bRoot.AddChild(bdg);
                flapRoot.Visible = false;
                return new LeaderMarks(holder, bRoot, bdg, bm, flapHolder);
            }
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--leaderdbg"))
            GD.Print($"[leader] {style} skparent {sk.GetParent()?.GetType().Name}:{sk.GetParent()?.Name} meshes {string.Join(",", model.FindChildren("*", "MeshInstance3D", true, false).Select(m => m.Name + "/" + m.GetParent()?.Name))} head {sk.GetBoneName(head)} H {H:0.00}");
        // the sash and the coat are cut from the body's own skin and moved out a little, skinned to the
        // same bones (user report 2026-12-10: the first, shapes sized from the skeleton, floated or cut
        // through the shirt); the made-up shapes stay as the fallback
        // the helmet band too (user 2026-12-11: the flat ring "doesn't look right", it stood off the helmet): a
        // strip of the helmet's own surface, so it follows its shape
        if (style is Style.Sash or Style.Coat or Style.Helmet or Style.GuardHelmet && sk.GetParent() is MeshInstance3D body && body.Mesh is ArrayMesh bodyMesh
            && Shell(body, bodyMesh, sk, style, up, front, right, chestP.Origin, pelvis >= 0 ? sk.GetBoneGlobalPose(pelvis).Origin : chestP.Origin - up * 0.25f * H, headP.Origin, H) is { } shellMesh)
        {
            ba.RemoveChild(root); root.QueueFree();
            var holder = new Node3D { Name = "LeaderMark", Visible = false };
            body.AddChild(holder);
            var shell = new MeshInstance3D { Mesh = shellMesh, MaterialOverride = mat, Skin = body.Skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = body.GetAabb().Grow(body.GetAabb().GetLongestAxisSize()) };
            holder.AddChild(shell);
            shell.Skeleton = shell.GetPathTo(sk);   // the skeleton's real name and place (it differs between models)
            mark = holder;
        }
        else
        {
            var place = new Transform3D(bodyBasis, center);
            root.Transform = boneP.AffineInverse() * place;
            root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }

        // the badge: left chest (on the sash for a Class-D), a little proud of the clothes
        var badgeMat = new StandardMaterial3D { AlbedoColor = CardColor(3), EmissionEnabled = true, Metallic = 0.6f, Roughness = 0.35f };
        var badge = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.045f, 0.03f, 0.006f) * H }, MaterialOverride = badgeMat, Visible = false };
        var badgeAt = chestP.Origin - up * (style == Style.GuardHelmet ? -GuardBadgeUp : 0.02f) * H + front * (style == Style.Coat ? hd * 1.4f : hd * 1.3f) + right * (-0.05f * H);
        var badgeRoot = new Node3D { Name = "Badge", Visible = false };
        var ba2 = attachBone == chest ? ba : new BoneAttachment3D { BoneName = sk.GetBoneName(chest), Name = "LeaderBadge" };
        if (ba2 != ba) sk.AddChild(ba2);
        ba2.AddChild(badgeRoot);
        badgeRoot.Transform = chestP.AffineInverse() * new Transform3D(bodyBasis, badgeAt);
        badgeRoot.AddChild(badge);
        return new LeaderMarks(mark, badgeRoot, badge, badgeMat);
    }

    // ---------------------------------------------------------------- co-op players' gear (PlayerGear)

    /// <summary>The body's frame for gear: skeleton, the body's axes in skeleton space, the bones and the height.</summary>
    static bool Frame(Node3D model, Vector3 worldForward, out Skeleton3D sk, out Vector3 up, out Vector3 front, out Vector3 right, out int chest, out int head, out int pelvis, out float H)
    {
        sk = null!; up = front = right = default; chest = head = pelvis = -1; H = 0;
        if (model.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() is not Skeleton3D s) return false;
        sk = s;
        chest = Bone(sk, "Spine2", "Chest", "Spine1", "Spine"); head = Bone(sk, "Bip01_Head", "Head"); pelvis = Bone(sk, "Pelvis", "Torso", "hips");
        if (chest < 0 || head < 0) return false;
        var toSk = sk.GlobalTransform.AffineInverse();
        up = (toSk.Basis * Vector3.Up).Normalized();
        front = toSk.Basis * worldForward; front -= up * front.Dot(up); front = front.Normalized();
        right = front.Cross(up).Normalized();
        var headP = sk.GetBoneGlobalPose(head);
        float low = float.MaxValue;
        foreach (var mi in sk.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Append(sk.GetParent() as MeshInstance3D).Where(m => m != null))
        {
            var ab = mi!.GetAabb(); var xf = toSk * mi.GlobalTransform;
            for (int i = 0; i < 8; i++) low = Mathf.Min(low, (xf * ab.GetEndpoint(i)).Dot(up));
        }
        H = (headP.Origin.Dot(up) - (low == float.MaxValue ? headP.Origin.Dot(up) - 1 : low)) / 0.9f;
        return H > 0;
    }

    /// <summary>A piece of the body's own surface pushed out and skinned to its bones (a bandolier: Sash; a bag's strap;
    /// a vest; a hood), in <paramref name="mat"/>. Null when the model has no skinned body.</summary>
    public static Node3D? AttachShell(Node3D model, Vector3 worldForward, Style style, Material mat)
    {
        if (!Frame(model, worldForward, out var sk, out var up, out var front, out var right, out int chest, out int head, out int pelvis, out float H)) return null;
        if (sk.GetParent() is not MeshInstance3D body || body.Mesh is not ArrayMesh bodyMesh) return null;
        var chestP = sk.GetBoneGlobalPose(chest); var headP = sk.GetBoneGlobalPose(head);
        var m = Shell(body, bodyMesh, sk, style, up, front, right, chestP.Origin, pelvis >= 0 ? sk.GetBoneGlobalPose(pelvis).Origin : chestP.Origin - up * 0.25f * H, headP.Origin, H,
            ammoLift: style == Style.Sash ? AmmoLift : -1);
        if (m == null) return null;
        var holder = new Node3D { Name = "Gear" + style };
        body.AddChild(holder);
        var mi = new MeshInstance3D { Mesh = m, MaterialOverride = mat, Skin = body.Skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = body.GetAabb().Grow(body.GetAabb().GetLongestAxisSize()) };
        holder.AddChild(mi);
        mi.Skeleton = mi.GetPathTo(sk);
        return holder;
    }

    /// <summary>Something built in mark space (x right, y up, -z front; sized by the body height given) hung on the head
    /// bone with its origin at the eyes (a gas mask, goggles, a hood's visor).</summary>
    public static Node3D? AttachAtEyes(Node3D model, Vector3 worldForward, System.Func<float, Node3D> build)
    {
        if (!Frame(model, worldForward, out var sk, out var up, out var front, out var right, out _, out int head, out int pelvis, out float H)) return null;
        var at = Eyes(sk, head, pelvis, up, front, right, H, out float gH);
        var ba = new BoneAttachment3D { BoneName = sk.GetBoneName(head), Name = "GearEyes" };
        sk.AddChild(ba);
        var root = build(gH);
        ba.AddChild(root);
        root.Transform = sk.GetBoneGlobalPose(head).AffineInverse() * new Transform3D(new Basis(right, up, -front), at);
        return ba;
    }

    /// <summary>The same on the pelvis (or chest) bone, at an offset from it in body heights (x right, y up, z front).</summary>
    public static Node3D? AttachAtHip(Node3D model, Vector3 worldForward, Vector3 offset, System.Func<float, Node3D> build)
    {
        if (!Frame(model, worldForward, out var sk, out var up, out var front, out var right, out int chest, out int head, out int pelvis, out float H)) return null;
        int bone = pelvis >= 0 ? pelvis : chest;
        var headRest = sk.GetBoneGlobalRest(head);
        float gH = pelvis >= 0 && (headRest.Origin - sk.GetBoneGlobalRest(pelvis).Origin).Dot(up) is var hp && hp > 0 ? hp / 0.48f : H;
        var bp = sk.GetBoneGlobalPose(bone);
        var at = bp.Origin + (right * offset.X + up * offset.Y + front * offset.Z) * gH;
        var ba = new BoneAttachment3D { BoneName = sk.GetBoneName(bone), Name = "GearHip" };
        sk.AddChild(ba);
        var root = build(gH);
        ba.AddChild(root);
        root.Transform = bp.AffineInverse() * new Transform3D(new Basis(right, up, -front), at);
        return ba;
    }

    public static Material AmmoMaterial() => AmmoMat();
    /// <summary>The hazmat hood's edges from the head bone, in body heights (test: --hood=NECK,FACE,BROW,CHIN).</summary>
    static readonly float[] HoodArgs = ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--hood=")) is { } ha ? ha[7..].Split(',').Select(float.Parse).ToArray() : new[] { -0.045f, 0.05f, 0.07f, -0.025f };
    static float HoodNeck => HoodArgs[0]; static float HoodFace => HoodArgs[1]; static float HoodBrow => HoodArgs[2]; static float HoodChin => HoodArgs[3];

    /// <summary>The head's own corners (skeleton space, bind pose): those that go with the head bone more than with any other.</summary>
    static List<Vector3> HeadPoints(Skeleton3D sk, int head, float near = 0, Vector3 mid = default)
    {
        var pts = new List<Vector3>(); if (sk.GetParent() is not MeshInstance3D body || body.Mesh is not ArrayMesh mesh) return pts;
        var toSk = (body.GlobalTransform.AffineInverse() * sk.GlobalTransform).AffineInverse();
        for (int si = 0; si < mesh.GetSurfaceCount(); si++)
        {
            var a = Arrays(mesh, si);
            if (a[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.Nil) continue;
            var pos = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var bon = a[(int)Mesh.ArrayType.Bones].AsInt32Array(); var wei = a[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            for (int i = 0; i < pos.Length; i++)
            {
                int b = bon[i * 4]; float w = wei[i * 4];
                for (int k = 1; k < 4; k++) if (wei[i * 4 + k] > w) { w = wei[i * 4 + k]; b = bon[i * 4 + k]; }
                var p = toSk * pos[i]; if (b == head || near > 0 && p.DistanceTo(mid) < near) pts.Add(p);
            }
        }
        return pts;
    }

    /// <summary>A hat (SCP-180): 'build' gets the head it's for - its corners, x right, y up, -z front, from the eyes, in metres - and the body's
    /// height, and gives back the hat in that space. It goes with the head whichever way that's turned, standing or lying dead.</summary>
    public static Node3D? AttachHat(Node3D model, Vector3 worldForward, System.Func<List<Vector3>, float, Node3D> build)
    {
        if (!Frame(model, worldForward, out var sk, out var up, out var front, out var right, out _, out int head, out int pelvis, out float H)) return null;
        var rest = sk.GetBoneGlobalRest(head); var eye = rest * (sk.GetBoneGlobalPose(head).AffineInverse() * Eyes(sk, head, pelvis, up, front, right, H, out float gH)); var pts = HeadPoints(sk, head); if (pts.Count < 20) return null;
        // (and whatever else is up there on bones of its own: the front of a guard's helmet)
        float top = pts.Max(p => p.Dot(up)); pts = HeadPoints(sk, head, 0.13f * gH, eye - front * 0.05f * gH + up * (top - eye.Dot(up)) * 0.3f);
        // (the skeleton is scaled: a unit of its own isn't a metre)
        float m = sk.GlobalBasis.Scale.X; for (int i = 0; i < pts.Count; i++) { var d = pts[i] - eye; pts[i] = new Vector3(d.Dot(right), d.Dot(up), -d.Dot(front)) * m; }
        var ba = new BoneAttachment3D { BoneName = sk.GetBoneName(head), Name = "GearHat" }; sk.AddChild(ba); var root = new Node3D(); ba.AddChild(root); root.AddChild(build(pts, gH * m));
        root.Transform = rest.AffineInverse() * new Transform3D(new Basis(right, up, -front).Scaled(Vector3.One / m), eye); return ba;
    }

    /// <summary>Where a pair of glasses sits on this model (skeleton space, current pose): found on the head's own
    /// mesh in the bind pose - the eye line a little under the crown, the face's front at that height beside the
    /// nose - then carried into the head bone's current pose. <paramref name="gH"/>: the body height to size them by.</summary>
    static Vector3 Eyes(Skeleton3D sk, int head, int pelvis, Vector3 up, Vector3 front, Vector3 right, float H, out float gH)
    {
        var headRest = sk.GetBoneGlobalRest(head); var headPose = sk.GetBoneGlobalPose(head);
        gH = H;
        if (pelvis >= 0) { float hp = (headRest.Origin - sk.GetBoneGlobalRest(pelvis).Origin).Dot(up); if (hp > 0) gH = hp / 0.48f; }
        var fallback = headPose.Origin + up * 0.05f * gH + front * 0.08f * gH;
        var pts = HeadPoints(sk, head);
        if (pts.Count < 20) return fallback;
        float top = pts.Max(p => p.Dot(up)), hx = headRest.Origin.Dot(right);
        float eyeY = top - 0.56f * (top - headRest.Origin.Dot(up));   // about halfway from the crown down to the head bone (at the jaw)
        float fz = float.MinValue;
        foreach (var p in pts)
        {
            float dx = Mathf.Abs(p.Dot(right) - hx);
            if (Mathf.Abs(p.Dot(up) - eyeY) < 0.012f * gH && dx > 0.012f * gH && dx < 0.04f * gH) fz = Mathf.Max(fz, p.Dot(front));
        }
        if (fz == float.MinValue) return fallback;
        var eyeRest = right * hx + up * eyeY + front * (fz + 0.006f * gH);
        if (ScpcbD.Core.CmdArgs.All.Contains("--leaderdbg")) GD.Print($"[leader] glasses: head verts {pts.Count} top {top:0.00} eye {eyeY:0.00} front {fz:0.00} H {gH:0.00}");
        return headPose * (headRest.AffineInverse() * eyeRest);
    }

    /// <summary>Round wire-rimmed glasses with black mirrored lenses (nothing shows through), sized to the body:
    /// lens centres an eye-width apart, a bridge, the arms back to the ears. Mark space: x right, y up, -z front.</summary>
    static ArrayMesh GlassesMesh(float H)
    {
        float r = 0.014f * H, sep = 0.0195f * H, wire = 0.0012f * H, arm = 0.055f * H;
        var lens = new StandardMaterial3D { AlbedoColor = new Color(0.03f, 0.03f, 0.035f), Metallic = 0.85f, Roughness = 0.12f, MetallicSpecular = 0.9f };
        var rim = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.1f, 0.08f), Metallic = 0.7f, Roughness = 0.35f };
        var am = new ArrayMesh();
        void Add(Mesh m, Transform3D t, Material mt)
        {
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
            st.AppendFrom(m, 0, t);
            st.Commit(am);
            am.SurfaceSetMaterial(am.GetSurfaceCount() - 1, mt);
        }
        var face = new Basis(Vector3.Right, Mathf.Pi / 2);   // cylinders and tori stand on y: turn them to face front
        foreach (float sd in new[] { -1f, 1f })
        {
            var c = new Vector3(sd * sep, 0, 0);
            Add(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.0016f * H, RadialSegments = 20 }, new Transform3D(face, c), lens);
            Add(new TorusMesh { InnerRadius = r - wire * 0.2f, OuterRadius = r + wire, Rings = 20, RingSegments = 6 }, new Transform3D(face, c), rim);
            // the arm: from the rim's outer edge back to the ear, splaying out a little round the head
            var a0 = new Vector3(sd * (sep + r), 0.002f * H, 0); var a1 = new Vector3(sd * (sep + r + 0.02f * H), 0.0f, arm);
            var mid = (a0 + a1) / 2; var dir = (a1 - a0).Normalized();
            Add(new BoxMesh { Size = new Vector3(wire * 1.2f, wire * 1.6f, (a1 - a0).Length()) }, new Transform3D(Basis.LookingAt(-dir, Vector3.Up), mid), rim);
        }
        // the bridge, arched a touch over the nose
        Add(new BoxMesh { Size = new Vector3(2 * (sep - r) + wire * 2, wire * 1.4f, wire * 1.2f) }, new Transform3D(Basis.Identity, new Vector3(0, 0.003f * H, 0)), rim);
        return am;
    }

    /// <summary>A vertex of the body mesh in bind space, with its skinning.</summary>
    struct SV
    {
        public Vector3 P, N; public int B0, B1, B2, B3; public float W0, W1, W2, W3;
        public SV Lerp(SV o, float t)
        {
            var r = t < 0.5f ? this : o;   // skinning from the nearer end (they're neighbours on one bone)
            r.P = P.Lerp(o.P, t); r.N = N.Lerp(o.N, t).Normalized();
            return r;
        }
    }

    /// <summary>
    /// The sash or the coat as a copy of part of the body's surface pushed out along its normals: the sash a
    /// slanted band round the torso (shoulder to opposite hip), the coat the torso, arms to the wrist and
    /// legs to mid-thigh, open down the front. Triangles are clipped to the band/hem so the edges are clean.
    /// </summary>
    static ArrayMesh? Shell(MeshInstance3D body, ArrayMesh mesh, Skeleton3D sk, Style style, Vector3 up, Vector3 front, Vector3 right,
        Vector3 chest, Vector3 pelvis, Vector3 head, float H, float ammoLift = -1)
    {
        // which bones count: the torso for the sash; for the coat also the arms (not the hands) and thighs
        var ok = new bool[sk.GetBoneCount()];
        for (int i = 0; i < ok.Length; i++)
        {
            string n = sk.GetBoneName(i).ToLowerInvariant();
            bool torso = n.Contains("spine") || n.Contains("pelvis") || n.Contains("clavicle") || n.Contains("torso") || n.Contains("chest");
            bool coat = n.Contains("upperarm") || n.Contains("forearm") || n.Contains("thigh") || (n.Contains("arm") && !n.Contains("hand"));
            ok[i] = style == Style.Hood ? (n.Contains("head") || n.Contains("neck")) && !n.Contains("nub")
                : style is Style.Vest or Style.HeavyVest or Style.Strap ? torso
                : style is Style.Helmet or Style.GuardHelmet ? n.Contains("head") && !n.Contains("nub")
                : style == Style.Bandana ? n.Contains("neck") || n.Contains("head") && !n.Contains("nub") || n.Contains("spine2") || n.Contains("spine3") || n.Contains("chest") || n.Contains("clavicle")
                : torso || (style == Style.Coat && (coat || n.Contains("neck")) && !n.Contains("hand") && !n.Contains("finger"));
            // (the neck too, for the coat: the woman's rig hangs her collar, shoulders and upper chest on it, and the coat
            // stopped in a diagonal across her chest - user 2026-12-11. The neckline cut still trims it under the jaw)
        }
        // axes in the mesh's (bind) space: the skeleton sits at the body mesh's origin
        var toMesh = (body.GlobalTransform.AffineInverse() * sk.GlobalTransform);
        H *= toMesh.Basis.Scale.X;   // H was measured in skeleton space; the cuts and offsets are in the mesh's (they differ for the MTF)
        Vector3 Ax(Vector3 v) => (toMesh.Basis * v).Normalized();
        Vector3 Pt(Vector3 v) => toMesh * v;
        // the bone poses given are the current pose; the mesh is in bind (rest) pose: use rest positions
        // for the points the cuts are measured from
        // (the MTF's rig names them chest / hips / head: try each hint in turn)
        Vector3 RestOf(string hints, Vector3 fallback)
        {
            foreach (var hint in hints.Split('|'))
                for (int i = 0; i < sk.GetBoneCount(); i++) if (sk.GetBoneName(i).Contains(hint, System.StringComparison.OrdinalIgnoreCase)) return Pt(sk.GetBoneGlobalRest(i).Origin);
            return Pt(fallback);
        }
        var U = Ax(up); var F = Ax(front); F = (F - U * F.Dot(U)).Normalized(); var R = F.Cross(U).Normalized();
        var cChest = RestOf("Spine2|Chest|Spine1", chest); var cPelvis = RestOf("Pelvis|Torso|hips", pelvis); var cHead = RestOf("Bip01_Head|Head", head);
        // body height from the rest skeleton (pelvis to head is ~0.48 of it): the mesh-bounds guess is thrown by
        // whatever else the model holds (the MTF's rifle)
        float hp = cHead.Dot(U) - cPelvis.Dot(U);
        if (hp > 0 && (style == Style.Bandana || ammoLift >= 0)) H = hp / 0.48f;   // (the D sash and coat keep their tuned sizes)

        bool helmet = style is Style.Helmet or Style.GuardHelmet;
        float off = (helmet ? 0.004f : style == Style.Bandana ? 0.02f : style == Style.Sash ? 0.014f : style == Style.Strap ? 0.017f
            : style == Style.Vest ? 0.008f : style == Style.HeavyVest ? 0.011f : style == Style.Hood ? 0.016f : 0.016f) * H;
        // the helmet band: between two levels on the helmet, part way from the head bone up to the crown
        float bandLo = 0, bandHi = 0;
        if (helmet)
        {
            float top = float.MinValue;
            for (int si = 0; si < mesh.GetSurfaceCount(); si++)
            {
                var a = Arrays(mesh, si);
                if (a[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.Nil) continue;
                var pos = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var bon = a[(int)Mesh.ArrayType.Bones].AsInt32Array(); var wei = a[(int)Mesh.ArrayType.Weights].AsFloat32Array();
                for (int i = 0; i < pos.Length; i++)
                {
                    int b = bon[i * 4]; float w = wei[i * 4];
                    for (int k = 1; k < 4; k++) if (wei[i * 4 + k] > w) { w = wei[i * 4 + k]; b = bon[i * 4 + k]; }
                    if (b >= 0 && b < ok.Length && ok[b]) top = Mathf.Max(top, pos[i].Dot(U));
                }
            }
            if (top == float.MinValue) return null;
            float h0 = cHead.Dot(U), mid = h0 + (top - h0) * BandAt, half = BandW * H / 2;
            bandLo = mid - half; bandHi = mid + half;
        }
        // a long coat (user 2026-12-10): the body's shell down to the waist, then a skirt hung from the
        // pelvis down to the knees (so it doesn't split round each leg)
        float waistY = cPelvis.Dot(U) + 0.03f * H, hemY = cPelvis.Dot(U) - 0.17f * H; // just above the knee (0.27 hung to the shins, user 2026-12-10)
        // the cut: keep where f(v) >= 0 for each plane
        var planes = new List<System.Func<Vector3, float>>();
        Vector3 sashN = Vector3.Zero; Vector3 sashC = Vector3.Zero; float sashW = 0.065f * H;
        if (style == Style.Bandana)
        {
            // round the neck, just under the jaw
            float nh = cHead.Dot(U);
            planes.Add(p => p.Dot(U) - (nh - 0.11f * H));
            planes.Add(p => (nh - 0.02f * H) - p.Dot(U));
            bandLo = nh - 0.11f * H; bandHi = nh - 0.02f * H;
        }
        else if (helmet)
        {
            planes.Add(p => p.Dot(U) - bandLo);
            planes.Add(p => bandHi - p.Dot(U));
        }
        else if (style == Style.Strap)
        {
            // a bag's strap: over the left shoulder to the right hip (the other way to a bandolier), narrower
            sashW = 0.034f * H;
            sashC = cChest.Lerp(cHead, AmmoLift);   // over the chest, like a bandolier
            sashN = new Basis(F, Mathf.DegToRad(-42)) * U;
            planes.Add(p => sashW / 2 - (p - sashC).Dot(sashN));
            planes.Add(p => sashW / 2 + (p - sashC).Dot(sashN));
        }
        else if (style is Style.Vest or Style.HeavyVest)
        {
            // the torso from the waist up (the torso's bones only: no arms, no neck)
            planes.Add(p => p.Dot(U) - (waistY + (style == Style.HeavyVest ? -0.01f : 0.03f) * H));
        }
        else if (style == Style.Hood)
        {
            // the head and the top of the neck, the face left open from the brow to the chin (a hazmat suit's visor)
            float hy = cHead.Dot(U), fz = cHead.Dot(F);
            planes.Add(p => p.Dot(U) - (hy + HoodNeck * H));
            // below the head bone only the neck itself, not a collar weighted to it (the clerk's blouse)
            var hAxis = cHead - U * hy;
            planes.Add(p => Mathf.Max(p.Dot(U) - hy, 0.055f * H - ((p - U * p.Dot(U)) - hAxis).Length()));
            planes.Add(p => Mathf.Max(fz + HoodFace * H - p.Dot(F), Mathf.Max(p.Dot(U) - (hy + HoodBrow * H), (hy + HoodChin * H) - p.Dot(U))));
        }
        else if (style == Style.Sash)
        {
            // a loop round the torso through the right shoulder and the left hip
            sashC = ammoLift < 0 ? cChest.Lerp(cPelvis, 0.3f) : cChest.Lerp(cHead, ammoLift);   // a bandolier sits higher, over the chest
            sashN = new Basis(F, Mathf.DegToRad(42)) * U;
            planes.Add(p => sashW / 2 - (p - sashC).Dot(sashN));
            planes.Add(p => sashW / 2 + (p - sashC).Dot(sashN));
        }
        else
        {
            planes.Add(p => p.Dot(U) - (waistY - 0.02f * H));
        }
        float neckY = cHead.Dot(U) - 0.09f * H;
        if (style == Style.Coat)
        {
            // a collar, not a shelf (user 2026-12-11: on the woman the flat cut ran across her shoulders): the coat comes
            // up over the shoulders to just under the jaw, and only a round hole for the neck is taken out above neckY
            var neckAxis = cHead - U * cHead.Dot(U);
            float topY = cHead.Dot(U) - 0.035f * H, neckR = 0.055f * H;
            planes.Add(p => topY - p.Dot(U));
            planes.Add(p => Mathf.Max(neckY - p.Dot(U), ((p - U * p.Dot(U)) - neckAxis).Length() - neckR));
        }

        var outV = new List<Vector3>(); var outN = new List<Vector3>(); var outUV = new List<Vector2>();
        var outB = new List<int>(); var outW = new List<float>();
        for (int si = 0; si < mesh.GetSurfaceCount(); si++)
        {
            var a = Arrays(mesh, si);
            if (a[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.Nil) continue;
            var pos = a[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var nrm = a[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var bon = a[(int)Mesh.ArrayType.Bones].AsInt32Array();
            var wei = a[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            var idx = a[(int)Mesh.ArrayType.Index].AsInt32Array();
            SV V(int i) => new() { P = pos[i], N = nrm.Length > i ? nrm[i] : Vector3.Up, B0 = bon[i * 4], B1 = bon[i * 4 + 1], B2 = bon[i * 4 + 2], B3 = bon[i * 4 + 3], W0 = wei[i * 4], W1 = wei[i * 4 + 1], W2 = wei[i * 4 + 2], W3 = wei[i * 4 + 3] };
            bool Dom(int i)
            {
                int b = bon[i * 4]; float w = wei[i * 4];
                for (int k = 1; k < 4; k++) if (wei[i * 4 + k] > w) { w = wei[i * 4 + k]; b = bon[i * 4 + k]; }
                return b >= 0 && b < ok.Length && ok[b];
            }
            for (int t = 0; t + 2 < idx.Length; t += 3)
            {
                int i0 = idx[t], i1 = idx[t + 1], i2 = idx[t + 2];
                if (!Dom(i0) || !Dom(i1) || !Dom(i2)) continue;
                var poly = new List<SV> { V(i0), V(i1), V(i2) };
                if (style == Style.Coat)
                {
                    // open down the front below the collar; no collar above the neck
                    var cen = (poly[0].P + poly[1].P + poly[2].P) / 3;
                }
                foreach (var f in planes)
                {
                    var next = new List<SV>();
                    for (int k = 0; k < poly.Count; k++)
                    {
                        var A = poly[k]; var B = poly[(k + 1) % poly.Count];
                        float fa = f(A.P), fb = f(B.P);
                        if (fa >= 0) next.Add(A);
                        if ((fa >= 0) != (fb >= 0)) next.Add(A.Lerp(B, fa / (fa - fb)));
                    }
                    poly = next;
                    if (poly.Count < 3) break;
                }
                if (poly.Count < 3) continue;
                for (int k = 1; k + 1 < poly.Count; k++)
                    foreach (var v in new[] { poly[0], poly[k], poly[k + 1] })
                    {
                        outV.Add(v.P + v.N * off); outN.Add(v.N);
                        var rel = v.P - (style is Style.Sash or Style.Strap ? sashC : cChest);
                        float ang = Mathf.Atan2(rel.Dot(R), rel.Dot(F));
                        outUV.Add(helmet || style == Style.Bandana ? new Vector2(ang / Mathf.Tau * 6f, 0.15f + 0.7f * (bandHi - v.P.Dot(U)) / (bandHi - bandLo)) : style is Style.Sash or Style.Strap ? new Vector2(ang / Mathf.Tau * 7f, 0.5f + rel.Dot(sashN) / sashW) : new Vector2(ang / Mathf.Tau + 0.5f, Mathf.Max(0.01f, (neckY - v.P.Dot(U)) / (neckY - hemY))));   // (above the old neckline it wrapped round to the hem's band)
                        outB.Add(v.B0); outB.Add(v.B1); outB.Add(v.B2); outB.Add(v.B3);
                        outW.Add(v.W0); outW.Add(v.W1); outW.Add(v.W2); outW.Add(v.W3);
                    }
            }
        }
        if (style == Style.Coat && ScpcbD.Core.CmdArgs.All.Contains("--leaderdbg"))
        {
            var cnt = new int[sk.GetBoneCount()]; var hi = new float[sk.GetBoneCount()];
            for (int si = 0; si < mesh.GetSurfaceCount(); si++)
            {
                var a = Arrays(mesh, si);
                if (a[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.Nil) continue;
                var pos = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var bon = a[(int)Mesh.ArrayType.Bones].AsInt32Array(); var wei = a[(int)Mesh.ArrayType.Weights].AsFloat32Array();
                for (int i = 0; i < pos.Length; i++)
                {
                    int b = bon[i * 4]; float w = wei[i * 4];
                    for (int k = 1; k < 4; k++) if (wei[i * 4 + k] > w) { w = wei[i * 4 + k]; b = bon[i * 4 + k]; }
                    if (b >= 0 && b < cnt.Length) { cnt[b]++; hi[b] = Mathf.Max(hi[b], pos[i].Dot(U)); }
                }
            }
            for (int i = 0; i < cnt.Length; i++) if (cnt[i] > 0) GD.Print($"[leader] coat bone {sk.GetBoneName(i)} ok {ok[i]} verts {cnt[i]} top {hi[i]:0.00}");
            GD.Print($"[leader] neckY {neckY:0.00} waist {waistY:0.00} chest {cChest.Dot(U):0.00} head {cHead.Dot(U):0.00}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--leaderdbg")) GD.Print($"[leader] shell {style}: H {H:0.00} chest {cChest.Dot(U):0.00} pelvis {cPelvis.Dot(U):0.00} head {cHead.Dot(U):0.00} band {bandLo:0.00}..{bandHi:0.00} verts {outV.Count}");
        if (helmet && ScpcbD.Core.CmdArgs.All.Contains("--leaderdbg")) GD.Print($"[leader] band {bandLo:0.00}..{bandHi:0.00} head {cHead.Dot(U):0.00} verts {outV.Count}");
        if (style == Style.Coat && outV.Count > 0)
        {
            // the skirt: rings from the waist to the knees, as wide as the hips and both thighs together
            int pelvisBone = -1;
            for (int i = 0; i < sk.GetBoneCount() && pelvisBone < 0; i++) if (sk.GetBoneName(i).Contains("Pelvis", System.StringComparison.OrdinalIgnoreCase)) pelvisBone = i;
            if (pelvisBone < 0) for (int i = 0; i < sk.GetBoneCount() && pelvisBone < 0; i++) if (sk.GetBoneName(i).Contains("Torso", System.StringComparison.OrdinalIgnoreCase)) pelvisBone = i;
            if (pelvisBone >= 0)
            {
                const int A = 28, Rn = 7;
                var axis = cPelvis - U * cPelvis.Dot(U);
                var samples = new List<Vector3>();
                // only the hips and legs set its width (the arms hang beside the hips in the bind pose)
                var legBone = new bool[sk.GetBoneCount()];
                for (int i = 0; i < legBone.Length; i++) { string n = sk.GetBoneName(i).ToLowerInvariant(); legBone[i] = n.Contains("pelvis") || n.Contains("thigh") || n.Contains("calf") || n.Contains("leg") || n.Contains("spine") || n == "torso"; }
                for (int si = 0; si < mesh.GetSurfaceCount(); si++)
                {
                    var sa = Arrays(mesh, si);
                    if (sa[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.Nil) continue;
                    var vp = sa[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var vb = sa[(int)Mesh.ArrayType.Bones].AsInt32Array(); var vw = sa[(int)Mesh.ArrayType.Weights].AsFloat32Array();
                    for (int i = 0; i < vp.Length; i++)
                    {
                        int b = vb[i * 4]; float w = vw[i * 4];
                        for (int k = 1; k < 4; k++) if (vw[i * 4 + k] > w) { w = vw[i * 4 + k]; b = vb[i * 4 + k]; }
                        if (b >= 0 && b < legBone.Length && legBone[b]) samples.Add(vp[i]);
                    }
                }
                var ring = new Vector3[Rn + 1, A + 1];
                for (int r = 0; r <= Rn; r++)
                {
                    float t = r / (float)Rn, y = Mathf.Lerp(waistY, hemY, t);
                    var rad = new float[A];
                    foreach (var q in samples)
                    {
                        if (Mathf.Abs(q.Dot(U) - y) > 0.035f * H) continue;
                        var d = q - U * q.Dot(U) - axis;
                        float a = Mathf.Atan2(d.Dot(R), d.Dot(F));
                        int bin = ((int)Mathf.Round((a / Mathf.Tau + 1f) * A)) % A;
                        float len = d.Length();
                        if (len < 0.16f * H) for (int k = -1; k <= 1; k++) { int bb = (bin + k + A) % A; rad[bb] = Mathf.Max(rad[bb], len * (k == 0 ? 1f : 0.97f)); }
                    }
                    float mean = 0; int cnt = 0; foreach (var v in rad) if (v > 0) { mean += v; cnt++; }
                    mean = cnt > 0 ? mean / cnt : 0.12f * H;
                    for (int k = 0; k < A; k++) if (rad[k] <= 0) rad[k] = mean;
                    var sm = new float[A];
                    for (int k = 0; k < A; k++) sm[k] = Mathf.Max(rad[k], (rad[(k + A - 1) % A] + rad[(k + 1) % A]) / 2);
                    for (int k = 0; k <= A; k++)
                    {
                        float a = k / (float)A * Mathf.Tau;
                        var dir = F * Mathf.Cos(a) + R * Mathf.Sin(a);
                        float rr = sm[k % A] + off + 0.004f * H + t * t * 0.008f * H; // barely any flare: a coat, not a dress
                        ring[r, k] = axis + U * y + dir * rr;
                    }
                }
                // later rings never narrower than the one above (a coat hangs, it doesn't hug the knees)
                for (int r = 1; r <= Rn; r++)
                    for (int k = 0; k <= A; k++)
                    {
                        var above = ring[r - 1, k] - U * ring[r - 1, k].Dot(U) - axis; var me = ring[r, k] - U * ring[r, k].Dot(U) - axis;
                        if (me.Length() < above.Length()) ring[r, k] = axis + U * ring[r, k].Dot(U) + above;
                    }
                void Add(Vector3 p, Vector3 n, float u, float v) { outV.Add(p); outN.Add(n); outUV.Add(new Vector2(u, v)); outB.Add(pelvisBone); outB.Add(0); outB.Add(0); outB.Add(0); outW.Add(1); outW.Add(0); outW.Add(0); outW.Add(0); }
                Vector3 Nrm(Vector3 p) { var d = p - U * p.Dot(U) - axis; return d.Normalized(); }
                float V(Vector3 p) => (neckY - p.Dot(U)) / (neckY - hemY);
                for (int r = 0; r < Rn; r++)
                    for (int k = 0; k < A; k++)
                    {
                        if (k == A - 1) continue; // a narrow opening down the front (two segments showed a dark slot, user 2026-12-11)
                        // u: front at 0.5 (k = 0 is straight ahead)
                        float u0 = k / (float)A + 0.5f, u1 = (k + 1) / (float)A + 0.5f;
                        var p00 = ring[r, k]; var p01 = ring[r, k + 1]; var p10 = ring[r + 1, k]; var p11 = ring[r + 1, k + 1];
                        Add(p00, Nrm(p00), u0, V(p00)); Add(p10, Nrm(p10), u0, V(p10)); Add(p11, Nrm(p11), u1, V(p11));
                        Add(p00, Nrm(p00), u0, V(p00)); Add(p11, Nrm(p11), u1, V(p11)); Add(p01, Nrm(p01), u1, V(p01));
                    }
            }
        }
        if (outV.Count < 3) return null;
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = outV.ToArray();
        arr[(int)Mesh.ArrayType.Normal] = outN.ToArray();
        arr[(int)Mesh.ArrayType.TexUV] = outUV.ToArray();
        arr[(int)Mesh.ArrayType.Bones] = outB.ToArray();
        arr[(int)Mesh.ArrayType.Weights] = outW.ToArray();
        var am = new ArrayMesh();
        am.AddArrays(Mesh.PrimitiveType.Triangles, arr);
        if (ScpcbD.Core.CmdArgs.All.Contains("--leaderlog")) GD.Print($"leader shell {style}: {outV.Count / 3} triangles");
        return am;
    }

    // ------------------------------------------------------------------ meshes

    /// <summary>A band round an ellipse (half axes a across, b deep), width w, tipped by <paramref name="tilt"/>
    /// degrees about the front axis (a sash from shoulder to hip).</summary>
    static ArrayMesh Ring(float a, float b, float w, float tilt)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int N = 28;
        var rot = new Basis(new Vector3(0, 0, 1), Mathf.DegToRad(tilt));
        var verts = new List<(Vector3 lo, Vector3 hi, Vector3 n, float u)>();
        for (int i = 0; i <= N; i++)
        {
            float t = i / (float)N * Mathf.Tau;
            var p = new Vector3(Mathf.Cos(t) * a, 0, Mathf.Sin(t) * b);
            var n = new Vector3(Mathf.Cos(t) / a, 0, Mathf.Sin(t) / b).Normalized();
            verts.Add((rot * (p - Vector3.Up * w / 2), rot * (p + Vector3.Up * w / 2), rot * n, i / (float)N * 6f));
        }
        for (int i = 0; i < N; i++)
        {
            var (l0, h0, n0, u0) = verts[i]; var (l1, h1, n1, u1) = verts[i + 1];
            Quad(st, l0, h0, h1, l1, n0, n1, u0, u1);
        }
        st.Index();
        return st.Commit();
    }

    /// <summary>An open coat: an elliptic shell from the shoulders down <paramref name="len"/>, open at the
    /// front, flaring a little at the hem, with a raised collar.</summary>
    static ArrayMesh Coat(float a, float b, float len)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int N = 24;
        float gap = 0.32f; // radians either side of the front left open
        float t0 = -Mathf.Pi / 2 + gap, t1 = 3 * Mathf.Pi / 2 - gap; // -z is front: front is at t = -pi/2
        Vector3 P(float t, float y, float flare) => new(Mathf.Cos(t) * a * flare, y, Mathf.Sin(t) * b * flare);
        Vector3 Nn(float t) => new Vector3(Mathf.Cos(t) / a, 0, Mathf.Sin(t) / b).Normalized();
        for (int i = 0; i < N; i++)
        {
            float ta = Mathf.Lerp(t0, t1, i / (float)N), tb = Mathf.Lerp(t0, t1, (i + 1) / (float)N);
            // shoulders to hem
            Quad(st, P(ta, -len, 1.12f), P(ta, 0, 1f), P(tb, 0, 1f), P(tb, -len, 1.12f), Nn(ta), Nn(tb), i / (float)N, (i + 1) / (float)N);
            // the collar: a short band standing up and out from the neckline
            Quad(st, P(ta, 0, 0.62f), P(ta, 0.07f * len, 0.7f), P(tb, 0.07f * len, 0.7f), P(tb, 0, 0.62f), Nn(ta), Nn(tb), i / (float)N, (i + 1) / (float)N);
            // the shoulder yoke: from the collar out to the coat's top edge
            Quad(st, P(ta, 0, 1f), P(ta, 0.01f * len, 0.62f), P(tb, 0.01f * len, 0.62f), P(tb, 0, 1f), Vector3.Up, Vector3.Up, i / (float)N, (i + 1) / (float)N);
        }
        st.Index();
        return st.Commit();
    }

    static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, float ua, float ub)
    {
        void V(Vector3 p, Vector3 n, float u, float v) { st.SetNormal(n); st.SetUV(new Vector2(u, v)); st.AddVertex(p); }
        V(a, na, ua, 1); V(b, na, ua, 0); V(c, nb, ub, 0);
        V(a, na, ua, 1); V(c, nb, ub, 0); V(d, nb, ub, 1);
    }

    // ------------------------------------------------------------------ materials

    static StandardMaterial3D? _paper, _coat, _helmet;

    /// <summary>Toilet paper: off-white with a faint quilting and a perforation line every sheet.</summary>
    static StandardMaterial3D? _ammo, _bandana;
    /// <summary>A leather bandolier: brass rifle rounds in loops along a dark strap.</summary>
    static StandardMaterial3D AmmoMat()
    {
        if (_ammo != null) return _ammo;
        var img = Image.CreateEmpty(64, 32, false, Image.Format.Rgb8);
        for (int x = 0; x < 64; x++)
            for (int y = 0; y < 32; y++)
            {
                var c = new Color(0.22f, 0.15f, 0.08f);                        // the strap
                if (y < 3 || y > 28) c = new Color(0.14f, 0.09f, 0.05f);         // stitched edges
                int cx = x % 8;
                if (y is >= 4 and <= 27 && cx is >= 2 and <= 5)
                {
                    float sh = cx is 3 or 4 ? 1f : 0.75f;
                    c = y <= 9 ? new Color(0.55f, 0.36f, 0.2f) * sh : new Color(0.78f, 0.6f, 0.22f) * sh;   // copper tip, brass case
                    if (y is >= 14 and <= 17) c = new Color(0.2f, 0.13f, 0.07f);   // the loop over it
                }
                img.SetPixel(x, y, c);
            }
        img.GenerateMipmaps();
        return _ammo = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img), Roughness = 0.55f, Metallic = 0.25f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    }

    /// <summary>A red paisley-ish bandana.</summary>
    static StandardMaterial3D BandanaMat()
    {
        if (_bandana != null) return _bandana;
        var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgb8);
        for (int x = 0; x < 32; x++)
            for (int y = 0; y < 32; y++)
            {
                var c = new Color(0.62f, 0.05f, 0.05f);
                if ((x * 7 + y * 3) % 11 == 0 || (x % 8 == 4 && y % 8 == 4)) c = new Color(0.9f, 0.85f, 0.8f);   // the little white print
                if (x + y is 15 or 16) c = new Color(0.45f, 0.03f, 0.03f);
                img.SetPixel(x, y, c);
            }
        img.GenerateMipmaps();
        return _bandana = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img), Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    }

    static StandardMaterial3D PaperMat()
    {
        if (_paper != null) return _paper;
        var img = Image.CreateEmpty(64, 32, false, Image.Format.Rgb8);
        var rng = new System.Random(7);
        for (int x = 0; x < 64; x++)
            for (int y = 0; y < 32; y++)
            {
                float v = 0.93f + (float)rng.NextDouble() * 0.05f;
                if (((x / 4) + (y / 4)) % 2 == 0) v -= 0.025f;         // quilting
                if (x % 32 == 0 && y % 3 != 0) v -= 0.12f;              // perforations
                img.SetPixel(x, y, new Color(v, v, v * 0.98f));
            }
        img.GenerateMipmaps();
        return _paper = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img), Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    }

    /// <summary>The outer lab coat: off-white cotton, a shade greyer than the one under it, drawn with a
    /// buttoned front seam, lapels at the neck, two hip pockets and a hem (u: round the body, front at 0.5;
    /// v: neck 0 to hem 1).</summary>
    static StandardMaterial3D CoatMat()
    {
        if (_coat != null) return _coat;
        const int W = 256, Hh = 256;
        var img = Image.CreateEmpty(W, Hh, false, Image.Format.Rgb8);
        var rng = new System.Random(11);
        for (int x = 0; x < W; x++)
            for (int y = 0; y < Hh; y++)
            {
                float u = x / (float)W, v = y / (float)Hh, du = Mathf.Abs(u - 0.5f);
                float c = 0.8f + (float)rng.NextDouble() * 0.03f + ((x + y) % 3 == 0 ? -0.015f : 0);
                if (v < 0.32f && du < (0.32f - v) * 0.22f + 0.004f) c *= du > (0.32f - v) * 0.22f - 0.006f ? 0.62f : 0.9f; // lapels: a fold line and their shade
                if (v >= 0.3f && du < 0.004f) c *= 0.6f;                                                                    // the front edge
                if (v >= 0.3f && v < 0.95f && Mathf.Abs(du - 0.012f) < 0.004f && ((int)(v * 100) % 13) < 2) c *= 0.55f;       // buttons
                foreach (float pu in new[] { 0.5f - 0.11f, 0.5f + 0.11f })                                                   // hip pockets
                    if (Mathf.Abs(u - pu) < 0.045f && v > 0.62f && v < 0.8f && (Mathf.Abs(u - pu) > 0.041f || v < 0.625f || v > 0.795f)) c *= 0.7f;
                if (v > 0.965f) c *= 0.72f;                                                                                  // the hem
                img.SetPixel(x, y, new Color(c, c, c * 1.03f));
            }
        img.GenerateMipmaps();
        return _coat = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img), Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Back };
    }

    /// <summary>The helmet band: white with a red stripe through it (a squad leader's marking).</summary>
    static StandardMaterial3D HelmetMat()
    {
        if (_helmet != null) return _helmet;
        var img = Image.CreateEmpty(32, 16, false, Image.Format.Rgb8);
        for (int x = 0; x < 32; x++)
            for (int y = 0; y < 16; y++)
                img.SetPixel(x, y, y is >= 5 and <= 10 ? new Color(0.75f, 0.08f, 0.06f) : new Color(0.88f, 0.88f, 0.86f));
        img.GenerateMipmaps();
        return _helmet = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img), Roughness = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    }
}
