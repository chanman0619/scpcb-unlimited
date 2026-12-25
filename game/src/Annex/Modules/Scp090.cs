using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-090 "Apocorubik's Cube" (GXS). HCZ bunker behind a Level 5 door (the article's "AXA" clearance): the cube on
/// its sensor cradle under a camera rig, the imaging station (four faces live on the monitor: LOCAL and three GLOBAL),
/// the supercomputer racks that read it, and the "DO NOT BET ON ALIGNMENTS" memo.
/// Card (user 2026-12-17): the cube shifts by itself. Now and then six segments of its local face line up, and about
/// two minutes later (the article's two hours, compressed) a disaster strikes the player's zone: a contained SCP breaks
/// out, the power fails, a tesla gate misfires, a gas line ruptures - real, but the warning never says which. The
/// station's guarded FORCE ROTATION button twists it on purpose: an instant ten-segment alignment, and two minutes later
/// something major happens near the player (SCP-106, or the nearest breach). A gamble whose only reward is the "You
/// Were Warned" achievement. The cube can be carried: off the cradle its local face reads around whoever holds it, and
/// it is busier - disasters come twice as often, and close.
/// </summary>
public sealed class Scp090 : AnnexModule
{
    public override string Number => "090";
    public override string Title => "Apocorubik's Cube";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Keter";
    public override float Width => 10f;
    public override float Depth => 10f;
    public override int EntranceKey => 5;

    const float H = 3.4f, Lead = 70 * 120;   // the warning comes two minutes ahead
    static readonly Vector3 CradleAt = new(0.6f, 0, 6.2f), StationAt = new(-2.6f, 0, 3.0f);
    static readonly Vector3 CubeRest = CradleAt + new Vector3(0, 1.03f, 0);
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly string[] ZoneNames = { "LIGHT CONTAINMENT", "HEAVY CONTAINMENT", "ENTRANCE ZONE" };

    readonly int[,] _faces = new int[6, 16];
    readonly HashSet<int> _lit = new();       // the local face's aligned cells (lit on the monitor)
    ItemNode? _cube;
    Image _img = null!;
    ImageTexture _tex = null!;
    Label3D _status = null!;
    Node3D _leds = null!;
    float _clock, _twistT = 70 * 6, _nextAlign, _eventT = -1, _warnedT = -1, _ledT, _scanT, _gasLeft;
    bool _major, _carried, _onCradle, _dirty = true;
    int _zone = -1;
    Vector3 _where;
    MeshInstance3D? _gas;
    Vector3 _gasAt;
    string _statusText = "";

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.05f, 0, 5.35f), CubeRest);   // close on the cube in its cradle

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        Kit.Light(new Vector3(-1.5f, H - 0.15f, 3.0f), new Color(0.95f, 0.97f, 1f), 1.1f, 10);
        Kit.Light(new Vector3(0.6f, H - 0.15f, 7.0f), new Color(0.95f, 0.97f, 1f), 1.0f, 10);
        Kit.Plate("SCP-090\nAXA CLEARANCE ONLY", new Vector3(-1.9f, 1.9f, WallT / 2 + 0.016f), 0, 0.6f, AnnexPlates.Style.Danger);

        // the cradle and the cube on it
        Model("cradle090", CradleAt, 0);
        Kit.Collider(CradleAt + new Vector3(0, 0.5f, 0), new Vector3(0.34f, 1.0f, 0.34f));
        foreach (int s in new[] { -1, 1 }) Kit.Collider(CradleAt + new Vector3(s * 0.75f, 1.05f, 0), new Vector3(0.1f, 2.1f, 0.1f));
        Kit.Light(CradleAt + new Vector3(0, 1.75f, 0.2f), new Color(1f, 0.98f, 0.92f), 0.6f, 2.5f, false, false);
        Scramble(true);
        _cube = Item("SCP-090", "cube090", CubeRest);

        // the imaging station
        var st = Model("station090", StationAt, 0);
        Kit.Collider(StationAt + new Vector3(0, 0.4f, 0), new Vector3(1.5f, 0.8f, 0.75f));
        var screen = (MeshInstance3D)st.FindChild("Screen", true, false)!;
        _img = Image.CreateEmpty(512, 320, false, Image.Format.Rgba8);
        _tex = ImageTexture.CreateFromImage(_img);
        screen.MaterialOverride = new StandardMaterial3D { AlbedoTexture = _tex, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest };
        // screen-local text: titles over the four panels and the status line (the screen is 0.9 x 0.56 m at y 1.16, z +0.168 back, facing -z)
        var sc = StationAt + new Vector3(0, 1.16f, 0.16f);
        string[] titles = { "LOCAL", "GLOBAL-A", "GLOBAL-B", "GLOBAL-C" };
        for (int p = 0; p < 4; p++)
        {
            float x = -0.225f + (p % 2) * 0.45f, y = 0.245f - (p / 2) * 0.23f;
            Text(titles[p], sc + new Vector3(-x, y, -0.002f), p == 0 ? new Color(1f, 0.85f, 0.3f) : new Color(0.6f, 0.85f, 1f), 26);
        }
        _status = Text("", sc + new Vector3(0, -0.245f, -0.002f), new Color(0.5f, 1f, 0.6f), 24);
        ClickBox(StationAt + new Vector3(0.18f, 0.83f, -0.2f), new Vector3(0.07f, 0.05f, 0.07f), 1.4f, Button);
        Doc("Document SCP-090", DocText, StationAt + new Vector3(-0.5f, 0.775f, -0.15f));
        Doc("Memo: DO NOT BET ON ALIGNMENTS", MemoText, StationAt + new Vector3(0.45f, 0.775f, -0.12f));
        Model("chair048", StationAt + new Vector3(0, 0, -0.85f), 180, true);
        Kit.Plate("DO NOT BET ON ALIGNMENTS", new Vector3(-hw + WallT / 2 + 0.016f, 1.7f, 3.0f), 90, 0.7f, AnnexPlates.Style.Caution);

        // the racks that read it
        for (int i = 0; i < 4; i++)
        {
            var r = Model("rack090", new Vector3(-3.6f + i * 0.72f, 0, Depth - WallT / 2 - 0.46f), 0, true);
            if (i == 1) _leds = (Node3D)r.FindChild("Leds", true, false)!;
        }
        Loop(AnnexMesh.AssetPath("hum088.wav"), new Vector3(-2.5f, 1.2f, Depth - 1), 5, -16);   // the racks' fans
        _nextAlign = 70 * 60 * Rnd(8, 14);
    }

    Label3D Text(string s, Vector3 local, Color c, int size)
    {
        var l = new Label3D { Text = s, FontSize = size, PixelSize = 0.0007f, Modulate = c, OutlineSize = 0, Shaded = false, Position = local, RotationDegrees = new Vector3(0, 180, 0) };
        Root.AddChild(l);
        return l;
    }

    // ---------------------------------------------------------------- the cube's state

    /// <summary>A jumble on every face, with no group of five or more alike on the local face.</summary>
    void Scramble(bool all)
    {
        for (int f = 0; f < 6; f++)
            for (int i = 0; i < 16; i++)
                if (all || Rng.Next(4) == 0) _faces[f, i] = Rng.Next(6);
        for (int guard = 0; guard < 50 && Biggest(out var g) >= 5; guard++) _faces[0, g[Rng.Next(g.Count)]] = Rng.Next(6);
        _lit.Clear();
        _dirty = true;
    }

    /// <summary>The largest connected group of one colour on the local face.</summary>
    int Biggest(out List<int> group)
    {
        group = new List<int>();
        var seen = new bool[16];
        for (int s = 0; s < 16; s++)
        {
            if (seen[s]) continue;
            var g = new List<int>(); var q = new Queue<int>(); q.Enqueue(s); seen[s] = true;
            while (q.Count > 0)
            {
                int c = q.Dequeue(); g.Add(c);
                foreach (int n in Neighbours(c)) if (!seen[n] && _faces[0, n] == _faces[0, s]) { seen[n] = true; q.Enqueue(n); }
            }
            if (g.Count > group.Count) group = g;
        }
        return group.Count;
    }

    static IEnumerable<int> Neighbours(int c)
    {
        int r = c / 4, k = c % 4;
        if (r > 0) yield return c - 4;
        if (r < 3) yield return c + 4;
        if (k > 0) yield return c - 1;
        if (k < 3) yield return c + 1;
    }

    /// <summary>Lines up 'n' connected segments of one colour on the local face (a random walk over the grid).</summary>
    void Align(int n)
    {
        int colour = Rng.Next(6);
        var cells = new List<int> { Rng.Next(16) };
        while (cells.Count < n)
        {
            var edge = cells.SelectMany(Neighbours).Where(c => !cells.Contains(c)).ToList();
            cells.Add(edge[Rng.Next(edge.Count)]);
        }
        foreach (int c in cells) _faces[0, c] = colour;
        // the rest must not join it
        for (int i = 0; i < 16; i++) if (!cells.Contains(i) && _faces[0, i] == colour) _faces[0, i] = (colour + 1 + Rng.Next(5)) % 6;
        _lit.Clear(); foreach (int c in cells) _lit.Add(c);
        _dirty = true;
    }

    static Image[]? _glyphs;
    static Image Glyph(int k)
    {
        _glyphs ??= Enumerable.Range(0, 6).Select(j =>
        {
            var im = Image.LoadFromFile(ScpcbD.Annex.AnnexMesh.AssetPath($"etch090_{j}.png"));
            im.Convert(Image.Format.Rgba8); im.Resize(20, 20, Image.Interpolation.Lanczos);
            return im;
        }).ToArray();
        return _glyphs[((k % 6) + 6) % 6];
    }

    void Draw()
    {
        _img.Fill(new Color(0.02f, 0.03f, 0.04f));
        int[] shown = { 0, 2, 3, 4 };
        bool blink = (int)(_clock / 25) % 2 == 0;
        for (int p = 0; p < 4; p++)
        {
            int ox = 16 + (p % 2) * 256, oy = 28 + (p / 2) * 132;
            bool live = _onCradle;
            for (int i = 0; i < 16; i++)
            {
                int x = ox + (i % 4) * 54, y = oy + (i / 4) * 24;
                // each piece as its etched sigil (the cube has no colours: glowing white marks on black)
                _img.FillRect(new Rect2I(x, y, 50, 20), new Color(0.08f, 0.08f, 0.09f));
                if (live) { var g = Glyph(_faces[shown[p], i]); _img.BlendRect(g, new Rect2I(0, 0, 20, 20), new Vector2I(x + 15, y)); }
                if (live && p == 0 && _lit.Contains(i) && blink)
                {
                    var w = new Color(1, 1, 1);
                    _img.FillRect(new Rect2I(x - 2, y - 2, 54, 2), w); _img.FillRect(new Rect2I(x - 2, y + 20, 54, 2), w);
                    _img.FillRect(new Rect2I(x - 2, y, 2, 20), w); _img.FillRect(new Rect2I(x + 50, y, 2, 20), w);
                }
            }
        }
        _tex.Update(_img);
    }

    void Paint()
    {
        if (_cube == null || !GodotObject.IsInstanceValid(_cube)) return;
        for (int f = 0; f < 6; f++)
            for (int i = 0; i < 16; i++)
                if (_cube.FindChild($"St{f}_{i}", true, false) is MeshInstance3D m) m.MaterialOverride = ScpcbD.Annex.AnnexModels11.Sticker090Mat(_faces[f, i]);
    }

    // ---------------------------------------------------------------- tick

    public override void Tick(float ft)
    {
        _clock += ft;
        if ((_scanT -= ft) <= 0) { _scanT = 35; Locate(); }
        // the racks' lights
        if ((_ledT -= ft) <= 0 && _leds != null) { _ledT = 70 * Rnd(0.1f, 0.4f); _leds.Visible = !_leds.Visible || Rng.Next(3) > 0; }
        // the cube turns itself now and then (faster off the cradle)
        if ((_twistT -= ft) <= 0)
        {
            _twistT = 70 * Rnd(15, 40) / (_onCradle ? 1 : 2);
            if (_eventT < 0) Scramble(false); else _dirty = true;
            if (DistTo(CradleAt + Vector3.Up) < 5 && _onCradle) Sound("SFX\\Interact\\LeverFlip.ogg", CubeRest, 4, 0.25f);
        }
        // an alignment
        if (_eventT < 0 && _clock >= _nextAlign && (_onCradle || _carried)) Foretell(false);
        if (_eventT >= 0 && (_eventT -= ft) <= 0) { _eventT = -1; Happen(); }
        if (_warnedT > 0 && (_warnedT -= ft) <= 0)
        {
            if (Player.KillTimer >= 0) { Achievements.Give(Achievements.Warned090); Say("You were warned. You're still here.", 4); if (Log) GD.Print("[090] survived: You Were Warned"); }
            else if (Log) GD.Print("[090] the player died in the forced event");
        }
        GasTick(ft);
        string st = !_onCradle ? "NO SIGNAL - OBJECT NOT ON CRADLE"
            : _eventT >= 0 ? $"LOCAL ALIGNMENT {(_major ? 10 : 6)} SEG - {(_major ? "MAJOR " : "")}EVENT T-{(int)(_eventT / 70 / 60)}:{(int)(_eventT / 70) % 60:00}  {(_zone >= 0 ? ZoneNames[_zone] : "")}"
            : "NO ALIGNMENT";
        if (st != _statusText) { _statusText = st; _status.Text = st; _status.Modulate = _eventT >= 0 ? new Color(1f, 0.35f, 0.3f) : new Color(0.5f, 1f, 0.6f); }
        if (_dirty || (_lit.Count > 0 && (int)(_clock / 25) != (int)((_clock - ft) / 25))) { _dirty = false; Draw(); Paint(); }
    }

    /// <summary>Where the cube is: on its cradle, in the player's pockets, or lying somewhere.</summary>
    void Locate()
    {
        _carried = Inv.Slots.Any(s => s?.Data.TempName == "cube090");
        if (_cube == null || !GodotObject.IsInstanceValid(_cube) || _cube.Data.Picked || !_cube.Visible)
            _cube = Inv.WorldItems.FirstOrDefault(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == "cube090" && !i.Data.Picked && i.Visible);
        bool on = !_carried && _cube != null && _cube.GlobalPosition.DistanceTo(W(CubeRest)) < 0.3f;
        if (on != _onCradle)
        {
            _onCradle = on; _dirty = true;
            if (!on && _eventT < 0) _nextAlign = Mathf.Min(_nextAlign, _clock + 70 * 60 * Rnd(4, 7));   // carried, it's busier
            if (on) _nextAlign = Mathf.Max(_nextAlign, _clock + 70 * 60 * Rnd(5, 9));
            if (Log) GD.Print($"[090] cube {(on ? "back on the cradle" : _carried ? "carried" : "off the cradle")}");
        }
    }

    int PlayerZone() => AnnexWorld.NearestRoom(A, Player.GlobalPosition, 60)?.Zone ?? 1;

    /// <summary>An alignment: six segments (a disaster in the zone) or, forced, ten (something major near the player).</summary>
    void Foretell(bool major)
    {
        _major = major;
        Align(major ? 10 : 6);
        _eventT = major ? Lead : Lead * Rnd(0.9f, 1.1f);
        _zone = PlayerZone();
        _where = Player.GlobalPosition;
        if (_onCradle && DistTo(StationAt + Vector3.Up) < 6)
            Say(major ? "The cube clicks round on its own, and the monitor's LOCAL face fills: ten segments, one colour. The status line turns red." : "On the monitor, six segments of the LOCAL face slide into one colour and start to blink. EVENT T-2:00.", 6);
        else if (_carried)
            Say("In your pocket the cube gives a soft click, then another. When you look, six squares on top have lined up.", 5);
        if (Log) GD.Print($"[090] alignment {(major ? 10 : 6)}: zone {_zone} in {_eventT / 70:0}s");
    }

    // ---------------------------------------------------------------- what happens

    void Happen()
    {
        var at = Player.GlobalPosition;
        string kind;
        if (_major) kind = Major(at);
        else
        {
            // carried: around the carrier; on the cradle: anywhere in the zone it named
            var options = new List<string> { "blackout", "gas" };
            if (Breachable(_carried ? 40 : 9999, _carried ? -1 : _zone).Any()) { options.Add("breach"); options.Add("breach"); }
            if (Teslas(_carried ? 40 : 9999, _carried ? -1 : _zone).Any()) options.Add("tesla");
            kind = options[Rng.Next(options.Count)];
            switch (kind)
            {
                case "breach": var m = Breachable(_carried ? 40 : 9999, _carried ? -1 : _zone).OrderBy(x => x.W(Vector3.Zero).DistanceTo(at)).First(); m.ForceBreach(); kind += " " + m.Number; break;
                case "tesla": foreach (var g in Teslas(_carried ? 40 : 9999, _carried ? -1 : _zone).Take(2)) g.E.State = 1; break;
                case "blackout": Blackout(); break;
                case "gas": GasLeak(_carried || PlayerZone() == _zone ? at : RoomIn(_zone) ?? at); break;
            }
        }
        if (Log) GD.Print($"[090] the event: {kind}");
        _lit.Clear(); _dirty = true; _major = false; _zone = -1;
        _nextAlign = _clock + 70 * 60 * (_onCradle ? Rnd(8, 14) : Rnd(4, 7));
    }

    string Major(Vector3 at)
    {
        _warnedT = 70 * 30;   // live 30 s through it: "You Were Warned"
        var ev = ScpcbD.Game.Events.EventSystem.Current;
        if (ev?.Scp106 is { } s && GodotObject.IsInstanceValid(s) && !WorldState.Contained106)
        {
            s.State = 0;   // it comes up through the floor for the player
            Say("The air goes cold and close, and smells of rot. The floor under you begins to stain black.", 5);
            return "106";
        }
        if (Breachable(9999, -1).OrderBy(x => x.W(Vector3.Zero).DistanceTo(at)).FirstOrDefault() is { } m) { m.ForceBreach(); return "breach " + m.Number; }
        Blackout(); GasLeak(at);
        foreach (var g in Teslas(60, -1).Take(3)) g.E.State = 1;
        return "blackout+gas+tesla";
    }

    IEnumerable<AnnexModule> Breachable(float within, int zone) => A.Modules.Where(m => m != this && m.CanBreach
        && m.W(Vector3.Zero).DistanceTo(Player.GlobalPosition) < within && (zone < 0 || AnnexWorld.NearestRoom(A, m.W(Vector3.Zero), 60)?.Zone == zone));

    IEnumerable<ScpcbD.Game.Events.EventSystem.TeslaGate> Teslas(float within, int zone) => ScpcbD.Game.Events.EventSystem.TeslaGates
        .Where(g => g.State == 0 && g.Centre.DistanceTo(Player.GlobalPosition) < within && (zone < 0 || g.E.Room.Zone == zone));

    Vector3? RoomIn(int zone)
    {
        var rooms = A.Facility.Layout.Rooms.Where(r => r.Zone == zone).ToList();
        if (rooms.Count == 0) return null;
        var r = rooms[Rng.Next(rooms.Count)];
        const float K = Units.BlitzToMeters;
        return new Vector3(r.X * K, r.Y * K + 0.1f, -r.Z * K);
    }

    void Blackout()
    {
        Player.LightBlink = 14;
        Sfx.Play2D(Player, "SFX\\Room\\Blackout.ogg");
        Say("Every light dies at once. Somewhere far off, a generator coughs and fails to catch.", 5);
    }

    void GasLeak(Vector3 at)
    {
        _gasAt = at with { Y = AnnexWorld.Floor(A, at) };
        _gasLeft = 70 * 45;
        _gas?.QueueFree();
        _gas = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 16, Rings = 8 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.78f, 0.6f, 0.2f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled } };
        Root.GetParent().AddChild(_gas); Sent(_gas);   // (joined players: they were never told of it; 2026-12-24)
        _gas.GlobalPosition = _gasAt + Vector3.Up;
        _gas.Scale = new Vector3(4, 2, 4);
        Sfx.Play3D(_gas, "SFX\\General\\Hiss.ogg", 14, 1f);
        if (Player.GlobalPosition.DistanceTo(_gasAt) < 12) Say("A pipe bursts with a shriek, and the corridor fills with a choking yellowish fog.", 5);
    }

    void GasTick(float ft)
    {
        if (_gas == null) return;
        if ((_gasLeft -= ft) <= 0) { _gas.QueueFree(); _gas = null; return; }
        ((StandardMaterial3D)_gas.MaterialOverride).AlbedoColor = new Color(0.75f, 0.78f, 0.6f, 0.2f * Mathf.Min(1, _gasLeft / (70 * 8)));
        var d = (Player.Camera.GlobalPosition - (_gasAt + Vector3.Up)) / new Vector3(4, 2, 4);
        if (d.Length() > 1 || Player.WearingGasMask > 0 || Player.WearingHazmat > 0) return;
        Player.Injuries += 0.012f * ft / 70 * 10;
        Player.Stamina = Mathf.Min(Player.Stamina, 30);
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 300);
        if (Player.Injuries > 4.5f) Player.KillAs(DeathKind.Choke, _gasAt, "Asphyxiated in a gas leak.\n\nSCP-090's local face had shown a six-segment alignment two minutes earlier.");
    }

    // ---------------------------------------------------------------- the button

    void Button()
    {
        if (_eventT >= 0) { Say("The button's guard is locked down while an alignment is live.", 3); return; }
        A.Ui.ShowDialog("Imaging station", "FORCE ROTATION\n\nManual actuation of the cradle's rotor. Every forced alignment on record has been followed by a major incident. Authorisation: O5 only.",
            new[] { "Flip the guard and press it", "Leave it alone" }, pick =>
            {
                if (pick != 0) return;
                Sound("SFX\\Interact\\LeverFlip.ogg", StationAt + new Vector3(0.18f, 0.83f, -0.2f), 4);
                if (!_onCradle) { Say("The rotor whirs on an empty cradle.", 3); return; }
                Sound("SFX\\Room\\Intro\\Light2.ogg", CubeRest, 6, 0.6f);
                Foretell(true);
            });
    }

    // ---------------------------------------------------------------- twisting it by hand
    // (user 2026-12-17: using it brings up the cube to twist; after 1-20 turns it breaks an SCP out of its chamber, which
    // comes out and goes where it can, and the PA says which)

    int _turnsLeft = -1;
    readonly HashSet<string> _released = new();

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "cube090") return false;
        Inv.SelectedItem = null;
        var ui = A.Ui.Cube;
        if (_turnsLeft < 0) _turnsLeft = Rand(1, 20);
        // co-op: a joined player's hands - the cube comes up on their machine, its every twist and its closing sent back
        // here (user 2026-12-21: it came up on the host's screen)
        if (!Player.IsLocal)
        {
            var who = Player;
            if (AnnexUi.ForRemote("Cube", ui.State(), new AnnexUi.Keep(ans =>
                {
                    if (ans.Length > 1) ui.SetState(System.Convert.FromBase64String(ans[1..]));
                    if (ans[0] == 'T') Twisted();
                    else if (ans[0] == 'S') { SyncFaces(); who.Playable = false; who.Implode("Someone inform the Black Queen that the Baseline Reality has been destroyed. The Library can no longer be opened in this location."); }
                    else { who.Playable = true; SyncFaces(); }
                })))
            { who.Playable = false; return true; }
        }
        ui.Twisted = Twisted;
        ui.Solved = SolvedIt;
        Player.Playable = false;
        ui.Begin(() => { Player.Playable = true; SyncFaces(); });
        if (Log) GD.Print($"[090] in hand: {_turnsLeft} turns to the next release");
        return true;
    }

    void SyncFaces()
    {
        var f = A.Ui.Cube.Faces();
        for (int k = 0; k < 6; k++) for (int i = 0; i < 16; i++) _faces[k, i] = f[k, i];
        _dirty = true;
    }

    /// <summary>Solved (user 2026-12-17): the universe implodes - a flash, then black - and the game ends.</summary>
    void SolvedIt()
    {
        if (Log) GD.Print("[090] solved: the universe implodes");
        if (Player.IsLocal) Achievements.Give(Achievements.Solved090);
        var ui = A.Ui.Cube;
        ui.Solved = null;
        ui.Close();
        Player.Playable = false;
        Player.Implode("Someone inform the Black Queen that the Baseline Reality has been destroyed. The Library can no longer be opened in this location.");
    }

    void Twisted()
    {
        Sfx.Play2D(Player, "SFX\\Interact\\PickItem2.ogg", 0.35f);
        SyncFaces();
        if (--_turnsLeft > 0) return;
        _turnsLeft = Rand(1, 20);
        ReleaseOne();
    }

    /// <summary>Breaks one contained SCP out of its chamber (an annex SCP that can get out, or SCP-106) and has the PA
    /// name it. With nothing left to let out, the cube settles for one of its other disasters.</summary>
    void ReleaseOne()
    {
        var options = new List<string>();
        foreach (var m in A.Modules) if (m != this && m.CanBreach && !_released.Contains(m.Number)) options.Add(m.Number);
        var ev = ScpcbD.Game.Events.EventSystem.Current;
        bool can106 = ev?.Scp106 is { } s106 && GodotObject.IsInstanceValid(s106) && s106.State != 0 && !_released.Contains("106");
        if (can106) options.Add("106");
        while (options.Count > 0)
        {
            var pick = options[Rng.Next(options.Count)];
            options.Remove(pick);
            bool ok;
            if (pick == "106") { ev!.Scp106!.State = 0; WorldState.Contained106 = false; ok = true; }
            else ok = A.Modules.Find(m => m.Number == pick)?.ForceBreach() == true;
            if (!ok) continue;
            _released.Add(pick);
            Say("In your hands the cube locks with a click you feel in your teeth. Somewhere a containment door alarm starts up.", 5);
            var pa = AnnexMesh.AssetPath($"pa090_{pick}.wav");
            string cap = $"[Intercom] \"Attention, all personnel. SCP-{pick} has been released from its containment chamber. All security personnel, respond.\"";
            void Caption() { if (GodotObject.IsInstanceValid(Root) && Root.IsInsideTree()) Root.GetTree().CreateTimer(3.0).Timeout += () => SayAll(cap, 7); }
            if (System.IO.File.Exists(pa)) ScpcbD.Core.Announcements.Play(pa, _ => Caption()); else Caption();
            if (Log) GD.Print($"[090] released SCP-{pick}");
            return;
        }
        // nothing left in a chamber the cube can open
        if (Rng.Next(2) == 0) Blackout(); else GasLeak(Player.GlobalPosition);
        if (Log) GD.Print("[090] nothing left to release: a disaster instead");
    }

    public override void Test(string arg)
    {
        var parts = arg.Split(':');
        switch (parts[0])
        {
            case "align": Locate(); Foretell(false); _eventT = 70 * (parts.Length > 1 ? float.Parse(parts[1]) : 5); break;
            case "force": Locate(); Foretell(true); _eventT = 70 * (parts.Length > 1 ? float.Parse(parts[1]) : 5); break;
            case "kind":   // straight to one kind of disaster
                Locate();
                switch (parts[1])
                {
                    case "gas": GasLeak(Player.GlobalPosition); break;
                    case "blackout": Blackout(); break;
                    default: GD.Print($"[090] breachable {string.Join(",", Breachable(9999, -1).Select(m => m.Number))} teslas {Teslas(9999, -1).Count()}"); break;
                }
                break;
            case "turns": _turnsLeft = 1; Twisted(); break;   // the next turn releases one
            case "solve": SolvedIt(); break;   // the ending, straight away
            case "ui": _turnsLeft = 99; A.Ui.Cube.Twisted = Twisted; A.Ui.Cube.Begin(() => { }); break;   // the cube view, for a look
            case "station": Player.Teleport(W(StationAt + new Vector3(0, 0.05f, -1.0f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
        }
        GD.Print($"[090] test {arg}: {Describe()}");
    }

    public override string Describe() => $"cube {(_onCradle ? "cradle" : _carried ? "carried" : "off")} align {(_eventT >= 0 ? $"{(_major ? 10 : 6)} in {_eventT / 70:0}s zone {_zone}" : $"next {(_nextAlign - _clock) / 70:0}s")} lit {_lit.Count} gas {(_gas != null ? $"{_gasLeft / 70:0}s" : "-")}";

    const string DocText = @"Item #: SCP-090

Object Class: Keter

Special Containment Procedures: SCP-090 is kept on the sensor cradle in its bunker. Its faces are imaged continuously and read by the attached computing cluster. Only staff with AXA clearance may enter the bunker or handle SCP-090. SCP-090 is NOT to be rotated by hand or by the cradle's rotor without O5 authorisation.

Description: SCP-090 is a puzzle cube of coloured segments, like a common toy. Its segments rearrange themselves without being touched. When a number of segments of one colour line up on a face, a disaster follows some time later: the more segments, the larger the event. One face (designated LOCAL) predicts events in the cube's surroundings; the others correspond to events elsewhere in the world.

Every attempt to force an alignment has been followed by an incident of the predicted size. Researchers are reminded that SCP-090 does not appear to cause events, only to foretell them - and that this distinction has so far made no practical difference.

NOTE: Removed from the cradle, SCP-090's LOCAL face reads the surroundings of whoever is carrying it, and its activity increases.";

    const string MemoText = @"MEMO - SCP-090 imaging staff

Effective immediately: NO MORE BETTING ON ALIGNMENTS.

I know about the pool. I know who won it last month and I know what it was for. Six segments on LOCAL means someone in this zone has a very bad afternoon in about two hours, and the correct response is to phone it in, not to pick a number.

Also: the guard on the FORCE ROTATION button is not a dare.

- Site Director";
}
