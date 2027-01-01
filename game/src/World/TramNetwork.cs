using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;
using T = ScpcbD.Sim.Map.TramHubSpecs;

namespace ScpcbD.World;

/// <summary>
/// The facility tram (user 2026-12-17): "the tram should just be a teleport and it should require power from a nearby
/// room inside the tram hub. tram hubs can be linked between lcz, hcz and ez once the player reaches the electrical
/// door control room and flips the tram control lever on a separate console."
///
/// Each hub (World/TramHub.cs) has a power room with a breaker lever; down, the hub runs on dim red emergency light and
/// its console is dead. The line itself is locked out until the tram control lever - on its own console in the
/// Electrical Center (room2ccont), beside CB's lighting and remote door levers - is pulled. Then the console at a
/// powered hub's platform sends the player (and their party, if close) to any other hub: a fade to black, the ride's
/// sound, and the far platform. Both ends must be powered (user 2026-12-18: no ride to a station without power).
/// State (the power levers, the line) is saved with the game.
/// </summary>
public partial class TramNetwork : Node
{
    public Facility Facility = null!;
    public ScpcbD.Player.PlayerController Player = null!;
    public ScpcbD.Player.Interaction? Interaction;

    /// <summary>The line is enabled (the Electrical Center's tram lever pulled). Saved.</summary>
    public static bool Linked;
    /// <summary>The three lines' own levers, in the tram control rooms (0 light, 1 heavy, 2 entrance; user 2026-12-25). Saved.
    /// On a map that has the rooms they take the Electrical Center lever's place: a ride between two zones takes both zones'.
    /// Three more for the lower stations' own line (user 2026-12-31), from their own control rooms: 3 + the zone.</summary>
    public static readonly bool[] Lines = new bool[6];
    readonly LeverNode?[] _lineLevers = new LeverNode?[6];
    readonly List<(Label3D l, int zone, bool big)> _lineLamps = new();
    bool HasControls => _lineLevers[0] != null && _lineLevers[1] != null && _lineLevers[2] != null;
    /// <summary>Whether a car can go between these two zone types.</summary>
    bool Through(int a, int b) => a == b || (HasControls ? Lines[a] && Lines[b] : Linked);
    bool AllThrough => Through(0, 1) && Through(1, 2);
    /// <summary>A lower station: on the sub-levels' own line, which no upper station is on.</summary>
    bool Low(Hub h) => h.P.Region >= 0 && h.P.Region < Facility.Layout.Regions.Count && Facility.Layout.Regions[h.P.Region].IsSub;
    /// <summary>A lower zone's line is set (one without a control room can't be locked out).</summary>
    bool LowSet(int z) => _lineLevers[3 + z] == null || Lines[3 + z];
    bool Through(Hub a, Hub b) => Low(a) != Low(b) ? false : Low(a) ? LowSet(a.P.Zone) && LowSet(b.P.Zone) : Through(a.P.Zone, b.P.Zone);
    bool AllOpen(Hub h) => Low(h) ? _hubs.Where(Low).All(o => LowSet(o.P.Zone)) : AllThrough;
    string Missing(Hub a, Hub b) => !Low(a) ? Missing(a.P.Zone, b.P.Zone) : string.Join(" AND ", new[] { a.P.Zone, b.P.Zone }.Distinct().Where(z => !LowSet(z)).Select(z => "LOWER " + LineName(z))) + " TRAM CONTROL LEVER NOT SET";
    static string LineName(int z) => z switch { 1 => "HEAVY", 2 => "ENTRANCE", _ => "LIGHT" };
    /// <summary>What still keeps a car from crossing between two zones.</summary>
    string Missing(int a, int b) => !HasControls ? "ENABLE AT ELECTRICAL CENTER" : string.Join(" AND ", new[] { a, b }.Where(z => !Lines[z]).Select(LineName)) + " TRAM CONTROL LEVER" + (!Lines[a] && !Lines[b] ? "S" : "") + " NOT SET";
    /// <summary>Power lever states by hub zone, restored on load (null: a new game, all off).</summary>
    public static Dictionary<int, bool>? SavedPower;
    /// <summary>The hubs this map has, for the save and the map checks.</summary>
    public static TramNetwork? Current;

    sealed class Hub
    {
        public TramHubPlacement P = null!;
        public Node3D Hall = null!;          // canonical frame
        public LeverNode Power = null!;
        public bool Powered;
        public readonly List<(OmniLight3D l, Color c, float e)> Lights = new();
        public readonly List<(Node3D node, Hub to)> Buttons = new();
        /// <summary>Its region's label (LCZ-2) on layout 2, its zone's (LCZ) on layout 1 (one hub per zone).</summary>
        public string Label = "";
        /// <summary>The save's key for its power lever: the region (+100) on layout 2, the zone on layout 1.</summary>
        public int Key;
        public Label3D Status = null!;
        public readonly List<Label3D> CarBoards = new();
        public Vector3 W(Vector3 canonical) => Hall.ToGlobal(canonical);
    }
    readonly List<Hub> _hubs = new();
    LeverNode? _lineLever;
    Label3D? _lineStatus;
    Node3D? _lineCab;
    bool _clickWas;
    // the ride: fade out, move, fade in
    float _rideT = -1;
    Hub? _from, _to;
    ColorRect? _fade;

    static readonly bool TramLog = System.Array.IndexOf(CmdArgs.All, "--tramlog") >= 0;
    static string ZoneName(int z) => z switch { 1 => "HEAVY CONTAINMENT", 2 => "ENTRANCE ZONE", _ => "LIGHT CONTAINMENT" };

