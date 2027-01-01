using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game.Events;

/// <summary>
/// UpdateEvents (UpdateEvents.bb): runs every assigned event each tick. Ported so far:
/// lockroom173, room2doors173, testroom173, room2offices3 and room2tesla (player part).
/// Unported events stay assigned (so seeds keep CB's assignment) but do nothing yet.
/// </summary>
public partial class EventSystem : Node3D
{
    public Facility Facility = null!;
    /// <summary>The player the running event is about (co-op: the one in or nearest its room; Players.For).</summary>
    public PlayerController Player { get => Players.Focus ?? _player; set => _player = value; }
    PlayerController _player = null!;
    public Npc173? Scp173;
    public Npc106? Scp106;
    public AudioDirector? Audio;
    /// <summary>Curr096: created by the first event that needs it.</summary>
    public Npc096? Scp096;

    /// <summary>r\NPC[] of each event's room.</summary>
    readonly Dictionary<EventInstance, NpcHuman?[]> _npcs = new();
    NpcHuman?[] Npcs(EventInstance e) { if (!_npcs.TryGetValue(e, out var a)) _npcs[e] = a = new NpcHuman?[4]; return a; }

    internal NpcHuman SpawnHuman(NpcHuman.Kind kind, Vector3 b)
    {
        var n = new NpcHuman { Type = kind, Name = kind.ToString(), Player = Player, Facility = Facility, ProcessMode = ProcessModeEnum.Pausable };
        GetParent().AddChild(n);
        n.PlaceAt(b);
        return n;
    }

