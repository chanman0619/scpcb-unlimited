using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-088's event room. Its ability: what he spits eats through anything, and whoever he lays a hand on gets up again as his. An observation booth
/// with somebody in it, beating on the glass, and a door behind them that has just run down its own frame. He takes them by the face. When they're on
/// their feet again he turns to the glass. He can't bear the cold: there's a chiller lever at either end of the corridor.
/// </summary>
public sealed class Ev088 : EventRoom
{
    public override string Scp => "088"; public override string Zone => "HCZ";
    Scp088? It => Its<Scp088>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    protected override void LetOut(AnnexModule m) => (m as Scp088)?.EvLetOut();
    const float Gx = 1.15f, Za = 5.0f, Zb = 10.6f, Gh = 2.7f; static readonly Vector3 Door = new(4.5f, 0, 9.2f), Stand = new(1.75f, 0, 7.2f);
    ShaderMaterial _glass = null!, _slab = null!; CollisionShape3D _pane = null!; AnnexFigure _man = null!; readonly System.Collections.Generic.List<ScpcbD.World.Npcs.NpcZombie> _made = new(); Flung _shard = null!, _sweat = null!; Fader _fizz = null!, _frost = null!; Node3D _leaf = null!;
    int _st, _spits; float _stT, _hole, _melt, _cold, _t, _yaw, _next, _manA, _manB, _manF; Vector3 _p; bool _raised, _chilled; static Shader? _sg;
    const string Glass = @"shader_type spatial; render_mode cull_disabled, depth_draw_never, specular_schlick_ggx;
uniform float hole = 0.0; uniform vec2 at = vec2(0.4, 0.45); uniform vec2 size = vec2(5.6, 2.7); uniform float solid = 0.0;
float h(vec2 p){ return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); } float n(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(h(i), h(i + vec2(1, 0)), f.x), mix(h(i + vec2(0, 1)), h(i + vec2(1, 1)), f.x), f.y); }
void fragment(){ vec2 p = UV * size, c = at * size, d = p - c; float r = hole * 2.0; float e = length(vec2(d.x, d.y < 0.0 ? d.y : d.y / (1.0 + 2.4 * hole))) - r * (0.75 + 0.5 * n(p * 3.0)); if (hole > 0.001 && e < 0.0) discard;
 // it goes soft towards the hole: cloudy, a thick rounded lip, and the last of it hot
 float soft = hole > 0.001 ? 1.0 - smoothstep(0.0, 0.38, e) : 0.0, lip = hole > 0.001 ? 1.0 - smoothstep(0.02, 0.085, e) : 0.0;
 ALBEDO = mix(mix(vec3(0.62, 0.66, 0.68), vec3(0.2, 0.22, 0.22), solid), mix(vec3(0.8, 0.84, 0.84), vec3(0.1, 0.1, 0.09), solid), max(soft * 0.8, lip)); ALPHA = max(mix(0.09, 1.0, solid), max(soft * soft * 0.42, lip * 0.75)); ROUGHNESS = mix(0.08, 0.3, soft); EMISSION = vec3(0.5, 0.22, 0.06) * lip * mix(0.12, 0.7, solid); }";

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var wall = AnnexKit.Mat("whitewall.jpg"); var steel = AnnexMesh.Solid(new Color(0.4f, 0.42f, 0.44f), 0.6f, 0.35f); var dark = AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.022f), 1f); var blue = AnnexMesh.Solid(new Color(0.3f, 0.42f, 0.5f), 0.7f); foreach (float z in new[] { 2.2f, 13.4f }) Kit.Light(new Vector3(-1.2f, h - 0.15f, z), new Color(0.95f, 1f, 0.95f), 1.4f, 8.5f); Kit.Light(new Vector3(-1.9f, h - 0.15f, 7.8f), new Color(0.95f, 1f, 0.95f), 0.8f, 7); var bl = Kit.Light(new Vector3(2.9f, h - 0.75f, 7.6f), new Color(0.85f, 1f, 0.8f), 1.5f, 5.5f);
        // the booth: two ends, a sill, a header, posts, the pane
        foreach (float z in new[] { Za, Zb }) Kit.Box(new Vector3((Gx - 0.07f + hw) / 2, h / 2, z), new Vector3(hw - Gx + 0.07f, h - 0.01f, 0.14f), wall, 1.5f, true); Kit.Box(new Vector3(Gx, (Gh + h) / 2, (Za + Zb) / 2), new Vector3(0.12f, h - Gh - 0.01f, Zb - Za - 0.142f), wall, 1.5f, true); Kit.Box(new Vector3(Gx, 0.03f, (Za + Zb) / 2), new Vector3(0.1f, 0.06f, Zb - Za - 0.27f), steel, 1f, false); foreach (float z in new[] { Za + 0.1f, Zb - 0.1f }) Kit.Box(new Vector3(Gx, Gh / 2, z), new Vector3(0.12f, Gh, 0.06f), steel, 1f, false); Kit.Box(new Vector3(Gx, Gh - 0.03f, (Za + Zb) / 2), new Vector3(0.11f, 0.06f, Zb - Za - 0.26f), steel, 1f, false);
        _glass = new ShaderMaterial { Shader = _sg ??= new Shader { Code = Glass } }; var pane = new MeshInstance3D { Name = "Pane", Mesh = new QuadMesh { Size = new Vector2(Zb - Za - 0.2f, Gh - 0.1f) }, MaterialOverride = _glass, Position = new Vector3(Gx, Gh / 2 + 0.02f, (Za + Zb) / 2), RotationDegrees = new Vector3(0, -90, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; Root.AddChild(pane);
        var body = new StaticBody3D { Name = "PaneBody", CollisionLayer = 1, CollisionMask = 0, Position = pane.Position }; _pane = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.06f, Gh, Zb - Za) } }; body.AddChild(_pane); Root.AddChild(body);
        // the door at the back, and a desk they were at
        Kit.Box(Door + new Vector3(-0.004f, 1.05f, 0), new Vector3(0.008f, 2.1f, 1.0f), dark, 1f, false); foreach (int s in new[] { -1, 1 }) Kit.Box(Door + new Vector3(-0.05f, 1.08f, s * 0.55f), new Vector3(0.1f, 2.16f, 0.1f), steel, 1f, false); Kit.Box(Door + new Vector3(-0.05f, 2.21f, 0), new Vector3(0.1f, 0.1f, 1.2f), steel, 1f, false); _slab = new ShaderMaterial { Shader = _sg }; _slab.SetShaderParameter("solid", 1f); _slab.SetShaderParameter("size", new Vector2(1, 2.1f)); _slab.SetShaderParameter("at", new Vector2(0.5f, 0.35f)); _leaf = new MeshInstance3D { Name = "Leaf", Mesh = new QuadMesh { Size = new Vector2(1, 2.1f) }, MaterialOverride = _slab, Position = Door + new Vector3(-0.03f, 1.05f, 0), RotationDegrees = new Vector3(0, -90, 0) }; Root.AddChild(_leaf);
        Kit.Box(new Vector3(3.1f, 0.72f, 5.5f), new Vector3(1.7f, 0.05f, 0.7f), steel, 1f, true); foreach (float x in new[] { 2.32f, 3.88f }) Kit.Box(new Vector3(x, 0.35f, 5.5f), new Vector3(0.05f, 0.7f, 0.6f), steel, 1f, false); Model("monitor041", new Vector3(4.0f, 0, 6.4f), 90); Kit.Box(new Vector3(2.7f, 0.757f, 5.45f), new Vector3(0.24f, 0.02f, 0.32f), AnnexMesh.Solid(new Color(0.82f, 0.8f, 0.72f), 0.9f), 1f, false); Model("chair121", new Vector3(3.2f, 0, 6.3f), 160);
        // chillers: a duct down the corridor's left side, nozzles towards the booth
        AnnexMesh.Cyl(Root, new Vector3(-hw + 0.3f, h - 0.35f, Depth / 2), 0.22f, Depth - 0.1f, blue, new Vector3(90, 0, 0), 20); for (int k = 0; k < 7; k++) { AnnexMesh.Cyl(Root, new Vector3(-hw + 0.3f, h - 0.35f, 0.9f + k * 2.3f), 0.24f, 0.06f, steel, new Vector3(90, 0, 0), 20); AnnexMesh.Cyl(Root, new Vector3(-hw + 0.56f, h - 0.5f, 2.0f + k * 1.95f), 0.05f, 0.24f, steel, new Vector3(0, 0, 55), 14, 0.09f); } Lever("Cold0", -1, 3.4f, "CHILLER\nEMERGENCY COLD", Chill); Lever("Cold1", -1, 12.2f, "CHILLER\nEMERGENCY COLD", Chill); foreach (float z in new[] { 1.7f, 13.9f }) Kit.Plate("SUBJECT IS TORPID BELOW 14 C\nDO NOT LET IT TOUCH YOU\nTHE GLASS IS RATED FOR 40 SECONDS", new Vector3(-hw + 0.006f, 1.85f, z), 90, 1.0f, AnnexPlates.Style.Caution);
        _man = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, "GFX\\npcs\\scientist2.jpg"); _man.Name = "Man"; Root.AddChild(_man); _man.Visible = false;
        var ice = AnnexMesh.Solid(new Color(0.75f, 0.8f, 0.8f), 0.1f); _shard = Throws(22, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.02f, ice); return n; }); _sweat = Throws(12, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.012f, ice); return n; }); _fizz = Drone("ev088_fizz.wav", new Vector3(Gx, 1.3f, 7.6f), 18, 0); _frost = Drone("ev088_cold.wav", new Vector3(-3, 2.6f, 7.8f), 24, 0);
    }
    void Holes(float glass, float door) { _glass.SetShaderParameter("hole", glass); _slab.SetShaderParameter("hole", door); bool off = glass > 0.72f; if (_pane.Disabled != off) _pane.SetDeferred("disabled", off); _leaf.Visible = door < 0.99f; }
    protected override void Tell() { Send(0, _hole, _melt, _manA); Send(1, _manB, _manF, _t % 100); Send(2, _aim, 0, 0); }
    protected override void Hears(bool running) { if (!running) { Holes(_hole > 0.3f ? 1 : 0, 1); return; } _hole = Told(0).X; if (_aim != Told(2).X) { _aim = Told(2).X; Aim(); } Holes(_hole, Told(0).Y); (_manA, _manB, _manF, _t) = (Told(0).Z, Told(1).X, Told(1).Y, Told(1).Z); Pose(); }
    /// <summary>The one at the glass: a, beating on it 0..1; b, held up by the face; f, the frame of their fall.</summary>
    void Pose()
    {
        if (!_man.Visible) return; if (_manF > 0) { _man.SetFrame(_manF); return; } _wob = !_wob; _man.SetFrame(_wob ? 210 : 210.001f);   // (sampled anew, or the turned bones pile up)
        if (_manB > 0.01f) { _man.Dangle(_t * 9, Mathf.Min(1, _manB), 12 * Mathf.Sin(_t * 17)); return; } if (_manA < 0.01f) return;
        // palms on the pane, one after the other: back a hand's breadth, and flat against it. Never through
        Vector3 On(float side, float ph) { float b = Mathf.Sin(_t * 15 + ph); return W(new Vector3(Gx + 0.075f + 0.17f * Mathf.Max(0, b), 1.44f + 0.05f * b, Stand.Z + side * 0.21f)); }
        _man.HandsTo(On(-1, 0), On(1, Mathf.Pi), (W(Vector3.Back) - W(Vector3.Zero)).Normalized(), _manA);
    }
    bool _wob; const string Who = "0|GFX\\npcs\\classd.b3d|scientist2.jpg|||scales"; const float Down = 19;
    /// <summary>The body on the floor gets up: it's that body, not another (RisenBody).</summary>
    void Rise() { if (_raised || It is not { } it) return; _raised = true; if (it.EvRaise(Who, _man.LieAt(Down), _man.GlobalPosition, W(Vector3.Zero).Y) is { } z) _made.Add(z); _man.Visible = false; }
    protected override void Idle(float dt)
    {
        _t += dt; if (_cold > 0) { float c0 = _cold; _cold -= dt; if ((int)(c0 / 0.5f) != (int)(_cold / 0.5f)) Puff(new Vector3(-0.6f, 1.6f, 7.8f), new Vector3(3.2f, 1.2f, 6.5f), 60, 0.2f, ColdMist, 2.4f, -0.3f); if (PlayerInside) Player.CameraShake = Mathf.Max(Player.CameraShake, 0.2f); } _frost.Want = _cold > 0 ? 1 : 0;
    }
    void Chill() { if (_cold > 0) return; _cold = 5; _chilled = true; Hear("ev088_chill.wav", new Vector3(-3.5f, 3, 7.8f), 30); }
    void Go(int s) { _st = s; _stT = 0; }
    float To(Vector3 d) { var w = W(d) - W(Vector3.Zero); return Mathf.Atan2(-w.X, -w.Z); }
    protected override void Begin() { Go(0); _hole = _melt = 0; _manA = _manB = _manF = 0; _spits = 0; _raised = _chilled = false; It!.EvHide(); _man.Visible = true; _man.Position = Stand; _man.Rotation = new Vector3(0, Mathf.Pi / 2, 0); _p = Door; _next = 0; }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _stT; _stT += dt; bool At(float t) => s0 < t && _stT >= t; var me = PlayerLocal with { Y = 0 }; var grab = Stand + new Vector3(0.1f, 0, 0.74f); void He(float yaw, float speed, float pose = 0) { _yaw = Mathf.LerpAngle(_yaw, yaw, Mathf.Min(1, dt * 5)); it.EvAt(W(_p), _yaw, speed, pose); }
        if (_chilled && _st >= 4 && _st < 8) { Go(8); Say("The cold reaches him. He stops, and all his skin draws tight.", 4); Hear("ev088_groan.wav", _p + Vector3.Up * 1.4f, 24); }
        switch (_st)
        {
            case 0:   // somebody at the glass; the door behind them runs
                _manA = Ease(_stT / 0.4f); if (_stT % 0.42f < dt) Hear($"ev088_bang_{Rand(0, 2)}.wav", new Vector3(Gx, 1.4f, Stand.Z), 20); if (At(0.4f)) Say("There's somebody behind the glass. You can see them shouting. You can't hear a word.", 4); if (At(0.9f)) Hear("ev088_melt.wav", Door + Vector3.Up, 24); _melt = Mathf.Clamp((_stT - 0.9f) / 1.6f, 0, 1); if (_stT > 2.6f) { Go(1); _yaw = To(Vector3.Left); _p = Door + new Vector3(0.1f, 0, 0); } break;
            case 1:   // he comes in, in no hurry
            {
                _manA = 1; if (_stT % 0.3f < dt) Hear($"ev088_bang_{Rand(0, 2)}.wav", new Vector3(Gx, 1.4f, Stand.Z), 20); var d = grab - _p; float l = d.Length(); if (l > 0.06f) { _p += d / l * Mathf.Min(l, 1.25f * dt); He(To(d), 1.25f); } else { Go(2); _from = _yaw; Hear("ev088_grab.wav", Stand + Vector3.Up * 1.5f, 24); } break;
            }
            case 2:   // round by the shoulder, by the face, and up
            {
                float u = Ease(_stT / 0.45f), lift = Hold(_stT, 0.35f, 2.5f, 0.45f); _manA = 1 - u; _manB = Ease((_stT - 0.3f) / 0.4f); He(To(Stand - _p), 0, -0.35f * Hold(_stT, 0.2f, 2.6f, 0.35f)); it.EvHold(W(Stand + new Vector3(0.1f, 1.62f + 0.26f * lift, 0.1f)), Hold(_stT, 0.05f, 2.45f, 0.3f)); _man.Rotation = new Vector3(0, Mathf.Pi / 2 + Mathf.Pi / 2 * u, 0); _man.Position = Stand + new Vector3(0.1f * u + 0.012f * Mathf.Sin(_t * 47) * lift, 0.26f * lift, 0); if (At(0.9f) || At(1.5f) || At(2.0f)) _sweat.Go(Stand + new Vector3(0.1f, 1.7f, 0.25f), 0.5f, 0.5f);
                if (_stT > 2.7f) { it.EvHold(default, 0); Go(3); Say("He lets them go. They fold up on the floor, and their skin goes on moving.", 4); } break;
            }
            case 3:   // down in a heap; and what gets up isn't them
            {
                // dropped: their own fall, on to the floor; a while there, twitching; and that same body gets up
                _manB = 0; if (_man.Visible) { _manF = Mathf.Clamp(1 + (_stT - 0.08f) * 17.5f, 1, Down); _man.Position = Stand + new Vector3(0.1f, 0.26f * (1 - In2(_stT / 0.24f)), 0); if (_stT > 1.7f) _man.Position += new Vector3(0.006f * Mathf.Sin(_t * 53), 0, 0.005f * Mathf.Sin(_t * 61)); } He(To(Stand + new Vector3(0.1f, 0, 0) - _p), 0, -0.5f * (1 - Ease(_stT - 1)));
                if (At(1.0f)) Hear("ev088_fall.wav", Stand, 22); if (At(1.9f)) { Hear("ev088_change.wav", Stand + Vector3.Up * 0.3f, 24); Puff(Stand + new Vector3(0.1f, 0.3f, -0.9f), new Vector3(0.3f, 0.15f, 0.7f), 20, 0.3f, AcidMist, 2.4f, 0.3f); } if (At(2.6f)) { _man.Position = Stand + new Vector3(0.1f, 0, 0); Rise(); } if (_stT > 7.6f) { Go(4); Say("Then they both look at you.", 3); } break;
            }
            case 4:   // the glass: he steps up to it and rears back
                if (_stT < 0.7f) { He(To(me - _p), 0); break; } if (At(0.7f)) { _aim = Mathf.Clamp(me.Z, Za + 1.2f, Zb - 1.2f); Aim(); it.EvSpit(W(new Vector3(Gx, 1.5f, _aim))); } if (_stT > 1.5f) { _hole = 0.04f; Go(5); _shard.Go(new Vector3(Gx - 0.05f, 1.5f, _aim), 1.4f, 1.0f); Hear("ev088_glass.wav", new Vector3(Gx, 1.4f, _aim), 26); _fizz.Want = 1; } break;
            case 5: _hole = Mathf.Min(1, 0.04f + 0.96f * Mathf.Pow(_stT / 2.7f, 1.35f)); { var d = new Vector3(Gx + 0.6f, 0, _aim) - _p; float l = d.Length(); if (!it.EvBusy && l > 0.08f) { _p += d / l * Mathf.Min(l, 0.8f * dt); He(To(d), 0.8f); } else He(To(me - _p), 0); } if (_stT > 2.9f) { Go(6); _fizz.Want = 0; _next = 2.6f; Say("There is no glass any more.", 3); } break;
            case 6:   // out, and at you: a hand if you're near, the other thing if you're not
            {
                _next -= dt; var goal = _p.X > Gx - 0.5f ? new Vector3(Gx - 0.7f, 0, _aim) : me; var d = goal - _p; float l = d.Length(), dm = me.DistanceTo(_p); bool stop = it.EvBusy;
                if (!stop && _next <= 0 && dm is > 1.4f and < 9 && _p.X < Gx && it.EvSees) { it.EvSpit(null); _spits++; _next = 4.2f; stop = true; } if (!stop && l > (goal == me ? 0.75f : 0.05f)) { _p = L(AnnexWorld.Step(A, W(_p), W(goal), Mathf.Min(l, 1.15f * dt), 0.4f, 0.25f)) with { Y = 0 }; He(To(d), 1.15f); } else He(To(me - _p), 0); if (_p.X < Gx && Player.KillTimer >= 0) it.EvTouch(dm, ft); if (_stT > 32 || Player.KillTimer < 0) return false; break;
            }
            case 8:   // back where he came from, stiffly
            {
                if (_stT < 1.3f) { He(_yaw + 0.05f * Mathf.Sin(_t * 40), 0, 0.5f * Ease(_stT / 0.5f)); break; } bool left = _p.X < Gx + 0.3f && _hole > 0.7f; var goal = left ? (Mathf.Abs(_p.Z - _aim) > 0.4f ? new Vector3(Gx - 0.7f, 0, _aim) : new Vector3(Gx + 0.7f, 0, _aim)) : Door + new Vector3(0.2f, 0, 0); var d = goal - _p; float l = d.Length(); if (l < 0.12f && !left) { it.EvHide(); return false; } _p += d / Mathf.Max(l, 0.01f) * Mathf.Min(l, 0.95f * dt); He(To(d), 0.95f); if (_stT > 16) return false; break;
            }
        }
        Holes(_hole, _melt); Pose(); return true;
    }
    float _aim, _from;
    void Aim() => _glass.SetShaderParameter("at", new Vector2((_aim - Za - 0.1f) / (Zb - Za - 0.2f), 0.45f));
    protected override void End(bool left) { _fizz.Want = 0; It?.EvHold(default, 0); if (_st == 3) Rise(); _man.Visible = false; if (_hole > 0.05f && _hole < 1) _hole = 1; Holes(_hole, _melt = 1); It?.EvEnd(Gone()); }
    protected override void Aftermath() { _man.Visible = false; Holes(_hole = 1, _melt = 1); }
    protected override void Again() { _hole = _melt = 0; Holes(0, 0); _man.Visible = false; _cold = 0; foreach (var z in _made) if (GodotObject.IsInstanceValid(z)) z.QueueFree(); _made.Clear(); }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("cold") && _st == 6 && _stT > 3) Chill(); GD.Print($"[evtest] 088 part {_st} {_stT:0.0}s hole {_hole:0.00} door {_melt:0.0} spits {_spits} at {_p:0.0} raised {_raised} cold {_cold:0.0} risen {(_made.Count > 0 && GodotObject.IsInstanceValid(_made[0]) ? $"{L(_made[0].GlobalPosition):0.0} st {_made[0].State} f {_made[0].Frame:0}" : "-")} me {PlayerLocal:0.0}"); }
}
