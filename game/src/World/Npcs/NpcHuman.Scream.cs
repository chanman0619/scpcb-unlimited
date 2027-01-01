using System;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>What people sound like when they're killed (user 2026-12-30: "any screaming cb sound can be reused for dying npcs"): Containment Breach's own
/// screams, three as they are and three cut out of longer sounds (tools/annex_assets/sfx_screams.py).</summary>
public partial class NpcHuman
{
    static readonly string[] Men = { "SFX\\Room\\895Chamber\\GuardScream1.ogg", "SFX\\Room\\895Chamber\\GuardScream2.ogg", "SFX\\Room\\895Chamber\\GuardScream3.ogg", "scream_m0.wav", "scream_m1.wav" };
    static int _lastCry = -1; static readonly ulong[] _cries = new ulong[3]; static int _cryAt;
    /// <summary>One of them; never the same man's twice running.</summary>
    public static string ScreamOf(bool woman)
    {
        if (woman) return ScpcbD.Annex.AnnexMesh.AssetPath("scream_f.wav"); int i; do i = Random.Shared.Next(Men.Length); while (i == _lastCry); _lastCry = i;
        return Men[i].EndsWith(".wav") ? ScpcbD.Annex.AnnexMesh.AssetPath(Men[i]) : Men[i];
    }
    /// <summary>Killed, and knew it. At most three in two seconds: a room of people going at once is a noise, not a crowd of the same few voices.</summary>
    void Scream()
    {
        ulong now = Engine.GetPhysicsFrames(); if (_cries[_cryAt] != 0 && now >= _cries[_cryAt] && now - _cries[_cryAt] < 140) return; _cries[_cryAt] = Math.Max(1, now); _cryAt = (_cryAt + 1) % _cries.Length;
        Noise(P, 24);
        bool woman = Type == Kind.Clerk && Skin.StartsWith("f_"); var path = ScreamOf(woman); if (Sfx.Play3D(this, path, 15) is { } p) p.PitchScale = Rnd(0.94f, 1.07f);
        if (ScreamLog) GD.Print($"[scream] {Name} ({Role}) {System.IO.Path.GetFileName(path)}");
    }
    static readonly bool ScreamLog = Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--screamlog") >= 0;
}
