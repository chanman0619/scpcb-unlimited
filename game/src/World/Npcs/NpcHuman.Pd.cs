using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-106's pocket dimension for NPCs (user 2026-12-12: "when npc's fall into 106 pits they can navigate
/// inside the pocket dimension and escape but also take damage while inside like the player").
/// A sinkhole victim lands alive in the hub and walks out down one of the eight hallways. Past 1700 units
/// from the middle it gets the player's roll (EventSystem.PocketDimension): thrown through the hub, back
/// to the middle, out into the tunnel, or into the throne room / its lower trench, the pillar room or the
/// trick room. Each sub-area has the player's way out and the player's dangers (the moving pillars, the
/// drops); an NPC that can't find its way in time gets the outcome the place gives a lost player.
/// The dimension wears it down all the while: health drains (faster in the trench and on low ground),
/// it bleeds, and it limps below the knockout mark. The brain is off until it gets out.
/// </summary>
public partial class NpcHuman
{
    const float PdRS = 8f / 2048f;

    /// <summary>0 not in it; 1 hub, 2 throne room, 3 pillar room, 4 trick room / trench.</summary>
    public int PdState;
    /// <summary>Ticks in the current area; ticks in the dimension.</summary>
    public float PdTimer, PdTotal;
    /// <summary>Walking heading in the hub (degrees, the NPC's yaw convention).</summary>
    public float PdHeading;
    float _pdBest = 1e9f; int _pdStuck;

    static readonly bool PdLog = System.Array.IndexOf(CmdArgs.All, "--pdlog") >= 0 || System.Array.IndexOf(CmdArgs.All, "--poplog") >= 0;

    RoomInstance? PdRoom => Facility?.FindRoom("pocketdimension");
    public bool InPocketDimension => PdState > 0 && !IsDead;

    void PdPut(float bx, float by, float bz)
    {
        _pKept = false; GlobalPosition = Units.FromBlitz(bx, by, bz);
        Velocity = Vector3.Zero; DropSpeed = 0; _pdBest = 1e9f; _pdStuck = 0; PdTimer = 0;
    }

    /// <summary>Sunk through a sinkhole: into the hub, alive.</summary>
    public void EnterPocketDimension()
    {
        var pd = PdRoom;
        if (pd == null) { IsDead = true; Hide(); SetPhysicsProcess(false); return; } // no dimension in this map: as before
        _route.Clear(); _goal = Goal.Idle; Surrendered = false; CompelAt = null; KnockedOut = 0;
        DropGun(); // a rifle is lost in the corrosion
        Health -= 15; // the fall through the corroded floor
        PdState = 1; PdTotal = 0; _sink = -1;
        PdPut(pd.X + Rnd(-0.6f, 0.6f), 0.5f, pd.Z + Rnd(-0.6f, 0.6f));
        PdHeading = Rand(0, 7) * 45f + Rnd(-6, 6);
        Show(); Gravity = true;
        CollisionLayer = 8; CollisionMask = 1 | DoorNode.DoorLayer | 4;
        if (PdLog) GD.Print($"[pd] {Name} landed in the pocket dimension (health {Health:0})");
    }

    /// <summary>Out of the dimension into a room of the facility.</summary>
    void LeavePocketDimension(RoomInstance to, float bx, float bz, string how)
    {
        PdState = 0; PdTimer = 0;
        PdPut(bx, to.Y + 0.4f, bz);
        _route.Clear(); _goal = Goal.Idle; Fear = 100;
        Sfx.Play3D(this, "SFX\\Room\\PocketDimension\\Exit.ogg", 10);
        if (PdLog) GD.Print($"[pd] {Name} escaped via {how} into {to.Template.Name} after {PdTotal / 70f:0}s (health {Health:0})");
        PdTotal = 0;
    }

    void PdDie(string why)
    {
        if (PdLog) GD.Print($"[pd] {Name} died in the pocket dimension: {why} after {PdTotal / 70f:0}s");
        PdState = 0;
        Health = 0; Die();
    }

