using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// CB's emitters (CreateEmitter): a jet of smoke2.png billboards from a point in a direction,
/// growing and fading. Approximated with CpuParticles3D; <paramref name="lifetime"/> in seconds,
/// 0 for a continuous emitter.
/// </summary>
public static class Smoke
{
    public static CpuParticles3D Emit(Node parent, Vector3 blitzPos, Vector3 blitzDir, float speed, float sizeChange, float randAngle, float duration = 0, string texture = "GFX\\smoke2.png")
    {
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve(texture)),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true,
        };
        var quad = new QuadMesh { Size = Vector2.One * 0.1f * Units.BlitzToMeters, Material = mat };
        var p = new CpuParticles3D
        {
            Mesh = quad,
            Amount = 40,
            Lifetime = 3.0f,
            Emitting = true,
            OneShot = false,
            Direction = new Vector3(blitzDir.X, blitzDir.Y, -blitzDir.Z).Normalized(),
            Spread = randAngle,
            InitialVelocityMin = speed * 70 * Units.BlitzToMeters * 0.8f,
            InitialVelocityMax = speed * 70 * Units.BlitzToMeters,
            Gravity = Vector3.Zero,
            ScaleAmountMin = 1, ScaleAmountMax = 1,
            ScaleAmountCurve = new Curve { MaxValue = 1000 },
            Color = new Color(1, 1, 1, 0.6f),
            ColorRamp = new Gradient { Colors = new[] { new Color(1, 1, 1, 0.6f), new Color(1, 1, 1, 0) } },
        };
        p.ScaleAmountCurve.AddPoint(new Vector2(0, 1));
        p.ScaleAmountCurve.AddPoint(new Vector2(1, 1 + sizeChange * 70 * 3 / 0.05f));
        p.ScaleAmountMax = 1;
        p.Position = Units.FromBlitz(blitzPos.X, blitzPos.Y, blitzPos.Z);
        parent.AddChild(p);
        if (duration > 0) parent.GetTree().CreateTimer(duration).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.Emitting = false; };
        return p;
    }
}
