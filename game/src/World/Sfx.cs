using System.Linq;
using System.Collections.Generic;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// Sound playback from the original install (LoadSound_Strict / PlaySound_Strict / PlaySound2).
/// PlaySound2 in CB fades linearly to silence at `range` Blitz units (default 10); Godot has no
/// linear model, so this uses inverse-distance attenuation with a hard cutoff at the same range.
/// </summary>
public static class Sfx
{
    static readonly Dictionary<string, AudioStream?> Cache = new(System.StringComparer.OrdinalIgnoreCase);
    static readonly System.Random Rng = new();

    public static AudioStream? Get(string cbPath)
    {
        if (Cache.TryGetValue(cbPath, out var s)) return s;
        using var __lp = LoadProf.T("Sfx.Load");
        var abs = GamePaths.Resolve(cbPath);
        if (_ready.TryRemove(Key(abs), out s)) return Cache[cbPath] = s;
        // .wav: our own synthesised sounds (an absolute path, e.g. assets/annex)
        s = !System.IO.File.Exists(abs) ? null : abs.EndsWith(".wav", System.StringComparison.OrdinalIgnoreCase) ? AudioStreamWav.LoadFromFile(abs) : AudioStreamOggVorbis.LoadFromFile(abs);
        if (s == null) GD.PushWarning($"Sound not found: {cbPath}");
        return Cache[cbPath] = s;
    }

    // the short sounds, read ahead on a thread of their own once the map is up: read at first use they stopped the game for
    // 6-28 ms each (2026-12-29). About 170 MB; music, radio and ambience are still read when wanted.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, AudioStream> _ready = new(System.StringComparer.OrdinalIgnoreCase);
    static bool _warmed; static string Key(string abs) => System.IO.Path.GetFullPath(abs);
    public static void Warm()
    {
        if (_warmed || System.Array.IndexOf(CmdArgs.All, "--no-sfxwarm") >= 0) return; _warmed = true;
        var files = new List<string>(); var had = new HashSet<string>(Cache.Keys.Select(k => { try { return Key(GamePaths.Resolve(k)); } catch { return k; } }), System.StringComparer.OrdinalIgnoreCase);
        void Dir(string d, string what) { if (System.IO.Directory.Exists(d)) files.AddRange(System.IO.Directory.EnumerateFiles(d, what, System.IO.SearchOption.AllDirectories)); }
        var annex = System.IO.Path.GetDirectoryName(ScpcbD.Annex.AnnexMesh.AssetPath("x.wav")); if (annex != null) Dir(annex, "*.wav");
        foreach (var d in new[] { "Character", "Door", "General", "Horror", "Interact", "Room", "SCP", "Step" }) Dir(GamePaths.Resolve("SFX\\" + d), "*.ogg");
        new System.Threading.Thread(() =>
        {
            var t = System.Diagnostics.Stopwatch.StartNew(); int n = 0; long bytes = 0;
            foreach (var f in files)
            {
                var k = Key(f); if (had.Contains(k)) continue;
                try { AudioStream? s = f.EndsWith(".wav", System.StringComparison.OrdinalIgnoreCase) ? AudioStreamWav.LoadFromFile(f) : AudioStreamOggVorbis.LoadFromFile(f); if (s != null) { _ready[k] = s; n++; bytes += new System.IO.FileInfo(f).Length; } } catch { }
            }
            GD.Print($"sounds read ahead: {n}, {bytes >> 20} MB, {t.ElapsedMilliseconds} ms on a thread of their own");
        }) { IsBackground = true, Name = "sounds", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
    }

    /// <summary>Network co-op (host): every positional sound, so the ones near a joined player can be sent to them
    /// (a player's own sounds play at them: those go to them as their own). Unset elsewhere.</summary>
    public static System.Action<Node3D, string, float, float>? Played3D;
    /// <summary>Co-op host: a player whose own machine has already played the sounds made while this lasts (their
    /// screen's double-click): those aren't sent back to them.</summary>
    public static Node? Quiet { get; private set; }
    public static System.IDisposable QuietFor(Node who) { var was = Quiet; Quiet = who; return new Restore(() => Quiet = was); }
    sealed class Restore(System.Action a) : System.IDisposable { public void Dispose() => a(); }
    /// <summary>Test (--sfxlog): every sound played, where.</summary>
    public static readonly bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--sfxlog") >= 0;

    /// <summary>Whether anyone could hear a short sound of this range from here: this machine's camera (which can be away
    /// from its player: SCP-115's, a death's) or any player, with a few metres to spare. For the constant small ones.</summary>
    public static bool InEarshot(Node3D at, float rangeBlitz)
    {
        if (!at.IsInsideTree()) return false;
        float r = rangeBlitz * Units.BlitzToMeters + 4;
        var p = at.GlobalPosition;
        return at.GetViewport()?.GetCamera3D() is { } c && c.GlobalPosition.DistanceSquaredTo(p) < r * r || ScpcbD.Player.Players.NearestDistance(p) < r;
    }

    /// <summary>The pocket dimension's half-minute sounds (the prison voices, the thing over the trench), while they play here:
    /// they stop when the player gets out (HushPd; user 2026-12-25: heard on and on after escaping).</summary>
    static readonly System.Collections.Generic.List<Node> PdLong = new();
    static bool OfPd(string cbPath) => cbPath.EndsWith("PrisonVoices.ogg") || cbPath.EndsWith("TrenchPlane.ogg");
    public static void HushPd()
    {
        if (PdLong.Count == 0) return;
        foreach (var n in PdLong) if (GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion()) n.QueueFree();
        PdLong.Clear();
    }

    /// <summary>PlaySound2: positional sound that follows <paramref name="at"/>.</summary>
    public static AudioStreamPlayer3D? Play3D(Node3D at, string cbPath, float rangeBlitz = 10f, float volume = 1f)
    {
        var s = Get(cbPath);
        if (s == null || !at.IsInsideTree()) return null;
        if (Log) GD.Print($"[sfx] f={Engine.GetPhysicsFrames()} 3D {cbPath} at {at.Name}");
        if (Played3D != null) { try { Played3D(at, cbPath, rangeBlitz, volume); } catch (System.Exception ex) { GD.PushError("Sfx.Played3D: " + ex.Message); } }
        var p = new AudioStreamPlayer3D
        {
            Stream = s,
            MaxDistance = rangeBlitz * Units.BlitzToMeters,
            UnitSize = 3f,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
            AttenuationFilterCutoffHz = 20500f,
            VolumeDb = Mathf.LinearToDb(volume),
        };
        if (OfPd(cbPath)) PdLong.Add(p);
        at.AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
        return p;
    }

    /// <summary>What Play2D gives back for a sound that is another player's: the same one, unheard here, so "is it still playing?" is
    /// true for as long as it lasts there. (It gave back nothing, so a loop kept up that way - SCP-427's locket, the trench's voices, a
    /// siren - was started for a joined player again every tick, seventy times a second; 2026-12-24)</summary>
    static AudioStreamPlayer? StandIn(Node who, string cbPath)
    {
        if (!who.IsInsideTree() || Get(cbPath) is not { } s) return null;
        if (AudioServer.GetBusIndex("Unheard") < 0) { AudioServer.AddBus(); int i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, "Unheard"); AudioServer.SetBusMute(i, true); }
        var p = new AudioStreamPlayer { Stream = s, Bus = "Unheard" };
        who.AddChild(p); p.Finished += p.QueueFree; p.Play();
        return p;
    }

