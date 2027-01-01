using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

using ScpcbD.Sim.Map;

namespace ScpcbD.Annex;

/// <summary>
/// The SCP annex: a test wing built away from the CB map (started with --annex) holding one
/// code-built containment module per approved SCP. A corridor runs along +x; modules open off
/// both sides, numbered in registry order. Map integration comes later (user, 2026-11-28).
/// </summary>
public partial class Annex : Node3D
{
    public static Annex? Current { get; private set; }
    /// <summary>Godot-space origin of the annex, far from the 18x18 map and the other dimensions.</summary>
    public static readonly Vector3 Origin = new(-1200, 0, 400);

    public Facility Facility = null!;
    /// <summary>The player the running code is about: co-op ticks each module focused on the player nearest it.</summary>
    public PlayerController Player { get => ScpcbD.Player.Players.Focus ?? _player; set => _player = value; }
    PlayerController _player = null!;
    /// <summary>The inventory of the player the running code is about (co-op: Players.Focus's; alone, the local one).</summary>
    public Inventory Inventory { get => ScpcbD.Player.Players.Focus?.Inv ?? _inv; set => _inv = value; }
    Inventory _inv = null!;
    public Interaction Interaction { get => ScpcbD.Player.Players.Focus?.Act ?? _act; set => _act = value; }
    Interaction _act = null!;
    public AnnexUi Ui = null!;
    public readonly List<AnnexModule> Modules = new();
    /// <summary>Human NPCs the annex spawned (for "is anyone else here" checks).</summary>
    public readonly List<ScpcbD.World.Npcs.NpcHuman> Humans = new();
    AnnexKit _kit = null!;

    public const float CorrW = 6f, CorrH = 3.6f;
    float _corrLen;
    public float CorridorLength => _corrLen;
    Aabb _bounds;

    public static List<AnnexModule> CreateAll() => new()
    {
        new Scp002(), new Scp003(), new Scp004(), new Scp005(), new Scp006(),
        new Scp007(), new Scp009(), new Scp010(), new Scp011(), new Scp013(), new Scp014(), new Scp015(), new Scp016(), new Scp017(), new Scp018(), new Scp019(), new Scp020(), new Scp021(), new Scp022(), new Scp023(), new Scp024(), new Scp025(), new Scp026(), new Scp027(), new Scp028(), new Scp030(), new Scp031(), new Scp032(), new Scp033(), new Scp034(), new Scp037(), new Scp038(), new Scp039(), new Scp040(),
        new Scp041(), new Scp042(), new Scp043(), new Scp044(), new Scp046(), new Scp047(), new Scp048(),
        new Scp051(), new Scp052(), new Scp053(), new Scp054(), new Scp055(), new Scp056(), new Scp057(), new Scp058(), new Scp059(), new Scp060(),
        new Scp061(), new Scp062(), new Scp063(), new Scp064(), new Scp065(), new Scp067(), new Scp068(), new Scp069(), new Scp070(),
        new Scp072(), new Scp073(), new Scp074(), new Scp075(), new Scp076Test(), new Scp077(), new Scp078(), new Scp079Test(), new Scp080(), new Scp105Test(),
        new Scp081(),
        new Scp082(),
        new Scp084(),
        new Scp085(),
        new Scp086(),
        new Scp087(), new Scp088(), new Scp090(),
        new Scp091(), new Scp092(), new Scp093(), new Scp094(), new Scp095(), new Scp096(), new Scp097(), new Scp098(), new Scp099(),
        new Scp101(), new Scp103(), new Scp104(), new Scp107(), new Scp109(), new Scp111(), new Scp113(), new Scp123(),
        new Scp114(), new Scp115(), new Scp116(), new Scp117(), new Scp118(), new Scp119(), new Scp120(), new Scp121(), new Scp122(), new Scp124(), new Scp125(), new Scp126(), new Scp127(), new Scp128(), new Scp129(), new Scp131(), new Scp132(), new Scp133(), new Scp134(), new Scp135(),
        new Scp136(), new Scp137(), new Scp138(), new Scp139(), new Scp140(), new Scp141(), new Scp142(), new Scp143(), new Scp144(), new Scp145(),
        new Scp146(), new Scp147(), new Scp149(), new Scp150(), new Scp151(), new Scp152(), new Scp153(), new Scp154(), new Scp155(),
        new Scp156(), new Scp157(), new Scp158(), new Scp159(), new Scp160(), new Scp162(), new Scp163(), new Scp164(), new Scp165(),
        new Scp167(), new Scp168(), new Scp169(), new Scp170(), new Scp171(), new Scp172(), new Scp174(), new Scp175(), new Scp176(), new Scp177(),
        new Scp178(), new Scp179(), new Scp180(), new Scp181(), new Scp182(), new Scp183(), new Scp184(), new Scp185(), new Scp186(), new Scp187(),
        new Scp188(), new Scp189(), new Scp190(), new Scp191(), new Scp192(), new Scp193(), new Scp194(), new Scp195(), new Scp196(), new Scp197(),
        new Scp198(), new Scp199(), new Scp200(),
    };

    /// <summary>The batch under test: the --annex wing holds these (user 2026-12-09: the same test
    /// corridor as before, its rooms swapped for the SCPs being tested). --annex-set=all, or a list
    /// (002,005,...), picks others; a module named by --annex=NNN, --annex-photo, --annex-test or
    /// --annex-shots is always added.</summary>
    public static readonly string[] TestBatch = { "198", "199", "200" };   // 2026-12-31: 198-200;   // was: { "188", ..., "197" };   // 2026-12-30: 188-197;   // was: { "140", "149", "150", "153", "160", "165", "966" };   // 2026-12-30: the event rooms of these;   // was: { "178", "179", "180", "181", "182", "183", "184", "185", "186", "187" };   // 2026-12-29: 178-187;   // was: { "167", "168", "169", "170", "171", "172", "174", "175", "176", "177" };   // 2026-12-28: 167-177 (173 is a CB change);   // was: { "156", "157", "158", "159", "160", "162", "163", "164", "165" };   // 2026-12-27: 156-165 (161 and 166 are skipped);   // was: { "146", "147", "149", "150", "151", "152", "153", "154", "155" };   // 2026-12-26: 146-155 (148 has no room);   // was: { "136", "137", "138", "139", "140", "141", "142", "143", "144", "145" };   // 2026-12-25: 136-145;    // 2026-12-23: 125-135 (130 skipped); // 2026-12-23: the second round of the 101-200 batch (the first, 101-123, signed off 2026-12-22)   // 2026-12-22: the first round of the 101-200 batch (106 and 173 are CB changes)

    /// <summary>Modules kept out of the generated map until the user has fully tested them in the annex test wing
    /// (user 2026-12-14: "until ive tested them fully in the annex do not add them to the map generator"). They are
    /// still built in --annex runs; remove a number here once the user has signed it off.</summary>
    public static readonly HashSet<string> NotInMap = ScpcbD.Core.CmdArgs.All.Contains("--allannex") ? new() : new() { };   // 198-200 signed off 2026-12-31 ("these scps are approved for the map gen")   // 188-197 signed off 2026-12-30 ("these scps are good for approval and must be added to the map generator")   // 178-187 signed off 2026-12-29 ("i would add these scps to the map gen as approved")   // 167-172 and 174-177 signed off 2026-12-28 ("these scps are approved for the map generator")   // 156-160 and 162-165 signed off 2026-12-27 ("add these scps to the map generator")   // 146-155 signed off 2026-12-27 ("these scps are ready to be added to the map generator")   // (--allannex: a test map with those waiting in it)   // 136-145 signed off 2026-12-26 ("add the latest annex scps to the map generator")   // 125-129 and 131-135 signed off 2026-12-25 ("publish this version with these annex scps")   // 114-122 and 124 signed off 2026-12-23 ("go thru adding these scps into the map generator")   // 101, 103, 104, 107, 109, 111, 113, 123 signed off 2026-12-22 ("add these scps to the map generator")   // 091-099 signed off 2026-12-18 ("load these scps in to the map generator")   // 081-090 batch signed off 2026-12-17 ("load them into the map generator")   // 061-070 signed off 2026-12-15; 072-080 signed off 2026-12-16 ("add all scps to the map generator")

    /// <summary>The SCPs a layout version brought into the map: a save made on an older layout is rebuilt from its seed without
    /// them, or its whole facility would come out differently. Every sign-off from here on needs a new
    /// MapGenerator.CurrentLayout and its numbers here (up to layout 7: 002-099, always in).</summary>
    static readonly Dictionary<string, int> SinceLayout = new()
    {
        ["101"] = 8, ["103"] = 8, ["104"] = 8, ["107"] = 8, ["109"] = 8, ["111"] = 8, ["113"] = 8, ["123"] = 8,
        ["114"] = 9, ["115"] = 9, ["116"] = 9, ["117"] = 9, ["118"] = 9, ["119"] = 9, ["120"] = 9, ["121"] = 9, ["122"] = 9, ["124"] = 9,
        ["125"] = 11, ["126"] = 11, ["127"] = 11, ["128"] = 11, ["129"] = 11, ["131"] = 11, ["132"] = 11, ["133"] = 11, ["134"] = 11, ["135"] = 11,
        ["136"] = 12, ["137"] = 12, ["138"] = 12, ["139"] = 12, ["140"] = 12, ["141"] = 12, ["142"] = 12, ["143"] = 12, ["144"] = 12, ["145"] = 12,
        ["146"] = 13, ["147"] = 13, ["149"] = 13, ["150"] = 13, ["151"] = 13, ["152"] = 13, ["153"] = 13, ["154"] = 13, ["155"] = 13,
        ["156"] = 14, ["157"] = 14, ["158"] = 14, ["159"] = 14, ["160"] = 14, ["162"] = 14, ["163"] = 14, ["164"] = 14, ["165"] = 14,
        ["167"] = 17, ["168"] = 17, ["169"] = 17, ["170"] = 17, ["171"] = 17, ["172"] = 17, ["174"] = 17, ["175"] = 17, ["176"] = 17, ["177"] = 17,
        ["178"] = 20, ["179"] = 20, ["180"] = 20, ["181"] = 20, ["182"] = 20, ["183"] = 20, ["184"] = 20, ["185"] = 20, ["186"] = 20, ["187"] = 20,
        ["188"] = 22, ["189"] = 22, ["190"] = 22, ["191"] = 22, ["192"] = 22, ["193"] = 22, ["194"] = 22, ["195"] = 22, ["196"] = 22, ["197"] = 22,
        ["198"] = 23, ["199"] = 23, ["200"] = 23,
    };

    /// <summary>Temporary test-wing rooms for SCPs that have no annex room in play (user 2026-12-16): SCP-076 (Able
    /// arrives with Omega-7, AnnexAble) and SCP-079 (CB's room079, AnnexScp079). Never placed in the generated map.</summary>
    public static readonly HashSet<string> WingOnly = new() { "076", "079", "105" };   // 105: temporary chamber (user 2026-12-16), she arrives with Omega-7

    static List<AnnexModule> WingModules()
    {
        var all = CreateAll();
        var want = new HashSet<string>(TestBatch);
        if (Args.Contains("--annex-lineup")) { all.Add(new PropLineup()); want = new HashSet<string> { "999" }; }
        if (Args.FirstOrDefault(a => a.StartsWith("--annex-set=")) is { } set)
            want = set[12..] == "all" ? all.Select(m => m.Number).ToHashSet() : set[12..].Split(',').ToHashSet();
        foreach (var a in Args)
        {
            foreach (var pre in new[] { "--annex=", "--annex-photo=", "--annex-test=" })
                if (a.StartsWith(pre)) want.Add(a[pre.Length..].Split('@', ':')[0]);
            if (a.StartsWith("--annex-shots=") && System.IO.File.Exists(a[14..]))
                foreach (var line in System.IO.File.ReadAllLines(a[14..]))
                    if (line.Split(' ', System.StringSplitOptions.RemoveEmptyEntries) is { Length: > 1 } f) want.Add(f[1]);
        }
        foreach (var w in want.Where(w => w.StartsWith("ev")).ToList()) want.Add(w[2..]);   // (an event room comes with its SCP)
        return all.Where(m => want.Contains(m.Number)).ToList();
    }

    /// <summary>What the map generator needs to carve a room for each module.</summary>
    /// <summary>Static hooks modules register in Build (door jams, SCP-043's turntables, SCP-041's thought broadcast):
    /// cleared before a new annex is built, so a second game doesn't keep the last one's.</summary>
    const System.Reflection.BindingFlags AnyField = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
        | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy;

    /// <summary>The player's afflictions from the annex, into a save's statics: the global ones, then each module's
    /// (keyed by its place in the list and its number: the save's seed rebuilds the same modules in the same order).</summary>
    public void SaveAfflictions(Dictionary<string, string> into)
    {
        using var __mine = AnnexAfflictions.AsLocal();   // co-op: the host's own
        var c = System.Globalization.CultureInfo.InvariantCulture;
        AnnexEffects.Save(into);
        for (int i = 0; i < Modules.Count; i++)
            foreach (var name in Modules[i].Afflictions)
                if (Modules[i].GetType().GetField(name, AnyField) is { } f && f.GetValue(f.IsStatic ? null : Modules[i]) is { } v)
                    into[$"Annex.{i}.{Modules[i].Number}.{name}"] = System.Convert.ToString(v, c) ?? "";
    }

    /// <summary>A load: the annex afflictions the save had (none it didn't: the game started them clean).</summary>
    public void LoadAfflictions(Dictionary<string, string> from)
    {
        using var __mine = AnnexAfflictions.AsLocal();   // co-op: the host's own
        var c = System.Globalization.CultureInfo.InvariantCulture;
        AnnexEffects.Load(from);
        for (int i = 0; i < Modules.Count; i++)
        {
            var m = Modules[i];
            bool any = false;
            foreach (var name in m.Afflictions)
            {
                if (!from.TryGetValue($"Annex.{i}.{m.Number}.{name}", out var v) || m.GetType().GetField(name, AnyField) is not { } f) continue;
                try
                {
                    object val = f.FieldType.IsEnum ? System.Enum.Parse(f.FieldType, v) : System.Convert.ChangeType(v, f.FieldType, c);
                    f.SetValue(f.IsStatic ? null : m, val);
                    any = true;
                }
                catch (System.Exception e) { GD.PushWarning($"[annex] couldn't restore {m.Number}.{name}: {e.Message}"); }
            }
            if (any) m.AfflictionsRestored();
        }
    }

