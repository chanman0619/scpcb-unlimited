using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// Builds a whole facility in Godot from a seed: runs <see cref="MapGenerator"/> (the CreateMap
/// port), instantiates each room from a per-template prototype (parsed and built once, then
/// duplicated like CB's CopyEntity), and creates the doors.
/// </summary>
public partial class Facility : Node3D
{
    public FacilityLayout Layout { get; private set; } = null!;
    public List<RoomTemplate> Templates { get; private set; } = new();
    public readonly Dictionary<RoomInstance, Node3D> RoomNodes = new();
    public readonly List<DoorNode> Doors = new();
    public readonly List<LeverNode> Levers = new();
    public readonly Dictionary<(RoomInstance, int), LeverNode> LeverByObj = new();
    /// <summary>CB MapFound: grid cells the player has been in (the S-NAV 300 only shows these).</summary>
    public bool[,] MapFound = new bool[0, 0];
    /// <summary>CB PlayerRoom: sticky, updated by UpdatePlayerRoom (UpdateRooms' search).</summary>
    /// <summary>Co-op: each player keeps their own (PlayerController.Room); this is the focused player's (Players.Focus).</summary>
    public RoomInstance? PlayerRoom
    {
        get => ScpcbD.Player.Players.Focus is { } p ? p.Room : _noPlayerRoom;
        set { if (ScpcbD.Player.Players.Focus is { } p) p.Room = value; else _noPlayerRoom = value; }
    }
    RoomInstance? _noPlayerRoom;

    /// <summary>UpdateRooms: keep the current room while the player is within 4 units of its
    /// centre (or far above/below it), else try its neighbours, else any room within 4 units at
    /// a similar height.</summary>
    /// <summary>Set while the SCP annex exists: true when a Godot-space point is inside it (no CB room).</summary>
    public static System.Func<Vector3, bool>? InAnnex;
    /// <summary>Annex SCP rooms for the next Generate to carve into the map (null: CB's map only).</summary>
    public static List<ScpcbD.Sim.Map.AnnexSpec>? AnnexSpecs;

    public void UpdatePlayerRoom(Vector3 godotPos)
    {
        if (InAnnex?.Invoke(godotPos) == true) { PlayerRoom = null; return; }
        var p = new Vector3(godotPos.X, godotPos.Y, -godotPos.Z) / Units.BlitzToMeters;
        bool found = false;
        if (PlayerRoom != null)
        {
            if (Mathf.Abs(p.Y - PlayerRoom.Y) < 1.5f)
            {
                if (Mathf.Abs(PlayerRoom.X - p.X) < 4 && Mathf.Abs(PlayerRoom.Z - p.Z) < 4) found = true;
                if (!found)
                    foreach (var adj in PlayerRoom.Adjacent)
                        if (adj != null && Mathf.Abs(adj.X - p.X) < 4 && Mathf.Abs(adj.Z - p.Z) < 4) { found = true; PlayerRoom = adj; break; }
            }
            else found = true;
        }
        if (found) return;
        foreach (var r in Layout.Rooms)
        {
            if (r == PlayerRoom) continue;
            if (Mathf.Abs(r.X - p.X) < 4 && Mathf.Abs(r.Z - p.Z) < 4)
            {
                if (Mathf.Abs(p.Y - r.Y) < 1.5f) PlayerRoom = r;
                return;
            }
        }
    }
    public ScpcbD.Sim.Items.ItemFactory ItemFactory { get; private set; } = new();
    public RoomFiller Filler { get; private set; } = null!;
    /// <summary>InitNewGame after CreateMap: start inventory, start turn, events.</summary>
    public GameInit Init { get; private set; } = null!;
    public readonly List<ItemNode> Items = new();
    Node3D _itemRoot = null!;
    readonly ScpcbD.Sim.BlitzRandom _runtimeRng = new((int)(System.DateTime.Now.Ticks & 0x7fffffff));

    readonly Dictionary<string, Node3D> _protos = new();

    /// <summary>The room templates are never in the tree (rooms are copies of them), so the scene reload Load Game does
    /// left every one behind: ~6,500 orphan nodes, their meshes and lights, per load, until the renderer ran out of
    /// resource IDs (user 2026-12-14: black flickering after loading a few times). Freed with the facility.</summary>
    public override void _Notification(int what)
    {
        if (what != NotificationPredelete) return;
        // (kept for the next map, which copies most of the same ones: Handed. What it doesn't use goes when it's built)
        foreach (var (k, p) in _protos)
            if (p != null && IsInstanceValid(p) && !p.IsInsideTree() && (NoKeep || !Handed.TryAdd(k, p))) p.Free();
        _protos.Clear(); if (!NoKeep) foreach (var (k, m) in _rmesh) if (m != null) HandedMesh[k] = m;
        // the re-skinned copies (super heavy, living quarters) too: ~2,000 nodes a load stayed behind (2026-12-22)
        foreach (var p in _skinProtos.Values)
            if (p != null && IsInstanceValid(p) && !p.IsInsideTree()) p.Free();
        _skinProtos.Clear();
    }
    readonly Dictionary<string, (System.Numerics.Vector3, System.Numerics.Vector3)?> _extents = new();
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, RMesh> _rmesh = new();   // (the generator reads them on its own thread)

    public static Facility Generate(string seed, int mapSize = 18, bool intro = false)
    {
        var f = new Facility { Name = "Facility" };
        f.Build(seed, mapSize, intro);
        return f;
    }

    /// <summary>Test (--annex-mapcheck=N): generates N seeds' layouts only and reports the annex rooms
    /// that found no room or still overlap a CB room.</summary>
    /// <summary>--multizone-mapcheck=N|seed,seed [--mapdump=dir]: generates multi-zone layouts and reports
    /// unreachable zones or gates, CB rooms missing or doubled, annex rooms unplaced or overlapping;
    /// with --mapdump, a picture of each layout (dir/seed.png).</summary>
    /// <summary>--zonemap-labelcheck=N|seed,seed: the zone maps' labels for N multi-zone seeds (ZoneMaps.LabelCheck).</summary>
    public static void CheckZoneMapLabels(string arg)
    {
        var f = new Facility();
        var ini = IniFile.Load(GamePaths.Resolve("Data\\rooms.ini"));
        var rnd = new System.Random(977);
        bool list = !int.TryParse(arg, out int count);
        var seeds = list ? arg.Split(',') : null;
        if (list) count = seeds!.Length;
        int bad = 0, boards = 0, hubs = 0, hubCount = 0;
        for (int i = 0; i < count; i++)
        {
            string seed = list ? seeds![i] : "";
            if (!list) for (int k = 0; k < 6; k++) seed += "abcdefghijklmnopqrstuvwxyz0123456789"[rnd.Next(36)];
            var (_, _, layout) = f.GenerateLayout(ini, seed, 18, false);
            hubCount += layout.TramHubs.Count;
            bad += ScpcbD.World.ZoneMaps.LabelCheck(layout, seed, ref boards, ref hubs);
        }
        GD.Print($"zonemap-labelcheck: {count} seeds, {boards} boards, {bad} with label problems; tram stations on the maps {hubs} of {hubCount}; labels {ScpcbD.World.ZoneMaps.TextHash:x16}");
        f.Free();
    }

