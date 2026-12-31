using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-035 loose in the facility (user design 2026-12-12). Once out of its chamber the host walks the facility on the
/// same brain as everyone else (routes, doors, the way out), with these rules on top:
/// <list type="bullet">
/// <item>The body rots: each host lasts 15-20 minutes, greying and blotching as it goes, losing strength. When it gives
/// out it drops dead and the mask falls to the floor (<see cref="Scp035Mask"/>), calling whoever sees it to put it on.</item>
/// <item>Twice a person's health (200), never knocked out, never runs or gives up.</item>
/// <item>Guards and scientists it kills on sight (finishing them where they fall).</item>
/// <item>Class-D, alone or in groups, it talks round: they follow it, the first of them (or the leader of a group it
/// takes over) becoming its second - marked, and never harmed.</item>
/// <item>Late in a host (the last three minutes) it may kill one of its own followers, never the second.</item>
/// <item>In the last minute it tries to talk a follower into taking the mask off its face and putting it on: an
/// intimidation check (more followers, a frightened listener, a gun in its hand make it likelier; a bold one, or its
/// second, resists). Yes: that one becomes the new host and the old body drops. No: they back off and run, and it
/// asks the next. Nobody left to ask, and the host simply runs out.</item>
/// <item>The player it leaves alone while it has Class-D with it, and for its first ten minutes out; then, alone, it goes for the player - bare-handed, or with
/// whatever weapon it has picked up.</item>
/// </list>
/// </summary>
public partial class NpcHuman
{
    /// <summary>This body is SCP-035's current host.</summary>
    public bool Is035;
    public float MaxHealth = 100;
    /// <summary>Carrying a disease (SCP-047's strains, SCP-008): SCP-049 smells the Pestilence on them and goes for them first.</summary>
    public bool Sick;
    public float _hostLeft, _hostLen;     // seconds (public: saved with the NPC, or a reloaded host was spent at once; 2026-12-25)
    /// <summary>Seconds after it gets free before it first goes for a player it is alone with (user 2026-12-25: it did at once).
    /// They run on from host to host; hurting it still brings it down on them right away.</summary>
    const float PlayerWait = 600;
    public float _playerWait;
    static float _waitLeft = PlayerWait;   // for the next host, while the mask lies about
    float _grudge;                 // seconds left fighting the player back after being hurt by them
    public bool _035Fed;                  // has killed one of its own this host
    NpcHuman? _handTo;             // the follower it is asking to take the mask
    readonly HashSet<NpcHuman> _refused = new();
    NpcHuman? _forceOn;            // nobody would take it: the follower it is going to hold down and mask
    float _shunT;                  // seconds left keeping away from every group after seeing 035 force the mask on someone

    /// <summary>Keeps this NPC out of any group for a while (it runs alone), then lets it join again.</summary>
    public void Shun(float seconds) { NoGroup = true; _shunT = System.Math.Max(_shunT, seconds); }
    StandardMaterial3D? _rot;
    static bool Log035 => System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--035log") >= 0 || GroupLog;
    /// <summary>--035life=SECONDS: test hosts last this long instead of 15-20 minutes.</summary>
    static readonly float TestLife = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--035life=")) is { } v ? float.Parse(v[10..], System.Globalization.CultureInfo.InvariantCulture) : 0;

    public static NpcHuman? Scp035 => All.FirstOrDefault(h => IsInstanceValid(h) && h.Is035 && !h.IsDead);

    /// <summary>This person becomes SCP-035's host: the mask on their face (CB's 035 body), a fresh 15-20 minutes.</summary>
    /// <param name="freed">Straight out of its chamber: the wait before the player starts here.</param>
    public void Become035(bool freed = false)
    {
        _playerWait = _waitLeft = freed ? PlayerWait : _waitLeft;
        if (Group is { } og && og.Role != HumanRole.ClassD) Leave(this, og);   // a guard or scientist drawn to the mask
        if (!Autonomous) MakeAutonomous(HumanRole.ClassD, GlobalPosition, 2);
        Role = HumanRole.ClassD;
        KeyLevel = System.Math.Max(KeyLevel, 2);
        Is035 = true; WearsScp = true;
        Surrendered = Detained = Berserk = false; CompelAt = null; KnockedOut = 0;
        Fear = 0; Aggression = 1; State = 0;
        DisplayName = "SCP-035";
        MaxHealth = Health = 200;
        _hostLen = _hostLeft = TestLife > 0 ? TestLife : 60 * Rnd(15, 20);
        _035Fed = false; _handTo = null; _forceOn = null; _refused.Clear();
        if (Type != Kind.ClassD) Type = Kind.ClassD;
        if (!_model.Contains("035")) SwapModel(@"GFX\NPCs\035.b3d");
        _rot = null; Rot();
        _targetNpc = null; _targetPlayer = false; SetGoal(Goal.Idle);
        if (Group is { } g) { PickLeader(g); UpdateMarks(g); }
        if (Log035) GD.Print($"[035] {Name} is the host now ({_hostLen / 60:0.0} min) at {P:0}");
    }

