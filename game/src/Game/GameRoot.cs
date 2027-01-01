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
    static readonly bool LookCheck = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--lookcheck") >= 0;
    Facility _facility = null!;
    PlayerController _player = null!;
    CbAtmosphere _atmo = null!;
    Label _hud = null!;
    string? _screenshot;
    int _frames;
    bool _dumpAfterLoad;

    bool _inMenu;
    PauseMenu? _pause;

    /// <summary>The window's close button: the same fast exit as QUIT (Keter saves as it does from the pause menu).</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusIn) ScpcbD.Core.GameSettings.SetFocused(true);
        if (what == NotificationApplicationFocusOut) ScpcbD.Core.GameSettings.SetFocused(false);
        if (what != NotificationWMCloseRequest) return;
        if (_player != null && IsInstanceValid(_player) && !_inMenu) OnQuit();
        ScpcbD.Core.FastExit.Quit(GetTree());
    }

    static bool _routed;
    static readonly bool BodyLog = System.Environment.GetEnvironmentVariable("BODYLOG") == "1";

    public override void _Ready()
    {
        if (CmdArgs.All.Contains("--fill-textures")) { GetTree().Quit(ScpcbD.World.TexStore.FillAll() ? 0 : 1); return; }   // the installer's last step
        if (!_routed) { _routed = true; GetTree().NodeAdded += ScpcbD.Core.GameSettings.RouteSfx; }
        ScpcbD.Core.Gamepad.Ensure(this);
        ScpcbD.Core.Tick.Hook(GetTree());
        ScpcbD.Core.TickAnatomy.Ensure(this);
        ScpcbD.Core.CrashReport.Ensure(this);   // crash reports (src/Core/CrashReport.cs)
        ScpcbD.Core.CrashReport.State = CrashState;
        ScpcbD.Core.Screenshots.Ensure(this);   // the screenshot key (src/Core/Screenshots.cs)   // gamepad -> mouse/keys/actions (src/Core/Gamepad.cs)   // the tree outlives scene reloads
        // load time (2026-12-18): full blocking gen-2 collections (11 during one map generation, ~270 ms each on the
        // game's heap) stalled loading and the first frames; background collection instead (--gcdefault: the old mode)
        // the window's title (user 2026-12-18); the project keeps its name, which is also its save folder's (user://)
        if (DisplayServer.GetName() != "headless") DisplayServer.WindowSetTitle("SCP - Containment Breach Unlimited");
        if (!ScpcbD.Core.CmdArgs.All.Contains("--gcdefault") && !(ScpcbD.Core.CmdArgs.All.Contains("--holdgc") && _reloads > 0)) System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        GetTree().AutoAcceptQuit = false;   // closing the window goes through _Notification
        // a named handler, taken off again in _ExitTree: the lambda this was kept every game scene alive after it left
        // (its facility, events, meshes: +43 MB managed per load in one window, user 2026-12-17)
        ScpcbD.Core.FastExit.BeforeExit += OnFastExit;
        // --updatecheck: ask GitHub for the latest release, print it and quit (Core/Updater test hook)
        if (ScpcbD.Core.CmdArgs.All.Contains("--updatecheck")) { ScpcbD.Core.Updater.RunCheckAndQuit(GetTree()); return; }
        // co-op over the network (Net/CoopNet.cs): --host / --join=ip; a joining player waits here for the host's game
        ScpcbD.Net.CoopNet.Ensure(GetTree());
        if (ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--join=")) && !ScpcbD.Core.CmdArgs.All.Contains("--lobby") && ScpcbD.Net.CoopNet.IsClient && !ScpcbD.Net.CoopNet.HasSnapshot) { _inMenu = true; JoinWaitScreen(); return; }
        // --menustart: as if the menu's NEW GAME > START was pressed (blank seed, settings' intro choice), loading screen and all (test)
        bool menuStart = ScpcbD.Core.CmdArgs.All.Contains("--menustart");
        if (menuStart && !_built) { GameSettings.Launch = true; GameSettings.LaunchSeed = ""; GameSettings.LaunchLoad = ""; GameSettings.LaunchName = "menustart"; }
        // Launched plainly (no test arguments) and not from the menu's START: show the main menu.
        if ((ScpcbD.Core.CmdArgs.Plain || GameSettings.BackToMenu) && !GameSettings.Launch)
        {
            _inMenu = true;
            GetTree().Paused = false;
            var menuLayer = new CanvasLayer();
            AddChild(menuLayer);
            menuLayer.AddChild(new MainMenu { Name = "MainMenu" });
            GD.Print(GameSettings.BackToMenu ? "main menu (quit to menu)" : "main menu");
            return;
        }
        // From the menu (no test arguments): CB's loading screen first, the world built behind it
        var lsArg = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--loadscreen="));
        if (lsArg != null) GameSettings.Launch = true;
        if (GameSettings.Launch && (ScpcbD.Core.CmdArgs.Plain || GameSettings.BackToMenu || lsArg != null || menuStart || ScpcbD.Net.CoopNet.Early != null) && !_built)
        {
            _loading = true;
            var lay = new CanvasLayer { Layer = 100 };
            AddChild(lay);
            lay.AddChild(_loadScreen = new LoadingScreen { Name = "Loading" });
            CallDeferred(nameof(LoadInStages));
            return;
        }
        string seed = "", spawn = "start";
        foreach (var a in ScpcbD.Core.CmdArgs.All)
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
            else if (a == "--annex" || a.StartsWith("--annex=")) { _annex = a.Length > 8 ? a[8..] : ""; if (!ScpcbD.Core.CmdArgs.All.Contains("--annex-scps")) { _no173 = true; _no106 = true; } }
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
            else if (a == "--tesla" || a.StartsWith("--tesla=")) { _teslaTest = true; if (a.Length > 8) _teslaStop = float.Parse(a[8..], System.Globalization.CultureInfo.InvariantCulture); }
            else if (a.StartsWith("--wear=")) _wear = a[7..];
            else if (a.StartsWith("--look=")) _look = float.Parse(a[7..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a == "--pick") _pickTest = true;
            else if (a.StartsWith("--goto-item=")) _gotoItem = a[12..];
            else if (a.StartsWith("--injuries=")) _testInjuries = float.Parse(a[11..], System.Globalization.CultureInfo.InvariantCulture);
            else if (a.StartsWith("--goto-door=")) _gotoDoor = int.Parse(a[12..]);
            else if (a.StartsWith("--keypad")) _keypadTest = a.Length > 9 ? a[9..] : "";
            else if (a.StartsWith("--dblclick=")) { _dblSlot = int.Parse(a[11..]); _openInv = true; }
            else if (a.StartsWith("--dragout=")) { _dblSlot = int.Parse(a[10..]); _dragOut = true; _openInv = true; }
            else if (a == "--openinv") _openInv = true;
            else if (a.StartsWith("--hold=")) _hold = a[7..] == "given" ? -2 : int.Parse(a[7..]); // given: the first --give item
        }
        if (GameSettings.BackToMenu && GameSettings.Launch) seed = "";   // a game started from the menu after QUIT TO MENU: the menu's seed
        // Load Game: the save's seed and intro choice regenerate the same map before the state goes on
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--loadsave=")) is { } lsv) { GameSettings.Launch = true; GameSettings.LaunchLoad = lsv[11..]; }
        // --ngplus=<save name>: NEW GAME+ from that cleared save, as the load list's NG+ button (test)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--ngplus=")) is { } ngp && SaveData.Read(SaveData.PathFor(ngp[9..])) is { } ngs)
        { GameSettings.Launch = true; GameSettings.LaunchLoad = ""; GameSettings.LaunchNgPlus = SaveData.PathFor(ngp[9..]); GameSettings.LaunchName = ngs.Name; GameSettings.LaunchDifficulty = Mathf.Min(ngs.Difficulty + 1, 3); }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--difficulty=")) is { } dfa) { GameSettings.LaunchDifficulty = int.Parse(dfa[13..]); GameSettings.LaunchName = "difftest"; }
        SaveData? load = _earlyLoad ? ScpcbD.Net.CoopNet.Early : GameSettings.Launch && GameSettings.LaunchLoad != "" ? SaveData.Read(GameSettings.LaunchLoad) : null;
        if (load != null) { seed = load.Seed; GameSettings.LaunchName = load.Name; GameSettings.LaunchDifficulty = load.Difficulty; }
        _coopLoad = load is { IsCoop: true } ? load.Coop : null;   // a co-op save's other players (taken once this is the host)
        if (seed == "" && GameSettings.Launch && GameSettings.LaunchSeed != "" && LastSeed == null) seed = GameSettings.LaunchSeed;
        if (seed == "") seed = LastSeed ?? RandomSeed();
        LastSeed = seed;
        // The inventory pauses the tree (CB FPSfactor = 0); this node keeps the HUD and test hooks alive.
        ProcessMode = ProcessModeEnum.Always;

        WorldState.Reset(); ScpcbD.Annex.Recontainment.Reset(); ScpcbD.World.Npcs.NpcHuman.ResetGuards();
        Achievements.Reset();
        ScpcbD.Player.DocCollection.Reset();
        // the afflictions kept in statics start clean every game (user 2026-12-16: debuffs carried into a load or a
        // restart); a load then puts back the ones the save had
        Drinks.Reset();
        ScpcbD.Annex.AnnexEffects.ResetStatics();
        // per-map statics the last scene filled (a load in the same window kept them all: +40 MB managed and
        // ~200 materials per load, and every tick walked the old annex threats; user 2026-12-17)
        ScpcbD.World.Npcs.NpcHuman.AnnexThreats.RemoveAll(t => !IsInstanceValid(t.Node) || !t.Node.IsInsideTree());
        ScpcbD.World.Npcs.Population.ResetMapCaches();
        ScpcbD.World.Npcs.DPatch.ClearCache();
        ScpcbD.World.Npcs.Eyelids.ClearCache();
        ScpcbD.World.Decals.ResetCap();
        // the playthrough's achievement record, beside its save: same name and seed = the same game
        try
        {
            var dir = ProjectSettings.GlobalizePath(SaveData.Dir);
            System.IO.Directory.CreateDirectory(dir);
            Achievements.KeepFile = ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--annex-test") || a.StartsWith("--annex-photo") || a.StartsWith("--screenshot"))
                ? null : System.IO.Path.Combine(dir, $"{SaveData.Sanitize(GameSettings.LaunchName)}_{SaveData.Sanitize(seed)}.achv");
        }
        catch { Achievements.KeepFile = null; }
        AudioDirector.ForcedMusic = -1;
        if (ScpcbD.Core.CmdArgs.All.Contains("--contained106")) WorldState.Contained106 = true;
        bool intro = load?.Intro ?? (ScpcbD.Core.CmdArgs.All.Contains("--intro") || (GameSettings.Launch && (ScpcbD.Net.CoopNet.Active ? ScpcbD.Net.CoopNet.I?.Intro == true : GameSettings.IntroEnabled)));   // co-op: the lobby's INTRO box (a cell each, EventSystem.IntroCoop)
        _intro = intro;
        // the annex SCP rooms are carved into the map (unless the --annex test wing is used instead)
        ScpcbD.Annex.AnnexModels.Hook(); ScpcbD.World.Guns.Register(); // procedural items (P90) exist in every game
        ScpcbD.Sim.Map.MapGenerator.NoClusters = ScpcbD.Core.CmdArgs.All.Contains("--annex-noclusters");
        // the multi-zone facility is the map (phase 5, 2026-12-10); --cbmap gives CB's own 18x18 one. A save
        // regenerates the map it was made on: CB's map is 20 cells across with its ring, multi-zone ones 40+
        ScpcbD.Sim.Map.MapGenerator.MultiZoneDefault = load != null ? load.MapW > 24
            : !ScpcbD.Core.CmdArgs.All.Contains("--cbmap") || ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--multizone-mapcheck=") || a.StartsWith("--zonemap-labelcheck="));
        // a save regenerates the map it was made on: its margin and tram hubs, or (older saves) whichever
        // margin gives its width
        // the layout: a save keeps the one it was made on (layout 2, clusters + loops, from 2026-12-18; --layout1 for the old one)
        ScpcbD.Sim.Map.MapGenerator.LayoutVersion = load != null ? load.Layout
            : ScpcbD.Core.CmdArgs.All.Contains("--layout1") || System.Environment.GetEnvironmentVariable("LAYOUT") == "1" ? 1
            : int.TryParse(System.Environment.GetEnvironmentVariable("LAYOUT"), out int lyo) && lyo >= 2 ? lyo : ScpcbD.Core.CmdArgs.All.Contains("--eventrooms") ? 21 : ScpcbD.Sim.Map.MapGenerator.CurrentLayout;   // layout 3 (rings) from 2026-12-18
        // (after the layout version: which SCPs have a room depends on it)
        Facility.AnnexSpecs = _annex == null && !ScpcbD.Core.CmdArgs.All.Contains("--no-annex-map") ? ScpcbD.Annex.Annex.Specs() : null;
        if (load != null)
        {
            if (load.Margin >= 0) { ScpcbD.Sim.Map.MapGenerator.MarginW = load.Margin; ScpcbD.Sim.Map.MapGenerator.NoTramHubs = !load.Hubs; }
            else { ScpcbD.Sim.Map.MapGenerator.NoTramHubs = true; ScpcbD.Sim.Map.MapGenerator.ExpectedMapW = load.MapW; }
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--zonemap-labelcheck=")) is { } zlc)
        {
            ScpcbD.Annex.AnnexItems.RegisterAll();
            Facility.CheckZoneMapLabels(zlc[21..]);
            GetTree().Quit();
            return;
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--multizone-mapcheck=")) is { } mzc)
        {
            ScpcbD.Annex.AnnexItems.RegisterAll();   // storage loot can roll annex items (it threw and hung the check)
            Facility.CheckMultiLayouts(mzc[21..], ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--mapdump="))?[10..]);
            GetTree().Quit();
            return;
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--genbench=")) is { } gb)
        {
            ScpcbD.Annex.AnnexItems.RegisterAll();
            Facility.BenchGenerate(int.Parse(gb[11..]));
            GetTree().Quit();
            return;
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--annex-mapcheck=")) is { } mc)
        {
            ScpcbD.Annex.AnnexItems.RegisterAll();   // storage/tram-hub loot rolls annex items (medical bag): threw at seed 1
            Facility.CheckAnnexLayouts(mc[17..]);
            GetTree().Quit();
            return;
        }
        ScpcbD.World.TextureCache.StartPrefetch();   // no-op when the main menu already started it
        ScpcbD.Core.LoadTimer.Start();
        ScpcbD.Annex.AnnexItems.RegisterAll();   // the loot tables hold annex items (the medical bag, the trifold wallet)
        _facility = Facility.Generate(seed, 18, intro);
        ScpcbD.Core.LoadTimer.Mark("facility");
        if (intro && spawn == "start") spawn = "173";
        _facility.ProcessMode = ProcessModeEnum.Pausable;
        AddChild(_facility);
        ScpcbD.Core.LoadTimer.Mark("tree");

        _player = new PlayerController { Name = "Player", ProcessMode = ProcessModeEnum.Pausable };
        _player.Threatened = UnderThreat;
        DoorNode.Players.Clear();
        ScpcbD.Player.Players.Clear();
        ScpcbD.Player.Players.Add(_player);   // the local player (co-op: Players.cs)
        AddChild(_player);
        _atmo = new CbAtmosphere { Name = "Atmosphere", Camera = _player.Camera, ProcessMode = ProcessModeEnum.Pausable };
        AddChild(_atmo);
        if (ScpcbD.Core.CmdArgs.All.Contains("--allocbisect")) AddChild(new ScpcbD.Tools.AllocBisect { Name = "AllocBisect" });
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--allocprobe")) is { } ap)
            AddChild(new ScpcbD.Tools.AllocProbeNode { Name = "AllocProbe", Period = ap.Length > 13 ? double.Parse(ap[13..]) : 10 });
        if (ScpcbD.Core.Prof.Spikes)
            AddChild(new SpikeRecorder
            {
                Name = "SpikeRecorder",
                Active = () => !_loading && !_inMenu,
                RoomName = () => _facility.PlayerRoom?.Template.Name ?? "-",
                Context = () =>
                {
                    var bp = _player.GlobalPosition / Units.BlitzToMeters;
                    return $"seed {LastSeed} room {_facility.PlayerRoom?.Template.Name ?? "-"} ({Mathf.RoundToInt(bp.X / 8f)},{Mathf.RoundToInt(-bp.Z / 8f)}) pos ({bp.X:0},{bp.Y:0},{-bp.Z:0})"
                        + $" npcs {ScpcbD.World.Npcs.NpcHuman.All.Count} mtf {ScpcbD.World.Npcs.NpcMtf.All.Count}"
                        + (ScpcbD.Annex.Annex.Current is { } ax ? " annex " + ax.Describe() : "");
                },
            });
        ScpcbD.Core.LoadTimer.Mark("player");
        _inventory = new Inventory { Name = "Inventory", Player = _player, WorldItems = _facility.Items };
        _player.Inv = _inventory;
        ScpcbD.Core.LoadTimer.Mark("~Inventory");
        AddChild(_inventory);
        _interaction = new Interaction { Name = "Interaction", Player = _player, Facility = _facility, Inventory = _inventory, ProcessMode = ProcessModeEnum.Pausable };
        ScpcbD.Core.LoadTimer.Mark("~Interaction");
        AddChild(_interaction);
        _player.Act = _interaction;
        AddChild(new Melee { Name = "Melee", Player = _player, Interaction = _interaction, Inventory = _inventory, ProcessMode = ProcessModeEnum.Pausable });
        ScpcbD.Core.LoadTimer.Mark("~Melee");
        ScpcbD.Annex.Scp196.Reload = () => { if (GameSettings.LaunchDifficulty == 3 || !HasOwnSave(out _)) return false; Callable.From(QuickLoad).CallDeferred(); return true; }; ScpcbD.Annex.Scp196.Ending = false;   // (deferred: it is asked for in the middle of a tick)
        AddChild(new ScpcbD.Annex.AnnexHeldView { Name = "AnnexHeld", Player = _player, Inventory = _inventory, ProcessMode = ProcessModeEnum.Pausable });
        _gun = new PlayerGun { Name = "PlayerGun", Player = _player, Interaction = _interaction, Inventory = _inventory, ProcessMode = ProcessModeEnum.Pausable };
        ScpcbD.Core.LoadTimer.Mark("~PlayerGun");
        AddChild(_gun);
        var hud = new GameHud { Name = "Hud", Interaction = _interaction, Inventory = _inventory, Player = _player, Camera = _player.Camera, ProcessMode = ProcessModeEnum.Always };
        ScpcbD.Core.LoadTimer.Mark("~Hud");
        AddChild(hud);
        AddChild(new DebuffVoice { Name = "DebuffVoice", Player = _player, ProcessMode = ProcessModeEnum.Pausable });
        var radio = new Radio { Name = "Radio", Inv = _inventory, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
        ScpcbD.Core.LoadTimer.Mark("~Radio");
        AddChild(radio);
        hud.AddChild(new EndingScreen { Name = "Ending", Player = _player, Facility = _facility, PlayTime = () => _playTime });
        ScpcbD.Core.LoadTimer.Mark("~Ending");
        hud.AddChild(new InventoryUi { Name = "InventoryUi", Inv = _inventory, Facility = _facility, Radio = radio });
        ScpcbD.Core.LoadTimer.Mark("~InventoryUi");
        hud.AddChild(new Scp294Ui { Name = "Scp294Ui", Player = _player, Facility = _facility });
        ScpcbD.Core.LoadTimer.Mark("~Scp294Ui");
        hud.AddChild(new BlurFx { Name = "Blur" });
        ScpcbD.Core.LoadTimer.Mark("~Blur");
        hud.AddChild(_screens = new ScreenViewer { Name = "Screens", Player = _player, Interaction = _interaction, Facility = _facility, OnSelect = ScreenSelected });
        ScpcbD.Core.LoadTimer.Mark("~Screens");
        // on its own layer, above the annex UI (layer 5): unlocks won at the chess board used to slide in
        // and out behind it, unseen
        var achvLayer = new CanvasLayer { Name = "AchievementLayer", Layer = 50 };
        ScpcbD.Core.LoadTimer.Mark("~AchievementLayer");
        AddChild(achvLayer);
        achvLayer.AddChild(new AchievementPopups { Name = "Achievements" });
        ScpcbD.Core.LoadTimer.Mark("~Achievements");
        hud.AddChild(_pause = new PauseMenu { Name = "PauseMenu", OnQuit = OnQuit });
        ScpcbD.Core.LoadTimer.Mark("~PauseMenu");
        hud.MoveChild(hud.GetNode("Blur"), 0);
        KeypadUi.AccessCode = _facility.Filler.AccessCode.ToString();
        _keypad = new KeypadUi { Name = "KeypadUi", Player = _player, Inv = _inventory };
        KeypadUi.Instance = _keypad;
        ScpcbD.Core.LoadTimer.Mark("~KeypadUi");
        hud.AddChild(_keypad);
        _interaction.OpenKeypad = (d, b) => _keypad.Open(d, b);

        ScpcbD.Core.LoadTimer.Mark("hud");
        // --spawn=shz / --spawn=lqz (layout 3 test): a plain room in the first Super Heavy / Living Quarter Zone
        int wantKind = spawn == "shz" ? ScpcbD.Sim.Map.MapGenerator.KindShz : spawn == "lqz" ? ScpcbD.Sim.Map.MapGenerator.KindLqz : -1;
        var kindRoom = wantKind < 0 ? null : _facility.Layout.Rooms.FirstOrDefault(r => r.Y == 0 && r.Region >= 0 && _facility.Layout.Regions[r.Region].Kind == wantKind
            && r.Template.Shape == ScpcbD.Formats.RoomShape.Room2 && r.Template.Name.StartsWith("room2") && !ScpcbD.Sim.Map.MapGenerator.IsAnnex(r.Template)
            && !ScpcbD.Sim.Map.StorageRoomSpecs.Is(r.Template.Name));
        var room = kindRoom ?? _facility.FindRoom(spawn) ?? _facility.FindRoom("start") ?? _facility.Layout.Rooms[0];
        var node = _facility.RoomNodes[room];
        var marker = node.GetNode("Entities").GetChildren().OfType<Marker3D>()
            .FirstOrDefault(m => (string)m.GetMeta(Sn.Of("kind")) == "playerstart");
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
        else if (_facility.Layout.Annex.Count > 0)
        {
            ScpcbD.Core.LoadTimer.Mark("ui");
            var annex = ScpcbD.Annex.Annex.BuildInGrid(_facility, _player, _inventory, _interaction, this);
            ScpcbD.Core.LoadTimer.Mark("annex");
            // --goto-annex=NNN[@x,z,yaw]: start at an annex SCP's door in the map (test)
            if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--goto-annex=")) is { } ga)
            {
                var (apos, ayaw) = annex.SpawnPoint(ga[13..]);
                _player.Teleport(apos, ayaw);
                spawnPos = apos;
            }
        }
        // --spawnlocal=x,z,yaw: the spawn moved to room-local Godot metres (x across, z along) and turned yaw
        // degrees from the room's own facing (screenshots of procedural rooms)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--spawnlocal=")) is { } sl)
        {
            var v = sl[13..].Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var at = node.ToGlobal(new Vector3(v[0], 0, v[1])); at.Y = spawnPos.Y;
            spawnPos = at;
            _player.Teleport(at, node.Rotation.Y + Mathf.DegToRad(v.Length > 2 ? v[2] : 0));
        }
        if (_testItems) SpawnTestItems(spawnPos, node.Rotation.Y);

        // Curr173 = CreateNPC(NPCtype173, 0, -30.0, 0): starts under the map and roams in.
        if (!_no173)
        {
            Scp173 = new ScpcbD.World.Npcs.Npc173 { Name = "SCP-173", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(Scp173);
            Scp173.GlobalPosition = _173near
                ? spawnPos + new Vector3(-Mathf.Sin(node.Rotation.Y), 0, -Mathf.Cos(node.Rotation.Y)) * (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--173dist=")) is { } dd ? float.Parse(dd[10..], System.Globalization.CultureInfo.InvariantCulture) * Units.BlitzToMeters : 3f) + Vector3.Up * 0.7f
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
        _events.ScreenClick = ScreenSelected;
        _events.LiftMended = i => SendAnswer(CmdLift, w => w.Write(i));   // (a joiner's)
        AddChild(_events);
        // the zone maps on the walls (user 2026-12-12)
        ScpcbD.World.ZoneMaps.Off = ScpcbD.Core.CmdArgs.All.Contains("--no-zonemaps");
        ScpcbD.World.ZoneMaps.FromSave = GameSettings.Launch && GameSettings.LaunchLoad != "";
        ScpcbD.World.ZoneMaps.CrateLog = ScpcbD.Core.CmdArgs.All.Contains("--zonemaplog");
        if (ScpcbD.Core.CmdArgs.All.Contains("--stealthtest")) AddChild(new ScpcbD.World.Npcs.StealthTest { Name = "StealthTest", Player = _player });
        AddChild(new ScpcbD.World.MetalDetectors { Name = "MetalDetectors", Facility = _facility, Player = _player, ProcessMode = ProcessModeEnum.Pausable });
        AddChild(new ScpcbD.World.ZoneMaps { Name = "ZoneMaps", Facility = _facility, Player = _player, Interaction = _interaction, Seed = seed, ProcessMode = ProcessModeEnum.Pausable });
        if (!(GameSettings.Launch && GameSettings.LaunchLoad != "")) { ScpcbD.World.TramNetwork.Reset(); ScpcbD.Game.NavWaypoints.Reset(); }   // a new game: the line locked, every hub dark (a load restores them before this)
        ScpcbD.World.Shafts.AddPanels(_facility);
        if (_facility.Layout.TramHubs.Count > 0) AddChild(new ScpcbD.World.TramNetwork { Name = "TramNetwork", Facility = _facility, Player = _player, Interaction = _interaction, ProcessMode = ProcessModeEnum.Pausable });
        ScpcbD.Core.LoadTimer.Mark("npcs+events");
        // the post-breach population (a loaded game replaces it with the saved NPCs)
        ScpcbD.World.Npcs.Population.PlayerRef = _player;
        if (!ScpcbD.Core.CmdArgs.All.Contains("--no-population"))
        {
            ScpcbD.World.Npcs.Population.ClassDCount = ScpcbD.Core.GameSettings.PopClassD;
            ScpcbD.World.Npcs.Population.GuardCount = ScpcbD.Core.GameSettings.PopGuards;
            ScpcbD.World.Npcs.Population.ScientistCount = ScpcbD.Core.GameSettings.PopScientists;
            if (load is { PopClassD: >= 0 })   // a saved game keeps its own
                (ScpcbD.World.Npcs.Population.ClassDCount, ScpcbD.World.Npcs.Population.GuardCount, ScpcbD.World.Npcs.Population.ScientistCount) = (load.PopClassD, load.PopGuards, load.PopScientists);
            if (ScpcbD.Core.CmdArgs.All.Contains("--stress"))   // the worst case: 150 people (the menu's maximum)
                ScpcbD.World.Npcs.Population.ClassDCount = ScpcbD.World.Npcs.Population.GuardCount = ScpcbD.World.Npcs.Population.ScientistCount = ScpcbD.Core.GameSettings.PopMax;
            if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--pop=")) is { } popArg)
                ScpcbD.World.Npcs.Population.ClassDCount = ScpcbD.World.Npcs.Population.GuardCount = ScpcbD.World.Npcs.Population.ScientistCount = int.Parse(popArg[6..]);
            if (ScpcbD.Core.CmdArgs.All.Any(x => x.StartsWith("--groupscene=") || x.StartsWith("--containtest="))) // only the staged parties (nav and exits still set up)
                ScpcbD.World.Npcs.Population.ClassDCount = ScpcbD.World.Npcs.Population.GuardCount = ScpcbD.World.Npcs.Population.ScientistCount = 0;
            // co-op: the population is spawned once, on the host, by its lobby settings; a joining player gets the host's
            // people with the game (user 2026-12-20) - nav and exits are still set up here
            if (ScpcbD.Net.CoopNet.IsClient)
                ScpcbD.World.Npcs.Population.ClassDCount = ScpcbD.World.Npcs.Population.GuardCount = ScpcbD.World.Npcs.Population.ScientistCount = 0;
            // a saved game brings its own people (NpcSaves.Load): the fresh map's were made only to be thrown away (half a second of a load)
            var people = (ScpcbD.World.Npcs.Population.ClassDCount, ScpcbD.World.Npcs.Population.GuardCount, ScpcbD.World.Npcs.Population.ScientistCount);
            if (load is { Npcs.Count: > 0 } && !_earlyLoad) ScpcbD.World.Npcs.Population.ClassDCount = ScpcbD.World.Npcs.Population.GuardCount = ScpcbD.World.Npcs.Population.ScientistCount = 0;
            ScpcbD.World.Npcs.Population.Spawn(_facility, this, _player, _inventory, room);
            (ScpcbD.World.Npcs.Population.ClassDCount, ScpcbD.World.Npcs.Population.GuardCount, ScpcbD.World.Npcs.Population.ScientistCount) = people;
            ScpcbD.Core.LoadTimer.Mark("population");
            // the --annex corridor is for testing SCPs in their own rooms: no NPCs in it (user 2026-12-09)
            // unless --annex-pop asks for the old corridor test population
            if (ScpcbD.Annex.Annex.Current is { } ax && ScpcbD.Core.CmdArgs.All.Contains("--annex-pop")) ScpcbD.World.Npcs.Population.SpawnAnnex(_facility, this, _inventory, p => ax.ToGlobal(p), ax.CorridorLength);
        }
        if (load != null && !_earlyLoad) { ScpcbD.Core.LoadProf.Lap("start"); LoadSave(load); ScpcbD.Core.LoadProf.Lap("end"); _dumpAfterLoad = StateDump.On; }
        if (load == null && GameSettings.LaunchNgPlus != "") { StartNewGamePlus(GameSettings.LaunchNgPlus); GameSettings.LaunchNgPlus = ""; }
        EndingScreen.OnBeaten = MarkBeaten;
        if (_give != null) GiveItems(_give);
        // the --annex test wing: a Level 5 card, an Omni card (user 2026-12-14), SCP-500 and an S-NAV Ultimate to test with (user 2026-12-12),
        // not when loading a save
        if (load == null && ScpcbD.Annex.Annex.Current is { InGrid: false } && !ScpcbD.Core.CmdArgs.All.Contains("--annex-noitems"))
        {
            GiveItems(new[] { "key5", "key6", "scp500", "nav:S-NAV Navigator Ultimate" });
            // played by hand: a loaded P90 and one magazine too (user 2026-12-29); the automatic tests go on without, guards treat an armed player differently
            if (!ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--annex-test") || a.StartsWith("--annex-shots") || a.StartsWith("--annex-photo")))
            {
                GiveItems(new[] { "p90", "p90mag" });
                foreach (var s in _inventory.Slots) if (s?.Data.TempName == "p90") { s.Data.State = ScpcbD.World.Guns.P90Mag; s.Data.State2 = 0; } else if (s?.Data.TempName == "p90mag") s.Data.State = ScpcbD.World.Guns.P90Mag;
                GD.Print($"annex: given {string.Join(", ", _inventory.Slots.Where(s => s != null).Select(s => $"{s!.Data.TempName} {s.Data.State:0}+{s.Data.State2:0}"))}");
            }
        }
        // --give (test): charged S-NAVs and radios. Only then: it ran after every load too, and refilled them (user 2026-12-22)
        bool charge = _give != null && load == null;
        if (charge) foreach (var s in _inventory.Slots) if (s?.Data.TempName == "nav" && s.Data.Template.Name != "S-NAV Navigator Ultimate") s.Data.State = 100; // test: charged S-NAVs
        if (charge) foreach (var s in _inventory.Slots)
            if (s != null && Radio.IsRadio(s.Data.TempName)) { s.Data.State = s.Data.TempName is "fineradio" or "veryfineradio" ? 101 : 100; s.Data.State2 = _radioChn; } // test: charged radios
        if (_wear == "gas") _player.WearingGasMask = 1;
        if (_wear == "vest") _player.WearingVest = 1;
        if (_wear == "nv") _player.WearingNightVision = 1;

        var layer = new CanvasLayer();
        _hud = new Label { Position = new Vector2(8, 8), Visible = !ScpcbD.Core.CmdArgs.All.Contains("--nohud") && (OS.IsDebugBuild() || ScpcbD.Core.CmdArgs.All.Contains("--debughud")) };   // --nohud: clean screenshots; the released game has no debug overlay
        _hud.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hud.AddThemeConstantOverride("outline_size", 4);
        layer.AddChild(_hud);
        AddChild(layer);
        _hudBase = $"{GameSettings.LaunchName}   seed: {seed}   {_facility.Layout.Rooms.Count} rooms, {_facility.Layout.Doors.Count} doors   spawn: {room.Template.Name}\n" +
                   $"{K("move_forward")}{K("move_left")}{K("move_back")}{K("move_right")} move  {K("sprint")} sprint  {K("crouch")} crouch  {K("blink")} blink  Click use/pick up  {K("inventory")} inventory  RMB put away  {K("quick_save")} save  {K("quick_load")} load  N noclip  F2 debug  F3 fog";
        static string K(string a) => KeyBinds.Name(KeyBinds.Get(a));
        if (_topdown) CallDeferred(nameof(SetupTopdown));
        if (ScpcbD.Core.CmdArgs.All.Contains("--node-census"))
        {
            var hist = new System.Collections.Generic.Dictionary<string, int>();
            void Walk(Node n) { var k = n.GetClass() + (n.GetScript().VariantType != Variant.Type.Nil ? "*" : ""); hist.TryGetValue(k, out int hc); hist[k] = hc + 1; foreach (var c in n.GetChildren()) Walk(c); }
            Walk(GetTree().Root);
            GD.Print("census: " + string.Join(", ", hist.OrderByDescending(kv => kv.Value).Take(25).Select(kv => $"{kv.Key} {kv.Value}")));
            var lights = 0; foreach (var n in GetTree().Root.FindChildren("*", "Light3D", true, false)) if (((Light3D)n).ShadowEnabled) lights++;
            GD.Print($"census: shadowed lights {lights}");
            foreach (var top in new Node[] { this, _facility })
                foreach (var ch in top.GetChildren())
                {
                    int all = 0, meshes = 0;
                    void W(Node n) { all++; if (n is MeshInstance3D) meshes++; foreach (var c in n.GetChildren()) W(c); }
                    W(ch);
                    if (all > 500) GD.Print($"census: {top.Name}/{ch.Name}: {all} nodes, {meshes} meshes");
                }
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--hide-kind=")) is { } hk) // load-time test
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); int n = 0;
            var bsw = System.Diagnostics.Stopwatch.StartNew(); var parts = new System.Text.StringBuilder();
            foreach (var hn in _facility.GetNode("Rooms").FindChildren("*", hk[12..], true, false))
            {
                ((Node3D)hn).Visible = false; n++;
                if (n % 300 == 0) { parts.Append($" {bsw.ElapsedMilliseconds}"); bsw.Restart(); }
            }
            GD.Print($"hide-kind per 300:{parts}");
            var l0 = _facility.GetNode("Rooms").FindChildren("*", "OmniLight3D", true, false).Cast<OmniLight3D>().Take(5).ToList();
            foreach (var l in l0) GD.Print($"hide-kind light {l.GetPath()} range {l.OmniRange:0.0} children {l.GetChildCount()} groups {l.GetGroups().Count} script {l.GetScript().VariantType} layers {l.LightCullMask} bake {l.LightBakeMode}");
            GD.Print($"hide-kind {hk[12..]}: {n} nodes in {sw.ElapsedMilliseconds} ms");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--hide-rooms")) _facility.GetNode<Node3D>("Rooms").Visible = false; // load-time test
        ScpcbD.Core.LoadTimer.Mark("ready");
    }

    string _hudBase = "";

    /// <summary>The debug line's population (user 2026-12-12): who's alive by role, dead, in the pocket
    /// dimension, escaped through the gates.</summary>
    static string PopulationLine()
    {
        int d = 0, sci = 0, grd = 0, dead = 0, pd = 0;
        foreach (var h in ScpcbD.World.Npcs.NpcHuman.All)
        {
            if (!IsInstanceValid(h)) continue;
            if (h.IsDead) { dead++; continue; }
            if (!h.Visible && h.PdState == 0) continue;
            if (h.PdState > 0) pd++;
            switch (h.Role) { case ScpcbD.World.Npcs.HumanRole.ClassD: d++; break; case ScpcbD.World.Npcs.HumanRole.Scientist: sci++; break; case ScpcbD.World.Npcs.HumanRole.Guard: grd++; break; }
        }
        return $"population: {d + sci + grd} alive (Class-D {d}, researchers {sci}, guards {grd})   dead {dead}   pocket dim {pd}   escaped {ScpcbD.World.Npcs.NpcHuman.Escaped}";
    }
    System.Collections.Generic.List<ScpcbD.Sim.Map.RoomInstance>? _tour; int _tourAt;
    /// <summary>--walktour=SECONDS[:N]: the player carried room to room at a sprint (6 m/s) from the Nth start, always to the nearest one not seen
    /// yet: what someone running through the map meets, for the freeze log (the tour above only teleports).</summary>
    System.Collections.Generic.HashSet<ScpcbD.Sim.Map.RoomInstance>? _wtSeen; Vector3 _wtAt, _wtTo; float _wtT; int _wtN;
    void WalkTour(string arg)
    {
        if (_frames < 300) return; var a = arg.Split(':'); float secs = float.Parse(a[0]);
        var rooms = _facility.Layout.Rooms.Where(r => r.Y == 0 && r.Template.Name is not ("pocketdimension" or "dimension1499" or "room860" or "gatea" or "exit1")).ToList();
        if (_wtSeen == null) { _wtSeen = new(); var s = a.Length > 1 ? rooms[int.Parse(a[1]) * 97 % rooms.Count] : rooms.OrderBy(r => Units.FromBlitz(r.X, r.Y, r.Z).DistanceSquaredTo(_player.GlobalPosition)).First(); _wtAt = _wtTo = Units.FromBlitz(s.X, s.Y, s.Z); _wtSeen.Add(s); _wtN = 1; }
        if (_wtAt.DistanceTo(_wtTo) < 0.1f) { var n = rooms.Where(r => !_wtSeen.Contains(r)).OrderBy(r => Units.FromBlitz(r.X, r.Y, r.Z).DistanceSquaredTo(_wtAt)).First(); _wtSeen.Add(n); _wtN++; _wtTo = Units.FromBlitz(n.X, n.Y, n.Z); }
        var d = _wtTo - _wtAt; _wtAt = _wtAt.MoveToward(_wtTo, 6f / 70f); _player.Teleport(_wtAt + Vector3.Up * 0.3f, d.LengthSquared() > 0.01f ? Mathf.Atan2(-d.X, -d.Z) : _player.Rotation.Y); if ((_wtT += 1 / 70f) > secs) { GD.Print($"walktour: done, {_wtN} rooms"); GetTree().Quit(); }
    }
    void Tour(int n)
    {
        if (_frames < 300 || (_frames - 300) % 210 != 0) return;
        if (_tour == null)
        {
            var all = _facility.Layout.Rooms.Where(r => r.Template.Name is not ("pocketdimension" or "dimension1499" or "room860" or "gatea" or "exit1")).ToList();
            var rng = new System.Random(7);
            _tour = all.OrderBy(_ => rng.Next()).Take(n).ToList();
            GD.Print($"tour: {_tour.Count} of {all.Count} rooms");
        }
        if (_tourAt >= _tour.Count) { GD.Print("tour: done"); GetTree().Quit(); return; }
        var r = _tour[_tourAt++];
        _player.Teleport(Units.FromBlitz(r.X, r.Y + 0.6f, r.Z), (float)(_tourAt * 1.3));
    }

    DoorNode? _stDoor; ItemNode? _stItem;
    void SleepTest()
    {
        var pb = _player.GlobalPosition / Units.BlitzToMeters;
        if (_frames == 100)
        {
            _stDoor = _facility.Doors.Where(d => IsInstanceValid(d) && !d.Locked && !d.Open && d.OpenState <= 0)
                .OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            int awakeD = _facility.Doors.Count(d => IsInstanceValid(d) && d.IsPhysicsProcessing());
            int awakeI = _facility.Items.Count(i => IsInstanceValid(i) && i.IsPhysicsProcessing());
            GD.Print($"sleeptest: awake doors {awakeD}/{_facility.Doors.Count} items {awakeI}/{_facility.Items.Count}; door {_stDoor?.Name} proc {_stDoor?.IsPhysicsProcessing()}");
            if (_stDoor != null) _stDoor.Open = true;
            _stItem = _facility.SpawnItem("Gas Mask", "gasmask", pb.X, pb.Y + 1.2f, -pb.Z);
        }
        string D() => _stDoor == null ? "-" : $"door open {_stDoor.Open} state {_stDoor.OpenState:0} timer {_stDoor.TimerState:0} proc {_stDoor.IsPhysicsProcessing()}";
        string I() => _stItem == null ? "-" : $"item y {_stItem.GlobalPosition.Y:0.000} proc {_stItem.IsPhysicsProcessing()}";
        if (_frames is 110 or 200 or 300 or 302 or 330 or 420 or 520 or 620 or 900 or 1100) GD.Print($"sleeptest f{_frames}: {D()} | {I()}");
        if (_frames == 300 && _stDoor != null) _stDoor.Open = false;                       // shut it
        if (_frames == 300 && _stItem != null) _stItem.GlobalPosition += Vector3.Up * 1.5f;   // lift the sleeping item
        if (_frames == 620 && _stDoor != null) { _stDoor.Open = true; _stDoor.Timer = 200; _stDoor.TimerState = 200; }   // timed: closes itself
        if (_frames == 1110) GetTree().Quit();
    }

    static string AnnexHudLine()
    {
        if (ScpcbD.Annex.Annex.Current is not { } ax) return "";
        try { return "\nannex: " + ax.Describe(); }
        catch (System.Exception e) { if (!_annexHudErr) { _annexHudErr = true; GD.PrintErr("annex Describe: " + e); } return "\nannex: -"; }
    }
    static bool _annexHudErr;
    Interaction _interaction = null!;
    public ScpcbD.World.Npcs.Npc173? Scp173;
    static int _reloads, _gasLoads, _lcN;
    static double _lcPhys, _lcProc;
    /// <summary>--gasload: the reloaded game no longer runs --gastest.</summary>
    public static bool GasReloaded => _gasLoads > 0;
    int _deadFrames;
    public ScpcbD.World.Npcs.Npc106? Scp106;
    Vector3 _gsC, _gsAxis;
    Node3D? _sceneScp;

    /// <summary>
    /// With --groupscene: --scpknow=KIND[@lead] (or none) sets what the party knows at 4 s; --scpat=KIND
    /// brings that SCP in 10 m down the corridor (away from the player) at 5 s; then logs each NPC's goal
    /// and the SCP every second (test of NpcHuman.Scp.cs / ScpPrey).
    /// </summary>
    void ScpScene()
    {
        var args = ScpcbD.Core.CmdArgs.All;
        if (_frames == 240 && args.FirstOrDefault(a => a.StartsWith("--scpknow=")) is { } kn)
        {
            var v = kn[10..]; bool lead = v.EndsWith("@lead"); if (lead) v = v[..^5];
            foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Autonomous))
                h.SetKnowledge(v == "none" || (lead && !h.IsGroupLeader) ? "" : string.Join(";", v.Split(',').Select(k => k + "=1")));
            GD.Print($"scpscene: knowledge {v}{(lead ? " (leaders only)" : "")}");
        }
        // --schurt: at 5 s everyone is hurt and has a first aid kit (NpcHuman.Plan.cs, TreatSelf)
        if (args.Contains("--schurt") && _frames is 300 or 720)
            foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Autonomous))
            {
                if (_frames == 300) { ScpcbD.World.Npcs.Population.Give(h, "First Aid Kit", "firstaid"); h.TestHurt(40); }
                else GD.Print($"schurt: {h.Name} health {h.Health:0}, pack {string.Join(",", h.Pack.Select(i => i.Data.TempName))}");
            }
        if (args.FirstOrDefault(a => a.StartsWith("--scpat=")) is not { } sa) return;
        string kind = sa[8..];
        float far = args.FirstOrDefault(a => a.StartsWith("--scpfar=")) is { } sf ? float.Parse(sf[9..], System.Globalization.CultureInfo.InvariantCulture) : 16f;
        var atG = _gsC - _gsAxis * far; var atB = new Vector3(atG.X, atG.Y, -atG.Z) / Units.BlitzToMeters;
        if (_frames == 300)
        {
            switch (kind)
            {
                case "173": if (Scp173 != null) { Scp173.Visible = true; Scp173.ModelVisible = true; Scp173.Idle = 0; Scp173.IdleTimer = 0; Scp173.PlaceAt(atB + new Vector3(0, 0.3f, 0)); _sceneScp = Scp173; } break;
                case "106": if (Scp106 != null) { Scp106.State = 0; Scp106.B = atB + new Vector3(0, -25, 0); _sceneScp = Scp106; } break;
                case "096":
                {
                    var n96 = new ScpcbD.World.Npcs.Npc096 { Name = "SCP-096", Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
                    AddChild(n96); n96.PlaceAt(atB + new Vector3(0, 0.3f, 0)); n96.State = 5; n96.SetFrameExt(423);
                    n96.Yaw = Mathf.RadToDeg(Mathf.Atan2(-_gsAxis.Z, _gsAxis.X)) - 90; /* facing the party */ _events.Scp096 = n96; _sceneScp = n96; break;
                }
                case "049":
                {
                    var n = _events.Spawn049Public(atB + new Vector3(0, 0.5f, 0)); n.State = 2; n.Idle = 0; _sceneScp = n; break;
                }
                // --scpat=A165: a stand-in for an annex SCP (the rules in NpcHuman.Rules.cs), coming on at a walk; A053n: not hostile
                case var k when k.StartsWith('A') && k.Length >= 4:
                {
                    var dummy = new Node3D { Name = "SceneThreat" }; AddChild(dummy); dummy.GlobalPosition = atG;
                    var th = ScpcbD.World.Npcs.NpcHuman.AddThreat(dummy, !k.EndsWith('n'), k.EndsWith('s') ? new SceneTarget() : null); th.Label = k.Substring(1, 3);
                    _sceneScp = dummy; break;
                }
            }
            ScpcbD.World.Npcs.NpcHuman.RefreshScps();
            GD.Print($"scpscene: SCP-{kind} at {atG.ToString("0.0")}, party at {_gsC.ToString("0.0")}, player {_player.GlobalPosition.ToString("0.0")}");
        }
        if (_frames > 300 && kind.StartsWith('A') && _sceneScp != null && IsInstanceValid(_sceneScp) && ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Autonomous && h.GlobalPosition.DistanceTo(_gsC) < 60 && !h.Down).MinBy(h => h.GlobalPosition.DistanceSquaredTo(_sceneScp.GlobalPosition)) is { } goal && _sceneScp.GlobalPosition.DistanceTo(goal.GlobalPosition) > 8) _sceneScp.GlobalPosition = _sceneScp.GlobalPosition.MoveToward(goal.GlobalPosition, 0.025f);   // (after the nearest, stops 8 m short)
        if (_frames > 300 && _frames % 60 == 0 && _frames <= 60 * 90)
        {
            var who = string.Join(" ", ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Autonomous).Select(h =>
                $"{h.Name}{(h.IsGroupLeader ? "*" : "")}:{(h.IsDead ? "DEAD" : h.GoalText)}@{(_sceneScp != null ? h.GlobalPosition.DistanceTo(_sceneScp.GlobalPosition).ToString("0") : "?")}"));
            GD.Print($"scpscene t={_frames / 60}s SCP {(_sceneScp != null ? _sceneScp.GlobalPosition.ToString("0") : "-")}: {who}");
        }
    }
    sealed class SceneTarget : ScpcbD.World.IShootable { public void Shot(float damage) => GD.Print($"scpscene: hit for {damage:0}"); }
    bool _no106, _106now, _waypointTest;
    ScpcbD.World.Npcs.NpcHuman? _nudgeNpc, _stareNpc; Vector3 _stare173At; Vector3 _nudgeStart;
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
        (ScpcbD.Player.Players.Focus ?? _player).EndFall(Units.FromBlitz(pd.X, 0.8f - 0.3f, pd.Z));   // whoever he caught (it was always the host; 2026-12-24)
        _facility.PlayerRoom = pd;

    }
    ScpcbD.Game.Events.EventSystem _events = null!;
    bool _no173, _173near;
    /// <summary>--annex[=NNN]: start in the SCP annex test wing (at SCP-NNN's door).</summary>
    string? _annex;
    int _blinkAt = -1;
    bool _log173, _teslaTest;
    float _climbY;
    float _teslaStop; // --tesla=<units>: stop walking that far (room units, 1/256 Blitz... RoomScale units) from the gate
    string? _wear;
    /// <summary>Seed of the running game, reused when restarting after death.</summary>
    public static string? LastSeed;

    /// <summary>What a crash report says the game was doing (CrashReport keeps it every 5 s).</summary>
    string CrashState()
    {
        if (!IsInstanceValid(this) || _facility == null || !IsInstanceValid(_facility) || _player == null) return "main menu";
        var room = _facility.PlayerRoom;
        var b = _player.GlobalPosition / Units.BlitzToMeters;
        return $"in a game: \"{GameSettings.LaunchName}\" seed {LastSeed ?? "?"}, difficulty {ScpcbD.Core.Difficulty.Name(ScpcbD.Core.Difficulty.Level)}, {(ScpcbD.Net.CoopNet.Active ? $"co-op ({(ScpcbD.Net.CoopNet.IsHost ? "host" : "joined")}, {ScpcbD.Player.Players.All.Count} players)" : "single player")}\n" +
               $"room {room?.Template.Name ?? "-"}, at {b.X:0},{b.Y:0},{-b.Z:0}, {(_player.KillTimer < 0 ? "dead" : "alive")}, play time {_playTime / 60:0} min\n" +
               $"items in the world {_facility.Items.Count} ({_facility.Items.Count(i => IsInstanceValid(i) && !i.Data.Picked)} on the floor), held: {string.Join(", ", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.Name))}\n" +
               $"nodes {GetTree().GetNodeCount()}, NPCs {GetParent().GetChildren().Count(c => c is CharacterBody3D) + GetChildren().Count(c => c is CharacterBody3D)}";
    }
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
        // The map before this one: its nodes are gone, but its models live until the garbage collector lets go of them, and one
        // map takes half of what the renderer can hold (MeshCensus). Without this, a load that got ahead of the collector ran
        // out, and models came out broken (user 2026-12-27: "the snail on my shoulder turned into coloured flat boards").
        MeshCensus.Counts("old map gone");
        if (Performance.GetMonitor(Performance.Monitor.ObjectCount) > 20000 && !CmdArgs.All.Contains("--nocleanload"))
        {
            for (int i = 0; i < 2; i++) { System.GC.Collect(); System.GC.WaitForPendingFinalizers(); await Frames(1); }
            MeshCensus.Counts("cleaned");
        }
        if (CmdArgs.All.Contains("--holdgc") && _reloads > 0) try { GD.Print($"[mesh] collector held: {System.GC.TryStartNoGCRegion(6L << 30, true)}"); } catch (System.Exception e) { GD.Print("[mesh] can't hold it: " + e.Message); }
        _built = true;
        _earlyLoad = ScpcbD.Net.CoopNet.IsClient && ScpcbD.Net.CoopNet.Early != null;
        _Ready(); // generate the facility and everything in it
        if (_earlyLoad && !await TakeEarlyGame(Frames)) return;
        _loadScreen.Percent = 80; await Frames(2);
        tree.Paused = true;
        // co-op: everyone waits on the loading screen until all have loaded (GameRoot.LoadWait), then starts at once
        bool coopWait = ScpcbD.Net.CoopNet.Active;
        if (ScpcbD.Net.CoopNet.IsHost) await HostWaitForAll(Frames);
        else if (ScpcbD.Net.CoopNet.IsClient) await JoinerWaitForAll(Frames);
        _loadScreen.Waiting = null;
        _loadScreen.Percent = 100;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--loadscreen=")) is { } shot)
        {
            await Frames(5);
            GetViewport().GetTexture().GetImage().SavePng(shot[13..]);
            GetTree().Quit();
            return;
        }
        // co-op host: the lobby's players get the game now, while this one waits on its key (nothing moves meanwhile);
        // the lobby tests (--autostart/--autoready) go on by themselves
        bool coopAuto = ScpcbD.Net.CoopNet.Active && ScpcbD.Core.CmdArgs.All.Any(a => a == "--autoready" || a.StartsWith("--autostart="));
        for (int f = 0; !coopWait && !_loadScreen.Done && !(ScpcbD.Core.CmdArgs.All.Contains("--menustart") && f > 300) && !(coopAuto && f > 60); f++) await Frames(1);
        tree.Paused = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
        _loadScreen.GetParent().QueueFree();
        _loadScreen = null;
        _loading = false;
    }
    CbDecal? _testDecal; int _kneelF;
    bool _intro, _chaosBreached;

    public override void _UnhandledInput(InputEvent e)
    {
        if (_inMenu || _loading) return;
        if (SpectateInput(e)) return;
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape, Echo: false } && _pause != null && _screens?.Open != true && _player.KillTimer >= 0 && !_inventory.InvOpen && Scp294Ui.Instance?.Open != true)
        {
            _pause.Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }
        if ((e is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true } or InputEventAction { Pressed: true }) && _pause is { Open: false })   // a quick save/load bound to a mouse button or a pad button too
        {
            if (e.IsAction("quick_save")) { TrySave(); return; }
            if (e.IsAction("quick_load")) { QuickLoad(); return; }
        }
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
    DoorNode? _dvDoor;
    ScpcbD.World.Npcs.NpcHuman? _dgGuard;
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
    PlayerGun _gun = null!;
    float _testInjuries;
    float? _roomCamPitch;
    ScpcbD.World.Npcs.NpcHuman? _rtNpc;

    /// <summary>--routetest=<room>:x,z:x,z (room-local CB units): a Class-D plans a route from the first spot to the second and walks it; logged.</summary>
    /// <summary>--doorpair: checks the lockroom pair moves together (NPC open, player press, timer close).</summary>
    Vector3 _173dir = Vector3.Forward;
    void DoorPairTest()
    {
        if (_frames == 5 && ScpcbD.Core.CmdArgs.All.Contains("--cp-lockdown"))
        {
            // test hook: both checkpoints in lockdown from the start (079's lever up, SCP-008 open), to
            // watch NPCs read the monitor and go and find the control room
            if (_events.Find("room2sl") is { } esl) esl.State3 = 1;
            foreach (var r in _facility.Layout.Rooms)
                if (r.Template.Name is "checkpoint1" or "checkpoint2")
                    for (int i = 0; i < 2; i++) if (_facility.DoorFor(r.RoomDoors[i]) is { } d) d.Locked = true; // the pair the event locks
            GD.Print("[TEST] checkpoints locked down");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--doorpair") && _frames is 100 or 101 or 400 or 401 or 700 or 701 or 1000)
        {
            // interlock check: an NPC opens one side, the player presses the other, the timer runs out
            var d = _facility.Doors.FirstOrDefault(x => x.LinkedDoor != null && x.Data.Room?.Template.Name.StartsWith("lockroom") == true);
            if (d != null)
            {
                var o = d.LinkedDoor!;
                if (_frames == 101) d.NpcOpen();
                if (_frames == 401) o.Use(null, false);
                if (_frames == 701) { o.TimerState = 1; }
                GD.Print($"doorpair t={_frames} {d.Data.Room!.Template.Name}: A open={d.Open} timer={d.TimerState:0}  B open={o.Open} timer={o.TimerState:0}");
            }
        }
    }

    /// <summary>--doorsweep: every doorway on the map probed across (room geometry and props, doors
    /// left out), and those whose clear opening is narrower than an NPC's collision sphere listed
    /// (room2gw's jammed door, user report 2026-12-10). Quits when done.</summary>
    void DoorSweep()
    {
        if (_frames != 150 || !ScpcbD.Core.CmdArgs.All.Contains("--doorsweep")) return;
        var space = GetWorld3D().DirectSpaceState;
        int n = 0, tight = 0;
        var byRoom = new System.Collections.Generic.Dictionary<string, int>();
        foreach (var dn in _facility.Doors)
        {
            var d = dn.Data;
            if (d.Kind == 3 || dn.IsElevatorDoor != 0) continue;
            n++;
            var al = ScpcbD.Sim.Map.MapGenerator.RotY(new System.Numerics.Vector3(0, 0, 1), d.Angle);
            var along = new Vector3(al.X, 0, -al.Z).Normalized();
            var side = along.Cross(Vector3.Up);
            var c = Units.FromBlitz(d.X, d.Y, d.Z);
            // clear lines across the doorway (0.6 m each way along the passage), every 5 cm sideways,
            // counted out from the middle each way until one is blocked
            bool Clear(int i)
            {
                var o = c + side * (i * 0.05f);
                foreach (float h in new[] { 0.3f, 1.0f, 1.6f })
                    if (space.CastHits(ScpcbD.Core.Ray.Q(o + Vector3.Up * h - along * 0.6f, o + Vector3.Up * h + along * 0.6f, 1u | ScpcbD.World.DoorNode.PlayerOnlyLayer))) return false;
                return true;
            }
            int best = 0;
            if (Clear(0)) { best = 1; for (int i = 1; i <= 40 && Clear(i); i++) best++; for (int i = -1; i >= -40 && Clear(i); i--) best++; }
            float width = best * 0.05f;
            if (width < 1.3f) { (along, side) = (side, along); int b2 = 0; if (Clear(0)) { b2 = 1; for (int i = 1; i <= 40 && Clear(i); i++) b2++; for (int i = -1; i >= -40 && Clear(i); i--) b2++; } GD.Print($"doorsweep: #{d.Index} other axis {b2 * 0.05f:0.00} m, angle {d.Angle}, y {d.Y:0.0}"); (along, side) = (side, along); }
            if (width < 1.3f)
            {
                tight++;
                string rn = d.Room?.Template.Name ?? "?";
                byRoom[rn] = (byRoom.TryGetValue(rn, out int bc) ? bc : 0) + 1;
                GD.Print($"doorsweep: tight {width:0.00} m door #{d.Index} in {rn} at ({d.X:0.0},{d.Z:0.0}) key {d.KeyCard} kind {d.Kind}");
            }
        }
        GD.Print($"doorsweep: {n} doorways, {tight} under 1.3 m; by room: " + string.Join(", ", byRoom.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
        GetTree().Quit();
    }

    readonly System.Collections.Generic.List<ScpcbD.World.Npcs.NpcHuman> _rtCrowd = new();
    void RouteTest()
    {
        var ra = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--routetest="));
        if (ra == null) return;
        var q = ra[12..].Split(':');
        // name#k: the k-th room of that name (0-based)
        var rname = q[0].Split('#'); int rk = rname.Length > 1 ? int.Parse(rname[1]) : 0;
        var room = q[0].StartsWith("event=") ? _events.Find(q[0][6..])?.Room : _facility.Layout.Rooms.Where(r => r.Template.Name == rname[0]).Skip(rk).FirstOrDefault();
        if (room != null && _frames == 60) GD.Print($"routetest room {room.Template.Name}#{rk} broken={room.Extra.ContainsKey("brokenDoor")} of {_facility.Layout.Rooms.Count(r => r.Template.Name == rname[0])}; jammed: {string.Join(",", _facility.Layout.Rooms.Where(r => r.Template.Name == rname[0]).Select((r, i) => r.Extra.ContainsKey("brokenDoor") ? i.ToString() : null).Where(v => v != null))}");
        if (room == null) { if (_frames == 60) GD.Print("routetest: no such room"); return; }
        Vector3 At(string t)
        {
            var v = t.Split(','); const float RSc = ScpcbD.Formats.RMesh.RoomScale;
            var lp = ScpcbD.Sim.Map.MapGenerator.RotY(new System.Numerics.Vector3(float.Parse(v[0]) * RSc, 0, float.Parse(v[1]) * RSc), room.Angle);
            return Units.FromBlitz(room.X + lp.X, room.Y + lp.Y, room.Z + lp.Z);
        }
        if (_frames == 60)
        {
            var role = ScpcbD.Core.CmdArgs.All.Contains("--routerole=scientist") ? ScpcbD.World.Npcs.HumanRole.Scientist : ScpcbD.Core.CmdArgs.All.Contains("--routerole=guard") ? ScpcbD.World.Npcs.HumanRole.Guard : ScpcbD.World.Npcs.HumanRole.ClassD;
            _rtNpc = ScpcbD.World.Npcs.NpcHuman.All.FirstOrDefault(h => h.Autonomous && !h.IsDead && h.Role == role);
            if (_rtNpc == null) return;
            _rtNpc.GlobalPosition = At(q[1]) + Vector3.Up * 0.7f;
            _player.Teleport(At(q[1]) + new Vector3(0, 0.05f, 0), 0);
            _facility.PlayerRoom = room;
        }
        if (_frames == 61 && ScpcbD.World.Npcs.Population.GraphFor(_player) is { } wg)
        {
            const float RSc = ScpcbD.Formats.RMesh.RoomScale;
            string Loc(ScpcbD.World.Waypoint w) { var d = new System.Numerics.Vector3(w.B.X - room.X, 0, w.B.Z - room.Z); var l = ScpcbD.Sim.Map.MapGenerator.RotY(d, -room.Angle); return $"({l.X / RSc:0},{l.Z / RSc:0}){(w.Door != null ? "D" : "")}"; }
            var mine = wg.All.Where(w => w.Room == room).ToList();
            foreach (var w in mine) GD.Print($"wp {Loc(w)} y{(w.B.Y - room.Y) / RSc:0} -> " + string.Join(" ", w.Connected.Where(c => c != null).Select(c => Loc(c!))));
        }
        // --routecrowd=N: N more Class-D (fresh, in a group) sent the same way at the same time
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--routecrowd=")) is { } rc)
        {
            if (_frames == 61)
            {
                int cn = int.Parse(rc[13..]);
                for (int i = 0; i < cn; i++)
                    if (ScpcbD.World.Npcs.Population.SpawnTest(ScpcbD.World.Npcs.HumanRole.ClassD, At(q[1]) + new Vector3((i % 3 - 1) * 0.8f, 0.3f, (i / 3 + 1) * 0.8f), $"C{i}", room.Zone == 0) is { } h) _rtCrowd.Add(h);
            }
            if (_frames == 200) foreach (var h in _rtCrowd) h.TestGo(At(q[2]));
            if (_frames > 200 && _frames % 70 == 0 && _frames < 200 + 70 * 40)
                GD.Print($"crowd t={(_frames - 200) / 70}s: " + string.Join(" ", _rtCrowd.Select(h => { var l = h.GlobalPosition - Units.FromBlitz(room.X, room.Y, room.Z); return $"{h.Name}:{h.GoalName[..3]}({l.X:0.0},{l.Z:0.0})d{h.GlobalPosition.DistanceTo(At(q[2])):0.0}"; })));
        }
        // --routeprobe=x,z0,z1: which of the lines across x (room-relative metres, z0..z1 every 5 cm,
        // 0.3-1.6 m up) are clear for 0.6 m either side (maps a doorway's open part)
        if (_frames == 61 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--routeprobe=")) is { } rp)
        {
            var v = rp[13..].Split(',').Select(float.Parse).ToArray();
            var c0 = Units.FromBlitz(room.X, room.Y, room.Z);
            var sb = new System.Text.StringBuilder($"probe x={v[0]}: ");
            for (float z = v[1]; z <= v[2] + 0.001f; z += 0.05f)
            {
                bool clear = true;
                foreach (float h in new[] { 0.3f, 1.0f, 1.6f })
                    if (GetWorld3D().DirectSpaceState.CastHits(ScpcbD.Core.Ray.Q(c0 + new Vector3(v[0] - 0.6f, h, z), c0 + new Vector3(v[0] + 0.6f, h, z), 1u | ScpcbD.World.DoorNode.DoorLayer))) clear = false;
                sb.Append(clear ? '.' : '#');
            }
            GD.Print(sb.ToString());
        }
        if (_frames == 62 && _rtNpc != null)
        {
            var pts = _rtNpc.TestGo(At(q[2]));
            GD.Print($"routetest {room.Template.Name} angle {room.Angle}: {pts.Count} points: " + string.Join(" ", pts.Select(p => { var l = p - Units.FromBlitz(room.X, room.Y, room.Z); return $"({l.X:0.0},{l.Z:0.0})"; })));
        }
        if (_frames == 200 && _rtNpc != null && ScpcbD.Core.CmdArgs.All.Contains("--route049"))
        {
            // flight test: SCP-049 appears 6 m ahead of the walker
            var at = _rtNpc.GlobalPosition + _rtNpc.Forward3() * 6f;
            var n = _events.Spawn049Public(new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters + new Vector3(0, 0.5f, 0));
            n.State = 2;
        }
        if (_rtNpc != null && _frames > 62 && _frames % 35 == 0 && _frames < 62 + 70 * 30)
        {
            var l = _rtNpc.GlobalPosition - Units.FromBlitz(room.X, room.Y, room.Z);
            GD.Print($"routetest t={_frames}: at ({l.X:0.0},{l.Z:0.0}) left {_rtNpc.RouteLeft} goal {_rtNpc.GoalName} spd {_rtNpc.CurrSpeed:0.000} dGoal {_rtNpc.GlobalPosition.DistanceTo(At(q[2])):0.0} next ({(_rtNpc.RouteNext - Units.FromBlitz(room.X, room.Y, room.Z)).X:0.0},{(_rtNpc.RouteNext - Units.FromBlitz(room.X, room.Y, room.Z)).Z:0.0}) hit {(_rtNpc.GetSlideCollisionCount() > 0 && _rtNpc.GetSlideCollision(0).GetCollider() is Node hn ? hn.Name + "/" + hn.GetParent()?.Name : "-")} yaw {_rtNpc.Rotation.Y * 57.3f:0}");
        }
    }

    /// <summary>Save/load tests: how many of each NPC class are alive in the tree (SCPs that vanish on a reload show here).</summary>
    /// <summary>--loadchain: static fields (and their collections) that hold freed Godot objects or nodes outside the
    /// tree - what keeps the last scene alive after a load.</summary>
    static string StaleStatics()
    {
        var hits = new System.Collections.Generic.List<(string, int)>();
        var grew = new System.Collections.Generic.List<string>();
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
        static bool Stale(object? o) => o is GodotObject g && (!GodotObject.IsInstanceValid(g) || g is Node n && !n.IsInsideTree());
        foreach (var t in typeof(GameRoot).Assembly.GetTypes())
        {
            if (t.ContainsGenericParameters) continue;
            foreach (var f in t.GetFields(F))
            {
                if (f.IsLiteral) continue;
                object? v; try { v = f.GetValue(null); } catch { continue; }
                int n = 0, total = 0;
                if (Stale(v)) n = 1;
                else if (v is System.Collections.IDictionary d) foreach (System.Collections.DictionaryEntry e in d) { total++; if (Stale(e.Key) || Stale(e.Value) || e.Value is System.Collections.IEnumerable ie && e.Value is not string && ie.Cast<object>().Any(Stale)) n++; }
                else if (v is System.Collections.IEnumerable en && v is not string) foreach (var o in en) { total++; if (Stale(o)) n++; }
                if (n > 0) hits.Add(($"{t.Name}.{f.Name} {n}/{System.Math.Max(total, 1)}", n));
                // growth since the last load: collection sizes and event subscriber counts
                int size = v is System.Delegate dg ? dg.GetInvocationList().Length : v is System.Collections.ICollection c ? c.Count : -1;
                if (size < 0) continue;
                string key = $"{t.Name}.{f.Name}";
                if (_lcSizes.TryGetValue(key, out int was) && size > (v is System.Delegate ? was : was + 2)) grew.Add($"{key} {was}->{size}{(v is System.Delegate ? " (event)" : "")}");
                _lcSizes[key] = size;
            }
        }
        return string.Join("; ", hits.OrderByDescending(h => h.Item2).Select(h => h.Item1)) + " | grew: " + string.Join("; ", grew);
    }
    static readonly System.Collections.Generic.Dictionary<string, int> _lcSizes = new();

    string NpcCensus() => string.Join(" ", GetTree().Root.FindChildren("*", "", true, false).OfType<Node3D>()
        .Where(n => n.GetType().Namespace == "ScpcbD.World.Npcs" && !n.IsQueuedForDeletion() && n.GetType().Name != "NpcHuman")
        .GroupBy(n => n.GetType().Name).OrderBy(g => g.Key).Select(g => $"{g.Key}x{g.Count()}"));

    /// <summary>--teslanpc: six Class-D sent one after another through the nearest tesla gate (player watching from 7 m).</summary>
    void TeslaNpcTest()
    {
        if (!ScpcbD.Core.CmdArgs.All.Contains("--teslanpc")) return;
        var gates = ScpcbD.Game.Events.EventSystem.TeslaGates;
        if (_frames == 20)
        {
            // gates register when their event first runs: run near one
            var ev = _events.Find("room2tesla");
            if (ev != null) _player.Teleport(Units.FromBlitz(ev.Room.X, ev.Room.Y + 0.05f, ev.Room.Z) + Vector3.Up * 0.0f, 0);
        }
        if (_frames == 60 && gates.Count > 0)
        {
            var g = gates.OrderBy(x => x.Centre.DistanceTo(_player.GlobalPosition)).First();
            var side = g.Along.Cross(Vector3.Up);
            _player.Teleport(g.Centre - g.Along * 7 + Vector3.Up * 0.05f, Mathf.Atan2(g.Along.X, g.Along.Z) + Mathf.Pi);
            var ds = ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Autonomous && !h.IsDead && h.Role == ScpcbD.World.Npcs.HumanRole.ClassD).Take(6).ToList();
            // none roaming yet (the population comes later in a run): its own
            for (int i = ds.Count; i < 6; i++)
                if (ScpcbD.World.Npcs.Population.SpawnTest(ScpcbD.World.Npcs.HumanRole.ClassD, g.Centre - g.Along * (3.5f + i * 1.4f), $"T{i}", false) is { } nh) ds.Add(nh);
            for (int i = 0; i < ds.Count; i++)
            {
                ds[i].GlobalPosition = g.Centre - g.Along * (3.5f + i * 1.4f) + side * ((i % 2) - 0.5f) * 0.6f + Vector3.Up * 0.7f;
                ds[i].GoVia(g.Centre - g.Along * 1.5f, g.Centre + g.Along * 4f, g.Centre + g.Along * 9f);
                if (ScpcbD.Core.CmdArgs.All.Contains("--teslapanic")) ds[i].Fear = 100;   // post-breach: terrified
            }
            GD.Print($"teslanpc: {ds.Count} Class-D sent through gate in {g.E.Room.Template.Name}");
        }
        if (_frames == 60 + 70 * 25)
        {
            int dead = 0, through = 0;
            var g = gates.OrderBy(x => x.Centre.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Role == ScpcbD.World.Npcs.HumanRole.ClassD))
            {
                if (g == null || h.GlobalPosition.DistanceTo(g.Centre) > 40) continue;
                if (h.IsDead) dead++; else if ((h.GlobalPosition - g.Centre).Dot(g.Along) > 0) through++;
            }
            GD.Print($"teslanpc result: {through} through, {dead} killed");
        }
    }

    /// <summary>--npclineup=<prefix>[:start]: six variant skins (m_d, m_s, f_d, f_s, g) side by side 2.6 m in
    /// front of the player, facing them, standing still (to look at the skins).</summary>
    void NpcLineup()
    {
        var arg = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--npclineup="));
        if (arg == null || _frames != 20) return;
        var spec = arg[12..].Split(':');
        int start = spec.Length > 1 ? int.Parse(spec[1]) : 0;
        var dir = ScpcbD.Core.GamePaths.Res("res://assets/annex/npc");
        var files = System.IO.Directory.GetFiles(dir, spec[0] + "*.jpg").Select(System.IO.Path.GetFileName).OrderBy(x => x).Skip(start).Take(6).ToList();
        var fwd = -_player.Camera.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
        var side = fwd.Cross(Vector3.Up);
        for (int i = 0; i < files.Count; i++)
        {
            var kind = files[i]!.StartsWith("f_") ? ScpcbD.World.Npcs.NpcHuman.Kind.Clerk : files[i]!.StartsWith("g_") ? ScpcbD.World.Npcs.NpcHuman.Kind.Guard : ScpcbD.World.Npcs.NpcHuman.Kind.ClassD;
            var n = new ScpcbD.World.Npcs.NpcHuman { Type = kind, Name = files[i]!, Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
            AddChild(n);
            n.Reskin(files[i]!);
            n.State = 99;
            n.GlobalPosition = _player.GlobalPosition + fwd * 2.6f + side * ((i - (files.Count - 1) / 2f) * 0.8f) + Vector3.Up * ((kind == ScpcbD.World.Npcs.NpcHuman.Kind.Guard ? 0.2f : 0.32f) * Units.BlitzToMeters - 0.3f);
            n.Yaw = Mathf.RadToDeg(Mathf.Atan2(fwd.X, fwd.Z));
            n.Animate(kind == ScpcbD.World.Npcs.NpcHuman.Kind.Guard ? 77 : 210, kind == ScpcbD.World.Npcs.NpcHuman.Kind.Guard ? 201 : 235, 0.1f);
        }
        GD.Print($"npclineup: {string.Join(", ", files)}");
    }

    /// <summary>--punchtest: two Class-D 3 m in front of the player, side on, the first attacks the second.</summary>
    System.Collections.Generic.List<ScpcbD.World.Npcs.NpcHuman>? _spar;
    void PunchTest()
    {
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a == "--punchtest" || a.StartsWith("--punchtest=")) is not { } pt) return;
        // (--punchtest=KIND[,BLOW]: classd, scientist, guard, rifle; a blow 0-7, else as they come; a third word: they stand and spar)
        var how = (pt.Length > 12 ? pt[12..] : "classd").Split(','); if (how.Length > 1) ScpcbD.World.Npcs.NpcHuman.TestBlow = int.Parse(how[1]);
        var who = how[0] switch { "scientist" => ScpcbD.World.Npcs.HumanRole.Scientist, "guard" or "rifle" => ScpcbD.World.Npcs.HumanRole.Guard, _ => ScpcbD.World.Npcs.HumanRole.ClassD };
        if (_spar is { } sp)
        {
            // (sparring: both stand there, one throws each blow in turn at the other)
            foreach (var q in sp) { q.State = 99; q.AnimByMotion = true; q.Velocity = Vector3.Zero; }
            if (_frames % 50 == 0) { ScpcbD.World.Npcs.NpcHuman.TestBlow = (_frames / 50 - 1) % 7; int b = ScpcbD.World.Npcs.NpcHuman.TestBlow; sp[0].StartPunch(sp[1].GlobalPosition + Vector3.Up * (sp[1].Type == ScpcbD.World.Npcs.NpcHuman.Kind.Guard ? 1.0f : 0.78f), b == 4, () => sp[1].Flinch(sp[0].GlobalPosition, b == 4), sp[1]); }
            return;
        }
        if (_frames > 30 && _frames % 70 == 0)
            foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition) < 6))
                GD.Print($"punchtest t={_frames}: {h.Name} {h.BrainState} pack {h.Pack.Count}; player sees body {_inventory.ClosestBody?.Body.Name ?? "-"}");
        if (_frames != 30) return;
        var ds = ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Autonomous && !h.IsDead && h.Role == who).Take(2).ToList();
        if (ds.Count < 2) { GD.Print("punchtest: not enough Class-D"); return; }
        var fwd = -_player.Camera.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
        var side = fwd.Cross(Vector3.Up);
        var c = _player.GlobalPosition + fwd * 2.2f + Vector3.Up * 0.04f;
        ds[0].GlobalPosition = c - side * 0.5f; ds[1].GlobalPosition = c + side * 0.5f;
        ScpcbD.World.Npcs.Population.Give(ds[1], "Level 3 Key Card", "key3");
        if (how[0] == "guard") foreach (var q in ds) q.Pack.RemoveAll(i => ScpcbD.World.Guns.IsGun(i.Data.TempName)); foreach (var q in ds) q.Stamina = 100;
        ds[1].Health = how.Length > 1 ? 400 : 40; // goes down after a couple of punches
        if (how.Length > 2) { _spar = ds; var l = (ds[1].GlobalPosition - ds[0].GlobalPosition).Normalized(); ds[0].Yaw = Mathf.RadToDeg(Mathf.Atan2(-l.X, -l.Z)); ds[1].Yaw = ds[0].Yaw + 180; ds[0].GlobalPosition -= l * 0.05f; return; }
        ds[0].Attack(ds[1]);
        GD.Print($"punchtest: {ds[0].Name} attacks {ds[1].Name}");
    }

    /// <summary>--gun[=fireFrame[,count]]: a P90 in hand at frame 8; from fireFrame it fires bursts at whoever
    /// is nearest (--gunat=human|mtf|wall turns the player toward one), logging hits (--gunlog).</summary>
    void GunTest()
    {
        var ga = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a == "--gun" || a.StartsWith("--gun="));
        if (ga == null) return;
        if (_frames == 8)
        {
            var it = _facility.SpawnItem(ScpcbD.World.Guns.P90Name, ScpcbD.World.Guns.P90, 0, 0, 0);
            it.Data.State = ScpcbD.World.Guns.P90Mag; it.Data.State2 = 100;
            _inventory.PickItem(it);
            _inventory.SelectedItem = it;
            GD.Print($"gun test: holding {it.Data.Name} {it.Data.State}/{it.Data.State2}");
        }
        var parts = ga.Length > 6 ? ga[6..].Split(',') : new[] { "200" };
        int fireAt = int.Parse(parts[0]), count = parts.Length > 1 ? int.Parse(parts[1]) : 30;
        var at = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--gunat="))?[8..];
        if (_frames == fireAt - 40 && at is "human" or "mtf")
        {
            Node3D? t = at == "human"
                ? ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Autonomous && !h.IsDead).OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault()
                : ScpcbD.World.Npcs.NpcMtf.All.Where(m => !m.IsDead).OrderBy(m => m.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            if (t != null)
            {
                if (t is ScpcbD.World.Npcs.NpcHuman th) { th.SetPhysicsProcess(false); }
                var fwd = -_player.Camera.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
                // the player's origin is 0.6 m above the floor; a human's sphere centre 0.64 (a guard's 0.4)
                float up = t is ScpcbD.World.Npcs.NpcHuman { Type: ScpcbD.World.Npcs.NpcHuman.Kind.Guard } or ScpcbD.World.Npcs.NpcMtf ? -0.2f : 0.04f;
                t.GlobalPosition = _player.GlobalPosition + fwd * 4 + Vector3.Up * up;
                if (t is ScpcbD.World.Npcs.NpcMtf tm) tm.SetPhysicsProcess(false);
                GD.Print($"gun test: target {t.Name} placed 4 m ahead");
            }
        }
        // the target stays frozen while it's shot at (it still takes the hits), then it's let go to react
        if (_frames == fireAt + count * 6 + 5 && at is "human" or "mtf")
        {
            foreach (var h in ScpcbD.World.Npcs.NpcHuman.All) if (!h.IsPhysicsProcessing()) { h.SetPhysicsProcess(true); GD.Print($"gun test: {h.Name} after: {h.BrainState}"); }
            foreach (var m in ScpcbD.World.Npcs.NpcMtf.All) if (!m.IsPhysicsProcessing()) { m.SetPhysicsProcess(true); GD.Print($"gun test: {m.Name} after: dead {m.IsDead} hp {m.Health:0} pack {m.Pack.Count}"); }
        }
        _gun.ForceTrigger = _frames >= fireAt && _frames < fireAt + count * 6;
        if (_frames == fireAt + count * 6 + 10) GD.Print($"gun test: fired {_gun.ShotsFired}, last hit {_gun.LastHit}, ammo {_inventory.SelectedItem?.Data.State}/{_inventory.SelectedItem?.Data.State2}");
        if (_frames == fireAt + count * 6 + 20) _gun.ForceReload = true;
        if (_frames == fireAt + count * 6 + 200) GD.Print($"gun test: after reload {_inventory.SelectedItem?.Data.State}/{_inventory.SelectedItem?.Data.State2}");
    }

    /// <summary>--takegun=alive|dead|ko: stand in front of the nearest guard and take his P90 (user 2026-12-13: the
    /// guard's hands should be empty after).</summary>
    ScpcbD.World.Npcs.NpcHuman? _tgGuard;
    void TakeGunTest(string how)
    {
        if (_frames == 60)
        {
            float bd = 1e9f;
            foreach (var h in ScpcbD.World.Npcs.NpcHuman.All)
                if (h.Type == ScpcbD.World.Npcs.NpcHuman.Kind.Guard && h.Autonomous && !h.IsDead && h.Gun != null && h.GlobalPosition.DistanceTo(_player.GlobalPosition) is var d && d < bd) { bd = d; _tgGuard = h; }
            GD.Print($"takegun: guard {_tgGuard?.Name ?? "-"}");
            if (_tgGuard == null) return;
            if (how == "dead") _tgGuard.Die(); else if (how == "ko") _tgGuard.KnockOut();
        }
        if (_tgGuard == null || _frames < 61 || _frames > 200) return;
        var g = _tgGuard;
        // keep the camera on him: 2.2 m in front, looking at the chest
        var fwd = g.GlobalBasis * Vector3.Forward; fwd.Y = 0; fwd = fwd.Normalized();
        var at = g.GlobalPosition + fwd * 2.2f;
        _player.Teleport(at with { Y = g.GlobalPosition.Y + 0.05f }, Mathf.Atan2(fwd.X, fwd.Z));
        if (_frames == 120)
        {
            if (how == "alive") { var gun = g.Gun!; g.Pack.Remove(gun); gun.Data.Picked = false; _inventory.PickItem(gun); g.PackChanged(); }
            else _inventory.LootBody(g);
            GD.Print($"takegun: taken, guard gun now {g.Gun?.Data.Name ?? "none"}");
        }
        if (_frames == 110 || _frames == 190)
        {
            var pel = g.BonePos("Torso") ?? default; var l = g.BonePos("Hand.L") ?? default; var rr = g.BonePos("Hand.R") ?? default;
            GD.Print($"takegun f{_frames}: hands above pelvis {l.Y - pel.Y:0.00}/{rr.Y - pel.Y:0.00}, apart {l.DistanceTo(rr):0.00} m");
        }
    }

    Vector2 _bagClickAt;
    /// <summary>--dblclick=<slot>: double-click an inventory slot through the real input path.</summary>
    void DoubleClickTest()
    {
        var ui = GetNode<InventoryUi>("Hud/InventoryUi");
        var pos = ui.SlotCentre(_dblSlot);
        int f = _frames - 20;
        if (_dragOut)
        {
            var outside = System.Environment.GetEnvironmentVariable("DRAGTO") is { } dt ? new Vector2(float.Parse(dt.Split(',')[0]), float.Parse(dt.Split(',')[1])) : new Vector2(100, 600);
            // --sortfirst: press SORT through the input path before the drag
            if (ScpcbD.Core.CmdArgs.All.Contains("--sortfirst") && f < 0 && ui.SortCentre() is { } sc)
            {
                if (f == -8) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = sc, GlobalPosition = sc });
                if (f == -6) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = sc, GlobalPosition = sc });
                if (f == -4) GD.Print($"dragout: sorted, slot{_dblSlot}={_inventory.Slots[_dblSlot]?.Data.Name ?? "-"}");
                return;
            }
            if (f == 0) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = pos, GlobalPosition = pos });
            if (f >= 1 && f <= 3) { var mid = pos.Lerp(outside, f / 3f); Input.ParseInputEvent(new InputEventMouseMotion { Position = mid, GlobalPosition = mid, ButtonMask = MouseButtonMask.Left }); }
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
        int free = _inventory.FreeSlot();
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
            int free = _inventory.FreeSlot();
            if (free >= 0) _inventory.Slots[free] = item;
            if (_hold == -2 && free >= 0) _hold = free;
        }
    }
    bool _useDoorTest;
    ScpcbD.World.Npcs.NpcHuman? _cpGuard;
    bool _topdown;
    int _shotFrame = 20;
    static readonly System.Collections.Generic.Dictionary<Node3D, Vector3> _gwLast = new();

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
    /// <summary>--shots079=DIR[:x,y,z,yaw,pitch;...]: pictures of SCP-079's room from set spots (rmesh units, eye position;
    /// yaw 0 looks down the stairs into the chamber), by a camera of its own, doors open.</summary>
    static readonly string? Shots079Dir = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--shots079="))?[11..];
    Camera3D? _cam079; int _i079; float[][]? _at079;
    void Shots079()
    {
        if (_frames < 40) return;
        var r = _facility.Layout.Rooms.First(x => x.Template.Name == "room079");
        var parts = Shots079Dir!.Split('@');
        if (_cam079 == null)
        {
            _at079 = parts[1].Split(';').Select(t => t.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray();
            foreach (var d in _facility.Doors.Where(d => d.Data.Room == r)) d.Open = true;
            _cam079 = new Camera3D { Fov = 75, Near = 0.05f, Environment = _player.Camera.Environment }; AddChild(_cam079);
        }
        int f = _frames - 40;
        if (f % 60 == 0 && _i079 < _at079!.Length)
        {
            var v = _at079[_i079]; float k = ScpcbD.Formats.RMesh.RoomScale * Units.BlitzToMeters;
            var xf = ScpcbD.World.Room079Annex.Placement(r) * new Transform3D(new Basis(Vector3.Up, Mathf.Pi + Mathf.DegToRad(v[3])) * new Basis(Vector3.Right, Mathf.DegToRad(v[4])), new Vector3(v[0], v[1], -v[2]) * k);
            _player.Teleport(xf.Origin + Vector3.Down * 0.9f, 0); _facility.PlayerRoom = r;
            _cam079.GlobalTransform = xf; _cam079.Current = true;
            // holes: rays all round from the spot, any that meet nothing
            var sp = GetWorld3D().DirectSpaceState; int miss = 0; var first = Vector3.Zero;
            for (int n = 0; n < 4000; n++)
            {
                float y = 1 - 2 * (n + 0.5f) / 4000, q = Mathf.Sqrt(1 - y * y), t = n * 2.399963f;
                var dir = new Vector3(q * Mathf.Cos(t), y, q * Mathf.Sin(t));
                if (sp.CastClear(ScpcbD.Core.Ray.Q(xf.Origin, xf.Origin + dir * 40, 1u | DoorNode.DoorLayer)) && miss++ == 0) first = ScpcbD.World.Room079Annex.Placement(r).Basis.Inverse() * dir;
            }
            GD.Print($"shots079 {_i079}: {miss} of 4000 rays meet nothing{(miss > 0 ? $", first (room-local) {first:0.00}" : "")}");
        }
        if (f % 60 == 59)
        {
            GetViewport().GetTexture().GetImage().SavePng($"{parts[0]}/{_i079:00}.png");
            if (++_i079 >= _at079!.Length) FastExit.Quit(GetTree());
        }
    }

    /// <summary>--roomwalk=NAME:x,y,z>x,y,z;...: for each leg (room-local metres, z as --roomnav prints it) an SCP-105 (a small
    /// body), a Class-D and an NTF agent walk it, passing through each other; who got there, how long it took, and where the
    /// others were last getting anywhere.</summary>
    sealed class Walker { public Node3D N = null!; public Vector3 To, Best; public float BestD = 999; public int BestAt, Leg, Done = -1; public string Who = ""; }
    System.Collections.Generic.List<Walker>? _walkers; int _walkFrom;
    void RoomWalk(string arg)
    {
        if (_frames < 100) return;
        if (ScpcbD.Net.CoopNet.IsClient) return;
        if (ScpcbD.Net.CoopNet.Active) { if (_walkFrom == 0) { if (_remotes.Values.All(x => x.Pc == null)) return; _walkFrom = _frames + 350; } if (_frames < _walkFrom) return; }   // once someone's in
        var parts = arg.Split(':'); var r = _facility.Layout.Rooms.First(x => x.Template.Name == parts[0]); var xf = ScpcbD.World.Room079Annex.Placement(r);
        const float K = Units.BlitzToMeters;
        Vector3 Pt(string t) { var v = t.Split(',').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return xf * new Vector3(v[0], v[1], -v[2]); }
        Vector3 Bz(Vector3 g) => new(g.X / K, g.Y / K, -g.Z / K);
        var ax = ScpcbD.Annex.Annex.Current!;
        if (_walkers == null)
        {
            _walkers = new();
            if (Scp173 != null) Scp173.Idle = 3;   // caged, every NTF unit goes to it instead
            _player.Teleport(xf * new Vector3(4.75f, -4.6f, 3.4f), 0); _facility.PlayerRoom = r;   // (out of everyone's way)
            bool ntf = ScpcbD.Core.CmdArgs.All.Contains("--walkntf");   // on their own: they shoot the others
            var legs = parts[1].Split(';');
            for (int i = 0; i < legs.Length; i++)
            {
                var ft = legs[i].Split('>'); var from = Pt(ft[0]); var to = Pt(ft[1]);
                if (!ntf)
                {
                var iris = ScpcbD.Annex.AnnexOmega7.MakeIris(ax, Bz(from + Vector3.Up * 0.4f));
                iris.DamageHook = (_, _, _) => true;
                _walkers.Add(new Walker { N = iris, To = to, Leg = i, Who = "105" });
                if (ScpcbD.World.Npcs.Population.SpawnTest(ScpcbD.World.Npcs.HumanRole.ClassD, from + Vector3.Up * 0.5f, "walker" + i, true) is { } cd)
                { cd.State = 99; cd.ScpTag = "test"; cd.NoGroup = true; cd.DamageHook = (_, _, _) => true; _walkers.Add(new Walker { N = cd, To = to, Leg = i, Who = "Class-D" }); }
                continue;
                }
                var m = _events.SpawnMtf(Bz(from + Vector3.Up * 0.4f)); var tb = Bz(to) + new Vector3(0, 0.1f, 0);
                m.Leader = null; m.PatrolRooms = _ => new System.Collections.Generic.List<Vector3> { tb };
                _walkers.Add(new Walker { N = m, To = to, Leg = i, Who = "NTF" });
            }
            foreach (var w in _walkers) ((CollisionObject3D)w.N).CollisionLayer = 0;
        }
        int t = _frames - (_walkFrom > 0 ? _walkFrom : 100);
        foreach (var w in _walkers)
        {
            if (w.Done >= 0 || !IsInstanceValid(w.N)) continue;
            if (w.N is ScpcbD.World.Npcs.NpcHuman h) { h.State = 99; ScpcbD.Annex.AnnexOmega7.Walk(h, w.To, 0.017f); }
            if (t % 35 == 0 && t < 1500 && ScpcbD.Core.CmdArgs.All.Contains("--walklog") && w.N is ScpcbD.World.Npcs.NpcHuman hl)
            { Vector3 L(Vector3 g) { var q = xf.AffineInverse() * g; return new Vector3(q.X, q.Y, -q.Z); } GD.Print($"walklog {w.Leg} {w.Who} t {t} at {L(hl.GlobalPosition):0.0} route {string.Join(" ", hl.TestRoute.Take(4).Select(b => L(new Vector3(b.X, b.Y, -b.Z) * K).ToString("0.0")))} {hl.BrainState} vel {hl.Velocity.Length():0.0}"); }
            if (t % 105 == 0 && ScpcbD.Core.CmdArgs.All.Contains("--walklog") && w.N is ScpcbD.World.Npcs.NpcMtf ml) { var q = xf.AffineInverse() * ml.GlobalPosition; GD.Print($"walklog {w.Leg} NTF t {t} at ({q.X:0.0},{q.Y:0.0},{-q.Z:0.0}) state {ml.State} path {ml.PathStatus}/{ml.PathLocation} timer {ml.PathTimer:0}"); }
            if (w.N is ScpcbD.World.Npcs.NpcMtf mp && t % 350 == 10 && t < 1800 && ScpcbD.Core.CmdArgs.All.Contains("--walklog")) GD.Print($"walkpath {w.Leg} t {t} idx {mp.PathLocation} cost {ScpcbD.World.WaypointGraph.LastLength:0}: " + string.Join(" ", mp.TestPath.Select(g => { var q = xf.AffineInverse() * g; return $"({q.X:0.0},{q.Y:0.0},{-q.Z:0.0})"; })));
            if (w.N is ScpcbD.World.Npcs.NpcMtf mr && t == 3) mr.PathTimer = 0;   // it planned a patrol before it had its goal
            if (w.N is ScpcbD.World.Npcs.NpcMtf mh && t == 1) GD.Print($"walklog {w.Leg} NTF leader {mh.Leader?.Name} patrol {mh.PatrolRooms != null} blitz goal {Bz(w.To)}");
            if (t % 7 != 0) continue;
            var p = w.N.GlobalPosition;
            if (new Vector2(p.X - w.To.X, p.Z - w.To.Z).Length() < (w.Who == "NTF" ? 2.2f : 1.0f) && Mathf.Abs(p.Y - w.To.Y) < 1.3f) { w.Done = t; w.N.QueueFree(); continue; }
            if (p.DistanceTo(w.Best) > 1.2f) { w.Best = p; w.BestAt = t; }   // still moving on
        }
        if (t < 70 * 40 && _walkers.Any(w => w.Done < 0)) return;
        foreach (var w in _walkers)
        {
            var l = w.Done < 0 && IsInstanceValid(w.N) ? xf.AffineInverse() * w.N.GlobalPosition : Vector3.Zero;
            GD.Print($"roomwalk leg {w.Leg} {w.Who}: " + (w.Done >= 0 ? $"there in {w.Done / 70f:0} s" : $"NOT THERE, at ({l.X:0.0},{l.Y:0.0},{-l.Z:0.0}), last moved on {(t - w.BestAt) / 70f:0} s ago" + (w.N is ScpcbD.World.Npcs.NpcHuman hr ? " route " + string.Join(" ", hr.TestRoute.Take(4).Select(q => { var e = xf.AffineInverse() * q; return $"({e.X:0.0},{e.Y:0.0},{-e.Z:0.0})"; })) : "") + (w.N is CharacterBody3D cb ? " touching " + string.Join(" ", Enumerable.Range(0, cb.GetSlideCollisionCount()).Select(i => { var c = cb.GetSlideCollision(i); var cl = xf.AffineInverse() * c.GetPosition(); var cn = xf.Basis.Inverse() * c.GetNormal(); return $"at ({cl.X:0.00},{cl.Y:0.00},{-cl.Z:0.00}) n ({cn.X:0.0},{cn.Y:0.0},{-cn.Z:0.0})"; })) : "")));
        }
        FastExit.Quit(GetTree());
    }

    /// <summary>--pathcompare: NTF ways between random rooms, CB's costs against the points' own: length and time.</summary>
    void PathCompare()
    {
        var g = _facility.GetWaypointGraph(GetWorld3D().DirectSpaceState); var rng = new System.Random(5); var path = new ScpcbD.World.Waypoint?[20];
        var rooms = _facility.Layout.Rooms.Where(r => r.Y == 0).ToList(); float a = 0, b = 0; int n = 0, longer = 0, worse = 0, lost = 0; double ta = 0, tb = 0, ma = 0, mb = 0;
        while (n < 400)
        {
            var r = rooms[rng.Next(rooms.Count)]; var q = rooms[rng.Next(rooms.Count)];
            var f = new Vector3(r.X, 0.3f, r.Z); var t = new Vector3(q.X, 0.1f, q.Z); if (r == q || f.DistanceTo(t) > 48) continue;
            n++; float la = 0, lb = 0; int sa = 0, sb = 0;
            foreach (bool cb in new[] { true, false })
            {
                ScpcbD.World.WaypointGraph.CbCosts = cb; ScpcbD.World.WaypointGraph.LastLength = 0;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); int st = g.FindPath(f, t, path, (_, _) => true);
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (cb) { sa = st; la = ScpcbD.World.WaypointGraph.LastLength; ta += ms; ma = System.Math.Max(ma, ms); } else { sb = st; lb = ScpcbD.World.WaypointGraph.LastLength; tb += ms; mb = System.Math.Max(mb, ms); }
            }
            if (sa != sb) lost++;
            if (sa == 1 && sb == 1) { a += la; b += lb; if (la > lb * 1.2f) longer++; if (lb > la * 1.01f) worse++; }
        }
        ScpcbD.World.WaypointGraph.CbCosts = false;
        GD.Print($"pathcompare: {n} pairs; total length CB {a:0} own {b:0}; CB over 20% longer on {longer}, own longer on {worse}; different result {lost}; ms avg {ta / n:0.00} -> {tb / n:0.00}, max {ma:0.0} -> {mb:0.0}");
        FastExit.Quit(GetTree());
    }

    /// <summary>--cage173: SCP-173 caged: guarded by a living NTF unit; the unit dead but the player watching; then unwatched.</summary>
    ScpcbD.World.Npcs.NpcMtf? _cageUnit; Vector3 _cageAt;
    void Cage173(int t)
    {
        if (Scp173 is not { } s) return;
        var cam = _player.GlobalPosition; var fwd = -_player.GlobalBasis.Z; const float K = Units.BlitzToMeters;
        Vector3 Bz(Vector3 g) => new Vector3(g.X, g.Y, -g.Z) / K;
        if (t == 0)
        {
            foreach (var m in ScpcbD.World.Npcs.NpcMtf.All.ToList()) m.QueueFree();
            // an open side of the player
            var eye = cam + Vector3.Up * 0.8f; float far = 0;
            for (int i = 0; i < 16; i++)
            {
                var dir = new Vector3(Mathf.Sin(i * Mathf.Tau / 16), 0, Mathf.Cos(i * Mathf.Tau / 16));
                var h = GetWorld3D().DirectSpaceState.Cast(Ray.Q(eye, eye + dir * 8, 1 | DoorNode.DoorLayer));
                float d = h.Count == 0 ? 8 : ((Vector3)h["position"]).DistanceTo(eye); if (d > far) { far = d; fwd = dir; }
            }
            GD.Print($"cage173 open {far:0.0} m"); _cageAt = cam + fwd * 2.5f;
            s.Visible = true; s.PlaceAt(Bz(_cageAt + Vector3.Up * 0.3f)); s.Idle = 2; s.Target = null;
        }
        if (t == 5) _cageUnit = _events.SpawnMtf(Bz(_cageAt + Vector3.Up * 0.4f));
        if (t is > 5 and < 500) { _cageUnit!.Idle = 1e6f; _cageUnit.Leader = null; }
        if (t < 1400) _player.BlinkTimer = 300;
        void Face(bool away) { var to = s.GlobalPosition - _player.GlobalPosition; _player.Teleport(_player.GlobalPosition, Mathf.Atan2(-to.X, -to.Z) + (away ? Mathf.Pi : 0)); _player.SetPitch(0); }
        if (t % 100 == 1) GD.Print($"cage173 t {t}: 173 {s.GlobalPosition:0.0} idle {s.Idle} loose {s.CageLoose:0}, player {_player.GlobalPosition:0.0} kill {_player.KillTimer}, unit {(_cageUnit != null && IsInstanceValid(_cageUnit) ? _cageUnit.GlobalPosition.ToString("0.0") : "-")} sees {s.PlayerSees()}");
        if (t == 10) Face(true);                                              // guarded, not watched: stays
        if (t == 500) { GD.Print($"cage173 guarded+unwatched 7 s: idle {s.Idle} target {(s.Target == _cageUnit ? "the unit" : "other")}"); _cageUnit!.TakeBullet(9999); }
        if (t == 495) Face(false);                                // unit dead, watched: stays
        if (t == 1000) { GD.Print($"cage173 unit dead {_cageUnit!.IsDead}, watched 7 s: idle {s.Idle} sees {s.PlayerSees()} (frustum {s.ModelInView()}, dist {s.GlobalPosition.DistanceTo(_player.GlobalPosition):0.0}, blocker '{s.SightBlocker()}') loose {s.CageLoose}"); Face(true); }
        if (t > 1000 && t < 1400 && s.Idle != 2) { GD.Print($"cage173 unwatched: broke out after {(t - 1000) / 70f:0.0} s, idle {s.Idle}"); FastExit.Quit(GetTree()); }
        if (t == 1400) { GD.Print($"cage173 unwatched 5.7 s: STILL IN, loose {s.CageLoose}"); FastExit.Quit(GetTree()); }
    }

    /// <summary>--roomnav=NAME: a plan of that room (first of its kind; room-local metres, 25 cm a character, +z CB's north up)
    /// where a body fits - '.' any, '+' only a small one (guard, NTF, clerk), '#' none, ' ' no floor, letters its path points -
    /// and every path link in it a body can't walk straight along.</summary>
    void RoomNav(string name)
    {
        var sp = GetWorld3D().DirectSpaceState; const float K = Units.BlitzToMeters;
        var rooms = _facility.Layout.Rooms.Where(x => x.Template.Name == name).ToList();
        GD.Print($"roomnav: {rooms.Count} x {name}");
        var small = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = 0.4f }, CollisionMask = 1 };
        var big = new PhysicsShapeQueryParameters3D { Shape = new SphereShape3D { Radius = 0.64f }, CollisionMask = 1 };
        var graph = _facility.GetWaypointGraph(sp);
        for (int ri = 0; ri < rooms.Count; ri++)
        {
            var r = rooms[ri]; var xf = ScpcbD.World.Room079Annex.Placement(r); var inv = xf.AffineInverse();
            var pts = graph.All.Where(w => { var l = inv * w.G3; return Mathf.Abs(l.X) < 8.6f && Mathf.Abs(l.Z) < 8.6f && Mathf.Abs(l.Y) < 6; }).ToList();
            if (ri == 0) foreach (float from in new[] { 1.0f, -0.4f, -2.2f })   // from above; then under the upper floors
            {
                GD.Print($"roomnav plan from y {from}: floor height in half metres below the door's, a-z");
                for (float z = -8.5f; z <= 8.5f; z += 0.25f)
                {
                    var sb = new System.Text.StringBuilder();
                    for (float x = -8.5f; x <= 8.5f; x += 0.25f)
                    {
                        int pi = pts.FindIndex(w => { var l = inv * w.G3; return Mathf.Abs(l.X - x) <= 0.125f && Mathf.Abs(l.Z - z) <= 0.125f; });
                        if (pi >= 0 && Mathf.Abs((inv * pts[pi].G3).Y - from) < 2.2f) { sb.Append('*'); continue; }
                        var top = xf * new Vector3(x, from, z);
                        var h = sp.Cast(ScpcbD.Core.Ray.Q(top, top + Vector3.Down * 7, 1));
                        if (h.Count == 0) { sb.Append(' '); continue; }
                        var fl = (Vector3)h["position"];
                        small.Transform = new Transform3D(Basis.Identity, fl + Vector3.Up * 0.46f); big.Transform = new Transform3D(Basis.Identity, fl + Vector3.Up * 0.70f);
                        sb.Append(sp.IntersectShape(small, 1).Count > 0 ? '#' : (char)(sp.IntersectShape(big, 1).Count > 0 ? 'a' + Mathf.Clamp((int)((r.Y * K - fl.Y) * 2 + 0.3f), 0, 12) : 'A' + Mathf.Clamp((int)((r.Y * K - fl.Y) * 2 + 0.3f), 0, 12)));
                    }
                    GD.Print($"roomnav {-z,5:0.0} {sb}");
                }
            }
            GD.Print($"roomnav room {ri}: {pts.Count} points");
            for (int i = 0; i < pts.Count; i++)
            {
                var w = pts[i]; var links = new System.Collections.Generic.List<string>();
                foreach (var c in w.Connected)
                {
                    if (c == null) continue;
                    int ci = pts.IndexOf(c); string nm = ci < 0 ? "out" : ((char)(ci < 26 ? 'A' + ci : 'a' + ci - 26)).ToString();
                    float Sweep(PhysicsShapeQueryParameters3D q, float up) { q.Transform = new Transform3D(Basis.Identity, w.G3 + Vector3.Up * up); q.Motion = c.G3 - w.G3; return sp.CastMotion(q)[0]; }
                    float a = Sweep(small, 0.25f), b = Sweep(big, 0.45f);
                    links.Add(nm + (a < 0.99f ? $"!{a:0.00}" : b < 0.99f ? $"~{b:0.00}" : ""));
                }
                var lp = inv * w.G3;
                GD.Print($"roomnav  {(char)(i < 26 ? 'A' + i : 'a' + i - 26)} ({lp.X:0.00},{lp.Y:0.00},{-lp.Z:0.00}) {(w.Door != null ? "door" : w.Approach != null ? "approach" : "point")} of {w.Room?.Template.Name}: {string.Join(" ", links)}");
            }
        }
        FastExit.Quit(GetTree());
    }

    /// <summary>--gundoor: at a plain door's button with nothing held, the P90, the tranquilizer pistol, then the gun put
    /// away: is the button in reach, and does pressing it work the door?</summary>
    void GunDoorTest()
    {
        int step = (_frames - 100) / 20, f = (_frames - 100) % 20;
        if (_frames < 100) return;
        if (_frames == 100)
        {
            _testDoor = _facility.Doors.Where(d => d.Data.Kind == 0 && d.Data.KeyCard == 0 && d.Data.Code == "" && !d.Locked && !d.Open && d.ButtonPicks[0] != null).OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
            if (_testDoor == null) { GD.Print("gundoor: no door"); FastExit.Quit(GetTree()); return; }
            GiveItems(new[] { "p90", "tranq027" });
            _player.Teleport(_testDoor.ToGlobal(Units.FromBlitz(0.35f, 0f, -0.55f)), _testDoor.Rotation.Y);
        }
        var names = new[] { null, "p90", "tranq027", null };
        if (step >= names.Length * 6) return;
        int turn = step / 6;   // 120 ticks a turn: time for the door to finish moving
        if (step % 6 == 0 && f == 1) _inventory.SelectedItem = names[turn] == null ? null : _inventory.Slots.FirstOrDefault(s => s?.Data.TempName == names[turn]);
        if (step % 6 == 1 && f == 0)
        {
            bool was = _testDoor!.Open, reach = _interaction.ClosestDoor == _testDoor;
            _interaction.Press();
            GD.Print($"gundoor: holding {_inventory.SelectedItem?.Data.TempName ?? "nothing"}{(names[turn] != null && _inventory.SelectedItem == null ? " (NOT GIVEN)" : "")}: button in reach {reach}, door {(was != _testDoor.Open ? "moved" : "stayed")}");
            if (turn == names.Length - 1) FastExit.Quit(GetTree());
        }
    }

    /// <summary>CB's menu seed: random letters/digits, 5..15 chars long, per Menu.bb's generator.</summary>
    double _spMax, _spT; int _spN;

    int _loadFrames;
    readonly System.Collections.Generic.List<Node3D> _lead = new();
    System.Collections.Generic.List<ScpcbD.Sim.Map.RoomInstance>? _walk; int _walkI, _walkN; float _walkWorst, _walkSum;
    public static readonly System.Diagnostics.Stopwatch QuitClock = new();
    void OnFastExit() { if (IsInstanceValid(this) && IsInsideTree()) _ExitTree(); }

    public override void _ExitTree()
    {
        ScpcbD.Core.FastExit.BeforeExit -= OnFastExit;
        ClearNetHooks();
        SaveData.Flush(); if (QuitClock.IsRunning) GD.Print($"quitmenu: GameRoot exit tree at {QuitClock.ElapsedMilliseconds} ms"); }

    static string RandomSeed()
    {
        var rng = new System.Random();
        int len = rng.Next(12, 16); // reaches every map a typed seed can (see MainMenu.RandomSeed)
        var chars = new char[len];
        for (int i = 0; i < len; i++) chars[i] = rng.Next(2) == 0 ? (char)('0' + rng.Next(10)) : (char)('a' + rng.Next(26));
        return new string(chars);
    }

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: gameroot)");
        StressTick(delta);   // --netstress
        ItemCheckTick();     // --itemcheck
        if (_loadFrames < 3 && ScpcbD.Core.LoadProf.On) GD.Print($"loadprof frame{_loadFrames + 1}: process {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0} ms physics {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0} ms, pipelines compiled: mesh {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsMesh)} surface {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSurface)} draw {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw)} spec {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSpecialization)}, objects {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame)} draws {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} | prof " + string.Join(", ", System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(ScpcbD.Core.Prof.Times, k => k.Value), 12).Select(k => $"{k.Key} {k.Value:0}"))); if (ScpcbD.Core.LoadProf.On) ScpcbD.Core.Prof.Times.Clear();
        // (from the menu the first frames are the loading screen's, before there's a map: counted from the map on, or nothing is ever put up; v0.27's invisible items, 2026-12-28)
        if (_loadFrames < 3 && _player == null) { }
        else if (_loadFrames < 3) { _loadFrames++; ScpcbD.Core.LoadTimer.Mark("frame" + _loadFrames); if (_loadFrames == 3) { ScpcbD.Core.LoadTimer.End(); ScpcbD.World.Decals.Capped = true; ScpcbD.Annex.ModelStore.Bake(); ScpcbD.Annex.AnnexMesh.LoadDone(); if (ScpcbD.Annex.Annex.Current is { } dax) ScpcbD.Annex.AnnexDetail.Check(dax); ScpcbD.Core.MemProf.Report("loaded", GetTree().Root); ScpcbD.Core.MemProf.Free(GetTree().Root); } }
        else if (ScpcbD.Core.MemProf.On && ++_loadFrames == 300) ScpcbD.Core.MemProf.Report("10 s in", GetTree().Root); // through the first frames drawn
        if (ScpcbD.Core.CmdArgs.All.Contains("--frame-spikes"))
        {
            // worst frame each second, and how many frames took over 20 ms (below 50 fps)
            _spMax = Mathf.Max(_spMax, delta); if (delta > 0.02) _spN++; _spT += delta;
            if (_spT >= 1) { GD.Print($"spikes: worst {_spMax * 1000:0.0} ms, {_spN} over 20 ms, phys {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.00} ms, proc {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.00} ms | " + string.Join(", ", ScpcbD.Core.Prof.Times.Concat(ScpcbD.Game.Events.EventSystem.ProfileTimes).Where(kv => kv.Key.StartsWith("(") || kv.Key == "Annex" || kv.Key == "Atmosphere").OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value:0}ms"))); ScpcbD.Core.Prof.Times.Clear(); ScpcbD.Game.Events.EventSystem.ProfileTimes.Clear(); _spMax = 0; _spN = 0; _spT = 0; }
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--render-stats") && Engine.GetProcessFrames() % 120 == 60)
            GD.Print($"render: draws {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} objects {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame)} prims {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} proc {Performance.GetMonitor(Performance.Monitor.TimeProcess)*1000:0.00}ms phys {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess)*1000:0.00}ms");
        if (_inMenu)
        {
            // --padmenutest (with --menu --menushot): the D-pad steps through the main menu and A clicks
            if (ScpcbD.Core.CmdArgs.All.Contains("--padmenutest"))
            {
                void Pad(JoyButton b, bool down) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = down, Device = 0 });
                int f = _frames + 1;
                if (f is 30 or 40 or 50) Pad(JoyButton.DpadDown, true);
                if (f is 32 or 42 or 52) { Pad(JoyButton.DpadDown, false); GD.Print($"padmenu: cursor at {GetViewport().GetMousePosition()}"); }
                if (f == 60) Pad(JoyButton.DpadUp, true);
                if (f == 62) { Pad(JoyButton.DpadUp, false); GD.Print($"padmenu: up -> cursor at {GetViewport().GetMousePosition()}"); }
                if (f == 70) Pad(JoyButton.A, true);
                if (f == 72) Pad(JoyButton.A, false);
            }
            // --menu --menushot=<png>: screenshot the menu (optionally on a tab) and quit
            if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--menushot=")) is { } ms && !ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--menushot-at=")) && ++_frames == 90)
            {
                GetViewport().GetTexture().GetImage().SavePng(ms[11..]);
                GetTree().Quit();
            }
            return;
        }
        if (_loading || _player == null) return; // (a check run like --annex-mapcheck quits before there's a player)
        if (!GetTree().Paused) _playTime += delta;
        UpdatePermadeath();
        var p = _player.GlobalPosition / Units.BlitzToMeters;
        int gx = Mathf.RoundToInt(p.X / 8f), gy = Mathf.RoundToInt(-p.Z / 8f);
        var here = _facility.PlayerRoom;
        if (ScpcbD.Annex.Annex.PhotoMode) { _hud.Visible = false; }   // a label photo: no debug lines over it
        _hud.Text = _hudBase + $"\nroom: {here?.Template.Name ?? "-"} ({gx},{gy})   106: {(Scp106 != null ? (Scp106.State > 0 ? $"under map, {Scp106.State / 70:0}s" : (Scp106.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters).ToString("0.0")) : "-")}   173: {(Scp173 != null ? (Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters).ToString("0.0") : "-")}   button: {(_interaction.ClosestDoor != null ? "Door" + _interaction.ClosestDoor.Data.Index : "-")}   item: {_inventory.ClosestItem?.Data.Name ?? "-"}   {_atmo.Describe()}   {Engine.GetFramesPerSecond()} fps\n{PopulationLine()}{AnnexHudLine()}";

        _frames++;
        if (_frames == 30) ScpcbD.Core.KeptPos.On = true; else if (_frames < 30) ScpcbD.Core.KeptPos.On = false; else if (_frames % 700 == 0 && ScpcbD.Core.KeptPos.Report() is { Length: > 0 } kr) GD.Print(kr);
        CoopBotsTick();
        NetTick();
        if (_frames % 35 == 0) ScpcbD.Player.DocCollection.Update(_inventory, _facility.Items);   // the Paper Trail achievement
        if (_dumpAfterLoad && _frames == 3) { _dumpAfterLoad = false; StateDump.Write($"load{_reloads}", this, _facility); }   // --statedump: a few frames after a load
        if (_frames == 60 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--slidebench=")) is { } sb)
            AddChild(new ScpcbD.Tools.SlideBench
            {
                Name = "SlideBench",
                Points = sb[13..].Split(';').Select(t => t.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).Select(v => new Vector3(v[0], v[1], v[2])).ToList(),
            });
        // CameraFogFar = 30 with goggles on; tram stations fog like every other room (user 2026-12-18)
        _atmo.FogFar = _player.WearingNightVision > 0 || _player.DarkEyes ? 30f : 6f;
        if (_useDoorTest) UseDoorTest();
        if (Shots079Dir != null) Shots079();
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--roomwalk=")) is { } rwk) RoomWalk(rwk[11..]);
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--aircheck")) is { } acf) AirCheck(acf.Length > 11 ? acf[11..] : "");
        if (_frames == 120 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--floorprobe=")) is { } fpr) { FloorProbe(fpr[13..]); ScpcbD.Core.FastExit.Quit(GetTree()); }
        if (_frames == 90 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--roomnav=")) is { } rnv) RoomNav(rnv[10..]);
        GetUpCheckTick(); TunnelLookTick(); HallTourTick(); HallWalkTick(); WalkAuditTick(); FloorMapTick(); StairWalkTick(); CatwalkScpTick(); DoorTestTick(); NameTestTick(); Test037Tick(); TrailerTick(1f);
        if (_frames == 120 && ScpcbD.Core.CmdArgs.All.Contains("--streamcheck"))
        {
            var bad = _facility.Streamer.Audit();
            GD.Print($"streamcheck '{_facility.Layout.Seed}': {_facility.Streamer.Total} streamed, {bad.Count} reach further than they are drawn");
            foreach (var b in bad) GD.Print("streamcheck BAD " + b);
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--gundoor")) GunDoorTest();
        if (_dblSlot >= 0 && _frames >= 10 && _frames <= 90 && (_frames >= 20 || ScpcbD.Core.CmdArgs.All.Contains("--sortfirst"))) DoubleClickTest();
        if (_frames == 4 && (_gotoItem != null || _gotoDoor >= 0)) GotoTest();
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--takegun=")) is { } tg) TakeGunTest(tg[10..]);
        if (_keypadTest != null) KeypadTest();
        if (_frames == _blinkAt) { _player.BlinkTimer = 0; GD.Print($"blink at {_frames}, 173 dist {Scp173?.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.00}"); }
        if (_blinkAt > 0 && _frames == _blinkAt + 40) GD.Print($"after blink: killTimer {_player.KillTimer:0.0} msg \"{_player.DeathMsg}\" 173 dist {Scp173?.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.00}");
        if (_log173 && _frames % 300 == 0 && Scp173 != null)
            GD.Print($"t={_frames / 60}s 173 at {Scp173.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} dist {Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} room {_facility.RoomAt(Scp173.GlobalPosition)?.Template.Name ?? "-"} killTimer {_player.KillTimer:0}");
        // --tesla-run[=walk]: hold sprint (or walk) and forward through the first tesla gate, through the
        // real input path; logs where the player is when it fires and whether it kills
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--tesla-run")) is { } tr && Scp173 != null)
        {
            var r = _facility.Layout.Rooms.Find(x => x.Template.Name.StartsWith("room2tesla") && _events.Find("room2tesla", x) != null);
            if (r != null && _frames == 30)
            {
                Scp173.Idle = 3; // out of the way
                var o5 = r.Objects[5]; var o2 = r.Objects[2];
                var dir = new Vector2(o2.X - o5.X, -(o2.Z - o5.Z));
                _player.Teleport(Units.FromBlitz(o5.X, 0.02f, o5.Z), Mathf.Atan2(-dir.X, -dir.Y));
                GD.Print($"teslarun: {r.Template.Name} from {o5} to gate {o2}, {(tr.EndsWith("walk") ? "walking" : "sprinting")}");
            }
            if (r != null && _frames == 40) { Input.ActionPress("move_forward"); if (!tr.EndsWith("walk")) Input.ActionPress("sprint"); }
            if (r != null && _frames > 40 && _frames < 400 && _frames % 5 == 0 && _events.Find("room2tesla", r) is { } te)
            {
                var pb = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
                GD.Print($"teslarun t={_frames}: gate {te.State} from-gate {new Vector2(pb.X - r.Objects[2].X, pb.Z - r.Objects[2].Z).Length():0.00} kill {_player.KillTimer:0}");
            }
            if (_frames == 400) { Input.ActionRelease("move_forward"); Input.ActionRelease("sprint"); }
        }
        if (_teslaTest && _frames == 30)
        {
            var r = _facility.Layout.Rooms.Find(x => x.Template.Name.StartsWith("room2tesla"));
            if (r != null) { var o = r.Objects[5]; _player.Teleport(Units.FromBlitz(o.X, 0.02f, o.Z), Mathf.DegToRad(r.Angle) + (r.Objects[5].Z < r.Objects[6].Z ? 0 : Mathf.Pi)); GD.Print($"tesla: player in {r.Template.Name}#{r.Index}"); }
        }
        if (_teslaTest && _frames > 30 && _frames < 400 && _frames % 2 == 0 && _player.KillTimer >= 0)
        {
            var r = _facility.Layout.Rooms.Find(x => x.Template.Name.StartsWith("room2tesla"))!;
            var to = Units.FromBlitz(r.Objects[2].X, _player.GlobalPosition.Y / Units.BlitzToMeters, r.Objects[2].Z);
            if (_player.GlobalPosition.DistanceTo(new Vector3(to.X, _player.GlobalPosition.Y, to.Z)) / Units.BlitzToMeters > _teslaStop * 8f / 2048f)
                _player.GlobalPosition = _player.GlobalPosition.MoveToward(new Vector3(to.X, _player.GlobalPosition.Y, to.Z), 0.1f);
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
        // --pd106: 106 put in front of the player in the pocket dimension, attacking (the swing that re-hit every tick under god mode)
        if (_pdTest > 0 && Scp106 != null && System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--pd106") >= 0)
        {
            if (_frames == 400) { Scp106.Idle = false; Scp106.State = -10; Scp106.GlobalPosition = _player.GlobalPosition + _player.GlobalBasis * new Vector3(0, 0, -1.2f) with { Y = 0 } + new Vector3(0, _player.GlobalPosition.Y - 0.3f, 0); }
            if (_frames > 400 && _frames % 70 == 0) GD.Print($"pd106 t={(_frames - 400) / 70}s dist {Scp106.GlobalPosition.DistanceTo(_player.GlobalPosition):0.0}m frame {Scp106.Frame:0.0} state {Scp106.State:0} idle {Scp106.Idle} room {_facility.PlayerRoom?.Template.Name}");
        }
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
        // --npcclimb: freeze the nearest person, stand in front of them and walk into them; logs the player's height
        if (ScpcbD.Core.CmdArgs.All.Contains("--npcclimb"))
        {
            if (_frames == 120)
            {
                var h = ScpcbD.World.Npcs.NpcHuman.All.Where(n => n.Autonomous && !n.IsDead && n.KnockedOut <= 0).OrderBy(n => n.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (h != null)
                {
                    h.SetPhysicsProcess(false); h.SetProcess(false); // (ProcessMode.Disabled would also take it out of physics)
                    var at = h.GlobalPosition + new Vector3(1.2f, -0.64f, 0);
                    _player.Teleport(at + Vector3.Down * 0.0f, Mathf.Pi / 2); // facing -x, towards the NPC
                    _climbY = _player.GlobalPosition.Y;
                    GD.Print($"npcclimb: {h.Name} at {h.GlobalPosition}, player {_player.GlobalPosition}");
                }
            }
            if (_frames > 125 && _frames < 420) Input.ActionPress("move_forward"); else if (_frames == 420) Input.ActionRelease("move_forward");
            if (_frames > 125 && _frames % 30 == 0 && _frames <= 450) GD.Print($"npcclimb t={_frames}: player y {_player.GlobalPosition.Y - _climbY:+0.00;-0.00} at {_player.GlobalPosition}");
        }
        // --goto-event=<name>: stand in the room of the first event with that name (room centre, facing +x)
        GunTest();
        Test966();
        PunchTest();
        NpcLineup();
        TeslaNpcTest();
        RouteTest();
        DoorSweep();
        if (_frames == 200 && ScpcbD.Core.CmdArgs.All.Contains("--pathcompare")) PathCompare();
        // --gate079[=dead|crashed]: remote door control on with SCP-079 up / unplugged / crashed, then its state through a save
        if (_frames == 100 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--gate079")) is { } g079)
        {
            if (g079.EndsWith("dead")) ScpcbD.Annex.AnnexScp079.Dead = true;
            if (g079.EndsWith("crashed")) ScpcbD.Player.Electronics.Crashed079 = true;
            var d = new System.Collections.Generic.Dictionary<string, string>(); ScpcbD.Annex.AnnexScp079.SaveState(d); var was = ScpcbD.Annex.AnnexScp079.Describe();
            ScpcbD.Annex.AnnexScp079.Dead = false; ScpcbD.Player.Electronics.Crashed079 = false; ScpcbD.Annex.AnnexScp079.LoadState(d);
            GD.Print($"gate079 saved '{was}' loaded '{ScpcbD.Annex.AnnexScp079.Describe()}'"); DoorNode.RemoteDoorOn = true;
        }
        if (_frames == 200 && ScpcbD.Core.CmdArgs.All.Any(x => x.StartsWith("--gate079"))) { GD.Print($"gate079 gate A state3 {_events.Find("gateaentrance")?.State3} exit1 {_events.Find("exit1")?.State3}"); FastExit.Quit(GetTree()); }
        if (_frames >= 100 && ScpcbD.Core.CmdArgs.All.Contains("--cage173")) Cage173(_frames - 100);
        // --arrivalcheck[=frame]: where new people may turn up, and who is shut in (Population.ArrivalCheck.cs); quits when done
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--arrivalcheck")) is { } arc && _frames == (arc.Length > 15 ? int.Parse(arc[15..]) : 200)) { ScpcbD.World.Npcs.Population.ArrivalCheck(); GetTree().Quit(); }
        // --navreach: can NPCs get into every SCP room (Population.Check.cs); quits when done
        if (_frames == 200 && ScpcbD.Core.CmdArgs.All.Contains("--navreach"))
        {
            var probe = ScpcbD.World.Npcs.NpcHuman.All.FirstOrDefault(h => IsInstanceValid(h))
                ?? ScpcbD.World.Npcs.Population.SpawnTest(ScpcbD.World.Npcs.HumanRole.ClassD, _player.GlobalPosition + Vector3.Right, "navprobe", true);
            if (probe != null) ScpcbD.World.Npcs.Population.NavReach(_facility, probe, GetWorld3D().DirectSpaceState);
            GetTree().Quit();
        }
        ButtonSweep();
        DoorOverlapAudit();
        DoorPairTest();
        if (_testInjuries > 0 && _frames % 140 == 0)
        {
            var drops = GetTree().Root.FindChildren("*", "MeshInstance3D", true, false).OfType<ScpcbD.World.CbDecal>().Where(d => d.Id is 15 or 16).ToList();
            GD.Print($"blood test t={_frames}: {drops.Count} drops, player feet y {_player.GlobalPosition.Y:0.00}" + (drops.Count > 0 ? $", last at {drops[^1].GlobalPosition.ToString("0.00")} (player {_player.GlobalPosition.ToString("0.00")})" : ""));
        }
        if (_frames == 10 && _testInjuries > 0) { _player.Injuries = _testInjuries; _player.Bloodloss = 1; } // --injuries=n: bleeding test
        // --goto-event=<name>[@dx,dz,yawDeg]: the offset (Blitz units from the room centre) and facing
        if (_frames == 5 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--goto-event=")) is { } gev0)
        {
            var gname = gev0[13..]; float gdx = 1.5f, gdz = 0, gyaw = 0;
            if (gname.Contains('@'))
            {
                var gp = gname[(gname.IndexOf('@') + 1)..].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                gname = gname[..gname.IndexOf('@')]; gdx = gp[0]; gdz = gp[1]; gyaw = gp.Length > 2 ? Mathf.DegToRad(gp[2]) : 0;
            }
            if (_events.Find(gname) is { } gte)
            { _player.Teleport(Units.FromBlitz(gte.Room.X + gdx, gte.Room.Y + 0.3f, gte.Room.Z + gdz), gyaw); GD.Print($"goto-event: {gte.Name} in {gte.Room.Template.Name} angle {gte.Room.Angle} centre ({gte.Room.X},{gte.Room.Z}) objects {string.Join(" ", gte.Room.Objects.Select(o => $"{o.Key}:({o.Value.X:0.0},{o.Value.Y:0.0},{o.Value.Z:0.0})"))}"); }
        }
        // --storecheck[=kind]: stand in the first storage room of that kind (racks by default), then report how high
        // every item in each storage room lies above the floor (loot should be on the shelves, user 2026-12-13)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--storecheck")) is { } sck)
        {
            string kind = ScpcbD.Sim.Map.StorageRoomSpecs.Prefix + (sck.Contains('=') ? sck[(sck.IndexOf('=') + 1)..] : "racks");
            var rooms = _facility.Layout.Rooms.Where(r => ScpcbD.Sim.Map.StorageRoomSpecs.Is(r.Template.Name)).ToList();
            if (_frames == 8 && rooms.FirstOrDefault(r => r.Template.Name == kind) is { } sr)
            {
                var lp = ScpcbD.Sim.Map.MapGenerator.RotY(new System.Numerics.Vector3(0, 0, -5.6f / 2), sr.Angle);
                _player.Teleport(Units.FromBlitz(sr.X + lp.X, sr.Y + 0.3f, sr.Z + lp.Z), Mathf.DegToRad(sr.Angle + 180));
                _facility.PlayerRoom = sr;
            }
            if (_frames == 300)
                foreach (var r in rooms)
                {
                    var c = Units.FromBlitz(r.X, r.Y, r.Z);
                    var its = _facility.Items.Where(i => !i.Data.Picked && new Vector2(i.GlobalPosition.X - c.X, i.GlobalPosition.Z - c.Z).Length() < 8).ToList();
                    GD.Print($"storecheck {r.Template.Name} ({r.GridX},{r.GridY}): {string.Join(", ", its.Select(i => $"{i.Data.Name} y={i.GlobalPosition.Y - c.Y:0.00}"))}");
                }
        }
        // --roomcam=<event>:x,y,z:yaw:pitch: stand at a room-local spot (CB room units, RoomScale), looking along a room-local yaw
        if (_frames == 8 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--roomcam=")) is { } rc && _events.Find(rc[10..].Split(':')[0]) is { } rce)
        {
            var q = rc[10..].Split(':'); var v = q[1].Split(',');
            float F(string t) => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture);
            const float RSc = ScpcbD.Formats.RMesh.RoomScale;
            var lp = ScpcbD.Sim.Map.MapGenerator.RotY(new System.Numerics.Vector3(F(v[0]) * RSc, F(v[1]) * RSc, F(v[2]) * RSc), rce.Room.Angle);
            float yaw = F(q[2]) + rce.Room.Angle;
            _player.Teleport(Units.FromBlitz(rce.Room.X + lp.X, rce.Room.Y + lp.Y + 0.05f, rce.Room.Z + lp.Z), Mathf.DegToRad(yaw));
            _roomCamPitch = q.Length > 3 ? F(q[3]) : 0;
            _facility.PlayerRoom = rce.Room; // a teleport down a level would keep the old room (CB keeps it across height changes)
        }
        if (_frames == 12 && _roomCamPitch is { } rcp) _player.SetPitch(Mathf.DegToRad(rcp));
        // --012open[=dark]: the box comes down at once; --012npc: a Class-D in the pit, facing it
        if (_frames == 9 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--012open")) is { } o12t && _events.Find("room012") is { } e12t)
        {
            e12t.State = 89; if (o12t.EndsWith("=dark")) e12t.Str = "dark";
            // --012wrote=S: S seconds of the 86 written already (the ending without the wait)
            if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--012wrote=")) is { } o12w) e12t.State3 = int.Parse(o12w[11..]) * 70;
            if (ScpcbD.Core.CmdArgs.All.Contains("--012npc") && ScpcbD.World.Npcs.NpcHuman.All.FirstOrDefault(h => h.Autonomous && h.Role == ScpcbD.World.Npcs.HumanRole.ClassD && !h.IsDead) is { } dz)
            {
                const float RSc = ScpcbD.Formats.RMesh.RoomScale;
                var lp = ScpcbD.Sim.Map.MapGenerator.RotY(new System.Numerics.Vector3(-420 * RSc, -760 * RSc, 0), e12t.Room.Angle);
                dz.GlobalPosition = Units.FromBlitz(e12t.Room.X + lp.X, e12t.Room.Y + lp.Y + 0.4f, e12t.Room.Z + lp.Z);
                dz.Yaw = e12t.Room.Angle;
                GD.Print($"012 test: {dz.Name} in the pit");
                _player.Wearing714 = 1; // watching it without being pulled in
            }
        }
        if (_frames == 5 && ScpcbD.Core.CmdArgs.All.Contains("--unlockexits")) _events.UnlockExits();
        // --goto-room=NAME[:yaw]: the player to the middle of the first room whose name starts with NAME (screenshot tests)
        if (_frames == 5 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--goto-room=")) is { } gtr0)
        {
            var parts = gtr0[12..].Split(':');
            if (_facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name.StartsWith(parts[0])) is { } gotoR)
            {
                _player.Teleport(Units.FromBlitz(gotoR.X, gotoR.Y + 0.3f, gotoR.Z), parts.Length > 1 ? Mathf.DegToRad(float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture)) : 0);
                GD.Print($"goto-room: {gotoR.Template.Name} at ({gotoR.GridX},{gotoR.GridY})");
            }
            else GD.Print($"goto-room: no room {parts[0]}");
        }
        // --gatesign-look: stand 3 m in front of the re-lettered gate sign, facing it
        if (_frames == 100 && ScpcbD.Core.CmdArgs.All.Contains("--gatesign-look") && GateSign.SignAt is { } signAt)
        {
            var nrm = GateSign.SignNormal; nrm.Y = 0; nrm = nrm.Normalized();
            var stand = signAt + nrm * 3f; stand.Y = signAt.Y - 1.6f;
            _player.Teleport(stand, Mathf.Atan2(nrm.X, nrm.Z));
        }
        // --gateride=X: exits unlocked, the player put in gate X's entrance elevator (A, C, D... ride up
        // to the shared Gate A surface; B is exit1), the elevator sent up; logs where they end up
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--gateride=")) is { } gr)
        {
            string letter = gr[11..];
            var gate = _facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name is "gateaentrance" or "exit1" && WorldState.GateLetter(r) == letter);
            if (_frames == 5)
            {
                _events.UnlockExits();
                GD.Print($"gateride: gates {string.Join(" ", _facility.Layout.Rooms.Where(r => r.Template.Name is "gateaentrance" or "exit1").Select(r => $"{WorldState.GateLetter(r)}={r.Template.Name}({r.GridX},{r.GridY}) events {_events.CountFor(r)} objects {string.Join(",", r.Objects.Keys)}"))}");
            }
            if (gate != null && gate.Template.Name == "gateaentrance" && gate.Objects.TryGetValue(0, out var c0))
            {
                if (_frames == 100) { _player.Teleport(Units.FromBlitz(c0.X, c0.Y + 0.05f, c0.Z), 0); _facility.PlayerRoom = gate; }
                if (_frames == 240 && _facility.DoorFor(gate.RoomDoors[0]) is { } d0 && d0.Open) d0.Use(null, false);
            }
            if (gate != null && gate.Template.Name == "exit1" && gate.Objects.TryGetValue(8, out var e0))
            {
                if (_frames == 100) { _player.Teleport(Units.FromBlitz(e0.X, e0.Y + 0.05f, e0.Z), 0); _facility.PlayerRoom = gate; }
                if (_frames == 240 && _facility.DoorFor(gate.RoomDoors[0]) is { } d0 && d0.Open) d0.Use(null, false);
            }
            if (_frames % 70 == 0 && _frames <= 70 * 20)
                GD.Print($"gateride {letter} t={_frames / 70}s: room {_facility.PlayerRoom?.Template.Name} escape gate '{WorldState.EscapeGate}' pos {_player.GlobalPosition / Units.BlitzToMeters:0.0}");
        }
        if (_frames == 5 && ScpcbD.Core.CmdArgs.All.Contains("--remotedoor=off")) DoorNode.RemoteDoorOn = false;
        if (_frames == 5 && ScpcbD.Core.CmdArgs.All.Contains("--nukeoff") && _events.Find("room2nuke") is { } nk) nk.State = 0;
        if (ScpcbD.Core.CmdArgs.All.Contains("--log079") && _frames % 100 == 0 && _events.Find("room079") is { } e79)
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
            var at = _player.GlobalPosition + -_player.GlobalBasis.Z.Normalized() * (ScpcbD.Core.CmdArgs.All.Contains("--mtfclose") ? 1.5f : 4f * Units.BlitzToMeters);
            var b = new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters + new Vector3(0, 0.5f, 0);
            ScpcbD.World.Npcs.NpcMtf? lead = null;
            for (int i = 0; i < 3; i++)
            {
                var m = _events.SpawnMtf(b + new Vector3(0.3f * (i - 1), 0, 0));
                m.Yaw = Mathf.RadToDeg(_player.Rotation.Y) + 180;
                if (i == 0) lead = m; else m.Leader = lead;
                var pb = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
                m.State = 1; m.State2 = 70 * 15; m.EnemyX = pb.X; m.EnemyY = pb.Y; m.EnemyZ = pb.Z; m.Reload = 200; m.BlinkTimer = 200;
                if (ScpcbD.Core.CmdArgs.All.Contains("--mtfwander")) m.State = 0;   // a patrol, nobody spotted
            }
            WorldState.MtfTimer = 1;
        }
        // --mtfwander: the player leaves for the start room, out of the squad's sight, to watch it patrol
        if (_mtfNear && _frames == 60 && ScpcbD.Core.CmdArgs.All.Contains("--mtfwander") && _facility.FindRoom("start") is { } stR)
            _player.Teleport(Units.FromBlitz(stR.X, stR.Y + 0.6f, stR.Z), 0);
        if (_mtfNear && (_frames == 20 || _frames == 40 || _frames == 80))
            foreach (var m in ScpcbD.World.Npcs.NpcMtf.All)
            {
                var q = PhysicsRayQueryParameters3D.Create(m.GlobalPosition + Vector3.Up * 0.5f, m.GlobalPosition + Vector3.Down * 3f, 1);
                var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
                var qp = PhysicsRayQueryParameters3D.Create(_player.GlobalPosition + Vector3.Up * 0.5f, _player.GlobalPosition + Vector3.Down * 3f, 1);
                var hp = GetWorld3D().DirectSpaceState.IntersectRay(qp);
                GD.Print($"mtfprobe t={_frames}: mtf {m.GlobalPosition:0.00} floor {(hit.Count > 0 ? ((Vector3)hit["position"]).ToString("0.00") + " " + ((Node)hit["collider"]).Name : "NONE")} onfloor {m.IsOnFloor()} | player {_player.GlobalPosition:0.00} floor {(hp.Count > 0 ? ((Vector3)hp["position"]).ToString("0.00") + " " + ((Node)hp["collider"]).Name : "NONE")}");
            }
        if (_mtfNear && _frames % 50 == 0)
            foreach (var m in ScpcbD.World.Npcs.NpcMtf.All) GD.Print($"mtf t={_frames}: {(m.Leader == null ? "lead" : "unit")} state {m.State} reload {m.Reload:0} dist {m.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} y {m.B.Y:0.0} at {m.B.X:0},{m.B.Z:0} ps {m.PathStatus} pt {m.PathTimer:0} px {m.PathX:0} idle {m.Idle:0} loc {m.PathLocation} injuries {_player.Injuries:0.00} kill {_player.KillTimer:0}");
        // --939down (with --spawn=room3storage): at 1 s take the lower elevator down to Storage Area 6 (save/load test)
        if (ScpcbD.Core.CmdArgs.All.Contains("--939down") && _frames == 60 && _events.Find("room3storage") is { } e939 && e939.Room.Objects.TryGetValue(1, out var o1))
            _player.Teleport(new Vector3(o1.X, o1.Y + 0.4f, -o1.Z) * Units.BlitzToMeters, 0);
        if (ScpcbD.Core.CmdArgs.All.Contains("--939look") && _frames == 70 && _events.Find("room3storage") is { } e9l && e9l.Room.Objects.TryGetValue(4, out var o4))
        { _player.Teleport(new Vector3(o4.X, o4.Y + 0.3f, -o4.Z + 0.9f) * Units.BlitzToMeters, Mathf.Pi); _player.PitchDeg = -5; }
        if (ScpcbD.Core.CmdArgs.All.Contains("--log939") && _frames % 100 == 0)
            GD.Print($"939 dbg t={_frames}: playerRoom {_facility.PlayerRoom?.Template.Name}#{_facility.PlayerRoom?.Index} storage events [{string.Join(",", _facility.Layout.Rooms.Where(r => r.Template.Name == "room3storage").Select(r => $"#{r.Index} ev {(_events.Find("room3storage", r) is { } ee ? ee.State.ToString() : "none")}"))}] pb {(_player.GlobalPosition / Units.BlitzToMeters).ToString("0.0")}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--log939") && _frames == 100 && _events.Find("room3storage") is { } e9)
            GD.Print($"939 room {e9.Room.X},{e9.Room.Z} angle {e9.Room.Angle} objs " + string.Join(" ", Enumerable.Range(4, 13).Where(e9.Room.Objects.ContainsKey).Select(i => $"{i}:({e9.Room.Objects[i].X:0.00},{e9.Room.Objects[i].Z:0.00})")));
        if (ScpcbD.Core.CmdArgs.All.Contains("--log939") && _frames % 100 == 0)
            foreach (var c in GetChildren()) if (c is ScpcbD.World.Npcs.Npc939 n9) GD.Print($"939 t={_frames}: {n9.Name} state {n9.State} wp {n9.State2} frame {n9.Frame:0} dist {n9.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} y {n9.B.Y:0.0} at {n9.B.ToString("0.00")} yaw {n9.Yaw:0} spd {n9.CurrSpeed:0.0000} floor {n9.IsOnFloor()} wall {n9.IsOnWall()}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--logcp") && _frames == 100)
            foreach (var cn in new[] { "checkpoint1", "checkpoint2" })
                if (_facility.FindRoom(cn) is { } cr) GD.Print($"{cn}: door0 locked {_facility.DoorFor(cr.RoomDoors[0])?.Locked} room2sl state3 {_events.Find("room2sl")?.State3}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--logend") && _frames % 300 == 0 && _events.Find("exit1") is { } exE)
        {
            var heli = string.Join(" ", GetChildren().OfType<ScpcbD.World.Npcs.NpcApache>().Select(a => $"[{a.State} y{a.B.Y:0}]"));
            GD.Print($"end t={_frames}: mtf {string.Join(" ", ScpcbD.World.Npcs.NpcMtf.All.Select(m => $"[{m.State} {m.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0}]"))} exit1 {exE.State:0} s3 {exE.State3:0} ending '{WorldState.SelectedEnding}' boom {WorldState.ExplosionTimer:0} kill {_player.KillTimer:0} endT {WorldState.EndingTimer:0} heli {heli}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--logend") && _frames % 300 == 0 && _events.Find("gatea") is { } ga && _facility.PlayerRoom?.Template.Name == "gatea")
            GD.Print($"gateA t={_frames}: s {ga.State:0} s2 {ga.State2:0} s3 {ga.State3:0} 106 {(Scp106 != null ? $"{Scp106.State:0.0} at {Scp106.B}" : "-")} mtf {string.Join(" ", ScpcbD.World.Npcs.NpcMtf.All.Select(m => $"[{m.State} {m.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0}]"))} ending '{WorldState.SelectedEnding}' kill {_player.KillTimer:0} flash {WorldState.LightFlash:0.0}");
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--femurtest")) is { } ft && _frames > 10)
        {
            string st = _events.FemurTest(ft.EndsWith("=fail"), ft.EndsWith("=talk"));
            if (_frames % 300 == 0) GD.Print($"t={_frames}: {st}");
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--914test=")) is { } t914 && (_frames == 20 || _frames % 300 == 0))
            GD.Print($"t={_frames}: {_events.Test914(t914[10..], _frames)}");
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--914npc=")) is { } t914n) _events.Test914Npc(t914n[9..], _frames);
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--294test=")) is { } t294 && _frames == 30)
        {
            foreach (var q in new[] { "coffee", "cup of tea", "a cup of water", "vod", "zzzqq", "nothing", "blood" })
            {
                var sec = Scp294.Find(Scp294.Strip(q));
                GD.Print($"294 '{q}' -> {(sec == null ? "OUT OF RANGE" : sec.Name + " color " + sec.Get("color") + " msg '" + sec.Get("message") + "'")}");
            }
            bool emptied = Drinks.Drink(_player, "Cup of " + t294[10..], 0);
            GD.Print($"294 drank {t294[10..]}: emptied {emptied} msg '{Messages.Text}' injuries {_player.Injuries:0.00} vomit {Drinks.VomitTimer} death {Drinks.DeathTimer} stamina effect {_player.StaminaEffect}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--log008") && _frames % 70 == 0 && GetParent().FindChild("SCP-008-1", true, false) is ScpcbD.World.Npcs.Npc008 n008)
            GD.Print($"008 t={_frames}: state {n008.State} frame {n008.Frame:0} at {n008.B} player {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} injuries {_player.Injuries:0.00} infect {_player.Infect:0.0}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--1162test") && _frames > 30 && _frames % 140 == 0)
        {
            ScpcbD.Game.Events.EventSystem.Force1162Grab = true;
            var near = string.Join(", ", _facility.Items.Where(i => !i.Data.Picked && _facility.PlayerRoom?.Template.Name == "room1162" && new Vector2(i.Data.X - _facility.PlayerRoom.X, i.Data.Z - _facility.PlayerRoom.Z).Length() < 6).Select(i => i.Data.Name));
            GD.Print($"1162 t={_frames}: room {_facility.PlayerRoom?.Template.Name} d0 {(_facility.PlayerRoom != null && _facility.PlayerRoom.Objects.TryGetValue(0, out var o1162) ? (_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1) + new Vector3(0, 0.3f, 0)).DistanceTo(new Vector3(o1162.X, o1162.Y, o1162.Z)) : -1):0.00} inv [{string.Join(", ", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.Name))}] injuries {_player.Injuries:0.0} room items [{near}] msg '{Messages.Text}'");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--loggw") && _frames == 35)
            GD.Print($"gw rooms: {string.Join(", ", _facility.Layout.Rooms.Where(r => r.Template.Name.Contains("gw")).Select(r => r.Template.Name))} player in {_facility.PlayerRoom?.Template.Name}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--loggw") && _frames % 70 == 0 && _events.Find("room_gw") is { } egw)
            GD.Print($"gw t={_frames}: room {egw.Room.Template.Name} s {egw.State} s2 {egw.State2} s3 {egw.State3} doors {_facility.DoorFor(egw.Room.RoomDoors[0])?.Open}/{_facility.DoorFor(egw.Room.RoomDoors[1])?.Open}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--nv"))
        {
            _player.WearingNightVision = 1;
            foreach (var it in _inventory.Slots) if (it?.Data.Template.TempName == "nvgoggles") it.Data.State = 1000;
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--tired")) _player.Stamina = 0;
        if (ScpcbD.Core.CmdArgs.All.Contains("--log966") && _frames % 140 == 0)
            foreach (var n966 in ScpcbD.World.Npcs.Npc966.All)
                GD.Print($"966 t={_frames}: state {n966.State} frame {n966.Frame:0} s3 {n966.State3:0} at {n966.B} dist {n966.B.DistanceTo(_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)):0.0} stamina {_player.Stamina:0} injuries {_player.Injuries:0.00} msg '{Messages.Text}'");
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--035lever=")) is { } l035 && _facility.FindRoom("room035") is { } r035)
        {
            var parts = l035[11..].Split('@');   // lever key @ frame, e.g. 13@300
            if (_frames == int.Parse(parts[1]) && _facility.LeverByObj.TryGetValue((r035, int.Parse(parts[0])), out var lv)) lv.Pitch = 80;
        }
        // --035free: at the glass from the start, SCP-035 up, and the door release pulled at frame 400 (--035free=closet: with
        // everything else as a player leaves it); with --log035 his walk out is logged
        if (ScpcbD.Core.CmdArgs.All.Contains("--035free") && _facility.FindRoom("room035") is { } rf035 && _events.Find("room035") is { } ef035)
        {
            if (_frames == 20) { var g = rf035.Objects[3]; _player.Teleport(Units.FromBlitz(g.X, 0.4f, g.Z)); }
            if (_frames == 200 && ef035.State == 1) ef035.State = 1.5f;
            if (_frames == 400 && _facility.LeverByObj.TryGetValue((rf035, 1), out var lv035)) { lv035.Pitch = 80; lv035.Refresh(); }
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--log035") && _frames % 140 == 0 && _events.Find("room035") is { } e035)
            GD.Print($"035 t={_frames}: {_events.Describe035(e035)} s {e035.State:0.0} s2 {e035.State2:0.00} s3 {e035.State3:0.0} sanity {_player.Sanity:0} injuries {_player.Injuries:0.00} room {_facility.PlayerRoom?.Template.Name}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--1123test") && _events.Find("room1123") is { } e1123)
        {
            if (_frames == 30) ScpcbD.Player.Inventory.Touch1123?.Invoke();
            // walk the memory through: run from the room, open the door, the attic door
            if (e1123.State == 2 && e1123.State2 > 1100) _player.Teleport(_player.GlobalPosition + new Vector3(2 * Units.BlitzToMeters, 0, 0), _player.Rotation.Y);
            if (e1123.State == 3 && _facility.DoorFor(e1123.Room.RoomDoors[0]) is { } d1123) d1123.Open = true;
            if (e1123.State == 4 && _frames % 200 == 0) ScpcbD.Game.Events.EventSystem.Force1123Click = true;
            if (_frames % 140 == 0) GD.Print($"1123 t={_frames}: s {e1123.State} s2 {e1123.State2:0} injuries {_player.Injuries:0.0} blood {_player.Bloodloss:0} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} kill {_player.KillTimer:0}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--logcoffin") && _frames % 140 == 0)
            GD.Print($"895 t={_frames}: dist {ScpcbD.Game.Events.EventSystem.CoffinDistance:0.00} sanity {_player.Sanity:0} vomit {Drinks.VomitTimer:0.0} nvtex {GameHud.NvTexture ?? "-"} yaw {_player.YawDeg:0} pitch {_player.PitchDeg:0} kill {_player.KillTimer:0}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--970loop") && _events.Find("room2storage") is { } e970 && _facility.PlayerRoom == e970.Room)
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
        if (ScpcbD.Core.CmdArgs.All.Contains("--860test") && _events.Find("room860") is { } e860)
        {
            if (_frames == 40) ScpcbD.Game.Events.EventSystem.Force860 = true;
            if (ScpcbD.Core.CmdArgs.All.Contains("--860chase") && _frames == 300 && GetParent().FindChild("SCP-860-2", true, false) is ScpcbD.World.Npcs.Npc860 c860) { c860.State = 2; c860.PlaceAt(new Vector3(0, -110, 0)); }
            if (_frames % 210 == 0 && GetParent().FindChild("SCP-860-2", true, false) is ScpcbD.World.Npcs.Npc860 n860)
                GD.Print($"860 t={_frames}: event {e860.State} door {e860.State2} timer {e860.State3:0} monster {n860.State}/{n860.State2} at {n860.B} player {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} kill {_player.KillTimer:0}");
        }
        // --tunnelride=N[:up]: stand in elevator N's (0, 1) room-level cabin (or its tunnel cabin with :up) and shut its door;
        // the ride should land the player in the other cabin (user 2026-12-16: "maintenance tunnel elevator does not work")
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--tunnelride=")) is { } trd && _events.Find("room2tunnel") is { } etr)
        {
            var spec = trd[13..]; int pair = spec[0] - '0'; bool fromTop = spec.EndsWith(":up");
            int objA = 2 + pair * 2, objB = 3 + pair * 2, doorA = pair * 2, doorB = pair * 2 + 1;
            var r = etr.Room;
            if (_frames == 90)
            {
                GD.Print($"tunnelride: objs {objA}={(r.Objects.TryGetValue(objA, out var oa) ? oa.ToString() : "-")} {objB}={(r.Objects.TryGetValue(objB, out var ob) ? ob.ToString() : "-")} doors {r.RoomDoors[doorA] != null}/{r.RoomDoors[doorB] != null}");
                var o = fromTop ? r.Objects[objB] : r.Objects[objA];
                _player.Teleport(Units.FromBlitz(o.X, o.Y + 0.1f, o.Z), _player.Rotation.Y);
                _facility.PlayerRoom = r;
            }
            if (_frames == 160)
            {
                var d = _facility.DoorFor(r.RoomDoors[fromTop ? doorB : doorA]);
                GD.Print($"tunnelride: shutting door open {d?.Open} locked {d?.Locked} room {_facility.PlayerRoom?.Template.Name}");
                d?.Use(null, false);
            }
            if (_frames == 1100 && !fromTop)
            {
                var d = _facility.DoorFor(r.RoomDoors[doorB]);
                GD.Print($"tunnelride: back down, shutting door open {d?.Open} locked {d?.Locked}");
                d?.Use(null, false);
            }
            if (_frames % 140 == 0 && _frames > 100)
                GD.Print($"tunnelride t={_frames}: room {_facility.PlayerRoom?.Template.Name} at {(_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)).ToString("0.0")} state2 {etr.State2:0} state3 {etr.State3:0} doors {string.Join(",", Enumerable.Range(0, 4).Select(i => _facility.DoorFor(r.RoomDoors[i]) is { } dd ? (dd.Open ? "O" : "c") + (dd.Locked ? "L" : "") + $"{dd.OpenState:0.#}" : "-"))}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--tunneltest") && _events.Find("room2tunnel") is { } etn)
        {
            if (_frames == 60 && etn.Room.Objects.TryGetValue(0, out var t0))
            {
                GD.Print($"tunnel ends: {t0} / {(etn.Room.Objects.TryGetValue(1, out var t1) ? t1.ToString() : "-")} cabins {(etn.Room.Objects.ContainsKey(3) ? "3" : "")}{(etn.Room.Objects.ContainsKey(5) ? "5" : "")} doors {etn.Room.RoomDoors[1] != null}/{etn.Room.RoomDoors[3] != null}");
                var c = etn.Room.Objects.TryGetValue(3, out var c3) ? c3 : t0;
                _player.Teleport(Units.FromBlitz(t0.X, t0.Y + 0.1f, t0.Z), _player.Rotation.Y);
            }
            if (_frames % 140 == 0) GD.Print($"tunnel t={_frames}: room {_facility.PlayerRoom?.Template.Name} state {etn.State} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} 966s {ScpcbD.World.Npcs.Npc966.All.Count} kill {_player.KillTimer:0}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--1499test"))
        {
            if (_frames == 30) { _player.Wearing1499 = 1; ScpcbD.Player.Inventory.Toggle1499?.Invoke(1); }
            if (ScpcbD.Core.CmdArgs.All.Contains("--1499court") && _frames == 60) { _player.YawDeg = -90; }
            if (ScpcbD.Core.CmdArgs.All.Contains("--1499walk") && _frames > 60) { _player.YawDeg = 90; _player.ForceMove = 1; ScpcbD.World.Npcs.Npc1499.All.ForEach(n => n.QueueFree()); }
            if (_frames % 140 == 0 && _events.Find("dimension1499") is { } e1499)
                GD.Print($"1499 t={_frames}: room {_facility.PlayerRoom?.Template.Name} state {e1499.State} s3 {e1499.State3:0} npcs {ScpcbD.World.Npcs.Npc1499.All.Count} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} injuries {_player.Injuries:0.0} kill {_player.KillTimer:0}");
            if (ScpcbD.Core.CmdArgs.All.Contains("--1499off") && _frames == 600) { _player.Wearing1499 = 0; }
            if (_frames is 40 or 60 or 100)
            {
                var pp = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
                GD.Print($"1499 t={_frames} npcs: " + string.Join(" ", ScpcbD.World.Npcs.Npc1499.All.Select(n => $"[{n.Id} r{n.PrevState} s{n.State}/{n.State2:0} d{n.B.DistanceTo(pp):0.0} y{n.B.Y:0.0}]")));
            }
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--513test"))
        {
            if (_frames == 30) ScpcbD.Player.Inventory.Ring513?.Invoke();
            if (_frames % 280 == 0 && ScpcbD.World.Npcs.Npc5131.Current is { } n513)
                GD.Print($"513 t={_frames}: idle {n513.Idle} state {n513.State} timer {n513.State2:0} at {n513.B} dist {n513.B.DistanceTo(_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)):0.0}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--logintro") && _frames % 140 == 0 && _events.Find("173") is { } ein)
        {
            foreach (var lf in _facility.Items.Where(i => i.Data.Name.StartsWith("Class D Orientation")))
            {
                var cam = _player.Camera; float kk = Units.BlitzToMeters;
                var tgt = lf.GlobalPosition + new Vector3(0, 0.03f * kk, 0);
                var hit = cam.GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(cam.GlobalPosition, tgt, ItemNode.MapMask));
                GD.Print($"leaf check: dist {cam.GlobalPosition.DistanceTo(lf.GlobalPosition) / kk:0.00} frustum {cam.IsPositionInFrustum(lf.GlobalPosition)} hit {(hit.Count > 0 ? (((Vector3)hit["position"]).DistanceTo(tgt) / kk).ToString("0.000") + " " + ((Node)hit["collider"].AsGodotObject()).GetPath() : "none")} cam {cam.GlobalPosition / kk}");
            }
            GD.Print($"leaflet: {string.Join(" ", _facility.Items.Where(i => i.Data.Name.Contains("Leaflet")).Select(i => $"{i.Data.Name} at ({i.Data.X:0.00},{i.Data.Y:0.00},{i.Data.Z:0.00}) node {i.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} picked {i.Data.Picked} inWorldList {_inventory.WorldItems.Contains(i)}"))} closest {_inventory.ClosestItem?.Data.Name ?? "-"}");
            GD.Print($"intro fps {Engine.GetFramesPerSecond()} draws {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} prims {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} phys {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0}ms t={_frames}: r ({ein.Room.X},{ein.Room.Z}) ulgrin {_events.IntroGuard?.B} st {_events.IntroGuard?.State} room {_facility.PlayerRoom?.Template.Name} s {ein.State:0} s2 {ein.State2} s3 {ein.State3:0.0} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} yaw {_player.YawDeg:0} pitch {_player.PitchDeg:0} kill {_player.KillTimer:0} msg '{Messages.Text}'");
        }
        if (BodyLog && _frames % 140 == 0 && _events.Find("173") is { } ebl) _events.LogIntroBodies($"t{_frames} s{ebl.State:0} s2 {ebl.State2}");
        // --bandolierauto (test): a full inventory with a bandolier; a P90 magazine and a dart picked up go into its
        // pouches, a gas mask doesn't fit anywhere
        if (_frames == 60 && ScpcbD.Core.CmdArgs.All.Contains("--bandolierauto"))
        {
            var b0 = _player.GlobalPosition / Units.BlitzToMeters;
            ItemNode Make(string n, string tn) => _facility.SpawnItem(n, tn, b0.X, b0.Y, -b0.Z);
            _inventory.PickItem(Make("Bandolier", "bandolier"));
            while (_inventory.FreeSlot() >= 0) _inventory.PickItem(Make("Level 1 Key Card", "key1"));
            foreach (var (n, tn) in new[] { ("P90 Magazine", "p90mag"), ("Tranquilizer Dart", "dart027"), ("Gas Mask", "gasmask") })
            {
                var it = Make(n, tn); _inventory.PickItem(it);
                GD.Print($"bandolierauto: {n}: picked {it.Data.Picked} - '{Messages.Text}'");
            }
            var bandA = _inventory.Slots.First(x => x?.Data.TempName == "bandolier")!;
            GD.Print($"bandolierauto: pouches hold {string.Join(", ", ScpcbD.Player.Inventory.Contents(bandA.Data).Select(d => d.Name))}");
            GetTree().Quit();
        }
        // --itemcount=TEMP (test): where every item of that kind lies on this map, then quit
        if (_frames == 30 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--itemcount=")) is { } icArg)
        {
            var ic = _facility.Items.Where(i => IsInstanceValid(i) && i.Data.TempName == icArg[12..]).ToList();
            GD.Print($"itemcount {icArg[12..]}: {ic.Count} - " + string.Join(", ", ic.Select(i => _facility.Layout.Rooms.OrderBy(rr => new Vector2(rr.X - i.GlobalPosition.X / Units.BlitzToMeters, rr.Z + i.GlobalPosition.Z / Units.BlitzToMeters).Length()).First().Template.Name)));
            GetTree().Quit();
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--introauto") && _events.Find("173") is { } eia && eia.State2 == 0)
        {
            const float rs = 8f / 2048f;
            var rIntro = eia.Room;
            // who the escort is walking: the host, or once the host is dead (--introhostdie) the living player it goes on
            // with - a dead host's body isn't moved about
            // (--introhoststay: the host stays in their cell and player 2 steps out first - test)
            // after that player 2 leads the escort and the host trails along as one of the others
            bool hostStayArg = ScpcbD.Core.CmdArgs.All.Contains("--introhoststay"), hostStay = hostStayArg && eia.State3 > 0 && eia.State3 < 700;
            var lead2 = hostStayArg ? _remotes.Values.FirstOrDefault(x => x.Slot == 1)?.Pc : null;
            var subj = hostStay ? null : hostStayArg ? (lead2 is { KillTimer: >= 0 } ? lead2 : null) : _player.KillTimer >= 0 ? _player
                : _remotes.Values.Select(x => x.Pc).Where(x => x != null && x.KillTimer >= 0).OrderBy(x => _events.IntroGuard is { } g0 ? x!.GlobalPosition.DistanceTo(g0.GlobalPosition) : 0).FirstOrDefault();
            var me = (subj ?? _player).GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
            void Put(float x, float z) { if (subj != null) subj.Teleport(Units.FromBlitz(x, 0.05f, z), subj.Rotation.Y); }
            // --introjoinerleaf: player 2 picks up and reads their leaflet; the host never touches theirs
            var leafBy = ScpcbD.Core.CmdArgs.All.Contains("--introjoinerleaf") ? _remotes.Values.FirstOrDefault(x => x.Slot == 1)?.Pc : _player;
            if (leafBy?.Inv is not { } leafInv) { }
            else if (eia.State3 >= 15 && eia.State3 < 40 && _frames % 35 == 0 && _facility.Items.FirstOrDefault(i => i.Data.Name.StartsWith("Class D Orientation Leaflet") && !i.Data.Picked && i.GlobalPosition.DistanceTo(leafBy.GlobalPosition) < 4) is { } leaf)
            { using (ScpcbD.Player.Players.FocusOn(leafBy)) leafInv.PickItem(leaf); GD.Print($"[introauto] player {leafBy.Slot} picked up {leaf.Data.Name}"); }
            else if (eia.State3 >= 40 && eia.State3 < 170 && leafInv.Slots[0] != null) leafInv.SelectedItem = leafInv.Slots[0];
            // --introsplit: the host leads out, then hangs back 2.5 m behind the second guard while player 2 walks with
            // Ulgrin (user 2026-12-21's softlock: the door shut between them, the document only for the host)
            else if (ScpcbD.Core.CmdArgs.All.Contains("--introsplit") && eia.State3 >= 750 && eia.State3 < 905 && _frames % 35 == 0
                && _events.IntroGuard is { } ugs && _events.IntroPartner is { } pts)
            {
                var away = new Vector3(pts.B.X - ugs.B.X, 0, pts.B.Z - ugs.B.Z);
                away = away.LengthSquared() < 0.01f ? new Vector3(1, 0, 0) : away.Normalized();
                var at = pts.B + away * 2.5f;
                if (new Vector2(me.X - at.X, me.Z - at.Z).Length() > 1f) Put(at.X, at.Z);
            }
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
            // co-op intro: the others trail the escort too, then keep by the host (--introstray: player 2 wanders off
            // down the cell block once the escort's under way, and is shot)
            if (ScpcbD.Net.CoopNet.IsHost && _frames % 700 == 0)
                GD.Print($"[introauto] t={_frames} s {eia.State:0} s3 {eia.State3:0} host at {me.X - rIntro.X:0.0},{me.Z - rIntro.Z:0.0} " + string.Join(" ", _remotes.Values.Where(x => x.Pc != null).Select(x => $"p{x.Slot} at {x.Pc!.GlobalPosition.X / Units.BlitzToMeters - rIntro.X:0.0},{-x.Pc.GlobalPosition.Z / Units.BlitzToMeters - rIntro.Z:0.0} alive {x.Pc.KillTimer >= 0}")) + $" D1 {_events.IntroD(1)} D2 {_events.IntroD(2)}");
            if (hostStayArg && !hostStay && _frames % 35 == 0 && _player.KillTimer >= 0 && _events.IntroGuard is { } ugh && eia.State3 >= 170 && eia.State3 < 905)
            {
                float ya = Mathf.DegToRad(ugh.Yaw);
                var hb = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
                if (new Vector2(hb.X - ugh.B.X, hb.Z - ugh.B.Z).Length() > 3f)
                    _player.Teleport(Units.FromBlitz(ugh.B.X + Mathf.Sin(ya) * 1.6f - Mathf.Cos(ya) * 0.7f, 0.05f, ugh.B.Z - Mathf.Cos(ya) * 1.6f - Mathf.Sin(ya) * 0.7f), _player.Rotation.Y);
            }
            else if (hostStayArg && eia.State3 >= 910 && _frames % 70 == 0 && lead2 != null && _player.GlobalPosition.DistanceTo(lead2.GlobalPosition) > 3)
                _player.Teleport(lead2.GlobalPosition + Vector3.Right * 0.8f, _player.Rotation.Y);
            if (ScpcbD.Net.CoopNet.IsHost && _frames % 35 == 0 && _events.IntroCell(1) == null)
                foreach (var rm in _remotes.Values)
                {
                    if (rm.Pc is not { } rp || rp.KillTimer < 0 || rp == subj) continue;
                    var rb = rp.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
                    void PutR(float x, float z) => rp.Teleport(Units.FromBlitz(x, 0.05f, z), rp.Rotation.Y);
                    if (ScpcbD.Core.CmdArgs.All.Contains("--introstray") && rm.Slot == 1 && eia.State3 >= 750 && eia.State3 < 905)
                    { if (rb.X > rIntro.X - 7000 * rs) PutR(rIntro.X - 7600 * rs, rIntro.Z + 768 * rs); continue; }
                    if (eia.State3 >= 170 && eia.State3 < 905 && _events.IntroGuard is { } ug2)
                    {
                        float ya = Mathf.DegToRad(ug2.Yaw), side = 0.7f * rm.Slot;
                        var behind = new Vector3(ug2.B.X + Mathf.Sin(ya) * 1.6f + Mathf.Cos(ya) * side, 0, ug2.B.Z - Mathf.Cos(ya) * 1.6f + Mathf.Sin(ya) * side);
                        if (new Vector2(rb.X - ug2.B.X, rb.Z - ug2.B.Z).Length() > 3f || (hostStay && rm.Slot == 1 && _frames % 140 == 0 && new Vector2(rb.X - (rIntro.X - 3584 * rs), rb.Z - (rIntro.Z + 192 * rs)).Length() < 1.5f)) PutR(behind.X, behind.Z);
                    }
                    else if (new Vector2(rb.X - me.X, rb.Z - me.Z).Length() > 3f) PutR(me.X + 0.8f * rm.Slot, me.Z);
                }
        }
        if (ScpcbD.Core.Prof.Detail && _frames % 280 == 0)
        {
            GD.Print($"prof t={_frames}: " + string.Join(", ", ScpcbD.Game.Events.EventSystem.ProfileTimes.OrderByDescending(kv => kv.Value).Take(4).Select(kv => $"{kv.Key} {kv.Value:0}ms")) + "; bodies " + string.Join(" ", GetParent().FindChildren("*", "CharacterBody3D", true, false).Cast<Node3D>().Select(b => $"{b.Name}:{b.GlobalPosition.Y / Units.BlitzToMeters:0.0}")));
            ScpcbD.Game.Events.EventSystem.ProfileTimes.Clear();
            GD.Print($"prof nodes t={_frames}: " + string.Join(", ", ScpcbD.Core.Prof.Times.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value:0}ms")));
            ScpcbD.Core.Prof.Times.Clear();
            // where the people are and what they're at (crowding hunt: a pile of bodies costs physics)
            GD.Print($"prof npcs t={_frames}: " + string.Join(" ", ScpcbD.World.Npcs.NpcHuman.All.Select(h => $"{h.GoalName}@{h.GlobalPosition.X:0},{h.GlobalPosition.Z:0}")));
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--walkyaw=")) is { } wy && _frames > 90)
        {
            _player.YawDeg = float.Parse(wy[10..], System.Globalization.CultureInfo.InvariantCulture); _player.ForceMove = 1;
            if (_frames % 70 == 0)
            {
                var from = _player.GlobalPosition + new Vector3(0, 0.1f * Units.BlitzToMeters, 0);
                var fwd = -_player.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
                var hit = _player.GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(from, from + fwd * 0.6f * Units.BlitzToMeters, 1, new Godot.Collections.Array<Rid> { _player.GetRid() }));
                GD.Print($"walk t={_frames}: at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} room {_facility.PlayerRoom?.Template.Name} slide {string.Join(" / ", Enumerable.Range(0, _player.GetSlideCollisionCount()).Select(i => ((Node)_player.GetSlideCollision(i).GetCollider()).Name + " n" + _player.GetSlideCollision(i).GetNormal().ToString("0.00") + " at " + (_player.GetSlideCollision(i).GetPosition() / Units.BlitzToMeters * new Vector3(1, 1, -1)).ToString("0.00")))} vel {_player.Velocity.ToString("0.00")} real {_player.GetRealVelocity().ToString("0.00")} wall {_player.IsOnWall()} ceil {_player.IsOnCeiling()} normals {string.Join(";", Enumerable.Range(0, _player.GetSlideCollisionCount()).Select(i => _player.GetSlideCollision(i).GetNormal()).Where(nn => nn.Y < 0.9f).Select(nn => nn.ToString("0.00")))} ahead {(hit.Count > 0 ? ((Node)hit["collider"].AsGodotObject()).GetPath() + " " + (hit["position"].AsVector3() / Units.BlitzToMeters * new Vector3(1, 1, -1)) : "-")}");
            }
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--peek=")) is { } pk && _frames == 120)
        {
            var v = pk[7..].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            _player.Noclip = true;
            _player.Teleport(Units.FromBlitz(v[0], v[1], v[2]), Mathf.DegToRad(v[3]));
            if (v.Length > 4) _player.PitchDeg = v[4];
            if (v.Length > 5) { _atmo.Camera = null; _atmo.Environment.FogEnabled = false; _player.Camera.Far = 300; }
        }
        // --navtest=NNN: stand in annex module NNN (in the map) with an S-NAV Ultimate held up
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--navtest=")) is { } nt && _frames == 40)
        {
            var nav = _inventory.Slots.FirstOrDefault(x => x?.Data.Name == "S-NAV Navigator Ultimate");
            if (ScpcbD.Annex.Annex.Current?.Modules.Find(m => m.Number == nt[10..]) is { } nm)
            {
                var (eye, _) = nm.Photo;
                _player.Teleport(nm.W(eye), 0);
                _facility.UpdatePlayerRoom(_player.GlobalPosition);
            }
            if (nav != null) { nav.Data.State = 100; _inventory.SelectedItem = nav; }
            GD.Print($"navtest: in {nt[10..]}, nav {(nav != null ? "held" : "MISSING")}, PlayerRoom {_facility.PlayerRoom?.Template.Name ?? "null"}, RoomAt {_facility.RoomAt(_player.GlobalPosition)?.Template.Name ?? "null"}");
        }
        // --navlook=NNN: just outside SCP-NNN's door, looking out (is there a way in from the map?)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--navlook=")) is { } nl && _frames == 40
            && ScpcbD.Annex.Annex.Current?.Modules.Find(m => m.Number == nl[10..]) is { } lm)
        { _player.Teleport(lm.W(new Vector3(0, 0.05f, -0.9f)), Mathf.DegToRad(lm.RootYawDeg)); }
        // --nudgetest: a still Class-D in front of you, then walk forward into them (input) for 2.5 s
        if (ScpcbD.Core.CmdArgs.All.Contains("--nudgetest"))
        {
            if (_frames == 60)
            {
                _nudgeNpc = ScpcbD.World.Npcs.NpcHuman.All.Where(h => !h.IsDead && h.Type == ScpcbD.World.Npcs.NpcHuman.Kind.ClassD).OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (_nudgeNpc != null)
                {
                    _nudgeNpc.Role = ScpcbD.World.Npcs.HumanRole.None; _nudgeNpc.State = 99;   // brain off: standing still
                    var f = -_player.Camera.GlobalBasis.Z with { Y = 0 }; f = f.Normalized();
                    _nudgeNpc.GlobalPosition = _player.GlobalPosition + f * 1.6f + Vector3.Up * 0.1f;
                    _nudgeStart = _nudgeNpc.GlobalPosition;
                    GD.Print($"nudgetest: {_nudgeNpc.Name} placed 1.6 m ahead");
                }
            }
            if (_frames == 90 && _nudgeNpc != null) Input.ActionPress("move_forward");
            if (_frames == 90 + 150 && _nudgeNpc != null)
            {
                Input.ActionRelease("move_forward");
                var f = -_player.Camera.GlobalBasis.Z with { Y = 0 }; f = f.Normalized();
                float past = (_player.GlobalPosition - _nudgeNpc.GlobalPosition).Dot(f);
                GD.Print($"nudgetest: npc moved {(_nudgeNpc.GlobalPosition - _nudgeStart).Length():0.00} m, player is {past:0.00} m {(past > 0 ? "past them" : "behind them")}");
            }
        }
        // --stare173: a scientist who knows SCP-173 with it 4 m in front of them; then a line a second
        if (ScpcbD.Core.CmdArgs.All.Contains("--stare173") && Scp173 != null)
        {
            if (_frames > 60 && _frames % 40 == 0 && ScpcbD.Core.CmdArgs.All.Contains("--stareforce")) { _stareNpc?.TestStare(Scp173); if (_stareNpc != null) _player.Teleport(_stareNpc.GlobalPosition + new Vector3(1.2f, 0.3f, 0), 0); }
            if (_frames == 60)
            {
                _stareNpc = ScpcbD.World.Npcs.NpcHuman.All.Where(h => !h.IsDead && h.Role == ScpcbD.World.Npcs.HumanRole.Scientist && h.Group == null)
                    .OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (_stareNpc != null)
                {
                    _stareNpc.Learn("173", 1f, "test");
                    // they're brought to 173, wherever it is (events hold it in place), 4 m off along the most open line
                    var c = Scp173.GlobalPosition;
                    Vector3 best = c + Vector3.Back * 4f; float bestClear = -1;
                    var space = GetWorld3D().DirectSpaceState;
                    for (int a8 = 0; a8 < 8; a8++)
                    {
                        var dir = new Vector3(Mathf.Cos(a8 * Mathf.Tau / 8), 0, Mathf.Sin(a8 * Mathf.Tau / 8));
                        var hit = space.Cast(ScpcbD.Core.Ray.Q(c + Vector3.Up, c + Vector3.Up + dir * 8f, 1u));
                        float clear = hit.Count == 0 ? 8 : ((Vector3)hit["position"] - (c + Vector3.Up)).Length();
                        if (clear > bestClear) { bestClear = clear; best = c + dir * Mathf.Min(4f, clear - 0.8f); }
                    }
                    _stareNpc.PlaceAt(new Vector3(best.X, best.Y + 0.1f, -best.Z) / Units.BlitzToMeters);
                    Scp173.ModelVisible = true;
                    _player.Teleport(best + (best - c).Normalized() * 2.5f + Vector3.Up * 0.2f, 0);
                    GD.Print($"stare173: npc {c} 173 placed {Scp173.GlobalPosition} (wanted {best})");
                    GD.Print($"stare173: {_stareNpc.Name} with 173 4 m ahead");
                }
            }
            if (_stareNpc != null && _frames > 60) Scp173.ModelVisible = true;
            if (_stareNpc != null && _frames > 60 && _frames % 70 == 0 && _frames < 60 + 70 * 25)
                GD.Print($"stare173: t={(_frames - 60) / 70}s 173 {Scp173.GlobalPosition} npc {_stareNpc.GlobalPosition} dist {_stareNpc.GlobalPosition.DistanceTo(Scp173.GlobalPosition):0.0} sees {_stareNpc.CanSee(Scp173.GlobalPosition)} goal {_stareNpc.GoalTactic} know {_stareNpc.Know("173"):0.00} vis {Scp173.Visible} grp {_stareNpc.Group != null} listed {_stareNpc.ScpListed(Scp173)} parent {Scp173.GetParent()?.Name}/{_stareNpc.GetParent()?.Name}");
        }
        // --walletpick: full pockets with a wallet among them; a Level 2 keycard picked up goes into the wallet
        // (--walletpick=Name:temp picks up that instead, e.g. Quarter:25ct)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x == "--walletpick" || x.StartsWith("--walletpick=")) is { } wp && _frames == 60)
        {
            var b = _player.GlobalPosition / Units.BlitzToMeters;
            var what = wp.Contains('=') ? wp[13..].Split(':') : new[] { "Level 2 Key Card", "key2" };
            var key = _facility.SpawnItem(what[0], what[1], b.X, b.Y, -b.Z);
            var wal = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "wallet");
            GD.Print($"walletpick: slots free {_inventory.Slots.Count(x => x == null)} wallet {(wal != null)}");
            _inventory.PickItem(key);
            int inWallet = wal == null ? -1 : System.Array.FindIndex(wal.Data.SecondInv, d => d == key.Data);
            GD.Print($"walletpick: msg '{Messages.Text}' picked {key.Data.Picked} visible {key.Visible} wallet slot {inWallet}");
            if (wal != null) { _inventory.OpenContainer(wal); GD.Print($"walletpick: wallet opens with [{string.Join(", ", _inventory.OtherSlots.Where(x => x != null).Select(x => x!.Data.Name))}]"); _inventory.CloseContainer(); }
        }
        // --dropmany=N[:Name:temp]: N items (46 playing cards by default) put in the hand and dropped one a tick through the
        // real drop (user 2026-12-21: a player crashed after dropping 46 playing cards)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--dropmany=")) is { } dm && _frames >= 60)
        {
            var f = dm[11..].Split(':');
            int n = int.Parse(f[0]);
            string dn = f.Length > 2 ? f[1] : "Playing Card", dt = f.Length > 2 ? f[2] : "misc";
            if (_frames < 60 + n)
            {
                var b = _player.GlobalPosition / Units.BlitzToMeters;
                var it = _facility.SpawnItem(dn, dt, b.X, b.Y, -b.Z);
                it.Data.Picked = true; it.Visible = false;
                int free = _inventory.FreeSlot();
                if (free >= 0) { _inventory.Slots[free] = it; _inventory.DropItem(it); }
                if (_frames == 60 + n - 1) GD.Print($"dropmany: dropped {n} {dn}; items in the world {_facility.Items.Count}");
            }
            if (_frames % 350 == 0) GD.Print($"dropmany t={_frames}: {Engine.GetFramesPerSecond()} fps, {_facility.Items.Count(i => IsInstanceValid(i) && !i.Data.Picked && i.Data.Name == dn)} {dn} on the floor");
        }
        TunnelTestTick(); ShotTestsTick(); ShaftTestTick();   // --nettunnels, --cpshots, --doccodes
        if (!ScpcbD.Net.CoopNet.Active) ElevTestTick();   // --netelevtest alone (co-op runs it from NetTick)
        // --navbat: an Ultimate handed over nearly flat, held out for 5 s
        if (ScpcbD.Core.CmdArgs.All.Contains("--navbat"))
        {
            var nv = _inventory.Slots.FirstOrDefault(x => x?.Data.Template.Name == "S-NAV Navigator Ultimate");
            if (nv != null && _frames == 60) { nv.Data.State = 1; _inventory.SelectedItem = nv; GD.Print("navbat: start 1"); }
            if (nv != null && _frames == 60 + 350) GD.Print($"navbat: after 5 s state {nv.Data.State}");
        }
        // --endshot: ending A1 straight away, after 1 h 2 min 5 s of play (the panel's playtime line)
        if (ScpcbD.Core.CmdArgs.All.Contains("--endshot") && _frames == 60)
        { _playTime = 3725; WorldState.SelectedEnding = "A1"; WorldState.EscapeGate = "A"; _player.KillTimer = -400; }
        // Chaos (user 2026-12-18): "breaches all hostile scps" - once the intro is over (a few seconds in, or on leaving
        // SCP-173's intro chamber), every annex SCP that can break out does, and SCP-106 comes within half a minute
        if (!_chaosBreached && ScpcbD.Core.Difficulty.IsChaos && _frames >= 350 && _player.KillTimer >= 0
            && (!_intro || _facility.PlayerRoom?.Template.Name is not ("173" or "room173")))
        {
            _chaosBreached = true;
            int n = 0;
            if (ScpcbD.Annex.Annex.Current is { } cx) foreach (var m in cx.Modules) if (m.CanBreach && m.ForceBreach()) n++;
            if (Scp106 != null && Scp106.State > 70 * 30) Scp106.State = 70 * 30;
            GD.Print($"chaos: {n} annex breaches");
        }
        // --stress (user 2026-12-17): every SCP out at once - the annex breaches, 106 hunting, NTF and Omega-7 in
        if (_frames == 350 && ScpcbD.Core.CmdArgs.All.Contains("--stress"))
        {
            int n = 0;
            if (ScpcbD.Annex.Annex.Current is { } ax) foreach (var m in ax.Modules) if (m.CanBreach && m.ForceBreach()) n++;
            if (Scp106 != null) Scp106.State = 0;
            _events.ForceMtfSpawn();
            ScpcbD.Annex.AnnexAble.Forced = true;
            GD.Print($"stress: {n} annex breaches, 106 hunting, NTF + Omega-7 called; npcs {ScpcbD.World.Npcs.NpcHuman.All.Count}");
        }
        // --tour=N: the player is put down in N rooms spread over the whole map, 3 s each, then quits: a whole-run fps
        // check with the spike log (--spikelog=file) recording every room it passes through
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--tour=")) is { } tour) Tour(int.Parse(tour[7..]));
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--walktour=")) is { } wtour) WalkTour(wtour[11..]);
        // --sleeptest: doors and items sleep at rest and wake on any change (2026-12-17 perf pass)
        if (ScpcbD.Core.CmdArgs.All.Contains("--sleeptest")) SleepTest();
        // --itemy=TEMPNAME: where items of that kind have come to rest (Blitz Y), every 2 s
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--itemy=")) is { } iy && _frames % 140 == 0)
            foreach (var it in _facility.Items.Where(i => IsInstanceValid(i) && i.Data.TempName == iy[8..]))
            {
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var mi in it.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                {
                    var bb = mi.GlobalTransform * mi.GetAabb();
                    lo = Mathf.Min(lo, bb.Position.Y); hi = Mathf.Max(hi, bb.End.Y);
                }
                if (_frames == 140) { void Dump(Node n, string ind) { GD.Print($"itemy tree {ind}{n.Name} [{n.GetClass()}] {(n is Node3D n3 ? n3.Transform.ToString() : "")}{(n is MeshInstance3D m3 ? $" skin={m3.Skin != null} skel={m3.Skeleton}" : "")}"); foreach (var c in n.GetChildren()) Dump(c, ind + "  "); } Dump(it, ""); foreach (var sk in it.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>()) for (int bi = 0; bi < sk.GetBoneCount(); bi++) GD.Print($"itemy bone {sk.GetBoneName(bi)} world {(sk.GlobalTransform * sk.GetBoneGlobalPose(bi)).Origin} rest {(sk.GlobalTransform * sk.GetBoneGlobalRest(bi)).Origin}"); foreach (var mi in it.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) { var arr = mi.Mesh.SurfaceGetArrays(0); var vs = (Vector3[])arr[(int)Mesh.ArrayType.Vertex]; GD.Print($"itemy verts {vs.Length} local y {vs.Min(v => v.Y):0.0}..{vs.Max(v => v.Y):0.0}"); } }
                var down = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(it.GlobalPosition + Vector3.Up * 0.5f, it.GlobalPosition + Vector3.Down * 2f, 1));
                GD.Print($"itemy t={_frames}: {it.Data.Name} at blitz ({it.Data.X:0.000}, {it.Data.Y:0.000}, {it.Data.Z:0.000}) node {it.GlobalPosition} mesh y {lo:0.000}..{hi:0.000} surface below {(down.Count > 0 ? ((Vector3)down["position"]).Y.ToString("0.000") : "-")}");
            }
        // --levertest (with --poplog): a scientist with a Level 3 card stood on room2sl's floor, told the lockdown is
        // lifted from there; logs until they work the lever, and how far from it they were
        if (ScpcbD.Core.CmdArgs.All.Contains("--levertest") && _frames == 300
            && _facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name == "room2sl") is { } sl
            && ScpcbD.World.Npcs.NpcHuman.All.FirstOrDefault(h => h.Role == ScpcbD.World.Npcs.HumanRole.Scientist && !h.IsDead) is { } ltNpc)
        {
            foreach (var d in _facility.Doors) if (d.Data.Room?.Template.Name == "checkpoint1") d.Locked = true;
            var at = ScpcbD.World.Npcs.Population.NearestNav(Units.FromBlitz(sl.X, sl.Y + 0.3f, sl.Z)) ?? Units.FromBlitz(sl.X, sl.Y + 0.3f, sl.Z);
            ltNpc.GlobalPosition = at + Vector3.Up * 0.3f; ltNpc.KeyLevel = System.Math.Max(ltNpc.KeyLevel, 3);
            ltNpc.TestNeedControl("room2sl"); _cpGuard = ltNpc;
            {
                var lp = ScpcbD.Game.Events.EventSystem.ControlPoint(sl)!.Value;
                foreach (var w in _facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All.Where(w => w.G3.DistanceTo(lp) < 14).OrderBy(w => w.G3.Y))
                    GD.Print($"levertest wp {w.G3} d {w.G3.DistanceTo(lp):0.0} links {w.Connected.Count(c => c != null)} door {w.Door?.Index.ToString() ?? "-"} room {w.Room?.Template.Name}");
                // floor between the two levels (stairs): every surface met going down, at 0.45 m steps over the room
                var space = GetWorld3D().DirectSpaceState; var c0 = Units.FromBlitz(sl.X, sl.Y, sl.Z);
                var mids = new System.Collections.Generic.List<string>();
                for (int gz = -18; gz <= 18; gz++)
                    for (int ix = -18; ix <= 18; ix++)
                    {
                        var from = c0 + new Vector3(ix * 0.45f, 6.8f, gz * 0.45f);
                        for (int k = 0; k < 4; k++)
                        {
                            var h = space.Cast(ScpcbD.Core.Ray.Q(from, from + Vector3.Down * 8, 1));
                            if (h.Count == 0) break;
                            var hp = (Vector3)h["position"]; float y = hp.Y - c0.Y;
                            if (y > 0.4f && y < 3.4f && ((Vector3)h["normal"]).Y > 0.5f) mids.Add($"({hp.X - c0.X:0.0},{y:0.0},{hp.Z - c0.Z:0.0})");
                            from = hp + Vector3.Down * 0.1f;
                        }
                    }
                GD.Print($"levertest stairs {mids.Count}: {string.Join(" ", mids.Take(200))}");
            }
            GD.Print($"levertest: {ltNpc.Name} in room2sl at {at}, lever at {ScpcbD.Game.Events.EventSystem.ControlPoint(sl)}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--levertest") && _cpGuard != null && IsInstanceValid(_cpGuard) && _frames % 140 == 0
            && _facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name == "room2sl") is { } sl2 && ScpcbD.Game.Events.EventSystem.ControlPoint(sl2) is { } leverAt)
            GD.Print($"levertest t={_frames}: {_cpGuard.Name} {_cpGuard.GoalText} {_cpGuard.GlobalPosition.DistanceTo(leverAt):0.0} m from the lever, checkpoint1 locked {_facility.Doors.Any(d => d.Data.Room?.Template.Name == "checkpoint1" && d.Locked)}");
        // --guardcp (with --poplog): every checkpoint in lockdown; the first guard whose way out that cuts goes to lift it
        if (ScpcbD.Core.CmdArgs.All.Contains("--guardcp") && _frames == 300)
        {
            foreach (var d in _facility.Doors) if (d.Data.Room?.Template.Name is "checkpoint1" or "checkpoint2") d.Locked = true;
            var gd = ScpcbD.World.Npcs.NpcHuman.All.FirstOrDefault(h => h.Role == ScpcbD.World.Npcs.HumanRole.Guard && !h.IsDead && h.TestClearWay());
            GD.Print(gd == null ? "guardcp: no guard was cut off" : $"guardcp: {gd.Name} set off");
            if (gd != null) _cpGuard = gd;
        }
        if (_cpGuard != null && IsInstanceValid(_cpGuard) && _frames % (_frames < 700 ? 20 : 700) == 0)
            GD.Print($"guardcp: {_cpGuard.Name} goal {_cpGuard.GoalText} in {ScpcbD.World.Npcs.Population.RoomAt(_cpGuard.GlobalPosition)?.Template.Name ?? "-"}");
        // --smartwallet (with --give=smartwallet,key3,key5,gasmask): load cards, try a gas mask, hold it at keycard doors
        if (ScpcbD.Core.CmdArgs.All.Contains("--smartwallet") && _frames == 60
            && _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "smartwallet") is { } sw)
        {
            string Inv() => string.Join(", ", _inventory.Slots.Where(x => x != null).Select(x => ScpcbD.Player.Inventory.ShownName(x!.Data)));
            _inventory.SelectedItem = sw; _inventory.OnUsed(); GD.Print($"smart: empty use -> '{Messages.Text}' selected {_inventory.SelectedItem?.Data.Name ?? "-"}");
            foreach (var k in new[] { "key3", "key5", "gasmask" })
            {
                var c = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == k);
                if (c == null) continue;
                _inventory.Combine(c, sw); GD.Print($"smart: +{k} -> '{Messages.Text}' | inv [{Inv()}]");
            }
            foreach (int lv in new[] { 3, 5 })
            {
                var door = _facility.Doors.FirstOrDefault(d => d.Data.KeyCard == lv);
                if (door == null) continue;
                _inventory.SelectedItem = sw; _inventory.OnUsed();
                GD.Print($"smart: held level {_inventory.SelectedKeyLevel()}, view {_inventory.ViewForSelected()}");
                door.Use(_inventory); GD.Print($"smart: L{lv} door -> '{Messages.Text}'");
            }
        }
        // --bagclick=TEMP (with --give=medbag,...): the medical items go into the bag, then TEMP's pocket is double-clicked
        // through the inventory's own click handler; 8 s later, what's left
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--bagclick=")) is { } bcl && _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "medbag") is { } bcBag)
        {
            if (_frames == 60)
            {
                foreach (var k in _inventory.Slots.Where(x => x != null && ScpcbD.Player.Inventory.MedBagFits(x)).ToList()) { _inventory.Combine(k!, bcBag); GD.Print($"bagclick: '{Messages.Text}'"); }
                _player.Injuries = 2f; _inventory.ToggleInventory(); _inventory.OpenContainer(bcBag);
            }
            if (_frames is 70 or 72 or 74 or 76)
            {
                int at = System.Array.FindIndex(_inventory.OtherSlots, x => x?.Data.TempName == bcl[11..]);
                if (at >= 0) _bagClickAt = GetNode<InventoryUi>("Hud/InventoryUi").SlotCentre(at);
                GetNode<InventoryUi>("Hud/InventoryUi")._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = _frames is 70 or 74, Position = _bagClickAt, GlobalPosition = _bagClickAt, DoubleClick = _frames == 74 });
            }
            if (_frames is 80 or 80 + 70 * 8)
                GD.Print($"bagclick: f{_frames} held {_inventory.SelectedItem?.Data.Name ?? "-"}, injuries {_player.Injuries:0.00}, bag [{string.Join(", ", ScpcbD.Player.Inventory.Contents(bcBag.Data).Select(d => d.TempName))}], '{Messages.Text}'");
        }
        // --medbagtest: four first aid kits at a medical bag (the fourth won't fit); hurt; one kit used out of the bag
        if (ScpcbD.Core.CmdArgs.All.Contains("--medbagtest"))
        {
            var bag = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "medbag");
            if (bag != null && _frames == 60)
            {
                // SCP-500 and SCP-006 go in too (user 2026-12-17)
                foreach (var k in _inventory.Slots.Where(x => x?.Data.TempName is "scp500" or "scp006" or "scp005" or "scp427" or "tincture030").ToList()) { _inventory.Combine(k!, bag); GD.Print($"medbag: '{Messages.Text}'"); }
                foreach (var k in _inventory.Slots.Where(x => x?.Data.TempName == "firstaid").ToList()) { _inventory.Combine(k!, bag); GD.Print($"medbag: '{Messages.Text}'"); }
                _inventory.Combine(_inventory.Slots.First(x => x?.Data.TempName == "gasmask")!, bag); GD.Print($"medbag: gas mask -> '{Messages.Text}'");
                GD.Print($"medbag: holds {ScpcbD.Player.Inventory.Contents(bag.Data).Count()} of {bag.Data.InvSlots}");
                _player.Injuries = 2f;
                _inventory.ToggleInventory(); _inventory.OpenContainer(bag);
            }
            if (bag != null && _frames == 90)
            {
                var kit = _inventory.OtherSlots.First(x => x != null)!;
                _inventory.SelectedItem = kit; _inventory.CloseContainer(); _inventory.CloseForUse();
                GD.Print($"medbag: holding {kit.Data.Name} from the bag, injuries {_player.Injuries:0.00}");
            }
            if (bag != null && _frames == 90 + 70 * 8)
                GD.Print($"medbag: after 8 s injuries {_player.Injuries:0.00}, bag holds {ScpcbD.Player.Inventory.Contents(bag.Data).Count()}, selected {_inventory.SelectedItem?.Data.Name ?? "-"}");
        }
        // --guardwatch: every 10 s, each guard / MTF: zone, goal, how far it moved since the last report (user 2026-12-17:
        // "mtf guards do not move in hcz and ez")
        if (ScpcbD.Core.CmdArgs.All.Contains("--guardwatch") && _frames % 700 == 0 && _frames > 0)
        {
            int still = 0, n = 0;
            foreach (var g in ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Role == ScpcbD.World.Npcs.HumanRole.Guard && !h.IsDead))
            {
                var r = ScpcbD.World.Npcs.Population.RoomAt(g.GlobalPosition);
                float moved = _gwLast.TryGetValue(g, out var lp) ? lp.DistanceTo(g.GlobalPosition) : -1;
                _gwLast[g] = g.GlobalPosition; n++;
                if (moved >= 0 && moved < 0.5f) still++;
                GD.Print($"[GW] {g.Name} z{r?.Zone}/{r?.Region} {r?.Template.Name ?? "-"} moved {moved:0.0} m | {g.WatchState}");
            }
            foreach (var m in ScpcbD.World.Npcs.NpcMtf.All.Where(m => IsInstanceValid(m)))
            {
                var r = ScpcbD.World.Npcs.Population.RoomAt(m.GlobalPosition);
                float moved = _gwLast.TryGetValue(m, out var lp) ? lp.DistanceTo(m.GlobalPosition) : -1;
                _gwLast[m] = m.GlobalPosition;
                GD.Print($"[GW] MTF {m.Name} z{r?.Zone}/{r?.Region} {r?.Template.Name ?? "-"} moved {moved:0.0} m | state {m.State} spd {m.CurrSpeed:0.0000}");
            }
            GD.Print($"[GW] t={_frames / 70}s guards {n}, still {still}");
        }
        // --bandoliertest (with --give=bandolier,p90,p90mag,p90mag,dart027,gasmask): ammo goes in, the gas mask doesn't; an
        // emptied P90 reloads from a magazine in the bandolier's pouches; then the pouches are opened (2 x 3)
        if (ScpcbD.Core.CmdArgs.All.Contains("--bandoliertest") && _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == ScpcbD.World.Guns.Bandolier) is { } band)
        {
            var p90 = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == ScpcbD.World.Guns.P90);
            if (_frames == 60)
            {
                foreach (var m in _inventory.Slots.Where(x => x != null && ScpcbD.World.Guns.IsMag(x.Data.TempName))) m!.Data.State = ScpcbD.World.Guns.P90Mag;   // --give leaves them empty
                foreach (var it in _inventory.Slots.Where(x => x != null && x != band && x != p90 && x.Data.TempName != "paper").ToList()) { _inventory.Combine(it!, band); GD.Print($"bandolier: {it!.Data.Name} -> '{Messages.Text}'"); }
                GD.Print($"bandolier: holds {string.Join(", ", ScpcbD.Player.Inventory.Contents(band.Data).Select(d => $"{d.Name}({d.State})"))} of {band.Data.InvSlots}; slots left {string.Join(",", _inventory.Slots.Where(x => x != null).Select(x => x!.Data.TempName))}");
                if (p90 != null) { p90.Data.State = 0; p90.Data.State2 = 0; _inventory.SelectedItem = p90; }
            }
            if (_frames == 90 && p90 != null) _gun.ForceReload = true;
            if (_frames == 90 + 70 * 4 && p90 != null)
                GD.Print($"bandolier: after reload P90 {p90.Data.State}+{p90.Data.State2}, pouches {string.Join(", ", ScpcbD.Player.Inventory.Contents(band.Data).Select(d => d.Name))}");
            if (_frames == 90 + 70 * 5) { _inventory.SelectedItem = null; _inventory.ToggleInventory(); _inventory.OpenContainer(band); }
        }
        // --carriershot=open|floor: the trifold wallet opened, or a wallet, a trifold wallet and a medical bag on the floor ahead
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--carriershot=")) is { } cs && _frames == 60)
        {
            if (cs.EndsWith("open") && _inventory.Slots.FirstOrDefault(x => x?.Data.Name == "Trifold Wallet") is { } tw)
            {
                foreach (var it in _inventory.Slots.Where(x => x != null && x != tw && x.Data.TempName.StartsWith("key")).ToList()) _inventory.Combine(it!, tw);
                _inventory.ToggleInventory(); _inventory.OpenContainer(tw);
            }
            else
            {
                var f = (-_player.Camera.GlobalBasis.Z with { Y = 0 }).Normalized(); var side = f.Cross(Vector3.Up);
                var names = new[] { ("Wallet", "wallet"), ("Trifold Wallet", "wallet"), ("Medical Bag", "medbag") };
                for (int i = 0; i < 3; i++)
                {
                    var cp = _player.GlobalPosition + f * 1.1f + side * ((i - 1) * 0.35f) + Vector3.Up * 0.3f;
                    var b = cp / Units.BlitzToMeters;
                    _facility.SpawnItem(names[i].Item1, names[i].Item2, b.X, b.Y, -b.Z);
                }
                _player.PitchDeg = 50;
            }
        }
        // --walletsort: everything but the wallet goes into it, it opens, SORT is clicked through the input path
        // --lottatest (with --give=wallet:Trifold Wallet): its 15 pockets filled with keycards, then the achievement checked
        if (ScpcbD.Core.CmdArgs.All.Contains("--lottatest"))
        {
            var tw = _inventory.Slots.FirstOrDefault(x => x?.Data.Name == "Trifold Wallet");
            if (_frames == 60 && tw != null)
            {
                var b = _player.GlobalPosition / Units.BlitzToMeters;
                for (int i = 0; i < 15 && i < tw.Data.SecondInv.Length; i++)
                {
                    var t = ScpcbD.Sim.Items.ItemTemplates.All.Find(x => x.TempName == "key" + (1 + i % 5))!;
                    var card = _facility.SpawnItem(t.Name, t.TempName, b.X, b.Y, -b.Z);
                    card.Data.Picked = true; card.Visible = false;
                    tw.Data.SecondInv[i] = card.Data;
                }
                GD.Print($"lottatest: filled {tw.Data.InvSlots} pockets, unlocked {ScpcbD.Core.Achievements.Unlocked[ScpcbD.Core.Achievements.LottaMoney]}");
            }
            if (_frames == 120) GD.Print($"lottatest: after, unlocked {ScpcbD.Core.Achievements.Unlocked[ScpcbD.Core.Achievements.LottaMoney]} ({ScpcbD.Core.Achievements.Info(ScpcbD.Core.Achievements.LottaMoney).name})");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--walletsort") && _frames >= 60 && _frames <= 80)
        {
            string Names(ItemNode?[] a) => string.Join(", ", a.Select(x => x?.Data.Name ?? "-"));
            var wal = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "wallet");
            var ui = GetNode<InventoryUi>("Hud/InventoryUi");
            if (_frames == 60 && wal != null)
            {
                foreach (var it in _inventory.Slots.Where(x => x != null && x != wal).ToList()) _inventory.Combine(it!, wal);
                _inventory.ToggleInventory(); _inventory.OpenContainer(wal);
                GD.Print($"walletsort before [{Names(_inventory.OtherSlots)}] button {ui.SortCentre()}");
            }
            if (_frames == 64 && ui.SortCentre() is { } sc) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = sc, GlobalPosition = sc });
            if (_frames == 66 && ui.SortCentre() is { } sc2) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = sc2, GlobalPosition = sc2 });
            if (_frames == 70) GD.Print($"walletsort after [{Names(_inventory.OtherSlots)}]");
            // --walletempty as well: then the EMPTY button under it (user 2026-12-16)
            if (ScpcbD.Core.CmdArgs.All.Contains("--walletempty"))
            {
                if (_frames == 72 && ui.EmptyCentre() is { } ec) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = ec, GlobalPosition = ec });
                if (_frames == 74 && ui.EmptyCentre() is { } ec2) Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = ec2, GlobalPosition = ec2 });
                if (_frames == 78) GD.Print($"walletempty after [{Names(_inventory.OtherSlots)}] dropped near: {string.Join(", ", _inventory.WorldItems.Where(i => IsInstanceValid(i) && !i.Data.Picked && i.GlobalPosition.DistanceTo(_player.GlobalPosition) < 2).Select(i => i.Data.Name))}");
            }
        }
        // --storageclip-test[=N]: file documents (one twice), a keycard and an annex document into a Storage Clipboard, put
        // an annex document on an ordinary clipboard, then open the binder and turn N items on with the wheel (screenshot)
        // --invtest2 (2026-12-19 round): a full inventory + a clipboard picks up a document onto it; the PTFE box and its key
        // combine through Inventory.Combine (the chained ExtraCombine: SCP-010 used to drop SCP-068's)
        // --padtest: pad buttons sent through the engine's input path (no pad needed): Y opens the inventory, Y closes it,
        // Start pauses, LB blinks (src/Core/Gamepad.cs)
        if (ScpcbD.Core.CmdArgs.All.Contains("--padtest"))
        {
            void Pad(JoyButton b, bool down) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = down, Device = 0 });
            switch (_frames)
            {
                case 150: Pad(JoyButton.Y, true); break;
                case 152: Pad(JoyButton.Y, false); break;
                case 170: GD.Print($"padtest Y: inventory open {_inventory.InvOpen}"); Pad(JoyButton.Y, true); break;
                case 172: Pad(JoyButton.Y, false); break;
                case 190: GD.Print($"padtest Y again: inventory open {_inventory.InvOpen}"); Pad(JoyButton.LeftShoulder, true); break;
                case 196: GD.Print($"padtest LB: blink pressed {Input.IsActionPressed(Sn.Of("blink"))} blinktimer {_player.BlinkTimer:0}"); Pad(JoyButton.LeftShoulder, false); break;
                case 210: Pad(JoyButton.Start, true); break;
                case 212: Pad(JoyButton.Start, false); break;
                case 230: GD.Print($"padtest Start: paused {_pause?.Open} tree paused {GetTree().Paused}"); break;
            }
        }
        // --padbindtest: crouch rebound to B through the capture (a simulated press), then B crouches; binds reset after
        if (ScpcbD.Core.CmdArgs.All.Contains("--padbindtest"))
        {
            void Pad(JoyButton b, bool down) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = down, Device = 0 });
            switch (_frames)
            {
                case 120: ScpcbD.Core.Gamepad.Capturing = "crouch"; break;
                case 125: Pad(JoyButton.B, true); break;
                case 127: Pad(JoyButton.B, false); break;
                case 130: GD.Print($"padbind: crouch={ScpcbD.Core.Gamepad.ButtonName(ScpcbD.Core.Gamepad.Get("crouch"))} back={ScpcbD.Core.Gamepad.ButtonName(ScpcbD.Core.Gamepad.Get("back"))} capturing={ScpcbD.Core.Gamepad.Capturing ?? "-"} crouched={_player.Crouch}"); break;
                case 140: Pad(JoyButton.B, true); break;
                case 142: Pad(JoyButton.B, false); break;
                case 150: GD.Print($"padbind: after B crouched={_player.Crouch}"); Pad(JoyButton.X, true); break;
                case 152: Pad(JoyButton.X, false); break;
                case 160: GD.Print($"padbind: after X (now unbound) crouched={_player.Crouch}"); ScpcbD.Core.Gamepad.ResetBinds(); break;
            }
        }
        // --shottest: the screenshot key, pressed as an action
        if (ScpcbD.Core.CmdArgs.All.Contains("--shottest") && _frames == 200)
        { Input.ParseInputEvent(new InputEventAction { Action = "screenshot", Pressed = true }); Input.ParseInputEvent(new InputEventAction { Action = "screenshot", Pressed = false }); }
        if (ScpcbD.Core.CmdArgs.All.Contains("--shottest") && _frames == 230) GD.Print($"shottest message: '{Messages.Text}'");
        if (ScpcbD.Core.CmdArgs.All.Contains("--invtest2") && _frames == 90)
        {
            ItemNode Give(string name, string temp) { var b = _player.GlobalPosition / Units.BlitzToMeters; var it = _facility.SpawnItem(name, temp, b.X, b.Y, -b.Z); it.Data.Picked = true; it.Visible = false; int f = _inventory.FreeSlot(); if (f >= 0) _inventory.Slots[f] = it; return it; }
            var key = Give("PTFE Box Key", "key068"); var box = Give("PTFE Box", "box068");
            box.Data.State = 0;   // empty: the "lid lifts, empty" answer, no figure woken
            _inventory.Combine(key, box);
            GD.Print($"invtest2 combine: '{Messages.Text}'");
            var clip = Give("Clipboard", "clipboard");
            while (_inventory.FreeSlot() >= 0) Give("Level 1 Key Card", "key1");
            var b0 = _player.GlobalPosition / Units.BlitzToMeters;
            var doc = _facility.SpawnItem("Document SCP-079", "paper", b0.X, b0.Y, -b0.Z);
            _inventory.PickItem(doc);
            GD.Print($"invtest2 pickup: '{Messages.Text}' on clipboard={clip.Data.SecondInv?.Contains(doc.Data)} picked={doc.Data.Picked}");
            // a medical bag: the slot the PTFE key held swapped for one (the inventory stays full)
            int ki = System.Array.IndexOf(_inventory.Slots, key);
            var bag = _facility.SpawnItem("Medical Bag", "medbag", b0.X, b0.Y, -b0.Z); bag.Data.Picked = true; bag.Visible = false;
            if (ki >= 0) _inventory.Slots[ki] = bag;
            var kit = _facility.SpawnItem("First Aid Kit", "firstaid", b0.X, b0.Y, -b0.Z);
            _inventory.PickItem(kit);
            GD.Print($"invtest2 medbag: '{Messages.Text}' in bag={bag.Data.SecondInv?.Contains(kit.Data)} picked={kit.Data.Picked}");
            var junk = _facility.SpawnItem("9V Battery", "bat", b0.X, b0.Y, -b0.Z);
            _inventory.PickItem(junk);
            GD.Print($"invtest2 battery (not medical): '{Messages.Text}' picked={junk.Data.Picked}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--1499test") && _frames == 760 && _atmo is { } atm)
            GD.Print($"1499 fog after: room {_facility.PlayerRoom?.Template.Name} outdoor {atm.Outdoor != null} fogcol {atm.Environment.FogLightColor} bg {atm.Environment.BackgroundMode}/{atm.Environment.BackgroundColor} amb {atm.Environment.AmbientLightColor}");
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--deathlong")) is { } dl && _frames == 130)
            _player.DeathMsg = string.Concat(Enumerable.Repeat("Subject D-9341 was found dead in a corridor of Light Containment with injuries consistent with a long, long fall, and the following text is here only to make this message far too long for the game over screen. ", dl.Length > 12 ? int.Parse(dl[12..]) : 6));
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--storageclip-test")) is { } sct)
        {
            if (_frames == 60)
            {
                ItemNode Give(string name, string temp) { var b = _player.GlobalPosition / Units.BlitzToMeters; var it = _facility.SpawnItem(name, temp, b.X, b.Y, -b.Z); it.Data.Picked = true; it.Visible = false; int f = _inventory.FreeSlot(); if (f >= 0) _inventory.Slots[f] = it; return it; }
                var sc = Give(ScpcbD.Player.StorageClip.Name, ScpcbD.Player.StorageClip.Temp);
                var clip = Give("Clipboard", "clipboard");
                var adocs = ScpcbD.Sim.Items.ItemTemplates.All.Where(t => t.TempName == "adoc" && t.Name.StartsWith("Document SCP-")).Take(2).ToList();
                var docs = new System.Collections.Generic.List<ItemNode> { Give("Document SCP-079", "paper"), Give("Document SCP-079", "paper"), Give("Document SCP-895", "paper"), Give("Level 1 Key Card", "key1") };
                foreach (var t in adocs) docs.Add(Give(t.Name, "adoc"));
                foreach (var d in docs) { _inventory.Combine(d, sc); GD.Print($"sctest file {d.Data.Name}: '{Messages.Text}'"); }
                var extra = Give(adocs.Count > 1 ? adocs[1].Name : "Document SCP-860", adocs.Count > 1 ? "adoc" : "paper");
                _inventory.Combine(extra, clip); GD.Print($"sctest clipboard {extra.Data.Name}: '{Messages.Text}'");
                GD.Print($"sctest storage holds [{string.Join("; ", ScpcbD.Player.StorageClip.Sorted(sc.Data).Select(x => x.Name))}]");
                _inventory.SelectedItem = sc; _inventory.OnUsed();
            }
            if (_frames > 60 && _frames <= 60 + (sct.Contains('=') ? int.Parse(sct[(sct.IndexOf('=') + 1)..]) : 0))
                Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true });
            if (_frames == 100) GD.Print($"sctest paper trail: found {ScpcbD.Player.DocCollection.Found.Count} [{string.Join("; ", ScpcbD.Player.DocCollection.Found)}] of {ScpcbD.Player.DocCollection.Total} in the facility");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--cliptest") && _frames == 60)
        {
            string Names(ItemNode?[] a) => string.Join(", ", a.Where(x => x != null).Select(x => x!.Data.Name));
            var clip = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "clipboard");
            var wal = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "wallet");
            var doc = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName == "paper");
            var key = _inventory.Slots.FirstOrDefault(x => x?.Data.TempName is "key0" or "key1");
            GD.Print($"clip before: inv [{Names(_inventory.Slots)}] clipSlots {clip?.Data.InvSlots} walletSlots {wal?.Data.InvSlots}");
            if (clip != null && doc != null) { _inventory.Combine(doc, clip); GD.Print($"clip: '{Messages.Text}' inv [{Names(_inventory.Slots)}]"); }
            if (wal != null && key != null) { _inventory.Combine(key, wal); GD.Print($"wallet: '{Messages.Text}'"); }
            if (clip != null) { _inventory.OpenContainer(clip); GD.Print($"clipboard holds [{Names(_inventory.OtherSlots)}]"); var d = _inventory.OtherSlots.FirstOrDefault(x => x != null); if (d != null) { _inventory.DropFromContainer(d); _inventory.CloseContainer(); GD.Print($"dropped {d.Data.Name}: picked {d.Data.Picked} visible {d.Visible} clip empty img {clip.Data.UseInvImg2}"); } }
            if (wal != null) { _inventory.OpenContainer(wal); GD.Print($"wallet holds [{Names(_inventory.OtherSlots)}]"); _inventory.CloseContainer(); }
            _inventory.ToggleInventory(); _inventory.ToggleInventory();
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--usetest=")) is { } ut)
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
        // --looktest: synthetic mouse motion every frame from frame 300; logs whether the view turns (user report
        // 2026-12-12: "if the player is wounded enough they can no longer move the mouse")
        if (ScpcbD.Core.CmdArgs.All.Contains("--looktest") && _frames > 300)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
            Input.ParseInputEvent(new InputEventMouseMotion { Relative = new Vector2(4, 0) });
            if (_frames % 120 == 0) GD.Print($"looktest: yaw {_player.YawDeg:0.0} mouse {Input.MouseMode} inj {_player.Injuries:0.0} blood {_player.Bloodloss:0} blur {BlurFx.BlurVolume:0.00} kill {_player.KillTimer:0} playable {_player.Playable} crouch {_player.Crouch} fps {Engine.GetFramesPerSecond()}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--blurtest") && _frames > 60) { Drinks.BlurTimer = 900; _player.YawDeg += 1.5f; if (_frames % 60 == 0) GD.Print($"blur {BlurFx.BlurVolume:0.00} fps {Engine.GetFramesPerSecond()}"); }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--screentest")) is { } stt && _screens != null)
        {
            // stand 0.7 in front of the n-th readable screen (toward its room's centre), look at it, click
            int nth = stt.Length > 13 ? int.Parse(stt[13..]) : 0;
            if (_frames == 60)
            {
                var all = _facility.RoomNodes.SelectMany(kv => kv.Value.GetNodeOrNull("Entities")?.GetChildren().OfType<Marker3D>()
                    .Where(m => (string)m.GetMeta(Sn.Of("kind"), "") == "screen" && (string)m.GetMeta(Sn.Of("path"), "") != "" && m.Position != Vector3.Zero)
                    .Select(m => (kv.Key, m)) ?? Enumerable.Empty<(ScpcbD.Sim.Map.RoomInstance, Marker3D)>()).ToList();
                GD.Print($"screens: {all.Count}: " + string.Join(", ", all.Select(x => $"{x.Item1.Template.Name}:{x.m.GetMeta(Sn.Of("path"))}")));
                var (room, mk) = all[nth % all.Count];
                var at = mk.GlobalPosition;
                var c = _facility.RoomNodes[room].GlobalPosition;
                var dir = new Vector3(c.X - at.X, 0, c.Z - at.Z).Normalized();
                // the first of eight directions with a clear line from the screen
                for (int k = 0; k < 8; k++)
                {
                    var tryDir = new Vector3(Mathf.Cos(k * Mathf.Pi / 4), 0, Mathf.Sin(k * Mathf.Pi / 4));
                    var tp = at + tryDir * 0.7f * Units.BlitzToMeters;
                    if (GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(at, tp, 1))) { dir = tryDir; break; }
                }
                var stand = at + dir * 0.7f * Units.BlitzToMeters;
                var down = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(stand, stand + Vector3.Down * 3 * Units.BlitzToMeters, 1));
                if (down.Count > 0) stand.Y = ((Vector3)down["position"]).Y;
                _player.Teleport(stand, Mathf.Atan2(dir.X, dir.Z));
                _facility.PlayerRoom = room;
            }
            if (_frames == 75)
            {
                var cam = _player.Camera.GlobalPosition;
                var target = _facility.RoomNodes.SelectMany(kv => kv.Value.GetNodeOrNull("Entities")?.GetChildren().OfType<Marker3D>().Where(m => (string)m.GetMeta(Sn.Of("kind"), "") == "screen" && (string)m.GetMeta(Sn.Of("path"), "") != "" && m.Position != Vector3.Zero) ?? Enumerable.Empty<Marker3D>()).OrderBy(m => m.GlobalPosition.DistanceTo(cam)).First().GlobalPosition;
                var to = target - cam;
                _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
                _player.PitchDeg = -Mathf.RadToDeg(Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length()));
            }
            if (_frames == 90) { GD.Print($"screen aimed {_screens.Aimed}"); _screens.Activate(); GD.Print($"screen open {_screens.Open}"); }
        }
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--savetest=")) is { } stn)
        {
            // pick up the nearest items, open a door, walk a bit, then save and print what was saved
            if (_frames == 100)
            {
                foreach (var it in _facility.Items.Where(i => !i.Data.Picked && i.Visible).OrderBy(i => i.GlobalPosition.DistanceTo(_player.GlobalPosition)).Take(2).ToList()) _inventory.PickItem(it);
                var dn = _facility.Doors.OrderBy(d => d.GlobalPosition.DistanceTo(_player.GlobalPosition)).First(d => !d.Open && !d.Locked);
                dn.Use(null, false);
                _player.Injuries = 1.5f; _player.Bloodloss = 20; Drinks.BlurTimer = 300; WorldState.MtfTimer = 123;
                var pb = _player.GlobalPosition / Units.BlitzToMeters;
                ScpcbD.World.Decals.Spawn(this, 0, new Vector3(pb.X + 1, 0.01f, -pb.Z), 90, 30, 0, 1.5f);
                ScpcbD.World.Decals.SpawnOnFloor(_player, 3, _player.GlobalPosition + new Vector3(0.5f, 0, 0.5f), 0.4f);
            }
            int saveAt = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--savetest-at=")) is { } sta ? int.Parse(sta[14..]) : 300;
            if (_frames == saveAt)
            {
                GameSettings.LaunchName = stn[11..];
                SaveGame();
                GD.Print($"saved: {SaveTestSummary()}");
                GD.Print($"census saved: {NpcCensus()}");
            }
        }
        StorePickTest();
        PdNpcTest();
        HudTest();
        if (_frames == 50 && ScpcbD.World.Unfight.Baking) { ScpcbD.World.Unfight.Bake(); GetTree().Quit(); }
        if (_frames == 100 && ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--zfightall"))) ScpcbD.World.ZFightAll.Run(_facility, this);
        if (ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--loadsave=")) && _frames == 100) GD.Print($"loaded: {SaveTestSummary()} {ScpcbD.Annex.AnnexScp079.Describe()}");
        if (ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--loadsave=")) && _frames == 100) GD.Print("batteries: " + string.Join(", ", _inventory.Slots.Where(x => x != null && (x.Data.TempName == "nav" || Radio.IsRadio(x.Data.TempName))).Select(x => $"{x!.Data.Name} {x.Data.State:0.0} ch {x.Data.State2:0}")));
        if (ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--loadsave=")) && _frames is 100 or 700) GD.Print($"census t={_frames}: {NpcCensus()}");
        // --dupcheck: SCPs that exist twice (user 2026-12-16: 069 and 070 each had a second self in the cell)
        if (ScpcbD.Core.CmdArgs.All.Contains("--dupcheck") && _frames is 100 or 400)
        {
            var all = GetTree().Root.FindChildren("*", "", true, false);
            var h = all.OfType<ScpcbD.World.Npcs.NpcHuman>().Where(x => !x.IsQueuedForDeletion() && (x.DisplayName.Contains("Agent") || x.Name.ToString().StartsWith("SCP"))).Select(x => $"{x.DisplayName}/{x.Name}@{x.GetParent()?.Name} annexOwned {ScpcbD.Annex.Annex.Current?.Humans.Contains(x)} dead {x.IsDead}");
            GD.Print($"dupcheck t={_frames}: humans [{string.Join("; ", h)}] scp070 nodes {all.Count(x => x.Name == "SCP070")} annex roots {all.Count(x => x.Name == "Annex")}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--096elevator")) _events.Test096Elevator(_frames);
        if (ScpcbD.Core.CmdArgs.All.Contains("--decaltest"))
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
        if (ScpcbD.Core.CmdArgs.All.Contains("--logbodies") && _frames % 100 == 0)
            foreach (var h in GetParent().FindChildren("*", "", true, false).OfType<ScpcbD.World.Npcs.NpcHuman>())
                GD.Print($"body t={_frames} {h.Name} {h.Type} frame {h.Frame:0} state {h.State} at {h.B.ToString("0.00")} floor {h.IsOnFloor()} grav {h.Gravity}");
        // --quitmenu-at=N: QUIT TO MENU at frame N (the pause menu's path), timed (freeze report 2026-12-10)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--quitmenu-at=")) is { } qm && _frames == int.Parse(qm[14..]))
        {
            QuitClock.Restart();
            GD.Print("quitmenu: reloading");
            OnQuit(); PauseMenu.QuitToMenu(GetTree());
        }
        if (_frames == 60 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--pauseoptions=")) is { } po) { _pause?.ShowOptions(int.Parse(po[15..])); if (ScpcbD.Core.CmdArgs.All.Contains("--padbinds")) MainMenu.PadBindsOpen = true; }
        // --leadershot: a Class-D, a scientist and an MTF in a row ahead of the player wearing leader
        // marks with level 2 / 4 / omni badges (look-test of LeaderMarks)
        if (ScpcbD.Core.CmdArgs.All.Contains("--leadershot") && Scp173 != null)
        {
            if (_frames == 20)
            {
                Scp173.Idle = 3; Scp173.Visible = false;
                if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--leaderfov=")) is { } lf) _player.FovOverride = float.Parse(lf[12..], System.Globalization.CultureInfo.InvariantCulture);   // zoom in on the badges
                var fwd = -_player.GlobalBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
                var right = fwd.Cross(Vector3.Up);
                var basePos = _player.GlobalPosition + fwd * (ScpcbD.Core.CmdArgs.All.Contains("--leaderclose") ? 2.1f : 3.2f);
                if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--guardtune=")) is { } gt) { var tv = gt[12..].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); ScpcbD.World.Npcs.LeaderMarks.GuardUp = tv[0]; ScpcbD.World.Npcs.LeaderMarks.GuardR = tv[1]; ScpcbD.World.Npcs.LeaderMarks.GuardBulk = tv[2]; }
                if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--leadertune=")) is { } lt) { var tv = lt[13..].Split(','); ScpcbD.World.Npcs.LeaderMarks.HelmetUp = float.Parse(tv[0], System.Globalization.CultureInfo.InvariantCulture); ScpcbD.World.Npcs.LeaderMarks.HelmetR = float.Parse(tv[1], System.Globalization.CultureInfo.InvariantCulture); }
                float faceYaw = Mathf.RadToDeg(Mathf.Atan2(fwd.X, fwd.Z)); // facing back at the player
                _lead.Clear();
                var kinds = new[] { ScpcbD.World.Npcs.NpcHuman.Kind.ClassD, ScpcbD.Core.CmdArgs.All.Contains("--leaderguard") ? ScpcbD.World.Npcs.NpcHuman.Kind.Guard : ScpcbD.World.Npcs.NpcHuman.Kind.Clerk };
                for (int i = 0; i < 2; i++)
                {
                    var h = new ScpcbD.World.Npcs.NpcHuman { Type = kinds[i], Player = _player, Facility = _facility };
                    AddChild(h);
                    var at = basePos + right * (i - 1) * (ScpcbD.Core.CmdArgs.All.Contains("--leaderclose") ? 1.05f : 1.5f);
                    h.GlobalPosition = new Vector3(at.X, _player.GlobalPosition.Y, at.Z);
                    h.Yaw = faceYaw + (ScpcbD.Core.CmdArgs.All.Contains("--leaderback") ? 180 : ScpcbD.Core.CmdArgs.All.Contains("--leaderside") ? 70 : 0); h.State = 8; h.SetFrame(220);
                    _lead.Add(h);
                }
                var m = new ScpcbD.World.Npcs.NpcMtf { Name = "MTF", Player = _player, Facility = _facility, Scp173 = Scp173 };
                AddChild(m);
                var mat = basePos + right * (ScpcbD.Core.CmdArgs.All.Contains("--leaderclose") ? 1.05f : 1.5f);
                m.GlobalPosition = new Vector3(mat.X, _player.GlobalPosition.Y, mat.Z);
                m.Yaw = faceYaw - 90; m.Idle = 1e6f;   // stand still for the look-test
                if (ScpcbD.Core.CmdArgs.All.Contains("--leadermtf")) { m.Yaw = faceYaw + 90; m.GlobalPosition = new Vector3(basePos.X, _player.GlobalPosition.Y, basePos.Z) - fwd * 0.8f; foreach (var n in _lead) n.Visible = false; }
                _lead.Add(m);
                if (ScpcbD.Core.CmdArgs.All.Contains("--leadermtf"))
                    for (int k = 0; k < 2; k++)   // two men behind him: a squad of three marks its leader
                    {
                        var f = new ScpcbD.World.Npcs.NpcMtf { Name = $"MTFf{k}", Player = _player, Facility = _facility, Scp173 = Scp173, Leader = m, Idle = 1e6f };
                        AddChild(f);
                        f.GlobalPosition = m.GlobalPosition - fwd * 1.2f + right * (k == 0 ? -0.9f : 0.9f);
                        f.Yaw = m.Yaw;
                    }
            }
            if (_frames == 40)
            {
                int[] cards = { 2, 4, 6 };
                if (ScpcbD.Core.CmdArgs.All.Contains("--leadermsci")) ScpcbD.World.Npcs.LeaderMarks.TestStyle = ScpcbD.World.Npcs.LeaderMarks.Style.Glasses;
                for (int i = 0; i < _lead.Count; i++)
                    if (_lead[i] is ScpcbD.World.Npcs.NpcHuman h) h.ShowLeader(true, cards[i]);
                    else if (_lead[i] is ScpcbD.World.Npcs.NpcMtf mm) mm.ShowLeader(true, cards[i]);
            }
        }
        // --reloadtest=N: at 6 s print the engine's object/resource counts and reload the scene (as Load Game does),
        // N times - a leak across loads (user 2026-12-14: black flicker after loading saves) shows as climbing counts
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--reloadtest=")) is { } rlt && _frames == 420)
        {
            GD.Print($"reloadtest {_reloads}: objects {Performance.GetMonitor(Performance.Monitor.ObjectCount)} resources {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)} nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} orphans {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)} vmem {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB");
            if (CmdArgs.All.Contains("--orphans")) Node.PrintOrphanNodes();
            MeshCensus.Tree(GetTree().Root); MeshCensus.Counts("before gc"); if (MeshCensus.On) { System.GC.Collect(); System.GC.WaitForPendingFinalizers(); } MeshCensus.Counts("after gc");
            if (_reloads++ < int.Parse(rlt[13..])) GetTree().ReloadCurrentScene(); else if (MeshCensus.On) GetTree().Quit();
        }
        // --levertest (with --loadchain=1): every lever flipped before the save; after the load, are they still flipped?
        if (ScpcbD.Core.CmdArgs.All.Contains("--levertest") && (_frames == 800 || _frames == 120))
        {
            if (_frames == 800 && _reloads == 0) foreach (var l in _facility.Levers) { l.Pitch = l.Pitch > 0 ? -80 : 80; l.Refresh(); }
            var r49 = _facility.Levers.Where(l => _facility.LeverByObj.Any(kv => kv.Value == l && kv.Key.Item1.Template.Name == "room049")).Select(l => l.Pitch.ToString("0"));
            GD.Print($"levertest reload {_reloads} frame {_frames}: room049 [{string.Join(" ", r49)}] on {_facility.Levers.Count(l => l.On)}/{_facility.Levers.Count}");
        }
        // --loadchain=N: at 12 s save, print a full census (all NPC types incl. humans, names seen twice, nodes, managed
        // memory, physics/process ms), then load that save as LOAD GAME does - N times in one window (user 2026-12-17:
        // loading saves seemed to bring NPCs/SCPs back twice; their playtest slowed 48 -> 20 fps over repeated loads)
        if (_frames % 700 == 0 && LookCheck)   // --lookcheck: what everyone wears, on each machine
            foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.Where(h => IsInstanceValid(h) && h.IsInsideTree())) GD.Print($"[look] {_frames} {h.DisplayName} {h.Role} {h.Look}");
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--loadchain=")) is { } lch)
        {
            int lcAt = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--lcat=")) is { } lca ? int.Parse(lca[7..]) : 840;   // --lcat=N: save on that tick instead
            if (_frames > 490) { _lcPhys += Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess); _lcProc += Performance.GetMonitor(Performance.Monitor.TimeProcess); _lcN++; }
            // --lcset=103._power=0.4;113.Switched=true : fields of annex modules set just before the first save, for the --statedump diff
            if (_frames == lcAt - 2 && _reloads == 0 && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--lcset=")) is { } lset)
                foreach (var kv in lset[8..].Split(';'))
                {
                    var q = kv.Split('.', 2); var e = q[1].Split('=', 2);
                    var m = ScpcbD.Annex.Annex.Current?.Modules.FirstOrDefault(x => x.Number == q[0]);
                    var fi = m?.GetType().GetField(e[0], System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (fi == null) { GD.Print($"lcset: no {kv}"); continue; }
                    fi.SetValue(m, fi.FieldType.IsEnum ? System.Enum.Parse(fi.FieldType, e[1]) : System.Convert.ChangeType(e[1], fi.FieldType, System.Globalization.CultureInfo.InvariantCulture));
                }
            if (_frames == lcAt - 280) ScpcbD.World.Facility.Ahead();   // (as the pause menu does)
            if (_frames == lcAt)
            {
                var all = GetTree().Root.FindChildren("*", "", true, false);
                var npcs = all.OfType<Node3D>().Where(n => n.GetType().Namespace == "ScpcbD.World.Npcs" && !n.IsQueuedForDeletion()).ToList();
                var twice = npcs.GroupBy(n => (n.GetType().Name, n is ScpcbD.World.Npcs.NpcHuman h ? h.DisplayName : n.Name.ToString())).Where(g => g.Count() > 1 && !g.Key.Item2.StartsWith("@")).Select(g => $"{g.Key.Item1}:{g.Key.Item2}x{g.Count()}");
                GD.Print($"loadchain {_reloads}: npcs {npcs.Count} [{string.Join(" ", npcs.GroupBy(n => n.GetType().Name).OrderBy(g => g.Key).Select(g => $"{g.Key}x{g.Count()}"))}] twice [{string.Join(" ", twice)}] " +
                    $"rootkids {GetTree().Root.GetChildCount()} nodes {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)} orphans {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)} objects {Performance.GetMonitor(Performance.Monitor.ObjectCount)} " +
                    $"managed {System.GC.GetTotalMemory(true) / 1048576} MB static {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576:0} MB vmem {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB phys {_lcPhys / System.Math.Max(1, _lcN) * 1000:0.00} ms proc {_lcProc / System.Math.Max(1, _lcN) * 1000:0.00} ms");
                _lcPhys = _lcProc = 0; _lcN = 0;
                // node census by class + name (digits stripped) for diffing between loads
                var census = all.GroupBy(n => $"{n.GetClass()} {System.Text.RegularExpressions.Regex.Replace(n.Name.ToString(), "[0-9]+", "#")} <{System.Text.RegularExpressions.Regex.Replace(n.GetParent()?.Name.ToString() ?? "", "[0-9]+", "#")}").OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
                System.IO.File.WriteAllLines(ProjectSettings.GlobalizePath($"user://loadchain{_reloads}.txt"), census);
                GD.Print($"loadchain stale statics: {StaleStatics()}");
                if (CmdArgs.All.Contains("--orphans")) { GD.Print($"loadchain orphans begin {_reloads}"); Node.PrintOrphanNodes(); GD.Print("loadchain orphans end"); }
                GD.Print($"loadchain items {_facility.Items.Count} decals {ScpcbD.World.CbDecal.Live.Count(d => !d.IsQueuedForDeletion())}");
                GameSettings.LaunchName = "loadchain";
                SaveGame();
                SaveData.Flush();
                if (StateDump.On) StateDump.Write($"save{_reloads}", this, _facility);
                if (_reloads++ < int.Parse(lch[12..]))
                {
                    GameSettings.LaunchLoad = SaveData.PathFor("loadchain");
                    GameSettings.Launch = true;
                    LastSeed = null;
                    GetTree().ReloadCurrentScene();
                }
                else if (CmdArgs.All.Contains("--loadchain-hold")) GD.Print($"loadchain hold pid {System.Environment.ProcessId}");   // for dotnet-gcdump
                else GetTree().Quit();
            }
        }
        // --gasload (with --gastest): die in the lockroom gas, then 3 s later reload the scene as Load Game does
        // (user 2026-12-14: black flicker after being killed in the black smoke and loading)
        if (ScpcbD.Core.CmdArgs.All.Contains("--gasload") && _gasLoads == 0 && _player.KillTimer < 0 && ++_deadFrames == 210)
        {
            _gasLoads++;
            GD.Print($"gasload: reloading after death (blur {ScpcbD.Game.BlurFx.BlurVolume:0.00}, BlurTimer {ScpcbD.Player.Drinks.BlurTimer:0})");
            GetTree().ReloadCurrentScene();
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--gasload") && _gasLoads == 1 && _frames % 140 == 0)
            GD.Print($"gasload: after reload t={_frames / 70} blur {ScpcbD.Game.BlurFx.BlurVolume:0.00} BlurTimer {ScpcbD.Player.Drinks.BlurTimer:0} light {_player.LightBlink:0.00} irritation {_player.EyeIrritation:0} resources {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount)}");
        // --test066: SCP-066 is set down 6 m in front of the player at 2.5 s and rolls up ("Eric?"); its mood and the
        // dialog are logged each second; at 12 s the player right-clicks it (the strands)
        if (ScpcbD.Core.CmdArgs.All.Contains("--test066") && GetTree().GetFirstNodeInGroup("npc066") is ScpcbD.World.Npcs.Npc066 e066)
        {
            if (_frames == 150)
            {
                var f = -_player.Camera.GlobalBasis.Z; f.Y = 0;
                var at = _player.GlobalPosition + f.Normalized() * 2.5f;
                e066.PlaceAt(new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters);
            }
            if (_frames > 150 && _frames % 70 == 0)
                GD.Print($"test066: t={_frames / 70} dist={e066.GlobalPosition.DistanceTo(_player.GlobalPosition):0.0} state={e066.State} mood={ScpcbD.World.Npcs.Npc066.Mood} dialog={ScpcbD.Annex.Annex.Current?.Ui.DialogOpen}");
            if (_frames == 840) { ScpcbD.Annex.Annex.Current?.Ui.CloseDialog(); e066.State = 1; var d = e066.GlobalPosition - _player.GlobalPosition; _player.Teleport(e066.GlobalPosition - d.Normalized() with { Y = 0 } * 1.4f + Vector3.Up * 0.05f, Mathf.Atan2(-d.X, -d.Z)); _player.PitchDeg = 35; }
            if (_frames == 860) { e066.State = 1; GD.Print($"test066: pluck={ScpcbD.World.Npcs.Npc066.TryPluck(_player)} dialog={ScpcbD.Annex.Annex.Current?.Ui.DialogOpen}"); }
        }
        // --partytalk (with --groupscene=D3 --groupwatch): at 2.5 s the player faces the nearest Class-D and right-clicks
        if (ScpcbD.Core.CmdArgs.All.Contains("--partytalk") && _frames == 150
            && ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Role == ScpcbD.World.Npcs.HumanRole.ClassD).OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault() is { } tk)
        {
            var dir = tk.GlobalPosition - _player.GlobalPosition;
            _player.Teleport(tk.GlobalPosition - dir.Normalized() with { Y = 0 } * 1.6f + Vector3.Up * 0.05f, Mathf.Atan2(-dir.X, -dir.Z));
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--partytalk") && _frames == 170)
            GD.Print($"partytalk: talked={ScpcbD.World.Npcs.NpcHuman.TryTalk(_player)} chance={ScpcbD.World.Npcs.NpcHuman.RecruitChance:0.00}");
        // --partytest (with --groupscene=D3 --groupwatch): at 3.3 s the Class-D nearby join the player's group;
        // at 6 s the player steps 8 m along the corridor, at 12 s a room along it; logs the recruits' distance
        if (ScpcbD.Core.CmdArgs.All.Contains("--partytest") && _frames >= 200)
        {
            if (_frames == 200)
                foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Role == ScpcbD.World.Npcs.HumanRole.ClassD && h.GlobalPosition.DistanceTo(_player.GlobalPosition) < 20).ToList()) h.JoinParty();
            if (_frames == 1400) _player.YawDeg += 180;   // look back at them
            if (_frames == 360) _player.Teleport(_player.GlobalPosition + _gsAxis * 8f, Mathf.Atan2(_gsAxis.X, _gsAxis.Z));
            if (_frames == 720) _player.Teleport(_gsC + _gsAxis * 16f + Vector3.Up * 0.05f, Mathf.Atan2(_gsAxis.X, _gsAxis.Z));
            // --partyfar: at 30 s the player is put 2 rooms on (out of the recruits' sight): they should catch up unseen
            if (_frames == 1800 && ScpcbD.Core.CmdArgs.All.Contains("--partyfar")
                && _facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All.Where(w => w.Door == null && w.Approach == null && !w.Annex && Mathf.Abs(w.G3.Y - _gsC.Y) < 1 && w.G3.DistanceTo(_gsC) is > 35 and < 50).OrderBy(w => w.G3.DistanceTo(_gsC)).FirstOrDefault() is { } fw)
            { _player.Teleport(fw.G3 + Vector3.Up * 0.3f, Mathf.Atan2(_gsAxis.X, _gsAxis.Z)); GD.Print($"partyfar: player put {fw.G3.DistanceTo(_gsC):0} m off in {fw.Room?.Template.Name}"); }
            if (_frames % 60 == 0 && _frames <= 60 * 60)
                GD.Print($"party t={_frames / 60f:0}s: " + string.Join(" ", ScpcbD.World.Npcs.NpcHuman.Party.Select(h => $"{h.Name}:{h.GlobalPosition.DistanceTo(_player.GlobalPosition):0.0}m")));
        }
        ContainTest();
        // --groupscene=A:B (e.g. D3:D3, S3:D3, G2:D3, G2:D3a, G2:S3, S2:S2, D3): two parties of NPCs set
        // in a corridor 9 m apart (G guard, S scientist, D Class-D; a trailing 'a' arms them with a P90),
        // the player a room away; logs the groups every second (test of NpcHuman.Group.cs)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--groupscene=")) is { } gsArg && _frames >= 40)
        {
            // the first party comes in 2 s after the second (time for the second to form up)
            if (_frames == 40 || _frames == 160)
            {
                if (Scp173 != null) { Scp173.Idle = 3; Scp173.Visible = false; }
                if (_events.Find("alarm") is { } alarmEv) { alarmEv.State = Mathf.Max(alarmEv.State, 2000); alarmEv.State2 = 1; }
                var st = _facility.FindRoom("start");
                var cr = _facility.Layout.Rooms.Where(r => r.Template.Name.StartsWith("room2") && r.Template.Name.Length <= 7).OrderBy(r => Mathf.Abs(Mathf.Abs(r.X - st!.X) + Mathf.Abs(r.Z - st.Z) - 24)).First();
                // --gsnear=ROOM: the corridor next to the nearest such room, facing it (the party has it ahead)
                Vector3? nearAxis = null;
                if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--gsnear=")) is { } gn)
                    foreach (var gnr in _facility.Layout.Rooms.Where(r => r.Y == 0 && r.Template.Name.StartsWith(gn[9..])).OrderBy(r => Mathf.Abs(r.X - st!.X) + Mathf.Abs(r.Z - st.Z)))
                    {
                        var tc = Units.FromBlitz(gnr.X, 0.3f, gnr.Z);
                        foreach (var d in new[] { Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward })
                            if (_facility.RoomAt(tc - d * 16f) is { } gnn && gnn != gnr && gnn.Y == 0 && gnn.Template.Name.StartsWith("room2") && !gnn.Template.Name.StartsWith(gn[9..]))
                            { cr = gnn; nearAxis = d; break; }
                        if (nearAxis != null) { GD.Print($"groupscene: next to {gnr.Template.Name} ({gnr.GridX},{gnr.GridY})"); break; }
                    }
                var c = Units.FromBlitz(cr.X, 0.3f, cr.Z);
                // the corridor's long way: the direction with the most room
                Vector3 axis = Vector3.Right; float best = nearAxis == null ? 0 : 1e9f;
                if (nearAxis is { } na) axis = na;
                foreach (var d in new[] { Vector3.Right, Vector3.Back })
                {
                    float free = 0;
                    foreach (var sgn in new[] { 1f, -1f })
                    {
                        var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(c + Vector3.Up, c + Vector3.Up + d * sgn * 20f, 1));
                        free += hit.Count > 0 ? ((Vector3)hit["position"]).DistanceTo(c + Vector3.Up) : 20f;
                    }
                    if (free > best) { best = free; axis = d; }
                }
                var side = axis.Cross(Vector3.Up);
                _gsC = c; _gsAxis = axis;
                var parts = gsArg[13..].Split(':');
                int n = 0;
                for (int pi = 0; pi < parts.Length; pi++)
                {
                    if (parts.Length > 1 ? (pi == 0) != (_frames == 160) : _frames == 160) continue;
                    var pt = parts[pi]; bool armed = pt.EndsWith("a"); if (armed) pt = pt[..^1];
                    var role = pt[0] switch { 'G' => ScpcbD.World.Npcs.HumanRole.Guard, 'S' => ScpcbD.World.Npcs.HumanRole.Scientist, _ => ScpcbD.World.Npcs.HumanRole.ClassD };
                    int cnt = int.Parse(pt[1..]);
                    float along = parts.Length == 1 ? 0 : (pi == 0 ? -4.5f : 4.5f);
                    for (int k = 0; k < cnt; k++)
                    {
                        var at = c + axis * (along + (k / 2) * 0.9f * (pi == 0 ? -1 : 1)) + side * ((k % 2) - 0.5f) * 0.9f;
                        var h = ScpcbD.World.Npcs.Population.SpawnTest(role, at, $"{pt[0]}{pi}{k}", cr.Zone == 0);
                        if (h == null) { GD.Print($"groupscene: no spawn at {at}"); continue; }
                        if (armed) ScpcbD.World.Npcs.Population.Give(h, ScpcbD.World.Guns.P90Name, ScpcbD.World.Guns.P90, ScpcbD.World.Guns.P90Mag, ScpcbD.World.Guns.P90Mag * 2);
                        n++;
                    }
                }
                // the player: in the next room along the corridor's long way, out of the way
                if (_frames == 160) goto doneScene;
                var away = c + axis * (nearAxis != null ? 36f : 16f);
                var room2 = _facility.RoomAt(away) is { } ar ? Units.FromBlitz(ar.X, 0.05f, ar.Z) : c + side * 3;
                _player.Teleport(ScpcbD.Core.CmdArgs.All.Contains("--groupwatch") ? c - axis * 9f + Vector3.Up * 0.05f : room2, Mathf.Atan2(axis.X, axis.Z));
                GD.Print($"groupscene: {n} NPCs in {cr.Template.Name} ({cr.GridX},{cr.GridY}) zone {cr.Zone} axis {axis}");
                doneScene:;
            }
            if (_frames % 60 == 0 && _frames <= 60 * 120)
                GD.Print($"groups t={_frames / 60f:0}s: {ScpcbD.World.Npcs.NpcHuman.GroupStatus()}");
            // --gsgoto=ROOM: at 4.3 s the biggest group's leader is routed into the nearest such room and on through it
            // (a group going through a room's doors, e.g. room2gw_b's chamber: user 2026-12-11)
            if (_frames == 260 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--gsgoto=")) is { } gg && ScpcbD.World.Npcs.NpcHuman.BiggestLeader is { } gld)
            {
                var gtr = _facility.Layout.Rooms.Where(r => r.Template.Name.StartsWith(gg[9..])).OrderBy(r => Units.FromBlitz(r.X, 0, r.Z).DistanceTo(gld.GlobalPosition)).FirstOrDefault();
                if (gtr != null)
                {
                    var tc = Units.FromBlitz(gtr.X, 0.3f, gtr.Z);
                    var through = tc + (tc - gld.GlobalPosition) with { Y = 0 };
                    var pts = new System.Collections.Generic.List<Vector3>();
                    foreach (var goal in new[] { tc, through })
                        if (ScpcbD.World.Npcs.Population.Route(gld, pts.Count > 0 ? pts[^1] : gld.GlobalPosition, goal) is { } grr) pts.AddRange(grr);
                    if (pts.Count > 0) gld.GoVia(pts.ToArray());
                    GD.Print($"gsgoto: {gld.Name} routed through {gtr.Template.Name}: {pts.Count} points");
                }
            }
            if (_frames > 260 && _frames <= 7200 && _frames % 120 == 0 && ScpcbD.Core.CmdArgs.All.Any(x => x.StartsWith("--gsgoto=")) && ScpcbD.World.Npcs.NpcHuman.BiggestLeader is { } gl2)
                GD.Print($"gsgoto t={_frames / 60}s: leader in {_facility.RoomAt(gl2.GlobalPosition)?.Template.Name} at {gl2.GlobalPosition.ToString("0.0")} speed {gl2.CurrSpeed:0.000} route {gl2.RouteLeft} next {gl2.NextRoutePoint?.ToString("0.0")} door {(_facility.Doors.OrderBy(dd => dd.GlobalPosition.DistanceTo(gl2.GlobalPosition)).First() is { } nd ? $"{nd.GlobalPosition.ToString("0.0")} open {nd.Open} st {nd.OpenState:0} locked {nd.Locked} key {nd.Data.KeyCard} kind {nd.Data.Kind}" : "-")}; members in " + string.Join(",", ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Group != null && h != gl2).Select(h => _facility.RoomAt(h.GlobalPosition)?.Template.Name ?? "-")));
            ScpScene();
            // --grouphit: at 6.5 s the player punches the biggest group's leader
            if (ScpcbD.Core.CmdArgs.All.Contains("--grouphit") && _frames == 390 && ScpcbD.World.Npcs.NpcHuman.BiggestLeader is { } hl)
            { GD.Print($"grouphit: player punches {hl.Name}"); hl.TakeHit(null, false, _player.GlobalPosition); }
            if (ScpcbD.Core.CmdArgs.All.Contains("--grouphit") && _frames > 390 && _frames < 1200) { if (_frames % 30 == 0) GD.Print($"grouphit t={_frames / 60f:0.0}s: {ScpcbD.World.Npcs.NpcHuman.GroupStatus()} | injuries {_player.Injuries:0.00} killtimer {_player.KillTimer:0}"); }
            // --groupwatch: the camera 4 m ahead of the biggest group's leader, looking back at it
            if (ScpcbD.Core.CmdArgs.All.Contains("--groupwatch") && _frames >= 200 && _frames % 20 == 0 && !(ScpcbD.Core.CmdArgs.All.Contains("--grouphit") && _frames > 380) && ScpcbD.World.Npcs.NpcHuman.BiggestLeader is { } gl)
            {
                float y = Mathf.DegToRad(gl.Yaw); var f = new Vector3(-Mathf.Sin(y), 0, -Mathf.Cos(y));
                var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(gl.GlobalPosition + Vector3.Up, gl.GlobalPosition + Vector3.Up + f * 4.5f, 1));
                float dd = hit.Count > 0 ? Mathf.Max(1.5f, ((Vector3)hit["position"]).DistanceTo(gl.GlobalPosition + Vector3.Up) - 0.5f) : 4f;
                var at = gl.GlobalPosition + f * dd; at.Y = gl.GlobalPosition.Y - 0.3f;
                _player.Teleport(at, Mathf.Atan2(f.X, f.Z));
            }
        }
        // --lightwalk: hop through 40 rooms near the start (one every 30 frames) and report the worst
        // frame time while the light streamer follows (load-time work 2026-12-10)
        if (ScpcbD.Core.CmdArgs.All.Contains("--lightwalk") && _frames >= 60)
        {
            if (_frames == 60)
            {
                var st = _facility.FindRoom("start")!;
                _walk = _facility.Layout.Rooms.Where(r => r.Y == 0 && r.Template.Name.StartsWith("room2")).OrderBy(r => Mathf.Abs(r.X - st.X) + Mathf.Abs(r.Z - st.Z)).Take(40).ToList();
            }
            float ms = (float)(GetProcessDeltaTime() * 1000);
            if (_frames > 62) { _walkWorst = Mathf.Max(_walkWorst, ms); _walkSum += ms; _walkN++; }
            if (_frames % 30 == 0 && _walk != null && _walkI < _walk.Count) { var r = _walk[_walkI++]; _player.Teleport(Units.FromBlitz(r.X, 0.05f, r.Z), 0); }
            if (_walk != null && _walkI >= _walk.Count && _frames % 30 == 29) { GD.Print($"lightwalk: {_walk.Count} rooms, worst frame {_walkWorst:0.0} ms, average {_walkSum / _walkN:0.0} ms, lights on {_facility.Lights?.OnCount} of {_facility.Lights?.Total}"); GetTree().Quit(); }
        }
        // --173wait: the opening scene marked done, the player put in a plain corridor away from the
        // start and left there (blinking on its own); 173 untouched. Logs once a second (playtest repro).
        if (Scp173 != null && ScpcbD.Core.CmdArgs.All.Contains("--173wait") && _frames >= 40)
        {
            if (_frames == 40)
            {
                if (_events.Find("alarm") is { } alarmEv) { alarmEv.State = Mathf.Max(alarmEv.State, 2000); alarmEv.State2 = 1; }
                var st = _facility.FindRoom("start");
                var cr = _facility.Layout.Rooms.Where(r => r.Template.Name.StartsWith("room2") && r.Template.Name.Length <= 7).OrderBy(r => Mathf.Abs(Mathf.Abs(r.X - st!.X) + Mathf.Abs(r.Z - st.Z) - 24)).First(); Scp173.ModelVisible = true;
                _player.Teleport(Units.FromBlitz(cr.X, 0.05f, cr.Z), 0);
                GD.Print($"173wait: player in {cr.Template.Name} ({cr.GridX},{cr.GridY})");
            }
            // --173wait=meet: after 10 s of roaming, stand 4 units from wherever 173 is, facing it
            if (_frames == 600 && ScpcbD.Core.CmdArgs.All.Contains("--173meet"))
            {
                var c = Scp173.GlobalPosition;
                float best = 0; Vector3 bd = Vector3.Forward;
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.Pi / 8; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(c, c + d * 6f * Units.BlitzToMeters, 1 | DoorNode.DoorLayer));
                    float free = hit.Count > 0 ? ((Vector3)hit["position"]).DistanceTo(c) : 6f * Units.BlitzToMeters;
                    if (free > best) { best = free; bd = d; }
                }
                float md = Mathf.Min(4f * Units.BlitzToMeters, best - 0.6f);
                var at = c + bd * md; at.Y = c.Y - 0.32f * Units.BlitzToMeters;
                _player.Teleport(at, Mathf.Atan2(bd.X, bd.Z));
                GD.Print($"173meet: player {md / Units.BlitzToMeters:0.0} units from 173 in {_facility.RoomAt(c)?.Template.Name}, facing it");
            }
            if (_frames % 30 == 0 && _frames <= 60 * 150 && (_frames >= 600 || _frames % 60 == 0))
                GD.Print($"173wait t={_frames / 60f:0.0}s: dist {Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} idle {Scp173.Idle} timer {Scp173.IdleTimer} model {Scp173.ModelVisible} inview {Scp173.ModelInView()} sight [{Scp173.SightBlocker()}] blink {_player.BlinkTimer:0} kill {_player.KillTimer:0} at {(Scp173.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)).ToString("0.0")} room {_facility.RoomAt(Scp173.GlobalPosition)?.Template.Name}");
        }
        // --173at=px,pz,sx,sz: player and 173 at these Godot x / -z (as the spike log prints them),
        // the player facing away; logs what 173 sees and touches (playtest repro)
        if (_frames >= 40 && Scp173 != null && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--173at=")) is { } sa)
        {
            var v = sa[8..].Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if (_frames == 40)
            {
                var pp = new Vector3(v[0], 0.3f, -v[1]); var sp = new Vector3(v[2], 0.3f, -v[3]);
                foreach (var q in new[] { pp, sp })
                {
                    var fh = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(q + Vector3.Up * 3, q + Vector3.Down * 6, 1));
                    GD.Print($"173at point {q.ToString("0.0")}: room {_facility.RoomAt(q)?.Template.Name} grid ({_facility.RoomAt(q)?.GridX},{_facility.RoomAt(q)?.GridY}) floor {(fh.Count > 0 ? ((Vector3)fh["position"]).Y.ToString("0.00") + " " + ((Node)(GodotObject)fh["collider"]).GetParent()?.Name : "none")}");
                    if (fh.Count > 0) { var f = (Vector3)fh["position"]; if (q == pp) pp = f; else sp = f + Vector3.Up * 0.32f * Units.BlitzToMeters; }
                }
                var away = pp - sp; away.Y = 0;
                _player.Teleport(pp, Mathf.Atan2(away.X, away.Z));
                Scp173.GlobalPosition = sp; Scp173.Idle = 0; Scp173.IdleTimer = 0;
                if (_events.Find("alarm") is { } alarmEv) { alarmEv.State = Mathf.Max(alarmEv.State, 2000); alarmEv.State2 = 1; }
                foreach (var dn in _facility.Doors.Where(d => d.GlobalPosition.DistanceTo(pp) < 6))
                    GD.Print($"173at door {dn.Name} at {dn.GlobalPosition.ToString("0.0")} open {dn.Open} locked {dn.Locked} key {dn.Data.KeyCard} code '{dn.Data.Code}' moving {dn.Moving}");
            }
            if (_frames % 30 == 0 && _frames <= 600)
                GD.Print($"173at t={_frames}: dist {Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.00} idle {Scp173.Idle} visible-model {Scp173.ModelVisible} inview {Scp173.ModelInView()} sight [{Scp173.SightBlocker()}] kill {_player.KillTimer:0} 173at ({Scp173.GlobalPosition.X:0.0},{-Scp173.GlobalPosition.Z:0.0}) hits [{string.Join(" / ", Enumerable.Range(0, Scp173.GetSlideCollisionCount()).Select(i => ((Node)Scp173.GetSlideCollision(i).GetCollider()).GetParent()?.Name + "/" + ((Node)Scp173.GetSlideCollision(i).GetCollider()).Name))}]");
        }
        // --173front=d: put 173 d Blitz units straight ahead of the player (after --goto-event's frame-5 move)
        if (_frames >= 40 && _frames <= 140 && Scp173 != null && ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--173front=")) is { } ff)
        {
            float fd = float.Parse(ff[11..], System.Globalization.CultureInfo.InvariantCulture) * Units.BlitzToMeters;
            if (_frames == 40 && _facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name == "room2") is { } cr)
            {
                // a plain corridor, facing whichever way along it is clear
                var c = Units.FromBlitz(cr.X, 0.3f, cr.Z);
                for (int i = 0; i < 4; i++)
                {
                    float yw = i * Mathf.Pi / 2;
                    var dir = new Vector3(-Mathf.Sin(yw), 0, -Mathf.Cos(yw));
                    var q = ScpcbD.Core.Ray.Q(c + Vector3.Up * 0.6f, c + Vector3.Up * 0.6f + dir * fd * 1.5f, 1);
                    if (GetWorld3D().DirectSpaceState.CastClear(q)) { _player.Teleport(c, yw); _173dir = dir; break; }
                }
            }
            Scp173.GlobalPosition = _player.GlobalPosition + _173dir * fd + Vector3.Up * 0.3f;
            Scp173.Idle = 0;
            if (_events.Find("alarm") is { } alarmEv) { alarmEv.State = Mathf.Max(alarmEv.State, 2000); alarmEv.State2 = 1; Scp173.ModelVisible = true; } // past the opening scene
            if (_frames % 20 == 0) GD.Print($"173front t={_frames}: set to {Scp173.GlobalPosition / Units.BlitzToMeters} player {_player.GlobalPosition / Units.BlitzToMeters} inst {Scp173.GetInstanceId()} count {GetTree().Root.FindChildren("*", "Npc173", true, false).Count}");
        }
        // --173edge=ANGLE: 173 set half a step away at that angle off the middle of the view, eyes open; how long until it
        // kills (user 2026-12-27: caught in the corner of the eye it waits three seconds; right behind, it doesn't)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--173edge=")) is { } edgeArg && Scp173 != null && _frames >= 60)
        {
            if (_frames == 60 && _events.Find("alarm") is { } alarmEv2) { alarmEv2.State = Mathf.Max(alarmEv2.State, 2000); alarmEv2.State2 = 1; }
            _player.BlinkTimer = 300;
            if (_frames is 70 or 95) { var er = _facility.Layout.Rooms.First(r => r.Template.Name is "room2" or "room2_2" or "room2_3" or "room2_4" or "room2_5" or "room2c" or "room2tesla"); GD.Print($"173edge room {er.Template.Name} {er.X} {er.Z}"); _player.Teleport(Units.FromBlitz(er.X, 0.3f, er.Z), Mathf.DegToRad(er.Angle + 175 - float.Parse(edgeArg[10..], System.Globalization.CultureInfo.InvariantCulture))); _player.PitchDeg = 0; }
            if (_frames == 100)
            {
                float a = Mathf.DegToRad(float.Parse(edgeArg[10..], System.Globalization.CultureInfo.InvariantCulture)) + _player.Rotation.Y;
                Scp173.Idle = 0; Scp173.IdleTimer = 0; Scp173.ModelVisible = true; Scp173.GlobalPosition = _player.GlobalPosition + new Vector3(-Mathf.Sin(a), 0.1f, -Mathf.Cos(a)) * 1.2f * Units.BlitzToMeters;
            }
            if (_frames >= 100 && (_frames < 106 || _frames % 30 == 0 || _player.KillTimer < 0)) GD.Print($"173edge {(_frames - 100) / 60f:0.00} s: dist {Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.00} {Scp173.Branch} held {Scp173.EdgeHeld} sees {Scp173.PlayerSees()} dead {_player.KillTimer < 0} at {Scp173.GlobalPosition:0.0} player {_player.GlobalPosition:0.0} hunt {_player.Huntable} block {Scp173.SightBlocker()}");
            if (_player.KillTimer < 0 || _frames > 500) GetTree().Quit();
        }
        // --173corner: in each corner corridor, the player stands in one arm looking at the bend and 173 is set on a grid
        // round it; counts where the old middle-only sight check and the whole-body one disagree (user 2026-12-18)
        if (ScpcbD.Core.CmdArgs.All.Contains("--173corner") && Scp173 != null && _frames == 60)
        {
            if (_events.Find("alarm") is { } alarmEv) { alarmEv.State = Mathf.Max(alarmEv.State, 2000); alarmEv.State2 = 1; }
            Scp173.ModelVisible = true; _player.BlinkTimer = 100;
            int inv = 0, oldS = 0, nowS = 0, fixedN = 0, lostN = 0, rooms = 0;
            float kk = Units.BlitzToMeters;
            foreach (var cr in _facility.Layout.Rooms.Where(r => r.Template.Name is "room2c" or "room2c2" && r.Y == 0).Take(12))
            {
                rooms++;
                var c = Units.FromBlitz(cr.X, 0.3f, cr.Z);
                for (int i = 0; i < 4; i++)
                {
                    float yw = i * Mathf.Pi / 2; var dir = new Vector3(-Mathf.Sin(yw), 0, -Mathf.Cos(yw));
                    var stand = c - dir * 2.6f * kk;
                    var fl = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(stand + Vector3.Up * 1.5f, stand + Vector3.Down * 3, 1));
                    if (fl.Count == 0) continue;
                    if (GetWorld3D().DirectSpaceState.CastHits(ScpcbD.Core.Ray.Q(c + Vector3.Up, stand + Vector3.Up, 1))) continue;   // not an arm
                    _player.Teleport((Vector3)fl["position"], yw);
                    _player.ForceUpdateTransform(); _player.Camera.ForceUpdateTransform();
                    for (float ox = -3.2f; ox <= 3.2f; ox += 0.2f)
                        for (float oz = -3.2f; oz <= 3.2f; oz += 0.2f)
                        {
                            Scp173.GlobalPosition = c + new Vector3(ox, 0, oz) * kk;
                            Scp173.ForceUpdateTransform();
                            var (iv, o, n) = Scp173.SightTest();
                            if (!iv) continue;
                            inv++; if (o) oldS++; if (n) nowS++; if (n && !o) fixedN++; if (o && !n) lostN++;
                        }
                }
            }
            GD.Print($"173corner: {rooms} corner rooms; 173 on screen at {inv} spots: seen by the old check {oldS}, by the new {nowS}; partly hidden spots now caught {fixedN}, spots the new check misses that the old saw {lostN}");
            GetTree().Quit();
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--173blink") && Scp173 != null && _frames > 60)
        {
            if (_frames % 150 == 0) _player.BlinkTimer = 0; // press blink
            var d = Scp173.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters;
            if (_frames % 5 == 0 && _player.BlinkTimer < 0 && _player.BlinkTimer > -25 || _frames % 15 == 0)
                GD.Print($"173 t={_frames}: dist {d:0.00} blink {_player.BlinkTimer:0.0} idle {Scp173.Idle} inview {Scp173.ModelInView()} kill {_player.KillTimer:0} sight [{Scp173.SightBlocker()}] hits [{string.Join(" / ", Enumerable.Range(0, Scp173.GetSlideCollisionCount()).Select(i => ((Node)Scp173.GetSlideCollision(i).GetCollider()).GetPath().ToString().Split('/').Last() + " n" + Scp173.GetSlideCollision(i).GetNormal().ToString("0.00") + " @" + (Scp173.GetSlideCollision(i).GetPosition() / Units.BlitzToMeters * new Vector3(1, 1, -1)).ToString("0.00")))}] 173at {Scp173.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} pl {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)}");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--294panel") && _frames == 30) { if (Scp294Ui.Instance is { } u) { u.Tray = Vector3.Zero; u.Show294(); } }
        if (ScpcbD.Core.CmdArgs.All.Contains("--log066") && _frames % 140 == 0 && GetParent().FindChild("SCP-066", true, false) is ScpcbD.World.Npcs.Npc066 n066)
            GD.Print($"066 t={_frames}: state {n066.State} frame {n066.Frame:0} at {n066.B} player {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} doors/lights shake {_player.CameraShake:0.0}");
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--crouchat=")) is { } ca && _frames == int.Parse(ca[11..])) _player.Crouch = true;
        if (_pdArea != null && _frames % 100 == 0 && _frames > 20)
            GD.Print($"pd t={_frames}: room {_facility.PlayerRoom?.Template.Name} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} injuries {_player.Injuries:0.00} kill {_player.KillTimer:0}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--log012") && _frames % 300 == 0 && _events.Find("room012") is { } e12)
            GD.Print($"012 t={_frames}: s {e12.State:0.0} s3 {e12.State3:0} at {_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)} injuries {_player.Injuries:0.00} kill {_player.KillTimer:0} msg '{Messages.Text}'");
        if (ScpcbD.Core.CmdArgs.All.Contains("--log205") && _frames % 300 == 0 && _events.Find("room205") is { } e205)
            GD.Print($"205 t={_frames}: s {e205.State:0} s2 {e205.State2:0} injuries {_player.Injuries:0.00} kill {_player.KillTimer:0}");
        if (ScpcbD.Core.CmdArgs.All.Contains("--open205") && _frames == 15 && _facility.FindRoom("room205") is { } r205) { var d205 = _facility.DoorFor(r205.RoomDoors[1]); if (d205 != null) d205.Open = true; }
        if (ScpcbD.Core.CmdArgs.All.Contains("--049lead") && _frames % 70 == 0 && _events.Scp049 is { } l049)
            foreach (var zz in GetChildren().OfType<ScpcbD.World.Npcs.NpcZombie>())
                GD.Print($"049lead t={_frames / 70}s: {zz.Name} d049 {zz.B.DistanceTo(l049.B):0.0} dPlayer {zz.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} {zz.LeadInfo} | 049 target {(l049.Target is null ? "-" : l049.Target.Name)} idle {l049.Idle}");
        if (_049near && _frames == 10)
        {
            // test: SCP-049 hunting, 4 units ahead
            var at = _player.GlobalPosition + -_player.GlobalBasis.Z.Normalized() * (ScpcbD.Core.CmdArgs.All.Contains("--mtfclose") ? 1.5f : 4f * Units.BlitzToMeters);
            var n = _events.Spawn049Public(new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters + new Vector3(0, 0.5f, 0));
            n.State = 2; n.Yaw = Mathf.RadToDeg(_player.Rotation.Y) + 180;
            if (ScpcbD.Core.CmdArgs.All.Contains("--zombie")) { n.Idle = 70 * 60; var z = _events.SpawnZombiePublic(new Vector3(at.X, at.Y, -at.Z) / Units.BlitzToMeters + new Vector3(0, 0.5f, 0)); z.State = 2; z.Yaw = n.Yaw; }
            // --049lead: two SCP-049-2 a few units off SCP-049 (it idles 8 s, then hunts): they should close up on it, then
            // chase whoever it chases
            if (ScpcbD.Core.CmdArgs.All.Contains("--049lead"))
            {
                n.Idle = 70 * 8;
                // behind the player, on the open floor it's standing on (sideways they spawned in the walls)
                var back = _player.GlobalBasis.Z.Normalized() * Units.BlitzToMeters;
                foreach (float k in new[] { 2.5f, 4f })
                { var g = _player.GlobalPosition + back * k; var z = _events.SpawnZombiePublic(new Vector3(g.X, g.Y, -g.Z) / Units.BlitzToMeters + new Vector3(0, 0.5f, 0)); z.State = 2; }
            }
        }
        // --049body: SCP-049 hunting in the middle of a corridor room with a dead Class-D 4 units off; --049crowd: the player then
        // stands in front of it while it works
        if (ScpcbD.Core.CmdArgs.All.Contains("--049body") && _facility.Layout.Rooms.FirstOrDefault(r => r.Template.Name == "room2" || r.Template.Name == "room3") is { } rb049)
        {
            if (_frames == 30)
            {
                { var pp = new Vector3(rb049.X, 0.5f, rb049.Z) + new Vector3(0, 0, -3f).Rotated(Vector3.Up, -Mathf.DegToRad(rb049.Angle)); _player.Teleport(Units.FromBlitz(pp.X, pp.Y, pp.Z)); }
                var n = _events.Spawn049Public(new Vector3(rb049.X, 0.5f, rb049.Z)); n.State = 2;
                var dead = ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Type == ScpcbD.World.Npcs.NpcHuman.Kind.ClassD && !h.IsDead && h.Autonomous && ScpcbD.Annex.Annex.Current?.Humans.Contains(h) != true).First();
                float a049 = Mathf.DegToRad(rb049.Angle); var off = new Vector3(0, 0, 1.4f).Rotated(Vector3.Up, -a049);
                dead.PlaceAt(new Vector3(rb049.X, 0.5f, rb049.Z) + off); dead.Die(); _dgGuard = dead;
            }
            if (_events.Scp049 is { } w049 && IsInstanceValid(w049))
            {
                if (w049.Surgery > 0 && (_kneelF += 1) is 1 or 40 or 100 or 160 or 300 or 420 or 540 && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--posedump=")) is { } pdm)
                    ScpcbD.World.Npcs.Npc049.PoseDump($"{pdm[11..]}_{_kneelF}.txt", w049, _dgGuard as Node3D ?? w049);
                if (_frames % 70 == 0) GD.Print($"049body t={_frames}: body {_dgGuard?.Name} dead {_dgGuard?.IsDead} vis {(_dgGuard as Node3D)?.Visible} {(_dgGuard is { } dg ? dg.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1) : default):0.0} surgery {w049.Surgery:0} at {w049.B:0.00} player {w049.B.DistanceTo(_player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1)):0.0} kill {_player.KillTimer:0} zombies {GetChildren().OfType<ScpcbD.World.Npcs.NpcZombie>().Count()}");
                if (w049.Surgery > 0 && ScpcbD.Core.CmdArgs.All.Contains("--049crowd") && _frames % 140 == 0) { var c = w049.B + new Vector3(0.7f, 0.2f, 0); _player.Teleport(Units.FromBlitz(c.X, c.Y, c.Z)); }
            }
        }
        // --deadguard: the nearest live guard is moved 2.6 m ahead and killed, then looked at
        if (ScpcbD.Core.CmdArgs.All.Contains("--deadguard"))
        {
            if (_frames == 40)
            {
                _dgGuard = ScpcbD.World.Npcs.NpcHuman.All.Where(h => h.Type == ScpcbD.World.Npcs.NpcHuman.Kind.Guard && !h.IsDead).OrderBy(h => h.GlobalPosition.DistanceTo(_player.GlobalPosition)).FirstOrDefault();
                if (_dgGuard != null) { var fw = -_player.GlobalBasis.Z with { Y = 0 }; _dgGuard.GlobalPosition = _player.GlobalPosition + fw.Normalized() * 2.6f + Vector3.Up * 0.3f; _dgGuard.Die(); }
            }
            if (_frames > 40 && _dgGuard != null) { _player.PitchDeg = 28; if (_frames % 40 == 0) GD.Print($"deadguard t={_frames}: frame {_dgGuard.Frame:0.0}"); }
        }
        // --itemview=TEMPNAME[:dist]: stand dist m (default 1.3) from the first such item, facing it; log what the pick ray meets
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--itemview=")) is { } ivArg && _facility.Items.FirstOrDefault(i => i.Data.TempName == ivArg[11..].Split(':')[0]) is { } ivIt)
        {
            var ivp = ivArg[11..].Split(':'); float ivd = ivp.Length > 1 ? float.Parse(ivp[1], System.Globalization.CultureInfo.InvariantCulture) : 1.3f;
            if (_frames == 20 || _frames == 40)
            {
                var ss = GetWorld3D().DirectSpaceState; var best = Vector3.Forward;
                foreach (var dir in Enumerable.Range(0, 16).Select(i => new Basis(Vector3.Up, i * Mathf.Tau / 16) * Vector3.Forward))
                { var from = ivIt.GlobalPosition + dir * ivd + Vector3.Up * 0.3f; if (ss.CastClear(ScpcbD.Core.Ray.Q(ivIt.GlobalPosition + Vector3.Up * 0.3f, from, 1))) { best = dir; break; } }
                var feet = ivIt.GlobalPosition + best * ivd; var fl = ss.Cast(ScpcbD.Core.Ray.Q(feet + Vector3.Up * 0.5f, feet + Vector3.Down * 3f, 1));
                _player.Teleport(fl.Count > 0 ? (Vector3)fl["position"] : feet, Mathf.Atan2(best.X, best.Z));
            }
            if (_frames == 50)
            {
                var ss = GetWorld3D().DirectSpaceState; var tgt = ivIt.GlobalPosition + new Vector3(0, 0.06f, 0);
                for (int i = 0; i < 16; i++)
                    foreach (float eh in new[] { 1.65f, 1.2f })
                    {
                        var dir = new Basis(Vector3.Up, i * Mathf.Tau / 16) * Vector3.Forward;
                        var feet = ivIt.GlobalPosition + dir * ivd; var fl = ss.Cast(ScpcbD.Core.Ray.Q(feet + Vector3.Up * 1.5f, feet + Vector3.Down * 3f, 1));
                        if (fl.Count == 0) continue;
                        var eye = (Vector3)fl["position"] + Vector3.Up * eh;
                        var h = ss.Cast(ScpcbD.Core.Ray.Q(eye, tgt, ItemNode.MapMask));
                        GD.Print($"itemview dir {i * 22.5f:0} eye {eh} floor {((Vector3)fl["position"]).Y - ivIt.GlobalPosition.Y:0.00} rel: {(h.Count > 0 ? $"hit {((Vector3)h["position"] - ivIt.GlobalPosition).ToString("0.00")} n {((Vector3)h["normal"]).ToString("0.0")}" : "clear")}");
                    }
            }
            if (_frames >= 60 && _frames % 30 == 0)
            {
                var cam = _player.Camera; var to = ivIt.GlobalPosition - cam.GlobalPosition;
                _player.YawDeg = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z)); _player.PitchDeg = Mathf.RadToDeg(Mathf.Atan2(-to.Y, new Vector2(to.X, to.Z).Length()));
                var hit = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(cam.GlobalPosition, ivIt.GlobalPosition + new Vector3(0, 0.06f, 0), ItemNode.MapMask));
                if (hit.Count > 0 && hit["collider"].As<Node>() is { } hn0 && hn0.HasMeta(ScpcbD.Annex.AnnexKit.SeeThroughMeta))
                    hit = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(cam.GlobalPosition, ivIt.GlobalPosition + new Vector3(0, 0.06f, 0), ItemNode.MapMask, new Godot.Collections.Array<Rid> { (Rid)hit["rid"] }));
                GD.Print($"itemview: in frustum {cam.IsPositionInFrustum(ivIt.GlobalPosition)} {ivIt.Data.Name} dist {cam.GlobalPosition.DistanceTo(ivIt.GlobalPosition) / Units.BlitzToMeters:0.00} blitz, inWorld {_inventory.WorldItems.Contains(ivIt)} picked {ivIt.Data.Picked} closest {_inventory.ClosestItem?.Data.Name ?? "-"} ray hit {(hit.Count > 0 ? $"{(hit["collider"].As<Node>())?.GetPath()} at {((Vector3)hit["position"]).DistanceTo(ivIt.GlobalPosition):0.00} m from item" : "nothing")}");
            }
        }
        // --doorview=KEY:dist[:open][:side]: stand dist m in front of the start room's first door of that keycard level, facing it
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--doorview=")) is { } dvArg && _facility.PlayerRoom is { } dvr)
        {
            var pp = dvArg[11..].Split(':');
            var dn = _dvDoor ??= pp.Contains("low") ? _facility.Doors.Where(n => n.Data.Room == dvr && n.Data.Y < dvr.Y - 1).OrderByDescending(n => new Vector2(n.Data.X - dvr.X, n.Data.Z - dvr.Z).Length()).FirstOrDefault()
                : _facility.Doors.FirstOrDefault(n => n.Data.Room == dvr && n.Data.KeyCard == int.Parse(pp[0]));
            if (dn != null)
            {
                float dist = float.Parse(pp[1], System.Globalization.CultureInfo.InvariantCulture), sg = pp.Contains("back") ? -1 : 1;
                var f = new Basis(Vector3.Up, Mathf.DegToRad(dn.Data.Angle)) * Vector3.Forward * sg;
                var c = Units.FromBlitz(dn.Data.X, dn.Data.Y, dn.Data.Z);
                if (_frames == 20 || _frames == 60) _player.Teleport(c + f * dist, Mathf.Atan2(f.X, f.Z) + (pp.Contains("turn") ? Mathf.Pi : 0));
                if (_frames == 50 && pp.Contains("open")) { dn.Data.KeyCard = 0; dn.Use(null, false); }
                if (_frames == 50 && pp.Contains("use")) { var hld = _inventory.SelectedItem?.Data.TempName ?? "-"; dn.Use(_inventory); GD.Print($"doorview use: held {hld} -> open {dn.Open} msg \"{ScpcbD.Core.Messages.Text}\""); }
                if (_frames == 200) foreach (var mi in dn.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) { var bb = mi.GlobalTransform * mi.GetAabb(); GD.Print($"doorview mesh {mi.Name} vis {mi.IsVisibleInTree()} x {bb.Position.X - c.X:0.000}..{bb.End.X - c.X:0.000} z {bb.Position.Z - c.Z:0.000}..{bb.End.Z - c.Z:0.000} (door ang {dn.Data.Angle})"); }
            }
        }
        // --doorprobe: each door of the room the player starts in: floor and open space 1.5 m to either side
        if (ScpcbD.Core.CmdArgs.All.Contains("--doorprobe") && _frames == 60 && _facility.PlayerRoom is { } dpr)
        {
            var ss = GetWorld3D().DirectSpaceState;
            GD.Print($"doorprobe room {dpr.Template.Name} at {dpr.X},{dpr.Z} angle {dpr.Angle}");
            foreach (var d in _facility.Doors.Select(n => n.Data).Where(d => d.Room == dpr))
            {
                var c = Units.FromBlitz(d.X, d.Y, d.Z) + Vector3.Up * 1f;
                var f = new Basis(Vector3.Up, Mathf.DegToRad(d.Angle)) * Vector3.Forward;
                string Side(float sg) { var to = c + f * sg * 1.6f; var wall = ss.Cast(ScpcbD.Core.Ray.Q(c + f * sg * 0.35f, to, 1)); var fl = ss.Cast(ScpcbD.Core.Ray.Q(to, to + Vector3.Down * 3f, 1)); return $"{(wall.Count > 0 ? "wall" : "open")}/{(fl.Count > 0 ? "floor" : "VOID")}"; }
                GD.Print($"doorprobe door {d.Index} blitz ({d.X - dpr.X:0},{d.Y:0.0},{d.Z - dpr.Z:0}) ang {d.Angle} model {d.Model} key {d.KeyCard}: + {Side(1)}  - {Side(-1)}");
            }
        }
        // --049far: SCP-049 hunting from a waypoint 14-22 units off, out of sight: does it find its way?
        if (ScpcbD.Core.CmdArgs.All.Contains("--049return") && _frames == 150) { _events.Spawn049Public(new Vector3(0, -500, 0)).TestReturn(); FastExit.Quit(GetTree()); }
        if (ScpcbD.Core.CmdArgs.All.Contains("--049far") && _frames == 10)
        {
            var pb = _player.GlobalPosition / Units.BlitzToMeters * new Vector3(1, 1, -1);
            var far = _facility.GetWaypointGraph(GetWorld3D().DirectSpaceState).All.Where(w => w.Door == null && Mathf.Abs(w.B.Y - pb.Y) < 1 && w.B.DistanceTo(pb) is > 14 and < 22).OrderBy(_ => System.Random.Shared.Next()).FirstOrDefault();
            if (far != null) { var n = _events.Spawn049Public(far.B + new Vector3(0, 0.5f, 0)); n.State = 2; GD.Print($"049far: spawned {far.B.DistanceTo(pb):0.0} units off in {far.Room?.Template.Name}"); }
        }
        if ((_049near || ScpcbD.Core.CmdArgs.All.Contains("--log049") || ScpcbD.Core.CmdArgs.All.Contains("--049far")) && _frames % 50 == 0 && _events.Scp049 is { } s49) GD.Print($"049 t={_frames}: state {s49.State} frame {s49.Frame:0} dist {s49.GlobalPosition.DistanceTo(_player.GlobalPosition) / Units.BlitzToMeters:0.0} path {s49.PathStatus} kill {_player.KillTimer:0} at {s49.B} wp {s49.CurrentWaypoint} loc {s49.PathLocation} s3 {s49.State3}");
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
        // --spawn035[=N]: at 2.5 s SCP-035's host appears 3 m ahead with N Class-D (default 2) around it; --035mask puts
        // the bare mask 2.5 m ahead instead (with --035log, --035life=SECONDS)
        if (_frames == 150 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--spawn035")) is { } s35)
        {
            var a35 = s35.Contains('=') ? s35[(s35.IndexOf('=') + 1)..].Split(',') : new[] { "2" };
            int nd = int.Parse(a35[0]);
            var fwd = -_player.GlobalBasis.Z with { Y = 0 };
            ScpcbD.World.Npcs.NpcHuman Spawn(Vector3 at, string name)
            {
                var n = new ScpcbD.World.Npcs.NpcHuman { Type = ScpcbD.World.Npcs.NpcHuman.Kind.ClassD, Name = name, Player = _player, Facility = _facility, ProcessMode = ProcessModeEnum.Pausable };
                AddChild(n);
                n.PlaceAt(new Vector3(at.X, at.Y + 0.3f, -at.Z) / Units.BlitzToMeters);
                n.MakeAutonomous(ScpcbD.World.Npcs.HumanRole.ClassD, at, 0);
                return n;
            }
            var host = Spawn(_player.GlobalPosition + fwd.Normalized() * 3, "D-035host");
            host.Become035();
            for (int i = 0; i < nd; i++) Spawn(_player.GlobalPosition + fwd.Normalized() * (4.5f + i * 0.8f) + _player.GlobalBasis.X * (i % 2 == 0 ? 0.8f : -0.8f), $"D-{4100 + i}");
            if (a35.Contains("sci"))
            {
                var sc = Spawn(_player.GlobalPosition + fwd.Normalized() * 6, "Dr. Test");
                sc.MakeAutonomous(ScpcbD.World.Npcs.HumanRole.Scientist, sc.GlobalPosition, 2);
            }
            GD.Print($"spawn035: host + {nd} Class-D");
        }
        if (_frames == 400 && ScpcbD.Core.CmdArgs.All.Any(a => a.StartsWith("--spawn035") && a.Contains("shoot")) && ScpcbD.World.Npcs.NpcHuman.Scp035 is { } h35)
        { h35.TakeBullet(30, true); GD.Print($"spawn035: shot the host, hp {h35.Health:0}"); }
        if (_frames == 150 && ScpcbD.Core.CmdArgs.All.Contains("--035mask"))
        {
            var fwd = -_player.GlobalBasis.Z with { Y = 0 };
            var at = _player.GlobalPosition + fwd.Normalized() * (ScpcbD.Core.CmdArgs.All.Contains("--nohud") ? 1.1f : 2.5f);
            var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(at + Vector3.Up, at + Vector3.Down * 3, 1));
            ScpcbD.World.Npcs.Scp035Mask.Drop(this, hit.Count > 0 ? (Vector3)hit["position"] : at, _player);
            if (ScpcbD.Core.CmdArgs.All.Contains("--nohud")) _player.PitchDeg = 45;   // screenshots: look down at it
        }
        // --npcshot=Name[:back]: from 3 s on, the named NPC is frozen and the camera stands 1.1 m in front of (or behind) it,
        // level with its chest (patch / model checks with --screenshot)
        if (_frames >= 180 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--npcshot=")) is { } nsa)
        {
            var ps = nsa[10..].Split(':');
            var n = ScpcbD.World.Npcs.NpcHuman.All.FirstOrDefault(h => GodotObject.IsInstanceValid(h) && !h.IsDead && (h.DisplayName == ps[0] || ps[0].StartsWith("skin=") && h.Skin.StartsWith(ps[0][5..])));
            if (n != null)
            {
                if (_frames == 180) { n.ProcessMode = ProcessModeEnum.Disabled; GD.Print($"npcshot: {n.DisplayName} #{n.DNumber} skin '{n.Skin}' at {n.GlobalPosition:0.00}"); }
                var fwd = n.GlobalBasis.Z with { Y = 0 };
                fwd = fwd.Normalized() * (ps.Length > 1 && ps[1] == "back" ? -1 : 1);
                var eye = n.GlobalPosition + fwd * (ps.Length > 2 ? float.Parse(ps[2]) : 1.6f);
                var dd = n.GlobalPosition - eye;
                _player.Teleport(eye - Vector3.Up * 0.3f, Mathf.Atan2(-dd.X, -dd.Z));
                _player.PitchDeg = ps.Length > 3 ? float.Parse(ps[3], System.Globalization.CultureInfo.InvariantCulture) : -22;   // :pitch (e.g. 8 for the face)
            }
        }
        // --deathtest=Kind[:scp]: at 2 s the player dies with that death animation; with :scp (173 106 096 049 939 zombie
        // 008 1499 860 966) that creature is spawned 1.5 m ahead first, for the third-person kill scene (visual test)
        if (_frames == 120 && ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--deathtest=")) is { } dta)
        {
            var parts = dta[12..].Split(':');
            var kind = System.Enum.Parse<ScpcbD.Player.DeathKind>(parts[0]);
            var ahead = _player.GlobalPosition - _player.GlobalBasis.Z * 1.5f;
            var aheadB = new Vector3(ahead.X, ahead.Y + 0.3f, -ahead.Z) / Units.BlitzToMeters;
            Node3D? who = null;
            if (parts.Length > 1)
                switch (parts[1])
                {
                    case "173": if (Scp173 != null) { Scp173.Visible = true; Scp173.ModelVisible = true; Scp173.PlaceAt(aheadB); who = Scp173; } break;
                    case "106": if (Scp106 != null) { Scp106.Visible = true; Scp106.GlobalPosition = ahead; who = Scp106; } break;
                    case "096": { var n = new ScpcbD.World.Npcs.Npc096 { Name = "SCP-096", Player = _player, Facility = _facility }; AddChild(n); n.PlaceAt(aheadB); who = n; break; }
                    case "049": who = _events.Spawn049Public(aheadB); break;
                    case "939": { var n = new ScpcbD.World.Npcs.Npc939 { Name = "SCP-939-53", Player = _player, Facility = _facility }; AddChild(n); n.GlobalPosition = ahead; who = n; break; }
                    case "zombie": { var n = new ScpcbD.World.Npcs.NpcZombie { Name = "SCP-049-2", Player = _player, Facility = _facility }; AddChild(n); n.GlobalPosition = ahead; who = n; break; }
                    case "008": who = _events.SpawnNpc<ScpcbD.World.Npcs.Npc008>(aheadB, "SCP-008-1"); break;
                    case "1499": who = _events.SpawnNpc<ScpcbD.World.Npcs.Npc1499>(aheadB, "SCP-1499-1"); break;
                    case "860": who = _events.SpawnNpc<ScpcbD.World.Npcs.Npc860>(aheadB, "SCP-860-2"); break;
                    case "966": who = _events.SpawnNpc<ScpcbD.World.Npcs.Npc966>(aheadB, "SCP-966"); break;
                }
            if (kind == ScpcbD.Player.DeathKind.Snap) _player.Kill("death test", neckSnap: true);
            else _player.Kill("death test", kind, who?.GlobalPosition ?? ahead);
            GD.Print($"deathtest: {kind} by {who?.Name ?? "-"}");
        }
        if (_frames == 15)
        {
            if (_openInv) _inventory.ToggleInventory();
            else if (_hold >= 0 && _inventory.Slots[_hold] != null) { _inventory.SelectedItem = _inventory.Slots[_hold]; _inventory.OnUsed(); }
            GD.Print($"items: {_facility.Items.Count} in world, closest: {_inventory.ClosestItem?.Data.Name ?? "-"}");
        }
        if (_screenshot != null && _frames == _shotFrame)
        {
            GD.Print($"shot camera at {_player.Camera.GlobalPosition.ToString("0.00")} player {_player.GlobalPosition.ToString("0.00")} room {_facility.PlayerRoom?.Template.Name}");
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
            finally { ScpcbD.Core.FastExit.Quit(GetTree()); }
        }
    }
}
