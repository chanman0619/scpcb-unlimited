using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The annex SCPs out in the facility (user request 2026-12-09: map-wide behaviour with NPC
/// interactions): what NPCs perceive of them, how they get hurt by them, and guards shooting at the
/// ones a bullet can stop.
/// </summary>
public partial class NpcHuman
{
    /// <summary>A thing from an annex module loose among people: NPCs see it (fear, flee if hostile);
    /// a guard with a gun shoots at it if it has a Target to hit.</summary>
    public sealed class AnnexThreat
    {
        public Node3D Node = null!;
        public bool Hostile = true;
        /// <summary>Shown on the S-NAV Ultimate although nobody runs from it (SCP-111).</summary>
        public bool Nav;
        /// <summary>What the S-NAV Ultimate writes by its dot ("018", "019-2").</summary>
        public string Label = "";
        public ScpcbD.World.IShootable? Target;
        /// <summary>False while it shouldn't count (caged, hidden, dead).</summary>
        public System.Func<bool>? Active;
        public bool IsActive => GodotObject.IsInstanceValid(Node) && Node.IsInsideTree() && !(Label.Length >= 3 && ScpcbD.Annex.Scp158.Holds(Label[..3])) && (Active?.Invoke() ?? true);
    }
    public static readonly List<AnnexThreat> AnnexThreats = new();

    public static AnnexThreat AddThreat(Node3D node, bool hostile, ScpcbD.World.IShootable? target = null, System.Func<bool>? active = null)
    {
        var t = new AnnexThreat { Node = node, Hostile = hostile, Target = target, Active = active };
        AnnexThreats.Add(t);
        return t;
    }

    static AnnexThreat? ThreatFor(Node3D n)
    {
        foreach (var t in AnnexThreats) if (t.Node == n) return t;
        return null;
    }

    /// <summary>Whether this NPC runs from n: the facility's killers always; an annex threat if it's
    /// hostile, unless a guard has a gun and it's something a bullet stops (they stand and shoot).</summary>
    bool RunsFrom(Node3D n)
    {
        if (n is Npc966 && HasGun && HasNightVision) return false;   // it can see it, and shoot it (Shoot966)
        if (HostileScp(n)) return true;
        var t = ThreatFor(n);
        if (t == null || !t.Hostile) return false;
        return !WouldShoot(t);
    }

    /// <summary>Hurt by an annex SCP (bites, a ball, pipe contents, disease): health off, fear up,
    /// some blood, dead at zero.</summary>
    /// <summary>Wounds don't stop it (SCP-022-1): damage is shrugged off and Die() does nothing; clear
    /// the flag first to destroy it (fire).</summary>
    public bool Undying;

    public void Hurt(float dmg, bool bleed = true)
    {
        if (IsDead || Undying || ScpProof) return;   // Hurt is annex SCP harm
        if (DamageHook?.Invoke(dmg, null, false) == true) return;
        Health -= dmg;
        Fear = Mathf.Min(100, Fear + 30);
        if (bleed && System.Random.Shared.Next(3) == 0)
            ScpcbD.World.Decals.SpawnOnFloor(this, System.Random.Shared.Next(15, 17), GlobalPosition + new Vector3(Rnd(-0.3f, 0.3f), 0, Rnd(-0.3f, 0.3f)), 0.08f + (float)System.Random.Shared.NextDouble() * 0.1f);
        if (Health <= 0) Die(dmg < 1.5f);   // (worn away a little at a time: no scream)
    }

    /// <summary>Gone without trace (<see cref="Vanish"/>).</summary>
    public bool Vanished;

    /// <summary>Taken without trace (SCP-017): no body, nothing left to find.</summary>
    public void Vanish()
    {
        if (Vanished) return;
        Vanished = true;
        if (IsDead)
        {
            // a body (SCP-063's brush, SCP-065's zone, SCP-069 taking its place): gone, pack and all
            Hide(); CollisionLayer = 0; CollisionMask = 0; SetPhysicsProcess(false); GlobalPosition += Vector3.Down * 40;
            return;
        }
        DropGun();
        Health = 0; IsDead = true; KnockedOut = 0; CurrSpeed = 0; _route.Clear(); _goal = Goal.Idle;
        Hide();
        CollisionLayer = 0; CollisionMask = 0;
        SetPhysicsProcess(false);
        GlobalPosition += Vector3.Down * 40;
    }

    /// <summary>Something else gets up in their place (SCP-049's cure, SCP-088's touch, SCP-008): what they carried is left on the
    /// floor and they are gone for good. Only hidden and switched off, they came back with a reload: alive, armed, walking about
    /// unseen, and counted as one of the living (user 2026-12-28).</summary>
    public void Turned() { if (Vanished) return; DropGun(); Spill(Pack.Where(i => IsInstanceValid(i)).ToList()); Pack.Clear(); Vanish(); }

    /// <summary>A guard turning a gun on another NPC (Code Sigma: the infected); unarmed, a fight.</summary>
    public void ShootAt(NpcHuman foe)
    {
        if (Down || foe == this) return;
        _targetNpc = foe; _targetPlayer = false; _leader = null;
        SetGoal(HasGun ? Goal.Shoot : Goal.Fight);
    }

    /// <summary>SCP-190's rod: how long their arms are still tied (seconds). A red band round the body, which goes with it.</summary>
    /// <summary>SCP-192: the arm's in two pieces, and there's no holding a gun with it.</summary>
    public bool ArmBroken;
    /// <summary>SCP-196: guards fire wide of him on purpose.</summary>
    public bool MissHim;
    public float Tied190; public Node3D? Band190(Material m) => _obj == null ? null : LeaderMarks.AttachShell(_obj, GlobalBasis * Vector3.Forward, LeaderMarks.Style.Sash, m);

    /// <summary>SCP-189: how far the hair that isn't theirs has grown (0: none), and how long what was rubbed in still has to work. Saved with them.</summary>
    public float Hair189, Treated189; public Node3D? HairOn;
    public void GrowHair(int seed) { if (_obj != null) HairOn = ScpcbD.Annex.AnnexHair.On(_obj, GlobalBasis * Vector3.Forward, seed, Hair189); }

    /// <summary>Something put on their head, its origin at the eyes (SCP-187).</summary>
    public Node3D? WearOnHead(System.Func<float, Node3D> build) => _obj == null ? null : LeaderMarks.AttachAtEyes(_obj, GlobalBasis * Vector3.Forward, build);

    /// <summary>SCP-180 on their head (a leader's helmet comes off for it).</summary>
    public Node3D? WearHat(System.Func<Node3D, Vector3, Node3D?> put) { if (_obj == null) return null; var h = put(_obj, GlobalBasis * Vector3.Forward); _hat = h; if (Type == Kind.Guard && _marks is { Visible: true }) _marks.Bare(); return h; }
    Node3D? _hat; bool Hatted => _hat != null && GodotObject.IsInstanceValid(_hat) && !_hat.IsQueuedForDeletion();

    /// <summary>Whatever fight they were in, they stop (SCP-114 in another body; SCP-088's stare). True if they were in one.</summary>
    public bool StandDown() { if (_goal is not (Goal.Fight or Goal.Shoot)) return false; _targetNpc = null; _targetPlayer = false; Berserk = false; SetGoal(Goal.Idle); return true; }

    float _annexShotCd;

    /// <summary>An armed guard who sees a shootable annex threat close by fires at it (from Perceive,
    /// every 10 ticks). True if it fired.</summary>
    bool ShootAnnexThreat(Vector3 eye)
    {
        if (Shoot966(eye)) return true;   // anyone armed with night vision (NpcHuman.Gear.cs)
        if (Down || AnnexThreats.Count == 0) return false;
        if ((_annexShotCd -= 10) > 0) return false;
        var gun = Gun;
        if (gun == null || gun.Data.State <= 0) return false;
        AnnexThreat? best = null; float bd = 14;
        foreach (var t in AnnexThreats)
        {
            if (t.Target == null || !t.IsActive || !WouldShoot(t)) continue;
            float d = P.DistanceTo(t.Node.GlobalPosition);
            if (d < bd && LineOfSight(eye, t.Node.GlobalPosition + Vector3.Up * 0.3f)) { bd = d; best = t; }
        }
        if (best == null) return false;
        TurnTo(best.Node.GlobalPosition, 2);
        _annexShotCd = 25;
        gun.Data.State--;
        Sfx.Play3D(this, System.Random.Shared.Next(2) == 0 ? "SFX\\General\\Gunshot.ogg" : "SFX\\General\\Gunshot2.ogg", 35);
        Noise(P, 30);
        // small, fast things: hard to hit, easier up close
        if (System.Random.Shared.NextDouble() < Mathf.Clamp(0.75f - bd / 20f, 0.15f, 0.7f)) best.Target!.Shot(ScpcbD.World.Guns.RoundDamage());
        if (PopLog) GD.Print($"[SHOOTSCP] {Name} fires at {best.Node.Name} {bd:0.0} m");
        return true;
    }
}
