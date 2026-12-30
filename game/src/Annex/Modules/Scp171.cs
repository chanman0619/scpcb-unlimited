using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-171 "Collective Brain Foam" (FritzWillie). User-approved card 2026-12-22: a tank of sea water under deep foam with its hosts lying
/// in it, people, two porpoises, a gull and a dog, who speak as one. In the foam you mend, your head clears, and you're aware of everybody
/// in the zone. The bond grows meanwhile. Out early: nothing. Out late: your hands shake and you want to go back. Stay to the end and
/// you're one of them, which is an ending, a quiet one. Others may put a hand in. Nothing hunts anybody who's in the foam but SCP-106.
/// </summary>
public sealed class Scp171 : AnnexModule
{
    public override string Number => "171";
    public override string Title => "Collective Brain Foam";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 9f;
    public override float Depth => 9.8f;
    public override int EntranceKey => 3;   // the article gives none; Euclid default, Level 3

    const float H = 3.4f, Late = 42, Deep = 75, End = 130; static readonly Vector3 P0 = new(-1.2f, 0, 7.1f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; float _t;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.9f, 0.9f, 3.3f), P0 + new Vector3(-0.2f, 0.95f, 0));
    public override float? PhotoFov => 62;
    readonly AnnexFigure[] _host = new AnnexFigure[4]; Node3D[] _beast = Array.Empty<Node3D>(); int _joined;

    public override void Build()
    {
        float hw = Width / 2; Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.72f, 0.78f, 0.78f)), AnnexKit.Mat("whitewall.jpg", new Color(0.78f, 0.84f, 0.83f)), AnnexKit.Mat("ceiling.jpg"), H);
        foreach (var (x, z, e) in new[] { (-2.4f, 7.0f, 1.6f), (1.0f, 7.4f, 1.5f), (-1.6f, 2.2f, 1.5f), (2.4f, 3.2f, 1.5f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(0.86f, 0.97f, 1f), e, 8.5f);
        Model("tank171", P0, 0); Model("foam171", P0, 0); foreach (int s in new[] { -1, 1 }) { Kit.Collider(P0 + new Vector3(s * 2.66f, 0.455f, 0), new Vector3(0.18f, 0.91f, 4.3f)); Kit.Collider(P0 + new Vector3(s * 0.7f, 1.1f, -2.7f), new Vector3(0.05f, 1.5f, 1.0f)); } Kit.Collider(P0 + new Vector3(0, 0.455f, 2.06f), new Vector3(5.3f, 0.91f, 0.18f)); Kit.Collider(P0 + new Vector3(0, 0.455f, -2.06f), new Vector3(5.3f, 0.91f, 0.18f)); Kit.Collider(P0 + new Vector3(0, 0.02f, 0), new Vector3(5.2f, 0.04f, 4f));
        for (int i = 0; i < 4; i++) { Kit.Collider(P0 + new Vector3(0, 0.11f + i * 0.11f, -3.09f + i * 0.28f), new Vector3(1.3f, 0.22f + i * 0.22f, 0.279f)); if (i < 3) Kit.Collider(P0 + new Vector3(0, 0.33f - i * 0.11f, -1.86f + i * 0.28f), new Vector3(1.3f, 0.66f - i * 0.22f, 0.279f)); }
        // the hosts, foam up to their chins; whoever they were, their eyes are shut and they look comfortable
        var who = new[] { ("m_d_02.jpg", -2.0f, 1.25f, 25f, 0.65f), ("m_d_16.jpg", 1.85f, 1.1f, -30f, 0.61f), ("civ007.jpg", -0.35f, 1.45f, 4f, 0.65f), ("m_d_06.jpg", 2.1f, -0.75f, -75f, 0.65f) }; for (int i = 0; i < 4; i++) { var (skin, x, z, yaw, low) = who[i]; var f = _host[i] = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, AnnexMesh.AssetPath("npc/" + skin)); Root.AddChild(f); f.Position = P0 + new Vector3(x, -low, z); f.RotationDegrees = new Vector3(9, yaw, 0); f.Breathe = 0.012f; f.SetMeta(AnnexRoomSync.OwnAnim, true); }
        _beast = new[] { Model("porpoise171", P0 + new Vector3(-1.75f, 0.97f, -0.75f), 62), Model("porpoise171", P0 + new Vector3(0.95f, 0.98f, -0.1f), -118), Model("gull171", P0 + new Vector3(-0.95f, 1.03f, 0.45f), 40), Model("dog171", P0 + new Vector3(1.0f, 1.0f, 1.35f), 14) }; if (Annex.PhotoMode) { foreach (var f in _host) f.Visible = false; foreach (var n in _beast) n.Visible = false; }   // (the plate shows the foam, not who's in it)
        ClickBox(P0 + new Vector3(0, 1.3f, 0), new Vector3(2.5f, 0.35f, 1.9f), 3.6f, Talk, () => !In(Player)); Model("pump171", new Vector3(hw - 0.55f, 0, 8.6f), 90, true); foreach (float x in new[] { 2.6f, 3.4f }) Model("oxygen144", new Vector3(x, 0, Depth - 0.4f), 0);
        Model("desk", new Vector3(hw - 0.55f, 0, 2.6f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 2.6f), -88, 1f, true); Turn(Doc("Document SCP-171", DocText, new Vector3(hw - 0.6f, 0.79f, 2.85f)), -84); Turn(Doc("Interview 171-C", Interview, new Vector3(hw - 0.62f, 0.79f, 2.3f)), -97);
        WallMount(Kit.Plate("NO SKIN IN THE FOAM.\n\n2 HOURS   RECEPTORS\n3 HOURS   A BOND\n6 HOURS   YOU DON'T COME OUT", new Vector3(-hw + 0.014f, 1.75f, 3.2f), 90, 1.1f, AnnexPlates.Style.Caution), "171 hours"); WallMount(Kit.Plate("VOLUNTEERS: SEE A PSYCHOLOGIST FIRST.\nTHERE IS NO AFTERWARDS.", new Vector3(1.9f, 1.65f, WallT + 0.014f), 0, 0.85f, AnnexPlates.Style.White), "171 volunteers"); Model("bench157", new Vector3(-hw + 0.35f, 0, 1.7f), -90, true);
        NpcHuman.StationPlanners["171"] = Plan; Loop(AnnexMesh.AssetPath("foam171.wav"), P0 + new Vector3(0, 0.9f, 0), 8, -10);
    }

    // ---------------------------------------------------------------- in it

    bool In(PlayerController p) { var l = L(p.GlobalPosition) - P0; return Mathf.Abs(l.X) < 2.6f && Mathf.Abs(l.Z) < 1.95f && l.Y < 1.9f; }
    float _bond, _want, _hand, _line; bool _was, _asked;
    public override string[] PerPlayer => new[] { "_bond", "_want", "_hand", "_line", "_was", "_asked", "_tide" };
    static readonly string[] Voice = { "\"Lie back. We have you.\"", "\"You were lonely. We were too, when we were small.\"", "\"There is a man on the stairs who misses his sister. He doesn't know that we know.\"", "\"We don't remember where we began. We remember where everybody else did.\"", "\"The dog says hello. So does the sea.\"", "\"Don't be sorry for them. Nobody is gone. They're only not separate.\"" }; float _tide;
    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; bool inn = Player.KillTimer >= 0 && In(Player); Player.InFoam = inn; if (Player.KillTimer < 0) return; if (inn != _was) { _was = inn; if (inn) { _line = 6; Sfx.Play3D(Player, AnnexMesh.AssetPath("wade171.wav"), 7); Say(_bond > Late ? "Oh. There you are, somebody thinks, with your head." : "It's warm. It fizzes against your skin, and then it tickles, and then it's as if it had stopped.", 6); } else { Sfx.Play3D(Player, AnnexMesh.AssetPath("wade171.wav"), 7); if (_bond > Late) { _want = Mathf.Min(300, 60 + (_bond - Late) * 2.6f); Say("The air is cold, and there's nobody in it. You hadn't noticed before how quiet it is in here.", 7); } else if (_bond > 8) Say("You wipe the foam off your arms. A prickling, for a minute. Then only you.", 5); } }
        if (inn)
        {
            float w = _bond; _bond += dt; _want = 0; Player.Sanity = Mathf.MoveToward(Player.Sanity, 0, dt * 22); Player.Stamina = Mathf.Min(Player.MaxStamina, Player.Stamina + dt * 9); if (_bond > 20) { Player.Injuries = Mathf.Max(0, Player.Injuries - dt * 0.012f); Player.Bloodloss = Mathf.Max(0, Player.Bloodloss - dt * 0.5f); } if (w < 14 && _bond >= 14) Say("There are people in the walls. No: beyond them. You can tell where each of them is standing.", 7);
            if (w < Late && _bond >= Late) { Say("Small clear bumps have come up along your arms. It doesn't hurt. If you mean to leave, leave now.", 9); if (Log) GD.Print("[171] late"); } if (w < Deep && _bond >= Deep) Say("Whose hands are these? You know the answer. You know nine answers.", 7); if (w < End - 14 && _bond >= End - 14) Say("\"Stay, or go. It has to be you that says.\" It's your own mouth that says it.", 10);
            if (_bond >= End) { Join(); return; } if ((_line -= dt) < 0) { _line = Rnd(15, 24); if (_bond > 9) { Say(Voice[(int)(_bond / 9) % Voice.Length], 6); Sound(AnnexMesh.AssetPath("choir171.wav"), P0 + Vector3.Up, 9); } } return;
        }
        if (_want > 0)
        {
            _want -= dt; _bond = Mathf.Min(_bond, Late + 25); float k = Mathf.Clamp(_want / 120, 0.25f, 1); Player.CameraShake = Mathf.Max(Player.CameraShake, 0.35f * k * (0.6f + 0.4f * Mathf.Sin(_t * 7))); Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 70 * 0.6f * k); Player.Stamina = Mathf.Min(Player.Stamina, 100 - 45 * k); Player.Sanity = Mathf.Max(-180, Player.Sanity - dt * 1.4f * k);
            // it pulls: a step now and then, toward the tank, while it's near
            var to = W(P0) - Player.GlobalPosition; float d = new Vector2(to.X, to.Z).Length(); if (PlayerInside && d > 3.4f && (_tide -= dt) < 0) { _tide = Rnd(3, 6); var n = to with { Y = 0 }; Player.NudgePos += n.Normalized() * 0.16f; } if ((_hand -= dt) < 0) { _hand = Rnd(24, 40); Say(Rng.Next(4) switch { 0 => "Your hands won't keep still.", 1 => "You keep turning round to tell them something. There isn't any them.", 2 => "One person is such a small thing to be.", _ => "It would still be warm." }, 5); } if (_want <= 0) { _bond = 0; Say("Your hands have stopped shaking. You're you. It seems like very little, and then it seems like enough.", 7); }
        }
        else _bond = Mathf.Max(0, _bond - dt * 0.4f);
    }
    void Join()
    {
        _bond = 0; if (Log) GD.Print("[171] joined"); Player.InFoam = false; Sound(AnnexMesh.AssetPath("choir171.wav"), P0 + Vector3.Up, 14, 1.2f);
        const string note = "You lay back, and the foam closed over. The staff at Bio-Research count twenty human hosts now. When they ask the newest its number it says \"we\", and smiles, and asks after the guard's mother by name."; if (Players.Multi) { Player.KillAs(DeathKind.Vanish, null, note); return; } WorldState.EndingNotes.Add(note); WorldState.SelectedEnding = "SCP-171"; Player.Kill("");
    }

    // ---------------------------------------------------------------- everybody else, seen from in there

    readonly List<MeshInstance3D> _marks = new(); static StandardMaterial3D? _soft, _hard; static CapsuleMesh? _cap; float _glow;
    void Sense(float dt)
    {
        _t += dt; for (int i = 0; i < _beast.Length; i++) { var b = _beast[i]; if (!b.HasMeta(Sn.Of("y"))) b.SetMeta(Sn.Of("y"), b.Position.Y); b.Position = b.Position with { Y = (float)b.GetMeta(Sn.Of("y")) + 0.018f * Mathf.Sin(_t * (0.7f + i * 0.13f) + i * 2) }; }
        var me = Players.Local; bool inn = me != null && me.KillTimer >= 0 && me.Camera != null && In(me); _glow = Mathf.MoveToward(_glow, inn ? 1 : 0, dt * (inn ? 0.07f : 0.8f)); int n = 0; if (_glow > 0.01f && me != null)
        {
            _cap ??= new CapsuleMesh { Radius = 0.24f, Height = 1.72f, RadialSegments = 14, Rings = 5 }; StandardMaterial3D M(Color c) => new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, NoDepthTest = true, AlbedoColor = c, RimEnabled = false }; _soft ??= M(new Color(0.5f, 0.75f, 0.8f, 0.2f)); _hard ??= M(new Color(0.85f, 0.35f, 0.25f, 0.24f)); _soft.AlbedoColor = _soft.AlbedoColor with { A = 0.2f * _glow }; _hard.AlbedoColor = _hard.AlbedoColor with { A = 0.24f * _glow };
            void Put(Vector3 at, bool harm) { float d = at.DistanceTo(me.GlobalPosition); if (d > 75 || d < 3.5f || n >= 40) return; if (n >= _marks.Count) { var m = new MeshInstance3D { Mesh = _cap, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = AnnexHeldView.ViewLayer }; A.AddChild(m); _marks.Add(m); } var q = _marks[n++]; q.Visible = true; q.MaterialOverride = harm ? _hard : _soft; q.GlobalPosition = at + Vector3.Up * 0.35f; q.Scale = Vector3.One * (1 + 0.04f * Mathf.Sin(_t * 1.6f + n)); }
            foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished) Put(h.GlobalPosition, false); foreach (var m in AnnexVoid.Monsters(A)) if (GodotObject.IsInstanceValid(m) && m.Visible) Put(m.GlobalPosition, true); foreach (var t in NpcHuman.AnnexThreats) if (t.IsActive && GodotObject.IsInstanceValid(t.Node) && t.Node is not NpcHuman) Put(t.Node.GlobalPosition, true); foreach (var p in Players.All) if (p != me && p.KillTimer >= 0) Put(p.GlobalPosition, false);
        }
        for (int i = n; i < _marks.Count; i++) _marks[i].Visible = false;
    }
    public override void Tick(float ft) => Sense(ft / 70f);
    public override void JoinerTick(float dt) => Sense(dt);

    // ---------------------------------------------------------------- talking to it; the others

    void Talk() => A.Ui.ShowDialog("SCP-171", _want > 0 ? "\"You came back. Come in, it's only a step.\" All of them say it. The dog's ears go up." : "All four heads turn. \"Hello,\" they say, with one voice between them. \"Ask us. We like to be asked.\"", new[] { "Who are you?", "What does it feel like?", "Is it safe to get in?", "What's near here?", "Never mind." }, k => { switch (k) { case 0: Say("\"Eleven who went swimming, eight who were told to, a dog called Bess. We. It used to be a longer list.\"", 8); break; case 1: Say("\"You know when you walk into a room and they're glad it's you? That. It doesn't stop.\"", 7); break; case 2: Say("\"For a little while. A minute mends you. Two, and you'd miss us. After that you wouldn't leave, and we'd never ask you to.\"", 9); break; case 3: Near(); break; } });
    void Near()
    {
        Node3D? m = null; float d = 60; foreach (var x in AnnexVoid.Monsters(A)) if (GodotObject.IsInstanceValid(x) && x.Visible && x.GlobalPosition.DistanceTo(Player.GlobalPosition) is var q && q < d) { d = q; m = x; } if (m == null) { Say("\"Nobody who'd hurt you. Some frightened people. Somebody eating a sandwich.\"", 6); return; } var to = m.GlobalPosition - Player.GlobalPosition; var f = -Player.GlobalBasis.Z; float a = Mathf.RadToDeg(Mathf.Atan2(f.X * to.Z - f.Z * to.X, f.X * to.X + f.Z * to.Z)); Say($"\"There is something that isn't sorry. {(d < 15 ? "Close" : d < 35 ? "Not far" : "A long way off")}, {(Mathf.Abs(a) < 45 ? "in front of you" : Mathf.Abs(a) > 135 ? "behind you" : a > 0 ? "to your right" : "to your left")}.\"", 7);
    }
    NpcHuman? _guest; float _rest;
    NpcHuman.StationJob? Plan(NpcHuman h)
    {
        if (_guest != null && !GodotObject.IsInstanceValid(_guest)) _guest = null; if (_guest != null || _t < _rest || h.Role == HumanRole.Guard || h.InParty || h.GlobalPosition.DistanceTo(W(P0)) > 30 || Rng.Next(3) != 0) return null; _guest = h; Vector3 F(Vector3 l) => W(l) with { Y = h.GlobalPosition.Y }; float until = 0; var at = P0 + new Vector3(1.7f, 0, -2.55f); var job = new NpcHuman.StationJob { Name = "171", End = (n, _) => { n.ReachR = null; _guest = null; } };
        job.Step(F(at + new Vector3(0, 0, -0.6f)), 0, null, F(P0)).Step(F(at), 30, n => { if (until == 0) { until = _t + Rnd(35, 70); SayNear(n, "Somebody has put a hand in the foam up to the wrist. Their shoulders come down.", 6, 8); } n.ReachR = W(at + new Vector3(0, 0.95f, 0.75f)); n.Fear = 0; if (_t < until) return false; n.ReachR = null; _joined++; _rest = _t + Rnd(120, 300); SayNear(n, "\"We should get on,\" they say, to nobody, and frown, and say it again with \"I\".", 6, 8); return true; }, F(P0), 70 * 120); return job;
    }
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("171")] = Live.Of(_bond, _want, _joined);
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "171", 3, out var s)) return; _bond = s.F(0); _want = s.F(1); _joined = s.I(2); _was = In(Player); }
    public override string Describe() => $"in {In(Player)} bond {_bond:0} want {_want:0} hunted {Player.Huntable} marks {_marks.Count(m => m.Visible)} guest {_guest?.Name ?? "-"} joined {_joined} sanity {Player.Sanity:0} stam {Player.Stamina:0} ending '{WorldState.SelectedEnding}' | {Messages.Text}";
    int _tst; public override int StepTest => _guest != null ? 110 : 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 171 {arg}: {s}"); _tst++; void To(Vector3 l) => Player.Teleport(W(l), Mathf.DegToRad(RootYawDeg + 180)); if (_tst == 1 && arg != "npc") { Player.Sanity = -120; To(P0 + new Vector3(0, 0.1f, 0.2f)); }
        switch (arg)
        {
            case "early": if (_tst == 4) _bond = 20; if (_tst == 6) To(new Vector3(0, 0.1f, 2.4f)); break; case "late": if (_tst == 4) _bond = 90; if (_tst == 6) To(new Vector3(0, 0.1f, 2.4f)); break; case "end": if (_tst == 4) _bond = End - 3; break;
            case "npc": if (_tst == 1) { var n = Human(NpcHuman.Kind.ClassD, new Vector3(1.5f, 0, 2.4f), 180, "D-1710"); n.MakeAutonomous(HumanRole.ClassD, n.GlobalPosition, 0); for (int i = 0; i < 40; i++) if (Plan(n) is { } j) { n.StartStationJob(j); break; } } break;
        }
        if (_tst % 4 == 0) P(Describe() + (_guest != null ? $" | guest {L(_guest.GlobalPosition):0.0} {_guest.BrainState}" : ""));
    }

    const string DocText = "Item #: SCP-171\nObject Class: Euclid\n\nSpecial Containment Procedures: SCP-171 is kept in a tank of 4,500 litres of sea water, which is changed regularly. Nobody touches the foam who does not mean to stay. Everything that its hosts say is written down. Human hosts are vegans now, all of them, by choice.\n\nDescription: SCP-171 is one animal: a web of nerve and muscle fibres, hung in a foam that it makes out of sea water. It cannot move about, and does not feed on anything. It joins things together.\n\n**Contact for two hours: small clear bumps on the skin. Three hours: a bond. Six: complete.** The hosts share one mind, which knows what it is made of, and is sorry for the separate people it used to be.\n\nTaken out after that, a host becomes violent, and then empty. We have lost four that way.\n\nHosts at present: 19 people, 2 porpoises, 1 gull, 1 dog.\n\n— original article: FritzWillie (CC BY-SA 3.0)";
    const string Interview = "INTERVIEW 171-C (extracts)\n\nQ: To whom am I speaking?\nA: Us.\nQ: To which of you?\nA: You're only looking at one. That's a different question.\n\nQ: Do you miss being separate?\nA: We remember every one of them missing it. It was sad nineteen times. Then it was once.\n\nQ: How do you know what's happening in the next corridor?\nA: How do you know what your feet are doing?\n\nQ: Are you afraid of anything here?\nA: The old man who comes up through the floor. There is nobody in him to say hello to. **He'd come in after you.**\n\n(It is much shorter in here than two hours. It has had practice. K.)";
}
