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
/// SCP-187 "Double Vision" (far2). User-approved card 2026-12-22, TALK ONLY: a young woman who sees whatever she looks at twice, as it is and as it's going to be.
/// Here she's looked after: her own room, low light, a blindfold she puts on herself. Come in quietly and she'll talk about what she's seen (the ring, the door).
/// She makes no predictions about the game, never leaves, and nothing can hurt her.
/// </summary>
public sealed class Scp187 : AnnexModule
{
    public override string Number => "187";
    public override string Title => "Double Vision";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 7.6f;
    public override float Depth => 10.4f;
    public override int EntranceKey => 3;

    const float H = 3.0f, Z1 = 4.3f; static readonly Vector3 Seat = new(-0.75f, 0, 8.3f); static readonly Color Warm = new(1f, 0.78f, 0.52f); static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    public override (Vector3 eye, Vector3 at) Photo => (Seat + new Vector3(0.45f, -0.55f, -1.6f), Seat + new Vector3(0, 0.95f, 0)); public override float? PhotoFov => 44;
    NpcHuman? _her; float _t, _upset, _shy; int _met; bool _playing = true; AudioStreamPlayer3D? _music; Node3D? _rug; readonly HashSet<string> _asked = new(); bool Up => _her != null && GodotObject.IsInstanceValid(_her);

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg", new Color(0.86f, 0.76f, 0.64f)); var fl = (StandardMaterial3D)AnnexKit.Mat("wood.jpg", new Color(1f, 0.92f, 0.8f)).Duplicate(); Shell(fl, wall, AnnexKit.Mat("ceiling.jpg", new Color(0.9f, 0.84f, 0.76f)), H);
        Partition(new Vector3(-hw, 0, Z1), new Vector3(hw, 0, Z1), H, wall, new AnnexKit.Hole(hw + 2.3f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH), new AnnexKit.Hole(hw - 2.6f, 2.6f, 1.1f, 2.1f, true)); Door(new Vector3(2.3f, 0, Z1), 0, 3).Vertical = true;
        Kit.Light(new Vector3(-0.6f, H - 0.12f, 2.2f), new Color(1f, 0.92f, 0.8f), 4.4f, 7.5f); Model("lamp187", Seat + new Vector3(-0.95f, 0, 0.75f), 0); Kit.Light(Seat + new Vector3(-0.95f, 1.5f, 0.75f), Warm, 3.2f, 5.5f, false, false); Kit.Light(Seat + new Vector3(0.5f, 1.75f, -1.7f), new Color(1f, 0.88f, 0.72f), 1.5f, 3.2f, false, false); Kit.Light(new Vector3(1.4f, H - 0.4f, 6.6f), Warm, 2.6f, 6.5f, false, false); Kit.Light(new Vector3(0.6f, 2.3f, Depth - 1.1f), new Color(1f, 0.86f, 0.66f), 1.5f, 3.6f, false, false);
        // the nurse's end
        Model("desk187", new Vector3(-1.4f, 0, 2.9f), 180); Kit.Collider(new Vector3(-1.4f, 0.38f, 2.9f), new Vector3(1.7f, 0.76f, 0.7f)); Turn(Doc("Document SCP-187", DocText, new Vector3(-1.05f, 0.765f, 2.86f)), 12); Turn(Doc("Night Notes 187", Notes, new Vector3(-1.55f, 0.765f, 2.9f)), -7); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-2.9f, 0, 1.2f), 120, 1f, true);
        WallMount(Model("list187", new Vector3(-hw + 0.004f, 1.62f, 1.9f), -90), "187 list"); ClickBox(new Vector3(-hw + 0.05f, 1.62f, 1.9f), new Vector3(0.05f, 0.65f, 0.49f), 2.6f, () => Say("Things she's said, in several people's writing, each with a box. Most of them have been ticked. The last three haven't, and somebody has stopped adding to it.", 8));
        WallMount(Kit.Plate("PLEASE KNOCK. PLEASE WALK.\nLAMPS LOW. VOICES LOW.\nDON'T ASK HER ABOUT YOURSELF.", new Vector3(0.52f, 1.62f, Z1 - WallT / 2 - 0.014f), 180, 0.78f, AnnexPlates.Style.White), "187 please"); var nurse = Human(NpcHuman.Kind.Clerk, new Vector3(-1.4f, 0, 3.75f), 0, "Nurse Adeyemi"); nurse.PostIn(this, 0); nurse.CustomTalk = Nurse;
        // hers
        Model("rug002", Seat + new Vector3(0.35f, 0, -0.6f), 0); Model("armchair187", Seat, 0); Kit.Collider(Seat + new Vector3(0, 0.6f, 0.33f), new Vector3(0.78f, 1.2f, 0.2f)); foreach (int s in new[] { -1, 1 }) Kit.Collider(Seat + new Vector3(s * 0.36f, 0.3f, 0), new Vector3(0.15f, 0.6f, 0.76f)); Model("chair187", Seat + new Vector3(0.95f, 0, -1.35f), 145, true); Model("blanket187", Seat + new Vector3(0, 0.725f, -0.33f), 0);
        Model("bed187", new Vector3(hw - WallT - 0.56f, 0, 8.7f), 0); Kit.Collider(new Vector3(hw - WallT - 0.56f, 0.3f, 8.7f), new Vector3(1.04f, 0.6f, 2.05f)); Model("records187", new Vector3(-hw + 0.004f, 0, 6.2f), -90); Kit.Collider(new Vector3(-hw + 0.18f, 0.6f, 6.2f), new Vector3(0.36f, 1.2f, 1.2f)); ClickBox(new Vector3(-hw + 0.2f, 1.12f, 6.2f), new Vector3(0.22f, 0.16f, 0.5f), 2.3f, Record); Model("plant187", new Vector3(-hw + 0.45f, 0, 9.8f), 0); Kit.Collider(new Vector3(-hw + 0.45f, 0.3f, 9.8f), new Vector3(0.3f, 0.6f, 0.3f));
        WallMount(Model("view187", new Vector3(0.15f, 1.55f, Depth - 0.004f), 0), "187 view"); Model("curtain187", new Vector3(0.15f, 0.72f, Depth - 0.004f), 0); ClickBox(new Vector3(0.15f, 1.55f, Depth - 0.08f), new Vector3(0.62f, 0.7f, 0.08f), 2.8f, () => Say("It's painted on a board. It's the one window here that's always going to look the way it looks.", 6));
        _her = Human(NpcHuman.Kind.Clerk, Seat, 0, "SCP-187"); _her.Reskin("w187.jpg"); _her.Undying = true; _her.ShowLids = false; _her.State = 99; _her.Role = HumanRole.None; _her.NoGroup = true; _her.Anchored = true; _her.Gravity = false; _her.CustomTalk = Talk; _her.SetFrame(210); _her.PoseHook = Pose;
        Music(true);
    }
    /// <summary>Sitting back with her hands in her lap; if you've been loud she turns her face away and folds up a little.</summary>
    void Pose(NpcHuman n) { if (_band == null || !GodotObject.IsInstanceValid(_band)) _band = n.WearOnHead(g => { var r = new Node3D(); var m = AnnexModels.Make("blindfold187")!; r.AddChild(m); m.Scale = Vector3.One * g / 1.72f; return r; }); _shy = Mathf.MoveToward(_shy, _shyTo, (float)n.GetPhysicsProcessDeltaTime() * 1.6f); Scp056.SitChair(n, W(Seat + new Vector3(0, 0.6f, 0.02f)), 0.06f + _shy * 0.32f); if (_shy > 0.02f) { var f = n.Forward3(); var side = f.Cross(Vector3.Up).Normalized(); n.AimBone("Bip01_Neck", "Bip01_Head", (Vector3.Up + f * 0.4f - side * 0.35f * _shy).Normalized(), _shy); } }

    void Record() { _playing = !_playing; Fx("music", _playing ? 1 : 0); if (_playing) Say("You put the needle back to the beginning.", 3); else Say("You lift the needle off. She doesn't say anything, but her head comes up.", 4); }
    void Music(bool on) { if (_music != null && GodotObject.IsInstanceValid(_music)) _music.QueueFree(); _music = on ? Loop(AnnexMesh.AssetPath("waltz187.wav"), new Vector3(-Width / 2 + 0.3f, 1.2f, 6.2f), 4.5f, -4) : null; }
    public override void PlayFx(string fx, float[] a) { if (fx == "music") Music(a[0] > 0); if (fx == "shy") _shyTo = a[0]; }
    float _shyTo; Node3D? _band;

    // ---------------------------------------------------------------- talking

    static void Her(string s, float secs = 7) => Say(s, secs);
    void Talk()
    {
        if (_upset > 0) { Her("She has her face turned to the back of the chair. \"In a minute,\" she says. \"Please. Quietly, in a minute.\"", 5); return; } _met++; var o = new List<(string t, string k, string a)>
        {
            ("What do you see?", "see", "\"Everything, and then the same thing again, on top. How it is, and how it's going to be. Mostly they match. When they match it's only like needing glasses.\""),
            ("Is that why you wear the blindfold?", "band", "\"It's mine. I asked for it. They used to want me to look at things all day long. Now somebody asks first.\" She touches the knot. \"I sewed the edge myself. By feel.\""),
            ("What was it about the ring?", "ring", "\"She was doing my chart, and her hand had a ring on, and her hand hadn't. I said, why aren't you wearing it? I thought I was being polite. I heard her crying in the corridor the next day.\"|\"She still comes on Thursdays. She says that I didn't do it. I know that. I'd just like not to have been the one to say.\""),
            ("What happened to the door?", "door", "\"They walked me past it. It was as thick as my arm is long, and it was shut, and it was in pieces. I asked who'd done that. Nobody had, yet.\"|\"One of the doctors believed me, and rang somebody up. So there were people there, when it came through. That was a good one. I like to think about that one.\""),
            ("They say you got every question right.", "test", "\"On the paper test? The answers were already on it. I just went over them.\" She smiles. \"Then they did it on a computer, and I got the same as anybody. I was so pleased.\""),
            ("What's the record?", "music", _playing ? "\"I don't know what it's called. It's lovely, isn't it? You can't see music. So there's only ever the one of it.\"" : "\"You've stopped it. That's all right. It's a waltz. I like it because there's only ever the one of it. You can't see music.\""),
            ("What do you see when you look at me?", "me", "\"I haven't.\" She's quite gentle about it. \"I put this on when I heard the door. It's not for my sake. You'd have asked, and I'm not very good at lying.\""),
        };
        o.Sort((x, y) => _asked.Contains(x.k).CompareTo(_asked.Contains(y.k))); var show = o.Take(4).ToList(); var names = show.Select(x => x.t).Append("I'll let you rest.").ToArray();
        A.Ui.ShowDialog("SCP-187", _met == 1 ? "She turns her head to where you are, not quite right. \"Hello. You walked in. People mostly don't, they sort of arrive. Sit down, if the chair's still there.\"" : _met % 2 == 0 ? "\"It's you again. You breathe like somebody carrying things.\"" : "\"I'm still here. I'm always going to be here, as far as I can tell. It's all right. It's a nice chair.\"", names, i =>
        {
            if (i < 0) return; if (i >= show.Count) { Her("\"Mind how you go. I don't mean anything by that. It's only what people say.\"", 6); return; } _asked.Add(show[i].k); var p = show[i].a.Split('|'); Her(p[0], 5 + p[0].Length * 0.03f); if (p.Length > 1) { _next = p[1]; _nextT = 6 + p[0].Length * 0.03f; } if (Log) GD.Print($"[187] {show[i].k}: {p[0]}");
        });
    }
    string? _next; float _nextT;
    void Nurse() => A.Ui.ShowDialog("Nurse Adeyemi", "\"You can go in, she likes company. Walk, don't run, and put anything that goes bang away. And don't you ask her about yourself.\"", new[] { "How is she?", "What's the list for?", "Has she ever been wrong?", "Thank you." }, i => { if (i is >= 0 and < 3) Say(new[] { "\"Better, since we turned the lights down and stopped asking. She laughed on Tuesday. She eats if I tell her what it is, and she keeps that on and takes my word for it.\"", "\"So that it isn't only in our heads. I thought that it would help. I don't put things on it any more.\" She doesn't look at the last three.", "\"No.\" Then: \"She's been early.\"" }[i], 8); });

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (!Up) return; if (Annex.PhotoMode) { _her!.Yaw = RootYawDeg; return; } _her!.Yaw = RootYawDeg; if (_her.IsDead) _her.IsDead = false;
        if (_next != null && (_nextT -= dt) <= 0) { SayNear(W(Seat), _next, 5 + _next.Length * 0.03f); _next = null; }
        bool loud = false; foreach (var p in Players.All) if (p.KillTimer >= 0 && InsideLocal(L(p.GlobalPosition)) && L(p.GlobalPosition).Z > Z1 && p.PlayerSoundVolume > 3.4f) loud = true;
        if (loud) { if (_upset <= 0) { SayNear(W(Seat), "She flinches, and turns her face into the chair. \"Don't - please, slowly. I can't tell where you are.\"", 6); _next = null; Fx("shy", 1); } _upset = 7; } else if (_upset > 0 && (_upset -= dt) <= 0) { Fx("shy", 0); SayNear(W(Seat), "\"There,\" she says, to herself mostly. \"There. It's only somebody.\"", 5); }
    }
    public override void SaveLive(Dictionary<string, string> into) => into[Live.Key("187")] = Live.Of(_playing, _met, string.Join('+', _asked));
    public override void LoadLive(Dictionary<string, string> from) { if (!Live.In(from, "187", 3, out var s)) return; _playing = s.B(0); _met = s.I(1); _asked.Clear(); foreach (string k in s.S(2).Split('+', StringSplitOptions.RemoveEmptyEntries)) _asked.Add(k); _upset = 0; _next = null; Fx("music", _playing ? 1 : 0); Fx("shy", 0); }
    public override string Describe() => $"met {_met} asked {string.Join(',', _asked)} upset {_upset:0.0} shy {_shy:0.0} music {_playing} dead {_her?.IsDead} hp {_her?.Health:0} at {(Up ? L(_her!.GlobalPosition) : default):0.00}";
    int _tst; public override int StepTest => 40;
    public override void Test(string arg)
    {
        _tst++; if (_tst == 1) Player.Teleport(W(Seat + new Vector3(0.3f, 0.05f, -1.7f)), Root.GlobalRotation.Y + Mathf.Pi);
        switch (arg)
        {
            case "talk": if (_tst % 9 == 2) { Talk(); A.Ui.Answer(0); } break;
            case "loud": if (_tst == 4) Player.PlayerSoundVolume = 9; if (_tst == 6) Talk(); break;
            case "safe": if (_tst == 3) _her!.Hurt(500); if (_tst == 4) _her!.Die(); if (_tst == 5) _her!.TakeBullet(500, true); break;
            case "music": if (_tst is 3 or 6) Record(); break;
        }
        GD.Print($"[cross] 187 {arg}: {Describe()} | {Messages.Text}");
    }

    const string DocText = "Item #: SCP-187\n\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-187 is looked after around the clock by medical staff. She lives in a quiet room, with the lights kept low. She's to be spoken to, not at.\n\nEverything she says about what she sees is written down.\n\nShe isn't to be shown Class-D personnel towards the end of the month.\n\n[An earlier version of these procedures has been struck out, from top to bottom, and initialled by four people.]\n\nDescription: SCP-187 is a woman in her early to middle twenties. She sees things in two states at once: as they are, and as they'll be. Small changes don't show. It has to be something that people would call a change.\n\nIt works only on what she's looking at.\n\nTested on paper, her IQ is over 300. Tested on a computer, which doesn't have its answers written on it yet, it's 97. She thought that this was very funny.\n\nThings she has said, and what came of them:\n\n- To Dr. ██████, that she wasn't wearing her wedding ring. She was. Her husband filed for divorce the next day.\n\n- Of a cell door a foot thick, how had anybody broken it? It was broken seventeen hours later. Dr. Klein had already asked for an armed team, and it was waiting there.\n\nA proposal to show her things that can't be destroyed, and ask what they look like, has been turned down. It has been turned down every year.";
    const string Notes = "NIGHT NOTES - 187\n\nMon. Slept. Blindfold on herself at 6, off at lights out.\n\nTue. Told her the soup was soup. She said \"I'll take your word for it\", and had all of it. Then she laughed. First time since I've been here.\n\nWed. Researcher wanted ten minutes and a stack of photographs. Said no. He said that he'd go over my head. Said it's not a high fence, go on then.\n\nThu. Dr. ██████ came and sat with her. They don't talk much. They do the crossword, out loud.\n\nFri. She took it off for a minute to look at the picture on the wall. She says that it's the same both times. She looked for ages.\n\nSat. Asked whether she wants the list taken down. She said leave it, it's for you lot, not for me.\n\nSun. She asked me who was going to be on after me. I said nobody, I'm on all week. She said \"Oh, good\" a bit too quickly.\n\n- Ade";
}
