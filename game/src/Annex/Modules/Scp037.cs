using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-037 "Dwarf Star" (Dr. Klein, rewritten by SimpleCadence). An HCZ deep-vacuum chamber behind
/// thick glass, the star held between magnetic coils; the control room has the coil controls, the
/// temperature/EM readout, the argon shield panel and a covered "PITUAQ PROTOCOL" switch.
/// The breach's power fluctuations weaken the coils and the star wavers. Below a threshold the argon
/// shield raises itself and a countdown starts. Restart the coils (the breaker, then calibration at the
/// console) to settle it. If the shield expires the chamber and the corridors around it become a heat
/// death zone, and an EM burst knocks out electronics (radio static, dead S-NAV, door readers dead),
/// spreading over time. With the coils working you can steer the star in its chamber. The Pituaq
/// switch: site-wide alarm and an evacuation countdown, the exits thrown open - a last-resort way out.
/// </summary>
public sealed partial class Scp037 : AnnexModule
{
    public override string Number => "037";
    public override string Title => "Dwarf Star";
    public override string ObjectClass => "Keter";
    public override string Zone => "HCZ";
    public override float Width => 12f;
    public override float Depth => 14f;
    public override int EntranceKey => 4; // Keter: Level 4

    const float H = 4.4f;
    const float Wall = 5.2f;                 // control room z 0..5.2, chamber beyond (behind 0.5 m glass)
    const float ShieldTicks = 70 * 180;      // the argon shield holds for 3 minutes
    const float PituaqTicks = 70 * 300;      // evacuation: 5 minutes
    static readonly Vector3 StarHome = new(0, 2.2f, 9.8f);

    static readonly bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0 || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--guardlog") >= 0;
    float _coil = 72, _fluct, _stable;       // coil strength (%), the current dip, ticks of grace after calibration
    bool _started, _breaker = true, _shieldUp, _burst;
    float _shieldT, _burstT, _calibT;
    bool _aligned;                           // calibrated once: locked for good while the breaker is on
    float _steer;                            // star x offset, steered with the coils
    Node3D _star = null!, _shield = null!;
    OmniLight3D _starLight = null!;
    StandardMaterial3D _starMat = null!, _breakerLamp = null!;
    Label3D _readout = null!, _calib = null!;
    Node3D _button = null!;
    Label3D _clock = null!;
    int _pituaq;                             // 0 covered, 1 cover up, 2 thrown
    float _pituaqT;
    Node3D _cover = null!;
    AudioStreamPlayer? _alarm;
    static Scp037? _live;

