using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// Particle effects for annex rooms, built from CB's own puff sprites (GFX\smoke2.png, a soft white
/// cloud; GFX\smoke.png, a dark one): camera-facing quads that turn, grow and change colour over
/// their life, stirred by turbulence. Fire is additive (hot core to orange to dark red), with a
/// separate soot plume over it; steam is a slow, faint, swelling haze. CPU particles: the GPU ones
/// ignored their process settings here (never rose, never changed colour).
/// </summary>
public static class AnnexFx
{
    public static StandardMaterial3D Sprite(string cbPath, bool additive)
    {
        var m = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve(cbPath)),
            VertexColorUseAsAlbedo = true, VertexColorIsSrgb = false,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        if (additive) m.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
        return m;
    }

    static GradientTexture1D Ramp(params (float at, Color c)[] stops)
    {
        var g = new Gradient();
        g.Offsets = System.Array.ConvertAll(stops, s => s.at);
        g.Colors = System.Array.ConvertAll(stops, s => s.c);
        return new GradientTexture1D { Gradient = g };
    }

    static CurveTexture Curve(params (float t, float v)[] pts)
    {
        var c = new Curve();
        foreach (var (t, v) in pts) c.AddPoint(new Vector2(t, v));
        return new CurveTexture { Curve = c };
    }

    /// <summary>Flames filling a box (half-extents) that rise from pos, and the soot above them.
    /// Returns both emitters (set Emitting on each); the soot lingers a little after.</summary>
    public static (CpuParticles3D flames, CpuParticles3D soot) Fire(Node3D parent, Vector3 pos, Vector3 halfExtents, int amount = 260, float height = 2.2f)
    {
        float rise = height / 0.9f;
        var flames = new CpuParticles3D
        {
            Amount = amount, Lifetime = 0.9f, Emitting = false, Position = pos, LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = halfExtents,
            Direction = Vector3.Up, Spread = 6, InitialVelocityMin = rise * 0.8f, InitialVelocityMax = rise * 1.2f,
            Gravity = new Vector3(0, 2.5f, 0), DampingMin = 0.2f, DampingMax = 0.6f,
            AngleMin = 0, AngleMax = 360, AngularVelocityMin = -90, AngularVelocityMax = 90,
            ScaleAmountMin = 0.7f, ScaleAmountMax = 1.3f,
            ScaleAmountCurve = Curve((0, 0.8f), (0.4f, 1f), (1, 0.5f)).Curve,
            // additive and heavily overlapped: each sprite faint, or the sum burns out to white
            ColorRamp = Ramp((0, new Color(1f, 0.85f, 0.45f, 0.35f)), (0.15f, new Color(1f, 0.6f, 0.12f, 0.32f)),
                             (0.55f, new Color(1f, 0.35f, 0.05f, 0.24f)), (0.85f, new Color(0.7f, 0.12f, 0.02f, 0.1f)), (1, new Color(0.3f, 0.04f, 0f, 0f))).Gradient,
            Mesh = new QuadMesh { Size = new Vector2(0.85f, 1.1f), Material = Sprite("GFX\\smoke2.png", true) },
        };
        parent.AddChild(flames);
        var soot = new CpuParticles3D
        {
            Amount = amount / 4, Lifetime = 3.5f, Emitting = false, Position = pos + new Vector3(0, height * 0.6f, 0), LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = halfExtents * 0.8f,
            Direction = Vector3.Up, Spread = 25, InitialVelocityMin = 0.4f, InitialVelocityMax = 0.9f, Gravity = new Vector3(0, 0.2f, 0),
            AngleMin = 0, AngleMax = 360, AngularVelocityMin = -20, AngularVelocityMax = 20,
            ScaleAmountMin = 1.2f, ScaleAmountMax = 2f, ScaleAmountCurve = Curve((0, 0.6f), (1, 1.8f)).Curve,
            ColorRamp = Ramp((0, new Color(0.15f, 0.12f, 0.1f, 0f)), (0.15f, new Color(0.12f, 0.1f, 0.09f, 0.55f)), (1, new Color(0.1f, 0.1f, 0.1f, 0f))).Gradient,
            Mesh = new QuadMesh { Size = new Vector2(0.9f, 0.9f), Material = Sprite("GFX\\smoke.png", false) },
        };
        parent.AddChild(soot);
        return (flames, soot);
    }

    /// <summary>A slow haze of steam filling a box (half-extents) round pos: faint puffs that swell,
    /// drift up and thin out. Always on.</summary>
    public static CpuParticles3D Steam(Node3D parent, Vector3 pos, Vector3 halfExtents, int amount = 70, float alpha = 0.16f)
    {
        var steam = new CpuParticles3D
        {
            Amount = amount, Lifetime = 7f, Preprocess = 7f, Position = pos,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = halfExtents,
            Direction = Vector3.Up, Spread = 60, InitialVelocityMin = 0.05f, InitialVelocityMax = 0.18f, Gravity = new Vector3(0, 0.03f, 0),
            AngleMin = 0, AngleMax = 360, AngularVelocityMin = -8, AngularVelocityMax = 8,
            ScaleAmountMin = 1.5f, ScaleAmountMax = 2.6f, ScaleAmountCurve = Curve((0, 0.4f), (1, 1.6f)).Curve,
            ColorRamp = Ramp((0, new Color(1, 1, 1, 0)), (0.3f, new Color(1f, 0.98f, 0.95f, alpha)), (0.7f, new Color(1f, 0.98f, 0.95f, alpha * 0.7f)), (1, new Color(1, 1, 1, 0))).Gradient,
            Mesh = new QuadMesh { Size = new Vector2(0.8f, 0.8f), Material = Sprite("GFX\\smoke2.png", false) },
        };
        parent.AddChild(steam);
        return steam;
    }
}
