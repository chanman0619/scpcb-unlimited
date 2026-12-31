using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-022 "The Morgue" (DrSevere; image S D Locke). The article's basement morgue, relocated to
/// the LCZ medical wing: an antechamber with the vault door, the incinerator nozzle over it and
/// its control panel, a camera on the drawers (its feed on the desk), and stairs up to the
/// storeroom built directly above the morgue.
/// The breach tripped the igniter's breaker. Every few minutes a drawer slides open, the vault
/// unlocks, and an SCP-022-1 walks out into the zone. They don't hunt: they're trying to leave.
/// Stand in one's way and it grabs you and throws you aside. Bullets and blows do nothing; only
/// fire destroys them, and they fall down on their own after a while. Reset the breaker and arm
/// the igniter, and the nozzle burns the next one as it comes out. Stepping into the morgue is
/// death. Anything left inside turns up in the storeroom above 183 seconds later, decayed.
/// </summary>
public sealed partial class Scp022 : AnnexModule
{
    public override string Number => "022";
    public override string Title => "The Morgue";
    public override string Zone => "LCZ";
    public override float Width => 12f;
    public override float Depth => 16f;
    // Euclid, no level in the article (Level 3); the morgue itself opens for no keycard: entry only
    // on a Class-4 order, and the vault door is locked except when SCP-022-1 comes out
    public override int EntranceKey => 0;   // the antechamber door is a plain button (user 2026-12-11)

    const float H = 7.2f;          // two storeys: the morgue below, the storeroom above
    const float Vz = 7f;           // the vault wall: antechamber z 0..7 (2 m deeper 2026-12-11: room to get onto the stairs), the morgue beyond
    const float MorgueH = 3.4f, UpY = 3.6f;
    static readonly Vector3 VaultAt = new(-1.6f, 0, Vz);
    static readonly Vector3 NozzleZone = new(-1.6f, 0, Vz - 1.2f);
    static readonly Vector3 DropAt = new(-1.5f, UpY + 0.05f, 12.5f);

    DoorNode _vault = null!;
    Label3D _readout = null!;
    CpuParticles3D _flames = null!, _soot = null!;
    readonly List<Node3D> _drawers = new();
    readonly List<Walker> _walkers = new();
    readonly Dictionary<ItemNode, float> _inside = new();
    readonly List<(ItemNode item, float t)> _due = new();
    bool _breaker, _armed, _started, _leverWasOn, _breakerWas;
    LeverNode _lever = null!;
    MeshInstance3D _beacon = null!;
    OmniLight3D _beaconLight = null!;
    float _beaconT;
    MeshInstance3D _lamp = null!;
    float _nextT = 70 * 45, _burnT, _closeT, _blockT, _drawerT;
    int _drawerOut = -1, _burnt;

    bool _shortLife;
    sealed class Walker { public NpcHuman N = null!; public float Life, IdleT; public bool Out, Burned; public AudioStreamPlayer3D? Breath; }

