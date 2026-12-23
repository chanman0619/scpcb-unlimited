using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-047 "Microbial Mutagen" (Erku). HCZ P3 biohazard lab 047b behind a biometric door: storage locker 047a with the
/// hermetic box, quarantine suite q047 to the side, the incinerator, an emptied antibiotics cabinet, CCTV.
/// The breach cracked the box: the gas creeps out through the lab, slowly. In it, open wounds (or handling a contaminated
/// body) risk infection unless you wear a hazmat suit - 047-A (a rash that worsens and stops wounds healing) or 047-C (a
/// cough: noisy, and coughing NPCs pass it on). Slower than SCP-008; first aid does nothing. SCP-500 cures it, or 90
/// seconds sealed in q047. An infection triggers Protocol "Yersinia": the lab seals and a hazmat team comes in to burn the
/// contamination - you included. Burning the lab's dead in the incinerator thins the gas. Rarely, a Clostridium strain.
/// </summary>
public sealed class Scp047 : AnnexModule
{
    public override string Number => "047";
    public override string Title => "Microbial Mutagen";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 14f;
    public override float Depth => 16f;
    public override int EntranceKey => 5;   // entry to 047b needs the project manager plus an O5 clearance: Level 5

    const float H = 3.2f;
    const float AirlockZ = 4.0f;            // airlock z 0..4, lab beyond
    const float QX = 3.4f;                  // quarantine suite x > 3.4, z 9..16
    static readonly Vector3 BoxAt = new(-4.6f, 0, 13.6f);
    static readonly Vector3 Furnace = new(-6.3f, 0, 7.4f);
    static readonly Vector3 MonitorDesk = new(3.6f, 0, AirlockZ - 0.15f - 0.35f);   // the wall desk on the airlock side of the lab wall

