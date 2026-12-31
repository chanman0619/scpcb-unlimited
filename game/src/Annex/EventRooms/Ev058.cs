using System;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-058's event room. Its abilities: it goes along walls and ceilings as fast as along a floor, its tentacles reach three metres, what's in its sting
/// burns, and it never stops talking. A service corridor under a hung ceiling. Somebody is talking up there. The panels jump one after another,
/// nearer; two of them come down, and it's hanging there. It draws its whips back, and runs, along the ceiling, over you: get down.
/// It drops behind you, sets the floor alight between you and the way back, and goes over you once more on its way out.
/// </summary>
public sealed class Ev058 : EventRoom
{
    public override string Scp => "058"; public override string Zone => "HCZ";
    Scp058? It => Its<Scp058>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    const int N = 8; const float Z0 = 2.6f, P = 1.3f, Cy = 3.0f, Up = 3.42f;
    readonly Node3D[] _pan = new Node3D[N]; readonly bool[] _down = new bool[N]; readonly OmniLight3D[] _lamp = new OmniLight3D[3]; readonly StandardMaterial3D[] _tube = new StandardMaterial3D[3]; readonly float[] _lampK = { 1, 1, 1 };
    Fader _talk = null!; Flung _dust = null!, _spark = null!; int _st, _k, _words; float _stT, _at, _t; bool _hit; float _yaw, _wind, _sting; static readonly float[] LampZ = { 4.55f, 7.8f, 11.05f };

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var tile = AnnexKit.Mat("ceiling.jpg"); var bar = AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.57f), 0.6f, 0.2f); var dark = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.9f); var steel = AnnexMesh.Solid(new Color(0.38f, 0.39f, 0.41f), 0.6f, 0.3f);
        foreach (float z in new[] { 1.1f, 14.5f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.95f, 0.85f), 1.3f, 7);
        // the hung ceiling: tiles either side, eight loose ones down the middle, the bars they rest on, hangers, a fascia at each end
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * 2.86f, Cy + 0.01f, 7.8f), new Vector3(3.26f, 0.02f, N * P), tile, 1.3f, false); Kit.Box(new Vector3(s * 1.22f, Cy + 0.005f, 7.8f), new Vector3(0.05f, 0.05f, N * P), bar, 1f, false); }
        for (int i = 0; i <= N; i++) { float z = Z0 + i * P; foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * 2.87f, Cy - 0.006f, z), new Vector3(3.24f, 0.022f, 0.04f), bar, 1f, false); Kit.Box(new Vector3(s * 1.22f, Cy + 0.42f, z), new Vector3(0.012f, 0.76f, 0.012f), bar, 1f, false); } }
        foreach (float z in new[] { Z0, Z0 + N * P }) Kit.Box(new Vector3(0, (Cy + h) / 2, z), new Vector3(Width - 0.01f, h - Cy - 0.01f, 0.05f), steel, 1f, false);
        for (int i = 0; i < N; i++) { var n = _pan[i] = new Node3D { Name = "Panel" + i }; Root.AddChild(n); var m = AnnexMesh.Box(n, Vector3.Zero, new Vector3(2.36f, 0.022f, P - 0.05f), tile); AnnexMesh.Box(n, new Vector3(0, 0.02f, 0), new Vector3(2.3f, 0.018f, P - 0.11f), dark); Home(i); }
        for (int i = 0; i < 3; i++) { _tube[i] = (StandardMaterial3D)AnnexMesh.Solid(new Color(1f, 0.96f, 0.88f), 0.5f, 0, 2.4f).Duplicate(); foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * 2.5f, Cy - 0.045f, LampZ[i]), new Vector3(0.3f, 0.07f, 1.2f), steel, 1f, false); var g = AnnexMesh.Box(Root, new Vector3(s * 2.5f, Cy - 0.085f, LampZ[i]), new Vector3(0.22f, 0.014f, 1.12f), _tube[i]); g.Name = $"Tube{i}{(s < 0 ? "L" : "R")}"; } _lamp[i] = Kit.Light(new Vector3(0, Cy - 0.45f, LampZ[i]), new Color(1f, 0.95f, 0.86f), 2.0f, 7.5f, false, false); _lamp[i].Name = "Lamp" + i; }
        // the corridor: a pump set and its pipes on one side, lockers and a trolley on the other
        AnnexMesh.Cyl(Root, new Vector3(-hw + 0.55f, 0.55f, 5.4f), 0.32f, 1.1f, steel, null, 20); AnnexMesh.Cyl(Root, new Vector3(-hw + 0.55f, 0.55f, 6.5f), 0.32f, 1.1f, steel, null, 20); foreach (float z in new[] { 5.4f, 6.5f }) { AnnexMesh.Ball(Root, new Vector3(-hw + 0.55f, 1.1f, z), 0.32f, steel, new Vector3(1, 0.45f, 1)); AnnexMesh.Tube(Root, new[] { new Vector3(-hw + 0.55f, 1.2f, z), new Vector3(-hw + 0.55f, 1.6f, z), new Vector3(-hw + 0.15f, 1.8f, z), new Vector3(-hw + 0.15f, Cy, z) }, _ => 0.05f, dark, 18, 10); }
        for (int i = 0; i < 2; i++) Model("locker", new Vector3(hw - 0.3f, 0, 4.7f + i * 0.94f), 90, true); Model("trolley150", new Vector3(hw - 0.55f, 0, 9.4f), 90, true); Model("bench144", new Vector3(-hw + 0.4f, 0, 10.6f), 90, true); Model("bin125", new Vector3(hw - 0.4f, 0, 12.2f), 0, true);
        Kit.Plate("CEILING VOID: NO ACCESS\nIF YOU HEAR IT TALKING,\nIT IS OVER YOU", new Vector3(-hw + 0.006f, 1.85f, 1.5f), 90, 1.0f, AnnexPlates.Style.Caution); Kit.Plate("CEILING VOID: NO ACCESS\nIF YOU HEAR IT TALKING,\nIT IS OVER YOU", new Vector3(hw - 0.006f, 1.85f, 14.1f), -90, 1.0f, AnnexPlates.Style.Caution);
        _talk = Drone("ev058_talk.wav", new Vector3(0, Cy + 0.4f, 11), 20, 0); var grit = AnnexMesh.Solid(new Color(0.75f, 0.74f, 0.7f), 1f); _dust = Throws(20, () => { var n = new Node3D(); AnnexMesh.Box(n, Vector3.Zero, new Vector3(0.05f, 0.014f, 0.04f), grit); return n; }, 0.12f, true);
        var hot = AnnexMesh.Solid(new Color(1f, 0.8f, 0.4f), 0.5f, 0, 5f); _spark = Throws(16, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, 0.009f, hot); return n; }, 0.35f);
    }

    void Home(int i) { _down[i] = false; _pan[i].Position = new Vector3(0, Cy + 0.012f, Z0 + (i + 0.5f) * P); _pan[i].Rotation = Vector3.Zero; }
    protected override void Idle(float dt)
    {
        _t += dt; for (int i = 0; i < 3; i++) { _lampK[i] = Mathf.Min(1, _lampK[i] + (_lampK[i] > 0 ? dt * 1.2f : 0)); float k = _lampK[i] <= 0 ? 0 : _lampK[i] < 1 && Mathf.Sin(_t * 55 + i) + Mathf.Sin(_t * 33) > 0.2f ? 0.25f : 1; _lamp[i].LightEnergy = 2.0f * k; _tube[i].EmissionEnergyMultiplier = 0.05f + 2.35f * k; }
        if (Now != Phase.Running) _talk.Want = 0;
    }
    int Pan(float along) { int k = Mathf.FloorToInt((along - Z0) / P); return k < 0 || k >= N ? -1 : Far ? N - 1 - k : k; }
    /// <summary>Something heavy sets a foot on it: it jumps in its frame, and the dust comes down.</summary>
    void Thump(float along)
    {
        int i = Pan(along); if (i < 0) return; var at = new Vector3(0, Cy, Z0 + (i + 0.5f) * P); Hear($"ev058_thump_{Rand(0, 2)}.wav", at, 22); Player.CameraShake = Mathf.Max(Player.CameraShake, 0.7f); _dust.Go(at + new Vector3(Rnd(-0.8f, 0.8f), -0.05f, 0), 0.2f, 0.7f); int li = Mathf.Clamp((int)((at.Z - 2.9f) / 3.3f), 0, 2); if (_lampK[li] > 0) _lampK[li] = 0.45f; if (_down[i]) return;
        float tilt = Rnd(-0.05f, 0.05f); Move(0.42f, u => { if (_down[i]) return; float a = Mathf.Exp(-5 * u) * Mathf.Cos(u * 20) * Mathf.Min(1, u * 12) * (1 - u); _pan[i].Position = at + new Vector3(0, 0.012f - 0.09f * a, 0); _pan[i].Rotation = new Vector3(tilt * a * 3, 0, tilt * a * 2); });
    }
    /// <summary>And comes through it.</summary>
    void Burst(int i, float shake = 0.8f)
    {
        if (i < 0 || _down[i]) return; _down[i] = true; var from = _pan[i].Position; float z = from.Z, x = Rnd(-0.9f, 0.9f), rx = Rnd(-2.6f, 2.6f), rz = Rnd(-0.9f, 0.9f), yw = Rnd(-0.9f, 0.9f), lie = 0.025f + 0.012f * i; Hear($"ev058_panel_{Rand(0, 1)}.wav", from, 24); _dust.Go(from + new Vector3(0, -0.1f, 0), 0.6f, 1.8f); Player.CameraShake = Mathf.Max(Player.CameraShake, shake);
        Move(0.62f, u => { float f = In2(u); _pan[i].Position = new Vector3(x * u, Mathf.Lerp(from.Y, lie + 0.25f * Mathf.Sin(u * Mathf.Pi) * (1 - u), f), z + 0.3f * yw * u); _pan[i].Rotation = new Vector3(rx * (1 - f) * Mathf.Min(1, u * 5), yw * u, rz * (1 - f) * Mathf.Min(1, u * 5)); }, () => { _pan[i].Rotation = new Vector3(0, yw, 0); Hear($"ev058_thump_{Rand(0, 2)}.wav", new Vector3(x, 0.05f, z), 16, 0.5f); });
    }

    void Go(int st) { _st = st; _stT = 0; }
    protected override void Begin() { Go(0); _hit = false; _words = Rand(0, 4); _k = -1; It!.EvAt(W(In(0, 12.4f, Up + 0.9f)), 0, Mathf.Pi, 0); It.EvHide(); _wind = _sting = 0; }
    Vector3 Ceil(float along, float y = Up) => W(In(0, along, y));
    /// <summary>Looking back at the way the player came in (1), or on the way they're going (-1).</summary>
    float Face(int back) => Mathf.DegToRad(RootYawDeg + (Far == back > 0 ? 180 : 0));

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; float s = _stT; _stT += dt; bool At(float t) => s < t && _stT >= t; if (_talk.S != null) _talk.S.Position = In(0, _st < 1 ? Mathf.Max(6, 12.4f - T * 1.8f) : _at, Cy + 0.2f); _talk.Want = _st == 9 ? 0 : _st < 1 ? 0.7f : 1;
        void Word(float sec) => A.Ui.Caption(Scp058.EvWord(_words++), sec);
        switch (_st)
        {
            case 0:   // it's up there
                if (At(0.3f)) Word(4.5f); for (int k = 0; k < 5; k++) if (At(0.9f + k * 0.62f)) Thump(12.3f - k * 1.3f); if (At(2.0f)) Say("Somebody is talking in the ceiling, very fast, and walking about while they do it.", 4);
                if (_stT > 4.3f) { _at = Mathf.Clamp(Along + 3.3f, 5.8f, 11.6f); int i = Pan(_at); Burst(i, 3); Burst(Pan(_at + P)); Burst(Pan(_at - P), 3); Scream(In(0, _at, Cy - 0.4f)); Go(1); }
                break;
            case 1:   // down out of the dark, the wrong way up
            {
                float y = Mathf.Lerp(Up + 1.7f, Up, Back(_stT / 0.55f, 1.4f)); if (At(1.0f)) Hear("ev058_lash_0.wav", In(0, _at, 2.2f), 20); float lash = Hold(_stT, 1.05f, 1.35f, 0.16f); _wind = Hold(_stT, 0.5f, 0.95f, 0.3f) - lash; it.EvWhips(_wind, _wind * 0.7f); it.EvAt(Ceil(_at, y), Face(1) + 0.12f * Mathf.Sin(_stT * 2.3f), Mathf.Pi, 0.4f);
                if (At(1.2f)) { int li = Mathf.Clamp((int)((In(0, _at).Z - 2.9f) / 3.3f), 0, 2); _lampK[li] = 0; Hear("ev058_lamp.wav", new Vector3(2.5f, Cy, LampZ[li]), 24); foreach (int q in new[] { -1, 1 }) _spark.Go(new Vector3(q * 2.5f, Cy - 0.1f, LampZ[li]), 1f, 1.8f); }
                if (_stT > 2.0f) { Go(2); Hear("ev058_wind.wav", In(0, _at, 2), 22); Say("Its tentacles draw back, all the way. Get down.", 3); } break;
            }
            case 2: _wind = Ease(_stT / 0.8f); it.EvWhips(_wind, _wind); it.EvAt(Ceil(_at) + new Vector3(0.012f * Mathf.Sin(_t * 47), 0, 0), Face(1), Mathf.Pi, 0.2f); if (_stT > 1.05f) { Go(3); _hit = false; Hear("ev058_run.wav", In(0, _at, Cy), 28); } break;
            case 3: if (Sweep(dt, -6.2f, 1.7f, it, 1)) { Go(4); _drop = _at; Hear("ev058_drop.wav", In(0, _at, 0.4f), 24); } break;
            case 4:   // off the ceiling: over, and down on its feet, facing you
            {
                float u = Mathf.Min(1, _stT / 0.5f); it.EvWhips(0, 0); it.EvAt(W(In(0, _drop, Mathf.Lerp(Up, 0.02f, In2(u)))), Mathf.LerpAngle(Face(1), Face(-1), Ease(u)), Mathf.Pi * (1 - Ease(u)), 0.3f); if (At(0.5f)) Player.CameraShake = Mathf.Max(Player.CameraShake, 2.4f); if (_stT > 0.9f) { Go(5); Word(4.5f); Hear("ev058_wind.wav", In(0, _at, 1.4f), 20, 0.7f); } break;
            }
            case 5:   // the sting: over its head, a shiver, and flung
            {
                _sting = Ease(_stT / 0.7f) - 1.7f * Hold(_stT, 0.95f, 1.15f, 0.12f); it.EvWhips(0.35f, 0.35f, _sting); var me = PlayerLocal; var to = me - In(0, _at); it.EvAt(W(In(0, _at, 0.02f)), Mathf.LerpAngle(Face(-1), Mathf.DegToRad(RootYawDeg) + Mathf.Atan2(-to.X, -to.Z), Ease(_stT / 0.6f) * 0.8f), 0, 0.3f);
                if (At(1.0f)) { Hear("ev058_spit.wav", In(0, _at, 1.6f), 22); float z = Mathf.Clamp(Along - 1.6f, _at + 1.0f, Depth - 1); for (int k = -1; k <= 1; k++) { int q = k; After(0.12f + 0.07f * Mathf.Abs(q), () => AnnexFires.Start(A, W(In(q * 1.3f, z + 0.15f * q * q)), 0.6f, 16, "058")); } Say("The sting flicks. The floor behind you goes up in a line of fire.", 4); }
                if (_stT > 2.0f) { Go(6); _drop = _at; } break;
            }
            case 6: { float u = Mathf.Min(1, _stT / 0.6f); it.EvWhips(0, 0); it.EvAt(W(In(0, _drop, Mathf.Lerp(0.02f, Up, Ease(u)))), Face(-1), Mathf.Pi * Ease(u), 2.5f); if (At(0.05f)) Hear("ev058_thump_1.wav", In(0, _at, 1), 20); if (_stT > 0.7f) { Go(7); Hear("ev058_wind.wav", In(0, _at, 2), 22); } break; }
            case 7: _wind = Ease(_stT / 0.7f); it.EvWhips(_wind, _wind); it.EvAt(Ceil(_at), Face(-1), Mathf.Pi, 0.2f); if (_stT > 0.85f) { Go(8); _hit = false; Hear("ev058_run.wav", In(0, _at, Cy), 28); } break;
            case 8: if (Sweep(dt, 7.4f, 12.3f, it, -1)) { Go(9); Hear("ev058_thump_2.wav", In(0, _at, Cy), 24); } break;
            case 9: it.EvWhips(0, 0); it.EvAt(Ceil(_at, Up + 1.8f * In2(_stT / 0.5f)), Face(-1), Mathf.Pi, 3); if (_stT > 0.5f) it.EvHide(); for (int k = 0; k < 3; k++) if (At(0.9f + k * 0.6f)) Hear($"ev058_thump_{k}.wav", In(0, Depth + k * 3, Cy), 20, 0.7f - 0.2f * k); return _stT < 2.6f;
        }
        return true;
    }
    float _drop;

    /// <summary>Along the ceiling to there: the panels it reaches come down with it, and its whips are under it, at the height of a head.</summary>
    bool Sweep(float dt, float speed, float to, Scp058 it, int back)
    {
        float run = Mathf.Min(1, _stT / 0.25f); _at = Mathf.MoveToward(_at, to, Mathf.Abs(speed) * run * dt); Burst(Pan(_at + Mathf.Sign(speed) * 0.7f), 1.6f); float w = Mathf.Sin(_stT * 13); it.EvWhips(-0.75f + 0.45f * w, -0.75f - 0.45f * w); it.EvAt(Ceil(_at, Up + 0.05f * Mathf.Abs(Mathf.Sin(_stT * 17))), Face(back) + 0.1f * w, Mathf.Pi + 0.07f * w, Mathf.Abs(speed));
        if (!_hit && Player.KillTimer >= 0 && PlayerInside && Mathf.Abs(Along - _at) < 1.35f && Mathf.Abs(PlayerLocal.X) < 2.7f)
        {
            _hit = true; Hear("ev058_lash_1.wav", PlayerLocal with { Y = 1.5f }, 20);
            if (Player.Crouch) Say("It goes over you. Something wet parts your hair.", 3);
            else { Player.Injuries += 1.0f; Player.CameraShake = 5; Player.HurtBy(DeathKind.Whip, W(In(0, _at, 2))); Say("A tentacle opens you up from shoulder to hip as it goes over.", 3); if (Player.Injuries > 4.2f) Player.KillAs(DeathKind.Whip, W(In(0, _at, 2)), "Whipped down by SCP-058's tentacles.\n\nCause of death: blunt and lacerating trauma."); }
        }
        return Mathf.Abs(_at - to) < 0.01f;
    }

    protected override void End(bool left) { Still(); _talk.Want = 0; It?.EvEnd(Gone()); }
    protected override void Aftermath() { for (int i = 2; i < 6; i++) { _down[i] = true; _pan[i].Position = new Vector3(i % 2 * 0.6f - 0.3f, 0.025f + 0.012f * i, Z0 + (i + 0.5f) * P); _pan[i].Rotation = new Vector3(0, i * 0.7f, 0); } _lampK[1] = 0; }
    protected override void Again() { Still(); for (int i = 0; i < N; i++) Home(i); for (int i = 0; i < 3; i++) _lampK[i] = 1; _dust.Hide(); }
    protected override void TestStep(int step, string arg, Action<float> to) { Player.Crouch = arg.Contains("low"); GD.Print($"[evtest] 058 part {_st} {_stT:0.0}s at {_at:0.0} hit {_hit} panels {string.Join("", Array.ConvertAll(_down, d => d ? "x" : "-"))}"); }
}