    /// <summary>One tick inside. Returns the walking speed (like CompelTick).</summary>
    float PdTick(float prev)
    {
        var pd = PdRoom;
        if (pd == null) { PdState = 0; return 0; }
        PdTimer++; PdTotal++;
        var me = B;

        // the dimension wears it down (the player: Injuries += 0.00005 a tick, more in the trench)
        float drain = 0.3f / 70f;
        if (PdState == 4 || me.Y < -180 * PdRS) drain *= 2.5f;
        Health -= drain;
        if (Rng.Next(70 * 6) == 0)
            Decals.SpawnOnFloor(this, Rng.Next(15, 17), GlobalPosition + new Vector3(Rnd(-0.3f, 0.3f), 0, Rnd(-0.3f, 0.3f)), 0.06f + (float)Rng.NextDouble() * 0.08f);
        if (Health <= 0) { PdDie("worn down"); return 0; }

        var o8 = pd.Objects[8];
        switch (PdState)
        {
            case 1: // the hub: out along a hallway, then the roll
                {
                    float dist = new Vector2(me.X - pd.X, me.Z - pd.Z).Length();
                    if (dist > 1700 * PdRS) { PdRoll(pd, me, dist); return 0; }
                    // walked into a wall (hallway ends at an angle): turn a little, keep going
                    if (PdTimer > 70 && PdProgress(dist, more: true)) PdHeading += Rnd(-60, 60);
                    return PdWalk(PdHeading, prev);
                }
            case 2: // the throne room: the pillars sweep it; the way out is the pit 1024 units east, below the floor
                {
                    foreach (var pb in PdPillars(o8))
                    {
                        if (new Vector2(pb.X - me.X, pb.Y - me.Z).Length() < 100 * PdRS)
                        {
                            Sfx.Play3D(this, "SFX\\Room\\PocketDimension\\Impact.ogg", 14);
                            PdDie("crushed by a pillar"); return 0;
                        }
                    }
                    if (me.Y < -180 * PdRS && new Vector2(me.X - (o8.X + 1024 * PdRS), me.Z - o8.Z).Length() < 130 * PdRS
                        && Facility.FindRoom("room2shaft") is { } shaft && shaft.Objects.TryGetValue(0, out var ex))
                    { LeavePocketDimension(shaft, ex.X, ex.Z, "the throne room's pit"); return 0; }
                    if (me.Y < -1600 * PdRS) { PdFall(pd, me, o8); return 0; }
                    // lost: a third find the pit, a third reach the far edge (room106's exit), the rest fall
                    if (PdTimer > 70 * 45) { PdLost(pd, o8, me); return 0; }
                    float target = Mathf.RadToDeg(Mathf.Atan2(-((o8.X + 1024 * PdRS) - me.X), o8.Z - me.Z)); // Blitz z runs against Godot's
                    if (PdProgress(new Vector2(me.X - (o8.X + 1024 * PdRS), me.Z - o8.Z).Length(), more: false)) PdHeading = target + Rnd(-90, 90);
                    else if (_pdStuck == 0) PdHeading = target;
                    return PdWalk(PdHeading, prev);
                }
            case 3: // the pillar room: SCP-106 hops closer from the pillar tops; the hole at Objects[16] drops back to the hub
                {
                    var o16 = pd.Objects[16];
                    if (me.Y < -1600 * PdRS)
                    {
                        if (new Vector2(o16.X - me.X, o16.Z - me.Z).Length() < 144 * PdRS) { PdBackToHub(pd, "through the pillar room's hole"); return 0; }
                        PdDie("fell off the pillar room"); return 0;
                    }
                    if (PdTimer > 70 * 35)
                    {
                        if (Rng.Next(100) < 45) PdBackToHub(pd, "through the pillar room's hole");
                        else { Sfx.Play3D(this, "SFX\\SCP\\106\\Laugh.ogg", 14); PdDie("taken by SCP-106 in the pillar room"); }
                        return 0;
                    }
                    float target = Mathf.RadToDeg(Mathf.Atan2(-(o16.X - me.X), (o16.Z - me.Z)));
                    if (PdProgress(new Vector2(o16.X - me.X, o16.Z - me.Z).Length(), more: false)) PdHeading = target + Rnd(-90, 90);
                    else if (_pdStuck == 0) PdHeading = target;
                    return PdWalk(PdHeading, prev);
                }
            case 4: // the trick room / trench high above the throne room: the long fall or the way down
                {
                    if (PdTimer > 70 * 30)
                    {
                        int roll = Rng.Next(100);
                        if (roll < 35) { PdState = 2; PdPut(o8.X, 0.5f, o8.Z); if (PdLog) GD.Print($"[pd] {Name} found the way down to the throne room"); }
                        else if (roll < 50) PdBackToHub(pd, "the trench's end");
                        else { Sfx.Play3D(this, "SFX\\Horror\\Horror8.ogg", 14); PdDie("fell from the trench"); }
                        return 0;
                    }
                    if (PdProgress(PdTimer, more: true)) PdHeading += Rnd(-90, 90);
                    return PdWalk(PdHeading, prev);
                }
        }
        return 0;
    }

