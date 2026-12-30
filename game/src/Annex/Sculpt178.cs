using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-178-1, sculpted (user 2026-12-29: "model the scp-178-1 instances more. give them a better attacking animation"): 2.95 m at the
/// crown, starved, on legs that bend twice; long hands; out of the shoulder blades a second pair of limbs ending in three blades each;
/// and a face that opens down the middle. One skin over a skeleton, three heads. Shaped on worker threads (Preload), then turned into
/// meshes and bodies a piece a tick (Step), so that nothing has to be made at the moment the glasses go on.
/// Everything is drawn facing -z in the pose it's shaped in: arms down, the blades held out to the sides.
/// </summary>
public static class Sculpt178
{
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    // ---------------------------------------------------------------- bones (the left side is -x)
    public enum B { Hips, Spine, Chest, Neck, Head, JawL, JawR, UpL, UpR, ForeL, ForeR, HandL, HandR, FingL, FingR, TipL, TipR, WingL, WingR, WebL, WebR, BladeL, BladeR, ThighL, ThighR, ShinL, ShinR, FootL, FootR }
    /// <summary>Where each bone starts (the right side's; the left is its mirror), and what it hangs from.</summary>
    static readonly (B b, B? up, Vector3 at)[] Def =
    {
        (B.Hips, null, V(0, 1.48f, 0)), (B.Spine, B.Hips, V(0, 1.56f, 0.015f)), (B.Chest, B.Spine, V(0, 1.90f, 0.03f)), (B.Neck, B.Chest, V(0, 2.30f, 0)), (B.Head, B.Neck, V(0, 2.55f, -0.05f)),
        (B.JawR, B.Head, V(0.078f, 2.65f, -0.05f)), (B.UpR, B.Chest, V(0.205f, 2.24f, 0)), (B.ForeR, B.UpR, V(0.27f, 1.74f, 0.02f)), (B.HandR, B.ForeR, V(0.285f, 1.21f, -0.02f)), (B.FingR, B.HandR, V(0.285f, 1.095f, -0.03f)), (B.TipR, B.FingR, V(0.285f, 0.975f, -0.035f)),
        (B.WingR, B.Chest, V(0.08f, 2.17f, 0.1f)), (B.WebR, B.WingR, V(0.46f, 2.42f, 0.2f)), (B.BladeR, B.WebR, V(0.82f, 2.05f, 0.07f)), (B.ThighR, B.Hips, V(0.095f, 1.45f, 0)), (B.ShinR, B.ThighR, V(0.11f, 0.86f, -0.07f)), (B.FootR, B.ShinR, V(0.11f, 0.36f, 0.11f)),
    };
    static readonly Vector3 BladeEnd = V(0.94f, 1.5f, -0.12f);
    public static readonly int Count = Enum.GetValues<B>().Length;
    public static readonly Vector3[] At = new Vector3[Count]; public static readonly int[] Up = new int[Count];
    static Sculpt178()
    {
        foreach (var (b, up, at) in Def)
        {
            At[(int)b] = at; Up[(int)b] = up is { } u ? (int)u : -1; if (at.X == 0) continue; int l = (int)b - 1; At[l] = at with { X = -at.X };
            Up[l] = up is { } w ? (At[(int)w].X != 0 ? (int)w - 1 : (int)w) : -1;
        }
    }

