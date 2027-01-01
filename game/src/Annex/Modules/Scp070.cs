using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-070 "Iron Wings" (Le Blue Dude). Safe, no level or site stated: Heavy Containment behind a Level 2 door. A gouged
/// concrete cell, SCP-070 hanging sedated from ceiling-anchored chains; an airlock with a rack of puncture-proof vests and
/// NO WEAPONS PAST THIS POINT; an observation post with the sticky-foam gun locker and a shelf of food.
/// User-approved card 2026-12-14: after the breach the sedatives lapse, and a few minutes in he sleepwalks along the
/// ceilings to the nearest cafeteria, dropping curtains of chain across corridors that block the way for a while;
/// harmless if left alone - he eats and swings home. Shot or blocked, he lashes out with his chains (~5 m: heavy
/// bleeding or death; a vest halves it). A food tray dropped in his path diverts him; the sticky-foam gun (few shots)
/// pins his chains, but kept pinned too long he smothers. Hostile SCPs that go for him (SCP-049-2) are torn apart.
/// </summary>
public sealed partial class Scp070 : AnnexModule
{
    public override string Number => "070";
    public override Node3D? Prowler => _body;
    public override string Title => "Iron Wings";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 12f;
    public override float Depth => 15f;
    public override int EntranceKey => 2;   // Safe, no level stated: the Level 2 default

