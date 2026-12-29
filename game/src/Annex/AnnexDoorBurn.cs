using System.Collections.Generic;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// Burning through shut doors (SCP-060-Alpha, user 2026-12-14; SCP-058 too, user 2026-12-20): a loose SCP that meets a
/// shut door between it and its prey stops at it; the steel glows dull red, orange, then yellow-white over three seconds
/// (a big door, six), gives, and stays open and scorched for good. Until a door is gone it holds - nothing it does goes
/// through it. The owner calls <see cref="Scan"/> while hunting, <see cref="Tick"/> while <see cref="Target"/> is set,
/// <see cref="KeepOpen"/> every tick, and <see cref="Abort"/> when it's stopped mid-burn.
/// </summary>
public sealed class AnnexDoorBurn
{
    readonly AnnexModule _m;
    readonly string _tag, _startMsg, _doneMsg;
    public DoorNode? Target;
    /// <summary>Ticks at the current door.</summary>
    public float T;
    float _scan;
    StandardMaterial3D? _hot;
    Node3D? _fx;
    public readonly HashSet<DoorNode> Melted = new();
    public static readonly bool Log = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0;

    public AnnexDoorBurn(AnnexModule m, string tag, string startMsg, string doneMsg) { _m = m; _tag = tag; _startMsg = startMsg; _doneMsg = doneMsg; }

    /// <summary>Every 8 ticks: a shut door within 1.5 m, nearer than the prey and ahead of it (toward the prey or along
    /// its path). Returns true (and sets <see cref="Target"/>) when it should start burning.</summary>
    public bool Scan(Vector3 at, Vector3 goal, float preyDist, Vector3? pathNext, float ft)
    {
        if ((_scan -= ft) > 0) return false;
        _scan = 8;
        if (DoorAhead(at, goal, preyDist, pathNext) is not { } d) return false;
        Target = d; T = 0;
        if (Log) GD.Print($"[{_tag}] burning the door at {d.GlobalPosition:0.0}");
        return true;
    }

    public DoorNode? DoorAhead(Vector3 at, Vector3 goal, float preyDist, Vector3? pathNext)
    {
        var to = goal - at; to.Y = 0;
        if (to.LengthSquared() < 0.01f) return null;
        to = to.Normalized();
        var head = pathNext is { } pn ? (pn - at) with { Y = 0 } : to;
        if (head.LengthSquared() > 0.01f) head = head.Normalized();
        foreach (var d in AnnexAble.NearDoors(_m.A, at, 1.5f))
        {
            if (!GodotObject.IsInstanceValid(d) || d.Open || d.OpenState > 20) continue;
            var dp = d.GlobalPosition - at;
            if (Mathf.Abs(dp.Y) > 2) continue;
            dp.Y = 0;
            float dd = dp.Length();
            if (dd > 1.5f || dd > preyDist) continue;
            if (dd > 0.2f && dp.Normalized().Dot(head) < 0.3f && dp.Normalized().Dot(to) < 0.3f) continue;
            return d;
        }
        return null;
    }

