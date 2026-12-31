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
/// SCP-191 "Cyborg Child" (DrClef and Sylocat). User-approved card 2026-12-22, TALK ONLY: a girl who was taken apart and put back by somebody who shouldn't have been let near her,
/// and who can't speak any more. She's in a plain room behind a window, sitting on her bed with her side to it. There's a computer on this side that she can write on. Short words
/// work best, and over a few visits she says a little more. A present goes through the hatch, and ends up by her bed.
/// She's a child: nothing can hurt her, nothing gets in, nobody takes her anywhere, and what was done to her isn't described. She opens no doors and looks through no cameras.
/// </summary>
public sealed class Scp191 : AnnexModule
{
    public override string Number => "191";
    public override string Title => "Cyborg Child";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 7.0f;
    public override float Depth => 10.6f;
    public override int EntranceKey => 2;   // Safe, and no level named in the article

    const float H = 3.0f, Z1 = 4.4f; static readonly Vector3 Bed = new(-0.35f, 0, 9.75f), Seat = Bed + new Vector3(-0.1f, 0.25f, -0.02f), Desk = new(-1.5f, 0, Z1 - 0.52f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Seat + new Vector3(-1.25f, -0.7f, -1.0f), Seat + new Vector3(0, 0.27f, 0)); public override float? PhotoFov => 34;
    static readonly string[] Gifts = { "globe191", "rabbit191", "musicbox191" }, GiftNames = { "The snow globe", "The rabbit", "The music box" };
    DoorNode _door = null!; Node3D _her = null!, _head = null!; Label3D _text = null!; readonly Node3D?[] _given = new Node3D?[3], _crate = new Node3D?[3]; Node3D? _hatchGift; AudioStreamPlayer3D? _tune;

    /// <summary>How well she knows you: a visit counts when you've been away for a bit.</summary>
    int _trust, _gifts, _lines; float _since = 999, _wait, _headTo, _headNow, _hatchT = -1, _tuneIn = 30, _t; int _going = -1; string _shown = "", _want = ""; float _typed; string? _answer; readonly HashSet<string> _asked = new();

    // ---------------------------------------------------------------- writing to her