    const float H = 4.6f, FrontZ = 4.4f, ObsX = -1.0f, HangY = 1.1f, Speed = 1.1f;
    const float Lapse = 70 * 60 * 4, EatTicks = 70 * 25, LashR = 5f, PinTicks = 70 * 20, Smother = 70 * 60;
    static readonly Vector3 HangAt = new(1.0f, 0, 10.0f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum St { Sedated, Stirring, Out, Eating, Home, Dead, Fallen }   // Fallen: SCP-068 has had his wings
    St _st = St.Sedated;
    float _t, _clock, _lashCd, _blockT, _pinT, _pinTotal, _chainT;
    Node3D _body = null!;                  // origin = the floor under him; the figure hangs above it
    AnnexFigure _fig = null!;
    Node3D _cellChains = null!;
    ScpBody _hit = null!;
    readonly AnnexWorld.Walker _walk = new() { Door = _ => true, Sidestep = true, Lifts = true };
    Vector3 _goal;                         // world
    ItemNode? _tray;
    bool _ateTray;
    readonly List<(Node3D node, float until)> _curtains = new();
    float _travelled;
    Vector3 _lastPos;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.0f, 0, FrontZ + 1.4f), HangAt + new Vector3(0, 2.0f, 0));

    static StandardMaterial3D chain0() => AnnexMesh.Solid(new Color(0.32f, 0.28f, 0.25f), 0.6f, 0.7f);

    public override void Build()
    {
        float hw = Width / 2;
        var conc = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), conc, AnnexKit.Mat("ceiling.jpg"), H);
        // ---- the front: observation post (-x) and the airlock (+x), split by a wall with a door
        Kit.Light(new Vector3(2.5f, 2.9f, 2.2f), new Color(0.95f, 0.97f, 1f), 0.9f, 7);
        Kit.Light(new Vector3(-3.5f, 2.9f, 2.2f), new Color(1f, 0.95f, 0.88f), 0.8f, 7);
        // from the inside face of the front wall (from z = 0 its end poked out into the corridor: user 2026-12-14)
        float pz0 = WallT + 0.002f;
        // the door sits where its open leaves stay inside the walls (at 2.2 one slid out into the corridor: user 2026-12-14)
        const float ObsDoorZ = 2.25f;
        Partition(new Vector3(ObsX, 0, pz0), new Vector3(ObsX, 0, FrontZ), H, conc, new AnnexKit.Hole(ObsDoorZ - pz0 - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(ObsX, 0, ObsDoorZ), 90, 0);
        // the cell wall: the observation window on the left, the airlock's inner door on the right
        Partition(new Vector3(-hw, 0, FrontZ), new Vector3(hw, 0, FrontZ), H, conc,
            new AnnexKit.Hole(0.7f, 3.6f, 1.0f, 2.2f, true),
            new AnnexKit.Hole(hw + 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(2.6f, 0, FrontZ), 0, 2);
        WallMount(Kit.Plate("NO WEAPONS\nPAST THIS POINT", new Vector3(4.4f, 2.1f, FrontZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution), "070 noweapons");
        WallMount(Kit.Plate("PUNCTURE-PROOF VEST\nMUST BE WORN", new Vector3(hw - 0.004f, 2.05f, 2.2f), -90, 0.5f, AnnexPlates.Style.Steel), "070 vests");
        // the vest rack on the airlock's +x wall
        var steel = AnnexMesh.Solid(new Color(0.5f, 0.51f, 0.53f), 0.45f, 0.6f);
        Kit.Box(new Vector3(hw - 0.12f, 1.7f, 2.2f), new Vector3(0.06f, 0.05f, 1.6f), steel, 1f, false);
        for (int i = 0; i < 3; i++)
            Kit.Box(new Vector3(hw - 0.2f, 1.3f, 1.6f + i * 0.6f), new Vector3(0.1f, 0.7f, 0.45f), AnnexMesh.Solid(new Color(0.22f, 0.25f, 0.2f), 0.9f), 1f, false);
        Item("Ballistic Vest", "vest", new Vector3(hw - 0.4f, 0.2f, 2.2f));
        // the observation post: console at the window, the foam-gun locker, the food shelf
        Model("console", new Vector3(-3.4f, 0, FrontZ - 0.6f), 0, true);
        Model("locker", new Vector3(-hw + 0.35f, 0, 1.2f), -90, true);
        var foam = Item("Sticky Foam Gun", "foam070", new Vector3(-hw + 0.3f, 1.04f, 2.38f));
        if (foam != null) foam.Data.State = 6;
        WallMount(Kit.Plate("SF-4 STICKY FOAM\n6 CHARGES - CHAINS ONLY\nNEVER THE FACE", new Vector3(-hw + 0.004f, 2.1f, 1.2f), 90, 0.5f, AnnexPlates.Style.Steel), "070 foam");
        Kit.Box(new Vector3(-hw + 0.3f, 1.0f, 2.98f), new Vector3(0.5f, 0.04f, 1.64f), steel, 1f, true);   // the food shelf, with the foam gun at its near end (in the shut locker it lay out of sight)
        Kit.Box(new Vector3(-hw + 0.3f, 0.5f, 3.2f), new Vector3(0.5f, 1.0f, 0.04f), steel, 1f, false);
        for (int i = 0; i < 2; i++) Item("Food Tray", "tray070", new Vector3(-hw + 0.32f, 1.06f, 2.85f + i * 0.6f));
        Doc("Document SCP-070", DocText, new Vector3(-3.0f, 1.0f, FrontZ - 0.45f));
        Doc("Feeding Schedule 070", Feeding, new Vector3(-hw + 0.3f, 1.05f, 3.7f));
        // ---- the cell: gouged concrete, tall, the chain anchors in the ceiling
        Kit.Light(new Vector3(-2.5f, H - 0.2f, 7.0f), new Color(0.95f, 0.92f, 0.85f), 1.5f, 11);
        Kit.Light(new Vector3(2.5f, H - 0.2f, 12.5f), new Color(0.95f, 0.92f, 0.85f), 1.4f, 11);
        Kit.Light(new Vector3(-0.5f, H - 0.2f, 9.6f), new Color(0.95f, 0.92f, 0.85f), 1.2f, 10);
        Kit.Light(new Vector3(HangAt.X, 2.0f, HangAt.Z - 2.5f), new Color(0.9f, 0.9f, 0.95f), 0.6f, 5, false, false);   // fill on him
        var gouge = AnnexMesh.Solid(new Color(0.16f, 0.15f, 0.14f), 1f);
        BuildScars();
        foreach (var (x, z) in new[] { (-1.4f, 9.4f), (3.4f, 9.4f), (1.0f, 11.2f) })
            Kit.Box(new Vector3(HangAt.X + x - 1.0f, H - 0.06f, z), new Vector3(0.3f, 0.12f, 0.3f), steel, 1f, false);   // anchor plates
        // the hoist he hangs from: an I-beam across the cell, pulley blocks over each chain anchor
        var beam = AnnexMesh.Tex("rust.png", 2f, 0.8f, 0.3f, new Color(0.6f, 0.45f, 0.35f));
        float bz = HangAt.Z - 0.2f;
        Kit.Box(new Vector3(0.2f, H - 0.115f, bz), new Vector3(Width - 0.1f, 0.04f, 0.22f), beam, 1f, false);
        Kit.Box(new Vector3(0.2f, H - 0.3f, bz), new Vector3(Width - 0.1f, 0.04f, 0.22f), beam, 1f, false);
        Kit.Box(new Vector3(0.2f, H - 0.21f, bz), new Vector3(Width - 0.1f, 0.13f, 0.03f), beam, 1f, false);
        foreach (float x in new[] { -0.4f, 1.0f, 2.4f })
        {
            Kit.Box(new Vector3(HangAt.X + x - 1.0f, H - 0.42f, bz), new Vector3(0.12f, 0.2f, 0.16f), steel, 1f, false);
            Kit.Cylinder(new Vector3(HangAt.X + x - 1.0f, H - 0.42f, bz - 0.085f), 0.07f, 0.02f, steel, false).RotationDegrees = new Vector3(90, 0, 0);
        }
        // under him: a hazard-taped square, a floor drain, blood dried black in the grate and round it
        var hz = AnnexMesh.Tex("hazard.png", 1f, 0.8f);
        foreach (var (c, sz) in new[] { (new Vector3(HangAt.X, 0.004f, HangAt.Z - 1.6f), new Vector3(3.3f, 0.004f, 0.1f)), (new Vector3(HangAt.X, 0.004f, HangAt.Z + 1.6f), new Vector3(3.3f, 0.004f, 0.1f)),
                                         (new Vector3(HangAt.X - 1.6f, 0.0045f, HangAt.Z), new Vector3(0.1f, 0.004f, 3.1f)), (new Vector3(HangAt.X + 1.6f, 0.0045f, HangAt.Z), new Vector3(0.1f, 0.004f, 3.1f)) })
            Kit.Box(c, sz, hz, 1f, false);
        Kit.Box(new Vector3(HangAt.X + 0.6f, 0.003f, HangAt.Z + 0.5f), new Vector3(0.4f, 0.006f, 0.4f), AnnexMesh.Tex("grate.png", 0.4f, 0.7f, 0.3f), 1f, false);
        var dried = AnnexMesh.Solid(new Color(0.18f, 0.03f, 0.02f), 0.6f);
        var rngB = new System.Random(700);
        for (int i = 0; i < 9; i++)
            Kit.Cylinder(new Vector3(HangAt.X + (float)rngB.NextDouble() * 1.4f - 0.5f, 0.0065f + i * 0.003f, HangAt.Z + (float)rngB.NextDouble() * 1.2f - 0.4f), 0.05f + (float)rngB.NextDouble() * 0.22f, 0.0015f, dried, false);
        // drag marks on the floor, and the scrap he tears loose: rebar, a buckled plate, a heap of broken chain
        for (int i = 0; i < 12; i++)
            Kit.Box(new Vector3(-hw + 1.5f + (float)rngB.NextDouble() * (Width - 3), 0.0025f, FrontZ + 1.5f + (float)rngB.NextDouble() * (Depth - FrontZ - 3)), new Vector3(0.9f + (float)rngB.NextDouble(), 0.002f, 0.025f), gouge, 1f, false, null, rngB.Next(180));
        var rustM = AnnexMesh.Tex("rust.png", 1f, 0.85f, 0.3f);
        for (int i = 0; i < 5; i++)
            Kit.Cylinder(new Vector3(-3.5f + i * 0.9f + (float)rngB.NextDouble() * 0.3f, 0.016f, Depth - 0.9f - (float)rngB.NextDouble() * 0.8f), 0.012f, 0.6f + (float)rngB.NextDouble() * 0.6f, rustM, false).RotationDegrees = new Vector3(90, rngB.Next(180), 0);
        Kit.Box(new Vector3(-3.6f, 0.03f, Depth - 0.6f), new Vector3(0.9f, 0.012f, 0.6f), rustM, 1f, false, null, 20).RotationDegrees = new Vector3(8, 20, 5);
        for (int i = 0; i < 14; i++)
            AnnexMesh.Torus(Root, new Vector3(4.6f + (float)rngB.NextDouble() * 0.5f, 0.02f + (i % 3) * 0.02f, Depth - 0.9f + (float)rngB.NextDouble() * 0.5f), 0.04f, 0.011f, chain0(), new Vector3(rngB.Next(180), rngB.Next(180), 0));
        // the sedation line: halothane pipework along the cell ceiling, nozzles over the hoist, the cylinders behind the window
        var pipe = AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.2f), 0.5f, 0.4f);
        Kit.Box(new Vector3(-hw + 0.2f, H - 0.5f, (FrontZ + Depth) / 2), new Vector3(0.06f, 0.06f, Depth - FrontZ - 0.4f), pipe, 1f, false);
        Kit.Box(new Vector3(-hw / 2, H - 0.5f, bz - 0.6f), new Vector3(hw, 0.06f, 0.06f), pipe, 1f, false);
        foreach (float x in new[] { -2.4f, -0.8f }) Kit.Cylinder(new Vector3(x, H - 0.6f, bz - 0.6f), 0.04f, 0.14f, steel, false);
        for (int i = 0; i < 3; i++)
        {
            var cyl = new Vector3(-hw + 0.25f, 0, 3.7f + i * 0.0f) + new Vector3(0.0f, 0, 0);
            Kit.Cylinder(new Vector3(ObsX - 0.25f - i * 0.32f, 0.75f, FrontZ - 0.3f), 0.13f, 1.5f, AnnexMesh.Solid(new Color(0.65f, 0.7f, 0.75f), 0.5f, 0.4f), false);
            Kit.Cylinder(new Vector3(ObsX - 0.25f - i * 0.32f, 1.55f, FrontZ - 0.3f), 0.04f, 0.1f, steel, false);
        }
        WallMount(Kit.Plate("HALOTHANE - SEDATION\nCELL 070 ONLY", new Vector3(ObsX - 0.27f, 1.75f, FrontZ - WallT / 2 - 0.004f), 180, 0.38f, AnnexPlates.Style.Caution), "070 gas");
        // the feeding hatch in the cell wall, a steel flap on the cell side
        Kit.Box(new Vector3(0.6f, 1.05f, FrontZ + WallT / 2 + 0.014f), new Vector3(0.55f, 0.38f, 0.02f), steel, 1f, false);
        Kit.Box(new Vector3(0.6f, 0.9f, FrontZ + WallT / 2 + 0.03f), new Vector3(0.2f, 0.025f, 0.025f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.2f), 0.5f, 0.6f), 1f, false);
        Kit.Box(new Vector3(0.6f, 1.05f, FrontZ - WallT / 2 - 0.014f), new Vector3(0.55f, 0.38f, 0.02f), steel, 1f, false);
        // ---- SCP-070
        _body = new Node3D { Name = "SCP070", Position = HangAt };
        Root.AddChild(_body);
        _fig = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, "GFX\\npcs\\janitor.jpg");   // worn grey coveralls, not a D-class orange
        _fig.Position = new Vector3(0, HangY, 0);
        _body.AddChild(_fig);
        _fig.ArmsDown();
        _fig.Breathe = 0.01f;
        var wings = new Node3D { Position = new Vector3(0, HangY + 1.32f, 0.14f), Scale = Vector3.One * 0.8f };
        _body.AddChild(wings);
        AnnexModels9.Make("wings070", wings);
        _wings = wings;
        _wingL = (Node3D)wings.FindChild("WingL", true, false);
        _wingR = (Node3D)wings.FindChild("WingR", true, false);
        // the chains from his wings to the ceiling anchors, while he hangs in the cell
        _cellChains = new Node3D();
        _body.AddChild(_cellChains);
        var chain = AnnexMesh.Solid(new Color(0.32f, 0.28f, 0.25f), 0.6f, 0.7f);
        foreach (var (a, b) in new[] { (new Vector3(-1.5f, HangY + 1.5f, 0.15f), new Vector3(-1.4f, H - 0.1f, -0.6f)), (new Vector3(1.5f, HangY + 1.5f, 0.15f), new Vector3(2.4f, H - 0.1f, -0.6f)), (new Vector3(0, HangY + 1.6f, 0.2f), new Vector3(0, H - 0.1f, 1.2f)) })
            AnnexMesh.Tube(_cellChains, new[] { a, (a + b) / 2 + new Vector3(0, -0.15f, 0), b }, _ => 0.014f, chain, 10, 6);
        _hit = ScpBody.Make(_body, "070", 1.8f, 0.35f);
        _hit.Position = new Vector3(0, HangY, 0);
        _hit.IsAlive = () => _st is not (St.Dead or St.Fallen);
        ScpAttack.Attempted += n => { if (n == "070" && _st is not (St.Dead or St.Sedated)) Lash("shot"); else if (n == "070" && _st == St.Sedated) Wake("shot"); };
        var threat = NpcHuman.AddThreat(_body, false, null, () => _st is St.Out or St.Eating or St.Home);
        threat.Label = "070"; threat.Nav = true;   // (roams, harmless until crossed: on the S-NAV Ultimate all the same; user 2026-12-25)
    }

    // ---------------------------------------------------------------- the marks

    /// <summary>The cell walls and ceiling torn up by his chains (user 2026-12-14: "model the marks more"): sets of
    /// parallel barb gouges, each a curved tapering groove with chipped pale concrete round a dark core, rust weeping
    /// down from some; clusters of arrowhead punctures; radial scrapes round the ceiling anchors.</summary>
    void BuildScars()
    {
        float hw = Width / 2;
        // each mark is one strip coloured across its width (pale chipped rim, dark groove, black core): stacked
        // layers z-fought, and so did marks laid over one another, so no two marks overlap (--annex-zfight)
        _scarMat ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        Color rimC = new(0.5f, 0.48f, 0.45f), grooveC = new(0.2f, 0.19f, 0.18f), coreC = new(0.06f, 0.055f, 0.05f);
        Color rustC = new(0.32f, 0.16f, 0.08f), bloodC = new(0.2f, 0.03f, 0.02f);
        var rng = new System.Random(70);
        float R() => (float)rng.NextDouble();
        const float off = 0.003f;
        var taken = new System.Collections.Generic.List<(int side, Vector3 p, float r)>();
        bool Free(int side, Vector3 p, float r) { foreach (var t in taken) if (t.side == side && t.p.DistanceTo(p) < t.r + r + 0.04f) return false; return true; }
        // a wall point: side 0 = -x wall, 1 = +x wall, 2 = back wall; returns the point, the wall normal and its in-plane right
        (Vector3 p, Vector3 n, Vector3 right) WallAt(int side, float along, float y) => side switch
        {
            0 => (new Vector3(-hw, y, along), Vector3.Right, Vector3.Back),
            1 => (new Vector3(hw, y, along), Vector3.Left, Vector3.Forward),
            _ => (new Vector3(along, y, Depth), Vector3.Forward, Vector3.Right),
        };
        for (int set = 0; set < 30; set++)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                int side = rng.Next(3);
                float along = side == 2 ? -hw + 0.8f + R() * (Width - 1.6f) : FrontZ + 0.8f + R() * (Depth - FrontZ - 1.6f);
                var (p, n, right) = WallAt(side, along, 0.5f + R() * (H - 1.1f));
                float ang = Mathf.DegToRad(-60 + R() * 120);
                var u = (right * Mathf.Cos(ang) + Vector3.Up * Mathf.Sin(ang)).Normalized();
                var v = n.Cross(u).Normalized();
                int k = 2 + rng.Next(4);
                float len = 0.35f + R() * 1.0f, w = 0.018f + R() * 0.02f, bend = (R() - 0.5f) * 0.12f;
                float gap = w * 2 + 0.012f + R() * 0.04f;   // wider than a rim: the strokes of a set never touch
                float rad = len * 0.55f + k * gap * 0.5f + 0.25f;   // room for the weeps too
                if (!Free(side, p, rad)) continue;
                taken.Add((side, p, rad));
                for (int g = 0; g < k; g++)
                {
                    float l = len * (0.75f + R() * 0.3f);
                    var c = p + v * (g - (k - 1) / 2f) * gap + u * (R() - 0.5f) * 0.08f;
                    Scar(c + n * off, n, u, l, w * 2.0f, bend, rimC, grooveC, coreC);
                    if (R() < 0.25f)   // rust or blood weeping down from the groove's end: off the strip, not over it
                    {
                        var tipEnd = c + u * l * 0.5f * (u.Y < 0 ? 1 : -1);
                        float dl = 0.2f + R() * 0.6f;
                        var col = R() < 0.5f ? rustC : bloodC;
                        Scar(tipEnd + Vector3.Down * (0.03f + dl / 2) + n * off, n, Vector3.Up, dl, 0.012f + R() * 0.01f, 0, col, col, col * 0.8f);
                    }
                }
                break;
            }
        }
        // arrowhead punctures: short deep stabs in tight clusters, the concrete spalled round each
        for (int cl = 0; cl < 12; cl++)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                int side = rng.Next(3);
                float along = side == 2 ? -hw + 1 + R() * (Width - 2) : FrontZ + 1 + R() * (Depth - FrontZ - 2);
                var (p, n, right) = WallAt(side, along, 0.6f + R() * (H - 1.3f));
                if (!Free(side, p, 0.36f)) continue;
                taken.Add((side, p, 0.36f));
                var placed = new System.Collections.Generic.List<Vector3>();
                int cnt = 3 + rng.Next(5);
                for (int q = 0, guard = 0; q < cnt && guard < 40; guard++)
                {
                    var c = p + right * (R() - 0.5f) * 0.4f + Vector3.Up * (R() - 0.5f) * 0.4f;
                    if (placed.Any(o => o.DistanceTo(c) < 0.16f)) continue;
                    placed.Add(c); q++;
                    var u = (right * (R() - 0.5f) + Vector3.Up * (R() - 0.5f)).Normalized();
                    Scar(c + n * off, n, u, 0.09f + R() * 0.05f, 0.05f + R() * 0.03f, 0, rimC, coreC, coreC);
                }
                break;
            }
        }
        // the ceiling round each chain anchor, scored in arcs by the chains swinging off it (radial: they never cross)
        foreach (var (x, z) in new[] { (-1.4f, 9.4f), (3.4f, 9.4f), (1.0f, 11.2f) })
        {
            var a = new Vector3(HangAt.X + x - 1.0f, H, z);
            for (int q = 0; q < 9; q++)
            {
                float t = q * Mathf.Tau / 9 + R() * 0.4f;
                var dir = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                float r0 = 0.25f + R() * 0.15f, l = 0.3f + R() * 0.5f;
                Scar(a + dir * (r0 + l / 2) + Vector3.Down * off, Vector3.Down, dir, l, 0.03f, (R() - 0.5f) * 0.06f, grooveC, grooveC, coreC);
            }
        }
    }
    static StandardMaterial3D? _scarMat;

    /// <summary>A flat tapering groove on a surface: centre c, surface normal n, running along u for len, width w
    /// at the middle, bowed sideways by 'bend'; coloured rim / groove / core across its width.</summary>
    void Scar(Vector3 c, Vector3 n, Vector3 u, float len, float w, float bend, Color rim, Color groove, Color core)
    {
        var v = n.Cross(u).Normalized();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int N = 10;
        // across: rim edge, groove edge, core edge, core edge, groove edge, rim edge
        float[] xs = { -1f, -0.5f, -0.19f, 0.19f, 0.5f, 1f };
        Color[] cs = { rim, groove, core, core, groove, rim };
        var pts = new Vector3[N + 1, xs.Length];
        for (int i = 0; i <= N; i++)
        {
            float t = i / (float)N;
            float half = w * 0.5f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.Pi * t)), 0.6f) + 0.0008f;
            var p = c + u * (t - 0.5f) * len + v * bend * 4 * t * (1 - t);
            for (int k = 0; k < xs.Length; k++) pts[i, k] = p + v * half * xs[k];
        }
        for (int i = 0; i < N; i++)
            for (int k = 0; k < xs.Length - 1; k++)
                foreach (var (ii, kk) in new[] { (i, k), (i, k + 1), (i + 1, k + 1), (i, k), (i + 1, k + 1), (i + 1, k) })
                { st.SetNormal(n); st.SetColor(cs[kk]); st.AddVertex(pts[ii, kk]); }
        Root.AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = _scarMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    // ---------------------------------------------------------------- the body: wings, flight, landing

    /// <summary>How he moves (user 2026-12-14): off the rack he spreads his wings and flaps up; he flies with slow
    /// beats and glides, wings trimmed in where the walls close in; at a door he drops to the floor, folds his wings
    /// in tight along his back and walks through; past it he crouches, spreads them and beats back up.</summary>
    enum Fly { Air, Landing, Walk, TakeOff }
    Fly _fly = Fly.Air;
    float _flyT, _alt = 1, _spread = 1, _flap, _flapAmp, _flare, _walkFrame = 236;
    Node3D _wings = null!, _wingL = null!, _wingR = null!;
    const float FlyY = 1.25f, WalkSpeed = 0.9f;
    bool _figWalking;

    /// <summary>Poses the figure and wings from _alt (0 on the floor .. 1 in the air), _spread (0 folded .. 1 open)
    /// and the beat.</summary>
    void PoseBody(float ft, float figY)
    {
        // the wing mount, taken off his upper spine in the hanging pose the first time: from then on the wings ride
        // the spine bone, so they stay on his back however he leans or walks (user 2026-12-14: they floated off it)
        if (_wingOff == null)
        {
            var sp0 = new Transform3D(_fig.BoneBasis("spine2", "spine1", "spine"), _fig.BoneWorld("spine2", "spine1", "spine"));
            _wingOff = sp0.AffineInverse() * _wings.GlobalTransform;
        }
        _fig.Position = new Vector3(0, figY, 0);
        // in the air the body hangs from the wings: leaning into the flight, legs and arms loose and swinging, lifting
        // a little on each downstroke (user 2026-12-14: "not so stiff in the air")
        float air = _figWalking ? 0 : Mathf.Clamp(figY / FlyY, 0, 1);
        float beat = Mathf.Sin(_flap);
        if (!_figWalking)
        {
            _fig.Dangle(_clock / 38f + _flap * 0.15f, air, air > 0.05f ? 8 * air + Mathf.Sin(_clock / 70f) * 4 : 0);
            _fig.Rotation = new Vector3(Mathf.DegToRad(-(10 + 4 * beat) * air * Mathf.Min(1, _flapAmp / 10f + 0.4f)), 0, Mathf.DegToRad(Mathf.Sin(_clock / 55f) * 3 * air));
        }
        else _fig.Rotation = Vector3.Zero;
        // the attack: coiling back on the wind-up, lunging toward the aim on the strike, arms flung after the chains
        float wind = AtkWindK, strike = AtkStrikeK;
        if (wind > 0 || strike > 0)
        {
            var toAim = _body.GlobalBasis.Inverse() * (_atkAim - _body.GlobalPosition); toAim.Y = 0;
            float yaw = toAim.LengthSquared() > 1e-4f ? Mathf.Atan2(-toAim.X, -toAim.Z) : 0;
            float turn = Mathf.Max(wind, strike);
            _fig.Rotation = new Vector3(_fig.Rotation.X + Mathf.DegToRad(14 * wind - 24 * strike), Mathf.LerpAngle(_fig.Rotation.Y, yaw, turn), _fig.Rotation.Z);
            if (!_figWalking)
            {
                var aimSk = (_fig.Sk!.GlobalTransform.AffineInverse() * _atkAim) - (_fig.Sk.GlobalTransform.AffineInverse() * _fig.BoneWorld("spine2", "spine1", "spine"));
                _fig.Reach(Vector3.Up * 0.6f - aimSk.Normalized() * 0.4f, wind * 0.7f, 0.8f);   // drawn back and up
                _fig.Reach(aimSk, strike, 0.35f);                                                  // thrown at you
            }
        }
        var sp = new Transform3D(_fig.BoneBasis("spine2", "spine1", "spine"), _fig.BoneWorld("spine2", "spine1", "spine"));
        _wings.GlobalTransform = sp * _wingOff.Value;
        // a downstroke is quick and an upstroke slow: shape the sine
        float up = Mathf.Lerp(-12, 10, _spread) + _flapAmp * (beat > 0 ? beat : beat * 0.7f) + _flare * 35 + wind * 40 - strike * 25;
        // folded: swept down and in along his back like a cape, the struts telescoped in; on the wind-up swept back,
        // on the strike flung forward round him
        float fold = (1 - _spread) * 50 + wind * 30 - strike * 45;
        float droop = (1 - _spread) * -38;
        float sc = Mathf.Lerp(0.45f, 1f, _spread) * Mathf.Lerp(0.5f, 1f, Iron / (float)FullIron);   // what SCP-068 has left of them
        _wingL.Transform = Pivot(new Basis(Vector3.Up, Mathf.DegToRad(fold)) * new Basis(Vector3.Back, Mathf.DegToRad(-(up + droop))), new Vector3(-0.14f, 0, 0), sc);
        _wingR.Transform = Pivot(new Basis(Vector3.Up, Mathf.DegToRad(-fold)) * new Basis(Vector3.Back, Mathf.DegToRad(up + droop)), new Vector3(0.14f, 0, 0), sc);
        _flare = Mathf.MoveToward(_flare, 0, ft / 30f);
    }
    Transform3D? _wingOff;

    /// <summary>A wing's transform turning by b and scaling by sc about its shoulder joint (not the mount's centre).</summary>
    static Transform3D Pivot(Basis b, Vector3 shoulder, float sc)
    {
        var bs = b.Scaled(Vector3.One * sc);
        return new Transform3D(bs, shoulder - bs * shoulder);
    }

    void FigWalk(bool on, float dist)
    {
        if (on)
        {
            _walkFrame += dist * 26f;   // CB's walk: 236-260, ~1 m a cycle
            if (_walkFrame > 260) _walkFrame -= 24;
            _fig.SetFrame(_walkFrame);
            _fig.Breathe = 0;
        }
        else if (_figWalking) { _fig.SetFrame(210); _fig.ArmsDown(); }
        _figWalking = on;
    }

    /// <summary>The nearest closed-or-open door ahead of him along 'dir' within 'r' metres (world), or null.</summary>
    // doors within r of a point, from the population's door grid (walking every door four times a tick, reading each
    // position from the engine, was most of SCP-070's ~1 ms/tick while out: 2026-12-16 playtest)
    readonly List<DoorNode> _near = new();
    List<DoorNode> DoorsNear(Vector3 at, float r)
    {
        _near.Clear();
        if (!ScpcbD.World.Npcs.Population.HasDoorGrid)
        { foreach (var dn in Facility.Doors) if (GodotObject.IsInstanceValid(dn)) _near.Add(dn); return _near; }
        foreach (int i in ScpcbD.World.Npcs.Population.DoorsNear(at, at, r))
            if (i < Facility.Doors.Count && GodotObject.IsInstanceValid(Facility.Doors[i])) _near.Add(Facility.Doors[i]);
        return _near;
    }

    DoorNode? DoorAhead(Vector3 at, Vector3 dir, float r)
    {
        DoorNode? best = null; float bd = r;
        foreach (var dn in DoorsNear(at, r))
        {
            var d = dn.GlobalPosition - at; d.Y = 0;
            float len = d.Length();
            if (len < bd && (len < 0.8f || d.Normalized().Dot(dir) > 0.35f)) { bd = len; best = dn; }
        }
        return best;
    }

    /// <summary>Flying: walls ahead (at his chest and out at each wingtip) turn the step into a slide along them, or
    /// stop it; walls close at the sides trim the wings in. Returns the step to take.</summary>
    Godot.Collections.Array<Rid>? _ex; int _exCurtains = -1;
    Vector3 AvoidWalls(Vector3 at, Vector3 step, float figY, ref float roomSide)
    {
        var space = Root.GetWorld3D().DirectSpaceState;
        // the ray exclusions (his own hit box, the foam curtains) only change with the curtains: rebuilt then, not
        // allocated afresh every tick (2026-12-17 playtest: 070 was the costliest annex module, GC at ~20 MB/s)
        if (_ex == null || _exCurtains != _curtains.Count)
        {
            _ex = new Godot.Collections.Array<Rid> { _hit.GetRid() };
            foreach (var c in _curtains) if (GodotObject.IsInstanceValid(c.node)) foreach (var ch in c.node.GetChildren()) if (ch is StaticBody3D b) _ex.Add(b.GetRid());
            _exCurtains = _curtains.Count;
        }
        var ex = _ex;
        uint mask = 1 | DoorNode.DoorLayer;
        float len = step.Length();
        var fwd = new Vector3(step.X, 0, step.Z);
        var side = Vector3.Up.Cross(fwd.LengthSquared() > 1e-8f ? fwd.Normalized() : -_body.GlobalBasis.Z).Normalized();
        float y = figY + 1.25f;
        // the side clearance, for the wings
        roomSide = 9;
        foreach (int s in new[] { -1, 1 })
        {
            var o = at + Vector3.Up * (figY + 1.45f);
            var h = space.Cast(Ray.Q(o, o + side * s * 1.6f, mask, ex));
            if (h.Count > 0) roomSide = Mathf.Min(roomSide, o.DistanceTo((Vector3)h["position"]));
        }
        if (len < 1e-5f) return step;
        var dir = fwd.Normalized();
        float span = Mathf.Lerp(0.3f, 1.1f, _spread);
        foreach (float lat in new[] { 0f, -span, span })
            foreach (float hy in new[] { y, figY + 0.4f })
            {
                var o = at + Vector3.Up * hy + side * lat;
                var h = space.Cast(Ray.Q(o, o + dir * (len + 0.45f), mask, ex));
                if (h.Count == 0) continue;
                var n = (Vector3)h["normal"]; n.Y = 0;
                if (n.LengthSquared() < 0.01f) return Vector3.Zero;
                n = n.Normalized();
                var slide = step - n * step.Dot(n);
                if (slide.Dot(dir) < -1e-5f) return Vector3.Zero;
                step = slide; len = step.Length();
                if (len < 1e-5f) return Vector3.Zero;
                dir = step.Normalized();
            }
        return step;
    }

    // ---------------------------------------------------------------- waking and travelling

    void Wake(string why)
    {
        if (_st != St.Sedated) return;
        _st = St.Stirring; _t = 0;
        SayNear(W(HangAt + Vector3.Up * 2), "The chains overhead groan. SCP-070 lifts his head, eyes still shut, and the iron bars on his back flex.", 6, 18);
        if (Log) GD.Print($"[070] waking ({why})");
    }

    Vector3? _cafe;
    Vector3 Cafeteria()
    {
        // looked up once (a name search over every room, every tick, was most of his cost on the big map)
        if (_cafe is { } c) return c;
        if (A.InGrid && Facility.FindRoom("room2cafeteria") is { } r && Facility.RoomNodes.TryGetValue(r, out var n)) return (_cafe = n.GlobalPosition).Value;
        return W(new Vector3(0, 0, -2.6f));   // the --annex test wing: out in the corridor
    }

    Vector3 Home => W(HangAt);

    /// <summary>The observation post's food shelf (trays still there don't count as put down for him).</summary>
    bool OnShelf(Vector3 l) => l.X < -Width / 2 + 0.8f && l.Z > 2.3f && l.Z < 4.2f && l.Y > 0.7f;

    float _stuckT, _detourT, _detourDeg, _heldT; Vector3 _madeAt; Vector3? _footFrom;

    /// <summary>Somebody in his way: he stays where he is, but finishes landing or folding and goes on breathing and beating
    /// his wings (he froze half-folded: user 2026-12-25).</summary>
    void Hold(float ft)
    {
        if (_fly == Fly.Landing && (_alt = Mathf.MoveToward(_alt, 0, ft / 55f)) <= 0) { _fly = Fly.Walk; _flyT = 0; }
        else if (_fly == Fly.TakeOff && (_alt = Mathf.MoveToward(_alt, 1, ft / 60f)) >= 1) { _fly = Fly.Air; _flyT = 0; }
        _spread = Mathf.MoveToward(_spread, _fly is Fly.Walk or Fly.Landing ? 0 : 0.8f, ft / 30f);
        _flapAmp = Mathf.MoveToward(_flapAmp, _fly is Fly.Walk or Fly.Landing ? 0 : 16 * _spread, ft * 0.6f);
        _flap += ft / 70 * 1.1f * Mathf.Tau;
        FigWalk(false, 0);
        float y = Mathf.Lerp(0, FlyY, Mathf.SmoothStep(0, 1, _alt));
        PoseBody(ft, y - Mathf.Cos(_flap) * 0.05f * _flapAmp / 20f * _alt);
        _hit.Position = new Vector3(0, y, 0);
    }

    /// <summary>The step turned by deg degrees, if most of it gets past the walls.</summary>
    Vector3? TryVeer(Vector3 at, Vector3 want, float deg, float figY, ref float roomSide)
    {
        var r = AvoidWalls(at, want.Rotated(Vector3.Up, Mathf.DegToRad(deg)), figY, ref roomSide);
        return r.Length() > want.Length() * 0.5f ? r : null;
    }

    void TickTravel(float ft)
    {
        var at = _body.GlobalPosition;
        // a tray of food near his way: that'll do
        if (_st == St.Out && _tray == null && Engine.GetPhysicsFrames() % 20 == 0)
        {
            _tray = Inv.WorldItems.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && !i.Data.Picked && i.Visible && i.Data.TempName == "tray070"
                && i.GlobalPosition.DistanceTo(at) < 7 && !OnShelf(L(i.GlobalPosition)));
            if (_tray != null) SayNear(at, "SCP-070's head turns toward the smell of food. The chains swing him that way.", 4);
        }
        if (_tray != null && !GodotObject.IsInstanceValid(_tray)) _tray = null;
        _goal = _st == St.Home ? Home : _tray != null ? _tray.GlobalPosition : Cafeteria();
        // the player standing in his way: he stops, then lashes out
        bool blocked = Player.KillTimer >= 0 && new Vector2(Player.GlobalPosition.X - at.X, Player.GlobalPosition.Z - at.Z).Length() < 1.1f;
        if (blocked) { if ((_blockT += ft) > 70 * 2) { _blockT = 0; Lash("blocked"); } Hold(ft); return; }
        _blockT = Mathf.Max(0, _blockT - ft);
        if (_pinT > 0) return;   // foamed to the ceiling
        if (_beset > 0)
        {
            // SCP-068 on his wings: he hangs where he is and fights
            _flap += ft / 70 * 1.8f * Mathf.Tau; _flapAmp = Mathf.MoveToward(_flapAmp, 30 * _spread, ft);
            FigWalk(false, 0);
            PoseBody(ft, Mathf.Lerp(0, FlyY, Mathf.SmoothStep(0, 1, _alt)) - Mathf.Cos(_flap) * 0.05f * _alt);
            return;
        }
        _walk.Skip = _ex;
        float speed = _fly switch { Fly.Air => Speed, Fly.Walk => WalkSpeed, Fly.Landing => Speed * 0.4f, _ => _flyT < 70 * 0.7f ? 0 : Speed * 0.5f };
        var next = _walk.Advance(A, at, Via(at, _goal, (FrontZ, 2.6f)), speed / 70 * ft, ft);
        var d = next - at; d.Y = 0;
        float figY = Mathf.Lerp(0, FlyY, Mathf.SmoothStep(0, 1, _alt));
        float roomSide = 9;
        if (_fly != Fly.Walk)
        {
            var want = d;
            d = AvoidWalls(at, d, figY, ref roomSide);
            // (user 2026-12-19: "found scp-070 in a tram room stuck on a zone map board") something square across his way -
            // a free-standing board, a pillar - stops the step dead (a head-on hit has nothing to slide along). Held up for
            // half a second, he veers round it, keeping to the side that's clear for a moment; held up for long, he lands
            // and walks past (on foot he doesn't test the walls)
            float wl = want.Length();
            if (wl > 1e-5f && d.Length() < wl * 0.25f)
            {
                _stuckT += ft;
                if (_detourT > 0 && TryVeer(at, want, _detourDeg, figY, ref roomSide) is { } v0) d = v0;
                else if (_stuckT > 35)
                    foreach (float a in new[] { 60f, -60f, 100f, -100f, 140f, -140f })
                        if (TryVeer(at, want, a, figY, ref roomSide) is { } v) { d = v; _detourDeg = a; _detourT = 70 * 1.2f; break; }
                if (_stuckT > 70 * 5 && _fly == Fly.Air) { _fly = Fly.Landing; _flyT = 0; _stuckT = 0; if (Log) GD.Print("[070] stuck in the air: landing to walk past"); }
            }
            else if (_detourT > 0 && TryVeer(at, want, _detourDeg * 0.5f, figY, ref roomSide) is { } v1) { d = v1; _stuckT = 0; }   // clear it before turning back
            else _stuckT = 0;
            _detourT = Mathf.Max(0, _detourT - ft);
            next = at + d;
        }
        var heading = d.LengthSquared() > 1e-8f ? d.Normalized() : -_body.GlobalBasis.Z;
        // held up: no real way made for four seconds, whatever the small moves (drifting to and fro against a tram hall's
        // fittings kept starting the count above again; user 2026-12-25). In the air he lands and goes on by foot till he's
        // well past; on foot, with nobody near to see, he's put on the next point of his way.
        if (new Vector2(at.X - _madeAt.X, at.Z - _madeAt.Z).Length() > 1.5f) { _madeAt = at; _heldT = 0; _travelled += 1.5f; } else _heldT += ft;
        if (_heldT > 70 * 4 && _fly == Fly.Air) { _fly = Fly.Landing; _flyT = 0; _heldT = 0; _footFrom = at; if (Log) GD.Print($"[070] held up at {at:0}: on by foot"); }
        else if (_heldT > 70 * 8 && _fly == Fly.Walk && Players.NearestDistance(at) > 15 && _walk.Path.Count > 1)
        {
            next = _walk.Path[^1].DistanceTo(at) < 4 ? _walk.Path[^1] : _walk.Path[0]; next.Y = AnnexWorld.Floor(A, next); _walk.Path.Clear(); _heldT = 70 * 6; d = Vector3.Zero;
            if (Log) GD.Print($"[070] held up on foot at {at:0}: put on at {next:0}");
        }
        if (_footFrom is { } ff && at.DistanceTo(ff) > 5) _footFrom = null;
        // landing for doors, taking off past them
        var door = DoorAhead(at, heading, 2.6f);
        _flyT += ft;
        switch (_fly)
        {
            case Fly.Air:
                if (door != null) { _fly = Fly.Landing; _flyT = 0; SayNear(at, "SCP-070 drops out of the air, lands in a crouch and folds his iron wings in tight against his back.", 4); }
                break;
            case Fly.Landing:
                _alt = Mathf.MoveToward(_alt, 0, ft / 55f);
                if (_alt <= 0) { _fly = Fly.Walk; _flyT = 0; Sfx.Play3D(_body, "SFX\\Step\\Step1.ogg", 6, 0.8f); }
                break;
            case Fly.Walk:
                if (_footFrom == null && door == null && DoorAhead(at, heading, 1.8f) == null && _flyT > 70 * 1.2f
                    && DoorAhead(at, -heading, 1.6f) == null) { _fly = Fly.TakeOff; _flyT = 0; _flare = 1; SayNear(at, "He crouches, throws his wings wide and beats his way back up off the floor.", 4); }
                break;
            case Fly.TakeOff:
                if (_flyT > 70 * 0.5f) _alt = Mathf.MoveToward(_alt, 1, ft / 60f);
                if (_alt >= 1) { _fly = Fly.Air; _flyT = 0; }
                break;
        }
        // the wings: folded to walk, trimmed by the walls, beating hard to climb, slow beats and glides to cruise
        float wantSpread = _fly is Fly.Walk or Fly.Landing ? 0 : Mathf.Clamp((roomSide - 0.25f) / 1.0f, 0.15f, 1f);
        _spread = Mathf.MoveToward(_spread, wantSpread, ft / (wantSpread < _spread ? 25f : 40f));
        float wantAmp = _fly switch { Fly.TakeOff => 38, Fly.Landing => 22 * _alt, Fly.Walk => 0, _ => (_clock % (70 * 4)) < 70 * 2.5f ? 20 : 4 };
        _flapAmp = Mathf.MoveToward(_flapAmp, wantAmp * _spread, ft * 0.6f);
        float beatsPerS = _fly == Fly.TakeOff ? 2.2f : 1.1f;
        float prevFlap = _flap;
        _flap += ft / 70 * beatsPerS * Mathf.Tau;
        if (_flapAmp > 12 && (int)(prevFlap / Mathf.Tau) != (int)(_flap / Mathf.Tau)) Sfx.Play3D(_body, "SFX\\Room\\106Chamber\\MagnetUp.ogg", 7, 0.35f);
        if (d.LengthSquared() > 1e-6f) _body.GlobalRotation = new Vector3(0, Mathf.LerpAngle(_body.GlobalRotation.Y, Mathf.Atan2(-d.X, -d.Z), Mathf.Min(1, 0.15f * ft)), 0);
        _body.GlobalPosition = next;
        FigWalk(_fly == Fly.Walk && d.Length() > 1e-4f, d.Length());
        figY = Mathf.Lerp(0, FlyY, Mathf.SmoothStep(0, 1, _alt));
        // in the air he bobs with each beat, dipping on the glide
        float bob = _fly == Fly.Walk ? 0 : (-Mathf.Cos(_flap) * 0.05f * _flapAmp / 20f) * _alt;
        PoseBody(ft, figY + bob);
        _hit.Position = new Vector3(0, figY, 0);
        // doors in the way are forced open by the chains
        foreach (var dn in DoorsNear(next, 1.6f))
            if (!dn.Open && dn.GlobalPosition.DistanceTo(next) < 1.6f) { dn.Open = true; Sfx.Play3D(dn, "SFX\\Door\\DoorOpen079.ogg", 6, 0.7f); }
        if (_st == St.Out && _travelled > 18) { _travelled = 0; DropCurtain(next); }
        float arrive = _tray != null ? 0.9f : 2.0f;
        if (new Vector2(_goal.X - next.X, _goal.Z - next.Z).Length() < arrive)
        {
            if (_st == St.Home) { Rehang(); return; }
            _st = St.Eating; _t = 0;
            if (_tray != null) { Inv.WorldItems.Remove(_tray); _tray.QueueFree(); _tray = null; _ateTray = true; }
            SayNear(next, "SCP-070 hangs there and eats, slowly, with his eyes shut.", 5);
        }
    }

    /// <summary>A curtain of chain strung across the corridor behind him: solid for a while, then he reels it in.</summary>
    void DropCurtain(Vector3 at)
    {
        var n = new Node3D { Name = "Chains070" };
        A.AddChild(n);
        n.GlobalPosition = at; n.GlobalRotation = _body.GlobalRotation;
        var chain = AnnexMesh.Solid(new Color(0.32f, 0.28f, 0.25f), 0.6f, 0.7f);
        for (int i = 0; i < 9; i++)
        {
            float x = -1.6f + i * 0.4f;
            AnnexMesh.Tube(n, new[] { new Vector3(x, 3.2f, 0), new Vector3(x + 0.05f, 1.6f, 0.04f), new Vector3(x - 0.04f, 0.05f, 0) }, _ => 0.012f, chain, 8, 5);
            AnnexMesh.Cyl(n, new Vector3(x - 0.04f, 0.05f, 0), 0.03f, 0.08f, chain, null, 4, 0.001f);
        }
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.6f, 3.2f, 0.12f) }, Position = new Vector3(0, 1.6f, 0) });
        n.AddChild(body);
        _curtains.Add((n, _clock + 70 * 30)); _ex = null; AnnexRoomSync.Spawned.Add(n);
        Sfx.Play3D(n, "SFX\\Room\\106Chamber\\MagnetDown.ogg", 10, 0.6f);
        if (Log) GD.Print($"[070] chain curtain at {L(at)}");
    }

    void Rehang()
    {
        _st = St.Sedated; _t = 0; _travelled = 0; _sleepUntil = _clock + Lapse;
        _body.Reparent(Root, true);
        _body.Position = HangAt; _body.Rotation = Vector3.Zero;
        _fig.Position = new Vector3(0, HangY, 0);
        _cellChains.Visible = true; _cellChains.Scale = Vector3.One; _cellChains.Position = Vector3.Zero;
        _fly = Fly.Air; _alt = 1; _spread = 1; _flapAmp = 0; FigWalk(false, 0);
        _fig.Rotation = Vector3.Zero; _fig.SetFrame(210); _fig.ArmsDown();
        PoseBody(0, HangY); _hit.Position = new Vector3(0, HangY, 0);
        SayNear(W(HangAt), "SCP-070 swings back into his cell, hooks his chains into the ceiling anchors and goes still.", 5, 18);
        if (Log) GD.Print("[070] home");
    }
    float _sleepUntil = Lapse;

    // ---------------------------------------------------------------- the lash

    // The attack (user 2026-12-14: "give SCP-070 an attacking animation"): a wind-up, his wings rearing back and
    // up and his body coiling, the chains rattling; then the strike, wings snapping forward, arms flung at you and
    // a fan of barbed chains whipping out to where you stood; then he reels them back in. It lands on the strike,
    // not the wind-up, so getting out of reach in that half-second saves you.
    const float AtkWind = 70 * 0.55f, AtkStrike = 70 * 0.18f, AtkBack = 70 * 0.8f;
    float _atkT = -1, _atkFreeze = -1;
    string _atkWhy = "";
    Vector3 _atkAim;                       // world point the chains are thrown at
    bool _atkLanded;
    readonly System.Collections.Generic.List<(Node3D Root, MeshInstance3D[] Links, MeshInstance3D Head, Node3D Wing, Vector3 Tip, Vector3 Off, float Lag)> _whips = new();
    Node3D? _whipRoot;

    float AtkWindK => _atkT < 0 ? 0 : _atkT < AtkWind ? Mathf.SmoothStep(0, 1, _atkT / AtkWind) : _atkT < AtkWind + AtkStrike ? 1 - (_atkT - AtkWind) / AtkStrike : 0;
    float AtkStrikeK => _atkT < AtkWind ? 0 : _atkT < AtkWind + AtkStrike ? (_atkT - AtkWind) / AtkStrike : Mathf.Max(0, 1 - (_atkT - AtkWind - AtkStrike) / AtkBack);

    void Lash(string why, Vector3? aimAt = null)
    {
        if (_st is St.Dead or St.Fallen || _lashCd > 0 || _pinT > 0 || _atkT >= 0) return;
        _lashCd = 70 * 3; _atkT = 0; _atkWhy = why; _atkLanded = false;
        var at = _body.GlobalPosition + Vector3.Up * (_fig.Position.Y + 1.2f);
        // aim: the player if close, else the nearest person, else straight ahead
        _atkAim = at + _body.GlobalBasis * Vector3.Forward * 3;
        float best = LashR + 1.5f;
        if (Player.KillTimer >= 0 && Player.GlobalPosition.DistanceTo(at) < best) { best = Player.GlobalPosition.DistanceTo(at); _atkAim = Player.GlobalPosition + Vector3.Up * 0.3f; }
        foreach (var h in NpcHuman.All)
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(at) < best) { best = h.GlobalPosition.DistanceTo(at); _atkAim = h.GlobalPosition + Vector3.Up * 1.2f; }
        if (aimAt is { } wire) _atkAim = wire;
        Sfx.Play3D(_body, "SFX\\Room\\106Chamber\\MagnetUp.ogg", 14, 1f);
        SayNear(_body.GlobalPosition, "His wings rear back with a shriek of iron and every chain draws taut.", 3, 16);
        BuildWhips();
        if (Log) GD.Print($"[070] lash wind-up ({why})");
    }

    void BuildWhips()
    {
        ClearWhips();
        _whipRoot = new Node3D { Name = "Whips070", TopLevel = true };
        _body.AddChild(_whipRoot); Sent(_whipRoot);   // (joined players: they were never told of it; 2026-12-24)
        var chainM = AnnexMesh.Solid(new Color(0.2f, 0.17f, 0.15f), 0.55f, 0.75f);
        var dark = AnnexMesh.Solid(new Color(0.12f, 0.1f, 0.09f), 0.5f, 0.75f);
        var link = new CylinderMesh { TopRadius = 0.007f, BottomRadius = 0.007f, Height = 1, RadialSegments = 5, Rings = 1, Material = chainM };
        var head = new CylinderMesh { TopRadius = 0.001f, BottomRadius = 0.028f, Height = 0.14f, RadialSegments = 4, Rings = 1, Material = dark };
        int n = 0;
        foreach (var (wing, sgn) in new[] { (_wingL, -1f), (_wingR, 1f) })
            foreach (float ang in new[] { -12f, 8, 28, 48, 68 })
            {
                float a = Mathf.DegToRad(ang), len = 1.15f - (ang + 12) / 20 * 0.1f;
                var tip = new Vector3(sgn * 1.4f, 0.6f, 0.09f) + new Vector3(sgn * Mathf.Cos(a), -Mathf.Sin(a), 0) * len;
                var r = new Node3D();
                _whipRoot.AddChild(r);
                var links = new MeshInstance3D[14];
                for (int k = 0; k < links.Length; k++) { links[k] = new MeshInstance3D { Mesh = link, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; r.AddChild(links[k]); }
                var hd = new MeshInstance3D { Mesh = head, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                r.AddChild(hd);
                // where each barb lands round the aim point: a fan, some short, some long
                var off = new Vector3(Mathf.Sin(n * 2.4f) * 0.6f, Mathf.Cos(n * 1.7f) * 0.45f, Mathf.Sin(n * 3.1f) * 0.6f);
                _whips.Add((r, links, hd, wing, tip, off, (n % 4) * 0.06f));
                n++;
            }
        _whipRoot.Visible = false;
    }

    void ClearWhips()
    {
        if (_whipRoot != null && GodotObject.IsInstanceValid(_whipRoot)) _whipRoot.QueueFree();
        _whipRoot = null; _whips.Clear();
    }

    /// <summary>Runs the attack: the chains out and back, the strike landing once.</summary>
    void TickAttack(float ft)
    {
        if (_atkT < 0) return;
        if (_st == St.Dead || _pinT > 0) { _atkT = -1; ClearWhips(); return; }
        float before = _atkT;
        _atkT += ft;
        if (before < AtkWind && _atkT >= AtkWind)
        {
            Sfx.Play3D(_body, "SFX\\Room\\106Chamber\\MagnetDown.ogg", 14, 1f);
            SayNear(_body.GlobalPosition, "The wings snap forward and the chains whip out at once, barbs first.", 3, 16);
        }
        // the barbs reach out over the strike and are hauled back in after it
        float ext = _atkT < AtkWind ? 0 : _atkT < AtkWind + AtkStrike ? (_atkT - AtkWind) / AtkStrike : Mathf.Max(0, 1 - (_atkT - AtkWind - AtkStrike) / (AtkBack * 0.8f));
        if (_whipRoot != null)
        {
            _whipRoot.Visible = ext > 0.01f;
            foreach (var w in _whips)
            {
                float e = Mathf.Clamp((ext - w.Lag) / (1 - w.Lag), 0, 1);
                e = 1 - (1 - e) * (1 - e);
                var a = w.Wing.ToGlobal(w.Tip);
                var goal = _atkAim + w.Off;
                var b = a.Lerp(goal, e);
                var dir = b - a; float len = dir.Length();
                // a whip's curve: bowed sideways and sagging, the bow straightening as it reaches full stretch
                var side = dir.Cross(Vector3.Up).Normalized();
                float bow = (1 - e * 0.6f) * len * 0.1f;
                float ph = _clock * 0.35f + w.Lag * 30;
                // a wave running down the chain, as a whip's crack does, plus a sag
                Vector3 Pt(float t) => a.Lerp(b, t) + side * bow * Mathf.Sin(Mathf.Pi * t) * Mathf.Sin(ph - t * 7)
                    + Vector3.Up * bow * 0.6f * Mathf.Sin(Mathf.Pi * t) * Mathf.Cos(ph * 0.8f - t * 6) + Vector3.Down * len * 0.05f * Mathf.Sin(Mathf.Pi * t);
                for (int k = 0; k < w.Links.Length; k++)
                {
                    var p0 = Pt(k / (float)w.Links.Length); var p1 = Pt((k + 1) / (float)w.Links.Length);
                    var d = p1 - p0; float l = d.Length();
                    w.Links[k].Visible = l > 0.005f;
                    if (l <= 0.005f) continue;
                    w.Links[k].GlobalTransform = new Transform3D(BasisAlong(d / l).Scaled(new Vector3(1, l, 1)), (p0 + p1) / 2);
                }
                var hd = (Pt(1) - Pt(0.9f)); if (hd.LengthSquared() < 1e-6f) hd = dir.LengthSquared() > 1e-6f ? dir : Vector3.Down;
                w.Head.GlobalTransform = new Transform3D(BasisAlong(hd.Normalized()), b);
                w.Head.Visible = len > 0.02f;
            }
        }
        // the strike lands at full stretch, on whoever is still in reach of it
        if (!_atkLanded && _atkT >= AtkWind + AtkStrike * 0.8f)
        {
            _atkLanded = true;
            var at = _body.GlobalPosition + Vector3.Up * (_fig.Position.Y + 1.0f);
            if (Player.KillTimer >= 0 && Player.GlobalPosition.DistanceTo(at) < LashR && Player.GlobalPosition.DistanceTo(_atkAim) < 2.2f)
            {
                float k = Player.Through(0.5f);
                Player.HurtBy(DeathKind.Default, at);
                Player.Injuries += 2.6f * k; Player.Bloodloss += 35 * k;
                Player.Shake = 4;
                Sfx.Play2D(Player, $"SFX\\Character\\D9341\\Damage{Rng.Next(1, 10)}.ogg");
                Say(k < 1 ? "A barbed chain tears across your vest and into your arm. The vest took most of it." : "Barbed arrowheads rip through you on the end of a chain. You're bleeding badly.", 4);
                if (Player.Injuries > 5) Player.Kill("Subject D-9341 found with numerous deep puncture wounds consistent with barbed chain. SCP-070 had passed through the corridor shortly before.");
            }
            foreach (var h in NpcHuman.All.ToList())
                if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(at) < LashR && h.GlobalPosition.DistanceTo(_atkAim) < 2.5f) h.Hurt(70);
            Scp068.Lashed(at, _atkAim, 2.2f);
            if (Log) GD.Print($"[070] lash strike ({_atkWhy})");
        }
        if (_atkT >= AtkWind + AtkStrike + AtkBack) { _atkT = -1; ClearWhips(); }
    }

    static Basis BasisAlong(Vector3 d)
    {
        var up = Mathf.Abs(d.Dot(Vector3.Right)) < 0.95f ? Vector3.Right : Vector3.Forward;
        var x = up.Cross(d).Normalized(); var z = x.Cross(d).Normalized();
        return new Basis(x, d, z);
    }

    // ---------------------------------------------------------------- the foam

    void Foam(ItemNode gun, bool force = false)
    {
        if (gun.Data.State <= 0) { Say("The foam gun coughs. It's empty.", 3); return; }
        gun.Data.State--;
        Sfx.Play2D(Player, "SFX\\Interact\\PickItem2.ogg");
        float dist = Player.GlobalPosition.DistanceTo(_body.GlobalPosition);
        bool hit = force || _st is St.Out or St.Eating or St.Home or St.Stirring && dist < 12 && (LookAt(L(_body.GlobalPosition + Vector3.Up * 2)) > 0.85f || dist < 3);
        if (!hit) { Say($"A gout of grey foam splats uselessly. ({gun.Data.State:0} charges left)", 3); return; }
        _pinT = PinTicks;
        Say($"The foam swells round his chains and sets hard. SCP-070 strains against it, then hangs still. ({gun.Data.State:0} charges left)", 5);
        if (Log) GD.Print($"[070] pinned ({gun.Data.State} left)");
    }

    // ---------------------------------------------------------------- tick

    public override System.Collections.Generic.IEnumerable<Vector3>? CoastBodies => GodotObject.IsInstanceValid(_body) ? new[] { _body.GlobalPosition } : System.Array.Empty<Vector3>();   // think-rate LOD: checked to run on elapsed time

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        _clock += ft;
        if (_lashCd > 0) _lashCd -= ft;
        if (_atkFreeze >= 0)   // test hold: one moment of the attack, posed in mid-air
        {
            if (_atkT < 0) BuildWhips();
            _atkT = _atkFreeze - ft; TickAttack(ft); PoseBody(ft, FlyY); return;
        }
        TickAttack(ft);
        for (int ci = _curtains.Count - 1; ci >= 0; ci--) { var c = _curtains[ci]; if (_clock > c.until) { _curtains.RemoveAt(ci); _ex = null; if (GodotObject.IsInstanceValid(c.node)) c.node.QueueFree(); } }
        if (_st is St.Dead or St.Fallen) return;
        TickWire(ft);
        // pinned: the clock to smothering
        if (_pinT > 0)
        {
            _pinT -= ft; _pinTotal += ft;
            if (_pinTotal > Smother * 0.66f && (int)((_pinTotal - ft) / 350) != (int)(_pinTotal / 350)) SayNear(_body.GlobalPosition, "The foam has crept up over his shoulders and neck. His breathing is a thin whistle.", 4);
            if (_pinTotal > Smother) { Die(); return; }
        }
        else _pinTotal = Mathf.Max(0, _pinTotal - ft * 0.5f);
        // hostile SCPs that come for him are torn apart
        if (_st != St.Sedated && Engine.GetPhysicsFrames() % 16 == 0 && Root.GetParent()?.GetParent() is Node gr)
            foreach (var z in ScpcbD.World.Npcs.ScpNodes.Under(gr).OfType<NpcZombie>())
                if (!z.IsDead && z.GlobalPosition.DistanceTo(_body.GlobalPosition) < 3.5f) { z.TakeBullet(999); SayNear(z.GlobalPosition, "SCP-070's chains snap out and take the thing apart.", 4); }
        switch (_st)
        {
            case St.Sedated:
                if (_clock > _sleepUntil) Wake("sedative lapsed");
                break;
            case St.Stirring:
            {
                // coming off the rack: the chains strain and shudder (0-2 s), let go and reel up into the anchors
                // (2-3 s) as he drops and the wings snap open, then he beats his way up off the hoist (3-6 s)
                _t += ft;
                float s = _t / 70;
                if (s < 2) _cellChains.Position = new Vector3(Mathf.Sin(_clock * 1.7f) * 0.02f * s, 0, 0);
                else if (s < 3)
                {
                    if (s - ft / 70 < 2) { Sfx.Play3D(_body, "SFX\\Room\\106Chamber\\MagnetDown.ogg", 10, 0.9f); _flare = 1; }
                    float k = s - 2;
                    _cellChains.Scale = new Vector3(1, 1 - k * 0.9f, 1);
                    _cellChains.Position = new Vector3(0, (H - 0.1f) * k * 0.9f, 0);
                }
                else _cellChains.Visible = false;
                float drop = s < 2 ? 0 : s < 2.6f ? (s - 2) / 0.6f * 0.35f : Mathf.Max(0, 0.35f - (s - 2.6f) * 0.25f);
                _flapAmp = s < 2 ? 0 : s < 4.5f ? 38 : 22;
                _flap += ft / 70 * (s < 4.5f ? 2.2f : 1.2f) * Mathf.Tau * (s < 2 ? 0 : 1);
                float y = Mathf.Lerp(HangY, FlyY, Mathf.Clamp((s - 3) / 2.5f, 0, 1)) - drop;
                PoseBody(ft, y - (s >= 2 ? Mathf.Cos(_flap) * 0.05f : 0));
                if (_t < 70 * 6) break;
                _alt = 1; _fly = Fly.Air;
                _st = St.Out; _t = 0; _ateTray = false;
                _cellChains.Visible = false;
                _body.Reparent(A, true);
                _lastPos = _body.GlobalPosition;
                if (Entrance != null) Entrance.Open = true;
                SayNear(W(HangAt), "SCP-070 tears loose of his chains and flies out of the cell on slow iron wingbeats, eyes shut, sleepwalking.", 6, 18);
                break;
            }
            case St.Out: case St.Home:
                TickTravel(ft);
                break;
            case St.Eating:
                _flap += ft / 70 * 1.0f * Mathf.Tau; _flapAmp = Mathf.MoveToward(_flapAmp, _fly == Fly.Walk ? 0 : 14, ft * 0.5f);
                PoseBody(ft, Mathf.Lerp(0, FlyY, Mathf.SmoothStep(0, 1, _alt)) - Mathf.Cos(_flap) * 0.03f * _alt);
                if ((_t += ft) < EatTicks) break;
                _st = St.Home; _t = 0; _travelled = 0;
                if (Log) GD.Print($"[070] fed ({(_ateTray ? "tray" : "cafeteria")}), heading home");
                break;
        }
    }

    void Die()
    {
        _st = St.Dead;
        _fig.Breathe = 0;
        SayNear(_body.GlobalPosition, "Under the foam, SCP-070 stops moving. He's suffocated.", 6);
        if (Log) GD.Print("[070] smothered");
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "foam070": Foam(item); Inv.SelectedItem = null; return true;
            case "tray070": Say("A tray of canteen food. Meat, bread, an apple.", 3); Inv.SelectedItem = null; return true;
        }
        return false;
    }

    /// <summary>Chaos difficulty (and SCP-090 / --stress): out now.</summary>
    public override bool CanBreach => _st == St.Sedated;
    public override bool ForceBreach() { if (!CanBreach) return false; Wake("breach forced"); return true; }
    public override string Describe() => $"{_st} iron {Iron} t {_t / 70:0} clock {_clock / 70:0}/{_sleepUntil / 70:0}s pin {_pinT / 70:0}/{_pinTotal / 70:0}s curtains {_curtains.Count} fly {_fly} alt {_alt:0.00} spread {_spread:0.00} at {(_body.IsInsideTree() ? L(_body.GlobalPosition).ToString("0.0") : "-")}";

    public override void Test(string arg)
    {
        if (arg.StartsWith("strikeat"))
        {
            _st = St.Out; _cellChains.Visible = false;
            _body.Position = new Vector3(1, 0, 8); _body.Rotation = Vector3.Zero;
            _atkAim = W(new Vector3(-0.8f, 1.0f, 5.6f)); _atkLanded = true;
            _atkFreeze = float.Parse(arg[9..], System.Globalization.CultureInfo.InvariantCulture) * 70;
            return;
        }
        switch (arg)
        {
            case "wake": Wake("test"); _t = 70 * 5; break;
            case "stripped": Iron = 1; LoseIron(); Player.Teleport(W(new Vector3(2.6f, 0.3f, FrontZ + 1.6f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            // a zone-map-sized board square across his way out (the 2026-12-19 tram-hall stand): he should veer round it
            case "board":
                Wake("test"); _t = 70 * 5;
                Kit.Box(new Vector3(HangAt.X, 1.3f, 7.0f), new Vector3(1.7f, 2.6f, 0.08f), AnnexKit.Mat("whitewall.jpg"), 1f, true);
                Player.Teleport(W(new Vector3(-4.5f, 0.3f, 1.5f)));   // out of his way, in the observation post
                for (int s = 10; s <= 70; s += 10) Root.GetTree().CreateTimer(s).Timeout += () => GD.Print($"[070] board: {Describe()}");
                break;
            case "leaf":
                foreach (var dn in Facility.Doors) if (InsideLocal(L(dn.GlobalPosition), 1))
                {
                    dn.SnapOpen();
                    foreach (var vi in dn.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                    { var bb = vi.GlobalTransform * vi.GetAabb(); var a0 = L(bb.Position); var a1 = L(bb.End); GD.Print($"leaf door@{L(dn.GlobalPosition):0.00} {vi.Name}: x {Mathf.Min(a0.X, a1.X):0.00}..{Mathf.Max(a0.X, a1.X):0.00} z {Mathf.Min(a0.Z, a1.Z):0.00}..{Mathf.Max(a0.Z, a1.Z):0.00}"); }
                }
                break;
            case "vest":
            {
                // the vest's four slots, on whoever joined (else the local player): put on with something in it, filled, taken off, put on again, destroyed
                var who = Players.All.FirstOrDefault(p => !p.IsLocal && p.Inv != null) ?? Player; var inv = who.Inv ?? Inv; ItemNode vest = null!;
                ItemNode New(string n, string t) { var b = ToBlitz(who.GlobalPosition); return Facility.SpawnItem(n, t, b.X, b.Y, b.Z); }
                void At(float s, System.Action a) => Root.GetTree().CreateTimer(s).Timeout += () => { using (Players.FocusOn(who)) a(); };
                void P(string s) => GD.Print($"[cross] vest {s}: worn {who.WearingVest} open {inv.OpenSlots} free {inv.FreeSlot()} [{string.Join(",", inv.Slots.Select(x => x?.Data.TempName ?? "_"))}] in the vest [{string.Join(",", Inventory.Contents(vest.Data).Select(d => d.TempName))}] on the floor {(GodotObject.IsInstanceValid(vest) && !vest.Data.Picked)}");
                bool stay = ScpcbD.Core.CmdArgs.All.Contains("--veststay");
                At(0.2f, () => { foreach (var s in inv.Slots.ToArray()) if (s != null) inv.RemoveItem(s); vest = New("Heavy Ballistic Vest", "finevest"); var c = New("Quarter", "25ct"); c.Data.Picked = true; c.Visible = false; vest.Data.SecondInv[1] = c.Data; inv.PickItem(vest); P("picked up"); });
                At(6, () => { P("on"); for (int i = 0; i < (stay ? 11 : 14); i++) inv.PickItem(New("9V Battery", "bat")); P("filled"); });
                At(6.3f, () =>
                {
                    // a medical bag: not into the vest by hand, by picking up, or left there by an older save
                    for (int i = 1; i < inv.Slots.Length; i++) if (inv.Slots[i] is { } s && (i is 3 or 11 or 12)) inv.RemoveItem(s); var bag = New("Medical Bag", "medbag"); inv.PickItem(bag); P("bag picked up");
                    inv.Apply(new PlayerAct(PlayerActKind.Move, 3, 11)); P($"bag moved to 11: '{Messages.Text}'"); inv.PickItem(New("9V Battery", "bat")); var b2 = New("Medical Bag", "medbag"); inv.PickItem(b2); P($"second bag taken {b2.Data.Picked}: '{Messages.Text}'"); Facility.RemoveItem(b2);
                    if (inv.Slots[12] is { } o) inv.RemoveItem(o); inv.Slots[3] = null; inv.Slots[12] = bag; P("bag put in 12 as by an old save");
                });
                At(6.8f, () => { P("half a second on"); if (inv.Slots.FirstOrDefault(s => s?.Data.TempName == "medbag") is { } b) inv.RemoveItem(b); while (inv.FreeSlot() >= 0) inv.PickItem(New("9V Battery", "bat")); });
                if (stay) break;
                At(7, () => { inv.SelectedItem = vest; });
                At(13, () => { P("off"); inv.Apply(new PlayerAct(PlayerActKind.Move, 1, 11)); P("moved to a shut slot"); inv.PickItem(vest); });
                At(19, () => { P("on again"); inv.RemoveItem(vest); P("destroyed"); GD.Print($"[cross] vest: loose now {Facility.Items.Count(i => !i.Data.Picked && i.GlobalPosition.DistanceTo(who.GlobalPosition) < 3)}"); });
                break;
            }
            case "strike": Wake("test"); _t = 70 * 3; Root.GetTree().CreateTimer(6.0).Timeout += () => { _lashCd = 0; Lash("test"); }; break;
            case "doors": foreach (var dn in Facility.Doors) if (InsideLocal(L(dn.GlobalPosition), 1)) dn.Open = true; break;
            case "rack": Wake("test"); Player.Teleport(W(new Vector3(-2.5f, 1.4f, FrontZ + 1.5f)), Mathf.DegToRad(RootYawDeg + 150)); break;
            case "lash":
                Wake("test"); _t = 70 * 5; Player.Teleport(W(new Vector3(2.6f, 1.4f, FrontZ + 1.6f)), Mathf.DegToRad(RootYawDeg + 180));
                Root.GetTree().CreateTimer(4.0).Timeout += () => ScpAttack.Attempt("070");
                break;
            case "tray":
                Wake("test"); _t = 70 * 5;
                var t = Item("Food Tray", "tray070", new Vector3(2.6f, 0.1f, 2.0f));
                break;
            case "foam":
                Wake("test"); _t = 70 * 5;
                var g = Item("Sticky Foam Gun", "foam070", PlayerLocal + Vector3.Up); if (g != null) { g.Data.State = 6; Inv.PickItem(g); }
                Player.Teleport(W(new Vector3(2.6f, 1.4f, 1.0f)), Mathf.DegToRad(RootYawDeg + 180));
                Root.GetTree().CreateTimer(8.5).Timeout += () => { if (g != null) { _pinTotal = Smother - 70 * 2; Foam(g, true); } };
                break;
        }
        GD.Print($"[070] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-070

Object Class: Safe

Special Containment Procedures: SCP-070 is to be kept sedated, suspended by its chains from the reinforced anchors in its 10 m x 10 m cell. Personnel entering the cell must wear puncture-proof vests and carry no weapons. Should SCP-070 wake, it is not to be obstructed or provoked; personnel are to clear its path and wait. A sticky-foam gun is kept at the observation post for restraint; foam is to be applied to the chains only.

Description: SCP-070 is a human male of about twenty years, into whose back two articulated lengths of flat iron bar have been fused. Some twenty chains hang from each, ending in barbed arrowheads, which SCP-070 controls with great precision.

When not sedated, SCP-070 is generally calm. Its most consistent behaviour is to make its way, along ceilings, to the nearest available food, eat, and return to its cell. If obstructed or attacked, it strikes out with all of its chains at once, with lethal results within roughly five metres.";

    const string Feeding = @"FEEDING SCHEDULE - SCP-070

Trays at 08:00, 13:00, 19:00. Leave the tray in the airlock and close the inner door; he'll come down for it.

If he's ever loose: PUT A TRAY DOWN IN FRONT OF HIM and get out of the way. He'll take the food over anything else.

DO NOT stand under him. DO NOT shoot him. If you have to foam him, foam the chains and then CLEAR THE FOAM within the minute - Dr. Ivers nearly lost him in '09.";
}
