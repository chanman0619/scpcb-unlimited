using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-074 "Quantum Woodlouse" (Voct). Site 81 in the article; on site here as a transfer. Euclid, no level stated:
/// Heavy Containment, Level 3 (the Euclid default). A dark room under red safelights; a big chamber behind UV-filtered
/// glass, lined with scaffolds hung with sheets of cultured skin; an apple dispenser; "NO PHYSICS GRADUATES" on the door.
/// User-approved card 2026-12-14: physics knowledge is a hidden stat, and the ONLY way the player gets it is SCP-028
/// (no documents). Scientists count as physics-educated. A host anywhere near (the whole facility, ~400 m) grows an egg
/// lump: stamina first, then health, fatal in the end, faster under the Gate's sunlight. SCP-500 or the surgery station
/// here removes it. A scientist in the observation room is doubled over with one. Loose (some runs): slow, harmless to
/// touch, far too heavy to get past - it blocks corridors - and now and then it tunnels up to 3 m through a wall; anyone
/// near it who isn't a host takes light radiation. No recapture (user).
/// </summary>
public sealed partial class Scp074 : AnnexModule
{
    public override string Number => "074";
    public override string Title => "Quantum Woodlouse";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 12f;
    public override float Depth => 14f;
    public override int EntranceKey => 3;   // Euclid, no level stated: the Level 3 default

