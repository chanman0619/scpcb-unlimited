using Godot;

namespace ScpcbD.Core;

/// <summary>
/// The options the menus change (CB keeps them in options.ini; here user://settings.cfg), and how the
/// next game starts (the main menu's New Game tab).
/// </summary>
public static class GameSettings
{
    const string File = "user://settings.cfg";
    public static float MouseSensitivity = 1f, MusicVolume = 0.5f, SoundVolume = 1f;
    public static bool InvertMouse, IntroEnabled = true;

    /// <summary>Set by the main menu's START: the game to generate when the scene reloads.</summary>
    public static bool Launch;
    public static string LaunchSeed = "", LaunchName = "untitled";
    /// <summary>Load Game: the save file to restore (empty for a new game).</summary>
    public static string LaunchLoad = "";
    public static int LaunchDifficulty; // 0 Safe, 1 Euclid, 2 Keter

    static GameSettings() { SetupBuses(); Load(); }

    /// <summary>Buses: "Out" (the speakers) fed by "Master" (every sound effect, the default bus every
    /// player uses) and "Music". SCP-066's deafness mutes "Master" only, so music still plays.</summary>
    static void SetupBuses()
    {
        if (AudioServer.GetBusIndex("Out") >= 0) return;
        AudioServer.SetBusName(0, "Out");
        AudioServer.AddBus(1); AudioServer.SetBusName(1, "Master"); AudioServer.SetBusSend(1, "Out");
        AudioServer.AddBus(2); AudioServer.SetBusName(2, "Music"); AudioServer.SetBusSend(2, "Out");
    }

    /// <summary>DeafPlayer: sound effects silenced (SCP-066's Ninth).</summary>
    public static void SetDeaf(bool deaf) => AudioServer.SetBusMute(AudioServer.GetBusIndex("Master"), deaf);

    public static void Load()
    {
        var cfg = new ConfigFile();
        if (cfg.Load(File) != Error.Ok) { Apply(); return; }
        MouseSensitivity = (float)cfg.GetValue("controls", "mouse_sensitivity", 1f);
        InvertMouse = (bool)cfg.GetValue("controls", "invert_mouse", false);
        MusicVolume = (float)cfg.GetValue("audio", "music_volume", 0.5f);
        SoundVolume = (float)cfg.GetValue("audio", "sound_volume", 1f);
        IntroEnabled = (bool)cfg.GetValue("game", "intro_enabled", true);
        Apply();
    }

    public static void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("controls", "mouse_sensitivity", MouseSensitivity);
        cfg.SetValue("controls", "invert_mouse", InvertMouse);
        cfg.SetValue("audio", "music_volume", MusicVolume);
        cfg.SetValue("audio", "sound_volume", SoundVolume);
        cfg.SetValue("game", "intro_enabled", IntroEnabled);
        cfg.Save(File);
        Apply();
    }

    /// <summary>Sound volume on the effects bus (the music player scales itself by MusicVolume).</summary>
    public static void Apply() => AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Master"), Mathf.LinearToDb(Mathf.Max(SoundVolume, 0.0001f)));
}
