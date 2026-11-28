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
    public int Difficulty;
    public bool Intro;
    public double PlayTime;
    public float[] Pos = new float[3];
    public float Yaw, Pitch;
    public Dictionary<string, string> Player = new(), Statics = new(), N173 = new(), N106 = new();
    public List<ItemSave> Items = new();
    public int[] Slots = System.Array.Empty<int>();
    public int Selected = -1;
    public List<DoorSave> Doors = new();
    public List<EventSave> Events = new();
    public List<NpcSaves.NpcSave> Npcs = new();
    public int MapW, MapH;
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

    public sealed class DoorSave
    {
        public bool Open, Locked, AutoClose;
        public float Timer, TimerState;
    }

    public sealed class EventSave
    {
        public string Name = "", Str = "";
        public int Room;
        public float State, State2, State3;
    }

    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = false };
    public const string Dir = "user://saves";

    public static string PathFor(string name) => $"{Dir}/{Sanitize(name)}.json";

    /// <summary>CB strips : . / \ &lt; &gt; | ? " * from the save name and keeps 15 characters.</summary>
    public static string Sanitize(string name)
    {
        var s = new string(name.Where(c => !":./\\<>|?\"*".Contains(c)).ToArray()).Trim();
        if (s.Length > 15) s = s[..15];
        return s == "" ? "untitled" : s;
    }

    public void Write()
    {
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        using var f = FileAccess.Open(PathFor(Name), FileAccess.ModeFlags.Write);
        f?.StoreString(JsonSerializer.Serialize(this, Json));
    }

    public static SaveData? Read(string path)
    {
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

    public static void Delete(string name) => DirAccess.RemoveAbsolute(PathFor(name));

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
