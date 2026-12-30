using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.Net;

/// <summary>
/// Co-op voice (user 2026-12-20): push to talk on X, or always on (Audio options), in the lobby and in the game, plus
/// a microphone test that plays you back to yourself. One node under the root that outlives the menu and the game.
///
/// Out: the microphone (a muted "Mic" bus with a capture effect) is only open while it's needed - X held, always-on
/// in co-op, or the test. It's cut to 16 kHz mono and mu-law (G.711, 16 KB/s) in 40 ms pieces; the host passes them on.
/// Always on only sends when there's something to hear (a gate a little over the room's noise, held open half a second).
///
/// In: in the lobby, everyone in the lobby is heard plainly. In the game, a voice comes from the talker's body (full
/// within a few metres, gone at ~28 m); the dead are heard by the dead only, plainly. Lobby and game don't mix.
/// </summary>
public partial class Voice : Node
{
    const int Rate = 16000, Piece = 640;   // 40 ms
    const float MaxRange = 28f, Gate = 0.012f;
    public static Voice? I { get; private set; }

    public static Voice Ensure(SceneTree tree)
    {
        if (I != null && IsInstanceValid(I)) return I;
        I = new Voice { Name = "Voice", ProcessMode = ProcessModeEnum.Always };
        tree.Root.CallDeferred(Node.MethodName.AddChild, I);
        return I;
    }

    AudioStreamPlayer? _mic;
    AudioEffectCapture? _capture;
    bool _open;
    double _now, _tailUntil, _gateUntil, _resamplePos;
    readonly List<short> _out = new();
    int _sent;
    /// <summary>The microphone's level just now (0..1), for the test's meter.</summary>
    public float Level { get; private set; }
    /// <summary>Sending my voice right now.</summary>
    public bool Talking { get; private set; }
    /// <summary>The microphone test: what you say comes back to you (as the others would hear it).</summary>
    public bool MicTest { get => _micTest; set { _micTest = value; if (!value) _loop?.Stop(); } }
    bool _micTest;
    double _testKeep;
    /// <summary>The options page showing the test calls this each frame: leaving the page ends the test.</summary>
    public void KeepTest() => _testKeep = _now;

    /// <summary>The options' microphone button: its name, and the next one on a click.</summary>
    public static string MicName()
    {
        var n = AudioServer.GetInputDeviceList().Contains(GameSettings.MicDevice) ? GameSettings.MicDevice : "Default";
        return n == "Default" ? "WINDOWS DEFAULT" : n;
    }

    public static void NextMic()
    {
        var list = AudioServer.GetInputDeviceList();
        if (list.Length == 0) return;
        int i = System.Array.IndexOf(list, GameSettings.MicDevice);
        GameSettings.MicDevice = list[(i + 1) % list.Length];
        ApplyDevice();
        GD.Print($"[voice] microphone: {GameSettings.MicDevice}");
    }

    /// <summary>The level meter: green, then yellow near the top, red when it clips.</summary>
    public static Color LevelColor(float l) => l > 0.9f ? new Color(1, 0.3f, 0.25f) : l > 0.6f ? new Color(1, 0.9f, 0.3f) : new Color(0.4f, 1, 0.4f);
    AudioStreamPlayer? _loop;
    AudioStreamGeneratorPlayback? _loopPb;

    sealed class Talker
    {
        public AudioStreamPlayer3D? P3; public AudioStreamPlayer? Flat;
        public AudioStreamGeneratorPlayback? Pb3, PbFlat;
        public Node? Parent; public double Last; public int Got;
        public AudioStreamPlayer? Radio; public AudioStreamGeneratorPlayback? PbRadio; public double RadioLast = -9; public int RadioGot;
    }
    readonly Dictionary<int, Talker> _talkers = new();

    /// <summary>Someone (by slot) was heard in the last moment: for the talk markers.</summary>
    public bool Heard(int slot) => _talkers.TryGetValue(slot, out var t) && _now - t.Last < 0.35;