    public override void _Ready()
    {
        Current = this;
        foreach (var h in Facility.Layout.TramHubs)
        {
            var q0 = h.Rooms.FirstOrDefault(r => T.Parse(r.Template.Name).q == 0);
            if (q0 == null || !Facility.RoomNodes.TryGetValue(q0, out var rn) || rn.GetNodeOrNull<Node3D>("TramHall") is not { } hall) continue;
            var hub = new Hub { P = h, Hall = hall,
                Label = h.Region >= 0 && MapGenerator.LayoutVersion >= 2 && h.Region < Facility.Layout.Regions.Count ? Facility.Layout.Regions[h.Region].Label : T.ZoneLabel(h.Zone),
                Key = h.Region >= 0 && MapGenerator.LayoutVersion >= 2 ? 100 + h.Region : h.Zone };
            foreach (var l in hall.FindChildren("Omni*", "OmniLight3D", true, false).Cast<OmniLight3D>()) hub.Lights.Add((l, l.LightColor, l.LightEnergy));
            foreach (var lb in hall.FindChildren("*", "Label3D", true, false).Cast<Label3D>()) if (lb.Text == "NOT IN SERVICE") hub.CarBoards.Add(lb);
            // the power lever, on the power room's east wall (down = off)
            bool on = SavedPower != null && SavedPower.TryGetValue(hub.Key, out var sp) && sp;
            var lv = LeverNode.Create(System.Numerics.Vector3.Zero, PowerLeverYaw, on ? 80 : -80);   // (yaw in the hall's frame)
            hall.AddChild(lv);
            lv.Position = TramHub.G(T.PowerLeverAt);
            Facility.Levers.Add(lv);
            hub.Power = lv;
            hub.Powered = !lv.On;   // forces the first Apply
            _hubs.Add(hub);
            Apply(hub);
        }
        // every hub's console lists every other hub (all built first: the buttons point at them)
        foreach (var hub in _hubs) BuildConsole(hub);
        for (int z = 0; z < 6; z++) BuildZoneControl(z);
        if (!HasControls) BuildLineConsole();
        foreach (var h in _hubs) foreach (var lb in h.CarBoards) lb.Text = BoardText(h);
        _fade = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1 };
        var layer = new CanvasLayer { Layer = 40 };
        AddChild(layer); layer.AddChild(_fade);
        if (TramUi.Instance == null || !GodotObject.IsInstanceValid(TramUi.Instance)) { var ul = new CanvasLayer { Layer = 41 }; AddChild(ul); ul.AddChild(new TramUi { Name = "TramUi" }); }
        if (TramLog) GD.Print($"[tram] {_hubs.Count} hubs: {string.Join(", ", _hubs.Select(x => $"{x.Label} {(x.Powered ? "on" : "off")}"))}; line {(Linked ? "linked" : "locked")}; lever {(_lineLever != null ? "placed" : "NO room2ccont")}");
    }

    public override void _ExitTree() { if (Current == this) Current = null; }

    string BoardText(Hub h) => !h.Powered ? "NOT IN SERVICE" : LineText(h);
    string LineText(Hub h)
    {
        if (Low(h))
        {
            if (!LowSet(h.P.Zone)) return "LOWER LINE LOCKED OUT";
            if (AllOpen(h)) return "LOWER LINE OPEN";
            var on = _hubs.Where(o => o != h && Through(h, o)).Select(o => LineName(o.P.Zone)).Distinct().ToList(); return on.Count > 0 ? "LOWER LINE TO " + string.Join(", ", on) : "LOWER LINE: NO OTHER STATION SET";
        }
        if (AllThrough) return "ALL LINES OPEN";
        var to = Enumerable.Range(0, 3).Where(z => z != h.P.Zone && Through(h.P.Zone, z)).Select(LineName).ToList();
        return to.Count > 0 ? "OPEN TO " + string.Join(", ", to) : "LOCAL SERVICE";
    }

    /// <summary>A zone's tram control room: the cabinet with its lever, its status, and the lamps on the line board for all three.</summary>
    void BuildZoneControl(int zone)
    {
        var r = Facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == (zone < 3 ? StorageRoomSpecs.TramControl : SubLevelSpecs.TramControl) + (zone % 3 + 1));
        if (r == null || !Facility.RoomNodes.TryGetValue(r, out var room)) return;
        var at = StorageRoomSpecs.TramCabinet;
        var cab = new Node3D { Name = "TramControl" + (zone + 1), Position = new Vector3(at.X, at.Y, at.Z), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) };   // its front (+z) to the aisle
        room.AddChild(cab);
        _zoneCabs[zone] = cab;
        LineCabinet(cab, zone < 3 ? $"{LineName(zone)}\nTRAM LINE" : $"LOWER {LineName(zone - 3)}\nTRAM LINE", out var status, out var lv, Lines[zone]);
        _lineLamps.Add((status, zone, true));
        _lineLevers[zone] = lv;
        // on the board, at the end of each line
        for (int k = 0; k < 3; k++)
        {
            var lamp = new Label3D { Text = "", FontSize = 40, PixelSize = 0.0026f, OutlineSize = 0, Shaded = false, Font = Courier(), HorizontalAlignment = HorizontalAlignment.Left, Width = 760,
                Position = new Vector3(4.42f, 2.72f - k * 0.42f, 2.2f), Rotation = new Vector3(0, -Mathf.Pi / 2, 0) };
            room.AddChild(lamp);
            _lineLamps.Add((lamp, k + (zone < 3 ? 0 : 3), false));
        }
    }
    readonly Node3D?[] _zoneCabs = new Node3D?[6];
    int _lampsWas = -1;

    /// <summary>The lamps and boards, when a lever has gone over.</summary>
    void ZoneLines(bool tell)
    {
        if (_lineLamps.Count == 0) return;
        int now = 0; for (int z = 0; z < 6; z++) { if (_lineLevers[z] is { } lz) Lines[z] = lz.On; if (Lines[z]) now |= 1 << z; }
        if (now == _lampsWas) return;
        int was = _lampsWas; _lampsWas = now;
        foreach (var (l, z, big) in _lineLamps)
        {
            if (!GodotObject.IsInstanceValid(l)) continue;
            l.Text = big ? (Lines[z] ? "LINE SET" : "LINE LOCKED OUT") : $"{LineName(z % 3)} {(_lineLevers[z] == null ? "NONE" : Lines[z] ? "SET" : "LOCKED")}";
            l.Modulate = Lines[z] ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.3f, 0.2f);
        }
        foreach (var h in _hubs) foreach (var lb in h.CarBoards) lb.Text = BoardText(h);
        if (TramLog) GD.Print($"[tram] lines: light {Lines[0]}, heavy {Lines[1]}, entrance {Lines[2]}; lower {Lines[3]} {Lines[4]} {Lines[5]}");
        if (!tell || was < 0) return;
        for (int z = 0; z < 6; z++)
        {
            if (((was ^ now) >> z & 1) == 0 || !Lines[z] || _lineLevers[z] == null || _lineLevers[z]!.GlobalPosition.DistanceTo(Player.GlobalPosition) > 5) continue;   // (told only where it happens)
            var open = Enumerable.Range(z / 3 * 3, 3).Where(o => o != z && Lines[o] && _lineLevers[o] != null).Select(o => (z < 3 ? "" : "lower ") + ZoneName(o % 3).ToLowerInvariant()).ToList();
            Messages.Show(open.Count == 0 ? "The relays clatter over. This zone's line is set - no other zone's is, yet." : $"The relays clatter over. Cars can cross between here and {string.Join(" and ", open)}.", 350);
        }
    }

    /// <summary>The boarding console's face: a status screen and a button for every other hub.</summary>
    void BuildConsole(Hub hub)
    {
        // the sloped desk on the cabinet, rising away from the platform (the player stands north of it, +z)
        var face = new Node3D { Name = "TramConsole", Position = TramHub.G(T.ConsoleAt) + new Vector3(0, 1.17f, 0.02f), Rotation = new Vector3(0.5f, 0, 0) };
        hub.Hall.AddChild(face);
        face.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.36f, 0.06f, 0.62f) }, MaterialOverride = ScpcbD.Annex.AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.6f, 0.4f), Position = new Vector3(0, 0.005f, 0) });
        // the screen: a short status in CB's Courier, wrapped to the desk (it spilled off the console: user 2026-12-18);
        // clicking it opens the station list (TramUi)
        hub.Status = new Label3D { Text = "", FontSize = 30, PixelSize = 0.0022f, Modulate = new Color(0.4f, 1f, 0.5f), OutlineSize = 0, Shaded = false, Font = Courier(),
            Width = 1.2f / 0.0022f, AutowrapMode = TextServer.AutowrapMode.WordSmart, Position = new Vector3(0, 0.052f, 0.12f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) };
        face.AddChild(hub.Status);
        face.AddChild(new Label3D { Text = "FACILITY TRAM LINE", FontSize = 30, PixelSize = 0.0022f, Modulate = new Color(0.85f, 0.85f, 0.8f), OutlineSize = 0, Shaded = false, Font = Courier(), Position = new Vector3(0, 0.052f, -0.2f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) });
        var screen = new MeshInstance3D { Name = "TramScreen", Mesh = new BoxMesh { Size = new Vector3(1.24f, 0.01f, 0.5f) }, MaterialOverride = ScpcbD.Annex.AnnexMesh.Solid(new Color(0.03f, 0.06f, 0.04f), 0.3f, 0.1f), Position = new Vector3(0, 0.04f, 0) };   // its top 1 cm over the desk's (they shared a plane)
        face.AddChild(screen);
        hub.Buttons.Add((screen, null!));
    }

    static Font? _courier;
    static Font Courier()
    {
        if (_courier != null) return _courier;
        var fp = GamePaths.Resolve(@"GFX\font\cour\Courier New.ttf");
        if (System.IO.File.Exists(fp)) { var ff = new FontFile(); ff.LoadDynamicFont(fp); _courier = ff; }
        return _courier ??= ThemeDB.FallbackFont;
    }

    /// <summary>The station list for the console at <paramref name="h"/>.</summary>
    void OpenConsole(Hub h)
    {
        Sfx.Play3D(h.Hall, "SFX\\Interact\\Button.ogg", 4, 1f);
        if (!h.Powered) { Messages.Show("Nothing happens. The console is dead - the station has no power.", 210); return; }
        if (TramUi.Instance == null) return;
        var stops = new List<TramUi.Stop>();
        foreach (var o in _hubs.Where(o => Low(o) == Low(h)).OrderBy(o => o.P.Zone).ThenBy(o => o.Label))
        {
            string why = o == h ? "" : !Through(h, o) ? "LINE LOCKED" : !o.Powered ? "NO POWER" : "";
            bool lqz = o.P.Region >= 0 && o.P.Region < Facility.Layout.Regions.Count && Facility.Layout.Regions[o.P.Region].Kind == MapGenerator.KindLqz;
            stops.Add(new TramUi.Stop { Label = o.Label, Zone = ZoneName(o.P.Zone), ZoneIdx = o.P.Zone, Lqz = lqz, Here = o == h, Ok = o != h && why == "", Why = why, Key = o });
        }
        if (Low(h))
        {
            var off = Enumerable.Range(0, 3).Where(z => !LowSet(z)).Select(LineName).ToList();
            TramUi.Instance.Open("LOWER TRAM LINE", $"CURRENT STATION: {h.Label}.  " + (stops.Count < 2 ? "NO OTHER STATION ON THIS LINE." : off.Count == 0 ? "SELECT DESTINATION." : "LEVERS NOT SET: " + string.Join(", ", off) + " LOWER TRAM CONTROL."), stops, (a, b) => LowSet(a) && LowSet(b), k => Press(h, (Hub)k)); return;
        }
        string status = $"CURRENT STATION: {h.Label}.  " + (AllThrough ? "SELECT DESTINATION." : !HasControls ? "OTHER ZONES: ENABLE AT ELECTRICAL CENTER."
            : "LEVERS NOT SET: " + string.Join(", ", Enumerable.Range(0, 3).Where(z => !Lines[z]).Select(LineName)) + " TRAM CONTROL.");
        TramUi.Instance.Open("FACILITY TRAM LINE", status, stops, Through, k => Press(h, (Hub)k));
    }

    /// <summary>The tram control console in the Electrical Center: a cabinet with one lever and a status lamp, standing
    /// beside the room's own lever panel (room-frame offsets like FillRoom's, turned with the room).</summary>
    void BuildLineConsole()
    {
        var r = Facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == "room2ccont");
        if (r == null) return;
        const float RS = ScpcbD.Formats.RMesh.RoomScale;
        System.Numerics.Vector3 At(float x, float y, float z) => new System.Numerics.Vector3(r.X, r.Y, r.Z) + MapGenerator.RotY(new System.Numerics.Vector3(x, y, z), r.Angle);
        var baseB = At(LineConsole.X * RS, LineConsole.Y * RS, LineConsole.Z * RS);
        var cab = new Node3D { Name = "TramLineConsole", Position = Units.FromBlitz(baseB.X, baseB.Y, baseB.Z), Rotation = new Vector3(0, Mathf.DegToRad(r.Angle) + Mathf.DegToRad(LineConsoleYaw), 0) };
        Facility.AddChild(cab);
        _lineCab = cab;
        LineCabinet(cab, "TRAM LINE\nCONTROL", out _lineStatus, out var lv, Linked);
        _lineLever = lv;
    }

    /// <summary>A cabinet with one lever on its front (+z), a title and a status.</summary>
    void LineCabinet(Node3D cab, string title, out Label3D status, out LeverNode lv, bool on)
    {
        var steel = ScpcbD.Annex.AnnexMesh.Solid(new Color(0.36f, 0.38f, 0.36f), 0.6f, 0.4f);
        cab.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.7f, 1.25f, 0.45f) }, MaterialOverride = steel, Position = new Vector3(0, 0.625f, 0) });
        var body = new StaticBody3D();
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.7f, 1.25f, 0.45f) }, Position = new Vector3(0, 0.625f, 0) });
        cab.AddChild(body);
        cab.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.6f, 0.36f, 0.02f) }, MaterialOverride = ScpcbD.Annex.AnnexMesh.Solid(new Color(0.75f, 0.6f, 0.12f), 0.5f, 0.2f), Position = new Vector3(0, 1.05f, 0.235f) });
        cab.AddChild(new Label3D { Text = title, FontSize = 30, PixelSize = 0.0024f, Modulate = new Color(0.08f, 0.08f, 0.08f), OutlineSize = 0, Shaded = true, Position = new Vector3(0, 1.08f, 0.247f) });
        status = new Label3D { Text = "", FontSize = 24, PixelSize = 0.0022f, Modulate = new Color(1f, 0.3f, 0.2f), OutlineSize = 0, Shaded = false, Position = new Vector3(0, 0.62f, 0.231f) };
        cab.AddChild(status);
        lv = LeverNode.Create(System.Numerics.Vector3.Zero, LineLeverYaw, on ? 80 : -80);   // (yaw in the cabinet's frame)
        cab.AddChild(lv);
        lv.Position = new Vector3(0, 0.82f, 0.27f);
        Facility.Levers.Add(lv);
    }

    /// <summary>--lineprobe: what stands round the tram line console: is it in the control room, on its floor, in the
    /// clear, and can a player in front of it take the lever?</summary>
    int _probeT;
    void LineProbe()
    {
        if (_lineCab == null || ++_probeT < 60) return;
        if (_probeT == 60) { Player!.Teleport(_lineCab.ToGlobal(new Vector3(0, 0.1f, 1.1f)), _lineCab.GlobalRotation.Y); return; }
        if (_probeT < 200) { var to = _lineLever!.Handle.GlobalPosition - Player!.Camera.GlobalPosition; Player.SetPitch(Mathf.Atan2(to.Y, new Vector2(to.X, to.Z).Length())); return; }
        var r = Facility.Layout.Rooms.First(x => x.Template.Name == "room2ccont");
        var space = Facility.GetWorld3D().DirectSpaceState;
        var ex = new Godot.Collections.Array<Rid> { _lineCab.GetChildren().OfType<StaticBody3D>().First().GetRid() };
        GD.Print($"lineprobe: room angle {r.Angle}, console at {LineConsole}");
        var c = _lineCab.GlobalTransform;
        foreach (float y in new[] { 0.2f, 0.8f, 1.2f })
            GD.Print($"lineprobe console y {y}: " + string.Join(", ", new[] { ("front", Vector3.Back), ("back", Vector3.Forward), ("left", Vector3.Left), ("right", Vector3.Right) }.Select(d => { var o = c * new Vector3(0, y, 0); var h = space.Cast(ScpcbD.Core.Ray.Q(o, o + c.Basis * d.Item2 * 6, 1u, ex)); return $"{d.Item1} {(h.Count == 0 ? "open" : o.DistanceTo((Vector3)h["position"]).ToString("0.00"))}"; })));
        var dn = space.Cast(ScpcbD.Core.Ray.Q(c * new Vector3(0, 0.6f, 0), c * new Vector3(0, -3, 0), 1u, ex));
        GD.Print($"lineprobe: floor {(dn.Count == 0 ? "none" : (((Vector3)dn["position"]).Y - _lineCab.GlobalPosition.Y).ToString("0.000"))} m from its base; door levers at {string.Join(" ", Facility.Levers.Where(l => l != _lineLever && l.GlobalPosition.DistanceTo(_lineCab.GlobalPosition) < 14).Select(l => (_lineCab.ToLocal(l.GlobalPosition)).ToString("0.0")))}");
        GD.Print($"lineprobe: player at {_lineCab.ToLocal(Player!.GlobalPosition):0.00}, in room {Facility.RoomAt(Player.GlobalPosition)?.Template.Name}, lever in reach {Player.Act?.ClosestLever == _lineLever}");
        ScpcbD.Core.FastExit.Quit(GetTree());
    }

    /// <summary>Where the tram control console stands in room2ccont (room frame, RoomScale units) and which way it faces: upstairs in the
    /// control room (its floor is at 896), on the levers' own wall just past their panels (user 2026-12-22: it stood at y 0, in the
    /// corridor under the room).</summary>
    public static System.Numerics.Vector3 LineConsole = new(-256, 896, 800);
    public static float LineConsoleYaw = -90;
    /// <summary>The levers' Blitz yaws in their parents' frames: the power lever out of the east wall (facing -x), the
    /// line lever out of the cabinet's front (+z).</summary>
    public static float PowerLeverYaw = 90, LineLeverYaw = 180;

    void Apply(Hub h)
    {
        bool on = h.Power.On;
        if (on == h.Powered) return;
        h.Powered = on;
        foreach (var (l, c, e) in h.Lights)
        {
            if (!GodotObject.IsInstanceValid(l)) continue;
            l.LightColor = on ? c : new Color(0.8f, 0.12f, 0.08f);
            l.LightEnergy = on ? e : e * 0.22f;
        }
        // the power room's lamps and needles
        if (h.Hall.GetNodeOrNull<Node3D>(TramPower.OnName) is { } lit) lit.Visible = on;
        if (h.Hall.GetNodeOrNull<Node3D>(TramPower.OffName) is { } unlit) unlit.Visible = !on;
        foreach (var lb in h.CarBoards) lb.Text = BoardText(h);
        if (TramLog) GD.Print($"[tram] {h.Label} hub power {(on ? "on" : "off")}");
    }

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: trams)");
        if (Player == null) return;
        if (CmdArgs.All.Contains("--lineprobe")) LineProbe();
        float ft = (float)delta * 70f;
        bool wasLinked = Linked;
        if (_lineLever != null) Linked = _lineLever.On;
        if (Linked != wasLinked)
        {
            if (Linked) Messages.Show("Somewhere far off, a relay bank clatters over. The tram line is live.", 280);
            foreach (var h in _hubs) foreach (var lb in h.CarBoards) lb.Text = BoardText(h);
            if (TramLog) GD.Print($"[tram] line {(Linked ? "linked" : "locked")}");
        }
        if (_lineStatus != null) _lineStatus.Text = Linked ? "LINE ENABLED" : "LINE LOCKED OUT";
        if (_lineStatus != null) _lineStatus.Modulate = Linked ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.3f, 0.2f);
        ZoneLines(true);
        foreach (var h in _hubs)
        {
            bool all = AllOpen(h);
            Apply(h);
            h.Status.Text = !h.Powered ? "" : $"{h.Label}\n{LineText(h)}\nSELECT DESTINATION";
            h.Status.Modulate = all ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.65f, 0.2f);
        }
        if (_shots != null) { ShotsTick(); return; }
        if (LowTest) LowTestTick();
        if (_rideT >= 0) { Ride(ft); return; }
        bool down = Input.IsMouseButtonPressed(MouseButton.Left);
        bool click = down && !_clickWas && Input.MouseMode == Input.MouseModeEnum.Captured && Player.KillTimer >= 0 && Player.Playable;
        _clickWas = down;
        var cam = Player.Camera;
        foreach (var h in _hubs)
            foreach (var (b, dest) in h.Buttons)
            {
                var to = b.GlobalPosition - cam.GlobalPosition;
                if (to.Length() > 1.8f || to.Normalized().Dot(-cam.GlobalBasis.Z) < 0.85f) continue;
                if (Interaction != null) Interaction.EventHand = b;
                if (click) OpenConsole(h);
                return;
            }
    }

    void Press(Hub h, Hub? to)
    {
        Sfx.Play3D(h.Hall, "SFX\\Interact\\Button.ogg", 4, 1f);
        if (!h.Powered) { Messages.Show("Nothing happens. The console is dead - the station has no power.", 210); return; }
        if (to == null) { Messages.Show("\"DESTINATION NOT AVAILABLE.\"", 210); return; }
        // within a zone type the line runs from the start; between types it needs the Electrical Center's lever (user 2026-12-18)
        if (Low(h) != Low(to)) return;   // (two lines)
        if (!Through(h, to)) { Messages.Show($"\"{(Low(h) ? "LOWER " : "")}{ZoneName(to.P.Zone)} LINE LOCKED OUT. {Missing(h, to)}.\"", 300); if (TramLog) GD.Print($"[tram] refused {h.Label} -> {to.Label}: {Missing(h, to)}"); return; }
        // the far station must have its own power too (user 2026-12-18)
        if (!to.Powered) { Messages.Show($"\"{to.Label} STATION HAS NO POWER.\"", 240); return; }
        _from = h; _to = to; _rideT = 0; VisualStreamer.Expect("tram", to.W(TramHub.G(T.ArrivalAt)));
        Player.Playable = false;
        Sfx.Play2D(this, ScpcbD.Annex.AnnexMesh.AssetPath("tramride.wav"), 0.9f);
        if (TramLog) GD.Print($"[tram] ride {h.Label} -> {to.Label}");
    }

    /// <summary>Fade out (1 s), move the player and the party nearby, hold in the dark for the ride, fade in.</summary>
    void Ride(float ft)
    {
        _rideT += ft;
        const float Out = 70, Hold = 70 * 3.2f, In = 60;
        float a = _rideT < Out ? _rideT / Out : _rideT < Out + Hold ? 1 : 1 - (_rideT - Out - Hold) / In;
        if (_fade != null) _fade.Color = new Color(0, 0, 0, Mathf.Clamp(a, 0, 1));
        // moved well into the dark: the far station and what's round it are made ready first (it froze there, 2026-12-31)
        VisualStreamer.AheadMs = _rideT >= Out && _rideT < Out + Hold - 20 ? 5 : 1; const float Move = Out + 140;
        if (_rideT - ft < Move && _rideT >= Move && _from != null && _to != null)
        {
            var here = Player.GlobalPosition;
            var arrive = _to.W(TramHub.G(T.ArrivalAt));
            float yaw = _to.Hall.GlobalRotation.Y;   // facing the console and the track (the player's yaw 0 looks -z)
            Player.Teleport(arrive, yaw);
            int k = 0;
            foreach (var n in ScpcbD.World.Npcs.NpcHuman.Party.ToList())
            {
                if (n.GlobalPosition.DistanceTo(here) > 10) continue;
                k++;
                n.WarpTo(_to.W(TramHub.G(T.ArrivalAt) + new Vector3((k % 2 == 0 ? 1 : -1) * (0.9f + 0.5f * (k / 2)), 0, 1.2f + 0.4f * k)));
            }
            Messages.Show($"The car rolls into the {ZoneName(_to.P.Zone).ToLowerInvariant()} station ({_to.Label}{(_to.P.Region >= 0 && _to.P.Region < Facility.Layout.Regions.Count && Facility.Layout.Regions[_to.P.Region].Wings is { Count: > 0 } ws ? ": " + string.Join(" and ", ws.Select(w => w.Wing)) : "")}).", 240);
        }
        if (_rideT >= Out + Hold + In)
        {
            _rideT = -1; _from = _to = null; VisualStreamer.Expect("tram", null);
            if (_fade != null) _fade.Color = new Color(0, 0, 0, 0);
            Player.Playable = true;
        }
    }

    // ---------------------------------------------------------------- test views
    // --tramshots=DIR [--tramon] [--tramride]: the player's own camera put at set spots in every hub (canonical frame), a
    // screenshot each (HUD and all); --tramon throws every power lever and the line lever first; --tramride then rides
    // the first hub's tram to the second and shoots the arrival. Quits when done.
    // --trampower: the power rooms only, one hub per zone (a short run).
    static readonly string? ShotDir = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--tramshots="))?[12..];
    List<(int hub, Vector3 at, float yaw, float pitch, string name)>? _shots = ShotDir != null ? new() : null;
    int _shotI, _shotWait = 240;
    void ShotsTick()
    {
        if (_shots!.Count == 0)
        {
            if (CmdArgs.All.Contains("--tramon")) { foreach (var h in _hubs) h.Power.Pitch = 80; if (_lineLever != null) _lineLever.Pitch = 80; foreach (var zl in _lineLevers) if (zl != null) zl.Pitch = 80; }
            var views = new (Vector3 at, float yaw, float pitch, string n)[]
            {
                (new Vector3(0, 0, 10), 180, -8, "a_track"),       // from the north, looking south over the platform and the car
                (new Vector3(-10, 0, -2), 230, -12, "b_console"), // the console and the car's doors from the west
                (new Vector3(10, 0, 9), 45, -5, "c_power"),       // the power room's doorway (north-east)
                (new Vector3(14.6f, 0, 14.1f), 90, -12, "d_lever"), // in the power room, at the lever
                (new Vector3(0, 0, -6.6f), 0, -10, "e_north"),    // from the platform edge, looking north at the doors
                (new Vector3(0, 0, -7.6f), 180, -38, "f_panel"),  // down at the console's face
            };
            if (CmdArgs.All.Contains("--trampower"))
            {
                // the power rooms only: one hub per zone with its power on, then the first of them dark
                var pv = new (Vector3 at, float yaw, float pitch, string n)[]
                {
                    (new Vector3(9.6f, 0, 9.8f), 42, -2, "p1_outside"), (new Vector3(11.5f, 0, 14.6f), 90, -6, "p2_doorway"),
                    (new Vector3(14.3f, 0, 14.0f), 90, -8, "p3_lever"), (new Vector3(13.0f, 0, 13.6f), 105, -10, "p4_cubicle"),
                    (new Vector3(13.2f, 0, 13.7f), 52, -12, "p5_transformer"), (new Vector3(13.7f, 0, 15.2f), 185, -12, "p6_battery"),
                    (new Vector3(14.9f, 0, 14.2f), 275, -2, "p7_back"), (new Vector3(14.2f, 0, 13.4f), 60, 32, "p8_above"),
                    (new Vector3(14.85f, 0, 14.1f), 90, -22, "p9_close"), (new Vector3(13.3f, 0, 14.0f), 0, -6, "p9_fusebox"),
                };
                var picks = _hubs.GroupBy(h => h.P.Zone).Select(g => _hubs.IndexOf(g.First())).ToList();
                foreach (int i in picks) foreach (var v in pv) _shots.Add((i, v.at, v.yaw, v.pitch, $"hub{_hubs[i].Label}_{v.n}"));
                foreach (var v in pv.Where((_, k) => k < 3 || k == 6 || k == 8)) _shots.Add((picks[0], v.at, v.yaw, v.pitch, $"hub{_hubs[picks[0]].Label}_{v.n}_dark"));
                return;
            }
            int nh = CmdArgs.All.Contains("--lineonly") ? 0 : CmdArgs.All.Contains("--tramui") ? Mathf.Min(1, _hubs.Count) : _hubs.Count;   // --tramui: the first hub only, then its console's screen
            for (int i = 0; i < nh; i++) foreach (var v in views) _shots.Add((i, v.at, v.yaw, v.pitch, $"hub{_hubs[i].Label}_{v.n}"));
            for (int i = 0; i < nh; i++)
                for (int e = 0; e < 8; e++)
                {
                    if (_hubs[i].P.Edges[e] != 'H') continue;
                    int c = T.Canonical(e, _hubs[i].P.TrackSide);
                    var (at, inw) = T.CanonicalEdge(c);
                    var from = new Vector3(at.X + inw.X * 6.0f, 0, at.Y + inw.Y * 6.0f);
                    float vy = Mathf.RadToDeg(Mathf.Atan2(-inw.X, -inw.Y));
                    _shots.Add((i, from, vy, -4, $"hub{_hubs[i].Label}_vest{c}"));
                }
            // the plain doorways from inside, doors open (their halves slide into the wall blocks)
            for (int i = 0; i < nh; i++)
                for (int e = 0; e < 8; e++)
                {
                    if (_hubs[i].P.Edges[e] != 'D') continue;
                    int c = T.Canonical(e, _hubs[i].P.TrackSide);
                    var (at, inw) = T.CanonicalEdge(c);
                    var from = new Vector3(at.X + inw.X * 3.2f + inw.Y * 1.2f, 0, at.Y + inw.Y * 3.2f + inw.X * 1.2f);
                    float vy = Mathf.RadToDeg(Mathf.Atan2(-inw.X, -inw.Y)) + 18;
                    _shots.Add((i, from, vy, -2, $"hub{_hubs[i].Label}_door{c}"));
                }
            if (CmdArgs.All.Contains("--tramui")) foreach (var d in Facility.Doors) if (_hubs.Count > 0 && d.GlobalPosition.DistanceTo(_hubs[0].Hall.GlobalPosition) < 24) d.Open = true;
            if (CmdArgs.All.Contains("--tramopen")) foreach (var d in Facility.Doors) if (_hubs.Any(h => d.GlobalPosition.DistanceTo(h.Hall.GlobalPosition) < 24)) d.Open = true;   // every hub door open (the shutters)
            for (int z = CmdArgs.All.Contains("--lowonly") ? 3 : 0; z < 6; z++) if (_zoneCabs[z] != null) { _shots.Add((-2 - z, new Vector3(0, 0, 1.6f), 180, -15, $"control{z}_lever")); _shots.Add((-2 - z, new Vector3(2.5f, 0, 3.4f), 215, -4, $"control{z}_bay")); _shots.Add((-2 - z, new Vector3(-3.5f, 0, 1.2f), 45, -4, $"control{z}_racks")); }
            if (_lineCab != null) { _shots.Add((-1, new Vector3(0, 0, 1.5f), 180, -15, "line_console")); _shots.Add((-1, new Vector3(1.2f, 0, 3.0f), 200, -5, "line_room")); }
            if (TramLog) foreach (var h in _hubs)
            {
                GD.Print($"[tram] {h.P}; hall at {h.Hall.GlobalPosition}, rot {Mathf.RadToDeg(h.Hall.GlobalRotation.Y):0}");
                foreach (var r in h.P.Rooms) GD.Print($"[tram]   cell {r.Template.Name} blitz ({r.X:0},{r.Y:0},{r.Z:0}); RoomAt(centre)={Facility.RoomAt(h.W(Vector3.Zero))?.Template.Name}");
                foreach (var r in h.P.Rooms) foreach (var o in Facility.Layout.Rooms)
                    if (!h.P.Rooms.Contains(o) && Mathf.Abs(o.X - r.X) <= 4 && Mathf.Abs(o.Z - r.Z) <= 4) GD.Print($"[tram]   SHARES {r.Template.Name}: {o.Template.Name} at ({o.X:0},{o.Y:0},{o.Z:0}) region {o.Region}");
            }
        }
        if (_shotI >= _shots.Count)
        {
            if (CmdArgs.All.Contains("--tramride") && _hubs.Count > 1 && _rideT < 0 && _shotWait > -1000)
            {
                Player.Teleport(_hubs[0].W(TramHub.G(T.ArrivalAt)), _hubs[0].Hall.GlobalRotation.Y);
                Press(_hubs[0], _hubs[1]); _shotWait = -1000;
            }
            if (_rideT >= 0) { Ride(1.2f); return; }
            if (_shotWait == -1000) { _shotWait = -1001; _shotFrames = 60; }
            if (_shotWait == -1001 && --_shotFrames <= 0) { GetViewport().GetTexture().GetImage().SavePng($"{ShotDir}/ride_arrival.png"); GD.Print($"[tram] arrived at {Player.GlobalPosition}"); GetTree().Quit(); }
            if (CmdArgs.All.Contains("--tramui") && _hubs.Count > 0 && _shotWait > -1000) { _shotWait = -2000; OpenConsole(_hubs[0]); TramUi.ShotPath = $"{ShotDir}/console_ui.png"; return; }
            if (_shotWait > -1000) GetTree().Quit();
            return;
        }
        var s = _shots[_shotI];
        Node3D frame = s.hub >= 0 ? _hubs[s.hub].Hall : s.hub <= -2 ? _zoneCabs[-2 - s.hub]! : _lineCab!;
        if (_shotWait == 240 || _shotWait == 60)
        {
            if (s.name.EndsWith("_dark")) _hubs[s.hub].Power.Pitch = -80;
            Player.Teleport(frame.ToGlobal(s.at), frame.GlobalRotation.Y + Mathf.DegToRad(s.yaw) + Mathf.Pi);   // (view yaws: 0 looks +z)
            Player.SetPitch(Mathf.DegToRad(s.pitch));
        }
        if (--_shotWait > 0) return;
        GetViewport().GetTexture().GetImage().SavePng($"{ShotDir}/{s.name}.png");
        _shotI++; _shotWait = 60;
    }
    int _shotFrames;

    // --lowtramtest (headless): the lower line with its levers down, one up, all up; the two lines never meet; then a ride
    static readonly bool LowTest = CmdArgs.All.Contains("--lowtramtest"); int _lowT;
    void LowTestTick()
    {
        _lowT++; var low = _hubs.Where(Low).ToList(); var up = _hubs.Where(h => !Low(h)).ToList();
        string Pairs() => string.Join(" ", low.SelectMany((a, i) => low.Skip(i + 1).Select(b => $"{a.Label}~{b.Label}:{(Through(a, b) ? "open" : "shut")}")));
        void Pull(int z, bool on) { if (_lineLevers[z] is { } l) { l.Pitch = on ? 80 : -80; l.Refresh(); } }
        if (_lowT == 60) { for (int z = 0; z < 6; z++) Pull(z, false); GD.Print($"[lowtram] stations up {string.Join(",", up.Select(h => h.Label))} low {string.Join(",", low.Select(h => h.Label))}; levers {string.Join(",", _lineLevers.Select(l => l == null ? "-" : "y"))}; mixed pairs open {up.Sum(a => low.Count(b => Through(a, b)))}"); }
        if (_lowT == 70) { GD.Print($"[lowtram] all down: {Pairs()}"); for (int z = 0; z < 3; z++) Pull(z, true); }
        if (_lowT == 80) { GD.Print($"[lowtram] upper levers up: {Pairs()}; upper all {AllThrough}"); if (low.Count > 0) Pull(3 + low[0].P.Zone, true); }
        if (_lowT == 90) { GD.Print($"[lowtram] {LineName(low.Count > 0 ? low[0].P.Zone : 0)} lower up: {Pairs()}"); for (int z = 3; z < 6; z++) Pull(z, true); foreach (var h in low) h.Power.Pitch = 80; }
        if (_lowT == 100) { GD.Print($"[lowtram] all up: {Pairs()}; board \"{(low.Count > 0 ? LineText(low[0]) : "")}\"; mixed pairs open {up.Sum(a => low.Count(b => Through(a, b)))}"); if (low.Count < 2) { FastExit.Quit(GetTree()); return; } Player.Teleport(low[0].W(TramHub.G(T.ArrivalAt)), 0); Press(low[0], low[^1]); }
        if (_lowT > 100 && _rideT < 0 || _lowT > 2500) { GD.Print($"[lowtram] rode to {Player.GlobalPosition:0}, {Player.GlobalPosition.DistanceTo(low[^1].W(TramHub.G(T.ArrivalAt))):0.0} m from {low[^1].Label}'s platform; saved {Save()}"); FastExit.Quit(GetTree()); }
    }

    // ---------------------------------------------------------------- save

    public static string Save()
    {
        var parts = new List<string> { Linked ? "1" : "0" };
        for (int z = 0; z < 6; z++) parts.Add($"L{z}:{(Lines[z] ? 1 : 0)}");
        if (Current != null) foreach (var h in Current._hubs) parts.Add($"{h.Key}:{(h.Power.On ? 1 : 0)}");
        return string.Join("|", parts);
    }

    public static void Load(string s)
    {
        var parts = s.Split('|');
        Linked = parts.Length > 0 && parts[0] == "1";
        SavedPower = new();
        for (int z = 0; z < 6; z++) Lines[z] = parts.Contains($"L{z}:1");
        foreach (var p in parts.Skip(1)) { var kv = p.Split(':'); if (kv.Length == 2 && int.TryParse(kv[0], out int z)) SavedPower[z] = kv[1] == "1"; }
        // the network is built before the save is applied (GameRoot adds it with the map), so its levers were made
        // from the old state: set them now, or every station loads dark and the line relocks (user 2026-12-18)
        if (Current is { } net)
        {
            foreach (var h in net._hubs)
            {
                bool on = SavedPower.TryGetValue(h.Key, out var sp) && sp;
                h.Power.Pitch = on ? 80 : -80;
                h.Power.Refresh();
                net.Apply(h);
            }
            if (net._lineLever != null) { net._lineLever.Pitch = Linked ? 80 : -80; net._lineLever.Refresh(); }
            for (int z = 0; z < 6; z++) if (net._lineLevers[z] is { } zl) { zl.Pitch = Lines[z] ? 80 : -80; zl.Refresh(); }
            net._lampsWas = -1; net.ZoneLines(false);
            foreach (var h in net._hubs) foreach (var lb in h.CarBoards) lb.Text = net.BoardText(h);   // the line text too (Apply only redraws on a power change)
            if (TramLog) GD.Print($"[tram] loaded: {string.Join(", ", net._hubs.Select(x => $"{x.Label} {(x.Powered ? "on" : "off")}"))}; line {(Linked ? "linked" : "locked")}");
        }
    }

    /// <summary>A new game: line locked, every hub dark.</summary>
    public static void Reset() { Linked = false; SavedPower = null; System.Array.Clear(Lines); }
}
