using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-027 "The Seed of Vermin". The host, 027-02 (once a security officer), lives in a 5 x 5 m
/// cell with a grated floor over a strong vacuum and an incinerator hatch for what it sucks up;
/// outside, a guard station with a tranquilliser locker and the interview log. Vermin keep
/// coming out of the host: flies, cockroaches, rats; they never attack him, and they swarm
/// whoever comes close. When the breach starts, the cell opens and he wanders, wrapped in his
/// swarm, looking for a way out; he'll plead with you if you get near. If he dies, a fly finds the
/// nearest living human a few minutes later. As host: standing still lets the swarm build (flies
/// on the screen, the buzzing, bites), moving thins it, guards shoot on sight, and the vacuum cell
/// clears it for a while. Only SCP-006 cures it. The tranquiliser puts the host under so the
/// swarm settles (the article's guards carry them) without passing the curse on.
/// </summary>
public sealed partial class Scp027 : AnnexModule
{
    public override string Number => "027";
    public override string Title => "The Seed of Vermin";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 10f;
    public override int EntranceKey => 3; // Euclid, no level for entry in the article

    const float H = 3.2f;
    const float CellZ0 = 4.6f, CellZ1 = 9.6f, CellX = 2.5f; // the 5 x 5 cell at the back
    static readonly Vector3 CellDoorAt = new(0, 0, CellZ0);
    static bool Log => ScpcbD.Core.CmdArgs.All.Contains("--annexlog");

