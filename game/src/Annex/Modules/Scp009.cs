using System.Collections.Generic;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-009 "Red Ice" (Chameleon X; image S D Locke, from The Cut). HCZ cryo chamber: red-tinted
/// tank, three cooling units, a temperature panel, the coolant flood valve and a "NO LIQUIDS"
/// sign. The breach (on first entry) cracks the tank and kills two units, and red ice patches
/// spread across the floor. Touching one: a slight warmth, red frost creeping in, a conscious
/// death after a few minutes; cold slows it, bleeding speeds it, SCP-500/006 cure it. Fix: restart
/// the cooling units (two fuse boxes in the side room), or pull the flood valve (stops the spread,
/// but the cold drains stamina). Any SCP-294 drink carried within 30 m turns to red ice; drinking
/// it exposes you.
/// </summary>
public sealed class Scp009 : AnnexModule
{
    public override string Number => "009";
    public override string Title => "Red Ice";
    public override string Zone => "HCZ";
    public override float Width => 16f;
    public override float Depth => 18f;

    const float H = 4.5f;
    static readonly Vector3 Tank = new(1.5f, 0, 11.5f);
    bool _breached, _flooded;
    readonly bool[] _fuses = new bool[2];
    bool UnitsOn => _fuses[0] && _fuses[1];
    sealed class Patch { public Node3D Node = null!; public Node3D Shards = null!; public Vector3 At; public float R, Age, Melt; }
    readonly List<Patch> _patches = new();
    float _spreadTimer;
    float _frost;            // 0..100 exposure
    bool _warned;
    readonly MeshInstance3D[] _unitLamps = new MeshInstance3D[3];
    readonly MeshInstance3D[] _fuseLamps = new MeshInstance3D[2];
    MeshInstance3D _coolant = null!;
    Node3D _tankNode = null!, _valve = null!;
    readonly MeshInstance3D[] _fans = new MeshInstance3D[3];
    Label3D _panel = null!;
    StandardMaterial3D _ice = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.0f, 0, 7.0f), new Vector3(1.5f, 1.2f, 11.5f));

    public override void Build()
    {
        var wall = AnnexKit.Mat("metalpanels.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        // fuse room: x -8..-4, z 0..6 (doorway at z 3 on its x = -4 wall)
        Partition(new Vector3(-8, 0, 6), new Vector3(-4, 0, 6), H, wall);
        Partition(new Vector3(-4, 0, 0), new Vector3(-4, 0, 6), H, wall, new AnnexKit.Hole(3f - 1.2f, 2.4f, 0, 2.9f));
        Kit.Light(new Vector3(-6, H - 0.15f, 3), new Color(0.9f, 0.95f, 1f), 0.7f, 6);
        for (int i = 0; i < 2; i++)
        {
            int idx = i;
            var at = new Vector3(-7.85f, 1.5f, 1.8f + i * 2.4f);
            Kit.Box(at, new Vector3(0.2f, 0.8f, 0.6f), AnnexKit.Mat("ElecBox.jpg"), collide: false);
            _fuseLamps[i] = Kit.Sphere(at + new Vector3(0.12f, 0.3f, 0), 0.05f, AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true));
            Kit.Sign($"COOLING FUSE {i + 2}", at + new Vector3(0.12f, 0.55f, 0), 90, 0.0025f);
            Click(at + new Vector3(0.12f, 0, 0), 1.6f, () => Fuse(idx));
        }
        _fuses[0] = _fuses[1] = true;

        // chamber
        Kit.Light(new Vector3(0, H - 0.15f, 8), new Color(0.75f, 0.85f, 1f), 1.7f, 14);
        Kit.Light(new Vector3(3, H - 0.15f, 14), new Color(0.75f, 0.85f, 1f), 1.4f, 12);
        Kit.Light(new Vector3(-4, H - 0.15f, 12), new Color(0.75f, 0.85f, 1f), 1.2f, 10);
        Kit.Sign("NO LIQUIDS BEYOND THIS POINT", new Vector3(3.5f, 2.9f, 0.15f), 0, 0.0024f, new Color(1, 0.35f, 0.3f));
        _panel = Kit.Sign("", new Vector3(-2.5f, 1.8f, 6.62f), 0, 0.0024f, new Color(0.5f, 0.9f, 1f));
        Kit.Box(new Vector3(-2.5f, 1.4f, 6.8f), new Vector3(1.6f, 1.4f, 0.3f), AnnexKit.Mat("metal_darker.jpg"));
        // the tank: steel rings, glass, the red ice inside, pipes to the ceiling
        _ice = AnnexMesh.Tex("redice.png", 1f, 0.08f, 0.1f, new Color(1, 1, 1, 0.92f), true);
        _ice.EmissionEnabled = true; _ice.Emission = new Color(0.22f, 0, 0.02f);
        _tankNode = Model("tank009", Tank, 0, false);
        Kit.Collider(Tank + new Vector3(0, 1.5f, 0), new Vector3(2.7f, 3f, 2.7f));
        Kit.LabelPlate("009", new Vector3(-5.5f, 1.75f, 6.61f), 0);
        Kit.LabelPlate("009", new Vector3(1.6f, 1.75f, 0.12f), 0, 0.8f);
        // three cooling units on the back wall
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3(-4 + i * 4, 0, 17.3f);
            var u = Model("cooler009", at, 0, true);
            _fans[i] = u.GetNode<MeshInstance3D>("Fan");
            _unitLamps[i] = Kit.Sphere(at + new Vector3(0.9f, 2.1f, -0.62f), 0.07f, AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true));
            Kit.Sign($"COOLING UNIT {i + 1}", at + new Vector3(0, 2.55f, -0.62f), 180, 0.003f);
        }
        // the flood valve on the east wall
        _valve = Model("valve009", new Vector3(7.6f, 1.3f, 9), 0);
        Kit.Sign("EMERGENCY COOLANT FLOOD", new Vector3(7.85f, 1.9f, 9), -90, 0.003f);
        Kit.Box(new Vector3(7.85f, 1.3f, 9), new Vector3(0.1f, 0.5f, 0.5f), AnnexMesh.Tex("hazard.png", 1f, 0.7f), collide: false);
        Click(new Vector3(7.55f, 1.3f, 9), 1.8f, Flood);
        _coolant = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Width - 0.2f, 0.02f, Depth - 6.4f) }, Position = new Vector3(0, 0.12f, 6.3f + (Depth - 6.4f) / 2),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.8f, 1f, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f }, Visible = false };
        Root.AddChild(_coolant);
        Doc("Document SCP-009", DocText, new Vector3(-2.2f, 0.05f, 3.5f));
        var cup = Item("cup", "cup", new Vector3(4, 0.05f, 2.5f)); // a 294 drink, to show the 30 m rule
        cup.Data.Name = "Cup of coffee"; cup.Data.R = 90; cup.Data.G = 50; cup.Data.B = 20;
        AnnexEffects.CuredAll += () => _frost = 0;
        Inventory.On500 += () => { if (_frost > 0) { _frost = 0; Say("The warmth in your chest fades.", 5); } };
    }

    const string DocText =
        "Item #: SCP-009\nObject Class: Euclid\n\n" +
        "Special Containment Procedures: SCP-009 is kept below -10 °C in a sealed tank, cooled by three units. " +
        "No liquids are permitted within 30 m of the chamber. Should the tank be breached, restart the cooling " +
        "units from the fuse room or flood the chamber with coolant and evacuate.\n\n" +
        "Description: SCP-009 is a reddish water-like substance with inverted thermal behaviour: it freezes when " +
        "heated and melts when cooled. Contact with skin converts the body's water into SCP-009 over several " +
        "minutes. Subjects remain conscious throughout, and report only 'a slight warmth'.\n\n" +
        "— original article by Chameleon X; image by S D Locke, from The Cut (CC BY-SA 3.0)";

    void Fuse(int i)
    {
        if (!_breached) { Say("The fuse box is humming. Everything is on."); return; }
        if (_fuses[i]) { Say("This fuse is already in."); return; }
        _fuses[i] = true;
        Sfx.Play2D(Player, "SFX\\Interact\\LeverFlip.ogg");
        _fuseLamps[i].MaterialOverride = AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true);
        _unitLamps[i + 1].MaterialOverride = AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true);
        if (UnitsOn) { Sfx.Play2D(Player, "SFX\\General\\GeneratorOn.ogg"); Say("The cooling units spin back up. The red ice starts to melt back.", 6); }
    }

    void Flood()
    {
        if (_flooded) { Say("The valve is already open."); return; }
        _flooded = true;
        _coolant.Visible = true;
        Sfx.Play2D(Player, "SFX\\General\\Hiss.ogg");
        Say("Freezing coolant floods the chamber floor. The red ice stops spreading. It's bitterly cold. Get out.", 7);
    }

    void AddPatch(Vector3 at, float r)
    {
        // a glassy red puddle, a faint frosted halo around it, and a few shards that grow out of it
        int seed = _patches.Count * 7 + 900;
        var n = new Node3D { Position = at + new Vector3(0, 0.006f, 0), Scale = new Vector3(0.05f, 1, 0.05f), Rotation = new Vector3(0, Rnd(0, Mathf.Tau), 0) };
        Root.AddChild(n);
        n.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(r, seed), MaterialOverride = AnnexMeshX.RedIce(true) });
        var halo = new MeshInstance3D { Mesh = AnnexMeshX.Puddle(r * 1.25f, seed + 1, 24, 0.004f), Position = new Vector3(0, -0.003f, 0),
            MaterialOverride = AnnexMesh.Solid(new Color(0.45f, 0.05f, 0.08f, 0.35f), 0.15f) };
        n.AddChild(halo);
        var shards = AnnexMeshX.IceCluster(seed + 2, Rand(2, 6), r * 0.45f, AnnexMeshX.RedIce());
        shards.Scale = Vector3.One * 0.01f;
        n.AddChild(shards);
        _patches.Add(new Patch { Node = n, Shards = shards, At = at, R = r });
    }

    public override void Tick(float ft)
    {
        var pl = PlayerLocal;
        bool inChamber = PlayerInside && pl.Z > 6.5f;
        if (!_breached && inChamber)
        {
            _breached = true;
            _fuses[0] = _fuses[1] = false;
            Sfx.Play2D(Player, "SFX\\General\\GlassBreak.ogg");
            Say("The tank cracks. Two cooling units sputter and die.", 6);
            for (int i = 0; i < 2; i++) { _fuseLamps[i].MaterialOverride = AnnexKit.Flat(new Color(0.9f, 0.15f, 0.1f), true); _unitLamps[i + 1].MaterialOverride = AnnexKit.Flat(new Color(0.9f, 0.15f, 0.1f), true); }
            AddPatch(Tank + new Vector3(1.6f, 0, -0.8f), 0.7f);
        }
        _panel.Text = !_breached ? "TANK  -14.2 °C\nUNITS 3/3" : $"TANK  {(UnitsOn || _flooded ? -8.0 : 6.5):0.0} °C\nUNITS {(UnitsOn ? 3 : 1)}/3{(_flooded ? "\nFLOODED" : "")}";

        // spread, or melt back once the units run again
        if (_breached && !_flooded && !UnitsOn && _patches.Count < 45)
        {
            _spreadTimer += ft;
            if (_spreadTimer > 70 * 8)
            {
                _spreadTimer = 0;
                var src = _patches[Rng.Next(_patches.Count)];
                float a = Rnd(0, Mathf.Tau), d = src.R + Rnd(0.4f, 1.0f);
                var at = src.At + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                if (Mathf.Abs(at.X) < Width / 2 - 0.6f && at.Z > 1f && at.Z < Depth - 1.5f && !(at.X < -3.5f && at.Z < 6.5f))
                    AddPatch(at, Rnd(0.45f, 0.9f));
            }
        }
        else if (UnitsOn && _patches.Count > 0 && Rand(1, 140) == 1)
        {
            _patches[^1].Melt = Mathf.Max(_patches[^1].Melt, 0.001f);
        }

        for (int i = _patches.Count - 1; i >= 0; i--)
        {
            var pt = _patches[i];
            pt.Age += ft;
            float grow = Mathf.Clamp(pt.Age / (70 * 4f), 0, 1);
            float g = 1 - (1 - grow) * (1 - grow);               // ease out
            if (pt.Melt > 0)
            {
                pt.Melt += ft / (70 * 3f);
                g *= Mathf.Max(0, 1 - pt.Melt);
                if (pt.Melt >= 1) { pt.Node.QueueFree(); _patches.RemoveAt(i); continue; }
            }
            pt.Node.Scale = new Vector3(Mathf.Max(0.05f, g), 1, Mathf.Max(0.05f, g));
            pt.Shards.Scale = Vector3.One * Mathf.Max(0.01f, Mathf.Clamp((pt.Age - 70 * 2f) / (70 * 3f), 0, 1)) * (pt.Melt > 0 ? g : 1);
        }
        for (int i = 0; i < 3; i++) if (i == 0 || _fuses[i - 1]) _fans[i].RotateZ(0.25f * ft);
        if (_flooded && _valve.RotationDegrees.X < 720) _valve.RotateX(0.08f * ft);

        // the flood's cold
        if (_flooded && inChamber) { Player.Stamina = Mathf.Max(0, Player.Stamina - 0.35f * ft); A.Ui.Tint(new Color(0.6f, 0.8f, 1f, 0.15f)); }

        // touching red ice
        if (Player.KillTimer >= 0 && PlayerInside && pl.Y < 0.6f)
            foreach (var pt in _patches)
                if (pt.Melt <= 0 && pt.Age > 70 && new Vector2(pt.At.X - pl.X, pt.At.Z - pl.Z).Length() < pt.R * 0.9f + 0.15f) { Expose(8); break; }
        if (_frost > 0)
        {
            float rate = 100f / (70 * 180);
            if (_flooded && inChamber || UnitsOn && inChamber) rate *= 0.5f;
            if (Player.Bloodloss > 0 || Player.Injuries > 1) rate *= 1.5f;
            _frost += rate * ft;
            A.Ui.Vignette(new Color(0.75f, 0.03f, 0.06f), Mathf.Clamp(_frost / 100f, 0, 1));
            if (_frost > 40 && Rand(1, 900) == 1) Say("Your fingertips are red and glassy. You feel warm.", 5);
            if (_frost >= 100 && Player.KillTimer >= 0)
                Player.Kill("Subject D-9341 was found converted into SCP-009 from the extremities inward. EEG data suggests the subject remained conscious until the conversion reached the brain stem.");
        }

        // SCP-294 drinks carried within 30 m turn to red ice
        if (DistTo(Tank) < 30)
            foreach (var s in Inv.Slots)
                if (s != null && s.Data.TempName == "cup" && !s.Data.Name.StartsWith("Cup of red ice"))
                {
                    s.Data.Name = "Cup of red ice";
                    s.Data.R = 180; s.Data.G = 10; s.Data.B = 15;
                    Say("The drink in your cup has frozen solid. It's red, and warm to the touch.", 6);
                }
    }

    void Expose(float amount)
    {
        if (!_warned || _frost <= 0) { Say("You touched the red ice. A slight warmth spreads from your feet.", 6); _warned = true; }
        _frost = Mathf.Max(_frost, 1) + amount * 0.002f;
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "cup" || !item.Data.Name.StartsWith("Cup of red ice")) return false;
        Inv.RemoveItem(item);
        _frost = Mathf.Max(_frost, 35);
        Say("You put the red ice in your mouth. It melts on your tongue, warm. Then it doesn't stop.", 7);
        return true;
    }

    public override void Test(string arg)
    {
        if (arg == "touch") Expose(8);
        else if (arg == "fuses") { Fuse(0); Fuse(1); }
        else if (arg == "flood") Flood();
    }

    public override string Describe() => $"patches {_patches.Count} frost {_frost:0} units {(UnitsOn ? "on" : "off")} flood {_flooded}";
}
