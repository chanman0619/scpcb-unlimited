using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// Wall maps of the zone (user design 2026-12-12): one board in a plain hall or junction room of each region,
/// drawn from the seeded layout. A board shows only its own zone (every region of it, laid out side by side),
/// with the SCP chambers, checkpoints, armories and security rooms marked, and "YOU ARE HERE". Click one to
/// read it full screen; click again, Esc or walk away to put it down.
/// </summary>
public partial class ZoneMaps : Node3D
{
    /// <summary>The released game's export templates have no block compressor (it's an editor module): there
    /// TexStore's own does it.</summary>
    static readonly bool _canCompress = OS.HasFeature("editor");
    public Facility Facility = null!;
    public ScpcbD.Player.PlayerController Player = null!;
    public ScpcbD.Player.Interaction? Interaction;
    public string Seed = "";

    sealed class Board
    {
        public RoomInstance Room = null!;
        public int Zone;
        public Node3D Node = null!; public Vector3? At;   // (it hangs on a wall: asked once)
        public Texture2D? Tex;
        public int Rot;         // which way is up for its reader (quarter turns)
        public SubViewport? Vp;
        public MapCanvas? Canvas; public System.Threading.Tasks.Task? Plan;   // laid out on another core
        public bool ReadBack;   // its still has been read back from the viewport
        public bool Drawn;      // its viewport is in the tree (drawn on the next frame)
        public int DrawnFrame;
        public System.Threading.Tasks.Task<Image>? Baking;   // the still being mipmapped/compressed off the main thread
        public StandardMaterial3D Mat = null!;
    }

    readonly List<Board> _boards = new();
    int _wait;
    bool _placed, _clickWas;
    Board? _open;
    TextureRect? _view;
    ColorRect? _dim;
    public static bool Off;
    /// <summary>Where the boards hang and which zone each shows (NPC leaders memorise them: NpcHuman.Map.cs).</summary>
    public static readonly List<(Node3D node, int zone)> Spots = new();
    /// <summary>The game was loaded from a save: its items already include the crates' loot.</summary>
    public static bool FromSave;