    static void ResetHooks()
    {
        ScpcbD.World.Npcs.Population.AnnexAt = (p, q) => { if (Current is { } a) foreach (var m in a.Modules) if (m.InsideLocal(m.L(p)) || m.InsideLocal(m.L(q))) return true; return false; }; ScpcbD.World.Npcs.Population.AnnexRoute = AnnexRoute; ScpcbD.World.Npcs.Population.AnnexGridRoute = (p, q) => AnnexWay(p, q, true);   // NPCs route through annex modules' doors
        ScpcbD.Player.Electronics.Jams.Clear();
        AnnexExtinguisher.Sprayed = null;
        ScpcbD.Player.Inventory.ExtraCombine = null;   // SCP-010's battery swap, SCP-067's pen-on-pad (chained)
        Scp059.Radiation = null;
        ScpcbD.Game.InventoryUi.PaperOverlay = null; ScpcbD.Game.Events.EventSystem.Annex914 = null;   // SCP-085
        ScpcbD.Player.Radio.TowerClip = null; ScpcbD.Player.Radio.TowerText = "";   // SCP-084's radio channel
        Scp043.Turntables.Clear();
        ScpcbD.World.Npcs.NpcHuman.StationPlanners.Remove("030");   // SCP-030's NPC clients (set again by its Build)
        ScpcbD.World.Npcs.NpcHuman.HearsPlayerThoughts = null;
        ScpcbD.World.Npcs.NpcHuman.HeadWatch = null;   // SCP-099's paranoia
        ScpcbD.Player.PlayerController.SprintBlocks.Clear();   // SCP-098's cut tendon
        Scp094.Undull();                                      // SCP-094's muffled hearing
        ScpcbD.World.Npcs.NpcHuman.OnEscaped = null;         // SCP-092's carried infant
        ScpcbD.World.Npcs.Npc096.Celled = false;            // SCP-096 starts in its cell only when the cell is in this map
        AnnexIris105.Pics096.Clear();
        ScpcbD.World.Npcs.NpcHuman.OnDied = null;      // SCP-069's death tracking
        ScpcbD.Player.Inventory.ClearDropped(); ScpcbD.Player.Inventory.Stored = null; ScpcbD.Player.Inventory.On500 = null;   // SCP-009's SCP-500 hook kept every old annex alive   // SCP-038's and SCP-048's drop listeners from the last game
        AnnexEffects.ClearCuredAll(); AnnexEffects.Contagions.Clear();             // and the afflictions SCP-500 cures (002, 009, 016, 020, 021)
        ScpcbD.Game.InventoryUi.Overlay = null;   // SCP-021's dragon on the inventory screen
        ScpcbD.World.ScpAttack.ClearAttempted();   // SCP-053's and SCP-056's "attacked" listeners
        ScpcbD.Game.InventoryUi.NavHidden.Clear(); // SCP-055's cells
        AnnexFires.Clear(); AnnexWater.Clear(); AnnexVoid.Clear(); AnnexPour.Clear(); AnnexWorld.SafePlaces.Clear(); ScpcbD.World.Npcs.NavMarks.Clear(); AnnexKit.Shiny.Clear(); ScpcbD.World.Npcs.Npc173.WatchedByOthers = null; ScpcbD.World.Npcs.Npc106.ClearStains(); Scp053.Level = 0;
        AnnexEffects.Debuffs.Clear(); ScpcbD.Player.PlayerController.StaminaCaps.Clear();
        AnnexAble.Reset();                         // SCP-076-2
        ModelStore.Preload(); AnnexModels10.Preload077();                  // SCP-077's sculpted skull, meshed on a worker thread
        AnnexScp079.Reset();                       // SCP-079's terminal, its copy, its plug
        ScpcbD.Game.Scp294Ui.Special = null;       // SCP-075's secretion, SCP-077's potato ban
        ScpcbD.Player.PlayerGate.Gate = null;      // SCP-078's slowed hands
        AnnexUi.DocFilter = null;                  // SCP-078's extra lines
        AnnexRest.Reset();                         // the beds (SCP-072's, SCP-080's nightmares)
    }

    /// <summary>The legs out of and into annex modules for an NPC route (Population.AnnexRoute). Within one module
    /// the two exit paths share their tail (the doors nearer the entrance): that part is dropped.</summary>
    /// <summary>--annex-exitcheck: every module's way out for NPCs (ExitPath) from floor points on a 0.8 m grid, each leg
    /// tested with rays at knee and chest height against the map (doors left out: they open). Lists the modules where
    /// legs are blocked, with the worst start point and the blocked leg.</summary>
    void ExitCheck()
    {
        var space = GetWorld3D().DirectSpaceState;
        int badMods = 0;
        foreach (var m in Modules)
        {
            int pts = 0, bad = 0; string first = "";
            for (float x = -m.Width / 2 + 0.5f; x <= m.Width / 2 - 0.5f; x += 0.8f)
                for (float z = 0.9f; z <= m.Depth - 0.5f; z += 0.8f)
                {
                    var top = m.W(new Vector3(x, 1.6f, z));
                    var fl = space.Cast(ScpcbD.Core.Ray.Q(top, top + Vector3.Down * 1.9f, 1));
                    if (fl.Count == 0) continue;
                    var floor = (Vector3)fl["position"];
                    if (m.L(floor).Y > 0.35f) continue;   // on a prop, not the floor
                    // standing room: nothing within 0.25 m at knee height
                    bool cramped = false;
                    foreach (var d in new[] { Vector3.Right, Vector3.Left, Vector3.Forward, Vector3.Back })
                        if (space.CastHits(ScpcbD.Core.Ray.Q(floor + Vector3.Up * 0.4f, floor + Vector3.Up * 0.4f + d * 0.25f, 1))) cramped = true;
                    if (cramped) continue;
                    pts++;
                    var path = m.ExitPath(m.L(floor));
                    var cur = floor;
                    foreach (var wp in path)
                    {
                        var nxt = wp with { Y = floor.Y };
                        bool hit = false;
                        foreach (float h in new[] { 0.4f, 1.2f })
                            if (space.CastHits(ScpcbD.Core.Ray.Q(cur + Vector3.Up * h, nxt + Vector3.Up * h, 1))) hit = true;
                        if (hit)
                        {
                            bad++;
                            if (first == "") first = $"from {m.L(floor).ToString("0.0")}: leg {m.L(cur).ToString("0.0")} -> {m.L(nxt).ToString("0.0")}";
                            break;
                        }
                        cur = nxt;
                    }
                }
            if (bad > 0) { badMods++; GD.Print($"exitcheck SCP-{m.Number}: {bad}/{pts} points blocked; e.g. {first}"); }
        }
        GD.Print($"exitcheck: {Modules.Count} modules, {badMods} with blocked exits");
    }

    static (List<Vector3> head, List<Vector3> tail)? AnnexRoute(Vector3 from, Vector3 to) => AnnexWay(from, to, false);
    /// <summary><paramref name="grid"/>: only by the rooms' own floor grids (nothing when one of them doesn't get there), not the straight legs door to door.</summary>
    static (List<Vector3> head, List<Vector3> tail)? AnnexWay(Vector3 from, Vector3 to, bool grid)
    {
        var a = Current; if (a == null) return null;
        AnnexModule? mf = null, mt = null;
        foreach (var m in a.Modules)
        {
            if (mf == null && m.InsideLocal(m.L(from))) mf = m;
            if (mt == null && m.InsideLocal(m.L(to))) mt = m;
        }
        if (mf == null && mt == null) return null;
        var head = (grid ? mf?.GridExitPath(mf.L(from)) : mf?.ExitPath(mf.L(from))) ?? new List<Vector3>();
        var tail = (grid ? mt?.GridExitPath(mt.L(to)) : mt?.ExitPath(mt.L(to))) ?? new List<Vector3>();
        if (grid && (mf != null && head.Count == 0 || mt != null && tail.Count == 0)) return null;
        tail.Reverse();
        if (mf != null && mf == mt)
        {
            // same module: cut the shared doors (head runs inner->entrance, tail entrance->inner)
            int k = 0;
            while (k < head.Count && k < tail.Count && head[head.Count - 1 - k].DistanceTo(tail[k]) < 0.05f) k++;
            head.RemoveRange(head.Count - k, k); tail.RemoveRange(0, k);
            if (head.Count == 0 && tail.Count == 0) return null;   // same room: straight there
            var all = new List<Vector3>(head); all.AddRange(tail);
            return (all, new List<Vector3>());
        }
        return (head, tail);
    }

    /// <summary>SCP-049's lavender (user 2026-12-12): a sprig by its containment chamber's desk and one in an office.
    /// Held out at it, it makes 049 hesitate (Npc049.Lavender).</summary>
    static void PlaceLavender(Facility f)
    {
        const float RS = 8f / 2048f, K = Units.BlitzToMeters;
        void At(string room, float dx, float dy, float dz)
        {
            if (f.FindRoom(room) is not { } r || !f.RoomNodes.TryGetValue(r, out var n)) return;
            var b = n.GlobalPosition / K;
            f.SpawnItem("Lavender Sprig", "lavender049", b.X + dx * RS, b.Y + dy * RS, -b.Z + dz * RS);
        }
        At("room049", -560, -3332, 820);
        At("room2offices", -100, 151, 120);
    }

    /// <summary>The rooms to carve into the map, for the layout being built (MapGenerator.LayoutVersion: set it first).</summary>
    public static List<ScpcbD.Sim.Map.AnnexSpec> Specs()
    {
        var specs = CreateAll().Where(m => !NotInMap.Contains(m.Number) && SinceLayout.GetValueOrDefault(m.Number) <= ScpcbD.Sim.Map.MapGenerator.LayoutVersion && !WingOnly.Contains(m.Number)).Select(m => new ScpcbD.Sim.Map.AnnexSpec(m.Number, m.Zone switch { "HCZ" => 1, "EZ" => 2, _ => 0 }, m.Width, m.Depth, m.ObjectClass)
        {
            RealmMin = m.Realm is { } r ? new System.Numerics.Vector3(r.Position.X, r.Position.Y, r.Position.Z) : null,
            RealmMax = m.Realm is { } r2 ? new System.Numerics.Vector3(r2.End.X, r2.End.Y, r2.End.Z) : null,
        }).ToList();
        if (specs.Exists(x => x.Number == "031")) Sculpt031.Preload(); if (specs.Exists(x => x.Number == "198")) Hand198.Preload(); if (specs.Exists(x => x.Number == "200")) Sculpt200.Preload();
        if (specs.Exists(x => x.Number == "146")) AnnexModels18.PreloadHead();   // sculpted while the map is generated: the load used to wait 0.8 s for it
        if (specs.Exists(x => x.Number == "135")) AnnexModels15.PreloadGrowth(); if (specs.Exists(x => x.Number == "129")) AnnexModels15b.PreloadMound();   // likewise
        return specs;
    }

    /// <summary>True when the modules stand in the generated facility (not the --annex test wing).</summary>
    public bool InGrid { get; private set; }
    /// <summary>The annex hallway and hub cells in the map.</summary>
    public readonly List<AnnexHall> Halls = new();

