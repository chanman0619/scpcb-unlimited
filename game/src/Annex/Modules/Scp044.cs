using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-044 "World War II Era Molecular-Fission Cannon" (FritzWillie). A big HCZ rail bay: the howitzer on its tracks aimed
/// down a freight tunnel that ends at a sealed blast door to the outer service road; vent fans (the muzzle bleeds hydrogen
/// and free oxygen - the procedures want the bay well ventilated), the muzzle cover and its winch, a loading crane, the
/// fire-control booth with the test-fire log, and a bear-shaped hole in the far wall.
/// Uncover it, load anything (items, the crates, the crane-lifted filing cabinet, the old engine block); the blast scales
/// with the mass and with how long it sits in the breech. Fire: too little and the door holds, enough and it blows open -
/// a way out toward Gate B - too much and the bay's roof comes down. Climbing into the barrel is the end of you. The fans
/// run off a breaker that trips: with them off the gas builds, and firing into a bay full of it blows the whole place up.
/// </summary>
public sealed class Scp044 : AnnexModule
{
    public override string Number => "044";
    public override string Title => "World War II Era Molecular-Fission Cannon";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 14f;
    public override float Depth => 26f;
    public override int EntranceKey => 2;   // the article names no clearance: Safe class default, Level 2

    const float H = 6.0f;
    const float TunnelZ = 18f;              // the bay z 0..18, the freight tunnel beyond
    const float GunZ = 9f;                  // the model's origin (breech toward the door, muzzle toward the tunnel)
    static readonly Vector3 BreechAt = new(0, 2.25f, GunZ - 4.6f);
    static readonly Vector3 Booth = new(-5.2f, 0, 2.6f);
    static readonly Vector3 FanPanel = new(6.875f, 1.3f, 8.0f);   // the breaker box's back on the +x wall (x 7)
    static readonly Vector3 Winch = new(2.2f, 1.1f, 16.4f);
    static readonly Vector3 WinchDrum = new(3.1f, 0.5f, 16.4f);
    static readonly Vector3 Pulley = new(0.0f, 4.9f, TunnelZ - 0.2f);
    Node3D _drum = null!, _coverLug = null!;
    MeshInstance3D _cableA = null!, _cableB = null!;

