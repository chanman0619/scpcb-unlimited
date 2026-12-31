using System;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-137's event room. Its ability: it gets into a toy, and the toy is real. A toy railway runs down the corridor by itself; the train
/// stops at the far end, whistles, and is a train. When it has hit something it's the soldier off the shelf, and he can shoot; then the
/// bear; then a rubber duck. Four fights in one body, each beaten its own way: the bays keep the train off, moving spoils the soldier's
/// aim, you outpace the bear, and the duck squeaks.
/// </summary>
public sealed class Ev137 : EventRoom
{
    public override string Scp => "137";
    Scp137? It => Its<Scp137>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    // what's on show, by its number among SCP-137's forms: bear 1, soldier 2, train 3, duck 4
    readonly Node3D[] _toy = new Node3D[5]; static readonly Vector3[] Shelf = { default, new(3.98f, 1.055f, 7.8f), new(-3.98f, 1.055f, 7.8f), new(0.95f, 0.035f, 1.6f), new(3.98f, 1.055f, 7.1f) };
    static readonly int[] Order = { 3, 2, 1, 4 }; static readonly float[] For = { 13, 13, 15, 5 };
    int _step; float _st, _run; bool _charged, _next; float _tz, _tv, _t, _pend = -1, _blow = -1; Fader _wheels = null!; readonly MeshInstance3D[] _puff = new MeshInstance3D[14]; int _puffN;

