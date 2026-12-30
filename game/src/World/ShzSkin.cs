using System.Collections.Generic;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// Super Heavy Zone rooms (layout 3, user 2026-12-18: "more iron-y and metal textures inside its zone"): a CB room's
/// walls, floors and ceilings re-skinned with CB's own metal textures; the baked lightmaps stay, so the rooms keep
/// CB's shading. Doors, props, signs and glass are left as they are.
/// </summary>
public static class ShzSkin
{
    static readonly Dictionary<(Material, bool), Material> Swapped = new();
    static Texture2D? _office, _officeGreen;

    /// <summary>Living Quarter Zones (user 2026-12-18): the Entrance Zone's office wall with green stripes for its orange
    /// ones, made from CB's own texture at load (its orange pixels get red and green swapped).</summary>
    static Texture2D? OfficeGreen()
    {
        if (_officeGreen != null) return _officeGreen;
        var img = Image.LoadFromFile(GamePaths.Resolve(@"GFX\map\officewall.jpg"));
        if (img == null) return null;
        img.Decompress();
        if (img.GetFormat() != Image.Format.Rgb8) img.Convert(Image.Format.Rgb8);
        byte[] px = img.GetData();
        for (int i = 0; i + 2 < px.Length; i += 3)
        {
            int r = px[i], g = px[i + 1], b = px[i + 2];
            if (r - g > 25 && g - b > 10) { px[i] = (byte)(g * 0.9f); px[i + 1] = (byte)r; px[i + 2] = (byte)(b * 0.95f); }
        }
        var outImg = Image.CreateFromData(img.GetWidth(), img.GetHeight(), false, Image.Format.Rgb8, px);
        outImg.GenerateMipmaps();
        return _officeGreen = ImageTexture.CreateFromImage(outImg);
    }

    /// <summary>A Living Quarter Zone room or hub: its orange-striped office walls turned green.</summary>
    public static void ApplyLqz(Node root)
    {
        var green = OfficeGreen();
        if (green == null) return;
        _office ??= TextureCache.Load(GamePaths.Resolve(@"GFX\map\officewall.jpg"));
        foreach (var n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            if (mi.Mesh == null) continue;
            if (mi.MaterialOverride is StandardMaterial3D om && om.AlbedoTexture == _office) { mi.MaterialOverride = GreenStd(om, green); continue; }
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var m = mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i);
                if (m == null) continue;
                if (!Swapped.TryGetValue((m, true), out var sw))
                {
                    sw = m;
                    if (m is ShaderMaterial sm && sm.HasMeta(Sn.Of("diffuse_name")) && (string)sm.GetMeta(Sn.Of("diffuse_name")) == "officewall.jpg")
                    {
                        var c = (ShaderMaterial)sm.Duplicate();
                        c.SetShaderParameter(Sn.Of("diffuse_tex"), green);
                        sw = c;
                    }
                    else if (m is StandardMaterial3D st && st.AlbedoTexture == _office) sw = GreenStd(st, green);
                    Swapped[(m, true)] = sw;
                }
                if (sw != m) mi.SetSurfaceOverrideMaterial(i, sw);
            }
        }
    }

    static Material GreenStd(StandardMaterial3D m, Texture2D green)
    {
        if (Swapped.TryGetValue((m, true), out var sw)) return sw;
        var c = (StandardMaterial3D)m.Duplicate();
        c.AlbedoTexture = green;
        return Swapped[(m, true)] = c;
    }
    static readonly bool Log = System.Environment.GetEnvironmentVariable("SHZLOG") == "1";

    /// <summary>The metal texture a room texture becomes, or null to keep it.</summary>
    static string? MetalFor(string tex)
    {
        if (tex == "" || tex.Contains("door") || tex.Contains("sign") || tex.Contains("label") || tex.Contains("glass") || tex.Contains("monitor") || tex.Contains("_lm")) return null;
        if (tex.Contains("floor")) return "metal3.jpg";          // diamond plate
        if (tex.Contains("ceiling")) return "metal_darker.jpg";
        if (tex.Contains("wall")) return "metalpanels.jpg";      // riveted iron plates
        if (tex.Contains("concrete") || tex.Contains("tile")) return "dirtymetal.jpg";
        return null;
    }

    public static void Apply(Node root)
    {
        foreach (var n in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            if (mi.Mesh == null) continue;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var m = mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i);
                if (m == null) continue;
                if (!Swapped.TryGetValue((m, false), out var sw))
                {
                    sw = m;
                    if (m is ShaderMaterial sm && sm.HasMeta(Sn.Of("diffuse_name")) && MetalFor((string)sm.GetMeta(Sn.Of("diffuse_name"))) is { } metal)
                    {
                        var tex = TextureCache.Load(GamePaths.Resolve(@"GFX\map\" + metal));
                        if (tex != null)
                        {
                            var c = (ShaderMaterial)sm.Duplicate();
                            c.SetShaderParameter(Sn.Of("diffuse_tex"), tex);
                            sw = c;
                        }
                    }
                    Swapped[(m, false)] = sw;
                    if (Log) GD.Print($"shzskin {(m is ShaderMaterial q && q.HasMeta(Sn.Of("diffuse_name")) ? (string)q.GetMeta(Sn.Of("diffuse_name")) : m.GetType().Name)} -> {(sw != m ? "swapped" : "kept")}");
                }
                if (sw != m) mi.SetSurfaceOverrideMaterial(i, sw);
            }
        }
    }
}