    /// <summary>Plain corridor rooms a board may hang in (no event, no SCP).</summary>
    static readonly HashSet<string> Plain = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "room2", "room2_2", "room2_3", "room2_4", "room2_5", "room3", "room3_2", "room3_3", "room4", "room4_2",
        "room2z3", "room2z3_2", "room3z3", "room4z3", "room3z2", "tunnel", "tunnel2", "room3tunnel", "room4tunnels",
        MapGenerator.HallName,
    };

    static readonly Dictionary<string, string> ScpNames = new(System.StringComparer.OrdinalIgnoreCase)
    {
        ["173"] = "SCP-173", ["room012"] = "SCP-012", ["room205"] = "SCP-205", ["room1123"] = "SCP-1123", ["room1162"] = "SCP-1162",
        ["room860"] = "SCP-860", ["914"] = "SCP-914", ["roompj"] = "SCP-372", ["room049"] = "SCP-049", ["008"] = "SCP-008",
        ["room035"] = "SCP-035", ["room106"] = "SCP-106", ["room513"] = "SCP-513", ["coffin"] = "SCP-895", ["room966"] = "SCP-966",
        ["testroom"] = "SCP-682", ["room079"] = "SCP-079", ["room2storage"] = "SCP-970", ["room3storage"] = "SCP-939",
        ["room2scps"] = "SCP-714/1025", ["room2scps2"] = "SCP-1499", ["room2sroom"] = "SCP-420-J", ["room2servers"] = "SCP-096",
    };

    public enum Mark { None, Scp, Checkpoint, Armory, Security, Control, Tram, Gate, Lift }

    /// <summary>What a room is on the map, and its label.</summary>
    public static (Mark mark, string label) Classify(RoomInstance r)
    {
        string n = r.Template.Name;
        if (n.StartsWith("checkpoint")) return (Mark.Checkpoint, "CHECKPOINT");
        // the way out (user 2026-12-18: gates on the Entrance Zone maps; one gate a region)
        if (r.Extra.TryGetValue("gate", out var gl) && gl is string gs && gs != "") return (Mark.Gate, "GATE " + gs);
        // a tram hub's four cells: one block on the map, labelled once (its first cell's)
        if (TramHubSpecs.Is(n)) return (Mark.Tram, TramHubSpecs.Parse(n).q == 0 ? "TRAM" : "");
        if (HallRoomSpecs.Is(n) && HallRoomSpecs.Of(n).Map is { Length: > 0 } hm) return (Mark.None, hm);
        if (StorageRoomSpecs.IsArmory(n)) return (Mark.Armory, "ARMORY");
        if (SubLevelSpecs.Is(n)) return (Mark.Lift, n == SubLevelSpecs.Up ? "LIFT DOWN" : "LIFT UP");
        if (SubLevelSpecs.IsControl(n)) return (Mark.Control, "TRAM CONTROL");
        if (StorageRoomSpecs.IsTramControl(n)) return (Mark.Control, "TRAM CONTROL");
        if (n.Equals("room2sl", System.StringComparison.OrdinalIgnoreCase)) return (Mark.Security, "SECURITY");
        // the electrical centre: its lever gives remote door control (user 2026-12-14: mark it on the Entrance Zone maps)
        if (n.Equals("room2ccont", System.StringComparison.OrdinalIgnoreCase)) return (Mark.Control, "DOOR CONTROL");
        if (MapGenerator.IsAnnex(r.Template))
        {
            string num = new(n[MapGenerator.AnnexPrefix.Length..].TakeWhile(char.IsDigit).ToArray());
            return num != "" ? (Mark.Scp, "SCP-" + num) : (Mark.None, ""); // annex halls
        }
        if (ScpNames.TryGetValue(n, out var s)) return (Mark.Scp, s);
        return (Mark.None, "");
    }

    static readonly string[] ZoneTitle = { "LIGHT CONTAINMENT ZONE", "HEAVY CONTAINMENT ZONE", "ENTRANCE ZONE" };
    static readonly string[] ZoneShort = { "LCZ", "HCZ", "EZ" };

    public override void _ExitTree() { foreach (var b in _boards) if (b.Canvas is { } c) { b.Canvas = null; try { b.Plan?.Wait(); } catch (System.Exception) { } c.Free(); } }
    public override void _Ready()
    {
        Spots.Clear();   // the last map's boards (static: a load reuses it)
        ProcessPhysicsPriority = 50; // after the event system clears the hand each tick
        var layer = new CanvasLayer { Layer = 40 };
        AddChild(layer);
        _dim = new ColorRect { Color = new Color(0, 0, 0, 0.75f), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(_dim);
        _view = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _view.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _view.OffsetLeft = 40; _view.OffsetRight = -40; _view.OffsetTop = 40; _view.OffsetBottom = -40;
        layer.AddChild(_view);
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.ZoneMaps");
        if (Off || Facility.Layout.Regions.Count == 0) return;
        // a few ticks in, so the rooms' collision is in the physics space for the wall search
        if (!_placed) { if (++_wait >= 3) { _placed = true; using (ScpcbD.Core.LoadProf.T("ZM.Place")) Place(); } return; }
        // a few frames on, each map is drawn: keep it as a plain mipmapped texture and free its viewport
        // a few frames on, each map is read back (main thread) and mipmapped + block-compressed on a worker thread
        // (load time 2026-12-15: ~0.35 s on the main thread); the viewport keeps showing until its still is ready
        // two boards a tick (2026-12-18: all 25 at once was a ~230 ms hitch just after loading)
        // load time (user 2026-12-19): ~50 boards at ~27 ms of drawing each was a 1.4 s freeze just after loading.
        // A board is drawn when the camera comes within reach of it, one a tick; nobody sees one before that.
        if (_wait < 10) ++_wait;
        if (GetViewport()?.GetCamera3D() is { } zcam)
        {
            Board? next = null, plan = null; float best = DrawReach * DrawReach, soon = float.MaxValue; bool busy = false; var eye = zcam.GlobalPosition;
            foreach (var b in _boards)
            {
                if (b.Drawn || !IsInstanceValid(b.Node)) continue; float d2 = (b.At ??= b.Node.GlobalPosition).DistanceSquaredTo(eye);
                if (b.Plan == null) { if (d2 < soon) { soon = d2; plan = b; } } else if (!b.Plan.IsCompleted) busy = true; else if (d2 < best) { best = d2; next = b; }
            }
            if (plan != null && !busy) Plan(plan);   // (the nearest first; all of them in the end)
            if (next != null) { long z0 = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0; Draw(next); if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("(zone map drawn)", z0); }
        }
        if (_wait >= 10)
            foreach (var b in _boards.Where(x => x.Vp != null && x.Drawn && !x.ReadBack && Engine.GetFramesDrawn() > x.DrawnFrame + 1).Take(2).ToList())
            {
                b.ReadBack = true;
                Image img; using (ScpcbD.Core.LoadProf.T("ZM.GetImage")) img = b.Vp.GetTexture().GetImage();
                if (img == null) continue;   // headless: nothing was drawn
                b.Baking = System.Threading.Tasks.Task.Run(() =>
                {
                    img.GenerateMipmaps();
                    // two faces a stand: block-compressed (a quarter of the memory), if this build can
                    if (_canCompress) img.Compress(Image.CompressMode.S3Tc, Image.CompressSource.Srgb); else img = TexStore.Compressed(img);   // (the released game: our own)
                    return img;
                });
            }
        if (_wait >= 10)
            foreach (var b in _boards)
            {
                if (b.Baking is not { IsCompleted: true } done) continue;
                b.Baking = null;
                if (done.IsFaulted || b.Vp == null) continue;
                var still = ImageTexture.CreateFromImage(done.Result);
                b.Tex = still; b.Mat.AlbedoTexture = still; b.Mat.EmissionTexture = still;
                b.Vp.QueueFree(); b.Vp = null;
            }
        using (ScpcbD.Core.LoadProf.T("ZM.Tick")) Tick();
        Test();
    }

    int _testFrame;
    /// <summary>--zonemaptest=DIR[:i]: stands in front of board i, shoots the wall, opens it, shoots that and
    /// the map texture, then quits.</summary>
    void Test()
    {
        var arg = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--zonemaptest="));
        if (arg == null || _boards.Count == 0) return;
        string v = arg[14..]; int cut = v.LastIndexOf(':');
        bool hasI = cut > 1 && int.TryParse(v[(cut + 1)..], out int ii);
        string dir = hasI ? v[..cut] : v; int i = hasI ? int.Parse(v[(cut + 1)..]) % _boards.Count : 0;
        if (v.EndsWith(":ez")) { dir = v[..^3]; i = System.Math.Max(0, _boards.FindIndex(x => x.Zone == 2)); }
        var b = _boards[i];
        _testFrame++;
        // --wingsigns: up to eight wing signs instead, each from where someone walking up would see it
        if (CmdArgs.All.Contains("--wingsigns"))
        {
            int k = (_testFrame - 30) / 40, ph = (_testFrame - 30) % 40, step = Mathf.Max(1, _signs.Count / 8); if (_testFrame < 30) return;
            if (k >= 8 || k * step >= _signs.Count) { GD.Print($"wingsigns: {_signs.Count} in the map"); GetTree().Quit(); return; }
            var (sn, nm) = _signs[k * step]; var m = sn.GlobalBasis.Z; var side = new Vector3(-m.Z, 0, m.X);
            if (ph == 0) { var feet0 = sn.GlobalPosition + m * 1.9f + side * 0.5f; var f0 = GetWorld3D().DirectSpaceState.Cast(Ray.Q(feet0, feet0 + Vector3.Down * 3f, 1u)); feet0.Y = (f0.Count > 0 ? ((Vector3)f0["position"]).Y : feet0.Y - 1.9f) + 0.05f; Player.Teleport(feet0, Mathf.Atan2(m.X, m.Z)); Player.PitchDeg = 0; }
            if (ph == 36) { System.IO.Directory.CreateDirectory(dir); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"sign{k}_{nm}.png")); }
            return;
        }
        if (_testFrame == 30)
        {
            var n = b.Node.GlobalBasis.Z; n = new Vector3(n.X, 0, n.Z).Normalized();
            var sp = GetWorld3D().DirectSpaceState;
            var fh = sp.Cast(Ray.Q(b.Node.GlobalPosition + n * 0.1f, b.Node.GlobalPosition + n * 2.2f, 1u));
            float back = fh.Count == 0 ? 1.7f : Mathf.Min(1.7f, ((Vector3)fh["position"] - b.Node.GlobalPosition).Length() - 0.4f);
            var feet = b.Node.GlobalPosition + n * back;
            var fl = sp.Cast(Ray.Q(feet, feet + Vector3.Down * 3f, 1u));
            feet.Y = (fl.Count > 0 ? ((Vector3)fl["position"]).Y : b.Node.GlobalPosition.Y - 1.55f) + 0.05f;
            Player.Teleport(feet, Mathf.Atan2(n.X, n.Z));
            Player.PitchDeg = CmdArgs.All.Contains("--zonemapdown") ? 30 : 0;   // to see the crate under it
            GD.Print($"zonemaptest: board {i}/{_boards.Count} {ZoneShort[b.Zone]} in {b.Room.Template.Name} ({(b.Node.GetParent()?.Name == "ZoneMapStand" ? "stand" : "wall")}), reader {back:0.0} m off, facing {-n}");
        }
        if (_testFrame == 285) GD.Print($"zonemaptest: {Engine.GetFramesPerSecond()} fps facing the board");
        if (_testFrame == 290) { System.IO.Directory.CreateDirectory(dir); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"zonemap_wall{i}.png")); Open(b); }
        if (_testFrame == 300)
        {
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(dir, $"zonemap_view{i}.png"));
            b.Tex!.GetImage().SavePng(System.IO.Path.Combine(dir, $"zonemap_tex{i}.png"));
            GetTree().Quit();
        }
    }

    // ---------------------------------------------------------------- placing

    static int StableHash(string s) { unchecked { int h = 23; foreach (char c in s) h = h * 31 + c; return h; } }

    void Place()
    {
        var layout = Facility.Layout;
        var rng = new System.Random(StableHash(Seed + "zonemaps"));
        var space = GetWorld3D().DirectSpaceState;
        foreach (var reg in layout.Regions)
        {
            var cands = layout.Rooms.Where(r => r.Region == reg.Id && r.Y == 0 && Plain.Contains(r.Template.Name)).OrderBy(r => r.GridX * 1000 + r.GridY).ToList();
            // a room near the region's middle first, then any that will take a board
            var mid = new Vector2(reg.X0 + reg.W / 2f, reg.Y0 + reg.H / 2f);
            // one board per region near its middle; half the regions get a second, well away from the first
            // (user 2026-12-13: "slightly more common"). About two in five come with a supply crate under them.
            int want = rng.NextDouble() < 0.5 ? 2 : 1;
            var placed = new List<RoomInstance>();
            foreach (var r in cands.OrderBy(r => new Vector2(r.GridX, r.GridY).DistanceTo(mid) + (float)rng.NextDouble() * 4f))
            {
                if (placed.Count >= want) break;
                if (placed.Any(o => Mathf.Abs(o.GridX - r.GridX) + Mathf.Abs(o.GridY - r.GridY) < 3)) continue;
                // a two-sided stand in the middle of the room (user 2026-12-13), off the walking lines; a wall if there's no room
                var w = Wall(space, r);
                if (CmdArgs.All.Contains("--zonemapprobe")) GD.Print($"zmprobe {reg.Label} {r.Template.Name} ({r.GridX},{r.GridY}): wall {(w is { } pw ? pw.at.ToString("0.00") : "-")} stand {(Stand(space, r) is { } ps ? ps.at.ToString("0.00") : "-")}");
                if (Stand(space, r) is { } st) { AddStand(r, reg.Type, st.at, st.along); }
                else if (w is { } ww) AddBoard(r, reg.Type, ww.at, ww.normal);
                else continue;
                placed.Add(r);
                if (w is { } cw && rng.NextDouble() < 0.4) SupplyCrate(r, cw.at, cw.normal, rng);
            }
            if (reg.Wings.Count > 0) WingSigns(space, reg, cands.Except(placed).ToList());
        }
        // every tram station: a two-sided stand on the platform, just north of where the tram sets passengers down
        // (user 2026-12-19: "put zone maps at tram stations as well")
        foreach (var h in layout.TramHubs)
        {
            var r0 = h.Rooms.FirstOrDefault(r => r.GridX == h.X0 && r.GridY == h.Y0) ?? h.Rooms.FirstOrDefault();
            if (r0 == null || !Facility.RoomNodes.TryGetValue(r0, out var rn) || rn.GetNodeOrNull<Node3D>("TramHall") is not { } hall) continue;
            int zt = h.Region >= 0 && h.Region < layout.Regions.Count ? layout.Regions[h.Region].Type : h.Zone;
            var at = hall.GlobalTransform * new Vector3(0, 0, -3.0f);
            var along = (hall.GlobalBasis * Vector3.Right) with { Y = 0 };
            AddStand(r0, zt, at, along.Normalized());
        }
        if (CmdArgs.All.Contains("--zonemaplog"))
            foreach (var r in layout.Rooms.Where(r => MapGenerator.IsAnnex(r.Template)).Take(12))
                GD.Print($"zonemap annex {r} adj [{string.Join(", ", r.Adjacent.Select(a => a?.ToString() ?? "-"))}]");
        if (CmdArgs.All.Contains("--zonemapverify")) Verify(space);
        if (CmdArgs.All.Contains("--zonemaplog"))
            foreach (var b in _boards) GD.Print($"zonemap: {ZoneShort[b.Zone]} {(b.Node.GetParent()?.Name == "ZoneMapStand" ? "stand" : "wall")} board in {b.Room.Template.Name} ({b.Room.GridX},{b.Room.GridY}) at {(b.Node.GlobalPosition / Units.BlitzToMeters).ToString("0.0")} faces {b.Node.GlobalBasis.Z.ToString("0")}");
    }

    /// <summary>--zonemapverify: every pair of neighbouring ground-floor rooms, the map's "joined" against the walls
    /// themselves (short rays across their shared edge at waist height, closed doors ignored).</summary>
    int _vOpen;
    void Verify(PhysicsDirectSpaceState3D space)
    {
        var mc = new MapCanvas { Layout = Facility.Layout };
        int pairs = 0, bad = 0;
        var done = new HashSet<(RoomInstance, RoomInstance)>();
        foreach (var r in Facility.Layout.Rooms.Where(r => r.Y == 0 && !MapGenerator.IsAnnex(r.Template)))
            foreach (var a in r.Adjacent)
            {
                if (a == null || a.Y != 0 || MapGenerator.IsAnnex(a.Template) || done.Contains((a, r))) continue;
                done.Add((r, a)); pairs++;
                var ca = Units.FromBlitz(r.X, r.Y, r.Z); var cb = Units.FromBlitz(a.X, a.Y, a.Z);
                var mid = (ca + cb) / 2 + Vector3.Up * 1.0f; var dir = (cb - ca) with { Y = 0 }; dir = dir.Normalized();
                bool open = false;
                foreach (float side in new[] { 0f, -0.4f, 0.4f })
                {
                    var off = dir.Cross(Vector3.Up) * side;
                    if (space.CastClear(Ray.Q(mid + off - dir * 1.5f, mid + off + dir * 1.5f, 1u))) { open = true; break; }
                }
                bool map = mc.Joined(r, a); if (open) _vOpen++;
                if (open != map) { bad++; GD.Print($"zonemapverify: {r.Template.Name} ({r.GridX},{r.GridY}) - {a.Template.Name} ({a.GridX},{a.GridY}): map {(map ? "joined" : "apart")}, walls {(open ? "open" : "closed")}"); }
            }
        GD.Print($"zonemapverify: {pairs} neighbouring pairs, {bad} disagree, {_vOpen} open by the walls");
        // open to each other by the walls, but not neighbours in the layout (the map can't draw those)
        var rooms = Facility.Layout.Rooms.Where(r => r.Y == 0 && !MapGenerator.IsAnnex(r.Template)).ToList();
        var byCell = rooms.GroupBy(r => (r.GridX, r.GridY)).ToDictionary(g => g.Key, g => g.First());
        int hidden = 0;
        foreach (var r in rooms)
            foreach (var (dx, dy) in new[] { (1, 0), (0, 1) })
            {
                if (!byCell.TryGetValue((r.GridX + dx, r.GridY + dy), out var a) || r.Adjacent.Contains(a)) continue;
                var ca = Units.FromBlitz(r.X, r.Y, r.Z); var cb = Units.FromBlitz(a.X, a.Y, a.Z);
                var mid = (ca + cb) / 2 + Vector3.Up * 1.0f; var dir = ((cb - ca) with { Y = 0 }).Normalized();
                if (space.CastClear(Ray.Q(mid - dir * 1.5f, mid + dir * 1.5f, 1u)))
                { hidden++; GD.Print($"zonemapverify: OPEN but not adjacent: {r.Template.Name} ({r.GridX},{r.GridY}) - {a.Template.Name} ({a.GridX},{a.GridY})"); }
            }
        GD.Print($"zonemapverify: {hidden} open pairs the layout doesn't link");
        // annex rooms: drawn at their cell; is the module really there?
        if (ScpcbD.Annex.Annex.Current is { } ax)
            foreach (var r in Facility.Layout.Rooms.Where(r => MapGenerator.IsAnnex(r.Template) && r.Template.Name != MapGenerator.HallName))
            {
                string num = r.Template.Name[MapGenerator.AnnexPrefix.Length..];
                var m = ax.Modules.Find(x => x.Number == num);
                var c = Units.FromBlitz(r.X, r.Y, r.Z);
                string at = m == null ? "NO MODULE" : $"module {(m.Root.GlobalPosition - c).Length():0.0} m from the cell centre";
                var adj = string.Join(" ", r.Adjacent.Where(q => q != null).Select(q => $"{q!.Template.Name}({q.GridX},{q.GridY})"));
                GD.Print($"zonemapverify annex {num} cell ({r.GridX},{r.GridY}) {at}; entrance via [{adj}]");
            }
        // every ground-floor room drawn on exactly one board
        for (int z = 0; z < 3; z++)
        {
            var c = new MapCanvas { Layout = Facility.Layout, Zone = z };
            var drawn = c.DrawnRooms();
            var want = rooms.Where(r => !r.Template.Name.StartsWith("checkpoint") && c.ZoneOfPublic(r) == z).ToList();
            var missing = want.Where(r => !drawn.Contains(r)).ToList();
            GD.Print($"zonemapverify: {ZoneShort[z]} {want.Count} rooms, {missing.Count} not drawn: {string.Join(", ", missing.Take(12).Select(r => $"{r.Template.Name} ({r.GridX},{r.GridY}) region {c.RegionOfPublic(r)}"))}");
        }
    }

    const float BoardW = 1.6f, BoardH = 1.07f;

    /// <summary>Everything the facility's lootable spots may hold (the storage rooms' shelves and the tram hubs),
    /// with their weights: a supply crate under a map board rolls from all of it (user 2026-12-13).</summary>
    static readonly (string name, string temp, int w)[] CrateLoot =
        new[] { StorageRoomSpecs.Racks, StorageRoomSpecs.Lockers, StorageRoomSpecs.Hazmat, StorageRoomSpecs.Equip, StorageRoomSpecs.Archive }
            .SelectMany(StorageRoomSpecs.Loot).Concat(TramHubSpecs.Loot).ToArray();

    public static bool CrateLog;
    /// <summary>The map room's other version: an olive supply crate against the wall under the board, with 1-3
    /// things on its lid. (Only a new game spawns them: a loaded save has its own items.)</summary>
    void SupplyCrate(RoomInstance r, Vector3 at, Vector3 n, System.Random rng)
    {
        var parent = Facility.RoomNodes.TryGetValue(r, out var rn) ? rn : (Node3D)this;
        var space = GetWorld3D().DirectSpaceState;
        var down = space.Cast(Ray.Q(at + n * 0.5f, at + n * 0.5f + Vector3.Down * 3f, 1u));
        if (down.Count == 0) return;
        float floor = ((Vector3)down["position"]).Y;
        var t = n.Cross(Vector3.Up).Normalized();
        var root = new Node3D { Name = "SupplyCrate" };
        parent.AddChild(root);
        root.GlobalTransform = new Transform3D(Basis.LookingAt(-n, Vector3.Up), new Vector3(at.X, floor, at.Z) + n * 0.3f + t * (rng.NextDouble() < 0.5 ? -0.35f : 0.35f));
        var kit = new ScpcbD.Annex.AnnexKit(root);
        var olive = ScpcbD.Annex.AnnexKit.Mat("whitewall.jpg", new Color(0.36f, 0.4f, 0.26f));
        var steel = ScpcbD.Annex.AnnexKit.Mat("whitewall.jpg", new Color(0.55f, 0.56f, 0.55f));
        const float W = 0.8f, H = 0.5f, D = 0.5f;
        kit.Box(new Vector3(0, H / 2, 0), new Vector3(W, H, D), olive, 1f, false);
        kit.Box(new Vector3(0, H + 0.015f, 0), new Vector3(W + 0.03f, 0.03f, D + 0.03f), olive, 1f, false);           // the lid's lip
        foreach (float x in new[] { -W / 2 + 0.06f, W / 2 - 0.06f })
            kit.Box(new Vector3(x, H / 2, D / 2 + 0.006f), new Vector3(0.05f, H - 0.04f, 0.01f), steel, 1f, false);      // corner straps
        kit.Box(new Vector3(0, H * 0.6f, D / 2 + 0.003f), new Vector3(0.28f, 0.08f, 0.004f), ScpcbD.Annex.AnnexKit.Flat(new Color(0.85f, 0.75f, 0.2f)), 1f, false);   // stencil tag
        kit.Collider(new Vector3(0, (H + 0.03f) / 2, 0), new Vector3(W + 0.03f, H + 0.03f, D + 0.03f));
        // a loaded save already has the crate's loot, but the rolls are still made: they share the placement rng, and
        // skipping them moved every later board and crate to other rooms on a reload (user 2026-12-18: "the map and
        // its board was gone as well as a box that had items on top of it")
        int total = CrateLoot.Sum(l => l.w), count = 1 + rng.Next(3);
        for (int i = 0; i < count; i++)
        {
            int pick = 1 + rng.Next(total), acc = 0;
            foreach (var (name, temp, w) in CrateLoot)
            {
                if ((acc += w) < pick) continue;
                var p = root.GlobalTransform * new Vector3(-W / 2 + 0.17f + i * (W - 0.34f) / 2, H + 0.06f, (float)rng.NextDouble() * 0.16f - 0.08f);
                var b = p / Units.BlitzToMeters;
                if (!FromSave) Facility.SpawnItem(name, temp, b.X, b.Y, -b.Z);
                if (CrateLog) GD.Print($"zonemap crate in {r.Template.Name} ({r.GridX},{r.GridY}): {name}");
                break;
            }
        }
    }

    const float SignW = 1.3f, SignH = 0.42f;
    static readonly Dictionary<Wing, StandardMaterial3D> _signBand = new();
    static StandardMaterial3D? _signPlate;
    public static int SignCount;
    readonly List<(Node3D node, string name)> _signs = new();
    /// <summary>Layout 15: signs that name the wing, where people come into it: by the ways into the region and by the line
    /// between two wings, and one about its middle.</summary>
    void WingSigns(PhysicsDirectSpaceState3D space, ZoneRegion g, List<RoomInstance> rooms)
    {
        foreach (var w in g.Wings)
        {
            var ins = g.Ports.Where(p => p.x >= w.X0 && p.x <= w.X1).Select(p => new Vector2(p.x, p.y)).ToList();
            float midY = g.Y0 + g.H / 2f;
            if (w.X0 > g.X0) ins.Add(new Vector2(w.X0, midY));
            if (w.X1 < g.X1) ins.Add(new Vector2(w.X1, midY));
            ins.Add(new Vector2((w.X0 + w.X1) / 2f, midY));
            var mine = rooms.Where(r => r.GridX >= w.X0 && r.GridX <= w.X1).ToList(); var had = new List<RoomInstance>();
            foreach (var at in ins)
            {
                if (had.Count >= 4) break;
                foreach (var r in mine.OrderBy(r => new Vector2(r.GridX, r.GridY).DistanceSquaredTo(at)).ThenBy(r => r.GridX * 1000 + r.GridY).Take(8))
                {
                    if (had.Any(o => Mathf.Abs(o.GridX - r.GridX) + Mathf.Abs(o.GridY - r.GridY) < 3)) continue;
                    if (Wall(space, r, SignW, SignH, 1.9f) is not { } s) continue;
                    Sign(r, g, w.Wing, s.at, s.normal); had.Add(r); break;
                }
            }
        }
    }
    void Sign(RoomInstance r, ZoneRegion g, Wing w, Vector3 at, Vector3 n)
    {
        var node = new Node3D { Name = "WingSign" };
        (Facility.RoomNodes.TryGetValue(r, out var rn) ? rn : (Node3D)this).AddChild(node);
        node.GlobalTransform = new Transform3D(Basis.LookingAt(-n, Vector3.Up), at + n * 0.012f);
        if (_signPlate == null || !IsInstanceValid(_signPlate)) { _signPlate = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.86f, 0.82f), Roughness = 0.6f, EmissionEnabled = true, Emission = new Color(0.86f, 0.86f, 0.82f), EmissionEnergyMultiplier = 0.05f }; _signBand.Clear(); }
        if (!_signBand.TryGetValue(w, out var band)) _signBand[w] = band = new StandardMaterial3D { AlbedoColor = MapCanvas.WingColor(w).Darkened(0.1f), Roughness = 0.7f, EmissionEnabled = true, Emission = MapCanvas.WingColor(w), EmissionEnergyMultiplier = 0.08f };
        node.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(SignW, SignH, 0.02f) }, MaterialOverride = _signPlate });
        node.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.16f, SignH - 0.05f, 0.01f) }, MaterialOverride = band, Position = new Vector3(-SignW / 2 + 0.105f, 0, 0.012f) });
        void Line(string t, float y, int px, Color c) => node.AddChild(new Label3D { Text = t, FontSize = px, PixelSize = 0.0016f, OutlineSize = 0, Shaded = true, Modulate = c, HorizontalAlignment = HorizontalAlignment.Left, Position = new Vector3(-SignW / 2 + 0.23f, y, 0.0125f), VisibilityRangeEnd = 22 });
        Line(Wings.Title(w), 0.075f, 100, new Color(0.05f, 0.05f, 0.06f)); Line($"WING   {g.Label}", -0.105f, 62, new Color(0.12f, 0.12f, 0.13f));
        SignCount++; _signs.Add((node, $"{g.Label}_{w}"));
        if (CmdArgs.All.Contains("--zonemaplog")) GD.Print($"wingsign: {g.Label} {w} in {r.Template.Name} ({r.GridX},{r.GridY}) at {at:0.00} n {n:0.0}");
    }

    /// <summary>A flat stretch of wall in the room for a 1.6 m board at eye height, away from doors.</summary>
    // the spots found on the last map, for a reload of it (0.4 s of rays at the same walls)
    static string _spotsOf = ""; static readonly Dictionary<(int, int, float, float, float), (Vector3, Vector3)?> _spots = new();
    (Vector3, Vector3)? Spot(RoomInstance r, int kind, float a, float b, float c, System.Func<(Vector3, Vector3)?> find)
    {
        if (Facility.MapKey == "") return find(); if (_spotsOf != Facility.MapKey) { _spots.Clear(); _spotsOf = Facility.MapKey; }
        var key = (r.Index, kind, a, b, c); return _spots.TryGetValue(key, out var had) ? had : _spots[key] = find();
    }
    (Vector3 at, Vector3 normal)? Wall(PhysicsDirectSpaceState3D space, RoomInstance r, float bw = BoardW, float bh = BoardH, float eye = 1.55f) => Spot(r, 0, bw, bh, eye, () => FindWall(space, r, bw, bh, eye));
    (Vector3 at, Vector3 normal)? FindWall(PhysicsDirectSpaceState3D space, RoomInstance r, float bw, float bh, float eye)
    {
        float k = Units.BlitzToMeters;
        var c = Units.FromBlitz(r.X, r.Y, r.Z) + Vector3.Up * eye;
        (Vector3, Vector3)? best = null; float bestScore = float.MaxValue;
        for (int a = 0; a < 16; a++)
        {
            float ang = a * Mathf.Tau / 16;
            var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var hit = space.Cast(Ray.Q(c, c + d * 3.4f * k, 1u));
            if (hit.Count == 0) continue;
            var p0 = (Vector3)hit["position"]; var n = (Vector3)hit["normal"];
            if (Mathf.Abs(n.Y) > 0.15f || c.DistanceTo(p0) < 0.8f) continue;
            n = new Vector3(n.X, 0, n.Z).Normalized();
            var t = n.Cross(Vector3.Up).Normalized();
            // the board's whole face against the plane: corners and edges
            bool flat = true;
            foreach (float u in new[] { -0.5f, 0f, 0.5f })
                foreach (float v in new[] { -0.5f, 0.5f })
                {
                    var q = p0 + t * (u * (bw + 0.15f)) + Vector3.Up * (v * (bh + 0.1f));
                    var from = q + n * 0.4f;
                    var h2 = space.Cast(Ray.Q(from, q - n * 0.1f, 1u));
                    if (h2.Count == 0 || Mathf.Abs(((Vector3)h2["position"] - q).Dot(n)) > 0.04f || ((Vector3)h2["normal"]).Dot(n) < 0.95f) { flat = false; break; }
                    // and open air in front of it
                    if (space.CastHits(Ray.Q(q + n * 0.03f, q + n * 0.6f, 1u))) { flat = false; break; }
                }
            if (!flat) continue;
            // inside the room's own cell, and clear of doorways
            var pb = p0 / k;
            if (Mathf.Abs(pb.X - r.X) > 3.9f || Mathf.Abs(-pb.Z - r.Z) > 3.9f) continue;
            if (Facility.Doors.Any(dn => dn.GlobalPosition.DistanceTo(p0) < 1.9f)) continue;
            float score = Mathf.Abs(c.DistanceTo(p0) - 2.6f) + (Mathf.Abs(d.Dot(-n)) < 0.97f ? 1.5f : 0f);
            if (score < bestScore) { bestScore = score; best = (p0, n); }
        }
        return best;
    }

    const float StandW = 1.2f, StandH = 0.8f, StandBottom = 1.05f, StandT = 0.06f;
    MapCanvas? _joins;

    /// <summary>A spot near the room's middle for a freestanding board (StandW wide, facing both ways across
    /// <c>along</c>): clear of the lines from the middle out through each open side (where people walk and NPCs
    /// route), of doors and of the walls, with room to stand and read each face.</summary>
    (Vector3 at, Vector3 along)? Stand(PhysicsDirectSpaceState3D space, RoomInstance r) => Spot(r, 1, 0, 0, 0, () => FindStand(space, r));
    (Vector3 at, Vector3 along)? FindStand(PhysicsDirectSpaceState3D space, RoomInstance r)
    {
        var c0 = Units.FromBlitz(r.X, r.Y, r.Z);
        var down = space.Cast(Ray.Q(c0 + Vector3.Up * 1.5f, c0 + Vector3.Down * 1f, 1u));
        if (down.Count == 0) return null;
        var c = c0 with { Y = ((Vector3)down["position"]).Y };
        _joins ??= new MapCanvas { Layout = Facility.Layout };
        var lanes = r.Adjacent.Where(a => a != null && a.Y == r.Y && _joins.Joined(r, a))
            .Select(a => (Units.FromBlitz(a!.X, a.Y, a.Z) - c0) with { Y = 0 }).Where(d => d.LengthSquared() > 0.01f).Select(d => d.Normalized()).ToList();
        if (lanes.Count == 0) return null;
        static float SegSeg2D(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
        {
            float best = float.MaxValue;
            for (int i = 0; i <= 12; i++) { var p = p1.Lerp(p2, i / 12f); var qd = q2 - q1; float t = Mathf.Clamp((p - q1).Dot(qd) / qd.LengthSquared(), 0, 1); best = Mathf.Min(best, p.DistanceTo(q1 + qd * t)); }
            return best;
        }
        float Clear(Vector3 from, Vector3 dir, float max) { var h = space.Cast(Ray.Q(from, from + dir * max, 1u)); return h.Count == 0 ? max : ((Vector3)h["position"] - from).Length(); }
        (Vector3, Vector3)? best = null; float bestD = float.MaxValue;
        foreach (var along in new[] { Vector3.Right, Vector3.Back })
        {
            var nrm = along.Cross(Vector3.Up);
            foreach (float oa in new[] { 0f, 0.9f, -0.9f, 1.4f, -1.4f, 1.9f, -1.9f })
                foreach (float on in new[] { 0.75f, -0.75f, 1.05f, -1.05f, 1.4f, -1.4f, 1.8f, -1.8f })
                {
                    var p = c + along * oa + nrm * on;
                    float dist = new Vector2(oa, on).Length();
                    if (dist >= bestD) continue;
                    var e1 = p - along * (StandW / 2 + 0.08f); var e2 = p + along * (StandW / 2 + 0.08f);
                    var a2 = new Vector2(e1.X, e1.Z); var b2 = new Vector2(e2.X, e2.Z);
                    // off every walking line (0.65 m: an NPC's body and a little)
                    if (lanes.Any(l => SegSeg2D(a2, b2, new Vector2(c.X, c.Z), new Vector2(c.X + l.X * 9, c.Z + l.Z * 9)) < 0.65f)) continue;
                    if (Facility.Doors.Any(d => d.GlobalPosition.DistanceTo(p) < 2.2f)) continue;
                    // open floor under it, nothing where it stands, and room in front of each face to read it
                    bool ok = true;
                    foreach (float u in new[] { -0.5f, 0f, 0.5f })
                    {
                        var q = p + along * (u * (StandW + 0.16f));
                        var fl = space.Cast(Ray.Q(q + Vector3.Up * 0.5f, q + Vector3.Down * 0.4f, 1u));
                        if (fl.Count == 0 || Mathf.Abs(((Vector3)fl["position"]).Y - c.Y) > 0.15f) { ok = false; break; }
                        foreach (float h in new[] { 0.3f, 1.0f, 1.7f })
                            if (Clear(q + Vector3.Up * h, nrm, 0.85f) < 0.85f || Clear(q + Vector3.Up * h, -nrm, 0.85f) < 0.85f) { ok = false; break; }
                        if (!ok) break;
                    }
                    if (!ok) continue;
                    foreach (float h in new[] { 0.3f, 1.0f, 1.7f })
                        if (Clear(e1 + Vector3.Up * h, along, StandW + 0.16f) < StandW + 0.16f) { ok = false; break; }
                    if (!ok) continue;
                    best = (p, along); bestD = dist;
                }
        }
        return best;
    }

    /// <summary>The freestanding board: a framed panel on two posts and feet, a map on each face (each turned
    /// for whoever reads that side).</summary>
    void AddStand(RoomInstance r, int zone, Vector3 at, Vector3 along)
    {
        var parent = Facility.RoomNodes.TryGetValue(r, out var rn) ? rn : (Node3D)this;
        var root = new Node3D { Name = "ZoneMapStand" };
        parent.AddChild(root);
        var nrm = along.Cross(Vector3.Up);
        root.GlobalTransform = new Transform3D(Basis.LookingAt(-nrm, Vector3.Up), at);   // local +Z = nrm, +X = along
        var kit = new ScpcbD.Annex.AnnexKit(root);
        var steel = ScpcbD.Annex.AnnexKit.Mat("whitewall.jpg", new Color(0.2f, 0.2f, 0.21f));
        float midY = StandBottom + StandH / 2;
        kit.Box(new Vector3(0, midY, 0), new Vector3(StandW + 0.08f, StandH + 0.08f, StandT), steel, 1f, false);   // the frame
        foreach (float x in new[] { -StandW / 2 + 0.05f, StandW / 2 - 0.05f })
        {
            kit.Box(new Vector3(x, StandBottom / 2, 0), new Vector3(0.05f, StandBottom - 0.02f, 0.05f), steel, 1f, false);   // posts
            kit.Box(new Vector3(x, 0.02f, 0), new Vector3(0.08f, 0.04f, 0.5f), steel, 1f, false);                            // feet
        }
        kit.Collider(new Vector3(0, (StandBottom + StandH + 0.08f) / 2, 0), new Vector3(StandW + 0.1f, StandBottom + StandH + 0.08f, 0.08f));
        // a map on each face: AddBoard's panel (its own frame hidden in the stand's)
        foreach (float sgn in new[] { 1f, -1f })
            AddBoard(r, zone, at + Vector3.Up * midY + nrm * sgn * (StandT / 2 - 0.03f + 0.001f), nrm * sgn, StandW, StandH, root);
    }

    void AddBoard(RoomInstance r, int zone, Vector3 at, Vector3 n) => AddBoard(r, zone, at, n, BoardW, BoardH, null);
    void AddBoard(RoomInstance r, int zone, Vector3 at, Vector3 n, float bw, float bh, Node3D? under)
    {
        var parent = under ?? (Facility.RoomNodes.TryGetValue(r, out var rn) ? rn : (Node3D)this);
        var node = new Node3D { Name = "ZoneMap" };
        parent.AddChild(node);
        node.GlobalTransform = new Transform3D(Basis.LookingAt(-n, Vector3.Up), at + n * 0.03f);

        // the reader faces into the board (-n): that way is up on it. (The viewport itself is made when the camera comes near,
        // Draw: one made here took its 1800 x 1200 picture's video memory at once, and one never drawn was never in the
        // tree, so nothing freed it - 84 boards, ~750 MB, more on every load until the card was full; crash report 2026-12-22.)
        var f = -n with { Y = 0 };
        int rot = Mathf.Abs(f.X) > Mathf.Abs(f.Z) ? (f.X > 0 ? 1 : 3) : (f.Z < 0 ? 0 : 2);

        // blank (the map's own background) until it's drawn
        var mat = new StandardMaterial3D { AlbedoColor = new Color(0.07f, 0.09f, 0.11f), EmissionEnabled = true, EmissionEnergyMultiplier = 0.35f, Roughness = 0.6f };
        node.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(bw, bh) }, MaterialOverride = mat, Position = new Vector3(0, 0, 0.012f) });
        if (under == null)
        {
            var frame = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.16f, 0.17f), Roughness = 0.8f, Metallic = 0.3f };
            node.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(bw + 0.1f, bh + 0.1f, 0.03f) }, MaterialOverride = frame, Position = new Vector3(0, 0, -0.004f) });
        }
        _boards.Add(new Board { Room = r, Zone = zone, Node = node, Rot = rot, Mat = mat });
        Spots.Add((node, zone));
    }

    /// <summary>--zonemap-labelcheck=N: lays out every zone's board, each way up, for N seeds without drawing, and
    /// reports texts that overlap each other, labels over another room's square, and labels that found no free spot.
    /// Returns the number of problem boards.</summary>
    internal static ulong TextHash = 1469598103934665603UL;
    public static int LabelCheck(FacilityLayout layout, string seed, ref int boards, ref int hubsShown)
    {
        int bad = 0;
        var ways = new List<(RoomInstance cp, int from, int to)>();
        for (int zone = 0; zone < 3; zone++)
            for (int rot = 0; rot < 4; rot++)
            {
                var here = layout.Rooms.FirstOrDefault(r => r.Y == 0 && Plain.Contains(r.Template.Name) && r.Region >= 0 && r.Region < layout.Regions.Count && layout.Regions[r.Region].Type == zone);
                if (here == null) continue;
                var c = new MapCanvas { Layout = layout, Zone = zone, Here = here, Rot = rot, Size = new Vector2(1800, 1200), Dry = true };
                c.LoadFont();
                c.Paint(); foreach (var (tx, rc, _) in c.Texts) foreach (char ch in $"{tx}{rc.Position.X:0.00},{rc.Position.Y:0.00},{rc.Size.X:0.00};") { TextHash ^= ch; TextHash *= 1099511628211UL; }
                boards++;
                if (rot == 0) { hubsShown += c.Texts.Count(t => t.text == "TRAM"); ways.AddRange(c.Ways); foreach (var st in c.Stubs) GD.Print($"zonemap-stub {seed} {st}"); }
                var probs = new List<string>();
                var t = c.Texts;
                for (int i = 0; i < t.Count; i++)
                    for (int j = i + 1; j < t.Count; j++)
                        if (t[i].rect.Intersects(t[j].rect) && t[i].rect.Intersection(t[j].rect).Area > 4)
                            probs.Add($"'{t[i].text}' x '{t[j].text}'");
                foreach (var (text, rect, owner) in t)
                    foreach (var (sqOwner, sq) in c.Squares)
                        if (sqOwner != owner && rect.Intersects(sq) && rect.Intersection(sq).Area > 4)
                            probs.Add($"'{text}' over the {Classify(sqOwner).label} square");
                foreach (var cr in c.Crowded) probs.Add($"'{cr}' crowded");
                if (probs.Count > 0) { bad++; GD.Print($"zonemap-labels {seed} {ZoneShort[zone]} rot {rot}: {string.Join("; ", probs.Distinct().Take(8))}"); }
                c.Free();
            }
        // each checkpoint names a zone, and that zone's board names this one back
        string L(int g) => g >= 0 ? layout.Regions[g].Label : "?";
        foreach (var (cp, from, to) in ways)
            if (to < 0 || !ways.Contains((cp, to, from))) { bad++; GD.Print($"zonemap-ways {seed} {cp.Template.Name} ({cp.GridX},{cp.GridY}): {L(from)} says {L(to)}, no way back named"); }
        GD.Print($"zonemap-ways {seed}: {ways.Count} checkpoint labels: " + string.Join(" ", ways.Take(8).Select(w => $"{L(w.from)}>{L(w.to)}")));
        return bad;
    }

    // ---------------------------------------------------------------- reading

    void Tick()
    {
        bool down = Input.IsMouseButtonPressed(MouseButton.Left);
        bool click = down && !_clickWas && Input.MouseMode == Input.MouseModeEnum.Captured;
        _clickWas = down;
        if (_open != null)
        {
            bool away = _open.Node.GlobalPosition.DistanceTo(Player.Camera.GlobalPosition) > 2.6f * Units.BlitzToMeters;
            if (click || away || Input.IsActionJustPressed(Sn.Of("ui_cancel")) || Player.KillTimer < 0) Close();
            return;
        }
        var cam = Player.Camera;
        var space = GetWorld3D().DirectSpaceState;
        foreach (var b in _boards)
        {
            var to = b.Node.GlobalPosition - cam.GlobalPosition;
            if (to.Length() > 1.4f * Units.BlitzToMeters || to.Normalized().Dot(-cam.GlobalBasis.Z) < 0.85f) continue;
            if (to.Dot(b.Node.GlobalBasis.Z) > 0) continue; // from behind the wall
            if (space.CastHits(Ray.Q(cam.GlobalPosition, b.Node.GlobalPosition + b.Node.GlobalBasis.Z * 0.05f, 1u, new Godot.Collections.Array<Rid> { Player.GetRid() }))) continue;
            if (Interaction != null) Interaction.EventHand = b.Node;
            if (click) Open(b);
            return;
        }
    }

    /// <summary>How near the camera a board gets drawn (the fog's reach is at most ~56 m).</summary>
    const float DrawReach = 64f;

    /// <summary>Its map being laid out, away from the main thread; one board at a time.</summary>
    void Plan(Board b)
    {
        if (b.Plan != null) return; var c = b.Canvas = new MapCanvas { Layout = Facility.Layout, Zone = b.Zone, Here = b.Room, Rot = b.Rot, Size = new Vector2(1800, 1200) }; c.LoadFont();
        b.Plan = System.Threading.Tasks.Task.Run(c.Prepare);
    }

    /// <summary>Its map drawn: the viewport goes into the tree and the board shows it (from the next frame).</summary>
    void Draw(Board b)
    {
        if (b.Drawn) return;
        Plan(b); b.Drawn = true; b.Plan!.Wait(); if (b.Plan.IsFaulted) GD.PushWarning($"zone map: {b.Plan.Exception?.GetBaseException().Message}");
        b.Vp = new SubViewport { Size = new Vector2I(1800, 1200), RenderTargetUpdateMode = SubViewport.UpdateMode.Once, Disable3D = true, TransparentBg = false };
        b.Vp.AddChild(b.Canvas); b.Canvas = null;
        b.DrawnFrame = Engine.GetFramesDrawn();
        AddChild(b.Vp);
        b.Tex = b.Vp.GetTexture();
        b.Mat.AlbedoTexture = b.Tex; b.Mat.EmissionTexture = b.Tex;
        b.Mat.AlbedoColor = Colors.White;
    }

    void Open(Board b)
    {
        Draw(b);
        _open = b;
        _view!.Texture = b.Tex;
        _view.Visible = _dim!.Visible = true;
        Sfx.Play2D(this, "SFX\\Interact\\PickItem0.ogg");
    }

    void Close()
    {
        _open = null;
        _view!.Visible = _dim!.Visible = false;
    }

    // ---------------------------------------------------------------- drawing

    /// <summary>The map itself: the zone's regions in a grid of panels, each with its rooms and corridors.</summary>
    sealed partial class MapCanvas : Control
    {
        public FacilityLayout Layout = null!;
        public int Zone;
        public RoomInstance Here = null!;
        /// <summary>Quarter turns: which way is up on the board. 0 north (-Z), 1 east (+X), 2 south, 3 west: the way
        /// someone reading it faces (user 2026-12-13: "the map oriented correctly depending on where it's placed").</summary>
        public int Rot;
        Font? _font;

        static readonly Color Bg = new(0.07f, 0.09f, 0.11f), Panel = new(0.11f, 0.14f, 0.17f), Line = new(0.62f, 0.66f, 0.68f),
            Ink = new(0.86f, 0.88f, 0.86f), ScpC = new(0.85f, 0.2f, 0.18f), CpC = new(0.95f, 0.78f, 0.15f), ArmC = new(0.3f, 0.55f, 0.95f),
            SecC = new(0.3f, 0.8f, 0.4f), CtlC = new(0.2f, 0.82f, 0.85f), TramC = new(1f, 0.55f, 0.15f), GateC = new(0.95f, 0.95f, 0.95f), LiftC = new(1f, 0.45f, 0.75f), SubC = new(0.35f, 0.5f, 0.95f), LinkC = new(0.55f, 0.85f, 1f), HereC = new(0.72f, 0.3f, 1f);   // purple (user 2026-12-13)

        static Color MarkColor(Mark m) => m switch { Mark.Scp => ScpC, Mark.Checkpoint => CpC, Mark.Armory => ArmC, Mark.Security => SecC, Mark.Control => CtlC, Mark.Tram => TramC, Mark.Gate => GateC, Mark.Lift => LiftC, _ => Line };

        internal static Color WingColor(Wing w) => w switch { Wing.Biological => new(0.5f, 0.78f, 0.2f), Wing.Dangerous => new(0.95f, 0.36f, 0.12f), Wing.Cognitive => new(0.95f, 0.45f, 0.78f), Wing.Anomalous => new(0.3f, 0.55f, 1f), _ => new(0.9f, 0.82f, 0.5f) };

        public override void _Ready() => LoadFont();
        internal void LoadFont()
        {
            if (_font != null) return;
            var fp = GamePaths.Resolve("GFX\\font\\courbd\\Courier New.ttf"); // bold: legible on the wall
            if (System.IO.File.Exists(fp)) { var ff = new FontFile(); ff.LoadDynamicFont(fp); _font = ff; }
            _font ??= ThemeDB.FallbackFont;
        }

        /// <summary>Sizes are given for an 1200x800 map and scaled to the real one.</summary>
        float S => _s != 0 ? _s : _s = Size.Y / 800f; float _s;
        int Px(int size) => Mathf.RoundToInt(size * S);
        float TextW(string s, int size) { if (!_wide.TryGetValue((s, size), out float w)) _wide[(s, size)] = w = _font!.GetStringSize(s, HorizontalAlignment.Left, -1, Px(size)).X; return w; }
        readonly Dictionary<(string, int), float> _wide = new();

        void Text(string s, Vector2 at, int size, Color c, bool centre = false)
        {
            int px = Px(size);
            float w = TextW(s, size);
            var p = centre ? at - new Vector2(w / 2, 0) : at;
            Texts.Add((s, TextRect(s, at, size, centre), _owner));
            if (Dry) return; int line = Mathf.RoundToInt(6 * S);
            void Do() { DrawStringOutline(_font, p, s, HorizontalAlignment.Left, -1, px, line, Bg); DrawString(_font, p, s, HorizontalAlignment.Left, -1, px, c); }
            if (_rec != null) _rec.Add(Do); else Do();
        }
        /// <summary>The box a Text call covers (baseline at at.Y; caps and descenders, the outline's half).</summary>
        Rect2 TextRect(string s, Vector2 at, int size, bool centre)
        {
            float w = TextW(s, size), h = Px(size);
            float x = centre ? at.X - w / 2 : at.X;
            return new Rect2(x - 2, at.Y - h * 0.78f, w + 4, h * 0.98f);
        }

        // ---- dry runs (--zonemap-labelcheck): every draw call goes through these, which draw nothing then
        internal bool Dry;
        // Laid out on another core before anyone's near enough to read it, and only drawn on the main one: a crowded board took a second there,
        // a freeze each time somebody first came near one (user 2026-12-31).
        List<System.Action>? _rec;
        internal void Prepare() { _rec = new(); Paint(); }
        /// <summary>Every text drawn this pass and where (the label check reads it).</summary>
        internal readonly List<(string text, Rect2 rect, RoomInstance? owner)> Texts = new();
        RoomInstance? _owner;   // the room the text being drawn labels
        /// <summary>Room squares and labels that found no free spot this pass.</summary>
        internal readonly List<string> Crowded = new();
        internal readonly List<(RoomInstance owner, Rect2 square)> Squares = new();
        void DRect(Rect2 r, Color c, bool filled = true, float w = -1) { if (Dry) return; if (_rec != null) _rec.Add(() => DrawRect(r, c, filled, w)); else DrawRect(r, c, filled, w); }
        void DLine(Vector2 a, Vector2 b, Color c, float w = -1) { if (Dry) return; if (_rec != null) _rec.Add(() => DrawLine(a, b, c, w)); else DrawLine(a, b, c, w); }
        void DCircle(Vector2 p, float r, Color c) { if (Dry) return; if (_rec != null) _rec.Add(() => DrawCircle(p, r, c)); else DrawCircle(p, r, c); }
        void DArc(Vector2 p, float r, float a0, float a1, int n, Color c, float w = -1) { if (Dry) return; if (_rec != null) _rec.Add(() => DrawArc(p, r, a0, a1, n, c, w)); else DrawArc(p, r, a0, a1, n, c, w); }
        void DPoly(Vector2[] pts, Color c) { if (Dry) return; if (_rec != null) _rec.Add(() => DrawColoredPolygon(pts, c)); else DrawColoredPolygon(pts, c); }
        /// <summary>The whole board, drawn (or in a dry run, laid out).</summary>
        internal void Paint()
        {
            // laid out first without drawing: a label that found no free spot picks before the others the next time round, and the best
            // order is the one drawn (light's six areas share a board: layout 19)
            if (_plannedFor != (Here, Rot, Size))
            {
                _plannedFor = (Here, Rot, Size); bool dry = Dry; Dry = true; _early.Clear();
                var best = new HashSet<string>(); int least = int.MaxValue;
                for (int k = 0; k < 6; k++)
                {
                    Pass(); if (Crowded.Count < least) { least = Crowded.Count; best = new(_early); }
                    if (Crowded.Count == 0) break;
                    _early.UnionWith(Crowded);
                }
                _early = best; Dry = dry;
            }
            Pass();
        }
        readonly List<Vector2> _grid = new(); readonly List<ulong> _near = new();
        HashSet<string> _early = new(); (RoomInstance, int, Vector2) _plannedFor;
        void Pass() { Texts.Clear(); Crowded.Clear(); Squares.Clear(); Ways.Clear(); _Draw2(); }

        string RegionLabel(int id) => id >= 0 && id < Layout.Regions.Count ? Layout.Regions[id].Label : "";

        /// <summary>Which region the way through a checkpoint comes out in, seen from region <paramref name="from"/>: past the
        /// checkpoint (and any joined straight on to it) to the first room of another region. -1 when it can't be told
        /// (CB's classic map has no regions).</summary>
        int LeadsTo(RoomInstance cp, int from)
        {
            var seen = new HashSet<RoomInstance> { cp };
            var q = new Queue<RoomInstance>(); q.Enqueue(cp);
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var a in c.Adjacent)
                {
                    if (a == null || a.Y != 0 || MapGenerator.IsAnnex(a.Template) || !Joined(c, a) || !seen.Add(a)) continue;
                    if (a.Template.Name.StartsWith("checkpoint")) { q.Enqueue(a); continue; }
                    if (RegionOf(a) is var g and >= 0 && g != from) return g;
                }
            }
            return -1;
        }
        /// <summary>The checkpoints labelled this pass: which one, from which region, to which (the label check reads it).</summary>
        internal readonly List<(RoomInstance cp, int from, int to)> Ways = new();
        /// <summary>Ways off a panel left without a name (label check).</summary>
        internal readonly List<string> Stubs = new();

        readonly Dictionary<RoomInstance, int> _regOf = new();
        /// <summary>A room's region by where it stands (r.Region isn't reliable): the one its cell is in, else
        /// the nearest (annex rooms and tram hubs out in the margins, the corridors between regions).</summary>
        int RegionOf(RoomInstance r)
        {
            if (_regOf.TryGetValue(r, out int v)) return v;
            if (TramHubSpecs.Is(r.Template.Name) && HubOf(r) is { } hp && hp.Rooms.Count > 0 && hp.Rooms[0] != r) return _regOf[r] = RegionOf(hp.Rooms[0]);
            // an annex room belongs where its entrance is: follow its halls out to the corridor
            if (MapGenerator.IsAnnex(r.Template))
            {
                var seen = new HashSet<RoomInstance> { r };
                var q = new Queue<RoomInstance>(); q.Enqueue(r);
                while (q.Count > 0)
                {
                    var c = q.Dequeue();
                    foreach (var a in c.Adjacent)
                    {
                        if (a == null || !seen.Add(a)) continue;
                        if (!MapGenerator.IsAnnex(a.Template)) return _regOf[r] = RegionOf(a);
                        q.Enqueue(a);
                    }
                }
            }
            int best = -1; float bd = float.MaxValue;
            foreach (var g in Layout.Regions)
            {
                float dx = Mathf.Max(0, Mathf.Max(g.X0 - r.GridX, r.GridX - g.X1)), dy = Mathf.Max(0, Mathf.Max(g.Y0 - r.GridY, r.GridY - g.Y1));
                float d = dx + dy * 1.5f; // rows between tiers are the zone boundary: lean sideways
                if (d < bd) { bd = d; best = g.Id; }
            }
            return _regOf[r] = best;
        }
        /// <summary>How many cells round its regions a panel shows: two, or three where a room of theirs stands that far out (under a sub-level's tram hub).</summary>
        int PadFor(List<ZoneRegion> regs)
        {
            int pw = regs.Max(g => g.W), ph = regs.Max(g => g.H); var ids = regs.ToDictionary(g => g.Id);
            foreach (var r in Layout.Rooms) { if (r.Y != 0 || r.Template.Name.StartsWith("checkpoint") || !ids.TryGetValue(RegionOf(r), out var g)) continue; int x = r.GridX - g.X0, y = g.Y1 - r.GridY; if (x < -2 || y < -2 || x >= pw + 2 || y >= ph + 2) return 3; }
            return 2;
        }
        TramHubPlacement? HubOf(RoomInstance r) => Layout.TramHubs.FirstOrDefault(h => h.Rooms.Contains(r));
        HashSet<(int, int)>? _doorAt;
        /// <summary>Whether a door joins two neighbouring rooms (rooms' Adjacent is only who's beside whom).</summary>
        internal bool Joined(RoomInstance a, RoomInstance b)
        {
            bool aa = MapGenerator.IsAnnex(a.Template), ba = MapGenerator.IsAnnex(b.Template);
            // annex rooms' Adjacent already holds only their entrance (FinishLayout)
            if (aa || ba) return true;
            if (TramHubSpecs.Is(a.Template.Name) && TramHubSpecs.Is(b.Template.Name)) return true;   // one hall
            _doorAt ??= Layout.Doors.Select(d => ((int)MathF.Round(d.X / 2f), (int)MathF.Round(d.Z / 2f))).ToHashSet();
            float mx = (a.X + b.X) / 2f, mz = (a.Z + b.Z) / 2f;
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
                if (_doorAt.Contains(((int)MathF.Round(mx / 2f) + dx, (int)MathF.Round(mz / 2f) + dz))) return true;
            return false;
        }
        internal int ZoneOfPublic(RoomInstance r) => ZoneOf(r);
        internal int RegionOfPublic(RoomInstance r) => RegionOf(r);
        /// <summary>The rooms _Draw puts on this zone's board (the same rules), for --zonemapverify.</summary>
        internal HashSet<RoomInstance> DrawnRooms()
        {
            var all = new HashSet<RoomInstance>();
            var regs = Layout.Regions.Where(g => g.Type == Zone).ToList();
            if (regs.Count == 0) return all;
            int pad = PadFor(regs);
            int pw = regs.Max(g => g.W) + pad * 2, ph = regs.Max(g => g.H) + pad * 2;
            var inZone = Layout.Rooms.Where(r => r.Y == 0 && !r.Template.Name.StartsWith("checkpoint") && ZoneOf(r) == Zone).ToHashSet();
            foreach (var g in regs)
                foreach (var r in Layout.Rooms)
                {
                    bool inPanel = r.GridX - g.X0 + pad >= 0 && r.GridX - g.X0 + pad < pw && g.Y1 - r.GridY + pad >= 0 && g.Y1 - r.GridY + pad < ph;
                    if (r.Y == 0 && inPanel && inZone.Contains(r) && RegionOf(r) == g.Id) all.Add(r);
                }
            return all;
        }
        static float GapTo(Rect2 a, Rect2 b) => new Vector2(Mathf.Max(0, Mathf.Max(a.Position.X - b.End.X, b.Position.X - a.End.X)), Mathf.Max(0, Mathf.Max(a.Position.Y - b.End.Y, b.Position.Y - a.End.Y))).Length();
        static (Vector2 from, Vector2 to) Leader(Rect2 label, Rect2 own, Vector2 c)
        {
            var to = new Vector2(Mathf.Clamp(c.X, label.Position.X, label.End.X), Mathf.Clamp(c.Y, label.Position.Y, label.End.Y));
            var from = new Vector2(Mathf.Clamp(to.X, own.Position.X, own.End.X), Mathf.Clamp(to.Y, own.Position.Y, own.End.Y));
            return (from, to);
        }
        /// <summary>The box round a leader line, shrunk off both ends (it touches its label and its square).</summary>
        static Rect2 LeaderBox(Rect2 label, Rect2 own, Vector2 c)
        {
            var (a, b) = Leader(label, own, c);
            var d = b - a; float len = d.Length();
            if (len < 4) return new Rect2(a, Vector2.Zero);
            var n = d / len; a += n * 2; b -= n * 2;
            var mn = new Vector2(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y)); var mx = new Vector2(Mathf.Max(a.X, b.X), Mathf.Max(a.Y, b.Y));
            return new Rect2(mn - Vector2.One * 1.5f, mx - mn + Vector2.One * 3f);
        }
        /// <summary>A tram hub's block on the board: its four cells' squares as one (its cells on this panel).</summary>
        Rect2? HubBlock(RoomInstance r, HashSet<RoomInstance> onPanel, System.Func<RoomInstance, Vector2> centre)
        {
            var h = HubOf(r);
            if (h == null) return null;
            var cells = h.Rooms.Where(onPanel.Contains).ToList();
            if (cells.Count == 0) return null;
            var a = centre(cells[0]); var b = a;
            foreach (var q in cells) { var p = centre(q); a = new Vector2(Mathf.Min(a.X, p.X), Mathf.Min(a.Y, p.Y)); b = new Vector2(Mathf.Max(b.X, p.X), Mathf.Max(b.Y, p.Y)); }
            float cellPx = cells.Count > 1 ? Mathf.Max(b.X - a.X, b.Y - a.Y) : 0;
            float e = (cellPx > 0 ? cellPx : 20) * 0.39f;
            return new Rect2(a - Vector2.One * e, b - a + Vector2.One * 2 * e);
        }
        /// <summary>A north-up board direction turned to this board's Rot.</summary>
        Vector2 Turn(Vector2 d) => Rot switch { 1 => new Vector2(d.Y, -d.X), 2 => -d, 3 => new Vector2(-d.Y, d.X), _ => d };

        /// <summary>The compass rose: N in red where north is on this board.</summary>
        void Compass(Vector2 c, float r)
        {
            DCircle(c, r * 1.08f, Panel);
            DArc(c, r * 1.08f, 0, Mathf.Tau, 32, Line, 2 * S);
            var n = Turn(new Vector2(0, -1)); var e = new Vector2(-n.Y, n.X);
            foreach (var (d, lab) in new[] { (n, "N"), (e, "E"), (-n, "S"), (-e, "W") })
            {
                var side = new Vector2(-d.Y, d.X) * r * 0.16f;
                var col = lab == "N" ? ScpC : Line;
                DPoly(new[] { c + d * r * 0.78f, c + side, c - side }, col);
                var tp = c + d * r * 1.5f;
                Text(lab, tp + new Vector2(0, 6 * S), lab == "N" ? 18 : 14, lab == "N" ? ScpC.Lightened(0.3f) : Ink, true);
            }
            DCircle(c, r * 0.1f, Ink);
        }

        int ZoneOf(RoomInstance r) => RegionOf(r) is var g and >= 0 && g < Layout.Regions.Count ? Layout.Regions[g].Type : -1;

        public override void _Draw() { if (_rec is { } done) foreach (var d in done) d(); else Paint(); }
        void _Draw2()
        {
            DRect(new Rect2(Vector2.Zero, Size), Bg);
            Text(ZoneTitle[Zone], new Vector2(30, 48) * S, 38, Ink);
            Text("FACILITY MAP", new Vector2(Size.X - 30 * S - TextW("FACILITY MAP", 20), 46 * S), 20, Line);
            DLine(new Vector2(30, 62) * S, new Vector2(Size.X - 30 * S, 62 * S), Line, 2 * S);

            var regs = Layout.Regions.Where(g => g.Type == Zone).OrderBy(g => g.IsSub).ThenBy(g => g.Index).ToList();
            if (regs.Count == 0) return;
            int pad = PadFor(regs);
            float top = 74 * S, bottom = Size.Y - 64 * S, left = 24 * S, right = Size.X - 24 * S, gap = 14 * S, head = 26 * S;
            int pw = regs.Max(g => g.W) + pad * 2, ph = regs.Max(g => g.H) + pad * 2;
            int sw = Rot % 2 == 0 ? pw : ph, sh = Rot % 2 == 0 ? ph : pw;   // the panel's size on the board, turned
            // the panels in whichever grid draws them largest (side by side when the map's turned tall)
            int cols = 1, rows = regs.Count; float cell = 0;
            for (int cc = 1; cc <= regs.Count; cc++)
            {
                int rr = (regs.Count + cc - 1) / cc;
                float ce = Mathf.Min((right - left - gap * (cc - 1)) / (cc * sw), (bottom - top - gap * (rr - 1) - rr * head) / (rr * sh));
                if (ce > cell + 0.01f) { cell = ce; cols = cc; rows = rr; }
            }
            float panelW = sw * cell, panelH = sh * cell + head;
            float gridW = cols * panelW + (cols - 1) * gap, gridH = rows * panelH + (rows - 1) * gap;
            var origin = new Vector2(left + (right - left - gridW) / 2, top + (bottom - top - gridH) / 2);
            var inZone = Layout.Rooms.Where(r => r.Y == 0 && !r.Template.Name.StartsWith("checkpoint") && ZoneOf(r) == Zone).ToHashSet();

            // light's six (layout 19) stand on the board as they stand in the facility, turned as the board is
            if (Zone == 0 && regs.Count(g => !g.IsSub) == 6)
            {
                (int row, int col) Pos(ZoneRegion g) => Rot switch { 1 => (-g.X0, -g.Y0), 2 => (g.Y0, -g.X0), 3 => (g.X0, g.Y0), _ => (-g.Y0, g.X0) };
                regs = regs.OrderBy(g => g.IsSub).ThenBy(g => g.IsSub ? 0 : Pos(g).row).ThenBy(g => Pos(g).col).ToList();
            }
            for (int i = 0; i < regs.Count; i++)
            {
                var g = regs[i];
                var po = origin + new Vector2((i % cols) * (panelW + gap), (i / cols) * (panelH + gap));
                DRect(new Rect2(po, new Vector2(panelW, panelH)), Panel);
                DRect(new Rect2(po, new Vector2(panelW, panelH)), Line with { A = 0.35f }, false, 1);
                string name = g.Label;
                if (g.IsSub) { DRect(new Rect2(po, new Vector2(panelW, panelH)), SubC with { A = 0.16f }); string full = name + " SUB-LEVEL"; if (8 * S + TextW(full, 19) + 12 * S + g.Wings.Sum(w => 16 * S + TextW(Wings.Short(w.Wing), 13)) + g.Wings.Count * 9 * S < panelW - 5 * S) name = full; }
                Text(name + (g.Gate != "" ? $"  (GATE {g.Gate})" : ""), po + new Vector2(8, 20) * S, 19, Ink);
                var mo = po + new Vector2(0, head);
                // its wings (layout 15): each part tinted and outlined in its colour, named in the panel's title
                if (g.Wings.Count > 0)
                {
                    Vector2 At(float u, float v) => mo + (Rot switch { 1 => new Vector2(v, pw - u), 2 => new Vector2(pw - u, ph - v), 3 => new Vector2(ph - v, u), _ => new Vector2(u, v) }) * cell;
                    // drawn with the part nearest the title's left first
                    var parts = g.Wings.Select((w, k) => (w.Wing, a: At(k == 0 ? 0 : w.X0 - g.X0 + pad, 0), b: At(k == g.Wings.Count - 1 ? pw : w.X1 + 1 - g.X0 + pad, ph)))
                        .Select(t => (t.Wing, r: new Rect2(Mathf.Min(t.a.X, t.b.X), Mathf.Min(t.a.Y, t.b.Y), Mathf.Abs(t.a.X - t.b.X), Mathf.Abs(t.a.Y - t.b.Y)))).OrderBy(t => t.r.Position.X + t.r.Position.Y).ToList();
                    float lw = Mathf.Max(2, 3 * S);
                    foreach (var (w, rc) in parts) { DRect(rc, WingColor(w) with { A = 0.13f }); DRect(rc.Grow(-lw * 0.5f - 0.5f), WingColor(w), false, lw); }
                    int ws = 17; float x0 = 8 * S + TextW(name, 19) + 12 * S, sq = 11 * S;
                    bool brief = false; string Nm(Wing w) => brief ? Wings.Short(w) : Wings.Title(w);
                    float Need() => parts.Sum(t => sq + 5 * S + TextW(Nm(t.Wing), ws)) + (parts.Count - 1) * 9 * S;
                    while (ws > 12 && x0 + Need() > panelW - 5 * S) ws--;
                    if (x0 + Need() > panelW - 5 * S) { brief = true; ws = 17; while (ws > 9 && x0 + Need() > panelW - 5 * S) ws--; }   // three on a small panel
                    foreach (var (w, _) in parts)
                    {
                        DRect(new Rect2(po + new Vector2(x0, 8 * S), new Vector2(sq, sq)), WingColor(w)); x0 += sq + 5 * S;
                        Text(Nm(w), po + new Vector2(x0, 19 * S), ws, WingColor(w).Lightened(0.25f)); x0 += TextW(Nm(w), ws) + 9 * S;
                    }
                }
                // north up, as seen from above: a larger grid row is further north (the world flips Z), so rows
                // count down from the region's top. (They counted up, which drew every board mirrored top to
                // bottom: user 2026-12-13, a corridor the map showed going one way turned the other.)
                // (then turned so the reader's way is up: Rot)
                Vector2 Centre(RoomInstance r)
                {
                    float u = r.GridX - g.X0 + pad + 0.5f, v = g.Y1 - r.GridY + pad + 0.5f;
                    var t = Rot switch { 1 => new Vector2(v, pw - u), 2 => new Vector2(pw - u, ph - v), 3 => new Vector2(ph - v, u), _ => new Vector2(u, v) };
                    return mo + t * cell;
                }
                bool InPanel(RoomInstance r) => r.GridX - g.X0 + pad >= 0 && r.GridX - g.X0 + pad < pw && g.Y1 - r.GridY + pad >= 0 && g.Y1 - r.GridY + pad < ph;

                // its rooms: its own, and the checkpoints at its edge
                var mine = Layout.Rooms.Where(r => r.Y == 0 && InPanel(r) && (inZone.Contains(r) && RegionOf(r) == g.Id
                    || (r.Template.Name.StartsWith("checkpoint") && r.Adjacent.Any(a => a != null && inZone.Contains(a) && RegionOf(a) == g.Id)))).ToList();
                var set = mine.ToHashSet();
                // labels keep off the marked rooms' squares, the panel's title and each other
                // (and the compass rose in the corner, letters and all)
                var placedLabels = new List<Rect2> { new Rect2(po, new Vector2(panelW, head)), new Rect2(new Vector2(Size.X - 62 * S, Size.Y - 58 * S) - Vector2.One * 56 * S, Vector2.One * 112 * S) };
                foreach (var r in mine)
                {
                    var (m0, l0) = Classify(r);
                    if (m0 == Mark.None) continue;
                    var sq = new Rect2(Centre(r) - Vector2.One * cell * 0.39f, Vector2.One * cell * 0.78f);
                    if (m0 == Mark.Tram) { if (l0 == "" || HubBlock(r, set, Centre) is not { } hb) continue; sq = hb; }   // the hub's one block
                    placedLabels.Add(sq);
                    Squares.Add((r, sq));
                }
                var exitsShown = new List<(string t, Vector2 at)>();
                var exitTexts = new List<(string t, Vector2 at, int size, Color c)>();   // written once the corridors and rooms are drawn (they were painted over)
                // the corridors drawn, as boxes: labels keep off them where there's room (they're legible across one,
                // but not struck through)
                var corridors = new List<Rect2>();
                Rect2 Seg(Vector2 a, Vector2 b) { float w = Mathf.Max(2, cell * 0.32f); var mn = new Vector2(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y)); var mx = new Vector2(Mathf.Max(a.X, b.X), Mathf.Max(a.Y, b.Y)); return new Rect2(mn - Vector2.One * w / 2, mx - mn + Vector2.One * w); }   // one "> region" per way out, not one per corridor beside it
                if (set.Contains(Here)) placedLabels.Add(new Rect2(Centre(Here) - Vector2.One * cell * 0.75f, Vector2.One * cell * 1.5f));
                string Key(RoomInstance r) { var (m, l) = Classify(r); return m != Mark.Checkpoint ? l : _early.FirstOrDefault(e => e.EndsWith($" ({r.GridX},{r.GridY})")) ?? l; }
                // corridors
                foreach (var r in mine)
                    foreach (var a in r.Adjacent)
                    {
                        if (a == null || !Joined(r, a)) continue;
                        if (set.Contains(a)) { if (a.GetHashCode() < r.GetHashCode()) { DLine(Centre(r), Centre(a), Line, Mathf.Max(2, cell * 0.32f)); corridors.Add(Seg(Centre(r), Centre(a))); } continue; }
                        // a way out of the panel: to the next region of the zone, or the next zone
                        var dir = Turn(new Vector2(a.GridX - r.GridX, r.GridY - a.GridY).Normalized());   // (north-up, then turned)
                        var end = Centre(r) + dir * cell * 0.9f;
                        DLine(Centre(r), end, Line, Mathf.Max(2, cell * 0.32f));
                        corridors.Add(Seg(Centre(r), end));
                        // a link to the zone's next region: marked with an arrowhead at the panel's edge
                        if (inZone.Contains(a) && RegionOf(a) != g.Id)
                        {
                            float ah = Mathf.Max(5 * S, cell * 0.55f); var side = new Vector2(-dir.Y, dir.X);
                            DPoly(new[] { end + dir * ah, end + side * ah * 0.75f, end - side * ah * 0.75f }, LinkC);
                        }
                        if (r.Template.Name.StartsWith("checkpoint")) continue; // its label says where it goes
                        string to = inZone.Contains(a) ? RegionLabel(RegionOf(a)) : RegionLabel(RegionOf(a)) is { Length: > 0 } rl ? rl : ZoneOf(a) is var za and >= 0 ? ZoneShort[za] : "";
                        if (Dry && Rot == 0 && (to == "" || to == g.Label)) Stubs.Add($"{g.Label} {r.Template.Name} ({r.GridX},{r.GridY}) -> {a.Template.Name} ({a.GridX},{a.GridY}) y {a.Y}, zone {ZoneOf(a)}, in panel {InPanel(a)}");
                        if (to != "" && to != g.Label && !exitsShown.Any(e => e.t == to && e.at.DistanceTo(end) < cell * 3.5f))
                        {
                            string t = "> " + to; float tw = TextW(t, 16);
                            var at = end + dir * 4 * S + new Vector2(dir.X < 0 ? -tw - 2 * S : 2 * S, dir.Y < 0 ? -2 * S : 15 * S);
                            // kept on its panel: a label past the board's edge is cut off
                            at.X = Mathf.Clamp(at.X, po.X + 4 * S, po.X + panelW - tw - 4 * S);
                            at.Y = Mathf.Clamp(at.Y, po.Y + head + 14 * S, po.Y + panelH - 4 * S);
                            // kept beside the way out it names (user 2026-12-18: "close enough to where it's visible
                            // what's being marked"): only small nudges round the marker, and if none is clear it stays
                            // on its first spot, across a corridor if need be, rather than wandering off
                            var basis = at;
                            var arrow = new Rect2(end + dir * cell * 0.25f - Vector2.One * cell * 0.28f, Vector2.One * cell * 0.56f);   // not over its own arrowhead
                            int ts = 16; bool offArrow = true;
                            bool Busy(Vector2 p0) { var rr = TextRect(t, p0, ts, false); return placedLabels.Any(pl => pl.Intersects(rr)) || offArrow && inZone.Contains(a) && arrow.Intersects(rr); }
                            float nud = 9 * S;
                            var tries = Mathf.Abs(dir.X) > Mathf.Abs(dir.Y)
                                ? new[] { 0f, 1, -1, 2, -2 }.Select(k => basis + new Vector2(0, k * nud)).ToArray()
                                : new[] { 0f, 1, -1, 2, -2, 3, -3 }.Select(k => basis + new Vector2(k * nud * 2, 0)).ToArray();
                            at = basis;
                            // (in smaller type if it's crowded, before lying over a room's square)
                            bool clear = false;
                            foreach (var (size, keepOff) in new[] { (16, true), (14, true), (16, false), (14, false), (12, false) })
                            {
                                ts = size; offArrow = keepOff; float w2 = TextW(t, size), shift = dir.X < 0 ? tw - w2 : 0;
                                foreach (var tr in tries)
                                {
                                    var c2 = new Vector2(Mathf.Clamp(tr.X + shift, po.X + 4 * S, po.X + panelW - w2 - 4 * S), Mathf.Clamp(tr.Y, po.Y + head + 14 * S, po.Y + panelH - 4 * S));
                                    if (!Busy(c2)) { at = c2; clear = true; break; }
                                }
                                if (clear) break;
                            }
                            // light containment's boards are fuller since layout 18: a little further round the way out, nearest first
                            if (!clear)
                                foreach (int size in new[] { 14, 12, 11, 10 })
                                {
                                    ts = size; offArrow = size == 14; float w2 = TextW(t, size), shift = dir.X < 0 ? tw - w2 : 0; float far = cell * 2.6f;
                                    var more = new List<Vector2>();
                                    for (float ox = -far - (dir.X > 0 ? 0 : w2 * 0.5f); ox <= far; ox += nud * 0.6f) for (float oy = -far; oy <= far; oy += nud * 0.6f) more.Add(new Vector2(ox, oy));
                                    foreach (var o in more.OrderBy(o => o.LengthSquared()))
                                    {
                                        var c2 = new Vector2(Mathf.Clamp(basis.X + shift + o.X, po.X + 4 * S, po.X + panelW - w2 - 4 * S), Mathf.Clamp(basis.Y + o.Y, po.Y + head + 14 * S, po.Y + panelH - 4 * S));
                                        if (!Busy(c2)) { at = c2; clear = true; break; }
                                    }
                                    if (clear) break;
                                }
                            if (!clear) { ts = 14; if (dir.X < 0) at.X += tw - TextW(t, 14); }
                            placedLabels.Add(TextRect(t, at, ts, false));
                            exitsShown.Add((to, end));
                            exitTexts.Add((t, at, ts, inZone.Contains(a) ? LinkC : Ink));
                        }
                    }
                // rooms
                foreach (var r in mine)
                {
                    var (m, label) = Classify(r);
                    var c = Centre(r);
                    float s = m == Mark.None ? cell * 0.5f : cell * 0.78f;
                    if (m == Mark.Tram && HubBlock(r, set, Centre) is { } blk) { if (label != "") DRect(blk.Intersection(new Rect2(po + new Vector2(1, head), new Vector2(panelW - 2, panelH - head - 1))), TramC); continue; }
                    DRect(new Rect2(c - Vector2.One * s / 2, Vector2.One * s), MarkColor(m));
                }
                foreach (var (t, at, size, col) in exitTexts) Text(t, at, size, col);
                foreach (var r in mine.OrderBy(r => _early.Contains(Key(r)) ? 0 : 1).ThenBy(r => Centre(r).Y).ThenBy(r => Centre(r).X))   // top of the board first
                {
                    var (m, label) = Classify(r);
                    if (m == Mark.None || label == "") continue;
                    var c = Centre(r);
                    float half = cell * 0.5f;
                    if (m == Mark.Tram && HubBlock(r, set, Centre) is { } blk) { c = blk.GetCenter(); half = blk.Size.Y / 2; }
                    if (m == Mark.Checkpoint)
                    {
                        string next = r.Adjacent.Where(a => a != null && !inZone.Contains(a) && ZoneOf(a) is var za && za >= 0 && za != Zone)
                            .Select(a => ZoneShort[ZoneOf(a!)]).FirstOrDefault() ?? "";
                        // just where it leads (the key says yellow is a checkpoint): short enough for crowded boards
                        label = next != "" ? "TO " + next : "CHECKPOINT";
                        // the super heavy and living quarters checkpoints stand inside a zone type: which side is this panel?
                        int kind = g.Kind;
                        if (r.Template.Name == Checkpoints.Shz) label = kind == MapGenerator.KindShz ? "TO HCZ" : "TO SHCZ";
                        else if (r.Template.Name == Checkpoints.Lqz) label = kind == MapGenerator.KindLqz ? "TO EZ" : "TO LQZ";
                        // and which one of them, where there are several (user 2026-12-22): "TO SHCZ-2"
                        int way = LeadsTo(r, g.Id);
                        Ways.Add((r, g.Id, way));
                        if (way >= 0) label = "TO " + RegionLabel(way);
                    }
                    // the nearest free spot: tried outward from the room in rings (beside, above, below first), in
                    // smaller type if it's crowded, never past the panel's edges; one away from its room gets a thin
                    // leader line to it. Failing all that, the spot that covers least.
                    var panel = new Rect2(po + new Vector2(2, head), new Vector2(panelW - 4, panelH - head - 2));
                    var own = new Rect2(c - Vector2.One * half, Vector2.One * half * 2);
                    Vector2 best = c + new Vector2(0, -half - 3 * S); int bestSize = 16; float bestCover = float.MaxValue;
                    bool done = false;
                    foreach (var (size, offLines, cleanLeader) in new[] { (16, true, true), (14, true, true), (16, false, true), (14, false, true), (12, false, true), (14, false, false), (12, false, false), (11, false, true), (11, false, false), (10, false, true), (10, false, false) })   // (11 and 10: light's six areas on one board, layout 19)
                    {
                        float lw = TextW(label, size), lh = Px(size);
                        var cands = new List<Vector2>
                        {
                            c + new Vector2(0, -half - 3 * S), c + new Vector2(0, half + lh * 0.85f),
                            c + new Vector2(half + 4 * S + lw / 2, lh * 0.3f), c + new Vector2(-half - 4 * S - lw / 2, lh * 0.3f),
                        };
                        // then a grid of spots out to about four cells, nearest first
                        float step = lh * 0.5f, reach = offLines ? cell * 1.6f + lw / 2 : cell * 4 + lw;   // off the lines: only close by
                        _grid.Clear(); _near.Clear();
                        for (float dy = -reach; dy <= reach; dy += step)
                            for (float dx = -reach; dx <= reach; dx += step) { var q = c + new Vector2(dx, dy + lh * 0.3f); _near.Add((ulong)System.BitConverter.SingleToUInt32Bits((q - c).LengthSquared()) << 32 | (uint)_grid.Count); _grid.Add(q); }
                        bool sorted = false;   // (nearest first; of two as near, the one that came first)
                        for (int ci = 0; ci < 4 + _grid.Count; ci++)
                        {
                            if (ci == 4 && !sorted) { sorted = true; _near.Sort(); }
                            var cand = ci < 4 ? cands[ci] : _grid[(int)(uint)_near[ci - 4]];
                            var rect = TextRect(label, cand, size, true);
                            if (!panel.Encloses(rect)) continue;
                            float cover = 0;
                            for (int pi = 0; pi < placedLabels.Count; pi++) { var pl = placedLabels[pi]; if (pl.Intersects(rect)) { cover += pl.Intersection(rect).Area; if (size != 10 && cover > 0) break; } }
                            if (cover == 0)
                            {
                                float lgap = GapTo(rect, own);
                                // keeping off the lines is worth it only right beside its square (no leader then)
                                if (offLines && (lgap > 6 * S || corridors.Any(cr => cr.Intersects(rect)))) continue;
                                // a label away from its square: its leader line mustn't cross another label
                                if (cleanLeader && lgap > 6 * S && placedLabels.Any(pl => pl != own && pl.Intersects(LeaderBox(rect, own, c)))) continue;
                            }
                            if (cover == 0) { best = cand; bestSize = size; done = true; break; }
                            if (size == 10 && cover < bestCover) { bestCover = cover; best = cand; bestSize = size; }
                        }
                        if (done) break;
                    }
                    if (!done) Crowded.Add(m == Mark.Checkpoint ? $"{label} ({r.GridX},{r.GridY})" : label);
                    var lr = TextRect(label, best, bestSize, true);
                    // a leader line when it ended up clear of its room's square (later labels keep off it)
                    if (GapTo(lr, own) > 6 * S)
                    {
                        var (from, to) = Leader(lr, own, c);
                        DLine(from, to, MarkColor(m).Lightened(0.3f), Mathf.Max(1.5f, 2 * S));
                        placedLabels.Add(LeaderBox(lr, own, c));
                    }
                    placedLabels.Add(lr);
                    _owner = r;
                    Text(label, best, bestSize, MarkColor(m).Lightened(0.3f), true);
                    _owner = null;
                }
                if (set.Contains(Here))
                {
                    var c = Centre(Here);
                    if (TramHubSpecs.Is(Here.Template.Name) && HubBlock(Here, set, Centre) is { } hb) c = hb.GetCenter();
                    DCircle(c, cell * 0.45f, HereC);
                    DArc(c, cell * 0.75f, 0, Mathf.Tau, 24, HereC, 2);
                }
            }

            Compass(new Vector2(Size.X - 62 * S, Size.Y - 58 * S), 22 * S);

            // the key
            float ky = Size.Y - 30 * S, kx = 34 * S;
            var key = new List<(Color, string)> { (ScpC, "SCP CONTAINMENT"), (CpC, "CHECKPOINT"), (ArmC, "ARMORY"), (SecC, "SECURITY") };
            if (Layout.Rooms.Any(r => r.Y == 0 && ZoneOf(r) == Zone && Classify(r).mark == Mark.Control)) key.Add((CtlC, "DOOR CONTROL"));
            if (Layout.Rooms.Any(r => r.Y == 0 && ZoneOf(r) == Zone && Classify(r).mark == Mark.Tram)) key.Add((TramC, "TRAM STATION"));
            if (Layout.Rooms.Any(r => r.Y == 0 && ZoneOf(r) == Zone && Classify(r).mark == Mark.Gate)) key.Add((GateC, "GATE"));
            if (Layout.Rooms.Any(r => r.Y == 0 && ZoneOf(r) == Zone && Classify(r).mark == Mark.Lift)) { key.Add((LiftC, "LIFT")); }
            if (Layout.Regions.Count(g => g.Type == Zone) > 1) key.Add((LinkC, "TO NEXT AREA"));
            key.Add((HereC, "YOU ARE HERE"));
            // the key shrinks until it fits beside the compass (nine entries ran off the edge: 2026-12-18)
            float keySize = 19;
            while (keySize > 11 && 34 * S + key.Sum(k => (keySize < 19 ? 40 : 50) * S + TextW(k.Item2, (int)keySize)) > Size.X - 110 * S) keySize--;
            foreach (var (c, name) in key)
            {
                DRect(new Rect2(kx, ky - 15 * S, 17 * S, 17 * S), c);
                Text(name, new Vector2(kx + 26 * S, ky), (int)keySize, Ink);
                kx += (keySize < 19 ? 40 : 50) * S + TextW(name, (int)keySize);
            }
        }
    }
}
