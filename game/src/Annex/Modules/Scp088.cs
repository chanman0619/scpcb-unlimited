using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-088 "The Lizard King" (Sorts). HCZ, Safe: a hazmat airlock (suit locker, the room's breaker, a thermometer
/// repeater, the desk with the 1934 clipping and the tunnel rubbing) and, past it, the cold room - ceramic tile, a
/// rubber floor, two chillers on the back wall and the airtight acrylic case on its plinth, with the mummified,
/// reptilian figure lying inside it.
/// The breach (card, user 2026-12-17): some minutes in, a surge trips the room's breaker. The chillers stop and the
/// room warms from 12 C; past 15 C (about 10 minutes unpowered) it wakes, unless the breaker is reset while the
/// facility has power. Awake it walks slowly through the facility after whoever is nearest: its caustic spray eats
/// any door in its way and burns whoever shoots at it or comes close, it breathes out clouds of neurotoxin
/// (stamina and sight; a gas mask or a suit keeps it out), and its touch carries the mutation: people become
/// SCP-088-1, scaled and stooped, who follow it and attack anyone near it. The player, touched without a hazmat
/// suit, turns too: a green tinge, past 80% a need to stay with it that drags at the legs when walking away, at 100%
/// gone (SCP-500 cures). Re-containment: restore the power (it goes back to its cold room and lies down), or lead it
/// somewhere cold - SCP-009's room, SCP-008's chamber, the gates - where it slows, its converts drag together a
/// pedestal of scrap and it hibernates there.
/// </summary>
public sealed partial class Scp088 : AnnexModule
{
    public override string Number => "088";
    public override Node3D? Prowler => _fig;
    public override string Title => "The Lizard King";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 9f;
    public override float Depth => 12f;
    public override int EntranceKey => 2;

    const float H = 3.2f, AirZ = 4.2f, K = Units.BlitzToMeters;
    const float Cold = 12f, Wake = 15f, RestDz = 0.25f;   // the figure lies hips at its origin: feet 0.9 m toward -z, head 0.5 m toward +z
    static readonly Vector3 PlinthAt = new(0, 0, 8.3f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Color Green = Color.Color8(110, 190, 70);

    enum S { Dormant, Rising, Roam, Home, Settling, Hibernating }
    S _s = S.Dormant;
    AnnexFigure _fig = null!;
    ScpBody _body = null!;
    Node3D _case = null!, _plinth = null!;
    readonly Node3D[] _fans = new Node3D[2];
    readonly MeshInstance3D[] _lamps = new MeshInstance3D[2];
    Node3D _breaker = null!;
    readonly List<Label3D> _thermo = new();
    AudioStreamPlayer3D? _hum;
    DoorNode _inner = null!;
    readonly AnnexWorld.Walker _walk = new() { Door = _ => true, Lifts = true };
    readonly List<NpcZombie> _converts = new();
    readonly HashSet<DoorNode> _melted = new();
    readonly List<(MeshInstance3D m, Vector3 at, float t)> _clouds = new();
    readonly List<(MeshInstance3D m, float t)> _sprays = new();

    float _temp = Cold, _tripAt, _stateT, _frame = 155, _touchT, _sprayT, _gasT, _coldT, _slowT, _clock, _sayT;
    bool _breakerOn = true, _tripped, _coldTest, _gassed;
    Vector3 _goal, _restAt, _restLocal;

    /// <summary>He lies in the case, the case fits him (user 2026-12-17: "scp-088 does not fit in his glass box"):
    /// measure his lying pose by its bones, grow the case and the plinth to hold it with room round him, and lie him
    /// in the middle of it, just clear of the floor of the case.</summary>
    void FitCase()
    {
        var sk = _fig.Sk;
        Vector3 lo = Vector3.One * 1e9f, hi = -Vector3.One * 1e9f;
        float skinLow = 1e9f;
        if (sk != null)
            for (int i = 0; i < sk.GetBoneCount(); i++)
            {
                // his body's bones only (zombie1.b3d also carries an MTF rig's leftovers: a P90 and goggles nodes)
                string bn = sk.GetBoneName(i).ToLowerInvariant();
                if (!System.Array.Exists(BodyBones, k => bn.StartsWith(k))) continue;
                var p = L(sk.GlobalTransform * sk.GetBoneGlobalPose(i).Origin);
                bool torso = bn.StartsWith("hips") || bn.StartsWith("spine") || bn.StartsWith("chest") || bn.StartsWith("neck") || bn.StartsWith("head");
                skinLow = Mathf.Min(skinLow, p.Y - (torso ? 0.13f : 0.05f));
                lo = lo.Min(p); hi = hi.Max(p);
            }
        if (lo.X > hi.X) { CaseColliders(1, 1, 1); return; }
        const float padSide = 0.16f, padEnd = 0.18f, padTop = 0.14f, flesh = 0.09f;   // bones are inside him: his flesh round them
        var size = hi - lo + Vector3.One * 2 * flesh;
        size.Z += 0.45f;   // his tail, out past his feet (toward -z)
        float fx = Mathf.Max(1, (size.X + 2 * padSide) / 1.04f), fz = Mathf.Max(1, (size.Z + 2 * padEnd) / 2.24f), fy = Mathf.Max(1, (size.Y + padTop + 0.02f) / 0.71f);
        _case.Scale = new Vector3(fx, fy, fz);
        _plinth.Scale = new Vector3(fx, 1, fz);
        CaseColliders(fx, fy, fz);
        // lie him in the middle, his lowest flesh 2 cm over the case floor
        var mid = (lo + hi) / 2;
        float caseFloor = PlinthAt.Y + 0.57f + 0.02f;
        _restLocal += new Vector3(PlinthAt.X - mid.X, caseFloor - skinLow, PlinthAt.Z - mid.Z + 0.22f);
        if (Log) GD.Print($"[088] bones {size:0.00} -> case scale {fx:0.00},{fy:0.00},{fz:0.00}");
    }

    static readonly string[] BodyBones = { "hips", "spine", "chest", "neck", "head", "shoulder", "upper_arm", "forearm", "hand", "thigh", "shin", "foot", "toe", "heel" };

    void CaseColliders(float fx, float fy, float fz)
    {
        Kit.Collider(PlinthAt + new Vector3(0, 0.29f, 0), new Vector3(1.24f * fx, 0.58f, 2.44f * fz));
        Kit.Collider(PlinthAt + new Vector3(0, 0.57f + 0.38f * fy, 0), new Vector3(1.1f * fx, 0.76f * fy, 2.3f * fz));
    }
    float _restYaw;
    AnnexWorld.Prey? _prey;
    /// <summary>The player's mutation, 0..100 (kept by a save).</summary>
    float _infect;

    public override string[] Afflictions => new[] { "_infect" };
    public override string[] PerPlayer => new[] { "_infect", "_sayT" };
    public override void PlayerTick(float ft) { if (!Annex.PhotoMode) Infection(ft / 70f); }   // each player's own infection

    bool Powered => _breakerOn && DoorNode.RemoteDoorOn;
    bool Awake => _s is S.Rising or S.Roam or S.Home or S.Settling;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.2f, 0, 5.4f), PlinthAt + new Vector3(0, 0.75f, 0));

    public override void Build()
    {
        AnnexEffects.Contagions.Add(new("088", Green, () => _infect <= 0 ? 0 : _infect >= 80 ? 1 : 0.3f, () => Mathf.Clamp(_infect / 100f, 0, 1)));
        AnnexEffects.CuredAll += () => { if (_infect > 0) { _infect = 0; Say("The itch under your skin is gone, and so is the pull. You don't need to be near it any more.", 6); } };
        _converts.Clear(); _melted.Clear(); _clouds.Clear(); _sprays.Clear(); _globs.Clear(); _pools.Clear(); _spitT = -1;
        float hw = Width / 2;
        var tile = AnnexKit.Mat("tilefloor.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg", new Color(0.8f, 0.8f, 0.82f)), tile, AnnexKit.Mat("ceiling.jpg"), H);
        float face = AirZ - WallT / 2;

        // ---------------------------------------------------------------- the airlock
        Partition(new Vector3(-hw, 0, AirZ), new Vector3(hw, 0, AirZ), H, tile, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _inner = Door(new Vector3(0, 0, AirZ), 0);
        Kit.Light(new Vector3(0, H - 0.15f, 2.0f), new Color(1f, 0.97f, 0.92f), 0.8f, 7);
        Model("locker", new Vector3(-hw + 0.3f, 0, 1.15f), -90, true);
        Model("locker", new Vector3(-hw + 0.3f, 0, 2.25f), -90, true);
        if (!Annex.PhotoMode)
        {
            Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.9f, 0.02f, 1.6f));
            Item("Gas Mask", "gasmask", new Vector3(-hw + 0.9f, 0.02f, 2.5f));
        }
        Kit.Plate("SCP-088 COLD ROOM\nHAZMAT ONLY - KEEP BELOW 15 C", new Vector3(-2.3f, 1.85f, face - 0.016f), 180, 0.75f, AnnexPlates.Style.Danger);
        // the breaker and the thermometer repeater beside the inner door
        _breaker = Model("breaker088", new Vector3(1.55f, 1.35f, face - 0.004f), 0);
        ClickBox(new Vector3(1.55f, 1.35f, face - 0.12f), new Vector3(0.16f, 0.22f, 0.08f), 1.6f, ResetBreaker);
        Kit.Plate("COLD ROOM CHILLERS", new Vector3(1.55f, 1.68f, face - 0.016f), 180, 0.3f, AnnexPlates.Style.Caution);
        Model("thermo088", new Vector3(2.4f, 1.5f, face - 0.004f), 0);
        _thermo.Add(Reading(new Vector3(2.4f, 1.5f, face - 0.06f), 180));
        // the desk: the clipping, the rubbing, the file
        Model("desk", new Vector3(hw - 0.6f, 0, 1.7f), 90, true);
        Doc("Document SCP-088", DocText, new Vector3(hw - 0.6f, 0.78f, 1.4f));
        Doc("Los Angeles Times, 29 January 1934", ClippingText, new Vector3(hw - 0.55f, 0.78f, 1.9f));
        Doc("Document 088-14 (rubbing)", RubbingText, new Vector3(hw - 0.7f, 0.78f, 2.3f));

        // ---------------------------------------------------------------- the cold room
        Kit.Light(new Vector3(0, H - 0.15f, 6.6f), new Color(0.82f, 0.9f, 1f), 0.75f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 10.4f), new Color(0.82f, 0.9f, 1f), 0.6f, 8);
        _plinth = Model("plinth088", PlinthAt, 0);
        _case = Model("case088", PlinthAt + new Vector3(0, 0.57f, 0), 0);
        for (int i = 0; i < 2; i++)
        {
            var c = Model("chiller088", new Vector3(i == 0 ? -2.3f : 2.3f, 1.55f, Depth - WallT / 2 - 0.004f), 0);
            _fans[i] = c.FindChild("Fan", true, false) as Node3D ?? c;
            _lamps[i] = (MeshInstance3D)c.FindChild("Lamp", true, false)!;
        }
        Model("thermo088", new Vector3(0, 2.1f, Depth - WallT / 2 - 0.004f), 0);
        _thermo.Add(Reading(new Vector3(0, 2.1f, Depth - WallT / 2 - 0.06f), 180));
        _hum = Loop(AnnexMesh.AssetPath("hum088.wav"), new Vector3(0, 2, Depth - 0.6f), 6, -8);

        // ---------------------------------------------------------------- SCP-088
        _fig = AnnexFigure.Make("GFX\\npcs\\zombie1.b3d", 155, Colors.White, AnnexMesh.AssetPath("skin088.png"));
        _fig.Obj.Rotation = Vector3.Zero;
        _fig.Obj.Basis = ModelBuilder.BlitzEuler(-90, 0, 0).Scaled(Vector3.One * (0.27f / 2.5f) * K);
        Root.AddChild(_fig);
        _restLocal = PlinthAt + new Vector3(0, 0.585f, RestDz);
        _fig.GlobalPosition = W(_restLocal); _fig.GlobalRotation = new Vector3(0, Mathf.DegToRad(RootYawDeg), 0);
        FitCase();
        _restAt = W(_restLocal); _restYaw = Mathf.DegToRad(RootYawDeg);
        _fig.GlobalPosition = _restAt; _fig.GlobalRotation = new Vector3(0, _restYaw, 0);
        BuildRig();
        _body = ScpBody.Make(_fig, "088", 1.6f, 0.35f);
        _body.CollisionLayer = 0;
        _body.OnShot = _ => Provoked();
        NpcHuman.AddThreat(_fig, true, _body, () => _s is S.Roam or S.Home).Label = "088";
        _tripAt = 70 * 60 * Rnd(5, 9);
    }

    Label3D Reading(Vector3 local, float yawDeg)
    {
        var l = new Label3D { Text = "12.0 C", FontSize = 64, PixelSize = 0.0011f, Modulate = new Color(0.4f, 1f, 0.5f), OutlineSize = 0,
            Shaded = false, Position = local, RotationDegrees = new Vector3(0, yawDeg, 0) };
        Root.AddChild(l);
        return l;
    }

    void ResetBreaker()
    {
        if (_breakerOn) { Say("The breaker's on. The chillers are running" + (DoorNode.RemoteDoorOn ? "." : " - or would be, if the wing had power."), 3); return; }
        _breakerOn = true;
        Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(1.55f, 1.35f, AirZ - 0.3f), 6);
        Say(DoorNode.RemoteDoorOn ? "You throw the breaker back up. Behind the wall the chillers shudder and start." : "The breaker clacks home, but nothing starts: there's no power to this wing.", 4);
        if (Log) GD.Print($"[088] breaker reset (power {DoorNode.RemoteDoorOn})");
    }

    // ---------------------------------------------------------------- tick

    int _thermoShown = int.MinValue;
    float _preyT, _still, _givenUp; Vector3 _anchor;
    Node3D? _breakerHandle;

    public override System.Collections.Generic.IEnumerable<Vector3>? CoastBodies => GodotObject.IsInstanceValid(_fig) ? new[] { _fig.GlobalPosition } : System.Array.Empty<Vector3>();   // think-rate LOD: checked to run on elapsed time

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        _clock += ft;
        if (Annex.PhotoMode) { _fig.SetFrame(155); return; }
        // the surge that trips the breaker, some minutes in
        if (!_tripped && _clock >= _tripAt) Trip();
        // the room's temperature: the chillers pull it to 12 C, without them it climbs 0.3 C a minute
        bool home = _s is S.Dormant;
        _temp = Powered ? Mathf.Max(Cold, _temp - 0.6f / 60 * dt) : Mathf.Min(24, _temp + 0.3f / 60 * dt);
        int tenths = Mathf.RoundToInt(_temp * 10);
        if (tenths != _thermoShown)   // (only when it changes: a label re-renders on every set)
        {
            _thermoShown = tenths;
            string txt = $"{_temp:0.0} C";
            foreach (var l in _thermo) { l.Text = txt; l.Modulate = _temp >= 14 ? new Color(1f, 0.3f, 0.25f) : new Color(0.4f, 1f, 0.5f); }
        }
        for (int i = 0; i < 2; i++)
        {
            if (Powered) _fans[i].RotateZ(0.35f * ft);
            if (_lamps[i].MaterialOverride == null || (_lamps[i].GetMeta(Sn.Of("on"), false).AsBool() != Powered))
            {
                _lamps[i].MaterialOverride = AnnexMesh.Solid(Powered ? new Color(0.2f, 0.9f, 0.25f) : new Color(0.9f, 0.15f, 0.1f), 0.4f, 0, 1.5f);
                _lamps[i].SetMeta(Sn.Of("on"), Powered);
            }
        }
        if (_hum != null && _hum.Playing != Powered) { if (Powered) _hum.Play(); else _hum.Stop(); }
        (_breakerHandle ??= _breaker.GetNode<Node3D>("Handle")).RotationDegrees = new Vector3(_breakerOn ? -40 : 40, 0, 0);
        if (home && _temp >= Wake) WakeUp();
        if (_homeTest > 0 && _s == S.Roam && (_homeTest -= ft) <= 0) { _breakerOn = true; _temp = Cold + 1; if (Log) GD.Print("[088] test: power restored"); }

        switch (_s)
        {
            case S.Rising:
                _frame = Mathf.Min(682, _frame + 1.5f * ft); _fig.SetFrame(_frame);
                if (_frame >= 682)
                {
                    _s = S.Roam; _goal = _fig.GlobalPosition;
                    var g = _fig.GlobalTransform; Root.RemoveChild(_fig); Root.GetParent().AddChild(_fig); _fig.GlobalTransform = g;
                    _body.CollisionLayer = 8;
                    if (Log) GD.Print("[088] up and walking");
                }
                break;
            case S.Roam: case S.Home: { long tw = ScpcbD.Core.Prof.Detail ? System.Diagnostics.Stopwatch.GetTimestamp() : 0; Walk(ft, dt); if (tw != 0) ScpcbD.Core.Prof.Add("(088 walk)", tw); break; }
            case S.Settling: Settle(ft); break;
        }
        long tz = ScpcbD.Core.Prof.Detail ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        void Pz(string k) { if (tz != 0) { ScpcbD.Core.Prof.Add(k, tz); tz = System.Diagnostics.Stopwatch.GetTimestamp(); } }
        Converts(); Pz("(088 converts)");
        Clouds(ft, dt); Pz("(088 clouds)");
        if (Log && Awake && (int)(_clock / 140) != (int)((_clock - ft) / 140)) GD.Print($"[088] {Describe()}");
        Sprays(ft);
        Pz("(088 sprays)");
        Globs(ft); Pz("(088 globs)");
        Rig(); Pz("(088 rig)");
    }

    void Trip()
    {
        _tripped = true; _breakerOn = false;
        Sound("SFX\\Room\\Blackout.ogg", new Vector3(1.55f, 1.35f, AirZ - 0.3f), 10);
        if (DistTo(new Vector3(0, 1.5f, AirZ)) < 6) Say("A bang from the breaker box. Behind the inner door the chillers wind down to silence.", 5);
        if (Log) GD.Print("[088] the breaker trips");
    }

    void WakeUp()
    {
        _s = S.Rising; _frame = 155;
        _case.Visible = false;
        RemoveCaseCollider();
        Sound("SFX\\General\\GlassBreak.ogg", PlinthAt + Vector3.Up, 14);
        Sound("SFX\\General\\Hiss.ogg", PlinthAt + Vector3.Up, 10);
        SayNear(_fig, "A hiss, and the acrylic case slumps and runs like wax. The thing inside it sits up.", 6, 12);
        if (Log) GD.Print($"[088] wakes at {_temp:0.0} C");
    }

    void RemoveCaseCollider()
    {
        var want = W(PlinthAt + new Vector3(0, 0.57f + 0.38f, 0));
        foreach (var n in Root.FindChildren("*", "CollisionShape3D", true, false).Cast<CollisionShape3D>())
            if (n.GlobalPosition.DistanceTo(want) < 0.05f && n.Shape is BoxShape3D b && b.Size.Y > 0.7f) n.Disabled = true;
    }

    // ---------------------------------------------------------------- awake

    void Walk(float ft, float dt)
    {
        if (_ev) { EvTick(ft, dt); return; }   // (its event room has him: EventRooms/Hooks.cs)
        if (_spitT >= 0) { SpitTick(ft); return; }
        var at = _fig.GlobalPosition;
        // the power's back: the chilled room calls it home
        if (_s == S.Roam && Powered && _temp < Wake - 1.5f && !_coldTest)
        {
            _s = S.Home;
            SayNear(_fig, "It stops, head raised, tasting the air - and turns back the way it came.", 4, 10);
            if (Log) GD.Print("[088] power back: going home");
        }
        if (_s == S.Roam)
        {
            // once a second (with no prey in range it searched every tick: perf 2026-12-17)
            // no way to them: it leaves them and wanders on (it stood at the same wall for good; 2026-12-31)
            if (_givenUp > 0) _givenUp -= ft; if (at.DistanceTo(_anchor) > 1) { _anchor = at; _still = 0; } else if (Recontainment.Held("088", at) >= 1) _still += ft;
            if (_still > 70 * 8 && (_prey is not { } np || np.At.DistanceTo(at) > 3)) { if (_prey != null) _givenUp = 70 * 20; _prey = null; _goal = at; _still = 0; _preyT = 0; }
            if ((_preyT -= ft) <= 0) { _prey = AnnexWorld.Nearest(A, at, _givenUp > 0 ? 6 : 30); _preyT = 70; }
            if (_prey is { } p) _goal = p.At;
            else if (at.DistanceTo(_goal) < 1.5f && Facility.Waypoints.Count > 0)
            {
                var b = Facility.Waypoints[Rng.Next(Facility.Waypoints.Count)];
                var w = new Vector3(b.X * K, b.Y * K, -b.Z * K);
                if (w.DistanceTo(at) < 40) _goal = w;
            }
        }
        else _goal = W(PlinthAt + new Vector3(0, 0, -1.6f));
        float speed = (_slowT > 0 ? 0.35f : 0.85f) * dt;
        float dist = _prey is { } pr && _s == S.Roam ? new Vector2(pr.At.X - at.X, pr.At.Z - at.Z).Length() : 99;
        var next = at;
        if (dist > 0.8f) next = _walk.Advance(A, at with { Y = AnnexWorld.Floor(A, at) }, Via(at, _goal, (AirZ, 0f)), speed * Recontainment.Held("088", at), ft);
        var d = next - at; d.Y = 0;
        float yaw = d.LengthSquared() > 1e-7f ? Mathf.Atan2(-d.X, -d.Z) : (_prey is { } q ? Mathf.Atan2(-(q.At.X - at.X), -(q.At.Z - at.Z)) : _fig.Rotation.Y);
        _fig.GlobalPosition = new Vector3(next.X, AnnexWorld.Floor(A, next), next.Z);
        _fig.Rotation = new Vector3(0, Mathf.LerpAngle(_fig.Rotation.Y, yaw, 0.1f * ft), 0);
        // the gait (user 2026-12-17: "a better walking animation"): CB's shambling walk stepped by the ground actually
        // covered (as CB does: frames = Blitz units x 60), so the feet plant instead of sliding; then a reptile's
        // carriage over it - hunched, the head thrust low and forward, the trunk swaying side to side with the stride
        float movedM = d.Length();
        bool moving = movedM > 1e-4f;
        if (moving) { _frame += movedM / K * 60f; if (_frame < 936 || _frame > 1017) _frame = 936 + (_frame - 936) % 81; }
        else { _frame += 0.12f * ft; if (_frame < 778 || _frame > 926) _frame = 778; }
        _fig.SetFrame(_frame);
        _gait = Mathf.MoveToward(_gait, moving ? 1 : 0.6f, 0.05f * ft);
        Carriage(moving ? (_frame - 936) / 81f * Mathf.Tau : _clock * 0.02f, _gait, null);
        if (_slowT > 0) _slowT -= ft;
        Doors(next);
        if (_s == S.Roam)
        {
            Touch(dist, ft);
            if ((_sprayT -= ft * Recontainment.Held("088", at)) <= 0 && _prey is { } sp && dist < 5 && dist > 0.9f) { StartSpit(sp); _sprayT = 70 * Rnd(7, 12); }
            if ((_gasT -= ft * Recontainment.Held("088", at)) <= 0) { Exhale(next); _gasT = 70 * Rnd(30, 45); }
            if (ColdAt(next)) { if ((_coldT += ft) > 70 * 12) StartSettle(next); }
            else _coldT = Mathf.Max(0, _coldT - ft);
        }
        else if (L(next).DistanceTo(PlinthAt with { Y = L(next).Y }) < 1.9f || L(next).DistanceTo(PlinthAt + new Vector3(0, 0, -1.6f)) < 0.6f)
        {
            // home: up onto the plinth and down
            _restAt = W(_restLocal); _restYaw = Mathf.DegToRad(RootYawDeg);
            StartSettle(_restAt, true);
        }
    }

    /// <summary>Closed doors in its way: the spray eats through them in a few seconds and they hang open for good.</summary>
    void Doors(Vector3 at)
    {
        // the facility's door grid when there is one (perf 2026-12-17: the loop over every door, reading each one's
        // position from the engine, was most of its ~0.5 ms a tick); the bare test wing has few doors
        if (ScpcbD.World.Npcs.Population.HasDoorGrid)
        {
            foreach (int i in ScpcbD.World.Npcs.Population.DoorsNear(at, at, 1.6f))
                if (ScpcbD.World.Npcs.Population.DoorPos(i).DistanceTo(at with { Y = ScpcbD.World.Npcs.Population.DoorPos(i).Y }) <= 1.5f) _doorHits.Add(Facility.Doors[i]);
        }
        else _doorHits.AddRange(Facility.Doors);
        foreach (var d in _doorHits)
        {
            if (!GodotObject.IsInstanceValid(d) || d.Open || _melted.Contains(d)) continue;
            if (d.GlobalPosition.DistanceTo(at with { Y = d.GlobalPosition.Y }) > 1.5f || Mathf.Abs(d.GlobalPosition.Y - at.Y) > 2) continue;
            _melted.Add(d);
            d.Locked = false; d.Open = true; d.Locked = true;   // stuck open: the frame's eaten
            Sfx.Play3D(d, "SFX\\General\\Hiss.ogg", 12, 1f);
            SayNear(d, "It spits at the door. The steel blisters, sags and runs; what's left of it hangs open.", 5, 10);
            if (Log) GD.Print($"[088] melts door {d.Name}");
        }
        _doorHits.Clear();
    }
    readonly List<DoorNode> _doorHits = new();

    void Touch(float dist, float ft)
    {
        if ((_touchT -= ft) > 0 || Recontainment.Held("088", _fig.GlobalPosition) <= 0 || _prey is not { } p || dist > 0.95f) return;
        _touchT = 70 * 5;
        if (p.Npc is { } h) { Convert(h); _prey = null; return; }
        if (Player.WearingHazmat > 0)
        {
            Say("Its hand closes on your arm. The suit's rubber sizzles under the slime - but it holds.", 4);
            Player.Injuries += 0.15f;
            return;
        }
        _infect = Mathf.Max(_infect + 10, 10);
        Player.Injuries += 0.25f; Player.CameraShake = 2;
        Sfx.Play3D(_fig, "SFX\\General\\Hiss.ogg", 8, 0.8f);
        Say(_infect < 40 ? "Its hand slides over your skin, wet and cold. Where it touched, the skin burns, then itches." : "It touches you again, almost gently. The itch spreads up your arm and into your chest.", 5);
        if (Log) GD.Print($"[088] touched the player: infect {_infect:0}");
    }

    void Convert(NpcHuman h)
    {
        if (ScpcbD.Game.Events.EventSystem.Current is not { } ev || !ev.FallThen(h, 2.6f, b => { var z = ev.RaiseZombie(b, "scales"); z.Name = "SCP-088-1"; z.Passive = false; Lead(z); })) return;
        SayNear(h.GlobalPosition, $"It catches {h.DisplayName} by the face and leans in. They fold up on the floor, screaming, skin splitting into scales.", 5, 10);
        if (Log) GD.Print($"[088] converts {h.Name} ({_converts.Count} now)");
    }

    void Converts() => _converts.RemoveAll(z => !GodotObject.IsInstanceValid(z) || z.IsDead);

    void Provoked()
    {
        _slowT = 70 * 0.6f;
        if (_s != S.Roam || _sprayT < 70 * 2) return;
        // the shooter gets the spray, if it can see them
        var sh = AnnexWorld.Nearest(A, _fig.GlobalPosition, 9);
        if (sh is { } p) { StartSpit(p); _sprayT = 70 * Rnd(5, 8); }
    }

    // ---------------------------------------------------------------- his body, modelled more (user 2026-12-17)

    readonly List<MeshInstance3D> _tail = new(), _ridge = new(), _claws = new();
    static readonly string[] Fingers = { "f_index_03", "f_middle_03", "f_ring_03", "f_pinky_03", "thumb_03" };
    const int TailN = 10;

    /// <summary>What the CB body doesn't have: a long tail (ten tapering scaled segments) that drags and sways behind
    /// him, a ridge of horny spines down his back, and hooked black claws on every finger. They follow his bones.</summary>
    void BuildRig()
    {
        _tail.Clear(); _ridge.Clear(); _claws.Clear();
        var scale = AnnexMesh.Tex("skin088.png", 1f, 0.75f);
        var horn = AnnexMesh.Solid(new Color(0.2f, 0.22f, 0.12f), 0.5f);
        var claw = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.05f), 0.3f);
        for (int i = 0; i < TailN; i++)
        {
            float r0 = Mathf.Lerp(0.085f, 0.012f, i / (float)TailN), r1 = Mathf.Lerp(0.085f, 0.012f, (i + 1f) / TailN);
            var m = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r1, BottomRadius = r0, Height = 1, RadialSegments = 10, Rings = 1 }, MaterialOverride = scale };
            _fig.AddChild(m); _tail.Add(m);
        }
        for (int i = 0; i < 9; i++)
        {
            float h = 0.05f + 0.035f * Mathf.Sin(Mathf.Pi * (i + 0.5f) / 9);
            var m = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.002f, BottomRadius = 0.022f, Height = h, RadialSegments = 6 }, MaterialOverride = horn };
            _fig.AddChild(m); _ridge.Add(m);
        }
        foreach (var side in new[] { "_L", "_R" })
            foreach (var f in Fingers)
            {
                var m = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.001f, BottomRadius = 0.008f, Height = 0.045f, RadialSegments = 6 }, MaterialOverride = claw };
                m.SetMeta(Sn.Of("bone"), f + side);
                _fig.AddChild(m); _claws.Add(m);
            }
    }

    static void Between(MeshInstance3D m, Vector3 a, Vector3 b)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 1e-4f) return;
        m.GlobalBasis = new Basis(new Quaternion(Vector3.Up, d / len)).ScaledLocal(new Vector3(1, len, 1));   // (Scaled is along the world's axes: a tail lying flat was a rack of metre-long rods; 2026-12-30)
        m.GlobalPosition = (a + b) / 2;
    }

    void Rig()
    {
        if (_fig.Sk == null || _tail.Count == 0) return;
        Vector3 hips = _fig.BoneWorld("hips"), chest = _fig.BoneWorld("chest"), neck = _fig.BoneWorld("neck");
        var torso = (hips - neck).Normalized();
        var back = _fig.GlobalBasis.Z.Normalized();   // he faces -z
        bool lying = Mathf.Abs(torso.Y) < 0.5f;
        float ground = Mathf.Min(_fig.GlobalPosition.Y, hips.Y - 0.13f);
        float sw = _s is S.Roam or S.Home ? 1 : 0;
        // the tail: out of the base of the spine, down and back, the rest of it lying along the floor, swaying
        var dir = lying ? torso : (torso * 0.55f + back).Normalized();
        var side = _fig.GlobalBasis.X.Normalized();
        var p = hips + dir * 0.08f + (lying ? Vector3.Zero : back * 0.06f);
        float seg = 0.13f;
        for (int i = 0; i < TailN; i++)
        {
            float r = Mathf.Lerp(0.085f, 0.012f, (i + 1f) / TailN);
            var dd = (dir + Vector3.Down * 0.35f * (lying ? 0 : 1) + side * Mathf.Sin(_clock * 0.06f - i * 0.55f) * 0.25f * sw * (i / (float)TailN)).Normalized();
            var q = p + dd * seg;
            if (q.Y < ground + r) q.Y = ground + r;
            Between(_tail[i], p, q);
            p = q;
            dir = ((q - p).LengthSquared() > 0 ? dir : dir);
        }
        // the ridge: spines from the back of the head down to the hips, standing out from his back
        var bodyBack = lying ? Vector3.Down : back;
        for (int i = 0; i < _ridge.Count; i++)
        {
            float u = i / (float)(_ridge.Count - 1);
            var at = u < 0.5f ? neck.Lerp(chest, u * 2) : chest.Lerp(hips, (u - 0.5f) * 2);
            var m = _ridge[i];
            m.Visible = !lying;
            m.GlobalBasis = new Basis(new Quaternion(Vector3.Up, (bodyBack + Vector3.Up * 0.35f).Normalized()));
            m.GlobalPosition = at + bodyBack * (0.12f + 0.03f * Mathf.Sin(Mathf.Pi * u));
        }
        // the claws: on from each fingertip, the way the last joint points
        foreach (var c in _claws)
        {
            string b = (string)c.GetMeta(Sn.Of("bone"));
            var tip = _fig.BoneWorld(b);
            var prev = _fig.BoneWorld(b.Replace("_03", "_02"));
            var d = (tip - prev);
            if (d.LengthSquared() < 1e-6f) continue;
            d = d.Normalized();
            c.GlobalBasis = new Basis(new Quaternion(Vector3.Up, (d + Vector3.Down * 0.4f).Normalized()));
            c.GlobalPosition = tip + d * 0.035f;
        }
    }

    // ---------------------------------------------------------------- the spit (user 2026-12-17: an animation, modelled)

    float _spitT = -1, _gait;
    AnnexWorld.Prey _spitAt;
    bool _spitGone;
    readonly List<Glob> _globs = new();
    readonly List<(MeshInstance3D m, float t)> _pools = new();
    sealed class Glob { public MeshInstance3D M = null!; public Vector3 From, To; public float T, Dur; public AnnexWorld.Prey P; public float DropT; }
    static StandardMaterial3D? _acidMat;
    static StandardMaterial3D AcidMat => _acidMat ??= new StandardMaterial3D
    {
        AlbedoColor = new Color(0.62f, 0.9f, 0.22f, 0.82f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.08f,
        MetallicSpecular = 0.9f, EmissionEnabled = true, Emission = new Color(0.2f, 0.35f, 0.04f), EmissionEnergyMultiplier = 0.6f,
    };
    const float SpitDur = 70 * 1.0f, SpitAt = 70 * 0.55f;

    Vector3 PreyPos(AnnexWorld.Prey p) => _evAim is { } ea ? ea : p.Npc is { } h && GodotObject.IsInstanceValid(h) ? h.GlobalPosition + Vector3.Up * 1.1f
        : p.Npc == null ? Player.Camera.GlobalPosition + Vector3.Down * 0.25f : p.At + Vector3.Up * 0.6f;

    /// <summary>It stops, turns on you and rears back, its throat working; then the head snaps forward and it spits.</summary>
    void StartSpit(AnnexWorld.Prey p)
    {
        if (Wall(Mouth, PreyPos(p)) != null) return;   // (it asked a metre above both heads: over desks, and through the tops of walls)
        _spitAt = p; _spitT = 0; _spitGone = false;
        Sfx.Play3D(_fig, AnnexMesh.AssetPath("spitwind088.wav"), 10, 0.9f);
        if (Log) GD.Print("[088] winds up to spit");
    }

    Vector3 Mouth => _fig.BoneWorld("head") + Vector3.Up * 0.02f - _fig.GlobalBasis.Z.Normalized() * 0.16f;
    /// <summary>What's solid between two points (walls, doors, glass): where, and which way it faces.</summary>
    (Vector3 at, Vector3 n)? Wall(Vector3 from, Vector3 to)
    {
        if (from.DistanceSquaredTo(to) < 1e-8f) return null; using var hit = A.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(from, to, 1 | DoorNode.DoorLayer));
        return hit.Count == 0 ? null : ((Vector3)hit["position"], (Vector3)hit["normal"]);
    }

    void SpitTick(float ft)
    {
        _spitT += ft;
        float u = _spitT / SpitDur;
        // face the target
        var tp = PreyPos(_spitAt);
        var to = tp - _fig.GlobalPosition; to.Y = 0;
        if (to.LengthSquared() > 1e-4f) _fig.GlobalRotation = new Vector3(0, Mathf.LerpAngle(_fig.GlobalRotation.Y, Mathf.Atan2(-to.X, -to.Z), 0.15f * ft), 0);
        _fig.SetFrame(800);
        // rear back (0 -> 0.5), snap forward (0.5 -> 0.6), hold, recover
        float back = u < 0.5f ? Mathf.SmoothStep(0, 1, u / 0.5f) : u < 0.6f ? Mathf.Lerp(1, -1, (u - 0.5f) / 0.1f) : Mathf.Lerp(-1, 0, Mathf.Clamp((u - 0.7f) / 0.3f, 0, 1));
        Carriage(0, 0.6f, back);
        if (!_spitGone && _spitT >= SpitAt) { _spitGone = true; Launch(); }
        if (_spitT >= SpitDur) _spitT = -1;
    }

    /// <summary>The hunched reptile carriage over whatever frame the body is at: phase drives the trunk's sway, k how
    /// low it carries itself, rear (null when walking) the spit: +1 reared back, -1 head thrust out.</summary>
    void Carriage(float phase, float k, float? rear)
    {
        if (!GodotObject.IsInstanceValid(_fig) || _fig.Sk == null) return;
        var b = _fig.GlobalBasis;
        Vector3 fwd = -b.Z.Normalized(), up = Vector3.Up, side = b.X.Normalized();
        float sway = Mathf.Sin(phase) * 0.14f * k;
        float r = rear ?? 0;
        _fig.AimWorld(new[] { "spine" }, new[] { "chest" }, up + fwd * (0.65f * k - 0.45f * r) + side * sway);
        _fig.AimWorld(new[] { "chest" }, new[] { "neck" }, up + fwd * (1.05f * k - 0.9f * r) - side * sway * 0.6f);
        _fig.AimWorld(new[] { "neck" }, new[] { "head" }, up * (0.3f + 0.6f * Mathf.Max(0, r)) + fwd * (1.3f - 0.9f * r) + side * Mathf.Sin(phase * 2) * 0.06f);
    }

    void Launch()
    {
        var mouth = Mouth; if (Wall(_fig.GlobalPosition + Vector3.Up * 1.3f, mouth) is { } near) mouth = near.at + near.n * 0.06f;   // (its face against a wall)
        var to = PreyPos(_spitAt);
        Sfx.Play3D(_fig, AnnexMesh.AssetPath("spit088.wav"), 12, 1f);
        var g = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.055f, Height = 0.11f, RadialSegments = 12, Rings = 6 }, MaterialOverride = AcidMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Root.GetParent().AddChild(g); Sent(g);
        g.GlobalPosition = mouth;
        _globs.Add(new Glob { M = g, From = mouth, To = to, T = 0, Dur = Mathf.Max(0.12f, mouth.DistanceTo(to) / 13f) * 70, P = _spitAt });
        Fx("spit", mouth.X, mouth.Y, mouth.Z, to.X, to.Y, to.Z, _globs[^1].Dur);
        if (Log) GD.Print($"[088] spits ({mouth.DistanceTo(to):0.0} m)");
    }

    /// <summary>The globs in flight (a shallow arc, stretched along their path, dripping), the pools they leave.</summary>
    void Globs(float ft)
    {
        for (int i = _globs.Count - 1; i >= 0; i--)
        {
            var gl = _globs[i];
            gl.T += ft;
            float u = Mathf.Min(1, gl.T / gl.Dur);
            float arc = gl.From.DistanceTo(gl.To) * 0.08f * 4 * u * (1 - u);
            var pos = gl.From.Lerp(gl.To, u) + Vector3.Up * arc;
            var vel = (gl.To - gl.From).Normalized();
            // a wall, a door or a window in the way: it bursts there (user 2026-12-30: "able to spit thru walls")
            if (Wall(gl.M.GlobalPosition, pos) is { } w)
            {
                gl.M.QueueFree(); _globs.RemoveAt(i); _evAim = null; Splash(w.at + w.n * 0.12f); if (Log) GD.Print($"[088] the spit stops at {w.at:0.0} ({w.at.DistanceTo(gl.To):0.0} m short)"); continue;
            }
            gl.M.GlobalPosition = pos;
            gl.M.GlobalBasis = new Basis(new Quaternion(Vector3.Up, vel)).ScaledLocal(new Vector3(0.8f, 1.9f, 0.8f));
            if ((gl.DropT -= ft) <= 0)
            {
                gl.DropT = 2;
                Drop(pos);
            }
            if (u < 1) continue;
            gl.M.QueueFree();
            _globs.RemoveAt(i);
            Splash(gl.To);
            Hit(gl.P); _evAim = null;
        }
        for (int i = _pools.Count - 1; i >= 0; i--)
        {
            var (m, t) = _pools[i];
            t -= ft;
            if (t <= 0 || !GodotObject.IsInstanceValid(m)) { if (GodotObject.IsInstanceValid(m)) m.QueueFree(); _pools.RemoveAt(i); continue; }
            ((StandardMaterial3D)m.MaterialOverride).AlbedoColor = new Color(1, 1, 1, Mathf.Min(1, t / (70 * 6)));
            _pools[i] = (m, t);
        }
    }

    /// <summary>Where it lands: a caustic splat on the floor below, frothing, with a puff of acrid smoke.</summary>
    void Splash(Vector3 at)
    {
        float y = AnnexWorld.Floor(A, at);
        var pool = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(0.7f, 0.7f) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath("acid088.png")), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.1f, EmissionEnabled = true, Emission = new Color(0.12f, 0.2f, 0.02f) },
        };
        Root.GetParent().AddChild(pool); Sent(pool);
        pool.GlobalPosition = new Vector3(at.X, y + 0.006f + 0.001f * (_pools.Count % 5), at.Z);
        pool.RotateY(Rnd(0, Mathf.Tau));
        _pools.Add((pool, 70 * 30));
        while (_pools.Count > 12) { _pools[0].m.QueueFree(); _pools.RemoveAt(0); }
        Fx("smoke", at.X, y + 0.2f, at.Z);
        Sound("SFX\\General\\Hiss.ogg", L(new Vector3(at.X, y + 0.2f, at.Z)), 8, 0.8f);
    }

    /// <summary>The drops and puffs of smoke, on every machine.</summary>
    void Sprays(float ft)
    {
        for (int i = _sprays.Count - 1; i >= 0; i--)
        {
            var (m, t) = _sprays[i];
            t -= ft;
            if (t <= 0 || !GodotObject.IsInstanceValid(m)) { if (GodotObject.IsInstanceValid(m)) m.QueueFree(); _sprays.RemoveAt(i); continue; }
            if (m.MaterialOverride == AcidMat) m.GlobalPosition += Vector3.Down * 0.03f * ft;   // drops falling
            else if (m.MaterialOverride is StandardMaterial3D sm) { var c = sm.AlbedoColor; sm.AlbedoColor = c with { A = 0.3f * t / 40 }; m.Scale = Vector3.One * (1 + (40 - t) / 25f); }
            _sprays[i] = (m, t);
        }
    }
    // (a joined player's machine: the glob comes from the host, its drops are thrown here along the same arc)
    readonly List<(Vector3 from, Vector3 to, float t, float dur)> _drips = new();
    public override void JoinerTick(float dt)
    {
        float ft = dt * 70; Sprays(ft);
        for (int i = _drips.Count - 1; i >= 0; i--)
        {
            var (from, to, t, dur) = _drips[i]; float u = t / dur;
            Vector3 On(float v) => from.Lerp(to, v) + Vector3.Up * from.DistanceTo(to) * 0.32f * v * (1 - v); if (Wall(On(u), On(Mathf.Min(1, (t + ft) / dur))) != null) { _drips.RemoveAt(i); continue; }
            if ((int)(t / 2) != (int)((t + ft) / 2)) Drop(On(u));
            if (t + ft >= dur) _drips.RemoveAt(i); else _drips[i] = (from, to, t + ft, dur);
        }
    }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx == "smoke") Smoke(new Vector3(a[0], a[1], a[2]));
        else if (fx == "spit" && ScpcbD.Net.CoopNet.IsClient) _drips.Add((new Vector3(a[0], a[1], a[2]), new Vector3(a[3], a[4], a[5]), 0, a[6]));
        if (Log) GD.Print($"[088] {fx}");
    }
    void Drop(Vector3 pos)
    {
        var dr = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.014f, Height = 0.028f, RadialSegments = 6, Rings = 3 }, MaterialOverride = AcidMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Root.GetParent().AddChild(dr); dr.GlobalPosition = pos; _sprays.Add((dr, 14));
    }
    void Smoke(Vector3 at)
    {
        // (it was one clear ball: soft puffs, 2026-12-30)
        var p = AnnexFx.Steam(Root.GetParent<Node3D>(), Vector3.Zero, new Vector3(0.14f, 0.05f, 0.14f), 12, 0.34f); p.Emitting = false; p.Preprocess = 0; p.OneShot = true; p.Explosiveness = 0.7f; p.Lifetime = 1.7f; p.ScaleAmountMin = 0.35f; p.ScaleAmountMax = 0.75f; p.Gravity = Vector3.Up * 0.35f; p.Color = new Color(0.85f, 0.95f, 0.62f);
        p.GlobalPosition = at; p.Restart(); p.Emitting = true; p.Finished += p.QueueFree;
    }

    /// <summary>The glob hits: whoever it was meant for, if they're still where it landed.</summary>
    void Hit(AnnexWorld.Prey p)
    {
        var at = PreyPos(p);
        if (p.Npc is { } h) { if (GodotObject.IsInstanceValid(h) && !h.IsDead) h.Hurt(28); return; }
        if (Player.Camera.GlobalPosition.DistanceTo(at) > 1.2f) return;   // dodged
        if (Player.WearingHazmat > 0) { Say("A glob of fluid spatters your visor. The plastic clouds and smokes.", 3); Player.Injuries += 0.1f; return; }
        Player.Injuries += 0.55f; Player.CameraShake = 3; Player.HurtBy(DeathKind.Burn, _fig.GlobalPosition);
        Say("It spits. The fluid hits you like boiling fat and keeps eating.", 3);
        if (Player.Injuries > 4.5f) Player.KillAs(DeathKind.Burn, _fig.GlobalPosition, "Dissolved by a caustic secretion from SCP-088.\n\nCause of death: chemical burns over most of the body.");
    }

    // ---------------------------------------------------------------- the neurotoxin

    void Exhale(Vector3 at)
    {
        var m = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 16, Rings = 8 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.75f, 0.35f, 0f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, DisableFog = false } };
        Root.GetParent().AddChild(m); Sent(m);
        m.GlobalPosition = at + Vector3.Up * 1.0f;
        _clouds.Add((m, at, 70 * 25));
        Sfx.Play3D(_fig, "SFX\\General\\Hiss.ogg", 8, 0.5f);
        SayNear(_fig, "It opens its mouth and breathes out a long, sour haze.", 3, 8);
        if (Log) GD.Print("[088] exhales");
    }

    void Clouds(float ft, float dt)
    {
        bool inside = false;
        for (int i = _clouds.Count - 1; i >= 0; i--)
        {
            var (m, at, t) = _clouds[i];
            t -= ft;
            if (t <= 0) { m.QueueFree(); _clouds.RemoveAt(i); continue; }
            float age = 70 * 25 - t, r = Mathf.Min(3.2f, 0.8f + age / 70 * 0.9f);
            m.Scale = Vector3.One * r;
            ((StandardMaterial3D)m.MaterialOverride).AlbedoColor = new Color(0.6f, 0.75f, 0.35f, 0.22f * Mathf.Min(1, t / (70 * 6)) * Mathf.Min(1, age / 35));
            _clouds[i] = (m, at, t);
            if (Player.Camera.GlobalPosition.DistanceTo(at + Vector3.Up) < r) inside = true;
            if ((int)(age / 70) != (int)((age - ft) / 70))   // once a second (checked first: the NPC loop was every tick)
                foreach (var h in NpcHuman.All)
                    if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible && h.GlobalPosition.DistanceTo(at) < r) h.Hurt(4, false);
        }
        if (!inside) { _gassed = false; return; }
        if (Player.WearingGasMask > 0 || Player.WearingHazmat > 0) return;
        Player.Stamina = Mathf.Min(Player.Stamina, 15);
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 420);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 0.6f);
        if (!_gassed) { _gassed = true; Say("The haze tastes of metal. Your legs go heavy and the edges of everything smear.", 4); }
    }

    // ---------------------------------------------------------------- the player's mutation

    void Infection(float dt)
    {
        if (_infect <= 0) return;
        if (Player.KillTimer < 0) return;
        float was = _infect;
        _infect = Mathf.Min(100, _infect + dt * 100f / 240f);   // about four minutes from the first touch
        A.Ui.Tint(new Color(0.25f, 0.55f, 0.12f, Mathf.Clamp((_infect - 20) / 80f, 0, 1) * 0.28f));
        if (was < 30 && _infect >= 30) Say("The skin on your arm has gone dry and grey-green, in small hard plates.", 5);
        if (was < 60 && _infect >= 60) Say("Plates down your neck now. You keep thinking about it - where it is, whether it's safe.", 5);
        if (was < 80 && _infect >= 80) Say("You need to be with it. Someone has to protect it.", 5);
        // past 80%: walking away from it is wading through mud
        if (_infect >= 80 && Awake && GodotObject.IsInstanceValid(_fig))
        {
            var to = (_fig.GlobalPosition - Player.GlobalPosition) with { Y = 0 };
            var v = Player.Velocity with { Y = 0 };
            if (v.LengthSquared() > 0.04f && to.LengthSquared() > 4 && v.Normalized().Dot(to.Normalized()) < -0.2f)
            {
                AnnexEffects.SpeedThisTick(0.3f);
                if ((_sayT -= dt) <= 0) { _sayT = 20; Say("Every step away from it is wrong. Your legs know it.", 3); }
            }
        }
        if (_infect >= 100)
            Player.KillAs(DeathKind.Zombie, null, "Subject turned by SCP-088's mutagenic compound.\n\nRecovered later curled at SCP-088's feet, skin fully scaled, attacking the recovery team with its bare hands. Neutralised.");
    }

    // ---------------------------------------------------------------- re-containment

    /// <summary>Somewhere cold enough to slow it: SCP-009's room, SCP-008's chamber, the gates.</summary>
    bool ColdAt(Vector3 at)
    {
        if (_coldTest) return true;
        var r = A.Facility.RoomAt(at);
        if (r != null && r.Template.Name is "room008" or "gatea" or "gateaentrance" or "exit1") return true;
        foreach (var m in A.Modules)
            if (m.Number == "009" && m.InsideLocal(m.L(at))) return true;
        return false;
    }

    void StartSettle(Vector3 at, bool home = false)
    {
        _s = S.Settling; _stateT = 0; _frame = 682;
        if (!home)
        {
            _restAt = at with { Y = AnnexWorld.Floor(A, at) + 0.5f }; _restYaw = _fig.Rotation.Y;
            SayNear(_fig, "It slows in the cold, every movement thick and late. Its followers start dragging things together around it.", 6, 14);
        }
        else SayNear(_fig, "It climbs back onto the plinth and lies down in the cold, the way it was.", 5, 12);
        if (Log) GD.Print($"[088] settling {(home ? "at home" : "in the cold")}");
    }

    void Settle(float ft)
    {
        _stateT += ft;
        bool home = L(_restAt).DistanceTo(_restLocal) < 0.1f;
        // away from home: the converts build the bier first
        if (!home && _stateT > 70 * 6 && _stateT - ft <= 70 * 6)
        {
            Bier();
            foreach (var z in _converts) if (GodotObject.IsInstanceValid(z)) z.Passive = true;
        }
        if (_stateT < 70 * 6) { _fig.SetFrame(778 + (_stateT * 0.1f) % 148); return; }
        // lie down: the rising run backwards
        _frame = Mathf.Max(155, _frame - 2f * ft);
        _fig.SetFrame(_frame);
        _fig.GlobalPosition = _fig.GlobalPosition.Lerp(_restAt, 0.05f * ft);
        _fig.Rotation = new Vector3(0, Mathf.LerpAngle(_fig.Rotation.Y, _restYaw, 0.05f * ft), 0);
        if (_frame <= 155)
        {
            _fig.GlobalPosition = _restAt;
            _s = home ? S.Dormant : S.Hibernating;
            _body.CollisionLayer = 0;
            if (home) _temp = Mathf.Min(_temp, Wake - 1.5f);
            if (Log) GD.Print($"[088] {(home ? "dormant at home" : "hibernating in a new cell")} at local {L(_restAt):0.0}");
        }
    }

    static readonly System.Globalization.CultureInfo Ci = System.Globalization.CultureInfo.InvariantCulture;
    bool _bier;   // its followers have built it a place to lie, away from home
    /// <summary>Up, or asleep somewhere else, it comes back where it was (user 2026-12-26: every load had it back in its case),
    /// with the room's temperature, the breaker, and its converts behind it.</summary>
    public override void SaveLive(Dictionary<string, string> into)
    {
        var at = _fig.GlobalPosition;
        into["Annex088.s"] = string.Create(Ci, $"{_s};{_clock:0};{_temp:0.###};{(_breakerOn ? 1 : 0)};{(_tripped ? 1 : 0)};{(_case.Visible ? 0 : 1)};{at.X:0.###};{at.Y:0.###};{at.Z:0.###};{_fig.Rotation.Y:0.###};{_restAt.X:0.###};{_restAt.Y:0.###};{_restAt.Z:0.###};{_restYaw:0.###};{_coldT:0};{(_bier ? 1 : 0)}");
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex088.s", out var t) || t.Split(';') is not { Length: 16 } f || !System.Enum.TryParse(f[0], out S st)) return;
        float N(int i) => float.Parse(f[i], Ci);
        _clock = N(1); _temp = N(2); _breakerOn = N(3) == 1; _tripped = N(4) == 1;
        if (N(5) == 1) { _case.Visible = false; RemoveCaseCollider(); }
        _s = S.Dormant;
        if (st == S.Dormant) return;
        bool home = L(new Vector3(N(10), N(11), N(12))).DistanceTo(_restLocal) < 0.1f;
        if (_fig.GetParent() == Root) { Root.RemoveChild(_fig); Root.GetParent().AddChild(_fig); }
        if (st == S.Hibernating)
        {
            _s = st; _restAt = new Vector3(N(10), N(11), N(12)); _restYaw = N(13);
            _fig.GlobalPosition = _restAt; _fig.Rotation = new Vector3(0, _restYaw, 0); _fig.SetFrame(155);
            if (N(15) == 1) Bier();
        }
        else
        {
            _s = st == S.Home || st == S.Settling && home ? S.Home : S.Roam;   // (lying down when it was saved: it does that again)
            _coldT = N(14);
            var at = new Vector3(N(6), N(7), N(8)); if (st is S.Rising) at = W(PlinthAt + new Vector3(0, 0, -1.6f)); if (st is S.Rising or S.Settling) at.Y = AnnexWorld.Floor(A, at);
            _fig.GlobalPosition = at; _fig.Rotation = new Vector3(0, N(9), 0);
            _goal = at; _body.CollisionLayer = 8; _frame = 778;
        }
        if (Log) GD.Print($"[088] loaded: {Describe()}");
    }
    /// <summary>Its converts are saved with the facility's people: they follow it again.</summary>
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items)
    {
        foreach (var z in Root.GetTree().Root.FindChildren("*", "CharacterBody3D", true, false).OfType<NpcZombie>())
            if (!z.IsQueuedForDeletion() && !z.IsDead && z.Name.ToString().Contains("088-1") && !_converts.Contains(z)) { Lead(z); if (_s == S.Hibernating) z.Passive = true; }
    }
    void Lead(NpcZombie z)
    {
        z.Tint = new Color(0.55f, 0.75f, 0.42f); z.Stoop = 0.88f; z.ApplyTint();
        z.Leader = () => GodotObject.IsInstanceValid(_fig) && _s != S.Dormant
            ? (new Vector3(_fig.GlobalPosition.X / K, _fig.GlobalPosition.Y / K + 0.3f, -_fig.GlobalPosition.Z / K), _s == S.Roam ? (Node?)_prey?.Npc ?? (_prey != null ? Player : null) : null)
            : null;
        _converts.Add(z);
    }
    void Bier()
    {
        _bier = true;
        var p = Model("pedestal088", L(_restAt with { Y = _restAt.Y - 0.5f }), Mathf.RadToDeg(_restYaw) - RootYawDeg);
        var g = p.GlobalTransform; p.GetParent().RemoveChild(p); Root.GetParent().AddChild(p); p.GlobalTransform = g; Sent(p);
    }

    public override bool CanBreach => _s == S.Dormant;
    public override bool ForceBreach()
    {
        if (!CanBreach) return false;
        _breakerOn = false; _tripped = true; _temp = Wake;
        return true;
    }

    public override void Test(string arg)
    {
        var parts = arg.Split(':');
        if (arg == "state") { GD.Print($"[cross] 088 state: {Describe()} world {_fig.GlobalPosition:0.0} converts {_converts.Count}"); return; }
        switch (parts[0])
        {
            case "trip": _tripAt = _clock + 1; break;
            case "wake": _breakerOn = false; _tripped = true; _temp = Wake - 0.01f; Player.Teleport(W(new Vector3(0, 0.05f, AirZ + 1.2f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
            case "reset": _breakerOn = false; _tripped = true; Player.Teleport(W(new Vector3(1.55f, 0.05f, AirZ - 1.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); ResetBreaker(); break;
            case "convert":   // awake, with a D-class in front of it
                _breakerOn = false; _tripped = true; _temp = Wake;
                Human(NpcHuman.Kind.ClassD, PlinthAt + new Vector3(0, 0.2f, -2.4f), 0, "D-test");
                Player.Teleport(W(new Vector3(-3.5f, 0.05f, 1.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
                break;
            case "take": if (NpcHuman.All.FirstOrDefault(h => h.Autonomous && !h.IsDead && h.Pack.Count > 0) is { } tk) { GD.Print($"[088] takes {tk.Name}, carrying {tk.Pack.Count}"); Convert(tk); GD.Print($"[088] {tk.Name}: vanished {tk.Vanished}, dead {tk.IsDead}, pack {tk.Pack.Count}, alive Class-D {Population.Alive(HumanRole.ClassD)}"); } break;   // one of the facility's own people
            case "infect": _infect = parts.Length > 1 ? float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 79; break;
            case "home": _breakerOn = false; _tripped = true; _temp = Wake; _homeTest = 70 * 12; Player.Teleport(W(new Vector3(-3.5f, 0.05f, 1.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
            case "cold": _breakerOn = false; _tripped = true; _temp = Wake; _coldTest = true; break;
            case "gas": _breakerOn = false; _tripped = true; _temp = Wake; _gasT = 70 * 8; Player.Teleport(W(new Vector3(0, 0.05f, AirZ + 1.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
        }
        GD.Print($"[088] test {arg}: {Describe()}");
    }
    float _homeTest;

    public override string Describe() => $"{_s} temp {_temp:0.00} breaker {(_breakerOn ? "on" : "OFF")} power {DoorNode.RemoteDoorOn} trip {(_tripped ? "done" : $"{(_tripAt - _clock) / 70:0}s")} at {L(_fig.GlobalPosition):0.0} prey {(_prey?.Npc?.Name ?? (_prey != null ? "player" : "-"))} converts {_converts.Count} melted {_melted.Count} clouds {_clouds.Count} infect {_infect:0} cold {_coldT / 70:0} gassed {_gassed} speed {Player.SpeedMult:0.00} dead {Player.KillTimer < 0}";

    const string DocText = @"Item #: SCP-088

Object Class: Safe

Special Containment Procedures: SCP-088 is kept sealed in an airtight transparent acrylic case. The temperature of its room is not to exceed 15 degrees Celsius; the chillers are on a dedicated breaker and must be checked each shift. Rooms housing SCP-088 are built of durable plastics, rubber and ceramics only. Entry requires full hazardous-material protection. Any staff member showing signs of skin change is to be isolated, examined, and if confirmed, reassigned to D-class.

Description: SCP-088 is a humanoid with reptilian features, apparently mummified in a languid, reclining posture. It is not dead but hibernating, and is estimated to be around six thousand years old. It was recovered alongside the mummified remains of twenty-three beings of similar build, believed to have once been human.

When active, SCP-088 secretes several compounds from its mouth and hands: a caustic fluid that dissolves most minerals and metals; neurotoxins, as a liquid and as a gas; and a mutagen. Personnel exposed to the mutagen undergo a painful change and come to share SCP-088's features. Those most heavily exposed changed fastest, and acted to protect SCP-088 at the cost of their own lives.

SCP-088 has breached containment twice. On the second occasion it was contained by isolating it and lowering the temperature until it returned to hibernation. Mutated personnel were neutralised.

NOTE (Site maintenance): the cold room breaker has tripped on two surges this year. If it trips, RESET IT. Do not wait for the morning shift.";

    const string ClippingText = @"LOS ANGELES TIMES - January 29, 1934

LOST CITY UNDER LOS ANGELES?

A mining engineer, G. W. S█████, says his radio-detector has traced a maze of tunnels and vaults deep beneath the downtown hills - the city, he claims, of a lost race of 'lizard people' who fled underground thousands of years ago from a great catastrophe.

S█████ has sunk a shaft on Fort Moore Hill and says he has reached a depth of 250 feet. City officials have given permission for the dig to continue on the understanding that the city is to receive a share of any treasure found.

[Clipped and filed. Margin, in pencil: 'Smaller than he said. But it was there.']";

    const string RubbingText = @"DOCUMENT 088-14 - charcoal rubbing, rock wall of the unfinished tunnel (partial translation)

...we went down from the burning (?) and the cold kept us...
...the king sleeps and the cold keeps him; he does not die...
...those he touches are his people; they will build him a place to lie wherever he lies down...
...when the warm comes back he will rise and walk to those above, and touch them, and they will be...
...keep the king cold. keep the king cold. keep the [remainder not carved]

[Translator's note: the last line is repeated eleven times, each repetition shallower, as if the carver's tools - or hands - were failing.]";
}
