using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-014 "The Concrete Man" (Whitewings; photo simpleinsomnia). LCZ Safe-class room kept the way
/// the procedures ask: Robert Chetford in an armchair facing a (painted) window, music playing as
/// constantly as possible and nothing written after 1937, a security camera in the room (its
/// still feed on the observation desk's monitor).
/// He talks: what year it is, how stiff he feels. The wind-up gramophone runs down after a while;
/// silent, he only asks for the music. Wind it again and, glad of it, he tells you what he "saw
/// pass the window" (a hint about something near this room). SCPs pay him no attention; he's
/// always exactly where he was.
/// </summary>
public sealed class Scp014 : AnnexModule
{
    public override string Number => "014";
    public override string ObjectClass => "Safe";
    public override string Title => "The Concrete Man";
    public override string Zone => "LCZ";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 2; // no level in the article: Safe, Level 2

    const float H = 3.2f;
    const float FullWind = 70 * 150; // a full wind plays about two and a half minutes
    static readonly Vector3 ChairAt = new(0, 0, 7.4f);

    AnnexFigure _robert = null!;
    AudioStreamPlayer3D? _music;
    bool _warnedRestart;
    float _spring = 70 * 45; // the last wind is running out when you arrive
    bool _rewound, _toldSince, _metHim;
    int _talks;

