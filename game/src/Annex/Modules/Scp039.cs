using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-039 "Proboscis Monkeys" (Anonymous and Wilt, rewritten by Kothardarastrix). An HCZ indoor jungle
/// enclosure under an observation window, and an adapted cell beside it for SCP-039-A.
/// The breach let the troop out: eight or so roam the area, tapping. They are blind and hunt by sound:
/// sprinting or dropping things draws them, crouching hides you. Reaching you they swarm, grab an item
/// and run off with it (dropped somewhere later). They pry panels off doors (the reader dies, the light
/// overhead goes out) and prop doors open. Stand still and quiet and one will come and touch you; hand
/// it a battery or a tool and it scampers off to fix something (a door they broke, SCP-037's coils).
/// SCP-039-A, a calm blind man, hears what's coming: talk to him for warnings about 106/096/173.
/// </summary>
public sealed partial class Scp039 : AnnexModule
{
    public override string Number => "039";
    public override string Title => "Proboscis Monkeys";
    public override string ObjectClass => "Euclid";
    public override string Zone => "HCZ";
    public override float Width => 14f;
    public override float Depth => 16f;
    public override int EntranceKey => 3; // Euclid: Level 3

    const float H = 5.0f;
    const float Wall = 4.6f;               // observation room / 039-A's cell z 0..4.6, the enclosure beyond
    const float CellX = 2.4f;              // 039-A's cell: x 2.4..7
    const float Leash = 45f;               // how far from the enclosure they roam

    enum Mode { Idle, Hunt, Flee, Curious, Friend, Fix, Dead, Home }
    /// <summary>A monkey's body: the gun hits it (layer 8), the player can punch it (user 2026-12-12: the monkeys
    /// can be hurt and killed - SCP number "039" is on ScpAttack's list).</summary>
    sealed partial class MonkeyBody : StaticBody3D, IShootable, IMeleeable
    {
        public Scp039 Owner = null!;
        public Monkey M = null!;
        public void Shot(float dmg) => Owner.Hurt(M, dmg, Player0());
        public string ScpNumber => "039";
        public Node3D Body => this;
        public bool Alive => M.Mode != Mode.Dead && IsInsideTree();
        public float ChestHeight => 0.45f;
        public void Punched(bool shove, Vector3 from) => Owner.Hurt(M, shove ? 8 : 15, from, shove);
        Vector3 Player0() => Owner.Player.GlobalPosition;
    }

    sealed class Monkey
    {
        public MonkeyBody Body = null!;
        public float Hp = 55, Hurt;
        public Node3D Node = null!, Tail = null!;
        public readonly Node3D[] Legs = new Node3D[4], Knees = new Node3D[4];
        public Node3D Head = null!;
        public Vector3 G;                   // global position (feet)
        public Mode Mode;
        public Vector3 Goal;
        public float T, Phase, Yaw, Stuck;
        public float Out;                   // ticks spent out of the enclosure
        public float FloorY; public Vector3 FloorAt = new(float.MaxValue, 0, 0);   // last floor ray
        public ItemNode? Loot;
        public DoorNode? FixDoor;
        public string FixWhat = "";
        public readonly AnnexWorld.Walker Walk = new() { Door = _ => true };
    }
    readonly List<Monkey> _troop = new();
    readonly List<(Vector3 at, float r)> _obstacles = new();   // local, for picking clear ground
    readonly List<Vector3> _open = new();                     // local: clear spots in the enclosure
    readonly HashSet<DoorNode> _pried = new();
    NpcHuman _blind = null!;
    Vector3 _lastPlayer;
    int _lastCount;
    float _stillT, _sabT = 70 * 40, _tapT;
    static Scp039? _live;

