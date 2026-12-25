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
/// SCP-134 "Star-Eyed Child" (unknown author, rewritten by Skali Sharpnose, then by Voct). User-approved card 2026-12-22 ("Approve, talk
/// only"). LCZ Level 3: a padded, tidy 6 x 8 m bedroom with a staff window. A blind girl the staff call Stella; when the lights are off,
/// the stars in her eyes light the room. The player can talk to her (by her name, not her number) and the room is a safe place. No quest,
/// no reward. Hard limits (she's a child): nobody and nothing can hurt, frighten or move her, and no monster ever comes in.
/// </summary>
public sealed class Scp134 : AnnexModule
{
    public override string Number => "134";
    public override string Title => "Star-Eyed Child";
    public override string ObjectClass => "Safe";
    public override float Width => 6.3f;
    public override float Depth => 11.4f;
    public override int EntranceKey => 3;   // changes to her room need Level 3 approval

    const float H = 2.7f, RoomZ = 3.2f;
    static readonly Vector3 SitAt = new(0.35f, 0.012f, 7.1f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    Node3D _girl = null!, _head = null!, _stars = null!, _armL = null!, _armR = null!, _sky = null!; OmniLight3D _glow = null!;
    readonly List<(OmniLight3D l, float e)> _lamps = new();
    bool _dark, _met, _numbered; float _t, _headYaw, _pushT; int _greet, _howl, _starsN, _toysN, _heard;

    public override (Vector3 eye, Vector3 at) Photo => (SitAt + new Vector3(-0.35f, 0, -2.2f), SitAt + new Vector3(0, 0.4f, 0));
    public override float? PhotoFov => 26;

    /// <summary>Nothing hunts anybody in here (AnnexWorld.Living leaves them out, monsters are turned back at the door).</summary>
    bool Safe(Vector3 g) { var l = L(g); return InsideLocal(l); }

    public override void Build()
    {
        float hw = Width / 2; var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        Partition(new Vector3(-hw, 0, RoomZ), new Vector3(hw, 0, RoomZ), H, wall, new AnnexKit.Hole(0.6f, 2.0f, 1.0f, 2.05f, true), new AnnexKit.Hole(hw + 1.75f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(1.75f, 0, RoomZ), 0).Vertical = true;   // a shutter: the wall ends too soon for sliding leaves
        Kit.Light(new Vector3(0, H - 0.15f, 1.6f), new Color(1f, 0.97f, 0.92f), 0.8f, 5);
        foreach (float z in new[] { 5.4f, 9.2f }) { var l = Kit.Light(new Vector3(0, H - 0.15f, z), new Color(1f, 0.92f, 0.8f), 0.85f, 6.5f); _lamps.Add((l, l.LightEnergy)); }

        // the staff side: a desk under the window, the file, tutoring notes, the light switch
        Model("desk", new Vector3(-1.55f, 0, RoomZ - WallT / 2 - 0.42f), 0, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-1.5f, 0, 1.75f), 175, 1f, true);
        Doc("Document SCP-134", DocText, new Vector3(-1.85f, 0.79f, RoomZ - WallT / 2 - 0.5f)); Doc("SCP-134 Handler's Note", Note, new Vector3(-1.3f, 0.79f, RoomZ - WallT / 2 - 0.45f)); Doc("SCP-134 Tutoring Log", Tutor, new Vector3(-0.98f, 0.79f, RoomZ - WallT / 2 - 0.62f));
        Model("cabinet041", new Vector3(hw - 0.4f, 0, 1.2f), 90, true);
        WallMount(Kit.Plate("HER NAME IS STELLA.\nNO TESTS IN THIS ROOM.\nPUT THINGS BACK WHERE THEY WERE.", new Vector3(0.55f, 2.34f, RoomZ - WallT / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.White), "134 name");
        foreach (var (x, z, yaw) in new[] { (0.55f, RoomZ - WallT / 2 - 0.012f, 0f), (0.55f, RoomZ + WallT / 2 + 0.012f, 180f) })
        {
            Kit.Box(new Vector3(x, 1.12f, z), new Vector3(0.09f, 0.13f, 0.024f), AnnexMesh.Solid(new Color(0.85f, 0.84f, 0.8f), 0.8f), 1f, false); Kit.Box(new Vector3(x, 1.125f, z + (yaw == 0 ? -0.016f : 0.016f)), new Vector3(0.025f, 0.045f, 0.012f), AnnexMesh.Solid(new Color(0.7f, 0.69f, 0.65f), 0.8f), 1f, false);
            ClickBox(new Vector3(x, 1.12f, z), new Vector3(0.07f, 0.09f, 0.03f), 1.2f, Switch);
        }

        // her room: padded to shoulder height, a soft floor, everything where she left it
        var pad = AnnexMesh.Solid(new Color(0.8f, 0.75f, 0.69f), 1); var seam = AnnexMesh.Solid(new Color(0.7f, 0.65f, 0.6f), 1); float z0 = RoomZ + WallT / 2, len = Depth - z0;
        for (int i = 0; i < 8; i++) for (int y = 0; y < 2; y++)
            foreach (int s in new[] { -1, 1 }) AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.07f, 0.66f, len / 8 - 0.012f), 0.03f), pad, Root, new Vector3(s * (hw - 0.03f), 0.345f + y * 0.672f, z0 + len * (i + 0.5f) / 8));
        for (int i = 0; i < 6; i++) for (int y = 0; y < 2; y++) AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3((Width - 0.14f) / 6 - 0.012f, 0.66f, 0.07f), 0.03f), pad, Root, new Vector3(-hw + 0.07f + (Width - 0.14f) * (i + 0.5f) / 6, 0.345f + y * 0.672f, Depth - 0.03f));
        Kit.Box(new Vector3(0, 0.006f, z0 + len / 2), new Vector3(Width - 0.16f, 0.012f, len - 0.1f), AnnexMesh.Solid(new Color(0.56f, 0.5f, 0.45f), 1), 1f, false);
        var rug = AnnexMesh.Solid(new Color(0.5f, 0.4f, 0.46f), 1); AnnexMesh.Cyl(Root, SitAt + new Vector3(-0.1f, 0.004f, -0.1f), 1.15f, 0.008f, rug, null, 48); AnnexMesh.Torus(Root, SitAt + new Vector3(-0.1f, 0.004f, -0.1f), 1.14f, 0.012f, seam);
        Model("bed134", new Vector3(-hw + 0.68f, 0, Depth - 1.1f), 0, true);
        Model("wardrobe134", new Vector3(hw - 0.35f, 0, 9.8f), 90, true); Model("chest134", new Vector3(hw - 0.31f, 0, 8.5f), 90, true);
        var hz = new Vector3(0.7f, 0, Depth - 0.42f); Kit.Box(hz + new Vector3(0, 0.24f, 0), new Vector3(1.1f, 0.03f, 0.5f), AnnexKit.Mat("wood.jpg"), 1f, true); foreach (int s in new[] { -1, 1 }) Kit.Box(hz + new Vector3(s * 0.48f, 0.112f, 0), new Vector3(0.05f, 0.224f, 0.42f), AnnexKit.Mat("wood.jpg"), 1f, false);
        Model("dollhouse134", hz + new Vector3(0, 0.256f, 0), 0, true);
        // the craft table, its corners rounded
        var tb = new Vector3(-hw + 0.62f, 0, 6.1f); AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.72f, 0.05f, 1.1f), 0.024f), AnnexKit.Mat("wood.jpg"), Root, tb + new Vector3(0, 0.5f, 0)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) AnnexMesh.Cyl(Root, tb + new Vector3(a * 0.28f, 0.24f, b * 0.46f), 0.025f, 0.475f, AnnexKit.Mat("wood.jpg"));
        Kit.Collider(tb + new Vector3(0, 0.26f, 0), new Vector3(0.72f, 0.52f, 1.1f)); Model("clay134", tb + new Vector3(0, 0.526f, -0.05f), 90);
        Kit.Box(tb + new Vector3(0.62f, 0.29f, 0), new Vector3(0.32f, 0.03f, 0.32f), AnnexKit.Mat("wood.jpg"), 1f, true); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) AnnexMesh.Cyl(Root, tb + new Vector3(0.62f + a * 0.12f, 0.137f, b * 0.12f), 0.016f, 0.275f, AnnexKit.Mat("wood.jpg"));
        Model("books134", new Vector3(1.55f, 0.013f, 6.4f), 35); Model("books134", new Vector3(-hw + 0.5f, 0.013f, 8.4f), 80);
        Model("mobile134", new Vector3(-hw + 0.75f, H - 0.004f, Depth - 1.5f), 0); Model("teaset134", new Vector3(2.3f, 0.012f, 4.5f), 150);
        WallMount(Model("felt134_0", new Vector3(-hw + 0.004f, 1.62f, 6.1f), -90), "134 felt a"); WallMount(Model("felt134_1", new Vector3(0.7f, 1.62f, Depth - 0.004f), 0), "134 felt b");
        // the eight, in the order she keeps them: six on the bed's foot rail and shelf, the panda and the giraffe beside her
        var spots = new (Vector3 at, float yaw)[] { (new(-2.75f, 0.49f, 10.55f), 25), (new(-2.45f, 0.49f, 10.62f), 0), (new(-2.15f, 0.49f, 10.55f), -20), (new(2.1f, 0.012f, 4.0f), 140), (new(2.45f, 0.012f, 4.15f), 150), (new(1.02f, 0.012f, 7.05f), 70), (new(-2.3f, 0.45f, 9.6f), 60), (new(-0.3f, 0.012f, 6.75f), -35) };
        for (int i = 0; i < 8; i++) Model("plush134_" + i, spots[i].at, spots[i].yaw);

        _girl = Model("stella134", SitAt, 0); _head = (Node3D)_girl.FindChild("Head", true, false)!; _stars = (Node3D)_girl.FindChild("Stars", true, false)!; _armL = (Node3D)_girl.FindChild("ArmL", true, false)!; _armR = (Node3D)_girl.FindChild("ArmR", true, false)!;
        Kit.Volume(SitAt + new Vector3(0, 0.3f, -0.05f), new Vector3(0.5f, 0.6f, 0.45f));
        ClickBox(SitAt + new Vector3(0, 0.35f, 0), new Vector3(0.28f, 0.33f, 0.26f), 2.2f, Talk);
        _glow = new OmniLight3D { Position = SitAt + new Vector3(0, 0.52f, -0.32f), LightColor = new Color(0.62f, 0.74f, 1f), LightEnergy = 0, OmniRange = 7 }; Root.AddChild(_glow);
        BuildSky(z0);

        AnnexWorld.SafePlaces.Add(Safe);
    }

    /// <summary>What her eyes throw on the walls when it's dark: points of light, unlike any sky on record.</summary>
    void BuildSky(float z0)
    {
        _sky = new Node3D { Name = "Sky134", Visible = false }; Root.AddChild(_sky); var rng = new Random(1340); float F() => (float)rng.NextDouble(); float hw = Width / 2 - 0.075f, h = H - 0.02f;
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void Star(Vector3 p, Vector3 u, Vector3 v, float s, Color c) { st.SetColor(c); foreach (var q in new[] { p + u * s, p + v * s, p - u * s, p - u * s, p - v * s, p + u * s }) st.AddVertex(q); }
        for (int i = 0; i < 520; i++)
        {
            float s = i % 17 == 0 ? 0.011f : 0.003f + F() * 0.004f; var c = Colors.White.Lerp(i % 3 == 0 ? new Color(1f, 0.8f, 0.6f) : new Color(0.6f, 0.75f, 1f), F() * 0.6f) * (0.35f + F() * 0.5f); c.A = 1; float z = z0 + 0.1f + F() * (Depth - z0 - 0.3f);
            // half of them along a band, as a galaxy seen from inside lies
            float x = F() * 2 - 1; if (i % 2 == 0) x = Mathf.Clamp((z - z0) / 8 * 1.4f - 0.7f + (F() + F() - 1) * 0.35f, -1, 1);
            int side = i % 5; if (side < 3 || i % 2 == 0) Star(new Vector3(x * hw, h, z), Vector3.Right, Vector3.Back, s, c); else Star(new Vector3((side == 3 ? -1 : 1) * (Width / 2 - 0.006f), 1.45f + F() * 1.2f, z), Vector3.Up, Vector3.Back, s, c);
        }
        AnnexMesh.Inst(st.Commit(), new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled }, _sky);
    }

    void Switch()
    {
        _dark = !_dark; Sound("SFX\\Interact\\Button.ogg", PlayerLocal, 5, 0.5f); Lights();
        if (_dark && PlayerLocal.Z > RoomZ) Say("The lights go off, and the room doesn't go dark. There are stars on the ceiling.", 6);
        if (Log) GD.Print($"[134] lights {(_dark ? "off" : "on")}");
    }
    void Lights()
    {
        foreach (var (l, e) in _lamps) l.LightEnergy = _dark ? 0 : e;
        _sky.Visible = _dark; _glow.LightEnergy = _dark ? 0.75f : 0;
    }

    // ---------------------------------------------------------------- talking

    static readonly string[] Hello =
    {
        "Hello again. I knew it was you. You stop before you come in.", "You came back! Mind the panda, he's by your foot.", "Hi. I was counting. I'm at four hundred, but I can stop.",
    };
    void Talk()
    {
        if (Annex.PhotoMode) return;
        if (!_met) { A.Ui.ShowDialog("Girl", "Hello? You're not Miss Imai. Your steps are different. Are you new?", new[] { "Hello, Stella.", "You're SCP-134?" }, i => { _met = true; if (i == 1) Numbered(); else Menu("That's me! You can sit down. The rug is soft, and there's nothing on it but me and the panda."); }); return; }
        Menu(_numbered ? "...Hello. Is it a test this time?" : Hello[_greet++ % Hello.Length]);
        _numbered = false;
    }

    void Numbered()
    {
        _numbered = true;
        A.Ui.ShowDialog("Girl", "Oh. ...Yes. Is it the cold one, or the one with the lamp? I can sit still.", new[] { "No tests. I'm sorry. Hello, Stella.", "(Say nothing.)" }, i => { if (i == 0) { _numbered = false; Menu("Oh! Good. People who say Stella are only here to talk. I like those days."); } });
    }

    void Menu(string text)
    {
        A.Ui.ShowDialog("Stella", text, new[] { "How are you?", "What do you see?", "Who are all these animals?", "What can you hear out there?", "Goodbye, Stella." }, i =>
        {
            if (Log) GD.Print($"[134] asked {i}");
            switch (i)
            {
                case 0: Menu(Pick(ref _howl, "I'm all right. Nobody's come for lessons today. I did the page about whales twice so I'd be good at it.", "Good. I made a dog out of clay, but I think he's a horse now.", "A bit bored. But it's better when somebody's here.")); break;
                case 1: Menu(_dark ? "Did you turn it off? People go quiet when they do that. Miss Imai cried once, but she said it was the nice kind. What is it like?" : Pick(ref _starsN, "Nothing. I don't think it's black, though. Somebody told me black is what you see when you look at it, and I'm not looking at anything.", "I can't. But everybody else sees something, when they look at me. They won't say what. They say it's beautiful, and then they write for a long time.", "They asked me if it moves. I said if what moves?")); break;
                case 2: Menu(Pick(ref _toysN, "Three cats, two dogs, the giraffe, the dolphin and the panda. I know them by their ears. The dolphin I know because he hasn't got any.", "The panda is called Captain. He's in charge while the grown-ups are away.", "The giraffe is by me because he's the lookout.")); break;
                case 3: Menu(Pick(ref _heard, "It was very loud, and then it wasn't. I sang for a bit. Whatever goes past, it never stops here.", "Your heart's going fast. You can stay until it's slower. I don't mind.", "Pipes. The lights buzzing. Somebody a long way off, walking. They sound tired.")); break;
                default: A.Ui.ShowDialog("Stella", "Bye! Shut the door so it clicks, please. I like to know where it is.", new[] { "I will." }, null); break;
            }
        });
    }
    static string Pick(ref int n, params string[] lines) => lines[n++ % lines.Length];

    // ---------------------------------------------------------------- the room keeps

    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt;
        if (Annex.PhotoMode) { _glow.LightEnergy = 0; return; }
        // she turns toward whoever is near, by the sound of them
        var p = Players.Nearest(W(SitAt)); float want = 0;
        if (p != null && p.GlobalPosition.DistanceTo(W(SitAt)) < 6 && L(p.GlobalPosition).Z > RoomZ) { var to = _girl.ToLocal(p.GlobalPosition); want = Mathf.Clamp(Mathf.Atan2(-to.X, -to.Z), -1.0f, 1.0f); }
        _headYaw = Mathf.LerpAngle(_headYaw, want, Mathf.Min(1, dt * 1.6f));
        _head.Rotation = new Vector3(0.05f + Mathf.Sin(_t * 0.5f) * 0.03f, _headYaw, Mathf.Sin(_t * 0.37f) * 0.05f);
        _armL.Rotation = new Vector3(Mathf.Sin(_t * 0.8f) * 0.03f, 0, 0); _armR.Rotation = new Vector3(Mathf.Sin(_t * 0.9f + 1) * 0.04f, 0, 0);
        if (_stars.Visible == !(_dark || p != null && p.GlobalPosition.DistanceTo(W(SitAt)) < 5)) _stars.Visible = !_stars.Visible;
        if ((_pushT -= dt) > 0) return; _pushT = 0.1f;
        // no monster comes in: at the door it's back outside
        foreach (var m in AnnexVoid.Monsters(A).ToList())
        {
            if (!GodotObject.IsInstanceValid(m) || AnnexVoid.Holds(m) || !Safe(m.GlobalPosition)) continue;
            if (m is Npc106 o) o.B = ToBlitz(W(new Vector3(0, 0, -6))); else m.GlobalPosition = W(new Vector3(0, m.GlobalPosition.Y - Root.GlobalPosition.Y, -1.6f));
            if (Entrance is { Open: true } d) d.SnapClosed();
            if (Log) GD.Print($"[134] {m.GetType().Name} turned back at the door");
        }
    }

    public override void PlayerTick(float ft)
    {
        if (!PlayerInside || PlayerLocal.Z < RoomZ) return;
        Player.Sanity = Mathf.Min(0, Player.Sanity + ft * 0.5f);
    }

    public override void SaveLive(Dictionary<string, string> into) => into["Annex134.s"] = $"{(_dark ? 1 : 0)};{(_met ? 1 : 0)};{(_numbered ? 1 : 0)}";
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.TryGetValue("Annex134.s", out var s) || s.Split(';') is not { Length: 3 } f) return;
        _dark = f[0] == "1"; _met = f[1] == "1"; _numbered = f[2] == "1"; Lights();
    }
    public override string Describe() => $"dark {_dark} met {_met} head {Mathf.RadToDeg(_headYaw):0}";

    int _tst;
    public override int StepTest => 8;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 134 {arg}: {s}");
        _tst++;
        if (_tst == 1) Player.Teleport(W(new Vector3(0.1f, 0.7f, 5.2f)), Mathf.DegToRad(RootYawDeg + 180));
        switch (arg)
        {
            case "talk": if (_tst == 2) P(A.PressAt(W(SitAt + new Vector3(0, 0.35f, 0))) + $" dialog {A.Ui.DialogOpen}"); break;
            case "dark": if (_tst == 2) Switch(); if (_tst == 4) P($"{Describe()} glow {_glow.LightEnergy:0.00} sky {_sky.Visible}"); break;
            case "safe":
                if (_tst == 1) { Player.Sanity = -400; var m = AnnexVoid.Monsters(A).FirstOrDefault(x => x is Npc173 or Npc049 or Npc096); if (m != null) { m.GlobalPosition = W(new Vector3(0, 0.7f, 9.6f)); P($"put {m.GetType().Name} inside"); } else P("no monster in this run"); }
                if (_tst == 4) P($"monsters inside {AnnexVoid.Monsters(A).Count(m => Safe(m.GlobalPosition))} targets here {AnnexWorld.Living(A).Count(q => Safe(q.At))} sanity {Player.Sanity:0}"); break;
        }
    }

    const string DocText = @"Item #: SCP-134

