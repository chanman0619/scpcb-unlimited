using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-026 "Afterschool Retention". The real building is a school, boarded up between
/// explorations; here the Foundation studies it through sleep: a sleep-research lab with cots and
/// monitors, and one D-class who never woke up. Lie on a free cot and you dream yourself into the
/// school: a foyer, a hall of classrooms where students in old uniforms sleep at their desks,
/// the janitor standing in his rats, faint singing that comes from nowhere, chalkboards that
/// change whenever you look away (and sometimes write something true: a door code, where something
/// is). Up the stairs, the third-floor hall goes on forever and keeps handing you back. The halls
/// rearrange themselves while you're gone. Leave by the foyer's front doors to wake on the cot;
/// whatever you picked up in there doesn't come with you. Stay too long and you don't leave at all.
/// </summary>
public sealed class Scp026 : AnnexModule
{
    public override string Number => "026";
    public override string Title => "Afterschool Retention";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 8f;
    public override Aabb? Realm => new Aabb(new Vector3(-9.6f, -151.6f, -1f), new Vector3(32.3f, 9f, 50f));   // measured with --annex-realms (2026-12-11)
    public override int EntranceKey => 3; // Euclid, no level in the article

    const float H = 3f, DH = 3.4f;
    static readonly bool NoBake = ScpcbD.Core.CmdArgs.All.Contains("--nobake");
    static readonly Vector3 D = new(0, -150, 0);       // the dream, far under the lab
    static readonly Vector3 D3 = new(20, -150, 0);     // the third floor
    const float DreamTicks = 70 * 240;
    static readonly Vector3[] Cots = { new(-3.2f, 0, 2.4f), new(-3.2f, 0, 5.5f), new(3.2f, 0, 5.5f) };
    const int SleeperCot = 0;

    bool _dreaming, _upstairs, _pushedSaid;
    float _dreamT, _boardT;
    int _cot = 1, _shifts;
    readonly List<(Label3D label, Vector3 at)> _boards = new();
    readonly List<Node3D> _sleepers = new();
    AudioStreamPlayer? _sing;

    public override (Vector3 eye, Vector3 at) Photo => Annex.PhotoMode && System.Environment.GetEnvironmentVariable("A26DREAM") == "1"
        ? (D + new Vector3(0, 0, 7.0f), D + new Vector3(0, 1.2f, 20f))
        : (new Vector3(1.8f, 0, 1.0f), new Vector3(-2.6f, 0.6f, 4.0f));

    public override void Build()
    {
        BuildLab();
        BuildDream();
        BuildThirdFloor();
    }

    // ---------------------------------------------------------------- the lab

