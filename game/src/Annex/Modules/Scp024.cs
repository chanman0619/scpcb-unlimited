using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-024 "Game Show of Death". The article: an unmovable compound hidden among identical
/// replicas, magnetically sealed blast doors, Level 4 approval to go in, only D-class sent inside.
/// Here: an anteroom of three identical STUDIO 024 doors (two are sealed decoys), a mailbox beside
/// the real one. Inside: stage lights, applause, an announcer you never see, and the choice: play
/// or leave (leave, and the door never opens for you again). The course is seeded and extremely
/// hard: a floor of tiles that drop away under you (the cracked ones go at once), a beam swept by
/// swinging hammers, a trivia podium standing on a trapdoor, and a run under a descending crusher.
/// Mid-game the rules change ("No blinking!", "Crouch only!", "Don't stop moving!"): break one and
/// the studio's guardians drag you off. Win, and you're put back outside the door with a prize:
/// good loot, a joke, or (rarely) a ticket out of the facility; a tape of your run turns up in the
/// mailbox, canned laughter and all. Lose, and the show's end card is the last thing you see.
/// One attempt per run.
/// </summary>
public sealed class Scp024 : AnnexModule
{
    public override string Number => "024";
    public override string Title => "Game Show of Death";
    public override string Zone => "EZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 14f;
    public override float Depth => 9f;   // the anteroom and the vestibules behind the doors: the studio itself is a pocket dimension
    public override Aabb? Realm => new Aabb(new Vector3(-12f, -191f, 2f), new Vector3(24f, 14f, 27f));   // measured with --annex-realms (2026-12-11)
    public override int EntranceKey => 4; // the article: Level 4 approval to enter the compound

    const float H = 4.4f, Top = 1.2f;            // the course stands 1.2 m over an electrified floor
    const float AnteH = 3.4f, End = 26f, SH = 9f; // the anteroom's height; the course's far end and the studio's height in the pocket
    /// <summary>The studio: a pocket dimension far under the anteroom (user 2026-12-11: "taking the correct door would
    /// teleport the player to a sort of pocket dimension like 106's"). Course coordinates are relative to it.</summary>
    static readonly Vector3 S = new(0, -190, 0);
    const float StudioZ = 5f, PadZ = 6.2f;
    const float TilesZ0 = 7.6f, TilesZ1 = 11.6f, BeamZ0 = 12.4f, BeamZ1 = 17.4f, QuizZ0 = 17.4f, QuizZ1 = 18.6f, ExitZ = 24.6f;
    static readonly float[] DoorX = { -4.5f, 0f, 4.5f };
    static bool Log => CmdArgs.All.Contains("--annexlog");

    enum Phase { Outside, Intro, Tiles, Beam, Quiz, Finale, Won, Lost, Barred }
    enum Rule { None, NoBlink, Crouch, Move }
    Phase _phase = Phase.Outside;
    Rule _rule = Rule.None;
    float _ruleT, _ruleGrace, _ruleBad, _phaseT, _crushY = H - 0.2f;
    int _real, _quizIdx;
    readonly Rule[] _stageRules = new Rule[2];
    DoorNode _door = null!;
    readonly List<Tile> _tiles = new();
    readonly List<(Node3D pivot, Node3D head, float amp, float w, float ph)> _hammers = new();
    Node3D _crusher = null!, _trap = null!;
    bool _tapeReady, _tapeTaken;
    readonly List<string> _record = new();
    Vector3 _lastPos;
    readonly System.Random _seeded = new(Rng.Next());   // from the map seed (Annex.BuildInGrid reseeds Rng before creating the modules): the real door is the same after a load

    sealed class Tile { public Node3D N = null!; public bool Cracked; public float T = -1; public bool Gone; public Vector3 At; }

    public override (Vector3 eye, Vector3 at) Photo => Annex.PhotoMode && System.Environment.GetEnvironmentVariable("A24STUDIO") == "1"
        ? (S + new Vector3(-3.0f, 1.2f, PadZ + 0.6f), S + new Vector3(0, 2.0f, 15f))
        : (new Vector3(-5.5f, 0, 1.2f), new Vector3(0, 1.5f, StudioZ));