    public static void CheckMultiLayouts(string arg, string? dumpDir)
    {
        var f = new Facility();
        var ini = IniFile.Load(GamePaths.Resolve("Data\\rooms.ini"));
        var rnd = new System.Random(4321);
        bool list = !int.TryParse(arg, out int count);
        var seeds = list ? arg.Split(',') : null;
        if (list) count = seeds!.Length;
        var wingIn = new int[5]; var wingOf = new int[5]; int wingCbIn = 0, wingCbOf = 0, wingOut = 0;
        int bad = 0, auditFixed = 0, rooms = 0, unplaced = 0, overlaps = 0, hubs = 0, hubLoot = 0, shzSpill = 0, shzDoors = 0, deRouted = 0, deKept = 0, rooms1 = 0;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < count; i++)
        {
            string seed = list ? seeds![i] : "";
            if (!list) for (int k = 0; k < 6; k++) seed += "abcdefghijklmnopqrstuvwxyz0123456789"[rnd.Next(36)];
            bool introGen = System.Environment.GetEnvironmentVariable("INTRO") == "1";   // INTRO=1: maps made with the intro (the menu's default)
            var (gen, _, layout) = f.GenerateLayout(ini, seed, 18, introGen);
            var probs = gen.MultiProblems();
            if (introGen && !layout.Rooms.Exists(r => r.Template.Name == "173")) probs.Add("intro room 173 missing");
            rooms1 += layout.Rooms.Count(r => r.Y == 0 && r.Template.Shape == ScpcbD.Formats.RoomShape.Room1 && !MapGenerator.IsAnnex(r.Template) && r.Region >= 0);
            unplaced += gen.AnnexUnplaced.Count; overlaps += gen.AnnexOverlaps().Count;
            if (list) GD.Print($"homes {seed}: {gen.Homes()}\ncrowd {seed}: {gen.Crowd()}");
            if (list && layout.Shafts.Count > 0) GD.Print($"subs {seed}: {gen.Subs()}\nfloors {seed}: {gen.Floors()}");
            if (list) GD.Print($"cbstrays {seed}: {gen.CbStrays()}\nlightout {seed}: {gen.LightOut()}");
            if (gen.WingCount() is var wc && wc.of.Sum() > 0) { for (int w = 0; w < 5; w++) { wingIn[w] += wc.inside[w]; wingOf[w] += wc.of[w]; } wingCbIn += wc.cbIn; wingCbOf += wc.cbOf; wingOut = System.Math.Max(wingOut, wc.mostOut);
                if (list) GD.Print($"wings {seed}: {string.Join(" | ", layout.Regions.Where(r => r.Wings.Count > 0).Select(r => r.Label + " " + string.Join("+", r.Wings.Select(w => $"{w.Wing}({w.X1 - w.X0 + 1})"))))}: {string.Join(" ", wc.inside.Zip(wc.of, (a, b) => $"{a}/{b}"))} cb {wc.cbIn}/{wc.cbOf} out {wc.mostOut}"); }
            shzSpill += gen.ShzSpill.Count; shzDoors += gen.ShzDoors; deRouted += gen.DeadEndsRouted; deKept += gen.DeadEndsKept;
            if (gen.ShzSpill.Count > 0 && list) GD.Print($"mzcheck {seed}: SHZ full, in HCZ: {string.Join(",", gen.ShzSpill)}");
            hubLoot += gen.Items.Items.Count(it => it.Room != null && ScpcbD.Sim.Map.TramHubSpecs.Is(it.Room.Template.Name));
            if (gen.AnnexUnplaced.Count > 0) probs.Add("annex unplaced: " + string.Join(",", gen.AnnexUnplaced));
            auditFixed += gen.AuditFixed;
            if (gen.AuditHits.Count > 0) probs.Add($"audit: {gen.AuditHits.Count} room overlap(s): " + string.Join("; ", gen.AuditHits));
            // LAYOUTHASH=1: one hash of every room (name, cell, height, angle) and door, to prove a generator change
            // leaves the maps alone (old saves rebuild their map from the seed)
            if (System.Environment.GetEnvironmentVariable("LAYOUTHASH") == "1")
            {
                ulong h = 1469598103934665603UL;
                void Mix(string t) { foreach (char ch in t) { h ^= ch; h *= 1099511628211UL; } }
                foreach (var r in layout.Rooms) Mix($"{r.Template.Name}@{r.GridX},{r.GridY},{r.Y},{r.Angle};");
                foreach (var d in layout.Doors) Mix($"d{d.X:0.00},{d.Z:0.00},{d.KeyCard},{d.Kind};");
                GD.Print($"layouthash {seed} {h:x16} rooms {layout.Rooms.Count} doors {layout.Doors.Count}");
            }
            if (System.Environment.GetEnvironmentVariable("OVERLAPLOG") == "1")
                foreach (var (oa, ob) in gen.AnnexOverlaps())
                    GD.Print($"overlap {seed}: {oa.Template.Name} [{oa.MinX:0.0},{oa.MinY:0.0},{oa.MinZ:0.000}..{oa.MaxX:0.0},{oa.MaxY:0.0},{oa.MaxZ:0.0}] x {ob.Template.Name} at ({ob.X:0.0},{ob.Z:0.0}) ang {ob.Angle} [{ob.MinX:0.0},{ob.MinY:0.0},{ob.MinZ:0.0}..{ob.MaxX:0.0},{ob.MaxY:0.0},{ob.MaxZ:0.000}]");
            if (gen.AnnexOverlaps().Count > 0) probs.Add("annex overlaps: " + string.Join(",", gen.AnnexOverlaps().Select(o => $"{o.annex.Template.Name}x{o.other.Template.Name}")));
            // one of each SCP per seed (user 2026-12-14): annex modules placed twice, or a room of theirs twice
            var dupA = layout.Annex.GroupBy(a => a.Number).Where(g => g.Count() > 1).Select(g => $"{g.Key} x{g.Count()} at {string.Join(" ", g.Select(a => $"({a.Gx},{a.Gy})"))}").ToList();
            var dupR = layout.Rooms.Where(r => MapGenerator.IsAnnex(r.Template) && r.Template.Name != MapGenerator.HallName && !ScpcbD.Sim.Map.TramHubSpecs.Is(r.Template.Name))
                .GroupBy(r => r.Template.Name).Where(g => g.Count() > 1).Select(g => $"{g.Key} x{g.Count()} at {string.Join(" ", g.Select(r => $"({r.GridX},{r.GridY},y{r.Y})"))}").ToList();
            if (dupA.Count > 0) probs.Add("annex placed twice: " + string.Join("; ", dupA));
            if (dupR.Count > 0) probs.Add("annex room twice: " + string.Join("; ", dupR));
            rooms += layout.Rooms.Count;
            hubs += layout.TramHubs.Count;
            if (gen.TramHubsUnplaced.Count > 0) probs.Add("tram hub unplaced: " + string.Join(",", gen.TramHubsUnplaced));
            if (System.Environment.GetEnvironmentVariable("HUBCHECK") == "1")
                GD.Print($"hub rooms in layout {seed}: " + string.Join(" ", layout.Rooms.Where(r => ScpcbD.Sim.Map.TramHubSpecs.Is(r.Template.Name)).Select(r => $"{r.Template.Name}@({r.GridX},{r.GridY}) y{r.Y}")));
            if (System.Environment.GetEnvironmentVariable("HUBCHECK") == "1")
                foreach (var h in layout.TramHubs)
                    GD.Print($"hub {seed}: {h} rooms {h.Rooms.Count} [{string.Join(" ", h.Rooms.Select(r => r.Template.Name + "@" + r.GridX + "," + r.GridY + (layout.Rooms.Contains(r) ? "" : "(gone)")))}] doors {layout.Doors.Count(d => h.Rooms.Contains(d.Room!))} heavy L3 {layout.Doors.Count(d => h.Rooms.Contains(d.Room!) && d.KeyCard == 3 && d.Kind == 1)}");
            if (System.Environment.GetEnvironmentVariable("ARMORYCHECK") == "1")
                GD.Print($"armory {seed}: " + string.Join(" ", layout.Rooms.Where(r => ScpcbD.Sim.Map.StorageRoomSpecs.IsArmory(r.Template.Name)).Select(r => $"{r.Template.Name[^1]}@zone{r.Zone}"))
                    + $" | lvl4 doors {layout.Doors.Count(d => d.KeyCard == 4 && d.Room != null && ScpcbD.Sim.Map.StorageRoomSpecs.IsArmory(d.Room.Template.Name))}");
            // SHZCHECK=1: the SHZ storerooms and the office in front of SCP-106 (with what lies in them)
            if (System.Environment.GetEnvironmentVariable("SHZCHECK") == "1")
            {
                var r106 = layout.Rooms.FirstOrDefault(r => r.Template.Name == "room106");
                var off = layout.Rooms.FirstOrDefault(r => r.Template.Name == ScpcbD.Sim.Map.StorageRoomSpecs.Office106);
                bool adj = r106 != null && off != null && System.Math.Abs(r106.GridX - off.GridX) + System.Math.Abs(r106.GridY - off.GridY) == 1;
                string Items(ScpcbD.Sim.Map.RoomInstance r) => string.Join(",", gen.Items.Items.Where(i => i.Room == r).Select(i => i.Template.TempName));
                GD.Print($"shz {seed}: office {(off == null ? "MISSING" : adj ? "in front" : "NOT ADJACENT")} [{(off != null ? Items(off) : "")}] | "
                    + string.Join(" ", layout.Rooms.Where(r => ScpcbD.Sim.Map.StorageRoomSpecs.IsShz(r.Template.Name)).Select(r => $"{r.Template.Name[11..]}@{(r.Region >= 0 ? layout.Regions[r.Region].Label : "?")}[{Items(r)}]")));
            }
            string zones = string.Join(" ", layout.Regions.Select(r => r.Label + (r.Gate != "" ? "(" + r.Gate + ")" : "")));
            if (probs.Count > 0) { bad++; GD.Print($"mzcheck {seed}: {zones}: {string.Join("; ", probs)}"); }
            else if (list) GD.Print($"mzcheck {seed}: {zones}: ok, {layout.Rooms.Count} rooms, {layout.Width}x{layout.Height}");
            if (dumpDir != null) DumpLayout(layout, System.IO.Path.Combine(dumpDir, seed + ".png"));
            if (list && layout.Rooms.Where(r => HallRoomSpecs.IsCorner(r.Template.Name)).ToList() is { Count: > 0 } cr) GD.Print($"corners: {cr.Count} rooms (zones {string.Join(",", cr.Select(r => r.Zone).Distinct())}) of {layout.Rooms.Count(r => r.Zone == 1 && r.Template.Shape == ScpcbD.Formats.RoomShape.Room2C)} light corners, {layout.Doors.Count(d => d.Room != null && cr.Contains(d.Room) && d.KeyCard == HallRoomSpecs.CornerKey)} level 1 doors, {gen.Items.Items.Count(i => i.Room != null && cr.Contains(i.Room) && i.Template.TempName == "key2")} level 2 cards, loot {string.Join(" ", gen.Items.Items.Where(i => i.Room != null && cr.Contains(i.Room)).Select(i => i.Template.TempName))}");
            if (list) GD.Print("hallhist: " + string.Join(" ", layout.Rooms.Where(r => HallRoomSpecs.Is(r.Template.Name)).GroupBy(r => r.Template.Name[HallRoomSpecs.Prefix.Length..]).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
            if (list) GD.Print("mzhist: " + string.Join(", ", layout.Rooms.GroupBy(r => r.Template.Name).OrderByDescending(g => g.Count()).Take(18).Select(g => $"{g.Key} {g.Count()}")));
        }
        if (wingOf.Sum() > 0) GD.Print($"wingcheck: {string.Join(" ", wingIn.Zip(wingOf, (a, b) => $"{100 * a / System.Math.Max(1, b)}%"))} in their wing, all {100 * wingIn.Sum() / wingOf.Sum()}%; CB rooms {100 * wingCbIn / System.Math.Max(1, wingCbOf)}%; most that get out in one part {wingOut}");
        GD.Print($"mzcheck: {count} seeds, {bad} with problems; audit swapped {auditFixed}; {rooms / System.Math.Max(1, count)} rooms per map; annex {unplaced} unplaced, {overlaps} overlaps; tram hubs {hubs} ({hubs / (float)System.Math.Max(1, count):0.00} per map, {hubLoot / (float)System.Math.Max(1, hubs):0.0} items each); {sw.ElapsedMilliseconds / System.Math.Max(1, count)} ms per map; layout {MapGenerator.LayoutVersion}; SHZ spill {shzSpill / (float)System.Math.Max(1, count):0.0} per map, SHZ doors {shzDoors / (float)System.Math.Max(1, count):0.0} per map; dead ends routed {deRouted / (float)System.Math.Max(1, count):0.0}, kept {deKept / (float)System.Math.Max(1, count):0.0} per map; ROOM1s {rooms1 / (float)System.Math.Max(1, count):0.0} per map");
    }

    /// <summary>A picture of a layout: zones tinted by type, corridors, checkpoints red, gates gold,
    /// CB's named rooms white, annex rooms purple, annex halls pink.</summary>
    public static void DumpLayout(FacilityLayout layout, string file)
    {
        const int C = 14;
        var img = Image.CreateEmpty((layout.Width + 2) * C, (layout.Height + 2) * C, false, Image.Format.Rgb8);
        img.Fill(new Color(0.08f, 0.08f, 0.09f));
        Color[] tint = { new(0.2f, 0.32f, 0.2f), new(0.34f, 0.22f, 0.16f), new(0.18f, 0.24f, 0.36f) };
        foreach (var g in layout.Regions)
            img.FillRect(new Rect2I(g.X0 * C, g.Y0 * C, g.W * C, g.H * C), g.Kind == MapGenerator.KindShz ? new Color(0.42f, 0.08f, 0.1f) : g.Kind == MapGenerator.KindLqz ? new Color(0.14f, 0.34f, 0.34f) : tint[g.Type]);
        // SHZ interlock chambers: midway between two linked Level 4 heavy doors
        var chambers = layout.Doors.Where(d => d.KeyCard == 4 && d.Kind == 2 && d.LinkedDoor != null)
            .Select(d => ((int)System.MathF.Round((d.X + d.LinkedDoor!.X) / 16f), (int)System.MathF.Round((d.Z + d.LinkedDoor.Z) / 16f))).ToHashSet();
        foreach (var r in layout.Rooms)
        {
            if (r.Y != 0) continue;
            int gx = r.GridX, gy = r.GridY;
            if (gx < 0 || gy < 0 || gx > layout.Width + 1 || gy > layout.Height + 1) continue;
            string n = r.Template.Name;
            Color c = chambers.Contains((gx, gy)) ? new Color(1f, 0.5f, 0f) : n.StartsWith("checkpoint") ? new Color(0.9f, 0.15f, 0.1f) : r.Extra.ContainsKey("gate") ? new Color(1f, 0.8f, 0.1f)
                : n == MapGenerator.HallName ? new Color(0.9f, 0.5f, 0.7f) : ScpcbD.Sim.Map.TramHubSpecs.Is(n) ? new Color(0.1f, 0.9f, 0.9f) : MapGenerator.IsAnnex(r.Template) ? new Color(0.6f, 0.3f, 0.9f)
                : n == "start" ? new Color(0.2f, 1f, 0.3f) : r.Template.Commonness == 0 ? new Color(0.95f, 0.95f, 0.95f) : new Color(0.55f, 0.55f, 0.58f);
            img.FillRect(new Rect2I(gx * C + 2, gy * C + 2, C - 4, C - 4), c);
            // the openings to neighbours
            for (int i = 0; i < 4; i++)
                if (r.Adjacent[i] != null)
                {
                    var (dx, dy) = i switch { 0 => (1, 0), 1 => (0, -1), 2 => (-1, 0), _ => (0, 1) };
                    img.FillRect(new Rect2I(gx * C + C / 2 - 1 + dx * (C / 2 - 1), gy * C + C / 2 - 1 + dy * (C / 2 - 1), 3, 3), new Color(0.85f, 0.85f, 0.6f));
                }
        }
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        img.SavePng(file);
    }

    /// <summary>Generation attempts of the last GenerateLayout, and the time spent loading room templates (--genbench).</summary>
    public static int LastAttempts; public static long BenchTemplatesMs;

    /// <summary>--genbench=N: N random seeds generated as a new game would (annex placement included): attempts each,
    /// time and garbage collections. Load-time work (user 2026-12-19: players change the seed every game).</summary>
    public static void BenchGenerate(int count)
    {
        var f = new Facility();
        var ini = IniFile.Load(GamePaths.Resolve("Data\\rooms.ini"));
        var rnd = new System.Random(4321);
        long totalMs = 0; int totalAttempts = 0;
        for (int i = 0; i < count; i++)
        {
            string seed = ""; for (int k = 0; k < 6; k++) seed += "abcdefghijklmnopqrstuvwxyz0123456789"[rnd.Next(36)];
            int g0 = System.GC.CollectionCount(0), g2 = System.GC.CollectionCount(2); long a0 = System.GC.GetTotalAllocatedBytes(); BenchTemplatesMs = 0;
            var sw = Stopwatch.StartNew();
            var (_, _, lay) = f.GenerateLayout(ini, seed, 18, true);
            sw.Stop();
            // fingerprint: every room, door and annex placement, so an optimisation can be checked to give the same map
            ulong fp = 1469598103934665603UL;
            void Mix(string v) { foreach (char ch in v) { fp ^= ch; fp *= 1099511628211UL; } }
            foreach (var r in lay.Rooms) Mix($"{r.Template.Name}|{r.X:0.###}|{r.Y:0.###}|{r.Z:0.###}|{r.Angle:0.###};");
            foreach (var d in lay.Doors) Mix($"{d.X:0.###}|{d.Z:0.###}|{d.Open}|{d.Locked};");
            foreach (var an in lay.Annex) Mix($"{an.Number}|{an.Gx}|{an.Gy};");
            GD.Print($"genbench {seed}: fingerprint {fp:x16} rooms {lay.Rooms.Count} doors {lay.Doors.Count}"); totalMs += sw.ElapsedMilliseconds; totalAttempts += LastAttempts;
            GD.Print($"genbench {seed}: {sw.ElapsedMilliseconds} ms, {LastAttempts} attempts ({sw.ElapsedMilliseconds / System.Math.Max(1, LastAttempts)} ms each, templates {BenchTemplatesMs} ms), alloc {(System.GC.GetTotalAllocatedBytes() - a0) >> 20} MB, gc0 {System.GC.CollectionCount(0) - g0} gc2 {System.GC.CollectionCount(2) - g2}");
        }
        GD.Print($"genbench: {count} seeds, average {totalMs / System.Math.Max(1, count)} ms, {totalAttempts / (float)System.Math.Max(1, count):0.0} attempts");
    }

    public static void CheckAnnexLayouts(string arg)
    {
        var f = new Facility();
        var ini = IniFile.Load(GamePaths.Resolve("Data\\rooms.ini"));
        int bad = 0, unplaced = 0, overlaps = 0, missing = 0, branchMaps = 0, branches = 0, halls = 0, moved = 0, rescued = 0, hubs = 0, spilled = 0, clusters = 0, regions = 0, emptyRegions = 0, maxLoad = 0;
        var clusterKinds = new Dictionary<string, int>();
        var kinds = new Dictionary<string, int>(); int dupes = 0, fixedN = 0, fullBad = 0, swapped = 0, left = 0;
        var rnd = new System.Random(1234);
        // a number of random seeds, or a comma-separated list of seeds (dumping each grid)
        bool list = !int.TryParse(arg, out int count);
        var seeds = list ? arg.Split(',') : null;
        if (list) count = seeds!.Length;
        for (int i = 0; i < count; i++)
        {
            string seed = "";
            if (list) seed = seeds![i];
            else for (int k = 0; k < 6; k++) seed += "abcdefghijklmnopqrstuvwxyz0123456789"[rnd.Next(36)];
            var (gen, _, layout) = f.GenerateLayout(ini, seed, 18, false);
            var ov = gen.AnnexOverlaps();
            var all = gen.MapOverlaps();
            fixedN += gen.OverlapsFixed; swapped += gen.RoomsSwapped; left += gen.RoomClashesLeft;
            foreach (var o in all) { kinds[o.Kind] = kinds.GetValueOrDefault(o.Kind) + 1; if (o.Kind != "room/room" || list || System.Environment.GetEnvironmentVariable("ROOMOV") == "1") GD.Print($"mapcheck {seed}: OVERLAP {o.Kind} {o.A} x {o.B}"); }
            if (all.Any(o => o.Kind != "room/room")) fullBad++;
            // CB's named rooms (commonness 0, placed by name) must all still be in the map
            var specs = AnnexSpecs; AnnexSpecs = null;
            var (_, _, plain) = f.GenerateLayout(ini, seed, 18, false);
            AnnexSpecs = specs;
            // (counted: when CB is short of a shape's cells, either map drops one name, maybe not the same)
            var named = new HashSet<string>(plain.Rooms.Where(r => r.Template.Commonness == 0).Select(r => r.Template.Name));
            var namedNow = new HashSet<string>(layout.Rooms.Where(r => r.Template.Commonness == 0 && !MapGenerator.IsAnnex(r.Template)).Select(r => r.Template.Name));
            if (namedNow.Count < named.Count) { missing += named.Count - namedNow.Count; GD.Print($"mapcheck {seed}: CB rooms lost: {string.Join(",", named.Except(namedNow))}");
                if (list) foreach (var lost in named.Except(namedNow)) { var pr = plain.Rooms.First(r => r.Template.Name == lost); var now = layout.Rooms.FirstOrDefault(r => r.GridX == pr.GridX && r.GridY == pr.GridY && r.Y == 0); GD.Print($"  {lost} @({pr.GridX},{pr.GridY}) {pr.Template.Shape} -> {now?.Template.Name} {now?.Template.Shape}"); }
                if (list) { var c2 = layout.Rooms.Where(r => r.Template.Shape == ScpcbD.Formats.RoomShape.Room2C).Select(r => $"{r.Template.Name}({r.GridX},{r.GridY})"); GD.Print("  corners now: " + string.Join(" ", c2)); var c1 = plain.Rooms.Where(r => r.Template.Shape == ScpcbD.Formats.RoomShape.Room2C).Select(r => $"{r.Template.Name}({r.GridX},{r.GridY})"); GD.Print("  corners plain: " + string.Join(" ", c1)); }
            }
            unplaced += gen.AnnexUnplaced.Count; overlaps += ov.Count;
            // one of each SCP (user 2026-12-16): annex rooms, hall links, and the CB SCP rooms by name
            foreach (var dg in layout.Annex.GroupBy(a => a.Number).Where(g => g.Count() > 1)) { dupes++; GD.Print($"mapcheck {seed}: DUPLICATE SCP-{dg.Key} x{dg.Count()} at {string.Join(" ", dg.Select(a => $"({a.Gx},{a.Gy})"))}"); }
            foreach (var dg in layout.Halls.SelectMany(h => h.Links).Where(l => l.number != "").GroupBy(l => l.number).Where(g => g.Count() > 1)) { dupes++; GD.Print($"mapcheck {seed}: DUPLICATE hall link SCP-{dg.Key} x{dg.Count()}"); }
            foreach (var dg in layout.Rooms.Where(r => r.Template.Commonness == 0 && r.Template.Name != MapGenerator.HallName && !MapGenerator.IsAnnex(r.Template)
                && !r.Template.Name.StartsWith("checkpoint") && !r.Extra.ContainsKey("gate")).GroupBy(r => r.Template.Name).Where(g => g.Count() > 1)) { dupes++; GD.Print($"mapcheck {seed}: DUPLICATE room {dg.Key} x{dg.Count()}"); }
            if (gen.BranchPoints > 0) { branchMaps++; branches += gen.BranchPoints; GD.Print($"mapcheck {seed}: {gen.BranchPoints} branch point(s)"); }
            clusters += gen.ClusterClass.Count;
            foreach (var c in gen.ClusterClass) { var k = c[..c.IndexOf(':')]; clusterKinds[k] = clusterKinds.GetValueOrDefault(k) + 1; }
            if (list) foreach (var c in gen.ClusterClass) GD.Print($"mapcheck {seed}: cluster {c}");
            foreach (var reg in layout.Regions)
            {
                int load = gen.AnnexInRegion(reg.Id);
                regions++; if (load == 0) emptyRegions++; maxLoad = System.Math.Max(maxLoad, load);
                if (list) GD.Print($"mapcheck {seed}: {reg.Label} {load} annex room(s)");
            }
            halls += gen.HallCells; spilled += gen.AnnexSpilled; moved += gen.Relocated; rescued += gen.Rescued; hubs += layout.Halls.Count(h => h.Hub);
            if (list) GD.Print($"mapcheck {seed}: {string.Join("; ", layout.Halls)}; moved {gen.Relocated}, rescued {gen.Rescued}");
            if (gen.AnnexUnplaced.Count > 0 || ov.Count > 0)
            {
                bad++;
                if (list)
                {
                    var sb = new System.Text.StringBuilder();
                    for (int y = 0; y <= layout.Height + 1; y++)
                    {
                        for (int x = 0; x <= layout.Width + 1; x++)
                        {
                            string n = layout.Names[x, y];
                            char ch = layout.Grid[x, y] == 0 ? '.' : n.StartsWith("annex_") ? (char)('A' + layout.Annex.FindIndex(a => a.Gx == x && a.Gy == y)) : '#';
                            sb.Append(ch);
                        }
                        sb.AppendLine();
                    }
                    GD.Print(sb.ToString());
                }
                GD.Print($"mapcheck {seed}: {layout.Annex.Count} placed" + (gen.AnnexUnplaced.Count > 0 ? $", NO ROOM {string.Join(",", gen.AnnexUnplaced)}" : "") +
                         string.Concat(ov.Select(o => $", {o.annex.Template.Name} x {o.other}")));
            }
        }
        GD.Print($"mapcheck: {dupes} duplicate SCP(s)");
        GD.Print($"mapcheck: {count} seeds, {bad} with problems ({unplaced} unplaced, {overlaps} overlaps), {missing} CB named rooms lost; {branches} branch points added on {branchMaps} maps; {hubs} hubs, {halls} hall cells, {moved} modules moved off overlaps, {rescued} placed by the overlap pass, {spilled} spilled into a neighbouring zone; {clusters} clusters ({string.Join(", ", clusterKinds.Select(k => $"{k.Key} {k.Value}"))})" +
                 (regions > 0 ? $"; {regions} regions, {emptyRegions} with no annex room, at most {maxLoad} in one" : ""));
        GD.Print($"mapcheck full scan: {fullBad} seeds with an annex overlap left; {fixedN} fixed by moving a module; {swapped} CB rooms swapped off a clash, {left} clashes no swap could clear; left by kind: " +
                 (kinds.Count == 0 ? "none" : string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}"))));
    }

    /// <summary>CreateMap. With annex SCP rooms to place, a layout where one found no room or
    /// overlaps a CB room is generated again with the next annex salt (the same seed always gives
    /// the same map); the best of up to 16 is kept.</summary>
    static int BoostAfter = int.TryParse(System.Environment.GetEnvironmentVariable("ANNEXBOOST"), out int ba) ? ba : 10;   // most seeds fit within 6 tries
    static int MaxAnnexAttempts = int.TryParse(System.Environment.GetEnvironmentVariable("ANNEXTRIES"), out int t) ? t : 96;   // 2026-12-16: 48 modules crowd the zones; bad seeds need up to ~40 salts. 2026-12-17: 56 modules (081-090 in): 2 seeds in 100 needed more than 48
    (MapGenerator gen, RoomFiller filler, FacilityLayout layout) GenerateLayout(IniFile ini, string seed, int mapSize, bool intro)
    {
        _lastIni = ini; _lastSeed = seed; _lastSize = mapSize; _lastIntro = intro;
        (MapGenerator, RoomFiller, FacilityLayout, List<RoomTemplate>)? best = null;
        int bestScore = int.MaxValue;
        int[]? extra = null;
        int boostAt = MapGenerator.LayoutVersion >= 14 ? System.Math.Min(5, BoostAfter) : BoostAfter;
        var avoid = new HashSet<(int, int)>(); var full = new HashSet<int>();
        var clashed = new HashSet<(int, int)>();
        LastAttempts = 0;
        // the same map again (a reload, a save): straight to the try that was kept
        string hintKey = MapHints.Key(seed, mapSize, intro, AnnexSpecs); var hint = MapHints.Find(hintKey); MapHints.Try? won = null;
        for (int attempt = 0; attempt < MaxAnnexAttempts; attempt++)
        {
            LastAttempts++;
            if (hint != null)
            {
                if (attempt > hint.Attempt) break;
                attempt = hint.Attempt; extra = hint.Extra; avoid = new HashSet<(int, int)>(hint.Avoid);
            }
            else
            // still modules left over after BoostAfter tries: their zone is too small on this seed - give each such zone one
            // more region and start again (deterministic, so a save rebuilds the same map; was up to 96 tries, ~37 s)
            if (MapGenerator.LayoutVersion >= 14 && attempt == boostAt && extra == null && full.Count > 0)
            {
                extra = new int[3]; foreach (int z in full) extra[z] = 1;   // (every zone that was ever too small, not only on the best try)
                avoid.Clear(); best = null; bestScore = int.MaxValue;
                if (System.Environment.GetEnvironmentVariable("OVERLAPLOG") == "1") GD.Print($"annex: stuck; one more region for zones {string.Join(",", extra)}");
            }
            else if (attempt == boostAt && extra == null && best is { } bb && bb.Item1.AnnexUnplaced.Count > 0)
            {
                extra = new int[3];
                foreach (var num in bb.Item1.AnnexUnplaced)
                    if (bb.Item1.AnnexSpecs.Find(x => x.Number == num) is { } sp) extra[sp.Zone] = 1;
                best = null; bestScore = int.MaxValue;
                if (System.Environment.GetEnvironmentVariable("OVERLAPLOG") == "1") GD.Print($"annex: {string.Join(",", bb.Item1.AnnexUnplaced)} won't fit; one more region for zones {string.Join(",", extra)}");
            }
            var swA = Stopwatch.StartNew();
            var templates = RoomTemplate.LoadAll(ini, out _);
            long tLoad = swA.ElapsedMilliseconds; BenchTemplatesMs += tLoad;
            if (MapGenerator.LayoutVersion >= 12) HallRoomSpecs.AddTemplates(templates);   // the alternate halls, junctions and living quarters (World/HallRooms.cs)
            StorageRoomSpecs.AddTemplates(templates);   // the procedural storage rooms (World/StorageRooms.cs)
            if (MapGenerator.LayoutVersion >= 21) HallRoomSpecs.AddEventTemplates(templates);
            if (MapGenerator.LayoutVersion >= 23) SubLevelSpecs.AddTemplates(templates); if (MapGenerator.LayoutVersion >= 25) HallRoomSpecs.AddCornerTemplates(templates);
            Templates = templates;
            var gen = new MapGenerator(templates, Extents) { IntroEnabled = intro, AnnexSalt = extra == null ? attempt : attempt - boostAt, MultiZone = MapGenerator.MultiZoneDefault, ExtraRegions = extra };
            // layout 14: a cell where a chamber ran into one of CB's rooms on an earlier try stays empty. SCP-106's room could stand
            // on the same spot every time with some chamber always beside it: 96 tries, two and a half minutes (1 seed in 120)
            if (MapGenerator.LayoutVersion >= 14) gen.AnnexAvoid.UnionWith(avoid);
            var asked = new MapHints.Try(attempt, extra, avoid.ToArray());
            if (AnnexSpecs != null) gen.AnnexSpecs.AddRange(AnnexSpecs);
            var filler = new RoomFiller(gen, seed) { LoadHeightmap = LoadHeightmap };
            gen.FillRoom = filler.Fill;
            gen.TemplateLightCount = rt => GetRMesh(rt)?.TemplateLightCount() ?? 0;
            gen.TemplateTris = TemplateTris;
            long tPre = swA.ElapsedMilliseconds;
            var layout = gen.Generate(seed, mapSize);
            if (System.Environment.GetEnvironmentVariable("OVERLAPLOG") == "1") GD.Print($"annex attempt {attempt}: templates {tLoad} ms, setup {tPre - tLoad} ms, generate {swA.ElapsedMilliseconds - tPre} ms");
            if (gen.AnnexSpecs.Count == 0) return Fit((gen, filler, layout));
            // layout 4+: room clashes the third check (MapGenerator.Audit.cs) could not swap away count too
            int score = gen.AnnexUnplaced.Count * 10 + gen.AnnexProblemCount() + (MapGenerator.LayoutVersion >= 4 ? gen.AuditLeft * 5 : 0)
                + (MapGenerator.LayoutVersion >= 9 && gen.OfficeUnplaced != null && attempt < (MapGenerator.LayoutVersion >= 12 ? 5 : 6) ? 1 : 0);   // layout 9: no room for the office in front of SCP-106: a few more tries
            if (MapGenerator.LayoutVersion >= 10) score += gen.LockedOut().Count * 20;   // a lockdown lifted only from beyond it: never such a map (the overlap checks may move a room after it's placed)
            if (MapGenerator.LayoutVersion >= 11) score += gen.NamedUnplaced.Count * 20;   // a map without one of CB's own rooms (SCP-895's coffin): try again
            if (MapGenerator.LayoutVersion >= 23) score += gen.ShaftsUnplaced.Count * 100;   // a sub-level nobody can get to (seed xgci5nq): never such a map
            if (score < bestScore) { bestScore = score; best = (gen, filler, layout, templates); won = asked; }
            if (System.Environment.GetEnvironmentVariable("OVERLAPLOG") == "1") GD.Print($"annex attempt {attempt}: score {score} named [{string.Join(",", gen.NamedUnplaced.Concat(gen.LockedOut()))}] unplaced {gen.AnnexUnplaced.Count} ({string.Join(",", gen.AnnexUnplaced)}) audit left {gen.AuditLeft} [{string.Join("; ", gen.MapOverlaps().Where(o => o.Kind != "room/room").Select(o => $"{o.Kind} {o.A} x {o.B}"))}] audit [{string.Join("; ", gen.AuditHits)}]");
            if (score == 0) break;
            foreach (var num in gen.AnnexUnplaced) if (gen.AnnexSpecs.Find(x => x.Number == num) is { } sp) full.Add(sp.Zone);
            if (MapGenerator.LayoutVersion >= 14) foreach (var o in gen.MapOverlaps()) if (o.Kind == "module/room" && o.Module is { } cell) avoid.Add(cell);
            // layout 21: and a cell where one of CB's own rooms has clashed twice gets no named room again. Those are placed the same way every
            // time: a cafeteria hard against a checkpoint cost all 96 tries, two and a half minutes (seed b7)
            if (MapGenerator.LayoutVersion >= 21) foreach (var h in gen.AuditHits) foreach (var q in new[] { h.A, h.B }) { var c = (q.GridX, q.GridY); if (!clashed.Add(c)) avoid.Add(c); }
        }
        var b = best!.Value; if (hint == null && won != null) MapHints.Keep(hintKey, won);
        Templates = b.Item4;
        return Fit((b.Item1, b.Item2, b.Item3));
    }

    /// <summary>An older save's map: if this margin doesn't give its width, the one before (2) does.</summary>
    (MapGenerator, RoomFiller, FacilityLayout) Fit((MapGenerator, RoomFiller, FacilityLayout) r)
    {
        if (MapGenerator.ExpectedMapW is not int ew || !r.Item1.MultiZone || r.Item3.Width + 2 == ew || MapGenerator.MarginW == 2) return r;
        GD.Print($"load: map width {r.Item3.Width + 2} isn't the save's {ew}: regenerating with the old margin");
        MapGenerator.MarginW = 2;
        MapGenerator.ExpectedMapW = null;
        return GenerateLayout(_lastIni!, _lastSeed!, _lastSize, _lastIntro);
    }
    IniFile? _lastIni; string? _lastSeed; int _lastSize; bool _lastIntro;

    const string RoomList = "user://roomprefetch.txt";
    /// <summary>Load time (2026-12-28): the map is worked out on a thread of its own (it's all arithmetic) while this one builds the kinds
    /// of room the last map had, most of which this one has too. The map is the same either way. --no-meanwhile: one after the other.</summary>
    (MapGenerator gen, RoomFiller filler, FacilityLayout layout) GenerateMeanwhile(IniFile ini, string seed, int mapSize, bool intro)
    {
        var list = ProjectSettings.GlobalizePath(RoomList); string[] names = System.Array.Empty<string>();
        try { if (System.IO.File.Exists(list)) names = System.IO.File.ReadAllLines(list); } catch (System.Exception) { }
        if (names.Length == 0 || ScpcbD.Core.CmdArgs.All.Contains("--no-meanwhile")) return GenerateLayout(ini, seed, mapSize, intro);
        _ = GamePaths.DataRoot; (MapGenerator, RoomFiller, FacilityLayout)? res = null; System.Exception? err = null;
        var th = new System.Threading.Thread(() => { try { res = GenerateLayout(ini, seed, mapSize, intro); } catch (System.Exception e) { err = e; } }, 16 << 20) { IsBackground = true, Name = "map" };
        th.Start();
        try
        {
            var all = RoomTemplate.LoadAll(ini, out _); HallRoomSpecs.AddTemplates(all); StorageRoomSpecs.AddTemplates(all); if (MapGenerator.LayoutVersion >= 21) HallRoomSpecs.AddEventTemplates(all); if (MapGenerator.LayoutVersion >= 23) SubLevelSpecs.AddTemplates(all); if (MapGenerator.LayoutVersion >= 25) HallRoomSpecs.AddCornerTemplates(all);
            var by = new Dictionary<string, RoomTemplate>(); foreach (var t in all) by.TryAdd(t.Name, t);
            var want = names.Where(by.ContainsKey).Select(n => by[n]).Where(t => !_protos.ContainsKey(t.Name) && !MapGenerator.IsAnnex(t)).ToList();
            TextureCache.Preload(TexturesOf(want));
            foreach (var t in want) { if (!th.IsAlive) break; GetProto(t); }
        }
        catch (System.Exception e) { GD.PushWarning($"rooms ahead: {e}"); }   // (built when they're needed, then)
        th.Join();
        if (err != null) throw new System.Exception("map generation", err);
        return res!.Value;
    }

    List<string> TexturesOf(IEnumerable<RoomTemplate> rooms)
    {
        var texPaths = new List<string>();
        foreach (var rt in rooms)
        {
            if (MapGenerator.IsAnnex(rt) || _protos.ContainsKey(rt.Name) || GetRMesh(rt) is not { } rm) continue;
            string dir = System.IO.Path.GetDirectoryName(GamePaths.Resolve(rt.MeshPath))!;
            foreach (var surf in rm.Surfaces)
                for (int i = 0; i < 2; i++)
                    if (!string.IsNullOrEmpty(surf.Textures[i])) texPaths.Add(System.IO.Path.Combine(dir, surf.Textures[i]!));
        }
        return texPaths;
    }

    /// <summary>The last game's room templates (user 2026-12-29: faster reloads). --no-keep: built anew every time.</summary>
    static readonly Dictionary<string, Node3D> Handed = new(); static readonly Dictionary<string, RMesh> HandedMesh = new();
    internal static readonly bool NoKeep = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--no-keep") >= 0;
    /// <summary>Names the map being played: what's worked out from its walls alone is kept under it for a reload.</summary>
    public string MapKey = "";

    // ---- the same map laid out once more, ready for a reload: worked out on a quiet thread when the player dies or opens the pause
    // menu (1.2 s of a reload; while playing, its garbage would be felt). Only for the very map being played.
    static (string seed, int size, bool intro)? _playing; static (string key, System.Threading.Tasks.Task<(MapGenerator, RoomFiller, FacilityLayout)?> task, Facility f)? _ahead;
    public static void Ahead()
    {
        if (NoKeep || _playing is not { } p || _me == null || !IsInstanceValid(_me)) return;
        string key = MapHints.Key(p.seed, p.size, p.intro, AnnexSpecs); if (_ahead is { } a) { if (a.key == key) return; DropAhead(); }
        var f = new Facility(); foreach (var (k, m) in _me._rmesh) f._rmesh[k] = m; var ini = IniFile.Load(GamePaths.Resolve("Data\\rooms.ini"));
        var done = new System.Threading.Tasks.TaskCompletionSource<(MapGenerator, RoomFiller, FacilityLayout)?>();
        new System.Threading.Thread(() => { try { done.SetResult(f.GenerateLayout(ini, p.seed, p.size, p.intro)); } catch (System.Exception e) { GD.Print($"map ahead: {e.Message}"); done.SetResult(null); } }, 16 << 20)
            { IsBackground = true, Name = "map ahead", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        _ahead = (key, done.Task, f);
    }
    static void DropAhead() { if (_ahead is not { } a) return; _ahead = null; a.task.ContinueWith(_ => Callable.From(() => { if (IsInstanceValid(a.f)) a.f.Free(); }).CallDeferred()); }
    (MapGenerator, RoomFiller, FacilityLayout)? TakeAhead(string seed, int size, bool intro)
    {
        if (_ahead is not { } a) return null;
        if (a.key != MapHints.Key(seed, size, intro, AnnexSpecs)) { DropAhead(); return null; }
        _ahead = null; var res = a.task.Result; if (res != null) { Templates = a.f.Templates; _lastIni = a.f._lastIni; _lastSeed = seed; _lastSize = size; _lastIntro = intro; }
        a.f.Free(); return res;
    }
    static Facility? _me;

    void Build(string seed, int mapSize, bool intro)
    {
        foreach (var (k, p) in Handed) if (IsInstanceValid(p)) _protos[k] = p;
        foreach (var (k, m) in HandedMesh) _rmesh[k] = m;
        Handed.Clear(); HandedMesh.Clear(); _me = this;
        var sw = Stopwatch.StartNew();
        // the sculpted meshes (SCP-077's skull, SCP-076-2) mesh on worker threads while the map generates (load time)
        ScpcbD.Annex.AnnexModels10.Preload077();
        ScpcbD.Annex.AbleModel.Preload(); ScpcbD.Annex.LabelStore.Preload(); ScpcbD.Annex.ModelStore.Preload();
        var ini = IniFile.Load(GamePaths.Resolve("Data\\rooms.ini"));
        var (gen, filler, layout) = TakeAhead(seed, mapSize, intro) ?? GenerateMeanwhile(ini, seed, mapSize, intro); _playing = (seed, mapSize, intro);
        Filler = filler;
        ScpcbD.Core.LoadTimer.Mark("generate");
        Layout = layout; MapKey = NoKeep ? "" : MapHints.Key(seed, mapSize, intro, AnnexSpecs) + $"|{Layout.Rooms.Count}|{Layout.Doors.Count}";
        var here = Layout.Rooms.Select(r => r.Template.Name).ToHashSet();
        foreach (var k in _protos.Keys.Where(k => !here.Contains(k)).ToList()) { if (_protos[k] is { } p && IsInstanceValid(p)) p.Free(); _protos.Remove(k); }
        Init = GameInit.Run(gen, Layout, intro, ScpcbD.Core.Difficulty.Aggressive, ScpcbD.Core.Difficulty.IsChaos ? 1.3f : 1f);
        MapFound = new bool[Layout.Width + 2, Layout.Height + 2];
        ItemFactory = gen.Items;
        long genMs = sw.ElapsedMilliseconds;
        if (gen.AnnexSpecs.Count > 0)
        {
            GD.Print($"Annex in map: {string.Join(", ", Layout.Annex)}" + (gen.AnnexUnplaced.Count > 0 ? $"; NO ROOM FOR {string.Join(", ", gen.AnnexUnplaced)}" : ""));
            foreach (var (a, o) in gen.AnnexOverlaps()) GD.PushWarning($"Annex room {a.Template.Name} overlaps {o}");
            // the full overlap scan (MapGenerator.Overlaps.cs): what was corrected, and anything left
            var left = gen.MapOverlaps().Where(o => o.Kind != "room/room" || !o.B.Contains(" by ")).ToList();
            GD.Print($"Map overlaps: {gen.OverlapsFixed} annex modules moved, {gen.Relocated + gen.Rescued} moved/placed along new halls, {gen.RoomsSwapped} CB rooms swapped off a clash; {left.Count} left");
            foreach (var o in left) GD.PushWarning($"Map overlap left: {o.Kind} {o.A} x {o.B}");
            GD.Print($"Overlap audit (check 3): {gen.AuditFixed} rooms swapped off a clash; {gen.AuditHits.Count} left");
            foreach (var h in gen.AuditHits) GD.PushWarning($"Overlap audit: {h}");
        }

        // --roomdump=FILE: every room's name and cell (to compare two runs of one seed)
        if (ScpcbD.Core.CmdArgs.All.FirstOrDefault(x => x.StartsWith("--roomdump=")) is { } rd)
            System.IO.File.WriteAllLines(rd[11..], Layout.Rooms.Select(r0 => $"{r0.Template.Name} {r0.X:0.##} {r0.Y:0.##} {r0.Z:0.##} {r0.Angle}").Prepend($"seed '{seed}' size {mapSize} intro {intro} multi {MapGenerator.MultiZoneDefault} layout {MapGenerator.LayoutVersion} margin {MapGenerator.MarginW} nohubs {MapGenerator.NoTramHubs} expectW {MapGenerator.ExpectedMapW} specs {AnnexSpecs?.Count} attempts {LastAttempts} swapped {gen.RoomsSwapped} relocated {gen.Relocated + gen.Rescued} annex {string.Join(",", Layout.Annex)}"));
        var rooms = new Node3D { Name = "Rooms" };
        AddChild(rooms);
        // the rooms' textures decoded in parallel first (RMeshBuilder then finds them cached)
        {
            var kindsOf = Layout.Rooms.Select(r => r.Template).Distinct().ToList();
            TextureCache.Preload(TexturesOf(kindsOf));
            // for the next load (GenerateMeanwhile): the dearest to build first
            try { System.IO.File.WriteAllLines(ProjectSettings.GlobalizePath(RoomList), kindsOf.Where(t => !MapGenerator.IsAnnex(t)).Select(t => t.Name).OrderByDescending(n => TramHubSpecs.Is(n) || HallRoomSpecs.Is(n) || StorageRoomSpecs.Is(n)).ThenBy(n => n, System.StringComparer.Ordinal)); }
            catch (System.Exception) { }   // (another copy of the game is writing it)
            ScpcbD.Core.LoadTimer.Mark("textures");
        }
        if (ScpcbD.Core.CmdArgs.All.Contains("--lowrooms"))
            foreach (var rt in Layout.Rooms.Select(r => r.Template).Distinct().OrderBy(t => t.Name))
                if (!MapGenerator.IsAnnex(rt) && Extents(rt) is { } ex && ex.min.Y < -100) GD.Print($"lowrooms {rt.Name} y {ex.min.Y:0}..{ex.max.Y:0} x {ex.min.X:0}..{ex.max.X:0} z {ex.min.Z:0}..{ex.max.Z:0}");
        long tProto = 0, tDup = 0;
        Room079Annex.Replaced = null;
        foreach (var r in Layout.Rooms)
        {
            long q0 = Stopwatch.GetTimestamp();
            Node3D? proto;
            bool ownProto = false;   // built for this map only (not GetProto's cache): freed once duplicated
            // SCP-079's room: CB's upper part, the annex's room under it (Room079Annex), when there's space
            if (r.Template.Name == Room079Annex.Room && Room079Annex.Enabled && Room079Annex.Replaced == null && GetRMesh(r.Template) is { } m79
                && !Room079Annex.Blocked(r, Layout.Rooms, GetRMesh))
            {
                proto = RMeshBuilder.Build(Room079Annex.Cut(m79), GamePaths.Resolve(r.Template.MeshPath), r.Template.Name);
                ownProto = true;
                Room079Annex.Replaced = r;
                r.Waypoints.RemoveAll(w => Room079Annex.InCutChamber(r, w.X, w.Y, w.Z));
                ItemFactory.Items.RemoveAll(it => it.Room == r && Room079Annex.InCutChamber(r, it.X, it.Y, it.Z));
            }
            else proto = (KindOf(r) == MapGenerator.KindShz && IsCbRoom(r)) || r.Template.Name == Checkpoints.Shz ? GetSkinProto(r.Template, MapGenerator.KindShz)
                : KindOf(r) == MapGenerator.KindLqz && (IsCbRoom(r) || TramHubSpecs.Is(r.Template.Name)) ? GetSkinProto(r.Template, MapGenerator.KindLqz)
                : GetProto(r.Template);
            long q1 = Stopwatch.GetTimestamp(); tProto += q1 - q0;
            if (proto == null) continue;
            var node = (Node3D)proto.Duplicate();
            if (ownProto) proto.Free();   // was left orphaned: a whole room079 (~70 nodes) per load in one window (2026-12-17)
            tDup += Stopwatch.GetTimestamp() - q1;
            node.Name = $"{r.Index:000}_{r.Template.Name}";
            node.Position = Units.FromBlitz(r.X, r.Y, r.Z);
            node.Rotation = new Vector3(0, Mathf.DegToRad(r.Angle), 0);
            node.SetMeta(Sn.Of("room_index"), r.Index);
            rooms.AddChild(node);
            Streamer.Add(node, node.Position);   // hidden until the camera comes near (load time)
            RoomNodes[r] = node;
            if (r.Extra.ContainsKey("cpHigh")) CheckpointRooms.SignLqz(node);   // the checkpoint up to a living quarters
            GateSign.Apply(r, node); // gates C, D... (multi-zone): their own letter on the GATE A sign
        }

        // room2servers2's lower door: a maintenance room behind it, unless a neighbour's own lower level is there
        foreach (var r in Layout.Rooms.Where(r => r.Template.Name == ServerBasement.Room && RoomNodes.ContainsKey(r)))
        {
            var inv = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(r.Angle)), Units.FromBlitz(r.X, r.Y, r.Z)).AffineInverse();
            bool Inside(float x, float y, float z) => ServerBasement.InSpace(inv * Units.FromBlitz(x, y, z));
            if (!ScpcbD.Core.CmdArgs.All.Contains("--blockbasement") && !ServerBasement.Blocked(r, Layout.Rooms, GetRMesh)) { RoomNodes[r].AddChild(ServerBasement.Build()); continue; }
            GD.Print($"server basement: no room under {r.Template.Name}'s neighbour at ({r.X:0},{r.Z:0}), its lower door locked");
            foreach (var d in Layout.Doors.Where(d => d.Room == r && Inside(d.X, d.Y, d.Z + 0.1f) | Inside(d.X, d.Y, d.Z - 0.1f) | Inside(d.X + 0.1f, d.Y, d.Z) | Inside(d.X - 0.1f, d.Y, d.Z))) d.Locked = true;
            ItemFactory.Items.RemoveAll(it => it.Room == r && Inside(it.X, it.Y, it.Z));
            r.Waypoints.RemoveAll(w => Inside(w.X, w.Y, w.Z));
        }
        var kinds = RoomNodes.GroupBy(k => k.Value).ToDictionary(g => g.Key, g => g.First().Key.Template.Name);
        using (ScpcbD.Core.LoadProf.T("Fac.FitBig")) Streamer.FitBig(n => kinds.GetValueOrDefault(n));   // the rooms are complete: the big ones by their real bounds
        ScpcbD.Core.LoadTimer.Mark($"rooms[load {tProto * 1000 / Stopwatch.Frequency} (parse {ParseTicks * 1000 / Stopwatch.Frequency}) copy {tDup * 1000 / Stopwatch.Frequency}]");
        Lights = new LightStreamer { Name = "LightStreamer", Root = rooms };
        using (ScpcbD.Core.LoadProf.T("Fac.Lights")) AddChild(Lights);
        AddChild(Streamer);
        using (ScpcbD.Core.LoadProf.T("Fac.PocketDim")) BuildPocketDimension();

        // Levers (r\Levers): one node per FillRoom lever spec, keyed by room and handle object.
        var leverRoot = new Node3D { Name = "Levers" };
        AddChild(leverRoot);
        foreach (var r in Layout.Rooms)
            foreach (var (obj, pitch, yaw) in r.LeverSpecs)
            {
                using var __lv = ScpcbD.Core.LoadProf.T("Fac.Lever");
                var l = LeverNode.Create(r.Objects[obj], yaw + r.Angle, pitch);
                leverRoot.AddChild(l);
                Levers.Add(l);
                LeverByObj[(r, obj)] = l;
            }

        var doors = _doorRoot = new Node3D { Name = "Doors" };
        AddChild(doors);
        var byData = new Dictionary<DoorInstance, DoorNode>();
        foreach (var d in Layout.Doors)
        {
            DoorNode dn; using (ScpcbD.Core.LoadProf.T("Fac.DoorCreate")) dn = DoorNode.Create(d);
            Doors.Add(dn);
            byData[d] = dn;
            _doorByData[d] = dn;
            using (ScpcbD.Core.LoadProf.T("Fac.DoorAdd")) doors.AddChild(dn);
            Streamer.Add(dn, dn.Position);
        }
        foreach (var dn in Doors)
            if (dn.Data.LinkedDoor != null && byData.TryGetValue(dn.Data.LinkedDoor, out var other))
            { dn.LinkedDoor = other; dn.LinkedInStep = dn.Data.Open == other.Data.Open; }

        ScpcbD.Core.LoadTimer.Mark("doors");
        _itemRoot = new Node3D { Name = "Items" };
        AddChild(_itemRoot);
        foreach (var it in ItemFactory.Items) if (!it.Hidden && !Init.StartInventory.Contains(it)) AddItemNode(it);

        GD.Print($"Facility '{seed}': {Layout.Rooms.Count} rooms ({_protos.Count} templates), {Layout.Doors.Count} doors, {ItemFactory.Items.Count} items, {Init.Events.Count} events, rng {gen.Rng.State}; " +
                 $"generate {genMs} ms, build {sw.ElapsedMilliseconds - genMs} ms");
    }

    /// <summary>Red channel of a CB image, for PlaceForest's detail scatter.</summary>
    static (int, int, System.Func<int, int, int>)? LoadHeightmap(string cbPath)
    {
        var img = TextureCache.LoadImageAny(GamePaths.Resolve(cbPath));
        if (img == null) return null;
        img.Convert(Image.Format.Rgba8);
        var data = img.GetData();
        int w = img.GetWidth(), h = img.GetHeight();
        return (w, h, (x, y) => x >= 0 && y >= 0 && x < w && y < h ? data[(y * w + x) * 4] : 0);
    }

    public static long ParseTicks;
    public RMesh? GetRMesh(RoomTemplate rt)
    {
        if (!rt.MeshPath.EndsWith(".rmesh", System.StringComparison.OrdinalIgnoreCase)) return null;
        if (!_rmesh.TryGetValue(rt.Name, out var m))
        {
            long l0 = Stopwatch.GetTimestamp();
            _rmesh[rt.Name] = m = RMesh.Load(GamePaths.Resolve(rt.MeshPath));
            ParseTicks += Stopwatch.GetTimestamp() - l0;
        }
        return m;
    }

    readonly Dictionary<string, List<(System.Numerics.Vector3, System.Numerics.Vector3, System.Numerics.Vector3)>?> _tris = new();
    /// <summary>The room's drawn triangles in raw rmesh units, for the generator's floor-plan overlap test.</summary>
    IReadOnlyList<(System.Numerics.Vector3, System.Numerics.Vector3, System.Numerics.Vector3)>? TemplateTris(RoomTemplate rt)
    {
        if (_tris.TryGetValue(rt.Name, out var t)) return t;
        if (SubLevelSpecs.Is(rt.Name)) return _tris[rt.Name] = SubLevelSpecs.FloorTris();
        if (HallRoomSpecs.Is(rt.Name)) return _tris[rt.Name] = HallRoomSpecs.FloorTris(rt.Name);
        if (StorageRoomSpecs.Is(rt.Name)) return _tris[rt.Name] = StorageRoomSpecs.FloorTris();
        if (TramHubSpecs.Is(rt.Name)) return _tris[rt.Name] = TramHubSpecs.FloorTris();
        if (MapGenerator.IsAnnex(rt) || GetRMesh(rt) is not { } m) return _tris[rt.Name] = null;
        var list = new List<(System.Numerics.Vector3, System.Numerics.Vector3, System.Numerics.Vector3)>();
        foreach (var s in m.Surfaces)
        {
            if (s.IsAlpha) continue;
            for (int i = 0; i + 2 < s.Indices.Length; i += 3) list.Add((s.Positions[s.Indices[i]], s.Positions[s.Indices[i + 1]], s.Positions[s.Indices[i + 2]]));
        }
        return _tris[rt.Name] = list;
    }

    /// <summary>GetMeshExtents of the room's drawn mesh, in raw rmesh units.</summary>
    (System.Numerics.Vector3 min, System.Numerics.Vector3 max)? Extents(RoomTemplate rt)
    {
        if (_extents.TryGetValue(rt.Name, out var e)) return e;
        if (SubLevelSpecs.Is(rt.Name)) return _extents[rt.Name] = SubLevelSpecs.Extents(rt.Name);
        if (HallRoomSpecs.Is(rt.Name)) return _extents[rt.Name] = HallRoomSpecs.Extents(rt.Name);
        if (StorageRoomSpecs.Is(rt.Name)) return _extents[rt.Name] = StorageRoomSpecs.Extents();
        if (TramHubSpecs.Is(rt.Name)) return _extents[rt.Name] = TramHubSpecs.Extents();
        var m = GetRMesh(rt);
        if (m == null) return _extents[rt.Name] = null;
        var mn = new System.Numerics.Vector3(float.PositiveInfinity);
        var mx = new System.Numerics.Vector3(float.NegativeInfinity);
        foreach (var s in m.Surfaces)
            foreach (var p in s.Positions) { mn = System.Numerics.Vector3.Min(mn, p); mx = System.Numerics.Vector3.Max(mx, p); }
        return _extents[rt.Name] = (mn, mx);
    }

    /// <summary>Layout 3: the kind of region a room stands in (SHZ rooms get ShzSkin's iron and metal, LQZ rooms and hubs
    /// green-striped office walls).</summary>
    int KindOf(RoomInstance r) => r.Region >= 0 && r.Region < Layout.Regions.Count ? Layout.Regions[r.Region].Kind : MapGenerator.KindNormal;
    static bool IsCbRoom(RoomInstance r) => !MapGenerator.IsAnnex(r.Template) && !StorageRoomSpecs.Is(r.Template.Name) && !TramHubSpecs.Is(r.Template.Name) && !HallRoomSpecs.Is(r.Template.Name);
    readonly Dictionary<(string, int), Node3D?> _skinProtos = new();
    Node3D? GetSkinProto(RoomTemplate rt, int kind)
    {
        if (_skinProtos.TryGetValue((rt.Name, kind), out var p)) return p;
        var b = GetProto(rt);
        if (b == null) return _skinProtos[(rt.Name, kind)] = null;
        var copy = (Node3D)b.Duplicate();
        using (ScpcbD.Core.LoadProf.T("Proto.Skin")) { if (kind == MapGenerator.KindShz) ShzSkin.Apply(copy); else ShzSkin.ApplyLqz(copy); }
        if (rt.Name == Checkpoints.Shz) CheckpointRooms.DressShz(copy);
        return _skinProtos[(rt.Name, kind)] = copy;
    }

    /// <summary>A CB room as built, to copy (SCP-184's rooms).</summary>
    public Node3D? Prototype(RoomTemplate rt) => GetProto(rt);
    Node3D? GetProto(RoomTemplate rt)
    {
        if (_protos.TryGetValue(rt.Name, out var p)) return p;
        if (MapGenerator.IsAnnex(rt)) return _protos[rt.Name] = null!; // built by the annex (ScpcbD.Annex)
        if (SubLevelSpecs.Is(rt.Name)) return _protos[rt.Name] = SubLevelRooms.Build(rt.Name);
        if (HallRoomSpecs.Is(rt.Name)) { using var __ph = ScpcbD.Core.LoadProf.T("Proto.Hall"); return _protos[rt.Name] = HallRooms.Build(rt.Name); }
        if (StorageRoomSpecs.Is(rt.Name)) { using var __ps = ScpcbD.Core.LoadProf.T("Proto.Storage"); return _protos[rt.Name] = StorageRooms.Build(rt.Name); }
        if (TramHubSpecs.Is(rt.Name)) { using var __pt = ScpcbD.Core.LoadProf.T("Proto.Tram"); return _protos[rt.Name] = TramHub.Build(rt.Name); }   // the hall hangs off its first cell
        RMesh? m; using (ScpcbD.Core.LoadProf.T("Proto.GetRMesh")) m = GetRMesh(rt);
        if (m == null)
        {
            // .b3d room (e.g. pocket dimension pieces): placeholder until those rooms are ported.
            GD.PushWarning($"Room '{rt.Name}' uses non-rmesh mesh '{rt.MeshPath}', skipped for now");
            return _protos[rt.Name] = null!;
        }
        return _protos[rt.Name] = RMeshBuilder.Build(m, GamePaths.Resolve(rt.MeshPath), rt.Name);
    }

    ItemNode AddItemNode(ScpcbD.Sim.Items.ItemInstance it)
    {
        var n = ItemNode.Create(it);
        Items.Add(n);
        _itemRoot.AddChild(n);
        return n;
    }

    Node3D? _doorRoot;
    /// <summary>CreateDoor after the map is built (the maintenance tunnels' elevator doors).</summary>
    public DoorNode AddRuntimeDoor(DoorInstance d)
    {
        d.Index = Layout.Doors.Count;
        Layout.Doors.Add(d);
        var dn = DoorNode.Create(d);
        Doors.Add(dn);
        _doorByData[d] = dn;
        (_doorRoot ?? this).AddChild(dn);
        return dn;
    }

    /// <summary>RemoveItem for an item lying in the world.</summary>
    public void RemoveItem(ItemNode item) { Items.Remove(item); item.QueueFree(); }

    public ItemNode AddItemNodePublic(ScpcbD.Sim.Items.ItemInstance it) => AddItemNode(it);

    /// <summary>CreateItem at runtime (Blitz world units), off the map RNG.</summary>
    public ItemNode SpawnItem(string name, string tempName, float x, float y, float z) =>
        AddItemNode(ItemFactory.Create(name, tempName, x, y, z, _runtimeRng));

    public ItemNode SpawnItem(string name, string tempName, float x, float y, float z, int r, int g, int b, float a) =>
        AddItemNode(ItemFactory.Create(name, tempName, x, y, z, _runtimeRng, r, g, b, a));

    List<System.Numerics.Vector3>? _waypointsN;
    List<Vector3>? _waypoints;

    /// <summary>Room waypoints (TempWayPoints from the rmesh files) in Blitz world units; CB's
    /// "w\door = Null" waypoints that SCP-173 teleports between.</summary>
    public List<Vector3> Waypoints
    {
        get
        {
            if (_waypoints != null) return _waypoints;
            _waypoints = new List<Vector3>();
            foreach (var r in Layout.Rooms)
                foreach (var w in r.Waypoints) _waypoints.Add(new Vector3(w.X, w.Y, w.Z));
            foreach (var (room, node) in RoomNodes)
            {
                var ents = node.GetNodeOrNull<Node3D>("Entities");
                if (ents == null) continue;
                foreach (var c in ents.GetChildren())
                    if (c is Node3D m && m.HasMeta(Sn.Of("kind")) && (string)m.GetMeta(Sn.Of("kind")) == "waypoint")
                    {
                        var g = node.Transform * (ents.Transform * m.Position);
                        _waypoints.Add(new Vector3(g.X, g.Y, -g.Z) / Units.BlitzToMeters);
                    }
            }
            return _waypoints;
        }
    }

    /// <summary>The room whose 8x8 cell contains a Godot-space point (closest floor level).</summary>
    public RoomInstance? RoomAt(Vector3 godotPos)
    {
        var b = new Vector3(godotPos.X, godotPos.Y, -godotPos.Z) / Units.BlitzToMeters;
        RoomInstance? best = null; float bestDy = float.MaxValue;
        foreach (var r in RoomsBy(b.X, b.Z))
        {
            if (Mathf.Abs(r.X - b.X) > 4f || Mathf.Abs(r.Z - b.Z) > 4f) continue;
            float dy = Mathf.Abs(r.Y - b.Y);
            if (dy < bestDy) { bestDy = dy; best = r; }
        }
        return best;
    }

    // the rooms whose middle is within 12 units each way of a point's 8-unit square, in the layout's order (perf 2026-12-24)
    readonly Dictionary<(int, int), List<RoomInstance>> _cells = new(); FacilityLayout? _cellsOf; int _cellsN;
    static readonly List<RoomInstance> NoRooms = new();
    internal List<RoomInstance> RoomsBy(float bx, float bz)
    {
        if (_cellsOf != Layout || _cellsN != Layout.Rooms.Count)
        {
            _cells.Clear(); _cellsOf = Layout; _cellsN = Layout.Rooms.Count;
            foreach (var r in Layout.Rooms)
            {
                int x0 = Mathf.FloorToInt((r.X - 12.01f) / 8), x1 = Mathf.FloorToInt((r.X + 12.01f) / 8), z0 = Mathf.FloorToInt((r.Z - 12.01f) / 8), z1 = Mathf.FloorToInt((r.Z + 12.01f) / 8);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) { if (!_cells.TryGetValue((x, z), out var l)) _cells[(x, z)] = l = new(); l.Add(r); }
            }
        }
        return _cells.TryGetValue((Mathf.FloorToInt(bx / 8), Mathf.FloorToInt(bz / 8)), out var c) ? c : NoRooms;
    }