    /// <summary>The modules in the generated map, each in the cell the generator carved for it: the
    /// front wall straddles the cell edge (door centred on it, like CB's), the room runs into its cell.</summary>
    public static Annex BuildInGrid(Facility f, PlayerController p, Inventory inv, Interaction inter, Node parent)
    {
        AnnexItems.RegisterAll();
        ResetHooks();
        PlaceLavender(f);
        var a = new Annex { Name = "Annex", Facility = f, Player = p, Inventory = inv, Interaction = inter, Position = Vector3.Zero, ProcessMode = ProcessModeEnum.Pausable, InGrid = true };
        Current = a;
        // built hidden (user 2026-12-12: load times): nodes join the scene far cheaper while not visible, and SCP-026 merges
        // ~29,000 of its meshes on its first tick; shown once that's done (end of the first annex tick)
        a.Visible = false;
        parent.AddChild(a);
        a.Ui = new AnnexUi { Name = "AnnexUi", Player = p, ProcessMode = ProcessModeEnum.Always };
        parent.AddChild(a.Ui);
        a._kit = new AnnexKit(a);
        AnnexModule.Reseed(ModuleSeed(f.Layout.Seed, "create"));   // field initialisers roll too (breach timers)
        var all = CreateAll();
        foreach (var pl in f.Layout.Annex)
        {
            var m = all.Find(x => x.Number == pl.Number);
            if (m == null) continue;
            a.Modules.Add(m);
            m.A = a;
            // grid (x, y) is Blitz (x, z); Godot z = -Blitz z
            var cell = Units.FromBlitz(pl.Gx * 8, 0, pl.Gy * 8);
            var dir = new Vector3(pl.Dx, 0, -pl.Dy);
            var edge = cell - dir * 8f;
            m.Root = new Node3D { Name = $"SCP-{m.Number}", Position = edge - dir * (AnnexModule.WallT / 2), Rotation = new Vector3(0, Mathf.Atan2(dir.X, dir.Z), 0) };
            a.AddChild(m.Root);
        }
        foreach (var m in a.Modules)
        {
            // the zone of the cell outside its door (CB rooms: 1 LCZ, 2 HCZ, 3 EZ), for its outside face
            var pl = f.Layout.Annex.Find(x => x.Number == m.Number);
            var outside = pl == null ? null : f.Layout.Rooms.Find(r => r.GridX == pl.Gx - pl.Dx && r.GridY == pl.Gy - pl.Dy);
            m.OutsideMat = ZoneWall(outside?.Zone switch { 2 => "HCZ", 3 => "EZ", 1 => "LCZ", _ => m.Zone });
            m.Kit = new AnnexKit(m.Root) { Cage = m.Zone == "HCZ" };
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            m.Building = true; AnnexDetail.Defer = true;
            AnnexModule.Reseed(ModuleSeed(f.Layout.Seed, m.Number));
            try
            {
                using var __lp = ScpcbD.Core.LoadProf.T("Mod.Build(own code)"); m.Build(); m.MaybeBioPill();
                if (outside != null && outside.Region >= 0 && outside.Region < f.Layout.Regions.Count && f.Layout.Regions[outside.Region].Kind == ScpcbD.Sim.Map.MapGenerator.KindShz)
                    m.MaybeShzCard(ModuleSeed(f.Layout.Seed, m.Number + "/shzcard"));
            }
            catch (Exception ex) { GD.PushError($"Annex SCP-{m.Number} build failed: {ex}"); }
            finally { m.Building = false; AnnexDetail.Defer = false; a.Staffed(m); }
            using (ScpcbD.Core.LoadProf.T("BuildFront")) a.BuildFront(m);
            ScpcbD.Core.LoadTimer.Mark("~" + m.Number);
        }
        // SCP-079's room under CB's room079 (Room079Annex: user 2026-12-16, "use this room instead of the scbcb 079 room
        // at the bottom of the stairs")
        if (ScpcbD.World.Room079Annex.Replaced is { } r79 && all.Find(x => x.Number == "079") is { } m79)
        {
            a.Modules.Add(m79);
            m79.A = a;
            m79.Root = new Node3D { Name = "SCP-079", Transform = ScpcbD.World.Room079Annex.Placement(r79) * new Transform3D(Basis.Identity, ScpcbD.World.Room079Annex.ModuleAt) };
            a.AddChild(m79.Root);
            m79.OutsideMat = ScpcbD.World.Room079Annex.Wall;
            m79.Kit = new AnnexKit(m79.Root) { Cage = true };
            m79.Building = true;
            AnnexModule.Reseed(ModuleSeed(f.Layout.Seed, "079"));
            try { m79.Build(); }
            catch (Exception ex) { GD.PushError($"Annex SCP-079 (room079) build failed: {ex}"); }
            finally { m79.Building = false; a.Staffed(m79); }
            a.BuildFront(m79);
            ScpcbD.World.Room079Annex.BuildFront(m79.Root);
            // CB's event finds SCP-079 by the room's object 0 (its speech when you come close): the annex computer
            if (AnnexScp079.StandIn is { } comp)
            {
                var g = m79.Root.Transform * (comp.Position);
                r79.Objects[0] = new System.Numerics.Vector3(g.X, g.Y, -g.Z) / Units.BlitzToMeters;
            }
            GD.Print($"Annex (map): SCP-079's room under room079 at {m79.Root.Position.ToString("0.0")}, {m79.Root.FindChildren("*", "OmniLight3D", true, false).Count} lights, visible {m79.Root.Visible}");
        }
        // the annex hallways and hub halls the clusters hang off
        foreach (var hp in f.Layout.Halls)
        {
            var h = new AnnexHall(hp) { A = a };
            h.Root = new Node3D { Name = $"{h.Number}_{hp.Gx}_{hp.Gy}", Position = Units.FromBlitz(hp.Gx * 8, 0, hp.Gy * 8) };
            a.AddChild(h.Root);
            h.Kit = new AnnexKit(h.Root) { Cage = h.Zone == "HCZ" };
            try { h.Build(); }
            catch (Exception ex) { GD.PushError($"Annex hall {hp} build failed: {ex}"); }
            a.Halls.Add(h);
        }
        // the hostile SCPs' event rooms, in the hallway cells the generator kept for them (layout 21)
        foreach (var ev in ScpcbD.Annex.EventRoom.All())
            if (f.Layout.Rooms.Find(r => r.Template.Name == ev.RoomName) is { } er && f.RoomNodes.TryGetValue(er, out var en))
            {
                a.AddEventRoom(ev, en.GlobalTransform * new Transform3D(Basis.Identity, new Vector3(0, 0, -ev.Depth / 2)), f.Layout.Seed);
                DoorNode? End(float z) => er.AdjDoor.Select(d => f.DoorFor(d)).Concat(a.Modules.Where(m => m is not ScpcbD.Annex.EventRoom).Select(m => m.Entrance)).Concat(a.Halls.Select(h => h.Entrance)).FirstOrDefault(d => d != null && ev.L(d.GlobalPosition) is var p && Mathf.Abs(p.Z - z) < 1.2f && Mathf.Abs(p.X) < 0.8f);
                ev.SetDoors(End(-0.2f), End(ev.Depth + 0.2f));
            }
        if (a.Halls.Count > 0) GD.Print($"Annex (map): {a.Halls.Count} hall cells: {string.Join(", ", f.Layout.Halls)}");
        a.StreamModules();
        Inventory.ExtraUse = a.UseItem;
        GD.Print($"Annex (map): {a.Modules.Count} modules: {string.Join(", ", a.Modules.Select(m => $"{m.Number} {m.Root.GlobalPosition.ToString("0")}"))}");
        AnnexAfflictions.Register(a); Players.FocusChanged = AnnexAfflictions.SwitchTo; AnnexRoomSync.Capture(a);   // co-op: the rooms' changes, host to joiners   // co-op: each player's own afflictions
        return a;
    }

    public static Annex Build(Facility f, PlayerController p, Inventory inv, Interaction inter, Node parent)
    {
        AnnexItems.RegisterAll();
        ResetHooks();
        var a = new Annex { Name = "Annex", Facility = f, Player = p, Inventory = inv, Interaction = inter, Position = Origin, ProcessMode = ProcessModeEnum.Pausable };
        Current = a;
        parent.AddChild(a);
        a.Ui = new AnnexUi { Name = "AnnexUi", Player = p, ProcessMode = ProcessModeEnum.Always };
        parent.AddChild(a.Ui);
        a.BuildAll();
        a.StreamModules();
        Inventory.ExtraUse = a.UseItem;
        Facility.InAnnex = g => a._bounds.HasPoint(g - Origin);
        AnnexAfflictions.Register(a); Players.FocusChanged = AnnexAfflictions.SwitchTo; AnnexRoomSync.Capture(a);   // co-op: the rooms' changes, host to joiners   // co-op: each player's own afflictions
        return a;
    }

    /// <summary>Load time (user 2026-12-19): each module and hall drawn only while the camera is in reach of it
    /// (VisualStreamer), so the renderer files a module's meshes when you come near it, not all ~14,000 at once.</summary>
    void StreamModules()
    {
        var st = Facility?.Streamer;
        if (st == null || !IsInstanceValid(st)) { st = new ScpcbD.World.VisualStreamer { Name = "VisualStreamer" }; AddChild(st); }
        foreach (var m in Modules) if (m.Root != null && IsInstanceValid(m.Root)) { st.AddBounded(m.Root, m.Realm); _roots.Add(m.Root); m.Root.ChildEnteredTree += c => { if (c is Node3D n) _late.Add(n); }; }
        _streamer = st; AnnexDetail.Take(this, st);
        foreach (var h in Halls) if (h.Root != null && IsInstanceValid(h.Root)) st.AddBounded(h.Root);
        foreach (var m in EventRooms) st.AddBounded(m.Root);
    }

    ScpcbD.World.VisualStreamer? _streamer; readonly HashSet<Node> _roots = new();
    /// <summary>What chambers have made since they were built (on a joiner: what the host's did): SCP-031's pods grow in rooms far
    /// from its own, and went undrawn with it, sac and figure both (user report 2026-12-28).</summary>
    readonly List<Node3D> _late = new();
    static readonly bool AwayLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--awaycheck") >= 0;
    readonly HashSet<string> _awaySaid = new();

    /// <summary>Every few ticks (both machines): the SCPs away from their chamber but still under its node (VisualStreamer.Strays).</summary>
    void Strays()
    {
        if (_streamer == null || !IsInstanceValid(_streamer) || _frame % 10 != 0 || NoStrays) return;
        _streamer.Strays.Clear();
        void See(Node3D n)
        {
            if (!IsInstanceValid(n) || !n.IsInsideTree()) return;
            Node? p = n; while (p != null && p != this && !_roots.Contains(p)) p = p.GetParent();
            if (p is not Node3D root || p == this || root.GlobalPosition.DistanceTo(n.GlobalPosition) < 12) return;
            if (!_streamer.Strays.TryGetValue(root, out var l)) _streamer.Strays[root] = l = new();
            l.Add(n.GlobalPosition);
        }
        foreach (var t in ScpcbD.World.Npcs.NpcHuman.AnnexThreats) See(t.Node);
        foreach (var (n, _) in ScpcbD.World.Npcs.NavMarks.Shown()) See(n);
        _late.RemoveAll(n => !IsInstanceValid(n) || n.IsQueuedForDeletion());
        foreach (var n in _late) See(n);
        if (AwayLog && _frame % 350 == 0) AwayCheck();
    }

    /// <summary>--awaycheck: shown meshes out of their chamber's reach that nothing keeps drawn.</summary>
    void AwayCheck()
    {
        foreach (var m in Modules)
        {
            if (m.Root == null || !IsInstanceValid(m.Root)) continue;
            var seen = _streamer!.Strays.GetValueOrDefault(m.Root); var c = m.W(new Vector3(0, 1, m.Depth / 2)); float reach = new Vector2(m.Width, m.Depth).Length() / 2 + 40;
            foreach (var g in m.Root.FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>())
            {
                if (!ScpcbD.World.VisualStreamer.VisibleInTree(g)) continue;
                var at = g.GlobalTransform * g.GetAabb().GetCenter();
                if (at.DistanceTo(c) < reach || m.Realm is { } rl && rl.Grow(4).HasPoint(m.L(at)) || seen != null && seen.Exists(q => q.DistanceTo(at) < 25)) continue;
                Node top = g; while (top.GetParent() != m.Root) top = top.GetParent();
                if (_awaySaid.Add(m.Number + top.Name)) GD.Print($"[away] SCP-{m.Number} {top.Name} ({g.GetClass()}) {at.DistanceTo(c):0} m off, undrawn there: local {m.L(at):0.0}");
            }
        }
    }