    const float H = 3.6f, GlassZ = 6.0f;
    const float LumpGrow = 70 * 60 * 12;            // ticks from lump to death, indoors
    static readonly Vector3 TableAt = new(-4.3f, 0, 3.4f), DispenserAt = new(5.2f, 1.2f, 9.5f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    /// <summary>The player knows physics (only SCP-028 gives it - user 2026-12-14).</summary>
    public static bool PhysicsKnown;
    /// <summary>The egg lump, 0 none .. 1 fatal.</summary>
    public static float Lump;
    float _hostT = -1;            // ticks until the lump starts, once the player is a host
    bool _loose;
    Node3D _louse = null!;
    readonly System.Collections.Generic.List<Node3D> _legs = new();
    readonly System.Collections.Generic.List<Node3D> _antennae = new();
    Node3D _body = null!;
    float _idle, _gaitAmp;
    StaticBody3D _block = null!;
    Vector3 _g;                   // where it is (global) when loose
    Vector3 _goal;
    float _goalT, _stuck, _crawl, _radT;
    Vector3 _lastG;
    AnnexWorld.Walker _walk = new() { Door = _ => true };
    float _inT;                   // contained: its idle wander inside the chamber
    Vector3 _inGoal = new(0, 0, 10);
    NpcHuman? _sick;
    static readonly Vector3 SickAt = new(-4.1f, 0, 1.9f);   // clear of the front and side walls (his head went through them, user 2026-12-16)
    float _iwuT = -1;                 // ticks until Dr. Iwu's eggs hatch
    Node3D? _bulge;
    readonly System.Collections.Generic.List<MeshInstance3D> _wrigglers = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.3f, 0, 8.3f), new Vector3(0.5f, 0.15f, 10.0f));   // inside the chamber, close
    public override float? PhotoFov => 40;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        PhysicsKnown = false; Lump = 0;
        // ---- the observation room: red safelights only
        foreach (float x in new[] { -3.5f, 3.5f })
            Kit.Light(new Vector3(x, H - 0.2f, 2.6f), new Color(1f, 0.22f, 0.12f), 0.9f, 8);
        WallMount(Kit.Plate("SCP-074\nNO PHYSICS GRADUATES\nBEYOND THIS POINT", new Vector3(-1.6f, 1.9f, WallT + 0.004f), 0, 0.7f, AnnexPlates.Style.Danger), "074 physics");
        WallMount(Kit.Plate("SAFELIGHT ONLY\nUV-FILTERED GLASS", new Vector3(-3.0f, 2.6f, GlassZ - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Caution), "074 safelight");
        Model("desk", new Vector3(hw - 0.7f, 0, 2.4f), 90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 2.4f), -90, 1f, false);
        Doc("Document SCP-074", DocText, new Vector3(hw - 0.7f, 0.79f, 2.0f));
        Doc("Archive 074-317E", Archive, new Vector3(hw - 0.7f, 0.79f, 2.8f));
        // the surgery station: an operating table, a lamp arm, a tray
        var steel = AnnexMesh.Solid(new Color(0.62f, 0.64f, 0.66f), 0.4f, 0.6f);
        Kit.Box(TableAt + new Vector3(0, 0.85f, 0), new Vector3(0.7f, 0.08f, 1.9f), steel, 1f, true);
        Kit.Box(TableAt + new Vector3(0, 0.42f, 0), new Vector3(0.18f, 0.84f, 0.18f), steel, 1f, false);
        Kit.Box(TableAt + new Vector3(0, 0.9f, 0), new Vector3(0.64f, 0.03f, 1.84f), AnnexMesh.Solid(new Color(0.3f, 0.45f, 0.5f), 0.9f), 1f, false);
        Kit.Cylinder(TableAt + new Vector3(-0.55f, 1.2f, 0), 0.02f, 2.4f, steel, false);
        var lampHead = Kit.Cylinder(TableAt + new Vector3(-0.25f, 2.2f, 0), 0.22f, 0.12f, AnnexMesh.Solid(new Color(0.85f, 0.86f, 0.86f), 0.5f), false);
        Kit.Box(TableAt + new Vector3(0.6f, 0.95f, 0.6f), new Vector3(0.36f, 0.02f, 0.26f), steel, 1f, false);
        WallMount(Kit.Plate("SURGERY STATION\nEGG REMOVAL ONLY", new Vector3(-hw + 0.004f, 2.0f, TableAt.Z), 90, 0.5f, AnnexPlates.Style.White), "074 surgery");
        ClickBox(TableAt + new Vector3(0, 0.9f, 0), new Vector3(0.4f, 0.1f, 1.0f), 1.8f, Surgery);
        // the scientist with the eggs: curled up on his side on the floor by the wall, the bulge plain under his shirt;
        // they hatch in a few minutes (user 2026-12-15)
        if (!Annex.PhotoMode)
        {
            _sick = Human(NpcHuman.Kind.ClassD, SickAt, 0, "Dr. Iwu");
            _sick.Reskin("m_s_03.jpg");
            _sick.NoGroup = true;
            _sick.CustomTalk = () => Say(_iwuT < 70 * 60
                ? "Dr. Iwu only moans. Under his shirt the bulge heaves - you can see shapes pressing outward, a lot of small shapes."
                : "Dr. Iwu doesn't uncurl. \"Physics. I did my doctorate in physics. It knew where I was before I'd even come down here... It's under my ribs. I can feel them moving. Don't - don't touch it. Please. Just let it be over.\"", 9);
            CurlUp(_sick);
            _iwuT = 70 * 60 * Rnd(4f, 7f);
        }
        // ---- the UV-filtered glass and the chamber behind it
        Partition(new Vector3(-hw, 0, GlassZ), new Vector3(hw, 0, GlassZ), H, wall,
            new AnnexKit.Hole(0.6f, 8.6f, 0.9f, 2.2f, true),
            new AnnexKit.Hole(hw + 4.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(4.6f, 0, GlassZ), 0, 3).Vertical = true;   // up/down leaves: no wall beside it for sliding ones (doorcheck, user 2026-12-17)
        foreach (float x in new[] { -3f, 3f }) Kit.Light(new Vector3(x, H - 0.2f, 10.0f), new Color(0.92f, 0.88f, 1f), 1.3f, 9);   // filtered white
        // the scaffolds hung with cultured skin
        var pipe = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.55f), 0.45f, 0.6f);
        var skin = AnnexMesh.Solid(new Color(0.86f, 0.66f, 0.6f), 0.85f);
        foreach (float x in new[] { -4.4f, -1.6f, 1.6f })
        {
            float z = 12.9f;
            foreach (float dx in new[] { -0.9f, 0.9f }) Kit.Cylinder(new Vector3(x + dx, 1.45f, z), 0.025f, 2.9f, pipe, false);
            Kit.Box(new Vector3(x, 2.88f, z), new Vector3(1.85f, 0.05f, 0.05f), pipe, 1f, false);
            Kit.Box(new Vector3(x, 1.5f, z), new Vector3(1.85f, 0.04f, 0.04f), pipe, 1f, false);
            for (int i = 0; i < 3; i++)
                Kit.Box(new Vector3(x - 0.55f + i * 0.55f, 2.15f - (i % 2) * 0.12f, z - 0.04f), new Vector3(0.45f, 1.2f - (i % 2) * 0.2f, 0.01f), skin, 1f, false);
            Kit.Collider(new Vector3(x, 1.45f, z), new Vector3(1.9f, 2.9f, 0.2f));
        }
        // eggs laid into the skin sheets: pale clusters bulging from them
        var egg = AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.76f), 0.35f);
        var erng = new System.Random(740);
        foreach (float x in new[] { -4.4f, -1.6f, 1.6f })
            for (int c = 0; c < 3; c++)
            {
                var cAt = new Vector3(x - 0.55f + c * 0.55f + (float)erng.NextDouble() * 0.15f, 1.9f + (float)erng.NextDouble() * 0.5f, 12.85f);
                for (int e = 0; e < 9; e++)
                    AnnexMesh.Ball(Root, cAt + new Vector3((float)erng.NextDouble() * 0.12f - 0.06f, (float)erng.NextDouble() * 0.12f - 0.06f, -0.004f), 0.014f, egg);
            }
        // the walls: lead sheet over the concrete (it irradiates), riveted, with patched holes where it has gone through
        var lead = AnnexMesh.Solid(new Color(0.36f, 0.38f, 0.42f), 0.65f, 0.4f);
        var rivet = AnnexMesh.Solid(new Color(0.45f, 0.46f, 0.48f), 0.4f, 0.6f);
        var patch = AnnexMesh.Solid(new Color(0.58f, 0.57f, 0.54f), 0.95f);
        float cz = (GlassZ + Depth) / 2, cl = Depth - GlassZ - 0.3f;
        foreach (int sd in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(sd * (hw - 0.052f), H / 2 + 0.02f, cz), new Vector3(0.012f, H - 0.08f, cl), lead, 1f, false);
            for (int r = 0; r < 4; r++) for (int c = 0; c < 6; c++)
                AnnexMesh.Ball(Root, new Vector3(sd * (hw - 0.059f), 0.4f + r * 0.9f, GlassZ + 0.5f + c * (cl / 5.4f)), 0.012f, rivet);
        }
        foreach (var (pAt, sd) in new[] { (new Vector3(-hw + 0.075f, 0.56f, 8.2f), 1), (new Vector3(hw - 0.075f, 0.56f, 11.4f), -1) })
        {
            var p = AnnexMesh.Cyl(Root, pAt, 0.5f, 0.02f, patch, new Vector3(0, 0, 90), 18);        // a cement patch over a tunnel mouth
            AnnexMesh.Cyl(Root, pAt + new Vector3(sd * 0.012f, 0, 0), 0.36f, 0.01f, AnnexMesh.Solid(new Color(0.5f, 0.49f, 0.46f), 1f), new Vector3(0, 0, 90), 14);
        }
        // the floor: damp (woodlice dry out), misting nozzles on a ceiling pipe, a drain, gouges from its claws
        var wet = AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.21f), 0.05f, 0.3f);
        foreach (var (wAt, ws) in new[] { (new Vector3(-2.0f, 0.012f, 9.0f), new Vector3(2.4f, 0.002f, 1.8f)), (new Vector3(2.6f, 0.012f, 11.2f), new Vector3(1.8f, 0.002f, 1.4f)), (new Vector3(0.2f, 0.012f, 7.4f), new Vector3(1.2f, 0.002f, 0.8f)) })
        {
            var mi = AnnexMesh.Ball(Root, wAt, 0.5f, wet, ws);
            mi.Transparency = 0.72f;
        }
        Kit.Box(new Vector3(0, 0.006f, 10.0f), new Vector3(0.5f, 0.012f, 0.5f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.21f), 0.4f, 0.8f), 1f, false);   // the drain
        for (int i = 0; i < 5; i++) Kit.Box(new Vector3(-0.2f + i * 0.1f, 0.013f, 10.0f), new Vector3(0.03f, 0.004f, 0.46f), rivet, 1f, false);
        Kit.Box(new Vector3(0, H - 0.3f, 9.6f), new Vector3(Width - 0.4f, 0.06f, 0.06f), pipe, 1f, false);
        for (int i = 0; i < 6; i++) AnnexMesh.Cyl(Root, new Vector3(-4.5f + i * 1.8f, H - 0.37f, 9.6f), 0.02f, 0.08f, pipe, null, 8);
        var gouge = AnnexMesh.Solid(new Color(0.22f, 0.22f, 0.22f), 1f);
        for (int i = 0; i < 7; i++) Kit.Box(new Vector3(-3.2f + i * 0.08f, 0.003f, 10.6f + i * 0.04f), new Vector3(0.012f, 0.002f, 0.9f), gouge, 1f, false, null, 25);
        // the trolley of fresh skin sheets for the weekly change, under clear plastic
        var trolley = new Vector3(3.2f, 0, 7.0f);
        Kit.Box(trolley + new Vector3(0, 0.8f, 0), new Vector3(0.9f, 0.03f, 0.55f), pipe, 1f, true);
        Kit.Box(trolley + new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.03f, 0.55f), pipe, 1f, false);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(trolley + new Vector3(sx * 0.42f, 0.42f, sz * 0.25f), new Vector3(0.025f, 0.84f, 0.025f), pipe, 1f, false);
        for (int i = 0; i < 5; i++) Kit.Box(trolley + new Vector3(0, 0.83f + i * 0.02f, 0), new Vector3(0.7f, 0.016f, 0.42f), skin, 1f, false);
        var plastic = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.95f, 1f, 0.22f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.15f };
        Kit.Box(trolley + new Vector3(0, 0.875f, 0), new Vector3(0.76f, 0.13f, 0.48f), plastic, 1f, false);
        // humidity and dose readouts on the chamber side of the glass wall
        Kit.Readout(new Vector3(-4.6f, 2.6f, GlassZ + WallT / 2 + 0.01f), 0, 0.7f, 0.3f, new Color(0.5f, 0.9f, 1f), 26).Text = "RH 91%\n18.5 C";
        // the apple dispenser on the side wall, an apple core or two below it
        // the apple feeder (user 2026-12-16: it floated): a steel hopper bolted to the wall over the lead, with a window
        // onto the apples inside, a square chute down the wall to a steel trough standing on the floor
        var disp = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.58f), 0.5f, 0.5f);
        var dispDark = AnnexMesh.Solid(new Color(0.24f, 0.25f, 0.26f), 0.6f, 0.4f);
        var apple = AnnexMesh.Solid(new Color(0.6f, 0.12f, 0.08f), 0.6f);
        float wx = hw - 0.058f;                                                    // the face of the lead sheet
        var feeder = new Node3D { Position = new Vector3(wx, 0, DispenserAt.Z) };
        Root.AddChild(feeder);
        AnnexMesh.Box(feeder, new Vector3(-0.16f, 1.6f, 0), new Vector3(0.32f, 0.7f, 0.56f), disp);              // the hopper
        AnnexMesh.Box(feeder, new Vector3(-0.17f, 1.97f, 0), new Vector3(0.36f, 0.04f, 0.6f), dispDark);         // its lid
        AnnexMesh.Box(feeder, new Vector3(-0.255f, 1.12f, 0), new Vector3(0.14f, 0.26f, 0.3f), disp, new Vector3(0, 0, -20));   // the funnel
        var window = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.85f, 0.9f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        AnnexMesh.Box(feeder, new Vector3(-0.323f, 1.62f, 0), new Vector3(0.006f, 0.3f, 0.34f), window);
        AnnexMesh.Box(feeder, new Vector3(-0.3f, 1.62f, 0), new Vector3(0.03f, 0.34f, 0.38f), dispDark);         // the window's recess, behind the glass
        for (int i = 0; i < 6; i++) AnnexMesh.Ball(feeder, new Vector3(-0.23f + (i % 2) * 0.03f, 1.5f + (i / 3) * 0.09f, -0.1f + (i % 3) * 0.1f), 0.045f, apple);
        foreach (int sz in new[] { -1, 1 }) foreach (float y in new[] { 1.33f, 1.88f })
            AnnexMesh.Cyl(feeder, new Vector3(-0.005f, y, sz * 0.24f), 0.012f, 0.012f, dispDark, new Vector3(0, 0, 90), 8);   // bolts
        AnnexMesh.Box(feeder, new Vector3(-0.1f, 0.62f, 0), new Vector3(0.16f, 0.82f, 0.16f), disp);              // the chute down the wall
        foreach (float y in new[] { 0.35f, 0.85f }) AnnexMesh.Box(feeder, new Vector3(-0.02f, y, 0), new Vector3(0.04f, 0.04f, 0.24f), dispDark);   // brackets
        // the trough: on its own feet on the floor, the chute's mouth just over it
        AnnexMesh.Box(feeder, new Vector3(-0.26f, 0.2f, 0), new Vector3(0.4f, 0.04f, 0.6f), disp);                 // floor of the trough
        AnnexMesh.Box(feeder, new Vector3(-0.46f, 0.26f, 0), new Vector3(0.02f, 0.16f, 0.6f), disp);
        foreach (int sz in new[] { -1, 1 }) AnnexMesh.Box(feeder, new Vector3(-0.26f, 0.26f, sz * 0.3f), new Vector3(0.42f, 0.16f, 0.02f), disp);
        foreach (int sz in new[] { -1, 1 }) foreach (float x in new[] { -0.44f, -0.08f }) AnnexMesh.Box(feeder, new Vector3(x, 0.09f, sz * 0.27f), new Vector3(0.03f, 0.18f, 0.03f), dispDark);   // its legs
        foreach (var ap in new[] { new Vector3(-0.3f, 0.265f, -0.12f), new Vector3(-0.22f, 0.265f, 0.1f) }) AnnexMesh.Ball(feeder, ap, 0.045f, apple);   // apples waiting in it
        Kit.Collider(new Vector3(wx - 0.26f, 0.2f, DispenserAt.Z), new Vector3(0.44f, 0.4f, 0.62f));
        Kit.Collider(new Vector3(wx - 0.16f, 1.4f, DispenserAt.Z), new Vector3(0.34f, 1.2f, 0.58f));
        WallMount(Kit.Plate("FEED", new Vector3(hw - 0.004f, 2.25f, DispenserAt.Z), -90, 0.25f, AnnexPlates.Style.Steel), "074 feed");
        foreach (var p in new[] { new Vector3(hw - 0.75f, 0.04f, DispenserAt.Z - 0.6f), new Vector3(hw - 0.95f, 0.04f, DispenserAt.Z + 0.35f) })
            AnnexMesh.Ball(Root, p, 0.04f, AnnexMesh.Solid(new Color(0.75f, 0.68f, 0.45f), 0.8f), new Vector3(0.7f, 1.2f, 0.7f));   // gnawed cores
        // SCP-074
        _louse = Louse();
        _louse.Position = new Vector3(0.5f, 0, 10.0f);
        Root.AddChild(_louse);
        _block = new StaticBody3D { CollisionLayer = DoorNode.DoorLayer, CollisionMask = 0 };   // blocks people like a door does; floor probes (layer 1) ignore it
        _block.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.0f, 0.7f, 1.6f) }, Position = new Vector3(0, 0.35f, 0) });
        Root.AddChild(_block);
        _block.Position = _louse.Position;
        _loose = !Annex.PhotoMode && A.InGrid && Rng.Next(100) < 35;
        if (_loose) Escape();
        AnnexEffects.CuredAll += () => { if (Lump > 0) { Lump = 0; Say("The lump under your ribs goes soft, then flat. Whatever was in there is gone.", 6); } };
        AnnexEffects.Debuffs.Add(() => Lump > 0 ? ("lump", "Egg lump", Lump > 0.5f, Lump) : null);
        AnnexEffects.Debuffs.Add(() => _radT > 0 ? ("radiation", "Radiation", false, -1) : null);
        PlayerController.StaminaCaps.Add(() => Lump > 0 ? Mathf.Lerp(100, 25, Mathf.Clamp(Lump * 2, 0, 1)) : float.MaxValue);
        var lt = NpcHuman.AddThreat(_louse, false, null, () => _loose); lt.Label = "074"; lt.Nav = true;
    }

    /// <summary>A rough woodlouse (genus Porcellio), 1.4 m long: seven overlapping armour plates over the body, each with a
    /// flared side flange, a mottled, bumpy slate shell; the head with clustered black eyes and long jointed antennae; a
    /// narrower tail section of five small plates ending in a pointed telson and two forked uropods; seven pairs of jointed
    /// legs underneath. Head toward -z.</summary>
    Node3D Louse()
    {
        var n = new Node3D { Name = "SCP-074" };
        _body = new Node3D { Name = "Body" };
        n.AddChild(_body);
        _antennae.Clear(); _legs.Clear();
        var shell = AnnexMesh.Solid(new Color(0.27f, 0.28f, 0.3f), 0.5f, 0.1f);
        var shell2 = AnnexMesh.Solid(new Color(0.33f, 0.33f, 0.35f), 0.55f, 0.1f);
        var blotch = AnnexMesh.Solid(new Color(0.6f, 0.56f, 0.46f), 0.7f);
        var under = AnnexMesh.Solid(new Color(0.36f, 0.33f, 0.3f), 0.8f);
        var eye = AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.02f), 0.15f);
        var rng = new System.Random(74);
        // the pale belly plate the legs hang from
        AnnexMesh.Ball(_body, new Vector3(0, 0.12f, 0.0f), 0.5f, under, new Vector3(0.62f, 0.12f, 1.15f));
        // pereon: seven overlapping tergites, back to front so each front edge sits over the one behind
        for (int i = 6; i >= 0; i--)
        {
            float z = -0.42f + i * 0.14f;
            float w = 0.4f - Mathf.Abs(i - 3) * 0.022f;
            var plate = AnnexMesh.Ball(_body, new Vector3(0, 0.2f + 0.008f * i % 2, z), 0.5f, i % 2 == 0 ? shell : shell2, new Vector3(w * 2f, 0.44f, 0.2f));
            plate.RotationDegrees = new Vector3(-10, 0, 0);
            foreach (int sd in new[] { -1, 1 })
            {
                // the side flange (epimeron), flared and swept back
                var ep = AnnexMesh.Ball(_body, new Vector3(sd * (w + 0.015f), 0.11f, z + 0.03f), 0.5f, shell, new Vector3(0.12f, 0.05f, 0.15f));
                ep.RotationDegrees = new Vector3(0, sd * -22, sd * -12);
                // the bumps and pale blotches of a rough woodlouse
                for (int k = 0; k < 3; k++)
                {
                    float bx = sd * (0.06f + k * 0.1f + (float)rng.NextDouble() * 0.03f);
                    float by = 0.2f + 0.22f * Mathf.Sqrt(Mathf.Max(0, 1 - (bx / w) * (bx / w))) - 0.01f;
                    AnnexMesh.Ball(_body, new Vector3(bx, by, z - 0.01f), 0.012f + (float)rng.NextDouble() * 0.008f, k == 1 && rng.Next(2) == 0 ? blotch : shell2);
                }
            }
        }
        // the head: a broad cephalon with side lobes, eye clusters, mouthparts and the long antennae
        AnnexMesh.Ball(_body, new Vector3(0, 0.17f, -0.56f), 0.5f, shell, new Vector3(0.44f, 0.22f, 0.2f));
        foreach (int sd in new[] { -1, 1 })
        {
            AnnexMesh.Ball(_body, new Vector3(sd * 0.2f, 0.12f, -0.6f), 0.5f, shell2, new Vector3(0.12f, 0.08f, 0.1f));
            for (int k = 0; k < 7; k++)
                AnnexMesh.Ball(_body, new Vector3(sd * (0.17f + (k % 3) * 0.012f), 0.21f + (k / 3) * 0.012f, -0.6f - (k % 2) * 0.01f), 0.009f, eye);
            // antenna: a thick base, then flagellum segments, bent forward and out
            var root = new Vector3(sd * 0.1f, 0.15f, -0.64f);
            var ant = new Node3D { Position = root };
            _body.AddChild(ant);
            _antennae.Add(ant);
            var pts = new[] { Vector3.Zero, new Vector3(sd * 0.1f, 0.05f, -0.14f), new Vector3(sd * 0.22f, 0.07f, -0.26f), new Vector3(sd * 0.32f, 0.01f, -0.41f), new Vector3(sd * 0.37f, -0.05f, -0.52f) };
            for (int k = 0; k < pts.Length - 1; k++)
            {
                Seg(ant, pts[k], pts[k + 1], 0.016f - k * 0.003f, shell2);
                AnnexMesh.Ball(ant, pts[k + 1], 0.017f - k * 0.003f, shell2);
            }
        }
        AnnexMesh.Ball(_body, new Vector3(0, 0.08f, -0.64f), 0.04f, under, new Vector3(1.6f, 0.6f, 1f));   // mouthparts
        // pleon: five short narrowing plates, the telson, the uropods
        for (int i = 0; i < 5; i++)
        {
            float z = 0.5f + i * 0.055f;
            float w = 0.26f - i * 0.035f;
            AnnexMesh.Ball(_body, new Vector3(0, 0.15f - i * 0.012f, z), 0.5f, i % 2 == 0 ? shell2 : shell, new Vector3(w * 2f, 0.2f, 0.1f));
        }
        var tel = AnnexMesh.Ball(_body, new Vector3(0, 0.1f, 0.8f), 0.5f, shell, new Vector3(0.14f, 0.06f, 0.16f));
        foreach (int sd in new[] { -1, 1 })
        {
            Seg(_body, new Vector3(sd * 0.08f, 0.09f, 0.74f), new Vector3(sd * 0.15f, 0.07f, 0.92f), 0.02f, shell2);
            Seg(_body, new Vector3(sd * 0.15f, 0.07f, 0.92f), new Vector3(sd * 0.17f, 0.06f, 0.99f), 0.01f, under);
        }
        // seven pairs of legs: a pivot under each plate, thigh out and down, shin to the floor, a claw
        for (int i = 0; i < 7; i++)
            foreach (int sd in new[] { -1, 1 })
            {
                float z = -0.4f + i * 0.135f;
                var leg = new Node3D { Position = new Vector3(sd * 0.2f, 0.12f, z) };
                n.AddChild(leg);
                var knee = new Vector3(sd * 0.12f, 0.02f, 0.02f * (i - 3));
                var foot = new Vector3(sd * 0.2f, -0.11f, 0.04f * (i - 3));
                Seg(leg, Vector3.Zero, knee, 0.018f, under);
                AnnexMesh.Ball(leg, knee, 0.02f, under);
                Seg(leg, knee, foot, 0.013f, under);
                Seg(leg, foot, foot + new Vector3(sd * 0.03f, -0.01f, 0), 0.006f, eye);
                _legs.Add(leg);
            }
        return n;
    }

    /// <summary>A cylinder between two points.</summary>
    static MeshInstance3D Seg(Node3D parent, Vector3 a, Vector3 b, float r, Material m)
    {
        var d = b - a;
        var mi = AnnexMesh.Cyl(parent, (a + b) / 2, r, d.Length(), m, null, 8);
        if (d.Length() > 1e-4f && Mathf.Abs(d.Normalized().Dot(Vector3.Up)) < 0.9999f) mi.Quaternion = new Quaternion(Vector3.Up, d.Normalized());
        else if (d.Y < 0) mi.RotationDegrees = new Vector3(180, 0, 0);
        return mi;
    }

    /// <summary>A juvenile: a few centimetres of pale grey plates and legs.</summary>
    static Node3D Baby(Material shell, Material legs)
    {
        var n = new Node3D();
        AnnexMesh.Ball(n, new Vector3(0, 0.012f, 0), 0.5f, shell, new Vector3(0.035f, 0.018f, 0.06f));
        AnnexMesh.Ball(n, new Vector3(0, 0.01f, -0.032f), 0.5f, shell, new Vector3(0.022f, 0.012f, 0.016f));
        foreach (int sd in new[] { -1, 1 }) AnnexMesh.Box(n, new Vector3(sd * 0.02f, 0.004f, 0), new Vector3(0.012f, 0.003f, 0.045f), legs);
        return n;
    }

    // ---------------------------------------------------------------- hatching

    sealed class Juvenile { public Node3D N = null!; public Vector3 V; public float Life, Age, Max, Run, S; }
    readonly System.Collections.Generic.List<Juvenile> _brood = new();
    StandardMaterial3D? _babyShell, _babyLegs;

    /// <summary>The eggs burst out of a body: blood, and a few hundred young that scatter in every direction and are gone.</summary>
    void Hatch(Vector3 world, Node3D bloodFrom)
    {
        Fx("hatch", world.X, world.Y, world.Z);
        float floorY = AnnexWorld.Floor(A, world + Vector3.Up * 0.5f);
        for (int i = 0; i < 5; i++)
            Decals.SpawnOnFloor(bloodFrom, Rng.Next(15, 17), new Vector3(world.X, floorY, world.Z) + new Vector3(Rnd(-0.6f, 0.6f), 0, Rnd(-0.6f, 0.6f)), 0.25f + (float)Rng.NextDouble() * 0.3f);
        Sound("SFX\\General\\Slash2.ogg", L(world), 8, 0.6f);
        Sound("SFX\\General\\BodyFall.ogg", L(world), 8, 0.8f);
        if (Log) GD.Print($"[074] hatched at {world:0.0}");
    }

    public override void JoinerTick(float dt) => TickBrood(dt * 70);
    public override void PlayFx(string fx, float[] a)
    {
        if (fx != "hatch") return;
        var world = new Vector3(a[0], a[1], a[2]);
        _babyShell ??= AnnexMesh.Solid(new Color(0.62f, 0.6f, 0.56f), 0.7f);
        _babyLegs ??= AnnexMesh.Solid(new Color(0.45f, 0.42f, 0.38f), 0.8f);
        float floorY = AnnexWorld.Floor(A, world + Vector3.Up * 0.5f);
        var space = A.GetWorld3D().DirectSpaceState;
        for (int i = 0; i < 140; i++)
        {
            float ang = (float)(Rng.NextDouble() * Mathf.Tau);
            var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var start = new Vector3(world.X, floorY + 0.01f, world.Z) + dir * Rnd(0f, 0.35f);
            float speed = Rnd(1.2f, 3.2f);
            float life = Rnd(1.0f, 2.6f);
            // they run until a wall, then they're gone anyway
            var hit = space.IntersectRay(Ray.Q(start + Vector3.Up * 0.05f, start + Vector3.Up * 0.05f + dir * speed * life, 1));
            float stop = hit.Count > 0 ? Mathf.Max(0, ((Vector3)hit["position"]).DistanceTo(start) - 0.06f) : 999f;   // they pile up at the wall, then go too
            var b = Baby(_babyShell, _babyLegs);
            b.TopLevel = true;
            Root.AddChild(b);
            b.GlobalPosition = start;
            b.GlobalRotation = new Vector3(0, Mathf.Atan2(-dir.X, -dir.Z), 0);
            b.Scale = Vector3.One * Rnd(1.4f, 2.0f);
            _brood.Add(new Juvenile { N = b, V = dir * speed, Life = life * 70, Max = stop, S = b.Scale.X });
        }
        if (Log) GD.Print($"[074] {_brood.Count} young at {world:0.0}");
    }

    void TickBrood(float ft)
    {
        for (int i = _brood.Count - 1; i >= 0; i--)
        {
            var j = _brood[i];
            j.Age += ft;
            if (j.Age >= j.Life || !GodotObject.IsInstanceValid(j.N)) { if (GodotObject.IsInstanceValid(j.N)) j.N.QueueFree(); _brood.RemoveAt(i); continue; }
            float step = j.V.Length() * (ft / 70f);
            if (j.Run + step <= j.Max) { j.N.GlobalPosition += j.V * (ft / 70f); j.Run += step; }
            // scurrying: a little zigzag; at the end they shrink away to nothing
            j.N.GlobalRotation = new Vector3(0, j.N.GlobalRotation.Y + Mathf.Sin(j.Age * 0.6f + i) * 0.02f, 0);
            float left = (j.Life - j.Age) / 25f;
            j.N.Scale = Vector3.One * j.S * Mathf.Clamp(left, 0.01f, 1f);
        }
    }

    /// <summary>Lays a person down curled on their side: the crouch pose, rolled onto the floor, knees to the chest; the
    /// swollen egg mass under the shirt at the belly.</summary>
    void CurlUp(NpcHuman h)
    {
        h.State = 99; h.CurrSpeed = 0; h.Gravity = false;
        h.Anchored = true;                    // the player can't push him about (user 2026-12-16)
        h.SetFrame(381);                      // CB's squat, held
        h.Yaw = RootYawDeg + 90;              // his back to the wall
        h.ModelTilt = new Vector3(0, Mathf.Pi, Mathf.Pi / 2);   // rolled onto his side
        h.ModelShift = new Vector3(0, 0.22f, 0);
        _frame = new Node3D { Name = "BodyFrame" };   // follows the posed model: things on the body go in here
        h.AddChild(_frame);
        _bulge = new Node3D { Name = "EggBulge" };
        _frame.AddChild(_bulge);
        _bulge.Position = BulgeAt;
        var shirt = AnnexMesh.Solid(new Color(0.86f, 0.86f, 0.84f), 0.85f);
        var stretched = AnnexMesh.Solid(new Color(0.8f, 0.62f, 0.55f), 0.6f);
        var vein = AnnexMesh.Solid(new Color(0.42f, 0.12f, 0.16f), 0.7f);
        AnnexMesh.Ball(_bulge, Vector3.Zero, 0.21f, shirt, new Vector3(1.0f, 1.15f, 0.95f));
        AnnexMesh.Ball(_bulge, new Vector3(0, -0.06f, 0.05f), 0.12f, stretched, new Vector3(1.1f, 0.8f, 1f));   // skin where the shirt has ridden up
        for (int i = 0; i < 4; i++) Seg(_bulge, new Vector3(-0.08f + i * 0.05f, -0.12f, 0.12f), new Vector3(-0.05f + i * 0.04f, 0.02f, 0.16f), 0.005f, vein);
        // small shapes pressing outward from inside
        for (int i = 0; i < 6; i++) _wrigglers.Add(AnnexMesh.Ball(_bulge, new Vector3(Rnd(-0.08f, 0.08f), Rnd(-0.08f, 0.1f), 0.12f), 0.035f, shirt));
    }

    /// <summary>The bulge on the curled body, in the model's own frame (feet at 0, facing +z).</summary>
    public static Vector3 BulgeAt = new(0, 0.55f, 0.16f);
    Node3D? _frame;

    void TickIwu(float ft)
    {
        if (_sick == null || !GodotObject.IsInstanceValid(_sick)) return;
        var h = _sick;
        if (h.IsDead) return;
        h.State = 99; h.Velocity = Vector3.Zero;
        if (h.Frame != 381) h.SetFrame(381);
        if (_frame != null) _frame.Transform = h.ModelFrame;
        // the bulge breathes, and things move in it; it grows as the end comes
        float k = _iwuT < 0 ? 0 : 1 - Mathf.Clamp(_iwuT / (70 * 90f), 0, 1);
        float t = (float)Time.GetTicksMsec() / 1000f;
        if (_bulge != null) _bulge.Scale = Vector3.One * (1f + 0.35f * k + 0.04f * Mathf.Sin(t * 2.2f));
        for (int i = 0; i < _wrigglers.Count; i++)
            _wrigglers[i].Position = new Vector3(0.07f * Mathf.Sin(t * (0.7f + i * 0.31f) + i), 0.08f * Mathf.Cos(t * (0.5f + i * 0.23f) + i * 2), 0.11f + 0.02f * k);
        if (k > 0.7f) h.ModelShift = new Vector3(Rnd(-0.01f, 0.01f) * k, 0.22f, Rnd(-0.01f, 0.01f) * k);   // convulsing
        if (_iwuT < 0) return;
        float before = _iwuT;
        _iwuT -= ft;
        if (before > 70 * 60 && _iwuT <= 70 * 60) SayNear(h.GlobalPosition, "Dr. Iwu starts to moan, a low steady sound. His whole body jerks.", 5);
        if (before > 70 * 15 && _iwuT <= 70 * 15) { SayNear(h.GlobalPosition, "Dr. Iwu screams. The bulge under his shirt is moving on its own.", 5); Sound("SFX\\Character\\D9341\\Damage4.ogg", L(h.GlobalPosition), 8, 0.7f); }
        if (_iwuT > 0) return;
        _iwuT = -1;
        // it bursts: he's dead in an instant, and the young pour out and away
        var at = _frame != null ? _frame.GlobalTransform * BulgeAt : h.GlobalPosition;
        if (_bulge != null) { _bulge.QueueFree(); _bulge = null; }
        _wrigglers.Clear();
        var wound = AnnexMesh.Solid(new Color(0.35f, 0.04f, 0.04f), 0.4f);
        if (_frame != null) AnnexMesh.Ball(_frame, BulgeAt + new Vector3(0, 0, 0.02f), 0.15f, wound, new Vector3(1f, 1.1f, 0.5f));   // the burst open cavity
        h.IsDead = true; h.State = 98;
        Hatch(at, h);
        SayNear(h.GlobalPosition, "Dr. Iwu's body bursts open from the inside. Hundreds of pale little woodlice spill out across the floor and scatter.", 6, 12);
    }

    void Escape()
    {
        _loose = true;
        _g = W(AnnexWorld.DoorOutside);
        _goal = _g; _goalT = 0;
        _louse.TopLevel = true; _block.TopLevel = true;
        if (Entrance != null) Entrance.Open = true;
        if (Log) GD.Print("[074] loose");
    }

    // ---------------------------------------------------------------- the egg lump

    void Surgery()
    {
        if (Lump <= 0) { Say("An operating table, a lamp, a tray of instruments. A laminated chart shows where on the body the eggs are usually found.", 5); return; }
        A.Ui.ShowDialog("", "The lump moves under your fingers. The instruments are laid out ready - you'd have to do it yourself.", new[] { "Cut it out", "Leave it" }, k =>
        {
            A.Ui.CloseDialog();
            if (k != 0) return;
            Lump = 0;
            Player.Injuries = Mathf.Max(Player.Injuries, 1.2f);
            Player.Bloodloss = Mathf.Max(Player.Bloodloss, 25);
            Sound("SFX\\General\\Slash1.ogg", TableAt, 4, 0.7f);
            Say("You clench your teeth and cut. Something pale and glistening comes out on the blade - a cluster of eggs, twitching. You're bleeding, but it's out.", 8);
        });
    }

    void TickHost(float ft)
    {
        if (!PhysicsKnown || Player.KillTimer < 0) return;
        if (Lump <= 0)
        {
            if (_hostT < 0) _hostT = 70 * 60 * Rnd(3f, 6f);
            if ((_hostT -= ft) > 0) return;
            Lump = 0.01f;
            _hostT = -1;
            Say("There's a hard little lump under your ribs on the left side. You don't remember hitting anything there.", 6);
            if (Log) GD.Print("[074] lump starts");
            return;
        }
        string room = Facility.RoomAt(Player.GlobalPosition)?.Template.Name ?? "";
        bool sun = room is "gatea" or "exit1";
        Lump += ft / LumpGrow * (sun ? 3f : 1f);
        if (Lump > 0.5f) Player.Injuries = Mathf.Max(Player.Injuries, (Lump - 0.5f) * 5f);
        if (Lump > 0.5f && Rng.Next(70 * 40) == 0) { Player.CameraShake = 2; Say("Something shifts under your ribs. A lot of somethings.", 4); }
        if (Lump >= 0.9f && Lump - ft / LumpGrow < 0.9f) { Player.CameraShake = 3; Say("The lump is moving. All of it. You can feel them turning, ready.", 5); }
        if (Lump >= 1)
        {
            // they hatch: out through you, and away
            Hatch(Player.GlobalPosition + Vector3.Down * 0.3f, Player);
            Player.CameraShake = 6;
            Player.KillAs(DeathKind.Default, null, "Subject D-9341 found dead. The abdomen had burst outward. Approximately 1,400 juvenile SCP-074 specimens were seen leaving the body; none were recovered. The subject's record shows exposure to SCP-028 earlier the same day.");
        }
    }

    // ---------------------------------------------------------------- moving

    /// <summary>Walking (user 2026-12-16: it slid about with its legs barely moving). 'speed' is the metres moved this
    /// tick. A woodlouse's gait is a metachronal wave: each leg swings forward lifted and pushes back planted, the
    /// wave running from the tail to the head, the two sides half a cycle apart. The shell bobs a little with each
    /// step; the antennae sweep and tap ahead of it the whole time (see AnimateIdle).</summary>
    void Animate(float speed)
    {
        _crawl += speed * 48f;                                   // radians of gait per metre: about 7.6 cm a stride
        _gaitAmp = Mathf.MoveToward(_gaitAmp, 1, 0.08f);
    }

    void AnimateIdle(float ft)
    {
        _idle += ft / 70f;
        _gaitAmp = Mathf.MoveToward(_gaitAmp, 0, 0.02f * ft);   // decays when Animate stops being called
        if (Players.NearestDistance(_louse.GlobalPosition) > 45) return;   // nobody near enough to see its legs
        for (int i = 0; i < _legs.Count; i++)
        {
            int pair = i / 2, sd = i % 2 == 0 ? -1 : 1;
            float ph = _crawl + pair * 0.8f + (sd > 0 ? Mathf.Pi : 0);
            float swing = Mathf.Sin(ph) * 24f * _gaitAmp;               // + forward (toward the head, -z)
            float lift = Mathf.Max(0, -Mathf.Cos(ph)) * 20f * _gaitAmp;   // lifted on the forward stroke (the tip moving toward -z)
            _legs[i].RotationDegrees = new Vector3(0, -sd * swing, sd * lift);
        }
        float step = Mathf.Sin(_crawl * 2f);
        _body.Position = new Vector3(0, 0.006f * Mathf.Abs(step) * _gaitAmp + 0.003f * Mathf.Sin(_idle * 1.1f), 0);
        _body.RotationDegrees = new Vector3(0.6f * Mathf.Sin(_idle * 0.9f), 0, 1.4f * Mathf.Sin(_crawl) * _gaitAmp);
        for (int k = 0; k < _antennae.Count; k++)
        {
            int sd = k % 2 == 0 ? -1 : 1;
            float sweep = 14f * Mathf.Sin(_idle * (1.2f + 0.25f * k) + k * 1.7f) + 6f * _gaitAmp * Mathf.Sin(_crawl * 0.5f + k);
            float tap = 10f * Mathf.Max(0, Mathf.Sin(_idle * 2.3f + k * 2.1f));
            _antennae[k].RotationDegrees = new Vector3(-tap + 4f * Mathf.Sin(_idle * 0.7f), sd * sweep, 0);
        }
    }

    void TickContained(float ft)
    {
        float dt = ft / 70f;
        if ((_inT -= ft) <= 0) { _inT = 70 * Rnd(6, 14); _inGoal = new Vector3(Rnd(-4.5f, 4.5f), 0, Rnd(7.4f, 11.8f)); }
        var p = _louse.Position;
        var to = _inGoal - p; to.Y = 0;
        if (to.Length() > 0.1f)
        {
            float step = Mathf.Min(0.18f * dt, to.Length());
            p += to.Normalized() * step;
            _louse.Position = p;
            _louse.Rotation = new Vector3(0, Mathf.LerpAngle(_louse.Rotation.Y, Mathf.Atan2(-to.X, -to.Z), 0.05f), 0);
            Animate(step);
        }
        _block.Position = p;
    }

    void TickLoose(float ft)
    {
        float dt = ft / 70f;
        // somewhere else to be, now and then: a random waypoint not far off
        if ((_goalT -= ft) <= 0 || _g.DistanceTo(_goal) < 1.2f)
        {
            _goalT = 70 * Rnd(30, 60);
            var g = Facility.GetWaypointGraph(A.GetWorld3D().DirectSpaceState);
            var near = g.All.Where(w => Mathf.Abs(w.G3.Y - _g.Y) < 2 && w.G3.DistanceTo(_g) is > 8 and < 30).ToList();
            if (near.Count > 0) _goal = near[Rng.Next(near.Count)].G3;
            else _goal = _g + new Vector3(Rnd(-6, 6), 0, Rnd(-6, 6));   // off the network (the test wing): somewhere close
        }
        var feet = _g;
        var next = _walk.Advance(A, feet, _goal, 0.35f * dt, ft);
        if (next.DistanceTo(feet) < 0.0005f * ft) _stuck += ft; else _stuck = 0;
        // it can't get through: it digs, and comes up to 3 m further on (through a wall, a shut door)
        if (_stuck > 70 * 6 && _walk.Path.Count > 0)
        {
            _stuck = 0;
            var dir = _walk.Path[0] - _g; dir.Y = 0;
            if (dir.Length() > 0.1f)
            {
                next = _g + dir.Normalized() * Mathf.Min(3f, dir.Length());
                next.Y = AnnexWorld.Floor(A, next + Vector3.Up);
                SayNear(_g, "A grinding, crunching noise - and the woodlouse simply isn't on this side of the wall any more.", 5, 10);
                Sound("SFX\\Room\\TunnelBurst.ogg", L(_g), 10, 0.5f);
            }
        }
        var mv = next - _g; mv.Y = 0;
        if (mv.Length() > 0.0001f) _louse.GlobalRotation = new Vector3(0, Mathf.LerpAngle(_louse.GlobalRotation.Y, Mathf.Atan2(-mv.X, -mv.Z), 0.08f), 0);
        Animate(mv.Length());
        _g = next;
        _louse.GlobalPosition = _g;
        if (Log && Engine.GetPhysicsFrames() % 70 == 0) GD.Print($"[074] at {_g:0.0} vis {_louse.IsVisibleInTree()} path {_walk.Path.Count}");
        _block.GlobalPosition = _g;
        _block.GlobalRotation = _louse.GlobalRotation;
    }

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickBrood(ft);
        TickIwu(ft);
        if (_loose) TickLoose(ft); else TickContained(ft);
        AnimateIdle(ft);
    }

    public override string[] PerPlayer => new[] { "Lump", "_radT", "PhysicsKnown", "_hostT" };
    /// <summary>Hosting its brood, and its light radiation, for each player (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        if (Annex.PhotoMode) return;
        TickHost(ft);
        // light radiation for anyone close who isn't a host
        bool near2 = _loose && Player.GlobalPosition.DistanceTo(_g) < 3.5f && !PhysicsKnown;
        if (near2) { _radT = 70 * 4; Player.Injuries += 0.0004f * ft; }
        else if (_radT > 0) _radT -= ft;
    }

    public override string[] Afflictions => new[] { "Lump", "_radT" };   // kept by a save

    public override string Describe() => $"{(_loose ? $"LOOSE at {_g:0.0} goal {_goal.DistanceTo(_g):0.0} m" : "contained")} physics {PhysicsKnown} iwu {(_sick == null ? "-" : _sick.IsDead ? "burst" : $"{_iwuT / 70:0}s")} brood {_brood.Count} host-in {_hostT / 70:0}s lump {Lump:0.00}";

    public override void Test(string arg)
    {
        if (arg.StartsWith("bulge=")) { var v = arg[6..].Split(','); BulgeAt = new Vector3(float.Parse(v[0]), float.Parse(v[1]), float.Parse(v[2])); if (_bulge != null) _bulge.Position = BulgeAt; arg = "litiwu"; }
        if (arg.StartsWith("lit")) { Kit.Light(SickAt + new Vector3(1.2f, 2.2f, 0.5f), Colors.White, 2.5f, 6); arg = arg[3..]; }
        switch (arg)
        {
            case "loose": Escape(); Player.Teleport(W(new Vector3(1.5f, 1.4f, -4.0f)), Mathf.DegToRad(RootYawDeg + 160)); break;
            case "host": PhysicsKnown = true; _hostT = 70 * 3; break;
            case "lump": PhysicsKnown = true; Lump = 0.45f; break;
            case "surgery": PhysicsKnown = true; Lump = 0.3f; Player.Teleport(W(TableAt + new Vector3(1.4f, 1.4f, 0)), Mathf.DegToRad(RootYawDeg - 90)); break;
            case "iwu": Player.Teleport(W(SickAt + new Vector3(1.6f, 0, 0.5f)), Mathf.DegToRad(RootYawDeg + 72)); Player.SetPitch(-0.45f); if (_sick != null) A.GetTree().CreateTimer(0.5).Timeout += () => GD.Print($"[074] iwu at {L(_sick.GlobalPosition):0.00} want {SickAt:0.00}"); break;
            case "hatch": _iwuT = 70 * 2; Player.Teleport(W(SickAt + new Vector3(2.0f, 0, 0.7f)), Mathf.DegToRad(RootYawDeg + 72)); Player.SetPitch(-0.5f); break;
            case "burst": PhysicsKnown = true; Lump = 0.995f; break;
            case "feeder": Player.Teleport(W(new Vector3(Width / 2 - 2.0f, 0, DispenserAt.Z - 0.4f)), Mathf.DegToRad(RootYawDeg - 80)); break;
            case "walk": _inGoal = new Vector3(-3f, 0, 10f); _inT = 70 * 30; Player.Teleport(W(new Vector3(-1.0f, 0, 7.6f)), Mathf.DegToRad(RootYawDeg + 160)); Player.SetPitch(-0.35f); break;
            case "chamber": Player.Teleport(W(new Vector3(3.5f, 0, 7.0f)), Mathf.DegToRad(RootYawDeg + 200)); break;
            case "view": Player.Teleport(W(new Vector3(-0.5f, 1.4f, GlassZ - 1.2f)), Mathf.DegToRad(RootYawDeg + 180)); break;
        }
        GD.Print($"[074] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-074

Object Class: Euclid

Special Containment Procedures: SCP-074 is held in a 10 x 8 m chamber lit only through UV-filtered glass; the observation room is to be lit by safelights. No member of staff holding a qualification in physics, or with any substantial knowledge of the subject, is to come within 400 m of SCP-074. The chamber is fitted with scaffolds of cultured skin sheets for SCP-074 to lay in; these are replaced weekly. SCP-074 is fed apples from the wall dispenser.

Description: SCP-074 is a terrestrial isopod of the genus Porcellio, approximately 1.4 m long and 160 kg. SCP-074 shows the ability to move through solid matter over short distances, and is not stopped by walls or doors.

SCP-074 lays its eggs beneath the skin of human hosts. It selects, without exception, hosts with an understanding of physics, and appears able to locate them at a distance. Eggs form a hard lump that grows over several weeks (accelerated in sunlight) until the young emerge. Surgical removal is effective if carried out early.";

    const string Archive = @"Archive 074-317E (excerpt)

The specimen was recovered from a university basement. Every member of the physics department had been hospitalised in the same month. None of the chemists, the biologists or the caretaker were affected.

It does not appear to 'decide'. It knows. One of our researchers had a single undergraduate module in quantum mechanics, twenty years ago. It found her.

Recommendation: anything that teaches physics (books, lectures, anything) is to be kept out of this wing. We cannot test whether learning it here would make you a host. Nobody is volunteering.";
}
