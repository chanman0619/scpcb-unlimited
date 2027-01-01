using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-041 "Thought-Broadcasting Patient" (FritzWillie). An LCZ medical-wing patient room: the patient on life support
/// (respirator, pacemaker, feeding tube), a TV and the Class-D sitter who watches it for him, a red circle painted on the
/// floor where private thoughts end, and the nurses' station by the door with the logs.
/// Within 10 m of him you hear the thoughts of the people near you (guards' patrols, a scientist turning over the
/// facility's access code, a hiding Class-D). Your own thoughts go out too: armed people in range know where you are, so
/// sneaking fails near him. He begs you to change the channel; find the one he wants and he passes on what the sitter
/// saw - where the loose SCPs are. The power is unstable since the breach: when it drops the life support alarms, and if
/// the breaker isn't reset in time (or he's unplugged) he dies and the room goes quiet.
/// </summary>
public sealed class Scp041 : AnnexModule
{
    public override string Number => "041";
    public override string Title => "Thought-Broadcasting Patient";
    public override string ObjectClass => "Safe";
    public override float Width => 12f;
    public override float Depth => 16f;
    public override int EntranceKey => 2;   // the article names no clearance: Safe class default, Level 2

    const float H = 3.0f;
    const float Range = 10f;                 // the broadcast reaches ~10 m (article)
    static readonly Vector3 BedAt = new(0, 0, 14.55f);                        // head to the back wall (bed-head panel)
    static readonly Vector3 Head = BedAt + new Vector3(0, 0.68f, 0.75f);        // his head on the pillow
    static readonly Vector3 TvAt = new(0, 0, 8.6f);
    static readonly Vector3 Breaker = new(5.85f, 1.4f, 10.5f);

