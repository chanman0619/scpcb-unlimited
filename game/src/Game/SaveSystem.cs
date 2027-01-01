using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;

namespace ScpcbD.Game;

/// <summary>
/// The save file (CB's SaveGame/LoadGame, Save.bb), as JSON in user://saves/&lt;name&gt;.json.
/// Loading regenerates the map from the seed and then lays the saved state over it, as CB's LoadGame
/// does over its rebuilt rooms: the player's fields, the items (matched by id, so the generated ones
/// keep their links from events), the doors, every event's states, SCP-173 and SCP-106, and the
/// explored map. Public value fields are snapshotted by reflection so new player/NPC fields are
/// picked up without touching this.
/// </summary>
public sealed class SaveData
{
    public int Version = 1;
    public string Name = "", Seed = "", Date = "", Room = "";
    /// <summary>The player's room (its index in the layout; -1 in older saves): far below a room's centre, as in
    /// Storage Area 6's tunnels, it can't be found again from the position alone.</summary>
    public int RoomIndex = -1;
    public int Difficulty;
    public bool Intro;
    /// <summary>The game was beaten in this run (user 2026-12-18): the load list offers NEW GAME+ instead of LOAD -
    /// a fresh facility one difficulty up (Chaos stays Chaos), the inventory carried over.</summary>
    public bool Cleared;
    /// <summary>How many New Game+ cycles this run is on (0: the first time through).</summary>
    public int NewGamePlus;
    public double PlayTime;