    void BuildAll()
    {
        _kit = new AnnexKit(this);
        string seed = Facility?.Layout?.Seed ?? "";   // the rooms' dice by the map seed, like BuildInGrid: a joiner's wing is the host's
        AnnexModule.Reseed(ModuleSeed(seed, "create"));
        Modules.AddRange(WingModules());
        // Slots: odd modules on the +z side, even ones on the -z side, each slot as wide as its module + 2 m.
        float xPos = 12f, xNeg = 12f;
        for (int i = 0; i < Modules.Count; i++)
        {
            var m = Modules[i];
            bool south = i % 2 == 0;
            float slot = m.Width + 2f;
            float cx = (south ? xPos : xNeg) + slot / 2;
            if (south) xPos += slot; else xNeg += slot;
            m.A = this;
            // local +z points away from the corridor: yaw 0 on the +z side, pi on the -z side
            m.Root = new Node3D { Name = $"SCP-{m.Number}", Position = new Vector3(cx, 0, south ? CorrW / 2 : -CorrW / 2), Rotation = new Vector3(0, south ? 0 : Mathf.Pi, 0) };
            AddChild(m.Root);
        }
        _corrLen = Mathf.Max(xPos, xNeg) + 4f;

        BuildCorridor();
        SpawnSupplies();
        // --annex-show=name[:scale][:y],...: models side by side in front of the corridor start (model check)
        if (Args.FirstOrDefault(a => a.StartsWith("--annex-show=")) is { } show)
        {
            var names = show[13..].Split(',');
            for (int i = 0; i < names.Length; i++)
            {
                var p = names[i].Split(':');
                var mdl = AnnexModels.Make(p[0]);
                if (mdl == null) continue;
                float sc = p.Length > 1 ? float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) : 1f;
                float y = p.Length > 2 ? float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                mdl.Scale = Vector3.One * sc;
                mdl.Position = new Vector3(1.5f, y, (i - (names.Length - 1) / 2f) * (5.4f / Mathf.Max(1, names.Length - 1)));
                mdl.RotationDegrees = new Vector3(0, p.Length > 3 ? float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture) : 90, 0);
                AddChild(mdl);
            }
            _kit.Light(new Vector3(-0.5f, 3.2f, 0), Colors.White, 2.5f, 10);
        }
        foreach (var m in Modules)
        {
            m.Kit = new AnnexKit(m.Root) { Cage = m.Zone == "HCZ" };
            m.Building = true;
            AnnexModule.Reseed(ModuleSeed(seed, m.Number));
            try { using var __lp = ScpcbD.Core.LoadProf.T("Mod.Build(own code)"); m.Build(); m.MaybeBioPill(); }
            catch (Exception ex) { GD.PushError($"Annex SCP-{m.Number} build failed: {ex}"); }
            finally { m.Building = false; Staffed(m); }
            BuildFront(m);
        }
        // the event rooms: one behind the other off the far end of the corridor, those whose SCP is in this wing
        float evAt = _corrLen;
        foreach (var ev in WingEvents())
        {
            if (Args.Contains("--annex-zfight-events")) ScpcbD.World.HallRooms.Merge = false;
            var shell = ScpcbD.World.HallRooms.Build(ev.RoomName); AddChild(shell);
            shell.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(evAt + 0.2f + ev.Depth / 2, 0, 0));
            AddEventRoom(ev, GlobalTransform * new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(evAt + 0.2f, 0, 0)), seed); ev.WingShell = shell; ev.WingPanel(); evAt += 16f;
        }
        // a door between each and the next, and one at the end
        var row = EventRooms.ToList(); var ds = new List<DoorNode>(); for (int i = 0; i <= row.Count && row.Count > 0; i++) ds.Add(i < row.Count ? row[i].Door(new Vector3(0, 0, -0.2f), 0) : row[^1].Door(new Vector3(0, 0, row[^1].Depth + 0.2f), 0));
        for (int i = 0; i < row.Count; i++) row[i].SetDoors(ds[i], ds[i + 1]);
        if (row.Count > 0)
        {
            // a landing past the last door, to come in from the far end by
            var k = row[^1].Kit; float z0 = row[^1].Depth + 0.4f; const float D = 6; var fl = AnnexMesh.Tex("concretefloor.jpg"); var wl = AnnexMesh.Tex("whitewall.jpg");
            k.Box(new Vector3(0, -0.1f, z0 + D / 2), new Vector3(9.4f, 0.2f, D), fl); k.Box(new Vector3(0, 3.9f, z0 + D / 2), new Vector3(9.4f, 0.2f, D), wl);
            k.Box(new Vector3(0, 1.9f, z0 + D + 0.1f), new Vector3(9.4f, 3.8f, 0.2f), wl); foreach (int sx in new[] { -1, 1 }) k.Box(new Vector3(sx * 4.6f, 1.9f, z0 + D / 2), new Vector3(0.2f, 3.8f, D), wl);
            row[^1].Root.AddChild(new OmniLight3D { Position = new Vector3(0, 3.2f, z0 + D / 2), OmniRange = 9, LightEnergy = 1.2f });
        }
        _wingEnd = evAt + 7;
        // Bounds for "the player is in the annex" (local to the annex origin).
        float maxDepth = Modules.Count > 0 ? Modules.Max(m => m.Depth) : 0;
        _bounds = new Aabb(new Vector3(-20, -60, -CorrW / 2 - maxDepth - 40), new Vector3(_wingEnd + 60, 160, CorrW + maxDepth * 2 + 80));
        if (ScpcbD.Core.CmdArgs.All.Contains("--annex-doorsize") && Modules.Count > 0 && Modules[0].Entrance is { } dn)
        {
            var box = new Aabb(); bool first = true;
            foreach (var mi in dn.FindChildren("*", "MeshInstance3D", true, false))
            {
                var m3 = (MeshInstance3D)mi;
                var b = m3.GlobalTransform * m3.GetAabb();
                var lb = new Aabb(Modules[0].Root.ToLocal(b.Position), Vector3.Zero).Expand(Modules[0].Root.ToLocal(b.End));
                GD.Print($"door part {m3.GetParent().Name}/{m3.Name}: {lb}");
                box = first ? lb : box.Merge(lb); first = false;
            }
            GD.Print($"door total: {box}");
        }
        GD.Print($"Annex: {Modules.Count} modules ({string.Join(", ", Modules.Select(m => m.Number))}), corridor {_corrLen:0} m");
    }

    float _wingEnd;
    List<EventRoom> WingEvents() => ScpcbD.Annex.EventRoom.All().Where(e => Modules.Any(m => m.Number == e.Scp) || e.Scp is "008" or "966" && (TestBatch.Contains(e.Scp) && !System.Array.Exists(CmdArgs.All, q => q.StartsWith("--annex-set=")) || System.Array.IndexOf(CmdArgs.All, "--annex-set=" + e.Scp) >= 0)).ToList();
    void BuildCorridor()
    {
        var floor = AnnexKit.Mat("tilefloor.jpg");
        var wall = AnnexKit.Mat("whitewall.jpg");
        var ceil = AnnexKit.Mat("ceiling.jpg");
        var open = new AnnexKit.Openings();
        for (int i = 0; i < Modules.Count; i++)
        {
            var m = Modules[i];
            open.Door(i % 2 == 0 ? 2 : 0, m.Root.Position.X, DoorHoleW, DoorHoleH);
        }
        if (WingEvents().Count > 0) open.Door(1, 0, DoorHoleW, DoorHoleH);
        _kit.Room(-6, -CorrW / 2, _corrLen, CorrW / 2, 0, CorrH, floor, wall, ceil, open, reveals: false); // the modules' front walls line the doorways
        for (float x = -2; x < _corrLen; x += 8) _kit.Light(new Vector3(x, CorrH - 0.15f, 0), new Color(1f, 0.97f, 0.9f), 1.1f, 9f);

        _kit.Plate(string.Join("\n", Modules.Select((m, i) => $"SCP-{m.Number}  {(i % 2 == 0 ? "RIGHT" : "LEFT")}")), new Vector3(-5.98f, 1.35f, 0), 90, 0.9f, AnnexPlates.Style.White);
        // supply shelf at the corridor's start for testing
        _kit.Box(new Vector3(-4.5f, 0.45f, -2.2f), new Vector3(2.5f, 0.9f, 0.9f), AnnexKit.Mat("wood.jpg"));
    }

    /// <summary>Test supplies on the shelf at the corridor's start.</summary>
    void SpawnSupplies()
    {
        (string n, string t)[] kit = { ("Level 3 Key Card", "key3"), ("Level 5 Key Card", "key5"), ("Key Card Omni", "key6"), ("First Aid Kit", "firstaid"), ("Radio Transceiver", "radio"), ("9V Battery", "bat"), ("Hazmat Suit", "hazmatsuit"), ("Vial labelled SCP-006", "scp006") };
        for (int i = 0; i < kit.Length; i++)
        {
            var g = ToGlobal(new Vector3(-5.5f + i * 0.4f, 0.95f, -2.2f));
            Facility.SpawnItem(kit[i].n, kit[i].t, g.X / Units.BlitzToMeters, g.Y / Units.BlitzToMeters, -g.Z / Units.BlitzToMeters);
        }
    }

    /// <summary>CB's normal door frame is 1.5 m wide and 2.5 m tall (measured with --annex-doorsize).</summary>
    public const float DoorHoleW = 1.5f, DoorHoleH = 2.47f;

    /// <summary>A zone's corridor wall (as the annex halls use).</summary>
    public static Material ZoneWall(string zone) => zone switch
    {
        "HCZ" => AnnexKit.Mat("concretewall.jpg"),
        "EZ" => AnnexKit.Mat("officewall.jpg", new Color(0.85f, 0.82f, 0.75f)),
        _ => AnnexKit.Mat("whitewall.jpg"),
    };

    void BuildFront(AnnexModule m)
    {
        // The corridor wall is the module's front wall (z = 0, doorway cut there); this adds the
        // entrance door and its plate. The rest of the module is the module's own Build, which
        // should leave its side walls open at z = 0 (they meet the corridor wall).
        // The door stands in the middle of the WallT-thick front wall (corridor face z = 0, the
        // module's own face z = WallT). Every SCP's classification poster hangs outside its door.
        m.Entrance = m.Door(new Vector3(0, 0, AnnexModule.WallT / 2), 0, m.EntranceKey, m.EntranceCode);
        // in the map there's no annex corridor wall: the front wall gets its own outer face
        if (InGrid)
            m.Kit.Wall(new Vector3(m.Width / 2, 0, 0), new Vector3(-m.Width / 2, 0, 0), 3.0f, m.OutsideMat ?? m.WallMat ?? AnnexKit.Mat("whitewall.jpg"),
                new[] { new AnnexKit.Hole(m.Width / 2 - DoorHoleW / 2, DoorHoleW, 0, DoorHoleH) }, 0.01f, reveals: false);
        // (no number sign over the door: the SCP's plate says it all, user 2026-12-28)
        var poster = m.Kit.LabelPlate(m.Number, new Vector3(1.75f, 1.6f, -0.004f), 180, 0.8f);
        if (InGrid) _outside.Add((m, poster));
    }

    /// <summary>The hostile SCPs' event rooms (EventRooms/EventRoom.cs). Not among the Modules: nobody is contained in them.</summary>
    public readonly List<EventRoom> EventRooms = new();
    /// <summary>The chambers and the event rooms.</summary>
    public IEnumerable<AnnexModule> Rooms => Modules.Concat(EventRooms);

    void AddEventRoom(EventRoom ev, Transform3D at, string seed)
    {
        ev.A = this; ev.Root = new Node3D { Name = "Event-" + ev.Scp }; AddChild(ev.Root); ev.Root.GlobalTransform = at;
        ev.Kit = new AnnexKit(ev.Root) { Cage = ev.Zone == "HCZ" }; EventRooms.Add(ev);
        ev.Building = true; AnnexModule.Reseed(ModuleSeed(seed, ev.Number));
        ev.Markers(); try { ev.Build(); } catch (Exception ex) { GD.PushError($"Annex event room {ev.Scp} failed: {ex}"); }
        finally { ev.Building = false; }
    }

    /// <summary>Where the player starts: the corridor's start, facing down it (or at a module's door).</summary>
    public (Vector3 pos, float yaw) SpawnPoint(string? number)
    {
        // "NNN@x,z,yaw": a local spot inside the module (yaw in degrees, 0 = facing local +z)
        string? at = null;
        if (number != null && number.Contains('@')) { at = number[(number.IndexOf('@') + 1)..]; number = number[..number.IndexOf('@')]; }
        if (number is "entrance" or "outside" && Halls.Find(x => x.P.Links.Any(l => l.kind == AnnexHallPlacement.Link.Entrance)) is { } eh)
        {
            // at a cluster's door: inside its hallway looking out, or in the CB room looking in
            var el = eh.P.Links.First(l => l.kind == AnnexHallPlacement.Link.Entrance);
            var u = AnnexHall.U(el.dx, el.dy);
            bool outside = number == "outside";
            var pos = eh.Root.GlobalPosition + u * (outside ? 11.5f : 3.5f) + Vector3.Up * 0.05f;
            return (pos, outside ? Mathf.Atan2(u.X, u.Z) : Mathf.Atan2(-u.X, -u.Z));
        }
        // hub:NNN - the hub (or failing that the hallway) SCP-NNN hangs off
        AnnexHall? byScp = null;
        if (number != null && number.StartsWith("hub:"))
        {
            string want = number[4..];
            bool Has(AnnexHall h) => h.P.Links.Any(l => l.kind == AnnexHallPlacement.Link.Module && l.number == want);
            byScp = Halls.Find(h => h.P.Hub && Has(h)) ?? Halls.Find(Has);
            if (byScp == null) GD.Print($"goto-annex: SCP-{want} isn't on a hub or hallway on this map");
            number = "hub";
        }
        if (number is "hub" or "hall" && Halls.Count > 0)
        {
            // just inside a hub (or hallway), at the side it's entered from, looking across it
            var hl = byScp ?? Halls.Find(x => x.Number == number) ?? Halls[0];
            var inl = hl.P.Links.FirstOrDefault(l => l.kind != AnnexHallPlacement.Link.Module);
            var u = AnnexHall.U(inl.dx, inl.dy);
            var pos = hl.Root.GlobalPosition + u * (hl.Half - 1.2f) + Vector3.Up * 0.05f;
            return (pos, Mathf.Atan2(u.X, u.Z));
        }
        var m = number == null ? null : Rooms.FirstOrDefault(x => x.Number == number);
        if (m == null) return (ToGlobal(new Vector3(-3.5f, 0.05f, 0)), -Mathf.Pi / 2);
        if (at != null)
        {
            var p = at.Split(',');
            float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
            var pos = m.W(new Vector3(F(0), 0.05f, F(1)));
            float yaw = m.Root.GlobalRotation.Y + Mathf.Pi + Mathf.DegToRad(p.Length > 2 ? F(2) : 0);
            return (pos, yaw);
        }
        var front = m.W(new Vector3(0, 0.05f, -1.6f));
        var into = m.W(new Vector3(0, 0, 1)) - m.W(Vector3.Zero);
        return (front, Mathf.Atan2(-into.X, -into.Z));
    }

    // ---------------------------------------------------------------- clickables

    public sealed class Clickable
    {
        public AnnexModule Owner = null!;
        public Node3D Node = null!;
        public float Range;
        public Action Act = null!;
        public Func<bool>? Enabled;
        public bool Removed;
        /// <summary>When set, the spot is a box of these half-extents round the node (in its frame), clicked by
        /// looking anywhere on it - doors are wide (user 2026-12-11: "the door hitboxes are hard to click on").</summary>
        public Vector3? Half;
        /// <summary>The spot moves with something that can leave its module (Ariel set down in a hall, user
        /// 2026-12-14: "ariel cannot be interacted with after being put down"): checked by its own distance
        /// to the player, whichever rooms are near.</summary>
        public bool Roams;
        /// <summary>Something that takes items (a pit, an oven, a creature): an item used from the inventory while this is under
        /// the crosshair is offered to it first, true = taken. For the many items that can't be held in the hand.</summary>
        public Func<ItemNode, bool>? Take;
        public Clickable Takes(Func<ItemNode, bool> f) { Take = f; return this; }
        /// <summary>Asked before anything else an item does when used (SCP-038 copies papers, extinguishers, everything).</summary>
        public bool TakesFirst;
    }
    readonly List<Clickable> _clicks = new();

    public Clickable AddClickable(AnnexModule owner, Node3D node, float range, Action act, Func<bool>? enabled)
    {
        var c = new Clickable { Owner = owner, Node = node, Range = range, Act = act, Enabled = enabled };
        _clicks.Add(c);
        return c;
    }

    bool _clickWas, _testPress;
    bool ClickedThisTick() => Player.UseHit;   // the focused player's (co-op: each player's own click)

    /// <summary>Test hook: the live click spots.</summary>
    public IEnumerable<Clickable> ClickSpots => _clicks.Where(c => !c.Removed && GodotObject.IsInstanceValid(c.Node) && (c.Enabled?.Invoke() ?? true));

    void ClickPass(bool click)
    {
        bool local = Player.IsLocal;
        if (Player.KillTimer < 0 || (local && (Ui.DialogOpen || Ui.ChessOpen)) || Interaction.ClosestDoor != null) return;
        var c = PickClickable();
        if (c != null)
        {
            Interaction.EventHand = c.Node;
            // (not the second press of the double-click that used an item on it: SCP-142 was pulled the moment one was put in, user 2026-12-25)
            if (click && !Inventory.InvOpen && (_testPress || Time.GetTicksMsec() - Inventory.HandsBusyMs > 300)) { if (ClickLog && !local) GD.Print($"[annex] player {Player.Slot} works SCP-{c.Owner.Number}'s click spot {c.Node.Name}"); c.Act(); }
        }
        // (not the press that picked something up or took this in hand, and not one that is picking something up now)
        else if (click && !Inventory.InvOpen && Inventory.SelectedItem is { } held && Time.GetTicksMsec() - Inventory.HandsBusyMs > 300 && Inventory.ClosestItem == null)
        {
            if (held.Data.TempName == "extinguisher") AnnexExtinguisher.Spray(this, Inventory, held);
            else if (held.Data.TempName == AnnexUvLamp.Temp) AnnexUvLamp.Click(held, Player);
            else foreach (var m in Modules) if (m.HeldClick(held)) break;
        }
    }
    static readonly bool ClickLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--mpclicklog") >= 0;

    /// <summary>Test: stands the player somewhere they fit, looking at a click spot, so that the crosshair really picks it (the same
    /// pick as in play). False = there is nowhere to click it from.</summary>
    public bool AimAt(Clickable c, bool stay = true)
    {
        var was = Player.GlobalTransform; float wasPitch = Player.PitchDeg; var camWas = Player.Camera.Transform;
        var at = c.Node.GlobalPosition; var space = GetWorld3D().DirectSpaceState; var ex = new Godot.Collections.Array<Rid> { Player.GetRid() };
        float eye = Player.Camera.GlobalPosition.Y - Player.GlobalPosition.Y;
        var body = new PhysicsShapeQueryParameters3D { Shape = new CapsuleShape3D { Radius = 0.22f, Height = 1.1f }, CollisionMask = 1 | DoorNode.DoorLayer, Exclude = ex };
        for (float r = 0.5f; r < c.Range + 0.6f; r += 0.15f)
            for (int k = 0; k < 24; k++)
            {
                float a = k * Mathf.Tau / 24; var p = new Vector3(at.X + Mathf.Cos(a) * r, 0, at.Z + Mathf.Sin(a) * r);
                var down = space.Cast(ScpcbD.Core.Ray.Q(p with { Y = at.Y + 0.35f }, p with { Y = at.Y - 3f }, 1, ex)); if (down.Count == 0) continue;
                p.Y = ((Vector3)down["position"]).Y; body.Transform = new Transform3D(Basis.Identity, p + Vector3.Up * 0.85f);
                if (space.IntersectShape(body, 1).Count > 0) continue;
                Player.GlobalPosition = p + Vector3.Up * 0.66f;
                var from = Player.GlobalPosition + Vector3.Up * eye; var d = at - from; float yaw = Mathf.Atan2(-d.X, -d.Z), pitch = Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length());
                if (Mathf.Abs(pitch) > 1.2f) continue;
                Player.GlobalRotation = new Vector3(0, yaw, 0); Player.Camera.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(pitch, yaw, 0)), from);
                if (PickClickable() != c) continue;
                if (!stay) { Player.GlobalTransform = was; Player.Camera.Transform = camWas; }
                return true;
            }
        Player.GlobalTransform = was; Player.Camera.Transform = camWas;
        return false;
    }
    /// <summary>Test: a real press of the use button on the click spot nearest a point (metres, world). What it picked, or why not.</summary>
    public string PressAt(Vector3 world)
    {
        var c = _clicks.Where(q => !q.Removed && IsInstanceValid(q.Node) && q.Node.IsInsideTree() && q.Enabled?.Invoke() != false).OrderBy(q => q.Node.GlobalPosition.DistanceTo(world)).First();
        if (!AimAt(c)) return "NOWHERE TO CLICK IT FROM";
        _testPress = true; ClickPass(true); _testPress = false; return "pressed";
    }
    /// <summary>Test: the use key at the spot nearest a point from where the player is now (only the view is turned).</summary>
    public string PressFromHere(Vector3 world)
    {
        var c = _clicks.Where(q => !q.Removed && IsInstanceValid(q.Node) && q.Node.IsInsideTree() && q.Enabled?.Invoke() != false).OrderBy(q => q.Node.GlobalPosition.DistanceTo(world)).First();
        var from = Player.Camera.GlobalPosition; var d = c.Node.GlobalPosition - from; Player.Camera.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), Mathf.Atan2(-d.X, -d.Z), 0)), from);
        if (PickClickable() != c) return "OUT OF REACH"; _testPress = true; ClickPass(true); _testPress = false; return "pressed";
    }
    /// <summary>Test: an item used from the inventory while looking at the spot nearest a point.</summary>
    public string UseAt(ItemNode i, Vector3 world)
    {
        var c = _clicks.Where(q => !q.Removed && IsInstanceValid(q.Node) && q.Node.IsInsideTree() && q.Enabled?.Invoke() != false).OrderBy(q => q.Node.GlobalPosition.DistanceTo(world)).First();
        if (!AimAt(c)) return "NOWHERE TO USE IT FROM";
        Inventory.SelectedItem = i; Inventory.OnUsed(); return $"used, holding {Inventory.SelectedItem?.Data.TempName ?? "nothing"} view {Inventory.ViewForSelected()}";
    }
    /// <summary>--consolepress: every click spot within reach of a console's screen, really pressed, and what the screen then says.</summary>
    void ConsolePress()
    {
        foreach (var m in Modules)
            foreach (var l in m.ScreenLabels.ToList())
            {
                GD.Print($"[console] SCP-{m.Number} before: {l.Text.Replace('\n', '|')}");
                foreach (var c in _clicks.Where(q => q.Owner == m && !q.Removed && IsInstanceValid(q.Node) && q.Node.GlobalPosition.DistanceTo(l.GlobalPosition) < 1.5f && q.Enabled?.Invoke() != false).ToList())
                {
                    if (!AimAt(c)) { GD.Print($"[console]   {m.L(c.Node.GlobalPosition):0.0}: NOT REACHABLE"); continue; }
                    _testPress = true; ClickPass(true); _testPress = false; m.TickScreens(0.1f);
                    GD.Print($"[console]   pressed {m.L(c.Node.GlobalPosition):0.0}: {string.Join("  ##  ", m.ScreenTexts.Select(t => t.Replace('\n', '|')))}");
                }
            }
    }
    /// <summary>--clickaudit: every click spot of the rooms built, whether there's anywhere to stand and click it.</summary>
    void ClickAudit()
    {
        int n = 0, bad = 0;
        foreach (var c in _clicks.ToList())
        {
            if (c.Removed || !IsInstanceValid(c.Node) || !c.Node.IsInsideTree() || c.Enabled?.Invoke() == false) continue;
            n++; if (AimAt(c, false)) continue;
            bad++; GD.Print($"[clickaudit] SCP-{c.Owner.Number}: spot at {c.Owner.L(c.Node.GlobalPosition):0.00} range {c.Range:0.0} {(c.Half is { } h ? $"box {h:0.00}" : "point")} can't be clicked from anywhere");
        }
        GD.Print($"[clickaudit] {n} spots, {bad} out of reach");
    }

    /// <summary>--handaudit: every item and lever there is, whether the hand comes up for somebody standing at it and looking.</summary>
    void HandAudit()
    {
        var was = Player.GlobalTransform; var camWas = Player.Camera.Transform; var space = GetWorld3D().DirectSpaceState; var ex = new Godot.Collections.Array<Rid> { Player.GetRid() }; float eye = Player.Camera.GlobalPosition.Y - Player.GlobalPosition.Y;
        var body = new PhysicsShapeQueryParameters3D { Shape = new CapsuleShape3D { Radius = 0.22f, Height = 1.1f }, CollisionMask = 1 | DoorNode.DoorLayer, Exclude = ex };
        bool Try(Vector3 at, float reach, float tilt, Func<bool> ok, out bool stood)
        {
            stood = false;
            foreach (float low in new[] { 0f, 0.6f }) for (float r = 0.35f; r < reach; r += 0.2f) for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.Tau / 16; var p = new Vector3(at.X + Mathf.Cos(a) * r, 0, at.Z + Mathf.Sin(a) * r); var down = space.Cast(ScpcbD.Core.Ray.Q(p with { Y = at.Y + 0.35f }, p with { Y = at.Y - 3f }, 1, ex)); if (down.Count == 0) continue;
                p.Y = ((Vector3)down["position"]).Y; body.Transform = new Transform3D(Basis.Identity, p + Vector3.Up * 0.85f); if (space.IntersectShape(body, 1).Count > 0) continue; stood = true; Player.GlobalPosition = p + Vector3.Up * 0.66f;
                var from = Player.GlobalPosition + Vector3.Up * (eye - low); var d = at - from; float yaw = Mathf.Atan2(-d.X, -d.Z) + tilt, pitch = Mathf.Clamp(Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), -1.5f, 1.5f); Player.Camera.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(pitch, yaw, 0)), from); if (ok()) return true;
            }
            return false;
        }
        string Room(Vector3 at) => Rooms.FirstOrDefault(m => m.InsideLocal(m.L(at), 0.5f)) is { } m ? $"SCP-{m.Number} {m.L(at):0.00}" : $"{at:0.0}";
        int n = 0, bad = 0; foreach (var it in Facility.Items.ToList()) { if (!IsInstanceValid(it) || it.Data.Picked || !it.IsInsideTree() || !it.Visible) continue; n++; if (Try(it.GlobalPosition, 2.3f, 0, () => Inventory.HandOn(it), out bool stood)) continue; bad++; GD.Print($"[handaudit] item {it.Data.Name} ({it.Data.TempName}) in {Room(it.GlobalPosition)}: {(stood ? "no hand" : "nowhere to stand")}{(it.TiedDown ? " tied down" : "")}"); }
        int l = 0, lb = 0, le = 0; foreach (var lv in Facility.Levers) { if (!IsInstanceValid(lv) || !lv.IsInsideTree()) continue; l++; if (!Try(lv.Handle.GlobalPosition, 1.8f, 0, () => Interaction.HandOn(lv), out _)) { lb++; GD.Print($"[handaudit] lever in {Room(lv.GlobalPosition)}: no hand{(lv.Locked ? " (locked)" : "")}"); } else if (!Try(lv.GlobalPosition, 1.8f, 0.12f, () => Interaction.HandOn(lv), out _)) le++; }
        GD.Print($"[handaudit] {n} items, {bad} with no hand; {l} levers, {lb} with no hand, {le} more only with the crosshair right on the handle"); Player.GlobalTransform = was; Player.Camera.Transform = camWas;
    }

    readonly HashSet<AnnexModule> _nearMods = new();
    Clickable? PickClickable()
    {
        var cam = Player.Camera;
        var fwd = -cam.GlobalBasis.Z;
        Clickable? best = null; float bestScore = 0;
        // only the rooms the player is in or beside (user 2026-12-13 playtest: every click point of all 41 modules was
        // checked each tick, through several engine calls each): within 4 m of a module's walls, or of its realm
        var pw = Player.GlobalPosition;
        _nearMods.Clear();
        foreach (var m in Rooms)
        {
            var l = m.L(pw);
            if (m.InsideLocal(l, 4) || m.Realm is { } rl && rl.Grow(4).HasPoint(l)) _nearMods.Add(m);
        }
        foreach (var c in _clicks)
        {
            if (!_nearMods.Contains(c.Owner) && !(c.Roams && IsInstanceValid(c.Node) && c.Node.IsInsideTree() && c.Node.GlobalPosition.DistanceTo(pw) < c.Range + 2.5f)) continue;
            if (c.Removed || !IsInstanceValid(c.Node) || !c.Node.IsInsideTree() || c.Enabled?.Invoke() == false || c.Roams && Scp158.Holds(c.Owner.Number)) continue;
            if (c.Half is { } half)
            {
                // the view ray against the box, in the node's frame
                var o = c.Node.ToLocal(cam.GlobalPosition);
                var dir = (c.Node.GlobalBasis.Inverse() * fwd).Normalized();
                float t0 = 0, t1 = c.Range;
                for (int ax = 0; ax < 3 && t0 <= t1; ax++)
                {
                    float oa = o[ax], da = dir[ax], h = half[ax];
                    if (Mathf.Abs(da) < 1e-6f) { if (oa < -h || oa > h) t0 = 1e9f; continue; }
                    float ta = (-h - oa) / da, tb = (h - oa) / da;
                    if (ta > tb) (ta, tb) = (tb, ta);
                    t0 = Mathf.Max(t0, ta); t1 = Mathf.Min(t1, tb);
                }
                if (t0 > t1 || t0 > c.Range) continue;
                var at = cam.GlobalPosition + fwd * Mathf.Max(0, t0 - 0.05f);
                var occ = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(cam.GlobalPosition, at, 1, new Godot.Collections.Array<Rid> { Player.GetRid() }));
                if (occ.Count > 0) continue;
                float sc = 1.0f - t0 * 0.01f;
                if (sc > bestScore) { bestScore = sc; best = c; }
                continue;
            }
            var to = c.Node.GlobalPosition - cam.GlobalPosition;
            float d = to.Length();
            if (d > c.Range) continue;
            float dot = to.Normalized().Dot(fwd);
            if (dot < 0.86f) continue;
            var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(cam.GlobalPosition, c.Node.GlobalPosition, 1, new Godot.Collections.Array<Rid> { Player.GetRid() }));
            if (hit.Count > 0 && ((Vector3)hit["position"]).DistanceTo(c.Node.GlobalPosition) > 0.45f) continue;
            if (hit.Count > 0 && ScpcbD.Player.Interaction.BehindMount(GetWorld3D().DirectSpaceState, c.Node.GlobalPosition, cam.GlobalPosition, Player.GetRid())) continue;   // through the wall it's on
            float score = dot - d * 0.01f;
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    // ---------------------------------------------------------------- ticking

    static readonly string[] Args = ScpcbD.Core.CmdArgs.All;
    static readonly float TimeScale = Args.FirstOrDefault(a => a.StartsWith("--annex-ft=")) is { } fa ? float.Parse(fa[11..], System.Globalization.CultureInfo.InvariantCulture) : 1f;
    static readonly bool Log = Args.Contains("--annexlog");
    /// <summary>--annex-testas=joiner, on the host: the room tests run with the last player to join as the one doing things.</summary>
    static PlayerController? TestPlayer() => Args.Contains("--annex-testas=joiner") && Players.All.Count > 1 ? Players.All[^1] : Players.Focus;
    /// <summary>--annex-testat=N: the tick the --annex-test ones begin (default 60; later for a joiner to be in the game first).</summary>
    static readonly int TestAt = int.Parse(Args.FirstOrDefault(a => a.StartsWith("--annex-testat="))?[15..] ?? "60");
    /// <summary>Taking a label photo: SCPs stay as they are under normal containment (no breaches).</summary>
    /// <summary>--annex-photo=NNN --loadshot: CB's loading-screen look (the SCP alone in the dark under one
    /// spotlight): every light off, no ambient, a narrow spot from above the camera onto what the photo looks at.
    /// tools/annex_assets/loadscreens.py takes it from there (grain, scratches, the fade to black).</summary>
    static float LoadArg(string name, float d) => Args.FirstOrDefault(x => x.StartsWith(name)) is { } a ? float.Parse(a[name.Length..], System.Globalization.CultureInfo.InvariantCulture) : d;
    void LoadShotLighting(Vector3 target, Vector3? eye = null)
    {
        var root = GetTree().Root;
        foreach (var l in root.FindChildren("*", "Light3D", true, false).OfType<Light3D>()) l.Visible = false;
        foreach (var we in root.FindChildren("*", "WorldEnvironment", true, false).OfType<WorldEnvironment>())
            if (we.Environment is { } env) { env.AmbientLightEnergy = 0; env.AmbientLightColor = Colors.Black; }
        float cone = Args.FirstOrDefault(x => x.StartsWith("--loadcone=")) is { } lc && float.TryParse(lc[11..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var cv) ? cv : 22f;
        GetNodeOrNull("LoadShotSpot")?.Free(); var cam = eye ?? Player.Camera.GlobalPosition;
        var from = cam + (target - cam) with { Y = 0 } * 0.25f;
        // up to just under the ceiling (at most 1.4 m): a spot inside it lights nothing
        var up = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(from, from + Vector3.Up * 1.6f, 1u));
        from += Vector3.Up * (up.Count > 0 ? Mathf.Max(0.1f, ((Vector3)up["position"]).Y - from.Y - 0.15f) : 1.4f);
        var spot = new SpotLight3D { Name = "LoadShotSpot", SpotAngle = cone, SpotRange = 30, SpotAttenuation = 0.6f, LightEnergy = LoadArg("--loadlamp=", 7f), ShadowEnabled = !Args.Contains("--loadnoshadow"), LightColor = new Color(1f, 0.97f, 0.92f) };
        AddChild(spot);
        spot.GlobalPosition = from;
        spot.LookAt(target, Mathf.Abs((target - from).Normalized().Y) > 0.98f ? Vector3.Forward : Vector3.Up);
    }

    /// <summary>Modules whose Tick has thrown already (the first failure logs the whole stack).</summary>
    readonly HashSet<string> _tickFailed = new();
    public static readonly bool PhotoMode = Args.Any(a => a.StartsWith("--annex-photo=") || a == "--annex-photomode");   // (the second: a whole --annex-shots list of photos)
    int _frame;

    /// <summary>In the map, the sign and poster outside each door: hung on the wall of the CB room it
    /// opens into (that wall stands in front of the module's own front wall).</summary>
    readonly List<(AnnexModule m, Node3D plate)> _outside = new();

    void HangOutsidePlates()
    {
        var space = GetWorld3D().DirectSpaceState;
        var ex = new Godot.Collections.Array<Rid> { Player.GetRid() };
        Vector3? Ray(AnnexModule m, Vector3 from, Vector3 to)
        {
            var h = space.Cast(ScpcbD.Core.Ray.Q(m.W(from), m.W(to), 1, ex));
            return h.Count > 0 ? m.L((Vector3)h["position"]) : null;
        }
        const float frame = 0.95f; // the door frame's half width, with a margin
        foreach (var (m, plate) in _outside)
        {
            // the wall beside the door (the CB room's), to measure the alcove from
            float wz = Ray(m, new Vector3(1.1f, 2.0f, -1.2f), new Vector3(1.1f, 2.0f, 0.05f))?.Z ?? 0;
            float x, y, scale = 1;
            if (plate is MeshInstance3D)
            {
                // the class poster: between the door frame and the alcove's side wall
                float wall = Ray(m, new Vector3(frame, 1.6f, wz - 0.06f), new Vector3(2.7f, 1.6f, wz - 0.06f))?.X ?? 2.7f;
                float size = Mathf.Min(0.8f, wall - frame - 0.1f);
                if (size < 0.3f) { plate.Visible = false; continue; }
                scale = size / 0.8f; x = (frame + wall) / 2; y = 1.6f;
            }
            else
            {
                // the sign: above the door, clear of the trim under the alcove's ceiling ...
                float ceil = Ray(m, new Vector3(0, 2.2f, wz - 0.03f), new Vector3(0, 3.4f, wz - 0.03f))?.Y ?? 3.4f;
                x = 0; y = Mathf.Min(2.85f, ceil - 0.2f);
                if (y < 2.66f)
                {
                    // ... or in a low alcove, beside the door above the card reader
                    float sw = -(Ray(m, new Vector3(-frame, 2.15f, wz - 0.06f), new Vector3(-2.7f, 2.15f, wz - 0.06f))?.X ?? -2.7f);
                    float w = Mathf.Min(0.62f, sw - frame - 0.08f);
                    if (w < 0.3f) { plate.Visible = false; continue; }
                    scale = w / 0.62f; x = -(frame + sw) / 2; y = 2.15f;
                }
            }
            // last, the wall right where it hangs (CB walls step in and out around doors): all its
            // corners must touch one flat face, else it shrinks toward the door until they do
            bool poster = plate is MeshInstance3D;
            float baseW = poster ? 0.8f : 0.62f, baseH = poster ? 1.1f : 0.16f, side = x >= 0 ? 1 : -1;
            float zAt = 0, step = 1;
            for (int tries = 0; tries < 8; tries++)
            {
                float hw = baseW * scale / 2, hh = baseH * scale / 2;
                float zMin = 99, zMax = -99; bool miss = false;
                foreach (var (cx, cy) in new[] { (x, y), (x - hw, y - hh), (x + hw, y - hh), (x - hw, y + hh), (x + hw, y + hh) })
                {
                    var c = Ray(m, new Vector3(cx, cy, -1.2f), new Vector3(cx, cy, 0.05f));
                    if (c == null) { miss = true; break; }
                    zMin = Mathf.Min(zMin, c.Value.Z); zMax = Mathf.Max(zMax, c.Value.Z);
                }
                step = miss ? 1 : zMax - zMin; zAt = zMin;
                if (step <= 0.01f) break;
                if (x == 0) { scale *= 0.85f; continue; } // above the door: narrower
                scale *= 0.85f; x = side * (frame + baseW * scale / 2 + 0.04f);
                if (baseW * scale < 0.3f) break;
            }
            if (step > 0.01f) { plate.Visible = false; GD.PushWarning($"Annex SCP-{m.Number}: no flat wall for its outside {(poster ? "poster" : "sign")}"); continue; }
            plate.Position = new Vector3(x, y, zAt - 0.004f);
            plate.Scale = Vector3.One * scale;
            if (Args.Contains("--annex-platelog")) GD.Print($"annex plate SCP-{m.Number} {(plate is MeshInstance3D ? "poster" : "sign")}: ({x:0.00}, {y:0.00}, {zAt:0.000}) scale {scale:0.00} step {step * 100:0.0} cm");
        }
        _outside.Clear();
    }

    void TryPlayerTick(AnnexModule m, float ft)
    {
        if (!m.HasPlayerTick) return;
        try { using var __scp = ScpcbD.World.Npcs.NpcHuman.ScpScope(); m.PlayerTick(ft); }
        catch (Exception ex) { GD.PushError(_tickFailed.Add(m.Number + "p") ? $"Annex SCP-{m.Number} player tick: {ex}" : $"Annex SCP-{m.Number} player tick: {ex.Message}"); }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Ui.DialogOpen) return;
        foreach (var m in Modules) if (m.OnInput(e)) { GetViewport().SetInputAsHandled(); return; }
    }

    static readonly bool TickProbe = Args.Contains("--tickprobe");
    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Annex");
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        long __tp = TickProbe && _frame < 3 ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        try { AnnexPhysics(delta); } finally { if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Annex", __t); if (__tp != 0) GD.Print($"tickprobe: annex physics frame {_frame} total {System.Diagnostics.Stopwatch.GetElapsedTime(__tp).TotalMilliseconds:0} ms"); }
    }

    int _physFrames;
    /// <summary>Built, placed and ticking: the rooms no longer move.</summary>
    public bool Settled => _frame > 3;
    /// <summary>Dev (--modprof, with --loadprof --tickanat): the time of each room's own tick.</summary>
    static readonly bool ModProf = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--modprof") >= 0;
    int _gridAt;
    void AnnexPhysics(double delta)
    {
        if (_frame > 60 && _gridAt < Modules.Count && Modules[_gridAt].GridAhead(0.4)) _gridAt++;   // (the rooms' floor grids, bit by bit)
        if (ScpcbD.Game.GameRoot.NetPuppet) { JoinerAnnex(); return; }   // co-op client: the host runs the annex SCPs
        float ft = (float)delta * 70f * TimeScale;
        if (++_physFrames == 120 && Args.Contains("--annex-lightscan")) AnnexWorld.LightAt(this, Player.GlobalPosition);
        _frame++;
        if (_frame == 2 && _outside.Count > 0) using (ScpcbD.Core.LoadProf.T("Annex.HangOutsidePlates")) HangOutsidePlates();
        if (_frame == 2 && Halls.Count > 0)
        {
            var ex = new Godot.Collections.Array<Rid> { Player.GetRid() };
            using var __hs = ScpcbD.Core.LoadProf.T("Annex.HangSigns");
            foreach (var h in Halls) h.HangSign(GetWorld3D().DirectSpaceState, ex);
        }
        if (Args.FirstOrDefault(a => a.StartsWith("--annex-photo=")) is { } ph && Modules.Find(m => m.Number == ph[14..]) is { } pm && _frame >= 3)
        {
            Messages.Show("", 0);
            var (eye, at) = pm.Photo;
            // --loaddist=D (metres from the target along the same line) and --loadat=x,y,z (a nudge to the target,
            // local): re-framing for the loading-screen shots, without touching the module's slate photo
            static float[]? Nums(string? a) => a?.Split('=')[1].Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if (Nums(Args.FirstOrDefault(x => x.StartsWith("--loadat="))) is { Length: 3 } la) at += new Vector3(la[0], la[1], la[2]);
            if (Nums(Args.FirstOrDefault(x => x.StartsWith("--loaddist="))) is { Length: >= 1 } ld)
            {
                var flat = (eye - at) with { Y = 0 }; flat = flat.LengthSquared() < 1e-4f ? Vector3.Back : flat.Normalized();
                float floorY = eye.Y;   // "eye" is where the feet go
                eye = at + flat * ld[0]; eye.Y = floorY;
            }
            var w = pm.W(at);
            Player.FovOverride = _frame >= 6 && pm.PhotoFov is { } pf && !Args.Contains("--loadshot") ? pf : Nums(Args.FirstOrDefault(x => x.StartsWith("--loadfov="))) is { Length: 1 } lf ? lf[0] : 74f;   // CB's own field of view, whatever the player's option says (user's is 100); a module's own photo FOV once it is framed (was overwritten every frame)
            if (_frame > 6)
            {
                // held where it was put (an eye above the floor used to drop out of its own aim)
                Messages.Show("", 0); var held = pm.W(eye); Player.Teleport(held, Mathf.Atan2(-(w.X - held.X), -(w.Z - held.Z))); var hc = Player.Camera.GlobalPosition;
                Player.SetPitch(Mathf.Atan2(w.Y - hc.Y, new Vector2(w.X - hc.X, w.Z - hc.Z).Length()));
            }
            else if (_frame == 3)
            {
                var from = pm.W(eye);
                Player.Teleport(from, Mathf.Atan2(-(w.X - from.X), -(w.Z - from.Z)));
            }
            else if (_frame == 6)
            {
                var c = Player.Camera.GlobalPosition;
                Player.SetPitch(Mathf.Atan2(w.Y - c.Y, new Vector2(w.X - c.X, w.Z - c.Z).Length()));
                if (pm.PhotoFov is { } fov) Player.FovOverride = fov;
                if (Args.Contains("--loadshot")) LoadShotLighting(w);
            }
        }
        if (_frame == 40 && Args.FirstOrDefault(x => x.StartsWith("--annex-platetest=")) is { } pt)
        {
            int k = 0;
            foreach (var st in new[] { AnnexPlates.Style.Black, AnnexPlates.Style.Caution, AnnexPlates.Style.Hazard, AnnexPlates.Style.Steel })
                AnnexPlates.Get(st == AnnexPlates.Style.Caution ? "CAUTION\nNO PERSONNEL MAY\nENTER ALONE" : "SCP-002\nCHAMBER", st).tex.GetImage().SavePng(pt[18..] + $"_{k++}.png");
        }
        // --annex-docdump=<dir>: every annex document rendered to <dir>/<name>.png, then quit
        if (Args.FirstOrDefault(x => x.StartsWith("--annex-docdump=")) is { } dd)
        {
            if (_frame == 50) foreach (var (n, txt) in AnnexItems.DocText) AnnexDocs.Render(n, txt);
            if (_frame == 60)
            {
                foreach (var (n, txt) in AnnexItems.DocText)
                    AnnexDocs.Render(n, txt).GetImage()?.SavePng($"{dd[16..]}/{string.Concat(n.Split(System.IO.Path.GetInvalidFileNameChars()))}.png");
                GD.Print($"docdump: {AnnexItems.DocText.Count} documents");
                GetTree().Quit();
            }
        }
        if (_frame == 50 && Args.FirstOrDefault(x => x.StartsWith("--annex-doc=")) is { } dname)
        {
            var nm = dname[12..]; int pg = 0;   // "name@2": open it at its third page (checking page layouts)
            if (nm.LastIndexOf('@') is var at and > 0 && int.TryParse(nm[(at + 1)..], out pg)) nm = nm[..at];
            Ui.ShowDocument(nm, AnnexItems.DocText.TryGetValue(nm, out var dt) ? dt : "(no such document)");
            Ui.GoToPage(pg);
        }
        ShotsTick();
        if (_frame == 6 && Args.Contains("--annex-realms"))   // measures what each module builds far below its floor
        {
            foreach (var m in Modules)
            {
                Aabb box = default; bool any = false;
                void Visit(Node n)
                {
                    if (n is MeshInstance3D mi && mi.Mesh != null)
                    {
                        var bb = m.Root.GlobalTransform.AffineInverse() * mi.GlobalTransform * mi.Mesh.GetAabb();
                        if (bb.GetCenter().Y < -10) { box = any ? box.Merge(bb) : bb; any = true; }
                    }
                    foreach (var c in n.GetChildren()) Visit(c);
                }
                Visit(m.Root);
                if (any) GD.Print($"realm {m.Number}: min {box.Position.ToString("0.0")} max {box.End.ToString("0.0")}");
            }
            GetTree().Quit();
        }
        if (_frame == 4 || _frame == 8 && System.Environment.GetEnvironmentVariable("SEATLOG") == "2") using (ScpcbD.Core.LoadProf.T("Annex.Seat")) AnnexSeat.Run(this);   // seat door readers and wall fittings flush (user 2026-12-11)
        if (_frame == 45 && Args.Contains("--annex-zfight")) ZFightReport();
        if (_frame == 45 && Args.Contains("--annex-zfight-events")) { foreach (var ev in EventRooms) { GD.Print($"zfight event {ev.Scp}"); ev.WingShell?.Reparent(ev.Root); ZFightReport(ev.Root); } GetTree().Quit(); }
        if (_frame == 45 && Args.Contains("--annex-zfight-halls"))   // the same check of layout 12's alternate rooms, side by side
        {
            World.HallRooms.Merge = false; string only = Args.FirstOrDefault(a => a.StartsWith("--zf-only="))?[10..] ?? "";
            foreach (var sp in ScpcbD.Sim.Map.HallRoomSpecs.All.Concat(ScpcbD.Sim.Map.HallRoomSpecs.Corners).Where(q => q.Name.Contains(only))) { var r = World.HallRooms.Build(sp.Name); AddChild(r); GD.Print("zfroom " + sp.Name); ZFightReport(r); r.Free(); }
        }
        if (_frame == 45 && Args.Contains("--annex-zfight-tram"))   // and of the tram halls: one per zone
        {
            World.TramHub.Merge = false;
            foreach (var name in new[] { "tramhub_02wdwdwwdd_0", "tramhub_12whwdwwdd_0", "tramhub_22wdhdwwdd_0" }) { var r = World.TramHub.Build(name); AddChild(r); GD.Print("zfroom " + name); ZFightReport(r); r.Free(); }
        }
        if (_frame == 30 && Args.Contains("--annex-opendoors"))
        {
            // the way in to each SCP (its entrance door, and the corridor's own doors), not the containment inside:
            // opening those too let SCP-027-02 out at once (user 2026-12-11)
            var entrances = Modules.Select(m => m.Entrance).Where(e => e != null).ToHashSet();
            foreach (var d in Facility.Doors)
                if (_bounds.HasPoint(d.GlobalPosition - Origin) && (entrances.Contains(d) || !Modules.Any(m => m.InsideLocal(m.L(d.GlobalPosition), -0.3f))))
                { d.Locked = false; d.Open = true; }
        }
        if (_frame == 60 && Args.Contains("--annex-propcheck")) PropCheck();
        if (_frame > 60 && Args.Contains("--annex-useaudit")) UseAudit();
        if (_frame == 300 && AnnexModule.ItemCheck) AnnexModule.ReportItems(this);
        if (_frame == 62 && Args.Contains("--annex-doorcheck")) DoorCheck();
        if (_frame == 70 && Args.Contains("--annex-platecheck")) PlateCheck();
        Strays();
        if (OutLog && _frame % 700 == 0 && ScpcbD.Net.CoopNet.Active) OutReport($"host{_frame}");
        if (OutLog && _frame == 210) { OutReport("3s"); if (_loaded && !ScpcbD.Net.CoopNet.Active) GetTree().Quit(); }
        if (_frame == 420 && Args.Contains("--outall") && !_loaded) OutAll();
        if (StrayLog && _frame >= 600) StrayCheck();
        if (_frame == 420 && KillLog && !_loaded) KillStaff();
        if (_frame == TestAt)
            foreach (var t in Args.Where(a => a.StartsWith("--annex-test=")))
            {
                var spec = t[13..]; int c = spec.IndexOf(':');
                var mod = Rooms.FirstOrDefault(m => m.Number == (c < 0 ? spec : spec[..c]));
                if (mod != null) { GD.Print($"annex test SCP-{mod.Number}: {(c < 0 ? "" : spec[(c + 1)..])}"); using var __as = Players.FocusOn(TestPlayer()); mod.Test(c < 0 ? "" : spec[(c + 1)..]); }
            }
        if (ScpcbD.Annex.EventRoom.Touring && _frame >= TestAt + 700 && _frame % 70 == 0) ScpcbD.Annex.EventRoom.Tour(this);
        // a test written in steps (AnnexModule.StepTest): called again every second; --annex-testquit ends the run after StepTest steps
        if (_frame > TestAt && (_frame - TestAt) % 70 == 0)
            foreach (var t in Args.Where(x => x.StartsWith("--annex-test=")))
            {
                var spec = t[13..]; int c = spec.IndexOf(':'); int step = (_frame - TestAt) / 70;
                if (Rooms.FirstOrDefault(m => m.Number == (c < 0 ? spec : spec[..c])) is not { StepTest: > 0 } mod) continue;
                if (step < mod.StepTest) { using var __as = Players.FocusOn(TestPlayer()); mod.Test(c < 0 ? "" : spec[(c + 1)..]); }
                else if (step == mod.StepTest && Args.Contains("--annex-testquit")) { GD.Print($"[cross] end {spec}: {mod.Describe()}"); GetTree().Quit(); }
            }
        if (Log && _frame % 70 == 0)
            GD.Print($"annex t={_frame / 70}s: {Describe()} | kill {Player.KillTimer:0} msg \"{Messages.Text}\" death \"{Player.DeathMsg}\" pos {Modules.Find(m => m.PlayerInside)?.PlayerLocal.ToString("0.0") ?? "-"} g {(Player.GlobalPosition - Origin).ToString("0.0")}");
        bool click = ClickedThisTick();
        if (_frame % 35 == 0 && Args.Contains("--annex-pickdebug"))
        {
            var pc = PickClickable();
            GD.Print($"pickdebug: click={(pc == null ? "-" : pc.Owner.Number + "@" + pc.Owner.L(pc.Node.GlobalPosition).ToString("0.00"))} door={Interaction.ClosestDoor != null} item={Inventory.ClosestItem?.Data.Name ?? "-"} kill={Player.KillTimer} dialog={Ui.DialogOpen} cam={Player.Camera.GlobalPosition.ToString("0.00")}");
        }
        if (_frame == 90 && Args.Contains("--annex-exitcheck")) { ExitCheck(); GetTree().Quit(); }
        long tpk = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        // the click spots, for each player in turn (co-op: anyone can work them; the action runs about who clicked)
        if (!ScpcbD.Player.Players.Multi) ClickPass(click);
        else foreach (var who in ScpcbD.Player.Players.All)
                using (ScpcbD.Player.Players.FocusOn(who)) ClickPass(ClickedThisTick());
        if (tpk != 0) ScpcbD.Core.Prof.Add("(annex pick)", tpk);
        bool oddTick = (Engine.GetPhysicsFrames() & 1) == 1;
        var pp = Player.GlobalPosition;
        bool Far(Vector3 at) => ScpcbD.Player.Players.Multi ? ScpcbD.Player.Players.NearestDistance(at) > 45 : at.DistanceSquaredTo(pp) > 45 * 45;
        if (_frame == 50 && Args.Contains("--clickaudit")) ClickAudit();
        if (_frame == 90 && Args.Contains("--handaudit")) HandAudit();
        if (_frame == 90 && Args.Contains("--consolepress")) ConsolePress();
        if (_chamberWatch != null) ChamberWatch();
        if (_frame == 90 && Args.Contains("--camaudit")) CamAudit();
        if (_frame % 8 == 0) foreach (var m in Modules) m.TickScreens(8 / 70f * ft);
        AnnexUvLamp.Tick(this);
        foreach (var m in Modules)
        {
            if (Scp170.Holds(m.Number)) continue;   // stuck to the floor: nothing of it moves
            if (m.Number != "165" && Scp158.Holds(m.Number)) continue;   // its soul's out of it: nobody's there to do anything
            // think-rate LOD: far modules that opted in tick on even frames with the odd frame's time added
            if (oddTick && !NoCoast && m.CoastBodies is { } bodies && Far(m.Root.GlobalPosition) && bodies.All(Far))
            { m.CoastOwed += ft; continue; }
            using var __focus = ScpcbD.Player.Players.FocusOn(ScpcbD.Player.Players.Multi ? About(m) : null);
            float mft = ft + m.CoastOwed; m.CoastOwed = 0;
            long t0 = _frame <= 3 && TickProbe ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            long tp = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            // SCP code (SCP-069's own module excepted: it looks after its body itself)
            try { using var __mt = ScpcbD.Core.LoadProf.T(_frame <= 6 ? "Annex.Tick" + _frame : ModProf ? "M." + m.Number : "Annex.TickLater"); if (m.Number == "069") m.Tick(mft); else { using var __scp = ScpcbD.World.Npcs.NpcHuman.ScpScope(); m.Tick(mft); } }
            catch (Exception ex) { GD.PushError(_tickFailed.Add(m.Number) ? $"Annex SCP-{m.Number} tick: {ex}" : $"Annex SCP-{m.Number} tick: {ex.Message}"); }   // the whole trace the first time
            if (tp != 0) ScpcbD.Core.Prof.Add(m.ProfKey, tp);   // each module's own share, for the spike log
            { if (t0 != 0) { var ms = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; if (ms > 3) GD.Print($"tickprobe: frame {_frame} SCP-{m.Number} {ms:0} ms"); } }
        }
        foreach (var ev in EventRooms)
        {
            using var __focus = ScpcbD.Player.Players.FocusOn(ScpcbD.Player.Players.Multi ? About(ev) : null); using var __scp = ScpcbD.World.Npcs.NpcHuman.ScpScope();
            try { ev.Tick(ft); } catch (Exception ex) { GD.PushError(_tickFailed.Add(ev.Number) ? $"Annex event room {ev.Scp} tick: {ex}" : $"Annex event room {ev.Scp} tick: {ex.Message}"); }
        }
        // each player's own part of every SCP (exposure, an affliction running its course), with that player in focus
        // (co-op: their own afflictions in the fields - AnnexAfflictions)
        if (!PhotoMode)
        {
            long tpt = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            if (ScpcbD.Player.Players.All.Count > 1)
            {
                foreach (var who in ScpcbD.Player.Players.All)
                {
                    if (!ScpcbD.Player.Players.Usable(who, false)) continue;
                    using var __pf = ScpcbD.Player.Players.FocusOn(who);
                    foreach (var m in Modules) TryPlayerTick(m, ft);
                }
            }
            else foreach (var m in Modules) TryPlayerTick(m, ft);
            if (tpt != 0) ScpcbD.Core.Prof.Add("(annex player ticks)", tpt);
        }
        long tq = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        void P(string k) { if (tq != 0) { ScpcbD.Core.Prof.Add(k, tq); tq = System.Diagnostics.Stopwatch.GetTimestamp(); } }
        // each player's own slowness (co-op: it all went on the host's legs)
        if (ScpcbD.Player.Players.All.Count > 1) foreach (var pl in ScpcbD.Player.Players.All) AnnexEffects.Tick(pl, ft);
        else AnnexEffects.Tick(Player, ft);
        P("(annex effects)");
        AnnexRest.Tick(this, ft); P("(annex rest)");
        using (ScpcbD.World.Npcs.NpcHuman.ScpScope())
        {
            using (ScpcbD.Player.Players.FocusOn(ScpcbD.Player.Players.Multi && (AnnexAble.Body ?? (Node3D?)AnnexOmega7.Lead) is { } ab && IsInstanceValid(ab) ? _ableAfter = ScpcbD.Player.Players.Retarget(ab.GlobalPosition, _ableAfter) : null)) AnnexAble.Tick(this, ft);
            P("(annex able)");
            LooseLog();
            AnnexScp079.Tick(this, ft); P("(annex 079net)");
            AnnexFires.Tick(this, ft); AnnexVoid.Tick(ft / 70f); AnnexPour.Tick(); P("(annex fires)");
        }
        if (!Visible && InGrid) { long tv = System.Diagnostics.Stopwatch.GetTimestamp(); Visible = true; if (TickProbe) GD.Print($"tickprobe: annex shown in {System.Diagnostics.Stopwatch.GetElapsedTime(tv).TotalMilliseconds:0} ms, {CountNodes(this)} nodes; physics: {PhysCensus(this)}"); }
    }

    PlayerController? _ableAfter;
    /// <summary>Co-op: the player a module's tick is about: the one nearest its room, or nearest its SCP when that is out of it.</summary>
    static PlayerController? About(AnnexModule m)
    {
        if (m.Prowler is { } b && IsInstanceValid(b) && b.IsInsideTree() && b.GlobalPosition.DistanceTo(m.Root.GlobalPosition) > m.Depth + 2)
            return m.ProwlAfter = ScpcbD.Player.Players.Retarget(b.GlobalPosition, m.ProwlAfter);
        m.ProwlAfter = null;
        return ScpcbD.Player.Players.Nearest(m.Root.GlobalPosition);
    }

    /// <summary>--looselog: every second, where each module's loose creatures are, on this machine (host against joiner).</summary>
    static readonly bool LooseLogOn = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--looselog") >= 0;
    static readonly bool _netLoose = Args.Contains("--netloose");
    void LooseLog()
    {
        // --netloose (host and joiner): where the things that wander off from their rooms are, to compare the two machines
        if (_netLoose && Engine.GetPhysicsFrames() % 140 == 0)
            foreach (var n in GetChildren().OfType<Node3D>().Concat(GetTree().Root.FindChildren("NetProp*", "Node3D", true, false).OfType<Node3D>()))
                if (n.GlobalPosition.DistanceTo(GlobalPosition) < 0.3f && n.IsVisibleInTree() && n is not CollisionObject3D && n.GetChildCount() > 0) GD.Print($"[netloose] NEVER PLACED: {n.Name} at the wing's zero point");
                else if (new[] { "Mantle082", "Truck115", "Boy116", "Beast121", "Angel122", "StarLight122", "Scarf114", "fly124", "snail124", "CandyFigure124" }.Any(k => n.Name.ToString().Contains(k)))
                    GD.Print($"[netloose] {Time.GetUnixTimeFromSystem() % 1000:0} {n.Name} {n.GlobalPosition:0.0} {(n.IsVisibleInTree() ? "shown" : "hidden")}");
        if (!LooseLogOn || Engine.GetPhysicsFrames() % 60 != 0) return;
        foreach (var m in Modules)
            if (m.Number is "054" or "070" or "075" && m.LooseBodies is { } b) GD.Print($"[loose] {m.Number} {string.Join(" ", b.Select(x => x.ToString("0.0")))}{(m is Scp054 s54 ? " " + s54.RedParts() : "")}");
        GD.Print($"[loose] able {AnnexAble.NetDescribe()}");
    }

    /// <summary>--chamberwatch[=away|in|flee]: the guards posted in SCPs' rooms, a line every two seconds each: where they are, what
    /// they're at, and the most any got outside its room. away: the player far off; in: put in the room, behind them; flee: something deadly 1.5 m from
    /// each for five seconds, on the side of the room's middle.</summary>
    static readonly string? _chamberWatch = Args.FirstOrDefault(a => a.StartsWith("--chamberwatch"));
    readonly Dictionary<string, (float over, HashSet<Vector2I> cells, float walked, Vector3 last)> _cw = new();
    /// <summary>--camaudit: every room's security cameras: the gap up to the ceiling, and how far each sees down the middle of its view
    /// (and level, the way it's turned) before something's in the way.</summary>
    void CamAudit()
    {
        var space = GetWorld3D().DirectSpaceState;
        foreach (var c in ScpcbD.World.SecurityCam.All)
        {
            if (!IsInstanceValid(c) || Modules.Find(x => x.Root.IsAncestorOf(c)) is not { } m) continue;
            var at = c.GlobalPosition; var from = at + Vector3.Down * 0.12f;
            var up = space.Cast(ScpcbD.Core.Ray.Q(from, from + Vector3.Up * 3, 1)); float gap = up.Count > 0 ? ((Vector3)up["position"]).Y - at.Y : 99;
            float See(Vector3 d) { var h = space.Cast(ScpcbD.Core.Ray.Q(from, from + d * 30, 1 | DoorNode.DoorLayer)); return h.Count > 0 ? ((Vector3)h["position"]).DistanceTo(from) : 30; }
            var look = c.Looks; float level = See((look with { Y = 0 }).Normalized());
            GD.Print($"[camaudit] SCP-{m.Number} at {m.L(at):0.00} gap {gap * 100:0.0} cm, sees {See(look):0.0} m, level {level:0.0} m, looks at {m.L(from + look * See(look)):0.0}{(Mathf.Abs(gap) > 0.012f ? " FLOATING" : "")}{(level < 2 ? " FACING A WALL" : "")}");
        }
    }

    readonly Dictionary<ScpcbD.World.Npcs.NpcHuman, Vector3> _cwScare = new();
    void ChamberWatch()
    {
        var posted = Humans.Where(h => IsInstanceValid(h) && h.Chamber != null).ToList();
        string mode = _chamberWatch!.Contains('=') ? _chamberWatch.Split('=')[1] : "away";
        if (_frame == 60 && mode == "away") Player.Teleport(Player.GlobalPosition + new Vector3(0, 60, 0), 0);
        if (mode == "away" && _frame > 60) { Player.Velocity = Vector3.Zero; Player.DropSpeed = 0; }
        if (_frame == 700 && mode == "in" && posted.Count > 0) { var m = posted[0].Chamber!; var at = m.RoomSpots(m.L(posted[0].GlobalPosition)).OrderByDescending(s => m.W(s).DistanceTo(posted[0].GlobalPosition)).First(); Player.Teleport(m.W(at + Vector3.Up * 0.5f), 0); GD.Print($"[chamberwatch] the player at {at:0.0}"); }
        if (mode == "flee" && _frame is >= 700 and < 1050) foreach (var h in posted) { if (_frame == 700) _cwScare[h] = h.GlobalPosition + ((h.Chamber!.W(new Vector3(0, 0, h.Chamber.Depth / 2)) - h.GlobalPosition) with { Y = 0 }).Normalized() * 1.5f; h.TestScare(_cwScare[h]); if (_frame % 70 == 0) GD.Print($"[chamberwatch] {h.DisplayName} is {h.GlobalPosition.DistanceTo(_cwScare[h]):0.0} m from the threat"); }
        if (_frame == 1050 && mode == "in" && posted.Count > 0) { Player.Teleport(posted[0].Chamber!.W(new Vector3(0, 0.5f, -14)), 0); GD.Print("[chamberwatch] the player gone, 14 m outside"); }
        foreach (var h in posted)
        {
            var m = h.Chamber!; var l = m.L(h.GlobalPosition); var c = _cw.TryGetValue(h.DisplayName, out var o) ? o : (-9, new HashSet<Vector2I>(), 0, h.GlobalPosition);
            float over = Mathf.Max(Mathf.Max(Mathf.Abs(l.X) - m.Width / 2, -l.Z), l.Z - m.Depth); c.cells.Add(new Vector2I(Mathf.FloorToInt(l.X), Mathf.FloorToInt(l.Z)));
            _cw[h.DisplayName] = (Mathf.Max(c.over, over), c.cells, c.walked + h.GlobalPosition.DistanceTo(c.last), h.GlobalPosition);
            if (_frame % 140 == 0) GD.Print($"[chamberwatch] t{Time.GetUnixTimeFromSystem() % 1000:0.0} {m.Number} {h.ChamberState} | furthest out {Mathf.Max(c.over, over):0.00}, walked {c.walked:0} m over {c.cells.Count} squares, player hp {Player.Injuries:0.0} dead {Player.KillTimer < 0}");
        }
    }

    static readonly bool NoCoast = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--nolod") >= 0;

    /// <summary>Co-op joiner: the annex's own set-up that isn't SCP code (user 2026-12-21: on a joined player's screen
    /// the rooms weren't drawn - only their collision was there - and had no label plates; all of this was after the
    /// joiner's early return): the plates and signs, the door readers seated, the annex shown.</summary>
    void JoinerAnnex()
    {
        _frame++; Strays();
        if (_frame == 2 && _outside.Count > 0) HangOutsidePlates();
        if (_frame == 2 && Halls.Count > 0)
        {
            var ex = new Godot.Collections.Array<Rid> { Player.GetRid() };
            foreach (var h in Halls) h.HangSign(GetWorld3D().DirectSpaceState, ex);
        }
        if (_frame == 4) AnnexSeat.Run(this);
        AnnexScp079.JoinerTick(this, 1);
        if (OutLog && _frame % 700 == 0) OutReport($"joiner{_frame}");
        if (_frame % 140 == 0 && Args.Contains("--netloose")) foreach (var h in ScpcbD.World.Npcs.NpcHuman.All.Where(h => IsInstanceValid(h) && h.IsInsideTree() && h.DisplayName.Contains("Agent"))) GD.Print($"[netguard] t{Time.GetUnixTimeFromSystem() % 1000:0.0} {h.DisplayName} {h.GlobalPosition:0.0} frame {h.Frame:0} {(h.IsVisibleInTree() ? "shown" : "hidden")}");
        if (_frame % 140 == 0 && Args.Contains("--netdescribe")) foreach (var m in Modules) GD.Print($"[mine] {m.Number}: {m.Describe()} | {Messages.Text}");   // a room as this machine has it
        LooseLog(); if (_frame % 350 == 0 && Args.Contains("--netloose")) GD.Print($"[netloose] own view: carried {AnnexHeldView.JoinerCarried} ticks, on the shoulder {AnnexHeldView.JoinerPerched} ticks");
        AnnexRoomSync.DropLocal();
        AnnexUvLamp.Tick(this); foreach (var m in Rooms) m.JoinerTick(1 / 70f);
        AnnexHeldView.JoinerViews(this);
        ShotsTick();   // test hook: a joiner's own view of a room
        if (!Visible && InGrid) Visible = true;
    }

    static string PhysCensus(Node root)
    {
        int bodies = 0, boxes = 0, tri = 0, triFaces = 0, other = 0; var uniq = new HashSet<Shape3D>();
        void W(Node n) { if (n is StaticBody3D) bodies++; if (n is CollisionShape3D cs && cs.Shape != null) { if (cs.Shape is BoxShape3D) boxes++; else if (cs.Shape is ConcavePolygonShape3D cp) { tri++; if (uniq.Add(cp)) triFaces += cp.Data.Length / 3; } else other++; } foreach (var c in n.GetChildren()) W(c); }
        W(root);
        var top = new Dictionary<string, int>();
        void W2(Node n, string mod) { if (n.Name.ToString().StartsWith("SCP-")) mod = n.Name; if (n is CollisionShape3D cs && cs.Shape is ConcavePolygonShape3D cp) { var owner = (n.GetParent()?.GetParent()?.Name.ToString() ?? "?"); var k = mod + "/" + owner; top[k] = top.GetValueOrDefault(k) + cp.Data.Length / 3; } foreach (var c in n.GetChildren()) W2(c, mod); }
        W2(root, "");
        GD.Print("physcensus top: " + string.Join(", ", top.OrderByDescending(k => k.Value).Take(25).Select(k => $"{k.Key} {k.Value}")));
        // each unique shape once, under its first owner: what the physics engine actually cooks
        var seenU = new HashSet<Shape3D>(); var topU = new Dictionary<string, int>();
        void W3(Node n, string mod) { if (n.Name.ToString().StartsWith("SCP-")) mod = n.Name; if (n is CollisionShape3D cs && cs.Shape is ConcavePolygonShape3D cp && seenU.Add(cp)) { var k = mod + "/" + (n.GetParent()?.GetParent()?.Name.ToString() ?? "?") + "/" + (n.GetParent()?.Name.ToString() ?? "?"); topU[k] = topU.GetValueOrDefault(k) + cp.Data.Length / 3; } foreach (var c in n.GetChildren()) W3(c, mod); }
        W3(root, "");
        GD.Print("physcensus unique: " + string.Join(", ", topU.OrderByDescending(k => k.Value).Take(30).Select(k => $"{k.Key} {k.Value}")));
        return $"{bodies} static bodies, {boxes} box shapes, {tri} trimesh shapes ({uniq.Count} unique, {triFaces} faces), {other} other";
    }
    static int CountNodes(Node n) { int c = 1; foreach (var ch in n.GetChildren()) c += CountNodes(ch); return c; }

    bool UseItem(Inventory inv, ItemNode item)
    {
        if (PickClickable() is { TakesFirst: true, Take: { } first } && first(item)) return true;
        if (item.Data.TempName == "adoc")
        {
            Ui.ShowDocument(item.Data.Name, AnnexItems.DocText.TryGetValue(item.Data.Name, out var t) ? t : "(blank)");
            inv.SelectedItem = null;
            return true;
        }
        if (item.Data.TempName == ScpcbD.Player.StorageClip.Temp)
        {
            var filed = ScpcbD.Player.StorageClip.Sorted(item.Data);
            ScpcbD.Player.DocCollection.Update(inv, Facility.Items);   // the header's "SCP documents found" up to date
            if (filed.Count == 0) Messages.Show("The storage clipboard is empty. Combine documents with it to file them.", 70 * 5);
            else Ui.ShowBinder(filed);
            inv.SelectedItem = null;
            return true;
        }
        if (item.Data.TempName == "extinguisher") { AnnexExtinguisher.Spray(this, inv, item); return true; }
        if (item.Data.TempName == AnnexUvLamp.Temp && PickClickable()?.Take == null && Modules.All(m => m.Number != "030" || !m.PlayerInside)) { inv.SelectedItem = item; Messages.Show(item.Data.State == 0 ? "The lamp is on. Its light is violet, and most of it you can't see. Click to switch it off." : "The lamp is off. Click to switch it on.", 70 * 5); return true; }
        if (AnnexScp079.UseItem(this, item)) { inv.SelectedItem = null; return true; }
        if (AnnexIris105.UseItem(this, item)) { inv.SelectedItem = null; return true; }
        if (PickClickable()?.Take is { } take && take(item)) return true;
        // the room the player is standing in gets first say: otherwise a module earlier in the list that claims its own
        // item anywhere (042's kit, 043's record, 031's flamer...) swallows it before e.g. 044's breech can take it
        foreach (var m in Modules) if (m.PlayerInside && m.UseItem(item)) return true;
        foreach (var m in Modules) if (!m.PlayerInside && m.UseItem(item)) return true;
        return AnnexEffects.UseItem(this, inv, item);
    }

    public string Describe()
    {
        var here = Modules.Find(m => m.PlayerInside);
        return here == null ? (InGrid ? "-" : "annex corridor") : $"SCP-{here.Number} {here.Describe()}";
    }

    public override void _ExitTree()
    {
        if (Current == this) { Current = null; Inventory.ExtraUse = null; Facility.InAnnex = null; }
    }
}
