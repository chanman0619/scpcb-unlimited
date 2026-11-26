namespace ScpcbD.Core;

/// <summary>CB's Msg / MsgTimer: one line of text at the bottom centre, fading as the timer runs out.</summary>
public static class Messages
{
    public static string Text { get; private set; } = "";
    /// <summary>Remaining ticks (70/s).</summary>
    public static float Timer { get; private set; }

    public static void Show(string text, float ticks)
    {
        Text = text;
        Timer = ticks;
    }

    public static void Tick(float fpsFactor = 1f)
    {
        if (Timer > 0) Timer = System.Math.Max(0, Timer - fpsFactor);
    }
}