    /// <summary>"1h 05m 12s" / "12m 30s": the total time played, for the load list and the ending.</summary>
    public static string FormatPlayTime(double seconds)
    {
        var t = System.TimeSpan.FromSeconds(System.Math.Max(0, seconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m {t.Seconds:00}s" : $"{t.Minutes}m {t.Seconds:00}s";
    }
    public float[] Pos = new float[3];
    public float Yaw, Pitch;
    public Dictionary<string, string> Player = new(), Statics = new(), N173 = new(), N106 = new();
    public List<ItemSave> Items = new();
    public int[] Slots = System.Array.Empty<int>();
    public int Selected = -1;
    public List<DoorSave> Doors = new();
    /// <summary>Lever handles (x, y, z, pitch each), matched back by position (user 2026-12-19: "the levers in the 049
    /// tunnels do not keep their positions after reload"). Older saves have none: the map's defaults stay.</summary>
    public float[] Levers = System.Array.Empty<float>();
    public List<EventSave> Events = new();
    public List<NpcSaves.NpcSave> Npcs = new();
    public List<DecalSave> Decals = new();
    public int MapW, MapH;
    /// <summary>The map's layout options (-1: a save from before they were saved).</summary>
    public int Margin = -1;
    /// <summary>The population this game keeps up (Population.KeepAt); -1 in saves from before v0.27.1: the menu's setting.</summary>
    public int PopClassD = -1, PopGuards = -1, PopScientists = -1;
    public bool Hubs;
    /// <summary>The multi-zone generator's layout version (MapGenerator.LayoutVersion); 1 for saves from before it was saved.</summary>
    public int Layout = 1;
    public string MapFound = "";

    public sealed class ItemSave
    {
        public int Id;
        public string Template = "", TempName = "", Name = "";
        public float X, Y, Z, Yaw, State, State2, A;
        public int R, G, B, InvSlots;
        public bool Picked, Hidden, UseInvImg2;
        public int[] SecondInv = System.Array.Empty<int>();
    }

    /// <summary>A co-op save (the host's): continued from the lobby, not the load list.</summary>
    public bool IsCoop;
    /// <summary>A co-op save's other players (GameRoot.CoopSave).</summary>
    public List<CoopPlayer> Coop = new();

    public sealed class CoopPlayer
    {
        public string Name = "", DeathMsg = "";
        public float[] Pos = new float[3];
        public float Yaw;
        public Dictionary<string, string> Player = new();
        public int[] Slots = System.Array.Empty<int>();
        public bool Dead;
        /// <summary>Their layer of the S-NAV global map (user 2026-12-21: kept in co-op saves only).</summary>
        public string Nav = "";
        /// <summary>Their Steam account (user 2026-12-21: saves follow the account, not the name); 0 off Steam and in older saves.</summary>
        public ulong Steam;
        /// <summary>What the annex SCPs have done to them (AnnexAfflictions.Export; user 2026-12-21).</summary>
        public Dictionary<string, string> Annex = new();
    }

    public sealed class DoorSave
    {
        public bool Open, Locked, AutoClose, Gone;   // Gone: destroyed (DoorNode.Dissolve)
        public bool? Stuck;   // wrecked open (DoorNode.Wreck); null: a save from before that was kept
        public float Timer, TimerState;
    }

    /// <summary>A decal: its parent (path from the game root), local Blitz position and CB angles, and its
    /// UpdateDecals state.</summary>
    public sealed class DecalSave
    {
        public string Parent = "";
        public int Id;
        public bool Multiply;
        public float X, Y, Z, Pitch, Yaw, Roll, Size, MaxSize, SizeChange, Alpha, AlphaChange, Timer, Lifetime;
    }

    public sealed class EventSave
    {
        public string Name = "", Str = "";
        public int Room;
        public float State, State2, State3;
    }

    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = false };
    /// <summary>The released game keeps its own saves (user 2026-12-18: development saves must not carry into releases),
    /// as it keeps its own settings file.</summary>
    public static readonly string Dir = PickDir();

    /// <summary>The release's saves folder, first filled (once) from the old shared one, which held the v0.8/v0.9
    /// releases' saves - unless a development copy ever ran here (its settings.cfg: the release writes
    /// settings_release.cfg), whose saves must stay out.</summary>
    static string PickDir()
    {
        if (OS.HasFeature("editor")) return "user://saves";
        const string rel = "user://saves_release", old = "user://saves";
        try
        {
            if (!DirAccess.DirExistsAbsolute(rel) && DirAccess.DirExistsAbsolute(old) && !FileAccess.FileExists("user://settings.cfg"))
            {
                DirAccess.MakeDirRecursiveAbsolute(rel);
                using var d = DirAccess.Open(old);
                if (d != null)
                    foreach (var f in d.GetFiles())
                        if (f.EndsWith(".json")) DirAccess.CopyAbsolute($"{old}/{f}", $"{rel}/{f}");
            }
        }
        catch (System.Exception e) { GD.PushWarning($"saves: carrying old saves over failed: {e.Message}"); }
        return rel;
    }

    public static string PathFor(string name) => $"{Dir}/{Sanitize(name)}.json";

    /// <summary>CB strips : . / \ &lt; &gt; | ? " * from the save name and keeps 15 characters.</summary>
    public static string Sanitize(string name)
    {
        var s = new string(name.Where(c => !":./\\<>|?\"*".Contains(c)).ToArray()).Trim();
        if (s.Length > 15) s = s[..15];
        return s == "" ? "untitled" : s;
    }

    /// <summary>The save being written in the background, if any.</summary>
    static System.Threading.Tasks.Task _pending = System.Threading.Tasks.Task.CompletedTask;

    /// <summary>Waits for a background write to finish (before reading, listing or quitting).</summary>
    public static void Flush()
    {
        try { _pending.Wait(); }
        catch (System.AggregateException e) { GD.PrintErr($"save write failed: {e.InnerException?.Message}"); }
    }

    /// <summary>
    /// Serializes and writes on a worker thread (it took ~30 ms on the main one). This object is
    /// built fresh by SaveGame and never touched again, so the thread owns it. The file is written
    /// to a .tmp first and renamed, so a quit mid-write never leaves a half save.
    /// </summary>
    public void Write()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        string path = ProjectSettings.GlobalizePath(PathFor(Name));
        double a = sw.Elapsed.TotalMilliseconds;
        Flush();
        double b = sw.Elapsed.TotalMilliseconds;
        _pending = System.Threading.Tasks.Task.Run(() =>
        {
            string tmp = path + ".tmp";
            System.IO.File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            System.IO.File.Move(tmp, path, true);
        });
        if (ScpcbD.Core.CmdArgs.All.Contains("--savetiming")) GD.Print($"write timing: dir {a:0.0} flush {b - a:0.0} start {sw.Elapsed.TotalMilliseconds - b:0.0} ms");
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static SaveData? FromJson(string s) { try { return JsonSerializer.Deserialize<SaveData>(s, Json); } catch (JsonException) { return null; } }

    public static SaveData? Read(string path)
    {
        Flush();
        if (!FileAccess.FileExists(path)) return null;
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try { return JsonSerializer.Deserialize<SaveData>(f.GetAsText(), Json); }
        catch (JsonException) { return null; }
    }

    /// <summary>Every save in user://saves, newest first.</summary>
    public static List<(string path, SaveData data)> List()
    {
        var list = new List<(string, SaveData)>();
        using var d = DirAccess.Open(Dir);
        if (d == null) return list;
        foreach (var file in d.GetFiles())
            if (file.EndsWith(".json") && Read($"{Dir}/{file}") is { } s) list.Add(($"{Dir}/{file}", s));
        return list.OrderByDescending(x => x.Item2.Date).ToList();
    }

    public static void Delete(string name) { Flush(); DirAccess.RemoveAbsolute(PathFor(name)); }

    // ---------------------------------------------------------------- reflection snapshots

    static bool Plain(System.Type t) => t == typeof(float) || t == typeof(int) || t == typeof(bool) || t == typeof(string) || t == typeof(double);

    public static Dictionary<string, string> Snap(object? target, System.Type type, bool statics, ICollection<string>? skip = null)
    {
        var d = new Dictionary<string, string>();
        var flags = BindingFlags.Public | (statics ? BindingFlags.Static : BindingFlags.Instance);
        foreach (var f in type.GetFields(flags))
        {
            if (skip?.Contains(f.Name) == true || f.IsLiteral) continue;
            if (Plain(f.FieldType) && !f.IsInitOnly)
                d[f.Name] = System.Convert.ToString(f.GetValue(target), CultureInfo.InvariantCulture) ?? "";
            else if (f.FieldType == typeof(float[]) && f.GetValue(target) is float[] arr)
                d[f.Name] = string.Join(";", arr.Select(v => v.ToString(CultureInfo.InvariantCulture)));
        }
        return d;
    }

    public static void Apply(object? target, System.Type type, bool statics, Dictionary<string, string> values)
    {
        var flags = BindingFlags.Public | (statics ? BindingFlags.Static : BindingFlags.Instance);
        foreach (var f in type.GetFields(flags))
        {
            if (!values.TryGetValue(f.Name, out var v) || f.IsLiteral) continue;
            if (Plain(f.FieldType) && !f.IsInitOnly)
                f.SetValue(target, System.Convert.ChangeType(v, f.FieldType, CultureInfo.InvariantCulture));
            else if (f.FieldType == typeof(float[]) && f.GetValue(target) is float[] arr)
            {
                var parts = v.Split(';', System.StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < arr.Length && i < parts.Length; i++) arr[i] = float.Parse(parts[i], CultureInfo.InvariantCulture);
            }
        }
    }
}