    public override float? PhotoFov => 60;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.5f, 0, 2.6f), new Vector3(0, 1.0f, 10f));

    public override void Build()
    {
        _live = this;
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        // the enclosure wall: a long window over the observation side, the enclosure door at the far left
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, wall,
            new AnnexKit.Hole(hw - 6.0f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw - 4.6f, 6.6f, 1.0f, 2.6f, true));
        Door(new Vector3(-6.0f + 0.0f, 0, Wall), 0, keycard: 3).Vertical = true; // a shutter: the observation window is right beside it (user 2026-12-12)
        // 039-A's cell, off the observation room
        Partition(new Vector3(CellX, 0, 0.0f + WallT / 2), new Vector3(CellX, 0, Wall - WallT / 2), H, wall,
            new AnnexKit.Hole(2.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(CellX, 0, 2.4f + WallT / 2), 90); // the cell wall starts WallT/2 in, so its hole centre does too (user 2026-12-12: the door missed its frame)
        Kit.Light(new Vector3(-2.2f, H - 0.15f, 2.3f), new Color(1f, 0.97f, 0.92f), 1.0f, 7);
        Kit.Light(new Vector3(4.7f, H - 0.15f, 2.3f), new Color(1f, 0.92f, 0.8f), 0.6f, 5);
        Kit.Light(new Vector3(-3f, H - 0.3f, 8.5f), new Color(0.85f, 1f, 0.8f), 1.8f, 10);
        Kit.Light(new Vector3(3f, H - 0.3f, 12.5f), new Color(0.85f, 1f, 0.8f), 1.8f, 10);
        Kit.Plate("SCP-039 ENCLOSURE\nKEEP NOISE TO A MINIMUM", new Vector3(-3.6f, 3.0f, Wall - WallT / 2 - 0.004f), 180, 0.65f, AnnexPlates.Style.Caution);
        Kit.Plate("SCP-039-A", new Vector3(CellX - WallT / 2 - 0.004f, 2.0f, 1.0f), -90, 0.4f, AnnexPlates.Style.Steel);

        // the jungle (user 2026-12-12: "model the env a bit more"): forest floor, real trees with vines and rope
        // lines between them, bushes and grass, fallen logs, boulders, a climbing frame and a feeding trough
        var floorMat = AnnexKit.Mat("GFX\\map\\forest\\forestfloor.jpg");
        floorMat = (StandardMaterial3D)floorMat.Duplicate(); floorMat.Uv1Scale = new Vector3(4, 4, 1);
        Kit.Box(new Vector3(0, 0.01f, (Wall + Depth) / 2), new Vector3(Width - 0.1f, 0.02f, Depth - Wall - 0.3f), floorMat, 1f, false);
        var rng = new System.Random(39);
        float R() => (float)rng.NextDouble();
        var vine = AnnexMesh.Solid(new Color(0.2f, 0.32f, 0.12f), 0.9f);
        var rope = AnnexMesh.Solid(new Color(0.55f, 0.45f, 0.3f), 0.95f);
        var treeSpots = new[] { (-4.5f, 8f), (3.5f, 7.5f), (-1.5f, 12.5f), (4.8f, 13.5f), (-5.2f, 14.2f) };
        var tops = new List<Vector3>();
        int ti = 0;
        foreach (var (x, z) in treeSpots)
        {
            var tips = Tree(new Vector3(x, 0.02f, z), 2.6f + R() * 0.6f, 390 + ti++, H, 1.1f, 0.2f);
            tops.Add(new Vector3(x, 2.4f, z));
            _obstacles.Add((new Vector3(x, 0, z), 0.9f));
            for (int v = 0; v < 4 && v < tips.Count; v++)
            {
                var tp = tips[rng.Next(tips.Count)];
                AnnexMesh.Tube(Root, new[] { tp, tp + new Vector3(R() * 0.2f - 0.1f, -0.8f, R() * 0.2f - 0.1f), tp + new Vector3(R() * 0.3f - 0.15f, -1.6f - R() * 0.6f, R() * 0.3f - 0.15f) }, t => 0.016f * (1 - t * 0.5f), vine, 10, 5);
            }
        }
        // rope lines from tree to tree, sagging, for the troop to swing along
        for (int i = 0; i + 1 < tops.Count; i++)
        {
            var a = tops[i]; var b = tops[i + 1];
            AnnexMesh.Tube(Root, new[] { a, (a + b) / 2 - Vector3.Up * 0.6f, b }, _ => 0.022f, rope, 16, 6);
        }
        var rock = AnnexMesh.Tex("bone.png", 0.8f, 0.95f, 0, new Color(0.5f, 0.49f, 0.45f));
        foreach (var (x, z, sz) in new[] { (1.2f, 9.5f, 0.6f), (-3f, 11f, 0.45f), (5.5f, 10.5f, 0.5f), (0f, 14.8f, 0.7f) })
        {
            AnnexMesh.Blob(Root, new Vector3(x, sz * 0.3f, z), sz, rock, new Vector3(1.3f, 0.7f, 1f), (int)(x * 13 + z), 0.25f);
            Kit.Collider(new Vector3(x, sz * 0.35f, z), new Vector3(sz * 2.2f, sz * 0.7f, sz * 1.6f));
            _obstacles.Add((new Vector3(x, 0, z), sz * 1.3f + 0.3f));
        }
        // bushes and grass tufts
        for (int i = 0; i < 26; i++)
        {
            var at = new Vector3(R() * (Width - 1.2f) - (Width - 1.2f) / 2, 0.02f, Wall + 0.8f + R() * (Depth - Wall - 1.4f));
            if (_obstacles.Any(o => new Vector2(o.at.X - at.X, o.at.Z - at.Z).Length() < o.r)) continue;
            float sz = i % 3 == 0 ? 0.9f + R() * 0.4f : 0.45f + R() * 0.2f;
            LeafClump(at + Vector3.Up * sz * 0.42f, sz, rng);
        }
        // fallen logs
        var bark = AnnexKit.Mat("tree1.jpg");
        foreach (var (a, b) in new[] { (new Vector3(-2.6f, 0.16f, 8.6f), new Vector3(-0.6f, 0.2f, 9.4f)), (new Vector3(2.0f, 0.14f, 12.2f), new Vector3(3.4f, 0.14f, 11.0f)) })
        {
            AnnexMesh.Tube(Root, new[] { a, (a + b) / 2 + Vector3.Up * 0.03f, b }, t => 0.17f - t * 0.04f, bark, 10, 12);
            Kit.Collider((a + b) / 2, new Vector3(Mathf.Abs(b.X - a.X) + 0.3f, 0.35f, Mathf.Abs(b.Z - a.Z) + 0.3f));
            _obstacles.Add(((a + b) / 2, 1.0f));
        }
        // a climbing frame of lashed poles, and the feeding trough by the door
        var pole = AnnexMesh.Solid(new Color(0.45f, 0.33f, 0.2f), 0.9f);
        var cf = new Vector3(-1.8f, 0, 14.6f);
        foreach (var (dx, dz) in new[] { (-0.8f, -0.5f), (0.8f, -0.5f), (-0.8f, 0.5f), (0.8f, 0.5f) })
            Kit.Cylinder(cf + new Vector3(dx, 1.2f, dz), 0.05f, 2.4f, pole, true);
        foreach (float y in new[] { 0.9f, 1.7f, 2.3f })
        {
            AnnexMesh.Cyl(Root, cf + new Vector3(0, y, -0.5f), 0.035f, 1.7f, pole, new Vector3(0, 0, 90), 8);
            AnnexMesh.Cyl(Root, cf + new Vector3(0, y, 0.5f), 0.035f, 1.7f, pole, new Vector3(0, 0, 90), 8);
        }
        Kit.Box(cf + new Vector3(0, 2.32f, 0), new Vector3(1.7f, 0.05f, 1.1f), AnnexMesh.Solid(new Color(0.4f, 0.3f, 0.18f), 0.9f), 1f, false);
        _obstacles.Add((cf, 1.2f));
        var trough = new Vector3(-4.2f, 0, Wall + 1.2f);
        Kit.Box(trough + new Vector3(0, 0.2f, 0), new Vector3(1.4f, 0.4f, 0.5f), AnnexMesh.Solid(new Color(0.45f, 0.46f, 0.48f), 0.5f, 0.6f), 1f, true);
        Kit.Box(trough + new Vector3(0, 0.405f, 0), new Vector3(1.3f, 0.01f, 0.4f), AnnexMesh.Solid(new Color(0.3f, 0.45f, 0.15f), 0.9f), 1f, false);   // greens
        for (int i = 0; i < 6; i++) AnnexMesh.Blob(Root, trough + new Vector3(-0.5f + i * 0.2f, 0.44f, R() * 0.2f - 0.1f), 0.05f, AnnexMesh.Solid(new Color(0.85f, 0.75f, 0.2f), 0.6f), new Vector3(2.2f, 0.8f, 0.8f), 40 + i, 0.1f);
        _obstacles.Add((trough, 1.0f));
        // where the troop can wander: open ground, clear of everything above
        for (float x = -hw + 0.8f; x <= hw - 0.8f; x += 0.9f)
            for (float z = Wall + 1.0f; z <= Depth - 0.8f; z += 0.9f)
                if (!_obstacles.Any(o => new Vector2(o.at.X - x, o.at.Z - z).Length() < o.r)) _open.Add(new Vector3(x, 0, z));
        // the observation room
        Model("console", new Vector3(-2.4f, 0, Wall - 0.75f), 0, true);
        Doc("Document SCP-039", DocText, new Vector3(-1.8f, 1.13f, Wall - 0.8f));
        Doc("039-A Interview Notes", Notes, new Vector3(-hw + 0.6f, 0.02f, 1.4f));
        Item("9V Battery", "bat", new Vector3(-hw + 0.5f, 0.02f, 3.4f));
        Item("9V Battery", "bat", new Vector3(-2.9f, 1.13f, Wall - 0.6f));
        // 039-A's cell: a bed, a chair, a radio; him, calm, facing the wall he listens through
        Model("bed", new Vector3(hw - 0.6f, 0, 3.2f), 0, true);
        _blind = Human(NpcHuman.Kind.ClassD, new Vector3(4.2f, 0, 1.6f), 90, "SCP-039-A");
        _blind.Reskin("civ007.jpg");
        // he routes like the facility's other people (user 2026-12-12): the peaceful brain (no aggression, no keycard),
        // so he wanders his cell and beyond through open doors and flees what he hears coming; still talkable
        _blind.MakeAutonomous(HumanRole.Scientist, _blind.GlobalPosition, 0);
        _blind.Aggression = 0;
        Click(_blind, 1.8f, TalkBlind);

        // the troop: three of them (user 2026-12-12)
        for (int i = 0; i < 3; i++)
        {
            var m = MakeMonkey();
            m.G = W(_open.Count > 0 ? _open[Rand(0, _open.Count - 1)] : new Vector3(Rnd(-5, 5), 0, Rnd(Wall + 1.5f, Depth - 1)));
            m.Yaw = Rnd(0, Mathf.Tau);
            m.Phase = Rnd(0, 10);
            m.T = Rnd(0, 140);
            _troop.Add(m); NavMarks.Add(m.Node, "039");
        }
        Electronics.Jams.Add(d => _live != null && _live._pried.Contains(d));
        Loop("SFX\\Ambient\\Zone2\\Ambient4.ogg", new Vector3(0, 2, 10), 12f, -14);
    }

    int _pose = -1;
    static Material? _furR, _furG, _furW, _furB;
    /// <summary>Fur: the colour broken up by a fine streaky noise (matte), so it reads as hair rather than plastic.</summary>
    static Material Fur(Color c, int seed)
    {
        var noise = new FastNoiseLite { Seed = seed, Frequency = 0.09f, FractalOctaves = 3 };
        var tex = new NoiseTexture2D { Noise = noise, Width = 128, Height = 128, Seamless = true,
            ColorRamp = new Gradient { Colors = new[] { c.Darkened(0.35f), c, c.Lightened(0.18f) }, Offsets = new[] { 0f, 0.55f, 1f } } };
        return new StandardMaterial3D { AlbedoTexture = tex, Roughness = 1f, Uv1Scale = new Vector3(3, 6, 1), TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
    }

    /// <summary>A proboscis monkey (user 2026-12-12: "model the monkeys better", "a little more"): red-brown back and
    /// cap, grey limbs and rump, a pale ruff round the neck and a cream pot belly; jointed arms and legs with
    /// knees and elbows, fingers and toes; a long pale tail; a round head with the great drooping nose - and smooth
    /// bare skin where its eyes should be.</summary>
    Monkey MakeMonkey()
    {
        var m = new Monkey();
        m.Node = new Node3D();
        Root.AddChild(m.Node);
        int sd = _troop.Count * 11 + 3;
        var fur = _furR ??= Fur(new Color(0.62f, 0.32f, 0.15f), 391);
        var grey = _furG ??= Fur(new Color(0.58f, 0.56f, 0.52f), 392);
        var cream = _furW ??= Fur(new Color(0.86f, 0.8f, 0.68f), 393);
        var cap = AnnexMesh.Solid(new Color(0.45f, 0.2f, 0.09f), 1f);
        var skin = AnnexMesh.Solid(new Color(0.86f, 0.58f, 0.46f), 0.55f);
        var dark = AnnexMesh.Solid(new Color(0.2f, 0.15f, 0.13f), 0.8f);
        // body (user 2026-12-12: "too spherical", parts showing through): one smooth torso along a curved spine - narrow
        // hips, the pot belly slung low in the middle, a deep chest rising to the shoulders, a short neck - instead of
        // overlapping balls; the rump is rounded off with a small cap
        var spine = new[] { new Vector3(0, 0.47f, 0.3f), new Vector3(0, 0.44f, 0.14f), new Vector3(0, 0.45f, -0.04f), new Vector3(0, 0.55f, -0.22f), new Vector3(0, 0.64f, -0.32f) };
        var torso = AnnexMesh.Tube(m.Node, spine, t => 0.06f + 0.085f * Mathf.Sin(Mathf.Pi * Mathf.Pow(t, 0.8f)), fur, 28, 16);
        torso.Scale = new Vector3(0.85f, 1, 1);   // a little narrower than deep
        AnnexMesh.Tube(m.Node, new[] { new Vector3(0, 0.375f, 0.12f), new Vector3(0, 0.36f, -0.02f), new Vector3(0, 0.39f, -0.15f) }, t => 0.03f + 0.065f * Mathf.Sin(Mathf.Pi * t), _furB ??= Fur(new Color(0.8f, 0.55f, 0.32f), 394), 16, 14);   // the belly, hanging under
        AnnexMesh.Ball(m.Node, spine[0], 0.062f, fur, new Vector3(0.85f, 1, 1));   // the rump closes the torso off
        // head
        var head = new Node3D { Position = new Vector3(0, 0.68f, -0.38f) };
        m.Node.AddChild(head); m.Head = head;
        AnnexMesh.Blob(head, Vector3.Zero, 0.1f, fur, new Vector3(1, 1.05f, 1), sd + 4, 0.06f);
        AnnexMesh.Blob(head, new Vector3(0, 0.045f, 0.01f), 0.085f, cap, new Vector3(1.1f, 0.55f, 1.05f), sd + 9, 0.12f);         // darker cap
        AnnexMesh.Blob(head, new Vector3(0, -0.02f, -0.07f), 0.065f, skin, new Vector3(1.1f, 1f, 0.7f), sd + 5, 0.05f);          // the bare face
        AnnexMesh.Blob(head, new Vector3(0, 0.025f, -0.105f), 0.042f, skin, new Vector3(1.45f, 0.5f, 0.5f), sd + 6, 0.04f);      // smooth skin, no eyes
        AnnexMesh.Blob(head, new Vector3(0, 0.05f, -0.1f), 0.04f, fur, new Vector3(1.5f, 0.3f, 0.5f), sd + 12, 0.05f);           // brow
        var nose = AnnexMesh.Solid(new Color(0.9f, 0.55f, 0.45f), 0.5f);
        AnnexMesh.Tube(head, new[] { new Vector3(0, -0.005f, -0.11f), new Vector3(0, -0.04f, -0.15f), new Vector3(0, -0.1f, -0.15f) }, t => 0.022f + t * 0.026f, nose, 10, 12);   // the drooping nose
        for (int e = -1; e <= 1; e += 2) AnnexMesh.Ball(head, new Vector3(e * 0.012f, -0.115f, -0.155f), 0.008f, dark);         // nostrils
        AnnexMesh.Ball(head, new Vector3(0, -0.105f, -0.075f), 0.025f, dark, new Vector3(1.3f, 0.45f, 0.8f));                     // mouth
        AnnexMesh.Blob(head, new Vector3(0, -0.075f, -0.02f), 0.05f, fur, new Vector3(1.2f, 0.6f, 0.9f), sd + 13, 0.2f);         // jowls
        for (int e = -1; e <= 1; e += 2) AnnexMesh.Ball(head, new Vector3(e * 0.098f, 0.01f, 0.0f), 0.024f, skin, new Vector3(0.45f, 1, 0.8f));   // ears
        // limbs: upper (red-brown at the top, grey below) and lower segments, a knee/elbow joint, hands and feet with digits
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2; float sx = i % 2 == 0 ? -1 : 1;
            var hip = new Node3D { Position = new Vector3(sx * 0.075f, front ? 0.55f : 0.46f, front ? -0.22f : 0.2f) };
            m.Node.AddChild(hip);
            float up = front ? 0.24f : 0.22f, lo = front ? 0.26f : 0.21f;
            // the upper limb flares into the body like a shoulder or thigh, its top buried in the torso
            AnnexMesh.Tube(hip, new[] { new Vector3(-sx * 0.02f, 0.03f, 0), new Vector3(sx * 0.02f, -up * 0.45f, front ? 0.01f : -0.02f), new Vector3(sx * 0.03f, -up, 0) }, t => 0.058f - t * 0.026f, front ? fur : grey, 10, 10);
            var knee = new Node3D { Position = new Vector3(sx * 0.03f, -up, 0) };
            hip.AddChild(knee);
            AnnexMesh.Ball(knee, Vector3.Zero, 0.031f, grey);
            AnnexMesh.Tube(knee, new[] { Vector3.Zero, new Vector3(0, -lo * 0.5f, 0), new Vector3(0, -lo, 0) }, t => 0.033f - t * 0.01f, grey, 8, 8);
            var foot = new Vector3(0, -lo + 0.015f, -0.03f);
            AnnexMesh.Blob(knee, foot, 0.03f, dark, new Vector3(1f, 0.45f, 1.6f), sd + 30 + i, 0.1f);
            for (int f = 0; f < 4; f++)
                AnnexMesh.Tube(knee, new[] { foot + new Vector3((f - 1.5f) * 0.012f, 0, -0.035f), foot + new Vector3((f - 1.5f) * 0.014f, -0.008f, -0.06f), foot + new Vector3((f - 1.5f) * 0.014f, -0.014f, -0.07f) }, _ => 0.0055f, dark, 4, 5);
            m.Legs[i] = hip; m.Knees[i] = knee;
        }
        m.Tail = new Node3D { Position = new Vector3(0, 0.52f, 0.33f) };
        m.Node.AddChild(m.Tail);
        AnnexMesh.Tube(m.Tail, new[] { Vector3.Zero, new Vector3(0, 0.05f, 0.25f), new Vector3(0.05f, -0.1f, 0.5f), new Vector3(0.02f, -0.3f, 0.62f), new Vector3(-0.06f, -0.4f, 0.56f) }, t => 0.03f - t * 0.012f, cream, 20, 7);
        AnnexMesh.Blob(m.Tail, new Vector3(-0.06f, -0.42f, 0.55f), 0.03f, cream, new Vector3(1, 1.4f, 1), sd + 40, 0.3f);   // the tuft
        m.Body = new MonkeyBody { Owner = this, M = m, CollisionLayer = 8, CollisionMask = 0 };
        m.Body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.36f, 0.5f, 0.75f) }, Position = new Vector3(0, 0.45f, -0.05f) });
        m.Node.AddChild(m.Body);
        IMeleeable.All.Add(m.Body);
        m.Body.TreeExiting += () => IMeleeable.All.Remove(m.Body);
        return m;
    }

    // ---------------------------------------------------------------- the troop

    Vector3 Home => W(new Vector3(0, 0, (Wall + Depth) / 2));

    public override System.Collections.Generic.IEnumerable<Vector3>? CoastBodies => System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(_troop, m => GodotObject.IsInstanceValid(m.Node)), m => m.Node.GlobalPosition);   // think-rate LOD: checked to run on elapsed time

    public override void Tick(float ft)
    {
        var pp = Player.GlobalPosition;
        // noise: sprinting is loud, walking is quiet, crouching is silent; something dropped is loud
        float moved = new Vector2(pp.X - _lastPlayer.X, pp.Z - _lastPlayer.Z).Length() / Mathf.Max(ft, 0.001f);
        _lastPlayer = pp;
        int count = Inv.Slots.Count(i => i != null);
        float noise = Player.Crouch ? 0 : Player.CurrSpeed > 0.03f ? 16 : moved > 0.008f ? 5 : 0;
        if (Scp040.Live is { Singing: true }) noise = Mathf.Min(noise, 2);   // 040-1c's song covers footsteps
        if (count < _lastCount) noise = Mathf.Max(noise, 14);
        _lastCount = count;
        if (moved < 0.002f && !Player.Crouch) _stillT += ft; else _stillT = 0;
        if ((_tapT -= ft) <= 0) { _tapT = 70 * Rnd(3, 8); if (_troop.FirstOrDefault(m => m.G.DistanceTo(pp) < 14) is { } tm) Sound("SFX\\Interact\\Button.ogg", L(tm.G + Vector3.Up * 0.3f), 8, 0.25f); }

        if (_pose >= 0 && _troop.Count > 0)
        {
            var pm = _troop[0];
            var f = -Player.Camera.GlobalBasis.Z with { Y = 0 };
            var at = Player.GlobalPosition + f.Normalized() * 1.1f;
            pm.G = at;
            pm.Node.GlobalPosition = new Vector3(at.X, AnnexWorld.Floor(A, at + Vector3.Up * 0.5f), at.Z);
            pm.Node.GlobalRotation = new Vector3(0, Mathf.Atan2(f.X, f.Z) + _pose * Mathf.Pi / 2, 0);
        }
        foreach (var m in _troop) if (_pose >= 0 && m == _troop[0]) continue; else if (m.Mode == Mode.Dead) DeadTick(m, ft); else MonkeyTick(m, ft, pp, noise);
        Sabotage(ft);
    }

    /// <summary>SCP-040 reshapes any monkey brought into her room into a friend that stays one.</summary>
    public void Reshape(Scp040 girl)
    {
        foreach (var m in _troop)
            if (m.Mode != Mode.Friend && m.Mode != Mode.Fix && girl.InRoom(m.G))
            {
                m.Mode = Mode.Friend; m.T = 0;
                foreach (var mi in m.Node.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                    if (mi.MaterialOverride is StandardMaterial3D sm) mi.MaterialOverride = new StandardMaterial3D { AlbedoColor = sm.AlbedoColor.Lerp(new Color(0.85f, 0.75f, 0.6f), 0.5f), Roughness = 1f };
                Say("The girl catches the monkey's paw and strokes it. Its pink, eyeless face softens into fur, and two dark eyes open in it. It climbs into your arms, purring.", 6);
                GD.Print("[039] reshaped by 040");
            }
    }

    /// <summary>The player hurt a monkey: it shrieks and flinches; the troop turns on whoever did it (they always
    /// do, in the article, when one of them is threatened). At 0 it dies.</summary>
    void Hurt(Monkey m, float dmg, Vector3 from, bool shove = false)
    {
        if (m.Mode == Mode.Dead) return;
        m.Hp -= dmg; m.Hurt = 20;
        var away = (m.G - from); away.Y = 0;
        if (away.LengthSquared() > 1e-4f) m.G += away.Normalized() * (shove ? 0.6f : 0.2f);
        if (m.Hp <= 0)
        {
            m.Mode = Mode.Dead; m.T = 0;
            DropLoot(m);
            m.Loot = null;
            m.Body.CollisionLayer = 0;
            Sound("SFX\\Character\\D9341\\Damage4.ogg", L(m.G + Vector3.Up * 0.3f), 8, 0.6f);
            GD.Print("[039] a monkey was killed");
        }
        else Sound("SFX\\Character\\D9341\\Damage2.ogg", L(m.G + Vector3.Up * 0.3f), 8, 0.5f);
        // the rest of the troop comes for you
        foreach (var o in _troop)
            if (o.Mode is not (Mode.Dead or Mode.Fix) && o.G.DistanceTo(m.G) < 14) { o.Mode = Mode.Hunt; o.Goal = Player.GlobalPosition; o.T = 70 * 10; }
    }

    /// <summary>A dead monkey: it rolls onto its side and stays there, legs and tail still.</summary>
    void DeadTick(Monkey m, float ft)
    {
        m.T = Mathf.Min(1, m.T + ft / 25f);
        // rolled about the body's own line, not its feet (user 2026-12-12: the bodies fell over through the ground):
        // the torso (its spine ~0.47 m up, ~0.12 m half-width) comes down on its flank where it stood, resting on the floor
        float roll = Mathf.Pi / 2 * m.T, sn = Mathf.Sin(roll);
        var side = new Basis(Vector3.Up, m.Yaw) * Vector3.Right;
        var at = m.G + side * 0.47f * sn;
        m.Node.GlobalPosition = new Vector3(at.X, AnnexWorld.Floor(A, m.G + Vector3.Up * 0.5f) + 0.12f * sn, at.Z);
        m.Node.GlobalRotation = new Vector3(0, m.Yaw, roll);
    }

    List<DoorNode>? _nearDoors;
    /// <summary>Doors a monkey could reach on its leash (doors don't move: found once).</summary>
    List<DoorNode> NearDoors() => _nearDoors ??= Facility.Doors.Where(dd => dd.GlobalPosition.DistanceTo(Home) < Leash + 6).ToList();

    void MonkeyTick(Monkey m, float ft, Vector3 pp, float noise)
    {
        if (m.Hurt > 0) { m.Hurt -= ft; m.Node.GlobalPosition = new Vector3(m.G.X, m.Node.GlobalPosition.Y, m.G.Z); return; }   // flinching
        m.T -= ft;
        float d = m.G.DistanceTo(pp);
        // they hear you
        if (noise > 0 && d < noise && m.Mode is Mode.Idle or Mode.Hunt or Mode.Curious) { m.Mode = Mode.Hunt; m.Goal = pp; m.T = 70 * 8; }
        float speed = 0;
        // out of the enclosure long enough (user 2026-12-12: "return to their chamber after enough time has passed"):
        // once the chase or the run is over they go home; one stuck out there for minutes, unseen, finds its own way
        bool inside = InsideLocal(L(m.G), -0.2f);
        if (inside) m.Out = 0; else m.Out += ft;
        if (!inside && m.Out > 70 * 60 && m.Mode is Mode.Idle or Mode.Curious) { m.Mode = Mode.Home; m.Walk.Path.Clear(); GD.Print("[039] a monkey heads back to the enclosure"); }
        if (!inside && m.Out > 70 * 240 && d > 15 && !PlayerInside)
        { m.G = _open.Count > 0 ? W(_open[Rand(0, _open.Count - 1)]) : Home; m.Out = 0; m.Mode = Mode.Idle; m.Walk.Path.Clear(); GD.Print("[039] a lost monkey is back in the enclosure"); }
        switch (m.Mode)
        {
            case Mode.Home:
                m.Goal = Home; speed = 1.8f;
                if (inside && m.G.DistanceTo(Home) < 3) { m.Mode = Mode.Idle; m.T = 0; }
                break;
            case Mode.Idle:
                if (m.T <= 0 || m.G.DistanceTo(m.Goal) < 0.5f)
                {
                    m.T = 70 * Rnd(2, 6);
                    // somewhere clear in the enclosure, not too far (inside a rock or a tree they'd stick forever)
                    var here = L(m.G);
                    var near = _open.Where(o => o.DistanceTo(here) < 5).ToList();
                    m.Goal = near.Count > 0 ? W(near[Rand(0, near.Count - 1)]) : _open.Count > 0 ? W(_open[Rand(0, _open.Count - 1)]) : Home;
                }
                speed = 0.8f;
                // a still, quiet person nearby: one comes close to see what you are
                if (_stillT > 70 * 3 && d < 6 && !_troop.Any(o => o.Mode is Mode.Curious or Mode.Friend)) { m.Mode = Mode.Curious; m.T = 70 * 12; }
                break;
            case Mode.Hunt:
                speed = 3.2f;
                if (d < 0.8f) { Grab(m); break; }
                if (m.T <= 0) m.Mode = Mode.Idle;
                break;
            case Mode.Curious:
                m.Goal = pp; speed = 0.6f;
                if (d < 0.9f)
                {
                    m.Mode = Mode.Friend; m.T = 70 * 40;
                    Say("A monkey reaches out and pats your leg, then your hand, very gently. It waits. (Hold out a battery or a tool to give it something to fix.)", 6);
                }
                if (m.T <= 0 || _stillT == 0 && d > 3) m.Mode = Mode.Idle;
                break;
            case Mode.Friend:
                m.Goal = pp; speed = d > 1.5f ? 1.4f : 0;
                if (m.T <= 0) m.Mode = Mode.Idle;
                break;
            case Mode.Flee:
                speed = 3.8f;
                if (m.T <= 0 || m.G.DistanceTo(m.Goal) < 0.6f)
                {
                    DropLoot(m);
                    m.Loot = null; m.Mode = Mode.Idle;
                }
                break;
            case Mode.Fix:
                speed = 2.6f;
                if (m.G.DistanceTo(m.Goal) < 1.0f && m.T > 70 * 3) m.T = 70 * 3;   // there: fiddle for a few seconds
                if (m.T <= 0) { FinishFix(m); m.Mode = Mode.Idle; }
                break;
        }
        // leashed to the enclosure's surroundings
        if (m.G.DistanceTo(Home) > Leash && m.Mode != Mode.Fix) m.Goal = Home;
        if (speed > 0)
        {
            var next = m.Walk.Advance(A, m.G, m.Goal, speed * ft / 70f, ft);   // speed in m/s
            // they shove doors open as they go
            // (only the doors within their leash: the whole facility's ~1400 per monkey per tick was 3 ms; 2026-12-13)
            if (m.Mode is not Mode.Friend)
                foreach (var door in NearDoors())
                    if (!door.Open && !door.Locked && door.GlobalPosition.DistanceSquaredTo(next) < 1.0f) door.Open = true;
            var step = next - m.G;
            // stuck (a wall, a closed door, each other): after a second and a half, somewhere else
            if (step.Length() < speed * ft / 70f * 0.2f) m.Stuck += ft; else m.Stuck = 0;
            if (m.Stuck > 105)
            {
                m.Stuck = 0; m.Walk.Path.Clear();
                if (m.Mode is Mode.Idle or Mode.Curious) { m.T = 0; m.Goal = _open.Count > 0 ? W(_open[Rand(0, _open.Count - 1)]) : Home; }
                else next = m.G + new Vector3(Rnd(-0.3f, 0.3f), 0, Rnd(-0.3f, 0.3f));   // shuffle sideways and try again
            }
            if (step.LengthSquared() > 1e-6f) m.Yaw = Mathf.LerpAngle(m.Yaw, Mathf.Atan2(-step.X, -step.Z), 0.2f);
            m.G = next;
            m.Phase += ft * speed * 0.25f;
        }
        // the floor ray only when it moved (one per monkey per tick otherwise)
        if (speed > 0 || m.FloorAt.DistanceSquaredTo(m.G) > 0.0004f) { m.FloorY = AnnexWorld.Floor(A, m.G + Vector3.Up * 0.5f); m.FloorAt = m.G; }
        m.Node.GlobalPosition = new Vector3(m.G.X, m.FloorY, m.G.Z);
        m.Node.GlobalRotation = new Vector3(0, m.Yaw, 0);
        if (d > 40) return;   // too far to see their limbs move
        // gait: limbs swing from shoulder and hip, knees and elbows fold on the forward swing; the head bobs and looks about
        for (int i = 0; i < 4; i++)
        {
            float ph = m.Phase + (i % 3 == 0 ? 0 : Mathf.Pi);
            float sw = speed > 0 ? Mathf.Sin(ph) * 32 : 0;
            m.Legs[i].RotationDegrees = new Vector3(sw, 0, 0);
            float fold = speed > 0 ? Mathf.Max(0, Mathf.Cos(ph)) * 38 : 0;
            m.Knees[i].RotationDegrees = new Vector3(i < 2 ? fold : -fold, 0, 0);
        }
        float tms = Time.GetTicksMsec() / 1000f + m.Phase;
        m.Head.RotationDegrees = new Vector3((speed > 0 ? Mathf.Sin(m.Phase * 2) * 6 : 0), speed > 0 ? 0 : Mathf.Sin(tms * 0.6f) * 35, Mathf.Sin(tms * 0.9f) * 6);
        m.Tail.RotationDegrees = new Vector3(Mathf.Sin(Time.GetTicksMsec() / 400f + m.Phase) * 15, Mathf.Sin(Time.GetTicksMsec() / 700f) * 20, 0);
    }

    /// <summary>The monkey lets go of what it stole, on clear floor (user 2026-12-12: dropped items couldn't be picked up -
    /// let go among the rocks, trees or the climbing frame, they ended up inside a collider, out of reach of the pick ray).</summary>
    void DropLoot(Monkey m)
    {
        if (m.Loot == null || !GodotObject.IsInstanceValid(m.Loot)) return;
        var here = L(m.G);
        var at = m.G;
        if (InsideLocal(here, 0) && _open.Count > 0) at = W(_open.OrderBy(o => o.DistanceTo(here)).First());
        var it = m.Loot;
        it.GlobalPosition = new Vector3(at.X, AnnexWorld.Floor(A, at + Vector3.Up * 0.5f) + 0.05f, at.Z);
        it.Data.DropSpeed = 0; it.Data.Picked = false; it.Visible = true; it.Wake();
        GD.Print($"[039] a monkey drops {it.Data.Name} at {L(it.GlobalPosition):0.0}");
    }

    void Grab(Monkey m)
    {
        var take = Inv.Slots.Where(i => i != null && !Inv.IsWorn(i!)).Select(i => i!).ToList();
        Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f);
        if (take.Count == 0) { Say("Monkeys swarm over you, tugging at your empty pockets, and scatter again.", 4); m.Mode = Mode.Flee; m.Goal = Home; m.T = 70 * 6; return; }
        var it = take[Rng.Next(take.Count)];
        Inv.DropItem(it);
        it.Visible = false;
        it.Data.Picked = true;   // in the monkey's hands: not lying where you stood, to be picked up invisible
        m.Loot = it;
        m.Mode = Mode.Flee;
        m.T = 70 * 20;
        var away = m.G + (m.G - Player.GlobalPosition).Slide(Vector3.Up).Normalized() * 12;
        m.Goal = away;
        Say($"Hands everywhere - small, strong, clever hands. One of them tears the {it.Data.Name.ToLowerInvariant()} away and the troop bolts.", 5);
        GD.Print($"[039] a monkey steals {it.Data.Name}");
    }

    /// <summary>Panels prised off: a nearby door's reader dies and the light over it goes out.</summary>
    void Sabotage(float ft)
    {
        if ((_sabT -= ft) > 0) return;
        _sabT = 70 * Rnd(50, 110);
        var idle = _troop.Where(m => m.Mode == Mode.Idle).ToList();   // (dead ones are Mode.Dead)
        if (idle.Count == 0) return;
        var m = idle[Rng.Next(idle.Count)];
        var door = Facility.Doors.Where(dd => (dd.Data.KeyCard != 0 || dd.Data.Code != "") && !_pried.Contains(dd) && dd.GlobalPosition.DistanceTo(m.G) < 15).OrderBy(dd => dd.GlobalPosition.DistanceTo(m.G)).FirstOrDefault();
        if (door == null) return;
        _pried.Add(door);
        door.Open = true;
        AnnexWorld.BreakLight(A, door.GlobalPosition + Vector3.Up * 2.5f, 5);
        if (door.GlobalPosition.DistanceTo(Player.GlobalPosition) < 6) Say("Somewhere close a panel clatters to the floor and something sparks. Then the chattering.", 4);
        GD.Print($"[039] a monkey pries the panel off a door at {L(door.GlobalPosition):0.0}");
    }

    public override bool HeldClick(ItemNode held)
    {
        var friend = _troop.FirstOrDefault(m => m.Mode == Mode.Friend && m.G.DistanceTo(Player.GlobalPosition) < 2.5f);
        if (friend == null) return false;
        if (held.Data.TempName is not ("bat" or "scp005" or "18vbat" or "killbat" or "coarsebat" or "finebat" or "veryfinebat" or "nav" or "radio"))
        {
            Say("The monkey sniffs it with its huge nose, and pushes it away.", 3);
            return true;
        }
        Inv.RemoveItem(held);
        // what it fixes: SCP-037's coils if they're failing, else a door the troop broke, else it just keeps the battery
        if (A.Modules.OfType<Scp037>().FirstOrDefault() is { } s37 && s37.NeedsFix)
        {
            friend.Mode = Mode.Fix; friend.FixWhat = "037"; friend.Goal = s37.W(new Vector3(-Width / 2 + 0.6f, 0, 2.2f)); friend.T = 70 * 40;
        }
        else if (_pried.OrderBy(dd => dd.GlobalPosition.DistanceTo(friend.G)).FirstOrDefault() is { } dr)
        {
            friend.Mode = Mode.Fix; friend.FixWhat = "door"; friend.FixDoor = dr; friend.Goal = dr.GlobalPosition; friend.T = 70 * 40;
        }
        else { friend.Mode = Mode.Idle; Say("The monkey takes it, turns it over, licks the contacts, and wanders off pleased with itself.", 5); return true; }
        Say("The monkey snatches it, chatters, and scampers off with purpose.", 4);
        GD.Print($"[039] a friendly monkey goes to fix {friend.FixWhat}");
        return true;
    }

    void FinishFix(Monkey m)
    {
        if (m.FixWhat == "door" && m.FixDoor != null) { _pried.Remove(m.FixDoor); if (m.FixDoor.GlobalPosition.DistanceTo(Player.GlobalPosition) < 6) Say("The monkey jams the panel back over the reader and thumps it twice. The light on it turns green.", 5); }
        if (m.FixWhat == "037" && A.Modules.OfType<Scp037>().FirstOrDefault() is { } s37) { s37.MonkeyFix(); if (m.G.DistanceTo(Player.GlobalPosition) < 6) Say("Under the coil console, small hands work fast. The breaker clunks; the coil readout climbs.", 5); }
        GD.Print($"[039] monkey fixed {m.FixWhat}");
        m.FixDoor = null; m.FixWhat = "";
    }

    // ---------------------------------------------------------------- 039-A

    void TalkBlind()
    {
        var root = Player.GetParent();
        var scps = root?.GetChildren().OfType<Node3D>().Where(n => n is Npc173 or Npc106 or Npc096 && n.Visible).ToList() ?? new();
        string warn;
        if (scps.Count == 0) warn = "\"It's quiet. Just the troop, tapping. Nothing heavy moving. Nothing that drags.\"";
        else
        {
            var s = scps.OrderBy(n => n.GlobalPosition.DistanceTo(Player.GlobalPosition)).First();
            var d = s.GlobalPosition - Player.GlobalPosition;
            int corr = Mathf.Max(1, (int)(d.Length() / 16));
            string dir = Mathf.Abs(d.X) > Mathf.Abs(d.Z) ? (d.X > 0 ? "east" : "west") : (d.Z < 0 ? "north" : "south");
            string what = s switch
            {
                Npc106 => "Something heavy is dragging itself", Npc096 => "Someone is crying - very softly - and it isn't a person",
                _ => "Stone is scraping on concrete, only when no one's looking",
            };
            warn = $"\"{what}, {(corr == 1 ? "one corridor" : $"{corr} corridors")} {dir} of us.{(d.Length() < 20 ? " Close. Too close. Don't make a sound." : "")}\"";
        }
        A.Ui.ShowDialog("", "SCP-039-A turns his face toward you without opening his eyes. " + warn, new[] { "What do you hear now?", "How do I calm the monkeys?", "Goodbye." }, i =>
        {
            if (i == 0) TalkBlind();
            else if (i == 1) A.Ui.ShowDialog("", "SCP-039-A: \"Be still. Be quiet. They're only curious. Let one touch you - and give it something to fiddle with. They love to fix things. They love to break them too.\"", new[] { "Back" }, _ => TalkBlind());
        });
    }

    public override string Describe() => $"troop {string.Join(",", _troop.GroupBy(m => m.Mode).Select(g => $"{g.Key}:{g.Count()}"))} pried {_pried.Count} still {_stillT / 70:0}s";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "hunt": foreach (var m in _troop.Where(x => x.Mode != Mode.Dead)) { m.Mode = Mode.Hunt; m.Goal = Player.GlobalPosition; m.T = 70 * 10; } break;
            case "pose": case "poseside": case "poseback":
                // model check: the first monkey stands frozen 1.1 m in front of you, facing you (or side-on / tail-on)
                _pose = arg == "pose" ? 0 : arg == "poseside" ? 1 : 2;
                Player.Teleport(W(new Vector3(0, 0, Wall + 2.0f)), RootYawDeg * Mathf.Pi / 180 + Mathf.Pi);
                Player.PitchDeg = 28;
                break;
            case "kill": foreach (var m in _troop.Take(2)) Hurt(m, 999, Player.GlobalPosition); break;
            case "corpse":
                // one killed where it stands, the camera looking down at it from the side once it has rolled over
                {
                    var m = _troop[0]; Hurt(m, 999, Player.GlobalPosition);
                    Root.GetTree().CreateTimer(1.5).Timeout += () =>
                    {
                        var eye = m.G + new Vector3(1.0f, 0, 0.6f); var d = m.G - eye;
                        Player.Teleport(new Vector3(eye.X, AnnexWorld.Floor(A, m.G + Vector3.Up * 0.5f), eye.Z), Mathf.Atan2(-d.X, -d.Z)); Player.PitchDeg = 40;
                        GD.Print($"[039] test: corpse at {m.Node.GlobalPosition:0.00}, floor {AnnexWorld.Floor(A, m.G + Vector3.Up * 0.5f):0.00}");
                    };
                }
                break;
            case "friend": { var m = _troop[0]; m.G = Player.GlobalPosition + new Vector3(0.6f, 0, 0); m.Mode = Mode.Friend; m.T = 70 * 60; } break;
            case "pry": _sabT = 0; Sabotage(1); break;
            case "steal":
                // a monkey snatches something, runs, is killed; then where the loot and body end up, and can it be picked up
                {
                    var m = _troop[0]; m.G = Player.GlobalPosition + new Vector3(0.5f, 0, 0); Grab(m);
                    var loot = m.Loot;
                    var t = Root.GetTree();
                    t.CreateTimer(2.0).Timeout += () => { Hurt(m, 999, Player.GlobalPosition); GD.Print($"[039] test: killed at {m.G:0.00}"); };
                    t.CreateTimer(5.0).Timeout += () =>
                    {
                        if (loot == null) return;
                        GD.Print($"[039] test: loot {loot.Data.Name} at {loot.GlobalPosition:0.00} visible {loot.Visible} picked {loot.Data.Picked} inWorld {Inv.WorldItems.Contains(loot)}; body at {m.Node.GlobalPosition:0.00} floor {AnnexWorld.Floor(A, m.G + Vector3.Up * 0.5f):0.00}");
                        var tp = loot.GlobalPosition + new Vector3(0, 0, 0.7f);
                        Player.Teleport(new Vector3(tp.X, Player.GlobalPosition.Y, tp.Z), 0); Player.PitchDeg = 50;
                    };
                    t.CreateTimer(6.0).Timeout += () => GD.Print($"[039] test: closest item {Inv.ClosestItem?.Data.Name ?? "none"}");
                }
                break;
        }
    }

    const string DocText = @"Item #: SCP-039