    void BuildLab()
    {
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 3.8f), new Color(0.9f, 0.92f, 1f), 0.7f, 8);
        var frame = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.5f, 0.5f);
        var sheet = AnnexMesh.Solid(new Color(0.88f, 0.9f, 0.92f), 1f);
        for (int i = 0; i < Cots.Length; i++)
        {
            var c = Cots[i];
            Kit.Box(c + new Vector3(0, 0.45f, 0), new Vector3(0.85f, 0.08f, 1.95f), frame, 1f, true);
            Kit.Box(c + new Vector3(0, 0.52f, 0), new Vector3(0.8f, 0.06f, 1.9f), sheet, 1f, false);
            foreach (var lx in new[] { -0.38f, 0.38f }) foreach (var lz in new[] { -0.9f, 0.9f })
                Kit.Box(c + new Vector3(lx, 0.205f, lz), new Vector3(0.04f, 0.41f, 0.04f), frame, 1f, false);
            // the monitoring rig beside each cot: a console, a stand of leads
            Model("console", c + new Vector3(0, 0, 1.4f), 180, true, 0.55f);
            int idx = i;
            if (i != SleeperCot) Click(c + new Vector3(0, 0.7f, 0), 1.6f, () => Sleep(idx), () => !_dreaming);
        }
        // D-6625, asleep for eleven days
        var d = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210);
        d.Position = Cots[SleeperCot] + new Vector3(0, 0.72f, 0.95f);
        d.RotationDegrees = new Vector3(-90, 0, 0);
        d.Basis *= new Basis(Vector3.Up, Mathf.Pi); // turned about his own long axis: on his back, face up (user 2026-12-11)
        Root.AddChild(d);
        d.ArmsDown();   // by his sides (user 2026-12-11)
        d.Breathe = 0.006f;   // asleep, breathing (user 2026-12-13)
        Click(Cots[SleeperCot] + new Vector3(0, 0.8f, 0), 1.6f, () => Say("D-6625 lies perfectly still, eyes moving under the lids. The chart says eleven days. Sometimes his lips move, as if he's answering a question.", 6));
        Doc("Document SCP-026", DocText, new Vector3(Width / 2 - 0.5f, 0.02f, 1.3f));
        Doc("026 Exploration Logs", ExplLog, new Vector3(1.8f, 0.02f, 7.0f));
        Kit.Plate("SCP-026 SLEEP STUDY\nDO NOT WAKE SUBJECTS", new Vector3(0, 1.8f, Depth - 0.004f), 180, 0.8f, AnnexPlates.Style.Caution);
    }

    // ---------------------------------------------------------------- the dream

    void BuildDream()
    {
        var floor = AnnexMesh.Tex("vct026.png", 1f, 0.8f);                   // checkered school VCT
        var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.92f, 0.9f, 0.8f));
        var ceil = AnnexKit.Mat("ceiling.jpg", new Color(0.85f, 0.85f, 0.8f));
        var wood = AnnexKit.Mat("wood.jpg", new Color(0.55f, 0.38f, 0.24f));
        // the foyer, the hall of classrooms
        Kit.Room(D.X - 4, D.Z + 0, D.X + 4, D.Z + 6, D.Y, DH, floor, wall, ceil, new AnnexKit.Openings().Gap(2, D.X, 3.0f, 0, DH - 0.4f), floorTile: 1.2f);
        var hall = new AnnexKit.Openings();
        var rooms = new (float x0, float z0, bool east)[] { (1.6f, 9, true), (1.6f, 21, true), (-8.6f, 13, false), (-8.6f, 25, false) };
        foreach (var r in rooms) hall.Door(r.east ? 1 : 3, D.Z + r.z0 + 1.5f, 1.3f, 2.3f);
        // no reveals (user 2026-12-11: the frames z-fought the walls): the wall is a single face, and its 20 cm reveals stuck
        // out into the classrooms through the frames. Each doorway gets its own lining and casings instead (Doorway)
        Kit.Room(D.X - 1.6f, D.Z + 6, D.X + 1.6f, D.Z + 36, D.Y, DH, floor, wall, ceil, hall, skipSides: 1, floorTile: 1.2f, reveals: false);
        for (float z = 9; z < 36; z += 6) Kit.Light(D + new Vector3(0, DH - 0.15f, z), new Color(1f, 0.93f, 0.78f), 0.7f, 7);
        Kit.Light(D + new Vector3(0, DH - 0.15f, 3), new Color(1f, 0.93f, 0.78f), 0.9f, 8);

        // the front doors: wake up
        FrontEntrance();
        ClickBox(D + new Vector3(0, 1.25f, 0.1f), new Vector3(1.2f, 1.25f, 0.12f), 2.2f, Wake, () => _dreaming);

        // classrooms: desks in rows, sleepers in old uniforms, a chalkboard, the teacher's desk
        var uniform = new Color(0.2f, 0.22f, 0.35f);
        int boardIdx = 0;
        foreach (var r in rooms)
        {
            float x0 = r.x0, x1 = r.x0 + 7, z0 = r.z0, z1 = r.z0 + 6;
            Kit.Room(D.X + x0, D.Z + z0, D.X + x1, D.Z + z1, D.Y, DH, floor, wall, ceil, null, skipSides: r.east ? 8 : 2, floorTile: 1.2f);
            Classroom(x0, x1, z0, z1, r.east, boardIdx);
            Kit.Light(D + new Vector3((x0 + x1) / 2, DH - 0.15f, (z0 + z1) / 2), new Color(1f, 0.92f, 0.75f), 0.6f, 6);
            float face = r.east ? 90 : -90;                // the desks face the far wall's board
            float bx = r.east ? x1 - 0.12f : x0 + 0.12f;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 2; col++)
                {
                    float dx = r.east ? x0 + 1.4f + row * 1.6f : x1 - 1.4f - row * 1.6f;
                    float dz = z0 + 1.8f + col * 2.4f;
                    var dp = D + new Vector3(dx, 0, dz);
                    float toward = r.east ? 1 : -1;
                    SchoolDesk(dp, toward);
                    if ((row + col + boardIdx) % 3 != 1)
                    {
                        var f = AnnexFigure.Make("GFX\\npcs\\clerk.b3d", 210, uniform);
                        f.Position = dp + new Vector3(-toward * 0.2f, 0, 0);
                        f.RotationDegrees = new Vector3(0, face + 180, 0);
                        Root.AddChild(f);
                        f.Seat(0.44f, false);
                        f.Nod(-38);
                        _sleepers.Add(f);
                    }
                }
            // the chalkboard
            float yaw = r.east ? -90 : 90;
            Kit.Box(D + new Vector3(bx, 1.55f, (z0 + z1) / 2), new Vector3(0.05f, 1.3f, 3.2f), AnnexMesh.Solid(new Color(0.1f, 0.2f, 0.14f), 1f), 1f, false);
            var at = D + new Vector3(bx + (r.east ? -0.038f : 0.038f), 1.55f, (z0 + z1) / 2);
            // the slate itself: old dust and eraser arcs (user 2026-12-11: "could look like actual chalk")
            Panel(D + new Vector3(bx + (r.east ? -0.033f : 0.033f), 1.55f, (z0 + z1) / 2), yaw, new Vector2(3.18f, 1.28f), AnnexMesh.Tex("chalkboard026.png", 1f, 1f));
            var label = Kit.Sign("", at, yaw, 0.0032f, new Color(0.9f, 0.91f, 0.86f, 0.86f), 48);
            label.OutlineSize = 0; label.Width = 900; label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.Font = ChalkFont; label.FontSize = 56;
            // a faint halo of chalk dust round the strokes
            label.OutlineSize = 6; label.OutlineModulate = new Color(0.85f, 0.88f, 0.82f, 0.14f);
            label.Text = Chalk();
            _boards.Add((label, at));
            boardIdx++;
        }
        // the teacher's desk in the first room, an apple on it
        Kit.Box(D + new Vector3(7.2f, 0.38f, 12), new Vector3(0.8f, 0.76f, 1.6f), wood, 1f, true);
        Item("Apple", "apple026", D + new Vector3(7.2f, 0.8f, 12.3f));

        SchoolHall(rooms);

        // the janitor at the end of the hall, standing in his rats, never moving
        var jan = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, "GFX\\npcs\\janitor.jpg");   // CB's janitor (user 2026-12-11)
        jan.Position = D + new Vector3(-1.1f, 0, 33.5f);
        jan.RotationDegrees = new Vector3(0, -110, 0);
        Root.AddChild(jan);
        // his rats round his feet (user 2026-12-11: "model the rats a little more"), most facing in toward him
        for (int i = 0; i < 9; i++)
        {
            float ang = i * Mathf.Tau / 9 + Rnd(-0.3f, 0.3f), rr = Rnd(0.3f, 0.75f);
            var at = D + new Vector3(-1.1f + Mathf.Cos(ang) * rr, 0, 33.5f + Mathf.Sin(ang) * rr);
            var toJan = new Vector3(-1.1f, 0, 33.5f) + D - at;
            float yaw = Mathf.RadToDeg(Mathf.Atan2(toJan.X, toJan.Z)) + (Rng.Next(3) == 0 ? Rnd(90, 270) : Rnd(-40, 40));
            _rats.Add(Rat(at, yaw, Rnd(0.85f, 1.15f)));
        }
        Click(D + new Vector3(-1.1f, 1.5f, 33.5f), 1.8f, () => Say("The janitor doesn't look at you. \"Bell rang a long time ago,\" he says. \"Front doors are that way. Don't go up to three.\"", 6));
        // the stairs up
        _stairsDown = StairDoors(D + new Vector3(0, 0, 36), -1, "STAIRS  ↑ 2  3");
        ClickBox(D + new Vector3(0, 1.17f, 35.94f), new Vector3(0.75f, 1.17f, 0.08f), 2.2f, () => StartStairs(true), () => _dreaming && !_upstairs && _stairT < 0);
    }

    // ---------------------------------------------------------------- the janitor's rats

    sealed class RatParts { public Node3D Body = null!, Head = null!, Tail = null!; public float Phase, Yaw, Turn, TurnT; }
    readonly List<RatParts> _rats = new();
    static readonly Material RatFur = AnnexMesh.Solid(new Color(0.24f, 0.21f, 0.19f), 1f);
    static readonly Material RatFur2 = AnnexMesh.Solid(new Color(0.33f, 0.3f, 0.27f), 1f);
    static readonly Material RatSkin = AnnexMesh.Solid(new Color(0.62f, 0.45f, 0.43f), 0.7f);
    static readonly Material RatEye = AnnexMesh.Solid(new Color(0.02f, 0.01f, 0.01f), 0.08f, 0.3f);
    static readonly Material Whisker = AnnexMesh.Solid(new Color(0.75f, 0.72f, 0.68f), 0.6f);

    /// <summary>A rat, ~0.2 m nose to rump: a pear-shaped body, a tapered head with a pink nose, round ears, beady
    /// eyes, whiskers, little pink feet and a long tail curling on the floor. Facing +z of its node.</summary>
    RatParts Rat(Vector3 at, float yawDeg, float size)
    {
        var r = new RatParts { Phase = Rnd(0, 10), Yaw = yawDeg, TurnT = Rnd(70 * 2, 70 * 8) };
        r.Body = new Node3D { Position = at, RotationDegrees = new Vector3(0, yawDeg, 0), Scale = Vector3.One * size };
        Root.AddChild(r.Body);
        var fur = Rng.Next(3) == 0 ? RatFur2 : RatFur;
        // body: a lathe along +z (rump at z 0), flattened a bit
        var body = AnnexMesh.Lathe(new Vector2[] { new(0.001f, 0), new(0.026f, 0.012f), new(0.04f, 0.045f), new(0.042f, 0.08f), new(0.036f, 0.11f), new(0.026f, 0.13f), new(0.02f, 0.14f) }, 16);
        AnnexMesh.Inst(body, fur, r.Body, new Vector3(0, 0.038f, -0.07f), new Vector3(90, 0, 0), new Vector3(1, 1, 0.85f));
        // head: pivot at the neck, so it can sniff
        r.Head = new Node3D { Position = new Vector3(0, 0.045f, 0.065f) };
        r.Body.AddChild(r.Head);
        var head = AnnexMesh.Lathe(new Vector2[] { new(0.021f, 0), new(0.024f, 0.015f), new(0.019f, 0.035f), new(0.011f, 0.055f), new(0.004f, 0.066f), new(0.001f, 0.068f) }, 14);
        AnnexMesh.Inst(head, fur, r.Head, new Vector3(0, 0, 0), new Vector3(80, 0, 0), new Vector3(1, 1, 0.85f));
        AnnexMesh.Ball(r.Head, new Vector3(0, -0.012f, 0.067f), 0.0055f, RatSkin);          // the nose
        foreach (float sx in new[] { -1f, 1f })
        {
            AnnexMesh.Inst(new SphereMesh { Radius = 0.012f, Height = 0.024f, RadialSegments = 10, Rings = 5 }, RatSkin, r.Head, new Vector3(sx * 0.016f, 0.02f, 0.012f), new Vector3(0, sx * 30, sx * 25), new Vector3(1, 1, 0.25f));   // ears
            AnnexMesh.Ball(r.Head, new Vector3(sx * 0.0135f, 0.009f, 0.035f), 0.0042f, RatEye);
            for (int w = 0; w < 3; w++)   // whiskers fanning out from the snout
                AnnexMesh.Cyl(r.Head, new Vector3(sx * 0.03f, -0.008f + w * 0.003f, 0.055f - w * 0.004f), 0.0005f, 0.045f, Whisker, new Vector3(-6 + w * 6, 0, sx * (70 + w * 10)), 3);
        }
        // feet: four pink paws peeking out under the body
        foreach (float sx in new[] { -1f, 1f }) foreach (float fz in new[] { -0.035f, 0.045f })
            AnnexMesh.Inst(new SphereMesh { Radius = 0.009f, Height = 0.018f, RadialSegments = 8, Rings = 4 }, RatSkin, r.Body, new Vector3(sx * 0.03f, 0.005f, fz), null, new Vector3(1, 0.5f, 1.5f));
        // the tail: tapering segments curving away along the floor
        r.Tail = new Node3D { Position = new Vector3(0, 0.012f, -0.068f) };
        r.Body.AddChild(r.Tail);
        float curl = Rnd(-14, 14), seg = 0.026f, rad = 0.005f;
        var p = Vector3.Zero; float dir = 180;
        for (int k = 0; k < 8; k++)
        {
            var d = new Vector3(Mathf.Sin(Mathf.DegToRad(dir)), 0, Mathf.Cos(Mathf.DegToRad(dir)));
            var mid = p + d * seg / 2 + new Vector3(0, -0.0012f * k, 0);
            AnnexMesh.Cyl(r.Tail, mid, rad, seg + 0.004f, RatSkin, new Vector3(90, dir, 0), 6, rad * 0.82f);
            p += d * seg; rad *= 0.82f; dir += curl;
        }
        return r;
    }

    /// <summary>The rats sniff the air, and now and then one shuffles round to face somewhere else.</summary>
    void RatTick(float ft)
    {
        float t = (float)Time.GetTicksMsec() / 1000f;
        foreach (var r in _rats)
        {
            if (!GodotObject.IsInstanceValid(r.Body)) continue;
            float sn = Mathf.Sin(t * 9f + r.Phase) * Mathf.Max(0, Mathf.Sin(t * 0.7f + r.Phase));   // bursts of sniffing
            r.Head.RotationDegrees = new Vector3(-6 - 8 * sn, 12 * Mathf.Sin(t * 0.9f + r.Phase * 2), 0);
            r.Tail.RotationDegrees = new Vector3(0, 10 * Mathf.Sin(t * 0.6f + r.Phase), 0);
            if ((r.TurnT -= ft) <= 0) { r.TurnT = Rnd(70 * 3, 70 * 10); r.Turn = Rnd(-50, 50); }
            float target = r.Yaw + r.Turn;
            var rot = r.Body.RotationDegrees;
            rot.Y = Mathf.MoveToward(rot.Y, target, 1.6f * ft);
            r.Body.RotationDegrees = rot;
        }
    }

    // ---------------------------------------------------------------- the school's dressing (user 2026-12-11: "look like a school")

    static readonly Material Metal026 = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.22f), 0.6f);
    static readonly Material Desk026 = AnnexMesh.Tex("veneer.png", 1f, 0.7f, 0f, new Color(1.5f, 1.35f, 1.1f));
    static readonly Material Locker026 = AnnexMesh.Solid(new Color(0.33f, 0.43f, 0.5f), 0.55f);
    static readonly Material Paint026 = AnnexMesh.Solid(new Color(0.42f, 0.5f, 0.42f), 0.85f);

    /// <summary>A one-piece school desk: a laminate top on a tube frame with a book rack under it, the chair
    /// (moulded seat, back on a tube) behind. <paramref name="dp"/> is the seat's column; desks face +x*toward.</summary>
    void SchoolDesk(Vector3 dp, float toward)
    {
        var top = dp + new Vector3(toward * 0.3f, 0, 0);
        Kit.Box(top + new Vector3(0, 0.72f, 0), new Vector3(0.48f, 0.03f, 0.66f), Desk026, 1f, true);
        Kit.Box(top + new Vector3(0, 0.6f, 0), new Vector3(0.4f, 0.12f, 0.6f), Metal026, 1f, false);           // the book rack
        Kit.Box(top + new Vector3(0, 0.6f, 0), new Vector3(0.38f, 0.002f, 0.58f), Desk026, 1f, false);
        foreach (float lz in new[] { -0.26f, 0.26f })
        {
            AnnexMesh.Cyl(Root, top + new Vector3(0, 0.3f, lz), 0.012f, 0.6f, Metal026, null, 8);
            AnnexMesh.Cyl(Root, top + new Vector3(0, 0.012f, lz), 0.012f, 0.42f, Metal026, new Vector3(0, 0, 90), 8);         // the foot runner
        }
        var seat = dp + new Vector3(-toward * 0.2f, 0, 0);
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.38f, 0.03f, 0.38f), 0.012f), Desk026, Root, seat + new Vector3(0, 0.43f, 0));
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.04f, 0.26f, 0.36f), 0.012f), Desk026, Root, seat + new Vector3(-toward * 0.19f, 0.68f, 0), new Vector3(0, 0, toward * 8));
        foreach (float lz in new[] { -0.16f, 0.16f }) foreach (float lx in new[] { -0.15f, 0.15f })
            AnnexMesh.Cyl(Root, seat + new Vector3(lx, 0.21f, lz), 0.01f, 0.42f, Metal026, null, 6);
        AnnexMesh.Cyl(Root, seat + new Vector3(-toward * 0.17f, 0.56f, 0), 0.01f, 0.28f, Metal026, null, 6);
    }

    /// <summary>A classroom's walls: painted wainscot, the alphabet strip and chalk tray at the board, a pull-down map,
    /// a clock, tall windows on the outer wall (black: there's nothing out there), coat hooks with a forgotten bag,
    /// the teacher's desk with a globe, a waste bin; the door from the hall on its hinges, half open.</summary>
    void Classroom(float x0, float x1, float z0, float z1, bool east, int idx)
    {
        float bx = east ? x1 - 0.1f : x0 + 0.1f, s = east ? -1 : 1;     // s: from the board wall back into the room
        float bz = (z0 + z1) / 2;
        float boardYaw = east ? -90 : 90;
        // wainscot along the side walls and the back wall
        Wainscot(new Vector2(x0 + 0.12f, z0 + 0.1f), new Vector2(x1 - 0.12f, z0 + 0.1f), 0);
        Wainscot(new Vector2(x0 + 0.12f, z1 - 0.1f), new Vector2(x1 - 0.12f, z1 - 0.1f), 0);
        // the board's chalk tray, the alphabet strip over it, the map beside it, a clock
        Kit.Box(D + new Vector3(bx + s * 0.06f, 0.88f, bz), new Vector3(0.08f, 0.025f, 3.2f), Desk026, 1f, false);
        Kit.Box(D + new Vector3(bx + s * 0.03f, 1.55f, bz), new Vector3(0.012f, 1.38f, 3.3f), Desk026, 1f, false);     // the board's frame
        // the alphabet cards and the map as upright pictures (user 2026-12-11: on boxes they tiled into red and
        // yellow streaks)
        Panel(D + new Vector3(bx + s * 0.012f, 2.6f, bz), boardYaw, new Vector2(3.3f, 0.32f), AnnexMesh.Tex("alphabet026.png", 1f, 0.9f));
        var map = new Node3D { Position = D + new Vector3(bx + s * 0.015f, 1.6f, bz + s * -2.45f * (east ? -1 : 1)) };
        Panel(map.Position, boardYaw, new Vector2(1.5f, 1.0f), AnnexMesh.Tex("map026.png", 1f, 0.9f));
        AnnexMesh.Cyl(Root, D + new Vector3(bx + s * 0.04f, 2.14f, map.Position.Z - D.Z), 0.03f, 1.6f, Metal026, new Vector3(90, 0, 0), 10);
        Clock(D + new Vector3(east ? x0 + 0.12f : x1 - 0.12f, 2.55f, bz), east ? Vector3.Right : Vector3.Left);
        // windows along the outer wall (z1 for the first room on each side, z0 for the second): night, nothing outside
        float wz = idx % 2 == 0 ? z1 - 0.11f : z0 + 0.11f;
        var pane = AnnexMesh.Solid(new Color(0.02f, 0.03f, 0.05f), 0.15f);
        for (int w = 0; w < 3; w++)
        {
            float wx = x0 + 1.4f + w * 2.1f;
            Kit.Box(D + new Vector3(wx, 1.92f, wz), new Vector3(1.4f, 1.46f, 0.01f), pane, 1f, false);   // above the chair rail
            foreach (float fy in new[] { 1.2f, 1.92f, 2.65f }) Kit.Box(D + new Vector3(wx, fy, wz + (idx % 2 == 0 ? -0.015f : 0.015f)), new Vector3(1.5f, 0.06f, 0.03f), Desk026, 1f, false);
            foreach (float fx in new[] { -0.72f, 0f, 0.72f }) Kit.Box(D + new Vector3(wx + fx, 1.92f, wz + (idx % 2 == 0 ? -0.015f : 0.015f)), new Vector3(0.06f, 1.5f, 0.03f), Desk026, 1f, false);
        }
        // coat hooks on the back wall, a satchel left on one
        float hx = east ? x0 + 0.12f : x1 - 0.12f;
        // (user 2026-12-11: the rail ran through the door frame, and in the west rooms the hooks pointed into the
        // wall) a shorter rail clear of the door, its hooks sticking out into the room and turned up at the tip
        float inward = east ? 1 : -1, rz0 = z0 + 2.6f, rz1 = z1 - 0.5f, rzc = (rz0 + rz1) / 2;
        Kit.Box(D + new Vector3(hx, 1.65f, rzc), new Vector3(0.02f, 0.1f, rz1 - rz0), Desk026, 1f, false);
        int nh = (int)((rz1 - rz0) / 0.42f);
        for (int k = 0; k < nh; k++)
        {
            float hz = rz0 + (k + 0.5f) * (rz1 - rz0) / nh;
            AnnexMesh.Cyl(Root, D + new Vector3(hx + inward * 0.045f, 1.67f, hz), 0.008f, 0.07f, Metal026, new Vector3(0, 0, 90), 6);   // out from the rail
            AnnexMesh.Cyl(Root, D + new Vector3(hx + inward * 0.08f, 1.69f, hz), 0.008f, 0.04f, Metal026, null, 6);                   // the upturned tip
        }
        if (idx % 2 == 1) AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.1f, 0.3f, 0.32f), 0.04f), AnnexMesh.Solid(new Color(0.35f, 0.2f, 0.12f), 0.9f), Root, D + new Vector3(hx + inward * 0.07f, 1.45f, rz0 + (rz1 - rz0) / nh * 1.5f));
        // the teacher's desk (the first room has its own with the apple) and a globe; a bin
        if (idx > 0)
        {
            var td = D + new Vector3(bx + s * 1.3f, 0, bz + 1.0f);
            Kit.Box(td + new Vector3(0, 0.38f, 0), new Vector3(0.8f, 0.76f, 1.6f), Desk026, 1f, true);
            AnnexMesh.Ball(Root, td + new Vector3(0, 0.98f, -0.5f), 0.14f, AnnexMesh.Tex("map026.png", 1f, 0.8f));
            AnnexMesh.Cyl(Root, td + new Vector3(0, 0.8f, -0.5f), 0.06f, 0.08f, Metal026, null, 12);
        }
        AnnexMesh.Cyl(Root, D + new Vector3(bx + s * 0.4f, 0.2f, z0 + 0.4f), 0.15f, 0.4f, Metal026, null, 14, 0.17f);
        // the door from the hall, open into the room against the wall, with its number and a wire-glass window
        float dz = z0 + 1.5f, hallX = east ? x0 : x1;
        // the frame lines the opening (user 2026-12-11: the old posts stood half out of it, poking past the walls
        // and flickering against the reveal): set 2 cm into the reveal so no faces are shared, 3 cm proud each side
        Doorway(D, hallX, dz, east, $"ROOM 1-{(char)('A' + idx)}", open: true);
    }

    static Font? _chalk;
    /// <summary>A hand that looks written in chalk: Ink Free (Windows), else Segoe Print / Comic Sans.</summary>
    static Font ChalkFont => _chalk ??= new SystemFont { FontNames = new[] { "Ink Free", "Segoe Print", "Comic Sans MS" }, Antialiasing = TextServer.FontAntialiasing.Gray };

    /// <summary>An upright textured picture on a wall (a quad, the image the right way up), facing along yaw.</summary>
    void Panel(Vector3 at, float yawDeg, Vector2 size, Material mat)
    {
        var q = new MeshInstance3D { Mesh = new QuadMesh { Size = size }, MaterialOverride = mat, Position = at, RotationDegrees = new Vector3(0, yawDeg, 0) };
        Root.AddChild(q);
    }

    /// <summary>A painted wainscot (1.1 m) with a wooden chair rail, along a wall from a to b (x/z, dream-local).</summary>
    void Wainscot(Vector2 a, Vector2 b, float _)
    {
        var mid = (a + b) / 2; var len = a.DistanceTo(b);
        bool alongX = Mathf.Abs(b.X - a.X) > Mathf.Abs(b.Y - a.Y);
        var size = alongX ? new Vector3(len, 1.1f, 0.012f) : new Vector3(0.012f, 1.1f, len);
        Kit.Box(D + new Vector3(mid.X, 0.55f, mid.Y), size, Paint026, 1f, false);
        var rail = alongX ? new Vector3(len, 0.05f, 0.03f) : new Vector3(0.03f, 0.05f, len);
        Kit.Box(D + new Vector3(mid.X, 1.12f, mid.Y), rail, Desk026, 1f, false);
    }

    /// <summary>A wall clock: a dark plastic rim, and a flat round face carrying the whole dial texture, upright,
    /// facing <paramref name="normal"/> (user 2026-12-11: a cylinder's cap only shows a slice of the texture).</summary>
    public override bool UseItem(ScpcbD.World.ItemNode item)
    {
        if (item.Data.TempName != "apple026") return false;
        Inv.RemoveItem(item);
        Inv.SelectedItem = null;
        Player.Stamina = Mathf.Min(Player.MaxStamina, Player.Stamina + 20);
        Say(_dreaming ? "You bite into the apple. It's cold and crisp and sweet, and tastes exactly like being nine years old."
                      : "You bite into the apple. It's soft and brown inside and tastes of nothing at all.", 5);
        Sfx.Play2D(Root, "SFX\\SCP\\294\\Ahh.ogg", 0.5f);
        return true;
    }

    void Clock(Vector3 center, Vector3 normal)
    {
        var node = new Node3D { Position = center };
        Root.AddChild(node);
        node.Basis = Basis.LookingAt(-normal, Vector3.Up);   // local +z = the way the face looks
        AnnexMesh.Cyl(node, Vector3.Zero, 0.17f, 0.04f, AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.09f), 0.6f), new Vector3(90, 0, 0), 32);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int seg = 40; const float r = 0.162f;
        st.SetNormal(Vector3.Back);
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.Tau / seg, a1 = (i + 1) * Mathf.Tau / seg;
            void V(float a, float rr) { st.SetUV(new Vector2(0.5f + 0.5f * rr / r * Mathf.Cos(a), 0.5f - 0.5f * rr / r * Mathf.Sin(a))); st.AddVertex(new Vector3(rr * Mathf.Cos(a), rr * Mathf.Sin(a), 0)); }
            V(0, 0); V(a1, r); V(a0, r);
        }
        var face = new MeshInstance3D { Mesh = AnnexMesh.Keep(st), MaterialOverride = AnnexMesh.Tex("clock026.png", 1f, 0.8f, 0f, null, true), Position = new Vector3(0, 0, 0.0215f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        node.AddChild(face);
        // a glass cover just proud of the dial would only catch the light; the hands are in the texture
    }

    /// <summary>The hall and foyer: banks of lockers between the classroom doors, cork noticeboards, a drinking
    /// fountain, the hall clock, the WELCOME BACK banner and a trophy case in the foyer.</summary>
    void SchoolHall((float x0, float z0, bool east)[] rooms)
    {
        bool NearDoor(float z, bool east) => rooms.Any(r => r.east == east && Mathf.Abs(z - (r.z0 + 1.5f)) < 1.0f);
        var vent = AnnexMesh.Solid(new Color(0.12f, 0.14f, 0.16f), 0.8f);
        var handle = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.62f), 0.5f);
        foreach (bool east in new[] { true, false })
        {
            float xs = east ? 1 : -1, face = east ? 1.6f - 0.1f - 0.36f : -1.6f + 0.1f + 0.36f;
            float[] boards = east ? new[] { 16f, 28f } : new[] { 9f, 21f };
            float fountain = east ? -1 : 18f;
            float run0 = -1;
            void Run(float za, float zb) => Lockers(D, face, xs, za, zb, Locker026, (int)(za * 10));
            for (float z = 6.2f; z <= 34.6f; z += 0.1f)
            {
                bool free = !NearDoor(z, east) && !boards.Any(b => z > b - 0.1f && z < b + 1.9f) && !(Mathf.Abs(z - fountain) < 0.5f) && !(z > 32.4f && !east);
                if (free && run0 < 0) run0 = z;
                if ((!free || z + 0.1f > 34.6f) && run0 >= 0) { Run(run0, z); run0 = -1; }
            }
            float wallX = east ? 1.6f - 0.1f - 0.01f : -1.6f + 0.1f + 0.01f;
            foreach (var b in boards)
            {
                // (user 2026-12-11: they "don't look right" - the notices tiled sideways and the board sank into the
                // wainscot) one upright picture on a backing board, framed, hung above the chair rail
                const float cy = 1.68f;
                Kit.Box(D + new Vector3(wallX - xs * 0.012f, cy, b + 0.9f), new Vector3(0.016f, 0.98f, 1.58f), Desk026, 1f, false);
                Panel(D + new Vector3(wallX - xs * 0.027f, cy, b + 0.9f), east ? -90 : 90, new Vector2(1.56f, 0.96f), AnnexMesh.Tex("cork026.png", 1f, 0.95f));
                foreach (float e in new[] { -0.8f, 0.8f }) Kit.Box(D + new Vector3(wallX - xs * 0.025f, cy, b + 0.9f + e), new Vector3(0.03f, 1.06f, 0.045f), Desk026, 1f, false);
                foreach (float e in new[] { cy - 0.505f, cy + 0.505f }) Kit.Box(D + new Vector3(wallX - xs * 0.026f, e, b + 0.9f), new Vector3(0.032f, 0.045f, 1.555f), Desk026, 1f, false);
                Wainscot(new Vector2(wallX - xs * 0.006f, b), new Vector2(wallX - xs * 0.006f, b + 1.8f), 0);
            }
            if (fountain > 0)
            {
                var fz = D + new Vector3(wallX - xs * 0.2f, 0, fountain);
                Kit.Box(fz + new Vector3(0, 0.82f, 0), new Vector3(0.38f, 0.12f, 0.5f), AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.74f), 0.4f), 1f, false);
                Kit.Box(fz + new Vector3(xs * 0.12f, 0.45f, 0), new Vector3(0.14f, 0.8f, 0.3f), AnnexMesh.Solid(new Color(0.7f, 0.71f, 0.7f), 0.5f), 1f, false);
                AnnexMesh.Cyl(Root, fz + new Vector3(-xs * 0.05f, 0.9f, 0), 0.01f, 0.05f, handle, null, 8);
            }
        }
        Clock(D + new Vector3(0, 2.9f, 35.83f), Vector3.Forward);
        // the foyer: the banner over the hall, a trophy case, a bench
        Panel(D + new Vector3(0, 3.05f, 5.84f), 180, new Vector2(2.8f, 0.5f), AnnexMesh.Tex("banner026.png", 1f, 0.95f));
        Kit.Box(D + new Vector3(0, 3.05f, 5.87f), new Vector3(2.84f, 0.54f, 0.02f), AnnexMesh.Solid(new Color(0.3f, 0.08f, 0.07f), 0.9f), 1f, false);   // its plain back, seen from the hall
        var tc = D + new Vector3(-3.55f, 0, 3.2f);
        Kit.Box(tc + new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 2.4f), Desk026, 1f, true);
        Kit.Box(tc + new Vector3(0, 1.85f, 0), new Vector3(0.6f, 0.1f, 2.4f), Desk026, 1f, false);
        // glass all round (user 2026-12-11: it was only on the front): front and both ends, a wood back on the wall side,
        // thin wood corner posts where the panes meet
        Kit.Box(tc + new Vector3(0.29f, 1.35f, 0), new Vector3(0.01f, 0.9f, 2.34f), AnnexMesh.Glass, 1f, false);
        foreach (float ez in new[] { -1.185f, 1.185f })
        {
            Kit.Box(tc + new Vector3(0.005f, 1.35f, ez), new Vector3(0.55f, 0.9f, 0.01f), AnnexMesh.Glass, 1f, false);
            Kit.Box(tc + new Vector3(0.285f, 1.35f, ez), new Vector3(0.03f, 0.9f, 0.03f), Desk026, 1f, false);
        }
        Kit.Box(tc + new Vector3(-0.285f, 1.35f, 0), new Vector3(0.03f, 0.9f, 2.4f), Desk026, 1f, false);
        var gold = AnnexMesh.Solid(new Color(0.75f, 0.58f, 0.2f), 0.35f);
        for (int k = 0; k < 4; k++)
        {
            var at = tc + new Vector3(0, 0.9f, -0.85f + k * 0.56f);
            AnnexMesh.Inst(AnnexMesh.Lathe(new Vector2[] { new(0.06f, 0), new(0.06f, 0.03f), new(0.015f, 0.05f), new(0.015f, 0.12f), new(0.07f, 0.2f), new(0.08f, 0.3f), new(0.001f, 0.3f) }, 18), gold, Root, at, null, Vector3.One * (k % 2 == 0 ? 1.2f : 0.85f));
        }
        Kit.Box(D + new Vector3(3.5f, 0.45f, 3.0f), new Vector3(0.4f, 0.06f, 2.0f), Desk026, 1f, true);
        foreach (float e in new[] { -0.85f, 0.85f }) Kit.Box(D + new Vector3(3.5f, 0.21f, 3.0f + e), new Vector3(0.36f, 0.42f, 0.05f), Metal026, 1f, false);
    }

    void BuildThirdFloor()
    {
        var floor = AnnexKit.Mat("tilefloor.jpg", new Color(0.75f, 0.7f, 0.6f));
        var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.7f, 0.75f, 0.68f));
        var ceil = AnnexKit.Mat("ceiling.jpg", new Color(0.75f, 0.75f, 0.7f));
        Kit.Room(D3.X - 1.6f, D3.Z, D3.X + 1.6f, D3.Z + 48, D3.Y, DH, floor, wall, ceil);
        // lockers and doors that repeat exactly every 6 m, so the loop can't be seen (user 2026-12-11: "model the lockers
        // and the doors on floor 3 more"): full locker banks on both walls and real classroom doors, shut, every one of
        // them ROOM 3-C
        var locker = AnnexMesh.Solid(new Color(0.42f, 0.47f, 0.38f), 0.6f, 0.2f);
        var paint = AnnexMesh.Solid(new Color(0.36f, 0.42f, 0.36f), 0.85f);
        for (float z = 3; z < 48; z += 6)
        {
            Kit.Light(D3 + new Vector3(0, DH - 0.15f, z), new Color(1f, 0.9f, 0.72f), 0.55f, 6);
            // east: a door at z-1.5, lockers either side of it; west: a door at z+1.5
            Lockers(D3, 1.6f - 0.37f, 1, z - 3 + 0.02f, z - 2.35f, locker, 31);
            Doorway(D3, 1.6f, z - 1.5f, true, "ROOM 3-C", open: false);
            Lockers(D3, 1.6f - 0.37f, 1, z - 0.65f, z + 3 - 0.05f, locker, 31);
            Lockers(D3, -1.6f + 0.37f, -1, z - 3 + 0.05f, z + 0.65f, locker, 47);
            Doorway(D3, -1.6f, z + 1.5f, false, "ROOM 3-C", open: false);
            Lockers(D3, -1.6f + 0.37f, -1, z + 2.35f, z + 3 - 0.02f, locker, 47);
            // a painted dado under the door casings' level, between the banks
            foreach (float xs in new[] { -1f, 1f })
            {
                float dzz = xs > 0 ? z - 1.5f : z + 1.5f;
                foreach (float e in new[] { -1f, 1f })
                {
                    float a = dzz + e * 0.71f, b = dzz + e * 0.84f;
                    Kit.Box(D3 + new Vector3(xs * (1.6f - 0.006f), 0.55f, (a + b) / 2), new Vector3(0.012f, 1.1f, Mathf.Abs(b - a)), paint, 1f, false);
                }
            }
        }
        _stairsUp = StairDoors(D3, 1, "3");
        ClickBox(D3 + new Vector3(0, 1.17f, 0.06f), new Vector3(0.75f, 1.17f, 0.08f), 2.2f, () => StartStairs(false), () => _upstairs && _stairT < 0);
    }

    string Chalk()
    {
        var useful = new List<string>();
        foreach (var d in Facility.Doors.Where(d => d.Data.Code != "").Take(40))
        {
            var room = Facility.RoomAt(d.GlobalPosition);
            useful.Add($"The door {Scp028.Where(room)} wants {d.Data.Code}.");   // a place you can find, not a room id (user 2026-12-11)
        }
        if (A.Modules.Any(m => m is Scp025)) useful.Add($"WARDROBE ROOM: {Scp025.Code}\n(don't put anything on)");
        foreach (var m in A.Modules.Where(m => m != this && m.Root != null && m.Entrance != null && m.Entrance.Data.Code != ""))
            useful.Add($"SCP-{m.Number}: {m.Entrance!.Data.Code}");
        string[] junk =
        {
            "RETENTION\nRETENTION\nRETENTION\nRETENTION", "You were late again, D-9341.", "WAKE UP", "Rule 4:\nNo running in the halls.\nRule 5:\nNo leaving.",
            "7 x 8 = 56\n7 x 9 = 63\n7 x 10 = you", "The bell rang a long time ago.", "Don't go up to three.", "Who is sitting in your seat?",
            "I will not fall asleep in class\nI will not fall asleep in class\nI will not fall asleep in cl",
        };
        return useful.Count > 0 && Rng.Next(3) == 0 ? useful[Rng.Next(useful.Count)] : junk[Rng.Next(junk.Length)];
    }

    // ---------------------------------------------------------------- sleeping and waking

    void Sleep(int cot)
    {
        _cot = cot; _dreaming = true; _upstairs = false; _dreamT = DreamTicks; _pushedSaid = false;
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 280);
        Say("You lie down on the cot. The leads are cold. Sleep comes much faster than it should...", 4);
        Player.Teleport(W(D + new Vector3(0, 0, 1.6f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
        if (Player.IsLocal) _sing = new AudioStreamPlayer { Stream = Sfx.Get(AnnexMesh.AssetPath("sing026.wav")), VolumeDb = -22, Autoplay = true };
        if (_sing?.Stream is AudioStreamWav w) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = (int)(w.GetLength() * w.MixRate); }
        if (_sing != null) A.AddChild(_sing);
        GD.Print("[026] asleep");
    }

    void Wake()
    {
        _dreaming = false; _upstairs = false;
        _sing?.QueueFree(); _sing = null;
        Player.Teleport(W(Cots[_cot] + new Vector3(Cots[_cot].X < 0 ? 0.9f : -0.9f, 0, 0)), Mathf.DegToRad(RootYawDeg) + (Cots[_cot].X < 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2));
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 200);
        string msg = "You push through the front doors into white light - and wake on the cot, the leads still stuck to your temples.";
        // nothing from the dream comes back
        foreach (var it in Inv.Slots.Where(s => s?.Data.TempName == "apple026").ToList())
        {
            Inv.RemoveItem(it!);
            msg += " The apple you were holding is gone. There's a smear of something brown and rotten on your palm.";
        }
        Say(msg, 7);
        GD.Print("[026] awake");
    }

    // ---------------------------------------------------------------- the stairwell doors (user 2026-12-11: open like the doors
    // in SCP-970's room, and take you up to three)

    (Node3D l, Node3D r) _stairsDown, _stairsUp;
    float _stairT = -1, _climbDelay;
    bool _stairUpward;

    void StartStairs(bool up)
    {
        _stairUpward = up; _stairT = 0;
        var at = up ? D + new Vector3(0, 1.2f, 35.9f) : D3 + new Vector3(0, 1.2f, 0.1f);
        Sound(AnnexMesh.AssetPath("door026_open.wav"), at, 10, 1f);   // a push-bar door, not a facility one (user 2026-12-11)
        Player.Playable = false;
    }

    void StairTick(float ft)
    {
        if (_stairT < 0) return;
        _stairT += ft;
        float t = _stairT / 70f;
        var (l, r) = _stairUpward ? _stairsDown : _stairsUp;
        float sw = Mathf.SmoothStep(0, 1, Mathf.Clamp(t / 0.7f, 0, 1)) * 75;
        float fz = _stairUpward ? -1 : 1;   // the side of the wall the hall is on: the leaves swing away from you, into the dark
        if (t < 0.9f) { l.RotationDegrees = new Vector3(0, fz * sw, 0); r.RotationDegrees = new Vector3(0, -fz * sw, 0); }
        A.Ui.Fade = t < 0.4f ? 0 : t < 0.9f ? (t - 0.4f) / 0.5f : t < 1.3f ? 1 : Mathf.Max(0, 1 - (t - 1.3f) / 0.6f);
        if (t >= 0.9f && t - ft / 70f < 0.9f)
        {
            // through, and the door swings shut behind you
            l.RotationDegrees = r.RotationDegrees = Vector3.Zero;
            if (_stairUpward) GoUp(); else GoDown();
            var back = _stairUpward ? D3 + new Vector3(0, 1.2f, 0.1f) : PlayerLocal + new Vector3(0, 1.2f, 0);
            Sound(AnnexMesh.AssetPath("door026_close.wav"), back, 10, 1f);
        }
        if (t > 1.9f) { _stairT = -1; A.Ui.Fade = 0; Player.Playable = true; GD.Print($"[026] stairs done: leaves at {l.RotationDegrees.Y:0} / {r.RotationDegrees.Y:0} deg"); }
    }

    /// <summary>A stairwell's pair of steel doors on the wall at <paramref name="at"/> (dream-local, on the wall plane), facing
    /// along z by <paramref name="facing"/> (+1: the room is +z of the wall): a frame, two leaves on hinges with tall
    /// wire-glass lights and push bars, a dark stairwell behind them, the sign over them. Returns the two hinge nodes.</summary>
    (Node3D, Node3D) StairDoors(Vector3 at, float facing, string sign)
    {
        var steel = AnnexMesh.Solid(new Color(0.42f, 0.16f, 0.13f), 0.55f, 0.3f);
        var frame = AnnexMesh.Solid(new Color(0.28f, 0.29f, 0.3f), 0.5f, 0.4f);
        var bar = AnnexMesh.Solid(new Color(0.7f, 0.72f, 0.72f), 0.35f, 0.8f);
        var glass = AnnexMesh.Solid(new Color(0.05f, 0.06f, 0.07f), 0.15f);
        var wire = AnnexMesh.Solid(new Color(0.5f, 0.5f, 0.5f), 0.5f, 0.6f);
        float f = facing;
        Vector3 P(float x, float y, float z) => at + new Vector3(x, y, z * f);
        // the dark beyond, then the frame round it
        Kit.Box(P(0, 1.16f, 0.004f), new Vector3(1.44f, 2.32f, 0.006f), AnnexMesh.Solid(new Color(0.01f, 0.01f, 0.012f), 1f), 1f, false);
        foreach (float e in new[] { -1f, 1f }) Kit.Box(P(e * 0.78f, 1.2f, 0.04f), new Vector3(0.1f, 2.4f, 0.07f), frame, 1f, false);
        Kit.Box(P(0, 2.36f, 0.04f), new Vector3(1.66f, 0.1f, 0.064f), frame, 1f, false);
        var hinges = new Node3D[2];
        for (int i = 0; i < 2; i++)
        {
            float e = i == 0 ? -1 : 1;
            var h = new Node3D { Position = P(e * 0.72f, 0, 0.035f) };
            Root.AddChild(h);
            hinges[i] = h;
            // the leaf from the hinge in toward the middle
            Vector3 Q(float x, float y, float z) => new(-e * x, y, z * f);
            Kit.Box(Q(0.36f, 1.155f, 0), new Vector3(0.71f, 2.27f, 0.045f), steel, 1f, false, h);
            // a tall narrow wire-glass light
            Kit.Box(Q(0.36f, 1.62f, 0), new Vector3(0.16f, 0.72f, 0.052f), glass, 1f, false, h);
            for (float gy = 1.3f; gy < 1.98f; gy += 0.09f) Kit.Box(Q(0.36f, gy, 0.031f), new Vector3(0.16f, 0.004f, 0.002f), wire, 1f, false, h);
            foreach (float gx in new[] { 0.3f, 0.42f }) Kit.Box(Q(gx, 1.62f, 0.031f), new Vector3(0.004f, 0.72f, 0.002f), wire, 1f, false, h);
            // the push bar on brackets, the kick plate
            AnnexMesh.Cyl(h, Q(0.38f, 1.0f, 0.07f), 0.018f, 0.52f, bar, new Vector3(0, 0, 90), 10);
            foreach (float bx in new[] { 0.14f, 0.62f }) Kit.Box(Q(bx, 1.0f, 0.045f), new Vector3(0.04f, 0.06f, 0.05f), bar, 1f, false, h);
            Kit.Box(Q(0.36f, 0.14f, 0.025f), new Vector3(0.66f, 0.26f, 0.004f), bar, 1f, false, h);
            foreach (float hy in new[] { 0.35f, 1.15f, 1.95f }) AnnexMesh.Cyl(h, Q(0.005f, hy, 0.03f), 0.012f, 0.12f, bar, null, 8);
        }
        Kit.Sign(sign, P(0, 2.62f, 0.02f), f > 0 ? 0 : 180, sign.Length < 3 ? 0.01f : 0.004f, new Color(0.15f, 0.12f, 0.1f));
        // the green EXIT light over it
        if (sign.Length < 3) Kit.Box(P(0, 3.12f, 0.06f), new Vector3(0.36f, 0.14f, 0.1f), AnnexMesh.Solid(new Color(0.1f, 0.6f, 0.25f), 0.4f, 0, 1.6f), 1f, false);   // (the hall side has its clock there)
        return (hinges[0], hinges[1]);
    }

    /// <summary>A classroom doorway in a hall wall at x = <paramref name="hallX"/>: a thin lining through the opening and a
    /// casing on each face of the wall (nothing coplanar with the wall), the room number over it, and the leaf: swung
    /// open into the room, or shut in the frame. <paramref name="east"/>: the room is on +x.</summary>
    void Doorway(Vector3 o, float hallX, float dz, bool east, string label, bool open)
    {
        float inw = east ? 1 : -1;
        var trim = Desk026;
        // the lining: two posts and a head, 6 cm deep, centred on the wall
        foreach (float e in new[] { -1f, 1f })
            Kit.Box(o + new Vector3(hallX, 1.13f, dz + e * 0.625f), new Vector3(0.058f, 2.26f, 0.07f), trim, 1f, false);
        Kit.Box(o + new Vector3(hallX, 2.265f, dz), new Vector3(0.06f, 0.09f, 1.32f), trim, 1f, false);
        // the casings, 12 cm boards round the opening on both faces
        foreach (float c in open ? new[] { -1f, 1f } : new[] { -1f })
        {
            float cx = hallX + c * inw * 0.045f;
            foreach (float e in new[] { -1f, 1f })
                Kit.Box(o + new Vector3(cx, 1.105f, dz + e * 0.63f), new Vector3(0.05f, 2.21f, 0.12f), trim, 1f, false);
            Kit.Box(o + new Vector3(cx, 2.27f, dz), new Vector3(0.05f, 0.12f, 1.38f), trim, 1f, false);
        }
        var leafMat = AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.45f, 0.3f));
        var dark = AnnexMesh.Solid(new Color(0.08f, 0.1f, 0.12f), 0.15f);
        var brass = AnnexMesh.Solid(new Color(0.7f, 0.55f, 0.25f), 0.35f, 0.7f);
        Node3D leaf;
        if (open)
        {
            // hinged at the room-side casing, swung 80 degrees into the classroom
            leaf = new Node3D { Position = o + new Vector3(hallX + inw * 0.095f, 0, dz - 0.56f), RotationDegrees = new Vector3(0, east ? 80 : -80, 0) };
            Root.AddChild(leaf);
        }
        else
        {
            // shut in the frame, flush with the hall side of the lining
            leaf = new Node3D { Position = o + new Vector3(hallX - inw * 0.005f, 0.004f, dz - 0.586f) };
            Root.AddChild(leaf);
        }
        // the leaf fills the lining (inner faces at +-0.59, head at 2.22) less a 4 mm gap all round
        // (user 2026-12-11: the doors upstairs didn't fill their frames)
        float lw = open ? 1.11f : 1.172f, lc = lw / 2;
        Kit.Box(new Vector3(0, 1.108f, lw / 2), new Vector3(0.042f, 2.208f, lw), leafMat, 1f, false, leaf);
        // raised panels under the window
        foreach (float sd in new[] { -1f, 1f })
            Kit.Box(new Vector3(sd * 0.024f, 0.55f, lc), new Vector3(0.006f, 0.7f, 0.8f), leafMat, 1f, false, leaf);
        // the wire-glass window and its stop
        Kit.Box(new Vector3(0, 1.6f, lc), new Vector3(0.05f, 0.56f, 0.4f), dark, 1f, false, leaf);
        foreach (float sd in new[] { -1f, 1f })
        {
            foreach (float e in new[] { -1f, 1f })
            {
                Kit.Box(new Vector3(sd * 0.028f, 1.6f + e * 0.29f, lc), new Vector3(0.008f, 0.03f, 0.46f), trim, 1f, false, leaf);
                Kit.Box(new Vector3(sd * 0.028f, 1.6f, lc + e * 0.215f), new Vector3(0.008f, 0.55f, 0.03f), trim, 1f, false, leaf);
            }
            // the knob and its rose, both faces
            AnnexMesh.Cyl(leaf, new Vector3(sd * 0.03f, 0.98f, lw - 0.11f), 0.03f, 0.016f, brass, new Vector3(0, 0, 90), 14);
            AnnexMesh.Ball(leaf, new Vector3(sd * 0.065f, 0.98f, lw - 0.11f), 0.032f, brass);
            AnnexMesh.Cyl(leaf, new Vector3(sd * 0.048f, 0.98f, lw - 0.11f), 0.01f, 0.03f, brass, new Vector3(0, 0, 90), 8);
            Kit.Box(new Vector3(sd * 0.023f, 0.1f, lc), new Vector3(0.004f, 0.16f, 1.0f), brass, 1f, false, leaf);   // kick plate, below the panels
        }
        foreach (float hy in new[] { 0.3f, 1.1f, 1.9f }) AnnexMesh.Cyl(leaf, new Vector3(0, hy, -0.005f), 0.011f, 0.1f, brass, null, 8);
        Kit.Plate(label, o + new Vector3(hallX - inw * 0.025f, 2.55f, dz), east ? -90 : 90, 0.36f, AnnexPlates.Style.Black);
    }

    /// <summary>A bank of hall lockers from z <paramref name="za"/> to <paramref name="zb"/>, their doors' plane at x =
    /// <paramref name="face"/>, the cabinet running back by xs: a black plinth, the cabinet, a sloped top, and per
    /// locker a door with louvres top and bottom, a recessed lift latch, a stamped number, hinge knuckles, now and
    /// then a padlock or a door left ajar a crack.</summary>
    void Lockers(Vector3 o, float face, float xs, float za, float zb, Material body, int seed)
    {
        if (zb - za < 0.6f) return;
        var rnd = new System.Random(seed);
        int n = (int)((zb - za) / 0.31f); float w = (zb - za) / n, zc = (za + zb) / 2, len = zb - za;
        var plinth = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.065f), 0.8f);
        var vent = AnnexMesh.Solid(new Color(0.04f, 0.045f, 0.05f), 0.9f);
        var steel = AnnexMesh.Solid(new Color(0.62f, 0.63f, 0.62f), 0.4f, 0.7f);
        var plate = AnnexMesh.Solid(new Color(0.78f, 0.74f, 0.6f), 0.4f, 0.5f);
        Kit.Box(o + new Vector3(face + xs * 0.2f, 0.06f, zc), new Vector3(0.32f, 0.12f, len), plinth, 1f, false);                // the toe kick, set back
        Kit.Box(o + new Vector3(face + xs * 0.18f, 1.04f, zc), new Vector3(0.36f, 1.84f, len), body, 1f, true);                   // the cabinet
        Kit.Box(o + new Vector3(face + xs * 0.18f, 1.985f, zc), new Vector3(0.39f, 0.05f, len + 0.02f), body, 1f, false);          // the cap
        foreach (float e in new[] { -1f, 1f }) Kit.Box(o + new Vector3(face + xs * 0.19f, 1.04f, zc + e * (len / 2 + 0.006f)), new Vector3(0.37f, 1.85f, 0.012f), body, 1f, false); // end panels
        for (int k = 0; k < n; k++)
        {
            float z = za + (k + 0.5f) * w;
            bool ajar = rnd.Next(14) == 0;
            var door = new Node3D { Position = o + new Vector3(face, 0, z - xs * 0 + (w - 0.02f) / 2 * -1), RotationDegrees = new Vector3(0, ajar ? -xs * 14 : 0, 0) };
            Root.AddChild(door);
            // in the door node: hinge at local z 0, the door runs +z for w-0.02 and stands proud of the cabinet by 8 mm
            float dw = w - 0.02f, mz = dw / 2;
            Kit.Box(new Vector3(-xs * 0.004f, 1.06f, mz), new Vector3(0.008f, 1.76f, dw), body, 1f, false, door);
            foreach (float vy in new[] { 1.72f, 1.77f, 1.82f, 1.87f, 0.3f, 0.35f, 0.4f })
                Kit.Box(new Vector3(-xs * 0.008f, vy, mz), new Vector3(0.004f, 0.016f, dw * 0.62f), vent, 1f, false, door);   // set into the door face: nothing coplanar
            // the latch: a recessed cup with a lift handle in it
            Kit.Box(new Vector3(-xs * 0.008f, 1.04f, dw - 0.06f), new Vector3(0.004f, 0.17f, 0.05f), vent, 1f, false, door);
            Kit.Box(new Vector3(-xs * 0.014f, 1.07f, dw - 0.06f), new Vector3(0.008f, 0.06f, 0.03f), steel, 1f, false, door);
            // the stamped number plate
            Kit.Box(new Vector3(-xs * 0.008f, 1.58f, mz), new Vector3(0.004f, 0.035f, 0.07f), plate, 1f, false, door);
            foreach (float hy in new[] { 0.35f, 1.06f, 1.75f }) AnnexMesh.Cyl(door, new Vector3(-xs * 0.008f, hy, 0.004f), 0.006f, 0.06f, steel, null, 6);
            if (!ajar && rnd.Next(5) == 0)
            {
                // a padlock through the latch
                Kit.Box(new Vector3(-xs * 0.03f, 0.99f, dw - 0.06f), new Vector3(0.018f, 0.045f, 0.04f), steel, 1f, false, door);
                AnnexMesh.Cyl(door, new Vector3(-xs * 0.03f, 1.025f, dw - 0.06f), 0.012f, 0.004f, steel, new Vector3(90, 0, 0), 10, 0.016f);
            }
        }
    }

    /// <summary>The school's front doors (user 2026-12-11: "could look better"): a steel storefront frame, a pair of
    /// doors with tall glass and push bars, sidelights and a transom full of night, the school's name over it, a mat.</summary>
    void FrontEntrance()
    {
        var frame = AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.55f), 0.35f, 0.7f);
        var leafMat = AnnexMesh.Solid(new Color(0.3f, 0.08f, 0.07f), 0.5f, 0.25f);
        var night = AnnexMesh.Solid(new Color(0.02f, 0.025f, 0.04f), 0.08f, 0.2f);
        var bar = AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.76f), 0.3f, 0.85f);
        const float z = 0.0f;
        // the dark glass of the whole storefront first, 1 cm off the wall, then the frame members in front of it
        Kit.Box(D + new Vector3(0, 1.55f, z + 0.01f), new Vector3(3.9f, 3.1f, 0.008f), night, 1f, false);
        foreach (float x in new[] { -1.95f, -1.28f, 1.28f, 1.95f }) Kit.Box(D + new Vector3(x, 1.55f, z + 0.05f), new Vector3(0.1f, 3.1f, 0.08f), frame, 1f, false);   // mullions
        foreach (float y in new[] { 0.04f, 2.55f, 3.08f }) Kit.Box(D + new Vector3(0, y, z + 0.045f), new Vector3(4.0f, 0.08f, 0.07f), frame, 1f, false);              // sill, door head, top
        Kit.Box(D + new Vector3(0, 2.82f, z + 0.05f), new Vector3(0.06f, 0.46f, 0.08f), frame, 1f, false);                // transom mullion
        foreach (float x in new[] { -1.62f, 1.62f }) Kit.Box(D + new Vector3(x, 1.2f, z + 0.05f), new Vector3(0.58f, 0.06f, 0.08f), frame, 1f, false);   // sidelight rails
        // the two leaves: steel stiles round tall glass, a push bar across, a kick plate
        foreach (float e in new[] { -1f, 1f })
        {
            float cx = e * 0.62f;
            foreach (float sx in new[] { -0.52f, 0.52f }) Kit.Box(D + new Vector3(cx + sx, 1.25f, z + 0.07f), new Vector3(0.12f, 2.42f, 0.05f), leafMat, 1f, false);
            // the rails between the stiles, a touch thinner so no faces are shared
            Kit.Box(D + new Vector3(cx, 2.4f, z + 0.07f), new Vector3(0.92f, 0.12f, 0.044f), leafMat, 1f, false);
            Kit.Box(D + new Vector3(cx, 0.2f, z + 0.07f), new Vector3(0.92f, 0.36f, 0.044f), leafMat, 1f, false);
            Kit.Box(D + new Vector3(cx, 0.2f, z + 0.097f), new Vector3(1.0f, 0.3f, 0.004f), bar, 1f, false);
            AnnexMesh.Cyl(Root, D + new Vector3(cx, 1.05f, z + 0.15f), 0.022f, 0.9f, bar, new Vector3(0, 0, 90), 10);
            foreach (float bx in new[] { -0.42f, 0.42f }) Kit.Box(D + new Vector3(cx + bx, 1.05f, z + 0.12f), new Vector3(0.05f, 0.08f, 0.05f), bar, 1f, false);
            Kit.Plate("PUSH", D + new Vector3(cx, 1.35f, z + 0.098f), 0, 0.16f, AnnexPlates.Style.Black);
        }
        Kit.Sign("FRONT ENTRANCE", D + new Vector3(0, 3.22f, z + 0.03f), 0, 0.0035f, new Color(0.15f, 0.12f, 0.1f));
        // the mat
        Kit.Box(D + new Vector3(0, 0.008f, 1.0f), new Vector3(2.4f, 0.012f, 1.3f), AnnexMesh.Solid(new Color(0.09f, 0.08f, 0.08f), 1f), 1f, false);
        // the green EXIT over the doors
        Kit.Box(D + new Vector3(1.0f, 2.85f, z + 0.15f), new Vector3(0.36f, 0.14f, 0.1f), AnnexMesh.Solid(new Color(0.1f, 0.6f, 0.25f), 0.4f, 0, 1.6f), 1f, false);
    }

    void GoUp()
    {
        _upstairs = true;
        Player.Teleport(W(D3 + new Vector3(0, 0, 1.4f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
        Say("You climb past the second-floor landing. The stairs don't stop there. They stop at three.", 4);
    }

    void GoDown()
    {
        _upstairs = false; _shifts++;
        // the school has rearranged itself: you come out somewhere else, the boards rewritten
        var spots = new[] { new Vector3(0, 0, 34.5f), new Vector3(0, 0, 10.5f), new Vector3(0, 0, 22.5f), new Vector3(0, 0, 4.5f) };
        var at = spots[Rng.Next(spots.Length)];
        Player.Teleport(W(D + at), Mathf.DegToRad(RootYawDeg) + (Rng.Next(2) == 0 ? 0 : Mathf.Pi));
        foreach (var b in _boards) b.label.Text = Chalk();
        foreach (var s in _sleepers) s.Visible = Rng.Next(5) != 0;
        Say(_shifts == 1 ? "You come down the stairs into the wrong part of the hall. The stairs aren't behind you any more." : "The hall has moved again.", 4);
    }

    bool _baked, _perf;
    float _perfT;

    public override void Tick(float ft)
    {
        if (!_baked && !NoBake)
        {
            // the dream and the third floor are thousands of box faces: merge the static ones (user 2026-12-11: frame drop)
            _baked = true;
            var keep = new HashSet<Node> { _stairsDown.l, _stairsDown.r, _stairsUp.l, _stairsUp.r };
            foreach (var sl in _sleepers) keep.Add(sl);
            foreach (var r in _rats) keep.Add(r.Body);
            int n = AnnexMesh.Bake(Root, p => Root.ToLocal(p).Y < -100, keep.Contains);
            GD.Print($"[026] baked {n} static meshes");
        }
        if (_perf && (_perfT += ft) > 70 * 3)
        {
            _perfT = 0;
            GD.Print($"[026] perf: {Engine.GetFramesPerSecond()} fps, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} draw calls, {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame)} objects");
        }
        if (_climbDelay > 0 && (_climbDelay -= ft) <= 0) StartStairs(true);
        StairTick(ft);
        if (!_dreaming) return;
        if (!_upstairs) RatTick(ft);
        var p = PlayerLocal;
        // the third-floor hall goes on forever: past a point it hands you back
        if (_upstairs && p.Z - D3.Z > 39)
        {
            Player.GlobalPosition -= W(new Vector3(0, 0, 24)) - W(Vector3.Zero);
            if (!_pushedSaid) { _pushedSaid = true; Say("You've walked a long way. The hall looks exactly the same. You look back, and the stairwell door is right where it was.", 6); }
        }
        // the chalkboards change when nobody's looking
        if ((_boardT -= ft) <= 0)
        {
            _boardT = 70 * 1.5f;
            for (int i = 0; i < _boards.Count; i++)
                if (!Sees(_boards[i].at, 20) && Rng.Next(3) == 0) _boards[i] = (_boards[i].label, _boards[i].at) switch { var b => (Set(b.Item1), b.Item2) };
        }
        // the dream wears on: heavier and heavier, and then you stay
        float before = _dreamT;
        _dreamT -= ft;
        foreach (var (at, msg) in new[] { (70 * 120f, "You feel heavy. The singing is closer."), (70 * 60f, "Your eyelids keep drooping. The desks look very comfortable."), (70 * 25f, "You have to wake up. Now. The front doors.") })
            if (before > at && _dreamT <= at) { Say(msg, 5); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 160); }
        if (_dreamT < 70 * 25) Player.CameraShake = Mathf.Max(Player.CameraShake, 0.4f);
        if (_dreamT <= 0)
        {
            _dreaming = false; _sing?.QueueFree();
            GD.Print("[026] stayed");
            Player.KillAs(DeathKind.Vanish, null, "Subject D-9341 did not wake. Exploration team 4 later found a student matching his description asleep at a desk in SCP-026, third row, in an old uniform. He could not be woken. His body on the cot was pronounced dead the same day.");
        }
    }

    Label3D Set(Label3D l) { l.Text = Chalk(); return l; }

    public override string Describe() => _dreaming ? $"DREAMING {(_upstairs ? "3rd floor" : "school")} {_dreamT / 70:0}s left, shifts {_shifts}" : "awake";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "sleep": Sleep(1); break;
            case "wake": Wake(); break;
            case "up": if (!_dreaming) Sleep(1); GoUp(); break;
            case "down": GoDown(); break;
            case "late": if (!_dreaming) Sleep(1); _dreamT = 70 * 30; break;
            case "stairs": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(0, 0, 33.6f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
            case "climb": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(0, 0, 34.8f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); _climbDelay = 70 * 2; break;
            case "three": if (!_dreaming) Sleep(1); GoUp(); Player.Teleport(W(D3 + new Vector3(0.3f, 0, 7.5f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi + 0.35f); break;
            case "threeback": if (!_dreaming) Sleep(1); GoUp(); Player.Teleport(W(D3 + new Vector3(0, 0, 3.2f)), Mathf.DegToRad(RootYawDeg)); break;
            case "front": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(0.4f, 0, 4.8f)), Mathf.DegToRad(RootYawDeg)); break;
            case "perf": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(0, 0, 7.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); _perf = true; break;
            case "perf3": if (!_dreaming) Sleep(1); GoUp(); Player.Teleport(W(D3 + new Vector3(0, 0, 2.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); _perf = true; break;
            case "janitor": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(0.2f, 0, 31.4f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi + 0.4f); break;
            case "framein": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(3.3f, 0, 12.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi / 2 - 0.6f); break;
            case "frameout": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(-0.9f, 0, 8.6f)), Mathf.DegToRad(RootYawDeg) - Mathf.Pi / 2 - 0.5f); break;
            case "hookse": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(4.2f, 0, 12.6f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi / 2 + 0.5f); break;
            case "hooksw": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(-4.2f, 0, 16.6f)), Mathf.DegToRad(RootYawDeg) - Mathf.Pi / 2 - 0.5f); break;
            case "banner": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(0, 0, 1.5f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
            case "board": if (!_dreaming) Sleep(1); Player.Teleport(W(D + new Vector3(4.0f, 0, 12)), Mathf.DegToRad(RootYawDeg) - Mathf.Pi / 2); break;
        }
    }

    const string DocText = @"Item #: SCP-026

