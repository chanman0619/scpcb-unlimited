using System.Linq;
using Godot;

namespace ScpcbD.Core;

/// <summary>
/// The options the menus change (CB keeps them in options.ini; here user://settings.cfg), and how the
/// next game starts (the main menu's New Game tab).
/// </summary>
public static class GameSettings
{
    /// <summary>The released game keeps its own settings file, so it starts on the defaults below even on a PC that
    /// also runs the development copy (user 2026-12-18). Saves are kept apart too (SaveSystem.Dir).</summary>
    static readonly string File = OS.HasFeature("editor") ? "user://settings.cfg" : "user://settings_release.cfg";
    public static float MouseSensitivity = 1f, MusicVolume = 0.5f, SoundVolume = 1f, MasterVolume = 1f;
    /// <summary>Co-op voice (user 2026-12-20): always on instead of push to talk; the microphone; other players' volume.</summary>
    public static bool VoiceAlwaysOn;
    public static string MicDevice = "Default";
    public static float VoiceVolume = 1f;
    /// <summary>Silence everything while the game's window isn't focused (AUDIO page).</summary>
    public static bool MuteUnfocused;
    public static bool InvertMouse, IntroEnabled = true;
    /// <summary>Gamepad options (OPTIONS > GAMEPAD; src/Core/Gamepad.cs).</summary>
    public static bool PadEnabled = true, PadInvertY, PadSprintToggle = true;
    public static float PadLookSens = 1f, PadCursorSpeed = 1f, PadDeadzone = 0.18f;
    /// <summary>Ask GitHub for a newer release when the main menu opens (GENERAL page; Core/Updater).</summary>
    public static bool CheckUpdates = true;

    /// <summary>Set by the main menu's START: the game to generate when the scene reloads.</summary>
    public static bool Launch;
    /// <summary>Set by QUIT TO MENU: the reloaded scene shows the main menu even when the game was launched with
    /// test arguments (it reloaded straight back into the same seed; user report 2026-12-11).</summary>
    public static bool BackToMenu;
    public static string LaunchSeed = "", LaunchName = "untitled";
    /// <summary>Load Game: the save file to restore (empty for a new game).</summary>
    public static string LaunchLoad = "";
    /// <summary>NEW GAME+: the cleared save whose inventory the new run starts with ("" none).</summary>
    public static string LaunchNgPlus = "";
    public static int LaunchDifficulty; // 0 Safe, 1 Euclid, 2 Keter
    /// <summary>New game, advanced: how many of each the facility's population starts with (user
    /// request 2026-12-09). Kept between games; 0..30 each.</summary>
    public static int PopClassD = 8, PopGuards = 6, PopScientists = 8;
    /// <summary>The co-op lobby's INTRO box (user 2026-12-21): the game starts with the cell block and the escort, every
    /// player in a cell of their own. Off by default.</summary>
    public static bool CoopIntro;
    /// <summary>"Do not show again" on the co-op beta notice (user 2026-12-21).</summary>
    public static bool CoopBetaHide;
    /// <summary>Co-op: how the player looks to the others (the lobby's CHARACTER customizer; CoopLook).</summary>
    public static string CoopLook = "";
    /// <summary>Co-op is offered (the CO-OP menu, the voice options, the chat and voice keys): in every build since v0.18,
    /// as a beta. v0.17 shipped without it (user 2026-12-21: "we will not include coop in this update").</summary>
    public static readonly bool CoopOn = true;   // v0.18: offered to everyone, as a beta (user 2026-12-21)
    public const int PopMax = 50;   // (30 until v0.32.3; 99 was tried in a stress test, user 2027-01-01: "keep it at 50 for now")

    // ---------------------------------------------------------------- video (user 2026-12-16: "put video settings in the option menu")