    // ---------------------------------------------------------------- shapes
    static float Sm(float a, float b, float x) { x = Mathf.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static float El(Vector3 p, float x, float y, float z, float a, float b, float c) => AnnexSdf.Ellipsoid(p, V(x, y, z), V(a, b, c));
    static float U(float a, float b, float k) => AnnexSdf.SMin(a, b, k);
    static float Cut(float a, float b, float k) => AnnexSdf.Carve(a, b, k);
    /// <summary>A limb from a to b, as thick as ra at one end and rb at the other.</summary>
    static float Co(Vector3 p, Vector3 a, Vector3 b, float ra, float rb) { var pa = p - a; var ba = b - a; float h = Mathf.Clamp(pa.Dot(ba) / ba.LengthSquared(), 0, 1); return (pa - ba * h).Length() - Mathf.Lerp(ra, rb, h); }
    static Vector3 J(B b) => At[(int)b];

    static float Body(Vector3 w)
    {
        var p = V(Mathf.Abs(w.X), w.Y, w.Z); float d;
        // the trunk: a pelvis with its wings showing, hardly any waist, a barrel of ribs
        d = El(p, 0, 1.475f, 0.015f, 0.128f, 0.095f, 0.09f); d = U(d, Co(p, V(0.05f, 1.47f, -0.06f), V(0.108f, 1.545f, 0.0f), 0.016f, 0.017f), 0.035f); d = U(d, Co(p, V(0.108f, 1.545f, 0.0f), V(0.05f, 1.56f, 0.075f), 0.017f, 0.02f), 0.035f);
        d = U(d, Co(p, V(0, 1.52f, 0.025f), V(0, 1.9f, 0.05f), 0.068f, 0.075f), 0.05f); d = U(d, Co(p, V(0.035f, 1.54f, 0.075f), V(0.05f, 1.95f, 0.1f), 0.028f, 0.035f), 0.03f);
        float ribs = El(p, 0, 2.05f, 0.03f, 0.158f, 0.25f, 0.13f); d = U(d, ribs, 0.045f); d = Cut(d, El(p, 0, 1.80f, -0.135f, 0.12f, 0.15f, 0.085f), 0.05f);
        if (p.Y is > 1.78f and < 2.26f && p.X < 0.2f)
        {
            float th = Mathf.Atan2(p.X, -(p.Z - 0.03f)), t = (p.Y - 0.07f * Mathf.Cos(th)) / 0.047f, r = 0.5f + 0.5f * Mathf.Cos(t * Mathf.Tau), on = Sm(0.28f, 0.6f, th) * Sm(2.75f, 2.3f, th) * Sm(1.80f, 1.88f, p.Y) * Sm(2.24f, 2.14f, p.Y); d -= (0.0105f * r * r - 0.0035f) * on;
        }
        d = U(d, Co(p, V(0, 2.22f, -0.085f), V(0, 1.96f, -0.104f), 0.012f, 0.008f), 0.03f); d = U(d, Co(p, V(0.018f, 2.262f, -0.082f), V(0.185f, 2.292f, -0.018f), 0.0125f, 0.016f), 0.018f);
        d = Cut(d, El(p, 0.085f, 2.31f, -0.05f, 0.05f, 0.024f, 0.028f), 0.02f);   // (the hollow behind the collarbone)
        d = U(d, El(p, 0.1f, 2.185f, -0.062f, 0.08f, 0.045f, 0.022f), 0.045f); d = U(d, El(p, 0.088f, 2.11f, 0.13f, 0.052f, 0.115f, 0.028f), 0.022f); d = U(d, Co(p, V(0, 2.43f, 0.02f), V(0.175f, 2.27f, 0.03f), 0.034f, 0.04f), 0.05f);
        // a long neck with its cords
        d = U(d, Co(p, V(0, 2.24f, 0.015f), V(0, 2.57f, -0.045f), 0.056f, 0.042f), 0.04f); d = U(d, Co(p, V(0.016f, 2.25f, -0.066f), V(0.043f, 2.56f, -0.05f), 0.0085f, 0.012f), 0.012f); d = U(d, El(p, 0, 2.41f, -0.066f, 0.014f, 0.026f, 0.014f), 0.014f);
        // the spine stands out all the way down
        for (int i = 0; i < 17; i++)
        {
            float y = 1.5f + i * 0.0615f; if (Mathf.Abs(p.Y - y) > 0.08f || p.X > 0.07f) continue; float z = y < 1.9f ? Mathf.Lerp(0.1f, 0.14f, (y - 1.5f) / 0.4f) : y < 2.15f ? Mathf.Lerp(0.14f, 0.155f, (y - 1.9f) / 0.25f) : Mathf.Lerp(0.155f, 0.012f, Mathf.Pow((y - 2.15f) / 0.4f, 0.8f)), s = i is > 5 and < 13 ? 1 : 0.6f;
            d = U(d, Co(p, V(0, y, z - 0.02f), V(0, y - 0.012f, z + 0.03f * s), 0.017f, 0.0055f), 0.012f);
        }
        // arms
        d = U(d, El(p, 0.2f, 2.238f, 0.002f, 0.055f, 0.062f, 0.055f), 0.04f); float a = Co(p, J(B.UpR), J(B.ForeR), 0.041f, 0.027f); a = U(a, El(p, 0.232f, 2.03f, -0.018f, 0.03f, 0.11f, 0.03f), 0.03f); a = U(a, El(p, 0.27f, 1.74f, 0.026f, 0.03f, 0.036f, 0.033f), 0.015f);
        a = U(a, Co(p, J(B.ForeR), J(B.HandR), 0.029f, 0.019f), 0.012f); a = U(a, El(p, 0.277f, 1.6f, 0.0f, 0.031f, 0.095f, 0.034f), 0.03f); a = Cut(a, Co(p, V(0.30f, 1.55f, 0.008f), V(0.305f, 1.25f, -0.018f), 0.006f, 0.004f), 0.012f); a = U(a, El(p, 0.296f, 1.225f, 0.0f, 0.013f, 0.016f, 0.014f), 0.012f); d = U(d, a, 0.03f);
        // the other pair, out of the shoulder blades: a root of muscle, a spur at the elbow, a knot at the wrist
        float g = Co(p, V(0.06f, 2.13f, 0.095f), J(B.WebR), 0.047f, 0.024f); g = U(g, El(p, 0.2f, 2.27f, 0.135f, 0.09f, 0.045f, 0.045f), 0.05f); g = U(g, Co(p, V(0.06f, 2.0f, 0.12f), V(0.2f, 2.25f, 0.14f), 0.02f, 0.018f), 0.03f); g = U(g, El(p, 0.46f, 2.42f, 0.2f, 0.033f, 0.034f, 0.034f), 0.015f); g = U(g, Co(p, J(B.WebR), V(0.515f, 2.545f, 0.265f), 0.021f, 0.003f), 0.014f);
        g = U(g, Co(p, J(B.WebR), J(B.BladeR), 0.026f, 0.019f), 0.014f); g = U(g, El(p, 0.56f, 2.315f, 0.158f, 0.05f, 0.05f, 0.032f), 0.03f); g = U(g, El(p, 0.82f, 2.05f, 0.07f, 0.034f, 0.034f, 0.032f), 0.016f); d = U(d, g, 0.028f);
        // legs that bend twice
        float l = Co(p, J(B.ThighR), J(B.ShinR), 0.076f, 0.04f); l = U(l, El(p, 0.112f, 1.24f, -0.055f, 0.05f, 0.19f, 0.045f), 0.035f); l = U(l, El(p, 0.1f, 1.2f, 0.035f, 0.045f, 0.17f, 0.045f), 0.035f); l = U(l, El(p, 0.11f, 0.862f, -0.092f, 0.036f, 0.045f, 0.028f), 0.018f);
        l = U(l, Co(p, J(B.ShinR), J(B.FootR), 0.040f, 0.022f), 0.018f); l = U(l, El(p, 0.112f, 0.68f, 0.028f, 0.037f, 0.13f, 0.042f), 0.035f); l = U(l, Co(p, V(0.11f, 0.8f, -0.08f), V(0.11f, 0.48f, 0.035f), 0.012f, 0.010f), 0.012f); l = U(l, El(p, 0.11f, 0.36f, 0.12f, 0.026f, 0.032f, 0.032f), 0.014f); l = U(l, Co(p, J(B.FootR), V(0.11f, 0.425f, 0.2f), 0.017f, 0.003f), 0.014f);
        l = U(l, Co(p, J(B.FootR), V(0.11f, 0.055f, -0.03f), 0.023f, 0.032f), 0.016f);
        for (int i = -1; i < 2; i++) { var k = V(0.11f + i * 0.038f, 0.05f, -0.09f + Mathf.Abs(i) * 0.012f); var e = V(0.11f + i * 0.058f, 0.018f, -0.165f + Mathf.Abs(i) * 0.022f); l = U(l, Co(p, V(0.11f + i * 0.014f, 0.05f, -0.03f), k, 0.022f, 0.018f), 0.012f); l = U(l, Co(p, k, e, 0.019f, 0.012f), 0.006f); l = U(l, Co(p, e + V(0, 0.004f, 0), e + V(i * 0.012f, -0.012f, -0.062f), 0.0105f, 0.002f), 0.004f); }
        l = U(l, Co(p, V(0.11f, 0.055f, -0.01f), V(0.11f, 0.014f, 0.085f), 0.02f, 0.006f), 0.016f); return U(d, l, 0.028f);
    }

    /// <summary>Long flat hands: four fingers with two knuckles and a nail, and a thumb.</summary>
    static float Hands(Vector3 w)
    {
        var p = V(Mathf.Abs(w.X), w.Y, w.Z); float d = Co(p, V(0.284f, 1.235f, -0.018f), V(0.285f, 1.18f, -0.022f), 0.0185f, 0.0175f); d = U(d, El(p, 0.285f, 1.14f, -0.027f, 0.0165f, 0.058f, 0.036f), 0.02f);
        for (int i = 0; i < 4; i++)
        {
            float o = i - 1.5f, k = i is 0 or 3 ? 0.87f : 1; Vector3 a = V(0.285f, 1.095f - Mathf.Abs(o) * 0.006f, -0.028f + o * 0.0185f), b = V(0.283f, a.Y - 0.12f * k, a.Z + o * 0.007f), c = V(0.279f, b.Y - 0.1f * k, b.Z + o * 0.003f), e = V(0.271f, c.Y - 0.072f * k, c.Z);
            float f = Co(p, a, b, 0.0098f, 0.0072f); f = U(f, Co(p, b, c, 0.0078f, 0.0062f), 0.004f); f = U(f, Co(p, c, e, 0.0068f, 0.0045f), 0.004f); f = U(f, Co(p, e, e + V(-0.009f, -0.034f, 0), 0.0046f, 0.0008f), 0.002f); f = U(f, Mathf.Min((p - a).Length() - 0.0118f, (p - b).Length() - 0.0094f), 0.004f);
            f = U(f, Co(p, V(0.294f, 1.17f, -0.025f + o * 0.008f), a + V(0.008f, 0, 0), 0.003f, 0.0045f), 0.006f); d = U(d, f, 0.007f);
        }
        float t = Co(p, V(0.28f, 1.165f, -0.05f), V(0.265f, 1.1f, -0.085f), 0.0145f, 0.0092f); t = U(t, Co(p, V(0.265f, 1.1f, -0.085f), V(0.255f, 1.025f, -0.098f), 0.0092f, 0.0055f), 0.004f); t = U(t, Co(p, V(0.255f, 1.025f, -0.098f), V(0.248f, 0.992f, -0.1f), 0.005f, 0.0008f), 0.002f); return U(d, t, 0.012f);
    }

    static Vector3[][]? _sickle; static Vector3[][] Sickle => _sickle ??= Enumerable.Range(-1, 3).Select(i => { Vector3 a = J(B.BladeR) + V(i * 0.014f, -0.01f, 0), e = BladeEnd + V(i * 0.085f, i == 0 ? -0.05f : 0, 0), b = a.Lerp(e, 0.4f) + V(i * 0.022f, 0.03f, 0.075f); return Enumerable.Range(0, 9).Select(k => { float t = k / 8f; return a * (1 - t) * (1 - t) + b * 2 * t * (1 - t) + e * t * t; }).ToArray(); }).ToArray();
    /// <summary>Three sickles side by side, thin the way they lie next to each other and deep the way they cut.</summary>
    static float Blades(Vector3 w)
    {
        var p = V(Mathf.Abs(w.X), w.Y, w.Z); float d = El(p, 0.82f, 2.045f, 0.07f, 0.0365f, 0.034f, 0.033f);
        foreach (var c in Sickle)
        {
            float best = 9, h = 0; Vector3 o = default; for (int k = 0; k < 8; k++) { var ba = c[k + 1] - c[k]; float t = Mathf.Clamp((p - c[k]).Dot(ba) / ba.LengthSquared(), 0, 1); var q = p - c[k] - ba * t; if (q.LengthSquared() < best) { best = q.LengthSquared(); o = q; h = (k + t) / 8; } }
            float r = h < 0.16f ? Mathf.Lerp(0.02f, 0.031f, h / 0.16f) : Mathf.Lerp(0.031f, 0.0034f, Mathf.Pow((h - 0.16f) / 0.84f, 1.2f)), thin = Mathf.Lerp(1.35f, 2.6f, Sm(0.05f, 0.35f, h)) * Mathf.Lerp(1, 0.42f, Sm(0.6f, 1f, h)) * (o.Z < 0 ? 1 + 0.5f * Mathf.Clamp(-o.Z / 0.03f, 0, 1) : 1), s = (V(o.X * thin, o.Y, o.Z).Length() - r) / thin; d = U(d, s, 0.008f);
        }
        return d;
    }

    static float Skull(Vector3 p, int kind)
    {
        float d = El(p, 0, 2.755f, -0.035f, 0.083f, 0.19f, 0.112f); d = U(d, El(p, 0, 2.615f, -0.095f, 0.05f, 0.078f, 0.055f), 0.05f); d = U(d, Co(p, V(0, 2.5f, -0.035f), V(0, 2.6f, -0.04f), 0.042f, 0.05f), 0.035f);
        d = U(d, Co(p, V(0.075f, 2.68f, -0.085f), V(0.055f, 2.6f, -0.1f), 0.013f, 0.012f), 0.022f); d = Cut(d, El(p, 0.092f, 2.755f, -0.095f, 0.026f, 0.055f, 0.045f), 0.03f); d = U(d, Co(p, V(0.0f, 2.8f, -0.142f), V(0.062f, 2.79f, -0.108f), 0.011f, 0.012f), 0.022f);
        if (kind == 0) d = Cut(d, El(p, 0.036f, 2.752f, -0.152f, 0.021f, 0.03f, 0.018f), 0.016f);
        if (kind == 2) { d = Cut(d, El(p, 0.036f, 2.75f, -0.145f, 0.023f, 0.017f, 0.05f), 0.009f); for (int i = 0; i < 3; i++) d = U(d, Co(p, V(0.02f + i * 0.024f, 2.86f - i * 0.02f, -0.115f + i * 0.02f), V(0.026f + i * 0.034f, 2.945f - i * 0.045f, 0.045f + i * 0.02f), 0.013f, 0.003f), 0.012f); }
        return d;
    }
    static readonly (Vector3 c, float r)[] Eyes = MakeEyes();
    static (Vector3, float)[] MakeEyes()
    {
        var g = new Random(1781); var l = new List<(Vector3 c, float r)>(); for (int t = 0; t < 4000 && l.Count < 21; t++)
        {
            float a = ((float)g.NextDouble() - 0.5f) * 2.5f, y = 2.725f + (float)g.NextDouble() * 0.185f, r = 0.0065f + (float)Math.Pow(g.NextDouble(), 2) * 0.012f; var dir = V(Mathf.Sin(a), 0, -Mathf.Cos(a)); var o = V(0, y, -0.035f); float s = 0; for (int k = 0; k < 24; k++) s += Skull(V(Mathf.Abs((o + dir * s).X), y, (o + dir * s).Z), 1) * -0.7f;
            var c = o + dir * (s - r * 0.25f); if (l.All(e => e.c.DistanceTo(c) > (e.r + r) * 1.3f)) l.Add((c, r));
        }
        return l.ToArray();
    }
    /// <summary>The skull with the hole in the front of it, and what stands round the hole.</summary>
    static float Head(Vector3 w, int kind)
    {
        var p = V(Mathf.Abs(w.X), w.Y, w.Z); float d = Cut(Skull(p, kind), El(p, 0, 2.645f, -0.142f, 0.042f, 0.095f, 0.07f), 0.01f);
        for (int i = 0; i < 9; i++) { float a = 0.35f + i * 0.31f, s = Mathf.Sin(a), c = Mathf.Cos(a), z = -0.118f + 0.016f * Mathf.Abs(c), k = 0.55f + 0.45f * (i % 2); var r = V(s * 0.041f, 2.645f + c * 0.088f, z); d = U(d, Co(p, r, r + V(-s * 0.026f, -c * 0.03f, -0.006f) * k, 0.0048f, 0.0006f), 0.002f); }
        if (kind == 1) foreach (var (c, r) in Eyes) d = U(U(d, (w - c).Length() - r * 1.32f + 0.35f * Mathf.Max(0, (w - V(0, c.Y, -0.035f)).Length() - (c - V(0, c.Y, -0.035f)).Length()), 0.006f), (w - c).Length() - r, 0.0008f);
        return d;
    }
    /// <summary>The two halves of the face, shut: a shell over the hole, slit down the middle.</summary>
    static float Jaws(Vector3 w)
    {
        var p = V(Mathf.Abs(w.X), w.Y, w.Z); float o = Skull(p, 3), edge = 0.0016f + 0.0012f * Mathf.Sin(p.Y * 190) + 0.0016f, s = Mathf.Max(o - 0.0026f, -(o + 0.0095f)); float reg = Mathf.Max(Mathf.Max(edge - p.X, p.Z + 0.062f), (V(p.X * 1.15f, p.Y - 2.642f, 0) / 0.107f).Length() * 0.107f - 0.107f); s = -U(-s, -reg, 0.0035f);
        for (int i = 0; i < 8; i++) { float y = 2.565f + i * 0.0205f; var r = V(0.006f, y, -0.146f + 5.2f * (y - 2.64f) * (y - 2.64f)); s = U(s, Co(p, r, r + V(-0.003f, 0.002f, 0.024f), 0.0042f, 0.0006f), 0.002f); } return s;
    }

    // ---------------------------------------------------------------- skin
    static float Hash(int x, int y, int z) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
    static float Noise(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y), z = Mathf.FloorToInt(p.Z); float u = Sm(0, 1, p.X - x), v = Sm(0, 1, p.Y - y), w = Sm(0, 1, p.Z - z); float L(int j, int k) => Mathf.Lerp(Hash(x, y + j, z + k), Hash(x + 1, y + j, z + k), u);
        return Mathf.Lerp(Mathf.Lerp(L(0, 0), L(1, 0), v), Mathf.Lerp(L(0, 1), L(1, 1), v), w);
    }
    /// <summary>Grey as something kept in a jar; stretched pale over bone, dark in the hollows and towards the ends of it. Alpha: how wet.</summary>
    static Color Paint(string part, Vector3 p, Vector3 n, Func<Vector3, float> f)
    {
        float open = Mathf.Clamp(f(p + n * 0.028f) / 0.028f, 0, 1) * 0.6f + 0.4f * Mathf.Clamp(f(p + n * 0.01f) / 0.01f, 0, 1), bone = Mathf.Clamp(-f(p - n * 0.02f) / 0.02f, 0, 1), big = Noise(p * 9), mid = Noise(p * 34);
        var c = new Color(0.15f, 0.138f, 0.148f).Lerp(new Color(0.235f, 0.21f, 0.205f), 0.6f * big + 0.25f * mid).Lerp(new Color(0.37f, 0.335f, 0.305f), 0.75f * Sm(0.85f, 0.45f, bone)).Lerp(new Color(0.17f, 0.10f, 0.115f), 0.55f * Sm(0.62f, 0.85f, Noise(p * 15 + Vector3.One * 7))); float wet = 0.12f + 0.2f * (1 - open);
        float ax = Mathf.Abs(p.X); if (part == "body") c = c.Lerp(new Color(0.09f, 0.08f, 0.09f), 0.75f * Sm(0.3f, 0.03f, p.Y) + 0.5f * Sm(0.6f, 0.82f, ax)); if (part == "hands") { c = c.Lerp(new Color(0.08f, 0.07f, 0.08f), 0.8f * Sm(1.12f, 0.86f, p.Y)); if (p.Y < 0.815f) wet = 0.5f; }
        if (part == "blades") { float h = Sm(2.02f, 1.9f, p.Y); c = c.Lerp(new Color(0.10f, 0.09f, 0.095f), 0.6f).Lerp(new Color(0.34f, 0.30f, 0.25f).Lerp(new Color(0.055f, 0.05f, 0.055f), Sm(1.95f, 1.6f, p.Y) * 0.8f + 0.2f * Noise(V(p.X * 60, p.Y * 6, p.Z * 60))), h); wet = Mathf.Lerp(0.2f, 0.8f, h); }
        if (part.StartsWith("head") || part == "jaws")
        {
            float o = Skull(V(ax, p.Y, p.Z), part == "jaws" ? 3 : part[4] - '0'); bool front = p.Z < -0.05f && ax < 0.06f && p.Y is > 2.53f and < 2.76f; float into = front ? Sm(-0.002f, -0.007f, o) : 0; if (part == "jaws") into = Sm(0.0005f, -0.003f, o);
            c = c.Lerp(new Color(0.30f, 0.035f, 0.04f).Lerp(new Color(0.05f, 0.008f, 0.012f), Sm(-0.01f, -0.045f, o)), into); wet = Mathf.Lerp(wet, 0.75f, into);
            if (part == "head1") foreach (var (e, r) in Eyes) if ((p - e).Length() < r * 1.04f) { c = new Color(0.012f, 0.01f, 0.014f); wet = 1; } if (part == "head2" && (V(ax, p.Y, p.Z) - V(0.036f, 2.75f, -0.12f)).Length() < 0.031f) { c = new Color(0.02f, 0.015f, 0.018f); wet = 0.05f; }
        }
        c *= 0.3f + 0.7f * open; c.A = wet; return c;
    }

