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

    public static Node3D Build(Node3D parent, Grip g)
    {
        // no self-lit fill (user 2026-12-12: "make sure they are not brightened"): lit by the room like everything else
        SkinTextures();
        var skin = Mat(Skin, 0f, 0.62f);
        skin.SetShaderParameter(Sn.Of("albedo_tex"), _skinTex); skin.SetShaderParameter(Sn.Of("normal_tex"), _skinNrm);
        skin.SetShaderParameter(Sn.Of("use_normal"), true); skin.SetShaderParameter(Sn.Of("normal_depth"), 0.16f);
        skin.SetShaderParameter(Sn.Of("triplanar"), true); skin.SetShaderParameter(Sn.Of("tri_scale"), 9f); skin.SetShaderParameter(Sn.Of("spec"), 0.3f);
        if (g.Glove) skin = Mat(new Color(0.42f, 0.25f, 0.11f), 0.05f, 0.95f);
        float fat = g.Glove ? 1.2f : 1f;   // the padding
        List<Vector2> Pad(List<Vector2> r) { if (g.Glove) for (int i = 0; i < r.Count; i++) r[i] *= fat; return r; }
        // nails (user 2026-12-12: "the fingernails need to look a little more better"): a pinkish, slightly glossy nail plate
        // set into the fingertip, curved across, with a paler free edge at the tip
        var nail = Mat(new Color(0.92f, 0.7f, 0.64f), 0f, 0.28f); nail.SetShaderParameter(Sn.Of("spec"), 0.55f);
        var nailTip = Mat(new Color(0.9f, 0.78f, 0.72f), 0f, 0.35f); nailTip.SetShaderParameter(Sn.Of("spec"), 0.5f);
        var nailMesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 16, Rings = 8 };
        // the nail is a shell moulded to the fingertip (user 2026-12-12: "the nails still dont fit the fingers" - flat chips were
        // wider than the finger and stood off it): it follows the finger's own oval section, bulges just proud of the skin at the
        // middle and sinks into it at the edges, with a rounded root (cuticle) and a pale free edge flush with the tip
        void Nail(Vector3 end, Vector3 tipDir, Vector3 backOut, float rx, float ry, float len)
        {
            if (g.Glove) return;
            var side = tipDir.Cross(backOut).Normalized();
            Add(NailShell(end, tipDir, backOut, side, rx, ry, len, 0.0012f, len - 0.0006f), nail);
            Add(NailShell(end, tipDir, backOut, side, rx, ry, len, 0f, 0.0028f, 0.00015f), nailTip);
        }
        var sleeve = Mat(new Color(0.78f, 0.38f, 0.1f), 0f, 0.95f);
        var cuff = Mat(new Color(0.62f, 0.29f, 0.07f), 0f, 0.95f);
        void Add(Mesh m, Material mat, Transform3D? t = null) =>
            parent.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = t ?? Transform3D.Identity });

        var dir = g.Dir.Normalized();
        var nrm = (g.Normal - dir * g.Normal.Dot(dir)).Normalized();
        // which way the index (and thumb) side lies is fixed by the hand: a right hand's is fingers x palm-normal, a left hand's
        // the other way (user 2026-12-12: "looks like the left hand is holding the knife" - a spec had it backwards, and the
        // rig built a left hand on the right arm). Across only has to agree in sign.
        var acr = g.Left ? nrm.Cross(dir).Normalized() : dir.Cross(nrm).Normalized();
        if (acr.Dot(g.Across) < 0) GD.PushWarning($"ViewHands: Across {g.Across} is the other hand's index side for this palm; using {acr}");
        var axis = dir.Cross(nrm).Normalized();   // turning about this bends toward the palm side
        var core = g.Palm - nrm * 0.013f;         // the palm's middle, inside the hand

        // the palm: wrist to knuckles, an oval widening and flattening (half-widths across / through the hand)
        var wrist = core - dir * 0.06f;
        var palmPts = new List<Vector3> { wrist, core - dir * 0.035f, core - dir * 0.005f, core + dir * 0.025f, core + dir * 0.042f };
        var palmRad = new List<Vector2> { new(0.027f, 0.02f), new(0.035f, 0.018f), new(0.041f, 0.017f), new(0.045f, 0.0155f), new(0.044f, 0.014f) };
        // shift the palm slightly toward the little finger near the wrist, and the line of knuckles toward the index
        for (int i = 0; i < palmPts.Count; i++) palmPts[i] += acr * (-0.004f + 0.002f * i);
        Add(Tube(palmPts, Pad(palmRad), nrm, 18), skin);

        // the fingers: index, middle, ring, little
        float[] across = { 0.029f, 0.0095f, -0.0095f, -0.027f };
        float[] scale = { 0.95f, 1.0f, 0.95f, 0.8f };
        float[] knuckleBack = { 0.0f, 0.004f, 0.0f, -0.009f };
        float[][] curl = g.Curl ?? new[] { new[] { 70f, 80f, 55f }, new[] { 75f, 85f, 60f }, new[] { 78f, 85f, 60f }, new[] { 80f, 85f, 60f } };
        for (int f = 0; f < 4; f++)
        {
            float s = scale[f], r0 = f == 3 ? 0.0096f : 0.011f;   // (user 2026-12-12: the knuckles looked too skinny)
            var start = core + dir * (0.03f + knuckleBack[f]) + acr * across[f];
            var fanDir = (dir + acr * (across[f] * 0.35f)).Normalized();
            var (pts, at) = Bent(start, fanDir, axis, new[] { 0.024f + 0.03f * s, 0.027f * s, 0.022f * s }, curl[f]);
            float total = at[^1];
            var rad = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++)
            {
                float u = at[i] / total;
                float r = r0 * (1 - 0.3f * u);
                // a slight swelling at the two finger joints
                r *= 1 + 0.06f * Mathf.Exp(-Mathf.Pow((u - 0.55f) * 12, 2)) + 0.05f * Mathf.Exp(-Mathf.Pow((u - 0.8f) * 12, 2));
                rad.Add(new Vector2(r * 1.05f, r * 0.92f));
            }
            var bend = nrm.Rotated(axis, Mathf.DegToRad(curl[f][0] + curl[f][1] + curl[f][2]));
            Add(Tube(pts, Pad(rad), nrm, 12), skin);
            // the nail: on the back of the tip
            var tipDir = (pts[^1] - pts[^3]).Normalized();
            var backOut = (-bend - tipDir * (-bend).Dot(tipDir)).Normalized();
            var side = tipDir.Cross(backOut).Normalized();
            Nail(pts[^1], tipDir, backOut, rad[^1].X, rad[^1].Y, 0.0155f);
        }

        // the thumb: out of the heel of the hand on the index side, then two joints along ThumbDir
        {
            var tb = core - dir * 0.03f + acr * 0.022f;
            var td = g.ThumbDir.Normalized();
            var tAxis = td.Cross(nrm); tAxis = tAxis.LengthSquared() < 1e-6f ? acr : tAxis.Normalized();
            var mid = tb + (acr * 0.7f + td * 0.5f).Normalized() * 0.03f;
            var j1 = mid + td * 0.03f;
            var td2 = td.Rotated(tAxis, Mathf.DegToRad(g.ThumbCurl)).Normalized();
            var tip = j1 + td2 * 0.026f;
            var pts = new List<Vector3> { tb, tb.Lerp(mid, 0.5f), mid, mid.Lerp(j1, 0.5f), j1, j1 + td2 * 0.013f, tip };
            var rad = new List<Vector2> { new(0.017f, 0.014f), new(0.0145f, 0.0125f), new(0.012f, 0.0108f), new(0.0112f, 0.0102f), new(0.0108f, 0.0098f), new(0.0102f, 0.009f), new(0.0094f, 0.0082f) };
            Add(Tube(pts, Pad(rad), nrm, 12), skin);
            var backOut = (-nrm - td2 * (-nrm).Dot(td2)).Normalized();
            var side = td2.Cross(backOut).Normalized();
            Nail(tip, td2, backOut, rad[^1].X, rad[^1].Y, 0.016f);
        }

        // the forearm, into the cuff and the sleeve: a node at the wrist, so a moving hand's arm can be turned to run off
        // the screen the right way ("rest": which way it lies as built)
        var toElbow = (g.Elbow - wrist).Normalized(); float reach = g.Elbow.DistanceTo(wrist);
        var arm = new Node3D { Position = wrist }; arm.SetMeta(Sn.Of("rest"), toElbow); parent.AddChild(arm);
        void Arm(Mesh m, Material mat) => arm.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var armPts = new List<Vector3> { toElbow * 0.005f, toElbow * 0.03f, toElbow * 0.06f };
        var armRad = new List<Vector2> { new(0.025f, 0.019f), new(0.026f, 0.02f), new(0.028f, 0.022f) };
        Arm(Tube(armPts, Pad(armRad), nrm, 14), skin);
        // the glove's gauntlet, flaring over the cuff, with its rolled edge
        if (g.Glove)
        {
            Arm(Tube(new List<Vector3> { toElbow * 0.02f, toElbow * 0.07f, toElbow * 0.13f }, new List<Vector2> { new(0.034f, 0.028f), new(0.043f, 0.039f), new(0.052f, 0.048f) }, nrm, 18), skin);
            Arm(Tube(new List<Vector3> { toElbow * 0.122f, toElbow * 0.134f }, new List<Vector2> { new(0.055f, 0.051f), new(0.055f, 0.051f) }, nrm, 18), Mat(new Color(0.22f, 0.13f, 0.06f), 0.05f, 0.95f));
        }
        var c0 = toElbow * 0.05f;
        Arm(Tube(new List<Vector3> { c0, c0 + toElbow * 0.035f }, new List<Vector2> { new(0.036f, 0.032f), new(0.037f, 0.033f) }, nrm, 16), cuff);
        Arm(Tube(new List<Vector3> { c0 + toElbow * 0.03f, toElbow * reach }, new List<Vector2> { new(0.04f, 0.036f), new(0.05f, 0.045f) }, nrm, 16, false), sleeve);
        return arm;
    }
}
