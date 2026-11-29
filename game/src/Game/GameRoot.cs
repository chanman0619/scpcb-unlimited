using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// Main game scene: generates a facility from a seed and drops the player into the start room
/// (CB's post-intro spawn). Command line after "--": --seed=&lt;text&gt; (random if omitted),
/// --spawn=&lt;room name&gt;, --screenshot=&lt;file&gt; (render, save, quit), --data=&lt;CB install&gt;.
/// </summary>
public partial class GameRoot : Node3D
{
    Facility _facility = null!;
    PlayerController _player = null!;
    CbAtmosphere _atmo = null!;
    Label _hud = null!;
    string? _screenshot;
    int _frames;

    bool _inMenu;
    PauseMenu? _pause;

    public override void _Ready()
    {
        // Launched plainly (no test arguments) and not from the menu's START: show the main menu.
        if ((OS.GetCmdlineUserArgs().Length == 0 || OS.GetCmdlineUserArgs().Contains("--menu")) && !GameSettings.Launch)
        {
            _inMenu = true;
            GetTree().Paused = false;
            var menuLayer = new CanvasLayer();
            AddChild(menuLayer);
            menuLayer.AddChild(new MainMenu { Name = "MainMenu" });
            return;
        }
        // From the menu (no test arguments): CB's loading screen first, the world built behind it
        var lsArg = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--loadscreen="));
        if (lsArg != null) GameSettings.Launch = true;
        if (GameSettings.Launch && (OS.GetCmdlineUserArgs().Length == 0 || lsArg != null) && !_built)
        {
            _loading = true;
            var lay = new CanvasLayer { Layer = 100 };
            AddChild(lay);
            lay.AddChild(_loadScreen = new LoadingScreen { Name = "Loading" });
            CallDeferred(nameof(LoadInStages));
            return;
        }
        string seed = "", spawn = "start";
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--seed=")) seed = a[7..];
            else if (a.StartsWith("--spawn=")) spawn = a[8..].ToLowerInvariant();
            else if (a.StartsWith("--screenshot=")) _screenshot = a[13..];
            else if (a == "--topdown") _topdown = true;
            else if (a.StartsWith("--shotframe=")) _shotFrame = int.Parse(a[12..]);
            else if (a == "--usedoor") _useDoorTest = true;
            else if (a.StartsWith("--give=")) _give = a[7..].Split(',', System.StringSplitOptions.RemoveEmptyEntries);
            else if (a == "--items") _testItems = true;
            else if (a == "--no173") _no173 = true;
            else if (a == "--annex" || a.StartsWith("--annex=")) { _annex = a.Length > 8 ? a[8..] : ""; if (!OS.GetCmdlineUserArgs().Contains("--annex-scps")) { _no173 = true; _no106 = true; } }
            else if (a == "--no106") _no106 = true;
            else if (a == "--106now") _106now = true;
            else if (a == "--waypoints") _waypointTest = true;
            else if (a == "--pd") _pdTest = 1;
            else if (a == "--pdwalk") _pdTest = 2;
            else if (a == "--096near") _096near = true;
            else if (a == "--049near") _049near = true;
            else if (a == "--mtfnear") _mtfNear = true;
            else if (a.StartsWith("--walktest=")) { var p = a[11..].Split(','); _walkTest = (float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)); if (p.Length > 3) _walkY = float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture); }
        else if (a.StartsWith("--intro173")) _intro173 = a.Length > 11 ? a[11..] : "173scene_activated";
            else if (a.StartsWith("--ride=")) { var p = a[7..].Split(':'); _ride = (int.Parse(p[0]), int.Parse(p[1])); }
            else if (a.StartsWith("--radiochn=")) _radioChn = int.Parse(a[11..]) - 1;
            else if (a.StartsWith("--infect=")) _infect = float.Parse(a[9..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a.StartsWith("--near-obj=")) _nearObj = int.Parse(a[11..]);
            else if (a.StartsWith("--obj-view=")) { var p = a[11..].Split(':'); _nearObj = int.Parse(p[0]); _objView = (float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture)); if (p.Length > 3) _objViewY = float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture); }
            else if (a.StartsWith("--pdarea=")) { _pdArea = a[9..]; _pdTest = 1; }
            else if (a == "--173near") _173near = true;
            else if (a.StartsWith("--blinkat=")) _blinkAt = int.Parse(a[10..]);
            else if (a == "--log173") _log173 = true;
            else if (a == "--tesla") _teslaTest = true;
            else if (a.StartsWith("--wear=")) _wear = a[7..];
            else if (a.StartsWith("--look=")) _look = float.Parse(a[7..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a == "--pick") _pickTest = true;
            else if (a.StartsWith("--goto-item=")) _gotoItem = a[12..];
            else if (a.StartsWith("--goto-door=")) _gotoDoor = int.Parse(a[12..]);
            else if (a.StartsWith("--keypad")) _keypadTest = a.Length > 9 ? a[9..] : "";
            else if (a.StartsWith("--dblclick=")) { _dblSlot = int.Parse(a[11..]); _openInv = true; }
            else if (a.StartsWith("--dragout=")) { _dblSlot = int.Parse(a[10..]); _dragOut = true; _openInv = true; }
            else if (a == "--openinv") _openInv = true;
            else if (a.StartsWith("--hold=")) _hold = int.Parse(a[7..]);
        }
        // Load Game: the save's seed and intro choice regenerate the same map before the state goes on
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--loadsave=")) is { } lsv) { GameSettings.Launch = true; GameSettings.LaunchLoad = lsv[11..]; }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--difficulty=")) is { } dfa) { GameSettings.LaunchDifficulty = int.Parse(dfa[13..]); GameSettings.LaunchName = "difftest"; }
        SaveData? load = GameSettings.Launch && GameSettings.LaunchLoad != "" ? SaveData.Read(GameSettings.LaunchLoad) : null;
        if (load != null) { seed = load.Seed; GameSettings.LaunchName = load.Name; GameSettings.LaunchDifficulty = load.Difficulty; }
        if (seed == "" && GameSettings.Launch && GameSettings.LaunchSeed != "" && LastSeed == null) seed = GameSettings.LaunchSeed;
        if (seed == "") seed = LastSeed ?? RandomSeed();
        LastSeed = seed;
        // The inventory pauses the tree (CB FPSfactor = 0); this node keeps the HUD and test hooks alive.
        ProcessMode = ProcessModeEnum.Always;

        WorldState.Reset();
        Achievements.Reset();
        AudioDirector.ForcedMusic = -1;
        if (OS.GetCmdlineUserArgs().Contains("--contained106")) WorldState.Contained106 = true;
        bool intro = load?.Intro ?? (OS.GetCmdlineUserArgs().Contains("--intro") || (GameSettings.Launch && GameSettings.IntroEnabled));
        _intro = intro;
        _facility = Facility.Generate(seed, 18, intro);
        if (intro && spawn == "start") spawn = "173";
        _facility.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_facility);

        _player = new PlayerController { Name = "Player", ProcessMode = ProcessModeEnum.Pausable };
        AddChild(_player);
        _atmo = new CbAtmosphere { Name = "Atmosphere", Camera = _player.Camera, ProcessMode = ProcessModeEnum.Pausable };
        AddChild(_atmo);
        DoorNode.Players.Clear();
        DoorNode.Players.Add(_player);
        _inventory = new Inventory { Name = "Inventory", Player = _player, WorldItems = _facility.Items };
        AddChild(_inventory);
        _interaction = new Interaction { Name = "Interaction", Player = _player, Facility = _facility, Inventory = _inventory, ProcessMode = ProcessModeEnum.Pausable };
        AddChild(_interaction);
        var hud = new GameHud { Name = "Hud", Interaction = _interaction, Inventory = _inventory, Player = _player, Camera = _player.Camera, ProcessMode = ProcessModeEnum.Always };
        AddChild(hud);
        var radio = new Radio { Name = "Radio", Inv = _inventory, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
        AddChild(radio);
        hud.AddChild(new EndingScreen { Name = "Ending", Player = _player, Facility = _facility });
        hud.AddChild(new InventoryUi { Name = "InventoryUi", Inv = _inventory, Facility = _facility, Radio = radio });
        hud.AddChild(new Scp294Ui { Name = "Scp294Ui", Player = _player, Facility = _facility });
        hud.AddChild(new BlurFx { Name = "Blur" });
        hud.AddChild(_screens = new ScreenViewer { Name = "Screens", Player = _player, Interaction = _interaction, Facility = _facility, OnSelect = ScreenSelected });
        hud.AddChild(new AchievementPopups { Name = "Achievements" });
        hud.AddChild(_pause = new PauseMenu { Name = "PauseMenu", OnQuit = OnQuit });
        hud.MoveChild(hud.GetNode("Blur"), 0);
        KeypadUi.AccessCode = _facility.Filler.AccessCode.ToString();
        _keypad = new KeypadUi { Name = "KeypadUi", Player = _player, Inv = _inventory };
        hud.AddChild(_keypad);
        _interaction.OpenKeypad = (d, b) => _keypad.Open(d, b);

        var room = _facility.FindRoom(spawn) ?? _facility.FindRoom("start") ?? _facility.Layout.Rooms[0];
        var node = _facility.RoomNodes[room];
        var marker = node.GetNode("Entities").GetChildren().OfType<Marker3D>()
            .FirstOrDefault(m => (string)m.GetMeta("kind") == "playerstart");
        var spawnPos = marker != null ? node.ToGlobal(marker.Position) : node.GlobalPosition + new Vector3(0, 0.05f, 0);
        float spawnYaw = node.Rotation.Y;
        if (room.Template.Name == "start")
        {
            // InitNewGame without the intro: EntityX(r\obj)+3584*RS, 704*RS, EntityZ(r\obj)+1024*RS,
            // then TurnEntity Collider, 0, Rand(160,200), 0. (Our collider is placed by its feet.)
            const float RS = 8f / 2048f;
            spawnPos = Units.FromBlitz(room.X + 3584 * RS, 704 * RS - 0.3f, room.Z + 1024 * RS);
            spawnYaw = Mathf.DegToRad(_facility.Init.StartTurn);
            foreach (var it in _facility.Init.StartInventory) GiveExisting(it);
        }
        _player.Teleport(spawnPos, spawnYaw);
        _facility.PlayerRoom = room;
        if (_annex != null)
        {
            var annex = ScpcbD.Annex.Annex.Build(_facility, _player, _inventory, _interaction, this);
            var (apos, ayaw) = annex.SpawnPoint(_annex == "" ? null : _annex);
            _player.Teleport(apos, ayaw);
            _facility.PlayerRoom = null;
            spawnPos = apos;
        }
        if (_testItems) SpawnTestItems(spawnPos, node.Rotation.Y);

        // Curr173 = CreateNPC(NPCtype173, 0, -30.0, 0): starts under the map and roams in.
        if (!_no173)
        {
            Scp173 = new ScpcbD.World.Npcs.Npc173 { Name = "SCP-173", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(Scp173);
            Scp173.GlobalPosition = _173near
                ? spawnPos + new Vector3(-Mathf.Sin(node.Rotation.Y), 0, -Mathf.Cos(node.Rotation.Y)) * (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--173dist=")) is { } dd ? float.Parse(dd[10..], System.Globalization.CultureInfo.InvariantCulture) * Units.BlitzToMeters : 3f) + Vector3.Up * 0.7f
                : Units.FromBlitz(0, -30, 0);
        }

        // Curr106 = CreateNPC(NPCtypeOldMan, 0, -30, 0) : Curr106\State = 70*60*Rand(12,17)
        if (!_no106)
        {
            Scp106 = new ScpcbD.World.Npcs.Npc106 { Name = "SCP-106", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
            Scp106.State = _106now ? 0 : _facility.Init.Curr106State;
            Scp106.OnCatch = MoveToPocketDimension;
            AddChild(Scp106);
            Scp106.B = new Vector3(0, -30, 0);
        }

        var audio = new AudioDirector { Name = "Audio", Player = _player, Facility = _facility, Scp106 = Scp106, ProcessMode = ProcessModeEnum.Pausable };
        AddChild(audio);

        _events = new ScpcbD.Game.Events.EventSystem { Name = "Events", Facility = _facility, Player = _player, Scp173 = Scp173, Scp106 = Scp106, Audio = audio, Interaction = _interaction, Inventory = _inventory, Atmosphere = _atmo, ProcessMode = ProcessModeEnum.Pausable };
        AddChild(_events);
        if (load != null) LoadSave(load);
        if (_give != null) GiveItems(_give);
        foreach (var s in _inventory.Slots) if (s?.Data.TempName == "nav") s.Data.State = 100; // test: charged S-NAVs
        foreach (var s in _inventory.Slots)
            if (s != null && Radio.IsRadio(s.Data.TempName)) { s.Data.State = s.Data.TempName is "fineradio" or "veryfineradio" ? 101 : 100; s.Data.State2 = _radioChn; } // test: charged radios
        if (_wear == "gas") _player.WearingGasMask = 1;
        if (_wear == "nv") _player.WearingNightVision = 1;

        var layer = new CanvasLayer();
        _hud = new Label { Position = new Vector2(8, 8) };
        _hud.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hud.AddThemeConstantOverride("outline_size", 4);
        layer.AddChild(_hud);
        AddChild(layer);
        _hudBase = $"{GameSettings.LaunchName}   seed: {seed}   {_facility.Layout.Rooms.Count} rooms, {_facility.Layout.Doors.Count} doors   spawn: {room.Template.Name}\n" +
                   "WASD move  Shift sprint  Ctrl crouch  Space blink  Click use/pick up  Tab inventory  RMB put away  F5 save  N noclip  F2 debug  F3 fog";
        if (_topdown) CallDeferred(nameof(SetupTopdown));
    }

    string _hudBase = "";
    static string AnnexHudLine() => ScpcbD.Annex.Annex.Current is { } ax ? "\nannex: " + ax.Describe() : "";
    Interaction _interaction = null!;
    public ScpcbD.World.Npcs.Npc173? Scp173;
    public ScpcbD.World.Npcs.Npc106? Scp106;
    bool _no106, _106now, _waypointTest;
    int _pdTest;
    string? _pdArea;
    bool _096near;
    string? _intro173;

    /// <summary>Test hook: list the start room's trigger boxes, step into one, log the alarm event.</summary>
    void IntroHook()
    {
        var room = _facility.PlayerRoom;
        if (room == null || !_facility.RoomNodes.TryGetValue(room, out var node) || node.GetNodeOrNull<Node3D>("Triggers") is not { } tr) return;
        if (_frames == 60)
            foreach (var c in tr.GetChildren())
                if (c is Area3D a && a.GetChild(0) is CollisionShape3D { Shape: ConvexPolygonShape3D cs })
                {
                    var sum = Vector3.Zero; foreach (var p in cs.Points) sum += p;
                    var g = a.ToGlobal(sum / cs.Points.Length) / Units.BlitzToMeters;
                    GD.Print($"trigger {a.Name}: centre ({g.X:0.00}, {g.Y:0.00}, {-g.Z:0.00}) blitz");
                    if (a.Name == _intro173)
                    {
                        var at = a.ToGlobal(sum / cs.Points.Length) with { Y = _player.GlobalPosition.Y };
                        var to = (_events.Scp173?.GlobalPosition ?? at) - at;
                        _player.Teleport(at, Mathf.Atan2(-to.X, -to.Z));
                    }
                }
        var ev = _events.Find("alarm");
        if (ev != null && _frames % 100 == 0) GD.Print($"alarm t={_frames}: state {ev.State:0} state2 {ev.State2} state3 {ev.State3} trig '{_facility.CheckTriggers(room, _player)}' 173 {(_events.Scp173 != null ? _events.Scp173.GlobalPosition / Units.BlitzToMeters : Vector3.Zero)}");
    }
    int _nearObj = -1;

    /// <summary>MoveToPocketDimension (NPCs.bb).</summary>
    public void MoveToPocketDimension()
    {
        var pd = _facility.FindRoom("pocketdimension");
        if (pd == null) return;
        Sfx.Play2D(this, "SFX\\SCP\\914\\PlayerUse.ogg");
        Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\Enter.ogg");
        _player.EndFall(Units.FromBlitz(pd.X, 0.8f - 0.3f, pd.Z));
        _facility.PlayerRoom = pd;

    }
    ScpcbD.Game.Events.EventSystem _events = null!;
    bool _no173, _173near;
    /// <summary>--annex[=NNN]: start in the SCP annex test wing (at SCP-NNN's door).</summary>
    string? _annex;
    int _blinkAt = -1;
    bool _log173, _teslaTest;
    string? _wear;
    /// <summary>Seed of the running game, reused when restarting after death.</summary>
    public static string? LastSeed;
    bool _loading, _built;
    LoadingScreen? _loadScreen;

    /// <summary>DrawLoading's sequence: 0 %, a few steps while the map is made, 100 %, then the game
    /// waits for any key with everything paused.</summary>
    async void LoadInStages()
    {
        var tree = GetTree();
        async System.Threading.Tasks.Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(tree, SceneTree.SignalName.ProcessFrame); }
        await Frames(3);
        _loadScreen!.Percent = 20; await Frames(2);
        _loadScreen.Percent = 40; await Frames(2);
        _built = true;
        _Ready(); // generate the facility and everything in it
        _loadScreen.Percent = 80; await Frames(2);
        _loadScreen.Percent = 100;
        tree.Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--loadscreen=")) is { } shot)
        {
            await Frames(5);
            GetViewport().GetTexture().GetImage().SavePng(shot[13..]);
            GetTree().Quit();
            return;
        }
        while (!_loadScreen.Done) await Frames(1);
        tree.Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _loadScreen.GetParent().QueueFree();
        _loadScreen = null;
        _loading = false;
    }
    CbDecal? _testDecal;
    bool _intro;

    public override void _UnhandledInput(InputEvent e)
    {
        if (_inMenu || _loading) return;
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape, Echo: false } && _pause != null && _screens?.Open != true && _player.KillTimer >= 0 && !_inventory.InvOpen && Scp294Ui.Instance?.Open != true)
        {
            _pause.Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (e is InputEventKey { Pressed: true, Keycode: Key.F5, Echo: false } && _pause is { Open: false }) { TrySave(); return; }
        if (e is InputEventKey { Pressed: true, Keycode: Key.R } && _player.KillTimer < -360)
            GetTree().ReloadCurrentScene();
    }
    Inventory _inventory = null!;
    KeypadUi _keypad = null!;
    string? _keypadTest;
    DoorNode? _kpDoor;

    /// <summary>--keypad[=code]: open the keypad of the nearest numeric-code door; with a code,
    /// type it and press enter through the real input path.</summary>
    void KeypadTest()
    {
        if (_frames == 5)
        {
            float bd = float.MaxValue;
            foreach (var d in _facility.Doors)
            {
                if (d.Data.Code == "" || !int.TryParse(d.Data.Code, out _)) continue;
                float dist = d.GlobalPosition.DistanceTo(_player.GlobalPosition);
                if (dist < bd) { bd = dist; _kpDoor = d; }
            }
            if (_kpDoor == null) { GD.PrintErr("keypad: no code door"); return; }
            int bi = _kpDoor.Buttons[0] != null ? 0 : 1;
            var b = _kpDoor.Buttons[bi]!;
            _player.Teleport(b.GlobalPosition + b.GlobalBasis.Z.Normalized() * 0.8f - Vector3.Up * 1.4f, b.GlobalRotation.Y);
            GD.Print($"keypad: Door{_kpDoor.Data.Index} in {_kpDoor.Data.Room?.Template.Name}, code {_kpDoor.Data.Code}, open={_kpDoor.Open}");
        }
        if (_frames == 8 && _kpDoor != null)
        {
            int bi = _kpDoor.Buttons[0] != null ? 0 : 1;
            KeypadUi.DebugCells = true;
            _keypad.Open(_kpDoor, _kpDoor.Buttons[bi]!);
            GD.Print($"keypad: cell1 {_keypad.CellCentre(1)} cell12 {_keypad.CellCentre(12)}");
        }
        if (_keypadTest == "" || _kpDoor == null || _frames < 12) return;
        // digits then enter (key 8), one press/release pair every 4 frames
        string seq = (_keypadTest == "right" ? _kpDoor.Data.Code : _keypadTest) + "E";
        int step = (_frames - 12) / 4, phase = (_frames - 12) % 4;
        if (step >= seq.Length) { if (phase == 0 && step == seq.Length) GD.Print($"keypad: after entry open={_kpDoor.Open} locked={_kpDoor.Locked} keypadOpen={_keypad.IsOpen}"); return; }
        if (phase != 0 && phase != 1) return;
        char c = seq[step];
        int key = c switch { 'E' => 8, '0' => 4, >= '1' and <= '3' => c - '0', >= '4' and <= '6' => c - '0' + 1, _ => c - '0' + 2 };
        var pos = _keypad.CellCentre(key);
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = phase == 0, Position = pos, GlobalPosition = pos });
    }
    string[]? _give;
    bool _testItems, _openInv, _pickTest;
    string? _gotoItem;
    int _gotoDoor = -1;

    /// <summary>--goto-item=<name part> / --goto-door=<index>: stand ~1.3 m from it on the
    /// room-centre side, looking at it (for checking FillRoom placement).</summary>
    void GotoTest()
    {
        Vector3 target; Vector3 roomCentre;
        if (_gotoItem != null)
        {
            var it = _facility.Items.Find(i => i.Data.Name.Contains(_gotoItem, System.StringComparison.OrdinalIgnoreCase));
            if (it == null) { GD.PrintErr($"goto: no item {_gotoItem}"); return; }
            target = it.GlobalPosition;
            var room = it.Data.Room;
            roomCentre = room != null ? Units.FromBlitz(room.X, room.Y, room.Z) : target + Vector3.Back;
            GD.Print($"goto: {it.Data.Name} at {target} in {room?.Template.Name ?? "-"}");
        }
        else
        {
            var d = _facility.Doors.Find(x => x.Data.Index == _gotoDoor);
            if (d == null) return;
            target = d.GlobalPosition + Vector3.Up * 1.2f;
            roomCentre = d.Data.Room != null ? Units.FromBlitz(d.Data.Room.X, d.Data.Room.Y, d.Data.Room.Z) : target + Vector3.Back;
            GD.Print($"goto: Door{d.Data.Index} model {d.Data.Model} dir {d.Data.Kind} key {d.Data.KeyCard} code \"{d.Data.Code}\" locked {d.Data.Locked} in {d.Data.Room?.Template.Name}");
        }
        var flat = roomCentre - target; flat.Y = 0;
        if (flat.LengthSquared() < 0.01f) flat = Vector3.Back;
        var stand = target + flat.Normalized() * 1.3f;
        stand.Y = target.Y - 1.0f;
        _player.Noclip = true;
        float yaw = Mathf.Atan2(-(target - stand).X, -(target - stand).Z);
        _player.Teleport(stand, yaw);
        _player.SetPitch(-0.45f);
    }
    float _look, _infect;
    int _radioChn;
    bool _049near, _mtfNear;
    /// <summary>--walktest=x,z,yaw: stand at Blitz (x, z) facing yaw and walk forward, logging height.</summary>
    (float x, float z, float yaw)? _walkTest;
    float? _walkY;
    /// <summary>--ride=door:obj: stand in the spawn room's elevator cabin Objects[obj] and close RoomDoors[door].</summary>
    (int door, int obj)? _ride;
    /// <summary>--obj-view=n:dx:dz: stand at Objects[n] + (dx, dz) in room-local Blitz units, on the floor, facing it.</summary>
    (float dx, float dz)? _objView;
    float? _objViewY;
    int _hold = -1, _dblSlot = -1;
    bool _dragOut;

    /// <summary>--dblclick=<slot>: double-click an inventory slot through the real input path.</summary>
    void DoubleClickTest()
    {
        var ui = GetNode<InventoryUi>("Hud/InventoryUi");
        var pos = ui.SlotCentre(_dblSlot);
        int f = _frames - 20;
        if (_dragOut)
        {
            var outside = new Vector2(100, 600);
            if (f == 0) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = pos, GlobalPosition = pos });
            if (f == 2) Input.ParseInputEvent(new InputEventMouseMotion { Position = outside, GlobalPosition = outside });
            if (f == 4) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = outside, GlobalPosition = outside });
            if (f == 60) { var it = _facility.Items.Find(i => !i.Data.Picked); GD.Print($"dragout: item at {it?.GlobalPosition}, player feet {_player.GlobalPosition - new Vector3(0, 0.65f, 0)}, cam {_player.Camera.GlobalPosition}"); }
            if (f == 8) GD.Print($"dragout: invOpen={_inventory.InvOpen} slot{_dblSlot}={_inventory.Slots[_dblSlot]?.Data.Name ?? "-"} inWorld={_facility.Items.FindAll(i => !i.Data.Picked).Count}");
            return;
        }
        if (f == 0 || f == 4)
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = pos, GlobalPosition = pos, DoubleClick = f == 4 });
        if (f == 2 || f == 6)
            Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = pos, GlobalPosition = pos });
        if (f == 1) GD.Print($"dblclick ui: rect={ui.GetGlobalRect()} filter={ui.MouseFilter} visible={ui.IsVisibleInTree()} canProcess={ui.CanProcess()} hovered={GetViewport().GuiGetHoveredControl()?.GetPath()} target={pos}");
        if (f == 1 || f == 3 || f == 5 || f == 8)
            GD.Print($"dblclick f{f}: invOpen={_inventory.InvOpen} selected={_inventory.SelectedItem?.Data.Name ?? "-"} msg=\"{Messages.Text}\"");
    }

    void GiveExisting(ScpcbD.Sim.Items.ItemInstance data)
    {
        var item = _facility.AddItemNodePublic(data);
        item.Data.Picked = true; item.Visible = false;
        int free = System.Array.IndexOf(_inventory.Slots, null);
        if (free >= 0) _inventory.Slots[free] = item;
    }

    /// <summary>--items: drop a sample of item types in front of the spawn (until FillRoom places real ones).</summary>
    void SpawnTestItems(Vector3 feet, float yaw)
    {
        (string name, string temp)[] sample =
        {
            ("Level 1 Key Card", "key1"), ("Level 3 Key Card", "key3"), ("Document SCP-173", "paper"),
            ("Gas Mask", "gasmask"), ("First Aid Kit", "firstaid"), ("S-NAV 300 Navigator", "nav"),
            ("Radio Transceiver", "radio"), ("9V Battery", "bat"), ("Severed Hand", "hand"), ("SCP-500-01", "scp500"),
            ("Ballistic Vest", "vest"), ("Clipboard", "clipboard"),
        };
        var fwd = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
        var right = new Vector3(fwd.Z * -1, 0, fwd.X);
        for (int i = 0; i < sample.Length; i++)
        {
            var p = feet + fwd * (1.4f + (i / 4) * 0.7f) + right * ((i % 4) - 1.5f) * 0.6f + Vector3.Up * 0.6f;
            var b = p / Units.BlitzToMeters;
            _facility.SpawnItem(sample[i].name, sample[i].temp, b.X, b.Y, -b.Z);
        }
    }

    /// <summary>--give=key3,paper:Document SCP-173,...: put items straight into the inventory
    /// (tempname, optionally ":full name" when several templates share the tempname).</summary>
    void GiveItems(string[] list)
    {
        foreach (var entry in list)
        {
            var parts = entry.Split(':', 2);
            var t = ScpcbD.Sim.Items.ItemTemplates.All.Find(x => x.TempName == parts[0] && (parts.Length == 1 || x.Name == parts[1]));
            if (t == null) { GD.PrintErr($"--give: no item {entry}"); continue; }
            var b = _player.GlobalPosition / Units.BlitzToMeters;
            var item = _facility.SpawnItem(t.Name, t.TempName, b.X, b.Y, -b.Z);
            item.Data.Picked = true; item.Visible = false;
            int free = System.Array.IndexOf(_inventory.Slots, null);
            if (free >= 0) _inventory.Slots[free] = item;
        }
    }
    bool _useDoorTest;
    bool _topdown;
    int _shotFrame = 20;

    /// <summary>--topdown: orthographic overview of the whole facility (ceilings cull away from
    /// above), fog off. For checking room rotation and alignment.</summary>
    void SetupTopdown()
    {
        _atmo.Camera = null;
        _atmo.Environment.FogEnabled = false;
        float size = (_facility.Layout.Width + 1) * 8f * Units.BlitzToMeters;
        var cam = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = size,
            Near = 1, Far = 400,
            Position = new Vector3(size / 2f - 8f, 150, -size / 2f + 8f),
            RotationDegrees = new Vector3(-90, 0, 0),
            Current = true,
        };
        AddChild(cam);
    }

    /// <summary>--usedoor: stand in front of the nearest door (frame 5), report whether its
    /// button is targeted (frame 10), then press it like a click would. Test hook for screenshots.</summary>
    DoorNode? _testDoor;
    void UseDoorTest()
    {
        if (_frames == 5)
        {
            float bd = float.MaxValue;
            foreach (var d in _facility.Doors)
            {
                float dist = d.GlobalPosition.DistanceTo(_player.GlobalPosition);
                bool want = _give != null ? d.Data.KeyCard > 0 && d.Data.Room?.Template.Name.StartsWith("checkpoint") == true : d.Data.Kind == 0;
                if (dist < bd && want) { bd = dist; _testDoor = d; }
            }
            if (_testDoor == null) return;
            // Blitz door-local (0.35, 0, -0.55), facing the door (+z).
            _player.Teleport(_testDoor.ToGlobal(Units.FromBlitz(0.35f, 0f, -0.55f)), _testDoor.Rotation.Y);
        }
        else if (_frames == 10 && _testDoor != null)
        {
            var target = _interaction.ClosestDoor;
            GD.Print($"usedoor: Door{_testDoor.Data.Index} ({_testDoor.Data.Room?.Template.Name}) open={_testDoor.Open} keycard={_testDoor.Data.KeyCard}; targeted button: " +
                     (target != null ? $"Door{target.Data.Index} #{_interaction.ClosestButtonIndex}" : "none"));
            if (_hold >= 0) _inventory.SelectedItem = _inventory.Slots[_hold];
            _testDoor.Use(_inventory);
            GD.Print($"usedoor: now open={_testDoor.Open}  msg=\"{Messages.Text}\"  linked={_testDoor.LinkedDoor?.Data.Index}");
        }
    }
    /// <summary>CB's menu seed: random letters/digits, 5..15 chars long, per Menu.bb's generator.</summary>
    static string RandomSeed()
    {
        var rng = new System.Random();
        int len = rng.Next(5, 9);
        var chars = new char[len];
        for (int i = 0; i < len; i++) chars[i] = rng.Next(2) == 0 ? (char)('0' + rng.Next(10)) : (char)('a' + rng.Next(26));
        return new string(chars);
    }

    public override void _Process(double delta)
    {
        if (_inMenu)
        {
            // --menu --menushot=<png>: screenshot the menu (optionally on a tab) and quit
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--menushot=")) is { } ms && ++_frames == 90)
            {
                GetViewport().GetTexture().GetImage().SavePng(ms[11..]);
                GetTree().Quit();
            }
            return;
        }
        if (_loading) return;
        if (!GetTree().Paused) _playTime += delta;
        UpdatePermadeath();
        var p = _player.GlobalPosition / Units.BlitzToMeters;
        int gx = Mathf.RoundToInt(p.X / 8f), gy = Mathf.RoundToInt(-p.Z / 8f);
        var here = _facility.PlayerRoom;
        _hud.Text = _hudBase + $"\nroom: {here?.Template.Name ?? "-"} ({gx},{gy})   106: {(Scp106 != null ? (Scp106.State > 0 ? $"under map, {Scp106.State / 70:0}s" : (Scp106.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters).ToString("0.0")) : "-")}   173: {(Scp173 != null ? (Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters).ToString("0.0") : "-")}   button: {(_interaction.ClosestDoor != null ? "Door" + _interaction.ClosestDoor.Data.Index : "-")}   item: {_inventory.ClosestItem?.Data.Name ?? "-"}   {_atmo.Describe()}   {Engine.GetFramesPerSecond()} fps{AnnexHudLine()}";

        _frames++;
        _atmo.FogFar = _player.WearingNightVision > 0 ? 30f : 6f; // CameraFogFar = 30 with goggles on
        if (_useDoorTest) UseDoorTest();
        if (_dblSlot >= 0 && _frames >= 20 && _frames <= 90) DoubleClickTest();
        if (_frames == 4 && (_gotoItem != null || _gotoDoor >= 0)) GotoTest();
        if (_keypadTest != null) KeypadTest();
        if (_frames == _blinkAt) { _player.BlinkTimer = 0; GD.Print($"blink at {_frames}, 173 dist {Scp173?.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.00}"); }
        if (_blinkAt > 0 && _frames == _blinkAt + 40) GD.Print($"after blink: killTimer {_player.KillTimer:0.0} msg \"{_player.DeathMsg}\" 173 dist {Scp173?.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.00}");
        if (_log173 && _frames % 300 == 0 && Scp173 != null)
            GD.Print($"t={_frames / 60}s 173 at {Scp173.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} dist {Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} room {_facility.RoomAt(Scp173.GlobalPosition)?.Template.Name ?? "-"} killTimer {_player.KillTimer:0}");
        if (_teslaTest && _frames == 30)
        {
            var r = _facility.Layout.Rooms.Find(x => x.Template.Name.StartsWith("room2tesla"));
            if (r != null) { var o = r.Objects[5]; _player.Teleport(Units.FromBlitz(o.X, 0.02f, o.Z), Mathf.DegToRad(r.Angle) + (r.Objects[5].Z < r.Objects[6].Z ? 0 : Mathf.Pi)); GD.Print($"tesla: player in {r.Template.Name}#{r.Index}"); }
        }
        if (_teslaTest && _frames > 30 && _frames < 400 && _frames % 2 == 0 && _player.KillTimer >= 0)
        {
            var r = _facility.Layout.Rooms.Find(x => x.Template.Name.StartsWith("room2tesla"))!;
            var to = Units.FromBlitz(r.Objects[2].X, _player.GlobalPosition.Y / Units.BlitzToMeters, r.Objects[2].Z);
            _player.GlobalPosition = _player.GlobalPosition.MoveToward(to, 0.1f);
        }
        if (_teslaTest && _frames % 20 == 0 && _frames > 30 && _frames < 600) GD.Print($"tesla t={_frames}: killTimer {_player.KillTimer:0} msg {_player.DeathMsg}");
        if (_waypointTest && _frames == 10)
        {
            var g = _facility.GetWaypointGraph(GetWorld3D().DirectSpaceState);
            var from = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
            foreach (var name in new[] { "room2closets", "room012", "914", "checkpoint1" })
            {
                var r = _facility.FindRoom(name); if (r == null) continue;
                var path = new ScpcbD.World.Waypoint?[20];
                int st = g.FindPath(from, new Vector3(r.X, 0.5f, r.Z), path, (a, b) => true);
                int n = System.Array.FindAll(path, p => p != null).Length;
                GD.Print($"path start -> {name}: status {st}, {n} points, first {path.FirstOrDefault(p => p != null)?.B}, last {path.LastOrDefault(p => p != null)?.B}");
            }
        }
        if (_pdTest > 0 && _frames == 10) MoveToPocketDimension();
        if (_nearObj >= 0 && _frames == 5 && _facility.PlayerRoom is { } nr && nr.Objects.TryGetValue(_nearObj, out var no))
        {
            // stand 1.5 units from the spawn room's Objects[n], on the room-centre side, facing it
            var o = new Vector3(no.X, no.Y, no.Z); var c = new Vector3(nr.X, no.Y, nr.Z);
            var dir = (c - o); dir.Y = 0; dir = dir.LengthSquared() > 0.01f ? dir.Normalized() : Vector3.Forward;
            var at = o + dir * 1.5f;
            if (_objView is { } ov)
            {
                float ra = Mathf.DegToRad(nr.Angle);
                // Blitz yaw turns +z toward -x
                at = new Vector3(o.X + ov.dx * Mathf.Cos(ra) - ov.dz * Mathf.Sin(ra), _objViewY ?? (o.Y < nr.Y - 2 ? o.Y + 0.05f : nr.Y + 0.05f), o.Z + ov.dx * Mathf.Sin(ra) + ov.dz * Mathf.Cos(ra));
                _player.SetPitch(Mathf.Atan2(o.Y - (at.Y + 0.6f), new Vector2(o.X - at.X, o.Z - at.Z).Length()));
            }
            _player.Teleport(Units.FromBlitz(at.X, at.Y, at.Z), Mathf.Atan2(-(o.X - at.X), o.Z - at.Z));
        }
        if (_intro173 != null) IntroHook();
        if (_infect > 0 && _frames == 5) _player.Infect = _infect;
        if (_frames == 5 && OS.GetCmdlineUserArgs().Contains("--unlockexits")) _events.UnlockExits();
        if (_frames == 5 && OS.GetCmdlineUserArgs().Contains("--remotedoor=off")) DoorNode.RemoteDoorOn = false;
        if (_frames == 5 && OS.GetCmdlineUserArgs().Contains("--nukeoff") && _events.Find("room2nuke") is { } nk) nk.State = 0;
        if (OS.GetCmdlineUserArgs().Contains("--log079") && _frames % 100 == 0 && _events.Find("room079") is { } e79)
            GD.Print($"079 t={_frames}: state {e79.State:0} state2 {e79.State2} remote {DoorNode.RemoteDoorOn} exit1 {_events.Find("exit1")?.State3} gateA {_events.Find("gateaentrance")?.State3}");
        if (_walkTest is { } wt)
        {
            if (_frames == 10) _player.Teleport(Units.FromBlitz(wt.x, _walkY ?? (_facility.PlayerRoom?.Y ?? 0) + 0.05f, wt.z), Mathf.DegToRad(wt.yaw));
            if (_frames >= 20) _player.ForceMove = 1;
            if (_frames % 40 == 0) GD.Print($"walk t={_frames}: at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)}");
        }
        if (_mtfNear && _frames == 10)
        {
            // test: a Nine-Tailed Fox squad 4 units ahead, facing the player
            var at = _player.GlobalPosition + -_player.GlobalBasis.Z.Normalized() * 4f * Units.BlitzToMeters;
            var b = new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters + new Vector3(0, 0.5f, 0);
            ScpcbD.World.Npcs.NpcMtf? lead = null;
            for (int i = 0; i < 3; i++)
            {
                var m = _events.SpawnMtf(b + new Vector3(0.3f * (i - 1), 0, 0));
                m.Yaw = Mathf.RadToDeg(_player.Rotation.Y) + 180;
                if (i == 0) lead = m; else m.Leader = lead;
                var pb = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
                m.State = 1; m.State2 = 70 * 15; m.EnemyX = pb.X; m.EnemyY = pb.Y; m.EnemyZ = pb.Z; m.Reload = 200; m.BlinkTimer = 200;
            }
            WorldState.MtfTimer = 1;
        }
        if (_mtfNear && _frames % 50 == 0)
            foreach (var m in ScpcbD.World.Npcs.NpcMtf.All) GD.Print($"mtf t={_frames}: {(m.Leader == null ? "lead" : "unit")} state {m.State} reload {m.Reload:0} dist {m.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} injuries {_player.Injuries:0.00} kill {_player.KillTimer:0}");
        if (OS.GetCmdlineUserArgs().Contains("--log939") && _frames % 100 == 0)
            foreach (var c in GetChildren()) if (c is ScpcbD.World.Npcs.Npc939 n9) GD.Print($"939 t={_frames}: {n9.Name} state {n9.State} wp {n9.State2} frame {n9.Frame:0} dist {n9.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} y {n9.B.Y:0.0}");
        if (OS.GetCmdlineUserArgs().Contains("--logcp") && _frames == 100)
            foreach (var cn in new[] { "checkpoint1", "checkpoint2" })
                if (_facility.FindRoom(cn) is { } cr) GD.Print($"{cn}: door0 locked {_facility.DoorFor(cr.RoomDoors[0])?.Locked} room2sl state3 {_events.Find("room2sl")?.State3}");
        if (OS.GetCmdlineUserArgs().Contains("--logend") && _frames % 300 == 0 && _events.Find("exit1") is { } exE)
        {
            var heli = string.Join(" ", GetChildren().OfType<ScpcbD.World.Npcs.NpcApache>().Select(a => $"[{a.State} y{a.B.Y:0}]"));
            GD.Print($"end t={_frames}: mtf {string.Join(" ", ScpcbD.World.Npcs.NpcMtf.All.Select(m => $"[{m.State} {m.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0}]"))} exit1 {exE.State:0} s3 {exE.State3:0} ending '{WorldState.SelectedEnding}' boom {WorldState.ExplosionTimer:0} kill {_player.KillTimer:0} endT {WorldState.EndingTimer:0} heli {heli}");
        }
        if (OS.GetCmdlineUserArgs().Contains("--logend") && _frames % 300 == 0 && _events.Find("gatea") is { } ga && _facility.PlayerRoom?.Template.Name == "gatea")
            GD.Print($"gateA t={_frames}: s {ga.State:0} s2 {ga.State2:0} s3 {ga.State3:0} 106 {(Scp106 != null ? $"{Scp106.State:0.0} at {Scp106.B}" : "-")} mtf {string.Join(" ", ScpcbD.World.Npcs.NpcMtf.All.Select(m => $"[{m.State} {m.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0}]"))} ending '{WorldState.SelectedEnding}' kill {_player.KillTimer:0} flash {WorldState.LightFlash:0.0}");
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--femurtest")) is { } ft && _frames > 10)
        {
            string st = _events.FemurTest(ft.EndsWith("=fail"), ft.EndsWith("=talk"));
            if (_frames % 300 == 0) GD.Print($"t={_frames}: {st}");
        }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--914test=")) is { } t914 && (_frames == 20 || _frames % 300 == 0))
            GD.Print($"t={_frames}: {_events.Test914(t914[10..], _frames)}");
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--294test=")) is { } t294 && _frames == 30)
        {
            foreach (var q in new[] { "coffee", "cup of tea", "a cup of water", "vod", "zzzqq", "nothing", "blood" })
            {
                var sec = Scp294.Find(Scp294.Strip(q));
                GD.Print($"294 '{q}' -> {(sec == null ? "OUT OF RANGE" : sec.Name + " color " + sec.Get("color") + " msg '" + sec.Get("message") + "'")}");
            }
            bool emptied = Drinks.Drink(_player, "Cup of " + t294[10..], 0);
            GD.Print($"294 drank {t294[10..]}: emptied {emptied} msg '{Messages.Text}' injuries {_player.Injuries:0.00} vomit {Drinks.VomitTimer} death {Drinks.DeathTimer} stamina effect {_player.StaminaEffect}");
        }
        if (OS.GetCmdlineUserArgs().Contains("--log008") && _frames % 70 == 0 && GetParent().FindChild("SCP-008-1", true, false) is ScpcbD.World.Npcs.Npc008 n008)
            GD.Print($"008 t={_frames}: state {n008.State} frame {n008.Frame:0} at {n008.B} player {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} injuries {_player.Injuries:0.00} infect {_player.Infect:0.0}");
        if (OS.GetCmdlineUserArgs().Contains("--1162test") && _frames > 30 && _frames % 140 == 0)
        {
            ScpcbD.Game.Events.EventSystem.Force1162Grab = true;
            var near = string.Join(", ", _facility.Items.Where(i => !i.Data.Picked && _facility.PlayerRoom?.Template.Name == "room1162" && new Vector2(i.Data.X - _facility.PlayerRoom.X, i.Data.Z - _facility.PlayerRoom.Z).Length() < 6).Select(i => i.Data.Name));
            GD.Print($"1162 t={_frames}: room {_facility.PlayerRoom?.Template.Name} d0 {(_facility.PlayerRoom != null && _facility.PlayerRoom.Objects.TryGetValue(0, out var o1162) ? (_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1) + new Vector3(0, 0.3f, 0)).DistanceTo(new Vector3(o1162.X, o1162.Y, o1162.Z)) : -1):0.00} inv [{string.Join(", ", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.Name))}] injuries {_player.Injuries:0.0} room items [{near}] msg '{Messages.Text}'");
        }
        if (OS.GetCmdlineUserArgs().Contains("--loggw") && _frames == 35)
            GD.Print($"gw rooms: {string.Join(", ", _facility.Layout.Rooms.Where(r => r.Template.Name.Contains("gw")).Select(r => r.Template.Name))} player in {_facility.PlayerRoom?.Template.Name}");
        if (OS.GetCmdlineUserArgs().Contains("--loggw") && _frames % 70 == 0 && _events.Find("room_gw") is { } egw)
            GD.Print($"gw t={_frames}: room {egw.Room.Template.Name} s {egw.State} s2 {egw.State2} s3 {egw.State3} doors {_facility.DoorFor(egw.Room.RoomDoors[0])?.Open}/{_facility.DoorFor(egw.Room.RoomDoors[1])?.Open}");
        if (OS.GetCmdlineUserArgs().Contains("--nv"))
        {
            _player.WearingNightVision = 1;
            foreach (var it in _inventory.Slots) if (it?.Data.Template.TempName == "nvgoggles") it.Data.State = 1000;
        }
        if (OS.GetCmdlineUserArgs().Contains("--tired")) _player.Stamina = 0;
        if (OS.GetCmdlineUserArgs().Contains("--log966") && _frames % 140 == 0)
            foreach (var n966 in ScpcbD.World.Npcs.Npc966.All)
                GD.Print($"966 t={_frames}: state {n966.State} frame {n966.Frame:0} s3 {n966.State3:0} at {n966.B} dist {n966.B.DistanceTo(_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)):0.0} stamina {_player.Stamina:0} injuries {_player.Injuries:0.00} msg '{Messages.Text}'");
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--035lever=")) is { } l035 && _facility.FindRoom("room035") is { } r035)
        {
            var parts = l035[11..].Split('@');   // lever key @ frame, e.g. 13@300
            if (_frames == int.Parse(parts[1]) && _facility.LeverByObj.TryGetValue((r035, int.Parse(parts[0])), out var lv)) lv.Pitch = 80;
        }
        if (OS.GetCmdlineUserArgs().Contains("--log035") && _frames % 140 == 0 && _events.Find("room035") is { } e035)
            GD.Print($"035 t={_frames}: s {e035.State:0.0} s2 {e035.State2:0.00} s3 {e035.State3:0.0} sanity {_player.Sanity:0} injuries {_player.Injuries:0.00} room {_facility.PlayerRoom?.Template.Name}");
        if (OS.GetCmdlineUserArgs().Contains("--1123test") && _events.Find("room1123") is { } e1123)
        {
            if (_frames == 30) ScpcbD.Player.Inventory.Touch1123?.Invoke();
            // walk the memory through: run from the room, open the door, the attic door
            if (e1123.State == 2 && e1123.State2 > 1100) _player.Teleport(_player.GlobalPosition + new Vector3(2 * Units.BlitzToMeters, 0, 0), _player.Rotation.Y);
            if (e1123.State == 3 && _facility.DoorFor(e1123.Room.RoomDoors[0]) is { } d1123) d1123.Open = true;
            if (e1123.State == 4 && _frames % 200 == 0) ScpcbD.Game.Events.EventSystem.Force1123Click = true;
            if (_frames % 140 == 0) GD.Print($"1123 t={_frames}: s {e1123.State} s2 {e1123.State2:0} injuries {_player.Injuries:0.0} blood {_player.Bloodloss:0} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} kill {_player.KillTimer:0}");
        }
        if (OS.GetCmdlineUserArgs().Contains("--logcoffin") && _frames % 140 == 0)
            GD.Print($"895 t={_frames}: dist {ScpcbD.Game.Events.EventSystem.CoffinDistance:0.00} sanity {_player.Sanity:0} vomit {Drinks.VomitTimer:0.0} nvtex {GameHud.NvTexture ?? "-"} yaw {_player.YawDeg:0} pitch {_player.PitchDeg:0} kill {_player.KillTimer:0}");
        if (OS.GetCmdlineUserArgs().Contains("--970loop") && _events.Find("room2storage") is { } e970 && _facility.PlayerRoom == e970.Room)
        {
            var r970 = e970.Room;
            if (_frames % 40 == 10) for (int i = 1; i <= 4; i++) if (_facility.DoorFor(r970.RoomDoors[i]) is { } d970) { d970.Locked = false; d970.Open = true; }
            if (_frames % 40 == 20)
            {
                var w = ScpcbD.Sim.Map.MapGenerator.RotY(new System.Numerics.Vector3(740, 0, 0) * (8f / 2048f), r970.Angle);
                _player.Teleport(Units.FromBlitz(r970.X + w.X, _player.GlobalPosition.Y / Units.BlitzToMeters, r970.Z + w.Z), _player.Rotation.Y);
            }
            if (_frames % 280 == 0) GD.Print($"970 t={_frames}: loops {e970.State} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} room {r970.X},{r970.Z} injuries {_player.Injuries:0.0} inv [{string.Join(", ", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.Name))}]");
        }
        if (OS.GetCmdlineUserArgs().Contains("--860test") && _events.Find("room860") is { } e860)
        {
            if (_frames == 40) ScpcbD.Game.Events.EventSystem.Force860 = true;
            if (OS.GetCmdlineUserArgs().Contains("--860chase") && _frames == 300 && GetParent().FindChild("SCP-860-2", true, false) is ScpcbD.World.Npcs.Npc860 c860) { c860.State = 2; c860.PlaceAt(new Vector3(0, -110, 0)); }
            if (_frames % 210 == 0 && GetParent().FindChild("SCP-860-2", true, false) is ScpcbD.World.Npcs.Npc860 n860)
                GD.Print($"860 t={_frames}: event {e860.State} door {e860.State2} timer {e860.State3:0} monster {n860.State}/{n860.State2} at {n860.B} player {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} kill {_player.KillTimer:0}");
        }
        if (OS.GetCmdlineUserArgs().Contains("--tunneltest") && _events.Find("room2tunnel") is { } etn)
        {
            if (_frames == 60 && etn.Room.Objects.TryGetValue(0, out var t0))
            {
                GD.Print($"tunnel ends: {t0} / {(etn.Room.Objects.TryGetValue(1, out var t1) ? t1.ToString() : "-")} cabins {(etn.Room.Objects.ContainsKey(3) ? "3" : "")}{(etn.Room.Objects.ContainsKey(5) ? "5" : "")} doors {etn.Room.RoomDoors[1] != null}/{etn.Room.RoomDoors[3] != null}");
                var c = etn.Room.Objects.TryGetValue(3, out var c3) ? c3 : t0;
                _player.Teleport(Units.FromBlitz(t0.X, t0.Y + 0.1f, t0.Z), _player.Rotation.Y);
            }
            if (_frames % 140 == 0) GD.Print($"tunnel t={_frames}: room {_facility.PlayerRoom?.Template.Name} state {etn.State} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} 966s {ScpcbD.World.Npcs.Npc966.All.Count} kill {_player.KillTimer:0}");
        }
        if (OS.GetCmdlineUserArgs().Contains("--1499test"))
        {
            if (_frames == 30) { _player.Wearing1499 = 1; ScpcbD.Player.Inventory.Toggle1499?.Invoke(1); }
            if (OS.GetCmdlineUserArgs().Contains("--1499court") && _frames == 60) { _player.YawDeg = -90; }
            if (OS.GetCmdlineUserArgs().Contains("--1499walk") && _frames > 60) { _player.YawDeg = 90; _player.ForceMove = 1; ScpcbD.World.Npcs.Npc1499.All.ForEach(n => n.QueueFree()); }
            if (_frames % 140 == 0 && _events.Find("dimension1499") is { } e1499)
                GD.Print($"1499 t={_frames}: room {_facility.PlayerRoom?.Template.Name} state {e1499.State} s3 {e1499.State3:0} npcs {ScpcbD.World.Npcs.Npc1499.All.Count} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} injuries {_player.Injuries:0.0} kill {_player.KillTimer:0}");
            if (OS.GetCmdlineUserArgs().Contains("--1499off") && _frames == 600) { _player.Wearing1499 = 0; }
            if (_frames is 40 or 60 or 100)
            {
                var pp = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
                GD.Print($"1499 t={_frames} npcs: " + string.Join(" ", ScpcbD.World.Npcs.Npc1499.All.Select(n => $"[{n.Id} r{n.PrevState} s{n.State}/{n.State2:0} d{n.B.DistanceTo(pp):0.0} y{n.B.Y:0.0}]")));
            }
        }
        if (OS.GetCmdlineUserArgs().Contains("--513test"))
        {
            if (_frames == 30) ScpcbD.Player.Inventory.Ring513?.Invoke();
            if (_frames % 280 == 0 && ScpcbD.World.Npcs.Npc5131.Current is { } n513)
                GD.Print($"513 t={_frames}: idle {n513.Idle} state {n513.State} timer {n513.State2:0} at {n513.B} dist {n513.B.DistanceTo(_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)):0.0}");
        }
        if (OS.GetCmdlineUserArgs().Contains("--logintro") && _frames % 140 == 0 && _events.Find("173") is { } ein)
        {
            foreach (var lf in _facility.Items.Where(i => i.Data.Name.StartsWith("Class D Orientation")))
            {
                var cam = _player.Camera; float kk = Units.BlitzToMeters;
                var tgt = lf.GlobalPosition + new Vector3(0, 0.03f * kk, 0);
                var hit = cam.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(cam.GlobalPosition, tgt, ItemNode.MapMask));
                GD.Print($"leaf check: dist {cam.GlobalPosition.DistanceTo(lf.GlobalPosition) / kk:0.00} frustum {cam.IsPositionInFrustum(lf.GlobalPosition)} hit {(hit.Count > 0 ? (((Vector3)hit["position"]).DistanceTo(tgt) / kk).ToString("0.000") + " " + ((Node)hit["collider"].AsGodotObject()).GetPath() : "none")} cam {cam.GlobalPosition / kk}");
            }
            GD.Print($"leaflet: {string.Join(" ", _facility.Items.Where(i => i.Data.Name.Contains("Leaflet")).Select(i => $"{i.Data.Name} at ({i.Data.X:0.00},{i.Data.Y:0.00},{i.Data.Z:0.00}) node {i.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} picked {i.Data.Picked} inWorldList {_inventory.WorldItems.Contains(i)}"))} closest {_inventory.ClosestItem?.Data.Name ?? "-"}");
            GD.Print($"intro fps {Engine.GetFramesPerSecond()} draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} prims {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} phys {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0}ms t={_frames}: r ({ein.Room.X},{ein.Room.Z}) ulgrin {_events.IntroGuard?.B} st {_events.IntroGuard?.State} room {_facility.PlayerRoom?.Template.Name} s {ein.State:0} s2 {ein.State2} s3 {ein.State3:0.0} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} yaw {_player.YawDeg:0} pitch {_player.PitchDeg:0} kill {_player.KillTimer:0} msg '{Messages.Text}'");
        }
        if (OS.GetCmdlineUserArgs().Contains("--introauto") && _events.Find("173") is { } eia && eia.State2 == 0)
        {
            const float rs = 8f / 2048f;
            var rIntro = eia.Room;
            var me = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
            void Put(float x, float z) => _player.Teleport(Units.FromBlitz(x, 0.05f, z), _player.Rotation.Y);
            if (eia.State3 >= 15 && eia.State3 < 40 && _facility.Items.FirstOrDefault(i => i.Data.Name == "Class D Orientation Leaflet" && !i.Data.Picked) is { } leaf) _inventory.PickItem(leaf);
            else if (eia.State3 >= 40 && eia.State3 < 170 && _inventory.Slots[0] != null) _inventory.SelectedItem = _inventory.Slots[0];
            else if (eia.State3 >= 170 && eia.State3 < 905 && _frames % 35 == 0 && _events.IntroGuard is { } ug)
            {
                _inventory.SelectedItem = null;
                if (eia.State3 < 700)
                {
                    // out of the cell, just past Ulgrin
                    var cell = new Vector3(rIntro.X - 4096 * rs, 0, rIntro.Z + 192 * rs);
                    var o = new Vector3(ug.B.X - cell.X, 0, ug.B.Z - cell.Z).Normalized() * 1.0f;
                    if (new Vector2(me.X - cell.X, me.Z - cell.Z).Length() < 2) Put(ug.B.X + o.X, ug.B.Z + o.Z);
                }
                else
                {
                    // trail behind him as he walks
                    float ya = Mathf.DegToRad(ug.Yaw);
                    var behind = new Vector3(ug.B.X + Mathf.Sin(ya) * 1.4f, 0, ug.B.Z - Mathf.Cos(ya) * 1.4f);
                    if (new Vector2(me.X - ug.B.X, me.Z - ug.B.Z).Length() > 2.2f) Put(behind.X, behind.Z);
                }
            }
            else if (eia.State3 >= 900 && eia.State3 <= 905 && _frames % 70 == 0) ScpcbD.Game.Events.EventSystem.ForceIntroClick = true;
            else if (eia.State3 >= 910 && _frames % 70 == 0) Put(rIntro.X, rIntro.Z + 1.5f);
            else if (eia.State3 == 0 && eia.State > 300 && eia.State < 10000 && _frames % 70 == 0) Put(rIntro.X + 600 * rs, rIntro.Z + 700 * rs);
            else if (eia.State > 14300 && eia.State < 20000 && _frames % 70 == 0) Put(rIntro.X + 300 * rs, rIntro.Z + 700 * rs);
            if (eia.State > 14130 && eia.State < 30000) _player.BlinkTimer = _player.BlinkFreq; // keep watching SCP-173
        }
        if (ScpcbD.Game.Events.EventSystem.Profile && _frames % 280 == 0)
        {
            GD.Print($"prof t={_frames}: " + string.Join(", ", ScpcbD.Game.Events.EventSystem.ProfileTimes.OrderByDescending(kv => kv.Value).Take(4).Select(kv => $"{kv.Key} {kv.Value:0}ms")) + "; bodies " + string.Join(" ", GetParent().FindChildren("*", "CharacterBody3D", true, false).Cast<Node3D>().Select(b => $"{b.Name}:{b.GlobalPosition.Y / Units.BlitzToMeters:0.0}")));
            ScpcbD.Game.Events.EventSystem.ProfileTimes.Clear();
            GD.Print($"prof nodes t={_frames}: " + string.Join(", ", ScpcbD.Core.Prof.Times.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value:0}ms")));
            ScpcbD.Core.Prof.Times.Clear();
        }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--walkyaw=")) is { } wy && _frames > 90)
        {
            _player.YawDeg = float.Parse(wy[10..], System.Globalization.CultureInfo.InvariantCulture); _player.ForceMove = 1;
            if (_frames % 70 == 0)
            {
                var from = _player.GlobalPosition + new Vector3(0, 0.1f * Units.BlitzToMeters, 0);
                var fwd = -_player.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
                var hit = _player.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, from + fwd * 0.6f * Units.BlitzToMeters, 1, new Godot.Collections.Array<Rid> { _player.GetRid() }));
                GD.Print($"walk t={_frames}: at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} room {_facility.PlayerRoom?.Template.Name} slide {string.Join(" / ", Enumerable.Range(0, _player.GetSlideCollisionCount()).Select(i => ((Node)_player.GetSlideCollision(i).GetCollider()).Name + " n" + _player.GetSlideCollision(i).GetNormal().ToString("0.00") + " at " + (_player.GetSlideCollision(i).GetPosition() / Units.BlitzToMeters * new Vector3(1, 1, -1)).ToString("0.00")))} vel {_player.Velocity.ToString("0.00")} real {_player.GetRealVelocity().ToString("0.00")} wall {_player.IsOnWall()} ceil {_player.IsOnCeiling()} normals {string.Join(";", Enumerable.Range(0, _player.GetSlideCollisionCount()).Select(i => _player.GetSlideCollision(i).GetNormal()).Where(nn => nn.Y < 0.9f).Select(nn => nn.ToString("0.00")))} ahead {(hit.Count > 0 ? ((Node)hit["collider"].AsGodotObject()).GetPath() + " " + (hit["position"].AsVector3() / Units.BlitzToMeters * new Vector3(1, 1, -1)) : "-")}");
            }
        }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--peek=")) is { } pk && _frames == 120)
        {
            var v = pk[7..].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            _player.Noclip = true;
            _player.Teleport(Units.FromBlitz(v[0], v[1], v[2]), Mathf.DegToRad(v[3]));
            if (v.Length > 4) _player.PitchDeg = v[4];
            if (v.Length > 5) { _atmo.Camera = null; _atmo.Environment.FogEnabled = false; _player.Camera.Far = 300; }
        }
        if (OS.GetCmdlineUserArgs().Contains("--cliptest") && _frames == 60)
        {
            string Names(ItemNode?[] a) => string.Join(", ", a.Where(x => x != null).Select(x => x!.Data.Name));
            var clip = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "clipboard");
            var wal = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "wallet");
            var doc = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "paper");
            var key = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "key1");
            GD.Print($"clip before: inv [{Names(_inventory.Slots)}] clipSlots {clip?.Data.InvSlots} walletSlots {wal?.Data.InvSlots}");
            if (clip != null && doc != null) { _inventory.Combine(doc, clip); GD.Print($"clip: '{Messages.Text}' inv [{Names(_inventory.Slots)}]"); }
            if (wal != null && key != null) { _inventory.Combine(key, wal); GD.Print($"wallet: '{Messages.Text}'"); }
            if (clip != null) { _inventory.OpenContainer(clip); GD.Print($"clipboard holds [{Names(_inventory.OtherSlots)}]"); var d = _inventory.OtherSlots.FirstOrDefault(x => x != null); if (d != null) { _inventory.DropFromContainer(d); _inventory.CloseContainer(); GD.Print($"dropped {d.Data.Name}: picked {d.Data.Picked} visible {d.Visible} clip empty img {clip.Data.UseInvImg2}"); } }
            if (wal != null) { _inventory.OpenContainer(wal); GD.Print($"wallet holds [{Names(_inventory.OtherSlots)}]"); _inventory.CloseContainer(); }
            _inventory.ToggleInventory(); _inventory.ToggleInventory();
        }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--usetest=")) is { } ut)
        {
            var order = ut[10..].Split(',');
            int step = (_frames - 60) / 120;
            if (_frames >= 60 && (_frames - 60) % 120 == 0 && step < order.Length)
            {
                var it = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == order[step]);
                if (it != null) { _inventory.SelectedItem = it; _inventory.OnUsed(); }
                GD.Print($"use {order[step]}: found {it != null} msg '{Messages.Text}'");
            }
            if (_frames % 120 == 100)
                GD.Print($"state t={_frames}: 714 {_player.Wearing714} 427 {_player.Scp427Using}/{_player.Scp427Timer:0} 1025 [{string.Join(",", _player.Scp1025State.Select(v => v.ToString("0.0")))}] heal {_player.HealTimer:0.0} stamina {_player.Stamina:0} injuries {_player.Injuries:0.00} msg '{Messages.Text}'");
        }
        if (OS.GetCmdlineUserArgs().Contains("--blurtest") && _frames > 60) { Drinks.BlurTimer = 900; _player.YawDeg += 1.5f; if (_frames % 60 == 0) GD.Print($"blur {BlurFx.BlurVolume:0.00} fps {Engine.GetFramesPerSecond()}"); }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--screentest")) is { } stt && _screens != null)
        {
            // stand 0.7 in front of the n-th readable screen (toward its room's centre), look at it, click
            int nth = stt.Length > 13 ? int.Parse(stt[13..]) : 0;
            if (_frames == 60)
            {
                var all = _facility.RoomNodes.SelectMany(kv => kv.Value.GetNodeOrNull("Entities")?.GetChildren().OfType<Marker3D>()
                    .Where(m => (string)m.GetMeta("kind", "") == "screen" && (string)m.GetMeta("path", "") != "" && m.Position != Vector3.Zero)
                    .Select(m => (kv.Key, m)) ?? Enumerable.Empty<(ScpcbD.Sim.Map.RoomInstance, Marker3D)>()).ToList();
                GD.Print($"screens: {all.Count}: " + string.Join(", ", all.Select(x => $"{x.Item1.Template.Name}:{x.m.GetMeta("path")}")));
                var (room, mk) = all[nth % all.Count];
                var at = mk.GlobalPosition;
                var c = _facility.RoomNodes[room].GlobalPosition;
                var dir = new Vector3(c.X - at.X, 0, c.Z - at.Z).Normalized();
                // the first of eight directions with a clear line from the screen
                for (int k = 0; k < 8; k++)
                {
                    var tryDir = new Vector3(Mathf.Cos(k * Mathf.Pi / 4), 0, Mathf.Sin(k * Mathf.Pi / 4));
                    var tp = at + tryDir * 0.7f * Units.BlitzToMeters;
                    if (GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at, tp, 1)).Count == 0) { dir = tryDir; break; }
                }
                var stand = at + dir * 0.7f * Units.BlitzToMeters;
                var down = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(stand, stand + Vector3.Down * 3 * Units.BlitzToMeters, 1));
                if (down.Count > 0) stand.Y = ((Vector3)down["position"]).Y;
                _player.Teleport(stand, Mathf.Atan2(dir.X, dir.Z));
                _facility.PlayerRoom = room;
            }
            if (_frames == 75)
            {
                var cam = _player.Camera.GlobalPosition;
                var target = _facility.RoomNodes.SelectMany(kv => kv.Value.GetNodeOrNull("Entities")?.GetChildren().OfType<Marker3D>().Where(m => (string)m.GetMeta("kind", "") == "screen" && (string)m.GetMeta("path", "") != "" && m.Position != Vector3.Zero) ?? Enumerable.Empty<Marker3D>()).OrderBy(m => m.GlobalPosition.DistanceTo(cam)).First().GlobalPosition;
                var to = target - cam;
                _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
                _player.PitchDeg = -Mathf.RadToDeg(Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()));
            }
            if (_frames == 90) { GD.Print($"screen aimed {_screens.Aimed}"); _screens.Activate(); GD.Print($"screen open {_screens.Open}"); }
        }
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--savetest=")) is { } stn)
        {
            // pick up the nearest items, open a door, walk a bit, then save and print what was saved
            if (_frames == 100)
            {
                foreach (var it in _facility.Items.Where(i => !i.Data.Picked && i.Visible).OrderBy(i => i.GlobalPosition.DistanceTo(_player.GlobalPosition)).Take(2).ToList()) _inventory.PickItem(it);
                var dn = _facility.Doors.OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).First(d => !d.Open && !d.Locked);
                dn.Use(null, false);
                _player.Injuries = 1.5f; _player.Bloodloss = 20; Drinks.BlurTimer = 300; WorldState.MtfTimer = 123;
            }
            if (_frames == 300)
            {
                GameSettings.LaunchName = stn[11..];
                SaveGame();
                GD.Print($"saved: {SaveTestSummary()}");
            }
        }
        if (OS.GetCmdlineUserArgs().Any(a => a.StartsWith("--loadsave=")) && _frames == 100) GD.Print($"loaded: {SaveTestSummary()}");
        if (OS.GetCmdlineUserArgs().Contains("--096elevator")) _events.Test096Elevator(_frames);
        if (OS.GetCmdlineUserArgs().Contains("--decaltest"))
        {
            // SCP-106's corrosion at tunnel106's rate, 1.5 in front of the player
            if (_frames == 60)
            {
                var f = -_player.GlobalBasis.Z; f.Y = 0; f = f.Normalized();
                var at = (_player.GlobalPosition + f * 1.5f * Units.BlitzToMeters) / Units.BlitzToMeters;
                _testDecal = Decals.Spawn(_facility, 0, new Vector3(at.X, 0.01f, -at.Z), 90, 0, 0, 0.05f, 0.8f)?.Grow(0.01f);
                _player.PitchDeg = 40;
            }
            if (_frames % 30 == 0 && _testDecal != null && IsInstanceValid(_testDecal))
                GD.Print($"decal t={_frames}: size {_testDecal.Size:0.000} stains {_facility.GetChildren().OfType<CbDecal>().Count()}");
        }
        if (OS.GetCmdlineUserArgs().Contains("--logbodies") && _frames % 100 == 0)
            foreach (var h in GetParent().FindChildren("*", "", true, false).OfType<ScpcbD.World.Npcs.NpcHuman>())
                GD.Print($"body t={_frames} {h.Name} {h.Type} frame {h.Frame:0} state {h.State} at {h.B.ToString("0.00")} floor {h.IsOnFloor()} grav {h.Gravity}");
        if (OS.GetCmdlineUserArgs().Contains("--173blink") && Scp173 != null && _frames > 60)
        {
            if (_frames % 150 == 0) _player.BlinkTimer = 0; // press blink
            var d = Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters;
            if (_frames % 5 == 0 && _player.BlinkTimer < 0 && _player.BlinkTimer > -25 || _frames % 15 == 0)
                GD.Print($"173 t={_frames}: dist {d:0.00} blink {_player.BlinkTimer:0.0} idle {Scp173.Idle} inview {Scp173.ModelInView()} kill {_player.KillTimer:0} sight [{Scp173.SightBlocker()}] hits [{string.Join(" / ", Enumerable.Range(0, Scp173.GetSlideCollisionCount()).Select(i => ((Node)Scp173.GetSlideCollision(i).GetCollider()).GetPath().ToString().Split('/').Last() + " n" + Scp173.GetSlideCollision(i).GetNormal().ToString("0.00") + " @" + (Scp173.GetSlideCollision(i).GetPosition() / Units.BlitzToMeters * new Vector3(1, 1, -1)).ToString("0.00")))}] 173at {Scp173.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} pl {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)}");
        }
        if (OS.GetCmdlineUserArgs().Contains("--294panel") && _frames == 30) { if (Scp294Ui.Instance is { } u) { u.Tray = Vector3.Zero; u.Show294(); } }
        if (OS.GetCmdlineUserArgs().Contains("--log066") && _frames % 140 == 0 && GetParent().FindChild("SCP-066", true, false) is ScpcbD.World.Npcs.Npc066 n066)
            GD.Print($"066 t={_frames}: state {n066.State} frame {n066.Frame:0} at {n066.B} player {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} doors/lights shake {_player.CameraShake:0.0}");
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--crouchat=")) is { } ca && _frames == int.Parse(ca[11..])) _player.Crouch = true;
        if (_pdArea != null && _frames % 100 == 0 && _frames > 20)
            GD.Print($"pd t={_frames}: room {_facility.PlayerRoom?.Template.Name} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} injuries {_player.Injuries:0.00} kill {_player.KillTimer:0}");
        if (OS.GetCmdlineUserArgs().Contains("--log012") && _frames % 300 == 0 && _events.Find("room012") is { } e12)
            GD.Print($"012 t={_frames}: s {e12.State:0.0} s3 {e12.State3:0} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} injuries {_player.Injuries:0.00} kill {_player.KillTimer:0} msg '{Messages.Text}'");
        if (OS.GetCmdlineUserArgs().Contains("--log205") && _frames % 300 == 0 && _events.Find("room205") is { } e205)
            GD.Print($"205 t={_frames}: s {e205.State:0} s2 {e205.State2:0} injuries {_player.Injuries:0.00} kill {_player.KillTimer:0}");
        if (OS.GetCmdlineUserArgs().Contains("--open205") && _frames == 15 && _facility.FindRoom("room205") is { } r205) { var d205 = _facility.DoorFor(r205.RoomDoors[1]); if (d205 != null) d205.Open = true; }
        if (_049near && _frames == 10)
        {
            // test: SCP-049 hunting, 4 units ahead
            var at = _player.GlobalPosition + -_player.GlobalBasis.Z.Normalized() * 4f * Units.BlitzToMeters;
            var n = _events.Spawn049Public(new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters + new Vector3(0, 0.5f, 0));
            n.State = 2; n.Yaw = Mathf.RadToDeg(_player.Rotation.Y) + 180;
            if (OS.GetCmdlineUserArgs().Contains("--zombie")) { n.Idle = 70 * 60; var z = _events.SpawnZombiePublic(new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters + new Vector3(0, 0.5f, 0)); z.State = 2; z.Yaw = n.Yaw; }
        }
        if ((_049near || OS.GetCmdlineUserArgs().Contains("--log049")) && _frames % 50 == 0 && _events.Scp049 is { } s49) GD.Print($"049 t={_frames}: state {s49.State} frame {s49.Frame:0} dist {s49.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} path {s49.PathStatus} kill {_player.KillTimer:0} at {s49.B} wp {s49.CurrentWaypoint} loc {s49.PathLocation} s3 {s49.State3}");
        if (_ride is { } rd && _facility.PlayerRoom is { } rr)
        {
            if (_frames == 10 && rr.Objects.TryGetValue(rd.obj, out var co)) _player.Teleport(Units.FromBlitz(co.X, co.Y - rr.Y > 0.5f ? co.Y - 0.9f : co.Y + 0.05f, co.Z), _player.Rotation.Y);
            if (_frames == 40) _facility.DoorFor(rr.RoomDoors[rd.door])?.Use(null, false);
            if (_frames % 100 == 0) GD.Print($"ride t={_frames}: y={_player.GlobalPosition.Y / Units.BlitzToMeters:0.00} room {_facility.PlayerRoom?.Template.Name}");
        }
        if (_infect > 0 && _frames % 100 == 0) GD.Print($"infect t={_frames}: {_player.Infect:0.00} room {_facility.PlayerRoom?.Template.Name} kill {_player.KillTimer:0}");
        if (_frames % 200 == 0 && _events.Scp096 != null && (_096near || _facility.PlayerRoom?.Template.Name == "room2servers")) GD.Print($"096 t={_frames}: state {_events.Scp096.State} frame {_events.Scp096.Frame:0} dist {_events.Scp096.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} killTimer {_player.KillTimer:0}");
        if (_096near && _frames == 10)
        {
            // test: SCP-096 sitting 2 m ahead, facing the player
            var n96 = new ScpcbD.World.Npcs.Npc096 { Name = "SCP-096", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(n96);
            var at = _player.GlobalPosition + -_player.GlobalBasis.Z.Normalized() * 2.5f;
            n96.PlaceAt(at / Units.BlitzToMeters * new Vector3(1, 1, -1) + new Vector3(0, 0.3f, 0));
            n96.Yaw = Mathf.RadToDeg(_player.Rotation.Y) + 180;
            _events.Scp096 = n96;
        }
        if (_pdArea != null && _frames == 20)
        {
            var pd = _facility.FindRoom("pocketdimension")!;
            const float RS = 8f / 2048f;
            var o8 = pd.Objects[8]; var o12 = pd.Objects[12];
            var ev = _facility.Init.Events.Find(x => x.Name == "pocketdimension")!;
            switch (_pdArea)
            {
                case "throne": ev.State2 = 1; _player.Teleport(Units.FromBlitz(o8.X, 0.2f, o8.Z), 0); break;
                case "exit": ev.State2 = 1; _player.Teleport(Units.FromBlitz(o8.X - 400 * RS, -304 * RS - 0.3f, o8.Z), 0); break;
                case "pillar": ev.State2 = 15; _player.Teleport(Units.FromBlitz(o12.X, 0.3f, o12.Z), 0); break;
                case "eyes": ev.State2 = 1; _player.Teleport(Units.FromBlitz(o8.X, 0.2f, o8.Z - 2848 * RS + 4f), 0); break;
                case "trench": ev.State2 = 1; _player.Teleport(Units.FromBlitz(o8.X - 1344 * RS, 2944 * RS - 0.3f, o8.Z - 1184 * RS), 0); break;
            }
        }
        if (_pdTest == 2 && _frames > 30 && _frames % 120 == 0 && _player.KillTimer >= 0)
        {
            var pd = _facility.FindRoom("pocketdimension")!;
            var b = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
            GD.Print($"pdwalk t={_frames}: room {_facility.PlayerRoom?.Template.Name} at {b:F1}");
            if (_facility.PlayerRoom == pd) _player.Teleport(Units.FromBlitz(pd.X + 7f, 0.2f, pd.Z), 0); // step out of the hub ring
        }
        if (_106now && _frames == 20) _player.GlobalPosition += _player.GlobalBasis.Z.Normalized() * 1.5f; // step back to watch it rise
        if (_frames == 3 && _look != 0) _player.SetPitch(Mathf.DegToRad(_look));
        if (_pickTest && _frames == 120)
        {
            var c = _inventory.ClosestItem;
            GD.Print($"pick: closest = {c?.Data.Name ?? "-"}");
            if (c != null) { _inventory.PickItem(c); GD.Print($"pick: slot0 = {_inventory.Slots[0]?.Data.Name ?? "-"}, visible={c.Visible}"); }
        }
        if (_frames == 15)
        {
            if (_openInv) _inventory.ToggleInventory();
            else if (_hold >= 0 && _inventory.Slots[_hold] != null) { _inventory.SelectedItem = _inventory.Slots[_hold]; _inventory.OnUsed(); }
            GD.Print($"items: {_facility.Items.Count} in world, closest: {_inventory.ClosestItem?.Data.Name ?? "-"}");
        }
        if (_screenshot != null && _frames == _shotFrame)
        {
            GD.Print($"fps at frame {_frames}: {Engine.GetFramesPerSecond()}  draw calls: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}  " +
                     $"objects: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame)}");
            try
            {
                var img = GetViewport().GetTexture().GetImage();
                var abs = ProjectSettings.GlobalizePath(_screenshot);
                var dir = System.IO.Path.GetDirectoryName(abs);
                if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
                img.SavePng(abs);
                GD.Print($"Screenshot saved: {abs}");
            }
            catch (System.Exception ex) { GD.PrintErr(ex.ToString()); }
            finally { GetTree().Quit(); }
        }
    }
}