    public override float? PhotoFov => 40;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(2.6f, 0, 9.4f), new Vector3(0, 1.0f, 7.4f));

    public override void Build()
    {
        float hw = Width / 2;
        var floor = AnnexMesh.Tex("planks.png", 1f, 0.8f);
        var wall = AnnexKit.Mat("officewall.jpg", new Color(0.95f, 0.86f, 0.7f));
        Shell(floor, wall, AnnexKit.Mat("ceiling.jpg", new Color(0.95f, 0.92f, 0.85f)), H);
        Kit.Light(new Vector3(0, H - 0.15f, 3.0f), new Color(1f, 0.9f, 0.75f), 0.9f, 9);
        Kit.Light(new Vector3(0, H - 0.15f, 7.0f), new Color(1f, 0.88f, 0.72f), 0.8f, 8);

        // a dado rail round the room (stopping short of the corners, so the rails never overlap)
        var rail = AnnexKit.Mat("wood.jpg", new Color(0.5f, 0.32f, 0.2f));
        Kit.Box(new Vector3(0, 0.95f, Depth - 0.015f), new Vector3(Width - 0.1f, 0.06f, 0.03f), rail, 2f, false);
        foreach (float x in new[] { -hw + 0.015f, hw - 0.015f })
            Kit.Box(new Vector3(x, 0.95f, Depth / 2 + 0.1f), new Vector3(0.03f, 0.06f, Depth - 0.6f), rail, 2f, false);

        // the "window": a painted country view in a sash frame, curtains drawn back
        Window(new Vector3(0, 1.75f, Depth), wall);

        // a rug, the armchair facing the window, Robert in it
        Kit.Box(new Vector3(0, 0.008f, 7.3f), new Vector3(2.6f, 0.012f, 2.0f), AnnexMesh.Solid(new Color(0.42f, 0.16f, 0.12f), 1f), 2f, false); // the rug, 2 mm clear of the floor
        Model("armchair014", ChairAt, 0, true);
        // Robert Chetford, "The Concrete Man": looks about 30, black hair, round face; committed 1915.
        // His skin is grey cracked concrete, his clothes 1910s wool (tools/annex_assets/robert014.py)
        _robert = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, Colors.White, AnnexMesh.AssetPath("robert014.png"));
        _robert.Position = ChairAt + new Vector3(0, 0, 0.06f);
        _robert.RotationDegrees = new Vector3(0, 180, 0);
        Root.AddChild(_robert);
        _robert.Seat(0.5f);
        _robert.Nod(-6);
        Click(ChairAt + new Vector3(0, 1.1f, 0.1f), 1.8f, Talk);

        // the gramophone on its table at his right hand, the records against the wall
        Model("sidetable014", new Vector3(0.95f, 0, 7.75f));
        Model("gramophone014", new Vector3(0.95f, 0.625f, 7.75f), 200); // horn out toward the room
        Click(new Vector3(0.95f, 0.8f, 7.75f), 1.6f, Wind);
        Model("records014", new Vector3(hw - 0.24f, 0, 5.6f), -90, true);
        Doc("SCP-014 Music Log", MusicLog, new Vector3(hw - 0.3f, 0.82f, 5.3f));
        _music = Loop("SFX\\SCP\\066\\Beethoven.ogg", new Vector3(0.95f, 1.0f, 7.75f), 9f, -4);

        // the observation desk by the door: the camera's feed, the file
        Model("desk", new Vector3(-3.3f, 0, 2.2f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-3.3f, 0, 3.1f), 0, 1f, false);
        CamFeed(new Vector3(-hw + 0.35f, H + CamFlush, Depth - 0.35f), 296, 22, 0, new Vector3(-2.9f, 0.78f, 2.12f), 0);
        Doc("Document SCP-014", DocText, new Vector3(-3.9f, 0.85f, 2.15f));
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-hw + 0.4f, 0, 5.2f), -90, 1f, true); // drawers to the room
    }

    /// <summary>The painted window: a country view (generated), a veneer sash frame and curtains.</summary>
    void Window(Vector3 at, Material wall)
    {
        const float w = 2.2f, h = 1.4f;
        var view = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(w, h) }, MaterialOverride = ViewMat(), Position = at + new Vector3(0, 0, -0.014f), RotationDegrees = new Vector3(0, 180, 0) };
        Root.AddChild(view);
        var frame = AnnexMesh.Tex("veneer.png", 1f, 0.75f);
        float z = at.Z - 0.035f;
        Kit.Box(new Vector3(at.X, at.Y + h / 2 + 0.05f, z), new Vector3(w + 0.22f, 0.1f, 0.07f), frame, 2f, false);
        Kit.Box(new Vector3(at.X, at.Y - h / 2 - 0.06f, z - 0.03f), new Vector3(w + 0.3f, 0.08f, 0.12f), frame, 2f, false); // sill (back 5 mm off the wall and the rail behind it)
        foreach (float sx in new[] { -1f, 1f })
            Kit.Box(new Vector3(at.X + sx * (w / 2 + 0.05f), at.Y, z), new Vector3(0.1f, h + 0.02f, 0.062f), frame, 2f, false); // slimmer than the head, so faces never meet
        Kit.Box(new Vector3(at.X, at.Y, z + 0.005f), new Vector3(0.04f, h - 0.02f, 0.05f), frame, 2f, false);           // mullion
        Kit.Box(new Vector3(at.X, at.Y + 0.1f, z + 0.012f), new Vector3(w - 0.02f, 0.04f, 0.03f), frame, 2f, false);    // transom
        // curtains: a few staggered folds each side
        var cloth = AnnexKit.Mat("cloth.jpg", new Color(0.55f, 0.18f, 0.16f));
        foreach (float sx in new[] { -1f, 1f })
            for (int i = 0; i < 4; i++)
                Kit.Box(new Vector3(at.X + sx * (w / 2 + 0.22f + i * 0.11f), 1.55f, at.Z - 0.12f - (i % 2) * 0.035f), new Vector3(0.12f, 2.5f - i * 0.03f, 0.04f), cloth, 2f, false);
        // daylight from the "window"
        Kit.Light(at + new Vector3(0, 0, -0.6f), new Color(0.85f, 0.92f, 1f), 0.35f, 4, false, false);
    }

    /// <summary>A painted 1910s country view: sky, hills, a row of trees, a road.</summary>
    static StandardMaterial3D ViewMat()
    {
        const int W = 330, Hh = 210;
        var img = Image.CreateEmpty(W, Hh, false, Image.Format.Rgb8);
        var rng = new System.Random(14);
        for (int y = 0; y < Hh; y++)
            for (int x = 0; x < W; x++)
            {
                float v = y / (float)Hh;
                float hill = 0.55f + 0.06f * Mathf.Sin(x * 0.03f) + 0.03f * Mathf.Sin(x * 0.11f + 1);
                float hill2 = 0.66f + 0.04f * Mathf.Sin(x * 0.05f + 2);
                float n = (float)rng.NextDouble() * 0.04f;
                Color c;
                if (v < hill) c = new Color(0.62f, 0.74f, 0.86f).Lerp(new Color(0.9f, 0.88f, 0.8f), v / hill * 0.8f);
                else if (v < hill2) c = new Color(0.42f, 0.52f, 0.36f);
                else c = new Color(0.5f, 0.6f, 0.32f).Lerp(new Color(0.42f, 0.5f, 0.26f), (v - hill2) * 2);
                // the road winding down to the front
                float road = W / 2f + Mathf.Sin(v * 9) * 30 * (1 - v);
                if (v > hill2 && Mathf.Abs(x - road) < 4 + (v - hill2) * 60) c = new Color(0.72f, 0.66f, 0.52f);
                img.SetPixel(x, y, new Color(c.R - n, c.G - n, c.B - n));
            }
        // trees along the near hill
        for (int t = 0; t < 14; t++)
        {
            int cx = 10 + t * 23 + rng.Next(8), cy = (int)(Hh * 0.6f) + rng.Next(6);
            int rad = 7 + rng.Next(5);
            for (int y = -rad; y <= rad; y++)
                for (int x = -rad; x <= rad; x++)
                    if (x * x + y * y * 1.4f < rad * rad && cx + x >= 0 && cx + x < W && cy + y >= 0 && cy + y < Hh)
                        img.SetPixel(cx + x, cy + y, new Color(0.2f, 0.32f, 0.18f).Lerp(new Color(0.3f, 0.42f, 0.22f), (float)rng.NextDouble() * 0.5f));
        }
        var m = new StandardMaterial3D { AlbedoTexture = ImageTexture.CreateFromImage(img), Roughness = 1f, MetallicSpecular = 0.1f };
        return m;
    }

    // ---------------------------------------------------------------- the gramophone

    bool Playing => _spring > 0;

    void Wind()
    {
        bool was = Playing;
        _spring = FullWind;
        Sfx.Play3D(_robert, "SFX\\Interact\\LeverFlip.ogg", 5, 0.5f);
        if (_music != null) { _music.PitchScale = 1f; if (!_music.Playing) _music.Play(); }
        if (!was) { _rewound = true; _toldSince = false; Say("You crank the gramophone and lower the needle. The record starts again.", 5); }
        else Say("You give the crank a few more turns.", 3);
    }

    public override void Tick(float ft)
    {
        PeopleTick(ft);
        if (_spring > 0)
        {
            _spring -= ft;
            // the spring running out: the music sags and slows
            if (_music != null) _music.PitchScale = Mathf.Lerp(0.55f, 1f, Mathf.Clamp(_spring / (70 * 7f), 0, 1));
            if (_spring <= 0)
            {
                _music?.Stop();
                if (PlayerInside) Say("The record slows, drags, and stops.", 5);
            }
        }
        // run down means silent: nothing else may start the record (the loop was created Autoplay, and a
        // player re-entering the tree starts it again - heard "every so often" after it had stopped)
        else if (_music != null && _music.Playing)
        {
            _music.Stop();
            if (!_warnedRestart) { _warnedRestart = true; GD.Print("SCP-014: the record restarted with the spring run down; stopped it"); }
        }
    }

    // ---------------------------------------------------------------- the facility's people
    // (user request 2026-12-09: NPC interactions) Robert asks anyone who passes to start the music.
    // A Class-D or a researcher nearby, not running for their life, goes in and winds the
    // gramophone, and he thanks them; then they go back to whatever they were doing.

    static readonly Vector3 CrankFront = new(0.95f, 0, 7.1f);
    ScpcbD.World.Npcs.NpcHuman? _winder;
    float _winderT, _lookT = 70 * 3;
    static readonly bool PopLog = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--poplog") >= 0;

    void PeopleTick(float ft)
    {
        if (_winder != null)
        {
            _winderT -= ft;
            if (!GodotObject.IsInstanceValid(_winder) || _winder.IsDead || _winder.GoalName is "Flee" or "Fight" or "Surrender" || _winderT <= 0) { _winder = null; return; }
            var at = L(_winder.GlobalPosition);
            if (new Vector2(at.X - CrankFront.X, at.Z - CrankFront.Z).Length() < 1.0f)
            {
                _spring = FullWind;
                Sfx.Play3D(_robert, "SFX\\Interact\\LeverFlip.ogg", 5, 0.5f);
                if (_music != null) { _music.PitchScale = 1f; if (!_music.Playing) _music.Play(); }
                if (PlayerInside || DistTo(CrankFront) < 10) Say($"{_winder.DisplayName} cranks the gramophone. Robert: \"Oh, thank you, thank you. It's so quiet without it.\"", 5);
                if (PopLog) GD.Print($"[014] {_winder.Name} wound the gramophone");
                _winder.GoVia(W(AnnexWorld.DoorInside), W(AnnexWorld.DoorOutside));
                _winder = null;
            }
            return;
        }
        if (Playing || (_lookT -= ft) > 0) return;
        _lookT = 70 * 3;
        var door = W(AnnexWorld.DoorOutside);
        foreach (var h in ScpcbD.World.Npcs.NpcHuman.All)
        {
            if (!GodotObject.IsInstanceValid(h) || h.IsDead || !h.Autonomous || h.Role == ScpcbD.World.Npcs.HumanRole.Guard) continue;
            if (h.GoalName is not ("Idle" or "Wander" or "Explore" or "Hold" or "Escape")) continue;
            var l = L(h.GlobalPosition);
            bool near = InsideLocal(l) || h.GlobalPosition.DistanceTo(door) < 10;
            if (!near || Rand(0, 2) != 0) continue;
            _winder = h; _winderT = 70 * 40;
            h.GoVia(door, W(AnnexWorld.DoorInside), W(CrankFront));
            if (PopLog) GD.Print($"[014] {h.Name} goes to wind the gramophone");
            if (PlayerInside) Say($"Robert, to someone in the doorway: \"Excuse me - would you be so kind as to start the music again?\"", 5);
            return;
        }
    }

    public override string Describe() => Playing ? $"music {_spring / 70:0}s" : "silent";

    // ---------------------------------------------------------------- Robert

    void Talk()
    {
        if (!Playing)
        {
            A.Ui.ShowDialog("Robert Chetford", _metHim
                ? "Would you be so kind as to start the music again? It's terribly quiet. I can't abide the quiet."
                : "Oh, hello. Forgive me for not getting up. Would you start the gramophone? It's gone so quiet in here.", new[] { "Leave him be." }, _ => A.Ui.CloseDialog());
            _metHim = true;
            return;
        }
        _metHim = true;
        var opts = new List<(string q, System.Func<string> a)>
        {
            ("What year is it?", () => Year()),
            ("How are you feeling?", () => Feeling()),
        };
        if (_rewound && !_toldSince) opts.Insert(0, ("You look happier.", () => { _toldSince = true; return SawLine(); }));
        else opts.Add(("Seen anything out the window?", () => _toldSince ? "Only the trees. You'll keep the music going? Thank you." : "Nothing much. The music helps me watch, you know. When it stops I can't keep my eyes on anything."));
        A.Ui.ShowDialog("Robert Chetford", Greeting(), opts.Select(o => o.q).Append("Goodbye.").ToArray(), pick =>
        {
            if (pick < 0 || pick >= opts.Count) { A.Ui.CloseDialog(); return; }
            A.Ui.ShowDialog("Robert Chetford", opts[pick].a(), new[] { "..." }, _ => A.Ui.CloseDialog());
        });
        _talks++;
    }

    string Greeting() => (_talks % 4) switch
    {
        0 => "Good day to you. Lovely piece, isn't it? Beethoven never tires.",
        1 => "You again. I don't mind the company. The nurses never stay.",
        2 => "Is it raining? I thought I heard rain. Or it might be the record.",
        _ => "Please, sit, if you can find a chair. I'd offer mine, but I'm rather stuck in it.",
    };

    static string Year() => Rand(0, 2) switch
    {
        0 => "It's nineteen-fifteen, of course. Spring, I think. They've moved me from Norwich, haven't they? The window's different.",
        1 => "Nineteen-sixteen? I lose track. Nobody ever brings me a newspaper. Is the war over? Did we go in after all?",
        _ => "Don't tease. Nineteen-fifteen. You look like you've come from a long way off, dressed like that.",
    };

    static string Feeling() => Rand(0, 2) switch
    {
        0 => "Stiffer than yesterday. My knees first, then the hips. It's creeping up. I'll be concrete through and through by Christmas, you'll see.",
        1 => "I can't feel my feet at all now. The doctors say I'm imagining it. They tap my legs with little hammers and write things down.",
        _ => "Heavy. Like wet cement setting. I don't hurt, you understand. I'm just... setting.",
    };

    /// <summary>After you've wound the gramophone again: what he "saw pass the window": something near this room.</summary>
    string SawLine()
    {
        var (what, where) = NearbyThing();
        return what == null
            ? "Thank you, truly. While it was quiet I thought I saw someone go by the window, but there was nobody. Only the trees, swaying."
            : $"Ah, that's better. Thank you. While it was quiet, the strangest thing went past the window: {what}. Heading {where}. I'd keep away from there, if I were you.";
    }

    /// <summary>A notable room near this module (a few cells), described in his words, and its compass direction.</summary>
    (string? what, string where) NearbyThing()
    {
        var notable = new Dictionary<string, string>
        {
            ["room049"] = "a gentleman in a bird mask, like a plague doctor from a picture book",
            ["room106"] = "an old man all gone rotten, sinking into the ground as he walked",
            ["room173"] = "a statue, a horrid daubed thing, and it moved only while I blinked",
            ["room2gw"] = "workmen running, and a smell like rotten eggs, near the big valves",
            ["room2gw_b"] = "workmen running, and a smell like rotten eggs, near the big valves",
            ["checkpoint1"] = "a crowd at the gates, and the gates standing open",
            ["checkpoint2"] = "a crowd at the gates, and the gates standing open",
            ["914"] = "a great clockwork engine, ticking, with doors either side",
            ["room2tesla_lcz"] = "lightning, indoors, crackling across a passage",
            ["room2tesla"] = "lightning, indoors, crackling across a passage",
            ["room012"] = "a man in a white coat, weeping, with a pen in his hand",
            ["room205"] = "a lady and her shadows, dancing",
            ["lockroom"] = "a room of steel doors, opening and shutting by themselves",
            ["room2storage"] = "a man in a grey suit carrying boxes, with no face to speak of",
        };
        var me = Root.GlobalPosition;
        var cands = new List<(string what, Vector3 at)>();
        foreach (var r in Facility.Layout.Rooms)
        {
            var at = Units.FromBlitz(r.X, 0, r.Z);
            if (at.DistanceTo(me) > 16 * 4.5f) continue;
            if (notable.TryGetValue(r.Template.Name, out var w)) cands.Add((w, at));
        }
        foreach (var m in A.Modules)
            if (m != this && m.Root.GlobalPosition.DistanceTo(me) < 16 * 3.5f)
                cands.Add(($"a door with \"SCP-{m.Number}\" on it, and something behind it knocking", m.Root.GlobalPosition));
        if (cands.Count == 0) return (null, "");
        var c = cands[Rand(0, cands.Count - 1)];
        var d = c.at - me;
        string dir = Mathf.Abs(d.X) > Mathf.Abs(d.Z) ? (d.X > 0 ? "east" : "west") : (d.Z < 0 ? "north" : "south");
        return (c.what, dir);
    }

    public override void Test(string arg)
    {
        if (arg == "silent") _spring = 70;
        if (arg == "wind") { _spring = 0; Wind(); Talk(); }
        if (arg == "talk") Talk();
    }

    // ---------------------------------------------------------------- documents

    const string DocText = @"Item #: SCP-014