Object Class: Euclid

Special Containment Procedures: The building designated SCP-026 is kept locked and boarded up when no research is underway. Alarms alert the Foundation if civilians or other agencies enter. On-site study is now carried out from the sleep laboratory: test subjects who sleep within the laboratory's field enter SCP-026 directly.

Description: SCP-026 is a two-storey elementary school building which, between dusk and dawn - and to the sleeping mind at any hour - becomes larger and less consistent inside. Halls rearrange themselves; a third floor appears that the building does not have. Unresponsive figures in mid-century school uniforms are seated in its classrooms. A figure dressed as a janitor is observed in the main hall, never moving, surrounded by rats.

Subjects who leave by the front entrance wake normally. Subjects who remain too long do not wake.";

    const string ExplLog = @"026 EXPLORATION LOGS (sleep-lab)

Exploration 2 - D-6610: Foyer, main hall, four classrooms. ""The kids are asleep. All of them."" Woke on schedule. Brought back nothing, though he swore he'd taken an apple.

Exploration 4 - D-6617: Went up the stairs to a third floor. Walked for 40 minutes by his own count. Never reached the end. ""It kept giving me back.""

Exploration 5 - D-6622: Reported the chalkboard in room 2 showed the keypad code to his own cell block. Code was correct. Nobody had told him.

Exploration 6 - D-6625: Did not use the front doors. Still asleep (day 11). Team reports a new student in room 1, third row.

NOTE: FOUR MINUTES. Front doors only. Do NOT go up to three.";
}