Object Class: Safe

Special Containment Procedures: SCP-134 lives in a room of 6 by 8 metres. The subject is blind and finds her way by memory. Furniture is chosen with that in mind, and nothing is moved without telling her.

The room is to have: one single bed with extra padding; the pink bed set, which she prefers; a wardrobe and a chest of drawers with labels in Braille and raised print; a dollhouse; eight stuffed animals (three cats, two dogs, a giraffe, a dolphin, a panda); children's books in Braille; a table and chair; modelling clay and building blocks.

Anything new needs the approval of staff with Level 3 clearance. Handlers are told beforehand, so that they can prepare her.

She has regular lessons, including Braille.

Description: SCP-134 is a young girl with short black hair. Behind a clear membrane, where her eyes should be, there is darkness. She has no eyelids and does not see.

In a dark room, faint lights can be made out in it. Long exposures show stars and galaxies. None of them are on any chart.

The two eyes do not look out on the same place. They are hundreds of metres apart, somewhere between galaxies, and travelling many times faster than light. Every few weeks they are somewhere else.

She is friendly, and does not know that there is anything unusual about her.

She was taken in from an orphanage in Yokohama.";

    const string Note = @"To whoever has the next shift:

She goes by Stella. Please use it. She has worked out that the people who say 'one-three-four' are the ones with the instruments, and she goes stiff as a board when she hears it. If you only want to talk, say Stella.

If you want to see it, the switch is by the door. Ask her first. She likes being asked.

Put the giraffe back.

- M. Imai";

    const string Tutor = @"TUTORING LOG

Mon - Braille, pages 12 to 15. Whales. She wanted to know how you would hug one.
Tue - Sums, with the building blocks. Bored by four o'clock.
Thu - English. She asked what 'pretty' looks like. We tried it with things to touch. She has decided it is the inside of the dolphin's fin.
Fri - She asked why everybody whispers when the lights are off. I said, it's so that we don't disturb it. She said, disturb what?

I did not have a good answer for that.";
}
