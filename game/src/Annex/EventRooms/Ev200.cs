using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-200's event room. Its ability: looking at it is what does it. A ward with the beds pushed to the walls and something brown hung up over
/// each; a man stands in the middle with his head back, looking at the ceiling, and can't stop. It comes down to him. Then it turns round to you, and
/// it only comes on while you look: eyes on the floor (or shut), it loses interest, and the way past is open.
/// </summary>
public sealed class Ev200 : EventRoom
{
    public override string Scp => "200"; public override string Zone => "LCZ";
    Scp200? It => Its<Scp200>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    const float H = 3.8f, Zc = 7.8f; AnnexFigure _man = null!; Vector3 _base, _mp, _p, _from; float _mYaw, _yaw, _st1, _t, _roll, _look, _calm; int _st, _pose, _hits; bool _flip; Flung _dust = null!; Flung _blood = null!; Node3D _pool = null!; float _lift; Fader _hum = null!; readonly OmniLight3D?[] _lamp = new OmniLight3D?[3]; float _dim = 1;

    public override void Build()
    {
        float hw = Width / 2; var tile = AnnexKit.Mat("tilefloor.jpg", new Color(0.66f, 0.68f, 0.62f)); var silk = AnnexMesh.Solid(new Color(0.4f, 0.31f, 0.2f), 1f); var pale = AnnexMesh.Solid(new Color(0.6f, 0.54f, 0.42f), 1f); var steel = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.45f), 0.5f, 0.4f);
        for (int i = 0; i < 3; i++) { Kit.Light(new Vector3(0, H - 0.15f, 2.6f + i * 5.2f), new Color(1f, 0.84f, 0.64f), 1.7f, 8.5f); _lamp[i] = new OmniLight3D { Position = new Vector3(0, 2.9f, 2.6f + i * 5.2f), LightColor = new Color(1f, 0.72f, 0.45f), LightEnergy = 1.5f, OmniRange = 8, ShadowEnabled = false }; Root.AddChild(_lamp[i]); }
        Root.AddChild(new OmniLight3D { Position = new Vector3(0.6f, 1.9f, 5.2f), LightColor = new Color(1f, 0.76f, 0.52f), LightEnergy = 0.8f, OmniRange = 4.2f, ShadowEnabled = false });   // (so that what happens in the middle can be seen from the door)
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * (hw - 0.0235f), 0.75f, Depth / 2), new Vector3(0.04f, 1.5f, Depth - 0.02f), tile, 0.8f, false); Kit.Box(new Vector3(s * (hw - 0.0335f), 1.53f, Depth / 2), new Vector3(0.06f, 0.05f, Depth - 0.02f), steel, 1f, false); }
        // the beds along the walls, each with its silk; what hung over them has gone, and the threads haven't
        for (int i = 0; i < 6; i++)
        {
            int s = i % 2 == 0 ? -1 : 1; float z = 3.1f + i / 2 * 4.7f; Model("bed200", new Vector3(s * (hw - 1.15f), 0, z), s * -90); Kit.Collider(new Vector3(s * (hw - 1.15f), 0.32f, z), new Vector3(2.06f, 0.64f, 1.75f)); if (i is 1 or 4) new Sculpt200.Torn(Model("husk200", new Vector3(s * (hw - 1.2f), 0.53f, z), s * -90)).Open(99);
            var g = new Random(200 + i); for (int k = 0; k < 16; k++) { float a = (float)g.NextDouble() * Mathf.Tau; var top = new Vector3(s * (hw - 1.2f) + 0.3f * Mathf.Cos(a), H - 0.02f, z + 0.3f * Mathf.Sin(a)); var low = new Vector3(s * (hw - 1.2f) + 1.0f * Mathf.Cos(a), 0.55f, z + 0.75f * Mathf.Sin(a)); AnnexMesh.Tube(Root, new[] { top, top.Lerp(low, 0.5f) + new Vector3(0, -0.12f, 0), low }, _ => 0.0035f, k % 3 == 0 ? pale : silk, 8, 6); }
        }
        // where it sleeps: a mat of silk on the ceiling
        for (int k = 0; k < 40; k++) { float a = k * 2.4f, r = 0.12f + 0.032f * k; AnnexMesh.Tube(Root, new[] { new Vector3(Mathf.Cos(a) * r, H - 0.02f, Zc + Mathf.Sin(a) * r), new Vector3(Mathf.Cos(a + 0.9f) * r * 0.5f, H - 0.14f, Zc + Mathf.Sin(a + 0.9f) * r * 0.5f), new Vector3(Mathf.Cos(a + 2.2f) * r, H - 0.02f, Zc + Mathf.Sin(a + 2.2f) * r) }, _ => 0.012f, k % 3 == 0 ? pale : silk, 12, 6); }
        foreach (int s in new[] { -1, 1 }) Kit.Plate("IF IT IS AWAKE\nLOOK AT THE FLOOR", new Vector3(s * (hw - 0.046f), 2.0f, s < 0 ? 1.2f : Depth - 1.2f), s < 0 ? 90 : -90, 1f, AnnexPlates.Style.Danger);
        _man = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, "GFX\\npcs\\scientist2.jpg"); _man.Name = "Looking"; Root.AddChild(_man); _base = _man.Obj.Position; _man.Visible = false;
        _dust = Throws(14, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.012f, pale, new Vector3(1, 0.3f, 1.6f)); return n; }, 0, true);
        var red = AnnexMesh.Solid(new Color(0.2f, 0.012f, 0.01f), 0.25f); _blood = Throws(26, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.009f, red, new Vector3(1, 1.5f, 1)); return n; }, 0, true);
        _pool = new Node3D { Name = "Pool", Visible = false }; Root.AddChild(_pool); for (int k = 0; k < 7; k++) { float a = k * 2.1f, q = k == 0 ? 0 : 0.2f + 0.06f * k; AnnexMesh.Cyl(_pool, new Vector3(Mathf.Cos(a) * q, 0.004f + 0.0035f * k, Mathf.Sin(a) * q), k == 0 ? 0.3f : 0.2f - 0.018f * k, 0.003f, red, null, 26); }
        _hum = Drone("wings200.wav", new Vector3(0, 3, Zc), 18, -10);
    }
    /// <summary>_pose: 0 looking up and can't stop; 1 held by the face, clawing at it; 2 lying there; 3 run through and hauled up, kicking less and less; 4 thrown.</summary>
    void Man()
    {
        if (!_man.Visible) return; _man.Obj.Position = _base; if (_pose == 2) { _man.SetFrame(19); return; } _flip = !_flip; var f = -_man.GlobalBasis.Z.Normalized(); var r = f.Cross(Vector3.Up);
        if (_pose is 3 or 4) { float k = _pose == 4 ? 1 : Mathf.Clamp(_lift, 0.06f, 1); _man.Dangle(_t * (3 + 9 * k), k, _pose == 4 ? -20 : 34); if (_pose == 3 && k > 0.35f) Claw(0.9f); return; }
        _man.SetFrame(_flip ? 210 : 210.001f); float back = _pose == 1 ? 0.5f : 0.75f; _man.AimWorld(new[] { "neck" }, new[] { "head" }, (Vector3.Up * (back + 0.02f * Mathf.Sin(_t * 19)) - f * 0.65f + r * (_pose == 1 ? 0.12f * Mathf.Sin(_t * 17) : 0)).Normalized()); if (_pose == 1) Claw(1);
        void Claw(float w) { var face = _man.BoneWorld("head") + f * 0.13f - Vector3.Up * 0.12f; float a = 0.035f * Mathf.Sin(_t * 15), b = 0.035f * Mathf.Sin(_t * 13 + 1); _man.HandsTo(face - r * (0.1f + a) + Vector3.Up * b, face + r * (0.1f + b) + Vector3.Up * a, r, w); }
    }
    void Go(int s) { _st = s; _st1 = 0; }
    float To(Vector3 d) { var w = W(d) - W(Vector3.Zero); return Mathf.Atan2(-w.X, -w.Z); }
    void Face(Vector3 d, float k) { if (new Vector2(d.X, d.Z).Length() > 0.02f) _yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(_yaw), To(d with { Y = 0 }), Mathf.Min(1, k))); }
    protected override void Begin() { Go(0); _hits = 0; _look = _calm = 0; _pose = 0; _roll = 180; _p = new Vector3(0, H - 0.02f, Zc); _yaw = Mathf.RadToDeg(To(In(0, 0) - In(0, 5))); _mp = In(0, 7.2f); _mYaw = To(In(0, 5) - In(0, 7)); It!.EvMan = _man; _pool.Visible = false; _lift = 0; _man.Visible = true; It!.EvAt(W(_p), _yaw, _roll, 0.05f, 1); Say("Somebody is standing in the middle of the ward, facing you, with his head right back.", 4); }
    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _st1; _st1 += dt; bool At(float t) => s0 < t && _st1 >= t; var me = PlayerLocal with { Y = 0 }; float open = 0.1f, low = 0.1f; bool looking = it.EvSeen;
        switch (_st)
        {
            case 0: low = 1; if (At(2.2f)) Say("\"I can't stop,\" he says, quite calmly. \"Don't look up.\"", 4); if (_st1 > 5.5f || Along > 5.8f) { Go(1); _from = _mp; Hear("click200_0.wav", _p, 16); _hum.Want = 0.6f; } _dim = 1; break;
            case 1:   // it takes him (Sculpt200.Act.Grab: the bones go by the same clock)
            {
                float t = _st1; const float Hd = Sculpt200.Hand, St = Sculpt200.Stab, Hl = Sculpt200.Haul, Sh = Sculpt200.Shut, Bu = Sculpt200.Burst; float Up1(float a) => Ease(Mathf.Clamp((t - a) / 0.24f, 0, 1)); float Sag(float a) => 0.07f * Ease(Mathf.Clamp((t - a - 0.24f) / 0.2f, 0, 1)); if (s0 <= 0) it.EvDo(Sculpt200.Act.Grab);
                var over = _from with { Y = H - 0.02f } + (In(0, 1) - In(0, 0)) * 0.46f; _p = new Vector3(0, H - 0.02f, Zc).Lerp(over, Ease(t / 2)); low = t < Hl ? 1 - 0.96f * Ease(t / 2.1f) : 0.04f + 0.34f * (Up1(Hl) + Up1(Hl + 0.5f) + Up1(Hl + 1)) / 3; open = t > Bu ? 1 : t > St && t < Sh ? 0.5f : 0.12f;
                if (At(1.5f)) Say("\"It's looking at me,\" he says. \"Isn't it?\"", 3); if (At(Hd + 0.35f)) { _pose = 1; Hear("body_gasp_0.wav", _mp + Vector3.Up * 1.6f, 14); Hear("hand200_0.wav", _mp + Vector3.Up * 1.6f, 14); }
                if (At(St)) { Hear("claw200.wav", _mp + Vector3.Up * 1.3f, 24); Scream(_mp + Vector3.Up * 1.5f); _blood.Go(_mp + Vector3.Up * 1.3f + (In(0, 0) - In(0, 1)) * 0.3f, 1.6f, 1.5f); Player.CameraShake = Mathf.Max(Player.CameraShake, 3); _lift = 1; _pose = 3; }
                if (t > St) { _lift = t < Sh ? 1 : Mathf.MoveToward(_lift, 0, dt * 0.55f); float y = 0.3f * (Up1(Hl) + Up1(Hl + 0.5f) + Up1(Hl + 1)) - Sag(Hl) - Sag(Hl + 0.5f) - Sag(Hl + 1) + 0.02f * Mathf.Sin(_t * 9) * _lift; float into = Ease(Mathf.Clamp((t - Sh + 0.55f) / 0.7f, 0, 1)); if (t < Bu) _mp = _from + new Vector3(0, y + 0.3f * into, 0) + (In(0, 1) - In(0, 0)) * (-0.13f * into - 0.1f * Ease((t - Hl) / 1.2f)); }
                foreach (float a in new[] { Hl, Hl + 0.5f, Hl + 1 }) if (At(a)) { Hear("grunt200_" + (a > Hl + 0.3f ? 1 : 0) + ".wav", _p + Vector3.Down, 18); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.2f); } if (At(Hl + 0.7f)) _pool.Visible = true; if (_pool.Visible) { _pool.Position = _from with { Y = 0 }; float g = 0.25f + 0.75f * Mathf.Clamp((t - Hl - 0.7f) / 4, 0, 1); _pool.Scale = new Vector3(g, 1, g); }
                if (At(Sh)) { Hear("feed200.wav", _mp + Vector3.Up * 1.5f, 18); Say("The wings close round him. His feet are still going.", 3); } if (At(Sh + 1.1f)) _blood.Go(_mp + Vector3.Up * 0.2f, 0.1f, 0.3f);
                if (At(Bu)) { Hear("shriek200.wav", _p + Vector3.Down, 30); _dust.Go(_mp + Vector3.Up * 1.2f, 1.5f, 1.8f); _blood.Go(_mp + Vector3.Up * 1.2f, 1.6f, 2f); Player.CameraShake = Mathf.Max(Player.CameraShake, 4); _pose = 4; var a = _mp; var b = In(0, 4.4f); Move(0.55f, u => { _mp = a.Lerp(b, u) with { Y = Mathf.Lerp(a.Y, 0, u * u) + 0.25f * Mathf.Sin(Mathf.Pi * u) }; if (u > 0.72f) _pose = 2; }, () => { Hear("ev149_fall.wav", _mp, 20); Hear("fall200.wav", _mp, 14); }); }
                if (t > Sculpt200.GrabFor) { Go(3); _from = _mp; } break;
            }
            case 3: { float u = Mathf.Min(1, _st1 * _st1 / 0.8f); low = _st1 is > 0.7f and < 1.5f ? 0.95f : 0.1f; if (At(0.9f)) { Hear("fall200.wav", _p with { Y = 0 }, 20); Player.CameraShake = Mathf.Max(Player.CameraShake, 2); } _p.Y = Mathf.Lerp(H - 0.02f, 0.05f, u); _roll = 180 * (1 - Ease(_st1 / 0.75f)); Face(me - _p, dt * 6); open = 0.8f * (1 - u) + 0.1f; if (At(1.3f)) it.EvDo(Sculpt200.Act.Fit); if (At(1.4f)) Say("It lets itself down on to the floor, and turns round. It hasn't seen you. It's waiting to be seen.", 5); if (_st1 > 2) Go(4); break; }
            case 4:   // it comes on while it's looked at, and only then
            {
                _look = Mathf.Max(0, _look + (looking ? dt : -dt * 0.7f)); _calm = looking ? 0 : _calm + dt; float d = _p.DistanceTo(me); if (looking) { Face(me - _p, dt * 6); open = Mathf.Clamp(_look / 3, 0.2f, 0.9f); low = 0.45f * Mathf.Min(1, _look / 2); if (d > 1.1f) { var n = _p.MoveToward(me, (0.7f + 0.7f * _look) * dt); if (Mathf.Abs(n.X) > 2.2f) n.X = 2.2f * Mathf.Sign(n.X); _p = n; } }
                else { var side = new Vector3(me.X >= 0 ? -1.5f : 1.5f, 0.05f, Mathf.Clamp(_p.Z, 3, Depth - 3)); if (_calm > 1.2f) { _p = _p.MoveToward(side, 0.6f * dt); Face(side - _p, dt * 2); } }
                if (At(5) && _hits == 0) Say(looking ? "It's nearer than it was. It's nearer every time you look." : "It has stopped. It doesn't seem to know where you are.", 4); if (_look > 1.4f && d < 1.5f) { Go(5); Hear("shriek200.wav", _p, 28); } if (_st1 > 26 || _calm > 14) Go(6); break;
            }
            case 5: open = 1; if (At(0.14f)) it.EvDo(_hits == 0 ? Sculpt200.Act.Blade : Sculpt200.Act.Rake); Face(me - _p, dt * 9); if (At(0.5f)) { it.EvStrike(); _hits++; } if (_st1 > 0.6f) _p = _p.MoveToward(new Vector3(0, 0.05f, Zc), 1.6f * dt); if (_st1 > 2.4f) { if (_hits >= 2) Go(6); else { Go(4); _look = 0; } } break;
            case 6: { if (s0 <= 0) { _from = _p; Say("It goes up the wall and across, and folds itself away.", 3); } float u = Ease(_st1 / 2.2f); _p = _from.Lerp(new Vector3(0, H - 0.02f, Zc), u); _roll = 180 * u; low = 1; open = 0.7f * (1 - u); if (u >= 1) return false; break; }
        }
        _dim = Mathf.MoveToward(_dim, _st >= 4 && looking ? 0.25f : 1, dt * 1.5f); Lamps(); it.EvAt(W(_p), _yaw, _roll, open, low); _hum.Want = open > 0.55f ? 1 : 0; Place(); return T < 80 && Player.KillTimer >= 0;
    }
    void Lamps() { foreach (var l in _lamp) if (l != null) l.LightEnergy = 1.5f * _dim * (_dim < 0.95f ? 0.85f + 0.15f * Mathf.Sin(_t * 37) : 1); }
    void Place() { if (!_man.Visible) return; _man.Position = _mp; _man.GlobalRotation = new Vector3(0, _mYaw, 0); Man(); }
    protected override void Idle(float dt) => _t += dt;
    protected override void Tell() { Send(0, _pose, _t % 100, _dim); Send(1, _lift, 0, 0); }
    protected override void Hears(bool running) { _pose = Mathf.RoundToInt(Told(0).X); _t = Told(0).Y; _dim = Told(0).Z; _lift = Told(1).X; if (It is { } it) it.EvMan = _man; Lamps(); Man(); }
    protected override void End(bool left) { _hum.Want = 0; _dim = 1; Lamps(); if (_pose != 2) _man.Visible = false; It?.EvEnd(Gone()); }
    protected override void Again() { _man.Visible = _pool.Visible = false; _dust.Hide(); _blood.Hide(); }
    protected override void TestStep(int step, string arg, Action<float> to) { if (step <= 2 && arg.Contains("now") && It is { } q && !q.EvOut) q.OutTest(); if (arg.Contains("walk") && _st == 4) to(13f); GD.Print($"[evtest] 200 part {_st} {_st1:0.0}s it {_p:0.0} man {_pose} {_man.Visible} {_mp:0.0} look {_look:0.0} calm {_calm:0.0} seen {It?.EvSeen} hits {_hits} dim {_dim:0.00}"); }
}