    /// <summary>One tick at the door: moves <paramref name="body"/> up to it (0.7 m off) and turns it to face it. Returns
    /// true the tick the door gives (Target is cleared).</summary>
    public bool Tick(Node3D body, float ft)
    {
        var d = Target;
        if (d == null || !GodotObject.IsInstanceValid(d)) { Target = null; return false; }
        T += ft;
        float need = 70 * (d.Data.Kind == 1 ? 6 : 3), k = Mathf.Clamp(T / need, 0, 1);
        var at = body.GlobalPosition; var dp = d.GlobalPosition - at; dp.Y = 0;
        if (dp.LengthSquared() > 0.01f) body.Rotation = new Vector3(0, Mathf.Atan2(-dp.X, -dp.Z), 0);
        if (dp.Length() > 0.75f) { var n = at + dp.Normalized() * Mathf.Min(dp.Length() - 0.7f, 3f / 70 * ft); n.Y = AnnexWorld.Floor(_m.A, n); body.GlobalPosition = n; }
        if (T <= ft * 1.01f)
        {
            _hot = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.45f, 0.47f), Metallic = 0.5f, Roughness = 0.5f, EmissionEnabled = true };
            d.SetLeafMaterial(_hot);
            _fx = new Node3D();
            _m.A.AddChild(_fx);
            _fx.GlobalPosition = d.GlobalPosition;
            var fx = AnnexFx.Fire(_fx, new Vector3(0, 1.1f, 0), new Vector3(0.5f, 0.7f, 0.05f), 90, 0.5f);
            fx.flames.GlobalRotation = d.GlobalRotation;
            _m.Sound("SFX\\General\\Hiss.ogg", _m.L(d.GlobalPosition) + Vector3.Up, 12, 0.7f);
            _m.SayNear(d.GlobalPosition, _startMsg, 4, 14);
        }
        // dull red -> orange -> yellow-white, brightening
        var glow = k < 0.5f ? new Color(0.6f, 0.05f, 0.0f).Lerp(new Color(1f, 0.35f, 0.05f), k * 2) : new Color(1f, 0.35f, 0.05f).Lerp(new Color(1f, 0.85f, 0.5f), (k - 0.5f) * 2);
        _hot!.Emission = glow;
        _hot.EmissionEnergyMultiplier = 0.3f + k * 3.2f;
        _hot.AlbedoColor = new Color(0.45f, 0.45f, 0.47f).Lerp(new Color(0.25f, 0.08f, 0.03f), k);
        if (T % 35 < ft) _m.Sound("SFX\\General\\Hiss.ogg", _m.L(d.GlobalPosition) + Vector3.Up, 10, 0.5f + k * 0.4f);
        if (T < need) return false;
        // through
        d.Open = true; d.Locked = true; d.AutoClose = false;
        Melted.Add(d);
        d.SetLeafMaterial(Burnt());
        if (_fx != null) { var fx = _fx; fx.GetTree().CreateTimer(6).Timeout += () => { if (GodotObject.IsInstanceValid(fx)) fx.QueueFree(); }; _fx = null; }
        AnnexFires.Start(_m.A, d.GlobalPosition with { Y = AnnexWorld.Floor(_m.A, d.GlobalPosition) }, 0.5f, 10, _tag);
        _m.SayNear(d.GlobalPosition, _doneMsg, 4, 14);
        if (Log) GD.Print($"[{_tag}] burned through the door at {d.GlobalPosition:0.0}");
        Target = null;
        return true;
    }

    /// <summary>Stopped mid-burn: the door cools, dark and blistered, and stays shut.</summary>
    public void Abort()
    {
        if (Target == null) return;
        if (GodotObject.IsInstanceValid(Target)) Target.SetLeafMaterial(new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.13f, 0.12f), Roughness = 0.9f, Metallic = 0.3f });
        Target = null;
        if (_fx != null) { _fx.QueueFree(); _fx = null; }
    }

    static StandardMaterial3D Burnt() => new() { AlbedoColor = new Color(0.09f, 0.07f, 0.06f), Roughness = 0.95f, EmissionEnabled = true, Emission = new Color(0.6f, 0.15f, 0.02f), EmissionEnergyMultiplier = 0.4f };
    /// <summary>A load: the doors it had burned through.</summary>
    public void Again(IEnumerable<DoorNode> doors) { foreach (var d in doors) { Melted.Add(d); d.SetLeafMaterial(Burnt()); } }

    /// <summary>Burned-through doors don't shut again.</summary>
    public void KeepOpen() { foreach (var d in Melted) if (GodotObject.IsInstanceValid(d) && !d.Open) d.Open = true; }

    /// <summary>A clear line, chest high, from it to a point: map and shut doors block it (what a spit or a grab needs).</summary>
    public static bool Clear(Annex a, Vector3 from, Vector3 to)
    {
        var q = PhysicsRayQueryParameters3D.Create(from + Vector3.Up * 1.0f, to + Vector3.Up * 1.0f, 1 | DoorNode.DoorLayer);
        return a.GetWorld3D().DirectSpaceState.IntersectRay(q).Count == 0;
    }
}
