using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-073 "Cain" (Kain Pathos Crow). Euclid; Site-17 in the article, where he goes where he likes; here he's a transfer,
/// with a two-room cell in Entrance Zone: everything metal (table, chairs, bed, the steel bathroom), nothing wooden, no
/// paper; a tracker monitor at the guard desk. User 2026-12-14: no keycard on his door - plain buttons.
/// User-approved card 2026-12-14: he walks the whole facility (a dot on the S-NAV). He leads the guards he meets to
/// re-secure loose SCPs and to collect stranded scientists; he's neutral to Class-D, and never joins the player. Talk to
/// him and he'll tell you, from his perfect memory, how any SCP you've come across is kept. Whatever is done to him
/// happens to whoever did it (the player, people, SCPs). Plants wither near him (SCP-060's sapling dies and can't grow a
/// new sample while he's close). He keeps away from SCP-076.
/// </summary>
public sealed partial class Scp073 : AnnexModule
{
    public override string Number => "073";
    public override string Title => "\"Cain\"";
    public override string Zone => "EZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 0;   // user 2026-12-14: no keycard restriction on his cell - door buttons

    const float H = 3.0f, WallZ = 5.2f;
    static readonly Vector3 DeskAt = new(3.6f, 0, 1.6f), TableAt = new(-2.2f, 0, 3.2f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    static Scp073? _cur;
    NpcHuman? _cain;
    Label3D _tracker = null!;
    float _think, _escortT;
    Vector3? _dest;
    string _destWhat = "";
    readonly List<NpcHuman> _escort = new();
    /// <summary>SCPs the player has come across (annex modules entered, CB SCPs seen close), for Cain's memory.</summary>
    public static readonly HashSet<string> Seen = new();
    float _seenScan;
    /// <summary>SCP-076's Able, when he's in the facility (Cain keeps away; Able goes for him on sight).</summary>
    public static Node3D? Able;

    public override (Vector3 eye, Vector3 at) Photo => (TableAt + new Vector3(0.6f, 0, 1.9f), TableAt + new Vector3(0.1f, 1.25f, -0.75f));   // across the table, at him

    /// <summary>True when SCP-073 is within 20 m of a point: plants there wither.</summary>
    public static bool Withers(Vector3 world) => _cur?._cain is { } c && GodotObject.IsInstanceValid(c) && !c.IsDead && c.GlobalPosition.DistanceTo(world) < 20;
    /// <summary>Cain himself (for SCP-076).</summary>
    public static NpcHuman? Cain => _cur?._cain is { } c && GodotObject.IsInstanceValid(c) && !c.IsDead ? c : null;

    public override void Build()
    {
        _cur = this;
        Seen.Clear();
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        var steel = AnnexMesh.Solid(new Color(0.62f, 0.63f, 0.65f), 0.35f, 0.75f);
        var dark = AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.45f, 0.6f);
        // Containment (article): a two-room cell with a bathroom, every piece of furniture and every item in it
        // non-organic - no wood, no paper, no cotton, nothing grown in soil (it rots in his hands). He reads from a
        // terminal, eats meat only, and wears a tracker whose position shows at the guard desk.
        var brushed = AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.58f), 0.5f, 0.7f);
        var rubber = AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.09f), 0.9f);
        // ---- the front room
        Kit.Light(new Vector3(0, H - 0.15f, 2.6f), new Color(1f, 0.97f, 0.92f), 1.0f, 8);
        // the steel table with three steel chairs, his meal on a steel tray (meat only)
        Kit.Box(TableAt + new Vector3(0, 0.74f, 0), new Vector3(1.4f, 0.04f, 0.8f), steel, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(TableAt + new Vector3(sx * 0.64f, 0.37f, sz * 0.34f), new Vector3(0.04f, 0.74f, 0.04f), steel, 1f, false);
        // (SteelChair's back is at its local +z: the far chairs yaw 0, his own 180 - they faced away from the table, user 2026-12-16)
        foreach (float dx in new[] { -0.45f, 0.45f }) SteelChair(TableAt + new Vector3(dx, 0, 0.75f), 0, steel);
        SteelChair(TableAt + new Vector3(0.1f, 0, -0.75f), 180, steel);
        Kit.Box(TableAt + new Vector3(0.15f, 0.77f, -0.12f), new Vector3(0.42f, 0.015f, 0.3f), brushed, 1f, false);   // the tray
        var meat = AnnexMesh.Solid(new Color(0.42f, 0.16f, 0.1f), 0.7f);
        var plateN = new Node3D { Position = TableAt + new Vector3(0.1f, 0.79f, -0.12f) };
        Root.AddChild(plateN);
        AnnexMesh.Cyl(plateN, Vector3.Zero, 0.11f, 0.012f, steel, null, 20);                                    // a steel plate
        AnnexMesh.Ball(plateN, new Vector3(0, 0.018f, 0), 0.07f, meat, new Vector3(1.2f, 0.25f, 0.85f));        // a steak
        AnnexMesh.Cyl(plateN, new Vector3(0.21f, 0.05f, 0.05f), 0.035f, 0.1f, steel, null, 14);                 // a steel cup
        AnnexMesh.Box(plateN, new Vector3(-0.16f, 0.004f, 0.02f), new Vector3(0.012f, 0.006f, 0.17f), steel);    // fork, knife
        AnnexMesh.Box(plateN, new Vector3(-0.13f, 0.004f, 0.02f), new Vector3(0.016f, 0.006f, 0.19f), steel);
        // steel shelving against the left wall: what he's allowed to keep - all of it metal, glass or stone
        // an open steel frame: a back panel and two sides, so what's on it shows
        Kit.Box(new Vector3(-hw + 0.052f, 1.0f, 1.2f), new Vector3(0.02f, 2.0f, 1.4f), dark, 1f, false);
        foreach (float dz in new[] { -0.69f, 0.69f }) Kit.Box(new Vector3(-hw + 0.25f, 1.0f, 1.2f + dz), new Vector3(0.4f, 2.0f, 0.02f), dark, 1f, false);
        Kit.Collider(new Vector3(-hw + 0.25f, 1.0f, 1.2f), new Vector3(0.44f, 2.0f, 1.4f));
        for (int i = 0; i < 4; i++) Kit.Box(new Vector3(-hw + 0.25f, 0.3f + i * 0.5f, 1.2f), new Vector3(0.4f, 0.03f, 1.36f), steel, 1f, false);
        var shelfN = new Node3D { Position = new Vector3(-hw + 0.28f, 0, 1.2f) };
        Root.AddChild(shelfN);
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.85f, 0.85f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        var bronzeM = AnnexMesh.Solid(new Color(0.72f, 0.5f, 0.28f), 0.35f, 0.85f);
        AnnexMesh.Cyl(shelfN, new Vector3(0, 0.44f, -0.45f), 0.08f, 0.25f, glass, null, 16);                     // a glass water jug
        for (int i = 0; i < 3; i++) AnnexMesh.Cyl(shelfN, new Vector3(0.02f, 0.37f, -0.18f + i * 0.1f), 0.035f, 0.11f, steel, null, 12);   // cups
        AnnexMesh.Box(shelfN, new Vector3(0, 0.89f, -0.35f), new Vector3(0.22f, 0.24f, 0.08f), rubber);          // a radio (plastic and steel)
        AnnexMesh.Cyl(shelfN, new Vector3(0.0f, 0.95f, -0.33f), 0.012f, 0.3f, steel, null, 8).RotationDegrees = new Vector3(0, 0, 30);
        for (int i = 0; i < 6; i++) AnnexMesh.Box(shelfN, new Vector3(0, 0.88f, 0.05f + i * 0.08f), new Vector3(0.2f, 0.12f, 0.06f), i % 2 == 0 ? steel : dark);   // engraved steel tablets
        AnnexMesh.Box(shelfN, new Vector3(0, 1.38f, -0.25f), new Vector3(0.24f, 0.16f, 0.24f), steel);            // a steel lockbox
        AnnexMesh.Ball(shelfN, new Vector3(0, 1.38f, 0.25f), 0.08f, bronzeM);                                    // a bronze sphere puzzle
        for (int i = 0; i < 5; i++) AnnexMesh.Box(shelfN, new Vector3(0, 1.86f, -0.4f + i * 0.2f), new Vector3(0.18f, 0.1f, 0.12f), i % 2 == 0 ? dark : steel);   // spare clothing, synthetic, in steel boxes
        // his reading terminal (no books: paper rots in his hands) on a steel desk against the partition
        var termAt = new Vector3(-0.4f, 0, WallZ - 0.5f);   // clear of the back-room door (x 1.05..2.55); at 0.7 it stood in the doorway
        Kit.Box(termAt + new Vector3(0, 0.74f, 0), new Vector3(1.4f, 0.04f, 0.7f), steel, 1f, true);
        foreach (int sx in new[] { -1, 1 }) Kit.Box(termAt + new Vector3(sx * 0.66f, 0.36f, 0), new Vector3(0.04f, 0.72f, 0.66f), steel, 1f, false);
        Kit.Prop("GFX\\map\\Props\\monitor.x", termAt + new Vector3(0, 0.76f, 0.12f), 180, 1f, false);
        Kit.Prop("GFX\\map\\Props\\keyboard.x", termAt + new Vector3(0, 0.765f, -0.15f), 180, 1f, false);
        SteelStool(termAt + new Vector3(0, 0, -0.65f), steel);
        // a steel bench along the right wall, and a steel-rimmed clock over the table
        var benchAt = new Vector3(hw - 0.3f, 0, 3.6f);
        Kit.Box(benchAt + new Vector3(0, 0.44f, 0), new Vector3(0.42f, 0.04f, 1.6f), steel, 1f, true);
        foreach (float dz in new[] { -0.7f, 0.7f }) Kit.Box(benchAt + new Vector3(0, 0.21f, dz), new Vector3(0.38f, 0.42f, 0.04f), steel, 1f, false);
        var clock = new Node3D { Position = new Vector3(-hw + 0.03f, 2.2f, 3.2f), RotationDegrees = new Vector3(0, 0, -90) };   // face (+y) into the room
        Root.AddChild(clock);
        AnnexMesh.Cyl(clock, Vector3.Zero, 0.17f, 0.04f, steel, null, 28);
        AnnexMesh.Cyl(clock, new Vector3(0, 0.023f, 0), 0.15f, 0.004f, AnnexMesh.Solid(new Color(0.93f, 0.93f, 0.9f), 0.6f), null, 28);
        AnnexMesh.Box(clock, new Vector3(0.04f, 0.028f, 0), new Vector3(0.09f, 0.004f, 0.01f), rubber);
        AnnexMesh.Box(clock, new Vector3(0, 0.031f, 0.05f), new Vector3(0.008f, 0.004f, 0.12f), rubber);
        // the guard desk inside the door (steel too), the tracker monitor on it, and a test plant left there - dead
        Kit.Box(DeskAt + new Vector3(0, 0.74f, 0), new Vector3(0.8f, 0.04f, 1.6f), steel, 1f, true);
        foreach (int sz in new[] { -1, 1 }) Kit.Box(DeskAt + new Vector3(0, 0.36f, sz * 0.76f), new Vector3(0.76f, 0.72f, 0.04f), steel, 1f, false);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", DeskAt + new Vector3(-0.7f, 0, 0), -90, 1f, false);
        Kit.Box(DeskAt + new Vector3(0.05f, 1.0f, 0), new Vector3(0.08f, 0.38f, 0.55f), AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f), 1f, false);
        _tracker = Kit.Readout(DeskAt + new Vector3(-0.0f, 1.0f, 0), -90, 0.5f, 0.32f, new Color(0.4f, 1f, 0.5f), 22);
        Doc("Document SCP-073", DocText, DeskAt + new Vector3(0, 0.77f, -0.5f));
        DeadPlant(DeskAt + new Vector3(0.1f, 0.76f, 0.6f));
        WallMount(Kit.Plate("SCP-073\nNON-ORGANIC FURNISHINGS ONLY\nNO WOOD - NO PAPER - NO PLANTS", new Vector3(-1.6f, 2.2f, WallZ - WallT / 2 - 0.004f), 180, 0.75f, AnnexPlates.Style.Caution), "073 rules");
        WallMount(Kit.Plate("DO NOT STRIKE OR HARM\nSUBJECT UNDER ANY\nCIRCUMSTANCES", new Vector3(2.2f, 1.7f, WallT + 0.004f), 0, 0.55f, AnnexPlates.Style.Danger), "073 harm");
        // ---- the back room: steel bed (synthetic mattress), steel locker and nightstand; the steel bathroom
        Partition(new Vector3(-hw, 0, WallZ), new Vector3(hw, 0, WallZ), H, wall,
            new AnnexKit.Hole(hw + 1.8f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(1.8f, 0, WallZ), 0, 0);
        Kit.Light(new Vector3(-1.2f, H - 0.15f, 7.6f), new Color(1f, 0.97f, 0.92f), 0.8f, 7);
        Model("bed", new Vector3(-hw + 1.0f, 0, 8.4f), 0, true);
        Model("locker", new Vector3(-hw + 0.3f, 0, 6.1f), 270, true);
        var nsAt = new Vector3(-hw + 2.0f, 0, Depth - 0.35f);
        Kit.Box(nsAt + new Vector3(0, 0.3f, 0), new Vector3(0.45f, 0.6f, 0.4f), steel, 1f, true);
        Kit.Box(nsAt + new Vector3(0, 0.45f, -0.202f), new Vector3(0.3f, 0.015f, 0.01f), dark, 1f, false);   // drawer pull
        Kit.Prop("GFX\\map\\Props\\lamp1.x", nsAt + new Vector3(0, 0.6f, 0), 0, 1f, false);
        SteelChair(new Vector3(-0.6f, 0, 6.2f), 200, steel);
        // the bathroom: steel toilet, steel sink with a steel mirror, a steel shower stall
        Partition(new Vector3(1.6f, 0, Depth - 2.4f), new Vector3(hw, 0, Depth - 2.4f), H, wall, new AnnexKit.Hole(0.4f, 1.0f, 0, 2.1f));
        Partition(new Vector3(1.6f, 0, Depth - 2.4f), new Vector3(1.6f, 0, Depth), H, wall);
        Bathroom(hw, steel, dark, brushed, rubber, glass);
        // Cain
        _cain = Human(NpcHuman.Kind.ClassD, TableAt + new Vector3(0.1f, 0, -0.75f), 0, "SCP-073");
        // per the article: a heavily tanned Middle-Eastern man in his early thirties, 185 cm, black hair, blue eyes, arms of
        // beryllium bronze, a Sumerian-looking symbol engraved on his forehead (tools/annex_assets/cain073.py)
        _cain.Reskin("scp073.jpg");
        _cain.Scale = Vector3.One * 1.06f;
        _cain.ScpTag = "073";
        _cain.Fearless = true;
        _cain.NoGroup = true;
        _cain.CustomTalk = Talk;
        _cain.DamageHook = Reflect;
        _cain.KeyLevel = 0;
        if (!Annex.PhotoMode && A.InGrid) _cain.MakeAutonomous(HumanRole.Scientist, W(TableAt), 3);
        else _cain.Compel(W(TableAt + new Vector3(0.1f, 0, -0.75f)), W(TableAt));
        ScpAttack.Attempted += num => { if (num == "073") ReflectOnPlayer(0.45f); };
        Able = null;
    }

    /// <summary>The steel bathroom in the back room's corner (x 1.73..hw, z 7.73..Depth inside its partitions; user
    /// 2026-12-16 "model it a little more"): a prison-style steel combination toilet with no paper (it rots in his hands),
    /// a sink under a polished steel mirror with a shelf, a glass-doored shower stall with a mixer, grab bar, soap tray and
    /// drain, white wall tiles to shoulder height, a floor drain, a ceiling vent and caged lamp, a towel on a hook.</summary>
    void Bathroom(float hw, Material steel, Material dark, Material brushed, Material rubber, Material glass)
    {
        const float X0 = 1.6f + WallT / 2, Z0 = WallZ + 2.4f + WallT / 2 - 0.0f;   // inner faces of the partitions
        float z0 = Depth - 2.4f + WallT / 2, x1 = hw, z1 = Depth, cx = (X0 + x1) / 2, cz = (z0 + z1) / 2;
        var n = new Node3D();
        Root.AddChild(n);
        var tile = AnnexKit.Mat("tilefloor.jpg", new Color(0.95f, 0.97f, 1f));
        var grout = AnnexMesh.Solid(new Color(0.16f, 0.17f, 0.18f), 0.8f);
        // white tiles to 1.1 m on the three walls round the fittings (a hair off each wall; the door wall left plain)
        const float TileH = 1.1f, TileT = 0.01f;
        Kit.Box(new Vector3(x1 - 0.006f - TileT / 2, TileH / 2, cz), new Vector3(TileT, TileH, z1 - z0 - 0.024f), tile, 1f, false);
        Kit.Box(new Vector3(cx, TileH / 2, z1 - 0.006f - TileT / 2), new Vector3(x1 - X0 - 0.024f, TileH, TileT), tile, 1f, false);
        Kit.Box(new Vector3(X0 + 0.006f + TileT / 2, TileH / 2, cz), new Vector3(TileT, TileH, z1 - z0 - 0.024f), tile, 1f, false);
        // a steel capping strip along the tile tops
        Kit.Box(new Vector3(x1 - 0.02f, TileH + 0.01f, cz), new Vector3(0.03f, 0.02f, z1 - z0 - 0.03f), brushed, 1f, false);
        Kit.Box(new Vector3(cx, TileH + 0.01f, z1 - 0.02f), new Vector3(x1 - X0 - 0.07f, 0.02f, 0.03f), brushed, 1f, false);
        Kit.Box(new Vector3(X0 + 0.02f, TileH + 0.01f, cz), new Vector3(0.03f, 0.02f, z1 - z0 - 0.03f), brushed, 1f, false);
        Kit.Light(new Vector3(cx, H - 0.25f, cz), new Color(1f, 0.98f, 0.95f), 0.6f, 4);
        // the ceiling: a caged bulkhead lamp and a vent grille
        var lamp = new Node3D { Position = new Vector3(cx, H, cz) };
        n.AddChild(lamp);
        AnnexMesh.Cyl(lamp, new Vector3(0, -0.02f, 0), 0.13f, 0.04f, steel, null, 20);
        AnnexMesh.Cyl(lamp, new Vector3(0, -0.075f, 0), 0.1f, 0.07f, AnnexMesh.Solid(new Color(1f, 0.97f, 0.88f), 0.4f, 0f, 1.4f), null, 20);
        for (int i = 0; i < 4; i++) AnnexMesh.Box(lamp, new Vector3(0, -0.08f, 0), new Vector3(0.23f, 0.075f, 0.008f), steel, new Vector3(0, i * 45, 0));
        var vent = new Node3D { Position = new Vector3(X0 + 0.45f, H - 0.006f, z1 - 0.45f) };
        n.AddChild(vent);
        AnnexMesh.Box(vent, Vector3.Zero, new Vector3(0.34f, 0.012f, 0.34f), dark);
        for (int i = 0; i < 7; i++) AnnexMesh.Box(vent, new Vector3(0, -0.009f, -0.135f + i * 0.045f), new Vector3(0.3f, 0.006f, 0.012f), steel);
        // the floor drain in the middle
        FloorDrain(n, new Vector3(cx - 0.25f, 0, cz), 0.07f, steel, dark);

        // ---- the toilet: a steel combination unit, back panel to the wall, no seat, no lid, no paper
        var wc = new Node3D { Position = new Vector3(2.4f, 0, z1) };
        n.AddChild(wc);
        AnnexMesh.Box(wc, new Vector3(0, 0.45f, -0.08f), new Vector3(0.52f, 0.9f, 0.16f), steel);                  // the chase panel
        AnnexMesh.Box(wc, new Vector3(0, 0.905f, -0.09f), new Vector3(0.54f, 0.02f, 0.18f), brushed);              // its cap
        AnnexMesh.Cyl(wc, new Vector3(0, 0.72f, -0.164f), 0.025f, 0.012f, brushed, new Vector3(90, 0, 0), 16);      // flush button
        AnnexMesh.Cyl(wc, new Vector3(0, 0.72f, -0.172f), 0.017f, 0.006f, dark, new Vector3(90, 0, 0), 16);
        var bowl = new Node3D { Position = new Vector3(0, 0, -0.42f), Scale = new Vector3(1, 1, 1.3f) };
        wc.AddChild(bowl);
        AnnexMesh.Cyl(bowl, new Vector3(0, 0.17f, 0), 0.13f, 0.34f, steel, null, 24, 0.17f);                        // pedestal flaring to the bowl
        AnnexMesh.Torus(bowl, new Vector3(0, 0.37f, 0), 0.165f, 0.026f, brushed);                                   // the rolled rim
        AnnexMesh.Cyl(bowl, new Vector3(0, 0.355f, 0), 0.15f, 0.012f, AnnexMesh.Solid(new Color(0.2f, 0.24f, 0.26f), 0.05f, 0.3f), null, 24);   // water
        AnnexMesh.Box(wc, new Vector3(0, 0.3f, -0.22f), new Vector3(0.22f, 0.24f, 0.14f), steel);                    // the neck to the panel
        Kit.Collider(new Vector3(2.4f, 0.45f, z1 - 0.3f), new Vector3(0.5f, 0.9f, 0.6f));
        // the holder beside it: empty - paper would crumble in his hands
        var holder = new Node3D { Position = new Vector3(2.4f + 0.42f, 0.62f, z1 - 0.012f - TileT) };
        n.AddChild(holder);
        AnnexMesh.Box(holder, new Vector3(0, 0, -0.005f), new Vector3(0.14f, 0.06f, 0.01f), brushed);
        AnnexMesh.Cyl(holder, new Vector3(0, 0, -0.055f), 0.01f, 0.1f, brushed, new Vector3(90, 0, 0), 10);

        // ---- the sink: the stock basin under a polished steel mirror, a steel shelf with his things
        Model("sink", new Vector3(hw - 0.35f, 0, z0 + 0.37f), 270, true);
        float wallX = x1 - TileT - 0.012f;
        Kit.Box(new Vector3(x1 - 0.006f, 1.5f, z0 + 0.37f), new Vector3(0.012f, 0.55f, 0.42f), AnnexMesh.Solid(new Color(0.82f, 0.84f, 0.87f), 0.06f, 1f), 1f, false);   // mirror
        Kit.Box(new Vector3(x1 - 0.004f - 0.012f - 0.004f, 1.5f, z0 + 0.37f), new Vector3(0.006f, 0.59f, 0.46f), brushed, 1f, false);   // its frame, behind
        var shelf = new Node3D { Position = new Vector3(wallX - 0.06f, 1.16f, z0 + 0.37f) };
        n.AddChild(shelf);
        AnnexMesh.Box(shelf, Vector3.Zero, new Vector3(0.12f, 0.012f, 0.4f), brushed);
        AnnexMesh.Cyl(shelf, new Vector3(0, 0.05f, -0.12f), 0.03f, 0.09f, steel, null, 14);                          // steel cup
        AnnexMesh.Cyl(shelf, new Vector3(0.008f, 0.1f, -0.124f), 0.005f, 0.16f, AnnexMesh.Solid(new Color(0.2f, 0.45f, 0.75f), 0.4f), new Vector3(0, 0, 10), 8);   // plastic toothbrush
        AnnexMesh.Box(shelf, new Vector3(0, 0.035f, 0.05f), new Vector3(0.05f, 0.06f, 0.035f), AnnexMesh.Solid(new Color(0.85f, 0.86f, 0.88f), 0.5f));   // a plastic tube of paste, stood up
        AnnexMesh.Box(shelf, new Vector3(0, 0.03f, 0.14f), new Vector3(0.06f, 0.05f, 0.05f), rubber);                // a plastic razor case
        // a wall soap dispenser beside the mirror and a pedal bin under it
        var disp = new Node3D { Position = new Vector3(wallX - 0.04f, 1.2f, z0 + 0.72f) };
        n.AddChild(disp);
        AnnexMesh.Box(disp, Vector3.Zero, new Vector3(0.07f, 0.18f, 0.1f), brushed);
        AnnexMesh.Box(disp, new Vector3(-0.04f, -0.07f, 0), new Vector3(0.012f, 0.03f, 0.05f), dark);
        var bin = new Node3D { Position = new Vector3(x1 - 0.22f, 0, z0 + 0.85f) };
        n.AddChild(bin);
        AnnexMesh.Cyl(bin, new Vector3(0, 0.17f, 0), 0.12f, 0.34f, brushed, null, 20);
        AnnexMesh.Cyl(bin, new Vector3(0, 0.35f, 0), 0.125f, 0.02f, steel, null, 20);
        AnnexMesh.Box(bin, new Vector3(-0.13f, 0.02f, 0), new Vector3(0.06f, 0.015f, 0.08f), dark);                    // the pedal
        Kit.Collider(bin.Position + new Vector3(0, 0.18f, 0), new Vector3(0.26f, 0.36f, 0.26f));

        // ---- the shower stall in the back corner
        var showerAt = new Vector3(hw - 0.5f, 0, Depth - 0.5f);
        Kit.Box(showerAt + new Vector3(0.005f, 0.04f, 0.005f), new Vector3(0.88f, 0.08f, 0.88f), steel, 1f, true);   // the tray
        Kit.Box(showerAt + new Vector3(0.005f, 0.083f, 0.005f), new Vector3(0.8f, 0.006f, 0.8f), brushed, 1f, false);   // its dished floor
        FloorDrain(n, showerAt + new Vector3(0.1f, 0.086f, 0.1f), 0.045f, steel, dark);
        // glass: a fixed side screen and a hinged door standing half open, steel channel on their edges
        Kit.Box(showerAt + new Vector3(-0.45f, 1.05f, 0.04f), new Vector3(0.012f, 1.9f, 0.8f), glass, 1f, false);
        Kit.Box(showerAt + new Vector3(-0.45f, 1.05f, -0.37f), new Vector3(0.03f, 1.9f, 0.03f), brushed, 1f, false);
        Kit.Box(showerAt + new Vector3(-0.45f, 2.01f, 0.04f), new Vector3(0.03f, 0.03f, 0.82f), brushed, 1f, false);
        Kit.Collider(showerAt + new Vector3(-0.45f, 1.05f, 0.04f), new Vector3(0.04f, 1.9f, 0.8f));
        var door = new Node3D { Position = showerAt + new Vector3(-0.44f, 0.1f, -0.42f), RotationDegrees = new Vector3(0, -55, 0) };
        n.AddChild(door);
        AnnexMesh.Box(door, new Vector3(0.42f, 0.95f, 0), new Vector3(0.82f, 1.86f, 0.012f), glass);
        AnnexMesh.Box(door, new Vector3(0.82f, 0.95f, 0), new Vector3(0.025f, 1.86f, 0.03f), brushed);
        AnnexMesh.Box(door, new Vector3(0.7f, 1.0f, 0.035f), new Vector3(0.02f, 0.3f, 0.02f), steel);                  // its pull
        foreach (float y in new[] { 0.25f, 1.65f }) AnnexMesh.Box(door, new Vector3(0, y, 0), new Vector3(0.04f, 0.08f, 0.04f), steel);   // hinges
        // the plumbing on the back wall: riser, rose, the mixer plate and lever, a grab bar, the soap tray
        float backZ = z1 - TileT - 0.012f;
        Kit.Cylinder(new Vector3(showerAt.X + 0.15f, 1.55f, backZ - 0.03f), 0.012f, 0.9f, steel, false);
        var rose = new Node3D { Position = new Vector3(showerAt.X + 0.15f, 2.0f, backZ - 0.03f) };
        n.AddChild(rose);
        AnnexMesh.Cyl(rose, new Vector3(0, 0, -0.1f), 0.01f, 0.2f, steel, new Vector3(90, 0, 0), 10);
        AnnexMesh.Cyl(rose, new Vector3(0, -0.04f, -0.2f), 0.085f, 0.03f, steel, null, 24);
        AnnexMesh.Cyl(rose, new Vector3(0, -0.056f, -0.2f), 0.075f, 0.004f, dark, null, 24);
        var mixer = new Node3D { Position = new Vector3(showerAt.X + 0.15f, 1.1f, backZ) };
        n.AddChild(mixer);
        AnnexMesh.Cyl(mixer, new Vector3(0, 0, -0.005f), 0.07f, 0.01f, brushed, new Vector3(90, 0, 0), 24);
        AnnexMesh.Cyl(mixer, new Vector3(0, 0, -0.03f), 0.025f, 0.04f, steel, new Vector3(90, 0, 0), 16);
        AnnexMesh.Box(mixer, new Vector3(0.05f, 0, -0.045f), new Vector3(0.1f, 0.018f, 0.018f), steel);                // the lever
        var bar = new Node3D { Position = new Vector3(showerAt.X - 0.18f, 1.25f, backZ) };
        n.AddChild(bar);
        foreach (float dx in new[] { -0.15f, 0.15f }) AnnexMesh.Cyl(bar, new Vector3(dx, 0, -0.035f), 0.013f, 0.07f, steel, new Vector3(90, 0, 0), 10);
        AnnexMesh.Cyl(bar, new Vector3(0, 0, -0.07f), 0.016f, 0.34f, brushed, new Vector3(0, 0, 90), 12);
        var tray = new Node3D { Position = new Vector3(x1 - TileT - 0.012f, 1.0f, showerAt.Z - 0.1f) };
        n.AddChild(tray);
        AnnexMesh.Box(tray, new Vector3(-0.06f, 0, 0), new Vector3(0.12f, 0.01f, 0.18f), brushed);
        AnnexMesh.Box(tray, new Vector3(-0.115f, 0.02f, 0), new Vector3(0.01f, 0.03f, 0.18f), brushed);
        AnnexMesh.Ball(tray, new Vector3(-0.06f, 0.025f, 0), 0.04f, AnnexMesh.Solid(new Color(0.9f, 0.86f, 0.74f), 0.4f), new Vector3(0.8f, 0.45f, 1.2f));   // tallow soap (rendered fat, not plant oil)
        // a grey synthetic towel on a steel hook on the partition by the door
        var hook = new Node3D { Position = new Vector3(X0 + 0.012f + TileT, 1.55f, z0 + 0.5f) };
        n.AddChild(hook);
        AnnexMesh.Cyl(hook, new Vector3(0.03f, 0, 0), 0.008f, 0.06f, steel, new Vector3(0, 0, 90), 10);
        var towel = AnnexMesh.Solid(new Color(0.38f, 0.42f, 0.47f), 0.95f);
        AnnexMesh.Box(hook, new Vector3(0.055f, -0.3f, 0), new Vector3(0.025f, 0.6f, 0.3f), towel);
        AnnexMesh.Box(hook, new Vector3(0.04f, 0.0f, 0), new Vector3(0.05f, 0.03f, 0.3f), towel);
        _ = Z0; _ = grout;
    }

    void FloorDrain(Node3D n, Vector3 at, float r, Material steel, Material dark)
    {
        var d = new Node3D { Position = at };
        n.AddChild(d);
        AnnexMesh.Cyl(d, new Vector3(0, 0.002f, 0), r, 0.004f, steel, null, 20);
        AnnexMesh.Cyl(d, new Vector3(0, 0.0045f, 0), r * 0.8f, 0.001f, dark, null, 20);
        for (int i = -2; i <= 2; i++) AnnexMesh.Box(d, new Vector3(i * r * 0.3f, 0.0055f, 0), new Vector3(r * 0.08f, 0.001f, Mathf.Sqrt(1 - (i * 0.3f / 0.8f) * (i * 0.3f / 0.8f)) * r * 1.55f), steel);
    }

    void SteelStool(Vector3 at, Material m)
    {
        var n = new Node3D { Position = at };
        Root.AddChild(n);
        AnnexMesh.Cyl(n, new Vector3(0, 0.48f, 0), 0.18f, 0.03f, m, null, 20);
        AnnexMesh.Cyl(n, new Vector3(0, 0.24f, 0), 0.025f, 0.46f, m, null, 10);
        AnnexMesh.Cyl(n, new Vector3(0, 0.015f, 0), 0.2f, 0.03f, m, null, 20);
    }

    /// <summary>A potted test plant (plastic pot) on the guard desk: within his 20 m, dead and brown, the soil grey.</summary>
    void DeadPlant(Vector3 at)
    {
        var n = new Node3D { Position = at };
        Root.AddChild(n);
        var pot = AnnexMesh.Solid(new Color(0.2f, 0.22f, 0.24f), 0.7f);
        var soil = AnnexMesh.Solid(new Color(0.36f, 0.34f, 0.32f), 1f);
        var dead = AnnexMesh.Solid(new Color(0.34f, 0.25f, 0.14f), 0.95f);
        AnnexMesh.Cyl(n, new Vector3(0, 0.08f, 0), 0.08f, 0.16f, pot, null, 16);
        AnnexMesh.Cyl(n, new Vector3(0, 0.145f, 0), 0.072f, 0.01f, soil, null, 16);   // sunk a little below the rim
        var rng = new System.Random(73);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.3f;
            var tip = new Vector3(Mathf.Cos(a) * 0.12f, 0.24f + (float)rng.NextDouble() * 0.08f, Mathf.Sin(a) * 0.12f);
            AnnexMesh.Tube(n, new[] { new Vector3(0, 0.16f, 0), new Vector3(tip.X * 0.4f, 0.3f, tip.Z * 0.4f), tip, tip + new Vector3(tip.X * 0.6f, -0.12f, tip.Z * 0.6f) }, t => 0.006f * (1 - t * 0.6f), dead, 10, 5);
        }
        for (int i = 0; i < 4; i++) AnnexMesh.Ball(n, new Vector3(-0.1f + i * 0.07f, -0.0f + 0.003f, 0.12f), 0.025f, dead, new Vector3(1f, 0.15f, 0.6f));   // fallen leaves
    }

    void SteelChair(Vector3 at, float yaw, Material m)
    {
        var n = new Node3D { Position = at, RotationDegrees = new Vector3(0, yaw, 0) };
        Root.AddChild(n);
        AnnexMesh.Box(n, new Vector3(0, 0.45f, 0), new Vector3(0.42f, 0.03f, 0.42f), m);
        AnnexMesh.Box(n, new Vector3(0, 0.75f, 0.19f), new Vector3(0.42f, 0.55f, 0.03f), m);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            AnnexMesh.Box(n, new Vector3(sx * 0.19f, 0.22f, sz * 0.19f), new Vector3(0.025f, 0.45f, 0.025f), m);
    }

    // ---------------------------------------------------------------- reflection

    bool Reflect(float dmg, NpcHuman? from, bool byPlayer)
    {
        if (byPlayer) { ReflectOnPlayer(Mathf.Clamp(dmg * 0.04f, 0.2f, 1.2f)); return true; }
        if (from != null && GodotObject.IsInstanceValid(from) && !from.IsDead)
        {
            from.Hurt(dmg);
            SayNear(from.GlobalPosition, $"{from.DisplayName} staggers, clutching at a wound that opened on their own body.", 4, 8);
        }
        return true;
    }

    void ReflectOnPlayer(float inj)
    {
        Player.Injuries += inj;
        Player.Bloodloss += inj * 12;
        Player.CameraShake = 2;
        Say("Pain blooms in your own body, exactly where you hit him. Cain doesn't even flinch. \"I'm sorry,\" he says. \"It always goes back.\"", 5);
    }

    // ---------------------------------------------------------------- talking

    // talking (user 2026-12-16: he kept saying the same things): every pool of lines is a shuffled bag, so nothing comes
    // round again until the rest have been said; the greeting, the small talk and each SCP's facts all draw from bags
    readonly Dictionary<string, List<int>> _bags = new();
    readonly Dictionary<string, int> _bagLast = new();
    int Draw(string key, int count)
    {
        if (count <= 1) return 0;
        if (!_bags.TryGetValue(key, out var bag) || bag.Count == 0)
        {
            int last = _bagLast.GetValueOrDefault(key, -1);
            bag = Enumerable.Range(0, count).OrderBy(_ => Rng.Next()).ToList();
            if (bag[0] == last) { bag.RemoveAt(0); bag.Add(last); }   // never the same line twice running across a refill
            _bags[key] = bag;
        }
        int i = bag[0];
        bag.RemoveAt(0);
        _bagLast[key] = i;
        return i;
    }
    string Pick(string key, string[] pool) => pool[Draw(key, pool.Length)];

    static readonly string[] Greets =
    {
        "I remember everything I've ever read. Ask.",
        "You're not supposed to be in here. Neither is anyone, today. Sit, if you like - the chair won't rot.",
        "The alarms have been going for a while. I counted the cycles. Ask what you came to ask.",
        "Don't touch the plant on the desk. It's dead because of me, not you.",
        "You look like someone who's seen things they weren't cleared for. So have I. Ask.",
        "They put me on the terminal so I'd stop asking for books. It worked. I've read every file it would open.",
        "I won't follow you. But I'll tell you what I know.",
        "Another one walking out of the dark. Go on.",
        "My arms are bronze, if you're wondering. They weren't always.",
        "It's quieter in here than out there. Not for long, I think.",
    };
    static readonly (string q, string[] a)[] Small =
    {
        ("\"Who are you?\"", new[] {
            "Cain. The first one, if you believe the old stories. I've stopped arguing with them.",
            "SCP-073, on paper. A man who can't plant a garden, everywhere else.",
            "Someone who remembers too much and can't be hurt. It's a worse combination than it sounds.",
            "A research assistant, they say. I prefer 'resource'. It's more honest." }),
        ("\"What happened out there?\"", new[] {
            "Containment failed in more than one cell at once. That's never an accident.",
            "Someone opened doors that should have stayed shut. The rest followed.",
            "The guards stopped answering the radio twenty minutes ago. Draw your own conclusions.",
            "What always happens. Something gets out, and everything that was waiting for it gets out too." }),
        ("\"Why is everything metal?\"", new[] {
            "Anything that grew out of the ground dies near me. Wood, cotton, paper. Even the food, unless it's meat.",
            "Paper crumbles in my hands. That's why there's a terminal and no books.",
            "The soil won't give me anything. It hasn't since the beginning. So: steel.",
            "Twenty metres. Inside that, every plant withers. They measured it with a lot of plants." }),
        ("\"What do you do all day?\"", new[] {
            "Read. Remember. Answer their questions when they think to ask.",
            "I sit at the terminal. I eat what they bring. I wait to be useful.",
            "They test me. They hit me sometimes, by accident. It always goes back to them.",
            "I count. Tiles, bolts, seconds. It passes the time better than you'd think." }),
        ("\"Any advice?\"", new[] {
            "Keep moving, keep your eyes open, and don't trust anything that asks you to stop.",
            "Doors are your friends until they aren't. Know which ones lock behind you.",
            "Save your batteries. The dark is worse further in.",
            "Don't fight what you can walk away from.",
            "If something's crying in a corner, don't look at it. Just don't.",
            "Pick up every keycard you see. You'll need the higher ones before the end." }),
    };
    static readonly string[] ComeWith =
    {
        "No. You're a test subject, and I'm a resource. They'd shoot us both. Go - I'll be where I'm needed.",
        "I'd only slow you down. And anything that hurts me hurts you. Go on.",
        "I have somewhere to be. I always do. Not with you.",
        "If they see us together they'll assume the worst. They usually do. Go.",
    };

    void Talk()
    {
        if (_cain == null || _cain.IsDead) return;
        var known = Seen.Where(s => s != "073").OrderBy(s => s).ToList();
        var opts = new List<string>();
        var acts = new List<System.Action>();
        foreach (var k in known.OrderBy(_ => Rng.Next()).Take(6).OrderBy(x => x)) { var kk = k; opts.Add($"\"What do you know about SCP-{kk}?\""); acts.Add(() => Say($"Cain: \"{Hint(kk)}\"", 10)); }
        // two small-talk questions, different ones each time you talk to him
        foreach (int si in Enumerable.Range(0, Small.Length).OrderBy(_ => Rng.Next()).Take(2))
        {
            var (q, ans) = Small[si];
            int key = si;
            opts.Add(q); acts.Add(() => Say($"Cain: \"{Pick("small" + key, ans)}\"", 7));
        }
        opts.Add("\"Come with me.\""); acts.Add(() => Say($"Cain: \"{Pick("come", ComeWith)}\"", 6));
        opts.Add("\"Never mind.\""); acts.Add(() => { });
        string greet = known.Count == 0 && Rng.Next(2) == 0 ? "I remember everything I've ever read. Find something, and ask me about it." : Pick("greet", Greets);
        // now and then he offers something on his own, about one you've come across
        if (known.Count > 0 && Rng.Next(3) == 0) { var k = known[Rng.Next(known.Count)]; greet = $"You've been near SCP-{k}. {Hint(k)}\n\nAsk me anything else."; }
        A.Ui.ShowDialog("SCP-073", greet, opts.ToArray(), i => { if (i >= 0 && i < acts.Count) acts[i](); });
    }

    // what he remembers of the CB SCPs: several facts each, one picked at random every time you ask
    static readonly Dictionary<string, string[]> CbHints = new()
    {
        ["173"] = new[] { "Keep it in sight. It only moves when nobody is looking at it.", "If there are two of you, don't blink at the same time. Take turns.", "It's concrete and rebar, painted with spray paint and blood. The red-brown on the floor of its cell is excrement - it was never cleaned, only scraped.", "It snaps necks or strangles. Either way, it's over before you've finished blinking.", "Doors don't stop it for long. It's patient, and it's fast." },
        ["106"] = new[] { "It walks through walls and takes people down into its own corridors.", "The femur breaker in its chamber calls it back. Someone has to scream for it to work.", "Anything it touches corrodes - steel, flesh, concrete. You'll see the black stains before you see it.", "Its pocket dimension has exits, if you keep moving and don't trust your eyes.", "It likes to chase. It likes the young ones best. It's in no hurry at all." },
        ["096"] = new[] { "Never look at its face. Not on a monitor, not in a photograph.", "If you've seen its face, run, and don't stop. Nothing has ever outrun it for long.", "It sits in the corner and cries. Leave it there.", "It isn't angry with you. It's in pain. It doesn't matter." },
        ["049"] = new[] { "It calls sickness 'the Pestilence' and thinks it's curing it.", "One touch from it and your heart stops. It then sets to work on you with its kit.", "What it 'cures' gets up again. SCP-049-2. They walk slowly - don't let them corner you.", "It's polite. It will greet you. It will still kill you." },
        ["939"] = new[] { "They hunt by sound and they borrow voices. Walk. Crouch past them.", "Don't answer anyone you can't see down there.", "Their breath carries a mist - stay in it long enough and you'll stop remembering things.", "They're blind. Absolutely blind." },
        ["966"] = new[] { "You can't see them without night vision goggles.", "They keep you awake until you can't run, then they cut.", "Sleep deprivation is how they take you. Rest when you're sure they aren't near." },
        ["008"] = new[] { "In the blood, it's a death sentence. Only SCP-500 undoes it.", "It turns the dead into hunters - they'll smell you through the vents.", "There's a nuclear warhead fitted to its containment for a reason." },
        ["035"] = new[] { "The mask wants a face. Whatever it promises, don't put it on.", "It talks. It's very persuasive. It lies.", "Everything near it rots - the furniture, the walls, the people.", "It can't move without a host. Don't give it one." },
        ["012"] = new[] { "The score. Don't look at the music.", "Anyone who looks at it picks up a pen and tries to finish it - in their own blood.", "It was found in an excavation in Italy. Nobody has ever finished it." },
        ["372"] = new[] { "Something always at the edge of your eye. Harmless, as far as anyone has proved.", "Look straight at it and it's gone. It's been doing that for years." },
        ["066"] = new[] { "It asks about Eric. Answer gently.", "It's very loud when it's upset - loud enough to hurt.", "It plays Beethoven, of all things. Its Ninth Symphony." },
        ["079"] = new[] { "It runs the doors. Be polite to it.", "It remembers everyone who wasn't polite. For a while.", "It's an old Exidy Sorcerer. It wants out, and it wants to know where 682 is.", "There's a battery array that keeps it alive. A plug. I'm only telling you." },
        ["914"] = new[] { "Rough, Coarse, 1:1, Fine, Very Fine. A keycard on Fine is worth trying.", "Don't put yourself in it. People have. They didn't come out better.", "It's a clockwork machine - many tonnes of gears. Nobody knows who built it." },
        ["513"] = new[] { "Don't ring the bell.", "Whatever comes when it rings follows you for the rest of your life. It just watches. For now." },
        ["860"] = new[] { "The key opens a forest. Keep to the path.", "Don't stay after dark in there. Something lives in those woods." },
        ["1499"] = new[] { "The gas mask takes you to them.", "They're peaceful until they realise you're not one of them." },
        ["895"] = new[] { "Don't watch the camera feeds of the coffin room.", "Whatever's in the footage isn't on the tape. It's in your head." },
    };

    static readonly string[] Leads = { "", "Listen: ", "I read it once, word for word. ", "From the file: ", "Remember this: ", "This is what they wrote: " };

    string Hint(string num)
    {
        string lead = Leads[Rng.Next(Leads.Length)];
        if (CbHints.TryGetValue(num, out var hs)) return lead + Pick("hint" + num, hs);
        // an annex SCP: a random passage from its file - procedures or description - from memory
        if (AnnexItems.DocText.TryGetValue($"Document SCP-{num}", out var doc))
        {
            var sentences = new List<string>();
            foreach (var key in new[] { "Special Containment Procedures:", "Description:" })
            {
                int a = doc.IndexOf(key, System.StringComparison.Ordinal);
                if (a < 0) continue;
                var p = doc[(a + key.Length)..];
                int end = p.IndexOf("Description:", System.StringComparison.Ordinal);
                if (key != "Description:" && end > 0) p = p[..end];
                foreach (var para in p.Split("\n\n"))
                    foreach (var sn in para.Replace("\n", " ").Split(". "))
                        if (sn.Trim().Length > 12) sentences.Add(sn.Trim().TrimEnd('.') + ".");
            }
            if (sentences.Count > 0)
            {
                int i = Draw("doc" + num, sentences.Count);
                var pick = sentences[i] + (i + 1 < sentences.Count && Rng.Next(2) == 0 ? " " + sentences[i + 1] : "");
                return $"SCP-{num}. {lead}\"{pick}\"";
            }
        }
        return $"SCP-{num}... I read the file once. Mostly black bars. Keep your distance from it, that's all I can tell you.";
    }

    // ---------------------------------------------------------------- walking the facility

    void TickSeen(float ft)
    {
        foreach (var m in A.Modules) if (m.PlayerInside) Seen.Add(m.Number);
        if ((_seenScan -= ft) > 0) return;
        _seenScan = 70;
        var root = NpcHuman.All.FirstOrDefault(GodotObject.IsInstanceValid)?.GetParent();
        if (root == null) return;
        var p = Player.GlobalPosition;
        foreach (var c in ScpcbD.World.Npcs.ScpNodes.Under(root))
        {
            if (c is not Node3D n || !n.Visible || n.GlobalPosition.DistanceTo(p) > 12) continue;
            string? num = c switch { Npc173 => "173", Npc106 => "106", Npc096 => "096", Npc049 => "049", Npc939 => "939", Npc966 => "966", Npc860 => "860", Npc1499 => "1499", Npc372 => "372", Npc066 => "066", _ => null };
            if (num != null) Seen.Add(num);
        }
        if (Facility.RoomAt(p)?.Template.Name is { } rn)
        {
            string? num = rn switch { "room012" => "012", "room079" => "079", "914" => "914", "008" => "008", "room035" => "035", "room513" => "513", "room860" => "860", "coffin" => "895", "room049" => "049", "room106" => "106", _ => null };
            if (num != null) Seen.Add(num);
        }
    }

    bool _facing;
    void TickRoam(float ft)
    {
        if (_cain == null || !GodotObject.IsInstanceValid(_cain) || _cain.IsDead || !_cain.Autonomous) return;
        var me = _cain.GlobalPosition;
        // SCP-076 has caught up with him: he stops running, turns round and lets him (user 2026-12-22)
        bool caught = Able is { } ab && GodotObject.IsInstanceValid(ab) && ab.GlobalPosition.DistanceTo(me) < (_facing ? 6f : 4f);
        if (caught) { if (!_facing || Engine.GetPhysicsFrames() % 10 == 0) _cain.Compel(_facing ? _cain.CompelAt ?? me : me, Able!.GlobalPosition); _facing = true; return; }
        if (_facing) { _facing = false; _cain.Release(); _destWhat = ""; }
        // away from SCP-076
        if (Able is { } able && GodotObject.IsInstanceValid(able) && ScpcbD.World.VisualStreamer.VisibleInTree(able) && able.GlobalPosition.DistanceTo(me) < 22)
        {
            var away = me + (me - able.GlobalPosition).Normalized() * 18;
            if (_destWhat != "away") { _dest = away; _destWhat = "away"; _cain.TestGo(away); }
        }
        if ((_think -= ft) > 0) return;
        _think = 70 * Rnd(25, 45);
        // 1) a loose, hostile SCP to put the guards on to; 2) a scientist on their own; 3) somewhere else
        Vector3? goal = null; string what = "";
        var threat = NpcHuman.AnnexThreats.Where(t => t.IsActive && t.Hostile && t.Node.GlobalPosition.DistanceTo(me) < 70)
            .OrderBy(t => t.Node.GlobalPosition.DistanceTo(me)).FirstOrDefault();
        if (threat != null) { var tp = threat.Node.GlobalPosition; goal = tp + (me - tp).Normalized() * 8; what = $"SCP-{threat.Label}"; }
        if (goal == null)
        {
            var sci = NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && h != _cain && !h.IsDead && h.Role == HumanRole.Scientist && h.Group == null && h.ScpTag == "" && h.GlobalPosition.DistanceTo(me) is > 6 and < 60)
                .OrderBy(h => h.GlobalPosition.DistanceTo(me)).FirstOrDefault();
            if (sci != null) { goal = sci.GlobalPosition; what = sci.DisplayName; }
        }
        if (goal == null)
        {
            var rooms = Population.ReachableRooms(_cain).Where(kv => kv.Value.cost > 10 && kv.Value.cost < 70).Select(kv => kv.Value.at).ToList();
            if (rooms.Count > 0) { goal = rooms[Rng.Next(rooms.Count)]; what = "patrol"; }
        }
        if (goal is not { } g) return;
        if (Able is { } a2 && GodotObject.IsInstanceValid(a2) && a2.GlobalPosition.DistanceTo(g) < 25) return;
        _dest = g; _destWhat = what;
        _cain.TestGo(g);
        if (Log) GD.Print($"[073] heading for {what} {g:0}");
        // the guards about him fall in and go the same way
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Role != HumanRole.Guard || h.InParty || h.KnockedOut > 0) continue;
            if (h.GlobalPosition.DistanceTo(me) > 12) continue;
            if (!_escort.Contains(h)) { _escort.Add(h); if (_escort.Count == 1) SayNear(me, "Cain to the guards: \"With me. There's work.\"", 4, 10); }
        }
        _escort.RemoveAll(h => !GodotObject.IsInstanceValid(h) || h.IsDead || h.GlobalPosition.DistanceTo(me) > 25);
        if (_escort.Count > 4) _escort.RemoveRange(4, _escort.Count - 4);
        foreach (var e in _escort) e.TestGo(g + new Vector3(Rnd(-1.5f, 1.5f), 0, Rnd(-1.5f, 1.5f)));
    }

    void TickTracker()
    {
        if (_cain == null || !GodotObject.IsInstanceValid(_cain)) { _tracker.Text = "TRACKER 073\nNO SIGNAL"; return; }
        var room = Facility.RoomAt(_cain.GlobalPosition);
        string where = InsideLocal(L(_cain.GlobalPosition)) ? "IN CELL" : room != null ? room.Template.Name.ToUpperInvariant() : "ANNEX WING";
        _tracker.Text = $"TRACKER 073\n{where}\n{(_cain.IsDead ? "VITALS: --" : "VITALS: OK")}";
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickSeen(ft);
        TickRoam(ft);
        if (Engine.GetPhysicsFrames() % 35 == 0) TickTracker();
    }

    public override string Describe() => _cain == null ? "-" : $"cain {(InsideLocal(L(_cain.GlobalPosition)) ? "home" : L(_cain.GlobalPosition).ToString("0"))} dest {_destWhat} escort {_escort.Count} seen {string.Join(",", Seen)}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "talk": Seen.Add("173"); Seen.Add("075"); Seen.Add("072"); Player.Teleport(W(TableAt + new Vector3(0.1f, 1.4f, -1.9f)), Mathf.DegToRad(RootYawDeg + 180)); Talk(); break;
            case "hit": Player.Teleport(W(TableAt + new Vector3(0.1f, 1.4f, -1.6f)), Mathf.DegToRad(RootYawDeg + 180)); ScpAttack.Attempt("073"); break;
            case "npchit":
                var d = Human(NpcHuman.Kind.ClassD, TableAt + new Vector3(1.4f, 0, -1.4f), 0, "D-1211");
                d.Role = HumanRole.ClassD;
                _cain?.TakeHit(d, false, d.GlobalPosition);
                GD.Print($"[073] D-1211 health after hitting him: {d.Health:0}");
                break;
            case "face":
                if (_cain != null) { _cain.Release(); _cain.Compel(W(new Vector3(1.0f, 0, 2.4f)), W(new Vector3(1.0f, 1.5f, 1.0f))); }
                Player.Teleport(W(new Vector3(1.0f, 0, 1.0f)), Mathf.DegToRad(RootYawDeg + 180));
                break;
            case "bath": Player.Teleport(W(new Vector3(2.3f, 0, Depth - 2.15f)), Mathf.DegToRad(RootYawDeg + 205)); break;
            case "roam": if (_cain != null) { _cain.MakeAutonomous(HumanRole.Scientist, W(TableAt), 3); _think = 0; } break;
        }
        GD.Print($"[073] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-073

Object Class: Euclid

Special Containment Procedures: SCP-073 is permitted to move about the facility at will, wearing a tracking device; its position is shown on the monitor at the guard desk in its quarters. SCP-073's quarters are furnished in metal only; no wooden objects are permitted within them. SCP-073 is not to be given paper or books to hold. Any damage done to SCP-073 is not to be attempted again.

Description: SCP-073 is a male of Semitic appearance, approximately 30 years old, with prosthetic arms of an unknown metal and a symbol on its forehead. SCP-073 is polite, co-operative and has a perfect memory; it acts as a backup for the facility's records.

Plant matter dies in SCP-073's presence, and soil it walks on becomes barren. Any harm done to SCP-073 is reflected back onto the one who caused it, by any means.

SCP-073 is to be kept away from SCP-076 at all times. See document 076-73.";
}
