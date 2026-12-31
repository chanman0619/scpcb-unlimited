using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-075's event room. Its ability: it leaps, and what it lands on dissolves; and it can't live without water. A wet corridor with a steel table in
/// it. The table's legs go soft, one after another, and what was under it comes out: across the floor, up a wall, and through the air at you. In the
/// middle hangs a hopper of silica gel over a marked ring, with a lever on either side: let it jump at you there, and pull.
/// </summary>
public sealed class Ev075 : EventRoom
{
    public override string Scp => "075"; public override string Zone => "HCZ";
    Scp075? It => Its<Scp075>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    protected override void LetOut(AnnexModule m) => (m as Scp075)?.EvLetOut();
    static readonly Vector3 Table = new(1.5f, 0, 10.2f), Ring = new(0, 0, 7.8f); const int Leaps = 6;
    readonly Node3D[] _leg = new Node3D[4]; Node3D _top = null!, _gate = null!, _puddle = null!; readonly Node3D[] _pool = new Node3D[Leaps]; Flung _acid = null!, _beads = null!; Fader _slime = null!, _drip = null!; readonly float[] _poolT = new float[Leaps];
    int _st, _leaps; float _stT, _load = 1, _pour, _t; Vector3 _p, _up = Vector3.Up, _f = Vector3.Forward, _from, _to, _fromUp; int _wall; Vector3 Tab => Far ? Table with { Z = Depth - Table.Z } : Table;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.46f, 0.48f, 0.5f), 0.55f, 0.4f); var dark = AnnexMesh.Solid(new Color(0.07f, 0.075f, 0.08f), 0.9f); var yellow = AnnexMesh.Solid(new Color(0.72f, 0.57f, 0.12f), 0.9f); var pipe = AnnexMesh.Solid(new Color(0.25f, 0.36f, 0.34f), 0.7f); var white = AnnexMesh.Solid(new Color(0.86f, 0.87f, 0.84f), 0.8f);
        foreach (float z in new[] { 2.4f, 7.8f, 13.2f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.88f, 1f, 0.92f), 2.3f, 10);
        // the table: a top and four legs, each its own
        var tr = new Node3D { Name = "Table", Position = Table }; Root.AddChild(tr); _top = new Node3D { Name = "Top", Position = new Vector3(0, 0.86f, 0) }; tr.AddChild(_top); AnnexMesh.Box(_top, Vector3.Zero, new Vector3(1.7f, 0.04f, 0.8f), steel); AnnexMesh.Box(_top, new Vector3(0, -0.05f, 0), new Vector3(1.6f, 0.06f, 0.7f), steel); AnnexMesh.Box(_top, new Vector3(-0.45f, 0.12f, 0.05f), new Vector3(0.42f, 0.2f, 0.32f), AnnexMesh.Solid(new Color(0.3f, 0.36f, 0.33f), 0.8f)); AnnexMesh.Box(_top, new Vector3(-0.45f, 0.235f, 0.05f), new Vector3(0.12f, 0.03f, 0.04f), dark); AnnexMesh.Cyl(_top, new Vector3(0.35f, 0.1f, -0.1f), 0.09f, 0.16f, AnnexMesh.Solid(new Color(0.7f, 0.72f, 0.7f), 0.4f), null, 18); AnnexMesh.Box(_top, new Vector3(0.55f, 0.035f, 0.2f), new Vector3(0.22f, 0.03f, 0.3f), white, new Vector3(0, 14, 0));
        for (int i = 0; i < 4; i++) { var l = _leg[i] = new Node3D { Name = "Leg" + i, Position = new Vector3((i % 2 * 2 - 1) * 0.76f, 0, (i / 2 * 2 - 1) * 0.32f) }; tr.AddChild(l); AnnexMesh.Box(l, new Vector3(0, 0.4f, 0), new Vector3(0.05f, 0.8f, 0.05f), steel); AnnexMesh.Cyl(l, new Vector3(0, 0.01f, 0), 0.05f, 0.02f, dark, null, 12); }
        StandardMaterial3D Acid() => new() { AlbedoTexture = TextureCache.Load(AnnexMesh.AssetPath("acid088.png")), AlbedoColor = new Color(0.75f, 0.8f, 0.62f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.12f }; Node3D Splat(string n, float s, float y) { var m = new MeshInstance3D { Name = n, Mesh = new PlaneMesh { Size = Vector2.One * s }, MaterialOverride = Acid(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(0, y, 0), Visible = false }; Root.AddChild(m); return m; }
        _puddle = Splat("Puddle", 2.4f, 0.010f); for (int i = 0; i < Leaps; i++) _pool[i] = Splat("Pool" + i, 1.5f, 0.012f + 0.0015f * i);
        // pipes along the walls, and what has been running off them for years; a gutter with a grating either side
        foreach (int s in new[] { -1, 1 }) { foreach (float y in new[] { 2.95f, 3.2f }) { AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.14f), y, Depth / 2), y < 3 ? 0.05f : 0.08f, Depth - 0.1f, pipe, new Vector3(90, 0, 0), 14); for (int k = 0; k < 6; k++) AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.14f), y, 1.4f + k * 2.6f), y < 3 ? 0.065f : 0.1f, 0.07f, steel, new Vector3(90, 0, 0), 14); } Kit.Box(new Vector3(s * (hw - 0.22f), 0.004f, Depth / 2), new Vector3(0.26f, 0.008f, Depth - 0.2f), dark, 1f, false); for (int k = 0; k < 52; k++) Kit.Box(new Vector3(s * (hw - 0.22f), 0.008f, 0.4f + k * 0.29f), new Vector3(0.25f, 0.01f, 0.03f), steel, 1f, false); }
        // the hopper, and the ring under it
        AnnexMesh.Cyl(Root, Ring + new Vector3(0, 3.35f, 0), 0.55f, 0.85f, steel, null, 26); AnnexMesh.Cyl(Root, Ring + new Vector3(0, 2.75f, 0), 0.16f, 0.4f, steel, null, 26, 0.55f); AnnexMesh.Cyl(Root, Ring + new Vector3(0, 2.5f, 0), 0.17f, 0.12f, dark, null, 20); foreach (float y in new[] { 3.0f, 3.7f }) AnnexMesh.Cyl(Root, Ring + new Vector3(0, y, 0), 0.575f, 0.05f, yellow, null, 26); _gate = new Node3D { Name = "Gate", Position = Ring + new Vector3(0, 2.43f, 0) }; Root.AddChild(_gate); AnnexMesh.Cyl(_gate, Vector3.Zero, 0.18f, 0.02f, yellow, null, 20);
        AnnexMesh.Torus(Root, Ring + new Vector3(0, 0.002f, 0), 1.25f, 0.035f, yellow, null).Scale = new Vector3(1, 0.12f, 1); for (int k = 0; k < 8; k++) Kit.Box(Ring + new Vector3(Mathf.Sin(k * Mathf.Pi / 4) * 1.42f, 0.003f, Mathf.Cos(k * Mathf.Pi / 4) * 1.42f), new Vector3(0.06f, 0.006f, 0.22f), yellow, 1f, false, null, k * 45);
        foreach (int s in new[] { -1, 1 }) Lever("Lever" + s, s, s < 0 ? 6.4f : 9.2f, "SILICA HOPPER", Pour); foreach (int s in new[] { -1, 1 }) Kit.Plate("IT NEEDS WATER. THERE IS SOME IN YOU.\nDRY IT IN THE RING.", new Vector3(s * (hw - 0.006f), 1.85f, s < 0 ? 2.2f : 13.4f), s < 0 ? 90 : -90, 1.0f, AnnexPlates.Style.Caution);
        var goo = AnnexMesh.Solid(new Color(0.5f, 0.56f, 0.3f), 0.15f); _acid = Throws(20, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.016f, goo); return n; }); int c = 0; _beads = Throws(70, () => { var n = new Node3D(); float r = 0.012f + 0.004f * (c++ % 3); AnnexMesh.Ball(n, new Vector3(0, r - 0.02f, 0), r, white); return n; }, 0.25f, true);
        _sheen = Kit.Light(Table, new Color(0.75f, 1f, 0.5f), 0.22f, 1.6f, false, false); _sheen.Name = "Sheen"; _sheen.Visible = false;
        _slime = Drone("ev075_slime.wav", Table, 14, 2); _drip = Drone("ev075_drip.wav", new Vector3(3.8f, 2, 6), 14, -6);
    }
    protected override void Idle(float dt)
    {
        _t += dt; _drip.Want = 1; bool sh = Now == Phase.Running && _st is > 0 and < 7; if (_sheen.Visible != sh) _sheen.Visible = sh; _sheen.Position = _p + _up * 0.22f; _load = Mathf.Min(1, _load + dt / 7); _pour = Mathf.Max(0, _pour - dt); _gate.Position = Ring + new Vector3(0.3f * Hold(1.3f - _pour, 0, 1.0f, 0.15f) * (_pour > 0 ? 1 : 0), 2.43f, 0);
        for (int i = 0; i < Leaps; i++) if (_poolT[i] > 0) { _poolT[i] -= dt; if (_poolT[i] <= 0) { _pool[i].Visible = false; continue; } _pool[i].Scale = Vector3.One * (Mathf.Min(1, (12 - _poolT[i]) * 3 + 0.3f) * Mathf.Min(1, _poolT[i] / 2)); if (PlayerInside && Player.KillTimer >= 0 && (PlayerLocal with { Y = 0 }).DistanceTo(_pool[i].Position with { Y = 0 }) < 0.5f) { Player.Injuries += dt * 0.12f; Player.CameraShake = Mathf.Max(Player.CameraShake, 0.4f); } }
    }
    OmniLight3D _sheen = null!;
    void Pour() { if (_load < 1) { Say("The hopper is still filling.", 2); return; } _load = 0; After(0.25f, () => { _pour = 1.3f; Hear("ev075_beads.wav", Ring + Vector3.Up, 22); _beads.Go(Ring + Vector3.Up * 2.4f, 0.4f, 0.7f); Puff(Ring + Vector3.Up * 0.4f, new Vector3(0.6f, 0.3f, 0.6f), 24, 0.25f, SteamWhite, 1.8f, 0.1f); }); }
    void Go(int s) { _st = s; _stT = 0; }
    protected override void Begin() { Go(0); It!.EvHide(); _leaps = 0; _p = Tab; _up = Vector3.Up; _f = In(0, 0) - Tab; ((Node3D)_top.GetParent()).Position = Tab; _puddle.Position = Tab with { Y = 0.01f }; }
    void Put(float speed, float dt, float shut = 0) => It!.EvAt(W(_p), (W(_up) - W(Vector3.Zero)).Normalized(), (W(_f) - W(Vector3.Zero)).Normalized(), speed, dt, shut);

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s0 = _stT; _stT += dt; bool At(float t) => s0 < t && _stT >= t; var me = PlayerLocal with { Y = 0 }; if (_slime.S != null) _slime.S.Position = _p;
        if (_st != 0 && _st != 4 && _up.Y > 0.9f && _pour > 0.1f && _pour < 1.05f && (_p with { Y = 0 }).DistanceTo(Ring) < 1.35f) { _slime.Want = 0; Hear("ev075_dry.wav", _p, 20); it.EvDry("The beads bury it. When they stop rattling there's a small grey shell lying on the floor, quite dry."); return false; }
        switch (_st)
        {
            case 0:   // the legs: each softens, bows, and runs down into the puddle; the top goes with them
            {
                if (At(0.05f)) { Hear("ev075_eat.wav", Tab, 24); Say("Something is hissing under the table.", 3); } float g = Mathf.Min(1, _stT / 2.6f); _puddle.Visible = true; _puddle.Scale = Vector3.One * (0.15f + 0.85f * Ease(g)); var ys = new float[4];
                for (int i = 0; i < 4; i++) { float u = Mathf.Clamp((_stT - 0.3f - 0.35f * i) / 1.5f, 0, 1), m = In2(u); _leg[i].Scale = new Vector3(1 + 0.8f * m, Mathf.Max(0.03f, 1 - m), 1 + 0.8f * m); _leg[i].Rotation = new Vector3(0.35f * Mathf.Sin(i * 2.1f) * m, 0, 0.35f * Mathf.Cos(i * 1.7f) * m); ys[i] = 0.8f * (1 - m); }
                _top.Position = new Vector3(0, 0.06f + (ys[0] + ys[1] + ys[2] + ys[3]) / 4, 0); _top.Rotation = new Vector3(-Mathf.Atan2((ys[2] + ys[3] - ys[0] - ys[1]) / 2, 0.64f), 0, Mathf.Atan2((ys[1] + ys[3] - ys[0] - ys[2]) / 2, 1.52f)); if (At(0.6f) || At(1.3f)) Puff(Tab + Vector3.Up * 0.3f, new Vector3(0.7f, 0.2f, 0.35f), 16, 0.28f, AcidMist, 2, 0.5f); if (At(1.6f)) { Hear("ev075_table.wav", Tab, 24); _acid.Go(Tab + Vector3.Up * 0.15f, 1.6f, 1.4f); } if (_stT > 3.1f) { Go(1); _p = Tab + (In(0, 0) - Tab).Normalized() * 0.75f; _wall = Tab.X > 0 ? 1 : -1; Say("A snail, no bigger than your fist, comes out of the slurry. It has its eyes on you.", 4); } break;
            }
            case 1:   // over the floor to the foot of a wall, and up it
            {
                _slime.Want = 1; var foot = new Vector3(_wall * (Width / 2 - 0.02f), 0, Mathf.MoveToward(_p.Z, me.Z, 0.9f)); if (_up.Y > 0.5f && Mathf.Abs(_p.X - foot.X) > 0.1f) { var d = foot - _p; _f = _f.Normalized().Lerp(d.Normalized(), Mathf.Min(1, dt * 7)); _p += d.Normalized() * 1.7f * dt; _up = Vector3.Up; Put(1.7f, dt); }
                else { var n = new Vector3(-_wall, 0, 0); _up = _up.Lerp(n, Mathf.Min(1, dt * 9)).Normalized(); _p.X = foot.X; _p.Y += 1.5f * dt; _f = Vector3.Up; Put(1.5f, dt); if (_p.Y > 1.7f) { _up = n; Go(2); } } break;
            }
            case 2:   // along the wall till you're in reach
            {
                float dz = me.Z - _p.Z, off = Mathf.Abs(dz); var fw = new Vector3(0, 0.25f * Mathf.Sin(_t * 2.2f), Mathf.Sign(dz)); _f = _f.Lerp(fw, Mathf.Min(1, dt * 6)); if (off > 1.3f) { _p += _f.Normalized() * 2.1f * dt; _p.Y = Mathf.Clamp(_p.Y, 1.2f, 2.3f); _p.X = _wall * (Width / 2 - 0.02f); Put(2.1f, dt); } else { _f = _f.Lerp(me - _p with { X = me.X }, 0.1f); Put(0, dt); if (_stT > 0.35f) Go(3); } if (_stT > 9) Go(3); break;
            }
            case 3:   // it draws in: the eyes go, the shell tips back
                _slime.Want = 0; if (At(0.02f)) Hear("ev075_wind.wav", _p, 20); Put(0, dt, Ease(_stT / 0.5f) * (0.92f + 0.08f * Mathf.Sin(_t * 60))); if (_stT > 0.85f) { _from = _p; _fromUp = _up; _to = me with { X = Mathf.Clamp(me.X, -4.1f, 4.1f) }; Go(4); Hear("ev075_leap.wav", _p, 22); _acid.Go(_p, 0.6f, 0.8f); } break;
            case 4:
            {
                float len = 0.34f + 0.035f * _from.DistanceTo(_to), u = Mathf.Min(1, _stT / len); _p = _from.Lerp(_to, u) + Vector3.Up * (0.75f * Mathf.Sin(u * Mathf.Pi)); _up = _fromUp.Lerp(Vector3.Up, Ease(u)).Normalized(); _f = (_to - _from) with { Y = 0.6f * (0.5f - u) }; Put(0, dt, 0.25f + 0.75f * Mathf.Abs(u - 0.4f));
                if (u >= 1) { _p = _to; _up = Vector3.Up; int k = _leaps % Leaps; _pool[k].Position = _p with { Y = _pool[k].Position.Y }; _pool[k].Rotation = new Vector3(0, Rnd(0, 6), 0); _pool[k].Visible = true; _poolT[k] = 12; _acid.Go(_p + Vector3.Up * 0.1f, 2.4f, 1.8f); Hear("ev075_splat.wav", _p, 24); if (Player.KillTimer >= 0 && me.DistanceTo(_p) < 0.8f) it.EvHit(); _leaps++; Puff(_p + Vector3.Up * 0.15f, new Vector3(0.25f, 0.08f, 0.25f), 12, 0.3f, AcidMist, 1.6f, 0.5f); Go(5); } break;
            }
            case 5: Put(0, dt, 1 - Ease(_stT / 0.7f)); if (_stT < 1.7f) break; if (_leaps >= Leaps || Player.KillTimer < 0) { Go(6); Say("It has had enough of you. It slides away over the edge of the gutter.", 4); break; } _wall = _p.X > 0 ? 1 : -1; if (_p.DistanceTo(me) is > 1.1f and < 3.0f && _leaps % 2 == 1) Go(3); else Go(1); break;
            case 6: { _slime.Want = 1; var g = new Vector3((_p.X > 0 ? 1 : -1) * (Width / 2 - 0.22f), 0, _p.Z + 0.01f); var d = g - _p; if (d.Length() < 0.1f || _stT > 5) { it.EvHide(); return false; } _f = d; _p += d.Normalized() * 1.6f * dt; Put(1.6f, dt); break; }
        }
        return T < 80;
    }
    protected override void End(bool left) { _slime.Want = 0; It?.EvEnd(Gone()); if (_st == 0) Aftermath(); }
    protected override void Aftermath() { for (int i = 0; i < 4; i++) _leg[i].Scale = new Vector3(1.8f, 0.03f, 1.8f); _top.Position = new Vector3(0, 0.06f, 0); _top.Rotation = Vector3.Zero; _puddle.Visible = true; _puddle.Position = Tab with { Y = 0.01f }; }
    protected override void Again() { for (int i = 0; i < 4; i++) { _leg[i].Scale = Vector3.One; _leg[i].Rotation = Vector3.Zero; } ((Node3D)_top.GetParent()).Position = Table; _top.Position = new Vector3(0, 0.86f, 0); _top.Rotation = Vector3.Zero; _puddle.Visible = false; _beads.Hide(); foreach (var p in _pool) p.Visible = false; _load = 1; }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("ring")) { if (step == 8) to(7.8f); if (_st == 5 && _load >= 1) Pour(); } GD.Print($"[evtest] 075 part {_st} {_stT:0.0}s leaps {_leaps} at {_p:0.0} load {_load:0.0} me {PlayerLocal:0.0}"); }
}
