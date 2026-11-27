using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// CreateDecal at runtime: a sprite (SpriteViewMode 2) with one of CB's DecalTextures, rotated
/// pitch/yaw/roll (pitch 90 lays it on the floor), Size the half-width (ScaleSprite; CB's default 1.0).
/// multiply: EntityBlend 2 + EntityFX 1+8 (the pocket dimension's floor marks: fullbright, no fog).
/// Static for now: no SizeChange/AlphaChange growth or timers.
/// </summary>
public static class Decals
{
    static string TexturePath(int id) => id switch
    {
        <= 6 => $"GFX\\decal{id + 1}.png",
        7 => "GFX\\items\\INVpaperstrips.jpg",
        <= 12 => $"GFX\\decalpd{id - 7}.jpg",
        <= 14 => $"GFX\\bullethole{id - 12}.jpg",
        <= 16 => $"GFX\\blooddrop{id - 14}.png",
        17 => "GFX\\decal8.png",
        18 => "GFX\\decalpd6.dc",
        19 => "GFX\\decal19.png",
        _ => "GFX\\decal427.png",
    };

    public static MeshInstance3D? Spawn(Node parent, int id, Vector3 b, float pitch, float yaw, float roll, float size = 1, float alpha = 1, bool multiply = false)
    {
        var tex = TextureCache.Load(GamePaths.Resolve(TexturePath(id)));
        if (tex == null) return null;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = tex, AlbedoColor = new Color(1, 1, 1, alpha),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        if (multiply)
        {
            mat.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
            mat.BlendMode = BaseMaterial3D.BlendModeEnum.Mul;
            mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            mat.DisableFog = true;
        }
        var m = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2 * size, 2 * size) * Units.BlitzToMeters }, MaterialOverride = mat };
        m.Position = Units.FromBlitz(b.X, b.Y, b.Z);
        m.Basis = ModelBuilder.BlitzEuler(pitch, yaw, roll);
        parent.AddChild(m);
        return m;
    }
}
