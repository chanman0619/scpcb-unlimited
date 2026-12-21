using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Player;

/// <summary>
/// The radio transceiver (DrawGUI's "radio"/"18vradio"/"fineradio"/"veryfineradio" block).
/// Channels: 1 user tracks (disabled, as with CB's default options), 2 the breach alarm loop,
/// 3 the on-site SCP radio, 4 the emergency channel (MTF chatter once they arrive), 5 staff
/// chatter (Franklin, SCP-035's pleas). The very fine radio beeps out the access code instead.
/// RadioState/RadioCHN are globals in CB, so the state is shared by every radio.
/// </summary>
public partial class Radio : Node
{
    public Inventory Inv = null!;
    public Facility Facility = null!;

    readonly float[] _state = new float[10];
    readonly bool[] _state3 = new bool[10], _state4 = new bool[10];
    readonly AudioStreamPlayer?[] _chn = new AudioStreamPlayer?[10];
    int _keyHit = -1;
    static readonly System.Random Rng = new();
    static int Rand(int a, int b) => Rng.Next(a, b + 1);

    /// <summary>For the HUD: the radio being shown, its scrolling text and channel digit.</summary>
    public ItemNode? Shown { get; private set; }
    public string Text { get; private set; } = "";
    public string Digit { get; private set; } = "";

    /// <summary>SCP-084's tower channel (key 6), offered by its annex module while it is built: the next clip to play
    /// (null = only the static bed) and the scrolling text. Cleared per game by Annex.ResetHooks.</summary>
    public static System.Func<string?>? TowerClip;
    public static string TowerText = "";
    public static string TowerBed = "";

    // ---- co-op: channel 7 is the team's (user 2026-12-20: "let the radio be used on channel 7 to talk to players over
    // long distances"). A working radio in hand on 7: the voice key talks over it, and anyone else with theirs up on 7
    // hears it wherever they are (Net/Voice.cs). Interference (the pocket dimension, SCP-895's coffin, electronics
    // trouble) drowns it in static as it does the other channels.
    public const int TeamChannel = 6;   // State2 is the key's index: key 7
    public static Radio? Current { get; private set; }
    public static bool TestTeam;        // tests: as if a radio on 7 were in hand
    bool _clear;
    /// <summary>The local player's radio is up on the team channel and can talk/hear.</summary>
    public static bool OnTeam => TestTeam || Current is { } r && IsInstanceValid(r) && r._clear && r.Shown is { } it
        && it.Data.State > 0 && (int)it.Data.State2 == TeamChannel && it.Data.TempName != "veryfineradio";
    static bool Coop => ScpcbD.Net.CoopNet.Active;

    public override void _Ready() => Current = this;
    public override void _ExitTree() { if (Current == this) Current = null; }

    public static bool IsRadio(string tn) => tn is "radio" or "18vradio" or "fineradio" or "veryfineradio";

    bool Playing(int i) => _chn[i] is { } p && IsInstanceValid(p) && (p.Playing || p.StreamPaused);

    void Play(int i, string file, float db = 0)
    {
        if (_chn[i] is { } old && IsInstanceValid(old)) old.QueueFree();
        var s = Sfx.Get(file);
        if (s == null) { _chn[i] = null; return; }
        var p = new AudioStreamPlayer { Stream = s, VolumeDb = db };
        AddChild(p);
        p.Finished += () => { if (_chn[i] == p) _chn[i] = null; p.QueueFree(); };
        p.Play();
        _chn[i] = p;
    }

    void Resume(int i) { if (_chn[i] is { } p && IsInstanceValid(p)) p.StreamPaused = false; }
    void Pause(int i) { if (_chn[i] is { } p && IsInstanceValid(p)) p.StreamPaused = true; }

    const string Static = "SFX\\Radio\\static.ogg";