    NpcHuman? _host;           // the current NPC host (null when the player is host or nobody is)
    bool _playerHost, _started, _open;
    float _openT, _transferT = -1, _koT, _pleadT, _biteT, _swarm = 0.4f, _vacuumT, _scanT;
    DoorNode? _cellDoor;
    Swarm? _swarmNode;
    FlyOverlay? _overlay;
    AudioStreamPlayer3D? _hostBuzz;
    AudioStreamPlayer? _playerBuzz;
    Vector3 _lastPlayer;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.8f, 0, 3.4f), new Vector3(-0.2f, 1.0f, 7.5f));

    public override void Build()
    {
        var wall = AnnexKit.Mat("concretewall.jpg");
        var metal = AnnexKit.Mat("metal3.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(1f, 0.96f, 0.88f), 1.0f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 7.1f), new Color(0.95f, 1f, 0.9f), 0.8f, 6);

        // the cell: a partition with a door, the grated floor raised over the vacuum pit
        Partition(new Vector3(-Width / 2, 0, CellZ0), new Vector3(Width / 2, 0, CellZ0), H, wall, new AnnexKit.Hole(Width / 2 - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(Width / 2 - 1.8f - 0.75f, 1.5f, 1.0f, 2.1f, true)); // the observation window
        _cellDoor = Door(CellDoorAt, 0, keycard: 3, mirrorButton: MirrorBtn);   // the room-side reader sat on the observation glass (user 2026-12-11)
        _cellDoor.Vertical = true; // a shutter: sliding aside, its leaves ran through the observation window (user 2026-12-11)
        for (int s = -1; s <= 1; s += 2)
            Kit.Box(new Vector3(s * (CellX + 0.13f), H / 2, (CellZ0 + CellZ1) / 2 + 0.13f), new Vector3(0.26f, H, CellZ1 - CellZ0 - 0.26f), wall, 1f, true);
        Kit.Box(new Vector3(0, 0.08f, (CellZ0 + CellZ1) / 2 + 0.13f), new Vector3(CellX * 2 - 0.02f, 0.06f, CellZ1 - CellZ0 - 0.3f), AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 1f), 1f, false); // the dark under the grate
        for (float x = -CellX + 0.15f; x < CellX; x += 0.25f)
            Kit.Box(new Vector3(x, 0.15f, (CellZ0 + CellZ1) / 2 + 0.13f), new Vector3(0.04f, 0.04f, CellZ1 - CellZ0 - 0.32f), metal, 1f, false);
        for (float z = CellZ0 + 0.35f; z < CellZ1; z += 0.5f)
            Kit.Box(new Vector3(0, 0.18f, z), new Vector3(CellX * 2 - 0.04f, 0.02f, 0.05f), metal, 1f, false);
        Kit.Collider(new Vector3(0, 0.1f, (CellZ0 + CellZ1) / 2 + 0.13f), new Vector3(CellX * 2, 0.2f, CellZ1 - CellZ0 - 0.3f));
        // the incinerator hatch in the back wall, and the vacuum ducting along the ceiling
        Kit.Box(new Vector3(1.4f, 0.9f, Depth - 0.06f), new Vector3(0.8f, 0.7f, 0.12f), metal, 1f, false); // on the back wall (its inner face is at Depth)
        Kit.Box(new Vector3(1.4f, 0.9f, Depth - 0.125f), new Vector3(0.5f, 0.06f, 0.02f), AnnexMesh.Solid(new Color(0.25f, 0.2f, 0.15f), 0.7f), 1f, false);
        Kit.Plate("INCINERATOR", new Vector3(1.4f, 1.4f, Depth - 0.004f), 180, 0.5f, AnnexPlates.Style.Danger);
        AnnexMesh.Cyl(Root, new Vector3(-1.6f, H - 0.3f, (CellZ0 + CellZ1) / 2), 0.18f, CellZ1 - CellZ0 - 0.6f, metal, new Vector3(90, 0, 0), 12);
        Kit.Plate("027-02 CONTAINMENT\nVACUUM ACTIVE", new Vector3(1.4f, 2.0f, CellZ0 - 0.13f - 0.004f), 180, 0.7f, AnnexPlates.Style.Caution);

        // the guard station: a desk, the tranquiliser locker, the log
        Model("desk", new Vector3(-Width / 2 + 0.9f, 0, 2.4f), -90, true);   // knee side to the room (user 2026-12-11)
        Model("locker", new Vector3(Width / 2 - 0.4f, 0, 2.6f), 90, true);   // its doors to the room (user 2026-12-11: it faced the wall)
        // an equipment shelf on the wall beside the locker: the pistol and its darts out where you can see them
        var shelfAt = new Vector3(Width / 2 - 0.2f, 1.0f, 1.55f);
        Kit.Box(shelfAt, new Vector3(0.36f, 0.03f, 0.8f), metal, 1f, true);
        foreach (float sz in new[] { -0.36f, 0.36f }) Kit.Box(shelfAt + new Vector3(0.05f, -0.1f, sz), new Vector3(0.24f, 0.18f, 0.025f), metal, 1f, false);   // brackets
        Kit.Plate("TRANQUILIZER\nAUTHORISED USE ONLY", shelfAt + new Vector3(0.175f, 0.35f, 0), -90, 0.6f, AnnexPlates.Style.Caution);
        var tranq = Item("Tranquilizer Pistol", "tranq027", shelfAt + new Vector3(-0.02f, 0.03f, -0.15f));
        tranq.Data.State = 1;   // a dart in the breech
        // its darts on the shelf beside it (user 2026-12-11: "nearby darts that can be used as ammunition")
        for (int i = 0; i < 3; i++) Item("Tranquilizer Dart", TranqGun.Dart, shelfAt + new Vector3(-0.05f + i * 0.04f, 0.03f, 0.18f));
        TranqGun.Ensure(Root, Player, Inv, A.Interaction);
        TranqGun.OnDart = h => { if (h != _host) return false; Tranquilise(); return true; };
        Doc("Document SCP-027", DocText, new Vector3(-Width / 2 + 0.9f, 0.78f, 2.1f));
        Doc("Interview 027-02", Interview, new Vector3(-Width / 2 + 0.9f, 0.78f, 2.7f));

        _host = Human(NpcHuman.Kind.Guard, new Vector3(0.6f, 0.2f, 7.5f), 180, "SCP-027-02");
        _host.State = 99;
        _host.NoGun = true;   // ex-security, and nobody would hand him a gun
        AttachSwarm(_host); _own = _host;
        _route.Clear();
        AnnexEffects.CuredAll += Cure;
    }

    void AttachSwarm(Node3D on)
    {
        _swarmNode?.QueueFree(); _hostBuzz?.QueueFree();
        _swarmNode = new Swarm { Name = "Swarm027" };
        on.AddChild(_swarmNode);
        _hostBuzz = new AudioStreamPlayer3D { Stream = Sfx.Get(AnnexMesh.AssetPath("buzz027.wav")), UnitSize = 3, MaxDistance = 14, VolumeDb = -4, Autoplay = true };
        if (_hostBuzz.Stream is AudioStreamWav w) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); }
        on.AddChild(_hostBuzz);
    }

    float _testFire;
    public override void Tick(float ft)
    {
        if (_testFire > 0 && (_testFire -= ft) <= 0) TranqGun.ForceTrigger = true;
        // the cell stays shut until somebody opens it with a card (user 2026-12-11: it opened by itself on a timer,
        // as if he'd let himself out); once it's open, he's out
        if (!_open && _cellDoor != null && _cellDoor.Open) { _open = true; if (Log) GD.Print("[027] the cell door has been opened"); }

        if (_host != null) HostTick(ft);
        if (_roam != null) RoamTick(ft);
        if (_transferT > 0 && (_transferT -= ft) <= 0) Transfer();
    }

    public override string[] PerPlayer => new[] { "_playerHost", "_swarm", "_lastPlayer", "_biteT", "_vacuumT", "_scanT" };
    /// <summary>Carrying the swarm: each player's own (the flies on the screen and the buzz only for the one here).</summary>
    public override void PlayerTick(float ft)
    {
        if (_playerHost) PlayerHostTick(ft);
        else if (Player.IsLocal && _overlay != null) _overlay.Density = 0;
        _lastPlayer = Player.GlobalPosition;
    }

    void OpenCell()
    {
        _open = true;
        if (_cellDoor != null) { _cellDoor.Locked = false; _cellDoor.Open = true; }
        if (Log) GD.Print("[027] the cell is open");
    }

    void HostTick(float ft)
    {
        var h = _host!;
        if (!GodotObject.IsInstanceValid(h)) { _host = null; return; }
        if (h.IsDead)
        {
            // the swarm scatters; a few minutes later one fly finds somebody new
            _deadAt = h.GlobalPosition;
            _host = null; _swarmNode?.QueueFree(); _swarmNode = null; _hostBuzz?.QueueFree(); _hostBuzz = null;
            SayNear(_deadAt, "The swarm pours off the body and crawls away across the floor, looking for someone else.", 5);
            // the swarm doesn't vanish: it crawls off the body and roams after the nearest living person, near or far,
            // and whoever it reaches is the next host (user 2026-12-11: "they disappear, they are supposed to roam")
            StartRoam(_deadAt);
            return;
        }
        if (_koT > 0)
        {
            _koT -= ft;
            if (h.State == 99)
            {
                // he sinks to the floor (and gets back up as it wears off), not frozen on the fall's first frame
                // (KnockedOut stays 0: set, the base NPC update took him back and stood him up again)
                bool guard = h.Type == NpcHuman.Kind.Guard;
                if (_koT > 70 * 1.5f) { if (guard) h.Animate(249, 286, 0.3f, false); else h.Animate(1, 19, 0.25f, false); }
                else { if (guard) h.Animate(286, 249, -0.6f, false); else h.Animate(19, 1, -0.3f, false); }
            }
            else h.KnockedOut = Mathf.Max(h.KnockedOut, 100);   // under the brain: it plays the fall and the getting up
            if (_swarmNode != null) _swarmNode.Density = Mathf.Max(0.12f, _swarmNode.Density - ft * 0.004f);
            if (_koT <= 0) { if (h.State == 99) h.KnockedOut = 0; if (Log) GD.Print("[027] host comes round"); }
            return;
        }
        // SCP-032 near him: the vermin drop dead out of the air
        if (Scp032.Wards(h.GlobalPosition)) { if (_swarmNode != null) _swarmNode.Density = Mathf.Max(0.05f, _swarmNode.Density - ft * 0.01f); return; }
        if (_swarmNode != null) _swarmNode.Density = Mathf.Min(1, _swarmNode.Density + ft * 0.002f);
        float d = h.GlobalPosition.DistanceTo(Player.GlobalPosition);
        // close to him, with nothing solid between: the vermin go for you; he begs you to help
        // (user 2026-12-11: they bit through the cell wall)
        if (Log && d < 2.4f && (_reachLog += ft) > 70) { _reachLog = 0; GD.Print($"[027] host {d:0.0} m away, swarm can reach: {CanReach(h)}"); }
        if (d < 2.4f && Player.KillTimer >= 0 && CanReach(h))
        {
            if ((_biteT -= ft) <= 0)
            {
                _biteT = 70 * 0.8f;
                Player.Injuries += 0.12f; Player.CameraShake = Mathf.Max(Player.CameraShake, 0.6f);
                if (Player.Injuries > 4.5f) Player.KillAs(DeathKind.Swarm, null, "Subject D-9341 was found in the corridor outside SCP-027's cell, covered in bites. Tests showed no single bite would have been lethal.");
            }
            if ((_pleadT -= ft) <= 0)
            {
                _pleadT = 70 * 12;
                string[] plead = { "\"Please... I won't hurt you. I just need to get out of here.\"", "\"They're not mine, I swear! I can't make them stop!\"", "\"Don't run. Please. Nobody ever stays.\"", "\"Get the vacuum on, will you? Please. It itches.\"" };
                SayNear(h, "SCP-027-02: " + plead[Rng.Next(plead.Length)], 5);
            }
        }
        // (user 2026-12-11: "SCP-027-02 just paces back and forth") - locked in, he lives in his cell: drifts about it,
        // stands scratching, comes to the glass when somebody's there. Let out, he doesn't pace the room: he walks out
        // and makes for the way out of the facility like everyone else, swarm and all.
        if (h.State != 99) return;   // released: the facility's escape brain walks him; the bites and pleading above still apply
        if (_open) { ReleaseHost(h); return; }
        CellLife(h, ft);
    }

    float _reachLog;
    static bool InCell(Vector3 l) => l.Z > CellZ0 + 0.05f && Mathf.Abs(l.X) < CellX + 0.3f && l.Z < CellZ1 + 0.5f;

    /// <summary>The swarm can get from the host to you: not through the shut cell (walls, door, observation glass),
    /// and nothing solid on the line between you.</summary>
    bool CanReach(NpcHuman h)
    {
        bool doorShut = _cellDoor == null || !_cellDoor.Open;
        if (doorShut && InCell(L(h.GlobalPosition)) != InCell(PlayerLocal)) return false;
        var from = h.GlobalPosition + Vector3.Up * 1.0f;
        var to = Player.GlobalPosition + Vector3.Up * 0.4f;
        var hit = Root.GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(from, to, 1 | DoorNode.DoorLayer, new Godot.Collections.Array<Rid> { Player.GetRid(), h.GetRid() }));
        return hit.Count == 0;
    }

    Vector3? _cellGoal;
    float _cellWait = 70 * 3, _glassPleadT;
    static readonly Vector3 WindowSpot = new(-1.8f, 0.2f, CellZ0 + 0.6f);

    void CellLife(NpcHuman h, float ft)
    {
        var at = L(h.GlobalPosition);
        var pl = PlayerLocal;
        bool watcher = PlayerInside && pl.Z < CellZ0 && new Vector2(pl.X - WindowSpot.X, pl.Z - CellZ0).Length() < 4f && Player.KillTimer >= 0;
        if (watcher) { if (_cellGoal != WindowSpot) { _cellGoal = WindowSpot; _cellWait = 0; } }
        else if (_cellGoal == WindowSpot && at.DistanceTo(WindowSpot) < 0.5f) { _cellGoal = null; _cellWait = 70 * Rnd(2, 5); }
        if (_cellGoal == null)
        {
            if ((_cellWait -= ft) > 0) { h.Animate(77, 201, 0.2f); return; }
            _cellGoal = new Vector3(Rnd(-CellX + 0.5f, CellX - 0.5f), 0.2f, Rnd(CellZ0 + 0.8f, CellZ1 - 0.6f));
        }
        var goal = _cellGoal.Value;
        var flat = new Vector2(goal.X - at.X, goal.Z - at.Z);
        if (flat.Length() < 0.3f)
        {
            if (goal == WindowSpot)
            {
                // at the glass: faces you, and begs
                h.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(h.Yaw), Mathf.DegToRad(YawToward(h.GlobalPosition, Player.GlobalPosition)), 0.08f));
                h.Animate(77, 201, 0.2f);
                if ((_glassPleadT -= ft) <= 0)
                {
                    _glassPleadT = 70 * Rnd(9, 14);
                    string[] lines = { "\"Hey. Hey! You - can you open the door? Just for a minute.\"", "\"I was security, same as them. I had a family. Please.\"", "\"They don't let me sleep. The flies. Please, get me out.\"", "\"Is the vacuum on? Can you hear it? It never stops.\"" };
                    SayNear(h, "SCP-027-02, at the glass: " + lines[Rng.Next(lines.Length)], 5, 6);
                }
                return;
            }
            _cellGoal = null; _cellWait = 70 * Rnd(3, 9);
            return;
        }
        h.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(h.Yaw), Mathf.DegToRad(YawToward(h.GlobalPosition, W(goal))), 0.12f));
        h.ExtraMove = 0.009f;
        h.Animate(1, 38, 0.36f);
    }

    /// <summary>The cell's open: hand him to the facility's NPC brain (an escapee, not a fighter), routed out
    /// through the cell door and the wing door first.</summary>
    /// <summary>Whether this person carries the swarm now (the S-NAV Ultimate's label).</summary>
    public static bool Carries(NpcHuman h) => Annex.Current is { } a && a.Modules.Find(m => m.Number == "027") is Scp027 s && s._host == h;
    void ReleaseHost(NpcHuman h)
    {
        h.State = 0;
        if (h.Role == HumanRole.Guard) h.NoGroup = true;   // a guard in Class-D's role: not one of theirs to lead (user 2026-12-11)
        if (h.Role == HumanRole.None || h.Role == HumanRole.Guard) h.Role = HumanRole.ClassD;
        h.Aggression = 0; h.KeyLevel = Mathf.Max(h.KeyLevel, 2);
        PlanRoute(L(h.GlobalPosition), new Vector3(0, 0, -2.6f));
        if (_route.Count > 0) h.GoVia(_route.Select(W).ToArray());
        _route.Clear();
        if (Log) GD.Print($"[027] {h.Name} is let out: heading for the way out");
    }

    readonly List<Vector3> _route = new();
    Vector3 _hostLast;
    float _stuckT, _sideStep = 70;

    /// <summary>Module-local route from a to goal through the door centres: the cell door, then the entrance.
    /// Regions: 2 = the cell, 1 = the room, 0 = outside the module.</summary>
    void PlanRoute(Vector3 a, Vector3 goal)
    {
        int Region(Vector3 p) => p.Z > CellZ0 + 0.05f && Mathf.Abs(p.X) < CellX + 0.3f ? 2 : p.Z > 0.05f && Mathf.Abs(p.X) < Width / 2 ? 1 : 0;
        _route.Clear();
        int ra = Region(a), rg = Region(goal);
        var cellIn = new Vector3(CellDoorAt.X, 0, CellZ0 + 0.8f); var cellOut = new Vector3(CellDoorAt.X, 0, CellZ0 - 0.8f);
        var entIn = AnnexWorld.DoorInside; var entOut = AnnexWorld.DoorOutside;
        while (ra != rg)
        {
            if (ra > rg) { if (ra == 2) { _route.Add(cellIn); _route.Add(cellOut); } else { _route.Add(entIn); _route.Add(entOut); } ra--; }
            else { if (ra == 0) { _route.Add(entOut); _route.Add(entIn); } else { _route.Add(cellOut); _route.Add(cellIn); } ra++; }
        }
        _route.Add(goal);
    }

    /// <summary>A single fly finds the nearest living person: an NPC, or you.</summary>
    void Transfer()
    {
        Vector3 from = _lastHostPos();
        NpcHuman? best = null; float bd = 9999;
        foreach (var n in NpcHuman.All)
            if (CanHost(n) && n.GlobalPosition.DistanceTo(from) < bd) { bd = n.GlobalPosition.DistanceTo(from); best = n; }
        float pd = Player.GlobalPosition.DistanceTo(from);
        if (Player.KillTimer >= 0 && (best == null || pd <= bd))
        {
            _playerHost = true; _swarm = 0.1f;
            Say("A single fly lands on your neck. You swat it - and it's gone. Somehow you know it isn't.", 7);
            if (Log) GD.Print("[027] the player is the new host");
            StartPlayerBuzz();
        }
        else if (best != null)
        {
            _host = best; AttachSwarm(best); _route.Clear();   // they keep going about their business (fleeing, escaping)
            if (Log) GD.Print($"[027] new host: {best.Name}");
        }
    }

    // ---------------------------------------------------------------- roaming (no host)

    Node3D? _roam;
    readonly List<Vector3> _roamPath = new();   // global points
    float _roamRepath;
    Node3D? _roamTarget;

    /// <summary>Distance from 'at' to the nearest living person who could carry it (an NPC, or you).</summary>
    float NearestHost(Vector3 at, out Node3D? who)
    {
        who = null; float bd = 9999;
        foreach (var n in NpcHuman.All)
            if (CanHost(n) && n.GlobalPosition.DistanceTo(at) < bd) { bd = n.GlobalPosition.DistanceTo(at); who = n; }
        if (Player.KillTimer >= 0 && !_playerHost && Player.GlobalPosition.DistanceTo(at) < bd) { bd = Player.GlobalPosition.DistanceTo(at); who = Player; }
        return bd;
    }

    /// <summary>The swarm leaves the body as a crawling, buzzing mass and goes through the facility after the
    /// nearest living person; it takes whoever it reaches.</summary>
    void StartRoam(Vector3 at)
    {
        _roam = new Node3D { Name = "Swarm027Roaming" };
        A.AddChild(_roam);   // (not the room's: it is out in the facility, and the room is hidden from far off)
        _roam.GlobalPosition = at with { Y = AnnexWorld.Floor(A, at + Vector3.Up * 0.3f) };
        AttachSwarm(_roam);
        AnnexRoomSync.Spawned.Add(_roam); NavMarks.Add(_roam, "027");   // on the S-NAV with no host too (user 2026-12-27)
        if (_swarmNode != null) _swarmNode.Density = 0.7f;
        _roamPath.Clear(); _roamRepath = 0;
        if (Log) GD.Print("[027] the host is dead: the swarm roams");
    }

    /// <summary>Joined player: the host sends only where the roaming swarm is; its flies and vermin are made here.</summary>
    public override void JoinerTick(float dt)
    {
        foreach (var r in ScpcbD.Game.Events.EventPropSync.Roots)
            if (r.Name.ToString().Contains("Swarm027Roaming") && !r.HasMeta(Sn.Of("flies"))) { r.SetMeta(Sn.Of("flies"), true); r.AddChild(new Swarm { Name = "Swarm027", Density = 0.7f }); }
    }

    void RoamTick(float ft)
    {
        var r = _roam!;
        if ((_roamRepath -= ft) <= 0 || _roamPath.Count == 0 || _roamTarget == null || !GodotObject.IsInstanceValid(_roamTarget))
        {
            _roamRepath = 70 * 4;
            NearestHost(r.GlobalPosition, out _roamTarget);
            _roamPath.Clear();
            if (_roamTarget == null) return;
            var to = _roamTarget.GlobalPosition;
            // out of its own room through the doors first, then over the facility's waypoints
            var lp = L(r.GlobalPosition);
            if (lp.Z > -0.5f && Mathf.Abs(lp.X) < Width / 2 + 0.5f && lp.Y > -2 && lp.Y < H)
            {
                PlanRoute(lp, new Vector3(0, 0, -3.5f));
                foreach (var q in _route) _roamPath.Add(W(q));
                _route.Clear();
            }
            // flies and rats get under any door
            _roamPath.AddRange(AnnexWorld.Route(A, _roamPath.Count > 0 ? _roamPath[^1] : r.GlobalPosition, to, _ => true));
            if (Log) GD.Print($"[027] roaming after {_roamTarget.Name}, {r.GlobalPosition.DistanceTo(to):0} m, {_roamPath.Count} legs");
        }
        if (_roamTarget == null) return;
        // reached somebody: they're the new host
        if (r.GlobalPosition.DistanceTo(_roamTarget.GlobalPosition) < 1.4f)
        {
            var who = _roamTarget; _roamTarget = null;
            r.QueueFree(); _roam = null; _swarmNode = null; _hostBuzz = null;
            if (who == Player)
            {
                _playerHost = true; _swarm = 0.3f;
                Say("A dark, crawling mass pours across the floor and up your legs. Then it's gone - all of it, somewhere on you.", 7);
                StartPlayerBuzz();
                if (Log) GD.Print("[027] the roaming swarm takes the player");
            }
            else if (who is NpcHuman n)
            {
                _host = n; AttachSwarm(n); _route.Clear();
                if (Log) GD.Print($"[027] the roaming swarm takes {n.Name}");
            }
            return;
        }
        if (_roamPath.Count == 0) return;
        var next = _roamPath[0];
        var flat = new Vector3(next.X - r.GlobalPosition.X, 0, next.Z - r.GlobalPosition.Z);
        float step = 1.1f / 70f * ft;   // a crawling mass: a slow walk
        if (flat.Length() < 0.3f) { _roamPath.RemoveAt(0); return; }
        var p = r.GlobalPosition + flat.Normalized() * Mathf.Min(step, flat.Length());
        p.Y = AnnexWorld.Floor(A, p + Vector3.Up * 0.6f);   // crawling along the floor
        r.GlobalPosition = p;
    }

    /// <summary>A living person, not a walking corpse (SCP-022's, with their own shambling pose) or anyone another
    /// SCP is already driving (user 2026-12-11: a zombie host swayed, its two animations fighting).</summary>
    static bool CanHost(NpcHuman n) => GodotObject.IsInstanceValid(n) && !n.IsDead && n.PoseHook == null && n.State != 99 && !n.Undying;

    const int MirrorBtn = 1;   // the room-side reader

    Vector3 _deadAt;
    Vector3 _lastHostPos() => _deadAt != default ? _deadAt : W(CellDoorAt);

    void StartPlayerBuzz()
    {
        if (!Player.IsLocal || _overlay != null) return;   // co-op: the flies are drawn on the screen of the one who carries them
        _playerBuzz = new AudioStreamPlayer { Stream = Sfx.Get(AnnexMesh.AssetPath("buzz027.wav")), VolumeDb = -30, Autoplay = true };
        if (_playerBuzz.Stream is AudioStreamWav w) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); }
        A.AddChild(_playerBuzz);
        var layer = new CanvasLayer { Layer = 5, Name = "Flies027" };
        _overlay = new FlyOverlay();
        layer.AddChild(_overlay);
        A.AddChild(layer);
    }

    void PlayerHostTick(float ft)
    {
        var p = Player;
        float moved = new Vector2(p.GlobalPosition.X - _lastPlayer.X, p.GlobalPosition.Z - _lastPlayer.Z).Length();
        // the vacuum cell: stand on the grate and the swarm is pulled down through it
        var pl = PlayerLocal;
        bool onGrate = PlayerInside && pl.Z > CellZ0 + 0.3f && Mathf.Abs(pl.X) < CellX;
        if (onGrate) { _swarm = Mathf.Max(0, _swarm - ft * 0.006f); if (_vacuumT <= 0) { _vacuumT = 70 * 6; Say("The vacuum roars under the grate. The swarm thins, sucked down through the floor.", 4); } }
        _vacuumT -= ft;
        if (Scp032.Wards(p.GlobalPosition)) _swarm = Mathf.Max(0, _swarm - ft * 0.01f); // SCP-032: they die off you
        else if (moved > 0.01f * ft) _swarm = Mathf.Max(0, _swarm - ft * 0.0012f);
        else if (!onGrate) _swarm = Mathf.Min(1, _swarm + ft * 0.0016f);
        if (Player.IsLocal && _overlay == null && _playerBuzz == null) StartPlayerBuzz();
        if (Player.IsLocal && _overlay != null) _overlay.Density = _swarm;
        if (Player.IsLocal && _playerBuzz != null) _playerBuzz.VolumeDb = Mathf.Lerp(-30, -3, _swarm);
        if (_swarm > 0.6f && (_biteT -= ft) <= 0)
        {
            _biteT = 70 * 1.5f;
            p.Injuries += 0.05f + (_swarm - 0.6f) * 0.25f;
            if (_swarm > 0.92f && Rng.Next(4) == 0) Say("Things are crawling under your clothes. Keep moving.", 3);
            if (p.Injuries > 5f) p.KillAs(DeathKind.Swarm, null, "Subject D-9341 was found still standing in a corner, under a moving layer of insects and rats. The swarm dispersed within the hour.");
        }
        // anyone with a gun who sees the swarm shoots: you are SCP-027 now
        if ((_scanT -= ft) <= 0)
        {
            _scanT = 35;
            if (_swarm > 0.25f && (NpcHuman.All.Any(n => GodotObject.IsInstanceValid(n) && !n.IsDead && n.Role == HumanRole.Guard && n.GlobalPosition.DistanceTo(p.GlobalPosition) < 14)
                || NpcMtf.All.Any(m => GodotObject.IsInstanceValid(m) && m.GlobalPosition.DistanceTo(p.GlobalPosition) < 16)))
                NpcHuman.PlayerHostile = Mathf.Max(NpcHuman.PlayerHostile, 70 * 10);
        }
    }

    public override bool UseItem(ItemNode item)
    {
        // held in the hand now, aimed and fired (TranqGun): using it just keeps it selected
        if (item.Data.TempName == TranqGun.Gun) return true;
        if (item.Data.TempName == TranqGun.Dart) { Say("A tranquilizer dart. Hold the pistol and press R to load it.", 4); Inv.SelectedItem = null; return true; }
        return false;
    }

    /// <summary>A dart in the host: he goes down, and the swarm settles over him.</summary>
    void Tranquilise()
    {
        if (_host == null || !GodotObject.IsInstanceValid(_host) || _host.IsDead) return;
        _koT = 70 * 90;
        Sfx.Play3D(_host, "SFX\\General\\BodyFall.ogg", 10);
        Say("The dart takes SCP-027-02 in the shoulder. He sags to the floor, and the swarm settles over him like a blanket.", 6);
        if (Log) GD.Print("[027] host tranquilised");
    }

    void Cure()
    {
        if (!_playerHost) return;
        _playerHost = false; _swarm = 0;
        if (Player.IsLocal) { _overlay?.GetParent()?.QueueFree(); _overlay = null; _playerBuzz?.QueueFree(); _playerBuzz = null; }
        Say("The itching stops. For the first time in a while, nothing is crawling on you.", 6);
        if (Log) GD.Print("[027] cured by SCP-006");
    }

    public override string[] Afflictions => new[] { "_playerHost", "_swarm" };   // kept by a save
    public override void AfflictionsRestored()
    {
        if (!_playerHost) return;
        // the swarm is on you, not on its old host
        _swarmNode?.QueueFree(); _swarmNode = null; _hostBuzz?.QueueFree(); _hostBuzz = null;
        _host = null; _started = true;
        StartPlayerBuzz();
    }

    /// <summary>Chaos difficulty (and SCP-090 / --stress): out now.</summary>
    public override bool CanBreach => !_open;
    public override bool ForceBreach() { if (!CanBreach) return false; OpenCell(); return true; }
    public override string Describe() => $"open {_open} host {(GodotObject.IsInstanceValid(_host) ? _host!.Name : _playerHost ? "PLAYER" : "none")} swarm {_swarm:0.00} ko {_koT / 70:0}s transfer {_transferT / 70:0}s";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "look": Player.Teleport(W(new Vector3(0.6f, 0.3f, 6.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); Player.PitchDeg = 12; break;   // 1.5 m from the host, for a close look at his vermin
            case "tranq":
            case "tranqfire":
            case "tranqload":
            {
                var g = Item("Tranquilizer Pistol", TranqGun.Gun, PlayerLocal); g.Data.State = arg == "tranqload" ? 0 : 1;
                Inv.PickItem(g);
                for (int i = 0; i < 2; i++) Inv.PickItem(Item("Tranquilizer Dart", TranqGun.Dart, PlayerLocal));
                Inv.SelectedItem = g;
                if (arg == "tranqfire") { _testFire = 70 * 3; Player.Teleport(W(new Vector3(0.6f, 0.3f, 5.3f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); }
                if (arg == "tranqload") TranqGun.ForceLoad = true;
                break;
            }
            case "open": if (_cellDoor != null) { _cellDoor.Locked = false; _cellDoor.Open = true; } break;
            case "kill": if (_host != null) { _deadAt = _host.GlobalPosition; _host.Hurt(999, false); } break;
            case "roam": if (_host != null) { var dh = _host; _host = null; _swarmNode?.QueueFree(); _hostBuzz?.QueueFree(); _swarmNode = null; _hostBuzz = null; dh.Hurt(999, false); StartRoam(dh.GlobalPosition); } break;
            case "host": _host?.QueueFree(); _host = null; _transferT = 1; _deadAt = Player.GlobalPosition; break;
            case "ko": _koT = 70 * 90; break;
        }
    }

    // ---------------------------------------------------------------- visuals

    /// <summary>A cloud of dark specks (flies) buzzing about a body; Density 0..1.</summary>
    sealed partial class Swarm : Node3D
    {
        public float Density = 0.6f;
        MultiMeshInstance3D _mm = null!;
        Vector3[] _p = null!, _v = null!;
        const int N = 200;   // (user 2026-12-15: "no flies" - 90 specks of 1.2 cm didn't read through the glass)
        readonly System.Random _r = new();

        public override void _Ready()
        {
            var mesh = new SphereMesh { Radius = 0.014f, Height = 0.02f, RadialSegments = 6, Rings = 3 };   // ~3 cm a fly: readable at a few metres
            mesh.Material = AnnexMesh.Solid(new Color(0.04f, 0.04f, 0.035f), 0.9f);
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = N };
            _mm = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(_mm);
            _p = new Vector3[N]; _v = new Vector3[N];
            for (int i = 0; i < N; i++) _p[i] = new Vector3(F(-0.5f, 0.5f), F(0.2f, 1.9f), F(-0.5f, 0.5f));
            // vermin on the floor round his feet: cockroaches and a couple of rats, scuttling (user 2026-12-11)
            for (int i = 0; i < 16; i++) { var c = i < 12 ? Roach() : Rat(); c.Position = new Vector3(F(-0.6f, 0.6f), 0, F(-0.6f, 0.6f)); c.Rotation = new Vector3(0, F(0, Mathf.Tau), 0); AddChild(c); _crawl.Add((c, i < 12 ? 0.9f : 0.5f, F(0, 3))); c.Scale = Vector3.One * (i < 12 ? 1.6f : 1.2f); }
        }

        readonly List<(Node3D n, float speed, float pause)> _crawl = new();

        static Node3D Roach()
        {
            var r = new Node3D();
            var shell = AnnexMesh.Solid(new Color(0.28f, 0.13f, 0.05f), 0.45f);
            var dark = AnnexMesh.Solid(new Color(0.08f, 0.05f, 0.03f), 0.8f);
            AnnexMesh.Ball(r, new Vector3(0, 0.008f, 0.004f), 0.012f, shell, new Vector3(0.75f, 0.35f, 1.6f));       // wing cases
            AnnexMesh.Ball(r, new Vector3(0, 0.007f, -0.017f), 0.007f, dark, new Vector3(1.1f, 0.6f, 0.8f));          // pronotum + head
            foreach (int sx in new[] { -1, 1 })
            {
                for (int k = 0; k < 3; k++)
                    AnnexMesh.Cyl(r, new Vector3(sx * 0.011f, 0.003f, -0.006f + k * 0.008f), 0.0008f, 0.014f, dark, new Vector3(0, -20 + k * 20, sx * 70), 4);
                AnnexMesh.Cyl(r, new Vector3(sx * 0.006f, 0.006f, -0.034f), 0.0005f, 0.03f, dark, new Vector3(-80, sx * 20, 0), 3);    // antennae
            }
            return r;
        }

        static Node3D Rat()
        {
            var r = new Node3D();
            var fur = AnnexMesh.Solid(new Color(0.24f, 0.2f, 0.17f), 1f);
            var pink = AnnexMesh.Solid(new Color(0.62f, 0.45f, 0.42f), 0.8f);
            AnnexMesh.Inst(AnnexMesh.Blob(0.045f, 0.004f, 27), fur, r, new Vector3(0, 0.035f, 0.01f), null, new Vector3(0.8f, 0.7f, 1.5f));
            AnnexMesh.Ball(r, new Vector3(0, 0.035f, -0.065f), 0.025f, fur, new Vector3(0.9f, 0.85f, 1.3f));
            AnnexMesh.Ball(r, new Vector3(0, 0.03f, -0.095f), 0.008f, pink);                                                   // nose
            foreach (int sx in new[] { -1, 1 })
            {
                AnnexMesh.Ball(r, new Vector3(sx * 0.016f, 0.058f, -0.058f), 0.009f, pink, new Vector3(1, 1, 0.4f));      // ears
                AnnexMesh.Ball(r, new Vector3(sx * 0.012f, 0.042f, -0.083f), 0.003f, AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.02f), 0.3f));
            }
            AnnexMesh.Inst(AnnexMesh.Tube(new List<Vector3> { new(0, 0.02f, 0.07f), new(0.02f, 0.01f, 0.12f), new(0.0f, 0.006f, 0.17f), new(-0.03f, 0.005f, 0.2f) }, t => 0.006f * (1 - t * 0.8f), 5), pink, r);
            return r;
        }

        float F(float a, float b) => a + (float)_r.NextDouble() * (b - a);

        public override void _Process(double delta)
        {
            if (GetViewport()?.GetCamera3D() is { } eye && (eye.GlobalPosition.DistanceSquaredTo(GlobalPosition) > 60 * 60 || !IsVisibleInTree())) return;   // no one to see them
            // the floor vermin: dart, stop, turn; kept round his feet (the swarm hangs off the host, so they follow him)
            for (int i = 0; i < _crawl.Count; i++)
            {
                var (n, sp, pause) = _crawl[i];
                if ((pause -= (float)delta) > 0) { _crawl[i] = (n, sp, pause); continue; }
                var fwd = -n.Basis.Z;
                n.Position += fwd * sp * (float)delta;
                var flat = new Vector2(n.Position.X, n.Position.Z);
                if (flat.Length() > 0.75f || _r.Next(90) == 0)
                {
                    float toward = Mathf.Atan2(-n.Position.X, -n.Position.Z) + F(-1.2f, 1.2f);
                    n.Rotation = new Vector3(0, flat.Length() > 0.75f ? toward + Mathf.Pi : F(0, Mathf.Tau), 0);
                    pause = _r.Next(3) == 0 ? F(0.2f, 1.5f) : 0;
                }
                n.Position = n.Position with { Y = -0.6f * 0 };
                _crawl[i] = (n, sp, pause);
            }
            int shown = (int)(N * Mathf.Clamp(Density, 0.05f, 1));
            var flies = _mm.Multimesh;
            flies.VisibleInstanceCount = shown;
            for (int i = 0; i < shown; i++)
            {
                _v[i] += new Vector3(F(-1, 1), F(-1, 1), F(-1, 1)) * 0.02f - _p[i] * new Vector3(0.006f, 0, 0.006f) - new Vector3(0, (_p[i].Y - 1.1f) * 0.004f, 0);
                _v[i] *= 0.92f;
                _p[i] += _v[i];
                flies.SetInstanceTransform(i, new Transform3D(Basis.Identity, _p[i]));
            }
        }
    }

    /// <summary>Flies crawling and buzzing across your view when you are the host.</summary>
    sealed partial class FlyOverlay : Control
    {
        public float Density;
        readonly System.Random _r = new();
        Vector2[] _p = new Vector2[60];
        public override void _Ready() { SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; for (int i = 0; i < _p.Length; i++) _p[i] = new Vector2(_r.Next(1920), _r.Next(1080)); }
        public override void _Process(double delta) => QueueRedraw();
        public override void _Draw()
        {
            int n = (int)(_p.Length * Density);
            var sz = GetViewportRect().Size;
            for (int i = 0; i < n; i++)
            {
                _p[i] += new Vector2(_r.Next(-9, 10), _r.Next(-9, 10));
                _p[i] = new Vector2(Mathf.PosMod(_p[i].X, sz.X), Mathf.PosMod(_p[i].Y, sz.Y));
                float s = 3 + (i % 4);
                DrawCircle(_p[i], s, new Color(0.03f, 0.03f, 0.03f, 0.85f), true, -1, true);
                DrawLine(_p[i] - new Vector2(s * 1.6f, s * 0.6f), _p[i] + new Vector2(s * 1.6f, -s * 0.6f), new Color(0.4f, 0.4f, 0.45f, 0.35f), 1.5f, true);
            }
        }
    }

    const string DocText = @"Item #: SCP-027

