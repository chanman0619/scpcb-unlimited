using System.Linq;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-042 "A Formerly Winged Horse" (Unknown Author, rewritten by Skali Sharpnose). An LCZ bio-research paddock: cracked
/// dry soil (the ground parches wherever it walks), the feeding-tube rig, a dry well and the water-sampling station, and a
/// vet room up front behind a weapons checkpoint, with the euthanasia kit locked in a cabinet.
/// Watching its eyes builds a "pleading" feeling that blurs the view and nudges you toward the vet room. Since the breach
/// it wanders the paddock and ignores you, but kicks armed guards and MTF who come close. Stand still beside it and its
/// muzzle touches your face: every wound heals, the blur and the fear go - and when it ends you go catatonic for a while,
/// longer each time (deadly near SCPs). Or end it with the kit (the code for the cabinet keypad): a heavy toll on your
/// sanity, and the healing is gone for the run.
/// </summary>
public sealed class Scp042 : AnnexModule
{
    public override string Number => "042";
    public override string Title => "A Formerly Winged Horse";
    public override string ObjectClass => "Safe";
    public override float Width => 16f;
    public override float Depth => 20f;
    public override int EntranceKey => 2;   // the article names no clearance: Safe class default, Level 2

    const float H = 4.5f;
    const float VetZ = 5.5f;                // vet room and checkpoint z 0..5.5, the paddock beyond
    static readonly Vector3 Cabinet = new(-7.84f, 1.35f, 3.2f);
    static readonly Vector3 Well = new(4.4f, 0, 15.8f);
    static readonly Vector3 Rig = new(-4.6f, 0, 11.8f);

