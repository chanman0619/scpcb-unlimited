using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for the first round of the 101-200 batch (101, 103, 104, 107, 109, 111, 113, 123; user-approved cards
/// 2026-12-22). Metres, y up; items stand on y 0; furniture faces -z.</summary>
public static class AnnexModels13
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "ball104": Ball104(r); return true;
            case "box104": Box104(r); return true;
            case "arm104": Arm104(r); return true;
            case "gloves104": Gloves104(r); return true;
            case "hole123": Hole123(r); return true;
            case "table123": Table123(r); return true;
            case "lockbox101": Lockbox101(r); return true;
            case "cart101": Cart101(r); return true;
            case "ivbag103": IvBag103(r); return true;
            case "batt103": Battery103(r); return true;
            case "support103": Support103(r); return true;
            case "shoes103": Shoes103(r); return true;
            case "shell107": Shell107(r); return true;
            case "canteen109": Canteen109(r); return true;
            case "okra109": Okra109(r); return true;
            case "shelf109": Shelf109(r); return true;
            case "tongs101": Tongs101(r); return true;
            case "hatch101": Hatch101(r); return true;
            case "kit101": Kit101(r); return true;
            case "sink103": Sink103(r); return true;
            case "curtain103": Curtain103(r); return true;
            case "beaker107": Beaker107(r); return true;
            case "lettuce111": Lettuce111(r); return true;
            case "crate111": Crate111(r); return true;
            case "egg111": Egg111(r); return true;
            case "mister111": Mister111(r); return true;
            case "stone113": Stone113(r); return true;
            case "drawers113": Drawers113(r); return true;
        }
        if (name.StartsWith("snail111_") && int.TryParse(name[9..], out int k)) { Snail111(r, k); return true; }
        return false;
    }

    static Vector3 V(float x, float y, float z) => new(x, y, z);
    static StandardMaterial3D Steel => AnnexModels12.Steel;
    static StandardMaterial3D Dark => AnnexModels12.Dark;
    static StandardMaterial3D Paper => AnnexModels12.Paper;

    // ------------------------------------------------------------------ SCP-104
    public const float BallR = 0.0565f;   // 35.5 cm around
    static ImageTexture? _lines;

    /// <summary>Its pattern: thin black lines wandering over white, never crossing, as if one line ran round it for ever.</summary>
    static ImageTexture Lines104()
    {
        if (_lines != null) return _lines;
        const int N = 1024; var px = new byte[N * N / 2 * 3];
        System.Threading.Tasks.Parallel.For(0, N / 2, y =>
        {
            float v = y / (N / 2f) * Mathf.Pi, sv = Mathf.Sin(v), cv = Mathf.Cos(v);
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N * Mathf.Tau; var d = new Vector3(sv * Mathf.Cos(u), cv, sv * Mathf.Sin(u));
                // the direction is bent twice before the lines are read off it, so they fold into shapes that nearly mean something
                d += new Vector3(Mathf.Sin(d.Y * 4.1f + d.Z * 1.7f), Mathf.Sin(d.Z * 4.7f - d.X * 2.2f), Mathf.Sin(d.X * 4.3f + d.Y * 2.9f)) * 0.24f;
                d += new Vector3(Mathf.Sin(d.Z * 9.1f + 1), Mathf.Sin(d.X * 8.3f + 2), Mathf.Sin(d.Y * 9.7f)) * 0.075f;
                float f = d.Y * 7.6f + Mathf.Sin(d.X * 5.1f + d.Z * 2.3f) * 1.9f + Mathf.Sin(d.Z * 6.7f - d.Y * 3.1f) * 1.4f + Mathf.Sin((d.X - d.Z) * 9f) * 0.5f;
                float s = Mathf.Abs(Mathf.PosMod(f * 1.7f, 1f) - 0.5f) * 2, k = Mathf.SmoothStep(0.6f, 0.76f, s);
                int o = (y * N + x) * 3;   // black in the cut, the old wood's white a little yellow
                px[o] = (byte)Mathf.Lerp(232, 12, k); px[o + 1] = (byte)Mathf.Lerp(228, 11, k); px[o + 2] = (byte)Mathf.Lerp(214, 12, k);
            }
        });
        var img = Image.CreateFromData(N, N / 2, false, Image.Format.Rgb8, px); img.GenerateMipmaps();
        return _lines = ImageTexture.CreateFromImage(img);
    }

    static void Ball104(Node3D r)
    {
        Inst(new SphereMesh { Radius = BallR - 0.0035f, Height = (BallR - 0.0035f) * 2, RadialSegments = 48, Rings = 24 }, new StandardMaterial3D { AlbedoTexture = Lines104(), Roughness = 0.75f }, r, V(0, BallR, 0));
        var glass = Inst(new SphereMesh { Radius = BallR, Height = BallR * 2, RadialSegments = 48, Rings = 24 }, Own("glass104"), r, V(0, BallR, 0)); glass.SetMeta(Sn.Of("own_mat"), true);
    }

    /// <summary>A material with its own shader, which the view in the hand keeps ("own_mat", depth_squash).</summary>
    static ShaderMaterial Own(string shader) { if (!_own.TryGetValue(shader, out var m)) _own[shader] = m = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader") }; return m; }
    static readonly Dictionary<string, ShaderMaterial> _own = new();

    /// <summary>A steel box on a stand, its lid (child "Lid") hinged along the back edge. The ball sits at y 0.93.</summary>
    static void Box104(Node3D r)
    {
        var st = Steel; var dk = Dark;
        Box(r, V(0, 0.02f, 0), V(0.5f, 0.04f, 0.5f), dk);
        Cyl(r, V(0, 0.44f, 0), 0.06f, 0.8f, st);
        Box(r, V(0, 0.865f, 0), V(0.42f, 0.05f, 0.42f), st);
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, V(s * 0.2f, 0.98f, 0), V(0.02f, 0.18f, 0.42f), st);
            Box(r, V(0, 0.98f, s * 0.2f), V(0.38f, 0.18f, 0.02f), st);
        }
        Box(r, V(0, 0.897f, 0), V(0.37f, 0.014f, 0.37f), Solid(new Color(0.16f, 0.16f, 0.18f), 0.95f));   // the felt
        var lid = new Node3D { Name = "Lid", Position = V(0, 1.073f, 0.21f) };
        r.AddChild(lid);
        Box(lid, V(0, 0.01f, -0.21f), V(0.43f, 0.02f, 0.43f), st);
        Box(lid, V(0, 0.028f, -0.35f), V(0.12f, 0.016f, 0.03f), dk);
        // the keypad on the front
        Box(r, V(0, 0.98f, -0.219f), V(0.12f, 0.15f, 0.018f), dk);
        var key = Solid(new Color(0.75f, 0.75f, 0.72f), 0.6f);
        for (int i = 0; i < 12; i++) Box(r, V(-0.032f + i % 3 * 0.032f, 1.0f - i / 3 * 0.026f, -0.231f), V(0.022f, 0.017f, 0.007f), key);
        Box(r, V(0, 1.035f, -0.231f), V(0.09f, 0.022f, 0.007f), Solid(new Color(0.45f, 0.08f, 0.06f), 0.4f, 0, 0.7f));
    }

    /// <summary>A robot arm on a turntable: "Turn" (yaw), then "Shoulder" and "Elbow" pivoting about x. Claw at the end.</summary>
    static void Arm104(Node3D r)
    {
        var y = Solid(new Color(0.78f, 0.55f, 0.12f), 0.6f); var dk = Dark; var st = Steel;
        Cyl(r, V(0, 0.1f, 0), 0.3f, 0.2f, dk);
        var turn = new Node3D { Name = "Turn", Position = V(0, 0.2f, 0) }; r.AddChild(turn);
        Cyl(turn, V(0, 0.12f, 0), 0.2f, 0.24f, y);
        foreach (int s in new[] { -1, 1 }) Box(turn, V(s * 0.12f, 0.36f, 0), V(0.05f, 0.3f, 0.2f), y);
        var sh = new Node3D { Name = "Shoulder", Position = V(0, 0.45f, 0), RotationDegrees = V(-12, 0, 0) }; turn.AddChild(sh);
        Cyl(sh, V(0, 0, 0), 0.08f, 0.32f, dk, V(0, 0, 90));
        Box(sh, V(0, 0.45f, 0), V(0.13f, 0.8f, 0.15f), y);
        Cyl(sh, V(0.09f, 0.4f, 0), 0.018f, 0.7f, st);
        var el = new Node3D { Name = "Elbow", Position = V(0, 0.9f, 0), RotationDegrees = V(-78, 0, 0) }; sh.AddChild(el);
        Cyl(el, V(0, 0, 0), 0.08f, 0.22f, dk, V(0, 0, 90));
        Box(el, V(0, 0.36f, 0), V(0.1f, 0.62f, 0.11f), y);
        Cyl(el, V(0, 0.72f, 0), 0.05f, 0.1f, st);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3; var o = V(Mathf.Cos(a), 0, Mathf.Sin(a));
            Tube(el, new[] { V(0, 0.76f, 0) + o * 0.03f, V(0, 0.82f, 0) + o * 0.085f, V(0, 0.91f, 0) + o * 0.075f, V(0, 0.95f, 0) + o * 0.04f }, _ => 0.011f, st, 12, 8);
        }
    }

    /// <summary>A pair of thick insulated gauntlets, one lying on the other.</summary>
    static void Gloves104(Node3D r)
    {
        var a = Solid(new Color(0.42f, 0.24f, 0.1f), 0.95f); var b = Solid(new Color(0.34f, 0.19f, 0.08f), 0.95f);
        for (int g = 0; g < 2; g++)
        {
            var n = new Node3D { Position = V(g * 0.05f - 0.025f, 0.024f + g * 0.045f, g * 0.02f), RotationDegrees = V(0, g * 28 - 14, 0) }; r.AddChild(n);
            var m = g == 0 ? a : b;
            Ball(n, V(0, 0, 0), 0.055f, m, V(1, 0.42f, 1.15f));
            Tube(n, new[] { V(0, 0, 0.04f), V(0, 0, 0.12f), V(0, 0, 0.2f) }, t => 0.024f + t * 0.012f, m, 8, 12);
            for (int f = 0; f < 4; f++) Tube(n, new[] { V(-0.036f + f * 0.024f, 0, -0.04f), V(-0.04f + f * 0.027f, 0.004f, -0.115f + Mathf.Abs(f - 1.5f) * 0.008f) }, _ => 0.0135f, m, 5, 8);
            Tube(n, new[] { V(0.045f, 0, 0.01f), V(0.08f, 0.002f, -0.045f) }, _ => 0.015f, m, 5, 8);
        }
    }

    // ------------------------------------------------------------------ SCP-123
    public const float CageR = 0.325f;
    static ArrayMesh? _cage;

    /// <summary>The cage: a geodesic sphere of 60 open triangles (a pentakis dodecahedron), 90 struts, one mesh.</summary>
    static ArrayMesh Cage()
    {
        if (_cage != null) return _cage;
        float p = (1 + Mathf.Sqrt(5)) / 2;
        var ico = new List<Vector3>(); var dod = new List<Vector3>();
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
        {
            ico.Add(V(0, a, b * p)); ico.Add(V(a, b * p, 0)); ico.Add(V(b * p, 0, a));
            dod.Add(V(a / p, 0, b * p)); dod.Add(V(0, b * p, a / p)); dod.Add(V(b * p, a / p, 0));
            foreach (int c in new[] { -1, 1 }) dod.Add(V(a, b, c));
        }
        for (int i = 0; i < ico.Count; i++) ico[i] = ico[i].Normalized();
        for (int i = 0; i < dod.Count; i++) dod[i] = dod[i].Normalized();
        var st = new SurfaceTool();
        void Strut(Vector3 a, Vector3 b)
        {
            Vector3 p0 = a * CageR, p1 = b * CageR, up = (p1 - p0).Normalized();
            var x = up.Cross(Mathf.Abs(up.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
            st.AppendFrom(new CylinderMesh { TopRadius = 0.0075f, BottomRadius = 0.0075f, Height = p0.DistanceTo(p1), RadialSegments = 8, Rings = 1 }, 0, new Transform3D(new Basis(x, up, x.Cross(up)), (p0 + p1) / 2 + V(0, CageR, 0)));
        }
        // (these two solids are duals here: each icosahedron corner sits over a dodecahedron face, 0.65 from its five corners)
        foreach (var i in ico) foreach (var d in dod) if (i.DistanceTo(d) < 0.7f) Strut(i, d);
        for (int i = 0; i < dod.Count; i++) for (int j = i + 1; j < dod.Count; j++) if (dod[i].DistanceTo(dod[j]) < 0.75f) Strut(dod[i], dod[j]);
        var knob = new SphereMesh { Radius = 0.016f, Height = 0.032f, RadialSegments = 8, Rings = 4 };
        foreach (var q in ico) st.AppendFrom(knob, 0, new Transform3D(Basis.Identity, q * CageR + V(0, CageR, 0)));
        foreach (var q in dod) st.AppendFrom(knob, 0, new Transform3D(Basis.Identity, q * CageR + V(0, CageR, 0)));
        return _cage = st.Commit();
    }

    /// <summary>The cage, its sixty triangles bolted at every corner, and in the middle the point that bends the light.</summary>
    static void Hole123(Node3D r)
    {
        r.AddChild(new MeshInstance3D { Mesh = Cage(), MaterialOverride = Solid(new Color(0.4f, 0.41f, 0.43f), 0.6f, 0.15f) });
        r.AddChild(new MeshInstance3D { Mesh = Hubs(), MaterialOverride = Solid(new Color(0.2f, 0.205f, 0.215f), 0.55f, 0.2f) });
        // the Foundation's tag, wired to a strut
        Box(r, V(0, CageR * 1.97f, -CageR * 0.27f), V(0.075f, 0.002f, 0.035f), Solid(new Color(0.62f, 0.48f, 0.08f), 0.85f), V(-16, 0, 0));
        Box(r, V(0, CageR * 1.97f + 0.0014f, -CageR * 0.27f), V(0.055f, 0.0012f, 0.006f), Dark, V(-16, 0, 0));
        Ball(r, V(0, CageR, 0), 0.006f, AnnexKit.Flat(Colors.Black, true));
        var lens = new MeshInstance3D { Name = "Ring", Mesh = new QuadMesh { Size = new Vector2(0.4f, 0.4f) }, MaterialOverride = Own("hole123"), Position = V(0, CageR, 0), ExtraCullMargin = 0.3f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        lens.SetMeta(Sn.Of("own_mat"), true); r.AddChild(lens);
    }

    static ArrayMesh? _hubs;
    static ArrayMesh Hubs()
    {
        if (_hubs != null) return _hubs;
        var st = new SurfaceTool();
        var plate = new CylinderMesh { TopRadius = 0.021f, BottomRadius = 0.025f, Height = 0.009f, RadialSegments = 12, Rings = 1 }; var bolt = new CylinderMesh { TopRadius = 0.0085f, BottomRadius = 0.0085f, Height = 0.007f, RadialSegments = 6, Rings = 1 };
        foreach (var q in Corners().ico.Concat(Corners().dod))
        {
            var x = q.Cross(Mathf.Abs(q.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var b = new Basis(x, q, x.Cross(q));
            st.AppendFrom(plate, 0, new Transform3D(b, q * (CageR + 0.009f) + V(0, CageR, 0))); st.AppendFrom(bolt, 0, new Transform3D(b, q * (CageR + 0.0165f) + V(0, CageR, 0)));
        }
        return _hubs = st.Commit();
    }

    /// <summary>The cage's 32 corners, as directions: an icosahedron's and a dodecahedron's.</summary>
    static (List<Vector3> ico, List<Vector3> dod) Corners()
    {
        float p = (1 + Mathf.Sqrt(5)) / 2; var ico = new List<Vector3>(); var dod = new List<Vector3>();
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
        {
            ico.Add(V(0, a, b * p).Normalized()); ico.Add(V(a, b * p, 0).Normalized()); ico.Add(V(b * p, 0, a).Normalized());
            dod.Add(V(a / p, 0, b * p).Normalized()); dod.Add(V(0, b * p, a / p).Normalized()); dod.Add(V(b * p, a / p, 0).Normalized());
            foreach (int c in new[] { -1, 1 }) dod.Add(V(a, b, c).Normalized());
        }
        return (ico, dod);
    }

    /// <summary>A heavy steel table bolted down, a cradle ring on top (y 0.8), four chain anchors and hanging straps.</summary>
    static void Table123(Node3D r)
    {
        var st = Steel; var dk = Dark;
        Box(r, V(0, 0.76f, 0), V(1.5f, 0.08f, 1.5f), st);
        Box(r, V(0, 0.38f, 0), V(0.7f, 0.68f, 0.7f), dk);
        Box(r, V(0, 0.02f, 0), V(1.3f, 0.04f, 1.3f), dk);
        Torus(r, V(0, 0.815f, 0), 0.2f, 0.022f, dk);
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
        {
            Cyl(r, V(x * 0.55f, 0.055f, z * 0.55f), 0.04f, 0.03f, st);
            Box(r, V(x * 0.62f, 0.82f, z * 0.62f), V(0.1f, 0.04f, 0.1f), dk);
            // a chain, unhooked, lying over the edge
            for (int k = 0; k < 9; k++)
            {
                var c = k < 4 ? V(x * (0.62f + k * 0.035f), 0.852f, z * 0.62f) : V(x * 0.775f, 0.83f - (k - 4) * 0.045f, z * 0.62f);
                Torus(r, c, 0.02f, 0.0055f, st, k % 2 == 0 ? V(0, 0, 0) : V(90, 0, 40));
            }
        }
    }

    // ------------------------------------------------------------------ SCP-101
    /// <summary>A fireproof lockbox standing open (door child "Door"), lined, empty but for scratches. Front -z.</summary>
    static void Lockbox101(Node3D r)
    {
        var g = Solid(new Color(0.3f, 0.34f, 0.31f), 0.75f); var line = Solid(new Color(0.55f, 0.53f, 0.48f), 0.95f); var dk = Dark;
        Box(r, V(0, 0.02f, 0), V(0.7f, 0.04f, 0.6f), g); Box(r, V(0, 0.72f, 0), V(0.7f, 0.04f, 0.6f), g);
        foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.33f, 0.37f, 0), V(0.04f, 0.66f, 0.6f), g);
        Box(r, V(0, 0.37f, 0.28f), V(0.62f, 0.66f, 0.04f), g);
        Box(r, V(0, 0.37f, 0.254f), V(0.61f, 0.65f, 0.01f), line);
        Box(r, V(0, 0.047f, -0.02f), V(0.6f, 0.012f, 0.52f), line);
        var rng = new Random(101);
        for (int i = 0; i < 16; i++) Box(r, V((float)rng.NextDouble() * 0.5f - 0.25f, 0.1f + (float)rng.NextDouble() * 0.5f, 0.247f), V(0.1f, 0.004f, 0.003f), dk, V(0, 0, -30 + i % 3 * 14));
        var d = new Node3D { Name = "Door", Position = V(-0.35f, 0.37f, -0.3f), RotationDegrees = V(0, 112, 0) }; r.AddChild(d);
        Box(d, V(0.35f, 0, -0.03f), V(0.7f, 0.74f, 0.06f), g);
        Cyl(d, V(0.55f, 0, -0.08f), 0.06f, 0.03f, dk, V(90, 0, 0));
        Box(d, V(0.55f, -0.14f, -0.075f), V(0.03f, 0.12f, 0.025f), Steel);
    }

    /// <summary>A flat waste cart with bin bags and a biohazard-orange drum.</summary>
    static void Cart101(Node3D r)
    {
        var st = Steel; var bag = Solid(new Color(0.05f, 0.05f, 0.055f), 0.45f);
        Box(r, V(0, 0.2f, 0), V(0.7f, 0.05f, 1.1f), st);
        foreach (int x in new[] { -1, 1 })
        {
            foreach (int z in new[] { -1, 1 }) Cyl(r, V(x * 0.28f, 0.075f, z * 0.45f), 0.075f, 0.05f, Dark, V(0, 0, 90));
            Cyl(r, V(x * 0.3f, 0.62f, 0.5f), 0.016f, 0.8f, st);
        }
        Cyl(r, V(0, 1.0f, 0.5f), 0.016f, 0.62f, st, V(0, 0, 90));
        Blob(r, V(-0.13f, 0.42f, 0.18f), 0.24f, bag, V(0.8f, 0.9f, 0.9f), 1, 0.2f);
        Blob(r, V(0.16f, 0.4f, 0.24f), 0.21f, bag, V(0.8f, 0.9f, 0.9f), 2, 0.2f);
        Blob(r, V(-0.02f, 0.68f, 0.24f), 0.19f, bag, V(1, 0.8f, 1), 3, 0.2f);
        Cyl(r, V(0.05f, 0.43f, -0.28f), 0.19f, 0.4f, Solid(new Color(0.72f, 0.33f, 0.08f), 0.7f));
        Cyl(r, V(0.05f, 0.646f, -0.28f), 0.206f, 0.03f, Dark);
    }

    // ------------------------------------------------------------------ SCP-103
    static void IvBag103(Node3D r)
    {
        Inst(AnnexMeshX.RoundBox(V(0.11f, 0.028f, 0.17f), 0.012f), new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.9f, 0.93f, 0.75f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.25f }, r, V(0, 0.018f, 0));
        Box(r, V(0, 0.037f, -0.01f), V(0.075f, 0.002f, 0.08f), Paper);
        Box(r, V(0, 0.0415f, -0.03f), V(0.06f, 0.002f, 0.012f), Solid(new Color(0.1f, 0.25f, 0.6f), 0.7f));
        Cyl(r, V(0, 0.016f, 0.1f), 0.005f, 0.045f, Solid(new Color(0.85f, 0.85f, 0.82f), 0.5f), V(90, 0, 0));
    }

    /// <summary>A life-support backup cell: a grey brick with a handle and two terminals.</summary>
    static void Battery103(Node3D r)
    {
        Box(r, V(0, 0.055f, 0), V(0.14f, 0.11f, 0.2f), Solid(new Color(0.22f, 0.24f, 0.27f), 0.7f));
        Box(r, V(0, 0.055f, -0.103f), V(0.11f, 0.07f, 0.006f), Solid(new Color(0.8f, 0.62f, 0.1f), 0.8f));
        Cyl(r, V(-0.04f, 0.118f, -0.06f), 0.012f, 0.016f, Solid(new Color(0.65f, 0.12f, 0.1f), 0.5f)); Cyl(r, V(0.04f, 0.118f, -0.06f), 0.012f, 0.016f, Dark);
        Tube(r, new[] { V(-0.05f, 0.11f, 0.05f), V(-0.04f, 0.145f, 0.05f), V(0.04f, 0.145f, 0.05f), V(0.05f, 0.11f, 0.05f) }, _ => 0.008f, Dark, 16, 8);
    }

    /// <summary>The power and drip station for the bed: a cabinet with a battery bay, a drip hook and a display ("Panel").</summary>
    static void Support103(Node3D r)
    {
        var w = Solid(new Color(0.78f, 0.8f, 0.8f), 0.65f);
        Box(r, V(0, 0.55f, 0), V(0.55f, 1.1f, 0.42f), w);
        Box(r, V(0, 0.4f, -0.213f), V(0.4f, 0.26f, 0.008f), Dark);
        Box(r, V(0, 0.4f, -0.222f), V(0.3f, 0.16f, 0.01f), Solid(new Color(0.8f, 0.62f, 0.1f), 0.8f));
        Box(r, V(0, 0.86f, -0.215f), V(0.44f, 0.3f, 0.012f), Solid(new Color(0.03f, 0.05f, 0.045f), 0.4f));
        r.AddChild(new Node3D { Name = "Panel", Position = V(0, 0.86f, -0.2235f) });
        Cyl(r, V(0.2f, 1.5f, 0.1f), 0.012f, 0.8f, Steel);
        Cyl(r, V(0.2f, 1.88f, 0), 0.008f, 0.22f, Steel, V(90, 0, 0));
        var bag = new Node3D { Name = "Bag", Position = V(0.2f, 1.7f, -0.09f), RotationDegrees = V(-90, 0, 0) }; r.AddChild(bag);
        IvBag103(bag);
    }

    /// <summary>A small pair of worn canvas shoes, side by side, laces tied.</summary>
    static void Shoes103(Node3D r)
    {
        var c = Solid(new Color(0.23f, 0.33f, 0.48f), 0.95f); var s = Solid(new Color(0.85f, 0.83f, 0.77f), 0.8f);
        foreach (int k in new[] { -1, 1 })
        {
            float x = k * 0.05f;
            Inst(AnnexMeshX.RoundBox(V(0.07f, 0.02f, 0.2f), 0.009f), s, r, V(x, 0.0115f, 0));
            Ball(r, V(x, 0.034f, -0.045f), 0.04f, c, V(0.78f, 0.62f, 1.25f));
            Ball(r, V(x, 0.045f, 0.05f), 0.04f, c, V(0.78f, 0.95f, 1.05f));
            Ball(r, V(x, 0.078f, 0.052f), 0.026f, Dark, V(0.85f, 0.25f, 1.1f));
            for (int i = 0; i < 3; i++) Box(r, V(x, 0.0625f + i * 0.005f, -0.03f + i * 0.02f), V(0.035f, 0.004f, 0.005f), s);
        }
    }

    // ------------------------------------------------------------------ SCP-107
    /// <summary>A tortoise shell ~26 cm long, empty, hollow side down: scutes over the dome, the rim child "Rim" (glows red).</summary>
    /// <summary>The top half of a sea turtle's shell, 30 cm long, hollow: a keel row of plates, a row down each side, a rim of
    /// small ones (drawn into the shell itself: grooves between, a paler ring and a dark heart in each), the edge red. Front -z.</summary>
    static void Shell107(Node3D r)
    {
        const float L = 0.15f, Wd = 0.122f, Hh = 0.092f;
        Vector3 P(float u, float v, float k) { float e = Mathf.Cos(v), n = Mathf.Sin(u); return V(Mathf.Cos(u) * e * Wd * k * (1 - 0.16f * Mathf.Max(0, n) * n), Mathf.Pow(Mathf.Max(0, Mathf.Sin(v)), 0.85f) * Hh * k + 0.012f, n * e * L * k * (n > 0 ? 1.08f : 1)); }
        // plate centres, as (x, z) seen from above
        var big = new List<Vector2>(); foreach (float z in new[] { -0.108f, -0.056f, 0f, 0.056f, 0.112f }) big.Add(new Vector2(0, z));
        foreach (int q in new[] { -1, 1 }) foreach (float z in new[] { -0.082f, -0.028f, 0.03f, 0.086f }) big.Add(new Vector2(q * (Mathf.Abs(z) > 0.05f ? 0.056f : 0.068f), z));
        Color dark = new(0.13f, 0.08f, 0.035f), brown = new(0.36f, 0.23f, 0.1f), pale = new(0.56f, 0.41f, 0.2f);
        const int U = 132, W = 44; var pos = new Vector3[U + 1, W + 1]; var col = new Color[U + 1, W + 1];
        for (int a = 0; a <= U; a++) for (int b = 0; b <= W; b++)
            {
                float u = a * Mathf.Tau / U, v = b * Mathf.Pi / 2 / W; var p = P(u, v, 1); float groove, d1; int id;
                if (v < 0.27f) { float t = u / Mathf.Tau * 24, f = Mathf.Abs(t - Mathf.Floor(t) - 0.5f) * 2; groove = Mathf.Min((1 - f) * 3.2f, (0.27f - v) * 14); d1 = 0.35f + f * 0.5f; id = (int)t; }
                else
                {
                    float m1 = 9, m2 = 9; id = 0; for (int k = 0; k < big.Count; k++) { float d = new Vector2(p.X * 1.05f, p.Z).DistanceTo(big[k]); if (d < m1) { m2 = m1; m1 = d; id = k; } else if (d < m2) m2 = d; }
                    groove = Mathf.Min((m2 - m1) * 95, (v - 0.27f) * 14); d1 = m1 / 0.034f;
                }
                groove = Mathf.Clamp(groove, 0, 1); float ring = 0.5f + 0.5f * Mathf.Sin(d1 * 15 + id);
                var c = brown.Lerp(pale, Mathf.Clamp(1.15f - d1, 0, 1) * 0.7f).Lerp(dark, ring * 0.28f); if (d1 < 0.22f) c = c.Lerp(dark, 0.55f);
                col[a, b] = dark.Lerp(c, groove);
                pos[a, b] = P(u, v, 1 - 0.028f * (1 - groove) + 0.02f * Mathf.Clamp(1 - d1, 0, 1));
            }
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(0);
        for (int a = 0; a < U; a++) for (int b = 0; b < W; b++)
                foreach (var (x, y) in new[] { (a, b), (a + 1, b + 1), (a + 1, b), (a, b), (a, b + 1), (a + 1, b + 1) }) { st.SetColor(col[x, y]); st.AddVertex(pos[x, y]); }
        st.Index(); st.GenerateNormals();
        Inst(st.Commit(), new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.62f, CullMode = BaseMaterial3D.CullModeEnum.Disabled }, r);
        // the edge, red as if it had been dipped
        var pts = new List<Vector3>(); for (int i = 0; i <= 44; i++) pts.Add(P(i * Mathf.Tau / 44, 0, 1.005f));
        Tube(r, pts, _ => 0.0052f, Solid(new Color(0.42f, 0.07f, 0.04f), 0.55f), 88, 8).Name = "Rim";
    }

    // ------------------------------------------------------------------ SCP-109
    /// <summary>A dented army canteen in a canvas cover, cap on a chain.</summary>
    /// <summary>The Army's round canteen of 1899: two tin dishes soldered together in a stitched cotton cover, a spout with a
    /// cork on a chain, a black leather strap through three loops. Stands upright; flat faces to z.</summary>
    static void Canteen109(Node3D r)
    {
        var cloth = Solid(new Color(0.47f, 0.42f, 0.31f), 0.98f); var seam = Solid(new Color(0.33f, 0.29f, 0.2f), 1f); var tin = Solid(new Color(0.58f, 0.58f, 0.56f), 0.5f, 0.25f); var hide = Solid(new Color(0.07f, 0.055f, 0.045f), 0.7f); var cork = Solid(new Color(0.52f, 0.37f, 0.22f), 0.95f);
        const float R = 0.095f; var c = V(0, R + 0.002f, 0);
        // each half a shallow dish
        var half = Lathe(new[] { new Vector2(0.001f, 0.036f), new Vector2(0.035f, 0.0345f), new Vector2(0.065f, 0.028f), new Vector2(0.085f, 0.016f), new Vector2(R, 0.0f) }, 40, 1, true);
        Inst(half, cloth, r, c, V(90, 0, 0)); Inst(half, cloth, r, c, V(-90, 0, 0));
        Torus(r, c, R, 0.0035f, seam, V(90, 0, 0));
        foreach (int s in new[] { -1, 1 }) { Torus(r, c + V(0, 0, s * 0.0292f), 0.062f, 0.0013f, seam, V(90, 0, 0)); }
        // US, stencilled small on the front
        foreach (var (x, y, w, h) in new[] { (-0.017f, 0.0f, 0.004f, 0.02f), (-0.005f, 0.0f, 0.004f, 0.02f), (-0.011f, -0.009f, 0.008f, 0.004f), (0.011f, 0.009f, 0.013f, 0.0035f), (0.011f, 0, 0.013f, 0.0035f), (0.011f, -0.009f, 0.013f, 0.0035f), (0.0063f, 0.0045f, 0.0035f, 0.0055f), (0.0157f, -0.0045f, 0.0035f, 0.0055f) })
            Box(r, c + V(-x, y, -0.0365f), V(w, h, 0.002f), hide);
        // spout, cork, chain
        Cyl(r, c + V(0, R + 0.01f, 0), 0.0135f, 0.026f, tin, null, 18, 0.012f); Torus(r, c + V(0, R + 0.023f, 0), 0.0125f, 0.002f, tin);
        // the cork is a piece of its own ("Cork"), pulled and hung on its chain when someone drinks
        var ck = new Node3D { Name = "Cork", Position = c + V(0, R + 0.031f, 0) }; r.AddChild(ck);
        Cyl(ck, V(0, 0, 0), 0.0105f, 0.016f, cork, null, 14, 0.012f); Cyl(ck, V(0, 0.0095f, 0), 0.0085f, 0.003f, tin, null, 14); Torus(ck, V(0, 0.0155f, 0), 0.006f, 0.0014f, tin, V(90, 0, 0));
        Cyl(r, c + V(0, R + 0.0225f, 0), 0.009f, 0.002f, Dark, null, 14);   // the open mouth, under it
        r.AddChild(new Node3D { Name = "Spout", Position = c + V(0, R + 0.024f, 0) });
        for (int i = 0; i < 8; i++) { float t = i / 7f; Torus(r, c + V(0.008f + t * 0.02f, R + 0.04f - t * 0.034f + Mathf.Sin(t * Mathf.Pi) * 0.004f, 0), 0.0032f, 0.0008f, tin, i % 2 == 0 ? V(90, 0, 0) : V(0, 0, 50)); }
        // strap loops and the strap, hanging down one side
        foreach (float a in new[] { 40f, 140f, 270f }) { float q = Mathf.DegToRad(a); Box(r, c + V(Mathf.Cos(q), Mathf.Sin(q), 0) * (R + 0.003f), V(0.008f, 0.02f, 0.03f), tin, V(0, 0, a)); }
        var pts = new List<Vector3>();
        for (int i = 0; i <= 26; i++) { float q = Mathf.DegToRad(40 - i * 10); pts.Add(c + V(Mathf.Cos(q), Mathf.Sin(q), 0) * (R + 0.009f) + V(0, Mathf.Max(0, -Mathf.Sin(q)) * 0.007f, 0)); }
        Inst(AnnexMeshX.Ribbon(pts, _ => 0.02f, Vector3.Back), hide, r);
    }

    /// <summary>Open steel shelving, 1.0 x 0.42, four shelves of cartons, tins and jars. Front -z.</summary>
    static void Shelf109(Node3D r)
    {
        var post = Solid(new Color(0.33f, 0.36f, 0.37f), 0.75f); var shelf = Steel;
        foreach (int x in new[] { -1, 1 })
        {
            foreach (int z in new[] { -1, 1 }) Box(r, V(x * 0.49f, 0.98f, z * 0.2f), V(0.035f, 1.96f, 0.035f), post);
            Box(r, V(x * 0.49f, 1.2f, 0), V(0.012f, 0.03f, 0.36f), post, V(28, 0, 0)); Box(r, V(x * 0.49f, 0.6f, 0), V(0.012f, 0.03f, 0.36f), post, V(-28, 0, 0));
        }
        var rng = new Random(109); Color[] box = { new(0.42f, 0.32f, 0.2f), new(0.36f, 0.27f, 0.17f), new(0.3f, 0.36f, 0.38f), new(0.46f, 0.43f, 0.36f) };
        for (int s = 0; s < 4; s++)
        {
            float y = 0.14f + s * 0.56f;
            Box(r, V(0, y, 0), V(0.94f, 0.022f, 0.4f), shelf); Box(r, V(0, y - 0.022f, -0.193f), V(0.94f, 0.02f, 0.012f), post);
            float x = -0.42f;
            while (x < 0.34f)
            {
                int k = rng.Next(3); float w;
                if (k < 2 || s == 3 && k == 2)
                {
                    w = 0.16f + (float)rng.NextDouble() * 0.12f; float h = 0.12f + (float)rng.NextDouble() * 0.18f, d = 0.24f + (float)rng.NextDouble() * 0.08f; if (s == 3) h = Mathf.Min(h, 0.16f);
                    var q = new Node3D { Position = V(x + w / 2, y + 0.012f, 0.01f), RotationDegrees = V(0, (float)rng.NextDouble() * 8 - 4, 0) }; r.AddChild(q);
                    var col = box[rng.Next(4)];
                    Box(q, V(0, h / 2, 0), V(w, h, d), Solid(col, 0.95f)); Box(q, V(0, h + 0.002f, 0), V(0.045f, 0.004f, d + 0.004f), Solid(col.Lightened(0.25f), 0.9f)); Box(q, V(w * 0.12f, h * 0.45f, -d / 2 - 0.0025f), V(w * 0.45f, h * 0.35f, 0.005f), Paper);
                }
                else
                {
                    w = 0.1f; float h = 0.13f + (float)rng.NextDouble() * 0.06f; bool jar = rng.Next(2) == 0;
                    var m = jar ? Solid(new Color(0.25f, 0.33f, 0.24f), 0.35f) : Solid(new Color(0.5f, 0.51f, 0.5f), 0.6f, 0.15f);
                    foreach (float z in new[] { -0.08f, 0.05f }) { Cyl(r, V(x + 0.05f, y + 0.011f + h / 2, z), 0.042f, h, m, null, 18); Cyl(r, V(x + 0.05f, y + 0.011f + h + 0.008f, z), 0.036f, 0.018f, Dark, null, 16); }
                }
                x += w + 0.03f + (float)rng.NextDouble() * 0.06f;
            }
        }
    }

    /// <summary>Three pairs of long tongs and a bag frame on a wall board. Back at z 0, front -z.</summary>
    static void Tongs101(Node3D r)
    {
        Box(r, V(0, 1.35f, -0.012f), V(1.1f, 1.1f, 0.024f), Solid(new Color(0.3f, 0.29f, 0.26f), 0.95f));
        for (int i = 0; i < 3; i++)
        {
            float x = -0.38f + i * 0.24f; if (i == 1) { foreach (int s in new[] { -1, 1 }) Cyl(r, V(x + s * 0.02f, 1.78f, -0.045f), 0.006f, 0.05f, Dark, V(90, 0, 0)); continue; }   // one pair is out
            foreach (int s in new[] { -1, 1 })
            {
                Tube(r, new[] { V(x + s * 0.04f, 1.8f, -0.05f), V(x + s * 0.03f, 1.55f, -0.05f), V(x + s * 0.004f, 1.38f, -0.05f - s * 0.004f), V(x - s * 0.03f, 1.12f, -0.05f), V(x - s * 0.012f, 0.98f, -0.05f) }, _ => 0.0075f, Steel, 24, 8);
                Torus(r, V(x + s * 0.045f, 1.83f, -0.05f), 0.03f, 0.006f, Steel, V(90, 0, 0)); Cyl(r, V(x + s * 0.02f, 1.78f, -0.045f), 0.006f, 0.05f, Dark, V(90, 0, 0));
            }
            Cyl(r, V(x, 1.4f, -0.05f), 0.012f, 0.03f, Dark, V(90, 0, 0));
        }
        // the frame that holds a bag open
        Torus(r, V(0.33f, 1.45f, -0.05f), 0.15f, 0.009f, Steel, V(90, 0, 0)); foreach (int s in new[] { -1, 1 }) Cyl(r, V(0.33f + s * 0.1f, 1.18f, -0.05f), 0.007f, 0.32f, Steel);
        Box(r, V(0.33f, 1.03f, -0.05f), V(0.26f, 0.014f, 0.014f), Steel);
    }

    /// <summary>A steel waste hatch in the wall, dogged shut. Back at z 0, front -z.</summary>
    static void Hatch101(Node3D r)
    {
        var g = Solid(new Color(0.36f, 0.37f, 0.35f), 0.8f, 0.1f); var y = Solid(new Color(0.62f, 0.48f, 0.08f), 0.85f);
        Box(r, V(0, 1.1f, -0.03f), V(1.1f, 0.95f, 0.06f), Dark); Box(r, V(0, 1.1f, -0.08f), V(0.92f, 0.77f, 0.05f), g);
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.3f, 1.1f, -0.112f), V(0.06f, 0.7f, 0.016f), y); Cyl(r, V(-0.5f, 1.1f + s * 0.24f, -0.085f), 0.022f, 0.14f, Steel); }
        Torus(r, V(0.05f, 1.1f, -0.17f), 0.12f, 0.012f, Steel, V(90, 0, 0)); Cyl(r, V(0.05f, 1.1f, -0.145f), 0.022f, 0.08f, Steel, V(90, 0, 0));
        for (int i = 0; i < 3; i++) Cyl(r, V(0.05f, 1.1f, -0.17f), 0.007f, 0.22f, Steel, V(0, 0, i * 60));
        for (int i = 0; i < 12; i++) { float x = i < 6 ? -0.5f + i * 0.2f : -0.5f + (i - 6) * 0.2f; Cyl(r, V(x, i < 6 ? 1.53f : 0.67f, -0.066f), 0.012f, 0.014f, Steel, V(90, 0, 0), 8); }
    }

    /// <summary>The response cabinet: a glazed steel box with an eyewash bottle, dressings and a coiled hose. Back at z 0, front -z.</summary>
    static void Kit101(Node3D r)
    {
        var red = Solid(new Color(0.45f, 0.08f, 0.06f), 0.75f);
        Box(r, V(0, 1.4f, -0.01f), V(0.8f, 0.7f, 0.02f), red);
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.39f, 1.4f, -0.1f), V(0.02f, 0.7f, 0.16f), red); Box(r, V(0, 1.4f + s * 0.34f, -0.1f), V(0.76f, 0.02f, 0.16f), red); }
        Box(r, V(0, 1.4f, -0.19f), V(0.79f, 0.69f, 0.006f), AnnexMesh.Glass);
        for (int i = 0; i < 4; i++) Torus(r, V(-0.2f, 1.42f, -0.045f - i * 0.0285f), 0.13f - i % 2 * 0.012f, 0.013f, Dark, V(90, 0, 0));
        Box(r, V(0.18f, 1.36f, -0.1f), V(0.34f, 0.012f, 0.14f), Steel);
        Cyl(r, V(0.1f, 1.45f, -0.1f), 0.035f, 0.16f, Solid(new Color(0.3f, 0.5f, 0.42f), 0.5f), null, 16); Cyl(r, V(0.1f, 1.54f, -0.1f), 0.014f, 0.03f, Paper);
        Box(r, V(0.25f, 1.41f, -0.1f), V(0.14f, 0.09f, 0.1f), Paper); Box(r, V(0.25f, 1.1f + 0.05f, -0.1f), V(0.18f, 0.12f, 0.1f), Solid(new Color(0.5f, 0.45f, 0.3f), 0.9f));
    }

    /// <summary>A scrub sink on the wall with a mirror and a towel box. Back at z 0, front -z.</summary>
    static void Sink103(Node3D r)
    {
        var w = Solid(new Color(0.5f, 0.53f, 0.55f), 0.5f, 0.15f);
        Box(r, V(0, 0.72f, -0.243f), V(0.72f, 0.05f, 0.482f), w);
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.335f, 0.8f, -0.24f), V(0.03f, 0.13f, 0.46f), w); Box(r, V(0, 0.8f, s < 0 ? -0.455f : -0.028f), V(0.639f, 0.122f, 0.03f), w); }
        Box(r, V(0, 0.965f, -0.024f), V(0.69f, 0.2f, 0.046f), w);
        Cyl(r, V(0, 0.747f, -0.24f), 0.025f, 0.006f, Steel); Tube(r, new[] { V(0, 0.7f, -0.24f), V(0, 0.45f, -0.24f), V(0, 0.38f, -0.16f), V(0, 0.45f, -0.08f), V(0, 0.45f, 0) }, _ => 0.022f, Steel, 24, 10);
        Tube(r, new[] { V(0, 0.97f, -0.04f), V(0, 1.12f, -0.07f), V(0, 1.14f, -0.17f), V(0, 1.07f, -0.2f) }, _ => 0.011f, Steel, 24, 10);
        foreach (int s in new[] { -1, 1 }) { Cyl(r, V(s * 0.1f, 0.99f, -0.055f), 0.014f, 0.05f, Steel, V(90, 0, 0)); Box(r, V(s * 0.1f, 0.99f, -0.11f), V(0.014f, 0.014f, 0.09f), Steel); }
        Box(r, V(0.52f, 1.3f, -0.06f), V(0.26f, 0.32f, 0.12f), Steel); Box(r, V(0.52f, 1.13f, -0.08f), V(0.18f, 0.05f, 0.01f), Paper);
        Box(r, V(0, 1.55f, -0.012f), V(0.56f, 0.66f, 0.024f), Steel); Box(r, V(0, 1.55f, -0.0275f), V(0.5f, 0.6f, 0.005f), Solid(new Color(0.42f, 0.47f, 0.48f), 0.25f, 0.2f));
    }

    /// <summary>A ward curtain bunched to one side on a ceiling rail (rail 2.4 m along x at y 2.35).</summary>
    static void Curtain103(Node3D r)
    {
        Cyl(r, V(0, 2.35f, 0), 0.014f, 2.4f, Steel, V(0, 0, 90)); foreach (int s in new[] { -1, 1 }) Cyl(r, V(s * 1.1f, 2.7f, 0), 0.01f, 0.7f, Steel);
        var pts = new List<Vector3>(); for (int i = 0; i <= 44; i++) pts.Add(V(-1.15f + i * 0.0165f, 1.28f, Mathf.Sin(i * 1.15f) * 0.055f));
        var m = (StandardMaterial3D)Solid(new Color(0.42f, 0.55f, 0.53f), 0.97f).Duplicate(); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        Inst(AnnexMeshX.Ribbon(pts, _ => 2.02f, Vector3.Up), m, r);
        for (int i = 0; i < 9; i++) Torus(r, V(-1.13f + i * 0.085f, 2.335f, 0), 0.021f, 0.003f, Dark, V(0, 0, 90));
    }

    /// <summary>A rack of the liquids that have been through SCP-107: six stoppered flasks with labels.</summary>
    static void Beaker107(Node3D r)
    {
        Box(r, V(0, 0.012f, 0), V(0.62f, 0.024f, 0.16f), AnnexModels12.Wood); Box(r, V(0, 0.15f, 0.07f), V(0.62f, 0.02f, 0.02f), AnnexModels12.Wood);
        foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.3f, 0.08f, 0.07f), V(0.02f, 0.13f, 0.02f), AnnexModels12.Wood);
        Color[] c = { new(0.6f, 0.72f, 0.78f), new(0.2f, 0.11f, 0.05f), new(0.75f, 0.72f, 0.5f), new(0.5f, 0.6f, 0.16f), new(0.35f, 0.05f, 0.04f), new(0.65f, 0.66f, 0.66f) };
        for (int i = 0; i < 6; i++)
        {
            float x = -0.25f + i * 0.1f;
            Cyl(r, V(x, 0.075f, 0), 0.034f, 0.1f, Solid(c[i], 0.3f), null, 18, 0.028f); Cyl(r, V(x, 0.147f, 0), 0.028f, 0.044f, Solid(new Color(0.66f, 0.7f, 0.7f), 0.3f), null, 18, 0.012f); Cyl(r, V(x, 0.182f, 0), 0.012f, 0.026f, Solid(new Color(0.5f, 0.36f, 0.22f), 0.95f), null, 12, 0.014f);
            Box(r, V(x, 0.07f, -0.0345f), V(0.034f, 0.03f, 0.003f), Paper);
        }
    }

    static void Okra109(Node3D r)
    {
        var pot = Solid(new Color(0.55f, 0.28f, 0.16f), 0.9f); var g = Solid(new Color(0.2f, 0.4f, 0.13f), 0.8f); var pod = Solid(new Color(0.42f, 0.6f, 0.22f), 0.7f);
        Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.075f, 0), new Vector2(0.1f, 0.16f), new Vector2(0.11f, 0.165f), new Vector2(0.11f, 0.185f), new Vector2(0.092f, 0.185f), new Vector2(0.088f, 0.165f), new Vector2(0.001f, 0.165f) }, 24), pot, r);
        Cyl(r, V(0, 0.16f, 0), 0.087f, 0.02f, Solid(new Color(0.12f, 0.08f, 0.05f), 1f));
        Tube(r, new[] { V(0, 0.16f, 0), V(0.02f, 0.4f, 0.01f), V(-0.01f, 0.66f, 0) }, t => 0.011f - t * 0.005f, g, 12, 8);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, y = 0.27f + i * 0.045f; var d = V(Mathf.Cos(a), 0.35f, Mathf.Sin(a)); var c = V(0.01f, y, 0);
            Tube(r, new[] { c, c + d * 0.11f }, _ => 0.003f, g, 4, 5);
            Ball(r, c + d * 0.15f, 0.055f, g, V(1, 0.12f, 1));
            if (i % 2 == 0) Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.01f, 0.004f), new Vector2(0.009f, 0.045f), new Vector2(0.0005f, 0.09f) }, 5), pod, r, V(0.01f, y, 0) + V(-d.X, 0, -d.Z) * 0.018f, V(0, 0, 12 * Mathf.Sign(d.X)));
        }
    }

    // ------------------------------------------------------------------ SCP-111
    static void Lettuce111(Node3D r)
    {
        var a = Solid(new Color(0.55f, 0.72f, 0.32f), 0.8f); var b = Solid(new Color(0.42f, 0.62f, 0.24f), 0.8f);
        Blob(r, V(0, 0.075f, 0), 0.07f, a, null, 7, 0.16f);
        for (int i = 0; i < 6; i++) { float t = i * Mathf.Tau / 6; Ball(r, V(Mathf.Cos(t) * 0.05f, 0.06f, Mathf.Sin(t) * 0.05f), 0.05f, i % 2 == 0 ? b : a, V(0.75f, 1.05f, 0.75f)); }
    }

    static void Crate111(Node3D r)
    {
        var w = AnnexModels12.Wood;
        Box(r, V(0, 0.02f, 0), V(0.62f, 0.03f, 0.42f), w);
        for (int k = 0; k < 3; k++)
        {
            foreach (int s in new[] { -1, 1 }) { Box(r, V(0, 0.08f + k * 0.09f, s * 0.21f), V(0.62f, 0.07f, 0.016f), w); Box(r, V(s * 0.302f, 0.08f + k * 0.09f, 0), V(0.016f, 0.07f, 0.4f), w); }
        }
        for (int i = 0; i < 6; i++) { var n = new Node3D { Position = V(-0.19f + i % 3 * 0.19f, 0.14f, -0.09f + i / 3 * 0.18f), RotationDegrees = V(0, i * 50, 0) }; r.AddChild(n); Lettuce111(n); }
    }

    static void Egg111(Node3D r)
    {
        Ball(r, V(0, 0.04f, 0), 0.034f, Solid(new Color(0.82f, 0.74f, 0.58f), 0.6f), V(1, 1.18f, 1));
        for (int i = 0; i < 12; i++) { float a = i * 2.4f, y = -0.7f + i * 0.12f, q = Mathf.Sqrt(1 - y * y); Ball(r, V(Mathf.Cos(a) * q * 0.0335f, 0.04f + y * 0.0395f, Mathf.Sin(a) * q * 0.0335f), 0.0045f, Solid(new Color(0.55f, 0.2f, 0.12f), 0.7f), V(1, 1, 1)); }
    }

    /// <summary>A misting head on a drop pipe, hanging down from y 0.</summary>
    static void Mister111(Node3D r)
    {
        Cyl(r, V(0, -0.15f, 0), 0.014f, 0.3f, Steel); Cyl(r, V(0, -0.32f, 0), 0.035f, 0.04f, Dark, null, 16, 0.02f);
    }

    /// <summary>The six kinds (Document SCP-111-a). 20 cm long; faces -z. The body leans with "Head"; the shell is "Shell".</summary>
    static void Snail111(Node3D r, int kind)
    {
        (Color body, Color shell, Color mark)[] pal =
        {
            (new(0.78f, 0.1f, 0.06f), new(0.68f, 0.53f, 0.33f), new(0.3f, 0.2f, 0.1f)),     // Slimybelly: fire-engine red, speckled tan shell
            (new(0.92f, 0.78f, 0.2f), new(0.8f, 0.68f, 0.42f), new(0.35f, 0.22f, 0.1f)),    // Oozedrake: banana, striped shell
            (new(0.2f, 0.27f, 0.36f), new(0.3f, 0.32f, 0.36f), new(0.16f, 0.18f, 0.22f)),   // Goowyvern: dark blue-grey, flattened shell
            (new(0.3f, 0.5f, 0.18f), new(0.6f, 0.5f, 0.2f), new(0.75f, 0.62f, 0.2f)),       // Blobworm: green and gold, pointed shell
            (new(0.06f, 0.08f, 0.17f), new(0.08f, 0.1f, 0.2f), new(0.35f, 0.75f, 1f)),      // Glowdrake: blue-black, glowing spots
            (new(0.25f, 0.55f, 0.2f), new(0.4f, 0.33f, 0.2f), new(0.28f, 0.22f, 0.13f)),    // Gunkwyvern: chubby green, domed shell
        };
        var (cb, cs, cm) = pal[Math.Clamp(kind, 0, 5)];
        float fat = kind == 5 ? 1.35f : 1f;
        var body = Solid(cb, 0.35f); var belly = Solid(cb.Lerp(new Color(0.9f, 0.85f, 0.7f), 0.45f), 0.4f);
        var shell = Solid(cs, 0.55f); var mark = Solid(cm, 0.55f, 0, kind == 4 ? 1.6f : 0);
        // the foot, wide and tapering to a tail, and the raised neck
        Tube(r, new[] { V(0, 0.018f, 0.12f), V(0, 0.022f, 0.05f), V(0, 0.026f, -0.03f), V(0, 0.04f, -0.075f) }, t => fat * (t < 0.3f ? Mathf.Lerp(0.004f, 0.024f, t / 0.3f) : 0.026f), body, 20, 14).Scale = V(1.35f, 0.8f, 1);
        Box(r, V(0, 0.004f, 0), V(0.05f * fat, 0.006f, 0.17f), belly);
        var head = new Node3D { Name = "Head", Position = V(0, 0.035f, -0.07f) }; r.AddChild(head);
        Tube(head, new[] { V(0, 0, 0.012f), V(0, 0.03f, -0.018f), V(0, 0.052f, -0.03f) }, t => fat * (0.024f - t * 0.005f), body, 10, 12);
        Ball(head, V(0, 0.062f, -0.038f), 0.024f * fat, body, V(0.95f, 0.88f, 1.2f));
        Ball(head, V(0, 0.054f, -0.062f), 0.014f * fat, belly, V(1.15f, 0.75f, 1));      // the snout
        foreach (int s in new[] { -1, 1 })
        {
            Ball(head, V(s * 0.018f * fat, 0.072f, -0.05f), 0.0075f, Solid(new Color(0.95f, 0.8f, 0.2f), 0.2f)); Ball(head, V(s * 0.0205f * fat, 0.0725f, -0.0555f), 0.0042f, Solid(new Color(0.02f, 0.02f, 0.02f), 0.2f), V(0.6f, 1.2f, 0.6f));
            Ball(head, V(s * 0.006f, 0.058f, -0.0765f), 0.0022f, Dark);
            // small wing-like frills behind the neck
            Ball(r, V(s * 0.034f * fat, 0.035f, -0.05f), 0.017f, belly, V(0.9f, 0.25f, 1));
            if (kind == 3) continue;
            var hc = kind == 0 ? Dark : Solid(cb.Darkened(0.45f), 0.5f); float curl = kind == 1 ? 1 : 0;
            Tube(head, new[] { V(s * 0.012f, 0.08f, -0.034f), V(s * 0.02f, 0.1f, -0.028f), V(s * (0.026f + curl * 0.012f), 0.112f - curl * 0.004f, -0.014f + curl * 0.012f), V(s * (0.026f + curl * 0.016f), 0.118f - curl * 0.022f, -0.002f + curl * 0.01f) }, t => 0.0052f * (1 - t * 0.8f), hc, 14, 7);
        }
        if (kind == 3) { Tube(head, new[] { V(0, 0.08f, -0.045f), V(0, 0.105f, -0.052f), V(0, 0.125f, -0.066f) }, t => 0.006f * (1 - t * 0.85f), belly, 10, 7); for (int i = 0; i < 9; i++) Ball(r, V(Mathf.Sin(i * 2.4f) * 0.01f, 0.024f + Mathf.Cos(i * 2.4f) * 0.007f, 0.1f + i * 0.003f), 0.011f, mark); }
        if (kind == 2) for (int i = 0; i < 5; i++) Ball(head, V((i % 3 - 1) * 0.011f, 0.083f - i / 3 * 0.004f, -0.034f + i / 3 * 0.013f), 0.0058f, belly);
        // the shell
        var sh = new Node3D { Name = "Shell", Position = V(0, 0.045f, 0.028f) }; r.AddChild(sh);
        if (kind is 0 or 1 or 4)
        {
            // a snail's coil on its side: a tube winding in
            foreach (int s in new[] { -1, 1 })
            {
                var pts = new List<Vector3>();
                for (int i = 0; i <= 40; i++) { float t = i / 40f, a = t * Mathf.Tau * 2.1f, q = 0.044f * (1 - t * 0.88f); pts.Add(V(s * (0.008f + t * 0.026f), 0.034f + Mathf.Sin(a) * q, Mathf.Cos(a) * q)); }
                Tube(sh, pts, t => 0.024f * (1 - t * 0.68f), shell, 70, 12);
                for (int i = 0; i < 16; i++)
                {
                    float t = i / 16f, a = t * Mathf.Tau * 2.1f, q = 0.044f * (1 - t * 0.88f), rr = 0.024f * (1 - t * 0.68f);
                    var c = V(s * (0.008f + t * 0.026f), 0.034f + Mathf.Sin(a) * q, Mathf.Cos(a) * q);
                    if (kind == 1) Torus(sh, c, rr * 0.96f, 0.0024f, mark, V(0, 0, 0)).Basis = Basis.LookingAt(V(0, Mathf.Cos(a), -Mathf.Sin(a)), Vector3.Right) * new Basis(Vector3.Right, Mathf.Pi / 2);
                    else Ball(sh, c + V(s * 0.8f, Mathf.Sin(a) * 0.6f, Mathf.Cos(a) * 0.6f).Normalized() * rr * 0.97f, kind == 4 ? 0.0042f : 0.003f, mark);
                }
            }
        }
        else
        {
            var prof = kind == 2 ? new[] { new Vector2(0.001f, 0.045f), new Vector2(0.03f, 0.04f), new Vector2(0.058f, 0.02f), new Vector2(0.052f, 0) }
                : kind == 3 ? new[] { new Vector2(0.001f, 0.115f), new Vector2(0.014f, 0.085f), new Vector2(0.034f, 0.045f), new Vector2(0.046f, 0.015f), new Vector2(0.04f, 0) }
                : new[] { new Vector2(0.001f, 0.09f), new Vector2(0.034f, 0.083f), new Vector2(0.056f, 0.05f), new Vector2(0.06f, 0.018f), new Vector2(0.052f, 0) };
            Inst(Lathe(prof, 26, 1, true), shell, sh);
            for (int i = 1; i < prof.Length - 1; i++) Torus(sh, V(0, prof[i].Y, 0), prof[i].X, 0.0035f, mark);
        }
    }

    // ------------------------------------------------------------------ SCP-113
    /// <summary>A small polished lump of red jasper, banded, with a dull side.</summary>
    /// <summary>A worn, polished pebble of what looks like red jasper, 7.5 cm: egg-shaped and a little flat, a hollow on top
    /// where a thumb would lie, an old chip out of one end; brick red in clouds and bands, with pale and iron-black veins.</summary>
    static void Stone113(Node3D r)
    {
        const int U = 64, W = 34; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(0);
        Vector3 P(int a, int b)
        {
            float u = a % U * Mathf.Tau / U, v = b * Mathf.Pi / W; var d = V(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
            float k = 1 + 0.06f * d.X + 0.035f * Mathf.Sin(d.X * 2.6f + 0.8f) * Mathf.Sin(d.Z * 3.1f) + 0.02f * Mathf.Sin(d.Z * 5f + d.Y * 3f);
            var q = V(d.X * 0.0375f, d.Y * 0.0195f, d.Z * 0.0275f) * k;
            q.Y -= 0.0042f * Mathf.Exp(-(Mathf.Pow((q.X + 0.004f) / 0.015f, 2) + Mathf.Pow(q.Z / 0.011f, 2))) * (q.Y > 0 ? 1 : 0);          // the hollow
            var n = V(-0.78f, 0.42f, -0.46f).Normalized(); float over = q.Dot(n) - 0.0292f; if (over > 0) q -= n * over * 0.92f;           // the chip
            if (q.Y < -0.0165f) q.Y = Mathf.Lerp(q.Y, -0.0165f, 0.75f);                                                                    // where it lies
            return q + V(0, 0.0175f, 0);
        }
        for (int a = 0; a < U; a++) for (int b = 0; b < W; b++)
                foreach (var (x, y) in new[] { (a, b), (a + 1, b), (a + 1, b + 1), (a, b), (a + 1, b + 1), (a, b + 1) }) { st.SetUV(new Vector2(x / (float)U, y / (float)W)); st.AddVertex(P(x, y)); }
        st.Index(); st.GenerateNormals();
        Inst(st.Commit(), new StandardMaterial3D { AlbedoTexture = Jasper(), Roughness = 0.2f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled }, r);
    }

    static ImageTexture? _jasper;
    static ImageTexture Jasper()
    {
        if (_jasper != null) return _jasper;
        const int N = 512; var px = new byte[N * N / 2 * 3];
        using var n1 = new FastNoiseLite { Seed = 113, Frequency = 1.1f, FractalOctaves = 4 }; using var n2 = new FastNoiseLite { Seed = 114, Frequency = 2.4f, FractalOctaves = 3 };
        System.Threading.Tasks.Parallel.For(0, N / 2, y =>
        {
            for (int x = 0; x < N; x++)
            {
                float u = x / (float)N * Mathf.Tau, v = y / (N / 2f) * Mathf.Pi; var d = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v) * 0.6f, Mathf.Sin(v) * Mathf.Sin(u) * 0.8f);
                float a = n1.GetNoise3Dv(d), b = n2.GetNoise3Dv(d);
                float band = 0.5f + 0.5f * Mathf.Sin((d.X * 0.8f + d.Y * 1.3f + d.Z * 0.35f + a * 0.55f) * 15f);
                var c = new Color(0.45f, 0.075f, 0.045f).Lerp(new Color(0.6f, 0.17f, 0.085f), Mathf.Clamp(0.5f + a * 1.6f, 0, 1)).Lerp(new Color(0.24f, 0.03f, 0.03f), Mathf.SmoothStep(0.6f, 0.95f, band) * 0.75f);
                float vein = 1 - Mathf.Clamp(Mathf.Abs(a + d.X * 0.22f - 0.03f) / 0.017f, 0, 1), iron = 1 - Mathf.Clamp(Mathf.Abs(b - d.Z * 0.3f + 0.1f) / 0.022f, 0, 1);
                c = c.Lerp(new Color(0.08f, 0.035f, 0.035f), iron * 0.75f).Lerp(new Color(0.8f, 0.6f, 0.45f), vein * (0.55f + 0.45f * Mathf.Clamp(b * 3, 0, 1)));
                int o = (y * N + x) * 3; px[o] = (byte)(c.R * 255); px[o + 1] = (byte)(c.G * 255); px[o + 2] = (byte)(c.B * 255);
            }
        });
        var img = Image.CreateFromData(N, N / 2, false, Image.Format.Rgb8, px); img.GenerateMipmaps();
        return _jasper = ImageTexture.CreateFromImage(img);
    }

    /// <summary>A little steel case of eight drawers on short legs; one ("Drawer") pulled out, lined, at y 0.92. Front -z.</summary>
    static void Drawers113(Node3D r)
    {
        var st = Solid(new Color(0.42f, 0.46f, 0.47f), 0.7f); var face = Solid(new Color(0.5f, 0.54f, 0.55f), 0.65f);
        Box(r, V(0, 0.6f, 0), V(0.6f, 0.9f, 0.42f), st);
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Box(r, V(x * 0.26f, 0.075f, z * 0.17f), V(0.04f, 0.15f, 0.04f), Dark);
        for (int i = 0; i < 8; i++)
        {
            float x = i % 2 == 0 ? -0.145f : 0.145f, y = 0.27f + i / 2 * 0.215f; bool open = i == 7;
            var d = new Node3D { Position = V(x, y, open ? -0.21f - 0.2f : -0.21f) }; if (open) d.Name = "Drawer"; r.AddChild(d);
            Box(d, V(0, 0, -0.008f), V(0.27f, 0.19f, 0.016f), face); Box(d, V(0, 0.03f, -0.024f), V(0.09f, 0.018f, 0.018f), Dark); Box(d, V(0, -0.03f, -0.018f), V(0.08f, 0.035f, 0.004f), Paper);
            if (!open) continue;
            Box(d, V(0, -0.03f, 0.1f), V(0.24f, 0.01f, 0.198f), Solid(new Color(0.12f, 0.16f, 0.22f), 0.95f));
            foreach (int s in new[] { -1, 1 }) Box(d, V(s * 0.126f, 0.005f, 0.1f), V(0.01f, 0.09f, 0.198f), st);
            Torus(d, V(0, -0.023f, 0.08f), 0.043f, 0.009f, Solid(new Color(0.16f, 0.21f, 0.3f), 0.98f)); Box(d, V(0.07f, -0.0185f, 0.03f), V(0.05f, 0.002f, 0.03f), Paper, V(0, 12, 0));
        }
    }
}