Object Class: Euclid

Special Containment Procedures: SCP-027-02 is kept in a 5 m x 5 m cell with a raised grated floor over a high-powered vacuum system. Creatures drawn through the floor are incinerated, save a small sample kept for analysis. The cell is cleaned and inspected daily. At least two personnel monitor SCP-027-02 at all times. Security staff must be vaccinated against animal-borne pathogens and carry tranquiliser guns. Level 4 personnel are to be notified of any unusual event.

Description: SCP-027 is a condition. Its host continuously gives rise to vermin - flies, cockroaches, rats - which do not harm the host but swarm anyone who comes near. The rate increases while the host is at rest.

When a host dies, a single insect leaves the body and seeks out the nearest living human, who becomes the new host.";

    const string Interview = @"INTERVIEW 027-02

Interviewer: Dr. ███████
Subject: SCP-027-02 (formerly Officer ██████, Site Security)

<Begin Log>

Dr. ███████: How are you feeling today?

SCP-027-02: How do you think? You're in there behind three inches of glass, and you're still scratching.

Dr. ███████: Do you remember how it started?

SCP-027-02: The last one died in the hall. I was the closest. A fly. One fly. I swatted it.

Dr. ███████: Is there anything we can get you?

SCP-027-02: Get me out. Or keep the vacuum running. When I sit still it gets... thick. I can't sit still. I haven't slept in years.

<End Log>

Note: tranquilise before cell cleaning. Under sedation the swarm settles and does not leave him. DO NOT kill the subject.";
}