    static readonly string[] Channels = { "CH 2  NEWS", "CH 4  CARTOONS", "CH 7  GAME SHOW", "CH 9  NATURE", "CH 11  HORROR MOVIE", "CH 13  STATIC" };
    int _channel = 4, _wants;               // the sitter's been made to watch the slasher film again
    bool _alive = true, _powerOut, _told, _metSaid;
    float _outT, _nextOut = 70 * Rnd(150, 300), _thoughtT, _askT = 70 * 8, _beep;
    Label3D _tvText = null!;
    OmniLight3D _lamp = null!;
    Node3D _bellows = null!;
    AnnexFigure _sitter = null!, _patient = null!;
    Node3D _ventBox = null!;
    Label3D _vitals = null!;
    float _vitalT;
    static Scp041? _live;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-3.2f, 0, 6.8f), BedAt + new Vector3(0, 0.9f, 0));

    public override void Build()
    {
        _live = this;
        _wants = Rand(0, 3);   // news, cartoons, the game show or nature - never the slasher film
        float hw = Width / 2;
        Shell(AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg"), H);
        _lamp = Kit.Light(new Vector3(0, H - 0.15f, 11f), new Color(0.95f, 0.98f, 1f), 0.9f, 9);
        Kit.Light(new Vector3(0, H - 0.15f, 3.5f), new Color(1f, 0.97f, 0.9f), 0.8f, 7);

        // the red circle: the edge of his range, painted on the floor in arcs (a ring of thin tiles, staggered off the floor)
        var red = AnnexMesh.Solid(new Color(0.6f, 0.06f, 0.05f), 0.9f);
        for (int i = 0; i < 90; i++)
        {
            float a = i * Mathf.Tau / 90;
            var p = Head with { Y = 0 } + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Range;
            if (Mathf.Abs(p.X) > hw - 0.1f || p.Z < WallT + 0.1f || p.Z > Depth - 0.1f) continue;
            Kit.Box(p + Vector3.Up * (0.004f + (i % 2) * 0.004f), new Vector3(0.12f, 0.004f, 0.72f), red, 1f, false, null, -Mathf.RadToDeg(a));
        }
        Kit.Plate("RESEARCHERS DESIRING PRIVACY\nREMAIN OUTSIDE THE RED CIRCLE", new Vector3(-2.2f, 1.75f, WallT + 0.004f), 0, 0.85f, AnnexPlates.Style.Caution);

        // the patient: a hospital bed with its head to the bed-head panel, him on his back under a blanket, hooked up
        // to what the article lists ("a respirator ... a biventricular pacemaker ... a naso-gastric tube")
        Model("bed", BedAt, 0, true);
        var head = Model("headwall041", new Vector3(0, 0, Depth - 0.001f), 0);
        BuildPatient();
        var vent = Model("lifesupport041", BedAt + new Vector3(-1.0f, 0, 0.45f), 0, true);
        _bellows = vent.FindChild("Bellows", true, false) as Node3D ?? vent;
        var mon = Model("monitor041", BedAt + new Vector3(0.95f, 0, 0.55f), -15, true);
        var pole = Model("pole041", BedAt + new Vector3(-0.85f, 0, -0.45f), 0, true);
        var cab = Model("cabinet041", BedAt + new Vector3(0.95f, 0, -0.45f), 90, true);   // the pacemaker is on his left (+x)
        Hookups(vent, mon, pole, cab, head);
        var screen = (Node3D)mon.FindChild("Screen", true, false)!;
        // the numbers column right of the traces (screen x 0.09..0.165): short lines, small type, so it stays on the glass
        _vitals = new Label3D { FontSize = 18, PixelSize = 0.001f, Modulate = new Color(0.4f, 1f, 0.5f), OutlineSize = 0, HorizontalAlignment = HorizontalAlignment.Center,
            LineSpacing = -2, Position = new Vector3(0.012f, -0.005f, -0.001f), Shaded = false, DoubleSided = false, RotationDegrees = new Vector3(0, 180, 0) };
        screen.AddChild(_vitals);
        Click(Head, 1.8f, TalkTo, () => _alive);

        // the TV and the sitter's chair facing it, the patient behind (he watches through the sitter)
        Model("tv002", TvAt, 0, true);
        _tvText = Kit.Readout(TvAt + new Vector3(-0.1f, 0.57f, -0.32f), 180, 0.48f, 0.34f, new Color(0.85f, 0.95f, 1f), 30);
        _tvText.Text = Channels[_channel];
        Click(TvAt + new Vector3(-0.1f, 0.6f, -0.2f), 1.6f, NextChannel);
        var chairAt = TvAt + new Vector3(0, 0, -1.3f);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", chairAt, 180, 1f, true);   // facing the TV
        // the sitter, sat in it with his eyes on the screen (D-5141, the nursing log's sitter)
        _sitter = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210);
        _sitter.Position = chairAt + new Vector3(0, 0, -0.05f);
        _sitter.RotationDegrees = new Vector3(0, 180, 0);
        Root.AddChild(_sitter);
        _sitter.Seat(0.5f);
        _sitter.Nod(4);
        _sitter.Patch("D-5141");

        // the breaker for the room's circuit (the power's been unreliable since the breach)
        _breakerBox = Model("breakerbox", Breaker with { X = 5.875f, Y = 0.9f }, 90, true);   // panel toward the room, back on the wall
        Click(Breaker, 1.5f, ResetBreaker);
        Click(_plugAt, 1.4f, Unplug, () => _alive);

        // the nurses' station by the door, outside the circle
        Model("desk", new Vector3(-4.2f, 0, 2.6f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-4.2f, 0, 3.4f), 0, 1f, true);   // pulled up to the desk
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-3.8f, 0.76f, 2.4f), 0, 1f, false);   // CB monitor.x: screen toward +z
        Doc("Document SCP-041", DocText, new Vector3(-3.9f, 0.79f, 2.55f));
        Doc("041 Nursing Log", NurseLog, new Vector3(-4.5f, 0.79f, 2.6f));
        Item("First Aid Kit", "firstaid", new Vector3(-3.5f, 0.79f, 2.7f));

        NpcHuman.HearsPlayerThoughts = HearsThoughts;
    }

    bool PlayerInRange => _alive && DistTo(Head) < Range;

    /// <summary>Armed people near him hear the player's thoughts too (NpcHuman / NpcMtf ask this): they know where you are.</summary>
    bool HearsThoughts(Vector3 npcWorld) => PlayerInRange && L(npcWorld).DistanceTo(Head) < Range;

    void NextChannel()
    {
        _channel = (_channel + 1) % Channels.Length;
        _tvText.Text = Channels[_channel];
        Sound("SFX\\Interact\\Button.ogg", TvAt + Vector3.Up * 0.6f, 4);
        if (!_alive) return;
        if (_channel == _wants && !_told) { _told = true; PassOn(); }
        else if (_channel != _wants) Thought("SCP-041", _channel == 4 ? "Not this. Please, not this one again." : "No... not that. The other one. Please.");
    }

    void TalkTo()
    {
        if (!_metSaid)
        {
            _metSaid = true;
            Say("He can't speak - the respirator does his breathing. But you hear him anyway, right behind your eyes.", 5);
        }
        string want = Channels[_wants][(Channels[_wants].IndexOf(' ') + 2)..].Trim().ToLowerInvariant();
        A.Ui.ShowDialog("SCP-041", _told ? "He was watching. He saw. He's tired now." :
            $"\"He makes me watch it. Every day. Please... the {want}. Just for a while. I'll tell you what I saw.\"",
            new[] { "Okay.", "Leave." }, _ => A.Ui.CloseDialog());
    }

    /// <summary>The sitter has seen the security feeds on his breaks: where the loose SCPs are now.</summary>
    void PassOn()
    {
        var seen = new List<string>();
        foreach (var n in LooseScps())
        {
            var room = Population.RoomAt(n.node.GlobalPosition);
            seen.Add($"{n.name} - {(room != null ? RoomWords(room.Template.Name) : "somewhere dark")}");
            if (seen.Count >= 4) break;
        }
        string body = seen.Count == 0 ? "Nothing's moving out there. Not yet. That's what scares him." : string.Join("\n", seen);
        A.Ui.ShowDialog("SCP-041", "\"Thank you. Thank you. He was on the cameras at break. I saw what he saw:\"\n\n" + body, new[] { "Close" }, _ => A.Ui.CloseDialog());
        Player.Sanity = Mathf.Min(0, Player.Sanity + 120);
    }

    IEnumerable<(Node3D node, string name)> LooseScps()
    {
        foreach (var parent in new Node?[] { Facility, Facility.GetParent() })
            if (parent != null)
                foreach (var c in ScpcbD.World.Npcs.ScpNodes.Under(parent))
                    if (c is Node3D n && n.Visible && n.GlobalPosition.Y > -20)
                    {
                        string? nm = c.GetType().Name switch
                        {
                            "Npc173" => "SCP-173", "Npc106" => "SCP-106", "Npc096" => "SCP-096", "Npc049" => "SCP-049", "Npc939" => "SCP-939",
                            "Npc966" => "SCP-966", "Npc860" => "SCP-860-2", "Npc513" => "SCP-513-1", _ => null,
                        };
                        if (nm != null) yield return (n, nm);
                    }
    }

    static string RoomWords(string t) => t switch
    {
        var s when s.StartsWith("room2tesla") => "by the tesla gate",
        var s when s.StartsWith("checkpoint") => "at a checkpoint",
        var s when s.StartsWith("room2servers") => "in the server room",
        var s when s.Contains("office") => "in the offices",
        var s when s.StartsWith("gate") => "near a gate",
        var s when s.StartsWith("annex") => "in the new wing",
        var s when s.StartsWith("room2") => "in a corridor",
        var s when s.StartsWith("room3") || s.StartsWith("room4") => "at a junction",
        _ => "in " + t.Replace("room", "room ").Replace("_", " "),
    };

    void Thought(string who, string text) => A.Ui.Caption($"({who}) {text}", 4);

    /// <summary>A thought from someone near the player, read off what they're doing.</summary>
    string? ThoughtOf(NpcHuman h)
    {
        if (h.IsDead) return null;
        return h.Role switch
        {
            HumanRole.Guard => Rand(0, 2) switch { 0 => "Sweep the west corridor, then back to the checkpoint. Don't go near the heavy doors.", 1 => "If I see orange I shoot. That's what they said.", _ => "My radio's dead. Is anyone still out there?" },
            HumanRole.Scientist => Rand(0, 2) switch
            {
                0 when ScpcbD.Game.KeypadUi.AccessCode != "" => $"Maynard's code... {ScpcbD.Game.KeypadUi.AccessCode}. Don't forget it. Don't say it out loud.",
                1 => "If the containment logs survive this, someone's going to prison.",
                _ => "Lock the door. Breathe. They'll send MTF. They always send MTF.",
            },
            HumanRole.ClassD => Rand(0, 2) switch { 0 => "Stay low. Stay quiet. Nobody's counting us anymore.", 1 => "If I can get to a gate... any gate.", _ => "Was that one of them? Was that one of them?" },
            _ => null,
        };
    }

    Node3D _breakerBox = null!;
    Vector3 _plugAt = BedAt + new Vector3(0.3f, 1.37f, 1.4f);

    /// <summary>The monitor's numbers: paced at 70, the vent's set rate, his saturation; on battery or flat once he's gone.</summary>
    void UpdateVitals()
    {
        if (!_alive) { _vitals.Modulate = new Color(1f, 0.25f, 0.2f); _vitals.Text = "HR\n---\nSpO2\n---\nRR\n---"; return; }
        _vitals.Modulate = new Color(0.4f, 1f, 0.5f);
        int hr = 70 + Rand(0, 1), spo = 95 + Rand(0, 2);
        _vitals.Text = $"HR\n{hr}\nSpO2\n{spo}%\nRR 12\n{(_powerOut ? "BATT" : "PACED")}";
        if (_powerOut) _vitals.Modulate = new Color(1f, 0.7f, 0.2f);
    }

    /// <summary>SCP-041 himself: CB's Class-D body in a hospital gown, pale from years in bed (patient041.png), on
    /// his back with his head on the pillow, arms at his sides, a blanket to the waist.</summary>
    void BuildPatient()
    {
        _patient = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 210, null, AnnexMesh.AssetPath("patient041.png"));
        _patient.RotationDegrees = new Vector3(90, 0, 0);   // on his back, head toward +z
        Root.AddChild(_patient);
        _patient.ArmsDown();
        _patient.Nod(12);   // chin down a little: his head is up on the pillow
        _patient.Breathe = 0.005f;   // the ventilator breathes for him
        // put the back of his head on the pillow, his body along the middle of the mattress
        var hb = Root.ToLocal(_patient.BoneWorld("_head", "head"));
        _patient.Position += Head + new Vector3(0, -0.02f, 0) - hb;
        if (ScpcbD.Core.CmdArgs.All.Contains("--figlog041"))
            foreach (var k in new[] { "head", "neck", "spine2", "spine", "pelvis", "l_foot", "r_hand", "l_hand", "l_upperarm" })
                GD.Print($"[041] bone {k} {Root.ToLocal(_patient.BoneWorld(k)).ToString("0.000")}");
        // the blanket from the foot of the bed to his waist, turned down at the top, tucked in at the sides
        var blanket = AnnexKit.Mat("cloth.jpg");
        float top = BedAt.Z - 0.15f;     // just below his hands
        var foot = BedAt.Z - 1.0f;
        Kit.Box(new Vector3(0, 0.69f, (top + foot) / 2), new Vector3(0.9f, 0.2f, top - foot), blanket, 1.5f, false);
        Kit.Box(new Vector3(0, 0.75f, foot + 0.18f), new Vector3(0.6f, 0.12f, 0.3f), blanket, 1.5f, false);   // tented over his feet
        Kit.Box(new Vector3(0, 0.795f, top - 0.085f), new Vector3(0.88f, 0.02f, 0.16f), AnnexMesh.Solid(new Color(0.92f, 0.92f, 0.9f), 0.9f), 1f, false);
        foreach (int sx in new[] { -1, 1 }) Kit.Box(new Vector3(sx * 0.47f, 0.52f, (top + foot) / 2), new Vector3(0.02f, 0.26f, top - foot - 0.02f), blanket, 1.5f, false);
        Kit.Box(new Vector3(0, 0.55f, foot - 0.01f), new Vector3(0.92f, 0.3f, 0.02f), blanket, 1.5f, false);   // hanging over the foot of the bed
    }

    /// <summary>Runs the tubes and leads: the respirator's two corrugated hoses to a tracheostomy at his throat, the
    /// naso-gastric line from the feed pump to his nose (taped to his cheek), the monitor's ECG leads under his gown and
    /// the oximeter clip on a finger, the pacemaker programmer's wand on his chest over the implant, and the respirator's
    /// mains lead into the bed-head panel.</summary>
    void Hookups(Node3D vent, Node3D mon, Node3D pole, Node3D cab, Node3D headwall)
    {
        Vector3 At(Node3D m, string n) => Root.ToLocal(((Node3D)m.FindChild(n, true, false)!).GlobalPosition);
        var hb = Root.ToLocal(_patient.BoneWorld("_head", "head"));
        var nb = Root.ToLocal(_patient.BoneWorld("neck"));
        var sp = Root.ToLocal(_patient.BoneWorld("spine2", "spine1"));
        // the face is straight up (+y) with the head toward +z
        var throat = nb + new Vector3(0, 0.07f, -0.01f);
        var nose = hb + new Vector3(0, 0.13f, -0.06f);
        var chest = sp + new Vector3(0.09f, 0.12f, 0.05f);    // his left (+x), below the collarbone: the pacemaker
        // tracheostomy: a white flange and a swivel connector, the circuit's Y-piece above it
        var white = AnnexMesh.Solid(new Color(0.94f, 0.94f, 0.92f), 0.45f);
        AnnexMesh.Box(Root, throat, new Vector3(0.06f, 0.008f, 0.025f), white);
        AnnexMesh.Cyl(Root, throat + new Vector3(0, 0.025f, 0), 0.009f, 0.04f, white, null, 10);
        var y = throat + new Vector3(-0.03f, 0.07f, 0);
        AnnexMesh.Tube(Root, new[] { throat + new Vector3(0, 0.04f, 0), y }, _ => 0.009f, white, 4, 8);
        var hose = AnnexMesh.Solid(new Color(0.75f, 0.85f, 0.9f), 0.35f);
        var hoseB = AnnexMesh.Solid(new Color(0.78f, 0.82f, 0.86f), 0.35f);
        foreach (var (port, mat, lift) in new[] { (At(vent, "PortA"), hose, 0.0f), (At(vent, "PortB"), hoseB, 0.06f) })
        {
            var mid = (port + y) / 2 + new Vector3(0, -0.12f - lift, 0);
            AnnexMesh.Tube(Root, new[] { port, port + new Vector3(0.12f, -0.05f, 0), mid, y + new Vector3(-0.15f, 0.02f, lift * 0.3f), y }, t => 0.016f + 0.0028f * Mathf.Sin(t * 140), mat, 90, 10);
        }
        // naso-gastric tube: from the pump over the bed rail, along the pillow, taped on the cheek, into his nose
        var ng = AnnexMesh.Solid(new Color(0.92f, 0.85f, 0.55f), 0.3f);
        var feed = At(pole, "Feed");
        var cheek = nose + new Vector3(0.05f, -0.02f, 0.03f);
        cheek = nose + new Vector3(-0.05f, -0.02f, 0.03f);
        AnnexMesh.Tube(Root, new[] { feed, feed + new Vector3(0.1f, -0.2f, 0.2f), new Vector3(-0.45f, 0.62f, hb.Z - 0.2f), new Vector3(-0.25f, 0.62f, hb.Z + 0.05f), cheek + new Vector3(-0.06f, -0.03f, 0.02f), cheek, nose }, _ => 0.0028f, ng, 40, 6);
        AnnexMesh.Box(Root, cheek + new Vector3(0, 0.004f, 0), new Vector3(0.03f, 0.003f, 0.022f), white);
        // ECG leads from the monitor, in under the neckline; the oximeter clip on his left hand (+x)
        var lead = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.6f);
        var leads = At(mon, "Leads");
        for (int i = 0; i < 3; i++)
        {
            var end = sp + new Vector3(-0.06f + i * 0.06f, 0.1f, 0.14f);
            AnnexMesh.Tube(Root, new[] { leads, leads + new Vector3(-0.1f, -0.4f, -0.1f), new Vector3(0.48f, 0.66f, end.Z - 0.05f + i * 0.02f), end }, _ => 0.0022f, lead, 24, 5);
        }
        var hand = Root.ToLocal(_patient.BoneWorld("l_hand", "hand.l"));   // the +x hand, by the monitor
        var clip = hand + new Vector3(0, 0, -0.08f);
        AnnexMesh.Box(Root, clip, new Vector3(0.025f, 0.025f, 0.035f), AnnexMesh.Solid(new Color(0.7f, 0.15f, 0.12f), 0.5f));
        AnnexMesh.Tube(Root, new[] { leads + new Vector3(0, -0.02f, 0), leads + new Vector3(-0.05f, -0.6f, -0.2f), new Vector3(0.52f, 0.58f, clip.Z), clip }, _ => 0.002f, lead, 24, 5);
        // the pacemaker: a small square bulge under the gown, the programmer's wand on it, its curly cord back to the cabinet
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.05f, 0.012f, 0.055f), 0.006f), AnnexMesh.Solid(new Color(0.6f, 0.7f, 0.74f), 0.85f), Root, chest);
        var wand = chest + new Vector3(0, 0.025f, 0);
        AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.07f, 0.03f, 0.1f), 0.012f), AnnexMesh.Solid(new Color(0.55f, 0.57f, 0.6f), 0.55f), Root, wand);
        var wp = At(cab, "Wand");
        var coil = new List<Vector3>();
        for (int i = 0; i <= 60; i++)
        {
            float t = i / 60f;
            var c = wp.Lerp(wand + new Vector3(0, 0.02f, -0.05f), t) + new Vector3(0, -0.12f * Mathf.Sin(t * Mathf.Pi), 0);
            coil.Add(c + new Vector3(Mathf.Cos(t * 70) * 0.008f, Mathf.Sin(t * 70) * 0.008f, 0));
        }
        AnnexMesh.Tube(Root, coil, _ => 0.0022f, lead, 240, 5);
        // the respirator's mains lead, up the wall into the bed-head panel's first socket
        var plug = At(vent, "Plug");
        _plugAt = At(headwall, "Socket0");
        AnnexMesh.Tube(Root, new[] { plug, plug + new Vector3(0, -0.5f, 0.05f), new Vector3(plug.X + 0.1f, 0.02f, Depth - 0.06f), new Vector3(_plugAt.X - 0.1f, 0.02f, Depth - 0.04f), _plugAt + new Vector3(0, -0.15f, -0.02f), _plugAt }, _ => 0.004f, lead, 30, 6);
        AnnexMesh.Box(Root, _plugAt + new Vector3(0, 0, -0.012f), new Vector3(0.04f, 0.045f, 0.025f), AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.88f), 0.5f));
    }

    void ResetBreaker()
    {
        Sound("SFX\\Interact\\LeverFlip.ogg", Breaker, 6);
        if (!_powerOut) { Say("The breaker's already on.", 3); return; }
        _powerOut = false; _outT = 0;
        AnnexEquip.SetBreaker(_breakerBox, true);
        _lamp.Visible = true;
        Say("You throw the breaker. The lights stutter back, and the respirator hisses into its rhythm again.", 5);
        _nextOut = 70 * Rnd(200, 400);
    }

    void Unplug()
    {
        A.Ui.ShowDialog("SCP-041", "The respirator's plug is in reach. He knows you're thinking about it.", new[] { "Pull the plug", "Leave it" }, k =>
        {
            A.Ui.CloseDialog();
            if (k == 0) Die("You pull the plug. The bellows sag. For a moment you hear a child singing, very clearly - then nothing at all.");
        });
    }

    void Die(string msg)
    {
        if (!_alive) return;
        _alive = false;
        _bellows.Scale = new Vector3(1, 0.7f, 1);
        UpdateVitals();
        Say(msg, 7);
        _tvText.Text = "";
        GD.Print("[041] dead");
    }

    public override void Tick(float ft)
    {
        // the respirator breathes for him (and stops when he does, or the power does)
        if (_alive && !_powerOut) _bellows.Scale = new Vector3(1, 1f + 0.35f * Mathf.Sin(Time.GetTicksMsec() / 700f), 1);
        if ((_vitalT -= ft) <= 0) { _vitalT = 70 * 1.5f; UpdateVitals(); }
        if (!_alive) return;
        // the power since the breach: drops now and then; the life support runs on its battery for a minute
        if (!_powerOut && (_nextOut -= ft) <= 0)
        {
            _powerOut = true; _outT = 70 * 60;
            AnnexEquip.SetBreaker(_breakerBox, false);
            _lamp.Visible = false;
            Sound("SFX\\Room\\Blackout.ogg", Breaker, 10);
            if (PlayerInRange || DistTo(Head) < 16) Say("The lights die. A battery alarm starts beeping on the life support. Somewhere a breaker has tripped.", 6);
        }
        if (_powerOut)
        {
            if ((_beep -= ft) <= 0) { _beep = 70 * 1.2f; Sound("SFX\\Interact\\Button2.ogg", BedAt + new Vector3(-1.3f, 1f, 0.6f), 8, 0.6f); }
            if ((_outT -= ft) <= 0) { Die(DistTo(Head) < 16 ? "The battery alarm runs down into a flat tone. The voice in your head stops mid-word." : ""); return; }
        }
        if (!PlayerInRange) return;
        // he begs for the channel
        if (!_told && (_askT -= ft) <= 0) { _askT = 70 * Rnd(25, 45); Thought("SCP-041", $"Please. Change it. Channel {Channels[_wants].Split(' ')[1]}."); }
        // the thoughts of the people near you
        if ((_thoughtT -= ft) <= 0)
        {
            _thoughtT = 70 * Rnd(6, 11);
            var near = NpcHuman.All.Where(h => GodotObject.IsInstanceValid(h) && !h.IsDead && h.GlobalPosition.DistanceTo(Player.GlobalPosition) < Range).OrderBy(_ => Rng.Next()).FirstOrDefault();
            if (Rand(0, 2) == 0 && DistTo(_sitter.Position) < Range)
                Thought("the sitter", Rand(0, 2) switch { 0 => "Don't look at the screen. Don't look at the screen.", 1 => "Three weeks. Then they said I can go.", _ => "He's in my head again. He likes this part." });
            else if (near != null && ThoughtOf(near) is { } t) Thought(near.Role switch { HumanRole.Guard => "a guard", HumanRole.Scientist => "a researcher", _ => "someone hiding" }, t);
            else if (Rand(0, 2) == 0) Thought("the TV static", Rand(0, 1) == 0 ? "...don't know that tune..." : "...she likes me, she likes me not...");
        }
    }

    public override string Describe() => $"{(_alive ? "alive" : "dead")} ch {_channel} wants {_wants} power {(_powerOut ? $"OUT {_outT / 70:0}s" : "on")} inRange {PlayerInRange}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "near": Player.Teleport(W(BedAt + new Vector3(2, 0, -3))); break;
            case "channel": _channel = (_wants + Channels.Length - 1) % Channels.Length; NextChannel(); break;
            case "outage": _nextOut = 0; break;
            case "die": _nextOut = 0; Tick(1); _outT = 1; Tick(1); break;
            case "thought": Player.Teleport(W(BedAt + new Vector3(2, 0, -3))); _thoughtT = 0; break;
        }
    }

    const string DocText = @"Item #: SCP-041

