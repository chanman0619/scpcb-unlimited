using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Game;

/// <summary>
/// CB's background audio:
///  - UpdateMusic: ShouldPlay picks a track (zone music by default; SCP-106's chase overrides it,
///    silence while it rises), the current track fades out over 250 ticks before switching and
///    eases in at 0.1 per tick to the options.ini music volume.
///  - The main loop's ambient stingers: 1 in 1500 per tick, a zone sound (1 in 3 a general one,
///    pre-breach ones in the 173 room) from a point within a unit of the camera; and the rare
///    SCP-079 broadcast with a light flicker.
///  - UpdateRooms' sound emitters: each rmesh soundemitter within range loops its room-ambience
///    track, fading linearly with distance (LoopSound2).
/// </summary>
public partial class AudioDirector : Node3D
{
    public PlayerController Player = null!;
    public Facility Facility = null!;
    public Npc106? Scp106;

    static readonly string[] Music =
    {
        "The Dread", "HeavyContainment", "EntranceZone", "PD", "079", "GateB1", "GateB2", "Room3Storage", "Room049", "8601",
        "106", "Menu", "8601Cancer", "Intro", "178", "PDTrench", "205", "GateA", "1499", "1499Danger", "049Chase",
        "..\\Ending\\MenuBreath", "914", "Ending", "Credits", "SaveMeFrom",
    };
    static readonly int[] AmbientAmount = { 8, 11, 12, 15, 5, 10 };

    public int ShouldPlay = 0;
    /// <summary>Music an event asks for this tick (CB events set ShouldPlay), or -1.</summary>
    public int EventMusic = -1;
    /// <summary>Set by the ending screen (Ending, Credits); wins over everything else.</summary>
    public static int ForcedMusic = -1;
    /// <summary>The next change of track cuts straight over instead of fading the old one out (the credits).</summary>
    public static bool SnapMusic;
    int _nowPlaying = -1;
    float _currVolume, _musicVolume = 0.5f;
    AudioStreamPlayer _music = null!;
    AudioStreamPlayer3D? _ambient;
    Node3D _ambientSpot = null!;
    List<string> _roomAmbience = new();
    readonly Dictionary<Node3D, AudioStreamPlayer3D> _emitters = new();
    static readonly System.Random Rng = new();
    static int Rand(int a, int b = 1) { if (a > b) (a, b) = (b, a); return Rng.Next(a, b + 1); }
    static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
    const float K = Units.BlitzToMeters;

    /// <summary>RoomAmbience[id] (rooms.ini ambienceN), or null.</summary>
    public string? RoomAmbienceFile(int id) => id >= 1 && id <= _roomAmbience.Count ? _roomAmbience[id - 1] : null;

    public override void _Ready()
    {
        _music = new AudioStreamPlayer { Name = "Music", Bus = "Music" };
        AddChild(_music);
        _ambientSpot = new Node3D { Name = "AmbientSpot" };
        AddChild(_ambientSpot);
        try
        {
            var opt = IniFile.Load(GamePaths.Resolve("options.ini"));
            if (opt["audio"] is { } audio) _musicVolume = audio.GetFloat("music volume", 0.5f);
        }
        catch { /* defaults */ }
        RoomTemplate.LoadAll(IniFile.Load(GamePaths.Resolve("Data\\rooms.ini")), out _roomAmbience);
    }

    /// <summary>UpdateRooms' PlayerZone: 0 light, 1 heavy, 2 entrance (by the player's z cell).</summary>
    int PlayerZone()
    {
        // the multi-zone map: the zone of the room you're in (rows no longer mean zones)
        if (Facility.Layout.MultiZone && Facility.PlayerRoom is { Zone: >= 1 and <= 3 } pr) return pr.Zone - 1;
        float z = -Player.GlobalPosition.Z / K / 8f;
        if (z < 7 - 1) return 2;
        if (z < 13 - 1) return 1;
        return 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.AudioDirector");
        string room = Facility.PlayerRoom?.Template.Name ?? "";
        int zone = PlayerZone();

        // ---- ShouldPlay
        _musicVolume = ScpcbD.Core.GameSettings.MusicVolume;
        ShouldPlay = Mathf.Min(zone, 2);
        if (Scp106 != null && Scp106.State <= 0 && !Scp106.Idle && room != "gatea" && (Scp106.ChasesPlayer || Scp106.PlayerDistance < 12)) ShouldPlay = Scp106.State > -10 ? 66 : 10;
        if (EventMusic >= 0) ShouldPlay = EventMusic;
        if (ForcedMusic >= 0) ShouldPlay = ForcedMusic;
        UpdateMusic();

        // ---- ambient stingers
        if (room != "pocketdimension" && room != "gatea" && room != "exit1")
        {
            if (Rand(1500) == 1)
            {
                var cam = Player.Camera.GlobalPosition;
                _ambientSpot.GlobalPosition = new Vector3(cam.X + Rnd(-1, 1) * K, 0, cam.Z + Rnd(-1, 1) * K);
                int pz = zone;
                if (Rand(3) == 1) pz = 3;
                if (room == "173") pz = 4;
                int n = Rand(0, AmbientAmount[pz] - 1);
                string file = pz switch
                {
                    3 => $"SFX\\Ambient\\General\\ambient{n + 1}.ogg",
                    4 => $"SFX\\Ambient\\Pre-breach\\ambient{n + 1}.ogg",
                    5 => $"SFX\\Ambient\\Forest\\ambient{n + 1}.ogg",
                    _ => $"SFX\\Ambient\\Zone{pz + 1}\\ambient{n + 1}.ogg",
                };
                _ambient = Sfx.Play3D(_ambientSpot, file);
            }
            if (Rand(50000) == 3 && room is not ("room860" or "room1123" or "173" or "dimension1499"))
                ScpcbD.Core.Announcements.Enqueue($"SFX\\SCP\\079\\Broadcast{Rand(1, 7)}.ogg");
        }

        UpdateEmitters();
    }

