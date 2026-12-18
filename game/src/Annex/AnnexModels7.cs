using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexMeshX;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-041 .. SCP-049's annex modules and items (metres, y up; items lie along z).</summary>
public static class AnnexModels7
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "horse042": Horse042(r); return true;
            case "kit042": Kit042(r); return true;
            case "medbag": MedBag(r); return true;
            case "turntable043": Turntable043(r); return true;
            case "record043": Record043(r); return true;
            case "cannon044": Cannon044(r); return true;
            case "holly046": Holly046(r); return true;
            case "box047": Box047(r); return true;
            case "card048": Card048(r); return true;
            case "blender048": Blender048(r); return true;
            case "lavender049": Lavender049(r); return true;
            case "lifesupport041": LifeSupport041(r); return true;
            case "filing046": Filing046(r); return true;
            case "chair048": Chair048(r); return true;
            case "pot046": Pot046(r); return true;
            case "monitor041": Monitor041(r); return true;
            case "pole041": Pole041(r); return true;
            case "cabinet041": Cabinet041(r); return true;
            case "headwall041": Headwall041(r); return true;
        }
        return AnnexModels8.Make(name, r);
    }

    static StandardMaterial3D Steel(Color c) => Solid(c, 0.45f, 0.7f);

    /// <summary>SCP-042: a white horse, 183 cm at the withers, gaunt (it refuses food: ribs, spine and hip bones
    /// showing), two raw stumps on its back where the wings were cut away, a handler's halter, the naso-gastric feeding
    /// tube taped to the cheek strap. Named parts for the module to animate: Body, Neck, Head, Leg0..3 (front left,
    /// front right, hind left, hind right; each swings about x at the shoulder/hip), Tail. Origin between the hooves,
    /// facing -z.</summary>
    static void Horse042(Node3D r)
    {
        var hide = Solid(new Color(0.86f, 0.84f, 0.8f), 0.85f);
        var hideD = Solid(new Color(0.76f, 0.74f, 0.7f), 0.9f);      // shadowed hollows, the greyer legs
        var hoof = TwoSided(Solid(new Color(0.2f, 0.18f, 0.16f), 0.75f));   // the hoof lathe winds inward: both faces, or it vanishes
        var hair = Solid(new Color(0.78f, 0.76f, 0.72f), 0.95f);
        var wound = Solid(new Color(0.45f, 0.07f, 0.06f), 0.4f);
        var woundD = Solid(new Color(0.22f, 0.03f, 0.03f), 0.5f);
        var bone = Solid(new Color(0.86f, 0.82f, 0.7f), 0.6f);
        var dark = Solid(new Color(0.04f, 0.035f, 0.035f), 0.2f);
        var skinP = Solid(new Color(0.55f, 0.45f, 0.44f), 0.7f);       // the pink-grey muzzle
        var strap = Solid(new Color(0.12f, 0.22f, 0.42f), 0.7f);       // blue nylon halter
        var steel = Steel(new Color(0.7f, 0.7f, 0.72f));

        var body = new Node3D { Name = "Body", Position = new Vector3(0, 1.32f, 0) };
        r.AddChild(body);
        // the barrel: deep at the girth, tucked up at the flank (it won't eat), narrower than it is tall
        Inst(Lathe(new[] { new Vector2(0.001f, -0.86f), new Vector2(0.2f, -0.83f), new Vector2(0.33f, -0.62f), new Vector2(0.37f, -0.3f), new Vector2(0.355f, 0.05f),
            new Vector2(0.31f, 0.3f), new Vector2(0.33f, 0.55f), new Vector2(0.31f, 0.78f), new Vector2(0.24f, 0.92f), new Vector2(0.12f, 0.99f), new Vector2(0.001f, 1.01f) }, 56, 1f, true), hide, body, Vector3.Zero, new Vector3(90, 0, 0), new Vector3(0.82f, 1, 1));
        // shoulders and the chest in front, the big hindquarters behind (muscle wasted: flatter than a fed horse)
        foreach (int sx in new[] { -1, 1 })
        {
            BallHi(body, new Vector3(sx * 0.14f, -0.02f, -0.56f), 0.3f, hide, new Vector3(0.5f, 1.12f, 0.85f));
            BallHi(body, new Vector3(sx * 0.13f, 0.0f, 0.58f), 0.33f, hide, new Vector3(0.55f, 0.97f, 0.95f));   // set in so it blends into the barrel
            BallHi(body, new Vector3(sx * 0.2f, 0.19f, 0.5f), 0.055f, hide, new Vector3(1, 0.8f, 1.2f));                          // the points of the hips, poking up
            // ribs: low ridges along the flank, a hollow in front of the hip
            for (int k = 0; k < 7; k++)
            {
                float z = -0.32f + k * 0.085f;
                BallHi(body, new Vector3(sx * (0.262f - k * 0.004f), 0.0f, z), 0.06f, hide, new Vector3(0.2f, 2.2f - k * 0.1f, 0.5f));
            }
        }
        // the spine: a row of knuckles from the withers to the croup
        // the topline: withers rising out of the neck, a gently dipped back, the loin, the croup rounding down into the
        // tail head - one smooth ridge set into the barrel (thin: the spine just shows along it)
        var top = new Node3D { Scale = new Vector3(0.75f, 1, 1) };
        body.AddChild(top);
        Tube(top, new[] { new Vector3(0, 0.12f, -0.82f), new Vector3(0, 0.25f, -0.62f), new Vector3(0, 0.21f, -0.3f), new Vector3(0, 0.2f, 0.05f), new Vector3(0, 0.215f, 0.4f), new Vector3(0, 0.19f, 0.7f), new Vector3(0, 0.15f, 0.88f) },
            t => 0.15f - 0.025f * Mathf.Sin(t * Mathf.Pi), hide, 64, 28, true);
        for (int k = 0; k < 10; k++) BallHi(body, new Vector3(0, 0.345f + 0.01f * Mathf.Sin(k / 9f * Mathf.Pi), -0.35f + k * 0.09f), 0.028f, hide, new Vector3(1.0f, 0.35f, 1.8f));   // the spine, faint
        // the stumps where the wings were: raw flesh round a cut stub of bone, blood dried in runs down the sides
        foreach (int sx in new[] { -1, 1 })
        {
            var at = new Vector3(sx * 0.15f, 0.31f, -0.38f);
            Ball(body, at, 0.085f, wound, new Vector3(1.1f, 0.45f, 1.5f));
            Ball(body, at + new Vector3(0, 0.02f, 0), 0.055f, woundD, new Vector3(1, 0.5f, 1.3f));
            Cyl(body, at + new Vector3(sx * 0.03f, 0.06f, 0.01f), 0.028f, 0.09f, bone, new Vector3(-15, 0, sx * -40), 10, 0.022f);
            Ball(body, at + new Vector3(sx * 0.06f, 0.1f, 0.02f), 0.026f, wound, new Vector3(1, 0.6f, 1));
            for (int k = 0; k < 3; k++)
                Ball(body, at + new Vector3(sx * (0.09f + k * 0.015f), -0.08f - k * 0.05f, -0.05f + k * 0.05f), 0.02f, woundD, new Vector3(0.4f, 2.2f, 0.6f));
        }
        // neck: out of the chest, up and forward to the poll, a crest along the top, the mane falling to the right
        var neck = new Node3D { Name = "Neck", Position = new Vector3(0, 0.2f, -0.78f) };
        body.AddChild(neck);
        var neckS = new Node3D { Scale = new Vector3(0.72f, 1, 1) };   // a horse's neck is deep and flat-sided, not round
        neck.AddChild(neckS);
        var path = new[] { new Vector3(0, -0.18f, 0.3f), Vector3.Zero, new Vector3(0, 0.22f, -0.12f), new Vector3(0, 0.5f, -0.25f), new Vector3(0, 0.72f, -0.36f) };
        Tube(neckS, path, t => Mathf.Lerp(0.34f, 0.12f, Mathf.Pow(t, 0.8f)), hide, 40, 32, true);
        Tube(neckS, new[] { new Vector3(0, 0.12f, 0.2f), new Vector3(0, 0.2f, 0.06f), new Vector3(0, 0.45f, -0.1f), new Vector3(0, 0.78f, -0.3f) }, t => 0.12f - 0.07f * t, hide, 24, 20, true);   // the crest, flowing back into the withers
        BallHi(neckS, new Vector3(0, -0.12f, -0.02f), 0.24f, hide, new Vector3(1.1f, 1.1f, 1));                  // the base of the neck, merging into the chest
        foreach (int sx in new[] { -1, 1 }) BallHi(neck, new Vector3(sx * 0.13f, -0.1f, 0.18f), 0.2f, hide, new Vector3(0.6f, 1.3f, 1));   // over the shoulder blades
        Tube(neckS, new[] { new Vector3(0, 0.02f, -0.15f), new Vector3(0, 0.3f, -0.3f), new Vector3(0, 0.62f, -0.42f) }, t => 0.05f - 0.02f * t, hide, 16, 12, true);   // the windpipe line under the throat
        for (int k = 0; k < 26; k++)   // the mane: locks off the crest falling over the right side, longer at the withers
        {
            float t = k / 25f, len = 0.2f - 0.07f * t + (k % 3) * 0.02f;
            var root = new Vector3(0.02f, 0.2f + 0.58f * t, 0.07f - 0.36f * t);
            var fall = new Vector3(0.07f + (k % 2) * 0.015f, -len, 0.03f);
            Tube(neck, new[] { root, root + new Vector3(0.05f, 0.01f, 0), root + fall * 0.6f + new Vector3(0.02f, 0, 0), root + fall }, u => 0.016f * (1 - 0.75f * u), hair, 10, 6, true);
        }
        // the head, on the poll: skull and long face angled down, cheeks, eyes, ears, forelock, muzzle
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 0.76f, -0.4f) };
        neck.AddChild(head);
        Inst(Lathe(new[] { new Vector2(0.001f, -0.6f), new Vector2(0.07f, -0.59f), new Vector2(0.085f, -0.5f), new Vector2(0.08f, -0.35f), new Vector2(0.1f, -0.15f),
            new Vector2(0.125f, 0f), new Vector2(0.115f, 0.08f), new Vector2(0.001f, 0.11f) }, 40, 1f, true), hide, head, Vector3.Zero, new Vector3(62, 0, 0), new Vector3(0.92f, 1, 0.82f));
        foreach (int sx in new[] { -1, 1 })
        {
            BallHi(head, new Vector3(sx * 0.075f, -0.09f, -0.02f), 0.1f, hide, new Vector3(0.45f, 1, 1));           // the cheek / jaw
            Ball(head, new Vector3(sx * 0.097f, 0.01f, -0.09f), 0.03f, dark, new Vector3(0.7f, 1, 1));            // the eyes: big, dark, wet
            Ball(head, new Vector3(sx * 0.103f, 0.02f, -0.1f), 0.007f, Solid(new Color(0.9f, 0.9f, 0.9f), 0.05f));
            Ball(head, new Vector3(sx * 0.093f, 0.035f, -0.085f), 0.032f, hideD, new Vector3(0.75f, 0.45f, 1.05f));  // the heavy upper lids
            Ball(head, new Vector3(sx * 0.09f, 0.075f, -0.06f), 0.03f, hideD, new Vector3(0.6f, 0.5f, 1));          // the hollow over the eye
            var ear = new Node3D { Position = new Vector3(sx * 0.06f, 0.12f, 0.04f), RotationDegrees = new Vector3(-20, sx * 15, sx * -18) };
            head.AddChild(ear);
            Inst(Lathe(new[] { new Vector2(0.03f, 0), new Vector2(0.035f, 0.05f), new Vector2(0.022f, 0.11f), new Vector2(0.001f, 0.15f) }, 20, 1f, true), hide, ear, Vector3.Zero, null, new Vector3(1, 1, 0.65f));
            Ball(ear, new Vector3(0, 0.06f, -0.012f), 0.022f, hideD, new Vector3(0.8f, 2, 0.5f));
            Ball(head, new Vector3(sx * 0.035f, -0.3f, -0.5f), 0.022f, dark, new Vector3(0.8f, 1.2f, 1));       // nostrils
        }
        BallHi(head, new Vector3(0, -0.29f, -0.49f), 0.09f, skinP, new Vector3(0.95f, 0.7f, 0.95f));               // the soft muzzle
        BallHi(head, new Vector3(0, -0.38f, -0.45f), 0.06f, skinP, new Vector3(1.1f, 0.5f, 0.9f));                  // the lower lip
        for (int k = 0; k < 6; k++)                                                                               // forelock
            Box(head, new Vector3(-0.03f + k * 0.012f, 0.07f, -0.08f), new Vector3(0.015f, 0.14f, 0.012f), hair, new Vector3(-70, 0, (k - 2.5f) * 5));
        // the halter: noseband, cheek straps, the crown strap behind the ears, rings
        Torus(head, new Vector3(0, -0.2f, -0.36f), 0.11f, 0.011f, strap, new Vector3(62 - 90, 0, 0)).Scale = new Vector3(0.95f, 1, 0.8f);
        foreach (int sx in new[] { -1, 1 })
        {
            Tube(head, new[] { new Vector3(sx * 0.11f, -0.17f, -0.3f), new Vector3(sx * 0.115f, -0.05f, -0.1f), new Vector3(sx * 0.1f, 0.06f, 0.05f), new Vector3(sx * 0.07f, 0.11f, 0.08f) }, _ => 0.01f, strap, 10, 6);
            Torus(head, new Vector3(sx * 0.115f, -0.17f, -0.3f), 0.018f, 0.004f, steel, new Vector3(0, 0, 90));
        }
        Tube(head, new[] { new Vector3(-0.07f, 0.11f, 0.08f), new Vector3(0, 0.14f, 0.09f), new Vector3(0.07f, 0.11f, 0.08f) }, _ => 0.01f, strap, 8, 6);
        Torus(head, new Vector3(0, -0.36f, -0.32f), 0.02f, 0.005f, steel, new Vector3(30, 0, 0));
        // the feeding tube: into the left nostril, taped twice up the cheek strap, then loose down the neck
        var tube = Solid(new Color(0.9f, 0.86f, 0.62f), 0.3f);
        Tube(head, new[] { new Vector3(-0.035f, -0.3f, -0.52f), new Vector3(-0.07f, -0.28f, -0.45f), new Vector3(-0.115f, -0.15f, -0.27f), new Vector3(-0.122f, -0.02f, -0.07f), new Vector3(-0.13f, -0.08f, 0.12f), new Vector3(-0.16f, -0.3f, 0.2f) }, _ => 0.006f, tube, 24, 6);
        foreach (var p in new[] { new Vector3(-0.123f, -0.12f, -0.22f), new Vector3(-0.126f, -0.03f, -0.08f) }) Box(head, p, new Vector3(0.006f, 0.035f, 0.03f), Solid(new Color(0.95f, 0.95f, 0.93f), 0.9f), new Vector3(-50, 0, 0));
        // legs, jointed so it can lie down like a horse (user 2026-12-13): "Leg{i}" turns at the shoulder / hip, its child
        // "Leg{i}Low" at the knee / hock, and that one's child "Leg{i}Pas" at the fetlock. Front: elbow, forearm muscle,
        // knee, cannon, fetlock; hind: stifle, gaskin, hock (the point sticking back), cannon. Chestnuts on the insides,
        // feathering over the coronet, a hoof with its coronet band.
        int li = 0;
        foreach (var (x, z, hind) in new[] { (-0.16f, -0.6f, false), (0.16f, -0.6f, false), (-0.17f, 0.64f, true), (0.17f, 0.64f, true) })
        {
            int idx = li++;
            float inner = x < 0 ? 1 : -1;   // toward the other leg
            var leg = new Node3D { Name = "Leg" + idx, Position = new Vector3(x, -0.1f, z) };
            body.AddChild(leg);
            Vector3[] pts = hind
                ? new[] { Vector3.Zero, new Vector3(0, -0.3f, -0.08f), new Vector3(0, -0.55f, 0.06f), new Vector3(0, -0.68f, 0.14f), new Vector3(0, -0.98f, 0.1f), new Vector3(0, -1.08f, 0.08f), new Vector3(0, -1.24f, 0.03f) }
                : new[] { Vector3.Zero, new Vector3(0, -0.22f, 0.02f), new Vector3(0, -0.52f, 0), new Vector3(0, -0.62f, 0), new Vector3(0, -0.98f, 0.01f), new Vector3(0, -1.08f, -0.01f), new Vector3(0, -1.24f, -0.06f) };
            float[] rad = hind ? new[] { 0.16f, 0.12f, 0.075f, 0.05f, 0.036f, 0.04f, 0.034f } : new[] { 0.13f, 0.08f, 0.055f, 0.05f, 0.036f, 0.04f, 0.034f };
            System.Func<float, float> Seg(int i0, int i1) => t => { float f = i0 + t * (i1 - i0); int a = Mathf.Min((int)f, rad.Length - 2); return Mathf.Lerp(rad[a], rad[a + 1], Mathf.SmoothStep(0, 1, f - a)); };
            // upper: shoulder / hip down to the knee / hock
            Tube(leg, new[] { pts[0], pts[1], pts[2], pts[3] }, Seg(0, 3), hide, 40, 24, true);
            if (hind) BallHi(leg, pts[1] + new Vector3(0, -0.06f, 0.04f), 0.085f, hide, new Vector3(0.75f, 1.5f, 0.9f));     // the gaskin
            else BallHi(leg, pts[1] + new Vector3(0, -0.07f, -0.01f), 0.06f, hide, new Vector3(0.85f, 1.7f, 0.95f));          // the forearm muscle
            BallHi(leg, (hind ? pts[2].Lerp(pts[3], 0.6f) : pts[2].Lerp(pts[3], 0.2f)) + new Vector3(inner * (hind ? 0.04f : 0.045f), 0, 0), 0.016f, hideD, new Vector3(0.5f, 1.4f, 1));   // the chestnut
            // lower: knee / hock to the fetlock
            var low = new Node3D { Name = $"Leg{idx}Low", Position = pts[3] };
            leg.AddChild(low);
            BallHi(low, hind ? new Vector3(0, 0, 0.03f) : Vector3.Zero, hind ? 0.048f : 0.05f, hide, new Vector3(0.85f, 1.15f, 0.95f));   // the knee / hock: covers the joint as it bends
            if (hind) BallHi(low, new Vector3(0, 0.02f, 0.06f), 0.028f, hide, new Vector3(0.8f, 1.3f, 1));                                  // the point of the hock
            Tube(low, new[] { Vector3.Zero, pts[4] - pts[3], pts[5] - pts[3] }, Seg(3, 5), hide, 24, 20, true);
            // pastern and hoof
            var pas = new Node3D { Name = $"Leg{idx}Pas", Position = pts[5] - pts[3] };
            low.AddChild(pas);
            BallHi(pas, Vector3.Zero, 0.042f, hideD, new Vector3(0.9f, 1.1f, 1.05f));                                                       // fetlock
            var toe = pts[6] - pts[5];
            Tube(pas, new[] { Vector3.Zero, toe * 0.5f, toe }, Seg(5, 6), hideD, 10, 16, true);
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.Tau / 10;
                Box(pas, toe + new Vector3(Mathf.Cos(a) * 0.036f, 0.125f, Mathf.Sin(a) * 0.036f), new Vector3(0.014f, 0.055f, 0.011f), hair, new Vector3(0, -Mathf.RadToDeg(a), 14));
            }
            Torus(pas, toe + new Vector3(0, 0.108f, -0.012f), 0.043f, 0.008f, hideD, new Vector3(-8, 0, 0));                                  // the coronet band
            Inst(Lathe(new[] { new Vector2(0.001f, -0.045f), new Vector2(0.06f, -0.045f), new Vector2(0.062f, -0.03f), new Vector2(0.05f, 0.04f), new Vector2(0.043f, 0.045f), new Vector2(0.001f, 0.045f) }, 24, 1f, true),
                hoof, pas, toe + new Vector3(0, 0.067f, -0.02f), new Vector3(-8, 0, 0), new Vector3(1, 1, 1.1f));   // base on the floor when standing
        }
        // tail: the dock, then long hair to the hocks, a few loose strands
        var tail = new Node3D { Name = "Tail", Position = new Vector3(0, 0.24f, 0.88f) };
        body.AddChild(tail);
        // the dock: from inside the croup, out and arching down - thick at the root, carried on the topline's curve
        Tube(tail, new[] { new Vector3(0, 0.0f, -0.12f), Vector3.Zero, new Vector3(0, -0.02f, 0.1f), new Vector3(0, -0.12f, 0.18f), new Vector3(0, -0.28f, 0.2f) }, t => 0.085f - 0.045f * t, hide, 30, 20, true);
        // the hair: long locks off the whole dock, fanning a little, hanging to the hocks, swinging out at the ends
        var rng = new System.Random(42);
        for (int k = 0; k < 26; k++)
        {
            float u = (float)rng.NextDouble();
            var root = new Vector3(0, -0.02f - 0.24f * u, 0.12f + 0.08f * u) + new Vector3((float)(rng.NextDouble() - 0.5) * 0.06f, 0, 0.02f);
            float ox = (float)(rng.NextDouble() - 0.5) * 0.16f, len = 0.75f + (float)rng.NextDouble() * 0.2f - 0.25f * u;
            Tube(tail, new[] { root, root + new Vector3(ox * 0.3f, -0.05f, 0.07f), root + new Vector3(ox * 0.8f, -len * 0.5f, 0.1f), root + new Vector3(ox * 1.2f, -len, 0.06f) }, t => 0.024f * (1 - 0.75f * t), hair, 18, 8, true);
        }
    }

    /// <summary>A grey plastic case with a red cross, latched: the paddock's euthanasia kit.</summary>
    static void Kit042(Node3D r)
    {
        var grey = Solid(new Color(0.36f, 0.38f, 0.4f), 0.6f);
        Inst(RoundBox(new Vector3(0.26f, 0.08f, 0.18f), 0.012f), grey, r, new Vector3(0, 0.04f, 0));
        var red = Solid(new Color(0.7f, 0.08f, 0.07f), 0.6f);
        Box(r, new Vector3(0, 0.0815f, 0), new Vector3(0.08f, 0.002f, 0.025f), red);
        Box(r, new Vector3(0, 0.0815f, 0), new Vector3(0.025f, 0.002f, 0.08f), red);
        var steel = Steel(new Color(0.6f, 0.6f, 0.62f));
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(s * 0.08f, 0.05f, -0.092f), new Vector3(0.025f, 0.02f, 0.006f), steel);
    }

    /// <summary>The Medical Bag (user 2026-12-14): a red nylon duffel with a white cross panel, a zip along the
    /// top, carry straps and end pockets. Holds up to three first aid kits.</summary>
    static void MedBag(Node3D r)
    {
        var red = Solid(new Color(0.62f, 0.07f, 0.06f), 0.85f);
        var dark = Solid(new Color(0.12f, 0.12f, 0.13f), 0.8f);
        var white = Solid(new Color(0.9f, 0.9f, 0.88f), 0.8f);
        Inst(RoundBox(new Vector3(0.24f, 0.15f, 0.36f), 0.035f), red, r, new Vector3(0, 0.075f, 0));
        // the cross on each side
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * 0.1215f, 0.08f, 0), new Vector3(0.003f, 0.09f, 0.09f), white);
            Box(r, new Vector3(s * 0.1235f, 0.08f, 0), new Vector3(0.002f, 0.022f, 0.07f), red);
            Box(r, new Vector3(s * 0.1235f, 0.08f, 0), new Vector3(0.002f, 0.07f, 0.022f), red);
        }
        // zip and its pull along the top
        Box(r, new Vector3(0, 0.1505f, 0), new Vector3(0.012f, 0.003f, 0.3f), dark);
        Box(r, new Vector3(0.012f, 0.153f, 0.11f), new Vector3(0.01f, 0.004f, 0.025f), Steel(new Color(0.65f, 0.65f, 0.67f)));
        // end pockets
        foreach (int s in new[] { -1, 1 })
            Inst(RoundBox(new Vector3(0.16f, 0.09f, 0.03f), 0.012f), red, r, new Vector3(0, 0.06f, s * 0.188f));
        // carry straps arching over the top
        foreach (int s in new[] { -1, 1 })
        {
            foreach (int e in new[] { -1, 1 })
                Box(r, new Vector3(s * 0.05f, 0.165f, e * 0.07f), new Vector3(0.022f, 0.03f, 0.008f), dark);
            Box(r, new Vector3(s * 0.05f, 0.18f, 0), new Vector3(0.022f, 0.006f, 0.14f), dark);
        }
    }

    /// <summary>A 1960s turntable: walnut plinth, silver platter, tone arm. "Platter" spins; "Arm" swings.</summary>
    static void Turntable043(Node3D r)
    {
        var walnut = Solid(new Color(0.3f, 0.18f, 0.1f), 0.6f);
        Inst(RoundBox(new Vector3(0.44f, 0.09f, 0.36f), 0.01f), walnut, r, new Vector3(0, 0.045f, 0));
        var platter = new Node3D { Name = "Platter", Position = new Vector3(-0.04f, 0.1f, 0) };
        r.AddChild(platter);
        Cyl(platter, Vector3.Zero, 0.15f, 0.018f, Steel(new Color(0.7f, 0.7f, 0.72f)), null, 32);
        Cyl(platter, new Vector3(0, 0.011f, 0), 0.145f, 0.008f, Solid(new Color(0.08f, 0.08f, 0.08f), 0.9f), null, 32);  // rubber mat
        Cyl(platter, new Vector3(0, 0.02f, 0), 0.004f, 0.02f, Steel(new Color(0.8f, 0.8f, 0.8f)), null, 8);
        var arm = new Node3D { Name = "Arm", Position = new Vector3(0.16f, 0.12f, -0.12f) };
        r.AddChild(arm);
        Cyl(arm, new Vector3(0, -0.015f, 0), 0.018f, 0.03f, Steel(new Color(0.5f, 0.5f, 0.52f)), null, 12);
        Cyl(arm, new Vector3(0, 0.002f, 0.11f), 0.004f, 0.22f, Steel(new Color(0.78f, 0.78f, 0.8f)), new Vector3(90, 0, 0), 8);
        Box(arm, new Vector3(0, -0.004f, 0.225f), new Vector3(0.016f, 0.01f, 0.03f), Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f));
        Box(arm, new Vector3(0, 0.004f, -0.03f), new Vector3(0.03f, 0.022f, 0.03f), Steel(new Color(0.45f, 0.45f, 0.47f)));   // counterweight
        foreach (int s in new[] { -1, 1 }) Cyl(r, new Vector3(0.16f + s * 0.02f, 0.092f, 0.13f), 0.008f, 0.006f, Steel(new Color(0.75f, 0.75f, 0.75f)), null, 10);
    }

    /// <summary>SCP-043: a white double album in a gatefold sleeve lying open a little, the band's name embossed white on
    /// white (barely there), the edition number stamped in grey in the corner, one black disc half out of its inner
    /// sleeve with fine grooves and a plain label.</summary>
    static void Record043(Node3D r)
    {
        var white = Solid(new Color(0.94f, 0.93f, 0.9f), 0.8f);
        var shade = Solid(new Color(0.86f, 0.85f, 0.82f), 0.8f);
        // the gatefold: the back half flat, the front half lifted a few degrees about the spine (+x edge)
        Box(r, new Vector3(0, 0.003f, 0), new Vector3(0.31f, 0.005f, 0.31f), white);
        var lid = new Node3D { Position = new Vector3(0.155f, 0.007f, 0), RotationDegrees = new Vector3(0, 0, -6) };
        r.AddChild(lid);
        Box(lid, new Vector3(-0.155f, 0.003f, 0), new Vector3(0.31f, 0.005f, 0.31f), white);
        Box(lid, new Vector3(-0.2f, 0.0058f, 0.06f), new Vector3(0.09f, 0.0008f, 0.014f), shade, new Vector3(0, 0, 0));   // the embossed title, white on white
        Box(lid, new Vector3(-0.06f, 0.0058f, -0.12f), new Vector3(0.06f, 0.0008f, 0.01f), Solid(new Color(0.55f, 0.55f, 0.55f), 0.8f));   // the edition number
        Box(r, new Vector3(0.157f, 0.005f, 0), new Vector3(0.006f, 0.008f, 0.31f), shade);   // the spine
        // one disc half out on the -x side: grooves, a plain label, the spindle hole
        var disc = new Node3D { Position = new Vector3(-0.1f, 0.0072f, 0) };
        r.AddChild(disc);
        Cyl(disc, Vector3.Zero, 0.15f, 0.0016f, Solid(new Color(0.03f, 0.03f, 0.03f), 0.3f), null, 40);
        for (int k = 0; k < 8; k++) Torus(disc, new Vector3(0, 0.0009f, 0), 0.06f + k * 0.011f, 0.0006f, Solid(new Color(0.09f, 0.09f, 0.09f), 0.2f));
        Cyl(disc, new Vector3(0, 0.0011f, 0), 0.045f, 0.0008f, Solid(new Color(0.2f, 0.45f, 0.22f), 0.6f), null, 24);
        Cyl(disc, new Vector3(0, 0.0013f, 0), 0.0035f, 0.0012f, Solid(new Color(0.01f, 0.01f, 0.01f), 0.5f), null, 10);
        // the inner paper sleeve it's half out of
        Box(r, new Vector3(0.03f, 0.0062f, 0), new Vector3(0.24f, 0.0008f, 0.3f), Solid(new Color(0.97f, 0.97f, 0.95f), 0.9f));
    }

    /// <summary>SCP-044: a WWII railway howitzer, cut down to fit the bay (still ~13 m). Muzzle toward -z. Named parts:
    /// "Cover" (the muzzle cover, hinged at the top of the muzzle: rotate about x to lift it; "CoverLug" is where the winch
    /// cable hooks on), "Breech" (the loading door, hinged on its +x edge: rotate about y to swing it out).
    /// Riveted carriage on two bogies with axleboxes, buffers at both ends, walkways with railings along the sides, the
    /// cradle with trunnions and toothed elevating arcs, recuperator cylinders over the barrel, a loading platform at the
    /// breech with a railing and a ladder fixed to it.</summary>
    static void Cannon044(Node3D r)
    {
        var gun = Solid(new Color(0.24f, 0.26f, 0.22f), 0.75f, 0.35f);   // field grey-green, worn
        var gunL = Solid(new Color(0.3f, 0.32f, 0.27f), 0.75f, 0.35f);
        var dark = Solid(new Color(0.1f, 0.1f, 0.1f), 0.7f, 0.4f);
        var rust = Solid(new Color(0.35f, 0.2f, 0.12f), 0.9f);
        var steel = Steel(new Color(0.55f, 0.55f, 0.55f));
        // carriage: two long girders on the bogies, the deck, rivet rows along the girders
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * 0.9f, 0.85f, 0.5f), new Vector3(0.35f, 0.7f, 8.94f), gun);
            for (int k = 0; k < 44; k++)
                foreach (float y in new[] { 0.6f, 1.1f })
                    Ball(r, new Vector3(s * 1.08f, y, -3.8f + k * 0.2f), 0.016f, gunL);
        }
        Box(r, new Vector3(0, 1.25f, 0.5f), new Vector3(2.2f, 0.25f, 9f), gun);
        // bogies: wheels, axles, axleboxes and leaf springs on the frames
        for (int i = 0; i < 6; i++)
        {
            float z = -3.2f + i * 1.45f;
            Cyl(r, new Vector3(0, 0.45f, z), 0.06f, 1.66f, dark, new Vector3(0, 0, 90), 10);
            foreach (int s in new[] { -1, 1 })
            {
                Cyl(r, new Vector3(s * 0.75f, 0.45f, z), 0.42f, 0.12f, dark, new Vector3(0, 0, 90), 24);
                Cyl(r, new Vector3(s * 0.75f, 0.45f, z), 0.44f, 0.04f, steel, new Vector3(0, 0, 90), 24);   // the tyre and flange
                Box(r, new Vector3(s * 1.0f, 0.45f, z), new Vector3(0.14f, 0.24f, 0.2f), gun);              // axlebox
                for (int l = 0; l < 3; l++) Box(r, new Vector3(s * 1.0f, 0.62f + l * 0.03f, z), new Vector3(0.1f, 0.025f, 0.6f - l * 0.12f), dark);
            }
        }
        // buffers and couplers at both ends
        foreach (int e in new[] { -1, 1 })
        {
            float z = 0.5f + e * 4.5f;
            Box(r, new Vector3(0, 1.0f, z), new Vector3(2.3f, 0.35f, 0.12f), gun);
            foreach (int s in new[] { -1, 1 })
            {
                Cyl(r, new Vector3(s * 0.8f, 1.0f, z + e * 0.2f), 0.07f, 0.32f, steel, new Vector3(90, 0, 0), 12);
                Cyl(r, new Vector3(s * 0.8f, 1.0f, z + e * 0.37f), 0.18f, 0.04f, steel, new Vector3(90, 0, 0), 18);
            }
            Box(r, new Vector3(0, 0.9f, z + e * 0.2f), new Vector3(0.12f, 0.12f, 0.35f), dark);
        }
        // walkways along both sides with stanchions and a rail
        foreach (int s in new[] { -1, 1 })
        {
            float z1 = s < 0 ? 4.2f : 4.8f;   // -x: ends before the ladder, which would otherwise pass through the grating
            Box(r, new Vector3(s * 1.3f, 1.3f, (-3.8f + z1) / 2), new Vector3(0.5f, 0.04f, z1 + 3.8f), Solid(new Color(0.2f, 0.21f, 0.2f), 0.8f, 0.4f));
            int posts = s < 0 ? 8 : 9;
            for (int k = 0; k < posts; k++) Cyl(r, new Vector3(s * 1.52f, 1.75f, -3.5f + k * 1.0f), 0.018f, 0.9f, steel, null, 8);
            float rz1 = s < 0 ? 3.5f : 4.5f;
            Cyl(r, new Vector3(s * 1.52f, 2.2f, (rz1 - 3.5f) / 2), 0.02f, rz1 + 3.5f, steel, new Vector3(90, 0, 0), 8);
            Cyl(r, new Vector3(s * 1.52f, 1.75f, (rz1 - 3.5f) / 2), 0.015f, rz1 + 3.5f, steel, new Vector3(90, 0, 0), 8);
        }
        // the cradle with trunnions and the toothed elevating arcs
        Box(r, new Vector3(0, 1.85f, 1.6f), new Vector3(1.9f, 1.0f, 3.2f), gun);
        foreach (int s in new[] { -1, 1 })
        {
            Cyl(r, new Vector3(s * 1.0f, 2.25f, 1.0f), 0.22f, 0.15f, gunL, new Vector3(0, 0, 90), 18);
            var arc = new Node3D { Position = new Vector3(s * 0.98f, 2.25f, 1.0f) };
            r.AddChild(arc);
            for (int k = 0; k < 14; k++)
            {
                float a = Mathf.DegToRad(-20 + k * 6);
                var p = new Vector3(0, -Mathf.Cos(a) * 0.95f, Mathf.Sin(a) * 0.95f);
                Box(arc, p, new Vector3(0.05f, 0.12f, 0.08f), gun, new Vector3(-Mathf.RadToDeg(a), 0, 0));
                Box(arc, p * 1.08f, new Vector3(0.04f, 0.03f, 0.035f), dark, new Vector3(-Mathf.RadToDeg(a), 0, 0));
            }
            Torus(r, new Vector3(s * 1.0f, 1.9f, 2.6f), 0.3f, 0.03f, dark, new Vector3(0, 0, 90));   // hand wheels
            for (int k = 0; k < 4; k++) Box(r, new Vector3(s * 1.0f, 1.9f, 2.6f), new Vector3(0.02f, 0.58f, 0.03f), dark, new Vector3(k * 45, 0, 0));
        }
        // the barrel: breech ring, the long tube with its hoops, the muzzle swell
        Inst(Lathe(new[] { new Vector2(0.001f, -0.6f), new Vector2(0.75f, -0.6f), new Vector2(0.75f, 0.6f), new Vector2(0.4f, 0.6f), new Vector2(0.4f, 0.55f), new Vector2(0.34f, 0.5f), new Vector2(0.34f, -0.35f), new Vector2(0.001f, -0.35f) }, 28),
            gun, r, new Vector3(0, 2.25f, 3.6f), new Vector3(90, 0, 0));   // the breech ring, hollow: a chamfered mouth and the chamber behind the door
        Cyl(r, new Vector3(0, 2.25f, 3.255f), 0.335f, 0.006f, Solid(new Color(0.02f, 0.02f, 0.02f), 1f), new Vector3(90, 0, 0), 20);   // the dark of the bore at the chamber's end
        Cyl(r, new Vector3(0, 2.25f, -2.4f), 0.55f, 11f, gun, new Vector3(90, 0, 0), 28, 0.42f);
        for (int i = 0; i < 4; i++) Torus(r, new Vector3(0, 2.25f, 1.0f - i * 2.6f), 0.55f - i * 0.03f, 0.05f, dark, new Vector3(90, 0, 0));
        Cyl(r, new Vector3(0, 2.25f, -7.56f), 0.6f, 0.72f, gun, new Vector3(90, 0, 0), 28, 0.56f);    // the muzzle swell
        Cyl(r, new Vector3(0, 2.25f, -7.925f), 0.34f, 0.006f, Solid(new Color(0.02f, 0.02f, 0.02f), 1f), new Vector3(90, 0, 0), 20);   // the bore
        // recuperator cylinders over the barrel and the cradle
        foreach (int s in new[] { -1, 1 })
        {
            Cyl(r, new Vector3(s * 0.3f, 2.95f, 0.6f), 0.16f, 4.2f, gunL, new Vector3(90, 0, 0), 16);
            Box(r, new Vector3(s * 0.3f, 2.75f, -1.3f), new Vector3(0.12f, 0.3f, 0.2f), gun);
        }
        // the muzzle cover on its hinge at the top of the muzzle, a lug for the winch cable
        var hinge = new Node3D { Name = "Cover", Position = new Vector3(0, 2.25f + 0.6f, -7.93f) };
        r.AddChild(hinge);
        Cyl(hinge, new Vector3(0, 0.02f, 0.02f), 0.035f, 0.35f, dark, new Vector3(0, 0, 90), 10);
        Cyl(hinge, new Vector3(0, -0.6f, -0.045f), 0.62f, 0.08f, Solid(new Color(0.42f, 0.38f, 0.3f), 0.95f), new Vector3(90, 0, 0), 28);   // canvas over a frame
        Torus(hinge, new Vector3(0, -0.6f, -0.015f), 0.6f, 0.025f, rust, new Vector3(90, 0, 0));
        Box(hinge, new Vector3(0, -0.6f, -0.093f), new Vector3(1.0f, 0.06f, 0.025f), rust);
        Box(hinge, new Vector3(0, -0.6f, -0.09f), new Vector3(0.06f, 1.0f, 0.025f), rust);
        Box(hinge, new Vector3(0, -0.15f, -0.113f), new Vector3(0.07f, 0.08f, 0.065f), dark);
        foreach (int sx in new[] { -1, 1 }) Box(hinge, new Vector3(sx * 0.15f, -0.28f, -0.095f), new Vector3(0.05f, 0.56f, 0.02f), dark);   // the hinge straps
        hinge.AddChild(new Node3D { Name = "CoverLug", Position = new Vector3(0, -0.15f, -0.14f) });
        // the breech door, hinged on its +x edge
        var breech = new Node3D { Name = "Breech", Position = new Vector3(0.6f, 2.25f, 4.22f) };
        r.AddChild(breech);
        Cyl(breech, new Vector3(-0.6f, 0, 0), 0.58f, 0.1f, dark, new Vector3(90, 0, 0), 24);
        // the handle on the free edge, away from the hinge (user 2026-12-13: it was beside the hinge), on two standoffs
        Box(breech, new Vector3(-1.0f, 0, 0.1f), new Vector3(0.05f, 0.36f, 0.05f), rust);
        foreach (float y in new[] { -0.15f, 0.15f }) Box(breech, new Vector3(-1.0f, y, 0.065f), new Vector3(0.04f, 0.04f, 0.04f), rust);
        foreach (float y in new[] { -0.3f, 0.3f }) Cyl(breech, new Vector3(0.02f, y, 0), 0.05f, 0.14f, steel, null, 10);   // the hinge knuckles
        // the loading platform behind the breech: deck plate, railing, and a ladder fixed to its -x edge
        Box(r, new Vector3(0, 1.4f, 4.6f), new Vector3(2.14f, 0.06f, 1.0f), dark);
        Box(r, new Vector3(0, 0.75f, 5.08f), new Vector3(2.2f, 1.3f, 0.05f), dark);
        foreach (int s in new[] { 1 }) { Cyl(r, new Vector3(s * 1.05f, 1.9f, 4.6f), 0.018f, 1.0f, steel, null, 8); Cyl(r, new Vector3(s * 1.05f, 2.4f, 4.6f), 0.02f, 1.0f, steel, new Vector3(90, 0, 0), 8); }
        Cyl(r, new Vector3(0.0f, 2.4f, 5.08f), 0.02f, 2.1f, steel, new Vector3(0, 0, 90), 8);
        foreach (float x in new[] { -1.04f, 0f, 1.04f }) Cyl(r, new Vector3(x, 1.9f, 5.08f), 0.018f, 1.0f, steel, null, 8);
        // ladder: two stiles from the floor up to the deck edge (leaning out 0.3 m at the foot), rungs, hooks over the deck
        var top = new Vector3(-1.09f, 1.43f, 4.6f);
        var foot = new Vector3(-1.4f, 0.0f, 4.6f);
        var lad = new Node3D { Position = (top + foot) / 2 };
        r.AddChild(lad);
        float len = top.DistanceTo(foot);
        lad.RotationDegrees = new Vector3(0, 0, -Mathf.RadToDeg(Mathf.Atan2(top.X - foot.X, top.Y - foot.Y)));
        foreach (int s in new[] { -1, 1 }) Box(lad, new Vector3(0, 0.1f, s * 0.22f), new Vector3(0.05f, len + 0.2f, 0.04f), steel);
        for (int k = 0; k < 5; k++) Cyl(lad, new Vector3(0, -len / 2 + 0.28f + k * 0.3f, 0), 0.016f, 0.44f, steel, new Vector3(90, 0, 0), 8);
        foreach (int s in new[] { -1, 1 }) Box(r, top + new Vector3(0.06f, 0.05f, s * 0.22f), new Vector3(0.14f, 0.03f, 0.04f), steel);   // the hooks over the deck lip
        foreach (int s in new[] { -1, 1 }) Box(r, foot + new Vector3(0, 0.01f, s * 0.22f), new Vector3(0.08f, 0.02f, 0.06f), Rubber);      // rubber feet
    }

    /// <summary>SCP-046's cutting: a holly bush in a big planter, berries red, runners of grass crawling out over the rim.</summary>
    /// <summary>A holly leaf in its own space: stalk at the origin, the blade 1 long along +z, ~0.5 wide, with spines
    /// along each edge that alternately curl up and down (holly's wavy margin) and a raised midrib. Triangles.</summary>
    public static List<Vector3> HollyLeafTris()
    {
        const int N = 14;                     // points along each edge
        var tris = new List<Vector3>();
        Vector3 Mid(int i) { float u = i / (float)N; return new Vector3(0, 0.04f * Mathf.Sin(u * Mathf.Pi), u); }
        Vector3 Edge(int i, int side)
        {
            float u = i / (float)N;
            float w = 0.26f * Mathf.Pow(Mathf.Sin(u * Mathf.Pi), 0.7f);
            bool spine = i % 2 == 1 && i > 0 && i < N;
            if (spine) w *= 1.28f; else if (i > 0 && i < N) w *= 0.86f;   // the spine tips, the notches between them
            float wave = (spine ? 0.07f : 0.02f) * ((i / 2) % 2 == 0 ? 1 : -1);
            return new Vector3(side * w, -0.05f * w / 0.26f + wave, u + (spine ? 0.025f : 0));
        }
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < N; i++)
            {
                var m0 = Mid(i); var m1 = Mid(i + 1); var e0 = Edge(i, side); var e1 = Edge(i + 1, side);
                if (side > 0) { tris.Add(m0); tris.Add(e0); tris.Add(e1); tris.Add(m0); tris.Add(e1); tris.Add(m1); }
                else { tris.Add(m0); tris.Add(e1); tris.Add(e0); tris.Add(m0); tris.Add(m1); tris.Add(e1); }
            }
        return tris;
    }

    /// <summary>A grass blade: a narrow strip 1 tall along +y, tapering to a point and arching over toward +z.</summary>
    public static List<Vector3> BladeTris()
    {
        var tris = new List<Vector3>();
        const int N = 5;
        Vector3 P(int i, int side) { float u = i / (float)N; return new Vector3(side * 0.035f * (1 - u), u, 0.35f * u * u); }
        for (int i = 0; i < N; i++)
        {
            tris.Add(P(i, -1)); tris.Add(P(i, 1)); tris.Add(P(i + 1, 1));
            tris.Add(P(i, -1)); tris.Add(P(i + 1, 1)); tris.Add(P(i + 1, -1));
        }
        return tris;
    }

    /// <summary>Many copies of a small triangle shape merged into one mesh (hundreds of leaves as one draw).</summary>
    public static MeshInstance3D MergeShapes(Node3D parent, List<Vector3> tris, List<Transform3D> xf, Material mat)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // a shape's tip triangles are zero-area (both edges meet at the point): left out, as GenerateNormals warns once per
        // such triangle with a full backtrace (8,448 of them per load cost SCP-046's room a minute)
        var ok = new bool[tris.Count / 3];
        for (int t = 0; t < ok.Length; t++) ok[t] = (tris[t * 3 + 1] - tris[t * 3]).Cross(tris[t * 3 + 2] - tris[t * 3]).LengthSquared() > 1e-12f;
        foreach (var x in xf)
            for (int t = 0; t < ok.Length; t++)
            {
                if (!ok[t]) continue;
                for (int k = 0; k < 3; k++) { var v = tris[t * 3 + k]; st.SetUV(new Vector2(v.X + 0.5f, v.Z)); st.AddVertex(x * v); }
            }
        st.GenerateNormals();
        return Inst(Keep(st), mat, parent);
    }

    /// <summary>A double-sided copy of a material (for leaves and blades, seen from both sides).</summary>
    public static StandardMaterial3D TwoSided(StandardMaterial3D m)
    {
        var d = (StandardMaterial3D)m.Duplicate();
        d.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        return d;
    }

    /// <summary>SCP-046: a potted holly (Ilex). Smooth bark trunk and forking limbs, twigs out to sprays of spiny, glossy,
    /// wavy-edged leaves (dark old growth, lighter new tips) with berry clusters, and grass runners spilling over the pot's
    /// rim and off across the floor, blades sprouting along them. (user 2026-12-13: "model the vines and scp-046 more")</summary>
    static void Holly046(Node3D r)
    {
        var pot = Solid(new Color(0.45f, 0.3f, 0.22f), 0.95f);
        Inst(Lathe(new[] { new Vector2(0.001f, 0f), new Vector2(0.5f, 0f), new Vector2(0.62f, 0.6f), new Vector2(0.66f, 0.66f), new Vector2(0.6f, 0.66f), new Vector2(0.56f, 0.58f), new Vector2(0.001f, 0.58f) }, 40), pot, r);
        var soil = Solid(new Color(0.15f, 0.1f, 0.07f), 1f);
        Cyl(r, new Vector3(0, 0.6f, 0), 0.57f, 0.02f, soil, null, 40);
        var bark = Solid(new Color(0.36f, 0.32f, 0.26f), 0.9f);
        var leaf = TwoSided(Solid(new Color(0.07f, 0.24f, 0.09f), 0.25f));    // holly leaves are glossy
        var leaf2 = TwoSided(Solid(new Color(0.16f, 0.36f, 0.13f), 0.3f));   // the new growth, lighter
        var berry = Solid(new Color(0.75f, 0.04f, 0.05f), 0.2f);
        var rng = new System.Random(46);
        float R() => (float)rng.NextDouble();
        var shape = HollyLeafTris();
        var darkXf = new List<Transform3D>(); var lightXf = new List<Transform3D>();
        // surface roots over the soil, then the trunk
        for (int k = 0; k < 5; k++)
        {
            float a = k * Mathf.Tau / 5 + R() * 0.6f;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Tube(r, new[] { new Vector3(0, 0.66f, 0) + d * 0.04f, d * 0.18f + Vector3.Up * 0.615f, d * 0.34f + Vector3.Up * 0.605f }, t => 0.03f - 0.022f * t, bark, 12, 8, true);
        }
        Tube(r, new[] { new Vector3(0, 0.58f, 0), new Vector3(0.03f, 0.9f, -0.02f), new Vector3(-0.01f, 1.1f, 0.01f), new Vector3(0, 1.2f, 0) }, t => 0.075f - 0.03f * t, bark, 20, 16, true);
        for (int b = 0; b < 11; b++)
        {
            float a = b * Mathf.Tau / 11 + R() * 0.5f;
            float lift = 1.0f + R() * 0.9f;
            float reach = 0.35f + R() * 0.3f;
            var top = new Vector3(Mathf.Cos(a) * reach, lift, Mathf.Sin(a) * reach);
            var from = new Vector3(0, 0.75f + (b % 4) * 0.12f, 0);
            var mid = new Vector3(top.X * 0.5f, (from.Y + top.Y) / 2 + 0.05f, top.Z * 0.5f) + new Vector3(R() - 0.5f, 0, R() - 0.5f) * 0.08f;
            Tube(r, new[] { from, mid, top }, t => 0.036f - 0.024f * t, bark, 14, 10, true);
            for (int k = 0; k < 16; k++)
            {
                var on = (k < 8 ? from.Lerp(mid, 0.4f + k * 0.075f) : mid.Lerp(top, (k - 8) / 8f));
                var c = from.Lerp(top, 0.35f + k * 0.045f) + new Vector3(R() - 0.5f, R() * 0.45f - 0.15f, R() - 0.5f) * 0.42f;
                c.Y = Mathf.Max(c.Y, 0.85f);
                // a twig from the limb out to the spray
                if (k % 2 == 0) Tube(r, new[] { on, on.Lerp(c, 0.5f) + Vector3.Up * 0.03f, c }, t => 0.009f - 0.005f * t, bark, 6, 5, true);
                // the spray: leaves set alternately along the twig's end, each tilted off it, pointing outward
                var outDir = (c - new Vector3(0, c.Y, 0)).Normalized();
                for (int q = 0; q < 6; q++)
                {
                    float sz = 0.07f + R() * 0.04f;
                    var at = c + new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * 0.14f;
                    var dir = (outDir + new Vector3(R() - 0.5f, R() * 0.9f - 0.3f, R() - 0.5f) * 1.6f).Normalized();
                    var basis = Basis.LookingAt(-dir, Vector3.Up) * new Basis(Vector3.Forward, R() * 1.4f - 0.7f);   // +z of the leaf along dir, rolled a little
                    (R() < 0.25f ? lightXf : darkXf).Add(new Transform3D(basis.Scaled(Vector3.One * sz), at));
                }
                if (rng.Next(3) == 0)
                    for (int q = 0; q < 1 + rng.Next(4); q++)   // berries come in little clusters, on short stalks
                        BallHi(r, c + new Vector3(0.05f + q * 0.02f, 0.07f - q * 0.015f, 0.02f + (q % 2) * 0.02f), 0.017f, berry);
            }
        }
        MergeShapes(r, shape, darkXf, leaf);
        MergeShapes(r, shape, lightXf, leaf2);
        // the grass runners, spilling over the rim and down the side and out across the floor, blades along them
        var grass = Solid(new Color(0.25f, 0.35f, 0.12f), 0.9f);
        var blade = TwoSided(Solid(new Color(0.3f, 0.45f, 0.14f), 0.85f));
        var blades = new List<Transform3D>();
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12 + R() * 0.3f;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var side = d.Cross(Vector3.Up);
            float far = 0.9f + R() * 0.6f;
            var pts = new[] { d * 0.4f + Vector3.Up * 0.62f, d * 0.66f + Vector3.Up * 0.69f, d * 0.71f + Vector3.Up * 0.3f, d * 0.8f + Vector3.Up * 0.015f + side * (R() - 0.5f) * 0.2f, d * far + Vector3.Up * 0.012f + side * (R() - 0.5f) * 0.3f };
            Tube(r, pts, t => 0.011f - 0.005f * t, grass, 24, 8, true);
            for (int k = 0; k < 7; k++)   // tufts where it has rooted
            {
                var at = pts[2 + k % 3].Lerp(pts[Mathf.Min(3 + k % 3, 4)], R());
                if (at.Y > 0.1f) continue;
                for (int q = 0; q < 4; q++)
                    blades.Add(new Transform3D(new Basis(Vector3.Up, R() * Mathf.Tau).Scaled(Vector3.One * (0.06f + R() * 0.07f)), at with { Y = 0.005f }));
            }
        }
        MergeShapes(r, BladeTris(), blades, blade);
    }

    /// <summary>A break-room stacking chair: chrome tube legs, a moulded plastic seat and back. Faces -z (sit facing -z):
    /// the backrest is on the +z side.</summary>
    static void Chair048(Node3D r)
    {
        var chrome = Steel(new Color(0.72f, 0.73f, 0.75f));
        var shell = Solid(new Color(0.22f, 0.38f, 0.52f), 0.55f);
        const float sw = 0.44f, sd = 0.42f, sh = 0.45f;
        foreach (int sx in new[] { -1, 1 })
        {
            foreach (int sz in new[] { -1, 1 })
                Cyl(r, new Vector3(sx * (sw / 2 - 0.03f), sh / 2, sz * (sd / 2 - 0.03f)), 0.011f, sh, chrome, null, 8);
            Cyl(r, new Vector3(sx * (sw / 2 - 0.03f), 0.012f, 0), 0.011f, sd - 0.06f, chrome, new Vector3(90, 0, 0), 8);   // skid
            // back uprights carry on up from the rear legs
            Cyl(r, new Vector3(sx * (sw / 2 - 0.03f), sh + 0.2f, sd / 2 - 0.02f), 0.011f, 0.4f, chrome, new Vector3(-6, 0, 0), 8);
        }
        Cyl(r, new Vector3(0, sh - 0.02f, -sd / 2 + 0.03f), 0.01f, sw - 0.06f, chrome, new Vector3(0, 0, 90), 8);   // front rail
        RoundBoxAt(r, new Vector3(0, sh + 0.015f, 0), new Vector3(sw, 0.03f, sd), 0.012f, shell);                   // seat
        RoundBoxAt(r, new Vector3(0, sh + 0.06f, -sd / 2 + 0.01f), new Vector3(sw, 0.04f, 0.03f), 0.012f, shell);   // the seat's rolled front lip
        var back = new Node3D { Position = new Vector3(0, sh + 0.28f, sd / 2 - 0.01f), RotationDegrees = new Vector3(-8, 0, 0) };
        r.AddChild(back);
        RoundBoxAt(back, Vector3.Zero, new Vector3(sw - 0.02f, 0.26f, 0.025f), 0.01f, shell);
    }

    /// <summary>A four-drawer steel filing cabinet (front -z): drawers "Drawer0" (top) .. "Drawer3", each a real box with
    /// a handle, a label card and a row of hanging files inside, so it can slide out along -z.</summary>
    static void Filing046(Node3D r)
    {
        var body = Steel(new Color(0.5f, 0.52f, 0.5f));
        var front = Steel(new Color(0.56f, 0.58f, 0.56f));
        const float w = 0.47f, h = 1.33f, d = 0.62f;
        Box(r, new Vector3(0, (h - 0.02f) / 2, 0.3f), new Vector3(w - 0.04f, h - 0.02f, 0.02f), body);   // back, between the sides
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(s * (w / 2 - 0.01f), (h - 0.02f) / 2, 0), new Vector3(0.02f, h - 0.02f, d), body);
        Box(r, new Vector3(0, h - 0.01f, 0), new Vector3(w, 0.02f, d), body);
        Box(r, new Vector3(0, 0.03f, 0.005f), new Vector3(w - 0.04f, 0.06f, d - 0.03f), Solid(new Color(0.12f, 0.12f, 0.12f), 0.6f));   // plinth
        for (int k = 0; k < 4; k++)
        {
            float y = h - 0.18f - k * 0.315f;
            var dr = new Node3D { Name = "Drawer" + k, Position = new Vector3(0, y, -d / 2 + 0.01f) };
            r.AddChild(dr);
            Box(dr, Vector3.Zero, new Vector3(w - 0.03f, 0.3f, 0.02f), front);
            Box(dr, new Vector3(0, -0.12f, 0.27f), new Vector3(w - 0.06f, 0.01f, 0.54f), body);                        // the drawer's floor
            foreach (int s in new[] { -1, 1 }) Box(dr, new Vector3(s * (w / 2 - 0.035f), -0.03f, 0.27f), new Vector3(0.01f, 0.2f, 0.54f), body);
            Box(dr, new Vector3(0, -0.03f, 0.535f), new Vector3(w - 0.06f, 0.2f, 0.01f), body);
            Box(dr, new Vector3(0, 0.02f, -0.02f), new Vector3(0.14f, 0.025f, 0.025f), Steel(new Color(0.75f, 0.75f, 0.77f)));   // handle
            Box(dr, new Vector3(0, 0.08f, -0.012f), new Vector3(0.09f, 0.045f, 0.004f), Steel(new Color(0.7f, 0.7f, 0.72f)));    // label holder
            Box(dr, new Vector3(0, 0.08f, -0.0145f), new Vector3(0.075f, 0.033f, 0.001f), Solid(new Color(0.95f, 0.93f, 0.85f), 0.9f));
            for (int f = 0; f < 9; f++)   // hanging files
                Box(dr, new Vector3(0, -0.02f, 0.06f + f * 0.055f), new Vector3(w - 0.09f, 0.2f, 0.006f), Solid(f % 3 == 0 ? new Color(0.35f, 0.55f, 0.3f) : new Color(0.85f, 0.75f, 0.5f), 0.9f));
        }
    }

    /// <summary>A terracotta pot (flared, rolled rim, soil), 0.3 m tall, for the greenhouse benches.</summary>
    static void Pot046(Node3D r)
    {
        var terra = Solid(new Color(0.62f, 0.36f, 0.24f), 0.92f);
        Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.09f, 0), new Vector2(0.125f, 0.24f), new Vector2(0.145f, 0.25f), new Vector2(0.145f, 0.29f), new Vector2(0.125f, 0.29f), new Vector2(0.118f, 0.26f), new Vector2(0.001f, 0.26f) }, 20), terra, r);
        Cyl(r, new Vector3(0, 0.262f, 0), 0.117f, 0.004f, Solid(new Color(0.16f, 0.11f, 0.07f), 1f), null, 20);
    }

    /// <summary>SCP-047's hermetic box: 0.5 x 0.5 x 1 m steel, gasket seams, biohazard stencil, a pressure gauge.</summary>
    static void Box047(Node3D r)
    {
        var steel = Steel(new Color(0.55f, 0.57f, 0.58f));
        Inst(RoundBox(new Vector3(1.0f, 0.5f, 0.5f), 0.02f), steel, r, new Vector3(0, 0.25f, 0));
        var gasket = Solid(new Color(0.08f, 0.08f, 0.08f), 0.8f);
        Box(r, new Vector3(0, 0.38f, 0), new Vector3(1.016f, 0.02f, 0.516f), gasket);
        var yellow = Solid(new Color(0.85f, 0.7f, 0.1f), 0.7f);
        Box(r, new Vector3(0, 0.25f, -0.253f), new Vector3(0.36f, 0.16f, 0.004f), yellow);
        Box(r, new Vector3(0, 0.25f, -0.259f), new Vector3(0.08f, 0.08f, 0.002f), gasket);
        Cyl(r, new Vector3(0.4f, 0.51f, 0.1f), 0.04f, 0.02f, Solid(new Color(0.9f, 0.9f, 0.88f), 0.4f), null, 16);
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Box(r, new Vector3(s * 0.42f, 0.39f, t * 0.258f), new Vector3(0.06f, 0.05f, 0.015f), gasket);
    }

    /// <summary>A blank index card, "SCP-048" typed at the top and nothing else.</summary>
    static void Card048(Node3D r) => Box(r, new Vector3(0, 0.0007f, 0), new Vector3(0.127f, 0.0012f, 0.076f), Tex("card048.png", 1f, 0.95f));

    /// <summary>The break-room blender with a taped-on DO NOT sign (Dr. Cortez).</summary>
    static void Blender048(Node3D r)
    {
        Inst(RoundBox(new Vector3(0.18f, 0.12f, 0.16f), 0.02f), Solid(new Color(0.88f, 0.88f, 0.86f), 0.5f), r, new Vector3(0, 0.06f, 0));
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.9f, 0.95f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        Cyl(r, new Vector3(0, 0.25f, 0), 0.075f, 0.26f, glass, null, 18, 0.085f);
        Cyl(r, new Vector3(0, 0.39f, 0), 0.088f, 0.02f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f), null, 18);
        Box(r, new Vector3(0, 0.27f, -0.082f), new Vector3(0.1f, 0.06f, 0.002f), Tex("donot048.png", 1f, 0.9f));
    }

    /// <summary>A sprig of lavender: a woody stem, grey leaves, a purple spike of flowers.</summary>
    static void Lavender049(Node3D r)
    {
        var stem = Solid(new Color(0.35f, 0.42f, 0.28f), 0.9f);
        Cyl(r, new Vector3(0, 0.006f, 0), 0.0025f, 0.16f, stem, new Vector3(90, 0, 0), 6);
        var leaf = Solid(new Color(0.45f, 0.52f, 0.42f), 0.9f);
        for (int i = 0; i < 4; i++) Box(r, new Vector3((i % 2 == 0 ? 1 : -1) * 0.008f, 0.006f, 0.04f - i * 0.018f), new Vector3(0.012f, 0.002f, 0.025f), leaf, new Vector3(0, (i % 2 == 0 ? 1 : -1) * 25, 0));
        var flower = Solid(new Color(0.48f, 0.32f, 0.7f), 0.85f);
        for (int i = 0; i < 9; i++) Ball(r, new Vector3((i % 2) * 0.003f - 0.0015f, 0.007f, -0.06f - i * 0.006f), 0.0055f - i * 0.0003f, flower);
    }

    static Material Cream => Solid(new Color(0.83f, 0.81f, 0.75f), 0.65f);
    static Material Grey => Solid(new Color(0.32f, 0.33f, 0.35f), 0.6f, 0.2f);
    static Material Rubber => Solid(new Color(0.07f, 0.07f, 0.08f), 0.85f);
    static StandardMaterial3D Glass => new() { AlbedoColor = new Color(0.85f, 0.92f, 0.95f, 0.28f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
    static Material Glow(Color c) => Solid(c, 0.4f, 0, 2.2f);

    /// <summary>A caster: a small black wheel in a fork, at floor level (centre of the wheel at y = r).</summary>
    static void Caster(Node3D r, Vector3 at, float rad = 0.03f)
    {
        Cyl(r, at + new Vector3(0, rad, 0), rad, 0.022f, Rubber, new Vector3(0, 0, 90), 12);
        Box(r, at + new Vector3(0, rad + 0.025f, 0), new Vector3(0.034f, 0.05f, 0.016f), Steel(new Color(0.6f, 0.6f, 0.62f)));
    }

    /// <summary>A five-legged rolling base (IV pole, monitor stand) of radius rad.</summary>
    static void StarBase(Node3D r, float rad)
    {
        var st = Steel(new Color(0.7f, 0.7f, 0.72f));
        Cyl(r, new Vector3(0, 0.08f, 0), 0.04f, 0.05f, st, null, 12);
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.Tau / 5;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Box(r, d * rad / 2 + new Vector3(0, 0.08f, 0), new Vector3(0.025f, 0.02f, rad), st, new Vector3(0, -Mathf.RadToDeg(a) + 90, 0));
            Caster(r, d * (rad - 0.01f), 0.025f);
        }
    }

    /// <summary>A trace on a monitor screen: a polyline of thin glowing bars in the xy plane at depth z.</summary>
    static void Trace(Node3D r, Vector3 origin, float w, System.Func<float, float> y, Color c, int n = 40)
    {
        var m = Glow(c);
        for (int i = 0; i < n; i++)
        {
            float t0 = (float)i / n, t1 = (float)(i + 1) / n;
            var a = origin + new Vector3(t0 * w, y(t0), 0);
            var b = origin + new Vector3(t1 * w, y(t1), 0);
            var d = b - a;
            Box(r, (a + b) / 2, new Vector3(d.Length() + 0.0015f, 0.0025f, 0.002f), m, new Vector3(0, 0, Mathf.RadToDeg(Mathf.Atan2(d.Y, d.X))));
        }
    }

    /// <summary>SCP-041's respirator ("a respirator to sustain his breathing"): a cream ventilator unit on a wheeled cart,
    /// the bellows rising and falling in a glass column on top ("Bellows", scaled in y by the module), a screen of
    /// pressure/flow traces, knobs, a heated humidifier chamber on the +x side, and the two breathing-circuit ports
    /// ("PortA" inspiratory, "PortB" expiratory, +x side) and the mains lead ("Plug", back) the module runs its hoses
    /// and cord from. Front -z.</summary>
    static void LifeSupport041(Node3D r)
    {
        var st = Steel(new Color(0.66f, 0.67f, 0.7f));
        // cart: a base tray on four casters, a column, a handle
        RoundBoxAt(r, new Vector3(0, 0.1f, 0), new Vector3(0.56f, 0.05f, 0.5f), 0.015f, Grey);
        foreach (float x in new[] { -0.23f, 0.23f }) foreach (float z in new[] { -0.2f, 0.2f }) Caster(r, new Vector3(x, 0, z));
        Box(r, new Vector3(0, 0.33f, 0.08f), new Vector3(0.09f, 0.42f, 0.09f), st);
        Box(r, new Vector3(0, 0.16f, 0), new Vector3(0.4f, 0.06f, 0.36f), Grey);           // the battery tray
        Box(r, new Vector3(0.12f, 0.215f, -0.1f), new Vector3(0.12f, 0.05f, 0.1f), Rubber);   // the reserve battery
        // the ventilator body
        RoundBoxAt(r, new Vector3(0, 0.77f, 0), new Vector3(0.48f, 0.42f, 0.4f), 0.03f, Cream);
        Box(r, new Vector3(0, 0.555f, 0), new Vector3(0.44f, 0.012f, 0.36f), Grey);           // the seam to the cart
        // the front: a tilted screen bezel with traces, a row of knobs, LEDs, a grille
        var bez = new Node3D { Position = new Vector3(0, 0.84f, -0.205f), RotationDegrees = new Vector3(-8, 0, 0) };
        r.AddChild(bez);
        Box(bez, Vector3.Zero, new Vector3(0.34f, 0.2f, 0.016f), Grey);
        Box(bez, new Vector3(0, 0, -0.0105f), new Vector3(0.3f, 0.165f, 0.004f), Solid(new Color(0.02f, 0.04f, 0.04f), 0.25f));
        Trace(bez, new Vector3(-0.14f, 0.035f, -0.0135f), 0.2f, t => 0.03f * Mathf.Max(0, Mathf.Sin(t * Mathf.Tau * 2.5f)), new Color(0.9f, 0.85f, 0.2f));
        Trace(bez, new Vector3(-0.14f, -0.035f, -0.0135f), 0.2f, t => 0.025f * Mathf.Sin(t * Mathf.Tau * 2.5f) * Mathf.Exp(-((t * 2.5f) % 1) * 2), new Color(0.3f, 0.9f, 1f));
        for (int i = 0; i < 3; i++) Box(bez, new Vector3(0.11f, 0.05f - i * 0.035f, -0.0135f), new Vector3(0.05f, 0.016f, 0.002f), Glow(new Color(0.2f, 0.95f, 0.4f)));
        for (int i = 0; i < 5; i++)
        {
            Cyl(r, new Vector3(-0.16f + i * 0.08f, 0.66f, -0.21f), 0.018f, 0.025f, Rubber, new Vector3(90, 0, 0), 14);
            Box(r, new Vector3(-0.16f + i * 0.08f, 0.672f, -0.223f), new Vector3(0.003f, 0.012f, 0.004f), Solid(new Color(0.9f, 0.9f, 0.9f), 0.5f));
        }
        Ball(r, new Vector3(-0.19f, 0.95f, -0.198f), 0.008f, Glow(new Color(0.15f, 1f, 0.25f)));
        Ball(r, new Vector3(-0.16f, 0.95f, -0.198f), 0.008f, Glow(new Color(1f, 0.6f, 0.1f)));
        for (int i = 0; i < 6; i++) Box(r, new Vector3(-0.24f - 0.002f, 0.72f + i * 0.03f, 0.05f), new Vector3(0.004f, 0.012f, 0.22f), Rubber);   // side grille (-x)
        // the bellows column on top: base ring, glass tube, cap; the bellows inside rise and fall
        Cyl(r, new Vector3(0, 1.0f, 0.04f), 0.15f, 0.04f, Grey, null, 20);
        Cyl(r, new Vector3(0, 1.22f, 0.04f), 0.13f, 0.4f, Glass, null, 20);
        Cyl(r, new Vector3(0, 1.435f, 0.04f), 0.15f, 0.03f, Grey, null, 20);
        foreach (float a in new[] { 45f, 135f, 225f, 315f })
            Cyl(r, new Vector3(Mathf.Cos(Mathf.DegToRad(a)) * 0.14f, 1.22f, 0.04f + Mathf.Sin(Mathf.DegToRad(a)) * 0.14f), 0.006f, 0.42f, st, null, 6);
        var bellows = new Node3D { Name = "Bellows", Position = new Vector3(0, 1.03f, 0.04f) };
        r.AddChild(bellows);
        var blue = Solid(new Color(0.32f, 0.46f, 0.58f), 0.55f);
        for (int i = 0; i < 7; i++) Torus(bellows, new Vector3(0, 0.02f + i * 0.04f, 0), 0.095f, 0.017f, blue);
        Cyl(bellows, new Vector3(0, 0.3f, 0), 0.1f, 0.015f, Grey, null, 18);
        // handle bar at the back
        foreach (float x in new[] { -0.2f, 0.2f }) Cyl(r, new Vector3(x, 0.96f, 0.215f), 0.01f, 0.12f, st, null, 8);
        Cyl(r, new Vector3(0, 1.02f, 0.215f), 0.012f, 0.42f, st, new Vector3(0, 0, 90), 10);
        // heated humidifier on the +x side: heater base, a clear water chamber, a temperature probe
        Box(r, new Vector3(0.275f, 0.7f, -0.05f), new Vector3(0.07f, 0.03f, 0.12f), Grey);
        Box(r, new Vector3(0.315f, 0.66f, -0.05f), new Vector3(0.12f, 0.05f, 0.14f), Grey);
        Cyl(r, new Vector3(0.315f, 0.745f, -0.05f), 0.055f, 0.12f, Glass, null, 16);
        Cyl(r, new Vector3(0.315f, 0.715f, -0.05f), 0.052f, 0.05f, Solid(new Color(0.55f, 0.75f, 0.85f, 1f), 0.15f), null, 16);
        Box(r, new Vector3(0.315f, 0.66f, -0.122f), new Vector3(0.05f, 0.02f, 0.004f), Glow(new Color(1f, 0.45f, 0.15f)));
        // circuit ports (+x face) and the module's anchors
        foreach (var (z, nm) in new[] { (-0.12f, "PortA"), (0.12f, "PortB") })
        {
            Cyl(r, new Vector3(0.26f, 0.9f, z), 0.022f, 0.04f, Solid(new Color(0.85f, 0.85f, 0.82f), 0.4f), new Vector3(0, 0, 90), 14);
            r.AddChild(new Node3D { Name = nm, Position = new Vector3(0.285f, 0.9f, z) });
        }
        Box(r, new Vector3(0.242f, 0.96f, -0.12f), new Vector3(0.004f, 0.02f, 0.05f), Solid(new Color(0.2f, 0.45f, 0.85f), 0.5f));   // blue = inspiratory
        Cyl(r, new Vector3(0, 0.62f, 0.21f), 0.02f, 0.03f, Rubber, new Vector3(90, 0, 0), 10);
        r.AddChild(new Node3D { Name = "Plug", Position = new Vector3(0, 0.62f, 0.23f) });
    }

    static void RoundBoxAt(Node3D r, Vector3 c, Vector3 size, float rad, Material m) => Inst(RoundBox(size, rad), m, r, c);

    /// <summary>The bedside patient monitor on a rolling stand: a cream case tilted down a little, a dark screen
    /// with fixed ECG (paced), pleth and respiration traces (the module puts the live numbers on "Screen"), a cable
    /// bundle ("Leads" where it leaves the case, -x side), a basket on the pole. Front -z.</summary>
    static void Monitor041(Node3D r)
    {
        StarBase(r, 0.3f);
        var st = Steel(new Color(0.72f, 0.72f, 0.74f));
        Cyl(r, new Vector3(0, 0.66f, 0), 0.018f, 1.12f, st, null, 10);
        // the basket half way up
        Box(r, new Vector3(0, 0.75f, -0.08f), new Vector3(0.22f, 0.006f, 0.12f), st);
        foreach (var x in new[] { -0.11f, 0.11f }) Box(r, new Vector3(x, 0.79f, -0.08f), new Vector3(0.006f, 0.08f, 0.12f), st);
        Box(r, new Vector3(0, 0.79f, -0.14f), new Vector3(0.22f, 0.08f, 0.006f), st);
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 1.38f, 0), RotationDegrees = new Vector3(-10, 0, 0) };
        r.AddChild(head);
        Box(head, new Vector3(0, -0.15f, 0.03f), new Vector3(0.08f, 0.06f, 0.08f), Grey);   // the mount
        Inst(RoundBox(new Vector3(0.4f, 0.3f, 0.13f), 0.025f), Cream, head, Vector3.Zero);
        Box(head, new Vector3(0, 0.01f, -0.0685f), new Vector3(0.34f, 0.24f, 0.004f), Solid(new Color(0.015f, 0.03f, 0.03f), 0.25f));
        float z = -0.0695f;
        Trace(head, new Vector3(-0.16f, 0.065f, z), 0.24f, t =>
        {   // paced ECG: a pacing spike, a wide ventricular complex, a T wave, three beats across
            float u = (t * 3f) % 1f;
            return u < 0.03f ? 0.05f * (u / 0.03f) : u < 0.05f ? -0.015f : u < 0.18f ? 0.03f * Mathf.Sin((u - 0.05f) / 0.13f * Mathf.Pi) - 0.012f * Mathf.Sin((u - 0.05f) / 0.13f * Mathf.Tau)
                 : u > 0.35f && u < 0.55f ? 0.012f * Mathf.Sin((u - 0.35f) / 0.2f * Mathf.Pi) : 0;
        }, new Color(0.25f, 1f, 0.35f), 90);
        Trace(head, new Vector3(-0.16f, -0.005f, z), 0.24f, t => { float u = (t * 3f) % 1f; return 0.028f * Mathf.Sin(Mathf.Min(u * 3, 1) * Mathf.Pi / 2) * Mathf.Exp(-u * 2.2f) * 1.6f; }, new Color(0.3f, 0.85f, 1f), 60);
        Trace(head, new Vector3(-0.16f, -0.075f, z), 0.24f, t => 0.02f * Mathf.Sin(t * Mathf.Tau * 1.2f), new Color(1f, 0.9f, 0.25f), 40);
        head.AddChild(new Node3D { Name = "Screen", Position = new Vector3(0.115f, 0.01f, z - 0.002f) });
        // buttons along the bottom bezel, a handle on top
        for (int i = 0; i < 6; i++) Box(head, new Vector3(-0.15f + i * 0.06f, -0.13f, -0.064f), new Vector3(0.04f, 0.014f, 0.008f), Grey);
        Box(head, new Vector3(0, 0.165f, 0.02f), new Vector3(0.22f, 0.02f, 0.03f), Grey);
        // the lead bundle out of the -x side
        Cyl(head, new Vector3(-0.205f, -0.05f, 0.02f), 0.015f, 0.02f, Rubber, new Vector3(0, 0, 90), 10);
        head.AddChild(new Node3D { Name = "Leads", Position = new Vector3(-0.215f, -0.05f, 0.02f) });
    }

    /// <summary>The feeding pole for the naso-gastric tube ("a naso-gastric tube to provide nutrition"): an IV pole on a
    /// rolling base, a bag of milky feed hanging from the hooks, the giving set down to an enteral pump clamped to the
    /// pole (display, pump wheel), the line out of the pump ("Feed", -x side). Front -z.</summary>
    static void Pole041(Node3D r)
    {
        StarBase(r, 0.28f);
        var st = Steel(new Color(0.75f, 0.75f, 0.77f));
        Cyl(r, new Vector3(0, 1.08f, 0), 0.013f, 2.0f, st, null, 10);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90 + 45;
            var d = new Vector3(Mathf.Cos(Mathf.DegToRad(a)), 0, Mathf.Sin(Mathf.DegToRad(a)));
            Cyl(r, new Vector3(0, 2.05f, 0) + d * 0.08f, 0.005f, 0.16f, st, new Vector3(0, -a, 90), 6);
            Torus(r, new Vector3(0, 2.03f, 0) + d * 0.16f, 0.012f, 0.003f, st, new Vector3(90, a, 0));
        }
        // the feed bag on the -x hook: a pillow-shaped bag, milky, a label, the port at the bottom
        var bagAt = new Vector3(-0.113f, 1.82f, -0.113f);
        Inst(RoundBox(new Vector3(0.14f, 0.24f, 0.05f), 0.022f), Solid(new Color(0.93f, 0.9f, 0.82f), 0.3f), r, bagAt, new Vector3(0, 45, 0));
        Box(r, bagAt + new Vector3(0.017f, 0.02f, -0.017f), new Vector3(0.08f, 0.09f, 0.004f), Solid(new Color(0.98f, 0.98f, 0.96f), 0.8f), new Vector3(0, 45, 0));
        Box(r, bagAt + new Vector3(0.019f, 0.05f, -0.019f), new Vector3(0.07f, 0.012f, 0.0045f), Solid(new Color(0.25f, 0.45f, 0.7f), 0.8f), new Vector3(0, 45, 0));
        Cyl(r, bagAt + new Vector3(0, 0.15f, 0), 0.004f, 0.08f, st, null, 6);
        // the pump, clamped to the pole: a grey case, a display, a door over the pump wheel, keys
        var pump = new Vector3(0, 1.15f, -0.075f);
        Box(r, new Vector3(0, 1.15f, -0.02f), new Vector3(0.05f, 0.06f, 0.05f), Grey);   // the clamp
        Inst(RoundBox(new Vector3(0.16f, 0.2f, 0.1f), 0.015f), Solid(new Color(0.7f, 0.72f, 0.74f), 0.55f), r, pump);
        Box(r, pump + new Vector3(0, 0.05f, -0.0535f), new Vector3(0.1f, 0.05f, 0.004f), Solid(new Color(0.08f, 0.15f, 0.1f), 0.3f, 0, 0.6f));
        Box(r, pump + new Vector3(-0.02f, 0.055f, -0.0565f), new Vector3(0.05f, 0.01f, 0.002f), Glow(new Color(0.4f, 1f, 0.5f)));
        Cyl(r, pump + new Vector3(0, -0.04f, -0.052f), 0.032f, 0.006f, Glass, new Vector3(90, 0, 0), 16);
        Cyl(r, pump + new Vector3(0, -0.04f, -0.048f), 0.026f, 0.008f, Solid(new Color(0.9f, 0.55f, 0.2f), 0.5f), new Vector3(90, 0, 0), 12);
        for (int i = 0; i < 3; i++) Box(r, pump + new Vector3(0.055f, 0.02f - i * 0.03f, -0.052f), new Vector3(0.025f, 0.018f, 0.006f), Grey);
        // the giving set from the bag down to the pump's top, and out of its -x side
        var line = Solid(new Color(0.9f, 0.88f, 0.8f), 0.25f);
        Tube(r, new[] { bagAt + new Vector3(0, -0.125f, 0), bagAt + new Vector3(0, -0.3f, 0.02f), pump + new Vector3(-0.05f, 0.2f, 0), pump + new Vector3(-0.03f, 0.1f, 0) }, _ => 0.003f, line, 16, 6);
        Tube(r, new[] { pump + new Vector3(-0.08f, -0.06f, 0), pump + new Vector3(-0.1f, -0.08f, 0) }, _ => 0.003f, line, 4, 6);
        r.AddChild(new Node3D { Name = "Feed", Position = pump + new Vector3(-0.1f, -0.08f, 0) });
    }

    /// <summary>The bedside cabinet with the pacemaker programmer on it (for his "biventricular pacemaker": the
    /// programmer reads the implant through a wand laid over it; the module lays the wand on his chest and runs its
    /// cord from "Wand"). Front -z.</summary>
    static void Cabinet041(Node3D r)
    {
        var body = Solid(new Color(0.78f, 0.77f, 0.72f), 0.6f);
        Inst(RoundBox(new Vector3(0.45f, 0.72f, 0.42f), 0.012f), body, r, new Vector3(0, 0.38f, 0));
        foreach (float x in new[] { -0.19f, 0.19f }) foreach (float z in new[] { -0.17f, 0.17f }) Caster(r, new Vector3(x, 0, z), 0.02f);
        Box(r, new Vector3(0, 0.6f, -0.213f), new Vector3(0.4f, 0.15f, 0.006f), Solid(new Color(0.72f, 0.71f, 0.66f), 0.6f));   // drawer
        Box(r, new Vector3(0, 0.28f, -0.213f), new Vector3(0.4f, 0.36f, 0.006f), Solid(new Color(0.72f, 0.71f, 0.66f), 0.6f));  // door
        Box(r, new Vector3(0, 0.62f, -0.222f), new Vector3(0.12f, 0.015f, 0.012f), Steel(new Color(0.7f, 0.7f, 0.7f)));
        Box(r, new Vector3(0.16f, 0.34f, -0.222f), new Vector3(0.015f, 0.1f, 0.012f), Steel(new Color(0.7f, 0.7f, 0.7f)));
        // the programmer: a grey case with a sloped screen and a keypad, a cradle for the wand at the side
        var p = new Vector3(0.02f, 0.78f, 0.02f);
        Inst(RoundBox(new Vector3(0.3f, 0.07f, 0.24f), 0.012f), Solid(new Color(0.55f, 0.57f, 0.6f), 0.55f), r, p);
        var scr = new Node3D { Position = p + new Vector3(0, 0.1f, 0.08f), RotationDegrees = new Vector3(-25, 0, 0) };
        r.AddChild(scr);
        Box(scr, Vector3.Zero, new Vector3(0.26f, 0.16f, 0.02f), Solid(new Color(0.5f, 0.52f, 0.55f), 0.55f));
        Box(scr, new Vector3(0, 0.005f, -0.0122f), new Vector3(0.22f, 0.12f, 0.003f), Solid(new Color(0.05f, 0.09f, 0.14f), 0.3f, 0, 0.5f));
        Trace(scr, new Vector3(-0.1f, 0.02f, -0.0148f), 0.2f, t => { float u = (t * 4) % 1; return u < 0.05f ? 0.03f : u < 0.12f ? -0.01f : 0; }, new Color(0.9f, 0.95f, 1f), 40);
        Box(scr, new Vector3(-0.05f, -0.035f, -0.0135f), new Vector3(0.1f, 0.012f, 0.002f), Glow(new Color(0.4f, 0.8f, 1f)));
        for (int i = 0; i < 4; i++) for (int j = 0; j < 2; j++)
                Box(r, p + new Vector3(-0.09f + i * 0.04f, 0.037f, -0.07f + j * 0.035f), new Vector3(0.03f, 0.006f, 0.025f), Grey);
        Box(r, p + new Vector3(0.12f, 0.04f, -0.06f), new Vector3(0.05f, 0.012f, 0.08f), Rubber);   // empty wand cradle
        r.AddChild(new Node3D { Name = "Wand", Position = p + new Vector3(0.15f, 0.02f, -0.06f) });
    }

    /// <summary>The bed-head service panel on the back wall: a long cream trunk with medical gas outlets (O2 green,
    /// AIR black and white, VAC yellow with a suction regulator and canister), a nurse-call button, a reading
    /// light, and four mains sockets ("Socket0".."Socket3"; the respirator's plug goes in Socket0). Origin on the
    /// wall surface, the panel standing out toward -z; panel centre 1.45 m up.</summary>
    static void Headwall041(Node3D r)
    {
        RoundBoxAt(r, new Vector3(0, 1.45f, -0.04f), new Vector3(2.2f, 0.32f, 0.075f), 0.01f, Cream);
        Box(r, new Vector3(0, 1.33f, -0.079f), new Vector3(2.16f, 0.012f, 0.004f), Solid(new Color(0.3f, 0.5f, 0.62f), 0.6f));
        var face = -0.08f;
        // gas outlets: ring colour, chrome socket, a little label
        foreach (var (x, c) in new[] { (-0.75f, new Color(0.1f, 0.55f, 0.25f)), (-0.6f, new Color(0.1f, 0.1f, 0.1f)), (-0.45f, new Color(0.95f, 0.8f, 0.1f)) })
        {
            Cyl(r, new Vector3(x, 1.48f, face - 0.004f), 0.035f, 0.008f, Solid(c, 0.5f), new Vector3(90, 0, 0), 18);
            Cyl(r, new Vector3(x, 1.48f, face - 0.012f), 0.02f, 0.012f, Steel(new Color(0.8f, 0.8f, 0.82f)), new Vector3(90, 0, 0), 14);
            Box(r, new Vector3(x, 1.56f, face - 0.002f), new Vector3(0.06f, 0.02f, 0.003f), Solid(c, 0.6f));
        }
        // suction: regulator on the VAC outlet, a gauge, a canister on a bracket below, its tube coiled on the hook
        Inst(RoundBox(new Vector3(0.07f, 0.09f, 0.06f), 0.01f), Steel(new Color(0.75f, 0.75f, 0.78f)), r, new Vector3(-0.45f, 1.48f, face - 0.05f));
        Cyl(r, new Vector3(-0.45f, 1.5f, face - 0.083f), 0.025f, 0.008f, Solid(new Color(0.95f, 0.95f, 0.92f), 0.4f), new Vector3(90, 0, 0), 16);
        Box(r, new Vector3(-0.45f, 1.505f, face - 0.088f), new Vector3(0.002f, 0.018f, 0.002f), Rubber, new Vector3(0, 0, 35));
        Box(r, new Vector3(-0.45f, 1.18f, face - 0.03f), new Vector3(0.12f, 0.02f, 0.06f), Steel(new Color(0.7f, 0.7f, 0.72f)));
        Cyl(r, new Vector3(-0.45f, 1.06f, face - 0.06f), 0.055f, 0.2f, Glass, null, 16);
        Cyl(r, new Vector3(-0.45f, 1.17f, face - 0.06f), 0.058f, 0.025f, Solid(new Color(0.9f, 0.9f, 0.88f), 0.5f), null, 16);
        Torus(r, new Vector3(-0.38f, 1.06f, face - 0.06f), 0.045f, 0.006f, Solid(new Color(0.85f, 0.88f, 0.88f), 0.3f), new Vector3(0, 0, 90));
        // nurse call and the reading light
        Inst(RoundBox(new Vector3(0.08f, 0.08f, 0.02f), 0.008f), Cream, r, new Vector3(0.1f, 1.48f, face - 0.01f));
        Cyl(r, new Vector3(0.1f, 1.48f, face - 0.022f), 0.022f, 0.01f, Solid(new Color(0.8f, 0.1f, 0.08f), 0.4f), new Vector3(90, 0, 0), 14);
        Box(r, new Vector3(0.75f, 1.53f, face - 0.004f), new Vector3(0.36f, 0.07f, 0.008f), Solid(new Color(1f, 0.98f, 0.9f), 0.3f, 0, 1.2f));   // reading light
        // mains sockets
        for (int i = 0; i < 4; i++)
        {
            var at = new Vector3(0.3f + i * 0.13f, 1.37f, face);
            Box(r, at + new Vector3(0, 0, -0.004f), new Vector3(0.09f, 0.08f, 0.008f), Solid(new Color(0.95f, 0.95f, 0.93f), 0.5f));
            foreach (float dx in new[] { -0.012f, 0.012f }) Box(r, at + new Vector3(dx, 0.005f, -0.0085f), new Vector3(0.004f, 0.014f, 0.002f), Rubber);
            r.AddChild(new Node3D { Name = $"Socket{i}", Position = at + new Vector3(0, 0, -0.01f) });
        }
    }

}
