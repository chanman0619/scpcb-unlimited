using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-023's event room. Its ability: it walks in a straight line through whatever is there, burning a way, and to meet its eyes is to die of it.
/// The corridor wall ticks like an oven, and glows, in the shape of what's behind it. It walks through, stops in the middle, and its head comes round:
/// look at the floor. It goes on through the other wall. It crosses again, further on. And the third time it comes straight down the corridor, looking.
/// </summary>
public sealed class Ev023 : EventRoom
{
    public override string Scp => "023"; public override string Zone => "HCZ";
    Scp023? It => Its<Scp023>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    static readonly float[] Cz = { 6.0f, 9.6f };
    /// <summary>A place in a wall it comes or goes by: how hot it is, and whether it has ever been.</summary>
    sealed class Spot { public ShaderMaterial M = null!; public MeshInstance3D N = null!; public OmniLight3D L = null!; public Vector3 At; public float Heat, Want, Rate = 1, Soot; public bool Char; }
    static Shader? _hot;
    /// <summary>A wall with a dog coming through it: a chest, a head above it with ears, two legs; heat spreads out from it unevenly, along the grain of the
    /// concrete, from dull red to white, and leaves it black.</summary>
    internal const string Hot3 = @"shader_type spatial; render_mode depth_draw_never, shadows_disabled;
uniform float heat = 0.0; uniform float soot = 0.0; uniform float t = 0.0; uniform float seed = 0.0; uniform float lo = -9.0; uniform float hi = 9.0;
float h2(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7)) + seed) * 43758.5453); }
float n2(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y); }
float fbm(vec2 p){ return 0.5 * n2(p) + 0.27 * n2(p * 2.1 + 3.0) + 0.15 * n2(p * 4.3 + 7.0) + 0.08 * n2(p * 9.1); }
float blob(vec2 p, vec2 c, vec2 r){ return (length((p - c) / r) - 1.0) * min(r.x, r.y); }
float smin(float a, float b, float k){ float h = clamp(0.5 + 0.5 * (b - a) / k, 0.0, 1.0); return mix(b, a, h) - k * h * (1.0 - h); }
void fragment(){
  vec2 p = (UV - 0.5) * vec2(2.2, 2.6); p.y = -p.y;
  float d = blob(p, vec2(0.0, -0.02), vec2(0.2, 0.33)); d = smin(d, blob(p, vec2(0.0, 0.36), vec2(0.16, 0.17)), 0.12);
  for (int s = -1; s <= 1; s += 2) { d = smin(d, blob(p, vec2(float(s) * 0.13, -0.62), vec2(0.06, 0.42)), 0.07); d = smin(d, blob(p, vec2(float(s) * 0.12, 0.55), vec2(0.035, 0.12)), 0.04); }
  float g = fbm(p * vec2(4.0, 5.0)) - 0.5, crackle = 1.0 - smoothstep(0.0, 0.06, abs(fbm(p * 6.0 + 11.0) - 0.5));
  float reach = 0.05 + 0.42 * heat, x = clamp(1.0 - (d + g * 0.34) / reach, 0.0, 1.6), k = x * x * heat * heat * (1.0 + 0.13 * sin(t * 11.0 + p.y * 7.0) + 0.1 * g * sin(t * 5.0));
  k += crackle * smoothstep(0.55, 0.0, d + g * 0.2) * heat * heat * 0.35;
  vec3 c = vec3(1.0, 0.09, 0.012) * smoothstep(0.0, 0.5, k) + vec3(0.6, 0.38, 0.03) * smoothstep(0.35, 1.0, k) + vec3(0.6, 0.6, 0.4) * smoothstep(0.9, 1.9, k);
  float s0 = soot * smoothstep(0.4, -0.02, d + g * 0.42);
  ALBEDO = vec3(0.018, 0.016, 0.015) * (0.7 + 0.8 * fbm(p * 14.0)); ROUGHNESS = 1.0; EMISSION = c * (0.6 + 2.4 * k); ALPHA = clamp(max(s0 * 0.94, smoothstep(0.02, 0.35, k)), 0.0, 1.0) * smoothstep(1.0, 0.82, max(abs(UV.x - 0.5), abs(UV.y - 0.5)) * 2.0) * smoothstep(lo, lo + 0.06, p.x) * (1.0 - smoothstep(hi - 0.06, hi, p.x));
}";
    readonly Dictionary<(int side, int i), Spot> _spots = new(); Fader _heat = null!; Flung _embers = null!, _chips = null!;
    int _st; float _stT, _t, _lane; bool _told, _burst, _outAgain, _steps;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var pipe = AnnexMesh.Solid(new Color(0.33f, 0.2f, 0.16f), 0.8f); var dark = AnnexMesh.Solid(new Color(0.13f, 0.12f, 0.12f), 0.95f); var red = AnnexMesh.Solid(new Color(0.55f, 0.08f, 0.06f), 0.75f); var steel = AnnexMesh.Solid(new Color(0.4f, 0.41f, 0.43f), 0.6f, 0.3f);
        foreach (float z in new[] { 1.9f, 7.8f, 13.7f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.93f, 0.82f), z is > 5 and < 10 ? 1.1f : 1.5f, 9f);
        for (int i = 0; i < 2; i++) foreach (int s in new[] { -1, 1 })
        {
            var sp = new Spot { At = new Vector3(s * (hw - 0.012f), 0.92f, Cz[i]) }; sp.M = new ShaderMaterial { Shader = _hot ??= new Shader { Code = Hot3 } }; sp.M.SetShaderParameter("seed", i * 3.7f + s);
            sp.N = new MeshInstance3D { Name = $"Burn{(s < 0 ? "L" : "R")}{i}", Mesh = new QuadMesh { Size = new Vector2(2.2f, 2.6f) }, MaterialOverride = sp.M, Position = new Vector3(s * (hw - 0.012f), 1.05f, Cz[i]), RotationDegrees = new Vector3(0, -90 * s, 0), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; Root.AddChild(sp.N);
            sp.L = Kit.Light(sp.At + new Vector3(-s * 0.55f, 0.15f, 0), new Color(1f, 0.42f, 0.12f), 0, 5.5f, false, false); sp.L.Name = $"Glow{(s < 0 ? "L" : "R")}{i}"; sp.L.Visible = false; _spots[(s, i)] = sp;
        }
        // it has been this way before: two old lines burnt across the floor, a wall patched with steel
        foreach (var (z, a) in new[] { (3.6f, 7f), (12.2f, -5f) }) { for (int k = 0; k < 11; k++) Kit.Box(new Vector3(-4.1f + k * 0.82f, 0.002f, z + (k - 5) * 0.82f * Mathf.Tan(Mathf.DegToRad(a))), new Vector3(0.46f, 0.004f, 0.24f), dark, 1f, false, null, a * 3 + k * 31 % 17); foreach (int s in new[] { -1, 1 }) { float zz = z + s * 5 * 0.82f * Mathf.Tan(Mathf.DegToRad(a)); Kit.Box(new Vector3(s * (hw - 0.02f), 0.95f, zz), new Vector3(0.04f, 1.9f, 1.25f), steel, 1f, false); foreach (float y in new[] { 0.12f, 0.95f, 1.78f }) foreach (int q in new[] { -1, 1 }) AnnexMesh.Ball(Root, new Vector3(s * (hw - 0.045f), y, zz + q * 0.54f), 0.022f, dark); } }
        foreach (int s in new[] { -1, 1 }) foreach (float y in new[] { 3.05f, 3.3f }) { AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.16f), y, 7.8f), y > 3.1f ? 0.07f : 0.05f, 15.5f, pipe, new Vector3(90, 0, 0), 14); for (int k = 0; k < 6; k++) Kit.Box(new Vector3(s * (hw - 0.09f), y, 1.3f + k * 2.6f), new Vector3(0.18f, 0.2f, 0.05f), steel, 1f, false); }
        Kit.Plate("SCP-023 CROSSES HERE\nSTAND ASIDE. IT WILL NOT\nLOOK AT THE FLOOR UNTIL IT HAS GONE", new Vector3(-hw + 0.006f, 1.85f, 1.5f), 90, 1.1f, AnnexPlates.Style.Danger); Kit.Plate("SCP-023 CROSSES HERE\nSTAND ASIDE. IT WILL NOT\nLOOK AT THE FLOOR UNTIL IT HAS GONE", new Vector3(hw - 0.006f, 1.85f, 14.1f), -90, 1.1f, AnnexPlates.Style.Danger);
        // sand, and what's kept for putting people out
        foreach (float z in new[] { 1.5f, 1.95f, 2.4f }) { AnnexMesh.Cyl(Root, new Vector3(hw - 0.3f, 0.19f, z), 0.13f, 0.38f, red, null, 18, 0.17f); AnnexMesh.Cyl(Root, new Vector3(hw - 0.3f, 0.385f, z), 0.155f, 0.02f, AnnexMesh.Solid(new Color(0.62f, 0.53f, 0.36f), 1f), null, 18); } Model("cabinet041", new Vector3(-hw + 0.4f, 0, 13.9f), -90, true); Model("bench144", new Vector3(hw - 0.4f, 0, 7.8f), 90, true);
        _heat = Drone("ev023_heat.wav", new Vector3(0, 1, 7.8f), 22, 0); var coal = AnnexMesh.Solid(new Color(1f, 0.45f, 0.1f), 0.6f, 0, 4f); var conc = AnnexMesh.Solid(new Color(0.2f, 0.18f, 0.17f), 1f);
        _embers = Throws(22, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.011f, coal); return n; }, 0.3f); _chips = Throws(14, () => { var n = new Node3D(); AnnexMesh.Box(n, Vector3.Zero, new Vector3(0.06f, 0.035f, 0.05f), conc); return n; }, 0.2f, true);
    }

    protected override void Idle(float dt)
    {
        _t += dt; float most = 0; Vector3 at = new(0, 1, 7.8f);
        foreach (var s in _spots.Values)
        {
            s.Heat = Mathf.MoveToward(s.Heat, s.Want, dt * s.Rate); if (s.Want > s.Heat - 0.001f && s.Heat > most) { most = s.Heat; at = s.At; } if (s.Heat > 0.02f) s.Char = true; float q = s.Heat, fl = 1 + 0.12f * Mathf.Sin(_t * 13 + s.At.Z) + 0.08f * Mathf.Sin(_t * 29);
            Look(s);
            s.L.Visible = q > 0.02f; s.L.LightEnergy = 2.6f * q * q * fl;
        }
        _heat.Want = most; if (_heat.S != null && most > 0) _heat.S.Position = at;
    }
    void Look(Spot s) { if (s.Heat > 0.05f) s.Soot = Mathf.Max(s.Soot, s.Heat); s.N.Visible = s.Char; if (!s.Char) return; s.M.SetShaderParameter("heat", s.Heat); s.M.SetShaderParameter("soot", s.Soot); s.M.SetShaderParameter("t", _t); }
    // (a joined player's machine has the quads and the lights; how hot they are goes over with the rest)
    protected override void Tell() { Send(0, _spots[(-1, 0)].Heat, _spots[(1, 0)].Heat, _spots[(-1, 1)].Heat); Send(1, _spots[(1, 1)].Heat, 0, 0); }
    protected override void Hears(bool running) { _t += 1 / 70f; var a = Told(0); foreach (var (k, h) in new[] { ((-1, 0), a.X), ((1, 0), a.Y), ((-1, 1), a.Z), ((1, 1), Told(1).X) }) { var s = _spots[k]; s.Heat = running ? h : 0; if (s.Heat > 0.02f) s.Char = true; Look(s); } }
    int Side(int crossing) => (crossing == 0) == Far ? 1 : -1; int Row(int crossing) => Far ? 1 - crossing : crossing;
    Spot Way(int crossing, bool into) => _spots[(into ? Side(crossing) : -Side(crossing), Row(crossing))];
    void Hot(Spot s, float over) { s.Want = 1; s.Rate = 1 / over; }
    void Step(int s) { _st = s; _stT = 0; _burst = _outAgain = false; }

    protected override void Begin() { _told = _steps = false; Step(0); Hot(Way(0, true), 2.9f); }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float hw = Width / 2; float s0 = _stT; _stT += dt; var eye = Player.Camera.GlobalPosition; bool alive = Player.KillTimer >= 0;
        if (!_told && T > 0.9f) { _told = true; Say("The wall ahead is ticking, like an oven warming up.", 4); }
        void Through(Spot w, bool from) { Hear("ev023_burst.wav", w.At, 26); _embers.Go(w.At + new Vector3(-Mathf.Sign(w.At.X) * 0.15f, 0.3f, 0), 3.0f, 2.0f); _chips.Go(w.At + new Vector3(-Mathf.Sign(w.At.X) * 0.1f, 0.2f, 0), 2.2f, 1.6f); Player.CameraShake = Mathf.Max(Player.CameraShake, from ? 1.8f : 0.9f); }
        void Cross(int n) { float z = Cz[Row(n)]; int sd = Side(n); it.EvWalk(W(new Vector3(sd * (hw + 1.9f), 0, z)), W(new Vector3(-sd * (hw + 1.9f), 0, z))); }
        // its claws on the concrete: a wolf's four beats
        if (_st is 1 or 3 or 5 && it.EvPace > 0 && (int)((_stT) / 0.31f) != (int)(s0 / 0.31f)) Hear($"ev023_claw_{Rand(0, 2)}.wav", L(it.EvBody) with { Y = 0.1f }, 14, 0.8f);
        switch (_st)
        {
            case 0: if (_stT > 2.9f) { Step(1); Cross(0); } break;
            case 1:
            {
                float mid = hw + 1.9f; if (!_burst && it.EvWent > 0.55f) { _burst = true; Through(Way(0, true), true); } if (it.EvWent > 3.4f) { Way(0, true).Want = 0; Way(0, true).Rate = 0.16f; }
                // in the middle it stops, and it looks
                if (it.EvWent >= mid - 0.1f && _look < 4.4f) { if (_look == 0) { it.EvPace = 0; it.EvSnarl = 1; Say("It stops. Its head starts to come round.", 3); } if (_look < 0.9f && _look + dt >= 0.9f) Hear("ev023_growl.wav", L(it.EvBody) with { Y = 1 }, 18); _look += dt; if (alive) it.EvLook = eye; if (_look >= 4.4f) { it.EvPace = 1.15f; it.EvLook = null; it.EvSnarl = 0; } }
                if (it.EvWent > 2 * mid - 4.2f && !_outAgain) { _outAgain = true; Hot(Way(0, false), 1.5f); } if (_outAgain && s0 < 900 && it.EvWent > 2 * mid - 3.2f && Way(0, false).Heat > 0.99f && !_steps) { _steps = true; Through(Way(0, false), false); }
                if (it.EvThere) { Way(0, false).Want = 0; Way(0, false).Rate = 0.16f; Step(2); _steps = false; }
                break;
            }
            // again, further on, the other way; it doesn't stop
            case 2: if (_stT > 1.3f && s0 <= 1.3f) Hot(Way(1, true), 2.0f); if (_stT > 3.3f) { Step(3); Cross(1); it.EvPace = 1.7f; } break;
            case 3:
                if (!_burst && it.EvWent > 0.55f) { _burst = true; Through(Way(1, true), true); } if (it.EvWent > 3.4f) { Way(1, true).Want = 0; Way(1, true).Rate = 0.16f; }
                if (it.EvWent > 7.2f && !_outAgain) { _outAgain = true; Hot(Way(1, false), 1.1f); } if (_outAgain && !_steps && Way(1, false).Heat > 0.99f) { _steps = true; Through(Way(1, false), false); }
                if (it.EvThere) { Way(1, false).Want = 0; Way(1, false).Rate = 0.16f; Step(4); }
                break;
            // and down the middle of the corridor
            case 4: if (_stT > 1.6f) { _lane = Mathf.Clamp(PlayerLocal.X, -0.7f, 0.7f); it.EvWalk(W(new Vector3(_lane, 0, In(0, Depth + 1.2f).Z)), W(new Vector3(_lane, 0, In(0, -1.6f).Z))); it.EvPace = 1.25f; it.EvSnarl = 0.7f; Step(5); Hear("ev023_growl.wav", In(0, Depth - 0.5f, 1), 24); Say("Something is walking down the corridor towards you, in a perfectly straight line.", 4); } break;
            case 5: it.EvLook = alive ? eye : null; if (it.EvThere) return false; break;
        }
        if (_st != 1) _look = 0;
        return true;
    }
    float _look;

    protected override void End(bool left) { foreach (var s in _spots.Values) { s.Want = 0; s.Rate = 0.2f; } _look = 0; It?.EvEnd(); if (!left) SayNear(W(PlayerLocal), "The heat goes out of the air. There are four holes' worth of soot on the walls, and no holes.", 5); }
    protected override void Aftermath() { foreach (var s in _spots.Values) { s.Char = true; s.Soot = 1; } }
    protected override void Again() { foreach (var s in _spots.Values) { s.Heat = s.Want = s.Soot = 0; s.Char = false; s.N.Visible = false; } _chips.Hide(); }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("aside") && step == 5) Player.Teleport(W(In(-3.2f, 3.2f, 0.7f)), Mathf.DegToRad(RootYawDeg + (Far ? 0 : 180) + 180)); GD.Print($"[evtest] 023 step {_st} {_stT:0.0}s dog {L(It!.EvBody):0.0} went {It.EvWent:0.0} look {_look:0.0}"); }
}
