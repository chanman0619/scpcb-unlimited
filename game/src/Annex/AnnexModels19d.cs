using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-162 to 165. Furniture faces -z; wall things have their back at z 0 and face -z.</summary>
public static class AnnexModels19d
{
    static StandardMaterial3D Metal(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Enamel => C(0.7f, 0.71f, 0.68f, 0.8f);
    static StandardMaterial3D Sand => C(0.72f, 0.56f, 0.34f, 1f);
    static StandardMaterial3D Clear(float a) => Glass(a, new Color(0.7f, 0.72f, 0.9f));

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "ball162": BallOf(r); return true;
            case "cage162": Cage(r); return true;
            case "rack162": Rack(r); return true;
            case "cutter162": Cutter(r); return true;
            case "book162": Book(r); return true;
            case "gloves162": Gauntlets(r); return true;
            case "hooks162": Tin(r); return true;
            case "trap162": Trap(r); return true;
            case "castaway163": Castaway(r); return true;
            case "craft163": Craft(r); return true;
            case "easel163": Easel(r); return true;
            case "vent163": Vent(r); return true;
            case "filter163": FilterPack(r); return true;
            case "board163": Board(r); return true;
            case "stool163": Stool(r); return true;
            case "games163": Games(r); return true;
            case "aquarium164": Aquarium(r); return true;
            case "squid164": AnnexModels19e.Squid(r); return true;
            case "jars164": Jars(r); return true;
            case "medcab164": MedCab(r); return true;
            case "gloves164": GloveBox(r); return true;
            case "dose164": Dose(r); return true;
            case "dune165": AnnexModels19e.Dune(r); return true;
            case "emitter165": Emitter(r); return true;
            case "sign165": SandSign(r); return true;
            case "gate165": Gate(r); return true;
            case "rack165": FlameRack(r); return true;
            case "flamer165": AnnexModels19f.Flamer(r); return true;
            case "fuel165": AnnexModels19f.Canister(r, V(0, 0.115f, 0), true); return true;
            case "straps158": AnnexModels19f.Straps(r); return true;
            case "suits163": AnnexModels19f.Suits163(r); return true;
            case "glass165": Slag(r); return true;
        }
        return AnnexModels20.Make(name, r);
    }

    // ---------------------------------------------------------------- 162

    /// <summary>A barbed hook, its shank along +y from 'at', turned by 'rot'.</summary>
    static void Hook(Node3D r, Vector3 at, float s, Vector3 rot, Material m)
    {
        var n = Sub(r, "", at); n.RotationDegrees = rot; Tube(n, new[] { V(0, 0, 0), V(0, 0.08f * s, 0), V(0.02f * s, 0.125f * s, 0), V(0.055f * s, 0.12f * s, 0), V(0.062f * s, 0.07f * s, 0) }, t => Mathf.Lerp(0.0045f, 0.0012f, t * t) * s, m, 14, 6);
    }
    static void BallOf(Node3D r)
    {
        // a core of tangled wire, then hooks, needles and scissors standing out of it
        var c = V(0, 1.05f, 0); var rad = V(1.13f, 1.0f, 1.13f); var dull = C(0.34f, 0.33f, 0.31f, 0.7f, 0.25f); var rust = C(0.35f, 0.2f, 0.12f, 0.95f); var bright = C(0.62f, 0.63f, 0.64f, 0.4f, 0.4f); Blob(r, c, 0.98f, C(0.07f, 0.062f, 0.055f, 1f), V(1.02f, 0.9f, 1.02f), 162, 0.3f, 34, 48); var g = new Random(162); Material[] ms = { dull, rust, bright, dull };
        for (int i = 0; i < 84; i++) { var p = new List<Vector3>(); float a = (float)g.NextDouble() * 360, b = g.Next(-70, 80); for (int k = 0; k < 9; k++) { p.Add(Ell(c, rad, a, b, 0.9f + 0.13f * (float)g.NextDouble())); a += g.Next(12, 34); b = Mathf.Clamp(b + g.Next(-26, 27), -78, 85); } float t = 0.0025f + 0.006f * (float)g.NextDouble(); Tube(r, p, _ => t, i % 5 == 0 ? C(0.7f, 0.72f, 0.7f, 0.3f) : ms[i % 4], 44, 6); }
        for (int i = 0; i < 270; i++) { float a = (float)g.NextDouble() * 360, b = -58 + 143 * (float)g.NextDouble(); var p = Ell(c, rad, a, b, 0.95f); Hook(r, p, 1.0f + 1.5f * (float)g.NextDouble(), V(90 - b + g.Next(-50, 51), a, g.Next(-60, 61)), ms[g.Next(4)]); }
        for (int i = 0; i < 170; i++) { float a = (float)g.NextDouble() * 360, b = -55 + 138 * (float)g.NextDouble(); var p = Ell(c, rad, a, b, 0.92f); var q = Ell(c, rad, a + g.Next(-6, 7), b + g.Next(-6, 7), 1.05f + 0.12f * (float)g.NextDouble()); Rod(r, p, q, 0.0035f, bright, 0.0006f); }
        for (int i = 0; i < 12; i++) { float a = i * 30 + g.Next(20), b = g.Next(-30, 70); var n = Sub(r, "", Ell(c, rad, a, b, 0.99f)); n.RotationDegrees = V(90 - b + g.Next(-40, 41), a, g.Next(-70, 71)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.012f, 0.1f, s * 0.0025f), V(0.016f, 0.15f, 0.003f), 0.001f, bright, V(0, 0, s * -9)); Torus(n, V(s * 0.035f, -0.01f, 0), 0.026f, 0.005f, i % 2 == 0 ? Dark : C(0.4f, 0.08f, 0.06f, 0.7f), V(90, 0, 0)); } }
        Tube(r, new[] { Ell(c, rad, 176, 10, 1.03f), Ell(c, rad, 183, 13, 1.07f), Ell(c, rad, 189, 7, 1.02f), Ell(c, rad, 196, 12, 1.05f) }, _ => 0.003f, C(0.75f, 0.06f, 0.05f, 0.9f), 24, 6);
    }
    static void Cage(Node3D r)
    {
        // a steel box with its back and sides whole and one leaf of the door folded outwards
        var m = Metal(0.5f); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 1.62f, 1.4f, 0), V(0.08f, 2.8f, 3.3f), 0.01f, m); for (int i = 0; i < 3; i++) RBox(r, V(s * 1.685f, 1.4f, -1.2f + i * 1.2f), V(0.05f, 2.8f, 0.09f), 0.006f, Metal(0.42f)); RBox(r, V(s * 1.52f, 1.4f, -1.62f), V(0.14f, 2.8f, 0.07f), 0.006f, Metal(0.42f)); } RBox(r, V(0, 1.4f, 1.62f), V(3.16f, 2.8f, 0.08f), 0.01f, m); RBox(r, V(0, 2.85f, 0), V(3.4f, 0.09f, 3.4f), 0.01f, m); RBox(r, V(0, 0.006f, 0), V(3.14f, 0.012f, 3.14f), 0.002f, Metal(0.45f));
        var l = Sub(r, "", V(-1.5f, 0, -1.68f)); l.RotationDegrees = V(0, 118, 0); RBox(l, V(0.7f, 1.4f, 0), V(1.4f, 2.7f, 0.07f), 0.01f, m); RBox(l, V(0.7f, 1.2f, -0.05f), V(1.0f, 0.12f, 0.05f), 0.006f, Metal(0.42f)); var q = Sub(r, "", V(1.5f, 0, -1.68f)); q.RotationDegrees = V(0, -128, 0); RBox(q, V(-0.35f, 1.4f, 0), V(0.7f, 2.7f, 0.07f), 0.01f, m); var f = Sub(q, "", V(-0.7f, 0, 0)); f.RotationDegrees = V(0, -34, 4); RBox(f, V(-0.33f, 1.4f, 0), V(0.66f, 2.66f, 0.07f), 0.01f, m); for (int i = 0; i < 7; i++) Blob(f, V(-0.12f - 0.08f * i, 0.8f + (i * 37 % 13) * 0.09f, 0.03f), 0.045f, Metal(0.4f), V(1, 1, 0.4f), 1620 + i, 0.3f, 8, 12);
    }
    static void Rack(Node3D r)
    {
        RBox(r, V(0, 1.0f, -0.02f), V(2.0f, 1.9f, 0.03f), 0.006f, Metal(0.6f)); RBox(r, V(0.2f, 0.95f, -0.32f), V(1.5f, 0.035f, 0.5f), 0.006f, Metal(0.85f)); foreach (float x in new[] { -0.5f, 0.9f }) RBox(r, V(x, 0.47f, -0.52f), V(0.04f, 0.94f, 0.04f), 0.004f, Steel);
        foreach (float x in new[] { -0.55f, 0.15f }) { Rod(r, V(x, 1.78f, -0.03f), V(x, 1.78f, -0.16f), 0.012f, Steel); RBox(r, V(x, 1.42f, -0.14f), V(0.48f, 0.6f, 0.15f), 0.05f, C(0.2f, 0.22f, 0.2f, 0.95f)); RBox(r, V(x, 1.45f, -0.235f), V(0.36f, 0.4f, 0.035f), 0.012f, Metal(0.7f)); foreach (int s in new[] { -1, 1 }) RBox(r, V(x + s * 0.29f, 1.55f, -0.14f), V(0.13f, 0.32f, 0.15f), 0.05f, C(0.24f, 0.26f, 0.23f, 0.95f)); }
    }
    static void Cutter(Node3D r)
    {
        RBox(r, V(0, 0.3f, 0), V(0.5f, 0.05f, 0.8f), 0.01f, C(0.55f, 0.42f, 0.1f, 0.8f)); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Cyl(r, V(s * 0.22f, 0.08f, t * 0.32f), 0.08f, 0.04f, Dark, V(0, 0, 90), 24); RBox(r, V(0, 0.5f, 0.22f), V(0.38f, 0.34f, 0.32f), 0.02f, C(0.55f, 0.42f, 0.1f, 0.8f)); Rod(r, V(0, 0.34f, 0.36f), V(0, 1.0f, 0.42f), 0.014f, Steel); Rod(r, V(-0.18f, 1.0f, 0.42f), V(0.18f, 1.0f, 0.42f), 0.014f, Dark); Cyl(r, V(0, 0.52f, -0.08f), 0.07f, 0.34f, Metal(0.8f), V(90, 0, 0), 28);
        foreach (int s in new[] { -1, 1 }) Tube(r, new[] { V(s * 0.03f, 0.52f, -0.25f), V(s * 0.16f, 0.53f, -0.38f), V(s * 0.15f, 0.55f, -0.56f), V(s * 0.06f, 0.56f, -0.68f) }, t => Mathf.Lerp(0.034f, 0.008f, t), Steel, 20, 8); Tube(r, new[] { V(0.12f, 0.6f, 0.1f), V(0.26f, 0.7f, 0.0f), V(0.12f, 0.6f, -0.06f) }, _ => 0.012f, Dark, 16, 10);
    }
    static void Book(Node3D r) { RBox(r, V(0, 0.008f, 0), V(0.32f, 0.016f, 0.42f), 0.003f, C(0.12f, 0.17f, 0.14f, 0.95f)); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.077f, 0.0195f, 0), V(0.148f, 0.007f, 0.4f), Paper); LinesFlat(r, V(s * 0.077f - 0.062f, 0.0236f, -0.16f), 0.12f, 14, 0.023f, C(0.15f, 0.17f, 0.35f, 0.9f), 162 + s); } Rod(r, V(0.05f, 0.03f, 0.1f), V(0.13f, 0.03f, -0.03f), 0.004f, Dark); }
    static void Gauntlets(Node3D r)
    {
        foreach (int s in new[] { -1, 1 }) { var n = Sub(r, "", V(s * 0.085f, 0.04f, 0)); n.RotationDegrees = V(0, s * -8, 0); Cyl(n, V(0, 0, 0.1f), 0.062f, 0.16f, C(0.28f, 0.2f, 0.12f, 0.95f), V(90, 0, 0), 24, 0.05f); RBox(n, V(0, 0.004f, -0.03f), V(0.1f, 0.055f, 0.12f), 0.02f, C(0.28f, 0.2f, 0.12f, 0.95f)); for (int i = 0; i < 3; i++) RBox(n, V(0, 0.036f, -0.075f + i * 0.045f), V(0.095f, 0.008f, 0.04f), 0.003f, Metal(0.85f), V(-6, 0, 0)); for (int f = 0; f < 4; f++) for (int k = 0; k < 3; k++) RBox(n, V(-0.036f + f * 0.024f, 0.012f - k * 0.004f, -0.1f - k * 0.026f), V(0.021f, 0.03f, 0.025f), 0.006f, Metal(0.75f)); RBox(n, V(-s * 0.06f, 0, -0.055f), V(0.026f, 0.03f, 0.075f), 0.009f, Metal(0.75f), V(0, s * 24, 0)); for (int i = 0; i < 3; i++) RBox(n, V(0, 0.055f - i * 0.003f, 0.06f + i * 0.045f), V(0.09f, 0.007f, 0.04f), 0.003f, Metal(0.85f)); }
    }
    static void Tin(Node3D r) { Cyl(r, V(0, 0.018f, 0), 0.055f, 0.034f, C(0.5f, 0.36f, 0.12f, 0.6f, 0.2f), null, 36); Cyl(r, V(0, 0.0365f, 0), 0.051f, 0.003f, Dark, null, 36); var g = new Random(1620); for (int i = 0; i < 16; i++) Hook(r, V(-0.035f + 0.07f * (float)g.NextDouble(), 0.036f, -0.035f + 0.07f * (float)g.NextDouble()), 0.32f + 0.15f * (float)g.NextDouble(), V(g.Next(20, 85), g.Next(360), 0), i % 3 == 0 ? C(0.35f, 0.2f, 0.12f, 0.9f) : Steel); }
    static void Trap(Node3D r) { var g = new Random(1621); for (int k = 0; k < 4; k++) { var p = new List<Vector3>(); for (int i = 0; i < 9; i++) p.Add(V(-0.55f + i * 0.1375f, 0.004f + 0.006f * (i % 2), -0.33f + k * 0.22f + 0.1f * ((float)g.NextDouble() - 0.5f))); Tube(r, p, _ => 0.0014f, C(0.7f, 0.72f, 0.7f, 0.4f), 30, 5); foreach (var q in p) Hook(r, q, 0.5f, V(g.Next(-40, 40), g.Next(360), 0), Steel); } }

    // ---------------------------------------------------------------- 163

    static void Castaway(Node3D r)
    {
        // faces -z. A narrow three-sided body two metres high, clear, with the works showing; one ring of eye right round it; eight legs
        var b = Sub(r, "Body", default); var skin = Clear(0.3f); var inner = C(0.45f, 0.36f, 0.52f, 0.7f); var gut = C(0.55f, 0.42f, 0.46f, 0.7f); var spec = new (float y, float w)[] { (0.78f, 0.3f), (0.95f, 0.38f), (1.2f, 0.33f), (1.45f, 0.25f), (1.7f, 0.165f), (1.9f, 0.09f), (2.0f, 0.02f) };
        var pts = new List<Vector3>(); foreach (var (y, _) in spec) pts.Add(V(0, y, 0)); float W(float t) { float y = Mathf.Lerp(0.78f, 2.0f, t); for (int i = 0; i + 1 < spec.Length; i++) if (y <= spec[i + 1].y) return Mathf.Lerp(spec[i].w, spec[i + 1].w, (y - spec[i].y) / (spec[i + 1].y - spec[i].y)); return 0.02f; } Tube(b, pts, W, skin, 40, 32, true); Ball(b, V(0, 0.8f, 0), 0.31f, skin, V(1, 0.4f, 1));
        // what shows through it
        Tube(b, new[] { V(0, 0.85f, 0), V(0.05f, 1.1f, 0.02f), V(-0.04f, 1.35f, 0), V(0, 1.62f, 0) }, t => Mathf.Lerp(0.07f, 0.03f, t), gut, 30, 14); Ball(b, V(-0.1f, 1.02f, -0.02f), 0.085f, inner, V(1, 1.3f, 0.9f)); Ball(b, V(0.12f, 1.08f, 0.04f), 0.07f, inner, V(0.9f, 1.4f, 1)); Ball(b, V(0, 1.72f, 0), 0.075f, C(0.6f, 0.55f, 0.66f, 0.7f), V(1, 1.2f, 1)); for (int i = 0; i < 6; i++) { float a = i * 60; Tube(b, new[] { V(0, 0.86f, 0), Ell(V(0, 1.15f, 0), V(0.25f, 0.1f, 0.25f), a, 0), Ell(V(0, 1.5f, 0), V(0.16f, 0.1f, 0.16f), a + 20, 0), V(0, 1.7f, 0) }, _ => 0.006f, C(0.45f, 0.2f, 0.4f, 0.7f), 26, 6); }
        // the eye, and the gills
        Torus(b, V(0, 1.6f, 0), 0.197f, 0.024f, C(0.07f, 0.05f, 0.13f, 0.12f)); foreach (float y in new[] { 1.566f, 1.634f }) Torus(b, V(0, y, 0), y < 1.6f ? 0.209f : 0.186f, 0.007f, C(0.5f, 0.46f, 0.6f, 0.6f)); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 5; i++) RBox(b, V(s * (0.328f - i * 0.011f), 1.05f + i * 0.055f, 0), V(0.012f, 0.03f, 0.16f - i * 0.012f), 0.005f, C(0.55f, 0.3f, 0.45f, 0.6f), V(0, 0, s * 20));
        for (int i = 0; i < 8; i++)
        {
            float a = 22.5f + i * 45; var l = Sub(r, "Leg" + i, V(Mathf.Sin(Mathf.DegToRad(a)) * 0.2f, 0.82f, Mathf.Cos(Mathf.DegToRad(a)) * 0.2f)); l.RotationDegrees = V(0, a, 0); Tube(l, new[] { V(0, 0, 0), V(0, 0.1f, 0.17f), V(0, -0.12f, 0.36f), V(0, -0.5f, 0.35f), V(0, -0.8f, 0.42f) }, t => Mathf.Lerp(0.052f, 0.017f, t), skin, 28, 14, true); Tube(l, new[] { V(0, 0, 0), V(0, 0.09f, 0.17f), V(0, -0.12f, 0.355f), V(0, -0.5f, 0.35f), V(0, -0.78f, 0.415f) }, t => Mathf.Lerp(0.018f, 0.006f, t), inner, 26, 8); Ball(l, V(0, -0.802f, 0.425f), 0.024f, C(0.5f, 0.45f, 0.58f, 0.7f), V(1.2f, 0.6f, 1.5f));
        }
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? 1 : -1; var h = Sub(r, "Small" + i, V(s * 0.17f, 1.2f, -0.26f)); Tube(h, new[] { V(0, 0, 0), V(s * 0.05f, -0.06f, -0.13f), V(-s * 0.05f, -0.02f, -0.27f) }, t => Mathf.Lerp(0.026f, 0.015f, t), Clear(0.45f), 18, 12, true); Tube(h, new[] { V(0, 0, 0), V(s * 0.05f, -0.06f, -0.13f), V(-s * 0.05f, -0.02f, -0.27f) }, _ => 0.007f, inner, 16, 8); for (int f = 0; f < 4; f++) Tube(h, new[] { V(-s * 0.05f, -0.02f, -0.27f), V(-s * 0.055f, 0.012f - f * 0.022f, -0.32f), V(-s * 0.05f, 0.016f - f * 0.024f, -0.37f) }, t => Mathf.Lerp(0.0085f, 0.004f, t), Clear(0.6f), 10, 8);
            var g = Sub(r, "Big" + i, V(s * 0.16f, 0.72f, -0.2f)); Tube(g, new[] { V(0, 0, 0), V(s * 0.16f, 0.12f, -0.24f), V(-s * 0.02f, 0.24f, -0.5f) }, t => Mathf.Lerp(0.07f, 0.055f, t), Clear(0.5f), 22, 14, true); Tube(g, new[] { V(0, 0, 0), V(s * 0.16f, 0.12f, -0.24f), V(-s * 0.02f, 0.24f, -0.5f) }, _ => 0.024f, inner, 18, 8); RBox(g, V(-s * 0.03f, 0.26f, -0.6f), V(0.05f, 0.2f, 0.2f), 0.024f, C(0.48f, 0.4f, 0.55f, 0.6f)); for (int f = 0; f < 3; f++) RBox(g, V(-s * 0.035f, 0.19f + f * 0.07f, -0.74f), V(0.045f, 0.05f, 0.16f), 0.02f, C(0.48f, 0.4f, 0.55f, 0.6f));
        }
    }
    static void Craft(Node3D r)
    {
        var hull = C(0.33f, 0.32f, 0.37f, 0.55f, 0.35f); var scar = C(0.13f, 0.12f, 0.13f, 1f); Blob(r, V(0, 0.95f, 0), 0.82f, hull, V(1.1f, 0.92f, 1.15f), 163, 0.05f, 26, 40); for (int i = 0; i < 5; i++) { float a = i * 72; var p = new List<Vector3>(); for (int k = 0; k <= 8; k++) p.Add(Ell(V(0, 0.95f, 0), V(0.93f, 0.79f, 0.97f), a + 8 * Mathf.Sin(k), -60 + k * 17.5f, 1.02f)); Tube(r, p, _ => 0.022f, C(0.24f, 0.23f, 0.28f, 0.6f, 0.3f), 32, 10); } foreach (float a in new[] { 40f, 160f, 280f }) Tube(r, new[] { Ell(V(0, 0.95f, 0), V(0.8f, 0.7f, 0.8f), a, -35), Ell(V(0, 0.5f, 0), V(1.0f, 0.1f, 1.0f), a, 0), Ell(V(0, 0.02f, 0), V(1.05f, 0.1f, 1.05f), a, 0) }, t => Mathf.Lerp(0.06f, 0.035f, t), hull, 20, 12);
        // the hatch, with what's inside glowing where nobody looks after it
        Cyl(r, V(0, 1.0f, -0.93f), 0.36f, 0.05f, C(0.2f, 0.19f, 0.24f, 0.6f, 0.3f), V(84, 0, 0), 40); Cyl(r, V(0, 1.004f, -0.96f), 0.29f, 0.03f, C(0.03f, 0.025f, 0.05f, 0.9f), V(84, 0, 0), 40); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; Ball(r, V(Mathf.Cos(a) * 0.17f, 1.0f + Mathf.Sin(a) * 0.17f, -0.985f), 0.021f, C(0.45f, 0.3f, 0.9f, 0.4f, 0, 1.6f)); } var g = new Random(163); for (int i = 0; i < 14; i++) { float a = 60 + g.Next(110), b = g.Next(-10, 60); Blob(r, Ell(V(0, 0.95f, 0), V(0.9f, 0.755f, 0.94f), a, b, 1.0f), 0.06f + 0.07f * (float)g.NextDouble(), scar, V(1, 1, 1) * 0.8f, 1630 + i, 0.35f, 8, 12); } RBox(r, V(0.7f, 1.35f, 0.3f), V(0.34f, 0.26f, 0.02f), 0.004f, Metal(0.8f), V(30, 66, 0));
    }
    static void Easel(Node3D r)
    {
        var w = AnnexKit.Mat("wood.jpg", new Color(0.7f, 0.6f, 0.45f)); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.34f, 0.01f, -0.18f), V(s * 0.06f, 1.75f, 0.06f), 0.017f, w); Rod(r, V(0, 0.01f, 0.42f), V(0, 1.7f, 0.075f), 0.017f, w); RBox(r, V(0, 0.9f, -0.085f), V(0.72f, 0.03f, 0.07f), 0.004f, w); var c = Sub(r, "", V(0, 1.27f, -0.055f)); c.RotationDegrees = V(7, 0, 0); RBox(c, default, V(0.82f, 0.62f, 0.024f), 0.004f, C(0.83f, 0.82f, 0.77f, 1f)); var u = Sub(c, "Uv", V(0, 0, -0.0175f));
        StandardMaterial3D P(float a, float b, float d) => C(a, b, d, 0.8f, 0, 0.9f); void Q(float x, float y, float sx, float sy, Material m, float z) => Box(u, V(x, y, z), V(sx, sy, 0.0016f), m); Q(0, 0.105f, 0.78f, 0.39f, P(0.2f, 0.12f, 0.45f), 0); Q(0, -0.2f, 0.78f, 0.22f, P(0.1f, 0.32f, 0.42f), -0.0003f); Blob(u, V(0.12f, -0.12f, -0.001f), 0.2f, P(0.16f, 0.45f, 0.5f), V(1.7f, 0.5f, 0.008f), 5, 0.1f); Ball(u, V(-0.22f, 0.17f, -0.002f), 0.055f, P(0.95f, 0.8f, 0.95f), V(1, 1, 0.03f)); Ball(u, V(-0.09f, 0.22f, -0.002f), 0.02f, P(0.9f, 0.5f, 0.6f), V(1, 1, 0.06f)); for (int i = 0; i < 5; i++) { float x = -0.3f + i * 0.14f, h = 0.12f + 0.03f * (i * 7 % 4); Rod(u, V(x, -0.14f, -0.005f), V(x + 0.01f, -0.14f + h, -0.005f), 0.004f, P(0.5f, 0.2f, 0.55f)); for (int k = 0; k < 4; k++) Rod(u, V(x + 0.01f, -0.14f + h, -0.006f), V(x + 0.01f + 0.045f * Mathf.Cos(0.5f + k * 0.7f), -0.14f + h + 0.045f * Mathf.Sin(0.5f + k * 0.7f), -0.006f), 0.0035f, P(0.8f, 0.4f, 0.8f), 0.001f); }
        RBox(r, V(0.55f, 0.32f, -0.1f), V(0.3f, 0.64f, 0.3f), 0.01f, Metal(0.7f)); for (int i = 0; i < 4; i++) { Cyl(r, V(0.47f + i % 2 * 0.14f, 0.67f, -0.16f + i / 2 * 0.13f), 0.032f, 0.06f, Glass(0.35f), null, 20); Rod(r, V(0.47f + i % 2 * 0.14f, 0.66f, -0.16f + i / 2 * 0.13f), V(0.5f + i % 2 * 0.14f, 0.84f, -0.14f + i / 2 * 0.13f), 0.004f, w); }
    }
    static void Vent(Node3D r)
    {
        RBox(r, V(0, 0, -0.05f), V(0.7f, 0.62f, 0.1f), 0.01f, Enamel); Box(r, V(0, -0.03f, -0.1045f), V(0.56f, 0.44f, 0.003f), C(0.8f, 0.8f, 0.76f, 1f)); var d = Sub(r, "Dirty", default); Box(d, V(0, -0.03f, -0.1105f), V(0.555f, 0.435f, 0.002f), C(0.13f, 0.12f, 0.1f, 1f)); for (int i = 0; i < 9; i++) RBox(r, V(0, -0.22f + i * 0.048f, -0.12f), V(0.58f, 0.011f, 0.013f), 0.002f, Steel); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.29f, -0.03f, -0.113f), V(0.02f, 0.46f, 0.016f), 0.003f, Steel); Cyl(r, V(0.24f, 0.25f, -0.103f), 0.033f, 0.008f, Paper, V(90, 0, 0), 24); Rod(r, V(0.24f, 0.25f, -0.109f), V(0.22f, 0.27f, -0.109f), 0.0016f, C(0.6f, 0.05f, 0.04f, 0.8f));
    }
    static void FilterPack(Node3D r) { RBox(r, V(0, 0.03f, 0), V(0.3f, 0.055f, 0.24f), 0.006f, C(0.38f, 0.42f, 0.46f, 0.9f)); for (int i = 0; i < 13; i++) RBox(r, V(-0.125f + i * 0.0208f, 0.06f, 0), V(0.011f, 0.014f, 0.2f), 0.003f, C(0.85f, 0.85f, 0.81f, 1f)); Box(r, V(0, 0.03f, -0.1215f), V(0.12f, 0.035f, 0.003f), Paper); Lines(r, V(-0.05f, 0.04f, -0.1235f), 0.1f, 3, 0.009f, Dark, 163); }
    static void Board(Node3D r) { RBox(r, V(0, 0.012f, 0), V(0.5f, 0.024f, 0.5f), 0.004f, C(0.3f, 0.2f, 0.12f, 0.9f)); for (int i = 0; i < 64; i++) if ((i / 8 + i) % 2 == 0) Box(r, V(-0.196f + i % 8 * 0.056f, 0.0255f, -0.196f + i / 8 * 0.056f), V(0.055f, 0.003f, 0.055f), C(0.72f, 0.65f, 0.5f, 0.9f)); var g = new Random(1633); for (int i = 0; i < 13; i++) { int q = g.Next(64); Cyl(r, V(-0.196f + q % 8 * 0.056f, 0.034f, -0.196f + q / 8 * 0.056f), 0.02f, 0.012f, i < 9 ? C(0.08f, 0.08f, 0.09f, 0.5f) : C(0.85f, 0.83f, 0.76f, 0.5f), null, 24); } }
    static void Stool(Node3D r) { Cyl(r, V(0, 0.33f, 0), 0.42f, 0.14f, C(0.3f, 0.26f, 0.4f, 0.98f), null, 40, 0.38f); Torus(r, V(0, 0.41f, 0), 0.36f, 0.05f, C(0.34f, 0.3f, 0.45f, 0.98f)); Cyl(r, V(0, 0.14f, 0), 0.12f, 0.26f, Metal(0.7f), null, 28); Cyl(r, V(0, 0.015f, 0), 0.3f, 0.03f, Metal(0.6f), null, 36); }
    static void Games(Node3D r) { var w = AnnexKit.Mat("wood.jpg", new Color(0.6f, 0.52f, 0.42f)); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.5f, 0.6f, 0), V(0.03f, 1.2f, 0.32f), 0.004f, w); foreach (float y in new[] { 0.05f, 0.42f, 0.8f, 1.19f }) RBox(r, V(0, y, 0), V(0.97f, 0.025f, 0.32f), 0.003f, w); var g = new Random(1634); foreach (float y in new[] { 0.0625f, 0.4325f, 0.8125f }) { float t = y; for (int i = 0; i < 4; i++) { float h = 0.045f + 0.02f * g.Next(3); RBox(r, V(-0.2f + 0.02f * g.Next(3), t + h / 2, 0.01f), V(0.4f, h, 0.27f), 0.003f, C(0.2f + 0.4f * (float)g.NextDouble(), 0.2f + 0.3f * (float)g.NextDouble(), 0.2f + 0.3f * (float)g.NextDouble(), 0.9f), V(0, g.Next(-5, 6), 0)); t += h + 0.001f; } RBox(r, V(0.25f, y + 0.07f, 0), V(0.2f, 0.14f, 0.2f), 0.006f, C(0.4f, 0.32f, 0.24f, 0.95f)); } }

    // ---------------------------------------------------------------- 164

    static void Aquarium(Node3D r)
    {
        RBox(r, V(0, 0.36f, 0), V(1.6f, 0.72f, 0.72f), 0.012f, Metal(0.55f)); foreach (float x in new[] { -0.4f, 0.4f }) { RBox(r, V(x, 0.36f, -0.364f), V(0.74f, 0.6f, 0.012f), 0.004f, Metal(0.7f)); RBox(r, V(x + 0.3f * Mathf.Sign(-x), 0.4f, -0.378f), V(0.02f, 0.14f, 0.018f), 0.005f, Steel); }
        Box(r, V(0, 0.745f, 0), V(1.5f, 0.05f, 0.62f), C(0.55f, 0.5f, 0.4f, 1f)); Box(r, V(0, 1.06f, 0), V(1.48f, 0.56f, 0.6f), new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.55f, 0.6f, 0.25f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.4f, CullMode = BaseMaterial3D.CullModeEnum.Back }); foreach (int s in new[] { -1, 1 }) { Box(r, V(0, 1.1f, s * 0.315f), V(1.5f, 0.68f, 0.01f), Glass(0.12f)); Box(r, V(s * 0.755f, 1.1f, 0), V(0.01f, 0.68f, 0.62f), Glass(0.12f)); foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 0.765f, 1.1f, t * 0.325f), V(0.03f, 0.72f, 0.03f), 0.004f, Steel); }
        foreach (int s in new[] { -1, 1 }) { RBox(r, V(0, 1.46f, s * 0.325f), V(1.56f, 0.03f, 0.03f), 0.004f, Steel); RBox(r, V(s * 0.765f, 1.46f, 0), V(0.03f, 0.03f, 0.62f), 0.004f, Steel); } RBox(r, V(0.3f, 1.5f, 0), V(0.7f, 0.05f, 0.3f), 0.01f, Dark); Box(r, V(0.3f, 1.473f, 0), V(0.62f, 0.004f, 0.22f), C(0.75f, 0.9f, 1, 0.5f, 0, 1.5f)); var g = new Random(1640); for (int i = 0; i < 14; i++) Blob(r, V(-0.66f + 1.32f * (float)g.NextDouble(), 0.785f, -0.22f + 0.44f * (float)g.NextDouble()), 0.03f + 0.03f * (float)g.NextDouble(), C(0.35f, 0.34f, 0.32f, 1f), V(1.2f, 0.7f, 1), 1641 + i, 0.25f, 8, 12); Tube(r, new[] { V(-0.68f, 1.52f, 0.2f), V(-0.68f, 1.2f, 0.22f), V(-0.68f, 0.82f, 0.2f) }, _ => 0.012f, Dark, 14, 10);
    }
    static void Jars(Node3D r)
    {
        RBox(r, V(0, 0.88f, 0), V(2.2f, 0.04f, 0.66f), 0.006f, Metal(0.95f)); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) RBox(r, V(s * 1.03f, 0.43f, t * 0.27f), V(0.045f, 0.86f, 0.045f), 0.005f, Steel); RBox(r, V(-0.5f, 0.44f, 0.02f), V(0.9f, 0.8f, 0.56f), 0.014f, Enamel); RBox(r, V(-0.5f, 0.46f, -0.268f), V(0.82f, 0.7f, 0.02f), 0.008f, C(0.76f, 0.77f, 0.74f, 0.8f)); RBox(r, V(-0.16f, 0.5f, -0.288f), V(0.022f, 0.26f, 0.022f), 0.006f, Steel); Box(r, V(-0.72f, 0.72f, -0.2795f), V(0.13f, 0.045f, 0.003f), C(0.5f, 0.75f, 0.9f, 0.5f, 0, 1.1f));
        for (int i = 0; i < 8; i++) { var j = Sub(r, "", V(-0.8f + i * 0.215f, 0.9f, 0.03f)); Cyl(j, V(0, 0.085f, 0), 0.062f, 0.17f, Glass(0.17f), null, 30); Cyl(j, V(0, 0.07f, 0), 0.056f, 0.13f, new StandardMaterial3D { AlbedoColor = new Color(0.7f, 0.55f, 0.4f, 0.34f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha }, null, 28); Cyl(j, V(0, 0.18f, 0), 0.064f, 0.022f, i == 2 ? C(0.55f, 0.1f, 0.08f, 0.8f) : Steel, null, 30); Blob(j, V(0, 0.055f + 0.004f * (i % 3), 0), 0.03f, C(0.66f, 0.47f, 0.42f, 0.6f), V(1.1f, 0.85f, 1), 1650 + i, 0.22f, 12, 16); Box(j, V(0, 0.1f, -0.0635f), V(0.05f, 0.035f, 0.003f), Paper); Lines(j, V(-0.018f, 0.108f, -0.0655f), 0.036f, 2, 0.011f, Dark, i); }
    }
    static void MedCab(Node3D r) { RBox(r, V(0, 1.3f, -0.09f), V(0.6f, 0.75f, 0.18f), 0.01f, Enamel); Box(r, V(0, 1.3f, -0.183f), V(0.5f, 0.64f, 0.004f), Glass(0.2f)); RBox(r, V(0.22f, 1.3f, -0.193f), V(0.02f, 0.1f, 0.02f), 0.005f, Steel); RBox(r, V(-0.12f, 1.56f, -0.189f), V(0.09f, 0.026f, 0.006f), 0.002f, C(0.65f, 0.08f, 0.06f, 0.7f)); RBox(r, V(-0.12f, 1.56f, -0.1895f), V(0.026f, 0.09f, 0.0085f), 0.002f, C(0.65f, 0.08f, 0.06f, 0.7f)); RBox(r, V(0, 0.45f, -0.18f), V(0.6f, 0.9f, 0.36f), 0.01f, Metal(0.7f)); foreach (float y in new[] { 0.25f, 0.6f }) RBox(r, V(0, y, -0.364f), V(0.52f, 0.3f, 0.012f), 0.004f, Metal(0.85f)); }
    static void GloveBox(Node3D r) { RBox(r, V(0, 0, -0.012f), V(0.62f, 0.4f, 0.02f), 0.004f, Metal(0.8f)); foreach (var (x, c) in new[] { (-0.15f, C(0.35f, 0.5f, 0.62f, 0.9f)), (0.15f, C(0.62f, 0.66f, 0.66f, 0.9f)) }) { RBox(r, V(x, 0, -0.07f), V(0.25f, 0.28f, 0.095f), 0.006f, c); Cyl(r, V(x, 0.02f, -0.119f), 0.045f, 0.004f, Dark, V(90, 0, 0), 28); Blob(r, V(x, 0.01f, -0.125f), 0.032f, C(0.85f, 0.83f, 0.74f, 0.9f), V(1, 1.2f, 0.5f), 7, 0.35f, 10, 14); } }
    static void Dose(Node3D r) { Cyl(r, V(0, 0.014f, 0), 0.012f, 0.09f, Glass(0.3f), V(90, 0, 0), 22); Cyl(r, V(0, 0.014f, -0.006f), 0.01f, 0.06f, C(0.75f, 0.6f, 0.2f, 0.4f, 0, 0.2f), V(90, 0, 0), 20); Cyl(r, V(0, 0.014f, 0.066f), 0.004f, 0.05f, Enamel, V(90, 0, 0), 12); Cyl(r, V(0, 0.014f, 0.092f), 0.012f, 0.004f, Enamel, V(90, 0, 0), 20); RBox(r, V(0, 0.014f, 0.045f), V(0.042f, 0.007f, 0.006f), 0.002f, Enamel); Cyl(r, V(0, 0.014f, -0.052f), 0.006f, 0.014f, C(0.3f, 0.5f, 0.65f, 0.7f), V(90, 0, 0), 14); Rod(r, V(0, 0.014f, -0.058f), V(0, 0.014f, -0.095f), 0.0011f, Steel, 0.0004f); }

    // ---------------------------------------------------------------- 165

    static void Emitter(Node3D r) { RBox(r, V(0, 0.06f, 0), V(0.5f, 0.12f, 0.5f), 0.015f, Metal(0.5f)); Cyl(r, V(0, 0.75f, 0), 0.06f, 1.3f, Metal(0.7f), null, 24); RBox(r, V(0, 1.45f, 0.06f), V(0.34f, 0.36f, 0.3f), 0.02f, C(0.62f, 0.56f, 0.4f, 0.85f)); Cyl(r, V(0, 1.42f, -0.175f), 0.17f, 0.16f, Metal(0.8f), V(90, 0, 0), 32, 0.1f); Cyl(r, V(0, 1.42f, -0.258f), 0.13f, 0.012f, Dark, V(90, 0, 0), 32); for (int i = 0; i < 5; i++) RBox(r, V(0, 1.36f + i * 0.045f, 0.216f), V(0.26f, 0.014f, 0.016f), 0.003f, Dark); Cyl(r, V(0.1f, 1.65f, 0.06f), 0.026f, 0.045f, C(0.12f, 0.2f, 0.13f, 0.5f), null, 18); var o = Sub(r, "On", V(0.1f, 1.655f, 0.06f)); Cyl(o, default, 0.029f, 0.05f, C(0.25f, 1f, 0.4f, 0.4f, 0, 2.6f), null, 18); Tube(r, new[] { V(0, 1.3f, 0.2f), V(0.02f, 0.8f, 0.24f), V(0, 0.12f, 0.2f) }, _ => 0.016f, Dark, 18, 10); }
    static void SandSign(Node3D r) { var w = AnnexKit.Mat("wood.jpg", new Color(0.55f, 0.45f, 0.33f)); for (int i = 0; i < 3; i++) RBox(r, V(0.01f * (i % 2), -0.19f + i * 0.19f, -0.02f), V(1.44f - 0.05f * i, 0.183f, 0.03f), 0.005f, w); var l = new Label3D { Text = "Vorsicht vor dem\nkriechenden, hungrigen Sand", FontSize = 60, PixelSize = 0.0019f, Position = V(0, 0, -0.0385f), RotationDegrees = V(0, 180, 0), Modulate = new Color(0.12f, 0.08f, 0.05f), OutlineSize = 0, Shaded = true, DoubleSided = false }; r.AddChild(l); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Ball(r, V(s * 0.63f, t * 0.19f, -0.036f), 0.009f, Dark, V(1, 1, 0.5f)); }
    static void Gate(Node3D r) { foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.95f, 1.1f, -0.06f), V(0.14f, 2.2f, 0.12f), 0.01f, C(0.5f, 0.4f, 0.12f, 0.9f)); RBox(r, V(0, 2.24f, -0.06f), V(2.04f, 0.12f, 0.12f), 0.01f, C(0.5f, 0.4f, 0.12f, 0.9f)); for (int i = 0; i < 12; i++) RBox(r, V(0, 0.09f + i * 0.175f, -0.035f), V(1.74f, 0.165f, 0.05f), 0.012f, Metal(i % 2 == 0 ? 0.6f : 0.55f)); Blob(r, V(0.2f, 0.0f, -0.3f), 0.4f, Sand, V(1.6f, 0.16f, 0.6f), 9, 0.2f, 8, 20); }
    static void FlameRack(Node3D r) { RBox(r, V(0, 0.95f, -0.02f), V(1.5f, 1.8f, 0.03f), 0.006f, Metal(0.6f)); RBox(r, V(0, 0.9f, -0.3f), V(1.4f, 0.035f, 0.46f), 0.006f, Metal(0.85f)); foreach (int s in new[] { -1, 1 }) RBox(r, V(s * 0.66f, 0.45f, -0.48f), V(0.04f, 0.9f, 0.04f), 0.004f, Steel); foreach (float x in new[] { -0.4f, 0.0f, 0.4f }) { Cyl(r, V(x, 0.34f, -0.26f), 0.11f, 0.62f, C(0.4f, 0.1f, 0.07f, 0.8f), null, 28); Ball(r, V(x, 0.65f, -0.26f), 0.11f, C(0.4f, 0.1f, 0.07f, 0.8f), V(1, 0.5f, 1)); Cyl(r, V(x, 0.73f, -0.26f), 0.02f, 0.06f, Steel, null, 14); } RBox(r, V(0, 1.5f, -0.04f), V(0.6f, 0.26f, 0.014f), 0.002f, C(0.72f, 0.58f, 0.14f, 0.9f)); Lines(r, V(-0.24f, 1.57f, -0.052f), 0.48f, 4, 0.045f, Dark, 165, 0.012f); }
    static void Slag(Node3D r) { var g = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.42f, 0.24f, 0.82f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.22f }; Blob(r, V(0, 0.0f, 0), 0.42f, g, V(1.2f, 0.09f, 0.9f), 1651, 0.25f, 10, 26); Blob(r, V(0.2f, 0.01f, 0.13f), 0.16f, g, V(1, 0.28f, 1.1f), 1652, 0.3f, 10, 16); Blob(r, V(-0.24f, 0.01f, -0.1f), 0.12f, C(0.2f, 0.26f, 0.15f, 0.3f), V(1.1f, 0.3f, 0.8f), 1653, 0.3f, 10, 16); }
}
