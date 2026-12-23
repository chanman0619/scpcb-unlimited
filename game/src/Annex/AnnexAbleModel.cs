using System;
using System.Threading.Tasks;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-076-2, "Able", remodelled from the article (user 2026-12-16: "completely remodel scp-076-2 according to scp
/// lore"): a tall man of Semitic appearance, about two metres, hugely muscled; black hair worn long and tied back, a
/// short black beard, eyes black from edge to edge; his skin covered in tattoos - rows of the same angular script that
/// is carved into SCP-076-1, between ruled lines like the box's. He manifests blades out of nothing: a long curved
/// sword in his right hand and a broad knife in his left, there when he hunts and gone when he doesn't. As deployed by
/// Omega-7: dark combat trousers, boots, a belt, and the grey steel control collar round his neck with its status
/// light. The body is sculpted (AnnexSdf: muscle forms smooth-unioned, tattoos and hair painted in vertex colour) in
/// rigged pieces: hips, torso, head, shoulders/elbows/wrists, hips/knees. Feet at y 0, facing -z.
/// The heavy meshing runs on a worker thread (Preload) the first time an annex is built; Make() waits for it.
/// </summary>
public sealed partial class AbleModel : Node3D
{
    // ---------------------------------------------------------------- the sculpt (shared meshes)

    enum Part { Torso, Head, Pelvis, UpperArm, Forearm, HandR, HandL, Thigh, Shin, Count }
    static Task<AnnexSdf.Data[]>? _job;
    static ArrayMesh[]? _meshes;
    static Material? _skin;

    /// <summary>Starts building Able's meshes in the background (cheap to call again).</summary>
    public static void Preload() => _job ??= Task.Run(ComputeAll);

    static AnnexSdf.Data[] ComputeAll()
    {
        var d = new AnnexSdf.Data[(int)Part.Count];
        d[(int)Part.Torso] = AnnexSdf.Compute(Torso, TorsoPaint, new Aabb(new Vector3(-0.33f, -0.12f, -0.2f), new Vector3(0.66f, 0.8f, 0.38f)), 0.0055f);
        d[(int)Part.Head] = AnnexSdf.Compute(Head, HeadPaint, new Aabb(new Vector3(-0.12f, -0.1f, -0.15f), new Vector3(0.24f, 0.38f, 0.33f)), 0.0035f);
        d[(int)Part.Pelvis] = AnnexSdf.Compute(Pelvis, PelvisPaint, new Aabb(new Vector3(-0.22f, -0.17f, -0.16f), new Vector3(0.44f, 0.28f, 0.32f)), 0.006f);
        d[(int)Part.UpperArm] = AnnexSdf.Compute(UpperArm, ArmPaint, new Aabb(new Vector3(-0.1f, -0.36f, -0.1f), new Vector3(0.2f, 0.45f, 0.2f)), 0.005f);
        d[(int)Part.Forearm] = AnnexSdf.Compute(Forearm, ArmPaint, new Aabb(new Vector3(-0.08f, -0.3f, -0.08f), new Vector3(0.16f, 0.34f, 0.16f)), 0.0045f);
        d[(int)Part.HandR] = AnnexSdf.Compute(p => Hand(p, 1), HandPaint, new Aabb(new Vector3(-0.08f, -0.13f, -0.09f), new Vector3(0.16f, 0.16f, 0.18f)), 0.0035f);
        d[(int)Part.HandL] = AnnexSdf.Compute(p => Hand(p, -1), HandPaint, new Aabb(new Vector3(-0.08f, -0.13f, -0.09f), new Vector3(0.16f, 0.16f, 0.18f)), 0.0035f);
        d[(int)Part.Thigh] = AnnexSdf.Compute(Thigh, LegPaint, new Aabb(new Vector3(-0.12f, -0.5f, -0.12f), new Vector3(0.24f, 0.56f, 0.24f)), 0.006f);
        d[(int)Part.Shin] = AnnexSdf.Compute(Shin, LegPaint, new Aabb(new Vector3(-0.09f, -0.53f, -0.2f), new Vector3(0.18f, 0.58f, 0.31f)), 0.005f);
        return d;
    }

    static float E(Vector3 p, float cx, float cy, float cz, float rx, float ry, float rz) => AnnexSdf.Ellipsoid(p, new Vector3(cx, cy, cz), new Vector3(rx, ry, rz));
    static float C(Vector3 p, Vector3 a, Vector3 b, float r) => AnnexSdf.Capsule(p, a, b, r);
    static float U(float a, float b, float k) => AnnexSdf.SMin(a, b, k);

    /// <summary>Torso, origin at the waist: abdomen, ribcage, pectorals, lats, the shoulder girdle and trapezius,
    /// deltoid caps, a six-pack, the neck.</summary>
    static float Torso(Vector3 p)
    {
        var q = p with { X = Mathf.Abs(p.X) };
        float d = E(p, 0, 0.12f, 0, 0.15f, 0.18f, 0.125f);                                   // abdomen
        d = U(d, E(p, 0, 0.33f, 0.008f, 0.19f, 0.2f, 0.15f), 0.05f);                          // ribcage
        d = U(d, E(q, 0.085f, 0.37f, -0.1f, 0.1f, 0.065f, 0.045f), 0.025f);                     // pectorals
        d = U(d, E(q, 0.135f, 0.29f, 0.02f, 0.08f, 0.16f, 0.085f), 0.04f);                      // lats
        d = U(d, C(p, new Vector3(-0.2f, 0.455f, 0.015f), new Vector3(0.2f, 0.455f, 0.015f), 0.068f), 0.04f);   // shoulder girdle
        d = U(d, E(p, 0, 0.5f, 0.04f, 0.13f, 0.06f, 0.07f), 0.04f);                            // trapezius
        d = U(d, E(q, 0.225f, 0.44f, 0, 0.08f, 0.095f, 0.085f), 0.02f);                        // deltoids
        for (int r = 0; r < 3; r++) d = U(d, E(q, 0.035f, 0.08f + r * 0.065f, -0.103f, 0.032f, 0.027f, 0.016f), 0.012f);   // abs
        d = U(d, E(q, 0.11f, 0.12f, -0.07f, 0.04f, 0.09f, 0.04f), 0.02f);                      // obliques
        d = U(d, C(p, new Vector3(0, 0.5f, 0.0f), new Vector3(0, 0.66f, -0.015f), 0.064f), 0.03f);   // neck
        d = U(d, E(p, 0, -0.04f, 0, 0.16f, 0.08f, 0.115f), 0.03f);                             // into the hips
        d = U(d, C(q, new Vector3(0.02f, 0.475f, -0.11f), new Vector3(0.17f, 0.485f, -0.06f), 0.014f), 0.02f);   // collarbones
        d = U(d, C(q, new Vector3(0.018f, 0.49f, -0.09f), new Vector3(0.05f, 0.64f, -0.02f), 0.017f), 0.02f);   // the neck's cords, sternum to ear
        d = AnnexSdf.Carve(d, E(p, 0, 0.44f, -0.135f, 0.022f, 0.06f, 0.02f), 0.02f);           // the sternum groove
        d = AnnexSdf.Carve(d, E(p, 0, 0.36f, 0.14f, 0.02f, 0.14f, 0.02f), 0.02f);              // the spine groove
        return d;
    }

    /// <summary>Head, origin at the base of the neck: skull, brow, deep-set eyes, a straight strong nose, cheekbones,
    /// a square bearded jaw, ears; black hair drawn back into a tail at the nape.</summary>
    static float Head(Vector3 p)
    {
        var q = p with { X = Mathf.Abs(p.X) };
        float d = E(p, 0, 0.165f, 0.012f, 0.085f, 0.098f, 0.102f);                              // cranium
        d = U(d, E(p, 0, 0.1f, -0.045f, 0.07f, 0.09f, 0.065f), 0.03f);                          // face
        d = U(d, E(p, 0, 0.035f, -0.04f, 0.066f, 0.045f, 0.06f), 0.025f);                       // jaw
        d = U(d, E(p, 0, 0.022f, -0.088f, 0.03f, 0.028f, 0.024f), 0.015f);                      // chin
        d = U(d, C(p, new Vector3(-0.045f, 0.143f, -0.093f), new Vector3(0.045f, 0.143f, -0.093f), 0.014f), 0.012f);   // brow
        d = U(d, C(p, new Vector3(0, 0.135f, -0.103f), new Vector3(0, 0.088f, -0.121f), 0.0105f), 0.01f);                 // nose bridge
        d = U(d, E(p, 0, 0.08f, -0.113f, 0.02f, 0.013f, 0.015f), 0.008f);                     // nose tip, nostrils
        d = U(d, E(q, 0.05f, 0.1f, -0.085f, 0.022f, 0.016f, 0.02f), 0.012f);                    // cheekbones
        d = U(d, E(q, 0.085f, 0.115f, 0.0f, 0.012f, 0.03f, 0.02f), 0.006f);                     // ears
        d = U(d, C(p, new Vector3(0, -0.1f, 0.015f), new Vector3(0, 0.06f, 0.005f), 0.064f), 0.03f);   // neck
        d = AnnexSdf.Carve(d, E(q, 0.035f, 0.12f, -0.1f, 0.021f, 0.012f, 0.02f), 0.006f);       // eye sockets
        // hair: drawn back off a high forehead (no fringe), over the skull, into the tail
        float hairline = Hairline(p);
        float hair = Mathf.Max(E(p, 0, 0.166f, 0.014f, 0.0885f, 0.102f, 0.106f), hairline);
        d = U(d, hair, 0.006f);
        d = U(d, C(p, new Vector3(0, 0.12f, 0.1f), new Vector3(0, -0.04f, 0.13f), 0.022f), 0.02f);    // the tail
        d = U(d, E(p, 0, 0.12f, 0.1f, 0.03f, 0.025f, 0.025f), 0.015f);                         // tied
        // beard: a close, thick layer over the jaw and chin
        float beard = Mathf.Max(Mathf.Max(E(p, 0, 0.04f, -0.05f, 0.073f, 0.062f, 0.07f), p.Y - 0.075f + Mathf.Max(0, -p.Z - 0.1f) * 0.3f), p.Z - 0.02f);
        d = U(d, beard, 0.008f);
        d = AnnexSdf.Carve(d, E(p, 0, 0.053f, -0.118f, 0.024f, 0.0045f, 0.03f), 0.003f);       // the mouth, through the beard
        return d;
    }
    /// <summary>Negative inside the hair: the line runs high across the forehead (y ~0.205 at the front, a slight peak
    /// in the middle), recedes at the temples and drops behind the ears to the nape.</summary>
    static float Hairline(Vector3 p)
    {
        float ax = Mathf.Abs(p.X);
        float front = 0.205f - 0.008f * Mathf.Max(0, 1 - ax / 0.02f) + 0.012f * Mathf.SmoothStep(0.035f, 0.065f, ax);   // peak, temples
        // the line tilts down toward the back of the head
        return -(p.Y - front + (p.Z + 0.1f) * 0.75f);
    }
    static bool InHair(Vector3 p) => Hairline(p) < 0.002f && E(p, 0, 0.166f, 0.014f, 0.092f, 0.106f, 0.11f) < 0.003f
                                    || C(p, new Vector3(0, 0.12f, 0.1f), new Vector3(0, -0.04f, 0.13f), 0.025f) < 0.003f;
    static bool InBeard(Vector3 p) => p.Y < 0.08f && p.Z < 0.02f && E(p, 0, 0.04f, -0.05f, 0.078f, 0.067f, 0.075f) < 0.002f && p.Y > -0.03f
                                     && !(Mathf.Abs(p.X) < 0.022f && p.Y > 0.044f && p.Y < 0.06f && p.Z < -0.1f);

    /// <summary>Hips and seat in the trousers, the belt round the top.</summary>
    static float Pelvis(Vector3 p)
    {
        var q = p with { X = Mathf.Abs(p.X) };
        float d = E(p, 0, -0.02f, 0.0f, 0.172f, 0.12f, 0.125f);
        d = U(d, E(q, 0.085f, -0.09f, 0.03f, 0.09f, 0.08f, 0.095f), 0.04f);                   // seat
        d = U(d, E(q, 0.1f, -0.1f, -0.01f, 0.085f, 0.07f, 0.09f), 0.03f);                      // tops of the thighs
        d = U(d, AnnexSdf.Box(p, new Vector3(0, 0.07f, 0), new Vector3(0.163f, 0.022f, 0.118f), 0.012f), 0.005f);   // the belt
        foreach (float x in new[] { -0.12f, 0.12f }) d = Mathf.Min(d, AnnexSdf.Box(p, new Vector3(x, 0.035f, 0.07f), new Vector3(0.035f, 0.045f, 0.03f), 0.006f));   // pouches
        return d;
    }

    /// <summary>Upper arm from the shoulder joint down: deltoid, biceps, triceps.</summary>
    static float UpperArm(Vector3 p)
    {
        float d = C(p, Vector3.Zero, new Vector3(0, -0.3f, 0), 0.05f);
        d = U(d, E(p, 0, -0.02f, 0, 0.07f, 0.07f, 0.075f), 0.03f);                             // deltoid
        d = U(d, E(p, 0, -0.16f, -0.028f, 0.05f, 0.1f, 0.055f), 0.03f);                         // biceps
        d = U(d, E(p, 0, -0.13f, 0.028f, 0.053f, 0.12f, 0.05f), 0.03f);                         // triceps
        d = U(d, E(p, 0, -0.3f, 0, 0.045f, 0.04f, 0.045f), 0.02f);                              // elbow
        d = U(d, C(p, new Vector3(0.0f, -0.12f, -0.066f), new Vector3(0.008f, -0.25f, -0.06f), 0.004f), 0.004f);   // the vein over the biceps
        return d;
    }

    static float Forearm(Vector3 p)
    {
        float d = C(p, Vector3.Zero, new Vector3(0, -0.26f, 0), 0.033f);
        d = U(d, E(p, 0, -0.07f, -0.005f, 0.052f, 0.1f, 0.047f), 0.03f);                        // the muscle belly
        d = U(d, E(p, 0, -0.255f, 0, 0.034f, 0.02f, 0.026f), 0.01f);                            // wrist
        // veins standing out along the forearm, forking toward the wrist
        d = U(d, C(p, new Vector3(0.012f, -0.04f, -0.05f), new Vector3(0.006f, -0.15f, -0.046f), 0.0042f), 0.004f);
        d = U(d, C(p, new Vector3(0.006f, -0.15f, -0.046f), new Vector3(-0.008f, -0.24f, -0.031f), 0.0036f), 0.004f);
        d = U(d, C(p, new Vector3(0.006f, -0.15f, -0.046f), new Vector3(0.02f, -0.23f, -0.03f), 0.0032f), 0.004f);
        d = U(d, C(p, new Vector3(-0.03f, -0.06f, -0.03f), new Vector3(-0.026f, -0.2f, -0.022f), 0.0034f), 0.004f);
        return d;
    }

    /// <summary>A fist round a grip running fore and aft (z): knuckles, folded fingers, thumb over them. sd = +1 right.</summary>
    static float Hand(Vector3 p, int sd)
    {
        var q = p with { X = p.X * sd };
        float d = AnnexSdf.Box(q, new Vector3(0, -0.06f, 0.005f), new Vector3(0.028f, 0.045f, 0.044f), 0.012f);   // palm and back of hand
        for (int f = 0; f < 4; f++)
        {
            float z = -0.034f + f * 0.023f;
            d = U(d, C(q, new Vector3(0.01f, -0.1f, z), new Vector3(-0.03f, -0.11f, z), 0.0115f), 0.006f);   // folded fingers
            d = U(d, E(q, 0.02f, -0.1f, z, 0.014f, 0.013f, 0.012f), 0.004f);                                   // knuckles
        }
        d = U(d, C(q, new Vector3(-0.025f, -0.055f, -0.04f), new Vector3(-0.034f, -0.1f, -0.045f), 0.012f), 0.008f);   // thumb
        d = U(d, C(p, Vector3.Zero, new Vector3(0, -0.04f, 0), 0.032f), 0.015f);                                    // wrist
        return d;
    }

    static float Thigh(Vector3 p)
    {
        float d = C(p, Vector3.Zero, new Vector3(0, -0.44f, 0.01f), 0.083f);
        d = U(d, E(p, 0, -0.17f, -0.025f, 0.097f, 0.19f, 0.095f), 0.04f);                       // quadriceps
        d = U(d, E(p, 0.0f, -0.14f, 0.03f, 0.08f, 0.16f, 0.07f), 0.04f);                       // hamstrings
        d = U(d, AnnexSdf.Box(p, new Vector3(0.088f, -0.25f, 0), new Vector3(0.018f, 0.06f, 0.05f), 0.01f), 0.01f);   // cargo pocket
        // fabric folds
        d += 0.002f * Mathf.Sin(p.Y * 90 + p.X * 30);
        return d;
    }

    /// <summary>Shin in the trouser leg, bloused into a laced boot; sole at y -0.49.</summary>
    static float Shin(Vector3 p)
    {
        float d = C(p, Vector3.Zero, new Vector3(0, -0.3f, 0.005f), 0.067f);
        d = U(d, E(p, 0, -0.12f, 0.03f, 0.055f, 0.11f, 0.055f), 0.03f);                        // calf
        d = U(d, E(p, 0, -0.29f, 0, 0.068f, 0.035f, 0.068f), 0.02f);                           // blousing over the boot
        float boot = C(p, new Vector3(0, -0.31f, 0.005f), new Vector3(0, -0.44f, 0.01f), 0.056f);
        boot = U(boot, E(p, 0, -0.46f, -0.055f, 0.052f, 0.04f, 0.125f), 0.03f);               // foot
        boot = U(boot, AnnexSdf.Box(p, new Vector3(0, -0.478f, -0.05f), new Vector3(0.054f, 0.012f, 0.135f), 0.008f), 0.006f);   // sole
        return Mathf.Min(d, boot);
    }

    // ---------------------------------------------------------------- paint

    static readonly Color SkinC = new(0.43f, 0.29f, 0.2f), Ink = new(0.09f, 0.1f, 0.13f), HairC = new(0.055f, 0.045f, 0.038f),
        Cloth = new(0.16f, 0.17f, 0.15f), BootC = new(0.05f, 0.045f, 0.04f), BeltC = new(0.12f, 0.1f, 0.075f);

    static float Hash(int a, int b, int c) { unchecked { uint h = (uint)(a * 73856093 ^ b * 19349663 ^ c * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; } }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b) { var ba = b - a; float t = Mathf.Clamp((p - a).Dot(ba) / ba.Dot(ba), 0, 1); return (p - a - ba * t).Length(); }

    static readonly (Vector2 a, Vector2 b)[] Strokes =
    {
        (new(0.5f, 0.1f), new(0.5f, 0.9f)), (new(0.2f, 0.15f), new(0.8f, 0.85f)), (new(0.8f, 0.15f), new(0.2f, 0.85f)),
        (new(0.2f, 0.82f), new(0.8f, 0.82f)), (new(0.25f, 0.5f), new(0.7f, 0.88f)), (new(0.25f, 0.5f), new(0.7f, 0.12f)),
        (new(0.2f, 0.2f), new(0.8f, 0.2f)), (new(0.3f, 0.1f), new(0.3f, 0.6f)),
    };

    /// <summary>Able's tattoos: rows of the box's angular script between ruled lines. (u, v) in metres round and up
    /// the body part; 'seed' keeps parts from repeating each other.</summary>
    static bool Tattoo(float u, float v, int seed)
    {
        const float RowH = 0.13f, CellW = 0.045f;
        int row = Mathf.FloorToInt(v / RowH);
        float fv = v / RowH - row;
        if (fv > 0.7f && fv < 0.735f) return true;                                  // the ruled line under each row
        if (fv < 0.25f || fv > 0.62f) return false;
        int cell = Mathf.FloorToInt(u / CellW);
        if (Hash(cell, row, seed + 99) < 0.18f) return false;                     // a gap between words
        var c = new Vector2(u / CellW - cell, (fv - 0.25f) / 0.37f);
        int n = 2 + (int)(Hash(cell, row, seed) * 2.99f);
        for (int s = 0; s < n; s++)
        {
            var (a, b) = Strokes[(int)(Hash(cell, row, seed * 7 + s + 1) * 7.99f)];
            if (SegDist(c, a, b) < 0.085f) return true;
        }
        return false;
    }

    static Color SkinAt(Vector3 p, float u, float v, int seed, float tattooFrom = -9, float tattooTo = 9)
    {
        float n = Mathf.Sin(p.X * 61 + p.Y * 37) * Mathf.Sin(p.Z * 53 - p.Y * 21) * 0.04f;
        var c = new Color(SkinC.R + n, SkinC.G + n * 0.8f, SkinC.B + n * 0.6f);
        if (v > tattooFrom && v < tattooTo && Tattoo(u, v, seed)) c = c.Lerp(Ink, 0.85f);
        return c;
    }

    static Color TorsoPaint(Vector3 p)
    {
        // a scar across the ribs, pale and raised-looking
        if (Mathf.Abs(p.Y - (0.27f + p.X * 0.6f)) < 0.004f && p.Z < -0.02f && Mathf.Abs(p.X) < 0.14f) return new Color(0.62f, 0.47f, 0.38f);
        if (p.Y < 0.02f) return Cloth;
        return SkinAt(p, Mathf.Atan2(p.X, -p.Z) * 0.17f, p.Y, 1, 0.04f, 0.58f);
    }

    static Color HeadPaint(Vector3 p)
    {
        if (InHair(p)) return HairC.Lightened(0.025f * (0.5f + 0.5f * Mathf.Sin(p.X * 300 + Mathf.Sin(p.Z * 60) * 2)));
        if (InBeard(p)) return HairC.Lightened(0.04f * (0.5f + 0.5f * Mathf.Sin(p.X * 600 + p.Y * 300)));
        // eyebrows, the lips
        {
            float ax = Mathf.Abs(p.X);
            if (p.Z < -0.08f && ax > 0.011f && ax < 0.062f)
            {
                float u = (ax - 0.011f) / 0.051f;                         // 0 inner end .. 1 outer
                float mid = 0.146f + 0.007f * Mathf.Sin(u * Mathf.Pi * 0.85f) - 0.004f * u;   // the arch, falling at the tail
                float half = Mathf.Lerp(0.0062f, 0.0022f, u);             // thick at the inner end, tapering
                float hair = 0.5f + 0.5f * Mathf.Sin(p.X * 900 + p.Y * 500);
                if (Mathf.Abs(p.Y - mid) < half) return HairC.Lightened(0.03f * hair);
            }
        }
        if (p.Y > 0.045f && p.Y < 0.06f && p.Z < -0.1f && Mathf.Abs(p.X) < 0.022f) return new Color(0.3f, 0.18f, 0.14f);
        float sock = E(p with { X = Mathf.Abs(p.X) }, 0.035f, 0.12f, -0.1f, 0.03f, 0.022f, 0.028f);
        if (sock < 0.0015f) return SkinC.Darkened(0.28f);
        // the neck tattoos run up under the collar to the jaw
        return SkinAt(p, Mathf.Atan2(p.X, -p.Z) * 0.07f, p.Y + 0.5f, 2, 0.38f, 0.48f);
    }

    static Color PelvisPaint(Vector3 p)
    {
        if (p.Y > 0.045f) return Mathf.Abs(p.X) < 0.03f && p.Z < -0.1f ? new Color(0.4f, 0.4f, 0.42f) : BeltC;   // buckle
        return Cloth.Darkened(Mathf.Abs(p.X) < 0.004f ? 0.3f : 0);
    }

    static Color ArmPaint(Vector3 p) => SkinAt(p, Mathf.Atan2(p.X, p.Z) * 0.055f, p.Y + 1, 3);
    static Color HandPaint(Vector3 p) => SkinAt(p, 0, 0, 0).Darkened(0.05f);

    static Color LegPaint(Vector3 p)
    {
        if (p.Y < -0.31f) return p.Y < -0.47f ? BootC.Darkened(0.3f) : (Mathf.Abs(p.X) < 0.01f && p.Z < -0.03f && p.Y > -0.42f ? new Color(0.25f, 0.23f, 0.2f) : BootC);   // the laces
        return Cloth.Darkened(Mathf.Abs(p.X + 0.07f) < 0.003f ? 0.3f : 0);   // a seam
    }

    // ---------------------------------------------------------------- the rig

    Node3D _hips = null!, _torso = null!, _head = null!;
    readonly Node3D[] _sh = new Node3D[2], _el = new Node3D[2], _wr = new Node3D[2], _hip = new Node3D[2], _kn = new Node3D[2];
    Node3D _sword = null!, _knife = null!;
    StandardMaterial3D _led = null!;
    float _phase, _summon, _breath, _t, _prevStep = 1, _prevStrike = -1;
    bool _bladesOut;

    // ---------------------------------------------------------------- sound (user 2026-12-16: "give his run animation a
    // sound. give his attack animations sounds as well")

    static readonly System.Random SndRng = new();

    void Snd(string path, float range, float vol, float pitchLo, float pitchHi)
    {
        if (!IsInsideTree()) return;
        if (Sfx.Play3D(this, path, range, vol) is { } p) p.PitchScale = pitchLo + (float)SndRng.NextDouble() * (pitchHi - pitchLo);
    }

    /// <summary>A footfall: his boots (MTF's), low and heavy for a two-metre man, with the slap of a running
    /// step over it when he runs.</summary>
    void Footfall(float run)
    {
        Snd($"SFX\\Character\\MTF\\Step{SndRng.Next(1, 4)}.ogg", 14, 0.55f + 0.45f * run, 0.78f, 0.86f);
        if (run > 0.45f) Snd($"SFX\\Step\\Run{SndRng.Next(1, 9)}.ogg", 16, 0.5f * run, 0.72f, 0.8f);
    }

    public static AbleModel Make()
    {
        Preload();
        if (_meshes == null)
        {
            var data = _job!.Result;
            _meshes = new ArrayMesh[data.Length];
            for (int i = 0; i < data.Length; i++) _meshes[i] = AnnexSdf.Build(data[i]);
            _skin = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.78f, AlbedoColor = Colors.White };
        }
        var m = new AbleModel { Name = "Able" };
        m.Rig();
        return m;
    }

    MeshInstance3D Piece(Node3D parent, Part part) { var mi = new MeshInstance3D { Mesh = _meshes![(int)part], MaterialOverride = _skin }; parent.AddChild(mi); return mi; }

    void Rig()
    {
        _hips = new Node3D { Position = new Vector3(0, 0.98f, 0) };
        AddChild(_hips);
        Piece(_hips, Part.Pelvis);
        _torso = new Node3D { Position = new Vector3(0, 0.06f, 0) };
        _hips.AddChild(_torso);
        Piece(_torso, Part.Torso);
        _head = new Node3D { Position = new Vector3(0, 0.58f, -0.012f), Scale = Vector3.One * 1.08f };
        _torso.AddChild(_head);
        Piece(_head, Part.Head);
        // the eyes: black, wet, no whites
        var eye = new StandardMaterial3D { AlbedoColor = new Color(0.01f, 0.01f, 0.012f), Roughness = 0.05f, MetallicSpecular = 1f };
        var lid = new StandardMaterial3D { AlbedoColor = SkinC.Darkened(0.12f), Roughness = 0.8f };
        foreach (int sd in new[] { -1, 1 })
        {
            var at = new Vector3(sd * 0.034f, 0.119f, -0.096f);
            AnnexMesh.Ball(_head, at, 0.0138f, eye, new Vector3(1.25f, 0.72f, 0.9f));
            // heavy upper lids hooding the black, a thinner lower lid: the almond shape
            AnnexMesh.Ball(_head, at + new Vector3(0, 0.0098f, 0.0018f), 0.0145f, lid, new Vector3(1.28f, 0.3f, 0.92f)).RotationDegrees = new Vector3(0, 0, sd * -6);
            AnnexMesh.Ball(_head, at + new Vector3(0, -0.0094f, 0.002f), 0.0142f, lid, new Vector3(1.22f, 0.22f, 0.9f));
        }
        Collar();
        for (int s = 0; s < 2; s++)
        {
            int sd = s == 0 ? 1 : -1;   // 0 right (+x), 1 left
            _sh[s] = new Node3D { Position = new Vector3(sd * 0.25f, 0.44f, 0.005f) };
            _torso.AddChild(_sh[s]);
            Piece(_sh[s], Part.UpperArm);
            _el[s] = new Node3D { Position = new Vector3(0, -0.3f, 0) };
            _sh[s].AddChild(_el[s]);
            Piece(_el[s], Part.Forearm);
            _wr[s] = new Node3D { Position = new Vector3(0, -0.265f, 0) };
            _el[s].AddChild(_wr[s]);
            Piece(_wr[s], s == 0 ? Part.HandR : Part.HandL);
            _hip[s] = new Node3D { Position = new Vector3(sd * 0.095f, -0.05f, 0.005f) };
            _hips.AddChild(_hip[s]);
            Piece(_hip[s], Part.Thigh);
            _kn[s] = new Node3D { Position = new Vector3(0, -0.44f, 0.01f) };
            _hip[s].AddChild(_kn[s]);
            Piece(_kn[s], Part.Shin);
        }
        // the summoned blades, held in the fists (the grip runs along z through the fist at y -0.08)
        _sword = Blade(0.9f, 0.05f, 0.07f, true);
        _sword.Position = new Vector3(0, -0.085f, 0);
        _wr[0].AddChild(_sword);
        _knife = Blade(0.36f, 0.04f, 0.0f, false);
        _knife.Position = new Vector3(0, -0.085f, 0);
        _wr[1].AddChild(_knife);
    }

    void Collar()
    {
        var steel = AnnexMesh.Solid(new Color(0.42f, 0.43f, 0.45f), 0.35f, 0.8f);
        var dark = AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.11f), 0.5f, 0.4f);
        var c = new Node3D { Position = new Vector3(0, -0.03f, 0.008f), RotationDegrees = new Vector3(-8, 0, 0) };
        _head.AddChild(c);
        AnnexMesh.Torus(c, Vector3.Zero, 0.074f, 0.017f, steel, null);
        AnnexMesh.Box(c, new Vector3(0, 0, -0.09f), new Vector3(0.06f, 0.04f, 0.026f), dark);           // the control module
        AnnexMesh.Box(c, new Vector3(0, 0, 0.09f), new Vector3(0.04f, 0.03f, 0.02f), dark);             // the lock
        _led = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.9f, 0.2f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AnnexMesh.Ball(c, new Vector3(0.017f, 0.008f, -0.104f), 0.005f, _led);
        var lbl = new Label3D { Text = "O7", FontSize = 22, PixelSize = 0.0006f, Modulate = new Color(0.8f, 0.8f, 0.8f), OutlineSize = 0, Position = new Vector3(-0.012f, 0, -0.1035f), RotationDegrees = new Vector3(0, 180, 0) };
        c.AddChild(lbl);
    }

    /// <summary>A blade along -z from a short grip: curved and single-edged (sword) or straight and broad (knife),
    /// dark watered steel with a bright edge, a plain crossguard and pommel.</summary>
    static Node3D Blade(float len, float width, float curve, bool sword)
    {
        var n = new Node3D { Name = sword ? "Sword" : "Knife" };
        var steel = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.3f, 0.32f), Roughness = 0.28f, Metallic = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var edge = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.76f, 0.78f), Roughness = 0.15f, Metallic = 1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var grip = AnnexMesh.Solid(new Color(0.1f, 0.07f, 0.05f), 0.8f);
        // the grip through the fist, guard in front of it, pommel behind
        AnnexMesh.Cyl(n, new Vector3(0, 0, 0.0f), 0.014f, 0.12f, grip, new Vector3(90, 0, 0), 10);
        AnnexMesh.Box(n, new Vector3(0, 0, -0.07f), new Vector3(0.022f, width * 2.2f, 0.016f), steel);
        AnnexMesh.Ball(n, new Vector3(0, 0, 0.068f), 0.018f, steel);
        const int N = 24;
        var body = new SurfaceTool(); body.Begin(Mesh.PrimitiveType.Triangles);
        var rim = new SurfaceTool(); rim.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] spine = new Vector3[N + 1], edgeP = new Vector3[N + 1], ridgeL = new Vector3[N + 1], ridgeR = new Vector3[N + 1], bevelL = new Vector3[N + 1], bevelR = new Vector3[N + 1];
        for (int i = 0; i <= N; i++)
        {
            float t = i / (float)N;
            float z = -0.078f - len * t;
            float c = curve * t * t;                                        // the spine curves up toward the tip
            float w = sword ? width * (1 - Mathf.Pow(t, 2.2f)) + 0.003f : width * (1 - Mathf.Pow(t, 1.4f) * 0.9f) * (t > 0.82f ? (1 - t) / 0.18f : 1) + 0.002f;
            float th = 0.0045f * (1 - t * 0.7f);
            spine[i] = new Vector3(0, c + w * 0.25f, z);
            edgeP[i] = new Vector3(0, c - w * 0.75f, z);
            ridgeL[i] = new Vector3(-th, c + w * 0.05f, z); ridgeR[i] = new Vector3(th, c + w * 0.05f, z);
            bevelL[i] = new Vector3(-th * 0.4f, c - w * 0.55f, z); bevelR[i] = new Vector3(th * 0.4f, c - w * 0.55f, z);
        }
        void Q(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { s.AddVertex(a); s.AddVertex(b); s.AddVertex(c); s.AddVertex(a); s.AddVertex(c); s.AddVertex(d); }
        for (int i = 0; i < N; i++)
        {
            Q(body, spine[i], spine[i + 1], ridgeL[i + 1], ridgeL[i]); Q(body, spine[i], ridgeR[i], ridgeR[i + 1], spine[i + 1]);
            Q(body, ridgeL[i], ridgeL[i + 1], bevelL[i + 1], bevelL[i]); Q(body, ridgeR[i], bevelR[i], bevelR[i + 1], ridgeR[i + 1]);
            Q(rim, bevelL[i], bevelL[i + 1], edgeP[i + 1], edgeP[i]); Q(rim, bevelR[i], edgeP[i], edgeP[i + 1], bevelR[i + 1]);
        }
        body.GenerateNormals(); rim.GenerateNormals();
        n.AddChild(new MeshInstance3D { Mesh = body.Commit(), MaterialOverride = steel });
        n.AddChild(new MeshInstance3D { Mesh = rim.Commit(), MaterialOverride = edge });
        return n;
    }

    // ---------------------------------------------------------------- SCP-035 on his face, SCP-068 at his blades (user 2026-12-22)

    /// <summary>His hands are empty: no steel in the sounds of a blow.</summary>
    public bool Unarmed;
    Node3D? _mask;
    public void WearMask(bool on)
    {
        if (on && _mask == null)
        {
            _mask = ScpcbD.World.Npcs.Scp035Mask.FaceMesh();
            _mask.Position = new Vector3(0, 0.105f, -0.108f);
            _head.AddChild(_mask);
        }
        if (_mask != null) _mask.Visible = on;
    }

    /// <summary>The blades torn out of his fists and drawn across to a point (global), shrinking to nothing there.</summary>
    public void LoseBlades(Vector3 to)
    {
        if (!IsInsideTree()) return;
        foreach (var b in new[] { _sword, _knife })
        {
            if (!b.Visible) continue;
            var c = (Node3D)b.Duplicate();
            c.TopLevel = true;
            AddChild(c);
            c.GlobalTransform = b.GlobalTransform;
            var tw = c.CreateTween();
            tw.TweenProperty(c, "global_position", to + Vector3.Up * 0.15f, b == _sword ? 0.45f : 0.3f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tw.Parallel().TweenProperty(c, "rotation:y", c.Rotation.Y + 7f, 0.45f);
            tw.TweenProperty(c, "scale", Vector3.One * 0.02f, 0.9f);
            tw.TweenCallback(Callable.From(c.QueueFree));
        }
        _summon = 0; _bladesOut = false; _sword.Visible = _knife.Visible = false;
        Snd(AnnexMesh.AssetPath("break068.wav"), 14, 0.9f, 1.2f, 1.3f);
    }

    // ---------------------------------------------------------------- posing

    /// <summary>Called every tick. run: 0 standing .. 1 full sprint; strike: -1 none, else 0..1 through a slash;
    /// hunting: blades out; rampage: the collar's light.</summary>
    public void Pose(float ft, float run, float strike, bool hunting, bool rampage)
    {
        _t += ft;
        run = Mathf.Clamp(run, 0, 1);
        _phase += ft * (0.04f + run * 0.2f);
        _breath += ft * 0.045f;
        _summon = Mathf.MoveToward(_summon, hunting ? 1 : 0, ft * (hunting ? 0.12f : 0.03f));
        float sw = Mathf.Sin(_phase), cw = Mathf.Cos(_phase);
        // a foot comes down each time the stride passes its front (cos crossing zero), one per leg
        if (run > 0.08f && Mathf.Sign(cw) != Mathf.Sign(_prevStep)) Footfall(run);
        _prevStep = cw;
        float R(float deg) => Mathf.DegToRad(deg);
        // the body: leaning into the run, bobbing, twisting with the stride; a slow breath standing
        _hips.Position = new Vector3(0, 0.98f - run * 0.05f + Mathf.Abs(cw) * 0.035f * run + Mathf.Sin(_breath) * 0.003f, 0);
        _hips.Rotation = new Vector3(0, R(sw * 6 * run), 0);
        float lean = -(4 + 16 * run);
        _torso.Rotation = new Vector3(R(lean + Mathf.Sin(_breath) * 1.2f), R(-sw * 12 * run), 0);
        _head.Rotation = new Vector3(R(-lean * 0.7f), R(sw * 6 * run), 0);
        // legs
        for (int s = 0; s < 2; s++)
        {
            float ph = s == 0 ? 0 : Mathf.Pi;
            float ls = Mathf.Sin(_phase + ph), lc = Mathf.Cos(_phase + ph);
            _hip[s].Rotation = new Vector3(R(ls * 48 * run + 3), 0, R((s == 0 ? 1 : -1) * 2));
            _kn[s].Rotation = new Vector3(R(-(4 + 85 * Mathf.Max(0, lc) * run + 12 * run)), 0, 0);
        }
        // arms: swinging against the legs, elbows bent, the blades held low and forward
        for (int s = 0; s < 2; s++)
        {
            int sd = s == 0 ? 1 : -1;
            float ph = s == 0 ? Mathf.Pi : 0;
            float as_ = Mathf.Sin(_phase + ph);
            float sx = as_ * 42 * run + 8 * _summon, sz = sd * (9 + 4 * run), el = 18 + 50 * run + 25 * _summon, wx = -10 * _summon;
            if (s == 1 && hunting) { sx = 25 + as_ * 20 * run; el = 80; }   // the knife hand up, guarding
            _sh[s].Rotation = new Vector3(R(sx), 0, R(sz));
            _el[s].Rotation = new Vector3(R(el), 0, 0);
            _wr[s].Rotation = new Vector3(R(wx), 0, 0);
        }
        // the slash: up and back over the shoulder, down across the body, recover
        if (strike >= 0)
        {
            float up = strike < 0.15f ? strike / 0.15f : strike < 0.4f ? 1 - (strike - 0.15f) / 0.25f * 1.6f : -0.6f * (1 - (strike - 0.4f) / 0.6f);
            _sh[0].Rotation = new Vector3(R(40 + 130 * up), R(-20 * Mathf.Max(0, -up)), R(10 - 35 * Mathf.Max(0, -up)));
            _el[0].Rotation = new Vector3(R(30 + 50 * Mathf.Max(0, up)), 0, 0);
            _wr[0].Rotation = new Vector3(R(-30 * up), 0, 0);
            _torso.Rotation += new Vector3(R(-10 * Mathf.Max(0, -up)), R(25 * up), 0);
            // and the knife after it: a short low thrust from the guard while the sword recovers
            if (strike > 0.42f && strike < 0.8f)
            {
                float k2 = Mathf.Sin((strike - 0.42f) / 0.38f * Mathf.Pi);
                _sh[1].Rotation = new Vector3(R(25 + 55 * k2), 0, R(-9 + 12 * k2));
                _el[1].Rotation = new Vector3(R(80 - 70 * k2), 0, 0);
                _torso.Rotation += new Vector3(0, R(-18 * k2), 0);
            }
            // the sword cutting the air on the way down; the blow landing; the knife's quick swish
            if (!Unarmed && _prevStrike < 0.13f && strike >= 0.13f) Snd(AnnexMesh.AssetPath($"swing076_{SndRng.Next(0, 3)}.wav"), 14, 1f, 0.9f, 1.08f);
            if (Unarmed && _prevStrike < 0.3f && strike >= 0.3f) Snd("SFX\\General\\BodyFall.ogg", 10, 0.7f, 1.3f, 1.5f);
            if (!Unarmed && _prevStrike < 0.3f && strike >= 0.3f) Snd($"SFX\\General\\Slash{SndRng.Next(1, 3)}.ogg", 14, 0.9f, 0.85f, 0.95f);
            if (!Unarmed && _prevStrike < 0.47f && strike >= 0.47f) Snd(AnnexMesh.AssetPath($"knife076_{SndRng.Next(0, 2)}.wav"), 12, 0.8f, 0.95f, 1.1f);
        }
        _prevStrike = strike;
        // the blades come out of nothing: drawn out of the fist along their length
        float k = Mathf.SmoothStep(0, 1, _summon);
        _sword.Visible = _knife.Visible = k > 0.01f;
        // the blades come with a steel ring out of nothing, and go with a hiss
        if (!_bladesOut && hunting && _summon > 0.02f) { _bladesOut = true; Snd(AnnexMesh.AssetPath($"summon076.wav"), 16, 0.9f, 0.95f, 1.03f); }
        else if (_bladesOut && !hunting && _summon < 0.6f) { _bladesOut = false; Snd(AnnexMesh.AssetPath($"vanish076.wav"), 12, 0.8f, 0.95f, 1.05f); }
        _sword.Scale = new Vector3(1, 1, Mathf.Max(0.01f, k));
        _knife.Scale = new Vector3(1, 1, Mathf.Max(0.01f, k));
        // the collar light: a slow green blink while it holds, a fast red one when it's lost him
        bool on = rampage ? (_t % 14) < 7 : (_t % 140) < 10;
        _led.AlbedoColor = rampage ? (on ? new Color(1f, 0.1f, 0.05f) : new Color(0.2f, 0.02f, 0.02f)) : (on ? new Color(0.1f, 1f, 0.25f) : new Color(0.02f, 0.15f, 0.04f));
    }
}