    enum Strain { None, A, C, Clostridium }
    Strain _strain;
    float _sev, _gasR = 2.5f, _riskT, _coughT, _quarT, _yersinia, _sweepT;
    readonly Dictionary<NpcHuman, float> _npcSick = new();
    readonly List<NpcHuman> _bodies = new();
    DoorNode _inner = null!, _quarDoor = null!;
    bool _sealed;
    Label3D _panel = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.0f, 0, 6.2f), BoxAt + new Vector3(0, 0.9f, 0));

    public override void Build()
    {
        AnnexEffects.Contagions.Add(new("047", AnnexEffects.Colour047, () => _strain == Strain.None ? 0 : _sev > 50 ? 1 : 0.3f, () => _strain == Strain.None ? 0 : Mathf.Clamp(_sev / 100f, 0, 1)));   // the biohazard debuff
        float hw = Width / 2;
        var white = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), white, AnnexKit.Mat("ceiling.jpg"), H);
        // the airlock, biometric inner door
        Partition(new Vector3(-hw, 0, AirlockZ), new Vector3(hw, 0, AirlockZ), H, white, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _inner = Door(new Vector3(0, 0, AirlockZ), 0, keycard: 5);
        Kit.Plate("P3 BIOHAZARD LAB 047b\nBIOMETRIC ENTRY - ALL ENTRIES LOGGED", new Vector3(-1.6f, 1.8f, AirlockZ - WallT / 2 - 0.004f), 180, 0.8f, AnnexPlates.Style.Danger);
        Model("locker", new Vector3(-hw + 0.3f, 0, 1.6f), -90, true);
        Item("Hazmat Suit", "hazmatsuit", new Vector3(-hw + 0.9f, 0.02f, 2.6f));
        // the quarantine suite
        Partition(new Vector3(QX, 0, 9f), new Vector3(QX, 0, Depth), H, white, new AnnexKit.Hole(1.0f, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(3.6f, 2.0f, 1.0f, 2.1f, true));
        Partition(new Vector3(QX, 0, 9f), new Vector3(hw, 0, 9f), H, white);
        _quarDoor = Door(new Vector3(QX, 0, 9f + 1.0f + Annex.DoorHoleW / 2), 90);
        _quarDoor.Vertical = true;   // the cell door inside the lab is an up/down shutter (user 2026-12-13)
        Model("bed", new Vector3(5.5f, 0, 14.6f), 180, true);
        Kit.Plate("QUARANTINE SUITE q047", new Vector3(QX - 0.12f, 2.4f, 12.4f), -90, 0.55f, AnnexPlates.Style.Steel);
        _panel = Kit.Readout(new Vector3(QX + 0.12f, 1.6f, 12.6f), 90, 0.5f, 0.3f, new Color(0.5f, 1f, 0.6f), 22);
        Kit.Light(new Vector3(5.2f, H - 0.15f, 12.5f), new Color(0.9f, 1f, 0.95f), 0.7f, 6);
        // the lab
        Kit.Light(new Vector3(-1.5f, H - 0.15f, 9f), new Color(0.95f, 1f, 1f), 1.0f, 10);
        Kit.Light(new Vector3(0, H - 0.15f, 2f), new Color(1f, 0.95f, 0.9f), 0.7f, 6);
        var steel = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.64f), 0.45f, 0.6f);
        foreach (float z in new[] { 6.5f, 9.5f }) Kit.Box(new Vector3(0, 0.45f, z), new Vector3(3.2f, 0.9f, 0.8f), steel, 1f, true);   // lab benches
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(0.0f, 0.93f, 6.5f), 180, 1f, false);
        // storage locker 047a and the box in it, its seal split
        Kit.Box(new Vector3(BoxAt.X, 1.1f, BoxAt.Z + 0.75f), new Vector3(1.6f, 2.2f, 0.08f), steel, 1f, true);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(BoxAt.X + s * 0.8f, 1.09f, BoxAt.Z + 0.25f), new Vector3(0.08f, 2.18f, 1.0f), steel, 1f, true);
        Kit.Box(new Vector3(BoxAt.X, 0.25f, BoxAt.Z + 0.2f), new Vector3(1.5f, 0.5f, 0.9f), steel, 1f, true);
        BuildLocker(steel);
        Model("box047", BoxAt + new Vector3(0, 0.5f, 0.2f), 0, false);
        Kit.Plate("LOCKER 047a", new Vector3(BoxAt.X, 2.0f, BoxAt.Z + 0.7f), 180, 0.45f, AnnexPlates.Style.Steel);
        // the lab camera, on the ceiling in the corner by the shutter, watching the locker; its feed on the wall desk in the airlock
        CamFeed(new Vector3(hw - 0.35f, H + CamFlush, AirlockZ + WallT / 2 + 0.35f), 130, 25, 25, MonitorDesk + new Vector3(0, 0.785f, 0.05f), 180);   // screen toward the airlock, not the wall
        // the incinerator
        Kit.Box(Furnace + new Vector3(0, 1.0f, 0), new Vector3(1.0f, 2.0f, 1.6f), AnnexMesh.Solid(new Color(0.25f, 0.24f, 0.22f), 0.6f, 0.6f), 1f, true);
        Kit.Box(Furnace + new Vector3(0.51f, 0.9f, 0), new Vector3(0.02f, 0.7f, 0.9f), AnnexMesh.Solid(new Color(0.1f, 0.08f, 0.07f), 0.5f, 0.6f), 1f, false);
        Kit.Plate("INCINERATOR\nCONTAMINATED MATERIAL ONLY", Furnace + new Vector3(0.52f, 1.65f, 0), 90, 0.5f, AnnexPlates.Style.Danger);
        // the antibiotics cabinet - empty, the door hanging
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(1.6f, 0, Depth - 0.4f), 0, 1f, true);
        Click(new Vector3(1.6f, 1.0f, Depth - 0.6f), 1.4f, () => Say("The antibiotics cabinet. Every shelf bare - someone emptied it in a hurry. A note: 'USELESS AGAINST 047. DON'T BOTHER.'", 5));
        // the lab's dead, from the first bloom
        _bodies.Add(Corpse(NpcHuman.Kind.Clerk, new Vector3(-2.2f, 0, 11.6f), 40, "Dr. Lyle"));
        _bodies.Add(Corpse(NpcHuman.Kind.Clerk, new Vector3(1.4f, 0, 12.8f), -70, "Dr. Ochoa"));
        foreach (var b in _bodies) { var bb = b; Click(bb, 1.5f, () => Handle(bb), () => GodotObject.IsInstanceValid(bb) && bb.Visible); }
        BuildAirlock(hw);
        BuildLab(hw, steel);
        Doc("Document SCP-047", DocText, new Vector3(-0.6f, 0.96f, 9.4f));
        Item("SCP-500-01", "scp500", new Vector3(0.8f, 0.96f, 9.6f));   // Keter biohazard chambers keep an SCP-500 pill (user 2026-12-14)
        Doc("Protocol 047-01 'Yersinia'", Yersinia, new Vector3(-0.4f, 0.96f, 6.3f));
    }

    /// <summary>Locker 047a: a tall steel locker, both doors swung wide on their hinges, a shelf of sample vials above the
    /// split box, the door gaskets torn where the breach tore them.</summary>
    void BuildLocker(Material steel)
    {
        var dark = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.22f), 0.5f, 0.5f);
        var rubber = AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.9f);
        Kit.Box(new Vector3(BoxAt.X, 2.21f, BoxAt.Z + 0.24f), new Vector3(1.68f, 0.06f, 1.06f), steel, 1f, true);   // top
        Kit.Box(new Vector3(BoxAt.X, 1.5f, BoxAt.Z + 0.25f), new Vector3(1.52f, 0.03f, 0.95f), steel, 1f, true);     // shelf
        float front = BoxAt.Z - 0.25f;
        foreach (int s in new[] { -1, 1 })
        {
            // the door, hinged at the front edge of its side and swung 110 degrees open
            var hinge = new Vector3(BoxAt.X + s * 0.8f, 0, front - 0.03f);
            float th = Mathf.DegToRad(110);
            var dir = new Vector3(-s * Mathf.Cos(th), 0, -Mathf.Sin(th));
            float yaw = s * -110 * -1;
            var c = hinge + dir * 0.4f;
            Kit.Box(c + new Vector3(0, 1.1f, 0), new Vector3(0.8f, 2.16f, 0.035f), steel, 1f, true, null, s < 0 ? 110 : -110);
            Kit.Box(c + new Vector3(0, 1.1f, 0) + new Vector3(dir.Z, 0, -dir.X) * -s * 0.022f, new Vector3(0.74f, 2.1f, 0.01f), rubber, 1f, false, null, s < 0 ? 110 : -110);   // gasket on the inside face
            Kit.Box(hinge + dir * 0.7f + new Vector3(0, 1.05f, 0) + new Vector3(dir.Z, 0, -dir.X) * s * 0.04f, new Vector3(0.04f, 0.25f, 0.04f), dark, 1f, false, null, s < 0 ? 110 : -110);   // handle
            for (int k = 0; k < 3; k++) Kit.Cylinder(hinge + new Vector3(0, 0.3f + k * 0.8f, 0), 0.02f, 0.12f, dark, false);   // hinge knuckles
            _ = yaw;
        }
        // sample vials on the shelf, a couple knocked over, and the torn seal hanging from the box lid
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.9f, 0.85f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        var culture = AnnexMesh.Solid(new Color(0.55f, 0.6f, 0.3f), 0.6f);
        Kit.Box(new Vector3(BoxAt.X - 0.3f, 1.55f, BoxAt.Z + 0.3f), new Vector3(0.5f, 0.07f, 0.18f), AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.82f), 0.6f), 1f, false);   // rack
        for (int k = 0; k < 6; k++)
        {
            var at = new Vector3(BoxAt.X - 0.5f + k * 0.08f, 1.63f, BoxAt.Z + 0.3f);
            if (k == 4) { Kit.Cylinder(new Vector3(at.X + 0.3f, 1.53f, at.Z - 0.15f), 0.014f, 0.1f, glass, false).RotationDegrees = new Vector3(0, 30, 90); continue; }
            Kit.Cylinder(at, 0.014f, 0.12f, glass, false);
            Kit.Cylinder(at + new Vector3(0, -0.03f, 0), 0.011f, 0.05f, culture, false);
        }
        AnnexMesh.Tube(Root, new[] { BoxAt + new Vector3(0.24f, 1.0f, -0.05f), BoxAt + new Vector3(0.3f, 0.85f, -0.1f), BoxAt + new Vector3(0.28f, 0.6f, -0.12f) }, _ => 0.008f, rubber, 8, 5);
        // hazard hatching on the floor in front of it
        var yel = AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.1f), 0.7f);
        for (int k = 0; k < 8; k++) Kit.Box(new Vector3(BoxAt.X - 0.85f + k * 0.24f, 0.004f, front - 0.55f), new Vector3(0.1f, 0.008f, 0.75f), yel, 1f, false, null, 30);
    }

    /// <summary>The airlock: decon spray heads, the status lamp over the shutter, a suit bench, and the CCTV desk bracketed
    /// to the lab wall with the camera's monitor on it.</summary>
    void BuildAirlock(float hw)
    {
        var steel = AnnexMesh.Solid(new Color(0.62f, 0.64f, 0.65f), 0.45f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.18f, 0.18f, 0.19f), 0.5f, 0.5f);
        float wz = AirlockZ - WallT / 2;
        // the wall desk: a laminate top on two steel brackets screwed to the wall, a modesty panel, no legs
        var top = AnnexKit.Mat("wood.jpg");
        Kit.Box(MonitorDesk + new Vector3(0, 0.76f, 0), new Vector3(1.3f, 0.04f, 0.7f), top, 1f, true);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(MonitorDesk + new Vector3(s * 0.55f, 0.6f, 0.33f), new Vector3(0.04f, 0.3f, 0.04f), steel, 1f, false);   // wall plate
            Kit.Box(MonitorDesk + new Vector3(s * 0.55f, 0.72f, 0.05f), new Vector3(0.03f, 0.04f, 0.55f), steel, 1f, false); // arm
            Kit.Box(MonitorDesk + new Vector3(s * 0.55f, 0.6f, 0.12f), new Vector3(0.03f, 0.03f, 0.46f), steel, 1f, false, null, 0).RotationDegrees = new Vector3(-28, 0, 0);   // strut
        }
        Kit.Box(MonitorDesk + new Vector3(0, 0.6f, 0.32f), new Vector3(1.04f, 0.28f, 0.02f), dark, 1f, false);
        Kit.Plate("LAB 047b CCTV", new Vector3(MonitorDesk.X, 1.55f, wz - 0.004f), 180, 0.4f, AnnexPlates.Style.Steel);
        Kit.Box(MonitorDesk + new Vector3(-0.42f, 0.79f, -0.1f), new Vector3(0.3f, 0.02f, 0.22f), AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.8f), 0.9f), 1f, false, null, 8);   // the entry log
        Kit.Box(MonitorDesk + new Vector3(0.1f, 0.785f, -0.2f), new Vector3(0.42f, 0.02f, 0.14f), dark, 1f, false);   // keyboard
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", MonitorDesk + new Vector3(0, 0, -0.75f), 180, 1f, true);
        // decon spray heads along the airlock ceiling, the lamp over the shutter
        for (float x = -2f; x <= 2.01f; x += 2f)
            foreach (float z in new[] { 1.2f, 2.8f })
            {
                Kit.Cylinder(new Vector3(x, H - 0.05f, z), 0.06f, 0.1f, steel, false);
                Kit.Cylinder(new Vector3(x, H - 0.12f, z), 0.035f, 0.05f, dark, false);
            }
        Kit.Box(new Vector3(0, Annex.DoorHoleH + 0.25f, wz - 0.06f), new Vector3(0.3f, 0.12f, 0.1f), dark, 1f, false);
        Kit.Box(new Vector3(-0.07f, Annex.DoorHoleH + 0.25f, wz - 0.112f), new Vector3(0.1f, 0.08f, 0.01f), AnnexMesh.Solid(new Color(1f, 0.15f, 0.1f), 0.4f, 0, 2f), 1f, false);
        Kit.Box(new Vector3(0.07f, Annex.DoorHoleH + 0.25f, wz - 0.112f), new Vector3(0.1f, 0.08f, 0.01f), AnnexMesh.Solid(new Color(0.1f, 0.3f, 0.12f), 0.4f), 1f, false);
        // the suit bench by the locker, boot covers and a glove box on it
        Kit.Box(new Vector3(-hw + 0.35f, 0.45f, 3.2f), new Vector3(0.45f, 0.05f, 1.2f), steel, 1f, true);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(-hw + 0.35f, 0.21f, 3.2f + s * 0.5f), new Vector3(0.4f, 0.42f, 0.04f), steel, 1f, false);
        Kit.Box(new Vector3(-hw + 0.35f, 0.53f, 3.5f), new Vector3(0.25f, 0.11f, 0.13f), AnnexMesh.Solid(new Color(0.3f, 0.5f, 0.8f), 0.7f), 1f, false);
        Kit.Plate("HAZMAT SUITS MUST BE WORN\nBEYOND THIS POINT", new Vector3(1.6f, 1.8f, wz - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution);
    }

    /// <summary>The lab: a biosafety cabinet, a microscope, a centrifuge, sample racks, biohazard bins, an eyewash
    /// station; HEPA grilles in the ceiling; the incinerator's flue and control panel.</summary>
    void BuildLab(float hw, Material steel)
    {
        var white = AnnexMesh.Solid(new Color(0.88f, 0.88f, 0.86f), 0.5f);
        var dark = AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f, 0.4f);
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.85f, 0.85f, 0.25f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        var red = AnnexMesh.Solid(new Color(0.75f, 0.1f, 0.08f), 0.6f);
        var yel = AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.1f), 0.6f);
        // bench tops and kick plates on the two lab benches
        foreach (float z in new[] { 6.5f, 9.5f })
        {
            Kit.Box(new Vector3(0, 0.915f, z), new Vector3(3.3f, 0.03f, 0.9f), AnnexMesh.Solid(new Color(0.15f, 0.16f, 0.17f), 0.4f), 1f, true);   // epoxy top
            foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(0, 0.05f, z + s * 0.38f), new Vector3(3.1f, 0.1f, 0.06f), dark, 1f, false);
        }
        // biosafety cabinet on the back bench: a cabinet, a sloped glass sash, a blower housing
        var bsc = new Vector3(0.9f, 0.93f, 9.5f);
        Kit.Box(bsc + new Vector3(0, 0.45f, 0.15f), new Vector3(1.3f, 0.9f, 0.55f), white, 1f, false);
        Kit.Box(bsc + new Vector3(0, 0.08f, -0.2f), new Vector3(1.2f, 0.04f, 0.3f), AnnexMesh.Solid(new Color(0.7f, 0.72f, 0.74f), 0.3f, 0.8f), 1f, false);
        Kit.Box(bsc + new Vector3(0, 0.5f, -0.16f), new Vector3(1.22f, 0.6f, 0.01f), glass, 1f, false).RotationDegrees = new Vector3(-12, 0, 0);
        Kit.Box(bsc + new Vector3(0, 1.0f, 0.12f), new Vector3(1.3f, 0.2f, 0.5f), white, 1f, false);
        Kit.Box(bsc + new Vector3(0, 0.98f, -0.135f), new Vector3(0.8f, 0.1f, 0.01f), AnnexMesh.Solid(new Color(0.2f, 0.9f, 0.3f), 0.4f, 0, 1.5f), 1f, false);
        // microscope and a centrifuge on the front bench
        var mic = new Vector3(-1.0f, 0.93f, 6.5f);
        Kit.Box(mic + new Vector3(0, 0.02f, 0), new Vector3(0.2f, 0.04f, 0.26f), dark, 1f, false);
        Kit.Box(mic + new Vector3(0, 0.17f, 0.09f), new Vector3(0.07f, 0.28f, 0.07f), dark, 1f, false);
        Kit.Box(mic + new Vector3(0, 0.12f, -0.02f), new Vector3(0.14f, 0.015f, 0.12f), dark, 1f, false);
        Kit.Cylinder(mic + new Vector3(0, 0.26f, 0.02f), 0.025f, 0.16f, white, false).RotationDegrees = new Vector3(-35, 0, 0);
        Kit.Cylinder(mic + new Vector3(0, 0.19f, -0.02f), 0.012f, 0.06f, dark, false);
        Kit.Cylinder(new Vector3(1.0f, 0.93f + 0.12f, 6.5f), 0.18f, 0.24f, white, false);
        Kit.Cylinder(new Vector3(1.0f, 0.93f + 0.245f, 6.5f), 0.15f, 0.01f, dark, false);
        // racks of tubes
        for (int k = 0; k < 2; k++)
        {
            var rack = new Vector3(-0.3f + k * 0.5f, 0.97f, 6.75f);
            Kit.Box(rack, new Vector3(0.3f, 0.06f, 0.1f), AnnexMesh.Solid(new Color(0.3f, 0.5f, 0.85f), 0.6f), 1f, false);
            for (int t = 0; t < 6; t++) Kit.Cylinder(rack + new Vector3(-0.12f + t * 0.048f, 0.06f, 0), 0.01f, 0.1f, t % 2 == 0 ? glass : (Material)AnnexMesh.Solid(new Color(0.6f, 0.55f, 0.3f), 0.5f), false);
        }
        // biohazard bins: red with yellow lids
        foreach (var at in new[] { new Vector3(1.9f, 0, 7.2f), new Vector3(-1.9f, 0, 10.2f) })
        {
            Kit.Cylinder(at + new Vector3(0, 0.3f, 0), 0.2f, 0.6f, red, false);
            Kit.Cylinder(at + new Vector3(0, 0.615f, 0), 0.21f, 0.03f, yel, false);
            Kit.Collider(at + new Vector3(0, 0.3f, 0), new Vector3(0.4f, 0.6f, 0.4f));
        }
        // eyewash / emergency shower by the shutter
        var es = new Vector3(-2.4f, 0, AirlockZ + WallT / 2 + 0.25f);
        Kit.Cylinder(es + new Vector3(0, 1.15f, 0), 0.03f, 2.3f, AnnexMesh.Solid(new Color(0.2f, 0.6f, 0.25f), 0.5f, 0.3f), false);
        Kit.Cylinder(es + new Vector3(0, 2.25f, 0.2f), 0.15f, 0.05f, AnnexMesh.Solid(new Color(0.2f, 0.6f, 0.25f), 0.5f, 0.3f), false);
        Kit.Box(es + new Vector3(0, 2.25f, 0.1f), new Vector3(0.04f, 0.04f, 0.2f), AnnexMesh.Solid(new Color(0.2f, 0.6f, 0.25f), 0.5f, 0.3f), 1f, false);
        Kit.Cylinder(es + new Vector3(0, 1.0f, 0.22f), 0.13f, 0.06f, yel, false);
        Kit.Box(es + new Vector3(0, 0.98f, 0.06f), new Vector3(0.04f, 0.04f, 0.14f), AnnexMesh.Solid(new Color(0.2f, 0.6f, 0.25f), 0.5f, 0.3f), 1f, false);   // the bowl's feed arm
        Kit.Box(es + new Vector3(0, 0.01f, 0), new Vector3(0.2f, 0.02f, 0.2f), AnnexMesh.Solid(new Color(0.2f, 0.6f, 0.25f), 0.5f, 0.3f), 1f, false);         // floor flange
        Kit.Plate("EMERGENCY\nSHOWER", es + new Vector3(0.45f, 1.9f, -0.25f + 0.004f), 0, 0.3f, AnnexPlates.Style.Steel);
        // HEPA grilles in the lab ceiling
        foreach (var at in new[] { new Vector3(-3f, 0, 7f), new Vector3(1.5f, 0, 12f), new Vector3(-2.5f, 0, 14.5f) })
        {
            Kit.Box(at + new Vector3(0, H - 0.015f, 0), new Vector3(0.6f, 0.03f, 0.6f), white, 1f, false);
            for (int k = 0; k < 5; k++) Kit.Box(at + new Vector3(-0.2f + k * 0.1f, H - 0.035f, 0), new Vector3(0.02f, 0.012f, 0.52f), dark, 1f, false);
        }
        // the incinerator: flue to the ceiling, a door handle, its control panel
        Kit.Cylinder(Furnace + new Vector3(-0.1f, (2.0f + H) / 2, 0.3f), 0.15f, H - 2.0f, AnnexMesh.Solid(new Color(0.3f, 0.29f, 0.27f), 0.5f, 0.7f), false);
        Kit.Box(Furnace + new Vector3(0.55f, 0.9f, 0.38f), new Vector3(0.05f, 0.05f, 0.18f), AnnexMesh.Solid(new Color(0.6f, 0.6f, 0.6f), 0.4f, 0.8f), 1f, false);
        Kit.Box(Furnace + new Vector3(0.53f, 1.35f, -0.62f), new Vector3(0.04f, 0.3f, 0.22f), dark, 1f, false);
        var fr = Kit.Readout(Furnace + new Vector3(0.556f, 1.4f, -0.62f), 90, 0.18f, 0.1f, new Color(1f, 0.55f, 0.2f), 12);
        fr.Text = "850 C\nREADY";
        for (int k = 0; k < 6; k++) Kit.Box(Furnace + new Vector3(0.515f, 0.1f, -0.62f + k * 0.25f), new Vector3(0.01f, 0.2f, 0.1f), k % 2 == 0 ? yel : dark, 1f, false);
    }

    bool InGas(Vector3 local) => InsideLocal(local, 0.3f) && local.Z > AirlockZ - (_gasR > 9 ? 4 : 0) && local.DistanceTo(BoxAt) < _gasR && !InQuarantine(local);
    bool InQuarantine(Vector3 l) => l.X > QX && l.Z > 9f;
    bool Hazmat => Player.WearingHazmat > 0;

    void Handle(NpcHuman b)
    {
        A.Ui.ShowDialog("Body", $"{b.DisplayName}. The skin is mottled grey-green. The incinerator is a few metres away.", new[] { "Drag it to the incinerator", "Leave it" }, k =>
        {
            A.Ui.CloseDialog();
            if (k != 0) return;
            if (!Hazmat) Infect(Rand(0, 1) == 0 ? Strain.A : Strain.C, "You got their fluids on your hands.");
            b.Visible = false;
            _gasR = Mathf.Max(2.5f, _gasR - 3f);
            Sound("SFX\\General\\Hiss.ogg", Furnace, 10, 1f);
            Say("You heave the body into the incinerator and hit the burn cycle. A roar, a smell you'll never forget. The air in the lab clears a little.", 6);
        });
    }

    void Infect(Strain s, string how)
    {
        if (_strain != Strain.None || Hazmat) return;
        if (Rand(0, 19) == 0) s = Strain.Clostridium;
        _strain = s; _sev = 5;
        Say(how + (s switch
        {
            Strain.A => " A few hours later... no - minutes. An itch. Red blotches crawling up your forearm.",
            Strain.C => " Your throat tickles. You cough, and it doesn't stop.",
            _ => " Something is very wrong. Your fingertips have gone black.",
        }), 7);
        GD.Print($"[047] player infected: {s}");
        StartYersinia();
    }

    void StartYersinia()
    {
        if (_yersinia > 0) return;
        _yersinia = 70 * 150; _sweepT = 70 * 25;
        _sealed = true;
        if (Entrance != null) { Entrance.Locked = true; }
        Sound("SFX\\Alarm\\Alarm2_3.ogg", new Vector3(0, 2.5f, AirlockZ), 30);
        Say("ALERT: CONTAMINATION DETECTED IN LAB 047b. LOCKDOWN PROTOCOL 047-01 \"YERSINIA\" ENGAGED. CONTAINMENT TEAM DISPATCHED.", 8);
    }

    void Sweep()
    {
        // the containment team (user 2026-12-13): only guards already near the chamber answer - two of them, or nobody.
        // Nobody is spawned in.
        var door = W(new Vector3(0, 0, 1.0f));
        var team = NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.KnockedOut <= 0 && h.Type == NpcHuman.Kind.Guard
                && h.GlobalPosition.DistanceTo(door) < 35f)
            .OrderBy(h => h.GlobalPosition.DistanceTo(door)).Take(2).ToList();
        if (team.Count < 2) { GD.Print($"[047] sweep: {team.Count} guard(s) near, no team"); return; }
        foreach (var h in team)
        {
            h.MakeAutonomous(HumanRole.Guard, W(new Vector3(0, 0, 8)), 5);
            if (!h.HasGun) { Population.Give(h, Guns.P90Name, Guns.P90, Guns.P90Mag, 0); Population.Give(h, Guns.MagName, Guns.Mag, Guns.P90Mag); }
            h.NoGroup = true;
            if (_strain != Strain.None) h.AttackPlayer(berserk: true);
        }
        if (_inner != null) _inner.Locked = false;
        SayNear(door, "Boots in the corridor: two guards answering the alarm, weapons up. \"Contamination source in the lab. Burn it.\"", 6);
    }

    public override bool UseItem(ItemNode item)
    {
        // SCP-500 cures it (the default use still consumes the pill)
        if (item.Data.TempName == "scp500" && _strain != Strain.None) { Cure("The pill works in seconds. The rash fades, the cough settles. Whatever SCP-047 made inside you is gone."); }
        return false;
    }

    void Cure(string msg) { if (_strain == Strain.None) return; _strain = Strain.None; _sev = 0; Say(msg, 6); GD.Print("[047] cured"); }

    public override void Tick(float ft)
    {
        // the gas creeps out of the split box, slowly, through the lab and out into the airlock
        _gasR = Mathf.Min(14f, _gasR + ft * 0.0012f);
        if ((_riskT -= ft) <= 0)
        {
            _riskT = 70;
            // NPCs in the gas, or near a coughing one, catch 047-C
            foreach (var h in NpcHuman.All)
            {
                if (!GodotObject.IsInstanceValid(h) || h.IsDead || _npcSick.ContainsKey(h)) continue;
                bool near = InGas(L(h.GlobalPosition)) || (_strain == Strain.C && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < 2.5f) || _npcSick.Keys.Any(o => GodotObject.IsInstanceValid(o) && !o.IsDead && o.GlobalPosition.DistanceTo(h.GlobalPosition) < 2.5f);
                if (near && h.Name.ToString().StartsWith("Yersinia") == false && Rand(0, 99) < 6) { _npcSick[h] = 0; h.Sick = true; GD.Print($"[047] {h.Name} infected"); }
            }
            foreach (var (h, t) in _npcSick.ToList())
            {
                if (!GodotObject.IsInstanceValid(h) || h.IsDead) { _npcSick.Remove(h); continue; }
                _npcSick[h] = t + 1;
                if (Rand(0, 5) == 0) { SayNear(h, $"{char.ToUpper(h.Described[0]) + h.Described[1..]} doubles over coughing.", 3, 8); Sfx.Play3D(h, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg", 8, 0.8f); }
                if (t > 240 && Rand(0, 59) == 0) h.Hurt(200);   // ~35-40% of them, eventually
            }
        }
        Protocol(ft);
        _panel.Text = "q047\nREADY";   // (a player sealed in the suite puts their countdown on it: PlayerTick, after this)
    }

    float _pRiskT;
    public override string[] PerPlayer => new[] { "_strain", "_sev", "_coughT", "_quarT", "_pRiskT" };
    /// <summary>The gas, the strains and the quarantine suite, for each player (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        if ((_pRiskT -= ft) <= 0)
        {
            _pRiskT = 70;
            if (InGas(PlayerLocal) && !Hazmat)
            {
                A.Ui.Tint(new Color(0.6f, 0.75f, 0.45f, 0.08f));
                bool open = Player.Injuries > 0.4f || Player.Bloodloss > 0;
                if (_strain == Strain.None && open && Rand(0, 99) < 12) Infect(Rand(0, 1) == 0 ? Strain.A : Strain.C, "The air in the lab stings your open wounds.");
            }
        }
        // anywhere past the shutter, without a hazmat suit, it has you at once (user 2026-12-13)
        if (_strain == Strain.None && PlayerInside && !Hazmat && Player.KillTimer >= 0 && PlayerLocal.Z > AirlockZ + WallT / 2 + 0.1f)
            Infect(Rand(0, 1) == 0 ? Strain.A : Strain.C, "The moment you step into the lab the air tastes of metal and something sweet.");
        Infection(ft);
        // the quarantine suite: 90 s sealed in there and it burns out of you
        if (_strain != Strain.None && InQuarantine(PlayerLocal) && !_quarDoor.Open) { _quarT += ft; if (_quarT > 70 * 90) Cure("The suite's UV cycle finishes. The doctor's voice over the intercom: 'Clear. You're clear.' You can breathe again."); }
        else _quarT = 0;
        if (_strain != Strain.None && InQuarantine(PlayerLocal)) _panel.Text = $"q047 SEALED\n{(_quarDoor.Open ? "CLOSE DOOR" : $"{(70 * 90 - _quarT) / 70:0} s")}";
    }

    void Infection(float ft)
    {
        if (_strain == Strain.None) return;
        _sev = Mathf.Min(100, _sev + ft * (_strain == Strain.Clostridium ? 0.012f : 0.004f));
        Player.HealTimer = 0;   // nothing heals while it's in you
        if (_strain == Strain.A) A.Ui.Vignette(new Color(0.5f, 0.05f, 0.05f), _sev / 250f);
        if (_strain is Strain.C or Strain.Clostridium && (_coughT -= ft) <= 0)
        {
            _coughT = 70 * Rnd(6, 16) * (1.2f - _sev / 100f);
            Sfx.Play2D(Player, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg", 0.8f);
            Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 4f);
            Player.CameraShake = Mathf.Max(Player.CameraShake, 2);
        }
        if (_strain == Strain.Clostridium && _sev > 50) Player.Stamina = Mathf.Min(Player.Stamina, 30);
        if (_sev >= 100)
            Player.Kill(_strain switch
            {
                Strain.A => "Subject D-9341: Propionibacterium 047-A. Lesions covered 80% of the body. Approximately 40% mortality.",
                Strain.C => "Subject D-9341: Streptococcus 047-C. Death by respiratory failure.",
                _ => "Subject D-9341: an unknown Clostridium strain. Necrosis spread from the extremities within the hour.",
            }, ScpcbD.Player.DeathKind.Default);
    }

    void Protocol(float ft)
    {
        if (_yersinia <= 0) return;
        _yersinia -= ft;
        if (_sweepT > 0 && (_sweepT -= ft) <= 0) Sweep();
        if (_yersinia <= 0 && _sealed) { _sealed = false; if (Entrance != null) Entrance.Locked = false; Say("Lockdown 047-01 lifted. Lab 047b doors released.", 5); }
    }

    public override string[] Afflictions => new[] { "_strain", "_sev" };   // kept by a save

    public override string Describe() => $"gas r {_gasR:0.0} strain {_strain} sev {_sev:0} quar {_quarT / 70:0}s yersinia {_yersinia / 70:0}s npcsick {_npcSick.Count}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "infect": Player.Injuries = 1; Infect(Strain.C, "Test."); break;
            case "rash": Infect(Strain.A, "Test."); break;
            case "quarantine": Infect(Strain.A, "Test."); Player.Teleport(W(new Vector3(5.5f, 0, 12.5f))); _quarDoor.Open = false; _quarT = 70 * 88; break;
            case "sweep": _strain = Strain.C; StartYersinia(); _sweepT = 1; break;
            case "gas": _gasR = 14; Player.Injuries = 1; Player.Teleport(W(new Vector3(-2, 0, 10))); break;
        }
    }

    const string DocText = @"Item #: SCP-047

