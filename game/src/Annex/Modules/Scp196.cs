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
/// SCP-196 "Time Paradox" (InfiniteOracle). User-approved card 2026-12-22: a friendly, ordinary man of 47 who is from a few years ahead, and who was also shot dead in 196█, older. He lives in a flat with a guard for
/// company, and he'll come along if he's asked. If he dies before he has gone back, it can't have happened: a minute of things coming apart, and then the game is where it was last saved. Read him his file and he
/// goes quiet; later he isn't there, and nor is something of yours, and the newspaper on his wall has always had an older man in it.
/// Without a save to go back to (or in the test wing) everything is put back except the clock: he's in his armchair and nobody remembers.
/// </summary>
public sealed class Scp196 : AnnexModule
{
    public override string Number => "196";
    public override string Title => "Time Paradox";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 7.8f;
    public override float Depth => 10.4f;
    public override int EntranceKey => 2;   // staff below level 3 are told that he's Safe

    /// <summary>Set by the game: back to this run's save; false if there isn't one.</summary>
    public static Func<bool>? Reload; public static bool Ending { get; internal set; }
    const float H = 2.9f, Z1 = 6.0f, Comes = 62; const string FileName = "SCP-196 Case File"; static readonly Vector3 Home = new(-0.7f, 0, 3.2f), Chest = new(1.7f, 0, 10.05f), News = new(-3.896f, 1.6f, 4.5f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Home + new Vector3(0.5f, 0.7f, -1.35f), Home + new Vector3(0, 1.62f, 0)); public override float? PhotoFov => 44;

    NpcHuman? _he; bool _with, _read, _open; float _leaves = -1; string _took = ""; int _met; Node3D _n0 = null!, _n1 = null!; bool Here => _he != null && GodotObject.IsInstanceValid(_he) && !_he.IsQueuedForDeletion();

    void Put(Vector3 local, float yaw)
    {
        if (Here) _he!.QueueFree(); _he = Human(NpcHuman.Kind.ClassD, local, yaw, "SCP-196"); _he.Reskin("w196.jpg"); _he.MissHim = true; _he.NoGroup = true; _he.State = 99; _he.SetFrame(210); _he.CustomTalk = Talk; _he.DNumber = ""; _with = false;
    }
    void Come() { if (!Here) return; _he!.MakeAutonomous(HumanRole.ClassD, _he.GlobalPosition, 0); _he.NoGroup = false; _he.MissHim = true; _he.State = 0; _he.JoinParty(); _he.CustomTalk = Talk; _with = true; if (Log) GD.Print("[196] he's coming along"); }
    void Stay() { if (!Here) return; _he!.PartyWait = true; }

    // ---------------------------------------------------------------- talking to him