    void UpdateMusic()
    {
        if (_nowPlaying != ShouldPlay)
        {
            _currVolume = SnapMusic ? 0 : Mathf.Max(_currVolume - 1f / 250f, 0);
            SnapMusic = false;
            if (_currVolume == 0)
            {
                _music.Stop();
                _nowPlaying = ShouldPlay;
                if (_nowPlaying < 66 && _nowPlaying < Music.Length)
                {
                    var abs = GamePaths.Resolve("SFX\\Music\\" + Music[_nowPlaying] + ".ogg");
                    if (System.IO.File.Exists(abs))
                    {
                        var s = AudioStreamOggVorbis.LoadFromFile(abs);
                        s.Loop = true;
                        _music.Stream = s;
                        _music.VolumeDb = -80;
                        _music.Play();
                        GD.Print($"Music: {Music[_nowPlaying]}");
                    }
                }
            }
        }
        else _currVolume += (_musicVolume - _currVolume) * 0.1f;
        if (_music.Playing) _music.VolumeDb = Mathf.LinearToDb(Mathf.Max(_currVolume, 0.0001f));
    }

    readonly HashSet<Node3D> _live = new();
    readonly List<Node3D> _gone = new();

    readonly Dictionary<ScpcbD.Sim.Map.RoomInstance, List<(ScpcbD.World.Facility.RoomEntity e, Vector3 at)>> _emitOf = new();
    void UpdateEmitters()
    {
        var pg = Player.GlobalPosition;
        var p = new Vector3(pg.X, pg.Y, -pg.Z) / K;
        var live = _live; live.Clear();
        // (each room's emitters picked out and placed once, when it's first come near: they stand still)
        foreach (var r in Facility.RoomNodes.Keys)
        {
            if (Mathf.Abs(r.X - p.X) >= 16 || Mathf.Abs(r.Z - p.Z) >= 16) continue;
            if (!_emitOf.TryGetValue(r, out var ems)) _emitOf[r] = ems = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(Facility.Entities(r), e => e.Kind == "soundemitter" && IsInstanceValid(e.Node)), e => (e, e.Node.GlobalPosition)));
            foreach (var (ent, emAt) in ems)
            {
                if (!IsInstanceValid(ent.Node)) continue;
                var m = ent.Node;
                int id = ent.SoundId;
                float range = ent.Range;
                if (id <= 0 || id > _roomAmbience.Count || range <= 0) continue;
                float dist = emAt.DistanceTo(pg) / K;
                if (dist >= range) continue;
                live.Add(m);
                if (!_emitters.TryGetValue(m, out var pl))
                {
                    var abs = GamePaths.Resolve(_roomAmbience[id - 1]);
                    if (!System.IO.File.Exists(abs)) continue;
                    var s = AudioStreamOggVorbis.LoadFromFile(abs);
                    s.Loop = true;
                    pl = new AudioStreamPlayer3D { Stream = s, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled, MaxDistance = 0 };
                    m.AddChild(pl);
                    pl.Play();
                    _emitters[m] = pl;
                    if (System.Linq.Enumerable.Contains(ScpcbD.Core.CmdArgs.All, "--logaudio")) GD.Print($"emitter start: id {id} range {range:0.0} dist {dist:0.0} in {m.GetParent()?.GetParent()?.Name}");
                }
                pl.VolumeDb = Mathf.LinearToDb(Mathf.Max(1f - dist / range, 0.0001f)); // LoopSound2: linear to the range
            }
        }
        _gone.Clear();
        foreach (var (m, pl) in _emitters) if (!live.Contains(m)) _gone.Add(m);
        foreach (var m in _gone) { _emitters[m].QueueFree(); _emitters.Remove(m); }
    }
}