Object Class: Euclid

Special Containment Procedures: The SCP-039 troop (currently nine instances) is housed in the HCZ jungle enclosure. Personnel entering the enclosure are to move slowly and quietly and carry no tools. All door panels in the enclosure wing are to be fitted with tamper-proof screws, and checked daily.

SCP-039-A is housed in the adjoining cell and is to be treated courteously.

Description: SCP-039 are proboscis monkeys (Nasalis larvatus) with no eyes. They navigate and hunt entirely by sound, communicating by tapping on hard surfaces. Instances are extremely dexterous and intelligent, and have repeatedly disassembled locks, door panels and lighting fixtures. They also reassemble them, sometimes in working order.

SCP-039-A is a human male, blind from birth, recovered with the troop. His hearing is far beyond human norms. SCP-039-A has given accurate warnings of the movements of several SCPs at distances of over 100 m.";

    const string Notes = @"039-A INTERVIEW NOTES

He asked us to be quieter. We were whispering.

He says the troop isn't dangerous unless you're loud. ""They think loud things are food. Or toys. It's the same to them.""

He says if you stand very still they'll come to you. ""Give them something to hold. A battery. They like to put things back together.""

He told us the elevator in Sector 3 was failing two days before it failed.

He says there's something under the facility that drags itself. He says it's getting closer. He says it doesn't mind loud things at all.";
}
