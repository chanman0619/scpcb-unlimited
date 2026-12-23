using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-118 "Nuclear Protists" (Oksbad). User-approved card 2026-12-22 ("Approve, no timer"). HCZ Level 4: a deep saltwater tank
/// with a half-built casing on its floor, a gantry crane, UV lamps, a control booth with a readout and the map of the Red Zones.
/// It grows only when somebody puts metal in the tank. UV light stops it for a while; the crane lifts the casing into a lead box
/// for good. Fed to completion it goes off: a small dud that wrecks the room, kills whoever is near, and irradiates that part of
/// the zone. The game goes on.
/// </summary>
public sealed class Scp118 : AnnexModule
{
    public override string Number => "118";
    public override string Title => "Nuclear Protists";
    public override string ObjectClass => "Euclid";
    public override string Zone => "HCZ";
    public override float Width => 14f;
    public override float Depth => 17f;
    public override int EntranceKey => 4;

    const float H = 5.6f, BoothZ = 4.4f, TW = 5f, TD = 4.4f, TH = 3.4f, KillR = 14, HotR = 30;
    static readonly Vector3 Tank = new(-1.6f, 0, 11.6f), LeadAt = new(4.6f, 0, 11.6f), HatchAt = Tank + new Vector3(1.55f, 1.25f, -TD / 2 - 0.12f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    float _p = 34, _want = 34, _uv, _armed = -1, _hot, _flash; int _crane; float _craneT; bool _done, _blown, _fedMsg;
    Node3D _casing = null!, _parts = null!, _hook = null!, _trolley = null!, _whole = null!, _wreck = null!, _lid = null!; MeshInstance3D _glowM = null!; OmniLight3D _glow = null!, _uvL = null!, _flashL = null!, _alarm = null!;
    Label3D _read = null!, _stat = null!; StandardMaterial3D _water = null!, _uvMat = null!, _glowMat = null!; AudioStreamPlayer3D? _geiger, _klaxon;
    readonly List<(Node3D n, float t)> _sink = new(); readonly List<OmniLight3D> _lamps = new();
    float _dose; bool _doseMsg;       // each player's own

    public override (Vector3 eye, Vector3 at) Photo => (Tank + new Vector3(0.6f, 0, -5.4f), Tank + new Vector3(0, 1.3f, 0));
    public override float? PhotoFov => 40;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("concretewall.jpg"), H);
        Partition(new Vector3(-hw, 0, BoothZ), new Vector3(hw, 0, BoothZ), H, wall, new AnnexKit.Hole(hw + 4.6f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 4.6f, 6.4f, 1.05f, 2.45f, true));
        Door(new Vector3(4.6f, 0, BoothZ), 0);
        void Lamp(Vector3 p, float e, float r) => _lamps.Add(Kit.Light(p, new Color(0.93f, 0.97f, 1f), e, r));
        Lamp(new Vector3(-3, H - 0.15f, 2.2f), 1.7f, 10); Lamp(new Vector3(3.5f, H - 0.15f, 2.2f), 1.7f, 10); Lamp(new Vector3(-4.5f, H - 0.15f, 8), 1.7f, 11); Lamp(new Vector3(4, H - 0.15f, 8), 1.7f, 11); Lamp(new Vector3(4, H - 0.15f, 14.5f), 0.8f, 9);

