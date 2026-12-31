using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-056's event room. Its ability: it's somebody else whenever you aren't looking, it's never a stranger to the people round it, and
/// people near it turn on each other. An identity check with a line painted on the floor and four people standing on it; the board says there are three.
/// Each time you blink, one of them is a different person, and the others don't notice. The one who changes is also the one who never
/// blinks. Walk by close, or stand there working it out, and it says one word, and the other three go for each other.
/// </summary>
public sealed class Ev056 : EventRoom
{
    public override string Scp => "056"; public override string Zone => "EZ";
    Scp056? It => Its<Scp056>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody!.GlobalPosition;
    protected override float StartAt => 0.6f;
    static readonly float[] Marks = { 5.7f, 7.1f, 8.5f, 9.9f }; const float Lx = -2.6f;
    readonly List<NpcHuman> _three = new(); int _its; bool _shut, _brawl; float _look, _since; int _swaps; float _w = -1, _t; NpcHuman? _ear, _fourth; Fader _line = null!; OmniLight3D[] _over = null!;

    public override void Build()
    {
        float hw = Width / 2, h = 3.6f; var line = AnnexMesh.Solid(new Color(0.72f, 0.58f, 0.14f), 0.9f); var wood = AnnexKit.Mat("wood.jpg"); var dark = AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.7f); var white = AnnexMesh.Solid(new Color(0.86f, 0.86f, 0.83f), 0.95f);
        foreach (float z in new[] { 2.6f, 13.0f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.95f, 0.86f), 1.4f, 9); _over = new[] { 6.4f, 9.2f }.Select(z => Kit.Light(new Vector3(-1.4f, h - 0.15f, z), new Color(1f, 0.97f, 0.92f), 1.7f, 8)).ToArray(); _line = Drone("ev056_line.wav", new Vector3(-1.4f, 2.2f, 7.8f), 16, 0);
        // the line and its four pairs of feet, the height chart behind them
        Kit.Box(new Vector3(Lx + 0.55f, 0.003f, 7.8f), new Vector3(0.09f, 0.006f, 5.8f), line, 1f, false); foreach (float z in Marks) foreach (float d in new[] { -0.12f, 0.12f }) Kit.Box(new Vector3(Lx, 0.003f, z + d), new Vector3(0.28f, 0.006f, 0.1f), line, 1f, false);
        Kit.Box(new Vector3(-hw + 0.015f, 1.3f, 7.8f), new Vector3(0.03f, 2.2f, 6.2f), white, 1f, false); for (int i = 0; i <= 8; i++) { float y = 0.5f + i * 0.2f; Kit.Box(new Vector3(-hw + 0.034f, y, 7.8f), new Vector3(0.008f, i % 2 == 1 ? 0.02f : 0.008f, 6.1f), dark, 1f, false); }
        Kit.Plate("ON SHIFT: 3", new Vector3(-hw + 0.036f, 2.62f, 7.8f), 90, 1.5f, AnnexPlates.Style.Black); Kit.Plate("IDENTITY CHECK\nSTAND ON THE FEET. LOOK AT THE CAMERA.\nBLINK WHEN ASKED.", new Vector3(hw - 0.006f, 1.85f, 5.2f), -90, 1.1f, AnnexPlates.Style.White); Kit.Plate("IDENTITY CHECK\nSTAND ON THE FEET. LOOK AT THE CAMERA.\nBLINK WHEN ASKED.", new Vector3(hw - 0.006f, 1.85f, 10.4f), -90, 1.1f, AnnexPlates.Style.White);
        // the officer's side: a desk, nobody at it, a lamp on a stand
        Model("desk", new Vector3(hw - 0.6f, 0, 7.8f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.5f, 0, 7.5f), -60, 1f, true); Model("clipboard131", new Vector3(hw - 0.75f, 0.795f, 7.5f), 80); Model("phone086", new Vector3(hw - 0.5f, 0.795f, 8.3f), 90); foreach (float z in new[] { 5.1f, 10.5f }) Model("floorlamp126", new Vector3(hw - 0.5f, 0, z + (z < 7 ? -1.1f : 1.1f)), 0, true);
        Model("plant187", new Vector3(-hw + 0.5f, 0, 2.2f), 0, true); Model("plant187", new Vector3(-hw + 0.5f, 0, 13.5f), 60, true); Model("sofa002", new Vector3(hw - 0.55f, 0, 13.0f), 90, true); Model("filing046", new Vector3(hw - 0.4f, 0, 2.0f), 90, true); foreach (float z in new[] { 4.4f, 11.2f }) { Kit.Cylinder(new Vector3(-1.6f, 0.5f, z), 0.025f, 1f, dark, false); Kit.Cylinder(new Vector3(-1.6f, 0.012f, z), 0.16f, 0.024f, dark, false); }
    }

    protected override void Idle(float dt) { _t += dt; _line.Want = Now == Phase.Running && !_brawl && _w < 1.0f ? 1 : 0; float dim = _w is >= 0.9f and < 2.4f ? 0.45f + 0.1f * Mathf.Sin(_t * 40) : 1; foreach (var l in _over) l.LightEnergy = 1.7f * dim; }

    // how they stand. The three: at attention, breathing, a little weight from one foot to the other, eyes front
    void Rank(NpcHuman n)
    {
        var (f, r) = BodyPose.Frame(n); int i = _three.IndexOf(n); float s = Mathf.Sin(_t * 0.55f + i * 2.1f); BodyPose.Spine(n, Vector3.Up + r * 0.035f * s + f * 0.02f * Mathf.Sin(_t * 1.9f + i), 0.5f);
        if (_w < 0 || _fourth is not { } it || !GodotObject.IsInstanceValid(it)) return;
        if (n == _ear) { var to = (it.GlobalPosition - n.GlobalPosition).Normalized(); BodyPose.Spine(n, Vector3.Up + to * 0.2f * Hold(_w, 0.5f, 1.6f, 0.5f), 0.8f); }
        // the word goes down the line: a head comes round, and the next, each at the one beside
        float turn = Ease((_w - 1.5f - 0.18f * i) / 0.22f); if (turn <= 0) return; var at = _three[(i + 1) % _three.Count]; if (!GodotObject.IsInstanceValid(at)) return; n.LookHead(at.GlobalPosition + Vector3.Up * 0.85f, turn); var side = (at.GlobalPosition - n.GlobalPosition).Normalized();
        BodyPose.Spine(n, Vector3.Up + side * 0.16f, turn * 0.8f); foreach (bool h in new[] { false, true }) BodyPose.Arm(n, h, Vector3.Down + side * 0.35f + r * (h ? 0.2f : -0.2f), side + Vector3.Up * 0.25f, Ease((_w - 2.0f) / 0.4f) * 0.8f);
    }
    protected override void Tell() => Send(0, _w, _its, _brawl ? 1 : 0);
    protected override void Hears(bool running)
    {
        // whoever is on the marks: the three in their order, and the other one
        _t += 1 / 70f; _w = Told(0).X; _its = Mathf.RoundToInt(Told(0).Y); bool line = running && Told(0).Z < 0.5f; foreach (var n in _three) if (GodotObject.IsInstanceValid(n)) n.PoseHook = null; if (_fourth != null && GodotObject.IsInstanceValid(_fourth)) _fourth.PoseHook = null; _three.Clear(); _fourth = null; if (!line) return;
        for (int i = 0; i < Marks.Length; i++) { var at = W(new Vector3(Lx, 0.6f, Marks[i])); if (NpcHuman.All.FirstOrDefault(q => GodotObject.IsInstanceValid(q) && !q.IsDead && q.Visible && q.GlobalPosition.DistanceTo(at) < 0.6f) is not { } n) continue; if (i == _its) { _fourth = n; n.PoseHook = Fourth; } else { _three.Add(n); n.PoseHook = Rank; } }
        _ear = _three.Count > 0 ? _three[Mathf.Min(_its, _three.Count - 1)] : null;
    }
    /// <summary>And the fourth: perfectly still, but for the head, which goes where you go.</summary>
    void Fourth(NpcHuman n)
    {
        var (f, r) = BodyPose.Frame(n); float lean = _w < 0 ? 0 : Hold(_w, 0.05f, 1.75f, 0.6f);
        if (lean > 0 && _ear is { } e && GodotObject.IsInstanceValid(e))
        {
            var to = (e.GlobalPosition - n.GlobalPosition) with { Y = 0 }; to = to.Normalized(); BodyPose.Spine(n, Vector3.Up + to * 0.62f + f * 0.12f, lean); bool right = to.Dot(r) > 0; BodyPose.Arm(n, right, Vector3.Down * 0.4f + to * 0.7f + f * 0.5f, Vector3.Up + to * 0.35f, lean); n.LookHead(e.GlobalPosition + Vector3.Up * 0.85f, lean); return;
        }
        n.LookHead(Player.Camera.GlobalPosition, 1);
    }
    /// <summary>Three people on the marks (made as it begins: a seed's own people are nobody's extras), and it on the fourth.</summary>
    protected override void Begin()
    {
        _three.Clear(); _brawl = false; _w = -1; _ear = null; _look = _since = 0; _swaps = 0; _shut = Player.EyesClosed; _its = Rand(0, 3); int k = 0; var roles = new[] { HumanRole.Scientist, HumanRole.Guard, HumanRole.ClassD };
        for (int i = 0; i < 4; i++)
        {
            var at = W(new Vector3(Lx, 0.7f, Marks[i])); float yaw = RootYawDeg - 90;   // facing across the way through
            if (i == _its) { It!.EvTake(at, yaw); continue; }
            if (Population.SpawnTest(roles[k++], at, "Staff", false) is not { } n) continue; n.State = 99; n.AnimByMotion = true; n.Yaw = yaw; n.NoGroup = true; n.NoGun = true; foreach (var it in n.Pack.Where(q => ScpcbD.World.Guns.IsGun(q.Data.TempName) || ScpcbD.World.Guns.IsMag(q.Data.TempName)).ToList()) { n.Pack.Remove(it); Facility.RemoveItem(it); } n.PackChanged(); A.Humans.Add(n); _three.Add(n); n.PoseHook = Rank;
        }
        Say("People are standing in a line against the wall, looking straight ahead.", 4);
    }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it || it.EvBody == null) return false; var live = _three.Where(n => GodotObject.IsInstanceValid(n) && !n.IsDead).ToList();
        _fourth = it.EvBody; if (it.EvBody.State == 99) it.EvBody.PoseHook = Fourth;
        if (_brawl) return (_since += dt) < 14 && live.Count > 1;
        if (_w >= 0)
        {
            // it leans over, a hand up to its mouth; one word; and everybody's head comes round
            float w0 = _w; _w += dt; if (w0 < 0.55f && _w >= 0.55f) Hear("ev056_word.wav", new Vector3(Lx, 1.5f, Marks[_its]), 20); if (_w > 2.7f || live.Count < _three.Count) Go(live); return true;
        }
        // every blink (or a look the other way), it's somebody else
        bool shut = Player.EyesClosed || !Sees(new Vector3(Lx, 1.4f, Marks[_its]), 16); if (shut && !_shut) { it.EvTake(default, 0, true); if (it.EvBody != null) it.EvBody.PoseHook = Fourth; Hear($"ev056_blink_{_swaps % 3}.wav", new Vector3(Lx, 1.3f, Marks[_its]), 14); if (++_swaps == 2) Say("There were three of them and one more. You're sure of the three.", 5); if (_swaps == 4) Say("One of them hasn't blinked.", 4); } _shut = shut;
        if (live.Count < _three.Count) { Go(live); return true; }   // (somebody has started already)
        bool near = PlayerLocal.X < 0.4f && PlayerLocal.Z > Marks[0] - 0.6f && PlayerLocal.Z < Marks[3] + 0.6f; _look += near ? dt * 2 : dt; if (_look > 17 || near && _look > 7) { _w = 0; _ear = _three.Count > 0 ? _three[Mathf.Min(_its, _three.Count - 1)] : null; Say("The one who hasn't blinked leans over and says a word to the next. It isn't a loud word.", 5); }
        return true;
    }
    void Go(List<NpcHuman> live)
    {
        _brawl = true; _since = 0; _w = -1; for (int i = 0; i < live.Count; i++) { live[i].PoseHook = null; live[i].State = 0; live[i].AnimByMotion = false; } for (int i = 0; i < live.Count && live.Count > 1; i++) live[i].Attack(live[(i + 1) % live.Count]); Loose(); if (Log) GD.Print($"[event] 056: {live.Count} turn on each other");
    }

    void Loose() { if (It is not { } it) return; if (it.EvBody is { } b && GodotObject.IsInstanceValid(b)) b.PoseHook = null; it.EvEnd(); }
    protected override void End(bool left) { _w = -1; foreach (var n in _three) if (GodotObject.IsInstanceValid(n)) { n.PoseHook = null; if (!n.IsDead && n.State == 99) { n.State = 0; n.AnimByMotion = false; } } Loose(); }
    protected override void Again() { foreach (var n in _three) if (GodotObject.IsInstanceValid(n)) { A.Humans.Remove(n); n.QueueFree(); } _three.Clear(); }
    protected override void TestStep(int step, string arg, Action<float> to) { if (step is 5 or 7 or 9 or 11) { Player.BlinkTimer = -1; } if (step == 13) to(7.8f); GD.Print($"[evtest] 056 swaps {_swaps} it is {It?.EvBody?.Role} the three {string.Join(",", _three.Select(n => GodotObject.IsInstanceValid(n) ? n.BrainState : "gone"))}"); }
}
