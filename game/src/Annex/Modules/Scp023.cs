using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-023 "Black Shuck" (Pig_catapult; image Escape from Site 19, edits JackalRelated). As the
/// procedures have it: a walled-off crossroads of two corridors, at least 3 m clear each way from
/// the 5 x 5 m unit in the middle; the real door and false doors at the other three ends; a camera
/// over every door and no monitor anywhere near (Incident 023-27). The dog lies in the middle,
/// hard rubber spheres in its eye sockets.
/// The breach shook one insert loose. Not long after someone comes near, the other drops out: it
/// gets up and walks straight through the wall towards the nearest crossroads (the map's four-way
/// rooms), burning a way through, and goes from one to another after that. Whatever is in its
/// path burns (the player too).
/// Meeting its eyes while it faces you - or seeing them on a security monitor's live feed -
/// curses you: some minutes later (the article's year, compressed) it's even odds. Either you
/// burn from the inside and drop, the body untouched outside and packed with ash, or nothing
/// happens - and if D-9341 gets out, the ending notes someone in the family found dead that way.
/// SCP-006 lifts it; SCP-500 does not.
/// </summary>
public sealed partial class Scp023 : AnnexModule
{
    public override string Number => "023";
    public override Node3D? Prowler => _dog;
    public override string Title => "Black Shuck";
    public override string Zone => "HCZ";
    public override float Width => 13f;
    public override float Depth => 13f;
    // Euclid (Keter pending, Addendum 023-003); no level in the article: Euclid, Level 3
    public override int EntranceKey => 3;

    const float H = 3.2f, Arm = 1.7f, Unit = 2.5f;
    static float Cz => 6.5f;

    // the dog
    Node3D _dog = null!, _body = null!, _head = null!, _tail = null!;
    readonly Node3D[] _legs = new Node3D[4];
    readonly MeshInstance3D[] _inserts = new MeshInstance3D[2];
    OmniLight3D _glow = null!;
    AudioStreamPlayer3D? _breath, _hiss;
    float _lie = 1, _phase, _headYaw;
    int _insertsOut = 1;            // the breach shook one loose
    bool _started, _loose;
    float _riseT;
    // roaming
    readonly List<RoomInstance> _cross = new();
    RoomInstance? _at, _prev;
    Vector3 _from, _to;
    float _travel, _len, _restT;
    Vector3 _lastScorch, _lastWallProbe, _lastMark;
    float _inWallT, _gaitDemo = -1;
    bool _moving;
    // the curse
    float _contact, _curseT, _curseLen, _fast = 1;
    bool _peek;
    bool _cursed, _family;
    int _warned;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0 || System.Array.IndexOf(CmdArgs.All, "--log023") >= 0;

