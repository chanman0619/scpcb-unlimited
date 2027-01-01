using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-058 "Heart of Darkness" (Unknown Author). HCZ: an operations room with the maintenance panel (its countdown), the
/// audio station (listen to it talk - it costs sanity the longer you do), the cow pen and its feeding airlock; behind a
/// blast door, the 5 m steel cube it lives in.
/// Breach: maintenance lapses. When the panel's countdown runs out it breaks free (servicing the panel puts the clock
/// back). Out, it hunts across walls and ceilings, whips at anyone within ~3 m with its tentacles, and its stinger
/// spits fluid that bursts into fire. Guns barely slow it. A heavy or blast door dropped on it pins it for a while;
/// feeding it through the airlock draws it home and calms it for a while. No warhead countdown (user 2026-12-13).
/// </summary>
public sealed partial class Scp058 : AnnexModule
{
    public override string Number => "058";
    public override Node3D? Prowler => _beast;
    public override string Title => "Heart of Darkness";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 14f;
    public override float Depth => 17f;
    public override int EntranceKey => 4;   // the article names no clearance: Keter class default, Level 4

    const float H = 5.5f, OpsZ = 5.5f, DeskTop = 0.785f;
    Node3D[] _reels = null!;
    static readonly Vector3 CubeAt = new(0, 0, 11.5f);
    const float Service = 70 * 60 * 18;   // the maintenance window: 18 minutes
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum State { Contained, Breaking, Hunting, Pinned, Fed }
    State _state = State.Contained;
    Node3D _beast = null!, _cubeDoor = null!;
    readonly Node3D[] _legs = new Node3D[4], _whips = new Node3D[2];
    Node3D _stinger = null!;
    ScpBody _body = null!;
    Label3D _panel = null!;
    DoorNode _blast = null!;
    readonly AnnexWorld.Walker _walk = new() { Door = _ => true, Sidestep = true };
    float _timer = Service, _t, _stateT, _whipT, _stingT, _slow, _listen, _gait;
    int _cows = 3;
    Vector3 _goal;
    bool _listening, _ceiling;
    AnnexWorld.Prey? _prey;
    bool _testShut;
    /// <summary>Shut doors in its way: it burns through them like SCP-060-Alpha (user 2026-12-20), and nothing it does
    /// reaches past one until it's gone (its spit and its whips used to land through doors).</summary>
    AnnexDoorBurn? _burnDoors;
    AnnexDoorBurn Burn => _burnDoors ??= new AnnexDoorBurn(this, "058",
        "The stinger drips onto the door. The fluid catches - and the steel under it starts to glow.",
        "The door sags in its frame, glowing - and SCP-058 heaves itself through the softened steel.");

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-4.6f, 0, 6.2f), CubeAt + new Vector3(0.5f, 1.4f, -2.5f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        var metal = AnnexKit.Mat("metal3.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Partition(new Vector3(-hw, 0, OpsZ), new Vector3(hw, 0, OpsZ), H, wall, new AnnexKit.Hole(hw + 2.0f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(1.0f, 2.2f, 1.1f, 2.0f, true));
        _blast = Door(new Vector3(2.0f, 0, OpsZ), 0, 4, big: 2);   // the heavy blast door
        BuildOps(hw);
        // the chamber: the cube on its footings, chains, the drain grates, scorch marks
        Kit.Light(new Vector3(-3.5f, H - 0.3f, 7.0f), new Color(0.9f, 0.85f, 0.8f), 2.2f, 11);
        Kit.Light(new Vector3(3.5f, H - 0.3f, 7.0f), new Color(0.9f, 0.85f, 0.8f), 2.2f, 11);
        Kit.Light(new Vector3(-4, H - 0.3f, 15), new Color(0.9f, 0.85f, 0.8f), 1.4f, 9);
        Kit.Light(new Vector3(4, H - 0.3f, 15), new Color(0.9f, 0.85f, 0.8f), 1.4f, 9);
        var steel = AnnexMesh.Solid(new Color(0.32f, 0.33f, 0.35f), 0.45f, 0.7f);
        Kit.Box(CubeAt + new Vector3(0, 2.6f, 0), new Vector3(5f, 5f, 5f), metal, 1.5f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(CubeAt + new Vector3(sx * 2.3f, 0.05f, sz * 2.3f), new Vector3(0.8f, 0.1f, 0.8f), steel, 1f, false);
        // the cube's own hatch facing the blast door: it bursts open on a breach
        _cubeDoor = new Node3D { Position = CubeAt + new Vector3(0, 0.1f, -2.52f) };
        Root.AddChild(_cubeDoor);
        AnnexMesh.Box(_cubeDoor, new Vector3(0, 1.12f, 0), new Vector3(2.0f, 2.2f, 0.06f), AnnexMesh.Solid(new Color(0.25f, 0.26f, 0.28f), 0.5f, 0.7f));
        for (int k = 0; k < 4; k++) AnnexMesh.Box(_cubeDoor, new Vector3(-0.8f + k * 0.53f, 1.1f, -0.04f), new Vector3(0.06f, 2.1f, 0.03f), steel);
        Kit.Plate("SCP-058\nMAINTENANCE IS MANDATORY", CubeAt + new Vector3(1.6f, 1.7f, -2.51f), 180, 0.8f, AnnexPlates.Style.Steel);
        // the creature, inside the cube until it gets out
        _beast = Model("heart058", CubeAt + new Vector3(0, 0.1f, 0), 180);
        for (int i = 0; i < 4; i++) _legs[i] = (Node3D)_beast.FindChild($"Leg{i}", true, false)!;
        for (int i = 0; i < 2; i++) _whips[i] = (Node3D)_beast.FindChild($"Whip{i}", true, false)!;
        _stinger = (Node3D)_beast.FindChild("Stinger", true, false)!;
        _beast.Visible = false;
        _body = ScpBody.Make(_beast, "058", 1.9f, 0.8f);
        _body.CollisionLayer = 0;
        _body.OnShot = _ => _slow = 70 * 0.8f;   // guards' rounds: it barely notices
        NpcHuman.AddThreat(_beast, true, _body, () => _state is State.Hunting or State.Pinned).Label = "058";
    }

    void BuildOps(float hw)
    {
        Kit.Light(new Vector3(0, 3.2f, 2.6f), new Color(1f, 0.95f, 0.85f), 0.8f, 7);
        // the maintenance panel: a console and its countdown, SERVICE button
        Model("console", new Vector3(-2.2f, 0, 4.7f), 0, true);
        _scr = ConsoleScreen(new Vector3(-2.2f, 0, 4.7f), 0, "CUBE 058", () => _state != State.Contained ? "CUBE OPEN\nNO CONTROL" : $"PUMPS    RUNNING\nSERVICE  {(_timer > 0 ? $"{(int)(_timer / 4200):00}:{(int)(_timer / 70) % 60:00}" : "OVERDUE")}");
        _panel = Kit.Readout(new Vector3(-2.2f, 2.0f, OpsZ - WallT / 2 - 0.01f), 180, 1.2f, 0.4f, new Color(1f, 0.6f, 0.2f), 72);
        Click(new Vector3(-2.2f, 1.0f, 4.5f), 1.6f, ServicePanel);
        // the audio station: a desk, a reel-to-reel and a pair of headphones
        Model("desk", new Vector3(-5.6f, 0, 2.5f), 90, true);
        var deck = Model("reel058", new Vector3(-5.55f, DeskTop, 2.2f), -90);   // the front toward the room (+x), headphones toward +z
        _reels = new[] { (Node3D)deck.FindChild("ReelL", true, false)!, (Node3D)deck.FindChild("ReelR", true, false)! };
        Click(new Vector3(-5.6f, 0.95f, 2.5f), 1.5f, Listen);
        Doc("Document SCP-058", DocText, new Vector3(-5.5f, 0.79f, 1.9f));
        Doc("SCP-058 Audio Log (transcript)", AudioLog, new Vector3(-5.7f, 0.79f, 3.1f));
        // the cow pen and the feeding airlock (the airlock runs through the partition into the chamber)
        // the pen fills the front corner, from the entrance wall (z = WallT) to a rail across at z 2.9 (user 2026-12-13:
        // it used to run back through the wall into the corridor)
        var rail = AnnexMesh.Solid(new Color(0.55f, 0.55f, 0.5f), 0.6f, 0.4f);
        float pz0 = WallT + 0.02f, pz1 = 2.9f, pzc = (pz0 + pz1) / 2, pzl = pz1 - pz0, px1 = hw - 0.02f;
        for (int k = 0; k < 3; k++)
        {
            Kit.Box(new Vector3(4.2f, 0.35f + k * 0.35f, pzc), new Vector3(0.05f, 0.05f, pzl), rail, 1f, false);
            Kit.Box(new Vector3((4.2f + px1) / 2, 0.35f + k * 0.35f, pz1), new Vector3(px1 - 4.2f, 0.05f, 0.05f), rail, 1f, false);
        }
        foreach (var (x, z) in new[] { (4.2f, pz0 + 0.03f), (4.2f, pzc), (4.2f, pz1), ((4.2f + px1) / 2, pz1), (px1 - 0.03f, pz1) })
            Kit.Box(new Vector3(x, 0.6f, z), new Vector3(0.07f, 1.2f, 0.07f), rail, 1f, false);
        Kit.Collider(new Vector3(4.2f, 0.6f, pzc), new Vector3(0.06f, 1.2f, pzl));
        Kit.Collider(new Vector3((4.2f + px1) / 2, 0.6f, pz1), new Vector3(px1 - 4.2f, 1.2f, 0.06f));
        Kit.Box(new Vector3((4.25f + px1) / 2, 0.02f, pzc), new Vector3(px1 - 4.25f, 0.04f, pzl - 0.04f), AnnexKit.Mat("gravel.jpg"), 1f, false);
        // the airlock: a steel box against the partition, the plate on its face, the release wheel on its face too
        Kit.Box(new Vector3(5.6f, 1.2f, OpsZ - 0.6f), new Vector3(1.6f, 2.4f, 0.9f), AnnexKit.Mat("metal3.jpg"), 1f, true);
        float face = OpsZ - 1.05f;
        Kit.Plate("FEEDING AIRLOCK", new Vector3(5.6f, 2.1f, face - 0.007f), 180, 0.5f, AnnexPlates.Style.Steel);
        Model("valve009", new Vector3(5.2f, 1.2f, face - 0.12f), -90, false, 0.5f);   // the stem (model +x) into the box
        Click(new Vector3(5.2f, 1.2f, face - 0.15f), 1.5f, Feed);
        Item("Fire Extinguisher", "extinguisher", new Vector3(hw - 0.4f, 0.05f, 4.6f));
    }

    // ---------------------------------------------------------------- controls

    Screen _scr = null!;
    void ServicePanel()
    {
        if (_state != State.Contained) { Say("The panel's dead. The cube's open.", 3); return; }
        _timer = Service; _scr.Did("SERVICE CYCLE RUN");
        Sound("SFX\\Interact\\Button.ogg", new Vector3(-2.2f, 1, 4.5f), 5);
        Say("You run the maintenance cycle. Pumps thump inside the cube. The countdown resets.", 4);
    }

    void Listen()
    {
        if (_state != State.Contained) { Say("Only static on the line now.", 3); return; }
        _listening = !_listening;
        Say(_listening ? "You put the headphones on. Something is talking - fast, low, never stopping for breath." : "You take the headphones off. Your hands are shaking.", 4);
    }

    void Feed()
    {
        if (_cows <= 0) { Say("The pen's empty.", 3); return; }
        _cows--;
        Sound("SFX\\Door\\Airlock.ogg", new Vector3(5.6f, 1.2f, OpsZ - 0.6f), 10);
        if (_state == State.Contained) { _timer = Mathf.Min(Service, _timer + 70 * 60 * 4); Say("The airlock cycles. A low, wet sound from the cube. The countdown gains a little time.", 5); return; }
        _state = State.Fed; _stateT = 0;
        Say("The airlock cycles with a cow in it. Somewhere out in the facility, something stops and turns toward the smell.", 5);
        if (Log) GD.Print("[058] fed: going home");
    }

    // ---------------------------------------------------------------- tick

    public override System.Collections.Generic.IEnumerable<Vector3>? CoastBodies => GodotObject.IsInstanceValid(_beast) ? new[] { _beast.GlobalPosition } : System.Array.Empty<Vector3>();   // think-rate LOD: checked to run on elapsed time

    public override void Ridden(Node3D body, float moved, float ft) { Pose(moved, ft); }
    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { _beast.Visible = true; _beast.Position = CubeAt + new Vector3(0, 0.1f, -4.2f); Pose(0, ft); return; }
        _t += ft;
        if (_listening) foreach (var rl in _reels) rl.RotateY(-0.05f * ft);   // the tape running
        if (_listening)
        {
            if (!PlayerInside || DistTo(new Vector3(-5.6f, 1, 2.5f)) > 1.8f) _listening = false;
            else
            {
                if (Player.EarsCovered) return;   // hands pressed over the headphones: nothing gets through
                _listen += ft;
                Player.Sanity -= ft * (0.3f + _listen / 70 / 30);
                if ((int)(_listen / 70 / 6) != (int)((_listen - ft) / 70 / 6)) A.Ui.Caption(Monologue[(int)(_listen / 70 / 6) % Monologue.Length], 5.5f);
            }
        }
        switch (_state)
        {
            case State.Contained:
                _timer -= ft;
                _panel.Text = _timer > 0 ? $"SERVICE DUE {(int)(_timer / 70 / 60):00}:{(int)(_timer / 70) % 60:00}" : "SERVICE OVERDUE";
                if (_timer <= 70 * 60 && (int)(_timer / 70) % 2 == 0) _panel.Modulate = new Color(1, 0.2f, 0.2f);
                if (_timer <= 0) BreakOut();
                break;
            case State.Breaking:
                _stateT += ft;
                _cubeDoor.RotationDegrees = new Vector3(-Mathf.Min(85, _stateT * 3), 0, 0);
                _beast.GlobalPosition = W(CubeAt + new Vector3(0, 0.1f, -Mathf.Min(4.2f, _stateT * 0.03f)));
                Pose(0.03f, ft);
                if (_stateT > 70 * 2.5f)
                {
                    _state = State.Hunting; _blast.Open = true; _blast.Locked = false; _goal = _beast.GlobalPosition;
                    if (_testShut) { _blast.Open = false; if (Entrance != null) Entrance.Open = false; }
                }
                break;
            case State.Hunting when _ev: EvTick(ft); break;
            case State.Hunting: if (Burn.Target != null) BurnDoor(ft); else Hunt(ft); break;
            case State.Pinned:
                Burn.Abort();
                _stateT += ft; Pose(0, ft);
                if (_stateT > 70 * 40) { _state = State.Hunting; SayNear(_beast, "The door groans. Something heaves it up and drags itself out from under.", 4); }
                break;
            case State.Fed: if (Burn.Target != null) BurnDoor(ft); else GoHome(ft); break;
        }
        Burn.KeepOpen();
    }

    void BreakOut()
    {
        _state = State.Breaking; _stateT = 0;
        _beast.Visible = true; _body.CollisionLayer = 8;
        _panel.Text = "CONTAINMENT FAILURE";
        Sound("SFX\\Room\\TunnelBurst.ogg", CubeAt + Vector3.Up * 2, 30, 1);
        SayNear(W(CubeAt), "A shriek of tearing steel. The cube's hatch bursts outward - and something comes out on legs that bend the wrong way.", 6, 40);
        // out of the module: it walks the whole map
        var g = _beast.GlobalTransform; var world = Root.GetParent();
        Root.RemoveChild(_beast); world.AddChild(_beast); _beast.GlobalTransform = g;
        if (Log) GD.Print("[058] breaks out");
    }

    float _givenUp;          // no prey for a while: the last couldn't be got at
    Vector3 _anchor;
    float _groundY, _still;   // the floor under it; how long it has been getting nowhere
    /// <summary>Where it stands, or on the ceiling the floor under it. Everything is worked out from there: from the ceiling
    /// itself, looking for the floor found the ceiling's own top side, and it stayed up inside it (user 2026-12-25).</summary>
    Vector3 Foot => _ceiling ? _beast.GlobalPosition with { Y = _groundY } : _beast.GlobalPosition;

    void Drop()
    {
        if (!_ceiling) return;
        _beast.GlobalPosition = Foot; _beast.Rotation = new Vector3(0, _beast.Rotation.Y, 0); _ceiling = false;
    }

    void Hunt(float ft)
    {
        var at = Foot;
        if (_givenUp > 0) _givenUp -= ft;
        if ((_stateT += ft) % 35 < ft || _prey == null) _prey = AnnexWorld.Nearest(A, at, _givenUp > 0 ? 8 : 45);
        // no way to them (a wall between, another level): it leaves them and prowls on
        if (_prey is { } np && _still > 70 * 6 && np.At.DistanceTo(at) > 8) { _prey = null; _givenUp = 70 * 20; }
        if (_prey is { } p) _goal = p.At;
        else if ((at.DistanceTo(_goal) < 1.5f || _still > 70 * 6) && Facility.Waypoints.Count > 0)
        {
            const float K = Units.BlitzToMeters;
            var b = Facility.Waypoints[Rng.Next(Facility.Waypoints.Count)];
            var w = new Vector3(b.X * K, b.Y * K, -b.Z * K);
            if (w.DistanceTo(at) < 50) { _goal = w; _still = Mathf.Min(_still, 70 * 3); }   // (no way to where it was going: somewhere else)
        }
        float held = Recontainment.Held("058", at), speed = (_slow > 0 ? 1.4f : 3.0f) / 70 * ft * held;
        if (_slow > 0) _slow -= ft;
        float dist = _prey is { } pr ? new Vector2(pr.At.X - at.X, pr.At.Z - at.Z).Length() : 99;
        // a shut door in the way: it stops and burns through it (off the ceiling to do it)
        if (Burn.Scan(at, _goal, _prey != null ? dist : at.DistanceTo(_goal), _walk.Path.Count > 0 ? _walk.Path[0] : null, ft)) { BurnDoor(ft); return; }
        bool inReach = _prey is { } rp && AnnexDoorBurn.Clear(A, at with { Y = AnnexWorld.Floor(A, at) }, rp.At);
        Vector3 next = at;
        if (dist > 2.4f) next = _walk.Advance(A, at with { Y = AnnexWorld.Floor(A, at) }, Via(at, _goal, (OpsZ, 2.0f)), speed, ft);
        var d = next - at; d.Y = 0;
        float yaw = d.LengthSquared() > 1e-6f ? Mathf.Atan2(-d.X, -d.Z) : (_prey is { } q ? Mathf.Atan2(-(q.At.X - at.X), -(q.At.Z - at.Z)) : _beast.Rotation.Y);
        if (new Vector2(next.X - _anchor.X, next.Z - _anchor.Z).Length() > 1.5f) { _anchor = next; _still = 0; } else _still += ft;   // (a step on and a step back is nowhere too)
        // far from its prey it goes along the ceiling; close in, or with nowhere to go, it drops
        float floor = _groundY = AnnexWorld.Floor(A, next);
        _ceiling = dist > 6 && _still < 70 * 2 && CeilingOver(next) is { } ch && ch - floor < 5;
        if (_ceiling) { _beast.GlobalPosition = new Vector3(next.X, CeilingOver(next)!.Value, next.Z); _beast.Rotation = new Vector3(0, yaw, Mathf.Pi); }
        else { _beast.GlobalPosition = new Vector3(next.X, floor, next.Z); _beast.Rotation = new Vector3(0, yaw, 0); }
        Pose(d.Length(), ft);
        // whips at ~3 m, the stinger now and then
        if ((_whipT -= ft * held) <= 0 && _prey is { } t && dist < 3.2f && Mathf.Abs(t.At.Y - floor) < 2 && inReach)
        {
            _whipT = 70 * 1.2f;
            Sound("SFX\\General\\Slash" + Rand(1, 2) + ".ogg", L(at) + Vector3.Up, 10);
            if (t.Npc == null)
            {
                Player.Injuries += 1.1f; Player.HurtBy(DeathKind.Whip, at); Player.CameraShake = 3;
                Say("A tentacle lashes across you.", 2);
                if (Player.Injuries > 4.2f) Player.KillAs(DeathKind.Whip, at, "Whipped down by SCP-058's tentacles.\n\nCause of death: blunt and lacerating trauma.");
            }
            else t.Npc.Hurt(45);
        }
        if ((_stingT -= ft * held) <= 0 && _prey is { } s && dist < 12 && inReach)
        {
            _stingT = 70 * Rnd(6, 11);
            // it lands between them: a wall of fire to cut them off, not on top of them
            var back = (at - s.At) with { Y = 0 };
            back = back.LengthSquared() > 0.01f ? back.Normalized() : Vector3.Forward;
            var spot = s.At + back * Rnd(1.3f, 2.2f) + back.Cross(Vector3.Up) * Rnd(-0.8f, 0.8f);
            spot.Y = AnnexWorld.Floor(A, spot);
            if (!AnnexDoorBurn.Clear(A, at with { Y = floor }, spot)) spot = s.At with { Y = spot.Y } + back * 1.0f;   // short of a wall: nearer them
            if (!AnnexDoorBurn.Clear(A, at with { Y = floor }, spot)) _stingT = 35;   // no clear spot: tries again in a moment
            else
            {
                AnnexFires.Start(A, spot, 0.8f, 25, "058");
                SayNear(spot, "The stinger flicks. Fluid spatters the floor - and bursts into flame.", 3);
            }
        }
        Pinning();
    }

    float? CeilingOver(Vector3 p)
    {
        var hit = _beast.GetWorld3D().DirectSpaceState.Cast(Ray.Q(p + Vector3.Up * 0.5f, p + Vector3.Up * 6, 1));
        return hit.Count > 0 ? ((Vector3)hit["position"]).Y : null;
    }

    /// <summary>A heavy or blast door coming down on it pins it.</summary>
    void Pinning()
    {
        var at = Foot;
        foreach (var d in Facility.Doors)
        {
            if (!GodotObject.IsInstanceValid(d) || d.Data.Kind == 0 || d.Open || d.OpenState <= 1 || d.OpenState > 120) continue;
            if (d.GlobalPosition.DistanceTo(at with { Y = d.GlobalPosition.Y }) > 1.6f) continue;
            _state = State.Pinned; _stateT = 0; _ceiling = false;
            _beast.GlobalPosition = at with { Y = AnnexWorld.Floor(A, at) }; _beast.Rotation = new Vector3(0, _beast.Rotation.Y, 0);
            SayNear(_beast, "The heavy door slams down across it. It's pinned, thrashing.", 4);
            if (Log) GD.Print("[058] pinned");
            return;
        }
    }

    /// <summary>At a shut door (AnnexDoorBurn): dropped to the floor, stinger to the steel, until it gives.</summary>
    void BurnDoor(float ft)
    {
        Drop();
        Pose(0, ft);
        if (Burn.Tick(_beast, ft)) { _prey = null; _walk.Path.Clear(); }
    }

    void GoHome(float ft)
    {
        Drop();
        var at = _beast.GlobalPosition;
        var home = W(CubeAt + new Vector3(0, 0, -3.6f));
        if (Burn.Scan(at, home, at.DistanceTo(home), _walk.Path.Count > 0 ? _walk.Path[0] : null, ft)) { BurnDoor(ft); return; }
        var next = _walk.Advance(A, at, Via(at, home, (OpsZ, 2.0f)), 3.2f / 70 * ft, ft);
        var d = next - at; d.Y = 0;
        _beast.GlobalPosition = next with { Y = AnnexWorld.Floor(A, next) };
        if (d.LengthSquared() > 1e-6f) _beast.Rotation = new Vector3(0, Mathf.Atan2(-d.X, -d.Z), 0);
        Pose(d.Length(), ft);
        if (at.DistanceTo(home) < 1.5f || (_stateT += ft) > 70 * 180) { _stateT += ft; }
        if (_stateT > 70 * 120 && at.DistanceTo(home) < 1.5f) { _state = State.Hunting; _stateT = 0; if (Log) GD.Print("[058] hungry again"); }
    }

    void Pose(float speed, float ft)
    {
        _gait += speed * 3;
        for (int i = 0; i < 4; i++) _legs[i].Rotation = new Vector3(Mathf.Sin(_gait + i * 1.6f) * 0.35f * Mathf.Min(1, speed * 30), 0, 0);
        float tt = _t * 0.04f;
        for (int i = 0; i < 2; i++) _whips[i].Rotation = new Vector3(Mathf.Sin(tt + i) * 0.25f + (_whipT > 70 * 0.9f ? -0.8f : 0), Mathf.Sin(tt * 0.7f + i * 2) * 0.3f, 0);
        _stinger.Rotation = new Vector3(Mathf.Sin(tt * 0.5f) * 0.12f, 0, 0);
    }

    public override string Describe() => $"{_state} timer {_timer / 70:0}s cows {_cows} prey {(_prey?.Npc?.Name ?? (_prey != null ? "player" : "-"))} ceiling {_ceiling}{(Burn.Target != null ? " burning a door" : "")} burnt {Burn.Melted.Count} at {L(_beast.GlobalPosition):0.0} inj {Player.Injuries:0.0}";

    static readonly System.Globalization.CultureInfo Ci = System.Globalization.CultureInfo.InvariantCulture;
    /// <summary>Loose, it comes back where it was, doing what it was doing (user 2026-12-26: it was back in its chamber,
    /// breaking out again, after every load).</summary>
    public override void SaveLive(System.Collections.Generic.Dictionary<string, string> into)
    {
        var at = Foot;
        into["Annex058.doors"] = Live.Doors(A, Burn.Melted);
        into["Annex058.s"] = string.Create(Ci, $"{_state};{_stateT:0};{_cows};{at.X:0.###};{at.Y:0.###};{at.Z:0.###};{_beast.Rotation.Y:0.###};{_slow:0}");
    }
    public override void LoadLive(System.Collections.Generic.Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex058.s", out var t) || t.Split(';') is not { Length: 8 } f || !System.Enum.TryParse(f[0], out State st)) return;
        float N(int i) => float.Parse(f[i], Ci);
        _cows = (int)N(2);
        if (st == State.Contained) return;
        _timer = 0; _stateT = N(1); _slow = N(7); _ceiling = false;
        _state = st == State.Breaking ? State.Hunting : st;
        _beast.Visible = true; _body.CollisionLayer = 8;
        _panel.Text = "CONTAINMENT FAILURE"; _panel.Modulate = new Color(1, 0.2f, 0.2f);
        _cubeDoor.RotationDegrees = new Vector3(-85, 0, 0);
        _blast.Open = true; _blast.Locked = false;
        if (_beast.GetParent() == Root) { Root.RemoveChild(_beast); Root.GetParent().AddChild(_beast); }
        _beast.GlobalPosition = new Vector3(N(3), N(4), N(5)); _beast.Rotation = new Vector3(0, N(6), 0);
        _goal = _anchor = _beast.GlobalPosition; _groundY = _goal.Y;
        if (Log) GD.Print($"[058] loaded: {_state} at {_goal:0.0}");
    }

    public override bool CanBreach => _state == State.Contained;
    public override bool ForceBreach() { if (!CanBreach) return false; _timer = 1; return true; }

    public override void Test(string arg)
    {
        if (arg == "state") { GD.Print($"[cross] 058 state: {Describe()} at {_beast.GlobalPosition:0.0}"); return; }
        switch (arg)
        {
            case "breach": _timer = 1; break;
            // test: out of the cube with the blast door and the entrance shut behind the player (it burns through both)
            case "door": _timer = 1; _testShut = true; break;
            case "soon": _timer = 70 * 65; break;
            case "listen": Player.Teleport(W(new Vector3(-5.0f, 0, 2.5f)), Mathf.DegToRad(RootYawDeg) - Mathf.Pi / 2); Listen(); break;
        }
    }

    static readonly string[] Monologue =
    {
        "\"...the fat of the world, rendered down, and the screaming that comes up off it like steam...\"",
        "\"...I have seen the thing at the bottom of the sea of the dead, and it was hungry, and I was its mouth...\"",
        "\"...every heart beats toward one end, little one, every heart, and yours is LOUD...\"",
        "\"...they built the cube around me and called it a cage. It is an egg...\"",
        "\"...when the last pump stops I will come and find the one who was listening...\"",
    };

    const string DocText = @"Item #: SCP-058

Object Class: Keter

Special Containment Procedures: SCP-058 is held in a 5 m steel cube inside a reinforced chamber behind a blast door. Maintenance of the cube's systems is MANDATORY and is due on the countdown shown at the panel. Feeding (one live cow) takes place through the airlock. Audio monitoring is to be done in shifts of no more than 30 minutes. Personnel showing any signs of distress after monitoring are to be relieved.

Description: SCP-058 resembles a bovine heart with four tentacular legs, two longer whip-like tentacles and a scorpion-like stinger. It moves quickly over walls and ceilings. Fluid from the stinger ignites. Small-arms fire has little effect. It speaks constantly when it believes it is being listened to; its speech is incoherent, apocalyptic and distressing.

Incident 058-1: pinned for 40 minutes beneath the lowered blast door before recontainment.";

    const string AudioLog = @"SCP-058 AUDIO MONITORING LOG

Shift 1 (Dr. ████): 30 min. Nothing coherent. 'It knows I'm here.'
Shift 2 (Dr. ████): 22 min. Relieved early. Would not discuss content.
Shift 3 (Dr. ████): 41 min (overran - did not respond to the end-of-shift call). Found still wearing the headphones, weeping. Has been reassigned.

DIRECTIVE: monitoring shifts are not to exceed 30 minutes. NO EXCEPTIONS. And for God's sake, keep the maintenance on time.";
}
