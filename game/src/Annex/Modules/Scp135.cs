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
/// SCP-135 "Universal Carcinogen" (Pig_catapult). User-approved card 2026-12-22. HCZ Level 3; it stays in its chamber. A 7 m plexiglass
/// box round a ball of growth over a runoff trench, five vats, a service corridor with the remote robot and the hoses. Within 2.25 m of
/// it living things grow wrongly: blurred sight, slowness, less health to lose, cured only by SCP-500 or SCP-006. The growth creeps
/// outward; the robot hoses it back from the safety of the console. Hard limit from the card: only the ball of plants, ever.
/// </summary>
public sealed class Scp135 : AnnexModule
{
    public override string Number => "135";
    public override string Title => "Universal Carcinogen";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 13.6f;
    public override float Depth => 13.4f;
    public override int EntranceKey => 3;   // no clearance given for the wing: Euclid default, Level 3

    const float H = 3.6f, Z0 = 4.6f, Z1 = 11.9f, X1 = 3.6f, Reach = 2.25f, Bay = 1.0f, Panel = 1.75f;   // Panel: half the steel round the door, wide enough for its buttons, sign and screen
    static readonly Vector3 C0 = new(0, 0, 8.25f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _ball = null!, _robot = null!, _arm = null!; CpuParticles3D _spray = null!, _spores = null!; Screen _scr = null!; DoorNode _air = null!;
    float _mass = 0.35f, _t, _run = -1, _fluid = 5; float _dose, _tick; bool _said;
    static readonly Vector3 Park = new(0, 0.0f, Z0 + 0.95f), Work = new(0, 0, C0.Z - 1.95f);

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.1f, 0.0f, Z0 + 0.9f), C0 + new Vector3(0, 0.75f, 0));
    public override float? PhotoFov => 42;
    float Radius => 0.55f * Size; float Size => 0.8f + 0.75f * _mass;

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("concretewall.jpg"); var steel = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.45f), 0.7f); var dark = AnnexModels12.Dark;
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("concrete.jpg"), H);
        foreach (var (x, z) in new[] { (-3.4f, 2.2f), (3.4f, 2.2f), (-5.2f, 8.2f), (5.2f, 8.2f) }) Kit.Light(new Vector3(x, H - 0.15f, z), new Color(0.92f, 0.97f, 1f), 1.8f, 9f);
        foreach (int s in new[] { -1, 1 }) Kit.Light(new Vector3(s * 1.9f, H - 0.2f, C0.Z), new Color(0.9f, 1f, 0.88f), 1.9f, 7f);
        // the plexiglass box: frame, panes, an airlock door in front
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.9f, 0.85f, 0.1f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        void Pane(Vector3 at, Vector3 size) { var b = new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = glass }, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; Root.AddChild(b); Kit.Volume(at, size with { X = Mathf.Max(size.X, 0.12f), Z = Mathf.Max(size.Z, 0.12f) }); }
        float zm = (Z0 + Z1) / 2, dz = Z1 - Z0;
        foreach (int s in new[] { -1, 1 })
        {
            for (int i = 0; i < 4; i++) Pane(new Vector3(s * X1, H / 2, Z0 + dz * (i + 0.5f) / 4), new Vector3(0.05f, H - 0.24f, dz / 4 - 0.1f));
            for (int i = 0; i <= 4; i++) Kit.Box(new Vector3(s * X1, H / 2, Z0 + dz * i / 4), new Vector3(0.1f, H - 0.004f, 0.1f), steel, 1f, false);
            foreach (float y in new[] { 0.06f, H - 0.064f }) Kit.Box(new Vector3(s * X1, y, zm), new Vector3(0.11f, 0.12f, dz - 0.1f), steel, 1f, false);
            // each side of the way in
            float px = s * (Panel + X1) / 2, pw = X1 - Panel;
            Pane(new Vector3(px, H / 2, Z0), new Vector3(pw - 0.1f, H - 0.24f, 0.05f)); foreach (float y in new[] { 0.06f, H - 0.064f }) Kit.Box(new Vector3(px, y, Z0), new Vector3(pw - 0.1f, 0.12f, 0.11f), steel, 1f, false);
        }
        for (int i = 0; i < 4; i++) Pane(new Vector3(-X1 + X1 * 2 * (i + 0.5f) / 4, H / 2, Z1), new Vector3(X1 / 2 - 0.1f, H - 0.24f, 0.05f)); for (int i = 1; i < 4; i++) Kit.Box(new Vector3(-X1 + X1 * i / 2, H / 2, Z1), new Vector3(0.1f, H - 0.004f, 0.1f), steel, 1f, false);
        foreach (float y in new[] { 0.06f, H - 0.064f }) Kit.Box(new Vector3(0, y, Z1), new Vector3(X1 * 2 - 0.1f, 0.12f, 0.11f), steel, 1f, false);
        Partition(new Vector3(-Panel, 0, Z0), new Vector3(Panel, 0, Z0), H, AnnexKit.Mat("metalpanels.jpg"), new AnnexKit.Hole(Panel - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        _air = Door(new Vector3(0, 0, Z0), 0, 3);
        WallMount(Kit.Plate("NOBODY PAST THIS DOOR.\nSEND THE ROBOT.", new Vector3(-1.2f, 2.2f, Z0 - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Danger), "135 door sign");

        // the middle: a drained plinth, the trench round it, the line 2.25 m out
        AnnexMesh.Cyl(Root, C0 + new Vector3(0, 0.05f, 0), 0.62f, 0.1f, AnnexKit.Mat("concretefloor.jpg"), null, 40);
        AnnexMesh.Torus(Root, C0 + new Vector3(0, 0.004f, 0), 0.72f, 0.05f, dark); AnnexMesh.Torus(Root, C0 + new Vector3(0, 0.002f, 0), Reach, 0.012f, AnnexMesh.Solid(new Color(0.75f, 0.6f, 0.12f), 0.9f));
        Kit.Collider(C0 + new Vector3(0, 0.6f, 0), new Vector3(1.0f, 1.2f, 1.0f));
        _ball = Model("growth135", C0 + new Vector3(0, 0.1f, 0), 0);
        _spores = AnnexFx.Steam(_ball, new Vector3(0, 0.7f, 0), new Vector3(0.5f, 0.4f, 0.5f), 9, 0.05f); _spores.Color = new Color(0.55f, 0.6f, 0.4f, 0.45f);
        // five vats along the walls outside the glass, a drain line to each
        for (int i = 0; i < 5; i++)
        {
            var at = i < 2 ? new Vector3(-hw + 0.85f, 0, 6.6f + i * 2.9f) : i < 4 ? new Vector3(hw - 0.85f, 0, 6.6f + (i - 2) * 2.9f) : new Vector3(hw - 0.95f, 0, 2.9f);
            Model("vat135", at, i < 2 ? -90 : 90, true); WallMount(Kit.Plate($"VAT {i + 1}", new Vector3(i < 2 ? -hw + 0.004f : hw - 0.004f, 1.95f, at.Z), i < 2 ? 90 : -90, 0.36f, AnnexPlates.Style.White), "135 vat" + i);
        }
        _robot = Model("robot135", Park, 180); _arm = _robot.FindChild("Arm", true, false) as Node3D ?? _robot; var noz = _robot.FindChild("Nozzle", true, false) as Node3D ?? _arm;
        _spray = AnnexFx.Steam(noz, Vector3.Zero, Vector3.One * 0.02f, 90, 0.5f); _spray.Direction = Vector3.Forward; _spray.Spread = 9; _spray.InitialVelocityMin = 4; _spray.InitialVelocityMax = 5.5f; _spray.Lifetime = 0.55f; _spray.Preprocess = 0; _spray.ScaleAmountMin = 0.2f; _spray.ScaleAmountMax = 0.5f; _spray.Gravity = new Vector3(0, -2.5f, 0); _spray.Color = new Color(0.75f, 0.92f, 1f); _spray.Emitting = false;

        // the extraction, the drains along the walls to the vats, a hose reel, suits for whoever has to go near
        Model("duct135", new Vector3(0, H, C0.Z), 0); foreach (int s in new[] { -1, 1 }) { AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.09f), 0.16f, 8.3f), 0.045f, 6.2f, steel, new Vector3(90, 0, 0), 20); for (int i = 0; i < 5; i++) Kit.Box(new Vector3(s * (hw - 0.07f), 0.08f, 5.5f + i * 1.4f), new Vector3(0.12f, 0.16f, 0.04f), dark, 1f, false); foreach (float z in new[] { 6.6f, 9.5f }) AnnexMesh.Tube(Root, new[] { new Vector3(s * (hw - 0.09f), 0.16f, z), new Vector3(s * (hw - 0.2f), 0.3f, z), new Vector3(s * (hw - 0.42f), 0.4f, z) }, _ => 0.032f, steel, 14, 12); }
        WallMount(Model("reel135", new Vector3(-hw + 0.004f, 1.35f, 3.4f), -90), "135 reel"); WallMount(Model("suits135", new Vector3(hw - 0.004f, 1.75f, 1.2f), 90), "135 suits");

        // the service side
        var con = new Vector3(-2.7f, 0, Z0 - 0.95f); Model("console", con, 0, true);
        _scr = ConsoleScreen(con, 0, "GROWTH CONTROL", () => $"MASS    {_mass * 100:00} %\nROBOT   {(_run < 0 ? "PARKED" : _run < 3 || _run > 11 ? "DRIVING" : "SPRAYING")}\nU82-B   {_fluid:0} OF 5\nFIELD   {Reach + Radius:0.0} M");
        ClickBox(con + new Vector3(0, 1.0f, 0), new Vector3(0.6f, 0.3f, 0.4f), 2f, Hose);
        for (int i = 0; i < 3; i++) Model("drum135", new Vector3(-hw + 0.5f + (i % 2) * 0.72f, 0, 0.75f + i * 0.62f), i * 50, true);
        ClickBox(new Vector3(-hw + 0.85f, 0.55f, 1.35f), new Vector3(0.75f, 0.6f, 0.95f), 2f, Refill);
        WallMount(Kit.Plate("SOLUTION U82-B\nCORROSIVE TO TISSUE", new Vector3(-hw + 0.004f, 1.65f, 1.35f), 90, 0.7f, AnnexPlates.Style.Caution), "135 drums");
        Model("desk", new Vector3(3.0f, 0, 0.8f), 180, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(3.0f, 0, 1.65f), 0, 1f, true);
        Doc("Document SCP-135", DocText, new Vector3(2.7f, 0.79f, 0.75f)); Doc("Document 135-a", Rules, new Vector3(3.35f, 0.79f, 0.85f));
        CamFeed(new Vector3(X1 - 0.35f, H + CamFlush, Z1 - 0.35f), 45, 28, 0, new Vector3(1.24f, 1.44f, Z0 - 0.302f), 180);

        AnnexEffects.Debuffs.Add(() => _dose < 4 ? null : ("lump", "Runaway growth", _dose > 55, Mathf.Clamp(_dose / 100, 0, 1)));
        AnnexEffects.CuredAll += () => _dose = 0;
        Show();
    }

    void Show() { _ball.Scale = Vector3.One * Size; }

    void Hose()
    {
        if (_run >= 0) { _scr.Did("ALREADY RUNNING", true); return; }
        if (_fluid < 1) { _scr.Did("TANK EMPTY: REFILL FROM DRUMS", true); Say("The tank is empty. There are drums of the stuff by the wall.", 4); return; }
        if (InBox(PlayerLocal) || NpcHuman.All.Any(h => GodotObject.IsInstanceValid(h) && !h.IsDead && InBox(L(h.GlobalPosition)))) { _scr.Did("PERSON IN CHAMBER", true); return; }
        _run = 0; _fluid -= 1; _air.Open = false; _scr.Did("ROBOT STARTED"); Sound("SFX\\Interact\\Button.ogg", new Vector3(-2.7f, 1, Z0 - 0.95f), 6);
        Say("Behind the glass the robot wakes, and turns its nozzle toward the thing in the middle.", 4);
        if (Log) GD.Print("[135] robot started");
    }
    void Refill() { if (_fluid >= 5) { Say("Drums of Solution U82-B. The robot's tank is full.", 3); return; } _fluid = 5; _scr.Did("TANK FILLED: 5 OF 5"); Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(-Width / 2 + 0.85f, 0.8f, 1.35f), 6); Say("You swing the feed valve over to a fresh drum. Something gurgles away through the pipe in the floor.", 4); }

    static bool InBox(Vector3 l) => Mathf.Abs(l.X) < X1 && l.Z > Z0 + 0.15f && l.Z < Z1;
    protected override bool GuardKeepsOff(Vector3 local) => InBox(local);

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt;
        if (Annex.PhotoMode) return;
        if (_run < 0) _mass = Mathf.Min(1, _mass + dt / 480f);         // eight minutes from hosed to full
        else
        {
            float was = _run; _run += dt; float go = _run < 3 ? _run / 3 : _run < 11 ? 1 : Mathf.Max(0, 1 - (_run - 11) / 3);
            _robot.Position = Park.Lerp(Work, Mathf.SmoothStep(0, 1, go)); bool on = _run is > 3 and < 11;
            _arm.Rotation = new Vector3(on ? Mathf.Sin(_run * 1.7f) * 0.18f : 0, on ? Mathf.Sin(_run * 1.1f) * 0.35f : 0, 0);
            if (on != _spray.Emitting) { _spray.Emitting = on; if (on) Sound(AnnexMesh.AssetPath("hose135.wav"), Work + Vector3.Up, 16); }
            if (on) _mass = Mathf.Max(0, _mass - dt / 8f);
            if (was < 0.1f && _run >= 0.1f || was < 11 && _run >= 11) Sound(AnnexMesh.AssetPath("robot135.wav"), Park + Vector3.Up * 0.4f, 12);
            if (_run > 14) { _run = -1; _robot.Position = Park; _scr.Did($"DONE: MASS {_mass * 100:0} %"); if (Log) GD.Print($"[135] hosed to {_mass:0.00}"); }
        }
        Show(); _ball.Rotation = new Vector3(Mathf.Sin(_t * 0.6f) * 0.012f, 0, Mathf.Sin(_t * 0.47f) * 0.012f);
        // people who aren't the player fare no better
        if ((_tick += dt) < 1) return; _tick = 0;
        foreach (var h in NpcHuman.All.ToList())
            if (GodotObject.IsInstanceValid(h) && !h.IsDead && ScpAttack.NumberOf(h) == null && Near(L(h.GlobalPosition)) is > 0 and var k) { h.Hurt(4 * k); h.Sick = true; h.Fear = Mathf.Max(h.Fear, 60); }
    }

    /// <summary>0 outside the field, 1 at the thing's surface.</summary>
    float Near(Vector3 l) { if (Mathf.Abs(l.Y) > 4) return 0; float d = new Vector2(l.X - C0.X, l.Z - C0.Z).Length() - Radius; return d >= Reach ? 0 : Mathf.Clamp(1 - d / Reach, 0.08f, 1); }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Player.KillTimer < 0) return;
        float k = Near(PlayerLocal);
        if (k > 0)
        {
            if (!_said) { _said = true; Say("Your skin prickles, and goes on prickling. Something under it is moving that ought not to.", 6); if (Log) GD.Print("[135] in the field"); }
            _dose = Mathf.Min(100, _dose + dt * Mathf.Lerp(3, 11, k));
            if (_dose >= 100) { if (Log) GD.Print("[135] killed the player"); Player.DeathMsg = "\"Subject D-9341 was found inside the inner line of SCP-135's chamber, or it is assumed so. What was recovered shared his jumpsuit. Incineration is recommended for the whole of it.\""; Player.Kill(Player.DeathMsg); return; }
        }
        else { _said = false; if (_dose > 4) _dose = Mathf.Min(95, _dose + dt * 0.03f); else _dose = Mathf.Max(0, _dose - dt * 0.2f); }
        if (_dose < 4) return;
        float f = _dose / 100;
        ScpcbD.Player.Drinks.BlurTimer = Mathf.Max(ScpcbD.Player.Drinks.BlurTimer, f * 260 * (0.6f + 0.4f * Mathf.Sin(_t * 0.5f)));
        AnnexEffects.SpeedThisTick(1 - 0.45f * f); Player.Injuries = Mathf.Max(Player.Injuries, 2.6f * f);   // that much of your health is gone until it's cured
    }

    public override string[] Afflictions => new[] { "_dose" };
    public override string[] PerPlayer => new[] { "_dose", "_said" };
    public override void SaveLive(Dictionary<string, string> into) => into["Annex135.s"] = FormattableString.Invariant($"{_mass:0.000};{_fluid:0};{_run:0.0}");
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex135.s", out var s) || s.Split(';') is not { Length: 3 } f) return;
        float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture); _mass = N(0); _fluid = N(1); _run = N(2); Show();
    }
    public override string Describe() => $"mass {_mass:0.00} run {_run:0.0} fluid {_fluid} dose {_dose:0} injuries {Player.Injuries:0.0}";

    int _tst;
    public override int StepTest => 22;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 135 {arg}: {s}");
        _tst++;
        switch (arg)
        {
            case "hose": if (_tst == 1) { _mass = 0.9f; Player.Teleport(W(new Vector3(-2.7f, 0.7f, Z0 - 2.1f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 2) P(A.PressAt(W(new Vector3(-2.7f, 1.0f, Z0 - 0.95f)))); if (_tst is 4 or 8 or 20) P(Describe()); break;
            case "field": if (_tst == 1) { _mass = 0; Player.Teleport(W(new Vector3(0, 0.7f, C0.Z - 2.2f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 6) { P(Describe()); Player.Teleport(W(new Vector3(0, 0.7f, 1.5f)), 0); } if (_tst == 9) { P("out: " + Describe()); AnnexEffects.CureAll(Player); } if (_tst == 10) P("cured: " + Describe()); break;
            case "glass": if (_tst == 1) { _mass = 1; Player.Teleport(W(new Vector3(X1 + 0.45f, 0.7f, C0.Z)), 0); } if (_tst == 6) P("against the glass at full mass: " + Describe()); break;
            case "die": if (_tst == 1) Player.Teleport(W(new Vector3(0, 0.7f, C0.Z - 1.1f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst is 8 or 20) P(Describe() + $" kill {Player.KillTimer:0}"); break;
        }
    }

    const string DocText = @"Item #: SCP-135

Object Class: Euclid

Special Containment Procedures: SCP-135 is kept in a clear, partitioned plexiglass chamber no less than 7 metres to a side. The central section is ringed by a runoff trench, which drains to a tank. The tank's contents are incinerated every week.

Five vats stand by, one for each section.

No staff may enter the chamber. All work inside is done by remotely driven robots. SCP-135 is hosed down weekly with Solution U82-B, more often if growth comes near the inner line. In an emergency flamethrowers may be used.

SCP-135 must never be brought near SCP-329 or SCP-427.

Description: SCP-135 causes uncontrolled growth in the cells of every living thing within 2.25 metres of it: animals, plants, moulds and bacteria alike. The effect grows stronger closer in. Within 0.1 metres cells stop dying at all.

From the outside SCP-135 is a rough ball of vegetation, moss and fungus, which has grown over itself in layers. It adds to its own mass for as long as it is left alone.

Leaving the field stops new growth. It does not undo what has begun.

Requests to destroy SCP-135 have been refused by O5.";

    const string Rules = @"DOCUMENT 135-a: FOR ROBOT OPERATORS

1. You are safe on this side of the glass. The field does not reach it, not even at full mass. The door is another matter.

2. One run of the robot uses one fifth of a tank. When the tank is empty, change the drum.

3. Hose before the mass reaches 100 per cent. It takes about eight minutes to grow back.

4. The robot is washed, not touched. Then it is washed again.

5. If you did go in: tell somebody. It won't get better by itself. We have had good results with SCP-500 and none with anything else.";
}