    public override void _Ready()
    {
        if (CmdArgs.All.Contains("--netradiotest")) ScpcbD.Player.Radio.TestTeam = true;   // test: as if a radio on 7 were in hand
        Buses();
        _mic = new AudioStreamPlayer { Name = "Mic", Stream = new AudioStreamMicrophone(), Bus = "Mic" };
        _mic.SetMeta(Sn.Of("direct"), true);
        AddChild(_mic);
        CoopNet.VoiceReceived += OnVoice;
        ApplyDevice();
    }

    public override void _ExitTree() => CoopNet.VoiceReceived -= OnVoice;

    /// <summary>"Mic" (recorded, never played) and "Voice" (other players, its own volume).</summary>
    void Buses()
    {
        int bus = AudioServer.GetBusIndex("Mic");
        if (bus < 0)
        {
            bus = AudioServer.BusCount;
            AudioServer.AddBus(bus);
            AudioServer.SetBusName(bus, "Mic");
            AudioServer.SetBusMute(bus, true);
            AudioServer.AddBusEffect(bus, new AudioEffectCapture { BufferLength = 0.5f });
        }
        _capture = AudioServer.GetBusEffect(bus, 0) as AudioEffectCapture;
        if (AudioServer.GetBusIndex("Voice") < 0)
        {
            int v = AudioServer.BusCount;
            AudioServer.AddBus(v); AudioServer.SetBusName(v, "Voice"); AudioServer.SetBusSend(v, "Master");
        }
        if (AudioServer.GetBusIndex("Radio") < 0)
        {
            // a voice over the radio: a narrow band, a little grit
            int r = AudioServer.BusCount;
            AudioServer.AddBus(r); AudioServer.SetBusName(r, "Radio"); AudioServer.SetBusSend(r, "Voice");
            AudioServer.AddBusEffect(r, new AudioEffectHighPassFilter { CutoffHz = 350 });
            AudioServer.AddBusEffect(r, new AudioEffectLowPassFilter { CutoffHz = 3000 });
            AudioServer.AddBusEffect(r, new AudioEffectDistortion { Mode = AudioEffectDistortion.ModeEnum.Overdrive, Drive = 0.35f, PostGain = -3 });
        }
        ApplyVolume();
    }

    public static void ApplyVolume()
    {
        int v = AudioServer.GetBusIndex("Voice");
        if (v >= 0) AudioServer.SetBusVolumeDb(v, Mathf.LinearToDb(Mathf.Max(GameSettings.VoiceVolume, 0.0001f)));
    }

    /// <summary>The microphone the options picked ("Default" = Windows' own).</summary>
    public static void ApplyDevice()
    {
        var list = AudioServer.GetInputDeviceList();
        string want = list.Contains(GameSettings.MicDevice) ? GameSettings.MicDevice : "Default";
        if (AudioServer.InputDevice != want) AudioServer.InputDevice = want;
    }

    // ---------------------------------------------------------------- out

    bool PttHeld()
    {
        if (_testTone) return _testTalk;
        if (!Input.IsActionPressed(Sn.Of("voice"))) return false;
        // not while typing: in a text box (the lobby, the menus) or the game's chat
        var focus = GetViewport()?.GuiGetFocusOwner();
        if (focus is LineEdit or TextEdit) return false;
        return !ScpcbD.Game.CoopComms.Typing;
    }