    static void He(string s, float secs = 0) => Say(s, secs > 0 ? secs : 4 + s.Length * 0.045f);
    static readonly string[] Chat =
    {
        "\"I'll tell you what I miss. My phone. It folded up like a letter. You'd have hated it.\"", "\"Forty-seven. I had my birthday in here. The lad made me a cake out of six smaller cakes.\"", "\"Everybody asks me who wins things. I didn't follow it. I was a surveyor.\"", "\"There's a coffee place where that lift is. Will be. It's not very good.\"",
        "\"Have you noticed that they can't hit me? Any of them. I walked across a firing range by mistake. It was like being in the rain and not getting wet.\"", "\"I remember this corridor being longer. No. I'm going to remember it being longer.\"", "\"You've got one of those faces. I'm sure we've met. Don't tell me if we haven't yet.\"", "\"My grandmother used to say, what's for you won't go by you. I'd like a word with her about that.\"",
    };
    int _c; float _chat = 60;
    void Talk()
    {
        if (_read) { He(_leaves > 0 ? "He looks at you for a while. \"Not now,\" he says. \"I'm working something out.\"" : "\"It's all right. You weren't to know.\"", 5); return; } _met++; bool file = Inv.Slots.Any(x => x?.Data.Name == FileName); var o = new List<(string, Action)>();
        if (_with) o.Add((_he!.PartyWait ? "Come on." : "Wait here a minute.", () => { _he!.PartyWait = !_he.PartyWait; He(_he.PartyWait ? "\"I'll be here. I'm good at that.\"" : "\"Lead on.\"", 3); })); else o.Add(("Do you want to get out of here for a bit?", () => { He("\"They've never asked me that. They've got a form that says I haven't asked.\" He finds his shoes. \"Go on, then. Nobody shoot anybody.\"", 7); Come(); }));
        if (file) o.Add(("Read him his file.", Read)); o.Add(("What's it like, where you're from?", () => He("\"About the same. Everything's a bit thinner, and wants to know your birthday. I was on my way home. It was raining, and then it was raining somewhere else.\""))); o.Add(("Why are they so careful of you?", () => He(file ? "\"I don't know. They laugh, when I ask. Not a good laugh. You've got something in your pocket with my number on, haven't you?\"" : "\"I had a cold in March, and there were eleven doctors. I said, it's only a cold. One of them was crying.\""))); o.Add(("Never mind.", () => { }));
        A.Ui.ShowDialog("SCP-196", _met == 1 ? "\"Hello! Come in, sit down, move the cushion. You're new. Tea's in the pot. He's all right, he's only my flatmate, he's got a rubber stick.\"" : _with ? "\"I'm keeping up. What is it?\"" : "\"Back again! I was only saying to him, that one'll be back.\"", o.Select(x => x.Item1).ToArray(), k => { if (k >= 0 && k < o.Count) o[k].Item2(); });
    }
    void Read()
    {
        _read = true; _leaves = _with ? Rnd(70, 130) : Rnd(40, 70); He("You read it to him. You get as far as the photograph, and he holds out his hand for it. He looks at it for a long time. \"That's my coat,\" he says. \"I haven't bought it yet.\"", 10); if (Log) GD.Print("[196] the file is read to him");
    }
    static bool Theirs(ItemNode? i) => i != null && i.Data.Name.StartsWith("SCP-") && i.Data.TempName is not ("adoc" or "paper") && i.Data.Name != FileName;
    /// <summary>When nobody's looking at him: gone, and something with a number on it with him.</summary>
    void Slip()
    {
        if (!Here || Players.All.Any(p => p.KillTimer >= 0 && p.BlinkTimer > 0 && p.GlobalPosition.DistanceTo(_he!.GlobalPosition) < 40 && (_he.GlobalPosition - p.Camera.GlobalPosition).Normalized().Dot(-p.Camera.GlobalBasis.Z) > 0.35f && AnnexWorld.Clear(A, p.Camera.GlobalPosition, _he.GlobalPosition + Vector3.Up * 0.5f))) return;
        PlayerController? whose = null; ItemNode? it = null; foreach (var p in Players.All.OrderBy(p => p.GlobalPosition.DistanceSquaredTo(_he!.GlobalPosition))) using (Players.FocusOn(p)) if (it == null && Inv.Slots.FirstOrDefault(Theirs) is { } x) { it = x; whose = p; }
        _took = it?.Data.Name ?? "nothing"; if (it != null) using (Players.FocusOn(whose)) { AnnexVoid.RemoveItem(A, it); Say($"He was behind you. He isn't now. Your pocket's lighter: {_took} has gone as well.", 8); } else SayNear(_he!.GlobalPosition, "He was behind you a moment ago.", 5); if (_he!.InParty) _he.LeaveParty(); _he.QueueFree(); _he = null; _with = false; _leaves = -1; Fx("news", 1); if (Log) GD.Print($"[196] he's gone, with {_took}");
    }

    // ---------------------------------------------------------------- it can't have happened

