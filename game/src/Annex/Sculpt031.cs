using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-031, sculpted (user 2026-12-28: "model scp-031 more"): the pods, the one that has kept a face, the sample in its tank, and what a
/// pod looks like while it has you: a woman you know, in a cardigan and a long dress, holding out her arms. She has no feet, and there is a
/// cord in her back. Meshed on worker threads (Preload) while the map is generated; every pod shares the meshes.
/// </summary>
public static class Sculpt031
{
    static readonly Dictionary<string, Task<AnnexSdf.Data>> _jobs = new();
    static readonly Dictionary<string, ArrayMesh> _made = new();
    static readonly string[] Names = { "body", "head", "hair", "handR", "handL", "pod0", "pod1", "pod2", "podface", "sample" };

    static float E(Vector3 p, float x, float y, float z, float a, float b, float c) => AnnexSdf.Ellipsoid(p, new Vector3(x, y, z), new Vector3(a, b, c));
    static float Cap(Vector3 p, Vector3 a, Vector3 b, float r) => AnnexSdf.Capsule(p, a, b, r);
    static float U(float a, float b, float k) => AnnexSdf.SMin(a, b, k);
    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static Aabb Bx(float x, float y, float z, float w, float h, float d) => new(V(x, y, z), V(w, h, d));
    static Color Mix(Color a, Color b, float t) => a.Lerp(b, Mathf.Clamp(t, 0, 1));

    public static void Preload() { lock (_jobs) foreach (var n in Names) Job(n); }
    static Task<AnnexSdf.Data> Job(string n)
    {
        lock (_jobs) return _jobs.TryGetValue(n, out var t) ? t : _jobs[n] = Task.Run(() => n switch
        {
            "body" => AnnexSdf.Compute(Body, BodyPaint, Bx(-0.36f, 0.1f, -0.42f, 0.72f, 1.32f, 0.74f), 0.0048f),
            "head" => AnnexSdf.Compute(Face, FacePaint, Bx(-0.1f, -0.03f, -0.125f, 0.2f, 0.38f, 0.26f), 0.0021f),
            "hair" => AnnexSdf.Compute(Hair, HairPaint, Bx(-0.14f, -0.14f, -0.12f, 0.28f, 0.52f, 0.3f), 0.0032f),
            "handR" => AnnexSdf.Compute(p => Hand(p, 1), HandPaint, Bx(-0.07f, -0.05f, -0.19f, 0.14f, 0.1f, 0.24f), 0.0021f),
            "handL" => AnnexSdf.Compute(p => Hand(p, -1), HandPaint, Bx(-0.07f, -0.05f, -0.19f, 0.14f, 0.1f, 0.24f), 0.0021f),
            "podface" => AnnexSdf.Compute(PodFace, p => PodPaint(p, 1, PodFace), Bx(-0.32f, -0.62f, -0.34f, 0.64f, 1.08f, 0.64f), 0.0038f),
            "sample" => AnnexSdf.Compute(Sample, SamplePaint, Bx(-0.48f, 0f, -0.48f, 0.96f, 1.34f, 0.96f), 0.0075f),
            _ => AnnexSdf.Compute(p => Pod(p, n[3] - '0'), p => PodPaint(p, n[3] - '0', q => Pod(q, n[3] - '0')), Bx(-0.32f, -0.62f, -0.32f, 0.64f, 1.08f, 0.64f), 0.0046f),
        });
    }
    public static ArrayMesh Mesh(string n)
    {
        if (_made.TryGetValue(n, out var m) && GodotObject.IsInstanceValid(m)) return m;
        _made[n] = m = n.Contains(' ') ? Strand(n) : AnnexSdf.Build(Job(n).Result); NetAssets.Tag(m, "s031:" + n);   // (a joined player gets the name, and has the mesh)
        return m;
    }

