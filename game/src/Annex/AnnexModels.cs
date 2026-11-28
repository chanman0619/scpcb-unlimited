using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>
/// The annex's models, built in code (metres, y up). Items are referenced from item templates as
/// "annexgen:name" (ModelBuilder.Procedural) and get inventory icons rendered from the same
/// model (TextureCache.Procedural). Props are placed by modules with <see cref="Make"/>.
/// </summary>
public static class AnnexModels
{
    static bool _hooked;

    public static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        ScpcbD.World.ModelBuilder.Procedural = name => Make(name);
        ScpcbD.World.TextureCache.Procedural = name => name.StartsWith("icon:") ? AnnexIcons.Get(name[5..]) : null;
    }

    /// <summary>Item templates use 1/K scale so a model in metres stays in metres.</summary>
    public const float ItemScale = 1f / ScpcbD.Core.Units.BlitzToMeters;

    public static Node3D? Make(string name)
    {
        var root = new Node3D { Name = name };
        switch (name)
        {
            case "key004": Key004(root); break;
            case "key005": Key005(root); break;
            case "vial006": Vial006(root); break;
            case "remote010": Remote010(root); break;
            case "collar010": Collar010(root, false); break;
            case "hatch002": Hatch002(root); break;
            case "tablet003": Tablet003(root); break;
            case "board003": Board003(root); break;
            case "generator003": Generator003(root); break;
            case "barndoor004": BarnDoor004(root); break;
            case "case005": Case005(root); break;
            case "tank009": Tank009(root); break;
            case "cooler009": Cooler009(root); break;
            case "valve009": Valve(root, new Color(0.7f, 0.12f, 0.1f)); break;
            case "locker010": Locker010(root); break;
            case "remotepanel": Remote010(root); break;
            case "sofa002": Sofa002(root); break;
            case "lamp002": Lamp002(root); break;
            case "table002": Table002(root); break;
            case "shelf002": Shelf002(root); break;
            case "tv002": Tv002(root); break;
            case "armchair002": Armchair002(root); break;
            default: GD.PushWarning($"AnnexModels: unknown model {name}"); return null;
        }
        return root;
    }

    // ---------------------------------------------------------------- items

    static void Key004(Node3D r)
    {
        var rust = Tex("rust.png", 0.25f, 0.9f, 0.35f);
        Torus(r, new Vector3(0, 0, -0.045f), 0.018f, 0.005f, rust, new Vector3(90, 0, 0));
        Cyl(r, new Vector3(0, 0, 0.005f), 0.004f, 0.085f, rust, new Vector3(90, 0, 0), 10);
        Box(r, new Vector3(0.008f, 0, 0.038f), new Vector3(0.014f, 0.004f, 0.012f), rust);
        Box(r, new Vector3(0.006f, 0, 0.026f), new Vector3(0.009f, 0.004f, 0.006f), rust);
        Box(r, new Vector3(0.0f, 0, -0.024f), new Vector3(0.012f, 0.008f, 0.006f), rust);
    }

    static void Key005(Node3D r)
    {
        var brass = Tex("brass.png", 0.3f, 0.35f, 0.85f);
        // trefoil bow
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3 + Mathf.Pi / 2;
            Torus(r, new Vector3(Mathf.Cos(a) * 0.012f, 0, -0.05f + Mathf.Sin(a) * 0.012f), 0.01f, 0.0025f, brass, new Vector3(90, 0, 0));
        }
        Ball(r, new Vector3(0, 0, -0.05f), 0.006f, brass);
        Cyl(r, new Vector3(0, 0, -0.033f), 0.006f, 0.012f, brass, new Vector3(90, 0, 0), 12, 0.004f);
        Cyl(r, new Vector3(0, 0, 0.01f), 0.0035f, 0.075f, brass, new Vector3(90, 0, 0), 12);
        for (int i = 0; i < 4; i++) Torus(r, new Vector3(0, 0, -0.018f + i * 0.004f), 0.0045f, 0.0012f, brass, new Vector3(90, 0, 0));
        Box(r, new Vector3(0.009f, 0, 0.04f), new Vector3(0.014f, 0.003f, 0.014f), brass);
        Box(r, new Vector3(0.014f, 0, 0.034f), new Vector3(0.006f, 0.003f, 0.004f), brass);
        Box(r, new Vector3(0.014f, 0, 0.044f), new Vector3(0.006f, 0.003f, 0.004f), brass);
    }

    static void Vial006(Node3D r)
    {
        Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.013f, 0.002f), new Vector2(0.014f, 0.01f), new Vector2(0.014f, 0.07f), new Vector2(0.008f, 0.08f), new Vector2(0.008f, 0.09f) }), Glass, r);
        Inst(Lathe(new[] { new Vector2(0, 0.003f), new Vector2(0.0125f, 0.004f), new Vector2(0.0125f, 0.055f), new Vector2(0, 0.055f) }), Solid(new Color(0.6f, 0.85f, 1f, 0.55f), 0.05f, 0, 0.3f), r);
        Cyl(r, new Vector3(0, 0.094f, 0), 0.0085f, 0.014f, Solid(new Color(0.55f, 0.4f, 0.25f)), null, 12);
        Box(r, new Vector3(0, 0.04f, 0.0142f), new Vector3(0.02f, 0.025f, 0.0005f), Solid(new Color(0.95f, 0.93f, 0.85f)));
    }

    static void Remote010(Node3D r)
    {
        var plastic = Solid(new Color(0.12f, 0.12f, 0.13f), 0.55f);
        Box(r, new Vector3(0, 0.012f, 0), new Vector3(0.07f, 0.024f, 0.12f), plastic);
        Box(r, new Vector3(0, 0.0245f, -0.025f), new Vector3(0.05f, 0.002f, 0.035f), Solid(new Color(0.2f, 0.9f, 0.4f), 0.2f, 0, 1.2f));
        Cyl(r, new Vector3(0.018f, 0.03f, 0.025f), 0.011f, 0.012f, Solid(new Color(0.6f, 0.6f, 0.62f), 0.3f, 0.8f), null, 16);
        for (int i = 0; i < 3; i++) Box(r, new Vector3(-0.02f, 0.026f, 0.015f + i * 0.014f), new Vector3(0.016f, 0.005f, 0.008f), Solid(new Color(0.75f, 0.15f + i * 0.2f, 0.1f)));
        Cyl(r, new Vector3(0.028f, 0.012f, -0.09f), 0.0025f, 0.06f, Solid(new Color(0.3f, 0.3f, 0.3f), 0.4f, 0.6f), new Vector3(90, 0, 0), 8);
        Ball(r, new Vector3(0.028f, 0.012f, -0.12f), 0.004f, plastic);
    }

    public static void Collar010(Node3D r, bool worn)
    {
        var metal = Solid(new Color(0.62f, 0.64f, 0.68f), 0.3f, 0.75f);
        // a broad steel band (a squashed cylinder shell) with a lock box and a red LED at the front
        float rad = worn ? 0.1f : 0.07f;
        Inst(new CylinderMesh { TopRadius = rad, BottomRadius = rad * 1.05f, Height = 0.05f, RadialSegments = 24, CapTop = false, CapBottom = false }, metal, r);
        Torus(r, new Vector3(0, 0.025f, 0), rad, 0.006f, metal);
        Torus(r, new Vector3(0, -0.025f, 0), rad * 1.05f, 0.006f, metal);
        Box(r, new Vector3(0, -0.005f, -rad - 0.012f), new Vector3(0.06f, 0.05f, 0.03f), Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f));
        Ball(r, new Vector3(0.016f, 0.008f, -rad - 0.028f), 0.007f, Solid(new Color(1f, 0.15f, 0.08f), 0.3f, 0, 4f));
    }

    // ---------------------------------------------------------------- SCP-002

    static void Hatch002(Node3D r)
    {
        var steel = Tex("rust.png", 0.6f, 0.7f, 0.5f, new Color(0.65f, 0.6f, 0.58f));
        Cyl(r, Vector3.Zero, 0.8f, 0.12f, steel, new Vector3(90, 0, 0), 32);
        Torus(r, new Vector3(0, 0, -0.07f), 0.78f, 0.06f, steel, new Vector3(90, 0, 0));
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12;
            Ball(r, new Vector3(Mathf.Cos(a) * 0.7f, Mathf.Sin(a) * 0.7f, -0.09f), 0.03f, steel);
        }
        var wheel = Solid(new Color(0.45f, 0.08f, 0.06f), 0.5f, 0.4f);
        Torus(r, new Vector3(0, 0, -0.22f), 0.35f, 0.025f, wheel, new Vector3(90, 0, 0));
        for (int i = 0; i < 4; i++)
            Box(r, new Vector3(0, 0, -0.22f), new Vector3(0.7f, 0.035f, 0.035f), wheel, new Vector3(0, 0, i * 45));
        Cyl(r, new Vector3(0, 0, -0.14f), 0.06f, 0.18f, wheel, new Vector3(90, 0, 0), 16);
    }

    static void Sofa002(Node3D r)
    {
        var skin = Tex("skin.png", 1f, 0.6f);
        var bone = Tex("bone.png", 1f, 0.7f);
        Inst(Blob(0.5f, 0.08f, 21, 24), skin, r, new Vector3(0, 0.35f, 0), null, new Vector3(1.9f, 0.45f, 0.8f));
        Inst(Blob(0.5f, 0.1f, 22, 24), skin, r, new Vector3(0, 0.75f, 0.35f), null, new Vector3(1.9f, 0.7f, 0.3f));
        foreach (float x in new[] { -0.9f, 0.9f }) Inst(Blob(0.25f, 0.1f, 23, 16), skin, r, new Vector3(x, 0.55f, 0), null, new Vector3(0.6f, 1.2f, 1.4f));
        foreach (var p in new[] { new Vector3(-0.85f, 0.06f, -0.3f), new Vector3(0.85f, 0.06f, -0.3f), new Vector3(-0.85f, 0.06f, 0.3f), new Vector3(0.85f, 0.06f, 0.3f) })
            Ball(r, p, 0.07f, bone, new Vector3(1, 0.8f, 1));
    }

    static void Armchair002(Node3D r)
    {
        var skin = Tex("skin.png", 1f, 0.6f, 0, new Color(0.8f, 0.7f, 0.65f));
        Inst(Blob(0.45f, 0.1f, 31, 24), skin, r, new Vector3(0, 0.35f, 0), null, new Vector3(1.0f, 0.5f, 0.9f));
        Inst(Blob(0.45f, 0.12f, 32, 24), skin, r, new Vector3(0, 0.8f, 0.32f), null, new Vector3(1.0f, 1.0f, 0.35f));
    }

    static void Femur(Node3D r, Vector3 a, Vector3 b, float thick, Material bone)
    {
        var mid = (a + b) / 2;
        var dir = b - a;
        var mi = Inst(new CylinderMesh { TopRadius = thick * 0.7f, BottomRadius = thick * 0.7f, Height = dir.Length(), RadialSegments = 10 }, bone, r, mid);
        mi.Basis = new Basis(new Quaternion(Vector3.Up, dir.Normalized()));
        mi.Position = mid;
        Ball(r, a, thick * 1.3f, bone, new Vector3(1.3f, 1, 1));
        Ball(r, b, thick * 1.3f, bone, new Vector3(1.3f, 1, 1));
    }

    static void Lamp002(Node3D r)
    {
        var bone = Tex("bone.png", 1f, 0.7f);
        Femur(r, new Vector3(0, 0.05f, 0), new Vector3(0, 1.4f, 0), 0.03f, bone);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3;
            Femur(r, new Vector3(0, 0.05f, 0), new Vector3(Mathf.Cos(a) * 0.3f, 0.02f, Mathf.Sin(a) * 0.3f), 0.02f, bone);
        }
        // shade of woven hair
        Inst(Lathe(new[] { new Vector2(0.32f, 1.3f), new Vector2(0.18f, 1.62f) }), Tex("hair.png", 1f, 1f), r);
        Ball(r, new Vector3(0, 1.42f, 0), 0.06f, Solid(new Color(1f, 0.8f, 0.5f), 0.5f, 0, 2.5f));
    }

    static void Table002(Node3D r)
    {
        var bone = Tex("bone.png", 1f, 0.7f);
        foreach (var p in new[] { new Vector3(-0.45f, 0, -0.3f), new Vector3(0.45f, 0, -0.3f), new Vector3(-0.45f, 0, 0.3f), new Vector3(0.45f, 0, 0.3f) })
            Femur(r, p + new Vector3(0, 0.04f, 0), p + new Vector3(0, 0.62f, 0), 0.025f, bone);
        Inst(Blob(0.5f, 0.03f, 41, 24, 1.3f, 0.08f), Tex("skin.png", 1f, 0.5f), r, new Vector3(0, 0.68f, 0), null, new Vector3(1.1f, 1, 0.8f));
    }

    static void Shelf002(Node3D r)
    {
        var bone = Tex("bone.png", 1f, 0.7f);
        // vertebrae stacked into uprights, with rib shelves
        foreach (float x in new[] { -0.55f, 0.55f })
            for (int i = 0; i < 12; i++)
            {
                float y = 0.08f + i * 0.15f;
                Cyl(r, new Vector3(x, y, 0), 0.06f, 0.09f, bone, null, 12, 0.055f);
                Box(r, new Vector3(x, y, 0.07f), new Vector3(0.03f, 0.05f, 0.08f), bone);
            }
        for (int k = 0; k < 4; k++)
            Box(r, new Vector3(0, 0.3f + k * 0.45f, 0), new Vector3(1.15f, 0.03f, 0.3f), bone);
    }

    static void Tv002(Node3D r)
    {
        Box(r, new Vector3(0, 0.25f, 0), new Vector3(0.7f, 0.5f, 0.5f), Solid(new Color(0.18f, 0.14f, 0.1f), 0.6f));
        var screen = Box(r, new Vector3(0, 0.27f, -0.252f), new Vector3(0.52f, 0.38f, 0.01f), StaticMat());
        screen.Name = "Screen";
    }

    static ShaderMaterial? _static;
    /// <summary>TV static: animated noise, emissive.</summary>
    public static ShaderMaterial StaticMat()
    {
        if (_static != null) return _static;
        var sh = new Shader { Code = @"shader_type spatial; render_mode unshaded;
float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898,78.233))) * 43758.5453); }
void fragment(){ vec2 p = floor(UV * vec2(160.0, 120.0)); float n = h(p + floor(TIME * 24.0)); float band = 0.8 + 0.2 * sin(UV.y * 40.0 + TIME * 6.0); ALBEDO = vec3(n * band * 0.9); }" };
        return _static = new ShaderMaterial { Shader = sh };
    }

    // ---------------------------------------------------------------- SCP-003

    static void Tablet003(Node3D r)
    {
        var mi = Box(r, new Vector3(0, 0.65f, 0), new Vector3(1.0f, 1.3f, 0.16f), Tex("runes.png", 1f, 0.95f));
        Box(r, new Vector3(0.38f, 1.25f, 0), new Vector3(0.3f, 0.2f, 0.17f), Tex("runes.png", 0.4f, 0.95f, 0, new Color(0.8f, 0.8f, 0.8f)), new Vector3(0, 0, 25));
    }

    static void Board003(Node3D r)
    {
        var tissue = Tex("board.png", 1f, 0.55f);
        // the main slab: a lumpy, flattened mass with board-like ridges
        Inst(Blob(0.9f, 0.06f, 51, 48, 2.4f, 0.22f), tissue, r, new Vector3(0, 0.2f, 0), null, new Vector3(1.6f, 1, 1.1f));
        var rnd = new Random(52);
        var chip = Solid(new Color(0.16f, 0.14f, 0.1f), 0.4f);
        for (int i = 0; i < 18; i++)
        {
            var p = new Vector3((float)rnd.NextDouble() * 2.2f - 1.1f, 0.36f, (float)rnd.NextDouble() * 1.4f - 0.7f);
            float s = 0.06f + (float)rnd.NextDouble() * 0.12f;
            Box(r, p, new Vector3(s, 0.05f, s * (0.6f + (float)rnd.NextDouble())), chip, new Vector3(0, rnd.Next(0, 4) * 90, 0));
        }
        for (int i = 0; i < 10; i++)
            Ball(r, new Vector3((float)rnd.NextDouble() * 2 - 1, 0.33f, (float)rnd.NextDouble() * 1.2f - 0.6f), 0.05f + (float)rnd.NextDouble() * 0.06f, Tex("flesh.png", 1f, 0.3f, 0, new Color(0.6f, 0.7f, 0.4f)));
    }

    /// <summary>A tendril of SCP-003-1 growth, rising from a point.</summary>
    public static Node3D Tendril003(int seed, float height)
    {
        var r = new Node3D();
        var path = Wander(Vector3.Zero, new Vector3(0, 1, 0), height, 14, 0.6f, seed);
        float baseR = 0.07f + (seed % 5) * 0.02f;
        Inst(Tube(path, t => baseR * (1.1f - t * 0.85f), 9, 3), Tex("board.png", 1f, 0.5f, 0, new Color(0.75f, 0.8f, 0.6f)), r);
        return r;
    }

    static void Generator003(Node3D r)
    {
        var paint = Tex("paint.png", 1f, 0.6f, 0.5f);
        Box(r, new Vector3(0, 1.0f, 0), new Vector3(3.2f, 2.0f, 2.0f), paint);
        Box(r, new Vector3(0, 0.08f, 0), new Vector3(3.5f, 0.16f, 2.3f), Tex("hazard.png", 2f, 0.8f));
        for (int i = 0; i < 6; i++) Box(r, new Vector3(-1.2f + i * 0.48f, 1.4f, -1.01f), new Vector3(0.3f, 0.6f, 0.02f), Solid(new Color(0.08f, 0.08f, 0.08f)));
        Cyl(r, new Vector3(1.2f, 2.6f, 0.5f), 0.18f, 1.4f, Tex("rust.png", 1f, 0.8f, 0.5f));
        Cyl(r, new Vector3(-1.7f, 1.0f, 0.4f), 0.12f, 0.9f, Tex("rust.png", 1f, 0.8f, 0.5f), new Vector3(0, 0, 90));
        for (int i = 0; i < 3; i++)
        {
            Cyl(r, new Vector3(-0.6f + i * 0.5f, 1.65f, -1.02f), 0.12f, 0.03f, Solid(new Color(0.9f, 0.9f, 0.85f)), new Vector3(90, 0, 0));
            Box(r, new Vector3(-0.6f + i * 0.5f, 1.68f, -1.04f), new Vector3(0.015f, 0.09f, 0.005f), Solid(new Color(0.8f, 0.1f, 0.1f)), new Vector3(0, 0, -40 + i * 30));
        }
    }

    // ---------------------------------------------------------------- SCP-004

    static void BarnDoor004(Node3D r)
    {
        var planks = Tex("planks.png", 1f, 0.95f);
        var iron = Tex("rust.png", 1.5f, 0.85f, 0.6f, new Color(0.55f, 0.45f, 0.4f));
        // two leaves, framed
        Box(r, new Vector3(-0.55f, 1.3f, 0), new Vector3(1.08f, 2.6f, 0.08f), planks);
        Box(r, new Vector3(0.55f, 1.3f, 0), new Vector3(1.08f, 2.6f, 0.08f), planks);
        foreach (float y in new[] { 0.45f, 1.3f, 2.15f })
        {
            Box(r, new Vector3(0, y, -0.05f), new Vector3(2.2f, 0.09f, 0.02f), iron);
            Box(r, new Vector3(-1.05f, y, -0.06f), new Vector3(0.22f, 0.14f, 0.03f), iron);
        }
        Box(r, new Vector3(-0.55f, 1.3f, -0.05f), new Vector3(0.09f, 2.4f, 0.02f), iron, new Vector3(0, 0, 22));
        Box(r, new Vector3(0.55f, 1.3f, -0.05f), new Vector3(0.09f, 2.4f, 0.02f), iron, new Vector3(0, 0, -22));
        // frame
        var frame = Tex("planks.png", 0.5f, 0.95f, 0, new Color(0.7f, 0.65f, 0.6f));
        Box(r, new Vector3(-1.18f, 1.4f, 0.02f), new Vector3(0.18f, 2.8f, 0.24f), frame);
        Box(r, new Vector3(1.18f, 1.4f, 0.02f), new Vector3(0.18f, 2.8f, 0.24f), frame);
        Box(r, new Vector3(0, 2.86f, 0.02f), new Vector3(2.54f, 0.18f, 0.24f), frame);
        // the lock plate with a dozen keyholes
        Box(r, new Vector3(0.12f, 1.25f, -0.06f), new Vector3(0.34f, 0.5f, 0.02f), iron);
        for (int i = 0; i < 12; i++)
        {
            var p = new Vector3(0.12f + (i % 3 - 1) * 0.09f, 1.42f - (i / 3) * 0.11f, -0.072f);
            Ball(r, p, 0.012f, Solid(new Color(0.02f, 0.02f, 0.02f)), new Vector3(1, 1, 0.3f));
            Box(r, p + new Vector3(0, -0.018f, 0), new Vector3(0.008f, 0.024f, 0.004f), Solid(new Color(0.02f, 0.02f, 0.02f)));
        }
        Torus(r, new Vector3(0.12f, 1.0f, -0.09f), 0.04f, 0.008f, iron);
    }

    // ---------------------------------------------------------------- SCP-005

    static void Case005(Node3D r)
    {
        var wood = Tex("planks.png", 0.5f, 0.5f, 0, new Color(0.55f, 0.35f, 0.25f));
        Box(r, new Vector3(0, 0.5f, 0), new Vector3(1.0f, 1.0f, 0.7f), wood);
        Box(r, new Vector3(0, 1.005f, 0), new Vector3(0.9f, 0.01f, 0.6f), Solid(new Color(0.35f, 0.05f, 0.08f), 0.9f)); // velvet
        Box(r, new Vector3(0, 1.22f, 0), new Vector3(0.92f, 0.44f, 0.62f), Glass);
        foreach (var x in new[] { -0.46f, 0.46f }) foreach (var z in new[] { -0.31f, 0.31f })
                Box(r, new Vector3(x, 1.22f, z), new Vector3(0.02f, 0.44f, 0.02f), Tex("brass.png", 1f, 0.3f, 0.8f));
        Box(r, new Vector3(0, 1.45f, 0), new Vector3(0.94f, 0.02f, 0.64f), Tex("brass.png", 1f, 0.3f, 0.8f));
    }

    // ---------------------------------------------------------------- SCP-009

    static void Tank009(Node3D r)
    {
        var steel = Solid(new Color(0.55f, 0.58f, 0.6f), 0.35f, 0.85f);
        Cyl(r, new Vector3(0, 0.15f, 0), 1.45f, 0.3f, steel, null, 40);
        Cyl(r, new Vector3(0, 2.8f, 0), 1.45f, 0.3f, steel, null, 40);
        Cyl(r, new Vector3(0, 1.45f, 0), 1.3f, 2.4f, Glass, null, 40);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6;
            Cyl(r, new Vector3(Mathf.Cos(a) * 1.35f, 1.45f, Mathf.Sin(a) * 1.35f), 0.04f, 2.4f, steel, null, 10);
        }
        // the red ice, faceted lumps
        var ice = Tex("redice.png", 1f, 0.08f, 0.1f, new Color(1, 1, 1, 0.92f), true);
        ice.EmissionEnabled = true; ice.Emission = new Color(0.25f, 0.0f, 0.02f);
        Inst(Blob(0.75f, 0.25f, 61, 20, 2f, 0.8f), ice, r, new Vector3(0, 0.95f, 0));
        Inst(Blob(0.35f, 0.3f, 62, 14), ice, r, new Vector3(0.5f, 0.6f, 0.4f));
        // pipes to the ceiling
        Cyl(r, new Vector3(0.9f, 3.6f, 0), 0.1f, 1.4f, steel);
        Cyl(r, new Vector3(-0.9f, 3.6f, 0), 0.1f, 1.4f, steel);
    }

    static void Cooler009(Node3D r)
    {
        var body = Tex("paint.png", 1f, 0.5f, 0.6f, new Color(0.75f, 0.85f, 0.95f));
        Box(r, new Vector3(0, 1.2f, 0), new Vector3(2.4f, 2.4f, 1.2f), body);
        Cyl(r, new Vector3(0, 1.4f, -0.61f), 0.7f, 0.02f, Solid(new Color(0.15f, 0.15f, 0.15f), 0.6f, 0.5f), new Vector3(90, 0, 0), 32);
        for (int i = 0; i < 5; i++) Box(r, new Vector3(0, 1.4f, -0.63f), new Vector3(1.3f, 0.04f, 0.01f), Solid(new Color(0.5f, 0.5f, 0.5f), 0.4f, 0.8f), new Vector3(0, 0, i * 36));
        var fan = Box(r, new Vector3(0, 1.4f, -0.6f), new Vector3(1.2f, 0.12f, 0.005f), Solid(new Color(0.3f, 0.3f, 0.32f), 0.4f, 0.7f));
        fan.Name = "Fan";
        Cyl(r, new Vector3(0.8f, 2.7f, 0), 0.08f, 0.8f, Solid(new Color(0.5f, 0.52f, 0.55f), 0.4f, 0.85f));
    }

    static void Valve(Node3D r, Color c)
    {
        var m = Solid(c, 0.5f, 0.4f);
        Torus(r, Vector3.Zero, 0.3f, 0.03f, m, new Vector3(0, 0, 90));
        for (int i = 0; i < 3; i++) Box(r, Vector3.Zero, new Vector3(0.04f, 0.6f, 0.04f), m, new Vector3(i * 60, 0, 0));
        Cyl(r, new Vector3(0.12f, 0, 0), 0.06f, 0.24f, Solid(new Color(0.4f, 0.4f, 0.42f), 0.4f, 0.8f), new Vector3(0, 0, 90));
    }

    // ---------------------------------------------------------------- SCP-010

    static void Locker010(Node3D r)
    {
        var steel = Tex("paint.png", 1f, 0.5f, 0.6f, new Color(0.7f, 0.72f, 0.75f));
        Box(r, new Vector3(0, 0.9f, 0), new Vector3(1.2f, 1.8f, 0.5f), steel);
        // six numbered boxes in two rows; #1, #3 and #6 open
        for (int i = 0; i < 6; i++)
        {
            var p = new Vector3(-0.38f + (i % 3) * 0.38f, 1.25f - (i / 3) * 0.55f, -0.26f);
            Box(r, p, new Vector3(0.32f, 0.42f, 0.04f), Solid(new Color(0.35f, 0.37f, 0.4f), 0.5f, 0.6f));
            bool open = i == 0 || i == 2 || i == 5;
            var lid = Box(r, p + new Vector3(open ? -0.17f : 0, 0, open ? -0.15f : -0.025f), new Vector3(0.3f, 0.4f, 0.01f), Solid(new Color(0.45f, 0.47f, 0.5f), 0.4f, 0.7f), open ? new Vector3(0, 70, 0) : null);
            var lbl = new Label3D { Text = $"#{i + 1}", Position = p + new Vector3(0.08f, 0.14f, open ? -0.03f : -0.035f), PixelSize = 0.0018f, FontSize = 48, Modulate = new Color(0.95f, 0.9f, 0.2f), Rotation = new Vector3(0, Mathf.Pi, 0) };
            r.AddChild(lbl);
            if (open && i != 0) { var c = new Node3D { Position = p + new Vector3(0, -0.08f, 0.0f) }; Collar010(c, false); r.AddChild(c); }
        }
    }
}
