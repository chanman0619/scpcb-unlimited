using System.Collections.Generic;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Core;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// How the layout 7 checkpoints look (user 2026-12-22; Sim/Map/Checkpoints.cs): the signs CB's checkpoint meshes carry,
/// re-lettered for the zones CB doesn't have, and the living quarters' security hall. CB's sign atlas, miscsigns.jpg, holds
/// a panel per zone; a copy of it at twice the size gets another panel over the ENTRANCE ZONE one (what checkpoint2 shows
/// on its way in; its way out says HEAVY CONTAINMENT ZONE already).
/// </summary>
public static class CheckpointRooms
{
    const string Atlas = "miscsigns.jpg";
    static readonly Dictionary<string, Texture2D?> Signs = new();
    static readonly Dictionary<(Material, string), Material> Swapped = new();

    static Texture2D? SignAtlas(string panel)
    {
        if (Signs.TryGetValue(panel, out var t)) return t;
        var img = Image.LoadFromFile(GamePaths.Resolve(@"GFX\map\" + Atlas));
        var p = Image.LoadFromFile(AnnexMesh.AssetPath(panel));
        if (img == null || p == null || img.IsEmpty() || p.IsEmpty() || img.GetWidth() != 512) return Signs[panel] = null;
        if (img.IsCompressed()) img.Decompress();
        img.Convert(Image.Format.Rgb8); p.Convert(Image.Format.Rgb8);
        img.Resize(1024, 1024, Image.Interpolation.Cubic);
        img.BlitRect(p, new Rect2I(0, 0, p.GetWidth(), p.GetHeight()), new Vector2I(6, 146));
        img.GenerateMipmaps();
        return Signs[panel] = ImageTexture.CreateFromImage(img);
    }

    static void Sign(Node root, string panel)
    {
        if (SignAtlas(panel) is not { } tex) return;
        foreach (var n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            if (mi.Mesh == null) continue;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is not ShaderMaterial sm) continue;
                if (!sm.HasMeta(Sn.Of("diffuse_name")) || (string)sm.GetMeta(Sn.Of("diffuse_name")) != Atlas) continue;
                if (!Swapped.TryGetValue((sm, panel), out var sw))
                {
                    var c = (ShaderMaterial)sm.Duplicate();
                    c.SetShaderParameter(Sn.Of("diffuse_tex"), tex);
                    Swapped[(sm, panel)] = sw = c;
                }
                mi.SetSurfaceOverrideMaterial(i, sw);
            }
        }
    }

