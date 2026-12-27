using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// The shape of SCP-150's left arm (user 2026-12-27: "a better viewmodel"): a forearm of overlapping plates like a woodlouse's
/// back with a paler ridged underside, a plated hand, and fingers in three jointed pieces that end in dark points. Pure
/// geometry, so it can be computed on any thread. Everything runs along -z with the back of the hand up (+y); the thumb
/// is at +x, as on a left hand held palm down.
/// </summary>
public static class ShellArmShape
{
    public sealed class Part { public string Name = "", Parent = ""; public Vector3 At; public float Yaw, Roll; public AnnexSdf.Data Mesh = null!; public bool Cloth; }
    public const float Fore = 0.262f;
    static readonly float[][] Len = { new[] { 0.046f, 0.029f, 0.03f }, new[] { 0.051f, 0.033f, 0.032f }, new[] { 0.047f, 0.03f, 0.03f }, new[] { 0.037f, 0.024f, 0.026f }, new[] { 0.044f, 0.036f, 0.032f } };

    static float Sm(float a, float b, float x) { x = Mathf.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static float Hash(int x, int y, int z) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
    /// <summary>Smooth noise, 0..1.</summary>
    static float Noise(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.X), y = Mathf.FloorToInt(p.Y), z = Mathf.FloorToInt(p.Z); float u = Sm(0, 1, p.X - x), v = Sm(0, 1, p.Y - y), w = Sm(0, 1, p.Z - z);
        float L(int j, int k) => Mathf.Lerp(Hash(x, y + j, z + k), Hash(x + 1, y + j, z + k), u);
        return Mathf.Lerp(Mathf.Lerp(L(0, 0), L(1, 0), v), Mathf.Lerp(L(0, 1), L(1, 1), v), w);
    }

    /// <summary>What a run of plates looks like at a point: how far the surface stands off the limb, and what is there.</summary>
    struct Skin { public float Off, U, Plate, Edge; }
    /// <summary>t along the limb, th round it (0 on top, pi underneath). Each plate is highest at its near edge and dips under the one
    /// before it; its lower corners are drawn out into points.</summary>
    static Skin Plates(float t, float th, float step, float lip, float margin, float sweep)
    {
        float a = Mathf.Abs(th), v = (t + sweep * (1 - Mathf.Cos(a))) / step, u = v - Mathf.Floor(v);
        float saw = u < 0.8f ? 1 - Mathf.Pow(u / 0.8f, 0.85f) : Sm(0.8f, 1, u);
        float m = margin + 0.42f * (saw - 0.45f), on = 1 - Sm(m - 0.09f, m + 0.05f, a);
        float belly = -0.5f * lip + 0.16f * lip * Mathf.Cos(t / step * 2 * Mathf.Tau);
        float bump = 0; if (on > 0.01f) foreach (float c in new[] { 0f, 0.62f, 1.18f }) { float da = (a - c) / 0.13f, du = (u - 0.3f) / 0.13f; bump += Mathf.Exp(-da * da - du * du); }
        return new Skin { Off = Mathf.Lerp(belly, lip * saw + 0.38f * lip * bump, on), U = u, Plate = on, Edge = on * Mathf.Max(Mathf.Max(Sm(0.17f, 0.02f, u), Sm(0.86f, 0.97f, u)), 0.75f * Sm(m - 0.28f, m - 0.05f, a)) };
    }
    static Color Paint(Vector3 p, Skin s, float th, float seed)
    {
        float n = Noise(p * 95 + Vector3.One * seed), f = Noise(p * 310 + Vector3.One * seed), big = Noise(p * 34 + Vector3.One * seed);
        var dark = new Color(0.185f, 0.11f, 0.072f).Lerp(new Color(0.355f, 0.22f, 0.14f), 0.55f * n + 0.45f * big); if (f > 0.7f) dark = dark.Lerp(new Color(0.62f, 0.45f, 0.27f), (f - 0.7f) * 1.7f);
        dark = dark.Lerp(new Color(0.13f, 0.07f, 0.045f), 0.62f * Sm(0.5f, 0.8f, s.U) * Sm(1f, 0.86f, s.U)).Lerp(new Color(0.15f, 0.08f, 0.05f), 0.45f * Mathf.Exp(-th * th / 0.05f));   // darker under the next plate, and down the middle
        return new Color(0.5f, 0.38f, 0.26f).Lerp(new Color(0.63f, 0.5f, 0.36f), n).Lerp(dark, s.Plate).Lerp(new Color(0.58f, 0.46f, 0.32f), 0.68f * s.Edge);
    }
    static float Pit(Vector3 p) => 0.0005f * (Noise(p * 420) - 0.5f) + 0.0004f * (Noise(p * 150) - 0.5f);