    /// <summary>0 windowed, 1 borderless fullscreen, 2 exclusive fullscreen.</summary>
    public static int DisplayMode;
    public static readonly string[] DisplayModeNames = { "Windowed", "Borderless", "Fullscreen" };
    /// <summary>Window size when windowed (index into <see cref="Resolutions"/>).</summary>
    public static int ResolutionIndex;
    public static readonly Vector2I[] Resolutions = { new(1280, 720), new(1366, 768), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3840, 2160) };
    public static bool VSync = true;
    /// <summary>Frame cap (index into <see cref="FpsCaps"/>; 0 = none).</summary>
    public static int FpsCapIndex;
    public static readonly int[] FpsCaps = { 0, 30, 60, 120, 144, 240 };
    /// <summary>0 off, 1 FXAA, 2 MSAA 2x, 3 MSAA 4x.</summary>
    public static int AntiAlias;
    public static readonly string[] AntiAliasNames = { "Off", "FXAA", "MSAA 2x", "MSAA 4x" };
    /// <summary>Screen brightness, 0.5 .. 1.5 (1 = as CB looks).</summary>
    public static float Brightness = 1f;
    /// <summary>Vertical field of view in degrees, 60 .. 100 (CB's camera is 74).</summary>
    public static float Fov = 74f;
    /// <summary>Size of the status HUD (blink and stamina meters, debuff icons), 0.5 .. 2 (1 = CB's size).</summary>
    public static float HudScale = 1f;

    static GameSettings() { SetupBuses(); Load(); }

    /// <summary>The window size list trimmed to what fits the screen the window is on.</summary>
    public static int MaxResolutionIndex()
    {
        var screen = DisplayServer.ScreenGetSize(DisplayServer.WindowGetCurrentScreen());
        int max = 0;
        for (int i = 0; i < Resolutions.Length; i++) if (Resolutions[i].X <= screen.X && Resolutions[i].Y <= screen.Y) max = i;
        return max;
    }

    /// <summary>Window mode and size, VSync, frame cap, anti-aliasing. Brightness and FOV are read every frame by the
    /// atmosphere and the player's camera.</summary>
    public static void ApplyVideo()
    {
        if (DisplayServer.GetName() == "headless") return;
        // test runs (screenshots, benchmarks) keep the project's own 1280x720 window
        if (System.Array.Exists(CmdArgs.All, a => a.StartsWith("--screenshot") || a.StartsWith("--menushot"))) return;
        var want = DisplayMode switch { 1 => DisplayServer.WindowMode.Fullscreen, 2 => DisplayServer.WindowMode.ExclusiveFullscreen, _ => DisplayServer.WindowMode.Windowed };
        if (DisplayServer.WindowGetMode() != want) DisplayServer.WindowSetMode(want);
        if (want == DisplayServer.WindowMode.Windowed)
        {
            var size = Resolutions[Mathf.Clamp(ResolutionIndex, 0, MaxResolutionIndex())];
            if (DisplayServer.WindowGetSize() != size)
            {
                DisplayServer.WindowSetSize(size);
                int scr = DisplayServer.WindowGetCurrentScreen();
                DisplayServer.WindowSetPosition(DisplayServer.ScreenGetPosition(scr) + (DisplayServer.ScreenGetSize(scr) - size) / 2);
            }
        }
        DisplayServer.WindowSetVsyncMode(VSync && System.Array.IndexOf(CmdArgs.All, "--uncapped") < 0 ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = System.Array.IndexOf(CmdArgs.All, "--uncapped") >= 0 ? 0 : FpsCaps[Mathf.Clamp(FpsCapIndex, 0, FpsCaps.Length - 1)];
        if (Engine.GetMainLoop() is SceneTree tree)
        {
            var vp = tree.Root;
            vp.ScreenSpaceAA = AntiAlias == 1 ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
            vp.Msaa3D = AntiAlias switch { 2 => Viewport.Msaa.Msaa2X, 3 => Viewport.Msaa.Msaa4X, _ => Viewport.Msaa.Disabled };
        }
    }

    /// <summary>Brightness on a world environment (the atmosphere calls this each frame; cheap when unchanged).</summary>
    public static void ApplyBrightness(Godot.Environment env)
    {
        bool on = Mathf.Abs(Brightness - 1f) > 0.001f;
        if (env.AdjustmentEnabled != on) env.AdjustmentEnabled = on;
        if (on && Mathf.Abs(env.AdjustmentBrightness - Brightness) > 0.0001f) env.AdjustmentBrightness = Brightness;
    }

    /// <summary>Buses: "Master" (bus 0, the speakers: master volume, covered ears, focus) fed by "Sfx" (every sound
    /// effect) and "Music". Godot won't rename bus 0, so the old layout's "Out" never existed and every effect and the
    /// music all played on bus 0 - SCP-066's deafness and the credits' mute silenced the music too (user report
    /// 2026-12-18: "the end game theme did not play"). Players land on "Master" by default; RouteSfx moves them.</summary>
    static void SetupBuses()
    {
        if (AudioServer.GetBusIndex("Sfx") >= 0) return;
        while (AudioServer.BusCount > 1) AudioServer.RemoveBus(AudioServer.BusCount - 1);
        AudioServer.AddBus(1); AudioServer.SetBusName(1, "Sfx"); AudioServer.SetBusSend(1, "Master");
        AudioServer.AddBus(2); AudioServer.SetBusName(2, "Music"); AudioServer.SetBusSend(2, "Master");
        // everything meets on bus 0: several loud sounds at once went past full scale and were cut flat there, which is heard as
        // crackle (user 2026-12-25: "audio seems to be staticy")
        if (!CmdArgs.All.Contains("--nolimiter")) AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -0.5f, PreGainDb = 0, Release = 0.12f });
        if (CmdArgs.All.Contains("--audiopeak") && Engine.GetMainLoop() is SceneTree st) Meter(st);
    }

    /// <summary>Test (--audiopeak): each second's loudest level on every bus, and what was playing at the loudest moment.</summary>
    static void Meter(SceneTree st)
    {
        var top = new float[3]; string at = ""; ulong next = 0;
        st.ProcessFrame += () =>
        {
            for (int i = 0; i < 3 && i < AudioServer.BusCount; i++)
            {
                float p = Mathf.Max(AudioServer.GetBusPeakVolumeLeftDb(i, 0), AudioServer.GetBusPeakVolumeRightDb(i, 0));
                if (p <= top[i]) continue;
                top[i] = p;
                if (i == 1 && p > -3) at = string.Join(", ", st.Root.FindChildren("*", "AudioStreamPlayer*", true, false).Where(n => n is AudioStreamPlayer { Playing: true } or AudioStreamPlayer3D { Playing: true })
                    .Select(n => (n is AudioStreamPlayer a ? a.Stream : ((AudioStreamPlayer3D)n).Stream)?.ResourcePath is { Length: > 0 } r ? r.GetFile() : n.GetParent()?.Name.ToString()).Take(12));
            }
            if (Time.GetTicksMsec() < next) return;
            next = Time.GetTicksMsec() + 1000;
            GD.Print($"[peak] out {top[0]:0.0} sfx {top[1]:0.0} music {top[2]:0.0} dB {at}");
            at = ""; System.Array.Fill(top, -200);
        };
    }

    /// <summary>SceneTree.NodeAdded: any sound player left on the default "Master" bus goes to "Sfx" (meta "direct"
    /// keeps one on the speakers' bus).</summary>
    public static void RouteSfx(Node n)
    {
        switch (n)
        {
            case AudioStreamPlayer a when a.Bus == "Master" && !a.HasMeta(Sn.Of("direct")): a.Bus = "Sfx"; break;
            case AudioStreamPlayer3D a:
                a.AreaMask = 0;   // nothing here has audio areas: without this every playing sound asks the physics engine for one each tick
                if (a.Bus == "Master" && !a.HasMeta(Sn.Of("direct"))) a.Bus = "Sfx";
                break;
            case AudioStreamPlayer2D a when a.Bus == "Master" && !a.HasMeta(Sn.Of("direct")): a.Bus = "Sfx"; break;
        }
    }

    /// <summary>DeafPlayer: sound effects silenced (SCP-066's Ninth), music still plays.</summary>
    public static void SetDeaf(bool deaf) => AudioServer.SetBusMute(AudioServer.GetBusIndex("Sfx"), deaf || MuteEffects);
    /// <summary>Every sound effect off whatever else says (the credits; 2026-12-18): PlayerController sets the deafness
    /// every frame, so a mute of its own fought it and sounds cut in and out.</summary>
    public static bool MuteEffects;

    public static void Load()
    {
        var cfg = new ConfigFile();
        if (cfg.Load(File) != Error.Ok) { KeyBinds.Apply(); Apply(); return; }
        KeyBinds.Load(cfg);
        MouseSensitivity = (float)cfg.GetValue("controls", "mouse_sensitivity", 1f);
        InvertMouse = (bool)cfg.GetValue("controls", "invert_mouse", false);
        PadEnabled = (bool)cfg.GetValue("gamepad", "enabled", true);
        Gamepad.LoadBinds(cfg);
        PadInvertY = (bool)cfg.GetValue("gamepad", "invert_y", false);
        PadSprintToggle = (bool)cfg.GetValue("gamepad", "sprint_toggle", true);
        PadLookSens = Mathf.Clamp((float)cfg.GetValue("gamepad", "look_sensitivity", 1f), 0.25f, 3f);
        PadCursorSpeed = Mathf.Clamp((float)cfg.GetValue("gamepad", "cursor_speed", 1f), 0.25f, 3f);
        PadDeadzone = Mathf.Clamp((float)cfg.GetValue("gamepad", "deadzone", 0.18f), 0.05f, 0.4f);
        MusicVolume = (float)cfg.GetValue("audio", "music_volume", 0.5f);
        SoundVolume = (float)cfg.GetValue("audio", "sound_volume", 1f);
        MasterVolume = (float)cfg.GetValue("audio", "master_volume", 1f);
        MuteUnfocused = (bool)cfg.GetValue("audio", "mute_unfocused", false);
        VoiceAlwaysOn = (bool)cfg.GetValue("audio", "voice_always_on", false);
        MicDevice = (string)cfg.GetValue("audio", "mic_device", "Default");
        VoiceVolume = (float)cfg.GetValue("audio", "voice_volume", 1f);
        IntroEnabled = (bool)cfg.GetValue("game", "intro_enabled", true);
        CoopIntro = (bool)cfg.GetValue("coop", "intro", false);
        CoopBetaHide = (bool)cfg.GetValue("coop", "hide_beta_notice", false);
        CoopLook = (string)cfg.GetValue("coop", "look", "");
        CheckUpdates = (bool)cfg.GetValue("game", "check_updates", true);
        PopClassD = Mathf.Clamp((int)cfg.GetValue("population", "class_d", 8), 0, PopMax);
        PopGuards = Mathf.Clamp((int)cfg.GetValue("population", "guards", 6), 0, PopMax);
        PopScientists = Mathf.Clamp((int)cfg.GetValue("population", "scientists", 8), 0, PopMax);
        DisplayMode = Mathf.Clamp((int)cfg.GetValue("video", "display_mode", 0), 0, 2);
        ResolutionIndex = Mathf.Clamp((int)cfg.GetValue("video", "resolution", 0), 0, Resolutions.Length - 1);
        VSync = (bool)cfg.GetValue("video", "vsync", true);
        FpsCapIndex = Mathf.Clamp((int)cfg.GetValue("video", "fps_cap", 0), 0, FpsCaps.Length - 1);
        AntiAlias = Mathf.Clamp((int)cfg.GetValue("video", "anti_alias", 0), 0, 3);
        Brightness = Mathf.Clamp((float)cfg.GetValue("video", "brightness", 1f), 0.5f, 1.5f);
        Fov = Mathf.Clamp((float)cfg.GetValue("video", "fov", 74f), 60f, 100f);
        HudScale = Mathf.Clamp((float)cfg.GetValue("video", "hud_scale", 1f), 0.5f, 2f);
        // --hudscale=X (screenshot tests), not saved unless the options are
        if (System.Array.Find(CmdArgs.All, a => a.StartsWith("--hudscale=")) is { } hs) HudScale = float.Parse(hs[11..], System.Globalization.CultureInfo.InvariantCulture);
        Apply();
        ApplyVideo();
    }

    public static void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("controls", "mouse_sensitivity", MouseSensitivity);
        cfg.SetValue("controls", "invert_mouse", InvertMouse);
        cfg.SetValue("gamepad", "enabled", PadEnabled);
        Gamepad.SaveBinds(cfg);
        cfg.SetValue("gamepad", "invert_y", PadInvertY);
        cfg.SetValue("gamepad", "sprint_toggle", PadSprintToggle);
        cfg.SetValue("gamepad", "look_sensitivity", PadLookSens);
        cfg.SetValue("gamepad", "cursor_speed", PadCursorSpeed);
        cfg.SetValue("gamepad", "deadzone", PadDeadzone);
        cfg.SetValue("audio", "music_volume", MusicVolume);
        cfg.SetValue("audio", "sound_volume", SoundVolume);
        cfg.SetValue("audio", "master_volume", MasterVolume);
        cfg.SetValue("audio", "mute_unfocused", MuteUnfocused);
        cfg.SetValue("audio", "voice_always_on", VoiceAlwaysOn);
        cfg.SetValue("audio", "mic_device", MicDevice);
        cfg.SetValue("audio", "voice_volume", VoiceVolume);
        cfg.SetValue("game", "intro_enabled", IntroEnabled);
        cfg.SetValue("coop", "intro", CoopIntro);
        cfg.SetValue("coop", "hide_beta_notice", CoopBetaHide);
        cfg.SetValue("coop", "look", CoopLook);
        cfg.SetValue("game", "check_updates", CheckUpdates);
        cfg.SetValue("population", "class_d", PopClassD);
        cfg.SetValue("population", "guards", PopGuards);
        cfg.SetValue("population", "scientists", PopScientists);
        cfg.SetValue("video", "display_mode", DisplayMode);
        cfg.SetValue("video", "resolution", ResolutionIndex);
        cfg.SetValue("video", "vsync", VSync);
        cfg.SetValue("video", "fps_cap", FpsCapIndex);
        cfg.SetValue("video", "anti_alias", AntiAlias);
        cfg.SetValue("video", "brightness", Brightness);
        cfg.SetValue("video", "fov", Fov);
        cfg.SetValue("video", "hud_scale", HudScale);
        KeyBinds.Save(cfg);
        cfg.Save(File);
        Apply();
    }

    /// <summary>Sound volume on the effects bus (the music player scales itself by MusicVolume).</summary>
    public static void Apply()
    {
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("Sfx"), Mathf.LinearToDb(Mathf.Max(SoundVolume, 0.0001f)));
        ScpcbD.Net.Voice.ApplyVolume();
        ApplyOut();
    }

    /// <summary>How far the player's hands over their ears have closed out the world (0 open .. 1 covered); see Ears.</summary>
    public static float EarMuffle;
    static bool _unfocused;

    /// <summary>The speakers' bus: master volume, times the ears (covered: nothing at all - user 2026-12-18 "have covering
    /// your ears block all in-game sound"), times the window's focus when MuteUnfocused.</summary>
    static void ApplyOut()
    {
        const int o = 0;   // "Master": the speakers
        float v = MasterVolume * (1 - EarMuffle) * (MuteUnfocused && _unfocused ? 0 : 1);
        AudioServer.SetBusVolumeDb(o, Mathf.LinearToDb(Mathf.Max(v, 0.0001f)));
    }

    /// <summary>Each tick: the ears closing over ~0.15 s or opening over ~0.3 s (no click), and the window's focus.</summary>
    public static void Ears(bool covered, float dt)
    {
        EarMuffle = Mathf.MoveToward(EarMuffle, covered ? 1 : 0, dt * (covered ? 7 : 3.5f));
        ApplyOut();
    }

    public static void SetFocused(bool focused) { _unfocused = !focused; ApplyOut(); }
}
