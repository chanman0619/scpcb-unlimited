using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-126 "Invisible Friend" (unknown author, rewritten by Aelanna). User-approved card 2026-12-22. HCZ Level 3: a furnished cell with
/// acoustic sensors, and an operator's desk with a sound map. A woman nobody can see or touch: a voice, and heels. Asked to come along she
/// goes ahead and tells you what is in the next room. Nothing can hurt her, but monsters hear her: ask her to hush. Shut doors stop her.
/// She drifts off the subject, changes language, and doesn't care for spiders. The longer you talk the more you mind being without her;
/// asking her to go home ends that.
/// </summary>
public sealed class Scp126 : AnnexModule
{
    public override string Number => "126";
    public override string Title => "Invisible Friend";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.4f;
    public override float Depth => 11.6f;
    public override int EntranceKey => 3;   // no clearance given: Euclid default, Level 3

    const float H = 2.8f, Zc = 4.0f; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    enum Mode { Cell, Follow, Wait, Home }

    Node3D _her = null!; Mode _mode = Mode.Cell; PlayerController? _with; float _hush, _t, _step, _talk = 20, _scout = 6, _sp; Vector3 _goal; readonly AnnexWorld.Walker _walk = new() { Lifts = true }; int _leg, _line, _lang, _topic; string _toldWhat = "";
    readonly List<(MeshInstance3D m, Vector2 at)> _lamps = new(); readonly List<(Vector2 at, float t)> _heard = new(); StandardMaterial3D _on = null!, _off = null!; bool _met;
    float _bond, _apart;          // each player's own

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.9f, -0.15f, 6.2f), new Vector3(-1.9f, 1.0f, 11.2f));
    public override float? PhotoFov => 46;

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg"); var wood = AnnexKit.Mat("wood.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Zc), new Vector3(hw, 0, Zc), H, wall, new AnnexKit.Hole(0.9f, 2.2f, 1.0f, 2.0f, true), new AnnexKit.Hole(hw + 1.9f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(1.9f, 0, Zc), 0, 3).AutoClose = false;
        Kit.Light(new Vector3(0, H - 0.15f, 1.9f), new Color(1f, 0.97f, 0.92f), 0.8f, 6); Kit.Light(new Vector3(0, H - 0.15f, 7.6f), new Color(1f, 0.92f, 0.82f), 0.85f, 7);
        // the cell as she asked for it: a bed, a dresser, a mirror (nobody has liked to ask), pictures to talk about
        Model("bed122", new Vector3(-hw + 0.75f, 0, Depth - 1.2f), 0, true); Model("vanity126", new Vector3(1.2f, 0, Depth - 0.35f), 0, true); Model("wardrobe134", new Vector3(hw - 0.35f, 0, 9.4f), 90, true);
        Model("easel126", new Vector3(-hw + 0.8f, 0, 6.2f), -90, true); Model("sofa126", new Vector3(hw - 0.55f, 0, 6.9f), 90, true);
        Model("rug126", new Vector3(0, 0, 7.6f), 0); Model("teatable126", new Vector3(2.2f, 0, 6.9f), 90, true); Model("floorlamp126", new Vector3(3.35f, 0, 5.45f), 0, true); Kit.Light(new Vector3(3.2f, 1.75f, 5.6f), new Color(1f, 0.8f, 0.52f), 0.4f, 3.2f, false, false);
        for (int i = 0; i < 3; i++) WallMount(Model("frame126_" + i, new Vector3(-hw + 0.004f, 1.52f, 7.4f + i * 0.7f), -90), "126 drawing" + i);
        Model("recorder126", new Vector3(-hw + 0.24f, 0, 1.3f), -90, true);
        var sh = new Vector3(0.0f, 1.5f, Depth - 0.14f); Kit.Box(sh + new Vector3(-0.35f, 0, 0), new Vector3(1.1f, 0.03f, 0.24f), wood, 1f, false); var rng = new Random(126);
        for (int i = 0; i < 17; i++) { float h = 0.17f + (float)rng.NextDouble() * 0.08f; Kit.Box(sh + new Vector3(-0.85f + i * 0.043f, 0.016f + h / 2, 0.01f), new Vector3(0.036f, h, 0.15f), AnnexMesh.Solid(Color.FromHsv((float)rng.NextDouble(), 0.4f, 0.22f + (float)rng.NextDouble() * 0.25f), 0.95f), 1f, false); }
        foreach (var (x, z) in new[] { (-2.2f, 5.2f), (1.4f, 5.6f), (-1.2f, 9.6f), (2.4f, 10.6f) }) Model("sensor126", new Vector3(x, H - 0.004f, z), 0);
        // the operator's side: a sound map of the cell, lamps where something was heard
        Model("desk", new Vector3(-1.7f, 0, Zc - WallT / 2 - 0.45f), 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-1.6f, 0, Zc - 1.5f), 175, 1f, true); var bd = new Vector3(-1.7f, 0.98f, Zc - WallT / 2 - 0.22f);
        Kit.Box(bd, new Vector3(0.66f, 0.38f, 0.06f), AnnexModels12.Dark, 1f, false); _on = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.6f, 0.15f), EmissionEnabled = true, Emission = new Color(1f, 0.5f, 0.1f), EmissionEnergyMultiplier = 1.6f }; _off = AnnexMesh.Solid(new Color(0.2f, 0.13f, 0.06f), 0.6f);
        for (int y = 0; y < 6; y++) for (int x = 0; x < 7; x++) { var m = AnnexMesh.Cyl(Root, bd + new Vector3((x - 3) * 0.082f, (y - 2.5f) * 0.055f, -0.032f), 0.011f, 0.008f, _off, new Vector3(90, 0, 0), 14); _lamps.Add((m, new Vector2((x + 0.5f) / 7, (y + 0.5f) / 6))); }
        WallMount(Kit.Plate("ACOUSTIC MAP - CELL 126", new Vector3(-1.7f, 2.32f, Zc - WallT / 2 - 0.004f), 180, 0.8f, AnnexPlates.Style.Steel), "126 map");
        Doc("Document SCP-126", DocText, new Vector3(-2.15f, 0.79f, Zc - WallT / 2 - 0.62f)); Doc("SCP-126 Operator's Notes", Notes, new Vector3(-1.2f, 0.79f, Zc - WallT / 2 - 0.62f));
        WallMount(Kit.Plate("SHE HEARS YOU. BE POLITE.\nASK. THEN ASK AGAIN, NICELY.", new Vector3(0.7f, 2.32f, Zc - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.White), "126 polite");

        _her = new Node3D { Name = "SCP126", Position = new Vector3(0.2f, 0, 7.8f) }; Root.AddChild(_her); if (Annex.PhotoMode) return;
        _her.Reparent(A, true); AnnexRoomSync.Spawned.Add(_her); _goal = _her.GlobalPosition; _walk.Door = d => d.Open;
        var face = new Node3D { Name = "Voice", Position = new Vector3(0, 1.45f, 0) }; _her.AddChild(face); var c = Click(face, 2.6f, Talk); c.Roams = true; c.Half = new Vector3(0.24f, 0.42f, 0.24f);
        var th = NpcHuman.AddThreat(_her, false, null, () => true); th.Label = "126"; th.Nav = true;
        AnnexEffects.Debuffs.Add(() => _bond < 25 ? null : ("lonely", _bond > 70 ? "Can't do without her" : "Attached to someone", _apart > 0 && _bond > 50, Mathf.Clamp(_bond / 100, 0, 1))); AnnexEffects.CuredAll += () => { _bond = 0; _apart = 0; };
    }

    // ---------------------------------------------------------------- her voice

    /// <summary>She says something: heard round her by people and by whatever else is listening.</summary>
    void Voice(string text, float secs = 5, bool whisper = false)
    {
        if (Player.CantHear) return; Sfx.Play3D(_her, AnnexMesh.AssetPath($"voice126_{Rng.Next(4)}.wav"), whisper ? 4 : 9, whisper ? 0.25f : 0.6f);
        foreach (var p in Players.All) if (Players.Usable(p, false) && !p.CantHear && p.GlobalPosition.DistanceTo(_her.GlobalPosition) < 9) using (Players.FocusOn(p)) Messages.Show((whisper ? "(Whispering) \"" : "\"") + text + "\"", 70 * secs);
        NpcHuman.Noise(_her.GlobalPosition, whisper ? 1.5f : 11); _talk = Rnd(28, 60); Heard(); if (Log) GD.Print($"[126] {(whisper ? "whispers" : "says")}: {text}");
    }
    void Heard() { var l = L(_her.GlobalPosition); if (InsideLocal(l) && l.Z > Zc) _heard.Add((new Vector2(l.X / Width + 0.5f, (l.Z - Zc) / (Depth - Zc)), 1)); }

    static readonly string[] Chat =
    {
        "Do you think a painting minds being looked at? I never can decide. I'd mind the other thing more, I think.", "I had the most marvellous thought just now, and it's gone. It had a river in it.", "You walk like somebody with a stone in his shoe. Is it a stone? Is it a metaphor?",
        "If nobody can see you, are you somewhere? The doctors write that down every time I ask, and never say.", "Moss. I've been meaning to say it all day. Moss is terribly underrated.", "I knew a joke about a philosopher and a horse. The horse was funnier.",
        "There was a house, once. They said it was haunted. I thought, how exciting, by whom?", "You know, I read that whole shelf and I couldn't turn a single page. It takes such patience, finding readers.",
    };
    static readonly string[] Foreign = { "Regardez-moi ça... non, pardon. English. Where was I?", "Das ist aber ein langer Flur. It's a long corridor, I said.", "Que silêncio... I'm sorry, was that Portuguese? It comes and goes.", "Ay, qué frío hace aquí. It's cold, isn't it? I mean, I suppose it is.", "...I don't know what language that was. I've never known. It's a nice one, though." };

    void Talk()
    {
        if (Annex.PhotoMode) return; _bond = Mathf.Min(100, _bond + (_met ? 5 : 8));
        if (!_met) { _met = true; A.Ui.ShowDialog("Voice", "Oh! You can tell where I am. Hardly anybody can, they talk to the wardrobe. Hello! Are you new? You sound new.", new[] { "Hello. Who's there?" }, _ => Menu("Me, as far as I know. They've got a number for it. Come in, sit, mind the easel. Was it something you wanted?")); return; }
        Menu(_mode == Mode.Follow ? "Yes? I'm here. A bit to your left." : _bond > 60 ? "There you are! I was only just thinking about you." : "Hello again.");
    }

    void Menu(string text)
    {
        bool fol = _mode == Mode.Follow; var me = Player;
        A.Ui.ShowDialog("SCP-126", text, new[] { fol ? "Would you wait here, please?" : "Would you come with me, please?", _hush > 0 ? "You can talk again." : "Could you be quiet for a while, please?", "What's round here?", "(Talk with her.)", "Would you go home now, please?", "(Leave it there.)" }, i =>
        {
            if (Log) GD.Print($"[126] asked {i}, bond {_bond:0}");
            switch (i)
            {
                case 0:
                    if (fol) { _mode = Mode.Wait; _goal = _her.GlobalPosition; Voice("Here? All right. I'll count the ceiling."); }
                    else { _mode = Mode.Follow; _with = me; _apart = 0; Voice("A walk! Oh, yes. I'll go ahead and tell you what's there, shall I? You'll have to get the doors."); }
                    break;
                case 1: if (_hush > 0) { _hush = 0; Voice("Oh, thank goodness."); } else { _hush = 150; Voice("Quiet as anything. You won't even know.", 4, true); } break;
                case 2: _scout = 0; _toldWhat = ""; Scout(true); break;
                case 3: _bond = Mathf.Min(100, _bond + 9); Menu(Chat[_topic++ % Chat.Length]); break;
                case 4: _mode = Mode.Home; _with = null; Voice(_bond > 50 ? "Oh. ...Yes. Yes, of course. You'll be busy. It was a lovely walk." : "Home? All right. It was nice to get out."); Part(); break;
            }
        });
    }
    /// <summary>She's been asked to go: it hurts once, and is over.</summary>
    void Part() { if (_bond > 25) { Player.Sanity -= _bond * 7; Say("You feel it at once: a room with nobody in it. It'll pass.", 6); } _bond = Mathf.Min(_bond, 20); _apart = 0; }

    // ---------------------------------------------------------------- what's ahead

    /// <summary>What she finds round the next corner: told once each, by where it is from the one she walks with.</summary>
    void Scout(bool asked)
    {
        var who = asked ? Player : _with; if (who == null) return; Node3D? best = null; float bd = 26; string kind = "";
        void Try(Node3D n, string k) { if (!GodotObject.IsInstanceValid(n) || !n.IsVisibleInTree() || Mathf.Abs(n.GlobalPosition.Y - who!.GlobalPosition.Y) > 3) return; float d = n.GlobalPosition.DistanceTo(who.GlobalPosition); if (d < bd && d > 4 && !AnnexWorld.Clear(A, who.GlobalPosition + Vector3.Down * 0.6f, n.GlobalPosition + Vector3.Down * 0.6f)) { bd = d; best = n; kind = k; } }
        foreach (var m in AnnexVoid.Monsters(A)) if (!AnnexVoid.Holds(m)) Try(m, m switch { Npc173 => "a statue, I think, and it's facing this way. It doesn't sound like anything at all", Npc106 => "an old man, and the floor is going bad under him", Npc049 => "a gentleman in a beak. He's humming", Npc096 => "somebody sobbing with their face in their hands. Please don't look at them", Npc939 => "something big, breathing in and in, and it said hello in somebody else's voice", _ => "somebody who isn't well, and isn't standing right" });
        foreach (var t in NpcHuman.AnnexThreats) if (t.Hostile && t.IsActive) Try(t.Node, "something I don't like at all. I couldn't tell you what it was");
        if (best == null) foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && h.Visible) Try(h, h.Type == NpcHuman.Kind.Guard ? "a man with a gun. His boots squeak" : h.Type == NpcHuman.Kind.ClassD ? "somebody in orange, talking to himself" : "somebody in a white coat, being sick with nerves");
        bool w = _hush > 0;
        if (best == null) { if (asked || _hush <= 0 && Rng.Next(4) == 0 && _toldWhat != "clear") { _toldWhat = "clear"; Voice("Nobody. Just the lights humming.", 4, w); } return; }
        string id = best.Name + kind; if (!asked && id == _toldWhat) return; _toldWhat = id;
        var to = who.GlobalBasis.Inverse() * (best.GlobalPosition - who.GlobalPosition); float ang = Mathf.RadToDeg(Mathf.Atan2(to.X, -to.Z)); string side = Mathf.Abs(ang) < 35 ? "Straight ahead" : Mathf.Abs(ang) > 145 ? "Behind us" : ang > 0 ? "To the right" : "To the left";
        Voice($"{side}, {(bd < 9 ? "very close" : bd < 17 ? "round the corner" : "a good way off")}: {kind}.", 7, w);
    }

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; if (_hush > 0) _hush -= dt;
        if (_with != null && !Players.Usable(_with, false)) { _with = null; _mode = Mode.Home; }
        var at = _her.GlobalPosition; float want = 1.5f;
        switch (_mode)
        {
            case Mode.Cell: if (_goal.DistanceTo(at) < 0.4f && Rng.Next(400) == 0) _goal = W(new Vector3(Rnd(-1.8f, 1.8f), 0, Rnd(5.2f, 9.8f))); break;
            case Mode.Follow when _with is { } w:
                var feet = w.GlobalPosition with { Y = w.GlobalPosition.Y - 0.66f }; float d = feet.DistanceTo(at);
                // a little ahead of whoever she's with, while they walk; beside them when they stop
                if ((_sp -= dt) <= 0) { _sp = 0.5f; var ahead = feet + (-w.GlobalBasis.Z with { Y = 0 }).Normalized() * (w.CurrSpeed > 0.005f ? 4.5f : 1.3f) + w.GlobalBasis.X * 0.8f; _goal = AnnexWorld.Clear(A, feet, ahead) ? ahead : feet + w.GlobalBasis.X * 0.7f; }
                want = d > 10 ? 5 : d > 4 ? 3.2f : 1.8f;
                if ((_scout -= dt) <= 0) { _scout = Rnd(7, 12); Scout(false); }
                break;
            case Mode.Home: _goal = W(new Vector3(0.2f, 0, 7.8f)); want = 2.2f; if (at.DistanceTo(_goal) < 1) _mode = Mode.Cell; break;
        }
        if (new Vector2(_goal.X - at.X, _goal.Z - at.Z).Length() > 0.3f)
        {
            var nx = _walk.Advance(A, at, AnnexWorld.Via(this, at, _goal, new Vector2(1.9f, Zc)), want * dt, ft); float moved = new Vector2(nx.X - at.X, nx.Z - at.Z).Length(); _her.GlobalPosition = nx; _step += moved;
            if (_step > 0.68f) { _step = 0; Sfx.Play3D(_her, AnnexMesh.AssetPath($"heel126_{(_leg ^= 1)}.wav"), _hush > 0 ? 4 : 9, _hush > 0 ? 0.2f : 0.55f); Heard(); if (_hush <= 0 && _mode == Mode.Follow) NpcHuman.Noise(nx, 4); }
        }
        if ((_talk -= dt) <= 0) { _talk = Rnd(30, 70); if (_hush <= 0 && Players.NearestDistance(at) < 8 && !A.Ui.DialogOpen) using (Players.FocusOn(Players.Nearest(at))) Voice(Rng.Next(4) == 0 ? Foreign[_lang++ % Foreign.Length] : Rng.Next(9) == 0 ? "Is that a spider? Tell me that isn't a spider. I can't be bitten, I know that, thank you, it doesn't help." : Chat[_line++ % Chat.Length], 6); }
        for (int i = _heard.Count - 1; i >= 0; i--) { var h = _heard[i]; h.t -= dt * 0.9f; if (h.t <= 0) _heard.RemoveAt(i); else _heard[i] = h; }
        foreach (var (m, p) in _lamps) { bool on = _heard.Any(h => new Vector2((h.at.X - p.X) * 7, (h.at.Y - p.Y) * 6).Length() < 0.4f + h.t * 0.75f); var mt = on ? _on : _off; if (m.MaterialOverride != mt) m.MaterialOverride = mt; }
    }

    public override void PlayerTick(float ft)
    {
        float dt = ft / 70f; if (Player.KillTimer < 0 || _bond <= 0 || Annex.PhotoMode) return; float d = Player.GlobalPosition.DistanceTo(_her.GlobalPosition); bool near = d < 9;
        if (near && !Player.CantHear) { _bond = Mathf.Min(100, _bond + dt * 0.12f); if (_apart > 0) { _apart = 0; if (_bond > 50) Say("There she is.", 3); } } else _bond = Mathf.Max(0, _bond - dt * 0.02f);
        if (_bond < 40) return; float k = (_bond - 40) / 60;
        if (near) { A.Ui.Tint(new Color(1f, 0.72f, 0.4f, 0.05f + 0.07f * k)); Player.Sanity = Mathf.Min(0, Player.Sanity + dt * 6); return; }
        // without her: slower to get your breath back, and it wears
        _apart += dt; if (_apart > 15) { if (Player.Sanity > -120 - 260 * k) Player.Sanity -= ft * 1.25f; if (Player.Stamina is > 0 and < 99) Player.Stamina -= ft * 0.05f * (0.5f + k); }
        if (_apart > 20 && _apart - dt <= 20) Say("You keep listening for heels. It's only sensible to go back and see that she's all right.", 6);
    }

    public override string[] Afflictions => new[] { "_bond", "_apart" };
    public override string[] PerPlayer => new[] { "_bond", "_apart" };
    public override void SaveLive(Dictionary<string, string> into) { var p = _her.GlobalPosition; into["Annex126.s"] = FormattableString.Invariant($"{(int)_mode};{p.X:0.00};{p.Y:0.00};{p.Z:0.00};{_hush:0};{(_met ? 1 : 0)}"); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex126.s", out var s) || s.Split(';') is not { Length: 6 } f) return; float N(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
        _mode = (Mode)(int)N(0); _with = _mode == Mode.Follow ? Player : null; _her.GlobalPosition = _goal = new Vector3(N(1), N(2), N(3)); _hush = N(4); _met = N(5) > 0;
    }
    public override string Describe() => $"{_mode} at {L(_her.GlobalPosition):0.0} hush {_hush:0} bond {_bond:0} apart {_apart:0} lamps {_lamps.Count(l => l.m.MaterialOverride == _on)}";

    int _tst; NpcHuman? _tn;
    public override int StepTest => 20;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 126 {arg}: {s}");
        _tst++;
        if (_tst == 1) { Player.Teleport(W(new Vector3(0.2f, 0.7f, 6.4f)), Mathf.DegToRad(RootYawDeg + 180)); _met = true; }
        switch (arg)
        {
            case "talk": if (_tst == 2) P(A.PressAt(_her.GlobalPosition + Vector3.Up * 1.45f) + $" dialog {A.Ui.DialogOpen}"); break;
            case "follow":
                if (_tst == 1) foreach (var d in Facility.Doors.Where(d => InsideLocal(L(d.GlobalPosition), 0.5f))) d.Open = true;
                if (_tst == 2) { _mode = Mode.Follow; _with = Player; Player.Teleport(W(new Vector3(0, 0.7f, -1.8f)), Mathf.DegToRad(RootYawDeg)); _tn = Human(NpcHuman.Kind.Guard, new Vector3(-2, 0, 2), 0, "Guard"); _tn.State = 99; } if (_tst is 6 or 12) P(Describe()); if (_tst == 13) { _toldWhat = ""; _scout = 0; } break;
            case "door": if (_tst == 1) { foreach (var d in Facility.Doors.Where(d => InsideLocal(L(d.GlobalPosition), 0.5f))) d.SnapClosed(); _mode = Mode.Follow; _with = Player; Player.Teleport(W(new Vector3(0, 0.7f, -1.8f)), 0); } if (_tst == 15) P("doors shut: " + Describe()); break;
            case "part": if (_tst == 1) _bond = 90; if (_tst == 2) Player.Teleport(W(new Vector3(0, 0.7f, -14f)), 0); if (_tst is 3 or 19) P(Describe() + $" sanity {Player.Sanity:0} stamina {Player.Stamina:0}"); break;
        }
    }

    const string DocText = @"Item #: SCP-126