    /// <summary>Set a human straight down onto the floor below it (what CB's gravity does once the player is near).</summary>
    void SnapToFloor(NpcHuman h)
    {
        var b = h.B;
        var down = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(Units.FromBlitz(b.X, b.Y, b.Z), Units.FromBlitz(b.X, b.Y - 4, b.Z), 1));
        if (down.Count > 0) h.PlaceAt(b with { Y = ((Vector3)down["position"]).Y / K + (h.Type == NpcHuman.Kind.Guard ? 0.2f : 0.32f) });
    }

    Vector3 Obj(EventInstance e, int i) { var o = e.Room.Objects[i]; return new Vector3(o.X, o.Y, o.Z); }

    public Npc096 Spawn096(Vector3 b)
    {
        if (Scp096 == null)
        {
            Scp096 = new Npc096 { Name = "SCP-096", Player = Player, Facility = Facility, ProcessMode = ProcessModeEnum.Pausable };
            GetParent().AddChild(Scp096);
        }
        Scp096.PlaceAt(b);
        return Scp096;
    }

    readonly List<EventInstance> _events = new();
    public int CountFor(ScpcbD.Sim.Map.RoomInstance r) => _events.Count(x => x.Room == r);
    public EventInstance? Find(string name) => _events.Find(x => x.Name == name);
    public EventInstance? Find(string name, ScpcbD.Sim.Map.RoomInstance room) => _events.Find(x => x.Name == name && x.Room == room);
    readonly Dictionary<EventInstance, Node3D> _visuals = new();
    public RoomInstance? PlayerRoom { get => Facility.PlayerRoom; private set => Facility.PlayerRoom = value; }
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b = 0) => a + (float)Rng.NextDouble() * (b - a);
    const float RS = 8f / 2048f, K = Units.BlitzToMeters;

    public static readonly bool Profile = ScpcbD.Core.Prof.On;
    public static readonly Dictionary<string, double> ProfileTimes = new();
    public static bool DebugTesla = ScpcbD.Core.CmdArgs.All.Any(a => a == "--tesla" || a.StartsWith("--tesla="));
    public static readonly HashSet<string> Ported = new() { "lockroom173", "room2doors173", "testroom173", "room2offices3", "room2tesla", "pocketdimension", "lockroom096", "096spawn", "room1archive", "room2trick", "682roar", "room3door", "room2poffices2", "room2pit", "room2pit106", "room2closets", "room2elevator", "room2elevator2", "room3tunnel", "toiletguard", "buttghost", "room2servers", "alarm", "checkpoint", "room2fan", "room2offices2", "008", "room049", "room2nuke", "room3storage", "room2sl", "room2ccont", "room079", "exit1", "gateaentrance", "gatea", "room106", "914", "room012", "room205", "pj", "room2cafeteria", "1048a", "medibay", "room1162", "room_gw", "room966", "room035", "room2offices035", "room1123", "coffin", "coffin106", "room2storage", "room860", "room1lifts", "room2tunnel", "dimension1499", "173", "room3pitduck", "room3pit1048", "room3servers", "room4", "tunnel2smoke", "tunnel2", "tunnel106", "106victim", "106sinkhole", "endroom106", "room2pipes106", "testroom", "room4tunnels", "room2gw_b", "room2scps2", "room2shaft" };

    /// <summary>The live event system (NPCs work the facility's controls through it).</summary>
    public static EventSystem? Current;

    public override void _Ready()
    {
        Current = this;
        TeslaGates.Clear();
        Sinkholes.Clear();
        _events.AddRange(Facility.Init.Events);
        InitZoneProps();
        EventPropSync.CaptureInit(this);   // co-op: the props both machines have built (only their changes go to joiners)
        ScpcbD.Player.Inventory.Touch1123 = Touch1123;
        ScpcbD.Player.Inventory.Toggle1499 = Toggle1499;
        ScpcbD.Player.Inventory.Ring513 = () => { if (Npc5131.Current == null) SpawnNpc<Npc5131>(Vector3.Zero, "SCP-513-1"); };
        Announcements.Parent = this;
        if (ScpcbD.Core.CmdArgs.All.Contains("--logevents"))
            foreach (var e in _events) GD.Print($"event {e.Name} @ {e.Room.Template.Name}#{e.Room.Index} ({e.Room.X:0},{e.Room.Z:0})");
        if (ScpcbD.Core.CmdArgs.All.Contains("--tesla"))
            foreach (var e in _events) if (e.Name == "room2tesla") GD.Print($"event {e}: objects {e.Room.Objects.Count} obj2 {(e.Room.Objects.TryGetValue(2, out var o) ? o.ToString() : "-")}");
            foreach (var r in Facility.Layout.Rooms) if (r.Template.Name.StartsWith("room2tesla")) GD.Print($"tesla room {r.Template.Name}#{r.Index} ({r.GridX},{r.GridY}): events [{string.Join(",", _events.Where(x => x.Room == r).Select(x => x.Name))}]");
    }

    Vector3 PB => B(Player.GlobalPosition);
    static readonly List<PlayerController> _solo = new();
    static List<PlayerController> _soloList(PlayerController p) { _solo.Clear(); if (p != null) _solo.Add(p); return _solo; }
    static Vector3 B(Vector3 g) => new(g.X / K, g.Y / K, -g.Z / K);
    static Vector3 G(System.Numerics.Vector3 b) => new(b.X * K, b.Y * K, -b.Z * K);

    /// <summary>r\dist: the larger of the x and z distances from the player to the room centre.</summary>
    // asked by a hundred events a tick: the player's place once a tick (perf 2026-12-24)
    ulong _distF = ulong.MaxValue; PlayerController? _distP; Vector3 _distB;
    float Dist(RoomInstance r) { ulong f = ScpcbD.Core.Tick.Frame; if (f != _distF || _distP != Player) { _distF = f; _distP = Player; _distB = PB; } var p = _distB; return Mathf.Max(Mathf.Abs(p.X - r.X), Mathf.Abs(p.Z - r.Z)); }

    float Dist2D(Vector3 b, System.Numerics.Vector3 o) => new Vector2(b.X - o.X, b.Z - o.Z).Length();

    bool InView(Vector3 godot) => Player.Camera.IsPositionInFrustum(godot);

    // ---- co-op: who an event is about, and what everyone in its room feels
    readonly Dictionary<EventInstance, PlayerController> _eventOwner = new();
    readonly List<PlayerController> _inEventRoom = new();
    static readonly bool EventLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--mpeventlog") >= 0;

    /// <summary>The player an event acts on (null alone: the local player). Not started yet, it takes each living
    /// player in its room in turn, so any of them can set it off; started, it stays with that player while they're
    /// alive and in the room (a sequence doesn't jump between people half-way), else the one in or nearest its room.</summary>
    PlayerController? EventFocus(EventInstance e)
    {
        if (!Players.Multi) return null;
        // the intro is the host's (co-op intro: the others follow from cells of their own, EventSystem.IntroCoop)
        if (e.Name == "173" && Players.Local is { } host && Players.Usable(host, false)) return IntroSubject(e, host);
        _inEventRoom.Clear();
        foreach (var p in Players.All) if (p.Room == e.Room && Players.Usable(p, true)) _inEventRoom.Add(p);
        // a place on another level (SCP-939's storage area, the maintenance tunnels, SCP-049's): whoever is down there
        // comes before anyone upstairs. With the event about a teammate still up in the room, SCP-939 stood parked, the
        // levers and the far door did nothing, and SCP-049's tunnels never woke up (player report 2026-12-22)
        if (e.Name is "room3storage" or "room2tunnel" or "room049")
        {
            var below = _eventOwner.TryGetValue(e, out var was) && Players.Usable(was, true) && OnOtherLevel(e, was) ? was : null;
            if (below == null) foreach (var p in Players.All) if (Players.Usable(p, true) && OnOtherLevel(e, p)) { below = p; break; }
            if (below != null) { _eventOwner[e] = below; return below; }
        }
        bool started = e.State != 0 || e.State2 != 0 || e.State3 != 0;
        if (_eventOwner.TryGetValue(e, out var o) && Players.Usable(o, true) && (o.Room == e.Room || _inEventRoom.Count == 0) && (started || _inEventRoom.Count <= 1))
            return o;
        var pick = _inEventRoom.Count > 1 && !started ? _inEventRoom[(int)(Engine.GetPhysicsFrames() % (ulong)_inEventRoom.Count)]
            : _inEventRoom.Count > 0 ? _inEventRoom[0] : Players.For(e.Room);
        if (pick != null)
        {
            if (EventLog && started && _eventOwner.GetValueOrDefault(e) != pick) GD.Print($"[mpevent] {e} now about player {pick.Slot}");
            _eventOwner[e] = pick;
        }
        return pick;
    }

    /// <summary>The player is on the event's other level: down in (or up in) the place its elevators lead to.</summary>
    bool OnOtherLevel(EventInstance e, PlayerController p)
    {
        var b = B(p.GlobalPosition);
        return e.Name switch
        {
            "room3storage" => InStorageArea(e.Room, b),
            "room2tunnel" => InTunnels(e, b + new Vector3(0, 0.3f, 0)),
            "room049" => p.Room == e.Room && b.Y + 0.3f <= -2848 * RS,
            _ => false,
        };
    }

    /// <summary>What an event did to its player's senses this tick (a shake, the lights flickering, a blackout shutting
    /// their eyes) happens to everyone alive in that room too (co-op: room2closets' blackout blinded one player and
    /// left 173 watched by the other).</summary>
    void ShareRoomEffects(EventInstance e, PlayerController fx, float shake, float blink, float eyes)
    {
        bool sh = fx.CameraShake != shake, lb = fx.LightBlink != blink, ey = fx.BlinkTimer != eyes && fx.BlinkTimer <= 0;
        if (!(sh || lb || ey)) return;
        foreach (var p in Players.All)
        {
            if (p == fx || !Players.Usable(p, true)) continue;
            // the intro (173's chamber, the guards, the run-in at the start room) is everyone's: the others watch from
            // cells of their own, another room (user 2026-12-21: its blackouts never reached a joined player)
            bool together = e.Name == "173" && !_introDone ? Flat(B(p.GlobalPosition), B(fx.GlobalPosition)) < 90 : p.Room == fx.Room;
            if (!together) continue;
            if (sh) p.CameraShake = Mathf.Max(p.CameraShake, fx.CameraShake);
            if (lb) p.LightBlink = Mathf.Max(p.LightBlink, fx.LightBlink);
            if (ey) p.BlinkTimer = Mathf.Min(p.BlinkTimer, fx.BlinkTimer);
            if (EventLog && Engine.GetPhysicsFrames() % 35 == 0) GD.Print($"[mpevent] {e.Name}: player {p.Slot} shares {(sh ? "shake " : "")}{(lb ? "flicker " : "")}{(ey ? "blackout" : "")}");
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.EventSystem");
        // every player's own room (co-op): each one's CB PlayerRoom, the tunnels' override, and the S-NAV's found cells
        foreach (var pl in Players.All.Count > 0 ? Players.All : _soloList(Player))
            using (Players.FocusOn(pl))
            {
                using (ScpcbD.Core.LoadProf.T("EV.UpdatePlayerRoom")) Facility.UpdatePlayerRoom(pl.GlobalPosition);
                using (ScpcbD.Core.LoadProf.T("EV.TunnelPlayerRoom")) TunnelPlayerRoom();
                if (PlayerRoom != null)
                {
                    int gx = (int)Mathf.Floor(PlayerRoom.X / 8f), gz = (int)Mathf.Floor(PlayerRoom.Z / 8f);
                    if (gx >= 0 && gz >= 0 && gx < Facility.MapFound.GetLength(0) && gz < Facility.MapFound.GetLength(1)) Facility.MapFound[gx, gz] = true;
                }
            }
        // the hand icons things set this tick start clear (a joined player's too: user 2026-12-21, a zone map's hand,
        // once set, stayed on their screen everywhere - this used to come after the joiner's return)
        foreach (var pl in Players.All) if (pl.Act != null) pl.Act.EventHand = null;
        if (Interaction != null) Interaction.EventHand = null;
        using (ScpcbD.Core.LoadProf.T("EV.PdLeft")) PdLeft();
        using (ScpcbD.Core.LoadProf.T("EV.ShaftPlayer")) ShaftPlayer();
        if (ScpcbD.Game.GameRoot.NetPuppet)
        {
            JoinerTunnels(); JoinerIntroCells(); JoinerTesla();
            // their own SCP-008 infection, as the host sends it: the tint, and the dementia (their own screen, their own
            // steps - the host only ever ran it for the host; user 2026-12-21, cover the gaps)
            GameHud.InfectAlpha = Player.KillTimer >= 0 ? InfectTint(Player.Infect) : 0;
            Dementia008();
            return;
        }   // co-op client: the host runs the events (the tunnels' floor is built here too)
        using (ScpcbD.Core.LoadProf.T("EV.TopUp")) Population.TopUp();
        ScpcbD.Annex.Recontainment.Tick(this);
        if (Audio != null) Audio.EventMusic = -1;
        using (ScpcbD.Core.LoadProf.T("EV.ShaftTick")) ShaftTick();
        DoorNode.PlayerInRoom2Elevator = PlayerRoom?.Template.Name == "room2elevator";
        for (int i = _events.Count - 1; i >= 0; i--)
        {
            var e = _events[i];
            // co-op: the event is about the player in its room, else the nearest one (the local player when alone)
            using var __focus = Players.FocusOn(EventFocus(e));
            // On the surface CB runs UpdateEndings instead of UpdateEvents (per player: the one this event is about).
            string here = PlayerRoom?.Template.Name ?? "";
            bool surface = here == "gatea" || (here == "exit1" && PB.Y + 0.3f > 1040 * RS);
            if (surface && e.Name is not ("exit1" or "gatea")) continue;
            if (NoEvent.Contains(e.Name)) continue;
            long t0 = Profile ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            using var __ev = ScpcbD.Core.LoadProf.On ? ScpcbD.Core.LoadProf.T("EV." + e.Name) : default;
            using var __scp = NpcHuman.ScpScope();   // the map's events are SCP code (tesla gates, 008, 012...)
            bool remove;
            var fx = Players.Multi ? Player : null;
            // co-op: an event about a teammate in another room leaves this machine's music and fog alone (a teammate still in
            // the pocket dimension kept its music looping, and its trench's fog, for whoever had got out: user 2026-12-25)
            bool elsewhere = Players.Local is { } lp && Player != lp && Player.Room != lp.Room;
            int music0 = Audio?.EventMusic ?? -1; var outdoor0 = Atmosphere?.Outdoor; var sky0 = Atmosphere?.OutdoorSky;
            float fxShake = fx?.CameraShake ?? 0, fxBlink = fx?.LightBlink ?? 0, fxEyes = fx?.BlinkTimer ?? 0;
            try
            {
            remove = e.Name switch
            {
                "lockroom173" => Lockroom173(e),
                "room2doors173" => Room2Doors173(e),
                "testroom173" => Testroom173(e),
                "room2offices3" => Room2Offices3(e),
                "room2tesla" => Room2Tesla(e),
                "pocketdimension" => PocketDimension(e),
                "lockroom096" => Lockroom096(e),
                "096spawn" => Spawn096Event(e),
                "room1archive" => Room1Archive(e),
                "room2trick" => Room2Trick(e),
                "682roar" => Roar682(e),
                "room3door" => Room3Door(e),
                "room2poffices2" => Room2Poffices2(e),
                "room2pit" => Room2Pit(e),
                "room2pit106" => Room2Pit106(e),
                "room2closets" => Room2Closets(e),
                "room2elevator" => Room2Elevator(e),
                "room2elevator2" => Room2Elevator2(e),
                "room3tunnel" => Room3Tunnel(e),
                "toiletguard" => ToiletGuard(e),
                "buttghost" => ButtGhost(e),
                "room2servers" => Room2Servers(e),
                "alarm" => Alarm(e),
                "checkpoint" => Checkpoint(e),
                "room2fan" => Room2Fan(e),
                "room2offices2" => Room2Offices2(e),
                "008" => Scp008(e),
                "room049" => Room049(e),
                "room2sl" => Room2sl(e),
                "room2ccont" => Room2ccont(e),
                "room079" => Room079(e),
                "exit1" => Exit1(e),
                "gateaentrance" => GateAEntrance(e),
                "gatea" => GateA(e),
                "room106" => Room106(e),
                "914" => Scp914(e),
                "room012" => Room012(e),
                "room205" => Room205(e),
                "pj" => Pj(e),
                "1048a" => Event1048a(e),
                "medibay" => Medibay(e),
                "room1162" => Room1162(e),
                "room_gw" => RoomGw(e),
                "room966" => Room966(e),
                "room035" => Room035(e),
                "room1123" => Room1123(e),
                "room2storage" => Room2Storage(e),
                "room860" => Room860(e),
                "room1lifts" => Room1Lifts(e),
                "room2tunnel" => Room2Tunnel(e),
                "dimension1499" => Dimension1499(e),
                "173" => Intro173(e),
                "coffin" or "coffin106" => Coffin(e),
                "room2offices035" => Room2Offices035(e),
                "room2cafeteria" => Room2Cafeteria(e),
                "room3pitduck" => Room3PitDuck(e),
                "room3pit1048" => Room3Pit1048(e),
                "room3servers" => Room3Servers(e),
                "room4" => Room4(e),
                "tunnel2smoke" => Tunnel2Smoke(e),
                "tunnel2" => Tunnel2(e),
                "tunnel106" => Tunnel106(e),
                "106victim" => Victim106(e),
                "106sinkhole" => Sinkhole106(e),
                "endroom106" => EndRoom106(e),
                "room2pipes106" => Pipes106(e),
                "testroom" => TestRoom(e),
                "room4tunnels" => Room4Tunnels(e),
                "room2gw_b" => Room2GwB(e),
                "room2scps2" => Room2Scps2(e),
                "room2shaft" => Room2Shaft(e),
                "room2nuke" => Room2Nuke(e),
                "room3storage" => Room3Storage(e),
                _ => false,
            };
            }
            catch (System.Exception ex) when (Loaded)
            {
                // loaded mid-event without the C# side it built (NPCs, props): start it over, as CB's resets do
                GD.PushWarning($"event {e} restarted after load: {ex.GetType().Name} {ex.Message}");
                e.State = e.State2 = e.State3 = 0; e.Str = "";
                remove = false;
            }
            if (elsewhere)
            {
                if (Audio != null) Audio.EventMusic = music0;
                if (Atmosphere != null) { Atmosphere.Outdoor = outdoor0; Atmosphere.OutdoorSky = sky0; }
            }
            if (fx != null) ShareRoomEffects(e, fx, fxShake, fxBlink, fxEyes);
            if (Profile) { ProfileTimes[e.Name] = ProfileTimes.GetValueOrDefault(e.Name) + (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
            if (remove) { RemoveEvent(e); _eventOwner.Remove(e); }
        }
        using (ScpcbD.Core.LoadProf.T("EV.TimeCheckpointMonitors")) TimeCheckpointMonitors();
        using (ScpcbD.Core.LoadProf.T("EV.UpdateInfect")) UpdateInfect();
        using (ScpcbD.Core.LoadProf.T("EV.Dementia008")) Dementia008();
        using (ScpcbD.Core.LoadProf.T("EV.Outbreak008")) { Outbreak008(); FallenTick(); }
        using (ScpcbD.Core.LoadProf.T("EV.UpdateGasVents")) UpdateGasVents();
        using (ScpcbD.Core.LoadProf.T("EV.UpdateMtf")) UpdateMtf();
        using (ScpcbD.Core.LoadProf.T("EV.UpdateExplosion")) UpdateExplosion();
        foreach (var pl in Players.All) if (pl.Act != null) pl.Act.PressedDoor = null;
        if (Interaction != null) Interaction.PressedDoor = null;
    }

    void RemoveEvent(EventInstance e)
    {
        _events.Remove(e);
        if (_visuals.Remove(e, out var v)) v.QueueFree();
    }

    // ---------------------------------------------------------------- SCP-173 placements

    bool Lockroom173(EventInstance e)
    {
        if (Scp173 == null) return false;
        float d = Dist(e.Room);
        if (d >= 6 || d <= 0) return false;
        if (Scp173.Idle > 1) return true;
        bool seen = InView(Scp173.GlobalPosition);
        if (!seen || Scp173.GlobalPosition.DistanceTo(Player.GlobalPosition) / K > 15)
        {
            float a = Mathf.DegToRad(225 - 90 + e.Room.Angle);
            Scp173.PlaceAt(new Vector3(e.Room.X + Mathf.Cos(a) * 2, 0.6f, e.Room.Z + Mathf.Sin(a) * 2));
            return true;
        }
        return false;
    }

    bool Room2Doors173(EventInstance e)
    {
        if (Scp173 == null || PlayerRoom != e.Room || e.State != 0 || Scp173.Idle != 0) return false;
        if (Scp173.ModelInView()) return false;
        var o = e.Room.Objects[0];
        Scp173.PlaceAt(new Vector3(o.X, 0.5f, o.Z));
        return true;
    }

    bool Testroom173(EventInstance e)
    {
        if (Scp173 == null || PlayerRoom != e.Room || Scp173.Idle != 0) return false;
        if (e.State == 0)
        {
            var door = Facility.DoorFor(e.Room.RoomDoors[0]);
            if (door != null && door.Open)
            {
                var o = e.Room.Objects[0];
                Scp173.PlaceAt(new Vector3(o.X, 0.5f, o.Z));
                e.State = 1;
            }
            return false;
        }
        // (CB also shows the observation-window glass sprite here.)
        e.State += 1;
        var o1 = e.Room.Objects[1];
        float dist = PB.DistanceTo(new Vector3(o1.X, o1.Y, o1.Z));
        if (dist < 1.0f) e.State = Mathf.Max(e.State, 70 * 12);
        else if (dist > 1.4f && e.State > 70 * 12 && Player.BlinkTimer <= -10)
        {
            var o0 = e.Room.Objects[0];
            if (B(Scp173.GlobalPosition).DistanceTo(new Vector3(o0.X, o0.Y, o0.Z)) > 5.0f) return true;
            Sfx.Play3D(Scp173, "SFX\\General\\GlassBreak.ogg");
            if (_glass.TryGetValue(e.Room, out var pane)) pane.Visible = false;
            Scp173.PlaceAt(new Vector3(o1.X, 0.5f, o1.Z));
            return true;
        }
        return false;
    }

    bool Lockroom096(EventInstance e)
    {
        if (Npc096.Celled) return true;   // it starts in its annex cell instead (user 2026-12-17)
        if (PlayerRoom != e.Room) return false;
        if (Scp096 == null)
        {
            var n = Spawn096(new Vector3(e.Room.X, 0.3f, e.Room.Z));
            n.Yaw = e.Room.Angle + 45;
        }
        return true;
    }

    /// <summary>"096spawn": puts a wandering SCP-096 in the room when the player comes near. CB only
    /// lets it fire once the room2servers event has started (096 kills a guard there first), so
    /// it stays dormant until that event is ported.</summary>
    bool Spawn096Event(EventInstance e)
    {
        if (Npc096.Celled) return true;   // it starts in its annex cell instead (user 2026-12-17)
        float dist = Dist(e.Room);
        var pl = PB;
        if (dist < 15)
        {
            if (e.State != 2)
            {
                if (Scp096 != null)
                {
                    var b96 = B(Scp096.GlobalPosition);
                    if (b96.DistanceTo(pl) < 40) e.State = 2;
                    foreach (var r in Facility.Layout.Rooms) if (r.Template.Name == "checkpoint1" && Dist(r) < 10) { e.State = 2; break; }
                    if (Scp096.State != 5) e.State = 2;
                    if (b96.DistanceTo(new Vector3(e.Room.X, e.Room.Y, e.Room.Z)) > b96.DistanceTo(pl)) e.State = 2;
                }
                // room2servers' event hasn't run (not ported): CB then keeps this one waiting.
                if (_events.Exists(x => x.Name == "room2servers" && x.State == 0)) e.State = 2;
                if (PlayerRoom == e.Room) e.State = 2;
            }
            if (e.State == 0)
            {
                float xs, zs;
                string n = e.Room.Template.Name;
                if (n is "room4pit" or "room3pit" or "room3z2" or "room4tunnels" or "room3tunnel")
                {
                    int place = n is "room4pit" or "room4tunnels" ? Rand(0, 3) : Rand(0, 2);
                    (xs, zs) = place switch { 0 => (-608f, 0f), 1 => (0f, -608f), 2 => (608f, 0f), _ => (0f, 608f) };
                }
                else { xs = Rnd(-100, 100); zs = Rnd(-100, 100); }
                var off = ScpcbD.Sim.Map.MapGenerator.RotY(new System.Numerics.Vector3(xs * RS, 0, zs * RS), e.Room.Angle);
                var n96 = Spawn096(new Vector3(e.Room.X + off.X, e.Room.Y + 0.5f, e.Room.Z + off.Z));
                n96.Yaw = YawTo(B(n96.GlobalPosition), pl) + 180;
                n96.State = 5;
                e.State = 1;
            }
            else if (e.State == 1 && Scp096 != null)
            {
                var b96 = B(Scp096.GlobalPosition);
                Scp096.Yaw = YawTo(b96, pl) + 180;
                if (b96.DistanceTo(pl) < 15 * 0.5f && InView(Scp096.GlobalPosition))
                {
                    Scp096.Yaw = YawTo(b96, pl) + Rnd(170, 190);
                    e.State = 2;
                }
            }
            else if (e.State == 3) e.State = 2;
        }
        else if (e.State == 2) e.State = Rand(-1, 1 + 2 * ScpcbD.Core.Difficulty.Aggressive) > 0 ? 0 : 3;
        return false;
    }

    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), to.Z - from.Z));

    bool Room1Archive(EventInstance e)
    {
        if (e.State == 0) e.State = Rand(1, 3);
        else if (e.Room.RoomDoors[0] is { } d) d.KeyCard = (int)e.State; // the archive needs a random clearance
        return false;
    }

    bool Room2Trick(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        var rc = new Vector3(e.Room.X, e.Room.Y, e.Room.Z);
        var p = PB;
        if (p.DistanceTo(rc) >= 2.0f) return false;
        float d173 = Scp173 != null ? Scp173.GlobalPosition.DistanceTo(Player.GlobalPosition) / K : 99;
        float d106 = Scp106 != null ? Scp106.GlobalPosition.DistanceTo(Player.GlobalPosition) / K : 99;
        if (d173 < 6 || d106 < 6) return true;
        // Flip to the mirrored spot across the room centre, turned around.
        var flat = new Vector3(rc.X - p.X, 0, rc.Z - p.Z);
        var np = p + flat * 2;
        Player.BlinkTimer = -10;
        Sfx.Play2D(this, "SFX\\Horror\\Horror11.ogg");
        Player.Teleport(Units.FromBlitz(np.X, p.Y + 0.05f - 0.3f, np.Z), Player.Rotation.Y + Mathf.Pi);
        return true;
    }

    bool Roar682(EventInstance e)
    {
        string room = PlayerRoom?.Template.Name ?? "";
        if (e.State == 0) { if (PlayerRoom == e.Room) e.State = 70 * Rand(300, 1000); return false; }
        if (room is "pocketdimension" or "room860" or "room1123" or "dimension1499") return false;
        e.State -= 1;
        if (e.State < 17 * 70)
        {
            if (e.State + 1 >= 17 * 70) Sfx.Play2D(this, "SFX\\SCP\\682\\Roar.ogg");
            if (e.State > 17 * 70 - 3 * 70) Player.CameraShake = 0.5f;
            if (e.State < 17 * 70 - 7.5f * 70 && e.State > 17 * 70 - 11 * 70) Player.CameraShake = 2.0f;
            if (e.State < 70) return true;
        }
        return false;
    }

    bool Room3Door(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        if (PB.DistanceTo(new Vector3(e.Room.X, e.Room.Y, e.Room.Z)) >= 2.5f) return false;
        var p = PB;
        foreach (var d in Facility.Doors)
        {
            if (Mathf.Abs(d.Data.X - p.X) < 2.0f && Mathf.Abs(d.Data.Z - p.Z) < 2.0f)
            {
                if (!InView(d.GlobalPosition + Vector3.Up) && d.Open)
                {
                    d.Open = false;
                    d.SnapClosed();
                    Player.CameraShake = 3.0f;
                }
                break;
            }
        }
        return true;
    }

    bool Room2Poffices2(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        var door = Facility.DoorFor(e.Room.RoomDoors[0]);
        if (door == null) return false;
        if (e.State == 0)
        {
            if (door.Open) { if (door.OpenState >= 180) { e.State = 1; Sfx.Play2D(this, "SFX\\Horror\\Horror5.ogg"); } }
            else if (door.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 1.5f && DoorNode.RemoteDoorOn) door.Open = true;
        }
        else if (e.Room.Objects.TryGetValue(0, out var o) && PB.DistanceTo(new Vector3(o.X, o.Y, o.Z)) < 2.0f)
        {
            if (Scp106 != null) Scp106.State -= 3; // being near the burnt notes speeds SCP-106 up
        }
        return false;
    }

    bool Room2Pit(EventInstance e)
    {
        if (Scp173 == null || Scp173.Idle != 0) return false;
        float d = Dist(e.Room);
        if (d >= 8 || d <= 0 || !e.Room.Objects.TryGetValue(6, out var o6)) return false;
        var cam = Player.Camera.GlobalPosition;
        bool seen173 = GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(Scp173.GlobalPosition, cam, 1 | DoorNode.DoorLayer));
        var g6 = new Vector3(o6.X, o6.Y, -o6.Z) * K;
        bool seen6 = GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(g6, cam, 1 | DoorNode.DoorLayer));
        if (!seen173 && !seen6) { Scp173.PlaceAt(new Vector3(o6.X, 0.5f, o6.Z)); return true; }
        return false;
    }

    bool Room2Pit106(EventInstance e)
    {
        if (Scp106 == null || Scp106.State <= 0) return false;
        if (e.State == 0) { if (PlayerRoom == e.Room) e.State = 1; return false; }
        e.State += 1;
        if (!e.Room.Objects.TryGetValue(7, out var o7)) return true;
        // SCP-106 stands at the bottom of the pit, watching.
        Scp106.Idle = true;
        Scp106.B = new Vector3(o7.X, o7.Y, o7.Z);
        Scp106.Yaw = YawTo(new Vector3(o7.X, o7.Y, o7.Z), PB) + Mathf.Sin(Time.GetTicksMsec() / 20f * Mathf.Pi / 180f) * 6f;
        Scp106.AnimateExt(334, 494, 0.3f);
        if (e.State > 800 && Player.BlinkTimer < -5) { Scp106.Idle = false; return true; }
        return false;
    }

    bool Room2Closets(EventInstance e)
    {
        var n = Npcs(e);
        var rc = new Vector3(e.Room.X, e.Room.Y, e.Room.Z);
        if (e.State == 0)
        {
            if (PlayerRoom != e.Room || Scp173 == null || Scp173.Idle >= 2) return false;
            // QuickLoadEvents: a janitor and a scientist by the vent, talking.
            n[0] = SpawnHuman(NpcHuman.Kind.ClassD, Obj(e, 0)); n[0]!.ChangeTexture(4);
            Sfx.Play3D(n[0]!, "SFX\\Room\\Storeroom\\Escape1.ogg", 12);
            n[1] = SpawnHuman(NpcHuman.Kind.ClassD, Obj(e, 1)); n[1]!.ChangeTexture(2);
            n[0]!.Yaw = YawTo(n[0]!.B, n[1]!.B); n[1]!.Yaw = YawTo(n[1]!.B, n[0]!.B);
            e.State = 1;
            return false;
        }
        e.State += 1;
        if (n[0] == null || n[1] == null) return true;
        if (e.State < 70 * 3.5f)
        {
            n[1]!.Yaw = CurveAngle(e.Room.Angle + 90, n[1]!.Yaw, 100);
            n[0]!.State = 1;
            if (e.State > 70 * 3.2f && e.State - 1 <= 70 * 3.2f) Sfx.Play3D(RoomAnchor(e), "SFX\\Room\\Intro\\173Vent.ogg", 15);
        }
        else if (e.State < 70 * 6.5f)
        {
            if (e.State - 1 < 70 * 3.5f) { n[0]!.State = 0; Sfx.Play3D(n[1]!, "SFX\\Room\\Storeroom\\Escape2.ogg", 12); }
            if (e.State > 70 * 4.5f) n[0]!.Yaw = CurveAngle(YawTo(n[0]!.B, rc), n[0]!.Yaw, 30);
            n[1]!.Yaw = CurveAngle(YawTo(n[1]!.B, rc) + Mathf.Sin(Mathf.DegToRad(e.State)) * 25, n[1]!.Yaw, 30);
        }
        else
        {
            if (e.State - 1 < 70 * 6.5f) { Sfx.Play2D(this, "SFX\\Horror\\Horror0.ogg"); Sfx.Play2D(this, "SFX\\General\\LightSwitch.ogg"); }
            Player.BlinkTimer = Mathf.Max((70 * 6.5f - e.State) / 5f - Rnd(0, 2), -10);
            if (Player.BlinkTimer == -10)
            {
                if (e.State > 70 * 7.5f && e.State - 1 <= 70 * 7.5f)
                {
                    Sfx.Play3D(n[0]!, "SFX\\SCP\\173\\NeckSnap1.ogg", 8);
                    var w = n[0]!.B; var dir = (n[1]!.B - w).Normalized();
                    var wallet = Facility.SpawnItem("Wallet", "wallet", w.X - dir.X * 0.2f, w.Y, w.Z - dir.Z * 0.2f);
                    for (int i = 0; i < 2; i++)
                    {
                        var q = Facility.SpawnItem("Quarter", "25ct", 1, 1, 1);
                        q.Data.Picked = true; q.Visible = false;
                        wallet.Data.SecondInv[i] = q.Data;
                    }
                }
                if (e.State > 70 * 8.0f && e.State - 1 <= 70 * 8.0f) Sfx.Play3D(n[1]!, "SFX\\SCP\\173\\NeckSnap2.ogg", 8);
                n[0]!.CurrSpeed = 0; n[0]!.SetFrame(60); n[0]!.State = 8;
                n[1]!.CurrSpeed = 0; n[1]!.SetFrame(19); n[1]!.State = 6;
            }
            if (e.State > 70 * 8.5f && Scp173 != null)
            {
                var a = Obj(e, 0); var b = Obj(e, 1);
                Scp173.PlaceAt(new Vector3((a.X + b.X) / 2, a.Y, (a.Z + b.Z) / 2));
                return true;
            }
        }
        return false;
    }

    static float CurveAngle(float target, float old, float smooth) => old + (Mathf.Wrap(target - old + 180f, 0f, 360f) - 180f) / smooth;

    readonly Dictionary<RoomInstance, Node3D> _anchors = new();
    Node3D RoomAnchor(EventInstance e)
    {
        if (!_anchors.TryGetValue(e.Room, out var a)) { a = new Node3D { Position = Units.FromBlitz(e.Room.X, e.Room.Y, e.Room.Z) }; AddChild(a); _anchors[e.Room] = a; }
        return a;
    }

    bool Room2Elevator(EventInstance e)
    {
        var n = Npcs(e);
        var door = Facility.DoorFor(e.Room.RoomDoors[0]);
        if (e.State == 0)
        {
            if (Dist(e.Room) < 8 && Dist(e.Room) > 0)
            {
                n[0] = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(e.Room.X, 0.5f, e.Room.Z));
                n[0]!.Yaw = YawTo(n[0]!.B, PB);
                e.State = 1;
            }
            return false;
        }
        if (n[0] == null || door == null) return true;
        if (e.State == 1)
        {
            if (Dist(e.Room) < 5 || Rand(700) == 1)
            {
                e.State = 2;
                var o1 = Obj(e, 1);
                n[0]!.State = 5; n[0]!.EnemyX = o1.X; n[0]!.EnemyZ = o1.Z;
            }
        }
        else if (e.State == 2)
        {
            if (n[0]!.B.DistanceTo(Obj(e, 1)) < 2.0f)
            {
                door.Open = false;
                Sfx.Play3D(door, "SFX\\Door\\ElevatorClose1.ogg", 8);
                Sfx.Play2D(this, "SFX\\Room\\Room2ElevatorDeath.ogg");
                e.State = 2.05f;
            }
        }
        else if (e.State < 13 * 70)
        {
            e.State += 1;
            if (e.State > 6.7f * 70 && e.State < 7.4f * 70) Player.CameraShake = 7.4f - e.State / 70f;
            else if (e.State > 8.6f * 70 && e.State < 10.6f * 70) Player.CameraShake = 10.6f - e.State / 70f;
            else if (e.State > 12.6f * 70)
            {
                Player.CameraShake = 0;
                if (e.State - 1 < 12.6f * 70 && n[0] != null) { n[0]!.QueueFree(); n[0] = null; }
                door.Locked = false;
            }
        }
        else if (door.Open) { door.Locked = true; return true; }
        return false;
    }

    bool Room2Elevator2(EventInstance e)
    {
        float d = Dist(e.Room);
        if (d >= 8 || d <= 0) return false;
        var n = SpawnHuman(NpcHuman.Kind.ClassD, Obj(e, 0) with { Y = 0.5f });
        n.ChangeTexture(0);
        n.Yaw = e.Room.Angle - 80;
        n.SetFrame(19); n.State = 8;
        // the dead janitor carries a Level 0 keycard (user request 2026-12-09)
        ScpcbD.World.Npcs.Population.Give(n, "Level 0 Key Card", "key0");
        return true;
    }

    bool Room3Tunnel(EventInstance e)
    {
        var o = Obj(e, 0);
        var n = SpawnHuman(NpcHuman.Kind.Guard, o + new Vector3(0, 0.5f, 0));
        n.Yaw = YawTo(o, new Vector3(e.Room.X, 0, e.Room.Z)) + Rnd(-20, 20);
        n.SetFrame(288); n.State = 8;
        return true;
    }

    AudioStreamPlayer3D? _toiletVoice;
    bool ToiletGuard(EventInstance e)
    {
        var n = Npcs(e);
        float d = Dist(e.Room);
        if (e.State == 0) { if (d < 8 && d > 0) e.State = 1; return false; }
        if (e.State == 1)
        {
            var o = Obj(e, 1);
            n[0] = SpawnHuman(NpcHuman.Kind.Guard, o + new Vector3(0, 0.5f, 0));
            n[0]!.Yaw = YawTo(o, new Vector3(e.Room.X, 0, e.Room.Z)) - 20;
            n[0]!.SetFrame(287); n[0]!.State = 8;
            e.State = 2;
            return false;
        }
        if (n[0] == null) return true;
        if (d < 15 && d >= 4 && e.State2 == 0)
        {
            if (_toiletVoice == null || !IsInstanceValid(_toiletVoice) || !_toiletVoice.Playing) _toiletVoice = Sfx.Play3D(n[0]!, "SFX\\Character\\Guard\\SuicideGuard1.ogg", 15);
        }
        else if (d < 4 && Player.PlayerSoundVolume > 1.0f)
        {
            if (e.State2 == 0)
            {
                e.State2 = 1;
                if (_toiletVoice != null && IsInstanceValid(_toiletVoice)) _toiletVoice.Stop();
                _toiletVoice = Sfx.Play3D(n[0]!, "SFX\\Character\\Guard\\SuicideGuard2.ogg", 15);
            }
        }
        if (e.State2 == 1 && (_toiletVoice == null || !IsInstanceValid(_toiletVoice) || !_toiletVoice.Playing)) return true;
        return false;
    }

    AudioStreamPlayer3D? _buttGhost;
    bool ButtGhost(EventInstance e)
    {
        if (PlayerRoom != e.Room || PB.DistanceTo(Obj(e, 0)) >= 1.8f) return false;
        if (e.State == 0) { ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A789); _buttGhost = Sfx.Play3D(RoomAnchor(e), "SFX\\SCP\\Joke\\789J.ogg"); e.State = 1; return false; }
        return _buttGhost == null || !IsInstanceValid(_buttGhost) || !_buttGhost.Playing;
    }

    // ---------------------------------------------------------------- the start room ("alarm")

    Node3D? _introDesk, _introDrawer;
    AudioStreamPlayer? _alarm, _alarm2;
    readonly HashSet<int> _commotion = new();

    Node3D? StartProp(string file, Vector3 b, float roomAngle)
    {
        var m = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\" + file));
        if (m == null) return null;
        var holder = new Node3D { Position = Units.FromBlitz(b.X, b.Y, b.Z), Rotation = new Vector3(0, Mathf.DegToRad(roomAngle), 0) };
        m.Scale = Vector3.One * RS * K;
        holder.AddChild(m);
        AddChild(holder);
        return holder;
    }

    bool Alarm(EventInstance e)
    {
        var r = e.Room; var n = Npcs(e);
        // RoomDoors[5]: the first door out of the start room, opened.
        if (r.RoomDoors[5] == null)
            foreach (var ad in r.AdjDoor) if (ad != null) { r.RoomDoors[5] = ad; if (Facility.DoorFor(ad) is { } dn) dn.Open = true; break; }
        var exitDoor = Facility.DoorFor(r.RoomDoors[5]);
        if (e.State == 0)
        {
            if (PlayerRoom != r) return false;
            if (Facility.DoorFor(r.RoomDoors[2]) is { } d2) d2.Open = true;
            if (Scp173 != null) Scp173.Idle = 0;
            if (Facility.DoorFor(r.RoomDoors[1]) is { } d1) d1.SnapOpen();
            _introDesk = StartProp("IntroDesk.b3d", Obj(e, 0), r.Angle);
            _introDrawer = StartProp("IntroDrawer.b3d", Obj(e, 1), r.Angle);
            // after the intro, NPC[0] (the balcony guard) and NPC[1] (the scientist) came along with you
            if (n[0] != null) { n[0]!.SetFrame(286); n[0]!.State = 8; } // dead (CB's frame 74 stands in this model)
            if (n[1] == null) { n[1] = SpawnHuman(NpcHuman.Kind.ClassD, Vector3.Zero); n[1]!.ChangeTexture(3); }
            n[1]!.PlaceAt(new Vector3(r.X, 0.5f, r.Z - 1.0f));
            n[1]!.SetFrame(210);
            n[2] = SpawnHuman(NpcHuman.Kind.Guard, new Vector3(r.X, 0.5f, r.Z + 528 * RS));
            n[2]!.State = 7;
            n[2]!.Yaw = YawTo(n[2]!.B, n[1]!.B);
            // CB lets these fall from 0.5 once the player is within 10.5 units; from the office they'd hover
            SnapToFloor(n[1]!); SnapToFloor(n[2]!);
            // No intro: the bodies in the SCP-173 chamber (a guard and two Class-D), shifted into the chamber.
            if (n[0] == null)
            {
            var shift = new Vector3(r.X + 3712 * RS, 384 * RS, r.Z + 1312 * RS);
            var g3 = SpawnHuman(NpcHuman.Kind.Guard, Obj(e, 2)); g3.Yaw = 90; g3.SetFrame(286); g3.State = 8; g3.MoveLocal(1, 0);
            var d4 = SpawnHuman(NpcHuman.Kind.ClassD, Obj(e, 3) with { Y = 0.5f }); d4.SetFrame(19); d4.State = 3; d4.Yaw = 270; d4.MoveLocal(0, 2.65f);
            var d5 = SpawnHuman(NpcHuman.Kind.ClassD, Obj(e, 4) with { Y = 0.5f }); d5.ChangeTexture(6); d5.SetFrame(19); d5.State = 3; d5.Yaw = 270; d5.MoveLocal(0.25f, 3.0f); d5.Yaw = 0;
            foreach (var body in new[] { g3, d4, d5 })
            {
                var bb = body.B;
                body.PlaceAt(new Vector3(shift.X + (bb.X - r.X), shift.Y + bb.Y + 0.4f, shift.Z + (bb.Z - r.Z)));
                SnapToFloor(body); // CB drops them from there onto the floor
                body.Gravity = false;
            }
            }
            e.State = 1;
            return false;
        }

        string trig = Facility.CheckTriggers(r, Player);
        if (trig == "173scene_timer") e.State += 1;
        else if (trig == "173scene_activated") e.State = Mathf.Max(e.State, 500);
        var s173 = Scp173;
        if (e.State < 850 && s173 != null) { s173.PlaceAt(new Vector3(r.X + 32 * RS, 0.31f, r.Z + 1072 * RS)); s173.ModelVisible = false; }

        if (e.State >= 500)
        {
            e.State += 1;
            if (e.State2 == 0 && n[1] != null && n[2] != null)
            {
                var sci = n[1]!; var g = n[2]!;
                if (s173 != null) s173.ModelVisible = true;
                if (e.State > 900 && exitDoor != null && exitDoor.Open)
                {
                    if (e.State - 1 <= 900) Sfx.Play3D(sci, "SFX\\Room\\Intro\\WhatThe.ogg");
                    sci.State = 3;
                    sci.CurrSpeed = Units.CurveValue(-0.008f, sci.CurrSpeed, 5);
                    sci.Animate(260, 236, sci.CurrSpeed * 18);
                    sci.Yaw = 0;
                    if (e.State > 900 + 2.5f * 70 && g.State != 1)
                    {
                        g.CurrSpeed = Units.CurveValue(-0.012f, g.CurrSpeed, 5);
                        g.Animate(39, 76, g.CurrSpeed * 40);
                        g.ExtraMove = g.CurrSpeed;
                        g.State = 8;
                        if (g.B.Z < r.Z) g.Yaw = CurveAngle(YawTo(g.B, sci.B) - 180, g.Yaw, 15);
                        else g.Yaw = 0;
                    }
                    if (s173 != null)
                    {
                        if (e.State < 900 + 4 * 70)
                        {
                            s173.PlaceAt(new Vector3(r.X + 32 * RS, 0.31f, r.Z + 1072 * RS)); s173.Yaw = 190;
                            if (e.State > 900 + 70 && e.State < 900 + 2.5f * 70)
                            {
                                g.Animate(1539, 1553, 0.2f, false);
                                g.Yaw = CurveAngle(YawTo(g.B, B(s173.GlobalPosition)), g.Yaw, 15);
                            }
                        }
                        else
                        {
                            if (e.State - 1 < 900 + 4 * 70)
                            {
                                Sfx.Play2D(this, "SFX\\Room\\Intro\\Light2.ogg"); Player.LightBlink = 3;
                                Sfx.Play3D(s173, "SFX\\SCP\\173\\StoneDrag.ogg");
                                if (PB.Y < 320 * RS) Player.BlinkTimer = -10;
                            }
                            s173.PlaceAt(new Vector3(r.X - 96 * RS, 0.31f, r.Z + 592 * RS)); s173.Yaw = 190;
                            // once (user 2026-12-19: up against the wall by the exit, the door bounced back open
                            // and this replayed every tick - the blackout, the light clicking out, the drag)
                            if (g.State != 1 && Player.KillTimer >= 0 && g.B.Z < r.Z - 1150 * RS && e.Str != "run")
                            {
                                e.Str = "run";
                                exitDoor.Open = false;
                                Player.LightBlink = 3; Sfx.Play2D(this, "SFX\\Room\\Intro\\Light2.ogg");
                                Player.BlinkTimer = -10;
                                Sfx.Play3D(s173, "SFX\\SCP\\173\\StoneDrag.ogg");
                                var pb = PB; var sb = B(s173.GlobalPosition);
                                s173.PlaceAt(sb.DistanceTo(pb) < 2.5f && Mathf.Abs(pb.Y - sb.Y) < 1.0f ? pb : Vector3.Zero);
                                Messages.Show("Hold Shift to run.", 70 * 8);
                            }
                        }
                    }
                    bool gSees = GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(g.GlobalPosition, Player.GlobalPosition, 1 | DoorNode.DoorLayer));
                    if (trig == "173scene_end" && gSees) { g.State = 1; g.State3 = 1; }
                    else if (g.State == 1 && !gSees) { g.State = 0; g.State3 = 0; }
                    if (g.State == 1) exitDoor.Open = true;
                }
                else if (exitDoor != null && g.State != 1)
                {
                    if (PB.X < r.X + 1384 * RS) e.State = Mathf.Max(e.State, 900);
                    if (exitDoor.OpenState == 0)
                    {
                        sci.QueueFree(); g.QueueFree(); n[1] = n[2] = null;
                        e.State2 = 1;
                    }
                }
            }
            // The desk and drawer slowly sink into the floor (SCP-106 corrosion).
            if (_introDesk != null)
            {
                var o0 = Obj(e, 0);
                _introDesk.Position = Units.FromBlitz(o0.X, -Mathf.Max(e.State - 1300, 0) / 4500f, o0.Z);
                _introDesk.Rotation = new Vector3(Mathf.DegToRad(Mathf.Max(e.State - 1320, 0) / 130f), Mathf.DegToRad(r.Angle), Mathf.DegToRad(-Mathf.Max(e.State - 1300, 0) / 40f));
                if (_introDesk.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 2.5f && Rand(300) == 2) Sfx.Play3D(_introDesk, $"SFX\\SCP\\106\\Decay{Rand(1, 3)}.ogg", 3);
            }
            if (_introDrawer != null)
            {
                var o1 = Obj(e, 1);
                _introDrawer.Position = Units.FromBlitz(o1.X, -Mathf.Max(e.State - 1800, 0) / 5000f, o1.Z);
                _introDrawer.Rotation = new Vector3(Mathf.DegToRad(Mathf.Max(e.State - 2040, 0) / 135f), Mathf.DegToRad(r.Angle), Mathf.DegToRad(-Mathf.Max(e.State - 2040, 0) / 43f));
            }
        }

        // The alarm, the announcements and the commotion over the PA.
        if (e.State < 2000 && (_alarm == null || !IsInstanceValid(_alarm) || !_alarm.Playing)) _alarm = Sfx.Play2D(this, "SFX\\Alarm\\Alarm.ogg");
        if (e.State3 < 11)
        {
            if (_alarm2 == null || !IsInstanceValid(_alarm2) || !_alarm2.Playing)
            {
                e.State3 += 1;
                _alarm2 = Sfx.Play2D(this, $"SFX\\Alarm\\Alarm2_{(int)e.State3}.ogg");
            }
            else if ((int)e.State3 == 8) Player.CameraShake = 1.0f;
        }
        if (e.State % 600 > 300 && (e.State + 1) % 600 < 300)
        {
            int i = (int)Mathf.Floor((e.State - 5000) / 600f) + 1;
            if (i == 0) Announcements.PlayFor(Players.Focus ?? Players.Local, "SFX\\Room\\Intro\\PA\\scripted\\scripted6.ogg");
            if (i > 0 && i < 26 && _commotion.Add(i)) Sfx.Play2D(this, $"SFX\\Room\\Intro\\Commotion\\Commotion{i}.ogg");
            if (i > 26) { _introDesk?.QueueFree(); _introDrawer?.QueueFree(); return true; }
        }
        return false;
    }

    AudioStreamPlayer3D? _pump, _generator;
    ulong _serverVoiceUntil;

    /// <summary>096 tearing the guard apart sprays the server-room windows (CB 1.3.11 has this commented
    /// out; user 2026-12-12: put it back): blood on both faces of the glass at x -198, every 140 units
    /// along it, and pools round where he died.</summary>
    void ServerBlood(Sim.Map.RoomInstance r, Vector3 guardB)
    {
        float c = Mathf.Cos(Mathf.DegToRad(r.Angle)), sn = Mathf.Sin(Mathf.DegToRad(r.Angle));
        for (int i = 0; i <= 6; i++)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 at = r.Angle == 0 || r.Angle == 180
                    ? new Vector3(r.X - Rnd(197, 199) * c * RS, r.Y + 1.0f, r.Z + 140f * (i - 3) * RS)
                    : new Vector3(r.X + 140f * (i - 3) * RS, r.Y + 1.0f, r.Z - Rnd(197, 199) * sn * RS - Rnd(0.001f, 0.003f));
                Decals.Spawn(this, Rand(2, 3), at, 0, r.Angle + 90 * side, Rnd(0, 360), Rnd(0.8f, 0.85f))?.Grow(0.001f);
            }
            Decals.Spawn(this, Rand(2, 3), new Vector3(guardB.X + Rnd(-2, 2), r.Y + Rnd(0.001f, 0.003f), guardB.Z + Rnd(-2, 2)), 90, Rnd(0, 360), 0, Rnd(0.5f, 0.7f));
        }
        GD.Print($"[room2servers] blood on the windows (room angle {r.Angle})");
    }

    /// <summary>--noevent=a,b: events that never run (test hook: look at a room without its event).</summary>
    static readonly HashSet<string> NoEvent = ScpcbD.Core.CmdArgs.All.FirstOrDefault(a => a.StartsWith("--noevent=")) is { } ne ? ne[10..].Split(',').ToHashSet() : new();

    bool Room2Servers(EventInstance e)
    {
        if (Npc096.Celled) return true;   // it starts in its annex cell instead (user 2026-12-17)
        var n = Npcs(e);
        var r = e.Room;
        var d0 = Facility.DoorFor(r.RoomDoors[0]); var d1 = Facility.DoorFor(r.RoomDoors[1]);
        if (d0 == null || d1 == null) return true;
        bool inRoom = PlayerRoom == r;
        if (e.State == 0)
        {
            if (!inRoom) return false;
            d0.Use(null, false); d0.Locked = true;
            d1.Use(null, false); d1.Locked = true;
            var n96 = Spawn096(Obj(e, 6) + new Vector3(0, 0.1f, 0));
            n96.Yaw = r.Angle + 270;
            n96.State = 6; n96.State2 = 70 * 10;
            Sfx.Play2D(this, "SFX\\Character\\Guard\\096ServerRoom1.ogg");
            _serverVoiceUntil = Time.GetTicksMsec() + 20000;
            n[0] = SpawnHuman(NpcHuman.Kind.Guard, Obj(e, 7));
            ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.A096);
            e.State = 1;
            return false;
        }
        if (e.State < 70 * 45)
        {
            if (Rand(200) < 5 && inRoom)
            {
                Player.LightBlink = Rnd(1, 2);
                if (Rand(5) == 1) Sfx.Play3D(RoomAnchor(e), $"SFX\\Room\\Intro\\Light{Rand(10, 12) - 9}.ogg", 8, Rnd(0.1f, 0.3f));
            }
            e.State = Mathf.Min(e.State + 1, 70 * 43);
            var g = n[0];
            var s = Scp096;
            if (g != null && s != null)
            {
                s.Target = g;
                var gb = g.B; var sb = B(s.GlobalPosition);
                if (e.State < 70 * 8)
                {
                    s.AnimateExt(472, 520, 0.25f);
                    g.Yaw = YawTo(gb, sb);
                }
                else if (e.State < 70 * 10)
                {
                    bool nearDoor0 = Player.GlobalPosition.DistanceTo(d0.GlobalPosition) < Player.GlobalPosition.DistanceTo(d1.GlobalPosition);
                    float a0 = nearDoor0 ? 521 : 556, a1 = nearDoor0 ? 555 : 590;
                    s.AnimateExt(a0, a1, 0.25f, false);
                    if (s.Frame >= a1 - 0.5f)
                    {
                        e.State = 70 * 10;
                        s.SetFrameExt(677);
                        s.State = 1;
                        s.Turn(180);
                        s.MoveForward(0.3f);
                    }
                    g.Yaw = YawTo(gb, sb);
                }
                else if (e.State < 70 * 20)
                {
                    s.State = Mathf.Clamp(s.State, 1, 3);
                    s.State2 = Mathf.Max(s.State2, 70 * 12);
                    if (e.State - 1 <= 70 * 15)
                    {
                        if (e.State > 70 * 15) { g.State = 14; g.FindPath(new Vector3(sb.X, 0.4f, sb.Z)); g.PathTimer = 300; }
                        else g.Yaw = YawTo(gb, sb);
                    }
                    if (GetWorld3D().DirectSpaceState.CastClear(ScpcbD.Core.Ray.Q(g.GlobalPosition, s.GlobalPosition, 1 | DoorNode.DoorLayer)))
                    {
                        if (Facility.DoorFor(r.RoomDoors[2]) is { } d2) d2.Open = false;
                        g.State = 13;
                        g.Yaw = CurveAngle(YawTo(gb, sb), g.Yaw, 30);
                    }
                }
                else
                {
                    if (s.State == 4)
                    {
                        s.LastSeen = true;
                        g.State = 2; // shoots at 096
                        g.Yaw = CurveAngle(YawTo(gb, sb), g.Yaw, 30);
                        if (inRoom) Player.LightBlink = g.Reload + Rnd(0.5f, 2.0f);
                        s.Target = g;
                    }
                    else
                    {
                        if (e.State > 70 * 22) s.State = 4;
                        if (g.State == 13)
                        {
                            g.State = 14;
                            g.FindPath(new Vector3(r.X, 0.4f, r.Z));
                            g.PathTimer = 300;
                            g.Speed *= 1.8f;
                        }
                    }
                }
                if (s.Frame > 25 && s.Frame < 150)
                {
                    // 096 got him.
                    Sfx.Play2D(this, "SFX\\Character\\Guard\\096ServerRoom2.ogg");
                    _serverVoiceUntil = Time.GetTicksMsec() + 8000;
                    s.CurrSpeed = 0;
                    ServerBlood(r, g.B);
                    s.State = 5;
                    s.Target = null;
                    g.QueueFree(); n[0] = null;
                }
            }
            else
            {
                if (e.State >= 70 * 40 && e.State - 1 < 70 * 40)
                {
                    d0.Locked = false; d1.Locked = false;
                    d0.Use(null, false); d1.Use(null, false);
                    d0.Locked = true; d1.Locked = true;
                }
                if (inRoom)
                {
                    if (Time.GetTicksMsec() < _serverVoiceUntil)
                    {
                        Player.LightBlink = Rnd(0.5f, 6.0f);
                        if (Rand(50) == 1) Sfx.Play3D(RoomAnchor(e), $"SFX\\Room\\Intro\\Light{Rand(10, 12) - 9}.ogg", 8, Rnd(0.1f, 0.3f));
                    }
                    var p = PB;
                    bool alongX = r.Angle == 0 || r.Angle == 180;
                    if ((alongX ? Mathf.Abs(p.X - r.X) : Mathf.Abs(p.Z - r.Z)) > 1.3f) e.State = 70 * 50;
                }
            }
            return false;
        }
        if (!inRoom) return false;
        // The power room: power switch (1), fuel pump (3), generator (5).
        Facility.LeverByObj.TryGetValue((r, 1), out var power);
        Facility.LeverByObj.TryGetValue((r, 3), out var pump);
        Facility.LeverByObj.TryGetValue((r, 5), out var gen);
        bool temp = power?.On ?? false, x = pump?.On ?? false, z = gen?.On ?? false;
        if (x)
        {
            e.State2 = Mathf.Min(1, e.State2 + 1f / 350);
            e.State3 = z ? Mathf.Min(1, e.State3 + 1f / 450) : Mathf.Min(0, e.State3 - 1f / 450);
        }
        else { e.State2 = Mathf.Max(0, e.State2 - 1f / 350); e.State3 = Mathf.Max(0, e.State3 - 1f / 450); }
        LoopAt(ref _pump, pump, Audio?.RoomAmbienceFile(8), 5, e.State2 * 0.8f);
        LoopAt(ref _generator, gen, "SFX\\General\\GeneratorOn.ogg", 6, e.State3);
        if (!temp && x && z) { d0.Locked = false; d1.Locked = false; }
        else
        {
            if (Rand(200) < 5) Player.LightBlink = Rnd(0.5f, 1.0f);
            if (d0.Open) { d0.Locked = false; d0.Use(null, false); }
            if (d1.Open) { d1.Locked = false; d1.Use(null, false); }
            d0.Locked = true; d1.Locked = true;
        }
        return false;
    }

    /// <summary>LoopSound2 at a node: a looping sound whose volume fades linearly to the range.</summary>
    void LoopAt(ref AudioStreamPlayer3D? p, Node3D? at, string? file, float range, float volume)
    {
        if (at == null || file == null) return;
        if (volume <= 0) { p?.Stop(); return; }
        if (p == null || !IsInstanceValid(p))
        {
            if (Sfx.Get(file) is not AudioStreamOggVorbis s) return;
            s = (AudioStreamOggVorbis)s.Duplicate(); s.Loop = true;
            p = new AudioStreamPlayer3D { Stream = s, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled };
            at.AddChild(p);
        }
        if (!p.Playing) p.Play();
        float dist = at.GlobalPosition.DistanceTo(Player.Camera.GlobalPosition) / K;
        p.VolumeDb = Mathf.LinearToDb(Mathf.Max(volume * (1 - dist / range), 0.0001f));
    }

    bool Room2Offices3(EventInstance e)
    {
        if (PlayerRoom != e.Room) return false;
        e.State += 1;
        if (e.State <= 700) return false;
        var door = Facility.DoorFor(e.Room.RoomDoors[0]);
        if (door == null) return true;
        var dp = door.GlobalPosition + Vector3.Up * 1.0f;
        if (dp.DistanceTo(Player.GlobalPosition) / K > 0.5f && !InView(dp))
        {
            door.Open = false;
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- pocket dimension

    /// <summary>PositionEntity Collider at a Blitz collider-centre position.</summary>
    void PutPlayer(float x, float y, float z) { Player.Teleport(Units.FromBlitz(x, y - 0.3f, z), Player.Rotation.Y); Player.DropSpeed = 0; }

    void LeavePd(EventInstance e, RoomInstance to, Vector3 at, float state106)
    {
        ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.PD);
        e.State = 0; e.State2 = 0;
        Player.BlinkTimer = -10;
        PutPlayer(at.X, 0.4f + 0.3f, at.Z);
        Facility.PlayerRoom = to;
        if (Scp106 != null) { Scp106.State = state106; Scp106.Idle = false; }
        ResetRoom2slLever();
    }

    bool PocketDimension(EventInstance e)
    {
        var r = e.Room;
        if (PlayerRoom != r) { e.State = e.State2 = e.State3 = 0; e.Str = "0"; if (Player.CurrStepSFX == 1) Player.CurrStepSFX = 0; return false; }
        var p = PB;
        Player.Injuries += 0.00005f;
        // CB's pocket dimension footsteps (StepPD) everywhere but the pillar room's floor; never ported
        // (user report 2026-12-09: no PD walking sounds)
        Player.CurrStepSFX = p.Y < 2000 * RS || p.Y > 2608 * RS ? 1 : 0;
        if (Audio != null) Audio.EventMusic = (p.Y < 2000 * RS || e.State3 == 0 || p.Y > 2608 * RS) ? 3 : 0;
        if (e.State == 0) e.State = 0.1f;
        e.State += 1;
        var o8 = e.Room.Objects[8];

        if (e.State2 == 0 && Scp106 != null)
        {
            if (Facility.DoorFor(r.RoomDoors[0]) is { } d0) d0.Open = false;
            if (Facility.DoorFor(r.RoomDoors[1]) is { } d1) d1.Open = false;
            if (Scp106.State > 0)
            {
                // SCP-106 circles the hub (CB uses the room's x for z too).
                float angle = (e.State / 10) % 360;
                float y = 0.2f + 0.35f + Mathf.Sin(Mathf.DegToRad(e.State / 14f + 8 * 20f)) * 0.4f;
                Scp106.Idle = true;
                Scp106.Yaw = angle;
                float a = Mathf.DegToRad(angle + 90f);
                float rad = 6.0f - Mathf.Sin(Mathf.DegToRad(e.State / 10f));
                Scp106.B = new Vector3(r.X + Mathf.Cos(a) * rad, y, r.X + Mathf.Sin(a) * rad);
                Scp106.AnimateExt(55, 104, 0.5f);
                Scp106.Yaw = angle + 90;
                if (e.State > 65 * 70 && Rand(800) == 1)
                {
                    Sfx.Play2D(this, "SFX\\Horror\\Horror8.ogg");
                    Scp106.State = -0.1f; Scp106.Idle = false;
                    e.State = 601;
                }
            }
        }
        if (Scp106 != null && Scp106.GlobalPosition.DistanceTo(Player.GlobalPosition) / K < 0.3f) { Scp106.Idle = false; Scp106.State = -10; }

        if (e.State2 == 1)
        {
            // Moving pillars (Objects 9/10) in the throne area.
            if (Facility.PdPillar9 is { } p9)
            {
                p9.Position = Units.FromBlitz(o8.X + 3384 * RS + Mathf.Cos(Mathf.DegToRad(e.State * 0.8f)) * 5, 0, o8.Z + Mathf.Sin(Mathf.DegToRad(e.State * 1.6f)) * 4);
                p9.Rotation = new Vector3(0, Mathf.DegToRad(e.State * 2), 0);
            }
            if (Facility.PdPillar10 is { } p10)
            {
                p10.Position = Units.FromBlitz(o8.X + Mathf.Sin(Mathf.DegToRad(e.State * 1.6f)) * 4, 0, o8.Z + 3384 * RS + Mathf.Cos(Mathf.DegToRad(e.State * 0.8f)) * 5);
                p10.Rotation = new Vector3(0, Mathf.DegToRad(e.State * 2), 0);
            }
            if (e.State3 == 1 || e.State3 == 2)
            {
                // the "trick room": opening either door is a scare
                if (e.State3 == 1 && (Facility.DoorFor(r.RoomDoors[0]) is { OpenState: > 150 } || Facility.DoorFor(r.RoomDoors[1]) is { OpenState: > 150 }))
                {
                    Sfx.Play2D(this, @"SFX\Horror\Horror16.ogg");
                    e.State3 = 2;
                }
                if (p.Y < 5.0f) e.State3 = 0;
            }
            else if (p.Y > 6.0f)
            {
                if (PdTrench(e, p, o8)) return false;
            }
            else
            {
                e.State3 = 0;
                foreach (var pillar in new[] { Facility.PdPillar9, Facility.PdPillar10 })
                {
                    if (pillar == null) continue;
                    var pb = B(pillar.GlobalPosition);
                    float dist = new Vector2(p.X - pb.X, p.Z - pb.Z).Length();
                    if (dist < 100 * RS && Player.KillTimer >= 0)
                    {
                        Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\Impact.ogg");
                        Player.KillAs(DeathKind.Crush, null, "In addition to the decomposed appearance typical of SCP-106's victims, the body exhibits injuries that have not been observed before: massive skull fracture, three broken ribs, fractured shoulder and multiple heavy lacerations.");
                    }
                }
                if (PdThrone(e, p, o8)) return false;
                if (p.Y < -180 * RS)
                {
                    float temp = new Vector2(p.X - (o8.X + 1024 * RS), p.Z - o8.Z).Length();
                    if (temp < 640 * RS)
                    {
                        Player.CurrSpeed = Units.CurveValue(0, Player.CurrSpeed, Mathf.Max(temp * 10, 1));
                        if (temp < 130 * RS && Facility.FindRoom("room2shaft") is { } shaft && shaft.Objects.TryGetValue(0, out var exit))
                        {
                            Sfx.Play2D(this, "SFX\\Room\\PocketDimension\\Exit.ogg");
                            LeavePd(e, shaft, new Vector3(exit.X, exit.Y, exit.Z), 10000);
                            return false;
                        }
                    }
                }
            }
            if (p.Y < -1600 * RS)
            {
                if (p.DistanceTo(new Vector3(o8.X, o8.Y, o8.Z)) > 4750 * RS && Facility.FindRoom("room106") is { } r106 && r106.Objects.TryGetValue(10, out var ex))
                    LeavePd(e, r106, new Vector3(ex.X, ex.Y, ex.Z), 10000);
                else if (Player.KillTimer >= 0)
                {
                    Sfx.Play2D(this, "SFX\\Horror\\Horror8.ogg");
                    Player.KillAs(DeathKind.Crush, null, "In addition to the decomposed appearance typical of the victims of SCP-106, the subject seems to have suffered multiple heavy fractures to both of his legs.");
                }
            }
        }
        else if (e.State2 == 0)
        {
            float dist = PB.DistanceTo(new Vector3(r.X, r.Y, r.Z));
            if (dist > 1700 * RS)
            {
                Player.BlinkTimer = -10;
                switch (Rand(25))
                {
                    case 1: case 2: case 3: case 4:
                        {
                            Sfx.Play2D(this, "SFX\\SCP\\106\\Laugh.ogg");
                            // through the centre to the far side
                            var dir = new Vector3(r.X - p.X, 0, r.Z - p.Z).Normalized();
                            var np = p + dir * dist * 1.9f;
                            PutPlayer(np.X, p.Y, np.Z);
                            break;
                        }
                    case 5: case 6: case 7: case 8: case 9: case 10:
                        e.State2 = 1;
                        Sfx.Play2D(this, "SFX\\SCP\\106\\Laugh.ogg");
                        PutPlayer(o8.X, 0.5f, o8.Z);
                        break;
                    case 11: case 12:
                        PutPlayer(r.X, 0.5f, r.Z);
                        break;
                    case 13: case 14: case 15:
                        e.State2 = 1;
                        PutPlayer(o8.X - 400 * RS, -304 * RS, o8.Z);
                        break;
                    case 16: case 17: case 18: case 19:
                        if (Facility.FindRoom("tunnel") is { } tun) { LeavePd(e, tun, new Vector3(tun.X, 0, tun.Z), 250); return false; }
                        break;
                    case 20: case 21: case 22:
                        {
                            var o12 = r.Objects[12];
                            PutPlayer(o12.X, 0.6f, o12.Z);
                            e.State2 = 15;
                            break;
                        }
                    case 23: case 24: case 25:
                        e.State2 = 1; e.State3 = 1;
                        Sfx.Play2D(this, "SFX\\SCP\\106\\Laugh.ogg");
                        PutPlayer(o8.X, 2288 * RS, o8.Z);
                        break;
                }
            }
        }
        else
        {
            // Pillar room: SCP-106 watches from a pillar top, hopping closer while you blink.
            if (Scp106 != null)
            {
                if (e.State2 > 12)
                {
                    var spot = r.Objects[(int)e.State2];
                    Scp106.Idle = true;
                    Scp106.B = new Vector3(spot.X, 0.27f, spot.Z);
                    Scp106.Yaw = Mathf.RadToDeg(Mathf.Atan2(-(p.X - spot.X), p.Z - spot.Z)) + Mathf.Sin(Time.GetTicksMsec() / 20f * Mathf.Pi / 180f) * 6f;
                    if (Rand(750) == 1) { Player.BlinkTimer = -10; e.State2 -= 1; Sfx.Play2D(this, "SFX\\Horror\\Horror8.ogg"); }
                    if (e.State2 == 12)
                    {
                        Player.CameraShake = 1.0f;
                        var s12 = r.Objects[12];
                        Scp106.B = new Vector3(s12.X, -1.0f, s12.Z);
                        Scp106.State = -10; Scp106.Idle = false;
                    }
                }
                else { Scp106.State = -10; Scp106.Idle = false; }
            }
            if (p.Y < -1600 * RS)
            {
                var o16 = r.Objects[16];
                if (new Vector2(o16.X - p.X, o16.Z - p.Z).Length() < 144 * RS)
                {
                    PutPlayer(r.X, 0.5f, r.Z);
                    e.State2 = 0;
                }
                else if (Player.KillTimer >= 0)
                {
                    Sfx.Play2D(this, "SFX\\Horror\\Horror8.ogg");
                    Player.KillAs(DeathKind.Crush, null, "In addition to the decomposed appearance typical of the victims of SCP-106, the subject seems to have suffered multiple heavy fractures to both of his legs.");
                }
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- tesla gate

    sealed partial class TeslaVisual : Node3D
    {
        public MeshInstance3D Beam = null!, Light = null!;
        public Node3D Hum = null!;
        public AudioStreamPlayer3D? HumChn;
        public StandardMaterial3D BeamMat = null!;
    }

    TeslaVisual Tesla(EventInstance e)
    {
        if (_visuals.TryGetValue(e, out var v)) return (TeslaVisual)v;
        var r = e.Room;
        var t = new TeslaVisual { Name = $"Tesla{r.Index}" };
        var beamMat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\map\\tesla.jpg")),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DisableFog = true,
        };
        t.BeamMat = beamMat;
        // Blitz sprites are 2x2 units at scale 1; SpriteViewMode 2 keeps it in the room's plane.
        t.Beam = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) * K }, MaterialOverride = beamMat, Visible = false };
        t.Beam.Position = G(r.Objects[3]);
        t.Beam.Rotation = new Vector3(0, Mathf.DegToRad(r.Angle), 0);
        t.AddChild(t.Beam);
        var lightMat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\light2.jpg")),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            AlbedoColor = new Color(1, 0.2f, 0.2f),
        };
        t.Light = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.06f, 0.06f) * K }, MaterialOverride = lightMat, Visible = false };
        t.Light.Position = G(r.Objects[4]);
        t.AddChild(t.Light);
        t.Hum = new Node3D { Position = G(r.Objects[3]) };
        t.AddChild(t.Hum);
        AddChild(t);
        _visuals[e] = t;
        return t;
    }

    void PlayTesla(TeslaVisual t, string file)
    {
        // freed, not stopped: a stopped player never reports Finished, so Sfx's self-cleanup never ran and every tesla left
        // one behind each time it changed sound (node census, user 2026-12-21: ~80 in 5 minutes)
        if (t.HumChn != null && IsInstanceValid(t.HumChn)) t.HumChn.QueueFree();
        t.HumChn = Sfx.Play3D(t.Hum, file, 4.0f, 0.5f);
    }

    /// <summary>Inside the tesla gate's arc: within ~100 units of the plane through the three pivots
    /// (the gate), and between its ends. Blitz coordinates.</summary>
    static readonly bool TeslaLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;

    /// <summary>How far either side of the gate's plane the discharge kills: the gate itself, its frame depth plus a
    /// body (user 2026-12-13: standing near it, not in it, killed; CB's 250 units reached ~2 m out). A runner who
    /// crosses the plane while it fires is caught by <see cref="TeslaCrossed"/> instead of a wide zone.</summary>
    const float TeslaHalfArc = 64 * RS;

    static float TeslaAlong(Sim.Map.RoomInstance r, Vector3 p)
    {
        var a = r.Objects[0]; var b = r.Objects[1]; var c = r.Objects[2];
        var across = new Vector2(b.X - a.X, b.Z - a.Z).Normalized();
        return new Vector2(p.X - c.X, p.Z - c.Z).Dot(new Vector2(-across.Y, across.X));   // signed, through the gate
    }

    bool InTeslaArc(Sim.Map.RoomInstance r, Vector3 p)
    {
        var a = r.Objects[0]; var b = r.Objects[1]; var c = r.Objects[2];
        var across = new Vector2(b.X - a.X, b.Z - a.Z).Normalized();
        float side = Mathf.Abs(new Vector2(p.X - c.X, p.Z - c.Z).Dot(across));   // across the corridor
        return Mathf.Abs(TeslaAlong(r, p)) < TeslaHalfArc && side < 400 * RS;
    }

    /// <summary>The player's side of each gate last frame (updated every frame the gate runs): stepping from one side
    /// to the other while it fires means passing through the arc, however fast.</summary>
    readonly Dictionary<EventInstance, float> _teslaSide = new();
    bool TeslaCrossed(EventInstance e, Vector3 p)
    {
        var r = e.Room;
        float now = TeslaAlong(r, p);
        var a = r.Objects[0]; var b = r.Objects[1]; var c = r.Objects[2];
        float side = Mathf.Abs(new Vector2(p.X - c.X, p.Z - c.Z).Dot(new Vector2(b.X - a.X, b.Z - a.Z).Normalized()));
        bool crossed = _teslaSide.TryGetValue(e, out var was) && Mathf.Sign(was) != Mathf.Sign(now)
                       && Mathf.Abs(was - now) < 300 * RS && side < 400 * RS;   // a step through it, not a teleport
        _teslaSide[e] = now;
        return crossed;
    }

    /// <summary>
    /// The tesla gates as NPCs see them (user design 2026-12-09: NPCs set the gates off, wait for
    /// the discharge and cross in the recharge, and die in the arc when they get the timing wrong).
    /// Godot metres: Centre of the arc, Along the corridor through it, HalfArc its half thickness.
    /// </summary>
    public sealed class TeslaGate
    {
        public EventInstance E = null!;
        public Vector3 Centre, Along;
        public float HalfArc, TriggerRadius;
        /// <summary>0 idle, 1..40 winding up, 41..69 firing, 70..150 recharging.</summary>
        public int State => (int)E.State;
        public bool Charging => State is >= 1 and < 70;
    }
    public static readonly List<TeslaGate> TeslaGates = new();

    /// <summary>Co-op host: the tesla gates' states (room index, 0..150), for the joined players' screens.</summary>
    public IEnumerable<(int room, int state)> TeslaStates()
    {
        foreach (var e in _events) if (e.Name == "room2tesla") yield return (e.Room.Index, (int)e.State);
    }

    /// <summary>Co-op joiner: the host's word on a gate (room index -> its state).</summary>
    public static readonly Dictionary<int, int> NetTesla = new();

    /// <summary>Co-op joiner: the gates as the host runs them (user 2026-12-21: no arc, no light on a joined player's
    /// screen - the events run on the host). The state comes from there, ticked on here between its words; the sounds
    /// come from the host as well.</summary>
    void JoinerTesla()
    {
        ulong ms = Time.GetTicksMsec();
        foreach (var e in _events)
        {
            if (e.Name != "room2tesla" || !e.Room.Objects.ContainsKey(3)) continue;
            bool told = NetTesla.Remove(e.Room.Index, out int s);
            float dist = Dist(e.Room);
            if (!told && dist > 12 && !_visuals.ContainsKey(e)) continue;
            var t = Tesla(e);
            if (told) { e.State = s; if (ScpcbD.Net.CoopNet.Log) GD.Print($"[net] tesla room {e.Room.Index}: state {s} (dist {dist:0.0})"); }
            else if (e.State > 0) { e.State += 1; if (e.State > 150) e.State = 0; }
            if (e.State == 0) { t.Beam.Visible = false; t.Light.Visible = dist < 8 && ms % 1500 < 800; }
            else if (e.State <= 40) { t.Beam.Visible = false; t.Light.Visible = ms % 100 < 50; }
            else if (e.State < 70)
            {
                t.Light.Visible = false;
                t.Beam.Visible = Rand(5) < 5;
                if (t.Beam.Visible) t.BeamMat.Uv1Offset = new Vector3(0, Rnd(0, 1.0f), 0);
            }
            else { t.Beam.Visible = false; t.Light.Visible = false; }
        }
    }

    TeslaGate TeslaFor(EventInstance e)
    {
        foreach (var g in TeslaGates) if (g.E == e) return g;
        var r = e.Room;
        var a = r.Objects[0]; var b = r.Objects[1]; var c = r.Objects[2];
        var across = new Vector3(b.X - a.X, 0, -(b.Z - a.Z)).Normalized();
        var tg = new TeslaGate
        {
            E = e, Centre = Units.FromBlitz(c.X, r.Y, c.Z), Along = across.Cross(Vector3.Up).Normalized(),
            HalfArc = TeslaHalfArc * K, TriggerRadius = 300 * RS * K,
        };
        TeslaGates.Add(tg);
        return tg;
    }

    // the live, autonomous NPCs' positions (Godot and Blitz units), read once a physics frame for every tesla gate
    // (each gate read every NPC's position each frame: ~3 ms a frame with many gates; fps log 2026-12-16)
    readonly List<(NpcHuman h, Vector3 g, Vector3 b)> _teslaNpcs = new();
    ulong _teslaNpcsFrame = ulong.MaxValue;
    readonly HashSet<(int, int)> _teslaCells = new();   // the 6 m squares within 6 m of someone: a gate in none of them has no one near
    Vector3 _teslaPb;   // and the player's, for ruling out the far gates (alone: in co-op each gate has its own player)
    List<(NpcHuman h, Vector3 g, Vector3 b)> TeslaNpcs()
    {
        ulong f = ScpcbD.Core.Tick.Frame;
        if (f == _teslaNpcsFrame) return _teslaNpcs;
        _teslaNpcsFrame = f; _teslaPb = PB;
        _teslaNpcs.Clear(); _teslaCells.Clear();
        foreach (var h in NpcHuman.All)
        {
            if (!h.Autonomous || h.IsDead || h.KnockedOut > 0) continue;
            var g = h.GlobalPosition;
            _teslaNpcs.Add((h, g, new Vector3(g.X / K, g.Y / K, -g.Z / K)));   // = h.B
            int cx = Mathf.FloorToInt(g.X / 6), cz = Mathf.FloorToInt(g.Z / 6);
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) _teslaCells.Add((cx + x, cz + z));
        }
        return _teslaNpcs;
    }

    bool Room2Tesla(EventInstance e)
    {
        var r = e.Room;
        if (!r.Objects.ContainsKey(3)) return false;
        var gate = TeslaFor(e);
        // people near the gate (it runs for them even with the player far away)
        bool npcNear = false;
        var npcs = TeslaNpcs();
        if (_teslaCells.Contains((Mathf.FloorToInt(gate.Centre.X / 6), Mathf.FloorToInt(gate.Centre.Z / 6)))) foreach (var n in npcs)
            if (n.g.DistanceSquaredTo(gate.Centre) < 36) { npcNear = true; break; }
        // and for SCP-106 coming through after someone (an NPC leading it there: user design 2026-12-10)
        if (Scp106 is { } n106 && n106.State <= -10 && n106.GlobalPosition.DistanceTo(gate.Centre) < 8) npcNear = true;
        if (!npcNear && !Players.Multi && Mathf.Max(Mathf.Abs(_teslaPb.X - r.X), Mathf.Abs(_teslaPb.Z - r.Z)) > 16 && !_visuals.ContainsKey(e)) return false;
        float dist = Dist(r);
        if (dist > 12 && !npcNear && !_visuals.ContainsKey(e)) return false; // nothing to show or hear yet
        var t = Tesla(e);
        var p = PB;
        if (DebugTesla && dist < 3 && Engine.GetPhysicsFrames() % 20 == 0) GD.Print($"tesla dbg {e}: dist {dist:0.00} p {p} state {e.State} d2 {Dist2D(p, r.Objects[2]):0.00}");
        bool temp = !(e.State2 > 70 * 3.5f && e.State2 < 70 * 90);
        bool crossedNow = TeslaCrossed(e, p);   // every frame, so the side is never stale
        ulong ms = Time.GetTicksMsec();

        if (temp && ((p.Y > r.Y && p.Y < 4.0f) || npcNear))
        {
            if (e.State == 0)
            {
                if (dist < 8)
                {
                    t.Beam.Visible = false;
                    t.Light.Visible = ms % 1500 < 800;
                    if (t.HumChn == null || !IsInstanceValid(t.HumChn) || !t.HumChn.Playing) PlayTesla(t, "SFX\\Room\\Tesla\\Idle.ogg");
                    for (int i = 0; i <= 2; i++)
                    {
                        if (Dist2D(p, r.Objects[i]) < 300 * RS && Player.KillTimer >= 0)
                        {
                            Player.PlayerSoundVolume = Mathf.Max(8f, Player.PlayerSoundVolume);
                            PlayTesla(t, "SFX\\Room\\Tesla\\WindUp.ogg");
                            e.State = 1;
                            break;
                        }
                    }
                }
                else t.Light.Visible = false;
                // an NPC walking up to it sets it off the same way
                if (e.State == 0)
                {
                    var o0 = r.Objects[0]; var o1 = r.Objects[1]; var o2 = r.Objects[2];
                    foreach (var (h, hg, hb) in npcs)
                    {
                        if (hg.DistanceSquaredTo(gate.Centre) > 64) continue;   // (only those near this gate: 130 NPCs x 54 gates)
                        bool close = Mathf.Abs(hb.Y - r.Y) < 2 && (Dist2D(hb, o0) < 300 * RS || Dist2D(hb, o1) < 300 * RS || Dist2D(hb, o2) < 300 * RS);
                        if (!close) continue;
                        PlayTesla(t, "SFX\\Room\\Tesla\\WindUp.ogg");
                        e.State = 1;
                        if (DebugTesla) GD.Print($"tesla {e}: set off by {h.Name}");
                        break;
                    }
                }
                // SCP-106 walking through the gate sets it off and is driven away for 10-13 minutes
                if (Scp106 is { } s106 && s106.State <= -10 && e.State == 0)
                    for (int i = 0; i <= 2; i++)
                        if (Dist2D(s106.B, r.Objects[i]) < 300 * RS && Player.KillTimer >= 0)
                        {
                            if (TeslaLog || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--learnlog") >= 0) GD.Print($"tesla {e}: SCP-106 walked into it (player {dist:0.0} away)");
                            PlayTesla(t, "SFX\\Room\\Tesla\\WindUp.ogg");
                            t.Light.Visible = false;
                            e.State = 1;
                            s106.State = 70 * 60 * Rand(10, 13);
                            if (dist < 8) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Tesla);
                            break;
                        }
            }
            else
            {
                e.State += 1;
                if (e.State <= 40)
                {
                    t.Beam.Visible = false;
                    t.Light.Visible = ms % 100 < 50;
                }
                else
                {
                    if (e.State - 1 <= 40)
                    {
                        if (dist < 2) Sfx.Play2D(this, "SFX\\Room\\Tesla\\Shock.ogg");
                        else Sfx.Play3D(t.Hum, "SFX\\Room\\Tesla\\Shock.ogg");
                    }
                    if (e.State < 70)
                    {
                        // user design 2026-12-09: CB kills within 250 units of any of the three pivots (about a
                        // metre out into the corridor); here only standing in the arc itself kills
                        if (DebugTesla && e.State == 42) GD.Print($"tesla {e}: discharge, player {TeslaAlong(r, p) / RS:0} units from the gate plane, in arc {InTeslaArc(r, p)}");
                        if (Player.KillTimer >= 0 && (InTeslaArc(r, p) || crossedNow))
                        {
                            Player.CameraShake = 1.0f;
                            Player.Kill("Subject D-9341 killed by the Tesla gate at [REDACTED].");
                        }
                        // SCP-106 caught in the discharge (led into it while it fires): driven off the same way
                        if (Scp106 is { } z106 && z106.State <= -10 && Mathf.Abs(z106.B.Y - r.Y) < 2 && InTeslaArc(r, z106.B))
                        {
                            if (TeslaLog || System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--learnlog") >= 0) GD.Print($"tesla {e}: SCP-106 caught in the arc (player {dist:0.0} away)");
                            z106.State = 70 * 60 * Rand(10, 13);
                            if (dist < 8) ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Tesla);
                        }
                        // anyone else standing in the arc
                        foreach (var h in NpcHuman.All)
                        {
                            if (h.IsDead || Mathf.Abs(h.B.Y - r.Y) > 2 || !InTeslaArc(r, h.B)) continue;
                            h.Die();
                            if (DebugTesla || TeslaLog) GD.Print($"tesla {e}: killed {h.Name}");
                        }
                        t.Beam.Visible = false;
                        t.Light.Visible = false;
                        if (Rand(5) < 5)
                        {
                            t.BeamMat.Uv1Offset = new Vector3(0, Rnd(0, 1.0f), 0); // PositionTexture 0, Rnd(0,1)
                            t.Beam.Visible = true;
                        }
                    }
                    else
                    {
                        if (e.State - 1 < 70) PlayTesla(t, "SFX\\Room\\Tesla\\PowerUp.ogg");
                        t.Beam.Visible = false;
                        if (e.State > 150) e.State = 0;
                    }
                }
            }
        }
        else t.Light.Visible = false;
        return false;
    }
}