    // ---------------------------------------------------------------- meshes, on threads of their own
    sealed class Data { public ImporterMesh Lod = null!; public AnnexSdf.Data M = null!; public float[] Uv2 = null!, W = null!; public Vector2[] Uv = null!, Uz = null!; public int[] Bo = null!; }
    static readonly string[] Parts = { "body", "hands", "blades", "head0", "head1", "head2", "jaws" };
    static Task<Data>[]? _jobs; static readonly ArrayMesh?[] Mesh = new ArrayMesh?[7];
    public static void Preload() => _jobs ??= Parts.Select(n => Task.Run(() => { var w = System.Diagnostics.Stopwatch.StartNew(); var d = Shape(n); lock (Parts) _took = Math.Max(_took, w.ElapsedMilliseconds); return d; })).ToArray(); static long _took;
    public static bool Started => _jobs != null;
    static Data Shape(string n)
    {
        Func<Vector3, float> f = n switch { "body" => Body, "hands" => Hands, "blades" => Blades, "jaws" => Jaws, _ => p => Head(p, n[4] - '0') };
        var (box, cell) = n switch { "body" => (new Aabb(V(-0.9f, -0.02f, -0.27f), V(1.8f, 2.66f, 0.57f)), 0.0108f), "hands" => (new Aabb(V(-0.33f, 0.74f, -0.13f), V(0.66f, 0.54f, 0.2f)), 0.0044f), "blades" => (new Aabb(V(-1.07f, 1.39f, -0.17f), V(2.14f, 0.72f, 0.33f)), 0.0046f), "jaws" => (new Aabb(V(-0.1f, 2.5f, -0.18f), V(0.2f, 0.28f, 0.14f)), 0.0037f), _ => (new Aabb(V(-0.12f, 2.46f, -0.19f), V(0.24f, 0.53f, 0.3f)), 0.0044f) };
        var m = AnnexSdf.Compute(f, null, box, cell, 8, 6); int c = m.Verts.Length; var d = new Data { M = m, Uv = new Vector2[c], Uz = new Vector2[c], Bo = new int[c * 4], W = new float[c * 4] }; m.Colors = new Color[c];
        Parallel.For(0, c, i => { var p = m.Verts[i]; m.Colors[i] = Paint(n, p, m.Normals[i], f); d.Uv[i] = new Vector2(p.X, p.Y); d.Uz[i] = new Vector2(p.Z, 0); Weigh(n, p, d, i * 4); });
        // coarser versions for further off: ten of these are a lot of triangles
        var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = m.Verts; a[(int)Godot.Mesh.ArrayType.Normal] = m.Normals; a[(int)Godot.Mesh.ArrayType.Color] = m.Colors!; a[(int)Godot.Mesh.ArrayType.TexUV] = d.Uv; a[(int)Godot.Mesh.ArrayType.TexUV2] = d.Uz; a[(int)Godot.Mesh.ArrayType.Bones] = d.Bo; a[(int)Godot.Mesh.ArrayType.Weights] = d.W; a[(int)Godot.Mesh.ArrayType.Index] = m.Indices;
        var none = new Godot.Collections.Array(); var shapes = new Godot.Collections.Array<Godot.Collections.Array>(); var lods = new Godot.Collections.Dictionary(); d.Lod = new ImporterMesh(); d.Lod.AddSurface(Godot.Mesh.PrimitiveType.Triangles, a, shapes, lods); d.Lod.GenerateLods(60, 25, none); GC.KeepAlive(a); GC.KeepAlive(none); GC.KeepAlive(shapes); GC.KeepAlive(lods); return d;
    }

