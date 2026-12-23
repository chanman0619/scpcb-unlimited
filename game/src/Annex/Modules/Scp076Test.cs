using System.Collections.Generic;
using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-076, "Able" - TEMPORARY test chamber, test wing only (user 2026-12-16: "make temporary annex rooms for the other
/// scps in this line up that couldnt be included due to how they work"). In play SCP-076 has no chamber: Able arrives
/// with Omega-7 five minutes after the MTF (AnnexAble). Here SCP-076-1, the stone box, sits in a vault behind glass, and
/// an Omega-7 handler's console lets you run him on demand: RELEASE (he steps out of the box, collared, and hunts
/// Class-D and loose SCPs - you too), COLLAR FAILURE (what SCP-079's room or a jammer does: he kills everyone),
/// RECALL (taken off the board, ready to release again) and CLASS-D (one more subject into the vault). SCP-073's cell
/// is in the same wing: Able goes for Cain on sight. Never placed in the generated map (Annex.WingOnly).
/// </summary>
public sealed class Scp076Test : AnnexModule
{
    public override string Number => "076";
    public override string Title => "Able";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 9f;
    public override float Depth => 11f;
    public override int EntranceKey => 4;

    const float H = 3.6f, VaultZ = 4.2f;
    static readonly Vector3 BoxAt = new(0, 0, 8.0f), ReleaseAt = new(0, 0, 6.7f), PanelAt = new(1.3f, 0, 3.55f);
    static readonly bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0;

    Label3D _status = null!;
    readonly List<NpcHuman> _subjects = new();
    int _dCount;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.5f, 0, 5.0f), BoxAt + new Vector3(0, 1.0f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(1f, 0.96f, 0.9f), 0.9f, 7);
        // ---- the partition: a door on the left, a long armoured window
        Partition(new Vector3(-hw, 0, VaultZ), new Vector3(hw, 0, VaultZ), H, wall,
            new AnnexKit.Hole(hw - 3.2f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw - 1.6f, 4.0f, 1.05f, 2.35f, true));
        Door(new Vector3(-3.2f, 0, VaultZ), 0, 4).Vertical = true;   // up/down leaves: no wall beside it for sliding ones (doorcheck, user 2026-12-17)
        float face = VaultZ - WallT / 2;
        WallMount(Kit.Plate("TEMPORARY HOLDING\nSCP-076-1 - RELOCATION PENDING", new Vector3(0.4f, 2.72f, face - 0.004f), 180, 1.1f, AnnexPlates.Style.Caution), "076 temp");
        WallMount(Kit.Plate("OMEGA-7 PERSONNEL ONLY", new Vector3(-3.2f, 2.72f, face - 0.004f), 180, 0.6f, AnnexPlates.Style.Danger), "076 omega");
        // ---- the handler's console and the status screen above it
        Console(hw);
        Model("desk", new Vector3(-hw + 0.45f, 0, 1.6f), 270, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.1f, 0, 1.6f), 90, 1f, false);
        Doc("Omega-7 Handler's Card", HandlerCard, new Vector3(-hw + 0.45f, 0.79f, 1.3f));
        Doc("Relocation Notice, SCP-076-1", Notice, new Vector3(-hw + 0.45f, 0.79f, 1.95f));
        // ---- the vault: the box on a plinth, a hazard square, floodlights and old blood
        Kit.Light(new Vector3(-2.5f, H - 0.15f, 7.8f), new Color(0.95f, 0.97f, 1f), 0.7f, 7);
        Kit.Light(new Vector3(2.5f, H - 0.15f, 7.8f), new Color(0.95f, 0.97f, 1f), 0.7f, 7);
        Box076(new Node3D { Position = BoxAt, Name = "SCP-076-1" });
        Vault(hw);
    }

    void Console(float hw)
    {
        var n = new Node3D { Position = PanelAt, Name = "Omega7Console" };
        Root.AddChild(n);
        var steel = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.46f), 0.45f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.11f), 0.5f, 0.3f);
        Kit.Box(PanelAt + new Vector3(0, 0.45f, 0), new Vector3(2.0f, 0.9f, 0.6f), steel, 1f, true);
        // a sloped top facing the operator (-z)
        AnnexMesh.Box(n, new Vector3(0, 0.95f, 0.02f), new Vector3(2.03f, 0.04f, 0.62f), dark, new Vector3(-15, 0, 0));
        var red = AnnexMesh.Solid(new Color(0.75f, 0.08f, 0.06f), 0.4f, 0f, 0.4f);
        var amber = AnnexMesh.Solid(new Color(0.9f, 0.6f, 0.05f), 0.4f, 0f, 0.4f);
        var green = AnnexMesh.Solid(new Color(0.15f, 0.6f, 0.2f), 0.4f, 0f, 0.3f);
        var blue = AnnexMesh.Solid(new Color(0.15f, 0.3f, 0.75f), 0.4f, 0f, 0.3f);
        var buttons = new (string label, Material mat, System.Action act)[]
        {
            ("RELEASE\n076-2", red, Release),
            ("COLLAR\nFAILURE", amber, () => { if (!AnnexAble.Alive) { Say("The collar board is dark: there's no-one wearing it.", 3); return; } AnnexAble.BreakCollar(); }),
            ("RECALL", green, () => { if (!AnnexAble.Alive) { Say("Nothing to recall.", 2); return; } AnnexAble.Recall(); Say("[Radio] \"Omega-7, Able is recalled. Pandora's Box is closed.\"", 4); }),
            ("CLASS-D\nTO VAULT", blue, SendSubject),
        };
        for (int i = 0; i < buttons.Length; i++)
        {
            var at = new Vector3(-0.72f + i * 0.48f, 0.972f, 0.0f);   // on the slab top (y 0.97 at z 0)
            var (label, mat, act) = buttons[i];
            var b = new Node3D { Position = at, RotationDegrees = new Vector3(-15, 0, 0) };   // the button axis on the sloped top's normal
            n.AddChild(b);
            AnnexMesh.Cyl(b, new Vector3(0, 0.01f, 0), 0.06f, 0.02f, AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.77f), 0.4f, 0.7f), null, 20);
            AnnexMesh.Cyl(b, new Vector3(0, 0.035f, 0), 0.045f, 0.035f, mat, null, 20);
            var l = new Label3D { Text = label, FontSize = 30, PixelSize = 0.0011f, Modulate = new Color(0.92f, 0.92f, 0.88f), OutlineSize = 0, Position = at + new Vector3(0, -0.028f, -0.12f), RotationDegrees = new Vector3(-75, 180, 0) };   // lying on the slope, reading toward the operator
            n.AddChild(l);
            ClickBox(PanelAt + at, new Vector3(0.08f, 0.06f, 0.08f), 1.6f, () => { Sound("SFX\\Interact\\Button.ogg", PanelAt + new Vector3(0, 1, 0), 4); act(); });
        }
        // the status screen on an arm above the console
        AnnexMesh.Box(n, new Vector3(0, 1.75f, 0.2f), new Vector3(0.9f, 0.5f, 0.06f), dark);
        AnnexMesh.Box(n, new Vector3(0, 1.75f, 0.168f), new Vector3(0.84f, 0.44f, 0.004f), AnnexMesh.Solid(new Color(0.02f, 0.05f, 0.03f), 0.2f, 0f, 0.4f));
        AnnexMesh.Box(n, new Vector3(0, 1.25f, 0.25f), new Vector3(0.05f, 0.55f, 0.05f), steel);
        _status = new Label3D { Text = "", FontSize = 28, PixelSize = 0.0012f, Modulate = new Color(0.4f, 1f, 0.5f), OutlineSize = 0, Position = new Vector3(0, 1.75f, 0.163f), RotationDegrees = new Vector3(0, 180, 0), Shaded = false };
        if (AnnexPlates.Courier is { } f) _status.Font = f;
        n.AddChild(_status);
    }

    /// <summary>SCP-076-1: a two-metre box of dark metamorphic rock, every face carved in bands of worn, angular script
    /// and figures, the lid shoved a hand's width aside onto the plinth, the inside black.</summary>
    void Box076(Node3D n)
    {
        Root.AddChild(n);
        var stone = AnnexMesh.Tex("concretewall.jpg", 1.2f, 0.95f, 0f, new Color(0.24f, 0.23f, 0.22f));
        var stoneDark = AnnexMesh.Tex("concretewall.jpg", 1.2f, 0.95f, 0f, new Color(0.19f, 0.18f, 0.17f));
        var groove = AnnexMesh.Solid(new Color(0.035f, 0.032f, 0.03f), 1f);
        var concrete = AnnexKit.Mat("concretefloor.jpg");
        const float S = 1.9f;
        // the plinth
        Kit.Box(BoxAt + new Vector3(0, 0.1f, 0), new Vector3(2.6f, 0.2f, 2.6f), concrete, 1f, true);
        // the box, its walls (open top), the inside black
        float y0 = 0.2f, t = 0.16f;
        Kit.Box(BoxAt + new Vector3(0, y0 + S / 2, -S / 2 + t / 2), new Vector3(S, S, t), stone, 0.6f, true);
        Kit.Box(BoxAt + new Vector3(0, y0 + S / 2, S / 2 - t / 2), new Vector3(S, S, t), stone, 0.6f, true);
        Kit.Box(BoxAt + new Vector3(-S / 2 + t / 2, y0 + S / 2, 0), new Vector3(t, S, S - 2 * t), stone, 0.6f, true);
        Kit.Box(BoxAt + new Vector3(S / 2 - t / 2, y0 + S / 2, 0), new Vector3(t, S, S - 2 * t), stone, 0.6f, true);
        AnnexMesh.Box(n, new Vector3(0, y0 + 0.02f, 0), new Vector3(S - 2 * t, 0.02f, S - 2 * t), groove);
        AnnexMesh.Box(n, new Vector3(0, y0 + S / 2, 0), new Vector3(S - 2 * t - 0.01f, S - 0.04f, S - 2 * t - 0.01f), AnnexMesh.Solid(new Color(0.01f, 0.01f, 0.01f), 1f));
        // the lid, shoved aside
        var lid = new Node3D { Position = new Vector3(0.35f, y0 + S + 0.09f, -0.2f), RotationDegrees = new Vector3(0, 9, 0) };
        n.AddChild(lid);
        AnnexMesh.Box(lid, Vector3.Zero, new Vector3(S + 0.06f, 0.18f, S + 0.06f), stoneDark);
        Kit.Collider(BoxAt + new Vector3(0.35f, y0 + S + 0.09f, -0.2f), new Vector3(S, 0.18f, S), 9);
        // carving: on each face, three bands of angular glyphs between ruled lines, a figure panel in the middle
        var rng = new System.Random(76);
        for (int f = 0; f < 4; f++)
        {
            var fc = new Node3D { RotationDegrees = new Vector3(0, f * 90, 0) };
            n.AddChild(fc);
            float z = -S / 2 - 0.003f;
            foreach (float by in new[] { 0.45f, 1.05f, 1.65f })
            {
                foreach (float ly in new[] { by - 0.17f, by + 0.17f }) AnnexMesh.Box(fc, new Vector3(0, y0 + ly, z), new Vector3(S - 0.16f, 0.018f, 0.006f), groove);
                if (by == 1.05f)
                {
                    // the figure panel: a standing man with a blade, a rayed disc over him
                    AnnexMesh.Box(fc, new Vector3(0, y0 + by, z), new Vector3(0.5f, 0.3f, 0.004f), AnnexMesh.Solid(new Color(0.15f, 0.145f, 0.14f), 1f));
                    AnnexMesh.Box(fc, new Vector3(0, y0 + by - 0.02f, z - 0.006f), new Vector3(0.03f, 0.16f, 0.004f), groove);
                    AnnexMesh.Ball(fc, new Vector3(0, y0 + by + 0.08f, z - 0.006f), 0.022f, groove, new Vector3(1, 1, 0.2f));
                    AnnexMesh.Box(fc, new Vector3(0.06f, y0 + by + 0.0f, z - 0.006f), new Vector3(0.012f, 0.14f, 0.004f), groove, new Vector3(0, 0, -30));
                    for (int r = 0; r < 8; r++) AnnexMesh.Box(fc, new Vector3(-0.16f, y0 + by + 0.08f, z - 0.006f), new Vector3(0.008f, 0.09f, 0.004f), groove, new Vector3(0, 0, r * 22.5f));
                    continue;
                }
                for (float x = -S / 2 + 0.16f; x < S / 2 - 0.16f; x += 0.11f + (float)rng.NextDouble() * 0.04f)
                {
                    // a glyph: two to four short wedge strokes
                    int k = 2 + rng.Next(3);
                    for (int s = 0; s < k; s++)
                        AnnexMesh.Box(fc, new Vector3(x + (float)rng.NextDouble() * 0.04f - 0.02f, y0 + by + (float)rng.NextDouble() * 0.12f - 0.06f, z), new Vector3(0.012f, 0.05f + (float)rng.NextDouble() * 0.06f, 0.004f), groove, new Vector3(0, 0, rng.Next(4) * 45));
                }
            }
            // chips knocked out of the edges
            AnnexMesh.Box(fc, new Vector3(-S / 2 + 0.05f, y0 + 0.2f + (float)rng.NextDouble() * 1.4f, z + 0.03f), new Vector3(0.09f, 0.12f, 0.08f), groove, new Vector3(0, 0, 20));
        }
    }

    void Vault(float hw)
    {
        var n = new Node3D { Name = "Vault076" };
        Root.AddChild(n);
        var yellow = AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.12f), 0.8f);
        var blood = AnnexMesh.Solid(new Color(0.25f, 0.03f, 0.02f), 0.6f);
        var steel = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.55f), 0.4f, 0.6f);
        // the hazard square round the plinth
        foreach (var (c, sz) in new[] { (new Vector3(0, 0, -1.8f), new Vector3(3.7f, 0.003f, 0.1f)), (new Vector3(0, 0, 1.8f), new Vector3(3.7f, 0.003f, 0.1f)), (new Vector3(-1.8f, 0, 0), new Vector3(0.1f, 0.003f, 3.5f)), (new Vector3(1.8f, 0, 0), new Vector3(0.1f, 0.003f, 3.5f)) })
            Kit.Box(BoxAt + c + new Vector3(0, 0.0015f, 0), sz, yellow, 1f, false);
        // restraint anchor points in the floor, the chains cut
        foreach (var (x, z) in new[] { (-2.6f, 6.4f), (2.6f, 6.4f), (-2.6f, 9.6f), (2.6f, 9.6f) })
        {
            Kit.Cylinder(new Vector3(x, 0.03f, z), 0.12f, 0.06f, steel, false);
            AnnexMesh.Torus(n, new Vector3(x, 0.09f, z), 0.06f, 0.014f, steel, new Vector3(90, 0, 0));
            for (int i = 0; i < 3; i++) AnnexMesh.Torus(n, new Vector3(x + (x < 0 ? 0.12f : -0.12f) * (i + 1), 0.02f, z + (z < 8 ? 0.05f : -0.05f) * i), 0.045f, 0.01f, steel, new Vector3(i % 2 == 0 ? 0 : 90, i * 30, 0));
        }
        // old blood at the foot of the box, dragged toward the door
        Kit.Box(new Vector3(0.3f, 0.0065f, 6.5f), new Vector3(0.8f, 0.002f, 0.6f), blood, 1f, false, null, 20);
        for (int i = 0; i < 6; i++) Kit.Box(new Vector3(-0.5f - i * 0.45f, 0.0055f + i * 0.0004f, 6.1f - i * 0.25f), new Vector3(0.45f, 0.002f, 0.12f), blood, 1f, false, null, 28);
        // bullet holes in the back wall
        var rng = new System.Random(176);
        var dark = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 1f);
        for (int i = 0; i < 14; i++)
            AnnexMesh.Cyl(n, new Vector3(-2.5f + (float)rng.NextDouble() * 5, 0.8f + (float)rng.NextDouble() * 1.6f, Depth - 0.002f), 0.012f, 0.004f, dark, new Vector3(90, 0, 0), 8);
        // a camera in the corner watching the box
        var cam = new Node3D { Position = new Vector3(hw - 0.25f, H - 0.25f, VaultZ + WallT / 2 + 0.25f), RotationDegrees = new Vector3(-30, 140, 0) };
        n.AddChild(cam);
        AnnexMesh.Box(cam, Vector3.Zero, new Vector3(0.12f, 0.12f, 0.26f), dark);
        AnnexMesh.Cyl(cam, new Vector3(0, 0, -0.135f), 0.04f, 0.01f, AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.08f), 0.1f), new Vector3(90, 0, 0), 14);
        WallMount(Kit.Plate("DO NOT APPROACH\nSCP-076-1", new Vector3(-hw + WallT / 2 + 0.004f - WallT / 2, 1.8f, 8.0f), 90, 0.6f, AnnexPlates.Style.Danger), "076 approach");
    }

    // ---------------------------------------------------------------- the controls

    void Release()
    {
        if (AnnexAble.Alive) { Say("He's already out.", 2); return; }
        AnnexAble.Release(A, W(ReleaseAt), Mathf.RadToDeg(Root.GlobalRotation.Y));
        Sound("SFX\\Room\\Intro\\173Chamber.ogg", BoxAt + Vector3.Up, 14);
        Say("Stone grinds on stone. Someone climbs out of the box - tall, scarred, a collar of grey steel round his neck - and looks straight at the glass.", 6);
        if (Log) GD.Print("[076test] released");
    }

    void SendSubject()
    {
        _subjects.RemoveAll(h => !GodotObject.IsInstanceValid(h) || h.IsDead);
        if (_subjects.Count >= 4) { Say("There are already four subjects in the vault.", 3); return; }
        var at = new Vector3(-2.6f + (_dCount % 4) * 1.7f, 0, 9.9f);
        var d = Human(NpcHuman.Kind.ClassD, at, 180, $"D-76{++_dCount:00}");
        d.CustomTalk = () => Say("\"Why am I in here? What's in the box? WHAT'S IN THE BOX?\"", 4);
        _subjects.Add(d);
        Say("A buzzer. The far hatch opens and shuts: a Class-D stumbles into the vault, blinking.", 4);
    }

    public override void Tick(float ft)
    {
        if (Engine.GetPhysicsFrames() % 10 != 0 || _status == null) return;
        _subjects.RemoveAll(h => !GodotObject.IsInstanceValid(h) || h.IsDead);
        _status.Text = AnnexAble.Alive
            ? $"OMEGA-7 / ABLE\nSTATUS: ACTIVE\nCOLLAR: {(AnnexAble.Rampage ? "NO SIGNAL" : "OK")}\nVITALS: {Mathf.Max(0, AnnexAble.Hp) / 10:0}%\nSUBJECTS: {_subjects.Count}"
            : $"OMEGA-7 / ABLE\nSTATUS: CONTAINED\nCOLLAR: -\nVITALS: -\nSUBJECTS: {_subjects.Count}";
        _status.Modulate = AnnexAble.Rampage && AnnexAble.Alive ? new Color(1f, 0.3f, 0.2f) : new Color(0.4f, 1f, 0.5f);
    }

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "release": Release(); break;
            case "rampage": Release(); AnnexAble.BreakCollar(); break;
            case "dclass": SendSubject(); SendSubject(); Release(); break;
            // SCP-035, SCP-073 (AnnexAble.Cross.cs)
            case "maskface": AnnexAble.HoldPose = (0, false, true); Release(); AnnexAble.Test(A, "masked", W(ReleaseAt + new Vector3(0, 0, -3))); break;
            case "mask": case "maskfloor": case "maskhurt": case "maskkill": case "masked": case "maskdie": case "cain":
                Release(); if (arg != "cain") AnnexAble.BreakCollar(); AnnexAble.Test(A, arg, W(ReleaseAt + (arg == "maskfloor" ? new Vector3(2.3f, 0, 0) : new Vector3(0, 0, -3)))); break;
            case "idle": AnnexAble.HoldPose = (0, false, false); Release(); break;
            case "armed": AnnexAble.HoldPose = (0, false, true); Release(); break;
            case "run": AnnexAble.HoldPose = (1, false, true); Release(); break;
            case "strike": AnnexAble.HoldPose = (0, true, true); Release(); break;
        }
    }

    public override string Describe() => AnnexAble.Describe();

    const string HandlerCard =
        "OMEGA-7 \"PANDORA'S BOX\" - HANDLER'S CARD\n\n" +
        "SCP-076-2 (\"Able\") is deployed only on O5 order. While deployed he wears the control collar at all times.\n\n" +
        "- Able hunts escaped Class-D and loose anomalies. He does not distinguish between subjects and staff in Class-D orange.\n" +
        "- Gunfire slows him. It does not stop him. Do not fire unless ordered.\n" +
        "- If collar telemetry is lost (SCP-079's chamber, electronic interference) he will kill everyone. Evacuate.\n" +
        "- Never let him within sight of SCP-073.\n" +
        "- If he dies he returns to SCP-076-1. Do not open the box.\n";

    const string Notice =
        "RELOCATION NOTICE\n\n" +
        "SCP-076-1 is held in this vault pending transfer to its permanent site. The box is never left without a " +
        "two-person Omega-7 watch.\n\n" +
        "Note: the lid was found moved 30 cm on the morning of the transfer. Nobody admits to touching it.";
}
