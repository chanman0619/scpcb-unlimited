using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-007 "Abdominal Planet" (Unknown Author). LCZ sealed 10 m apartment cell behind an
/// observation window and a Level 3 door: bed, bookshelf, a chess game in progress, and SCP-007,
/// a friendly man with a small planet where his abdomen should be. Click him to talk; look down to
/// watch the planet turn. Bring him something computer-like (S-NAV or radio) and he hands over the
/// doctor's chess notes, with a door code he overheard (the module's supply closet). Ask him for a
/// game and you play him on a real board (ChessUi): easy, then intermediate, then expert as you beat
/// him, with an achievement for each level. In the full
/// game he can be found dead if 049 or 106 reaches his room (not in the annex).
/// </summary>
public sealed class Scp007 : AnnexModule
{
    public override int EntranceKey => 3; // no level in the article: Euclid, Level 3
    public override string Number => "007";
    public override string Title => "Abdominal Planet";
    public override float Width => 14f;
    public override float Depth => 16f;

    const float H = 3.4f, Win = 5f;
    NpcHuman _man = null!;
    Node3D _planet = null!, _clouds = null!;
    readonly string _code = Rng.Next(1000, 10000).ToString();
    bool _gaveNotes;
    int _talks;
    int _chessLevel;  // 0 easy, 1 intermediate, 2 expert: he plays harder each time you beat him
    int _chessGames;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.6f, 0, 8.9f), new Vector3(-0.6f, 1.35f, 10.4f));

    public override void Build()
    {
        var floor = AnnexKit.Mat("tilefloor.jpg");
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(floor, wall, AnnexKit.Mat("ceiling.jpg"), H);
        float hw = Width / 2;
        Partition(new Vector3(-hw, 0, Win), new Vector3(hw, 0, Win), H, wall,
            new AnnexKit.Hole(1.5f, 6f, 1.0f, 2.4f, true),
            new AnnexKit.Hole(10.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(3.5f, 0, Win), 0, keycard: 3);
        Kit.Plate("SCP-007\nRESIDENT", new Vector3(3.5f, 2.85f, Win - 0.134f), 180, 0.55f, AnnexPlates.Style.Black);
        Kit.Light(new Vector3(0, H - 0.15f, 2.5f), new Color(1f, 0.97f, 0.9f), 0.9f, 9);
        // supply closet on the corridor's left end, keypad with the overheard code
        Partition(new Vector3(-hw, 0, 4.7f), new Vector3(-4.5f, 0, 4.7f), H, wall);
        Partition(new Vector3(-4.5f, 0, 0), new Vector3(-4.5f, 0, 4.7f), H, wall, new AnnexKit.Hole(2.55f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(-4.5f, 0, 2.55f), 90, code: _code, pocket: 2.25f);
        Item("S-NAV 300 Navigator", "nav", new Vector3(-6, 0.05f, 1.3f));
        Item("Level 3 Key Card", "key3", new Vector3(-5.5f, 0.05f, 2.6f));

        // the apartment: warm light, bed, bookshelf, chess table, armchair
        Kit.Light(new Vector3(-2, H - 0.15f, 10), new Color(1f, 0.88f, 0.72f), 1.0f, 10);
        Kit.Light(new Vector3(4, H - 0.15f, 12), new Color(1f, 0.88f, 0.72f), 0.8f, 8);
        var wood = AnnexKit.Mat("wood.jpg");
        Model("bed", new Vector3(-5.6f, 0, 14.4f), 180, true);
        Model("bookcase", new Vector3(6.75f, 0, 11.6f), 90, true);
        Model("bookcase", new Vector3(6.75f, 0, 12.7f), 90, true);
        Model("chesstable", new Vector3(0.5f, 0, 11), 0, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(0.5f, 0, 12.2f), 0, 1f, false); // faces the chess table
        Doc("Document SCP-007", DocText, new Vector3(1.3f, 0.85f, Win - 0.6f));
        Model("desk", new Vector3(1.5f, 0, Win - 0.6f), 0, true);

        // SCP-007 himself, standing by the chess table, and his planet
        _man = Human(NpcHuman.Kind.ClassD, new Vector3(-0.6f, 0, 10.4f), 0, "SCP-007");
        _man.Gravity = true;
        _man.Reskin("civ007.jpg");   // his own clothes, a pale shirt and dark trousers (user 2026-12-11: "look a little better")
        // where his abdomen should be: a hollow ringed with skin, the shirt rolled up above it, and the planet set
        // into it, its axis tilted like a world's
        var skin = AnnexMesh.Solid(new Color(0.56f, 0.4f, 0.32f), 0.7f);
        var shirt = AnnexMesh.Solid(new Color(0.42f, 0.48f, 0.56f), 0.95f);
        var hollow = new Node3D { Position = new Vector3(0, 0.52f, -0.1f) };
        _man.AddChild(hollow);
        AnnexMesh.Ball(hollow, new Vector3(0, 0, 0.05f), 0.2f, AnnexMesh.Solid(new Color(0.01f, 0.01f, 0.02f), 1f), new Vector3(1, 1, 0.5f));   // the dark space behind it
        AnnexMesh.Torus(hollow, new Vector3(0, 0, -0.02f), 0.178f, 0.012f, skin, new Vector3(90, 0, 0));   // a thin lip of skin round its widest part
        var roll = new Node3D { Position = new Vector3(0, 0.185f, 0.0f), RotationDegrees = new Vector3(0, 0, 90) };
        hollow.AddChild(roll);
        AnnexMesh.Cyl(roll, Vector3.Zero, 0.022f, 0.26f, shirt, null, 12);   // the shirt's hem rolled up above it
        _planet = new Node3D { Position = new Vector3(0, 0.52f, -0.12f), RotationDegrees = new Vector3(0, 0, 23) };
        _man.AddChild(_planet);
        var world = new StandardMaterial3D { AlbedoTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("planet.png")), Roughness = 0.45f, EmissionEnabled = true, Emission = new Color(0.02f, 0.05f, 0.1f) };
        _planet.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.17f, Height = 0.34f, RadialSegments = 48, Rings = 24 }, MaterialOverride = world });
        _clouds = new Node3D();
        _planet.AddChild(_clouds);
        var cloud = new StandardMaterial3D { AlbedoTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("clouds.png")), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Back };
        _clouds.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.178f, Height = 0.356f, RadialSegments = 48, Rings = 24 }, MaterialOverride = cloud });
        // a thin glowing atmosphere
        _planet.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.186f, Height = 0.372f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.7f, 1f, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Front } });
        Click(_planet, 2.2f, Talk);
    }

    const string DocText =
        "Item #: SCP-007\nObject Class: Euclid\n\n" +
        "Special Containment Procedures: SCP-007 lives in a furnished 10 m apartment cell. He is to be given " +
        "reading material and a chess partner on request. **He is not to be allowed near computer equipment " +
        "without supervision; he finds them fascinating and will ask to keep them.**\n\n" +
        "Description: SCP-007 is a Caucasian male. In place of his abdomen there is a planet about 35 cm across, " +
        "with oceans, continents and weather. It rotates once every 51 minutes. SCP-007 feels the weather on it " +
        "as mild sensations and is otherwise in good health and good spirits.\n\n" +
        "— original article: Unknown Author (CC BY-SA 3.0)";

    void Talk()
    {
        if (_dead) { Say("He's dead. The little planet on the floor is dark, its oceans still."); return; }
        // face the player
        _man.Yaw = YawToward(_man.GlobalPosition, Player.GlobalPosition);
        var held = Inv.SelectedItem;
        bool gadget = held != null && (held.Data.TempName == "nav" || held.Data.TempName.Contains("radio"));
        _talks++;
        var opts = new System.Collections.Generic.List<string> { "Fancy a game of chess?", "What's going on out there?", "How's the weather?", "Mind if I look?" };
        if (gadget && !_gaveNotes) opts.Add($"Here, you can have this {held!.Data.Name}.");
        opts.Add("Goodbye.");
        string hello = _talks == 1 ? "Oh! A visitor. Sorry about the mess, I wasn't told anyone was coming. Are those alarms for you?" : "Back again? Pull up a chair.";
        A.Ui.ShowDialog("SCP-007", hello, opts.ToArray(), pick =>
        {
            if (pick < 0 || pick >= opts.Count) return;
            string o = opts[pick];
            if (o.StartsWith("Fancy")) { OfferChess(); return; }
            if (o.StartsWith("What's")) A.Ui.ShowDialog("SCP-007", "The alarms started a while ago. Nobody came for chess. I heard running, and something heavy dragging past the door. I'd stay away from the heavy containment side, if I were you.", new[] { "Thanks." }, null);
            else if (o.StartsWith("How's")) A.Ui.ShowDialog("SCP-007", "Stormy over the southern ocean, it tickles. There's a cyclone forming. And it's dawn over the big continent. I can feel it warming.", new[] { "..." }, null);
            else if (o.StartsWith("Mind")) { Say("You look down. Clouds drift over a blue ocean where his stomach should be. Lightning flickers on the night side.", 8); }
            else if (o.StartsWith("Here"))
            {
                Inv.RemoveItem(held!);
                _gaveNotes = true;
                A.Ui.ShowDialog("SCP-007", "For me? Oh, that's wonderful. Here, take Dr. Hale's chess notes. He always muttered the supply closet code while he played, he thought I didn't listen. It's written in the margin.", new[] { "Thank you." }, null);
                Doc("Dr. Hale's Chess Notes", $"e4 e5  Nf3 Nc6  Bb5 a6 ...\n\nHe's getting better. Must stop letting him win.\n\n(in the margin, in SCP-007's handwriting:)\n\"closet {_code}\"", new Vector3(-0.2f, 0.05f, 9.6f));
            }
        });
    }

    static readonly string[] ChessOffer =
    {
        "Oh, would you? Nobody's played me in days. I'll go easy on you, promise. You take White.",
        "A rematch! Alright, I won't be letting you off so lightly this time. White's yours again.",
        "No more holding back, then. I'll warn you, Dr. Hale only ever beat me once. White to move.",
    };

    void OfferChess()
    {
        A.Ui.ShowDialog("SCP-007", ChessOffer[_chessLevel], new[] { "Let's play.", "Maybe later." }, pick =>
        {
            if (pick != 0) return;
            StartChess();
        });
    }

    void StartChess()
    {
        _chessGames++;
        Player.Playable = false;
        // co-op: a joined player plays on their own machine (he thinks there too); the result comes back here
        if (AnnexUi.ForRemote("Chess", _chessLevel, Weather, new System.Action<int>(r => ChessOver(r == 99 ? null : r)))) return;
        A.Ui.Chess.Remark = mv => Rng.Next(5) == 0 ? Weather[Rng.Next(Weather.Length)] : "";
        A.Ui.Chess.Begin(_chessLevel, ChessOver);
    }

    static readonly string[] Weather =
    {
        "\"Mm. Drizzle over the northern islands.\"",
        "\"That one made the tide come in.\"",
        "\"There's a thunderstorm brewing. Not about the game, honestly.\"",
        "\"Sunrise over the big continent. Lovely.\"",
        "\"Hm. Hmm. Yes.\"",
    };

    void ChessOver(int? result)
    {
        Player.Playable = true;
        if (result == null) { Say("You get up from the table. SCP-007 looks a little disappointed.", 4); return; }
        if (result == 0) { A.Ui.ShowDialog("SCP-007", "A draw! The tides can't decide which way to go. Good game.", new[] { "Good game." }, null); return; }
        if (result < 0)
        {
            string[] lose = { "Good game! Don't feel bad, I've had a lot of practice. Another?", "Ha! The sun's come out over the eastern sea. That means I enjoyed that.", "Checkmate. You played well, though. Dr. Hale never lasted that long." };
            A.Ui.ShowDialog("SCP-007", lose[_chessLevel], new[] { "Again.", "Later." }, p => { if (p == 0) StartChess(); });
            return;
        }
        int won = _chessLevel;
        if (Player.IsLocal) ScpcbD.Core.Achievements.Give(won switch { 0 => ScpcbD.Core.Achievements.Chess007Easy, 1 => ScpcbD.Core.Achievements.Chess007Mid, _ => ScpcbD.Core.Achievements.Chess007Expert });
        string[] win =
        {
            "Well played! I was going easy, mind you. Next time I'll actually try.",
            "You beat me properly that time. Alright, no more mercy. Next game, I play my best.",
            "...Remarkable. Nobody's beaten me like that since I came here. There's a rainbow over the southern ocean. I think that's for you.",
        };
        _chessLevel = Mathf.Min(_chessLevel + 1, 2);
        A.Ui.ShowDialog("SCP-007", win[won], new[] { "Thanks for the game." }, null);
    }

    int _scan;
    bool _dead;

    /// <summary>SCP-049 or SCP-106 reaching his room kills him; the planet goes dark on the floor.</summary>
    void CheckIntruders()
    {
        if (_dead || ++_scan % 70 != 0) return;
        foreach (var n in ScpcbD.World.Npcs.ScpNodes.Under(A.GetParent())) // SCP-049 and SCP-106 live at the game root
        {
            if (n is not (ScpcbD.World.Npcs.Npc049 or ScpcbD.World.Npcs.Npc106) || n is not Node3D n3) continue;
            var lp = L(n3.GlobalPosition);
            if (InsideLocal(lp) && lp.Z > Win) { Die(); return; }
        }
    }

    public void Die()
    {
        _dead = true;
        _man.SetFrame(0); _man.State = 8; _man.CurrSpeed = 0; _man.SetFrame(19); _man.IsDead = true;
        var gp = _planet.GlobalPosition;
        _planet.Reparent(Root);
        _planet.GlobalPosition = new Vector3(gp.X, Root.GlobalPosition.Y + 0.17f, gp.Z) + (gp - _man.GlobalPosition) with { Y = 0 };
        foreach (var c in _planet.FindChildren("*", "MeshInstance3D", true, false))
            if (((MeshInstance3D)c).MaterialOverride is StandardMaterial3D m) { var d = (StandardMaterial3D)m.Duplicate(); d.EmissionEnabled = false; d.AlbedoColor = d.AlbedoColor.Darkened(0.75f); ((MeshInstance3D)c).MaterialOverride = d; }
    }

    public override void Tick(float ft)
    {
        if (!GodotObject.IsInstanceValid(_man)) return;
        CheckIntruders();
        if (_dead) return;
        // idle, rooted; planet and clouds turn
        _man.State = 0;
        _planet.RotateY(0.0025f * ft);
        _clouds.RotateY(0.004f * ft);
        _clouds.RotateX(0.0007f * ft);
    }

    public override void Test(string arg)
    {
        if (arg == "die") { Die(); return; }
        if (arg == "perft")
        {
            // standard move-generator totals: start 20/400/8902/197281, kiwipete 48/2039/97862
            var st = ChessBoard.Start();
            GD.Print($"perft start: {st.Perft(1)} {st.Perft(2)} {st.Perft(3)} {st.Perft(4)}");
            var kp = ChessBoard.FromFen("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1");
            GD.Print($"perft kiwipete: {kp.Perft(1)} {kp.Perft(2)} {kp.Perft(3)}");
            var p3 = ChessBoard.FromFen("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1");
            GD.Print($"perft pos3: {p3.Perft(1)} {p3.Perft(2)} {p3.Perft(3)} {p3.Perft(4)}");
            return;
        }
        if (arg.StartsWith("selfplay"))
        {
            int lvl = arg.Length > 8 ? arg[8] - '0' : 2;
            GD.Print($"selfplay L{lvl}: " + A.Ui.Chess.SelfPlay(lvl, 16));
            return;
        }
        if (arg.StartsWith("chess"))
        {
            // chess / chess1 / chess2: open the board at a level; chessmate: a mate-in-one for White
            if (arg.Length == 6 && char.IsDigit(arg[5])) _chessLevel = arg[5] - '0';
            StartChess();
            if (arg is "chessmate" or "chesswin") { A.Ui.Chess.LoadForTest("6k1/5ppp/8/8/8/8/5PPP/R5K1 w - - 0 1"); A.Ui.Chess.TestMove("a1a8"); }
            if (arg == "chesswin") A.Ui.Chess.TestFinish();
            return;
        }
        Talk();
    }

    public override string Describe() => $"code {_code} notes {_gaveNotes} chess L{_chessLevel} games {_chessGames}";
}
