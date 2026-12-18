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
        // a body shoving a wall it isn't getting past (Class-D crowds piled into 011_lockroom's wall, 2026-12-16
        // spikes.log: ~50 ms/s each) only retries the move every few ticks while it keeps pushing the same way
        if (body is not ScpcbD.Player.PlayerController)
        {
            var st0 = _state.GetOrCreateValue(body);
            var hv = new Vector3(body.Velocity.X, 0, body.Velocity.Z);
            if (st0.Skip > 0 && (body.Velocity.Y >= -0.001f || body.Velocity.Y > -2f && body.IsOnFloor()) && hv.LengthSquared() > 1e-8f && hv.Normalized().Dot(st0.PushDir) > 0.95f)
            { st0.Skip--; return false; }
            st0.Skip = 0;
            // standing on the floor with only gravity's nudge (no horizontal move): re-checked 1 tick in 8. SCP-173
            // standing against room2testroom2's mesh paid ~2 ms per gravity-only slide (2026-12-16 playtest)
            if (hv.LengthSquared() < 1e-8f && body.Velocity.Y > -2f && body.IsOnFloor() && ++st0.Idle % 8 != 0) return false;
            if (hv.LengthSquared() >= 1e-8f) st0.Idle = 0;
        }
        if (!Prof.Spikes) return SlideCore(body, stepHeight);
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        bool r = SlideCore(body, stepHeight);
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        Stats.TryGetValue(body, out var st);
        st.Ms += ms; st.Calls++; st.MaxMs = System.Math.Max(st.MaxMs, ms);
        int n = body.GetSlideCollisionCount();
        if (n >= st.MaxHits) { st.MaxHits = n; st.Hit = n > 0 ? body.GetSlideCollision(n - 1).GetCollider() as Node : null; }
        if (r) st.Steps++;
        Stats[body] = st;
        return r;
    }

    /// <summary>Per-body slide cost for the spike recorder (cleared by it once a second).</summary>
    public struct SlideStat { public double Ms, MaxMs; public int Calls, MaxHits, Steps; public Node? Hit; }
    public static readonly System.Collections.Generic.Dictionary<CharacterBody3D, SlideStat> Stats = new();

    sealed class MoveState { public int Blocked, Skip, Idle; public bool Lifted; public Vector3 PushDir; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CharacterBody3D, MoveState> _state = new();

    static bool SlideCore(CharacterBody3D body, float stepHeight)
    {
        bool npc = body is not ScpcbD.Player.PlayerController;
        var ms = npc ? _state.GetOrCreateValue(body) : null;
        var v = body.Velocity;
        var horizontal = new Vector3(v.X, 0, v.Z);
        var start = body.GlobalTransform;
        body.MoveAndSlide();
        if (ms != null)
        {
            if (body.IsOnFloor()) ms.Lifted = false;
            var got = body.GlobalPosition - start.Origin; got.Y = 0;
            float want = horizontal.Length() * (float)body.GetPhysicsProcessDeltaTime();
            if (body.IsOnWall() && want > 1e-4f && got.Length() < want * 0.1f)
            {
                var dir = horizontal.Normalized();
                if (dir.Dot(ms.PushDir) > 0.95f) ms.Blocked++; else ms.Blocked = 1;
                ms.PushDir = dir;
                if (ms.Blocked >= 8) ms.Skip = 5;   // then 1 try in 6 ticks while still pushing that way
            }
            else ms.Blocked = 0;
        }
        // never ride on top of another character (user report 2026-12-09: walking into an NPC let the
        // player climb its sphere and clip into the ceiling): a contact with a character from above is
        // pushed off sideways, and a character in the way is never treated as a step
        bool hitChar = false;
        for (int i = body.GetSlideCollisionCount() - 1; i >= 0; i--)
        {
            var c = body.GetSlideCollision(i);
            if (c.GetCollider() is not CharacterBody3D other) continue;
            hitChar = true;
            if (c.GetNormal().Y > 0.2f)
            {
                var off = body.GlobalPosition - other.GlobalPosition; off.Y = 0;
                if (off.LengthSquared() < 1e-6f) off = Vector3.Right;
                body.MoveAndCollide(off.Normalized() * 0.04f);
                if (body.GlobalPosition.Y > start.Origin.Y) body.GlobalPosition = new Vector3(body.GlobalPosition.X, start.Origin.Y, body.GlobalPosition.Z);
            }
        }
        if (hitChar) return false;
        if (horizontal.LengthSquared() < 1e-8f || !body.IsOnWall()) return false;

        // blocked: did it get anywhere sideways?
        float dt = (float)body.GetPhysicsProcessDeltaTime();
        var moved = body.GlobalPosition - start.Origin; moved.Y = 0;
        if (moved.Length() > horizontal.Length() * dt * 0.5f) return false;

        // lifted onto nothing last time and not landed since (no gravity far from the player): climbing again from
        // mid-air walked a D-class up a pocket-dimension wall a step per tick (2026-12-16 spikes.log, 33 steps/s)
        if (ms is { Lifted: true }) return false;
        float step = stepHeight * Units.BlitzToMeters;
        var up = start;
        if (body.TestMove(start, Vector3.Up * step)) return false;           // no headroom
        up.Origin += Vector3.Up * step;
        if (body.TestMove(up, horizontal * dt)) return false;                 // still a wall up there
        // climb: lift, move across, then drop back down onto the step
        var t = up; t.Origin += horizontal * dt;
        body.GlobalTransform = t;
        var down = body.MoveAndCollide(Vector3.Down * step);
        if (down == null) { body.GlobalTransform = t; if (ms != null) ms.Lifted = true; } // nothing below within a step: stay lifted, gravity takes over
        else if (ms != null) ms.Lifted = false;
        if (ms != null) ms.Blocked = 0;
        return true;
    }
}
