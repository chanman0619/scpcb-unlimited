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
    /// <summary>CB's room emitters (CreateEmitter type 0: vents, tunnel bursts, test-room gas) use
    /// ParticleTextures(0), smoke.png, which is black; smoke2.png (white) is only for steam and the
    /// gateway airlocks' gas (user report 2026-12-10: the rooms' smoke was white).</summary>
    public const string SmokeBlack = "GFX\\smoke.png", SmokeWhite = "GFX\\smoke2.png";

    public static CpuParticles3D Emit(Node parent, Vector3 blitzPos, Vector3 blitzDir, float speed, float sizeChange, float randAngle, float duration = 0, string texture = SmokeBlack)
    {
        float alpha = texture == SmokeBlack ? 0.5f : 0.3f;
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve(texture)),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true,
            // soft particles: a grown puff fades where it meets a wall instead of showing a straight edge
            ProximityFadeEnabled = true, ProximityFadeDistance = 0.6f,
        };
        // the quad is the puff's final size and the curve grows it from a fraction to 1: CPUParticles3D
        // clamps the scale curve to 0..1, so a curve rising past 1 left every puff at its start size
        float grow = 1 + sizeChange * 70 * 3 / 0.05f;
        var quad = new QuadMesh { Size = Vector2.One * 0.1f * grow * Units.BlitzToMeters, Material = mat };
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
            ScaleAmountCurve = new Curve(),
            Color = new Color(1, 1, 1, texture == SmokeBlack ? 1 : alpha), // (multiplied by the ramp: black's opacity is the ramp's alone)
            // white is faint (the puffs overlap heavily now they grow); black (CB smoke.png) starts dense,
            // CB's A = 1 fading by 0.008 a tick: faint black disappears into the dark rooms
            ColorRamp = new Gradient { Colors = new[] { new Color(1, 1, 1, alpha), new Color(1, 1, 1, 0) } },
        };
        p.ScaleAmountCurve.AddPoint(new Vector2(0, 1 / grow));
        p.ScaleAmountCurve.AddPoint(new Vector2(1, 1));
        p.ScaleAmountMax = 1;
        p.Position = Units.FromBlitz(blitzPos.X, blitzPos.Y, blitzPos.Z);
        parent.AddChild(p);
        if (duration > 0) parent.GetTree().CreateTimer(duration).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.Emitting = false; };
        return p;
    }
}