    /// <summary>What each bone runs along, and how thick it is there: skin goes with the nearest, and at a joint partly with its neighbours.</summary>
    static readonly (B b, Vector3 a, Vector3 e, float r)[] Runs =
    {
        (B.Hips, V(0, 1.44f, 0), V(0.05f, 1.5f, 0), 0.1f), (B.Spine, V(0, 1.6f, 0.02f), V(0, 1.86f, 0.04f), 0.075f), (B.Chest, V(0, 1.96f, 0.03f), V(0, 2.22f, 0.02f), 0.14f), (B.Neck, V(0, 2.36f, 0), V(0, 2.52f, -0.04f), 0.05f), (B.Head, V(0, 2.6f, -0.05f), V(0, 2.7f, -0.05f), 0.06f),
        (B.UpR, V(0.215f, 2.2f, 0), V(0.268f, 1.76f, 0.02f), 0.035f), (B.ForeR, V(0.27f, 1.72f, 0.02f), V(0.285f, 1.22f, -0.02f), 0.028f), (B.HandR, V(0.285f, 1.2f, -0.02f), V(0.285f, 1.12f, -0.03f), 0.02f),
        (B.WingR, V(0.14f, 2.21f, 0.12f), V(0.45f, 2.41f, 0.195f), 0.035f), (B.WebR, V(0.47f, 2.41f, 0.195f), V(0.81f, 2.06f, 0.075f), 0.026f), (B.BladeR, V(0.825f, 2.045f, 0.068f), V(0.85f, 1.9f, 0.05f), 0.03f),
        (B.ThighR, V(0.1f, 1.36f, -0.01f), V(0.11f, 0.88f, -0.07f), 0.055f), (B.ShinR, V(0.11f, 0.84f, -0.06f), V(0.11f, 0.38f, 0.1f), 0.032f), (B.FootR, V(0.11f, 0.34f, 0.1f), V(0.11f, 0.05f, -0.05f), 0.03f),
    };
    static void Weigh(string n, Vector3 p, Data d, int o)
    {
        bool left = p.X < 0; int Side(B b) => At[(int)b].X != 0 && left ? (int)b - 1 : (int)b; void One(B b) { d.Bo[o] = Side(b); d.W[o] = 1; }
        void Two(B a, B b, float t) { d.Bo[o] = Side(a); d.W[o] = 1 - t; d.Bo[o + 1] = Side(b); d.W[o + 1] = t; }
        if (n == "jaws") { One(B.JawR); return; } if (n.StartsWith("head")) { Two(B.Neck, B.Head, Sm(2.5f, 2.57f, p.Y)); return; } if (n == "blades") { One(B.BladeR); return; }
        if (n == "hands") { float y = p.Y; if (y > 1.17f && p.Z > -0.045f) { Two(B.ForeR, B.HandR, Sm(1.235f, 1.18f, y)); return; } if (p.Z < -0.066f && Mathf.Abs(p.X) < 0.277f && y > 0.98f || y > 1.115f) { One(B.HandR); return; } if (y > 1.03f) Two(B.HandR, B.FingR, Sm(1.112f, 1.078f, y)); else Two(B.FingR, B.TipR, Sm(0.995f, 0.955f, y)); return; }
        var q = V(Mathf.Abs(p.X), p.Y, p.Z); Span<float> r = stackalloc float[Runs.Length]; int best = 0; for (int i = 0; i < r.Length; i++) { r[i] = Co(q, Runs[i].a, Runs[i].e, Runs[i].r, Runs[i].r); if (r[i] < r[best]) best = i; }
        var bb = Runs[best].b; int k = 0; float sum = 0; Span<bool> used = stackalloc bool[Runs.Length];
        while (k < 4)
        {
            int at = -1; for (int i = 0; i < r.Length; i++) { if (used[i] || i != best && Up[(int)Runs[i].b] != (int)bb && Up[(int)bb] != (int)Runs[i].b) continue; if (at < 0 || r[i] < r[at]) at = i; } if (at < 0) break; used[at] = true; float w = Mathf.Exp(-(r[at] - r[best]) / 0.022f); if (w < 0.02f) break; d.Bo[o + k] = Side(Runs[at].b); d.W[o + k] = w; sum += w; k++;
        }
        for (int i = 0; i < k; i++) d.W[o + i] /= sum;
    }

