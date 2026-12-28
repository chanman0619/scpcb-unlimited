using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>The user's first test round of 156-165 (2026-12-27): SCP-157 with a body that crawls, the flamethrower and its
/// propellant canister (SCP-165), and SCP-163's isolation suits.</summary>
public static class AnnexModels19f
{
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Metal(float k = 0.8f) => AnnexKit.Mat("metal3.jpg", new Color(k, k, k));

    // ---------------------------------------------------------------- 157

    /// <summary>A wet grey loaf with no front: folds, blunt feelers it walks on, pores. "Anim" holds what moves: "Rear", "Mid" and
    /// "Fore" (z back to front, front -z), and "F0".."F13", each feeler on its own root.</summary>
    internal static void Blob157(Node3D r)
    {
        var skin = C(0.4f, 0.39f, 0.39f, 0.4f); var dark = C(0.26f, 0.25f, 0.26f, 0.45f); var an = Sub(r, "Anim", default); an.SetMeta(AnnexRoomSync.OwnAnim, true);
        var mid = Sub(an, "Mid", V(0, 0.07f, 0)); Blob(mid, default, 0.13f, skin, V(1.02f, 0.68f, 1.05f), 157, 0.22f, 20, 28);
        var fore = Sub(an, "Fore", V(0.012f, 0.062f, -0.105f)); Blob(fore, default, 0.095f, skin, V(1.08f, 0.62f, 1.1f), 158, 0.25f, 18, 24);
        var rear = Sub(an, "Rear", V(-0.01f, 0.058f, 0.115f)); Blob(rear, default, 0.092f, skin, V(1.05f, 0.6f, 1.15f), 159, 0.25f, 18, 24); Blob(rear, V(-0.03f, 0.016f, 0.015f), 0.052f, dark, V(1.1f, 0.7f, 1), 161, 0.25f);
        var g = new Random(157);
        for (int i = 0; i < 14; i++)
        {
            int side = i % 2 == 0 ? -1 : 1, k = i / 2; float z = -0.165f + k * 0.055f, w = 0.085f + 0.035f * Mathf.Sin((k + 0.5f) / 7 * Mathf.Pi), l = 0.085f + 0.025f * (float)g.NextDouble();
            var f = Sub(an, "F" + i, V(side * w, 0.05f, z)); float fan = (k - 3) * 0.075f;   // the front ones reach ahead, the back ones trail
            Tube(f, new[] { V(-side * 0.02f, 0.004f, 0), V(side * l * 0.45f, 0.022f, fan * l), V(side * l * 0.85f, -0.018f, fan * l * 2), V(side * l, -0.044f, fan * l * 2.4f) }, t => Mathf.Lerp(0.026f, 0.008f, t), i % 3 == 0 ? dark : skin, 14, 10); Ball(f, V(side * l, -0.043f, fan * l * 2.4f), 0.0095f, dark, V(1.2f, 0.7f, 1.2f));
        }
        foreach (var (n, rad, c) in new[] { (mid, V(0.132f, 0.088f, 0.136f), 14), (rear, V(0.096f, 0.055f, 0.105f), 5) }) for (int i = 0; i < c; i++) Ball(n, Ell(default, rad, g.Next(360), 25 + g.Next(55), 1.03f), 0.005f + 0.005f * (float)g.NextDouble(), C(0.1f, 0.09f, 0.1f, 0.3f));
    }

    // ---------------------------------------------------------------- 165: the flamethrower

    static StandardMaterial3D Red => C(0.42f, 0.09f, 0.06f, 0.55f, 0.1f);

