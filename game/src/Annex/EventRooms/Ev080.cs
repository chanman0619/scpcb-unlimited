using System;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-080's event room. Its ability: it exists in darkness, and looking at it puts you to sleep. The lamps of a long corridor fail one by one
/// towards you, and it walks in the dark behind them, a lamp's length at a time. Watch where it is and your eyes close; don't, and
/// you can't tell how near. The breaker half way down throws the lamps back on, and where it's light it isn't there. They hold for some
/// seconds and begin to fail again, from the other end.
/// </summary>
public sealed class Ev080 : EventRoom
{
    public override string Scp => "080";
    const int Bays = 6; const float Bay = 2.6f;
    Scp080? It => Its<Scp080>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    readonly OmniLight3D[] _lamp = new OmniLight3D[Bays]; readonly MeshInstance3D[] _tube = new MeshInstance3D[Bays]; readonly float[] _flick = new float[Bays];
    StandardMaterial3D _on = null!; readonly StandardMaterial3D[] _mat = new StandardMaterial3D[Bays]; readonly float[] _glow = new float[Bays], _heat = new float[Bays]; Fader _lull = null!; Flung _sparks = null!; float _t, _since = 99; Node3D _handle = null!; MeshInstance3D _pilot = null!;
    bool _farSide; int _dark; float _next, _hold; int _throws;
    static readonly Vector3 Breaker = new(-4.42f, 1.45f, 6.5f);

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var rib = AnnexMesh.Solid(new Color(0.36f, 0.38f, 0.41f), 0.8f); var steel = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.46f), 0.6f, 0.4f);
        _on = AnnexMesh.Solid(new Color(1f, 0.97f, 0.88f), 0.5f, 0, 2.2f); for (int i = 0; i < Bays; i++) _glow[i] = 1;
        for (int i = 0; i < Bays; i++)
        {
            float z = Bay * (i + 0.5f);
            _lamp[i] = Kit.Light(new Vector3(0, h - 0.2f, z), new Color(1f, 0.95f, 0.85f), 1.55f, 5.4f, false, false); _lamp[i].Name = "Bay" + i;
            Kit.Box(new Vector3(0, h - 0.04f, z), new Vector3(1.5f, 0.08f, 0.3f), steel, 1f, false); _tube[i] = new MeshInstance3D { Name = "Tube" + i, Mesh = new BoxMesh { Size = new Vector3(1.36f, 0.03f, 0.18f) }, MaterialOverride = _mat[i] = (StandardMaterial3D)_on.Duplicate(), Position = new Vector3(0, h - 0.095f, z) }; Root.AddChild(_tube[i]);
            Kit.Plate($"BAY {i + 1}", new Vector3(hw - 0.006f, 2.85f, z), -90, 0.5f, AnnexPlates.Style.Steel);
            // ribs between the bays: each is a room of light of its own
            if (i > 0) { float zz = Bay * i; foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (hw - 0.17f), h / 2, zz), new Vector3(0.34f, h - 0.01f, 0.26f), rib, 1f, true); Kit.Box(new Vector3(0, h - 0.2f, zz), new Vector3(Width - 0.7f, 0.39f, 0.22f), rib, 1f, false); }
        }
        // the breaker: its cabinet, a handle to throw, a pilot lamp of its own that stays on in the dark
        Kit.Box(Breaker + new Vector3(0, 0, 0), new Vector3(0.15f, 0.9f, 0.62f), AnnexMesh.Solid(new Color(0.55f, 0.5f, 0.2f), 0.7f), 1f, false); Kit.Box(Breaker + new Vector3(0.085f, 0, 0), new Vector3(0.02f, 0.78f, 0.5f), AnnexMesh.Solid(new Color(0.63f, 0.57f, 0.24f), 0.7f), 1f, false);
        _handle = new Node3D { Name = "Handle", Position = Breaker + new Vector3(0.11f, -0.05f, 0.08f) }; Root.AddChild(_handle); AnnexMesh.Box(_handle, new Vector3(0.05f, 0.14f, 0), new Vector3(0.045f, 0.3f, 0.05f), AnnexMesh.Solid(new Color(0.6f, 0.08f, 0.06f), 0.6f)); AnnexMesh.Cyl(_handle, Vector3.Zero, 0.05f, 0.12f, steel, new Vector3(90, 0, 0));
        _pilot = AnnexMesh.Ball(Root, Breaker + new Vector3(0.1f, 0.3f, -0.14f), 0.03f, AnnexMesh.Solid(new Color(0.3f, 1f, 0.4f), 0.4f, 0, 2.5f)); AnnexMesh.Tube(Root, new[] { Breaker + new Vector3(-0.01f, 0.45f, 0), new Vector3(-hw + 0.06f, h - 0.02f, 6.5f) }, _ => 0.03f, steel, 2, 8);
        ClickBox(Breaker + new Vector3(0.1f, 0, 0), new Vector3(0.1f, 0.48f, 0.34f), 2.2f, Throw); Kit.Plate("CORRIDOR LIGHTING\nRESET", new Vector3(-hw + 0.006f, 2.15f, 6.5f), 90, 0.62f, AnnexPlates.Style.Caution);
        Kit.Plate("LIGHTS TO BE KEPT ON\nIF THEY FAIL, DO NOT LOOK FOR WHY", new Vector3(-hw + 0.006f, 1.75f, 1.35f), 90, 0.95f, AnnexPlates.Style.White); Kit.Plate("LIGHTS TO BE KEPT ON\nIF THEY FAIL, DO NOT LOOK FOR WHY", new Vector3(-hw + 0.006f, 1.75f, 14.3f), 90, 0.95f, AnnexPlates.Style.White);
        var spark = AnnexMesh.Solid(new Color(1f, 0.75f, 0.35f), 0.5f, 0, 5f); _sparks = Throws(12, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.009f, spark, new Vector3(1, 2.2f, 1)); return n; }, 0.35f); _lull = Drone("ev080_lull.wav", new Vector3(0, 1.8f, Depth / 2), 26, 0);
        // beds: this was a sleep study
        foreach (var (x, z, y) in new[] { (hw - 0.62f, 3.9f, 0f), (hw - 0.62f, 11.7f, 180f) }) { Model("bench144", new Vector3(x + 0.15f, 0, z), 90, true); }
        Model("cabinet041", new Vector3(-hw + 0.4f, 0, 3.9f), -90, true); Model("left167_chair", new Vector3(-hw + 0.6f, 0, 11.2f), -70, true); Model("bed", new Vector3(hw - 0.75f, 0, 6.5f), 0, true); Model("bed", new Vector3(hw - 0.75f, 0, 9.1f), 0, true); Model("clipboard131", new Vector3(hw - 0.45f, 0.93f, 3.7f), 60);  Model("trolley150", new Vector3(-hw + 0.55f, 0, 12.3f), 90, true);
    }

    /// <summary>A lamp goes the way old tubes do: white, orange, a stutter, and an ember that takes a second to go out.</summary>
    void Lamp(int i, bool on) { _lamp[i].Visible = on; if (on) { _glow[i] = 1; _heat[i] = 0; } }
    protected override void Idle(float dt)
    {
        _t += dt; _since += dt; float want = 0; if (Now == Phase.Running) { want = _dark / (float)Bays; if (It is { } it) want = Mathf.Max(want, it.EvSleep); } _lull.Want = want; _pilot.Visible = Now != Phase.Running || _dark == 0 || Mathf.PosMod(_t, 0.9f) < 0.6f;
        for (int i = 0; i < Bays; i++)
        {
            bool on = _lamp[i].Visible; float w = 1;
            if (on && _flick[i] > 0) { _flick[i] -= dt; _heat[i] = Mathf.Min(1, _heat[i] + dt * 1.1f); w = Mathf.Sin(_t * 53 + i) + Mathf.Sin(_t * 31.7f) > 0.3f ? 0.12f : Rnd(0.55f, 1.1f); if (_flick[i] <= 0) _heat[i] = 0; }
            _glow[i] = on ? w : Mathf.Max(0, _glow[i] - dt * 0.9f); float g = on ? _glow[i] : 0.35f * _glow[i] * _glow[i]; var c = new Color(1f, 0.97f, 0.88f).Lerp(new Color(1f, 0.42f, 0.14f), on ? _heat[i] * 0.7f : 1);
            _mat[i].EmissionEnergyMultiplier = 2.2f * g; _mat[i].Emission = c; _mat[i].AlbedoColor = new Color(0.2f, 0.2f, 0.21f).Lerp(c, Mathf.Min(1, g)); _lamp[i].LightEnergy = 1.55f * w; _lamp[i].LightColor = new Color(1f, 0.95f, 0.85f).Lerp(new Color(1f, 0.55f, 0.25f), _heat[i] * 0.7f);
        }
    }
    int At(int k) => _farSide ? Bays - 1 - k : k;     // the k-th bay from the side they're failing from

    protected override void Begin() { _throws = 0; _farSide = !Far; _dark = 0; _next = 0.4f; _hold = 0; _over = -1; It!.EvPlace(W(new Vector3(0, 0, Far ? 0.5f : Depth - 0.5f))); It!.EvShow(false); int b = At(0); _flick[b] = 1.5f; _next = 1.5f; Hear("ev080_fizz_0.wav", LampAt(b), 20); }
    float _over = -1; Vector3 LampAt(int b) => new(0, 3.6f, Bay * (b + 0.5f)); void Handle(float to, float len) { float a = _handle.Rotation.Z; Move(len, u => _handle.Rotation = new Vector3(0, 0, Mathf.Lerp(a, to, len < 0.3f ? In2(u) : Back(u, 3)))); }

    void Throw()
    {
        if (Now != Phase.Running) { Say("The breaker is set. All six bays are lit.", 3); return; }
        if (_dark == 0) { Say("The lamps are on already. For now.", 3); return; }
        _throws++; Handle(0, 0.16f); Hear("ev080_throw.wav", Breaker, 26); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.2f);
        // from the breaker outwards, one after another; and what was standing in the dark goes flat, and out, like something pulled off a hook
        int near = (int)(Breaker.Z / Bay); for (int i = 0; i < Bays; i++) { int b = i; _flick[b] = 0; After(0.16f + 0.09f * Mathf.Abs(b - near), () => { Lamp(b, true); _flick[b] = 0.55f; }); }
        if (It is { } it) Move(0.42f, u => it.EvScale = new Vector3(1 + 1.4f * u, Mathf.Max(0.03f, 1 - In2(u)), 1 - 0.9f * u), () => { it.EvShow(false); it.EvReach = 0; it.EvPlace(W(new Vector3(0, 0, _farSide ? Depth - 0.5f : 0.5f))); it.EvShow(false); it.EvScale = Vector3.One; });
        _farSide = PlayerLocal.Z < Depth / 2; _dark = 0; _next = _hold = 7.5f; if (_throws >= 2) _over = 1.4f;
        Say(_throws == 1 ? "The lamps come up all together. There was something in the corridor with you. There isn't now." : "The lamps come up, and steady.", 5);
    }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; if (_over > 0) return (_over -= dt) > 0;   // (set twice, it holds)
        it.EvStepped = k => Hear($"ev080_step_{k}.wav", L(it.EvBody) with { Y = 0.3f }, 16);
        if ((_next -= dt) <= 0 && _dark < Bays)
        {
            int b = At(_dark++); _flick[b] = 0; Lamp(b, false); Hear($"ev080_out_{_dark % 2}.wav", LampAt(b), 24); _sparks.Go(LampAt(b) + new Vector3(Rnd(-0.5f, 0.5f), -0.1f, 0), 0.7f, 1.3f); _next = _dark == 1 ? 2.4f : 2.0f; Handle(-0.5f * _dark / Bays - 0.2f, 0.5f);
            if (_dark < Bays) { int n = At(_dark); float wait = _next; After(wait - 1.35f, () => { if (Now != Phase.Running || _dark == 0 || !_lamp[n].Visible) return; _flick[n] = 1.6f; Hear($"ev080_fizz_{Rand(0, 1)}.wav", LampAt(n), 18); }); }
            // the first time: it stands up out of the shadow on the floor
            it.EvShow(true); if (_dark == 1) Move(1.7f, u => it.EvScale = new Vector3(Mathf.Lerp(1.7f, 1, Ease(u)), Mathf.Max(0.03f, Back(u, 1.2f)), Mathf.Lerp(1.7f, 1, Ease(u))));
            it.EvGo(W(new Vector3(0, 0, Bay * (b + 0.5f)))); if (_dark == 1) SayNear(W(PlayerLocal), "At the other end of the corridor, a lamp goes out.", 4); if (_dark == Bays) Say("The last one goes. Only the breaker's pilot lamp is left. Your eyelids are very heavy.", 5);
        }
        // and near enough, it puts out its hands
        it.EvReach = _dark > 0 && it.EvBody.DistanceTo(Player.GlobalPosition) < 4.6f ? 1 : 0;
        // all dark: it comes to where you are, and stands there
        if (_dark == Bays) it.EvGo(Player.GlobalPosition with { Y = it.EvBody.Y });
        return true;
    }

    protected override void End(bool left) { Still(); It?.EvEnd(); for (int i = 0; i < Bays; i++) { Lamp(i, true); _flick[i] = 0; } _handle.Rotation = Vector3.Zero; _lull.Want = 0; }
    protected override void Again() => End(true);
    protected override void TestStep(int step, string arg, Action<float> to) { if (step == 8) to(6.6f); if (step == 14 && !arg.Contains("wait")) Throw(); if (step == 32) Throw(); GD.Print($"[evtest] 080 dark {_dark}/{Bays} next {_next:0.0} at {L(It!.EvBody):0.0}"); }
}