    Node3D _horse = null!, _head = null!, _body = null!;
    readonly Node3D[] _legs = new Node3D[4], _lows = new Node3D[4], _pas = new Node3D[4];
    Vector3 _at = new(0, 0, 12.5f), _goal;
    float _yaw = 180, _gait, _plead, _still, _catatonic, _cooldown, _pleadSay, _kickT;
    int _uses, _step;
    float _stepT, _voiceT = 70 * 6, _tailT;
    bool _dead, _kitOut;
    // posing (user 2026-12-13): _lie 0 standing .. 1 down on its chest; _death 0..1 buckling down, 1..2 rolling onto its side
    Node3D _neck = null!;
    float _lie, _restT, _death;
    bool _resting, _posed, _thud;
    string _code = "";
    DoorNode _gate = null!;
    MeshInstance3D _soil = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(3.5f, 0, 7.0f), new Vector3(0, 1.4f, 12.5f));

    public override void Build()
    {
        float hw = Width / 2;
        Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, VetZ), new Vector3(hw, 0, VetZ), H, AnnexKit.Mat("whitewall.jpg"),
            new AnnexKit.Hole(hw + 2.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw - 3.2f - 1.4f, 2.8f, 1.0f, 2.2f, true));   // the observation window into the paddock
        _gate = Door(new Vector3(2.5f, 0, VetZ), 0);
        Kit.Light(new Vector3(0, H - 0.15f, 2.8f), new Color(1f, 0.97f, 0.9f), 0.8f, 7);
        foreach (float z in new[] { 9.5f, 15.5f }) Kit.Light(new Vector3(0, H - 0.15f, z), new Color(1f, 0.92f, 0.78f), 1.0f, 10);

        foreach (var x in new[] { -4.5f, 4.5f }) Kit.Light(new Vector3(x, H - 0.15f, 12.5f), new Color(1f, 0.92f, 0.78f), 0.8f, 8);

        // the paddock floor: parched soil (wets dark and soft if it ever dies)
        _soil = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(Width - 0.2f, Depth - VetZ - 0.3f) }, MaterialOverride = AnnexMesh.Tex("soil042.png", 4f, 1f), Position = new Vector3(0, 0.005f, (VetZ + Depth) / 2) };
        Root.AddChild(_soil);
        BuildFence();
        BuildPaddock();
        Kit.Plate("MINIMUM SECURITY PADDOCK 12\nALL PERSONNEL ARE SEARCHED\nNO WEAPONS BEYOND THIS POINT", new Vector3(-1.0f, 1.8f, VetZ - WallT / 2 - 0.004f), 180, 0.8f, AnnexPlates.Style.Caution);
        BuildArch();

        // the vet room: desk with the screening forms, the drug cabinet on the west wall behind its keypad
        Model("desk", new Vector3(-4.5f, 0, 2.2f), -90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-3.6f, 0, 2.2f), 90, 1f, true);
        Doc("Document SCP-042", DocText, new Vector3(-4.6f, 0.79f, 1.9f));
        _code = Rand(1000, 9999).ToString();
        Doc("042 Feeding Schedule", Feeding.Replace("{CODE}", _code), new Vector3(-4.4f, 0.79f, 2.6f));
        Model("locker", new Vector3(-7.6f, 0, 1.2f), -90, true);
        BuildCabinet();

        _horse = Model("horse042", _at, _yaw);
        _body = (Node3D)_horse.FindChild("Body", true, false)!;
        _head = (Node3D)_horse.FindChild("Head", true, false)!;
        _tail = (Node3D)_horse.FindChild("Tail", true, false)!;
        _neck = (Node3D)_horse.FindChild("Neck", true, false)!;
        for (int i = 0; i < 4; i++)
        {
            _legs[i] = (Node3D)_horse.FindChild("Leg" + i, true, false)!;
            _lows[i] = (Node3D)_horse.FindChild($"Leg{i}Low", true, false)!;
            _pas[i] = (Node3D)_horse.FindChild($"Leg{i}Pas", true, false)!;
        }
        // its collision moves with it (it used to stay where it started)
        var hb = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = new Vector3(0, 1.0f, 0) };
        hb.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.7f, 1.7f, 2.1f) } });
        _horse.AddChild(hb);
        _goal = _at;
    }

    // ------------------------------------------------------------------ the paddock

    const float FenceX = 7.0f, FenceZ0 = 7.6f, FenceZ1 = 19.3f, GateX0 = 1.6f, GateW = 1.8f;
    Node3D _gatePivot = null!;
    bool _gateOpen;
    Node3D _tail = null!;

    /// <summary>A post-and-rail fence round the inner paddock (three rails, the hot wire on insulators along the top),
    /// solid to walk into all the way round, and a galvanised field gate on the path from the door.</summary>
    void BuildFence()
    {
        var wood = AnnexMesh.Tex("wood.jpg", 1f, 0.9f, 0, new Color(0.62f, 0.55f, 0.45f));
        var wire = AnnexMesh.Solid(new Color(0.6f, 0.6f, 0.62f), 0.4f, 0.8f);
        var ins = AnnexMesh.Solid(new Color(0.9f, 0.85f, 0.2f), 0.5f);
        var posts = new System.Collections.Generic.HashSet<(int, int)>();
        void Run(Vector3 a, Vector3 b)
        {
            var d = b - a; float len = d.Length(); var dir = d / len;
            float yaw = -Mathf.RadToDeg(Mathf.Atan2(dir.Z, dir.X));
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 2.2f));
            for (int k = 0; k <= n; k++)
            {
                var p = a + dir * (len * k / n);
                if (!posts.Add((Mathf.RoundToInt(p.X * 10), Mathf.RoundToInt(p.Z * 10)))) continue;   // a corner post shared by two runs
                Kit.Box(p + Vector3.Up * 0.7f, new Vector3(0.13f, 1.4f, 0.13f), wood, 1f, false);
                AnnexMesh.Box(Root, p + new Vector3(0, 1.36f, 0) - new Vector3(-dir.Z, 0, dir.X) * 0.08f, new Vector3(0.03f, 0.05f, 0.03f), ins);
            }
            var mid = (a + b) / 2; var side = new Vector3(-dir.Z, 0, dir.X) * 0.075f;
            foreach (var y in new[] { 0.35f, 0.75f, 1.15f })
                Kit.Box(mid + side + Vector3.Up * y, new Vector3(len, 0.1f, 0.035f), wood, 1f, false, null, yaw);
            Kit.Box(mid - side * 1.07f + Vector3.Up * 1.37f, new Vector3(len, 0.008f, 0.008f), wire, 1f, false, null, yaw);
            Kit.Collider(mid + Vector3.Up * 0.8f, new Vector3(len + 0.1f, 1.6f, 0.2f), yaw);   // solid all along (you walked through the gaps)
        }
        Run(new Vector3(-FenceX, 0, FenceZ0), new Vector3(GateX0, 0, FenceZ0));
        Run(new Vector3(GateX0 + GateW, 0, FenceZ0), new Vector3(FenceX, 0, FenceZ0));
        Run(new Vector3(-FenceX, 0, FenceZ0), new Vector3(-FenceX, 0, FenceZ1));
        Run(new Vector3(FenceX, 0, FenceZ0), new Vector3(FenceX, 0, FenceZ1));
        Run(new Vector3(-FenceX, 0, FenceZ1), new Vector3(FenceX, 0, FenceZ1));
        // the gate: hung on the post at GateX0, swinging into the paddock; tube rails and a diagonal brace, a latch
        var galv = AnnexMesh.Solid(new Color(0.62f, 0.64f, 0.66f), 0.4f, 0.7f);
        _gatePivot = new Node3D { Name = "Gate", Position = new Vector3(GateX0 + 0.07f, 0, FenceZ0) };
        Root.AddChild(_gatePivot);
        float gw = GateW - 0.14f;
        for (int k = 0; k < 5; k++) Kit.Box(new Vector3(gw / 2, 0.2f + k * 0.27f, 0), new Vector3(gw, 0.045f, 0.045f), galv, 1f, false, _gatePivot);
        foreach (var x in new[] { 0.02f, gw - 0.02f }) Kit.Box(new Vector3(x, 0.7f, 0), new Vector3(0.05f, 1.2f, 0.05f), galv, 1f, false, _gatePivot);
        var brace = Kit.Box(new Vector3(gw / 2, 0.68f, 0.03f), new Vector3(Mathf.Sqrt(gw * gw + 1.08f * 1.08f), 0.04f, 0.035f), galv, 1f, false, _gatePivot);
        brace.RotationDegrees = new Vector3(0, 0, Mathf.RadToDeg(Mathf.Atan2(1.08f, gw)));
        foreach (var y in new[] { 0.3f, 1.1f }) AnnexMesh.Cyl(_gatePivot, new Vector3(-0.02f, y, 0), 0.03f, 0.08f, AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.2f), 0.5f, 0.5f), null, 10);
        AnnexMesh.Box(_gatePivot, new Vector3(gw + 0.02f, 0.95f, 0), new Vector3(0.1f, 0.06f, 0.07f), AnnexMesh.Solid(new Color(0.25f, 0.25f, 0.25f), 0.5f, 0.5f));
        Kit.Box(new Vector3(gw / 2, 0.75f, 0), new Vector3(gw, 1.3f, 0.12f), galv, 1f, true, _gatePivot).Visible = false;   // its collision, swinging with it
        Click(_gatePivot, 2.2f, ToggleGate);
        Kit.Plate("PADDOCK GATE\nKEEP SHUT", new Vector3(GateX0 + GateW + 0.25f, 1.05f, FenceZ0 - 0.085f), 180, 0.3f, AnnexPlates.Style.Caution);
    }

    void ToggleGate()
    {
        _gateOpen = !_gateOpen;
        Sound("SFX\\Door\\WoodenDoorBudge.ogg", _gatePivot.Position + new Vector3(0.9f, 1f, 0), 8, 0.7f);
        Sound("SFX\\Interact\\LeverFlip.ogg", _gatePivot.Position + new Vector3(1.7f, 1f, 0), 6, 0.6f);
    }

    /// <summary>What's in the paddock: a lean-to shelter on straw at the back, the feeding stocks with the tube-feed
    /// pump and its feed drum, an untouched hay rack and a dry water trough, the dry well with its winch and the
    /// sampling station. Along the handlers' walk outside the fence: tack hooks and hay stacked by the wall.</summary>
    void BuildPaddock()
    {
        var wood = AnnexMesh.Tex("wood.jpg", 1f, 0.9f, 0, new Color(0.62f, 0.55f, 0.45f));
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.45f, 0.6f);
        var straw = AnnexMesh.Solid(new Color(0.74f, 0.62f, 0.34f), 0.95f);
        var hay = AnnexMesh.Solid(new Color(0.62f, 0.6f, 0.36f), 0.95f);
        // the shelter: four posts, a sloping corrugated roof, straw under it
        var sh = new Vector3(-4.2f, 0, 17.6f);
        foreach (var (x, z, h) in new[] { (-2f, -1.1f, 2.3f), (2f, -1.1f, 2.3f), (-2f, 1.1f, 2.7f), (2f, 1.1f, 2.7f) }) Kit.Box(sh + new Vector3(x, h / 2, z), new Vector3(0.14f, h, 0.14f), wood, 1f, true);
        var roof = Kit.Box(sh + new Vector3(0, 2.55f, 0), new Vector3(4.4f, 0.05f, 2.6f), AnnexMesh.Tex("rust.png", 2f, 0.8f, 0.4f, new Color(0.7f, 0.7f, 0.68f)), 2f, false);
        roof.RotationDegrees = new Vector3(-9, 0, 0);
        for (int k = 0; k < 10; k++) AnnexMesh.Box(roof, new Vector3(-2.0f + k * 0.44f, 0.03f, 0), new Vector3(0.04f, 0.02f, 2.6f), AnnexMesh.Solid(new Color(0.55f, 0.55f, 0.53f), 0.6f, 0.4f));
        Kit.Box(sh + new Vector3(0, 0.03f, 0), new Vector3(3.8f, 0.05f, 2.0f), straw, 2f, false);
        var rng = new System.Random(42);
        for (int k = 0; k < 40; k++)
            AnnexMesh.Box(Root, sh + new Vector3((float)rng.NextDouble() * 3.6f - 1.8f, 0.06f, (float)rng.NextDouble() * 1.8f - 0.9f), new Vector3(0.25f, 0.012f, 0.012f), straw, new Vector3(0, rng.Next(180), 0));
        // the hay rack on the back wall: full, untouched ("refuses food")
        var rack = new Vector3(0.8f, 0, FenceZ1 - 0.35f);
        Kit.Box(rack + new Vector3(0, 1.1f, 0), new Vector3(1.6f, 0.9f, 0.4f), hay, 1f, true);
        for (int k = 0; k < 9; k++) Kit.Box(rack + new Vector3(-0.8f + k * 0.2f, 1.1f, -0.22f), new Vector3(0.025f, 1.0f, 0.025f), steel, 1f, false);
        Kit.Box(rack + new Vector3(0, 0.6f, -0.1f), new Vector3(1.7f, 0.05f, 0.6f), steel, 1f, false);
        // the dry trough by the fence, cracked mud in the bottom
        var tr = new Vector3(5.4f, 0, FenceZ0 + 0.55f);   // along the fence, clear of the gate's swing (x 1.67..3.33, 1.66 m into the paddock)
        Kit.Box(tr + new Vector3(0, 0.3f, 0), new Vector3(1.6f, 0.05f, 0.6f), steel, 1f, true);
        foreach (int sx in new[] { -1, 1 }) Kit.Box(tr + new Vector3(sx * 0.78f, 0.45f, 0), new Vector3(0.04f, 0.35f, 0.6f), steel, 1f, false);
        foreach (int sz in new[] { -1, 1 }) Kit.Box(tr + new Vector3(0, 0.45f, sz * 0.28f), new Vector3(1.6f, 0.35f, 0.04f), steel, 1f, false);
        Kit.Box(tr + new Vector3(0, 0.335f, 0), new Vector3(1.5f, 0.01f, 0.5f), AnnexMesh.Tex("soil042.png", 0.5f, 1f), 1f, false);
        // the feeding stocks: two pipe rails it's walked into for the tube feeds, the pump on its stand, the feed drum
        var st = Rig;
        foreach (int sx in new[] { -1, 1 })
        {
            foreach (var z in new[] { -1.2f, 1.2f }) Kit.Box(st + new Vector3(sx * 0.65f, 0.65f, z), new Vector3(0.08f, 1.3f, 0.08f), steel, 1f, true);
            foreach (var y in new[] { 0.7f, 1.2f }) Kit.Box(st + new Vector3(sx * 0.65f, y, 0), new Vector3(0.06f, 0.06f, 2.4f), steel, 1f, false);
        }
        Kit.Box(st + new Vector3(0, 1.25f, -1.2f), new Vector3(1.3f, 0.06f, 0.06f), steel, 1f, false);
        Kit.Collider(st + new Vector3(-0.65f, 0.65f, 0), new Vector3(0.1f, 1.3f, 2.4f));
        var pump = st + new Vector3(-1.2f, 0, -0.9f);
        Kit.Box(pump + new Vector3(0, 0.45f, 0), new Vector3(0.05f, 0.9f, 0.05f), steel, 1f, true);
        Kit.Box(pump + new Vector3(0, 1.0f, 0), new Vector3(0.36f, 0.26f, 0.22f), AnnexMesh.Solid(new Color(0.84f, 0.84f, 0.8f), 0.45f), 1f, false);
        Kit.Box(pump + new Vector3(0.08f, 1.05f, -0.112f), new Vector3(0.12f, 0.07f, 0.004f), AnnexMesh.Solid(new Color(0.1f, 0.3f, 0.15f), 0.3f, 0, 0.8f), 1f, false);
        AnnexMesh.Cyl(Root, pump + new Vector3(-0.08f, 0.98f, -0.115f), 0.05f, 0.02f, AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.4f, 0.5f), new Vector3(90, 0, 0), 16);
        var drum = pump + new Vector3(-0.1f, 0, 0.6f);
        Kit.Cylinder(drum + Vector3.Up * 0.45f, 0.3f, 0.9f, AnnexMesh.Solid(new Color(0.2f, 0.35f, 0.6f), 0.6f), true);
        Kit.Plate("LIQUID FEED\n4 L x 3 DAILY", drum + new Vector3(0, 0.55f, -0.305f), 180, 0.3f, AnnexPlates.Style.Steel);
        AnnexMesh.Tube(Root, new[] { drum + new Vector3(0, 0.9f, 0), drum + new Vector3(0, 1.05f, -0.3f), pump + new Vector3(0, 1.13f, 0) }, _ => 0.01f, AnnexMesh.Solid(new Color(0.9f, 0.86f, 0.62f), 0.3f), 12, 6);
        AnnexMesh.Tube(Root, new[] { pump + new Vector3(0.18f, 1.0f, 0), pump + new Vector3(0.6f, 0.7f, 0.2f), st + new Vector3(-0.6f, 1.25f, -0.9f), st + new Vector3(0, 1.28f, -1.15f) }, _ => 0.008f, AnnexMesh.Solid(new Color(0.9f, 0.86f, 0.62f), 0.3f), 20, 6);
        // the well: a ring of capped stone, a winch frame with a crank, rope and bucket, a plate saying what it is
        var stone = AnnexKit.Mat("concretewall.jpg");
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12;
            Kit.Box(Well + new Vector3(Mathf.Cos(a) * 0.85f, 0.35f + (i % 2) * 0.006f, Mathf.Sin(a) * 0.85f), new Vector3(0.45f, 0.7f, 0.25f + (i % 2) * 0.006f), stone, 1f, true, null, -Mathf.RadToDeg(a) + 90);
            Kit.Box(Well + new Vector3(Mathf.Cos(a) * 0.85f, 0.73f + (i % 2) * 0.004f, Mathf.Sin(a) * 0.85f), new Vector3(0.48f, 0.06f, 0.32f + (i % 2) * 0.004f), AnnexKit.Mat("concretefloor.jpg"), 1f, false, null, -Mathf.RadToDeg(a) + 90);
        }
        Kit.Box(Well + new Vector3(0, 0.035f, 0), new Vector3(1.2f, 0.01f, 1.2f), AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.02f), 1f), 1f, false);
        foreach (int sx in new[] { -1, 1 }) Kit.Box(Well + new Vector3(sx * 0.95f, 1.2f, 0), new Vector3(0.12f, 1.7f, 0.12f), wood, 1f, true);
        Kit.Box(Well + new Vector3(0, 2.0f, 0), new Vector3(2.1f, 0.12f, 0.14f), wood, 1f, false);
        AnnexMesh.Cyl(Root, Well + new Vector3(0, 1.55f, 0), 0.08f, 1.8f, wood, new Vector3(0, 0, 90), 12);
        AnnexMesh.Box(Root, Well + new Vector3(1.08f, 1.55f, -0.12f), new Vector3(0.04f, 0.04f, 0.26f), steel);
        AnnexMesh.Cyl(Root, Well + new Vector3(1.08f, 1.55f, -0.25f), 0.018f, 0.14f, wood, new Vector3(0, 0, 90), 8);
        for (int k = 0; k < 6; k++) AnnexMesh.Torus(Root, Well + new Vector3(-0.15f + k * 0.06f, 1.55f, 0), 0.088f, 0.012f, AnnexMesh.Solid(new Color(0.6f, 0.5f, 0.35f), 0.95f), new Vector3(0, 0, 90));
        AnnexMesh.Cyl(Root, Well + new Vector3(0.1f, 1.25f, 0), 0.008f, 0.6f, AnnexMesh.Solid(new Color(0.6f, 0.5f, 0.35f), 0.95f), null, 6);
        AnnexMesh.Cyl(Root, Well + new Vector3(0.1f, 0.88f, 0), 0.12f, 0.2f, AnnexMesh.Tex("rust.png", 0.5f, 0.8f, 0.5f), null, 14, 0.14f);
        Click(Well + Vector3.Up * 0.7f, 1.6f, () => Say("You drop a pebble in. A long time later, a dry click. Weekly sampling: the level's dropped again.", 5));
        // the sampling station: a steel cabinet by the well, its readout and plate facing the gate path
        var ss = Well + new Vector3(-1.9f, 0, -1.1f);
        Kit.Box(ss + new Vector3(0, 0.6f, 0), new Vector3(0.6f, 1.2f, 0.45f), steel, 1f, true);
        Kit.Readout(ss + new Vector3(0, 0.95f, -0.23f), 180, 0.5f, 0.24f, new Color(0.6f, 1f, 0.6f), 44).Text = "WELL 12  LEVEL\n-0.4 m / WEEK";
        Kit.Plate("WELL 12 - WATER SAMPLING\nSAMPLE EVERY THURSDAY", ss + new Vector3(0, 1.4f, -0.225f), 180, 0.5f, AnnexPlates.Style.Steel);
        AnnexMesh.Tube(Root, new[] { ss + new Vector3(0.25f, 0.3f, 0.1f), ss + new Vector3(0.9f, 0.1f, 0.6f), Well + new Vector3(-0.7f, 0.76f, -0.3f), Well + new Vector3(-0.4f, 0.6f, -0.2f) }, _ => 0.015f, AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.12f), 0.8f), 20, 8);
        // the handlers' walk: tack on hooks on the partition wall, hay bales stacked in the corner
        for (int k = 0; k < 3; k++)
        {
            var hk = new Vector3(-6.4f + k * 0.6f, 1.7f, VetZ + WallT / 2 + 0.04f);
            AnnexMesh.Box(Root, hk, new Vector3(0.03f, 0.03f, 0.08f), steel);
            AnnexMesh.Torus(Root, hk + new Vector3(0, -0.25f, 0.02f), 0.18f, 0.012f, AnnexMesh.Solid(k == 1 ? new Color(0.6f, 0.15f, 0.1f) : new Color(0.12f, 0.22f, 0.42f), 0.7f), new Vector3(90, 0, 0)).Scale = new Vector3(0.7f, 1, 1.3f);
        }
        for (int k = 0; k < 5; k++)
            Kit.Box(new Vector3(6.9f - (k % 2) * 0.05f, 0.22f + (k / 3) * 0.44f, VetZ + 0.75f + (k % 3) * 0.5f - (k / 3) * 0.25f), new Vector3(0.9f, 0.42f, 0.48f), hay, 1f, true);
    }

    // ------------------------------------------------------------------ the checkpoint arch and the cabinet

    StandardMaterial3D _archLamp = null!;

    /// <summary>The walk-through metal detector in front of the paddock door: two grey panels with zone-light bars on
    /// their inside faces, a header with the control unit and the alarm lamp, floor plates, the mains lead, the tray
    /// table with plastic bins, and the confiscation box.</summary>
    void BuildArch()
    {
        var c = new Vector3(2.5f, 0, VetZ - 1.2f);
        var shell = AnnexMesh.Solid(new Color(0.72f, 0.73f, 0.72f), 0.55f);
        var trim = AnnexMesh.Solid(new Color(0.25f, 0.26f, 0.28f), 0.5f, 0.3f);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(c + new Vector3(s * 0.78f, 1.05f, 0), new Vector3(0.1f, 2.1f, 0.55f), shell, 1f, true);
            Kit.Box(c + new Vector3(s * 0.78f, 0.015f, 0), new Vector3(0.3f, 0.03f, 0.7f), trim, 1f, false);
            Kit.Box(c + new Vector3(s * 0.78f, 1.05f, -0.28f), new Vector3(0.12f, 2.1f, 0.02f), trim, 1f, false);
            Kit.Box(c + new Vector3(s * 0.78f, 1.05f, 0.28f), new Vector3(0.12f, 2.1f, 0.02f), trim, 1f, false);
            for (int k = 0; k < 6; k++)   // the zone lights, down the inside face
                AnnexMesh.Box(Root, c + new Vector3(s * 0.725f, 0.35f + k * 0.3f, -0.15f), new Vector3(0.008f, 0.12f, 0.04f), AnnexMesh.Solid(new Color(0.2f, 0.9f, 0.3f), 0.4f, 0, 1.2f));
        }
        Kit.Box(c + new Vector3(0, 2.17f, 0), new Vector3(1.7f, 0.16f, 0.6f), shell, 1f, false);
        Kit.Box(c + new Vector3(0, 2.17f, -0.305f), new Vector3(0.5f, 0.11f, 0.01f), trim, 1f, false);
        Kit.Readout(c + new Vector3(-0.08f, 2.17f, -0.312f), 180, 0.3f, 0.07f, new Color(0.4f, 1f, 0.5f), 20).Text = "READY  SENS 180";
        _archLamp = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 1f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        AnnexMesh.Cyl(Root, c + new Vector3(0.6f, 2.28f, 0), 0.05f, 0.08f, _archLamp, null, 14);
        AnnexMesh.Tube(Root, new[] { c + new Vector3(0.83f, 2.1f, 0.2f), c + new Vector3(1.0f, 1.2f, 0.35f), c + new Vector3(1.1f, 0.02f, 0.6f), new Vector3(c.X + 1.2f, 0.02f, VetZ - WallT / 2 - 0.05f) }, _ => 0.008f, trim, 16, 6);
        // the tray table and its bins
        var table = c + new Vector3(1.7f, 0, -0.2f);
        Kit.Box(table + new Vector3(0, 0.88f, 0), new Vector3(0.9f, 0.04f, 0.6f), AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.45f, 0.6f), 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(table + new Vector3(sx * 0.4f, 0.43f, sz * 0.25f), new Vector3(0.04f, 0.86f, 0.04f), trim, 1f, false);
        foreach (var x in new[] { -0.2f, 0.2f })
        {
            var bin = table + new Vector3(x, 0.94f, 0);
            Kit.Box(bin, new Vector3(0.36f, 0.01f, 0.48f), AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.34f), 0.7f), 1f, false);
            foreach (int sx in new[] { -1, 1 }) Kit.Box(bin + new Vector3(sx * 0.175f, 0.035f, 0), new Vector3(0.01f, 0.07f, 0.48f), AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.34f), 0.7f), 1f, false);
            foreach (int sz in new[] { -1, 1 }) Kit.Box(bin + new Vector3(0, 0.035f, sz * 0.235f), new Vector3(0.36f, 0.07f, 0.01f), AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.34f), 0.7f), 1f, false);
        }
        Kit.Box(c + new Vector3(-1.5f, 0.45f, -0.4f), new Vector3(0.6f, 0.9f, 0.5f), AnnexMesh.Solid(new Color(0.4f, 0.42f, 0.4f), 0.5f, 0.5f), 1f, true);
        Kit.Plate("CONFISCATED\nWEAPONS", c + new Vector3(-1.5f, 0.75f, -0.655f), 180, 0.3f, AnnexPlates.Style.Danger);
        Kit.Plate("WALK THROUGH SLOWLY\nEMPTY YOUR POCKETS", c + new Vector3(-0.78f, 1.6f, -0.32f), 180, 0.32f, AnnexPlates.Style.Caution);
    }

    Node3D _cabDoor = null!;
    Node3D _keypad = null!;

    /// <summary>The drug cabinet on the west wall: steel, a door hinged on its south edge, two shelves inside with
    /// the vet's stock, and CB's own code keypad (ButtonCode.x, the same keypad screen as the doors) beside it.</summary>
    void BuildCabinet()
    {
        float hw = Width / 2;
        var body = AnnexMesh.Solid(new Color(0.62f, 0.64f, 0.66f), 0.5f, 0.5f);
        var inside = AnnexMesh.Solid(new Color(0.8f, 0.81f, 0.8f), 0.6f);
        float x0 = -hw, d = 0.32f, w = 0.7f, h = 0.9f;
        var c = new Vector3(x0 + d / 2, Cabinet.Y, Cabinet.Z);
        Kit.Box(c + new Vector3(-d / 2 + 0.01f, 0, 0), new Vector3(0.02f, h, w), inside, 1f, true);            // back
        foreach (int s in new[] { -1, 1 }) Kit.Box(c + new Vector3(0, 0, s * (w / 2 - 0.01f)), new Vector3(d, h, 0.02f), body, 1f, true);
        foreach (int s in new[] { -1, 1 }) Kit.Box(c + new Vector3(0, s * (h / 2 - 0.01f), 0), new Vector3(d, 0.02f, w), body, 1f, true);
        foreach (var y in new[] { -0.15f, 0.15f }) Kit.Box(c + new Vector3(0, y, 0), new Vector3(d - 0.03f, 0.015f, w - 0.04f), inside, 1f, true);
        // the stock: bottles, a box of syringes, gauze, a sharps bin
        var glassB = AnnexMesh.Solid(new Color(0.45f, 0.3f, 0.15f), 0.2f);
        for (int k = 0; k < 4; k++) AnnexMesh.Cyl(Root, c + new Vector3(-0.05f, 0.235f, -0.25f + k * 0.07f), 0.025f, 0.12f, glassB, null, 10);
        AnnexMesh.Box(Root, c + new Vector3(-0.03f, 0.205f, 0.18f), new Vector3(0.16f, 0.06f, 0.2f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.88f), 0.8f));
        AnnexMesh.Box(Root, c + new Vector3(-0.05f, -0.4f + 0.06f + 0.005f, 0.2f), new Vector3(0.14f, 0.12f, 0.14f), AnnexMesh.Solid(new Color(0.85f, 0.75f, 0.1f), 0.6f));
        // the door: hinged at the south (-z) edge, swinging out into the room
        _cabDoor = new Node3D { Name = "CabDoor", Position = new Vector3(x0 + d + 0.012f, Cabinet.Y, Cabinet.Z - w / 2) };
        Root.AddChild(_cabDoor);
        Kit.Box(new Vector3(0, 0, w / 2), new Vector3(0.02f, h, w), body, 1f, true, _cabDoor);
        Kit.Box(new Vector3(0.016f, 0.05f, w - 0.07f), new Vector3(0.02f, 0.14f, 0.025f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.5f, 0.5f), 1f, false, _cabDoor);
        AnnexMesh.Box(_cabDoor, new Vector3(0.012f, 0.25f, w / 2), new Vector3(0.004f, 0.18f, 0.5f), AnnexMesh.Solid(new Color(0.95f, 0.95f, 0.93f), 0.8f));
        Kit.Plate("EUTHANASIA KIT\nAUTHORIZED PERSONNEL ONLY", new Vector3(0.0125f, 0.25f, w / 2), 90, 0.45f, AnnexPlates.Style.Danger).Reparent(_cabDoor, false);
        // CB's keypad on the wall beside it
        _keypad = Kit.Prop("GFX\\map\\ButtonCode.x", new Vector3(x0 + 0.02f, Cabinet.Y, Cabinet.Z + w / 2 + 0.25f), 90, 1f, false)!;
        WallMount(_keypad, "cabinet keypad");
        Click(_keypad, 1.4f, UseKeypad, () => !_kitOut);
    }

    void UseKeypad()
    {
        if (ScpcbD.Game.KeypadUi.Instance is { } k) k.OpenCode(_code, _keypad, Unlock);
        else Unlock();
    }

    void Unlock()
    {
        if (_kitOut) return;
        _kitOut = true;
        Sound("SFX\\Door\\Door2Open1.ogg", Cabinet, 5, 0.6f);
        // the kit on the middle shelf, resting on it
        Item("Euthanasia Kit", "kit042", new Vector3(-Width / 2 + 0.17f, Cabinet.Y - 0.15f + 0.01f, Cabinet.Z - 0.05f));
        Say("The cabinet unlocks. Inside: a grey case, a red cross, a single dose.", 5);
    }

    Vector3 HeadLocal => L(_head.GlobalPosition);

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "kit042") return false;
        if (_dead || PlayerLocal.DistanceTo(_at) > 2.4f) { Say("You'd have to be right beside it.", 3); return true; }
        A.Ui.ShowDialog("SCP-042", "It doesn't move away. It looks at the case in your hands, then at you.", new[] { "Do it", "Not yet" }, k =>
        {
            A.Ui.CloseDialog();
            if (k != 0) return;
            Inv.RemoveItem(item);
            _dead = true; _death = 0;
            Sound(AnnexMesh.AssetPath("sigh042.wav"), HeadLocal, 14, 0.8f);
            Say("It folds down onto the dry ground, slowly, like it's been waiting. The pleading goes out of its eyes. You'll remember them anyway.", 8);
            Player.Sanity = Mathf.Min(Player.Sanity, -400);
            ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Mercy042);
            ((StandardMaterial3D)_soil.MaterialOverride).AlbedoColor = new Color(0.55f, 0.48f, 0.42f);   // the soil darkens, softens
            GD.Print("[042] euthanized");
        });
        return true;
    }

    public override void Tick(float ft)
    {
        float t = Time.GetTicksMsec() / 1000f;
        Checkpoint();
        // the gate and the cabinet door swing toward where they should be
        _gatePivot.RotationDegrees = new Vector3(0, Mathf.MoveToward(_gatePivot.RotationDegrees.Y, _gateOpen ? -100f : 0f, 1.1f * ft), 0);
        _cabDoor.RotationDegrees = new Vector3(0, Mathf.MoveToward(_cabDoor.RotationDegrees.Y, _kitOut ? 105f : 0f, 1.6f * ft), 0);
        if (_catatonic > 0)
        {
            _catatonic -= ft;
            Player.Playable = false;
            A.Ui.Tint(new Color(1f, 1f, 1f, 0.35f));
            if (_catatonic <= 0) { Player.Playable = true; Say("Feeling comes back into your hands. You don't know how long you stood there.", 5); }
        }
        if (_dead)
        {
            // it buckles down onto its chest over ~2.5 s, then rolls slowly over onto its side and is still
            _death = Mathf.Min(2, _death + ft / (70 * 2.5f));
            float fold = Mathf.Max(_lie, Mathf.Clamp(_death, 0, 1)), roll = Mathf.Clamp(_death - 1, 0, 1);
            Pose(fold, roll);
            if (roll > 0.85f && !_thud) { _thud = true; Sound("SFX\\General\\BodyFall.ogg", _at + Vector3.Up * 0.4f, 12, 0.9f); }
            return;
        }
        // resting: now and then it lies down on its chest for a while, then gets up again
        if (_resting && (_restT -= ft) <= 0) _resting = false;
        _lie = Mathf.MoveToward(_lie, _resting ? 1 : 0, ft / (70 * 3.5f));
        if (_lie > 0 || _posed) { Pose(_lie, 0); _posed = _lie > 0; }
        // breathing, head low, the slow sway
        _body.Scale = new Vector3(1 + 0.02f * Mathf.Sin(t * 1.3f), 1, 1);
        _head.Rotation = new Vector3(Mathf.DegToRad(12 + 4 * Mathf.Sin(t * 0.4f)), Mathf.DegToRad(6 * Mathf.Sin(t * 0.23f)), 0);
        if (_lie <= 0) Wander(ft);
        Kicks(ft);
        Voice(ft);
        _tail.Rotation = new Vector3(Mathf.DegToRad(4 * Mathf.Sin(t * 0.9f)), 0, Mathf.DegToRad(8 * Mathf.Sin(t * 0.6f) + (_tailT > 0 ? 25 * Mathf.Sin(t * 14) : 0)));
        if (_tailT > 0) _tailT -= ft; else if (Rand(0, 1400) == 0) _tailT = 70 * 0.8f;   // a flick
        if (_cooldown > 0) _cooldown -= ft;
        bool near = PlayerInside && PlayerLocal.Z > VetZ - 1;
        // the pleading look
        if (near && Sees(HeadLocal, 9) && LookAt(HeadLocal) > 0.985f)
        {
            _plead = Mathf.Min(100, _plead + ft * 0.35f);
            if (_plead > 30) { ScpcbD.Player.Drinks.BlurTimer = Mathf.Max(ScpcbD.Player.Drinks.BlurTimer, _plead * 2); A.Ui.Vignette(new Color(0.15f, 0.1f, 0.08f), _plead / 140f); }
            if (_plead > 55 && (_pleadSay -= ft) <= 0)
            {
                _pleadSay = 70 * 25;
                Sound(AnnexMesh.AssetPath("whinny042.wav"), HeadLocal, 22, 0.8f);
                Say(_kitOut ? "It's looking at the case. It knows what's in it." : "Those eyes. You find yourself thinking about the locked cabinet in the vet room.", 5);
            }
        }
        else _plead = Mathf.Max(0, _plead - ft * 0.15f);
        // stand still beside it and the muzzle comes to your face
        bool beside = near && PlayerLocal.DistanceTo(_at) < 1.9f && Player.CurrSpeed < 0.002f && _catatonic <= 0 && _cooldown <= 0;
        _still = beside ? _still + ft : 0;
        if (_still > 70 * 3) Touch();
    }

    /// <summary>Its noises: snorts and long sighs now and then, a soft nicker when you're standing close.</summary>
    void Voice(float ft)
    {
        if ((_voiceT -= ft) > 0) return;
        _voiceT = 70 * Rnd(7, 18);
        bool close = PlayerInside && PlayerLocal.DistanceTo(_at) < 3.5f;
        string f = close && Rand(0, 2) == 0 ? "nicker042.wav" : Rand(0, 3) == 0 ? "sigh042.wav" : $"snort042_{Rand(0, 2)}.wav";
        Sound(AnnexMesh.AssetPath(f), HeadLocal, 14, 0.75f);
    }

    bool _searchSaid;
    /// <summary>The weapons search: walking through the arch with a weapon locks the paddock door until it's left behind.</summary>
    void Checkpoint()
    {
        var arch = new Vector3(2.5f, 0, VetZ - 1.2f);
        if (DistTo2D(arch) > 1.6f) return;
        var w = Inv.Slots.FirstOrDefault(i => i != null && i.Data.TempName is "scp034" or ScpcbD.World.Guns.P90 or "tranq027" or "flame031" or "knife");
        bool armed = w != null;
        if (armed && !_gate.Locked && DistTo2D(arch) < 0.7f)
        {
            _gate.Locked = true;
            Sound("SFX\\Interact\\ScannerUse2.ogg", arch + Vector3.Up * 2f, 6);
            if (!_searchSaid) { _searchSaid = true; Say($"The arch shrieks. A red light over the paddock door: the {w!.Data.Name} has to stay on this side. Leave it on the tray.", 6); }
        }
        else if (!armed && _gate.Locked) { _gate.Locked = false; _searchSaid = false; Sound("SFX\\Interact\\ScannerUse1.ogg", arch + Vector3.Up * 2f, 6); }
    }

    void Touch()
    {
        _still = 0; _uses++; _cooldown = 70 * 90;
        Player.Injuries = 0; Player.Bloodloss = 0; Player.Sanity = 0; Player.Infect = Mathf.Max(0, Player.Infect - 30);
        ScpcbD.Player.Drinks.BlurTimer = 0; _plead = 0;
        _catatonic = 70 * (4 + 4 * _uses);
        Say("Its muzzle touches your face. Warm. Every hurt in you just... stops. Everything is fine. Everything is so fine.", 6);
        GD.Print($"[042] touch #{_uses}: healed, catatonic {_catatonic / 70:0}s");
    }

    /// <summary>Poses the horse between standing (0), lying down on its chest (fold 1) and flat out on its side (roll 1).
    /// Lying down the way a horse does: forelegs first - the knees buckle and fold right back, cannons tucked under the
    /// forearms, the chest coming down onto them - then the hind end: hocks folded, both hind legs gathered under and
    /// out to the right, the body leaning a little onto the left hip. On its side the legs straighten out, slightly bent.</summary>
    void Pose(float fold, float roll)
    {
        float f = Mathf.SmoothStep(0, 0.6f, fold), h = Mathf.SmoothStep(0.35f, 1, fold);
        float r = Mathf.SmoothStep(0, 1, roll), keep = 1 - r;
        float y = 1.32f - 0.44f * (f + h);   // 0.44 lying: the barrel resting on the folded legs
        _body.Position = new Vector3(0, Mathf.Lerp(y, 0.33f, r), 0);
        _body.Rotation = new Vector3(Mathf.DegToRad(-(f - h) * 12), 0, Mathf.DegToRad(-7 * h * keep + 86 * r));
        float D(float deg) => Mathf.DegToRad(deg);
        for (int i = 0; i < 4; i++)
        {
            bool hind = i >= 2, left = i % 2 == 0;
            float k = (hind ? h : f) * keep;
            float hip, knee, fet, splay, twist = 0;
            if (!hind)
            {
                // forearm forward along the ground, the knee folded fully back so the cannon lies under it, the hoof
                // turned up beside the elbow; the right one a little less tucked, its hoof showing
                hip = (left ? 72 : 66) * k; knee = (left ? -162 : -150) * k; fet = (left ? -30 : -55) * k; splay = (left ? -5 : 8) * k; twist = (left ? 0 : 22) * k;
            }
            else
            {
                // hind legs gathered out to the right: from the hip back and out to the hock, the cannon forward along the
                // ground toward the elbow. The left (underneath) one tucked under the belly, the right one lying on top of it
                hip = (left ? -30 : -48) * k; knee = (left ? 135 : 140) * k; fet = (left ? -20 : -30) * k; splay = (left ? 28 : 62) * k;
            }
            // on its side: legs out, a soft bend at each joint (front legs reaching forward a little, hind back)
            hip += (hind ? -12 : 14) * r * (left ? 1 : 0.6f);
            knee += (hind ? 18 : -14) * r;
            fet += 10 * r;
            _legs[i].Rotation = new Vector3(D(hip), 0, D(splay));
            _legs[i].Scale = Vector3.One;
            _lows[i].Rotation = new Vector3(D(knee), 0, D(twist));
            _pas[i].Rotation = new Vector3(D(fet), 0, 0);
        }
        // lying, the neck comes down a little and the head rests forward; dead on its side, the neck lies out flat
        _neck.Rotation = new Vector3(D(-14 * Mathf.Max(f, h) * keep - 30 * r), 0, D(-6 * h * keep));
        if (_dead) { _body.Scale = Vector3.One; _head.Rotation = _head.Rotation.Lerp(new Vector3(D(30 * r), 0, 0), 0.05f); }
    }

    void Wander(float ft)
    {
        if (_at.DistanceTo(_goal) < 0.3f || _gait < 0)
        {
            for (int k = 0; k < 12; k++)
            {
                _goal = new Vector3(Rnd(-FenceX + 1.4f, FenceX - 1.4f), 0, Rnd(FenceZ0 + 1.6f, FenceZ1 - 1.4f));
                if (_goal.DistanceTo(Well) > 2.4f && _goal.DistanceTo(Rig) > 2.0f && !(_goal.X < -1.6f && _goal.Z > 15.8f)) break;
            }
            _gait = 70 * Rnd(4, 12);
            // arrived somewhere: sometimes it lies down there instead of standing (not with someone right beside it)
            if (Rand(0, 3) == 0 && !(PlayerInside && PlayerLocal.DistanceTo(_at) < 2.5f)) { _resting = true; _restT = 70 * Rnd(20, 45); return; }
        }
        _gait -= ft;
        if (_gait > 70 * 8) return;   // standing a while before it moves off
        var d = _goal - _at; d.Y = 0;
        if (d.Length() < 0.05f) return;
        float want = Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z));
        _yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_yaw), Mathf.DegToRad(want), 0.02f * ft));
        _at += d.Normalized() * 0.006f * ft;
        _horse.Position = _at; _horse.RotationDegrees = new Vector3(0, _yaw, 0);
        float s = Mathf.Sin(Time.GetTicksMsec() / 260f);
        for (int i = 0; i < 4; i++) _legs[i].Rotation = new Vector3(Mathf.DegToRad(((i == 0 || i == 3) ? s : -s) * 14), 0, 0);
        // hooves on the dry ground, one per footfall (a walk: four beats)
        if ((_stepT -= ft) <= 0) { _stepT = 70 * 0.4f; Sound(AnnexMesh.AssetPath($"hoof042_{_step++ % 4}.wav"), _at, 9, 0.5f); }
    }

    /// <summary>Armed people who walk up behind it get a hoof (the airlift: two security staff kicked to death).</summary>
    void Kicks(float ft)
    {
        if ((_kickT -= ft) > 0) return;
        _kickT = 35;
        var behind = W(_at + new Basis(Vector3.Up, Mathf.DegToRad(_yaw)) * new Vector3(0, 0, 1.4f));
        foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.HasGun && h.GlobalPosition.DistanceTo(W(_at)) < 2.2f)
            {
                h.Hurt(h.GlobalPosition.DistanceTo(behind) < 1.4f ? 200 : 60);
                SayNear(W(_at), "SCP-042 lashes out with both hind hooves. The guard goes down hard.", 4);
            }
        foreach (var m in NpcMtf.All)
            if (GodotObject.IsInstanceValid(m) && !m.IsDead && m.GlobalPosition.DistanceTo(W(_at)) < 2.2f) m.TakeBullet(80);
    }

    public override string Describe() => $"{(_dead ? "dead" : "alive")} plead {_plead:0} uses {_uses} cat {_catatonic / 70:0.0}s code {_code} kit {(_kitOut ? "out" : "locked")}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "touch": Player.Injuries = 3; Player.Teleport(W(_at + new Vector3(1.2f, 0, 0))); _cooldown = 0; _still = 70 * 3; Tick(1); break;
            case "kit": _kitOut = true; Inv.PickItem(Item("Euthanasia Kit", "kit042", PlayerLocal + Vector3.Up)); Player.Teleport(W(_at + new Vector3(1.2f, 0, 0))); break;
            case "mercy": if (!Inv.Slots.Any(i => i?.Data.TempName == "kit042")) Inv.PickItem(Item("Euthanasia Kit", "kit042", PlayerLocal + Vector3.Up)); Player.Teleport(W(_at + new Vector3(1.2f, 0, 0))); UseItem(Inv.Slots.First(i => i != null && i.Data.TempName == "kit042")!); A.Ui.CloseDialog(); break;
            case "look": Player.Teleport(W(new Vector3(0, 0, VetZ + 2))); break;
            case "gate": ToggleGate(); break;
            case "unlock": Unlock(); break;
            case "lie": _resting = true; _restT = 70 * 60; break;
            case "die": _dead = true; _death = 0; break;
            case "whinny": Sound(AnnexMesh.AssetPath("whinny042.wav"), HeadLocal, 22, 0.8f); break;
        }
    }

    const string DocText = @"Item #: SCP-042