    /// <summary>A propellant canister about its middle: along z (valve to +z) or standing up (valve up).</summary>
    internal static Node3D Canister(Node3D r, Vector3 at, bool up)
    {
        var n = Sub(r, up ? "" : "Can", at); if (up) n.RotationDegrees = V(-90, 0, 0); var red = Red;
        Cyl(n, default, 0.04f, 0.15f, red, V(90, 0, 0), 36); foreach (int s in new[] { -1, 1 }) BallHi(n, V(0, 0, s * 0.075f), 0.04f, red, V(1, 1, 0.62f)); foreach (float z in new[] { -0.058f, 0.058f }) Torus(n, V(0, 0, z), 0.0405f, 0.0022f, Metal(0.45f), V(90, 0, 0));
        Cyl(n, default, 0.0406f, 0.05f, C(0.72f, 0.6f, 0.2f, 0.8f), V(90, 0, 0), 36); for (int i = 0; i < 5; i++) foreach (int s in new[] { -1, 1 }) Box(n, V(s * 0.0405f, 0.012f - i * 0.006f, 0), V(0.0014f, 0.0024f, 0.034f - i % 3 * 0.006f), Dark);
        Cyl(n, V(0, 0, 0.104f), 0.015f, 0.018f, Brass, V(90, 0, 0), 22); Cyl(n, V(0, 0, 0.119f), 0.009f, 0.016f, Brass, V(90, 0, 0), 6); Torus(n, V(0, 0, 0.11f), 0.021f, 0.0032f, Steel, V(90, 0, 0)); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3; Rod(n, V(0, 0, 0.11f), V(Mathf.Cos(a) * 0.021f, Mathf.Sin(a) * 0.021f, 0.11f), 0.0022f, Steel); }
        if (up) { Cyl(n, V(0, 0, -0.106f), 0.03f, 0.014f, Metal(0.45f), V(90, 0, 0), 30); }
        return n;
    }

    /// <summary>Barrel along -z, the top of the pistol grip at the origin. "Can" is the canister slung under it, "Needle" the pressure
    /// gauge's, "Pilot" the igniter's flame, "Trigger" the trigger (FlameGun moves them; the same model lies on the rack).</summary>
    internal static void Flamer(Node3D r)
    {
        var drab = C(0.23f, 0.25f, 0.19f, 0.8f, 0.1f); var black = C(0.055f, 0.055f, 0.06f, 0.75f); var gun = C(0.15f, 0.155f, 0.165f, 0.45f, 0.45f); var hot = C(0.2f, 0.17f, 0.24f, 0.4f, 0.55f);
        // the receiver: a pressed-steel box with a bolted lid, ribbed sides
        RBox(r, V(0, 0.045f, -0.02f), V(0.056f, 0.066f, 0.25f), 0.011f, drab); RBox(r, V(0, 0.0805f, -0.035f), V(0.042f, 0.008f, 0.19f), 0.003f, gun); foreach (int s in new[] { -1, 1 }) { foreach (float z in new[] { -0.115f, 0.045f }) BoltY(r, V(s * 0.014f, 0.0855f, z), 0.0034f, Steel); for (int i = 0; i < 4; i++) RBox(r, V(s * 0.0285f, 0.045f, -0.105f + i * 0.02f), V(0.004f, 0.044f, 0.008f), 0.0018f, drab); foreach (var (y, z) in new[] { (0.068f, 0.09f), (0.022f, 0.09f) }) BoltX(r, V(s * 0.0285f, y, z), 0.004f, Steel); }
        RBox(r, V(-0.0288f, 0.047f, 0.022f), V(0.0016f, 0.03f, 0.072f), 0.0006f, C(0.74f, 0.58f, 0.12f, 0.85f)); for (int i = 0; i < 3; i++) Box(r, V(-0.0299f, 0.055f - i * 0.008f, 0.022f), V(0.0008f, 0.0028f, 0.056f - i * 0.012f), Dark);
        // pistol grip, guard, trigger
        RBox(r, V(0, -0.045f, 0.058f), V(0.03f, 0.1f, 0.043f), 0.011f, black, V(-14, 0, 0)); for (int i = 0; i < 5; i++) RBox(r, V(0, -0.02f - i * 0.016f, 0.0515f + i * 0.004f), V(0.0318f, 0.004f, 0.036f), 0.0015f, gun, V(-14, 0, 0)); Tube(r, new[] { V(0, 0.01f, -0.022f), V(0, -0.026f, -0.018f), V(0, -0.034f, 0.012f), V(0, -0.028f, 0.038f) }, _ => 0.0032f, gun, 18, 8); var tr = Sub(r, "Trigger", V(0, 0.008f, 0.01f)); Tube(tr, new[] { V(0, 0, 0), V(0, -0.014f, 0.002f), V(0, -0.026f, -0.004f) }, t => 0.0036f - 0.001f * t, Steel, 10, 8);
        // the wand: pipe, a slotted heat shield on two clamps, the nozzle blued by its own heat
        Cyl(r, V(0, 0.05f, -0.36f), 0.0125f, 0.46f, Metal(0.6f), V(90, 0, 0), 24); Cyl(r, V(0, 0.05f, -0.335f), 0.0245f, 0.27f, gun, V(90, 0, 0), 36); for (int k = 0; k < 6; k++) for (int i = 0; i < 8; i++) { float a = (i + (k % 2) * 0.5f) * Mathf.Tau / 8; Blob(r, V(Mathf.Cos(a) * 0.0238f, 0.05f + Mathf.Sin(a) * 0.0238f, -0.235f - k * 0.04f), 0.0068f, Dark, V(1, 1, 1.5f), 0, 0, 5, 9); }
        foreach (float z in new[] { -0.2f, -0.47f }) { Torus(r, V(0, 0.05f, z), 0.025f, 0.0045f, Steel, V(90, 0, 0)); RBox(r, V(0, 0.081f, z), V(0.012f, 0.014f, 0.01f), 0.002f, Steel); }
        Cyl(r, V(0, 0.05f, -0.535f), 0.017f, 0.075f, hot, V(-90, 0, 0), 30, 0.021f); Cyl(r, V(0, 0.05f, -0.59f), 0.021f, 0.04f, hot, V(-90, 0, 0), 32, 0.028f); Torus(r, V(0, 0.05f, -0.61f), 0.027f, 0.0032f, gun, V(90, 0, 0)); Cyl(r, V(0, 0.05f, -0.6095f), 0.0235f, 0.003f, Dark, V(90, 0, 0), 28); for (int i = 0; i < 4; i++) { float a = i * Mathf.Tau / 4 + 0.78f; BallHi(r, V(Mathf.Cos(a) * 0.0245f, 0.05f + Mathf.Sin(a) * 0.0245f, -0.588f), 0.004f, Dark, V(1, 1, 1.7f)); }
        // the igniter: a thin gas line along the left to a little burner under the nozzle that never goes out
        Tube(r, new[] { V(-0.02f, 0.03f, -0.13f), V(-0.031f, 0.026f, -0.2f), V(-0.031f, 0.026f, -0.42f), V(-0.02f, 0.02f, -0.55f), V(-0.006f, 0.014f, -0.6f) }, _ => 0.0034f, Brass, 40, 10); foreach (float z in new[] { -0.26f, -0.4f }) RBox(r, V(-0.028f, 0.031f, z), V(0.012f, 0.012f, 0.007f), 0.002f, Steel); Cyl(r, V(-0.004f, 0.014f, -0.612f), 0.0062f, 0.026f, Brass, V(90, 0, 0), 18); Rod(r, V(-0.004f, 0.02f, -0.6f), V(-0.002f, 0.021f, -0.632f), 0.0012f, Steel);
        var p = Sub(r, "Pilot", V(-0.004f, 0.014f, -0.625f)); BallHi(p, V(0, 0.002f, -0.006f), 0.0062f, C(0.25f, 0.5f, 1f, 0.4f, 0, 2.4f), V(0.8f, 0.8f, 1.5f)); BallHi(p, V(0, 0.006f, -0.02f), 0.0045f, C(1f, 0.62f, 0.2f, 0.4f, 0, 2.6f), V(0.8f, 0.9f, 2.4f)); p.Visible = false;   // (lit in the hands only)
        // fuel: the canister in its cradle, a braided hose up into the back, a little bottle of pushing gas on the right
        foreach (float z in new[] { -0.125f, -0.235f }) { Torus(r, V(0, -0.032f, z), 0.0425f, 0.0036f, gun, V(90, 0, 0)); RBox(r, V(0, 0.012f, z), V(0.022f, 0.012f, 0.012f), 0.002f, gun); } RBox(r, V(0, 0.0175f, -0.18f), V(0.02f, 0.008f, 0.15f), 0.002f, gun); Canister(r, V(0, -0.032f, -0.18f), false);
        var hose = new[] { V(0, -0.032f, -0.052f), V(-0.02f, -0.034f, -0.03f), V(-0.044f, -0.012f, -0.022f), V(-0.047f, 0.024f, -0.028f), V(-0.026f, 0.03f, -0.034f) }; Tube(r, hose, _ => 0.0068f, black, 40, 14); foreach (var h in new[] { hose[0], hose[^1] }) BallHi(r, h, 0.0095f, Brass);
        Cyl(r, V(0.0425f, 0.055f, -0.03f), 0.0145f, 0.13f, C(0.4f, 0.44f, 0.42f, 0.4f, 0.4f), V(90, 0, 0), 24); foreach (int s in new[] { -1, 1 }) BallHi(r, V(0.0425f, 0.055f, -0.03f + s * 0.065f), 0.0145f, C(0.4f, 0.44f, 0.42f, 0.4f, 0.4f), V(1, 1, 0.7f)); foreach (float z in new[] { -0.07f, 0.01f }) Torus(r, V(0.0425f, 0.055f, z), 0.0148f, 0.0026f, black, V(90, 0, 0)); Cyl(r, V(0.0425f, 0.055f, 0.05f), 0.005f, 0.02f, Brass, V(90, 0, 0), 14);
        // the gauge looks back at whoever's holding it
        var g = Sub(r, "", V(0, 0.105f, 0.062f)); g.RotationDegrees = V(-18, 0, 0); Rod(r, V(0, 0.08f, 0.055f), V(0, 0.1f, 0.06f), 0.006f, Brass); Cyl(g, default, 0.0225f, 0.018f, Brass, V(90, 0, 0), 36); Torus(g, V(0, 0, 0.0095f), 0.0218f, 0.0026f, Steel, V(90, 0, 0)); Cyl(g, V(0, 0, 0.0095f), 0.0205f, 0.0012f, C(0.86f, 0.83f, 0.72f, 0.8f), V(90, 0, 0), 32);
        for (int i = 0; i <= 8; i++) { float a = Mathf.DegToRad(220 - i * 32.5f); var t = Box(g, V(Mathf.Cos(a) * 0.0165f, Mathf.Sin(a) * 0.0165f, 0.0104f), V(i % 4 == 0 ? 0.005f : 0.003f, 0.0011f, 0.0006f), i < 2 ? C(0.65f, 0.06f, 0.05f, 0.7f) : Dark); t.Rotation = V(0, 0, a); } var nd = Sub(g, "Needle", V(0, 0, 0.0112f)); Box(nd, V(0.0055f, 0, 0), V(0.0165f, 0.0014f, 0.0006f), C(0.65f, 0.06f, 0.05f, 0.7f)); Cyl(nd, default, 0.0026f, 0.0016f, Dark, V(90, 0, 0), 14); nd.RotationDegrees = V(0, 0, -40);
        // a valve wheel on the left, a sling ring at the back
        Rod(r, V(-0.028f, 0.05f, 0.085f), V(-0.04f, 0.05f, 0.085f), 0.004f, Brass); Torus(r, V(-0.041f, 0.05f, 0.085f), 0.0135f, 0.003f, Red, V(0, 0, 90)); for (int i = 0; i < 4; i++) { float a = i * Mathf.Tau / 4; Rod(r, V(-0.041f, 0.05f, 0.085f), V(-0.041f, 0.05f + Mathf.Cos(a) * 0.0135f, 0.085f + Mathf.Sin(a) * 0.0135f), 0.0018f, Red); } RBox(r, V(0, 0.045f, 0.108f), V(0.044f, 0.05f, 0.012f), 0.004f, gun); Torus(r, V(0, 0.03f, 0.122f), 0.011f, 0.0024f, Steel, V(0, 90, 0));
    }

    /// <summary>SCP-158's table: two webbing straps over whoever is on it (the table's middle at the origin, along x).</summary>
    internal static void Straps(Node3D r) { foreach (float x in new[] { -0.28f, 0.34f }) { Tube(r, new[] { V(x, 0.8f, -0.3f), V(x, 0.95f, -0.24f), V(x, 1.04f, -0.1f), V(x, 1.05f, 0.06f), V(x, 0.97f, 0.22f), V(x, 0.8f, 0.3f) }, _ => 0.012f, C(0.36f, 0.33f, 0.26f, 0.95f), 30, 8).Scale = V(1, 1, 1); RBox(r, V(x, 1.055f, -0.02f), V(0.05f, 0.012f, 0.06f), 0.003f, Steel); } }

    // ---------------------------------------------------------------- 163: isolation suits

    static ImageTexture? _suitTex;
    /// <summary>CB's hazmat suit in another make: off-white cloth, blue boots and seams, the visor as it was.</summary>
    static Texture2D? SuitTexture()
    {
        if (_suitTex != null && GodotObject.IsInstanceValid(_suitTex)) return _suitTex; var src = TextureCache.Load(GamePaths.Resolve("GFX\\items\\hazmat.jpg"))?.GetImage(); if (src == null) return null; var img = (Image)src.Duplicate(); if (img.IsCompressed()) img.Decompress(); img.Convert(Image.Format.Rgb8);
        for (int y = 0; y < img.GetHeight(); y++) for (int x = 0; x < img.GetWidth(); x++)
        {
            var c = img.GetPixel(x, y); float l = c.Luminance, sat = c.S, h = c.H; Color o = c;
            if (sat > 0.25f && h is < 0.03f or > 0.95f) o = new Color(0.1f, 0.32f, 0.6f) * (0.5f + l * 1.3f);         // the red badge: blue
            else if (sat > 0.25f && h < 0.155f) { float k = Mathf.Clamp(0.12f + l * 1.75f, 0, 1); o = new Color(0.86f, 0.9f, 0.93f) * k; }   // the orange cloth: white
            else if (sat > 0.12f && h < 0.45f) o = new Color(0.22f, 0.36f, 0.52f) * (0.35f + l * 1.7f);                  // the green boots: blue
            img.SetPixel(x, y, new Color(Mathf.Clamp(o.R, 0, 1), Mathf.Clamp(o.G, 0, 1), Mathf.Clamp(o.B, 0, 1)));
        }
        img.GenerateMipmaps(); return _suitTex = ImageTexture.CreateFromImage(img);
    }
    /// <summary>Two of them on a rail, with their air lines and a shelf of spare visors above. Back at z 0, facing -z, about 1.7 m wide.</summary>
    internal static void Suits163(Node3D r)
    {
        RBox(r, V(0, 1.98f, -0.012f), V(1.76f, 0.1f, 0.022f), 0.005f, Metal(0.75f)); RBox(r, V(0, 2.06f, -0.17f), V(1.76f, 0.022f, 0.32f), 0.005f, Metal(0.85f)); foreach (int s in new[] { -1, 1 }) { Rod(r, V(s * 0.8f, 1.95f, -0.02f), V(s * 0.8f, 2.045f, -0.28f), 0.009f, Steel); Rod(r, V(s * 0.84f, 1.98f, -0.02f), V(s * 0.84f, 1.98f, -0.3f), 0.011f, Steel); } Rod(r, V(-0.84f, 1.98f, -0.3f), V(0.84f, 1.98f, -0.3f), 0.012f, Steel);
        var tex = SuitTexture(); var cloth = new StandardMaterial3D { AlbedoTexture = tex, Roughness = 0.85f, MetallicSpecular = 0.2f };
        foreach (int s in new[] { -1, 1 })
        {
            var n = Sub(r, s < 0 ? "SuitA" : "SuitB", V(s * 0.41f, 0.13f, -0.31f)); if (ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\items\\hazmat.b3d")) is { } m) { m.Scale = Vector3.One * 0.0228f; m.RotationDegrees = V(0, 180, 0); n.AddChild(m); void Dress(Node q) { if (q is MeshInstance3D mi) mi.MaterialOverride = cloth; foreach (var c in q.GetChildren()) Dress(c); } Dress(m); }
            Tube(r, new[] { V(s * 0.41f, 1.98f, -0.3f), V(s * 0.41f, 2.0f, -0.285f), V(s * 0.41f, 1.97f, -0.265f), V(s * 0.41f, 1.84f, -0.28f) }, _ => 0.005f, Steel, 16, 8);
            // its air line: from the pack, down, and up to the coupling on the wall between them
            Tube(r, new[] { V(s * 0.3f, 1.25f, -0.1f), V(s * 0.2f, 0.95f, -0.12f), V(s * 0.1f, 0.85f, -0.1f), V(s * 0.05f, 1.05f, -0.07f), V(s * 0.05f, 1.3f, -0.05f) }, _ => 0.013f, C(0.16f, 0.3f, 0.48f, 0.7f), 40, 12); Cyl(r, V(s * 0.05f, 1.33f, -0.05f), 0.018f, 0.06f, Brass, null, 20);
        }
        RBox(r, V(0, 1.42f, -0.03f), V(0.2f, 0.14f, 0.055f), 0.008f, Metal(0.7f)); RBox(r, V(0, 1.44f, -0.059f), V(0.12f, 0.05f, 0.004f), 0.001f, C(0.13f, 0.3f, 0.52f, 0.8f)); Lines(r, V(-0.05f, 1.452f, -0.0615f), 0.1f, 2, 0.018f, Enamel, 3, 0.0012f);
        for (int i = 0; i < 4; i++) { var h = Sub(r, "", V(-0.6f + i * 0.4f, 2.071f, -0.17f)); Tube(h, new[] { V(-0.11f, 0.055f, 0.05f), V(-0.09f, 0.055f, -0.06f), V(0, 0.055f, -0.1f), V(0.09f, 0.055f, -0.06f), V(0.11f, 0.055f, 0.05f) }, _ => 0.011f, C(0.86f, 0.9f, 0.93f, 0.8f), 30, 8).Scale = V(1, 1, 1); Tube(h, new[] { V(-0.1f, 0.05f, 0.03f), V(-0.082f, 0.05f, -0.062f), V(0, 0.05f, -0.097f), V(0.082f, 0.05f, -0.062f), V(0.1f, 0.05f, 0.03f) }, _ => 0.045f, C(0.1f, 0.13f, 0.15f, 0.2f), 30, 12).Scale = V(1, 1, 0.98f); }
    }
    static StandardMaterial3D Enamel => C(0.82f, 0.83f, 0.8f, 0.8f);
}