    Node3D _gun = null!, _cover = null!, _breech = null!, _door = null!, _rubble = null!;
    readonly List<Node3D> _fans = new();
    readonly List<(string name, float kg, Node3D node, Vector3 at)> _loadables = new();
    Label3D _readout = null!;
    float _loadedKg, _soak, _gas, _tripT = 70 * Rnd(180, 360);
    Node3D _winchBox = null!, _fanBox = null!;
    bool _covered = true, _breechOpen, _fansOn = true, _doorBlown, _collapsed, _wrecked;
    readonly List<string> _loaded = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(4.6f, 0, 1.2f), new Vector3(0, 2.0f, 12f));

    public override void Build()
    {
        float hw = Width / 2;
        var concrete = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), concrete, AnnexKit.Mat("ceiling.jpg"), H);
        // the tunnel: a narrower bore beyond z 18, walls either side
        Partition(new Vector3(-hw, 0, TunnelZ), new Vector3(hw, 0, TunnelZ), H, concrete, new AnnexKit.Hole(hw - 2.6f, 5.2f, 0, 4.6f));
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (2.6f + (hw - 2.68f) / 2), H / 2, (TunnelZ + Depth) / 2 - 0.02f), new Vector3(hw - 2.68f, H, Depth - TunnelZ - 0.24f), concrete, 2f, true);
        Kit.Box(new Vector3(0, (4.6f + H) / 2, (TunnelZ + Depth) / 2 - 0.02f), new Vector3(5.2f, H - 4.6f, Depth - TunnelZ - 0.24f), concrete, 2f, true);
        foreach (float z in new[] { 4f, 10f, 15.5f }) foreach (float x in new[] { -3.5f, 3.5f }) Kit.Light(new Vector3(x, H - 0.2f, z), new Color(1f, 0.9f, 0.75f), 2.0f, 11);
        Kit.Light(new Vector3(0, 4.3f, 22f), new Color(1f, 0.55f, 0.3f), 0.8f, 8);

        // the rails, sleepers under them, all the way into the tunnel
        var iron = AnnexMesh.Solid(new Color(0.3f, 0.29f, 0.28f), 0.6f, 0.6f);
        var sleeper = AnnexMesh.Solid(new Color(0.25f, 0.2f, 0.15f), 0.95f);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 0.75f, 0.06f, (2f + Depth - 0.6f) / 2), new Vector3(0.09f, 0.12f, Depth - 2.6f), iron, 1f, false);
        for (float z = 2.2f; z < Depth - 0.8f; z += 0.9f) Kit.Box(new Vector3(0, 0.02f, z), new Vector3(2.2f, 0.04f, 0.25f), sleeper, 1f, false);

        // the gun, muzzle toward the tunnel
        _gun = Model("cannon044", new Vector3(0, 0, GunZ), 180);
        _cover = (Node3D)_gun.FindChild("Cover", true, false)!;
        _breech = (Node3D)_gun.FindChild("Breech", true, false)!;
        Kit.Collider(new Vector3(0, 1.4f, GunZ - 0.5f), new Vector3(2.3f, 2.8f, 9f));
        Kit.Collider(new Vector3(0, 1.45f, GunZ + 5.2f), new Vector3(1.3f, 2.9f, 7.4f));   // the barrel overhang, down to the floor: no walking under or into it
        Click(BreechAt + new Vector3(0, 0, -0.4f), 2.0f, BreechClick);
        Click(Winch, 1.6f, () => { _covered = !_covered; AnnexEquip.SetBreaker(_winchBox, _covered); Sound("SFX\\Interact\\LeverFlip.ogg", Winch, 8); Say(_covered ? "The winch lowers the canvas cover back over the muzzle." : "The winch clanks. The muzzle cover rises and swings clear - a breath of warm, sharp air comes out of the bore.", 5); });
        _winchBox = Model("breakerbox", Winch with { Y = 0.9f }, 0, true);
        // it stands in the open bay: a backboard on two floor posts with foot plates (the box's back sits on the board)
        var frame = AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.3f), 0.6f, 0.5f);
        Kit.Box(new Vector3(Winch.X, 1.3f, Winch.Z + 0.135f), new Vector3(0.6f, 1.6f, 0.03f), frame, 1f, true);
        foreach (int sx in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(Winch.X + sx * 0.25f, 1.05f, Winch.Z + 0.19f), new Vector3(0.06f, 2.1f, 0.08f), frame, 1f, false);
            Kit.Box(new Vector3(Winch.X + sx * 0.25f, 0.01f, Winch.Z + 0.19f), new Vector3(0.2f, 0.02f, 0.3f), frame, 1f, false);
        }
        // the winch: a drum on a frame by the switch, its cable up to a pulley over the tunnel mouth and back down to the cover's lug
        var iron2 = AnnexMesh.Solid(new Color(0.3f, 0.29f, 0.28f), 0.6f, 0.6f);
        foreach (int sz in new[] { -1, 1 }) Kit.Box(WinchDrum + new Vector3(0, -0.2f, sz * 0.3f), new Vector3(0.5f, 0.5f, 0.06f), iron2, 1f, true);
        _drum = new Node3D { Position = WinchDrum };
        Root.AddChild(_drum);
        AnnexMesh.Cyl(_drum, Vector3.Zero, 0.16f, 0.52f, AnnexMesh.Solid(new Color(0.18f, 0.18f, 0.18f), 0.6f, 0.5f), new Vector3(90, 0, 0), 16);
        for (int k = 0; k < 7; k++) AnnexMesh.Torus(_drum, new Vector3(0, 0, -0.21f + k * 0.07f), 0.17f, 0.012f, AnnexMesh.Solid(new Color(0.5f, 0.5f, 0.5f), 0.4f, 0.8f), new Vector3(90, 0, 0));
        Kit.Box(WinchDrum + new Vector3(0.3f, -0.3f, 0), new Vector3(0.3f, 0.3f, 0.3f), AnnexMesh.Solid(new Color(0.25f, 0.3f, 0.45f), 0.6f, 0.3f), 1f, false);   // the motor
        AnnexMesh.Cyl(Root, Pulley, 0.14f, 0.06f, iron2, new Vector3(0, 0, 90), 14);
        Kit.Box(Pulley + new Vector3(0, 0.2f, 0.06f), new Vector3(0.08f, 0.4f, 0.06f), iron2, 1f, false);
        var cable = AnnexMesh.Solid(new Color(0.45f, 0.45f, 0.45f), 0.4f, 0.8f);
        _cableA = AnnexMesh.Box(Root, Vector3.Zero, Vector3.One, cable);
        _cableB = AnnexMesh.Box(Root, Vector3.Zero, Vector3.One, cable);
        _coverLug = (Node3D)_gun.FindChild("CoverLug", true, false)!;
        Kit.Plate("MUZZLE COVER\nKEEP FITTED", new Vector3(Winch.X, 1.75f, Winch.Z + 0.108f), 180, 0.4f, AnnexPlates.Style.Caution);   // on the backboard over the box

        // the blast door at the end of the tunnel, and the rubble that waits for a bad shot
        _door = new Node3D { Name = "BlastDoor", Position = new Vector3(0, 0, Depth - 0.4f) };
        Root.AddChild(_door);
        Kit.Box(new Vector3(0, 2.3f, 0), new Vector3(5.1f, 4.6f, 0.5f), AnnexMesh.Solid(new Color(0.35f, 0.33f, 0.3f), 0.6f, 0.5f), 2f, true, _door);
        var stripe = AnnexMesh.Solid(new Color(0.85f, 0.65f, 0.1f), 0.7f);
        for (int i = 0; i < 6; i++) Kit.Box(new Vector3(-2.1f + i * 0.85f, 0.6f, -0.27f), new Vector3(0.35f, 0.8f, 0.02f), stripe, 1f, false, _door, 35);
        Kit.Plate("SERVICE ROAD - SEALED\nBY ORDER OF SITE COMMAND", new Vector3(0, 2.8f, -0.27f), 180, 0.9f, AnnexPlates.Style.Danger, _door);
        Click(new Vector3(0, 1.5f, Depth - 1.2f), 2.5f, Through, () => _doorBlown && !_collapsed);
        _rubble = new Node3D { Name = "Rubble", Visible = false };
        Root.AddChild(_rubble);
        var rock = AnnexKit.Mat("concretewall.jpg");
        var rr = new System.Random(44);
        for (int i = 0; i < 40; i++) Kit.Box(new Vector3((i % 2 == 0 ? 1 : -1) * (1.5f + (float)rr.NextDouble() * (hw - 2.5f)), 0.2f + (float)rr.NextDouble() * 1.4f + i * 0.0037f, TunnelZ - 6 + (float)rr.NextDouble() * 7), new Vector3(0.6f + (float)rr.NextDouble(), 0.4f + (float)rr.NextDouble() * 0.6f, 0.6f + (float)rr.NextDouble()), rock, 1f, false, _rubble, (float)rr.NextDouble() * 90);

        // vent fans high on the side walls, and their breaker panel
        foreach (var (x, z) in new[] { (-hw + 0.1f, 6f), (-hw + 0.1f, 13f), (hw - 0.1f, 13f) })
        {
            Kit.Box(new Vector3(x, 4.6f, z), new Vector3(0.12f, 1.4f, 1.4f), iron, 1f, false);
            var fan = new Node3D { Position = new Vector3(x + (x < 0 ? 0.1f : -0.1f), 4.6f, z) };
            Root.AddChild(fan);
            for (int b = 0; b < 4; b++) Kit.Box(new Vector3(b * 0.006f, 0, 0), new Vector3(0.03f, 1.15f, 0.22f), AnnexMesh.Solid(new Color(0.5f, 0.5f, 0.5f), 0.5f, 0.5f), 1f, false, fan).RotationDegrees = new Vector3(b * 45, 0, 0);
            _fans.Add(fan);
        }
        _fanBox = Model("breakerbox", FanPanel with { Y = 0.9f }, 90, true);   // yaw 90: back (+z) to the wall, panel facing the bay
        Kit.Plate("VENTILATION\nKEEP RUNNING", new Vector3(6.988f, 2.1f, FanPanel.Z), -90, 0.4f, AnnexPlates.Style.Caution);
        Click(FanPanel, 1.5f, () => { if (_fansOn) { Say("The fans are running.", 3); return; } _fansOn = true; AnnexEquip.SetBreaker(_fanBox, true); _tripT = 70 * Rnd(200, 400); Sound("SFX\\Interact\\LeverFlip.ogg", FanPanel, 8); Say("You reset the breaker. The fans spin up with a long rising whine.", 5); });

        // the fire-control booth: a glass-fronted box by the door, the FIRE key, the readout
        // (user 2026-12-13) the bay's concrete, and a cube: out to the room's -x wall, 3 m tall, roofed over its whole floor
        var booth = concrete;
        const float BH = 3.0f;
        // the corner closed (user 2026-12-14: "not sealed at the corner"): the back wall (faces at z +1.6 and +1.72) runs
        // up to the side wall's plane, and the side wall starts at the back wall's outer face, so they meet with no slot
        float bx0 = -hw, bx1 = Booth.X + 1.6f;
        Kit.Wall(new Vector3(bx1, 0, Booth.Z + 1.6f), new Vector3(bx0, 0, Booth.Z + 1.6f), BH, booth, null, 0.12f, 2f, true);   // a wall, not a box: the concrete's bands run level like the bay's
        Kit.Wall(new Vector3(Booth.X + 1.6f, 0, Booth.Z + 1.72f), new Vector3(Booth.X + 1.6f, 0, WallT), BH, booth, new[] { new AnnexKit.Hole(0.52f, 1.0f, 0, 2.1f), new AnnexKit.Hole(1.72f, 0.9f, 1.0f, 2.1f, true) }, 0.12f);
        Kit.Box(new Vector3((bx0 + Booth.X + 1.72f) / 2, BH + 0.06f, (WallT + Booth.Z + 1.66f) / 2), new Vector3(Booth.X + 1.72f - bx0, 0.12f, Booth.Z + 1.66f - WallT), booth, 2f, true);
        Kit.Light(new Vector3(Booth.X - 0.2f, BH - 0.05f, Booth.Z), new Color(1f, 0.92f, 0.8f), 1.3f, 5);   // roofed in: its own ceiling light
        // the console under the window, its operator side toward the back of the booth (the doorway, z 2.8..3.8, stays clear)
        Model("console", new Vector3(Booth.X + 1.1f, 0, 1.6f), 90, true);
        Kit.Box(new Vector3(Booth.X + 1.47f, 1.25f, 1.6f), new Vector3(0.05f, 0.5f, 0.6f), AnnexMesh.Solid(new Color(0.2f, 0.21f, 0.22f), 0.5f, 0.4f), 1f, false);   // the readout's housing on the console's back edge
        _readout = Kit.Readout(new Vector3(Booth.X + 1.44f, 1.3f, 1.6f), -90, 0.5f, 0.36f, new Color(1f, 0.75f, 0.3f), 22);
        _scr = ConsoleScreen(new Vector3(Booth.X + 1.1f, 0, 1.6f), 90, "FIRE CONTROL 044", () => _wrecked ? "NO SIGNAL" : $"BREECH  {(_breechOpen ? "OPEN" : "SHUT")}\nLOAD    {_loadedKg:0} KG\n{(_breechOpen ? "NOT ARMED" : _loadedKg > 0 ? "READY TO FIRE" : "EMPTY")}");
        Click(new Vector3(Booth.X + 1.0f, 1.0f, 1.6f), 1.4f, Fire);
        // the paperwork on one table against the booth's back wall (user 2026-12-13: not two separate stands)
        var tableAt = new Vector3(Booth.X - 0.75f, 0, Booth.Z + 1.6f - 0.06f - 0.33f);
        var wood = AnnexMesh.Solid(new Color(0.42f, 0.3f, 0.2f), 0.8f, 0f);
        var legs = AnnexMesh.Solid(new Color(0.25f, 0.26f, 0.27f), 0.5f, 0.5f);
        Kit.Box(tableAt + new Vector3(0, 0.74f, 0), new Vector3(1.3f, 0.04f, 0.62f), wood, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(tableAt + new Vector3(sx * 0.6f, 0.36f, sz * 0.26f), new Vector3(0.04f, 0.72f, 0.04f), legs, 1f, false);
        Kit.Box(tableAt + new Vector3(0, 0.68f, 0.27f), new Vector3(1.16f, 0.08f, 0.02f), legs, 1f, false);   // the back apron
        Doc("Document SCP-044", DocText, tableAt + new Vector3(-0.3f, 0.8f, 0));
        Doc("044 Test-Fire Log", FireLog, tableAt + new Vector3(0.3f, 0.8f, 0.02f));

        // the gantry crane and things worth firing
        Kit.Box(new Vector3(0, H - 0.6f, 6f), new Vector3(Width - 0.4f, 0.4f, 0.5f), iron, 1f, false);
        Kit.Box(new Vector3(3.6f, H - 1.6f, 6f), new Vector3(0.06f, 1.6f, 0.06f), iron, 1f, false);
        Loadable("crate", 150, () => Kit.Prop("GFX\\map\\Props\\crate1.x", new Vector3(4.6f, 0, 3.0f), 20, 1f, true)!, new Vector3(4.6f, 0.6f, 3.0f));
        Loadable("crate", 150, () => Kit.Prop("GFX\\map\\Props\\crate2.x", new Vector3(5.4f, 0, 4.6f), -10, 1f, true)!, new Vector3(5.4f, 0.6f, 4.6f));
        Loadable("filing cabinet", 300, () => Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-6.4f, 0, 9.0f), -90, 1f, true)!, new Vector3(-6.4f, 0.8f, 9.0f));
        Loadable("engine block", 1100, () => { var n = new Node3D { Position = new Vector3(5.2f, 0, 11f) }; Root.AddChild(n); Kit.Box(new Vector3(0, 0.45f, 0), new Vector3(1.0f, 0.9f, 0.8f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.21f), 0.6f, 0.6f), 1f, true, n); return n; }, new Vector3(5.2f, 0.9f, 11f));

        // the bear-shaped hole in the far wall (a test-fire joke nobody owns up to)
        var black = AnnexMesh.Solid(new Color(0.01f, 0.01f, 0.01f), 1f);
        foreach (var (c, s) in new[] { (new Vector3(4.6f, 2.2f, 0), new Vector3(1.1f, 1.5f, 0.02f)), (new Vector3(4.6f, 3.4f, 0), new Vector3(0.7f, 0.7f, 0.02f)), (new Vector3(4.3f, 3.85f, 0), new Vector3(0.22f, 0.22f, 0.02f)), (new Vector3(4.9f, 3.85f, 0), new Vector3(0.22f, 0.22f, 0.02f)) })
            AnnexMesh.Ball(Root, c with { Z = TunnelZ - 0.11f }, 0.5f, black, s);
    }

    void Loadable(string name, float kg, System.Func<Node3D> make, Vector3 clickAt)
    {
        var n = make();
        _loadables.Add((name, kg, n, clickAt));
        Click(clickAt, 1.6f, () => CraneLoad(n), () => n.Visible && _breechOpen);
    }

    void CraneLoad(Node3D n)
    {
        var l = _loadables.First(x => x.node == n);
        n.Visible = false;
        foreach (var c in n.FindChildren("*", "CollisionShape3D", true, false)) ((CollisionShape3D)c).Disabled = true;
        _loadedKg += l.kg; _loaded.Add(l.name);
        Sound("SFX\\Door\\BigDoorOpen2.ogg", BreechAt, 10, 0.7f);
        Say($"The crane takes the {l.name} up and over, and lowers it into the open breech. ({_loadedKg:0} kg loaded)", 5);
    }

    void BreechClick()
    {
        if (_wrecked) return;
        if (!_breechOpen)
        {
            _breechOpen = true;
            Sound("SFX\\Door\\BigDoorOpen.ogg", BreechAt, 10, 0.6f);
            Say("You haul the breech door open. Inside: a dark, warm air-compression chamber. Hold an item and use it to load it, or work the crane.", 6);
            return;
        }
        A.Ui.ShowDialog("SCP-044", $"The breech is open. Loaded: {(_loaded.Count == 0 ? "nothing" : string.Join(", ", _loaded))}.", new[] { "Close the breech", "Climb in", "Leave it open" }, k =>
        {
            A.Ui.CloseDialog();
            if (k == 0) { _breechOpen = false; Sound("SFX\\Door\\BigDoorClose.ogg", BreechAt, 10, 0.6f); }
            if (k == 1) StartClimb();
        });
    }

    public override bool UseItem(ItemNode item)
    {
        if (!_breechOpen || DistTo(BreechAt) > 2.6f) return false;
        var nm = item.Data.Name;
        float kg = Mass(item.Data.TempName, nm);
        Inv.RemoveItem(item);
        _loadedKg += kg; _loaded.Add(nm);
        Say($"You push the {nm} into the breech. It's swallowed by the dark. ({(kg < 1 ? $"{kg * 1000:0} g" : $"{kg:0.#} kg")} - {_loadedKg:0.##} kg loaded)", 4);
        return true;
    }

    /// <summary>What a carried item really weighs (kg), by its template: a keycard is 5 g, a vest 4.5 kg.</summary>
    static float Mass(string temp, string name) => temp switch
    {
        "paper" or "oldpaper" or "ticket" => 0.005f,
        var t when t.StartsWith("key") => t == "key" ? 0.02f : 0.005f,
        "misc" => name switch { "Electronical components" => 0.3f, "Origami" => 0.002f, "Magnesium Ribbon" => 0.02f, "Pulped Paper" => 0.05f, "Novelty Foam Finger" => 0.1f, "Corroded Key Card" => 0.005f, _ => 0.005f },
        "vest" => 4.5f, "finevest" => 7f, "veryfinevest" => 11f,
        "hazmatsuit" or "hazmatsuit2" => 3f, "hazmatsuit3" => 6f,
        "gasmask" or "supergasmask" => 0.7f, "gasmask3" => 1.2f,
        "cup" => 0.35f, "emptycup" => 0.1f,
        "scp500" or "pill" or "scp500death" => 0.001f,
        "firstaid" or "firstaid2" => 1.2f, "finefirstaid" => 0.4f, "veryfinefirstaid" => 0.3f,
        "scp148" => 6f, "scp148ingot" => 4f,
        "nav" => 0.4f, "radio" or "fineradio" or "veryfineradio" or "18vradio" => 0.7f,
        "cigarette" or "420s" or "420" => 0.002f,
        "hand" or "hand2" => 0.45f,
        "bat" => 0.045f, "18vbat" => 0.4f, "killbat" => 0.045f,
        "fineeyedrops" or "supereyedrops" or "eyedrops" => 0.03f,
        "scp714" => 0.008f, "scp1025" => 0.6f, "scp513" => 0.25f, "clipboard" => 0.35f, "1123" => 0.9f,
        "supernv" or "nvgoggles" or "finenvgoggles" => 0.55f,
        "syringe" or "finesyringe" or "veryfinesyringe" => 0.015f,
        "scp1499" or "super1499" => 0.6f, "badge" => 0.03f, "coin" or "25ct" => 0.006f, "wallet" => 0.15f, "scp427" => 0.05f, "scp860" => 0.03f,
        ScpcbD.World.Guns.P90 => 3.0f, "p90mag" or "mag" => 0.55f, "knife" or "scp034" => 0.25f,
        "tranq027" => 1.1f, "dart027" => 0.01f, "flame031" => 9f, "scp018" => 0.1f, "goo018" => 0.5f, "lamp017" or "uvlamp030" => 1.5f,
        "sealant015" => 1.2f, "scp010collar" => 0.4f, "scp010remote" => 0.3f, "scp005" => 0.02f, "scp006" => 0.15f, "scp013" or "matches" => 0.01f,
        "scp025" => name switch { "Old Work Boots" => 1.6f, "1970s Sweater Vest" => 0.3f, "Wool Scarf" => 0.2f, _ => 0.3f },
        "tape024" => 0.25f, "apple026" => 0.18f, "scp030" => 0.4f, "tincture030" => 0.1f, "wire030" => 0.2f, "crystal030" => 0.3f,
        "scp033" => 0.005f, "pet040c" => 2f, "kit042" => 1.5f, "scp043" => 0.5f, "card048" => 0.005f, "lavender049" => 0.01f,
        _ => 0.3f,
    };

    float Yield => _loadedKg * (1f + Mathf.Min(1.5f, _soak / (70 * 60)));   // a minute in the chamber and it's half as strong again

    Screen _scr = null!;
    void Fire()
    {
        if (_wrecked) { Say("The console is dead.", 3); return; }
        if (_breechOpen) { _scr.Did("REFUSED: BREECH OPEN", true); Say("BREECH OPEN - the console won't arm until it's shut.", 4); return; }
        if (_loadedKg <= 0) { _scr.Did("DRY FIRE", true); Say("The firing key turns. A hollow clunk from the breech: nothing loaded.", 4); return; }
        bool inBay = PlayerInside && !InBooth; _scr.Did($"FIRED {_loadedKg:0} KG");
        // the shot: no words on screen (user 2026-12-13), only the noise and the shake
        Sound("SFX\\Alarm\\Alarm2_1.ogg", Booth, 14, 0.6f);
        Sound(AnnexMesh.AssetPath("cannon044.wav"), new Vector3(0, 2.25f, GunZ + 8f), 80, 1f);
        Sound(AnnexMesh.AssetPath("cannon044.wav"), Booth + new Vector3(0, 1.5f, 0), 30, 0.8f);
        Player.CameraShake = 30;
        float y = Yield;
        GD.Print($"[044] fire: {_loadedKg} kg soak {_soak / 70:0}s yield {y:0} gas {_gas:0} cover {(_covered ? "on" : "off")}");
        if (_gas > 70)
        {
            _wrecked = true; _collapsed = true; _rubble.Visible = true;
            Player.Kill("The muzzle flash met the gas in the bay. SCP-044's docking station was destroyed in the explosion.", ScpcbD.Player.DeathKind.Default);
            return;
        }
        if (_covered) y *= 0.3f;   // the shot goes into the cover and up into the tunnel roof
        _loadedKg = 0; _soak = 0; _loaded.Clear();
        if (y > 2400)
        {
            _collapsed = true; _wrecked = true; _rubble.Visible = true;
            if (inBay) { Player.Kill("The bay's roof came down after the shot. SCP-044's yield scales with what it is fed.", ScpcbD.Player.DeathKind.Default); return; }
        }
        else if (y >= 300)
        {
            if (!_doorBlown) { _doorBlown = true; _door.Visible = false; foreach (var c in _door.FindChildren("*", "CollisionShape3D", true, false)) ((CollisionShape3D)c).Disabled = true; }
        }
        if (inBay) Player.Injuries += 0.6f;
    }

    bool InBooth { get { var p = PlayerLocal; return InsideLocal(p) && p.X < Booth.X + 1.6f && p.Z < Booth.Z + 1.6f; } }

    void Through()
    {
        var room = Facility.FindRoom("gatebentrance") ?? Facility.FindRoom("gateb");
        if (room == null) { Say("Beyond the door: a collapsed service road. No way through.", 4); return; }
        var node = Facility.RoomNodes[room];
        Say("You climb through the hole where the blast door was and follow the service road in the dark, toward the lights of Gate B.", 7);
        Player.Teleport(node.GlobalPosition + new Vector3(0, 0.3f, 0));
        GD.Print("[044] through the blown door to gate B");
    }

    public override void Tick(float ft)
    {
        if (_climbT >= 0) { TickClimb(ft); A.Ui.Fade = Mathf.Max(A.Ui.Fade, 0); }
        // the cover swings on its hinge as the winch hauls it up (or lets it down); the breech door swings out on its hinge
        float was = _cover.RotationDegrees.X;
        float cov = Mathf.MoveToward(was, _covered ? 0f : 100f, 0.9f * ft);
        _cover.RotationDegrees = new Vector3(cov, 0, 0);
        if (cov != was) _drum.RotateZ((cov - was) * 0.04f);
        _breech.RotationDegrees = new Vector3(0, Mathf.MoveToward(_breech.RotationDegrees.Y, _breechOpen ? 100f : 0f, 2.2f * ft), 0);
        Stretch(_cableA, L(_coverLug.GlobalPosition), Pulley + new Vector3(0, -0.14f, 0));
        Stretch(_cableB, Pulley + new Vector3(0.12f, 0, 0), WinchDrum + new Vector3(-0.05f, 0.16f, 0));
        if (_loadedKg > 0 && !_breechOpen) _soak += ft;
        // the fans: a breaker that trips every few minutes; off, the bay fills with the muzzle's gas
        if (_fansOn && (_tripT -= ft) <= 0) { _fansOn = false; AnnexEquip.SetBreaker(_fanBox, false); Sound("SFX\\Room\\Blackout.ogg", FanPanel, 12); if (PlayerInside) Say("The fans wind down to silence. The warm, sharp smell from the muzzle starts to build.", 5); }
        foreach (var f in _fans) if (_fansOn) f.RotateX(0.25f * ft);
        _gas = Mathf.Clamp(_gas + (_fansOn ? -0.08f : (_covered ? 0.015f : 0.04f)) * ft, 0, 100);
        if (_gas > 50 && PlayerInside) A.Ui.Tint(new Color(0.9f, 0.9f, 0.6f, (_gas - 50) / 300f));
        _readout.Text = _wrecked ? "-- NO SIGNAL --" : $"LOAD {_loadedKg,6:0} KG\nSOAK {_soak / 70,6:0} S\nCOVER {(_covered ? "FITTED" : "CLEAR")}\nH2/O2  {_gas,4:0}%{(_gas > 70 ? " !!" : "")}";
    }

    static void Stretch(MeshInstance3D m, Vector3 a, Vector3 b)
    {
        var d = b - a; float len = d.Length();
        if (len < 0.001f) return;
        var y = d / len;
        var x = Mathf.Abs(y.Dot(Vector3.Forward)) > 0.9f ? Vector3.Right : y.Cross(Vector3.Forward).Normalized();
        var z = x.Cross(y);
        m.Transform = new Transform3D(new Basis(x * 0.012f, y * len, z * 0.012f), (a + b) / 2);
    }

    // climbing into the breech (user 2026-12-13): up to the mouth, hauling yourself over the lip, crawling into the
    // warm dark of the chamber - then black, the breech door swinging shut behind you, and the report
    float _climbT = -1;
    Vector3 _climbEye;
    void StartClimb()
    {
        _climbT = 0;
        _climbEye = L(Player.Camera.GlobalPosition);
        Player.Playable = false;
        Player.SetNoclip(true);
        Player.Crouch = false;
    }

    void TickClimb(float ft)
    {
        _climbT += ft;
        float sec = _climbT / 70;
        float face = Mathf.Pi + Mathf.DegToRad(RootYawDeg);   // facing +z: into the breech, toward the muzzle
        // the path is for the eye: up to the breech looking into it, down over the lip, then along the bore floor
        var mouth = new Vector3(0, 2.75f, BreechAt.Z + 0.1f);      // stood at the breech, looking down into the mouth
        var lip = new Vector3(0, 2.4f, BreechAt.Z + 0.5f);          // hauled up onto the lip, head in the opening
        var inside = new Vector3(0, 2.12f, BreechAt.Z + 1.45f);     // flat in the chamber, the bore pressing close
        var from = _climbEye;
        Vector3 eye; float pitch;
        if (sec < 1.2f) { float u = Mathf.SmoothStep(0, 1, sec / 1.2f); eye = from.Lerp(mouth, u); pitch = Mathf.Lerp(0, -0.55f, u); }
        else if (sec < 2.8f)
        {
            float u = Mathf.SmoothStep(0, 1, (sec - 1.2f) / 1.6f);
            eye = mouth.Lerp(lip, u) + new Vector3(0, 0.05f * Mathf.Sin(u * Mathf.Pi * 3), 0);   // heaving up in pulls
            pitch = Mathf.Lerp(-0.55f, -0.15f, u);
            Player.CameraShake = Mathf.Max(Player.CameraShake, 0.6f);
        }
        else { float u = Mathf.SmoothStep(0, 1, Mathf.Min(1, (sec - 2.8f) / 2.2f)); eye = lip.Lerp(inside, u) + new Vector3(0.02f * Mathf.Sin(u * 18), 0.015f * Mathf.Sin(u * 36), 0); pitch = -0.05f; }
        var at = eye with { Y = eye.Y - 1.5f };
        Player.Teleport(W(at), face);
        Player.GlobalPosition += Vector3.Up * (W(eye).Y - Player.Camera.GlobalPosition.Y);   // put the camera exactly on the path
        Player.SetPitch(pitch);
        // the effort: boots on the platform, knees and hands on steel, the scrape of crawling in
        int beat = (int)(sec / 0.45f);
        if (beat != _climbBeat && sec < 5f) { _climbBeat = beat; Sound($"SFX\\Step\\StepMetal{1 + beat % 2}.ogg", at + Vector3.Up, 5, sec < 1.2f ? 0.6f : 0.35f); }
        A.Ui.Fade = Mathf.Clamp((sec - 3.2f) / 1.8f, 0, 1);
        if (sec >= 5.4f && _breechOpen) { _breechOpen = false; Sound("SFX\\Door\\BigDoorClose.ogg", BreechAt, 10, 0.8f); }
        if (sec >= 7.5f)
        {
            _climbT = -1;
            Player.SetNoclip(false);
            Player.KillAs(ScpcbD.Player.DeathKind.Vanish, null, ClimbReport);
        }
    }
    int _climbBeat = -1;

    const string ClimbReport = @"INCIDENT REPORT 044-07
Subject D-9341 was seen on the bay camera climbing into the open breech of SCP-044. The breech door closed behind the subject. No response to calls; nothing could be seen inside the bore.
The subject is considered lost, as with all previous personnel losses inside the barrel.";

    public override string Describe() => $"load {_loadedKg:0}kg soak {_soak / 70:0}s yield {Yield:0} gas {_gas:0} fans {_fansOn} cover {_covered} door {(_doorBlown ? "blown" : "sealed")}{(_collapsed ? " COLLAPSED" : "")}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "load": _breechOpen = true; CraneLoad(_loadables[2].node); _breechOpen = false; _covered = false; break;
            case "fire": _breechOpen = true; CraneLoad(_loadables[2].node); _breechOpen = false; _covered = false; Player.Teleport(W(Booth + new Vector3(0, 0, 0.5f))); Fire(); break;
            case "through": _doorBlown = true; Through(); break;
            case "gas": _fansOn = false; _gas = 80; break;
            case "climb": _breechOpen = true; Player.Teleport(W(new Vector3(0.3f, 1.43f, BreechAt.Z - 0.2f))); StartClimb(); break;
            case "booth": Player.Teleport(W(Booth + new Vector3(0, 0, 0.5f))); break;
            case "open": _covered = false; _breechOpen = true; break;
        }
    }

    const string DocText = @"Item #: SCP-044

