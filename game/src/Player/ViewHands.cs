using System.Collections.Generic;
using Godot;

namespace ScpcbD.Player;

/// <summary>
/// D-9341's hands for the first-person weapons (user 2026-12-11: "model the hands better", then "the hands DO NOT
/// look right"). Built as smooth swept meshes, not stuck-together capsules: each finger is one continuous tube that
/// tapers from the knuckle to a rounded tip and bends smoothly at its joints; the palm is a flattened oval tube
/// from the wrist to the knuckles that the fingers and thumb grow out of; the forearm runs into the jumpsuit cuff
/// and sleeve. Matte skin, the view-model shader (walls never cut them), all in the weapon's own space.
/// </summary>
public static class ViewHands
{
    public sealed class Grip
    {
        /// <summary>Middle of the palm's surface, where it lies against the grip.</summary>
        public Vector3 Palm;
        /// <summary>From the wrist toward the knuckles, before the fingers bend.</summary>
        public Vector3 Dir;
        /// <summary>Across the hand toward the index finger (and the thumb).</summary>
        public Vector3 Across;
        /// <summary>Out of the palm, toward what it holds: the fingers curl this way.</summary>
        public Vector3 Normal;
        /// <summary>Bend at each finger's three joints (degrees), index first; null = a firm grip.</summary>
        public float[][]? Curl;
        /// <summary>Which way the thumb's last two joints lie; ThumbCurl bends the tip toward Normal.</summary>
        public Vector3 ThumbDir;
        public float ThumbCurl = 25;
        public Vector3 Elbow;
        public bool Left;
        /// <summary>Thick insulated gloves over the hand (SCP-104 and SCP-113 are handled in them).</summary>
        public bool Glove;
        /// <summary>Close the fingers on what is held, from how they were set (off: exactly as set).</summary>
        public bool Fit = true;
        /// <summary>Where the tip of the thumb goes, instead of ThumbDir and ThumbCurl.</summary>
        public Vector3? ThumbAt;
    }

    static readonly Color Skin = new(0.72f, 0.53f, 0.43f);   // matte skin, a shade darker so it doesn't read pale under CB's lights

