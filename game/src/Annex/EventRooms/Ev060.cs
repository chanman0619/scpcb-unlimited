using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-060's event room. Its ability: burn wood from that oak, and what's in the fire stands up. A boiler corridor: a furnace, a stack of logs, one of
/// which has the wrong bark. The furnace door swings open and it rolls out alight. The flames go red, and too tall, and a skeleton unfolds out of
/// them. Water is the end of it: there's a deluge chain at either end of the corridor. Pull it, and stay behind it.
/// </summary>
public sealed class Ev060 : EventRoom
{
    public override string Scp => "060"; public override string Zone => "HCZ";
    Scp060? It => Its<Scp060>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    protected override float StartAt => 1.8f;
    protected override void LetOut(AnnexModule m) => (m as Scp060)?.EvLetOut();
    static readonly float[] Cz = { 5.2f, 10.4f }, Pz = { 3.4f, 12.2f }; static readonly Vector3 Fire = new(-1.2f, 0, 7.8f);
    Node3D _log = null!, _door = null!, _wrong = null!; readonly Node3D[] _sheet = new Node3D[2], _pull = new Node3D[2]; readonly float[] _wet = new float[2]; OmniLight3D _glow = null!, _red = null!; CpuParticles3D _flame = null!; Fader _roar = null!, _burn = null!, _rain = null!; Flung _spark = null!, _bones = null!;
    int _st; float _stT, _t, _yaw, _run; Vector3 _at; float _step; static Shader? _water;
    const string Water = @"shader_type spatial; render_mode unshaded, depth_draw_never, shadows_disabled, cull_disabled;
float h1(float x){ return fract(sin(x * 91.7) * 4375.5); }
void fragment(){ float a = 0.0; for (int i = 0; i < 3; i++) { float k = 70.0 + 45.0 * float(i), c = floor(UV.x * k), r = h1(c + float(i) * 13.0); float y = fract(UV.y * (1.3 + r) - TIME * (1.7 + 1.2 * r) + r * 7.0); a += smoothstep(0.55, 1.0, y) * (0.35 + 0.65 * h1(c * 1.7)) * (1.0 - abs(fract(UV.x * k) - 0.5) * 1.5); } float foot = smoothstep(0.93, 1.0, UV.y); ALBEDO = vec3(0.62, 0.72, 0.78); ALPHA = clamp(a * 0.17 + foot * 0.25, 0.0, 0.6); }";

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var iron = AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.75f, 0.3f); var rim = AnnexMesh.Solid(new Color(0.26f, 0.25f, 0.25f), 0.6f, 0.4f); var brick = AnnexMesh.Solid(new Color(0.3f, 0.16f, 0.12f), 0.95f); var bark = AnnexMesh.Solid(new Color(0.25f, 0.17f, 0.11f), 1f); var cut = AnnexMesh.Solid(new Color(0.62f, 0.46f, 0.29f), 0.95f); var odd = AnnexMesh.Solid(new Color(0.11f, 0.055f, 0.05f), 1f); var oddCut = AnnexMesh.Solid(new Color(0.45f, 0.1f, 0.06f), 0.9f); var steel = AnnexMesh.Solid(new Color(0.42f, 0.43f, 0.45f), 0.6f, 0.35f); var red = AnnexMesh.Solid(new Color(0.6f, 0.09f, 0.06f), 0.6f);
        foreach (float z in new[] { 2.2f, 13.4f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.93f, 0.82f), 1.4f, 8);
        // the furnace: a brick bed, an iron barrel on its side, its front with the mouth in it, a flue up through the ceiling
        var fc = new Vector3(-hw + 0.95f, 0, 7.8f); Kit.Box(fc + new Vector3(0, 0.2f, 0), new Vector3(1.9f, 0.4f, 2.3f), brick, 1f, true); AnnexMesh.Cyl(Root, fc + new Vector3(-0.05f, 1.2f, 0), 0.86f, 1.62f, iron, new Vector3(0, 0, 90), 28); foreach (float x in new[] { -0.55f, 0.1f, 0.72f }) AnnexMesh.Cyl(Root, fc + new Vector3(x, 1.2f, 0), 0.9f, 0.07f, rim, new Vector3(0, 0, 90), 28); AnnexMesh.Cyl(Root, fc + new Vector3(-0.35f, 2.85f, 0), 0.2f, 1.9f, iron, null, 18); AnnexMesh.Cyl(Root, fc + new Vector3(-0.35f, 2.1f, 0), 0.26f, 0.1f, rim, null, 18); Kit.Box(fc + new Vector3(0, 1.1f, 0), new Vector3(1.6f, 1.5f, 1.5f), iron, 1f, true).Visible = false;
        var mouth = fc + new Vector3(0.77f, 1.1f, 0); AnnexMesh.Cyl(Root, mouth, 0.4f, 0.03f, AnnexMesh.Solid(new Color(1f, 0.4f, 0.1f), 0.8f, 0, 2.2f), new Vector3(0, 0, 90), 22); AnnexMesh.Torus(Root, mouth + new Vector3(0.02f, 0, 0), 0.43f, 0.04f, rim, new Vector3(0, 0, 90)); for (int k = 0; k < 4; k++) AnnexMesh.Cyl(Root, mouth + new Vector3(0.03f, 0, -0.24f + k * 0.16f), 0.018f, 0.72f, iron, null, 8);
        _door = new Node3D { Name = "FurnaceDoor", Position = mouth + new Vector3(0.07f, 0, -0.46f) }; Root.AddChild(_door); AnnexMesh.Cyl(_door, new Vector3(0, 0, 0.46f), 0.45f, 0.06f, iron, new Vector3(0, 0, 90), 22); AnnexMesh.Torus(_door, new Vector3(0.03f, 0, 0.46f), 0.3f, 0.03f, rim, new Vector3(0, 0, 90)); AnnexMesh.Cyl(_door, new Vector3(0.07f, 0, 0.8f), 0.02f, 0.2f, rim, null, 8); foreach (float y in new[] { -0.18f, 0.18f }) AnnexMesh.Box(_door, new Vector3(0.02f, y, 0.12f), new Vector3(0.05f, 0.06f, 0.3f), rim);
        _glow = Kit.Light(mouth + new Vector3(0.35f, 0, 0), new Color(1f, 0.5f, 0.18f), 1.1f, 4.5f, false, false); _glow.Name = "Mouth"; _red = Kit.Light(Fire + new Vector3(0, 1.1f, 0), new Color(1f, 0.16f, 0.05f), 0, 7.5f, false, false); _red.Name = "Red"; _red.Visible = false;
        // the logs: a stack in a rack, and one that isn't like the others
        void Log(Node3D on, Vector3 at, float r, float len, Material b, Material c, Vector3 rot) { var n = new Node3D { Position = at, RotationDegrees = rot }; on.AddChild(n); AnnexMesh.Inst(AnnexMesh.Tube(new[] { new Vector3(0, 0, -len / 2), new Vector3(0.012f, 0.01f, 0), new Vector3(0, 0, len / 2) }, u => r * (1 + 0.05f * Mathf.Sin(u * 9 + at.X * 5)), 12), b, n, Vector3.Zero); foreach (int s in new[] { -1, 1 }) AnnexMesh.Cyl(n, new Vector3(0, 0, s * len / 2), r * 0.93f, 0.012f, c, new Vector3(90, 0, 0), 14); }
        var rng = new Random(60); foreach (float z in new[] { 5.1f, 10.5f }) { foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(-hw + 0.45f, 0.55f, z + s * 0.86f), new Vector3(0.08f, 1.1f, 0.06f), rim, 1f, false); Kit.Box(new Vector3(-hw + 0.45f, 0.5f, z), new Vector3(0.8f, 1.0f, 1.64f), bark, 1f, true).Visible = false; for (int row = 0; row < 5; row++) for (int k = 0; k < 7 - row % 2; k++) Log(Root, new Vector3(-hw + 0.45f, 0.12f + row * 0.2f, z - 0.68f + (k + (row % 2) * 0.5f) * 0.228f), 0.1f + 0.012f * (float)rng.NextDouble(), 0.7f + 0.08f * (float)rng.NextDouble(), bark, cut, new Vector3(0, 90, rng.Next(360))); }
        _wrong = new Node3D { Name = "Wrong" }; Root.AddChild(_wrong); Log(_wrong, Vector3.Zero, 0.13f, 0.86f, odd, oddCut, Vector3.Zero); for (int k = 0; k < 3; k++) AnnexMesh.Tube(_wrong, new[] { new Vector3(0, 0.1f, -0.2f + k * 0.2f), new Vector3(0.05f, 0.2f, -0.18f + k * 0.2f), new Vector3(0.04f, 0.27f, -0.12f + k * 0.21f) }, u => 0.02f * (1 - 0.7f * u), odd, 8, 7); _wrong.Visible = false;
        // the deluge: two pipes over the corridor, roses along them, a chain at each
        for (int i = 0; i < 2; i++)
        {
            float z = Cz[i]; AnnexMesh.Cyl(Root, new Vector3(0, h - 0.14f, z), 0.05f, Width - 0.1f, red, new Vector3(0, 0, 90), 14); for (int k = 0; k < 9; k++) { AnnexMesh.Cyl(Root, new Vector3(-4 + k, h - 0.24f, z), 0.02f, 0.12f, steel, null, 8); AnnexMesh.Cyl(Root, new Vector3(-4 + k, h - 0.31f, z), 0.055f, 0.03f, steel, null, 14, 0.03f); } Kit.Box(new Vector3(0, 0.004f, z), new Vector3(Width - 0.1f, 0.008f, 0.3f), iron, 1f, false); for (int k = 0; k < 28; k++) Kit.Box(new Vector3(-4.3f + k * 0.3185f, 0.008f, z), new Vector3(0.03f, 0.01f, 0.29f), steel, 1f, false);
            var p = _pull[i] = new Node3D { Name = "Pull" + i, Position = new Vector3(hw - 0.35f, h - 0.4f, Pz[i]) }; Root.AddChild(p); for (int k = 0; k < 14; k++) AnnexMesh.Torus(p, new Vector3(0, -k * 0.125f, 0), 0.035f, 0.009f, steel, new Vector3(90, k % 2 * 90, 0)); AnnexMesh.Torus(p, new Vector3(0, -1.86f, 0), 0.09f, 0.016f, red, new Vector3(90, 0, 0)); AnnexMesh.Tube(Root, new[] { new Vector3(hw - 0.35f, h - 0.35f, Pz[i]), new Vector3(hw - 0.35f, h - 0.14f, Pz[i]), new Vector3(hw - 0.35f, h - 0.14f, z) }, _ => 0.04f, red, 8, 10);
            int n = i; ClickBox(new Vector3(hw - 0.35f, 1.55f, Pz[i]), new Vector3(0.24f, 0.7f, 0.24f), 2.3f, () => Deluge(n)); Kit.Plate("DELUGE\nPULL AND STAND CLEAR", new Vector3(hw - 0.006f, 1.75f, Pz[i] + (i == 0 ? -0.65f : 0.65f)), -90, 0.7f, AnnexPlates.Style.Danger);
            var m = new ShaderMaterial { Shader = _water ??= new Shader { Code = Water } }; var sh = _sheet[i] = new Node3D { Name = "Sheet" + i, Visible = false }; Root.AddChild(sh); foreach (float o in new[] { -0.09f, 0.09f }) sh.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(Width - 0.1f, h - 0.33f) }, MaterialOverride = m, Position = new Vector3(0, (h - 0.33f) / 2, z + o), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        Kit.Plate("BURN DELIVERED STOCK ONLY\nNO OAK. NO EXCEPTIONS.", new Vector3(-hw + 0.006f, 1.85f, 3.2f), 90, 1.0f, AnnexPlates.Style.Caution); Kit.Plate("BURN DELIVERED STOCK ONLY\nNO OAK. NO EXCEPTIONS.", new Vector3(-hw + 0.006f, 1.85f, 12.4f), 90, 1.0f, AnnexPlates.Style.Caution); Model("trolley150", new Vector3(hw - 0.55f, 0, 7.4f), 90, true); Model("bench144", new Vector3(hw - 0.4f, 0, 9.0f), 90, true); foreach (float z in new[] { 6.1f, 6.5f }) AnnexMesh.Cyl(Root, new Vector3(hw - 0.3f, 0.2f, z), 0.14f, 0.4f, rim, null, 16, 0.17f);
        // the fire on the floor
        _flame = new CpuParticles3D { Name = "Red060", Position = Fire + new Vector3(0, 0.12f, 0), Emitting = false, Amount = 170, Lifetime = 0.95f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.32f, 0.04f, 0.3f), Direction = Vector3.Up, Spread = 9, Gravity = new Vector3(0, 1.8f, 0), InitialVelocityMin = 0.8f, InitialVelocityMax = 2.4f, ScaleAmountMin = 0.5f, ScaleAmountMax = 1.15f, Mesh = new QuadMesh { Size = new Vector2(0.2f, 0.42f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, VertexColorUseAsAlbedo = true, AlbedoTexture = Puff() } },
            ColorRamp = new Gradient { Offsets = new[] { 0f, 0.18f, 0.55f, 1f }, Colors = new[] { new Color(1f, 0.3f, 0.08f, 0), new Color(0.9f, 0.13f, 0.03f, 0.5f), new Color(0.7f, 0.03f, 0.015f, 0.42f), new Color(0.3f, 0.01f, 0.02f, 0) } } }; var sc = new Curve(); sc.AddPoint(new Vector2(0, 0.6f)); sc.AddPoint(new Vector2(0.3f, 1)); sc.AddPoint(new Vector2(1, 0.15f)); _flame.ScaleAmountCurve = sc; Root.AddChild(_flame);
        _roar = Drone("ev060_furnace.wav", mouth, 13, -4); _burn = Drone("ev060_fire.wav", Fire + Vector3.Up * 0.5f, 22, 0); _rain = Drone("ev060_rain.wav", new Vector3(0, 1.6f, 5.2f), 24, 0); var hot = AnnexMesh.Solid(new Color(1f, 0.35f, 0.08f), 0.6f, 0, 4.5f); _spark = Throws(24, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.01f, hot); return n; }, 0.3f); var ash = AnnexMesh.Solid(new Color(0.33f, 0.31f, 0.29f), 1f);
        _bones = Throws(14, () => { var n = new Node3D(); AnnexMesh.Cyl(n, Vector3.Zero, 0.016f, 0.2f, ash, new Vector3(90, 0, 0), 8); foreach (int s in new[] { -1, 1 }) AnnexMesh.Ball(n, new Vector3(0, 0, s * 0.1f), 0.024f, ash); return n; }, 0.3f, true);
    }
    static Texture2D? _puff;
    static Texture2D Puff() => _puff ??= new GradientTexture2D { Width = 48, Height = 48, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0), Gradient = new Gradient { Offsets = new[] { 0f, 0.45f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0.45f), new Color(1, 1, 1, 0) } } };

    protected override void Idle(float dt)
    {
        _t += dt; _roar.Want = 1; float fl = 1 + 0.18f * Mathf.Sin(_t * 9.1f) * Mathf.Sin(_t * 5.3f); _glow.LightEnergy = 1.1f * fl; float rain = 0; for (int i = 0; i < 2; i++) { _wet[i] = Mathf.Max(0, _wet[i] - dt); _sheet[i].Visible = _wet[i] > 0; if (_wet[i] > 0) { rain = Mathf.Min(1, _wet[i]); if (_rain.S != null) _rain.S.Position = new Vector3(0, 1.6f, Cz[i]); if (Mathf.Abs(PlayerLocal.Z - Cz[i]) < 0.35f && PlayerInside) Player.CameraShake = Mathf.Max(Player.CameraShake, 0.3f); } } _rain.Want = rain;
        if (_red.Visible) _red.LightEnergy = Mathf.Lerp(_red.LightEnergy, (_st >= 5 ? 0 : 3.0f) * fl, Mathf.Min(1, dt * 4)); if (_red.Visible && _st >= 5 && _red.LightEnergy < 0.03f) _red.Visible = false;
    }
    void Deluge(int i) { var p = new Vector3(Width / 2 - 0.35f, 3.4f, Pz[i]); Move(0.6f, u => _pull[i].Position = p + Vector3.Down * 0.16f * Mathf.Sin(u * Mathf.Pi)); Hear("ev060_chain.wav", p with { Y = 1.6f }, 14); if (_wet[i] > 0) return; After(0.35f, () => { _wet[i] = 7; Hear("ev060_deluge.wav", new Vector3(0, 3, Cz[i]), 28); }); }

    void Go(int s) { _st = s; _stT = 0; }
    protected override void Begin() { Go(0); It!.EvHide(); _at = Fire; _run = 0; }
    float To(Vector3 d) { var w = W(d) - W(Vector3.Zero); return Mathf.Atan2(-w.X, -w.Z); }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; if (!it.EvOut && _st < 5) return false; float s = _stT; _stT += dt; bool At(float t) => s < t && _stT >= t; var me = PlayerLocal with { Y = 0 }; var to = me - _at; float d = to.Length(); if (_st is 2 or 3 or 4 && d > 0.1f) _yaw = Mathf.LerpAngle(_yaw, To(to), Mathf.Min(1, dt * (_st == 2 ? 2 : 6)));
        switch (_st)
        {
            case 0:   // the door swings; the log rolls out of the mouth and across the floor, already alight
                if (At(0.05f)) { Hear("ev060_door.wav", _door.Position, 22); Move(0.9f, u => _door.Rotation = new Vector3(0, 1.95f * Back(u, 1.2f), 0)); Say("The furnace door swings open on its own.", 3); }
                if (At(1.1f)) { _wrong.Visible = true; Hear("ev060_log.wav", Fire + new Vector3(-1.4f, 1, 0), 22); _spark.Go(new Vector3(-2.7f, 1.0f, 7.8f), 1.6f, 1.4f); Move(1.5f, u => { float x = Mathf.Lerp(-2.95f, Fire.X, 1 - (1 - u) * (1 - u)), y = u < 0.3f ? Mathf.Lerp(1.0f, 0.13f, In2(u / 0.3f)) : 0.13f + 0.12f * Mathf.Abs(Mathf.Sin((u - 0.3f) * 9)) * (1 - u); _wrong.Position = new Vector3(x, y, 7.8f); _wrong.Rotation = new Vector3(0, 0.25f * u, -(x + 2.95f) / 0.13f); }); }
                if (_stT > 2.7f) { Go(1); _flame.Emitting = true; _red.Visible = true; _red.LightEnergy = 0; Hear("ev060_catch.wav", Fire, 24); Say("The flames are the wrong colour. Too red, and too tall.", 4); } break;
            case 1: _burn.Want = 1; if (_stT > 1.5f) { Go(2); _yaw = To(to); Hear("ev060_rise.wav", Fire + Vector3.Up, 26); } break;
            case 2:   // it unfolds
            {
                float u = Mathf.Min(1, _stT / 2.7f), born = u < 0.35f ? 0.28f * Ease(u / 0.35f) : u < 0.5f ? 0.28f - 0.05f * Mathf.Sin((u - 0.35f) / 0.15f * Mathf.Pi) : Mathf.Lerp(0.28f, 1, Ease((u - 0.5f) / 0.5f)); it.EvAt(W(_at + new Vector3(0, -0.5f * (1 - Ease(u * 3)), 0)), _yaw, 0, born); if (At(0.4f)) _wrong.Visible = false; if (At(1.4f) || At(2.0f)) _spark.Go(_at + Vector3.Up * 0.4f, 2.6f, 1.2f);
                if (_stT > 2.9f) { Go(3); Scream(_at + Vector3.Up * 1.6f); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.6f); Say("It turns its skull to you. There's a red chain by the wall.", 4); } break;
            }
            case 3: it.EvAt(W(_at), _yaw, 0, 1, 0, Hold(_stT, 0.15f, 1.15f, 0.25f)); if (_stT > 1.6f) { Go(4); _run = 0; _step = 0; _flame.Emitting = false; } break;
            case 4:   // and comes: a few steps, and then it's running
            {
                _run = Mathf.MoveToward(_run, _stT < 1.1f ? 1.3f : 4.4f, dt * 5); float go = Mathf.Min(_run * dt, Mathf.Max(0, d - 0.5f)); if (d > 0.01f) _at += to / d * go; _step += go; if (_step > 0.95f) { _step = 0; Hear($"ev060_step_{Rand(0, 2)}.wav", _at, 18); } it.EvAt(W(_at), _yaw, _run, 1, Ease((3.2f - d) / 1.6f)); if (_burn.S != null) _burn.S.Position = _at + Vector3.Up;
                for (int i = 0; i < 2; i++) if (_wet[i] > 0.1f && Mathf.Abs(_at.Z - Cz[i]) < 0.3f) { Go(5); _burn.Want = 0; _red.Position = _at + Vector3.Up; Hear("ev060_drown.wav", _at + Vector3.Up, 30); Puff(_at + new Vector3(0, 1.1f, 0), new Vector3(0.4f, 0.8f, 0.4f), 46, 0.45f, SteamWhite, 2.6f, 0.9f); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.4f); _drown = _yaw; return true; }
                if (d < 0.75f && Player.KillTimer >= 0) { it.EvGrab(); _burn.Want = 0; return false; } return _stT < 40;
            }
            case 5:   // the water has it: it goes on for two steps, and there's less of it at each
            {
                float u = Mathf.Min(1, _stT / 1.15f); _at += new Vector3(0, 0, Mathf.Sign(to.Z)) * (1 - u) * 0.8f * dt; it.EvAt(W(_at), _drown, 0.5f * (1 - u), 1 - Ease(u), 0.7f * (1 - u), Hold(_stT, 0.05f, 0.5f, 0.12f)); if (At(0.55f)) { _bones.Go(_at + Vector3.Up * 0.7f, 1.2f, 1.0f); Puff(_at + new Vector3(0, 0.6f, 0), new Vector3(0.4f, 0.4f, 0.4f), 34, 0.4f, SteamWhite, 2.6f, 0.8f); }
                if (u >= 1) { it.EvDrown("It runs into the water. A great hiss of steam, and the bones go down one after another into grey sludge."); return false; } break;
            }
        }
        return true;
    }
    float _drown;

    protected override void End(bool left) { _flame.Emitting = false; _burn.Want = 0; if (_st < 5) _st = 5; _wrong.Visible = false; Still(); It?.EvEnd(Gone()); }
    protected override void Aftermath() { _door.Rotation = new Vector3(0, 1.95f, 0); _st = 5; }
    protected override void Again() { _door.Rotation = Vector3.Zero; _bones.Hide(); _wet[0] = _wet[1] = 0; }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("fight") && It is { } sk && sk.EvGripping) { GD.Print($"[evtest] 060 held {Player.GlobalPosition.DistanceTo(sk.EvBody with { Y = Player.GlobalPosition.Y }):0.00} m off; pulled away"); Player.MoveAndCollide((Player.GlobalPosition - sk.EvBody) with { Y = 0 }); } if (arg.Contains("water") && _st == 3) Deluge(Far ? 1 : 0); GD.Print($"[evtest] 060 part {_st} {_stT:0.0}s at {_at:0.0} run {_run:0.0} wet {_wet[0]:0.0}/{_wet[1]:0.0} me {PlayerLocal:0.0}"); }
}
