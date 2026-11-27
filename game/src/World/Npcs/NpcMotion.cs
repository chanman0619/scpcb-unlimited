using Godot;
using ScpcbD.Core;

namespace ScpcbD.World.Npcs;

/// <summary>
/// NPC movement with step climbing. CB's NPCs collide as ellipsoids, which ride up stair steps;
/// a Godot sphere only climbs a step lower than half its radius, so taller steps act as walls.
/// When a walking NPC is blocked, the move is retried from up to <see cref="StepHeight"/> higher
/// and the body settles back onto the step.
/// </summary>
public static class NpcMotion
{
    /// <summary>Highest step an NPC walks up, in Blitz units.</summary>
    public const float StepHeight = 0.2f;

    /// <summary>MoveAndSlide plus step-up; returns true when it climbed a step.</summary>
    public static bool Slide(CharacterBody3D body, float stepHeight = StepHeight)
    {
        var v = body.Velocity;
        var horizontal = new Vector3(v.X, 0, v.Z);
        var start = body.GlobalTransform;
        body.MoveAndSlide();
        if (horizontal.LengthSquared() < 1e-8f || !body.IsOnWall()) return false;

        // blocked: did it get anywhere sideways?
        float dt = (float)body.GetPhysicsProcessDeltaTime();
        var moved = body.GlobalPosition - start.Origin; moved.Y = 0;
        if (moved.Length() > horizontal.Length() * dt * 0.5f) return false;

        float step = stepHeight * Units.BlitzToMeters;
        var up = start;
        if (body.TestMove(start, Vector3.Up * step)) return false;           // no headroom
        up.Origin += Vector3.Up * step;
        if (body.TestMove(up, horizontal * dt)) return false;                 // still a wall up there
        // climb: lift, move across, then drop back down onto the step
        var t = up; t.Origin += horizontal * dt;
        body.GlobalTransform = t;
        var down = body.MoveAndCollide(Vector3.Down * step);
        if (down == null) body.GlobalTransform = t; // nothing below within a step: stay lifted, gravity takes over
        return true;
    }
}
