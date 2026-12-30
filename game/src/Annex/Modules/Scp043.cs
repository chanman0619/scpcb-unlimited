using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-043 "The Beatle" (Unknown Author). A small LCZ curio store: shelves of sleeved records, a turntable on a desk (the
/// procedures want one kept in the same room), the test log.
/// The record is a carryable item and plays on any turntable (this one, or the one in the SCP-048 break room). It plays
/// through to track 29, stops, and someone breathes: pick questions from a list. Music questions get flavour; the obscure
/// trivia ones give real hints (the "release year" of a song is the facility's access code; what's "out of tune" is where
/// the loose SCPs are). Ask about the Beatles or about himself and he goes silent for the rest of the run. Playing it is
/// loud: it draws sound hunters, so it doubles as a lure.
/// </summary>
public sealed class Scp043 : AnnexModule
{
    public override string Number => "043";
    public override string Title => "The Beatle";
    public override string ObjectClass => "Safe";
    public override float Width => 8f;
    public override float Depth => 8f;
    public override int EntranceKey => 2;   // "requires no special containment": Safe class default, Level 2

    const float H = 2.8f;
    static readonly Vector3 DeskAt = new(-2.6f, 0, 5.4f);

    /// <summary>Every turntable the record plays on: where it is (world) and its platter (spun while playing).</summary>
    public static readonly List<(System.Func<Vector3> at, Node3D platter)> Turntables = new();
    static Scp043? _live;
    ItemNode? _record;
    (System.Func<Vector3> at, Node3D platter)? _playing;
    float _playT, _noise;
    AudioStreamPlayer3D? _music;
    bool _silent;
    readonly HashSet<int> _asked = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.2f, 0, 2.6f), DeskAt + new Vector3(0, 0.9f, 0));

    public override void Build()
    {
        _live = this;
        float hw = Width / 2;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 4.2f), new Color(1f, 0.95f, 0.85f), 0.9f, 7);
        // the desk and turntable
        Model("desk", DeskAt, -90, true);
        var tt = Model("turntable043", DeskAt + new Vector3(0.05f, 0.76f, -0.2f), 90);
        var platter = (Node3D)tt.FindChild("Platter", true, false)!;
        Register(() => W(DeskAt + new Vector3(0.05f, 0.9f, -0.2f)), platter);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", DeskAt + new Vector3(0.9f, 0, 0), 90, 1f, true);
        Doc("Document SCP-043", DocText, DeskAt + new Vector3(0.1f, 0.79f, 0.45f));
        Doc("043 Test Log", TestLog, DeskAt + new Vector3(-0.1f, 0.79f, 0.6f));
        // shelves of sleeved records along the back and right walls
        Model("bookcase", new Vector3(1.2f, 0, Depth - 0.3f), 0, true);
        Model("bookcase", new Vector3(hw - 0.3f, 0, 4.4f), 90, true);
        // (the bookcases' own spines read as the sleeved records)
        // SCP-043 itself, in a glass display case by the desk: a steel pedestal, a felt-lined top, a glass hood whose
        // front is left off (so it can be taken), its plate on the wall behind it
        var case0 = new Vector3(-hw + 0.45f, 0, 2.6f);
        var steel = AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.35f), 0.5f, 0.5f);
        Kit.Box(case0 + new Vector3(0, 0.47f, 0), new Vector3(0.6f, 0.94f, 0.6f), steel, 1f, true);
        Kit.Box(case0 + new Vector3(0, 0.025f, 0), new Vector3(0.66f, 0.05f, 0.66f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f, 0.4f), 1f, false);
        Kit.Box(case0 + new Vector3(0, 0.955f, 0), new Vector3(0.64f, 0.03f, 0.64f), steel, 1f, true);
        Kit.Box(case0 + new Vector3(0, 0.974f, 0), new Vector3(0.5f, 0.008f, 0.5f), AnnexMesh.Solid(new Color(0.22f, 0.05f, 0.07f), 0.95f), 1f, false);   // felt
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.92f, 0.95f, 0.18f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f };
        Kit.Box(case0 + new Vector3(-0.3f, 1.2f, 0), new Vector3(0.01f, 0.46f, 0.6f), glass, 1f, false);
        foreach (int sz in new[] { -1, 1 }) Kit.Box(case0 + new Vector3(0, 1.2f, sz * 0.3f), new Vector3(0.6f, 0.46f, 0.01f), glass, 1f, false);
        Kit.Box(case0 + new Vector3(0, 1.43f, 0), new Vector3(0.6f, 0.01f, 0.6f), glass, 1f, false);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(case0 + new Vector3(sx * 0.3f, 1.2f, sz * 0.3f), new Vector3(0.018f, 0.46f, 0.018f), steel, 1f, false);
        _record = Item("SCP-043", "scp043", case0 + new Vector3(0, 0.99f, 0));
        WallMount(Kit.Plate("SCP-043\nLIMITED EDITION 1/1\n\"THANKS, JOHN!\"", new Vector3(-hw + 0.004f, 1.75f, 2.6f), 90, 0.42f, AnnexPlates.Style.Steel), "043 plate");
    }

    /// <summary>Another module's turntable (048's break room) joins the list.</summary>
    public static void Register(System.Func<Vector3> at, Node3D platter) => Turntables.Add((at, platter));

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "scp043") return false;
        var tt = Turntables.Where(t => t.at().DistanceTo(Player.GlobalPosition) < 2.2f).Cast<(System.Func<Vector3> at, Node3D platter)?>().FirstOrDefault();
        if (tt == null) { Say("A white double album with no grooves at all. You'd need a turntable.", 4); return true; }
        _playing = tt; _playT = 70 * 25; _noise = 70 * 40;   // the album plays through to track 29 (shortened)
        Say("You set it on the platter and drop the needle. Music - the whole album, start to finish, no matter where the needle sits. It's loud.", 6);
        _music?.Stop();
        _music = Sfx.Play3D(tt.Value.platter, "SFX\\Music\\420J.ogg", 14, 0.7f);   // the nearest thing CB has to a record playing
        return true;
    }

    public override void Tick(float ft)
    {
        if (_playing is not { } p) return;
        p.platter.RotateY(-0.05f * ft);
        // loud: every sound hunter in earshot hears it (SCP-939 tracks the player's noise)
        if (_noise > 0) { _noise -= ft; if (p.at().DistanceTo(Player.GlobalPosition) < 14) Player.PlayerSoundVolume = Mathf.Max(Player.PlayerSoundVolume, 3.5f); }
        if (_playT > 0 && (_playT -= ft) <= 0) { if (_music != null && GodotObject.IsInstanceValid(_music)) _music.Stop(); Track29(); }
        if (p.at().DistanceTo(Player.GlobalPosition) > 4f && _playT <= 0) { _playing = null; A.Ui.CloseDialog(); }
    }

    static readonly string[] Questions =
    {
        "What's your favourite chord?",
        "Who's the best drummer you ever heard?",
        "What year did that last song come out?",
        "Is anything out of tune around here?",
        "Do you know any songs about this place?",
        "Are you one of the Beatles?",
        "Who are you?",
    };

    void Track29()
    {
        if (_silent) { Say("Track 29 comes round. Just the hiss of the run-out groove. Nobody's breathing on it any more.", 5); return; }
        Say("Track 29. The music stops. Someone on the record takes a breath.", 4);
        Ask();
    }

    void Ask()
    {
        var opts = Questions.Select((q, i) => _asked.Contains(i) ? q + " (asked)" : q).Append("Lift the needle").ToArray();
        A.Ui.ShowDialog("SCP-043", "\"Go on, then. Ask me something about music.\"", opts, k =>
        {
            if (k >= Questions.Length) { A.Ui.CloseDialog(); _playing = null; return; }
            _asked.Add(k);
            string ans = k switch
            {
                0 => "\"A ninth. Any ninth. It sounds like a question nobody's answered yet.\"",
                1 => "\"Ah, now. There was a lad in Hamburg who could play like a train going over a bridge. You won't have heard of him.\"",
                2 => ScpcbD.Game.KeypadUi.AccessCode != ""
                    ? $"\"That one? {ScpcbD.Game.KeypadUi.AccessCode}. Odd year, I know. Funny - I keep hearing it punched into a keypad somewhere in this building.\""
                    : "\"I've lost track of the years in here, love.\"",
                3 => OutOfTune(),
                4 => "\"There's a hum in the heavy rooms. Low E, a bit flat. Something big breathes in time with it. I'd not go humming along.\"",
                _ => "",
            };
            if (k >= 5)
            {
                _silent = true;
                A.Ui.ShowDialog("SCP-043", "The breathing stops. The groove hisses. He doesn't answer - not this time, and not again.", new[] { "Close" }, _ => { A.Ui.CloseDialog(); _playing = null; });
                GD.Print("[043] silenced");
                return;
            }
            A.Ui.ShowDialog("SCP-043", ans, new[] { "Ask something else", "Lift the needle" }, j => { if (j == 0) Ask(); else { A.Ui.CloseDialog(); _playing = null; } });
        });
    }

    string OutOfTune()
    {
        var loose = new List<string>();
        foreach (var parent in new Node?[] { Facility, Facility.GetParent() })
            if (parent != null)
                foreach (var c in ScpcbD.World.Npcs.ScpNodes.Under(parent))
                    if (c is Node3D n && n.Visible && c.GetType().Name is "Npc173" or "Npc106" or "Npc096" or "Npc049" or "Npc939" or "Npc966")
                    {
                        var room = ScpcbD.World.Npcs.Population.RoomAt(n.GlobalPosition);
                        if (room != null) loose.Add(room.Template.Name.StartsWith("room2") ? "a corridor" : room.Template.Name.StartsWith("checkpoint") ? "a checkpoint" : "one of the side rooms");
                    }
        return loose.Count == 0 ? "\"Not a note wrong anywhere. Which, between you and me, is worse.\""
            : $"\"Out of tune? {loose.Count} of them, love. Rattling about in {string.Join(", ", loose.Distinct())}. Listen for the wrong notes and go the other way.\"";
    }

    public override string Describe() => $"record {(_record != null && GodotObject.IsInstanceValid(_record) && Inv.Slots.Contains(_record) ? "carried" : "shelf")} playing {_playing != null} silent {_silent} asked {_asked.Count}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "play":
                if (_record != null) Inv.PickItem(_record);
                Player.Teleport(W(DeskAt + new Vector3(0.9f, 0, -0.2f)));
                if (_record != null) UseItem(_record);
                break;
            case "29": _playT = 1; break;
        }
    }

    const string DocText = @"Item #: SCP-043

Object Class: Safe

Special Containment Procedures: SCP-043 requires no special containment. It is recommended that SCP-043 be used for testing purposes only. A turntable is to be kept in the same room as SCP-043 for testing.

Description: SCP-043 resembles a vinyl copy of The White Album, but has no grooves. Placed on a turntable it plays the album start to finish regardless of the needle's position. On track 29, where 'Revolution 9' would play, the disc stops and breathing is heard. A male voice will then answer questions about music.

The jacket reads 'Limited Edition: 1/1' and 'Thanks, John!'. The entity refuses to answer questions about The Beatles, or about itself.";

    const string TestLog = @"043 TEST LOG

T-1  Q: What key is 'Something' in? A: C. Correct.
T-4  Q: Who wrote it? A: (silence for the rest of the session)
T-7  Q: Best guitar ever made? A: 'The one you can afford, son.'
T-9  Q: Are you John? A: (silence. The disc would not play again for three weeks.)

NOTE: Keep questions to MUSIC. Do not ask about the band. Do not ask who he is.
NOTE 2: It is LOUD. Close the door. Something in the heavy zone keeps answering it.";
}