    /// <summary>The next mesh, if there's one to make and it has been shaped: true once they're all there.</summary>
    public static bool Step(bool wait = false)
    {
        Preload(); for (int i = 0; i < Mesh.Length; i++)
        {
            if (Mesh[i] != null) continue; if (!wait && !_jobs![i].IsCompleted) return false; var d = _jobs![i].Result; var n = d.Lod.GetMesh(); d.Lod.Dispose(); d.Lod = null!; Mesh[i] = n; if (!wait) return false;
        }
        return true;
    }
    public static string Sizes => string.Join(", ", Parts.Select((n, i) => $"{n} {(_jobs![i].IsCompleted ? _jobs[i].Result.M.Verts.Length : 0)}")) + $"; shaped in {_took} ms";

    // ---------------------------------------------------------------- one of them
    static ShaderMaterial? _skin;
    public static ShaderMaterial Skin => _skin ??= new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial;
varying vec3 q; void vertex(){ q = vec3(UV, UV2.x); }
float h3(vec3 p){ p = fract(p * vec3(0.1031, 0.11369, 0.13787)); p += dot(p, p.yzx + 19.19); return fract((p.x + p.y) * p.z); }
float n3(vec3 p){ vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(mix(h3(i), h3(i + vec3(1,0,0)), f.x), mix(h3(i + vec3(0,1,0)), h3(i + vec3(1,1,0)), f.x), f.y), mix(mix(h3(i + vec3(0,0,1)), h3(i + vec3(1,0,1)), f.x), mix(h3(i + vec3(0,1,1)), h3(i + vec3(1,1,1)), f.x), f.y), f.z); }
void fragment(){
 vec3 s = q + 0.012 * vec3(n3(q * 21.0), n3(q * 21.0 + 5.0), n3(q * 21.0 + 9.0)); float fib = n3(s * vec3(170.0, 26.0, 170.0)), vein = abs(n3(s * vec3(30.0, 13.0, 30.0) + 31.0) - 0.5) + 0.05 * smoothstep(0.35, 0.65, n3(q * 11.0)), pore = n3(q * 520.0); float near = clamp(1.6 + VERTEX.z * 0.28, 0.0, 1.0);
 float h = (0.0009 * fib + 0.0009 * smoothstep(0.06, 0.0, vein) + 0.0004 * pore) * near * (1.0 - 0.75 * COLOR.a); vec3 N = normalize(NORMAL), px = dFdx(VERTEX), py = dFdy(VERTEX), r1 = cross(py, N), r2 = cross(N, px); float det = dot(px, r1);
 NORMAL = normalize(abs(det) * N - sign(det) * (dFdx(h) * r1 + dFdy(h) * r2));
 ALBEDO = /*cold*/ COLOR.rgb * (0.84 + 0.17 * fib + 0.12 * pore) * mix(vec3(1.0), vec3(0.78, 0.68, 0.8), smoothstep(0.055, 0.0, vein) * (1.0 - COLOR.a)); ROUGHNESS = mix(0.92, 0.22, COLOR.a); SPECULAR = mix(0.2, 0.6, COLOR.a);
 float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.4), side = smoothstep(-0.35, 0.35, N.x); EMISSION = mix(vec3(0.03, 0.13, 0.5), vec3(0.56, 0.05, 0.03), side) * rim * 0.5 + COLOR.rgb * 0.05; }".Replace("/*cold*/", Array.IndexOf(CmdArgs.All, "--coldshader") >= 0 ? $"vec3({new Random().NextDouble() * 1e-4:0.000000000}) +" : "") } };   // (--coldshader: one the driver has never seen, as on a new computer)

    /// <summary>A speck of the skin, made like the bodies are, to be put somewhere out of sight while the map loads: the graphics card's programs
    /// for it are then made in the background, and not (0.7 s, the first time on a computer) when the first body is drawn.</summary>
    public static Node3D Swatch()
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = new[] { V(0, 0, 0), V(0.001f, 0, 0), V(0, 0.001f, 0) }; a[(int)Godot.Mesh.ArrayType.Normal] = new[] { V(0, 0, 1), V(0, 0, 1), V(0, 0, 1) }; a[(int)Godot.Mesh.ArrayType.Color] = new Color[3]; a[(int)Godot.Mesh.ArrayType.TexUV] = new Vector2[3]; a[(int)Godot.Mesh.ArrayType.TexUV2] = new Vector2[3]; a[(int)Godot.Mesh.ArrayType.Bones] = new int[12]; a[(int)Godot.Mesh.ArrayType.Weights] = new float[] { 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 }; a[(int)Godot.Mesh.ArrayType.Index] = new[] { 0, 1, 2 };
        var m = new ArrayMesh(); m.AddArrays(Godot.Mesh.PrimitiveType.Triangles, a); var sk = new Skeleton3D { Name = "Swatch178" }; sk.AddBone("b"); var n = new MeshInstance3D { Mesh = m, MaterialOverride = Skin, Skin = sk.CreateSkinFromRestTransforms(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = AnnexHeldView.ViewLayer }; sk.AddChild(n); n.Skeleton = new NodePath(".."); return sk;
    }

    /// <summary>A body standing the way they stand; its meshes have to be there (Step).</summary>
    public static Being Make(int kind, int seed) { var b = new Being(kind, seed); b.Pose(0.001f, default, 9, 0, 0, null); return b; }

    public sealed class Being
    {
        public readonly Node3D Root = new() { Name = "Being178" }; readonly Skeleton3D _sk = new() { Name = "Bones" }; readonly int _seed; readonly float _size; readonly Quaternion[] _g = new Quaternion[Count]; readonly Vector3[] _p = new Vector3[Count];
        float _phase, _go, _raise, _clock, _yaw, _pitch, _jaw, _since = 9, _tc = 9, _low; int _hits; Vector2 _dir;
        public float Tall => 2.95f * _size;
        /// <summary>Told by whoever moves them: when the next blow lands (seconds; 9 for none), and how many have.</summary>
        public void Blow(float to, int hits) { if (hits != _hits) { _hits = hits; _since = -0.07f; _tc = to; } else if (to > 5 || _tc > 5 || Mathf.Abs(to - _tc) > 0.09f) _tc = to; }
        public Being(int kind, int seed)
        {
            _seed = seed; _size = 0.94f + seed % 4 * 0.035f; _clock = seed * 3.7f; Root.AddChild(_sk); foreach (B b in Enum.GetValues<B>()) _sk.AddBone(b.ToString()); for (int i = 0; i < Count; i++) { if (Up[i] >= 0) _sk.SetBoneParent(i, Up[i]); _sk.SetBoneRest(i, new Transform3D(Basis.Identity, At[i] - (Up[i] >= 0 ? At[Up[i]] : default))); _g[i] = Quaternion.Identity; } _sk.ResetBonePoses();
            var skin = _sk.CreateSkinFromRestTransforms(); for (int i = 0; i < Mesh.Length; i++) { if (i is > 2 and < 6 && i != 3 + kind) continue; var m = new MeshInstance3D { Name = Parts[i], Mesh = Mesh[i], MaterialOverride = Skin, Skin = skin, CustomAabb = new Aabb(V(-1.7f, -0.2f, -1.9f), V(3.4f, 3.9f, 3.4f)) }; _sk.AddChild(m); m.Skeleton = new NodePath(".."); }
            Root.Scale = V(_size * (kind == 2 ? 1.1f : 1), _size, _size);
        }

        void Rot(B b, Quaternion local) { int i = (int)b; var up = Up[i] >= 0 ? _g[Up[i]] : Quaternion.Identity; _g[i] = (up * local).Normalized(); _sk.SetBonePoseRotation(i, local.Normalized()); }
        /// <summary>Points a bone that runs along 'rest' when shaped the way 'want' goes (both in the body's own space).</summary>
        void Aim(B b, Vector3 rest, Vector3 want) { int i = (int)b; var g = new Quaternion(rest.Normalized(), want.Normalized()); _g[i] = g; _sk.SetBonePoseRotation(i, ((Up[i] >= 0 ? _g[Up[i]] : Quaternion.Identity).Inverse() * g).Normalized()); }
        static Quaternion E(float x, float y, float z) => Quaternion.FromEuler(V(x, y, z));
        Vector3 Place(B b) { int i = (int)b, u = Up[i]; return _p[i] = u < 0 ? _p[i] : _p[u] + _g[u] * (At[i] - At[u]); }
        static float Ease(float t) { t = Mathf.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
        static float Wave(float a, float b, float t) => Mathf.Clamp((t - a) / (b - a), 0, 1);

        // the blade limbs: where upper arm, forearm and blades point (x: outwards), for each moment of a blow
        static readonly (Vector3 a, Vector3 b, Vector3 c) Hang = (V(0.42f, 0.72f, 0.5f), V(0.16f, -0.95f, -0.12f), V(-0.02f, -0.96f, -0.26f)), Ready = (V(0.72f, 0.66f, 0.12f), V(0.42f, 0.38f, -0.82f), V(-0.12f, -0.42f, -0.9f)), Back = (V(0.62f, 0.66f, 0.46f), V(0.34f, 0.92f, 0.18f), V(0.1f, 0.62f, -0.76f)), BackLow = (V(0.95f, 0.1f, 0.3f), V(0.88f, 0.2f, 0.42f), V(0.86f, -0.12f, -0.5f)), Hit = (V(0.34f, 0.3f, -0.9f), V(-0.12f, -0.34f, -0.93f), V(-0.24f, -0.78f, -0.58f)), Thru = (V(0.02f, -0.12f, -1f), V(-0.5f, -0.78f, -0.38f), V(-0.62f, -0.72f, 0.32f));
        static (Vector3, Vector3, Vector3) Mix((Vector3 a, Vector3 b, Vector3 c) p, (Vector3 a, Vector3 b, Vector3 c) q, float t) => (p.a.Lerp(q.a, t), p.b.Lerp(q.b, t), p.c.Lerp(q.c, t));
        /// <summary>Which limbs a blow is struck with: right, left, right, both.</summary>
        static bool Uses(int hit, int side) => (hit & 3) switch { 3 => true, 1 => side < 0, _ => side > 0 };

        /// <summary>moved: how far it went since last time, in its own space; roof: headroom; rouse 0/1; notice: how much it minds the player; eye: the player's, in its own space.</summary>
        public void Pose(float dt, Vector3 moved, float roof, float rouse, float notice, Vector3? eye)
        {
            _clock += dt; _since += dt; if (_tc < 5) _tc = Mathf.Max(0, _tc - dt); float t = _clock, sd = _seed * 1.7f; moved /= _size; roof /= _size;
            float speed = new Vector2(moved.X, moved.Z).Length() / Mathf.Max(dt, 1e-4f); _go = Mathf.MoveToward(_go, Mathf.Clamp(speed / 0.4f, 0, 1), dt * 3.5f); if (speed > 0.03f) _dir = _dir.Lerp(new Vector2(moved.X, moved.Z).Normalized(), Mathf.Min(1, dt * 8)); _phase += speed * dt / Mathf.Lerp(1.25f, 1.7f, Mathf.Clamp(speed - 0.6f, 0, 1)); _raise = Mathf.MoveToward(_raise, rouse, dt * (rouse > 0 ? 4.5f : 1.2f));
            // a blow: gathered (-0.42 to -0.09 s), thrown, carried through, taken back
            float wind = _tc < 5 ? Ease(Wave(0.42f, 0.14f, _tc)) : 0, fly = _tc < 5 ? Wave(0.075f, 0, _tc) : 0, thru = _since < 0.7f ? Ease(Wave(0, 0.13f, _since)) : 1, back = _since < 0.7f ? Ease(Wave(0.17f, 0.52f, _since)) : 1, blow = _since < 0.7f ? 1 - back : 0; int next = _hits + 1; if (_since < 0) { blow = 1; thru = 0; }
            float sideN = Uses(next, 1) ? Uses(next, -1) ? 0 : 1 : -1, sideL = Uses(_hits, 1) ? Uses(_hits, -1) ? 0 : 1 : -1, gather = wind * (1 - fly), throwing = Mathf.Max(fly, blow); float r = Ease(_raise);
            float room = eye is { } e1 ? Mathf.Clamp((new Vector2(e1.X, e1.Z).Length() - 1.05f) / 0.75f, 0, 1) : 1;   // (it goes for you, not through you)
            float stoop = Mathf.Clamp((3.03f - roof) / 1.05f, 0, 1); _low = Mathf.Clamp((3.55f - roof) / 0.5f, 0, 1); float br = Mathf.Sin(t * 0.95f + sd), shiver = r * 0.012f * Mathf.Sin(t * 31 + sd);

            // hips: down a little on its hocks, into the blow, side to side with the step
            float ph = _phase * Mathf.Tau, bob = _go * 0.018f * Mathf.Cos(ph * 2), drop = 0.055f + 0.02f * _go + stoop * 0.26f + r * 0.05f + gather * 0.05f + throwing * 0.09f; _p[0] = At[0] + V(_go * 0.016f * Mathf.Sin(ph) + 0.012f * Mathf.Sin(t * 0.31f + sd) * (1 - _go), -drop + bob, stoop * 0.12f + gather * 0.07f - throwing * 0.2f * room + 0.03f * r);
            _sk.SetBonePosePosition(0, _p[0]); float twist = 0.42f * (gather * sideN - throwing * sideL * 1.15f - fly * sideN * 0.6f); Rot(B.Hips, E(-0.05f * r - 0.12f * throwing, 0.05f * _go * Mathf.Sin(ph) - twist * 0.35f, 0.035f * _go * Mathf.Sin(ph)));
            float lean = 0.05f + 0.035f * _go + stoop * 0.62f + r * Mathf.Lerp(-0.04f, 0.13f, room) - gather * 0.24f + throwing * Mathf.Lerp(0.05f, 0.34f, room); Rot(B.Spine, E(-lean * 0.8f - 0.01f * br, -twist * 0.5f, 0.025f * Mathf.Sin(t * 0.27f + sd) * (1 - r))); Rot(B.Chest, E(-lean - 0.012f * br, -twist * 0.75f - 0.05f * _go * Mathf.Sin(ph), shiver)); Place(B.Spine); Place(B.Chest);

            // the head: loose on its neck while it minds its own business; on you when it doesn't
            Place(B.Neck); float wantY = 0.28f * Mathf.Sin(t * 0.21f + sd * 2) * (1 - notice), wantP = -0.06f + 0.05f * Mathf.Sin(t * 0.17f + sd); if (eye is { } e0 && notice > 0) { var to = e0 / _size - (_p[(int)B.Neck] + V(0, 0.35f, -0.05f)); float y = Mathf.Atan2(-to.X, -to.Z), x = Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()); if (Mathf.Abs(y) < 1.9f) { wantY = Mathf.Lerp(wantY, Mathf.Clamp(y, -1.15f, 1.15f), notice); wantP = Mathf.Lerp(wantP, Mathf.Clamp(x, -1.25f, 0.4f), notice); } }
            _yaw = Mathf.Lerp(_yaw, wantY, 1 - Mathf.Exp(-dt * (2 + 9 * r))); _pitch = Mathf.Lerp(_pitch, wantP, 1 - Mathf.Exp(-dt * (2 + 9 * r))); var chest = _g[(int)B.Chest]; float cp = -lean * 1.8f; Rot(B.Neck, E((_pitch - cp) * 0.45f - 0.16f * throwing + 0.12f * gather, _yaw * 0.45f + twist * 0.6f, 0)); var face = E(_pitch, _yaw, 0.09f * Mathf.Sin(t * 0.4f + sd) + r * 0.05f * Mathf.Sin(t * 7.3f + sd)); Rot(B.Head, _g[(int)B.Neck].Inverse() * face);
            _jaw = Mathf.Lerp(_jaw, r * (0.34f + 0.1f * Mathf.Sin(t * 5.1f + sd)) + 0.75f * Mathf.Max(gather, throwing), 1 - Mathf.Exp(-dt * 16)); for (int k = 0; k < 2; k++) { float s = k == 0 ? -1 : 1; Rot(k == 0 ? B.JawL : B.JawR, E(-0.1f * _jaw, -s * 0.66f * _jaw, s * 0.2f * _jaw)); }

            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? -1 : 1; B L(B right) => (B)((int)right - (k == 0 ? 1 : 0)); Vector3 M(Vector3 v) => V(v.X * s, v.Y, v.Z); float sw = _go * Mathf.Sin(ph) * s; bool mine = Uses(next, (int)s), was = Uses(_hits, (int)s) && _since < 0.7f;
                // hands: hanging, fingers working; reaching for you once it's roused
                float grab = r * (0.55f + 0.25f * Mathf.Sin(t * 2.3f + s)) + 0.4f * throwing; var up = (chest * M(V(0.13f + 0.03f * br, -1, 0.02f - 0.22f * sw - stoop * 0.3f))).Lerp(M(V(0.42f, -0.72f, -0.5f - 0.25f * grab)), r); var fo = (_g[(int)B.Spine] * M(V(0.05f, -1, -0.12f - 0.16f * sw - stoop * 0.5f))).Lerp(M(V(0.12f - 0.25f * grab, -0.16f + 0.2f * grab, -1)), r);
                Aim(L(B.UpR), M(At[(int)B.ForeR] - At[(int)B.UpR]), up); Aim(L(B.ForeR), M(At[(int)B.HandR] - At[(int)B.ForeR]), fo); float curl = 0.16f + 0.1f * Mathf.Sin(t * 0.7f + s + sd) + r * (0.25f + 0.3f * Mathf.Sin(t * 6 + s * 2)); Rot(L(B.HandR), E(0.1f + 0.35f * r, 0, s * -0.05f)); Rot(L(B.FingR), E(0, 0, s * -curl)); Rot(L(B.TipR), E(0, 0, s * -curl * 1.2f));
                // the blades
                var q = Mix(Hang, Ready, r); q.Item1 = chest * q.Item1; float idle = (1 - r) * 0.05f, w = Mathf.Sin(t * 0.8f + s * 1.3f + sd); q.Item2 += V(0.4f, 0.3f, 0.5f) * idle * w; q.Item3 += V(0.2f, 0.4f, -0.9f) * (idle * w + r * 0.12f * Mathf.Sin(t * 8.5f + s * 1.9f + sd));
                if (mine && _tc < 5) { q = Mix(q, Mix(Back, BackLow, _low), wind); q = Mix(q, Hit, fly * fly); } if (was) { var h = _since < 0 ? Mix(Mix(Back, BackLow, _low), Hit, Wave(-0.07f, 0, _since)) : Mix(Hit, Thru, thru); q = Mix(h, q, back); }
                Aim(L(B.WingR), M(At[(int)B.WebR] - At[(int)B.WingR]), M(q.Item1)); Aim(L(B.WebR), M(At[(int)B.BladeR] - At[(int)B.WebR]), M(q.Item2)); Aim(L(B.BladeR), M(BladeEnd - At[(int)B.BladeR]), M(q.Item3));
                // legs: each foot stays where it's put while the body goes over it
                float f = _phase + (k == 0 ? 0 : 0.5f); f -= Mathf.Floor(f); float reach = Mathf.Clamp(speed * 0.55f, 0.22f, 0.4f) * _go, along = f < 0.55f ? Mathf.Lerp(1, -1, f / 0.55f) : Mathf.Lerp(-1, 1, Ease((f - 0.55f) / 0.45f)), lift = f < 0.55f ? 0 : Mathf.Sin((f - 0.55f) / 0.45f * Mathf.Pi) * _go; bool lead = sideL * s <= 0;
                var foot = V(s * (0.12f + 0.035f * r), At[(int)B.FootR].Y + 0.15f * lift, At[(int)B.FootR].Z) + V(_dir.X, 0, _dir.Y) * along * reach + V(0, 0, (s > 0 ? 0.09f : -0.09f) * r * (1 - _go) + (lead ? -0.12f : 0.1f) * throwing * (1 - _go)); var tilt = E(-0.5f * lift + 0.1f * _go * Mathf.Max(0, -along), -s * 0.12f, 0);
                var hip = Place(L(B.ThighR)); Vector3 tr = M(At[(int)B.ShinR] - At[(int)B.ThighR]), sr = M(At[(int)B.FootR] - At[(int)B.ShinR]); float l1 = tr.Length(), l2 = sr.Length(); var v = foot - hip; float d = Mathf.Clamp(v.Length(), 0.3f, (l1 + l2) * 0.998f); v = v.Normalized(); float x1 = (l1 * l1 - l2 * l2 + d * d) / (2 * d), h1 = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x1 * x1)); var pole = V(s * 0.12f, 0, -1); pole = (pole - v * pole.Dot(v)).Normalized(); var knee = v * x1 + pole * h1;
                Aim(L(B.ThighR), tr, knee); Aim(L(B.ShinR), sr, v * d - knee); Rot(L(B.FootR), _g[(int)L(B.ShinR)].Inverse() * tilt);
            }
        }
    }
}