    static void Put(Node3D r, string n, Material m) => r.AddChild(new MeshInstance3D { Mesh = Mesh(n), MaterialOverride = m });
    static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>The tubes that go with a pod, each made from its name alone ("cord 2.97", "thread 3", "root 1.05 2 7"), so that a joined player is sent the name.</summary>
    static ArrayMesh Strand(string n)
    {
        var w = n.Split(' '); float N(int i) => float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture); var tmp = new Node3D(); int i = (int)N(1); MeshInstance3D t;
        if (w[0] == "cord") { float top = N(1); t = AnnexMesh.Tube(tmp, new[] { V(0, 1.12f, 0.085f), V(0.01f, 1.2f, 0.17f), V(-0.02f, 1.5f, 0.2f), V(0.02f, Mathf.Lerp(1.5f, top, 0.6f), 0.13f), V(0, top, 0) }, t => 0.026f + 0.012f * t + 0.004f * Mathf.Sin(t * 40), FleshMat, 40, 12, true); }
        else if (w[0] == "thread") { float a = i * 2.4f, q = 0.05f + 0.016f * i; var f = V(Mathf.Cos(a) * q, 0.42f, Mathf.Sin(a) * q); t = AnnexMesh.Tube(tmp, new[] { f, f + V(0.02f * Mathf.Sin(a * 3), -0.2f, 0.015f), f + V(-0.015f, -0.3f - 0.012f * (i % 4), 0.02f * Mathf.Cos(a * 5)) }, t => 0.009f * (1 - t * 0.85f), FleshMat, 12, 7, true); }
        else if (w[0] == "slime") { int seed = (int)N(2); float a = i * 1.7f + seed, len = 0.07f + 0.06f * ((i * 3 + seed) % 4); var f = V(Mathf.Cos(a) * 0.022f, -0.41f, Mathf.Sin(a) * 0.022f); t = AnnexMesh.Tube(tmp, new[] { f, f + V(0.004f, -len * 0.6f, 0), f + V(0, -len, 0.003f) }, t => t < 0.8f ? 0.0035f * (1 - t) + 0.0012f : 0.0034f, Slime, 10, 7, true); }
        else
        {
            float up = N(3); int seed = (int)N(2); float a = i * Mathf.Tau / 8 + 0.4f * Mathf.Sin(seed + i * 5), len = 0.24f + 0.2f * (((i * 5 + seed) % 4 + 4) % 4) / 3f; var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); var side = V(-d.Z, 0, d.X) * (0.06f * Mathf.Sin(i * 3 + seed));
            t = AnnexMesh.Tube(tmp, new[] { V(0, Mathf.Min(0.36f, up - 0.09f), 0), V(0, up - 0.05f, 0) + d * 0.06f, V(0, up - 0.018f, 0) + d * len * 0.55f + side, V(0, up - 0.006f, 0) + d * len }, t => 0.024f * (1 - t * 0.86f), FleshMat, 20, 9, true);
        }
        var m = (ArrayMesh)t.Mesh; tmp.Free(); return m;
    }

    // ---------------------------------------------------------------- her

    // the arms: shoulder, elbow, wrist (x: her right is -x, as she faces -z)
    static readonly Vector3[] ArmR = { V(-0.148f, 1.243f, 0.012f), V(-0.235f, 1.045f, -0.1f), V(-0.165f, 1.075f, -0.335f) }, ArmL = { V(0.148f, 1.243f, 0.012f), V(0.25f, 1.05f, -0.07f), V(0.215f, 1.0f, -0.305f) };

    static float Torso(Vector3 p)
    {
        var q = p with { X = Mathf.Abs(p.X) };
        float d = E(p, 0, 1.165f, 0.004f, 0.138f, 0.16f, 0.092f); d = U(d, E(p, 0, 1.0f, 0.004f, 0.112f, 0.15f, 0.082f), 0.06f); d = U(d, E(q, 0.055f, 1.155f, -0.05f, 0.062f, 0.068f, 0.05f), 0.045f);
        d = U(d, Cap(q, V(0, 1.288f, 0.016f), V(0.138f, 1.248f, 0.012f), 0.036f), 0.05f); d = U(d, E(p, 0, 0.87f, 0.006f, 0.148f, 0.14f, 0.108f), 0.07f);
        return d;
    }
    static float Skirt(Vector3 p)
    {
        float a = Mathf.Atan2(p.X, p.Z), t = Mathf.Clamp((0.98f - p.Y) / 0.82f, 0, 1); float r = Mathf.Sqrt(p.X * p.X + p.Z * p.Z * 1.3f);
        float R = 0.108f + 0.05f * Mathf.Sin(Mathf.Min(t * 2.2f, 1.57f)) + 0.115f * t * t;                                   // hips, then the fall of it
        R += t * (0.017f * Mathf.Sin(a * 9 + 1.6f * Mathf.Sin(t * 3 + a)) + 0.007f * Mathf.Sin(a * 17 + 2 + t * 2));               // folds, deeper as they fall
        float d = (r - R) * 0.8f; return Mathf.Max(d, Mathf.Max(p.Y - 1.02f, 0.155f - p.Y + 0.012f * Mathf.Sin(a * 9 + 1)));
    }
    static float Neck(Vector3 p) => U(Cap(p, V(0, 1.27f, 0.016f), V(0, 1.41f, 0.008f), 0.0415f), E(p, 0, 1.262f, -0.03f, 0.075f, 0.05f, 0.05f), 0.03f);
    static float Dress(Vector3 p)
    {
        float d = U(Torso(p) - 0.006f, Skirt(p), 0.03f); d = Mathf.Max(d, -(E(p, 0, 1.315f, -0.06f, 0.074f, 0.082f, 0.09f))); d = Mathf.Max(d, -E(p, 0, 1.36f, 0.02f, 0.13f, 0.105f, 0.11f));   // a round neck
        d += 0.0025f * Mathf.Sin(p.Y * 60 + p.X * 34) * Mathf.Clamp(1 - Mathf.Abs(p.Y - 0.99f) * 9, 0, 1);                      // gathered at the waist
        return d;
    }
    static float Sleeve(Vector3 p, Vector3[] a)
    {
        float wr = 0.0022f * Mathf.Sin((p - a[1]).Length() * 150 + p.X * 40) * Mathf.Clamp(1 - (p - a[1]).Length() * 8, 0, 1);
        float d = U(Cap(p, a[0], a[1], 0.045f), Cap(p, a[1], a[2].Lerp(a[1], 0.08f), 0.041f), 0.03f) + wr; var cuff = a[2].Lerp(a[1], 0.09f); d = U(d, Cap(p, cuff, a[2].Lerp(a[1], 0.2f), 0.0425f), 0.006f);
        var ax = (a[2] - a[1]).Normalized(); return Mathf.Max(d, (p - a[2].Lerp(a[1], 0.03f)).Dot(ax));
    }
    static float Cardigan(Vector3 p)
    {
        float a = Mathf.Atan2(p.X, p.Z), low = Mathf.Clamp((1.0f - p.Y) * 3.2f, 0, 1);
        float body = U(Torso(p) - 0.016f - low * (0.016f + 0.007f * Mathf.Sin(a * 6 + 1)), E(p, 0, 0.84f, 0.012f, 0.185f, 0.2f, 0.142f), 0.05f);
        float open = 0.052f + 0.045f * low + 0.012f * Mathf.Sin(p.Y * 11) - Mathf.Clamp((p.Y - 1.2f) * 0.3f, 0, 0.02f);        // hanging open down the front
        if (p.Z < 0.02f) body = Mathf.Max(body, open - Mathf.Abs(p.X)); body = Mathf.Max(body, 0.735f - p.Y); body = Mathf.Max(body, p.Y - 1.318f); body = Mathf.Max(body, -(E(p, 0, 1.335f, -0.02f, 0.07f, 0.06f, 0.085f)));
        return U(body, Mathf.Min(Sleeve(p, ArmR), Sleeve(p, ArmL)), 0.028f);
    }
    static float Wrists(Vector3 p) => Mathf.Min(Cap(p, ArmR[1], ArmR[2], 0.0235f), Cap(p, ArmL[1], ArmL[2], 0.0235f));
    static float Body(Vector3 p) => Mathf.Min(Mathf.Min(Dress(p), Cardigan(p)), Mathf.Min(Neck(p), Wrists(p)));

    static readonly Color Skin = new(0.83f, 0.63f, 0.53f), Blue = new(0.36f, 0.45f, 0.58f), Wool = new(0.68f, 0.62f, 0.54f), Brown = new(0.27f, 0.17f, 0.11f);
    static float Hash(float a, float b) { float s = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.547f; return s - Mathf.Floor(s); }
    static Color BodyPaint(Vector3 p)
    {
        float dr = Dress(p), ca = Cardigan(p), sk = Mathf.Min(Neck(p), Wrists(p)); var n = p.Normalized(); float a = Mathf.Atan2(p.X, p.Z);
        if (sk < dr && sk < ca) return Mix(Skin, new Color(0.7f, 0.45f, 0.38f), 0.25f * Mathf.Clamp(1.33f - p.Y, 0, 1));
        if (ca < dr)
        {
            float rib = 0.5f + 0.5f * Mathf.Sin((p.X - p.Z) * 420), edge = Mathf.Abs(Mathf.Abs(p.X) - 0.06f) < 0.014f && p.Z < 0 || p.Y < 0.765f ? 0.82f : 1;
            float cav = Mathf.Clamp((Body(p * 1f + Grad(Body, p) * 0.018f) - 0.012f) * 40, -0.4f, 0.1f); var c = Wool * (0.94f + 0.06f * rib) * edge * (1 + cav); c.A = 1; return c;
        }
        // small cream flowers on faded blue
        float u = a * 0.19f, v = p.Y, su = 0.052f; float iu = Mathf.Floor(u / su), iv = Mathf.Floor(v / su); var ctr = new Vector2((iu + 0.3f + 0.4f * Hash(iu, iv)) * su, (iv + 0.3f + 0.4f * Hash(iv, iu)) * su); var dl = new Vector2(u, v) - ctr;
        float pet = 0.0085f + 0.0028f * Mathf.Cos(Mathf.Atan2(dl.X, dl.Y) * 5); float L = dl.Length(); var b = L < 0.0035f ? new Color(0.72f, 0.55f, 0.2f) : L < pet ? new Color(0.82f, 0.78f, 0.7f) : Blue;
        float f = 0.017f * Mathf.Sin(a * 9 + 1.6f * Mathf.Sin(Mathf.Clamp((0.98f - p.Y) / 0.82f, 0, 1) * 3 + a)) / 0.017f; b *= 0.86f + 0.14f * f * Mathf.Clamp((0.98f - p.Y) * 2, 0, 1); b.A = 1; return b;
    }
    static Vector3 Grad(Func<Vector3, float> f, Vector3 p) { const float h = 0.003f; var g = V(f(p + V(h, 0, 0)) - f(p - V(h, 0, 0)), f(p + V(0, h, 0)) - f(p - V(0, h, 0)), f(p + V(0, 0, h)) - f(p - V(0, 0, h))); return g.LengthSquared() < 1e-12f ? Vector3.Up : g.Normalized(); }

    /// <summary>SCP-146's face, younger and glad to see you: the corners of the mouth up, the cheeks fuller, the neck to go into a collar.</summary>
    static float Face(Vector3 q)
    {
        float w = Mathf.Exp(-Mathf.Pow((q.Y - 0.149f) / 0.017f, 2)) * (q.Z < -0.04f ? 1 : 0); float thin = 1 + 0.19f * Mathf.Clamp((0.125f - q.Y) * 14, 0, 1); var p = V(q.X * thin, q.Y - w * 6.5f * q.X * q.X, 0.012f + (q.Z - 0.012f) * thin);
        float d = AnnexModels18.FaceSdf(p); var m = q with { X = Mathf.Abs(q.X) }; d = U(d, E(m, 0.037f, 0.168f, -0.058f, 0.016f, 0.017f, 0.018f), 0.022f);
        return Mathf.Max(d, 0.042f - q.Y);   // (what is under it is the body's)
    }
    static Color FacePaint(Vector3 p)
    {
        float x = Mathf.Abs(p.X); var c = Skin; float cav = Mathf.Clamp((Face(p + Grad(Face, p) * 0.006f) - 0.0048f) * -160, 0, 1); c = Mix(c, new Color(0.62f, 0.38f, 0.31f), cav * 0.7f);
        c = Mix(c, new Color(0.84f, 0.5f, 0.43f), 0.55f * Mathf.Exp(-(new Vector2(x - 0.04f, p.Y - 0.172f).LengthSquared()) / 0.00035f)); c = Mix(c, new Color(0.8f, 0.5f, 0.42f), 0.35f * Mathf.Exp(-(new Vector2(x, p.Y - 0.175f).LengthSquared()) / 0.00008f));
        float my = 0.1497f + 6.5f * x * x; if (p.Z < -0.07f && x < 0.0245f) { float half = 0.0074f * Mathf.Sqrt(Mathf.Max(0, 1 - x * x / 0.0006f)); float k = Mathf.Abs(p.Y - my + 0.0008f); c = Mix(c, new Color(0.68f, 0.36f, 0.33f), Mathf.Clamp((half - k) * 400, 0, 0.75f)); if (k < 0.0013f) c = Mix(c, new Color(0.3f, 0.1f, 0.1f), 0.8f); }
        float by = 0.2285f + 0.006f * Mathf.Sin(Mathf.Clamp((x - 0.012f) / 0.038f, 0, 1) * 2.4f); if (p.Z < -0.05f && x is > 0.012f and < 0.053f) c = Mix(c, Brown, Mathf.Clamp((0.0027f - Mathf.Abs(p.Y - by)) * 420, 0, 0.6f));
        if (p.Z < -0.07f) { float ly = x < 0.0345f ? Mathf.Lerp(0.2085f, 0.2155f, Mathf.Clamp((x - 0.0195f) / 0.015f, 0, 1)) : Mathf.Lerp(0.2155f, 0.206f, Mathf.Clamp((x - 0.0345f) / 0.016f, 0, 1)); if (x is > 0.019f and < 0.052f) c = Mix(c, new Color(0.16f, 0.09f, 0.07f), Mathf.Clamp((0.0021f - Mathf.Abs(p.Y - ly + 0.0016f)) * 700, 0, 0.8f)); }
        return c;
    }
    /// <summary>Loose, to below the shoulders, parted, tucked behind one ear.</summary>
    static float Hair(Vector3 q)
    {
        float a = Mathf.Atan2(q.X, q.Z); var p = q with { X = Mathf.Abs(q.X) }; float w = 0.0036f * Mathf.Sin(a * 24 + 5 * Mathf.Sin(q.Y * 21)) + 0.0018f * Mathf.Sin(a * 51 + q.Y * 60);
        float d = E(p, 0, 0.252f, 0.016f, 0.0875f, 0.1f, 0.103f); float line = -0.0465f - (q.Y - 0.25f) * 0.58f + 0.3f * p.X; w *= Mathf.Clamp((q.Z - line - 0.004f) * 30, 0, 1); d = AnnexSdf.Carve(d, q.Z - line, 0.012f);
        d = U(d, E(p, 0, 0.13f, 0.066f, 0.088f, 0.15f, 0.05f), 0.04f); d = U(d, E(p, 0.045f, 0.0f, 0.082f, 0.062f, 0.1f, 0.036f), 0.05f);
        d = U(d, E(p, 0.077f, 0.196f, 0.016f, 0.0135f, 0.05f, 0.03f), 0.014f);   // over the ears
        d = U(d, Cap(q, V(0.074f, 0.25f, -0.012f), V(0.088f, 0.12f, 0.0f), 0.0155f), 0.02f); d = U(d, Cap(q, V(0.088f, 0.12f, 0.0f), V(0.082f, -0.04f, -0.06f), 0.017f), 0.02f); d = U(d, Cap(q, V(0.082f, -0.04f, -0.06f), V(0.074f, -0.1f, -0.066f), 0.009f), 0.02f);
        d = U(d, Cap(q, V(-0.079f, 0.235f, 0.012f), V(-0.086f, 0.1f, 0.05f), 0.0165f), 0.02f);
        return d + w;
    }
    static Color HairPaint(Vector3 q) { float a = Mathf.Atan2(q.X, q.Z), s = 0.5f + 0.5f * Mathf.Sin(a * 24 + 5 * Mathf.Sin(q.Y * 21)), f = 0.5f + 0.5f * Mathf.Sin(a * 130 + 9 * Mathf.Sin(q.Y * 17)); return Mix(Brown * 0.75f, new Color(0.47f, 0.31f, 0.19f), 0.15f + 0.4f * (1 - s) + 0.3f * f * f) with { A = 1 }; }

    /// <summary>An open hand, palm up, wrist at the origin, fingers to -z and a little curled. s: 1 her right, -1 her left.</summary>
    static float Hand(Vector3 q, int s)
    {
        var p = q with { X = q.X * s }; float d = Cap(p, V(0, 0, 0.045f), V(0, 0, 0), 0.0232f); d = U(d, E(p, 0, 0, -0.05f, 0.037f, 0.0145f, 0.047f), 0.022f); d = AnnexSdf.Carve(d, E(p, 0.002f, 0.024f, -0.052f, 0.022f, 0.0145f, 0.03f), 0.012f);
        for (int i = 0; i < 4; i++)
        {
            float x = -0.0275f + i * 0.0185f, len = i switch { 0 => 0.036f, 1 => 0.042f, 2 => 0.039f, _ => 0.03f }; var a = V(x, 0, -0.09f + Mathf.Abs(i - 1.3f) * 0.004f); var b = a + V((i - 1.5f) * 0.0035f, 0.003f + i * 0.001f, -len); var c = b + V((i - 1.5f) * 0.0015f, 0.0125f + i * 0.0015f, -len * 0.72f);
            d = U(d, U(Cap(p, a, b, 0.0083f - i * 0.0003f), Cap(p, b, c, 0.0071f - i * 0.0003f), 0.004f), 0.008f);
        }
        d = U(d, Cap(p, V(-0.026f, 0.002f, -0.025f), V(-0.051f, 0.009f, -0.056f), 0.0112f), 0.014f); return U(d, Cap(p, V(-0.051f, 0.009f, -0.056f), V(-0.059f, 0.018f, -0.085f), 0.0083f), 0.006f);
    }
    static Color HandPaint(Vector3 p) => Mix(Skin, new Color(0.82f, 0.5f, 0.43f), 0.15f + 0.4f * Mathf.Clamp((-p.Z - 0.12f) * 14, 0, 1));

    static ShaderMaterial? _her;
    /// <summary>Lit from inside, a little; going to nothing at the hem.</summary>
    static ShaderMaterial Her => _her ??= new ShaderMaterial { Shader = new Shader { Code = @"shader_type spatial; render_mode specular_disabled;
uniform float hem = 0.0; varying float vy;
void vertex(){ vy = VERTEX.y; }
void fragment(){
  vec3 c = pow(COLOR.rgb, vec3(2.2)); float n = fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715))));
  if (hem > 0.0 && n > smoothstep(0.16, 0.46, vy)) discard;
  float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.6);
  ALBEDO = c; ROUGHNESS = 1.0; EMISSION = c * vec3(1.0, 0.86, 0.72) * 0.16 + c * vec3(1.0, 0.75, 0.55) * rim * 0.22;
}" } };
    static ShaderMaterial? _hemMat;
    static ShaderMaterial HemMat { get { if (_hemMat == null) { _hemMat = (ShaderMaterial)Her.Duplicate(); _hemMat.SetShaderParameter(Sn.Of("hem"), 1f); } return _hemMat; } }

    /// <summary>Her, standing (feet, if she had any, at y 0), facing -z; the cord goes from her back up to 'top'.</summary>
    public static void Woman(Node3D r, float top)
    {
        void Part(string n, Node3D to, Material m, Vector3 at = default) { var mi = new MeshInstance3D { Name = n, Mesh = Mesh(n), MaterialOverride = m, Position = at }; to.AddChild(mi); }
        Part("body", r, HemMat); var h = new Node3D { Name = "HeadJoint", Position = V(0, 1.325f, -0.006f), RotationDegrees = V(-5, 0, 7) }; r.AddChild(h); Part("head", h, Her); Part("hair", h, Her);
        var white = Eye(new Color(0.86f, 0.83f, 0.8f)); var iris = Eye(new Color(0.24f, 0.33f, 0.3f)); var pupil = Eye(new Color(0.02f, 0.02f, 0.02f)); var glint = Eye(new Color(1, 1, 1));
        foreach (int s in new[] { -1, 1 })
        {
            var e = AnnexModels18.EyeAt; AnnexMesh.Ball(h, V(s * e.X, e.Y - 0.0004f, -0.0772f), 0.0128f, white, V(1.12f, 0.8f, 1.02f)); foreach (var (rad, z, m) in new[] { (0.0052f, -0.0899f, iris), (0.0024f, -0.0904f, pupil) }) AnnexMesh.Cyl(h, V(s * (e.X - 0.0006f), e.Y, z), rad, 0.0006f, m, V(90, 0, 0), 20);
            AnnexMesh.Ball(h, V(s * (e.X - 0.0006f) + 0.0016f, e.Y + 0.0018f, -0.0908f), 0.0007f, glint);
        }
        foreach (var (n, a, roll) in new[] { ("handR", ArmR, -12f), ("handL", ArmL, 14f) })
        {
            var w = new Node3D { Position = a[2] }; r.AddChild(w); var ax = (a[2] - a[1]).Normalized(); w.Basis = Basis.LookingAt(ax, Vector3.Up) * new Basis(Vector3.Back, Mathf.DegToRad(roll)); Part(n, w, Her);
        }
        // buttons down the one edge, and a locket
        for (int i = 0; i < 5; i++) { float y = 0.8f + i * 0.085f; float z = -0.05f; for (int k = 0; k < 60 && Cardigan(V(0.075f, y, z)) < 0; k++) z -= 0.004f; AnnexMesh.Ball(r, V(0.075f, y, z), 0.0075f, Eye(new Color(0.35f, 0.24f, 0.16f)), V(1, 1, 0.5f)); }
        var gold = Eye(new Color(0.62f, 0.46f, 0.18f)); float lz = -0.04f; for (int k = 0; k < 60 && Body(V(0, 1.205f, lz)) < 0; k++) lz -= 0.003f; AnnexMesh.Ball(r, V(0, 1.205f, lz - 0.002f), 0.009f, gold, V(0.85f, 1, 0.4f));
        // what she is the end of: a cord into her back from the vent, and the threads that hang where her feet would be
        Put(r, "cord " + F(top), FleshMat); for (int i = 0; i < 9; i++) Put(r, "thread " + i, FleshMat);
    }
    static StandardMaterial3D Eye(Color c) => new() { AlbedoColor = c, Roughness = 0.9f, MetallicSpecular = 0.2f, EmissionEnabled = true, Emission = c * 0.2f };

    // ---------------------------------------------------------------- the growth

    /// <summary>Veins: branching ridges that wander round the sac. 1 on a vein, 0 away from one.</summary>
    static float Vein(Vector3 p, float seed)
    {
        float a = Mathf.Atan2(p.X, p.Z), y = p.Y * 7; float w = a * 2 + 0.9f * Mathf.Sin(y * 1.3f + seed) + 0.45f * Mathf.Sin(y * 3.1f + a * 2 + seed * 2); float big = 1 - Mathf.Abs(Mathf.Sin(w + seed));
        float w2 = a * 5 + 1.4f * Mathf.Sin(y * 2.3f + seed * 3) + 0.7f * Mathf.Sin(y * 5 + a * 3); float small = 1 - Mathf.Abs(Mathf.Sin(w2 + y * 0.8f)); return Mathf.Max(Mathf.Pow(big, 9), 0.55f * Mathf.Pow(small, 12));
    }
    static float Sac(Vector3 p, float seed)
    {
        float a = Mathf.Atan2(p.X, p.Z); var q = p + V(0.018f * Mathf.Sin(p.Y * 6 + seed), 0, 0.016f * Mathf.Cos(p.Y * 5 + seed * 2));
        float d = E(q, 0, -0.05f, 0, 0.205f, 0.25f, 0.195f); d = U(d, E(q, 0.05f * Mathf.Sin(seed * 5), 0.09f, 0.03f * Mathf.Cos(seed * 3), 0.135f, 0.16f, 0.13f), 0.09f); d = U(d, E(q, 0.07f * Mathf.Cos(seed * 4), -0.15f, 0.06f * Mathf.Sin(seed * 4), 0.13f, 0.13f, 0.13f), 0.06f);
        d = U(d, Cap(q, V(0, 0.16f, 0), V(0.01f, 0.42f, 0), 0.042f), 0.09f); d = U(d, E(q, 0, -0.32f, 0, 0.082f, 0.12f, 0.08f), 0.07f);                            // the stalk, the tip
        float up = Mathf.Clamp((p.Y - 0.08f) * 5, 0, 1), dn = Mathf.Clamp((-0.2f - p.Y) * 6, 0, 1); d += (0.011f * up + 0.006f * dn) * Mathf.Sin(a * 8 + 2.2f * Mathf.Sin(p.Y * 7 + seed));   // pleats toward both ends
        d += 0.006f * Mathf.Sin(p.X * 23 + seed) * Mathf.Sin(p.Y * 19) * Mathf.Sin(p.Z * 21 + seed);
        // the tip is five lips, not quite shut
        float slit = Mathf.Abs(Mathf.Sin(a * 2.5f + seed)); if (p.Y < -0.24f) d = AnnexSdf.Carve(d, slit * Mathf.Sqrt(p.X * p.X + p.Z * p.Z) * 0.4f - 0.0055f * Mathf.Clamp((-0.24f - p.Y) * 9, 0, 1), 0.012f);
        return d;
    }
    static float Pod(Vector3 p, int k) { float s = k * 1.9f + 0.6f; return Sac(p, s) - 0.0065f * Vein(p, s); }

    /// <summary>One that has taken somebody: the face against the skin from inside, mouth open, and a hand beside it.</summary>
    static float PodFace(Vector3 p)
    {
        float near = Mathf.Clamp(1.5f - new Vector2(p.X + 0.012f, p.Y + 0.04f).Length() * 7, 0, 1) * (p.Z < 0 ? 1 : 0); float d = Sac(p, 2.5f) - 0.005f * Vein(p, 2.5f) * (1 - near); if (p.Z > 0.02f) return d; d += near * 0.03f;
        var f = p - V(-0.012f, -0.225f, -0.142f); var c = Mathf.Cos(0.14f); var s = Mathf.Sin(0.14f); f = V(f.X * c - (f.Y - 0.19f) * s, f.X * s + (f.Y - 0.19f) * c + 0.19f, f.Z); var m = f with { Y = f.Y < 0.15f ? Mathf.Min(0.15f, f.Y + 0.026f) : f.Y };   // (the jaw dropped)
        float face = Mathf.Max(AnnexModels18.FaceSdf(m), 0.075f - f.Y) - 0.0035f; face = AnnexSdf.Carve(face, E(f, 0, 0.137f, -0.098f, 0.017f, 0.021f, 0.03f), 0.007f); d = U(d, face, 0.016f);
        var h = p - V(0.115f, -0.245f, -0.16f); var hq = new Basis(Vector3.Up, 0.62f) * h; hq = V(hq.X, -hq.Z, -hq.Y); return U(d, Hand(hq, -1) - 0.003f, 0.02f);
    }
    static Color PodPaint(Vector3 p, int k, Func<Vector3, float> f)
    {
        bool kept = f == PodFace; float s = k * 1.9f + 0.6f, v = Vein(p, s); if (kept && p.Z < 0) v *= 1 - Mathf.Clamp(1.5f - new Vector2(p.X + 0.012f, p.Y + 0.04f).Length() * 7, 0, 1) * 0.75f; float a = Mathf.Atan2(p.X, p.Z); var c = Mix(new Color(0.8f, 0.47f, 0.43f), new Color(0.87f, 0.62f, 0.54f), 0.5f + 0.5f * Mathf.Sin(p.X * 17 + s) * Mathf.Sin(p.Y * 13 + p.Z * 15));
        if (kept && p.Z < 0) c = Mix(c, new Color(0.88f, 0.68f, 0.6f), Mathf.Clamp(1.3f - new Vector2(p.X + 0.012f, p.Y + 0.04f).Length() * 9, 0, 0.8f));
        c = Mix(c, new Color(0.5f, 0.27f, 0.22f), Mathf.Clamp((p.Y - 0.08f) * 3.2f, 0, 0.85f)); c = Mix(c, new Color(0.55f, 0.13f, 0.14f), Mathf.Clamp((-0.2f - p.Y) * 4.5f, 0, 0.8f)); c = Mix(c, new Color(0.42f, 0.1f, 0.17f), v * 0.75f);
        float cav = Mathf.Clamp((f(p + Grad(f, p) * 0.011f) - 0.0085f) * (kept ? -170 : -110), 0, 1); return Mix(c, new Color(0.26f, 0.04f, 0.06f), cav * 0.85f);
    }

    static Vector3[][]? _arms;
    /// <summary>The sample: origin on the tank's base, the glass at 0.468 all round it.</summary>
    static float Sample(Vector3 p)
    {
        var arms = _arms ??= Arms(); float r = Mathf.Sqrt(p.X * p.X + p.Z * p.Z);
        float d = E(p, 0, 0.13f, 0, 0.36f, 0.16f, 0.35f); d = U(d, E(p, 0.1f, 0.3f, 0.05f, 0.18f, 0.17f, 0.17f), 0.07f); d = U(d, E(p, -0.13f, 0.25f, -0.09f, 0.15f, 0.13f, 0.14f), 0.06f); d = U(d, E(p, 0.02f, 0.24f, -0.2f, 0.12f, 0.1f, 0.11f), 0.05f);
        foreach (var a in arms) for (int i = 0; i + 1 < a.Length; i++) d = U(d, Cap(p, a[i], a[i + 1], Mathf.Lerp(0.05f, 0.017f, (float)i / (a.Length - 1))), 0.022f);
        d += 0.007f * Mathf.Sin(p.X * 31 + 2 * Mathf.Sin(p.Y * 17)) * Mathf.Sin(p.Z * 29 + p.Y * 21); d -= 0.007f * Vein(p - V(0, 0.2f, 0), 1.3f) * Mathf.Clamp(1.6f - p.Y * 2.6f, 0.1f, 1);
        return Mathf.Max(d, Mathf.Max(r - 0.466f, -p.Y + 0.004f));   // flat where it's against the glass
    }
    static Vector3[][] Arms()
    {
        var l = new List<Vector3[]>(); for (int k = 0; k < 6; k++) { float a0 = k * 1.05f + 0.3f, top = 0.62f + 0.13f * (k * 3 % 5); var pts = new Vector3[15]; for (int i = 0; i < 15; i++) { float t = i / 14f, a = a0 + (k % 2 == 0 ? 1 : -1) * t * 1.5f + 0.16f * Mathf.Sin(t * 6 + k), r = Mathf.Min(0.455f, 0.14f + 0.62f * t); pts[i] = V(Mathf.Cos(a) * r, 0.22f + (top - 0.22f) * t + 0.03f * Mathf.Sin(t * 7 + k), Mathf.Sin(a) * r); } l.Add(pts); }
        l.Add(new[] { V(0.08f, 0.35f, 0.04f), V(0.02f, 0.55f, 0.03f), V(0.07f, 0.75f, -0.02f), V(0.02f, 0.95f, 0.03f), V(0.05f, 1.15f, 0f), V(0.02f, 1.32f, 0f) }); return l.ToArray();   // the one that found the lid
    }
    static Color SamplePaint(Vector3 p)
    {
        float r = Mathf.Sqrt(p.X * p.X + p.Z * p.Z), v = Vein(p - V(0, 0.2f, 0), 1.3f); var c = Mix(new Color(0.74f, 0.37f, 0.35f), new Color(0.85f, 0.56f, 0.49f), 0.5f + 0.5f * Mathf.Sin(p.X * 19) * Mathf.Sin(p.Y * 16 + p.Z * 12)); c = Mix(c, new Color(0.42f, 0.09f, 0.14f), v * 0.7f);
        if (r > 0.462f) c = Mix(c, new Color(0.92f, 0.74f, 0.67f), 0.75f);   // pressed white
        float cav = Mathf.Clamp((Sample(p + Grad(Sample, p) * 0.014f) - 0.011f) * -80, 0, 1); return Mix(c, new Color(0.27f, 0.05f, 0.07f), cav * 0.85f);
    }

    static StandardMaterial3D? _pod, _fleshM, _slime;
    /// <summary>Painted flesh: wet, a little see-through against the light.</summary>
    static StandardMaterial3D PodMat => _pod ??= new StandardMaterial3D
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.42f, MetallicSpecular = 0.45f, NormalEnabled = true, NormalTexture = TextureCache.Load(AnnexMesh.AssetPath("flesh031_n.png")), NormalScale = 0.7f,
        Uv1Triplanar = true, Uv1Scale = Vector3.One * 3.2f, BacklightEnabled = true, Backlight = new Color(0.3f, 0.09f, 0.08f), TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };
    static StandardMaterial3D FleshMat => _fleshM ??= new StandardMaterial3D { AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath("flesh031.png")), NormalEnabled = true, NormalTexture = TextureCache.Load(AnnexMesh.AssetPath("flesh031_n.png")), Roughness = 0.42f, MetallicSpecular = 0.45f };
    static StandardMaterial3D Slime => _slime ??= new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.72f, 0.66f, 0.4f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f, MetallicSpecular = 0.6f };

    /// <summary>A pod, its middle at the origin, its stalk to y 0.44; 'face' the one that has kept somebody.</summary>
    public static void PodIn(Node3D r, int seed, bool face)
    {
        string n = face ? "podface" : "pod" + (seed % 3); var m = new MeshInstance3D { Name = "Sac", Mesh = Mesh(n), MaterialOverride = PodMat }; if (!face) m.RotationDegrees = V(0, seed * 77 % 360, 0); r.AddChild(m);
        for (int i = 0; i < 4; i++) Put(r, $"slime {i} {seed % 4}", Slime);
    }
    /// <summary>What has dripped: a flat, uneven puddle on the floor.</summary>
    public static void Puddle(Node3D r, Vector3 at, float rad, int seed)
    {
        for (int i = 0; i < 3; i++) { float a = i * 2.3f + seed, q = i == 0 ? 0 : rad * (0.6f + 0.25f * i); float k = i == 0 ? rad : rad * (0.5f - 0.1f * i); AnnexMesh.Cyl(r, at + V(Mathf.Cos(a) * q, 0.003f + 0.0048f * i, Mathf.Sin(a) * q), k, 0.004f, Slime, null, 28, k * 0.93f); }
    }
    public static void SampleIn(Node3D r, Vector3 at) => r.AddChild(new MeshInstance3D { Name = "Sample", Mesh = Mesh("sample"), MaterialOverride = PodMat, Position = at });

    /// <summary>Where a pod has come through: roots spread over a ceiling at height 'up' from the pod's middle.</summary>
    public static void Roots(Node3D r, float up, int seed)
    {
        for (int i = 0; i < 8; i++) Put(r, $"root {i} {seed} {F(up)}", FleshMat);
    }
}