    public override void Build()
    {
        var steel = AnnexKit.Mat("metal3.jpg");
        var conc = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), conc, AnnexKit.Mat("ceiling.jpg"), AnteH);
        _real = _seeded.Next(3);

        // the anteroom: three identical magnetically sealed STUDIO 024 doors; only one is real
        var holes = DoorX.Select(x => new AnnexKit.Hole(x + Width / 2 - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH)).ToArray();
        Partition(new Vector3(-Width / 2, 0, StudioZ), new Vector3(Width / 2, 0, StudioZ), AnteH, conc, holes);
        var black = AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.025f), 1f);
        for (int i = 0; i < 3; i++)
        {
            var d = Door(new Vector3(DoorX[i], 0, StudioZ), 0, locked: i != _real);
            _doors.Add(d);
            if (i == _real) _door = d;
            Kit.Plate("STUDIO 024", new Vector3(DoorX[i], 2.75f, StudioZ - 0.13f - 0.004f), 180, 0.7f, AnnexPlates.Style.Danger);
            Kit.Box(new Vector3(DoorX[i] + 1.15f, 1.5f, StudioZ - 0.14f), new Vector3(0.12f, 0.12f, 0.04f), AnnexMesh.Solid(new Color(0.8f, 0.1f, 0.08f), 0.4f, 0, 0.8f), 1f, false); // the "ON AIR" lamp
            // behind each door: a black vestibule and a curtain (the decoys' go nowhere)
            Kit.Box(new Vector3(DoorX[i], AnteH / 2, Depth - 0.06f), new Vector3(2.4f, AnteH, 0.04f), AnnexMesh.Tex("curtain024.png", 1f, 1f, 0f, new Color(0.35f, 0.35f, 0.35f)), 1f, true);
        }
        foreach (float x in new[] { -2.25f, 2.25f })
            Partition(new Vector3(x, 0, StudioZ + WallT / 2), new Vector3(x, 0, Depth), AnteH, black);
        Kit.Box(new Vector3(0, 0.005f, (StudioZ + Depth) / 2), new Vector3(Width - 0.1f, 0.006f, Depth - StudioZ - 0.2f), black, 1f, false);
        // the mailbox beside the real door
        float mx = DoorX[_real] + (_real == 2 ? -1.6f : 1.6f);
        Kit.Box(new Vector3(mx, 0.55f, StudioZ - 0.4f), new Vector3(0.08f, 1.1f, 0.08f), steel, 1f, true);
        Kit.Box(new Vector3(mx, 1.25f, StudioZ - 0.4f), new Vector3(0.3f, 0.3f, 0.45f), AnnexMesh.Solid(new Color(0.2f, 0.28f, 0.5f), 0.6f, 0.3f), 1f, true);
        Kit.Plate("MAIL", new Vector3(mx, 1.25f, StudioZ - 0.4f - 0.23f), 180, 0.2f, AnnexPlates.Style.Steel);
        Click(new Vector3(mx, 1.25f, StudioZ - 0.6f), 1.5f, Mailbox);
        Kit.Light(new Vector3(0, AnteH - 0.15f, 2.5f), new Color(1f, 0.95f, 0.85f), 0.9f, 8);
        Doc("Document SCP-024", DocText, new Vector3(-Width / 2 + 0.5f, 0.02f, 1.5f));

        BuildStudio(steel);
        BuildCourse(steel);
    }

    readonly List<DoorNode> _doors = new();

    /// <summary>The studio around the course: a black box with red curtains, raked audience bleachers of empty
    /// red seats on both sides (the applause comes from nowhere), a lighting truss with coloured cans, the
    /// marquee in a frame of bulbs, the host's podium with its microphone (nobody stands at it), two TV cameras.</summary>
    void BuildStudio(Material steel)
    {
        var black = AnnexMesh.Solid(new Color(0.13f, 0.13f, 0.15f), 0.9f);
        var curtain = AnnexMesh.Tex("curtain024.png", 1f, 1f);
        Kit.Room(S.X - 11, S.Z + 3, S.X + 11, S.Z + End + 2, S.Y, SH, AnnexMesh.Tex("stage024.png", 1f, 0.5f), black, black, null, true, 0, 2f, 4f, false);
        Kit.Box(S + new Vector3(0, SH / 2, 3.1f), new Vector3(21.8f, SH, 0.1f), curtain, 1f, false);
        Kit.Box(S + new Vector3(0, SH / 2, End + 1.9f), new Vector3(21.8f, SH, 0.1f), curtain, 1f, false);
        // the bleachers: four raked rows each side
        var seats = AnnexMesh.Tex("seats024.png", 1f, 0.9f);
        foreach (int sx in new[] { -1, 1 })
            for (int row = 0; row < 4; row++)
            {
                float x = sx * (6.6f + row * 1.0f), y = 0.5f + row * 0.5f;
                Kit.Box(S + new Vector3(x, y / 2, 15.5f), new Vector3(1.0f, y, 20f), black, 1f, true);
                Kit.Box(S + new Vector3(x - sx * 0.05f, y + 0.22f, 15.5f), new Vector3(0.5f, 0.12f, 19.6f), AnnexMesh.Solid(new Color(0.45f, 0.08f, 0.1f), 0.9f), 1f, false);
                Kit.Box(S + new Vector3(x + sx * 0.25f, y + 0.55f, 15.5f), new Vector3(0.08f, 0.6f, 19.6f), seats, 1f, false, null, 0);
            }
        // the truss over the stage and its lights
        var truss = AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.58f), 0.5f);
        foreach (float x in new[] { -4.5f, 4.5f }) Kit.Box(S + new Vector3(x, 7.2f, 15.5f), new Vector3(0.3f, 0.3f, 21f), truss, 1f, false);
        foreach (float z in new[] { 5.5f, 15.5f, 25.5f }) Kit.Box(S + new Vector3(0, 7.2f, z), new Vector3(9.3f, 0.3f, 0.3f), truss, 1f, false);
        var colors = new[] { new Color(1f, 0.3f, 0.5f), new Color(0.3f, 0.6f, 1f), new Color(1f, 0.85f, 0.3f) };
        for (int i = 0; i < 8; i++)
        {
            var at = S + new Vector3(i % 2 == 0 ? -4.5f : 4.5f, 6.8f, 7 + (i / 2) * 5.5f);
            AnnexMesh.Cyl(Root, at, 0.18f, 0.4f, black, new Vector3(0, 0, at.X < 0 ? -40 : 40), 12);
            Kit.Light(at + new Vector3(at.X < 0 ? 1 : -1, -1.0f, 0), colors[i % 3], 2.6f, 15, false, false);
        }
        foreach (var z in new[] { 6f, 11f, 16f, 21f, 26f }) Kit.Light(S + new Vector3(0, SH - 1.5f, z), new Color(1f, 0.95f, 0.88f), 2.0f, 13, false, false);
        foreach (int sx in new[] { -1, 1 }) foreach (var z in new[] { 9f, 21f }) Kit.Light(S + new Vector3(sx * 7.5f, 5.5f, z), new Color(1f, 0.85f, 0.8f), 1.4f, 12, false, false);   // the house, dim
        // the marquee over the exit, framed in bulbs
        Kit.Box(S + new Vector3(0, 5.6f, End + 1.7f), new Vector3(8.6f, 1.6f, 0.1f), AnnexMesh.Solid(new Color(0.12f, 0.03f, 0.05f), 0.8f), 1f, false);
        Kit.Sign("GAME SHOW OF DEATH", S + new Vector3(0, 5.6f, End + 1.62f), 180, 0.012f, new Color(1f, 0.82f, 0.25f));
        var bulb = AnnexMesh.Solid(new Color(1f, 0.9f, 0.6f), 0.4f, 0, 1.4f);
        for (int k = 0; k <= 28; k++)
        {
            float x = -4.2f + k * 0.3f;
            AnnexMesh.Ball(Root, S + new Vector3(x, 6.35f, End + 1.62f), 0.045f, bulb);
            AnnexMesh.Ball(Root, S + new Vector3(x, 4.85f, End + 1.62f), 0.045f, bulb);
        }
        // the host's podium by the start, a microphone and nobody
        var host = S + new Vector3(-4.6f, Top, PadZ + 0.6f);
        Kit.Box(host + new Vector3(0, 0.55f, 0), new Vector3(0.9f, 1.1f, 0.6f), AnnexMesh.Solid(new Color(0.75f, 0.55f, 0.15f), 0.5f), 1f, true);
        Kit.Box(host + new Vector3(0, 0.55f, -0.31f), new Vector3(0.7f, 0.5f, 0.02f), AnnexMesh.Solid(new Color(0.85f, 0.1f, 0.3f), 0.5f, 0, 0.4f), 1f, false);
        AnnexMesh.Cyl(Root, host + new Vector3(0, 1.25f, 0.1f), 0.008f, 0.3f, steel, new Vector3(-20, 0, 0), 8);
        AnnexMesh.Ball(Root, host + new Vector3(0, 1.4f, 0.05f), 0.03f, black, new Vector3(1, 1.4f, 1));
        // two studio cameras on pedestals, watching the course
        foreach (var (x, z, yaw) in new[] { (-3.2f, 12f, 70f), (3.4f, 19f, -110f) })
        {
            var cam = new Node3D { Position = S + new Vector3(x, 0, z), RotationDegrees = new Vector3(0, yaw, 0) };
            Root.AddChild(cam);
            AnnexMesh.Cyl(cam, new Vector3(0, 0.75f, 0), 0.06f, 1.5f, steel, null, 10);
            AnnexMesh.Cyl(cam, new Vector3(0, 0.05f, 0), 0.4f, 0.1f, black, null, 16);
            AnnexMesh.Box(cam, new Vector3(0, 1.65f, 0), new Vector3(0.35f, 0.35f, 0.6f), AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f), 0.6f));
            AnnexMesh.Cyl(cam, new Vector3(0, 1.65f, -0.4f), 0.11f, 0.25f, black, new Vector3(90, 0, 0), 14);
            AnnexMesh.Box(cam, new Vector3(0, 1.9f, 0.05f), new Vector3(0.06f, 0.06f, 0.06f), AnnexMesh.Solid(new Color(1f, 0.1f, 0.1f), 0.4f, 0, 1f)); // tally light
        }
    }

    void BuildCourse(Material steel)
    {
        var deck = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.14f), 0.6f, 0.3f);
        var stripe = AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.15f), 0.6f);
        // the electrified floor: dark, faintly blue, humming
        Kit.Box(S + new Vector3(0, 0.02f, (TilesZ0 + End) / 2), new Vector3(9f, 0.02f, End - TilesZ0 - 0.4f), AnnexMesh.Solid(new Color(0.05f, 0.07f, 0.12f), 0.3f, 0.6f, 0.15f), 1f, false);
        // the start pad, the landing, the quiz podium, the finale run
        Pad(PadZ - 2.6f, TilesZ0, -3.2f, 3.2f, deck);
        Pad(TilesZ1 + 0.05f, BeamZ0, -1.5f, 1.5f, deck);
        Pad(QuizZ1, End, -1.3f, 1.3f, deck);
        Kit.Box(S + new Vector3(0, Top + 0.006f, TilesZ0 - 0.1f), new Vector3(6.3f, 0.006f, 0.1f), stripe, 1f, false);
        // stage 1: 4 x 4 bright game-show tiles; the cracked ones a paler shade of their colour
        var tileCols = new[] { new Color(0.85f, 0.2f, 0.5f), new Color(0.2f, 0.65f, 0.85f), new Color(0.9f, 0.75f, 0.15f), new Color(0.3f, 0.8f, 0.35f) };
        // as hard as it can be and still be crossable (user 2026-12-11): one solid path, wandering, and nearly every
        // other tile cracked
        var safe = new int[4]; int sc = _seeded.Next(4);
        for (int r = 0; r < 4; r++) { safe[r] = sc; sc = Mathf.Clamp(sc + _seeded.Next(3) - 1, 0, 3); }
        for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++)
            {
                bool cracked = c != safe[r] && _seeded.Next(100) < 85;
                var col = tileCols[(r + c) % 4];
                if (cracked) col = col.Lerp(new Color(0.85f, 0.85f, 0.8f), 0.35f);
                var at = new Vector3(-1.5f + c, Top - 0.06f, TilesZ0 + 0.5f + r);
                var n = Kit.Box(S + at, new Vector3(0.94f, 0.12f, 0.94f), AnnexMesh.Solid(col, 0.5f, 0f, 0.25f), 1f, true);
                _tiles.Add(new Tile { N = n, Cracked = cracked, At = at });
            }
        // stage 2: the beam, three striped hammers on chrome arms
        Kit.Box(S + new Vector3(0, Top - 0.1f, (BeamZ0 + BeamZ1) / 2), new Vector3(0.38f, 0.2f, BeamZ1 - BeamZ0), stripe, 1f, true);
        foreach (var z in new[] { 13.1f, 13.95f, 14.8f, 15.65f, 16.5f })
        {
            var pivot = new Node3D { Position = S + new Vector3(0, H - 0.3f, z) };
            Root.AddChild(pivot);
            AnnexMesh.Cyl(pivot, new Vector3(0, -0.9f, 0), 0.04f, 1.8f, AnnexMesh.Solid(new Color(0.7f, 0.7f, 0.72f), 0.35f), null, 8);
            AnnexMesh.Cyl(pivot, Vector3.Zero, 0.12f, 0.3f, deck, new Vector3(90, 0, 0), 12);
            var head = new Node3D { Position = new Vector3(0, -2.15f, 0) };
            pivot.AddChild(head);
            AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.9f, 0.9f, 0.5f), 0.12f), AnnexMesh.Tex("stripes024.png", 1f, 0.6f), head);
            _hammers.Add((pivot, head, Mathf.DegToRad(60), Mathf.Tau / Rnd(1.5f, 2.0f), Rnd(0, Mathf.Tau)));
        }
        // stage 3: the podium on its trapdoor, a buzzer and a light-up score panel
        _trap = Kit.Box(S + new Vector3(0, Top - 0.06f, (QuizZ0 + QuizZ1) / 2), new Vector3(1.2f, 0.12f, QuizZ1 - QuizZ0 - 0.04f), stripe, 1f, true);
        Kit.Box(S + new Vector3(0, Top + 0.5f, QuizZ1 - 0.15f), new Vector3(0.7f, 1.0f, 0.2f), AnnexMesh.Solid(new Color(0.2f, 0.3f, 0.7f), 0.5f, 0.2f), 1f, true);
        Kit.Box(S + new Vector3(0, Top + 1.0f, QuizZ1 - 0.2f), new Vector3(0.78f, 0.05f, 0.3f), AnnexMesh.Solid(new Color(0.8f, 0.6f, 0.15f), 0.4f), 1f, false);
        AnnexMesh.Cyl(Root, S + new Vector3(0, Top + 1.05f, QuizZ1 - 0.22f), 0.07f, 0.05f, AnnexMesh.Solid(new Color(0.9f, 0.1f, 0.1f), 0.4f, 0, 0.5f), null, 16);
        // stage 4: the crusher over the run, the exit gate at the end in its own ring of bulbs
        _crusher = Kit.Box(S + new Vector3(0, _crushY, (QuizZ1 + End) / 2), new Vector3(2.6f, 0.3f, End - QuizZ1), AnnexMesh.Tex("stripes024.png", 2f, 0.6f), 1f, false);
        // so you can see it coming (user 2026-12-11: "the crusher was not visible"): a row of red bulbs along each
        // edge of its underside and a red light hung under it
        var red = AnnexMesh.Solid(new Color(1f, 0.15f, 0.1f), 0.4f, 0, 2.5f);
        for (float z = -(End - QuizZ1) / 2 + 0.3f; z < (End - QuizZ1) / 2; z += 0.6f)
            foreach (float x in new[] { -1.2f, 1.2f }) AnnexMesh.Ball(_crusher, new Vector3(x, -0.16f, z), 0.05f, red);
        _crushLight = new OmniLight3D { Position = new Vector3(0, -0.5f, 0), LightColor = new Color(1f, 0.2f, 0.12f), LightEnergy = 1.6f, OmniRange = 5f };
        _crusher.AddChild(_crushLight);
        Kit.Box(S + new Vector3(0, Top + 1.2f, End - 0.05f), new Vector3(1.6f, 2.4f, 0.06f), AnnexMesh.Solid(new Color(0.15f, 0.6f, 0.25f), 0.5f, 0.2f, 0.4f), 1f, false);
        var bulb = AnnexMesh.Solid(new Color(0.6f, 1f, 0.6f), 0.4f, 0, 1.4f);
        for (int k = 0; k < 9; k++)
        {
            AnnexMesh.Ball(Root, S + new Vector3(-0.9f, Top + 0.1f + k * 0.3f, End - 0.1f), 0.04f, bulb);
            AnnexMesh.Ball(Root, S + new Vector3(0.9f, Top + 0.1f + k * 0.3f, End - 0.1f), 0.04f, bulb);
        }
        Kit.Sign("EXIT", S + new Vector3(0, Top + 2.6f, End - 0.09f), 180, 0.008f, new Color(0.4f, 1f, 0.5f));
    }

    void Pad(float z0, float z1, float x0, float x1, Material m) =>
        Kit.Box(S + new Vector3((x0 + x1) / 2, Top / 2, (z0 + z1) / 2), new Vector3(x1 - x0, Top, z1 - z0), m, 1f, true);

    // ---------------------------------------------------------------- the show

    void Host(string text, float secs = 4) { Say("ANNOUNCER: " + text, secs); Sound(AnnexMesh.AssetPath("ding024.wav"), new Vector3(0, 3, 10), 30, 0.6f); }
    void Applause() => Sound(AnnexMesh.AssetPath("applause024.wav"), new Vector3(0, 3, 10), 40, 0.8f);

    public override void Tick(float ft)
    {
        var p = PlayerLocal - S;   // the player in course coordinates (the studio pocket)
        // the decoys stay magnetically sealed, whatever opened them (--annex-opendoors, a remote door control)
        for (int i = 0; i < _doors.Count; i++) if (i != _real && (_doors[i].Open || !_doors[i].Locked)) { _doors[i].Open = false; _doors[i].Locked = true; }
        float moved = new Vector2(Player.GlobalPosition.X - _lastPos.X, Player.GlobalPosition.Z - _lastPos.Z).Length();
        _lastPos = Player.GlobalPosition;
        _phaseT += ft;
        ThemeTick();
        GrabTick(ft);
        if (_forceWalk) Player.ForceMove = 1;
        var a = PlayerLocal;
        if (_phase == Phase.Outside && PlayerInside && a.Y > -5 && a.Z > StudioZ + 0.6f && Mathf.Abs(a.X - DoorX[_real]) < 1.2f && !Annex.PhotoMode) Enter();
        if (_phase is Phase.Tiles or Phase.Beam or Phase.Quiz or Phase.Finale)
        {
            if (p.Y < 0.85f) { Lose(_phase == Phase.Quiz ? "The trapdoor opened." : "Fell to the stage floor (electrified)."); return; }
            RuleTick(ft, moved);
            if (_phase is Phase.Outside or Phase.Lost) return;
        }
        ShoveTick(ft);
        HammerTick(p);
        switch (_phase)
        {
            case Phase.Tiles:
                TileTick(ft, p);
                if (_phaseT > 70 * 1.0f && _rule == Rule.None && _stageRules[0] != Rule.None) { SetRule(_stageRules[0]); _stageRules[0] = Rule.None; }
                if (p.Z > TilesZ1 + 0.2f) Next(Phase.Beam, "Lovely footwork! Now - mind your head!");
                break;
            case Phase.Beam:
                if (_phaseT > 70 * 0.8f && _rule == Rule.None && _stageRules[1] != Rule.None) { SetRule(_stageRules[1]); _stageRules[1] = Rule.None; }
                if (p.Z > QuizZ0 + 0.3f) { Next(Phase.Quiz, "Step up to the podium! It's... TRIVIA TIME!"); _quizIdx = 0; Ask(); }
                break;
            case Phase.Finale:
                // the crusher comes down over ten seconds; reach the exit before it reaches you
                float t = Mathf.Clamp(_phaseT / (70 * 5.5f), 0, 1);   // a walk is caught short of the gate: only a sprint makes it
                _crushY = Mathf.Lerp(H - 0.2f, Top + 0.4f, t);
                _crusher.Position = _crusher.Position with { Y = S.Y + _crushY };   // (it's in the studio, 190 m down: it was flying off above the wing)
                if (_crushLight != null) _crushLight.LightEnergy = 1.4f + 0.8f * Mathf.Sin(_phaseT * 0.5f);
                if ((_klaxonT -= ft) <= 0) { _klaxonT = 70 * 0.9f; Sound(AnnexMesh.AssetPath("buzzer024.wav"), new Vector3(0, Top + 1, (QuizZ1 + ExitZ) / 2), 25, 0.5f); }
                float eyeY = (Root.GetViewport()?.GetCamera3D() is { } cam ? L(cam.GlobalPosition).Y - S.Y : p.Y + 1.1f) + 0.12f;   // the top of your head
                if (p.Z > QuizZ1 && _crushY - 0.15f < eyeY) { if (Log) GD.Print($"[024] flattened at z {p.Z:0.0} of {ExitZ}, {_phaseT / 70:0.0}s"); Lose("Flattened by the finale."); return; }
                if (p.Z > ExitZ) Win();
                break;
        }
    }

    /// <summary>Through the real door: the anteroom falls away (106's pocket dimension does the same) and you're on
    /// the start pad of a studio that can't be where it is.</summary>
    void Enter()
    {
        // a studio's swish and "ta-da", not 106's pocket dimension (user 2026-12-11)
        Sfx.Play2D(Root, AnnexMesh.AssetPath("enter024.wav"), 0.8f);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 2);
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 300);
        Player.EndFall(W(S + new Vector3(0, Top, PadZ - 1.4f)));
        Player.Teleport(W(S + new Vector3(0, Top + 0.05f, PadZ - 1.4f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
        _door.Open = false;
        if (Log) GD.Print("[024] into the studio");
        Intro();
    }

    void BackOutside()
    {
        Sfx.Play2D(Root, AnnexMesh.AssetPath("enter024.wav"), 0.5f);
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 200);
        Player.Teleport(W(new Vector3(DoorX[_real], 0, StudioZ - 1.4f)), Mathf.DegToRad(RootYawDeg));
    }

    AudioStreamPlayer? _theme;
    /// <summary>The show's theme plays the whole time you're in the studio (user 2026-12-11), under the announcer.</summary>
    void ThemeTick()
    {
        bool on = _phase is Phase.Intro or Phase.Tiles or Phase.Beam or Phase.Quiz or Phase.Finale;
        if (on && _theme == null && Sfx.Get(AnnexMesh.AssetPath("theme024.wav")) is AudioStreamWav w)
        {
            w = (AudioStreamWav)w.Duplicate();
            w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopBegin = 0; w.LoopEnd = (int)(w.GetLength() * w.MixRate);
            _theme = new AudioStreamPlayer { Stream = w, VolumeDb = -9, Autoplay = true };
            Root.AddChild(_theme);
        }
        if (!on && _theme != null) { _theme.QueueFree(); _theme = null; }
    }

    void Intro()
    {
        _phase = Phase.Intro;
        Applause();
        Sound(AnnexMesh.AssetPath("fanfare024.wav"), new Vector3(0, 3, 10), 40, 0.7f);
        A.Ui.ShowDialog("", "The lights come up all at once. Applause from nowhere. A warm, amplified voice:\n\nANNOUNCER: \"Welcome, welcome, WELCOME to the only show in the building! Tonight's contestant: a lucky, lucky Class-D! Four rounds stand between you and our fabulous prizes. One rule: you follow the rules. Will you PLAY - or will you LEAVE?\"",
            new[] { "Play", "Leave" }, Choose);
        Player.Playable = false;   // you stand on the pad until you answer (user 2026-12-11)
    }

    void Choose(int i)
    {
        Player.Playable = true;
        if (i != 0)
        {
            _phase = Phase.Barred;
            BackOutside();
            _door.Open = false; _door.Locked = true;
            Say("ANNOUNCER: \"Aww. Maybe next time!\" - but there won't be a next time. The door seals behind you with a magnetic thunk.", 6);
            return;
        }
        // seed the rules: the first two stages get one each, the finale always says don't stop
        // (user 2026-12-11: crouch-only made the course impossible) no blinking, and don't stop moving
        var rs = new[] { Rule.NoBlink, Rule.Move }.OrderBy(_ => _seeded.Next()).ToArray();
        _stageRules[0] = rs[0]; _stageRules[1] = rs[1];
        _door.Open = false; _door.Locked = true;
        Player.Teleport(W(S + new Vector3(0, Top, PadZ + 0.6f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi);
        Next(Phase.Tiles, "Round one: THE FLOOR IS LEAVING! Don't dawdle - and watch out for the cracked ones!");
        _record.Add("Contestant chose to PLAY.");
        if (Log) GD.Print($"[024] play: real door {_real}, rules {rs[0]}, {rs[1]}, cracked {_tiles.Count(t => t.Cracked)}");
    }

    void Next(Phase ph, string line)
    {
        if (_phase is Phase.Tiles or Phase.Beam or Phase.Quiz && ph != _phase) { _record.Add($"Cleared {_phase} in {_phaseT / 70:0.0}s."); Applause(); }
        _phase = ph; _phaseT = 0; _rule = Rule.None;
        Host(line, 5);
    }

    void SetRule(Rule r)
    {
        _rule = r; _ruleT = 0; _ruleGrace = 70 * 0.8f; _ruleBad = 0;
        Sound(AnnexMesh.AssetPath("buzzer024.wav"), new Vector3(0, 3, 10), 40, 0.7f);
        if (r == Rule.NoBlink) Player.BlinkTimer = Mathf.Max(Player.BlinkTimer, Player.BlinkFreq); // fair: a full eye's worth of time
        Say("ANNOUNCER: \"RULE CHANGE! " + (r switch { Rule.NoBlink => "NO BLINKING!", Rule.Crouch => "CROUCH ONLY!", _ => "DON'T STOP MOVING!" }) + "\"", 4);
        _record.Add($"Rule change: {r}.");
        if (Log) GD.Print($"[024] rule {r}");
    }

    void RuleTick(float ft, float moved)
    {
        if (_rule == Rule.None) return;
        _ruleT += ft;
        if (_rule == Rule.NoBlink && _ruleT > 70 * 9) { _rule = Rule.None; Say("ANNOUNCER: \"And... you may blink!\"", 3); return; }
        if ((_ruleGrace -= ft) > 0) return;
        bool bad = _rule switch
        {
            Rule.NoBlink => Player.BlinkTimer is >= -16 and <= -6,
            Rule.Crouch => !Player.Crouch,
            _ => moved < 0.004f * ft,
        };
        _ruleBad = bad ? _ruleBad + ft : 0;
        if (_ruleBad > (_rule == Rule.NoBlink ? 0 : 70 * 0.5f)) Lose("Broke the rule: " + (_rule switch { Rule.NoBlink => "NO BLINKING!", Rule.Crouch => "CROUCH ONLY!", _ => "DON'T STOP MOVING!" }), true);
    }

    void TileTick(float ft, Vector3 p)
    {
        foreach (var t in _tiles)
        {
            if (t.Gone) continue;
            bool on = Mathf.Abs(p.X - t.At.X) < 0.5f && Mathf.Abs(p.Z - t.At.Z) < 0.5f && p.Y > Top - 0.3f;
            if (on && t.T < 0) { t.T = t.Cracked ? 70 * 0.22f : 70 * 0.9f; Sound("SFX\\General\\Crunch.ogg", t.At, 8, 0.3f); }
            if (t.T >= 0 && (t.T -= ft) <= 0) { t.Gone = true; t.N.QueueFree(); }
        }
    }

    void HammerTick(Vector3 p)
    {
        float time = Time.GetTicksMsec() / 1000f;
        foreach (var h in _hammers)
        {
            float a = h.amp * Mathf.Sin(h.w * time + h.ph);
            h.pivot.Rotation = new Vector3(0, 0, a);
            if (_phase != Phase.Beam && _phase != Phase.Tiles) continue;
            var hp = L(h.head.GlobalPosition) - S;
            float headTop = p.Y + (Player.Crouch ? 1.0f : 1.7f);
            if (_shoveT <= 0 && Mathf.Abs(p.X) < 0.5f && Mathf.Abs(hp.X - p.X) < 0.6f && Mathf.Abs(hp.Z - p.Z) < 0.45f && hp.Y - 0.45f < headTop && hp.Y + 0.45f > p.Y)
            {
                // the hammer doesn't kill: it knocks you the way it's swinging, off the beam - the electrified
                // floor below does that (user 2026-12-11)
                float side = Mathf.Sign(Mathf.Cos(h.w * time + h.ph)); if (side == 0) side = 1;
                var dir = (h.pivot.GetParent<Node3D>().GlobalBasis * new Vector3(side, 0, 0)) with { Y = 0 };
                _shoveFrom = Player.GlobalPosition; _shoveTo = _shoveFrom + dir.Normalized() * 1.6f; _shoveT = 0.001f;
                Sound("SFX\\General\\BodyFall.ogg", L(Player.GlobalPosition), 10, 1f);
                Player.CameraShake = Mathf.Max(Player.CameraShake, 12);
                Player.Injuries += 0.2f;
                _record.Add("Hit by a hammer.");
                if (Log) GD.Print($"[024] hammer: knocked {(side > 0 ? "+x" : "-x")} from {p}");
            }
        }
    }

    bool _forceWalk;
    OmniLight3D? _crushLight;
    float _klaxonT;
    float _shoveT; Vector3 _shoveFrom, _shoveTo;
    const float ShoveLen = 70 * 0.4f;
    /// <summary>Knocked sideways through the air by a hammer, then let go: gravity does the rest.</summary>
    void ShoveTick(float ft)
    {
        if (_shoveT <= 0) return;
        _shoveT += ft;
        float k = Mathf.Min(1, _shoveT / ShoveLen);
        Player.Playable = false;
        Player.GlobalPosition = _shoveFrom.Lerp(_shoveTo, Mathf.Sin(k * Mathf.Pi / 2)) + Vector3.Up * (0.25f * Mathf.Sin(Mathf.Pi * k));
        if (k >= 1) { _shoveT = 0; if (Player.KillTimer >= 0) Player.Playable = true; if (Log) GD.Print($"[024] shoved to {PlayerLocal - S}"); }
    }

    // ---------------------------------------------------------------- the quiz

    static readonly (string q, string[] a)[] Quiz =
    {
        ("Which SCP must never leave your line of sight?", new[] { "SCP-173", "SCP-106", "SCP-049" }),
        ("SCP-096 becomes violent when you...", new[] { "see its face", "touch it", "speak to it" }),
        ("SCP-049 believes it is curing...", new[] { "the Pestilence", "the Rot", "the Fever" }),
        ("SCP-106 is often called...", new[] { "the Old Man", "the Shy Guy", "the Doctor" }),
        ("What is the Foundation's motto?", new[] { "Secure. Contain. Protect.", "Seek. Find. Destroy.", "Watch. Wait. Win." }),
        ("SCP-914's dial runs from Rough to...", new[] { "Very Fine", "Superb", "Perfect" }),
        ("SCP-714 is a...", new[] { "jade ring", "silver key", "gold watch" }),
        ("SCP-500 will...", new[] { "cure any disease", "make you invisible", "open any door" }),
        ("Your designation, contestant?", new[] { "D-9341", "D-9314", "D-3491" }),
    };
    List<int> _asked = new();

    void Ask()
    {
        int qi;
        do qi = _seeded.Next(Quiz.Length); while (_asked.Contains(qi));
        _asked.Add(qi);
        var (q, ans) = Quiz[qi];
        var order = new[] { 0, 1, 2 }.OrderBy(_ => _seeded.Next()).ToArray();
        A.Ui.ShowDialog("", $"ANNOUNCER: \"Question {_quizIdx + 1} of 5! {q}\"", order.Select(i => ans[i]).ToArray(), pick =>
        {
            if (_phase != Phase.Quiz) return;
            if (order[pick] != 0) { _trap.QueueFree(); Sound(AnnexMesh.AssetPath("buzzer024.wav"), new Vector3(0, 2, QuizZ0), 30); _record.Add($"Q{_quizIdx + 1}: wrong."); Say("ANNOUNCER: \"Ohhh, I'm SO sorry!\" The podium floor drops away.", 4); return; }
            Sound(AnnexMesh.AssetPath("ding024.wav"), new Vector3(0, 2, QuizZ0), 30);
            _record.Add($"Q{_quizIdx + 1}: right.");
            if (++_quizIdx < 5) Ask();
            else { Next(Phase.Finale, "THREE FOR THREE! The grand finale - run for the exit, and DON'T STOP MOVING!"); SetRule(Rule.Move); }
        });
    }

    // ---------------------------------------------------------------- endings

    void Win()
    {
        _phase = Phase.Won; _rule = Rule.None;
        _record.Add($"WON in the finale with {_crushY - Top - 0.4f:0.0} m to spare.");
        Sound(AnnexMesh.AssetPath("fanfare024.wav"), new Vector3(0, 3, 20), 40, 0.8f);
        Applause();
        // the only prize is the way out (user 2026-12-11): win, and you're gone - a new escape ending
        _record.Add("PRIZE: THE GRAND PRIZE.");
        Say("ANNOUNCER: \"WE HAVE A WINNER! And our winner goes home TONIGHT!\" The world turns over...", 6);
        WorldState.EndingNotes.Add("SCP-024's grand prize: you woke up on a bus bench 40 km from the site, in a sequinned jacket, holding a novelty cheque for $0. Nobody came looking.");
        WorldState.SelectedEnding = "SCP-024";
        if (Log) GD.Print("[024] won: escaped");
        Player.Kill("");
    }

    void Lose(string why, bool guardians = false)
    {
        _phase = Phase.Lost;
        _record.Add("LOST: " + why);
        if (Log) GD.Print("[024] lost: " + why);
        Sound(AnnexMesh.AssetPath("laugh024.wav"), new Vector3(0, 3, 10), 40, 0.8f);
        if (guardians) { StartGrab(why); return; }
        Player.KillAs(DeathKind.Vanish, null, "THANKS FOR PLAYING!\n\nTonight's contestant, D-9341, did not win. " + why + "\n\nSCP-024 \"Game Show of Death\" will return after these messages. The contestant will not.");
    }

    // ---------------------------------------------------------------- the stage golems

    readonly List<(Node3D body, Node3D armL, Node3D armR, Vector3 side)> _golems = new();
    float _grabT = -1;
    string _grabWhy = "";
    Vector3 _grabFrom;

    /// <summary>Broke a rule (user 2026-12-11): two stage golems rise up through the deck either side of you,
    /// take you by the arms, lift you and drag you down under the stage.</summary>
    void StartGrab(string why)
    {
        _grabWhy = why; _grabT = 0; _grabFrom = Player.GlobalPosition; _phase = Phase.Lost;
        Player.Playable = false;
        _rule = Rule.None;
        var skin = AnnexMesh.Solid(new Color(0.07f, 0.07f, 0.08f), 0.85f);
        var trim = AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.15f), 0.5f);
        var eye = AnnexMesh.Solid(new Color(1f, 0.15f, 0.1f), 0.4f, 0, 2f);
        var feet = _grabFrom - Vector3.Up * 0.6f;
        var right = Player.GlobalBasis.X with { Y = 0 };
        if (right.LengthSquared() < 1e-4f) right = Vector3.Right;
        right = right.Normalized();
        var ahead = right.Cross(Vector3.Up).Normalized() * -1;   // where you're looking: they come up in front, to either side
        foreach (float sd in new[] { -1f, 1f })
        {
            var g = new Node3D { Name = "Golem024" };
            Root.AddChild(g);
            var side = right * sd * 0.85f + ahead * 1.0f;
            g.GlobalPosition = feet + side - Vector3.Up * 2.4f;
            // a faceless figure in stage black: a slab body banded in the show's gold, one red tally-light eye
            AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.62f, 1.05f, 0.36f), 0.12f), skin, g, new Vector3(0, 1.35f, 0));
            AnnexMesh.Inst(AnnexMeshX.RoundBox(new Vector3(0.5f, 0.55f, 0.32f), 0.1f), skin, g, new Vector3(0, 0.62f, 0));
            AnnexMesh.Box(g, new Vector3(0, 1.62f, 0), new Vector3(0.64f, 0.05f, 0.38f), trim);
            AnnexMesh.Box(g, new Vector3(0, 0.95f, 0), new Vector3(0.52f, 0.05f, 0.34f), trim);
            AnnexMesh.Ball(g, new Vector3(0, 2.05f, 0), 0.2f, skin, new Vector3(1, 1.15f, 1));
            AnnexMesh.Ball(g, new Vector3(0, 2.08f, -0.18f), 0.035f, eye);
            foreach (float lx in new[] { -0.14f, 0.14f }) AnnexMesh.Cyl(g, new Vector3(lx, 0.2f, 0), 0.09f, 0.45f, skin, null, 10);
            Node3D Arm(float x)
            {
                var sh = new Node3D { Position = new Vector3(x, 1.78f, 0) };
                g.AddChild(sh);
                AnnexMesh.Cyl(sh, new Vector3(0, -0.42f, 0), 0.075f, 0.85f, skin, null, 10);
                AnnexMesh.Ball(sh, new Vector3(0, -0.9f, 0), 0.1f, skin);
                return sh;
            }
            var aL = Arm(-0.4f); var aR = Arm(0.4f);
            g.AddChild(new OmniLight3D { Position = new Vector3(0, 2.0f, -0.5f), LightColor = new Color(1f, 0.25f, 0.15f), LightEnergy = 0.5f, OmniRange = 2.0f });   // the tally eye lights them
            _golems.Add((g, aL, aR, side));
        }
        Sound("SFX\\Door\\BigDoorOpen1.ogg", L(feet), 20, 0.8f);
        Sound(AnnexMesh.AssetPath("buzzer024.wav"), new Vector3(0, 3, 10), 40, 0.8f);
        Say("ANNOUNCER: \"Oh dear, oh dear. You know the rules!\" The deck splits open either side of you.", 4);
        if (Log) GD.Print("[024] the golems rise: " + why);
    }

    void GrabTick(float ft)
    {
        if (_grabT < 0) return;
        _grabT += ft;
        float t = _grabT / 70f;
        var feet = _grabFrom - Vector3.Up * 0.6f;
        float rise = Mathf.SmoothStep(0, 1, Mathf.Clamp(t / 0.9f, 0, 1));        // up through the deck
        float reach = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 0.9f) / 0.5f, 0, 1));   // arms out to you
        float lift = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 1.4f) / 0.5f, 0, 1));    // off your feet
        float sink = Mathf.SmoothStep(0, 1, Mathf.Clamp((t - 2.1f) / 1.1f, 0, 1));    // down under the stage
        foreach (var (g, aL, aR, side) in _golems)
        {
            if (!GodotObject.IsInstanceValid(g)) continue;
            // stand close in at your sides, a little behind: shoulders at your arms
            g.GlobalPosition = feet + side * Mathf.Lerp(1.5f, 0.75f, reach) - Vector3.Up * (2.4f * (1 - rise) + 2.6f * sink) + Vector3.Up * 0.3f * lift;
            var look = feet with { Y = g.GlobalPosition.Y };
            if (look.DistanceTo(g.GlobalPosition) > 0.05f) g.LookAt(look, Vector3.Up);
            float arm = Mathf.Lerp(0.1f, 1.25f, reach) - 0.25f * lift;
            aL.Rotation = new Vector3(arm, 0, 0); aR.Rotation = new Vector3(arm, 0, 0);
        }
        if (t > 1.4f)
        {
            Player.GlobalPosition = _grabFrom + Vector3.Up * (0.35f * lift - 2.6f * sink);
            Player.CameraShake = Mathf.Max(Player.CameraShake, 3 + 6 * sink);
        }
        if (t > 2.4f) A.Ui.Fade = Mathf.Max(A.Ui.Fade, Mathf.Clamp((t - 2.4f) / 0.8f, 0, 1));
        if (t > 3.3f)
        {
            _grabT = -1;
            foreach (var g in _golems) if (GodotObject.IsInstanceValid(g.body)) g.body.QueueFree();
            _golems.Clear();
            Player.KillAs(DeathKind.Sink, null, "THANKS FOR PLAYING!\n\nTonight's contestant, D-9341, broke the rules. " + _grabWhy + "\n\nThe stage crew took the contestant below. SCP-024 \"Game Show of Death\" will return after these messages. The contestant will not.");
        }
    }

    void Mailbox()
    {
        if (!_tapeReady || _tapeTaken) { Say(_tapeReady ? "The mailbox is empty." : "An ordinary mailbox, bolted beside the studio door. It's empty.", 3); return; }
        _tapeTaken = true;
        var it = Item("Videotape: STUDIO 024", "tape024", L(Player.GlobalPosition) + Vector3.Up * 0.5f);
        Inv.PickItem(it);
        Say("There's a videotape in the mailbox. The label says STUDIO 024 in a cheerful hand.", 4);
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "tape024") return false;
        Inv.SelectedItem = null;
        Sfx.Play2D(Root, AnnexMesh.AssetPath("laugh024.wav"), 0.7f);
        A.Ui.ShowDocument("STUDIO 024 - Contestant Tape", "The label lists your run, in the announcer's hand:\n\n" + string.Join("\n", _record) + "\n\n(canned laughter)");
        return true;
    }

    public override string Describe() => $"{_phase} t {_phaseT / 70:0.0}s rule {_rule} real door {_real} quiz {_quizIdx} crush {_crushY:0.0}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "enter": if (_phase == Phase.Outside) Enter(); break;
            case "play": if (_phase == Phase.Outside) { _phase = Phase.Intro; Choose(0); } break;
            case "hammer": { _phase = Phase.Beam; _phaseT = 0; var hz = L(_hammers[0].pivot.GlobalPosition) - S; Player.Teleport(W(S + new Vector3(0, Top, hz.Z)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break; }
            case "beam": Player.Teleport(W(S + new Vector3(0, Top, BeamZ0 - 0.4f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
            case "quiz": Player.Teleport(W(S + new Vector3(0, Top, QuizZ0 + 0.5f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); break;
            case "grab": if (_phase == Phase.Outside) { _phase = Phase.Intro; Choose(0); } StartGrab("Broke the rule: DON'T STOP MOVING."); break;
            case "finalewalk": _forceWalk = true; goto case "finale";
            case "finale": _phase = Phase.Finale; _phaseT = 0; Player.Teleport(W(S + new Vector3(0, Top, QuizZ1 + 0.3f)), Mathf.DegToRad(RootYawDeg) + Mathf.Pi); SetRule(Rule.Move); break;
            case "win": _phase = Phase.Finale; Win(); break;
        }
    }

    const string DocText = @"Item #: SCP-024

Object Class: Euclid

Special Containment Procedures: SCP-024 cannot be moved and is contained where it stands. Five identical replica structures conceal its location; each, and the original, has its own security team, and only team leaders know which is real. Entrances are magnetically sealed blast doors in armoured walls. Only Class-D personnel may enter, for testing; researchers observe remotely. Leaving the observation lab or entering the compound requires Level 4 approval. Unauthorised entry or exit is grounds for apprehension; termination is authorised. In the event of a breach, the demolition charges placed throughout the compound are to be detonated.

Description: SCP-024 is a structure whose interior presents as the set of a television game show, complete with lighting, audience reactions and an unseen host. Subjects are offered the choice to play or leave. Those who play face a series of challenges of escalating difficulty, with rules that change without warning. Subjects who lose are not recovered.

Subjects who win are found outside the structure with a 'prize'. Prizes have ranged from the valuable to the absurd. In one case the subject was not found at all, and turned up three days later at his mother's house in ██████, insisting he had won a holiday.

A videotape of each attempt is delivered to a mailbox outside the entrance. Its origin is unknown. All tapes include a laugh track.";
}
