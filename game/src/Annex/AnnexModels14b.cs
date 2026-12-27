using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;

namespace ScpcbD.Annex;

/// <summary>Models for the second round of the 101-200 batch, second half (119, 120, 121, 122, 124).</summary>
public static class AnnexModels14b
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "counter119": Counter(r); return true;
            case "microwave119": Microwave(r); return true;
            case "sprayer119": Sprayer(r); return true;
            case "wine119": Wine(r, false); return true;
            case "vintage119": Wine(r, true); return true;
            case "sandwich119": Sandwich(r, false); return true;
            case "rot119": Sandwich(r, true); return true;
            case "flat119": FlatBattery(r); return true;
            case "pool120": Pool(r); return true;
            case "scale120": Scale(r); return true;
            case "scalecolumn120": ScaleColumn(r); return true;
            case "chair121": Chair(r, C(0.42f, 0.27f, 0.15f, 0.9f)); return true;
            case "stool121": Stool(r); return true;
            case "books121": Books(r); return true;
            case "cradle121": Cradle(r); return true;
            case "egg121": Egg(r); return true;
            case "town121": Town(r); return true;
            case "wreckers121": Wreckers(r); return true;
            case "beast121": Beast(r); return true;
            case "heap121": Heap(r); return true;
            case "star122": Star(r); return true;
            case "angel122": Angel(r); return true;
            case "bed122": Bed(r); return true;
            case "nightstand122": Nightstand(r); return true;
            case "toyshelf122": ToyShelf(r); return true;
            case "rug122": Rug(r); return true;
            case "dresser122": Dresser(r); return true;
            case "drawings122": Drawings(r); return true;
            case "battbox122": BattBox(r); return true;
            case "pit124": Pit(r); return true;
            case "tarp124": Tarp(r); return true;
            case "tarpfold124": TarpFold(r); return true;
            case "hedgedolphin124": Hedge(r, true); return true;
            case "hedgeskull124": Hedge(r, false); return true;
            case "pottingbench124": PottingBench(r); return true;
            case "seeds124": Seeds(r, false); return true;
            case "seedsb124": Seeds(r, true); return true;
            case "tomato124": Tomato(r, V(0, 0.034f, 0), 0.036f); return true;
            case "melonslice124": MelonSlice(r); return true;
            case "candy124": Candy(r); return true;
            case "soilbag124": SoilBag(r); return true;
            case "tomatoplant124": TomatoPlant(r); return true;
            case "melon124": Melon(r); return true;
            case "sprout124": Sprout(r); return true;
            case "candyfigure124": CandyFigure(r); return true;
            case "fly124": Fly(r); return true;
        }
        if (AnnexModels15.Make(name, r)) return true; if (!AnnexModels16.Make(name, r)) return AnnexModels18.Make(name, r); AnnexModels17.Detail(name, r); return true;
    }

    // ------------------------------------------------------------------ SCP-119

    static void Counter(Node3D r)
    {
        var body = C(0.72f, 0.7f, 0.62f, 0.85f); var door = C(0.78f, 0.76f, 0.68f, 0.8f); Box(r, V(0, 0.05f, 0.03f), V(2.36f, 0.1f, 0.6f), Dark); Box(r, V(0, 0.49f, 0.01f), V(2.39f, 0.78f, 0.64f), body); RBox(r, V(0, 0.905f, -0.005f), V(2.4f, 0.05f, 0.7f), 0.01f, C(0.28f, 0.29f, 0.3f, 0.6f)); Box(r, V(0, 0.98f, 0.335f), V(2.4f, 0.1f, 0.02f), C(0.28f, 0.29f, 0.3f, 0.6f));
        for (int i = 0; i < 4; i++) { float x = -0.9f + i * 0.6f; Box(r, V(x, 0.4f, -0.319f), V(0.56f, 0.56f, 0.016f), door); Box(r, V(x, 0.78f, -0.319f), V(0.56f, 0.15f, 0.016f), door); Box(r, V(x, 0.78f, -0.336f), V(0.14f, 0.014f, 0.018f), Steel); Box(r, V(x + (i % 2 == 0 ? 0.22f : -0.22f), 0.58f, -0.336f), V(0.014f, 0.14f, 0.018f), Steel); }
    }

    /// <summary>A white kitchen microwave 0.52 m wide, front toward -z: Door hinged on +x (the viewer's left), Tray, Growth (what the
    /// dirty one grows), Glow (its lamp). Controls on -x.</summary>
    static void Microwave(Node3D r)
    {
        var wh = C(0.9f, 0.89f, 0.85f, 0.55f); var bk = C(0.05f, 0.05f, 0.055f, 0.3f); var inn = C(0.76f, 0.76f, 0.72f, 0.6f); const float W = 0.52f, H = 0.3f, D = 0.36f; float x0 = -0.12f, x1 = W / 2;    // the cavity's sides
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Cyl(r, V(a * 0.21f, 0.006f, b * 0.14f), 0.014f, 0.012f, Dark, null, 12);
        float cx = (x0 + x1) / 2, cw = x1 - x0; Box(r, V(cx, 0.021f, 0), V(cw, 0.018f, D), wh); Box(r, V(cx, H - 0.009f, 0), V(cw, 0.018f, D), wh); Box(r, V(x1 - 0.008f, H / 2 + 0.006f, 0), V(0.016f, H - 0.036f, D), wh); Box(r, V(cx - 0.004f, H / 2 + 0.006f, D / 2 - 0.01f), V(cw - 0.024f, H - 0.036f, 0.02f), wh); Box(r, V((x0 - W / 2) / 2, H / 2 + 0.006f, 0), V(x0 + W / 2, H - 0.012f, D), wh);
        // the cavity
        Box(r, V(cx, 0.0325f, -0.005f), V(cw - 0.03f, 0.004f, D - 0.04f), inn); Box(r, V(cx, H - 0.0205f, -0.005f), V(cw - 0.03f, 0.004f, D - 0.04f), inn); Box(r, V(cx, H / 2, D / 2 - 0.0225f), V(cw - 0.03f, H - 0.05f, 0.004f), inn); Box(r, V(x1 - 0.0185f, H / 2, -0.005f), V(0.004f, H - 0.05f, D - 0.04f), inn); Box(r, V(x0 + 0.003f, H / 2, -0.005f), V(0.005f, H - 0.05f, D - 0.04f), inn);
        var glow = Inst(new BoxMesh { Size = V(0.006f, 0.05f, 0.07f) }, C(1f, 0.85f, 0.5f, 0.4f, 0, 3f), r, V(x0 + 0.009f, 0.2f, 0.02f)); glow.Name = "Glow"; glow.AddChild(new OmniLight3D { Position = V(0.09f, -0.04f, 0), LightColor = new Color(1, 0.84f, 0.55f), OmniRange = 0.6f, LightEnergy = 0.7f });
        var tray = Sub(r, "Tray", V(cx, 0.04f, -0.01f)); Cyl(tray, V(0, 0, 0), 0.14f, 0.006f, Glass(0.45f, new Color(0.7f, 0.82f, 0.8f)), null, 32); Torus(tray, V(0, 0.004f, 0), 0.138f, 0.003f, C(0.7f, 0.8f, 0.78f, 0.3f)); Cyl(r, V(cx, 0.036f, -0.01f), 0.02f, 0.006f, inn, null, 14);
        // the growth: mould creeping over floor and back
        var gr = Sub(r, "Growth", V(cx, 0.036f, 0)); var rng = new Random(119); for (int i = 0; i < 34; i++) { float s = 0.012f + 0.022f * (float)rng.NextDouble(); bool back = i % 3 == 0; Blob(gr, back ? V(-0.15f + 0.3f * (float)rng.NextDouble(), 0.02f + 0.19f * (float)rng.NextDouble(), 0.148f) : V(-0.16f + 0.32f * (float)rng.NextDouble(), 0.004f, -0.14f + 0.29f * (float)rng.NextDouble()), s, i % 4 == 0 ? C(0.62f, 0.62f, 0.5f, 1) : i % 2 == 0 ? C(0.2f, 0.3f, 0.14f, 1) : C(0.12f, 0.17f, 0.12f, 1), back ? V(1, 1, 0.4f) : V(1, 0.5f, 1), i, 0.35f, 6, 8); }
        // the door: a frame round a smoked glass window (what's inside is seen through it), the mesh behind it, the handle at the free side
        var d = Sub(r, "Door", V(x1, H / 2 + 0.006f, -D / 2)); float dw = cw - 0.004f, dh = H - 0.012f, oc = -dw / 2 + 0.012f; const float OW = 0.276f, OH = 0.206f, DZ = -0.012f, DT = 0.021f;
        foreach (int s in new[] { -1, 1 }) Box(d, V(-dw / 2, s * (OH + (dh - OH) / 2) / 2, DZ), V(dw, (dh - OH) / 2, DT), wh);
        float lx = oc - OW / 2, rx = oc + OW / 2; Box(d, V((-dw + lx) / 2, 0, DZ), V(lx + dw, OH, DT), wh); Box(d, V(rx / 2, 0, DZ), V(-rx, OH, DT), wh);
        Box(d, V(oc, 0, DZ - 0.002f), V(OW, OH, 0.003f), Glass(0.3f, new Color(0.07f, 0.075f, 0.08f))); foreach (int s in new[] { -1, 1 }) { Box(d, V(oc, s * (OH / 2 - 0.004f), DZ - 0.006f), V(OW, 0.008f, 0.003f), bk); Box(d, V(oc + s * (OW / 2 - 0.004f), 0, DZ - 0.006f), V(0.008f, OH - 0.016f, 0.003f), bk); }
        for (int i = 0; i < 8; i++) Box(d, V(oc, -0.0805f + i * 0.023f, DZ + 0.004f), V(OW, 0.0012f, 0.0012f), C(0.16f, 0.16f, 0.16f, 0.8f));
        RBox(d, V(-dw + 0.024f, 0, -0.042f), V(0.016f, 0.2f, 0.016f), 0.006f, C(0.7f, 0.69f, 0.65f, 0.5f)); foreach (int s in new[] { -1, 1 }) Box(d, V(-dw + 0.024f, s * 0.085f, -0.0285f), V(0.012f, 0.014f, 0.012f), wh);
        // the controls: a display and two big keys (the module writes on them and presses them)
        float px = (x0 - W / 2) / 2; Box(r, V(px, 0.156f, -D / 2 - 0.0015f), V(0.128f, 0.262f, 0.005f), C(0.8f, 0.79f, 0.75f, 0.7f)); Box(r, V(px, 0.256f, -D / 2 - 0.007f), V(0.112f, 0.046f, 0.007f), bk);
        foreach (var (nm, y, m) in new[] { ("BtnPower", 0.185f, C(0.66f, 0.67f, 0.65f, 0.7f)), ("BtnStart", 0.105f, C(0.2f, 0.45f, 0.27f, 0.7f)) }) { Box(r, V(px, y, -D / 2 - 0.0045f), V(0.118f, 0.068f, 0.003f), C(0.3f, 0.3f, 0.3f, 0.8f)); var k = Sub(r, nm, V(px, y, -0.183f)); RBox(k, V(0, 0, 0), V(0.11f, 0.06f, 0.016f), 0.005f, m); }
        for (int i = 0; i < 3; i++) Box(r, V(px, 0.036f + i * 0.011f, -D / 2 - 0.0045f), V(0.09f, 0.004f, 0.002f), bk);
        for (int i = 0; i < 6; i++) Box(r, V(-W / 2 - 0.0008f, 0.2f + i * 0.012f, 0.05f), V(0.0015f, 0.004f, 0.1f), bk);
    }

    static void Sprayer(Node3D r)
    {
        var b = C(0.24f, 0.46f, 0.6f, 0.45f); Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.04f, 0.001f), new Vector2(0.044f, 0.02f), new Vector2(0.043f, 0.12f), new Vector2(0.03f, 0.155f), new Vector2(0.015f, 0.175f), new Vector2(0.015f, 0.195f), new Vector2(0.001f, 0.195f) }), b, r);
        var w = C(0.88f, 0.87f, 0.84f, 0.6f); Cyl(r, V(0, 0.2f, 0), 0.018f, 0.022f, w); RBox(r, V(0, 0.228f, -0.012f), V(0.026f, 0.034f, 0.085f), 0.008f, w); Cyl(r, V(0, 0.232f, -0.062f), 0.009f, 0.018f, C(0.7f, 0.12f, 0.08f, 0.6f), V(90, 0, 0), 14); Tube(r, new[] { V(0, 0.215f, -0.03f), V(0, 0.19f, -0.045f), V(0, 0.165f, -0.038f) }, _ => 0.005f, C(0.7f, 0.12f, 0.08f, 0.6f), 10, 8); Box(r, V(0, 0.075f, -0.0435f), V(0.05f, 0.07f, 0.002f), Paper); Box(r, V(0, 0.09f, -0.0452f), V(0.036f, 0.012f, 0.001f), C(0.7f, 0.12f, 0.08f));
    }

    static void Wine(Node3D r, bool old)
    {
        var g = old ? C(0.05f, 0.075f, 0.05f, 0.55f) : C(0.06f, 0.12f, 0.06f, 0.25f); Inst(Lathe(new[] { new Vector2(0.001f, 0.006f), new Vector2(0.034f, 0), new Vector2(0.038f, 0.008f), new Vector2(0.038f, 0.19f), new Vector2(0.03f, 0.22f), new Vector2(0.0155f, 0.245f), new Vector2(0.0145f, 0.295f), new Vector2(0.0165f, 0.297f), new Vector2(0.0165f, 0.31f), new Vector2(0.001f, 0.31f) }, 30), g, r);
        Cyl(r, V(0, 0.283f, 0), 0.0172f, 0.05f, old ? C(0.45f, 0.36f, 0.16f, 0.6f, 0.2f) : C(0.38f, 0.05f, 0.08f, 0.6f)); Cyl(r, V(0, 0.105f, 0), 0.0386f, 0.085f, old ? C(0.6f, 0.5f, 0.32f, 1) : C(0.87f, 0.84f, 0.74f, 0.95f), null, 30); Cyl(r, V(0, 0.128f, 0), 0.0389f, 0.012f, C(0.38f, 0.07f, 0.09f), null, 30); Cyl(r, V(0, 0.075f, 0), 0.0389f, 0.004f, C(0.5f, 0.4f, 0.16f), null, 30);
        if (!old) return; var dust = C(0.4f, 0.37f, 0.31f, 1); for (int i = 0; i < 14; i++) { float a = i * 2.4f; Blob(r, V(Mathf.Cos(a) * 0.034f, 0.155f + i * 0.004f, Mathf.Sin(a) * 0.034f), 0.008f, dust, V(1, 0.7f, 1), i, 0.3f, 5, 6); } for (int i = 0; i < 5; i++) Tube(r, new[] { V(0.015f, 0.29f - i * 0.004f, 0.005f), V(0.03f + i * 0.001f, 0.25f, 0.012f * i - 0.02f), V(0.037f, 0.2f, 0.014f * i - 0.025f) }, _ => 0.0006f, C(0.7f, 0.7f, 0.66f), 8, 4);
    }

    static void Sandwich(Node3D r, bool rot)
    {
        var br = rot ? C(0.3f, 0.3f, 0.2f, 1) : C(0.86f, 0.74f, 0.52f, 0.98f); var cr = rot ? C(0.17f, 0.13f, 0.08f, 1) : C(0.52f, 0.33f, 0.16f, 0.95f); var fill = new[] { rot ? C(0.13f, 0.19f, 0.09f, 1) : C(0.35f, 0.58f, 0.2f, 0.8f), rot ? C(0.2f, 0.15f, 0.08f, 1) : C(0.86f, 0.53f, 0.45f, 0.75f), rot ? C(0.32f, 0.29f, 0.12f, 1) : C(0.93f, 0.75f, 0.28f, 0.7f) };
        MeshInstance3D Tri(float y, float h, float s, Material m, float off = 0) { var p = new PrismMesh { Size = V(0.13f * s, 0.075f * s, h) }; return Inst(p, m, r, V(off, y, 0), V(-90, 0, 0)); }
        Box(r, V(0, 0.003f, 0.0f), V(0.17f, 0.005f, 0.12f), C(0.85f, 0.85f, 0.82f, 0.8f)); Tri(0.015f, 0.018f, 1f, cr); Tri(0.0155f, 0.0192f, 0.955f, br); Tri(0.029f, 0.006f, 1.04f, fill[0], 0.001f); Tri(0.0365f, 0.007f, 1.0f, fill[1], -0.001f); Tri(0.043f, 0.004f, 1.03f, fill[2]); Tri(0.055f, 0.018f, 1f, cr); Tri(0.0555f, 0.0192f, 0.955f, br);
        if (rot) for (int i = 0; i < 22; i++) { float a = i * 2.4f, d = 0.045f * Mathf.Sqrt(i / 22f); Blob(r, V(Mathf.Cos(a) * d, 0.065f, Mathf.Sin(a) * d * 0.6f + 0.01f), 0.006f + i % 4 * 0.0018f, i % 3 == 0 ? C(0.6f, 0.62f, 0.56f, 1) : C(0.3f, 0.4f, 0.3f, 1), V(1, 0.7f, 1), i, 0.4f, 5, 7); }
        else for (int i = 0; i < 5; i++) Ball(r, V(-0.045f + i * 0.0225f, 0.028f, 0.0385f), 0.0065f, fill[0], V(1.6f, 0.45f, 1));
    }

    static void FlatBattery(Node3D r) { RBox(r, V(0, 0.022f, 0), V(0.026f, 0.044f, 0.017f), 0.003f, C(0.3f, 0.27f, 0.2f, 0.9f)); Box(r, V(0, 0.03f, 0), V(0.0265f, 0.014f, 0.0175f), C(0.42f, 0.3f, 0.12f, 0.9f)); foreach (int s in new[] { -1, 1 }) { Cyl(r, V(s * 0.0065f, 0.046f, 0), 0.0038f, 0.005f, C(0.32f, 0.38f, 0.33f, 1), null, 12); Blob(r, V(s * 0.0075f, 0.0455f, 0.003f), 0.004f, C(0.45f, 0.66f, 0.6f, 1), null, s + 3, 0.5f, 5, 6); } }

    // ------------------------------------------------------------------ SCP-120

    /// <summary>A pink inflatable paddling pool: three rings, a printed band, a valve, water nearly to the top (inner radius 1.25).</summary>
    static void Pool(Node3D r)
    {
        var p = C(0.86f, 0.47f, 0.6f, 0.5f); var p2 = C(0.93f, 0.66f, 0.74f, 0.5f); var wh = C(0.93f, 0.92f, 0.9f, 0.7f); for (int i = 0; i < 3; i++) Inst(new TorusMesh { InnerRadius = 1.22f, OuterRadius = 1.42f, Rings = 72, RingSegments = 16 }, i == 1 ? p2 : p, r, V(0, 0.062f + i * 0.09f, 0));
        for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 24; Ball(r, V(Mathf.Cos(a) * 1.412f, 0.152f, Mathf.Sin(a) * 1.412f), 0.022f, i % 2 == 0 ? wh : C(0.4f, 0.65f, 0.78f, 0.7f), V(1, 1, 1)); } for (int i = 0; i < 48; i++) { float a = i * Mathf.Tau / 48; Box(r, V(Mathf.Cos(a) * 1.322f, 0.3335f, Mathf.Sin(a) * 1.322f), V(0.13f, 0.003f, 0.006f), C(0.76f, 0.38f, 0.5f), V(0, -Mathf.RadToDeg(a), 0)); }
        Cyl(r, V(0, 0.012f, 0), 1.3f, 0.02f, C(0.62f, 0.78f, 0.86f, 0.7f), null, 60); for (int i = 0; i < 9; i++) { float a = i * 0.7f; var c = V(Mathf.Cos(a) * (0.4f + i % 3 * 0.28f), 0.0235f, Mathf.Sin(a) * (0.4f + i % 3 * 0.28f)); for (int k = 0; k < 5; k++) { float b = k * Mathf.Tau / 5; Cyl(r, c + V(Mathf.Cos(b) * 0.05f, k * 0.0004f, Mathf.Sin(b) * 0.05f), 0.036f, 0.002f, k % 2 == 0 ? p2 : wh, null, 14); } }
        Cyl(r, V(1.4f, 0.25f, 0.2f), 0.014f, 0.035f, wh, V(0, 0, 70), 12); var w = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.55f, 0.66f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f, NormalEnabled = true, NormalTexture = new NoiseTexture2D { AsNormalMap = true, Seamless = true, BumpStrength = 3, Width = 256, Height = 256, Noise = new FastNoiseLite { Frequency = 0.02f } } };
        var wm = Cyl(r, V(0, 0.22f, 0), 1.245f, 0.004f, w, null, 60); wm.Name = "Water";
    }

    static void Scale(Node3D r) { Box(r, V(0, 0.02f, 0), V(1.3f, 0.04f, 1.3f), C(0.4f, 0.42f, 0.44f, 0.75f, 0.1f)); for (int x = 0; x < 9; x++) for (int z = 0; z < 9; z++) Box(r, V(-0.52f + x * 0.13f, 0.0425f, -0.52f + z * 0.13f), V(0.06f, 0.005f, 0.014f), Steel, V(0, (x + z) % 2 == 0 ? 45 : -45, 0)); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.63f, 0.0425f, 0), V(0.04f, 0.006f, 1.3f), C(0.8f, 0.63f, 0.1f)); Box(r, V(0, 0.0425f, s * 0.63f), V(1.22f, 0.006f, 0.04f), C(0.8f, 0.63f, 0.1f)); } }

    static void ScaleColumn(Node3D r)
    {
        Box(r, V(0, 0.02f, 0), V(0.32f, 0.04f, 0.32f), Dark); Box(r, V(0, 0.55f, 0), V(0.1f, 1.06f, 0.08f), Steel); RBox(r, V(0, 1.27f, 0.015f), V(0.5f, 0.42f, 0.11f), 0.02f, C(0.33f, 0.36f, 0.38f, 0.75f)); Box(r, V(0, 1.24f, -0.0425f), V(0.42f, 0.14f, 0.005f), C(0.03f, 0.04f, 0.04f, 0.5f));
        foreach (var (n, x, c) in new[] { ("LampG", 0.1f, new Color(0.15f, 0.9f, 0.3f)), ("LampR", -0.1f, new Color(0.95f, 0.12f, 0.08f)) }) { Cyl(r, V(x, 1.4f, -0.044f), 0.034f, 0.01f, Dark, V(90, 0, 0), 22); Cyl(r, V(x, 1.4f, -0.05f), 0.027f, 0.012f, Solid(c.Darkened(0.75f), 0.5f), V(90, 0, 0), 22); var l = Cyl(r, V(x, 1.4f, -0.055f), 0.0275f, 0.012f, Solid(c, 0.4f, 0, 2f), V(90, 0, 0), 22); l.Name = n; }
    }

    // ------------------------------------------------------------------ SCP-121

    static void Chair(Node3D r, Material w)
    {
        foreach (int a in new[] { -1, 1 }) { Rod(r, V(a * 0.19f, 0, -0.18f), V(a * 0.175f, 0.44f, -0.17f), 0.017f, w, 0.021f); Tube(r, new[] { V(a * 0.19f, 0, 0.2f), V(a * 0.18f, 0.44f, 0.18f), V(a * 0.175f, 0.95f, 0.25f) }, _ => 0.019f, w, 14, 10); Rod(r, V(a * 0.185f, 0.2f, -0.17f), V(a * 0.185f, 0.2f, 0.19f), 0.011f, w); }
        RBox(r, V(0, 0.455f, 0), V(0.43f, 0.035f, 0.42f), 0.012f, w); Rod(r, V(-0.18f, 0.2f, 0), V(0.18f, 0.2f, 0), 0.011f, w); RBox(r, V(0, 0.92f, 0.246f), V(0.4f, 0.09f, 0.025f), 0.01f, w, V(-8, 0, 0)); for (int i = -2; i <= 2; i++) Rod(r, V(i * 0.06f, 0.47f, 0.18f), V(i * 0.063f, 0.9f, 0.24f), 0.008f, w);
    }

    static void Stool(Node3D r) { var w = C(0.6f, 0.44f, 0.25f, 0.9f); Cyl(r, V(0, 0.46f, 0), 0.17f, 0.035f, w, null, 28); for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2 + 0.78f; Rod(r, V(Mathf.Cos(a) * 0.17f, 0, Mathf.Sin(a) * 0.17f), V(Mathf.Cos(a) * 0.11f, 0.45f, Mathf.Sin(a) * 0.11f), 0.016f, w); } Torus(r, V(0, 0.18f, 0), 0.145f, 0.009f, w); }

    static void Books(Node3D r) { for (int i = 0; i < 7; i++) { float y = i * 0.036f, w = 0.2f - i % 3 * 0.02f; Box(r, V(0, y + 0.018f, 0), V(w, 0.021f, 0.27f - i % 2 * 0.03f), Paper, V(0, i * 23 % 30 - 14, 0)); foreach (int s in new[] { 0, 1 }) Box(r, V(0, y + 0.0025f + s * 0.0305f, 0), V(w + 0.01f, 0.004f, 0.28f - i % 2 * 0.03f), Solid(Color.FromHsv(i * 0.37f % 1, 0.5f, 0.35f), 0.9f), V(0, i * 23 % 30 - 14, 0)); } }

    static void Cradle(Node3D r)
    {
        var con = AnnexKit.Mat("concretefloor.jpg"); foreach (int s in new[] { -1, 1 }) { Box(r, V(0, 0.2f, s * 0.62f), V(1.7f, 0.4f, 0.26f), con); Box(r, V(s * 0.72f, 0.2f, 0), V(0.26f, 0.4f, 0.98f), con); foreach (int q in new[] { -1, 1 }) { var n = Sub(r, "Arm", V(s * 0.7f, 0.4f, q * 0.6f)); Rod(n, V(0, 0, 0), V(-s * 0.02f, 0.5f, -q * 0.02f), 0.045f, Steel); RBox(n, V(-s * 0.07f, 0.52f, -q * 0.07f), V(0.17f, 0.24f, 0.17f), 0.04f, Dark, V(0, 45, 0)); } }
        for (int i = 0; i < 4; i++) { float a = i * Mathf.Pi / 2; Box(r, V(Mathf.Cos(a) * 1.7f, 0.012f, Mathf.Sin(a) * 1.7f), V(0.02f, 0.02f, 3.4f), C(0.8f, 0.63f, 0.1f, 0.95f), V(0, -Mathf.RadToDeg(a), 0)); }
    }

    /// <summary>One bit of furniture, about 0.5 m, for the egg, the beast and the heap.</summary>
    // the furniture's stuff: CB's wood in three stains, painted board, worn cloth
    static StandardMaterial3D Oak => AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.42f, 0.27f)); static StandardMaterial3D Pine => AnnexKit.Mat("wood.jpg", new Color(0.95f, 0.72f, 0.46f)); static StandardMaterial3D Walnut => AnnexKit.Mat("wood.jpg", new Color(0.4f, 0.26f, 0.18f));
    static StandardMaterial3D SofaBlue => C(0.27f, 0.37f, 0.42f, 0.98f); static StandardMaterial3D SofaRed => C(0.44f, 0.16f, 0.13f, 0.98f); static StandardMaterial3D OldBrass => C(0.6f, 0.46f, 0.2f, 0.5f, 0.3f); static StandardMaterial3D Stuffing => C(0.8f, 0.76f, 0.64f, 1f);
    const int Pieces = 16;
    /// <summary>One of SCP-121's pieces of furniture: built once each, copied after that (the statue alone has 96; load time).</summary>
    static void Piece(Node3D n, int k)
    {
        if (!PieceProtos.TryGetValue(k, out var proto)) { PieceProtos[k] = proto = new Node3D(); PieceNew(proto, k); }
        foreach (var c in proto.GetChildren()) n.AddChild(c.Duplicate());
    }
    static readonly System.Collections.Generic.Dictionary<int, Node3D> PieceProtos = new();
    static void PieceNew(Node3D n, int k)
    {
        var w1 = Oak; var w2 = Pine; var w3 = Walnut; var paint = C(0.76f, 0.75f, 0.69f, 0.85f); var blue = SofaBlue; var red = SofaRed; var brass = OldBrass;
        switch (k % Pieces)
        {
            case 0: RBox(n, V(0, 0, 0), V(0.52f, 0.17f, 0.024f), 0.006f, w1); RBox(n, V(0, 0, -0.012f), V(0.46f, 0.12f, 0.014f), 0.004f, w2); foreach (int s in new[] { -1, 1 }) { Cyl(n, V(s * 0.12f, 0, -0.022f), 0.02f, 0.004f, brass, V(90, 0, 0), 16); Ball(n, V(s * 0.12f, 0, -0.03f), 0.014f, brass); } break;           // a drawer front
            case 1: Tube(n, new[] { V(0, -0.24f, 0), V(0.02f, -0.1f, 0), V(-0.015f, 0.06f, 0), V(0.01f, 0.24f, 0) }, t => 0.018f + 0.02f * t + 0.006f * Mathf.Sin(t * 30), w3, 24, 12); break;                         // a turned leg
            case 2: RBox(n, V(0, 0, 0), V(0.46f, 0.15f, 0.2f), 0.06f, blue); Box(n, V(0, -0.085f, 0), V(0.42f, 0.03f, 0.17f), w3); Tube(n, new[] { V(-0.21f, 0.045f, -0.093f), V(0, 0.052f, -0.098f), V(0.21f, 0.045f, -0.093f) }, _ => 0.005f, C(0.19f, 0.27f, 0.31f, 1), 12, 6); break;      // a sofa arm with its piping
            case 3: Box(n, V(0, 0, 0), V(0.44f, 0.028f, 0.36f), w2); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.17f, -0.09f, 0.12f), V(0.035f, 0.17f, 0.035f), w2); Box(n, V(0, -0.045f, 0.12f), V(0.3f, 0.06f, 0.018f), w1); break;                                             // half a table
            case 4: for (int i = -2; i <= 2; i++) Rod(n, V(i * 0.07f, -0.2f, 0), V(i * 0.072f, 0.2f, 0.01f), 0.009f, w1); RBox(n, V(0, 0.21f, 0.01f), V(0.36f, 0.07f, 0.024f), 0.008f, w1); break;                               // a chair back
            case 5: Box(n, V(0, 0, 0), V(0.34f, 0.5f, 0.022f), paint); foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.115f, 0, -0.014f), V(0.012f, 0.4f, 0.008f), paint); Box(n, V(0, s * 0.194f, -0.014f), V(0.218f, 0.012f, 0.008f), paint); } Ball(n, V(0.145f, 0, -0.026f), 0.015f, brass); break;                     // a cupboard door
            case 6: RBox(n, V(0, 0, 0), V(0.4f, 0.12f, 0.36f), 0.05f, red); Ball(n, V(0, 0.056f, 0), 0.014f, brass, V(1, 0.5f, 1)); Blob(n, V(0.17f, 0.01f, -0.15f), 0.045f, Stuffing, null, 4, 0.35f, 6, 8); break;                                                                             // a burst cushion
            case 7: Cyl(n, V(0, -0.05f, 0), 0.012f, 0.4f, brass, null, 12); Cyl(n, V(0, 0.18f, 0), 0.13f, 0.17f, C(0.8f, 0.72f, 0.55f, 0.95f), null, 22, 0.08f); Torus(n, V(0, 0.095f, 0), 0.128f, 0.004f, brass); break;                                                       // a lamp
            case 8: BookRowish(n); break;                                                                                                                                                                       // a row of books
            case 9: Box(n, V(0, 0, 0), V(0.5f, 0.07f, 0.05f), w3); Box(n, V(0.2f, 0.09f, 0), V(0.05f, 0.24f, 0.04f), w3); Box(n, V(-0.1f, 0.05f, 0), V(0.32f, 0.03f, 0.04f), w1, V(0, 0, 14)); break;                                      // framing
            case 10: { foreach (int s in new[] { -1, 1 }) { Box(n, V(s * 0.17f, 0, 0), V(0.03f, 0.3f, 0.026f), brass); Box(n, V(0, s * 0.135f, 0), V(0.31f, 0.03f, 0.026f), brass); } Box(n, V(0, 0, 0.004f), V(0.31f, 0.24f, 0.006f), C(0.35f, 0.42f, 0.33f, 0.95f)); Box(n, V(0, -0.06f, -0.0005f), V(0.31f, 0.12f, 0.004f), C(0.42f, 0.36f, 0.22f, 0.95f)); break; }      // somebody's landscape
            case 11: Cyl(n, V(0, 0, 0), 0.15f, 0.04f, w3, V(90, 0, 0), 36); Cyl(n, V(0, 0, -0.022f), 0.125f, 0.004f, C(0.86f, 0.84f, 0.76f, 0.8f), V(90, 0, 0), 36); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Box(n, V(Mathf.Sin(a) * 0.106f, Mathf.Cos(a) * 0.106f, -0.0248f), V(0.006f, 0.02f, 0.002f), Dark, V(0, 0, -Mathf.RadToDeg(a))); } Box(n, V(0.02f, 0.025f, -0.0262f), V(0.008f, 0.07f, 0.002f), Dark, V(0, 0, -38)); Box(n, V(-0.03f, 0.01f, -0.0282f), V(0.006f, 0.095f, 0.0015f), Dark, V(0, 0, 72)); break;      // a wall clock, stopped
            case 12: Cyl(n, V(0, 0, 0), 0.075f, 0.52f, C(0.45f, 0.2f, 0.17f, 1), V(0, 0, 90), 22); foreach (float x in new[] { -0.2f, -0.07f, 0.07f, 0.2f }) Cyl(n, V(x, 0, 0), 0.0765f, 0.03f, C(0.72f, 0.62f, 0.42f, 1), V(0, 0, 90), 22); break;        // a rolled rug
            case 13: Box(n, V(0, 0, 0.03f), V(0.5f, 0.04f, 0.17f), w3); for (int i = 0; i < 14; i++) Box(n, V(-0.217f + i * 0.0334f, 0.027f, 0.02f), V(0.0312f, 0.016f, 0.14f), C(0.86f, 0.84f, 0.76f, 0.5f)); for (int i = 0; i < 13; i++) if (i % 7 is not (2 or 6)) Box(n, V(-0.2f + i * 0.0334f, 0.041f, 0.045f), V(0.017f, 0.016f, 0.085f), Dark); break;      // two octaves of a piano
            case 14: for (int i = 0; i < 5; i++) RBox(n, V(-0.18f + i * 0.09f, 0, 0), V(0.078f, 0.44f, 0.07f), 0.03f, paint); foreach (int s in new[] { -1, 1 }) Cyl(n, V(0, s * 0.17f, 0), 0.016f, 0.44f, paint, V(0, 0, 90), 12); break;                    // a radiator
            default: RBox(n, V(0, 0, 0), V(0.5f, 0.32f, 0.09f), 0.035f, C(0.82f, 0.8f, 0.72f, 1)); for (int i = 0; i < 6; i++) Box(n, V(-0.2f + i * 0.08f, 0, -0.0452f), V(0.014f, 0.29f, 0.002f), C(0.45f, 0.52f, 0.62f, 1)); Blob(n, V(0.2f, -0.13f, -0.03f), 0.05f, Stuffing, null, 8, 0.35f, 6, 8); break;           // a striped mattress end
        }
    }
    static void BookRowish(Node3D n) { for (int i = 0; i < 8; i++) { float h = 0.19f + i * 37 % 7 * 0.01f; Box(n, V(-0.14f + i * 0.04f, h / 2 - 0.1f, 0), V(0.036f, h, 0.15f), Solid(Color.FromHsv(i * 0.29f % 1, 0.45f, 0.32f), 0.92f)); } }

    static void Egg(Node3D r)
    {
        // a dark core so nothing shows through, then the furniture packed over it like scales
        BallHi(r, V(0, 0.98f, 0), 0.5f, C(0.1f, 0.07f, 0.05f, 1), V(1.0f, 1.8f, 1.0f)); var rng = new Random(121); float G(float a) => ((float)rng.NextDouble() - 0.5f) * a;
        const int N = 96; for (int i = 0; i < N; i++)
        {
            float t = (i + 0.5f) / N, y = 1 - 2 * t, s = Mathf.Sqrt(1 - y * y), a = i * 2.39996f; var d = V(Mathf.Cos(a) * s, y, Mathf.Sin(a) * s); var at = V(d.X * 0.53f, 0.98f + d.Y * 0.95f, d.Z * 0.53f); var nrm = V(d.X / 0.53f, d.Y / 0.95f, d.Z / 0.53f).Normalized();
            var n = Sub(r, "E" + i, at); n.Basis = Basis.LookingAt(nrm, Mathf.Abs(nrm.Y) > 0.95f ? Vector3.Right : Vector3.Up) * new Basis(Vector3.Back, G(3.1f)) * new Basis(Vector3.Right, G(0.35f)); n.Scale = Vector3.One * (0.7f + 0.22f * (float)rng.NextDouble()); Piece(n, rng.Next(Pieces));
        }
    }

    static void Town(Node3D r)
    {
        Box(r, V(0, 0.4f, 0), V(1.9f, 0.8f, 1.5f), C(0.3f, 0.32f, 0.33f, 0.8f)); Box(r, V(0, 0.82f, 0), V(1.96f, 0.05f, 1.56f), Wood); Box(r, V(0, 0.852f, 0), V(1.84f, 0.014f, 1.44f), C(0.34f, 0.38f, 0.25f, 1));
        var road = C(0.24f, 0.24f, 0.25f, 1); foreach (float z in new[] { -0.36f, 0.12f }) Box(r, V(0, 0.8605f, z), V(1.8f, 0.004f, 0.07f), road); foreach (float x in new[] { -0.45f, 0.35f }) Box(r, V(x, 0.866f, 0), V(0.07f, 0.004f, 1.4f), road);
        var wall = new[] { C(0.8f, 0.77f, 0.68f), C(0.62f, 0.5f, 0.42f), C(0.6f, 0.66f, 0.68f) }; var roof = new[] { C(0.36f, 0.16f, 0.12f), C(0.2f, 0.21f, 0.23f) };
        void House(Node3D p, Vector3 at, int k, float yaw) { var h = Sub(p, "H", at); h.RotationDegrees = V(0, yaw, 0); Box(h, V(0, 0.03f, 0), V(0.09f, 0.06f, 0.07f), wall[k % 3]); Inst(new PrismMesh { Size = V(0.08f, 0.035f, 0.1f) }, roof[k % 2], h, V(0, 0.0775f, 0), V(0, 90, 0)); Box(h, V(0.025f, 0.09f, 0.012f), V(0.012f, 0.03f, 0.012f), roof[0]); Box(h, V(0, 0.016f, -0.0356f), V(0.013f, 0.028f, 0.002f), Dark); foreach (int s in new[] { -1, 1 }) Box(h, V(s * 0.027f, 0.034f, -0.0356f), V(0.015f, 0.014f, 0.002f), C(0.85f, 0.78f, 0.45f, 0.6f, 0, 0.3f)); }
        int n = 0; for (int x = 0; x < 11; x++) for (int z = 0; z < 6; z++) { float px = -0.82f + x * 0.164f, pz = -0.6f + z * 0.24f; if (Mathf.Abs(px + 0.45f) < 0.085f || Mathf.Abs(px - 0.35f) < 0.085f || Mathf.Abs(pz + 0.36f) < 0.07f || Mathf.Abs(pz - 0.12f) < 0.07f || (x == 7 && z == 3)) continue; n++; House(r, V(px, 0.859f, pz), n, n * 90 % 180); if (n % 3 == 0) { Cyl(r, V(px + 0.07f, 0.87f, pz + 0.05f), 0.004f, 0.03f, Wood, null, 6); Ball(r, V(px + 0.07f, 0.9f, pz + 0.05f), 0.021f, C(0.2f, 0.32f, 0.16f, 1)); } }
        // the one in the air, on a wire; its empty foundation; the site's wall round it all
        var up = V(0.328f + 0.13f, 1.28f, 0.12f - 0.02f); House(r, up, 4, 20); Cyl(r, V(up.X, 1.07f, up.Z), 0.0016f, 0.42f, Steel, null, 6); Box(r, V(up.X, 0.866f, up.Z), V(0.1f, 0.008f, 0.08f), road); for (int i = 0; i < 9; i++) Blob(r, up + V(Mathf.Cos(i * 2.4f) * 0.035f, -0.012f - i % 3 * 0.01f, Mathf.Sin(i * 2.4f) * 0.028f), 0.009f, C(0.3f, 0.23f, 0.16f, 1), null, i, 0.4f, 5, 6);
        foreach (int s in new[] { -1, 1 }) { Box(r, V(0, 0.885f, s * 0.7f), V(1.82f, 0.05f, 0.012f), C(0.55f, 0.55f, 0.53f)); Box(r, V(s * 0.905f, 0.885f, 0), V(0.012f, 0.05f, 1.4f), C(0.55f, 0.55f, 0.53f)); foreach (int q in new[] { -1, 1 }) Box(r, V(s * 0.9f, 0.905f, q * 0.695f), V(0.045f, 0.09f, 0.045f), C(0.45f, 0.46f, 0.46f)); }
    }

    /// <summary>Iota-71's rack: sledgehammers, crowbars, hard hats, ropes.</summary>
    static void Wreckers(Node3D r)
    {
        var y = C(0.8f, 0.6f, 0.08f, 0.65f); Box(r, V(0, 0.9f, 0.2f), V(1.5f, 1.8f, 0.03f), C(0.32f, 0.34f, 0.35f, 0.8f)); Box(r, V(0, 0.08f, 0), V(1.5f, 0.05f, 0.42f), Steel); Box(r, V(0, 1.02f, 0.1f), V(1.5f, 0.05f, 0.05f), Steel);
        for (int i = 0; i < 3; i++) { float x = -0.6f + i * 0.17f; Rod(r, V(x, 0.14f, -0.06f), V(x, 1.02f, 0.07f), 0.016f, Wood); RBox(r, V(x, 0.15f, -0.06f), V(0.075f, 0.075f, 0.19f), 0.01f, Dark, V(0, 0, 0)); }
        for (int i = 0; i < 2; i++) { float x = 0.0f + i * 0.12f; Tube(r, new[] { V(x, 0.11f, -0.05f), V(x, 0.9f, 0.06f), V(x, 1.05f, 0.04f), V(x, 1.08f, -0.02f) }, _ => 0.012f, C(0.5f, 0.1f, 0.07f, 0.6f), 16, 8); }
        for (int i = 0; i < 3; i++) { var at = V(-0.5f + i * 0.5f, 1.45f, 0.08f); Ball(r, at, 0.13f, y, V(0.95f, 0.8f, 1.1f)); Cyl(r, at + V(0, -0.055f, -0.02f), 0.152f, 0.012f, y, null, 28); Box(r, at + V(0, 0.09f, 0), V(0.025f, 0.03f, 0.24f), y); Box(r, at + V(0, 0.0f, -0.142f), V(0.05f, 0.04f, 0.006f), Dark); } Box(r, V(0, 1.36f, 0.09f), V(1.45f, 0.025f, 0.22f), Steel);
        for (int k = 0; k < 4; k++) Torus(r, V(0.48f, 0.66f, 0.12f - k * 0.028f), 0.17f - k * 0.008f, 0.014f, C(0.72f, 0.64f, 0.45f, 1), V(90, 0, 0)); Box(r, V(0.48f, 0.83f, 0.12f), V(0.03f, 0.03f, 0.16f), Steel);
    }

    /// <summary>What gets up: a four-legged animal of furniture 2.4 m tall at full size, facing -z. Children Head, LegFL/FR/BL/BR (hinged at
    /// the top) and Bit0.. shown as it eats.</summary>
    static void Beast(Node3D r)
    {
        var w1 = Oak; var w2 = Pine; var w3 = Walnut; var blue = SofaBlue; var red = SofaRed; var brass = OldBrass; var rope = C(0.62f, 0.52f, 0.34f, 1); var ember = C(1f, 0.62f, 0.25f, 0.6f, 0, 1.6f); var pit = C(0.07f, 0.05f, 0.04f, 1);
        // the barrel of the body: a dark core with a rib cage of chair spindles round it, showing between the boards
        var b = Sub(r, "Body", V(0, 1.25f, 0)); BallHi(b, V(0, 0.02f, 0.05f), 0.38f, pit, V(0.95f, 0.92f, 1.9f));
        void P(Vector3 at, Vector3 rot, float s, int k) { var n = Sub(b, "P", at); n.RotationDegrees = rot; n.Scale = Vector3.One * s; Piece(n, k); }
        for (int i = 0; i < 9; i++) { float z = -0.5f + i * 0.14f, q = Mathf.Sqrt(Mathf.Max(0.1f, 1 - Mathf.Pow((z - 0.05f) / 0.8f, 2))); foreach (int s in new[] { -1, 1 }) Tube(b, new[] { V(s * 0.06f, 0.4f * q, z), V(s * 0.3f * q, 0.33f * q, z - 0.02f), V(s * 0.415f * q, 0.05f, z - 0.01f), V(s * 0.34f * q, -0.24f * q, z + 0.02f), V(s * 0.08f, -0.385f * q, z + 0.03f) }, t => 0.017f + 0.005f * Mathf.Sin(t * 26), i % 3 == 0 ? w2 : w1, 26, 10); }
        // the spine: banister newels, knob after knob, from the neck to the rump
        for (int i = 0; i < 11; i++) { float z = -0.62f + i * 0.135f, y = 0.47f - 0.14f * Mathf.Pow((z - 0.0f) / 0.75f, 2) + (z < -0.3f ? 0.07f : 0); Cyl(b, V(0, y - 0.02f, z), 0.032f, 0.09f, w3, null, 16, 0.02f); Ball(b, V(0, y + 0.048f, z), 0.03f, i % 4 == 1 ? brass : w3); }
        // the shoulders: two halves of a sofa, humped higher than the rump, piped, buttoned, one split and spilling
        foreach (int s in new[] { -1, 1 })
        {
            RBox(b, V(s * 0.24f, 0.3f, -0.4f), V(0.36f, 0.32f, 0.5f), 0.12f, blue, V(6, s * 7, s * -24)); RBox(b, V(s * 0.38f, 0.06f, -0.46f), V(0.19f, 0.42f, 0.4f), 0.085f, blue, V(4, s * 5, s * -7));
            for (int i = 0; i < 3; i++) Ball(b, V(s * (0.3f - 0.0f * i), 0.452f - 0.012f * i, -0.55f + i * 0.15f), 0.014f, C(0.19f, 0.27f, 0.31f, 1), V(1, 0.6f, 1));
            Tube(b, new[] { V(s * 0.1f, 0.43f, -0.63f), V(s * 0.33f, 0.36f, -0.655f), V(s * 0.475f, 0.14f, -0.655f), V(s * 0.475f, -0.11f, -0.64f) }, _ => 0.009f, C(0.19f, 0.27f, 0.31f, 1), 24, 8);
        }
        for (int i = 0; i < 5; i++) Blob(b, V(-0.35f + i * 0.02f, 0.33f - i * 0.05f, -0.17f + (i % 2) * 0.03f), 0.05f, Stuffing, null, i + 3, 0.4f, 6, 8);
        // the flanks: a chest of drawers down each side, the fronts overlapping like plates, one drawer hanging out with the washing in it
        foreach (int s in new[] { -1, 1 })
        {
            P(V(s * 0.445f, 0.13f, 0.02f), V(0, s * -90, s * 6), 1.0f, 0); P(V(s * 0.455f, -0.05f, 0.04f), V(0, s * -90, s * -3), 1.05f, 0); P(V(s * 0.41f, -0.22f, 0.03f), V(s * 0, s * -90, s * -18), 1.0f, 0);
            P(V(s * 0.4f, 0.07f, 0.52f), V(0, s * -96, s * 5), 0.95f, s > 0 ? 5 : 10); P(V(s * 0.3f, 0.36f, 0.12f), V(-58, s * -90, 0), 0.95f, s > 0 ? 11 : 4);
            RBox(b, V(s * 0.27f, 0.25f, 0.55f), V(0.33f, 0.26f, 0.42f), 0.11f, red, V(-8, s * -6, s * -20));       // the haunches: an armchair's cushions
        }
        var od = Sub(b, "Hanging", V(0.5f, -0.05f, 0.04f)); od.RotationDegrees = V(0, -90, -3); foreach (int s in new[] { -1, 1 }) Box(od, V(s * 0.24f, -0.02f, 0.06f), V(0.012f, 0.11f, 0.2f), w2); Tube(od, new[] { V(-0.1f, 0.05f, 0.03f), V(-0.06f, 0.09f, -0.03f), V(-0.02f, -0.06f, -0.055f), V(0.0f, -0.2f, -0.04f) }, t => 0.045f - 0.015f * t, C(0.72f, 0.72f, 0.68f, 1), 14, 10);
        // the back: table leaves lying over one another from the shoulders to the rump
        for (int i = 0; i < 4; i++) { var lf = Sub(b, "Leaf" + i, V(0, 0.43f - i * 0.035f, -0.12f + i * 0.22f)); lf.RotationDegrees = V(-9 - i * 3, i * 5 - 7, i % 2 * 5 - 2); foreach (int s in new[] { -1, 1 }) RBox(lf, V(s * 0.16f, -0.02f, 0), V(0.31f, 0.026f, 0.29f), 0.01f, i % 2 == 0 ? w1 : w3, V(0, 0, s * -20)); }
        // the belly: a rug slung under it, and the ropes that hold it all together
        Tube(b, new[] { V(0, -0.36f, -0.5f), V(0, -0.43f, -0.1f), V(0, -0.42f, 0.35f), V(0, -0.33f, 0.68f) }, t => 0.17f - 0.08f * Mathf.Abs(t - 0.45f), C(0.45f, 0.2f, 0.17f, 1), 24, 18, true); for (int i = 0; i < 12; i++) Rod(b, V(-0.14f + i * 0.025f, -0.37f, -0.53f), V(-0.145f + i * 0.026f, -0.46f - (i % 3) * 0.012f, -0.55f), 0.004f, C(0.75f, 0.66f, 0.46f, 1));
        foreach (float z in new[] { -0.2f, 0.32f }) Torus(b, V(0, 0.0f, z), 0.475f, 0.013f, rope, V(90, 0, 0)).Scale = V(1.02f, 1, 0.98f);
        P(V(0, -0.02f, 0.84f), V(0, 180, 3), 1.05f, 14); P(V(0.0f, 0.0f, -0.74f), V(0, 0, 0), 1.0f, 15);
        // the tail: a lamp's flex, plaited thick at the root, with its plug
        Tube(b, new[] { V(0, 0.2f, 0.82f), V(0.05f, 0.18f, 1.06f), V(-0.06f, -0.12f, 1.26f), V(0.03f, -0.42f, 1.22f), V(0.1f, -0.55f, 1.32f) }, t => 0.036f - 0.026f * t + 0.004f * Mathf.Sin(t * 60), w3, 40, 10); RBox(b, V(0.11f, -0.565f, 1.345f), V(0.05f, 0.04f, 0.05f), 0.012f, Dark, V(-30, 30, 0)); foreach (int s in new[] { -1, 1 }) Rod(b, V(0.12f + s * 0.01f, -0.58f, 1.365f), V(0.133f + s * 0.01f, -0.595f, 1.395f), 0.004f, brass);

        // the neck: four chair backs one behind the other, their spindles standing up as a mane
        var h = Sub(r, "Head", V(0, 1.55f, -0.7f)); Rod(h, V(0, -0.16f, 0.12f), V(0, 0.36f, -0.42f), 0.125f, pit, 0.085f);
        for (int i = 0; i < 4; i++) { var n = Sub(h, "N" + i, V(0, 0.0f + i * 0.095f, 0.03f - i * 0.12f)); n.RotationDegrees = V(-50 - i * 3, i % 2 * 10 - 5, i % 2 * 6 - 3); n.Scale = Vector3.One * (1.1f - i * 0.1f); Piece(n, 4); }
        for (int i = 0; i < 9; i++) { float t = i / 8f; var root = V(0, 0.08f, 0.1f).Lerp(V(0, 0.52f, -0.38f), t); for (int s = -1; s <= 1; s++) Rod(h, root + V(s * 0.06f, 0, 0), root + V(s * (0.13f + 0.02f * (i % 3)), 0.2f - 0.05f * Mathf.Abs(s) + 0.03f * (i % 2), 0.1f + 0.02f * (i % 2)), 0.011f, (i + s) % 2 == 0 ? w1 : w2, 0.006f); }
        // the skull: an armchair seat for a brow over a bedside drawer; the muzzle is the drawer, its front the nose
        RBox(h, V(0, 0.49f, -0.52f), V(0.44f, 0.2f, 0.36f), 0.08f, red, V(6, 0, 0)); RBox(h, V(0, 0.58f, -0.42f), V(0.4f, 0.13f, 0.2f), 0.06f, red, V(16, 0, 0)); foreach (int s in new[] { -1, 1 }) Ball(h, V(s * 0.11f, 0.592f, -0.6f), 0.013f, brass, V(1, 0.6f, 1));
        Box(h, V(0, 0.385f, -0.75f), V(0.3f, 0.02f, 0.34f), w1, V(4, 0, 0)); foreach (int s in new[] { -1, 1 }) Box(h, V(s * 0.15f, 0.425f, -0.74f), V(0.018f, 0.1f, 0.34f), w1, V(4, 0, 0)); Box(h, V(0, 0.478f, -0.76f), V(0.318f, 0.018f, 0.32f), w3, V(7, 0, 0)); Box(h, V(0, 0.412f, -0.925f), V(0.33f, 0.115f, 0.022f), w2, V(4, 0, 0)); foreach (int s in new[] { -1, 1 }) Ball(h, V(s * 0.065f, 0.42f, -0.943f), 0.018f, brass);
        // the upper teeth: forks and knives from the cutlery tray, points down
        for (int i = 0; i < 9; i++) { float x = -0.128f + i * 0.032f; Box(h, V(x, 0.335f - (i % 2) * 0.008f, -0.905f), V(0.012f, 0.085f, 0.004f), Steel, V(-6, 0, (i - 4) * 1.5f)); } foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 6; i++) Box(h, V(s * 0.143f, 0.338f, -0.865f + i * 0.045f), V(0.004f, 0.07f - i * 0.005f, 0.012f), Steel, V(0, 0, s * 5));
        // the jaw: another drawer upside down, spoons and forks standing in it, a napkin for a tongue
        var jaw = Sub(h, "Jaw", V(0, 0.31f, -0.44f)); jaw.RotationDegrees = V(19, 0, 0); Box(jaw, V(0, -0.02f, -0.23f), V(0.28f, 0.02f, 0.44f), w1); foreach (int s in new[] { -1, 1 }) Box(jaw, V(s * 0.14f, 0.012f, -0.23f), V(0.018f, 0.06f, 0.44f), w1); Box(jaw, V(0, 0.005f, -0.455f), V(0.3f, 0.085f, 0.02f), w2); Ball(jaw, V(0, 0.005f, -0.475f), 0.018f, brass);
        for (int i = 0; i < 8; i++) Box(jaw, V(-0.112f + i * 0.032f, 0.075f + (i % 2) * 0.008f, -0.435f), V(0.012f, 0.075f, 0.004f), Steel, V(8, 0, (i - 3.5f) * -2)); Tube(jaw, new[] { V(0, 0.005f, -0.08f), V(0, 0.012f, -0.25f), V(0.02f, 0.02f, -0.38f), V(0.03f, 0.06f, -0.45f), V(0.03f, 0.0f, -0.5f) }, t => 0.045f - 0.012f * t, C(0.62f, 0.2f, 0.18f, 1), 20, 10);
        foreach (int s in new[] { -1, 1 })
        {
            // the eyes: two brass reading lamps, shades tipped forward for lids; ears of chair arms; horns of a hat stand
            var e = Sub(h, "Eye", V(s * 0.155f, 0.515f, -0.71f)); e.RotationDegrees = V(0, s * -14, 0); Cyl(e, V(0, 0, 0), 0.062f, 0.075f, brass, V(90, 0, 0), 26); Cyl(e, V(0, 0, -0.0385f), 0.052f, 0.004f, pit, V(90, 0, 0), 26); Ball(e, V(0, 0, -0.04f), 0.036f, ember, V(1, 1, 0.55f)); RBox(e, V(0, 0.05f, -0.045f), V(0.14f, 0.02f, 0.07f), 0.008f, w3, V(16, 0, s * -12));
            Tube(h, new[] { V(s * 0.13f, 0.62f, -0.44f), V(s * 0.27f, 0.75f, -0.4f), V(s * 0.36f, 0.93f, -0.46f), V(s * 0.31f, 1.08f, -0.55f) }, t => 0.032f - 0.018f * t + 0.003f * Mathf.Sin(t * 34), w3, 34, 12); Ball(h, V(s * 0.31f, 1.085f, -0.552f), 0.022f, brass); Tube(h, new[] { V(s * 0.3f, 0.81f, -0.42f), V(s * 0.4f, 0.85f, -0.5f), V(s * 0.45f, 0.93f, -0.53f) }, t => 0.019f - 0.009f * t, w3, 14, 10);
            RBox(h, V(s * 0.27f, 0.54f, -0.42f), V(0.2f, 0.05f, 0.1f), 0.02f, w1, V(0, s * 24, s * -22)); RBox(h, V(s * 0.27f, 0.562f, -0.42f), V(0.15f, 0.03f, 0.075f), 0.014f, red, V(0, s * 24, s * -22));
        }

        // the legs: a bolster for a thigh, a bedpost and two chair legs lashed together for the shin, claw feet of turned wood
        foreach (var (nm, x, z) in new[] { ("LegFL", -0.33f, -0.46f), ("LegFR", 0.33f, -0.46f), ("LegBL", -0.33f, 0.6f), ("LegBR", 0.33f, 0.6f) })
        {
            float s = Mathf.Sign(x); bool front = z < 0; float kz = front ? -0.07f : 0.11f; var l = Sub(r, nm, V(x, 1.12f, z));
            Tube(l, new[] { V(-s * 0.02f, 0.14f, 0), V(s * 0.06f, -0.08f, kz * 0.5f), V(s * 0.075f, -0.4f, kz) }, t => 0.135f - 0.045f * t, front ? blue : red, 20, 18, true); foreach (float y in new[] { -0.02f, -0.2f }) Torus(l, V(s * (0.05f + (y < -0.1f ? 0.012f : 0)), y, kz * (y < -0.1f ? 0.7f : 0.35f)), 0.122f + y * 0.09f, 0.008f, rope);
            Ball(l, V(s * 0.075f, -0.43f, kz), 0.082f, w3, V(1, 0.9f, 1)); Cyl(l, V(s * 0.135f, -0.43f, kz), 0.05f, 0.02f, brass, V(0, 0, 90), 22);
            Tube(l, new[] { V(s * 0.075f, -0.42f, kz), V(s * 0.06f, -0.7f, kz * 0.2f), V(s * 0.045f, -1.0f, 0) }, t => 0.062f - 0.018f * t + 0.012f * Mathf.Sin(t * 24), w1, 34, 16); foreach (int q in new[] { -1, 1 }) Rod(l, V(s * 0.075f + q * 0.055f, -0.46f, kz + 0.03f), V(s * 0.045f + q * 0.045f, -1.0f, 0.03f), 0.022f, w2, 0.014f);
            for (int i = 0; i < 3; i++) foreach (float y in new[] { -0.62f, -0.88f }) Torus(l, V(s * (0.075f + (y + 0.42f) * 0.05f), y - i * 0.018f, kz * (y < -0.8f ? 0.1f : 0.35f) + 0.012f), 0.074f, 0.0085f, rope, V(i * 4 - 4, 0, 0));
            RBox(l, V(s * 0.04f, -1.045f, -0.02f), V(0.19f, 0.09f, 0.22f), 0.04f, w3); for (int i = -1; i <= 1; i++) Tube(l, new[] { V(s * 0.04f + i * 0.055f, -1.04f, -0.1f), V(s * 0.04f + i * 0.068f, -1.035f, -0.19f), V(s * 0.04f + i * 0.072f, -1.095f, -0.24f) }, t => 0.032f - 0.018f * t, i == 0 ? w1 : w2, 14, 10);
            var pl = Sub(l, "Plate", V(s * 0.185f, -0.1f, kz * 0.4f)); pl.RotationDegrees = V(0, s * -90, s * 7); pl.Scale = Vector3.One * 0.72f; Piece(pl, front ? 5 : 0);
        }
        // what it has eaten, sticking out of its back and flanks
        var rng = new Random(1210); float G(float a) => ((float)rng.NextDouble() - 0.5f) * a; int[] kinds = { 4, 8, 10, 1, 7, 13, 0, 11, 9, 12, 3, 5, 15, 6 };
        for (int i = 0; i < 24; i++) { float a = -1.3f + 2.6f * ((i * 7) % 24) / 23f, z = -0.3f + 1.0f * ((i * 5) % 24) / 23f; var n = Sub(r, "Bit" + i, V(Mathf.Sin(a) * 0.46f, 1.3f + Mathf.Cos(a) * 0.46f, z)); n.RotationDegrees = V(G(50), 90 + G(70), -Mathf.RadToDeg(a) * 0.7f + G(40)); n.Scale = Vector3.One * (0.55f + 0.28f * (float)rng.NextDouble()); Piece(n, kinds[i % kinds.Length]); }
    }

    static void Heap(Node3D r) { var rng = new Random(122); float G(float a) => ((float)rng.NextDouble() - 0.5f) * a; for (int i = 0; i < 34; i++) { float a = i * 2.4f, d = 1.15f * Mathf.Sqrt((i + 1) / 34f); var n = Sub(r, "P" + i, V(Mathf.Cos(a) * d, 0.42f * (1 - d / 1.3f) + 0.08f, Mathf.Sin(a) * d)); n.RotationDegrees = V(-80 + G(50), G(360), G(50)); n.Scale = Vector3.One * (0.8f + 0.4f * (float)rng.NextDouble()); Piece(n, i); } }

    // ------------------------------------------------------------------ SCP-122

    static ArrayMesh StarMesh(float r0, float r1, float d)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var rim = new Vector3[10]; for (int i = 0; i < 10; i++) { float a = i * Mathf.Pi / 5, q = i % 2 == 0 ? r0 : r1; rim[i] = V(Mathf.Sin(a) * q, Mathf.Cos(a) * q, 0); }
        for (int i = 0; i < 10; i++) { var a = rim[i]; var b = rim[(i + 1) % 10]; foreach (int s in new[] { -1, 1 }) { var c = V(0, 0, s * d); if (s < 0) { st.AddVertex(c); st.AddVertex(a); st.AddVertex(b); } else { st.AddVertex(c); st.AddVertex(b); st.AddVertex(a); } } } st.GenerateNormals(); return st.Commit();
    }

    /// <summary>A plastic star night-light with a plug on its back; "Lit" is the star glowing.</summary>
    static void Star(Node3D r)
    {
        var off = AnnexModels7.TwoSided(C(0.86f, 0.78f, 0.48f, 0.5f)); Inst(StarMesh(0.062f, 0.034f, 0.018f), off, r, V(0, 0.056f, 0)); RBox(r, V(0, 0.05f, 0.022f), V(0.036f, 0.044f, 0.02f), 0.006f, C(0.85f, 0.84f, 0.8f, 0.6f)); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.0065f, 0.05f, 0.04f), V(0.0015f, 0.006f, 0.016f), Steel);
        foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * 0.0125f, 0.0605f, -0.0145f), 0.0032f, C(0.2f, 0.14f, 0.08f)); } Tube(r, new[] { V(-0.012f, 0.05f, -0.0148f), V(0, 0.0455f, -0.0165f), V(0.012f, 0.05f, -0.0148f) }, _ => 0.0014f, C(0.2f, 0.14f, 0.08f), 10, 6);
        var lit = Sub(r, "Lit", V(0, 0.056f, 0)); Inst(StarMesh(0.064f, 0.0355f, 0.0195f), AnnexModels7.TwoSided(C(1f, 0.86f, 0.5f, 0.6f, 0, 1.9f)), lit); var halo = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.8f, 0.4f, 0.1f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add }; for (int i = 0; i < 3; i++) Ball(lit, V(0, 0, 0), 0.07f + i * 0.013f, halo, V(1, 1, 0.55f)); foreach (int s in new[] { -1, 1 }) Ball(lit, V(s * 0.0125f, 0.0045f, -0.0165f), 0.0034f, C(0.35f, 0.2f, 0.08f)); lit.Visible = false;
    }

    /// <summary>What the light shows: a tall quiet figure of warm light with folded wings, no face but a glow. Faces -z.</summary>
    static void Angel(Node3D r)
    {
        StandardMaterial3D L(float a, float e) => new() { AlbedoColor = new Color(1f, 0.88f, 0.62f, a), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableReceiveShadows = true }; var body = L(0.3f, 1); var soft = L(0.16f, 1); var f = L(0.13f, 1);
        Inst(Lathe(new[] { new Vector2(0.02f, 1.98f), new Vector2(0.1f, 1.95f), new Vector2(0.2f, 1.86f), new Vector2(0.19f, 1.6f), new Vector2(0.15f, 1.35f), new Vector2(0.22f, 0.8f), new Vector2(0.34f, 0.25f), new Vector2(0.42f, 0.02f) }, 30, 1, true), body, r); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Tube(r, new[] { V(Mathf.Cos(a) * 0.15f, 1.35f, Mathf.Sin(a) * 0.15f), V(Mathf.Cos(a) * 0.23f, 0.75f, Mathf.Sin(a) * 0.23f), V(Mathf.Cos(a + 0.1f) * 0.42f, 0.03f, Mathf.Sin(a + 0.1f) * 0.42f) }, t => 0.008f + 0.016f * t, soft, 14, 6); }
        BallHi(r, V(0, 2.13f, -0.01f), 0.115f, body, V(0.92f, 1.18f, 1)); BallHi(r, V(0, 2.13f, -0.01f), 0.16f, soft, V(0.95f, 1.15f, 1)); Torus(r, V(0, 2.36f, 0.02f), 0.13f, 0.008f, body);
        // sleeves meeting in front, then two wings of long feathers, folded forward as if round someone
        foreach (int s in new[] { -1, 1 }) { Tube(r, new[] { V(s * 0.18f, 1.84f, 0), V(s * 0.27f, 1.52f, -0.06f), V(s * 0.17f, 1.32f, -0.2f), V(s * 0.04f, 1.36f, -0.25f) }, t => 0.055f + 0.02f * Mathf.Sin(t * 3.1f), body, 20, 12, true);
            for (int row = 0; row < 3; row++) for (int k = 0; k < 11; k++) { float t = k / 10f; var root = V(s * (0.12f + 0.62f * Mathf.Sin(t * 1.5f)), 1.85f + 0.55f * Mathf.Sin(t * 2.3f) - row * 0.12f, 0.16f - 0.2f * t); float len = (1.65f - row * 0.5f) * (0.55f + 0.45f * Mathf.Sin(0.5f + t * 1.9f)); var tip = root + V(s * (0.1f + 0.3f * t), -len, -0.1f - 0.12f * t); Tube(r, new[] { root, root.Lerp(tip, 0.5f) + V(s * 0.1f, 0.02f, 0.02f), tip }, q => 0.036f * Mathf.Sin(0.25f + q * 2.8f), row == 0 ? f : soft, 8, 5); }
            Tube(r, new[] { V(s * 0.1f, 1.8f, 0.12f), V(s * 0.45f, 2.42f, 0.12f), V(s * 0.78f, 2.2f, -0.02f), V(s * 0.8f, 1.9f, -0.05f) }, t => 0.05f - 0.03f * t, body, 20, 10, true); }
    }

    static void Bed(Node3D r)
    {
        var w = C(0.83f, 0.8f, 0.72f, 0.8f); var q = C(0.36f, 0.45f, 0.62f, 0.98f); Box(r, V(0, 0.24f, 0), V(0.95f, 0.14f, 1.9f), w); foreach (int s in new[] { -1, 1 }) { foreach (int x in new[] { -1, 1 }) { Box(r, V(x * 0.46f, s > 0 ? 0.48f : 0.34f, s * 0.95f), V(0.06f, s > 0 ? 0.96f : 0.68f, 0.06f), w); Ball(r, V(x * 0.46f, s > 0 ? 0.985f : 0.705f, s * 0.95f), 0.036f, w); } RBox(r, V(0, s > 0 ? 0.66f : 0.45f, s * 0.95f), V(0.86f, s > 0 ? 0.42f : 0.26f, 0.035f), 0.012f, w); }
        RBox(r, V(0, 0.39f, 0), V(0.88f, 0.17f, 1.82f), 0.05f, C(0.9f, 0.89f, 0.85f, 0.95f)); RBox(r, V(0, 0.43f, -0.24f), V(0.95f, 0.15f, 1.3f), 0.055f, q); RBox(r, V(0, 0.509f, 0.36f), V(0.93f, 0.03f, 0.2f), 0.012f, C(0.88f, 0.87f, 0.82f, 0.95f)); RBox(r, V(0, 0.52f, 0.68f), V(0.6f, 0.13f, 0.34f), 0.055f, C(0.93f, 0.92f, 0.88f, 0.97f), V(8, 0, 0));
        for (int i = 0; i < 9; i++) Inst(StarMesh(0.055f, 0.026f, 0.004f), AnnexModels7.TwoSided(C(0.93f, 0.85f, 0.55f, 0.97f)), r, V(-0.3f + i % 3 * 0.3f, 0.5085f, -0.7f + i / 3 * 0.36f + i % 2 * 0.08f), V(90, 0, i * 31)); 
        // a bear, tucked in
        var b = Sub(r, "Bear", V(0.22f, 0.56f, 0.5f)); b.RotationDegrees = V(-64, 14, 0); Bear(b, C(0.52f, 0.36f, 0.2f, 1));
    }
    static void Bear(Node3D b, Material m)
    {
        var l = C(0.72f, 0.57f, 0.38f, 1); Ball(b, V(0, 0.09f, 0), 0.07f, m, V(1, 1.15f, 0.9f)); Ball(b, V(0, 0.09f, -0.025f), 0.05f, l, V(0.9f, 1.05f, 0.9f)); BallHi(b, V(0, 0.21f, 0), 0.062f, m); Ball(b, V(0, 0.195f, -0.05f), 0.028f, l, V(1.1f, 0.85f, 0.9f)); Ball(b, V(0, 0.204f, -0.074f), 0.008f, Dark); foreach (int s in new[] { -1, 1 }) { Ball(b, V(s * 0.046f, 0.262f, 0), 0.022f, m); Ball(b, V(s * 0.046f, 0.262f, -0.012f), 0.013f, l); Ball(b, V(s * 0.023f, 0.223f, -0.055f), 0.006f, Dark); Ball(b, V(s * 0.075f, 0.12f, -0.02f), 0.028f, m, V(0.9f, 1.7f, 0.9f)); Ball(b, V(s * 0.045f, 0.025f, -0.045f), 0.032f, m, V(0.9f, 0.9f, 1.6f)); Ball(b, V(s * 0.045f, 0.027f, -0.092f), 0.018f, l, V(1, 1, 0.4f)); }
    }

    static void Nightstand(Node3D r) { var w = C(0.8f, 0.77f, 0.69f, 0.82f); Legs(r, 0.17f, 0.14f, 0.2f, 0.035f, w); Box(r, V(0, 0.36f, 0), V(0.4f, 0.34f, 0.34f), w); RBox(r, V(0, 0.545f, 0), V(0.45f, 0.03f, 0.39f), 0.008f, w); foreach (int i in new[] { 0, 1 }) { RBox(r, V(0, 0.445f - i * 0.16f, -0.175f), V(0.36f, 0.14f, 0.016f), 0.005f, C(0.86f, 0.83f, 0.75f, 0.8f)); Ball(r, V(0, 0.445f - i * 0.16f, -0.192f), 0.013f, C(0.4f, 0.52f, 0.66f, 0.6f)); } }

    static void ToyShelf(Node3D r)
    {
        var w = C(0.8f, 0.77f, 0.69f, 0.82f); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.58f, 0.6f, 0), V(0.03f, 1.2f, 0.34f), w); Box(r, V(0, 0.6f, 0.16f), V(1.15f, 1.18f, 0.015f), w); foreach (float y in new[] { 0.06f, 0.44f, 0.82f, 1.19f }) Box(r, V(0, y, -0.003f), V(1.13f, 0.025f, 0.32f), w);
        var b = Sub(r, "Bear", V(-0.35f, 0.835f, 0.02f)); Bear(b, C(0.62f, 0.6f, 0.56f, 1)); var cols = new[] { C(0.68f, 0.18f, 0.14f), C(0.2f, 0.38f, 0.62f), C(0.8f, 0.64f, 0.18f), C(0.24f, 0.5f, 0.28f) }; for (int i = 0; i < 9; i++) RBox(r, V(0.0f + i % 4 * 0.09f + i / 4 * 0.03f, 0.872f + i / 4 * 0.0705f, 0.01f + i % 2 * 0.02f), Vector3.One * 0.07f, 0.008f, cols[i % 4], V(0, i * 17, 0));
        for (int i = 0; i < 11; i++) { float h = 0.2f + i * 5 % 7 * 0.013f; Box(r, V(-0.5f + i * 0.036f, 0.453f + h / 2, 0.02f), V(0.03f, h, 0.2f), Solid(Color.FromHsv(i * 0.17f % 1, 0.5f, 0.55f), 0.9f)); }
        // a wooden train
        for (int i = 0; i < 3; i++) { float x = 0.05f + i * 0.17f; RBox(r, V(x, 0.51f, -0.02f), V(0.14f, 0.05f, 0.07f), 0.01f, cols[i]); for (int k = 0; k < 4; k++) Cyl(r, V(x - 0.045f + k % 2 * 0.09f, 0.4735f, -0.06f + k / 2 * 0.08f), 0.02f, 0.012f, Dark, V(90, 0, 0), 14); } Cyl(r, V(0.0f, 0.56f, -0.02f), 0.013f, 0.05f, Dark, null, 12); RBox(r, V(0.08f, 0.56f, -0.02f), V(0.05f, 0.06f, 0.065f), 0.008f, cols[2]);
        RBox(r, V(-0.25f, 0.18f, 0), V(0.5f, 0.21f, 0.28f), 0.02f, C(0.5f, 0.57f, 0.62f, 0.95f)); RBox(r, V(0.29f, 0.18f, 0), V(0.46f, 0.21f, 0.28f), 0.02f, C(0.66f, 0.55f, 0.48f, 0.95f)); BallHi(r, V(0.36f, 1.29f, 0), 0.085f, cols[0]); Torus(r, V(0.36f, 1.29f, 0), 0.0815f, 0.008f, C(0.9f, 0.89f, 0.85f)); 
    }

    static void Rug(Node3D r) { var c = new[] { C(0.32f, 0.4f, 0.55f, 1), C(0.8f, 0.75f, 0.62f, 1), C(0.55f, 0.62f, 0.7f, 1), C(0.8f, 0.68f, 0.4f, 1) }; float[] q = { 1.0f, 0.82f, 0.62f, 0.38f }; for (int i = 0; i < 4; i++) Cyl(r, V(0, 0.005f + i * 0.0045f, 0), q[i], 0.009f, c[i], null, 48); Inst(StarMesh(0.3f, 0.14f, 0.003f), AnnexModels7.TwoSided(c[1]), r, V(0, 0.0245f, 0), V(90, 0, 0)); }

    static void Dresser(Node3D r)
    {
        var w = C(0.8f, 0.77f, 0.69f, 0.82f); Legs(r, 0.48f, 0.18f, 0.12f, 0.05f, w); Box(r, V(0, 0.5f, 0), V(1.06f, 0.78f, 0.44f), w); RBox(r, V(0, 0.905f, 0), V(1.12f, 0.03f, 0.5f), 0.01f, w); for (int i = 0; i < 6; i++) { float x = i % 2 == 0 ? -0.26f : 0.26f, y = 0.24f + i / 2 * 0.255f; RBox(r, V(x, y, -0.224f), V(0.49f, 0.225f, 0.016f), 0.006f, C(0.86f, 0.83f, 0.75f, 0.8f)); foreach (int s in new[] { -1, 1 }) Ball(r, V(x + s * 0.12f, y, -0.242f), 0.014f, C(0.4f, 0.52f, 0.66f, 0.6f)); }
        Cyl(r, V(-0.34f, 0.955f, 0), 0.055f, 0.07f, C(0.4f, 0.52f, 0.66f, 0.7f)); Cyl(r, V(-0.34f, 1.03f, 0), 0.01f, 0.1f, Steel, null, 10); Cyl(r, V(-0.34f, 1.15f, 0), 0.12f, 0.16f, C(0.9f, 0.85f, 0.7f, 0.95f), null, 26, 0.075f); Box(r, V(0.25f, 1.03f, 0.05f), V(0.26f, 0.2f, 0.02f), C(0.5f, 0.36f, 0.22f), V(-12, -10, 0)); Box(r, V(0.247f, 1.031f, 0.0385f), V(0.21f, 0.15f, 0.004f), C(0.55f, 0.68f, 0.75f, 0.9f), V(-12, -10, 0));
    }

    /// <summary>Crayon drawings taped to a wall: a house, a sun, somebody tall with wings beside a bed (facing -z).</summary>
    static void Drawings(Node3D r)
    {
        var y = C(0.9f, 0.72f, 0.2f, 1); var bl = C(0.2f, 0.34f, 0.65f, 1); var g = C(0.25f, 0.5f, 0.25f, 1); var red = C(0.7f, 0.18f, 0.15f, 1); void L(Node3D n, float x0, float y0, float x1, float y1, Material m, float w = 0.005f, float z = -0.0022f) { var a = new Vector2(x0, y0); var b = new Vector2(x1, y1); Box(n, V((x0 + x1) / 2, (y0 + y1) / 2, z), V((b - a).Length() + w * 0.5f, w, 0.0008f), m, V(0, 0, Mathf.RadToDeg((b - a).Angle()))); }
        for (int i = 0; i < 4; i++)
        {
            var n = Sub(r, "D" + i, V(-0.48f + i * 0.32f, i % 2 * 0.12f - 0.05f, -0.002f)); n.RotationDegrees = V(0, 0, i * 5 % 9 - 4); Box(n, V(0, 0, 0), V(0.27f, 0.2f, 0.0014f), Paper); foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.12f, 0.093f, -0.0018f), V(0.035f, 0.014f, 0.0008f), C(0.82f, 0.8f, 0.62f), V(0, 0, s * -38));
            if (i == 0) { L(n, -0.05f, -0.06f, -0.05f, 0.01f, red); L(n, 0.05f, -0.06f, 0.05f, 0.01f, red); L(n, -0.06f, 0.01f, 0, 0.06f, red); L(n, 0, 0.06f, 0.06f, 0.01f, red); L(n, -0.05f, 0.01f, 0.05f, 0.01f, red); for (int k = 0; k < 9; k++) L(n, -0.12f + k * 0.028f, -0.078f, -0.112f + k * 0.028f, -0.06f, g); }
            if (i is 0 or 3) for (int k = 0; k < 8; k++) { float a = k * Mathf.Tau / 8; L(n, -0.09f, 0.055f, -0.09f + Mathf.Cos(a) * 0.03f, 0.055f + Mathf.Sin(a) * 0.026f, y); }
            if (i == 1) { L(n, 0.02f, -0.065f, 0.02f, 0.03f, y, 0.02f); L(n, 0.02f, 0.05f, 0.021f, 0.062f, y, 0.022f); foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 4; k++) L(n, 0.02f, 0.02f, 0.02f + s * (0.05f + k * 0.012f), 0.06f - k * 0.034f, y); L(n, -0.11f, -0.06f, -0.03f, -0.06f, bl, 0.014f); L(n, -0.11f, -0.075f, -0.11f, -0.03f, bl); L(n, -0.1f, -0.045f, -0.088f, -0.045f, red, 0.014f); }
            if (i == 2) for (int k = 0; k < 5; k++) { float a = Mathf.Pi / 2 + k * Mathf.Tau * 2 / 5, b = a + Mathf.Tau * 2 / 5; L(n, Mathf.Cos(a) * 0.07f, Mathf.Sin(a) * 0.07f, Mathf.Cos(b) * 0.07f, Mathf.Sin(b) * 0.07f, y, 0.008f, -0.0022f - k * 0.0007f); }
            if (i == 3) { L(n, 0.03f, -0.06f, 0.03f, -0.01f, bl); L(n, 0.03f, 0.008f, 0.031f, 0.012f, bl, 0.024f); L(n, 0.0f, -0.02f, 0.06f, -0.02f, bl); L(n, 0.09f, -0.06f, 0.09f, 0.015f, red); L(n, 0.09f, 0.032f, 0.091f, 0.036f, red, 0.026f); L(n, 0.062f, -0.015f, 0.12f, -0.01f, red); }
        }
    }

    static void BattBox(Node3D r) { RBox(r, V(0, 0.2f, 0), V(0.3f, 0.4f, 0.22f), 0.015f, C(0.3f, 0.34f, 0.36f, 0.8f)); Box(r, V(0, 0.29f, -0.112f), V(0.22f, 0.13f, 0.006f), Dark); Ball(r, V(0.08f, 0.32f, -0.116f), 0.006f, C(0.2f, 0.95f, 0.3f, 0.5f, 0, 1.4f)); for (int i = 0; i < 5; i++) Box(r, V(-0.06f + i * 0.02f, 0.27f, -0.1165f), V(0.012f, 0.03f, 0.003f), C(0.2f, 0.75f, 0.3f, 0.5f, 0, 0.8f)); for (int i = 0; i < 6; i++) Box(r, V(0, 0.07f + i * 0.018f, -0.1115f), V(0.2f, 0.006f, 0.005f), Dark); Tube(r, new[] { V(0.12f, 0.38f, 0.02f), V(0.15f, 0.5f, 0.06f), V(0.1f, 0.62f, 0.1f) }, _ => 0.008f, Dark, 12, 8); }

    // ------------------------------------------------------------------ SCP-124

    /// <summary>The pit: a stone surround 4.2 x 2.1 m inside, its lip at 0.52, black soil at 0.44.</summary>
    static void Pit(Node3D r)
    {
        var st = AnnexKit.Mat("concretefloor.jpg"); var cap = C(0.42f, 0.41f, 0.38f, 0.98f); var cap2 = C(0.38f, 0.37f, 0.35f, 0.98f); foreach (int s in new[] { -1, 1 }) { Box(r, V(0, 0.235f, s * 1.17f), V(4.68f, 0.47f, 0.24f), st); Box(r, V(s * 2.22f, 0.235f, 0), V(0.24f, 0.47f, 2.1f), st); for (int i = 0; i < 8; i++) RBox(r, V(-2.047f + i * 0.585f, 0.493f, s * 1.17f), V(0.575f, 0.054f, 0.28f), 0.012f, i % 2 == 0 ? cap : cap2); for (int i = 0; i < 4; i++) RBox(r, V(s * 2.22f, 0.493f, -0.772f + i * 0.515f), V(0.28f, 0.054f, 0.505f), 0.012f, i % 2 == 0 ? cap2 : cap); }
        // the soil: a rolling surface with crumbs
        var soil = C(0.085f, 0.058f, 0.038f, 1); var dk = C(0.05f, 0.034f, 0.024f, 1); var n = new FastNoiseLite { Seed = 124, Frequency = 1.3f, FractalOctaves = 4 }; var st2 = new SurfaceTool(); st2.Begin(Mesh.PrimitiveType.Triangles); const int NX = 56, NZ = 28; Vector3 P(int i, int j) { float x = -2.1f + 4.2f * i / NX, z = -1.05f + 2.1f * j / NZ; return V(x, 0.425f + 0.045f * n.GetNoise2D(x * 2.2f, z * 2.2f) + 0.012f * n.GetNoise2D(x * 11, z * 11), z); }
        for (int i = 0; i < NX; i++) for (int j = 0; j < NZ; j++) { var a = P(i, j); var b = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1); foreach (var v in new[] { a, b, c, a, c, d }) st2.AddVertex(v); } st2.GenerateNormals(); Inst(st2.Commit(), AnnexModels7.TwoSided(soil), r);
        var rng = new Random(124); for (int i = 0; i < 130; i++) { float x = -2 + 4 * (float)rng.NextDouble(), z = -0.98f + 1.96f * (float)rng.NextDouble(); Blob(r, V(x, 0.432f + 0.045f * n.GetNoise2D(x * 2.2f, z * 2.2f), z), 0.012f + 0.022f * (float)rng.NextDouble(), i % 3 == 0 ? dk : soil, V(1, 0.7f, 1), i, 0.35f, 4, 6); }
    }

    static StandardMaterial3D TarpMat => AnnexModels7.TwoSided(C(0.16f, 0.29f, 0.36f, 0.75f));
    static void Tarp(Node3D r)
    {
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var n = new FastNoiseLite { Seed = 9, Frequency = 0.9f, FractalOctaves = 3 }; const int NX = 64, NZ = 40; const float hx = 2.62f, hz = 1.56f; Vector3 P(int i, int j) { float x = -hx + 2 * hx * i / NX, z = -hz + 2 * hz * j / NZ, ox = Mathf.Max(0, Mathf.Abs(x) - 2.37f), oz = Mathf.Max(0, Mathf.Abs(z) - 1.32f), o = Mathf.Max(ox, oz); float w = n.GetNoise2D(x * 2, z * 2); return V(o > 0 && ox >= oz ? Mathf.Sign(x) * (2.37f + 0.05f + 0.03f * w) : x, o > 0 ? 0.545f - o * 1.35f : 0.548f + 0.02f * w - (Mathf.Abs(x) < 2.05f && Mathf.Abs(z) < 1 ? 0.012f * Mathf.Cos(x * 0.76f) * Mathf.Cos(z * 1.5f) : 0), o > 0 && oz > ox ? Mathf.Sign(z) * (1.32f + 0.05f + 0.03f * w) : z); }
        for (int i = 0; i < NX; i++) for (int j = 0; j < NZ; j++) { var a = P(i, j); var b = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1); foreach (var v in new[] { a, b, c, a, c, d }) st.AddVertex(v); } st.GenerateNormals(); Inst(st.Commit(), TarpMat, r);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 9; i++) { Torus(r, V(-2.1f + i * 0.525f, 0.4f, s * 1.415f), 0.018f, 0.004f, C(0.6f, 0.5f, 0.25f, 0.5f), V(90, 0, 0)); } for (int i = 0; i < 4; i++) Tube(r, new[] { V(-1.6f + i * 1.05f, 0.4f, -1.42f), V(-1.6f + i * 1.05f, 0.2f, -1.46f), V(-1.5f + i * 1.05f, 0.02f, -1.52f) }, _ => 0.007f, C(0.7f, 0.65f, 0.5f), 8, 6);
    }
    /// <summary>The tarp where it was thrown: a heap of stiff plastic with a torn edge, some of its eyelets and cords still on it.</summary>
    static void TarpFold(Node3D r)
    {
        var n = new FastNoiseLite { Seed = 31, Frequency = 0.62f, FractalOctaves = 2 }; const int NX = 56, NZ = 44; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(int i, int j)
        {
            float u = -1 + 2f * i / NX, v = -1 + 2f * j / NZ, q = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)), tear = j == NZ ? 0.09f * n.GetNoise2D(i * 0.9f, 7) + (i % 5 == 0 ? 0.07f : 0) : 0;
            float x = u * 0.5f * (1 + 0.16f * n.GetNoise2D(v * 1.3f, 3)), z = v * 0.4f * (1 + 0.2f * n.GetNoise2D(u * 1.3f, 9)) + tear;
            float h = (0.2f + 0.3f * Mathf.Abs(n.GetNoise2D(x * 3.2f, z * 3.2f)) + 0.1f * n.GetNoise2D(x * 8, z * 8)) * Mathf.Sqrt(Mathf.Max(0, 1 - q * q)); return V(x, 0.008f + Mathf.Max(0, h), z);
        }
        for (int i = 0; i < NX; i++) for (int j = 0; j < NZ; j++) { var a = P(i, j); var b = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1); foreach (var v in new[] { a, b, c, a, c, d }) st.AddVertex(v); }
        st.GenerateNormals(); Inst(st.Commit(), TarpMat, r);
        for (int i = 0; i < 4; i++) { var at = P(6 + i * 14, 1); Torus(r, at + V(0, 0.006f, 0), 0.018f, 0.004f, C(0.6f, 0.5f, 0.25f, 0.5f)); }
        foreach (var (x, z, s) in new[] { (-0.44f, 0.42f, 1f), (0.4f, 0.44f, -1f) }) Tube(r, new[] { V(x, 0.03f, z - 0.06f), V(x + s * 0.06f, 0.008f, z + 0.04f), V(x + s * 0.2f, 0.007f, z + 0.02f), V(x + s * 0.27f, 0.007f, z + 0.1f) }, _ => 0.005f, C(0.75f, 0.72f, 0.62f, 0.95f), 18, 6);
    }

    static void Leafy(Node3D r, Vector3 at, float s, int seed, Vector3? sc = null) { var g1 = C(0.12f, 0.25f, 0.09f, 1); var g2 = C(0.17f, 0.33f, 0.12f, 1); Blob(r, at, s, g1, sc, seed, 0.22f, 12, 16); var k = sc ?? Vector3.One; for (int i = 0; i < 26; i++) { float t = (i + 0.5f) / 26, y = 1 - 2 * t, q = Mathf.Sqrt(1 - y * y), a = i * 2.4f + seed; Blob(r, at + V(Mathf.Cos(a) * q * k.X, y * k.Y, Mathf.Sin(a) * q * k.Z) * s * 0.96f, s * 0.2f, i % 2 == 0 ? g2 : g1, null, i + seed, 0.45f, 5, 6); } }

    /// <summary>A hedge in a stone pot that grew into a shape by itself.</summary>
    static void Hedge(Node3D r, bool dolphin)
    {
        Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.24f, 0), new Vector2(0.27f, 0.05f), new Vector2(0.33f, 0.42f), new Vector2(0.36f, 0.44f), new Vector2(0.36f, 0.5f), new Vector2(0.31f, 0.5f), new Vector2(0.3f, 0.46f), new Vector2(0.001f, 0.46f) }, 32), C(0.46f, 0.38f, 0.31f, 0.98f), r); Cyl(r, V(0, 0.465f, 0), 0.3f, 0.02f, C(0.085f, 0.058f, 0.038f, 1)); Rod(r, V(0, 0.46f, 0), V(0, 0.95f, 0), 0.035f, C(0.25f, 0.18f, 0.11f, 1));
        if (dolphin)
        {
            var p = new[] { (V(-0.42f, 0.86f, 0), 0.1f), (V(-0.3f, 1.02f, 0), 0.14f), (V(-0.14f, 1.17f, 0), 0.18f), (V(0.04f, 1.25f, 0), 0.19f), (V(0.21f, 1.23f, 0), 0.165f), (V(0.36f, 1.14f, 0), 0.13f) }; for (int i = 0; i < p.Length; i++) Leafy(r, p[i].Item1, p[i].Item2, i, V(1.1f, 1, 0.85f)); Leafy(r, V(0.49f, 1.05f, 0), 0.06f, 9, V(1.7f, 0.8f, 0.8f)); Leafy(r, V(0, 1.47f, 0), 0.085f, 10, V(1, 1.4f, 0.4f)); foreach (int s in new[] { -1, 1 }) { Leafy(r, V(0.1f, 1.07f, s * 0.19f), 0.07f, 12 + s, V(0.8f, 0.6f, 1.6f)); Leafy(r, V(-0.5f, 0.78f, s * 0.12f), 0.075f, 15 + s, V(1.1f, 0.5f, 1.5f)); }
        }
        else
        {
            Leafy(r, V(0, 1.28f, 0.03f), 0.33f, 3, V(0.95f, 1, 1.05f)); Leafy(r, V(0, 0.98f, -0.12f), 0.19f, 4, V(1.05f, 0.75f, 0.9f)); foreach (int s in new[] { -1, 1 }) { Leafy(r, V(s * 0.17f, 1.1f, -0.2f), 0.085f, 7 + s, V(1.2f, 0.8f, 0.9f)); Ball(r, V(s * 0.125f, 1.23f, -0.265f), 0.088f, C(0.02f, 0.035f, 0.02f, 1), V(1, 1.05f, 0.7f)); Leafy(r, V(s * 0.13f, 1.36f, -0.27f), 0.07f, 21 + s, V(1.5f, 0.6f, 0.8f)); } Ball(r, V(0, 1.1f, -0.29f), 0.045f, C(0.02f, 0.035f, 0.02f, 1), V(0.8f, 1.3f, 0.7f)); for (int i = 0; i < 7; i++) Leafy(r, V(-0.12f + i * 0.04f, 0.94f, -0.29f + Mathf.Abs(i - 3) * 0.012f), 0.024f, 30 + i, V(0.8f, 1.9f, 0.8f));
        }
    }

    static void PottingBench(Node3D r)
    {
        var w = C(0.5f, 0.38f, 0.24f, 0.97f); Legs(r, 0.7f, 0.28f, 0.86f, 0.07f, w); for (int i = 0; i < 4; i++) Box(r, V(0, 0.872f, -0.265f + i * 0.177f), V(1.6f, 0.03f, 0.17f), w); for (int i = 0; i < 3; i++) Box(r, V(0, 0.25f, -0.18f + i * 0.18f), V(1.45f, 0.025f, 0.15f), w); Box(r, V(0, 1.0f, 0.34f), V(1.6f, 0.22f, 0.02f), w);
        var clay = C(0.6f, 0.32f, 0.2f, 0.97f); for (int i = 0; i < 5; i++) Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.05f, 0), new Vector2(0.075f, 0.11f), new Vector2(0.083f, 0.112f), new Vector2(0.083f, 0.14f), new Vector2(0.07f, 0.14f), new Vector2(0.055f, 0.02f), new Vector2(0.001f, 0.02f) }), clay, r, i < 3 ? V(-0.62f, 0.888f + i * 0.04f, 0.1f) : V(-0.4f + (i - 3) * 0.22f, 0.263f, 0));
        RBox(r, V(0.35f, 0.36f, 0), V(0.5f, 0.2f, 0.34f), 0.07f, C(0.62f, 0.56f, 0.44f, 1)); Box(r, V(0.35f, 0.37f, -0.171f), V(0.24f, 0.1f, 0.003f), C(0.3f, 0.42f, 0.22f)); Rod(r, V(-0.62f, 0.9f, -0.16f), V(-0.46f, 0.9f, -0.2f), 0.013f, w); Box(r, V(-0.38f, 0.895f, -0.22f), V(0.12f, 0.006f, 0.06f), Steel, V(0, 14, 0));
    }

    static void Seeds(Node3D r, bool melon)
    {
        Box(r, V(0, 0.004f, 0), V(0.075f, 0.006f, 0.11f), Paper); Box(r, V(0, 0.0074f, -0.043f), V(0.075f, 0.0008f, 0.022f), melon ? C(0.16f, 0.4f, 0.2f) : C(0.62f, 0.12f, 0.09f)); Box(r, V(0, 0.0074f, 0.047f), V(0.075f, 0.0008f, 0.01f), melon ? C(0.16f, 0.4f, 0.2f) : C(0.62f, 0.12f, 0.09f)); if (melon) { Ball(r, V(0, 0.0074f, 0.006f), 0.024f, C(0.16f, 0.38f, 0.16f), V(1.1f, 0.06f, 0.85f)); for (int i = -2; i <= 2; i++) Box(r, V(i * 0.009f, 0.0092f, 0.006f), V(0.0022f, 0.0008f, 0.034f - Mathf.Abs(i) * 0.006f), C(0.45f, 0.6f, 0.32f)); } else { Ball(r, V(0, 0.0074f, 0.008f), 0.022f, C(0.76f, 0.13f, 0.08f), V(1.1f, 0.06f, 1)); for (int i = 0; i < 5; i++) Box(r, V(0, 0.0092f, -0.009f), V(0.003f, 0.0008f, 0.018f), C(0.2f, 0.42f, 0.16f), V(0, i * 72, 0)); } for (int i = 0; i < 6; i++) Ball(r, V(0.055f + i % 3 * 0.009f, 0.0022f, 0.02f + i * 0.007f), 0.0026f, melon ? Dark : C(0.8f, 0.7f, 0.45f), V(0.8f, 0.5f, 1.4f));
    }

    internal static void Tomato(Node3D r, Vector3 at, float s)
    {
        var red = C(0.72f, 0.09f, 0.05f, 0.3f); var g = C(0.18f, 0.38f, 0.12f, 0.9f); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; Ball(r, at + V(Mathf.Cos(a) * s * 0.22f, 0, Mathf.Sin(a) * s * 0.22f), s * 0.84f, red, V(1, 0.96f, 1)); } for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5; Tube(r, new[] { at + V(0, s * 0.8f, 0), at + V(Mathf.Cos(a) * s * 0.5f, s * 0.86f, Mathf.Sin(a) * s * 0.5f), at + V(Mathf.Cos(a) * s * 0.85f, s * 0.62f, Mathf.Sin(a) * s * 0.85f) }, t => s * 0.09f * (1 - t * 0.8f), g, 8, 6); } Rod(r, at + V(0, s * 0.78f, 0), at + V(s * 0.1f, s * 1.2f, 0), s * 0.07f, g);
    }

    static void MelonSlice(Node3D r)
    {
        // half a round, lying on its rind
        var fl = C(0.82f, 0.2f, 0.2f, 0.6f); var wh = C(0.88f, 0.92f, 0.76f, 0.8f); var g = C(0.13f, 0.34f, 0.14f, 0.6f); MeshInstance3D Half(float q, float t, Material m) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const int N = 22; for (int i = 0; i < N; i++) { float a = Mathf.Pi + Mathf.Pi * i / N, b = Mathf.Pi + Mathf.Pi * (i + 1) / N; var p = V(Mathf.Cos(a) * q, Mathf.Sin(a) * q, 0); var o = V(Mathf.Cos(b) * q, Mathf.Sin(b) * q, 0); var z = V(0, 0, t / 2); foreach (var v in new[] { -z, o - z, p - z, z, p + z, o + z, p - z, o - z, o + z, p - z, o + z, p + z }) st.AddVertex(v); } st.GenerateNormals(); return Inst(st.Commit(), AnnexModels7.TwoSided((StandardMaterial3D)m), r, V(0, 0.105f, 0)); } Half(0.105f, 0.03f, g); Half(0.099f, 0.0312f, wh); Half(0.092f, 0.0324f, fl); Box(r, V(0, 0.1052f, 0), V(0.184f, 0.001f, 0.0322f), fl);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 9; i++) { float a = Mathf.Pi + 0.35f + i * 0.305f, q = i % 2 == 0 ? 0.068f : 0.048f; Ball(r, V(Mathf.Cos(a) * q, 0.105f + Mathf.Sin(a) * q, s * 0.0165f), 0.0042f, Dark, V(0.7f, 1.3f, 0.4f)); }
    }

    static void Candy(Node3D r) { var c = C(0.85f, 0.45f, 0.1f, 0.2f); var f = C(0.9f, 0.76f, 0.4f, 0.4f); BallHi(r, V(0, 0.013f, 0), 0.014f, c, V(1.15f, 0.85f, 1)); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 6; i++) Rod(r, V(s * 0.013f, 0.013f, 0), V(s * 0.032f, 0.013f + Mathf.Sin(i * 1.05f) * 0.009f, Mathf.Cos(i * 1.05f) * 0.011f), 0.0012f, f, 0.0035f); for (int i = 0; i < 4; i++) Torus(r, V(-0.007f + i * 0.0047f, 0.013f, 0), 0.0127f - Mathf.Abs(i - 1.5f) * 0.0012f, 0.0007f, f, V(0, 0, 90)); }

    static void SoilBag(Node3D r) { Blob(r, V(0, 0.035f, 0), 0.055f, C(0.075f, 0.05f, 0.034f, 1), V(0.95f, 0.6f, 1.15f), 2, 0.14f); BallHi(r, V(0, 0.04f, 0), 0.068f, Glass(0.18f, new Color(0.85f, 0.9f, 0.92f)), V(1, 0.62f, 1.25f)); Box(r, V(0, 0.045f, -0.095f), V(0.1f, 0.004f, 0.03f), Glass(0.35f, new Color(0.85f, 0.9f, 0.92f))); Box(r, V(0, 0.0475f, -0.108f), V(0.1f, 0.006f, 0.005f), C(0.2f, 0.4f, 0.7f, 0.5f)); Box(r, V(0, 0.0835f, 0.015f), V(0.05f, 0.002f, 0.035f), Paper); Box(r, V(0, 0.0852f, 0.008f), V(0.036f, 0.001f, 0.005f), C(0.7f, 0.12f, 0.08f)); }

    static void TomatoPlant(Node3D r)
    {
        var st = C(0.22f, 0.36f, 0.14f, 0.95f); var lf = AnnexModels7.TwoSided(C(0.14f, 0.32f, 0.1f, 0.95f)); Tube(r, new[] { V(0, 0, 0), V(0.03f, 0.35f, 0.01f), V(-0.02f, 0.75f, 0.02f), V(0.02f, 1.15f, 0) }, t => 0.016f - 0.011f * t, st, 22, 8); for (int i = 0; i < 3; i++) Rod(r, V(0.045f, 0, 0), V(0.04f, 1.1f, 0.01f), 0.007f, Wood);
        for (int i = 0; i < 16; i++) { float a = i * 2.4f, y = 0.18f + i * 0.062f, l = 0.26f - i * 0.008f; var root = V(0, y, 0); var tip = root + V(Mathf.Cos(a) * l, 0.05f, Mathf.Sin(a) * l); Tube(r, new[] { root, root.Lerp(tip, 0.6f) + V(0, 0.04f, 0), tip }, t => 0.005f - 0.003f * t, st, 8, 6); for (int k = 0; k < 5; k++) { float t = 0.45f + k * 0.14f; var at = root.Lerp(tip, t) + V(0, 0.02f, 0) + V(-Mathf.Sin(a), 0, Mathf.Cos(a)) * (k % 2 == 0 ? 0.04f : -0.04f) * (k == 4 ? 0 : 1); Ball(r, at, 0.042f, lf, V(1.1f, 0.12f, 0.7f)).RotationDegrees = V(k * 11 - 20, -Mathf.RadToDeg(a), k % 2 == 0 ? 18 : -18); } }
        for (int i = 0; i < 6; i++) { var f = Sub(r, "Fruit" + i, V(Mathf.Cos(i * 2.1f) * 0.14f, 0.42f + i * 0.11f, Mathf.Sin(i * 2.1f) * 0.14f)); Tomato(f, V(0, 0, 0), 0.038f); f.Visible = false; }
    }

    static void Melon(Node3D r)
    {
        var g = C(0.12f, 0.3f, 0.13f, 0.45f); var l = C(0.5f, 0.62f, 0.34f, 0.5f); for (int i = 0; i < 3; i++) { var f = Sub(r, "Fruit" + i, V(i * 0.3f - 0.3f, i == 1 ? 0.2f : 0.14f, i == 1 ? 0 : 0.12f)); float s = i == 1 ? 0.21f : 0.15f; BallHi(f, V(0, 0, 0), s, g, V(1.25f, 1, 1)); for (int k = 0; k < 11; k++) { float a = k * Mathf.Tau / 11; var pts = new List<Vector3>(); for (int q = 0; q <= 8; q++) { float t = q / 8f * Mathf.Pi; pts.Add(V(-Mathf.Cos(t) * s * 1.25f, Mathf.Sin(t) * Mathf.Cos(a) * s, Mathf.Sin(t) * Mathf.Sin(a) * s)); } Tube(f, pts, t => s * 0.045f * Mathf.Sin(0.15f + t * 2.85f), l, 18, 5); } f.Visible = false; }
        var st = C(0.22f, 0.36f, 0.14f, 0.95f); Tube(r, new[] { V(-0.5f, 0.02f, -0.1f), V(-0.2f, 0.05f, -0.22f), V(0.1f, 0.03f, -0.24f), V(0.42f, 0.05f, -0.1f) }, _ => 0.012f, st, 24, 7); for (int i = 0; i < 10; i++) Ball(r, V(-0.48f + i * 0.1f, 0.07f + i % 3 * 0.02f, -0.2f + i % 2 * 0.12f), 0.085f, C(0.16f, 0.35f, 0.12f, 1), V(1, 0.12f, 0.9f)).RotationDegrees = V(i * 13 % 30 - 15, i * 40, 10);
    }

    static void Sprout(Node3D r)
    {
        var st = C(0.25f, 0.4f, 0.15f, 0.9f); var lf = C(0.18f, 0.4f, 0.14f, 0.95f); Tube(r, new[] { V(0, 0, 0), V(0.05f, 0.4f, 0), V(0, 0.85f, 0.03f), V(-0.14f, 1.0f, 0), V(-0.22f, 0.86f, -0.02f) }, t => 0.02f - 0.013f * t, st, 26, 9); for (int i = 0; i < 8; i++) { float a = i * 2.4f; Ball(r, V(Mathf.Cos(a) * 0.12f, 0.12f + i * 0.085f, Mathf.Sin(a) * 0.12f), 0.11f, lf, V(1.1f, 0.1f, 0.5f)).RotationDegrees = V(0, -Mathf.RadToDeg(a), 24); }
        var f = Sub(r, "Fruit0", V(-0.22f, 0.76f, -0.02f)); for (int i = 0; i < 7; i++) { float a = i * Mathf.Tau / 7; Tube(f, new[] { V(0, 0.1f, 0), V(Mathf.Cos(a) * 0.075f, 0.03f, Mathf.Sin(a) * 0.075f), V(Mathf.Cos(a) * 0.05f, -0.07f, Mathf.Sin(a) * 0.05f) }, t => 0.026f - 0.02f * t, C(0.75f, 0.6f, 0.25f, 0.8f), 12, 7); } Ball(f, V(0, 0, 0), 0.045f, C(1f, 0.85f, 0.45f, 0.5f, 0, 0.7f)); f.Visible = false;
    }

    /// <summary>A little man of boiled sweets, 38 cm: a humbug body, a butterscotch head, liquorice smile. Faces -z.</summary>
    static void CandyFigure(Node3D r)
    {
        var or = C(0.88f, 0.48f, 0.1f, 0.2f); var red = C(0.75f, 0.1f, 0.1f, 0.2f); var wh = C(0.93f, 0.9f, 0.84f, 0.25f); var gr = C(0.3f, 0.62f, 0.25f, 0.2f); BallHi(r, V(0, 0.17f, 0), 0.065f, red, V(1, 1.15f, 0.9f)); for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; var pts = new List<Vector3>(); for (int k = 0; k <= 8; k++) { float t = k / 8f * Mathf.Pi; pts.Add(V(Mathf.Sin(t) * Mathf.Cos(a + t * 0.6f) * 0.0655f, 0.17f + Mathf.Cos(t) * 0.075f, Mathf.Sin(t) * Mathf.Sin(a + t * 0.6f) * 0.059f)); } Tube(r, pts, t => 0.0085f * Mathf.Sin(0.15f + t * 2.85f), wh, 18, 6); }
        BallHi(r, V(0, 0.3f, 0), 0.062f, or, V(1.05f, 0.95f, 0.95f)); foreach (int s in new[] { -1, 1 }) { Ball(r, V(s * 0.022f, 0.312f, -0.055f), 0.0085f, Dark); Ball(r, V(s * 0.02f, 0.316f, -0.0625f), 0.0028f, wh); Ball(r, V(s * 0.087f, 0.2f, -0.008f), 0.021f, gr); Rod(r, V(s * 0.06f, 0.21f, 0), V(s * 0.082f, 0.202f, -0.004f), 0.01f, wh); Ball(r, V(s * 0.106f, 0.165f, -0.02f), 0.019f, or); Ball(r, V(s * 0.03f, 0.075f, 0), 0.026f, wh, V(1, 1.35f, 1)); Ball(r, V(s * 0.032f, 0.022f, -0.014f), 0.027f, gr, V(1, 0.75f, 1.45f)); }
        Tube(r, new[] { V(-0.022f, 0.286f, -0.0555f), V(0, 0.277f, -0.0595f), V(0.022f, 0.286f, -0.0555f) }, _ => 0.0028f, Dark, 12, 6); for (int i = 0; i < 2; i++) Ball(r, V(0, 0.19f - i * 0.036f, -0.0615f), 0.0085f, wh, V(1, 1, 0.6f)); Cyl(r, V(0, 0.362f, 0), 0.04f, 0.008f, red, null, 24); Cyl(r, V(0, 0.378f, 0), 0.026f, 0.03f, red, null, 24); Cyl(r, V(0, 0.37f, 0), 0.0268f, 0.007f, wh, null, 24);
    }

    /// <summary>A house fly 90 cm long, hanging at its own middle, facing -z: WingL and WingR beat about z.</summary>
    static void Fly(Node3D r)
    {
        var bk = C(0.075f, 0.08f, 0.09f, 0.55f); var gy = C(0.27f, 0.27f, 0.25f, 0.8f); var ab = C(0.2f, 0.18f, 0.12f, 0.6f); var eye = C(0.4f, 0.07f, 0.045f, 0.35f); BallHi(r, V(0, 0, 0), 0.16f, gy, V(0.95f, 0.92f, 1.15f)); for (int i = -1; i <= 2; i++) Tube(r, new[] { V((i - 0.5f) * 0.05f, 0.118f - Mathf.Abs(i - 0.5f) * 0.012f, -0.12f), V((i - 0.5f) * 0.06f, 0.148f - Mathf.Abs(i - 0.5f) * 0.014f, 0), V((i - 0.5f) * 0.05f, 0.118f - Mathf.Abs(i - 0.5f) * 0.012f, 0.12f) }, _ => 0.009f, bk, 12, 6);
        for (int i = 0; i < 4; i++) BallHi(r, V(0, -0.03f - i * 0.012f, 0.2f + i * 0.085f), 0.145f - i * 0.024f, i % 2 == 0 ? ab : bk, V(1, 0.88f, 0.75f)); BallHi(r, V(0, 0.0f, -0.24f), 0.1f, gy, V(1.1f, 1, 0.75f)); foreach (int s in new[] { -1, 1 }) { BallHi(r, V(s * 0.07f, 0.022f, -0.255f), 0.078f, eye, V(0.8f, 1.12f, 0.95f)); Tube(r, new[] { V(s * 0.015f, 0.04f, -0.318f), V(s * 0.03f, 0.0f, -0.35f), V(s * 0.034f, -0.03f, -0.345f) }, t => 0.007f - 0.005f * t, bk, 8, 6); }
        Tube(r, new[] { V(0, -0.06f, -0.27f), V(0, -0.14f, -0.31f), V(0, -0.2f, -0.29f) }, t => 0.024f + 0.012f * t, bk, 12, 10); Ball(r, V(0, -0.215f, -0.29f), 0.045f, C(0.3f, 0.2f, 0.15f, 0.5f), V(1.1f, 0.45f, 0.9f));
        for (int k = 0; k < 3; k++) foreach (int s in new[] { -1, 1 }) { float z = -0.09f + k * 0.085f, f = (k - 1) * 0.2f; Tube(r, new[] { V(s * 0.09f, -0.09f, z), V(s * 0.24f, 0.0f, z + f * 0.6f), V(s * 0.3f, -0.18f, z + f), V(s * 0.36f, -0.34f, z + f * 1.4f), V(s * 0.4f, -0.36f, z + f * 1.55f) }, t => 0.021f - 0.015f * t, bk, 22, 8); for (int q = 0; q < 5; q++) Rod(r, V(s * (0.25f + q * 0.022f), -0.04f - q * 0.055f, z + f * (0.65f + q * 0.13f)), V(s * (0.29f + q * 0.022f), -0.03f - q * 0.055f, z + f * (0.65f + q * 0.13f) + 0.02f), 0.0022f, bk, 0.0008f); }
        for (int i = 0; i < 46; i++) { float a = i * 2.4f, y = 1 - i / 46f, q = Mathf.Sqrt(1 - y * y); var d = V(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); var at = V(d.X * 0.15f, d.Y * 0.145f, d.Z * 0.18f); Rod(r, at, at + d * 0.045f + V(0, 0, 0.018f), 0.0026f, bk, 0.0007f); }
        var wm = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.64f, 0.6f, 0.32f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.35f }; foreach (var (nm, s) in new[] { ("WingL", -1), ("WingR", 1) }) { var w = Sub(r, nm, V(s * 0.08f, 0.1f, 0.0f)); Ball(w, V(s * 0.27f, 0.01f, 0.16f), 0.27f, wm, V(0.95f, 0.014f, 0.52f)).RotationDegrees = V(0, s * -38, 0); for (int i = 0; i < 4; i++) Tube(w, new[] { V(0, 0.012f, 0), V(s * (0.2f + i * 0.02f), 0.014f, 0.06f + i * 0.035f), V(s * (0.44f - i * 0.05f), 0.012f, 0.24f + i * 0.045f) }, t => 0.0055f - 0.004f * t, bk, 12, 5); }
    }
}
