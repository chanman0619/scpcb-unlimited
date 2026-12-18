using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-081 .. SCP-090's annex modules and items (metres, y up; items lie along z; creatures face -z).</summary>
public static class AnnexModels11
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "bandolier": Bandolier(r); return true;
            case "phone086": Phone086(r); return true;
            case "desk086": Desk086(r); return true;
            case "chair086": Chair086(r); return true;
            case "secdesk086": SecDesk086(r); return true;
            case "typewriter086": Typewriter086(r); return true;
            case "clock086": Clock086(r); return true;
            case "lamp086": Lamp086(r); return true;
            case "sharpener086": Sharpener086(r); return true;
            case "stapler086": Stapler086(r); return true;
            case "fiche086": Fiche086(r); return true;
            case "cooler086": Cooler086(r); return true;
            case "calc086": Calc086(r); return true;
            case "rule086": Rule086(r); return true;
            case "rat081": Rat081(r); return true;
            case "ash081": Ash081(r); return true;
            case "insulin081": Insulin081(r); return true;
            case "ration081": Ration081(r); return true;
            case "uvbank081": UvBank081(r); return true;
            case "cage081": Cage081(r, false); return true;
            case "cage081open": Cage081(r, true); return true;
            case "shower081": Shower081(r); return true;
            case "throne082": Throne082(r); return true;
            case "chandelier082": Chandelier082(r); return true;
            case "wardrobe082": Wardrobe082(r); return true;
            case "tv082": Tv082(r); return true;
            case "crown082": Crown082(r); return true;
            case "bicorne082": Bicorne082(r); return true;
            case "plumed082": Plumed082(r); return true;
            case "costume082": Costume082(r); return true;
            case "receiver084": Receiver084(r); return true;
            case "reel084": Reel084(r); return true;
            case "easel085": Easel085(r); return true;
            case "shelf085": Shelf085(r); return true;
            case "incin085": Incin085(r); return true;
            case "booth085": Booth085(r); return true;
            case "o2panel085": O2Panel085(r); return true;
            case "pad085": Pad085(r); return true;
            case "panel087": Panel087(r); return true;
            case "keyswitch087": Keyswitch087(r); return true;
            case "lockbox087": Lockbox087(r); return true;
            case "key087": Key087(r); return true;
            case "tape087": Tape087(r); return true;
            case "recorder087": Recorder087(r); return true;
            case "pile500": Pile500(r); return true;
            case "pad087": Pad087(r); return true;
            case "notebook087": Notebook087(r); return true;
            case "lamp087": Lamp087(r); return true;
            case "led087": Led087(r); return true;
            case "plinth088": Plinth088(r); return true;
            case "case088": Case088(r); return true;
            case "chiller088": Chiller088(r); return true;
            case "breaker088": Breaker088(r); return true;
            case "thermo088": Thermo088(r); return true;
            case "pedestal088": Pedestal088(r); return true;
            case "cube090": Cube090(r); return true;
            case "cradle090": Cradle090(r); return true;
            case "station090": Station090(r); return true;
            case "rack090": Rack090(r); return true;
        }
        return AnnexModels12.Make(name, r);
    }

    // ------------------------------------------------------------------ SCP-090

    /// <summary>The sticker colours of SCP-090 by index (white, yellow, red, orange, blue, green).</summary>
    public static readonly Color[] Cube090Colours =
    {
        new(0.92f, 0.92f, 0.9f), new(0.95f, 0.85f, 0.12f), new(0.78f, 0.1f, 0.1f),
        new(0.95f, 0.45f, 0.08f), new(0.1f, 0.28f, 0.8f), new(0.1f, 0.6f, 0.22f),
    };
    // (user 2026-12-17: the article's cube isn't a Rubik's colour scheme - every face is etched with glowing white
    // markings): black pieces, each face family its own sigil cut in and glowing (etch090_0..5.png). The colours
    // above only tint the lab analyser's false-colour readout.
    static StandardMaterial3D[]? _sticker090;
    static StandardMaterial3D[] Sticker090 => _sticker090 ??= Enumerable.Range(0, 6).Select(k =>
    {
        var t = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath($"etch090_{k}.png"));
        return new StandardMaterial3D { AlbedoTexture = t, AlbedoColor = new Color(0.22f, 0.22f, 0.24f), Roughness = 0.35f, EmissionEnabled = true, EmissionTexture = t, Emission = Colors.White, EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply,
            EmissionEnergyMultiplier = 1.3f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
    }).ToArray();
    public static StandardMaterial3D Sticker090Mat(int i) => Sticker090[((i % 6) + 6) % 6];

    /// <summary>SCP-090 (item, 7 cm, origin at its base centre): a black core, a 4 x 4 grid of stickers on every face.
    /// Each sticker is a MeshInstance3D named "St{face}_{cell}" (faces 0 top, 1 bottom, 2 -z, 3 +z, 4 -x, 5 +x;
    /// cell = row * 4 + column) so the module can recolour them. Starts solved.</summary>
    static void Cube090(Node3D r)
    {
        const float e = 0.07f, h = e / 2, cell = e / 4, st = cell * 0.86f, lift = 0.0012f;
        Box(r, new Vector3(0, h, 0), new Vector3(e, e, e), Solid(new Color(0.04f, 0.04f, 0.04f), 0.5f));
        for (int f = 0; f < 6; f++)
            for (int i = 0; i < 16; i++)
            {
                float u = -h + cell * (i % 4 + 0.5f), v = -h + cell * (i / 4 + 0.5f);
                (Vector3 c, Vector3 size) = f switch
                {
                    0 => (new Vector3(u, e + lift, v), new Vector3(st, 0.0015f, st)),
                    1 => (new Vector3(u, -lift, v), new Vector3(st, 0.0015f, st)),
                    2 => (new Vector3(u, h + v, -h - lift), new Vector3(st, st, 0.0015f)),
                    3 => (new Vector3(u, h + v, h + lift), new Vector3(st, st, 0.0015f)),
                    4 => (new Vector3(-h - lift, h + v, u), new Vector3(0.0015f, st, st)),
                    _ => (new Vector3(h + lift, h + v, u), new Vector3(0.0015f, st, st)),
                };
                // a flat tile facing out (a BoxMesh squeezes its six faces into one texture: the sigil came out cut up)
                var n = f switch { 0 => Vector3.Up, 1 => Vector3.Down, 2 => Vector3.Forward, 3 => Vector3.Back, 4 => Vector3.Left, _ => Vector3.Right };
                var m = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(st, st) }, MaterialOverride = Sticker090Mat(f), Name = $"St{f}_{i}",
                    Basis = n == Vector3.Down ? new Basis(Vector3.Right, Mathf.Pi) : new Basis(new Quaternion(Vector3.Up, n)), Position = c };
                r.AddChild(m);
            }
    }

    /// <summary>The sensor cradle and camera rig (origin on the floor): a steel pedestal (top at 1.0 m) with four padded
    /// prongs holding the cube at 1.02 m, and an arch over it (2.1 m) carrying a camera looking straight down and two
    /// side cameras.</summary>
    static void Cradle090(Node3D r)
    {
        var steel = Solid(new Color(0.55f, 0.57f, 0.58f), 0.35f, 0.8f);
        var dark = Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.3f);
        Cyl(r, new Vector3(0, 0.03f, 0), 0.32f, 0.06f, dark, null, 28);
        Cyl(r, new Vector3(0, 0.52f, 0), 0.09f, 0.92f, steel, null, 20);
        Cyl(r, new Vector3(0, 0.99f, 0), 0.16f, 0.025f, dark, null, 24);
        for (int k = 0; k < 4; k++)
        {
            float a = Mathf.Pi / 4 + k * Mathf.Pi / 2;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Box(r, d * 0.058f + new Vector3(0, 1.015f, 0), new Vector3(0.018f, 0.025f, 0.018f), Solid(new Color(0.2f, 0.2f, 0.22f), 0.8f), new Vector3(0, -Mathf.RadToDeg(a), 0));
        }
        // the arch
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * 0.75f, 1.065f, 0), new Vector3(0.07f, 2.13f, 0.085f), steel);   // the tops buried in the crossbar
            Box(r, new Vector3(s * 0.75f, 0.015f, 0), new Vector3(0.24f, 0.03f, 0.24f), dark);
        }
        Box(r, new Vector3(0, 2.13f, 0), new Vector3(1.6f, 0.07f, 0.07f), steel);
        // the down camera
        Box(r, new Vector3(0, 2.02f, 0), new Vector3(0.1f, 0.15f, 0.1f), dark);
        Cyl(r, new Vector3(0, 1.92f, 0), 0.03f, 0.05f, Solid(new Color(0.05f, 0.05f, 0.08f), 0.2f, 0.5f), null, 16);
        foreach (int s in new[] { -1, 1 })   // two side cameras on the legs
        {
            Box(r, new Vector3(s * 0.69f, 1.1f, 0), new Vector3(0.05f, 0.08f, 0.08f), dark);
            Cyl(r, new Vector3(s * 0.65f, 1.1f, 0), 0.02f, 0.03f, Solid(new Color(0.05f, 0.05f, 0.08f), 0.2f, 0.5f), new Vector3(0, 0, 90), 12);
        }
        Ball(r, new Vector3(0.04f, 1.96f, 0.05f), 0.008f, Solid(new Color(0.9f, 0.1f, 0.1f), 0.4f, 0, 2f));   // recording LED
    }

    /// <summary>The imaging station (origin on the floor, front -z): a steel desk, a big monitor on it whose screen is the
    /// child "Screen" (a 0.9 x 0.56 m quad facing -z; the module gives it a texture), and a console strip with the red
    /// FORCE ROTATION button "Button" behind a flip guard.</summary>
    static void Station090(Node3D r)
    {
        var steel = Solid(new Color(0.42f, 0.44f, 0.45f), 0.45f, 0.6f);
        Box(r, new Vector3(0, 0.75f, 0), new Vector3(1.5f, 0.04f, 0.75f), Solid(new Color(0.18f, 0.19f, 0.2f), 0.5f));
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Box(r, new Vector3(sx * 0.7f, 0.365f, sz * 0.33f), new Vector3(0.04f, 0.73f, 0.04f), steel);
        // the monitor
        Box(r, new Vector3(0, 1.16f, 0.2f), new Vector3(0.98f, 0.64f, 0.06f), Solid(new Color(0.07f, 0.07f, 0.08f), 0.5f));
        Box(r, new Vector3(0, 0.8f, 0.24f), new Vector3(0.25f, 0.02f, 0.18f), steel);
        Box(r, new Vector3(0, 0.89f, 0.25f), new Vector3(0.05f, 0.16f, 0.04f), steel);
        var screen = new MeshInstance3D { Name = "Screen", Mesh = new QuadMesh { Size = new Vector2(0.9f, 0.56f) }, Position = new Vector3(0, 1.16f, 0.163f), RotationDegrees = new Vector3(0, 180, 0) };
        r.AddChild(screen);
        // the console strip and its guarded button
        Box(r, new Vector3(0, 0.79f, -0.2f), new Vector3(0.6f, 0.04f, 0.2f), Solid(new Color(0.25f, 0.26f, 0.27f), 0.55f, 0.3f), new Vector3(-12, 0, 0));
        Box(r, new Vector3(0.18f, 0.818f, -0.2f), new Vector3(0.09f, 0.01f, 0.09f), Solid(new Color(0.95f, 0.8f, 0.1f), 0.6f), new Vector3(-12, 0, 0));
        var b = Cyl(r, new Vector3(0.18f, 0.829f, -0.2f), 0.025f, 0.016f, Solid(new Color(0.8f, 0.08f, 0.06f), 0.4f), new Vector3(-12, 0, 0), 16);
        b.Name = "Button";
        for (int k = 0; k < 5; k++)   // a row of small status lamps
            Ball(r, new Vector3(-0.22f + k * 0.06f, 0.82f, -0.2f), 0.008f, Solid(new Color(0.15f, 0.7f, 0.25f), 0.4f, 0, 1.2f));
    }

    /// <summary>A supercomputer rack (0.7 x 2.0 x 0.9 m, origin on the floor, front -z): black cabinet, blade fronts, and a
    /// grid of tiny LEDs (child "Leds" holds them; the module blinks it).</summary>
    static void Rack090(Node3D r)
    {
        Box(r, new Vector3(0, 1.0f, 0), new Vector3(0.7f, 2.0f, 0.9f), Solid(new Color(0.06f, 0.06f, 0.07f), 0.45f, 0.4f));
        var blade = Solid(new Color(0.2f, 0.21f, 0.22f), 0.4f, 0.6f);
        for (int k = 0; k < 14; k++) Box(r, new Vector3(0, 0.18f + k * 0.125f, -0.4535f), new Vector3(0.62f, 0.105f, 0.003f), blade);
        var leds = new Node3D { Name = "Leds" };
        r.AddChild(leds);
        var on = Solid(new Color(0.2f, 0.9f, 0.3f), 0.4f, 0, 1.8f);
        var amber = Solid(new Color(1f, 0.6f, 0.1f), 0.4f, 0, 1.8f);
        for (int k = 0; k < 14; k++) for (int j = 0; j < 6; j++)
            Box(leds, new Vector3(-0.25f + j * 0.025f, 0.18f + k * 0.125f, -0.4575f), new Vector3(0.008f, 0.008f, 0.003f), (k + j) % 5 == 0 ? amber : on);
    }

    // ------------------------------------------------------------------ SCP-088

    static readonly StandardMaterial3D Ceramic088 = Solid(new Color(0.86f, 0.86f, 0.82f), 0.35f);

    /// <summary>The ceramic plinth (1.2 x 0.55 x 2.4 m, origin on the floor at its centre, long along z): a glazed block
    /// on a dark rubber skirt, a stainless rim round the top.</summary>
    static void Plinth088(Node3D r)
    {
        Box(r, new Vector3(0, 0.04f, 0), new Vector3(1.26f, 0.08f, 2.46f), Solid(new Color(0.1f, 0.1f, 0.1f), 0.9f));   // rubber skirt
        Box(r, new Vector3(0, 0.315f, 0), new Vector3(1.2f, 0.47f, 2.4f), Ceramic088);
        Box(r, new Vector3(0, 0.56f, 0), new Vector3(1.24f, 0.02f, 2.44f), Solid(new Color(0.7f, 0.72f, 0.72f), 0.3f, 0.8f));   // steel rim
    }

    /// <summary>The airtight acrylic case (1.1 x 0.75 x 2.3 m, origin at its base centre): clear panels on a steel frame,
    /// a seal gasket along the base, a gas port on the end.</summary>
    static void Case088(Node3D r)
    {
        var acrylic = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.95f, 1f, 0.13f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.05f, MetallicSpecular = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        float w = 1.1f, h = 0.75f, d = 2.3f, t = 0.012f;
        Box(r, new Vector3(0, h - t / 2 - 0.004f, 0), new Vector3(w - 0.03f, t, d - 0.03f), acrylic);
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * (w / 2 - 0.03f), h / 2 - 0.003f, 0), new Vector3(t, h - 0.04f, d - 0.03f), acrylic);
            Box(r, new Vector3(0, h / 2 - 0.003f, s * (d / 2 - 0.03f)), new Vector3(w - 0.07f, h - 0.04f, t), acrylic);
        }
        var steel = Solid(new Color(0.62f, 0.64f, 0.64f), 0.35f, 0.8f);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Box(r, new Vector3(sx * w / 2, (h + 0.012f) / 2, sz * d / 2), new Vector3(0.045f, h - 0.012f, 0.045f), steel);   // posts: ends buried in the rail and the gasket
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(0, h + 0.002f, s * d / 2), new Vector3(w + 0.03f, 0.025f, 0.03f), steel);
            Box(r, new Vector3(s * w / 2, h + 0.002f, 0), new Vector3(0.03f, 0.025f, d - 0.031f), steel);
            Box(r, new Vector3(0, 0.0125f, s * d / 2), new Vector3(w + 0.035f, 0.025f, 0.035f), Solid(new Color(0.08f, 0.08f, 0.08f), 0.9f));   // gasket
            Box(r, new Vector3(s * w / 2, 0.0125f, 0), new Vector3(0.035f, 0.025f, d - 0.036f), Solid(new Color(0.08f, 0.08f, 0.08f), 0.9f));
        }
        Cyl(r, new Vector3(0, 0.6f, d / 2 + 0.04f), 0.025f, 0.05f, steel, new Vector3(90, 0, 0), 12);   // the gas port
    }

    /// <summary>A wall chiller (1.1 x 0.8 x 0.32 m, back on the wall at z 0, front -z, origin at its bottom centre): a cream
    /// cabinet, a round fan grille (the fan is the pivot "Fan", spinning about z) and a status lamp "Lamp".</summary>
    static void Chiller088(Node3D r)
    {
        Box(r, new Vector3(0, 0.4f, -0.16f), new Vector3(1.1f, 0.8f, 0.32f), Solid(new Color(0.78f, 0.78f, 0.72f), 0.55f, 0.2f));
        Cyl(r, new Vector3(-0.15f, 0.42f, -0.325f), 0.3f, 0.01f, Solid(new Color(0.12f, 0.12f, 0.12f), 0.6f), new Vector3(90, 0, 0), 28);   // the dark well
        var fan = new Node3D { Name = "Fan", Position = new Vector3(-0.15f, 0.42f, -0.315f) };
        r.AddChild(fan);
        for (int k = 0; k < 5; k++)
            Box(fan, new Vector3(0, 0, k * 0.006f), new Vector3(0.08f, 0.52f, 0.004f), Solid(new Color(0.45f, 0.45f, 0.45f), 0.5f, 0.6f), new Vector3(0, 0, k * 36));
        var grille = Solid(new Color(0.55f, 0.56f, 0.56f), 0.4f, 0.8f);
        for (int k = -3; k <= 3; k++)   // bars across the fan, in front of it
            Box(r, new Vector3(-0.15f, 0.42f + k * 0.08f, -0.338f), new Vector3(0.6f * Mathf.Sqrt(1 - (k * 0.08f / 0.31f) * (k * 0.08f / 0.31f)), 0.008f, 0.008f), grille);
        Box(r, new Vector3(0.33f, 0.62f, -0.3235f), new Vector3(0.24f, 0.08f, 0.003f), Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f));   // the display window
        var lamp = Ball(r, new Vector3(0.33f, 0.45f, -0.322f), 0.018f, Solid(new Color(0.1f, 0.5f, 0.1f), 0.4f));
        lamp.Name = "Lamp";
        for (int k = 0; k < 6; k++) Box(r, new Vector3(0.33f, 0.12f + k * 0.035f, -0.3235f), new Vector3(0.22f, 0.012f, 0.003f), Solid(new Color(0.3f, 0.3f, 0.28f), 0.7f));   // louvres
    }

    /// <summary>The room's breaker (0.3 x 0.42 x 0.12 m, back at z 0, front -z, origin at its centre): grey box, the big
    /// handle on pivot "Handle" (x rotation -40 = up/on, 40 = down/tripped).</summary>
    static void Breaker088(Node3D r)
    {
        Box(r, new Vector3(0, 0, -0.06f), new Vector3(0.3f, 0.42f, 0.12f), Solid(new Color(0.5f, 0.52f, 0.5f), 0.55f, 0.35f));
        Box(r, new Vector3(0, 0, -0.1235f), new Vector3(0.12f, 0.2f, 0.003f), Solid(new Color(0.12f, 0.12f, 0.12f), 0.6f));   // the slot plate
        var h = new Node3D { Name = "Handle", Position = new Vector3(0, 0, -0.125f), RotationDegrees = new Vector3(-40, 0, 0) };
        r.AddChild(h);
        Box(h, new Vector3(0, 0, -0.06f), new Vector3(0.05f, 0.03f, 0.12f), Solid(new Color(0.75f, 0.12f, 0.1f), 0.5f));
        Box(r, new Vector3(0, 0.17f, -0.1235f), new Vector3(0.2f, 0.04f, 0.003f), Solid(new Color(0.95f, 0.8f, 0.1f), 0.6f));   // hazard tag
    }

    /// <summary>The wall thermometer housing (0.34 x 0.2 x 0.05 m, back at z 0, front -z; the module puts the reading on
    /// it): a dark bezel and a black LCD window from z -0.052.</summary>
    static void Thermo088(Node3D r)
    {
        Box(r, new Vector3(0, 0, -0.025f), new Vector3(0.34f, 0.2f, 0.05f), Solid(new Color(0.2f, 0.21f, 0.22f), 0.5f, 0.3f));
        Box(r, new Vector3(0, 0, -0.0535f), new Vector3(0.28f, 0.13f, 0.003f), Solid(new Color(0.03f, 0.05f, 0.04f), 0.3f));
    }

    /// <summary>The converts' scrap pedestal (about 1.3 x 0.6 x 2.2 m, origin on the floor at its centre): door panels, pipe and
    /// ceiling tiles torn out and stacked into a bier.</summary>
    static void Pedestal088(Node3D r)
    {
        var rnd = new System.Random(88);
        float F(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var mats = new[] { Solid(new Color(0.35f, 0.36f, 0.37f), 0.5f, 0.6f), Solid(new Color(0.55f, 0.5f, 0.42f), 0.8f), Solid(new Color(0.25f, 0.27f, 0.25f), 0.6f, 0.4f), Solid(new Color(0.78f, 0.77f, 0.72f), 0.8f) };
        float y = 0;
        for (int layer = 0; layer < 5; layer++)
        {
            float th = F(0.06f, 0.14f);
            for (int k = 0; k < 3; k++)
                Box(r, new Vector3(F(-0.12f, 0.12f), y + th / 2 + k * 0.001f, F(-0.2f, 0.2f)), new Vector3(F(0.9f, 1.3f) - layer * 0.04f, th, F(0.7f, 1.0f)), mats[rnd.Next(mats.Length)], new Vector3(F(-3, 3), F(-12, 12), F(-3, 3)));
            y += th * 0.9f;
        }
        for (int k = 0; k < 4; k++)   // pipes along it
            Cyl(r, new Vector3(F(-0.5f, 0.5f), F(0.1f, y), F(-0.3f, 0.3f)), 0.03f, F(1.4f, 2.1f), mats[0], new Vector3(90, F(-15, 15), 0), 10);
    }

    // ------------------------------------------------------------------ SCP-087

    static readonly StandardMaterial3D PanelGrey = Solid(new Color(0.55f, 0.57f, 0.55f), 0.55f, 0.35f);

    /// <summary>The release-voltage panel (0.5 x 0.7 x 0.14 m, back on the wall at z 0, front toward -z): a grey cabinet,
    /// a moving-coil voltmeter (needle pivot "Needle", swings about z), a big lever (pivot "Lever", swings about x: 35 = down, off; 145 = up, on;
    /// a red pilot lamp "Lamp" (emissive, the module lights it).</summary>
    static void Panel087(Node3D r)
    {
        Box(r, new Vector3(0, 0, -0.07f), new Vector3(0.5f, 0.7f, 0.14f), PanelGrey);
        Box(r, new Vector3(0, 0.17f, -0.1415f), new Vector3(0.3f, 0.2f, 0.003f), Solid(new Color(0.93f, 0.92f, 0.86f), 0.6f));   // meter face
        for (int k = 0; k <= 6; k++)   // scale ticks along the arc
        {
            float a = Mathf.DegToRad(-50 + k * 100f / 6);
            Box(r, new Vector3(Mathf.Sin(a) * 0.11f, 0.1f + Mathf.Cos(a) * 0.11f, -0.147f), new Vector3(0.004f, 0.018f, 0.002f), Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f), new Vector3(0, 0, -Mathf.RadToDeg(a)));
        }
        var needle = new Node3D { Name = "Needle", Position = new Vector3(0, 0.1f, -0.148f), RotationDegrees = new Vector3(0, 0, 50) };
        r.AddChild(needle);
        Box(needle, new Vector3(0, 0.05f, 0), new Vector3(0.003f, 0.1f, 0.002f), Solid(new Color(0.75f, 0.1f, 0.08f), 0.5f));
        Cyl(r, new Vector3(0, 0.1f, -0.146f), 0.008f, 0.004f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f), new Vector3(90, 0, 0), 12);
        // the lever on its boss
        Cyl(r, new Vector3(0.0f, -0.15f, -0.155f), 0.045f, 0.03f, Solid(new Color(0.2f, 0.2f, 0.2f), 0.5f, 0.4f), new Vector3(90, 0, 0), 16);
        var lever = new Node3D { Name = "Lever", Position = new Vector3(0, -0.15f, -0.17f), RotationDegrees = new Vector3(35, 0, 0) };
        r.AddChild(lever);
        Cyl(lever, new Vector3(0, -0.09f, 0), 0.011f, 0.18f, Solid(new Color(0.7f, 0.7f, 0.72f), 0.35f, 0.8f), null, 10);
        Ball(lever, new Vector3(0, -0.19f, 0), 0.026f, Solid(new Color(0.08f, 0.08f, 0.08f), 0.4f));
        var lamp = Ball(r, new Vector3(0.18f, 0.29f, -0.145f), 0.016f, Solid(new Color(0.35f, 0.05f, 0.04f), 0.4f));
        lamp.Name = "Lamp";
        Box(r, new Vector3(-0.17f, -0.29f, -0.1415f), new Vector3(0.1f, 0.05f, 0.003f), Solid(new Color(0.95f, 0.8f, 0.1f), 0.6f));   // hazard tag
    }

    /// <summary>A release keyswitch on the wall (0.16 x 0.24 x 0.04 m, front -z): a steel plate and the lock barrel
    /// (node "Barrel" turns about z when the key is turned).</summary>
    static void Keyswitch087(Node3D r)
    {
        Box(r, new Vector3(0, 0, -0.02f), new Vector3(0.16f, 0.24f, 0.04f), Solid(new Color(0.6f, 0.62f, 0.62f), 0.35f, 0.8f));
        var barrel = new Node3D { Name = "Barrel", Position = new Vector3(0, 0.03f, -0.04f) };
        r.AddChild(barrel);
        Cyl(barrel, new Vector3(0, 0, -0.008f), 0.022f, 0.016f, Solid(new Color(0.78f, 0.66f, 0.35f), 0.3f, 0.9f), new Vector3(90, 0, 0), 18);
        Box(barrel, new Vector3(0, 0, -0.020f), new Vector3(0.004f, 0.026f, 0.002f), Solid(new Color(0.05f, 0.05f, 0.05f), 0.5f));
        Box(r, new Vector3(0, -0.07f, -0.0415f), new Vector3(0.11f, 0.03f, 0.003f), Solid(new Color(0.75f, 0.12f, 0.1f), 0.6f));   // the red RELEASE strip
    }

    /// <summary>A wall key safe (0.34 x 0.44 x 0.12 m, front -z) with a card reader beside its door; the door is the
    /// pivot "Lid" (hinged on the left edge, swings about y).</summary>
    static void Lockbox087(Node3D r)
    {
        var steel = Solid(new Color(0.36f, 0.38f, 0.38f), 0.45f, 0.6f);
        Box(r, new Vector3(0, 0, -0.005f), new Vector3(0.34f, 0.44f, 0.01f), steel);      // back
        Box(r, new Vector3(-0.165f, 0, -0.06f), new Vector3(0.01f, 0.44f, 0.1f), steel);
        Box(r, new Vector3(0.165f, 0, -0.06f), new Vector3(0.01f, 0.44f, 0.1f), steel);
        Box(r, new Vector3(0, 0.215f, -0.06f), new Vector3(0.32f, 0.01f, 0.1f), steel);
        Box(r, new Vector3(0, -0.215f, -0.06f), new Vector3(0.32f, 0.01f, 0.1f), steel);
        Box(r, new Vector3(0, 0.08f, -0.06f), new Vector3(0.24f, 0.012f, 0.012f), Solid(new Color(0.75f, 0.75f, 0.75f), 0.3f, 0.9f));   // the hook rail
        var lid = new Node3D { Name = "Lid", Position = new Vector3(-0.17f, 0, -0.1195f) };
        r.AddChild(lid);
        Box(lid, new Vector3(0.17f, 0, 0), new Vector3(0.34f, 0.44f, 0.012f), steel);
        Box(lid, new Vector3(0.3f, 0, -0.012f), new Vector3(0.02f, 0.08f, 0.012f), Solid(new Color(0.15f, 0.15f, 0.15f), 0.5f));   // handle
        // the reader to its right
        Box(r, new Vector3(0.24f, 0.05f, -0.02f), new Vector3(0.07f, 0.12f, 0.04f), Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f));
        Box(r, new Vector3(0.24f, 0.09f, -0.0445f), new Vector3(0.012f, 0.012f, 0.003f), Solid(new Color(0.9f, 0.15f, 0.1f), 0.4f, 0, 1.2f));
        Box(r, new Vector3(0.24f, 0.02f, -0.0445f), new Vector3(0.05f, 0.004f, 0.003f), Solid(new Color(0.02f, 0.02f, 0.02f), 0.5f));   // the card slot
    }

    /// <summary>The 087 release key (item, ~9 cm): a heavy brass barrel key on a red plastic tag.</summary>
    static void Key087(Node3D r)
    {
        var brass = Solid(new Color(0.78f, 0.64f, 0.32f), 0.3f, 0.9f);
        Torus(r, new Vector3(0, 0.004f, 0.025f), 0.012f, 0.004f, brass, null);
        Cyl(r, new Vector3(0, 0.004f, -0.01f), 0.004f, 0.045f, brass, new Vector3(90, 0, 0), 10);
        Box(r, new Vector3(0.005f, 0.004f, -0.026f), new Vector3(0.007f, 0.004f, 0.01f), brass);
        Box(r, new Vector3(0.0f, 0.002f, 0.062f), new Vector3(0.026f, 0.004f, 0.045f), Solid(new Color(0.75f, 0.1f, 0.08f), 0.6f), new Vector3(0, 15, 0));
    }

    /// <summary>Exploration II's camera tape (item): a small black cassette (9.5 x 6 x 1.5 cm) with a white label.</summary>
    static void Tape087(Node3D r)
    {
        Box(r, new Vector3(0, 0.0075f, 0), new Vector3(0.095f, 0.015f, 0.06f), Solid(new Color(0.06f, 0.06f, 0.06f), 0.5f));
        Box(r, new Vector3(0, 0.0165f, 0.004f), new Vector3(0.07f, 0.003f, 0.035f), Solid(new Color(0.88f, 0.87f, 0.82f), 0.8f));
        foreach (int sx in new[] { -1, 1 }) Cyl(r, new Vector3(sx * 0.022f, 0.0165f, -0.019f), 0.006f, 0.003f, Solid(new Color(0.3f, 0.3f, 0.3f), 0.5f), null, 10);
    }

    /// <summary>Exploration II's 75 W flood lamp (item, ~25 cm): a battery block, a carry handle, the reflector bowl
    /// facing -z with its (cracked, dark) lens.</summary>
    static void Lamp087(Node3D r)
    {
        var body = Solid(new Color(0.85f, 0.6f, 0.1f), 0.6f);
        Box(r, new Vector3(0, 0.05f, 0.03f), new Vector3(0.12f, 0.1f, 0.14f), body);
        foreach (int sx in new[] { -1, 1 }) Box(r, new Vector3(sx * 0.05f, 0.13f, 0.03f), new Vector3(0.012f, 0.06f, 0.012f), Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f));
        Box(r, new Vector3(0, 0.163f, 0.03f), new Vector3(0.112f, 0.014f, 0.02f), Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f));
        Cyl(r, new Vector3(0, 0.065f, -0.07f), 0.06f, 0.06f, Solid(new Color(0.2f, 0.2f, 0.2f), 0.4f, 0.6f), new Vector3(90, 0, 0), 20, 0.045f);
        Cyl(r, new Vector3(0, 0.065f, -0.1015f), 0.056f, 0.003f, Solid(new Color(0.75f, 0.75f, 0.7f), 0.15f, 0.2f), new Vector3(90, 0, 0), 20);
    }

    /// <summary>One of D-9035's LED markers (user 2026-12-17: put back, modelled more): a 7 cm battery puck taped to
    /// the concrete: a ribbed black housing with two screws, a slide switch and a battery hatch, a chrome reflector
    /// ring round the red dome "Led", two strips of grey gaffer tape across it holding it down.</summary>
    static void Led087(Node3D r)
    {
        var black = Solid(new Color(0.05f, 0.05f, 0.05f), 0.5f);
        var tape = Solid(new Color(0.42f, 0.43f, 0.44f), 0.7f);
        Cyl(r, new Vector3(0, 0.009f, 0), 0.035f, 0.018f, black, null, 20, 0.031f);   // the housing, bevelled
        for (int k = 0; k < 12; k++)
        {
            float a = k * Mathf.Tau / 12;
            Box(r, new Vector3(Mathf.Cos(a) * 0.0348f, 0.008f, Mathf.Sin(a) * 0.0348f), new Vector3(0.004f, 0.012f, 0.004f), black, new Vector3(0, -Mathf.RadToDeg(a), 0));   // grip ribs
        }
        Cyl(r, new Vector3(0, 0.0185f, 0), 0.018f, 0.003f, Chrome, null, 18);          // the reflector ring
        var led = Ball(r, new Vector3(0, 0.02f, 0), 0.012f, Solid(new Color(0.9f, 0.1f, 0.05f), 0.4f, 0, 2.5f), new Vector3(1, 0.7f, 1));
        led.Name = "Led";
        Ball(r, new Vector3(0, 0.0195f, 0), 0.0135f, Solid(new Color(0.35f, 0.04f, 0.03f, 0.8f), 0.2f), new Vector3(1, 0.55f, 1));   // the dark lens round it (unlit)
        foreach (float x in new[] { -0.022f, 0.022f }) Cyl(r, new Vector3(x, 0.0182f, 0.014f), 0.0028f, 0.002f, Chrome, null, 8);   // screws
        Box(r, new Vector3(0, 0.0182f, -0.024f), new Vector3(0.012f, 0.002f, 0.005f), Solid(new Color(0.8f, 0.8f, 0.78f), 0.5f));   // the slide switch, ON
        Box(r, new Vector3(0, 0.0005f, 0), new Vector3(0.05f, 0.001f, 0.03f), Solid(new Color(0.12f, 0.12f, 0.12f), 0.7f));          // battery hatch (underside edge)
        // the gaffer tape over the rim, onto the floor
        foreach (float a in new[] { 0.6f, 3.9f })
        {
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            float yaw = -Mathf.RadToDeg(a);
            Box(r, d * 0.04f + new Vector3(0, 0.0012f, 0), new Vector3(0.05f, 0.0012f, 0.024f), tape, new Vector3(0, yaw, 0));
            Box(r, d * 0.03f + new Vector3(0, 0.0112f, 0), new Vector3(0.02f, 0.001f, 0.024f), tape, new Vector3(0, yaw, -55));
        }
    }

    /// <summary>The bottom of SCP-087: a heap of SCP-500 pills, a few hundred red capsules in a low cone 50 cm across.</summary>
    static void Pile500(Node3D r)
    {
        var red = Solid(new Color(0.75f, 0.06f, 0.05f), 0.35f);
        var rnd = new System.Random(500);
        float F() => (float)rnd.NextDouble();
        for (int k = 0; k < 260; k++)
        {
            float a = F() * Mathf.Tau, rr = 0.26f * Mathf.Sqrt(F());
            float top = 0.13f * (1 - rr / 0.26f);                     // the cone's surface here
            float y = top * (0.55f + 0.45f * F()) + 0.006f;
            Cyl(r, new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), 0.006f, 0.02f, red,
                new Vector3(F() * 180, F() * 180, F() * 180), 8, 0.006f);
        }
        Cyl(r, new Vector3(0, 0.03f, 0), 0.2f, 0.06f, red, null, 18, 0.05f);   // the solid core, so it reads as a heap
    }

    /// <summary>A 1980s portable cassette recorder (the exploration audio logs): grey body, a cassette behind its
    /// window, six piano keys along the top (RECORD red), a speaker grille, the condenser mic, a carry strap.</summary>
    static void Recorder087(Node3D r)
    {
        var body = Solid(new Color(0.24f, 0.24f, 0.25f), 0.55f);
        var dark = Solid(new Color(0.08f, 0.08f, 0.08f), 0.6f);
        AnnexEquip.RB(r, new Vector3(0, 0.03f, 0), new Vector3(0.16f, 0.06f, 0.24f), 0.008f, body);
        Box(r, new Vector3(0.0f, 0.0605f, 0.035f), new Vector3(0.11f, 0.001f, 0.075f), Solid(new Color(0.2f, 0.22f, 0.24f, 0.75f), 0.1f));   // the cassette window
        Box(r, new Vector3(0.0f, 0.0595f, 0.035f), new Vector3(0.1f, 0.001f, 0.064f), Solid(new Color(0.85f, 0.82f, 0.7f), 0.6f));          // the cassette label inside
        foreach (float x in new[] { -0.025f, 0.025f }) Cyl(r, new Vector3(x, 0.0601f, 0.035f), 0.009f, 0.001f, dark, null, 12);           // its spools
        for (int k = 0; k < 6; k++)
            Box(r, new Vector3(-0.0525f + k * 0.021f, 0.062f, 0.1f), new Vector3(0.018f, 0.008f, 0.03f), k == 0 ? Solid(new Color(0.7f, 0.1f, 0.08f), 0.5f) : Solid(new Color(0.7f, 0.7f, 0.68f), 0.5f));   // keys
        for (int y = 0; y < 6; y++)
            for (int x = 0; x < 8; x++)
                Cyl(r, new Vector3(-0.056f + x * 0.016f, 0.0603f, -0.095f + y * 0.012f), 0.0035f, 0.001f, dark, null, 6);   // the speaker grille
        Box(r, new Vector3(0.06f, 0.0605f, -0.03f), new Vector3(0.02f, 0.001f, 0.03f), dark);                                   // the mic slot
        Box(r, new Vector3(0.081f, 0.03f, 0.06f), new Vector3(0.003f, 0.012f, 0.02f), Solid(new Color(0.6f, 0.6f, 0.58f), 0.5f));   // the volume wheel
        Box(r, new Vector3(-0.0815f, 0.04f, 0f), new Vector3(0.004f, 0.006f, 0.2f), Solid(new Color(0.12f, 0.1f, 0.08f), 0.8f));     // the strap, folded down
    }

    /// <summary>A spiral pencil pad, curled and dirty, a stub of pencil through the spiral (Exploration II's notes).</summary>
    static void Pad087(Node3D r)
    {
        Box(r, new Vector3(0, 0.002f, 0), new Vector3(0.1f, 0.004f, 0.15f), Solid(new Color(0.42f, 0.36f, 0.27f), 0.9f));    // back board
        Box(r, new Vector3(0, 0.0065f, 0.003f), new Vector3(0.098f, 0.005f, 0.142f), Solid(new Color(0.86f, 0.84f, 0.76f), 0.9f));   // the pages
        Box(r, new Vector3(0, 0.0093f, 0.003f), new Vector3(0.098f, 0.0006f, 0.142f), Solid(new Color(0.5f, 0.12f, 0.1f), 0.9f));   // the torn-off cover's red stub
        for (int k = 0; k < 9; k++) Cyl(r, new Vector3(-0.04f + k * 0.01f, 0.007f, -0.072f), 0.005f, 0.002f, Chrome, new Vector3(0, 0, 90), 8, 0.0035f);   // spiral
        Cyl(r, new Vector3(0.0f, 0.0145f, -0.074f), 0.0035f, 0.07f, Solid(new Color(0.85f, 0.7f, 0.2f), 0.6f), new Vector3(0, 0, 90), 6);   // the pencil stub
        Cyl(r, new Vector3(0.039f, 0.0145f, -0.074f), 0.0034f, 0.008f, Solid(new Color(0.8f, 0.65f, 0.5f), 0.8f), new Vector3(0, 0, 90), 6, 0.0008f);
        for (int k = 0; k < 7; k++) Box(r, new Vector3(-0.005f + (k % 3) * 0.004f, 0.0097f, -0.04f + k * 0.014f), new Vector3(0.07f - (k % 2) * 0.02f, 0.0003f, 0.0016f), Solid(new Color(0.25f, 0.25f, 0.27f), 0.9f));   // pencil lines
    }

    /// <summary>A black hardback notebook with a red cloth spine and an elastic band, a biro clipped to it (Exploration IV).</summary>
    static void Notebook087(Node3D r)
    {
        var board = Solid(new Color(0.07f, 0.07f, 0.075f), 0.75f);
        Box(r, new Vector3(0, 0.0015f, 0), new Vector3(0.14f, 0.003f, 0.21f), board);
        Box(r, new Vector3(0.002f, 0.009f, 0), new Vector3(0.134f, 0.012f, 0.204f), Solid(new Color(0.88f, 0.85f, 0.75f), 0.9f));   // the page block
        Box(r, new Vector3(0, 0.0165f, 0), new Vector3(0.14f, 0.003f, 0.21f), board);
        Box(r, new Vector3(-0.069f, 0.009f, 0), new Vector3(0.006f, 0.019f, 0.212f), Solid(new Color(0.45f, 0.06f, 0.05f), 0.8f));   // spine
        Box(r, new Vector3(0.05f, 0.009f, 0), new Vector3(0.006f, 0.0195f, 0.214f), Solid(new Color(0.03f, 0.03f, 0.03f), 0.6f));   // the elastic
        Cyl(r, new Vector3(-0.02f, 0.0202f, 0.0f), 0.004f, 0.14f, Solid(new Color(0.15f, 0.2f, 0.6f), 0.4f), new Vector3(90, 0, 0), 8);   // the biro
        Box(r, new Vector3(-0.02f, 0.0202f, -0.075f), new Vector3(0.003f, 0.002f, 0.03f), Chrome);
    }

    // ------------------------------------------------------------------ SCP-085

    static readonly StandardMaterial3D Pine = Solid(new Color(0.62f, 0.46f, 0.28f), 0.75f);

    static StandardMaterial3D PicMat(string file) => new()
    {
        AlbedoTexture = ScpcbD.World.TextureCache.Load(AssetPath(file)), Roughness = 0.95f,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    /// <summary>A studio easel (0.7 m wide, 1.75 m tall; the drawing faces -z): three pine legs, a ledge, the board with
    /// her 1964 Mustang drawing pinned to it.</summary>
    /// <summary>A studio A-frame easel (user 2026-12-17: "model the easel better"), the canvas facing -z: two splayed
    /// front legs and a centre mast in one plane leaning back 8 degrees, a hinged rear leg with a spreader bar, a cross
    /// brace, a lipped canvas ledge, a top clamp with its wing nut, and the drawing pinned to its board.</summary>
    static void Easel085(Node3D r)
    {
        const float lean = 0.1405f;   // tan 8 degrees
        var n = new Vector3(0, -0.139f, 0.99f);   // the plane's normal, away from the viewer: negative offsets are in front
        Vector3 P(float x, float y, float off = 0) => new Vector3(x, y, -0.2f + lean * y) + n * off;
        var q = new Quaternion(Vector3.Up, new Vector3(0, 1, lean).Normalized());
        var dark = Solid(new Color(0.42f, 0.3f, 0.18f), 0.8f);
        var metal = Solid(new Color(0.35f, 0.35f, 0.37f), 0.4f);
        void Strut(Vector3 a, Vector3 b, float w, float d, Material m)
        {
            var dir = b - a;
            var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w, dir.Length(), d) }, MaterialOverride = m };
            mi.Basis = new Basis(new Quaternion(Vector3.Up, dir.Normalized()));
            mi.Position = (a + b) / 2;
            r.AddChild(mi);
        }
        void Block(Vector3 at, Vector3 size, Material m, bool lean8 = true)
        {
            var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = at };
            if (lean8) mi.Basis = new Basis(q);
            r.AddChild(mi);
        }
        // the front legs (splayed, meeting under the head) and the mast between them
        Strut(P(-0.36f, 0), P(-0.07f, 1.84f), 0.04f, 0.035f, Pine);
        Strut(P(0.36f, 0), P(0.07f, 1.84f), 0.04f, 0.035f, Pine);
        Strut(P(0, 0.42f), P(0, 1.98f), 0.045f, 0.03f, Pine);
        Block(P(0, 1.9f), new Vector3(0.2f, 0.07f, 0.05f), dark);   // the head block, the hinge behind it
        // the cross brace between the front legs (behind the mast)
        Strut(P(-0.3f, 0.42f, 0.03f) + new Vector3(0.0f, 0, 0), P(0.3f, 0.42f, 0.03f), 0.03f, 0.02f, Pine);
        // the rear leg, hinged at the head, and the spreader bar holding it out
        var foot = new Vector3(0, 0, 0.58f);
        var hinge = P(0, 1.86f, 0.05f);
        Strut(hinge, foot, 0.04f, 0.035f, Pine);
        Strut(P(0, 0.5f, 0.03f), hinge.Lerp(foot, (1.86f - 0.5f) / 1.86f), 0.02f, 0.015f, metal);
        // the canvas ledge with its lip, and the top clamp holding the board
        Block(P(0, 0.715f, -0.06f), new Vector3(0.8f, 0.025f, 0.1f), Pine, false);
        Block(P(0, 0.745f, -0.11f), new Vector3(0.8f, 0.05f, 0.014f), Pine, false);
        Block(P(0, 1.585f, -0.04f), new Vector3(0.16f, 0.05f, 0.045f), dark);
        Ball(r, P(0, 1.585f, 0.03f), 0.014f, metal);   // the wing nut, behind the mast
        // the board and the drawing on it
        Block(P(0, 1.15f, -0.026f), new Vector3(0.64f, 0.82f, 0.012f), Solid(new Color(0.8f, 0.72f, 0.58f), 0.9f));
        var pic = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.58f, 0.435f) }, MaterialOverride = PicMat("mustang085.png"), Name = "Canvas" };
        pic.Basis = new Basis(q) * new Basis(Vector3.Up, Mathf.Pi);   // facing -z, leaning with the board
        pic.Position = P(0, 1.2f, -0.035f);
        r.AddChild(pic);
        foreach (float x in new[] { -0.26f, 0.26f }) Ball(r, P(x, 1.4f, -0.04f), 0.008f, Solid(new Color(0.8f, 0.1f, 0.1f), 0.4f));   // drawing pins
    }

    /// <summary>An art-supply shelf (1.2 x 1.8 x 0.4 m, open toward -z): paint pots, brush jars, paper stacks, crayon tins.</summary>
    static void Shelf085(Node3D r)
    {
        foreach (int sx in new[] { -1, 1 }) Box(r, new Vector3(sx * 0.59f, 0.9f, 0), new Vector3(0.02f, 1.8f, 0.4f), Pine);
        Box(r, new Vector3(0, 0.9f, 0.19f), new Vector3(1.16f, 1.8f, 0.02f), Pine);
        string[] pots = { "c33", "38c", "3a3", "ec3", "fff", "a3c" };
        for (int k = 0; k < 4; k++)
        {
            float y = 0.05f + k * 0.45f;
            Box(r, new Vector3(0, y, -0.01f), new Vector3(1.16f, 0.02f, 0.38f), Pine);
            if (k == 3) break;
            for (int j = 0; j < 5; j++)
            {
                float x = -0.45f + j * 0.22f;
                switch ((k + j) % 3)
                {
                    case 0:   // a paint pot
                        Cyl(r, new Vector3(x, y + 0.08f, -0.05f), 0.05f, 0.14f, Solid(new Color(pots[(k * 5 + j) % 6]), 0.5f), null, 14);
                        break;
                    case 1:   // a jar of brushes
                        Cyl(r, new Vector3(x, y + 0.07f, -0.05f), 0.045f, 0.12f, Solid(new Color(0.8f, 0.85f, 0.85f), 0.2f), null, 12);
                        for (int b = 0; b < 3; b++) Cyl(r, new Vector3(x - 0.015f + b * 0.015f, y + 0.19f, -0.05f), 0.005f, 0.14f, Pine, new Vector3(0, 0, -10 + b * 10), 6);
                        break;
                    default:  // paper
                        for (int b = 0; b < 3; b++) Box(r, new Vector3(x, y + 0.016f + b * 0.012f, -0.04f), new Vector3(0.19f, 0.01f, 0.27f), Solid(new Color(0.95f, 0.94f, 0.9f), 0.95f), new Vector3(0, b * 4, 0));
                        break;
                }
            }
        }
    }

    /// <summary>The paper incinerator (0.8 x 1.15 x 0.7 m, hatch toward -z) with its flue up to 2.9 m: a steel cabinet, a
    /// glowing spy-window ("Glow"), a pull-down hatch ("Hatch"), a warning stripe.</summary>
    static void Incin085(Node3D r)
    {
        var steel = Solid(new Color(0.36f, 0.37f, 0.38f), 0.55f, 0.6f);
        var dark = Solid(new Color(0.12f, 0.12f, 0.12f), 0.6f, 0.4f);
        Box(r, new Vector3(0, 0.575f, 0), new Vector3(0.8f, 1.15f, 0.7f), steel);
        Cyl(r, new Vector3(0.15f, 2.025f, 0.1f), 0.12f, 1.75f, steel, null, 16);
        var hatch = Box(r, new Vector3(0, 0.88f, -0.358f), new Vector3(0.5f, 0.3f, 0.016f), dark);
        hatch.Name = "Hatch";
        Box(r, new Vector3(0, 1.04f, -0.37f), new Vector3(0.22f, 0.03f, 0.03f), steel);   // the handle
        var glow = Box(r, new Vector3(0, 0.42f, -0.355f), new Vector3(0.24f, 0.1f, 0.012f), Solid(new Color(1f, 0.45f, 0.1f), 0.4f, 0, 0.4f));
        glow.Name = "Glow";
        Box(r, new Vector3(0, 0.22f, -0.354f), new Vector3(0.76f, 0.06f, 0.01f), Solid(new Color(0.95f, 0.75f, 0.1f), 0.6f));
    }

    /// <summary>The paper search booth (1.6 m wide walk-through frame, 2.4 m tall, 0.5 m deep): scanner posts, a beam with
    /// a red alarm lamp ("Lamp"), a hazard stripe on the floor.</summary>
    static void Booth085(Node3D r)
    {
        var grey = Solid(new Color(0.72f, 0.73f, 0.72f), 0.5f, 0.3f);
        foreach (int sx in new[] { -1, 1 })
        {
            Box(r, new Vector3(sx * 0.72f, 1.15f, 0), new Vector3(0.16f, 2.3f, 0.5f), grey);
            Box(r, new Vector3(sx * 0.638f, 1.2f, 0), new Vector3(0.004f, 1.5f, 0.3f), Solid(new Color(0.15f, 0.2f, 0.25f), 0.3f, 0, 0.3f));   // the scanner strips
        }
        Box(r, new Vector3(0, 2.36f, 0), new Vector3(1.6f, 0.12f, 0.5f), grey);
        var lamp = Cyl(r, new Vector3(0, 2.47f, 0), 0.06f, 0.1f, Solid(new Color(0.5f, 0.05f, 0.05f), 0.3f, 0, 0.2f), null, 14);
        lamp.Name = "Lamp";
        for (int k = 0; k < 6; k++)
            Box(r, new Vector3(-0.53f + k * 0.212f, 0.003f, 0), new Vector3(0.2f, 0.004f, 0.5f), Solid(k % 2 == 0 ? new Color(0.95f, 0.78f, 0.1f) : new Color(0.08f, 0.08f, 0.08f), 0.7f));
    }

    /// <summary>A wall O2 station (0.5 x 0.55 m box on the wall, front toward -z): two yellow masks on coiled hoses.</summary>
    static void O2Panel085(Node3D r)
    {
        Box(r, new Vector3(0, 0, 0.05f), new Vector3(0.5f, 0.55f, 0.1f), Solid(new Color(0.85f, 0.85f, 0.82f), 0.5f));
        var yellow = Solid(new Color(0.95f, 0.78f, 0.15f), 0.5f);
        foreach (int sx in new[] { -1, 1 })
        {
            Cyl(r, new Vector3(sx * 0.12f, -0.28f, -0.03f), 0.008f, 0.3f, Solid(new Color(0.9f, 0.9f, 0.9f), 0.6f), null, 6);
            Cyl(r, new Vector3(sx * 0.12f, -0.45f, -0.05f), 0.05f, 0.06f, yellow, new Vector3(90, 0, 0), 14, 0.03f);
        }
        Box(r, new Vector3(0, 0.18f, -0.0015f), new Vector3(0.4f, 0.1f, 0.003f), Solid(new Color(0.1f, 0.5f, 0.2f), 0.5f));   // the green O2 band
    }

    /// <summary>Cassy's drawing pad (item: 0.3 x 0.4 m, lies flat): card back, a block of paper, a wire spiral along the top.
    /// (She is not painted on it: she moves about, and a blank pad looks the same.)</summary>
    static void Pad085(Node3D r)
    {
        Box(r, new Vector3(0, 0.003f, 0), new Vector3(0.3f, 0.006f, 0.4f), Solid(new Color(0.35f, 0.3f, 0.25f), 0.9f));
        Box(r, new Vector3(0, 0.012f, 0.005f), new Vector3(0.29f, 0.012f, 0.385f), Solid(new Color(0.96f, 0.95f, 0.9f), 0.95f));
        for (int k = 0; k < 12; k++) Torus(r, new Vector3(-0.13f + k * 0.0236f, 0.012f, -0.198f), 0.009f, 0.002f, Solid(new Color(0.7f, 0.7f, 0.72f), 0.3f, 0.8f), new Vector3(0, 90, 0));
    }

    // ------------------------------------------------------------------ SCP-084

    static readonly StandardMaterial3D RackGrey = Solid(new Color(0.42f, 0.44f, 0.42f), 0.6f, 0.3f);
    static readonly StandardMaterial3D Knob084 = Solid(new Color(0.1f, 0.09f, 0.08f), 0.5f);

    /// <summary>A 1960s receiver rack (0.62 x 1.9 x 0.5 m, front toward -z): two receiver units with tuning dials and
    /// amber signal meters, a glowing green frequency strip, a speaker grille, a patch panel. The meters are named
    /// "Meter0".."Meter3" and the strip "Strip" (emissive: the module flickers them).</summary>
    static void Receiver084(Node3D r)
    {
        Box(r, new Vector3(0, 0.95f, 0), new Vector3(0.62f, 1.9f, 0.5f), RackGrey);
        var face = Solid(new Color(0.3f, 0.32f, 0.3f), 0.55f, 0.35f);
        var amber = Solid(new Color(1f, 0.62f, 0.2f), 0.3f, 0, 1.4f);
        var green = Solid(new Color(0.35f, 1f, 0.45f), 0.3f, 0, 1.6f);
        var grille = Solid(new Color(0.16f, 0.16f, 0.15f), 0.9f);
        int m = 0;
        foreach (float y in new[] { 1.45f, 0.95f })
        {
            Box(r, new Vector3(0, y, -0.256f), new Vector3(0.56f, 0.42f, 0.012f), face);           // the unit's front plate
            for (int k = 0; k < 2; k++)
            {
                var meter = Box(r, new Vector3(-0.17f + k * 0.16f, y + 0.09f, -0.265f), new Vector3(0.12f, 0.08f, 0.006f), amber);
                meter.Name = $"Meter{m++}";
                Box(r, new Vector3(-0.17f + k * 0.16f, y + 0.09f, -0.2715f), new Vector3(0.004f, 0.06f, 0.001f), Knob084);   // the needle
            }
            for (int k = 0; k < 4; k++)
                Cyl(r, new Vector3(-0.2f + k * 0.11f, y - 0.1f, -0.276f), 0.03f, 0.028f, Knob084, new Vector3(90, 0, 0), 16);
            Cyl(r, new Vector3(0.19f, y + 0.07f, -0.281f), 0.07f, 0.038f, Knob084, new Vector3(90, 0, 0), 24);   // big tuning knob
        }
        var strip = Box(r, new Vector3(0, 1.74f, -0.264f), new Vector3(0.5f, 0.05f, 0.016f), green);
        strip.Name = "Strip";
        Box(r, new Vector3(0, 0.5f, -0.258f), new Vector3(0.5f, 0.3f, 0.016f), grille);                     // speaker
        for (int k = 0; k < 6; k++) Box(r, new Vector3(0, 0.39f + k * 0.045f, -0.2685f), new Vector3(0.46f, 0.012f, 0.003f), face);
        Box(r, new Vector3(0, 0.2f, -0.257f), new Vector3(0.56f, 0.1f, 0.014f), face);                       // patch panel
        for (int k = 0; k < 8; k++) Cyl(r, new Vector3(-0.21f + k * 0.06f, 0.2f, -0.267f), 0.011f, 0.006f, Knob084, new Vector3(90, 0, 0), 10);
    }

    /// <summary>A reel-to-reel tape deck console (0.6 x 1.25 x 0.45 m, front toward -z): two reels behind a sloped
    /// head cover, VU meters, transport keys. The reels are pivots named "ReelL"/"ReelR" turning about z.</summary>
    static void Reel084(Node3D r)
    {
        Box(r, new Vector3(0, 0.62f, 0), new Vector3(0.6f, 1.25f, 0.45f), RackGrey);
        var face = Solid(new Color(0.22f, 0.22f, 0.21f), 0.5f, 0.3f);
        var metal = Solid(new Color(0.72f, 0.72f, 0.7f), 0.35f, 0.8f);
        var tape = Solid(new Color(0.24f, 0.15f, 0.08f), 0.6f);
        var amber = Solid(new Color(1f, 0.62f, 0.2f), 0.3f, 0, 1.2f);
        Box(r, new Vector3(0, 0.97f, -0.231f), new Vector3(0.56f, 0.5f, 0.012f), face);
        foreach (var (name, x) in new[] { ("ReelL", -0.14f), ("ReelR", 0.14f) })
        {
            var pv = new Node3D { Name = name, Position = new Vector3(x, 1.04f, -0.25f) };
            r.AddChild(pv);
            Cyl(pv, new Vector3(0, 0, -0.004f), 0.11f, 0.006f, metal, new Vector3(90, 0, 0), 28);           // back flange
            Cyl(pv, new Vector3(0, 0, -0.014f), name == "ReelL" ? 0.085f : 0.05f, 0.014f, tape, new Vector3(90, 0, 0), 28);   // the tape pack
            Cyl(pv, new Vector3(0, 0, -0.025f), 0.11f, 0.006f, metal, new Vector3(90, 0, 0), 28);           // front flange
            for (int k = 0; k < 6; k++)   // spokes: six arms from the hub out (not crossing: no shared faces)
            {
                float a = k * Mathf.Tau / 6;
                Box(pv, new Vector3(Mathf.Sin(a) * 0.06f, Mathf.Cos(a) * 0.06f, -0.030f), new Vector3(0.012f, 0.08f, 0.003f), face, new Vector3(0, 0, -Mathf.RadToDeg(a)));
            }
            Cyl(pv, new Vector3(0, 0, -0.041f), 0.018f, 0.012f, metal, new Vector3(90, 0, 0), 12);          // hub
        }
        Box(r, new Vector3(0, 0.82f, -0.246f), new Vector3(0.22f, 0.07f, 0.018f), metal);                 // the head block
        Box(r, new Vector3(-0.17f, 0.82f, -0.2525f), new Vector3(0.1f, 0.006f, 0.004f), tape);          // the tape runs
        Box(r, new Vector3(0.17f, 0.82f, -0.2525f), new Vector3(0.1f, 0.006f, 0.004f), tape);
        foreach (float x in new[] { -0.16f, 0.16f }) Box(r, new Vector3(x, 0.66f, -0.24f), new Vector3(0.1f, 0.06f, 0.008f), amber);
        for (int k = 0; k < 5; k++) Box(r, new Vector3(-0.16f + k * 0.08f, 0.52f, -0.24f), new Vector3(0.06f, 0.035f, 0.02f), k == 2 ? Solid(new Color(0.6f, 0.1f, 0.08f), 0.5f) : Knob084);
    }

    // ------------------------------------------------------------------ SCP-082

    static readonly StandardMaterial3D Gilt = Solid(new Color(0.78f, 0.6f, 0.22f), 0.45f, 0.75f);
    static readonly StandardMaterial3D Velvet = Solid(new Color(0.45f, 0.05f, 0.07f), 0.95f);
    static readonly StandardMaterial3D DarkWood = Solid(new Color(0.24f, 0.13f, 0.07f), 0.7f);

    /// <summary>A gilded throne (1.0 m wide, 1.7 m tall back), red velvet seat and back panel, lion-paw feet, a crest
    /// on top. Faces -z (sitter looks toward -z).</summary>
    static void Throne082(Node3D r)
    {
        // the seat box and its cushion
        Box(r, new Vector3(0, 0.24f, 0), new Vector3(0.9f, 0.4f, 0.7f), Gilt);
        Box(r, new Vector3(0, 0.48f, -0.02f), new Vector3(0.74f, 0.08f, 0.6f), Velvet);
        // the back: a gilt frame with a velvet panel, a curved crest
        Box(r, new Vector3(0, 1.0f, 0.33f), new Vector3(0.88f, 1.4f, 0.08f), Gilt);
        Box(r, new Vector3(0, 1.0f, 0.285f), new Vector3(0.66f, 1.1f, 0.02f), Velvet);
        Cyl(r, new Vector3(0, 1.72f, 0.33f), 0.2f, 0.07f, Gilt, new Vector3(90, 0, 0), 20);
        Ball(r, new Vector3(0, 1.94f, 0.33f), 0.06f, Gilt);
        foreach (int s in new[] { -1, 1 })
        {
            // arms: a rail on two posts, scroll ends
            Box(r, new Vector3(s * 0.48f, 0.72f, -0.02f), new Vector3(0.09f, 0.06f, 0.66f), Gilt);
            Box(r, new Vector3(s * 0.48f, 0.56f, -0.3f), new Vector3(0.06f, 0.28f, 0.06f), Gilt);
            Ball(r, new Vector3(s * 0.48f, 0.74f, -0.36f), 0.055f, Gilt);
            Box(r, new Vector3(s * 0.48f, 0.66f, -0.02f), new Vector3(0.06f, 0.06f, 0.5f), Velvet);
            // finials on the back's corners
            Ball(r, new Vector3(s * 0.43f, 1.76f, 0.33f), 0.05f, Gilt);
            // lion-paw feet
            foreach (float z in new[] { -0.3f, 0.3f }) Ball(r, new Vector3(s * 0.4f, 0.035f, z), 0.06f, Gilt, new Vector3(1, 0.6f, 1.2f));
        }
    }

    /// <summary>A crystal chandelier (1.1 m across), hung from its chain: a gilt ring with eight candle arms, drops of
    /// glass under each, a central column. Origin at the ceiling.</summary>
    static void Chandelier082(Node3D r)
    {
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.95f, 1f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, Metallic = 0.2f };
        var wax = Solid(new Color(0.95f, 0.92f, 0.82f), 0.7f);
        var flame = Solid(new Color(1f, 0.8f, 0.45f), 0.5f, 0, 3f);
        Cyl(r, new Vector3(0, -0.25f, 0), 0.012f, 0.5f, Gilt, null, 6);
        Cyl(r, new Vector3(0, -0.6f, 0), 0.06f, 0.3f, Gilt, null, 12, 0.03f);
        Ball(r, new Vector3(0, -0.8f, 0), 0.09f, Gilt);
        var ring = new List<Vector3>();
        for (int k = 0; k <= 24; k++) { float a = k / 24f * Mathf.Tau; ring.Add(new Vector3(Mathf.Cos(a) * 0.42f, -0.82f, Mathf.Sin(a) * 0.42f)); }
        Tube(r, ring, _ => 0.014f, Gilt, 48, 6);
        for (int k = 0; k < 8; k++)
        {
            float a = k / 8f * Mathf.Tau;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Tube(r, new[] { new Vector3(0, -0.8f, 0), d * 0.25f + new Vector3(0, -0.86f, 0), d * 0.5f + new Vector3(0, -0.78f, 0) }, _ => 0.01f, Gilt, 10, 5);
            Cyl(r, d * 0.5f + new Vector3(0, -0.765f, 0), 0.03f, 0.015f, Gilt, null, 10);
            Cyl(r, d * 0.5f + new Vector3(0, -0.715f, 0), 0.012f, 0.09f, wax, null, 8);
            Ball(r, d * 0.5f + new Vector3(0, -0.655f, 0), 0.01f, flame, new Vector3(1, 1.8f, 1));
            Ball(r, d * 0.42f + new Vector3(0, -0.88f, 0), 0.02f, glass, new Vector3(1, 1.8f, 1));
            Ball(r, d * 0.3f + new Vector3(0, -0.93f, 0), 0.016f, glass, new Vector3(1, 1.8f, 1));
        }
        Ball(r, new Vector3(0, -0.98f, 0), 0.035f, glass, new Vector3(1, 1.6f, 1));
    }

    /// <summary>A costume wardrobe (1.4 x 0.6 x 2.1 m), dark wood with gilt trim, its two doors standing open on a rail of
    /// costumes - velvet, brocade, a uniform - and hat boxes on the shelf. Faces -z (doors open toward -z).</summary>
    static void Wardrobe082(Node3D r)
    {
        var brocade = Solid(new Color(0.55f, 0.45f, 0.2f), 0.8f);
        var navy = Solid(new Color(0.1f, 0.12f, 0.3f), 0.85f);
        var white = Solid(new Color(0.88f, 0.86f, 0.8f), 0.85f);
        var box = Solid(new Color(0.6f, 0.5f, 0.38f), 0.85f);
        Box(r, new Vector3(0, 1.05f, 0.28f), new Vector3(1.32f, 2.08f, 0.04f), DarkWood);   // back, between the sides
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(s * 0.68f, 1.05f, 0), new Vector3(0.04f, 2.1f, 0.6f), DarkWood);
        Box(r, new Vector3(0, 2.12f, 0), new Vector3(1.48f, 0.06f, 0.66f), DarkWood);
        Box(r, new Vector3(0, 0.05f, 0), new Vector3(1.36f, 0.1f, 0.56f), DarkWood);
        Box(r, new Vector3(0, 1.75f, 0.02f), new Vector3(1.3f, 0.03f, 0.52f), DarkWood);   // hat shelf
        Box(r, new Vector3(0, 2.07f, -0.31f), new Vector3(1.44f, 0.04f, 0.02f), Gilt);
        Cyl(r, new Vector3(0, 1.6f, 0.02f), 0.012f, 1.3f, Gilt, new Vector3(0, 0, 90), 8);   // hanging rail
        // the costumes: long slabs hanging from the rail, slightly turned
        var mats = new[] { Velvet, brocade, navy, white, Velvet };
        for (int k = 0; k < 5; k++)
            Box(r, new Vector3(-0.5f + k * 0.25f, 1.08f, 0.02f), new Vector3(0.06f, 1.0f, 0.44f), mats[k], new Vector3(0, -8 + k * 4, 0));
        // hat boxes on the shelf
        Cyl(r, new Vector3(-0.35f, 1.86f, 0.02f), 0.17f, 0.18f, box, null, 16);
        Cyl(r, new Vector3(0.25f, 1.84f, 0.02f), 0.14f, 0.14f, navy, null, 16);
        // the doors, swung open past 100 degrees, gilt panel trim on their faces
        foreach (int s in new[] { -1, 1 })
        {
            var hinge = new Node3D { Position = new Vector3(s * 0.7f, 0, -0.3f), RotationDegrees = new Vector3(0, -s * 105, 0) };   // both swing out toward -z
            r.AddChild(hinge);
            Box(hinge, new Vector3(-s * 0.35f, 1.08f, -0.015f), new Vector3(0.68f, 2.0f, 0.03f), DarkWood);
            Box(hinge, new Vector3(-s * 0.35f, 1.08f, -0.034f), new Vector3(0.5f, 1.6f, 0.008f), Gilt);
            Box(hinge, new Vector3(-s * 0.35f, 1.08f, -0.039f), new Vector3(0.44f, 1.54f, 0.004f), DarkWood);
        }
    }

    /// <summary>A gilded console television, 1970s: a wooden cabinet on legs in a gilt frame, a curved screen (child
    /// "Screen", its material swapped when on), two knobs. Faces -z.</summary>
    static void Tv082(Node3D r)
    {
        var glass = Solid(new Color(0.08f, 0.1f, 0.1f), 0.15f, 0.1f);
        Box(r, new Vector3(0, 0.62f, 0), new Vector3(0.9f, 0.62f, 0.5f), DarkWood);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Cyl(r, new Vector3(sx * 0.38f, 0.15f, sz * 0.18f), 0.02f, 0.3f, DarkWood, null, 8, 0.012f);
        Box(r, new Vector3(-0.1f, 0.63f, -0.252f), new Vector3(0.6f, 0.48f, 0.004f), Gilt);   // the frame
        var screen = Box(r, new Vector3(-0.1f, 0.63f, -0.257f), new Vector3(0.52f, 0.4f, 0.006f), glass);
        screen.Name = "Screen";
        foreach (float y in new[] { 0.75f, 0.6f }) Cyl(r, new Vector3(0.3f, y, -0.26f), 0.03f, 0.03f, Gilt, new Vector3(90, 0, 0), 12);
        Box(r, new Vector3(0.3f, 0.45f, -0.252f), new Vector3(0.14f, 0.12f, 0.004f), Gilt);   // speaker grille plate
        Box(r, new Vector3(0, 0.945f, 0), new Vector3(0.94f, 0.03f, 0.54f), Gilt);
        Cyl(r, new Vector3(0.25f, 1.0f, 0.05f), 0.008f, 0.08f, Gilt, new Vector3(0, 0, 25), 6);   // rabbit ears
        Cyl(r, new Vector3(0.31f, 1.0f, 0.05f), 0.008f, 0.08f, Gilt, new Vector3(0, 0, -25), 6);
    }

    /// <summary>A crown (head-worn, 20 cm across): a gilt band with eight points, red velvet cap, jewels.</summary>
    static void Crown082(Node3D r)
    {
        var ruby = Solid(new Color(0.7f, 0.05f, 0.08f), 0.15f, 0.2f);
        Cyl(r, new Vector3(0, 0.03f, 0), 0.1f, 0.06f, Gilt, null, 24, 0.105f);
        Ball(r, new Vector3(0, 0.05f, 0), 0.085f, Velvet, new Vector3(1, 0.7f, 1));
        for (int k = 0; k < 8; k++)
        {
            float a = k / 8f * Mathf.Tau;
            Cyl(r, new Vector3(Mathf.Cos(a) * 0.1f, 0.09f, Mathf.Sin(a) * 0.1f), 0.014f, 0.05f, Gilt, null, 6, 0.002f);
            Ball(r, new Vector3(Mathf.Cos(a) * 0.104f, 0.03f, Mathf.Sin(a) * 0.104f), 0.01f, k % 2 == 0 ? ruby : Gilt);
        }
        Ball(r, new Vector3(0, 0.12f, 0), 0.018f, Gilt);
    }

    /// <summary>An admiral's bicorne (38 cm long, worn side to side): black felt, gilt edging and cockade.</summary>
    static void Bicorne082(Node3D r)
    {
        var felt = Solid(new Color(0.07f, 0.07f, 0.08f), 0.95f);
        var cockade = Solid(new Color(0.15f, 0.2f, 0.6f), 0.8f);
        // the body of the hat: a flattened ellipsoid, wide side to side, low, thin front to back (the classic crescent)
        Ball(r, new Vector3(0, 0.04f, 0), 0.19f, felt, new Vector3(1, 0.42f, 0.26f));
        Cyl(r, new Vector3(0, 0.015f, 0), 0.095f, 0.03f, felt, null, 16);
        Cyl(r, new Vector3(0.06f, 0.07f, -0.048f), 0.025f, 0.008f, cockade, new Vector3(90, 0, 0), 12);
        Cyl(r, new Vector3(0.06f, 0.07f, -0.053f), 0.009f, 0.004f, Gilt, new Vector3(90, 0, 0), 8);
    }

    /// <summary>A plumed cavalier's hat: a wide brim, a low crown, a white ostrich plume curling over the side.</summary>
    static void Plumed082(Node3D r)
    {
        var felt = Solid(new Color(0.3f, 0.08f, 0.12f), 0.95f);
        var plume = Solid(new Color(0.95f, 0.93f, 0.88f), 1f);
        Cyl(r, new Vector3(0, 0.012f, 0), 0.2f, 0.012f, felt, null, 24);
        Cyl(r, new Vector3(0, 0.06f, 0), 0.095f, 0.09f, felt, null, 20, 0.085f);
        Cyl(r, new Vector3(0, 0.025f, 0), 0.098f, 0.02f, Gilt, null, 20);
        var pts = new List<Vector3>();
        for (int k = 0; k <= 8; k++) { float t = k / 8f; pts.Add(new Vector3(-0.06f + t * 0.25f, 0.07f + Mathf.Sin(t * 2.6f) * 0.09f, 0.04f - t * 0.05f)); }
        Tube(r, pts, t => 0.03f * (1 - 0.7f * t), plume, 16, 8);
    }

    /// <summary>A folded costume piece (inventory item, items lie along z): red velvet with a gilt braid and a brooch.</summary>
    static void Costume082(Node3D r)
    {
        Box(r, new Vector3(0, 0.02f, 0), new Vector3(0.22f, 0.04f, 0.3f), Velvet);
        Box(r, new Vector3(0, 0.041f, 0.06f), new Vector3(0.224f, 0.004f, 0.02f), Gilt);
        Ball(r, new Vector3(0.05f, 0.045f, -0.06f), 0.018f, Gilt, new Vector3(1, 0.4f, 1));
    }

    // ------------------------------------------------------------------ SCP-081

    /// <summary>A lab rat (~0.2 m nose to rump), grey-brown, facing -z: a pear body, tapered head, pink ears, nose and
    /// feet, a tail curving behind along the floor.</summary>
    static void Rat081(Node3D r)
    {
        var fur = Solid(new Color(0.3f, 0.27f, 0.24f), 0.95f);
        var skin = Solid(new Color(0.66f, 0.47f, 0.45f), 0.75f);
        var eye = Solid(new Color(0.03f, 0.01f, 0.01f), 0.2f);
        var body = Lathe(new Vector2[] { new(0.001f, 0), new(0.026f, 0.012f), new(0.04f, 0.045f), new(0.042f, 0.08f), new(0.036f, 0.11f), new(0.026f, 0.13f), new(0.02f, 0.14f) }, 14);
        Inst(body, fur, r, new Vector3(0, 0.038f, 0.07f), new Vector3(-90, 0, 0), new Vector3(1, 1, 0.85f));
        var head = Lathe(new Vector2[] { new(0.021f, 0), new(0.024f, 0.015f), new(0.019f, 0.035f), new(0.011f, 0.055f), new(0.004f, 0.066f), new(0.001f, 0.068f) }, 12);
        Inst(head, fur, r, new Vector3(0, 0.045f, -0.065f), new Vector3(-80, 0, 0), new Vector3(1, 1, 0.85f));
        Ball(r, new Vector3(0, 0.035f, -0.132f), 0.0055f, skin);
        foreach (float sx in new[] { -1f, 1f })
        {
            Inst(new SphereMesh { Radius = 0.012f, Height = 0.024f, RadialSegments = 8, Rings = 4 }, skin, r, new Vector3(sx * 0.016f, 0.066f, -0.075f), new Vector3(0, -sx * 30, sx * 25), new Vector3(1, 1, 0.25f));
            Ball(r, new Vector3(sx * 0.0135f, 0.056f, -0.1f), 0.0042f, eye);
            foreach (float fz in new[] { -0.045f, 0.035f })
                Inst(new SphereMesh { Radius = 0.009f, Height = 0.018f, RadialSegments = 8, Rings = 4 }, skin, r, new Vector3(sx * 0.03f, 0.005f, fz), null, new Vector3(1, 0.5f, 1.5f));
        }
        var pts = new List<Vector3>();
        for (int k = 0; k <= 8; k++) pts.Add(new Vector3(Mathf.Sin(k * 0.35f) * 0.05f, 0.012f - k * 0.0012f, 0.068f + k * 0.026f));
        Tube(r, pts, t => 0.005f * (1 - 0.8f * t), skin, 16, 6);
    }

    /// <summary>What is left of someone after SCP-081: a low heap of grey-white ash with a scorched ring round it and
    /// a few charred scraps (a shoe sole, a twist of fabric). Flat on the floor, ~1.1 m across.</summary>
    static void Ash081(Node3D r)
    {
        var scorch = Solid(new Color(0.07f, 0.065f, 0.06f), 1f);
        var ash = Solid(new Color(0.62f, 0.6f, 0.57f), 1f);
        var ash2 = Solid(new Color(0.45f, 0.43f, 0.41f), 1f);
        var char_ = Solid(new Color(0.12f, 0.1f, 0.09f), 0.9f);
        Cyl(r, new Vector3(0, 0.002f, 0), 0.55f, 0.003f, scorch, null, 20);
        var heap = Lathe(new Vector2[] { new(0.36f, 0), new(0.3f, 0.03f), new(0.2f, 0.07f), new(0.1f, 0.095f), new(0.001f, 0.1f) }, 16);
        Inst(heap, ash, r, new Vector3(0.03f, 0.004f, 0.05f), null, new Vector3(1, 1, 1.4f));
        Ball(r, new Vector3(-0.22f, 0.006f, -0.3f), 0.09f, ash2, new Vector3(1, 0.25f, 1.3f));
        Ball(r, new Vector3(0.2f, 0.006f, 0.38f), 0.07f, ash2, new Vector3(1.4f, 0.25f, 1));
        Box(r, new Vector3(0.2f, 0.016f, -0.28f), new Vector3(0.09f, 0.02f, 0.26f), char_, new Vector3(0, 25, 0));   // a shoe sole
        Box(r, new Vector3(-0.27f, 0.012f, 0.15f), new Vector3(0.14f, 0.012f, 0.05f), char_, new Vector3(0, -40, 8));  // fabric
    }

    /// <summary>A glass insulin ampoule in a little card sleeve, items lie along z (~7 cm).</summary>
    static void Insulin081(Node3D r)
    {
        var card = Solid(new Color(0.92f, 0.92f, 0.88f), 0.85f);
        var stripe = Solid(new Color(0.2f, 0.45f, 0.75f), 0.8f);
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.9f, 0.95f, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f };
        var liquid = Solid(new Color(0.9f, 0.88f, 0.75f), 0.3f);
        Box(r, new Vector3(0, 0.006f, 0.01f), new Vector3(0.028f, 0.012f, 0.05f), card);
        Box(r, new Vector3(0, 0.0125f, 0.0f), new Vector3(0.029f, 0.002f, 0.012f), stripe);
        Cyl(r, new Vector3(0, 0.022f, -0.005f), 0.0065f, 0.05f, glass, new Vector3(90, 0, 0), 12);
        Cyl(r, new Vector3(0, 0.022f, 0.002f), 0.0055f, 0.03f, liquid, new Vector3(90, 0, 0), 12);
        Cyl(r, new Vector3(0, 0.022f, -0.035f), 0.0028f, 0.012f, glass, new Vector3(90, 0, 0), 10, 0.0015f);
    }

    /// <summary>A foil-wrapped emergency ration bar (13 cm), its label band round the middle.</summary>
    static void Ration081(Node3D r)
    {
        var foil = Solid(new Color(0.62f, 0.6f, 0.55f), 0.45f, 0.6f);
        var band = Solid(new Color(0.55f, 0.42f, 0.18f), 0.85f);
        Box(r, new Vector3(0, 0.011f, 0), new Vector3(0.05f, 0.022f, 0.13f), foil);
        Box(r, new Vector3(0, 0.011f, 0.01f), new Vector3(0.052f, 0.024f, 0.06f), band);
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(0, 0.011f, s * 0.07f), new Vector3(0.044f, 0.004f, 0.012f), foil);   // crimped ends
    }

    /// <summary>A ceiling UV lamp bank: a steel housing (1.2 x 0.3 m) with four violet tubes behind a guard grille,
    /// hung 10 cm off the ceiling on two rods. Origin at the ceiling.</summary>
    static void UvBank081(Node3D r)
    {
        var steel = Solid(new Color(0.55f, 0.57f, 0.58f), 0.55f, 0.6f);
        var tube = Solid(new Color(0.55f, 0.3f, 1f), 0.3f, 0, 3f);
        var grille = Solid(new Color(0.2f, 0.2f, 0.22f), 0.5f, 0.5f);
        foreach (int s in new[] { -1, 1 }) Cyl(r, new Vector3(s * 0.45f, -0.05f, 0), 0.008f, 0.1f, steel, null, 8);
        Box(r, new Vector3(0, -0.125f, 0), new Vector3(1.2f, 0.05f, 0.3f), steel);
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(0, -0.165f, s * 0.14f), new Vector3(1.2f, 0.03f, 0.02f), steel);
        for (int k = 0; k < 4; k++) Cyl(r, new Vector3(0, -0.17f, -0.09f + k * 0.06f), 0.012f, 1.1f, tube, new Vector3(0, 0, 90), 10);
        for (int k = 0; k < 7; k++) Box(r, new Vector3(-0.54f + k * 0.18f, -0.19f, 0), new Vector3(0.012f, 0.008f, 0.27f), grille);
    }

    /// <summary>A wire rat cage on a shelf (0.45 x 0.3 x 0.28 m): a steel tray, wire walls and lid, a water bottle,
    /// wood shavings. Open: the lid hinged up and back, the shavings scattered.</summary>
    static void Cage081(Node3D r, bool open)
    {
        var tray = Solid(new Color(0.5f, 0.52f, 0.54f), 0.5f, 0.6f);
        var wire = Solid(new Color(0.7f, 0.72f, 0.74f), 0.45f, 0.7f);
        var shav = Solid(new Color(0.78f, 0.66f, 0.45f), 1f);
        var bottle = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.85f, 0.95f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.2f };
        Box(r, new Vector3(0, 0.025f, 0), new Vector3(0.45f, 0.05f, 0.3f), tray);
        Box(r, new Vector3(0, 0.054f, 0), new Vector3(0.42f, 0.008f, 0.27f), shav);
        for (int k = 0; k <= 9; k++)
        {
            float x = -0.22f + k * 0.0489f;
            foreach (int s in new[] { -1, 1 }) Cyl(r, new Vector3(x, 0.165f, s * 0.148f), 0.0016f, 0.23f, wire, null, 4);
        }
        for (int k = 0; k <= 6; k++)
        {
            float z = -0.145f + k * 0.0483f;
            foreach (int s in new[] { -1, 1 }) Cyl(r, new Vector3(s * 0.222f, 0.165f, z), 0.0016f, 0.23f, wire, null, 4);
        }
        foreach (float y in new[] { 0.062f, 0.28f })
            foreach (int s in new[] { -1, 1 })
            {
                Box(r, new Vector3(0, y, s * 0.148f), new Vector3(0.45f, 0.004f, 0.004f), wire);
                Box(r, new Vector3(s * 0.222f, y + 0.005f, 0), new Vector3(0.004f, 0.004f, 0.3f), wire);   // a wire's thickness above the long rails
            }
        // the lid: a wire grid, flat, or hinged at the back and swung up
        var lid = new Node3D { Position = new Vector3(0, 0.282f, 0.148f), RotationDegrees = new Vector3(open ? 70 : 0, 0, 0) };
        r.AddChild(lid);
        for (int k = 0; k <= 9; k++) Cyl(lid, new Vector3(-0.22f + k * 0.0489f, 0, -0.148f), 0.0016f, 0.296f, wire, new Vector3(90, 0, 0), 4);
        Box(lid, new Vector3(0, 0.003f, -0.296f), new Vector3(0.45f, 0.004f, 0.004f), wire);
        // the water bottle clipped to the side
        Cyl(r, new Vector3(0.18f, 0.21f, 0.165f), 0.022f, 0.1f, bottle, null, 10);
        Cyl(r, new Vector3(0.18f, 0.145f, 0.16f), 0.004f, 0.04f, wire, new Vector3(20, 0, 0), 6);
        if (open) for (int k = 0; k < 4; k++) Ball(r, new Vector3(-0.15f + k * 0.11f, 0.051f, -0.2f - (k % 2) * 0.04f), 0.02f, shav, new Vector3(1, 0.2f, 1));
    }

    /// <summary>The airlock's decontamination shower stall (1.1 x 1.1 m, 2.4 m high): a drained steel floor tray, three
    /// steel corner posts, a spray ring overhead, a pull handle, a UV strip lamp along each side. The open side is -z.</summary>
    static void Shower081(Node3D r)
    {
        var steel = Solid(new Color(0.6f, 0.62f, 0.63f), 0.45f, 0.65f);
        var dark = Solid(new Color(0.18f, 0.18f, 0.19f), 0.5f, 0.5f);
        var uv = Solid(new Color(0.55f, 0.3f, 1f), 0.3f, 0, 2.5f);
        var yel = Solid(new Color(0.85f, 0.7f, 0.1f), 0.7f);
        Box(r, new Vector3(0, 0.03f, 0), new Vector3(1.1f, 0.06f, 1.1f), steel);
        Cyl(r, new Vector3(0, 0.062f, 0), 0.08f, 0.004f, dark, null, 16);   // the drain
        foreach (var (x, z) in new[] { (-0.53f, 0.53f), (0.53f, 0.53f), (-0.53f, -0.53f), (0.53f, -0.53f) })
            Box(r, new Vector3(x, 1.23f, z), new Vector3(0.05f, 2.34f, 0.05f), steel);
        // the top frame: side rails run between the posts' tops, the cross rails a little lower and slimmer (no shared faces)
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(s * 0.53f, 2.37f, 0), new Vector3(0.04f, 0.044f, 1.01f), steel);
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(0, 2.33f, s * 0.53f), new Vector3(1.01f, 0.036f, 0.036f), steel);
        // the spray ring and its heads
        var ring = new List<Vector3>();
        for (int k = 0; k <= 16; k++) { float a = k / 16f * Mathf.Tau; ring.Add(new Vector3(Mathf.Cos(a) * 0.3f, 2.25f, Mathf.Sin(a) * 0.3f)); }
        Tube(r, ring, _ => 0.012f, steel, 32, 6);
        Cyl(r, new Vector3(0, 2.32f, 0.27f), 0.012f, 0.12f, steel, null, 6);
        for (int k = 0; k < 6; k++) { float a = k / 6f * Mathf.Tau; Cyl(r, new Vector3(Mathf.Cos(a) * 0.3f, 2.22f, Mathf.Sin(a) * 0.3f), 0.016f, 0.03f, dark, null, 8); }
        // the UV strips on the two side posts' inner faces
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(s * 0.49f, 1.5f, 0), new Vector3(0.025f, 1.2f, 0.04f), uv);
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(s * 0.515f, 1.5f, 0), new Vector3(0.02f, 1.26f, 0.08f), dark);
        // the pull handle on its chain, the hazard band on the tray's lip
        Cyl(r, new Vector3(0.35f, 1.95f, 0.35f), 0.004f, 0.5f, steel, null, 4);
        Box(r, new Vector3(0.35f, 1.68f, 0.35f), new Vector3(0.12f, 0.03f, 0.03f), yel);
        Box(r, new Vector3(0, 0.035f, -0.556f), new Vector3(1.1f, 0.05f, 0.012f), yel);
    }

    /// <summary>The armory bandolier (user 2026-12-17): a coiled olive webbing belt with two rows of three pouches,
    /// laid flat (items lie along z). The pouches' flaps are snapped shut.</summary>
    static void Bandolier(Node3D r)
    {
        var web = Solid(new Color(0.27f, 0.29f, 0.2f), 0.9f);
        var flap = Solid(new Color(0.23f, 0.25f, 0.17f), 0.9f);
        var snap = Solid(new Color(0.12f, 0.12f, 0.12f), 0.4f, 0.6f);
        // the belt, folded back on itself under the pouches
        Box(r, new Vector3(0, 0.004f, 0), new Vector3(0.05f, 0.008f, 0.36f), web);
        Box(r, new Vector3(0.075f, 0.004f, 0.02f), new Vector3(0.05f, 0.008f, 0.3f), web, new Vector3(0, 6, 0));
        Box(r, new Vector3(0.03f, 0.009f, -0.19f), new Vector3(0.11f, 0.006f, 0.05f), web, new Vector3(0, 28, 0));
        // the buckle
        Box(r, new Vector3(0, 0.011f, 0.17f), new Vector3(0.056f, 0.006f, 0.03f), snap);
        // two rows of three pouches across the belt
        for (int row = 0; row < 2; row++)
            for (int k = 0; k < 3; k++)
            {
                var c = new Vector3(-0.045f + row * 0.1f, 0.031f, -0.1f + k * 0.095f);
                Box(r, c, new Vector3(0.085f, 0.044f, 0.078f), web);
                Box(r, c + new Vector3(0, 0.0235f, -0.004f), new Vector3(0.089f, 0.004f, 0.072f), flap);
                Box(r, c + new Vector3(-0.044f, 0.012f, 0), new Vector3(0.004f, 0.018f, 0.02f), flap);
                Cyl(r, c + new Vector3(-0.047f, 0.012f, 0), 0.006f, 0.003f, snap, new Vector3(0, 0, 90), 10);
            }
    }

    // SCP-086's eight parts are 1978 office equipment that is partly human tissue: under the plastic, here and there,
    // a seam of something pale and fleshy, faintly moist. The tissue material is shared.
    static StandardMaterial3D Flesh => _flesh ??= Solid(new Color(0.78f, 0.6f, 0.55f), 0.35f);
    static StandardMaterial3D? _flesh;
    static StandardMaterial3D Bakelite(Color c) => Solid(c, 0.35f);
    static StandardMaterial3D Chrome => Solid(new Color(0.78f, 0.78f, 0.8f), 0.25f, 0.9f);

    /// <summary>SCP-086-1: a black 1970s rotary desk phone. Named "Handset" (lifts off the cradle) and "Dial".</summary>
    // ---- Office A-19 as it was in 1978 (user 2026-12-17: "make everything in this room modeled according to lore")
    static readonly StandardMaterial3D Walnut = Solid(new Color(0.3f, 0.17f, 0.09f), 0.55f);
    static readonly StandardMaterial3D Brass = Solid(new Color(0.72f, 0.56f, 0.26f), 0.35f, 0.8f);
    static readonly StandardMaterial3D Hide = Solid(new Color(0.26f, 0.14f, 0.08f), 0.5f);   // oxblood leather
    static readonly StandardMaterial3D Baize = Solid(new Color(0.12f, 0.24f, 0.15f), 0.9f);   // the desk's green leather inlay

    /// <summary>The administrator's walnut pedestal desk (1.5 x 0.78 m, top 0.76): two pedestals of drawers with brass
    /// pulls, a green leather writing inlay, a modesty panel. The sitter's side (drawer fronts) is -z, as "desk".</summary>
    static void Desk086(Node3D r)
    {
        Box(r, new Vector3(0, 0.765f, 0), new Vector3(1.5f, 0.03f, 0.78f), Walnut);
        Box(r, new Vector3(0, 0.7815f, 0.02f), new Vector3(1.1f, 0.003f, 0.5f), Baize);   // inlay 1.5 mm proud of the top
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * 0.53f;
            Box(r, new Vector3(x, 0.375f, 0.01f), new Vector3(0.42f, 0.748f, 0.72f), Walnut);
            for (int k = 0; k < 3; k++)
            {
                float y = 0.6f - k * 0.22f;
                Box(r, new Vector3(x, y, -0.352f), new Vector3(0.38f, 0.19f, 0.012f), Walnut);   // drawer front, 2 mm proud
                Box(r, new Vector3(x, y, -0.364f), new Vector3(0.1f, 0.014f, 0.012f), Brass);    // pull
            }
            Box(r, new Vector3(x, 0.015f, 0.01f), new Vector3(0.44f, 0.03f, 0.74f), DarkWood);   // plinth
        }
        Box(r, new Vector3(0, 0.66f, -0.355f), new Vector3(0.6f, 0.1f, 0.012f), Walnut);   // centre drawer
        Box(r, new Vector3(0, 0.66f, -0.366f), new Vector3(0.12f, 0.014f, 0.012f), Brass);
        Box(r, new Vector3(0, 0.45f, 0.35f), new Vector3(0.64f, 0.5f, 0.02f), Walnut);    // modesty panel
    }

    /// <summary>A 1970s executive swivel chair: five-star base on casters, a padded high back in buttoned oxblood
    /// leather, padded arms. Faces -z (its back toward +z), as "chair048".</summary>
    static void Chair086(Node3D r)
    {
        var black = Solid(new Color(0.08f, 0.08f, 0.08f), 0.5f);
        for (int k = 0; k < 5; k++)
        {
            float a = k * Mathf.Tau / 5;
            var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            Box(r, d * 0.17f + new Vector3(0, 0.07f, 0), new Vector3(0.05f, 0.03f, 0.34f), Chrome, new Vector3(0, Mathf.RadToDeg(a), 0));
            Ball(r, d * 0.33f + new Vector3(0, 0.03f, 0), 0.03f, black);
        }
        Cyl(r, new Vector3(0, 0.25f, 0), 0.028f, 0.34f, Chrome, null, 14);
        AnnexEquip.RB(r, new Vector3(0, 0.46f, 0), new Vector3(0.52f, 0.09f, 0.5f), 0.035f, Hide);          // seat cushion
        AnnexEquip.RB(r, new Vector3(0, 0.86f, 0.25f), new Vector3(0.5f, 0.72f, 0.09f), 0.04f, Hide, new Vector3(-8, 0, 0));   // the high back
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++)   // the buttons
            Ball(r, new Vector3(-0.14f + i * 0.14f, 0.68f + j * 0.18f, 0.2f + j * 0.025f), 0.011f, Hide);
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * 0.25f, 0.58f, 0.02f), new Vector3(0.03f, 0.2f, 0.04f), Chrome);
            AnnexEquip.RB(r, new Vector3(s * 0.25f, 0.69f, 0.0f), new Vector3(0.07f, 0.04f, 0.36f), 0.015f, Hide);
        }
    }

    /// <summary>The secretary's desk: a plainer single-pedestal walnut desk with a typing return. Sitter side -z.</summary>
    static void SecDesk086(Node3D r)
    {
        Box(r, new Vector3(0, 0.765f, 0), new Vector3(1.3f, 0.03f, 0.7f), Walnut);
        Box(r, new Vector3(0.43f, 0.375f, 0.01f), new Vector3(0.4f, 0.748f, 0.64f), Walnut);
        for (int k = 0; k < 3; k++)
        {
            Box(r, new Vector3(0.43f, 0.6f - k * 0.22f, -0.312f), new Vector3(0.36f, 0.19f, 0.012f), Walnut);
            Box(r, new Vector3(0.43f, 0.6f - k * 0.22f, -0.324f), new Vector3(0.09f, 0.014f, 0.012f), Brass);
        }
        foreach (float z in new[] { -0.3f, 0.3f }) Box(r, new Vector3(-0.6f, 0.375f, z), new Vector3(0.04f, 0.748f, 0.04f), DarkWood);
        Box(r, new Vector3(-0.15f, 0.45f, 0.32f), new Vector3(0.84f, 0.5f, 0.02f), Walnut);
    }

    /// <summary>An office typewriter of the time (IBM Selectric-ish, 0.4 m wide), a sheet in the platen. Faces -z.</summary>
    static void Typewriter086(Node3D r)
    {
        var body = Solid(new Color(0.55f, 0.42f, 0.28f), 0.45f);   // the tan of the era
        var key = Solid(new Color(0.12f, 0.12f, 0.12f), 0.5f);
        AnnexEquip.RB(r, new Vector3(0, 0.05f, 0), new Vector3(0.4f, 0.1f, 0.34f), 0.025f, body);
        AnnexEquip.RB(r, new Vector3(0, 0.09f, 0.08f), new Vector3(0.36f, 0.06f, 0.14f), 0.02f, body);   // the top cover
        for (int row = 0; row < 4; row++)
            for (int k = 0; k < 11 - (row == 3 ? 4 : 0); k++)
                Box(r, new Vector3(-0.15f + k * 0.03f + row * 0.008f + (row == 3 ? 0.06f : 0), 0.103f + row * 0.008f, -0.13f + row * 0.025f), new Vector3(0.022f, 0.008f, 0.02f), key);
        Cyl(r, new Vector3(0, 0.125f, 0.12f), 0.022f, 0.42f, key, new Vector3(0, 0, 90), 16);   // the platen
        foreach (int s in new[] { -1, 1 }) Cyl(r, new Vector3(s * 0.225f, 0.125f, 0.12f), 0.014f, 0.03f, key, new Vector3(0, 0, 90), 12);   // knobs
        Box(r, new Vector3(0, 0.25f, 0.135f), new Vector3(0.21f, 0.24f, 0.002f), Solid(new Color(0.95f, 0.94f, 0.9f), 0.9f), new Vector3(-12, 0, 0));   // the sheet
    }

    /// <summary>A round electric wall clock, stopped (its back on the wall at z = 0, face toward +z).</summary>
    static void Clock086(Node3D r)
    {
        var black = Solid(new Color(0.08f, 0.08f, 0.08f), 0.5f);
        Cyl(r, new Vector3(0, 0, 0.02f), 0.16f, 0.04f, Chrome, new Vector3(90, 0, 0), 32);
        Cyl(r, new Vector3(0, 0, 0.041f), 0.145f, 0.004f, Solid(new Color(0.93f, 0.92f, 0.86f), 0.8f), new Vector3(90, 0, 0), 32);
        for (int k = 0; k < 12; k++)
        {
            float a = k * Mathf.Tau / 12;
            Box(r, new Vector3(Mathf.Sin(a) * 0.125f, Mathf.Cos(a) * 0.125f, 0.045f), new Vector3(0.008f, k % 3 == 0 ? 0.03f : 0.015f, 0.003f), black, new Vector3(0, 0, -Mathf.RadToDeg(a)));
        }
        // stopped at 4:17 (as the article's 1978 office was sealed)
        Box(r, new Vector3(Mathf.Sin(2.24f) * 0.04f, Mathf.Cos(2.24f) * 0.04f, 0.048f), new Vector3(0.012f, 0.08f, 0.003f), black, new Vector3(0, 0, -Mathf.RadToDeg(2.24f)));
        Box(r, new Vector3(Mathf.Sin(1.78f) * 0.055f, Mathf.Cos(1.78f) * 0.055f, 0.051f), new Vector3(0.008f, 0.11f, 0.003f), black, new Vector3(0, 0, -Mathf.RadToDeg(1.78f)));
    }

    /// <summary>A brass banker's lamp with a green glass shade (unlit).</summary>
    static void Lamp086(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.01f, 0), 0.08f, 0.02f, Brass, null, 20);
        Cyl(r, new Vector3(0, 0.18f, 0), 0.01f, 0.32f, Brass, null, 10);
        Box(r, new Vector3(0, 0.34f, -0.06f), new Vector3(0.012f, 0.012f, 0.12f), Brass);
        var shade = Solid(new Color(0.08f, 0.38f, 0.2f), 0.2f);
        Cyl(r, new Vector3(0, 0.36f, -0.12f), 0.05f, 0.28f, shade, new Vector3(0, 0, 90), 16);
        Box(r, new Vector3(0, 0.335f, -0.12f), new Vector3(0.27f, 0.006f, 0.06f), Solid(new Color(0.9f, 0.86f, 0.7f), 0.6f));   // the opal underside
        Cyl(r, new Vector3(0.12f, 0.29f, -0.06f), 0.004f, 0.06f, Brass, null, 6);   // the pull chain
    }

    static void Phone086(Node3D r)
    {
        var black = Bakelite(new Color(0.06f, 0.06f, 0.065f));
        var cream = Solid(new Color(0.9f, 0.88f, 0.8f), 0.6f);
        // the body: a sloped wedge, built of a low block and a tilted top
        Box(r, new Vector3(0, 0.033f, 0), new Vector3(0.2f, 0.054f, 0.22f), black);   // sits on the felt pad (no shared bottom face)
        Box(r, new Vector3(0, 0.07f, 0.01f), new Vector3(0.18f, 0.03f, 0.17f), black, new Vector3(-14, 0, 0));
        Box(r, new Vector3(0, 0.003f, 0), new Vector3(0.19f, 0.006f, 0.21f), Solid(new Color(0.2f, 0.2f, 0.2f), 0.9f));   // felt pad
        // the dial on the sloped front: a cream face, a black finger wheel with ten holes, a chrome finger stop
        var dial = new Node3D { Name = "Dial", Position = new Vector3(0, 0.088f, -0.04f), RotationDegrees = new Vector3(-14, 0, 0) };
        r.AddChild(dial);
        Cyl(dial, new Vector3(0, 0, 0), 0.06f, 0.006f, cream, null, 28);
        Cyl(dial, new Vector3(0, 0.005f, 0), 0.058f, 0.004f, black, null, 28);
        for (int k = 0; k < 10; k++)
        {
            float a = Mathf.DegToRad(60 + k * 27);
            Cyl(dial, new Vector3(Mathf.Cos(a) * 0.04f, 0.0075f, Mathf.Sin(a) * 0.04f), 0.008f, 0.002f, cream, null, 12);
        }
        Cyl(dial, new Vector3(0, 0.008f, 0), 0.016f, 0.003f, cream, null, 18);   // the number card in the middle
        Box(dial, new Vector3(0.05f, 0.01f, 0.03f), new Vector3(0.004f, 0.008f, 0.018f), Chrome, new Vector3(0, -40, 0));
        // the cradle prongs and the handset across them
        foreach (int s in new[] { -1, 1 })
            Box(r, new Vector3(s * 0.065f, 0.1f, 0.05f), new Vector3(0.03f, 0.03f, 0.05f), black);
        var hs = new Node3D { Name = "Handset", Position = new Vector3(0, 0.125f, 0.05f) };
        r.AddChild(hs);
        Box(hs, Vector3.Zero, new Vector3(0.15f, 0.022f, 0.035f), black);
        foreach (int s in new[] { -1, 1 })
            Ball(hs, new Vector3(s * 0.09f, -0.008f, 0), 0.026f, black, new Vector3(1f, 0.7f, 1.05f));   // ear and mouth cups
        // the coiled cord off the left side, and a pale fleshy seam where the case meets the felt
        AnnexMesh.Tube(r, new[] { new Vector3(-0.1f, 0.03f, 0.08f), new Vector3(-0.13f, 0.02f, 0.1f), new Vector3(-0.12f, 0.06f, 0.07f), new Vector3(-0.09f, 0.11f, 0.05f) }, _ => 0.005f, black, 24, 6);
        Box(r, new Vector3(0, 0.008f, -0.108f), new Vector3(0.17f, 0.006f, 0.008f), Flesh);
    }

    /// <summary>SCP-086-2: a crank pencil sharpener clamped to the desk edge, its clear shavings drum half full.</summary>
    static void Sharpener086(Node3D r)
    {
        // (user 2026-12-17: "model scp-086 more") a Boston-style crank sharpener: the guide dial in front (-z), the crank
        // on the right, the clear shavings drawer behind, half full; screwed to a walnut block
        var body = Solid(new Color(0.55f, 0.56f, 0.58f), 0.4f, 0.6f);
        var black = Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f);
        Box(r, new Vector3(0, 0.008f, 0), new Vector3(0.09f, 0.016f, 0.14f), Walnut);                                   // the block
        AnnexEquip.RB(r, new Vector3(0, 0.055f, -0.01f), new Vector3(0.07f, 0.075f, 0.075f), 0.012f, body);          // the cutter housing
        Cyl(r, new Vector3(0, 0.058f, -0.05f), 0.032f, 0.008f, body, new Vector3(90, 0, 0), 24);                        // the guide dial
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.Tau / 6;
            Cyl(r, new Vector3(Mathf.Cos(a) * 0.02f, 0.058f + Mathf.Sin(a) * 0.02f, -0.0545f), 0.003f + k * 0.0006f, 0.002f, black, new Vector3(90, 0, 0), 10);
        }
        Cyl(r, new Vector3(0, 0.058f, -0.0555f), 0.006f, 0.002f, Chrome, new Vector3(90, 0, 0), 10);                    // the dial's hub
        Cyl(r, new Vector3(0.04f, 0.055f, -0.01f), 0.008f, 0.012f, body, new Vector3(0, 0, 90), 12);                     // the crank boss
        Box(r, new Vector3(0.048f, 0.035f, -0.01f), new Vector3(0.005f, 0.05f, 0.008f), Chrome);                         // the crank arm
        Cyl(r, new Vector3(0.058f, 0.012f, -0.01f), 0.007f, 0.024f, Solid(new Color(0.45f, 0.08f, 0.06f), 0.5f), new Vector3(0, 0, 90), 10);   // its handle
        var drum = Solid(new Color(0.85f, 0.85f, 0.8f, 0.45f), 0.1f);
        Box(r, new Vector3(0, 0.045f, 0.05f), new Vector3(0.066f, 0.055f, 0.045f), drum);                               // the shavings drawer
        Box(r, new Vector3(0, 0.03f, 0.05f), new Vector3(0.058f, 0.022f, 0.038f), Solid(new Color(0.6f, 0.45f, 0.3f), 0.9f));   // shavings inside
        Box(r, new Vector3(0, 0.093f, -0.01f), new Vector3(0.05f, 0.002f, 0.06f), Flesh);                               // the pale seam along the top
    }

    /// <summary>SCP-086-3: a heavy chrome desk stapler. "Top" hinges at the back.</summary>
    static void Stapler086(Node3D r)
    {
        var black = Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f);
        AnnexEquip.RB(r, new Vector3(0, 0.007f, 0), new Vector3(0.048f, 0.014f, 0.18f), 0.005f, black);                  // the base
        Box(r, new Vector3(0, 0.0152f, -0.07f), new Vector3(0.022f, 0.0025f, 0.03f), Chrome);                             // the anvil plate
        foreach (float z in new[] { -0.08f, 0.08f }) Box(r, new Vector3(0, 0.0005f, z), new Vector3(0.04f, 0.001f, 0.012f), Solid(new Color(0.05f, 0.05f, 0.05f), 0.9f));   // rubber feet
        Box(r, new Vector3(0, 0.022f, 0.083f), new Vector3(0.03f, 0.016f, 0.014f), black);                                 // the hinge post
        var top = new Node3D { Name = "Top", Position = new Vector3(0, 0.024f, 0.075f) };
        r.AddChild(top);
        AnnexEquip.RB(top, new Vector3(0, 0.014f, -0.08f), new Vector3(0.04f, 0.026f, 0.165f), 0.008f, Chrome);
        Box(top, new Vector3(0, -0.001f, -0.08f), new Vector3(0.026f, 0.004f, 0.15f), Flesh);                              // pokes out under the top: no shared face
        Cyl(top, new Vector3(0, 0.0005f, -0.008f), 0.004f, 0.046f, Chrome, new Vector3(0, 0, 90), 8);                       // the hinge pin
    }

    /// <summary>SCP-086-4: a beige microfiche reader: a hood with a grey screen, the fiche carrier tray below.</summary>
    static void Fiche086(Node3D r)
    {
        var beige = Solid(new Color(0.8f, 0.76f, 0.66f), 0.6f);
        var brown = Solid(new Color(0.36f, 0.27f, 0.18f), 0.6f);
        AnnexEquip.RB(r, new Vector3(0, 0.04f, 0.02f), new Vector3(0.36f, 0.08f, 0.4f), 0.01f, beige);                    // base
        AnnexEquip.RB(r, new Vector3(0, 0.25f, 0.12f), new Vector3(0.36f, 0.34f, 0.22f), 0.02f, beige);                   // hood
        Box(r, new Vector3(0, 0.26f, 0.006f), new Vector3(0.3f, 0.24f, 0.01f), Solid(new Color(0.18f, 0.2f, 0.19f), 0.15f), new Vector3(8, 0, 0));   // the screen
        Box(r, new Vector3(0, 0.265f, 0.0015f), new Vector3(0.32f, 0.26f, 0.004f), brown, new Vector3(8, 0, 0));            // its bezel, behind the glass
        for (int k = 0; k < 6; k++) Box(r, new Vector3(-0.1f + k * 0.04f, 0.421f, 0.16f), new Vector3(0.025f, 0.002f, 0.08f), Solid(new Color(0.3f, 0.3f, 0.3f), 0.6f));   // lamp vents
        Box(r, new Vector3(0, 0.09f, -0.12f), new Vector3(0.24f, 0.012f, 0.14f), Solid(new Color(0.55f, 0.55f, 0.55f), 0.4f, 0.6f));   // fiche carrier
        Box(r, new Vector3(0, 0.1f, -0.12f), new Vector3(0.2f, 0.004f, 0.1f), Solid(new Color(0.85f, 0.85f, 0.9f, 0.6f), 0.1f));      // glass flats
        Box(r, new Vector3(0.01f, 0.1035f, -0.12f), new Vector3(0.15f, 0.001f, 0.1f), Solid(new Color(0.2f, 0.22f, 0.3f, 0.7f), 0.2f));   // a fiche between them
        Cyl(r, new Vector3(0.15f, 0.06f, -0.17f), 0.012f, 0.02f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f), new Vector3(90, 0, 0), 12);  // focus knob
        Box(r, new Vector3(-0.15f, 0.05f, -0.181f), new Vector3(0.03f, 0.018f, 0.004f), Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f));   // the rocker switch
        Ball(r, new Vector3(-0.11f, 0.05f, -0.181f), 0.005f, Solid(new Color(0.9f, 0.4f, 0.1f), 0.3f, 0, 1.2f));                    // its pilot lamp, on
        Box(r, new Vector3(0, 0.12f, 0.2315f), new Vector3(0.12f, 0.03f, 0.002f), Chrome);                                           // the maker's plate (back)
        Box(r, new Vector3(0, 0.002f, 0.21f), new Vector3(0.3f, 0.004f, 0.01f), Flesh);
    }

    /// <summary>SCP-086-5: a water cooler, the big bottle upside down on top, the water a little cloudy and pinkish.</summary>
    static void Cooler086(Node3D r)
    {
        var body = Solid(new Color(0.86f, 0.85f, 0.8f), 0.55f);
        AnnexEquip.RB(r, new Vector3(0, 0.48f, 0), new Vector3(0.3f, 0.96f, 0.3f), 0.015f, body);
        Box(r, new Vector3(0, 0.05f, -0.152f), new Vector3(0.26f, 0.08f, 0.006f), Solid(new Color(0.35f, 0.35f, 0.36f), 0.6f));   // the kick grille
        Box(r, new Vector3(0, 0.66f, -0.152f), new Vector3(0.16f, 0.12f, 0.01f), Solid(new Color(0.25f, 0.25f, 0.27f), 0.5f));   // tap recess
        foreach (int s in new[] { -1, 1 })
            Box(r, new Vector3(s * 0.04f, 0.7f, -0.16f), new Vector3(0.025f, 0.03f, 0.02f), Solid(s < 0 ? new Color(0.2f, 0.35f, 0.75f) : new Color(0.75f, 0.2f, 0.2f), 0.4f));
        Box(r, new Vector3(0, 0.6f, -0.16f), new Vector3(0.14f, 0.01f, 0.05f), Solid(new Color(0.3f, 0.3f, 0.3f), 0.4f, 0.5f));   // drip tray
        // the paper cup dispenser on the side, a stack of cone cups
        Cyl(r, new Vector3(0.175f, 0.62f, 0), 0.04f, 0.22f, Chrome, null, 16);
        Cyl(r, new Vector3(0.175f, 0.5f, 0), 0.036f, 0.04f, Solid(new Color(0.96f, 0.96f, 0.94f), 0.8f), null, 16, 0.01f);
        var water = Solid(new Color(0.85f, 0.75f, 0.78f, 0.55f), 0.05f);
        Cyl(r, new Vector3(0, 1.17f, 0), 0.14f, 0.38f, water, null, 24);
        for (int k = 0; k < 3; k++) Cyl(r, new Vector3(0, 1.06f + k * 0.11f, 0), 0.143f, 0.012f, water, null, 24);   // the bottle's ribs
        Cyl(r, new Vector3(0, 0.98f, 0), 0.05f, 0.05f, water, null, 16);
        Cyl(r, new Vector3(0, 0.972f, 0), 0.07f, 0.016f, body, null, 20);   // the neck collar
        Box(r, new Vector3(0, 0.962f, 0), new Vector3(0.2f, 0.004f, 0.2f), Flesh);
    }

    /// <summary>SCP-086-7: a 1970s scientific calculator: brown case, red LED window, rows of keys. Lies flat.</summary>
    static void Calc086(Node3D r)
    {
        Box(r, new Vector3(0, 0.01f, 0), new Vector3(0.08f, 0.02f, 0.15f), Solid(new Color(0.3f, 0.22f, 0.16f), 0.5f));
        Box(r, new Vector3(0, 0.021f, -0.05f), new Vector3(0.06f, 0.002f, 0.025f), Solid(new Color(0.5f, 0.05f, 0.04f), 0.2f, 0f, 0.6f));
        for (int row = 0; row < 6; row++)
            for (int col = 0; col < 4; col++)
                Box(r, new Vector3(-0.0255f + col * 0.017f, 0.022f, -0.02f + row * 0.016f), new Vector3(0.012f, 0.004f, 0.011f),
                    Solid(row == 0 ? new Color(0.75f, 0.45f, 0.15f) : new Color(0.12f, 0.12f, 0.12f), 0.5f));
        Box(r, new Vector3(0, 0.001f, 0.07f), new Vector3(0.07f, 0.002f, 0.006f), Flesh);
    }

    /// <summary>SCP-086-8: a bamboo-and-celluloid slide rule, 30 cm. Lies along z.</summary>
    static void Rule086(Node3D r)
    {
        var ivory = Solid(new Color(0.93f, 0.9f, 0.8f), 0.4f);
        Box(r, new Vector3(0, 0.006f, 0), new Vector3(0.045f, 0.012f, 0.32f), ivory);
        Box(r, new Vector3(0, 0.012f, 0), new Vector3(0.016f, 0.003f, 0.32f), Solid(new Color(0.85f, 0.82f, 0.7f), 0.4f));   // the slide
        Box(r, new Vector3(0, 0.014f, 0.05f), new Vector3(0.05f, 0.004f, 0.03f), Solid(new Color(0.85f, 0.88f, 0.9f, 0.4f), 0.05f));   // cursor
        for (int k = 0; k < 30; k++)
            Box(r, new Vector3(0.012f, 0.0123f, -0.15f + k * 0.01f), new Vector3(k % 5 == 0 ? 0.01f : 0.005f, 0.0005f, 0.0008f), Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f));
    }
}
