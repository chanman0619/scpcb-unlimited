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
    /// <summary>SelectedEnding ("A1", "A2", "B1", "B2", "B3"; "" while playing) and EndingTimer.</summary>
    public static string SelectedEnding = "";
    /// <summary>The gate the player came up through ("A", "B", "C"...; "" while inside).</summary>
    public static string EscapeGate = "";
    /// <summary>A gate room's letter: its multi-zone letter, else A (gateaentrance) or B (exit1).</summary>
    public static string GateLetter(ScpcbD.Sim.Map.RoomInstance? r) =>
        r == null ? "" : r.Extra.TryGetValue("gate", out var g) && g is string s && s != "" ? s : r.Template.Name == "exit1" ? "B" : "A";
    public static float EndingTimer;
    /// <summary>ExplosionTimer: the Alpha Warheads going off (ending B2/A1). LightFlash whitens the screen.</summary>
    public static float ExplosionTimer, LightFlash;

    /// <summary>Lines added under the ending's summary (e.g. SCP-023's curse).</summary>
    public static readonly System.Collections.Generic.List<string> EndingNotes = new();
    public static void Reset() { EndingNotes.Clear(); MtfTimer = 0; Contained106 = false; CoffinDistance = 100; MtfCameraCheckTimer = 0; SelectedEnding = ""; EscapeGate = ""; EndingTimer = 0; ExplosionTimer = 0; LightFlash = 0; }
}