    /// <summary>The super heavy checkpoint: its signs, and a lit board on the pillar between the lanes on each side, where
    /// CB's checkpoints hang their lockdown monitors (it has no lockdown).</summary>
    public static void DressShz(Node3D root)
    {
        Sign(root, "zonesign_shcz.png");
        void Board(string file, float z, float yaw)
        {
            var n = new Node3D { Name = "ZoneBoard", Position = new Vector3(152 / 128f, 2.95f, z), Rotation = new Vector3(0, Mathf.DegToRad(yaw), 0) };
            root.AddChild(n);
            n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.26f, 0.66f, 0.08f) }, Position = new Vector3(0, 0, -0.04f), MaterialOverride = AnnexKit.Flat(new Color(0.1f, 0.1f, 0.11f)) });
            var face = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath(file)), AlbedoColor = new Color(0.8f, 0.8f, 0.8f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
            n.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.2f, 0.6f) }, Position = new Vector3(0, 0, 0.004f), MaterialOverride = face });
        }
        Board("zoneboard_shcz.png", -2.835f, 180);   // seen on the way in
        Board("zoneboard_hcz.png", 0.835f, 0);
    }
    /// <summary>CB's own checkpoint where the zone past it is a living quarters.</summary>
    public static void SignLqz(Node root) => Sign(root, "zonesign_lqz.png");

    // ---------------------------------------------------------------- the living quarters' security hall

    /// <summary>A straight hall across its cell, a line of security across its middle: two walk-through detector arches,
    /// an X-ray belt on one side, the guard's desk on the other, waist-high rails closing the rest. The arches' lamps are
    /// MetalDetectors'. +z is the living quarters.</summary>
    public static Node3D BuildLqz()
    {
        var root = new Node3D { Name = Checkpoints.Lqz };
        var kit = new AnnexKit(root);
        const float L = 7.8f, W = StorageRoomSpecs.HalfW;
        float h = StorageRoomSpecs.Height(Checkpoints.Lqz), ax = Checkpoints.ArchX, aw = Checkpoints.ArchW / 2;
        var open = new AnnexKit.Openings().Door(0, 0, Annex.Annex.DoorHoleW, Annex.Annex.DoorHoleH).Door(2, 0, Annex.Annex.DoorHoleW, Annex.Annex.DoorHoleH);
        kit.Room(-W, -L, W, L, 0, h, AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg"), open);
        StandardMaterial3D Paint(float r, float g, float b) => AnnexKit.Mat("whitewall.jpg", new Color(r, g, b));
        var frame = Paint(0.66f, 0.68f, 0.7f); var dark = Paint(0.2f, 0.21f, 0.23f); var steel = Paint(0.5f, 0.52f, 0.55f);
        var black = AnnexKit.Flat(new Color(0.05f, 0.05f, 0.055f)); var yellow = AnnexKit.Flat(new Color(0.85f, 0.7f, 0.1f));

        // the arches: two deep posts and a head, dark strips down their inner faces
        foreach (int s in new[] { -1, 1 })
        {
            foreach (int e in new[] { -1, 1 })
            {
                float px = s * ax + e * (aw + 0.07f);
                kit.Box(new Vector3(px, 1.075f, 0), new Vector3(0.14f, 2.15f, 0.62f), frame, 1f);
                kit.Box(new Vector3(px - e * 0.072f, 1.1f, 0), new Vector3(0.006f, 1.8f, 0.3f), dark, 1f, false);
                kit.Box(new Vector3(px, 0.05f, 0), new Vector3(0.2f, 0.1f, 0.7f), dark, 1f, false);
            }
            kit.Box(new Vector3(s * ax, 2.3f, 0), new Vector3(2 * aw + 0.28f, 0.3f, 0.62f), frame, 1f);
            // the mat to walk over, and the line to wait behind
            kit.Box(new Vector3(s * ax, 0.004f, 0), new Vector3(2 * aw - 0.1f, 0.006f, 1.7f), dark, 1f, false);
            foreach (int e in new[] { -1, 1 }) kit.Box(new Vector3(s * ax, 0.003f, e * 1.7f), new Vector3(1.1f, 0.004f, 0.09f), yellow, 1f, false);
        }
        // between the arches
        float gap = 2 * (ax - aw - 0.14f);
        kit.Box(new Vector3(0, 0.55f, 0), new Vector3(gap - 0.01f, 1.1f, 0.1f), steel, 1f);

        float ox = ax + aw + 0.14f;   // the arches' outer faces
        // -x: the belt through an X-ray cabinet, a tray waiting on it
        float bx = -(ox + 0.62f);
        kit.Box(new Vector3(bx, 0.4f, 0), new Vector3(0.9f, 0.8f, 3.6f), steel, 1f);
        kit.Box(new Vector3(bx, 0.812f, 0), new Vector3(0.72f, 0.02f, 3.5f), black, 1f, false);
        foreach (int e in new[] { -1, 1 })
        {
            kit.Box(new Vector3(bx + e * 0.47f, 1.12f, 0), new Vector3(0.1f, 0.6f, 1.5f), frame, 1f);       // the cabinet's sides, open at the ends
            kit.Box(new Vector3(bx, 1.09f, e * 0.742f), new Vector3(0.83f, 0.5f, 0.012f), black, 1f, false); // the rubber curtains
        }
        kit.Box(new Vector3(bx, 1.52f, 0), new Vector3(1.04f, 0.2f, 1.5f), frame, 1f);
        foreach (float tz in new[] { -1.35f, 1.3f })
        {
            kit.Box(new Vector3(bx, 0.835f, tz), new Vector3(0.46f, 0.02f, 0.6f), Paint(0.35f, 0.42f, 0.55f), 1f, false);
            foreach (int e in new[] { -1, 1 })
            {
                kit.Box(new Vector3(bx + e * 0.22f, 0.875f, tz), new Vector3(0.02f, 0.058f, 0.6f), Paint(0.35f, 0.42f, 0.55f), 1f, false);
                kit.Box(new Vector3(bx, 0.875f, tz + e * 0.29f), new Vector3(0.418f, 0.058f, 0.02f), Paint(0.35f, 0.42f, 0.55f), 1f, false);
            }
        }
        // rails: arch to belt, belt to wall, arch to wall on the desk's side
        void Rail(float x0, float x1)
        {
            float c = (x0 + x1) / 2, len = x1 - x0;
            kit.Box(new Vector3(c, 1.05f, 0), new Vector3(len, 0.06f, 0.08f), steel, 1f, false);
            kit.Box(new Vector3(c, 0.52f, 0), new Vector3(len - 0.02f, 0.9f, 0.03f), dark, 1f, false);
            kit.Collider(new Vector3(c, 1.1f, 0), new Vector3(len, 2.2f, 0.12f));   // (nobody climbs over)
        }
        Rail(-ox - 0.095f, -ox - 0.002f);
        Rail(-W + 0.002f, bx - 0.525f);
        Rail(ox + 0.002f, W - 0.002f);

        // +x: the guard's desk on the living quarters side, a monitor and a log on it
        var wood = AnnexKit.Mat("wood.jpg");
        kit.Box(new Vector3(3.1f, 0.76f, 1.7f), new Vector3(1.9f, 0.05f, 0.8f), wood, 1f, false);
        kit.Box(new Vector3(3.1f, 0.38f, 1.33f), new Vector3(1.84f, 0.7f, 0.04f), wood, 1f, false);
        foreach (int e in new[] { -1, 1 }) kit.Box(new Vector3(3.1f + e * 0.9f, 0.365f, 1.72f), new Vector3(0.05f, 0.73f, 0.7f), wood, 1f, false);
        kit.Collider(new Vector3(3.1f, 0.4f, 1.7f), new Vector3(1.9f, 0.8f, 0.8f));
        kit.Prop(@"GFX\map\Props\monitor.x", new Vector3(2.7f, 0.786f, 1.62f), 0, 1f, false);
        kit.Prop(@"GFX\map\Props\keyboard.x", new Vector3(2.7f, 0.786f, 1.95f), 0, 1f, false);
        kit.Prop(@"GFX\map\Props\officeseat_a.x", new Vector3(3.0f, 0, 2.65f), 180);
        kit.Box(new Vector3(3.6f, 0.792f, 1.75f), new Vector3(0.24f, 0.012f, 0.32f), AnnexKit.Flat(new Color(0.85f, 0.84f, 0.8f)), 1f, false);
        // a bench to put your shoes back on
        kit.Box(new Vector3(-W + 0.35f, 0.45f, 4.8f), new Vector3(0.5f, 0.06f, 2.2f), wood, 1f);
        foreach (int e in new[] { -1, 1 }) kit.Box(new Vector3(-W + 0.35f, 0.21f, 4.8f + e * 0.9f), new Vector3(0.4f, 0.42f, 0.06f), steel, 1f);

        // signs, CB's panels: what lies ahead, over the arches and over each door
        void ZoneSign(string file, Vector3 at, float yaw, float w)
        {
            var n = new Node3D { Position = at, Rotation = new Vector3(0, Mathf.DegToRad(yaw), 0), Name = "Plate" };
            root.AddChild(n);
            float sh = w * 64 / 376;
            n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w + 0.04f, sh + 0.04f, 0.03f) }, Position = new Vector3(0, 0, -0.015f), MaterialOverride = dark });
            n.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(w, sh) }, Position = new Vector3(0, 0, 0.004f), MaterialOverride = AnnexMesh.Tex(file) });
        }
        const string Lq = "zonesign_lqz.png", Ez = "zonesign_ez.png";
        float over = 2.45f + 0.36f;
        ZoneSign(Lq, new Vector3(0, over, -0.05f), 180, 2.6f);
        ZoneSign(Ez, new Vector3(0, over, 0.05f), 0, 2.6f);
        foreach (int e in new[] { -1, 1 }) kit.Box(new Vector3(e * 1.1f, (over + h) / 2 + 0.1f, 0), new Vector3(0.04f, h - over - 0.2f, 0.04f), dark, 1f, false);   // hung from the ceiling
        ZoneSign(Lq, new Vector3(0, Annex.Annex.DoorHoleH + 0.42f, L - 0.006f), 180, 1.9f);
        ZoneSign(Ez, new Vector3(0, Annex.Annex.DoorHoleH + 0.42f, -L + 0.006f), 0, 1.9f);
        kit.Plate("ALL METAL ITEMS IN THE TRAY", new Vector3(bx, 1.52f, -0.758f), 180, 0.95f, AnnexPlates.Style.Caution);
        kit.Plate("ALL METAL ITEMS IN THE TRAY", new Vector3(bx, 1.52f, 0.758f), 0, 0.95f, AnnexPlates.Style.Caution);

        int li = 0;
        foreach (var z in new[] { -4.4f, 0.9f, 4.8f }) kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.96f, 0.9f), 0.85f, 8).Name = $"Omni_{li++}";   // LightStreamer streams "Omni*"
        ShzSkin.ApplyLqz(root);   // the living quarters' green stripes
        StorageRooms.Merge(root);
        root.AddChild(new Node3D { Name = "Entities" });
        return root;
    }
}