    void Ask()
    {
        if (_wait > 0 || _typed < _want.Length) { Say("The cursor's moving. She's still writing.", 3); return; }
        if (_since > 90) { if (_lines > 0 || _trust == 0) _trust = Mathf.Min(4, _trust + 1); _lines = 0; } _since = 0;
        A.Ui.Prompt("WRITE TO HER (short words)", "", s => { s = (s ?? "").Trim(); if (s.Length == 0) return; if (s.Length > 60) s = s[..60]; Hear(s); });
    }
    void Hear(string s)
    {
        _lines++; _since = 0; _answer = Reply(s.ToLowerInvariant()); _wait = 1.6f + Rnd(0, 1.2f); Fx("look", 1); Write("> " + s.ToUpperInvariant(), true); if (Log) GD.Print($"[191] trust {_trust} '{s}' -> '{_answer}'");
    }
    static bool Any(string[] w, params string[] k) => w.Any(k.Contains);
    string Once(string key, params string[] says) { bool again = !_asked.Add(key + "/" + says.Length); int i = again ? says.Length - 1 : 0; return says[i]; }
    /// <summary>What she writes back. She answers what she likes, in as few words as she can; some of it only once she knows you.</summary>
    string Reply(string s)
    {
        var w = new string(s.Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) return "?";
        if (w.Length > 7) return Of("too many", "slow down please", "small words");
        if (Any(w, "stupid", "ugly", "freak", "monster", "robot", "die", "kill", "hate", "shut")) return Once("rude", "no", "i dont talk to that");
        if (Any(w, "hi", "hello", "hey", "hiya", "morning", "evening")) return _trust < 2 ? "hello" : _trust < 4 ? "hello again" : "hello. i hoped it was you";
        if (Any(w, "bye", "goodbye", "goodnight", "night", "later")) return _trust < 3 ? "bye" : "bye. come back";
        if (Any(w, "door", "doors", "open", "camera", "cameras", "unlock", "escape", "code", "card", "keycard", "hack")) return Once("doors", "no. i am not allowed. and i dont want to", "still no");
        if (Any(w, "out", "leave", "outside", "with", "come")) return _trust < 3 ? "no thank you" : "no thank you. its loud out there. is there grass?";
        if (Any(w, "grass", "sun", "sky", "tree", "trees", "park")) return "i remember grass. it itches";
        if (Any(w, "name", "called")) return _trust < 3 ? "191" : "i had one. im keeping it for me";
        if (Any(w, "hurt", "hurts", "pain", "sore", "ache")) return _trust < 2 ? "im well" : _trust < 4 ? "only when its cold" : "not so much now. thank you for asking. they ask with a form";
        if (Any(w, "sad", "cry", "crying", "lonely", "alone")) return _trust < 2 ? "im well" : _trust < 4 ? "sometimes. its quiet" : "a bit less when you write";
        if (Any(w, "who", "doctor", "did", "made", "happened", "happen", "why")) return _trust < 3 ? "dont want to" : Once("who", "a man. he said it would be better than before. he is gone. next question", "next question please");
        if (Any(w, "mum", "mom", "mother", "dad", "father", "parents", "family", "home", "house")) return _trust < 3 ? "..." : "there was a yellow kitchen. thats all i kept";
        if (Any(w, "computer", "computers", "machine", "talk", "speak", "voice", "how") && Any(w, "computer", "computers", "machine", "talk", "speak", "voice")) return _trust < 2 ? "it writes what i think. only when i want" : "i cant say it so i think it. the computer is nice about it. people finish my words";
        if (Any(w, "old", "age", "birthday")) return _trust < 3 ? "dont know" : "nine. or i was. do they still count?";
        if (Any(w, "eat", "food", "hungry", "dinner", "lunch", "cake", "drink")) return _trust < 2 ? "i use the plug" : "i use the plug. it tastes like nothing. i miss toast";
        if (Any(w, "toast", "jam", "butter")) return "the smell was the best bit";
        if (Any(w, "sleep", "dream", "dreams", "tired", "bed")) return _trust < 3 ? "i sleep ok" : "i dream in both. the computer ones have no colours but they never go wrong";
        if (Any(w, "guard", "guards", "glass", "staff", "people")) return "the tall guard does crosswords out loud. i know 14 down. i havent told him";
        if (Any(w, "crossword", "down", "14")) return "OTTER";
        if (Any(w, "scared", "afraid", "fear", "frightened")) return _trust < 3 ? "no" : "of drills. the noise. they mend things on tuesdays";
        if (Any(w, "game", "play", "toy", "toys", "fun")) return _gifts > 0 ? "i play with what you gave me. when nobody is looking" : "i dont have any";
        if (Any(w, "globe", "snow")) return Has(0) ? "it snows when i want. you gave me the weather" : "whats that?";
        if (Any(w, "rabbit", "bunny")) return Has(1) ? "he has one ear that listens and one that doesnt" : "i like rabbits";
        if (Any(w, "music", "box", "song", "sing")) return Has(2) ? "i turn it at night. slowly so it lasts" : "is there music?";
        if (Any(w, "present", "gift", "gifts")) return _gifts == 0 ? "for me?" : "thank you. they are by my bed. i counted them";
        if (Any(w, "thanks", "thank", "please", "sorry", "nice", "good", "love", "friend", "friends")) return _trust < 2 ? "ok" : _trust < 4 ? "you are ok" : "you are my friend i think. i havent got a form for it";
        if (Any(w, "you", "ok", "okay", "fine", "well", "feel", "feeling")) return _trust < 2 ? "im well" : _trust < 4 ? "im well. really a bit" : "today is a good one";
        if (Any(w, "yes", "no", "maybe")) return "ok";
        if (_lines >= 3 && _trust >= 2 && _asked.Add("turn")) return "is it raining? nobody says"; if (_trust >= 3 && _asked.Add("turn2")) return "what is your favourite word? mine is small";
        return Of("i dont know", "?", "say it smaller", "ok");
    }
    static string Of(params string[] s) => s[Rand(0, s.Length - 1)];
    bool Has(int i) => (_gifts & 1 << i) != 0;
    void Write(string s, bool now = false) => Fx("pc", s.Select(c => (float)c).Prepend(now ? 1f : 0f).ToArray());

