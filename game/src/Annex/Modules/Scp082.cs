using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-082 "Fernand" the Cannibal (FritzWillie). Euclid; the article's staff are Level 2: Entrance Zone, Level 2.
/// Enlarged quarters dressed as a palace - a throne, a banquet table under a chandelier, a costume wardrobe, a gilded
/// television, the staff briefing ("MAINTAIN THE RUSE") - and, under the table, what is left of his last housekeeper.
/// User-approved card 2026-12-17: after the breach he roams in a random costume, humming (you hear him first).
/// Right-click to talk: address him as "Your Majesty" and play along and he is friendly - he may invite you to dine
/// (it costs time) or escort you a while; break the ruse and he comes for you at once. Near people there is a small
/// chance each minute that he snaps and eats the nearest one (a D-class first, the player if alone): his teeth
/// grind first, then "Pardon, mon ami..." Bullets barely hurt him; running works. A costume piece from his wardrobe,
/// or his television switched on near him (he stops to watch), calms him. Guards who shoot him become his meal; the
/// scientists know the ruse and bow.
/// </summary>
public sealed partial class Scp082 : AnnexModule
{
    public override string Number => "082";
    public override Node3D? Prowler => _f;
    public override string Title => "\"Fernand\" the Cannibal";
    public override string Zone => "EZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 12f;
    public override float Depth => 14f;
    public override int EntranceKey => 2;   // the article's staff are Level 2

    const float H = 3.6f;
    static readonly Vector3 ThroneAt = new(0, 0, 12.9f), TableAt = new(-2.9f, 0, 7.0f);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;

