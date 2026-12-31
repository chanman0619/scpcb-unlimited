using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// The walls SCP-023 walks through, anywhere in the facility, as in its event room (user 2026-12-30: "that 023 effect looks pretty good and should go on his
/// normal gameplay as well"): the concrete ticks and glows in the shape of what's behind it, from dull red to white; it comes through in a burst of embers;
/// the wall cools slowly and stays black. Each is made by a message, so a joined player's machine makes and runs its own.
/// </summary>
public sealed partial class Scp023
{
    sealed class Burnt { public Node3D N = null!; public ShaderMaterial M = null!; public OmniLight3D? L; public AudioStreamPlayer3D? S; public Vector3 At, Out; public float Lo, Hi, Secs, T, Soot; public bool Went, Cold; }
    readonly List<Burnt> _burnt = new(); static Shader? _burnShader; bool _inside; const int MostBurnt = 28; const float SeeAhead = 3.5f, WalkSpeed = 1.15f;

    /// <summary>Looks along its way: the near face of the next wall, and the far face it will come out of.</summary>
    void Ahead(Vector3 pos)
    {
        var dir = (_to - _from) with { Y = 0 }; if (dir.LengthSquared() < 1e-4f) return; dir = dir.Normalized(); var space = _dog.GetWorld3D().DirectSpaceState; Vector3 a = pos + Vector3.Up * 0.9f, b = a + dir * Mathf.Min(SeeAhead, _len - _travel + 0.4f);
        foreach (var (p0, p1) in new[] { (a, b), (b, a) })
        {
            using var hit = space.IntersectRay(Ray.Q(p0, p1, 1 | DoorNode.DoorLayer)); if (hit.Count == 0) continue; var hp = (Vector3)hit["position"]; var n = ((Vector3)hit["normal"]).Normalized(); if (Mathf.Abs(n.Y) > 0.4f || Mathf.Abs(n.Dot(dir)) < 0.35f) continue;
            n = (n with { Y = 0 }).Normalized(); if (_burnt.Any(x => GodotObject.IsInstanceValid(x.N) && x.At.DistanceTo(hp) < 0.9f && x.Out.Dot(n) > 0.5f && !x.Cold)) continue;
            float secs = Mathf.Max(0.35f, ((hp - a).Dot(dir) - 0.8f) / (WalkSpeed * _fast)); var (lo, hi) = Extent(space, hp, n);
            Fx("burn", hp.X, pos.Y + 1.05f, hp.Z, n.X, n.Z, lo, hi, secs); if (Log) GD.Print($"[023] a wall at {hp:0.0} begins to glow, {secs:0.0} s off, {lo:0.0}..{hi:0.0}");
        }
        // inside one: between its two faces
        _inside = _burnt.Any(x => !x.Cold && x.T > x.Secs - 0.15f && x.T < x.Secs + 0.9f);
    }
    /// <summary>How far the wall goes on either side of a place on it (a corner, the edge of a doorway): the glow stops there.</summary>
    static (float lo, float hi) Extent(PhysicsDirectSpaceState3D space, Vector3 at, Vector3 n)
    {
        var x = Vector3.Up.Cross(n).Normalized(); float Go(int s) { float to = 0.12f; for (float d = 0.2f; d <= 1.05f; d += 0.12f) { var o = at + x * s * d; if (!Ray.Hits(space, o + n * 0.12f, o - n * 0.05f, 1 | DoorNode.DoorLayer) || Ray.Hits(space, at + n * 0.1f, o + n * 0.1f, 1)) break; to = d; } return to > 1 ? 9 : to; }
        return (-Go(-1), Go(1));
    }

    Burnt MakeBurn(Vector3 at, Vector3 n, float lo, float hi, float secs)
    {
        var m = new ShaderMaterial { Shader = _burnShader ??= new Shader { Code = Ev023.Hot3 } }; m.SetShaderParameter("seed", (at.X * 3.7f + at.Z * 1.3f) % 50); m.SetShaderParameter("lo", lo); m.SetShaderParameter("hi", hi);
        var q = new MeshInstance3D { Name = "Burn023", Mesh = new QuadMesh { Size = new Vector2(2.2f, 2.6f) }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; Root.GetParent().AddChild(q);
        q.GlobalTransform = new Transform3D(new Basis(Vector3.Up.Cross(n).Normalized(), Vector3.Up, n), at + n * 0.009f); var b = new Burnt { N = q, M = m, At = at with { Y = at.Y - 0.15f }, Out = n, Lo = lo, Hi = hi, Secs = secs }; _burnt.Add(b);
        // on a door's leaf: it goes with it (user 2026-12-14)
        using var hit = q.GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(at + n * 0.1f, at - n * 0.1f, 1 | DoorNode.DoorLayer)); if (hit.Count > 0 && hit["collider"].As<Node>() is Node3D leaf && IsDoorPart(leaf)) q.Reparent(leaf, true);
        while (_burnt.Count > MostBurnt) { var o = _burnt[0]; _burnt.RemoveAt(0); if (GodotObject.IsInstanceValid(o.N)) o.N.QueueFree(); } return b;
    }
    public override void PlayFx(string fx, float[] a)
    {
        if (fx != "burn" || a.Length < 8) return; var n = new Vector3(a[3], 0, a[4]); var b = MakeBurn(new Vector3(a[0], a[1], a[2]), n, a[5], a[6], a[7]);
        b.L = new OmniLight3D { LightColor = new Color(1f, 0.42f, 0.12f), OmniRange = 5.5f, LightEnergy = 0, ShadowEnabled = false }; b.N.AddChild(b.L); b.L.Position = new Vector3(0, 0, 0.55f); b.S = LoopOn(b.N, AnnexMesh.AssetPath("ev023_heat.wav"), 14, -30);
    }
    public override void JoinerTick(float dt) => BurnsTick(dt);

