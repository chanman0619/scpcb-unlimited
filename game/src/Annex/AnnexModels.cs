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
        ScpcbD.World.TextureCache.Procedural = name =>
            name.StartsWith("icon:comicbook") && int.TryParse(name[14..], out int cid) ? AnnexComics.IconTex(cid)   // a comic's icon is its cover, icon-sized
            : name.StartsWith("icon:") ? AnnexIcons.Get(name[5..]) : null;
    }

    /// <summary>Item templates use 1/K scale so a model in metres stays in metres.</summary>
    public const float ItemScale = 1f / ScpcbD.Core.Units.BlitzToMeters;

    /// <summary>A comic lying on the floor (user 2026-12-19: "make the comics actually look like comics when on the floor"):
    /// its own drawn cover (AnnexComics, the reader's page 1) on a thin paper block in a clear sleeve. Top toward -z.</summary>
    static Node3D ComicBook(int id)
    {
        var r = new Node3D { Name = "comicbook" + id };
        Box(r, new Vector3(0, 0.002f, 0), new Vector3(0.18f, 0.004f, 0.26f), Solid(new Color(0.9f, 0.87f, 0.76f), 0.9f));   // the page block
        var cover = new StandardMaterial3D { AlbedoTexture = AnnexComics.CoverTex(id), Roughness = 0.75f, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
        r.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(0.176f, 0.256f) }, MaterialOverride = cover, Position = new Vector3(0, 0.0042f, 0) });
        var sleeve = Solid(new Color(0.9f, 0.92f, 0.95f, 0.12f), 0.08f);
        sleeve.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        r.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(0.19f, 0.27f) }, MaterialOverride = sleeve, Position = new Vector3(0, 0.0052f, 0) });
        return r;
    }

    /// <summary>A P90 magazine: the long smoked-plastic box that sits on top of the gun, the brass rounds showing
    /// through it, the black feed end.</summary>
    static void P90Mag(Node3D r)
    {
        var smoke = AnnexMesh.Solid(new Color(0.16f, 0.17f, 0.16f), 0.25f, 0.1f);
        AnnexMesh.Box(r, new Vector3(0, 0.017f, 0), new Vector3(0.055f, 0.034f, 0.215f), smoke);
        AnnexMesh.Box(r, new Vector3(0, 0.0345f, -0.005f), new Vector3(0.04f, 0.002f, 0.17f), AnnexMesh.Solid(new Color(0.62f, 0.5f, 0.22f), 0.35f, 0.7f));   // rounds seen through the top
        AnnexMesh.Box(r, new Vector3(0, 0.019f, 0.098f), new Vector3(0.058f, 0.038f, 0.024f), AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.7f));         // the feed end
        AnnexMesh.Box(r, new Vector3(0, 0.019f, -0.106f), new Vector3(0.056f, 0.036f, 0.008f), AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.7f));
    }

    /// <summary>Models that are the same every time they're built (fixed seeds, no per-instance state): built once per
    /// run as a prototype kept off the tree, then duplicated (meshes and materials shared). Load time: a bookcase is ~200
    /// parts, 50 ms each, 10 a game (2026-12-15).</summary>
    static readonly HashSet<string> Same = new() { "bookcase", "desk", "bed", "console", "locker", "shelf002", "chair048", "sofa002", "armchair002", "fixture", "fixturecage",
        "mound129", "figure136", "foam145", "tree143_0", "tree143_1", "tree143_2" };   // fixtures: one per annex light, ~290 a game
    static readonly Dictionary<string, Node3D> Protos = new();

    public static Node3D? Make(string name)
    {
        if (Same.Contains(name))
        {
            if (!Protos.TryGetValue(name, out var proto) || !GodotObject.IsInstanceValid(proto)) Protos[name] = proto = MakeNew(name)!;
            return (Node3D)proto.Duplicate();
        }
        return MakeNew(name);
    }

    static Node3D? MakeNew(string name) => ModelStore.Take(name) ?? ByCode(name);
    internal static Node3D? ByCode(string name)
    {
        if (name.StartsWith("comicbook") && int.TryParse(name[9..], out int cid)) return ComicBook(cid);
        using var __lp = ScpcbD.Core.LoadProf.T("Models.Make"); using var __lp2 = ScpcbD.Core.LoadProf.On ? ScpcbD.Core.LoadProf.T("M:" + name) : default;
        var root = new Node3D { Name = name };
        switch (name)
        {
            case "p90": root.Free(); return ScpcbD.World.Guns.MakeItem();
            case "p90mag": P90Mag(root); break;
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
            case "rug002": Rug002(root); break;
            case "frame002": Frame002(root); break;
            case "desk": case "console": case "locker": case "vending": case "bed": case "bookcase": case "chesstable":
            case "fixture": case "fixturecage": case "vent": case "breakerbox": case "breakerbox_plain":
                root.Free();   // (it was left behind as an orphan node, one per desk/locker/... in every game: user 2026-12-14 load leak)
                return AnnexEquip.Make(name);
            default:
                if (AnnexModels3.Make(name, root)) break;
                root.Free();
                GD.PushWarning($"AnnexModels: unknown model {name}"); return null;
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
            Box(r, new Vector3(0, 0, -0.22f - i * 0.005f), new Vector3(0.7f, 0.035f, 0.035f), wheel, new Vector3(0, 0, i * 45)); // staggered: crossed spokes never share a face
        Cyl(r, new Vector3(0, 0, -0.14f), 0.06f, 0.18f, wheel, new Vector3(90, 0, 0), 16);
    }

    // SCP-002's furniture: upholstered in tufted skin, framed in bone, stuffed and stitched like real
    // furniture. All of it faces -z (its front) with the floor at y = 0.

    static Material Tufted(float uv = 1.6f) => Tex("tufted.png", uv, 0.55f);
    static Material SkinPlain(float uv = 1f) => Tex("skin.png", uv, 0.6f);
    static Material BoneM(float uv = 1f) => Tex("bone.png", uv, 0.65f);

    static MeshInstance3D RBox(Node3D r, Vector3 center, Vector3 size, float radius, Material m, Vector3? rot = null, float uv = 1f) =>
        Inst(AnnexMeshX.RoundBox(size, radius, 5, uv), m, r, center, rot);

    /// <summary>A knobbly bone leg: a shaft with knuckles at both ends (femur-like).</summary>
    static void BoneLeg(Node3D r, Vector3 bottom, float h, float thick, Material bone)
    {
        Cyl(r, bottom + new Vector3(0, h / 2, 0), thick * 0.75f, h, bone, null, 10, thick * 0.6f);
        Ball(r, bottom + new Vector3(0, thick, 0), thick * 1.25f, bone, new Vector3(1.3f, 0.9f, 1.1f));
        Ball(r, bottom + new Vector3(thick * 0.4f, h - thick * 0.6f, 0), thick * 1.1f, bone);
        Ball(r, bottom + new Vector3(-thick * 0.4f, h - thick * 0.6f, 0), thick * 1.0f, bone);
    }

    static void Sofa002(Node3D r)
    {
        var tuft = Tufted(); var skin = SkinPlain(1.4f); var bone = BoneM();
        RBox(r, new Vector3(0, 0.27f, 0.02f), new Vector3(2.0f, 0.26f, 0.86f), 0.06f, skin);          // base
        for (int i = 0; i < 3; i++)                                                                     // seat cushions
            RBox(r, new Vector3(-0.6f + i * 0.6f, 0.47f, -0.04f), new Vector3(0.58f, 0.17f, 0.72f), 0.07f, tuft);
        RBox(r, new Vector3(0, 0.72f, 0.35f), new Vector3(2.0f, 0.62f, 0.18f), 0.07f, skin, new Vector3(-8, 0, 0)); // back frame
        for (int i = 0; i < 3; i++)                                                                     // back cushions
            RBox(r, new Vector3(-0.6f + i * 0.6f, 0.78f, 0.22f), new Vector3(0.56f, 0.42f, 0.16f), 0.07f, tuft, new Vector3(-12, 0, 0));
        foreach (float x in new[] { -0.98f, 0.98f })                                                    // arms, with a bone cap
        {
            RBox(r, new Vector3(x, 0.47f, 0.02f), new Vector3(0.2f, 0.42f, 0.86f), 0.08f, tuft);
            Cyl(r, new Vector3(x, 0.69f, 0.02f), 0.05f, 0.84f, bone, new Vector3(90, 0, 0), 10, 0.045f);
        }
        foreach (var p in new[] { new Vector3(-0.9f, 0, -0.34f), new Vector3(0.9f, 0, -0.34f), new Vector3(-0.9f, 0, 0.36f), new Vector3(0.9f, 0, 0.36f) })
            BoneLeg(r, p, 0.15f, 0.035f, bone);
        // a throw of matted hair over one arm
        RBox(r, new Vector3(0.75f, 0.58f, -0.1f), new Vector3(0.5f, 0.05f, 0.7f), 0.02f, Tex("hair.png", 1f, 1f), new Vector3(0, 10, -12));
    }

    static void Armchair002(Node3D r)
    {
        var tuft = Tufted(1.2f); var skin = SkinPlain(); var bone = BoneM();
        RBox(r, new Vector3(0, 0.28f, 0.02f), new Vector3(0.95f, 0.28f, 0.85f), 0.06f, skin);
        RBox(r, new Vector3(0, 0.48f, -0.04f), new Vector3(0.62f, 0.16f, 0.7f), 0.07f, tuft);
        RBox(r, new Vector3(0, 0.82f, 0.36f), new Vector3(0.95f, 0.78f, 0.18f), 0.08f, tuft, new Vector3(-10, 0, 0));
        // wings
        foreach (float x in new[] { -0.44f, 0.44f })
        {
            RBox(r, new Vector3(x, 0.52f, 0.02f), new Vector3(0.16f, 0.46f, 0.84f), 0.07f, tuft);
            RBox(r, new Vector3(x * 1.02f, 0.98f, 0.22f), new Vector3(0.12f, 0.4f, 0.3f), 0.05f, skin, new Vector3(0, x > 0 ? -15 : 15, 0));
        }
        foreach (var p in new[] { new Vector3(-0.4f, 0, -0.35f), new Vector3(0.4f, 0, -0.35f), new Vector3(-0.4f, 0, 0.38f), new Vector3(0.4f, 0, 0.38f) })
            BoneLeg(r, p, 0.15f, 0.032f, bone);
    }

    static void Lamp002(Node3D r)
    {
        var bone = BoneM();
        // base: a flattened pelvis-like plate, three finger-bone feet
        Inst(Blob(0.22f, 0.12f, 71, 24, 1.5f, 0.25f), bone, r, new Vector3(0, 0.05f, 0));
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3;
            var tip = new Vector3(Mathf.Cos(a) * 0.3f, 0.02f, Mathf.Sin(a) * 0.3f);
            Inst(Tube(new List<Vector3> { new(0, 0.06f, 0), tip * 0.5f + new Vector3(0, 0.07f, 0), tip }, t => 0.022f - t * 0.008f, 8), bone, r);
        }
        // stem: two femurs end to end with a knuckle joint
        Cyl(r, new Vector3(0, 0.45f, 0), 0.028f, 0.8f, bone, null, 10, 0.022f);
        Ball(r, new Vector3(0, 0.86f, 0), 0.05f, bone, new Vector3(1.2f, 1, 1.2f));
        Cyl(r, new Vector3(0, 1.22f, 0), 0.024f, 0.7f, bone, null, 10, 0.02f);
        // shade of woven hair, lit warm from inside
        Inst(Lathe(new[] { new Vector2(0.3f, 1.36f), new Vector2(0.26f, 1.5f), new Vector2(0.17f, 1.66f) }), Tex("hair.png", 1f, 1f, 0, new Color(1.2f, 1.0f, 0.85f)), r);
        Inst(Lathe(new[] { new Vector2(0.295f, 1.365f), new Vector2(0.255f, 1.5f), new Vector2(0.165f, 1.655f) }), Solid(new Color(1f, 0.65f, 0.35f), 0.9f, 0, 0.8f), r);
        Ball(r, new Vector3(0, 1.5f, 0), 0.05f, Solid(new Color(1f, 0.82f, 0.55f), 0.5f, 0, 3f));
    }

    static void Table002(Node3D r)
    {
        var bone = BoneM(); var skin = Tex("skin.png", 0.8f, 0.45f, 0, new Color(0.85f, 0.7f, 0.62f));
        foreach (var p in new[] { new Vector3(-0.42f, 0, -0.27f), new Vector3(0.42f, 0, -0.27f), new Vector3(-0.42f, 0, 0.27f), new Vector3(0.42f, 0, 0.27f) })
            BoneLeg(r, p, 0.6f, 0.03f, bone);
        Cyl(r, new Vector3(0, 0.25f, 0), 0.018f, 0.84f, bone, new Vector3(0, 0, 90), 8); // stretcher
        RBox(r, new Vector3(0, 0.63f, 0), new Vector3(1.0f, 0.05f, 0.66f), 0.02f, skin);
        // stitched edge
        RBox(r, new Vector3(0, 0.6f, 0), new Vector3(1.04f, 0.03f, 0.7f), 0.012f, Solid(new Color(0.35f, 0.22f, 0.18f), 0.8f));
        // on it: a cup, a jaw used as an ashtray
        Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.04f, 0), new Vector2(0.045f, 0.08f), new Vector2(0.04f, 0.08f), new Vector2(0, 0.01f) }), Solid(new Color(0.9f, 0.88f, 0.82f), 0.3f), r, new Vector3(0.25f, 0.655f, -0.1f));
        Inst(Tube(new List<Vector3> { new(-0.12f, 0, -0.06f), new(-0.08f, 0, 0.04f), new(0, 0, 0.07f), new(0.08f, 0, 0.04f), new(0.12f, 0, -0.06f) }, _ => 0.014f, 8), bone, r, new Vector3(-0.2f, 0.67f, 0.05f));
    }

    /// <summary>One vertebra: body, spinous process back, two transverse processes.</summary>
    static void Vertebra(Node3D r, Vector3 at, float s, Material bone)
    {
        Cyl(r, at, 0.06f * s, 0.07f * s, bone, null, 12, 0.055f * s);
        Box(r, at + new Vector3(0, 0, 0.075f * s), new Vector3(0.03f * s, 0.04f * s, 0.09f * s), bone, new Vector3(-20, 0, 0));
        Box(r, at + new Vector3(0, 0.005f, 0.03f * s), new Vector3(0.16f * s, 0.025f * s, 0.03f * s), bone);
    }

    static void Shelf002(Node3D r)
    {
        var bone = BoneM();
        foreach (float x in new[] { -0.56f, 0.56f })
            for (int i = 0; i < 20; i++) Vertebra(r, new Vector3(x, 0.05f + i * 0.095f, 0.0f), 1f, bone);
        for (int k = 0; k < 4; k++)
        {
            float y = 0.32f + k * 0.47f;
            RBox(r, new Vector3(0, y, 0), new Vector3(1.12f, 0.035f, 0.3f), 0.012f, bone);
            // rib braces under each shelf
            var path = new List<Vector3>();
            for (int i = 0; i <= 8; i++) { float t = i / 8f; path.Add(new Vector3(-0.54f + t * 1.08f, y - 0.03f - Mathf.Sin(t * Mathf.Pi) * 0.08f, -0.14f)); }
            Inst(Tube(path, _ => 0.012f, 6), bone, r);
            // books bound in skin and hide, and a jar or two
            var rnd = new System.Random(80 + k);
            float x = -0.5f;
            while (x < 0.45f)
            {
                float w = 0.04f + (float)rnd.NextDouble() * 0.05f, hgt = 0.22f + (float)rnd.NextDouble() * 0.14f;
                var tint = new Color(0.55f + (float)rnd.NextDouble() * 0.35f, 0.38f + (float)rnd.NextDouble() * 0.2f, 0.3f + (float)rnd.NextDouble() * 0.15f);
                if (rnd.Next(7) == 0)
                    Inst(Lathe(new[] { new Vector2(0, 0), new Vector2(0.05f, 0), new Vector2(0.05f, 0.16f), new Vector2(0.035f, 0.18f), new Vector2(0, 0.18f) }), Solid(new Color(0.7f, 0.75f, 0.6f, 0.55f), 0.1f), r, new Vector3(x + 0.05f, y + 0.02f, 0));
                else
                    RBox(r, new Vector3(x + w / 2, y + 0.02f + hgt / 2, 0.01f), new Vector3(w, hgt, 0.2f), 0.008f, Tex("skin.png", 0.5f, 0.6f, 0, tint), new Vector3(0, 0, rnd.Next(5) == 0 ? 8 : 0));
                x += w + 0.006f;
            }
        }
    }

    static void Tv002(Node3D r)
    {
        var wood = Tex("veneer.png", 1f, 0.45f);
        // a 1970s console set: veneer cabinet on legs, a bulging CRT, the dial panel, rabbit ears
        RBox(r, new Vector3(0, 0.55f, 0), new Vector3(0.92f, 0.62f, 0.55f), 0.04f, wood);
        foreach (float x in new[] { -0.4f, 0.4f })
            Cyl(r, new Vector3(x, 0.12f, -0.18f), 0.02f, 0.25f, Solid(new Color(0.15f, 0.1f, 0.07f), 0.4f), new Vector3(-8, 0, 0), 8, 0.012f);
        foreach (float x in new[] { -0.4f, 0.4f })
            Cyl(r, new Vector3(x, 0.12f, 0.18f), 0.02f, 0.25f, Solid(new Color(0.15f, 0.1f, 0.07f), 0.4f), new Vector3(8, 0, 0), 8, 0.012f);
        // bezel and screen (the screen a gentle bulge, so it catches light like glass)
        RBox(r, new Vector3(-0.1f, 0.57f, -0.276f), new Vector3(0.6f, 0.46f, 0.03f), 0.04f, Solid(new Color(0.08f, 0.07f, 0.06f), 0.6f));
        var screen = Inst(new SphereMesh { Radius = 1.2f, Height = 2.4f, RadialSegments = 32, Rings = 32 }, AnnexMeshX.CrtStatic(), r, new Vector3(-0.1f, 0.57f, -0.245f), null, new Vector3(0.205f, 0.165f, 0.055f));
        screen.Name = "Screen";
        Box(r, new Vector3(-0.1f, 0.57f, -0.285f), new Vector3(0.52f, 0.38f, 0.004f), Solid(new Color(0.75f, 0.85f, 0.95f, 0.08f), 0.02f)); // glass sheen
        // dial panel: two knobs, a channel dial, a speaker grille
        var knob = Solid(new Color(0.75f, 0.72f, 0.65f), 0.3f, 0.5f);
        Cyl(r, new Vector3(0.3f, 0.7f, -0.285f), 0.035f, 0.03f, knob, new Vector3(90, 0, 0), 16);
        Cyl(r, new Vector3(0.3f, 0.58f, -0.285f), 0.028f, 0.03f, knob, new Vector3(90, 0, 0), 16);
        for (int i = 0; i < 6; i++)
            Box(r, new Vector3(0.3f, 0.44f - i * 0.022f, -0.278f), new Vector3(0.12f, 0.008f, 0.004f), Solid(new Color(0.05f, 0.05f, 0.05f)));
        // rabbit ears
        Ball(r, new Vector3(0, 0.88f, 0.05f), 0.05f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.4f), new Vector3(1.4f, 0.6f, 1));
        Cyl(r, new Vector3(-0.14f, 1.12f, 0.05f), 0.006f, 0.5f, Solid(new Color(0.8f, 0.8f, 0.82f), 0.2f, 0.9f), new Vector3(0, 0, 35), 6);
        Cyl(r, new Vector3(0.14f, 1.12f, 0.05f), 0.006f, 0.5f, Solid(new Color(0.8f, 0.8f, 0.82f), 0.2f, 0.9f), new Vector3(0, 0, -35), 6);
        // the screen's glow on the room
        var glow = new OmniLight3D { Name = "Glow", Position = new Vector3(-0.1f, 0.57f, -0.6f), LightColor = new Color(0.72f, 0.8f, 1f), LightEnergy = 0.9f, OmniRange = 3.5f };
        r.AddChild(glow);
    }

    static void Rug002(Node3D r)
    {
        Inst(Lathe(new[] { new Vector2(0, 0.012f), new Vector2(1.3f, 0.012f), new Vector2(1.36f, 0.004f) }, 40), Tex("hair.png", 2f, 1f, 0, new Color(0.9f, 0.75f, 0.6f)), r, null, null, new Vector3(1.3f, 1, 0.9f));
        Inst(Lathe(new[] { new Vector2(1.18f, 0.015f), new Vector2(1.25f, 0.015f) }, 40), Solid(new Color(0.3f, 0.12f, 0.08f), 0.9f), r, null, null, new Vector3(1.3f, 1, 0.9f));
    }

    /// <summary>A portrait in a bone frame; the sitter's face has been left blank.</summary>
    static void Frame002(Node3D r)
    {
        var bone = BoneM();
        Box(r, new Vector3(0, 0, 0), new Vector3(0.55f, 0.7f, 0.02f), Tex("skin.png", 0.4f, 0.8f, 0, new Color(0.55f, 0.42f, 0.36f)));
        Ball(r, new Vector3(0, 0.08f, -0.012f), 0.09f, Solid(new Color(0.78f, 0.66f, 0.58f), 0.9f), new Vector3(0.8f, 1, 0.1f));
        Box(r, new Vector3(0, -0.15f, -0.012f), new Vector3(0.3f, 0.22f, 0.004f), Solid(new Color(0.2f, 0.12f, 0.1f), 0.9f));
        foreach (var (p, s) in new[] { (new Vector3(0, 0.37f, -0.015f), new Vector3(0.65f, 0.05f, 0.04f)), (new Vector3(0, -0.37f, -0.015f), new Vector3(0.65f, 0.05f, 0.04f)), (new Vector3(0.3f, 0, -0.015f), new Vector3(0.05f, 0.78f, 0.04f)), (new Vector3(-0.3f, 0, -0.015f), new Vector3(0.05f, 0.78f, 0.04f)) })
            Box(r, p, s, bone);
        foreach (var p in new[] { new Vector3(0.3f, 0.37f, -0.03f), new Vector3(-0.3f, 0.37f, -0.03f), new Vector3(0.3f, -0.37f, -0.03f), new Vector3(-0.3f, -0.37f, -0.03f) })
            Ball(r, p, 0.04f, bone);
    }

    public static ShaderMaterial StaticMat() => AnnexMeshX.CrtStatic();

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
            var p = new Vector3((float)rnd.NextDouble() * 2.2f - 1.1f, 0.36f + i * 0.003f, (float)rnd.NextDouble() * 1.4f - 0.7f);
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

    /// <summary>
    /// Generator 003-IX: a skid-mounted diesel set dressed in CB's own art: panelled steel housing
    /// (metalpanels), a control cabinet front (controlpanel), louvred engine bay doors (misc),
    /// a muffler and exhaust stack to the ceiling and a coolant line into the wall (Pipes).
    /// Faces -z; front face at z = -1.0, footprint 3.2 x 2.0, housing top at 2.0.
    /// </summary>
    static void Generator003(Node3D r)
    {
        var panels = AnnexPanel.Cb("metalpanels.jpg", new Color(0.78f, 0.8f, 0.74f));
        var dark = AnnexPanel.Cb("dirtymetal.jpg", new Color(0.55f, 0.55f, 0.55f));
        var control = AnnexPanel.Cb("controlpanel.jpg");
        var misc = AnnexPanel.Cb("misc.jpg");
        var pipe = AnnexPanel.Cb("Pipes.jpg");
        var pipeCap = AnnexPanel.Cb("Pipes.jpg");
        var side = new AnnexPanel.Face(panels, 1.0f);

        // skid: a dark steel frame under everything, hazard-striped along its front edge
        AnnexPanel.Box(r, new Vector3(0, 0.07f, 0), new Vector3(3.4f, 0.14f, 2.2f), new AnnexPanel.Face(dark, 1.2f));
        AnnexPanel.Box(r, new Vector3(0, 0.07f, -1.104f), new Vector3(3.3f, 0.08f, 0.006f), new AnnexPanel.Face(Tex("hazard.png"), 0.4f));
        // the housing: left a control cabinet, right the engine bay behind two rows of louvred doors
        AnnexPanel.Box(r, new Vector3(-0.9f, 1.07f, 0), new Vector3(1.4f, 1.86f, 2.0f), side,
            front: new AnnexPanel.Face(control, Region: new Rect2(0.02f, 0.02f, 0.46f, 0.96f)));
        AnnexPanel.Box(r, new Vector3(0.7f, 1.07f, 0), new Vector3(1.8f, 1.86f, 2.0f), side,
            front: new AnnexPanel.Face(panels, 1.0f));
        foreach (float y in new[] { 0.45f, 0.98f })
            AnnexPanel.Box(r, new Vector3(0.7f, y, -1.012f), new Vector3(1.7f, 0.5f, 0.024f), new AnnexPanel.Face(dark, 1f),
                front: new AnnexPanel.Face(misc, Region: new Rect2(0.0f, 0.75f, 1.0f, 0.25f)));
        // seam strip between the cabinet and the engine bay, and corner angle-iron
        var iron = Solid(new Color(0.2f, 0.2f, 0.21f), 0.5f, 0.5f);
        Box(r, new Vector3(-0.2f, 1.07f, -1.01f), new Vector3(0.05f, 1.86f, 0.02f), iron);
        foreach (float x in new[] { -1.6f, 1.6f }) foreach (float z in new[] { -1.0f, 1.0f })
                Box(r, new Vector3(x, 1.07f, z), new Vector3(0.07f, 1.88f, 0.07f), iron);
        // gauge plate on the engine bay: three dials with bezels, faces and needles
        AnnexPanel.Box(r, new Vector3(0.7f, 1.4f, -1.012f), new Vector3(1.2f, 0.3f, 0.024f), new AnnexPanel.Face(dark, 0.6f));
        var bezel = Solid(new Color(0.55f, 0.56f, 0.58f), 0.4f, 0.7f);
        for (int i = 0; i < 3; i++)
        {
            var c = new Vector3(0.3f + i * 0.4f, 1.4f, -1.028f);
            Cyl(r, c, 0.1f, 0.008f, Solid(new Color(0.88f, 0.87f, 0.8f)), new Vector3(90, 0, 0), 24);
            Torus(r, c + new Vector3(0, 0, -0.006f), 0.1f, 0.012f, bezel, new Vector3(90, 0, 0));
            Box(r, c + new Vector3(0, 0.03f, -0.008f), new Vector3(0.008f, 0.07f, 0.003f), Solid(new Color(0.7f, 0.08f, 0.06f)), new Vector3(0, 0, -50 + i * 40));
        }
        // top: air filter drum, muffler on brackets, exhaust stack up to the ceiling
        AnnexPanel.Pipe(r, new Vector3(-1.0f, 2.22f, 0.3f), 0.3f, 0.44f, AnnexPanel.Cb("Pipes_NoRust2.jpg", new Color(0.6f, 0.62f, 0.6f)), dark);
        foreach (float x in new[] { 0.2f, 1.0f })
            Box(r, new Vector3(x, 2.09f, 0.45f), new Vector3(0.08f, 0.18f, 0.5f), iron);
        AnnexPanel.Pipe(r, new Vector3(0.6f, 2.4f, 0.45f), 0.22f, 1.3f, pipe, dark, new Vector3(0, 0, 90));
        AnnexPanel.Pipe(r, new Vector3(1.15f, 3.42f, 0.45f), 0.11f, 2.16f, pipe, null);
        Torus(r, new Vector3(1.15f, 4.47f, 0.45f), 0.15f, 0.025f, iron);                  // ceiling flange
        // coolant line out of the left side into the wall, flanged at both ends
        AnnexPanel.Pipe(r, new Vector3(-2.29f, 1.0f, 0.4f), 0.12f, 1.38f, pipe, null, new Vector3(0, 0, 90));
        foreach (float x in new[] { -1.64f, -2.95f })
            Cyl(r, new Vector3(x, 1.0f, 0.4f), 0.17f, 0.04f, iron, new Vector3(0, 0, 90), 16);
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
        Box(r, new Vector3(-0.55f, 1.3f, -0.047f), new Vector3(0.09f, 2.4f, 0.014f), iron, new Vector3(0, 0, 22)); // braces sit under the straps
        Box(r, new Vector3(0.55f, 1.3f, -0.047f), new Vector3(0.09f, 2.4f, 0.014f), iron, new Vector3(0, 0, -22));
        // frame
        var frame = Tex("planks.png", 0.5f, 0.95f, 0, new Color(0.7f, 0.65f, 0.6f));
        Box(r, new Vector3(-1.18f, 1.4f, 0.02f), new Vector3(0.18f, 2.8f, 0.24f), frame);
        Box(r, new Vector3(1.18f, 1.4f, 0.02f), new Vector3(0.18f, 2.8f, 0.24f), frame);
        Box(r, new Vector3(0, 2.86f, 0.02f), new Vector3(2.5f, 0.18f, 0.22f), frame);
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
        Box(r, new Vector3(0, 1.224f, 0), new Vector3(0.92f, 0.424f, 0.62f), Glass); // clear of the velvet and the lid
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
        Cyl(r, new Vector3(0, 1.45f, 0), 1.3f, 2.4f, Glass, null, 40).Name = "Glass";
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6;
            Cyl(r, new Vector3(Mathf.Cos(a) * 1.35f, 1.45f, Mathf.Sin(a) * 1.35f), 0.04f, 2.4f, steel, null, 10);
        }
        // the red ice, faceted lumps
        var ice = AnnexMeshX.RedIce();
        Inst(Blob(0.7f, 0.3f, 61, 10, 2.2f, 0.75f), ice, r, new Vector3(0, 0.85f, 0));      // low-poly: facets
        Inst(Blob(0.32f, 0.35f, 62, 8), ice, r, new Vector3(0.55f, 0.55f, 0.35f));
        foreach (var (p, s, seed) in new[] { (new Vector3(0, 1.2f, 0), 0.9f, 63), (new Vector3(-0.5f, 0.45f, -0.3f), 0.5f, 64), (new Vector3(0.4f, 0.4f, -0.5f), 0.45f, 65), (new Vector3(0.6f, 0.9f, 0.4f), 0.4f, 66) })
        {
            var c = AnnexMeshX.IceCluster(seed, 9, s, ice);
            c.Position = p;
            r.AddChild(c);
        }
        Inst(AnnexMeshX.Puddle(1.1f, 67), AnnexMeshX.RedIce(true), r, new Vector3(0, 0.305f, 0)); // melt pooled on the base plate
        // pipes to the ceiling
        Cyl(r, new Vector3(0.9f, 3.6f, 0), 0.1f, 1.4f, steel);
        Cyl(r, new Vector3(-0.9f, 3.6f, 0), 0.1f, 1.4f, steel);
    }

    static void Cooler009(Node3D r)
    {
        // a refrigeration unit: panelled steel cabinet (front z = -0.60), louvred intake along the
        // bottom, a fan shroud with the fan (named "Fan", spun by the module) behind a grille
        var panel = new AnnexPanel.Face(AnnexPanel.Cb("metalpanels.jpg", new Color(0.66f, 0.74f, 0.82f)), 1.2f);
        AnnexPanel.Box(r, new Vector3(0, 1.2f, 0), new Vector3(2.4f, 2.4f, 1.2f), panel);
        AnnexPanel.Box(r, new Vector3(0, 0.33f, -0.612f), new Vector3(2.2f, 0.46f, 0.024f), new AnnexPanel.Face(AnnexPanel.Cb("dirtymetal.jpg"), 1f),
            front: new AnnexPanel.Face(AnnexPanel.Cb("misc.jpg"), Region: new Rect2(0.0f, 0.75f, 1.0f, 0.25f)));
        AnnexPanel.Box(r, new Vector3(0, 0.07f, 0), new Vector3(2.46f, 0.14f, 1.26f), new AnnexPanel.Face(AnnexPanel.Cb("dirtymetal.jpg", new Color(0.5f, 0.5f, 0.5f)), 1f));
        Cyl(r, new Vector3(0, 1.4f, -0.61f), 0.7f, 0.02f, Solid(new Color(0.15f, 0.15f, 0.15f), 0.6f, 0.5f), new Vector3(90, 0, 0), 32);
        Torus(r, new Vector3(0, 1.4f, -0.625f), 0.7f, 0.025f, Solid(new Color(0.3f, 0.31f, 0.33f), 0.5f, 0.5f), new Vector3(90, 0, 0));
        // body front -0.60, dark shroud to -0.62, fan blades -0.628, grille bars from -0.64 (each 3 mm further out)
        for (int i = 0; i < 5; i++) Box(r, new Vector3(0, 1.4f, -0.64f - i * 0.005f), new Vector3(1.3f, 0.04f, 0.01f), Solid(new Color(0.5f, 0.5f, 0.5f), 0.4f, 0.8f), new Vector3(0, 0, i * 36));
        var fan = Box(r, new Vector3(0, 1.4f, -0.628f), new Vector3(1.2f, 0.12f, 0.005f), Solid(new Color(0.3f, 0.3f, 0.32f), 0.4f, 0.7f));
        fan.Name = "Fan";
        AnnexPanel.Pipe(r, new Vector3(0.8f, 2.8f, 0), 0.08f, 0.8f, AnnexPanel.Cb("Pipes.jpg"), null);
    }

    static void Valve(Node3D r, Color c)
    {
        var m = Solid(c, 0.5f, 0.4f);
        Torus(r, Vector3.Zero, 0.3f, 0.03f, m, new Vector3(0, 0, 90));
        for (int i = 0; i < 3; i++) Box(r, Vector3.Zero, new Vector3(0.04f + i * 0.008f, 0.6f, 0.04f + i * 0.008f), m, new Vector3(i * 60, 0, 0));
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
            if (open && i != 0) { var c = new Node3D { Name = $"Collar{i + 1}", Position = p + new Vector3(0, -0.08f, -0.02f) }; Collar010(c, false); r.AddChild(c); }
        }
    }
}
