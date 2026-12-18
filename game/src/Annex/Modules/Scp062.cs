using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-062 "Quantum" Computer (unknown author, rewritten by Aelanna). LCZ: an airlock (sticky mats, gown racks, an air
/// shower) into a white clean-room cell: SCP-062 on its anti-static bench, the caged diesel generator and UPS bank that are
/// its only allowed power, the shelf of external drives, and the three workstations quarantined after the virus.
/// User-approved card 2026-12-14: tests need two Level 3 sign-offs, so the bench's interlock takes two different L3+
/// swipes (a second card: the dead researcher's, or an escorted scientist's). Start the generator (loud: people hear it),
/// boot SCP-062 and each boot rolls an OS: lore (bank records, Latin hymns that play in the cell, spaceflight adverts),
/// Akkadian rituals (a real hint about another SCP), the Voynich OS (a disk researchers want), the workstation of a Site
/// that doesn't exist (copied to a drive and put in an S-NAV it maps the whole zone), or ~1 in 7 the virus: ~10 s to cut
/// the power or pop the case latch, or doors round the zone jam for minutes and the lights stutter. Copying needs a
/// blank drive from the shelf (the external-media rule).
/// </summary>
public sealed class Scp062 : AnnexModule
{
    public override string Number => "062";
    public override string Title => "\"Quantum\" Computer";
    public override string ObjectClass => "Euclid";
    public override float Width => 10f;
    public override float Depth => 13f;
    public override int EntranceKey => 3;   // the article names no clearance (tests: two Level 3 sign-offs): Euclid default, Level 3

    const float H = 3.0f, LockZ = 3.4f;
    static readonly Vector3 BenchAt = new(0, 0, 9.2f), GenAt = new(3.85f, 0, 10.6f), PanelAt = new(-1.25f, 0, 9.2f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum Os { None, Bank, Hymns, Space, Akkadian, Voynich, Site, Virus }
    bool _genOn, _booted;
    ItemNode? _swipe1;
    bool _armed;
    Os _os;
    float _virusT = -1, _jamUntil, _genNoiseT;
    AudioStreamPlayer3D? _genLoop, _hymn;
    Node3D _screen = null!;
    Label3D _screenText = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-2.4f, 0, LockZ + 2.2f), BenchAt + new Vector3(0, 1.1f, 0));

    /// <summary>The welded-mesh fence material: cut-out holes (alpha scissor), so it never sorts wrong against the set.</summary>
    static StandardMaterial3D Mesh(float uv)
    {
        var m = AnnexMesh.Tex("mesh062.png", uv, 0.6f, 0.5f, null, true);
        m.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor; m.AlphaScissorThreshold = 0.5f;
        return m;
    }

    public override void Build()
    {
        float hw = Width / 2;
        var white = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), white, AnnexKit.Mat("ceiling.jpg"), H);
        // ---- the airlock: sticky mats, gown racks, the air shower
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(0.95f, 0.98f, 1f), 0.8f, 6);
        Kit.Box(new Vector3(0, 0.004f, 1.4f), new Vector3(1.6f, 0.008f, 1.2f), AnnexMesh.Solid(new Color(0.92f, 0.93f, 0.95f), 1f), 1f, false);
        var steel = AnnexMesh.Solid(new Color(0.62f, 0.63f, 0.66f), 0.45f, 0.6f);
        var gown = AnnexMesh.Solid(new Color(0.86f, 0.9f, 0.95f), 1f);
        foreach (int s in new[] { -1, 1 })
        {
            // a free-standing gowning rack: two uprights on splayed feet, the rail across their tops, coveralls on hangers
            var rack = new Vector3(s * (hw - 0.5f), 0, 1.6f);
            foreach (int e in new[] { -1, 1 })
            {
                var post = rack + new Vector3(0, 0, e * 0.82f);
                Kit.Box(post + new Vector3(0, 0.88f, 0), new Vector3(0.035f, 1.76f, 0.035f), steel, 1f, false);
                Kit.Box(post + new Vector3(0, 0.02f, 0), new Vector3(0.5f, 0.03f, 0.04f), steel, 1f, false);
                foreach (int f in new[] { -1, 1 }) Kit.Cylinder(post + new Vector3(f * 0.22f, 0.018f, 0), 0.025f, 0.036f, AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.9f), false);
            }
            Kit.Box(rack + new Vector3(0, 1.78f, 0), new Vector3(0.025f, 0.025f, 1.72f), steel, 1f, false);
            Kit.Collider(rack + new Vector3(0, 0.9f, 0), new Vector3(0.5f, 1.8f, 1.7f));
            for (int k = 0; k < 4; k++)
            {
                var g = new Node3D { Position = rack + new Vector3(0, 1.78f, -0.6f + k * 0.38f), RotationDegrees = new Vector3(0, (k * 7) % 11 - 5, 0) };
                Root.AddChild(g);
                AnnexModels9.Gown062(g, k == 2);
            }
            // a bin of shoe covers under each rack
            Kit.Box(rack + new Vector3(s * -0.05f, 0.2f, 0), new Vector3(0.36f, 0.4f, 0.5f), AnnexMesh.Solid(new Color(0.3f, 0.45f, 0.65f), 0.7f), 1f, false);
            Kit.Box(rack + new Vector3(s * -0.05f, 0.405f, 0), new Vector3(0.3f, 0.012f, 0.44f), AnnexMesh.Solid(new Color(0.55f, 0.7f, 0.85f), 0.95f), 1f, false);
        }
        // the air shower: a booth either side of the door, nozzle banks on the inner faces, a header and a status panel
        var booth = AnnexMesh.Solid(new Color(0.8f, 0.82f, 0.85f), 0.45f, 0.4f);
        float bz0 = LockZ - 1.4f, bz1 = LockZ - WallT / 2 - 0.012f;
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(s * 1.12f, 1.15f, (bz0 + bz1) / 2), new Vector3(0.14f, 2.3f, bz1 - bz0), booth, 1f, true);
            for (int row = 0; row < 3; row++) for (int col = 0; col < 3; col++)
                    Kit.Cylinder(new Vector3(s * (1.12f - 0.08f), 0.7f + row * 0.55f, bz0 + 0.3f + col * 0.38f), 0.03f, 0.03f, steel, false).RotationDegrees = new Vector3(0, 0, 90);
        }
        Kit.Box(new Vector3(0, 2.38f, (bz0 + bz1) / 2), new Vector3(2.38f, 0.16f, bz1 - bz0), booth, 1f, false);
        Kit.Box(new Vector3(0, 2.295f, (bz0 + bz1) / 2), new Vector3(2.0f, 0.012f, bz1 - bz0 - 0.1f), AnnexMesh.Tex("grate.png", 2f, 0.7f, 0, new Color(0.45f, 0.46f, 0.48f), true), 1f, false);
        Kit.Box(new Vector3(1.12f, 1.45f, bz0 - 0.004f), new Vector3(0.1f, 0.16f, 0.01f), AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.4f), 1f, false);
        Kit.Box(new Vector3(1.12f, 1.48f, bz0 - 0.01f), new Vector3(0.05f, 0.03f, 0.004f), AnnexMesh.Solid(new Color(0.2f, 0.9f, 0.3f), 0.4f, 0, 2f), 1f, false);
        Partition(new Vector3(-hw, 0, LockZ), new Vector3(hw, 0, LockZ), H, white, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, LockZ), 0, 0);
        WallMount(Kit.Plate("CLEAN ROOM\nGOWN UP - STAND IN THE AIR SHOWER\nINDEPENDENT POWER ONLY", new Vector3(1.6f, 1.7f, LockZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Steel), "062 clean");
        // ---- the cell
        Kit.Light(new Vector3(0, H - 0.15f, 7.2f), new Color(0.97f, 0.99f, 1f), 1.0f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 10.8f), new Color(0.97f, 0.99f, 1f), 0.8f, 7);
        // the anti-static bench, SCP-062 on it, a CRT and keyboard
        var mat = AnnexMesh.Solid(new Color(0.2f, 0.35f, 0.45f), 0.9f);
        Kit.Box(BenchAt + new Vector3(0, 0.88f, 0), new Vector3(2.0f, 0.06f, 0.8f), mat, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(BenchAt + new Vector3(sx * 0.92f, 0.43f, sz * 0.34f), new Vector3(0.05f, 0.86f, 0.05f), steel, 1f, false);
        Kit.Collider(BenchAt + new Vector3(0, 0.45f, 0), new Vector3(2.0f, 0.9f, 0.8f));
        Model("pc062", BenchAt + new Vector3(0.55f, 0.91f, 0.05f), 0);
        var beige = AnnexMesh.Solid(new Color(0.78f, 0.76f, 0.7f), 0.7f);
        Put(r => AnnexModels9.Crt062(r), BenchAt + new Vector3(-0.2f, 0.91f, 0.155f));
        _screen = Kit.Box(BenchAt + new Vector3(-0.2f, 1.115f, -0.035f), new Vector3(0.33f, 0.25f, 0.01f), AnnexKit.Flat(new Color(0.04f, 0.05f, 0.05f), true), 1f, false);
        _screenText = Kit.Readout(BenchAt + new Vector3(-0.2f, 1.12f, -0.042f), 180, 0.31f, 0.23f, new Color(0.4f, 1f, 0.5f), 18);
        _screenText.Text = "";
        Put(AnnexModels9.Keyboard062, BenchAt + new Vector3(-0.2f, 0.91f, -0.25f));
        BuildBench(steel);
        ClickBox(BenchAt + new Vector3(0.55f, 1.15f, 0.05f), new Vector3(0.12f, 0.24f, 0.25f), 1.8f, ClickPc);
        // the two-key interlock on a post by the bench
        Put(AnnexModels9.Interlock062, PanelAt);
        Kit.Collider(PanelAt + new Vector3(0, 0.7f, 0), new Vector3(0.2f, 1.4f, 0.2f));
        Kit.Box(PanelAt + new Vector3(0, 1.56f, 0.0f), new Vector3(0.3f, 0.1f, 0.04f), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.09f), 0.5f), 1f, false);
        Kit.Box(PanelAt + new Vector3(0, 1.495f, 0.0f), new Vector3(0.04f, 0.03f, 0.03f), steel, 1f, false);
        Kit.Readout(PanelAt + new Vector3(0, 1.56f, -0.022f), 180, 0.26f, 0.08f, new Color(1f, 0.5f, 0.2f), 22).Text = "TWO-PERSON RULE\nL3 + L3";
        Click(PanelAt + new Vector3(0, 1.3f, -0.1f), 1.5f, Swipe, () => !_armed);
        // the generator and UPS bank behind a mesh cage
        var gen = new Node3D { Position = GenAt, RotationDegrees = new Vector3(0, 90, 0) };   // front (control box, louvres) to the room
        Root.AddChild(gen);
        AnnexModels9.Generator062(gen, H);
        Kit.Collider(GenAt + new Vector3(0, 0.8f, 0.1f), new Vector3(1.15f, 1.6f, 2.9f));
        Kit.Box(GenAt + new Vector3(0, 0.0085f, 0.1f), new Vector3(1.6f, 0.003f, 3.3f), AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f), 1f, false);   // the oil-stained drip mat
        // the day tank on a bund tray, a level gauge and a filler cap
        var tankAt = new Vector3(hw - 0.45f, 0, 12.3f);
        Kit.Box(tankAt + new Vector3(0, 0.06f, 0), new Vector3(0.84f, 0.12f, 1.1f), AnnexMesh.Solid(new Color(0.75f, 0.6f, 0.1f), 0.6f), 1f, true);
        Kit.Box(tankAt + new Vector3(0, 0.55f, 0), new Vector3(0.7f, 0.86f, 0.95f), AnnexMesh.Solid(new Color(0.55f, 0.12f, 0.1f), 0.55f, 0.3f), 1f, true);
        Kit.Cylinder(tankAt + new Vector3(0, 1.0f, 0.3f), 0.06f, 0.06f, steel, false);
        Kit.Box(tankAt + new Vector3(-0.355f, 0.6f, -0.2f), new Vector3(0.01f, 0.5f, 0.05f), AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.8f), 0.3f), 1f, false);
        WallMount(Kit.Plate("DIESEL\nNO NAKED FLAMES", tankAt + new Vector3(-0.356f, 0.55f, 0.2f), -90, 0.32f, AnnexPlates.Style.Caution), "062 diesel");
        // the UPS bank against the back wall: three cabinets, vents, status lamps, the cable run to the bench
        var ups = AnnexMesh.Solid(new Color(0.15f, 0.16f, 0.18f), 0.6f, 0.2f);
        for (int k = 0; k < 3; k++)
        {
            var c = new Vector3(1.0f + k * 0.56f, 0, Depth - 0.3f);
            Kit.Box(c + new Vector3(0, 0.6f, 0), new Vector3(0.52f, 1.2f, 0.5f), ups, 1f, true);
            Kit.Box(c + new Vector3(0, 0.35f, -0.253f), new Vector3(0.4f, 0.3f, 0.006f), AnnexMesh.Tex("grate.png", 2f, 0.7f, 0, new Color(0.45f, 0.46f, 0.48f), true), 1f, false);
            Kit.Box(c + new Vector3(0, 1.0f, -0.253f), new Vector3(0.3f, 0.12f, 0.006f), AnnexMesh.Solid(new Color(0.05f, 0.08f, 0.06f), 0.3f), 1f, false);
            Kit.Box(c + new Vector3(0.18f, 1.08f, -0.256f), new Vector3(0.03f, 0.03f, 0.006f), AnnexMesh.Solid(new Color(0.2f, 1f, 0.3f), 0.4f, 0, 2f), 1f, false);
            Kit.Readout(c + new Vector3(-0.02f, 1.0f, -0.258f), 180, 0.26f, 0.1f, new Color(0.4f, 1f, 0.5f), 26).Text = $"UPS-{k + 1}  ON LINE\nBATT 100%";
            Kit.Box(c + new Vector3(0, 1.17f, -0.252f), new Vector3(0.5f, 0.012f, 0.006f), AnnexMesh.Solid(new Color(0.75f, 0.1f, 0.08f), 0.5f), 1f, false);   // a maker's stripe
            Kit.Box(c + new Vector3(0.22f, 0.7f, -0.27f), new Vector3(0.02f, 0.22f, 0.02f), steel, 1f, false);   // door handle
            foreach (float y in new[] { 0.6f, 0.8f }) Kit.Box(c + new Vector3(0.22f, y, -0.258f), new Vector3(0.025f, 0.02f, 0.016f), steel, 1f, false);
            for (int q = 0; q < 2; q++) Kit.Cylinder(c + new Vector3(-0.12f + q * 0.24f, 1.215f, 0.1f), 0.025f, 0.03f, AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f), false);   // cable glands
            Kit.Box(c + new Vector3(0, 0.04f, -0.255f), new Vector3(0.5f, 0.08f, 0.006f), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.09f), 0.6f), 1f, false);   // plinth
        }
        var cable = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.8f);
        AnnexMesh.Tube(Root, new[] { new Vector3(1.2f, 0.05f, Depth - 0.56f), new Vector3(1.0f, 0.02f, 11.4f), new Vector3(0.5f, 0.02f, 10.2f), new Vector3(0.4f, 0.05f, BenchAt.Z + 0.3f) }, _ => 0.025f, cable, 20, 8);
        AnnexMesh.Tube(Root, new[] { new Vector3(GenAt.X - 0.55f, 0.03f, 11.3f), new Vector3(2.3f, 0.02f, 11.9f), new Vector3(1.6f, 0.02f, 12.2f), new Vector3(1.0f, 0.05f, Depth - 0.56f) }, _ => 0.028f, cable, 20, 8);
        // the mesh cage round the set: steel posts, top and bottom rails, grate panels, an open gate by the controls
        var cage = Mesh(2f);
        var yel = AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.6f, 0.3f);
        const float cx = 2.75f, cz = 8.4f, ch = 2.2f;
        void Panel(Vector3 a, Vector3 b)
        {
            var mid = (a + b) / 2; float len = a.DistanceTo(b); bool alongZ = Mathf.Abs(b.Z - a.Z) > 0.01f;
            Kit.Box(mid + new Vector3(0, ch / 2, 0), alongZ ? new Vector3(0.012f, ch - 0.12f, len) : new Vector3(len, ch - 0.12f, 0.012f), Mesh(len / 0.5f), 1f, true);
            foreach (float y in new[] { 0.05f, ch - 0.03f })
                Kit.Box(mid + new Vector3(0, y, 0), alongZ ? new Vector3(0.04f, 0.04f, len) : new Vector3(len, 0.04f, 0.04f), yel, 1f, false);
        }
        foreach (var p in new[] { new Vector3(cx, 0, cz), new Vector3(cx, 0, 9.7f), new Vector3(cx, 0, 11.0f), new Vector3(cx, 0, 12.1f), new Vector3(hw - 0.04f, 0, cz) })
            Kit.Box(p + new Vector3(0, ch / 2 + 0.02f, 0), new Vector3(0.07f, ch + 0.04f, 0.07f), yel, 1f, true);
        Panel(new Vector3(cx, 0, cz + 0.04f), new Vector3(cx, 0, 9.66f));
        Panel(new Vector3(cx, 0, 9.74f), new Vector3(cx, 0, 10.96f));
        Panel(new Vector3(cx, 0, 12.14f), new Vector3(cx, 0, Depth - 0.02f));
        Panel(new Vector3(cx + 0.04f, 0, cz), new Vector3(hw - 0.08f, 0, cz));
        // the gate, swung open against the fence
        var gate = new Node3D { Position = new Vector3(cx, 0, 11.04f), RotationDegrees = new Vector3(0, 160, 0) };
        Root.AddChild(gate);
        Kit.Box(new Vector3(0.52f, ch / 2, 0), new Vector3(1.0f, ch - 0.14f, 0.012f), cage, 1f, false, gate);
        foreach (float y in new[] { 0.06f, ch - 0.05f }) Kit.Box(new Vector3(0.52f, y, 0), new Vector3(1.04f, 0.04f, 0.035f), yel, 1f, false, gate);
        Kit.Box(new Vector3(1.03f, ch / 2, 0), new Vector3(0.04f, ch - 0.06f, 0.035f), yel, 1f, false, gate);
        WallMount(Kit.Plate("DANGER\nSTANDBY GENERATOR\nSTARTS WITHOUT WARNING", new Vector3(cx - 0.012f, 1.5f, 9.05f), -90, 0.42f, AnnexPlates.Style.Caution), "062 gen");
        Click(GenAt + new Vector3(-0.6f, 1.0f, 1.0f), 2.2f, StartGen, () => !_genOn);
        // the clean room proper: a grey ESD vinyl floor, ceiling HEPA filter units, a pressure gauge by the door
        Kit.Box(new Vector3(-0.25f, 0.003f, (LockZ + Depth) / 2 + 0.05f), new Vector3(Width - 0.6f, 0.006f, Depth - LockZ - 0.5f), AnnexMesh.Tex("tilefloor.jpg", 3f, 0.6f, 0, new Color(0.62f, 0.66f, 0.7f)), 1f, false);
        foreach (float fx in new[] { -2.6f, 1.9f }) foreach (float fz in new[] { 5.4f, 9.0f })
            {
                Kit.Box(new Vector3(fx, H - 0.03f, fz), new Vector3(1.2f, 0.06f, 0.6f), AnnexMesh.Solid(new Color(0.85f, 0.86f, 0.88f), 0.5f), 1f, false);
                Kit.Box(new Vector3(fx, H - 0.065f, fz), new Vector3(1.1f, 0.01f, 0.5f), AnnexMesh.Tex("grate.png", 2f, 0.7f, 0, new Color(0.45f, 0.46f, 0.48f), true), 1f, false);
            }
        Kit.Cylinder(new Vector3(-1.4f, 1.65f, LockZ + WallT / 2 + 0.02f), 0.08f, 0.04f, AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.85f), 0.4f), false).RotationDegrees = new Vector3(90, 0, 0);
        WallMount(Kit.Plate("ROOM PRESSURE +15 Pa\nKEEP DOOR CLOSED", new Vector3(-1.4f, 1.35f, LockZ + WallT / 2 + 0.004f), 0, 0.34f, AnnexPlates.Style.Steel), "062 pressure");
        // the drive shelf: blank external drives
        var shelf = new Vector3(-hw + 0.3f, 0, 7.0f);
        for (int i = 0; i < 4; i++) Kit.Box(shelf + new Vector3(0, 0.3f + i * 0.42f, 0), new Vector3(0.4f, 0.03f, 1.6f), steel, 1f, true);
        BuildShelf(shelf, steel);
        for (int i = 0; i < 3; i++) Item("Blank External Drive", "drive062", shelf + new Vector3(0.02f, 0.72f + (i % 2) * 0.42f, -0.5f + i * 0.45f));
        // the three quarantined workstations, taped off in the back corner
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3(-hw + 1.1f + i * 1.3f, 0, Depth - 0.8f);
            Model("desk", at, 0, true);   // drawers and screen toward the room
            BuildWorkstation(at, i);
        }
        BuildBarrier(hw);
        WallMount(Kit.Plate("QUARANTINED - INCIDENT 062-7\nDO NOT POWER ON", new Vector3(-hw + 2.4f, 1.9f, Depth - 0.004f), 180, 0.55f, AnnexPlates.Style.Caution), "062 quarantine");
        // the two-person rule's second card: a researcher who didn't get out
        Corpse(NpcHuman.Kind.Clerk, new Vector3(-1.8f, 0, 6.2f), 60, "Dr. Kessler");
        Item("Level 3 Key Card", "key3", new Vector3(-1.4f, 0.05f, 6.6f));
        Doc("Document SCP-062", DocText, new Vector3(hw - 0.8f, 0.92f, 5.0f));
        Kit.Box(new Vector3(hw - 0.8f, 0.88f, 5.0f), new Vector3(0.6f, 0.04f, 0.9f), steel, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(new Vector3(hw - 0.8f + sx * 0.26f, 0.43f, 5.0f + sz * 0.4f), new Vector3(0.04f, 0.86f, 0.04f), steel, 1f, false);
        Kit.Box(new Vector3(hw - 0.8f, 0.2f, 5.0f), new Vector3(0.5f, 0.02f, 0.8f), steel, 1f, false);
        Kit.Collider(new Vector3(hw - 0.8f, 0.43f, 5.0f), new Vector3(0.6f, 0.86f, 0.9f));
        BuildRoomFittings(hw, steel);
        Doc("Addendum 062-001", Addendum, new Vector3(hw - 0.7f, 0.92f, 5.3f));
    }

    /// <summary>A model builder placed at a module-local point (front toward -z).</summary>
    void Put(System.Action<Node3D> build, Vector3 at, float yaw = 0)
    {
        var n = new Node3D { Position = at, RotationDegrees = new Vector3(0, yaw, 0) };
        Root.AddChild(n);
        build(n);
    }

    /// <summary>The anti-static bench's fittings (user 2026-12-14: "needs more modeling"): stretchers, a back frame with
    /// an overhead shelf and a power strip, a magnifier lamp on an arm, the mat's grounding snap and coiled wrist strap,
    /// a drawer unit, a mouse, a lab stool, a stainless bin.</summary>
    void BuildBench(StandardMaterial3D steel)
    {
        var b = BenchAt;
        var dark = AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.11f), 0.6f);
        var grey = AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.5f, 0.4f);
        Kit.Box(b + new Vector3(0, 0.15f, 0.34f), new Vector3(1.8f, 0.04f, 0.04f), steel, 1f, false);
        foreach (int sx in new[] { -1, 1 }) Kit.Box(b + new Vector3(sx * 0.92f, 0.15f, 0), new Vector3(0.04f, 0.04f, 0.64f), steel, 1f, false);
        Kit.Box(b + new Vector3(0, 0.84f, -0.37f), new Vector3(2.0f, 0.06f, 0.02f), grey, 1f, false);   // the apron
        // back frame and overhead shelf
        foreach (int sx in new[] { -1, 1 }) Kit.Box(b + new Vector3(sx * 0.95f, 1.32f, 0.37f), new Vector3(0.04f, 0.84f, 0.04f), steel, 1f, false);
        Kit.Box(b + new Vector3(0, 1.72f, 0.24f), new Vector3(1.94f, 0.03f, 0.3f), steel, 1f, false);
        Kit.Box(b + new Vector3(0, 1.62f, 0.37f), new Vector3(1.86f, 0.03f, 0.03f), steel, 1f, false);
        // the power strip under the shelf, its outlets and a pilot lamp
        Kit.Box(b + new Vector3(0, 1.2f, 0.36f), new Vector3(1.6f, 0.07f, 0.05f), grey, 1f, false);
        for (int i = 0; i < 8; i++) Kit.Box(b + new Vector3(-0.7f + i * 0.2f, 1.2f, 0.334f), new Vector3(0.05f, 0.04f, 0.004f), dark, 1f, false);
        Kit.Box(b + new Vector3(0.78f, 1.2f, 0.334f), new Vector3(0.02f, 0.02f, 0.004f), AnnexMesh.Solid(new Color(1f, 0.3f, 0.1f), 0.4f, 0, 1.5f), 1f, false);
        // on the shelf: a reel of solder, a box of anti-static bags, a parts tray
        Kit.Cylinder(b + new Vector3(-0.7f, 1.77f, 0.22f), 0.05f, 0.06f, AnnexMesh.Solid(new Color(0.7f, 0.72f, 0.74f), 0.4f, 0.8f), false);
        Kit.Box(b + new Vector3(-0.3f, 1.8f, 0.24f), new Vector3(0.3f, 0.12f, 0.2f), AnnexMesh.Solid(new Color(0.55f, 0.6f, 0.68f), 0.6f), 1f, false);
        Kit.Box(b + new Vector3(0.4f, 1.755f, 0.22f), new Vector3(0.4f, 0.04f, 0.22f), AnnexMesh.Solid(new Color(0.2f, 0.4f, 0.75f), 0.6f), 1f, false);
        // the magnifier lamp: clamp on the right upright, two arm links, a ring head over the bench
        var arm = AnnexMesh.Solid(new Color(0.88f, 0.88f, 0.86f), 0.5f);
        var p0 = Root.ToGlobal(b + new Vector3(0.95f, 1.45f, 0.3f));
        AnnexMesh.Tube(Root, new[] { b + new Vector3(0.95f, 1.45f, 0.3f), b + new Vector3(0.75f, 1.62f, 0.05f), b + new Vector3(0.6f, 1.5f, -0.15f) }, _ => 0.012f, arm, 10, 8);
        AnnexMesh.Torus(Root, b + new Vector3(0.6f, 1.42f, -0.18f), 0.09f, 0.022f, arm, new Vector3(-20, 0, 0));
        AnnexMesh.Cyl(Root, b + new Vector3(0.6f, 1.42f, -0.18f), 0.075f, 0.008f, AnnexMesh.Solid(new Color(0.75f, 0.85f, 0.9f), 0.05f, 0.2f), new Vector3(-20, 0, 0), 24);
        Kit.Box(b + new Vector3(0.95f, 1.45f, 0.3f), new Vector3(0.07f, 0.08f, 0.07f), arm, 1f, false);
        // the grounding snap on the mat, its coiled cord and the wrist cuff
        Kit.Cylinder(b + new Vector3(-0.85f, 0.915f, 0.3f), 0.012f, 0.008f, AnnexMesh.Solid(new Color(0.8f, 0.8f, 0.82f), 0.3f, 0.9f), false);
        var coil = new List<Vector3>();
        for (int i = 0; i <= 60; i++) { float t = i / 60f, a = t * Mathf.Tau * 9; coil.Add(b + new Vector3(-0.85f + t * 0.35f, 0.93f + Mathf.Sin(a) * 0.012f, 0.3f - t * 0.35f + Mathf.Cos(a) * 0.012f)); }
        AnnexMesh.Tube(Root, coil, _ => 0.003f, AnnexMesh.Solid(new Color(0.1f, 0.3f, 0.75f), 0.5f), 120, 5);
        AnnexMesh.Torus(Root, b + new Vector3(-0.48f, 0.925f, -0.07f), 0.04f, 0.009f, AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.12f), 0.8f), null);
        // the drawer unit under the left end
        var du = b + new Vector3(-0.55f, 0, 0.02f);
        Kit.Box(du + new Vector3(0, 0.43f, 0), new Vector3(0.45f, 0.76f, 0.6f), grey, 1f, false);
        for (int i = 0; i < 3; i++)
        {
            Kit.Box(du + new Vector3(0, 0.18f + i * 0.25f, -0.303f), new Vector3(0.41f, 0.22f, 0.006f), AnnexMesh.Solid(new Color(0.36f, 0.37f, 0.4f), 0.5f, 0.4f), 1f, false);
            Kit.Box(du + new Vector3(0, 0.25f + i * 0.25f, -0.315f), new Vector3(0.18f, 0.02f, 0.02f), steel, 1f, false);
        }
        // the mouse and its cord
        Kit.Box(b + new Vector3(0.12f, 0.925f, -0.22f), new Vector3(0.06f, 0.03f, 0.1f), AnnexMesh.Solid(new Color(0.78f, 0.76f, 0.7f), 0.7f), 1f, false);
        AnnexMesh.Tube(Root, new[] { b + new Vector3(0.12f, 0.92f, -0.17f), b + new Vector3(0.1f, 0.915f, -0.05f), b + new Vector3(-0.05f, 0.915f, 0.1f) }, _ => 0.003f, dark, 8, 5);
        // the lab stool: five-star base, gas column, round seat, foot ring
        var st = b + new Vector3(-0.15f, 0, -0.85f);
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.Tau / 5;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            AnnexMesh.Tube(Root, new[] { st + new Vector3(0, 0.08f, 0), st + d * 0.28f + new Vector3(0, 0.05f, 0) }, _ => 0.015f, dark, 4, 6);
            AnnexMesh.Cyl(Root, st + d * 0.28f + new Vector3(0, 0.025f, 0), 0.025f, 0.03f, dark, new Vector3(90, 0, 0), 10);
        }
        AnnexMesh.Cyl(Root, st + new Vector3(0, 0.33f, 0), 0.025f, 0.5f, steel, null, 12);
        AnnexMesh.Torus(Root, st + new Vector3(0, 0.38f, 0), 0.2f, 0.01f, steel, null);
        AnnexMesh.Cyl(Root, st + new Vector3(0, 0.61f, 0), 0.19f, 0.06f, AnnexMesh.Solid(new Color(0.15f, 0.25f, 0.4f), 0.7f), null, 24);
        Kit.Collider(st + new Vector3(0, 0.32f, 0), new Vector3(0.4f, 0.64f, 0.4f));
        // a stainless pedal bin by the bench
        var bin = b + new Vector3(1.3f, 0, -0.55f);
        AnnexMesh.Cyl(Root, bin + new Vector3(0, 0.25f, 0), 0.15f, 0.5f, AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.25f, 0.9f), null, 24);
        AnnexMesh.Cyl(Root, bin + new Vector3(0, 0.51f, 0), 0.155f, 0.03f, AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.25f, 0.9f), null, 24, 0.12f);
        Kit.Box(bin + new Vector3(0, 0.03f, -0.17f), new Vector3(0.1f, 0.02f, 0.08f), dark, 1f, false);
        Kit.Collider(bin + new Vector3(0, 0.26f, 0), new Vector3(0.3f, 0.52f, 0.3f));
    }

    /// <summary>The drive shelving: uprights, a back panel, labelled bins and anti-static bags on the shelves.</summary>
    void BuildShelf(Vector3 shelf, StandardMaterial3D steel)
    {
        foreach (float dx in new[] { -0.18f, 0.18f }) foreach (float dz in new[] { -0.78f, 0.78f })
            Kit.Box(shelf + new Vector3(dx, 0.84f, dz), new Vector3(0.03f, 1.68f, 0.03f), steel, 1f, false);
        Kit.Box(shelf + new Vector3(-0.19f, 0.95f, 0), new Vector3(0.01f, 1.3f, 1.53f), AnnexMesh.Solid(new Color(0.45f, 0.47f, 0.5f), 0.5f, 0.5f), 1f, false);
        var binM = AnnexMesh.Solid(new Color(0.15f, 0.2f, 0.45f), 0.6f);
        string[] labels = { "SCSI CABLES", "TERMINATORS", "SPARE PSU", "FLOPPIES" };
        for (int i = 0; i < 4; i++)
        {
            var c = shelf + new Vector3(0, i < 2 ? 0.385f : 1.655f, -0.55f + (i % 2) * 1.1f);
            Kit.Box(c, new Vector3(0.3f, 0.14f, 0.36f), binM, 1f, false);
            Kit.Box(c + new Vector3(0.152f, 0.02f, 0), new Vector3(0.004f, 0.04f, 0.16f), AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.5f), 1f, false);
            Kit.Readout(c + new Vector3(0.156f, 0.02f, 0), 90, 0.15f, 0.035f, new Color(0.1f, 0.1f, 0.1f), 40).Text = labels[i];
        }
        var bag = AnnexMesh.Solid(new Color(0.55f, 0.58f, 0.62f), 0.3f, 0.6f);
        for (int i = 0; i < 3; i++) Kit.Box(shelf + new Vector3(-0.05f, 0.325f + 0.42f * (i == 2 ? 2 : 1) + 0.002f * i, 0.55f - i * 0.12f), new Vector3(0.22f, 0.012f, 0.16f), bag, 1f, false, null, 8 * i);
        WallMount(Kit.Plate("EXTERNAL MEDIA\nLOG EVERY DRIVE OUT", shelf + new Vector3(-0.296f, 1.95f, 0), 90, 0.34f, AnnexPlates.Style.Steel), "062 media");
    }

    /// <summary>One quarantined workstation: CRT, keyboard and tower on the desk, its plugs pulled and taped, a red
    /// DO NOT POWER ON tag on the screen.</summary>
    void BuildWorkstation(Vector3 at, int i)
    {
        Put(r => AnnexModels9.Crt062(r, true), at + new Vector3(0.12f, 0.79f, 0.12f));
        Put(AnnexModels9.Keyboard062, at + new Vector3(0.12f, 0.79f, -0.22f), i * 4 - 4);
        Put(AnnexModels9.Tower062, at + new Vector3(-0.32f, 0.79f, 0.1f));
        var red = AnnexMesh.Solid(new Color(0.8f, 0.1f, 0.08f), 0.6f);
        // the tag taped to the glass (screen face at z -0.068): a red card standing 4 mm off it, the words 2 mm off the card
        Kit.Box(at + new Vector3(0.12f, 0.92f, -0.074f), new Vector3(0.12f, 0.07f, 0.004f), red, 1f, false);
        var tag = new Label3D { Text = "DO NOT\nPOWER ON", Position = at + new Vector3(0.12f, 0.92f, -0.0785f), Rotation = new Vector3(0, Mathf.Pi, 0), PixelSize = 0.0005f, FontSize = 48, Modulate = new Color(1, 1, 1), Shaded = false, OutlineSize = 0, AlphaCut = Label3D.AlphaCutMode.Discard };
        if (AnnexPlates.Digital is { } f) tag.Font = f;
        Root.AddChild(tag);
        // the pulled plugs, lying on the desk with tape round them
        var cord = AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.6f);
        AnnexMesh.Tube(Root, new[] { at + new Vector3(-0.3f, 0.8f, 0.32f), at + new Vector3(-0.45f, 0.8f, 0.05f), at + new Vector3(-0.38f, 0.8f, -0.15f) }, _ => 0.005f, cord, 10, 5);
        Kit.Box(at + new Vector3(-0.38f, 0.805f, -0.17f), new Vector3(0.05f, 0.02f, 0.06f), cord, 1f, false);
        Kit.Box(at + new Vector3(-0.38f, 0.807f, -0.15f), new Vector3(0.056f, 0.024f, 0.02f), AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.1f), 0.8f), 1f, false);
    }

    /// <summary>The quarantine barrier: stanchion posts with yellow-and-black tape strung between them.</summary>
    void BuildBarrier(float hw)
    {
        var steel = AnnexMesh.Solid(new Color(0.7f, 0.71f, 0.73f), 0.3f, 0.85f);
        var tape = AnnexMesh.Tex("hazard.png", 1f, 0.8f, 0, null);
        float z = Depth - 2.15f;
        float[] xs = { -hw + 0.3f, -hw + 2.3f, -hw + 4.4f };
        foreach (float x in xs)
        {
            var p = new Vector3(x, 0, z);
            AnnexMesh.Cyl(Root, p + new Vector3(0, 0.02f, 0), 0.17f, 0.04f, AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f), null, 24, 0.15f);
            AnnexMesh.Cyl(Root, p + new Vector3(0, 0.5f, 0), 0.025f, 0.92f, steel, null, 12);
            AnnexMesh.Cyl(Root, p + new Vector3(0, 0.98f, 0), 0.04f, 0.06f, steel, null, 12);
            Kit.Collider(p + new Vector3(0, 0.5f, 0), new Vector3(0.15f, 1f, 0.15f));
        }
        for (int k = 0; k < xs.Length - 1; k++)
        {
            float len = xs[k + 1] - xs[k] - 0.1f;
            Kit.Box(new Vector3((xs[k] + xs[k + 1]) / 2, 0.93f, z), new Vector3(len, 0.05f, 0.004f), tape, 1f, false);
        }
    }

    /// <summary>The room's own fittings: a cable tray along the ceiling with its hangers, a CO2 extinguisher by the
    /// airlock, a wall clock, a particle counter on its tripod, a gowning log on a clipboard.</summary>
    void BuildRoomFittings(float hw, StandardMaterial3D steel)
    {
        var tray = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.4f, 0.7f);
        float tx = -1.2f, ty = H - 0.32f, z0 = LockZ + 0.4f, z1 = Depth - 0.3f;
        Kit.Box(new Vector3(tx, ty, (z0 + z1) / 2), new Vector3(0.3f, 0.01f, z1 - z0), tray, 1f, false);
        foreach (int sx in new[] { -1, 1 }) Kit.Box(new Vector3(tx + sx * 0.15f, ty + 0.035f, (z0 + z1) / 2), new Vector3(0.01f, 0.07f, z1 - z0), tray, 1f, false);
        for (float z = z0 + 0.4f; z < z1; z += 1.6f)
        {
            foreach (int sx in new[] { -1, 1 }) Kit.Box(new Vector3(tx + sx * 0.13f, (ty + H) / 2, z), new Vector3(0.012f, H - ty, 0.012f), steel, 1f, false);
            Kit.Box(new Vector3(tx, ty - 0.02f, z), new Vector3(0.32f, 0.03f, 0.03f), steel, 1f, false);
        }
        var cm = new[] { AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.7f), AnnexMesh.Solid(new Color(0.15f, 0.25f, 0.55f), 0.7f), AnnexMesh.Solid(new Color(0.55f, 0.55f, 0.5f), 0.7f) };
        for (int k = 0; k < 3; k++)
            AnnexMesh.Tube(Root, new[] { new Vector3(tx - 0.08f + k * 0.08f, ty + 0.025f, z0 + 0.1f), new Vector3(tx - 0.06f + k * 0.07f, ty + 0.025f, (z0 + z1) / 2), new Vector3(tx - 0.08f + k * 0.08f, ty + 0.025f, z1 - 0.1f) }, _ => 0.018f, cm[k], 12, 8);
        // the drop down to the bench
        AnnexMesh.Tube(Root, new[] { new Vector3(tx + 0.05f, ty + 0.03f, BenchAt.Z + 0.3f), new Vector3(tx + 0.3f, ty - 0.1f, BenchAt.Z + 0.35f), new Vector3(BenchAt.X - 0.5f, 1.8f, BenchAt.Z + 0.36f), new Vector3(BenchAt.X - 0.6f, 1.25f, BenchAt.Z + 0.38f) }, _ => 0.018f, cm[0], 16, 8);
        Model("extinguisher", new Vector3(-hw + 0.25f, 0, LockZ + 0.9f), -90);
        // the clock over the back wall
        var clock = new Vector3(0.6f, 2.35f, Depth - 0.03f);
        AnnexMesh.Cyl(Root, clock, 0.16f, 0.05f, AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.12f), 0.5f), new Vector3(90, 0, 0), 32);
        AnnexMesh.Cyl(Root, clock + new Vector3(0, 0, -0.027f), 0.145f, 0.004f, AnnexMesh.Solid(new Color(0.95f, 0.95f, 0.93f), 0.4f), new Vector3(90, 0, 0), 32);
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12;
            AnnexMesh.Box(Root, clock + new Vector3(Mathf.Sin(a) * 0.125f, Mathf.Cos(a) * 0.125f, -0.031f), new Vector3(0.008f, 0.02f, 0.003f), AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f), new Vector3(0, 0, -Mathf.RadToDeg(a)));
        }
        AnnexMesh.Box(Root, clock + new Vector3(0.03f, 0.02f, -0.034f), new Vector3(0.008f, 0.08f, 0.003f), AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.5f), new Vector3(0, 0, -60));
        AnnexMesh.Box(Root, clock + new Vector3(-0.04f, -0.03f, -0.037f), new Vector3(0.005f, 0.11f, 0.003f), AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.5f), new Vector3(0, 0, 125));
        // a particle counter on a tripod, its inlet funnel up
        var pc = new Vector3(-3.2f, 0, 9.7f);
        var blk = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.Tau / 3;
            AnnexMesh.Tube(Root, new[] { pc + new Vector3(0, 1.0f, 0), pc + new Vector3(Mathf.Cos(a) * 0.35f, 0.01f, Mathf.Sin(a) * 0.35f) }, _ => 0.011f, blk, 4, 6);
        }
        AnnexMesh.Cyl(Root, pc + new Vector3(0, 1.08f, 0), 0.02f, 0.18f, steel, null, 10);
        Kit.Box(pc + new Vector3(0, 1.25f, 0), new Vector3(0.24f, 0.16f, 0.3f), AnnexMesh.Solid(new Color(0.85f, 0.86f, 0.84f), 0.6f), 1f, false, null, 30);
        AnnexMesh.Cyl(Root, pc + new Vector3(0, 1.37f, 0), 0.03f, 0.08f, steel, null, 16, 0.045f);
        var rd = Kit.Readout(pc + new Vector3(-0.077f, 1.27f, -0.133f), 210, 0.14f, 0.07f, new Color(0.4f, 1f, 0.5f), 40);
        rd.Text = "0.5um  12/ft3\nISO 5  OK";
        Kit.Box(pc + new Vector3(-0.075f, 1.27f, -0.13f), new Vector3(0.16f, 0.09f, 0.004f), AnnexMesh.Solid(new Color(0.03f, 0.05f, 0.04f), 0.3f), 1f, false, null, 30);
        Kit.Collider(pc + new Vector3(0, 0.65f, 0), new Vector3(0.5f, 1.3f, 0.5f));
        // the gowning log: a clipboard on the wall by the inner door
        Kit.Box(new Vector3(1.2f, 1.4f, LockZ + WallT / 2 + 0.008f), new Vector3(0.24f, 0.32f, 0.012f), AnnexMesh.Solid(new Color(0.5f, 0.35f, 0.2f), 0.7f), 1f, false);
        Kit.Box(new Vector3(1.2f, 1.38f, LockZ + WallT / 2 + 0.016f), new Vector3(0.21f, 0.27f, 0.003f), AnnexMesh.Solid(new Color(0.95f, 0.95f, 0.92f), 0.8f), 1f, false);
        Kit.Box(new Vector3(1.2f, 1.54f, LockZ + WallT / 2 + 0.02f), new Vector3(0.1f, 0.03f, 0.012f), steel, 1f, false);
        for (int i = 0; i < 7; i++) Kit.Box(new Vector3(1.19f, 1.47f - i * 0.03f, LockZ + WallT / 2 + 0.0185f), new Vector3(0.16f - (i % 3) * 0.02f, 0.003f, 0.001f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.3f), 0.8f), 1f, false);
    }

    void Swipe()
    {
        var held = Inv.SelectedItem;
        int lvl = held?.Data.TempName is { } t && t.StartsWith("key") && int.TryParse(t[3..], out int n) ? n : -1;
        // a scientist stood by you counts as the second signature
        bool sci = NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.Role == HumanRole.Scientist && h.GlobalPosition.DistanceTo(W(PanelAt)) < 3f);
        if (lvl < 3) { Say("TWO-PERSON RULE. Swipe a Level 3 (or higher) keycard, held in hand." + (sci ? "" : " A second Level 3 swipe is needed after it."), 5); return; }
        if (_swipe1 == null)
        {
            _swipe1 = held;
            if (sci) { Arm(); return; }
            Say("The first light goes green. A second, different Level 3 card is needed.", 4);
            return;
        }
        if (held == _swipe1) { Say("That card has already been swiped. The rule needs a second person's.", 4); return; }
        Arm();
    }

    void Arm() { _armed = true; Sound("SFX\\Interact\\KeycardUse1.ogg", PanelAt + Vector3.Up, 5); Say("Both lights green. The bench interlock releases.", 4); }

    void StartGen()
    {
        _genOn = true;
        _genLoop = Loop("SFX\\Ambient\\Room ambience\\fuelpump.ogg", GenAt + Vector3.Up, 18, -2);
        Sound("SFX\\General\\GeneratorOn.ogg", GenAt + Vector3.Up, 14);
        Say("You prime the generator and haul on the cord. It coughs, then roars. Anyone nearby will hear it.", 5);
    }

    void ClickPc()
    {
        if (_virusT >= 0) { KillPower("You pop the case latch. The screen dies instantly - it only runs sealed."); return; }
        if (!_armed) { Say("The bench interlock is locked. Testing needs two Level 3 signatures.", 4); return; }
        if (!_genOn) { Say("It's on independent power only - and the generator isn't running.", 4); return; }
        if (_booted) { ShowOs(); return; }
        Boot();
    }

    void Boot()
    {
        _booted = true;
        int r = Rand(1, 100);
        _os = r <= 15 ? Os.Bank : r <= 30 ? Os.Hymns : r <= 45 ? Os.Space : r <= 60 ? Os.Akkadian : r <= 74 ? Os.Voynich : r <= 86 ? Os.Site : Os.Virus;
        if (_forced != Os.None) { _os = _forced; _forced = Os.None; }
        if (Log) GD.Print($"[062] boot -> {_os}");
        Sound("SFX\\Interact\\Button2.ogg", BenchAt + Vector3.Up, 4);
        if (_os == Os.Hymns) _hymn = Loop("SFX\\Music\\HaveMercyOnMe(Choir).ogg", BenchAt + Vector3.Up, 12, -6);
        if (_os == Os.Virus) { _virusT = 70 * 10; _screenText.Modulate = new Color(1, 0.3f, 0.3f); }
        _screenText.Text = ScreenText();
        ShowOs();
    }

    string ScreenText() => _os switch
    {
        Os.Bank => "Windows XP\nCrèdit Mutuel...\nREGISTRES 1963-1987",
        Os.Hymns => "Debian GNU/Linux\nCANTICA - 1,412 TITULI",
        Os.Space => "SOLARIS 2.x\nORBITA VIAGENS\nBILHETES A VENDA",
        Os.Akkadian => "𒀭𒈗 𒆠 𒋗𒁺\n𒂊𒁍𒉡 𒅖𒄿",
        Os.Voynich => "⸙ ⁘ ⊶ ⌇ ⊷ ⸙\n⌇ ⊶⊶ ⸙ ⁘",
        Os.Site => "FOUNDATION WORKSTATION\nSITE-███ / LOCATION DATA",
        Os.Virus => "!!! informatio libera est !!!\n!!! informatio libera est !!!\n!!! INFOMATION IS FREEDOM !!!",
        _ => "",
    };

    void ShowOs()
    {
        bool blank = Inv.Slots.Any(i => i?.Data.TempName == "drive062");
        string body = _os switch
        {
            Os.Bank => "Windows XP, in Catalan. Financial records of a French bank, May 1963 to April 1987. None of the figures match the bank's own.",
            Os.Hymns => "Debian, in Latin. A library of choral music - hymns nobody has ever heard. One is playing.",
            Os.Space => "A Solaris variant, in Portuguese. Glossy brochures selling seats to orbit, from a spaceflight company that doesn't exist.",
            Os.Akkadian => "OS X, in cuneiform. Ritual texts. One tablet-scan is captioned in a researcher's English gloss.",
            Os.Voynich => "Something like OS/2, in a script like the Voynich Manuscript. Unreadable - but someone would want it.",
            Os.Site => "A standard Foundation workstation. Its location data points to a Site that does not exist - yet the floor plans look very familiar.",
            Os.Virus => "Text floods the screen. The drive light hammers. Pull the plug or open the case - NOW.",
            _ => "",
        };
        var opts = _os == Os.Virus ? new[] { "Pop the case latch", "Do nothing" } : new[] { blank ? "Copy it to a blank drive" : "Copy it (needs a blank external drive)", "Shut it down" };
        A.Ui.ShowDialog("SCP-062", body, opts, i =>
        {
            if (_os == Os.Virus) { if (i == 0) KillPower("You pop the case latch. The screen dies instantly - it only runs sealed."); return; }
            if (i == 0) Copy();
            else if (i == 1) KillPower("You shut it down. Next boot, it will be something else entirely.");
        });
        if (_os == Os.Akkadian && !_hintGiven) { _hintGiven = true; Doc("SCP-062 Printout (Akkadian gloss)", Hint(), BenchAt + new Vector3(-0.75f, 0.92f, -0.2f)); }
    }
    bool _hintGiven;
    Os _forced;

    string Hint()
    {
        string[] hints =
        {
            "\"The stone watcher moves only while the eye is closed. Two who keep watch by turns may pass it.\" [SCP-173]",
            "\"The old man of the corroded halls is drawn to a scream of agony. Offer him one, and he goes below.\" [SCP-106: the femur breaker]",
            "\"Do not look upon the weeping one's face, not even in a picture.\" [SCP-096]",
            "\"The doctor fears the purple flower of the field.\" [SCP-049: lavender]",
            "\"The blind hounds of the deep halls hunt by the voice. Walk softly and speak not.\" [SCP-939]",
            "\"Water and the breath that smothers flame will undo the burning bones.\" [SCP-060-Alpha]",
            "\"The snail that eats all things sleeps when the air is dry as dust.\" [SCP-075: desiccant]",
        };
        return "A printout of the screen, with a researcher's pencilled gloss under the cuneiform:\n\n" + hints[Rng.Next(hints.Length)];
    }

    void Copy()
    {
        var blank = Inv.Slots.FirstOrDefault(i => i?.Data.TempName == "drive062");
        if (blank == null) { Say("Data from SCP-062 must go on external media. There are blank drives on the shelf.", 4); return; }
        Inv.RemoveItem(blank);
        string name = _os switch { Os.Site => "062 Data Drive (Site ███)", Os.Voynich => "062 Data Drive (Voynich)", Os.Akkadian => "062 Data Drive (Akkadian)", _ => "062 Data Drive" };
        Inv.PickItem(Item(name, _os == Os.Site ? "drive062site" : "drive062data", PlayerLocal + Vector3.Up));
        Say(_os == Os.Site ? "The copy finishes. A drive full of floor plans for a Site that doesn't exist. Plug it into an S-NAV?" : "The copy finishes. The drive is warm in your hand.", 5);
    }

    void KillPower(string msg)
    {
        _booted = false; _os = Os.None; _virusT = -1;
        _screenText.Text = ""; _screenText.Modulate = Colors.White;
        _hymn?.QueueFree(); _hymn = null;
        Say(msg, 5);
    }

    public override void Tick(float ft)
    {
        if (_genOn && (_genNoiseT -= ft) <= 0) { _genNoiseT = 70 * 3; NpcHuman.Noise(W(GenAt), 30); }
        if (_virusT >= 0)
        {
            Player.LightBlink = Mathf.Max(Player.LightBlink, 0.15f);
            if ((_virusT -= ft) < 0)
            {
                // too late: it's out, into the zone's door controls
                _booted = false; _os = Os.None; _screenText.Text = "";
                _jamUntil = Time.GetTicksMsec() + 1000 * 180;
                var here = W(BenchAt);
                Electronics.Jams.Add(d => Time.GetTicksMsec() < _jamUntil && d.GlobalPosition.DistanceTo(here) < 70 && (d.GetInstanceId() % 3) == 0);
                Say("The screen goes black on its own. Somewhere down the corridor a door slams and won't open again. It got out.", 7);
                if (Log) GD.Print("[062] virus escaped: zone doors jam for 3 min");
            }
        }
        if (Time.GetTicksMsec() < _jamUntil && Rng.Next(400) == 0) Player.LightBlink = Mathf.Max(Player.LightBlink, 0.6f);
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "drive062site") return false;
        var nav = Inv.Slots.FirstOrDefault(i => i?.Data.TempName == "nav");
        if (nav == null) { Say("Floor plans for Site-███. It needs something to read it on - an S-NAV would do.", 4); return true; }
        if (nav.Data.Template.Name == "S-NAV Navigator Ultimate") { Say("Your S-NAV already shows every room.", 3); return true; }
        Inv.RemoveItem(nav); Inv.RemoveItem(item);
        Inv.PickItem(Item("S-NAV Navigator Ultimate", "nav", PlayerLocal + Vector3.Up));
        Say("You plug the drive into the S-NAV. It loads the plans... Site-███ is this facility. Every room appears on the screen.", 6);
        return true;
    }

    public override string Describe() => $"gen {_genOn} armed {_armed} booted {_booted} os {_os} virus {_virusT / 70:0.0} jam {(Time.GetTicksMsec() < _jamUntil)}";

    public override void Test(string arg)
    {
        _genOn = true; _armed = true;
        switch (arg)
        {
            case "virus": _forced = Os.Virus; Boot(); break;
            case "site": _forced = Os.Site; Boot(); Inv.PickItem(Item("Blank External Drive", "drive062", PlayerLocal + Vector3.Up)); Copy(); Inv.PickItem(Item("S-NAV 300 Navigator", "nav", PlayerLocal + Vector3.Up)); UseItem(Inv.Slots.First(i => i?.Data.TempName == "drive062site")!); break;
            case "hymns": _forced = Os.Hymns; Boot(); break;
            case "boot": Player.Teleport(W(BenchAt + new Vector3(0, 1.4f, -1.2f)), Mathf.DegToRad(RootYawDeg + 180)); Boot(); break;
        }
        GD.Print($"[062] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-062

Object Class: Euclid

Special Containment Procedures: SCP-062 is to be kept in its containment cell under clean-room conditions. Any experimentation requires prior permission from at least two (2) Level 3 personnel. Experiments are to use independent power sources only. SCP-062 is never to be attached to an external network. All data extracted from it is to be stored on external nonvolatile media until analysed.

Description: SCP-062 is an unbranded personal desktop computer in an aluminium case of unknown manufacture, approximately 24 kg. The words ""infomation is freedom"" are scratched into the casing near the back. The case is empty but for a blank circuit board where the motherboard would be. SCP-062 will not run unless the case is completely sealed; opening it while running shuts it down immediately.

SCP-062 operates as a normal desktop computer, but its performance, operating system, stored data and language differ on every activation.";

    const string Addendum = @"Addendum 062-001: List of Notable Activation Results

- Windows XP, Catalan. Financial records of a French bank (May 1963 - April 1987) conflicting with the bank's own.
- Debian Linux, Latin. Over a thousand choral songs and hymns, several hundred never performed.
- Solaris variant, Portuguese. Marketing material for a commercial spaceflight corporation that does not exist.
- Unknown OS resembling OS/2, in a language resembling the Voynich Manuscript. Decipherment ongoing.
- French. A standard Foundation workstation; location data points to Site-███, which does not exist.
- Apple OS X, Akkadian cuneiform. Religious texts; ritual and ceremonial procedures.
- INCIDENT: a virus compromised three workstations and one file server before SCP-062 was forcibly shut down. The affected workstations are isolated in the cell pending investigation.";
}
