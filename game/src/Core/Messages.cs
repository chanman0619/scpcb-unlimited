namespace ScpcbD.Core;

/// <summary>CB's Msg / MsgTimer: one line of text at the bottom centre, fading as the timer runs out.</summary>
public static class Messages
{
    public static string Text { get; private set; } = "";
    /// <summary>Remaining ticks (70/s).</summary>
    public static float Timer { get; private set; }

    /// <summary>Co-op: a message raised while the code is about another player (Players.Focus) is theirs; it shows here only
    /// when the local player is beside them (within 5 m, the world-message range). Set to see what the others would get.</summary>
    public static System.Action<ScpcbD.Player.PlayerController, string, float>? ForOther;

    public static void Show(string text, float ticks)
    {
        if (!ScpcbD.Player.Players.FocusIsLocal && ScpcbD.Player.Players.Focus is { } other)
        {
            ForOther?.Invoke(other, text, ticks);
            var me = ScpcbD.Player.Players.Local;
            if (me == null || me.GlobalPosition.DistanceTo(other.GlobalPosition) > 5f) return;
        }
        Text = text;
        Timer = ticks;
    }

    public static void Tick(float fpsFactor = 1f)
    {
        if (Timer > 0) Timer = System.Math.Max(0, Timer - fpsFactor);
    }
}
