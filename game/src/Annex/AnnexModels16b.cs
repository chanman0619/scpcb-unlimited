using System;
using Godot;
using ScpcbD.Core;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-141 to 145. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels16b
{
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Brass => C(0.56f, 0.43f, 0.2f, 0.55f, 0.35f);
    static StandardMaterial3D Wood => AnnexKit.Mat("wood.jpg");
    /// <summary>Bladewood: grey, dense, a cold sheen along the grain.</summary>
    static StandardMaterial3D Blade => C(0.36f, 0.35f, 0.36f, 0.5f, 0.25f);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "safe141": Safe(r); return true;
            case "codex141": Codex(r); return true;
            case "ink141": Ink(r); return true;
            case "shelves141": Shelves(r); return true;
            case "slot142": Slot(r); return true;
            case "stool142": Stool(r); return true;
            case "clock142": Clock(r); return true;
            case "sofa142": Sofa(r); return true;
            case "tree143_0": Tree(r, 0); return true;
            case "tree143_1": Tree(r, 1); return true;
            case "tree143_2": Tree(r, 2); return true;
            case "fan143": Fan(r); return true;
            case "hut143": Hut(r); return true;
            case "forge143": Forge(r); return true;
            case "bench143": Bench(r); return true;
            case "bench144": Bench(r, false); return true;
            case "sword143": Sword(r); return true;
            case "knife141": Knife(r); return true;
            case "suit143": Suit(r); return true;
            case "armour143": Armour(r); return true;
            case "locker143": Locker(r); return true;
            case "gauge143": Gauge(r); return true;
            case "coil144": Coil(r); return true;
            case "mount144": Mount(r); return true;
            case "ring144": Ring(r); return true;
            case "oxygen144": Oxygen(r); return true;
            case "gloves144": Gloves(r); return true;
            case "phone145": Phone(r); return true;
            case "case145": Case(r); return true;
            case "audio145": Audio(r); return true;
            case "foam145": Foam(r); return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- 141

    static void Safe(Node3D r)
    {
        var g = C(0.24f, 0.28f, 0.26f, 0.65f); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.33f, 0, -0.03f), V(0.06f, 0.72f, 0.06f), 0.012f, Steel); RBox(r, V(0, s * 0.33f, -0.03f), V(0.6f, 0.06f, 0.06f), 0.012f, Steel); } Box(r, V(0, 0, -0.006f), V(0.6f, 0.6f, 0.008f), Dark); Box(r, V(0, -0.12f, -0.018f), V(0.58f, 0.012f, 0.016f), Steel);
        var d = Sub(r, "Leaf", V(0.3f, 0, -0.04f)); RBox(d, V(-0.3f, 0, -0.02f), V(0.58f, 0.58f, 0.05f), 0.015f, g); Cyl(d, V(-0.3f, 0.06f, -0.055f), 0.055f, 0.025f, Steel, V(90, 0, 0), 32); Cyl(d, V(-0.3f, 0.06f, -0.074f), 0.03f, 0.02f, Dark, V(90, 0, 0), 24); for (int i = 0; i < 20; i++) { float a = i * Mathf.Tau / 20; Box(d, V(-0.3f + Mathf.Cos(a) * 0.047f, 0.06f + Mathf.Sin(a) * 0.047f, -0.0685f), V(0.008f, 0.0015f, 0.001f), Paper, V(0, 0, a * 57.3f)); }
        Cyl(d, V(-0.3f, -0.12f, -0.055f), 0.022f, 0.03f, Steel, V(90, 0, 0), 20); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3 + 0.5f; Rod(d, V(-0.3f, -0.12f, -0.072f), V(-0.3f + Mathf.Cos(a) * 0.085f, -0.12f + Mathf.Sin(a) * 0.085f, -0.072f), 0.008f, Steel); Ball(d, V(-0.3f + Mathf.Cos(a) * 0.088f, -0.12f + Mathf.Sin(a) * 0.088f, -0.072f), 0.014f, Steel); }
    }

    static void Codex(Node3D r)
    {
        var l = C(0.2f, 0.09f, 0.06f, 0.85f); var p = C(0.8f, 0.73f, 0.58f, 0.95f); RBox(r, V(0, 0.005f, 0), V(0.21f, 0.009f, 0.29f), 0.004f, l); RBox(r, V(0, 0.047f, 0), V(0.21f, 0.009f, 0.29f), 0.004f, l); RBox(r, V(-0.103f, 0.026f, 0), V(0.012f, 0.05f, 0.29f), 0.005f, l); Box(r, V(0.002f, 0.026f, 0), V(0.196f, 0.033f, 0.276f), p);
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(r, V(0.004f + s * 0.082f, 0.052f, t * 0.122f), V(0.035f, 0.004f, 0.035f), 0.0015f, Brass, V(0, 45, 0)); for (int i = 0; i < 4; i++) RBox(r, V(-0.1085f, 0.026f, -0.1f + i * 0.067f), V(0.008f, 0.048f, 0.011f), 0.003f, l);
        // a pair of scales, tooled
        Box(r, V(0.004f, 0.0535f, 0.01f), V(0.005f, 0.005f, 0.1f), Brass); Box(r, V(0.004f, 0.0545f, -0.035f), V(0.1f, 0.0055f, 0.006f), Brass); foreach (int s in new[] { -1, 1 }) Cyl(r, V(0.004f + s * 0.047f, 0.0535f, -0.008f), 0.017f, 0.005f, Brass, null, 20); foreach (int s in new[] { -1, 1 }) { Box(r, V(0.1f, 0.026f, s * 0.07f), V(0.02f, 0.045f, 0.016f), l); Ball(r, V(0.111f, 0.026f, s * 0.07f), 0.005f, Brass); }
    }

    static void Ink(Node3D r) { Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.028f, 0), new Vector2(0.03f, 0.006f), new Vector2(0.029f, 0.034f), new Vector2(0.014f, 0.042f), new Vector2(0.014f, 0.054f), new Vector2(0.001f, 0.054f) }), C(0.03f, 0.03f, 0.05f, 0.25f), r); Cyl(r, V(0, 0.06f, 0), 0.017f, 0.014f, Dark, null, 20); Box(r, V(0, 0.02f, -0.0305f), V(0.03f, 0.02f, 0.001f), Paper); Rod(r, V(0.05f, 0.006f, 0.06f), V(0.06f, 0.006f, -0.08f), 0.0045f, C(0.16f, 0.06f, 0.05f, 0.5f)); Rod(r, V(0.06f, 0.006f, -0.08f), V(0.0625f, 0.004f, -0.11f), 0.003f, Brass, 0.0005f); }

    static void Shelves(Node3D r)
    {
        var s0 = C(0.36f, 0.38f, 0.37f, 0.8f); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.735f, 1.1f, 0), V(0.03f, 2.2f, 0.42f), s0); Box(r, V(0, 1.1f, 0.2f), V(1.44f, 2.18f, 0.012f), s0); var rng = new Random(141); float U() => (float)rng.NextDouble(); var cs = new[] { C(0.45f, 0.36f, 0.22f, 0.95f), C(0.5f, 0.42f, 0.28f, 0.95f), C(0.28f, 0.32f, 0.3f, 0.95f) };
        for (int i = 0; i < 6; i++) { float y = 0.08f + i * 0.415f; Box(r, V(0, y, 0), V(1.44f, 0.025f, 0.4f), s0); if (i == 5) break; float x = -0.68f; while (x < 0.6f) { float w = 0.09f + U() * 0.045f; if (U() > 0.1f) { Box(r, V(x + w / 2, y + 0.165f, -0.02f - U() * 0.03f), V(w - 0.006f, 0.3f, 0.28f), cs[rng.Next(3)]); Box(r, V(x + w / 2, y + 0.2f, -0.192f), V(w * 0.6f, 0.07f, 0.002f), Paper); } x += w; } }
    }

    // ---------------------------------------------------------------- 142

    /// <summary>A 1940s three-reeler. "Reel0-2" turn about x; "Handle" about x at the side; "Tray" is where it pays.</summary>
    static void Slot(Node3D r)
    {
        var bk = C(0.05f, 0.05f, 0.055f, 0.4f); var ch = C(0.56f, 0.57f, 0.58f, 0.3f, 0.45f); var red = C(0.5f, 0.06f, 0.05f, 0.4f); var cream = C(0.85f, 0.8f, 0.68f, 0.8f);
        RBox(r, V(0, 0.36f, 0.01f), V(0.42f, 0.72f, 0.38f), 0.035f, bk); RBox(r, V(0, 0.73f, 0.01f), V(0.38f, 0.07f, 0.34f), 0.03f, ch); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) RBox(r, V(s * (0.2f - i * 0.013f), 0.42f, -0.185f - i * 0.004f), V(0.008f, 0.56f - i * 0.05f, 0.016f), 0.003f, ch);
        // the front: a window framed in chrome, reels behind it
        Box(r, V(0, 0.47f, -0.186f), V(0.29f, 0.12f, 0.012f), Dark); foreach (int s in new[] { -1, 1 }) { RBox(r, V(0, 0.47f + s * 0.067f, -0.2f), V(0.32f, 0.016f, 0.02f), 0.005f, ch); RBox(r, V(s * 0.152f, 0.47f, -0.2f), V(0.016f, 0.118f, 0.02f), 0.005f, ch); }
        var fr = new[] { C(0.62f, 0.07f, 0.08f, 0.6f), C(0.78f, 0.55f, 0.08f, 0.6f), C(0.38f, 0.12f, 0.35f, 0.6f), C(0.15f, 0.36f, 0.14f, 0.6f), C(0.08f, 0.08f, 0.09f, 0.6f) };
        for (int k = 0; k < 3; k++)
        {
            var reel = Sub(r, "Reel" + k, V(-0.092f + k * 0.092f, 0.47f, -0.13f)); Cyl(reel, Vector3.Zero, 0.07f, 0.078f, cream, V(0, 0, 90), 40);
            for (int i = 0; i < 10; i++) { float a = i * Mathf.Tau / 10; int f = (i * 3 + k * 2) % 5; var p = V(0, Mathf.Sin(a) * 0.0715f, -Mathf.Cos(a) * 0.0715f); var n = Sub(reel, "S" + i, p); n.Rotation = new Vector3(a, 0, 0); if (f == 4) for (int j = -1; j <= 1; j += 2) Box(n, V(0, j * 0.007f, 0), V(0.05f, 0.01f, 0.003f), fr[4]); else if (f == 3) { Ball(n, Vector3.Zero, 0.013f, fr[3], V(0.7f, 1, 0.2f)); Box(n, V(0, 0.013f, 0), V(0.004f, 0.01f, 0.003f), fr[1]); } else if (f == 0) { foreach (int j in new[] { -1, 1 }) Ball(n, V(j * 0.009f, -0.004f, 0), 0.009f, fr[0], V(1, 1, 0.25f)); Box(n, V(0, 0.009f, 0), V(0.02f, 0.003f, 0.002f), fr[3], V(0, 0, 20)); } else Ball(n, Vector3.Zero, 0.014f, fr[f], V(1.1f, 0.85f, 0.2f)); }
        }
        RBox(r, V(0, 0.63f, -0.192f), V(0.3f, 0.1f, 0.02f), 0.01f, red); for (int i = 0; i < 3; i++) { Ball(r, V(-0.08f + i * 0.08f, 0.63f, -0.205f), 0.02f, Brass, V(1, 1, 0.4f)); } RBox(r, V(0.12f, 0.71f, -0.17f), V(0.05f, 0.03f, 0.03f), 0.006f, ch); Box(r, V(0.12f, 0.7265f, -0.17f), V(0.028f, 0.002f, 0.004f), Dark);
        for (int i = 0; i < 5; i++) RBox(r, V(0, 0.37f - i * 0.022f, -0.186f - i * 0.003f), V(0.3f - i * 0.024f, 0.01f, 0.014f), 0.004f, i % 2 == 0 ? ch : red);
        // the cup
        Box(r, V(0, 0.16f, -0.186f), V(0.16f, 0.1f, 0.012f), Dark); Inst(Lathe(new[] { new Vector2(0.001f, 0.006f), new Vector2(0.075f, 0.012f), new Vector2(0.105f, 0.05f), new Vector2(0.112f, 0.05f), new Vector2(0.085f, 0), new Vector2(0.001f, -0.004f) }, 32), ch, r, V(0, 0.075f, -0.25f)); Sub(r, "Tray", V(0, 0.1f, -0.25f)); RBox(r, V(0, 0.02f, -0.02f), V(0.46f, 0.04f, 0.42f), 0.012f, ch);
        Cyl(r, V(-0.225f, 0.4f, 0), 0.05f, 0.05f, ch, V(0, 0, 90), 28); var h = Sub(r, "Handle", V(-0.255f, 0.4f, 0)); Rod(h, Vector3.Zero, V(-0.012f, 0.3f, -0.03f), 0.011f, ch, 0.009f); Ball(h, V(-0.012f, 0.32f, -0.032f), 0.03f, bk);
    }

    static void Stool(Node3D r) { var m = C(0.4f, 0.09f, 0.08f, 0.75f); Cyl(r, V(0, 0.015f, 0), 0.2f, 0.03f, Steel, null, 32, 0.17f); Cyl(r, V(0, 0.36f, 0), 0.028f, 0.68f, Steel, null, 18); Torus(r, V(0, 0.27f, 0), 0.15f, 0.012f, Steel); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.02f, 0.27f, 0), V(s * 0.15f, 0.27f, 0), 0.008f, Steel); Inst(Lathe(new[] { new Vector2(0.001f, 0.7f), new Vector2(0.155f, 0.7f), new Vector2(0.172f, 0.712f), new Vector2(0.176f, 0.735f), new Vector2(0.166f, 0.758f), new Vector2(0.135f, 0.771f), new Vector2(0.06f, 0.775f), new Vector2(0.001f, 0.774f) }, 40), m, r); Ball(r, V(0, 0.774f, 0), 0.012f, m, V(1, 0.4f, 1)); Torus(r, V(0, 0.7f, 0), 0.168f, 0.011f, Steel); }

    static void Clock(Node3D r) { Cyl(r, V(0, 0, -0.025f), 0.17f, 0.05f, C(0.2f, 0.13f, 0.09f, 0.7f), V(90, 0, 0), 44); Cyl(r, V(0, 0, -0.052f), 0.152f, 0.006f, C(0.86f, 0.83f, 0.74f, 0.9f), V(90, 0, 0), 44); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Box(r, V(Mathf.Sin(a) * 0.13f, Mathf.Cos(a) * 0.13f, -0.056f), V(0.006f, i % 3 == 0 ? 0.028f : 0.016f, 0.002f), Dark, V(0, 0, -a * 57.3f)); } foreach (var (n, l, w, z) in new[] { ("Hour", 0.075f, 0.009f, -0.059f), ("Minute", 0.115f, 0.006f, -0.062f), ("Second", 0.12f, 0.002f, -0.065f) }) { var h = Sub(r, n, V(0, 0, z)); Box(h, V(0, l / 2 - 0.012f, 0), V(w, l, 0.0015f), n == "Second" ? C(0.6f, 0.1f, 0.08f) : Dark); } Cyl(r, V(0, 0, -0.066f), 0.009f, 0.004f, Dark, V(90, 0, 0), 16); Tube(r, new[] { V(0, -0.165f, -0.01f), V(0.01f, -0.6f, -0.012f), V(0, -1.33f, -0.022f) }, _ => 0.004f, Dark, 20, 7); RBox(r, V(0, -1.38f, -0.006f), V(0.085f, 0.12f, 0.012f), 0.005f, C(0.75f, 0.73f, 0.66f, 0.85f)); RBox(r, V(0, -1.36f, -0.022f), V(0.034f, 0.044f, 0.022f), 0.006f, Dark); }

    static void Sofa(Node3D r) { var m = C(0.24f, 0.17f, 0.11f, 0.85f); RBox(r, V(0, 0.22f, 0), V(1.8f, 0.24f, 0.8f), 0.05f, m); RBox(r, V(0, 0.58f, 0.32f), V(1.76f, 0.56f, 0.2f), 0.08f, m, V(8, 0, 0)); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.84f, 0.42f, 0), V(0.18f, 0.4f, 0.8f), 0.07f, m); RBox(r, V(s * 0.37f, 0.39f, -0.06f), V(0.72f, 0.14f, 0.62f), 0.05f, m); } Legs(r, 0.8f, 0.33f, 0.1f, 0.05f, Dark); }

    // ---------------------------------------------------------------- 143

    static ArrayMesh _petal = null!, _blown = null!;
    /// <summary>The petal on its edge, for the wind: particles only spin about the upright, and a level petal at eye height is a line.</summary>
    public static ArrayMesh BlownPetal
    {
        get
        {
            if (_blown != null && GodotObject.IsInstanceValid(_blown)) return _blown; var st = new SurfaceTool(); st.AppendFrom(Petal, 0, new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(52), 0, Mathf.DegToRad(28))), Vector3.Zero)); return _blown = st.Commit();
        }
    }
    /// <summary>A petal: a thin four-sided blade of a thing, 5 cm long.</summary>
    public static ArrayMesh Petal
    {
        get
        {
            if (_petal != null && GodotObject.IsInstanceValid(_petal)) return _petal;
            var v = new[] { V(0, 0, -0.026f), V(0.012f, 0.003f, 0), V(0, -0.001f, 0.02f), V(-0.012f, 0.003f, 0) }; var n = new Vector3[8]; var vs = new Vector3[8]; for (int i = 0; i < 4; i++) { vs[i] = vs[i + 4] = v[i]; n[i] = Vector3.Up; n[i + 4] = Vector3.Down; }
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = vs; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.TexUV] = new Vector2[8]; a[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3, 6, 5, 4, 7, 6, 4 };
            _petal = new ArrayMesh(); _petal.AddArrays(Mesh.PrimitiveType.Triangles, a); return _petal;
        }
    }
    public static StandardMaterial3D PetalMat(int i) => C(i % 2 == 0 ? 0.72f : 0.58f, i % 2 == 0 ? 0.4f : 0.24f, i % 2 == 0 ? 0.47f : 0.32f, 0.55f, 0.1f);

    static void Tree(Node3D r, int k)
    {
        var rng = new Random(1430 + k); float U() => (float)rng.NextDouble(); float G(float a) => (U() - 0.5f) * a; var tips = new System.Collections.Generic.List<Vector3>(); float h = 2.0f + k * 0.35f; var top = V(G(0.5f), h, G(0.5f));
        Tube(r, new[] { V(0, -0.05f, 0), V(G(0.14f), h * 0.35f, G(0.14f)), V(top.X * 0.7f, h * 0.7f, top.Z * 0.7f), top }, t => Mathf.Lerp(0.17f, 0.085f, t) + 0.09f * Mathf.Exp(-t * 14), Blade, 26, 12); for (int i = 0; i < 5; i++) { float a = i * 1.26f + U(); Tube(r, new[] { V(0, 0.16f, 0), V(Mathf.Cos(a) * 0.2f, 0.05f, Mathf.Sin(a) * 0.2f), V(Mathf.Cos(a) * 0.46f, -0.05f, Mathf.Sin(a) * 0.46f) }, t => 0.075f * (1 - t) + 0.012f, Blade, 8, 8); }
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6 + G(0.6f), l = 1.0f + U() * 0.5f; var b = top * (0.72f + 0.055f * i); var e = b + V(Mathf.Cos(a) * l, 0.5f + U() * 0.75f, Mathf.Sin(a) * l); var m = b.Lerp(e, 0.5f) + V(0, -0.1f, 0); Tube(r, new[] { b, m, e }, t => 0.055f - 0.035f * t, Blade, 12, 9); tips.Add(e); tips.Add(m.Lerp(e, 0.4f));
            for (int j = 0; j < 3; j++) { var q = m.Lerp(e, 0.2f + j * 0.35f); var g = q + V(G(0.9f), 0.2f + U() * 0.4f, G(0.9f)); Tube(r, new[] { q, q.Lerp(g, 0.5f) + V(G(0.1f), 0.05f, G(0.1f)), g }, t => 0.02f - 0.014f * t, Blade, 7, 6); tips.Add(g); }
        }
        // the blossom: every petal an edge
        for (int c = 0; c < 2; c++)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Petal, InstanceCount = 1500 };
            for (int i = 0; i < mm.InstanceCount; i++) { var t = tips[rng.Next(tips.Count)]; var d = V(G(2), G(2), G(2)); if (d.Length() > 1) d = d.Normalized() * U(); mm.SetInstanceTransform(i, new Transform3D(Basis.FromEuler(V(U() * 6.3f, U() * 6.3f, U() * 6.3f)).Scaled(Vector3.One * (1.1f + U() * 0.7f)), t + d * V(0.42f, 0.3f, 0.42f))); }
            r.AddChild(new MultiMeshInstance3D { Name = "Petals" + c, Multimesh = mm, MaterialOverride = PetalMat(c) });
        }
    }

    static void Fan(Node3D r)
    {
        var g = C(0.33f, 0.36f, 0.36f, 0.75f, 0.15f); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.66f, 0, -0.1f), V(0.08f, 1.4f, 0.2f), g); Box(r, V(0, s * 0.66f, -0.1f), V(1.24f, 0.08f, 0.2f), g); } Box(r, V(0, 0, -0.006f), V(1.24f, 1.24f, 0.008f), C(0.03f, 0.03f, 0.03f, 1)); Torus(r, V(0, 0, -0.1f), 0.59f, 0.02f, g, V(90, 0, 0));
        var b = Sub(r, "Blades", V(0, 0, -0.09f)); Cyl(b, Vector3.Zero, 0.1f, 0.08f, Dark, V(90, 0, 0), 24); for (int i = 0; i < 5; i++) { var n = Sub(b, "B" + i, Vector3.Zero); n.RotationDegrees = V(0, 0, i * 72); RBox(n, V(0, 0.32f, 0), V(0.2f, 0.46f, 0.012f), 0.005f, g, V(0, 28, 0)); } for (int i = -4; i <= 4; i++) { float l = 2 * Mathf.Sqrt(0.6f * 0.6f - i * i * 0.13f * 0.13f); Rod(r, V(i * 0.13f, -l / 2, -0.2f), V(i * 0.13f, l / 2, -0.2f), 0.006f, Steel); }
    }

    static void Hut(Node3D r)
    {
        var gl = Glass(0.13f); var g = C(0.3f, 0.36f, 0.31f, 0.8f); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Box(r, V(s * 0.95f, 1.1f, t * 0.95f), V(0.08f, 2.2f, 0.08f), g); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.95f, 1.1f, 0), V(0.02f, 2.1f, 1.82f), gl); Box(r, V(s * 0.95f, 0.45f, 0), V(0.05f, 0.9f, 1.81f), g); }
        Box(r, V(0, 1.1f, 0.95f), V(1.82f, 2.1f, 0.02f), gl); Box(r, V(0, 0.45f, 0.95f), V(1.81f, 0.9f, 0.05f), g); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.72f, 1.1f, -0.95f), V(0.38f, 2.1f, 0.03f), g); Box(r, V(0, 2.24f, 0), V(2.2f, 0.08f, 2.2f), g); RBox(r, V(0, 0.45f, 0.7f), V(1.7f, 0.05f, 0.38f), 0.01f, Wood); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.7f, 0.22f, 0.7f), V(0.05f, 0.43f, 0.34f), g);
    }

    static void Forge(Node3D r)
    {
        var br = AnnexKit.Mat("concrete.jpg", new Color(0.62f, 0.42f, 0.36f)); RBox(r, V(0, 0.4f, 0), V(1.3f, 0.8f, 0.9f), 0.02f, br); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.6f, 0.86f, 0), V(0.1f, 0.12f, 0.9f), br); } Box(r, V(0, 0.86f, 0.4f), V(1.1f, 0.12f, 0.1f), br); Box(r, V(0, 0.805f, -0.05f), V(1.1f, 0.012f, 0.78f), C(0.05f, 0.045f, 0.045f, 1));
        var rng = new Random(143); for (int i = 0; i < 46; i++) Blob(r, V((float)rng.NextDouble() * 0.9f - 0.45f, 0.83f + (float)rng.NextDouble() * 0.03f, (float)rng.NextDouble() * 0.6f - 0.35f), 0.035f, i % 4 == 0 ? C(0.8f, 0.24f, 0.05f, 0.9f, 0, 1.3f) : C(0.07f, 0.065f, 0.065f, 1), V(1, 0.7f, 1), i, 0.25f, 6, 8);
        // the hood and its pipe (turned square first, then stretched: the other way about it's a lozenge)
        var hood = Sub(r, "Hood", V(0, 1.7f, 0)); hood.Scale = V(1.2f, 1, 0.9f);
        Inst(Lathe(new[] { new Vector2(0.72f, 0), new Vector2(0.72f, 0.05f), new Vector2(0.2f, 0.62f), new Vector2(0.2f, 0.66f) }, 4), AnnexModels7.TwoSided(C(0.27f, 0.28f, 0.29f, 0.85f)), hood, null, V(0, 45, 0)); Cyl(r, V(0, 3.4f, 0), 0.15f, 2.1f, C(0.27f, 0.28f, 0.29f, 0.85f), null, 24); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.58f, 0.9f, 0.4f), V(s * 0.58f, 1.72f, 0.4f), 0.02f, Dark);
        // the anvil on its block, a hammer on that
        Cyl(r, V(1.15f, 0.24f, -0.3f), 0.2f, 0.48f, C(0.3f, 0.2f, 0.12f, 1), null, 22); RBox(r, V(1.15f, 0.53f, -0.3f), V(0.2f, 0.1f, 0.26f), 0.02f, Dark); RBox(r, V(1.15f, 0.66f, -0.3f), V(0.15f, 0.1f, 0.42f), 0.015f, Steel); Tube(r, new[] { V(1.15f, 0.67f, -0.5f), V(1.15f, 0.68f, -0.62f), V(1.15f, 0.69f, -0.74f) }, t => 0.05f * (1 - t) + 0.006f, Steel, 8, 14); Rod(r, V(1.12f, 0.73f, -0.2f), V(1.2f, 0.73f, 0.08f), 0.013f, Wood); RBox(r, V(1.115f, 0.735f, -0.22f), V(0.13f, 0.045f, 0.045f), 0.008f, Dark, V(0, 16, 0));
    }

    /// <summary>A workbench: the bladewood carver's (offcuts, shavings, a bucket), or SCP-144's climbing table (a hank of rope and pitons).</summary>
    static void Bench(Node3D r, bool carver = true)
    {
        RBox(r, V(0, 0.82f, 0), V(1.7f, 0.06f, 0.6f), 0.012f, Wood); Legs(r, 0.78f, 0.24f, 0.79f, 0.07f, Wood); Box(r, V(0, 0.25f, 0), V(1.55f, 0.03f, 0.5f), Wood);
        if (!carver)
        {
            // the back of the table: pitons in a row and three snap links; below, spare line and a kit box
            for (int i = 0; i < 6; i++) { float x = -0.62f + i * 0.07f; Rod(r, V(x, 0.858f, 0.22f), V(x + 0.012f, 0.858f, 0.08f), 0.007f, Steel, 0.003f); Torus(r, V(x, 0.8555f, 0.232f), 0.013f, 0.004f, Steel); }
            for (int i = 0; i < 3; i++) Tube(r, new[] { V(0.42f + i * 0.09f, 0.855f, 0.15f), V(0.455f + i * 0.09f, 0.855f, 0.17f), V(0.45f + i * 0.09f, 0.855f, 0.24f), V(0.415f + i * 0.09f, 0.855f, 0.235f), V(0.42f + i * 0.09f, 0.855f, 0.15f) }, _ => 0.005f, i == 1 ? Brass : Steel, 24, 7);
            for (int i = 0; i < 4; i++) Torus(r, V(0.4f, 0.283f + i * 0.03f, 0), 0.16f - i % 2 * 0.012f, 0.018f, Hemp);
            RBox(r, V(-0.35f, 0.36f, 0), V(0.5f, 0.19f, 0.32f), 0.012f, C(0.28f, 0.32f, 0.24f, 0.9f)); RBox(r, V(-0.35f, 0.462f, 0), V(0.52f, 0.02f, 0.34f), 0.006f, C(0.24f, 0.28f, 0.21f, 0.9f)); foreach (int s in new[] { -1, 1 }) Box(r, V(-0.35f + s * 0.15f, 0.44f, -0.168f), V(0.04f, 0.05f, 0.012f), Steel);
            return;
        }
        foreach (var (x, l) in new[] { (-0.5f, 0.7f), (-0.35f, 0.62f), (0.1f, 0.75f) }) Rod(r, V(x, 0.885f, 0.2f), V(x + l, 0.885f, 0.13f), 0.032f, Blade, 0.026f);
        for (int i = 0; i < 6; i++) Tube(r, new[] { V(-0.5f + i * 0.12f, 0.86f, -0.17f), V(-0.47f + i * 0.12f, 0.89f, -0.2f), V(-0.44f + i * 0.12f, 0.86f, -0.17f), V(-0.41f + i * 0.12f, 0.88f, -0.14f) }, _ => 0.004f, Blade, 10, 5); Box(r, V(0.55f, 0.86f, -0.15f), V(0.3f, 0.02f, 0.07f), C(0.4f, 0.38f, 0.34f, 1)); Inst(Lathe(new[] { new Vector2(0.001f, 0.01f), new Vector2(0.1f, 0.01f), new Vector2(0.12f, 0.14f), new Vector2(0.13f, 0.14f), new Vector2(0.11f, 0), new Vector2(0.001f, 0) }), Steel, r, V(0.62f, 0.265f, 0));
    }

    /// <summary>A guard's knife: grip at the origin, blade along -z, lying on its side.</summary>
    static void Knife(Node3D r)
    {
        RBox(r, V(0, 0.012f, 0.03f), V(0.03f, 0.022f, 0.115f), 0.009f, Dark); for (int i = 0; i < 5; i++) Box(r, V(0, 0.0235f, 0.0f + i * 0.017f), V(0.026f, 0.0022f, 0.006f), C(0.13f, 0.13f, 0.14f, 1f)); RBox(r, V(0, 0.012f, -0.031f), V(0.062f, 0.012f, 0.01f), 0.004f, Steel); Cyl(r, V(0, 0.012f, 0.09f), 0.012f, 0.01f, Steel, V(90, 0, 0), 16);
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var o = new[] { V(-0.014f, 0, -0.036f), V(-0.014f, 0, -0.13f), V(0.002f, 0, -0.172f), V(0.014f, 0, -0.14f), V(0.014f, 0, -0.036f) }; void T(Vector3 a, Vector3 b, Vector3 c) { st.AddVertex(a); st.AddVertex(b); st.AddVertex(c); }
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 5; i++) { var a = o[i] + V(0, 0.012f, 0); var b = o[(i + 1) % 5] + V(0, 0.012f, 0); var c = V(0.001f, 0.012f + s * 0.0024f, -0.095f); if (s > 0) T(a, b, c); else T(b, a, c); }
        st.GenerateNormals(); var m = C(0.5f, 0.51f, 0.53f, 0.35f, 0.5f); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; Inst(st.Commit(), m, r);
    }

    /// <summary>The sword: grip at the origin, edge along -z (held like the other blades).</summary>
    static void Sword(Node3D r)
    {
        // the grip, long enough for both hands: ray skin under black silk crossed into diamonds, a cap at the end
        var wrap = C(0.07f, 0.065f, 0.075f, 0.97f); var ray = C(0.62f, 0.58f, 0.5f, 0.9f);
        Tube(r, new[] { V(0, 0, 0.15f), V(0, 0.003f, 0.02f), V(0, 0.002f, -0.122f) }, _ => 0.0148f, ray, 16, 16);
        for (int i = 0; i < 13; i++) foreach (int s in new[] { -1, 1 })
        {
            var p = new Vector3[13]; for (int k = 0; k < 13; k++) { float a = s * k / 12f * Mathf.Pi + (i % 2 == 0 ? 0 : Mathf.Pi), z = 0.136f - (i + k / 12f) * 0.0195f; p[k] = V(Mathf.Sin(a) * 0.0156f, 0.0025f - Mathf.Cos(a) * 0.0156f, z); }
            Tube(r, p, _ => 0.0042f, wrap, 12, 6);
        }
        Cyl(r, V(0, 0, 0.152f), 0.0185f, 0.016f, Dark, V(90, 0, 0), 24); Cyl(r, V(0, 0.002f, -0.121f), 0.018f, 0.012f, Dark, V(90, 0, 0), 24); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.0165f, 0.003f, 0.012f), V(0.005f, 0.008f, 0.034f), 0.002f, Brass);
        // the guard: a rounded iron plate with a brass lip, and the collar the blade sits in
        Cyl(r, V(0, 0.003f, -0.13f), 0.041f, 0.006f, Dark, V(90, 0, 0), 40); Cyl(r, V(0, 0.003f, -0.1335f), 0.021f, 0.004f, Brass, V(90, 0, 0), 24); Cyl(r, V(0, 0.003f, -0.1265f), 0.021f, 0.004f, Brass, V(90, 0, 0), 24); RBox(r, V(0, 0.003f, -0.147f), V(0.0105f, 0.039f, 0.026f), 0.003f, Brass);
        // the blade: spine, ridge, the pale wavy line of the temper, the edge, and a point cut off at a slant
        const int N = 44; const float L = 0.72f;
        Vector3 P(int i, int k, int s)
        {
            float t = i / (float)N, w = Mathf.Lerp(0.0185f, 0.0145f, t), tip = Mathf.Clamp((t - 0.93f) / 0.07f, 0, 1), z = -0.15f - t * L, bow = 0.003f + t * t * 0.042f;
            float top = w, bot = Mathf.Lerp(-w, w * 0.96f, tip * tip), wave = -w * 0.42f + Mathf.Sin(t * 47) * 0.0013f + Mathf.Sin(t * 91 + 1) * 0.0007f, th = 0.0034f * (1 - tip * 0.75f);
            var (y, x) = k switch { 0 => (top, 0f), 1 => (top - 0.0016f, th * 0.75f), 2 => (w * 0.3f, th), 3 => (wave, th * 0.55f), _ => (bot, 0f) };
            return V(s * x, bow + Mathf.Max(y, bot), z);
        }
        void Strip(int k0, int k1, StandardMaterial3D m)
        {
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(uint.MaxValue);
            for (int i = 0; i < N; i++) for (int k = k0; k < k1; k++) foreach (int s in new[] { -1, 1 }) { var a = P(i, k, s); var b = P(i, k + 1, s); var c = P(i + 1, k + 1, s); var d = P(i + 1, k, s); foreach (var p in s > 0 ? new[] { a, b, c, a, c, d } : new[] { a, c, b, a, d, c }) st.AddVertex(p); }
            st.GenerateNormals(); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; Inst(st.Commit(), m, r);
        }
        Strip(0, 2, C(0.3f, 0.29f, 0.31f, 0.38f, 0.4f)); Strip(2, 3, C(0.42f, 0.41f, 0.43f, 0.3f, 0.45f)); Strip(3, 4, C(0.74f, 0.73f, 0.72f, 0.34f, 0.3f));
    }

    static void Armour(Node3D r)
    {
        var lace = C(0.42f, 0.08f, 0.1f, 0.95f); RBox(r, V(0, 0.2f, 0), V(0.36f, 0.34f, 0.2f), 0.07f, Blade); for (int j = 0; j < 4; j++) for (int i = 0; i < 6; i++) { foreach (int s in new[] { -1, 1 }) RBox(r, V(-0.14f + i * 0.056f, 0.08f + j * 0.08f, s * (0.104f - Mathf.Abs(i - 2.5f) * 0.006f)), V(0.051f, 0.074f, 0.009f), 0.004f, Blade); if (i < 5 && j < 3) Box(r, V(-0.112f + i * 0.056f, 0.12f + j * 0.08f, -0.112f), V(0.006f, 0.03f, 0.005f), lace); }
        foreach (int s in new[] { -1, 1 }) for (int j = 0; j < 4; j++) { RBox(r, V(s * (0.235f + j * 0.008f), 0.33f - j * 0.055f, 0), V(0.03f, 0.052f, 0.2f), 0.008f, Blade, V(0, 0, s * 10)); Box(r, V(s * (0.254f + j * 0.008f), 0.305f - j * 0.055f, 0), V(0.004f, 0.012f, 0.16f), lace); } for (int k = 0; k < 5; k++) for (int j = 0; j < 3; j++) { float a = -Mathf.Pi / 2 + (k - 2) * 0.55f; RBox(r, V(Mathf.Cos(a) * 0.17f, -0.02f - j * 0.05f, Mathf.Sin(a) * 0.115f), V(0.08f, 0.046f, 0.008f), 0.003f, Blade, V(0, 90 - a * 57.3f + 180, 0)); }
    }

    /// <summary>The cut-proof suit, folded: a heavy grey bundle, its hood and visor on top.</summary>
    static void Suit(Node3D r) { var g = C(0.34f, 0.36f, 0.37f, 0.95f); RBox(r, V(0, 0.05f, 0), V(0.42f, 0.1f, 0.32f), 0.035f, g); RBox(r, V(0, 0.13f, 0.01f), V(0.39f, 0.07f, 0.29f), 0.03f, C(0.3f, 0.32f, 0.33f, 0.95f)); BallHi(r, V(0, 0.2f, 0.02f), 0.1f, g, V(1, 0.65f, 1)); RBox(r, V(0, 0.205f, -0.062f), V(0.13f, 0.06f, 0.05f), 0.015f, Dark); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.12f, 0.1f, -0.158f), V(0.03f, 0.13f, 0.012f), Dark); }

    static void Locker(Node3D r) { var g = C(0.28f, 0.36f, 0.33f, 0.8f); for (int i = 0; i < 3; i++) { float x = -0.46f + i * 0.46f; RBox(r, V(x, 0.95f, 0), V(0.45f, 1.9f, 0.45f), 0.008f, g); Box(r, V(x, 0.95f, -0.229f), V(0.41f, 1.82f, 0.01f), g); for (int j = 0; j < 4; j++) Box(r, V(x, 1.6f + j * 0.04f, -0.2355f), V(0.22f, 0.012f, 0.004f), Dark); RBox(r, V(x + 0.15f, 1.0f, -0.24f), V(0.025f, 0.1f, 0.02f), 0.006f, Steel); Box(r, V(x, 1.42f, -0.2355f), V(0.12f, 0.05f, 0.003f), Paper); } }
    static void Gauge(Node3D r) { RBox(r, V(0, 0, -0.03f), V(0.34f, 0.42f, 0.058f), 0.012f, C(0.3f, 0.33f, 0.32f, 0.8f)); Cyl(r, V(0, 0.05f, -0.062f), 0.13f, 0.008f, Paper, V(90, 0, 0), 40); Torus(r, V(0, 0.05f, -0.064f), 0.133f, 0.009f, Steel, V(90, 0, 0)); for (int i = 0; i < 11; i++) { float a = Mathf.Pi * 1.25f - i * Mathf.Pi * 0.15f; Box(r, V(Mathf.Cos(a) * 0.108f, 0.05f + Mathf.Sin(a) * 0.108f, -0.067f), V(0.02f, 0.004f, 0.001f), i > 6 ? C(0.6f, 0.08f, 0.06f) : Dark, V(0, 0, a * 57.3f)); } var n = Sub(r, "Needle", V(0, 0.05f, -0.07f)); Box(n, V(0.045f, 0, 0), V(0.1f, 0.006f, 0.002f), Dark); }

    // ---------------------------------------------------------------- 144

    static StandardMaterial3D Hemp => C(0.55f, 0.45f, 0.29f, 1f);
    static void Coil(Node3D r) { var p = new System.Collections.Generic.List<Vector3>(); // two layers: up round the outside, back down round the inside, the free end left lying across the floor
        for (int i = 0; i <= 150; i++) { float a = i * 0.42f, k = i / 150f, up = k < 0.5f ? k * 2 : 2 - k * 2, rr = Mathf.Lerp(0.33f, 0.272f, Mathf.SmoothStep(0.44f, 0.56f, k)) + Mathf.Sin(i * 1.7f) * 0.003f; p.Add(V(Mathf.Cos(a) * rr, 0.027f + up * 0.235f, Mathf.Sin(a) * rr)); }
        Tube(r, p, _ => 0.026f, Hemp, 600, 9); Tube(r, new[] { V(0.33f, 0.027f, 0), V(0.35f, 0.026f, -0.16f), V(0.5f, 0.026f, -0.3f), V(0.68f, 0.026f, -0.26f), V(0.78f, 0.026f, -0.4f) }, _ => 0.026f, Hemp, 40, 9); Cyl(r, V(0.765f, 0.026f, -0.375f), 0.0285f, 0.035f, Dark, V(90, -32, 0), 12); }
    static void Mount(Node3D r) { RBox(r, V(0, 0.03f, 0), V(0.9f, 0.06f, 0.9f), 0.01f, Steel); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Cyl(r, V(s * 0.38f, 0.07f, t * 0.38f), 0.03f, 0.03f, Dark, null, 6); Ring(Sub(r, "Jade", V(0, 0.135f, 0))); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.05f, 0.075f, 0), V(0.028f, 0.034f, 0.075f), 0.006f, Steel); for (int i = 0; i < 4; i++) Torus(r, V(0, 0.2f + i * 0.036f, 0), 0.03f, 0.017f, Hemp); }
    static void Ring(Node3D r) { Torus(r, V(0, 0, 0), 0.075f, 0.021f, C(0.2f, 0.42f, 0.27f, 0.35f), V(90, 0, 0)); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Ball(r, V(Mathf.Cos(a) * 0.075f, Mathf.Sin(a) * 0.075f, -0.021f), 0.006f, C(0.26f, 0.5f, 0.33f, 0.35f)); } }
    static void Oxygen(Node3D r) { var b = C(0.18f, 0.3f, 0.45f, 0.6f); Cyl(r, V(0, 0.17f, 0), 0.055f, 0.3f, b, null, 28); Ball(r, V(0, 0.32f, 0), 0.055f, b, V(1, 0.7f, 1)); Cyl(r, V(0, 0.375f, 0), 0.016f, 0.05f, Brass, null, 14); Cyl(r, V(0, 0.405f, 0), 0.026f, 0.014f, Dark, null, 10); Box(r, V(0, 0.19f, -0.0555f), V(0.05f, 0.1f, 0.002f), Paper); Tube(r, new[] { V(0.015f, 0.37f, 0), V(0.09f, 0.36f, 0), V(0.1f, 0.2f, -0.03f), V(0.085f, 0.08f, -0.06f) }, _ => 0.007f, Dark, 18, 8); Inst(Lathe(new[] { new Vector2(0.045f, 0), new Vector2(0.042f, 0.03f), new Vector2(0.015f, 0.055f), new Vector2(0.001f, 0.055f) }), Dark, r, V(0.085f, 0.02f, -0.075f)); }
    static void Gloves(Node3D r) { var l = C(0.42f, 0.29f, 0.15f, 0.95f); foreach (int s in new[] { -1, 1 }) { var n = Sub(r, "G" + s, V(s * 0.06f, 0.018f, 0)); n.RotationDegrees = V(0, s * 8, 0); RBox(n, V(0, 0, 0.01f), V(0.085f, 0.032f, 0.1f), 0.014f, l); RBox(n, V(0, 0, 0.075f), V(0.095f, 0.036f, 0.045f), 0.012f, Dark); for (int i = 0; i < 4; i++) Rod(n, V(-0.031f + i * 0.021f, 0, -0.035f), V(-0.034f + i * 0.023f, 0.002f, -0.1f + Mathf.Abs(i - 1.5f) * 0.008f), 0.0105f, l, 0.009f); Rod(n, V(-s * 0.04f, 0, 0.01f), V(-s * 0.068f, 0, -0.035f), 0.011f, l, 0.009f); } }

    // ---------------------------------------------------------------- 145

    /// <summary>A 2002 cordless phone, upright: "Lamp" is its call light.</summary>
    static void Phone(Node3D r)
    {
        var g = C(0.2f, 0.21f, 0.23f, 0.55f); var s0 = C(0.55f, 0.57f, 0.6f, 0.5f, 0.15f); RBox(r, V(0, 0.018f, 0.01f), V(0.1f, 0.034f, 0.12f), 0.012f, g); var h = Sub(r, "Set", V(0, 0.03f, 0.012f)); h.RotationDegrees = V(-12, 0, 0); RBox(h, V(0, 0.085f, 0), V(0.052f, 0.17f, 0.028f), 0.012f, s0); RBox(h, V(0, 0.125f, -0.0145f), V(0.038f, 0.034f, 0.003f), 0.001f, C(0.35f, 0.42f, 0.25f, 0.4f, 0, 0.35f)); Box(h, V(0, 0.158f, -0.0145f), V(0.022f, 0.004f, 0.002f), Dark); for (int j = 0; j < 4; j++) for (int i = 0; i < 3; i++) RBox(h, V(-0.013f + i * 0.013f, 0.079f - j * 0.013f, -0.0148f), V(0.0095f, 0.008f, 0.003f), 0.001f, g); foreach (int s in new[] { -1, 1 }) RBox(h, V(s * 0.013f, 0.096f, -0.0148f), V(0.012f, 0.007f, 0.003f), 0.001f, s < 0 ? C(0.12f, 0.45f, 0.18f) : C(0.55f, 0.1f, 0.08f)); Rod(h, V(0.017f, 0.165f, 0.004f), V(0.017f, 0.21f, 0.004f), 0.0055f, g); Ball(r, V(0.035f, 0.036f, -0.035f), 0.004f, Dark); var l = Sub(r, "Lamp", V(0.035f, 0.037f, -0.035f)); Ball(l, Vector3.Zero, 0.006f, C(0.9f, 0.15f, 0.08f, 0.3f, 0, 2.5f));
    }

    static void Case(Node3D r)
    {
        RBox(r, V(0, 0.45f, 0), V(0.62f, 0.9f, 0.62f), 0.01f, C(0.3f, 0.32f, 0.33f, 0.8f)); Box(r, V(0, 0.905f, 0), V(0.66f, 0.02f, 0.66f), Dark); var g = Glass(0.13f); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.28f, 1.13f, 0), V(0.012f, 0.42f, 0.56f), g); Box(r, V(0, 1.13f, s * 0.28f), V(0.548f, 0.42f, 0.012f), g); } Box(r, V(0, 1.346f, 0), V(0.572f, 0.012f, 0.572f), g); var w = C(0.86f, 0.9f, 0.92f, 0.8f); var rng = new Random(145);
        // the crack: somebody hit it, once, from the inside
        for (int i = 0; i < 9; i++) { float a = i * 0.7f + (float)rng.NextDouble() * 0.4f; var p = V(0.06f, 1.16f, -0.288f); for (int j = 0; j < 3; j++) { float q = 0.03f + (float)rng.NextDouble() * 0.05f; a += (float)rng.NextDouble() * 0.6f - 0.3f; var e = p + V(Mathf.Cos(a) * q, Mathf.Sin(a) * q, 0); if (Mathf.Abs(e.X) > 0.26f || e.Y is < 0.94f or > 1.32f) break; Rod(r, p, e, 0.0014f, w, 0.0007f); p = e; } }
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Box(r, V(s * 0.283f, 1.13f, t * 0.283f), V(0.016f, 0.43f, 0.016f), Steel);
    }

    static void Audio(Node3D r)
    {
        RBox(r, V(0, 0.74f, 0), V(1.5f, 0.04f, 0.7f), 0.008f, Wood); Legs(r, 0.7f, 0.3f, 0.72f, 0.045f, Dark); var g = C(0.16f, 0.17f, 0.18f, 0.7f); RBox(r, V(-0.3f, 0.81f, 0.05f), V(0.7f, 0.1f, 0.4f), 0.012f, g, V(-7, 0, 0)); for (int i = 0; i < 8; i++) { float x = -0.58f + i * 0.08f; Box(r, V(x, 0.866f, 0.0f), V(0.008f, 0.004f, 0.16f), Dark, V(-7, 0, 0)); RBox(r, V(x, 0.872f, -0.03f + (i * 37 % 10) * 0.007f), V(0.03f, 0.018f, 0.016f), 0.004f, i % 3 == 0 ? C(0.6f, 0.15f, 0.1f) : Paper, V(-7, 0, 0)); Cyl(r, V(x, 0.885f, 0.15f), 0.011f, 0.016f, Steel, null, 14); }
        // two tape spools, always turning; headphones over the edge
        RBox(r, V(0.42f, 0.86f, 0.12f), V(0.5f, 0.2f, 0.3f), 0.012f, g); foreach (int s in new[] { -1, 1 }) { var n = Sub(r, s < 0 ? "Spool0" : "Spool1", V(0.42f + s * 0.12f, 0.88f, -0.036f)); Cyl(n, Vector3.Zero, 0.075f, 0.01f, C(0.24f, 0.15f, 0.1f, 0.8f), V(90, 0, 0), 32); for (int i = 0; i < 3; i++) Box(n, V(0, 0, -0.007f), V(0.14f, 0.014f, 0.003f), Steel, V(0, 0, i * 60)); } Tube(r, new[] { V(0.24f, 0.785f, -0.2f), V(0.26f, 0.86f, -0.2f), V(0.33f, 0.89f, -0.2f), V(0.4f, 0.86f, -0.2f), V(0.42f, 0.785f, -0.2f) }, _ => 0.008f, Dark, 20, 8, true); foreach (float x in new[] { 0.24f, 0.42f }) Cyl(r, V(x, 0.795f, -0.2f), 0.036f, 0.028f, g, V(0, 0, 90), 24);
    }

    static void Foam(Node3D r) { var m = C(0.16f, 0.165f, 0.18f, 1f); Box(r, V(0, 0, -0.008f), V(1.0f, 1.0f, 0.014f), m); for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) Inst(Lathe(new[] { new Vector2(0.112f, 0), new Vector2(0.001f, 0.055f) }, 4), m, r, V(-0.4167f + i * 0.1667f, -0.4167f + j * 0.1667f, -0.0155f), V(-90, 0, 45)); }
}