    /// <summary>PlayMTFSound's radio half: MTF chatter on channel 4 of a working radio in hand.</summary>
    public void Relay(string file, bool isBeep)
    {
        var it = Inv.SelectedItem;
        if (it == null || it.Data.State2 != 3 || it.Data.State <= 0) return;
        if (it.Data.TempName is not ("radio" or "fineradio" or "18vradio")) return;
        if (!isBeep || !Playing(3)) Play(3, file);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (ScpcbD.Core.Menus.Shared && ScpcbD.Core.Menus.LocalOpen) return;
        if (e is InputEventKey { Pressed: true, Echo: false } k && (k.Keycode >= Key.Key1 && k.Keycode <= (TowerClip != null ? Key.Key6 : Key.Key5) || Coop && k.Keycode == Key.Key7))
            _keyHit = (int)(k.Keycode - Key.Key1);
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Radio");
        int key = _keyHit; _keyHit = -1;
        var it = Inv.SelectedItem;
        Shown = null;
        // SelectedItem = Null pauses every radio channel - and so does any other item in hand, or the inventory
        // open: only checking for null let a radio put away keep playing once another item was picked and used
        // (user report 2026-12-11)
        if (it == null || !IsRadio(it.Data.TempName) || Inv.InvOpen)
        {
            for (int i = 0; i < _chn.Length; i++) Pause(i);
            return;
        }
        Shown = it;
        var d = it.Data;
        if (d.State <= 100) d.State = Mathf.Max(0, d.State - 0.004f);

        if (_state[5] == 0)
        {
            Messages.Show(Coop ? "Use the numbered keys 1 through 5 to cycle between various channels. Channel 7 reaches your team."
                : "Use the numbered keys 1 through 5 to cycle between various channels.", 70 * 5);
            _state[5] = 1;
            _state[0] = -1;
        }
        Text = ""; Digit = "";
        _clear = false;
        if (d.State <= 0) return;
        if (!Coop && (int)d.State2 == TeamChannel) d.State2 = 4;   // a save from co-op, played alone

        string strtemp = "";
        if (Facility.PlayerRoom?.Template.Name == "pocketdimension" || WorldState.CoffinDistance < 4.0f || Electronics.Now > 0.5f)
        {
            Resume(5);
            if (!Playing(5)) Play(5, Static);
        }
        else
        {
            switch ((int)d.State2)
            {
                case 0: // user tracks (EnableUserTracks is off by default)
                    Resume(0);
                    strtemp = "        USER TRACK PLAYER - NOT ENABLED     ";
                    if (!Playing(0)) Play(0, Static);
                    break;
                case 1: // the breach alarm
                    Resume(1);
                    strtemp = "        WARNING - CONTAINMENT BREACH          ";
                    if (!Playing(1))
                    {
                        if (_state[1] >= 5) { Play(1, "SFX\\Radio\\RadioAlarm2.ogg"); _state[1] = 0; }
                        else { _state[1] += 1; Play(1, "SFX\\Radio\\RadioAlarm.ogg"); }
                    }
                    break;
                case 2: // the on-site radio: music between messages
                    Resume(2);
                    strtemp = "        SCP Foundation On-Site Radio          ";
                    if (!Playing(2))
                    {
                        _state[2] += 1;
                        if (_state[2] == 17) _state[2] = 1;
                        Play(2, _state[2] % 2 == 0 ? $"SFX\\Radio\\scpradio{(int)(_state[2] / 2)}.ogg" : "SFX\\Radio\\scpradio0.ogg");
                    }
                    break;
                case 3: // emergency channel
                    Resume(3);
                    strtemp = "             EMERGENCY CHANNEL - RESERVED FOR COMMUNICATION IN THE EVENT OF A CONTAINMENT BREACH         ";
                    if (!Playing(3)) Play(3, Static);
                    if (WorldState.MtfTimer > 0)
                    {
                        _state[3] += Mathf.Max(Rand(-10, 1), 0);
                        int n = (int)_state[3] switch { 40 => 0, 400 => 1, 800 => 2, 1200 => 3, 1600 => 4, 2000 => 5, 2400 => 6, _ => -1 };
                        if (n >= 0 && !_state3[n] && _state[3] == (n == 0 ? 40 : n * 400))
                        {
                            Play(3, $"SFX\\Character\\MTF\\Random{n + 1}.ogg");
                            _state[3] += 1;
                            _state3[n] = true;
                        }
                    }
                    break;
                case 4: // staff chatter over static
                    Resume(6);
                    if (!Playing(6)) Play(6, Static);
                    Resume(4);
                    if (!Playing(4))
                    {
                        if (!DoorNode.RemoteDoorOn && _state[8] == 0)
                        {
                            Play(4, "SFX\\radio\\Chatter3.ogg");
                            _state[8] = 1;
                        }
                        else
                        {
                            _state[4] += Mathf.Max(Rand(-10, 1), 0);
                            Chatter((int)_state[4]);
                        }
                    }
                    break;
                case TeamChannel:   // co-op: the team (Net/Voice.cs carries the talk)
                    _clear = true;
                    Resume(7);
                    if (!Playing(7)) Play(7, Static, -16);
                    strtemp = GameSettings.VoiceAlwaysOn ? "        CO-OP TEAM CHANNEL - OPEN MIC          "
                        : $"        CO-OP TEAM CHANNEL - HOLD {KeyBinds.Name(KeyBinds.Get("voice")).ToUpperInvariant()} TO TALK          ";
                    break;
                case 5:
                    if (TowerClip == null) { Resume(5); if (!Playing(5)) Play(5, Static); break; }
                    // SCP-084's tower: a static bed with a drifting carrier, the broadcasts over it
                    Resume(9); Resume(8);
                    if (!Playing(9)) Play(9, TowerBed != "" ? TowerBed : Static);
                    if (!Playing(8) && TowerClip() is { } clip) Play(8, clip);
                    strtemp = TowerText;
                    break;
            }
        }

        if (d.TempName == "veryfineradio")
        {
            // the "code channel": beeps out each digit of the access code
            Resume(0);
            if (!Playing(0)) Play(0, Static);
            _state[6] += 1;
            string code = Facility.Filler.AccessCode.ToString();
            int pos = (int)_state[8];
            int temp = pos < code.Length ? code[pos] - '0' : 0;
            if (_state[6] - 1 <= _state[7] * 50 && _state[6] > _state[7] * 50)
            {
                Sfx.Play2D(this, "SFX\\Radio\\buzz.ogg");
                _state[7] += 1;
                if (_state[7] >= temp)
                {
                    _state[7] = 0;
                    _state[6] = -100;
                    _state[8] += 1;
                    if (_state[8] == 4) { _state[8] = 0; _state[6] = -200; }
                }
            }
            var sb = new System.Text.StringBuilder();
            for (int i = 0, n = Rand(5, 30); i <= n; i++) sb.Append((char)Rand(33, 126));
            strtemp = sb.ToString();
            Digit = Rand(0, 9).ToString();
        }
        else
        {
            if (key >= 0)
            {
                if (d.State2 != key)
                {
                    Sfx.Play2D(this, "SFX\\Radio\\squelch.ogg");
                    Pause((int)d.State2);
                    if (d.State2 == 5) { Pause(8); Pause(9); }
                    if (d.State2 == TeamChannel) Pause(7);
                    if (d.State2 == 4) Pause(6);   // channel 4's static bed (it kept hissing under the next channel)
                }
                d.State2 = key;
                Resume(key == TeamChannel ? 7 : key);   // the team channel's static lives in slot 7
            }
            Digit = ((int)d.State2 + 1).ToString();
        }

        if (strtemp != "")
        {
            // Right(Left(strtemp, (MilliSecs/300) Mod Len), 10)
            int l = (int)(Time.GetTicksMsec() / 300 % (ulong)strtemp.Length);
            var left = strtemp[..l];
            Text = left.Length > 10 ? left[^10..] : left;
        }
    }