    // ---------------------------------------------------------------- presents

    void Crate()
    {
        var left = Enumerable.Range(0, 3).Where(i => !Has(i) && i != _going).ToList(); if (left.Count == 0) { Say("The box is empty. There's a list in the bottom of it: \"FOR 191. ONE AT A TIME. LET HER ASK.\" All three are crossed off.", 7); return; } if (_going >= 0) { Say("The hatch is still full. One at a time.", 3); return; }
        A.Ui.ShowDialog("", "A box of things people have brought in for her. There's a note on it: ONE AT A TIME.", left.Select(i => GiftNames[i]).Append("Leave them").ToArray(), k => { if (k < 0 || k >= left.Count) return; Give(left[k]); });
    }
    void Give(int i) { _going = i; _hatchT = 0; Fx("gift", i, 0); Say(i switch { 0 => "You put the snow globe in the hatch. There's a small house in it, with the lights on.", 1 => "You put the rabbit in the hatch. One of its ears won't stay up.", _ => "You put the music box in the hatch, and shut it, and it plays one note." }, 5); if (Log) GD.Print($"[191] gift {i}"); }
    void Set(int i, int where)   // 0 in the hatch, 1 hers, 2 in the box
    {
        if (_crate[i] is { } c) c.Visible = where == 2; if (_given[i] is { } g) g.Visible = where == 1; if (where == 0) { _hatchGift?.QueueFree(); _hatchGift = Model(Gifts[i], HatchAt + new Vector3(-0.08f, 0.025f, 0), 0); } else if (_hatchGift != null && where == 1) { _hatchGift.QueueFree(); _hatchGift = null; }
    }

