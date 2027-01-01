using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// What comes out of SCP-200, sculpted (user 2026-12-31: "a butterfly/sort of necromorph man ... as disgusting and creepy as humanly possible").
/// A grown man, taken apart in there and put back by something that had only been told about butterflies: open from the throat down with the ribs
/// turned out, the jaw in two halves that part sideways, a cluster of eyes where the right side of the face was, one arm run out into a blade of
/// its own bone and the other ending in fingers a foot long, a grub's belly hung from the small of the back, and wings of stretched skin on what
/// used to be hands, with an eye alive in each. (A man of no particular face: nothing of the boy in the article.) Origin on the floor, facing -z.
/// Pivots: Body, Head (JawL, JawR), Arm0/1 (Fore), Leg0/1 (Shin), Limb0..3, WingL, WingR, Tail, Guts. Left (-x) is 0.
/// </summary>
public static class Sculpt200
{
    static readonly Dictionary<string, Task<AnnexSdf.Data>> _jobs = new(); static readonly Dictionary<string, ArrayMesh> _made = new();
    static readonly string[] Names = { "body", "head", "jaw0", "jaw1", "up0", "up1", "fore0", "fore1", "thigh0", "thigh1", "shin0", "shin1", "tail" };
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static float E(Vector3 p, Vector3 c, Vector3 r) => AnnexSdf.Ellipsoid(p, c, r);
    static float Cap(Vector3 p, Vector3 a, Vector3 b, float r) => AnnexSdf.Capsule(p, a, b, r);
    /// <summary>A capsule thicker at one end.</summary>
    static float Cone(Vector3 p, Vector3 a, Vector3 b, float ra, float rb) { var pa = p - a; var ba = b - a; float h = Mathf.Clamp(pa.Dot(ba) / ba.Dot(ba), 0, 1); return (pa - ba * h).Length() - Mathf.Lerp(ra, rb, h); }
    static float U(float a, float b, float k) => AnnexSdf.SMin(a, b, k);
    static Aabb Bx(float x, float y, float z, float w, float h, float d) => new(V(x, y, z), V(w, h, d));
    static Color Mix(Color a, Color b, float t) => a.Lerp(b, Mathf.Clamp(t, 0, 1));

