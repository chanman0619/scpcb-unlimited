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
        var abs = GamePaths.Resolve(cbPath);
        // .wav: our own synthesised sounds (an absolute path, e.g. assets/annex)
        s = !System.IO.File.Exists(abs) ? null : abs.EndsWith(".wav", System.StringComparison.OrdinalIgnoreCase) ? AudioStreamWav.LoadFromFile(abs) : AudioStreamOggVorbis.LoadFromFile(abs);
        if (s == null) GD.PushWarning($"Sound not found: {cbPath}");
        return Cache[cbPath] = s;
    }

    /// <summary>Network co-op (host): every positional sound, so the ones near a joined player can be sent to them
    /// (a player's own sounds play at them: those go to them as their own). Unset elsewhere.</summary>
    public static System.Action<Node3D, string, float, float>? Played3D;

    /// <summary>PlaySound2: positional sound that follows <paramref name="at"/>.</summary>
    public static AudioStreamPlayer3D? Play3D(Node3D at, string cbPath, float rangeBlitz = 10f, float volume = 1f)
    {
        var s = Get(cbPath);
        if (s == null || !at.IsInsideTree()) return null;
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
        at.AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
        return p;
    }

    /// <summary>PlaySound_Strict: non-positional sound.</summary>
    public static AudioStreamPlayer? Play2D(Node parent, string cbPath, float volume = 1f)
    {
        // co-op: another player's own sounds (steps, breath, coughs, wounds) come from where they stand
        if (parent is ScpcbD.Player.PlayerController { IsLocal: false } other)
        {
            Play3D(other, cbPath, 8f, volume);   // (network co-op: the host sends it on - to them as their own sound)
            return null;
        }
        var s = Get(cbPath);
        if (s == null || !parent.IsInsideTree()) return null;
        var p = new AudioStreamPlayer { Stream = s, VolumeDb = Mathf.LinearToDb(volume) };
        parent.AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
        return p;
    }

    /// <summary>Cosmetic randomness (sound variants). Kept off the map RNG so map parity is unaffected.</summary>
    public static int Rand(int lo, int hi) => Rng.Next(lo, hi + 1);
}