    static ShaderMaterial Mat(Color c, float fill, float rough, float metal = 0)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/viewmodel.gdshader") };
        m.SetShaderParameter(Sn.Of("tint"), c); m.SetShaderParameter(Sn.Of("fill"), fill);
        m.SetShaderParameter(Sn.Of("rough"), rough); m.SetShaderParameter(Sn.Of("metal"), metal);
        return m;
    }

    /// <summary>A smooth tube along a path: elliptical rings (half-widths a across `side`, b across `up`), the
    /// ring frame from each point's tangent and a reference up; rounded caps at both ends.</summary>
    // a strip of the fingertip's surface, from `from` to `to` metres back from the end: halfAngle 70 degrees either side of the
    // back, pushed out by `lift` at the middle and tucked under the skin at the edges; the root end rounds off
    static ArrayMesh NailShell(Vector3 end, Vector3 tipDir, Vector3 backOut, Vector3 side, float rx, float ry, float len, float from, float to, float extra = 0f)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        const int U = 10, V = 8; float half = Mathf.DegToRad(68f), lift = 0.0009f + extra;
        Vector3 P(int u, int v)
        {
            float t = (float)v / V, back = Mathf.Lerp(from, to, t);           // metres back from the end
            float root = Mathf.Clamp((len - back) / (len * 0.35f), 0f, 1f);     // narrows into a round cuticle
            float w = half * Mathf.Sqrt(root);
            float a = Mathf.Lerp(-w, w, (float)u / U), e = Mathf.Cos(a / half * Mathf.Pi * 0.5f);   // 1 at the middle, 0 at the rim
            float rr = 1f + (lift * e - 0.0006f * (1 - e)) / ry;
            return end - tipDir * back + (backOut * Mathf.Cos(a) * ry + side * Mathf.Sin(a) * rx) * rr;
        }
        for (int v = 0; v < V; v++)
            for (int u = 0; u < U; u++)
            {
                Vector3 a = P(u, v), b = P(u + 1, v), c = P(u + 1, v + 1), d = P(u, v + 1);
                var n = (b - a).Cross(d - a); if (n.Dot(backOut) < 0) { (b, d) = (d, b); (a, c) = (a, c); }
                st.AddVertex(a); st.AddVertex(b); st.AddVertex(c);
                st.AddVertex(a); st.AddVertex(c); st.AddVertex(d);
            }
        st.GenerateNormals();
        return st.Commit();
    }

    static ArrayMesh Tube(IList<Vector3> pts, IList<Vector2> rad, Vector3 upRef, int seg = 14, bool capStart = true)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rings = new List<(Vector3 c, Vector3 side, Vector3 up, Vector2 r)>();
        int n = pts.Count;
        Vector3 Tan(int i) => (pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)]).Normalized();
        (Vector3 side, Vector3 up) Frame(Vector3 t)
        {
            var side = t.Cross(upRef);
            if (side.LengthSquared() < 1e-6f) side = t.Cross(Vector3.Right);
            side = side.Normalized();
            return (side, side.Cross(t).Normalized() * (side.Cross(t).Dot(upRef) < 0 ? -1 : 1));
        }
        // the start cap: rings shrinking back past the first point
        var t0 = Tan(0); var f0 = Frame(t0);
        if (capStart)
            for (int k = 3; k >= 1; k--)
            {
                float a = k / 4f * Mathf.Pi / 2;
                rings.Add((pts[0] - t0 * Mathf.Sin(a) * Mathf.Min(rad[0].X, rad[0].Y), f0.side, f0.up, rad[0] * Mathf.Cos(a)));
            }
        for (int i = 0; i < n; i++) { var f = Frame(Tan(i)); rings.Add((pts[i], f.side, f.up, rad[i])); }
        var tn = Tan(n - 1); var fn = Frame(tn);
        for (int k = 1; k <= 4; k++)
        {
            float a = k / 4f * Mathf.Pi / 2;
            rings.Add((pts[n - 1] + tn * Mathf.Sin(a) * Mathf.Min(rad[n - 1].X, rad[n - 1].Y), fn.side, fn.up, rad[n - 1] * Mathf.Max(0.02f, Mathf.Cos(a))));
        }
        float v = 0;
        for (int r = 0; r < rings.Count; r++)
        {
            if (r > 0) v += rings[r].c.DistanceTo(rings[r - 1].c) * 20;
            var (c, side, up, rr) = rings[r];
            for (int k = 0; k <= seg; k++)
            {
                float ang = k * Mathf.Tau / seg, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                var p = c + side * rr.X * cs + up * rr.Y * sn;
                var nrm = (side * rr.Y * cs + up * rr.X * sn).Normalized();
                st.SetNormal(nrm); st.SetUV(new Vector2(k / (float)seg, v)); st.AddVertex(p);
            }
        }
        int w = seg + 1;
        for (int r = 0; r < rings.Count - 1; r++)
            for (int k = 0; k < seg; k++)
            {
                int a = r * w + k, b = a + 1, c2 = a + w, d = c2 + 1;
                st.AddIndex(a); st.AddIndex(c2); st.AddIndex(b);
                st.AddIndex(b); st.AddIndex(c2); st.AddIndex(d);
                st.AddIndex(a); st.AddIndex(b); st.AddIndex(c2);   // both windings: the view-model shader culls nothing anyway,
                st.AddIndex(b); st.AddIndex(d); st.AddIndex(c2);   // and a tube's inside never shows
            }
        st.GenerateTangents();   // for the skin's bump map
        return st.Commit();
    }

    static Texture2D? _skinTex, _skinNrm;
    /// <summary>Skin, not clay (user 2026-12-12: "the hand isnt very textured so it looks kinda like a clay hand"): a seamless
    /// mottled albedo (warm and cool patches, faint redness) and a fine bump map of pores and little creases.</summary>
    static void SkinTextures()
    {
        if (_skinTex != null) return;
        var mottle = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = 0.02f, FractalOctaves = 3, Seed = 9341 };
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.95f, 0.86f, 0.81f)); ramp.SetColor(1, new Color(1.02f, 0.94f, 0.88f));
        ramp.AddPoint(0.45f, new Color(1f, 0.9f, 0.84f)); ramp.AddPoint(0.7f, new Color(0.98f, 0.91f, 0.85f));
        _skinTex = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, Noise = mottle, ColorRamp = ramp, GenerateMipmaps = true };
        var pores = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular, Frequency = 0.16f, CellularReturnType = FastNoiseLite.CellularReturnTypeEnum.Distance2Sub, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = 2, Seed = 34 };
        _skinNrm = new NoiseTexture2D { Width = 256, Height = 256, Seamless = true, Noise = pores, AsNormalMap = true, BumpStrength = 1.2f, GenerateMipmaps = true };
    }

    /// <summary>A path bending smoothly: straight runs of the given lengths turned by the given angles (degrees)
    /// about an axis, with extra points round each joint so the bend is a curve, not a kink.</summary>
    static (List<Vector3> pts, List<float> at) Bent(Vector3 start, Vector3 dir, Vector3 axis, float[] len, float[] bend)
    {
        var pts = new List<Vector3> { start }; var at = new List<float> { 0 };
        var p = start; float ang = 0, total = 0;
        for (int j = 0; j < len.Length; j++)
        {
            // half the joint's bend before the joint's arc, half after
            int steps = 4;
            for (int s = 1; s <= steps; s++)
            {
                float a0 = ang + bend[j] * (s - 0.5f) / steps;
                var d = dir.Rotated(axis, Mathf.DegToRad(a0));
                p += d * (len[j] / steps);
                total += len[j] / steps;
                pts.Add(p); at.Add(total);
            }
            ang += bend[j];
        }
        return (pts, at);
    }

    /// <summary>Has the hands ready before the first thing is held (--bake-hands: writes them to their file and quits).</summary>
    public static void Preload() { if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--bake-hands") >= 0) { HandSculpt.Bake(); (Engine.GetMainLoop() as SceneTree)?.Quit(); } else HandSculpt.Preload(); }
    static ShaderMaterial? _skinMat, _gloveMat, _clothMat; static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Grip, Posed> _posed = new(), _posedGlove = new();
    sealed record Posed(ArrayMesh Mesh, float Shift);
    static ShaderMaterial Painted(float rough, float spec, float scale, float depth) { SkinTextures(); var m = Mat(Colors.White, 0f, rough); m.SetShaderParameter(Sn.Of("vcol"), true); m.SetShaderParameter(Sn.Of("normal_tex"), _skinNrm!); m.SetShaderParameter(Sn.Of("use_normal"), true); m.SetShaderParameter(Sn.Of("normal_depth"), depth); m.SetShaderParameter(Sn.Of("triplanar"), true); m.SetShaderParameter(Sn.Of("tri_scale"), scale); m.SetShaderParameter(Sn.Of("spec"), spec); return m; }
    /// <summary>The sleeve's cloth (SCP-198's hand wears it too).</summary>
    public static ShaderMaterial Cloth => _clothMat ??= Painted(0.95f, 0.15f, 26f, 0.5f);

    /// <summary>The sculpted hand (HandSculpt) in this grip, its fingers closed on whatever is in the parent already; its forearm, in its sleeve, is
    /// a node of its own at the wrist, so that a moving hand's arm can be turned to run off the screen the right way ("rest": how it lies as built).</summary>
    public static Node3D Build(Node3D parent, Grip g)
    {
        var skin = g.Glove ? _gloveMat ??= Painted(0.9f, 0.2f, 14f, 0.4f) : _skinMat ??= Painted(0.55f, 0.36f, 11f, 0.18f);
        void Add(Node3D to, Mesh m, Material mat, Transform3D? t = null) => to.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = t ?? Transform3D.Identity });
        var dir = g.Dir.Normalized(); var nrm = (g.Normal - dir * g.Normal.Dot(dir)).Normalized();
        // which way the index (and thumb) side lies is fixed by the hand: a right hand's is fingers x palm-normal, a left hand's
        // the other way (user 2026-12-12: "looks like the left hand is holding the knife" - a spec had it backwards, and the
        // rig built a left hand on the right arm). Across only has to agree in sign.
        var acr = g.Left ? nrm.Cross(dir).Normalized() : dir.Cross(nrm).Normalized(); if (acr.Dot(g.Across) < 0) GD.PushWarning($"ViewHands: Across {g.Across} is the other hand's index side for this palm; using {acr}");
        var core = g.Palm - nrm * 0.013f; var own = new Transform3D(new Basis(acr, nrm, dir), core); bool mirrored = own.Basis.Determinant() < 0; var table = g.Glove ? _posedGlove : _posed;
        if (!table.TryGetValue(g, out var was) || !GodotObject.IsInstanceValid(was.Mesh))
        {
            float shift = 0; var back = own.AffineInverse(); var td = (back.Basis * g.ThumbDir).Normalized(); var ax = td.Cross(Vector3.Up); ax = ax.LengthSquared() < 1e-6f ? Vector3.Right : ax.Normalized();
            var pose = new HandSculpt.Pose(g.Curl ?? new[] { new[] { 70f, 80f, 55f }, new[] { 75f, 85f, 60f }, new[] { 78f, 85f, 60f }, new[] { 80f, 85f, 60f } }, td, td.Rotated(ax, Mathf.DegToRad(g.ThumbCurl)).Normalized()) { Arm = back.Basis * (g.Elbow - (core - dir * 0.062f)).Normalized() };
            if (g.Fit) { var pts = new List<Vector3>(); foreach (var c in parent.GetChildren()) if (c is Node3D m && !m.HasMeta(Sn.Of("rest")) && !m.HasMeta(Sn.Of("hand"))) pts.AddRange(HandSculpt.Points(m, back, 0.15f)); if (pts.Count > 0) { shift = HandSculpt.Settle(pts.ToArray()); own.Origin += nrm * shift; for (int i = 0; i < pts.Count; i++) pts[i] -= new Vector3(0, shift, 0); } if (pts.Count > 0) pose = HandSculpt.Fit(pose, pts.ToArray(), g.ThumbAt == null ? g.ThumbCurl : -1, g.Glove ? 1.18f : 1); } if (g.ThumbAt is { } to) { var (a, b) = HandSculpt.Reach(own.AffineInverse() * to); pose = pose with { Thumb = a, Thumb2 = b }; }
            was = new Posed(HandSculpt.Bent(pose, own, mirrored, g.Glove), shift); table.AddOrUpdate(g, was);
        }
        core += nrm * was.Shift; Add(parent, was.Mesh, skin); parent.GetChild(-1).SetMeta(Sn.Of("hand"), true);
        var wrist = core - dir * 0.062f; var toElbow = (g.Elbow - wrist).Normalized(); float reach = Mathf.Max(0.2f, g.Elbow.DistanceTo(wrist)); var arm = new Node3D { Position = wrist }; arm.SetMeta(Sn.Of("rest"), toElbow); parent.AddChild(arm);
        var up = nrm - toElbow * nrm.Dot(toElbow); up = up.LengthSquared() < 0.02f ? (acr - toElbow * acr.Dot(toElbow)).Normalized() : up.Normalized(); var side = acr - toElbow * acr.Dot(toElbow) - up * acr.Dot(up); side = side.LengthSquared() < 1e-4f ? up.Cross(toElbow) : side.Normalized(); var along = new Basis(side, up, toElbow);
        Add(arm, HandSculpt.Forearm(new Transform3D(along, Vector3.Zero), along.Determinant() < 0), _skinMat ??= Painted(0.55f, 0.36f, 11f, 0.18f));
        if (g.Glove)
        {
            // the glove's gauntlet, flaring over the cuff, with its rolled edge
            var hide = Mat(new Color(0.42f, 0.25f, 0.11f), 0.05f, 0.95f); Add(arm, Tube(new List<Vector3> { toElbow * -0.008f, toElbow * 0.02f, toElbow * 0.07f, toElbow * 0.13f }, new List<Vector2> { new(0.0265f, 0.022f), new(0.034f, 0.028f), new(0.043f, 0.039f), new(0.052f, 0.048f) }, nrm, 28), hide);
            Add(arm, Tube(new List<Vector3> { toElbow * 0.122f, toElbow * 0.134f }, new List<Vector2> { new(0.055f, 0.051f), new(0.055f, 0.051f) }, nrm, 28), Mat(new Color(0.22f, 0.13f, 0.06f), 0.05f, 0.95f));
        }
        var right = up.Cross(toElbow).Normalized(); Add(arm, HandSculpt.Sleeve(Mathf.Snapped(reach, 0.04f)), Cloth, new Transform3D(new Basis(right, up, toElbow), toElbow * 0.036f)); return arm;
    }
}
