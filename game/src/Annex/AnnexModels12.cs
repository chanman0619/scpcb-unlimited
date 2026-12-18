using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-091 .. SCP-099's annex modules and items (metres, y up; items lie along z; furniture faces -z).</summary>
public static class AnnexModels12
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "locker091": Locker091(r); return true;
            case "tissue091": Tissue091(r); return true;
            case "padlock091": Padlock091(r); return true;
            case "amnestic091": Amnestic091(r); return true;
            case "comic095": Comic095(r); return true;
            case "scanner095": Scanner095(r); return true;
            case "cork095": Cork095(r); return true;
            case "case099": Case099(r); return true;
            case "painting099": Painting099(r); return true;
            case "frame099": Frame099(r); return true;
            case "eye099": Eye099(r); return true;
            case "crab098": Crab098(r); return true;
            case "bucket098": Bucket098(r); return true;
            case "nest098": Nest098(r); return true;
            case "hatch098": Hatch098(r); return true;
            case "clicker098": Clicker098(r); return true;
            case "fish098": Fish098(r); return true;
            case "pumpkin097": Pumpkin097(r); return true;
            case "figure097": Figure097(r); return true;
            case "boiler097": Boiler097(r); return true;
            case "cutting097": Cutting097(r); return true;
            case "spray097": Spray097(r); return true;
            case "sphere094": Sphere094(r); return true;
            case "anchor094": Anchor094(r); return true;
            case "o5panel094": O5Panel094(r); return true;
            case "rack094": Rack094(r); return true;
        }
        return AnnexModels12b.Make(name, r);
    }

    // shared matte materials
    static StandardMaterial3D? _steel, _dark, _chrome, _wood, _paper;
    internal static StandardMaterial3D Steel => _steel ??= Solid(new Color(0.55f, 0.58f, 0.62f), 0.6f, 0.15f);
    internal static StandardMaterial3D Dark => _dark ??= Solid(new Color(0.09f, 0.09f, 0.1f), 0.6f, 0.1f);
    internal static StandardMaterial3D Chrome => _chrome ??= Solid(new Color(0.75f, 0.76f, 0.78f), 0.35f, 0.6f);
    internal static StandardMaterial3D Wood => _wood ??= AnnexKit.Mat("wood.jpg");
    internal static StandardMaterial3D Paper => _paper ??= Solid(new Color(0.92f, 0.9f, 0.84f), 0.9f);

    // ------------------------------------------------------------------ SCP-091

    /// <summary>A locker whose door (child "Door", hinged on its left edge at x -0.45) swings open about y. Shelf at 1.35 m.
    /// Front at z -0.28.</summary>
    static void Locker091(Node3D r)
    {
        var steel = Solid(new Color(0.5f, 0.55f, 0.52f), 0.62f, 0.15f);
        // carcass: back, sides, top, bottom (open front)
        Box(r, new Vector3(0, 1.0f, 0.265f), new Vector3(0.9f, 2.0f, 0.02f), steel);
        Box(r, new Vector3(-0.44f, 1.0f, 0), new Vector3(0.02f, 2.0f, 0.55f), steel);
        Box(r, new Vector3(0.44f, 1.0f, 0), new Vector3(0.02f, 2.0f, 0.55f), steel);
        Box(r, new Vector3(0, 1.99f, 0), new Vector3(0.86f, 0.02f, 0.53f), steel);
        Box(r, new Vector3(0, 0.07f, 0), new Vector3(0.86f, 0.02f, 0.53f), steel);
        Box(r, new Vector3(0, 0.03f, 0), new Vector3(0.92f, 0.06f, 0.57f), Dark);
        Box(r, new Vector3(0, 1.35f, 0.01f), new Vector3(0.86f, 0.015f, 0.5f), steel);   // shelf
        // the door, pivot on the left edge
        var door = new Node3D { Name = "Door", Position = new Vector3(-0.45f, 0, -0.275f) };
        r.AddChild(door);
        Box(door, new Vector3(0.45f, 1.02f, 0), new Vector3(0.88f, 1.9f, 0.015f), steel);
        for (int i = 0; i < 5; i++) Box(door, new Vector3(0.45f, 1.75f - i * 0.04f, -0.009f), new Vector3(0.5f, 0.012f, 0.004f), Dark);
        Box(door, new Vector3(0.8f, 1.05f, -0.018f), new Vector3(0.03f, 0.16f, 0.02f), Chrome);   // handle
        Box(door, new Vector3(0.8f, 1.2f, -0.012f), new Vector3(0.05f, 0.03f, 0.01f), Chrome);    // hasp
        Box(door, new Vector3(0.45f, 1.55f, -0.0085f), new Vector3(0.12f, 0.05f, 0.002f), Solid(new Color(0.9f, 0.88f, 0.8f), 0.9f));   // number card
    }

    /// <summary>SCP-091: a 1970s tissue box, faded floral print, one tissue standing out of the slot.</summary>
    static void Tissue091(Node3D r)
    {
        var card = Solid(new Color(0.86f, 0.78f, 0.64f), 0.85f);
        Box(r, new Vector3(0, 0.06f, 0), new Vector3(0.24f, 0.12f, 0.12f), card);
        var rng = new Random(91);
        var petals = new[] { new Color(0.72f, 0.42f, 0.32f), new Color(0.55f, 0.6f, 0.3f), new Color(0.8f, 0.62f, 0.3f) };
        for (int i = 0; i < 14; i++)
        {
            var c = Solid(petals[i % 3], 0.85f);
            float x = -0.1f + (float)rng.NextDouble() * 0.2f, y = 0.02f + (float)rng.NextDouble() * 0.08f;
            Box(r, new Vector3(x, y, -0.0615f), new Vector3(0.022f, 0.022f, 0.002f), c, new Vector3(0, 0, (float)rng.NextDouble() * 90));
            Box(r, new Vector3(x, y, 0.0615f), new Vector3(0.022f, 0.022f, 0.002f), c, new Vector3(0, 0, (float)rng.NextDouble() * 90));
        }
        Box(r, new Vector3(0, 0.1205f, 0), new Vector3(0.14f, 0.002f, 0.05f), Solid(new Color(0.3f, 0.25f, 0.2f), 0.9f));   // the slot
        var tissue = Solid(new Color(0.97f, 0.96f, 0.95f), 0.95f);
        Box(r, new Vector3(0, 0.155f, 0), new Vector3(0.09f, 0.07f, 0.003f), tissue, new Vector3(0, 8, 6));
        Box(r, new Vector3(0.025f, 0.185f, 0.01f), new Vector3(0.05f, 0.03f, 0.003f), tissue, new Vector3(30, 20, -18));
    }

    /// <summary>A brass combination padlock (three dials), shackle up, body hanging toward -z.</summary>
    static void Padlock091(Node3D r)
    {
        var brass = Solid(new Color(0.7f, 0.55f, 0.25f), 0.45f, 0.5f);
        Box(r, new Vector3(0, -0.035f, -0.01f), new Vector3(0.05f, 0.05f, 0.018f), brass);
        Torus(r, new Vector3(0, 0.0f, -0.01f), 0.016f, 0.004f, Chrome, new Vector3(0, 0, 0));
        for (int i = 0; i < 3; i++) Cyl(r, new Vector3(-0.014f + i * 0.014f, -0.045f, -0.021f), 0.006f, 0.012f, Dark, new Vector3(0, 0, 90), 12);
    }

    /// <summary>A white wall cabinet, red cross, "AMNESTICS CLASS-B" band, small window of ampoule racks. Back at z 0, front at -0.2.</summary>
    static void Amnestic091(Node3D r)
    {
        var white = Solid(new Color(0.88f, 0.89f, 0.9f), 0.6f);
        Box(r, new Vector3(0, 0, -0.1f), new Vector3(0.6f, 0.8f, 0.2f), white);
        var red = Solid(new Color(0.7f, 0.08f, 0.08f), 0.6f);
        Box(r, new Vector3(-0.12f, 0.15f, -0.2025f), new Vector3(0.14f, 0.04f, 0.003f), red);
        Box(r, new Vector3(-0.12f, 0.15f, -0.2025f), new Vector3(0.04f, 0.14f, 0.003f), red);
        Box(r, new Vector3(0, -0.26f, -0.2025f), new Vector3(0.56f, 0.07f, 0.003f), Solid(new Color(0.95f, 0.75f, 0.1f), 0.7f));
        Box(r, new Vector3(0.14f, 0.1f, -0.2025f), new Vector3(0.2f, 0.36f, 0.003f), Glass);
        for (int row = 0; row < 3; row++)
            for (int k = 0; k < 5; k++)
                Cyl(r, new Vector3(0.07f + k * 0.035f, -0.03f + row * 0.11f, -0.17f), 0.007f, 0.06f, Solid(new Color(0.5f, 0.75f, 0.9f), 0.2f), null, 8);
        Box(r, new Vector3(0.27f, 0.0f, -0.205f), new Vector3(0.015f, 0.1f, 0.01f), Chrome);
    }

    // ------------------------------------------------------------------ SCP-095

    /// <summary>A 1932 comic in a clear archival sleeve, lying flat (cover up, top toward -z).</summary>
    static void Comic095(Node3D r)
    {
        Box(r, new Vector3(0, 0.002f, 0), new Vector3(0.18f, 0.004f, 0.26f), Paper);
        Box(r, new Vector3(0, 0.0045f, -0.1f), new Vector3(0.17f, 0.001f, 0.05f), Solid(new Color(0.85f, 0.15f, 0.1f), 0.8f));     // the masthead
        Box(r, new Vector3(0, 0.0045f, 0.03f), new Vector3(0.15f, 0.001f, 0.17f), Solid(new Color(0.2f, 0.35f, 0.7f), 0.8f));      // the cover art: space blue
        Box(r, new Vector3(0.02f, 0.005f, 0.04f), new Vector3(0.05f, 0.001f, 0.1f), Solid(new Color(0.95f, 0.8f, 0.2f), 0.8f));    // the hero, yellow suit
        Box(r, new Vector3(0, 0.006f, 0), new Vector3(0.19f, 0.001f, 0.27f), Solid(new Color(0.9f, 0.92f, 0.95f, 0.18f), 0.1f)); // the sleeve
    }

    /// <summary>A flatbed scanner, lid propped open toward +z. Base at y 0.</summary>
    static void Scanner095(Node3D r)
    {
        var grey = Solid(new Color(0.78f, 0.78f, 0.76f), 0.6f);
        Box(r, new Vector3(0, 0.035f, 0), new Vector3(0.48f, 0.07f, 0.34f), grey);
        Box(r, new Vector3(0, 0.0705f, -0.01f), new Vector3(0.42f, 0.002f, 0.28f), Glass);
        Box(r, new Vector3(0, 0.19f, 0.2f), new Vector3(0.48f, 0.3f, 0.02f), grey, new Vector3(-20, 0, 0));
        Box(r, new Vector3(0.19f, 0.071f, -0.155f), new Vector3(0.04f, 0.004f, 0.015f), Solid(new Color(0.2f, 0.8f, 0.3f), 0.3f, 0, 0.8f));
    }

    /// <summary>A corkboard in a wooden frame (back at z 0, face toward -z), pinned with index cards round where the list plate goes.</summary>
    static void Cork095(Node3D r)
    {
        Box(r, new Vector3(0, 0, -0.008f), new Vector3(1.3f, 0.95f, 0.016f), Solid(new Color(0.62f, 0.45f, 0.28f), 0.95f));
        foreach (var (c, s) in new[] { (new Vector3(0, 0.485f, -0.012f), new Vector3(1.36f, 0.03f, 0.024f)), (new Vector3(0, -0.485f, -0.012f), new Vector3(1.36f, 0.03f, 0.024f)),
                                       (new Vector3(-0.665f, 0, -0.012f), new Vector3(0.03f, 1.0f, 0.024f)), (new Vector3(0.665f, 0, -0.012f), new Vector3(0.03f, 1.0f, 0.024f)) })
            Box(r, c, s, Wood);
        var rng = new Random(95);
        for (int i = 0; i < 6; i++)
        {
            float x = i < 3 ? -0.58f : 0.58f, y = 0.3f - (i % 3) * 0.3f;
            Box(r, new Vector3(x, y, -0.0175f), new Vector3(0.1f, 0.14f, 0.002f), Solid(i % 2 == 0 ? new Color(0.93f, 0.9f, 0.8f) : new Color(0.95f, 0.85f, 0.5f), 0.9f), new Vector3(0, 0, (float)rng.NextDouble() * 10 - 5));
            Ball(r, new Vector3(x, y + 0.06f, -0.02f), 0.006f, Solid(new Color(0.8f, 0.1f, 0.1f), 0.4f));
        }
    }

    // ------------------------------------------------------------------ SCP-099 (front toward +z)

    /// <summary>The fireproof display case: a dark steel box, back at z 0, glass front at +0.14.</summary>
    static void Case099(Node3D r)
    {
        var steel = Solid(new Color(0.2f, 0.21f, 0.22f), 0.55f, 0.3f);
        Box(r, new Vector3(0, 0, 0.01f), new Vector3(0.95f, 0.8f, 0.02f), steel);
        Box(r, new Vector3(0, 0.39f, 0.075f), new Vector3(0.95f, 0.04f, 0.13f), steel);
        Box(r, new Vector3(0, -0.39f, 0.075f), new Vector3(0.95f, 0.04f, 0.13f), steel);
        Box(r, new Vector3(-0.465f, 0, 0.075f), new Vector3(0.04f, 0.74f, 0.13f), steel);
        Box(r, new Vector3(0.465f, 0, 0.075f), new Vector3(0.04f, 0.74f, 0.13f), steel);
        Box(r, new Vector3(0, 0, 0.142f), new Vector3(0.9f, 0.74f, 0.004f), Glass);
        Box(r, new Vector3(0.4f, -0.35f, 0.145f), new Vector3(0.05f, 0.025f, 0.004f), Solid(new Color(0.5f, 0.05f, 0.04f), 0.3f, 0, 0.5f));   // the dead lock light
    }

    /// <summary>SCP-099 (our own image, user 2026-12-18: "model scp-099 more"): the oil still-life painted by
    /// tools/annex_assets/painting099.py on a 0.72 x 0.54 m canvas (face at z 0.03), in a carved gilt frame with corner rosettes
    /// and a blank cartouche. The eye on the canvas is painted without its iris: the "Iris" child (at <see cref="Eye099At"/>) is a
    /// disc that the module slides to follow the viewer.</summary>
    public static readonly Vector3 Eye099At = new((0.53f - 0.5f) * 0.72f, (0.5f - 0.47f) * 0.54f, 0.0315f);
    static void Painting099(Node3D r)
    {
        var gilt = Solid(new Color(0.62f, 0.48f, 0.2f), 0.4f, 0.55f);
        var giltDark = Solid(new Color(0.4f, 0.3f, 0.12f), 0.5f, 0.5f);
        Box(r, new Vector3(0, 0, 0.01f), new Vector3(0.74f, 0.56f, 0.02f), Solid(new Color(0.12f, 0.1f, 0.08f), 0.9f));   // the stretcher and backing
        var canvas = Tex("painting099.png", 1f, 0.55f);
        Inst(new QuadMesh { Size = new Vector2(0.72f, 0.54f) }, canvas, r, new Vector3(0, 0, 0.03f));
        // the moulding: a broad outer band, a raised bead, a dark inner slip next to the canvas
        float ow = 0.86f, oh = 0.68f, band = 0.065f;
        foreach (var (c, sz) in new[] { (new Vector3(0, oh / 2 - band / 2, 0.025f), new Vector3(ow, band, 0.05f)), (new Vector3(0, -oh / 2 + band / 2, 0.025f), new Vector3(ow, band, 0.05f)),
                                         (new Vector3(-ow / 2 + band / 2, 0, 0.025f), new Vector3(band, oh - 2 * band - 0.002f, 0.05f)), (new Vector3(ow / 2 - band / 2, 0, 0.025f), new Vector3(band, oh - 2 * band - 0.002f, 0.05f)) })
            Box(r, c, sz, gilt);
        float iw = ow - 2 * band, ih = oh - 2 * band;
        foreach (var (c, sz) in new[] { (new Vector3(0, ih / 2 + 0.008f, 0.055f), new Vector3(iw + 0.03f, 0.016f, 0.012f)), (new Vector3(0, -ih / 2 - 0.008f, 0.055f), new Vector3(iw + 0.03f, 0.016f, 0.012f)),
                                         (new Vector3(-iw / 2 - 0.008f, 0, 0.055f), new Vector3(0.016f, ih - 0.002f, 0.012f)), (new Vector3(iw / 2 + 0.008f, 0, 0.055f), new Vector3(0.016f, ih - 0.002f, 0.012f)) })
            Box(r, c, sz, gilt);   // the bead
        foreach (var (c, sz) in new[] { (new Vector3(0, ih / 2 - 0.005f, 0.036f), new Vector3(iw, 0.01f, 0.01f)), (new Vector3(0, -ih / 2 + 0.005f, 0.036f), new Vector3(iw, 0.01f, 0.01f)),
                                         (new Vector3(-iw / 2 + 0.005f, 0, 0.036f), new Vector3(0.01f, ih - 0.022f, 0.01f)), (new Vector3(iw / 2 - 0.005f, 0, 0.036f), new Vector3(0.01f, ih - 0.022f, 0.01f)) })
            Box(r, c, sz, giltDark);   // the slip
        foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
        {
            Ball(r, new Vector3(sx * (ow / 2 - band / 2), sy * (oh / 2 - band / 2), 0.056f), 0.026f, gilt, new Vector3(1, 1, 0.45f));   // rosettes
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.Tau / 6;
                Ball(r, new Vector3(sx * (ow / 2 - band / 2) + Mathf.Cos(a) * 0.024f, sy * (oh / 2 - band / 2) + Mathf.Sin(a) * 0.024f, 0.052f), 0.011f, giltDark, new Vector3(1, 1, 0.5f));
            }
        }
        // scrollwork along each band: small raised lozenges
        for (int k = -3; k <= 3; k++)
            foreach (int sy in new[] { -1, 1 }) Box(r, new Vector3(k * 0.1f, sy * (oh / 2 - band / 2), 0.0505f), new Vector3(0.05f, 0.018f, 0.004f), giltDark, new Vector3(0, 0, 45));
        Box(r, new Vector3(0, -oh / 2 + band / 2, 0.0525f), new Vector3(0.14f, 0.034f, 0.006f), Solid(new Color(0.75f, 0.62f, 0.3f), 0.3f, 0.6f));   // the blank cartouche
        // the iris and pupil, a wet highlight: slid about by the module so the eye follows you
        var iris = new Node3D { Name = "Iris", Position = Eye099At };
        r.AddChild(iris);
        Cyl(iris, Vector3.Zero, 0.021f, 0.001f, Solid(new Color(0.27f, 0.42f, 0.33f), 0.5f), new Vector3(90, 0, 0), 24);
        Cyl(iris, new Vector3(0, 0, 0.0004f), 0.015f, 0.001f, Solid(new Color(0.36f, 0.5f, 0.3f), 0.5f), new Vector3(90, 0, 0), 24);
        Cyl(iris, new Vector3(0, 0, 0.0008f), 0.0085f, 0.001f, Solid(new Color(0.02f, 0.02f, 0.02f), 0.3f), new Vector3(90, 0, 0), 20);
        Ball(iris, new Vector3(-0.007f, 0.007f, 0.0014f), 0.0028f, Solid(new Color(1, 1, 1), 0.1f, 0, 0.8f), new Vector3(1, 1, 0.3f));
    }

    /// <summary>A wrapped canvas (brown paper, string), 0.8 x 1.2 m, standing on edge.</summary>
    static void Frame099(Node3D r)
    {
        Box(r, Vector3.Zero, new Vector3(0.8f, 1.2f, 0.05f), Solid(new Color(0.6f, 0.47f, 0.3f), 0.95f), new Vector3(-8, 0, 0));
        Box(r, new Vector3(0, 0, 0), new Vector3(0.81f, 0.01f, 0.06f), Solid(new Color(0.85f, 0.8f, 0.65f), 0.9f), new Vector3(-8, 0, 0));
    }

    /// <summary>An eye opening on a surface, facing +z (user 2026-12-18: "a better model"): a creased, fleshy patch round a
    /// dark socket, an almond white with red veins, the "Iris" (iris rings, pupil, a wet highlight; it turns to look), and
    /// curved lids with lashes ("LidTop"/"LidBottom", scaled open from 1 = shut to ~0.05 = open).</summary>
    static void Eye099(Node3D r)
    {
        const float R = 0.06f;
        var flesh = Solid(new Color(0.58f, 0.4f, 0.34f), 0.75f);
        var fleshDark = Solid(new Color(0.38f, 0.22f, 0.2f), 0.8f);
        var lash = Solid(new Color(0.06f, 0.04f, 0.03f), 0.7f);
        Ball(r, new Vector3(0, 0, -0.008f), R * 1.6f, flesh, new Vector3(1.4f, 0.95f, 0.12f));                 // the skin patch
        Ball(r, new Vector3(0, R * 0.95f, -0.002f), R * 1.05f, flesh, new Vector3(1.35f, 0.35f, 0.22f));        // the brow fold
        Ball(r, new Vector3(0, -R * 0.95f, -0.003f), R * 0.95f, flesh, new Vector3(1.3f, 0.3f, 0.2f));          // the bag under it
        Ball(r, new Vector3(0, 0, 0.0f), R * 1.12f, fleshDark, new Vector3(1.45f, 0.78f, 0.2f));               // the socket rim
        Ball(r, Vector3.Zero, R, Solid(new Color(0.93f, 0.89f, 0.84f), 0.25f), new Vector3(1.4f, 0.7f, 0.35f)); // the white
        Ball(r, new Vector3(-R * 1.3f, -R * 0.05f, R * 0.12f), R * 0.12f, Solid(new Color(0.85f, 0.45f, 0.45f), 0.4f), new Vector3(1, 1.3f, 0.6f));   // the inner corner
        // veins across the white, drawn on its surface from the corners
        var vein = Solid(new Color(0.7f, 0.1f, 0.1f), 0.5f);
        var rng = new Random(9909);
        Vector3 OnWhite(float x, float y)
        {
            float q = 1 - (x / (1.4f * R)) * (x / (1.4f * R)) - (y / (0.7f * R)) * (y / (0.7f * R));
            return new Vector3(x, y, 0.35f * R * Mathf.Sqrt(Mathf.Max(0.02f, q)) + 0.0008f);
        }
        for (int k = 0; k < 7; k++)
        {
            float side = k % 2 == 0 ? 1 : -1, y = ((float)rng.NextDouble() - 0.5f) * R * 0.6f;
            var pts = new System.Collections.Generic.List<Vector3>();
            for (int s = 0; s < 6; s++) { float x = side * R * (1.3f - s * 0.11f); y += ((float)rng.NextDouble() - 0.5f) * R * 0.12f; pts.Add(OnWhite(x, y)); }
            Tube(r, pts, t => 0.0012f * (1 - t * 0.6f), vein, 10, 4);
        }
        var iris = new Node3D { Name = "Iris", Position = new Vector3(0, 0, 0.0f) };
        r.AddChild(iris);
        Cyl(iris, new Vector3(0, 0, 0.0185f), R * 0.44f, 0.003f, Solid(new Color(0.25f, 0.38f, 0.3f), 0.35f), new Vector3(90, 0, 0), 24);
        Cyl(iris, new Vector3(0, 0, 0.0197f), R * 0.3f, 0.002f, Solid(new Color(0.42f, 0.5f, 0.28f), 0.35f), new Vector3(90, 0, 0), 24);
        for (int k = 0; k < 12; k++)   // striations
        {
            float a = k * Mathf.Tau / 12;
            Box(iris, new Vector3(Mathf.Cos(a) * R * 0.3f, Mathf.Sin(a) * R * 0.3f, 0.0204f), new Vector3(R * 0.2f, 0.0012f, 0.0006f), Solid(new Color(0.15f, 0.25f, 0.18f), 0.4f), new Vector3(0, 0, Mathf.RadToDeg(a)));
        }
        Cyl(iris, new Vector3(0, 0, 0.0212f), R * 0.17f, 0.002f, Solid(new Color(0.01f, 0.01f, 0.01f), 0.2f), new Vector3(90, 0, 0), 18);
        Ball(iris, new Vector3(-R * 0.12f, R * 0.12f, 0.0225f), R * 0.05f, Solid(new Color(1, 1, 1), 0.05f, 0, 0.9f), new Vector3(1, 1, 0.3f));
        // the lids: curved shells closing to the middle, lashes on their edges
        foreach (int sy in new[] { 1, -1 })
        {
            var lid = new Node3D { Name = sy > 0 ? "LidTop" : "LidBottom", Position = new Vector3(0, sy * R * 0.75f, 0.024f) };
            r.AddChild(lid);
            Ball(lid, new Vector3(0, -sy * R * 0.375f, 0), R * 1.0f, flesh, new Vector3(1.45f, 0.4f, 0.3f));
            Box(lid, new Vector3(0, -sy * R * 0.74f, 0.012f), new Vector3(R * 2.4f, R * 0.04f, 0.004f), fleshDark);   // the lid margin
            int n = sy > 0 ? 14 : 9;
            for (int k = 0; k < n; k++)
            {
                float a = -1 + 2f * k / (n - 1);
                var at = new Vector3(a * R * 1.15f, -sy * R * (0.74f - 0.1f * a * a), 0.013f);
                Cyl(lid, at + new Vector3(a * 0.003f, -sy * 0.006f, 0.004f), 0.0008f, sy > 0 ? 0.014f : 0.008f, lash, new Vector3(sy > 0 ? -35 : 35, 0, a * 25), 4, 0.0003f);
            }
        }
    }

    // ------------------------------------------------------------------ SCP-098

    /// <summary>SCP-098, rigged for its scuttle (user 2026-12-18: "model scp-098 more and give them a better movement animation"):
    /// a ridged, spined carapace ("Body", with eyes on stalks and mouthparts), eight jointed legs each on its own hip pivot
    /// ("Leg{L|R}{0-3}": a shell thigh, a blade shin), and two claw arms ("ClawL"/"ClawR") whose long serrated blades hinge open
    /// ("Blade"). Faces -z, ~0.55 m across the legs.</summary>
    static void Crab098(Node3D r)
    {
        var shell = Solid(new Color(0.42f, 0.2f, 0.14f), 0.55f);
        var shellHi = Solid(new Color(0.55f, 0.3f, 0.2f), 0.5f);
        var blade = Solid(new Color(0.66f, 0.68f, 0.7f), 0.3f, 0.6f);
        var leg = Solid(new Color(0.5f, 0.26f, 0.17f), 0.6f);
        var black = Solid(new Color(0.04f, 0.04f, 0.04f), 0.25f);
        var body = new Node3D { Name = "Body" };
        r.AddChild(body);
        Ball(body, new Vector3(0, 0.07f, 0), 0.12f, shell, new Vector3(1.15f, 0.45f, 0.85f));
        Ball(body, new Vector3(0, 0.087f, 0.012f), 0.08f, shellHi, new Vector3(1.2f, 0.42f, 0.8f));
        foreach (var (x, z) in new[] { (-0.05f, 0.02f), (0.05f, 0.02f), (0f, -0.03f), (-0.03f, 0.06f), (0.03f, 0.06f) }) Ball(body, new Vector3(x, 0.112f, z), 0.016f, shellHi, new Vector3(1, 0.5f, 1));   // ridges
        for (int k = 0; k < 7; k++)   // spines round the front rim
        {
            float a = Mathf.Pi + 0.35f + k * (Mathf.Pi - 0.7f) / 6;
            var at = new Vector3(Mathf.Cos(a) * 0.13f, 0.075f, Mathf.Sin(a) * 0.1f);
            Cyl(body, at + new Vector3(Mathf.Cos(a) * 0.012f, 0, Mathf.Sin(a) * 0.012f), 0.008f, 0.03f, shell, new Vector3(Mathf.Sin(a) * 80, 0, -Mathf.Cos(a) * 80), 6, 0.001f);
        }
        Ball(body, new Vector3(0, 0.04f, 0.0f), 0.1f, Solid(new Color(0.75f, 0.6f, 0.45f), 0.7f), new Vector3(1.05f, 0.3f, 0.75f));   // the pale underside
        foreach (int sx in new[] { -1, 1 })
        {
            Cyl(body, new Vector3(sx * 0.03f, 0.115f, -0.08f), 0.006f, 0.04f, shell, new Vector3(-20, 0, sx * -15), 6);   // eye stalk
            Ball(body, new Vector3(sx * 0.036f, 0.137f, -0.087f), 0.011f, black);
            Cyl(body, new Vector3(sx * 0.012f, 0.05f, -0.1f), 0.006f, 0.025f, shellHi, new Vector3(70, 0, 0), 6, 0.002f);   // mouthparts
        }
        foreach (int sx in new[] { -1, 1 })
        {
            for (int i = 0; i < 4; i++)
            {
                float z = -0.05f + i * 0.04f, fan = (i - 1.5f);
                var hip = new Node3D { Name = $"Leg{(sx < 0 ? "L" : "R")}{i}", Position = new Vector3(sx * 0.1f, 0.06f, z) };
                r.AddChild(hip);
                var knee = new Vector3(sx * 0.1f, 0.05f, fan * 0.03f);
                var tip = new Vector3(sx * 0.17f, -0.058f, fan * 0.055f);
                Tube(hip, new[] { Vector3.Zero, knee }, t => 0.013f * (1 - t * 0.2f), leg, 4, 6);
                Ball(hip, knee, 0.012f, shell);
                Tube(hip, new[] { knee, (knee + tip) / 2 + new Vector3(sx * 0.01f, 0.01f, 0), tip }, t => 0.011f * (1 - t * 0.9f), blade, 6, 6);
            }
            // the claw arm: shoulder pivot, forearm, a long curved serrated blade on a hinge
            var claw = new Node3D { Name = sx < 0 ? "ClawL" : "ClawR", Position = new Vector3(sx * 0.08f, 0.07f, -0.08f) };
            r.AddChild(claw);
            var el = new Vector3(sx * 0.07f, 0.05f, -0.08f);
            Tube(claw, new[] { Vector3.Zero, el }, t => 0.02f * (1 - t * 0.2f), shell, 4, 8);
            Ball(claw, el, 0.022f, shellHi, new Vector3(1, 0.8f, 1.2f));
            Box(claw, el + new Vector3(sx * 0.005f, -0.008f, -0.04f), new Vector3(0.022f, 0.02f, 0.07f), shell);   // the fixed jaw
            var hinge = new Node3D { Name = "Blade", Position = el + new Vector3(0, 0.01f, -0.01f) };
            claw.AddChild(hinge);
            var b0 = Vector3.Zero; var b1 = new Vector3(sx * 0.02f, 0.05f, -0.06f); var b2 = new Vector3(-sx * 0.04f, 0.02f, -0.15f);
            Tube(hinge, new[] { b0, b1, b2 }, t => 0.016f * (1 - t * 0.85f), blade, 8, 6);
            for (int k = 1; k < 5; k++)   // serrations along the inner edge
            {
                var p = k < 3 ? b0.Lerp(b1, k / 3f) : b1.Lerp(b2, (k - 2) / 3f);
                Cyl(hinge, p + new Vector3(sx * -0.008f, -0.012f, 0), 0.004f, 0.016f, blade, new Vector3(0, 0, sx * 30), 4, 0.0005f);
            }
        }
    }

    /// <summary>A galvanised bucket of fish on the floor.</summary>
    static void Bucket098(Node3D r)
    {
        var zinc = Solid(new Color(0.6f, 0.62f, 0.62f), 0.5f, 0.4f);
        Cyl(r, new Vector3(0, 0.15f, 0), 0.15f, 0.3f, zinc, null, 20, 0.17f);
        Cyl(r, new Vector3(0, 0.27f, 0), 0.155f, 0.01f, Solid(new Color(0.25f, 0.3f, 0.3f), 0.2f), null, 20);   // ice water
        Torus(r, new Vector3(0, 0.3f, 0), 0.165f, 0.006f, zinc);
    }

    /// <summary>A driftwood nest: crossed bleached logs over a scraped hollow, shell bits round it.</summary>
    static void Nest098(Node3D r)
    {
        var drift = Solid(new Color(0.62f, 0.58f, 0.5f), 0.9f);
        var rng = new Random(98);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.25f + (float)rng.NextDouble() * 0.4f, l = 0.7f + (float)rng.NextDouble() * 0.5f;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Tube(r, new[] { -d * l * 0.5f + new Vector3(0, 0.08f + i * 0.04f, 0), new Vector3(0, 0.14f + i * 0.04f, 0), d * l * 0.5f + new Vector3(0, 0.05f, 0) }, t => 0.05f * (1 - t * 0.4f), drift, 10, 8);
        }
        Cyl(r, new Vector3(0, 0.042f, 0), 0.45f, 0.004f, Solid(new Color(0.45f, 0.38f, 0.28f), 0.95f), null, 18);
        for (int i = 0; i < 8; i++) Box(r, new Vector3((float)rng.NextDouble() - 0.5f, 0.045f, (float)rng.NextDouble() - 0.5f) * 0.9f, new Vector3(0.04f, 0.006f, 0.03f), Solid(new Color(0.8f, 0.75f, 0.68f), 0.7f), new Vector3(0, (float)rng.NextDouble() * 180, 0));
    }

    /// <summary>A steel feeding hatch in the wall (back at z 0, front toward +z): a sliding flap and a chute lip.</summary>
    static void Hatch098(Node3D r)
    {
        Box(r, new Vector3(0, 0, 0.02f), new Vector3(0.5f, 0.4f, 0.04f), Steel);
        Box(r, new Vector3(0, 0.02f, 0.045f), new Vector3(0.4f, 0.26f, 0.01f), Dark);
        Box(r, new Vector3(0, -0.15f, 0.09f), new Vector3(0.42f, 0.02f, 0.1f), Steel, new Vector3(-20, 0, 0));
        Box(r, new Vector3(0.2f, 0.12f, 0.055f), new Vector3(0.04f, 0.04f, 0.02f), Solid(new Color(0.8f, 0.6f, 0.1f), 0.5f));
    }

    /// <summary>A dog-training clicker: a small plastic box with a metal tongue, on a wrist loop. Lies flat.</summary>
    static void Clicker098(Node3D r)
    {
        Box(r, new Vector3(0, 0.008f, 0), new Vector3(0.035f, 0.016f, 0.055f), Solid(new Color(0.15f, 0.35f, 0.75f), 0.5f));
        Box(r, new Vector3(0, 0.0165f, -0.005f), new Vector3(0.022f, 0.002f, 0.03f), Chrome);
        Torus(r, new Vector3(0, 0.004f, 0.05f), 0.02f, 0.002f, Dark, new Vector3(90, 0, 0));
    }

    /// <summary>A mackerel, ~25 cm, lying on its side along z.</summary>
    static void Fish098(Node3D r)
    {
        Ball(r, new Vector3(0, 0.025f, 0), 0.1f, Solid(new Color(0.35f, 0.45f, 0.5f), 0.35f, 0.3f), new Vector3(0.22f, 0.3f, 1.2f));
        Box(r, new Vector3(0, 0.025f, 0.13f), new Vector3(0.005f, 0.05f, 0.04f), Solid(new Color(0.3f, 0.35f, 0.38f), 0.5f));
        Ball(r, new Vector3(0.018f, 0.03f, -0.085f), 0.006f, Solid(new Color(0.05f, 0.05f, 0.05f), 0.3f));
    }

    // ------------------------------------------------------------------ SCP-097

    static StandardMaterial3D? _vineMat, _pumpkinMat;
    static StandardMaterial3D VineMat => _vineMat ??= Solid(new Color(0.22f, 0.32f, 0.14f), 0.85f);
    static StandardMaterial3D PumpkinMat => _pumpkinMat ??= Solid(new Color(0.85f, 0.42f, 0.08f), 0.7f);

    /// <summary>A small ribbed pumpkin sitting on the ground at a local point (for the vine walls).</summary>
    public static void SmallPumpkin(Node3D r, Vector3 at, int seed)
    {
        float s = 0.12f + (seed % 5) * 0.025f;
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.Tau / 6;
            Ball(r, at + new Vector3(Mathf.Cos(a) * s * 0.35f, s * 0.75f, Mathf.Sin(a) * s * 0.35f), s * 0.7f, PumpkinMat, new Vector3(0.8f, 1f, 0.8f));
        }
        Cyl(r, at + new Vector3(0, s * 1.45f, 0), 0.012f, 0.06f, VineMat, new Vector3(10, 0, 8), 6);
    }

    /// <summary>The great pumpkin at the centre: ~1.3 m across, ribbed, glowing from within through cracks, vines coiling off it.</summary>
    static void Pumpkin097(Node3D r)
    {
        var glow = Solid(new Color(1f, 0.55f, 0.12f), 0.6f, 0f, 1.2f);
        for (int k = 0; k < 10; k++)
        {
            float a = k * Mathf.Tau / 10;
            Ball(r, new Vector3(Mathf.Cos(a) * 0.32f, 0.5f, Mathf.Sin(a) * 0.32f), 0.42f, PumpkinMat, new Vector3(0.7f, 1f, 0.7f));
        }
        Ball(r, new Vector3(0, 0.52f, 0), 0.55f, glow, new Vector3(1.05f, 0.85f, 1.05f));   // the light inside, showing in the grooves
        Tube(r, new[] { new Vector3(0, 0.95f, 0), new Vector3(0.05f, 1.15f, 0.04f), new Vector3(0.12f, 1.22f, 0.1f) }, t => 0.06f * (1 - t * 0.5f), VineMat, 8, 8);
        var rng = new Random(970);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6 + (float)rng.NextDouble();
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Tube(r, new[] { d * 0.5f + Vector3.Up * 0.2f, d * 0.9f + Vector3.Up * 0.05f, d * 1.4f + new Vector3(0, 0.02f, 0.2f) }, t => 0.035f * (1 - t * 0.7f), VineMat, 10, 6);
        }
    }

    /// <summary>A vine figure, ~1.75 m: a shapeless knot of twigs and runners in roughly a tall, spindly person's outline
    /// (long limbs, no face), rigged for its walk and dance (user 2026-12-18: "model scp-097's chamber and entities more"):
    /// "Torso" pivots at the hips (with "Head" and the arms "ArmL"/"ArmR" on it), "LegL"/"LegR" pivot at the hips, all limbs
    /// hang straight at rest. Root-like toes, twig fingers, a crown of twigs, trailing runners, an ember glow in the chest. Faces -z.</summary>
    static void Figure097(Node3D r)
    {
        var twig = Solid(new Color(0.24f, 0.2f, 0.13f), 0.9f);
        var dry = Solid(new Color(0.33f, 0.27f, 0.17f), 0.92f);
        var rng = new Random(9797);
        float R() => (float)rng.NextDouble() - 0.5f;
        var torso = new Node3D { Name = "Torso", Position = new Vector3(0, 0.9f, 0) };
        r.AddChild(torso);
        // the trunk: strands twisted up from the hips, bound by loops of runner like ribs
        for (int k = 0; k < 9; k++)
            Tube(torso, new[] { new Vector3(R() * 0.12f, -0.05f, R() * 0.08f), new Vector3(R() * 0.26f, 0.3f, R() * 0.14f), new Vector3(R() * 0.16f, 0.6f, R() * 0.1f) }, t => 0.024f * (1 - t * 0.5f), k % 3 == 0 ? VineMat : k % 3 == 1 ? twig : dry, 10, 5);
        for (int k = 0; k < 3; k++) Torus(torso, new Vector3(R() * 0.03f, 0.2f + k * 0.15f, 0), 0.15f - k * 0.025f, 0.009f, k == 1 ? VineMat : twig, new Vector3(R() * 25, 0, R() * 25));
        Ball(torso, new Vector3(0, 0.33f, 0.01f), 0.06f, Solid(new Color(1f, 0.5f, 0.12f), 0.6f, 0, 1.4f));   // an ember deep in the knot
        for (int k = 0; k < 5; k++) Ball(torso, new Vector3(R() * 0.3f, (float)rng.NextDouble() * 0.6f, R() * 0.2f), 0.06f, Solid(new Color(0.2f, 0.36f, 0.12f), 0.8f), new Vector3(1.4f, 0.4f, 1f));   // leaves caught in it
        // the head: a lump of twigs on a short neck, a crown of bare twigs splaying up
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 0.6f, 0) };
        torso.AddChild(head);
        for (int k = 0; k < 6; k++)
            Tube(head, new[] { new Vector3(R() * 0.1f, 0, R() * 0.1f), new Vector3(R() * 0.2f, 0.15f, R() * 0.16f), new Vector3(R() * 0.12f, 0.28f, R() * 0.1f) }, _ => 0.018f, k % 2 == 0 ? twig : dry, 8, 5);
        for (int k = 0; k < 5; k++)
        {
            float a = k * Mathf.Tau / 5 + R();
            Tube(head, new[] { new Vector3(0, 0.24f, 0), new Vector3(Mathf.Cos(a) * 0.08f, 0.36f, Mathf.Sin(a) * 0.08f), new Vector3(Mathf.Cos(a) * 0.16f, 0.46f + R() * 0.08f, Mathf.Sin(a) * 0.16f) }, t => 0.008f * (1 - t * 0.7f), dry, 8, 4);
        }
        foreach (int sx in new[] { -1, 1 })
        {
            // a leg from the hip, ending in toes that spread like roots
            var leg = new Node3D { Name = sx < 0 ? "LegL" : "LegR", Position = new Vector3(sx * 0.09f, 0.9f, 0) };
            r.AddChild(leg);
            for (int k = 0; k < 3; k++)
                Tube(leg, new[] { new Vector3(R() * 0.03f, 0, R() * 0.03f), new Vector3(sx * (0.04f + R() * 0.04f), -0.45f, R() * 0.05f), new Vector3(sx * (0.07f + R() * 0.05f), -0.87f, R() * 0.06f) }, t => 0.024f * (1 - t * 0.4f), k == 0 ? VineMat : twig, 10, 5);
            for (int k = 0; k < 4; k++)
            {
                float a = -Mathf.Pi / 2 + (k - 1.5f) * 0.6f + R() * 0.3f;   // spread forward and to the sides
                Tube(leg, new[] { new Vector3(sx * 0.07f, -0.86f, 0), new Vector3(sx * 0.07f + Mathf.Cos(a) * 0.1f, -0.89f, Mathf.Sin(a) * 0.1f), new Vector3(sx * 0.07f + Mathf.Cos(a) * 0.22f, -0.895f, Mathf.Sin(a) * 0.22f) }, t => 0.012f * (1 - t * 0.7f), twig, 8, 4);
            }
            // a long arm from the shoulder, splitting into five twig fingers
            var arm = new Node3D { Name = sx < 0 ? "ArmL" : "ArmR", Position = new Vector3(sx * 0.16f, 0.52f, 0) };
            torso.AddChild(arm);
            var hand = new Vector3(sx * 0.3f, -0.62f, -0.08f);
            for (int k = 0; k < 3; k++)
                Tube(arm, new[] { new Vector3(0, 0, 0), new Vector3(sx * (0.2f + R() * 0.04f), -0.3f, -0.03f + R() * 0.04f), hand + new Vector3(R() * 0.03f, R() * 0.03f, R() * 0.03f) }, t => 0.02f * (1 - t * 0.5f), k == 0 ? VineMat : twig, 10, 5);
            for (int k = 0; k < 5; k++)
            {
                float a = (k - 2) * 0.28f;
                Tube(arm, new[] { hand, hand + new Vector3(sx * 0.04f + Mathf.Sin(a) * 0.06f, -0.1f, Mathf.Cos(a) * -0.03f), hand + new Vector3(sx * 0.06f + Mathf.Sin(a) * 0.12f, -0.22f + Mathf.Abs(a) * 0.05f, -0.05f + R() * 0.04f) }, t => 0.009f * (1 - t * 0.7f), dry, 8, 4);
            }
        }
        // runners trailing off its back along the ground
        for (int k = 0; k < 3; k++)
            Tube(r, new[] { new Vector3(R() * 0.1f, 1.0f, 0.08f), new Vector3(R() * 0.3f, 0.45f, 0.35f), new Vector3(R() * 0.4f, 0.03f, 0.7f + R() * 0.2f), new Vector3(R() * 0.5f, 0.02f, 1.0f + R() * 0.3f) }, t => 0.016f * (1 - t * 0.7f), VineMat, 12, 5);
    }

    /// <summary>The saltwater boiler: a lagged tank on legs with a gauge, a valve wheel and pipes into the wall (+z back).</summary>
    static void Boiler097(Node3D r)
    {
        var tank = Solid(new Color(0.5f, 0.52f, 0.5f), 0.6f, 0.3f);
        Cyl(r, new Vector3(0, 1.05f, 0), 0.42f, 1.4f, tank, null, 24);
        foreach (var (x, z) in new[] { (-0.3f, -0.3f), (0.3f, -0.3f), (-0.3f, 0.3f), (0.3f, 0.3f) }) Cyl(r, new Vector3(x, 0.17f, z), 0.03f, 0.34f, Dark, null, 8);
        Cyl(r, new Vector3(0, 1.0f, -0.43f), 0.09f, 0.03f, Solid(new Color(0.92f, 0.9f, 0.85f), 0.4f), new Vector3(90, 0, 0), 20);   // gauge
        Box(r, new Vector3(0.02f, 1.02f, -0.447f), new Vector3(0.006f, 0.07f, 0.002f), Solid(new Color(0.7f, 0.08f, 0.05f), 0.4f), new Vector3(0, 0, 60));
        Torus(r, new Vector3(0.25f, 1.5f, -0.4f), 0.1f, 0.012f, Solid(new Color(0.6f, 0.08f, 0.06f), 0.5f), new Vector3(90, 0, 0));
        Tube(r, new[] { new Vector3(0, 1.78f, 0), new Vector3(0, 2.2f, 0), new Vector3(0, 2.2f, 0.6f) }, _ => 0.05f, Steel, 10, 10);
    }

    /// <summary>The original cutting's planter, burst and overgrown.</summary>
    static void Cutting097(Node3D r)
    {
        Box(r, new Vector3(0, 0.25f, 0), new Vector3(0.7f, 0.5f, 0.7f), Solid(new Color(0.45f, 0.3f, 0.2f), 0.9f));
        Box(r, new Vector3(0, 0.505f, 0), new Vector3(0.64f, 0.01f, 0.64f), Solid(new Color(0.15f, 0.1f, 0.06f), 0.95f));
        var rng = new Random(97);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.3f;
            Tube(r, new[] { new Vector3(0, 0.5f, 0), new Vector3(Mathf.Cos(a) * 0.3f, 0.75f, Mathf.Sin(a) * 0.3f), new Vector3(Mathf.Cos(a) * 0.8f, 0.05f, Mathf.Sin(a) * 0.8f) }, t => 0.03f * (1 - t * 0.5f), VineMat, 10, 6);
        }
        SmallPumpkin(r, new Vector3(0.15f, 0.5f, -0.1f), 3);
    }

    /// <summary>A pump sprayer: a red tank, a pump handle, a hose and a lance. Lies along z.</summary>
    static void Spray097(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.07f, 0), 0.07f, 0.24f, Solid(new Color(0.7f, 0.12f, 0.08f), 0.6f), new Vector3(90, 0, 0), 16);
        Cyl(r, new Vector3(0, 0.07f, -0.14f), 0.015f, 0.05f, Dark, new Vector3(90, 0, 0), 8);
        Tube(r, new[] { new Vector3(0.05f, 0.08f, 0.1f), new Vector3(0.1f, 0.03f, 0.18f), new Vector3(0.04f, 0.02f, 0.3f) }, _ => 0.008f, Dark, 10, 6);
        Cyl(r, new Vector3(0.04f, 0.02f, 0.4f), 0.006f, 0.2f, Chrome, new Vector3(90, 0, 0), 6);
    }

    // ------------------------------------------------------------------ SCP-094

    /// <summary>SCP-094: a perfectly black sphere, 163 cm across (centred on the origin), with the faintest bent-light rim.</summary>
    static void Sphere094(Node3D r)
    {
        var black = new StandardMaterial3D { AlbedoColor = Colors.Black, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true };   // no fog greys a black hole
        BallHi(r, Vector3.Zero, 0.817f, black);
        var rim = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.6f, 0.75f, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Front };
        BallHi(r, Vector3.Zero, 0.86f, rim);
    }

    /// <summary>A tether anchor: a steel plate (back at z 0, face +z) with an eye bolt and a coiled harness line on a hook.</summary>
    static void Anchor094(Node3D r)
    {
        Box(r, new Vector3(0, 0, 0.01f), new Vector3(0.22f, 0.3f, 0.02f), Steel);
        foreach (var (x, y) in new[] { (-0.08f, -0.11f), (0.08f, -0.11f), (-0.08f, 0.11f), (0.08f, 0.11f) }) Cyl(r, new Vector3(x, y, 0.024f), 0.012f, 0.008f, Chrome, new Vector3(90, 0, 0), 8);
        Torus(r, new Vector3(0, 0.02f, 0.07f), 0.035f, 0.008f, Chrome, new Vector3(0, 0, 0));
        Cyl(r, new Vector3(0, 0.02f, 0.035f), 0.009f, 0.05f, Chrome, new Vector3(90, 0, 0), 8);
        var line = Solid(new Color(0.85f, 0.65f, 0.1f), 0.8f);
        for (int k = 0; k < 4; k++) Torus(r, new Vector3(0, -0.12f - k * 0.004f, 0.06f), 0.07f, 0.008f, line, new Vector3(90, 0, 0));
        Box(r, new Vector3(0, -0.04f, 0.04f), new Vector3(0.02f, 0.06f, 0.04f), Dark);
    }

    /// <summary>The O5 control panel: a black wall box (back at z 0, face +z), card slot, key, a red guarded switch.</summary>
    static void O5Panel094(Node3D r)
    {
        Box(r, new Vector3(0, 0, 0.04f), new Vector3(0.3f, 0.36f, 0.08f), Solid(new Color(0.08f, 0.08f, 0.09f), 0.5f, 0.3f));
        Box(r, new Vector3(0, 0.1f, 0.081f), new Vector3(0.12f, 0.012f, 0.004f), Chrome);   // card slot
        Box(r, new Vector3(0, -0.05f, 0.09f), new Vector3(0.06f, 0.06f, 0.02f), Solid(new Color(0.7f, 0.08f, 0.06f), 0.4f));   // the switch
        Box(r, new Vector3(0, -0.02f, 0.105f), new Vector3(0.08f, 0.012f, 0.05f), Solid(new Color(0.9f, 0.85f, 0.2f, 0.5f), 0.2f), new Vector3(-30, 0, 0));   // its guard
        Cyl(r, new Vector3(0.09f, -0.12f, 0.09f), 0.015f, 0.02f, Chrome, new Vector3(90, 0, 0), 12);   // key
        Box(r, new Vector3(-0.09f, 0.14f, 0.0815f), new Vector3(0.02f, 0.02f, 0.003f), Solid(new Color(0.9f, 0.1f, 0.1f), 0.3f, 0, 0.9f));
    }

    /// <summary>A wall rifle rack (back at z 0, face +z): a steel frame with two cradles, a padlocked chain.</summary>
    static void Rack094(Node3D r)
    {
        Box(r, new Vector3(0, 1.1f, 0.015f), new Vector3(0.9f, 0.8f, 0.03f), Steel);
        foreach (float y in new[] { 0.85f, 1.35f }) Box(r, new Vector3(0, y, 0.07f), new Vector3(0.8f, 0.03f, 0.08f), Dark);
        for (int k = 0; k < 8; k++) Torus(r, new Vector3(-0.35f + k * 0.1f, 1.1f, 0.11f), 0.02f, 0.004f, Chrome, new Vector3(0, 90, 0));
    }
}
