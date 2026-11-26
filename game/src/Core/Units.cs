using Godot;

namespace ScpcbD.Core;

/// <summary>
/// Conversion between SCP:CB (Blitz3D) space and Godot space.
///
/// Blitz3D is left-handed (x right, y up, +z forward). Godot is right-handed (-z forward),
/// so z is mirrored, and mirroring reverses triangle winding.
///
/// Scale: the CB player's eye sits 0.9 Blitz units above the floor (ellipsoid collider
/// y-radius 0.30 plus camera offset 0.6), so 1 Blitz unit is about 2 m. Simulation code
/// ported from CB stays in Blitz units and converts here, so CB's tuned constants
/// (speeds, distances) can be carried over unchanged.
/// </summary>
public static class Units
{
    public const float BlitzToMeters = 2.0f;

    /// <summary>CB's simulation runs at 70 ticks per second (FPSfactor = elapsed * 70).</summary>
    public const int TickRate = 70;

    public static Vector3 FromBlitz(System.Numerics.Vector3 v, float scale = 1f) =>
        new(v.X * scale * BlitzToMeters, v.Y * scale * BlitzToMeters, -v.Z * scale * BlitzToMeters);

    public static Vector3 FromBlitz(float x, float y, float z) =>
        new(x * BlitzToMeters, y * BlitzToMeters, -z * BlitzToMeters);

    /// <summary>Blitz yaw (degrees, positive turns left seen from above) to Godot Y rotation (radians).</summary>
    public static float YawFromBlitz(float yawDeg) => Mathf.DegToRad(yawDeg);

    /// <summary>CB's CurveValue: eases old toward target by 1/smooth per tick.</summary>
    public static float CurveValue(float target, float old, float smooth) =>
        smooth < 1f ? target : old + (target - old) * (1f / smooth);
}