    void Chatter(int s)
    {
        void Once(int flag, string file) { if (!_state4[flag]) { Play(4, file); _state[4] += 1; _state4[flag] = true; } }
        switch (s)
        {
            case 10: if (!WorldState.Contained106) Once(0, "SFX\\radio\\OhGod.ogg"); break;
            case 100: Once(1, "SFX\\radio\\Chatter2.ogg"); break;
            case 158:
                if (WorldState.MtfTimer == 0 && !_state4[2])
                {
                    Play(4, "SFX\\radio\\franklin1.ogg");
                    _state[4] += 1;
                    _state[2] = 1; // CB sets RadioState(2), not RadioState4(2), so this line can repeat
                }
                break;
            case 200: Once(3, "SFX\\radio\\Chatter4.ogg"); break;
            case 260: Once(4, "SFX\\SCP\\035\\RadioHelp1.ogg"); break;
            case 300: Once(5, "SFX\\radio\\Chatter1.ogg"); break;
            case 350: Once(6, "SFX\\radio\\franklin2.ogg"); break;
            case 400: Once(7, "SFX\\SCP\\035\\RadioHelp2.ogg"); break;
            case 450: Once(8, "SFX\\radio\\franklin3.ogg"); break;
            case 600: Once(9, "SFX\\radio\\franklin4.ogg"); break;
        }
    }
}