    // ---- forearm: the elbow at the origin
    static (float rx, float ry) ForeR(float t) { float q = Mathf.Clamp(t / Fore, -0.3f, 1.1f), b = Mathf.Exp(-(q - 0.22f) * (q - 0.22f) / 0.09f); return (Mathf.Lerp(0.039f, 0.0275f, Sm(0, 1, q)) + 0.005f * b, Mathf.Lerp(0.0345f, 0.0225f, Sm(0, 1, q)) + 0.0045f * b); }
    static (Skin s, float th, float d) ForeAt(Vector3 p)
    {
        float t = -p.Z; var (rx, ry) = ForeR(t); float th = Mathf.Atan2(p.X / rx, p.Y / ry), k = new Vector2(p.X / rx, p.Y / ry).Length(); var s = Plates(t, th, 0.0375f, 0.0072f, 1.72f, 0.011f);
        float d = (k - 1) * Mathf.Min(rx, ry) - s.Off; return (s, th, d);
    }
    static float ForeSdf(Vector3 p) { float t = -p.Z, e = Mathf.Max(t - (Fore + 0.002f), -0.03f - t); return -AnnexSdf.SMin(-(ForeAt(p).d + Pit(p)), -e, 0.008f) * 0.8f; }

    // ---- the hand: the wrist at the origin
    static readonly float[] KnX = { 0.0285f, 0.0095f, -0.0095f, -0.0268f }, KnZ = { -0.079f, -0.084f, -0.0805f, -0.0725f };
    static (Skin s, float th, float d) HandAt(Vector3 p)
    {
        float t = -p.Z, q = Mathf.Clamp(t / 0.085f, -0.2f, 1.1f), rx = Mathf.Lerp(0.0285f, 0.041f, Sm(0, 0.85f, q)), ry = Mathf.Lerp(0.022f, 0.0165f, Sm(0, 1, q)), x = p.X / rx, y = (p.Y - 0.004f * (1 - x * x)) / ry;
        float k = Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 2.6f) + Mathf.Pow(Mathf.Abs(y), 2.6f), 1 / 2.6f), th = Mathf.Atan2(x, y); var s = Plates(t + 0.004f, th, 0.0265f, 0.0052f, 1.62f, 0.006f); return (s, th, (k - 1) * ry - s.Off);
    }
    static float HandSdf(Vector3 p)
    {
        float d = HandAt(p).d; d = -AnnexSdf.SMin(-d, -Mathf.Max(-p.Z - 0.08f + 3.2f * p.X * p.X, p.Z - 0.012f), 0.017f);
        d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, new Vector3(0.02f, -0.004f, -0.014f), new Vector3(0.034f, -0.006f, -0.034f), 0.0135f), 0.008f);   // the ball of the thumb
        for (int f = 0; f < 4; f++) d = AnnexSdf.SMin(d, AnnexSdf.Ellipsoid(p, new Vector3(KnX[f], 0.0045f, KnZ[f] + 0.003f), new Vector3(0.0108f, 0.0158f, 0.0145f)), 0.0035f);
        return (d + Pit(p)) * 0.8f;
    }
    static Color HandPaint(Vector3 p)
    {
        var (s, th, _) = HandAt(p); var c = Paint(p, s, th, 3); float kn = 0; for (int f = 0; f < 4; f++) kn = Mathf.Max(kn, 1 - Sm(0.008f, 0.0145f, p.DistanceTo(new Vector3(KnX[f], 0.013f, KnZ[f] + 0.004f))));
        return c.Lerp(new Color(0.58f, 0.41f, 0.25f), 0.6f * kn);
    }

    // ---- a finger's pieces: the joint at the origin
    static float SegR(float q, float r, bool tip) => tip ? r * Mathf.Sqrt(Mathf.Max(0.0001f, 1 - Mathf.Pow(Mathf.Clamp(q, 0, 1), 1.7f))) * (1 - 0.35f * Mathf.Clamp(q, 0, 1)) : r * (1 - 0.1f * q - 0.16f * Mathf.Sin(Mathf.Pi * Mathf.Clamp(q, 0, 1)));
    static (Skin s, float th, float d, float q) SegAt(Vector3 p, float len, float r, bool tip)
    {
        float q = -p.Z / len; if (tip) p.Y += 0.0075f * Mathf.Pow(Mathf.Clamp(q, 0, 1.1f), 2); float th = Mathf.Atan2(p.X, p.Y), a = Mathf.Abs(th), R = SegR(q, r, tip), saw = 1 - Mathf.Clamp((q - 0.06f) / 0.85f, 0, 1), m = 1.95f + 0.4f * (saw - 0.5f), on = (1 - Sm(m - 0.12f, m + 0.1f, a)) * Sm(-0.02f, 0.07f, q);
        float da = a / 0.4f, dq = (q - 0.24f) / 0.12f, off = on * (0.0021f * saw + (tip ? 0 : 0.0011f * Mathf.Exp(-da * da - dq * dq))) - 0.0006f;
        return (new Skin { Off = off, U = Mathf.Clamp(q, 0, 1) * 0.8f, Plate = on, Edge = on * Sm(0.24f, 0.08f, q) }, th, new Vector2(p.X, p.Y).Length() - R - off, q);
    }
    static float SegSdf(Vector3 p, float len, float r, bool tip)
    {
        float d = -AnnexSdf.SMin(-SegAt(p, len, r, tip).d, -Mathf.Max(p.Z + 0.0005f, -p.Z - (tip ? len : len - 0.003f)), 0.0035f);
        return (Mathf.Min(d, (p.Length() - r * 0.86f)) + 0.35f * Pit(p)) * 0.85f;   // (the joint's own dark ball)
    }
    static Color SegPaint(Vector3 p, float len, float r, bool tip, float seed)
    {
        var (s, th, d, q) = SegAt(p, len, r, tip); var c = Paint(p, s, th, seed); if (p.Length() < r * 0.9f && d > 0.0008f || q < 0.01f) return new Color(0.1f, 0.055f, 0.04f); return tip ? c.Lerp(new Color(0.05f, 0.03f, 0.025f), Sm(0.42f, 0.85f, q)) : c;
    }

    // ---- the sleeve, pushed up to the elbow
    static float SleeveSdf(Vector3 p)
    {
        float t = -p.Z, th = Mathf.Atan2(p.X, p.Y), r = new Vector2(p.X, p.Y * 1.1f).Length(), end = 0.052f + 0.005f * Mathf.Sin(th * 2 + 1) + 0.003f * Mathf.Sin(th * 5);
        float ph = t * 330 + 1.5f * Mathf.Sin(th * 2 + t * 30) + 0.8f * Mathf.Sin(th * 3 + 2), R = 0.0545f + 0.0019f * Mathf.Sin(ph) + 0.0028f * Mathf.Sin(ph * 0.45f + th * 2) + 0.004f * Sm(end - 0.017f, end - 0.009f, t);   // folds round it, and the hem
        float d = r - R - 0.0014f * Mathf.Sin(th * 9 + t * 60); return -AnnexSdf.SMin(-d, -Mathf.Max(t - end, -0.075f - t), 0.007f) * 0.7f;
    }
    static Color SleevePaint(Vector3 p) { float n = Noise(p * 60), w = Noise(p * new Vector3(900, 900, 260)); float t = -p.Z, th = Mathf.Atan2(p.X, p.Y), end = 0.052f + 0.005f * Mathf.Sin(th * 2 + 1) + 0.003f * Mathf.Sin(th * 5); var c = new Color(0.44f, 0.22f, 0.085f) * (0.68f + 0.34f * n + 0.16f * w); c.A = 1; return c.Lerp(new Color(0.2f, 0.09f, 0.03f), 0.7f * Mathf.Exp(-Mathf.Pow((t - end + 0.0165f) / 0.0012f, 2))); }

    public static List<Part> Compute()
    {
        var jobs = new List<(Part p, Func<AnnexSdf.Data> f)>(); void Add(string n, string par, Vector3 at, float yaw, float roll, Func<Vector3, float> sdf, Func<Vector3, Color> col, Aabb box, float cell, bool cloth = false) => jobs.Add((new Part { Name = n, Parent = par, At = at, Yaw = yaw, Roll = roll, Cloth = cloth }, () => AnnexSdf.Compute(sdf, col, box, cell)));
        Add("Fore", "", Vector3.Zero, 0, 0, ForeSdf, p => { var (s, th, _) = ForeAt(p); return Paint(p, s, th, 0); }, new Aabb(new Vector3(-0.066f, -0.058f, -0.275f), new Vector3(0.132f, 0.12f, 0.315f)), 0.0019f);
        Add("Sleeve", "Fore", Vector3.Zero, 0, 0, SleeveSdf, SleevePaint, new Aabb(new Vector3(-0.076f, -0.076f, -0.066f), new Vector3(0.152f, 0.152f, 0.145f)), 0.0027f, true);
        Add("Hand", "Fore", new Vector3(0, 0, -Fore), 0, 0, HandSdf, HandPaint, new Aabb(new Vector3(-0.055f, -0.034f, -0.1f), new Vector3(0.112f, 0.07f, 0.12f)), 0.0015f);
        for (int f = 0; f < 5; f++)
        {
            string par = "Hand"; float r = f == 4 ? 0.0112f : f == 3 ? 0.0086f : 0.0099f; var at = f == 4 ? new Vector3(0.038f, -0.007f, -0.038f) : new Vector3(KnX[f], 0.0015f, KnZ[f] - 0.004f);
            for (int k = 0; k < 3; k++)
            {
                float len = Len[f][k], rr = r * (1 - 0.1f * k); bool tip = k == 2; float seed = f * 7 + k * 3 + 11; string n = $"F{f}{k}";
                Add(n, par, at, k > 0 ? 0 : f == 4 ? -38 : new[] { -6f, -1.5f, 3.5f, 9f }[f], k == 0 && f == 4 ? -52 : 0, p => SegSdf(p, len, rr, tip), p => SegPaint(p, len, rr, tip, seed), new Aabb(new Vector3(-0.016f, -0.022f, -len - 0.004f), new Vector3(0.032f, 0.04f, len + 0.02f)), 0.00095f);
                par = n; at = new Vector3(0, 0, -len);
            }
        }
        foreach (var (p, f) in jobs) p.Mesh = f(); return jobs.Select(j => j.p).ToList();
    }

    // ---------------------------------------------------------------- how it is held

    /// <summary>Everything that moves: where the elbow is and how the arm is turned (camera space), the wrist, and how far each finger is bent.</summary>
    public struct Pose { public Vector3 At, Rot, Wrist; public float[] Bend; public float Spread; }
    public static readonly Vector3 RestAt = new(-0.34f, -0.37f, -0.18f), RestRot = new(27, -20, -20); public const float Scale = 1.3f;   // (drawn bigger than life, as view models are)
    static Vector3 L3(Vector3 a, Vector3 b, float k) => a.Lerp(b, k);
    /// <summary>t: seconds. reach 0..1: something to press or pick up is in front of it. look: seconds into looking it over (under 0: not).
    /// fidget: which small movement, and how far into it (0..1).</summary>
    public static Pose At(float t, float reach, float push, float look, int fidget, float ft)
    {
        float env = Mathf.Sin(Mathf.Pi * Mathf.Clamp(ft, 0, 1)); var b = new float[5]; for (int f = 0; f < 5; f++) b[f] = 0.36f + (f < 4 ? 0.09f * f : -0.1f) + 0.05f * Mathf.Sin(t * 1.1f + f * 0.7f); var p = new Pose { At = RestAt + new Vector3(0, 0.004f * Mathf.Sin(t * 1.6f), 0), Rot = RestRot + new Vector3(0.6f * Mathf.Sin(t * 1.6f + 0.6f), 0, 1.5f * Mathf.Sin(t * 0.5f)), Wrist = new Vector3(-1 + 2 * Mathf.Sin(t * 0.8f), 0, 0), Spread = 1 };
        switch (fidget)
        {
            case 1: for (int f = 0; f < 4; f++) b[f] += 0.55f * Mathf.Exp(-Mathf.Pow((ft - 0.2f - 0.17f * (3 - f)) / 0.12f, 2)); break;                       // a ripple, little finger first
            case 2: { float tap = env > 0.35f ? Mathf.Pow(Mathf.Max(0, Mathf.Sin(ft * 6 * Mathf.Pi)), 2) : 0; b[0] = Mathf.Lerp(b[0], 0.12f + 0.55f * tap, Sm(0, 0.4f, env)); p.Wrist.X += 5 * env; break; }   // one finger, tapping
            case 3: for (int f = 0; f < 5; f++) b[f] = Mathf.Lerp(b[f], f < 4 ? 1.55f : 1.1f, Sm(0, 0.7f, env)); p.Rot.Z -= 10 * env; break;                             // a slow fist
            case 4: for (int f = 0; f < 5; f++) b[f] = Mathf.Lerp(b[f], -0.05f, Sm(0, 0.6f, env)); p.Spread += 1.7f * env; p.Wrist.X += 14 * env; break;                  // every finger as far apart as it goes
        }
        if (reach > 0) { for (int f = 0; f < 5; f++) b[f] = Mathf.Lerp(b[f], f == 0 ? 0.1f : f == 4 ? 0.35f : 0.62f + 0.12f * f, reach * 0.85f); p.At += new Vector3(0.025f, 0.03f, -0.05f) * reach; p.Wrist.X += 8 * reach; }
        p.At += new Vector3(0.05f, 0.03f, -0.13f) * push; p.Rot.X += 3 * push;
        if (look >= 0)
        {
            // brought up in front of the face, turned over and back, the fingers tried one after another
            float k = Sm(0, 0.6f, look) * (1 - Sm(4.3f, 5f, look)), turn = Sm(1.0f, 1.8f, look) * (1 - Sm(2.7f, 3.4f, look));
            p.At = L3(p.At, new Vector3(-0.22f, -0.32f, -0.3f), k); p.Rot = L3(p.Rot, new Vector3(38, -14, 6 + 150 * turn), k); p.Wrist = L3(p.Wrist, new Vector3(-6 + 16 * turn, 0, 0), k); p.Spread += 0.8f * k;
            for (int f = 0; f < 5; f++) { float w = f * 0.13f, c = Mathf.Exp(-Mathf.Pow((look - 2.0f - w) / 0.16f, 2)) + 0.9f * Mathf.Exp(-Mathf.Pow((look - 3.75f) / 0.2f, 2)); b[f] = Mathf.Lerp(b[f], 0.22f + 1.1f * c, k); }
        }
        p.Bend = b; return p;
    }
    /// <summary>A part's own turn in a pose (degrees, on top of where it is fixed).</summary>
    public static Vector3 Turn(Part part, Pose p)
    {
        if (part.Name == "Hand") return p.Wrist; if (part.Name[0] != 'F' || part.Name == "Fore") return new Vector3(0, part.Yaw, part.Roll);
        int f = part.Name[1] - '0', k = part.Name[2] - '0'; float b = p.Bend[f]; return new Vector3(-b * (f == 4 ? new[] { 14f, 34f, 34f }[k] : new[] { 44f, 58f, 36f }[k]), part.Yaw * (f < 4 ? p.Spread : 1), part.Roll);
    }
}