Object Class: Safe (reclassified)

Special Containment Procedures: SCP-044 continually emits a stream of hydrogen ions, unbound oxygen and trace free radicals from its muzzle. Its docking station is to be well ventilated to prevent gas and moisture building up. Muzzle covers are to be fitted at all times to keep birds and small animals out of the barrel.

Description: SCP-044 is a 251,000 kg railway howitzer built by Krupp under the supervision of Albert Speer. Its breech is an air-compression chamber: any object that fits may be loaded as ammunition, and the yield scales with the object's mass. Equipment and personnel have been lost inside the barrel. Some mechanisms spin or make noise without power.

Addendum: Greatest recorded yield: 'The Administrator's' 8,900 kg diesel pickup, loaded whole and fired.";

    const string FireLog = @"044 TEST-FIRE LOG (bay copy)

#12  Filing cabinet, 300 kg. Blast door dented. Not through.
#13  Same cabinet, left in the breech over lunch. Through the door AND the road crew's tea hut. Note: it gets stronger the longer it sits.
#19  Unknown. Nobody will say what. The far wall now has a hole shaped like a bear.
#20  'Engine block, see what happens.' Bay roof came down. Two weeks of digging.

REMINDERS
- FANS ON. If the fans stop, do NOT fire. The bay goes up like a gas main.
- COVER OFF before firing. A shot into the cover goes into the tunnel roof.
- Nobody climbs in the breech. I don't care what you dropped.";
}
