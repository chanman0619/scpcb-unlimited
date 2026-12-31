using System;
using System.Collections.Generic;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-121's event room. Its ability: it's made of furniture, and furniture is made of it. An intake corridor, chairs and tables along its walls with
/// tags on. When you look away, they've moved. When you've gone past enough of them they come together in the middle and get up. If it has been well
/// treated, it comes to have a look at you, and goes. If it hasn't, it puts its head down: stand in front of one of the pillars, and don't be there.
/// </summary>
public sealed class Ev121 : EventRoom
{
    public override string Scp => "121"; public override string Zone => "HCZ";
    Scp121? It => Its<Scp121>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    static readonly (string n, float x, float z, float yaw, float up)[] Set = { ("chair121", -3.6f, 5.0f, 60, 0.45f), ("stool121", 3.7f, 5.6f, 0, 0.3f), ("chair121", 3.6f, 7.0f, -80, 0.7f), ("nightstand122", -3.8f, 6.9f, 90, 0.5f), ("chair121", -3.5f, 8.6f, 110, 0.9f), ("stool121", 3.5f, 8.8f, 30, 0.8f), ("chair121", 3.7f, 10.2f, -110, 1.1f), ("nightstand122", -3.8f, 10.4f, 90, 0.6f), ("books121", 2.9f, 9.6f, 20, 1.0f), ("chair121", -3.0f, 9.7f, 200, 1.2f) };
    static readonly Vector3 Mid = new(0, 0, 7.8f); static readonly (float x, float z)[] Pillars = { (-2.3f, 3.7f), (2.3f, 3.7f), (-2.3f, 11.9f), (2.3f, 11.9f) };
    readonly Node3D[] _f = new Node3D[Set.Length]; readonly Vector3[] _at = new Vector3[Set.Length]; readonly float[] _yw = new float[Set.Length]; Flung _wood = null!, _dust = null!; Fader _creak = null!;
    int _st, _moves, _charges, _in; float _stT, _t, _creep, _size, _yaw, _bits; Vector3 _p, _dash; bool _hit, _told;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var conc = AnnexKit.Mat("concretewall.jpg"); var band = AnnexMesh.Solid(new Color(0.75f, 0.6f, 0.13f), 0.9f); var black = AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.9f); var line = AnnexMesh.Solid(new Color(0.7f, 0.68f, 0.6f), 0.95f);
        foreach (float z in new[] { 2.2f, 7.8f, 13.4f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.93f, 0.8f), 1.5f, 9);
        foreach (var (x, z) in Pillars) { Kit.Box(new Vector3(x, h / 2, z), new Vector3(0.7f, h - 0.01f, 0.7f), conc, 1.6f, true); for (int k = 0; k < 4; k++) Kit.Box(new Vector3(x, 0.15f + k * 0.3f, z), new Vector3(0.716f, 0.15f, 0.716f), k % 2 == 0 ? band : black, 1f, false); }
        // where each piece was set down: an outline on the floor, and a number
        for (int i = 0; i < Set.Length; i++) { var s = Set[i]; if (s.n == "books121") continue; foreach (int q in new[] { -1, 1 }) { Kit.Box(new Vector3(s.x, 0.003f, s.z + q * 0.36f), new Vector3(0.76f, 0.006f, 0.035f), line, 1f, false); Kit.Box(new Vector3(s.x + q * 0.36f, 0.0035f, s.z), new Vector3(0.035f, 0.006f, 0.7f), line, 1f, false); } }
        for (int i = 0; i < Set.Length; i++) { var s = Set[i]; var n = _f[i] = Model(s.n, new Vector3(s.x, 0, s.z), s.yaw); n.Name = "Piece" + i; }
        Kit.Plate("FURNITURE INTAKE\nEVERY PIECE STANDS ON ITS MARK\nIF ONE DOES NOT, CALL IOTA-71", new Vector3(-hw + 0.006f, 1.85f, 1.9f), 90, 1.1f, AnnexPlates.Style.Caution); Kit.Plate("FURNITURE INTAKE\nEVERY PIECE STANDS ON ITS MARK\nIF ONE DOES NOT, CALL IOTA-71", new Vector3(hw - 0.006f, 1.85f, 13.7f), -90, 1.1f, AnnexPlates.Style.Caution); Kit.Plate("TODAY: 10 PIECES", new Vector3(hw - 0.006f, 1.85f, 7.8f), -90, 0.9f, AnnexPlates.Style.Black);
        var w = AnnexMesh.Solid(new Color(0.42f, 0.27f, 0.15f), 0.85f); int c = 0; _wood = Throws(18, () => { var n = new Node3D(); float l = 0.12f + 0.05f * (c++ % 5); AnnexMesh.Box(n, Vector3.Zero, new Vector3(0.05f, 0.022f, l), w); return n; }, 0.3f, true); var g = AnnexMesh.Solid(new Color(0.5f, 0.48f, 0.45f), 1f); _dust = Throws(16, () => { var n = new Node3D(); AnnexMesh.Box(n, Vector3.Zero, new Vector3(0.05f, 0.04f, 0.045f), g); return n; }, 0.2f, true); _creak = Drone("ev121_creak.wav", Mid + Vector3.Up, 18, 0);
    }
    void Home(int i) { var s = Set[i]; _at[i] = new Vector3(s.x, 0, s.z); _yw[i] = s.yaw; _f[i].Visible = true; _f[i].Position = _at[i]; _f[i].RotationDegrees = new Vector3(0, s.yaw, 0); }
    void Go(int s) { _st = s; _stT = 0; }
    float To(Vector3 d) { var w = W(d) - W(Vector3.Zero); return Mathf.Atan2(-w.X, -w.Z); }
    protected override void Begin() { for (int i = 0; i < Set.Length; i++) Home(i); It!.EvHide(); Go(0); _moves = _charges = _in = 0; _creep = 1.2f; _told = false; _p = Mid; }
    protected override void Idle(float dt) => _t += dt;

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; if (!it.EvOut) return false; float s0 = _stT; _stT += dt; bool At(float t) => s0 < t && _stT >= t; var me = PlayerLocal with { Y = 0 };
        switch (_st)
        {
            case 0:   // only what nobody is looking at
                if ((_creep -= dt) <= 0)
                {
                    _creep = 0.35f; int pick = -1; for (int k = 0; k < Set.Length; k++) { int i = (k + _moves) % Set.Length; if (!Watched(W(_at[i])) && _at[i].DistanceTo(me) > 1.0f) { pick = i; break; } }
                    if (pick >= 0) { _moves++; var to = Mid + new Vector3(Mathf.Sin(pick * 2.4f), 0, Mathf.Cos(pick * 2.4f)) * 1.3f; _at[pick] = _at[pick].MoveToward(to, 0.75f); _yw[pick] += 35 * (pick % 2 == 0 ? 1 : -1); _f[pick].Position = _at[pick]; _f[pick].RotationDegrees = new Vector3(0, _yw[pick], 0); Hear($"ev121_scrape_{Rand(0, 2)}.wav", _at[pick] with { Y = 0.2f }, 15); _creep = Rnd(0.7f, 1.3f); if (!_told) { _told = true; SayNear(W(PlayerLocal), "Behind you, a chair is moved.", 3); } }
                }
                if (_stT > 13 || _moves >= 9 || Along > 6.4f && _stT > 2) { Go(1); Hear("ev121_gather.wav", Mid + Vector3.Up * 0.5f, 28); Say("Everything in the room that has legs starts to walk.", 4); for (int i = 0; i < Set.Length; i++) _from[i] = _f[i].Position; } break;
            case 1:   // they come in from the walls, hopping from leg to leg, tip up, and are part of something
                _creak.Want = 1; _bits = 0; _in = 0;
                for (int i = 0; i < Set.Length; i++)
                {
                    float st = 0.17f * i, u = Mathf.Clamp((_stT - st) / 1.15f, 0, 1), k = Mathf.Clamp((_stT - st - 1.15f) / 0.45f, 0, 1); if (k >= 1) { if (_f[i].Visible) { _f[i].Visible = false; Hear($"ev121_knock_{i % 3}.wav", Mid + Vector3.Up * 0.8f, 20); } _in++; continue; } float a = i * 2.4f; var ring = Mid + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.75f; var p = _from[i].Lerp(ring, Ease(u)); float hop = Mathf.Sin(u * 21 + i), on = Mathf.Sin(Mathf.Min(1, u * 1.1f) * Mathf.Pi); p = p.Lerp(Mid, Ease(k)); p.Y = 0.05f * Mathf.Abs(hop) * on + Set[i].up * Ease(k); _f[i].Position = p; _f[i].RotationDegrees = new Vector3(9 * hop * on - 75 * Ease(k), _yw[i] + 130 * Ease(u) + 90 * k, 8 * Mathf.Cos(u * 21 + i) * on + 40 * k * (i % 2 == 0 ? 1 : -1));
                }
                _bits = _in / (float)Set.Length; if (_in > 0) { _size = Mathf.Lerp(0.2f, it.EvFull, Ease(_bits)); _yaw = To(me - Mid); it.EvAt(W(Mid), _yaw, 0, _size * (1 + 0.04f * Mathf.Sin(_t * 23) * (1 - _bits)), Mathf.Max(0.12f, _bits), 0.9f * (1 - _bits)); }
                if (_in == Set.Length) { Go(2); Hear("ev121_up.wav", Mid + Vector3.Up, 28); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f); } break;
            case 2:   // up: it shakes itself, and looks at you
                _creak.Want = 0.6f; _yaw = Mathf.LerpAngle(_yaw, To(me - _p), Mathf.Min(1, dt * 3)); it.EvAt(W(_p), _yaw + 0.13f * Mathf.Sin(_t * 26) * Hold(_stT, 0.2f, 0.9f, 0.2f), 0, _size, 1, -0.5f * Ease(_stT)); if (_stT > 1.7f) { Go(it.EvHostile ? 3 : 8); if (!it.EvHostile) Say("It stands there, a chair leg off the floor. It doesn't seem to mind you.", 4); } break;
            case 3:   // the head goes down, a foot rakes the floor
            {
                if (At(0.05f)) { Hear("ev121_roar.wav", _p + Vector3.Up, 28); Say(_charges == 0 ? "It puts its head down." : "It turns round.", 2); } if (_stT < 1.0f) _yaw = Mathf.LerpAngle(_yaw, To(me - _p), Mathf.Min(1, dt * 6)); float rake = Mathf.Sin(_stT * 11) * Hold(_stT, 0.3f, 0.95f, 0.2f); it.EvAt(W(_p + new Vector3(0, 0, 0.0f)), _yaw, 0.5f * Mathf.Abs(rake), _size * (1 - 0.05f * Ease(_stT / 0.8f)), 1, Ease(_stT / 0.6f));
                if (At(0.45f) || At(0.75f)) Hear($"ev121_scrape_{Rand(0, 2)}.wav", _p, 20); if (_stT > 1.15f) { Go(4); _dash = me - _p; _dash = _dash.Length() > 0.1f ? _dash.Normalized() : Vector3.Back; _yaw = To(_dash); _hit = false; Hear("ev121_run.wav", _p + Vector3.Up, 28); } break;
            }
            case 4:   // in a straight line, at the speed of a car
            {
                float v = 6.6f * Mathf.Min(1, _stT / 0.35f); var from = _p; var next = L(AnnexWorld.Step(A, W(_p), W(_p + _dash * 2), v * dt, 0.4f, 0.4f)) with { Y = 0 }; bool stop = _stT > 0.4f && next.DistanceTo(from) < v * dt * 0.4f; _p = next; it.EvAt(W(_p), _yaw, v, _size, 1, 0.9f); if (_stT % 0.17f < dt) { Hear($"ev121_knock_{Rand(0, 2)}.wav", _p, 18, 0.5f); Player.CameraShake = Mathf.Max(Player.CameraShake, 0.6f); }
                if (!_hit && Player.KillTimer >= 0 && me.DistanceTo(_p) < 0.55f + 0.5f * _size) { _hit = true; Hear("ev121_crash.wav", me + Vector3.Up, 22, 0.7f); Player.Injuries += 0.9f; Player.CameraShake = 5; Player.HurtBy(DeathKind.Pounce, W(_p)); Say("A dining suite hits you at the speed of a car.", 3); if (Player.Injuries > 4) Player.KillAs(DeathKind.Pounce, W(_p), "Subject D-9341: killed by blunt force. Splinters recovered from the wounds were matched to a three-piece suite."); }
                if (stop || _stT > 2.6f || _p.Z < 0.3f || _p.Z > Depth - 0.3f) { Go(5); if (stop) { Hear("ev121_crash.wav", _p + Vector3.Up * 0.8f, 30); _wood.Go(_p + _dash * 0.4f + Vector3.Up * 0.9f, 2.6f, 2.2f); _dust.Go(_p + _dash * 0.6f + Vector3.Up * 0.9f, 1.6f, 1.6f); Player.CameraShake = Mathf.Max(Player.CameraShake, 3); it.EvHurt(); ScpcbD.World.Npcs.NpcHuman.Noise(W(_p), 18); } _charges++; } break;
            }
            case 5: { float dz = Hold(_stT, 0.02f, 0.9f, 0.3f); it.EvAt(W(_p - _dash * 0.25f * Ease(_stT / 0.3f)), _yaw + 0.22f * dz * Mathf.Sin(_t * 7), 0, _size, 1 - 0.35f * dz, 0.4f + 0.3f * Mathf.Sin(_t * 9) * dz); if (_stT > 1.5f) { _p -= _dash * 0.25f; if (_charges >= 3 || Along > 13.6f || Player.KillTimer < 0) { Go(6); Say("Something in it has had enough. It comes apart, a chair at a time, and walks off.", 4); Hear("ev121_gather.wav", _p + Vector3.Up, 24); Scatter(); } else Go(3); } break; }
            case 6:   // apart again, each piece on its own way, and out of the door
                it.EvHide(); _creak.Want = 0; for (int i = 0; i < Set.Length; i++) { if (!_f[i].Visible) continue; float u = Mathf.Clamp(_stT / 0.5f, 0, 1), hop = Mathf.Sin(_stT * 19 + i); var o = In(0, Depth + 1).Z; var dst = new Vector3(_from[i].X * 0.55f, 0, o); var p = _p.Lerp(_from[i], Ease(u)); if (_stT > 0.5f) p = _from[i].MoveToward(dst, (_stT - 0.5f) * (3.2f + 0.25f * i)); p.Y = 0.06f * Mathf.Abs(hop) + 0.7f * (1 - u); _f[i].Position = p; _f[i].RotationDegrees = new Vector3(10 * hop, _yw[i] + 200 * u, 9 * Mathf.Cos(_stT * 19 + i)); if (Mathf.Abs(p.Z - o) < 0.05f) _f[i].Visible = false; } if (_stT % 0.24f < dt) Hear($"ev121_knock_{Rand(0, 2)}.wav", _p, 20, 0.5f); bool any = false; foreach (var n in _f) any |= n.Visible; return any && _stT < 9;
            case 8:   // a friend of the house: it walks up, sniffs, and goes
            {
                var to = me - _p; float d = to.Length(); _yaw = Mathf.LerpAngle(_yaw, To(to), Mathf.Min(1, dt * 4)); float v = d > 1.7f && _stT < 7 ? 1.2f : 0; if (v > 0) _p += to / d * v * dt; it.EvAt(W(_p), _yaw, v, _size, 1, v > 0 ? 0.1f : 0.5f + 0.25f * Mathf.Sin(_t * 5)); if (v == 0 && _sniff == 0) { _sniff = _stT; Hear("ev121_scrape_1.wav", _p + Vector3.Up, 12, 0.5f); Say("It leans down and smells your sleeve. It smells of somebody's hallway.", 4); } if (_sniff > 0 && _stT > _sniff + 2.8f || _stT > 11) { _sniff = 0; Go(6); Scatter(); } break;
            }
        }
        return true;
    }
    readonly Vector3[] _from = new Vector3[Set.Length]; float _sniff;
    void Scatter() { for (int i = 0; i < Set.Length; i++) { float a = i * 2.4f; _from[i] = new Vector3(Mathf.Clamp(_p.X + Mathf.Sin(a) * 1.3f, -3.6f, 3.6f), 0, Mathf.Clamp(_p.Z + Mathf.Cos(a) * 1.3f, 0.8f, Depth - 0.8f)); _f[i].Visible = true; } }

    protected override void End(bool left) { _creak.Want = 0; _sniff = 0; foreach (var n in _f) n.Visible = false; It?.EvEnd(Gone()); }
    protected override void Aftermath() { foreach (var n in _f) n.Visible = false; }
    protected override void Again() { for (int i = 0; i < Set.Length; i++) Home(i); _wood.Hide(); _dust.Hide(); }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("angry") && step == 4) It!.EvMood(-2); if (arg.Contains("walk") && step == 7) to(6.8f); if (arg.Contains("away") && step == 4) Player.Teleport(W(In(0, 3.2f, 0.7f)), Mathf.DegToRad(RootYawDeg + (Far ? 180 : 0))); GD.Print($"[evtest] 121 part {_st} {_stT:0.0}s moves {_moves} in {_in} charges {_charges} at {_p:0.0} hit {_hit} hostile {It!.EvHostile}"); }
}
