using System.Collections.Generic;
using System.Linq;

namespace ScpcbD.Core;

/// <summary>
/// Achievements.bb: 37 per-game achievements (kept in the save, like CB), their names and descriptions
/// from Data\achievementstrings.ini, and the queue of "Achievement Unlocked" pop-ups GiveAchievement
/// starts (AchievementPopups draws them).
/// </summary>
public static class Achievements
{
    public const int Max = 37;
    public const int A008 = 0, A012 = 1, A035 = 2, A049 = 3, A055 = 4, A079 = 5, A096 = 6, A106 = 7, A148 = 8, A205 = 9,
        A294 = 10, A372 = 11, A420 = 12, A427 = 13, A500 = 14, A513 = 15, A714 = 16, A789 = 17, A860 = 18, A895 = 19,
        A914 = 20, A939 = 21, A966 = 22, A970 = 23, A1025 = 24, A1048 = 25, A1123 = 26,
        Maynard = 27, Harp = 28, SNav = 29, Omni = 30, Console = 31, Tesla = 32, PD = 33, A1162 = 34, A1499 = 35, Keter = 36;

    public static readonly bool[] Unlocked = new bool[Max];
    public static int Count => Unlocked.Count(b => b);
    /// <summary>New unlocks waiting to slide in.</summary>
    public static readonly Queue<int> Pending = new();

    static (string name, string desc, string image)[]? _strings;
    public static (string name, string desc, string image) Info(int id)
    {
        if (_strings == null)
        {
            _strings = new (string, string, string)[Max];
            var path = GamePaths.Resolve(@"Data\achievementstrings.ini");
            var ini = System.IO.File.Exists(path) ? ScpcbD.Formats.IniFile.Load(path) : null;
            for (int i = 0; i < Max; i++)
            {
                var s = ini?[$"s{i}"];
                _strings[i] = (s?.Get("string1") ?? $"#{i}", s?.Get("AchvDesc") ?? "", s?.Get("image") ?? "");
            }
        }
        return _strings[id];
    }

    /// <summary>GiveAchievement: unlock once, with the pop-up.</summary>
    public static void Give(int id, bool showMessage = true)
    {
        if (id < 0 || id >= Max || Unlocked[id]) return;
        Unlocked[id] = true;
        if (showMessage) Pending.Enqueue(id);
    }

    public static void Reset() { System.Array.Clear(Unlocked); Pending.Clear(); }

    public static string Serialize() => new(Unlocked.Select(b => b ? '1' : '0').ToArray());
    public static void Deserialize(string s) { for (int i = 0; i < Max && i < s.Length; i++) Unlocked[i] = s[i] == '1'; }
}