    void BurnsTick(float dt)
    {
        for (int i = _burnt.Count - 1; i >= 0; i--)
        {
            var b = _burnt[i]; if (!GodotObject.IsInstanceValid(b.N)) { _burnt.RemoveAt(i); continue; } if (b.Cold) continue; b.T += dt;
            float heat = b.T < b.Secs ? Mathf.Pow(b.T / b.Secs, 1.25f) : 1 - Mathf.Clamp((b.T - b.Secs - 1.1f) / 6f, 0, 1), fl = 1 + 0.12f * Mathf.Sin(b.T * 13) + 0.08f * Mathf.Sin(b.T * 29); b.Soot = Mathf.Max(b.Soot, heat);
            b.M.SetShaderParameter("heat", heat); b.M.SetShaderParameter("soot", b.Soot); b.M.SetShaderParameter("t", b.T); if (b.L != null) b.L.LightEnergy = 2.4f * heat * heat * fl; if (b.S != null) b.S.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, heat)) - 2;
            if (!b.Went && b.T >= b.Secs) { b.Went = true; Burst(b); }
            if (b.Went && heat <= 0) { b.Cold = true; b.L?.QueueFree(); b.S?.QueueFree(); b.L = null; b.S = null; }
        }
        _inside &= _moving;
    }
    /// <summary>It comes through: a roar, embers and crumbs of concrete.</summary>
    void Burst(Burnt b)
    {
        Sfx.Play3D(b.N, AnnexMesh.AssetPath("ev023_burst.wav"), 22, 1f); if (Player.GlobalPosition.DistanceTo(b.At) < 9) Player.CameraShake = Mathf.Max(Player.CameraShake, 1.2f);
        foreach (var (hot, count, size) in new[] { (true, 26, 0.022f), (false, 12, 0.05f) })
        {
            var p = new CpuParticles3D { OneShot = true, Explosiveness = 0.92f, Amount = count, Lifetime = hot ? 1.6f : 1.0f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.2f, 0.5f, 0.02f), Direction = new Vector3(0, 0.35f, 1), Spread = 38, InitialVelocityMin = 0.8f, InitialVelocityMax = hot ? 3.2f : 2.2f, Gravity = Vector3.Down * (hot ? 5 : 9), ScaleAmountMin = 0.5f, ScaleAmountMax = 1.2f,
                Mesh = new BoxMesh { Size = Vector3.One * size, Material = hot ? AnnexMesh.Solid(new Color(1f, 0.45f, 0.1f), 0.6f, 0, 4f) : AnnexMesh.Solid(new Color(0.2f, 0.18f, 0.17f), 1f) } };
            b.N.AddChild(p); p.Position = new Vector3(0, -0.1f, 0.05f); p.Emitting = true; p.Finished += p.QueueFree;
        }
        if (Log) GD.Print($"[023] through the wall at {b.At:0.0}");
    }

    // the marks it has left stay over a load
    static readonly CultureInfo Num = CultureInfo.InvariantCulture;
    void SaveBurnt(Dictionary<string, string> into)
    {
        var l = _burnt.Where(b => GodotObject.IsInstanceValid(b.N) && b.N.GetParent() == Root.GetParent()).ToList(); if (l.Count == 0) return;
        into["Annex023.burnt"] = string.Join("|", l.Select(b => string.Join(";", new[] { b.N.GlobalPosition.X, b.N.GlobalPosition.Y, b.N.GlobalPosition.Z, b.Out.X, b.Out.Z, b.Lo, b.Hi }.Select(v => v.ToString("0.###", Num)))));
    }
    void LoadBurnt(Dictionary<string, string> from)
    {
        foreach (var b in _burnt) if (GodotObject.IsInstanceValid(b.N)) b.N.QueueFree(); _burnt.Clear(); if (!from.TryGetValue("Annex023.burnt", out var s)) return;
        foreach (var part in s.Split('|')) { var v = part.Split(';').Select(x => float.Parse(x, Num)).ToArray(); if (v.Length != 7) continue; var n = new Vector3(v[3], 0, v[4]); var b = MakeBurn(new Vector3(v[0], v[1], v[2]) - n * 0.009f, n, v[5], v[6], 1); b.Cold = b.Went = true; b.Soot = 1; b.M.SetShaderParameter("heat", 0f); b.M.SetShaderParameter("soot", 1f); }
    }
}