    // ---- noise (pure: the meshing runs on worker threads)
    static float H3(int x, int y, int z) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; } }
    static float N(Vector3 p) { int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y), z = Mathf.FloorToInt(p.Z); float u = p.X - x, v = p.Y - y, w = p.Z - z; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w); float L(float a, float b, float t) => a + (b - a) * t; return L(L(L(H3(x, y, z), H3(x + 1, y, z), u), L(H3(x, y + 1, z), H3(x + 1, y + 1, z), u), v), L(L(H3(x, y, z + 1), H3(x + 1, y, z + 1), u), L(H3(x, y + 1, z + 1), H3(x + 1, y + 1, z + 1), u), v), w); }
    static float Fbm(Vector3 p) => N(p) * 0.55f + N(p * 2.1f + V(7, 3, 1)) * 0.3f + N(p * 4.3f + V(1, 9, 4)) * 0.15f;
    /// <summary>Cords: thin ridges, long in y.</summary>
    static float Cords(Vector3 p, float f) { float n = N(V(p.X * f, p.Y * f * 0.22f, p.Z * f) + V(3, 5, 8)); return 1 - Mathf.Abs(n * 2 - 1); }
    static float Skinned(float d, Vector3 p, float seed = 0) => d - 0.007f * Mathf.Pow(Cords(p + V(seed, 0, 0), 34), 3) - 0.004f * (Fbm(p * 26 + V(seed, seed, 0)) - 0.5f);

    static readonly Color Dead = new(0.56f, 0.49f, 0.37f), Bruise = new(0.29f, 0.17f, 0.22f), Sick = new(0.4f, 0.39f, 0.21f), Raw = new(0.36f, 0.06f, 0.045f), Black = new(0.05f, 0.02f, 0.02f), Bone = new(0.68f, 0.58f, 0.4f), Chitin = new(0.12f, 0.08f, 0.06f);
    /// <summary>Skin gone the colour of candle wax, bruised, raw where it has torn, black where it's deep.</summary>
    static Color Hide(Vector3 p, Func<Vector3, float> f, float torn, float bone = 0)
    {
        const float h = 0.004f; var g = V(f(p + V(h, 0, 0)) - f(p - V(h, 0, 0)), f(p + V(0, h, 0)) - f(p - V(0, h, 0)), f(p + V(0, 0, h)) - f(p - V(0, 0, h))); g = g.LengthSquared() > 1e-12f ? g.Normalized() : Vector3.Up; float ao = Mathf.Clamp(f(p + g * 0.022f) / 0.022f, 0, 1), ao2 = Mathf.Clamp(f(p + g * 0.06f) / 0.06f, 0, 1);
        float a = Fbm(p * 7), b = Fbm(p * 15 + V(4, 4, 4)), vein = Mathf.Pow(1 - Mathf.Abs(N(p * 19 + V(2, 8, 5) + V(1, 1, 1) * b * 2.2f) * 2 - 1), 9); var c = Mix(Dead, Bruise, (a - 0.5f) * 4); c = Mix(c, Sick, (b - 0.56f) * 5); c = Mix(c, new Color(0.11f, 0.03f, 0.08f), vein * 0.75f);
        float t = Mathf.Clamp((torn + Fbm(p * 11 + V(9, 1, 3)) - 1) * 9, 0, 1); var meat = Mix(Raw, new Color(0.54f, 0.16f, 0.1f), Cords(p, 40) * 0.8f); meat = Mix(meat, new Color(0.46f, 0.36f, 0.16f), Mathf.Clamp((N(p * 48) - 0.76f) * 6, 0, 1) * 0.7f); c = Mix(c, meat, t); c = Mix(c, Bone * (0.75f + 0.4f * b), bone);
        c = Mix(Black, c, 0.12f + 0.88f * ao * (0.4f + 0.6f * ao2)); return new Color(c.R, c.G, c.B);
    }
    static float Dist(Vector3 p, Vector3[] l) { float d = 9; for (int i = 0; i + 1 < l.Length; i++) d = Mathf.Min(d, Cap(p, l[i], l[i + 1], 0)); return d; }

    // ---- the trunk
    static readonly Vector3[] Spine = { V(0, 0.98f, 0.06f), V(0.012f, 1.12f, 0.085f), V(-0.008f, 1.27f, 0.085f), V(0.006f, 1.41f, 0.045f), V(0, 1.53f, -0.05f) };
    static readonly Vector3[][] Ribs = Enumerable.Range(0, 12).Select(i => { int s = i % 2 == 0 ? -1 : 1, k = i / 2; float y = 1.455f - 0.056f * k, o = (i == 5 ? 0.06f : 0) + 0.012f * ((i * 7) % 3); return new[] { V(s * 0.11f, y + 0.02f, 0.06f), V(s * 0.183f, y, -0.02f), V(s * (0.17f + 0.006f * k), y - 0.022f, -0.12f), V(s * (0.125f + 0.012f * k + o), y - 0.012f, -0.2f - 0.008f * k), V(s * (0.15f + 0.02f * k + o), y + 0.018f, -0.26f - 0.006f * k) }; }).ToArray();
    static float RibD(Vector3 p) { float d = 9; foreach (var r in Ribs) { d = Mathf.Min(d, Cone(p, r[0], r[1], 0.012f, 0.012f)); d = Mathf.Min(d, Cone(p, r[1], r[2], 0.012f, 0.0115f)); d = Mathf.Min(d, Cone(p, r[2], r[3], 0.0115f, 0.009f)); d = Mathf.Min(d, Cone(p, r[3], r[4], 0.009f, 0.002f)); } return d; }
    static float Cavity(Vector3 p) => U(E(p, V(0, 1.33f, -0.13f), V(0.115f, 0.17f, 0.135f)), E(p, V(0.01f, 1.12f, -0.09f), V(0.06f, 0.15f, 0.1f)), 0.05f);
    static float Trunk(Vector3 p)
    {
        float d = E(p, V(0, 1.35f, -0.015f), V(0.185f, 0.2f, 0.125f)); d = U(d, E(p, V(0, 1.12f, 0.04f), V(0.1f, 0.17f, 0.072f)), 0.07f); d = U(d, E(p, V(0, 0.98f, 0.03f), V(0.145f, 0.092f, 0.095f)), 0.05f); foreach (int s in new[] { -1, 1 }) { d = U(d, E(p, V(s * 0.19f, 1.455f, -0.035f), V(0.075f, 0.062f, 0.066f)), 0.05f); d = U(d, E(p, V(s * 0.095f, 1.42f, 0.1f), V(0.062f, 0.085f, 0.06f)), 0.03f); d = U(d, Cap(p, V(s * 0.04f, 1.52f, -0.06f), V(s * 0.17f, 1.5f, -0.07f), 0.017f), 0.03f); d = U(d, E(p, V(s * 0.115f, 1.0f, -0.035f), V(0.03f, 0.055f, 0.03f)), 0.03f); }
        for (int i = 0; i < 14; i++) { float t = i / 13f * (Spine.Length - 1); int k = Mathf.Min((int)t, Spine.Length - 2); var c = Spine[k].Lerp(Spine[k + 1], t - k); d = U(d, E(p, c + V(0, 0, 0.03f), V(0.014f, 0.013f, 0.032f)), 0.016f); }
        d = Skinned(d, p); d = AnnexSdf.Carve(d, Cavity(p) + 0.012f * (Fbm(p * 30) - 0.5f), 0.02f); foreach (var s in new[] { -1, 1 }) d = AnnexSdf.Carve(d, Cap(p, V(s * 0.05f, 1.5f, 0.125f), V(s * 0.055f, 1.3f, 0.16f), 0.018f), 0.012f);   // (the back, split where the wings came)
        float spineIn = 9; for (int i = 0; i < 9; i++) spineIn = Mathf.Min(spineIn, E(p, V(0, 1.03f + i * 0.052f, 0.005f + 0.01f * Mathf.Sin(i * 0.7f)), V(0.023f, 0.02f, 0.022f))); d = U(d, spineIn, 0.008f); return U(d, RibD(p), 0.009f);
    }
    static Color TrunkPaint(Vector3 p) { float open = Mathf.Clamp(1 - (Cavity(p) - 0.005f) / 0.045f, 0, 1), back = Mathf.Clamp(1 - (Mathf.Min(Dist(p, new[] { V(-0.05f, 1.5f, 0.125f), V(-0.055f, 1.3f, 0.16f) }), Dist(p, new[] { V(0.05f, 1.5f, 0.125f), V(0.055f, 1.3f, 0.16f) })) - 0.02f) / 0.04f, 0, 1); float bone = RibD(p) < 0.0035f && p.Z < -0.1f ? 0.85f : 0; return Hide(p, Trunk, 0.42f + 0.65f * Mathf.Max(open, back), bone); }

    // ---- the head: a man's, with the skull showing on the one side and something else coming out of the other
    static readonly Vector3 Sock = V(-0.034f, 0.213f, -0.212f);
    static readonly (float, float, float, float)[] Many =  { (0.044f, 0.232f, -0.208f, 0.021f), (0.076f, 0.215f, -0.185f, 0.017f), (0.066f, 0.252f, -0.193f, 0.016f), (0.03f, 0.262f, -0.203f, 0.012f), (0.09f, 0.243f, -0.16f, 0.014f), (0.054f, 0.276f, -0.178f, 0.013f), (0.062f, 0.195f, -0.204f, 0.011f), (0.084f, 0.27f, -0.15f, 0.01f), (0.092f, 0.2f, -0.158f, 0.0095f), (0.026f, 0.212f, -0.219f, 0.008f), (0.074f, 0.288f, -0.142f, 0.008f) };
    static float Skull(Vector3 p)
    {
        float d = E(p, V(0, 0.225f, -0.115f), V(0.076f, 0.092f, 0.098f)); d = U(d, E(p, V(0, 0.165f, -0.165f), V(0.058f, 0.07f, 0.062f)), 0.03f); foreach (int s in new[] { -1, 1 }) d = U(d, E(p, V(s * 0.052f, 0.178f, -0.185f), V(0.02f, 0.013f, 0.026f)), 0.016f); d = U(d, Cap(p, V(-0.045f, 0.236f, -0.206f), V(0.02f, 0.238f, -0.214f), 0.011f), 0.014f);
        d = U(d, E(p, V(0.05f, 0.235f, -0.17f), V(0.045f, 0.05f, 0.05f)), 0.025f);   // (the swelling the other eyes are in)
        d = U(d, Cone(p, V(0, -0.06f, 0.05f), V(0, 0.15f, -0.08f), 0.056f, 0.044f), 0.03f); for (int k = 0; k < 5; k++) { float a = -1.3f + k * 0.65f; d = U(d, Cap(p, V(Mathf.Sin(a) * 0.066f, -0.05f, 0.03f - Mathf.Cos(a) * 0.055f), V(Mathf.Sin(a) * 0.046f, 0.13f, -0.09f - Mathf.Cos(a) * 0.035f), 0.008f), 0.007f); }
        d = Skinned(d, p, 3); { float raw = Mathf.Clamp((p.X + 0.004f) * 30, 0, 1); if (raw > 0 && d < 0.03f) d -= raw * (0.0065f * Mathf.Pow(Cords(p * 1.3f + V(2, 0, 0), 62), 2) + 0.006f * (Fbm(p * 60) - 0.5f)); }
        foreach (var (x, y, z, e) in Many) { var c = V(x, y, z); float q = (p - c).Length(); if (q > e * 2.2f) continue; d = U(d, q - e * 1.22f, 0.006f); d = AnnexSdf.Carve(d, (p - c - (c - V(0.045f, 0.225f, -0.13f)).Normalized() * e * 0.75f).Length() - e * 0.98f, 0.003f); }
        d = AnnexSdf.Carve(d, E(p, Sock, V(0.02f, 0.017f, 0.026f)), 0.008f); d = AnnexSdf.Carve(d, E(p, V(0.002f, 0.172f, -0.23f), V(0.0095f, 0.018f, 0.022f)), 0.005f); d = AnnexSdf.Carve(d, E(p, V(0, 0.105f, -0.19f), V(0.043f, 0.036f, 0.07f)), 0.012f); d = AnnexSdf.Carve(d, E(p, V(-0.056f, 0.13f, -0.17f), V(0.022f, 0.02f, 0.034f)), 0.008f);
        for (int i = 0; i < 11; i++) { float a = -1.25f + i * 0.25f; var t = V(Mathf.Sin(a) * 0.041f, 0.139f, -0.172f - Mathf.Cos(a) * 0.044f); d = Mathf.Min(d, Cone(p, t, t + V(0.002f * Mathf.Sin(i * 5), -0.02f - 0.008f * ((i * 5) % 3), -0.003f), 0.0052f, 0.0022f)); } return d;
    }
    static Color HeadPaint(Vector3 p) { bool tooth = p.Y < 0.138f && p.Y > 0.1f && new Vector2(p.X / 0.041f, (p.Z + 0.172f) / 0.044f).Length() is > 0.84f and < 1.2f && p.Z < -0.165f; float r = Mathf.Clamp((p.X - 0.005f) * 14, 0, 0.6f) + Mathf.Clamp(1 - (p - V(0, 0.12f, -0.2f)).Length() / 0.08f, 0, 0.6f); return tooth ? Mix(new Color(0.6f, 0.5f, 0.28f), Black, Mathf.Clamp((p.Y - 0.128f) * 60, 0, 0.8f)) : Hide(p, Skull, 0.36f + r * 0.6f, p.X < -0.02f && p.Y > 0.27f ? Mathf.Clamp((Fbm(p * 18) - 0.44f) * 8, 0, 1) : 0); }
    static float Jaw(Vector3 p, int s) { float d = Cone(p, V(0, 0, 0), V(-s * 0.004f, -0.06f, -0.035f), 0.017f, 0.015f); d = U(d, Cone(p, V(-s * 0.004f, -0.06f, -0.035f), V(-s * 0.05f, -0.077f, -0.118f), 0.015f, 0.012f), 0.014f); d = U(d, Cone(p, V(-s * 0.05f, -0.077f, -0.118f), V(-s * 0.056f, -0.055f, -0.152f), 0.009f, 0.0015f), 0.006f); d = Skinned(d, p, 5 + s); for (int i = 0; i < 6; i++) { float t = 0.15f + i * 0.16f; var c = V(-s * 0.004f, -0.05f, -0.035f).Lerp(V(-s * 0.05f, -0.067f, -0.118f), t); d = Mathf.Min(d, Cone(p, c, c + V(-s * 0.004f, 0.026f + 0.007f * ((i * 3) % 2), -0.002f), 0.005f, 0.0014f)); } return d; }
    static Color JawPaint(Vector3 p, int s) => p.Y > -0.052f && p.Z < -0.05f && p.Z > -0.125f ? Mix(new Color(0.6f, 0.5f, 0.28f), Raw, Mathf.Clamp((-0.04f - p.Y) * 70, 0, 1)) : Hide(p, q => Jaw(q, s), 0.72f);

    // ---- arms: 0 has the blade, 1 has the fingers
    internal static Vector3 Elbow(int i) => i == 0 ? V(-0.12f, -0.3f, 0.07f) : V(0.075f, -0.36f, 0.05f); static Vector3 Wrist(int i) => i == 0 ? V(-0.03f, 0.03f, -0.27f) : V(0.02f, -0.22f, -0.24f);
    static float Upper(Vector3 p, int i) { var e = Elbow(i); float d = Cone(p, V(0, 0, 0), e, 0.044f, 0.027f); d = U(d, E(p, e * 0.42f + V(0, 0, -0.018f), V(0.036f, 0.085f, 0.038f)), 0.03f); d = U(d, E(p, e, V(0.034f, 0.033f, 0.036f)), 0.02f); d = Skinned(d, p, 7 + i); return i == 1 ? d : AnnexSdf.Carve(d, E(p, e * 0.66f + V(-0.034f, 0, -0.01f), V(0.02f, 0.08f, 0.026f)), 0.01f); }
    static readonly Vector3[] Edge = { V(-0.03f, 0.03f, -0.27f), V(-0.02f, 0.09f, -0.42f), V(0.0f, 0.07f, -0.6f), V(0.015f, -0.06f, -0.76f), V(0.02f, -0.23f, -0.84f) };
    static float ForeD(Vector3 p, int i)
    {
        var w = Wrist(i); float d = Cone(p, V(0, 0, 0), w, 0.032f, 0.019f); d = U(d, E(p, w * 0.3f, V(0.036f, 0.036f, 0.07f)), 0.02f); d = Skinned(d, p, 11 + i);
        if (i == 0) { d = AnnexSdf.Carve(d, E(p, w * 0.8f + V(0, 0.02f, 0), V(0.025f, 0.02f, 0.07f)), 0.01f); float bl = 9; for (int k = 0; k < 4; k++) { var a = Edge[k]; var b = Edge[k + 1]; var ba = b - a; float h = Mathf.Clamp((p - a).Dot(ba) / ba.Dot(ba), 0, 1), t = (k + h) / 4; var q = p - a - ba * h; var side = Vector3.Right; float across = q.Dot(side); var rest = q - side * across; float wide = Mathf.Lerp(0.034f, 0.003f, t * t) * (1 + 0.16f * Mathf.Sin(t * 31)); bl = Mathf.Min(bl, (new Vector2(across * 2.6f, rest.Length()).Length() - wide) * 0.5f); } d = U(d, bl - 0.002f * Cords(p, 60), 0.012f); foreach (var (x, y, z) in new[] { (-0.05f, -0.06f, -0.3f), (-0.025f, -0.075f, -0.31f), (0.0f, -0.055f, -0.33f) }) d = U(d, Cone(p, w, V(x, y, z), 0.011f, 0.006f), 0.008f); return d; }   // (three of the fingers are still on it)
        d = U(d, E(p, w + V(0, -0.03f, -0.035f), V(0.036f, 0.044f, 0.02f)), 0.015f); for (int k = 0; k < 5; k++) { var (a, b, c, e) = Finger(k); d = U(d, Cone(p, a, b, 0.0105f, 0.0085f), 0.008f); d = U(d, E(p, b, V(0.012f, 0.012f, 0.012f)), 0.004f); d = U(d, Cone(p, b, c, 0.0085f, 0.007f), 0.004f); d = U(d, E(p, c, V(0.0095f, 0.0095f, 0.0095f)), 0.004f); d = Mathf.Min(d, Cone(p, c, e, 0.007f, 0.0015f)); } return d;
    }
    static (Vector3, Vector3, Vector3, Vector3) Finger(int k) { var w = Wrist(1); if (k == 4) return (w + V(-0.025f, -0.02f, -0.03f), w + V(-0.085f, -0.07f, -0.07f), w + V(-0.1f, -0.14f, -0.12f), w + V(-0.085f, -0.2f, -0.15f)); float x = -0.027f + k * 0.019f, l = 1 + 0.12f * (k == 1 ? 1 : k == 3 ? -1.4f : 0); return (w + V(x, -0.055f, -0.04f), w + V(x * 1.7f, -0.055f - 0.12f * l, -0.105f), w + V(x * 2.1f, -0.055f - 0.25f * l, -0.09f), w + V(x * 2.2f, -0.055f - 0.36f * l, -0.02f)); }
    static Color ForePaint(Vector3 p, int i) { float blade = i == 0 ? Mathf.Clamp((-p.Z - 0.3f) * 14, 0, 1) : 0; var c = Hide(p, q => ForeD(q, i), i == 0 ? 0.55f + 0.5f * Mathf.Clamp((-p.Z - 0.08f) * 5, 0, 1) : 0.46f + 0.3f * Mathf.Clamp((-p.Y - 0.3f) * 4, 0, 1)); if (blade > 0) c = Mix(c, Mix(Bone, new Color(0.34f, 0.12f, 0.07f), Mathf.Clamp((Fbm(p * 14) - 0.42f) * 5, 0, 1) * 0.8f + (p.Z < -0.7f ? 0.3f : 0)), blade); return c; }

    // ---- legs: too many joints
    static readonly Vector3 Knee0 = V(0.03f, -0.4f, -0.13f), Hock = V(0, -0.33f, 0.21f), Toe = V(0.005f, -0.545f, 0.06f);
    internal static Vector3 KneeOf(int i) => V((i == 0 ? -1 : 1) * Knee0.X, Knee0.Y, Knee0.Z);
    static float Thigh(Vector3 p, int i) { var k = KneeOf(i); float d = Cone(p, V(0, 0.01f, 0), k, 0.066f, 0.036f); d = U(d, E(p, k * 0.36f + V(0, 0, -0.03f), V(0.052f, 0.13f, 0.055f)), 0.03f); d = U(d, E(p, k + V(0, 0, -0.012f), V(0.038f, 0.044f, 0.04f)), 0.02f); d = Skinned(d, p, 17 + i); return i == 1 ? AnnexSdf.Carve(d, E(p, k * 0.55f + V(0.05f, 0, -0.03f), V(0.032f, 0.12f, 0.04f)), 0.012f) : d; }
    static float ShinD(Vector3 p, int i) { float d = Cone(p, V(0, 0, 0), Hock, 0.036f, 0.021f); d = U(d, E(p, Hock * 0.3f + V(0, 0, 0.025f), V(0.034f, 0.085f, 0.04f)), 0.03f); d = U(d, E(p, Hock, V(0.024f, 0.028f, 0.03f)), 0.02f); d = U(d, Cone(p, Hock, Toe, 0.02f, 0.027f), 0.02f); d = Skinned(d, p, 19 + i); for (int k = 0; k < 4; k++) { float x = -0.036f + 0.024f * k; var a = Toe + V(x * 0.5f, 0, -0.01f); var b = Toe + V(x * 1.3f, 0.0f, -0.085f); var c = Toe + V(x * 1.7f, -0.016f, -0.165f + 0.015f * Mathf.Abs(k - 1)); d = U(d, Cone(p, a, b, 0.014f, 0.011f), 0.008f); d = U(d, Cone(p, b, c, 0.0095f, 0.002f), 0.004f); } return d; }

    // ---- the grub it's still partly made of
    static readonly (Vector3 c, float r)[] Sac = { (V(0, -0.02f, 0.07f), 0.09f), (V(0.01f, -0.12f, 0.17f), 0.132f), (V(-0.01f, -0.27f, 0.26f), 0.148f), (V(0.012f, -0.42f, 0.32f), 0.132f), (V(0, -0.55f, 0.35f), 0.1f), (V(-0.006f, -0.65f, 0.35f), 0.066f), (V(0, -0.73f, 0.33f), 0.034f) };
    static float TailD(Vector3 p) { float d = 9; foreach (var (c, r) in Sac) d = U(d, E(p, c + V(0.05f * r * Mathf.Sin(c.Y * 30), 0, 0), V(r * 0.93f, r * 0.8f, r * (1 + 0.1f * Mathf.Sin(c.Y * 47)))), 0.045f); for (int i = 1; i < 6; i++) for (int k = 0; k < 6; k++) { float a = k * 1.05f + i * 0.6f; d = U(d, E(p, Sac[i].c + V(Mathf.Cos(a) * Sac[i].r * 0.8f, 0.02f * Mathf.Sin(k * 3 + i), Mathf.Sin(a) * Sac[i].r * 0.8f), V(0.036f, 0.03f, 0.036f)), 0.02f); } d -= 0.006f * (Fbm(p * 18) - 0.5f) + 0.0035f * Mathf.Pow(Cords(p + V(0.4f, 0, 0), 22), 5); for (int i = 1; i < 6; i++) foreach (int s in new[] { -1, 1 }) d = AnnexSdf.Carve(d, E(p, Sac[i].c + V(s * Sac[i].r * 0.97f, 0, -0.01f), V(0.012f, 0.015f, 0.009f)), 0.008f); return d; }
    static Color TailPaint(Vector3 p) { float best = 9; int at = 0; for (int i = 0; i < Sac.Length; i++) { float q = (p - Sac[i].c).Length() - Sac[i].r; if (q < best) { best = q; at = i; } } float fold = Mathf.Clamp((best + 0.012f) * 34, 0, 1), sp = 1; for (int i = 1; i < 6; i++) foreach (int s in new[] { -1, 1 }) sp = Mathf.Min(sp, (p - (Sac[i].c + V(s * Sac[i].r * 0.97f, 0, -0.01f))).Length()); var c = Hide(p, TailD, 0.34f + 0.35f * fold); c = Mix(c, new Color(0.42f, 0.34f, 0.15f), 0.4f * (1 - fold)); { float cell = 1; for (int i = 1; i < 6; i++) for (int k = 0; k < 6; k++) { float a = k * 1.05f + i * 0.6f; var e = Sac[i].c + V(Mathf.Cos(a) * Sac[i].r * 0.8f, 0.02f * Mathf.Sin(k * 3 + i), Mathf.Sin(a) * Sac[i].r * 0.8f); cell = Mathf.Min(cell, (p - e).Length() / (0.034f + 0.008f * ((k + i) % 3))); } c = Mix(c, new Color(0.13f, 0.05f, 0.035f), Mathf.Clamp((1.1f - cell) * 3, 0, 0.8f)); }   // (what it's carrying, curled up under the skin)
         float inside = Fbm(p * 9 + V(at * 3, 0, 0)); c = Mix(c, new Color(0.24f, 0.13f, 0.07f), Mathf.Clamp((inside - 0.5f) * 5, 0, 0.75f)); return Mix(new Color(0.06f, 0.02f, 0.02f), c, (sp - 0.012f) * 80); }

    // ---------------------------------------------------------------- made into meshes

    public static void Preload() { lock (_jobs) foreach (var n in Names) Job(n); }
    static Task<AnnexSdf.Data> Job(string n)
    {
        lock (_jobs) return _jobs.TryGetValue(n, out var t) ? t : _jobs[n] = ScpcbD.Player.HandSculpt.Piece("200_" + n, () => { int i = n[^1] - '0', s = i == 0 ? -1 : 1; return n switch
        {
            "body" => AnnexSdf.Compute(Trunk, TrunkPaint, Bx(-0.36f, 0.86f, -0.32f, 0.72f, 0.72f, 0.54f), 0.0052f, 8, 4),
            "head" => AnnexSdf.Compute(Skull, HeadPaint, Bx(-0.12f, -0.13f, -0.26f, 0.24f, 0.47f, 0.4f), 0.0029f, 8, 4),
            "jaw0" or "jaw1" => AnnexSdf.Compute(p => Jaw(p, s), p => JawPaint(p, s), Bx(-0.085f, -0.11f, -0.17f, 0.17f, 0.15f, 0.21f), 0.0021f, 8, 4),
            "up0" or "up1" => AnnexSdf.Compute(p => Upper(p, i), p => Hide(p, q => Upper(q, i), i == 0 ? 0.62f : 0.44f), Bx(-0.2f, -0.43f, -0.1f, 0.36f, 0.52f, 0.25f), 0.0046f, 8, 4),
            "fore0" => AnnexSdf.Compute(p => ForeD(p, 0), p => ForePaint(p, 0), Bx(-0.1f, -0.27f, -0.89f, 0.2f, 0.44f, 0.96f), 0.0042f, 8, 4), "fore1" => AnnexSdf.Compute(p => ForeD(p, 1), p => ForePaint(p, 1), Bx(-0.13f, -0.7f, -0.43f, 0.27f, 0.77f, 0.5f), 0.0036f, 8, 4),
            "thigh0" or "thigh1" => AnnexSdf.Compute(p => Thigh(p, i), p => Hide(p, q => Thigh(q, i), i == 1 ? 0.6f : 0.42f), Bx(-0.13f, -0.47f, -0.2f, 0.26f, 0.57f, 0.3f), 0.005f, 8, 4),
            "shin0" or "shin1" => AnnexSdf.Compute(p => ShinD(p, i), p => Hide(p, q => ShinD(q, i), 0.48f), Bx(-0.09f, -0.6f, -0.14f, 0.18f, 0.66f, 0.42f), 0.0042f, 8, 4),
            _ => AnnexSdf.Compute(TailD, TailPaint, Bx(-0.18f, -0.79f, -0.05f, 0.36f, 0.88f, 0.5f), 0.0062f, 8, 4),
        }; });
    }
    static ArrayMesh Mesh(string n) { if (_made.TryGetValue(n, out var m) && GodotObject.IsInstanceValid(m)) return m; return _made[n] = AnnexSdf.Build(Job(n).Result); }
    static StandardMaterial3D? _hide, _wet, _wing; static readonly Dictionary<Color, StandardMaterial3D> _solid = new();
    static StandardMaterial3D HideMat => _hide ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, NormalEnabled = true, NormalScale = 1.25f, NormalTexture = TextureCache.Load(AnnexMesh.AssetPath("flesh031_n.png")), Uv1Triplanar = true, Uv1Scale = Vector3.One * 8, Roughness = 0.42f, MetallicSpecular = 0.5f };
    static StandardMaterial3D Wet(float r, float g, float b, float rough = 0.28f) { var c = new Color(r, g, b, rough); return _solid.TryGetValue(c, out var m) ? m : _solid[c] = new StandardMaterial3D { AlbedoColor = new Color(r, g, b), Roughness = rough, MetallicSpecular = 0.55f }; }
    static StandardMaterial3D WingMat => _wing ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, NormalEnabled = true, NormalScale = 0.6f, NormalTexture = TextureCache.Load(AnnexMesh.AssetPath("flesh031_n.png")), Uv1Triplanar = true, Uv1Scale = Vector3.One * 6, Roughness = 0.6f, BacklightEnabled = true, Backlight = new Color(0.26f, 0.07f, 0.03f) };
    static StandardMaterial3D Slime => _wet ??= new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.68f, 0.5f, 0.42f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f, MetallicSpecular = 0.7f };

    static Node3D Sub(Node3D r, string name, Vector3 at) { var n = new Node3D { Name = name, Position = at }; r.AddChild(n); return n; }
    internal static void Put(Node3D r, string n) => r.AddChild(new MeshInstance3D { Name = "Skin", Mesh = Mesh(n), MaterialOverride = HideMat });
    static void Tube(Node3D n, Vector3[] pts, Func<float, float> rad, Material m, int seg = 20, int sides = 10) => AnnexMesh.Tube(n, pts, rad, m, seg, sides);
    /// <summary>An eye: what's white of it yellow, the lids pulled back off it. Looks along 'dir'.</summary>
    static void Eye(Node3D n, Vector3 at, Vector3 dir, float r, bool lids = true)
    {
        dir = dir.Normalized(); AnnexMesh.Ball(n, at, r, Wet(0.72f, 0.64f, 0.46f, 0.15f)); AnnexMesh.Ball(n, at + dir * r * 0.62f, r * 0.56f, Wet(0.4f, 0.42f, 0.34f, 0.12f)); AnnexMesh.Ball(n, at + dir * r * 0.98f, r * 0.24f, Wet(0.01f, 0.01f, 0.01f, 0.1f)); if (!lids) return; var a = Mathf.Abs(dir.Y) > 0.9f ? Vector3.Right : Vector3.Up; var x = dir.Cross(a).Normalized(); var y = x.Cross(dir);
        Tube(n, Enumerable.Range(0, 15).Select(i => { float t = i / 14f * Mathf.Tau; return at + dir * r * 0.55f + (x * Mathf.Cos(t) + y * Mathf.Sin(t) * 0.86f) * r * 1.0f; }).ToArray(), t => r * (0.24f + 0.07f * Mathf.Sin(t * 23)), Wet(0.42f, 0.13f, 0.1f, 0.45f), 34, 9); for (int i = 0; i < 6; i++) { float t = i * 1.05f; Tube(n, new[] { at + (x * Mathf.Cos(t) + y * Mathf.Sin(t)) * r * 0.86f + dir * r * 0.52f, at + (x * Mathf.Cos(t + 0.1f) + y * Mathf.Sin(t + 0.1f)) * r * 0.55f + dir * r * 0.86f }, _ => r * 0.028f, Wet(0.5f, 0.06f, 0.04f), 5, 5); }
    }

    public static void Make(Node3D r)
    {
        var horn = Wet(0.1f, 0.065f, 0.05f, 0.4f); var gore = Wet(0.2f, 0.018f, 0.012f); var gut = Wet(0.32f, 0.11f, 0.085f, 0.2f); var gut2 = Wet(0.25f, 0.15f, 0.075f, 0.22f); var silk = Wet(0.24f, 0.17f, 0.095f, 0.95f); var skin = Wet(0.27f, 0.17f, 0.11f, 0.55f); var g = new Random(200); float R() => (float)g.NextDouble();
        var body = Sub(r, "Body", Vector3.Zero); Put(body, "body");
        // what's left in there: a lung, something like a heart, and the rest of it on its way out
        AnnexMesh.Ball(body, V(-0.052f, 1.35f, -0.05f), 0.05f, gut2, V(0.8f, 1.7f, 0.7f)); var heart = Sub(body, "Heart", V(0.035f, 1.35f, -0.075f)); AnnexMesh.Ball(heart, Vector3.Zero, 0.036f, Wet(0.34f, 0.03f, 0.05f), V(1, 1.3f, 0.95f)); foreach (var (x, y) in new[] { (0.01f, 0.04f), (-0.012f, 0.042f) }) Tube(heart, new[] { V(x, y * 0.7f, 0), V(x * 2, y + 0.03f, 0.01f), V(x * 4, y + 0.06f, 0.05f) }, _ => 0.008f, gore, 12, 8);
        var guts = Sub(body, "Guts", V(0.005f, 1.12f, -0.07f)); for (int k = 0; k < 5; k++) { float x = -0.045f + 0.023f * k, dr = new[] { 0.16f, 0.36f, 0.26f, 0.47f, 0.13f }[k]; Tube(guts, Enumerable.Range(0, 13).Select(i => { float t = i / 12f, a = t * Mathf.Pi; return V(x + 0.03f * Mathf.Sin(t * 9 + k) + (t - 0.5f) * 0.04f, 0.03f - dr * Mathf.Sin(a), -0.01f - 0.055f * Mathf.Sin(a) - 0.012f * k % 0.03f); }).ToArray(), t => 0.0145f + 0.0035f * Mathf.Sin(t * 44 + k), k % 2 == 0 ? gut : gut2, 60, 12); }
        // strands across the opening, that stretch and don't break; and the silk it came out of, in rags round the hips
        for (int k = 0; k < 18; k++) { float y = 1.08f + 0.36f * R(), w = 0.08f + 0.06f * R(); Tube(body, new[] { V(-w, y, -0.12f - 0.08f * R()), V(0.02f * (R() - 0.5f), y - 0.03f - 0.03f * R(), -0.13f - 0.04f * R()), V(w, y + 0.05f * (R() - 0.5f), -0.12f - 0.08f * R()) }, t => 0.0028f + 0.005f * Mathf.Abs(t - 0.5f), k % 3 == 0 ? Slime : gore, 12, 6); }
        for (int k = 0; k < 30; k++) { float a = k / 30f * Mathf.Tau, l = 0.2f + 0.26f * R(), w = 0.02f + 0.016f * R(); var c = V(Mathf.Sin(a) * 0.155f, 1.0f + 0.03f * R(), 0.03f - Mathf.Cos(a) * 0.108f); var o = V(Mathf.Sin(a), 0, -Mathf.Cos(a)); var x = V(Mathf.Cos(a), 0, Mathf.Sin(a)); var st = new SurfaceTool(); st.Begin(Godot.Mesh.PrimitiveType.Triangles); const int S = 9; Vector3 P(int i, int s) { float t = i / (float)S; return c + o * (0.012f + 0.035f * t + 0.012f * Mathf.Sin(t * 7 + k)) + x * (s * w * (1 - 0.75f * t * t) + 0.015f * Mathf.Sin(t * 5 + k * 2)) + Vector3.Down * l * t; } for (int i = 0; i < S; i++) foreach (var (i1, s1) in new[] { (i, -1), (i, 1), (i + 1, 1), (i, -1), (i + 1, 1), (i + 1, -1) }) { st.SetNormal(o); st.SetUV(new Vector2(s1, i1)); st.AddVertex(P(i1, s1)); } var rag = (StandardMaterial3D)(k % 3 == 0 ? skin : silk); body.AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = TwoSided(rag) }); }
        // the legs that never were: two pairs from the flanks, feeling about
        for (int i = 0; i < 4; i++) { int s = i % 2 == 0 ? -1 : 1, row = i / 2; var n = Sub(body, "Limb" + i, V(s * 0.155f, 1.21f - 0.1f * row, -0.02f + 0.03f * row)); var k1 = V(s * (0.17f - 0.02f * row), 0.09f, -0.07f); var k2 = k1 + V(s * 0.04f, -0.24f, -0.1f); var k3 = k2 + V(-s * 0.05f, -0.13f, -0.06f); AnnexMesh.Ball(n, Vector3.Zero, 0.03f, gore); Tube(n, new[] { Vector3.Zero, k1 * 0.5f + V(0, 0.03f, 0), k1 }, t => 0.017f - 0.004f * t, horn, 14, 10); AnnexMesh.Ball(n, k1, 0.0155f, horn); Tube(n, new[] { k1, k1.Lerp(k2, 0.5f) + V(s * 0.015f, 0, 0), k2 }, t => 0.0115f - 0.004f * t, horn, 14, 9); Tube(n, new[] { k2, k2.Lerp(k3, 0.5f), k3 }, t => 0.0075f * (1 - 0.85f * t), horn, 10, 8); for (int q = 0; q < 12; q++) { var b = k1.Lerp(k2, q / 12f); Tube(n, new[] { b, b + V(s * 0.03f, 0.012f, 0.02f * (R() - 0.5f)) }, t => 0.0014f * (1 - 0.8f * t), horn, 3, 4); } }

        // the head
        var head = Sub(body, "Head", V(0, 1.565f, -0.115f)); head.Scale = Vector3.One * 1.17f; Put(head, "head"); Eye(head, Sock + V(0, 0, 0.006f), V(-0.12f, -0.05f, -1), 0.0148f);
        foreach (var (x, y, z, e) in Many) { AnnexMesh.Ball(head, V(x, y, z), e, Wet(0.025f, 0.012f, 0.014f, 0.1f)); if (e > 0.015f) AnnexMesh.Torus(head, V(x, y, z).Lerp(V(0.05f, 0.23f, -0.16f), 0.2f), e * 0.95f, 0.003f, gore, V(90, 0, 0)); }
        foreach (int s in new[] { -1, 1 }) { var j = Sub(head, s < 0 ? "JawL" : "JawR", V(s * 0.056f, 0.142f, -0.112f)); Put(j, s < 0 ? "jaw0" : "jaw1"); Tube(head, new[] { V(s * 0.05f, 0.15f, -0.15f), V(s * 0.062f, 0.115f, -0.155f), V(s * 0.056f, 0.09f, -0.14f) }, t => 0.0045f, gore, 10, 7); Tube(head, new[] { V(s * 0.03f, 0.27f, -0.19f), V(s * 0.09f, 0.4f, -0.27f), V(s * (s < 0 ? 0.2f : 0.13f), 0.5f, -0.3f), V(s * (s < 0 ? 0.3f : 0.12f), s < 0 ? 0.52f : 0.46f, -0.4f) }, t => 0.0042f * (1 - 0.7f * t), horn, 28, 8); for (int q = 2; q < 12; q++) { float t = q / 12f; var b = V(s * 0.09f, 0.4f, -0.27f).Lerp(V(s * (s < 0 ? 0.24f : 0.13f), 0.5f, -0.33f), t); foreach (int o in new[] { -1, 1 }) Tube(head, new[] { b, b + V(o * 0.02f, 0.012f, -0.03f) }, u => 0.0015f * (1 - 0.7f * u), horn, 3, 4); } }
        var tongue = Sub(head, "Tongue", V(0, 0.112f, -0.17f)); Tube(tongue, Enumerable.Range(0, 34).Select(i => { float t = i / 33f, a = t * 13f, q = 0.058f * (1 - t) + 0.008f; return t < 0.12f ? V(0, -t * 0.35f, -t * 0.62f) : V(0.012f * t, -0.042f - 0.058f + Mathf.Cos(a - 1.56f) * q, -0.075f - Mathf.Sin(a - 1.56f) * q); }).ToArray(), t => 0.0095f * (1 - 0.65f * t), Wet(0.3f, 0.07f, 0.08f, 0.18f), 110, 10);
        for (int k = 0; k < 9; k++) Tube(head, new[] { V(-0.036f + 0.009f * k, 0.125f, -0.2f), V(-0.036f + 0.009f * k + 0.004f * (R() - 0.5f), 0.07f - 0.05f * R(), -0.203f), V(-0.036f + 0.009f * k, 0.02f - 0.12f * R(), -0.198f) }, t => 0.0022f * (1 - 0.75f * t), Slime, 10, 6);
        for (int k = 0; k < 40; k++) { float a = Mathf.Pi * (0.1f + 0.8f * R()) * (R() < 0.6f ? 1 : -1) + Mathf.Pi / 2 * 0; var o = V(Mathf.Sin(a) * 0.074f, 0.262f + 0.03f * R(), -0.115f + Mathf.Cos(a) * 0.082f); Tube(head, new[] { o, o + V(o.X * 0.24f, -0.03f, 0.01f), o + V(o.X * 0.3f + 0.02f * (R() - 0.5f), -0.12f - 0.14f * R(), 0.02f * R()) }, t => 0.0011f, Wet(0.07f, 0.055f, 0.045f, 0.35f), 8, 4); }

        // arms
        for (int i = 0; i < 2; i++) { int s = i == 0 ? -1 : 1; var a = Sub(body, "Arm" + i, V(s * 0.205f, 1.455f, -0.04f)); Put(a, "up" + i); var f = Sub(a, "Fore", Elbow(i)); Put(f, "fore" + i); if (i == 0) { Tube(a, new[] { V(-0.02f, -0.1f, 0.0f), Elbow(0) * 0.7f + V(-0.035f, 0, -0.01f), Elbow(0) }, t => 0.009f, Wet(0.66f, 0.58f, 0.4f, 0.5f), 14, 9); for (int k = 0; k < 7; k++) { var b = Edge[1].Lerp(Edge[3], k / 7f); Tube(f, new[] { b + V(0, -0.03f, 0), b + V(0.005f * (R() - 0.5f), -0.07f - 0.05f * R(), 0), b + V(0, -0.1f - 0.12f * R(), 0) }, t => 0.0024f * (1 - 0.7f * t), k % 2 == 0 ? gore : Slime, 8, 6); } } }
        // legs
        for (int i = 0; i < 2; i++) { int s = i == 0 ? -1 : 1; var l = Sub(r, "Leg" + i, V(s * 0.088f, 0.965f, 0.02f)); Put(l, "thigh" + i); var k = Sub(l, "Shin", KneeOf(i)); Put(k, "shin" + i); for (int q = 0; q < 6; q++) { var a = V(s * 0.02f * (R() - 0.5f), 0.1f * R(), -0.03f); Tube(k, new[] { a, a + V(0, -0.07f, -0.02f * R()), a + V(0, -0.16f - 0.06f * R(), 0.06f) }, t => 0.003f, gore, 8, 6); } }

        // the belly
        var tail = Sub(body, "Tail", V(0, 1.03f, 0.085f)); Put(tail, "tail"); for (int k = 0; k < 14; k++) { float a = k * 2.4f; var (c, q) = Sac[1 + k % 5]; var o = c + V(Mathf.Sin(a) * q * 0.9f, -0.03f, Mathf.Abs(Mathf.Cos(a)) * q * 0.7f); Tube(tail, new[] { o, o + V(0, -0.05f - 0.06f * R(), 0.01f), o + V(0.01f * (R() - 0.5f), -0.13f - 0.12f * R(), 0) }, t => 0.0026f * (1 - 0.7f * t), Slime, 8, 6); }

        // the wings
        foreach (int s in new[] { -1, 1 }) Wing(Sub(body, s < 0 ? "WingL" : "WingR", V(s * 0.062f, 1.42f, 0.125f)), s);
    }
    static readonly Dictionary<StandardMaterial3D, StandardMaterial3D> _two = new(); static StandardMaterial3D TwoSided(StandardMaterial3D m) { if (_two.TryGetValue(m, out var t)) return t; t = (StandardMaterial3D)m.Duplicate(); t.CullMode = BaseMaterial3D.CullModeEnum.Disabled; return _two[m] = t; }

    /// <summary>Spread: a hand's bones a metre long with a man's skin pulled between them, marked like a butterfly's in bruises. The right one tore.</summary>
    static void Wing(Node3D n, int s)
    {
        float k0 = s < 0 ? 1 : 0.8f; var bone = Wet(0.33f, 0.23f, 0.13f, 0.5f); var gore = Wet(0.2f, 0.018f, 0.012f); var tips = new[] { V(0.62f, 0.72f, 0.12f), V(0.98f, 0.5f, 0.16f), V(1.02f, 0.12f, 0.2f), V(0.74f, -0.2f, 0.2f), V(0.6f, -0.62f, 0.16f), V(0.28f, -0.86f, 0.1f), V(0.1f, -0.5f, 0.05f) }.Select(t => V(t.X * s, t.Y, t.Z) * k0).ToArray();
        Vector3 Rib(int i, float t) { var e = tips[i]; return e * t + V(-e.Y * 0.16f * s, Mathf.Abs(e.X) * 0.1f, 0.1f) * Mathf.Sin(Mathf.Pi * t) * k0; } const int Al = 78, Ac = 20; var spotAt = Rib(1, 0.6f).Lerp(Rib(2, 0.6f), 0.5f); var spot2 = Rib(4, 0.6f).Lerp(Rib(5, 0.62f), 0.4f);
        Vector3 At(int i, int j, int q) { float t = j / (float)Al, u = q / (float)Ac; float sag = Mathf.Sin(Mathf.Pi * u); return Rib(i, t).Lerp(Rib(i + 1, t), u) * (1 - 0.13f * sag * t) + V(0, 0, 0.05f * sag * t + 0.012f * (N(V(i * 5 + u * 6, t * 11, s)) - 0.5f)); }
        Color Hue(Vector3 p, float t)
        {
            float a = Fbm(p * 6 + V(s * 3, 0, 0)), b = Fbm(p * 19); var c = Mix(new Color(0.5f, 0.27f, 0.14f), new Color(0.5f, 0.41f, 0.27f), (a - 0.4f) * 3.4f); c = Mix(c, new Color(0.14f, 0.035f, 0.05f), Mathf.Clamp(1 - Mathf.Abs(t - 0.48f - 0.12f * (a - 0.5f)) * 14, 0, 1) * 0.85f); c = Mix(c, new Color(0.09f, 0.05f, 0.045f), (t - 0.8f - 0.14f * (b - 0.5f)) * 12); if (t > 0.86f && N(p * 21) > 0.7f) c = new Color(0.4f, 0.33f, 0.2f);
            foreach (var (e, w) in new[] { (spotAt, 0.15f), (spot2, 0.1f) }) { float d = (p - e).Length() / (w * k0) + 0.16f * (b - 0.5f); if (d < 1) c = d > 0.82f ? new Color(0.08f, 0.04f, 0.04f) : d > 0.6f ? new Color(0.46f, 0.25f, 0.06f) : d > 0.44f ? new Color(0.36f, 0.08f, 0.07f) : new Color(0.1f, 0.03f, 0.04f); } float v = Mathf.Pow(1 - Mathf.Abs(N(p * 15 + V(1, 1, 1) * b * 2) * 2 - 1), 10); c = Mix(c, new Color(0.26f, 0.03f, 0.05f), v * 0.8f); return Mix(c, new Color(0.4f, 0.06f, 0.04f), (0.2f - t) * 5);
        }
        var st = new SurfaceTool(); st.Begin(Godot.Mesh.PrimitiveType.Triangles); bool Hole(int i, int j, int q) { float t = j / (float)Al; var p = At(i, j, q); float f = Fbm(p * 8 + V(11 + s, 2, 0)); return t > 0.93f - 0.5f * Mathf.Max(0, f - 0.5f) * 3 - (s > 0 ? 0.1f : 0) || f > (s < 0 ? 0.73f : 0.665f) && t > 0.3f; }
        for (int i = 0; i < 6; i++) for (int j = 1; j < Al; j++) for (int q = 0; q < Ac; q++) { if (Hole(i, j, q)) continue; Vector3 a = At(i, j, q), b = At(i, j + 1, q), c = At(i, j + 1, q + 1), d = At(i, j, q + 1); var nn = (c - a).Cross(d - b); nn = nn.LengthSquared() < 1e-12f ? Vector3.Back : -nn.Normalized(); float t = j / (float)Al, t1 = (j + 1) / (float)Al; foreach (var (p, tt) in new[] { (a, t), (b, t1), (c, t1), (a, t), (c, t1), (d, t) }) { st.SetColor(Hue(p, tt)); st.SetNormal(nn); st.SetUV(new Vector2(p.X, p.Y)); st.AddVertex(p); } }
        n.AddChild(new MeshInstance3D { Name = "Web", Mesh = st.Commit(), MaterialOverride = WingMat });
        for (int i = 0; i < 7; i++) { int ii = i; Tube(n, Enumerable.Range(0, 9).Select(j => Rib(ii, j / 8f)).ToArray(), t => (0.0165f - 0.012f * t) * (1 + 0.5f * Mathf.Exp(-Mathf.Pow((t - 0.36f) * 22, 2)) + 0.5f * Mathf.Exp(-Mathf.Pow((t - 0.68f) * 26, 2))), i % 3 == 0 ? gore : bone, 44, 10); var e = Rib(i, 1); Tube(n, new[] { e, e + (e - Rib(i, 0.93f)).Normalized() * 0.035f, e + (e - Rib(i, 0.93f)).Normalized() * 0.05f + V(0, -0.025f, 0) }, t => 0.0052f * (1 - 0.85f * t), Wet(0.14f, 0.09f, 0.06f, 0.4f), 8, 8); for (int k = 0; k < 4; k++) { float t = 0.25f + 0.17f * k; var a = Rib(i, t); var b = Rib(Mathf.Min(6, i + 1), t + 0.1f); if (i < 6) Tube(n, new[] { a, a.Lerp(b, 0.4f) + V(0, -0.012f, 0.02f), a.Lerp(b, 0.62f) + V(0, 0, 0.028f) }, u => 0.0042f * (1 - 0.8f * u), gore, 10, 6); } }
        foreach (int f in new[] { -1, 1 }) { Eye(n, spotAt * 0.985f + V(0, 0, 0.034f + f * 0.014f), V(0, 0, f), 0.034f * k0); Eye(n, spot2 * 0.985f + V(0, 0, 0.026f + f * 0.012f), V(0, 0, f), 0.021f * k0); }
        for (int k = 0; k < 7; k++) { float y = -0.1f + 0.035f * k; Tube(n, new[] { V(-s * 0.02f, y, -0.02f), V(s * 0.035f, y + 0.02f, 0.03f), V(s * 0.09f, y * 0.6f + 0.02f, 0.035f) }, t => 0.008f - 0.005f * t, gore, 10, 7); }
    }

    /// <summary>What it's in the middle of: getting out of the silk, rearing up at somebody, the blade from above, the long fingers and then the jaws, at a body.</summary>
    public enum Act { None, Born, Rear, Blade, Rake, Feed, Fit, Grab }
    /// <summary>How the grab goes, in seconds (the event room and the bones both go by it): down behind him, the hand over his face, the blade through, up in three pulls, the wings shut, open again.</summary>
    public const float Hand = 2.3f, Stab = 3.7f, Haul = 4.2f, Shut = 5.7f, Burst = 8.3f, GrabFor = 9.4f;
    /// <summary>What a tick of it sounded like.</summary>
    [Flags] public enum Heard { None = 0, Foot = 1, Hand = 2, Crack = 4 }

    /// <summary>
    /// Its bones and how they go (user 2026-12-31: "give it better animations"). Feet are planted and the legs bent to them; one leg is good and the other
    /// is dragged. Low down it goes on its hands as well. The neck doesn't turn, it snaps from one hold to the next; the belly, the guts and the tongue
    /// swing after everything else. Each act is laid over that by how long ago it began.
    /// </summary>
    public sealed class Rig
    {
        readonly Node3D _root, _body, _head, _jl, _jr, _tail, _guts, _heart, _tongue; readonly Node3D[] _arm = new Node3D[2], _fore = new Node3D[2], _leg = new Node3D[2], _shin = new Node3D[2], _limb = new Node3D[4], _wing = new Node3D[2]; readonly Random _r = new(200);
        float _ph, _gait, _hold, _fit, _nextFit = 5; Vector3 _neck, _neckTo, _belly, _bellyV, _gut, _gutV, _tng, _tngV, _was; static readonly Vector3 Hip = V(0, 0.98f, 0.04f);
        public Rig(Node3D root)
        {
            Node3D P(string s, Node3D? under = null) { var n = (Node3D)(under ?? root).FindChild(s, true, false); n.SetMeta(AnnexRoomSync.OwnAnim, true); return n; }
            _root = root; _body = P("Body"); _head = P("Head"); _jl = P("JawL"); _jr = P("JawR"); _tail = P("Tail"); _guts = P("Guts"); _heart = P("Heart"); _tongue = P("Tongue"); for (int i = 0; i < 2; i++) { _arm[i] = P("Arm" + i); _fore[i] = P("Fore", _arm[i]); _leg[i] = P("Leg" + i); _shin[i] = P("Shin", _leg[i]); _wing[i] = P(i == 0 ? "WingL" : "WingR"); } for (int i = 0; i < 4; i++) _limb[i] = P("Limb" + i);
        }
        /// <summary>
        /// Being born, by the second, the way a butterfly is (user 2026-12-31: "it should look somewhat like a butterfly tearing out of it"). On its face in the silk; the
        /// back humps up and splits it, and comes through first with the wings in a wad; the head whips out; the blade throws one side open and the long hand the
        /// other; it drags itself up out of the bottom half, slips, does it again; sits on what's left while the wings fill; stands, screams, and gets down off the bed.
        /// t; hips up, along; pitch, yaw, roll; feet up, along; blade arm x, z, elbow; other arm x, z, elbow; neck x, z.  (Up is from what the feet are on: the bed, and at the end the floor.)
        /// </summary>
        static readonly float[][] Birth =
        {
            new[] { 0f, 0.3f, 0, -88, 0, 0, 0.1f, 0.3f, 0, 0, -90, 0, 0, -60, 40, 0 }, new[] { 0.5f, 0.31f, 0, -87, 0, 5, 0.1f, 0.3f, 0, 0, -90, 0, 0, -60, 50, 0 }, new[] { 1.05f, 0.35f, 0, -82, 0, -5, 0.1f, 0.3f, 0, 0, -90, 0, 0, -60, 64, 0 }, new[] { 1.3f, 0.32f, 0, -87, 0, 0, 0.1f, 0.3f, 0, 0, -90, 0, 0, -60, 56, 0 }, new[] { 1.75f, 0.42f, 0, -72, 0, 5, 0.1f, 0.3f, 0, 0, -90, 0, 0, -60, 74, 0 }, new[] { 1.95f, 0.38f, 0, -78, 0, 0, 0.1f, 0.3f, 0, 0, -90, 0, 0, -60, 70, 0 },
            new[] { 2.45f, 0.47f, -0.02f, -54, 0, -6, 0.1f, 0.3f, 10, 0, -90, 0, 0, -60, 80, 0 }, new[] { 2.72f, 0.46f, -0.02f, -57, 0, 4, 0.1f, 0.3f, 10, 0, -90, 0, 0, -60, 80, -10 }, new[] { 2.9f, 0.48f, -0.02f, -44, 0, -7, 0.1f, 0.3f, 16, 0, -90, 0, 0, -60, -44, 16 }, new[] { 3.3f, 0.48f, -0.02f, -47, 4, -5, 0.1f, 0.3f, 34, -14, -80, 0, 0, -60, -52, 24 }, new[] { 3.55f, 0.48f, -0.02f, -46, 18, -12, 0.1f, 0.3f, 112, -88, -46, 0, 0, -60, -20, -14 }, new[] { 3.85f, 0.48f, -0.02f, -50, -4, 0, 0.1f, 0.3f, 128, -28, -52, 20, 10, -50, 10, 0 },
            new[] { 4.1f, 0.49f, -0.02f, -46, -18, 12, 0.1f, 0.3f, 128, -22, -56, 84, 92, -20, -10, 20 }, new[] { 4.45f, 0.49f, -0.03f, -52, 0, 2, 0.1f, 0.3f, 124, -22, -58, 122, 26, -20, 14, 0 }, new[] { 4.9f, 0.6f, -0.12f, -64, 3, -5, 0.12f, 0.3f, 108, -24, -56, 104, 26, -14, 30, -20 }, new[] { 5.1f, 0.5f, -0.05f, -66, -3, 6, 0.1f, 0.3f, 118, -26, -56, 118, 28, -16, 52, 10 }, new[] { 5.65f, 0.72f, -0.24f, -72, 0, -4, 0.2f, 0.05f, 92, -24, -56, 92, 26, -12, -14, -20 }, new[] { 6.05f, 0.7f, -0.28f, -62, 0, 5, 0.12f, -0.2f, 72, -26, -54, 74, 26, -14, 26, 30 },
            new[] { 6.6f, 0.6f, -0.26f, -52, 0, 0, 0.12f, -0.22f, 60, -26, -50, 62, 26, -14, 34, 12 }, new[] { 7.5f, 0.63f, -0.26f, -47, 3, 3, 0.12f, -0.22f, 56, -28, -46, 58, 28, -12, -8, -34 }, new[] { 8.7f, 0.63f, -0.26f, -49, -3, -2, 0.12f, -0.22f, 56, -28, -46, 58, 28, -12, 10, 36 }, new[] { 8.85f, 0.84f, -0.25f, -26, 6, 7, 0.12f, -0.25f, 26, -14, -10, 28, 14, 0, 44, -36 }, new[] { 9.05f, 0.83f, -0.25f, -28, 5, 6, 0.12f, -0.25f, 26, -14, -10, 28, 14, 0, 48, -30 }, new[] { 9.2f, 1.05f, -0.24f, -3, 0, -2, 0.12f, -0.25f, 2, -12, 0, 6, 12, 4, -24, 10 },
            new[] { 10.5f, 1.05f, -0.24f, -6, 0, 3, 0.12f, -0.25f, 0, -10, 0, 6, 9, 4, 0, 6 }, new[] { 10.8f, 0.66f, -0.3f, -62, 0, 0, 0.12f, -0.25f, 70, -18, -40, 72, 18, -10, 30, 0 }, new[] { 11.1f, 0.68f, 0, -72, 0, 6, 0.3f, 0.5f, 118, -18, -40, 118, 20, -10, 6, 0 }, new[] { 11.4f, 0.4f, 0, -68, 0, -5, 0.03f, -0.05f, 74, -20, -56, 76, 20, -14, 40, 10 }, new[] { 11.7f, 0.5f, 0, -62, 0, -3, 0.03f, -0.05f, 68, -18, -50, 70, 18, -12, 30, -16 }, new[] { 12.3f, 0.95f, 0, -10, 0, 3, 0.02f, -0.05f, 4, -10, 0, 8, 9, 4, 0, 6 },
        };
        /// <summary>When a joint goes back in.</summary>
        static readonly float[] Cracks = { 1.7f, 2.86f, 3.5f, 4.08f, 5.6f, 8.8f, 9.16f, 11.42f };
        static void BirthAt(float t, float[] o) { int i = 0; while (i < Birth.Length - 2 && Birth[i + 1][0] <= t) i++; var a = Birth[i]; var b = Birth[i + 1]; float u = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - a[0]) / (b[0] - a[0]), 0, 1)); for (int k = 0; k < o.Length; k++) o[k] = Mathf.Lerp(a[k], b[k], u); }
        readonly float[] _b = new float[16];
        /// <summary>A place on its trunk, for whatever still holds on to it.</summary>
        public Vector3 On(Vector3 l) => _body.ToGlobal(l);
        /// <summary>Whoever it has hold of: where their face and the middle of their chest are, and which way they face (all in the world). Set each tick of a grab.</summary>
        public Vector3 Face, Chest, Facing;
        /// <summary>Bends an arm so that a place on its lower half (from the elbow) is at a place in the world; w: how much of the way from where it was.</summary>
        void Reach(int i, Vector3 tip, Vector3 world, float w)
        {
            if (w <= 0) return; var a = _arm[i]; var f = _fore[i]; var to = _body.ToLocal(world) - a.Position; var e = f.Position; float l1 = e.Length(), l2 = tip.Length(), d = Mathf.Clamp(to.Length(), Mathf.Abs(l1 - l2) + 0.02f, l1 + l2 - 0.004f); var u = e / l1; var w0 = tip / l2; var side = (w0 - u * w0.Dot(u)).Normalized();
            float c = Mathf.Clamp((d * d - l1 * l1 - l2 * l2) / (2 * l1 * l2), -1, 1); var fq = new Quaternion(w0, (u * c + side * Mathf.Sqrt(1 - c * c)).Normalized()); var v = (e + fq * tip).Normalized(); var aq = new Quaternion(v, to.Normalized());
            a.Quaternion = a.Quaternion.Normalized().Slerp(aq.Normalized(), w); f.Quaternion = f.Quaternion.Normalized().Slerp(fq.Normalized(), w);
        }
        static float D(float deg) => Mathf.DegToRad(deg); static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp((t - a) / (b - a), 0, 1)); float Rn(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        /// <summary>Up at 'a', held to 'b', gone by 'c'.</summary>
        static float Env(float t, float a, float b, float c) => S(0, a, t) * (1 - S(b, c, t));
        static void Spring(ref Vector3 x, ref Vector3 v, Vector3 to, float k, float c, float dt) { v += ((to - x) * k - v * c) * dt; x += v * dt; x = x.Clamp(V(-70, -70, -70), V(70, 70, 70)); }

        /// <summary>One tick. moved: metres gone; open: wings and jaws 0..1; low: how far down 0..1; act, at: what it's doing and since when; look: the way to what it's watching (degrees: up, round), none to let the neck wander.</summary>
        public Heard Step(float dt, float t, float moved, float open, float low, Act act, float at, Vector2? look)
        {
            var heard = Heard.None; bool hang = _root.GlobalBasis.Y.Y < 0; float stride = Mathf.Lerp(0.42f, 0.74f, low), v = moved / Mathf.Max(dt, 0.001f); int k0 = Mathf.FloorToInt(_ph / Mathf.Pi); _ph += moved * Mathf.Pi / stride; int k1 = Mathf.FloorToInt(_ph / Mathf.Pi);
            _gait = Mathf.MoveToward(_gait, Mathf.Min(1, v / 0.7f), dt * 4); if (k1 != k0) heard |= low > 0.6f && k1 % 2 == 0 ? Heard.Foot | Heard.Hand : Heard.Foot; if (act == Act.None && (_nextFit -= dt) < 0) { _nextFit = Rn(4, 11); _fit = 0.8f; heard |= Heard.Crack; } if (act == Act.Fit && at < 0.05f) _fit = 1.1f;
            _fit = Mathf.Max(0, _fit - dt); float fit = Mathf.Min(1, _fit * 3), jit = fit * Mathf.Sin(t * 47), jit2 = fit * Mathf.Sin(t * 61 + 1);

            // the acts, each as what it adds
            float rear = act == Act.Rear ? Env(at, 0.22f, 0.6f, 0.95f) : 0, shake = rear * Mathf.Sin(t * 52), blade = 0, rake = 0, rakeUp = 0, snap = 0, lunge = 0, feed = act == Act.Feed ? S(0, 0.6f, at) : 0, grow = 1;
            if (act == Act.Blade) { blade = at < 0.27f ? S(0, 0.27f, at) : at < 0.38f ? Mathf.Lerp(1, -0.55f, (at - 0.27f) / 0.11f) : -0.55f * (1 - S(0.62f, 1.05f, at)); lunge = S(0.24f, 0.36f, at) * (1 - S(0.6f, 1.0f, at)); }
            if (act == Act.Rake) { rakeUp = Env(at, 0.24f, 0.55f, 1.0f); rake = at < 0.24f ? S(0, 0.24f, at) : at < 0.42f ? Mathf.Lerp(1, -1, (at - 0.24f) / 0.18f) : -(1 - S(0.6f, 1.05f, at)); snap = Env(at - 0.3f, 0.08f, 0.14f, 0.24f) + Env(at - 0.56f, 0.07f, 0.1f, 0.2f); lunge = S(0.28f, 0.42f, at) * (1 - S(0.7f, 1.05f, at)) * 0.8f; }
            bool born = act == Act.Born; float bw = 0;
            if (born)
            {
                BirthAt(at, _b); bw = 1 - S(11.7f, 12.3f, at); grow = 0.12f + 0.13f * S(1.5f, 5, at) + 0.75f * S(6.4f, 8.9f, at); _gait = 0; low = 0; rear = Env(at - 9.25f, 0.22f, 0.95f, 1.3f); shake = rear * Mathf.Sin(t * 52); open = Mathf.Max(rear, 0.72f * Env(at - 6.6f, 1.4f, 2.5f, 3)); fit = Mathf.Max(0.55f * Env(at - 0.3f, 0.3f, 2.2f, 2.5f), Mathf.Max(0.5f * Env(at - 3.3f, 0.1f, 2, 2.4f), 0.22f * Env(at - 6.2f, 0.5f, 2, 2.4f))); jit = fit * Mathf.Sin(t * 43); jit2 = fit * Mathf.Sin(t * 57 + 1); foreach (float c in Cracks) if (at >= c && at - dt < c) heard |= Heard.Crack; }
            float hand = 0, spit = 0, wrap = 0; if (act == Act.Grab)
            {
                hand = S(Hand - 0.7f, Hand + 0.75f, at) * (1 - S(Burst - 0.1f, Burst + 0.12f, at)); spit = S(Stab - 0.75f, Stab - 0.25f, at) * (1 - S(Burst - 0.1f, Burst + 0.15f, at)); wrap = S(Shut - 0.5f, Shut + 0.45f, at) * (1 - S(Burst - 0.05f, Burst + 0.12f, at)); snap = wrap * (0.55f + 0.45f * Mathf.Sin(t * 11)) * S(Shut, Shut + 0.3f, at);
                rear = Env(at - Burst, 0.12f, 0.6f, 1.05f); shake = rear * Mathf.Sin(t * 52); jit += wrap * 0.35f * Mathf.Sin(t * 23) + Env(at - Stab, 0.03f, 0.08f, 0.25f) * Mathf.Sin(t * 60); foreach (float c in new[] { 0.5f, 1.2f, Hand - 0.3f, Stab, Haul, Haul + 0.5f, Haul + 1 }) if (at >= c && at - dt < c) heard |= Heard.Crack;
            }
            low = Mathf.Max(low, feed); open = Mathf.Max(open, rear);

            // hips, and what stands on them: down on the bad side, over the good one; a dip as each foot takes the weight
            float good = Mathf.Sin(_ph) * _gait, breath = Mathf.Sin(t * 1.9f) + 0.35f * Mathf.Sin(t * 5.1f) * (1 - _gait), dip = _gait * (0.035f + 0.045f * Mathf.Max(0, good)) * (1 - 0.5f * low);
            var hip = Hip - V(0.035f * good, 0.42f * low + dip + 0.01f * breath - 0.03f * rear + 0.05f * lunge, 0.16f * lunge - 0.05f * rear);
            float pitch = -9 - 58 * low - 6 * _gait + 2 * breath + 17 * rear + 13 * Mathf.Max(0, blade) - 20 * lunge + jit * 5 + 6 * feed * Mathf.Sin(t * 9.4f) * Mathf.Max(0, Mathf.Sin(t * 1.7f)), yaw = -11 * good - 17 * blade - 26 * rake + jit2 * 5, roll = 7 * good + 4 + 5 * jit + 6 * shake * 0.4f - 9 * rake;
            if (bw > 0) { hip = hip.Lerp(V(0, _b[1] + 0.012f * breath, 0.04f + _b[2]), bw); pitch = Mathf.Lerp(pitch, _b[3] + 3 * breath + 5 * jit, bw); yaw = Mathf.Lerp(yaw, _b[4] + 6 * jit2, bw); roll = Mathf.Lerp(roll, _b[5] + 6 * jit, bw); }
            var r = Basis.FromEuler(V(D(pitch), D(yaw), D(roll))); _body.Transform = new Transform3D(r, hip - r * Hip);

            const float L1 = 0.4206f, L2 = 0.5483f;
            for (int i = 0; i < 2; i++)
            {   // (the bad leg spends longer on the floor, and is pulled rather than lifted)
                float q = _ph + i * Mathf.Pi, w = q + (i == 0 ? -0.35f : 0.35f) * Mathf.Sin(q), z = -0.05f + stride / 2 * Mathf.Cos(w) * _gait - (i == 0 ? 0.24f : -0.12f) * lunge, up = Mathf.Max(0, Mathf.Sin(w)) * _gait, y = 0.02f + (i == 0 ? 0.16f : 0.035f + 0.08f * low) * up; var h = V((i == 0 ? -1 : 1) * (0.088f + 0.06f * low) + 0.6f * hip.X, hip.Y - 0.015f, hip.Z - 0.02f); if (bw > 0) { y = Mathf.Lerp(y, _b[6] + (i == 0 ? 0.03f : 0) * Mathf.Abs(jit), bw); z = Mathf.Lerp(z, _b[7] + (i == 0 ? 0.07f : -0.04f) + 0.05f * jit2 * (i == 0 ? 1 : -1), bw); } float dy = y - h.Y, dz = z - h.Z, d = Mathf.Clamp(Mathf.Sqrt(dy * dy + dz * dz), 0.2f, L1 + L2 - 0.004f);
                float to = Mathf.Atan2(dz, dy), a = to + Mathf.Acos(Mathf.Clamp((L1 * L1 + d * d - L2 * L2) / (2 * L1 * d), -1, 1)), ky = L1 * Mathf.Cos(a), kz = L1 * Mathf.Sin(a), a1 = a - Mathf.Atan2(-0.13f, -0.4f), a2 = Mathf.Atan2(d * Mathf.Sin(to) - kz, d * Mathf.Cos(to) - ky) - Mathf.Atan2(0.06f, -0.545f) - a1;
                _leg[i].Visible = !born || at > 4.6f; _leg[i].Position = h; _leg[i].Basis = new Basis(Vector3.Up, (i == 0 ? 1 : -1) * (0.1f + 0.35f * low) - (i == 1 ? 0.25f * _gait : 0)) * new Basis(Vector3.Back, (i == 0 ? -1 : 1) * 0.2f * low) * new Basis(Vector3.Right, a1); _shin[i].Rotation = V(a2, 0, D(i == 1 ? 7 * _gait : 0));
            }

            // arms: hanging and swinging when it's up; on the floor, turn about with the feet, when it's down; reaching for what's under it from a ceiling
            float hands = low * (1 - feed) * (hang ? 0 : 1), sw = good * 24 * (1 - low), reach = Mathf.Sin(_ph + 0.4f) * _gait * hands; float plumb = -pitch * low;   // (plumb: what brings an arm back to hanging straight, bent over)
            float a0x = -4 + sw * 0.5f + plumb * 0.95f + hands * (18 + 34 * reach) + 142 * Mathf.Max(0, blade) - 62 * Mathf.Min(0, blade) + 26 * rear + 9 * open + (hang ? 128 * open * (1 - spit) : 0) + feed * (20 + 14 * Mathf.Sin(t * 6)), a0z = -9 - 12 * open - 46 * rear - 14 * Mathf.Max(0, blade) - 14 * low + shake * 6 + jit * 8;
            float a1x = 5 - sw + plumb * 0.95f + hands * (14 - 36 * reach) + 38 * open * (1 - low) + 20 * rear + 58 * rakeUp + (hang ? 118 * open : 0) + feed * (16 - 14 * Mathf.Sin(t * 6)) + 3 * breath, a1z = 8 + 9 * open + 62 * rear + 14 * low + 40 * rakeUp * (0.4f + 0.6f * rake) - shake * 6 - jit2 * 9;
            float f0x = 0, f1x = 0; if (bw > 0) { a0x = Mathf.Lerp(a0x, _b[8] + 10 * jit, bw); a0z = Mathf.Lerp(a0z, _b[9], bw); a1x = Mathf.Lerp(a1x, _b[11] - 9 * jit2, bw); a1z = Mathf.Lerp(a1z, _b[12], bw); f0x = _b[10] * bw; f1x = _b[13] * bw; }
            _arm[0].Rotation = V(D(a0x), D(6 + 10 * rear), D(a0z)); _fore[0].Rotation = V(D(f0x + 3 * breath + 34 * Mathf.Max(0, blade) + 26 * Mathf.Min(0, blade) - 62 * hands + 10 * rear + jit * 9 - 40 * feed), 0, 0);
            _arm[1].Rotation = V(D(a1x), D(-8 * open + 44 * rakeUp * rake), D(a1z)); _fore[1].Rotation = V(D(f1x + 16 * open - 14 * low + 5 * Mathf.Sin(t * 2.3f) + 26 * rakeUp * Mathf.Max(0, rake) - jit * 9 + 18 * rear), 0, D(6 * Mathf.Sin(t * 1.3f)));

            if (hand > 0 || spit > 0)
            {   // the palm on his face, from over his shoulder; the blade drawn back beside him, and then in at the back and out at the front
                Reach(1, Wrist(1) + V(0, -0.13f, -0.06f), Face + Facing * 0.075f + V(0, 0.05f + 0.25f * (1 - S(Hand, Hand + 0.7f, at)), 0) + Facing * 0.22f * (1 - S(Hand + 0.1f, Hand + 0.75f, at)), hand);
                float in_ = S(Stab - 0.03f, Stab + 0.07f, at), twist = Env(at - Stab - 0.12f, 0.1f, 0.25f, 0.45f); var across = Facing.Cross(Vector3.Up).Normalized(); Reach(0, Edge[4], Chest + Facing * Mathf.Lerp(-0.42f, 0.36f, in_) + across * (0.34f * (1 - in_) + 0.03f * twist) + V(0, 0.1f * (1 - in_) - 0.03f * twist, 0), spit);
            }

            // the neck: at whatever it's watching, or from one hold to another; either way in snaps, and now and then too far
            if ((_hold -= dt) < 0) { _hold = look != null ? Rn(0.12f, 0.7f) : Rn(0.5f, 2.6f); var old = _neckTo; _neckTo = look is { } l ? V(Mathf.Clamp(l.X, -40, 60) + Rn(-4, 4), Mathf.Clamp(l.Y, -78, 78) + Rn(-6, 6), Rn(-1, 1) < -0.4f ? Rn(-46, 46) : Rn(-14, 14)) : V(Rn(-16, 22), Rn(-52, 52), Rn(-26, 30)); if ((old - _neckTo).Length() > 62) heard |= Heard.Crack; }
            _neck = _neck.Lerp(_neckTo, 1 - Mathf.Exp(-dt * 17)); var nk = _neck * (1 - feed); float nod = 3 * Mathf.Sin(t * 1.1f) - 4 + 5 * Mathf.Abs(good); if (bw > 0) { nk = nk.Lerp(V(_b[14] - nod, yaw * 0.7f, _b[15] + roll * 0.6f), bw); } else if (look == null || hang) nk.X -= pitch * 0.8f * low; else nk.X -= pitch;
            _head.Rotation = V(D(Mathf.Clamp(nk.X + nod - 26 * rear + 30 * snap - 12 * lunge * (1 - snap) + jit * 13 - feed * (4 + 9 * Mathf.Sin(t * 9.4f)), -75, 80)), D(nk.Y - yaw * 0.7f + jit2 * 14), D(nk.Z - roll * 0.6f + 9 * jit + shake * 8));

            // jaws, tongue: shut on a bite
            float cry = born ? Mathf.Max(Env(at - 2.85f, 0.12f, 0.7f, 1.1f), 0.7f * Env(at - 4.7f, 0.3f, 1.2f, 1.7f)) : 0; float j = Mathf.Max(0, 34 * cry + 4 + 6 * Mathf.Max(0, Mathf.Sin(t * 1.7f)) + 38 * open + 26 * rear + 12 * lunge - 30 * snap + 9 * Mathf.Abs(jit) + feed * (14 + 14 * Mathf.Sin(t * 9.4f))); _jl.Rotation = V(0, D(j * 0.55f), D(-j * 0.8f)); _jr.Rotation = V(0, D(-j * 0.5f), D(j * 0.7f));
            var turn = V(pitch, yaw, roll); var dv = (turn - _was) / Mathf.Max(dt, 0.001f); _was = turn; if (dv.Length() > 900) dv = dv.Normalized() * 900;
            Spring(ref _tng, ref _tngV, V(open * 22 + feed * 40, 9 * Mathf.Sin(t * 2.1f), 0) - dv * 0.03f, 90, 7, dt); _tongue.Rotation = V(D(_tng.X), D(_tng.Y), D(_tng.Z)); float tl = 0.75f + 0.5f * open + 0.3f * rear + feed * (0.7f + 0.3f * Mathf.Sin(t * 9.4f)); _tongue.Scale = V(1, tl, tl);

            // wings: folded down the back; shivering; beaten when it's angry; crumpled wet things when they're new, that fill as it pumps them
            _head.Visible = !born || at > 0.9f; _arm[0].Visible = !born || at > 3.15f; _arm[1].Visible = !born || at > 3.85f; _guts.Visible = !born || at > 2; float beat = wrap > 0.05f ? 0 : open > 0.6f ? 0.34f * Mathf.Sin(t * 38) : 0.035f * Mathf.Sin(t * 2.2f) + 0.2f * jit + 0.1f * Mathf.Max(0, Mathf.Sin(t * 0.61f) - 0.75f) * 4 * Mathf.Sin(t * 30); if (born) beat = rear > 0.3f ? beat : 0.03f * jit + 0.3f * Mathf.Sin((at - 6.6f) * 3.1f) * Env(at - 6.6f, 0.8f, 2.1f, 2.6f);
            for (int i = 0; i < 2; i++) { int s = i == 0 ? -1 : 1; float fold = Mathf.Lerp(Mathf.Lerp(1.22f, 0.1f, open), -1.3f + 0.06f * Mathf.Sin(t * 9 + i), wrap) + beat * (i == 1 ? 0.7f : 1) + (1 - grow) * 0.35f; _wing[i].Basis = (new Basis(Vector3.Up, -s * fold) * new Basis(Vector3.Back, -s * ((0.16f * (1 - open) + 0.7f * (1 - grow)) * (1 - wrap) - 0.3f * wrap))).Scaled(Vector3.One * grow * (1 + 0.16f * wrap)); }

            for (int i = 0; i < 4; i++) { int s = i % 2 == 0 ? -1 : 1; float q = t * (1.4f + 0.5f * i) + i * 1.9f, near = Mathf.Max(rakeUp, Mathf.Max(lunge, feed)); _limb[i].Rotation = V(D(16 * Mathf.Sin(q) + near * 24 * Mathf.Sin(t * 19 + i * 2)), D(-s * (12 + 18 * Mathf.Sin(q * 0.7f) - 42 * near)), D(s * (8 * Mathf.Sin(q * 1.3f) + 14 * open + 40 * rear + 14 * jit))); }
            Spring(ref _belly, ref _bellyV, V(-6 + 5 * breath - pitch * 0.3f * low - 16 * rear + 7 * feed * Mathf.Sin(t * 4.7f), -8 * good, 3 * Mathf.Sin(t * 1.2f)) - dv * 0.05f, 46, 4.2f, dt); _tail.Rotation = V(D(_belly.X), D(_belly.Y), D(_belly.Z)); float p = 1 + 0.035f * Mathf.Sin(t * 2.4f) + 0.05f * feed * Mathf.Sin(t * 9.4f); float out_ = born ? 0.25f + 0.75f * S(4.7f, 6.1f, at) : 1; _tail.Scale = V(p, 2 - p, p) * out_; if (bw > 0) _tail.Rotation = V(D(Mathf.Lerp(_belly.X, Mathf.Lerp(10, 26, S(5, 6.4f, at)) + 4 * breath, bw)), D(_belly.Y), D(_belly.Z));
            Spring(ref _gut, ref _gutV, V(-pitch * 0.92f, 0, -roll) - dv * 0.05f, 60, 3.6f, dt); _guts.Rotation = V(D(_gut.X), D(_gut.Y), D(_gut.Z)); float rate = 5.2f + 5 * Mathf.Max(open, lunge), hb = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * rate)), 6); _heart.Scale = Vector3.One * (1 + 0.2f * hb); return heard;
        }
    }

    /// <summary>
    /// SCP-200's silk once it has been torn: the bottom half still lying there, and the top in ragged strips hinged along the sides that turn out and curl.
    /// "S0".."S17", each a chain of three; Open lays them by how long ago it began to tear. In the cocoon's own space (AnnexModels23.Cocoon): z -0.86..0.86, middle at y 0.3.
    /// </summary>
    public sealed class Torn
    {
        const int Rows = 9; const float A0 = 0.16f, Near = 0.34f; static float Rad(float t) => 0.02f + 0.315f * Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Clamp(0.04f + 0.93f * t, 0, 1)), 0.62f) * (1 - 0.3f * t);
        static Vector3 At(float t, float a, float k = 1) => V(Mathf.Cos(a) * Rad(t) * k, 0.3f + Mathf.Sin(a) * Rad(t) * 0.9f * k, -0.86f + 1.724f * t); static float Edge(int i) => 0.085f + 0.83f * i / Rows + (i is 0 or Rows ? 0 : 0.022f * Mathf.Sin(i * 2.7f));
        static StandardMaterial3D? _m; static StandardMaterial3D Silk => _m ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.62f, MetallicSpecular = 0.4f, NormalEnabled = true, NormalScale = 0.8f, NormalTexture = TextureCache.Load(AnnexMesh.AssetPath("flesh031_n.png")), Uv1Triplanar = true, Uv1Scale = Vector3.One * 7 };
        static Color Hue(Vector3 p, bool inside) { float f = Fbm(V(p.X * 9, p.Y * 9, p.Z * 9)), g = N(V(p.X * 70, p.Y * 70, p.Z * 9)); return inside ? Mix(new Color(0.3f, 0.1f, 0.07f), new Color(0.55f, 0.36f, 0.2f), (f - 0.36f) * 2.4f + (g - 0.5f) * 0.3f) : Mix(new Color(0.36f, 0.25f, 0.15f), new Color(0.6f, 0.46f, 0.3f), (g - 0.4f) * 1.1f + (f - 0.5f)); }
        /// <summary>A piece of the shell with both its faces, a finger apart. f gives a point for u, v in 0..1 and how deep.</summary>
        static MeshInstance3D Skin(int nu, int nv, Func<float, float, float, Vector3> f, Func<float, float, bool>? gone = null)
        {
            var st = new SurfaceTool(); st.Begin(Godot.Mesh.PrimitiveType.Triangles); foreach (float k in new[] { 1f, 0.93f }) for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
            {
                float u = i / (float)nu, u1 = (i + 1f) / nu, v = j / (float)nv, v1 = (j + 1f) / nv; if (gone != null && gone(u + 0.5f / nu, v + 0.5f / nv)) continue; Vector3 a = f(u, v, k), b = f(u1, v, k), c = f(u1, v1, k), d = f(u, v1, k); var n = (c - a).Cross(d - b); if (n.LengthSquared() < 1e-12f) continue; n = -n.Normalized(); foreach (var p in new[] { a, b, c, a, c, d }) { st.SetColor(Hue(p, k < 1)); st.SetNormal(n); st.SetUV(new Vector2(p.X, p.Z)); st.AddVertex(p); }
            }
            return new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = Silk };
        }
        public static void Build(Node3D r)
        {
            // the half that stays, with a rim like torn paper; and the two ends, whole
            r.AddChild(Skin(64, 40, (u, v, k) => { float t = 0.012f + 0.976f * u; bool end = t < Edge(0) || t > Edge(Rows); float rag = end ? Mathf.Pi / 2 : A0 + 0.16f * (Fbm(V(u * 26, 0, 3)) - 0.4f), rag2 = end ? Mathf.Pi / 2 : A0 + 0.16f * (Fbm(V(u * 26, 5, 3)) - 0.4f); return At(t, Mathf.Lerp(rag, -Mathf.Pi - rag2, v), k); }));
            var fibre = Wet(0.44f, 0.33f, 0.2f, 0.9f); var g = new Random(202); float R() => (float)g.NextDouble();
            for (int i = 0; i < Rows * 2; i++)
            {
                int s = i % 2 == 0 ? 1 : -1, row = i / 2; float t0 = Edge(row), t1 = Edge(row + 1), tm = (t0 + t1) / 2, top = Mathf.Pi / 2 + 0.16f * (R() - 0.35f); float An(float v) { float a = Mathf.Lerp(A0 - 0.05f, top, v); return s > 0 ? a : Mathf.Pi - a; } Node3D on = r; var was = Vector3.Zero; float seed = i * 3.7f;
                for (int c = 0; c < 3; c++)
                {
                    float v0 = c / 3f, v1 = (c + 1) / 3f; var o = At(tm, An(v0)); var n = Sub(on, c == 0 ? "S" + i : "C", o - was); was = o; int cc = c;
                    n.AddChild(Skin(10, 6, (u, v, k) => { float w = Mathf.Lerp(v0, v1 + (cc < 2 ? 0.012f : 0), v), side = (u - 0.5f) * (1 - 0.3f * w * w) + 0.06f * (N(V(w * 9, seed, u > 0.5f ? 4 : 0)) - 0.5f) * 2 * Mathf.Abs(u - 0.5f) * 2; float rag = cc == 2 ? v * (0.55f + 0.75f * N(V(u * 5, seed, 2))) : v; w = Mathf.Lerp(v0, v1 + (cc < 2 ? 0.012f : 0), rag); return At(tm + side * (t1 - t0) * 1.03f, An(w), k) - o; }));
                    if (c == 2) for (int q = 0; q < 5; q++) { var a = At(Mathf.Lerp(t0, t1, 0.1f + 0.8f * R()), An(0.86f + 0.1f * R())) - o; Tube(n, new[] { a, a + V(-s * 0.05f * R(), 0.03f * R(), 0.03f * (R() - 0.5f)), a + V(-s * (0.05f + 0.1f * R()), -0.03f * R(), 0.06f * (R() - 0.5f)) }, x => 0.0026f * (1 - 0.8f * x), fibre, 7, 5); } on = n;
                }
            }
            for (int k = 0; k < 26; k++) { float s = k % 2 == 0 ? -1 : 1, z = -0.75f + 1.5f * R(); Tube(r, new[] { V(s * 0.22f, 0.24f, z), V(s * 0.42f, 0.09f, z + 0.05f), V(s * (0.52f + 0.22f * R()), 0.004f, z + 0.12f * (R() - 0.5f)) }, _ => 0.0035f, fibre, 14, 6); } Tube(r, new[] { V(0, 0.3f, 0.84f), V(0.02f, 0.35f, 0.95f), V(0, 0.48f, 1.0f) }, t => 0.028f - 0.01f * t, fibre, 14, 12);
        }
        readonly Node3D[] _s = new Node3D[Rows * 2], _c = new Node3D[Rows * 2], _d = new Node3D[Rows * 2];
        public Torn(Node3D r) { for (int i = 0; i < _s.Length; i++) { _s[i] = (Node3D)r.FindChild("S" + i, true, false); _c[i] = (Node3D)_s[i].FindChild("C", false, false) ?? (Node3D)_s[i].FindChild("C*", true, false); _d[i] = (Node3D)_c[i].FindChild("C*", true, false); foreach (var n in new[] { _s[i], _c[i], _d[i] }) n.SetMeta(AnnexRoomSync.OwnAnim, true); } }
        /// <summary>at: seconds into the birth (a big number: as it's left lying).</summary>
        public void Open(float at)
        {
            float S(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.Clamp((at - a) / (b - a), 0, 1)); float heave = at < 5.8f ? Mathf.Sin(at * 43) * 0.012f + 0.05f * Mathf.Max(0, Mathf.Sin(at * 7.5f)) * (1 - S(4.5f, 5.8f)) : 0;
            for (int i = 0; i < _s.Length; i++)
            {
                int s = i % 2 == 0 ? 1 : -1, row = i / 2; float t = (row + 0.5f) / Rows, far = Mathf.Abs(t - Near), h = 0.5f + 0.5f * Mathf.Sin(i * 5.3f);
                float slit = 0.1f * S(0.5f + far * 1.2f, 0.75f + far * 1.4f), hump = 0.42f * Mathf.Clamp(1.25f - far * 2.6f, 0, 1) * (0.45f * S(1.35f, 1.75f) + 0.55f * S(2.0f, 2.5f)), thrown = (0.92f + 0.12f * h) * (s < 0 ? S(3.38f + far * 0.45f, 3.6f + far * 0.5f) : S(3.98f + far * 0.45f, 4.2f + far * 0.5f)) * (t < 0.72f ? 1 : 0.3f) + (t < 0.72f ? 0 : 0.6f * S(4.75f, 5.6f)); float o = Mathf.Max(slit + hump, thrown); if (o < 0.95f) o += heave * Mathf.Min(1, o * 5);
                _s[i].Rotation = V(0, D2((h - 0.5f) * 26 * o), D2(-s * o * (62 + 22 * h))); _c[i].Rotation = V(0, 0, D2(-s * o * (34 + 26 * h))); _d[i].Rotation = V(0, D2((0.5f - h) * 30 * o), D2(-s * o * (22 + 40 * (1 - h))));
            }
        }
        static float D2(float d) => Mathf.DegToRad(d);
    }
}
