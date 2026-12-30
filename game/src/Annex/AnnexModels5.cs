using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Item models for SCP-023 .. SCP-030's annex modules (metres, y up, lying on the floor).</summary>
public static class AnnexModels5
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "vest025": Vest(r); return true;
            case "scarf025": Scarf(r); return true;
            case "gloves025": Gloves(r); return true;
            case "boots025": Boots(r); return true;
            case "tranq027": Tranq(r); return true;
            case "dart027": Dart(r); return true;
            case "tape024": Tape(r); return true;
            case "foam024": Foam(r); return true;
            case "apple026": Apple(r); return true;
            case "ariel030": Ariel(r, 1f); return true;
            case "uvlamp030": UvLamp(r); return true;
            case "tincture030": Tincture(r); return true;
            case "wire030": Wire(r); return true;
            case "crystal030": Crystal(r); return true;
        }
        return AnnexModels6.Make(name, r);
    }


    // ---------------------------------------------------------------- SCP-025's garments (user 2026-12-11: "need better modeling")

    /// <summary>A soft flat piece (cloth, leather) from a 2D outline in x/z: a slab <paramref name="thick"/> high,
    /// its top crumpled by up to <paramref name="crumple"/> and puffed toward the middle by <paramref name="puff"/>.
    /// UVs are x/z in metres times <paramref name="uv"/>. Both windings are emitted with explicit normals, so
    /// the outline's direction doesn't matter.</summary>
    public static MeshInstance3D Cloth(Node3D r, Vector2[] poly, float thick, Material m, float crumple, int seed,
        Vector3? pos = null, Vector3? rot = null, float uv = 4f, float puff = 0f, float y0 = 0f)
    {
        var tri = Geometry2D.TriangulatePolygon(poly);
        var noise = new FastNoiseLite { Seed = seed, Frequency = 9f, FractalOctaves = 3 };
        var c = Vector2.Zero; foreach (var p in poly) c += p; c /= poly.Length;
        float maxD = 0; foreach (var p in poly) maxD = Mathf.Max(maxD, p.DistanceTo(c));
        // the outline subdivided, so the sides follow the crumple; the top face is the triangulation itself
        float Top(Vector2 p) => y0 + thick + crumple * noise.GetNoise2D(p.X, p.Y) + puff * (1 - Mathf.Clamp(p.DistanceTo(c) / maxD, 0, 1));
        float Bot(Vector2 p) => y0 + crumple * noise.GetNoise2D(p.X, p.Y) * 0.6f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Tri(Vector3 a, Vector3 b, Vector3 d, Vector2 ua, Vector2 ub, Vector2 ud)
        {
            var n = (b - a).Cross(d - a).Normalized();
            if (n == Vector3.Zero) return;
            foreach (var (p, u) in new[] { (a, ua), (b, ub), (d, ud) }) { st.SetNormal(n); st.SetUV(u); st.AddVertex(p); }
            foreach (var (p, u) in new[] { (a, ua), (d, ud), (b, ub) }) { st.SetNormal(-n); st.SetUV(u); st.AddVertex(p); }
        }
        Vector2 U(Vector2 p) => p * uv;
        for (int i = 0; i + 2 < tri.Length; i += 3)
        {
            Vector2 p0 = poly[tri[i]], p1 = poly[tri[i + 1]], p2 = poly[tri[i + 2]];
            var t0 = new Vector3(p0.X, Top(p0), p0.Y); var t1 = new Vector3(p1.X, Top(p1), p1.Y); var t2 = new Vector3(p2.X, Top(p2), p2.Y);
            if ((t1 - t0).Cross(t2 - t0).Y < 0) (t1, t2, p1, p2) = (t2, t1, p2, p1);
            Tri(t0, t1, t2, U(p0), U(p1), U(p2));
            var b0 = new Vector3(p0.X, Bot(p0), p0.Y); var b1 = new Vector3(p1.X, Bot(p1), p1.Y); var b2 = new Vector3(p2.X, Bot(p2), p2.Y);
            Tri(b0, b2, b1, U(p0), U(p2), U(p1));
        }
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 p = poly[i], q = poly[(i + 1) % poly.Length];
            var a = new Vector3(p.X, Bot(p), p.Y); var b = new Vector3(q.X, Bot(q), q.Y);
            var at = new Vector3(p.X, Top(p), p.Y); var bt = new Vector3(q.X, Top(q), q.Y);
            float l = p.DistanceTo(q) * uv;
            Tri(a, b, bt, new Vector2(0, 0), new Vector2(l, 0), new Vector2(l, thick * uv));
            Tri(a, bt, at, new Vector2(0, 0), new Vector2(l, thick * uv), new Vector2(0, thick * uv));
        }
        var mi = Inst(AnnexMesh.Keep(st), m, r, pos ?? Vector3.Zero, rot);
        return mi;
    }

    /// <summary>A smooth closed outline: each corner point rounded by a quadratic curve through its neighbours' midpoints.</summary>
    static Vector2[] Smooth(Vector2[] pts, int sub = 4)
    {
        var o = new System.Collections.Generic.List<Vector2>();
        int n = pts.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = (pts[(i - 1 + n) % n] + pts[i]) / 2, c = pts[i], b = (pts[i] + pts[(i + 1) % n]) / 2;
            for (int k = 0; k < sub; k++) { float t = (float)k / sub; o.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b); }
        }
        return o.ToArray();
    }

    static StandardMaterial3D Knit => Tex("knit025.png", 1f, 1f);
    static StandardMaterial3D Rib(Color c) => Solid(c, 1f);

    /// <summary>A 1970s argyle sweater vest laid out flat: V-neck, armholes and hem in brown rib, two moth holes over the stomach.</summary>
    static void Vest(Node3D r)
    {
        var o = Smooth(new Vector2[]
        {
            new(-0.075f, -0.31f), new(0f, -0.1f), new(0.075f, -0.31f), new(0.16f, -0.31f), new(0.175f, -0.2f),
            new(0.245f, -0.07f), new(0.25f, 0.27f), new(0.23f, 0.3f), new(-0.23f, 0.3f), new(-0.25f, 0.27f),
            new(-0.245f, -0.07f), new(-0.175f, -0.2f), new(-0.16f, -0.31f),
        }, 3);
        Cloth(r, o, 0.014f, Knit, 0.006f, 25, uv: 3.2f, puff: 0.012f);
        var rib = Rib(new Color(0.3f, 0.18f, 0.09f));
        Cloth(r, Smooth(new Vector2[] { new(-0.25f, 0.23f), new(0.25f, 0.23f), new(0.25f, 0.3f), new(-0.25f, 0.3f) }, 2), 0.004f, rib, 0.003f, 26, y0: 0.022f);
        // the V-neck and armhole ribs: flattened tubes along the edges
        void Edge(params Vector2[] pts)
        {
            var path = new System.Collections.Generic.List<Vector3>();
            foreach (var p in pts) path.Add(new Vector3(p.X, 0.024f, p.Y));
            Inst(Tube(path, _ => 0.009f, 8), rib, r, null, null, new Vector3(1, 0.5f, 1));
        }
        Edge(new(-0.075f, -0.3f), new(-0.035f, -0.2f), new(0f, -0.11f), new(0.035f, -0.2f), new(0.075f, -0.3f));
        foreach (int s in new[] { -1, 1 }) Edge(new(s * 0.165f, -0.3f), new(s * 0.18f, -0.19f), new(s * 0.215f, -0.11f), new(s * 0.243f, -0.06f));
        var hole = Solid(new Color(0.03f, 0.025f, 0.02f), 1f);
        foreach (var (x, z, rr) in new[] { (0.06f, 0.07f, 0.014f), (-0.08f, 0.13f, 0.01f) })
            Cloth(r, Smooth(new Vector2[] { new(x - rr, z), new(x - rr * 0.3f, z - rr), new(x + rr, z - rr * 0.4f), new(x + rr * 0.8f, z + rr), new(x - rr * 0.2f, z + rr * 0.9f) }, 3), 0.001f, hole, 0f, 27, y0: 0.032f);
    }

    /// <summary>A long red-and-cream wool scarf lying in a loose S, fringe at both ends.</summary>
    static void Scarf(Node3D r)
    {
        var m = Tex("scarf025.png", 1f, 1f);
        var path = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i <= 40; i++)
        {
            float t = i / 40f;
            path.Add(new Vector3(-0.32f + 0.64f * t, 0.012f + 0.01f * Mathf.Sin(t * 19), 0.13f * Mathf.Sin(t * Mathf.Tau * 1.2f)));
        }
        Inst(Tube(path, _ => 0.035f, 12, 6f), m, r, null, null, new Vector3(1, 0.28f, 1));
        var fringe = Solid(new Color(0.48f, 0.1f, 0.08f), 1f);
        foreach (int e in new[] { 0, path.Count - 1 })
        {
            var p = path[e]; var d = (e == 0 ? path[0] - path[1] : path[e] - path[e - 1]).Normalized();
            var side = d.Cross(Vector3.Up).Normalized();
            for (int k = 0; k < 7; k++)
            {
                var at = p + side * (-0.03f + k * 0.01f) + d * 0.025f;
                Cyl(r, at with { Y = 0.006f }, 0.0025f, 0.05f, fringe, new Vector3(90, Mathf.RadToDeg(Mathf.Atan2(d.X, d.Z)) + (k - 3) * 4, 0), 5);
            }
        }
    }

    /// <summary>A pair of tan leather work gloves, fingers splayed; the right one's middle finger ends short in a frayed hole.</summary>
    static void Gloves(Node3D r)
    {
        var lea = Tex("leather025.png", 1f, 0.8f);
        var seam = Solid(new Color(0.22f, 0.13f, 0.07f), 1f);
        foreach (int s in new[] { -1, 1 })
        {
            float[] len = { 0.068f, 0.08f, 0.075f, 0.06f };
            if (s > 0) len[1] = 0.05f;          // the missing fingertip
            var pts = new System.Collections.Generic.List<Vector2> { new(-0.048f, 0.075f) };
            for (int f = 0; f < 4; f++)
            {
                float x0 = -0.046f + f * 0.0235f, x1 = x0 + 0.02f, top = -0.02f - len[f];
                pts.Add(new(x0, -0.012f)); pts.Add(new(x0, top + 0.006f)); pts.Add(new((x0 + x1) / 2, top)); pts.Add(new(x1, top + 0.006f)); pts.Add(new(x1, -0.012f));
            }
            pts.Add(new(0.048f, 0.005f)); pts.Add(new(0.09f, -0.035f)); pts.Add(new(0.1f, -0.03f)); pts.Add(new(0.06f, 0.035f)); pts.Add(new(0.05f, 0.075f));
            var node = new Node3D { Position = new Vector3(s * 0.075f, 0, 0), RotationDegrees = new Vector3(0, s * 12, 0), Scale = new Vector3(s, 1, 1) };
            r.AddChild(node);
            Cloth(node, pts.ToArray(), 0.016f, lea, 0.003f, 30 + s, uv: 3f, puff: 0.008f);
            // the cuff: a stiffer band of the same leather, and a seam down the back of each finger
            Cloth(node, Smooth(new Vector2[] { new(-0.052f, 0.07f), new(0.054f, 0.07f), new(0.058f, 0.125f), new(-0.056f, 0.125f) }, 2), 0.022f, lea, 0.002f, 33 + s, uv: 3f);
            Box(node, new Vector3(0, 0.0235f, 0.07f), new Vector3(0.104f, 0.002f, 0.004f), seam);
            for (int f = 0; f < 4; f++)
                Box(node, new Vector3(-0.036f + f * 0.0235f, 0.0245f, -0.01f - len[f] / 2), new Vector3(0.0015f, 0.0015f, len[f] - 0.012f), seam);
            if (s > 0) Cyl(node, new Vector3(-0.0125f, 0.012f, -0.069f), 0.009f, 0.002f, Solid(new Color(0.05f, 0.03f, 0.02f), 1f), new Vector3(90, 0, 0), 10); // the open fingertip
        }
    }

    /// <summary>Old laced work boots in dark leather, one stood up and one fallen on its side; the left sole is split across the ball of the foot.</summary>
    static void Boots(Node3D r)
    {
        var lea = Tex("bootleather025.png", 1f, 0.75f);
        var sole = Solid(new Color(0.07f, 0.065f, 0.06f), 1f);
        var lace = Solid(new Color(0.55f, 0.45f, 0.3f), 1f);
        var eyelet = Solid(new Color(0.45f, 0.4f, 0.3f), 0.6f);
        var foot = Smooth(new Vector2[]
        {
            new(-0.038f, 0.14f), new(0.038f, 0.14f), new(0.046f, 0.06f), new(0.054f, -0.06f), new(0.048f, -0.13f),
            new(0f, -0.155f), new(-0.044f, -0.125f), new(-0.046f, -0.04f), new(-0.042f, 0.06f),
        }, 4);
        Vector2[] Inset(Vector2[] p, float k) { var o = new Vector2[p.Length]; for (int i = 0; i < p.Length; i++) o[i] = p[i] * k; return o; }
        void Boot(Node3D b, bool split)
        {
            if (split)
            {
                // the sole in two pieces with a gap at the ball of the foot, the front curling up a little
                var back = System.Array.FindAll(foot, p => p.Y > -0.045f); var front = System.Array.FindAll(foot, p => p.Y < -0.055f);
                Cloth(b, back, 0.026f, sole, 0f, 40, uv: 6f);
                Cloth(b, front, 0.026f, sole, 0f, 41, rot: new Vector3(-4, 0, 0), uv: 6f, y0: 0.002f);
                Box(b, new Vector3(0, 0.014f, -0.05f), new Vector3(0.1f, 0.022f, 0.008f), Solid(new Color(0.55f, 0.5f, 0.45f), 1f));
            }
            else Cloth(b, foot, 0.026f, sole, 0f, 42, uv: 6f);
            // the upper: a puffed leather foot, the toe cap rounded over, the shaft rising at the heel
            Cloth(b, Inset(foot, 0.94f), 0.05f, lea, 0.003f, 43, uv: 5f, puff: 0.025f, y0: 0.026f);
            Ball(b, new Vector3(0.003f, 0.06f, -0.1f), 0.048f, lea, new Vector3(1, 0.6f, 1.15f));
            Cyl(b, new Vector3(0, 0.15f, 0.085f), 0.05f, 0.15f, lea, new Vector3(-6, 0, 0), 18, 0.054f);
            Cyl(b, new Vector3(0, 0.226f, 0.093f), 0.056f, 0.012f, Solid(new Color(0.12f, 0.08f, 0.06f), 0.9f), new Vector3(-6, 0, 0), 18);   // the collar
            Box(b, new Vector3(0, 0.15f, 0.03f), new Vector3(0.05f, 0.12f, 0.012f), lea, new Vector3(-28, 0, 0));                             // tongue
            Box(b, new Vector3(0, 0.045f, 0.12f), new Vector3(0.07f, 0.04f, 0.035f), sole);                                                    // heel
            for (int k = 0; k < 4; k++)
            {
                float z = 0.0f + k * 0.022f, y = 0.09f + k * 0.032f;
                foreach (int sx in new[] { -1, 1 }) Cyl(b, new Vector3(sx * 0.028f, y, z - 0.012f), 0.004f, 0.004f, eyelet, new Vector3(0, 0, 90), 8);
                Box(b, new Vector3(0, y + 0.004f, z - 0.016f), new Vector3(0.058f, 0.004f, 0.004f), lace, new Vector3(0, k % 2 == 0 ? 18 : -18, 0));
            }
            var bow = new System.Collections.Generic.List<Vector3> { new(0, 0.2f, 0.06f), new(0.03f, 0.215f, 0.04f), new(0.04f, 0.2f, 0.02f), new(0.01f, 0.19f, 0.04f), new(0, 0.2f, 0.06f) };
            Inst(Tube(bow, _ => 0.003f, 5), lace, b);
            Inst(Tube(new System.Collections.Generic.List<Vector3> { new(0, 0.2f, 0.06f), new(-0.01f, 0.17f, 0.045f), new(-0.02f, 0.13f, 0.04f) }, _ => 0.003f, 5), lace, b);
        }
        var left = new Node3D { Position = new Vector3(-0.07f, 0, 0), RotationDegrees = new Vector3(0, 8, 0) };
        r.AddChild(left); Boot(left, true);
        var right = new Node3D { Position = new Vector3(0.11f, 0.05f, 0.02f), RotationDegrees = new Vector3(0, -24, -82) };   // fallen over
        r.AddChild(right); Boot(right, false);
    }

    /// <summary>A tranquilliser pistol: a fat barrel over a grip, a red dart in the open breech.</summary>
    /// <summary>The same pistol as in the hand (<see cref="TranqGun.Build"/>), lying on its side.</summary>
    static void Tranq(Node3D r)
    {
        var side = new Node3D { Position = new Vector3(0, 0.016f, 0), RotationDegrees = new Vector3(0, 0, 90) };
        r.AddChild(side);
        TranqGun.Build(side, (c, _) => Solid(c, 0.55f, 0.15f));
    }

    /// <summary>A tranquilizer dart: a steel needle, the clear drug barrel with its amber dose, a red tail.</summary>
    static void Dart(Node3D r)
    {
        var steel = Solid(new Color(0.7f, 0.72f, 0.75f), 0.3f, 0.6f);
        Cyl(r, new Vector3(0, 0.006f, -0.045f), 0.0008f, 0.03f, steel, new Vector3(90, 0, 0), 6);
        Cyl(r, new Vector3(0, 0.006f, -0.01f), 0.0055f, 0.04f, Solid(new Color(0.85f, 0.88f, 0.9f), 0.15f), new Vector3(90, 0, 0), 10);
        Cyl(r, new Vector3(0, 0.006f, -0.018f), 0.0045f, 0.022f, Solid(new Color(0.85f, 0.55f, 0.1f), 0.3f), new Vector3(90, 0, 0), 10);
        Cyl(r, new Vector3(0, 0.006f, 0.018f), 0.0058f, 0.016f, Solid(new Color(0.85f, 0.1f, 0.1f), 0.7f), new Vector3(90, 0, 0), 10);
        Cyl(r, new Vector3(0, 0.006f, 0.032f), 0.0058f, 0.012f, Solid(new Color(0.85f, 0.1f, 0.1f), 0.7f), new Vector3(90, 0, 0), 10, 0.0025f);
    }

    /// <summary>A VHS tape with a handwritten STUDIO 024 label.</summary>
    static void Tape(Node3D r)
    {
        Box(r, new Vector3(0, 0.0125f, 0), new Vector3(0.188f, 0.025f, 0.104f), Solid(new Color(0.06f, 0.06f, 0.06f), 0.6f));
        Box(r, new Vector3(0, 0.0255f, 0.01f), new Vector3(0.12f, 0.0012f, 0.05f), Solid(new Color(0.92f, 0.9f, 0.8f), 0.95f));
        foreach (int s in new[] { -1, 1 }) Cyl(r, new Vector3(s * 0.045f, 0.026f, -0.025f), 0.012f, 0.002f, Solid(new Color(0.2f, 0.2f, 0.2f), 0.5f), null, 10);
    }

    /// <summary>A big yellow foam finger, "#1".</summary>
    static void Foam(Node3D r)
    {
        var foam = Solid(new Color(0.95f, 0.8f, 0.1f), 1f);
        Box(r, new Vector3(0, 0.03f, 0.05f), new Vector3(0.16f, 0.06f, 0.2f), foam);
        Box(r, new Vector3(0.02f, 0.03f, -0.12f), new Vector3(0.05f, 0.05f, 0.16f), foam);
        Box(r, new Vector3(0, 0.03f, 0.2f), new Vector3(0.09f, 0.05f, 0.1f), foam);
    }

    static void Apple(Node3D r)
    {
        Ball(r, new Vector3(0, 0.04f, 0), 0.04f, Solid(new Color(0.7f, 0.08f, 0.06f), 0.5f), new Vector3(1, 0.92f, 1));
        Cyl(r, new Vector3(0, 0.085f, 0), 0.003f, 0.02f, Solid(new Color(0.3f, 0.2f, 0.1f), 0.9f), new Vector3(10, 0, 0), 6);
    }

    /// <summary>SCP-030 "Ariel": a child-sized homunculus, about 0.3 m tall, in a tiny linen gown.</summary>
    /// <summary>SCP-030, Ariel (user 2026-12-11: "needs to be modeled better"): a small child of 1603 in the clothes
    /// of its making - a dark green doublet with brass buttons and a peplum, a starched pleated ruff, puffed and
    /// slashed sleeves, round trunk hose, white stockings, buckled shoes - with an old, knowing face (heavy brows,
    /// lined mouth) under dark curls. Built for 1.0 m tall at <paramref name="s"/> = 3.2 (the item is s = 1); faces -z.
    /// Seated, the legs fold forward over a stool and the right hand holds a quill.</summary>
    public static void Ariel(Node3D r, float s, bool seated = false)
    {
        float k = s / 3.2f;
        var body = new Node3D { Scale = Vector3.One * k, Position = seated ? new Vector3(0, -0.40f * k, 0) : Vector3.Zero };
        r.AddChild(body);
        var skin = Solid(new Color(0.80f, 0.64f, 0.54f), 0.75f);
        var lip = Solid(new Color(0.62f, 0.38f, 0.36f), 0.6f);
        var hair = Solid(new Color(0.16f, 0.10f, 0.06f), 0.9f);
        var doublet = Solid(new Color(0.12f, 0.24f, 0.16f), 0.85f);
        var slash = Solid(new Color(0.62f, 0.16f, 0.14f), 0.8f);
        var hose = Solid(new Color(0.10f, 0.18f, 0.12f), 0.85f);
        var linen = Solid(new Color(0.93f, 0.91f, 0.84f), 0.9f);
        var brass = Solid(new Color(0.75f, 0.58f, 0.25f), 0.4f, 0.7f);
        var shoe = Solid(new Color(0.08f, 0.06f, 0.05f), 0.45f);
        var dark = Solid(new Color(0.05f, 0.04f, 0.03f), 0.5f);

        // torso: the doublet, waisted, with a short flared peplum and a row of buttons down the front
        Inst(Lathe(new[] { new Vector2(0.001f, 0.44f), new Vector2(0.10f, 0.44f), new Vector2(0.115f, 0.47f), new Vector2(0.088f, 0.52f),
            new Vector2(0.092f, 0.60f), new Vector2(0.105f, 0.68f), new Vector2(0.10f, 0.74f), new Vector2(0.06f, 0.77f), new Vector2(0.001f, 0.775f) }, 20), doublet, body, null, null, new Vector3(1, 1, 0.78f));
        for (int i = 0; i < 6; i++) Ball(body, new Vector3(0, 0.53f + i * 0.04f, -0.075f - (i > 2 ? 0.006f : 0)), 0.008f, brass);
        Box(body, new Vector3(0, 0.515f, 0), new Vector3(0.19f, 0.018f, 0.15f), Solid(new Color(0.25f, 0.16f, 0.08f), 0.5f)); // girdle
        // the ruff: a fat ring of pleats
        for (int i = 0; i < 22; i++)
        {
            float a = i * Mathf.Tau / 22;
            Ball(body, new Vector3(Mathf.Cos(a) * 0.075f, 0.785f, Mathf.Sin(a) * 0.065f), 0.03f, linen, new Vector3(0.5f, 0.8f, 1f));
        }
        Cyl(body, new Vector3(0, 0.80f, 0), 0.03f, 0.05f, skin, null, 12); // neck
        // head: large for the body, an old face
        var head = new Node3D { Position = new Vector3(0, 0.89f, 0) };
        body.AddChild(head);
        Ball(head, Vector3.Zero, 0.085f, skin, new Vector3(0.92f, 1.05f, 0.95f));
        Ball(head, new Vector3(0, -0.045f, -0.025f), 0.055f, skin, new Vector3(1.05f, 0.75f, 1f)); // jaw
        foreach (int x in new[] { -1, 1 })
        {
            Ball(head, new Vector3(x * 0.03f, 0.01f, -0.07f), 0.016f, linen, new Vector3(1, 0.75f, 0.5f));   // eye white
            Ball(head, new Vector3(x * 0.03f, 0.01f, -0.077f), 0.008f, dark);                                // iris
            Box(head, new Vector3(x * 0.032f, 0.033f, -0.074f), new Vector3(0.034f, 0.008f, 0.012f), hair, new Vector3(0, 0, x * -12)); // brow
            Ball(head, new Vector3(x * 0.087f, 0.0f, 0), 0.018f, skin, new Vector3(0.5f, 1, 0.8f));          // ear
            Box(head, new Vector3(x * 0.033f, -0.006f, -0.07f), new Vector3(0.022f, 0.003f, 0.006f), Solid(new Color(0.62f, 0.46f, 0.40f), 0.8f)); // lid crease, the age in it
        }
        Ball(head, new Vector3(0, -0.012f, -0.085f), 0.014f, skin, new Vector3(0.8f, 1.2f, 1f));   // nose
        Box(head, new Vector3(0, -0.045f, -0.077f), new Vector3(0.034f, 0.007f, 0.01f), lip);       // mouth, thin and set
        Box(head, new Vector3(0, -0.068f, -0.072f), new Vector3(0.02f, 0.02f, 0.01f), skin);        // chin
        // dark curls: a cap of clustered balls over the crown, back and sides
        var rng = new RandomNumberGenerator { Seed = 30 };
        for (int i = 0; i < 46; i++)
        {
            float a = rng.RandfRange(-2.4f, 2.4f) + Mathf.Pi / 2, e = rng.RandfRange(-0.25f, 1.3f);
            var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e));
            if (d.Z < -0.35f && d.Y < 0.55f) continue; // keep the face clear
            Ball(head, d * 0.085f + new Vector3(0, 0.012f, 0.004f), rng.RandfRange(0.022f, 0.032f), hair);
        }

        // arms: puffed shoulder with red showing through the slashes, a sleeve, a linen cuff and a small hand
        foreach (int x in new[] { -1, 1 })
        {
            var sh = new Node3D { Position = new Vector3(x * 0.115f, 0.735f, 0) };
            body.AddChild(sh);
            if (seated) sh.RotationDegrees = new Vector3(x > 0 ? 58 : 48, 0, x * 6); else sh.RotationDegrees = new Vector3(0, 0, x * 7);
            Ball(sh, new Vector3(0, -0.035f, 0), 0.042f, doublet, new Vector3(1, 1.15f, 1));
            for (int j = 0; j < 4; j++)
                Box(sh, new Vector3(Mathf.Cos(j * 1.57f) * 0.041f, -0.04f, Mathf.Sin(j * 1.57f) * 0.041f), new Vector3(0.01f, 0.05f, 0.01f), slash, new Vector3(0, -j * 90, 0));
            Cyl(sh, new Vector3(0, -0.15f, 0), 0.028f, 0.2f, doublet, null, 12, 0.024f);
            Cyl(sh, new Vector3(0, -0.255f, 0), 0.03f, 0.02f, linen, null, 12);
            Ball(sh, new Vector3(0, -0.29f, 0), 0.022f, skin, new Vector3(0.8f, 1.2f, 0.6f));
            Ball(sh, new Vector3(-x * 0.016f, -0.28f, -0.008f), 0.008f, skin, new Vector3(1, 1.6f, 1)); // thumb
            if (seated && x > 0)
            {
                Cyl(sh, new Vector3(0, -0.33f, -0.01f), 0.0025f, 0.12f, Solid(new Color(0.85f, 0.82f, 0.72f), 0.7f), new Vector3(25, 0, 0), 6); // quill
                Box(sh, new Vector3(0, -0.37f, -0.03f), new Vector3(0.004f, 0.06f, 0.018f), linen, new Vector3(25, 0, 0));
            }
        }

        // legs: round trunk hose, white stockings with garters, buckled shoes
        foreach (int x in new[] { -1, 1 })
        {
            Ball(body, new Vector3(x * 0.05f, 0.40f, 0), 0.075f, hose, new Vector3(0.9f, 0.85f, 1f));
            for (int j = 0; j < 3; j++)
                Box(body, new Vector3(x * 0.05f + (j - 1) * 0.03f, 0.40f, -0.068f), new Vector3(0.01f, 0.09f, 0.01f), slash);
            var hip = new Node3D { Position = new Vector3(x * 0.05f, 0.36f, 0) };
            body.AddChild(hip);
            if (seated) hip.RotationDegrees = new Vector3(90, x * 4, 0);
            Cyl(hip, new Vector3(0, -0.09f, 0), 0.032f, 0.18f, linen, null, 12, 0.036f);
            Cyl(hip, new Vector3(0, -0.17f, 0), 0.035f, 0.016f, slash, null, 12);   // garter
            var knee = new Node3D { Position = new Vector3(0, -0.18f, 0) };
            hip.AddChild(knee);
            if (seated) knee.RotationDegrees = new Vector3(-90, 0, 0);
            Cyl(knee, new Vector3(0, -0.085f, 0), 0.025f, 0.17f, linen, null, 12, 0.031f);
            Box(knee, new Vector3(0, -0.18f, -0.025f), new Vector3(0.05f, 0.04f, 0.1f), shoe);
            Ball(knee, new Vector3(0, -0.18f, -0.075f), 0.025f, shoe, new Vector3(1, 0.8f, 1));
            Box(knee, new Vector3(0, -0.158f, -0.045f), new Vector3(0.028f, 0.02f, 0.006f), brass);
        }
    }

    /// <summary>The UV lamp, a hand torch (user 2026-12-27; it was a bead on a battery): a steel barrel wound with copper wire over the cell,
    /// knurled bands, a slide switch, a finned head, and a violet crystal in a polished dish behind a wire guard. Points along -z. "Glow": lit.</summary>
    static void UvLamp(Node3D r)
    {
        const float Y = 0.03f; var o = new Vector3(0, Y, 0); var x90 = new Vector3(90, 0, 0); var body = Solid(new Color(0.21f, 0.23f, 0.25f), 0.5f, 0.35f); var dark = Solid(new Color(0.07f, 0.07f, 0.08f), 0.9f); var cu = Solid(new Color(0.62f, 0.33f, 0.15f), 0.42f, 0.4f); var steel = Solid(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.4f); Vector3 Z(float z) => new(0, Y, z);
        Cyl(r, Z(0.035f), 0.0168f, 0.15f, body, x90, 40); foreach (var (a, b) in new[] { (-0.03f, -0.006f), (0.078f, 0.1f) }) for (float z = a; z <= b; z += 0.0044f) Torus(r, Z(z), 0.0169f, 0.0012f, dark, x90);
        var coil = new System.Collections.Generic.List<Vector3>(); for (int i = 0; i <= 16 * 14; i++) { float a = i * Mathf.Tau / 16; coil.Add(Z(0.002f + 0.07f * i / 224f) + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.0176f); } Tube(r, coil, _ => 0.0014f, cu, 448, 6);   // the winding
        Tube(r, new[] { Z(0.002f) + new Vector3(0.0176f, 0, 0), Z(-0.02f) + new Vector3(0.0215f, 0.004f, 0), Z(-0.05f) + new Vector3(0.0225f, 0.004f, 0), Z(-0.064f) + new Vector3(0.02f, 0.002f, 0) }, _ => 0.0014f, cu, 20, 6);
        Cyl(r, Z(0.119f), 0.0186f, 0.022f, body, x90, 40); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Box(r, Z(0.119f) + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.0187f, new Vector3(0.0022f, 0.0024f, 0.018f), dark, new Vector3(0, 0, Mathf.RadToDeg(a))); } Torus(r, Z(0.137f), 0.0078f, 0.0014f, steel, new Vector3(0, 0, 90));   // tail cap, a ring to hang it by
        Box(r, o + new Vector3(0, 0.0182f, -0.018f), new Vector3(0.0115f, 0.004f, 0.027f), dark); Box(r, o + new Vector3(0, 0.0212f, -0.023f), new Vector3(0.0075f, 0.0035f, 0.0095f), Solid(new Color(0.45f, 0.2f, 0.72f), 0.6f));   // the switch
        Cyl(r, Z(-0.046f), 0.0195f, 0.03f, body, x90, 40); for (int i = 0; i < 5; i++) Cyl(r, Z(-0.035f - i * 0.0055f), 0.0225f, 0.0021f, steel, x90, 40);   // cooling fins
        Tube(r, new[] { Z(-0.058f), Z(-0.068f), Z(-0.08f), Z(-0.1f) }, t => t < 0.34f ? 0.021f : t < 0.67f ? 0.0265f : 0.0315f, body, 24, 40); Torus(r, Z(-0.104f), 0.0308f, 0.0026f, steel, x90); Torus(r, Z(-0.113f), 0.0295f, 0.0036f, dark, x90);
        // the dish, the crystal, the lens and its guard
        Cyl(r, Z(-0.1095f), 0.027f, 0.002f, Solid(new Color(0.34f, 0.32f, 0.42f), 0.25f, 0.5f), x90, 40); Torus(r, Z(-0.1108f), 0.0165f, 0.001f, steel, x90); Cyl(r, Z(-0.1125f), 0.0062f, 0.007f, Solid(new Color(0.42f, 0.18f, 0.85f), 0.2f, 0, 0.9f), x90, 6, 0.002f);
        for (int i = 0; i < 3; i++) { float a = Mathf.DegToRad(30 + i * 60); var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.0295f; Tube(r, new[] { Z(-0.1135f) + d, Z(-0.1215f), Z(-0.1135f) - d }, _ => 0.001f, steel, 16, 6); }
        var g = new Node3D { Name = "Glow" }; r.AddChild(g); foreach (var (rad, z, p, c) in new[] { (0.0262f, -0.1112f, 0.75f, new Color(0.42f, 0.16f, 1f)), (0.0105f, -0.1135f, 1.3f, new Color(0.75f, 0.6f, 1f)) }) { var m = Ball(g, Z(z), rad, AnnexModels18.Glow154(p, c), new Vector3(1, 1, 0.22f)); m.SetMeta(Sn.Of("own_mat"), true); m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
    }

    static void Tincture(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.03f, 0), 0.015f, 0.06f, Solid(new Color(0.55f, 0.32f, 0.08f), 0.2f), null, 12);
        Cyl(r, new Vector3(0, 0.068f, 0), 0.007f, 0.016f, Solid(new Color(0.3f, 0.2f, 0.12f), 0.9f), null, 8);
    }

    static void Wire(Node3D r) => Torus(r, new Vector3(0, 0.008f, 0), 0.035f, 0.007f, Solid(new Color(0.72f, 0.4f, 0.2f), 0.45f, 0.6f), null);

    static void Crystal(Node3D r) => Cyl(r, new Vector3(0, 0.025f, 0), 0.015f, 0.05f, Solid(new Color(0.6f, 0.45f, 0.95f), 0.15f), new Vector3(0, 0, 20), 6, 0.002f);
}