    readonly Dictionary<DoorInstance, DoorNode> _doorByData = new();
    public DoorNode? DoorFor(DoorInstance? d) => d != null && _doorByData.TryGetValue(d, out var n) ? n : null;

    WaypointGraph? _graph;
    /// <summary>InitWayPoints, built on first use (needs the physics world for sight checks).</summary>
    public WaypointGraph GetWaypointGraph(PhysicsDirectSpaceState3D space)
    {
        if (_graph != null) return _graph;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _graph = WaypointGraph.Build(this, space);
        // PATHBENCH=1: route search timing and how much of each zone (CB rooms, SCP rooms) the start room reaches
        if (System.Environment.GetEnvironmentVariable("PATHBENCH") == "1")
        {
            var rng = new System.Random(1); var path = new Waypoint?[20]; int ok = 0, none = 0; double worst = 0;
            var pbw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 200; i++)
            {
                var a1 = _graph.All[rng.Next(_graph.All.Count)].B; var b1 = _graph.All[rng.Next(_graph.All.Count)].B;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                int st = _graph.FindPath(a1, b1, path, (p, q) => true);
                worst = System.Math.Max(worst, (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                if (st == 1) ok++; else if (st == 2) none++;
            }
            GD.Print($"pathbench: {_graph.All.Count} waypoints, 200 searches {pbw.Elapsed.TotalMilliseconds / 200:0.00} ms each (worst {worst:0.0}), {ok} routed, {none} no route");
            var hub = _graph.All.Find(w => !w.Annex && w.Door == null && w.Room?.Template.Name == "start") ?? _graph.All.Find(w => !w.Annex)!;
            var adj = new Dictionary<Waypoint, List<Waypoint>>();
            foreach (var w0 in _graph.All) for (int k = 0; k < Waypoint.MaxLinks; k++) if (w0.Connected[k] is { } c0)
            { (adj.TryGetValue(w0, out var l0) ? l0 : adj[w0] = new()).Add(c0); (adj.TryGetValue(c0, out var l1) ? l1 : adj[c0] = new()).Add(w0); }
            var seen = new HashSet<Waypoint> { hub }; var qq = new Queue<Waypoint>(); qq.Enqueue(hub);
            while (qq.Count > 0) { var w0 = qq.Dequeue(); if (adj.TryGetValue(w0, out var l0)) foreach (var c0 in l0) if (seen.Add(c0)) qq.Enqueue(c0); }
            GD.Print("pathbench cb reach by zone: " + string.Join(", ", _graph.All.Where(w => !w.Annex && w.Room != null && w.Door == null).GroupBy(w => w.Room!.Zone).OrderBy(g0 => g0.Key).Select(g0 => $"zone{g0.Key} {g0.Count(seen.Contains)}/{g0.Count()}")));
            GD.Print("pathbench annex reach: " + string.Join(", ", _graph.All.Where(w => w.Annex).GroupBy(w => w.Room!.Template.Name).OrderBy(g0 => g0.Key).Select(g0 => $"{g0.Key} {g0.Count(seen.Contains)}/{g0.Count()}")));
        }
        int links = 0; foreach (var w in _graph.All) foreach (var c in w.Connected) if (c != null) links++;
        GD.Print($"Waypoints: {_graph.All.Count} points, {links / 2} links, {sw.ElapsedMilliseconds} ms");
        return _graph;
    }

    /// <summary>The pocket dimension's extra meshes (FillRoom "pocketdimension"): pillars 9/10 move.</summary>
    public AnimatableBody3D? PdPillar9, PdPillar10;
    /// <summary>Turns room lights on near the camera only.</summary>
    public LightStreamer? Lights;
    /// <summary>Shows rooms and doors only near the camera (load time, 2026-12-19).</summary>
    public readonly VisualStreamer Streamer = new() { Name = "VisualStreamer" };

    static readonly Dictionary<string, Vector3[]> PdFaces = new();

    void BuildPocketDimension()
    {
        var pd = FindRoom("pocketdimension");
        if (pd == null) return;
        const float RS = 8f / 2048f;
        float k = Units.BlitzToMeters;
        var root = new Node3D { Name = "PocketDimension" };
        AddChild(root);
        Node3D? Piece(string file, Vector3 blitzPos, float yawDeg, Vector3 scale, bool moving = false)
        {
            Node3D? m; using (ScpcbD.Core.LoadProf.T("PD.inst")) m = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\" + file));
            if (m == null) return null;
            m.Scale = scale * RS * k;
            Node3D holder = moving ? new AnimatableBody3D { SyncToPhysics = false, CollisionLayer = 1, CollisionMask = 0 } : new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
            holder.Name = file;
            holder.Position = Units.FromBlitz(blitzPos.X, blitzPos.Y, blitzPos.Z);
            holder.Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0);
            // the model's faces in its own space, read once per file (8 identical hallways; SurfaceGetArrays reads the
            // meshes back from the GPU: ~0.5 s a load before, load time 2026-12-15), then placed with this piece's scale
            using var __pf = ScpcbD.Core.LoadProf.T("PD.faces");
            if (!PdFaces.TryGetValue(file, out var local)) { var l = new List<Vector3>(); ModelBuilder.AppendCollisionFaces(m, Transform3D.Identity, l); PdFaces[file] = local = l.ToArray(); }
            var mt = m.Transform;
            var faces = new List<Vector3>(local.Length);
            foreach (var f in local) faces.Add(mt * f);
            if (file == "pocketdimension3.b3d") faces = OpenThroneDoorway(faces);
            if (faces.Count > 0)
            {
                var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
                using (ScpcbD.Core.LoadProf.T("PD.shape")) shape.SetFaces(faces.ToArray());
                holder.AddChild(new CollisionShape3D { Shape = shape });
            }
            holder.AddChild(m);
            root.AddChild(holder);
            return holder;
        }
        // 8 hallways around the hub: RotateEntity angle-90, at 512 units out.
        for (int i = 1; i <= 8; i++)
        {
            float angle = (i - 1) * (360f / 8f);
            float a = Mathf.DegToRad(angle);
            Piece("pocketdimension2.b3d", new Vector3(pd.X + Mathf.Cos(a) * 512 * RS, 0, pd.Z + Mathf.Sin(a) * 512 * RS), angle - 90, Vector3.One);
        }
        var o8 = pd.Objects[8]; var o11 = pd.Objects[11];
        Piece("pocketdimension3.b3d", new Vector3(o8.X, o8.Y, o8.Z), 0, Vector3.One);
        PdPillar9 = Piece("pocketdimension4.b3d", new Vector3(o8.X, o8.Y, o8.Z), 0, Vector3.One, true) as AnimatableBody3D;
        PdPillar10 = Piece("pocketdimension4.b3d", new Vector3(o8.X, o8.Y, o8.Z), 0, new Vector3(1.5f, 2.0f, 1.5f), true) as AnimatableBody3D;
        Piece("pocketdimension5.b3d", new Vector3(o11.X, o11.Y, o11.Z), 0, Vector3.One);
        Piece("pocketdimensionterrain.b3d", new Vector3(pd.X, pd.Y + 2944 * RS, pd.Z + 32), 0, Vector3.One);
    }

