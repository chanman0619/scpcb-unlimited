using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-160's event room. Its ability: it takes the hurt and the lonely from above, and carries them off. A Class-D is down on one knee under an air
/// shaft, holding his leg. Rotors, a long way up; then it drops out of the shaft, goes round him, dives, and takes him up with it. Some of him comes
/// back. Then it comes for you. The ducts by both doors hang too low for it, and there's a net rolled up on the ceiling with a lever at either side.
/// </summary>
public sealed class Ev160 : EventRoom
{
    public override string Scp => "160"; public override string Zone => "HCZ";
    Scp160? It => Its<Scp160>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    const float Zc = 7.8f, H = 3.8f, Duct = 3.5f, Up = 5.6f, NetR = 3.1f; static readonly Vector3 Shaft = new(0, 0, Zc);
    AnnexFigure _man = null!; Vector3 _base, _mp, _p, _from, _aim, _hang; float _yaw, _mYaw, _ang, _st1, _t, _open, _fall, _bh; bool _flip, _net, _caught, _took; int _st, _dives; ShaderMaterial _mesh = null!; Node3D _roll = null!; MeshInstance3D _web = null!; Flung _bones = null!, _dust = null!; Fader _far = null!;
    int _pose; float _pk; Vector2 _bump; static Shader? _sh;   // the man: 0 down on one knee, 1 hands over his head, 2 carried, 3 running, 4 on the floor
    const string Net = @"shader_type spatial; render_mode cull_disabled; uniform float open = 0.0; uniform float fall = 0.0; uniform float bh = 0.0; uniform vec2 bump = vec2(0.0); uniform float span = 6.2; varying vec2 q;
float h2(vec2 p){ return fract(sin(dot(p, vec2(12.9, 78.2))) * 43758.5); } float nz(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h2(i), h2(i + vec2(1, 0)), f.x), mix(h2(i + vec2(0, 1)), h2(i + vec2(1, 1)), f.x), f.y); }
void vertex(){ q = VERTEX.xz; float e = span * 0.5; float x = -e + (VERTEX.x + e) * max(open, 0.01); vec2 d = vec2(x, VERTEX.z) - bump; float r = dot(d, d); float sag = 0.35 * sin(3.14159 * clamp((VERTEX.x + e) / span, 0.0, 1.0)) * (1.0 - fall); float rest = 0.012 + 0.07 * pow(nz(q * 3.1), 2.0) + bh * exp(-r / 0.34); float pull = 0.22 * bh * exp(-r / 1.6); VERTEX = vec3(x - d.x * pull, mix(3.42 - sag, rest, fall * fall), VERTEX.z - d.y * pull); }
void fragment(){ vec2 g = abs(fract((q + vec2(q.y, -q.x)) * 4.2) - 0.5); float w = max(g.x, g.y); float edge = max(abs(q.x), abs(q.y)); float a = max(step(0.445, w), step(span * 0.5 - 0.035, edge)); ALPHA = a; ALPHA_SCISSOR_THRESHOLD = 0.5; ALBEDO = vec3(0.2, 0.19, 0.15) * (0.8 + 0.4 * nz(q * 60.0)); ROUGHNESS = 1.0; }";

    public override void Build()
    {
        float hw = Width / 2; var tin = AnnexMesh.Solid(new Color(0.4f, 0.42f, 0.43f), 0.55f, 0.35f); var seam = AnnexMesh.Solid(new Color(0.28f, 0.3f, 0.31f), 0.6f, 0.3f); var black = new StandardMaterial3D { AlbedoColor = new Color(0.004f, 0.004f, 0.005f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }; var rope = AnnexMesh.Solid(new Color(0.24f, 0.22f, 0.17f), 1f); var bone = AnnexMesh.Solid(new Color(0.72f, 0.66f, 0.52f), 0.8f); var red = AnnexMesh.Solid(new Color(0.35f, 0.04f, 0.03f), 0.35f);
        foreach (int s in new[] { -1, 1 }) { Kit.Light(new Vector3(s * 2.9f, H - 0.15f, Zc - 2.4f), new Color(0.88f, 0.95f, 1f), 1.35f, 7.5f); Kit.Light(new Vector3(-s * 2.9f, H - 0.15f, Zc + 2.4f), new Color(0.88f, 0.95f, 1f), 1.35f, 7.5f); }
        foreach (float z in new[] { 1.95f, Depth - 1.95f }) Kit.Light(new Vector3(0, 2.36f, z), new Color(1f, 0.95f, 0.85f), 0.8f, 5.5f);
        // the shaft: a square of sheet metal hung from the ceiling, black inside
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * 1.03f, 3.5f, Zc), new Vector3(0.05f, 0.6f, 2.11f), tin, 1f, false); Kit.Box(new Vector3(0, 3.5f, Zc + s * 1.03f), new Vector3(2.01f, 0.6f, 0.05f), tin, 1f, false); Kit.Box(new Vector3(s * 1.05f, 3.2f, Zc), new Vector3(0.13f, 0.03f, 2.23f), seam, 1f, false); Kit.Box(new Vector3(0, 3.201f, Zc + s * 1.05f), new Vector3(1.97f, 0.03f, 0.13f), seam, 1f, false); foreach (int k in new[] { -1, 1 }) for (int b = -2; b <= 2; b++) AnnexMesh.Ball(Root, new Vector3(s * 1.09f, 3.19f, Zc + b * 0.48f + k * 0.01f), 0.012f, tin); }
        Root.AddChild(new MeshInstance3D { Name = "Dark", Mesh = new QuadMesh { Size = Vector2.One * 2.02f }, MaterialOverride = black, Position = new Vector3(0, H - 0.012f, Zc), RotationDegrees = new Vector3(90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // the ducts it can't get in under
        foreach (float z in new[] { 1.95f, Depth - 1.95f }) { Kit.Box(new Vector3(0, 3.1f, z), new Vector3(Width - 0.02f, 1.38f, 3.0f), tin, 1f, true); for (int k = -2; k <= 2; k++) Kit.Box(new Vector3(k * 1.75f, 3.1f, z), new Vector3(0.06f, 1.4f, 3.05f), seam, 1f, false); foreach (int s in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 }) AnnexMesh.Cyl(Root, new Vector3(s * 3.2f, 3.1f, z + k * 1.51f), 0.012f, 1.38f, seam, null, 8); }
        // the net: rolled up along one side, then not
        _roll = new Node3D { Name = "Roll160", Position = new Vector3(-NetR, 3.45f, Zc) }; Root.AddChild(_roll); AnnexMesh.Cyl(_roll, Vector3.Zero, 0.13f, NetR * 2, rope, new Vector3(90, 0, 0), 12); for (int k = -3; k <= 3; k++) AnnexMesh.Cyl(_roll, new Vector3(0, 0, k * 0.95f), 0.145f, 0.05f, seam, new Vector3(90, 0, 0), 14); foreach (int k in new[] { -1, 1 }) AnnexMesh.Cyl(Root, new Vector3(-NetR, 3.65f, Zc + k * 2.6f), 0.012f, 0.3f, seam, null, 8);
        _mesh = new ShaderMaterial { Shader = _sh ??= new Shader { Code = Net } }; _mesh.SetShaderParameter("span", NetR * 2); _web = new MeshInstance3D { Name = "Net160", Mesh = new PlaneMesh { Size = Vector2.One * NetR * 2, SubdivideWidth = 52, SubdivideDepth = 52 }, MaterialOverride = _mesh, Position = new Vector3(0, 0, Zc), Visible = false, CustomAabb = new Aabb(new Vector3(-3.3f, -0.2f, -3.3f), new Vector3(6.6f, 4, 6.6f)) }; Root.AddChild(_web);
        Lever("Net0", 1, 2.9f, "DROP THE NET", Drop); Lever("Net1", -1, Depth - 2.9f, "DROP THE NET", Drop); foreach (int s in new[] { -1, 1 }) Kit.Plate("IF YOU HEAR IT\nGET UNDER THE DUCTS", new Vector3(s * (hw - 0.006f), 1.85f, s < 0 ? 2.2f : Depth - 2.2f), s < 0 ? 90 : -90, 1f, AnnexPlates.Style.Danger);
        Model("crate133", new Vector3(-3.6f, 0, 4.9f), 24, true); Model("crate133", new Vector3(3.6f, 0, 10.8f), -160, true); Model("bones160", new Vector3(2.9f, 0, 6.2f), 70); Model("bones160", new Vector3(-2.8f, 0, 10.1f), 200);
        _man = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210); _man.Name = "Taken"; Root.AddChild(_man); _man.Patch("20418"); _base = _man.Obj.Position; _man.Visible = false;
        _bones = Throws(9, () => { var n = new Node3D(); float l = 0.09f + 0.02f * _bn++; AnnexMesh.Cyl(n, Vector3.Zero, 0.011f, l, bone, new Vector3(90, 0, 0), 9); foreach (int s in new[] { -1, 1 }) foreach (int k in new[] { -1, 1 }) AnnexMesh.Ball(n, new Vector3(k * 0.01f, 0, s * l / 2), 0.014f, bone); AnnexMesh.Ball(n, new Vector3(0, 0.004f, l * 0.35f), 0.013f, red); return n; }, 0.35f, true); _dust = Throws(12, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.008f, red); return n; }, 0, true);
        _far = Drone("ev160_far.wav", new Vector3(0, 3.6f, Zc), 26, 1);
    }
    int _bn;

    /// <summary>The man, whatever he's doing: every pose from the idle frame, so that nothing adds up.</summary>
    void Man()
    {
        if (!_man.Visible) return; _man.Obj.Position = _base; if (_pose == 2) { _man.Dangle(_t * 9, 1, 25); _man.Reach(Vector3.Up, 0.62f + 0.3f * Mathf.Sin(_t * 7), 0.55f); return; } if (_pose == 4) { _man.SetFrame(19); return; } if (_pose == 3) { _man.SetFrame(236 + _t * 38 % 24); return; }
        _flip = !_flip; _man.SetFrame(_flip ? 210 : 210.001f); var f = -_man.GlobalBasis.Z.Normalized(); var r = f.Cross(Vector3.Up).Normalized(); var up = Vector3.Up; float sh = 0.012f * Mathf.Sin(_t * 23) * _pk, br = 0.03f * Mathf.Sin(_t * 2.6f);
        _man.AimWorld(new[] { "l_thigh" }, new[] { "l_calf" }, f - up * 0.12f - r * 0.16f); _man.AimWorld(new[] { "l_calf" }, new[] { "l_foot" }, -up + f * 0.05f); _man.AimWorld(new[] { "r_thigh" }, new[] { "r_calf" }, -up + f * 0.12f + r * 0.1f); _man.AimWorld(new[] { "r_calf" }, new[] { "r_foot" }, -f - up * 0.1f);
        _man.Obj.GlobalPosition -= up * (_man.BoneWorld("r_calf").Y - _man.GlobalPosition.Y - 0.075f); var dir = (up + f * (0.42f + br + 0.42f * _pk) + r * sh).Normalized(); _man.AimWorld(new[] { "spine1" }, new[] { "neck" }, dir); _man.AimWorld(new[] { "neck" }, new[] { "head" }, (dir + f * 0.75f * _pk - f * 0.35f * _look + up * 0.3f * _look).Normalized());
        var k = _man.BoneWorld("l_calf"); var hd = _man.BoneWorld("head"); var a = (k - r * 0.06f + up * 0.07f - f * 0.03f).Lerp(hd - r * 0.13f + up * 0.13f, _pk); var b = (k + r * 0.09f + up * 0.09f - f * 0.1f).Lerp(hd + r * 0.13f + up * 0.13f, _pk); _man.HandsTo(a, b, r, 1);
    }
    float _look;
    void Drop()
    {
        if (_net) { Say("The net is already down.", 2); return; } _net = true; _roll.Visible = false; _web.Visible = true; Hear("ev160_net.wav", new Vector3(0, 2.5f, Zc), 24); Move(0.42f, u => _open = Ease(u)); Move(0.8f, u => _fall = Mathf.Clamp((u - 0.18f) / 0.72f, 0, 1));
        if (Now == Phase.Running && It is { } it && _p.Y < 3.2f && _st is > 0 and not 6 and not 9 && Mathf.Abs(_p.X) < NetR + 0.2f && Mathf.Abs(_p.Z - Zc) < NetR + 0.2f) { _caught = true; After(0.24f, () => { it.EvDown(); Hear("ev160_tangle.wav", _p, 26); Say("The net comes down with it inside. All four rotors wind themselves tight.", 4); }); }
    }
    protected override void Idle(float dt)
    {
        _t += dt; if (_net) { var at = L(It?.EvBody ?? Vector3.Zero); bool under = _caught && It is { EvFell: true }; if (_caught && !under && _bh > 0 && _fall >= 1) _caught = false; _bump = new Vector2(at.X, at.Z - Zc); _bh = Mathf.MoveToward(_bh, under || _caught && _fall < 1 ? Mathf.Clamp(at.Y + 0.2f, 0.25f, 3) : 0, dt * 9); Web(); }
    }
    void Web() { _mesh.SetShaderParameter("open", _open); _mesh.SetShaderParameter("fall", _fall); _mesh.SetShaderParameter("bh", _bh); _mesh.SetShaderParameter("bump", _bump); }
    protected override void Tell() { Send(0, _open, _fall, _bh); Send(1, _bump.X, _bump.Y, _pose); Send(2, _pk, _look, _t % 100); }
    protected override void Hears(bool running) { _open = Told(0).X; _fall = Told(0).Y; _bh = Told(0).Z; _bump = new Vector2(Told(1).X, Told(1).Y); _pose = Mathf.RoundToInt(Told(1).Z); _pk = Told(2).X; _look = Told(2).Y; _t = Told(2).Z; Web(); Man(); }
    void Go(int s) { _st = s; _st1 = 0; }
    float To(Vector3 d) { var w = W(d) - W(Vector3.Zero); return Mathf.Atan2(-w.X, -w.Z); }
    void Face(Vector3 d, float k) { if (new Vector2(d.X, d.Z).Length() > 0.02f) _yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_yaw), To(d with { Y = 0 }), Mathf.Min(1, k))); }
    /// <summary>Under the ducts, or out of the room: it can't get at anybody there.</summary>
    static bool Low(Vector3 p) => p.Z < Duct + 0.1f || p.Z > Depth0 - Duct - 0.1f; const float Depth0 = 15.6f;
    protected override void Begin() { Go(0); _dives = 0; _caught = _took = false; _pose = 0; _pk = _look = 0; _p = Shaft with { Y = Up }; _yaw = 0; It!.EvHide(W(_p)); _mp = In(-0.7f, 8.5f); _mYaw = To(In(-0.1f, 0) - _mp); _man.Visible = true; Say("Somebody is down on one knee, holding his leg.", 3); }

    void Ring(Vector3 c, float r, float y, float v, float dt) { _ang += v / r * dt; var to = c + new Vector3(Mathf.Sin(_ang) * r, y + 0.08f * Mathf.Sin(_t * 2.1f), Mathf.Cos(_ang) * r); to = to with { X = Mathf.Clamp(to.X, -3.6f, 3.6f), Z = Mathf.Clamp(to.Z, Duct + 0.7f, Depth - Duct - 0.7f) }; var d = to - _p; _p += d * Mathf.Min(1, dt * 3.2f); Face(d, dt * 4); }
    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _st1; _st1 += dt; bool At(float t) => s0 < t && _st1 >= t; float tilt = 0; var me = PlayerLocal; var back = _mp + Vector3.Up * 0.95f;
        if (_caught)
        {
            if (it.EvFell) _p = L(it.EvBody); if (_st < 9) { bool carried = _pose == 2; Go(9); _far.Want = 0; if (carried) { _from = _man.Position; _pose = 4; Move(0.5f, u => _mp = _from.Lerp(_from with { Y = 0 }, In2(u)), () => Hear("ev149_fall.wav", _mp, 18)); } }
            if (_man.Visible && _pose < 2) { _pk = Mathf.MoveToward(_pk, 0, dt * 2); if (_st1 > 1.8f) { _pose = 3; Say("He gets up and runs for it, on the leg that was holding him up a minute ago.", 4); } } else if (_man.Visible && _pose == 3) { var g = In(0, Depth + 0.6f); var d = g - _mp; if (d.Length() < 0.2f) _man.Visible = false; else { _mp += d.Normalized() * 2.9f * dt; _mYaw = To(d); } } Place(); if (_st1 > 0.4f && !it.EvFell) it.EvDown(); return _st1 < 7;
        }
        switch (_st)
        {
            case 0: _far.Want = _st1 > 0.8f ? 1 : 0; if (At(1.4f)) Say("There's a hum in the shaft over his head. It's getting louder.", 3); _look = Ease((_st1 - 1.6f) / 0.7f); if (At(0.5f)) Hear("ev160_hurt.wav", back, 14); if (_st1 > 3.8f) { Go(1); it.EvAt(W(_p), _yaw, 0); Hear("ev160_drop.wav", Shaft with { Y = 3.3f }, 26); } break;
            case 1: { float u = _st1 / 0.95f; _p = Shaft with { Y = Mathf.Lerp(Up, 2.45f, Back(u, 1.2f)) }; _far.Want = 0; Face(_mp - _p, dt * 4); if (At(0.5f)) Say("It drops out of the dark and stops dead in the air.", 3); if (_st1 > 1.5f) { _ang = Mathf.Atan2(_p.X - _mp.X, _p.Z - _mp.Z); Go(2); } break; }
            case 2: Ring(_mp, 2.1f, 2.45f, 3.4f, dt); tilt = -10; _look = 1 - Ease(_st1); _pk = Ease((_st1 - 0.3f) / 0.8f); if (At(1.0f)) Hear("ev160_plead.wav", back, 16); if (_st1 > 4.4f) { Go(3); Hear("shriek160.wav", _p, 28); } break;
            case 3: Face(back - _p, dt * 9); _p += Vector3.Up * dt * 0.3f; tilt = 12 * Ease(_st1 / 0.5f); if (_st1 > 0.8f) { _from = _p; Go(4); } break;
            case 4: { float u = _st1 / 0.5f; _p = _from.Lerp(back + Vector3.Up * 0.12f, u * u); tilt = -42; if (u >= 1) { Go(5); _took = true; _from = _p; _hang = _mp; _pose = 1; _dust.Go(back, 1.6f, 1.4f); Hear("ev160_take.wav", back, 28); Scream(back + Vector3.Up * 1.5f); Say("It has him by the shoulders.", 3); Player.CameraShake = Mathf.Max(Player.CameraShake, 2); } break; }
            case 5:   // up, with him: a lurch, a swing across under the shaft, and gone
            {
                float u = _st1 / 2.9f; var mid = Shaft with { Y = 2.75f }; _p = u < 0.55f ? _from.Lerp(mid, Ease(u / 0.55f)) + Vector3.Up * 0.12f * Mathf.Sin(_st1 * 9) * (1 - u) : mid.Lerp(Shaft with { Y = Up + 0.6f }, In2((u - 0.55f) / 0.45f)); tilt = 9 * Mathf.Sin(_st1 * 5) * (1 - u); _yaw += dt * 70; _mYaw = Mathf.DegToRad(_yaw); if (_p.Y > 1.55f) _pose = 2; var under = _p - _yawF() * 0.06f; float lift = Mathf.Max(0, _p.Y - (_pose == 2 ? 1.74f : 1.3f)); _mp = new Vector3(under.X + 0.05f * Mathf.Sin(_st1 * 6), lift, under.Z + 0.05f * Mathf.Cos(_st1 * 5)); if (_st1 < 0.35f) _mp = _hang.Lerp(_mp, Ease(_st1 / 0.35f)) with { Y = lift };
                if (u >= 1) { _man.Visible = false; it.EvHide(W(_p)); Go(6); } break;
            }
            case 6: if (At(0.4f)) Hear("ev160_eat.wav", Shaft with { Y = 3.6f }, 24); if (At(1.9f)) { _bones.Go(Shaft with { Y = 3.4f }, 0.1f, 0.5f); Hear("ev160_bones.wav", Shaft, 24); } if (At(2.3f)) Say("Some of him comes back down.", 3); if (_st1 > 4) { Go(7); _from = _p = Shaft with { Y = Up }; it.EvAt(W(_p), _yaw, 0); Hear("ev160_drop.wav", Shaft with { Y = 3.3f }, 26); } break;
            case 7: _p = Shaft with { Y = Mathf.Lerp(Up, 2.45f, Back(_st1 / 0.8f, 1.2f)) }; Face(me - _p, dt * 6); if (At(0.5f)) Say("It turns round to you.", 2.5f); if (_st1 > 1) { _ang = Mathf.Atan2(_p.X - me.X, _p.Z - me.Z); Go(10); } break;
            case 10: { bool low = Low(me) || !PlayerInside; Ring(low ? Shaft : me with { Y = 0 }, 2.5f, 2.45f, 3.8f, dt); tilt = -10; if (low) Face(me - _p, dt * 6); if (At(4) && low) Say("It hangs in the middle of the room, looking at you, and doesn't come in under the duct.", 4); if (_st1 > (_dives == 0 ? 2.6f : 2f) && !low) { Go(11); Hear("shriek160.wav", _p, 28); } if (_st1 > 11 || _dives >= 4) Go(8); break; }
            case 11: Face(me - _p, dt * 9); _p += Vector3.Up * dt * 0.3f; tilt = 12 * Ease(_st1 / 0.5f); if (_st1 > 0.85f) { _from = _p; _aim = me with { Y = 0.75f }; Go(12); } break;
            case 12: { float u = _st1 / 0.58f; if (Low(_aim)) { Go(10); break; } _p = _from.Lerp(_aim, u * u); tilt = -40; if (u >= 1) { it.EvAt(W(_p), _yaw, tilt); it.EvStrike(); _dives++; _from = _p; Go(13); } break; }
            case 13: _p = _from.Lerp(_from with { Y = 2.5f }, Ease(_st1 / 0.8f)); if (_st1 > 0.9f) { _ang = Mathf.Atan2(_p.X - me.X, _p.Z - me.Z); Go(10); } break;
            case 8: { float u = _st1 / 2.2f; if (s0 <= 0) { _from = _p; Say("It gives you up, and goes back the way it came.", 3); } _p = u < 0.5f ? _from.Lerp(Shaft with { Y = 2.8f }, Ease(u * 2)) : Shaft with { Y = Mathf.Lerp(2.8f, Up, In2(u * 2 - 1)) }; Face(Shaft - _p, dt * 3); if (u >= 1) { it.EvHide(W(_p)); return false; } break; }
        }
        if (_st is not (0 or 6)) it.EvAt(W(_p), _yaw, tilt); Place(); return T < 80 && Player.KillTimer >= 0;
    }
    Vector3 _yawF() { var f = new Vector3(-Mathf.Sin(Mathf.DegToRad(_yaw)), 0, -Mathf.Cos(Mathf.DegToRad(_yaw))); return L(W(Vector3.Zero) + f); }
    void Place() { if (!_man.Visible) return; _man.Position = _mp; _man.GlobalRotation = new Vector3(0, _mYaw, 0); Man(); }
    protected override void End(bool left) { _far.Want = 0; if (_pose != 4) _man.Visible = false; It?.EvEnd(Gone()); }
    protected override void Aftermath() { }
    protected override void Again() { _man.Visible = false; _net = _caught = false; _open = _fall = _bh = 0; _roll.Visible = true; _web.Visible = false; _bones.Hide(); _dust.Hide(); }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("net1") && _st == 2 && _st1 > 2 || arg.Contains("net2") && _st == 5 && _st1 > 1 || arg.Contains("net3") && _st == 10 && _st1 > 1.2f) if (!_net) Drop(); if (arg.Contains("walk") && _st == 7) to(6.5f); GD.Print($"[evtest] 160 part {_st} {_st1:0.0}s it {_p:0.0} man {_pose} {_man.Visible} {_mp:0.0} net {_open:0.0} {_fall:0.0} {_bh:0.0} caught {_caught} dives {_dives}"); }
}