    /// <summary>
    /// The two pillars sweeping the throne room, as Blitz (x, z). They are only moved by the player's event
    /// while the player is in there (EventSystem.PocketDimension); otherwise they stand parked on the room's
    /// middle, where NPCs arrive, so the NPC side runs the same paths on the game clock instead.
    /// </summary>
    System.Collections.Generic.IEnumerable<Vector2> PdPillars(System.Numerics.Vector3 o8)
    {
        var parked = Units.FromBlitz(o8.X, o8.Y, o8.Z);
        var real = new[] { Facility!.PdPillar9, Facility.PdPillar10 };
        bool moving = real[0] != null && real[0]!.GlobalPosition.DistanceTo(parked) > 0.5f;
        if (moving)
        {
            foreach (var p in real) if (p != null) yield return new Vector2(p.GlobalPosition.X / K, -p.GlobalPosition.Z / K);
            yield break;
        }
        float t = Time.GetTicksMsec() * 70f / 1000f; // the event's State counts ticks
        float c = Mathf.Cos(Mathf.DegToRad(t * 0.8f)) * 5, sn = Mathf.Sin(Mathf.DegToRad(t * 1.6f)) * 4;
        yield return new Vector2(o8.X + 3384 * PdRS + c, o8.Z + sn);
        yield return new Vector2(o8.X + sn, o8.Z + 3384 * PdRS + c);
    }

    /// <summary>The hub's edge: the player's roll (EventSystem.PocketDimension, State2 0).</summary>
    void PdRoll(RoomInstance pd, Vector3 me, float dist)
    {
        var o8 = pd.Objects[8];
        int roll = Rand(1, 25);
        switch (roll)
        {
            case <= 4:
                {
                    // through the middle to the far side, still walking the same way
                    var dir = new Vector3(pd.X - me.X, 0, pd.Z - me.Z).Normalized();
                    var np = me + dir * dist * 1.9f;
                    PdPut(np.X, me.Y, np.Z);
                    if (PdLog) GD.Print($"[pd] {Name} thrown through the hub");
                    break;
                }
            case <= 10: PdState = 2; PdPut(o8.X, 0.5f, o8.Z); if (PdLog) GD.Print($"[pd] {Name} -> throne room"); break;
            case <= 12: PdBackToHub(pd, "the hub's edge"); break;
            case <= 15: PdState = 2; PdPut(o8.X - 400 * PdRS, -304 * PdRS + 0.3f, o8.Z); if (PdLog) GD.Print($"[pd] {Name} -> throne room trench"); break;
            case <= 19:
                if (Facility!.FindRoom("tunnel") is { } tun) LeavePocketDimension(tun, tun.X, tun.Z, "a hallway's end");
                else PdBackToHub(pd, "the hub's edge");
                break;
            case <= 22: { var o12 = pd.Objects[12]; PdState = 3; PdPut(o12.X, 0.6f, o12.Z); if (PdLog) GD.Print($"[pd] {Name} -> pillar room"); break; }
            default: PdState = 4; PdPut(o8.X, 2288 * PdRS, o8.Z); if (PdLog) GD.Print($"[pd] {Name} -> trick room"); break;
        }
    }

