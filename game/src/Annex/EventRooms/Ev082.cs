using System;
using System.Linq;
using Godot;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-082's event room. His ability: he is a king for as long as everybody agrees he is, and he eats whoever says otherwise. Fernand is
/// holding court at a laid table. A scientist at it plays along; a Class-D doesn't, and you see what that costs before it's your turn. Then
/// he turns to you. Bow, dine, or walk by with your head down: he lets you pass. Call him what he is and he gets up.
/// </summary>
public sealed class Ev082 : EventRoom
{
    public override string Scp => "082"; public override string Zone => "EZ";
    Scp082? It => Its<Scp082>();
    protected override bool Out => It?.EvOut == true;
    protected override Vector3 ScpAt => It!.EvBody;
    protected override float StartAt => 0.6f;
    const float Tx = -2.35f; NpcHuman? _d, _sci; int _beat; float _bt; bool _greeted, _rising, _feast; float _up, _t, _rise; Vector3 _from; readonly System.Collections.Generic.List<OmniLight3D> _candle = new(); readonly System.Collections.Generic.List<Node3D> _flame = new(); Fader _music = null!;

    public override void Build()
    {
        float hw = Width / 2, h = 3.6f; var cloth = AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.82f), 0.95f); var crimson = AnnexMesh.Solid(new Color(0.36f, 0.05f, 0.07f), 0.95f); var gold = AnnexMesh.Solid(new Color(0.62f, 0.48f, 0.18f), 0.6f, 0.5f); var wood = AnnexKit.Mat("wood.jpg", new Color(0.6f, 0.45f, 0.35f)); var china = AnnexMesh.Solid(new Color(0.88f, 0.88f, 0.86f), 0.5f);
        foreach (float z in new[] { 2.2f, 13.4f }) Kit.Light(new Vector3(0, h - 0.15f, z), new Color(1f, 0.88f, 0.7f), 1.2f, 9); foreach (float z in new[] { 6.9f, 8.8f }) _candle.Add(Kit.Light(new Vector3(Tx, 1.75f, z), new Color(1f, 0.74f, 0.42f), 1.5f, 7f, false, false)); _music = Drone("ev082_minuet.wav", new Vector3(3.6f, 1.2f, 7.8f), 22, -2);
        // a strip of red carpet for those passing through, hangings, a wainscot
        Kit.Box(new Vector3(1.6f, 0.004f, Depth / 2), new Vector3(1.6f, 0.008f, Depth - 0.6f), crimson, 1f, false); foreach (float dx in new[] { -0.78f, 0.78f }) Kit.Box(new Vector3(1.6f + dx, 0.0055f, Depth / 2), new Vector3(0.05f, 0.011f, Depth - 0.6f), gold, 1f, false);
        foreach (int s in new[] { -1, 1 }) { Kit.Box(new Vector3(s * (hw - 0.02f), 0.5f, Depth / 2), new Vector3(0.04f, 1.0f, Depth - 0.02f), wood, 1f, false); Kit.Box(new Vector3(s * (hw - 0.03f), 1.02f, Depth / 2), new Vector3(0.06f, 0.05f, Depth - 0.02f), gold, 1f, false); foreach (float z in new[] { 4.4f, 11.2f }) { Kit.Box(new Vector3(s * (hw - 0.03f), 2.2f, z), new Vector3(0.04f, 2.0f, 1.1f), crimson, 1f, false); Kit.Box(new Vector3(s * (hw - 0.035f), 1.26f, z), new Vector3(0.05f, 0.09f, 1.12f), gold, 1f, false); Kit.Box(new Vector3(s * (hw - 0.05f), 3.22f, z), new Vector3(0.05f, 0.05f, 1.3f), gold, 1f, false); } }
        // the table: cloth to the floor, places laid, candles, something under a dome
        Kit.Box(new Vector3(Tx, 0.39f, 7.8f), new Vector3(1.05f, 0.76f, 4.2f), crimson, 1f, true); Kit.Box(new Vector3(Tx, 0.785f, 7.8f), new Vector3(1.12f, 0.03f, 4.28f), cloth, 1f, false); Kit.Box(new Vector3(Tx, 0.802f, 7.8f), new Vector3(0.3f, 0.005f, 4.2f), crimson, 1f, false);
        void Place(float x, float z, float side) { AnnexMesh.Cyl(Root, new Vector3(x, 0.806f, z), 0.13f, 0.012f, china); AnnexMesh.Cyl(Root, new Vector3(x, 0.813f, z), 0.085f, 0.006f, china); foreach (float d in new[] { -0.19f, 0.19f }) Kit.Box(new Vector3(x, 0.803f, z + d), new Vector3(0.19f, 0.005f, 0.018f), gold, 1f, false); AnnexMesh.Cyl(Root, new Vector3(x - side * 0.2f, 0.86f, z + 0.2f), 0.032f, 0.11f, AnnexMesh.Solid(new Color(0.4f, 0.04f, 0.07f), 0.4f)); }
        foreach (float z in new[] { 6.6f, 8.0f, 9.2f }) { Place(Tx + 0.33f, z, 1); Place(Tx - 0.33f, z, -1); }
        foreach (float z in new[] { 6.9f, 8.8f })
        {
            // a branched candlestick, lit
            var c = new Vector3(Tx, 0.806f, z); var wax = AnnexMesh.Solid(new Color(0.85f, 0.8f, 0.66f), 0.8f); var flame = AnnexMesh.Solid(new Color(1f, 0.72f, 0.3f), 0.5f, 0, 3.2f); AnnexMesh.Cyl(Root, c + new Vector3(0, 0.012f, 0), 0.075f, 0.024f, gold); AnnexMesh.Cyl(Root, c + new Vector3(0, 0.17f, 0), 0.013f, 0.32f, gold); AnnexMesh.Ball(Root, c + new Vector3(0, 0.15f, 0), 0.026f, gold);
            foreach (int s in new[] { -1, 1 }) AnnexMesh.Tube(Root, new[] { c + new Vector3(0, 0.2f, 0), c + new Vector3(0, 0.19f, s * 0.08f), c + new Vector3(0, 0.23f, s * 0.15f), c + new Vector3(0, 0.29f, s * 0.16f) }, _ => 0.009f, gold, 14, 8);
            for (int s = -1; s <= 1; s++) { var q = c + new Vector3(0, s == 0 ? 0.33f : 0.29f, s * 0.16f); AnnexMesh.Cyl(Root, q, 0.028f, 0.014f, gold); AnnexMesh.Cyl(Root, q + new Vector3(0, 0.07f, 0), 0.011f, 0.13f, wax); var fl = new Node3D { Name = "Flame" + _flame.Count, Position = q + new Vector3(0, 0.138f, 0) }; Root.AddChild(fl); AnnexMesh.Ball(fl, new Vector3(0, 0.02f, 0), 0.009f, flame, new Vector3(1, 2.3f, 1)); _flame.Add(fl); }
        }
        // a roast nobody has asked about, bread, fruit
        var platter = new Vector3(Tx, 0.806f, 6.15f); AnnexMesh.Cyl(Root, platter + new Vector3(0, 0.008f, 0), 0.24f, 0.014f, gold, null, 36); AnnexMesh.Blob(Root, platter + new Vector3(0, 0.1f, 0), 0.13f, AnnexMesh.Solid(new Color(0.34f, 0.14f, 0.06f), 0.45f), new Vector3(1.0f, 0.75f, 1.35f), 82, 0.18f); foreach (int s in new[] { -1, 1 }) AnnexMesh.Tube(Root, new[] { platter + new Vector3(s * 0.07f, 0.1f, 0.12f), platter + new Vector3(s * 0.1f, 0.15f, 0.21f) }, t => t > 0.7f ? 0.018f : 0.011f, china, 8, 8);
        for (int i = 0; i < 7; i++) AnnexMesh.Ball(Root, new Vector3(Tx + Mathf.Cos(i * 1.9f) * 0.075f, 0.845f + (i == 6 ? 0.06f : 0), 9.55f + Mathf.Sin(i * 1.9f) * 0.075f), 0.04f, AnnexMesh.Solid(i % 2 == 0 ? new Color(0.5f, 0.07f, 0.05f) : new Color(0.42f, 0.45f, 0.1f), 0.5f)); AnnexMesh.Cyl(Root, new Vector3(Tx, 0.812f, 9.55f), 0.15f, 0.012f, china, null, 32); Model("dome147", new Vector3(Tx, 0.842f, 7.8f), 0, false, 0.8f);
        // the head of it, and chairs
        Model("throne082", new Vector3(Tx, 0, 11.0f), 0, true, 0.9f); Model("woodchair093", new Vector3(Tx - 0.95f, 0, 6.6f), -90, true); Model("woodchair093", new Vector3(Tx - 0.95f, 0, 9.2f), -90, true); Model("woodchair093", new Vector3(Tx + 0.95f, 0, 8.0f), 90, true); Model("woodchair093", new Vector3(hw - 0.5f, 0, 6.4f), 90, true); Model("woodchair093", new Vector3(hw - 0.5f, 0, 9.2f), 90, true); Model("foodtrolley114", new Vector3(hw - 0.6f, 0, 7.8f), 90, true); Model("wine119", new Vector3(Tx - 0.12f, 0.806f, 7.35f), 0); foreach (float dx in new[] { -0.565f, 0.565f }) Kit.Box(new Vector3(Tx + dx, 0.74f, 7.8f), new Vector3(0.006f, 0.05f, 4.2f), gold, 1f, false);
        Kit.Plate("BY ORDER OF THE CROWN\nALL WHO PASS SHALL BOW", new Vector3(hw - 0.042f, 1.75f, 2.4f), -90, 0.9f, AnnexPlates.Style.Black); Kit.Plate("BY ORDER OF THE CROWN\nALL WHO PASS SHALL BOW", new Vector3(hw - 0.042f, 1.75f, 13.2f), -90, 0.9f, AnnexPlates.Style.Black);
    }

    static readonly Vector3 Head = new(-1.05f, 0, 10.6f);
    NpcHuman? Guest(HumanRole role, Vector3 at, float yaw, string name)
    {
        if (Population.SpawnTest(role, W(at + Vector3.Up * 0.7f), name, false) is not { } n) return null; n.State = 99; n.AnimByMotion = true; n.Yaw = RootYawDeg + yaw; n.NoGroup = true; A.Humans.Add(n); return n;
    }

    protected override void Begin()
    {
        _beat = 0; _bt = 0; _greeted = _rising = false; _up = _rise = 0; It!.EvSeat(W(new Vector3(Tx, 0, 10.7f)), RootYawDeg); It!.EvSeated = true; var him = It!.EvHim!; him.Anchored = true; him.Gravity = false; him.PoseHook = King;
        _d = Guest(HumanRole.ClassD, new Vector3(-0.3f, 0, 7.0f), 180, "D-0820"); _sci = Guest(HumanRole.Scientist, new Vector3(-0.8f, 0, 5.6f), 180, "Dr. Lasalle"); if (_d != null) _d.PoseHook = Laughs; if (_sci != null) _sci.PoseHook = Bows;
        Say("Candles, and music. A table laid for a banquet. At the head of it, somebody enormous in a mantle is conducting with a finger.", 5);
    }

    protected override void Idle(float dt)
    {
        _t += dt; _music.Want = Now == Phase.Running && (_beat < 2 || _beat == 2 && !_rising) ? 1 : 0;
        // when he gets up, the candles lie down
        float low = _rising && _beat < 4 ? 1 - 0.55f * Hold(_rise, 0.1f, 3.4f, 0.5f) : 1; for (int i = 0; i < _candle.Count; i++) _candle[i].LightEnergy = 1.5f * low * (0.93f + 0.05f * Mathf.Sin(_t * 9.3f + i * 2) + 0.04f * Mathf.Sin(_t * 23 + i));
        for (int i = 0; i < _flame.Count; i++) { float s = Mathf.Sin(_t * 11 + i * 1.7f) * Mathf.Sin(_t * 4.1f + i); _flame[i].Scale = new Vector3(1, low * (1 + 0.16f * s), 1); _flame[i].Rotation = new Vector3(0.12f * s + (1 - low) * 1.1f, 0, 0.1f * Mathf.Sin(_t * 7 + i)); }
    }

    protected override void Tell() { _feast = It?.EvFeasting == true; Send(0, _beat, _up, It?.EvLift ?? 0); Send(1, _bt, _rise, _greet); Send(2, _rising ? 1 : 0, _feast ? 1 : 0, _greeted ? 1 : 0); }
    protected override void Hears(bool running)
    {
        if (It is not { } it || it.EvHim is not { } him || !GodotObject.IsInstanceValid(him)) return; if (!running) { him.PoseHook = null; Unhook(); _d = _sci = null; return; }
        var (a, b, c) = (Told(0), Told(1), Told(2)); _t += 1 / 70f; _beat = Mathf.RoundToInt(a.X); _up = a.Y; it.EvLift = a.Z; (_bt, _rise, _greet) = (b.X, b.Y, b.Z); _rising = c.X > 0.5f; _feast = c.Y > 0.5f; _greeted = c.Z > 0.5f; him.PoseHook = King;
        NpcHuman? Near(HumanRole role, NpcHuman? was) => was != null && GodotObject.IsInstanceValid(was) ? was : NpcHuman.All.FirstOrDefault(q => GodotObject.IsInstanceValid(q) && q != him && !q.IsDead && q.Role == role && InsideLocal(L(q.GlobalPosition)));
        _d = Near(HumanRole.ClassD, _d); _sci = Near(HumanRole.Scientist, _sci); if (_d != null) _d.PoseHook = !_d.IsDead && _beat < 4 ? Laughs : null; if (_sci != null) _sci.PoseHook = _beat < 4 ? Bows : null;
    }
    /// <summary>Fernand: on his throne with one finger going to the music; up, a hand's breadth at a time; what he does with the Class-D; and
    /// his manners, afterwards.</summary>
    void King(NpcHuman n)
    {
        if (It is not { } it) return; var (f, r) = BodyPose.Frame(n); float sit = 1 - _up;
        if (sit > 0)
        {
            foreach (int k in new[] { -1, 1 }) BodyPose.Leg(n, k > 0, Vector3.Down * (1 - sit) + (f + r * k * 0.28f + Vector3.Up * 0.02f) * sit, Vector3.Down + f * 0.08f * sit, sit > 0.98f ? 1 : Ease(sit * 1.6f));
            BodyPose.Spine(n, Vector3.Up + f * (0.02f + 0.75f * Mathf.Sin(Mathf.Clamp(_up, 0, 1) * Mathf.Pi)), 1); if (sit >= 1 && n.BonePos("Bip01_Pelvis") is { } p) n.GlobalPosition += W(Seat) - p;
            // one, two, three; one, two, three
            float bar = _t / 1.41f * Mathf.Tau, w = _rising ? 1 - Ease(_rise / 0.35f) : 1; BodyPose.Arm(n, true, Vector3.Down * 0.55f + f * 0.6f + r * 0.35f, f + Vector3.Up * (0.55f + 0.32f * Mathf.Sin(bar)) + r * 0.34f * Mathf.Cos(bar), w); foreach (int k in new[] { -1, 1 }) BodyPose.Arm(n, k > 0, Vector3.Down + f * 0.35f + r * k * 0.32f, f - r * k * 0.08f, k > 0 ? (1 - w) * sit : sit);
            if (_beat == 1 && Alive(_sci)) { float nod = Hold(_bt, 0.9f, 2.0f, 0.4f); n.LookHead(_sci!.GlobalPosition + Vector3.Up * 0.8f, 1); BodyPose.Spine(n, Vector3.Up + f * 0.3f * nod, nod); } else if (_beat >= 2 && Alive(_d)) n.LookHead(_d!.GlobalPosition + Vector3.Up * 0.8f, 1);
            return;
        }
        float lift = it.EvLift; if (lift is > 0 and < 1 && Alive(_d))
        {
            // both hands, up, and closer; and then his head goes forward
            float k = Ease(lift / 0.35f), bite = Ease((lift - 0.78f) / 0.18f); foreach (int s in new[] { -1, 1 }) BodyPose.Arm(n, s > 0, f + r * s * 0.3f + Vector3.Up * Mathf.Lerp(-0.45f, 0.12f, k), f - r * s * 0.12f + Vector3.Up * Mathf.Lerp(-0.1f, 0.5f, k), k);
            BodyPose.Spine(n, Vector3.Up - f * 0.16f * k * (1 - bite) + f * 0.6f * bite, 1); return;
        }
        if (_feast) { it.FeastPose(n); return; }
        if (_beat == 4)
        {
            // a dab at the corner of the mouth; then a leg made, and the hand held out to you
            float dab = Hold(_greet, 0.1f, 1.3f, 0.35f), bow = Hold(_greet, 1.7f, 3.4f, 0.6f); BodyPose.Arm(n, true, Vector3.Down * 0.6f + f * 0.6f, Vector3.Up + f * 0.35f - r * (0.45f + 0.06f * Mathf.Sin(_t * 14)), dab); BodyPose.Spine(n, Vector3.Up + f * 0.62f * bow, bow); BodyPose.Arm(n, true, Vector3.Down * 0.35f + f * 0.4f + r * 0.8f, r + f * 0.6f + Vector3.Up * 0.2f, bow); BodyPose.Arm(n, false, Vector3.Down * 0.7f + f * 0.35f, r + f * 0.45f + Vector3.Up * 0.1f, bow); n.LookHead(Player.Camera.GlobalPosition, _greeted ? 1 : 0);
        }
    }
    static readonly Vector3 Seat = new(Tx, 0.62f, 10.95f); float _greet;

    void Laughs(NpcHuman n)
    {
        var (f, r) = BodyPose.Frame(n); if (_beat < 2 || It is not { } it) return;
        if (it.EvLift is > 0 and < 1) { for (int k = -1; k <= 1; k += 2) { float a = _t * 15 + k; BodyPose.Arm(n, k > 0, r * k + Vector3.Up * 0.5f * Mathf.Sin(a) + f * 0.4f, f * 0.6f + r * k * 0.5f + Vector3.Up * Mathf.Cos(a * 1.2f), 1); BodyPose.Leg(n, k > 0, Vector3.Down + f * (0.35f + 0.55f * Mathf.Sin(a * 0.8f + k)), Vector3.Down - f * (0.5f + 0.5f * Mathf.Cos(a * 0.9f)), 1); } BodyPose.Spine(n, Vector3.Up - f * 0.35f, 1); return; }
        // head back, shoulders going, a finger pointed; then he sees that nobody else is laughing
        float ha = Hold(_bt, 0.05f, 1.9f, 0.3f), oh = _rising ? Ease((_rise - 0.8f) / 0.5f) : 0; BodyPose.Spine(n, Vector3.Up - f * (0.24f * ha + 0.3f * oh) + Vector3.Up * 0.05f * ha * Mathf.Sin(_t * 32) + r * 0.05f * ha * Mathf.Sin(_t * 16), Mathf.Max(ha, oh));
        BodyPose.Arm(n, true, f + Vector3.Down * 0.15f, f + Vector3.Up * 0.08f * Mathf.Sin(_t * 16), ha); BodyPose.Arm(n, false, Vector3.Down + f * 0.3f, r * 0.8f + f * 0.5f, ha); foreach (int k in new[] { -1, 1 }) BodyPose.Arm(n, k > 0, Vector3.Down * 0.4f + f * 0.7f + r * k * 0.3f, Vector3.Up + f * 0.5f + r * k * 0.1f, oh);
    }
    void Bows(NpcHuman n)
    {
        var (f, r) = BodyPose.Frame(n); float b = _beat == 1 ? Hold(_bt, 0.0f, 2.1f, 0.6f) : 0, hide = _rising ? Ease((_rise - 1.2f) / 0.6f) : 0;
        BodyPose.Spine(n, Vector3.Up * (1 - 0.7f * b) + f * (0.95f * b + 0.25f * hide), Mathf.Max(b, hide)); BodyPose.Head(n, Vector3.Up * (1 - b) + f * 1.2f + Vector3.Down * 0.4f * b, Mathf.Max(b, hide * 0.8f)); BodyPose.Arm(n, true, Vector3.Down + f * 0.3f, -r + f * 0.4f, b); BodyPose.Arm(n, false, Vector3.Down - f * 0.3f - r * 0.4f, Vector3.Down - r * 0.6f, b);
        foreach (int k in new[] { -1, 1 }) BodyPose.Arm(n, k > 0, Vector3.Down * 0.5f + f * 0.8f, Vector3.Up + f * 0.25f - r * k * 0.35f, hide);
    }

    protected override bool Run(float dt, float ft)
    {
        if (It is not { } it || !GodotObject.IsInstanceValid(it.EvHim) || it.EvHim!.IsDead) return false; _bt += dt; bool here = PlayerLocal.DistanceTo(Head) < 10;
        void Line(NpcHuman? who, string s) { if (who != null && here) Say(s, 4); }
        switch (_beat)
        {
            case 0: if (_bt > 3.2f && here) { Line(_sci, "The researcher bows until his badge swings. \"Your Majesty.\" The giant inclines his head, very graciously."); Next(); } break;
            case 1: if (_bt > 4.2f) { Line(_d, "The Class-D laughs. \"You're all kidding, right? That's no king. That's a fat guy in a curtain.\""); Next(); } break;
            case 2:
                if (!_rising) { if (_bt < 2.3f) break; _rising = true; _rise = 0; _from = it.EvHim.GlobalPosition; Hear("ev082_rise.wav", L(_from) with { Y = 0.8f }, 26); Line(it.EvHim, "The music has stopped. \"Pardon, mon ami...\""); break; }
                // the knife down; the chair back; up; two steps round the end of the table
                float r0 = _rise; _rise += dt; _up = Ease((_rise - 0.75f) / 0.95f); if (r0 < 1.6f && _rise >= 1.6f || r0 < 2.2f && _rise >= 2.2f) Player.CameraShake = Mathf.Max(Player.CameraShake, 1.1f);
                if (_up > 0) it.EvHim.GlobalPosition = _from.Lerp(W(Head) + Vector3.Up * 0.62f, Ease((_rise - 0.9f) / 1.7f)); if (_rise < 2.7f) break;
                Free(it); if (Alive(_d)) it.EvEat(_d!); Next(); break;
            case 3: if (!Alive(_d) || _bt > 14) { Next(); if (Alive(_sci)) { _sci!.PoseHook = null; _sci.State = 0; _sci.AnimByMotion = false; _sci.Fear = 90; } } break;
            case 4: if (it.EvAngry) return false; if (_bt > 4 && !it.EvFeasting) _greet += dt; if (_greet > 1.6f && !it.EvFeasting && !_greeted && here) { _greeted = true; Say("He dabs at his mouth and turns to you, beaming. \"Bonjour! And you, mon ami? Who do you say that I am?\"", 6); } if (_greeted && _bt > 75) return false; break;
        }
        return !it.EvAngry;
        void Free(Scp082 q) { q.EvSeated = false; q.EvHome(W(Head)); _up = 1; q.EvHim!.Anchored = false; q.EvHim.Gravity = true; }
        void Next() { _beat++; _bt = 0; if (Log) GD.Print($"[event] 082 beat {_beat}"); }
    }
    void Unhook() { _greet = 0; foreach (var n in new[] { _d, _sci }) if (n != null && GodotObject.IsInstanceValid(n)) n.PoseHook = null; }
    static bool Alive(NpcHuman? n) => n != null && GodotObject.IsInstanceValid(n) && !n.IsDead;

    protected override void End(bool left) { Unhook(); foreach (var n in new[] { _d, _sci }) if (Alive(n) && n!.State == 99) { n.State = 0; n.AnimByMotion = false; } It?.EvEnd(); }
    protected override void Again() { foreach (var n in new[] { _d, _sci }) if (n != null && GodotObject.IsInstanceValid(n)) { A.Humans.Remove(n); n.QueueFree(); } _d = _sci = null; }
    protected override void TestStep(int step, string arg, Action<float> to) { if (step == 5) Player.Teleport(W(new Vector3(1.7f, 0.7f, 5.5f)), Mathf.DegToRad(RootYawDeg + 150)); GD.Print($"[evtest] 082 beat {_beat} up {_up:0.0} lift {It?.EvLift:0.0} d {(Alive(_d) ? "alive" : "dead")} him {(It is { } q ? L(q.EvBody).ToString("0.0") : "-")}"); }
}
