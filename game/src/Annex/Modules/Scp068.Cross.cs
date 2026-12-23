using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>The wire figure and other SCPs' metal (user 2026-12-22): SCP-070's iron wings, a meal that fights back, and the
/// blades in SCP-076-2's hands.</summary>
public sealed partial class Scp068
{
    static Scp068? _live;
    static Scp068? Live => _live is { _awake: true } m && m.A == Annex.Current && GodotObject.IsInstanceValid(m.Root) ? m : null;

    Source? _wingSrc, _bladeSrc;
    Scp070? _s070;
    float _wingGate;
    Vector3 _wingSkipAt;

    /// <summary>The nearest awake wire (figure or giant) within r of a point, with nothing solid between.</summary>
    public static Vector3? WireNear(Vector3 at, float r)
    {
        if (Live is not { } m) return null;
        Vector3? best = m._giant?.GlobalPosition is { } g && g.DistanceTo(at) < r ? g : null;
        float bd = best?.DistanceTo(at) ?? r;
        foreach (var f in m._figs)
            if (GodotObject.IsInstanceValid(f.Node) && f.Node.GlobalPosition.DistanceTo(at) is var d && d < bd) { bd = d; best = f.Node.GlobalPosition; }
        return best is { } b && m.Open(at, b) ? b : null;
    }