    public override void _Process(double delta)
    {
        _now += delta;
        if (_micTest && _now - _testKeep > 0.5) MicTest = false;
        TestTick();
        bool coop = CoopNet.I != null && (CoopNet.IsHost || CoopNet.I.Me != null);
        bool ptt = coop && PttHeld();
        if (ptt) _tailUntil = _now + 0.15;   // a short tail so the last word isn't cut
        bool always = coop && GameSettings.VoiceAlwaysOn && !_testTone;
        bool wantOpen = (!_testTone || _micRate > 0) && (MicTest || always || ptt || _now < _tailUntil);
        if (wantOpen != _open)
        {
            _open = wantOpen;
            if (_open) { _capture?.ClearBuffer(); _mic?.Play(); _resamplePos = 0; _out.Clear(); _openSince = _now; _framesSinceOpen = 0; _silentWarned = false; }
            else { _mic?.Stop(); Level = 0; }
        }
        if (_testTone && _micRate <= 0 && (ptt || _now < _tailUntil)) TestTone();
        else if (_open) Capture();
        bool sendNow = coop && (ptt || _now < _tailUntil || always);
        while (_out.Count >= Piece)
        {
            // [flags][mu-law x 640]: flag 1 = over the radio's team channel (heard anywhere by radios on 7)
            var b = new byte[Piece + 1];
            b[0] = (byte)(MeInGame && ScpcbD.Player.Radio.OnTeam && Players.Local!.KillTimer >= 0 ? 1 : 0);
            float sum = 0;
            for (int i = 0; i < Piece; i++) { b[i + 1] = MuLaw(_out[i]); float s = _out[i] / 32768f; sum += s * s; }
            _out.RemoveRange(0, Piece);
            float rms = Mathf.Sqrt(sum / Piece);
            if (always && !ptt) { if (rms > Gate) _gateUntil = _now + 0.5; }
            bool send = sendNow && (!always || ptt || _now < _gateUntil);
            if (send) { CoopNet.I?.SendVoice(b); _sent++; }
            TalkLog(send, rms);
            Talking = send;
        }
        if (!sendNow) { TalkLog(false, 0); Talking = false; }
        if (_open && _now - _openSince > 1.5 && _framesSinceOpen == 0 && !_silentWarned)
        { _silentWarned = true; GD.Print($"[voice] the microphone is open but nothing is being recorded (device '{AudioServer.InputDevice}', mix rate {AudioServer.GetMixRate()})"); }
        if (!_open) Level = 0;
    }

    // the log for live tests: one line when my voice starts going out and one when it stops; one for each burst
    // heard from someone else, with why it isn't played when it isn't
    double _openSince, _talkFrom; int _framesSinceOpen, _talkPieces; float _talkPeak; bool _silentWarned, _talkLogged;
    readonly Dictionary<int, double> _heardAt = new();

    void TalkLog(bool sending, float rms)
    {
        if (sending)
        {
            if (!_talkLogged)
            {
                _talkLogged = true; _talkFrom = _now; _talkPieces = 0; _talkPeak = 0;
                GD.Print($"[voice] talking: sending ({(GameSettings.VoiceAlwaysOn ? "open mic" : "push to talk")}, mic '{AudioServer.InputDevice}', mix rate {AudioServer.GetMixRate()}, {(MeInGame ? "in the game" : "in the lobby")})");
            }
            _talkPieces++; _talkPeak = Mathf.Max(_talkPeak, rms);
        }
        else if (_talkLogged)
        {
            _talkLogged = false;
            GD.Print($"[voice] stopped talking: {_talkPieces} pieces sent in {_now - _talkFrom:0.0} s, loudest {_talkPeak:0.000}{(_talkPeak < 0.003 ? " (silence: is the right microphone picked?)" : "")}");
        }
    }

    /// <summary>The first piece of a burst from someone: what became of it.</summary>
    void HeardLog(int slot, string what)
    {
        bool burst = !_heardAt.TryGetValue(slot, out var at) || _now - at > 0.6;
        _heardAt[slot] = _now;
        if (burst) GD.Print($"[voice] {CoopNet.I?.NameOf(slot)} is talking: {what}");
    }

    void Capture()
    {
        if (_capture == null) return;
        int n = _capture.GetFramesAvailable();
        if (n <= 0) { Level *= 0.9f; return; }
        _framesSinceOpen += n;
        var buf = _capture.GetBuffer(n);
        if (MicTest) Loopback(buf);
        Scope(buf);
        double step = (_micRate > 0 ? _micRate : AudioServer.GetMixRate()) / Rate;
        float peak = 0;
        while (_resamplePos + step <= buf.Length)
        {
            // the last piece's leftover makes the start negative when the mix rate isn't a multiple of 16 kHz
            // (v0.18.3: 44.1 kHz output threw here every frame and no voice was ever sent)
            int a = Math.Max(0, (int)Math.Floor(_resamplePos)), e = Math.Clamp((int)(_resamplePos + step), a, buf.Length);
            float sum = 0; int c = 0;
            for (int i = a; i < e; i++) { sum += (buf[i].X + buf[i].Y) * 0.5f; c++; }
            float s = sum / Math.Max(1, c);
            peak = Mathf.Max(peak, Mathf.Abs(s));
            _out.Add((short)Mathf.Clamp(s * 32767f, -32768, 32767));
            _resamplePos += step;
        }
        _resamplePos -= buf.Length;
        Level = Mathf.Max(peak, Level * 0.85f);
    }