    /// <summary>
    /// The throne room's doorway off the 4-way hallway is a one-sided wall: its back faces the hallway,
    /// so it isn't drawn from there and Blitz's one-sided collision lets you walk through into the
    /// throne room. Godot collides with it from both sides, so the faces in that plane (3.5 units in
    /// front of the room's centre, across the hallway's width) are left out of the collision.
    /// </summary>
    static List<Vector3> OpenThroneDoorway(List<Vector3> faces)
    {
        float k = Units.BlitzToMeters, plane = 3.5f * k, half = 1.6f * k, tol = 0.05f * k;
        var kept = new List<Vector3>(faces.Count);
        for (int i = 0; i + 2 < faces.Count; i += 3)
        {
            Vector3 a = faces[i], b = faces[i + 1], c = faces[i + 2];
            bool inPlane = Mathf.Abs(a.Z - plane) < tol && Mathf.Abs(b.Z - plane) < tol && Mathf.Abs(c.Z - plane) < tol;
            bool inDoor = Mathf.Abs(a.X) < half && Mathf.Abs(b.X) < half && Mathf.Abs(c.X) < half;
            if (inPlane && inDoor) continue;
            kept.Add(a); kept.Add(b); kept.Add(c);
        }
        return kept;
    }

    /// <summary>CheckTriggers: the name of the room's first trigger box the body is inside, or "".</summary>
    public string CheckTriggers(RoomInstance room, PhysicsBody3D body)
    {
        if (!_triggers.TryGetValue(room, out var list))
        {
            list = new();
            if (RoomNodes.TryGetValue(room, out var node) && node.GetNodeOrNull<Node3D>("Triggers") is { } tr)
                foreach (var c in tr.GetChildren())
                    if (c is Area3D a) list.Add((a, (string)a.GetMeta(Sn.Of("trigger_name"))));
            _triggers[room] = list;
        }
        foreach (var (a, name) in list)
            if (IsInstanceValid(a) && a.OverlapsBody(body)) return name;
        return "";
    }
    readonly Dictionary<RoomInstance, List<(Area3D, string)>> _triggers = new();

