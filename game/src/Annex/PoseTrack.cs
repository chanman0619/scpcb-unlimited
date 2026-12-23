using System.Collections.Generic;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Something that moves in steps (the physics tick's 70 a second, or a joined player's 20-odd updates a second), drawn
/// smoothly: the steps are kept with the time each belongs to, and the picture is taken a moment behind the newest, between
/// two of them. The clock runs on the frame's own time and is only eased toward the steps', so uneven arrival doesn't show.
/// </summary>
public sealed class PoseTrack
{
    public readonly record struct Pose(Vector3 At, float Yaw, float Pitch);
    readonly List<(double t, Pose p)> _s = new();
    double _clock; bool _run;
    /// <summary>How far behind the newest step the picture is, seconds.</summary>
    public double Delay;
    public PoseTrack(double delay) { Delay = delay; }
    public bool Any => _s.Count > 0;

    /// <summary>Put there: no gliding from where it was.</summary>
    public void Snap(double t, Pose p) { _s.Clear(); _s.Add((t, p)); _run = false; }

    public void Push(double t, Pose p)
    {
        if (_s.Count > 0)
        {
            var (lt, lp) = _s[^1];
            if (t <= lt && lt - t < 1) return;                                    // the same one again
            if (t < lt || p.At.DistanceTo(lp.At) > 1.5f) { Snap(t, p); return; }    // another clock, or moved elsewhere
            if (t - lt > 0.25) _s.Add((t - 0.09, lp));                             // it stood still meanwhile
        }
        _s.Add((t, p));
        while (_s.Count > 24) _s.RemoveAt(0);
    }

    /// <summary>Where to draw it this frame.</summary>
    public Pose Next(double dt)
    {
        double want = _s[^1].t - Delay;
        if (!_run || System.Math.Abs(want - _clock) > 0.3) { _clock = want; _run = true; }
        else { _clock += dt; _clock += (want - _clock) * (1 - System.Math.Exp(-3 * dt)); }
        if (_clock <= _s[0].t) return _s[0].p;
        if (_clock >= _s[^1].t) { return _s[^1].p; }
        int i = _s.Count - 1; while (_s[i - 1].t > _clock) i--;
        var (t0, a) = _s[i - 1]; var (t1, b) = _s[i];
        float k = (float)((_clock - t0) / (t1 - t0));
        return new Pose(a.At.Lerp(b.At, k), Mathf.LerpAngle(a.Yaw, b.Yaw, k), Mathf.Lerp(a.Pitch, b.Pitch, k));
    }
}