        // the tank: steel frame and thick glass, sea water, a grown floor, the assembly
        _whole = new Node3D { Name = "Tank118" }; Root.AddChild(_whole);
        if (AnnexModels.Make("tank118") is { } tk) { tk.Position = Tank; _whole.AddChild(tk); }
        _water = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.35f, 0.38f, 0.42f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.2f, EmissionEnabled = true, Emission = new Color(0.03f, 0.12f, 0.13f) };
        _whole.AddChild(new MeshInstance3D { Name = "Water118", Mesh = new BoxMesh { Size = new Vector3(TW - 0.16f, TH - 0.55f, TD - 0.16f) }, MaterialOverride = _water, Position = Tank + new Vector3(0, 0.2f + (TH - 0.55f) / 2, 0) });
        Kit.Collider(Tank + new Vector3(0, TH / 2, 0), new Vector3(TW, TH, TD));
        _casing = new Node3D { Name = "Casing118", Position = Tank + new Vector3(0, 0.42f, 0) }; Root.AddChild(_casing);
        if (AnnexModels.Make("casing118") is { } cs) { _casing.AddChild(cs); _parts = (Node3D)cs.FindChild("Parts", true, false)!; _glowM = (MeshInstance3D)cs.FindChild("Core", true, false)!; }
        _glowMat = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.9f, 1f), EmissionEnabled = true, Emission = new Color(0.25f, 0.8f, 1f), EmissionEnergyMultiplier = 1 }; _glowM.MaterialOverride = _glowMat;
        _glow = new OmniLight3D { LightColor = new Color(0.35f, 0.85f, 1f), OmniRange = 5.5f, Position = new Vector3(0, 0.6f, 0) }; _casing.AddChild(_glow);
        _uvMat = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.2f, 0.35f), EmissionEnabled = true, Emission = new Color(0.5f, 0.25f, 1f), EmissionEnergyMultiplier = 0 };
        foreach (int s in new[] { -1, 1 }) AnnexMesh.Cyl(_whole, Tank + new Vector3(0, TH + 0.32f, s * 0.9f), 0.045f, TW - 0.7f, _uvMat, new Vector3(0, 0, 90), 14);
        _uvL = new OmniLight3D { Position = Tank + new Vector3(0, TH - 0.3f, 0), LightColor = new Color(0.5f, 0.28f, 1f), OmniRange = 7, LightEnergy = 0 }; Root.AddChild(_uvL);
        // the feed hatch
        Model("hatch118", HatchAt, 0);
        ClickBox(HatchAt, new Vector3(0.3f, 0.3f, 0.2f), 2f, Feed, () => !_blown);
        WallMount(Kit.Plate("SAMPLE HATCH\nNO METALS", HatchAt + new Vector3(0, 0.5f, 0.055f), 180, 0.44f, AnnexPlates.Style.Danger), "118 hatch");

        // the gantry: rails along both sides, a bridge, a trolley and its hook
        var beam = AnnexMesh.Solid(new Color(0.75f, 0.58f, 0.1f), 0.85f, 0.2f);
        foreach (int s in new[] { -1, 1 }) { AnnexMesh.Box(Root, new Vector3(0, H - 0.55f, Tank.Z + s * 0.55f), new Vector3(Width - 0.3f, 0.28f, 0.16f), beam); }
        foreach (float x in new[] { -hw + 0.35f, hw - 0.35f }) AnnexMesh.Box(Root, new Vector3(x, H - 0.8f, Tank.Z), new Vector3(0.24f, 0.22f, 1.6f), AnnexModels12.Dark);
        _trolley = Model("trolley118", new Vector3(LeadAt.X - 2, H - 0.55f, Tank.Z), 0); _hook = (Node3D)_trolley.FindChild("Hook", true, false)!;
        Model("leadbox118", LeadAt, 0, true); _lid = Model("leadlid118", LeadAt + new Vector3(0, 1.16f, 1.25f), 0); _lid.RotationDegrees = new Vector3(78, 0, 0);
        WallMount(Kit.Plate("LEAD 80 MM\nCASINGS ONLY", new Vector3(LeadAt.X, 1.9f, Depth - 0.004f), 180, 0.8f, AnnexPlates.Style.Caution), "118 lead");
        _wreck = Model("wreck118", Tank, 0); _wreck.Visible = false;

        // the control booth
        Model("console", new Vector3(-2.6f, 0, BoothZ - 0.75f), 0, true); Model("console", new Vector3(-0.2f, 0, BoothZ - 0.75f), 0, true);
        Kit.Box(new Vector3(-3.6f, 2.72f, BoothZ - WallT / 2 - 0.05f), new Vector3(1.5f, 0.42f, 0.1f), AnnexModels12.Dark, 1f, false);
        _read = Kit.Readout(new Vector3(-3.6f, 2.80f, BoothZ - WallT / 2 - 0.104f), 180, 1.3f, 0.2f, new Color(1f, 0.55f, 0.2f), 64);
        _stat = Kit.Readout(new Vector3(-3.6f, 2.56f, BoothZ - WallT / 2 - 0.104f), 180, 1.3f, 0.1f, new Color(0.7f, 0.9f, 1f), 40);
        _scrUv = ConsoleScreen(new Vector3(-2.6f, 0, BoothZ - 0.75f), 0, "UV ARRAY", () => _blown ? "NO SIGNAL" : $"LAMPS   {(_uv > 0 ? $"ON {_uv:00} S" : "OFF")}\nSWARM   {(_uv > 0 ? "ASLEEP" : "ACTIVE")}\nDEVICE  {(_done ? "REMOVED" : $"{_p:00}% BUILT")}");
        _scrCr = ConsoleScreen(new Vector3(-0.2f, 0, BoothZ - 0.75f), 0, "GANTRY CRANE", () => _blown ? "NO SIGNAL" : $"HOOK    {(_crane == 0 ? "PARKED" : _crane == 9 ? "CABLE CUT" : "MOVING")}\nCASING  {(_done ? "IN LEAD BOX" : "IN TANK")}\nUV      {(_uv > 0 ? "LIT" : "DARK")}");
        ClickBox(new Vector3(-2.6f, 1.0f, BoothZ - 0.75f), new Vector3(0.6f, 0.3f, 0.4f), 2f, Uv, () => !_blown);
        ClickBox(new Vector3(-0.2f, 1.0f, BoothZ - 0.75f), new Vector3(0.6f, 0.3f, 0.4f), 2f, Crane, () => !_blown);
        WallMount(Kit.Plate("UV ARRAY", new Vector3(-2.6f, 0.93f, BoothZ - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Steel), "118 uv"); WallMount(Kit.Plate("GANTRY CRANE", new Vector3(-0.2f, 0.93f, BoothZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Steel), "118 crane");
        Model("seamap118", new Vector3(-hw + 0.02f, 1.75f, 2.4f), -90);
        Model("desk", new Vector3(3.2f, 0, 0.95f), 180, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(3.2f, 0, 1.8f), 0, 1f, true);
        Doc("Document SCP-118", DocText, new Vector3(2.9f, 0.79f, 1.05f)); Doc("Protocol TOXIC HARVEST", Harvest, new Vector3(3.45f, 0.79f, 1.08f));
        Model("locker", new Vector3(hw - 0.35f, 0, 2.9f), 90, true); Item("Hazmat Suit", "hazmatsuit", new Vector3(4.2f, 0.79f, 0.95f));
        Model("cabinet041", new Vector3(-hw + 0.3f, 0, 0.8f), -90, true);

        _geiger = Loop(AnnexMesh.AssetPath("geiger118.wav"), Tank + Vector3.Up, 14, -80); _klaxon = Loop(AnnexMesh.AssetPath("klaxon118.wav"), new Vector3(0, H - 0.5f, 6), 60, -80);
        _alarm = new OmniLight3D { Position = new Vector3(0, H - 0.6f, 8), LightColor = new Color(1, 0.12f, 0.06f), OmniRange = 13, LightEnergy = 0 }; Root.AddChild(_alarm);
        _flashL = new OmniLight3D { Position = Tank + Vector3.Up * 1.5f, LightColor = new Color(1, 0.96f, 0.85f), OmniRange = 40, LightEnergy = 0 }; Root.AddChild(_flashL);
        AnnexEffects.Debuffs.Add(() => _dose > 5 ? ("radiation", "Radiation", _dose > 60, Mathf.Clamp(_dose / 100, 0, 1)) : null);
        AnnexEffects.CuredAll += () => _dose = 0;
        Show();
    }

    // ---------------------------------------------------------------- feeding it

    /// <summary>How much an item gives them (0: no metal in it worth having).</summary>
    static float Metal(ItemNode i) => i.Data.TempName switch
    {
        Guns.P90 => 16, Guns.Mag => 7, "extinguisher" => 14, "scp148" or "scp148ingot" => 14, "firstaid" => 5, "radio" or "18vradio" or "nav" or "fineradio" or "nvgoggles" or "supernv" => 8, "bat" or "18vbat" or "flat119" => 7,
        "finevest" or "vest" => 6, "coin" or "25ct" or "key" or "key087" or "key068" or "key115" => 4, "revolver093" => 10, "scp034" or "knife" or "scalpel" => 5, "wallet" or "clipboard" => 2, "batt103" => 15, "fuel115" or "premium115" => 9, "plate117" => 9, _ => 0,
    };

    void Feed()
    {
        var it = Inv.SelectedItem;
        if (it == null) { Say(_done ? "Only water now, and whatever still lives in it." : "Through the glass the water is hazy, and the haze is moving.", 4); return; }
        Inv.SelectedItem = null;
        if (it.Data.Template.Name.StartsWith("SCP-")) { Say("The hatch grinds halfway and pushes it back out. It doesn't want that.", 4); return; }
        float m = Metal(it); string name = it.Data.Template.Name;
        if (m <= 0) { Say("There isn't enough metal in it to matter. It would only float.", 4); return; }
        var show = ScpcbD.World.ItemNode.Create(new ScpcbD.Sim.Items.ItemInstance { Template = it.Data.Template, Name = name }); var mod = show.Model; show.RemoveChild(mod); show.QueueFree();
        var h = new Node3D { Position = HatchAt + new Vector3(0, 0.7f, 0.75f) }; Root.AddChild(h); h.AddChild(mod); _sink.Add((h, 0));
        Inv.RemoveItem(it);
        Sound(AnnexMesh.AssetPath("splash120.wav"), HatchAt, 8, 0.7f);
        Say($"The {name} sinks. Before it reaches the bottom its edges have gone soft.", 5);
        if (!_done) _want = Mathf.Min(100, _want + m);
        NpcHuman.Noise(W(HatchAt), 6);
        if (Log) GD.Print($"[118] fed {name}: +{m} -> {_want:0}");
    }


    Screen _scrUv = null!, _scrCr = null!;
    void Uv()
    {
        Sound("SFX\\General\\LightSwitch.ogg", new Vector3(-2.6f, 1, BoothZ - 0.7f), 5, 0.8f);
        if (_uv > 0) { Say("The array is already lit.", 2); return; }
        _uv = 90; _scrUv.Did("LAMPS LIT: 90 S"); Say("Violet light fills the tank. The haze sinks and lies still.", 4);
        if (_armed >= 0) { _armed = -1; _want = _p = 96; Say("Violet light fills the tank. The clicking slows. It stops.", 5); }
        if (Log) GD.Print("[118] uv on");
    }

    void Crane()
    {
        Sound("SFX\\Interact\\Button.ogg", new Vector3(-0.2f, 1, BoothZ - 0.7f), 5, 0.7f);
        if (_done) { Say("The casing is in the lead box. There's nothing left to lift.", 3); return; }
        if (_crane != 0) return;
        if (_uv <= 0) { _crane = 9; _craneT = 0; _scrCr.Did("CABLE EATEN: LIGHT THE UV FIRST", true); Say("The hook goes down. Halfway to the casing, the cable comes back up without it: eaten through. They have to be put to sleep first.", 7); _want = Mathf.Min(100, _want + 4); return; }
        _crane = 1; _craneT = 0; _scrCr.Did("LIFT STARTED"); Say("The gantry rolls out over the tank.", 3);
        if (Log) GD.Print("[118] crane starts");
    }

    void CraneTick(float dt)
    {
        if (_crane == 0) return;
        _craneT += dt;
        float x = _trolley.Position.X, hook = -_hook.Position.Y;
        if (_crane == 9) { if (_craneT > 2) { _crane = 0; } return; }
        void X(float to) { x = Mathf.MoveToward(x, to, dt * 1.3f); }
        void Y(float to) { hook = Mathf.MoveToward(hook, to, dt * 1.1f); }
        const float Up = 0.7f; float down = H - 0.55f - 0.42f - 0.95f, lead = H - 0.55f - 0.25f - 0.95f;
        switch (_crane)
        {
            case 1: X(Tank.X); if (x == Tank.X) _crane = 2; break;
            case 2: Y(down); if (hook == down) { _crane = 3; Sound(AnnexMesh.AssetPath("clunk087.wav"), Tank + Vector3.Up, 9, 0.8f); } break;
            case 3: Y(Up); if (hook == Up) _crane = 4; break;
            case 4: X(LeadAt.X); if (x == LeadAt.X) _crane = 5; break;
            case 5: Y(lead); if (hook == lead) { _crane = 6; _craneT = 0; Sound(AnnexMesh.AssetPath("clunk087.wav"), LeadAt + Vector3.Up, 9, 1f); } break;
            case 6: _lid.RotationDegrees = _lid.RotationDegrees with { X = Mathf.MoveToward(_lid.RotationDegrees.X, 0, dt * 40) }; Y(Up); if (_lid.RotationDegrees.X == 0) Contain(); break;
        }
        _trolley.Position = _trolley.Position with { X = x }; _hook.Position = _hook.Position with { Y = -hook };
        if (_trolley.FindChild("Cable", true, false) is Node3D c) { c.Scale = new Vector3(1, hook, 1); }
        if (_crane is 3 or 4 or 5) _casing.Position = new Vector3(x, H - 0.55f - hook - 0.95f, Tank.Z);
    }

    void Contain()
    {
        _crane = 0; _done = true; _want = _p = 0; Place();
        SayNear(W(LeadAt), "The lid settles. On the wall the readout falls to zero.", 6, 14);
        if (Log) GD.Print("[118] casing in the lead box");
    }
    void Place()
    {
        if (!_done) return;
        _casing.Position = LeadAt + new Vector3(0, 0.25f, 0); _casing.Visible = false; _lid.RotationDegrees = Vector3.Zero;
    }

    // ---------------------------------------------------------------- finished

    void Detonate()
    {
        _armed = -1; _blown = true; _hot = 60 * 6; _flash = 1;
        var at = W(Tank + Vector3.Up);
        Sound(AnnexMesh.AssetPath("dud118.wav"), Tank + Vector3.Up, 90, 1f); NpcHuman.Noise(at, 90);
        foreach (var h in NpcHuman.All.ToList())
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && ScpAttack.NumberOf(h) == null && Near(at, h.GlobalPosition)) h.Die();
        foreach (var m in AnnexVoid.Monsters(A)) if (m.GlobalPosition.DistanceTo(at) < KillR) AnnexVoid.Stun(m, 12);
        foreach (var p in Players.All)
            if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0)
                using (Players.FocusOn(p))
                {
                    p.CameraShake = Mathf.Max(p.CameraShake, Mathf.Clamp(14 - p.GlobalPosition.DistanceTo(at) / 5, 0, 12));
                    if (Near(at, p.GlobalPosition)) p.KillAs(DeathKind.Default, at, "A small nuclear device, assembled by SCP-118 from items identified as Subject D-9341's belongings, detonated at less than one thousandth of its expected yield. The Heavy Containment Zone is still there. Subject D-9341 is not.");
                }
        Ruin();
        if (Log) GD.Print("[118] detonated");
    }
    bool Near(Vector3 at, Vector3 p) => InsideLocal(L(p), 0.5f) || p.DistanceTo(at) < KillR && AnnexWorld.Clear(A, at, p);
    void Ruin()
    {
        _whole.Visible = false; _wreck.Visible = true; _casing.Visible = false;
        foreach (var l in _lamps) l.LightEnergy = 0.05f;
        _read.Text = "----"; _stat.Text = "";
    }

    void Show()
    {
        if (_blown) return;
        _read.Text = _done ? "CONTAINED" : $"{_p:00}% ASSEMBLED"; _stat.Text = _armed >= 0 ? "TRIGGER CIRCUIT CLOSING" : _uv > 0 ? $"UV {_uv:00} S   DORMANT" : _done ? "RED ZONE: NONE" : _p < _want - 0.3f ? "INGESTING METAL" : "NO MATERIAL   IDLE";
        for (int i = 0; i < _parts.GetChildCount(); i++) if (_parts.GetChild(i) is Node3D n) { bool v = _p >= 34 + i * (62f / _parts.GetChildCount()); if (n.Visible != v) n.Visible = v; }
        float g = _done ? 0 : Mathf.Pow(_p / 100, 2);
        _glowMat.EmissionEnergyMultiplier = 0.4f + 4 * g; _glow.LightEnergy = _done ? 0 : 0.35f + 2.4f * g;
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        for (int i = _sink.Count - 1; i >= 0; i--)
        {
            var (n, t) = _sink[i]; t += dt; _sink[i] = (n, t);
            n.Position += new Vector3(-0.12f, -0.3f, 0.14f) * dt; n.Scale = Vector3.One * Mathf.Max(0.02f, 1 - Mathf.Max(0, t - 1.5f) / 3.5f); n.RotateX(dt * 0.7f);
            if (t > 5) { n.QueueFree(); _sink.RemoveAt(i); }
        }
        if (_flash > 0) { _flash = Mathf.Max(0, _flash - dt * 0.7f); _flashL.LightEnergy = _flash * 30; }
        if (_blown) { _hot = Mathf.Max(0, _hot - dt); if (_geiger != null) _geiger.VolumeDb = _hot > 0 ? 2 : -80; if (_klaxon != null) _klaxon.VolumeDb = -80; _alarm.LightEnergy = 1.1f + 0.35f * Mathf.Sin(Time.GetTicksMsec() / 600f); return; }
        _uv = Mathf.Max(0, _uv - dt);
        if (_crane is > 0 and < 7 && _uv < 5) _uv = 5;      // the lamps hold while the crane is out
        _uvMat.EmissionEnergyMultiplier = Mathf.MoveToward(_uvMat.EmissionEnergyMultiplier, _uv > 0 ? 4 : 0, dt * 6); _uvL.LightEnergy = _uvMat.EmissionEnergyMultiplier * 0.5f;
        CraneTick(dt);
        if (!_done && _uv <= 0 && _p < _want) _p = Mathf.Min(_want, _p + dt * 1.4f);
        if (!_done && _p >= 100 && _armed < 0 && _uv <= 0)
        {
            _armed = 0; SayNear(W(Tank), "The last plate closes. Inside the casing, something starts to click.", 6, 16);
            foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(W(Tank)) < 18) h.Fear = 100;
            if (Log) GD.Print("[118] armed");
        }
        if (_armed >= 0) { _armed += dt; _alarm.LightEnergy = 1.5f + 1.5f * Mathf.Sin(_armed * 7); if (_armed > 20) { Detonate(); return; } } else _alarm.LightEnergy = 0;
        if (_klaxon != null) _klaxon.VolumeDb = _armed >= 0 ? 0 : -80;
        if (_geiger != null) _geiger.VolumeDb = _done ? -80 : -14 + _p * 0.14f;
        if (Engine.GetPhysicsFrames() % 6 == 0) Show();
    }

    public override void PlayerTick(float ft)
    {
        if (Player.KillTimer < 0) return;
        float dt = ft / 70f;
        float d = Player.GlobalPosition.DistanceTo(W(Tank));
        if (_blown && _hot > 0 && d < HotR && Player.WearingHazmat <= 0)
        {
            _dose = Mathf.Min(120, _dose + dt * (inRoom() ? 6 : 2.2f) * Mathf.Clamp(1.2f - d / HotR, 0.2f, 1));
            if (!_doseMsg && _dose > 8) { _doseMsg = true; Say("There's a taste of metal in your mouth.", 4); }
        }
        else _dose = Mathf.Max(0, _dose - dt * 0.5f);
        if (_dose > 60) { Player.Injuries += dt * 0.02f; Player.Stamina = Mathf.Max(0, Player.Stamina - dt * 3); if (Player.Injuries > 4) Player.KillAs(DeathKind.Default, null, "Subject D-9341 died of acute radiation sickness in the area contaminated by SCP-118."); }
        bool inRoom() => InsideLocal(L(Player.GlobalPosition));
    }

    public override string[] Afflictions => new[] { "_dose", "_doseMsg" };
    public override void SaveLive(Dictionary<string, string> into) => into["Annex118.s"] = FormattableString.Invariant($"{_p};{_want};{_uv};{_armed};{_hot};{(_done || _crane is > 2 and < 7 ? 1 : 0)};{(_blown ? 1 : 0)}");
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex118.s", out var s)) return;
        var f = s.Split(';').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); if (f.Length < 7) return;
        (_p, _want, _uv, _armed, _hot, _done, _blown) = (f[0], f[1], f[2], f[3], f[4], f[5] == 1, f[6] == 1);
        if (_done) { _p = _want = 0; Place(); }
        if (_blown) Ruin();
        Show();
    }
    public override string Describe() => $"p {_p:0}/{_want:0} uv {_uv:0} armed {_armed:0.0} crane {_crane} done {_done} blown {_blown} hot {_hot:0} dose {_dose:0}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 100;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 118 {arg}: {s}");
        _tst++;
        ItemNode Give(string n, string t) { var b = ToBlitz(Player.GlobalPosition); var i = Facility.SpawnItem(n, t, b.X, b.Y, b.Z); Inv.PickItem(i); return i; }
        if (_tst == 1) Player.Teleport(W(HatchAt with { Y = 0.7f } + new Vector3(0, 0, -1.2f)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "feed": if (_tst == 2) { P(Describe()); Inv.SelectedItem = Give("P90", "p90"); Feed(); Inv.SelectedItem = Give("SCP-500-01", "scp500"); Feed(); } if (_tst == 45) P(Describe()); break;
            case "idle": if (_tst is 2 or 50) P(Describe()); break;
            case "uv": if (_tst == 2) { _want = 60; Uv(); } if (_tst == 20) P(Describe()); break;
            case "crane": if (_tst == 2) { Crane(); P($"without uv: {_crane} {Messages.Text}"); } if (_tst == 14) { Uv(); Crane(); } if (_tst is 20 or 95) P($"{Describe()} casing {_casing.Position:0.0} hook {_hook.Position.Y:0.0}"); break;
            case "blow" or "far" or "stop":
                if (_tst == 1) { _p = _want = 100; _tn = Human(NpcHuman.Kind.Clerk, new Vector3(3, 0, 8), 0, "Dr. Test"); if (arg == "far") Player.Teleport(W(new Vector3(-6, 0.7f, -1.4f)), 0); if (arg == "far" && Entrance != null) Entrance.Open = false; }
                if (_tst == 10) { P(Describe()); if (arg == "stop") Uv(); else _armed = 18.5f; }
                if (_tst == 40) P($"{Describe()} dead {Player.KillTimer < 0} npc dead {_tn!.IsDead}"); break;
            case "wreck": if (_tst == 1) { _blown = true; _hot = 100; Ruin(); Player.Teleport(W(new Vector3(2, 0.7f, 6)), 0); } break;
        }
    }

    const string DocText = @"Item #: SCP-118                                       LEVEL 4