    float _px = -1, _jump; readonly List<NpcHuman> _dead = new(); int _seen;
    void Begin() { _px = 0; _jump = 6; Ending = true; Fx("px", 1); foreach (var p in Players.All) using (Players.FocusOn(p)) Say("He falls down, quite slowly. And you think, very clearly: no, that's not what happens.", 6); if (Log) GD.Print("[196] PARADOX"); }
    static readonly string[] Wrong = { "You've been in this room before. You've been dead in it.", "The clock says ten past, and then it says ten to.", "Somebody's reading your number out over the speakers. They're reading it backwards.", "You remember him leaving. You remember him never having come.", "There's a door here now. There was always a door here. There's no door here.", "It's 196█. It's raining. It's Tuesday." };
    void Paradox(float dt)
    {
        _px += dt; foreach (var p in Players.All) if (p.KillTimer >= 0) { p.LightBlink = Mathf.Max(p.LightBlink, _px > Comes - 4 ? 3 : Rnd(0, 1) < 0.02f + _px * 0.0006f ? 1.2f : 0); if (_px > Comes - 12) p.CameraShake = Mathf.Max(p.CameraShake, 2 + (_px - Comes + 12) * 0.5f); }
        if ((_jump -= dt) <= 0 && _px < Comes - 5) { _jump = Mathf.Max(3.5f, 8 - _px * 0.07f); Jump(); } if (_px < Comes) return; _px = -1; Finish();
    }
    void Jump()
    {
        // rooms change places: that is, everybody's somewhere else
        Fx("jump"); int k = _seen++; foreach (var p in Players.All) if (p.KillTimer >= 0) using (Players.FocusOn(p)) { p.BlinkTimer = Mathf.Min(p.BlinkTimer, -4); if (k % 2 == 1 && !p.Lying && p.Playable && AnnexWorld.Somewhere(A, p.GlobalPosition, d => d.Open || !d.Locked && d.IsElevatorDoor == 0 && d.Data.KeyCard == 0 && d.Data.Code == "", 10, 60) is { } to) { p.Teleport(to with { Y = AnnexWorld.Floor(A, to) + 0.75f }, p.GlobalRotation.Y); } Say(Wrong[k % Wrong.Length], 5); }
        var some = NpcHuman.All.Where(h => Live.Here(h) && !h.IsDead && h.Autonomous && h.Chamber == null && !h.InParty && h.CompelAt == null).OrderBy(_ => Rng.Next()).Take(6).ToList(); for (int i = 0; i + 1 < some.Count; i += 2) { var a = some[i].GlobalPosition; some[i].WarpTo(some[i + 1].GlobalPosition + Vector3.Down * 0.6f); some[i + 1].WarpTo(a + Vector3.Down * 0.6f); }
        // and people are lying in the halls who weren't, and aren't
        foreach (var p in Players.All) { if (p.KillTimer < 0 || _dead.Count > 11) continue; for (int i = 0; i < 2; i++) { float a = Rnd(0, Mathf.Tau), r = Rnd(2.5f, 5.5f); var at = p.GlobalPosition + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); if (!AnnexWorld.Clear(A, p.GlobalPosition, at)) continue; var h = Human((NpcHuman.Kind)Rand(0, 2), L(at) with { Y = L(new Vector3(at.X, AnnexWorld.Floor(A, at), at.Z)).Y }, Rnd(0, 360), "Nobody"); h.Die(true); _dead.Add(h); } }
    }
    void Finish()
    {
        if (Log) GD.Print("[196] put back"); if (!_wing && Reload?.Invoke() == true) return; Ending = false; foreach (var h in _dead) if (GodotObject.IsInstanceValid(h)) h.QueueFree(); _dead.Clear(); Fx("px", 0); Put(Home, 0); _read = false; _leaves = -1; _met = 0; foreach (var p in Players.All) if (p.KillTimer >= 0) using (Players.FocusOn(p)) { p.LightBlink = 0; p.Injuries = 0; p.Bloodloss = 0; if (p.Playable) p.Teleport(W(new Vector3(0.6f + p.Slot * 0.5f, 0.7f, 1.3f)), Root.GlobalRotation.Y + Mathf.Pi); Say("\"Hello! Come in, sit down, move the cushion,\" he says. \"You're new.\"", 7); }
    }
    static readonly bool _wing = Array.IndexOf(CmdArgs.All, "--annex") >= 0;

    // ---------------------------------------------------------------- every tick

    public override void Tick(float ft)
    {
        float dt = ft / 70f; if (Annex.PhotoMode) return; if (_px >= 0) { Paradox(dt); return; } if (_took != "") return; if (!Here) { Put(Home, 0); return; } if (_he!.IsDead) { Begin(); return; } if (_leaves > 0) { _leaves -= dt; if (_leaves <= 0) _leaves = 0; } if (_read && _leaves == 0) { Slip(); return; }
        if (_with && !_read && !_he.PartyWait && (_chat -= dt) <= 0) { _chat = Rnd(55, 110); SayNear(_he, "SCP-196: " + Chat[_c++ % Chat.Length], 7); } if (_with && !_he.InParty) _he.JoinParty();
    }
    AudioStreamPlayer3D? _hum; public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "news": _n0.Visible = a[0] < 1; _n1.Visible = a[0] > 0; break;
            case "px": if (a[0] > 0 && Players.Local is { } p) Sound(AnnexMesh.AssetPath("paradox196.wav"), L(p.GlobalPosition), 30); break;
            case "jump": if (Players.Local is { } q) Sound(AnnexMesh.AssetPath("jump196.wav"), L(q.GlobalPosition), 20); break;
        }
    }

    // ---------------------------------------------------------------- the flat

    void Drawer()
    {
        if (_open) { Say("A spare pair of glasses, a tin of mints, and the space where the file was.", 4); return; } if (Inv.SelectedKeyLevel() < 4) { Say("The top drawer has a card lock on it. LEVEL 4, it says, very small, as if it was hoping not to be read.", 6); return; }
        _open = true; Inv.SelectedItem = null; Say("The lock goes green. A folder, with a photograph clipped to it.", 5); Turn(Doc(FileName, CaseFile, Chest + new Vector3(0.05f, 0.745f, -0.02f)), 8); if (Log) GD.Print("[196] the drawer's open");
    }
    public override void Build()
    {
        Ending = false; float hw = Width / 2; var w = AnnexKit.Mat("whitewall.jpg", new Color(0.88f, 0.78f, 0.64f)); Shell(AnnexKit.Mat("wood.jpg", new Color(0.86f, 0.74f, 0.6f)), w, AnnexKit.Mat("ceiling.jpg", new Color(0.92f, 0.86f, 0.78f)), H); Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, w, new AnnexKit.Hole(hw + 1.2f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH)); Door(new Vector3(1.2f, 0, Z1), 0, 0).Vertical = true;
        Kit.Light(new Vector3(-1.2f, H - 0.12f, 2.6f), new Color(1f, 0.86f, 0.68f), 5.2f, 8f); Kit.Light(new Vector3(2.2f, H - 0.12f, 3.6f), new Color(1f, 0.88f, 0.72f), 3.8f, 7f); Kit.Light(new Vector3(0, H - 0.12f, 8.2f), new Color(1f, 0.84f, 0.66f), 4.6f, 7.5f);
        Model("rug002", new Vector3(-1.9f, 0, 3.2f), 0); Model("sofa142", new Vector3(-1.9f, 0, 5.35f), 0, true); Model("armchair187", new Vector3(-3.25f, 0, 3.0f), -90); Kit.Collider(new Vector3(-3.25f, 0.4f, 3.0f), new Vector3(0.8f, 0.8f, 0.8f)); Model("table002", new Vector3(-2.0f, 0, 4.1f), 0, true); Model("tv147", new Vector3(-2.3f, 0, 0.55f), 180, true); Model("lamp187", new Vector3(-3.5f, 0, 2.15f), 0, true); Model("bookcase", new Vector3(hw - 0.3f, 0, 5.1f), 90, true); WallMount(Model("clock093", new Vector3(1.9f, 2.35f, WallT + 0.004f), 180), "196 clock"); WallMount(Model("photo188a", new Vector3(-1.3f, 1.75f, Z1 - WallT / 2 - 0.004f), 0), "196 picture 2");
        Model("rug147", new Vector3(0.6f, 0, 8.3f), 0); Model("desk", new Vector3(-0.6f, 0, Depth - 0.45f), 0, true); Model("cot189", new Vector3(hw - 0.55f, 0, 8.3f), 0, true); Model("wardrobe134", new Vector3(-1.6f, 0, Z1 + 0.45f), 180, true); Model("lamp187", new Vector3(-2.3f, 0, Depth - 0.35f), 0, true);
        Model("kitchen196", new Vector3(hw - 0.3f, 0, 3.3f), 90); Kit.Collider(new Vector3(hw - 0.3f, 0.45f, 3.3f), new Vector3(0.6f, 0.9f, 1.74f)); Model("bowl196", new Vector3(hw - 0.42f, 0.9f, 3.05f), 30); ClickBox(new Vector3(hw - 0.42f, 0.98f, 3.05f), new Vector3(0.14f, 0.1f, 0.14f), 2.2f, () => Say("Two apples and an orange, and an ankle tag with a green light on it. It's still buckled. He seems to have taken it off without undoing it.", 7));
        var nw = Model("news196", News, -90); WallMount(nw, "196 news"); _n0 = (Node3D)nw.FindChild("N0", true, false); _n1 = (Node3D)nw.FindChild("N1", true, false); _n1.Visible = false; ClickBox(News + new Vector3(0.05f, 0, 0), new Vector3(0.05f, 0.4f, 0.31f), 2.6f, () => A.Ui.ShowPicture(AnnexMesh.Tex(_n1.Visible ? "news196_1.jpg" : "news196_0.jpg").AlbedoTexture, _n1.Visible ? (_took is "" or "nothing" ? "It was always an old man. You know the coat." : $"It was always an old man. You know the coat, and you know what he's holding: {_took}.") : "Somebody framed it as a joke. Nobody remembers whose."));
        Model("bed187", new Vector3(-hw + 0.72f, 0, 8.9f), 0); Kit.Collider(new Vector3(-hw + 0.72f, 0.3f, 8.9f), new Vector3(1.04f, 0.6f, 2.05f)); Model("plant187", new Vector3(3.4f, 0, 0.65f), 0, true); Model("chest196", Chest, 0, true); ClickBox(Chest + new Vector3(0, 0.57f, -0.24f), new Vector3(0.28f, 0.1f, 0.05f), 2.2f, Drawer); AnnexItems.Doc(FileName, CaseFile);
        Turn(Doc("Document SCP-196", DocText, new Vector3(-0.35f, 0.785f, 9.95f)), 184); Turn(Doc("House Rules", Rules, new Vector3(-0.85f, 0.785f, 9.9f)), 172); WallMount(Kit.Plate("WIPE YOUR FEET.\nDON'T SHOOT HIM.", new Vector3(-1.75f, 1.75f, WallT + 0.014f), 0, 0.9f, AnnexPlates.Style.White), "196 feet"); WallMount(Model("photo188a", new Vector3(0.9f, 1.7f, Depth - 0.004f), 0), "196 picture");
        var g = Human(NpcHuman.Kind.Guard, new Vector3(1.9f, 0, 1.9f), 20, "Officer Doyle"); g.PostIn(this, 20); g.Peaceful = true; if (Annex.PhotoMode) g.Visible = false; g.CustomTalk = () => A.Ui.ShowDialog("Officer Doyle", "\"I live here. It's a posting. He does the cooking.\"", new[] { "Is he dangerous?", "What if somebody shot him?", "Right." }, k => { if (k == 0) Say("\"Him? He cheats at cards. He's no idea he does it. He just remembers what you had.\"", 6); if (k == 1) Say("\"They won't. We practise missing. I'm not joking, Thursdays, two hours. If anything ever happens to that man I'm to ring a number, and I've been told that nobody'll answer it.\"", 9); });
        Put(Home, 0);
    }

    public override void SaveLive(Dictionary<string, string> into) { var l = Here ? L(_he!.GlobalPosition) : Home; into[Live.Key("196")] = Live.Of(_with, _read, _leaves, _took, _met, _open, l.X, l.Y, l.Z, Here && _he!.PartyWait); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        Ending = false; _px = -1; _dead.Clear(); if (!Live.In(from, "196", 10, out var s)) return; bool with = s.B(0); _read = s.B(1); _leaves = s.F(2); _took = s.S(3); _met = s.I(4); _open = s.B(5); if (_took != "") { if (Here) { _he!.QueueFree(); _he = null; } _with = false; Fx("news", 1); return; } Fx("news", 0); Put(with ? new Vector3(s.F(6), s.F(7) - 0.64f, s.F(8)) : Home, 0); if (with) { Come(); if (s.B(9)) Stay(); }
    }
    public override string Describe() => $"with {_with} read {_read} leaves {_leaves:0} took '{_took}' px {_px:0} dead {_dead.Count} jumps {_seen} ending {Ending} open {_open} he {(Here ? $"{L(_he!.GlobalPosition):0.0} hp {_he.Health:0} dead {_he.IsDead} party {_he.InParty}" : "gone")} me {PlayerLocal:0.0}";
    int _tst; NpcHuman? _g; public override int StepTest => 35;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 196 {arg}: {s}"); _tst++; if (_tst == 1) Player.Teleport(W(Home + new Vector3(0.3f, 0.7f, -1.6f)), Root.GlobalRotation.Y + Mathf.Pi);
        switch (arg)
        {
            case "die": if (_tst == 3) _he!.Die(); if (_px is > 9 and < 50) _px = Comes - 7; break;
            case "read": if (_tst == 2) { Inv.PickItem(Item("SCP-005", "scp005", PlayerLocal + Vector3.Up)); Inv.PickItem(Doc(FileName, CaseFile, PlayerLocal + Vector3.Up)); Talk(); A.Ui.Answer(1); _leaves = 3; } if (_tst == 12) Player.Teleport(W(Home + new Vector3(0.3f, 0.7f, -1.6f)), Root.GlobalRotation.Y); break;
            case "come": if (_tst == 2) { Entrance?.SnapOpen(); Talk(); A.Ui.Answer(0); } if (_tst == 6) Player.Teleport(W(new Vector3(0, 0.7f, -3)), 0); break;
            case "guard": if (_tst == 2) { Come(); _g = Human(NpcHuman.Kind.Guard, new Vector3(0.8f, 0, 4.8f), 0, "Guard 196"); _g.MakeAutonomous(HumanRole.Guard, _g.GlobalPosition, 3); } if (_tst > 2 && _tst % 6 == 0) _g!.ShootAt(_he!); break;
        }
        P($"{Describe()} | {Messages.Text}");
    }

    const string DocText = "Item #: SCP-196\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-196 lives in a furnished flat at Site-17, with one member of the security staff. He's to be kept healthy. Staff in his company carry non-lethal weapons only. He wears a tag on his ankle.\n\nDescription: SCP-196 is a man of forty-seven, African-American, in good health. He says that he comes from a few years from now, and what can be checked bears him out. He is good company.\n\nHe is not dangerous.\n\nNOTE TO STAFF: That is all. If you have questions about SCP-196, please write them down, and put them in the box, and don't ask them.";
    const string CaseFile = "SCP-196 - CASE FILE\nLEVEL 4 EYES ONLY\n\nClass: Euclid. (Staff below Level 3 are told that it's Safe. Under review: Keter.)\n\nOn 9 November 196█ an unknown man of about seventy walked into the front hall of this site, greeted two of the guards by name, and was shot. He was carrying SCP-███. Nobody has found out how he came to have it. We had it at the time. We still have it.\n\nHis fingerprints were kept. In 20██ they matched a man of forty-seven who'd been found wandering about in the car park, asking what year it was.\n\nIt's the same man. He hasn't done it yet.\n\nSo: he can't die here. If he dies at forty-seven then he was never there at seventy, and forty years of this Foundation's decisions follow from what happened in that hall. We don't know what the world does with a thing like that. Our best people say \"it would start again from the last place that it was sure of\".\n\nHe isn't to be told. If he knew, he might stay at home.\n\n[Photograph attached: street camera, 11.52 pm.]";
    const string Rules = "HOUSE RULES (both of us to sign)\n\n1. Whoever cooks doesn't wash up.\n2. No asking who wins the football.\n3. No looking at him like that.\n4. The man from Level 4 gets the chair with the spring.\n5. If the lights flicker, and you remember something two ways, sit down and hold on to something until there's only one of it.\n\nSigned, Doyle\nSigned, (he's drawn a cat)";
}