Object Class: Safe

Special Containment Procedures: SCP-042 is housed in Minimum Security Paddock 12. Attempts to water the paddock have failed - the ground is parched wherever SCP-042 walks - and have been discontinued. The well is to be sampled weekly. All personnel entering the paddock (handlers, medical, feeding and custodial staff) are to be searched beforehand; weapons and weapon-like objects are confiscated. Staff interacting with SCP-042 undergo psychological screening weekly. Medical staff treating its back wounds are to be closely monitored, as they may attempt to euthanize SCP-042.

Description: SCP-042 is a white horse, 183 cm at the shoulder, 710 kg, with two large wounds on its back from which wings have been removed. The wounds do not heal. SCP-042 refuses food and is kept alive on a forced liquid diet. Researchers are divided on whether it is sapient. Personnel describe its look as 'pleading'.

Addendum: Dr. P██████ forged transport papers for an airlift, and took control of the aircraft. SCP-042 kicked two security personnel to death in the cargo hold. Its muzzle touched the doctor's face; he showed euphoria until tranquilizer darts broke contact, and collapsed into a catatonic state.";

    const string Feeding = @"042 FEEDING SCHEDULE

06:00  Tube feed, 4 L. It will not take food by mouth. Don't try.
12:00  Tube feed, 4 L. Check the back wounds. Do not touch the wounds.
18:00  Tube feed, 4 L. Well sample (Thursdays).

Handlers: do NOT stand still beside it. If its muzzle touches you, you will feel wonderful and then you will not be able to move. We lost Reyes for six hours that way.

Vet cabinet: {CODE}
(Director says this should not be written down. Director doesn't do the 3 am colic checks.)";
}
