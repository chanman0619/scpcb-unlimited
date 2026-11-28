namespace ScpcbD.Core;

/// <summary>
/// SelectedDifficulty (Difficulty.bb): Safe = not aggressive, EASY; Euclid = not aggressive, NORMAL;
/// Keter = aggressive, HARD. aggressiveNPCs raises event odds and NPC persistence; otherFactors sets
/// the blink rate, NPC speeds (NPCSpeedChange), SCP-106's teleport delay, SCP-049's teleports and
/// SCP-914's keycard odds.
/// </summary>
public static class Difficulty
{
    public const int Easy = 0, Normal = 1, Hard = 2;
    public static int Level => System.Math.Clamp(GameSettings.LaunchDifficulty, 0, 2);
    /// <summary>SelectedDifficulty\aggressiveNPCs as 0/1.</summary>
    public static int Aggressive => Level == 2 ? 1 : 0;
    /// <summary>SelectedDifficulty\otherFactors: EASY 0, NORMAL 1, HARD 2.</summary>
    public static int Other => Level;
    /// <summary>NPCSpeedChange: SCP-173, 106, 096, 049, 939 and MTF are 10% faster on NORMAL, 20% on HARD.</summary>
    public static float SpeedMult => Other switch { Normal => 1.1f, Hard => 1.2f, _ => 1f };
}