    public override float? PhotoFov => 60;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-1.5f, 0, 2.2f), StarHome);

    public override void Build()
    {
        _live = this;
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        var metal = AnnexKit.Mat("metal3.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, metal, H);
        // the chamber wall: one thick glass panel the width of the control room
        Partition(new Vector3(-hw, 0, Wall), new Vector3(hw, 0, Wall), H, wall, new AnnexKit.Hole(hw - 4.5f, 9f, 0.9f, 3.4f, true));
        Kit.Light(new Vector3(0, H - 0.15f, 2.4f), new Color(1f, 0.97f, 0.92f), 0.9f, 8);
        Kit.Plate("SCP-037\nDEEP VACUUM CHAMBER", new Vector3(-4.6f, 3.7f, Wall - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Steel);
        Kit.Plate("DO NOT LOOK DIRECTLY\nAT THE CHAMBER WITH\nTHE SHIELD DOWN", new Vector3(-1.8f, 1.75f, WallT + 0.004f), 0, 0.65f, AnnexPlates.Style.Caution);

        // the chamber: dark, the coils above and below the star
        var coil = AnnexMesh.Solid(new Color(0.55f, 0.35f, 0.15f), 0.4f, 0.8f);
        foreach (float y in new[] { 0.5f, 3.9f })
        {
            AnnexMesh.Torus(Root, new Vector3(0, y, StarHome.Z), 1.3f, 0.22f, coil);
            AnnexMesh.Cyl(Root, new Vector3(0, y > 2 ? (y + H) / 2 + 0.1f : y / 2, StarHome.Z), 0.25f, y > 2 ? H - y : y, AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.5f, 0.6f), null, 12);
        }
        _starMat = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.95f, 0.85f), EmissionEnabled = true, Emission = new Color(1f, 0.85f, 0.6f), EmissionEnergyMultiplier = 6f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        _star = new Node3D { Position = StarHome };
        Root.AddChild(_star);
        AnnexMesh.Ball(_star, Vector3.Zero, 0.16f, _starMat);
        var halo = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.8f, 0.5f, 0.4f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add };
        AnnexMesh.Ball(_star, Vector3.Zero, 0.34f, halo);
        AnnexMesh.Ball(_star, Vector3.Zero, 0.6f, new StandardMaterial3D { AlbedoColor = new Color(1f, 0.7f, 0.4f, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add });
        _starLight = new OmniLight3D { LightColor = new Color(1f, 0.85f, 0.65f), LightEnergy = 3f, OmniRange = 11, ShadowEnabled = true };
        _star.AddChild(_starLight);

        // the argon shield: steel shutters that drop over the glass
        _shield = new Node3D { Position = new Vector3(0, 2.5f, Wall + WallT / 2 + 0.08f), Visible = false };
        Root.AddChild(_shield);
        // a roller shutter of steel over the whole window (user 2026-12-12): close-set bars with narrow slits between them,
        // just wide enough to see the star through. It rolls down from above the window when the shield engages. The
        // uprights and the cross bars sit at different depths so no faces share a plane.
        var steel = new AnnexPanel.Face(AnnexPanel.Cb("metalpanels.jpg", new Color(0.55f, 0.6f, 0.62f)), 1f);
        const float GW = 9.0f, GH = 2.6f, Pitch = 0.3f, Slit = 0.11f;
        int nx = (int)Mathf.Round(GW / Pitch), ny = (int)Mathf.Round(GH / 0.26f);
        for (int i = 0; i <= nx; i++)
            AnnexPanel.Box(_shield, new Vector3(-GW / 2 + i * GW / nx, 0, 0), new Vector3(i == 0 || i == nx ? 0.2f : GW / nx - Slit, GH + 0.1f, 0.07f), steel);
        for (int j = 0; j <= ny; j++)
            AnnexPanel.Box(_shield, new Vector3(0, -GH / 2 + j * GH / ny, 0.05f), new Vector3(GW + 0.1f, j == 0 || j == ny ? 0.2f : GH / ny - Slit, 0.05f), steel);

        // the control desk: coil console, readouts, calibration, steering
        Model("console", new Vector3(-0.9f, 0, Wall - 0.75f), 0, true);
        _readout = Kit.Readout(new Vector3(2.6f, 1.9f, Wall - WallT / 2 - 0.02f), 180, 1.6f, 0.5f, new Color(1f, 0.75f, 0.3f), 36);
        _scr = ConsoleScreen(new Vector3(-0.9f, 0, Wall - 0.75f), 0, "COIL CONTROL", () => _burst ? "######\nOVERLOAD" : !_breaker ? "NO POWER\nCOIL BREAKER OFF" : $"FIELD   {Mathf.Max(0, _coil - _fluct):0}%\nPHASE   {(_aligned ? "LOCKED" : "DRIFTING")}\nSTEER   {_steer:+0.0;-0.0;0.0} M");
        _calib = Kit.Readout(new Vector3(-0.9f, 1.45f, Wall - 0.4f), 180, 0.9f, 0.18f, new Color(0.5f, 1f, 0.5f), 28);
        Kit.Plate("COIL CALIBRATION", new Vector3(-0.9f, 2.05f, Wall - WallT / 2 - 0.004f), 180, 0.5f, AnnexPlates.Style.Steel);
        ClickBox(new Vector3(-0.9f, 1.12f, Wall - 0.5f), new Vector3(0.4f, 0.1f, 0.2f), 1.4f, Calibrate);
        // steering: two buttons set into the console's sloped panel (user 2026-12-12: they ran off its end and the
        // label read upside down). The panel tilts 18 degrees up toward the window; its surface over console-local z
        // is y = 1.012 + 0.309 (z + 0.05), console origin at z = Wall - 0.75.
        float PanelY(float worldZ) => 1.012f + 0.309f * (worldZ - (Wall - 0.75f) + 0.05f);
        var slopeN = new Vector3(0, 0.951f, -0.309f);
        foreach (int s in new[] { -1, 1 })
        {
            float bz = Wall - 0.76f;
            var at = new Vector3(-1.45f + s * 0.15f, PanelY(bz), bz) + slopeN * 0.016f;
            AnnexMesh.Cyl(Root, at, 0.035f, 0.03f, AnnexMesh.Solid(new Color(0.15f, 0.35f, 0.8f), 0.4f), new Vector3(-18, 0, 0), 16);
            Click(at, 1.4f, () => Steer(s));
        }
        float lz = Wall - 0.97f;
        Kit.Sign("< STEER >", new Vector3(-1.45f, PanelY(lz), lz) + slopeN * 0.004f, 0, 0.0012f, new Color(0.9f, 0.9f, 0.9f), 40).RotationDegrees = new Vector3(-72, 180, 0);
        // the breaker on the left wall
        _breakerBox = Model("breakerbox", new Vector3(-hw + 0.125f, 1.5f, 2.2f), -90);   // panel toward the room, back on the wall
        _breakerLamp = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 1f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        Kit.Sphere(new Vector3(-hw + 0.04f, 1.85f, 2.2f), 0.025f, _breakerLamp);
        Kit.Plate("COIL BREAKER", new Vector3(-hw + 0.006f, 2.1f, 2.2f), 90, 0.4f, AnnexPlates.Style.Steel);
        Click(new Vector3(-hw + 0.06f, 1.5f, 2.2f), 1.4f, Breaker);
        // the Pituaq switch under its hinged red cover, on the right wall
        var plate = AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.5f);
        Kit.Box(new Vector3(hw - 0.03f, 1.4f, 2.6f), new Vector3(0.04f, 0.4f, 0.3f), plate, 1f, false);
        // the button itself (user 2026-12-12: "there is no button"): a yellow-and-black collar, a big red mushroom head
        Kit.Box(new Vector3(hw - 0.052f, 1.42f, 2.6f), new Vector3(0.006f, 0.2f, 0.2f), AnnexMesh.Solid(new Color(0.85f, 0.7f, 0.08f), 0.5f), 1f, false);
        AnnexMesh.Cyl(Root, new Vector3(hw - 0.07f, 1.42f, 2.6f), 0.055f, 0.03f, AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.09f), 0.4f, 0.5f), new Vector3(0, 0, 90), 20);
        _button = new Node3D { Position = new Vector3(hw - 0.085f, 1.42f, 2.6f) };
        Root.AddChild(_button);
        AnnexMesh.Cyl(_button, Vector3.Zero, 0.02f, 0.04f, AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f), 0.4f, 0.7f), new Vector3(0, 0, 90), 12);
        AnnexMesh.Ball(_button, new Vector3(-0.012f, 0, 0), 0.045f, AnnexMesh.Solid(new Color(0.8f, 0.05f, 0.04f), 0.35f), new Vector3(0.35f, 1, 1));
        // a hood round it, open at the top where the cover hinges
        var hood = AnnexMesh.Solid(new Color(0.16f, 0.16f, 0.18f), 0.5f, 0.4f);
        foreach (float zs in new[] { -0.118f, 0.118f })
            AnnexMesh.Box(Root, new Vector3(hw - 0.08f, 1.45f, 2.6f + zs), new Vector3(0.105f, 0.3f, 0.012f), hood);
        AnnexMesh.Box(Root, new Vector3(hw - 0.08f, 1.296f, 2.6f), new Vector3(0.105f, 0.012f, 0.248f), hood);
        // the countdown clock: a black housing with a red digital face, beside the button; dark until it's thrown
        _clock = Kit.Readout(new Vector3(hw - 0.052f, 1.45f, 2.12f), -90, 0.32f, 0.13f, new Color(1f, 0.12f, 0.08f), 125);
        _clock.Text = "--:--";
        _cover = new Node3D { Position = new Vector3(hw - 0.135f, 1.6f, 2.6f) };
        Root.AddChild(_cover);
        AnnexMesh.Box(_cover, new Vector3(0, -0.15f, 0), new Vector3(0.05f, 0.3f, 0.22f), AnnexMesh.Solid(new Color(0.75f, 0.08f, 0.06f, 0.85f), 0.3f));
        Kit.Plate("PITUAQ PROTOCOL\nO5 AUTHORISATION ONLY", new Vector3(hw - 0.006f, 1.95f, 2.6f), -90, 0.5f, AnnexPlates.Style.Danger);
        Click(new Vector3(hw - 0.08f, 1.45f, 2.6f), 1.3f, Pituaq);
        Doc("Document SCP-037", DocText, new Vector3(-0.3f, 0.95f, Wall - 0.85f));   // on the console (at 0.3 it was past its end and fell to the floor)
        Doc("Coil Restart Procedure", Procedure, new Vector3(-hw + 0.5f, 0.02f, 1.2f));
        Loop("SFX\\Ambient\\Zone2\\Ambient5.ogg", new Vector3(0, 2, 9), 12f, -12);

        Electronics.Jams.Add(d => _live != null && _live._burst && _live.InBurst(d.GlobalPosition));
        UpdateReadout();
    }

    // ---------------------------------------------------------------- controls

    Node3D _breakerBox = null!;
    void Breaker()
    {
        _breaker = !_breaker;
        Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(-Width / 2 + 0.1f, 1.5f, 2.2f), 6);
        AnnexEquip.SetBreaker(_breakerBox, _breaker);
        _breakerLamp.AlbedoColor = _breaker ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.15f, 0.1f);
        Say(_breaker ? "You throw the coil breaker back on. Power hums back into the console." : "You throw the breaker off. The console goes dark.", 4);
    }

    /// <summary>The calibration needle swings; click with it in the green band to put the coils back in phase.</summary>
    float Needle => Mathf.Sin(Time.GetTicksMsec() / 700f) * Mathf.Sin(Time.GetTicksMsec() / 1900f);

    Screen _scr = null!;
    void Calibrate()
    {
        if (_burst) { Say("The console is dead. Every screen shows the same white glare.", 4); return; }
        if (!_breaker) { Say("The console is dark. The coil breaker is off.", 4); return; }
        if (_calibT > 0) return;
        if (_aligned) { Say("The needle sits dead centre in the green. The coils are locked in phase; there's nothing left to tune.", 4); return; }
        _calibT = 70;
        Sound("SFX\\Interact\\Button.ogg", new Vector3(-0.9f, 1.12f, Wall - 0.5f), 4);
        if (Mathf.Abs(Needle) < 0.18f)
        {
            // one good alignment is enough (user 2026-12-12): the coils lock in phase and stay there
            _coil = 100; _aligned = true; _fluct = 0; _scr.Did("PHASE LOCKED");
            Say("The needle locks in the green. The coils thrum in phase and the star steadies. The lock light comes on and stays on.", 5);
        }
        else
        {
            _coil = Mathf.Max(0, _coil - 6); _scr.Did("OFF PHASE: -6%", true);
            Say("The needle's off the band. The coils lurch out of phase and the star flares.", 4);
        }
        UpdateReadout();
    }

    void Steer(int dir)
    {
        if (_coil < 60 || _burst || !_breaker) { if (!_burst && _breaker) _scr.Did("STEERING REFUSED: FIELD UNDER 60%", true); Say("The coils won't answer the steering. Not enough field.", 3); return; }
        _steer = Mathf.Clamp(_steer + dir * 0.8f, -3.5f, 3.5f); _scr.Did(dir < 0 ? "STEERED LEFT" : "STEERED RIGHT");
        Sound("SFX\\Interact\\Button.ogg", new Vector3(-1.95f, 1.13f, Wall - 0.55f), 4);
    }

    void Pituaq()
    {
        if (_pituaq == 0) { _pituaq = 1; _cover.RotationDegrees = new Vector3(0, 0, -100); Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(Width / 2 - 0.1f, 1.5f, 2.6f), 5); Say("You lift the red cover. Underneath: one big red button, and a line of text: THIS CANNOT BE UNDONE.", 6); return; }
        if (_pituaq == 2) { Say("The button is down and it stays down. The red clock keeps counting.", 3); return; }
        _pituaq = 2;
        _pituaqT = PituaqTicks;
        _button.Position += new Vector3(0.025f, 0, 0);   // pressed in, and it stays in
        _cover.RotationDegrees = new Vector3(0, 0, -100);
        Sound("SFX\\Interact\\LeverFlip.ogg", new Vector3(Width / 2 - 0.1f, 1.5f, 2.6f), 8);
        using (Players.FocusOn(Players.Local)) _alarm = Sfx.Play2D(A, "SFX\\Alarm\\Alarm2_1.ogg");   // (everyone's alarm)
        Say("PITUAQ PROTOCOL INITIATED. \"All personnel: evacuate the site immediately. All exits are open. This is not a drill.\"", 9);
        ScpcbD.Game.Events.EventSystem.Current?.UnlockExits();
        GD.Print("[037] Pituaq Protocol initiated");
    }

    /// <summary>For SCP-039's monkeys: something here they could fix.</summary>
    public bool NeedsFix => !_burst && (_coil < 60 || !_breaker);
    /// <summary>A monkey with a battery at the coil breaker: breaker on, coils back up a good way.</summary>
    public void MonkeyFix()
    {
        _breaker = true;
        _breakerLamp.AlbedoColor = new Color(0.2f, 1f, 0.3f);
        _coil = Mathf.Min(100, _coil + 35);
        _stable = 70 * 60;
    }

    // ---------------------------------------------------------------- the star

    bool InBurst(Vector3 world) => world.DistanceTo(W(StarHome)) < 10 + _burstT / 70f * 0.5f;   // spreads ~0.5 m a second

    public override void Tick(float ft)
    {
        // the coils only start to fail once someone opens the chamber (user 2026-12-12): its door open, with a player
        // at it or inside; until then it sits cool and steady however long you stand in the corridor. Not for an NPC (user
        // 2027-01-01: killed by it in light containment, where nobody hears the alarm or can do anything about it), and with
        // no player left in its zone it holds as it is
        if (!_started && Entrance != null && Entrance.Open && SomeoneAtDoor())
        { _started = true; GD.Print("[037] the chamber is opened: power fluctuations begin"); }
        if (_calibT > 0) _calibT -= ft;
        if ((_zoneT -= ft) <= 0) { _zoneT = 70; _watched = PlayerInZone(); }
        if (_started && !_burst && _watched)
        {
            // power fluctuations wear the coils down, faster with the breaker off
            if (_aligned && _breaker) { _coil = 100; _fluct = 0; }   // locked in phase: nothing wears them down
            else if (_stable > 0) _stable -= ft;
            else _coil = Mathf.Max(0, _coil - ft * (_breaker ? 0.006f : 0.03f));
            if (!(_aligned && _breaker) && Rand(0, 600) == 0) _fluct = Rnd(5, 15);
            _fluct = Mathf.Max(0, _fluct - ft * 0.05f);
        }
        CallGuards(ft);
        float eff = Mathf.Max(0, _coil - _fluct);
        Crackle(ft, eff);
        ShutterTick(ft);
        // the star: steady with the coils up, wavering and flaring as they weaken
        float wob = (100 - eff) / 100f;
        float t = Time.GetTicksMsec() / 1000f;
        var want = StarHome + new Vector3(_steer, 0, 0) + new Vector3(Mathf.Sin(t * 7.3f), Mathf.Sin(t * 5.1f), Mathf.Sin(t * 6.7f)) * 0.25f * wob * wob;
        _star.Position = _star.Position.Lerp(want, 0.05f);
        _starLight.LightEnergy = (_burst ? 10 : 5) * (1 + wob * 0.6f * Mathf.Abs(Mathf.Sin(t * 13)));
        _starMat.EmissionEnergyMultiplier = 6 + wob * 6;
        // the argon shield: up below 30 %, down again once the coils are back above 60 %
        if (!_shieldUp && eff < 30 && !_burst)
        {
            _shieldUp = true; _shieldT = ShieldTicks; _shieldGoal = 1;
            Sound("SFX\\Door\\BigDoorClose1.ogg", new Vector3(0, 2.5f, Wall), 12);
            Alarm(true);
            if (DistTo(new Vector3(0, 0, Wall)) < 20) Say("ARGON SHIELD ENGAGED. A slotted steel shutter rolls down over the glass. A countdown starts on the readout.", 6);
        }
        else if (_shieldUp && eff >= 60 && !_burst)
        {
            _shieldUp = false; _shieldGoal = 0;
            Sound("SFX\\Door\\BigDoorOpen1.ogg", new Vector3(0, 2.5f, Wall), 12);
            Alarm(false);
            if (DistTo(new Vector3(0, 0, Wall)) < 20) Say("Coil field nominal. The shutter rolls back up and the alarm cuts out.", 5);
        }
        if (_shieldUp && !_burst && _watched && (_shieldT -= ft) <= 0) Burst();
        if (_burst) BurstTick(ft);
        if (_nova) NovaTick(ft);
        if (_pituaq == 2) PituaqTick(ft);
        if ((int)(Time.GetTicksMsec() / 250) % 2 == 0) UpdateReadout();
    }

    // the star crackles as it heats (user 2026-12-12): sharp pops from the chamber, more and louder as the
    // temperature climbs; silent while the coils hold it cool
    float _crackT;
    static AudioStreamWav? _crackSnd;
    void Crackle(float ft, float eff)
    {
        if (!_started || _nova || eff >= 85) return;
        float heat = Mathf.Clamp((85 - eff) / 85f, 0, 1);
        if ((_crackT -= ft * (0.4f + heat * 3f)) > 0) return;
        _crackT = 70 * Rnd(0.6f, 2.2f);
        _crackSnd ??= CrackleSound();
        var p = new AudioStreamPlayer3D { Stream = _crackSnd, MaxDistance = 14, UnitSize = 3, VolumeDb = -10 + heat * 10, PitchScale = Rnd(0.75f, 1.3f) };
        _star.AddChild(p);
        p.Play();
        p.Finished += p.QueueFree;
    }

    /// <summary>~0.7 s of crackling: clusters of short, bright pops over a faint hiss, like hot rock splitting.</summary>
    static AudioStreamWav CrackleSound()
    {
        const int rate = 22050; int n = (int)(rate * 0.7f);
        var data = new byte[n * 2];
        var rng = new System.Random(3037);
        float env = 0, lp = 0, hp = 0, prev = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            if (rng.NextDouble() < 0.0025 * (1 - t / 0.7f)) env = 0.5f + (float)rng.NextDouble() * 0.5f;   // a pop
            env *= 0.993f;
            float w = (float)rng.NextDouble() * 2 - 1;
            lp += (w - lp) * 0.6f;
            hp = lp - prev; prev = lp;                    // bright, thin
            float v = hp * env * 2.2f + w * 0.015f * (1 - t / 0.7f);
            short sv = (short)(Mathf.Clamp(v, -1, 1) * 30000);
            data[i * 2] = (byte)(sv & 0xff); data[i * 2 + 1] = (byte)((sv >> 8) & 0xff);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Stereo = false, Data = data };
    }

    float _shieldDrop, _shieldGoal;   // 0 rolled up above the window .. 1 down over it
    void ShutterTick(float ft)
    {
        if (_shieldDrop == _shieldGoal && !(_shieldGoal == 0 && _shield.Visible)) return;
        // down fast (~1.2 s, easing into the sill), up slower (~2 s)
        _shieldDrop = Mathf.MoveToward(_shieldDrop, _shieldGoal, ft / (70 * (_shieldGoal > _shieldDrop ? 1.2f : 2f)));
        float e = _shieldGoal > 0 ? 1 - (1 - _shieldDrop) * (1 - _shieldDrop) : _shieldDrop;
        _shield.Position = _shield.Position with { Y = 2.5f + (1 - e) * 2.75f };
        _shield.Visible = _shieldDrop > 0.001f;
    }

    AudioStreamPlayer3D? _shieldAlarm;
    /// <summary>The containment alarm (user 2026-12-12): sounds through the room for as long as the shield is down over the
    /// glass, and stops once the coils are realigned and it lifts (or the star goes and the roar takes over).</summary>
    void Alarm(bool on)
    {
        if (on && _shieldAlarm == null) _shieldAlarm = Loop("SFX\\Alarm\\Alarm.ogg", new Vector3(0, 2.6f, Wall - 2.5f), 30, -2);
        else if (!on && _shieldAlarm != null) { _shieldAlarm.QueueFree(); _shieldAlarm = null; }
    }

    bool SomeoneAtDoor()
    {
        var at = Entrance!.GlobalPosition;
        foreach (var p in Players.All)
            if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && (p.GlobalPosition.DistanceTo(at) < 2.5f || InsideLocal(L(p.GlobalPosition), 0))) return true;
        return false;
    }

    bool _watched; float _zoneT;
    /// <summary>Is a living player in the zone this chamber is in?</summary>
    bool PlayerInZone()
    {
        if (Facility.RoomAt(W(new Vector3(0, 1, 2))) is not { } here) return true;
        foreach (var p in Players.All) if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && Facility.RoomAt(p.GlobalPosition)?.Zone == here.Zone) return true;
        return false;
    }

    void Burst()
    {
        _burst = true;
        Alarm(false);
        _shieldGoal = _shieldDrop = 0;
        _shield.Visible = false;
        _burstT = 0;
        GD.Print("[037] shield expired: heat death and EM burst");
        Player.LightBlink = 3;
        Say("The shield fails. White light pours through the glass - then the heat.", 6);
        StartNova();
    }

    // ---------------------------------------------------------------- the nova (user 2026-12-12)
    // The shield failing is the end of everything: the screen goes white, a roar like a star tearing open,
    // and the game over screen carries the Foundation orbital station's last readout.

    const string NovaReport =
        "TELEMETRY READOUT - FOUNDATION ORBITAL STATION OS-12 \"LANTERN\"\n\n" +
        "A stellar-class energy release was recorded at the coordinates of the Site. Spectral analysis matches SCP-037. " +
        "SCP-037 has gone nova.\n\n" +
        "The surface of Earth received a lethal dose of radiation within minutes of the event. The atmosphere is ionised; " +
        "no response has been received from any Foundation site. Earth is considered lost.\n\n" +
        "Station personnel are to remain in orbit and await further instructions.";

    bool _nova, _novaKilled;
    float _novaT;
    ColorRect? _white;

    void StartNova()
    {
        if (_nova) return;
        _nova = true; _novaT = 0;
        var layer = new CanvasLayer { Layer = 120 };
        A.AddChild(layer);
        _white = new ColorRect { Color = new Color(1, 1, 1, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _white.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_white);
        var roar = new AudioStreamPlayer { Stream = NovaRoar(), VolumeDb = 4, Bus = "Master" };
        layer.AddChild(roar);
        roar.Play();
        Sfx.Play2D(layer, "SFX\\Ending\\GateB\\Nuke1.ogg", 1f);
        GD.Print("[037] nova");
    }

    void NovaTick(float ft)
    {
        _novaT += ft;
        float t = _novaT / 70f;
        Player.CameraShake = Mathf.Max(Player.CameraShake, t < 3.5f ? 3 + t * 2 : 0);
        if (t > 1.2f && t - ft / 70f <= 1.2f) Sfx.Play2D(_white!.GetParent(), "SFX\\Ending\\GateB\\Nuke2.ogg", 1f);
        // white in over ~1.5 s, held, then down to black (user 2026-12-12: white to black, not back to the view); once
        // black it drops beneath the HUD's layer so the report on the game over screen reads over it
        float a = t < 1.5f ? t / 1.5f : 1;
        float k = t < 4.5f ? 1 : Mathf.Max(0, 1 - (t - 4.5f) / 2.5f);
        if (_white != null)
        {
            _white.Color = new Color(k, k, k, a);
            if (k <= 0 && _white.GetParent() is CanvasLayer cl && cl.Layer != 0)
            {
                cl.Layer = 0;
                // straight to the report: the death screen normally waits ~6 s, and that left the plain view showing
                // after the white (user 2026-12-12: "did not kill me")
                if (Player.KillTimer < 0) Player.KillTimer = Mathf.Min(Player.KillTimer, -359);
            }
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--annexlog") && (int)t != (int)(t - ft / 70f)) GD.Print($"[037] nova t={t:0} kill {Player.KillTimer:0} msg {(Player.DeathMsg.Length > 20 ? Player.DeathMsg[..20] : Player.DeathMsg)}");
        // everyone (co-op: the others see the white on their own screens, and go with it)
        foreach (var who in Players.All)
        {
            if (!GodotObject.IsInstanceValid(who)) continue;
            using var __f = Players.FocusOn(who);
            if (!who.IsLocal) { A.Ui.Tint(new Color(k, k, k, a)); if (t < 3.5f) who.CameraShake = Mathf.Max(who.CameraShake, 3 + t * 2); }
            if (!_novaKilled && t > 3.2f)
            {
                if (who.KillTimer < 0) who.DeathMsg = NovaReport;   // already down: the report is still what's read
                else who.KillAs(DeathKind.Vanish, null, NovaReport);
            }
            // belt and braces: nothing survives a nova - if the death didn't take, try again
            if (t > 5f && who.KillTimer >= 0) who.KillAs(DeathKind.Vanish, null, NovaReport);
        }
        if (t > 3.2f) _novaKilled = true;
    }

    /// <summary>The roar of the star tearing open: deep rumble swelling to a crackling, rising roar, ~6 s.</summary>
    static AudioStreamWav NovaRoar()
    {
        const int rate = 22050; float dur = 6.5f;
        int n = (int)(rate * dur);
        var data = new byte[n * 2];
        var rng = new System.Random(37);
        float brown = 0, lp = 0, ph1 = 0, ph2 = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)rng.NextDouble() * 2 - 1;
            brown = Mathf.Clamp(brown + white * 0.04f, -1, 1) * 0.998f;
            lp += (white - lp) * Mathf.Lerp(0.02f, 0.35f, Mathf.Clamp(t / 2.5f, 0, 1));   // the hiss opens up as it swells
            ph1 += Mathf.Tau * (28 + t * 6) / rate;
            ph2 += Mathf.Tau * (55 + t * 30) / rate;
            float swell = t < 2.2f ? Mathf.Pow(t / 2.2f, 2) : t < 4f ? 1 : Mathf.Max(0, 1 - (t - 4f) / 2.5f);
            float crack = rng.NextDouble() < 0.0015 * swell ? white * 3 : 0;
            float v = (brown * 1.6f + lp * 0.9f * swell + Mathf.Sin(ph1) * 0.5f + Mathf.Sin(ph2) * 0.25f * swell + crack) * (0.25f + swell * 0.75f);
            v = Mathf.Tanh(v * 1.4f);   // driven into distortion
            short sv = (short)(v * 30000);
            data[i * 2] = (byte)(sv & 0xff); data[i * 2 + 1] = (byte)((sv >> 8) & 0xff);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Stereo = false, Data = data };
    }

    void BurstTick(float ft)
    {
        _burstT += ft;
        var pg = Player.GlobalPosition;
        // the heat: the chamber, the control room and the corridor outside the door
        bool hot = PlayerInside || DistTo(new Vector3(0, 0, -3)) < 6;
        if (hot && Player.KillTimer >= 0)
        {
            Player.Injuries += ft * 0.02f;
            Player.CameraShake = Mathf.Max(Player.CameraShake, 2);
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 120);
            if (Player.Injuries > 3.5f && !_nova) Player.KillAs(DeathKind.Burn, null, "Subject D-9341 was found in the corridor outside SCP-037's chamber. The body was carbonised; the floor beneath it had melted.");
        }
        // the EM burst spreads
        if (InBurst(pg)) Electronics.Set(1f);
    }

    void PituaqTick(float ft)
    {
        _pituaqT -= ft;
        using (Players.FocusOn(Players.Local))   // (everyone's alarm)
        if (_alarm == null || !GodotObject.IsInstanceValid(_alarm) || !_alarm.Playing) _alarm = Sfx.Play2D(A, $"SFX\\Alarm\\Alarm2_{Rand(1, 11)}.ogg");
        int s = (int)(_pituaqT / 70);
        // the red clock beside the button counts it down (user 2026-12-12: a clock instead of text), blinking in the last minute
        _clock.Text = $"{Mathf.Max(0, s) / 60:00}:{Mathf.Max(0, s) % 60:00}";
        _clock.Visible = s >= 60 || (int)(_pituaqT / 20) % 2 == 0;
        if (_pituaqT <= 0)
        {
            _pituaq = 3;
            string here = Facility.PlayerRoom?.Template.Name ?? "";
            if (here is "gatea" or "exit1") { Say("Far below you the ground heaves once, and a column of white light climbs out of the ventilation shafts.", 8); return; }
            Player.KillAs(DeathKind.Burn, null, "Pituaq Protocol: SCP-037 was released into the lower levels. Site sterilisation complete. Subject D-9341 was not among the evacuated.");
        }
    }

    void UpdateReadout()
    {
        float eff = Mathf.Max(0, _coil - _fluct);
        string shield = _burst ? "SHIELD: FAILED" : _shieldUp ? $"SHIELD: {(int)(_shieldT / 70) / 60}:{(int)(_shieldT / 70) % 60:00}" : "SHIELD: DOWN";
        _readout.Text = _burst ? "TEMP: ###### K\nEM: OVERLOAD\n" + shield : $"COILS: {eff:0}%\nTEMP: {6000 + (100 - eff) * 40:0} K   EM: {(100 - eff) / 10:0.0}\n{shield}";
        _readout.Modulate = eff < 30 || _burst ? new Color(1f, 0.3f, 0.2f) : new Color(1f, 0.75f, 0.3f);
        float n = Needle;
        int at = (int)((n + 1) * 9);
        _calib.Text = !_breaker || _burst ? "" : _aligned ? "[ PHASE LOCKED ]" : "[" + new string('-', at) + "|" + new string('-', 18 - at) + "]";
        _calib.Modulate = Mathf.Abs(n) < 0.18f ? new Color(0.4f, 1f, 0.4f) : new Color(1f, 0.6f, 0.3f);
    }

    public override string Describe() => $"coil {_coil:0} fluct {_fluct:0} breaker {_breaker} shield {(_shieldUp ? $"{_shieldT / 70:0}s" : "down")} burst {_burst} pituaq {_pituaq} started {_started} watched {_watched}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "low": _started = true; _coil = 25; break;
            case "fix": _coil = 100; _stable = 70 * 120; break;
            case "burst": _started = true; _coil = 0; _shieldUp = true; _shieldGoal = _shieldDrop = 1; _shieldT = 1; break;
            case "shield": _started = true; _coil = 25;
                Player.Teleport(W(new Vector3(-2.2f, 0, Wall - 2.6f)), RootYawDeg * Mathf.Pi / 180 + Mathf.Pi); Player.PitchDeg = -8; break;
            case "pituaq": _pituaq = 1; Pituaq(); break;
            case "expirefar":
                _started = true; _coil = 20;
                Player.Teleport(W(new Vector3(0, 0, -12)), 0);
                Root.GetTree().CreateTimer(1.0).Timeout += () => { _shieldT = Mathf.Min(_shieldT, 70 * 3); GD.Print($"[037] test: shield {_shieldUp} t {_shieldT / 70:0.0}s, player {DistTo(Vector3.Zero):0}m from the door"); };
                break;
            case "expire":
                // at the window with the coils failing; the shield comes down and its timer is cut to 3 s
                _started = true; _coil = 20;
                Player.Teleport(W(new Vector3(-2.2f, 0, Wall - 2.6f)), RootYawDeg * Mathf.Pi / 180 + Mathf.Pi);
                Root.GetTree().CreateTimer(1.0).Timeout += () => { _shieldT = Mathf.Min(_shieldT, 70 * 3); GD.Print($"[037] test: shield {_shieldUp} t {_shieldT / 70:0.0}s"); };
                break;
        }
    }

    const string DocText = @"Item #: SCP-037

