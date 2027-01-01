using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-150's event room. Its ability: it takes a body over a piece at a time, and the body goes on saying it's fine. A man on a stool, looking at his
/// hand. The hand is shell; then the arm; then all of him, and he feels like himself. He gets up, comes to meet you, coughs, and goes his way. What he
/// coughed up doesn't. Between you there's a burner strip in the floor, with a lever at either side.
/// </summary>
public sealed class Ev150 : EventRoom
{
    public override string Scp => "150"; public override string Zone => "HCZ";
    Scp150? It => Its<Scp150>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    const float Strip = 7.8f; Vector3 Seat => In(0.9f, 10.3f);
    // the pieces, in the order they go: from which joint to which, how thick there, and how many plates
    static readonly (string[] a, string[] b, float r0, float r1, int n)[] Seg =
    {
        (new[] { "r_forearm" }, new[] { "r_hand" }, 0.07f, 0.056f, 5), (new[] { "r_upperarm" }, new[] { "r_forearm" }, 0.09f, 0.075f, 4), (new[] { "l_forearm" }, new[] { "l_hand" }, 0.07f, 0.056f, 5), (new[] { "l_upperarm" }, new[] { "l_forearm" }, 0.09f, 0.075f, 4),
        (new[] { "r_calf" }, new[] { "r_foot" }, 0.105f, 0.092f, 5), (new[] { "r_thigh" }, new[] { "r_calf" }, 0.132f, 0.108f, 5), (new[] { "l_calf" }, new[] { "l_foot" }, 0.105f, 0.092f, 5), (new[] { "l_thigh" }, new[] { "l_calf" }, 0.132f, 0.108f, 5), (new[] { "spine1" }, new[] { "neck" }, 0.215f, 0.228f, 8), (new[] { "neck" }, new[] { "head" }, 0.085f, 0.08f, 2),
    };
    const int Hand = 10, Helm = 11, Count = 12; readonly Node3D[] _part = new Node3D[Count]; AnnexFigure _man = null!; Vector3 _base; Node3D _stool = null!; CpuParticles3D _fire = null!; OmniLight3D _glow = null!; Fader _roar = null!; Flung _bits = null!;
    int _st, _burnt; float _stT, _t, _k, _sit = 1, _look, _bend, _bendV, _speed, _frame = 236, _burn, _yaw; Vector3 _p; bool _flip;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.44f, 0.46f, 0.47f), 0.55f, 0.4f); var dark = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.055f), 0.9f); var soot = AnnexMesh.Solid(new Color(0.09f, 0.085f, 0.08f), 1f); var green = AnnexMesh.Solid(new Color(0.25f, 0.4f, 0.37f), 0.85f);
        foreach (float z in new[] { 2.2f, 13.4f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.9f, 0.98f, 1f), 1.3f, 8.5f); foreach (float z in new[] { 5.3f, 10.3f }) { Kit.Light(new Vector3(0.6f * Mathf.Sign(z - 7.8f), h - 0.15f, z), new Color(1f, 0.98f, 0.92f), 1.8f, 6.5f); }
        // the strip: a grating across the floor, jets under it, a gas pipe up the wall
        Kit.Box(new Vector3(0, 0.004f, Strip), new Vector3(Width - 0.11f, 0.008f, 0.554f), soot, 1f, false); for (int k = 0; k < 44; k++) Kit.Box(new Vector3(-hw + 0.2f + k * 0.1953f, 0.014f, Strip), new Vector3(0.02f, 0.012f, 0.5f), steel, 1f, false); foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(0, 0.012f, Strip + s * 0.265f), new Vector3(Width - 0.1f, 0.016f, 0.03f), steel, 1f, false);
        var gas = AnnexMesh.Solid(new Color(0.62f, 0.5f, 0.12f), 0.7f); foreach (int s in new[] { -1, 1 }) { AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.1f), h / 2, Strip), 0.035f, h - 0.02f, gas, null, 12); foreach (float y in new[] { 0.5f, 1.7f, 2.9f }) AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.1f), y, Strip), 0.05f, 0.05f, steel, null, 12); }
        Lever("Burn0", -1, 5.2f, "BURNER STRIP", Burn); Lever("Burn1", 1, 10.4f, "BURNER STRIP", Burn); foreach (int s in new[] { -1, 1 }) Kit.Plate("SCP-150 CRAWLS.\nIT DOESN'T CROSS FIRE.", new Vector3(s * (hw - 0.006f), 1.85f, s < 0 ? 2.4f : 13.2f), s < 0 ? 90 : -90, 1.0f, AnnexPlates.Style.Caution);
        Model("cabinet151", new Vector3(-hw + 0.24f, 0, 11.4f), -90, true); Model("cabinet151", new Vector3(hw - 0.24f, 0, 4.2f), 90, true); foreach (var (x, z) in new[] { (hw - 0.5f, 12.4f), (-hw + 0.5f, 3.4f) }) Model("bin125", new Vector3(x, 0, z), 0, true); Item("Gas Mask", "gasmask", new Vector3(-hw + 0.5f, 0.75f, 3.4f)).Visible = false;
        _stool = new Node3D { Name = "Stool", Position = new Vector3(0.9f, 0, 10.3f) }; Root.AddChild(_stool); AnnexMesh.Cyl(_stool, new Vector3(0, 0.47f, 0), 0.18f, 0.05f, green, null, 24); AnnexMesh.Cyl(_stool, new Vector3(0, 0.23f, 0), 0.025f, 0.45f, steel, null, 12); for (int k = 0; k < 4; k++) AnnexMesh.Box(_stool, new Vector3(Mathf.Cos(k * 1.571f) * 0.12f, 0.02f, Mathf.Sin(k * 1.571f) * 0.12f), new Vector3(0.26f, 0.025f, 0.035f), steel, new Vector3(0, -k * 90, 0));
        _man = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210); _man.Name = "Patient"; Root.AddChild(_man); _man.Patch("13732"); _base = _man.Obj.Position; _man.Visible = false; Shells();
        _fire = new CpuParticles3D { Name = "Strip150", Position = new Vector3(0, 0.05f, Strip), Emitting = false, Amount = 460, Lifetime = 0.62f, EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(hw - 0.25f, 0.01f, 0.16f), Direction = Vector3.Up, Spread = 7, Gravity = new Vector3(0, 1.4f, 0), InitialVelocityMin = 0.7f, InitialVelocityMax = 1.7f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new QuadMesh { Size = new Vector2(0.24f, 0.4f), Material = new StandardMaterial3D { AlbedoTexture = Soft(), VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles, CullMode = BaseMaterial3D.CullModeEnum.Disabled } }, ColorRamp = new Gradient { Offsets = new[] { 0f, 0.2f, 0.55f, 1f }, Colors = new[] { new Color(0.3f, 0.45f, 1f, 0.35f), new Color(1f, 0.62f, 0.2f, 0.4f), new Color(1f, 0.28f, 0.06f, 0.24f), new Color(0.4f, 0.05f, 0.01f, 0) } } }; var sc = new Curve(); sc.AddPoint(new Vector2(0, 0.45f)); sc.AddPoint(new Vector2(0.4f, 1)); sc.AddPoint(new Vector2(1, 0.3f)); _fire.ScaleAmountCurve = sc; Root.AddChild(_fire);
        _glow = Kit.Light(new Vector3(0, 0.9f, Strip), new Color(1f, 0.5f, 0.18f), 0, 7.5f, false, false); _glow.Name = "Glow"; _glow.Visible = false; _roar = Drone("ev060_fire.wav", new Vector3(0, 0.4f, Strip), 20, 0); var chip = AnnexMesh.Solid(new Color(0.17f, 0.075f, 0.055f), 0.3f); _bits = Throws(14, () => { var n = new Node3D(); AnnexMesh.Box(n, Vector3.Zero, new Vector3(0.022f, 0.006f, 0.016f), chip); return n; }, 0.3f);
    }
    static Texture2D? _soft; static Texture2D Soft() => _soft ??= new GradientTexture2D { Width = 48, Height = 48, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0), Gradient = new Gradient { Offsets = new[] { 0f, 0.45f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0.45f), new Color(1, 1, 1, 0) } } };
    /// <summary>Shell for every piece: plates that lie over each other like a lobster's tail, a claw for each hand, a helm.</summary>
    void Shells()
    {
        var a = AnnexMesh.Solid(new Color(0.2f, 0.085f, 0.06f), 0.24f); var b = AnnexMesh.Solid(new Color(0.115f, 0.05f, 0.042f), 0.28f); var pale = AnnexMesh.Solid(new Color(0.5f, 0.32f, 0.2f), 0.45f); var eye = AnnexMesh.Solid(new Color(0.015f, 0.012f, 0.012f), 0.08f);
        for (int i = 0; i < Seg.Length; i++)
        {
            var s = Seg[i]; var n = _part[i] = new Node3D { Name = "Shell" + i, Visible = false }; Root.AddChild(n); float l = 1f / s.n; bool body = i == 8;   // (a unit long, along y; stretched to the bone)
            for (int k = 0; k < s.n; k++) { float u = (k + 0.5f) * l, r = Mathf.Lerp(s.r0, s.r1, u); var c = AnnexMesh.Cyl(n, new Vector3(0, u, 0), r * 0.9f, l * 1.3f, k % 2 == 0 ? a : b, null, 20, r * 1.12f); if (body) c.Scale = new Vector3(1, 1, 0.74f); for (int q = 0; q < (body ? 6 : 3); q++) { float w = q * Mathf.Tau / (body ? 6 : 3) + k * 0.5f; var t = AnnexMesh.Ball(n, new Vector3(Mathf.Cos(w) * r * 1.06f, u + l * 0.45f, Mathf.Sin(w) * r * 1.06f * (body ? 0.74f : 1)), body ? 0.022f : 0.012f, pale); t.Scale = new Vector3(1, 0.4f / (body ? 0.5f : 0.3f), 1); } }
        }
        var hand = _part[Hand] = new Node3D { Name = "Shell10", Visible = false }; Root.AddChild(hand);
        for (int s = 0; s < 2; s++) { var c = new Node3D { Name = "Claw" + s }; hand.AddChild(c); AnnexMesh.Ball(c, new Vector3(0, 0.03f, 0), 0.05f, a).Scale = new Vector3(1.1f, 1.1f, 0.75f); for (int k = 0; k < 4; k++) AnnexMesh.Tube(c, new[] { new Vector3(-0.036f + k * 0.024f, 0.06f, 0), new Vector3(-0.045f + k * 0.03f, 0.115f, 0.012f), new Vector3(-0.04f + k * 0.027f, 0.165f, 0.035f) }, u => 0.014f * (1 - 0.75f * u), k % 2 == 0 ? b : a, 8, 8); AnnexMesh.Tube(c, new[] { new Vector3(0.045f, 0.02f, 0.01f), new Vector3(0.085f, 0.06f, 0.025f), new Vector3(0.085f, 0.105f, 0.05f) }, u => 0.016f * (1 - 0.75f * u), b, 8, 8); }
        var m = _part[Helm] = new Node3D { Name = "Shell11", Visible = false }; Root.AddChild(m); AnnexMesh.Ball(m, new Vector3(0, 0.055f, -0.035f), 0.138f, a).Scale = new Vector3(0.95f, 1.2f, 1.12f); for (int k = 0; k < 4; k++) { var p = AnnexMesh.Ball(m, new Vector3(0, 0.15f - k * 0.02f, 0.0f + k * 0.035f), 0.118f, k % 2 == 0 ? b : a); p.Scale = new Vector3(0.95f, 0.35f + 0.12f * k, 0.95f); p.Rotation = new Vector3(0.35f * k, 0, 0); }
        foreach (int s in new[] { -1, 1 }) { AnnexMesh.Ball(m, new Vector3(s * 0.07f, 0.075f, -0.155f), 0.034f, eye); AnnexMesh.Tube(m, new[] { new Vector3(s * 0.085f, -0.0f, -0.12f), new Vector3(s * 0.08f, -0.07f, -0.185f), new Vector3(s * 0.012f, -0.1f, -0.2f) }, u => 0.026f * (1 - 0.6f * u), b, 8, 8); AnnexMesh.Tube(m, new[] { new Vector3(s * 0.04f, 0.16f, -0.13f), new Vector3(s * 0.09f, 0.24f, -0.21f), new Vector3(s * 0.16f, 0.22f, -0.32f) }, u => 0.006f * (1 - 0.7f * u), pale, 10, 6); }
    }
    static float Piece(float k, int i) => Mathf.Clamp(k * (Seg.Length + 2) - i, 0, 1);

    void Burn() { if (_burn > 0) return; _burn = 7; _fire.Emitting = true; Hear("ev060_catch.wav", new Vector3(0, 0.3f, Strip), 24); }
    protected override void Idle(float dt)
    {
        _t += dt; if (_burn > 0) { _burn -= dt; if (_burn <= 0.6f) _fire.Emitting = false; if (PlayerInside && _burn > 0.5f && Mathf.Abs(PlayerLocal.Z - Strip) < 0.45f) { Player.Injuries += 0.55f * dt; Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f); } } float on = Mathf.Clamp(_burn, 0, 1) * Mathf.Clamp((7 - _burn) * 3, 0, 1); _roar.Want = on; _glow.Visible = on > 0.01f; _glow.LightEnergy = on * (2.8f + 0.5f * Mathf.Sin(_t * 19) * Mathf.Sin(_t * 7));
    }
    protected override void Tell() { Send(0, _k, _sit, _look); Send(1, _bend, _speed > 0.05f ? _frame : 0, _t % 100); }
    protected override void Hears(bool running) { _k = Told(0).X; _sit = Told(0).Y; _look = Told(0).Z; _bend = Told(1).X; _speed = Told(1).Y > 0 ? 1 : 0; _frame = Told(1).Y; _t = Told(1).Z; if (running) Pose(); else foreach (var p in _part) p.Visible = false; }
    static readonly string[][] Both = { new[] { "r_" }, new[] { "l_" } };
    /// <summary>Him as he is: how far sat down, looking at his hand, bent over; and the shell on what's shell by now.</summary>
    void Pose()
    {
        if (!_man.Visible) { foreach (var p in _part) p.Visible = false; return; } _man.Obj.Position = _base; _flip = !_flip; _man.SetFrame(_speed > 0.05f ? _frame : _flip ? 210 : 210.001f); var f = -_man.GlobalBasis.Z.Normalized(); var r = f.Cross(Vector3.Up).Normalized(); var up = Vector3.Up;
        if (_sit > 0.001f)
        {
            float hip = _man.BoneWorld("l_thigh").Y; foreach (var s in new[] { "l", "r" }) { float o = s == "l" ? -1 : 1; _man.AimWorld(new[] { s + "_thigh" }, new[] { s + "_calf" }, (-up).Lerp(f - up * 0.06f + r * 0.16f * o * _handed, _sit)); _man.AimWorld(new[] { s + "_calf" }, new[] { s + "_foot" }, -up + f * 0.1f * _sit); }
            float want = Mathf.Lerp(hip, W(Vector3.Zero).Y + 0.56f, _sit); _man.Obj.GlobalPosition += up * (want - hip);
        }
        var dir = (up + f * (0.1f * _sit + 0.95f * _bend)).Normalized(); _man.AimWorld(new[] { "spine1" }, new[] { "neck" }, dir); _man.AimWorld(new[] { "neck" }, new[] { "head" }, (dir + f * (0.25f + 0.55f * _look + 0.5f * _bend)).Normalized());
        if (_look > 0.01f) { var c = _man.BoneWorld("spine1") + f * 0.34f + up * 0.2f; float tw = 0.03f * Mathf.Sin(_t * 1.7f); _man.HandsTo(c - r * (0.13f + tw), c + r * (0.1f - tw) + up * 0.05f, r, _look); } else if (_sit > 0.3f) { foreach (var s in new[] { "l", "r" }) { _man.AimWorld(new[] { s + "_upperarm" }, new[] { s + "_forearm" }, -up + f * 0.35f); _man.AimWorld(new[] { s + "_forearm" }, new[] { s + "_hand" }, f - up * 0.35f); } }
        Dress(f, r);
    }
    float _handed = 1;
    void Dress(Vector3 f, Vector3 r)
    {
        for (int i = 0; i < Seg.Length; i++)
        {
            float k = Piece(_k, i); var n = _part[i]; if (n.Visible != k > 0) n.Visible = k > 0; if (k <= 0) continue; Vector3 a = _man.BoneWorld(Seg[i].a), b = _man.BoneWorld(Seg[i].b); var y = b - a; float l = y.Length(); if (l < 0.01f) continue; if (i == 8) { a -= y * 0.62f; l *= 1.6f; } y = y.Normalized(); var z = (-f - y * -f.Dot(y)); if (z.LengthSquared() < 0.01f) z = Vector3.Up - y * y.Y; z = z.Normalized(); float g = Mathf.Lerp(0.55f, 1, Back(k, 2.6f)); n.GlobalTransform = new Transform3D(new Basis(y.Cross(z).Normalized() * g, y * l * Mathf.Min(1, 0.4f + 0.6f * Ease(k * 1.4f)), z * g), a);
        }
        var hand = _part[Hand]; bool any = _k > 0; if (hand.Visible != any) hand.Visible = any; for (int s = 0; any && s < 2; s++) { var c = hand.GetChild<Node3D>(s); float k = Piece(_k, s == 0 ? 0 : 2); c.Visible = k > 0; if (k <= 0) continue; string q = s == 0 ? "r" : "l"; Vector3 a = _man.BoneWorld(q + "_hand"), w = _man.BoneWorld(q + "_forearm"); var y = (a - w).Normalized(); if (_man.Bone(q + "_finger0") >= 0) y = (_man.BoneWorld(q + "_finger0") - a).Normalized(); var x = r * (s == 0 ? -1 : 1); x = (x - y * x.Dot(y)).Normalized(); float g = Mathf.Lerp(0.4f, 1, Back(k, 2.6f)); c.GlobalTransform = new Transform3D(new Basis(x * g, y * g, x.Cross(y) * g).Scaled(Vector3.One * 1.45f), a - y * 0.03f); }
        float hk = Piece(_k, Helm); var m = _part[Helm]; if (m.Visible != hk > 0) m.Visible = hk > 0; if (hk > 0) { var hd = _man.BoneWorld("head"); var y = (hd - _man.BoneWorld("neck")).Normalized(); y = y.Lerp(Vector3.Up, 0.45f * (1 - Mathf.Clamp(_bend * 1.6f, 0, 1))).Normalized(); var z = -f; z = (z - y * z.Dot(y)).Normalized(); float g = Mathf.Lerp(0.6f, 1.04f, Back(hk, 2.2f)); m.GlobalTransform = new Transform3D(new Basis(y.Cross(z) * g, y * g, z * g), hd + y * 0.045f); }
    }
    void Go(int s) { _st = s; _stT = 0; }
    float To(Vector3 d) { var w = W(d) - W(Vector3.Zero); return Mathf.Atan2(-w.X, -w.Z); }
    protected override void Begin() { Go(0); It!.EvHide(); _k = _bend = _bendV = _speed = 0; _sit = 1; _look = 1; _burnt = 0; _p = Seat; _stool.Position = Seat; _yaw = To(In(0, 0) - Seat); _man.Visible = true; _man.Position = Seat; _man.Rotation = new Vector3(0, _yaw - Root.GlobalRotation.Y, 0); Say("There's a man on a stool, turning his hand over.", 3); }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _stT; _stT += dt; bool At(float t) => s0 < t && _stT >= t; var me = PlayerLocal with { Y = 0 };
        switch (_st)
        {
            case 0:   // a piece at a time
            {
                float k0 = _k; _k = Mathf.Clamp((_stT - 1.4f) / 8.2f, 0, 1); for (int i = 0; i < Count; i++) if (Piece(k0, i) <= 0 && Piece(_k, i) > 0) { Hear($"ev150_plate_{i % 3}.wav", _p + Vector3.Up * 1.1f, 20); _bits.Go(L(_man.BoneWorld(i < Seg.Length ? Seg[i].a : new[] { "head" })), 1.0f, 0.6f); }
                _look = _stT < 6.2f ? 1 : 1 - Ease((_stT - 6.2f) / 0.6f); if (At(3.2f)) { Say("\"I'm fine,\" he says. \"I feel like myself.\"", 3); Hear("ev150_say_0.wav", _p + Vector3.Up * 1.3f, 14); } if (At(6.6f)) Say("It's both arms now. He doesn't seem to mind.", 3); if (At(10.2f)) { Say("\"I feel like myself,\" says what is on the stool.", 4); Hear("ev150_say_1.wav", _p + Vector3.Up * 1.3f, 16); } if (_stT > 12) Go(1); break;
            }
            case 1: _sit = 1 - Ease(_stT / 1.1f); _p = Seat + (In(0, 0) - Seat).Normalized() * 0.42f * Ease((_stT - 0.15f) / 1.0f); if (At(0.1f)) Hear("ev150_rise.wav", _p + Vector3.Up, 20); if (_stT > 1.3f) Go(2); break;
            case 2:   // to meet you, as far as the strip
            {
                var goal = new Vector3(Mathf.Clamp(me.X, -2.5f, 2.5f), 0, Far ? Strip - 1.75f : Strip + 1.75f); var d = goal - _p; float l = d.Length(); if (l < 0.1f || _stT > 5) { _speed = 0; Go(3); break; } Walk(d, l, 1.05f, dt); break;
            }
            case 3:   // and coughs
            {
                Turn(me - _p, dt); if (At(0.4f)) { _bendV = 7; Hear("ev149_cough_1.wav", _p + Vector3.Up * 1.5f, 20); } if (At(1.3f)) { _bendV = 9; Hear("ev149_cough_2.wav", _p + Vector3.Up * 1.5f, 22); } _bendV += (-_bend * 30 - _bendV * 5) * dt; _bend = Mathf.Clamp(_bend + _bendV * dt, -0.1f, 1);
                if (At(1.75f)) { var f = (me - _p).Normalized(); var at = _p + f * 0.6f; it.EvSpill(W(at)); Hear("ev150_spill.wav", at, 22); _bits.Go(at + Vector3.Up * 0.8f, 0.4f, 0.8f); Say("Something falls out of him on to the floor. Six of them. They have legs.", 4); } if (_stT > 3.2f) { _bend = 0; Go(4); } break;
            }
            case 4:   // he goes his way; they come yours
            {
                var goal = In(0, Depth + 0.6f); var d = goal - _p; if (_man.Visible) { if (d.Length() < 0.2f || _stT > 14) { _man.Visible = false; _speed = 0; } else Walk(d, d.Length(), 1.25f, dt); }
                if (_burn is > 0.6f and < 6.7f) { int k = it.EvBurn(w => Mathf.Abs(L(w).Z - Strip) < 0.32f && Mathf.Abs(L(w).X) < 4.6f); if (k > 0) { _burnt += k; Hear("ev150_pop.wav", new Vector3(me.X, 0.1f, Strip), 20); } } if (At(2.6f)) Say("He walks away. He's holding himself very straight.", 3);
                if (it.EvLeft == 0 && !_man.Visible) { if (_burnt > 3) Say("They spit in the fire like fat, and that's the last of them.", 4); return false; } if (_stT > 40) return false; break;
            }
        }
        _man.Position = _p; _man.GlobalRotation = new Vector3(0, _yaw, 0); Pose(); return true;
    }
    void Turn(Vector3 d, float dt) { if (d.Length() > 0.05f) _yaw = Mathf.LerpAngle(_yaw, To(d), Mathf.Min(1, dt * 5)); }
    void Walk(Vector3 d, float l, float v, float dt) { _speed = v; Turn(d, dt); _p += d / l * Mathf.Min(l, v * dt); _frame += v * 0.44f * dt * 70; if (_frame > 260) _frame -= 24; if (_frame < 236) _frame = 236; if ((_step += v * dt) > 0.72f) { _step = 0; Hear($"ev150_step_{Rand(0, 1)}.wav", _p, 16); } }
    float _step;
    protected override void End(bool left) { _man.Visible = false; foreach (var p in _part) p.Visible = false; if (_st < 3) It?.EvEnd(Gone()); else It?.EvEnd(Gone()); }
    protected override void Again() { _man.Visible = false; foreach (var p in _part) p.Visible = false; _burn = 0; _fire.Emitting = false; }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("burn") && _st == 4 && _stT is > 0.8f and < 9) Burn(); GD.Print($"[evtest] 150 part {_st} {_stT:0.0}s shell {_k:0.00} sit {_sit:0.0} man {_p:0.0} left {It!.EvLeft} burnt {_burnt} burn {_burn:0.0} at {(_st == 4 ? It!.EvWhere(L) : "")}"); }
}
