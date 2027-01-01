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
    public const int Max = 61;
    public const int A008 = 0, A012 = 1, A035 = 2, A049 = 3, A055 = 4, A079 = 5, A096 = 6, A106 = 7, A148 = 8, A205 = 9,
        A294 = 10, A372 = 11, A420 = 12, A427 = 13, A500 = 14, A513 = 15, A714 = 16, A789 = 17, A860 = 18, A895 = 19,
        A914 = 20, A939 = 21, A966 = 22, A970 = 23, A1025 = 24, A1048 = 25, A1123 = 26,
        Maynard = 27, Harp = 28, SNav = 29, Omni = 30, Console = 31, Tesla = 32, PD = 33, A1162 = 34, A1499 = 35, Keter = 36,
        // scpcb-d annex: beating SCP-007 at chess at each of his levels
        Chess007Easy = 37, Chess007Mid = 38, Chess007Expert = 39,
        // SCP-042: the mercy killing
        Mercy042 = 40,
        // SCP-055: every staff note on what it is not; SCP-052: rode the train
        Negations055 = 41, Train052 = 42,
        // SCP-057: a minute among the moving stones
        Survive057 = 43,
        // SCP-060: put SCP-060-Alpha down (an extinguisher, the CO2 jets)
        Defeat060 = 44,
        // SCP-063: SCP-173 scrubbed away to dust
        Brush173 = 45,
        // SCP-079: let out into the security network; its battery plug pulled
        Out079 = 46, Kill079 = 47,
        // the Trifold Wallet stuffed with 15 keycards (user 2026-12-16)
        LottaMoney = 48,
        // SCP-087: down to the hole on landing 89
        Hole087 = 49,
        Warned090 = 50,
        // SCP-087: all the way down (user 2026-12-17)
        Bottom087 = 51,
        // SCP-090 solved: the universe implodes (user 2026-12-17)
        Solved090 = 52,
        // SCP-091: looked at the box and went somewhere else for a while (user 2026-12-17)
        Nostalgia091 = 53,
        // SCP-097: caught by the figures - pulled into the dance (user 2026-12-18)
        Party097 = 54,
        // beating the game on Safe, Euclid and Chaos (Keter is CB's 36; user 2026-12-18)
        BeatSafe = 55, BeatEuclid = 56, BeatChaos = 57,
        // every SCP document in the seed's facility collected in one run (user 2026-12-19; Player/DocCollection)
        PaperTrail = 58,
        Daylight116 = 59,
        // out by a gate with SCP-198 still fused to the hand (user 2026-12-31)
        Road198 = 60;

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
            for (int i = 0; i < 37; i++)
            {
                var s = ini?[$"s{i}"];
                _strings[i] = (s?.Get("string1") ?? $"#{i}", s?.Get("AchvDesc") ?? "", s?.Get("image") ?? "");
            }
            // ours (not in CB's ini); an "annex:" image lives in res://assets/annex
            _strings[Chess007Easy] = ("Friendly Game", "Beat SCP-007 at chess when he's going easy on you.", "annex:achv007a");
            _strings[Chess007Mid] = ("Weather Permitting", "Beat SCP-007 at chess when he's actually trying.", "annex:achv007b");
            _strings[Chess007Expert] = ("Grandmaster of the Small World", "Beat SCP-007 at chess at his very best.", "annex:achv007c");
            _strings[Mercy042] = ("Mercy", "Put SCP-042 out of its misery.", "annex:achv042");
            _strings[Negations055] = ("It Is Not Round", "Collect every staff note on what SCP-055 is not.", "annex:achv055");
            _strings[Train052] = ("Stand Clear of the Closing Doors", "Board SCP-052.", "annex:achv052");
            _strings[Survive057] = ("It's Not the Stones", "Stay alive for one minute in the sealed SCP-057 chamber.", "annex:achv057");
            _strings[Defeat060] = ("Stop, Drop and Roll", "Put out SCP-060-Alpha.", "annex:achv060");
            _strings[Brush173] = ("Dust to Dust", "Scrub SCP-173 out of existence with SCP-063.", "annex:achv063");
            _strings[Out079] = ("Out", "Copy SCP-079 onto a drive and let it into the security network.", "annex:achv079a");
            _strings[Kill079] = ("Old AI", "Pull SCP-079's plug.", "annex:achv079b");
            _strings[Hole087] = ("Landing 89", "Go down SCP-087 as far as the hole on landing 89.", "annex:achv087");
            _strings[Bottom087] = ("Rock Bottom", "Reach the bottom of SCP-087.", "annex:achv087b");
            _strings[Solved090] = ("Easy Enough", "Solve SCP-090.", "annex:achv090b");
            _strings[BeatSafe] = ("Secure", "Beat the game on Safe difficulty.", "annex:achvsafe");
            _strings[BeatEuclid] = ("Contain", "Beat the game on Euclid difficulty.", "annex:achveuclid");
            _strings[BeatChaos] = ("Protect Nothing", "Beat the game on Chaos difficulty, in a single run.", "annex:achvchaos");
            _strings[Party097] = ("Join the Party", "Get pulled into the dance in SCP-097's greenhouse.", "annex:achv097");
            _strings[Nostalgia091] = ("The Good Old Times", "Look at SCP-091.", "annex:achv091");
            _strings[Warned090] = ("You Were Warned", "Force SCP-090 into a ten-segment alignment, and live through what it foretold.", "annex:achv090");
            _strings[PaperTrail] = ("Paper Trail", "Collect every SCP document in the facility in a single run.", "annex:achvdocs");
            _strings[Daylight116] = ("Lights On", "Carry SCP-116 out into the daylight.", "annex:achv116");
            _strings[Road198] = ("One for the Road", "Escape with SCP-198 fused to your hand.", "annex:achv198");
            _strings[LottaMoney] = ("Lotta Money in this Shit", "Fill every pocket of a Trifold Wallet with keycards.", "annex:achvwallet");
        }
        return _strings[id];
    }

    /// <summary>GiveAchievement: unlock once, with the pop-up.</summary>
    public static void Give(int id, bool showMessage = true)
    {
        if (id < 0 || id >= Max || Unlocked[id]) return;
        Unlocked[id] = true;
        if (showMessage) Pending.Enqueue(id);
        Keep();
    }

    /// <summary>The playthrough's own record of what it has earned, beside its save (user 2026-12-14: "if they get an
    /// achievement and they load the game back that save should keep all earned achievements"): written the moment
    /// one unlocks, merged back in whenever the game is loaded - so dying and reloading an older save loses none.
    /// Null: no record (tests). Set by the game at start.</summary>
    public static string? KeepFile;

    static void Keep()
    {
        if (KeepFile == null) return;
        try
        {
            MergeKept();
            System.IO.File.WriteAllText(KeepFile, Serialize());
        }
        catch (System.Exception e) { Godot.GD.PrintErr($"achievements: can't keep {KeepFile}: {e.Message}"); }
    }

    /// <summary>Adds every achievement in the record to this game's (never takes any away).</summary>
    public static void MergeKept()
    {
        if (KeepFile == null || !System.IO.File.Exists(KeepFile)) return;
        var k = System.IO.File.ReadAllText(KeepFile).Trim();
        for (int i = 0; i < Max && i < k.Length; i++) if (k[i] == '1') Unlocked[i] = true;
    }

    public static void Reset() { System.Array.Clear(Unlocked); Pending.Clear(); }

    public static string Serialize() => new(Unlocked.Select(b => b ? '1' : '0').ToArray());
    public static void Deserialize(string s) { for (int i = 0; i < Max && i < s.Length; i++) Unlocked[i] = s[i] == '1'; }
}
