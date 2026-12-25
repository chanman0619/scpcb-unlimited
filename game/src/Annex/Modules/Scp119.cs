using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-119 "Timecrowave" (elrosth). User-approved card 2026-12-22. LCZ Level 3 and a door code: a test kitchen, the microwave on
/// a steel counter, a disinfectant sprayer, shelves of test items, a dusty wine. An item goes in, a power level is set, and time
/// passes for it. User: "only items that the player can use from their inventory will be aged up"; anything else is refused. People
/// aren't aged. Run hot without disinfecting it first and something grows in there; opening the door on it makes you ill.
/// </summary>
public sealed class Scp119 : AnnexModule
{
    public override string Number => "119";
    public override string Title => "Timecrowave";
    public override string ObjectClass => "Euclid";
    public override float Width => 8f;
    public override float Depth => 10f;
    public override int EntranceKey => 3;

    const float H = 2.9f, DoorZ = 3.4f, RunSecs = 9;
    const string Code = "2005";
    static readonly Vector3 OvenAt = new(0, 0.93f, 9.53f);    // all four feet on the counter (its top runs from z 9.275 to 9.98)
    const float OS = 1.2f;      // drawn a fifth bigger than life: its keys were too small to hit (user 2026-12-23)
    static readonly string[] Ages = { "60 SEC", "1 HOUR", "2.5 DAYS", "5 MONTHS", "24.6 YEARS" };
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _door = null!, _in = null!, _slime = null!;
    MeshInstance3D _lampGlow = null!; OmniLight3D _light = null!; Label3D _read = null!; AudioStreamPlayer3D? _hum;
    int _power = 1; float _run = -1, _swing, _wriggle;
    bool _open = true, _clean, _alive;
    float _slideT = -1; bool _slideIn; Node3D? _ghost, _btnPower = null, _btnStart = null; float _pressP, _pressS;
    static readonly Vector3 SlideFrom = new(0, 0.07f, -0.36f);
    string _hold = "", _holdTemp = ""; float _holdState, _holdState2; Node3D? _holdModel;
    float _sick;        // each player's own

    public override (Vector3 eye, Vector3 at) Photo => (OvenAt with { Y = 0 } + new Vector3(-0.35f, 0, -1.35f), OvenAt + new Vector3(-0.04f, 0.16f, 0));
    public override float? PhotoFov => 28;