    enum S { Throne, Roam, Watch, Follow, Dine, Tell, Grab, Feast, Hostile }
    S _s = S.Throne;
    NpcHuman? _f;
    Node3D? _hat, _mantle, _epL, _epR;
    bool _hold;
    string _hatName = "crown082", _title = "Emperor of the French";
    float _hp = 4000, _t, _humT, _snapT = 70 * 45, _calmT, _goalT, _bowT, _angryT, _lostT;
    Vector3? _goal;
    Node3D? _prey;
    bool _tvOn;
    Node3D _tv = null!;
    MeshInstance3D? _screen;
    Material? _screenOff;
    float _releaseT;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.4f, 0, 9.4f), ThroneAt + new Vector3(0.9f, 1.3f, -0.6f));

    public override void Build()
    {
        float hw = Width / 2;
        _s = S.Throne; _hp = 4000; _tvOn = false; _calmT = 0; _releaseT = 0; _prey = null; _goal = null;
        Shell(AnnexKit.Mat("wood.jpg"), AnnexKit.Mat("officewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        var cloth = AnnexMesh.Solid(new Color(0.92f, 0.9f, 0.84f), 0.9f);
        var velvet = AnnexMesh.Solid(new Color(0.45f, 0.05f, 0.07f), 0.95f);
        var gilt = AnnexMesh.Solid(new Color(0.78f, 0.6f, 0.22f), 0.45f, 0.75f);
        var wood = AnnexMesh.Solid(new Color(0.3f, 0.17f, 0.09f), 0.7f);
        var porcelain = AnnexMesh.Solid(new Color(0.95f, 0.95f, 0.93f), 0.35f);
        var blood = AnnexMesh.Solid(new Color(0.25f, 0.02f, 0.02f), 0.4f);

        // gilt rails round the walls, the red carpet up to the throne
        foreach (var (a, b) in new[] { (new Vector3(-hw + 0.01f, 1.0f, 7f), new Vector3(0.02f, 0.05f, Depth - 0.2f)), (new Vector3(hw - 0.01f, 1.0f, 7f), new Vector3(0.02f, 0.05f, Depth - 0.2f)), (new Vector3(0, 1.0f, Depth - 0.01f), new Vector3(Width - 0.2f, 0.05f, 0.02f)) })
            Kit.Box(a, b, gilt, 1f, false);
        Kit.Box(new Vector3(0, 0.004f, 7.2f), new Vector3(1.8f, 0.006f, 11.0f), velvet, 1f, false);
        foreach (int s in new[] { -1, 1 }) Kit.Box(new Vector3(s * 0.84f, 0.0085f, 7.2f), new Vector3(0.04f, 0.003f, 10.9f), gilt, 1f, false);   // gilt edging on top of the carpet
        // the dais and the throne
        Kit.Box(new Vector3(0, 0.1f, 12.9f), new Vector3(3.0f, 0.2f, 1.9f), velvet, 1f, true);
        Model("throne082", ThroneAt + new Vector3(0, 0.2f, 0.2f), 0, true);
        Kit.Light(new Vector3(0, H - 0.2f, 11.6f), new Color(1f, 0.85f, 0.6f), 0.8f, 8);
        Model("chandelier082", new Vector3(0, H, 10.4f), 0);
        // the banquet table: cloth, plates, goblets, candelabras, a roast half carved
        Kit.Box(TableAt + new Vector3(0, 0.74f, 0), new Vector3(1.2f, 0.05f, 3.8f), wood, 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
            Kit.Box(TableAt + new Vector3(sx * 0.5f, 0.36f, sz * 1.75f), new Vector3(0.08f, 0.72f, 0.08f), wood, 1f, true);
        Kit.Box(TableAt + new Vector3(0, 0.771f, 0), new Vector3(1.3f, 0.008f, 3.9f), cloth, 1f, false);
        foreach (int sx in new[] { -1, 1 }) Kit.Box(TableAt + new Vector3(sx * 0.652f, 0.62f, 0), new Vector3(0.004f, 0.3f, 3.9f), cloth, 1f, false);   // the cloth's drop
        for (int k = 0; k < 4; k++)
        {
            float z = -1.35f + k * 0.9f;
            foreach (int sx in new[] { -1, 1 })
            {
                Kit.Cylinder(TableAt + new Vector3(sx * 0.35f, 0.781f, z), 0.12f, 0.012f, porcelain, false);
                Kit.Cylinder(TableAt + new Vector3(sx * 0.45f, 0.84f, z + 0.2f), 0.03f, 0.1f, gilt, false);
                Model("chair048", TableAt + new Vector3(sx * 1.0f, 0, z), sx < 0 ? -90 : 90);
            }
        }
        foreach (float z in new[] { -0.9f, 0.9f })
        {
            Kit.Cylinder(TableAt + new Vector3(0, 0.79f, z), 0.07f, 0.02f, gilt, false);
            Kit.Cylinder(TableAt + new Vector3(0, 0.95f, z), 0.012f, 0.3f, gilt, false);
            for (int c = -1; c <= 1; c++) Kit.Cylinder(TableAt + new Vector3(c * 0.1f, 1.15f, z), 0.01f, 0.1f, cloth, false);
            Kit.Box(TableAt + new Vector3(0, 1.1f, z), new Vector3(0.22f, 0.012f, 0.012f), gilt, 1f, false);
        }
        Kit.Cylinder(TableAt + new Vector3(0, 0.785f, 0), 0.22f, 0.02f, gilt, false);   // the platter
        Kit.Sphere(TableAt + new Vector3(0, 0.84f, 0), 0.12f, AnnexMesh.Solid(new Color(0.45f, 0.22f, 0.1f), 0.6f)).Scale = new Vector3(1.3f, 0.6f, 1);
        Model("chandelier082", new Vector3(TableAt.X, H, TableAt.Z), 0);
        Kit.Light(new Vector3(TableAt.X, H - 1.1f, TableAt.Z), new Color(1f, 0.82f, 0.55f), 0.9f, 8);
        // the housekeeper, under the table
        if (!Annex.PhotoMode)
        {
            Corpse(NpcHuman.Kind.ClassD, TableAt + new Vector3(0.1f, 0, 1.2f), 80, "Housekeeper");
            Kit.Box(TableAt + new Vector3(0.1f, 0.003f, 1.0f), new Vector3(0.9f, 0.004f, 1.1f), blood, 1f, false);
        }
        // the wardrobe and its costumes
        Model("wardrobe082", new Vector3(hw - 0.35f, 0, 9.4f), 90, true);   // doors toward the room (-x)
        if (!Annex.PhotoMode)
        {
            Item("Velvet Cape", "costume082", new Vector3(hw - 0.45f, 0.11f, 9.0f));
            Item("Plumed Hat", "costume082", new Vector3(hw - 0.45f, 0.11f, 9.4f));
            Item("Jewelled Sash", "costume082", new Vector3(hw - 0.45f, 0.11f, 9.8f));
        }
        // the gilded television, its armchair
        _tv = Model("tv082", new Vector3(hw - 0.4f, 0, 4.4f), 90, true);   // screen toward the room (-x)
        _screen = _tv.FindChild("Screen", true, false) as MeshInstance3D;
        _screenOff = _screen?.MaterialOverride ?? _screen?.GetActiveMaterial(0);
        Click(_tv, 1.8f, ToggleTv);
        Kit.Light(new Vector3(hw - 2f, H - 0.2f, 4.4f), new Color(1f, 0.9f, 0.75f), 0.5f, 6);
        // the briefing board by the door, the document
        WallMount(Kit.Plate("STAFF BRIEFING - SCP-082\nADDRESS HIM AS \"YOUR MAJESTY\"\nMAINTAIN THE RUSE AT ALL TIMES\nNO D-CLASS WITHIN 10 M OF HIM\nIF HE GRINDS HIS TEETH: LEAVE. NOW.",
            new Vector3(-hw + 0.004f, 1.6f, 2.4f), 90, 1.0f, AnnexPlates.Style.Caution), "082 briefing");
        Doc("Document SCP-082", DocText, new Vector3(-hw + 0.5f, 0.02f, 1.2f));
        Kit.Light(new Vector3(0, H - 0.2f, 2.5f), new Color(1f, 0.92f, 0.8f), 0.7f, 8);
        Kit.Light(new Vector3(3.2f, H - 0.2f, 8.6f), new Color(1f, 0.88f, 0.7f), 0.7f, 8);
        Kit.Light(new Vector3(-3.2f, H - 0.2f, 11.8f), new Color(1f, 0.88f, 0.7f), 0.6f, 7);

        // Fernand (in the label photo too: he is the SCP)
        {
            var f = Human(NpcHuman.Kind.ClassD, ThroneAt + new Vector3(1.0f, 0.2f, -0.6f), 0, "SCP-082");
            f.Reskin("royal082.jpg");   // court dress on the janitor's heavy bearded face (tools/annex_assets/skin082.py)
            f.DisplayName = "SCP-082";
            f.ScpTag = "082";
            f.NoGroup = true;
            f.State = 99;
            f.AnimByMotion = true;
            f.ModelScale = 1.12f; f.ModelBulk = 1.25f;   // a huge, heavy man (2.1 m in the file)
            f.CustomTalk = Talk;
            f.DamageHook = Damage;
            var t = NpcHuman.AddThreat(f, true, null, () => _s is S.Tell or S.Grab or S.Hostile);
            t.Label = "082";
            _f = f;
            var costumes = new[] { ("crown082", "Emperor of the French"), ("bicorne082", "Admiral of all the Seas"), ("plumed082", "King of Navarre") };
            (_hatName, _title) = costumes[Rand(0, costumes.Length - 1)];
            // all three hats, on every machine, with none showing: which one he wears is the host's say (each machine picked its own, and a
            // joined player saw it hang where he stood when the map was made; 2026-12-24)
            _hat = new Node3D { Name = "Hat082" }; A.AddChild(_hat); AnnexRoomSync.Spawned.Add(_hat);
            foreach (var (n, _) in costumes) { var h = AnnexModels.Make(n)!; h.Name = n; h.Visible = false; _hat.AddChild(h); }
            BuildRegalia();
        }
    }

    void Wear(string hat)
    {
        _hatName = hat;
        PlaceHat();
    }

    /// <summary>The rest of his costume (user 2026-12-17: "model this scp more"): a crimson royal mantle with a gold
    /// hem and an ermine collar hanging from his shoulders, and fringed gold epaulettes. They follow his bones as the hat
    /// does.</summary>
    void BuildRegalia()
    {
        var crimson = AnnexMesh.Solid(new Color(0.42f, 0.04f, 0.07f), 0.9f);
        var gold = AnnexMesh.Solid(new Color(0.72f, 0.56f, 0.2f), 0.55f, 0.6f);
        var ermine = AnnexMesh.Solid(new Color(0.9f, 0.88f, 0.82f), 0.95f);
        var spot = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.9f);
        MeshInstance3D Box(Node3D p, Vector3 size, Vector3 at, Material m, Vector3? rot = null)
        { var mi = new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = m }, Position = at, Rotation = rot ?? Vector3.Zero }; p.AddChild(mi); return mi; }
        // the mantle: origin at the back of the neck, hanging down and flaring a little toward the hem (+z is behind him)
        _mantle = new Node3D { Name = "Mantle082" };
        A.AddChild(_mantle);
        for (int i = 0; i < 5; i++)   // five panels, each a little wider and further back than the one above
        {
            float y = -0.13f - i * 0.25f, wdt = 0.62f + i * 0.07f, back = 0.05f + i * 0.06f;
            Box(_mantle, new Vector3(wdt, 0.26f, 0.025f), new Vector3(0, y, back), crimson, new Vector3(Mathf.DegToRad(-8), 0, 0));
        }
        Box(_mantle, new Vector3(0.94f, 0.05f, 0.03f), new Vector3(0, -1.27f, 0.315f), gold, new Vector3(Mathf.DegToRad(-8), 0, 0));   // the hem
        // the ermine collar: a white band round the shoulders with black tail-tips
        // (a rounded roll, narrower than his shoulders: the box stuck out past them as a white block)
        AnnexMesh.Ball(_mantle, new Vector3(0, 0.0f, 0.02f), 0.2f, ermine, new Vector3(1.1f, 0.24f, 0.42f));
        for (int k = 0; k < 5; k++) Box(_mantle, new Vector3(0.022f, 0.035f, 0.012f), new Vector3(-0.2f + k * 0.1f, 0.0f, 0.1f), spot);
        // the epaulettes: a gold board on each shoulder with a fringe hanging off its outer edge
        Node3D Epaulette(string name)
        {
            var e = new Node3D { Name = name };
            A.AddChild(e);
            Box(e, new Vector3(0.15f, 0.025f, 0.13f), Vector3.Zero, gold);
            for (int k = 0; k < 6; k++)
                Box(e, new Vector3(0.012f, 0.07f, 0.012f), new Vector3(0.07f, -0.045f, -0.05f + k * 0.02f), gold);
            return e;
        }
        _epL = Epaulette("EpauletteL082"); _epR = Epaulette("EpauletteR082");
        foreach (var piece in new[] { _mantle, _epL, _epR }) if (piece != null) AnnexRoomSync.Spawned.Add(piece);   // (joined players: they lay at the map's zero point there)
    }

    void PlaceRegalia()
    {
        if (_f == null || !GodotObject.IsInstanceValid(_f) || _mantle == null) return;
        bool show = !_f.IsDead && _f.Visible;
        _mantle.Visible = _epL!.Visible = _epR!.Visible = show;
        if (!show) return;
        var yaw = new Vector3(0, Mathf.DegToRad(_f.Yaw), 0);
        var fwd = _f.Forward3(); var right = fwd.Cross(Vector3.Up).Normalized();
        float k = _f.ModelScale, b = _f.ModelBulk;
        var size = new Vector3(b * k, k, b * k);
        if (_f.BonePos("Bip01_Neck") is { } neck)
        {
            _mantle.GlobalPosition = neck - fwd * 0.13f * b * k + Vector3.Down * 0.04f;   // clear of his (broadened) back
            _mantle.GlobalRotation = yaw + new Vector3(-_bend, 0, 0);   // (it lies along his back)
            _mantle.Scale = size;
        }
        foreach (var (ep, side, bone) in new[] { (_epL, -1f, "Bip01_L_UpperArm"), (_epR, 1f, "Bip01_R_UpperArm") })
        {
            if (_f.BonePos(bone) is not { } sh) continue;
            ep.GlobalPosition = sh + Vector3.Up * 0.1f * k + right * side * 0.03f * b;
            ep.Scale = Vector3.One * k;   // (broadened with him they read as planks across his shoulders)
            ep.GlobalRotation = yaw + new Vector3(0, side < 0 ? Mathf.Pi : 0, 0);   // turned so the fringe is on the outer edge
        }
    }

    void PlaceHat()
    {
        PlaceRegalia();
        if (_f == null || _hat == null || !GodotObject.IsInstanceValid(_f)) return;
        _hat.Visible = !_f.IsDead && _f.Visible;
        foreach (var c in _hat.GetChildren()) if (c is Node3D h1) h1.Visible = h1.Name == _hatName;
        var head = _f.BonePos("Bip01_Head") ?? _f.BonePos("Head");
        float k = _f.ModelScale, b = _f.ModelBulk;
        var at = head is { } h ? h + (Vector3.Up * Mathf.Cos(_nod) + _f.Forward3() * Mathf.Sin(_nod)) * (0.13f * k + 0.09f) : _f.GlobalPosition + Vector3.Up * 1.3f;
        _hat.GlobalPosition = at;
        _hat.GlobalRotation = new Vector3(-_nod, Mathf.DegToRad(_f.Yaw), 0);
        _hat.Scale = new Vector3(b * k * 1.05f, k, b * k * 1.05f);   // his head is scaled up with the rest of him
    }

    bool Alive => _f != null && GodotObject.IsInstanceValid(_f) && !_f.IsDead;
    Vector3 Me => _f!.GlobalPosition;

    // ------------------------------------------------------------------ talking

    void Talk()
    {
        if (!Alive) return;
        if (_s is S.Tell or S.Grab or S.Hostile or S.Feast) { Say("He doesn't hear you. He's looking at something else - someone else.", 3); return; }
        if (_s == S.Throne) Release("He rises from the throne to greet you.");
        string hatWord = _hatName switch { "crown082" => "adjusts his crown", "bicorne082" => "sweeps off his bicorne", _ => "doffs his plumed hat" };
        var opts = new List<string> { "Bow: \"Your Majesty.\"", "\"You're not a king. You're SCP-082.\"" };
        var costume = Inv.SlotsAndPouches().FirstOrDefault(i => i.Data.TempName == "costume082");
        if (costume != null) opts.Add($"Present the {costume.Data.Template.Name}");
        opts.Add("Leave");
        A.Ui.ShowDialog("SCP-082", $"A huge man {hatWord} and beams down at you. \"Bonjour! You stand before Fernand, by the grace of God {_title}. Speak, mon ami!\"", opts.ToArray(), k =>
        {
            A.Ui.CloseDialog();
            string pick = opts[k];
            if (pick.StartsWith("Bow")) Courtesy();
            else if (pick.StartsWith("\"You're not")) BreakRuse();
            else if (pick.StartsWith("Present") && costume != null) Present(costume);
        });
    }

    void Courtesy()
    {
        A.Ui.ShowDialog("SCP-082", "\"Such manners! You are wasted down here, mon ami. Will you dine with me? Or perhaps you require an escort through these... troubled halls?\"",
            new[] { "\"It would be an honour to dine, Majesty.\"", "\"Escort me a while, Majesty.\"", "\"Another time, Majesty.\"" }, k =>
            {
                A.Ui.CloseDialog();
                if (k == 0) Dine();
                else if (k == 1) { _s = S.Follow; _t = 70 * 120; Say("\"Of course! Lead on - I shall be right behind you.\" He hums as he falls in at your shoulder.", 5); }
                else Say("\"Another time, then.\" He bows, a little too deeply, and his eyes stay on you as he straightens.", 4);
            });
    }

    void Dine()
    {
        _s = S.Dine; _t = 70 * 14;
        AnnexEffects.Slow(0.02f, 70 * 14);
        A.Ui.Tint(new Color(0, 0, 0, 0.6f));
        Say("He produces a napkin from nowhere and tucks it into your collar. \"Sit! Eat!\" The meal goes on and on - course after course, wine you don't drink, meat you don't ask about.", 8);
        Player.Stamina = Player.MaxStamina;
        Player.Injuries = Mathf.Max(0, Player.Injuries - 0.4f);
        _calmT = 70 * 120;
    }

    void BreakRuse()
    {
        Say("His smile stays exactly where it is. \"Non,\" he says, very softly. Then he comes for you.", 5);
        Hostile();
    }

    void Present(ItemNode costume)
    {
        string name = costume.Data.Template.Name;
        Inv.RemoveItem(costume);
        _calmT = 70 * 180;
        if (name == "Plumed Hat") Wear("plumed082");
        Say($"\"For ME?\" He holds the {name.ToLower()} up to the light, delighted as a child, and puts it on at once. For a while, at least, he only has eyes for himself.", 6);
        if (Log) GD.Print($"[082] calmed by {name}");
    }

    void ToggleTv()
    {
        _tvOn = !_tvOn;
        if (_screen != null)
            _screen.MaterialOverride = _tvOn ? AnnexMesh.Solid(new Color(0.55f, 0.65f, 0.75f), 0.3f, 0, 1.6f) : _screenOff;
        Sound(_tvOn ? "SFX\\General\\GeneratorOn.ogg" : "SFX\\Interact\\Button.ogg", L(_tv.GlobalPosition) + new Vector3(0, 0.6f, 0), 6, 0.4f);
        Say(_tvOn ? "The television warms up: an old variety show, applause and accordion music." : "The picture shrinks to a white dot and goes out.", 3);
    }

    // ------------------------------------------------------------------ harm

    bool Damage(float dmg, NpcHuman? from, bool byPlayer)
    {
        _hp -= dmg * 0.04f;   // bullets barely hurt him
        if (_hp <= 0 && _f != null && !_f.IsDead) { _f.IsDead = true; _f.SetFrame(1); GD.Print("[082] killed"); return true; }
        if (byPlayer && _s != S.Hostile) { Say("He looks down at the wound, then at you, offended. \"How DARE you.\"", 4); Hostile(); }
        else if (from != null && GodotObject.IsInstanceValid(from) && _s is not (S.Grab or S.Feast or S.Hostile))
        {
            _prey = from; _s = S.Grab; _t = 70 * 25;
            SayNear(from, "Fernand turns toward the guard who shot him, and his smile goes very wide.", 4, 10);
        }
        return true;
    }

    void Hostile() { _s = S.Hostile; _angryT = 70 * 40; _lostT = 0; _prey = null; if (Log) GD.Print("[082] hostile"); }

    void Release(string why)
    {
        if (_s != S.Throne) return;
        _s = S.Roam; _goal = null;
        if (Log) GD.Print($"[082] released: {why}");
    }

    // ------------------------------------------------------------------ the tick

    public override void Tick(float ft)
    {
        if (!Alive) { if (_hat != null && GodotObject.IsInstanceValid(_hat)) _hat.Visible = false; return; }
        var f = _f!;
        if (Annex.PhotoMode) { Stand(f); PlaceHat(); return; }
        var me = Me;
        if (_calmT > 0) _calmT -= ft; if (_s != S.Feast) StopFeast();
        if (_s == S.Throne)
        {
            Stand(f);
            if (Player.GlobalPosition.DistanceTo(me) < 7) TurnTo(f, Player.GlobalPosition, 0.08f);
            _releaseT += ft;
            if (!_hold && (PlayerInside && PlayerLocal.Z > 3 || _releaseT > 70 * 240)) Release(PlayerInside ? "the player came in" : "time");
            PlaceHat();
            return;
        }
        Hum(ft);
        Bows(ft);
        if (_s is S.Roam or S.Follow or S.Watch) SnapCheck(ft);
        if (_tvOn && _s is S.Roam or S.Follow && _tv.GlobalPosition.DistanceTo(me) < 18) { _s = S.Watch; if (Log) GD.Print("[082] watching tv"); }
        switch (_s)
        {
            case S.Roam when _ev != null && EvSeated: break;   // (on the throne: the room has him)
            case S.Roam when _ev is { } seat: if (Flat(seat, me) > 0.5f) Walk(f, seat, 0.02f); else { Stand(f); TurnTo(f, Player.GlobalPosition, 0.08f); } break;   // (holding court in his event room)
            case S.Roam: Roam(f, ft); break;
            case S.Follow:
                if ((_t -= ft) <= 0) { _s = S.Roam; SayNear(f, "\"I must attend to affairs of state. Adieu!\" He wanders off, humming.", 4); break; }
                var p = Player.GlobalPosition;
                if (Flat(p, me) > 2.2f) Walk(f, p, 0.022f); else { Stand(f); TurnTo(f, p, 0.1f); }
                break;
            case S.Watch:
                if (!_tvOn) { _s = S.Roam; SayNear(f, "He sighs at the dead screen and wanders off.", 3); break; }
                var spot = _tv.GlobalPosition + _tv.GlobalBasis.Z * -2.2f;
                if (Flat(spot, me) > 0.6f) Walk(f, spot, 0.02f); else { Stand(f); TurnTo(f, _tv.GlobalPosition, 0.1f); }
                break;
            case S.Dine:
                Stand(f); TurnTo(f, Player.GlobalPosition, 0.1f);
                A.Ui.Tint(new Color(0, 0, 0, 0.35f));
                if ((_t -= ft) <= 0) { _s = S.Roam; Say("At last he dabs his lips and pushes back his chair. \"Magnifique.\" You've lost a good while.", 5); }
                break;
            case S.Tell: Tell(f, ft); break;
            case S.Grab: Grab(f, ft); break;
            case S.Feast:
                Stand(f); FeastTick(f, ft / 70); FeastLook(ft / 70); if (_ev == null && _f!.PoseHook == null) _f.PoseHook = FeastPose;   // (at his own table the room poses him, with this)
                if ((_t -= ft) <= 0) { StopFeast(); _s = S.Roam; _calmT = 70 * 90; }
                break;
            case S.Hostile: Chase(f, ft); break;
        }
        PlaceHat();
    }

    // ---- his event room (EventRooms/Ev082.cs)
    Vector3? _ev;
    public bool EvOut => Alive && _s is S.Roam;
    public Vector3 EvBody => Alive ? Me : Vector3.Zero;
    public NpcHuman? EvHim => _f;
    public bool EvAngry => _s is S.Hostile;
    public bool EvFeasting => _s is S.Feast;
    public bool EvDined => _s is S.Dine or S.Follow;
    /// <summary>He's on his throne; how far he has somebody off the floor (0..1 bitten).</summary>
    public bool EvSeated; public float EvLift;
    /// <summary>Where he stands between times.</summary>
    public void EvHome(Vector3 at) => _ev = at;
    public void EvSeat(Vector3 at, float yaw) { _ev = at; _s = S.Roam; _goal = null; _f!.GlobalPosition = at + Vector3.Up * 0.66f; _f.Yaw = yaw; _f.Velocity = Vector3.Zero; _snapT = 70 * 120; PlaceHat(); }
    /// <summary>Somebody at his table has said the wrong thing.</summary>
    public void EvEat(NpcHuman who) { EvLift = 0; _prey = who; _s = S.Grab; _t = 70 * 15; }
    public void EvEnd() { if (_ev != null && _f != null && GodotObject.IsInstanceValid(_f)) { _f.PoseHook = null; _f.Anchored = false; _f.Gravity = true; } _ev = null; EvSeated = false; if (_s == S.Grab && _prey is NpcHuman h && GodotObject.IsInstanceValid(h)) { h.Gravity = true; _s = S.Roam; } _snapT = 70 * 60; }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    void Hum(float ft)
    {
        if ((_humT -= ft) > 0) return;
        _humT = 70 * Rnd(7, 12);
        if (_s is S.Hostile or S.Grab or S.Tell or S.Feast or S.Dine) return;
        Sfx.Play3D(_f!, AnnexMesh.AssetPath($"hum082_{Rand(0, 3)}.wav"), 12, 0.45f);   // quieter (user 2026-12-17)
    }

    void Bows(float ft)
    {
        if ((_bowT -= ft) > 0) return;
        _bowT = 70 * 20;
        foreach (var h in NpcHuman.All)
            if (h != _f && GodotObject.IsInstanceValid(h) && !h.IsDead && h.Role == HumanRole.Scientist && h.GlobalPosition.DistanceTo(Me) < 4f)
            { SayNear(h, "The researcher bows low. \"Your Majesty.\" Fernand inclines his head, gracious.", 3, 8); break; }
    }

    float _snagT; Vector3 _snagAt;
    void Roam(NpcHuman f, float ft)
    {
        if (_goal == null || (_goalT -= ft) <= 0 || Flat(_goal.Value, Me) < 1.0f) { _goal = PickGoal(); _goalT = 70 * 40; }
        if ((_snagT += ft) > 70 * 8) { if (Flat(Me, _snagAt) < 2f)
            {
                if (Log) { var to = _goal ?? Me; var r = Population.Route(f, Me, to); var b = Population.LastBlock is { } bi ? Facility.DoorFor(bi) : null; GD.Print($"[082] snagged at {L(Me):0.0} key {f.KeyLevel}, route {(r == null ? "none" : string.Join(" ", r.Take(4).Select(q => L(q).ToString("0.0"))))} blocked by {(b == null ? "-" : $"door in {b.Data.Room?.Template.Name} at {L(b.GlobalPosition):0.0} key {b.Data.KeyCard} locked {b.Locked} open {b.Open}")}"); }
                if (Log) for (int i = 0; i < f.GetSlideCollisionCount(); i++) { var c = f.GetSlideCollision(i); var o = c.GetCollider() as Node; GD.Print($"[082]   against {o?.GetParent()?.GetParent()?.Name}/{o?.GetParent()?.Name}/{o?.Name} at {L(c.GetPosition()):0.00} normal {c.GetNormal():0.00}{(o is DoorNode || o?.GetParent() is DoorNode ? (o as DoorNode ?? (DoorNode)o!.GetParent()) is var dn ? $" door key {dn.Data.KeyCard} code '{dn.Data.Code}' locked {dn.Locked} open {dn.Open} state {dn.OpenState:0} room {dn.Data.Room?.Template.Name}" : "" : "")}"); }
                _goal = PickGoal();
            } _snagAt = Me; _snagT = 0; }   // no way there (a locked door): somewhere else
        if (_goal is { } g) Walk(f, g, 0.014f); else Stand(f);
        if (Log && (int)(_goalT / 70) % 5 == 0 && (int)((_goalT + ft) / 70) % 5 != 0) GD.Print($"[082] roam at {L(Me).ToString("0.0")} -> {(_goal is { } gg ? L(gg).ToString("0.0") : "-")}");
    }

    /// <summary>Somewhere to wander: a room of his own zone within 60 m, or (no facility rooms near: the test wing) a
    /// point in his room or the corridor in front of it.</summary>
    Vector3? PickGoal()
    {
        var me = Me;
        var rooms = Facility?.Layout?.Rooms;
        if (rooms != null)
        {
            int zone = Facility!.RoomAt(W(new Vector3(0, 1, -2)))?.Zone ?? 3;   // (1 to 3; "2" here was heavy, and he hardly left his door)
            var near = rooms.Where(r => r.Zone == zone && !r.Template.Name.StartsWith("annex"))
                .Select(r => new Vector3(r.X * K, me.Y, -r.Z * K)).Where(p => Flat(p, me) is > 6 and < 60).ToList();
            if (near.Count > 0) return near[Rand(0, near.Count - 1)];
        }
        var local = Rand(0, 2) switch
        {
            0 => new Vector3(Rnd(-4, 4), 0, Rnd(2, 11)),
            1 => new Vector3(Rnd(-3, 3), 0, -3.5f),
            _ => new Vector3(Rnd(-8, 8), 0, -3.0f),
        };
        return W(local) + Vector3.Up * (me.Y - W(Vector3.Zero).Y);
    }

    // ------------------------------------------------------------------ the snap

    void SnapCheck(float ft)
    {
        if ((_snapT -= ft) > 0) return;
        _snapT = 70 * 60; if (_ev != null) return;
        if (_calmT > 0 || _s == S.Watch) return;
        bool someone = Player.GlobalPosition.DistanceTo(Me) < 8 || NpcHuman.All.Any(h => h != _f && GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(Me) < 6);
        if (someone && Rand(0, 99) < 6) Snap();
    }

    void Snap()
    {
        _s = S.Tell; _t = 70 * 3;
        SayNear(_f!, "Fernand has gone quiet. His jaw is working - you can hear his teeth grinding.", 3, 10);
        if (Log) GD.Print("[082] snap: the tell");
    }

    void Tell(NpcHuman f, float ft)
    {
        Stand(f);
        if ((_t -= ft) > 0) return;
        // the nearest D-class, else anyone (a scientist last), else the player if alone with him
        var me = Me;
        var cands = NpcHuman.All.Where(h => h != _f && GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(me) < 8).ToList();
        NpcHuman? npc = cands.Where(h => h.Role == HumanRole.ClassD || h.Type == NpcHuman.Kind.ClassD).OrderBy(h => h.GlobalPosition.DistanceTo(me)).FirstOrDefault()
            ?? cands.Where(h => h.Role != HumanRole.Scientist).OrderBy(h => h.GlobalPosition.DistanceTo(me)).FirstOrDefault()
            ?? cands.OrderBy(h => h.GlobalPosition.DistanceTo(me)).FirstOrDefault();
        _prey = npc != null ? npc : Player.GlobalPosition.DistanceTo(me) < 10 && Player.KillTimer >= 0 ? Player : null;
        if (_prey == null) { _s = S.Roam; return; }
        _s = S.Grab; _t = 70 * 15;
        SayNear(_f!, "\"Pardon, mon ami...\"", 3, 12);
        if (Log) GD.Print($"[082] grab: {(_prey == Player ? "the player" : _prey.Name)}");
    }

    void Grab(NpcHuman f, float ft)
    {
        if (_prey == null || !GodotObject.IsInstanceValid(_prey) || (_prey is NpcHuman ph && ph.IsDead) || (_prey == Player && Player.KillTimer < 0)) { _s = S.Roam; return; }
        var tp = _prey.GlobalPosition;
        float d = Flat(tp, Me);
        if ((_t -= ft) <= 0 || d > 16) { _s = S.Roam; SayNear(f, "He stops, panting, and straightens his costume as if nothing happened.", 4, 10); return; }
        if (d > 1.0f) { Walk(f, tp, 0.03f); return; }
        TurnTo(f, tp, 0.35f);
        if (_ev != null && _prey is NpcHuman up && EvLift < 1)
        {
            // at his own table he does it properly: both hands, off the floor, a good look, and then
            EvLift += ft / 70 / 1.9f; float k = Mathf.Clamp(EvLift / 0.42f, 0, 1); k = k * k * (3 - 2 * k); var fw = f.Forward3(); up.Gravity = false; up.Velocity = Vector3.Zero; up.Yaw = f.Yaw + 180;
            up.GlobalPosition = up.GlobalPosition.Lerp(f.GlobalPosition + fw * Mathf.Lerp(0.95f, 0.62f, k) + Vector3.Up * (0.52f * k + 0.02f * Mathf.Sin(EvLift * 60)), Mathf.Min(1, ft / 70 * 9)); if (EvLift < 1) return;
        }
        if (_prey is NpcHuman dn && EvLift > 0) { dn.Gravity = true; dn.PoseHook = null; dn.State = 99; }
        Sfx.Play3D(f, AnnexMesh.AssetPath("chomp082.wav"), 14, 1f);
        if (_prey == Player)
        {
            Player.Kill("Subject D-9341 was killed and partially eaten by SCP-082 in the Entrance Zone. Witnesses state SCP-082 apologised to the subject first, and wept afterwards.", DeathKind.Default, Me);
            Feast(20); return;
        }
        var h = (NpcHuman)_prey;
        h.Hurt(1000); if (!h.Autonomous) h.State = 99;   // (a scripted one falls only as that)
        SayNear(h, $"Fernand seizes {h.Described} and bites into them. It's over very quickly.", 5, 10);
        GD.Print($"[082] ate {h.Name}");
        Feast(14);
    }

    void Chase(NpcHuman f, float ft)
    {
        if (Player.KillTimer < 0) { Feast(20); return; }
        var p = Player.GlobalPosition;
        float d = Flat(p, Me);
        _angryT -= ft;
        if (d > 15 || !f.CanSee(p)) _lostT += ft; else _lostT = 0;
        if (_angryT <= 0 || _lostT > 70 * 20)
        {
            _s = S.Roam; _calmT = 70 * 60;
            SayNear(f, "He blinks, smooths his costume, and starts humming again as if nothing happened.", 4, 14);
            return;
        }
        if (d > 1.0f) { Walk(f, p, 0.028f); return; }   // a sprinting player outruns him; a walking one does not
        Sfx.Play3D(f, AnnexMesh.AssetPath("chomp082.wav"), 14, 1f);
        Player.Kill("Subject D-9341 was killed and partially eaten by SCP-082 after addressing it as an SCP. Staff are reminded that the ruse is to be maintained at ALL times.", DeathKind.Default, Me);
        Feast(20);
    }

    // ------------------------------------------------------------------ moving him

    Vector3[] _doorAt = System.Array.Empty<Vector3>();
    int _doorScan;

    void Walk(NpcHuman n, Vector3 goal, float speed)
    {
        // he opens doors in his way (a big man, used to doors being opened for him). Every facility door's position
        // every tick he walked was most of his cost (4-player stress test, user 2026-12-21: ~100 ms a second): the
        // positions cached (doors don't move), looked at 10 times a second
        if (_doorAt.Length != Facility.Doors.Count) _doorAt = Facility.Doors.Select(d => d.GlobalPosition).ToArray();
        if ((_doorScan -= 1) <= 0)
        {
            _doorScan = 7;
            var at = n.GlobalPosition;
            for (int i = 0; i < _doorAt.Length; i++)
            {
                if (_doorAt[i].DistanceSquaredTo(at) >= 2.6f) continue;
                var d = Facility.Doors[i];
                if (!d.Open && !d.Locked && d.Data.KeyCard <= 3 && d.Data.Code == "") d.Open = true;   // (3: a tram hub's doors onto the chambers; at 2 he never got out of a room there)
            }
        }
        if (!n.PuppetWalk(goal)) { Stand(n); return; }
        n.ExtraMove = speed;   // (the walk or run is picked from how far he really moves: AnimByMotion)
    }

    static void Stand(NpcHuman n) { }   // standing still shows the idle by itself (AnimByMotion)

    static void TurnTo(NpcHuman n, Vector3 at, float w)
    {
        var me = n.GlobalPosition;
        n.Yaw = Mathf.RadToDeg(Mathf.LerpAngle(Mathf.DegToRad(n.Yaw), Mathf.Atan2(-(at.X - me.X), -(at.Z - me.Z)), w));
    }

    public override string Describe() => _f == null ? "none" : $"{_s} hat {_hatName} hp {_hp:0} calm {_calmT / 70:0}s tv {_tvOn} at {L(Me).ToString("0.0")} prey {(_prey == null ? "-" : _prey == Player ? "player" : _prey.Name)}";

    public override void Test(string arg)
    {
        if (_f == null) return;
        switch (arg)
        {
            case "release": Release("test"); break;
            case "hold": _hold = true; break;
            case "crown": _hold = true; Wear("crown082"); break;
            case "bicorne": _hold = true; Wear("bicorne082"); break;
            case "plumed": _hold = true; Wear("plumed082"); break;   // stays by the throne with the camera close (screenshots)
            case "snap": Release("test"); Player.Teleport(W(ThroneAt + new Vector3(1.0f, 1.4f, -2.2f)), Mathf.DegToRad(RootYawDeg)); Snap(); break;
            case "ruse": Release("test"); BreakRuse(); break;
            case "tv": Release("test"); ToggleTv(); break;
            case "dine": Release("test"); Dine(); break;
            case "follow": Release("test"); _s = S.Follow; _t = 70 * 120; break;
            case "feed":   // a D-class nearby: he should take them, not the player
                Release("test");
                var d = Human(NpcHuman.Kind.ClassD, ThroneAt + new Vector3(-1.2f, 0.2f, -1.5f), 0, "D-test");
                Player.Teleport(W(new Vector3(0, 1.4f, 6.0f)), Mathf.DegToRad(RootYawDeg));
                Snap();
                break;
        }
        GD.Print($"[082] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-082

Object Class: Euclid

Special Containment Procedures: SCP-082 is contained in an enlarged living quarters furnished to its requests: a throne, a banquet table, a wardrobe of costumes and a television. Staff are to address SCP-082 as ""Your Majesty"" and to maintain the ruse that it is a reigning monarch at all times. Level 2 security personnel are present at all times. D-class personnel are not to approach within ten metres of SCP-082 without orders.

SCP-082 is fed [DATA EXPUNGED] daily. It is permitted to watch television; its preferences run to variety shows, game shows and the news, which it believes concerns its own kingdom.

Description: SCP-082 is a man of approximately 2.1 m in height and 160 kg in weight, of French extraction, who calls himself Fernand. SCP-082 regenerates from injury at an extraordinary rate; firearms are of limited effect. SCP-082 is a cannibal. It is generally friendly, cheerful and cooperative, and fond of singing and humming to itself.

At irregular intervals SCP-082 becomes withdrawn, grinds its teeth, and attempts to eat the nearest human being. It has invariably apologised to its victims beforehand.

SCP-082 believes, or acts as if it believes, that it is royalty. It becomes violent when this belief is challenged. Its costumes change daily.";
}
