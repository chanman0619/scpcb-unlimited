using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-054's event room. Her ability: she IS the water, wherever it lies. A pipe bursts over a wash-down corridor and puddles spread
/// from its drains; she comes up in the one nearest you, falls apart, and comes up in the next, never crossing the floor between.
/// The dry floor is safe, so you thread your way between the pools. The isolating valve half way down stops the leak: the floor drains, and with no
/// water left there is no her (and whoever she has hold of is let go).
/// </summary>
public sealed class Ev054 : EventRoom
{
    public override string Scp => "054";
    static readonly Vector3[] Drains = { new(0.9f, 0, 4.6f), new(-1.9f, 0, 5.6f), new(2.7f, 0, 6.9f), new(-0.5f, 0, 7.8f), new(-2.8f, 0, 9.1f), new(1.6f, 0, 9.4f), new(-0.6f, 0, 10.9f), new(2.8f, 0, 11.6f), new(-2.3f, 0, 12.2f) };
    Scp054? It => Its<Scp054>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;

    Node3D _wheel = null!, _fall = null!; CpuParticles3D _spray = null!; Fader _rush = null!; List<Node3D> _pools = new(); readonly Node3D[] _wet = new Node3D[Drains.Length];
    void Wet(float k) { foreach (var w in _wet) { w.Visible = k > 0.03f; w.Scale = new Vector3(k, 1, k); } }
    float _hop, _drain = -1; int _last = -1;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var tile = AnnexKit.Mat("tilefloor.jpg", new Color(0.45f, 0.66f, 0.68f)); var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.6f); var dark = AnnexMesh.Solid(new Color(0.16f, 0.17f, 0.18f), 0.6f, 0.4f); var pipe = AnnexMesh.Solid(new Color(0.24f, 0.42f, 0.5f), 0.6f);
        foreach (float z in new[] { 3.0f, 7.8f, 12.6f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.86f, 0.96f, 1f), 1.7f, 10f);
        // tiled to shoulder height, a coping along the top
        foreach (int s in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(s * (hw - 0.02f), 0.75f, Depth / 2), new Vector3(0.04f, 1.5f, Depth - 0.02f), tile, 0.8f, false); Kit.Box(new Vector3(s * (hw - 0.03f), 1.53f, Depth / 2), new Vector3(0.06f, 0.06f, Depth - 0.02f), AnnexMesh.Solid(new Color(0.2f, 0.36f, 0.4f), 0.8f), 1f, false);
        }
        // the mains overhead, brackets, and the flange that goes
        foreach (var (x, r) in new[] { (-0.55f, 0.11f), (0.1f, 0.07f), (3.6f, 0.08f) })
        {
            AnnexMesh.Tube(Root, new[] { new Vector3(x, h - 0.32f, 0.02f), new Vector3(x, h - 0.32f, Depth - 0.02f) }, _ => r, x > 3 ? steel : pipe, 2, 14);
            for (float z = 1.5f; z < Depth; z += 3.15f) { Kit.Box(new Vector3(x, h - 0.12f, z), new Vector3(0.05f, 0.24f, 0.05f), dark, 1f, false); AnnexMesh.Torus(Root, new Vector3(x, h - 0.32f, z), r + 0.012f, 0.014f, dark, new Vector3(90, 0, 0)); }
        }
        _flange = new Node3D { Name = "Flange", Position = Flange }; Root.AddChild(_flange); foreach (float dz in new[] { -0.05f, 0.05f }) AnnexMesh.Cyl(_flange, new Vector3(0, 0, dz), 0.19f, 0.06f, steel, new Vector3(90, 0, 0));
        // its bolts, until they go; the water that jumps where it lands and where she comes up; the rings she makes first
        _bolts = Throws(6, () => { var n = new Node3D(); AnnexMesh.Cyl(n, Vector3.Zero, 0.016f, 0.09f, steel); AnnexMesh.Cyl(n, new Vector3(0, 0.05f, 0), 0.028f, 0.02f, steel); return n; }, 0.42f, true); _bolts.Hit = q => Hear("ev054_tink.wav", q, 9, Rnd(0.35f, 0.8f));
        var drop = new StandardMaterial3D { AlbedoColor = new Color(0.62f, 0.8f, 0.88f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f }; Node3D Drop() { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, Rnd(0.012f, 0.03f), drop, new Vector3(1, 1.4f, 1)); return n; }
        for (int i = 0; i < 4; i++) _splash[i] = Throws(9, Drop); _crown = Throws(26, Drop); for (int i = 0; i < _ring.Length; i++) _ring[i] = AnnexMesh.Torus(Root, new Vector3(0, 0.014f, 0), 0.5f, 0.012f, drop); foreach (var r in _ring) { r.Visible = false; r.Name = "Ring" + Array.IndexOf(_ring, r); }
        // floor drains: where the water will stand
        foreach (var d in Drains) { Kit.Box(d + new Vector3(0, 0.002f, 0), new Vector3(0.42f, 0.004f, 0.42f), steel, 1f, false); for (int k = -2; k <= 2; k++) Kit.Box(d + new Vector3(k * 0.07f, 0.0045f, 0), new Vector3(0.03f, 0.003f, 0.34f), dark, 1f, false); }
        // the wet each drain leaves on the tiles: where not to stand
        var wet = new StandardMaterial3D { AlbedoColor = new Color(0.02f, 0.1f, 0.13f, 0.62f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.08f, MetallicSpecular = 0.8f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        for (int i = 0; i < Drains.Length; i++) { _wet[i] = new Node3D { Name = "Wet" + i, Position = Drains[i] + new Vector3(0, 0.0105f, 0), Visible = false }; Root.AddChild(_wet[i]); _wet[i].AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(1.0f, 880 + i, 48, 0.004f), MaterialOverride = wet, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); }
        // the isolating valve, half way down on a riser
        float vx = -hw + 0.3f; AnnexMesh.Cyl(Root, new Vector3(vx, (h - 0.44f) / 2, 7.8f), 0.07f, h - 0.44f, pipe); AnnexMesh.Tube(Root, new[] { new Vector3(vx, h - 0.45f, 7.8f), new Vector3(vx + 0.03f, h - 0.36f, 7.8f), new Vector3(vx + 0.13f, h - 0.32f, 7.8f) }, _ => 0.07f, pipe, 14, 14); AnnexMesh.Cyl(Root, new Vector3((vx + 0.12f - 0.62f) / 2, h - 0.32f, 7.8f), 0.07f, -0.62f - vx - 0.12f, pipe, new Vector3(0, 0, 90)); foreach (float y in new[] { 0.6f, 2.3f }) Kit.Box(new Vector3(vx - 0.13f, y, 7.8f), new Vector3(0.24f, 0.06f, 0.1f), dark, 1f, false); Kit.Collider(new Vector3(vx, 1, 7.8f), new Vector3(0.2f, 2, 0.2f));
        foreach (float y in new[] { 0.04f, 0.95f, 1.35f }) AnnexMesh.Cyl(Root, new Vector3(vx, y, 7.8f), 0.11f, 0.05f, steel);
        AnnexMesh.Tube(Root, new[] { new Vector3(vx, 1.15f, 7.8f), new Vector3(vx + 0.18f, 1.15f, 7.8f) }, _ => 0.035f, steel, 2, 10); _wheel = Model("valve009", new Vector3(vx + 0.2f, 1.15f, 7.8f), 180, false, 0.7f);
        Click(new Vector3(vx + 0.24f, 1.15f, 7.8f), 2.0f, Shut); Kit.Plate("WASH-DOWN MAIN\nISOLATING VALVE", new Vector3(-hw + 0.045f, 1.98f, 8.5f), 90, 0.85f, AnnexPlates.Style.Caution);
        // what the corridor is for: hoses, basins, somebody's mop
        foreach (float z in new[] { 3.4f, 12.4f }) { var at = new Vector3(hw - 0.06f, 1.1f, z); Kit.Box(at + new Vector3(0.01f, 0, 0), new Vector3(0.03f, 0.62f, 0.62f), dark, 1f, false); for (int k = 0; k < 4; k++) AnnexMesh.Torus(Root, at + new Vector3(-0.02f - k * 0.045f, 0, 0), 0.24f - k * 0.012f, 0.024f, AnnexMesh.Solid(new Color(0.5f, 0.12f, 0.08f), 0.8f), new Vector3(0, 0, 90)); AnnexMesh.Cyl(Root, at + new Vector3(-0.08f, 0, 0), 0.09f, 0.22f, steel, new Vector3(0, 0, 90)); }
        foreach (float z in new[] { 5.6f, 6.6f, 9.4f, 10.4f }) Model("sink", new Vector3(hw - 0.36f, 0, z), 90, true); foreach (float z in new[] { 6.1f, 9.9f }) { Kit.Box(new Vector3(hw - 0.05f, 1.86f, z), new Vector3(0.02f, 0.62f, 1.7f), AnnexMesh.Solid(new Color(0.5f, 0.56f, 0.58f), 0.12f, 0.5f), 1f, false); Kit.Box(new Vector3(hw - 0.045f, 1.53f + 0.02f, z), new Vector3(0.09f, 0.03f, 1.74f), steel, 1f, false); } foreach (float z in new[] { 5.6f, 10.4f }) Model("bench144", new Vector3(-hw + 0.4f, 0, z < 7 ? 5.9f : 11.0f), -90, true); Model("mop116", new Vector3(-hw + 0.45f, 0, 2.6f), 200, true); Model("left167_cone", new Vector3(-hw + 0.7f, 0, 4.1f), 0, true); Model("left167_cone", new Vector3(-3.7f, 0, 13.6f), 25, true); Model("locker", new Vector3(hw - 0.3f, 0, 14.0f), 90, true);
        Kit.Plate("FLOOR MAY BE WET\nKEEP TO THE DRY", new Vector3(-hw + 0.045f, 1.98f, 3.2f), 90, 0.8f, AnnexPlates.Style.White); Kit.Plate("FLOOR MAY BE WET\nKEEP TO THE DRY", new Vector3(hw - 0.045f, 1.98f, 12.4f), -90, 0.8f, AnnexPlates.Style.White);
        // the burst, not yet
        _fall = new Node3D { Name = "Fall", Position = new Vector3(-0.55f, 0, 7.8f), Visible = false }; Root.AddChild(_fall);
        var water = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.78f, 0.85f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        // four strands hung from the break, each twisting for itself
        var form = new[] { (0f, 0f, 0.05f), (0.09f, 0.05f, 0.03f), (-0.07f, 0.07f, 0.025f), (0.03f, -0.1f, 0.035f) };
        for (int i = 0; i < 4; i++) { var (dx, dz, r) = form[i]; var s = _strand[i] = new Node3D { Name = "Strand" + i, Position = new Vector3(0, h - 0.4f, 0) }; _fall.AddChild(s); AnnexMesh.Tube(s, new[] { new Vector3(dx * 0.6f, 0, dz * 0.6f), new Vector3(dx * 1.4f, -h * 0.4f, dz * 1.4f), new Vector3(dx * 2.6f, 0.41f - h, dz * 2.6f) }, t => r * (1 + t * 0.8f), water, 10, 8); }
        _spray = AnnexFx.Steam(Root, new Vector3(-0.55f, 0.1f, 7.8f), new Vector3(0.35f, 0.03f, 0.35f), 14, 0.05f); _spray.Lifetime = 2.2f; _spray.Preprocess = 0; _spray.Emitting = false; _spray.Visible = false;
        _rush = Drone("ev054_fall.wav", new Vector3(-0.55f, 1.2f, 7.8f), 20, -3);
    }

    static readonly Vector3 Flange = new(-0.55f, 3.48f, 7.8f);
    Node3D _flange = null!; Flung _bolts = null!, _crown = null!; readonly Flung[] _splash = new Flung[4]; readonly MeshInstance3D[] _ring = new MeshInstance3D[5]; readonly Node3D[] _strand = new Node3D[4]; int _ringN, _splashN; float _t, _splashT, _flow, _flowTo; bool _burst;
    void Burst(bool on) { _flowTo = on ? 1 : 0; _rush.Want = on ? 1 : 0; _spray.Visible |= on; _spray.Emitting = on; }
    void Ripple(Vector3 at, float to, float len) { var r = _ring[_ringN++ % _ring.Length]; r.Position = at with { Y = 0.014f }; r.Visible = true; Move(len, u => { float k = 0.1f + to * 2 * (1 - (1 - u) * (1 - u)); r.Scale = new Vector3(k, 1, k); r.Transparency = u * u; }, () => r.Visible = false); }

    /// <summary>The fall itself: comes down from the break, never the same width twice, and throws up drops where it lands.</summary>
    protected override void Idle(float dt)
    {
        _t += dt; _flow = Mathf.MoveToward(_flow, _flowTo, dt / (_flowTo > 0 ? 0.35f : 0.9f)); _fall.Visible = _flow > 0.01f; if (!_fall.Visible) return;
        for (int i = 0; i < 4; i++) { float w = 1 + 0.22f * Mathf.Sin(_t * (11 + i * 3.1f) + i) + 0.12f * Mathf.Sin(_t * 27 + i * 2), f = Mathf.Clamp(_flow * 1.5f - i * 0.16f, 0.01f, 1); if (_flowTo < 1) w *= 0.25f + 0.75f * _flow; _strand[i].Scale = new Vector3(w, _flowTo > 0 ? f : 1, w); _strand[i].Rotation = new Vector3(0.012f * Mathf.Sin(_t * 5 + i), _t * (1.7f + i * 0.4f), 0.012f * Mathf.Cos(_t * 6 + i)); }
        if (_flow > 0.7f && (_splashT -= dt) <= 0) { _splashT = 0.14f; var at = new Vector3(-0.55f + Rnd(-0.12f, 0.12f), 0.03f, 7.8f + Rnd(-0.12f, 0.12f)); _splash[_splashN++ % 4].Go(at, 2.3f, 1.2f); if (_splashN % 3 == 0) Ripple(at, 0.9f, 0.9f); }
    }

    protected override void Begin()
    {
        _drain = -1; _last = -1; _hop = 1.8f; _burst = false; _ct = -1; Hear("ev054_strain.wav", Flange, 22);
        // it takes the strain, and takes it, and doesn't
        Move(2.6f, u => _flange.Position = Flange + new Vector3(Rnd(-1, 1), Rnd(-1, 1) - u, Rnd(-1, 1) * 0.5f) * 0.014f * u * u, Break);
        Say("Overhead, a pipe is groaning.", 3);
    }
    void Break()
    {
        if (Now != Phase.Running || It is not { } it) return; _burst = true; _from = T; Burst(true); Hear("ev054_burst.wav", Flange, 30); _bolts.Go(Flange + Vector3.Down * 0.15f, 1.6f, 2.6f); Move(0.8f, u => _flange.Position = Flange + new Vector3(0, -0.035f * Back(u, 4), 0)); if (DistTo2D(Flange) < 9) Player.CameraShake = Mathf.Max(Player.CameraShake, 2.5f);
        var at = new List<Vector3>(); foreach (var d in Drains) at.Add(W(d)); _pools = it.EvPools(at); Spread();
        Say("A flange lets go overhead, and water comes down across the corridor. It's welling up out of the drains, too.", 5);
    }
    float _from, _ct = -1, _rise; const float Cycle = 3.3f;
    /// <summary>The nearest drains brim first.</summary>
    void Spread() { for (int i = 0; i < Drains.Length; i++) { float k = Mathf.Max(0.04f, Ease((T - _from - 0.14f * Drains[i].DistanceTo(Flange with { Y = 0 })) / 2.4f)); k *= 1 + 0.02f * Mathf.Sin(_t * 2.1f + i); if (i < _pools.Count && GodotObject.IsInstanceValid(_pools[i])) _pools[i].Scale = new Vector3(k, 1, k); _wet[i].Visible = true; _wet[i].Scale = new Vector3(k, 1, k); } }

    void Shut()
    {
        if (Now != Phase.Running || _drain >= 0) { Say(_drain >= 0 || Now == Phase.Over ? "The valve is hard shut." : "The wheel is stiff. The main is under pressure, and nothing's leaking.", 3); return; }
        if (!_burst) { Say("The wheel is stiff. The main is under pressure, and it's groaning.", 3); return; }
        // hand over hand: five pulls, each a little less
        _drain = 0; Hear("ev054_wheel.wav", new Vector3(-4.0f, 1.15f, 7.8f), 16); float was = 0; Move(2.6f, u => { float a = 0; for (int i = 0; i < 5; i++) a += Ease(u * 5.2f - i) * (1.25f - 0.12f * i); _wheel.RotateObjectLocal(Vector3.Forward, a - was); was = a; });
        After(1.0f, () => Burst(false)); After(1.2f, () => Hear("ev054_drain.wav", new Vector3(0, 0.1f, 7.8f), 22)); Say("The wheel goes round, and round, and stops. The drains begin to swallow.", 5);
    }

    protected override bool Run(float dt, float ft)
    {
        var it = It; if (it == null) return false;
        if (!_burst) return true;
        if (_drain >= 0)
        {
            // it all goes back down, turning; and she with it
            _drain += dt; float k = Mathf.Max(0.02f, 1 - Ease((_drain - 1.2f) / 3.3f)); foreach (var p in _pools) if (GodotObject.IsInstanceValid(p)) { p.Scale = new Vector3(k, 1, k); p.RotateY(dt * (1 - k) * 5); } Wet(k); _rise = Mathf.Min(_rise, k * (0.9f + 0.1f * Mathf.Sin(_t * 17))); it.EvRise(_rise);
            if (_drain > 2.2f && it.EvHolds) { it.EvLetGo(); Hear("ev054_drop_0.wav", PlayerLocal with { Y = 0.1f }, 16); _crown.Go(PlayerLocal with { Y = 1.0f }, 1.2f, 1.6f); Say("The water round you slackens, and falls. You can breathe.", 4); }
            if (_drain < 4.7f) return true; SayNear(W(new Vector3(0, 0, 7.8f)), "She reaches for you with an arm that has nothing left to be made of. Then it's a wet floor.", 5); return false;
        }
        Spread();
        if (it.EvHolds) { _ct = -1; _hop = 0.8f; return true; }
        // rings on the water nearest you; she comes up through them, turning; stands and sways; and falls to pieces. Then the next
        if (_ct < 0)
        {
            if ((_hop -= dt) > 0) return true;
            int best = 0; float bd = float.MaxValue; for (int i = 0; i < Drains.Length; i++) { if (i == _last) continue; float d = DistTo2D(Drains[i]); if (d < bd) { bd = d; best = i; } }
            _last = best; _ct = 0; it.EvMove(best); it.EvRise(_rise = 0); var c = Drains[best]; Hear($"ev054_rise_{Rand(0, 2)}.wav", c, 18); for (int i = 0; i < 3; i++) After(i * 0.24f, () => Ripple(c, 0.75f, 0.9f)); After(0.75f, () => _crown.Go(c + Vector3.Up * 0.05f, 3.0f, 0.9f)); return true;
        }
        float t0 = _ct; _ct += dt; _rise = _ct < 0.6f ? 0.05f * Ease(_ct / 0.6f) : _ct < Cycle - 0.45f ? 0.05f + 0.93f * Back((_ct - 0.6f) / 0.95f, 1.3f) : 0.98f * (1 - In2((_ct - Cycle + 0.45f) / 0.42f)); it.EvRise(Mathf.Max(0, _rise));
        if (t0 < Cycle - 0.22f && _ct >= Cycle - 0.22f) { var c = Drains[_last]; Hear($"ev054_drop_{Rand(0, 1)}.wav", c, 18); _crown.Go(c + Vector3.Up * 0.5f, 1.4f, 1.7f); Ripple(c, 1.0f, 1.1f); }
        if (_ct >= Cycle) { _ct = -1; _hop = Rnd(0.15f, 0.5f); }
        return true;
    }

    protected override void End(bool left) { bool dry = _drain >= 0; It?.EvEnd(dry); if (dry) { Burst(false); Wet(0); } else if (!_burst) { Still(); Burst(false); } }
    protected override void Aftermath() => Burst(false);
    protected override void Again() { It?.EvEnd(true); Burst(false); Wet(0); _drain = -1; _burst = false; _flange.Position = Flange; _bolts.Hide(); }
    protected override void TestStep(int step, string arg, Action<float> to) { if (step == 6) to(5.4f); if (step == 12 && !arg.Contains("grab")) Shut(); if (step == 10 && arg.Contains("grab")) Player.Teleport(W(Drains[3] + Vector3.Up * 0.7f), 0); if (step == 13 && arg.Contains("free")) Shut(); }
}