Object Class: Keter

Special Containment Procedures: SCP-047 is to be kept in a 0.5 m x 0.5 m x 1 m hermetically sealed storage box at all times, locked in storage locker 047a inside P3 biohazard laboratory 047b. Entry to and activity within 047b are logged by biometric scan and CCTV. Entry requires authorization from the project manager and at least one O5-level clearance. SCP-047 is a Priority 4 Contagious Biohazard: quarantine on exposure is mandatory, in suite q047 adjoining 047b. In the event of outside contamination by SCP-047-1, Lockdown Protocol 047-01 'Yersinia' is to be engaged.

Description: SCP-047 is a colony of microorganisms that mutates other microbes into virulent strains (SCP-047-1). Propionibacterium 047-A: skin lesions, ~40% mortality, contagious within 2-5 hours. Streptococcus 047-C: respiratory, ~35% mortality. Antibiotics are ineffective.

Recovery Log: The initial release caused a microbial 'bloom' that killed all laboratory staff within hours.";

    const string Yersinia = @"LOCKDOWN PROTOCOL 047-01 'YERSINIA'

1. On detection of SCP-047-1 outside storage, laboratory 047b and its access corridor are sealed automatically.
2. A containment team in Level A hazmat gear is dispatched. Their orders are to INCINERATE all contaminated material.
3. Contaminated personnel are contaminated material.
4. Personnel who believe they are infected should go to quarantine suite q047 and remain inside, door sealed, for the full UV cycle (90 s). The team will not enter a sealed q047.

NOTE: Do not touch the bodies from the bloom without a suit. Burn them. Every one we burn, the air gets better.";
}