    public override float? PhotoFov => 60;
    public override (Vector3 eye, Vector3 at) Photo => System.Environment.GetEnvironmentVariable("A23CLOSE") == "1" ? (new Vector3(-2.4f, -0.6f, Cz - 1.3f), new Vector3(-0.6f, 0.6f, Cz)) : (new Vector3(0.4f, 0, 1.2f), new Vector3(0, 0.6f, Cz));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);

        // the crossroads: four corner blocks leave two crossing corridors 3.4 m wide and the 5 x 5 m unit
        // where they meet (each block an L of two boxes; the boxes overlap rather than share faces)
        foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                float zNear = Cz + sz * Arm, zUnit = Cz + sz * Unit, zEdge = sz < 0 ? 0.1f : Depth + 0.1f;
                Block(sx * Unit, sx * (hw + 0.1f), zNear, zEdge, wall, 0);
                Block(sx * Arm, sx * (Unit + 0.05f), zUnit, zEdge + sz * 0.03f, wall, 0.03f);
            }

        // false doors at three ends: a real door in a real wall, with a metre of nothing behind it
        float nz = Depth - 1.3f, ex = hw - 1.0f;
        Partition(new Vector3(-Arm, 0, nz), new Vector3(Arm, 0, nz), H, wall, new AnnexKit.Hole(Arm - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, nz), 0, locked: true);
        Partition(new Vector3(ex, 0, Cz - Arm), new Vector3(ex, 0, Cz + Arm), H, wall, new AnnexKit.Hole(Arm - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(ex, 0, Cz), 90, locked: true);
        Partition(new Vector3(-ex, 0, Cz - Arm), new Vector3(-ex, 0, Cz + Arm), H, wall, new AnnexKit.Hole(Arm - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(-ex, 0, Cz), 90, locked: true);

        // a camera over every door, on the ceiling, looking at the unit
        Cam(new Vector3(0, H + CamFlush, WallT + 0.55f), 180);
        Cam(new Vector3(0, H + CamFlush, nz - 0.55f), 0);
        Cam(new Vector3(ex - 0.55f, H + CamFlush, Cz), 90);
        Cam(new Vector3(-ex + 0.55f, H + CamFlush, Cz), 270);

        Kit.Light(new Vector3(0, H - 0.15f, Cz), new Color(1f, 0.95f, 0.88f), 0.9f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(1f, 0.95f, 0.88f), 0.6f, 5, false);
        Kit.Light(new Vector3(0, H - 0.15f, nz - 1.2f), new Color(1f, 0.95f, 0.88f), 0.5f, 4, false);
        Kit.Light(new Vector3(ex - 1.2f, H - 0.15f, Cz), new Color(1f, 0.95f, 0.88f), 0.5f, 4, false);
        Kit.Light(new Vector3(-ex + 1.2f, H - 0.15f, Cz), new Color(1f, 0.95f, 0.88f), 0.5f, 4, false);
        // the unit marked out on the floor
        var stripe = AnnexMesh.Solid(new Color(0.75f, 0.62f, 0.12f), 0.9f);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(s * (Unit - 0.05f), 0.003f, Cz), new Vector3(0.1f, 0.006f, Unit * 2), stripe, 1f, false);
            Kit.Box(new Vector3(0, 0.004f, Cz + s * (Unit - 0.05f)), new Vector3(Unit * 2 - 0.22f, 0.006f, 0.1f), stripe, 1f, false);
        }
        Kit.Plate("SCP-023\nDO NOT LOOK INTO\nTHE EYE SOCKETS", new Vector3(Arm - 0.004f - 0.001f, 1.7f, 2.0f), -90, 0.6f, AnnexPlates.Style.Danger);
        Kit.Plate("NO MONITORS, SCREENS OR\nREFLECTIVE SURFACES\nWITHIN 30 m", new Vector3(-Arm + 0.005f, 1.7f, 2.0f), 90, 0.6f, AnnexPlates.Style.Caution);
        // the insert crate by the door, and the papers on it
        Kit.Prop("GFX\\map\\Props\\crate2.x", new Vector3(1.05f, 0, 0.95f), 8, 1.5f, true);
        Doc("Document SCP-023", DocText, new Vector3(1.03f, 0.42f, 0.93f));
        Doc("023 Insert Log", InsertLog, new Vector3(-1.2f, 0.02f, 0.75f));
        // the first insert, where it rolled
        Kit.Sphere(new Vector3(1.3f, 0.06f, Cz + 1.9f), 0.06f, AnnexMesh.Solid(new Color(0.16f, 0.15f, 0.15f), 0.95f));

        // the curse on the HUD (user 2026-12-16): two burning coals; the blue line round it is how far the year has run
        AnnexEffects.Debuffs.Add(() => _cursed ? ("coals", "Burning coals", _curseLen > 0 && _curseT / _curseLen > 0.5f, _curseLen > 0 ? Mathf.Clamp(_curseT / _curseLen, 0, 1) : -1) : null);
        // SCP-006 lifts it (SCP-500 doesn't: no disease to cure)
        AnnexEffects.CuredAll += () =>
        {
            if (!_cursed) return;
            _cursed = false; _curseT = 0;
            GD.Print("[023] SCP-006 lifted the curse");
            AnnexModule.Say("The heat behind your eyes goes out like a candle. You can't see the coals any more.", 6);
        };
        BuildDog();
        _dog.Position = new Vector3(0, 0, Cz);
        _dog.RotationDegrees = new Vector3(0, 90, 0); // lying across the way in, head to the west door
        Pose(0);
    }

    void Block(float x0, float x1, float z0, float z1, Material mat, float grow)
    {
        // grow: the second box of an L reaches a little further into floor, ceiling and wall (hidden faces apart)
        float a = Mathf.Min(x0, x1), b = Mathf.Max(x0, x1), c = Mathf.Min(z0, z1), d = Mathf.Max(z0, z1);
        Kit.Box(new Vector3((a + b) / 2, H / 2, (c + d) / 2), new Vector3(b - a, H + 0.1f + grow * 2, d - c), mat, 2f, true);
    }

    void Cam(Vector3 at, float yaw)
    {
        var cam = SecurityCam.Create(Vector3.Zero, yaw, 25, 0);
        Root.AddChild(cam);
        cam.Position = at;
        cam.Player = Player;
    }

    // ---------------------------------------------------------------- the dog

    // (user 2026-12-11: "needs better modeling and a better walking animation") a huge shaggy black hound: deep
    // chest, tucked waist, a mane of fur tufts over neck and shoulders, a long wolfish head with a hanging jaw and
    // bared teeth, tall ears; jointed legs (hip/shoulder, knee/hock, paw) walking a proper four-beat gait.
    readonly Node3D[] _knees = new Node3D[4];
    Node3D _jaw = null!;

    void BuildDog()
    {
        _dog = new Node3D { Name = "SCP-023" };
        Root.AddChild(_dog);
        // once it's out roaming the crossroads: a red "023" on the S-NAV Ultimate, and people keep away from it
        // (user 2026-12-14: it didn't show up)
        ScpcbD.World.Npcs.NpcHuman.AddThreat(_dog, true, null, () => _loose).Label = "023";
        var fur = AnnexMesh.Solid(new Color(0.05f, 0.047f, 0.045f), 1f);
        var furHi = AnnexMesh.Solid(new Color(0.08f, 0.074f, 0.07f), 1f);
        var mouth = AnnexMesh.Solid(new Color(0.22f, 0.06f, 0.06f), 0.6f);
        var tooth = AnnexMesh.Solid(new Color(0.82f, 0.78f, 0.66f), 0.6f);
        var claw = AnnexMesh.Solid(new Color(0.12f, 0.1f, 0.08f), 0.5f);
        _body = new Node3D(); _dog.AddChild(_body);
        // chest deep and forward, the belly tucking up to narrow hips
        // (user 2026-12-11: "should move like a wolf") a wolf's lines: long, narrow, deep-chested, a level back
        AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.05f, 23, 40, 2.0f), fur, _body, new Vector3(0, -0.02f, -0.32f), null, new Vector3(0.56f, 0.78f, 1.05f));   // chest
        AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.05f, 24, 36, 2.0f), fur, _body, new Vector3(0, 0.08f, 0.3f), null, new Vector3(0.46f, 0.5f, 0.95f));    // loin, tucked up
        AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.04f, 25, 30, 2.0f), fur, _body, new Vector3(0, 0.06f, 0.68f), null, new Vector3(0.48f, 0.52f, 0.46f)); // haunches
        // the mane and ragged fur: tufts over the neck, shoulders and spine, hanging under the chest
        var rng = new RandomNumberGenerator { Seed = 23 };
        // the mane: ragged fur thick over the neck and shoulders, laid back along the body (flat to it, not lumps)
        for (int i = 0; i < 46; i++)
        {
            float z = rng.RandfRange(-0.8f, -0.05f), a = rng.RandfRange(-1.5f, 1.5f);
            var p = new Vector3(Mathf.Sin(a) * 0.25f, Mathf.Cos(a) * 0.33f + 0.02f, z);
            AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.2f, 300 + i, 10, 3f), i % 3 == 0 ? furHi : fur, _body, p, new Vector3(-55 + rng.RandfRange(-10, 10), 0, Mathf.RadToDeg(-a) * 0.7f),
                new Vector3(0.09f, 0.2f, 0.07f) * rng.RandfRange(0.8f, 1.2f));
        }
        for (int i = 0; i < 10; i++)   // a ragged fringe under the chest
            AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.25f, 400 + i, 10, 3f), fur, _body, new Vector3(rng.RandfRange(-0.14f, 0.14f), -0.34f, rng.RandfRange(-0.65f, -0.05f)), new Vector3(-30, 0, rng.RandfRange(-10, 10)), new Vector3(0.07f, 0.14f, 0.07f));
        // legs: a hip/shoulder pivot, the upper leg, a knee/hock pivot, the lower leg and the paw
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            var l = new Node3D(); _dog.AddChild(l); _legs[i] = l;
            AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.1f, 50 + i, 18, 2.4f), fur, l, new Vector3(0, -0.2f, front ? 0 : 0.03f), null, new Vector3(front ? 0.2f : 0.24f, 0.5f, front ? 0.22f : 0.3f)); // shoulder / thigh
            AnnexMesh.Cyl(l, new Vector3(0, -0.3f, 0), 0.06f, 0.3f, fur, null, 10, 0.075f);
            var k = new Node3D { Position = new Vector3(0, -0.45f, 0) }; l.AddChild(k); _knees[i] = k;
            AnnexMesh.Ball(k, Vector3.Zero, 0.06f, fur);
            AnnexMesh.Cyl(k, new Vector3(0, -0.24f, 0), 0.042f, 0.48f, fur, null, 10, 0.055f);
            // the paw: a pad, four toes and claws
            AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.06f, 60 + i, 14), fur, k, new Vector3(0, -0.5f, -0.05f), null, new Vector3(0.14f, 0.08f, 0.18f));
            for (int t = 0; t < 4; t++)
            {
                float tx = (t - 1.5f) * 0.032f;
                AnnexMesh.Ball(k, new Vector3(tx, -0.51f, -0.13f + Mathf.Abs(t - 1.5f) * 0.015f), 0.024f, fur);
                AnnexMesh.Cyl(k, new Vector3(tx, -0.525f, -0.16f + Mathf.Abs(t - 1.5f) * 0.015f), 0.006f, 0.04f, claw, new Vector3(-100, 0, 0), 6, 0.001f);
            }
        }
        // head: the pivot at the top of the neck; a thick maned neck, long skull and muzzle, a hanging jaw
        _head = new Node3D(); _dog.AddChild(_head);
        AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.12f, 77, 28, 2.6f), furHi, _head, new Vector3(0, -0.14f, 0.18f), new Vector3(-35, 0, 0), new Vector3(0.42f, 0.42f, 0.7f)); // neck
        AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.06f, 78, 28, 2.6f), fur, _head, new Vector3(0, 0.07f, -0.2f), null, new Vector3(0.46f, 0.4f, 0.52f));    // skull
        AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.03f, 79, 20), fur, _head, new Vector3(0, 0.0f, -0.52f), new Vector3(6, 0, 0), new Vector3(0.2f, 0.17f, 0.46f)); // muzzle
        foreach (int sx in new[] { -1, 1 }) AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.05f, 81 + sx, 14), fur, _head, new Vector3(sx * 0.1f, 0.13f, -0.36f), null, new Vector3(0.12f, 0.07f, 0.16f)); // brow ridges
        AnnexMesh.Ball(_head, new Vector3(0, 0.03f, -0.76f), 0.045f, AnnexMesh.Solid(new Color(0.01f, 0.01f, 0.01f), 0.35f), new Vector3(1.2f, 0.8f, 1f)); // nose
        _jaw = new Node3D { Position = new Vector3(0, -0.07f, -0.3f), RotationDegrees = new Vector3(14, 0, 0) }; _head.AddChild(_jaw);
        AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.03f, 90, 16), fur, _jaw, new Vector3(0, -0.03f, -0.2f), null, new Vector3(0.16f, 0.07f, 0.4f));
        AnnexMesh.Box(_jaw, new Vector3(0, 0.0f, -0.22f), new Vector3(0.1f, 0.02f, 0.3f), mouth);   // the tongue and gums
        foreach (int sx in new[] { -1, 1 })
        {
            // ears: tall and pointed, laid a little back
            AnnexMesh.Cyl(_head, new Vector3(sx * 0.13f, 0.32f, -0.1f), 0.065f, 0.26f, fur, new Vector3(-20, 0, sx * -16), 8, 0.004f);
            // teeth: upper row on the lip, lower row on the jaw, long canines
            for (int t = 0; t < 4; t++)
            {
                float len = t == 0 ? 0.085f : 0.04f;
                AnnexMesh.Cyl(_head, new Vector3(sx * (0.055f + t * 0.012f), -0.08f - len / 2, -0.68f + t * 0.055f), 0.01f, len, tooth, new Vector3(180, 0, 0), 6, 0.001f);
                AnnexMesh.Cyl(_jaw, new Vector3(sx * (0.05f + t * 0.012f), 0.02f + len / 3, -0.36f + t * 0.055f), 0.009f, len * 0.7f, tooth, null, 6, 0.001f);
            }
        }
        // the eyes: coals in the sockets; the inserts are hard rubber balls set over them
        var ember = AnnexMesh.Solid(new Color(1f, 0.42f, 0.08f), 0.9f, 0, 2.6f);
        var rubber = AnnexMesh.Solid(new Color(0.15f, 0.145f, 0.14f), 0.95f);
        for (int e = 0; e < 2; e++)
        {
            var at = new Vector3(e == 0 ? -0.105f : 0.105f, 0.1f, -0.43f);
            AnnexMesh.Ball(_head, at, 0.042f, ember);
            _inserts[e] = AnnexMesh.Ball(_head, at + new Vector3(0, 0, -0.012f), 0.048f, rubber);
        }
        _inserts[1].Visible = false; // the loose one
        _glow = new OmniLight3D { LightColor = new Color(1f, 0.45f, 0.15f), LightEnergy = 0.35f, OmniRange = 2.2f, Position = new Vector3(0, 0.1f, -0.75f),
            // shadowed: without it the coals' light came through doors and walls when it stood behind one (user 2026-12-16)
            ShadowEnabled = true };
        _head.AddChild(_glow);
        // tail: long, low and ragged
        _tail = new Node3D(); _dog.AddChild(_tail);
        AnnexMesh.Inst(AnnexMesh.Tube(new List<Vector3> { Vector3.Zero, new(0, -0.08f, 0.2f), new(0, -0.24f, 0.38f), new(0, -0.42f, 0.48f), new(0, -0.55f, 0.5f) }, t => 0.07f + 0.05f * Mathf.Sin(t * Mathf.Pi), 8), fur, _tail);
        for (int i = 0; i < 5; i++) AnnexMesh.Inst(AnnexMesh.Blob(0.5f, 0.2f, 500 + i, 10, 3f), furHi, _tail, new Vector3(0, -0.12f - i * 0.1f, 0.26f + i * 0.05f), new Vector3(30, 0, 0), new Vector3(0.11f, 0.16f, 0.1f));
    }

    /// <summary>Lying (_lie 1) to standing (0); phase drives the walk: a four-beat gait (left hind, left fore, right
    /// hind, right fore), each paw planted and pushed back, then lifted with the knee folded and swung forward.</summary>
    void Pose(float speed)
    {
        float lie = _lie;
        float move = Mathf.Clamp(speed * 60, 0, 1);
        // a wolf's walk: an even four-beat, the back level and quiet, the head carried low on the line of the back
        _phase += speed * 5.5f;
        float bob = 0.015f * Mathf.Sin(_phase * 2) * move;
        // lying like a wolf (user 2026-12-11: "a wolf laying pose"): belly down, rolled a little onto one hip, the
        // forelegs stretched out in front, the hind legs folded under to one side, the tail curled round, head up
        _body.Position = new Vector3(0, Mathf.Lerp(0.98f + bob, 0.4f, lie), 0);
        _body.Rotation = new Vector3(0.01f * Mathf.Sin(_phase * 2 + 1) * move, 0, Mathf.Lerp(0.012f * Mathf.Sin(_phase) * move, 0.16f, lie));
        float[] offs = { 0.25f, 0.75f, 0.0f, 0.5f };   // LF, RF, LH, RH
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2; int side = i % 2 == 0 ? -1 : 1;
            float t = Mathf.PosMod(_phase / Mathf.Tau + offs[i], 1f);
            // front: a straight column, the wrist folding back as the paw lifts; hind: thigh down and back to a
            // hock that points backward, the lower leg down and forward to the paw (no human knee)
            float restHip = front ? 0.02f : -0.32f, restKnee = front ? 0f : 0.55f;
            float hip, knee;
            if (t < 0.62f) { float k = t / 0.62f; hip = Mathf.Lerp(0.3f, -0.3f, k); knee = front ? 0 : -0.1f * Mathf.Sin(k * Mathf.Pi); }   // planted, the body passing over it
            else
            {
                float k = (t - 0.62f) / 0.38f;
                hip = Mathf.Lerp(-0.3f, 0.3f, Mathf.SmoothStep(0, 1, k));
                knee = Mathf.Sin(k * Mathf.Pi) * (front ? -1.05f : 0.55f);   // the wrist flicks back / the hock flexes
            }
            hip = restHip + hip * move; knee = restKnee + knee * move;
            // lying: forelegs forward flat; hind legs folded tight, both swung out to the side it rolls onto
            float lieHip = front ? 1.5f : 1.15f, lieKnee = front ? 0.02f : -2.6f;
            float lieSplay = front ? side * 0.05f : 0.75f;   // both hind legs out to the +x side
            _legs[i].Position = new Vector3(Mathf.Lerp(side * (front ? 0.17f : 0.16f), front ? side * 0.13f : 0.12f + side * 0.08f, lie), Mathf.Lerp(front ? 0.95f + bob : 0.93f + bob, front ? 0.12f : 0.22f, lie), front ? -0.55f : 0.6f);
            _legs[i].Rotation = new Vector3(Mathf.Lerp(hip, lieHip, lie), 0, Mathf.Lerp(0, lieSplay, lie));
            _knees[i].Rotation = new Vector3(Mathf.Lerp(knee, lieKnee, lie), 0, 0);
        }
        float headBob = 0.02f * Mathf.Sin(_phase * 2 + 0.6f) * move;
        _head.Position = new Vector3(0, Mathf.Lerp(1.3f + headBob, 0.82f, lie), Mathf.Lerp(-1.02f, -0.92f, lie));
        _head.Rotation = new Vector3(Mathf.Lerp(0.18f * move + 0.04f, 0.05f, lie), Mathf.DegToRad(_headYaw), 0);   // head low, level with the back, as wolves walk
        _jaw.RotationDegrees = new Vector3(Mathf.Lerp(10 + 4 * Mathf.Sin(_phase * 0.7f) * move, 4, lie), 0, 0);
        _tail.Position = new Vector3(Mathf.Lerp(0, 0.12f, lie), Mathf.Lerp(1.12f, 0.45f, lie), 0.88f);
        // walking: carried low and still, a slow sway; lying: curled round along the floor beside the hind legs
        _tail.Rotation = new Vector3(Mathf.Lerp(0.15f, 1.35f, lie), Mathf.Lerp(Mathf.Sin(_phase) * 0.12f * move, 1.2f, lie), 0);
    }

    Vector3 HeadPos => _head.GlobalPosition + _head.GlobalBasis * new Vector3(0, 0.1f, -0.43f);
    Vector3 HeadFwd => (-_head.GlobalBasis.Z).Normalized();
    bool EyesBare => _insertsOut > 0;

    // ---------------------------------------------------------------- tick

    public override void Ridden(Node3D body, float moved, float ft) { _lie = 0; Pose(moved); }
    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) { Pose(0); return; }
        if (_gaitDemo >= 0) { _lie = _gaitDemo; Pose(_gaitDemo > 0 ? 0 : 0.03f * ft); return; }   // test: walk on the spot / lie
        if (!_started && (PlayerInside || DistTo(new Vector3(0, 0, Cz)) < 26)) { _started = true; _riseT = 70 * Rnd(30, 55); if (Log) GD.Print($"[023] someone near: rises in {_riseT / 70:0}s"); }
        if (_started && !_loose && (_riseT -= ft) <= 0) Loose();

        float speed = 0;
        if (_loose) speed = Roam(ft);
        else LookAtPlayer(ft);
        Pose(speed);
        if (_peek && _loose && _dog.GlobalPosition.DistanceTo(W(new Vector3(0, 0, Cz))) > 14) { _peek = false; _contact = -9999; Player.Teleport(W(new Vector3(0.3f, 0, 1.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi + 0.5f); }
        _glow.LightEnergy = 0.2f + _insertsOut * 0.35f + (_moving ? 0.4f : 0);
    }

    public override string[] PerPlayer => new[] { "_cursed", "_curseT", "_curseLen", "_contact", "_warned" };
    public override void PlayerTick(float ft) { if (!Annex.PhotoMode && _gaitDemo < 0) Curse(ft); }   // its eyes and its curse, for each player

    /// <summary>Lying still, the head comes round to whoever's in the room.</summary>
    void LookAtPlayer(float ft)
    {
        var to = Player.GlobalPosition - _dog.GlobalPosition;
        float want = 0;
        if (to.Length() < 12)
        {
            float worldYaw = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
            want = Mathf.Clamp(Mathf.Wrap(worldYaw - Mathf.RadToDeg(_dog.GlobalRotation.Y) + 180, 0, 360) - 180, -75, 75);
        }
        _headYaw += (want - _headYaw) * Mathf.Min(1, 0.012f * ft);
    }

    void Loose(bool quiet = false)
    {
        _loose = true; _insertsOut = 2; _inserts[0].Visible = false;
        if ((Node)Kit.Sphere(L(_dog.GlobalPosition) + new Vector3(-0.7f, 0.06f, 0.5f), 0.06f, AnnexMesh.Solid(new Color(0.16f, 0.15f, 0.15f), 0.95f)) is Node3D ins) Sent(ins);
        // out of the module's node: it walks the whole map
        var g = _dog.GlobalTransform; var world = Root.GetParent();
        Root.RemoveChild(_dog); world.AddChild(_dog); _dog.GlobalTransform = g;
        _breath = LoopOn(_dog, "SFX\\SCP\\106\\Breathing.ogg", 7, -6);
        if (_breath != null) _breath.PitchScale = 0.55f;
        // the crossroads it can go to: four-way rooms in its part of the map
        var here = Facility.Layout.Rooms.OrderBy(r => Units.FromBlitz(r.X, r.Y, r.Z).DistanceTo(Root.GlobalPosition)).FirstOrDefault();
        IEnumerable<RoomInstance> fours = Facility.Layout.Rooms.Where(r => r.Template.Shape == RoomShape.Room4);
        var mine = here == null ? fours : here.Region >= 0 ? fours.Where(r => r.Region == here.Region) : fours.Where(r => r.Zone == here.Zone);
        _cross.AddRange(mine);
        // too few close by: the nearest others too (it walks between zones as it walks through walls)
        foreach (var r in fours.Except(_cross).OrderBy(r => Units.FromBlitz(r.X, r.Y, r.Z).DistanceTo(Root.GlobalPosition)))
        { if (_cross.Count >= 4) break; _cross.Add(r); }
        GD.Print($"[023] the second insert falls out: SCP-023 gets up ({_cross.Count} crossroads it knows)");
        if (!quiet && (PlayerInside || DistTo(L(_dog.GlobalPosition)) < 10)) AnnexModule.Say("Something small and hard drops onto the concrete and rolls. The black dog gets up.", 4);
        NextCrossroads();
        _restT = 70 * 3;
    }

    void NextCrossroads()
    {
        var p = _dog.GlobalPosition;
        var pick = _cross.Where(r => r != _at && r != _prev).OrderBy(r => Units.FromBlitz(r.X, r.Y, r.Z).DistanceTo(p)).Take(_at == null ? 1 : 3).ToList();
        if (pick.Count == 0) pick = _cross.Where(r => r != _at).ToList();
        if (pick.Count == 0) { _moving = false; return; }
        _prev = _at; _at = pick[Rng.Next(pick.Count)];
        _from = p; _to = Units.FromBlitz(_at.X, _at.Y, _at.Z) + new Vector3(Rnd(-0.6f, 0.6f), 0, Rnd(-0.6f, 0.6f));
        _len = new Vector2(_to.X - _from.X, _to.Z - _from.Z).Length(); _travel = 0;
        _lastScorch = p; _lastWallProbe = p;
        if (Log) GD.Print($"[023] heads for {_at.Template.Name} ({_at.GridX},{_at.GridY}), {_len:0} m");
    }

    float Roam(float ft)
    {
        if (_restT > 0)
        {
            _restT -= ft;
            _lie = Mathf.MoveToward(_lie, _moving ? 0 : 1, 0.01f * ft);
            if (!_moving) LookAtPlayer(ft);
            if (_restT <= 0) { _moving = true; if (_at != null && _travel >= _len) NextCrossroads(); }
            if (_hiss != null) _hiss.VolumeDb = -80;
            return 0;
        }
        if (!_moving) return 0;
        _lie = Mathf.MoveToward(_lie, 0, 0.02f * ft);
        _headYaw += (0 - _headYaw) * Mathf.Min(1, 0.05f * ft);
        if (_lie > 0.05f) return 0;
        const float Speed = 1.15f; // m/s
        float step = Speed / 70f * ft * _fast;
        _travel = Mathf.Min(_len, _travel + step);
        float t = _len > 0.01f ? _travel / _len : 1;
        var pos = _from.Lerp(_to, t);
        var dir = (_to - _from) with { Y = 0 };
        if (dir.LengthSquared() > 1e-4f) _dog.Rotation = new Vector3(0, Mathf.Atan2(-dir.X, -dir.Z), 0);
        _dog.GlobalPosition = pos;
        Burn(pos);
        if (_travel >= _len)
        {
            _moving = false; _restT = 70 * Rnd(40, 90);
            if (Log) GD.Print($"[023] lies down in {_at?.Template.Name} for {_restT / 70:0}s");
            return 0;
        }
        return step;
    }

    /// <summary>Its way: scorched floor behind it, burnt-through walls, and anyone standing in it.</summary>
    void Burn(Vector3 pos)
    {
        if (pos.DistanceTo(_lastScorch) > 1.4f)
        {
            _lastScorch = pos;
            Decals.SpawnOnFloor(_dog, 0, pos + new Vector3(Rnd(-0.2f, 0.2f), 0.3f, Rnd(-0.2f, 0.2f)), Rnd(0.4f, 0.55f), 1f);
        }
        // a wall between where it was and where it is: a burn-through mark on each face
        bool inWall = false;
        if (pos.DistanceTo(_lastWallProbe) > 0.25f)
        {
            var space = _dog.GetWorld3D().DirectSpaceState;
            var a = _lastWallProbe + Vector3.Up * 0.9f; var b = pos + Vector3.Up * 0.9f;
            foreach (var (p0, p1) in new[] { (a, b), (b, a) })
            {
                var hit = space.IntersectRay(Ray.Q(p0, p1, 1 | DoorNode.DoorLayer));
                if (hit.Count == 0) continue;
                inWall = true;
                var hp = (Vector3)hit["position"]; var n = ((Vector3)hit["normal"]).Normalized();
                if (Mathf.Abs(n.Y) > 0.5f || hp.DistanceTo(_lastMark) < 0.8f) continue;
                _lastMark = hp;
                var d = Decals.Spawn(_dog.GetParent(), 0, ToBlitz(hp), 0, 0, 0, 0.45f, 0.95f);
                if (d == null) continue;
                var x = Vector3.Up.Cross(n).Normalized(); var y = n.Cross(x);
                d.Rot = new Basis(x, y, n).Rotated(n, Rnd(0, 6.28f));
                d.ApplyScale();
                d.GlobalPosition = hp + n * 0.004f;
                d.Lifetime = 0;
                // on a door leaf: ride with it, or it hangs in the air once the door opens (user 2026-12-14)
                if (hit["collider"].As<Node>() is Node3D leaf && IsDoorPart(leaf)) d.Reparent(leaf, true);
                if (Log) GD.Print($"[023] burnt through a wall at {hp.ToString("0.0")}");
            }
            _lastWallProbe = pos;
        }
        // (user 2026-12-11: "it should also make a scorching sound when it passes thru a wall") a burst as it goes
        // in - the burn and a crackle of sparks - and a loud sizzle held the whole time it's inside the wall
        if (inWall)
        {
            if (_inWallT <= 0)
            {
                Sfx.Play3D(_dog, AnnexMesh.AssetPath("sear023_in.wav"), 16f, 1f);   // a searing burst (user: "a more searing sound")
                if (Log) GD.Print("[023] scorching into a wall");
            }
            _inWallT = 0.6f;
        }
        _inWallT -= 1f / 60f;
        if (_inWallT > 0)
        {
            _hiss ??= LoopOn(_dog, AnnexMesh.AssetPath("sear023.wav"), 16, 3);
            if (_hiss != null) { _hiss.VolumeDb = 3; if (!_hiss.Playing) _hiss.Play(); }
        }
        else if (_hiss != null) _hiss.VolumeDb = Mathf.Max(_hiss.VolumeDb - 1, -80);

        // anything it passes through
        foreach (var h in NpcHuman.All.ToList())
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead) continue;
            var hp = h.GlobalPosition;
            if (Mathf.Abs(hp.Y - pos.Y) > 1.5f || new Vector2(hp.X - pos.X, hp.Z - pos.Z).Length() > 0.95f) continue;
            h.Undying = false;
            h.Die();
            foreach (var mi in h.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) mi.MaterialOverlay = Charred;
            Sfx.Play3D(h, "SFX\\SCP\\294\\burn.ogg", 10);
            NpcHuman.WitnessKill(h, _dog);
            GD.Print($"[023] {h.Name} burned in its path");
        }
        var pp = Player.GlobalPosition;
        if (Player.KillTimer >= 0 && Mathf.Abs(pp.Y - pos.Y) < 1.5f && new Vector2(pp.X - pos.X, pp.Z - pos.Z).Length() < 0.9f)
        {
            Sfx.Play2D(Root, "SFX\\SCP\\294\\burn.ogg");
            Player.KillAs(DeathKind.Burn, null, "Subject D-9341 was found in the path of SCP-023, burned to charcoal from the inside out. The scorch marks ran straight through two walls on either side of the body.");
        }
    }

    static AudioStreamPlayer3D? LoopOn(Node3D on, string cbPath, float rangeBlitz, float db)
    {
        var stream = Sfx.Get(cbPath);
        if (stream == null) return null;
        stream = (AudioStream)stream.Duplicate();
        if (stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        if (stream is AudioStreamWav wav) { wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward; wav.LoopBegin = 0; wav.LoopEnd = (int)(wav.GetLength() * wav.MixRate); }
        var p = new AudioStreamPlayer3D { Stream = stream, MaxDistance = rangeBlitz * K, UnitSize = 2f, VolumeDb = db, Autoplay = true };
        on.AddChild(p);
        return p;
    }

    static readonly StandardMaterial3D Charred = new() { AlbedoColor = new Color(0.05f, 0.04f, 0.035f, 0.88f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1f };

    // ---------------------------------------------------------------- the curse

    void Curse(float ft)
    {
        if (!_cursed && EyesBare)
        {
            bool met = FacesPlayer() || (Engine.GetPhysicsFrames() % 10 == 0 && OnMonitor());
            _contact = met ? _contact + ft : Mathf.Max(0, _contact - ft * 0.5f);
            if (met && _warned == 0) { _warned = 1; AnnexModule.Say("Its eyes catch yours. They aren't eyes. They're two holes full of burning coals.", 4); }
            if (_contact > 70 * 0.6f) StartCurse();
        }
        if (!_cursed) return;
        // the curse runs: a year, here a few minutes
        if (WorldState.SelectedEnding != "" )
        {
            if (!_family) { _family = true; WorldState.EndingNotes.Add(FamilyNote); }
            return;
        }
        _curseT += ft;
        float f = _curseT / _curseLen;
        if (_warned < 2 && f > 0.45f) { _warned = 2; AnnexModule.Say("You're too warm. Your mouth tastes of smoke.", 5); }
        if (_warned < 3 && f > 0.8f) { _warned = 3; AnnexModule.Say("Something in your chest is burning. You can feel the heat in your fingertips.", 5); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 300); }
        if (f >= 1)
        {
            _cursed = false; _curseT = 0;
            if (Rng.Next(2) == 0)
            {
                GD.Print("[023] the curse took D-9341");
                if (Player.KillTimer >= 0) Player.KillAs(DeathKind.Choke, null, "Subject D-9341 collapsed without warning. The body was unmarked; at autopsy the organs and blood vessels were found packed solid with compacted ash, the tissues showing exposure to temperatures above ██°C. Subject had made eye contact with SCP-023.");
            }
            else
            {
                GD.Print("[023] the curse passed D-9341 by");
                _family = true;
                WorldState.EndingNotes.Add(FamilyNote);
                AnnexModule.Say("The heat drains out of you all at once. Somewhere, you're sure, it went to somebody else.", 6);
            }
        }
    }

    const string FamilyNote = "SCP-023: D-9341 met its eyes. Some time after the escape, D-9341's sister was found dead at home - unmarked, her organs packed with ash.";

    void StartCurse()
    {
        _cursed = true; _curseT = 0; _curseLen = 70 * Rnd(300, 480);
        GD.Print($"[023] D-9341 cursed (eye contact), {_curseLen / 70:0}s");
        AnnexModule.Say("You look away, but you can still see them - two coals, burning on the inside of your eyelids.", 6);
    }

    bool FacesPlayer()
    {
        var cam = Player.Camera;
        var eye = cam.GlobalPosition; var head = HeadPos;
        var toPlayer = eye - head;
        if (toPlayer.Length() > 22 || HeadFwd.Dot(toPlayer.Normalized()) < 0.72f) return false;
        if ((-cam.GlobalBasis.Z).Dot(-toPlayer.Normalized()) < 0.93f || !cam.IsPositionInFrustum(head)) return false;
        float bt = Player.BlinkTimer;
        if (!(bt < -16 || bt > -6)) return false;
        var hit = cam.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(eye, head, 1 | DoorNode.DoorLayer));
        return hit.Count == 0 || ((Vector3)hit["position"]).DistanceTo(head) < 0.3f;
    }

    /// <summary>A live camera feed showing its face, on a screen the player is looking at.</summary>
    bool OnMonitor()
    {
        var cam = Player.Camera;
        var head = HeadPos;
        foreach (var sc in SecurityCam.All)
        {
            if (sc.ScreenGlobal is not { } scr || !sc.ScreenOn || sc.FeedEye is not { } feye) continue;
            if (scr.DistanceTo(cam.GlobalPosition) > 3.2f || !cam.IsPositionInFrustum(scr)) continue;
            if ((-cam.GlobalBasis.Z).Dot((scr - cam.GlobalPosition).Normalized()) < 0.9f) continue;
            if (HeadFwd.Dot((feye - head).Normalized()) < 0.6f || !sc.FeedShows(head)) continue;
            if (_warned == 0) GD.Print("[023] its eyes on a monitor");
            return true;
        }
        return false;
    }

    static bool IsDoorPart(Node n) { for (var q = n; q != null; q = q.GetParent()) if (q is DoorNode) return true; return false; }

    public override string[] Afflictions => new[] { "_cursed", "_curseT", "_curseLen" };   // kept by a save

    /// <summary>Chaos difficulty (and SCP-090 / --stress): out now.</summary>
    public override bool CanBreach => !_loose;
    public override bool ForceBreach() { if (!CanBreach) return false; _started = true; _riseT = 1; return true; }
    public override string Describe() => $"{(_loose ? (_moving ? $"walking to {_at?.Template.Name} {_travel:0}/{_len:0}m" : $"lying in {_at?.Template.Name ?? "its cell"}") : $"in its cell, inserts out {_insertsOut}")} cursed {(_cursed ? $"{_curseT / 70:0}/{_curseLen / 70:0}s" : "no")} contact {_contact:0}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "loose": _started = true; _riseT = 0; break;
            case "gait": _gaitDemo = 0; _dog.Rotation = Vector3.Zero; Kit.Light(new Vector3(-2, 2.6f, Cz), new Color(1, 1, 1), 2.5f, 8); break;
            case "liedemo": _gaitDemo = 1; _dog.Rotation = Vector3.Zero; Kit.Light(new Vector3(-2, 2.6f, Cz), new Color(1, 1, 1), 2.5f, 8); break;
            case "fast": _started = true; _riseT = 0; _fast = 8; break;
            case "peek": _started = true; _riseT = 0; _fast = 8; _peek = true; break;
            // its head up against the inside of the shut front door, the player outside (light through doors, 2026-12-16)
            case "door": _gaitDemo = 0; _dog.GlobalPosition = Entrance!.GlobalPosition + Entrance.GlobalBasis.Z * -1.2f; _dog.GlobalRotation = Entrance.GlobalRotation; break;
            case "curse": StartCurse(); break;
            case "cursefast": StartCurse(); _curseLen = 70 * 8; break;
            case "cure": StartCurse(); AnnexEffects.CureAll(Player); break;
            case "lie": if (_loose) { _travel = _len; _moving = false; _lie = 1; _restT = 70 * 60; } break;
        }
    }

    // ---------------------------------------------------------------- documents

    const string DocText = @"Item #: SCP-023

