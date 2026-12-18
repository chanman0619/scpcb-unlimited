namespace ScpcbD.Core;

/// <summary>
/// SelectedDifficulty (Difficulty.bb): Safe = not aggressive, EASY; Euclid = not aggressive, NORMAL;
/// Keter = aggressive, HARD. aggressiveNPCs raises event odds and NPC persistence; otherFactors sets
/// the blink rate, NPC speeds (NPCSpeedChange), SCP-106's teleport delay, SCP-049's teleports and
/// SCP-914's keycard odds.
/// Chaos (3, user 2026-12-18): Keter's rules (aggressive, HARD) and a bit more - Aggro 1.3 scales the aggressive
/// odds and timers, SCPs move 30% faster instead of 20% - every hostile SCP let out at the start, and no saves at all:
/// one run, quitting or dying ends it.
/// </summary>
public static class Difficulty
{
    public const int Easy = 0, Normal = 1, Hard = 2;
    public const int Chaos = 3;
    /// <summary>0 Safe, 1 Euclid, 2 Keter, 3 Chaos.</summary>
    public static int Level => System.Math.Clamp(GameSettings.LaunchDifficulty, 0, 3);
    public static bool IsChaos => Level == Chaos;
    public static readonly string[] Names = { "Safe", "Euclid", "Keter", "Chaos" };
    public static string Name(int level) => Names[System.Math.Clamp(level, 0, 3)];
    /// <summary>How aggressive, as a scale: 0 Safe/Euclid, 1 Keter, 1.3 Chaos (where CB's aggressive term is a rate).</summary>
    public static float Aggro => Level switch { 3 => 1.3f, 2 => 1f, _ => 0f };
    /// <summary>SelectedDifficulty\aggressiveNPCs as 0/1.</summary>
    public static int Aggressive => Level >= 2 ? 1 : 0;
    /// <summary>SelectedDifficulty\otherFactors: EASY 0, NORMAL 1, HARD 2.</summary>
    public static int Other => System.Math.Min(Level, 2);
    /// <summary>NPCSpeedChange: SCP-173, 106, 096, 049, 939 and MTF are 10% faster on NORMAL, 20% on HARD.</summary>
    public static float SpeedMult => IsChaos ? 1.3f : Other switch { Normal => 1.1f, Hard => 1.2f, _ => 1f };
}
