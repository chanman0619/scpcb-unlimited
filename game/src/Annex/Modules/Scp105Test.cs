using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-105, "Iris" - TEMPORARY test chamber, test wing only (user 2026-12-16: "add scp-105 to the annex in a temp
/// chamber for testing"). In play SCP-105 has no cell here: she arrives with Omega-7 (AnnexOmega7). Here her cell -
/// a plain humanoid room, bed, desk, books, and the wall over the desk covered in Polaroids of places in the facility -
/// sits behind a window, and the Omega-7 console in front deploys the whole team on demand: DEPLOY (Agent Adrian,
/// Agent Beatrix, SCP-105 and SCP-076-2 walk in outside the door, announced over the PA, and move off as a pack),
/// COLLAR FAILURE (Able turns on everyone) and RECALL (all of them off the board, Iris back in her cell).
/// Her own gameplay (the photographs) is under review. Never placed in the generated map (Annex.WingOnly).
/// </summary>
public sealed class Scp105Test : AnnexModule
{
    public override string Number => "105";
    public override string Title => "Iris";
    public override string Zone => "EZ";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 10f;
    public override int EntranceKey => 3;

    const float H = 3.2f, CellZ = 4.0f;
    static readonly Vector3 PanelAt = new(1.4f, 0, 2.6f), DeployAt = new(0, 0, -2.2f), IrisAt = new(-1.6f, 0, 6.2f);
    static readonly bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0;

    Label3D _status = null!;
    NpcHuman? _iris;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.6f, 0, 8.6f), IrisAt + new Vector3(0, 1.3f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 1.8f), new Color(1f, 0.96f, 0.9f), 0.9f, 7);
        Kit.Light(new Vector3(0, H - 0.15f, 7.2f), new Color(1f, 0.93f, 0.82f), 0.8f, 7);
        // the cell wall: a door on the left, a window right of it
        Partition(new Vector3(-hw, 0, CellZ), new Vector3(hw, 0, CellZ), H, wall,
            new AnnexKit.Hole(hw - 2.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw + 0.2f, 2.6f, 1.0f, 2.2f, true));   // x 0.2 .. 2.8 (Hole.At runs from the partition's start)
        Door(new Vector3(-2.6f, 0, CellZ), 0, 3).Vertical = true;   // up/down leaves: no wall beside it for sliding ones (doorcheck, user 2026-12-17)
        float face = CellZ - WallT / 2;
        WallMount(Kit.Plate("TEMPORARY HOUSING\nSCP-105 - TRANSFER PENDING", new Vector3(1.5f, 2.6f, face - 0.012f), 180, 1.0f, AnnexPlates.Style.Caution), "105 temp");
        WallMount(Kit.Plate("OMEGA-7 PERSONNEL ONLY", new Vector3(-2.6f, 2.55f, face - 0.012f), 180, 0.6f, AnnexPlates.Style.Danger), "105 omega");
        Console();
        // the handlers' desk, and the camera's transfer case on it
        Model("desk", new Vector3(-hw + 0.45f, 0, 1.6f), 270, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.1f, 0, 1.6f), 90, 1f, false);
        CameraCase(new Vector3(-hw + 0.45f, 0.79f, 2.0f));
        Doc("SCP-105 - Containment Summary", Summary, new Vector3(-hw + 0.45f, 0.79f, 1.15f));
        Doc("Omega-7 Roster", Roster, new Vector3(-hw + 0.5f, 0.79f, 1.5f));
        Cell(hw);
        _iris = CellIris();
    }

    NpcHuman CellIris()
    {
        var n = AnnexOmega7.MakeIris(A, ToBlitz(W(IrisAt) + Vector3.Up * 0.7f));
        n.Yaw = 180 + Mathf.RadToDeg(Root.GlobalRotation.Y);
        n.CustomTalk = () => Say("SCP-105: \"Are they sending us out again? I can always tell. Nobody brings me lunch when they are.\"", 5);
        return n;
    }

    // ---------------------------------------------------------------- the cell

    void Cell(float hw)
    {
        var n = new Node3D { Name = "Cell105" };
        Root.AddChild(n);
        Model("bed", new Vector3(-hw + 1.1f, 0, Depth - 1.2f), 180, true);
        Model("bookcase", new Vector3(hw - 0.35f, 0, Depth - 1.0f), 90, true);
        Model("desk", new Vector3(hw - 0.45f, 0, 6.2f), 270, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.15f, 0, 6.2f), 90, 1f, false);
        // a rug, a lamp on the desk
        Kit.Box(new Vector3(-0.2f, 0.004f, 7.4f), new Vector3(2.2f, 0.008f, 1.5f), AnnexMesh.Solid(new Color(0.32f, 0.22f, 0.2f), 1f), 1f, false);
        var brass = AnnexMesh.Solid(new Color(0.55f, 0.45f, 0.25f), 0.4f, 0.7f);
        AnnexMesh.Cyl(n, new Vector3(hw - 0.4f, 0.8f, 5.75f), 0.07f, 0.02f, brass, null, 16);
        AnnexMesh.Cyl(n, new Vector3(hw - 0.4f, 1.0f, 5.75f), 0.01f, 0.38f, brass, null, 8);
        AnnexMesh.Cyl(n, new Vector3(hw - 0.4f, 1.22f, 5.75f), 0.1f, 0.13f, AnnexMesh.Solid(new Color(0.9f, 0.85f, 0.7f), 0.9f), null, 18, 0.06f);
        Kit.Light(new Vector3(hw - 0.4f, 1.35f, 5.75f), new Color(1f, 0.85f, 0.6f), 0.5f, 3.5f, false, false);
        PhotoWall(hw);
    }

    /// <summary>The wall over her desk, covered in Polaroids of places in the facility (CB's own monitor pictures of
    /// its rooms), pinned in a loose grid, a few crooked, a few blank and white - and string from some to a map.</summary>
    void PhotoWall(float hw)
    {
        var n = new Node3D { Name = "Photos105", Position = new Vector3(hw - 0.004f, 0, 0), RotationDegrees = new Vector3(0, -90, 0) };   // local +x runs along +z
        Root.AddChild(n);
        string[] pics = { "012.jpg", "205.jpg", "372.jpg", "860.jpg", "conf.jpg", "chen.jpg", "drL.jpg", "hooper.jpg", "Nordy.jpg" };
        var white = AnnexMesh.Solid(new Color(0.92f, 0.91f, 0.86f), 0.8f);
        var pin = AnnexMesh.Solid(new Color(0.75f, 0.1f, 0.08f), 0.4f);
        var rng = new System.Random(105);
        int k = 0;
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 6; col++)
            {
                if (rng.Next(7) == 0) continue;
                float z = 5.15f + col * 0.24f + (float)rng.NextDouble() * 0.05f, y = 1.35f + row * 0.29f + (float)rng.NextDouble() * 0.04f;
                float tilt = (float)rng.NextDouble() * 14 - 7;
                var p = new Node3D { Position = new Vector3(z, y, 0.002f + k * 0.0003f), RotationDegrees = new Vector3(0, 0, tilt) };
                n.AddChild(p);
                AnnexMesh.Box(p, Vector3.Zero, new Vector3(0.088f, 0.107f, 0.003f), white);
                bool blank = rng.Next(8) == 0;
                var face = blank ? AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.82f), 0.8f) : AnnexKit.Mat("GFX\\screens\\" + pics[k % pics.Length]);
                AnnexMesh.Box(p, new Vector3(0, 0.009f, 0.0045f), new Vector3(0.079f, 0.079f, 0.0006f), face);
                AnnexMesh.Ball(p, new Vector3(0, 0.046f, 0.006f), 0.005f, pin);
                k++;
            }
        var tag = Kit.Plate("Things I can still reach", new Vector3(hw - 0.006f, 2.3f, 5.75f), -90, 0.5f, AnnexPlates.Style.White);
        WallMount(tag, "105 photos");
    }

    /// <summary>SCP-105-B, a 1982 Polaroid One Step Express, in a clear transfer case.</summary>
    void CameraCase(Vector3 at)
    {
        var n = new Node3D { Position = at, Name = "Case105B" };
        Root.AddChild(n);
        var black = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.065f), 0.6f);
        var grey = AnnexMesh.Solid(new Color(0.5f, 0.5f, 0.52f), 0.5f);
        AnnexMesh.Box(n, new Vector3(0, 0.01f, 0), new Vector3(0.36f, 0.02f, 0.28f), grey);
        // the camera: a wedge of black plastic, the lens, the rainbow stripe down the front, the viewfinder
        var cam = new Node3D { Position = new Vector3(0, 0.03f, 0), RotationDegrees = new Vector3(0, 90, 0) };
        n.AddChild(cam);
        AnnexMesh.Box(cam, new Vector3(0, 0.055f, 0), new Vector3(0.11f, 0.11f, 0.15f), black);
        AnnexMesh.Box(cam, new Vector3(0, 0.032f, 0.052f), new Vector3(0.094f, 0.056f, 0.06f), black, new Vector3(-25, 0, 0));
        AnnexMesh.Cyl(cam, new Vector3(0.0f, 0.07f, 0.076f), 0.026f, 0.012f, grey, new Vector3(90, 0, 0), 18);
        AnnexMesh.Cyl(cam, new Vector3(0.0f, 0.07f, 0.0845f), 0.017f, 0.004f, AnnexMesh.Solid(new Color(0.03f, 0.04f, 0.06f), 0.1f), new Vector3(90, 0, 0), 16);
        Color[] stripe = { new(0.85f, 0.15f, 0.1f), new(0.95f, 0.55f, 0.1f), new(0.95f, 0.85f, 0.15f), new(0.2f, 0.6f, 0.25f), new(0.15f, 0.35f, 0.75f) };
        for (int i = 0; i < stripe.Length; i++) AnnexMesh.Box(cam, new Vector3(-0.034f + i * 0.007f, 0.06f, 0.0785f), new Vector3(0.0065f, 0.09f, 0.002f), AnnexMesh.Solid(stripe[i], 0.6f));
        AnnexMesh.Box(cam, new Vector3(0.035f, 0.106f, 0.06f), new Vector3(0.02f, 0.02f, 0.03f), black);
        // the case: clear walls and lid (thin, set inside the base's edge)
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.9f, 0.95f, 0.18f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        AnnexMesh.Box(n, new Vector3(0, 0.124f, 0), new Vector3(0.34f, 0.2f, 0.26f), glass);
        var l = Kit.Plate("SCP-105-B\nAUTHORISED HANDLING ONLY", at + new Vector3(0.19f, -0.02f, 0), 90, 0.22f, AnnexPlates.Style.Black);
        l.Position = at + new Vector3(0.185f, 0.06f, 0);
    }

    // ---------------------------------------------------------------- the console

    void Console()
    {
        var n = new Node3D { Position = PanelAt, Name = "Omega7Console" };
        Root.AddChild(n);
        var steel = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.46f), 0.45f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.11f), 0.5f, 0.3f);
        Kit.Box(PanelAt + new Vector3(0, 0.45f, 0), new Vector3(1.6f, 0.9f, 0.6f), steel, 1f, true);
        AnnexMesh.Box(n, new Vector3(0, 0.95f, 0.02f), new Vector3(1.63f, 0.04f, 0.62f), dark, new Vector3(-15, 0, 0));
        var red = AnnexMesh.Solid(new Color(0.75f, 0.08f, 0.06f), 0.4f, 0f, 0.4f);
        var amber = AnnexMesh.Solid(new Color(0.9f, 0.6f, 0.05f), 0.4f, 0f, 0.4f);
        var green = AnnexMesh.Solid(new Color(0.15f, 0.6f, 0.2f), 0.4f, 0f, 0.3f);
        var buttons = new (string label, Material mat, System.Action act)[]
        {
            ("DEPLOY\nOMEGA-7", red, Deploy),
            ("COLLAR\nFAILURE", amber, () => { if (!AnnexAble.Alive) { Say("The collar board is dark: Omega-7 isn't deployed.", 3); return; } AnnexAble.BreakCollar(); }),
            ("RECALL", green, Recall),
            ("105\nONLY", AnnexMesh.Solid(new Color(0.15f, 0.3f, 0.75f), 0.4f, 0f, 0.3f), DeployIris),
        };
        for (int i = 0; i < buttons.Length; i++)
        {
            var at = new Vector3(-0.6f + i * 0.4f, 0.972f, 0.0f);
            var (label, mat, act) = buttons[i];
            var b = new Node3D { Position = at, RotationDegrees = new Vector3(-15, 0, 0) };
            n.AddChild(b);
            AnnexMesh.Cyl(b, new Vector3(0, 0.01f, 0), 0.06f, 0.02f, AnnexMesh.Solid(new Color(0.75f, 0.76f, 0.77f), 0.4f, 0.7f), null, 20);
            AnnexMesh.Cyl(b, new Vector3(0, 0.035f, 0), 0.045f, 0.035f, mat, null, 20);
            n.AddChild(new Label3D { Text = label, FontSize = 30, PixelSize = 0.0011f, Modulate = new Color(0.92f, 0.92f, 0.88f), OutlineSize = 0, Position = at + new Vector3(0, -0.028f, -0.12f), RotationDegrees = new Vector3(-75, 180, 0) });
            ClickBox(PanelAt + at, new Vector3(0.08f, 0.06f, 0.08f), 1.6f, () => { Sound("SFX\\Interact\\Button.ogg", PanelAt + new Vector3(0, 1, 0), 4); act(); });
        }
        AnnexMesh.Box(n, new Vector3(0, 1.75f, 0.2f), new Vector3(0.9f, 0.5f, 0.06f), dark);
        AnnexMesh.Box(n, new Vector3(0, 1.75f, 0.168f), new Vector3(0.84f, 0.44f, 0.004f), AnnexMesh.Solid(new Color(0.02f, 0.05f, 0.03f), 0.2f, 0f, 0.4f));
        AnnexMesh.Box(n, new Vector3(0, 1.25f, 0.25f), new Vector3(0.05f, 0.55f, 0.05f), steel);
        _status = new Label3D { Text = "", FontSize = 26, PixelSize = 0.0012f, Modulate = new Color(0.4f, 1f, 0.5f), OutlineSize = 0, Position = new Vector3(0, 1.75f, 0.163f), RotationDegrees = new Vector3(0, 180, 0), Shaded = false };
        if (AnnexPlates.Courier is { } f) _status.Font = f;
        n.AddChild(_status);
    }

    void Deploy()
    {
        if (AnnexAble.Alive || AnnexOmega7.Deployed) { Say("Omega-7 is already deployed.", 2); return; }
        if (_iris != null && GodotObject.IsInstanceValid(_iris)) { _iris.Vanish(); _iris.QueueFree(); }
        _iris = null;
        AnnexAble.Deploy(A, W(DeployAt));
        PhotographCorridor();
        Say("Boots in the corridor. Through the glass you see Iris already on her feet, reaching for her coat - and then her cell is empty.", 6);
        if (Log) GD.Print($"[105test] deployed: {AnnexOmega7.Describe()}");
    }

    /// <summary>The test wing has no rooms to photograph: she takes the corridor, one way and the other.</summary>
    void PhotographCorridor()
    {
        AnnexIris105.ShotQueue.Enqueue(W(DeployAt + new Vector3(14, 1.2f, 0)));
        AnnexIris105.ShotQueue.Enqueue(W(DeployAt + new Vector3(-14, 1.2f, 0)));
    }

    float _viewAt;

    void DeployIris()
    {
        if (AnnexAble.Alive || AnnexOmega7.Deployed) { Say("Omega-7 is already deployed.", 2); return; }
        if (_iris != null && GodotObject.IsInstanceValid(_iris)) { _iris.Vanish(); _iris.QueueFree(); }
        _iris = null;
        AnnexOmega7.DeployIrisOnly(A, ToBlitz(W(DeployAt) + Vector3.Up * 0.7f));
        PhotographCorridor();
        Say("Iris steps out into the corridor with her camera, alone. Nobody's here to finish what her hand starts.", 6);
    }

    void Recall()
    {
        if (!AnnexAble.Alive && !AnnexOmega7.Deployed) { Say("Nothing to recall.", 2); return; }
        AnnexAble.Recall();
        Say("[Radio] \"Omega-7, stand down. Pandora's Box is closed.\"", 4);
    }

    public override void Tick(float ft)
    {
        if (_viewAt > 0 && (_viewAt -= ft) <= 0) AnnexIris105.TestView(A);
        if (Engine.GetPhysicsFrames() % 10 != 0 || _status == null) return;
        // recalled (or never sent): she's back in her cell
        if (!AnnexOmega7.Deployed && !AnnexAble.Alive && (_iris == null || !GodotObject.IsInstanceValid(_iris))) _iris = CellIris();
        string Up(bool b) => b ? "ACTIVE" : "-";
        _status.Text = AnnexOmega7.Deployed || AnnexAble.Alive
            ? $"OMEGA-7 \"PANDORA'S BOX\"\nLEAD: {AnnexOmega7.Lead?.Callsign.Replace("Agent ", "").ToUpperInvariant() ?? "NONE"}\n105: {Up(AnnexOmega7.IrisUp)}  076-2: {Up(AnnexAble.Alive)}\nCOLLAR: {(AnnexAble.Alive ? AnnexAble.Rampage ? "NO SIGNAL" : "OK" : "-")}"
            : "OMEGA-7 \"PANDORA'S BOX\"\nSTANDING BY\n105: HOUSED  076-2: BOXED\nCOLLAR: -";
        _status.Modulate = AnnexAble.Rampage && AnnexAble.Alive ? new Color(1f, 0.3f, 0.2f) : new Color(0.4f, 1f, 0.5f);
    }

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "deploy": Deploy(); break;
            case "rampage": Deploy(); AnnexAble.BreakCollar(); break;
            case "recall": Deploy(); Recall(); break;
            case "talk": _iris?.CustomTalk?.Invoke(); break;
            case "solo": DeployIris(); break;
            case "poseside": { DeployIris(); var at = W(DeployAt + new Vector3(0.5f, 0, 1.5f)); var d = W(DeployAt) - at; A.Player.Teleport(at, Mathf.Atan2(-d.X, -d.Z)); A.Player.SetNoclip(true); break; }
            case "pose": { DeployIris(); var at = W(DeployAt + new Vector3(1.7f, 0, 0.25f)); var d = W(DeployAt) - at; A.Player.Teleport(at, Mathf.Atan2(-d.X, -d.Z)); A.Player.SetNoclip(true); break; }
            case "handshow": AnnexIris105.ShowHand(A, W(new Vector3(0, 1.5f, -2.2f)), W(new Vector3(1, 1.5f, -2.2f)) - W(new Vector3(0, 1.5f, -2.2f)), 9); break;
            case "view": DeployIris(); _viewAt = 70 * 6; break;
            case "hand":
            {
                // Iris alone in the corridor; the player stands in the frame of her first photograph, 9 m down it
                DeployIris();
                A.Player.Teleport(W(DeployAt + new Vector3(9, 0, 0)), Root.GlobalRotation.Y - Mathf.Pi / 2);
                break;
            }
            case "pack":
            {
                // the player out of harm's way (the far end of the wing), the pack left to move on its own
                Deploy();
                var far = A.Modules.Find(m => m.Number == "072") ?? this;
                A.Player.Teleport(far.W(new Vector3(0, 0, far.Depth - 1.5f)), far.Root.GlobalRotation.Y);
                AnnexOmega7.PackLog = true;
                break;
            }
        }
    }

    public override string Describe() => AnnexOmega7.Describe() + " | " + AnnexAble.Describe();

    const string Summary =
        "SCP-105 - CONTAINMENT SUMMARY (EXTRACT)\n\n" +
        "Object Class: Safe\n\n" +
        "SCP-105 (\"Iris\") is a woman of European descent, 1.54 m, blonde, blue-eyed. She is housed as a humanoid of " +
        "restricted socialisation and wears a tracking implant.\n\n" +
        "Held, any photograph taken with SCP-105-B (a 1982 Polaroid One Step Express) shows its subject as it is NOW. " +
        "She can reach into the photograph and move what is within arm's reach of where it was taken. Witnesses see a " +
        "woman's hand, and nothing attached to it. Other photographs work for her, poorly.\n\n" +
        "SCP-105-B is kept apart from SCP-105 except on deployment.\n\n" +
        "Note: transferred here for Omega-7. Do not leave her alone with Able.";

    const string Roster =
        "MTF OMEGA-7 \"PANDORA'S BOX\" - DEPLOYMENT ROSTER\n\n" +
        "Agent Adrian - team lead, collar authority\n" +
        "Agent Beatrix - handler, SCP-105\n" +
        "SCP-076-2 (\"Able\") - Special Asset\n" +
        "SCP-105 (\"Iris\") - reconnaissance\n\n" +
        "Standing orders: Class-D personnel and uncontained anomalies are to be neutralised. The pack moves together. " +
        "Able does not leave the handlers' sight. If collar telemetry is lost, every member falls back and the PA is " +
        "notified.";
}