Object Class: Euclid

Special Containment Procedures: SCP-126 lives in a standard humanoid cell for Euclid-class entities. Acoustic sensors are fitted in the cell and along the whole wing.

If she is heard outside the cell, staff are to ask her, firmly and politely, to go back.

Everybody assigned to SCP-126 is seen by a psychologist at intervals. Class B amnestics are given to those who have become attached.

Description: SCP-126 is invisible and can't be touched. She is known by her voice, which is a woman's, and by her footsteps: heels, on somebody of 55 to 60 kilograms.

Closed doors stop her. We don't know why. She doesn't either.

She is friendly and will do as she is asked, if she remembers. She is easily distracted. She likes art, nature and philosophy, and people who make her laugh. She has asked for a bed, a dresser and a mirror, and has been given them.

She speaks English, French, German, Portuguese and Spanish, and at least three languages nobody has been able to name.

People who spend a long time with her come to feel that they have known her for years. They begin to neglect other things: friends, meals, sleep.

She was found in a house that was said to be haunted.

Addendum: She is slightly afraid of spiders. She would like to help.";

    const string Notes = @"OPERATOR'S NOTES

The lamps show where something was heard. If they're lit in a line, she's pacing. If one lamp blinks, she's talking to the easel again.

She isn't trying to escape. She heard something interesting.

DO say please.
DON'T say 'the subject'. She asks what the subject is, and then you're there for an hour.

If you take her anywhere: remember that she can't be hurt, and YOU can. Everything in this building that hunts by ear can hear her. She'll hush if you ask.

And when you're done, ask her to go home. Do it even if you don't want to. Especially if you don't want to.

(I've put in for a transfer. It's fine. I'm fine. She said she understood. - K.)";
}