    /// <summary>A room entity marker (rmesh "Entities" child) with the metadata per-frame code reads.</summary>
    public sealed record RoomEntity(Node3D Node, string Kind, string Path, int SoundId, float Range);
    static readonly StringName MKind = "kind", MPath = "path", MSoundId = "sound_id", MRange = "range";
    readonly Dictionary<RoomInstance, List<RoomEntity>> _entities = new();
    static readonly List<RoomEntity> NoEntities = new();

    /// <summary>The room's entity markers, read once (walking children and GetMeta by string every frame allocated MBs a second).</summary>
    public List<RoomEntity> Entities(RoomInstance room)
    {
        if (_entities.TryGetValue(room, out var list)) return list;
        if (!RoomNodes.TryGetValue(room, out var node) || node.GetNodeOrNull<Node3D>("Entities") is not { } ents) return NoEntities;
        list = new();
        foreach (var c in ents.GetChildren())
            if (c is Node3D m && m.HasMeta(MKind))
                list.Add(new RoomEntity(m, (string)m.GetMeta(MKind), (string)m.GetMeta(MPath, ""),
                    (int)m.GetMeta(MSoundId, 0), m.HasMeta(MRange) ? m.GetMeta(MRange).AsSingle() : 0f));
        return _entities[room] = list;
    }

    // by name, the first of each (perf 2026-12-24: asked every tick by everyone in the pocket dimension, over 500 rooms)
    readonly Dictionary<string, RoomInstance?> _byName = new(); FacilityLayout? _byNameOf; int _byNameN;
    public RoomInstance? FindRoom(string name)
    {
        if (_byNameOf != Layout || _byNameN != Layout.Rooms.Count) { _byName.Clear(); _byNameOf = Layout; _byNameN = Layout.Rooms.Count; }
        if (!_byName.TryGetValue(name, out var r)) _byName[name] = r = Layout.Rooms.Find(x => x.Template.Name == name);
        return r;
    }
}