    /// <summary>The microphone test (user 2026-12-20: "route back to input audio"): the microphone itself, straight
    /// back to the speakers as recorded (not the cut-down copy sent to others), with as little delay as can be.</summary>
    void Loopback(Vector2[] buf)
    {
        if (_loop == null)
        {
            _loop = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = AudioServer.GetMixRate(), BufferLength = 0.12f }, Bus = "Master" };
            _loop.SetMeta(Sn.Of("direct"), true);
            AddChild(_loop);
        }
        if (!_loop.Playing) { _loop.Play(); _loopPb = (AudioStreamGeneratorPlayback)_loop.GetStreamPlayback(); }
        if (_loopPb == null) return;
        int room = _loopPb.GetFramesAvailable();
        if (room <= 0) return;
        _loopPb.PushBuffer(buf.Length <= room ? buf : buf[(buf.Length - room)..]);   // behind: drop the oldest, never fall further back
    }

    // ---------------------------------------------------------------- the test's monitor (an oscilloscope)

    const int WaveLen = 2048;   // ~43 ms at 48 kHz: a few cycles of a voice
    readonly float[] _wave = new float[WaveLen];
    int _waveAt;

    // --scopetest: a voice-like signal (a 140 Hz buzz with harmonics, swelling) through the monitor, for screenshots
    readonly bool _scopeTest = CmdArgs.All.Contains("--scopetest");
    double _fakeT;
    void FakeWave()
    {
        float rate = AudioServer.GetMixRate();
        for (int i = 0; i < 800; i++)
        {
            _fakeT += 1.0 / rate;
            double env = 0.35 + 0.25 * Math.Sin(_fakeT * 6);
            double s = Math.Sin(2 * Math.PI * 140 * _fakeT) + 0.5 * Math.Sin(2 * Math.PI * 280 * _fakeT + 1) + 0.3 * Math.Sin(2 * Math.PI * 420 * _fakeT + 2);
            _wave[_waveAt] = (float)(s * env * 0.4); _waveAt = (_waveAt + 1) % WaveLen;
        }
        Level = 0.3f;
    }

    void Scope(Vector2[] buf)
    {
        foreach (var f in buf) { _wave[_waveAt] = (f.X + f.Y) * 0.5f; _waveAt = (_waveAt + 1) % WaveLen; }
    }

    /// <summary>
    /// The microphone test's monitor, drawn by the options pages (user 2026-12-20: "some scp looking meter to see
    /// wavelength"): a green facility oscilloscope - graticule, scanlines, the live waveform with a glow, a peak readout.
    /// </summary>
    public static void DrawScope(CanvasItem c, Rect2 r, Font? font, float s)
    {
        var v = I;
        if (v != null && v._scopeTest) v.FakeWave();
        bool live = v != null && (v.MicTest && v._open || v._scopeTest);
        var green = new Color(0.35f, 1f, 0.5f);
        c.DrawRect(r, new Color(0.01f, 0.05f, 0.025f, 0.95f));
        // graticule: 10 x 4 divisions, the centre line brighter
        for (int i = 1; i < 10; i++) { float x = r.Position.X + r.Size.X * i / 10; c.DrawLine(new Vector2(x, r.Position.Y), new Vector2(x, r.End.Y), green with { A = 0.09f }, 1); }
        for (int i = 1; i < 4; i++) { float y = r.Position.Y + r.Size.Y * i / 4; c.DrawLine(new Vector2(r.Position.X, y), new Vector2(r.End.X, y), green with { A = i == 2 ? 0.22f : 0.09f }, 1); }
        // the trace
        float mid = r.Position.Y + r.Size.Y / 2, amp = r.Size.Y * 0.46f;
        int cols = Mathf.Max(2, (int)r.Size.X - 4);
        var pts = new Vector2[cols];
        float peak = 0;
        for (int i = 0; i < cols; i++)
        {
            float sample = 0;
            if (live)
            {
                int idx = (v!._waveAt + i * WaveLen / cols) % WaveLen;
                sample = v._wave[idx];
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }
            pts[i] = new Vector2(r.Position.X + 2 + i, mid - Mathf.Clamp(sample * 1.6f, -1, 1) * amp);
        }
        var trace = !live ? green with { A = 0.35f } : peak > 0.9f ? new Color(1f, 0.35f, 0.25f) : peak > 0.6f ? new Color(1f, 0.85f, 0.3f) : green;
        c.DrawPolyline(pts, trace with { A = trace.A * 0.25f }, 4 * s + 1, true);   // phosphor glow
        c.DrawPolyline(pts, trace, Mathf.Max(1, 1.4f * s), true);
        // scanlines
        for (float y = r.Position.Y + 1; y < r.End.Y; y += 3) c.DrawLine(new Vector2(r.Position.X, y), new Vector2(r.End.X, y), new Color(0, 0, 0, 0.18f), 1);
        c.DrawRect(r, green with { A = 0.7f }, false, 1);
        if (font == null) return;
        int fs = (int)(11 * s) + 4;
        c.DrawString(font, r.Position + new Vector2(5 * s, fs), "SCP-AUD // INPUT MONITOR", HorizontalAlignment.Left, -1, fs, green with { A = 0.8f });
        string right = !live ? "STANDBY" : v!.Level < 0.001f ? "-INF dB" : $"{Mathf.LinearToDb(v.Level):0} dB";
        float rw = font.GetStringSize(right, HorizontalAlignment.Left, -1, fs).X;
        c.DrawString(font, new Vector2(r.End.X - rw - 5 * s, r.Position.Y + fs), right, HorizontalAlignment.Left, -1, fs, live && v!.Level > 0.9f ? new Color(1f, 0.35f, 0.25f) : green with { A = 0.8f });
        if (live && v!.Level > 0.9f) c.DrawString(font, new Vector2(r.Position.X + 5 * s, r.End.Y - 5 * s), "CLIPPING: TOO LOUD", HorizontalAlignment.Left, -1, fs, new Color(1f, 0.35f, 0.25f));
    }

    static void Push(AudioStreamGeneratorPlayback? pb, byte[] b)
    {
        if (pb == null || pb.GetFramesAvailable() < b.Length) return;
        var frames = new Vector2[b.Length];
        for (int i = 0; i < b.Length; i++) { float s = MuLawDecode(b[i]) / 32768f; frames[i] = new Vector2(s, s); }
        pb.PushBuffer(frames);
    }

    // ---------------------------------------------------------------- in

    static bool MeInGame => Players.Local is { } l && IsInstanceValid(l) && l.IsInsideTree();

    void OnVoice(int slot, byte[] packet)
    {
        var net = CoopNet.I;
        if (net == null || slot == CoopNet.MySlot || packet.Length < 2) return;
        bool overRadio = (packet[0] & 1) != 0;
        var b = packet[1..];
        bool theyInGame = net.Members.FirstOrDefault(m => m.Slot == slot)?.InGame ?? false;
        bool flat;
        PlayerController? who = null;
        if (MeInGame)
        {
            if (!theyInGame) { HeardLog(slot, "not played (they're in the lobby, I'm in the game)"); return; }   // someone still in the lobby
            who = Players.All.FirstOrDefault(p => p.Slot == slot && IsInstanceValid(p));
            if (who == null) { HeardLog(slot, "not played (no body for them here)"); return; }
            var me = Players.Local;
            bool theyDead = who.KillTimer < 0, meDead = me != null && me.KillTimer < 0;
            if (overRadio && !theyDead && !meDead && ScpcbD.Player.Radio.OnTeam) RadioIn(slot, who, b);
            if (theyDead && !meDead) { HeardLog(slot, "not played (they're dead, I'm alive)"); return; }   // the dead talk among themselves
            flat = theyDead;
            if (!flat && me != null && who.GlobalPosition.DistanceTo(me.GlobalPosition) > MaxRange) { HeardLog(slot, $"not played (out of earshot, {who.GlobalPosition.DistanceTo(me.GlobalPosition):0} m{(overRadio ? "; the radio may carry it" : "")})"); return; }   // out of earshot (the radio may still carry it)
        }
        else
        {
            if (theyInGame) { HeardLog(slot, "not played (they're in the game, I'm in the lobby)"); return; }   // I'm in the lobby, they're playing
            flat = true;
        }
        HeardLog(slot, MeInGame ? (flat ? "playing (plain: the dead)" : $"playing at their body, {who!.GlobalPosition.DistanceTo(Players.Local!.GlobalPosition):0.0} m away, voice volume {GameSettings.VoiceVolume:0.00}") : $"playing (lobby), voice volume {GameSettings.VoiceVolume:0.00}");
        var v = Mark(slot);
        v.Got++;
        AudioStreamGeneratorPlayback? pb;
        if (flat)
        {
            if (v.Flat == null)
            {
                v.Flat = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = Rate, BufferLength = 0.5f }, Bus = "Voice" };
                v.Flat.SetMeta(Sn.Of("direct"), true);
                AddChild(v.Flat);
            }
            if (!v.Flat.Playing || v.PbFlat == null) { v.Flat.Play(); v.PbFlat = (AudioStreamGeneratorPlayback)v.Flat.GetStreamPlayback(); }
            pb = v.PbFlat;
        }
        else
        {
            if (v.P3 == null || !IsInstanceValid(v.P3) || v.Parent != who)
            {
                if (v.P3 != null && IsInstanceValid(v.P3)) v.P3.QueueFree();
                v.P3 = new AudioStreamPlayer3D
                {
                    Stream = new AudioStreamGenerator { MixRate = Rate, BufferLength = 0.5f },
                    Bus = "Voice", UnitSize = 4f, MaxDistance = MaxRange, VolumeDb = 2f,
                    AttenuationFilterCutoffHz = 6000, AttenuationFilterDb = -12, Position = new Vector3(0, 0.6f, 0),
                };
                v.P3.SetMeta(Sn.Of("direct"), true);
                who!.AddChild(v.P3);
                v.Parent = who; v.Pb3 = null;
            }
            if (!v.P3.Playing || v.Pb3 == null) { v.P3.Play(); v.Pb3 = (AudioStreamGeneratorPlayback)v.P3.GetStreamPlayback(); }
            pb = v.Pb3;
        }
        Push(pb, b);
        if (_testTone && v.Got % 25 == 1)
            GD.Print($"[voice] from {net.NameOf(slot)} ({(MeInGame ? flat ? "game, plain (dead)" : $"game, {who!.GlobalPosition.DistanceTo(Players.Local!.GlobalPosition):0.0} m away" : "lobby")}): {v.Got} pieces, playing {(flat ? v.Flat!.Playing : v.P3!.Playing)}");
    }

    Talker Mark(int slot)
    {
        if (!_talkers.TryGetValue(slot, out var v)) _talkers[slot] = v = new Talker();
        v.Last = _now;
        return v;
    }

    /// <summary>A teammate over the radio's team channel: plain (no distance), through the radio's filter, a squelch when
    /// a transmission begins. Not when they're close enough to hear anyway (it would echo).</summary>
    void RadioIn(int slot, PlayerController who, byte[] b)
    {
        var me = Players.Local!;
        if (who.GlobalPosition.DistanceTo(me.GlobalPosition) < 8f && !ScpcbD.Player.Radio.TestTeam) return;
        var v = Mark(slot);
        if (v.Radio == null)
        {
            v.Radio = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = Rate, BufferLength = 0.5f }, Bus = "Radio" };
            v.Radio.SetMeta(Sn.Of("direct"), true);
            AddChild(v.Radio);
        }
        if (_now - v.RadioLast > 0.5) ScpcbD.World.Sfx.Play2D(this, "SFX\\Radio\\squelch.ogg", 0.6f);   // a new transmission
        v.RadioLast = _now; v.RadioGot++;
        if (!v.Radio.Playing || v.PbRadio == null) { v.Radio.Play(); v.PbRadio = (AudioStreamGeneratorPlayback)v.Radio.GetStreamPlayback(); }
        Push(v.PbRadio, b);
        if (_testTone && v.RadioGot % 25 == 1) GD.Print($"[voice] radio from {CoopNet.I?.NameOf(slot)}: {v.RadioGot} pieces over channel 7, playing {v.Radio.Playing}");
    }

    // ---------------------------------------------------------------- G.711 mu-law

    static byte MuLaw(short pcm)
    {
        const int Bias = 0x84, Clip = 32635;
        int s = pcm, sign = (s >> 8) & 0x80;
        if (sign != 0) s = -s;
        if (s > Clip) s = Clip;
        s += Bias;
        int exp = 7;
        for (int mask = 0x4000; (s & mask) == 0 && exp > 0; mask >>= 1) exp--;
        int man = (s >> (exp + 3)) & 0x0F;
        return (byte)~(sign | (exp << 4) | man);
    }

    static short MuLawDecode(byte u)
    {
        u = (byte)~u;
        int sign = u & 0x80, exp = (u >> 4) & 7, man = u & 0x0F;
        int s = (((man << 3) + 0x84) << exp) - 0x84;
        return (short)(sign != 0 ? -s : s);
    }

    // ---------------------------------------------------------------- tests

    // --netvoicetest: a tone instead of the microphone, each player in turn, once in the lobby (when 2 are there) and
    // once in the game (when 2 are in it). --netchattest: a chat line from each in both places.
    readonly bool _testTone = CmdArgs.All.Contains("--netvoicetest");
    // --netmicrate=N (with --netvoicetest): the real microphone instead of the tone, resampled as if the mix rate were N
    readonly float _micRate = CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netmicrate=")) is { } mr ? float.Parse(mr[13..], System.Globalization.CultureInfo.InvariantCulture) : 0;
    bool _testTalk, _ctx, _ctxSet;
    double _t0 = -1, _tonePhase;
    bool _chatSent;

    void TestTick()
    {
        if (!_testTone && !CmdArgs.All.Contains("--netchattest")) return;
        var net = CoopNet.I;
        if (net == null) return;
        bool inGame = MeInGame;
        if (!_ctxSet || inGame != _ctx) { _ctx = inGame; _ctxSet = true; _t0 = -1; _chatSent = false; _testTalk = false; }
        if (_t0 < 0)
        {
            bool ready = inGame ? Players.All.Count >= 2 : net.Members.Count >= 2 && net.Members.All(m => !m.InGame) && !net.Started;
            if (!ready) return;
            _t0 = _now;
        }
        double t = _now - _t0;
        if (CmdArgs.All.Contains("--netchattest") && !_chatSent && t > 1 + CoopNet.MySlot)
        {
            _chatSent = true;
            net.SendChat($"hello from {CoopNet.MyName} in the {(inGame ? "game" : "lobby")}, a long line to check that wrapping works");
        }
        if (!_testTone) return;
        bool was = _testTalk;
        _testTalk = t > 2 + CoopNet.MySlot * 3 && t < 4 + CoopNet.MySlot * 3;
        if (was && !_testTalk) GD.Print($"[voice] test talk done ({(inGame ? "game" : "lobby")}): {_sent} pieces sent so far");
    }

    void TestTone()
    {
        int want = (int)(Rate * GetProcessDeltaTime());
        for (int i = 0; i < want; i++)
        {
            _tonePhase += 2 * Math.PI * (330 + 110 * CoopNet.MySlot) / Rate;
            _out.Add((short)(Math.Sin(_tonePhase) * 9000));
        }
    }
}
