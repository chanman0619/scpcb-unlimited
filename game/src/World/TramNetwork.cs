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
/// sound, and the far platform. The far hub needn't be powered (the line feeds the car); the near one must.
/// State (the power levers, the line) is saved with the game.
/// </summary>
public partial class TramNetwork : Node
{
    public Facility Facility = null!;
    public ScpcbD.Player.PlayerController Player = null!;
    public ScpcbD.Player.Interaction? Interaction;

    /// <summary>The line is enabled (the Electrical Center's tram lever pulled). Saved.</summary>
    public static bool Linked;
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
        public readonly List<(Node3D node, int zone)> Buttons = new();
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
            var hub = new Hub { P = h, Hall = hall };
            foreach (var l in hall.FindChildren("Omni*", "OmniLight3D", true, false).Cast<OmniLight3D>()) hub.Lights.Add((l, l.LightColor, l.LightEnergy));
            foreach (var lb in hall.FindChildren("*", "Label3D", true, false).Cast<Label3D>()) if (lb.Text == "NOT IN SERVICE") hub.CarBoards.Add(lb);
            BuildConsole(hub);
            // the power lever, on the power room's east wall (down = off)
            bool on = SavedPower != null && SavedPower.TryGetValue(h.Zone, out var sp) && sp;
            var lv = LeverNode.Create(System.Numerics.Vector3.Zero, PowerLeverYaw, on ? 80 : -80);   // (yaw in the hall's frame)
            hall.AddChild(lv);
            lv.Position = TramHub.G(T.PowerLeverAt);
            Facility.Levers.Add(lv);
            hub.Power = lv;
            hub.Powered = !lv.On;   // forces the first Apply
            _hubs.Add(hub);
            Apply(hub);
        }
        BuildLineConsole();
        _fade = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore, AnchorRight = 1, AnchorBottom = 1 };
        var layer = new CanvasLayer { Layer = 40 };
        AddChild(layer); layer.AddChild(_fade);
        if (TramLog) GD.Print($"[tram] {_hubs.Count} hubs: {string.Join(", ", _hubs.Select(x => $"{T.ZoneLabel(x.P.Zone)} {(x.Powered ? "on" : "off")}"))}; line {(Linked ? "linked" : "locked")}; lever {(_lineLever != null ? "placed" : "NO room2ccont")}");
    }

    public override void _ExitTree() { if (Current == this) Current = null; }

    /// <summary>The boarding console's face: a status screen and a button for every other hub.</summary>
    void BuildConsole(Hub hub)
    {
        // the sloped desk on the cabinet, rising away from the platform (the player stands north of it, +z)
        var face = new Node3D { Name = "TramConsole", Position = TramHub.G(T.ConsoleAt) + new Vector3(0, 1.17f, 0.02f), Rotation = new Vector3(0.5f, 0, 0) };
        hub.Hall.AddChild(face);
        face.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.36f, 0.06f, 0.62f) }, MaterialOverride = ScpcbD.Annex.AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.6f, 0.4f), Position = new Vector3(0, 0.005f, 0) });
        hub.Status = new Label3D { Text = "", FontSize = 40, PixelSize = 0.0022f, Modulate = new Color(0.4f, 1f, 0.5f), OutlineSize = 0, Shaded = false, Position = new Vector3(0, 0.037f, 0.2f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) };
        face.AddChild(hub.Status);
        face.AddChild(new Label3D { Text = "FACILITY TRAM LINE", FontSize = 34, PixelSize = 0.0022f, Modulate = new Color(0.85f, 0.85f, 0.8f), OutlineSize = 0, Shaded = false, Position = new Vector3(0, 0.037f, 0.05f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) });
        var others = Facility.Layout.TramHubs.Select(h => h.Zone).Where(z => z != hub.P.Zone).Distinct().OrderBy(z => z).ToList();
        for (int i = 0; i < others.Count; i++)
        {
            float x = (i - (others.Count - 1) / 2f) * 0.5f;
            var b = new MeshInstance3D { Name = $"TramButton{others[i]}", Mesh = new BoxMesh { Size = new Vector3(0.36f, 0.03f, 0.12f) },
                MaterialOverride = ScpcbD.Annex.AnnexMesh.Solid(new Color(0.75f, 0.12f, 0.1f), 0.4f, 0.1f), Position = new Vector3(x, 0.05f, -0.15f) };
            face.AddChild(b);
            b.AddChild(new Label3D { Text = "TO " + ZoneName(others[i]), FontSize = 22, PixelSize = 0.0018f, Modulate = Colors.White, OutlineSize = 0, Shaded = false, Position = new Vector3(0, 0.0165f, 0), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) });
            hub.Buttons.Add((b, others[i]));
        }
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
        var steel = ScpcbD.Annex.AnnexMesh.Solid(new Color(0.36f, 0.38f, 0.36f), 0.6f, 0.4f);
        cab.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.7f, 1.25f, 0.45f) }, MaterialOverride = steel, Position = new Vector3(0, 0.625f, 0) });
        var body = new StaticBody3D();
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.7f, 1.25f, 0.45f) }, Position = new Vector3(0, 0.625f, 0) });
        cab.AddChild(body);
        cab.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.6f, 0.36f, 0.02f) }, MaterialOverride = ScpcbD.Annex.AnnexMesh.Solid(new Color(0.75f, 0.6f, 0.12f), 0.5f, 0.2f), Position = new Vector3(0, 1.05f, 0.235f) });
        cab.AddChild(new Label3D { Text = "TRAM LINE\nCONTROL", FontSize = 30, PixelSize = 0.0024f, Modulate = new Color(0.08f, 0.08f, 0.08f), OutlineSize = 0, Shaded = true, Position = new Vector3(0, 1.08f, 0.247f) });
        _lineStatus = new Label3D { Text = "", FontSize = 24, PixelSize = 0.0022f, Modulate = new Color(1f, 0.3f, 0.2f), OutlineSize = 0, Shaded = false, Position = new Vector3(0, 0.62f, 0.231f) };
        cab.AddChild(_lineStatus);
        var lv = LeverNode.Create(System.Numerics.Vector3.Zero, LineLeverYaw, Linked ? 80 : -80);   // (yaw in the cabinet's frame)
        cab.AddChild(lv);
        lv.Position = new Vector3(0, 0.82f, 0.27f);
        Facility.Levers.Add(lv);
        _lineLever = lv;
    }

    /// <summary>Where the tram control console stands in room2ccont (room frame, RoomScale units) and which way it faces.</summary>
    public static System.Numerics.Vector3 LineConsole = new(-240, 0, 300);
    public static float LineConsoleYaw = 90;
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
        foreach (var lb in h.CarBoards) lb.Text = on ? (Linked ? "LINE OPEN" : "LINE LOCKED") : "NOT IN SERVICE";
        if (TramLog) GD.Print($"[tram] {T.ZoneLabel(h.P.Zone)} hub power {(on ? "on" : "off")}");
    }

    public override void _Process(double delta)
    {
        if (Player == null) return;
        float ft = (float)delta * 70f;
        bool wasLinked = Linked;
        if (_lineLever != null) Linked = _lineLever.On;
        if (Linked != wasLinked)
        {
            if (Linked) Messages.Show("Somewhere far off, a relay bank clatters over. The tram line is live.", 280);
            foreach (var h in _hubs) foreach (var lb in h.CarBoards) lb.Text = h.Powered ? (Linked ? "LINE OPEN" : "LINE LOCKED") : "NOT IN SERVICE";
            if (TramLog) GD.Print($"[tram] line {(Linked ? "linked" : "locked")}");
        }
        if (_lineStatus != null) _lineStatus.Text = Linked ? "LINE ENABLED" : "LINE LOCKED OUT";
        if (_lineStatus != null) _lineStatus.Modulate = Linked ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.3f, 0.2f);
        foreach (var h in _hubs)
        {
            Apply(h);
            h.Status.Text = !h.Powered ? "" : !Linked ? "LINE LOCKED OUT\nENABLE AT ELECTRICAL CENTER" : "READY - SELECT DESTINATION";
            h.Status.Modulate = Linked ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.65f, 0.2f);
        }
        if (_shots != null) { ShotsTick(); return; }
        if (_rideT >= 0) { Ride(ft); return; }
        bool down = Input.IsMouseButtonPressed(MouseButton.Left);
        bool click = down && !_clickWas && Input.MouseMode == Input.MouseModeEnum.Captured && Player.KillTimer >= 0 && Player.Playable;
        _clickWas = down;
        var cam = Player.Camera;
        foreach (var h in _hubs)
            foreach (var (b, zone) in h.Buttons)
            {
                var to = b.GlobalPosition - cam.GlobalPosition;
                if (to.Length() > 1.6f || to.Normalized().Dot(-cam.GlobalBasis.Z) < 0.93f) continue;
                if (Interaction != null) Interaction.EventHand = b;
                if (click) Press(h, zone);
                return;
            }
    }

    void Press(Hub h, int zone)
    {
        Sfx.Play3D(h.Hall, "SFX\\Interact\\Button.ogg", 4, 1f);
        if (!h.Powered) { Messages.Show("Nothing happens. The console is dead - the station has no power.", 210); return; }
        if (!Linked) { Messages.Show("\"LINE LOCKED OUT. ENABLE AT ELECTRICAL CENTER.\"", 240); return; }
        var to = _hubs.FirstOrDefault(x => x.P.Zone == zone);
        if (to == null) { Messages.Show("\"DESTINATION NOT AVAILABLE.\"", 210); return; }
        _from = h; _to = to; _rideT = 0;
        Player.Playable = false;
        Sfx.Play2D(this, ScpcbD.Annex.AnnexMesh.AssetPath("tramride.wav"), 0.9f);
        if (TramLog) GD.Print($"[tram] ride {T.ZoneLabel(h.P.Zone)} -> {T.ZoneLabel(zone)}");
    }

    /// <summary>Fade out (1 s), move the player and the party nearby, hold in the dark for the ride, fade in.</summary>
    void Ride(float ft)
    {
        _rideT += ft;
        const float Out = 70, Hold = 70 * 3.2f, In = 60;
        float a = _rideT < Out ? _rideT / Out : _rideT < Out + Hold ? 1 : 1 - (_rideT - Out - Hold) / In;
        if (_fade != null) _fade.Color = new Color(0, 0, 0, Mathf.Clamp(a, 0, 1));
        if (_rideT - ft < Out && _rideT >= Out && _from != null && _to != null)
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
            Messages.Show($"The car rolls into the {ZoneName(_to.P.Zone).ToLowerInvariant()} station.", 240);
        }
        if (_rideT >= Out + Hold + In)
        {
            _rideT = -1; _from = _to = null;
            if (_fade != null) _fade.Color = new Color(0, 0, 0, 0);
            Player.Playable = true;
        }
    }

    // ---------------------------------------------------------------- test views
    // --tramshots=DIR [--tramon] [--tramride]: the player's own camera put at set spots in every hub (canonical frame), a
    // screenshot each (HUD and all); --tramon throws every power lever and the line lever first; --tramride then rides
    // the first hub's tram to the second and shoots the arrival. Quits when done.
    static readonly string? ShotDir = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--tramshots="))?[12..];
    List<(int hub, Vector3 at, float yaw, float pitch, string name)>? _shots = ShotDir != null ? new() : null;
    int _shotI, _shotWait = 240;
    void ShotsTick()
    {
        if (_shots!.Count == 0)
        {
            if (CmdArgs.All.Contains("--tramon")) { foreach (var h in _hubs) h.Power.Pitch = 80; if (_lineLever != null) _lineLever.Pitch = 80; }
            var views = new (Vector3 at, float yaw, float pitch, string n)[]
            {
                (new Vector3(0, 0, 10), 180, -8, "a_track"),       // from the north, looking south over the platform and the car
                (new Vector3(-10, 0, -2), 230, -12, "b_console"), // the console and the car's doors from the west
                (new Vector3(10, 0, 9), 45, -5, "c_power"),       // the power room's doorway (north-east)
                (new Vector3(14.6f, 0, 14.1f), 90, -12, "d_lever"), // in the power room, at the lever
                (new Vector3(0, 0, -6.6f), 0, -10, "e_north"),    // from the platform edge, looking north at the doors
                (new Vector3(0, 0, -7.6f), 180, -38, "f_panel"),  // down at the console's face
            };
            for (int i = 0; i < _hubs.Count; i++) foreach (var v in views) _shots.Add((i, v.at, v.yaw, v.pitch, $"hub{T.ZoneLabel(_hubs[i].P.Zone)}_{v.n}"));
            for (int i = 0; i < _hubs.Count; i++)
                for (int e = 0; e < 8; e++)
                {
                    if (_hubs[i].P.Edges[e] != 'H') continue;
                    int c = T.Canonical(e, _hubs[i].P.TrackSide);
                    var (at, inw) = T.CanonicalEdge(c);
                    var from = new Vector3(at.X + inw.X * 6.0f, 0, at.Y + inw.Y * 6.0f);
                    float vy = Mathf.RadToDeg(Mathf.Atan2(-inw.X, -inw.Y));
                    _shots.Add((i, from, vy, -4, $"hub{T.ZoneLabel(_hubs[i].P.Zone)}_vest{c}"));
                }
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
                Press(_hubs[0], _hubs[1].P.Zone); _shotWait = -1000;
            }
            if (_rideT >= 0) { Ride(1.2f); return; }
            if (_shotWait == -1000) { _shotWait = -1001; _shotFrames = 60; }
            if (_shotWait == -1001 && --_shotFrames <= 0) { GetViewport().GetTexture().GetImage().SavePng($"{ShotDir}/ride_arrival.png"); GD.Print($"[tram] arrived at {Player.GlobalPosition}"); GetTree().Quit(); }
            if (_shotWait > -1000) GetTree().Quit();
            return;
        }
        var s = _shots[_shotI];
        Node3D frame = s.hub >= 0 ? _hubs[s.hub].Hall : _lineCab!;
        if (_shotWait == 240 || _shotWait == 60)
        {
            Player.Teleport(frame.ToGlobal(s.at), frame.GlobalRotation.Y + Mathf.DegToRad(s.yaw) + Mathf.Pi);   // (view yaws: 0 looks +z)
            Player.SetPitch(Mathf.DegToRad(s.pitch));
        }
        if (--_shotWait > 0) return;
        GetViewport().GetTexture().GetImage().SavePng($"{ShotDir}/{s.name}.png");
        _shotI++; _shotWait = 60;
    }
    int _shotFrames;

    // ---------------------------------------------------------------- save

    public static string Save()
    {
        var parts = new List<string> { Linked ? "1" : "0" };
        if (Current != null) foreach (var h in Current._hubs) parts.Add($"{h.P.Zone}:{(h.Power.On ? 1 : 0)}");
        return string.Join("|", parts);
    }

    public static void Load(string s)
    {
        var parts = s.Split('|');
        Linked = parts.Length > 0 && parts[0] == "1";
        SavedPower = new();
        foreach (var p in parts.Skip(1)) { var kv = p.Split(':'); if (kv.Length == 2 && int.TryParse(kv[0], out int z)) SavedPower[z] = kv[1] == "1"; }
    }

    /// <summary>A new game: line locked, every hub dark.</summary>
    public static void Reset() { Linked = false; SavedPower = null; }
}
