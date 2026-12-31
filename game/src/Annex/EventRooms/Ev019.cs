using System;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-019's event room. Its ability: there are always more of them, no two alike, and some can hardly be seen. The corridor's floor is wired: a board
/// on the wall has a lamp for every square of it with something standing on it. The covers come off the ducts at the far end and they pour out. Count
/// them; then look at the board. There's a steam curtain half way along, and a valve this side of it: when the board says they're in it, turn it.
/// </summary>
public sealed class Ev019 : EventRoom
{
    public override string Scp => "019"; public override string Zone => "HCZ";
    Scp019? It => Its<Scp019>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    protected override void LetOut(AnnexModule m) { base.LetOut(m); (m as Scp019)?.EvLetOut(); }
    const int Nx = 6, Nz = 10; const float Cell = 1.4f, Z0 = 0.8f, Sa = 6.7f, Sb = 8.9f; const int Pack = 9, Ghosts = 3;
    static readonly (int s, float z, float y)[] Ducts = { (-1, 11.4f, 2.35f), (1, 12.6f, 2.35f), (-1, 13.7f, 0.42f), (1, 10.5f, 0.42f), (1, 4.2f, 2.35f), (-1, 3.0f, 2.35f), (1, 1.9f, 0.42f), (-1, 5.1f, 0.42f) };
    readonly Node3D[] _cover = new Node3D[8]; readonly MeshInstance3D[,] _dot = new MeshInstance3D[Nx, Nz]; readonly bool[] _was = new bool[Nx * Nz]; readonly Node3D[] _wheel = new Node3D[2]; Flung _drip = null!; Fader _scrab = null!;
    float _steam, _charge = 1, _t, _beep; int _out, _killed; bool _told, _counted, _dry, _go; float _wait; readonly Vector3[] _pos = new Vector3[Pack]; readonly float[] _face = new float[Pack], _lag = new float[Pack], _leap = new float[Pack]; float _doneT; Node3D _ready = null!; readonly float[] _born = new float[Pack]; readonly int[] _duct = new int[Pack]; readonly Vector3[] _to = new Vector3[Pack];

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.46f), 0.6f, 0.35f); var dark = AnnexMesh.Solid(new Color(0.06f, 0.065f, 0.07f), 0.8f); var seam = AnnexMesh.Solid(new Color(0.16f, 0.17f, 0.18f), 0.9f); var red = AnnexMesh.Solid(new Color(0.62f, 0.1f, 0.07f), 0.6f); var hole = AnnexMesh.Solid(new Color(0.01f, 0.01f, 0.012f), 1f);
        foreach (float z in new[] { 2.4f, 7.8f, 13.2f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.93f, 0.97f, 1f), 1.5f, 9);
        // the wired floor: squares of it, each its own plate
        for (int i = 0; i <= Nx; i++) Kit.Box(new Vector3((i - Nx / 2f) * Cell, 0.0025f, Z0 + Nz * Cell / 2), new Vector3(0.022f, 0.005f, Nz * Cell), seam, 1f, false); for (int k = 0; k <= Nz; k++) Kit.Box(new Vector3(0, 0.0035f, Z0 + k * Cell), new Vector3(Nx * Cell, 0.005f, 0.022f), seam, 1f, false);
        // the board: the corridor seen from above, end for end
        var bc = new Vector3(-hw + 0.05f, 1.85f, 7.8f); Kit.Box(bc, new Vector3(0.1f, 1.3f, 2.3f), steel, 1f, false); Kit.Box(bc + new Vector3(0.052f, 0, 0), new Vector3(0.01f, 1.14f, 2.14f), dark, 1f, false); var off = AnnexMesh.Solid(new Color(0.13f, 0.05f, 0.04f), 0.7f); var on = AnnexMesh.Solid(new Color(1f, 0.25f, 0.12f), 0.5f, 0, 4f);
        for (int i = 0; i < Nx; i++) for (int k = 0; k < Nz; k++) { var at = bc + new Vector3(0.06f, (i - (Nx - 1) / 2f) * 0.18f, (k - (Nz - 1) / 2f) * 0.206f); AnnexMesh.Cyl(Root, at, 0.034f, 0.008f, off, new Vector3(0, 0, 90), 12); var d = _dot[i, k] = AnnexMesh.Ball(Root, at + new Vector3(0.004f, 0, 0), 0.03f, on, new Vector3(0.5f, 1, 1)); d.Name = $"Dot{i}_{k}"; d.Visible = false; }
        foreach (float s in new[] { Sa, Sb }) Kit.Box(bc + new Vector3(0.06f, 0, s - 7.8f + (7.8f - Z0 - Nz * Cell / 2) - (s - 7.8f) * (1 - 0.206f / Cell)), new Vector3(0.006f, 1.1f, 0.012f), AnnexMesh.Solid(new Color(0.75f, 0.6f, 0.15f), 0.8f), 1f, false); Kit.Plate("FLOOR SENSORS\nONE LAMP, ONE SPECIMEN", bc + new Vector3(-0.044f, 0.86f, 0), 90, 0.9f, AnnexPlates.Style.Black);
        // the steam curtain: a slot in the floor either side of it, nozzles down the walls and across the ceiling
        foreach (float z in new[] { Sa, Sb }) { Kit.Box(new Vector3(0, 0.006f, z), new Vector3(Width - 0.05f, 0.012f, 0.14f), dark, 1f, false); for (int k = 0; k < 20; k++) Kit.Box(new Vector3(-4.25f + k * 0.447f, 0.009f, z), new Vector3(0.05f, 0.014f, 0.15f), steel, 1f, false); foreach (int s in new[] { -1, 1 }) { if (s < 0) continue; AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.08f), h / 2, z), 0.045f, h - 0.02f, steel, null, 12); for (int k = 0; k < 6; k++) AnnexMesh.Cyl(Root, new Vector3(s * (hw - 0.14f), 0.5f + k * 0.5f, z), 0.018f, 0.07f, red, new Vector3(0, 0, 90), 8); } AnnexMesh.Cyl(Root, new Vector3(0, h - 0.08f, z), 0.045f, Width - 0.1f, steel, new Vector3(0, 0, 90), 12); }
        // a valve on each side of it
        for (int i = 0; i < 2; i++)
        {
            var at = new Vector3(hw - 0.2f, 1.25f, i == 0 ? 5.6f : 10.0f); var w = _wheel[i] = new Node3D { Name = "Wheel" + i, Position = at }; Root.AddChild(w); AnnexMesh.Torus(w, Vector3.Zero, 0.17f, 0.018f, red, new Vector3(0, 0, 90)); for (int k = 0; k < 3; k++) AnnexMesh.Cyl(w, Vector3.Zero, 0.012f, 0.33f, red, new Vector3(k * 60, 0, 0), 8); AnnexMesh.Cyl(Root, at + new Vector3(0.1f, 0, 0), 0.03f, 0.2f, steel, new Vector3(0, 0, 90), 12);
            AnnexMesh.Tube(Root, new[] { at + new Vector3(0.12f, 0, 0), at + new Vector3(0.12f, 0, i == 0 ? 0.6f : -0.6f), new Vector3(hw - 0.08f, 1.25f, i == 0 ? Sa : Sb) }, _ => 0.035f, steel, 8, 10); ClickBox(at + new Vector3(-0.05f, 0, 0), new Vector3(0.12f, 0.36f, 0.36f), 2.2f, Turn); Kit.Plate("STEAM", at + new Vector3(0.194f, 0.36f, 0), -90, 0.5f, AnnexPlates.Style.Caution);
        }
        _ready = AnnexMesh.Ball(Root, new Vector3(-hw + 0.115f, 2.42f, 8.75f), 0.03f, AnnexMesh.Solid(new Color(0.3f, 1f, 0.4f), 0.4f, 0, 3f)); _ready.Name = "Ready";
        // the ducts, and their covers
        for (int i = 0; i < 8; i++)
        {
            var (s, z, y) = Ducts[i]; var at = new Vector3(s * (hw - 0.004f), y, z); Kit.Box(at, new Vector3(0.008f, 0.62f, 0.82f), hole, 1f, false); foreach (int q in new[] { -1, 1 }) { Kit.Box(at + new Vector3(-s * 0.02f, q * 0.335f, 0), new Vector3(0.05f, 0.05f, 0.92f), steel, 1f, false); Kit.Box(at + new Vector3(-s * 0.02f, 0, q * 0.435f), new Vector3(0.05f, 0.62f, 0.05f), steel, 1f, false); }
            var c = _cover[i] = new Node3D { Name = "Cover" + i }; Root.AddChild(c); for (int k = 0; k < 7; k++) AnnexMesh.Box(c, new Vector3(0, -0.27f + k * 0.09f, 0), new Vector3(0.014f, 0.055f, 0.8f), steel, new Vector3(0, 0, s * 28)); foreach (int q in new[] { -1, 1 }) AnnexMesh.Box(c, new Vector3(-s * 0.012f, 0, q * 0.38f), new Vector3(0.012f, 0.6f, 0.03f), steel); Lid(i);
        }
        Kit.Plate("SPECIMENS LOOSE ON THIS LEVEL\nWATCH THE BOARD, NOT THE FLOOR\nSTEAM WHEN THEY ARE BETWEEN THE LINES", new Vector3(-hw + 0.006f, 1.8f, 1.35f), 90, 1.0f, AnnexPlates.Style.Caution); Kit.Plate("SPECIMENS LOOSE ON THIS LEVEL\nWATCH THE BOARD, NOT THE FLOOR\nSTEAM WHEN THEY ARE BETWEEN THE LINES", new Vector3(hw - 0.006f, 1.8f, 14.4f), -90, 1.0f, AnnexPlates.Style.Caution);
        _scrab = Drone("ev019_scrabble.wav", new Vector3(0, 2, 12), 20, 0); _drip = Throws(16, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.013f, AnnexMesh.Solid(new Color(0.75f, 0.85f, 0.9f), 0.2f)); return n; });
    }
    void Lid(int i) { var (s, z, y) = Ducts[i]; _cover[i].Position = new Vector3(s * (Width / 2 - 0.035f), y, z); _cover[i].Rotation = Vector3.Zero; }

    protected override void Idle(float dt)
    {
        _t += dt; _charge = Mathf.Min(1, _charge + dt / 5.5f); _ready.Visible = _charge >= 1; bool fresh = false; var on = new bool[Nx * Nz];
        void Mark(Vector3 l) { int i = Mathf.FloorToInt(l.X / Cell + Nx / 2f), k = Mathf.FloorToInt((l.Z - Z0) / Cell); if (i >= 0 && i < Nx && k >= 0 && k < Nz) on[i * Nz + k] = true; }
        if (PlayerInside) Mark(PlayerLocal); if (Now == Phase.Running && It is { } it) for (int i = 0; i < Pack; i++) if (it.EvSeen(i) is { } g) Mark(L(g));
        for (int i = 0; i < Nx; i++) for (int k = 0; k < Nz; k++) { int q = i * Nz + k; if (on[q] && !_was[q]) fresh = true; _was[q] = on[q]; if (_dot[i, k].Visible != on[q]) _dot[i, k].Visible = on[q]; } _beep -= dt; if (fresh && _beep <= 0 && Now == Phase.Running) { _beep = 0.16f; Hear("ev019_beep.wav", new Vector3(-4.4f, 1.85f, 7.8f), 12, 0.6f); }
        if (_steam <= 0) return; float s0 = _steam; _steam -= dt;
        if ((int)(s0 / 0.22f) != (int)(_steam / 0.22f)) Puff(new Vector3(0, 1.3f, (Sa + Sb) / 2), new Vector3(Width / 2 - 0.4f, 1.3f, (Sb - Sa) / 2 - 0.2f), 60, 0.4f, SteamWhite, 1.8f);
        if (Now == Phase.Running && It is { } i2) { int k = i2.EvKill(g => L(g).Z > Sa - 0.2f && L(g).Z < Sb + 0.2f); if (k > 0) { _killed += k; Hear($"ev019_die_{Rand(0, 1)}.wav", new Vector3(0, 0.4f, 7.8f), 22); } }
        if (PlayerInside && PlayerLocal.Z > Sa && PlayerLocal.Z < Sb && Player.KillTimer >= 0) { Player.Injuries += dt * 0.6f; Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f); if (Player.Injuries > 4.5f) Player.KillAs(ScpcbD.Player.DeathKind.Burn, null, "Subject D-9341 was scalded to death in a specimen control curtain. The valve had been turned from the same side."); }
    }

    void Turn()
    {
        int n = PlayerLocal.Z < 7.8f ? 0 : 1; float a = _wheel[n].Rotation.X; Move(0.5f, u => _wheel[n].Rotation = new Vector3(a + 3.6f * Ease(u), 0, 0)); Hear("ev019_valve.wav", _wheel[n].Position, 12);
        if (_charge < 1) { Say("The pressure isn't back up yet.", 2); return; } _charge = 0; After(0.3f, () => { _steam = 1.8f; Hear("ev019_steam.wav", new Vector3(0, 1.6f, 7.8f), 30); _drip.Go(new Vector3(0, 3.5f, 7.8f), 0.2f, 2.5f); });
    }

    protected override void Begin() { _told = _counted = _dry = _go = false; _wait = 0; _out = 0; _killed = 0; _doneT = 0; It!.EvPack(Pack, Ghosts); for (int i = 0; i < Pack; i++) { _born[i] = -1; _duct[i] = (Far ? 4 : 0) + i % 4; } }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; int first = Far ? 4 : 0; float s0 = T - dt; bool At(float t) => s0 < t && T >= t; _scrab.Want = T < 3.2f ? Mathf.Min(1, T / 1.5f) : 0; if (_scrab.S != null) _scrab.S.Position = In(0, 12.2f, 2);
        if (!_told && T > 0.7f) { _told = true; Say("Something is running about inside the walls at the other end. A lot of somethings.", 4); }
        // the covers jump on their screws, and come off
        for (int i = 0; i < 4; i++) { int d = first + i; var (s, z, y) = Ducts[d]; float off = 2.5f + i * 0.45f; if (T < off && T > 1.1f && !_dry) _cover[d].Position = new Vector3(s * (Width / 2 - 0.035f - 0.02f * Mathf.Max(0, Mathf.Sin(_t * 31 + i * 2))), y + 0.006f * Mathf.Sin(_t * 43 + i), z); if (!At(off)) continue; float yw = Rnd(-1.5f, 1.5f), far = Rnd(0.7f, 1.3f); Hear($"ev019_cover_{i % 2}.wav", new Vector3(s * 4.3f, y, z), 24); Move(0.55f, u => { _cover[d].Position = new Vector3(s * (Width / 2 - 0.035f - far * u), Mathf.Max(0.03f, Mathf.Lerp(y, 0.03f, In2(u * 1.1f))), z + 0.3f * yw * u); _cover[d].Rotation = new Vector3(0, yw * u, s * Mathf.Pi / 2 * Ease(u)); }, () => Hear($"ev019_cover_{i % 2}.wav", new Vector3(s * 3.4f, 0.1f, z), 14, 0.5f)); }
        // out they come, one on the heels of another: over the edge, down the wall, and off
        for (int i = 0; i < Pack; i++)
        {
            float at = 2.7f + (i % 4) * 0.45f + (i / 4) * (i >= 6 ? 1.7f : 1.1f); if (_born[i] < 0) { if (T < at) continue; _born[i] = 0; _out++; if (i % 2 == 0) Hear($"ev019_chit_{Rand(0, 2)}.wav", new Vector3(Ducts[_duct[i]].s * 4.2f, Ducts[_duct[i]].y, Ducts[_duct[i]].z), 18); }
            if (!it.EvAlive(i)) continue; var (s, z, y) = Ducts[_duct[i]]; _born[i] += dt; float u = _born[i], len = y > 1 ? 0.95f : 0.5f; float wx = s * (Width / 2 - 0.16f);
            if (u < 0.3f) it.EvPut(i, W(new Vector3(s * Mathf.Lerp(Width / 2 + 0.3f, Width / 2 - 0.2f, u / 0.3f), y - 0.18f, z)), new Vector3(0, Yaw(new Vector3(-s, 0, 0)), 0), 3);
            else if (u < len) { float k = (u - 0.3f) / (len - 0.3f); it.EvPut(i, W(new Vector3(wx - s * 0.45f * k * k, Mathf.Lerp(y - 0.18f, 0, In2(k)), z)), new Vector3(-1.2f * Mathf.Sin(Mathf.Min(1, k * 1.2f) * Mathf.Pi), Yaw(new Vector3(-s, 0, 0)), 0), 4); }
            else if (_go)   // at the player, each from its own side, a few with a head start; round each other, over nothing
            {
                if ((_lag[i] -= dt) > 0) { it.EvPut(i, W(_pos[i]), new Vector3(0, _face[i], 0), 1.5f); continue; } var me = PlayerLocal with { Y = 0 }; float a = i * Mathf.Tau / Pack, off = _pos[i].DistanceTo(me); var g = me + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * Mathf.Clamp(off * 0.5f - 0.2f, 0.66f, 1.6f); g.X = Mathf.Clamp(g.X, -4.1f, 4.1f); var from = _pos[i]; for (int j = 0; j < Pack; j++) if (j != i && it.EvAlive(j) && _born[j] >= 0) { var ap = _pos[i] - _pos[j]; float al = ap.Length(); if (al is > 0.001f and < 0.42f) _pos[i] += ap / al * (0.42f - al) * 0.4f; }
                float v = 3.7f + 0.12f * (i * 5 % Pack); if (_pos[i].DistanceTo(g) > 0.08f) _pos[i] = L(AnnexWorld.Step(A, W(_pos[i]), W(g), Mathf.Min(v * dt, _pos[i].DistanceTo(g)), 0.2f, 0.18f)) with { Y = 0 }; float went = _pos[i].DistanceTo(from) / Mathf.Max(dt, 0.001f); _face[i] = Mathf.LerpAngle(_face[i], Yaw(went > 1.2f ? _pos[i] - from : me - _pos[i]), Mathf.Min(1, dt * 14)); _leap[i] = Mathf.Max(0, _leap[i] - dt * 3.2f);
                if (off < 0.95f && Player.KillTimer >= 0 && it.EvBite(i, ft)) { _leap[i] = 1; if (Rand(0, 2) == 0) Hear($"ev019_chit_{Rand(0, 2)}.wav", _pos[i], 12, 0.7f); } float lp = Mathf.Sin(_leap[i] * Mathf.Pi); it.EvPut(i, W(_pos[i] + Vector3.Up * (0.03f * Mathf.Abs(Mathf.Sin(_t * 13 + i)) * Mathf.Min(1, went / 3) + 0.42f * lp) + (me - _pos[i]) * 0.4f * lp), new Vector3(0.7f * lp, _face[i], 0), went, lp <= 0);
            }
            else   // down: over to the others, where they wait for the last of them, never quite still
            {
                if (_born[i] - dt < len) _pos[i] = new Vector3(s * (Width / 2 - 0.61f), 0, z); var g = In((i % 5 - 2) * 1.35f + 0.4f * (i / 5), 11.6f + (i / 5) * 1.3f + 0.25f * (i % 3)); var d = g - _pos[i]; float dl = d.Length(); bool mv = dl > 0.12f; if (mv) { _pos[i] += d / dl * Mathf.Min(dl, 3.4f * dt); _face[i] = Mathf.LerpAngle(_face[i], Yaw(d), Mathf.Min(1, dt * 12)); } else _face[i] = Mathf.LerpAngle(_face[i], Yaw(PlayerLocal - _pos[i]) + 0.5f * Mathf.Sin(_t * 1.7f + i * 2), Mathf.Min(1, dt * 7));
                it.EvPut(i, W(_pos[i] + Vector3.Up * (mv ? 0 : 0.035f * Mathf.Max(0, Mathf.Sin(_t * 9 + i * 1.9f)))), new Vector3(0, _face[i], 0), mv ? 3.4f : 0.5f + 0.5f * Mathf.Sin(_t * 5 + i));
            }
        }
        if (!_go && _out > 0) { bool all = _out == Pack; for (int i = 0; i < Pack; i++) all &= !it.EvAlive(i) || _born[i] > 2.0f; if (all) _wait += dt; if (_wait > 2.2f || Along > 9.2f && _out > 4) { _go = true; for (int i = 0; i < Pack; i++) { _lag[i] = 0.13f * (i * 4 % Pack); _leap[i] = 0; } Hear("ev019_chit_2.wav", In(0, 12, 0.5f), 26); Hear("ev019_scrabble.wav", In(0, 12, 0.5f), 22); Say("They all come at once.", 2.5f); } }
        if (!_counted && _wait > 0.3f) { _counted = true; int live = 0; for (int i = 0; i < Pack; i++) if (it.EvAlive(i)) live++; if (live > 2) Say("The board has more lamps lit than there are of them that you can see.", 4); }
        int left = 0; for (int i = 0; i < Pack; i++) if (it.EvAlive(i)) left++; if (_out == Pack && left == 0) { _doneT += dt; if (_doneT > 1.2f) { Say("The board goes dark. One lamp is left on it, and that's you.", 5); return false; } }
        return T < 70;
    }
    float Yaw(Vector3 local) { var d = W(local) - W(Vector3.Zero); return Mathf.Atan2(-d.X, -d.Z); }

    protected override void End(bool left) { _scrab.Want = 0; for (int i = 0; i < Pack; i++) _born[i] = 99; It?.EvEnd(); }
    bool Hit() { int n = 0; for (int i = 0; i < Pack; i++) if (It!.EvSeen(i) is { } g && Mathf.Abs(L(g).Z - 7.8f) < 2.6f) n++; return n > 0; }
    protected override void Aftermath() { for (int i = 0; i < 4; i++) { var (s, _, _) = Ducts[i]; _cover[i].Position = new Vector3(s * 3.4f, 0.03f, Ducts[i].z); _cover[i].Rotation = new Vector3(0, i, s * Mathf.Pi / 2); } }
    protected override void Again() { for (int i = 0; i < 8; i++) Lid(i); _charge = 1; _steam = 0; }
    protected override void TestStep(int step, string arg, Action<float> to) { if (arg.Contains("steam") && _go && _charge >= 1 && Hit()) Turn(); int n = 0; foreach (var d in _dot) if (d.Visible) n++; int live = 0; for (int i = 0; i < Pack; i++) if (It!.EvAlive(i)) live++; GD.Print($"[evtest] 019 out {_out} alive {live} killed {_killed} lamps {n} charge {_charge:0.0} at {string.Join(" ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, Pack), i => It!.EvSeen(i) is { } g ? $"{L(g).X:0.0},{L(g).Z:0.0}" : "-"))}"); }
}