    public override float? PhotoFov => 55;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.2f, 0, 10.0f), new Vector3(0, 1.2f, Depth - 0.5f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        var tile = AnnexKit.Mat("tilefloor.jpg");
        Shell(tile, wall, AnnexKit.Mat("ceiling.jpg"), H);
        var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.45f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.23f), 0.6f, 0.4f);

        // the vault wall, both storeys: the vault door below, the storeroom's door at the stair head
        Partition(new Vector3(-hw, 0, Vz), new Vector3(hw, 0, Vz), H, wall,
            new AnnexKit.Hole(hw + VaultAt.X - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(2 * hw - 1.2f, 1.1f, UpY, UpY + 2.3f));
        var plate = AnnexMesh.Tex("vault022.png", 1f, 0.6f);
        _vault = Door(VaultAt, 0, keycard: 3, open: true, front: plate, back: plate);   // a Level 3 reader, but open when the game starts (user 2026-12-11)
        _vault.SetLeafMaterial(plate);
        // a vault, not an office door (user 2026-12-11): the big-door grind under the heavy-door slam and an
        // airlock hiss, heard across the wing, and an alarm every time it opens
        _vault.OpenSounds = new[] { "SFX\\Door\\BigDoorOpen1.ogg", "SFX\\Door\\Door2Open1.ogg", "SFX\\Door\\Airlock.ogg" };
        _vault.CloseSounds = new[] { "SFX\\Door\\BigDoorClose1.ogg", "SFX\\Door\\Door2Close1.ogg" };
        _vault.SoundRange = 28f;
        _vault.Opening += () =>
        {
            Sfx.Play3D(_vault, "SFX\\Alarm\\Alarm3.ogg", 30f, 1f);
            _beaconT = 6f;
        };
        // the readers sat inside the new frame's posts (user 2026-12-11): move them out past the posts
        foreach (var b in _vault.Buttons)
            if (b != null) b.Position = b.Position with { X = Mathf.Sign(b.Position.X) * 1.55f };
        // the vault surround (user 2026-12-11: "the vault door could look better modeled"): a deep riveted
        // steel frame proud of the wall, hazard-striped posts, two hydraulic rams on the header, a hazard
        // sill, an amber beacon over it
        float fz = Vz - WallT / 2 - 0.13f;
        var frameM = AnnexKit.Mat("metal3.jpg", new Color(0.55f, 0.57f, 0.6f));
        var hazard = AnnexMesh.Tex("hazard.png", 1f, 0.7f);
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(2.5f, 0.42f, 0.26f), 0.04f), frameM, Root, new Vector3(VaultAt.X, 2.68f, fz));
        foreach (float sx in new[] { -1f, 1f })
        {
            AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.36f, 2.47f, 0.26f), 0.04f), frameM, Root, new Vector3(VaultAt.X + sx * 1.07f, 1.235f, fz + 0.002f));
            Kit.Box(new Vector3(VaultAt.X + sx * 1.07f, 1.0f, fz - 0.132f), new Vector3(0.24f, 1.6f, 0.004f), hazard, 1f, false);
            for (int k = 0; k < 6; k++)
                AnnexMesh.Cyl(Root, new Vector3(VaultAt.X + sx * 1.07f, 0.25f + k * 0.42f, fz - 0.135f), 0.022f, 0.02f, dark, new Vector3(90, 0, 0), 10);
            // the hydraulic ram: cylinder and rod, from the header down to the post
            var ram = new Node3D { Position = new Vector3(VaultAt.X + sx * 0.75f, 2.55f, fz - 0.2f), RotationDegrees = new Vector3(0, 0, sx * 35) };
            Root.AddChild(ram);
            AnnexMesh.Cyl(ram, new Vector3(0, 0.12f, 0), 0.05f, 0.34f, steel, null, 14);
            AnnexMesh.Cyl(ram, new Vector3(0, -0.15f, 0), 0.022f, 0.3f, AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.35f), null, 10);
            AnnexMesh.Box(ram, new Vector3(0, 0.3f, 0.03f), new Vector3(0.12f, 0.06f, 0.08f), dark);
        }
        for (int k = 0; k < 9; k++)
            AnnexMesh.Cyl(Root, new Vector3(VaultAt.X - 1.0f + k * 0.25f, 2.68f, fz - 0.135f), 0.022f, 0.02f, dark, new Vector3(90, 0, 0), 10);
        Kit.Box(new Vector3(VaultAt.X, 0.012f, Vz - WallT / 2 - 0.35f), new Vector3(1.8f, 0.02f, 0.5f), hazard, 1f, false);         // the sill
        _beacon = AnnexMesh.Cyl(Root, new Vector3(VaultAt.X + 0.9f, 3.0f, fz - 0.05f), 0.07f, 0.12f, AnnexMesh.Solid(new Color(1f, 0.55f, 0.1f), 0.4f, 0, 0.9f), null, 14);
        _beaconLight = new OmniLight3D { Position = new Vector3(VaultAt.X + 0.9f, 2.85f, fz - 0.2f), LightColor = new Color(1f, 0.5f, 0.1f), OmniRange = 6, LightEnergy = 0, ShadowEnabled = false };
        Root.AddChild(_beaconLight);
        AnnexMesh.Cyl(Root, new Vector3(VaultAt.X + 0.9f, 2.92f, fz - 0.05f), 0.08f, 0.04f, dark, null, 14);
        Kit.Plate("SCP-022\nVAULT", new Vector3(VaultAt.X, 3.05f, Vz - WallT / 2 - 0.004f), 180, 0.55f, AnnexPlates.Style.Steel);

        // the morgue's ceiling and the storeroom's floor over it
        Kit.Slab(-hw, Vz + WallT / 2, hw, Depth, MorgueH, AnnexKit.Mat("ceiling.jpg"), false);
        Kit.Slab(-hw, Vz + WallT / 2, hw, Depth, UpY, AnnexMesh.Tex("planks.png", 1f, 0.75f), true); // from the wall's far face: through the doorway its top z-fought the hole's sill
        Kit.Box(new Vector3(hw - 0.65f, UpY + 0.004f, Vz), new Vector3(1.06f, 0.008f, WallT + 0.02f), steel, 1f, false); // a steel threshold across the doorway
        Kit.Box(new Vector3(0, (MorgueH + UpY) / 2, Depth - 0.01f), new Vector3(Width - 0.02f, UpY - MorgueH - 0.01f, 0.02f), dark, 1f, false);

        Morgue(hw, steel, dark);
        Antechamber(hw, steel, dark);
        Stairs(hw, steel);
        Storeroom(hw, wall);

        Loop("SFX\\Ambient\\Zone1\\Ambient5.ogg", new Vector3(0, 1.5f, 9), 8f, -14);
        AnnexItems.Doc("Rotted Document", "(The paper is brown and soft as wet cloth. Whatever was written on it has run into long grey streaks. Not a word can be read.)");
    }

    void Morgue(float hw, Material steel, Material dark)
    {
        Kit.Light(new Vector3(0, MorgueH - 0.15f, 10.5f), new Color(0.85f, 0.95f, 1f), 0.8f, 8);
        Kit.Light(new Vector3(0, MorgueH - 0.15f, 14.2f), new Color(0.85f, 0.95f, 1f), 0.7f, 7);
        // walls of drawers: the back wall and both sides, three high
        var front = AnnexMesh.Solid(new Color(0.68f, 0.7f, 0.72f), 0.4f, 0.65f);
        void Bank(Vector3 origin, Vector3 along, int cols, float yaw)
        {
            for (int c = 0; c < cols; c++)
                for (int r = 0; r < 3; r++)
                {
                    var d = new Node3D { Position = origin + along * (c * 0.78f) + new Vector3(0, 0.45f + r * 0.85f, 0), RotationDegrees = new Vector3(0, yaw, 0) };
                    Root.AddChild(d);
                    Kit.Box(new Vector3(0, 0, -0.03f), new Vector3(0.72f, 0.74f, 0.04f), front, 1f, false, d);
                    Kit.Box(new Vector3(0, 0.12f, -0.07f), new Vector3(0.3f, 0.035f, 0.04f), dark, 1f, false, d);   // handle
                    Kit.Box(new Vector3(0, -0.2f, -0.056f), new Vector3(0.16f, 0.08f, 0.012f), AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.8f), 0.9f), 1f, false, d); // the tag slot
                    _drawers.Add(d);
                }
        }
        // the frames behind the drawer fronts: one solid bank per wall
        Kit.Box(new Vector3(0, 1.5f, Depth - 0.35f), new Vector3(Width - 1.6f, 2.8f, 0.6f), dark, 1f, true);
        Kit.Box(new Vector3(-hw + 0.35f, 1.5f, 12.4f), new Vector3(0.6f, 2.8f, 4.6f), dark, 1f, true);
        Kit.Box(new Vector3(hw - 0.35f, 1.5f, 12.4f), new Vector3(0.6f, 2.8f, 4.6f), dark, 1f, true);
        Bank(new Vector3(-hw + 1.2f, 0, Depth - 0.66f), Vector3.Right, 13, 0);
        Bank(new Vector3(-hw + 0.66f, 0, 10.55f), Vector3.Back, 6, -90);
        Bank(new Vector3(hw - 0.66f, 0, 10.55f), Vector3.Back, 6, 90);
        // the autopsy table and a covered body on it
        Kit.Box(new Vector3(0.4f, 0.85f, 11.6f), new Vector3(0.9f, 0.06f, 2.1f), steel, 1f, true);
        Kit.Box(new Vector3(0.4f, 0.42f, 11.6f), new Vector3(0.25f, 0.8f, 0.25f), steel, 1f, false);
        Kit.Box(new Vector3(0.4f, 0.98f, 11.6f), new Vector3(0.62f, 0.2f, 1.75f), AnnexMesh.Solid(new Color(0.85f, 0.86f, 0.84f), 0.95f), 1f, false);
        CamFeed(new Vector3(-hw + 0.9f, MorgueH + CamFlush, Vz + 0.45f), 210, 25, 18, new Vector3(2.6f, 0.78f, 1.45f), 0);
    }

    void Antechamber(float hw, Material steel, Material dark)
    {
        Kit.Light(new Vector3(-1.2f, MorgueH - 0.15f, 3.4f), new Color(1f, 0.97f, 0.9f), 1.0f, 8, false);
        Kit.Light(new Vector3(-1.2f, H - 0.15f, 3.6f), new Color(1f, 0.97f, 0.9f), 0.6f, 6);
        // the incinerator nozzle over the vault door, pointing down at the doorway
        var nz = new Vector3(VaultAt.X, 3.1f, Vz - 0.9f);
        Kit.Cylinder(nz + new Vector3(0, 0.35f, 0.45f), 0.09f, 0.6f, steel, false);
        Kit.Box(nz + new Vector3(0, 0.68f, 0.35f), new Vector3(0.22f, 0.12f, 0.75f), steel, 1f, false);
        Kit.Cylinder(nz, 0.13f, 0.28f, dark, false);
        (_flames, _soot) = AnnexFx.Fire(Root, NozzleZone with { Y = 0.1f }, new Vector3(0.8f, 0.05f, 0.7f), 520, 2.6f);
        Kit.Box(new Vector3(VaultAt.X, 0.006f, NozzleZone.Z), new Vector3(1.6f, 0.01f, 1.5f), AnnexMesh.Solid(new Color(0.12f, 0.1f, 0.09f), 1f), 1f, false); // scorched floor

        // the incinerator panel beside the vault, the breaker on the side wall
        AnnexPanel.Box(Root, new Vector3(0.7f, 1.35f, Vz - WallT / 2 - 0.115f), new Vector3(0.9f, 0.9f, 0.22f),
            new AnnexPanel.Face(steel), front: new AnnexPanel.Face(AnnexPanel.Cb("controlpanel1.jpg"), 0.9f));
        _readout = Kit.Readout(new Vector3(0.7f, 1.55f, Vz - WallT / 2 - 0.235f), 180, 0.8f, 0.25f, new Color(1f, 0.4f, 0.3f), 30);
        Kit.Plate("INCINERATOR 022", new Vector3(0.7f, 2.0f, Vz - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Caution);
        Click(new Vector3(0.7f, 1.3f, Vz - WallT / 2 - 0.24f), 1.5f, Arm);
        // the igniter breaker: a real CB lever (drag it up, as in 003 / room2sl) on a steel plate, with
        // a status lamp above it (user 2026-12-11: "could use an actual lever")
        // the backing plate: its back sunk 5 mm into the wall and its face 3.5 cm proud (flush with the wall, its face flickered)
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.04f, 0.55f, 0.4f), 0.008f), AnnexKit.Mat("metal3.jpg", new Color(0.5f, 0.52f, 0.55f)), Root, new Vector3(-hw + 0.015f, 1.4f, 2.9f));
        _lever = LeverNode.Create(System.Numerics.Vector3.Zero, -Scp003.LeverYaw, -80);
        Root.AddChild(_lever);
        _lever.Position = new Vector3(-hw + 0.035f + 0.061f + 0.008f, 1.4f, 2.9f); // the base's back (0.061 m behind its origin) 8 mm proud of the plate
        Facility.Levers.Add(_lever);
        _lamp = Kit.Sphere(new Vector3(-hw + 0.045f, 1.8f, 2.9f), 0.04f, AnnexKit.Flat(new Color(0.6f, 0.1f, 0.1f), true), false);
        Kit.Plate("IGNITER\nBREAKER", new Vector3(-hw + 0.006f, 2.05f, 2.9f), 90, 0.35f, AnnexPlates.Style.Steel);

        // the desk: the camera feed, the file, the cleanup log
        Model("desk", new Vector3(2.2f, 0, 1.2f), 180, true);   // knee side toward the chair (user 2026-12-11)
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(2.2f, 0, 2.1f), 0, 1f, false);
        Doc("Document SCP-022", DocText, new Vector3(1.6f, 0.78f, 1.1f));
        Doc("022 Cleanup Log", CleanupLog, new Vector3(2.9f, 0.78f, 1.05f));
        Kit.Plate("NO LIVING PERSON BEYOND\nTHIS DOOR", new Vector3(VaultAt.X, 3.38f, fzOut()), 180, 0.6f, AnnexPlates.Style.Danger);
        float fzOut() => Vz - WallT / 2 - 0.004f;
    }

    void Stairs(float hw, Material steel)
    {
        // up the right-hand wall to the storeroom door: 18 risers of 0.2 m
        const int N = 18;
        float x0 = hw - 1.2f, x1 = hw - 0.02f, z0 = Vz - 4.4f, z1 = Vz - WallT / 2 - 0.006f; // last step 6 mm off the wall
        float tread = (z1 - z0) / N;
        var stepMat = AnnexKit.Mat("metal3.jpg");
        // each step a 0.2 m block of its own (no shared faces), over a sloped underside
        for (int i = 0; i < N; i++)
        {
            float top = (i + 1) * 0.2f;
            Kit.Box(new Vector3((x0 + x1) / 2, top - 0.1f, z0 + (i + 0.5f) * tread), new Vector3(x1 - x0, 0.2f, tread), stepMat, 1f, true);
        }
        var under = new Node3D { Position = new Vector3((x0 + x1) / 2, UpY / 2 - 0.16f, (z0 + z1) / 2), Rotation = new Vector3(-Mathf.Atan2(UpY, z1 - z0), 0, 0) };
        Root.AddChild(under);
        Kit.Box(Vector3.Zero, new Vector3(x1 - x0 - 0.02f, 0.06f, new Vector2(z1 - z0, UpY).Length() - 0.05f), AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.7f), 1f, false, under);
        // the handrail on the open side
        for (int i = 0; i <= 3; i++)
        {
            float z = z0 + 0.15f + i * (z1 - z0 - 0.3f) / 3;
            float y = (z - z0) / tread * 0.2f;
            Kit.Box(new Vector3(x0 + 0.04f, y + 0.5f, z), new Vector3(0.04f, 1.0f, 0.04f), steel, 1f, false);
        }
        var rail = new Node3D { Position = new Vector3(x0 + 0.04f, 1.0f + (UpY) / 2, (z0 + z1) / 2) };
        Root.AddChild(rail);
        float len = new Vector2(z1 - z0, UpY).Length();
        Kit.Box(Vector3.Zero, new Vector3(0.05f, 0.05f, len), steel, 1f, false, rail);
        rail.Rotation = new Vector3(-Mathf.Atan2(UpY, z1 - z0), 0, 0);
        Kit.Collider(new Vector3(x0 - 0.02f, UpY / 2 + 0.6f, (z0 + z1) / 2), new Vector3(0.05f, UpY + 1.2f, z1 - z0));
    }

    /// <summary>A steel rack, 2.2 m tall with four shelves, archive boxes on it; <paramref name="len"/> long along x
    /// (before yaw). Its back sits on the given point.</summary>
    void Racking(Vector3 at, float len, float yaw = 0)
    {
        var n = new Node3D { Position = at, RotationDegrees = new Vector3(0, yaw, 0) };
        Root.AddChild(n);
        var post = AnnexMesh.Solid(new Color(0.25f, 0.33f, 0.45f), 0.6f, 0.4f);
        var shelf = AnnexKit.Mat("metal3.jpg", new Color(0.6f, 0.62f, 0.65f));
        var card = new[] { new Color(0.62f, 0.5f, 0.34f), new Color(0.55f, 0.45f, 0.3f), new Color(0.7f, 0.6f, 0.45f) };
        float d = 0.6f;
        foreach (float x in new[] { -len / 2, len / 2 }) foreach (float z in new[] { 0.03f, d - 0.03f })
            AnnexMesh.Box(n, new Vector3(x, 1.1f, -z), new Vector3(0.05f, 2.2f, 0.05f), post);
        var rng = new RandomNumberGenerator { Seed = (ulong)(at.X * 100 + at.Z * 7) };
        for (int k = 0; k < 4; k++)
        {
            float y = 0.15f + k * 0.62f;
            AnnexMesh.Box(n, new Vector3(0, y, -d / 2), new Vector3(len - 0.06f, 0.03f, d - 0.08f), shelf);
            for (float x = -len / 2 + 0.3f; x < len / 2 - 0.25f; x += 0.48f)
            {
                if (rng.Randf() < 0.18f) continue;
                float h = rng.RandfRange(0.26f, 0.4f);
                AnnexMesh.Box(n, new Vector3(x + rng.RandfRange(-0.04f, 0.04f), y + 0.015f + h / 2 + 0.002f, -d / 2), new Vector3(0.42f, h, 0.46f), AnnexMesh.Solid(card[rng.RandiRange(0, 2)], 0.95f),
                    new Vector3(0, rng.RandfRange(-4, 4), 0));
            }
        }
        Kit.Collider(at + new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * new Vector3(0, 1.1f, -d / 2), yaw == 0 ? new Vector3(len, 2.2f, d) : new Vector3(d, 2.2f, len));
    }

    void Storeroom(float hw, Material wall)
    {
        Kit.Light(new Vector3(0, H - 0.15f, 9.0f), new Color(1f, 0.92f, 0.78f), 0.8f, 8);
        Kit.Light(new Vector3(0, H - 0.15f, 13.8f), new Color(1f, 0.92f, 0.78f), 0.8f, 8);
        Kit.Plate("STORAGE 022-A", new Vector3(hw - 0.65f, UpY + 2.65f, Vz - WallT / 2 - 0.004f), 180, 0.4f, AnnexPlates.Style.Steel);
        // the props at a storeroom's scale (user 2026-12-11: "a lot of the props in this room are too small"):
        // crates stacked two high, steel racking along the back wall full of archive boxes
        Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(3.4f, UpY, 14.6f), 10, 1.5f, true);
        Kit.Prop("GFX\\map\\Props\\crate2.x", new Vector3(3.5f, UpY + 1.05f, 14.6f), 25, 1.2f, false);
        Kit.Prop("GFX\\map\\Props\\crate2.x", new Vector3(-4.2f, UpY, 14.7f), -5, 1.5f, true);
        Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(-2.7f, UpY, 15.0f), 30, 1.3f, true);
        Model("bookcase", new Vector3(-hw + 0.3f, UpY, 10.5f), -90, true);
        Racking(new Vector3(0.2f, UpY, Depth - 0.4f), 3.6f);
        Racking(new Vector3(hw - 0.4f, UpY, 11.6f), 2.4f, 90);
        Kit.Prop("GFX\\map\\Props\\boxfile_a.x", new Vector3(4.6f, UpY, 9.4f), 90, 1.4f, true);
        // where things come back: a rusty stain on the planks
        Kit.Box(DropAt with { Y = UpY + 0.004f }, new Vector3(1.4f, 0.006f, 1.2f), AnnexMesh.Tex("rust.png", 1f, 1f), 1f, false);
        Doc("Storeroom Note", StoreNote, new Vector3(4.6f, UpY + 0.9f, 9.4f));
    }

    // ---------------------------------------------------------------- the incinerator

    void Breaker()
    {
        if (_breaker) { Say("The breaker is already on.", 2); return; }
        _breaker = true;
        Say("You push the breaker back up. Somewhere behind the wall, a fan spins up.", 4);
    }

    void Arm()
    {
        Sfx.Play2D(Root, "SFX\\Interact\\Button.ogg");
        if (!_breaker) { Say("The panel is dead. IGNITER FAULT - CHECK BREAKER.", 4); return; }
        _armed = !_armed;
        Say(_armed ? "IGNITER ARMED. The next thing through the vault door will burn." : "Igniter disarmed.", 4);
    }

    void Burst()
    {
        _burnT = 70 * 3;
        _flames.Emitting = true; _soot.Emitting = true;
        Sound("SFX\\General\\Hiss.ogg", NozzleZone + Vector3.Up * 2, 14, 1f).Player?.Set("pitch_scale", 0.6f);
        foreach (var w in _walkers.Where(w => !w.Burned && GodotObject.IsInstanceValid(w.N) && L(w.N.GlobalPosition).DistanceTo(NozzleZone) < 1.6f))
            Burn(w);
        // a quarter of the time the old breaker trips again
        if (Rand(1, 4) == 1) { _breaker = false; _armed = false; Say("The igniter coughs and dies. The breaker has tripped again.", 4); }
    }

    void Burn(Walker w)
    {
        w.Burned = true;
        w.N.Undying = false;
        w.N.Die(true);
        foreach (var mi in w.N.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            mi.MaterialOverlay = Charred;
        _burnt++;
        GD.Print("[022] a 022-1 burned in the vault doorway");
        if (DistTo(L(w.N.GlobalPosition)) < 14) Say("The thing from the drawer goes up like paper, takes two more steps, and falls.", 4);
    }

    static readonly StandardMaterial3D Charred = new() { AlbedoColor = new Color(0.05f, 0.04f, 0.035f, 0.85f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1f };

    // ---------------------------------------------------------------- SCP-022-1

    int _panelWas = -1;   // the igniter panel as it was last drawn
    public override void Tick(float ft)
    {
        // the breaker lever: pushing it up resets the breaker; a trip (or a test) throws it back down
        if (_breaker != _breakerWas) { _lever.Pitch = _breaker ? 80 : -80; _leverWasOn = _breaker; }   // tripped (or a test)
        if (_lever.On != _leverWasOn)
        {
            if (_lever.On && !_breaker) Breaker();
            else if (!_lever.On && _breaker) { _breaker = false; _armed = false; Say("You pull the breaker down. The incinerator panel goes dark.", 3); }
        }
        if (_beaconT > 0) { _beaconT -= ft / 70f; _beaconLight.LightEnergy = _beaconT > 0 && Mathf.PosMod(_beaconT, 0.5f) > 0.25f ? 3f : 0; }
        _leverWasOn = _lever.On;
        _breakerWas = _breaker;
        int panel = !_breaker ? 0 : _armed ? 2 : 1;
        if (panel != _panelWas)
        {
            _panelWas = panel;
            _lamp.MaterialOverride = AnnexKit.Flat(_breaker ? new Color(0.2f, 0.9f, 0.3f) : new Color(0.6f, 0.1f, 0.1f), true);
            _readout.Text = !_breaker ? "IGNITER FAULT" : _armed ? "ARMED" : "READY - DISARMED";
            _readout.Modulate = !_breaker ? new Color(1f, 0.4f, 0.3f) : _armed ? new Color(1f, 0.7f, 0.2f) : new Color(0.5f, 1f, 0.6f);
        }
        if (_burnT > 0)
        {
            _burnT -= ft;
            if (PlayerInside && DistTo2D(NozzleZone) < 1.3f && Player.KillTimer >= 0)
                Player.KillAs(DeathKind.Burn, null, "Subject D-9341 was caught in the SCP-022 incinerator's discharge and burned to death in the vault doorway. The cleanup crew logged the remains as \"non-anomalous\".");
            if (_burnT <= 0) { _flames.Emitting = false; _soot.Emitting = false; }
        }
        // the morgue: stepping in is death
        if (PlayerInside && PlayerLocal.Z > Vz + WallT / 2 + 0.25f && PlayerLocal.Y < UpY - 0.5f && Player.KillTimer >= 0 && !Annex.PhotoMode && !_photoShots)
        {
            // you don't fall: you're simply gone (user 2026-12-11: "i entered scp-022 and did not vanish") - the
            // view cuts to black on the threshold, a drawer slams somewhere in the dark
            A.Ui.Fade = 1; A.Ui.HoldBlack = true;
            _vanishSfx.Clear();
            _vanishSfx.Add(Sfx.Play2D(Root, "SFX\\Door\\Door2Close1.ogg", 1f));
            _vanishSfx.Add(Sfx.Play2D(Root, "SFX\\Horror\\Horror4.ogg", 0.8f));
            GD.Print("[022] the player stepped into the morgue and vanished");
            Player.KillAs(DeathKind.Vanish, null, "According to video footage, Class-D 9341 was seen entering SCP-022 and then vanished. When the vault was next opened, one more drawer was occupied. Its tag read \"D-9341\".");
            if (!ScpcbD.Player.PlayerController.GodMode) Player.KillTimer = Mathf.Min(Player.KillTimer, -240);   // ~2 s of black and noise, then the death screen
            _vanished = true;
        }
        NpcsIntoMorgue();
        // the death screen cuts the noise off (user 2026-12-11)
        if (_vanished && Player.KillTimer < -360)
        {
            foreach (var p in _vanishSfx) if (p != null && GodotObject.IsInstanceValid(p)) p.Stop();
            _vanishSfx.Clear();
        }
        if (!_started && (PlayerInside || DistTo(Vector3.Zero) < 22)) _started = true;
        if (_started && (_nextT -= ft) <= 0 && _walkers.Count(w => !w.Burned && GodotObject.IsInstanceValid(w.N) && !w.N.IsDead) < 3)
        {
            _nextT = 70 * Rnd(120, 200);
            OpenDrawer();
        }
        DrawerTick(ft);
        Walkers(ft);
        Displace(ft);
    }

    // ---------------------------------------------------------------- a drawer opens (user 2026-12-11: "an animation that
    // plays when the morgue drawers open and an animation of the corpse coming off the tray and standing up to move")

    const float OutD = 1.9f;   // how far a drawer runs out: the whole tray
    const float SlideT = 70 * 2.5f, SitT0 = 70 * 3.5f, SitT1 = 70 * 4.6f, SwingT1 = 70 * 6.2f, PerchT1 = 70 * 7.0f, Step1T = 70 * 7.6f, Step2T = 70 * 8.3f, BackT0 = 70 * 10f, BackT1 = 70 * 12.5f;
    Node3D? _tray;
    /// <summary>Anyone else who steps into the morgue is gone too (user 2026-12-19: "npc's that enter scp-022 do not
    /// disappear"): no body, nothing dropped but what they let fall, a drawer slamming in the dark. SCP-022-1 (out of
    /// the drawers, on its way out) is left alone.</summary>
    void NpcsIntoMorgue()
    {
        if (Annex.PhotoMode || _photoShots) return;
        foreach (var h in NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || h.Vanished || h == _rising || h.ScpTag == "022-1" || IsWalker(h)) continue;
            var l = L(h.At);
            if (!InsideLocal(l) || l.Z <= Vz + WallT / 2 + 0.25f || l.Y >= UpY - 0.5f) continue;
            Sound("SFX\\Door\\Door2Close1.ogg", new Vector3(l.X, 1f, l.Z), 10, 0.8f);
            GD.Print($"[022] {h.Name} stepped into the morgue and vanished");
            h.LeaveParty();
            h.Vanish();
        }
    }

    bool IsWalker(NpcHuman h) { foreach (var w in _walkers) if (w.N == h) return true; return false; }
    NpcHuman? _rising;
    Vector3 _trayTop;          // where the body lies: the tray's outer end, on its top

    void OpenDrawer(int which = -1)
    {
        _drawerOut = which >= 0 ? which : Rand(0, _drawers.Count - 1);
        _drawerT = 0;
        var d = _drawers[_drawerOut];
        _drawerHome = d.Position;
        Sound("SFX\\Door\\Door2Open1.ogg", d.Position, 12, 0.9f);
        // the tray behind the front, stretched to however far it's out (so nothing pokes through the wall)
        _tray = new Node3D { Position = new Vector3(0, -0.3f, 0) };
        d.AddChild(_tray); Sent(_tray);   // (joined players: they were never told of it; 2026-12-24)
        var steel = AnnexMesh.Solid(new Color(0.62f, 0.64f, 0.67f), 0.35f, 0.7f);
        AnnexMesh.Box(_tray, new Vector3(0, 0, 0.5f), new Vector3(0.64f, 0.03f, 1f), steel);
        foreach (float x in new[] { -0.31f, 0.31f }) AnnexMesh.Box(_tray, new Vector3(x, 0.035f, 0.5f), new Vector3(0.02f, 0.05f, 1f), steel);
        _tray.Scale = new Vector3(1, 1, 0.001f);
        // the body on it, under the sheet's dust: a Class-D corpse, lying feet-first toward the room
        var outDir = d.Basis * new Vector3(0, 0, -1);
        var n = Human(NpcHuman.Kind.ClassD, L(d.GlobalPosition), 0, "SCP-022-1");
        n.ChangeTexture(1);
        n.Reskin($"corpse022_{Rand(0, 2)}.jpg");   // decayed (user 2026-12-11)
        // most of them never get off the tray: a twitch, a breath, and still again (user: "a low chance that they
        // are able to animate off the table")
        _willRise = _forceRise || Rand(1, 100) <= 30;
        _forceRise = false;
        n.Undying = true; n.Aggression = 0; n.KeyLevel = 3;
        n.State = 99; n.Gravity = false; n.CollisionLayer = 0; n.CollisionMask = 0;
        n.Yaw = _lieYaw = YawFacing(outDir) + RootYawDeg;   // lying feet to the room (the model lies along its facing). The old
        // atan2(-x, z) form matched this only for the back wall: on the side walls it laid the body out into the room, in the air (user 2026-12-13)
        n.SetFrame(19);
        n.PoseHook = LiePose;   // arms down by the sides, not flung out as the fall animation leaves them (user 2026-12-11)
        _rising = n;
        PlaceBody();
        GD.Print($"[022] drawer {_drawerOut} opens at {L(d.GlobalPosition).ToString("0.00")} out {(Root.GlobalBasis.Inverse() * outDir).ToString("0.00")}");
    }

    Vector3 _drawerHome;
    const float FootY = 0.09f;   // the ankle bone's height above the floor, standing
    bool _willRise, _forceRise;
    // the perch on the tray's edge: world seat point for the pelvis (null = not pinned), leg bone directions
    Vector3? _seat;
    Vector3 _seatA, _seatB, _dropFrom, _thighL, _thighR, _calfL, _calfR;
    float _faceA, _faceB;

    static float YawFacing(Vector3 v) => Mathf.RadToDeg(Mathf.Atan2(-v.X, -v.Z));

    void BeginPerch(NpcHuman n, Node3D d, Vector3 outDir)
    {
        var outW = (Root.GlobalBasis * outDir).Normalized();
        var sideL = d.Basis * Vector3.Right;
        var toMid = new Vector3(0, 0, Depth - 3) - d.Position;
        if (toMid.Dot(sideL) < 0) sideL = -sideL;
        var sideW = (Root.GlobalBasis * sideL).Normalized();
        _seatA = n.BonePos("Bip01_Pelvis") ?? W(_trayTop + Vector3.Up * 0.12f - outDir * 0.5f);
        _seatB = W(L(_seatA) with { Y = _trayTop.Y + 0.12f }) + sideW * 0.3f;   // on the side edge, just above the tray
        _faceA = YawFacing(outW);
        _faceB = _faceA + Mathf.Wrap(YawFacing(sideW) - _faceA + 180, 0, 360) - 180;
        n.SetFrame(215);   // the standing idle frame under the posed legs
        n.PoseHook = PerchPose;
    }

    /// <summary>Laid out on the tray: both arms straight down along the sides toward the feet, palms on the steel.
    /// Fades out as the body sits up (the animation's frames run from 19, flat, to 12, sitting).</summary>
    static void LiePose(NpcHuman n)
    {
        if (n.BonePos("Bip01_Head") is not { } head || n.BonePos("Bip01_Pelvis") is not { } pel || n.BonePos("Bip01_Spine2") is not { } sp) return;
        var feet = (pel - head).Normalized();
        float w = Mathf.Clamp((n.Frame - 12) / 7f, 0, 1);
        if (w <= 0) return;

        foreach (var side in new[] { "L", "R" })
        {
            if (n.BonePos($"Bip01_{side}_UpperArm") is not { } sh) continue;
            var o = sh - sp; o -= feet * o.Dot(feet); var outw = o.LengthSquared() > 1e-6f ? o.Normalized() : Vector3.Zero;
            n.AimBone($"Bip01_{side}_UpperArm", $"Bip01_{side}_Forearm", (feet + outw * 0.12f + Vector3.Down * 0.12f).Normalized(), w);
            n.AimBone($"Bip01_{side}_Forearm", $"Bip01_{side}_Hand", (feet - outw * 0.03f + Vector3.Down * 0.08f).Normalized(), w);
            n.AimBone($"Bip01_{side}_Hand", $"Bip01_{side}_Finger0", (feet + Vector3.Down * 0.15f).Normalized(), w * 0.8f);
        }
    }

    void PerchPose(NpcHuman n)
    {
        n.AimBone("Bip01_L_Thigh", "Bip01_L_Calf", _thighL, 1);
        n.AimBone("Bip01_R_Thigh", "Bip01_R_Calf", _thighR, 1);
        n.AimBone("Bip01_L_Calf", "Bip01_L_Foot", _calfL, 1);
        n.AimBone("Bip01_R_Calf", "Bip01_R_Foot", _calfR, 1);
        if (_seat is { } seat && n.BonePos("Bip01_Pelvis") is { } pelvis) n.GlobalPosition += seat - pelvis;
    }

    /// <summary>SCP-049-2's walk (user 2026-12-11): slow, hunched over, head lolling, arms hanging dead and swinging.</summary>
    static void Shamble(NpcHuman n)
    {
        if (n.IsDead || n.KnockedOut > 0) return;
        var f = n.Forward3(); var r = f.Cross(Vector3.Up);
        float t = (float)Time.GetTicksMsec() / 1000f + n.GetInstanceId() % 7;
        n.AimBone("Bip01_Spine1", "Bip01_Spine2", (Vector3.Up * 0.8f + f * 0.5f).Normalized(), 0.9f);
        n.AimBone("Bip01_Neck", "Bip01_Head", (Vector3.Up * 0.6f + f * 0.45f + r * (0.35f + 0.1f * Mathf.Sin(t * 1.3f))).Normalized(), 1);
        float sw = 0.25f * Mathf.Sin(n.Frame * 0.5f);
        n.AimBone("Bip01_L_UpperArm", "Bip01_L_Forearm", (Vector3.Down + f * (0.2f + sw) - r * 0.12f).Normalized(), 0.95f);
        n.AimBone("Bip01_R_UpperArm", "Bip01_R_Forearm", (Vector3.Down + f * (0.2f - sw) + r * 0.12f).Normalized(), 0.95f);
        n.AimBone("Bip01_L_Forearm", "Bip01_L_Hand", (Vector3.Down + f * 0.3f).Normalized(), 0.9f);
        n.AimBone("Bip01_R_Forearm", "Bip01_R_Hand", (Vector3.Down + f * 0.3f).Normalized(), 0.9f);
    }
    float _lieYaw;
    bool _vanished;
    readonly List<AudioStreamPlayer?> _vanishSfx = new();
    static readonly bool _photoShots = System.Array.Exists(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--annex-shots"));
    static readonly bool StepLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0;
    static float BodyLift => float.TryParse(System.Environment.GetEnvironmentVariable("B22LIFT"), out var v) ? v : 0.64f;   // the model hangs this far under the NPC's origin

    void PlaceBody()
    {
        if (_rising == null || _drawerOut < 0) return;
        var d = _drawers[_drawerOut];
        var outDir = d.Basis * new Vector3(0, 0, -1);
        _trayTop = d.Position + new Vector3(0, -0.3f + 0.02f, 0) - outDir * 0.1f;   // the feet at the front, the head toward the wall
        _rising.GlobalPosition = W(_trayTop + Vector3.Up * BodyLift);
    }

    void DrawerTick(float ft)
    {
        if (_drawerOut < 0) return;
        var d = _drawers[_drawerOut];
        float t0 = _drawerT;
        _drawerT += ft;
        var outDir = d.Basis * new Vector3(0, 0, -1);
        bool Past(float t) => t0 < t && _drawerT >= t;
        // 1. the drawer runs out on its rollers, the body riding it
        float slid = OutD * Mathf.SmoothStep(0, 1, Mathf.Clamp(_drawerT / SlideT, 0, 1));
        if (_drawerT >= BackT0) slid = OutD * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp((_drawerT - BackT0) / (BackT1 - BackT0), 0, 1)));
        d.Position = _drawerHome + outDir * slid;
        if (_tray != null) _tray.Scale = new Vector3(1, 1, Mathf.Max(0.001f, slid));
        if (Past(SlideT)) Sound("SFX\\Door\\DoorClose1.ogg", d.Position, 10, 0.6f);   // the stop
        if (_rising != null && GodotObject.IsInstanceValid(_rising))
        {
            var n = _rising;
            if (_drawerT < SitT0) PlaceBody();
            // 2b. ... or it doesn't: it lifts its head, shudders, and lies back down dead
            else if (!_willRise)
            {
                PlaceBody();
                if (_drawerT < SitT1) n.SetFrame(19 - 3 * Mathf.Sin(Mathf.Pi * (_drawerT - SitT0) / (SitT1 - SitT0)) + (Rand(0, 3) == 0 ? 0.3f : 0));
                else n.SetFrame(19);
                if (Past(SitT0)) Sound("SFX\\SCP\\049\\0492Breath.ogg", _trayTop, 6, 0.8f);
                if (Past(SitT1)) GD.Print("[022] the body on the tray went still");
                if (_drawerT >= BackT0 - ft) { _rising = null; n.QueueFree(); A.Humans.Remove(n); }
            }
            // 2. it sits up on the tray
            else if (_drawerT < SitT1) { PlaceBody(); n.SetFrame(Mathf.Lerp(19, 12, (_drawerT - SitT0) / (SitT1 - SitT0))); }
            // (user 2026-12-11: "his upper body moves up and then he turns his lower body to sort of sit on the edge
            // of the tray and then he steps off the tray and onto the floor") - the legs are posed in code (CB's
            // Class-D has no such animation): PoseHook bends thighs and calves, and pins the pelvis to a seat point.
            // 3. turns on the tray: the hips swing round to the tray's side edge, the knees bend over it
            else if (_drawerT < SwingT1)
            {
                if (n.PoseHook == null || n.PoseHook == (System.Action<NpcHuman>)LiePose) BeginPerch(n, d, outDir);
                float k = Mathf.SmoothStep(0, 1, (_drawerT - SitT1) / (SwingT1 - SitT1));
                n.Yaw = Mathf.Lerp(_faceA, _faceB, k);
                _seat = _seatA.Lerp(_seatB, k);
                var f = n.Forward3();
                _thighL = _thighR = f;
                _calfL = _calfR = f.Slerp(Vector3.Down, k);   // the knees bend as the legs come over the edge
                if (Past(SitT1 + 20)) Sound("SFX\\Door\\Door2Close1.ogg", _trayTop, 6, 0.25f);   // the tray creaks
            }
            // 4. sits on the edge a moment, feet hanging, swaying
            else if (_drawerT < PerchT1)
            {
                var f = n.Forward3();
                float sway = 0.12f * Mathf.Sin((_drawerT - SwingT1) * 0.12f);
                _thighL = _thighR = f;
                _calfL = (Vector3.Down + f * sway).Normalized(); _calfR = (Vector3.Down - f * sway).Normalized();
                _seat = _seatB;
            }
            // 5. off the tray. A bottom drawer: one foot down to the floor, then the other, the hips coming off the
            // edge. A higher one (user 2026-12-11: they were "floating just outside the door", stepping onto air):
            // it scoots to the edge, legs hanging, and drops to the floor, landing on its feet.
            else if (_drawerT < Step2T)
            {
                var f = n.Forward3();
                float k1 = Mathf.SmoothStep(0, 1, Mathf.Clamp((_drawerT - PerchT1) / (Step1T - PerchT1), 0, 1));
                float k2 = Mathf.Clamp((_drawerT - Step1T) / (Step2T - Step1T), 0, 1);
                bool high = L(_seatB).Y > 0.75f;
                if (high)
                {
                    _thighL = _thighR = f.Slerp(Vector3.Down, k2 > 0 ? 1 : 0.35f * k1);
                    _calfL = _calfR = Vector3.Down;
                }
                else
                {
                    _thighR = f.Slerp(Vector3.Down, k1); _calfR = (Vector3.Down + f * 0.15f * (1 - k1)).Normalized();
                    _thighL = f.Slerp(Vector3.Down, Mathf.SmoothStep(0, 1, k2)); _calfL = Vector3.Down;
                }
                if (k2 <= 0) _seat = _seatB + f * ((high ? 0.22f : 0.12f) * k1);   // edging forward off the tray
                else
                {
                    if (_seat != null) { _dropFrom = L(n.GlobalPosition); _seat = null; }
                    // where the origin has to be for the lower foot to stand on the floor, in this pose
                    float foot = Mathf.Min(L(n.BonePos("Bip01_L_Foot") ?? n.GlobalPosition).Y, L(n.BonePos("Bip01_R_Foot") ?? n.GlobalPosition).Y);
                    float ground = L(n.GlobalPosition).Y + (FootY - foot);
                    var to = _dropFrom + L(Root.GlobalPosition + f * (high ? 0.35f : 0.25f)) - L(Root.GlobalPosition);
                    float kk = high ? k2 * k2 : Mathf.SmoothStep(0, 1, k2);   // a fall speeds up; a step doesn't
                    var p = _dropFrom.Lerp(to, high ? k2 : kk);
                    p.Y = Mathf.Lerp(_dropFrom.Y, ground, kk);
                    if (k2 >= 1) p.Y = ground;
                    n.GlobalPosition = W(p);
                }
            }
            if (_willRise && Past(SitT0)) Sound("SFX\\SCP\\049\\0492Breath.ogg", _trayTop, 8, 1f);
            if (_willRise && Past(Step1T)) Sound("SFX\\Step\\Step1.ogg", _trayTop with { Y = 0.1f }, 8, 1f);
            if (_willRise && (Past(PerchT1) || Past(Step1T) || Past(Step2T - 1)) && StepLog) GD.Print($"[022] step t={_drawerT / 70:0.0}s pelvis {L(n.BonePos("Bip01_Pelvis") ?? default).Y:0.00} feet {L(n.BonePos("Bip01_L_Foot") ?? default).Y:0.00}/{L(n.BonePos("Bip01_R_Foot") ?? default).Y:0.00} origin {L(n.GlobalPosition).ToString("0.00")}");
            if (_willRise && Past(Step2T) && L(_seatB).Y > 0.75f) Sound("SFX\\General\\BodyFall.ogg", _trayTop with { Y = 0.1f }, 10, 0.5f);   // the landing
            if (_willRise && Past(Step2T)) { Sound("SFX\\Step\\Step2.ogg", _trayTop with { Y = 0.1f }, 8, 1f); _rising = null; n.PoseHook = null; Release(n); }
        }
        if (_drawerT >= BackT1)
        {
            d.Position = _drawerHome;
            _tray?.QueueFree(); _tray = null;
            _drawerOut = -1;
        }
    }

    /// <summary>On its feet: it walks for the vault door, which opens for it.</summary>
    /// <summary>On its feet: solid, its shambling walk, who it counts as.</summary>
    void Up(NpcHuman n)
    {
        n.State = 0; n.Gravity = true; n.CollisionLayer = 8; n.CollisionMask = 1u | DoorNode.DoorLayer | 4;
        n.SpeedScale = 0.55f; n.PoseHook = Shamble; n.Undying = true;
        n.Role = HumanRole.ClassD; n.KeyLevel = 0; n.NoKeyDoors = true; n.NoGroup = true; n.ScpTag = "022-1";   // the dead work buttons, not readers or scanners
    }

    void LeadOut(NpcHuman n)
    {
        // round the autopsy table, not into it (user 2026-12-11: they got stuck on it walking straight for the vault):
        // the table is x -0.05..0.85, z 10.55..12.65
        var pts = new List<Vector3>();
        var at = L(n.GlobalPosition);
        if (at.X > 1.15f) { if (at.Z > 10.2f) pts.Add(new Vector3(1.5f, 0, 10.0f)); }   // east of it: down its east side, past its foot
        else if (at.X > -0.4f && at.Z > 10.2f) pts.Add(new Vector3(-0.8f, 0, Mathf.Max(at.Z, 13.2f)));   // behind it: across to its west side first
        pts.Add(VaultAt + new Vector3(0, 0, 0.8f)); pts.Add(VaultAt + new Vector3(0, 0, -1.6f));
        n.GoVia(pts.Select(W).Append(W(AnnexWorld.DoorInside)).Append(W(AnnexWorld.DoorOutside)).ToArray());
    }

    void Release(NpcHuman n)
    {
        Up(n); LeadOut(n);
        GD.Print($"[022] SCP-022-1 #{_walkers.Count + 1} is up and walking");
        _walkers.Add(new Walker { N = n, Life = _shortLife ? 70 * 3 : 70 * Rnd(200, 320) });
        _vault.Locked = false;
        _vault.NpcOpen();
        _closeT = 70 * 12;
        if (PlayerInside) Say("A heavy bolt slides back. The vault door begins to open.", 4);
    }

    static readonly bool WalkLog = System.Environment.GetEnvironmentVariable("WALK022") == "1";
    int _wl;
    void Walkers(float ft)
    {
        // the vault shuts and locks behind them
        // (the vault stands open now: it's no longer shut and locked behind them)
        foreach (var w in _walkers)
        {
            if (w.Burned || !GodotObject.IsInstanceValid(w.N) || w.N.IsDead) continue;
            var l = L(w.N.GlobalPosition);
            if (WalkLog && (_wl += 1) % 70 == 0) GD.Print($"[022] walker at {l.ToString("0.00")}");
            // through the vault door: the igniter fires if it's armed
            if (!w.Out && l.Z < Vz - 0.4f)
            {
                w.Out = true;
                if (_armed && _burnT <= 0) Burst();
            }
            if (w.Burned) continue;
            // out of the morgue they shamble on, aimless (user 2026-12-11: they stopped once outside the chamber -
            // the brain idles an NPC with no way out it can plan, e.g. in the annex wing): a new place every time
            // the last one's reached, routed when the map's network reaches it
            if (w.Out && w.N.RouteLeft == 0 && w.N.KnockedOut <= 0)
            {
                if ((w.IdleT += ft) > 70 * (1.5f + (w.N.GetInstanceId() % 3)))
                {
                    w.IdleT = 0;
                    if (ScpcbD.World.Npcs.Population.WanderPoint(w.N) is { } wp)
                    {
                        var route = ScpcbD.World.Npcs.Population.Route(w.N, w.N.GlobalPosition, wp);
                        w.N.GoVia(route is { Count: > 0 } ? route.ToArray() : new[] { wp });
                        if (WalkLog) GD.Print($"[022] walker wanders to {L(wp).ToString("0.0")} ({route?.Count ?? 0} pts)");
                    }
                }
            }
            else w.IdleT = 0;
            // a drawer body can't hurt: everything is shrugged off; health topped up all the same
            w.N.Health = 100; w.N.Fear = 0; w.N.KnockedOut = 0;
            if ((w.Life -= ft) <= 0)
            {
                w.N.Undying = false;
                w.N.Die(true);
                if (w.N.GlobalPosition.DistanceTo(Player.GlobalPosition) < 6) Say("The corpse stops mid-step and folds to the floor. It doesn't get up again.", 4);
            }
        }
        _walkers.RemoveAll(w => !GodotObject.IsInstanceValid(w.N));
        // they breathe like SCP-049-2 (user 2026-12-11: "zombie like sounds like scp-049-2 instances have")
        foreach (var w in _walkers)
        {
            if (w.N.IsDead)
            {
                // dead again for good (user 2026-12-11): flat on its back and still - no shamble pose, no breath
                if (w.N.PoseHook != null) { w.N.PoseHook = null; w.N.SpeedScale = 1; }
                if (w.Breath != null && GodotObject.IsInstanceValid(w.Breath)) { w.Breath.Stop(); w.Breath.QueueFree(); w.Breath = null; }
                continue;
            }
            if (w.Burned) continue;
            if (w.Breath == null || !GodotObject.IsInstanceValid(w.Breath) || !w.Breath.Playing)
                w.Breath = Sfx.Play3D(w.N, "SFX\\SCP\\049\\0492Breath.ogg", 9f, 0.9f);
        }
        ThrowTick(ft);
        // standing in one's way: it grabs you and throws you aside
        var blocker = _walkers.FirstOrDefault(w => !w.Burned && GodotObject.IsInstanceValid(w.N) && !w.N.IsDead && w.N.GlobalPosition.DistanceTo(Player.GlobalPosition) < 1.0f
            && w.N.Forward3().Dot((Player.GlobalPosition - w.N.GlobalPosition).Normalized()) > 0.4f);
        _blockT = blocker != null ? _blockT + ft : 0;
        if (blocker != null && _blockT > 70 * 1.0f) { _blockT = 0; Throw(blocker.N); }
    }

    /// <summary>It grabs you (both hands, the shove), lifts, and flings you aside (user 2026-12-11: "a throwing
    /// animation"): the player flies along an arc for half a second, the view tumbling, then lands hard.</summary>
    void Throw(NpcHuman n)
    {
        var p = Player;
        n.StartPunch(p.GlobalPosition + Vector3.Up * 1.2f, true);
        var side = n.Forward3().Cross(Vector3.Up).Normalized() * (Rand(0, 1) == 0 ? 1 : -1);
        var dir = (side + (p.GlobalPosition - n.GlobalPosition).Normalized() * 0.5f).Normalized();
        var from = p.GlobalPosition + Vector3.Up * 0.5f;
        float dist = 2.2f;
        var hit = p.GetWorld3D().DirectSpaceState.Cast(Ray.Q(from, from + dir * dist, 1));
        if (hit.Count > 0) dist = Mathf.Max(0, from.DistanceTo((Vector3)hit["position"]) - 0.4f);
        _throwFrom = p.GlobalPosition; _throwTo = p.GlobalPosition + dir * dist; _throwT = 0.0001f;
        Sound("SFX\\SCP\\049\\0492Breath.ogg", L(n.GlobalPosition), 8, 1f);
        Sfx.Play2D(Root, $"SFX\\Character\\D9341\\Damage{Rand(1, 9)}.ogg", 0.9f);
        Say("Cold hands close on your arms. The corpse lifts you like nothing and hurls you out of its way.", 4);
    }

    Vector3 _throwFrom, _throwTo;
    float _throwT;
    const float ThrowLift = 70 * 0.25f, ThrowFly = 70 * 0.5f;

    void ThrowTick(float ft)
    {
        if (_throwT <= 0) return;
        var p = Player;
        _throwT += ft;
        p.Playable = false;
        if (_throwT < ThrowLift)   // lifted off the floor in its grip
            p.GlobalPosition = _throwFrom + Vector3.Up * (0.35f * _throwT / ThrowLift);
        else if (_throwT < ThrowLift + ThrowFly)
        {
            float k = (_throwT - ThrowLift) / ThrowFly;
            p.GlobalPosition = _throwFrom.Lerp(_throwTo, k) + Vector3.Up * (0.35f * (1 - k) + 0.6f * Mathf.Sin(Mathf.Pi * k));
            p.CameraShake = Mathf.Max(p.CameraShake, 6);
        }
        else
        {
            p.GlobalPosition = _throwTo;
            p.Injuries += 0.45f;
            p.CameraShake = Mathf.Max(p.CameraShake, 10);
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 120);
            Sound("SFX\\General\\BodyFall.ogg", L(p.GlobalPosition), 6, 1f);
            if (p.KillTimer >= 0) p.Playable = true;
            _throwT = 0;
        }
    }

    // ---------------------------------------------------------------- displaced matter

    int _displaceScan;

    void Displace(float ft)
    {
        // which items lie in the morgue: every half second (perf 2026-12-16: all ~6,700 of the facility's items every
        // frame); the 183 s count below still runs every frame
        if (--_displaceScan <= 0)
        {
        _displaceScan = 35;
        foreach (var it in Facility.Items)
        {
            if (it.Data.Picked || !GodotObject.IsInstanceValid(it) || _due.Any(d => d.item == it)) continue;
            var l = L(it.GlobalPosition);
            bool inMorgue = InsideLocal(l) && l.Z > Vz + WallT / 2 + 0.1f && l.Y < MorgueH;
            if (!inMorgue) { _inside.Remove(it); continue; }
            if (!_inside.ContainsKey(it)) _inside[it] = 0;
        }
        }
        foreach (var it in _inside.Keys.ToList())
        {
            if (!GodotObject.IsInstanceValid(it) || it.Data.Picked) { _inside.Remove(it); continue; }
            _inside[it] += ft;
            if (_inside[it] >= 70 * 183) { _inside.Remove(it); Decay(it); }
        }
    }

    /// <summary>183 seconds in the morgue, and the thing is in the storeroom above, aged.</summary>
    void Decay(ItemNode it)
    {
        GD.Print($"[022] {it.Data.Name} displaced to the storeroom");
        string name = it.Data.Name, temp = it.Data.TempName;
        float st = it.Data.State;
        Facility.RemoveItem(it);
        var at = DropAt + new Vector3(Rnd(-0.5f, 0.5f), 0.1f, Rnd(-0.4f, 0.4f));
        ItemNode made;
        if (temp.StartsWith("key") && temp.Length <= 4) made = Item("Corroded Key Card", "misc", at);
        else if (temp is "paper" or "adoc") made = Item("Rotted Document", "adoc", at);
        else { made = Item(name, temp, at); made.Data.State = 0; made.Data.State2 = 0; }
        if (made.Data.Name.StartsWith("Corroded")) made.Data.Name = "Corroded Key Card";
        if (PlayerInside && PlayerLocal.Y > UpY - 0.5f && DistTo(DropAt) < 8) Say("Something thumps onto the floorboards by the rusty stain.", 3);
        _ = st;
    }

    public override string Describe() => $"breaker {(_breaker ? "on" : "TRIPPED")} {(_armed ? "ARMED" : "")} walkers {_walkers.Count(w => !w.Burned && GodotObject.IsInstanceValid(w.N) && !w.N.IsDead)} burnt {_burnt} next {_nextT / 70:0}s inside {_inside.Count}";

    public override void Test(string arg)
    {
        if (arg.StartsWith("drawer") && arg.Contains('@') && int.TryParse(arg[(arg.IndexOf('@') + 1)..], out int which))
        {   // drawer@N / drawerdie@N: a chosen drawer (column * 3 + row, row 0 = bottom)
            _started = true; _nextT = 70 * 999; bool rise = !arg.StartsWith("drawerdie"); _forceRise = rise; OpenDrawer(which);
            if (!rise) _willRise = false;
            return;
        }
        switch (arg)
        {
            case "emerge": _started = true; _nextT = 0; break;
            case "drawerdies": _shortLife = true; goto case "drawer";
            case "drawer": _forceRise = true; _started = true; _nextT = 70 * 999; OpenDrawer(6 * 3 + 1); break;   // back wall, middle column, middle row
            case "drawerdie": _started = true; _nextT = 70 * 999; OpenDrawer(6 * 3 + 1); _willRise = false; break;
            case "npcin": { var d = Human(NpcHuman.Kind.ClassD, new Vector3(0.5f, 0.1f, Vz - 1.5f), 0, "D-022test"); d.PlaceAt(ToBlitz(W(new Vector3(0.5f, 0.3f, Vz + 2.5f)))); break; }   // a Class-D put in the morgue: gone next tick
            case "enter": Player.Teleport(W(new Vector3(0, 0.1f, Vz + 2f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
            case "arm": _breaker = true; _armed = true; _started = true; _nextT = 0; break;
            case "burst": Burst(); break;
            case "decay": foreach (var k in _inside.Keys.ToList()) _inside[k] = 70 * 183; break;
            case "drop":
            case "dropdecay":
                var it = Item("9V Battery", "bat", new Vector3(-2.5f, 0.3f, 9.5f));
                it.Data.State = 100;
                var card = Item("Level 3 Key Card", "key3", new Vector3(-2.2f, 0.3f, 9.8f));
                if (arg == "dropdecay") { _inside[it] = 70 * 181; _inside[card] = 70 * 181; }
                break;
        }
    }

    // ---------------------------------------------------------------- documents

    const string DocText = @"Item #: SCP-022

Object Class: Euclid

Special Containment Procedures: SCP-022 is sealed behind a vault door, kept locked except when an instance of SCP-022-1 appears. Automated systems are to incinerate each SCP-022-1 instance as it leaves SCP-022; the vault may then be unlocked for the cleanup crew. Should the automated systems fail, response teams are cleared to neutralize the instance by any means. Security cameras are to watch SCP-022 for SCP-022-1 at all times.

No living person may enter SCP-022 except on the order of Class-4 personnel, for testing.

Description: SCP-022 is a hospital morgue, relocated in its entirety to this facility after its original basement could no longer be sealed. Any living person who enters SCP-022 dies within seconds of no discernible cause; their body is afterwards found in one of SCP-022's drawers.

At irregular intervals one of the drawers opens and an SCP-022-1 instance - an animated human corpse - climbs out and attempts to leave. SCP-022-1 instances are not aggressive, but will remove anything that obstructs them with great force. They are unaffected by injury of any kind and cease activity after some minutes. Fire destroys them.

Inanimate matter left inside SCP-022 disappears after 183 seconds and reappears in the room directly above, showing signs of extreme age.";

    const string CleanupLog = @"022 CLEANUP LOG

- Igniter breaker tripped during the breach (power surge). Breaker panel: west wall.
  Reset the breaker, then ARM at the incinerator panel. The nozzle fires when the next one comes through.
- The breaker trips by itself about one time in four. CHECK IT.
- Do not stand under the nozzle. Do not stand in the doorway. Do not stand in front of them at all.
  Rodriguez tried to stop one with his body. He is in medical with two broken arms.
- Shooting them does nothing. Stop wasting ammunition.
- They stop on their own after a few minutes. Burn what's left.";

    const string StoreNote = @"STOREROOM 022-A (directly above SCP-022)

Anything that gets left in the morgue turns up on this floor after three minutes, give or take nothing. Always 183 seconds.

It comes back OLD. Batteries flat, paper rotten, keycards eaten through. Somebody's wristwatch came back rusted solid.

Do not put anything in there you want back.";
}