Object Class: Euclid (reclassification to Keter pending)

Special Containment Procedures: SCP-023 is kept in a standard 5 m x 5 m containment unit set at the walled-off intersection of two corridors, with no less than 3 m of clear corridor in each direction. The true door and three false doors close the four ends of the intersection; a security camera is mounted over each.

Hard rubber spheres are to be kept in SCP-023's eye sockets at all times. They degrade; replace an insert within 12 hours of its sockets reading above 12 candela on camera footage. Replace one insert at a time, and only after full sunset. Personnel are never to look directly into the sockets.

Following Incident 023-27, no reflective surface - display, monitor, eyewear - is permitted within 30 m of the unit. This includes monitors linked to the unit's own cameras.

Description: SCP-023 is a black, shaggy canine roughly 1.5 m tall at the shoulder, with prominent teeth. Its eyes appear to be burning.

Any person who makes eye contact with SCP-023 - in person or through a recording - or a member of that person's immediate family, dies one year to the day after the contact. The remains are unharmed externally but filled with compacted ash, organs and circulatory system included.

Unless confined in a space resembling a crossroads, SCP-023 passes through walls toward the nearest suitable location, incinerating whatever lies in its path.";

    const string InsertLog = @"023 INSERT LOG

Cam 2 reads 14 cd on the left socket. The insert is cracked through.
Requested replacement - DENIED, not until after sundown. Procedure.

Then the alarms went. Something shook the whole wing and the left insert came out and rolled under the camera. We are NOT going in there now.

The right one is moving too. If it comes out, it's going to go looking for a crossroads, and it does not use the doors.

Hendricks saw it on the feed before we pulled the monitor. He says it's fine, it's a year away. Dr. Ames put in for a sample of SCP-006 for him. Nobody's answered.";
}