    public static void RegisterItems()
    {
        float S = 1f / Units.BlitzToMeters;
        ItemTemplates.Register("Dusty Bottle of Wine", "wine119", "annexgen:wine119", "annexgen:icon:wine119", "", S).Snd(2);
        ItemTemplates.Register("Vintage Wine", "vintage119", "annexgen:vintage119", "annexgen:icon:vintage119", "", S).Snd(2);
        ItemTemplates.Register("Sandwich", "sandwich119", "annexgen:sandwich119", "annexgen:icon:sandwich119", "", S).Snd(0);
        ItemTemplates.Register("Spoiled Food", "rot119", "annexgen:rot119", "annexgen:icon:rot119", "", S).Snd(0);
        ItemTemplates.Register("Flat Battery", "flat119", "annexgen:flat119", "annexgen:icon:flat119", "", S).Snd(1);
        ItemTemplates.Register("Expired SCP-500", "stale119", @"GFX\items\pill.b3d", @"GFX\items\INVpill.jpg", "", 0.0001f).Snd(2).Col(120, 70, 70);
        ItemTemplates.Register("Expired Medicine", "stale119", "annexgen:medkit117", "annexgen:icon:medkit117", "", S).Snd(2);
    }

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, DoorZ), new Vector3(hw, 0, DoorZ), H, wall, new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(0, 0, DoorZ), 0, code: Code);
        Kit.Light(new Vector3(0, H - 0.15f, 1.7f), new Color(1f, 0.96f, 0.9f), 0.8f, 7);
        Kit.Light(new Vector3(-1.8f, H - 0.15f, 7f), new Color(1f, 0.97f, 0.92f), 0.8f, 7);
        Kit.Light(new Vector3(1.8f, H - 0.15f, 7f), new Color(1f, 0.97f, 0.92f), 0.8f, 7);
        // the anteroom: the desk with the file and the shift note
        Model("desk", new Vector3(2.7f, 0, 1.0f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(2.7f, 0, 1.85f), 0, 1f, true);
        Doc("Document SCP-119", DocText, new Vector3(2.4f, 0.79f, 1.1f));
        Doc("Note: SCP-119 Entry Code", CodeNote, new Vector3(2.9f, 0.79f, 1.12f));
        Model("cabinet041", new Vector3(-hw + 0.3f, 0, 1.6f), -90, true);

        // the kitchen: a run of steel counter along the back wall, the microwave in the middle of it, a sink, shelves
        foreach (float x in new[] { -2.4f, 0f, 2.4f }) Model("counter119", new Vector3(x, 0, Depth - 0.37f), 0, true);
        Model("sink103", new Vector3(-hw + 0.3f, 0, 7.6f), -90, true);
        Model("shelf109", new Vector3(hw - 0.24f, 0, 5.0f), 90, true); Model("shelf109", new Vector3(hw - 0.24f, 0, 6.02f), 90, true);
        Kit.Collider(OvenAt + new Vector3(0, 0.15f, 0.01f) * OS, new Vector3(0.52f, 0.3f, 0.34f) * OS);
        var oven = Model("microwave119", OvenAt, 0, false, OS);
        _btnPower = (Node3D)oven.FindChild("BtnPower", true, false)!; _btnStart = (Node3D)oven.FindChild("BtnStart", true, false)!;
        _door = (Node3D)oven.FindChild("Door", true, false)!; _in = (Node3D)oven.FindChild("Tray", true, false)!; _slime = (Node3D)oven.FindChild("Growth", true, false)!; _slime.Visible = false;
        _lampGlow = (MeshInstance3D)oven.FindChild("Glow", true, false)!; _lampGlow.Visible = false;
        _light = new OmniLight3D { Position = OvenAt + new Vector3(-0.05f, 0.2f, -0.25f), LightColor = new Color(1f, 0.85f, 0.55f), LightEnergy = 0.12f, OmniRange = 1.6f }; Root.AddChild(_light);
        // the time on its own display, and a word on each of its two keys
        Label3D Word(Node3D on, Vector3 at, string text, float em, Color c, Font? font)
        {
            var l = new Label3D { Text = text, Position = at, RotationDegrees = new Vector3(0, 180, 0), FontSize = 64, PixelSize = em / 64, OutlineSize = 0, Modulate = c, Shaded = false, DoubleSided = false, AlphaCut = Label3D.AlphaCutMode.Discard };
            if (font != null) l.Font = font; on.AddChild(l); return l;
        }
        _read = Word(oven, new Vector3(-0.19f, 0.256f, -0.1925f), "", 0.036f, new Color(0.4f, 1f, 0.6f), AnnexPlates.Digital);
        Word(_btnPower, new Vector3(0, 0, -0.0085f), "POWER", 0.031f, new Color(0.12f, 0.12f, 0.12f), AnnexPlates.Courier);
        Word(_btnStart, new Vector3(0, 0, -0.0085f), "START", 0.031f, new Color(0.95f, 0.97f, 0.94f), AnnexPlates.Courier);
        _hum = Loop(AnnexMesh.AssetPath("hum119.wav"), OvenAt, 12, -80);
        ClickBox(OvenAt + new Vector3(0.07f, 0.15f, -0.18f) * OS, new Vector3(0.185f, 0.15f, 0.1f) * OS, 2f, UseDoor).Takes(i =>
            { if (!_open || _hold != "" || _run >= 0 || _slideT >= 0 || !Fits(i) || i.Data.TempName.StartsWith("key") || i.Data.TempName is "paper" or "oldpaper" or "ticket" or "badge") return false; PutIn(i); return true; });
        ClickBox(OvenAt + new Vector3(-0.19f, 0.185f, -0.18f) * OS, new Vector3(0.068f, 0.038f, 0.05f) * OS, 2f, NextPower, () => _run < 0);
        ClickBox(OvenAt + new Vector3(-0.19f, 0.105f, -0.18f) * OS, new Vector3(0.068f, 0.038f, 0.05f) * OS, 2f, Start, () => _run < 0);
        Model("sprayer119", new Vector3(0.72f, 0.93f, 9.45f), 0);
        ClickBox(new Vector3(0.72f, 1.05f, 9.43f), new Vector3(0.1f, 0.15f, 0.1f), 1.7f, Disinfect);
        WallMount(Kit.Plate("DISINFECT BEFORE EVERY TEST", new Vector3(0.75f, 1.7f, Depth - 0.004f), 180, 0.6f, AnnexPlates.Style.Caution), "119 disinfect");
        WallMount(Kit.Plate("POWER: LEVEL 1-5     START: 60 SECONDS\nLEVEL 5 NEEDS L4 APPROVAL", new Vector3(-0.45f, 1.7f, Depth - 0.004f), 180, 0.9f, AnnexPlates.Style.White), "119 keys");

        Item("Dusty Bottle of Wine", "wine119", new Vector3(-1.5f, 0.93f, 9.45f));
        Item("Dusty Bottle of Wine", "wine119", new Vector3(-1.75f, 0.93f, 9.5f));
        Item("Sandwich", "sandwich119", new Vector3(1.5f, 0.93f, 9.4f));
        Item("9V Battery", "bat", new Vector3(1.85f, 0.95f, 9.4f));
        Doc("Test Log SCP-119", TestLog, new Vector3(-2.5f, 0.95f, 9.4f));
        Show();

        AnnexEffects.Debuffs.Add(() => _sick > 0 ? ("nauseous", "Unknown Infection", _sick > 70 * 40, -1) : null);
        AnnexEffects.CuredAll += () => _sick = 0;
        PlayerController.SprintBlocks.Add(() => _sick > 70 * 20);
    }

    // ---------------------------------------------------------------- the oven

    void UseDoor()
    {
        if (_run >= 0) { Say("It's running. You could open the door, but the notes on the wall make you think better of it.", 4); return; }
        if (_slideT >= 0) return;      // a hand is in it
        var held = Inv.SelectedItem;
        if (!_open) { SetOpen(true); if (_alive) Out(); return; }
        if (_hold == "" && held != null) { PutIn(held); return; }
        if (_hold != "") { TakeOut(); return; }
        SetOpen(false);
    }

    void SetOpen(bool on) { _open = on; Sound("SFX\\Interact\\Button2.ogg", OvenAt, 5, 0.5f); Show(); }

    /// <summary>User 2026-12-22: only what the player can use from the inventory.</summary>
    static bool Usable(ItemNode i) => Inventory.CanUse(i.Data.TempName) || i.Data.TempName is "bat" or "18vbat" or "wine119" or "vintage119" or "sandwich119" or "rot119" or "cupcake066" or "ration081" or "cereal093" or "fish098"
        or "apple026" or "lettuce111" or "tray070" or "fruit124" or "seeds124" or "candy124" or "egg111" or "insulin081" or "ivbag103" or "tincture030";

    static bool Fits(ItemNode it) => Usable(it) && it.Data.InvSlots <= 0 && (!it.Data.Template.Name.StartsWith("SCP-") || it.Data.TempName == "scp500");

    void PutIn(ItemNode it)
    {
        if (!Fits(it))
        { Inv.SelectedItem = null; Say("The door won't latch on it. The display reads: NO.", 4); return; }
        _hold = it.Data.Template.Name; _holdTemp = it.Data.TempName; _holdState = it.Data.State; _holdState2 = it.Data.State2;
        Inv.RemoveItem(it);
        ShowHeld();
        _in.Rotation = Vector3.Zero; _slideT = 0; _slideIn = true; if (_holdModel != null) _holdModel.Position = SlideFrom;      // seen going in; then the door shuts
        Say($"You set the {_hold} on the turntable and close the door.", 3);
    }

    void ShowHeld()
    {
        _holdModel?.QueueFree(); _holdModel = null;
        if (_hold == "" || ItemTemplates.Find(_hold, _holdTemp) is not { } t) return;
        var node = ItemNode.Create(new ItemInstance { Template = t, Name = t.Name });
        var m = node.Model; node.RemoveChild(m); node.QueueFree();
        // whatever it is, it fits: scaled to the cavity, standing on the turntable
        var (lo, size) = Bounds(m); float big = Mathf.Max(size.X, Mathf.Max(size.Y, size.Z)), k = big > 0.17f ? 0.17f / big : big < 0.06f && big > 0 ? 0.06f / big : 1f;
        var hold = new Node3D(); var mid = new Node3D { Scale = Vector3.One * k, Position = new Vector3(-(lo.X + size.X / 2), -lo.Y, -(lo.Z + size.Z / 2)) * k + Vector3.Up * 0.006f };
        m.Visible = true; _in.AddChild(hold); hold.AddChild(mid); mid.AddChild(m); _holdModel = hold; Sent(hold);
    }

    static (Vector3 lo, Vector3 size) Bounds(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D d, Transform3D t) { if (d is MeshInstance3D { Mesh: not null } mi) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; } foreach (var c in d.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform); }
        Visit(n, n.Transform);
        return any ? (box.Position, box.Size) : (Vector3.Zero, Vector3.One * 0.1f);
    }

    void Slide(float dt)
    {
        _pressP = Mathf.MoveToward(_pressP, 0, dt * 4); _pressS = Mathf.MoveToward(_pressS, 0, dt * 4);
        _btnPower!.Position = _btnPower.Position with { Z = -0.183f + 0.005f * _pressP }; _btnStart!.Position = _btnStart.Position with { Z = -0.183f + 0.005f * _pressS };
        if (_slideT < 0) return;
        _slideT += dt; float q = Mathf.SmoothStep(0, 1, Mathf.Clamp(_slideT / 0.5f, 0, 1));
        var at = SlideFrom * (_slideIn ? 1 - q : q) with { }; var n = _slideIn ? _holdModel : _ghost;
        if (n != null && GodotObject.IsInstanceValid(n)) n.Position = at;
        if (_slideT < (_slideIn ? 0.7f : 0.5f)) return;
        _slideT = -1; if (_slideIn) SetOpen(false); else { _ghost?.QueueFree(); _ghost = null; }
    }

    void TakeOut()
    {
        int slot = Inv.FreeSlot();
        if (slot < 0) { Say("You cannot carry any more items.", 3); return; }
        var b = ToBlitz(Player.GlobalPosition);
        var it = Facility.SpawnItem(_hold, _holdTemp, b.X, b.Y, b.Z);
        it.Data.State = _holdState; it.Data.State2 = _holdState2;
        Inv.PutInSlot(it, slot); Inv.PlayPickSound(it);
        Say($"You take out the {_hold}.", 3);
        _ghost = _holdModel; _holdModel = null; _slideT = 0; _slideIn = false; _hold = _holdTemp = "";      // seen coming out
    }

    void NextPower() { _pressP = 1; _power = _power % 5 + 1; Sound("SFX\\Interact\\Button.ogg", OvenAt, 4, 0.5f); Show(); Say($"Power {_power}: {Ages[_power - 1].ToLowerInvariant()} will pass inside.", 3); }

    void Start()
    {
        _pressS = 1;
        if (_slideT >= 0 && _slideIn) { _slideT = -1; if (_holdModel != null) _holdModel.Position = Vector3.Zero; SetOpen(false); }
        if (_open) { Say("The door has to be shut.", 2); return; }
        Sound("SFX\\Interact\\Button.ogg", OvenAt, 4, 0.6f);
        _run = 0; Show();
        if (_hum != null) _hum.VolumeDb = 0;
        NpcHuman.Noise(W(OvenAt), 14);
        if (Log) GD.Print($"[119] starts at {_power} with '{_hold}' clean {_clean}");
    }

    void Disinfect()
    {
        if (_run >= 0) return;
        Sound("SFX\\General\\Hiss.ogg", OvenAt, 5, 0.6f);
        if (_alive) { _alive = false; Say(_open ? "You empty half the bottle into it. The thing in there comes apart." : "You spray through the vents until nothing in there is moving.", 5); }
        else Say("You wipe down the inside. It smells like a hospital.", 3);
        _clean = true; Show();
    }

    void Finish()
    {
        _run = -1;
        if (_hum != null) _hum.VolumeDb = -80;
        Sound(AnnexMesh.AssetPath("ding119.wav"), OvenAt, 12, 0.9f);
        NpcHuman.Noise(W(OvenAt), 10);
        if (_hold != "") Age();
        if (_power >= 4 && !_clean) { _alive = true; SayNear(W(OvenAt), "Ding. Behind the glass, something wet pulls itself across the window.", 6); }
        else SayNear(W(OvenAt), $"Ding. {Ages[_power - 1]} have gone by in there.", 4);
        _clean = false;
        Show();
        if (Log) GD.Print($"[119] done: '{_hold}' ({_holdTemp}) alive {_alive}");
    }

    static bool Food(string t) => t is "sandwich119" or "cupcake066" or "ration081" or "cereal093" or "fish098" or "apple026" or "lettuce111" or "tray070" or "fruit124";

    /// <summary>What the time does to what's on the turntable.</summary>
    void Age()
    {
        void Be(string name, string temp, float state = 0) { _hold = name; _holdTemp = temp; _holdState = state; _holdState2 = 0; }
        void Dust(bool say = true) { _hold = _holdTemp = ""; if (say) SayNear(W(OvenAt), "All that's left on the turntable is a line of fine grey dust.", 5); }
        string t = _holdTemp;
        if (t == "wine119") { if (_power == 5) Be("Vintage Wine", "vintage119"); }
        else if (t == "vintage119") { if (_power == 5) Be("Spoiled Food", "rot119"); }
        else if (t == "rot119") { if (_power >= 4) Dust(); }
        else if (Food(t)) { if (_power == 5) Dust(); else if (_power >= 3 && t != "ration081" || _power == 4) Be("Spoiled Food", "rot119"); }
        else if (t is "cup" or "candy124" or "seeds124" or "cigarette" or "420") { if (_power == 5) Dust(); }
        else if (t == "egg111") { if (_power >= 3) { bool dust = _power == 5; Dust(dust); if (!dust && A.Modules.OfType<Scp111>().FirstOrDefault() is { } m && Players.Nearest(W(OvenAt)) is { } who) { m.HatchFor(who, Rand(0, 4), 0.45f); SayNear(W(OvenAt), "Something small is hooting behind the glass. When the door opens it climbs straight onto your shoulder.", 6); } } }
        else if (t is "bat" or "18vbat") { if (_power >= 4) Be("Flat Battery", "flat119"); }
        else if (t == "scp500") { if (_power >= 4) Be("Expired SCP-500", "stale119"); }
        else if (t is "firstaid" or "finefirstaid" or "firstaid2" or "veryfinefirstaid" or "eyedrops" or "fineeyedrops" or "supereyedrops" or "syringe" or "finesyringe" or "veryfinesyringe" or "insulin081" or "ivbag103" or "tincture030")
        { if (_power == 5) Be("Expired Medicine", "stale119"); }
        else if (t is "radio" or "18vradio" or "nav" or "nvgoggles" or "supernv" && _power >= 3) { if (_power >= 3) _holdState = _power >= 4 ? 0 : _holdState * 0.6f; }
        ShowHeld();
    }

    /// <summary>The door opened on what evolved in there.</summary>
    void Out()
    {
        _alive = false; Show();
        Sound("SFX\\General\\Hiss.ogg", OvenAt, 6, 0.8f);
        foreach (var p in Players.All)
            if (GodotObject.IsInstanceValid(p) && p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(W(OvenAt)) < 2.6f)
                using (Players.FocusOn(p))
                {
                    if (p.WearingHazmat > 0 || p.WearingGasMask > 0) { Say("Something bursts out in a cloud and settles over your mask. You wipe it off.", 5); continue; }
                    _sick = 70 * 75;
                    Say("It bursts. A warm mist gets in your eyes and mouth. Twenty-four years of evolution, and you're the first thing it has ever met.", 7);
                }
        if (Log) GD.Print($"[119] opened on it: sick {_sick / 70:0}");
    }

    void Show()
    {
        _slime.Visible = _alive;
        _read.Text = _run >= 0 ? $"{Mathf.CeilToInt((RunSecs - _run) / RunSecs * 60):00}" : _open ? "OPEN" : $"P{_power}";
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f;
        _swing = Mathf.MoveToward(_swing, _open ? 1 : 0, dt * 2.5f);
        if (Mathf.Abs(_door.RotationDegrees.Y + _swing * 105) > 0.01f) _door.RotationDegrees = new Vector3(0, -_swing * 105, 0);
        bool on = _run >= 0;
        if (_lampGlow.Visible != on) _lampGlow.Visible = on;
        _light.LightEnergy = on ? 0.7f + 0.08f * Mathf.Sin(Time.GetTicksMsec() / 40f) : 0.12f;
        Slide(dt);
        if (on)
        {
            _run += dt; _in.RotateY(dt * 1.2f);
            Show();
            if (_run >= RunSecs) Finish();
        }
        if (_alive) { _wriggle += dt; _slime.Scale = new Vector3(1 + 0.05f * Mathf.Sin(_wriggle * 5), 1 + 0.08f * Mathf.Sin(_wriggle * 3.1f), 1); _slime.Position = _slime.Position with { X = -0.06f + 0.02f * Mathf.Sin(_wriggle * 1.7f) }; }
    }

    public override void PlayerTick(float ft)
    {
        if (_sick <= 0 || Player.KillTimer < 0) return;
        float was = _sick; _sick = Mathf.Max(0, _sick - ft);
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 0.8f);
        Player.Stamina = Mathf.Max(0, Player.Stamina - ft * 0.05f);
        Player.Injuries += ft * 0.00012f;
        if ((int)(was / 70 / 9) != (int)(_sick / 70 / 9)) { Sfx.Play3D(Player, $"SFX\\Character\\D9341\\Cough{Rand(1, 3)}.ogg", 8); Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 4); }
        if (_sick <= 0) Say("Your fever breaks. Whatever it was, you've beaten it.", 4);
    }

    public override bool UseItem(ItemNode item)
    {
        switch (item.Data.TempName)
        {
            case "wine119": Inv.RemoveItem(item); Player.Sanity = Mathf.Min(0, Player.Sanity + 100); Say("Young, thin and sour. The dust was the best thing about it.", 4); return true;
            case "vintage119":
                Inv.RemoveItem(item);
                Player.Sanity = 0; Player.Stamina = 100; Player.CameraShake = 0; Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 4);
                Player.StaminaEffect = 0.7f; Player.StaminaEffectTimer = Mathf.Max(Player.StaminaEffectTimer, 60);
                Say("Plum, smoke, old wood. Your hands stop shaking. For a while nothing in here seems so urgent.", 6);
                return true;
            case "sandwich119": Inv.RemoveItem(item); Player.Stamina = Mathf.Min(100, Player.Stamina + 50); Player.Injuries = Mathf.Max(0, Player.Injuries - 0.2f); Say("Cheese and ham. It's the best thing that has happened today.", 4); return true;
            case "rot119": Inv.RemoveItem(item); _sick = Mathf.Max(_sick, 70 * 25); Say("You knew better, and you did it anyway.", 4); return true;
            case "stale119": Inv.RemoveItem(item); Say("It tastes of chalk, and does nothing at all.", 4); return true;
        }
        return false;
    }

    public override string[] Afflictions => new[] { "_sick" };
    static string Enc(string s) => Uri.EscapeDataString(s);
    public override void SaveLive(Dictionary<string, string> into) =>
        into["Annex119.s"] = FormattableString.Invariant($"{_power};{(_open ? 1 : 0)};{(_clean ? 1 : 0)};{(_alive ? 1 : 0)};{Enc(_hold)};{_holdTemp};{_holdState};{_holdState2};{_run}");
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex119.s", out var s)) return;
        var f = s.Split(';'); if (f.Length < 9) return;
        float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
        _power = int.Parse(f[0]); _open = f[1] == "1"; _clean = f[2] == "1"; _alive = f[3] == "1";
        _hold = Uri.UnescapeDataString(f[4]); _holdTemp = f[5]; _holdState = N(6); _holdState2 = N(7); _run = N(8);
        if (_run >= 0 && _hum != null) _hum.VolumeDb = 0;
        ShowHeld(); Show();
    }
    public override string Describe() => $"p{_power} open {_open} clean {_clean} alive {_alive} holds '{_hold}' run {_run:0.0} sick {_sick / 70:0}";

    int _tst;
    public override int StepTest => 20;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 119 {arg}: {s}");
        _tst++;
        ItemNode Give(string n, string t) { var b = ToBlitz(Player.GlobalPosition); var i = Facility.SpawnItem(n, t, b.X, b.Y, b.Z); Inv.PickItem(i); return i; }
        if (_tst == 1) Player.Teleport(W(new Vector3(0, 0.7f, 8.4f)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "wine" or "battery" or "food" or "pill" or "refuse" or "medkit":
                if (_tst == 2)
                {
                    var i = arg switch { "wine" => Give("Dusty Bottle of Wine", "wine119"), "battery" => Give("9V Battery", "bat"), "food" => Give("Sandwich", "sandwich119"), "pill" => Give("SCP-500-01", "scp500"), "medkit" => Give("First Aid Kit", "firstaid"), _ => Give("SCP-104", "ball104") };
                    Inv.SelectedItem = i; UseDoor(); P($"in: '{_hold}' open {_open}");
                    _power = arg == "food" ? 3 : 5; Disinfect(); if (arg != "refuse") Start();
                }
                if (_tst == 34) { P($"after: '{_hold}' alive {_alive}"); if (_hold != "") { UseDoor(); UseDoor(); } P($"slots {string.Join(",", Inv.Slots.Where(x => x != null).Select(x => x!.Data.Template.Name))}"); }
                if (_tst == 36 && arg == "wine") { Player.Sanity = -400; UseItem(Inv.Slots.First(x => x?.Data.TempName == "vintage119")!); P($"sanity {Player.Sanity:0}"); }
                break;
            case "dirty": case "mask":
                if (_tst == 2) { if (arg == "mask") Player.WearingGasMask = 1; _open = false; _power = 5; Start(); }
                if (_tst == 34) { P($"alive {_alive}"); UseDoor(); P($"sick {_sick / 70:0} alive {_alive}"); }
                if (_tst == 60) P($"sick {_sick / 70:0} injuries {Player.Injuries:0.00} blur {Drinks.BlurTimer:0}");
                break;
            case "play":      // a sandwich and a battery used at the open door, the keys pressed, the thing taken out
                { var dr = W(OvenAt + new Vector3(0.07f, 0.15f, -0.18f) * OS); var pw = W(OvenAt + new Vector3(-0.19f, 0.185f, -0.18f) * OS); var st = W(OvenAt + new Vector3(-0.19f, 0.105f, -0.18f) * OS);
                if (_tst == 1) P(A.UseAt(Give("9V Battery", "bat"), dr) + $": in '{_hold}'"); if (_tst == 4) { P($"door open {_open}"); int p0 = _power; P(A.PressAt(pw) + $": power {p0}->{_power}"); P(A.PressAt(st) + $": run {_run:0.0}"); } if (_tst == 16) { P(Describe()); P(A.PressAt(dr) + $": open {_open}"); P(A.PressAt(dr) + $": '{_hold}' slots {string.Join(",", Inv.Slots.Where(x => x != null).Select(x => x!.Data.Template.Name))}"); } } break;
            case "see": case "in": if (_tst == 1) Player.Teleport(W(new Vector3(0, 0.7f, 8.5f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst == 2) { var i = Give("Sandwich", "sandwich119"); Inv.SelectedItem = i; UseDoor(); P($"sliding {_slideT:0.0} holding {Inv.SelectedItem?.Data.TempName ?? "nothing"} in '{_hold}'"); if (arg == "see") { _slideT = -1; if (_holdModel != null) _holdModel.Position = SlideFrom * 0.55f; } } if (_tst == 4) P($"door open {_open} item at {_holdModel?.Position:0.00}"); break;
            case "run": if (_tst == 1) Player.Teleport(W(new Vector3(0, 0.7f, 8.2f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst == 2) { _open = false; _hold = "Sandwich"; _holdTemp = "sandwich119"; ShowHeld(); _power = 5; Start(); } break;
        }
    }

    const string CodeNote = @"Night shift,

the code on the inner door has been changed AGAIN, because somebody was heating up soup.

It is now the year the vineyard says it opened. It's in the file. If you haven't read the file you have no business in there.

- Dr. Halloran

P.S. The soup was four months old when it came out. He ate some of it.";

    const string DocText = @"Item #: SCP-119

Object Class: Euclid

Special Containment Procedures: SCP-119 is to be left open and unplugged except during testing. The room is kept locked and entry codes are given only to authorised staff. Industrial-grade disinfectant is kept beside it, and the inside of SCP-119 is to be disinfected before every test. The contents are watched through the window at all times and the test is stopped if they become hostile.

Description: SCP-119 is a Panasonic microwave oven, bought by an agent at a liquidation sale of ████ Valley Vineyards. The company sold vintages dated many years before its own founding in 2005, was sued for it, and went bankrupt. It is believed it used SCP-119 to age its wine.

The magnetron does not give off microwaves. It gives off an unknown radiation that speeds up time inside the oven. How much depends on the time set and on the power level: at level 1, sixty seconds are sixty seconds. Every level above that multiplies the exponent. At level 5, sixty seconds are a little under twenty-five years.

Addendum: For anything inside, the time is not fast. It simply passes. Tests with living things need Level 4 approval.

Addendum: Micro-organisms left in the oven have years in which to evolve. Hence the disinfectant.";

    const string TestLog = @"TEST LOG - SCP-119 (60 seconds each)

Ham sandwich, level 3 (2.5 days) - Stale, green at one corner.
Ham sandwich, level 5 (24.6 years) - Dust.
9V battery, level 4 (5 months) - Flat.
Table wine, level 4 - Table wine.
Table wine, level 5 - Researchers describe it as ""the only good thing to come out of this wing"".
First aid kit, level 5 - Expired. Bandages crumble.
SCP-500, one pill, level 4 - Expired. Test was NOT approved. Dr. Halloran has been spoken to.
Desk stapler, any level - Door will not latch. It seems to want something a person would use up.

Level 5, empty, not disinfected - Not empty when it finished. See incident form. Two staff off sick for a week.";
}