Object Class: Safe

Special Containment Procedures: SCP-014 is to be kept seated in an armchair in a standard containment room, facing a window or, where no window is available, a suitable painted view. Music is to be played for SCP-014 at regular intervals, ideally without interruption; no piece composed after 1937 is to be used. A security camera is to be kept in SCP-014's room at all times.

Description: SCP-014 is a Caucasian male, Robert Chetford, apparently around thirty years of age. SCP-014 cannot move and shows no metabolic activity; he does not eat, sleep or age. He is fully able to converse, and will do so politely with anyone who visits.

SCP-014 was first confined in 1915 at Norwich Asylum, Connecticut, after complaining that he was ""turning to concrete"". He continues to report that the condition is progressing.

SCP-014 believes the current year to be 1915 or 1916. Staff are not to correct him.

Note: SCP-014 becomes agitated when the music stops, and will speak of nothing else until it is restarted. Personnel are reminded that the gramophone must be wound.";

    const string MusicLog = @"SCP-014 MUSIC LOG

Permitted: works composed no later than 1937.

Currently on the gramophone:
  Beethoven - Symphony (78 rpm set, 4 sides)

Shelf:
  Chopin - Nocturnes
  Elgar - Salut d'Amour
  Debussy - Clair de Lune
  Scott Joplin - The Entertainer
  Caruso - Vesti la giubba
  Gershwin - Rhapsody in Blue (1924)
  Holst - The Planets, II. Venus

REMOVED (post-1937, do not play):
  [three titles struck out]

Wind the gramophone at every visit. He notices.";
}