    /// <summary>PlaySound_Strict: non-positional sound.</summary>
    /// <summary>Test (--netscp): 2D sounds this machine played that weren't a player's own (cleared by the test).</summary>
    public static readonly System.Collections.Generic.List<string> Local2D = new();
    public static bool Track2D;
    public static AudioStreamPlayer? Play2D(Node parent, string cbPath, float volume = 1f)
    {
        // co-op: another player's own sounds (steps, breath, coughs, wounds) come from where they stand
        if (parent is ScpcbD.Player.PlayerController { IsLocal: false } other)
        {
            Play3D(other, cbPath, 8f, volume);   // (network co-op: the host sends it on - to them as their own sound)
            return StandIn(other, cbPath);
        }
        // co-op: a sound "in the head" while the code is about another player (an NPC on its target, an event on its
        // owner, an annex SCP on whoever it has: their cough, 173's neck snap, a horror sting) is theirs - from where they
        // stand, and sent on to them - not this machine's (user 2026-12-21: check every SCP against a joiner). Ambience
        // and alarms are everyone's.
        if (ScpcbD.Player.Players.Focus is { IsLocal: false } fo && GodotObject.IsInstanceValid(fo)
            && cbPath.IndexOf("Ambient", System.StringComparison.OrdinalIgnoreCase) < 0 && cbPath.IndexOf("Alarm", System.StringComparison.OrdinalIgnoreCase) < 0)
        {
            Play3D(fo, cbPath, 8f, volume);
            return StandIn(fo, cbPath);
        }
        var s = Get(cbPath);
        if (s == null || !parent.IsInsideTree()) return null;
        if (Log) GD.Print($"[sfx] f={Engine.GetPhysicsFrames()} 2D {cbPath} on {parent.Name}" + (cbPath.Contains("PickItem") ? " | " + string.Join(" < ", new System.Diagnostics.StackTrace().GetFrames().Skip(1).Take(5).Select(f => f.GetMethod()?.DeclaringType?.Name + "." + f.GetMethod()?.Name)) : ""));
        if (Track2D && parent is not ScpcbD.Player.PlayerController && cbPath.IndexOf("Ambient", System.StringComparison.OrdinalIgnoreCase) < 0) Local2D.Add(cbPath);   // (test: --netscp)
        var p = new AudioStreamPlayer { Stream = s, VolumeDb = Mathf.LinearToDb(volume) };
        if (OfPd(cbPath)) PdLong.Add(p);
        parent.AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
        return p;
    }

    /// <summary>Cosmetic randomness (sound variants). Kept off the map RNG so map parity is unaffected.</summary>
    public static int Rand(int lo, int hi) => Rng.Next(lo, hi + 1);
}