Object Class: Euclid

Special Containment Procedures: SCP-118 lives in every ocean and can't be contained as a whole. Its known assembly areas (""Red Zones"") are closed to shipping. The sample in this chamber is kept in 60 000 litres of filtered sea water with nothing dissolved in it that it can use. NO METAL of any kind is to enter the tank.

Description: SCP-118 is a species of single-celled organism that builds nuclear weapons.

It takes in iron, copper, uranium and anything else it can use, atom by atom if it must, from the water or from solid metal. When it has enough it moves to an assembly area on the bottom and adds what it carries to a casing. The finished device is a gun-type fission weapon, usually between 20 and 35 kilotons. When it is complete, they close the circuit.

Nobody has ever found a reason.

The casing in this tank came with the sample. It is a third built. It has not grown since the water was changed, and it will not, if it is given nothing.";

    const string Harvest = @"PROTOCOL TOXIC HARVEST (chamber version)

If the readout moves:

1. UV ARRAY on, from the booth. They go dormant for about ninety seconds. This also interrupts a trigger that has started to close.
2. While the lamps are lit, GANTRY CRANE. It lowers, takes the casing, and sets it in the lead box. If you send the hook down without the lamps, they will eat the cable.
3. Once the lid is down, it's over. Without an assembly they have nothing to add to.

If you hear clicking you have twenty seconds.

A device made from what is in this building would be a dud: not enough uranium. Physics estimates it would destroy the chamber and make the corridor outside unhealthy for a few minutes. Physics has been asked to stop calling this 'the good news'.";
}
