namespace ScpcbD.Core;

/// <summary>CB globals that several systems read before the system that owns them is ported.</summary>
public static class WorldState
{
    /// <summary>MTFtimer: 0 until Nine-Tailed Fox arrives (UpdateMTF, not ported yet).</summary>
    public static float MtfTimer;
    /// <summary>Contained106: SCP-106 recontained by the femur breaker (room106).</summary>
    public static bool Contained106;
    /// <summary>CoffinDistance: distance to SCP-895's coffin (radio static near it). 100 when far.</summary>
    public static float CoffinDistance = 100;
    /// <summary>MTF_CameraCheckTimer: set once the "camera check" announcement has played.</summary>
    public static float MtfCameraCheckTimer;

    public static void Reset() { MtfTimer = 0; Contained106 = false; CoffinDistance = 100; MtfCameraCheckTimer = 0; }
}