    bool Open(Vector3 a, Vector3 b) => Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(a + Vector3.Up * 1.0f, b + Vector3.Up * 0.3f, 1 | DoorNode.DoorLayer)).Count == 0;

    /// <summary>One of the figures within r (any of them, so his chains don't all go to the same spot), or the giant.</summary>
    public static Vector3? LashTarget(Vector3 at, float r)
    {
        if (Live is not { } m) return null;
        if (m._giant?.GlobalPosition is { } g && g.DistanceTo(at) < r && m.Open(at, g)) return g + Vector3.Up * 1.0f;
        var near = m._figs.Where(f => GodotObject.IsInstanceValid(f.Node) && f.Node.GlobalPosition.DistanceTo(at) < r).ToList();
        if (near.Count == 0) return null;
        var p = near[Rng.Next(near.Count)].Node.GlobalPosition;
        return m.Open(at, p) ? p : null;
    }

    /// <summary>SCP-070's chains come down on the wire: a handful of copies a blow, the giant torn, SCP-068 itself (which
    /// can't be hurt) batted away.</summary>
    public static void Lashed(Vector3 from, Vector3 aim, float r)
    {
        if (Live is not { } m) return;
        int cut = 0;
        foreach (var f in m._figs.OrderBy(f => GodotObject.IsInstanceValid(f.Node) ? f.Node.GlobalPosition.DistanceSquaredTo(aim) : 1e9f).ToList())
        {
            if (!GodotObject.IsInstanceValid(f.Node) || f.Node.GlobalPosition.DistanceTo(aim) > r) break;
            if (f.Main) { m.Fling(f, from); continue; }
            if (cut >= 5) continue;
            cut++; m.Kill(f);
        }
        if (m._giant?.GlobalPosition is { } g && (g + Vector3.Up).DistanceTo(aim) < r) { m.HurtGiant(6); cut++; }
        if (cut > 0) m.PlayAt(aim, "break068.wav", 9, 0.7f, 1.3f);
        if (Log) GD.Print($"[068] lashed by SCP-070: {cut} hit, {m._figs.Count - 1} copies left, giant {(m._giant == null ? "none" : m._giantHp.ToString("0"))}");
    }

    void Fling(Fig f, Vector3 from)
    {
        var at = f.Node.GlobalPosition with { Y = f.FloorY };
        var dir = (at - from) with { Y = 0 };
        dir = dir.LengthSquared() > 1e-3f ? dir.Normalized() : new Vector3(Rnd(-1, 1), 0, Rnd(-1, 1)).Normalized();
        var o = at + Vector3.Up * 0.3f;
        var hit = Root.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(o, o + dir * 4f, 1 | DoorNode.DoorLayer));
        float far = hit.Count > 0 ? Mathf.Max(0, o.DistanceTo((Vector3)hit["position"]) - 0.25f) : 4f;
        f.Node.GlobalPosition = at + dir * far;
    }

    /// <summary>The blades SCP-076-2 has lost: a few copies' worth of steel, unpicked where the wire caught them.</summary>
    public static void TakeBlades(Vector3 wire)
    {
        if (Live is not { } m) return;
        m._quietT = 0;
        if (m._giant != null) m.GiantGain(4);
        else for (int i = 0; i < 4; i++) m.Spawn(wire + new Vector3(Rnd(-0.3f, 0.3f), 0, Rnd(-0.3f, 0.3f)), null, 0);
        m.PlayAt(wire, $"snip068_{Rng.Next(3)}.wav", 8f, 0.9f, 0.8f);
    }

    /// <summary>The meals that walk about: SCP-070's wings and Able's blades, followed while the wire is near them.</summary>
    void TickLiveMetal(float ft)
    {
        if (_wingGate > 0) _wingGate -= ft;
        _s070 ??= A.Modules.OfType<Scp070>().FirstOrDefault();
        Track(ref _wingSrc, _s070?.WingsAt, 40);
        if (_wingSrc != null) { _wingSrc.Wings = _s070; _wingSrc.Mass = _s070!.Iron; }
        Track(ref _bladeSrc, AnnexAble.ArmedAt, 25);
        if (_bladeSrc != null) _bladeSrc.Blades = true;
    }

    void Track(ref Source? s, Vector3? at, float r)
    {
        if (at is not { } p || !NearSwarm(p, r)) { if (s != null) { _sources.Remove(s); s = null; } return; }
        if (s == null) { s = new Source { At = p, Mass = 4 }; _sources.Add(s); _wingSkipAt = p; }
        s.At = p;
        // it has moved on: a band that couldn't get to it may try again
        if (_wingSkipAt.DistanceTo(p) > 3) { _wingSkipAt = p; _gSkip.Remove(s); foreach (var g in _groups) g.Skip.Remove(s); }
    }

    /// <summary>Stripping the wings: slower than a locker, however many are at it, because the wings are moving.</summary>
    void FeedWings(Source s, float ft, Grp? g)
    {
        var w = s.Wings!;
        w.Beset();
        if ((s.SnipT -= ft) <= 0) { s.SnipT = 70 * Rnd(0.2f, 0.5f); PlayAt(w.WingPoint(Vector3.Zero), $"snip068_{Rng.Next(3)}.wav", 7f, 0.6f, Rnd(0.7f, 1.0f)); }
        if ((s.FeedT += ft) < CopyFeed || _wingGate > 0) return;
        s.FeedT = 0; _wingGate = 70 * (_gFeeding ? 0.3f : 0.6f);
        _quietT = 0;
        if (_gFeeding) GiantGain(1);
        else Spawn(s.At with { Y = FloorAt(s.At) }, g, 3);
        w.LoseIron();
        s.Mass = w.Iron;
        if (s.Mass > 0) return;
        PlayAt(s.At + Vector3.Up, "break068.wav", 14f, 1f, 0.6f);
        _sources.Remove(s); _wingSrc = null;
    }

    /// <summary>At the wings, they climb them.</summary>
    void Cling(Fig f, float ft)
    {
        if (f.G?.Target?.Wings is not { } w) return;
        f.Node.GlobalPosition = f.Node.GlobalPosition.Lerp(w.WingPoint(f.Slot), Mathf.Min(1, 0.12f * ft));
    }

    /// <summary>Test (068:wings, 068:wingsfew, 068:blades): a swarm of n round a point.</summary>
    void SwarmAt(Vector3 world, int n)
    {
        Wake(world);
        for (int i = 0; i < n; i++) Spawn(world + new Vector3(Rnd(-1, 1), 0, Rnd(-1, 1)));
    }

    bool TestCross(string arg)
    {
        void Every(int secs, int n, System.Func<string> what) { for (int i = 1; i <= n; i++) Root.GetTree().CreateTimer(secs * i).Timeout += () => { if (GodotObject.IsInstanceValid(Root)) GD.Print($"[cross] {what()}"); }; }
        switch (arg)
        {
            case "wings": case "wingsfew": case "wingsgiant":
                _s070 ??= A.Modules.OfType<Scp070>().FirstOrDefault();
                if (_s070 == null) { GD.Print("[cross] no SCP-070 here"); return true; }
                SwarmAt(_s070.WingFloor + new Vector3(1.2f, 0, 0), arg == "wings" ? 28 : arg == "wingsfew" ? 0 : GiantAt);
                if (arg == "wingsgiant") { MakeGiant(true); foreach (var f in _stragglers) f.Node.QueueFree(); _stragglers.Clear(); _giant!.GlobalPosition = _s070.WingFloor + new Vector3(1.5f, 0, 0); }
                Every(5, 16, () => $"068 copies {_figs.Count - 1} giant {(_giant == null ? "-" : _giantHp.ToString("0"))} | 070 iron {_s070.Iron} {_s070.Describe()}");
                return true;
            case "blades":
                ScpcbD.Player.PlayerController.GodMode = true;
                AnnexAble.Release(A, W(new Vector3(0, 0, 5)), Mathf.RadToDeg(Root.GlobalRotation.Y));
                AnnexAble.BreakCollar();
                Player.Teleport(W(new Vector3(0, 0.3f, 1.2f)));
                SwarmAt(W(new Vector3(0, 0, 8)), 6);
                Every(2, 20, () => $"068 copies {_figs.Count - 1} | {AnnexAble.Describe()}");
                return true;
        }
        return false;
    }
}
