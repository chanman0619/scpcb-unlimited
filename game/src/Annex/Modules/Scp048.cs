using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-048 "The Cursed SCP Number" (DrClef). An easter egg: an LCZ staff break room with an empty storage closet at the
/// back, "048" stencilled on its door and a blank catalog card on the shelf. The number is retired; nothing is kept here.
/// Anything dropped in the closet is gone for the rest of the run. Carry the card and small bad luck follows you - things
/// slip out of your pockets now and then, and card readers jam more often. The break room has the blender with the DO NOT
/// sign (Dr. Cortez) and a record player SCP-043 will play on.
/// </summary>
public sealed class Scp048 : AnnexModule
{
    public override string Number => "048";
    public override string Title => "The Cursed SCP Number";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 9f;
    public override int EntranceKey => 0;   // a break room: no containment (the number is retired), no card

    const float H = 2.8f;
    const float ClosetZ = 6.0f;             // break room z 0..6, the closet beyond
    readonly HashSet<ItemNode> _falling = new();
    ItemNode? _card;
    float _slipT = 70 * Rnd(90, 180), _fallT;
    int _vanished;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.6f, 0, 2.0f), new Vector3(1.0f, 1.2f, ClosetZ + 1.2f));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("officewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, ClosetZ), new Vector3(hw, 0, ClosetZ), H, wall, new AnnexKit.Hole(hw + 1.0f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(1.0f, 0, ClosetZ), 0);
        Kit.Light(new Vector3(0, H - 0.15f, 3.0f), new Color(1f, 0.96f, 0.88f), 0.9f, 7);
        Kit.Light(new Vector3(1.0f, H - 0.15f, 7.5f), new Color(0.9f, 0.92f, 1f), 0.35f, 4);
        BuildWhiteboard();
        BuildTable();
        BuildKitchen(hw);
        BuildCorners(hw);
        BuildCloset();
        Inventory.Dropped -= OnDropped; Inventory.Dropped += OnDropped;
        Electronics.Jams.Add(Jinx);
    }

    /// <summary>The whiteboard beside the closet door: aluminium frame, a marker tray, and "SCP-048" scrawled across it
    /// in blue marker over the ghosts of old rotas (whiteboard048.png). Nobody admits to writing it.</summary>
    void BuildWhiteboard()
    {
        float z = ClosetZ - WallT / 2;
        var c = new Vector3(-1.1f, 1.45f, z - 0.012f);
        var alu = AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.35f, 0.8f);
        Kit.Box(c + new Vector3(0, 0, 0.002f), new Vector3(1.5f, 1.0f, 0.012f), AnnexMesh.Solid(new Color(0.9f, 0.91f, 0.9f), 0.35f), 1f, false);
        // the board's face: the whole texture once across it, reading the right way round from the room (-z)
        var face = new StandardMaterial3D { AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath("whiteboard048.png")), Roughness = 0.35f, MetallicSpecular = 0.6f };
        AnnexMesh.Inst(new QuadMesh { Size = new Vector2(1.48f, 0.98f) }, face, Root, c + new Vector3(0, 0, -0.009f), new Vector3(0, 180, 0));
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(c + new Vector3(0, s * 0.51f, -0.002f), new Vector3(1.54f, 0.025f, 0.024f), alu, 1f, false);
            Kit.Box(c + new Vector3(s * 0.76f, 0, -0.002f), new Vector3(0.025f, 1.04f, 0.024f), alu, 1f, false);
        }
        Kit.Box(c + new Vector3(0, -0.54f, -0.035f), new Vector3(1.3f, 0.02f, 0.07f), alu, 1f, false);   // marker tray
        Kit.Box(c + new Vector3(0, -0.52f, -0.068f), new Vector3(1.3f, 0.03f, 0.006f), alu, 1f, false);
        var colors = new[] { new Color(0.1f, 0.2f, 0.6f), new Color(0.1f, 0.1f, 0.1f), new Color(0.7f, 0.1f, 0.1f) };
        for (int k = 0; k < 3; k++)
        {
            var m = Kit.Cylinder(c + new Vector3(-0.4f + k * 0.12f, -0.517f, -0.035f), 0.009f, 0.13f, AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.5f), false);
            m.RotationDegrees = new Vector3(0, 0, 90);
            var cap = Kit.Cylinder(c + new Vector3(-0.4f + k * 0.12f + 0.07f, -0.517f, -0.035f), 0.0105f, 0.03f, AnnexMesh.Solid(colors[k], 0.5f), false);
            cap.RotationDegrees = new Vector3(0, 0, 90);
        }
        // the blue one's lying uncapped on its own, cap nowhere to be seen
        Kit.Cylinder(c + new Vector3(0.35f, -0.517f, -0.035f), 0.009f, 0.13f, AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.5f), false).RotationDegrees = new Vector3(0, 20, 90);
        Kit.Box(c + new Vector3(0.12f, -0.51f, -0.035f), new Vector3(0.12f, 0.035f, 0.05f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.15f), 0.9f), 1f, false);   // eraser
        Click(c, 1.8f, () => Say("Someone's written SCP-048 across the whiteboard in a hurry. Nobody on the rota will say who.", 5));
    }

    /// <summary>The break table on four legs with its apron, four stacking chairs tucked round it facing in, one pushed
    /// back as if someone left in a hurry.</summary>
    void BuildTable()
    {
        var wood = AnnexKit.Mat("wood.jpg");
        var steel = AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.45f, 0.6f);
        var t = new Vector3(-1.2f, 0, 3.0f);
        Kit.Box(t + new Vector3(0, 0.74f, 0), new Vector3(1.4f, 0.04f, 0.9f), wood, 1f, false);
        Kit.Box(t + new Vector3(0, 0.74f, 0), new Vector3(1.42f, 0.03f, 0.92f), AnnexMesh.Solid(new Color(0.25f, 0.2f, 0.15f), 0.6f), 1f, false);   // edge banding
        foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
                Kit.Box(t + new Vector3(sx * 0.64f, 0.36f, sz * 0.39f), new Vector3(0.04f, 0.72f, 0.04f), steel, 1f, false);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(t + new Vector3(0, 0.68f, s * 0.39f), new Vector3(1.26f, 0.07f, 0.02f), steel, 1f, false);
            Kit.Box(t + new Vector3(s * 0.64f, 0.68f, 0), new Vector3(0.02f, 0.07f, 0.74f), steel, 1f, false);
        }
        Kit.Collider(t + new Vector3(0, 0.38f, 0), new Vector3(1.4f, 0.76f, 0.9f));
        // chairs at the long sides, seats toward the table (model faces -z: yaw 180 faces +z)
        foreach (var (x, z, yaw) in new[] { (-0.35f, 2.25f, 180f), (0.35f, 2.2f, 172f), (-0.35f, 3.75f, 0f), (0.38f, 3.95f, -18f) })
        {
            Model("chair048", t + new Vector3(x, 0, z - 3.0f), yaw, false);
            Kit.Collider(t + new Vector3(x, 0.4f, z - 3.0f), new Vector3(0.46f, 0.8f, 0.46f), yaw);
        }
        Doc("Memo: SCP-048", Memo, t + new Vector3(-0.25f, 0.785f, -0.15f));
        // on the table: a fruit bowl with one browning banana, a napkin holder, a ring of coffee
        Kit.Cylinder(t + new Vector3(0.35f, 0.79f, 0.1f), 0.12f, 0.06f, AnnexMesh.Solid(new Color(0.8f, 0.78f, 0.7f), 0.4f), false);
        AnnexMesh.Tube(Root, new[] { t + new Vector3(0.28f, 0.83f, 0.08f), t + new Vector3(0.35f, 0.81f, 0.12f), t + new Vector3(0.43f, 0.83f, 0.09f) }, k => 0.016f * Mathf.Sin(Mathf.Pi * (0.15f + 0.7f * k)), AnnexMesh.Solid(new Color(0.75f, 0.62f, 0.2f), 0.7f), 8, 6);
        Kit.Box(t + new Vector3(-0.1f, 0.8f, -0.25f), new Vector3(0.12f, 0.08f, 0.05f), AnnexMesh.Solid(new Color(0.7f, 0.7f, 0.72f), 0.4f, 0.7f), 1f, false);
        Kit.Box(t + new Vector3(-0.1f, 0.81f, -0.25f), new Vector3(0.11f, 0.09f, 0.035f), AnnexMesh.Solid(new Color(0.97f, 0.97f, 0.95f), 0.9f), 1f, false);
        Kit.Cylinder(t + new Vector3(0.5f, 0.7612f, -0.25f), 0.04f, 0.0005f, AnnexMesh.Solid(new Color(0.3f, 0.2f, 0.12f), 0.9f), false);
    }

    /// <summary>The kitchen counter down the right wall: base cupboards with doors and handles, a worktop, a sink and tap,
    /// the coffee machine, a microwave, the blender with Dr. Cortez's sign; a fridge at the end with magnets and notes.</summary>
    void BuildKitchen(float hw)
    {
        var carcass = AnnexMesh.Solid(new Color(0.75f, 0.72f, 0.66f), 0.6f);
        var door = AnnexMesh.Solid(new Color(0.8f, 0.77f, 0.7f), 0.55f);
        var top = AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.45f);
        var chrome = AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.3f, 0.85f);
        var dark = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f);
        float x = hw - 0.33f, z0 = 1.3f, z1 = 3.9f;
        Kit.Box(new Vector3(x + 0.02f, 0.44f, (z0 + z1) / 2), new Vector3(0.58f, 0.78f, z1 - z0), carcass, 1f, true);
        Kit.Box(new Vector3(x - 0.02f, 0.05f, (z0 + z1) / 2), new Vector3(0.55f, 0.1f, z1 - z0 - 0.02f), dark, 1f, false);   // kickboard (set back)
        Kit.Box(new Vector3(x - 0.01f, 0.88f, (z0 + z1) / 2), new Vector3(0.66f, 0.04f, z1 - z0 + 0.02f), top, 1f, true);
        for (int k = 0; k < 4; k++)
        {
            float zc = z0 + 0.325f + k * 0.65f;
            Kit.Box(new Vector3(x - 0.272f, 0.5f, zc), new Vector3(0.02f, 0.66f, 0.62f), door, 1f, false);
            Kit.Box(new Vector3(x - 0.29f, 0.74f, zc + (k % 2 == 0 ? 0.24f : -0.24f)), new Vector3(0.02f, 0.02f, 0.12f), chrome, 1f, false);
        }
        // the sink and tap
        var sink = new Vector3(x - 0.02f, 0.9f, 3.3f);
        Kit.Box(sink + new Vector3(0, 0.002f, 0), new Vector3(0.44f, 0.004f, 0.5f), chrome, 1f, false);
        Kit.Box(sink + new Vector3(0, 0.006f, 0), new Vector3(0.38f, 0.004f, 0.42f), AnnexMesh.Solid(new Color(0.35f, 0.36f, 0.38f), 0.3f, 0.8f), 1f, false);
        AnnexMesh.Tube(Root, new[] { sink + new Vector3(0.2f, 0, 0), sink + new Vector3(0.2f, 0.28f, 0), sink + new Vector3(0.08f, 0.3f, 0), sink + new Vector3(0.04f, 0.22f, 0) }, _ => 0.012f, chrome, 10, 6);
        // the coffee machine and its carafe
        var cm = new Vector3(x + 0.05f, 0.9f, 2.55f);
        Kit.Box(cm + new Vector3(0.05f, 0.18f, 0), new Vector3(0.2f, 0.36f, 0.22f), dark, 1f, false);
        Kit.Box(cm + new Vector3(-0.07f, 0.33f, 0), new Vector3(0.18f, 0.06f, 0.2f), dark, 1f, false);
        Kit.Cylinder(cm + new Vector3(-0.08f, 0.08f, 0), 0.06f, 0.15f, new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.12f, 0.06f, 0.75f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f }, false);
        Kit.Box(cm + new Vector3(-0.155f, 0.25f, 0.06f), new Vector3(0.004f, 0.01f, 0.01f), AnnexMesh.Solid(new Color(1f, 0.2f, 0.1f), 0.4f, 0, 2f), 1f, false);
        // microwave on the worktop at the far end
        var mw = new Vector3(x + 0.05f, 0.9f, 1.55f);
        Kit.Box(mw + new Vector3(0, 0.15f, 0), new Vector3(0.36f, 0.3f, 0.46f), AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.83f), 0.5f), 1f, false);
        Kit.Box(mw + new Vector3(-0.181f, 0.15f, 0.04f), new Vector3(0.004f, 0.22f, 0.3f), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.2f), 1f, false);
        Kit.Box(mw + new Vector3(-0.181f, 0.15f, -0.17f), new Vector3(0.004f, 0.24f, 0.08f), dark, 1f, false);
        // the blender with the DO NOT sign, a mug
        Model("blender048", new Vector3(x, 0.9f, 2.05f), -90);
        Kit.Prop("GFX\\map\\Props\\mug.x", new Vector3(x - 0.05f, 0.9f, 2.85f), 30, 1f, false);
        Click(new Vector3(x, 1.1f, 2.05f), 1.3f, () => Say("Taped on: DO NOT. - Dr. Cortez. Someone has added underneath, in different pen: 'he means it.'", 5));
        // the fridge at the near end of the counter, notes stuck to the door
        var fr = new Vector3(hw - 0.36f, 0, 0.75f);
        Kit.Box(fr + new Vector3(0, 0.9f, 0), new Vector3(0.68f, 1.8f, 0.7f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.88f), 0.45f), 1f, true);
        Kit.Box(fr + new Vector3(-0.343f, 1.22f, 0), new Vector3(0.006f, 0.02f, 0.66f), dark, 1f, false);   // the freezer seam
        foreach (float y in new[] { 1.45f, 0.95f }) Kit.Box(fr + new Vector3(-0.36f, y, 0.26f), new Vector3(0.03f, 0.25f, 0.03f), chrome, 1f, false);
        var paper = AnnexMesh.Solid(new Color(0.97f, 0.96f, 0.88f), 0.9f);
        foreach (var (y, z, rot) in new[] { (1.55f, -0.1f, 4f), (1.0f, 0.05f, -6f), (0.8f, -0.18f, 3f) })
            Kit.Box(fr + new Vector3(-0.3445f, y, z), new Vector3(0.002f, 0.2f, 0.15f), paper, 1f, false).RotationDegrees = new Vector3(rot, 0, 0);
    }

    /// <summary>The rest of the room: the vending machine, the sideboard with SCP-043's record player, a notice board, the
    /// clock (stopped), a bin.</summary>
    void BuildCorners(float hw)
    {
        var wood = AnnexKit.Mat("wood.jpg");
        var dark = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f);
        Model("vending", new Vector3(-hw + 0.45f, 0, 1.4f), -90, true);
        // the sideboard: a carcass with two doors and a plinth, the record player on top, records leaning beside it
        var sb = new Vector3(hw - 0.3f, 0, 4.8f);
        Kit.Box(sb + new Vector3(0.02f, 0.42f, 0), new Vector3(0.5f, 0.76f, 1.2f), wood, 1f, true);
        Kit.Box(sb + new Vector3(0, 0.8f, 0), new Vector3(0.56f, 0.03f, 1.24f), wood, 1f, false);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(sb + new Vector3(-0.235f, 0.43f, s * 0.3f), new Vector3(0.02f, 0.6f, 0.57f), AnnexMesh.Solid(new Color(0.4f, 0.28f, 0.18f), 0.6f), 1f, false);
            Kit.Cylinder(sb + new Vector3(-0.255f, 0.6f, s * 0.05f), 0.012f, 0.02f, AnnexMesh.Solid(new Color(0.7f, 0.6f, 0.3f), 0.3f, 0.8f), false).RotationDegrees = new Vector3(0, 0, 90);
        }
        Kit.Box(sb + new Vector3(0.02f, 0.025f, 0), new Vector3(0.46f, 0.05f, 1.16f), dark, 1f, false);
        var tt = Model("turntable043", sb + new Vector3(0, 0.815f, 0), -90);
        Scp043.Register(() => W(sb + new Vector3(0, 0.965f, 0)), (Node3D)tt.FindChild("Platter", true, false)!);
        for (int k = 0; k < 4; k++)
            Kit.Box(sb + new Vector3(0.05f, 0.97f, 0.4f + k * 0.03f), new Vector3(0.31f, 0.31f, 0.004f), AnnexMesh.Solid(new Color(0.2f + k * 0.12f, 0.15f, 0.25f - k * 0.04f), 0.8f), 1f, false).RotationDegrees = new Vector3(-12, 0, 0);
        // the notice board on the left wall, pinned with notes and a fire-drill notice
        var nb = new Vector3(-hw + 0.02f, 1.5f, 3.6f);
        Kit.Box(nb, new Vector3(0.025f, 0.8f, 1.2f), AnnexMesh.Solid(new Color(0.6f, 0.45f, 0.3f), 0.95f), 1f, false);
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(nb + new Vector3(0.005f, s * 0.41f, 0), new Vector3(0.035f, 0.03f, 1.24f), wood, 1f, false);
            Kit.Box(nb + new Vector3(0.005f, 0, s * 0.61f), new Vector3(0.035f, 0.85f, 0.03f), wood, 1f, false);
        }
        var rng = new System.Random(480);
        var pins = new[] { new Color(0.8f, 0.1f, 0.1f), new Color(0.1f, 0.4f, 0.8f), new Color(0.9f, 0.8f, 0.1f) };
        for (int k = 0; k < 6; k++)
        {
            var at = nb + new Vector3(0.015f, (float)rng.NextDouble() * 0.5f - 0.25f, -0.45f + k * 0.18f);
            Kit.Box(at, new Vector3(0.002f, 0.2f + (float)rng.NextDouble() * 0.08f, 0.15f), AnnexMesh.Solid(k == 2 ? new Color(1f, 0.95f, 0.55f) : new Color(0.96f, 0.96f, 0.92f), 0.9f), 1f, false).RotationDegrees = new Vector3((float)rng.NextDouble() * 10 - 5, 0, 0);
            Kit.Cylinder(at + new Vector3(0.008f, 0.08f, 0), 0.008f, 0.012f, AnnexMesh.Solid(pins[k % 3], 0.4f), false).RotationDegrees = new Vector3(0, 0, 90);
        }
        Kit.Plate("FIRE ASSEMBLY POINT\nLCZ YARD 3", nb + new Vector3(0.016f, 0.2f, 0.4f), 90, 0.25f, AnnexPlates.Style.Steel);
        // the clock on the wall beside the door (the doorway runs up to 2.47 m: over it the clock hung in the opening) - stopped at 4:08
        var clk = new Vector3(1.4f, 2.2f, WallT + 0.016f);
        Kit.Cylinder(clk, 0.17f, 0.03f, AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.15f), 0.4f), false).RotationDegrees = new Vector3(90, 0, 0);
        Kit.Cylinder(clk + new Vector3(0, 0, 0.016f), 0.15f, 0.004f, AnnexMesh.Solid(new Color(0.95f, 0.95f, 0.93f), 0.5f), false).RotationDegrees = new Vector3(90, 0, 0);
        for (int h = 0; h < 12; h++)
        {
            float a = h * Mathf.Tau / 12;
            Kit.Box(clk + new Vector3(Mathf.Sin(a) * 0.125f, Mathf.Cos(a) * 0.125f, 0.0195f), new Vector3(0.008f, 0.022f, 0.002f), dark, 1f, false).RotationDegrees = new Vector3(0, 0, -Mathf.RadToDeg(a));
        }
        foreach (var (len, deg) in new[] { (0.07f, 4 * 30f + 4), (0.11f, 8 * 6f) })
        {
            float a = Mathf.DegToRad(deg);
            Kit.Box(clk + new Vector3(-Mathf.Sin(a) * len / 2, Mathf.Cos(a) * len / 2, 0.021f + len * 0.01f), new Vector3(0.008f, len, 0.002f), dark, 1f, false).RotationDegrees = new Vector3(0, 0, Mathf.RadToDeg(a));
        }
        // a pedal bin by the counter
        var bin = new Vector3(hw - 0.3f, 0, 4.0f);
        Kit.Cylinder(bin + new Vector3(0, 0.25f, 0), 0.15f, 0.5f, AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.78f), 0.3f, 0.85f), false);
        Kit.Cylinder(bin + new Vector3(0, 0.505f, 0), 0.155f, 0.02f, dark, false);
    }

    /// <summary>The closet: steel shelving, empty except for one card. The shelves are solid, so the card lies on one;
    /// a film of dust over everything else.</summary>
    void BuildCloset()
    {
        var steel = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.55f), 0.5f, 0.5f);
        var dust = AnnexMesh.Solid(new Color(0.42f, 0.42f, 0.4f), 0.95f);
        for (int i = 0; i < 4; i++)
        {
            float y = 0.12f + i * 0.5f;
            Kit.Box(new Vector3(-1.6f, y, Depth - 0.3f), new Vector3(2.36f, 0.03f, 0.43f), steel, 1f, true);
            Kit.Box(new Vector3(-1.6f, y + 0.0165f, Depth - 0.3f), new Vector3(2.3f, 0.003f, 0.4f), dust, 1f, false);
            Kit.Box(new Vector3(-1.6f, y - 0.03f, Depth - 0.3f - 0.21f), new Vector3(2.36f, 0.04f, 0.015f), steel, 1f, false);   // front lip
        }
        foreach (float x in new[] { -2.78f, -0.42f })
            foreach (float dz in new[] { -0.2f, 0.2f })
                Kit.Box(new Vector3(x, 0.95f, Depth - 0.3f + dz), new Vector3(0.04f, 1.9f, 0.04f), steel, 1f, true);
        for (int k = 0; k < 3; k++) Kit.Box(new Vector3(-1.6f, 0.4f + k * 0.6f, Depth - 0.09f), new Vector3(2.36f, 0.02f, 0.02f), steel, 1f, false);   // back braces
        // the card, on the third shelf at eye level
        _card = Item("SCP-048 Catalog Card", "card048", new Vector3(-1.6f, 1.12f + 0.06f, Depth - 0.3f));
        // a single bulb on a pull-cord
        Kit.Cylinder(new Vector3(1.0f, H - 0.1f, 7.5f), 0.01f, 0.2f, dust, false);
    }

    bool InCloset(Vector3 l) => InsideLocal(l) && l.Z > ClosetZ + 0.1f;
    bool CardCarried => _card != null && GodotObject.IsInstanceValid(_card) && Inv.Slots.Contains(_card);

    void OnDropped(ItemNode it) { if (InCloset(PlayerLocal)) { _falling.Add(it); _fallT = 0; } }

    /// <summary>The card in your pocket: readers anywhere fail one time in eight.</summary>
    bool Jinx(DoorNode d) => CardCarried && Rand(0, 7) == 0;

    public override void Tick(float ft)
    {
        // things dropped in the closet: gone the moment you stop looking
        foreach (var it in _falling.ToList())
        {
            if (!GodotObject.IsInstanceValid(it) || it.Data.Picked) { _falling.Remove(it); continue; }
            if ((_fallT += ft) > 70 * 1.5f && !Sees(L(it.GlobalPosition), 12))
            {
                _falling.Remove(it);
                if (it == _card) { _card = null; Say("You glance back at the shelf. The card isn't there. The closet is empty. It was always empty.", 5); }
                Inv.WorldItems.Remove(it); Inv.Forget(it); it.QueueFree();
                _vanished++;
                GD.Print($"[048] {it.Data.Name} vanished");
            }
        }
        // the card's bad luck: now and then something slips out of your pocket
        if (!CardCarried) return;
        if ((_slipT -= ft) <= 0)
        {
            _slipT = 70 * Rnd(120, 240);
            var loose = Inv.Slots.Where(i => i != null && i != _card && i != Inv.SelectedItem).ToList();
            if (loose.Count > 0)
            {
                var it = loose[Rng.Next(loose.Count)]!;
                Inv.DropItem(it);
                Say($"Your {it.Data.Name} slips out of your pocket. You don't notice for a while.", 4);
            }
        }
    }

    public override string Describe() => $"card {(CardCarried ? "carried" : _card == null ? "gone" : "shelf")} vanished {_vanished} slip {_slipT / 70:0}s";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "card": if (_card != null) Inv.PickItem(_card); _slipT = 1; break;
            case "drop":
                Player.Teleport(W(new Vector3(-1.0f, 0, 7.6f)), 0);
                var it = Item("9V Battery", "bat", PlayerLocal + Vector3.Up);
                Inv.PickItem(it); Inv.DropItem(it);
                break;
        }
    }

    const string Memo = @"MEMO - RE: SCP-048

To all staff:

The designation SCP-048 has been retired from the catalog. No future object will be assigned this number. Personnel assigned to '048' variants showed a turnover rate 50% higher than average; the designation has been retired to help maintain employee morale.

The closet formerly labelled 048 is NOT storage. Do not leave things in it. You will not get them back. Nobody can tell you where they go, because nobody can remember putting them there.

The original SCP-048 was accidentally thrown into the trash and has been lost. (O5-11)

Also: Do not use the blender. Ask Dr. Cortez why. Actually, don't.";
}
