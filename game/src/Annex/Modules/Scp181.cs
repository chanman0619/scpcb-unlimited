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
/// SCP-181 "Lucky" (cyrus013m, rewritten by tunedtoadeadchannel). User-approved card 2026-12-22, as written. A cheerful Class-D who used to
/// take casinos for a living, in a cell by himself. Let him out and he'll come along. Half of what's meant for him misses. With him beside
/// you a little of it is yours: now and then a blow that should have landed didn't, and he keeps finding things. It has to come from
/// somewhere: people around him trip, get hit by light fittings, get worse as it's used, and sooner or later it's your turn. He has no idea.
/// </summary>
public sealed class Scp181 : AnnexModule
{
    public override string Number => "181";
    public override string Title => "\"Lucky\"";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 7.6f;
    public override float Depth => 8.8f;
    public override int EntranceKey => 3;

    const float H = 3.2f, Z1 = 4.4f, Near = 9; static readonly Vector3 Home = new(0.4f, 0, 6.6f), Bunk = new(-2.75f, 0, 7.4f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Home + new Vector3(0.1f, 0.05f, -1.35f), Home + new Vector3(0, 1.52f, 0)); public override float? PhotoFov => 44;

    /// <summary>How much of it has been used: what the people round him pay goes by this. Goes down slowly while he sits in his cell.</summary>
    float _used; float _t, _spare, _next = 40, _find = 60, _chat = 30, _turn; bool _out; NpcHuman? _him; int _saved, _missed; float _toss;
    readonly Dictionary<int, float> _hurt = new();

    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.74f, 0.77f, 0.72f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.7f, 0.7f, 0.67f)), w, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, w, new AnnexKit.Hole(hw + 2.4f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 2.9f, 3.6f, 1.0f, 2.2f, true)); Door(new Vector3(2.4f, 0, Z1), 0, 3).Vertical = true;
        foreach (var (x, z, e) in new[] { (0f, 1.9f, 3.4f), (-1.5f, 5.6f, 3.2f), (1.8f, 6.8f, 2.8f) }) Kit.Light(new Vector3(x, H - 0.12f, z), new Color(1f, 0.97f, 0.88f), e, 7.5f);
        // the desk, the tests, and the bill
        Model("desk", new Vector3(-1.1f, 0, Z1 - WallT / 2 - 0.45f), 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-1.2f, 0, Z1 - 1.5f), 174, 1f, true); Turn(Doc("Document SCP-181", DocText, new Vector3(-0.75f, 0.79f, Z1 - 0.62f)), 5); Turn(Doc("Audit Report 181-4", Audit, new Vector3(-1.4f, 0.79f, Z1 - 0.6f)), -8);
        Model("table181", new Vector3(hw - 0.5f, 0, 2.35f), 90, true); ClickBox(new Vector3(hw - 0.5f, 0.86f, 2.35f), new Vector3(0.35f, 0.1f, 0.6f), 2.2f, () => Say("Fifty coins, in the order he tossed them. Forty-nine heads. The other one landed on its edge, and somebody's put tape round it.", 6));
        WallMount(Model("chart181", new Vector3(-hw + 0.004f, 1.65f, 2.3f), -90), "181 chart"); ClickBox(new Vector3(-hw + 0.05f, 1.65f, 2.3f), new Vector3(0.05f, 0.5f, 0.75f), 2.4f, () => Say("STAFF ACCIDENTS, THIS WING. It was a flat line. Then they started testing him.", 6));
        WallMount(Kit.Plate("DAYS SINCE LAST ACCIDENT\nIN THIS CORRIDOR:   0", new Vector3(-1.9f, 1.75f, WallT + 0.014f), 0, 0.95f, AnnexPlates.Style.Caution), "181 days"); WallMount(Kit.Plate("NO GAMES OF CHANCE WITH THE SUBJECT.\nHE WILL WIN. YOU WILL FALL OVER.", new Vector3(1.17f, 1.72f, Z1 - WallT / 2 - 0.014f), 180, 0.72f, AnnexPlates.Style.White), "181 no games");
        // solitary, which he's made the best of
        Model("bunk181", Bunk, 0, true); Model("wash181", new Vector3(hw - 0.004f, 0, 7.7f), 90); Kit.Collider(new Vector3(hw - 0.25f, 0.45f, 7.7f), new Vector3(0.5f, 0.9f, 1.3f)); Model("stool121", new Vector3(-1.5f, 0, 7.2f), 0, true); WallMount(Model("tally181", new Vector3(0.5f, 1.5f, Depth - 0.004f), 0), "181 tally");
        ClickBox(Bunk + new Vector3(0.1f, 0.6f, -0.3f), new Vector3(0.35f, 0.12f, 0.4f), 2.1f, () => Say(Rng.Next(2) == 0 ? "A hand of cards, face down on the blanket. You turn them up. All thirteen hearts." : "Two dice. Seven.", 5)); ClickBox(new Vector3(0.5f, 1.5f, Depth - 0.05f), new Vector3(0.5f, 0.3f, 0.05f), 2.2f, () => Say("He's been keeping score against the guards. Theirs is easy to count.", 5));
        _him = Human(NpcHuman.Kind.ClassD, Home, 0, "SCP-181"); _him.Reskin("lucky181.jpg"); In();
        Human(NpcHuman.Kind.Guard, new Vector3(0.9f, 0, 1.3f), -90, "Agent Marsh").PostIn(this, -90);
    }
    /// <summary>In his cell: he stands about, and he's nobody's business.</summary>
    void In() { if (_him == null) return; _him.Role = HumanRole.None; _him.State = 99; _him.CurrSpeed = 0; _him.NoGroup = true; Hooks(); if (!Annex.PhotoMode) _him.SetFrame(210); }
    void Hooks() { if (_him == null) return; _him.CustomTalk = Talk; _him.DamageHook = (d, from, _) => Lucky(from, d >= 100); _him.Spared = () => Lucky(null, true); }
    void Out() { if (_him == null || _out) return; _out = true; _him.NoGroup = false; _him.State = 0; _him.MakeAutonomous(HumanRole.ClassD, _him.GlobalPosition, 4); _him.JoinParty(); Hooks(); if (Log) GD.Print("[181] out"); }

    /// <summary>Something's about to happen to him. Half the time it doesn't; and what missed him goes on missing him for a few seconds.</summary>
    bool Lucky(NpcHuman? from, bool death)
    {
        if (_him == null || _spare > 0) return true; if (Rng.Next(2) == 0) { _missed++; return false; } _saved++; _used += death ? 1.6f : 0.6f; _spare = death ? 5 : 1.2f; _him.ScpProof = true; if (_him.Health < 25) _him.Health = 25;
        if (death) foreach (var m in AnnexVoid.Monsters(A)) if (m.GlobalPosition.DistanceTo(_him.GlobalPosition) < 5) AnnexVoid.Stun(m, 4);
        string s = from != null && from.HasGun ? Pick("The gun jams.", "The shot goes past SCP-181's ear and into a pipe.", "The round hits his belt buckle. He looks down at it.") : from != null ? Pick("The swing goes over SCP-181's head. He'd bent down to do up a shoe.", "They slip.") : death ? Pick("It has him. Then something gives way overhead, and it hasn't.", "It lunges, and there's a wet patch on the floor. SCP-181 steps round it. \"Whoa, there.\"") : Pick("It misses SCP-181 by the width of a hand. He doesn't notice.", "It goes for him, and gets the wall.");
        SayNear(_him, s, 4, 10); if (from != null && Rng.Next(3) == 0) from.Stamina = 0; if (Log) GD.Print($"[181] missed him ({(death ? "death" : "hit")}) used {_used:0.0}: {s}"); return true;
    }
    static string Pick(params string[] s) => s[Rng.Next(s.Length)];

    // ---------------------------------------------------------------- talking to him

    void Talk()
    {
        if (_him == null) return; if (_him.IsDead) { Say("He looks surprised. It must have been the first time.", 6); return; } if (_him.KnockedOut > 0) { Say("He's out cold, and smiling.", 4); return; } var o = new List<(string t, Action a)>();
        if (!_out) o.Add(("The door's open. Come on.", () => { Out(); Say("\"What, just like that?\" He pats his pockets, though there's nothing in them. \"Well, hot damn. See? You wait long enough and somebody always comes.\"", 8); }));
        else if (!_him.InParty) o.Add(("Stay with me.", () => { _him.JoinParty(); Say("\"Sure. You've got a lucky face.\"", 4); })); else { o.Add((_him.PartyWait ? "Come with me." : "Wait here a minute.", () => { _him.PartyWait = !_him.PartyWait; Say(_him.PartyWait ? "\"I'll be right here. Nothing ever happens to me.\"" : "\"Lead on.\"", 4); })); o.Add(("You're on your own from here.", () => { _him.LeaveParty(); Say("\"No hard feelings. You take care, now. Seriously, watch your step, everybody round here's so clumsy.\"", 6); })); }
        o.Add(("Toss a coin.", Toss)); o.Add(("How did you end up here?", () => Say(Pick("\"Casinos. They said it was fraud. I said, show me how. They couldn't. Eleven years.\"", "\"They roll a dice, I say seven, it's seven. Then they write something down and one of them breaks an arm. Weird bunch.\"", "\"Did a month cleaning some big black thing's cage. Three times! They looked so upset when I came back out.\""), 9)));
        if (_used > 4) o.Add(("People keep getting hurt around you.", () => Say(Pick("\"I know! I said to them, you want to get somebody in to look at these floors.\"", "He looks at you with real concern. \"You don't think it's something in the water?\""), 6))); o.Add(("Never mind.", () => { }));
        A.Ui.ShowDialog("SCP-181", _out ? Pick("\"Hey, partner.\"", "\"I've got a good feeling about this.\"", "\"You all right? You look like you need a win.\"") : Pick("\"Visitor! What'll it be? High card?\"", "\"Hey. That guard all right? He walked into the door again.\""), o.Select(x => x.t).ToArray(), i => { if (i >= 0 && i < o.Count && GodotObject.IsInstanceValid(_him)) o[i].a(); });
    }
    void Toss() { Sfx.Play3D(_him!, AnnexMesh.AssetPath("coin181.wav"), 6); _toss = 1.1f; _used += 0.35f; Say("\"Call it.\" He flips it without looking.", 2); }

    // ---------------------------------------------------------------- what it does

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (_him == null || !GodotObject.IsInstanceValid(_him) || Annex.PhotoMode) return; var h = _him; if (h.IsDead || h.Vanished) return;
        if (_toss > 0 && (_toss -= dt) <= 0) SayNear(h, Rng.Next(40) == 0 ? "It lands on its edge, and stays there. \"Huh,\" says SCP-181. \"That's twice.\"" : "Heads. It's always heads.", 4);
        // (what goes for him and what's catching: in windows, half and half)
        if (_spare > 0) _spare -= dt; if ((_turn -= dt) <= 0) { _turn = Rnd(4, 8); _half = Rng.Next(2) == 0; } h.ScpProof = _spare > 0 || _half; if (!_out) { _used = Mathf.Max(0, _used - dt * 0.01f); return; } _used += dt / 75;
        foreach (var p in Players.All) if (p.KillTimer >= 0) { float d = p.GlobalPosition.DistanceTo(h.GlobalPosition), was = _hurt.GetValueOrDefault(p.Slot, p.Injuries), got = p.Injuries - was; if (got > 0.12f && d < Near && Rng.Next(4) == 0) { p.Injuries = was; _used += 0.8f; if (p == Player) Say(Pick("That should have hurt. It caught the strap of your watch.", "It misses. You don't see how it could have.", "You stumble at just the right moment."), 4); if (Log) GD.Print($"[181] spared the player {got:0.00}"); } _hurt[p.Slot] = p.Injuries; }
        if (h.KnockedOut > 0) return; if (h.InParty && !h.PartyWait && (_find -= dt) <= 0) { _find = Rnd(95, 160); Find(h); }
        if ((_chat -= dt) <= 0) { _chat = Rnd(60, 110); SayNear(h, Pick("SCP-181 is whistling.", "\"Left,\" says SCP-181. \"No reason. I just like left.\"", "\"You ever have one of those days?\" says SCP-181. \"I don't think I have.\"", "SCP-181 finds a penny. He finds another one."), 5, 6); }
        if ((_next -= dt) <= 0) { _next = Mathf.Lerp(65, 16, Mathf.Clamp(_used / 14, 0, 1)) * Rnd(0.75f, 1.25f); Accident(h); }
    }
    bool _half;
    /// <summary>He has an eye for what's been dropped behind things.</summary>
    void Find(NpcHuman h)
    {
        var (n, t, s) = Rng.Next(10) switch { < 3 => ("9V Battery", "bat", "\"Hey, somebody dropped a battery.\""), < 5 => ("First Aid Kit", "firstaid", "\"Look at that. Still sealed.\""), 5 => ("Level 3 Key Card", "key3", "\"This was under a mat. Is this anything?\""), 6 => ("Level 2 Key Card", "key2", "\"Found a card. Not the playing sort.\""), 7 => ("Ballistic Vest", "vest", "\"Somebody threw this out! There's nothing wrong with it.\""), _ => ("Quarter", "25ct", "\"A quarter! Heads up, too.\"") };
        _used += 0.9f; Sent(Item(n, t, L(h.GlobalPosition + h.GlobalBasis * Vector3.Forward * 0.4f + Vector3.Up * 0.1f))); SayNear(h, $"SCP-181 bends down. {s}", 5, 9); if (Log) GD.Print($"[181] finds {n}");
    }
    /// <summary>Somebody near him pays for some of it.</summary>
    void Accident(NpcHuman h)
    {
        var near = NpcHuman.All.Where(n => n != h && GodotObject.IsInstanceValid(n) && !n.IsDead && !n.Vanished && n.KnockedOut <= 0 && n.Autonomous && ScpAttack.NumberOf(n) == null && n.GlobalPosition.DistanceTo(h.GlobalPosition) < 14).ToList(); var p = Players.All.Where(q => q.KillTimer >= 0 && q.GlobalPosition.DistanceTo(h.GlobalPosition) < Near).OrderBy(_ => Rng.Next()).FirstOrDefault();
        if (p != null && _used > 9 && (near.Count == 0 || Rng.Next(4) == 0)) { Yours(p); return; } if (near.Count == 0) return; var n = near[Rng.Next(near.Count)]; bool bad = _used > 6 && Rng.Next(2) == 0;
        if (bad) { Fitting(n.GlobalPosition); n.Hurt(Mathf.Min(24 + _used, 45)); if (!n.IsDead) { n.KnockOut(); n.KnockedOut = 70 * Rnd(8, 14); } SayNear(n, $"A light fitting comes down on {n.DisplayName}. SCP-181 was standing there a second ago.", 5, 12); }
        else { n.KnockOut(); n.KnockedOut = 70 * Rnd(3, 6); n.Hurt(4, false); SayNear(n, Pick($"{n.DisplayName} trips over nothing at all.", $"{n.DisplayName} walks into the edge of the door.", $"{n.DisplayName} slips, and goes down hard. \"You OK, buddy?\" says SCP-181."), 4, 12); }
        _used = Mathf.Max(0, _used - (bad ? 1.6f : 0.6f)); if (Log) GD.Print($"[181] accident: {n.DisplayName} {(bad ? "light" : "trip")} hp {n.Health:0} used {_used:0.0}");
    }
    void Yours(PlayerController p)
    {
        _used = Mathf.Max(0, _used - 5); Fitting(p.GlobalPosition); p.Injuries += 1.1f; p.CameraShake = Mathf.Max(p.CameraShake, 9); p.HurtBy(DeathKind.Default, p.GlobalPosition + Vector3.Up * 2); _hurt[p.Slot] = p.Injuries; if (Log) GD.Print($"[181] accident: the player, used {_used:0.0}");
        SayNear(p, "Something heavy comes out of the ceiling and hits you across the shoulders. \"Wow,\" says SCP-181, who had just stepped to one side. \"What are the odds?\"", 7, 6);
    }
    void Fitting(Vector3 at) { var f = AnnexWorld.Floor(A, at); AnnexWorld.BreakLight(A, at + Vector3.Up * 2, 3.5f); var b = Sent(AnnexModels.Make("fitting181")!); A.AddChild(b); b.GlobalPosition = new Vector3(at.X + 0.35f, f + 0.002f, at.Z + 0.2f); b.RotationDegrees = new Vector3(0, Rnd(0, 360), 0); _fallen.Enqueue(b); while (_fallen.Count > 6) { var o = _fallen.Dequeue(); if (GodotObject.IsInstanceValid(o)) o.QueueFree(); } Sfx.Play3D(b, AnnexMesh.AssetPath("fall181.wav"), 16); }
    readonly Queue<Node3D> _fallen = new();

    public override void SaveLive(Dictionary<string, string> into) { into[Live.Key("181")] = Live.Of(_out, _used, _next, _find); into[Live.Key("181") + ".him"] = Live.Person(_him); }
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "181", 4, out var s)) return; _out = s.B(0); _used = s.F(1); _next = s.F(2); _find = s.F(3); }
    public override void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) { if (Live.Back(this, from, ".him", ref _him, items) && _him != null) { Hooks(); _him.NoGroup = !_out; if (!_out) In(); } }
    public override void OutTest() { Out(); _him!.WarpTo(Player.GlobalPosition + new Vector3(0.6f, 0, 0.6f)); }
    public override string Describe() => $"out {_out} used {_used:0.0} next {_next:0} find {_find:0} saved {_saved} missed {_missed} him {(_him == null ? "-" : $"{L(_him.GlobalPosition):0.0} hp {_him.Health:0} party {_him.InParty} dead {_him.IsDead}")} me {Player.Injuries:0.00} | {Messages.Text}";

    int _tst; public override int StepTest => 40; readonly List<NpcHuman> _row = new();
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 181 {arg}: {s}"); _tst++; if (_tst == 1) { Player.Teleport(W(new Vector3(0.6f, 0.7f, 5.3f)), Mathf.DegToRad(RootYawDeg + 180)); if (arg != "talk") { Out(); _him!.PartyWait = true; } }
        switch (arg)
        {
            case "shot": if (_tst < 30 && _him is { IsDead: false }) { _spare = 0; _him.Health = 100; _him.TakeBullet(20); } if (_tst % 6 == 0) P(Describe()); break;
            case "kill": if (_tst == 2) { int lived = 0; for (int i = 0; i < 200; i++) { _spare = 0; if (Lucky(null, true)) lived++; } P($"survives {lived} of 200"); _spare = 0; _him!.Die(); P(Describe()); } break;
            case "crowd": if (_tst == 1) { _used = 13; for (int i = 0; i < 4; i++) { var h = Human(NpcHuman.Kind.Clerk, new Vector3(-1 + i * 0.7f, 0, 7.8f), 0, "Clerk " + (char)('A' + i)); h.MakeAutonomous(HumanRole.Scientist, h.GlobalPosition, 2); _row.Add(h); } } _next = Mathf.Min(_next, 3); if (_tst % 4 == 0) P(Describe()); break;
            case "find": _find = Mathf.Min(_find, 1.5f); _him!.PartyWait = false; if (_tst % 5 == 0) P(Describe()); break;
            case "me": if (_tst > 2 && _tst < 40) { Player.Injuries = Mathf.Min(Player.Injuries, 1) + 0.3f; } if (_tst % 8 == 0) P(Describe()); break;
            case "yours": if (_tst == 3) { _used = 12; Yours(Player); } if (_tst < 6) P(Describe()); break;
            case "toss": if (_tst % 5 == 1) Toss(); if (_tst < 14) P(Describe()); break;
            default: if (_tst == 2) Talk(); if (_tst == 4) Out(); if (_tst % 8 == 0) P(Describe()); break;
        }
    }

    const string DocText = "Item #: SCP-181\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-181 is kept in a standard solitary cell, and treated as any other Class-D is, except that he isn't sent to be terminated at the end of the month. (It was tried. The form was lost.) Tests involving him must be booked two weeks ahead so that the medical wing can be told. Staff on this corridor take the stairs one at a time and hold the rail.\n\nDescription: SCP-181 is a male human, formerly D-class, before that a guest of the State of Nevada for casino fraud, and never shown to have cheated at anything. Things go well for him. Asked to toss a coin fifty times, he gets fifty heads or near it. Asked for a seven, he rolled twenty-five in a row. Dealt a hand from a shuffled pack, he had all thirteen hearts and was pleased about it.\n\nHe came to our notice by cleaning SCP-075's enclosure three times and coming back three times. He has since worn SCP-082's company for a week and gained four kilograms.\n\nSCP-181 isn't aware of any of this. He thinks he's an ordinary man who doesn't let things get to him.\n\nIt isn't free. See the audit.";
    const string Audit = "AUDIT REPORT 181-4\nSubject: accidents to staff, this wing\n\nI was asked to find out why the insurance had gone up.\n\nIn the year before SCP-181 came: 6 accidents.\nIn his first year: 41.\nIn the month of the coin tests: 58.\n\nThey're nothing much, one at a time. A trip. A shelf. A door that shuts early. They happen to whoever is nearest to him, and they happen after something has gone right for him, and the better it went the worse they are. When he walked away from SCP-075 the third time, two guards and a doctor were in the infirmary by the evening. The doctor had been hit by a ceiling.\n\nI put it to the research team that luck isn't being made here. It's being moved.\n\nThey asked if I'd like to meet him. I said I'd rather not. I've slipped on the steps on the way out anyway.\n\nRecommendation: leave him alone in a room, with nothing to win.";
}