    // ---------------------------------------------------------------- every tick

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _since += dt; Show(dt); if (Annex.PhotoMode) return;
        if (_wait > 0 && (_wait -= dt) <= 0 && _answer is { } a) { Write("\n" + a); SayNear(W(Desk + new Vector3(0, 1, 0)), $"191: \"{a}\"", 4 + a.Length * 0.05f); _answer = null; }
        if (_headTo > 0 && _since > 14) Fx("look", 0);
        // it goes over when you aren't staring at the hatch, and by then she's back where she was
        if (_going >= 0 && (_hatchT += dt) > 5 && (!Sees(Seat, 9) || LookAt(Seat) < 0.86f || _hatchT > 16)) { int i = _going; _gifts |= 1 << i; _going = -1; _trust = Mathf.Min(4, _trust + 1); Fx("gift", i, 1); _answer = i switch { 0 => "it has a house in it", 1 => "he is soft. thank you", _ => "it plays. i turned it. thank you" }; _wait = 2.5f; _since = 0; Fx("look", 1); Write("", true); }
        if (Has(2) && (_tuneIn -= dt) <= 0) { _tuneIn = Rnd(70, 130); if (PlayerInside) Fx("tune"); }
    }
    public override void JoinerTick(float dt) => Show(dt);
    void Show(float dt)
    {
        _t += dt; if (_typed < _want.Length) { int was = (int)_typed; _typed = Mathf.Min(_want.Length, _typed + dt * 9); if ((int)_typed != was && PlayerInside) Sound(AnnexMesh.AssetPath("key168.wav"), Desk + new Vector3(0, 1, 0), 2.4f); }
        string s = _want[..(int)_typed] + (_t % 1f < 0.5f ? "_" : " "); if (s != _shown) { _shown = s; _text.Text = s; } if (!PlayerInside) return;
        _headNow = Mathf.MoveToward(_headNow, _headTo, dt * 0.7f); _head.RotationDegrees = new Vector3(8 - 9 * _headNow + 1.4f * Mathf.Sin(_t * 0.5f), -34 * Mathf.SmoothStep(0, 1, _headNow) + 3 * Mathf.Sin(_t * 0.31f), 0); _her.Scale = new Vector3(1, 1 + 0.006f * Mathf.Sin(_t * 1.5f), 1);
    }
    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "pc": var s = new string(a.Skip(1).Select(c => (char)(int)c).ToArray()); if (a[0] > 0) { _want = s; _typed = s.Length; } else { _want += s; } break;
            case "look": _headTo = a[0]; break;
            case "gift": Set((int)a[0], (int)a[1]); if (a.Length < 3) Sound("SFX\\Interact\\PickItem0.ogg", HatchAt, 4); break;
            case "tune": if (_tune == null || !GodotObject.IsInstanceValid(_tune)) _tune = Sound(AnnexMesh.AssetPath("tune191.wav"), Bed + new Vector3(1.1f, 0.3f, 0), 5, 0.7f).Player; else _tune.Play(); break;
        }
    }

    // ---------------------------------------------------------------- the rooms

    static readonly Vector3 HatchAt = new(0.55f, 1.0f, Z1);
    public override void Build()
    {
        float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.82f, 0.82f)); Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.72f, 0.74f, 0.74f)), w, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, w, new AnnexKit.Hole(hw + 2.0f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw + 0.24f, 0.62f, 0.975f, 1.33f), new AnnexKit.Hole(hw - 2.9f, 2.8f, 1.42f, 2.42f, true)); _door = Door(new Vector3(2.0f, 0, Z1), 0, 2); _door.Vertical = true; _door.Locked = true;
        Kit.Light(new Vector3(-1.2f, H - 0.12f, 2.3f), new Color(0.95f, 0.97f, 1f), 3.4f, 7f); Kit.Light(new Vector3(2.0f, H - 0.12f, 2.0f), new Color(0.95f, 0.97f, 1f), 2.4f, 6f); Kit.Light(new Vector3(-0.2f, H - 0.12f, 7.4f), new Color(1f, 0.94f, 0.84f), 3.6f, 7.5f); Kit.Light(Bed + new Vector3(0.6f, 1.7f, -1.1f), new Color(1f, 0.87f, 0.68f), 2.6f, 4.2f, false, false);
        // the staff side: the computer under the window, the hatch, the switch for her socket
        Model("desk191", Desk, 0); Kit.Collider(Desk + new Vector3(0, 0.38f, 0), new Vector3(1.7f, 0.76f, 0.72f)); var pc = Model("pc191", Desk + new Vector3(-0.2f, 0.755f, 0.06f), 0); _text = (Label3D)pc.FindChild("Text", true, false); ClickBox(Desk + new Vector3(-0.2f, 0.98f, -0.05f), new Vector3(0.24f, 0.24f, 0.28f), 2.2f, Ask); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", Desk + new Vector3(-0.2f, 0, -0.85f), 175, 1f, true);
        Turn(Doc("Document SCP-191", DocText, Desk + new Vector3(0.45f, 0.762f, -0.1f)), 9); Turn(Doc("Dr. Glass on 191", Notes, Desk + new Vector3(0.68f, 0.762f, 0.08f)), -12); Model("hatch191", HatchAt, 0);
        Model("crate191", new Vector3(0.55f, 0.45f, Z1 - 0.38f), 0); Model("cable191", Seat, 0); Kit.Box(new Vector3(0.55f, 0.225f, Z1 - 0.38f), new Vector3(0.6f, 0.45f, 0.4f), AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.52f, 0.4f))); foreach (var (i, x) in new[] { (0, -0.13f), (1, 0.0f), (2, 0.12f) }) { _crate[i] = Model(Gifts[i], new Vector3(0.55f + x, 0.463f, Z1 - 0.38f), i * 7 - 6); } ClickBox(new Vector3(0.55f, 0.6f, Z1 - 0.4f), new Vector3(0.26f, 0.15f, 0.22f), 2.2f, Crate);
        WallMount(Model("cutoff191", new Vector3(hw - 0.004f, 1.45f, 2.9f), 90), "191 cutoff"); ClickBox(new Vector3(hw - 0.1f, 1.45f, 2.9f), new Vector3(0.1f, 0.2f, 0.14f), 2.2f, () => Say(Of("It's the switch for the socket in her room. You have your hand on it, and then you see that both of the guards are looking at you. You take it off again.", "It has a strip of tape across it that says ASK FIRST. It doesn't say who."), 6));
        WallMount(Kit.Plate("SOCKET, 191\nASK FIRST", new Vector3(hw - 0.014f, 1.5f, 2.42f), -90, 0.42f, AnnexPlates.Style.Caution), "191 socket"); WallMount(Kit.Plate("SHORT WORDS. LET HER FINISH.", new Vector3(-1.5f, 2.62f, Z1 - WallT / 2 - 0.014f), 180, 1.1f, AnnexPlates.Style.White), "191 short");
        WallMount(Kit.Plate("TWO GUARDS AND DR. GLASS, TOGETHER,\nOR IT STAYS SHUT.", new Vector3(0.62f, 1.75f, Z1 - WallT / 2 - 0.014f), 180, 0.56f, AnnexPlates.Style.White), "191 door"); Model("chair177", new Vector3(-hw + 0.5f, 0, 1.5f), 65, true);
        foreach (var (n, x, z, y) in new[] { ("Officer Brandt", 2.75f, 1.0f, -40f), ("Officer Nkemelu", -2.75f, 2.7f, 60f) }) { var g = Human(NpcHuman.Kind.Guard, new Vector3(x, 0, z), y, n); g.PostIn(this, y); g.Peaceful = true; bool tall = x > 0; g.CustomTalk = () => A.Ui.ShowDialog(n, tall ? "\"Fourteen down. Playful river animal, five letters.\" The guard looks up. \"She's all right today. Go on, write her something. Not a speech.\"" : "\"We're not here to keep her in. We're here so nobody's clever.\"", new[] { "Can she hear us?", "Has she ever tried to get out?", "I'll leave you to it." }, k => { if (k == 0) Say("\"Every word. She just doesn't like it much. The computer's quieter.\"", 6); if (k == 1) Say("\"Twice through every lock in the building, first week. She was looking for a kitchen. We found her in one. She was looking at the toaster.\"", 8); }); }
        // hers
        Model("futon191", Bed, 0); Kit.Collider(Bed + new Vector3(0, 0.13f, 0), new Vector3(2.0f, 0.26f, 1.12f)); _her = Model("her191", Seat, 68); _head = (Node3D)_her.FindChild("Head", true, false); Kit.Collider(Seat + new Vector3(0, 0.3f, 0), new Vector3(0.45f, 0.62f, 0.5f)); WallMount(Model("socket191", new Vector3(Bed.X - 0.35f, 0.42f, Depth - 0.002f), 0), "191 socket hers");
        Kit.Box(Bed + new Vector3(1.38f, 0.14f, 0.35f), new Vector3(0.5f, 0.28f, 0.36f), AnnexKit.Mat("wood.jpg", new Color(0.66f, 0.55f, 0.42f))); foreach (var (i, x, y) in new[] { (0, -0.15f, 20f), (1, 0.02f, -12f), (2, 0.16f, 15f) }) { _given[i] = Model(Gifts[i], Bed + new Vector3(1.38f + x, 0.28f, 0.33f), y); _given[i]!.Visible = false; }
        WallMount(Kit.Plate("NOTHING THROUGH THE WALLS ON TUESDAYS\nUNTIL SHE'S BEEN TOLD.", new Vector3(-1.75f, 1.75f, WallT + 0.014f), 0, 1.0f, AnnexPlates.Style.White), "191 drills"); _want = "READY"; _typed = 5;
    }

    // ---------------------------------------------------------------- saves and tests

    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("191")] = Live.Of(_trust, _gifts | (_going >= 0 ? 1 << _going : 0), _since, string.Join('+', _asked));
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "191", 4, out var s)) return; _trust = s.I(0); _gifts = s.I(1); _since = s.F(2); _asked.Clear(); foreach (string k in s.S(3).Split('+', StringSplitOptions.RemoveEmptyEntries)) _asked.Add(k); _going = -1; _answer = null; _wait = 0; for (int i = 0; i < 3; i++) Fx("gift", i, Has(i) ? 1 : 2, 0); Write("READY", true); Fx("look", 0); }
    public override string Describe() => $"trust {_trust} gifts {_gifts} going {_going} wait {_wait:0.0} screen '{_want.Replace('\n', '|')}' head {_headNow:0.0} at {L(_her.GlobalPosition):0.00} shown {string.Join("", _given.Select(g => g!.Visible ? 1 : 0))}";
    int _tst; public override int StepTest => 35;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 191 {arg}: {s}"); _tst++; if (_tst == 1) Player.Teleport(W(Desk + new Vector3(-0.2f, 0.7f, -1.5f)), Root.GlobalRotation.Y + Mathf.Pi);
        switch (arg)
        {
            case "talk": { var q = new[] { "hello", "how are you", "what is your name", "who did this to you", "open the door please", "do you like toast", "I would like to ask you a great many things at once", "goodbye" }; if (_tst == 2 || _tst % 9 == 0) { if (_tst / 9 >= 4) _trust = 4; Hear(q[_tst / 9 % q.Length]); } } break;
            case "gift": if (_tst is 3 or 20 or 40) Give(_tst / 20); if (_tst == 58) Fx("tune"); break;
            case "all": _trust = 4; for (int i = 0; i < 3; i++) if (!Has(i)) { _gifts |= 1 << i; Fx("gift", i, 1); } if (_tst == 2) Hear("hello"); break;
            case "safe": if (_tst == 3) foreach (var m in AnnexVoid.Monsters(A)) P(m.Name); if (_tst == 4) P($"her door locked {_door.Locked} open {_door.Open}"); break;
        }
        P($"{Describe()} | {Messages.Text}");
    }

    const string DocText = "Item #: SCP-191\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-191 lives in a 6 m x 6 m room with a bed and one 220 V socket, which can be switched off from outside. Two guards are at the door at all times. She is not to be left alone with networked equipment, except for the one computer that's there for her to write on.\n\nShe is a child. Staff who find that hard to remember will be moved.\n\nDescription: SCP-191 is a girl, about nine years old. Some time before she came to us, a surgeon working for himself replaced a good deal of her with machinery. He did it without her consent, and she did not need any of it. She can't speak. She runs on mains current. She can use a computer by touching it, about as easily as most people use a door.\n\nHow it was done is in a separate file. You don't need it for anything you'll be doing in this room.\n\nShe is quiet and does what she's asked. Most of the time she sits on the bed. If she's written to on the computer, she'll usually answer.\n\nAddendum 191-1: In her first week SCP-191 opened every lock between here and the staff canteen. Nothing was taken and nobody was hurt. She has been asked not to do it again, and hasn't.";
    const string Notes = "191 - DR. S. GLASS, PSYCHOLOGY\n\nDocile. Melancholy. Asked how she is, she writes IM WELL, every time, in about a fifth of a second. That's not an answer. That's a door being held shut.\n\nWhat has worked:\n- Short words. Hers are short because each one costs her something, and it's rude to make her read an essay.\n- Coming back. She doesn't believe in people until the third visit.\n- Leaving things in the hatch and not watching her find them.\n\nWhat hasn't:\n- \"What did he do to you?\"\n- Asking her to do tricks.\n\nI've been asked, twice now, whether she'd be useful. I've replied in short words.";
}