    void PdBackToHub(RoomInstance pd, string how)
    {
        PdState = 1;
        PdPut(pd.X + Rnd(-0.5f, 0.5f), 0.5f, pd.Z + Rnd(-0.5f, 0.5f));
        PdHeading = Rand(0, 7) * 45f + Rnd(-6, 6);
        if (PdLog) GD.Print($"[pd] {Name} back in the hub ({how})");
    }

    /// <summary>A drop below the throne room: far out it lands at room106's exit, else it's the end.</summary>
    void PdFall(RoomInstance pd, Vector3 me, System.Numerics.Vector3 o8)
    {
        if (me.DistanceTo(new Vector3(o8.X, o8.Y, o8.Z)) > 4750 * PdRS && Facility!.FindRoom("room106") is { } r106 && r106.Objects.TryGetValue(10, out var ex))
            LeavePocketDimension(r106, ex.X, ex.Z, "the throne room's far edge");
        else { Sfx.Play3D(this, "SFX\\Horror\\Horror8.ogg", 14); PdDie("fell below the throne room"); }
    }

    void PdLost(RoomInstance pd, System.Numerics.Vector3 o8, Vector3 me)
    {
        int roll = Rng.Next(3);
        if (roll == 0 && Facility!.FindRoom("room2shaft") is { } shaft && shaft.Objects.TryGetValue(0, out var ex))
            LeavePocketDimension(shaft, ex.X, ex.Z, "the throne room's pit");
        else if (roll == 1 && Facility!.FindRoom("room106") is { } r106 && r106.Objects.TryGetValue(10, out var ex2))
            LeavePocketDimension(r106, ex2.X, ex2.Z, "the throne room's far edge");
        else { Sfx.Play3D(this, "SFX\\Room\\PocketDimension\\Impact.ogg", 14); PdDie("crushed in the throne room"); }
    }

    bool PdFloorAhead()
    {
        float ya = Mathf.DegToRad(_yaw + 90);
        var ahead = GlobalPosition + new Vector3(Mathf.Cos(ya), 0, -Mathf.Sin(ya)) * 0.7f;
        var q = Ray.Q(ahead + Vector3.Up * 0.3f, ahead + Vector3.Down * 1.6f, 1);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count > 0;
    }

    /// <summary>True when the NPC has made no progress for 2 s (distance not shrinking, or for
    /// <paramref name="more"/> not growing / not moving at all).</summary>
    bool PdProgress(float metric, bool more)
    {
        bool moved = Velocity.LengthSquared() > 0.04f && GetRealVelocity().LengthSquared() > 0.04f;
        bool better = more ? moved : metric < _pdBest - 0.02f;
        if (better) { if (!more) _pdBest = metric; _pdStuck = 0; return false; }
        if (++_pdStuck < 140) return false;
        _pdStuck = 0; _pdBest = 1e9f;
        return true;
    }

    float PdWalk(float heading, float prev)
    {
        _yaw = CurveAngle(heading, _yaw, 6);
        // the pillar room and the trench are drops all round: feel for floor a step ahead (the player
        // sees the edge; an NPC that walked on blindly fell off within seconds) and turn away from a drop
        if (PdState is 3 or 4 && !PdFloorAhead())
        {
            PdHeading = _yaw + (Rng.Next(2) == 0 ? 1 : -1) * Rnd(60, 150);
            CurrSpeed = 0;
            Animate(Type == Kind.Guard ? 77 : 210, Type == Kind.Guard ? 201 : 235, 0.1f);
            return 0;
        }
        // limping once badly hurt (below the knockout mark)
        float speed = Health < KnockoutAt ? 0.006f : 0.011f;
        CurrSpeed = Units.CurveValue(speed, CurrSpeed, 10);
        if (Type == Kind.Guard) Animate(1, 38, CurrSpeed * 40); else Animate(236, 260, CurrSpeed * 18);
        if (Type != Kind.Guard && ((prev < 244 && Frame >= 244) || (prev < 256 && Frame >= 256))) Step(0, 0.3f, 0.5f);
        return CurrSpeed;
    }
}
