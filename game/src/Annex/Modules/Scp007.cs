using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-007 "Abdominal Planet" (Unknown Author). LCZ sealed 10 m apartment cell behind an
/// observation window and a Level 2 door: bed, bookshelf, a chess game in progress, and SCP-007,
/// a friendly man with a small planet where his abdomen should be. Click him to talk; look down to
/// watch the planet turn. Bring him something computer-like (S-NAV or radio) and he hands over the
/// doctor's chess notes, with a door code he overheard (the module's supply closet). In the full
/// game he can be found dead if 049 or 106 reaches his room (not in the annex).
/// </summary>
public sealed class Scp007 : AnnexModule
{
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
        Door(new Vector3(3.5f, 0, Win), 0, keycard: 2);
        Kit.Sign("SCP-007 — RESIDENT", new Vector3(-2.5f, 2.8f, Win - 0.12f), 180, 0.0024f);
        Kit.Light(new Vector3(0, H - 0.15f, 2.5f), new Color(1f, 0.97f, 0.9f), 0.9f, 9);
        // supply closet on the corridor's left end, keypad with the overheard code
        Partition(new Vector3(-hw, 0, 3.6f), new Vector3(-4.5f, 0, 3.6f), H, wall);
        Partition(new Vector3(-4.5f, 0, 0), new Vector3(-4.5f, 0, 3.6f), H, wall, new AnnexKit.Hole(1.8f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(-4.5f, 0, 1.8f), 90, code: _code);
        Item("S-NAV 300 Navigator", "nav", new Vector3(-6, 0.05f, 1.3f));
        Item("Level 3 Key Card", "key3", new Vector3(-5.5f, 0.05f, 2.6f));

        // the apartment: warm light, bed, bookshelf, chess table, armchair
        Kit.Light(new Vector3(-2, H - 0.15f, 10), new Color(1f, 0.88f, 0.72f), 1.0f, 10);
        Kit.Light(new Vector3(4, H - 0.15f, 12), new Color(1f, 0.88f, 0.72f), 0.8f, 8);
        var wood = AnnexKit.Mat("wood.jpg");
        Kit.Box(new Vector3(-5, 0.3f, 13.5f), new Vector3(2.0f, 0.6f, 3.4f), AnnexKit.Mat("cloth.jpg"));
        Kit.Box(new Vector3(-5, 0.75f, 15.1f), new Vector3(2.0f, 0.3f, 0.4f), AnnexKit.Mat("cloth.jpg", new Color(0.9f, 0.9f, 1f)));
        Kit.Box(new Vector3(5.6f, 1.1f, 13), new Vector3(0.6f, 2.2f, 3f), wood);
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 7; j++)
                Kit.Box(new Vector3(5.25f, 0.35f + i * 0.5f, 11.8f + j * 0.35f), new Vector3(0.2f, 0.35f, 0.25f),
                    AnnexKit.Flat(new Color(Rnd(0.2f, 0.7f), Rnd(0.15f, 0.4f), Rnd(0.1f, 0.35f))), collide: false);
        Kit.Box(new Vector3(0.5f, 0.38f, 11), new Vector3(1.0f, 0.76f, 1.0f), wood);
        Kit.Box(new Vector3(0.5f, 0.765f, 11), new Vector3(0.7f, 0.01f, 0.7f), AnnexKit.Flat(new Color(0.85f, 0.8f, 0.7f)), collide: false);
        for (int i = 0; i < 14; i++)
            Kit.Cylinder(new Vector3(0.5f + Rnd(-0.3f, 0.3f), 0.81f, 11 + Rnd(-0.3f, 0.3f)), 0.025f, 0.09f,
                AnnexKit.Flat(i % 2 == 0 ? new Color(0.92f, 0.9f, 0.85f) : new Color(0.12f, 0.1f, 0.1f)), false);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(0.5f, 0, 12.2f), 180, 1f, false);
        Doc("Document SCP-007", DocText, new Vector3(1.5f, 1.02f, Win - 0.6f));
        Kit.Box(new Vector3(1.5f, 0.5f, Win - 0.6f), new Vector3(2.0f, 1.0f, 0.8f), AnnexKit.Mat("metalpanels.jpg"));

        // SCP-007 himself, standing by the chess table, and his planet
        _man = Human(NpcHuman.Kind.ClassD, new Vector3(-0.6f, 0, 10.4f), 0, "SCP-007");
        _man.Gravity = true;
        _planet = new Node3D { Position = new Vector3(0, 0.52f, -0.17f) };
        _man.AddChild(_planet);
        var world = new StandardMaterial3D { AlbedoTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("planet.png")), Roughness = 0.45f, EmissionEnabled = true, Emission = new Color(0.02f, 0.05f, 0.1f) };
        _planet.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.17f, Height = 0.34f, RadialSegments = 48, Rings = 24 }, MaterialOverride = world });
        _clouds = new Node3D();
        _planet.AddChild(_clouds);
        var cloud = new StandardMaterial3D { AlbedoTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("clouds.png")), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Back };
        _clouds.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.178f, Height = 0.356f, RadialSegments = 48, Rings = 24 }, MaterialOverride = cloud });
        // a thin glowing atmosphere
        _planet.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.186f, Height = 0.372f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.7f, 1f, 0.12f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Front } });
        Kit.LabelPlate("007", new Vector3(-5.2f, 1.75f, Win - 0.11f), 180);
        Kit.LabelPlate("007", new Vector3(6.88f, 1.75f, 2.5f), -90, 0.8f);
        Click(_planet, 2.2f, Talk);
    }

    const string DocText =
        "Item #: SCP-007\nObject Class: Euclid\n\n" +
        "Special Containment Procedures: SCP-007 lives in a furnished 10 m apartment cell. He is to be given " +
        "reading material and a chess partner on request. He is not to be allowed near computer equipment " +
        "without supervision; he finds them fascinating and will ask to keep them.\n\n" +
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
        var opts = new System.Collections.Generic.List<string> { "What's going on out there?", "How's the weather?", "Mind if I look?" };
        if (gadget && !_gaveNotes) opts.Add($"Here, you can have this {held!.Data.Name}.");
        opts.Add("Goodbye.");
        string hello = _talks == 1 ? "Oh! A visitor. Sorry about the mess, I wasn't told anyone was coming. Are those alarms for you?" : "Back again? Pull up a chair.";
        A.Ui.ShowDialog("SCP-007", hello, opts.ToArray(), pick =>
        {
            if (pick < 0 || pick >= opts.Count) return;
            string o = opts[pick];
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

    int _scan;
    bool _dead;

    /// <summary>SCP-049 or SCP-106 reaching his room kills him; the planet goes dark on the floor.</summary>
    void CheckIntruders()
    {
        if (_dead || ++_scan % 70 != 0) return;
        foreach (var n in A.GetParent().GetChildren()) // SCP-049 and SCP-106 live at the game root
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
        Talk();
    }

    public override string Describe() => $"code {_code} notes {_gaveNotes}";
}
