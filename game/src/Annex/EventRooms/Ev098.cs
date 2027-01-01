using System;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-098's event room. Their ability: they hunt as one animal. Somebody is calling for help from under the floor; when you're in the
/// middle, the gratings lift ahead of you and behind you at once, and the pack closes the ring, one going for your ankles while the
/// rest hold you in place. They're fed here: the bucket of mackerel is what gets you out unhurt.
/// </summary>
public sealed class Ev098 : EventRoom
{
    public override string Scp => "098";
    static readonly Vector3[] Holes = { new(-1.7f, 0, 5.0f), new(1.7f, 0, 5.4f), new(-1.7f, 0, 10.4f), new(1.7f, 0, 10.8f) };
    Scp098? It => Its<Scp098>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => W(new Vector3(0, -20, 0));   // (under the floor)
    readonly Node3D[] _grate = new Node3D[4]; bool _up; float _call; int _calls; readonly Node3D[] _feel = new Node3D[4]; readonly Flung[] _muck = new Flung[4]; Fader _swarm = null!; float _t, _shake;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var steel = AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.59f), 0.45f, 0.6f); var dark = AnnexMesh.Solid(new Color(0.03f, 0.035f, 0.04f), 1f); var blue = AnnexMesh.Solid(new Color(0.16f, 0.3f, 0.42f), 0.8f);
        foreach (float z in new[] { 2.6f, 7.8f, 13.0f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(0.9f, 0.97f, 1f), 1.8f, 10f);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * (hw - 0.02f), 0.55f, Depth / 2), new Vector3(0.04f, 1.1f, Depth - 0.02f), blue, 1f, false);
        // the drains: a black shaft's mouth, and a grating on it that comes up
        for (int i = 0; i < 4; i++)
        {
            var c = Holes[i]; Kit.Box(c + new Vector3(0, 0.003f, 0), new Vector3(0.7f, 0.006f, 0.7f), dark, 1f, false);
            foreach (int s in new[] { -1, 1 }) { Kit.Box(c + new Vector3(s * 0.38f, 0.006f, 0), new Vector3(0.06f, 0.012f, 0.82f), steel, 1f, false); Kit.Box(c + new Vector3(0, 0.006f, s * 0.38f), new Vector3(0.7f, 0.012f, 0.06f), steel, 1f, false); }
            var g = _grate[i] = new Node3D { Name = "Grate" + i, Position = c + new Vector3(0, 0.017f, 0) }; Root.AddChild(g); for (int k = -4; k <= 4; k++) AnnexMesh.Box(g, new Vector3(k * 0.078f, 0, 0), new Vector3(0.026f, 0.014f, 0.68f), steel); foreach (float z in new[] { -0.31f, 0f, 0.31f }) AnnexMesh.Box(g, new Vector3(0, -0.001f, z), new Vector3(0.68f, 0.012f, 0.03f), steel);
        }
        // what comes up through the bars before the bars come up: feelers, tasting the air
        var horn = AnnexMesh.Solid(new Color(0.62f, 0.2f, 0.1f), 0.5f); var muck = AnnexMesh.Solid(new Color(0.05f, 0.07f, 0.06f), 0.15f);
        for (int i = 0; i < 4; i++) { var f = _feel[i] = new Node3D { Name = "Feel" + i, Position = Holes[i] + Vector3.Down * 0.4f, Visible = false }; Root.AddChild(f); foreach (var (x, z) in new[] { (-0.117f, 0.1f), (-0.039f, 0.14f), (0.195f, -0.12f), (0.117f, -0.16f) }) { var a = new Node3D { Name = $"A{(int)(x * 1000)}", Position = new Vector3(x, 0, z) }; f.AddChild(a); AnnexMesh.Tube(a, new[] { Vector3.Zero, new Vector3(0, 0.12f, 0), new Vector3(0.02f, 0.22f, 0.01f), new Vector3(0.07f, 0.3f, 0.02f) }, t => Mathf.Lerp(0.011f, 0.003f, t), horn, 14, 6); } _muck[i] = Throws(10, () => { var n = new Node3D(); AnnexMesh.Ball(n, Vector3.Zero, Rnd(0.012f, 0.03f), muck); return n; }); }
        _swarm = Drone("ev098_swarm.wav", new Vector3(0, 0.2f, 7.8f), 20, 3);
        // a preparation bench along one side: basin, trays, scale; tanks on the other
        float bx = -hw + 0.38f; Kit.Box(new Vector3(bx, 0.88f, 7.8f), new Vector3(0.7f, 0.05f, 4.4f), steel, 1f, true); Kit.Box(new Vector3(bx - 0.31f, 1.05f, 7.8f), new Vector3(0.03f, 0.3f, 4.4f), steel, 1f, false); foreach (float z in new[] { 5.75f, 7.8f, 9.85f }) foreach (float x in new[] { -0.28f, 0.28f }) Kit.Box(new Vector3(bx + x, 0.43f, z), new Vector3(0.05f, 0.86f, 0.05f), steel, 1f, false); Kit.Box(new Vector3(bx, 0.24f, 7.8f), new Vector3(0.6f, 0.03f, 4.2f), steel, 1f, false);
        Kit.Collider(new Vector3(bx, 0.43f, 7.8f), new Vector3(0.66f, 0.86f, 4.3f)); foreach (float z in new[] { 6.4f, 9.0f }) { Kit.Box(new Vector3(bx, 0.91f, z), new Vector3(0.4f, 0.01f, 0.6f), steel, 1f, false); foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(bx + s * 0.205f, 0.922f, z), new Vector3(0.012f, 0.034f, 0.62f), steel, 1f, false); Kit.Box(new Vector3(bx, 0.922f, z + s * 0.305f), new Vector3(0.398f, 0.034f, 0.012f), steel, 1f, false); } } Kit.Box(new Vector3(bx, 0.92f, 7.7f), new Vector3(0.36f, 0.03f, 0.5f), AnnexMesh.Solid(new Color(0.72f, 0.7f, 0.62f), 0.9f), 1f, false); Kit.Box(new Vector3(bx + 0.05f, 0.94f, 7.75f), new Vector3(0.03f, 0.006f, 0.24f), steel, 1f, false); Kit.Box(new Vector3(bx + 0.05f, 0.942f, 7.58f), new Vector3(0.03f, 0.018f, 0.11f), AnnexMesh.Solid(new Color(0.15f, 0.1f, 0.07f), 0.8f), 1f, false); for (int i = 0; i < 3; i++) Model("fish098", new Vector3(bx - 0.08f + i * 0.08f, 0.93f, 9.0f + i * 0.03f), 70 + i * 12); for (int i = 0; i < 4; i++) Model("bucket098", new Vector3(bx, 0.256f, 6.2f + i * 0.95f), i * 40);
        var tub = new Vector3(bx, 0, 4.7f); Model("bucket098", tub, 20, true); for (int i = 0; i < 2; i++) Item("Mackerel", "fish098", new Vector3(bx + (i - 0.5f) * 0.09f, 0.32f, 4.7f));
        WallMountPlate("FEED: ENCLOSURE 098\nTWICE A DAY. NEVER LATE.", new Vector3(-hw + 0.006f, 1.85f, 5.2f), 90, 0.85f, AnnexPlates.Style.Caution); WallMountPlate("DRAINS TO ENCLOSURE 098\nDO NOT ANSWER THEM", new Vector3(hw - 0.006f, 1.85f, 2.6f), -90, 0.85f, AnnexPlates.Style.Danger); WallMountPlate("DRAINS TO ENCLOSURE 098\nDO NOT ANSWER THEM", new Vector3(-hw + 0.006f, 1.85f, 13.2f), 90, 0.85f, AnnexPlates.Style.Danger);
        foreach (float z in new[] { 5.2f, 7.8f, 10.4f }) Model("drum135", new Vector3(hw - 0.42f, 0, z), z * 30, true); Model("sink", new Vector3(hw - 0.32f, 0, 12.8f), 90, true); Model("crate133", new Vector3(hw - 0.6f, 0, 6.5f), 10, true); Model("crate133", new Vector3(hw - 0.6f, 0, 9.1f), -14, true);
        AnnexMesh.Tube(Root, new[] { new Vector3(hw - 0.12f, h - 0.3f, 0.02f), new Vector3(hw - 0.12f, h - 0.3f, Depth - 0.02f) }, _ => 0.07f, steel, 2, 12);
    }
    void WallMountPlate(string t, Vector3 at, float yaw, float w, AnnexPlates.Style s) => Kit.Plate(t, at, yaw, w, s);

    protected override void Begin() { _up = false; _call = 0.2f; _calls = 0; _shake = 0; }

    /// <summary>The way a grating lies when it's been thrown off.</summary>
    void Off(int i, float u)
    {
        var c = Holes[i]; float s = Mathf.Sign(c.X), fly = Mathf.Min(1, u / 0.42f), rest = Mathf.Max(0, (u - 0.42f) / 0.58f);   // over in an arc, then rocking flat
        float rock = Mathf.Exp(-rest * 4.5f) * Mathf.Abs(Mathf.Cos(rest * 16)) * (rest > 0 ? 1 : 0); _grate[i].Position = c + new Vector3(s * 0.78f * Ease(fly), 0.03f + 0.62f * Mathf.Sin(fly * Mathf.Pi) + 0.05f * rock, 0.1f * fly); _grate[i].RotationDegrees = new Vector3(2 + 7 * rock, (14 * s + i * 9) * fly, -s * 180 * Ease(fly) + s * (2.5f + 9 * rock) * fly);
    }
    protected override void Idle(float dt)
    {
        _t += dt; _shake = Mathf.Max(0, _shake - dt); _swarm.Want = Now == Phase.Running && It is { } q ? _up ? q.EvFed ? 0.35f : q.EvAlive > 0 ? 1 : 0 : 0.12f + 0.25f * Mathf.Clamp(Along / 7, 0, 1) : 0;
        for (int i = 0; i < 4; i++)
        {
            float want = Now == Phase.Running && !_up && Along > 1.6f + i * 0.9f ? -0.13f + 0.04f * Mathf.Sin(_t * 1.3f + i * 2) : -0.4f; var f = _feel[i]; f.Position = f.Position with { Y = Mathf.MoveToward(f.Position.Y, want, dt * (want < -0.3f ? 1.4f : 0.22f)) }; f.Visible = f.Position.Y > -0.33f; if (!f.Visible) continue;
            int k = 0; foreach (Node3D a in f.GetChildren()) { a.Rotation = new Vector3(0.14f * Mathf.Sin(_t * 3.1f + k * 1.7f + i), Mathf.Sin(_t * 1.1f + k) * 1.2f + k * 1.6f, 0.14f * Mathf.Sin(_t * 4.3f + k * 2.3f)); k++; }
        }
    }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false;
        if (!_up)
        {
            // the lure: a voice they've heard before, from under the far gratings
            if ((_call -= dt) <= 0) { _call = 4.2f; var h = In(-1.7f, Depth - 5.2f); Scp098.Parrot(Sound(Scp098.Lure(), h with { Y = 0.1f }, 18).Player); After(1.9f, () => { if (Now != Phase.Running || _up) return; _shake = 1.6f; Hear("ev098_rattle.wav", PlayerLocal with { Y = 0.1f }, 18, 0.8f); }); if (_calls++ == 0) Say("Somebody's calling for help. It's coming from under the floor.", 5); }
            // each time it's called, something under all four tries them
            if (_shake > 0) for (int i = 0; i < 4; i++) { float a = Mathf.Sin(_shake / 1.6f * Mathf.Pi) * (0.5f + 0.5f * Mathf.Sin(_t * 9 + i * 2)); _grate[i].Position = Holes[i] + new Vector3(Rnd(-1, 1) * 0.004f, 0.017f + a * Rnd(0.004f, 0.034f), Rnd(-1, 1) * 0.004f); _grate[i].Rotation = new Vector3(Rnd(-1, 1) * 0.035f, 0, Rnd(-1, 1) * 0.035f) * a; }
            else for (int i = 0; i < 4; i++) { _grate[i].Position = Holes[i] + new Vector3(0, 0.017f, 0); _grate[i].Rotation = Vector3.Zero; }
            if (Along < 7.0f && T < 24) return true;
            _up = true; Hear("ev098_gratings.wav", PlayerLocal with { Y = 0.1f }, 30); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.8f); for (int i = 0; i < 4; i++) { int g = i; After(i * 0.11f, () => { _muck[g].Go(Holes[g], 3.2f, 1.1f); Move(1.35f, u => Off(g, u)); }); }
            it.EvPack(Holes.Select(W).ToList(), g => InsideLocal(L(g), 0.2f)); Say("The gratings go over, all four, ahead of you and behind you. The calling stops.", 5); return true;
        }
        return it.EvAlive > 0 && !(it.EvFed && T > 60);
    }

    protected override void End(bool left) => It?.EvEnd();
    protected override void Aftermath() { for (int i = 0; i < 4; i++) Off(i, 1); }
    protected override void Again() { It?.EvEnd(); for (int i = 0; i < 4; i++) { _grate[i].Position = Holes[i] + new Vector3(0, 0.017f, 0); _grate[i].Rotation = Vector3.Zero; } }
    protected override void TestStep(int step, string arg, Action<float> to) { if (!arg.Contains("die")) Player.Injuries = Mathf.Min(Player.Injuries, 1); if (step == 7) to(7.6f); if (step == 14 && arg.Contains("fed")) Player.Teleport(W(new Vector3(0, 0.7f, -5)), 0); }
}