    public override void Build()
    {
        float hw = Width / 2, h = 3.8f; var yellow = AnnexMesh.Solid(new Color(0.78f, 0.64f, 0.28f), 0.9f); var teal = AnnexMesh.Solid(new Color(0.22f, 0.45f, 0.45f), 0.9f); var wood = AnnexKit.Mat("wood.jpg"); var grey = AnnexMesh.Solid(new Color(0.36f, 0.38f, 0.41f), 0.85f);
        foreach (float z in new[] { 2.6f, 7.8f, 13.0f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.94f, 0.85f), 1.6f, 10f);
        // a band of colour somebody thought children would like
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * (hw - 0.012f), 1.05f, Depth / 2), new Vector3(0.024f, 0.16f, Depth - 0.02f), yellow, 1f, false); Kit.Box(new Vector3(s * (hw - 0.012f), 0.85f, Depth / 2), new Vector3(0.024f, 0.1f, Depth - 0.02f), teal, 1f, false); }
        // two pairs of piers: behind them the train goes by you
        foreach (float z in new[] { 5.0f, 10.6f }) foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * (hw - 0.85f), h / 2, z), new Vector3(1.7f, h - 0.01f, 0.5f), grey, 1f, true); Kit.Box(new Vector3(s * (hw - 1.72f), 1.3f, z), new Vector3(0.05f, 2.6f, 0.54f), yellow, 1f, false); }
        // the shelves between them, with what's under evaluation
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * (hw - 0.52f); foreach (float y in new[] { 0.35f, 1.03f, 1.7f }) Kit.Box(new Vector3(x + s * 0.18f, y, 7.8f), new Vector3(0.6f, 0.05f, 2.4f), wood, 1f, true); foreach (float z in new[] { 6.57f, 9.03f }) Kit.Box(new Vector3(x + s * 0.18f, 0.9f, z), new Vector3(0.62f, 1.8f, 0.05f), wood, 1f, true);
            Kit.Plate("UNDER EVALUATION\nDO NOT LEAVE THEM TOGETHER", new Vector3(s * (hw - 0.006f), 2.15f, 7.8f), s > 0 ? -90 : 90, 0.95f, AnnexPlates.Style.Caution);
        }
        Model("doll051", new Vector3(-3.98f, 1.725f, 8.4f), -90); Model("toyprincess137", new Vector3(3.98f, 1.725f, 8.6f), 90); Model("toyshelf122", new Vector3(-hw + 0.3f, 0, 3.9f), -90, true); Model("teaset134", new Vector3(3.98f, 1.725f, 7.7f), 90); Model("horse042", new Vector3(-3.98f, 0.375f, 7.4f), -90, false, 0.16f);
        // the railway: down one side of the way through and back up the other
        var rail = AnnexMesh.Solid(new Color(0.62f, 0.2f, 0.16f), 0.7f); var tie = AnnexMesh.Solid(new Color(0.42f, 0.29f, 0.17f), 0.9f);
        foreach (float dx in new[] { -0.055f, 0.055f }) Kit.Box(new Vector3(0.95f + dx, 0.024f, Depth / 2), new Vector3(0.014f, 0.022f, Depth - 2.0f), rail, 1f, false); for (float z = 1.15f; z < Depth - 1.05f; z += 0.3f) Kit.Box(new Vector3(0.95f, 0.007f, z), new Vector3(0.17f, 0.014f, 0.05f), tie, 1f, false);
        foreach (float z in new[] { 1.02f, Depth - 1.02f }) Kit.Box(new Vector3(0.95f, 0.06f, z), new Vector3(0.18f, 0.12f, 0.05f), yellow, 1f, false);
        for (int i = 1; i <= 4; i++) { _toy[i] = Model(new[] { "", "toybear137", "toysoldier137", "toytrain137", "toyduck137" }[i], Shelf[i], i == 3 ? 180 : Shelf[i].X > 0 ? 90 : -90); _toy[i].Name = "OnShow" + i; }
        // a corner to sit in, at either end
        AnnexMesh.Cyl(Root, new Vector3(-2.9f, 0.006f, 2.5f), 1.15f, 0.012f, teal, null, 40); Model("teaparty137", new Vector3(-3.1f, 0, 2.5f), 40, true); AnnexMesh.Cyl(Root, new Vector3(-2.9f, 0.006f, 13.1f), 1.15f, 0.012f, yellow, null, 40); Model("dollhouse134", new Vector3(-3.6f, 0, 13.4f), 200, true); Model("lowtable114", new Vector3(3.6f, 0, 13.2f), 90, true); Model("bin137", new Vector3(3.8f, 0, 2.2f), 0, true);
        Kit.Plate("LOOK. DON'T PLAY.", new Vector3(hw - 0.006f, 1.8f, 3.3f), -90, 0.7f, AnnexPlates.Style.White); Kit.Plate("LOOK. DON'T PLAY.", new Vector3(-hw + 0.006f, 1.8f, 12.3f), 90, 0.7f, AnnexPlates.Style.White); _tz = Shelf[3].Z;
        var smoke = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.9f, 0.92f, 0.6f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1 }; for (int i = 0; i < _puff.Length; i++) { _puff[i] = AnnexMesh.Ball(Root, Vector3.Zero, 0.085f, smoke); _puff[i].Name = "Puff" + i; _puff[i].Visible = false; _puff[i].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; } _wheels = Drone("ev137_run.wav", Shelf[3], 13, 0);
    }
    void Puff(Vector3 at, float size) { var p = _puff[_puffN++ % _puff.Length]; p.Visible = true; Move(1.2f, u => { p.Position = at + new Vector3(0.05f * Mathf.Sin(u * 5 + size), 0.45f * Mathf.Sqrt(u), 0) * size; p.Scale = Vector3.One * size * (0.35f + 1.5f * u); p.Transparency = u; }, () => p.Visible = false); }
    /// <summary>The ones still on the shelf keep an eye on you, whenever you haven't one on them.</summary>
    protected override void Idle(float dt)
    {
        _t += dt; if (Now == Phase.Over || PlayerLocal.Z < -1 || PlayerLocal.Z > Depth + 1) return;
        foreach (int i in new[] { 1, 2, 4 }) { var n = _toy[i]; if (!n.Visible || n.Position.DistanceTo(Shelf[i]) > 0.1f || Watched(n.GlobalPosition + Vector3.Down)) continue; var to = PlayerLocal - n.Position; n.Rotation = new Vector3(0, Mathf.LerpAngle(n.Rotation.Y, Mathf.Atan2(-to.X, -to.Z), Mathf.Min(1, dt * 3)), 0); }
    }

    protected override void LetOut(AnnexModule m) { base.LetOut(m); It?.EvLetOut(); }
    protected override void Begin() { _step = -1; _st = 0; _run = 0; _tv = 0; _pend = _blow = -1; Say("A toy train sets off along its track, by itself.", 4); Hear("ev137_box.wav", Shelf[1], 14, 0.6f); }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it) return false; _st += dt;
        if (_step < 0)
        {
            // the little train goes ahead of you to the far end
            float end = Far ? 1.5f : Depth - 1.5f; _tv = Mathf.MoveToward(_tv, 3.4f, dt * 2); _tz = Mathf.MoveToward(_tz, end, _tv * dt); _toy[3].Position = new Vector3(0.95f, 0.035f, _tz); _toy[3].RotationDegrees = new Vector3(0, end > 5 ? 180 : 0, 0);
            // rocking on the joints, and smoking, which it has never been able to do
            _toy[3].Position += new Vector3(0, 0.004f * Mathf.Abs(Mathf.Sin(_tz * 10)), 0); _toy[3].Rotation += new Vector3(0, 0, 0.035f * Mathf.Sin(_tz * 10) * Mathf.Min(1, _tv)); bool there = Mathf.Abs(_tz - end) <= 0.02f && _st >= 3; float ahead = end > 5 ? 1 : -1;
            if (_wheels.S != null) _wheels.S.Position = _toy[3].Position; _wheels.Want = Mathf.Abs(_tz - end) > 0.02f ? 1 : 0; if ((_run -= dt) <= 0) { _run = there ? 0.13f : 0.24f; Puff(_toy[3].Position + new Vector3(0, 0.13f, 0.08f * ahead), there ? 1 + _blow * 1.6f : 0.8f); }
            if (!there) return true;
            // it whistles; the note goes down and down as the thing making it gets larger
            if (_blow < 0) { _blow = 0; Hear("ev137_whistle.wav", _toy[3].Position + Vector3.Up * 0.3f, 34); }
            _blow += dt; float q = Mathf.Min(1, _blow / 1.3f); _toy[3].Position += new Vector3(Rnd(-1, 1) * 0.008f * q, 0.05f * q * Mathf.Abs(Mathf.Sin(_t * 19)), Rnd(-1, 1) * 0.008f * q); _toy[3].Rotation += new Vector3(0.1f * q * Mathf.Sin(_t * 23), 0, 0.12f * q * Mathf.Sin(_t * 31)); if (_blow < 1.3f) return true;
            it.EvJump = () => { _next = true; return true; }; Turn(0, new Vector3(0.2f, 0, end), true); return true;
        }
        if (_step == 0) { if (it.EvCharging) _charged = true; else if (_charged && _st > 4) _next = true; }
        if (_st > For[_step]) _next = true;
        if (!_next) return true; if (_step + 1 >= Order.Length) return false;
        int f = Order[_step + 1]; var s = Shelf[f];
        if (_pend < 0)
        {
            // what it was folds up and drops; on the shelf, the next one begins to shake
            _pend = 0; it.EvShrink(); var here = L(it.EvBody); int was = Order[_step]; Hear("ev137_shrink.wav", here with { Y = 0.6f }, 20);
            After(0.75f, () => { var t = _toy[was]; t.Visible = true; float turn = Rnd(0, 360); Move(0.4f, u => { t.Position = here with { Y = 0.02f + 0.55f * (1 - In2(u)) }; t.RotationDegrees = new Vector3(0, turn + 200 * u, 90 * u); }); }); Say(Words[_step + 1], 5);
        }
        _pend += dt; float w = Ease((_pend - 0.5f) / 1.2f); _toy[f].Position = s + new Vector3(Rnd(-1, 1) * 0.012f, 0.03f * Mathf.Abs(Mathf.Sin(_t * 21)), Rnd(-1, 1) * 0.012f) * w; if (_pend < 1.8f) return true;
        _pend = -1; Turn(_step + 1, new Vector3(Mathf.Sign(s.X) * 2.7f, 0, s.Z), false); return true;
    }

    static readonly string[] Words = { "The train at the end of the track whistles. It isn't a small whistle. It isn't a small train.", "The train folds up like a dropped coat. On the shelf, the plastic soldier has turned his head.", "The soldier is lying on the floor, four inches long. The bear's place on the shelf is empty.", "Something squeaks, at about chest height." };
    void Turn(int step, Vector3 at, bool first)
    {
        _step = step; _st = 0; _next = _charged = false; int f = Order[step]; var from = _toy[f].Position; _toy[f].Visible = false; if (!first) _toy[f].Position = Shelf[f]; var to = PlayerLocal - at;
        It!.EvBecome(f, W(from), W(at), Mathf.Atan2(-to.X, -to.Z) + Mathf.DegToRad(RootYawDeg), first ? 1.9f : f == 4 ? 0.7f : 1.25f, first); Hear($"ev137_grow_{step % 2}.wav", from, 26); for (int i = 0; i < 4; i++) { var a = at + new Vector3(Rnd(-0.6f, 0.6f), 0.2f, Rnd(-0.6f, 0.6f)); After(0.15f * i, () => Puff(a, 3.4f)); }
        if (first) Say(Words[step], 5); if (Log) GD.Print($"[event] 137 is form {f} at {at:0.0}");
    }

    protected override void End(bool left) { Still(); _wheels.Want = 0; _pend = _blow = -1; It?.EvEnd(); }
    protected override void Aftermath() { foreach (int f in Order) { _toy[f].Visible = f != 4; _toy[f].Position = new Vector3(f * 0.6f - 1.4f, 0.03f, 6 + f); _toy[f].RotationDegrees = new Vector3(0, f * 70, 90); } }
    protected override void Again() { End(true); foreach (int f in Order) { _toy[f].Visible = true; _toy[f].Position = Shelf[f]; _toy[f].RotationDegrees = new Vector3(0, f == 3 ? 180 : Shelf[f].X > 0 ? 90 : -90, 0); } _tz = Shelf[3].Z; }
    protected override void TestStep(int step, string arg, Action<float> to) { if (step > 4) Player.Injuries = Mathf.Min(Player.Injuries, 1); if (step == 5) Player.Teleport(W(new Vector3(-3.4f, 0.7f, 6.0f)), 0); }
}