    /// <summary>The rot: a blotchy grey-brown overlay that thickens as the host runs down.</summary>
    void Rot()
    {
        float k = _hostLen > 0 ? Mathf.Clamp(1 - _hostLeft / _hostLen, 0, 1) : 0;
        if (_rot == null)
        {
            var noise = new FastNoiseLite { Seed = (int)GetInstanceId(), Frequency = 0.05f, FractalOctaves = 3 };
            _rot = new StandardMaterial3D
            {
                AlbedoTexture = new NoiseTexture2D { Noise = noise, Width = 128, Height = 128, Seamless = true,
                    ColorRamp = new Gradient { Colors = new[] { new Color(0.25f, 0.22f, 0.16f, 0f), new Color(0.3f, 0.27f, 0.2f, 0.2f), new Color(0.2f, 0.17f, 0.12f, 1f) }, Offsets = new[] { 0f, 0.45f, 0.75f } } },
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1f,
            };
            foreach (var mi in FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverlay = _rot;
        }
        _rot.AlbedoColor = new Color(1, 1, 1, 0.15f + k * 0.85f);
    }

    /// <summary>SCP-035's own decisions, ahead of the ordinary ones; true when it has settled what to do.</summary>
    bool Decide035()
    {
        float dt = 10 * (float)GetPhysicsProcessDeltaTime();
        if (_hostLen <= 0) { _hostLen = _hostLeft = 60 * Rnd(15, 20); _playerWait = _waitLeft; }   // an older save: its time wasn't kept
        _hostLeft -= dt;
        Fear = 0; Surrendered = false; KnockedOut = 0;
        // the body wears out: strength going with it
        float life = Mathf.Clamp(_hostLeft / _hostLen, 0, 1);
        MaxHealth = 200 * (0.45f + 0.55f * life);
        Health = Mathf.Min(Health, MaxHealth);
        Rot();
        _playerWait = _waitLeft = Mathf.Max(0, _playerWait - dt);
        if (_hostLeft <= 0) { HostSpent(); return true; }

        if (Log035 && (int)(_hostLeft / 5) != (int)((_hostLeft + dt) / 5))
            GD.Print($"[035] {_hostLeft:0}s left hp {Health:0}/{MaxHealth:0} goal {_goal} target {(_targetPlayer ? "player" : _targetNpc?.Name ?? "-")} {(_targetNpc != null ? P.DistanceTo(_targetNpc.P).ToString("0.0") + "m" + (_targetNpc.Down ? " down" : "") : "")} group {Group?.Members.Count ?? 0}");
        var g = Group;
        var ds = g?.Members.Where(m => m != this && IsInstanceValid(m) && !m.IsDead && m.Role == HumanRole.ClassD).ToList() ?? new List<NpcHuman>();
        if (g != null && (g.Second == null || !IsInstanceValid(g.Second) || g.Second.IsDead || !ds.Contains(g.Second))) { g.Second = ds.FirstOrDefault(); UpdateMarks(g); }

        // finishing someone it has put on the floor
        if (_goal == Goal.Fight && _targetNpc is { } foe && IsInstanceValid(foe) && foe.Down && !foe.IsDead)
        {
            if (P.DistanceTo(foe.P) < 1.5f)
            {
                foe.Die();
                Sfx.Play3D(this, "SFX\\Character\\D9341\\Damage" + (1 + System.Random.Shared.Next(9)) + ".ogg", 8);
                if (Log035) GD.Print($"[035] kills {foe.Name} ({foe.Role})");
                _targetNpc = null; SetGoal(Goal.Idle);
            }
            else if (_route.Count == 0) _route.Add(foe.P);
            return true;
        }
        // the last minute: hand the mask on
        if (_hostLeft < 60 && ds.Count > 0 && HandOff(ds, dt)) return true;
        // the last three minutes: it may turn on one of its own (never its second)
        if (_hostLeft < 180 && !_035Fed && ds.Count >= 2 && _goal is not (Goal.Fight or Goal.Shoot) && System.Random.Shared.NextDouble() < 0.03)
        {
            var prey = ds.Where(m => m != g!.Second && !m.Down).OrderBy(_ => System.Random.Shared.Next()).FirstOrDefault();
            if (prey != null)
            {
                _035Fed = true;
                Leave(prey, g!);
                prey.NoGroup = true;
                _targetNpc = prey; _targetPlayer = false; SetGoal(HasGun ? Goal.Shoot : Goal.Fight); _groupFight = true;
                Shout($"SCP-035: \"I'm sorry, {prey.DisplayName}. This body needs... more time.\"", 70 * 5);
                if (Log035) GD.Print($"[035] turns on its follower {prey.Name}");
                return true;
            }
        }
        // guards and scientists: on sight
        if (_goal is not (Goal.Fight or Goal.Shoot) || _targetPlayer)
        {
            var prey = _seen.Where(h => IsInstanceValid(h) && !h.IsDead && (h.Seen == HumanRole.Guard || h.Seen == HumanRole.Scientist) && P.DistanceTo(h.P) < 14)
                            .OrderBy(h => P.DistanceTo(h.P)).FirstOrDefault();
            if (prey != null)
            {
                _targetNpc = prey; _targetPlayer = false; SetGoal(HasGun ? Goal.Shoot : Goal.Fight); _groupFight = true;
                if (Log035) GD.Print($"[035] goes for {prey.Name} ({prey.Role})");
                return true;
            }
        }
        // Class-D: talk them round
        foreach (var h in _seen)
            if (IsInstanceValid(h) && h.Role == HumanRole.ClassD && h.Seen == HumanRole.ClassD && !h.Is035 && !h.Down && !h.NoGroup && h.Autonomous && (g == null || h.Group != g) && P.DistanceTo(h.P) < 9)
            { Recruit(h); break; }
        // the player: left alone while it has followers, and for ten minutes after it got out; then, alone with them, it attacks
        bool alone = !(Group?.Members.Any(m => m != this && IsInstanceValid(m) && !m.IsDead && m.Role == HumanRole.ClassD) ?? false);
        if (_grudge > 0) _grudge -= dt;
        if (alone && _playerWait <= 0 || _grudge > 0)
        {
            if (!(_targetPlayer && _goal is Goal.Fight or Goal.Shoot) && (_grudge > 0 || !PlayerDisguised) && Player.KillTimer >= 0 && P.DistanceTo(PlayerPos) < 10 && LineOfSight(P + Vector3.Up * 0.6f, Player.Camera.GlobalPosition))
            {
                AttackPlayer();
                if (HasGun) SetGoal(Goal.Shoot);
                Shout(_grudge > 0 && !alone ? "SCP-035: \"That was a mistake.\"" : "SCP-035: \"No one else left to talk to. Just you.\"", 70 * 4);
                if (Log035) GD.Print("[035] alone with the player: attacks");
                return true;
            }
        }
        else if (_targetPlayer) { _targetPlayer = false; if (_goal is Goal.Fight or Goal.Shoot) SetGoal(Goal.Idle); }
        // in a fight: it sees it through (no fear, no running)
        return _goal is Goal.Fight or Goal.Shoot;
    }

    static readonly string[] Pitches =
    {
        "You don't have to die in here. Walk with me.",
        "They'll gas you in your cells the moment this is over. I know the way out.",
        "Stay close. Nobody touches you while you're with me.",
        "Freedom, friend. All you have to do is follow.",
    };

    /// <summary>A Class-D (and the group it is in) is talked into following SCP-035.</summary>
    void Recruit(NpcHuman h)
    {
        var g = Group;
        if (g == null) { g = new NpcGroup { Role = HumanRole.ClassD }; Groups.Add(g); Join(this, g); g.Leader = this; }
        if (g.Members.Count >= NpcGroup.MergeMax) return;
        var coming = new List<NpcHuman>();
        NpcHuman? theirLead = null;
        if (h.Group is { } hg && hg != g)
        {
            theirLead = hg.Leader;
            hg.Rival = null;
            foreach (var m in hg.Members.ToList()) { Leave(m, hg); if (m.Role == HumanRole.ClassD && m.CanStay) coming.Add(m); }
            Groups.Remove(hg);
        }
        else coming.Add(h);
        foreach (var m in coming)
        {
            if (g.Members.Count >= NpcGroup.MergeMax) break;
            m._targetPlayer = false;
            if (m._goal is Goal.Fight or Goal.Shoot && m._targetNpc is { } t && (t == this || t.Group == g)) { m._targetNpc = null; m.SetGoal(Goal.Idle); }
            Join(m, g);
        }
        g.Second ??= theirLead is { } tl && coming.Contains(tl) ? tl : coming.FirstOrDefault();
        PickLeader(g); UpdateMarks(g);
        Shout($"SCP-035: \"{Pitches[System.Random.Shared.Next(Pitches.Length)]}\"", 70 * 5);
        if (Log035) GD.Print($"[035] talks {coming.Count} Class-D round ({string.Join(",", coming.Select(c => c.Name))}); group {g.Members.Count}, second {g.Second?.Name}");
    }

    /// <summary>The mask leaves this host's face for SCP-076-2's (user 2026-12-22): the host drops where it stands, rotted,
    /// with no mask to fall, and the Class-D who followed it run.</summary>
    public void GiveUpMask(Vector3 from)
    {
        var g = Group;
        var scared = g?.Members.Where(m => m != this && IsInstanceValid(m) && !m.IsDead).ToList() ?? new List<NpcHuman>();
        if (g != null) foreach (var m in g.Members.ToList()) if (IsInstanceValid(m)) Leave(m, g);
        foreach (var m in scared) { m.Shun(ShunSeconds); m._threat = from; m._hasThreat = true; m.Fear = 95; m._targetNpc = null; m._targetPlayer = false; m.SetGoal(Goal.Flee, 70 * 20); }
        Is035 = false; WearsScp = false;
        Die(true);
        ChangeTexture(7);
    }

    float _askT;
    /// <summary>The end of a host: walk up to a follower and talk them into taking the mask. True while busy with it.</summary>
    bool HandOff(List<NpcHuman> ds, float dt)
    {
        // user 2026-12-12: when intimidation fails it forces the mask on another Class-D of the group
        if (_forceOn != null && (!IsInstanceValid(_forceOn) || _forceOn.IsDead || _forceOn.Is035)) _forceOn = null;
        if (_forceOn is { } fv)
        {
            if (P.DistanceTo(fv.P) > 1.3f) { GoVia(fv.P); return true; }
            ForceMask(fv);
            return true;
        }
        if (_handTo != null && (!IsInstanceValid(_handTo) || _handTo.IsDead || _handTo.Down || _handTo.Group != Group)) _handTo = null;
        _handTo ??= ds.Where(m => !_refused.Contains(m) && !m.Down).OrderBy(m => m == Group?.Second ? 1 : 0).ThenBy(m => P.DistanceTo(m.P)).FirstOrDefault();
        if (_handTo == null) return false;   // nobody left to ask: the body just runs out
        var t = _handTo;
        if (P.DistanceTo(t.P) > 1.6f) { GoVia(t.P); _askT = 0; return true; }
        _route.Clear(); SetGoal(Goal.Idle, 70);
        _yaw = CurveAngle(Mathf.RadToDeg(Mathf.Atan2(-(t.P.X - P.X), -(t.P.Z - P.Z))), _yaw, 10);
        if ((_askT += dt) < 2.5f) return true;   // a moment face to face first
        // the intimidation check
        int others = ds.Count;
        float chance = 0.3f + 0.08f * others + t.Fear / 250f - t.Aggression * 0.25f + (t == Group?.Second ? -0.15f : 0) + (HasGun ? 0.15f : 0) + (t.Health < 50 ? 0.1f : 0);
        bool yes = !Refuse035 && System.Random.Shared.NextDouble() < Mathf.Clamp(chance, 0.05f, 0.9f);
        if (Log035) GD.Print($"[035] asks {t.Name} to take the mask: chance {chance:0.00} -> {(yes ? "yes" : "no")}");
        if (yes)
        {
            Shout($"SCP-035: \"Take it off me. Put it on. You'll never be afraid again.\" {t.DisplayName} reaches up, lifts the mask away and presses it to their own face.", 70 * 7);
            var g = Group;
            if (g != null) Leave(this, g);
            Is035 = false; WearsScp = false;   // no mask to drop: it changes faces
            t.Become035();
            Die(true);
            ChangeTexture(7);   // what's left of the old host: CB's rotted 035 victim
        }
        else
        {
            Shout($"SCP-035: \"Take it off me. Put it on.\" {t.DisplayName} backs away, shaking their head, and runs.", 70 * 6);
            _refused.Add(t);
            if (Group is { } g) Leave(t, g);
            t.NoGroup = true;
            t._threat = P; t._hasThreat = true; t.Fear = 75; t.SetGoal(Goal.Flee, 70 * 10); t.Shun(ShunSeconds);
            _handTo = null; _askT = 0;
            // no more asking: it takes the nearest other Class-D of its group by force
            _forceOn = ds.Where(m => m != t && !m.Down && m.Group == Group).OrderBy(m => P.DistanceTo(m.P)).FirstOrDefault();
            if (_forceOn is { } v)
            {
                Shout($"SCP-035: \"Then I'll choose for you.\" It turns on {v.DisplayName}.", 70 * 5);
                if (Log035) GD.Print($"[035] intimidation failed: forcing the mask on {v.Name}");
            }
        }
        return true;
    }

    static readonly bool Refuse035 = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--035refuse") >= 0;   // test: every follower says no
    const float ShunSeconds = 300;   // "an extended period": five minutes alone before joining anyone again

    /// <summary>Intimidation failed: the host pins a follower and presses the mask onto them. The victim becomes the new host;
    /// everyone else in the group scatters in panic and keeps away from all groups for a while.</summary>
    void ForceMask(NpcHuman v)
    {
        Shout($"SCP-035 grabs {v.DisplayName} by the throat and forces the mask onto their face. They scream until they don't. The rest of the group scatters.", 70 * 7);
        if (Log035) GD.Print($"[035] forced the mask on {v.Name}");
        var g = Group;
        var scared = g?.Members.Where(m => m != this && m != v && IsInstanceValid(m) && !m.IsDead).ToList() ?? new List<NpcHuman>();
        // anyone close enough to see it happen panics too
        foreach (var h in All)
            if (IsInstanceValid(h) && h != this && h != v && !h.IsDead && !h.Is035 && h.Autonomous && !scared.Contains(h) && h.P.DistanceTo(P) < 8 && h.Role == HumanRole.ClassD) scared.Add(h);
        if (g != null)
        {
            foreach (var m in g.Members.ToList()) if (IsInstanceValid(m)) Leave(m, g);
        }
        foreach (var m in scared)
        {
            if (m.Group is { } mg) Leave(m, mg);
            m.Shun(ShunSeconds);
            m._threat = P; m._hasThreat = true; m.Fear = 95; m._targetNpc = null; m._targetPlayer = false;
            m.SetGoal(Goal.Flee, 70 * 20);
        }
        _forceOn = null;
        Is035 = false; WearsScp = false;   // the mask changes faces
        v.Become035();
        Die(true);
        ChangeTexture(7);
    }

    /// <summary>The player hurt it (TakeHit / TakeBullet): it fights back for a while, followers or not.</summary>
    void HurtByPlayer035() { _grudge = 20; if (!(_targetPlayer && _goal is Goal.Fight or Goal.Shoot)) { AttackPlayer(); if (HasGun) SetGoal(Goal.Shoot); } }

    /// <summary>The host is used up: it drops, and the mask falls from its face.</summary>
    void HostSpent()
    {
        Shout("SCP-035's host sways, its skin sloughing, and folds to the floor. The mask slides off what's left of the face.", 70 * 6);
        if (Log035) GD.Print($"[035] host {Name} spent");
        Die(true);
    }

    /// <summary>From Die(): a host killed (or spent) leaves its rotted body, and the mask on the floor beside it.</summary>
    void Died035()
    {
        Is035 = false; WearsScp = false;
        var at = GlobalPosition + GlobalBasis.Z * -0.45f;
        var space = GetWorld3D().DirectSpaceState;
        var hit = space.Cast(ScpcbD.Core.Ray.Q(at + Vector3.Up * 0.5f, at + Vector3.Down * 3, 1));
        var floor = hit.Count > 0 ? (Vector3)hit["position"] : at with { Y = at.Y - 0.32f * K };
        CallDeferred(MethodName.ChangeTexture, 7);
        Scp035Mask.Drop(GetParent(), floor, Player);
    }
}