Object Class: Safe

Special Containment Procedures: SCP-041 is hospitalized in the medical wing. Researchers who wish to keep their thoughts private are to remain outside the red circle marked on the floor, 15 m from SCP-041. SCP-041's mental health benefits from a 'sitter' who watches television in its room and concentrates on the programme, allowing SCP-041 to watch through the sitter's mind. The ideal sitter is a Class-D of below-average intelligence with a single train of thought.

Description: SCP-041 is a male patient in a persistent vegetative state, kept alive by a respirator, a biventricular pacemaker and a naso-gastric tube. SCP-041 broadcasts its thoughts to everyone within approximately 10 m, and receives theirs. SCP-041 has coerced sitters into watching programmes they did not wish to watch.

Addendum: Audio recordings of television static in SCP-041's room contain faint voices.";

    const string NurseLog = @"041 NURSING LOG

Mon - Respirator filter changed. Sitter D-5141 complained of 'the horror movie again'. Patient insists. Sitter compliant.

Wed - Dr. ███ heard a little girl singing a children's song in her head during rounds. The voice said: 'I don't know that tune.' Patient denies it was him.

Thu - Reminder: STOP using the patient as a 'she likes me / she likes me not' detector. - Dr. Klein

Since the breach - The room's breaker keeps tripping. The life support has about a minute of battery. If you hear the alarm, RESET THE BREAKER on the east wall.";
}