Object Class: Keter

Special Containment Procedures: SCP-037 is held in a deep vacuum chamber between two superconducting magnetic coils. Coil strength is to remain above 60% at all times. Should it fall below 30%, the argon shield deploys automatically; the shield is rated for three minutes. Coil restart procedure is posted in the control room.

In the event of irrecoverable containment failure, the Pituaq Protocol is to be initiated by order of the O5 Council. Personnel are reminded that the switch in the control room is a last resort.

Description: SCP-037 is a sphere approximately 18 cm in diameter with the properties of a dwarf star: surface temperature approximately 6000 K, a strong electromagnetic field, and a mass far greater than its size permits. Its gravitational and thermal effects are contained by the coil field. Uncontained, SCP-037 would render the surrounding area uninhabitable within minutes, and disable electronics over a growing radius.

With the coils at strength, the position of SCP-037 within its chamber can be adjusted.";

    const string Procedure = @"COIL RESTART PROCEDURE

1. Check the COIL BREAKER on the west wall. The lamp must be GREEN.
2. At the console, watch the calibration needle.
3. Press CALIBRATE only while the needle is inside the green band.
   A miss will knock the coils further out of phase.
4. One clean alignment locks the coils in phase at 100%.
5. The argon shield lifts automatically above 60%.

If the shield countdown reaches zero: evacuate. Do not look at the chamber.

Under no circumstances touch the PITUAQ switch without O5 authorisation.";
}
