using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-097 "Old Fairgrounds" (Dexanote). The fairground is off-site and its lore centres on child deaths: NO children here.
/// Light Containment, Level 3 (the article: "see Level 3 staff"): a botany greenhouse holding a 097 cutting, and Dr.
/// Bridge's office in front of it (sleep-clinic reports, the frost-day clearing rota, the saltwater boiler). The breach
/// stopped the scalding cycle: the vines overgrew the greenhouse into a dark pumpkin maze (1.6 m vine walls) with a large
/// glowing pumpkin at the centre. Faint drums and pipes inside; vine figures (shapeless twig-and-vine silhouettes, not
/// childlike) dance in a ring round the pumpkin. Noise - sprinting, a fall, a gunshot, someone shouting - breaks the ring
/// and they hunt through the maze; caught = strangled by the vines. Quiet walking is safe. The reward is only through the
/// maze: the back office with Dr. Bridge's Level 4 keycard and saltwater sprayer canisters (scalds a vine wall open, drives
/// a figure off). Untended runners creep slowly out into the corridor over the run. Approved as proposed 2026-12-17.
/// </summary>
public sealed partial class Scp097 : AnnexModule
{
    public override string Number => "097";
    public override string Title => "Old Fairgrounds";
    public override string ObjectClass => "Euclid";
    public override float Width => 16f;
    public override float Depth => 20f;
    public override int EntranceKey => 3;   // the article: "see Level 3 staff"

    const float H = 4.0f, GreenZ = 4.0f, BackZ = 17.0f, Cell = 2f, WallH = 1.6f;
    const int Cols = 7, Rows = 6;
    static readonly bool Log = System.Array.IndexOf(CmdArgs.All, "--annexlog") >= 0;
    static readonly Vector3 Pumpkin = new(0, 0, GreenZ + 0.5f + 3f * Cell);   // the centre of rows 2-3 (z 10.5)

    // the maze: walls between cells (east of cell c,r / south of cell c,r toward +z), true = standing
    readonly bool[,] _east = new bool[Cols, Rows], _south = new bool[Cols, Rows];
    readonly Dictionary<(int c, int r, bool east), Node3D> _wallNodes = new();
    int _exitCol;

    enum FMode { Dance, Hunt, Return, Flee }
    sealed class Figure { public Node3D N = null!; public FMode Mode; public float Angle, T, Bob, Phase; public Vector3 Pos; public Node3D? Torso, Head, ArmL, ArmR, LegL, LegR; }
    readonly List<Figure> _figs = new();
    AudioStreamPlayer3D? _drums;
    float _creepT;
    int _creep;

    public override (Vector3 eye, Vector3 at) Photo => (Pumpkin + new Vector3(2.2f, 0, -2.6f), Pumpkin + new Vector3(0, 0.5f, 0));

    float CX(int c) => -Width / 2 + 2 + c * Cell;   // columns centred -6 .. 6 (the maze spans x -7..7)
    float CZ(int r) => GreenZ + 1.5f + r * Cell;   // row centres: 5.5, 7.5 ... 15.5
    bool Centre(int c, int r) => c >= 2 && c <= 4 && r >= 2 && r <= 3;

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("whitewall.jpg");
        Shell(AnnexKit.Mat("tilefloor.jpg"), wall, AnnexKit.Mat("ceiling.jpg"), H);
        _figs.Clear(); _wallNodes.Clear(); _creep = 0; _creepT = 70 * 120;

        // ---- Dr. Bridge's office (the front strip, z 0..4)
        Kit.Light(new Vector3(-3, H - 0.15f, 2f), new Color(1f, 0.95f, 0.85f), 0.8f, 7);
        Partition(new Vector3(-hw, 0, GreenZ), new Vector3(hw, 0, GreenZ), H, wall,
            new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH),
            new AnnexKit.Hole(hw - 5.5f, 3.0f, 1.0f, 2.4f, Glass: true));
        Door(new Vector3(0, 0, GreenZ), 0, 3);
        Model("desk", new Vector3(-5.2f, 0, 2.6f), 180, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-5.2f, 0, 3.3f), 0);
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(-5.5f, 0.78f, 2.4f), 0, 1f, false);
        Model("boiler097", new Vector3(hw - 0.6f, 0, 2.6f), 90, true);   // gauge and valve to the room, pipe into the wall
        WallMount(Kit.Plate("SALTWATER BOILER\nSCALD CYCLE: EVERY 6 H\nDO NOT LET THE CYCLE LAPSE", new Vector3(hw - 0.004f, 1.9f, 3.45f), 270, 0.55f, AnnexPlates.Style.Caution), "097 boiler");
        WallMount(Kit.Plate("FROST-DAY CLEARING ROTA\nON FROST DAYS THE GROWTH SLOWS.\nCUT BACK EVERYTHING PAST THE MARKS.\nWORK IN SILENCE. NO RADIOS.", new Vector3(-hw + 0.004f, 1.6f, 1.6f), 90, 0.75f, AnnexPlates.Style.White), "097 rota");
        WallMount(Kit.Plate("GREENHOUSE 097\nQUIET PLEASE", new Vector3(2.2f, 2.5f, GreenZ - WallT / 2 - 0.004f), 180, 0.6f, AnnexPlates.Style.Black), "097 sign");
        Doc("Document SCP-097", DocText, new Vector3(-4.8f, 0.79f, 2.4f));
        Doc("Sleep Clinic Report (Dr. Bridge)", SleepReport, new Vector3(-5.6f, 0.79f, 2.7f));
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(-hw + 0.3f, 0, 3.4f), 270);

        // ---- the greenhouse maze (z 4..17), dark, the pumpkin glowing at the centre
        Partition(new Vector3(-hw, 0, BackZ), new Vector3(hw, 0, BackZ), H, wall, BackHole());
        GenerateMaze();
        Door(new Vector3(CX(_exitCol), 0, BackZ), 0, 0);
        var soil = AnnexKit.Flat(new Color(0.18f, 0.13f, 0.08f));
        Kit.Box(new Vector3(0, 0.015f, (GreenZ + BackZ) / 2), new Vector3(Width - 0.06f, 0.03f, BackZ - GreenZ - WallT - 0.02f), soil, 2f, false);
        BuildWalls();
        Model("pumpkin097", Pumpkin, 0, true);
        Kit.Light(Pumpkin + new Vector3(0, 0.9f, 0), new Color(1f, 0.55f, 0.15f), 1.3f, 7, false, false);
        Kit.Light(new Vector3(0, H - 0.2f, GreenZ + 2), new Color(0.6f, 0.7f, 0.6f), 0.15f, 6);
        Model("cutting097", new Vector3(CX(0), 0, CZ(0)), 0);   // the original cutting's planter, in the first cell, overgrown
        if (!Annex.PhotoMode) _drums = Loop(AnnexMesh.AssetPath("drums097.wav"), Pumpkin + Vector3.Up, 26, -6);

        // the ring of figures
        for (int i = 0; i < 5; i++)
        {
            var f = new Figure { Angle = i * Mathf.Tau / 5, Bob = Rnd(0, 6), Mode = FMode.Dance };
            f.N = AnnexModels.Make("figure097")!;
            Root.AddChild(f.N);
            Rig(f);
            f.Pos = RingAt(f.Angle);
            f.N.Position = f.Pos;
            _figs.Add(f);
        }

        // ---- the back office: Dr. Bridge's Level 4 card and the saltwater sprayers
        Kit.Light(new Vector3(0, H - 0.15f, 18.6f), new Color(1f, 0.95f, 0.85f), 0.6f, 6);
        Model("desk", new Vector3(-3.5f, 0, 18.8f), 0, true);
        if (!Annex.PhotoMode)
        {
            Item("Level 4 Key Card", "key4", new Vector3(-3.3f, 0.8f, 18.7f));   // Dr. Bridge's (the room's loot pool: Level 3 room -> 3/4/5)
            Item("Saltwater Sprayer", "spray097", new Vector3(2.0f, 0.1f, 18.6f));
            Item("Saltwater Sprayer", "spray097", new Vector3(2.4f, 0.1f, 18.7f));
        }
        Kit.Prop("GFX\\map\\Props\\cabinet_a.x", new Vector3(hw - 0.3f, 0, 18.5f), 90);   // front to the room
        Doc("Note: Dr. Bridge", BridgeNote, new Vector3(-3.7f, 0.79f, 18.9f));
        DressGreenhouse(hw);

        if (Annex.PhotoMode) { Kit.Light(Pumpkin + new Vector3(1.0f, 2.4f, -1.4f), new Color(1f, 0.85f, 0.6f), 1.6f, 7, false, false); return; }
    }

    AnnexKit.Hole BackHole()
    {
        _exitCol = new[] { 0, 1, 5, 6 }[Rng.Next(4)];
        return new AnnexKit.Hole(CX(_exitCol) + Width / 2 - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH);
    }

    Vector3 RingAt(float a) => Pumpkin + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.9f;

    /// <summary>A random depth-first maze on the 7 x 6 grid, its centre 3 x 2 cells open round the pumpkin.</summary>
    void GenerateMaze()
    {
        for (int c = 0; c < Cols; c++) for (int r = 0; r < Rows; r++) { _east[c, r] = c < Cols - 1; _south[c, r] = r < Rows - 1; }
        var seen = new bool[Cols, Rows];
        var stack = new Stack<(int, int)>();
        stack.Push((3, 0)); seen[3, 0] = true;
        while (stack.Count > 0)
        {
            var (c, r) = stack.Peek();
            var nb = new List<(int, int, int)>();   // dir 0 E, 1 W, 2 S, 3 N
            if (c + 1 < Cols && !seen[c + 1, r]) nb.Add((c + 1, r, 0));
            if (c - 1 >= 0 && !seen[c - 1, r]) nb.Add((c - 1, r, 1));
            if (r + 1 < Rows && !seen[c, r + 1]) nb.Add((c, r + 1, 2));
            if (r - 1 >= 0 && !seen[c, r - 1]) nb.Add((c, r - 1, 3));
            if (nb.Count == 0) { stack.Pop(); continue; }
            var (nc, nr, d) = nb[Rng.Next(nb.Count)];
            if (d == 0) _east[c, r] = false; else if (d == 1) _east[nc, r] = false; else if (d == 2) _south[c, r] = false; else _south[c, nr] = false;
            seen[nc, nr] = true; stack.Push((nc, nr));
        }
        // the clearing round the pumpkin, and a couple of extra gaps so it isn't a single corridor
        for (int c = 2; c <= 4; c++) for (int r = 2; r <= 3; r++) { if (c < 4) _east[c, r] = false; if (r < 3) _south[c, r] = false; }
        for (int k = 0; k < 4; k++) { int c = Rng.Next(Cols - 1), r = Rng.Next(Rows); _east[c, r] = false; }
    }

    void BuildWalls()
    {
        var vine = AnnexKit.Mat("forestfloor.jpg", new Color(0.35f, 0.5f, 0.25f));
        var rng = new System.Random(97);
        for (int c = 0; c < Cols; c++)
            for (int r = 0; r < Rows; r++)
            {
                if (_east[c, r]) _wallNodes[(c, r, true)] = VineWall(new Vector3(CX(c) + Cell / 2, 0, CZ(r)), new Vector3(0.35f, WallH, Cell + 0.35f), vine, rng);
                if (_south[c, r]) _wallNodes[(c, r, false)] = VineWall(new Vector3(CX(c), 0, CZ(r) + Cell / 2), new Vector3(Cell + 0.35f, WallH, 0.35f), vine, rng);
            }
    }

    Node3D VineWall(Vector3 at, Vector3 size, Material vine, System.Random rng)
    {
        var holder = new Node3D { Position = at };
        Root.AddChild(holder);
        Kit.Box(new Vector3(0, size.Y / 2, 0), size, vine, 1.5f, true, holder);
        // runners and leaves over it, a pumpkin or two at its foot
        for (int k = 0; k < 3; k++)
        {
            var p = new Vector3((float)(rng.NextDouble() - 0.5) * size.X, size.Y * (0.35f + (float)rng.NextDouble() * 0.7f), (float)(rng.NextDouble() - 0.5) * size.Z);
            for (int q = 0; q < 2; q++)
                AnnexMesh.Inst(new QuadMesh { Size = new Vector2(0.9f, 0.9f) }, LeafCard, holder, p, new Vector3((float)rng.NextDouble() * 40 - 20, q * 90 + (float)rng.NextDouble() * 30, 0));
        }
        if (rng.Next(3) == 0) AnnexModels12.SmallPumpkin(holder, new Vector3(size.X > 1 ? (float)(rng.NextDouble() - 0.5) : 0.3f, 0, size.Z > 1 ? (float)(rng.NextDouble() - 0.5) : 0.3f), rng.Next(100));
        return holder;
    }

    // ---------------------------------------------------------------- grid helpers

    (int c, int r)? CellOf(Vector3 local)
    {
        int c = Mathf.FloorToInt((local.X + Width / 2 - 1) / Cell), r = Mathf.FloorToInt((local.Z - GreenZ - 0.5f) / Cell);
        return c >= 0 && c < Cols && r >= 0 && r < Rows && local.Z > GreenZ + 0.2f && local.Z < BackZ - 0.1f ? (c, r) : null;
    }

    bool Open(int c, int r, int nc, int nr)
    {
        if (nc < 0 || nc >= Cols || nr < 0 || nr >= Rows) return false;
        if (nc == c + 1) return !_east[c, r];
        if (nc == c - 1) return !_east[nc, r];
        if (nr == r + 1) return !_south[c, r];
        return !_south[c, nr];
    }

    /// <summary>The next cell centre on the shortest way through the maze from one cell to another.</summary>
    Vector3 NextStep((int c, int r) from, (int c, int r) to)
    {
        if (from == to) return Vector3.Zero;
        var prev = new Dictionary<(int, int), (int, int)>();
        var q = new Queue<(int, int)>(); q.Enqueue(from); prev[from] = from;
        while (q.Count > 0)
        {
            var (c, r) = q.Dequeue();
            if ((c, r) == to) break;
            foreach (var (nc, nr) in new[] { (c + 1, r), (c - 1, r), (c, r + 1), (c, r - 1) })
                if (!prev.ContainsKey((nc, nr)) && Open(c, r, nc, nr)) { prev[(nc, nr)] = (c, r); q.Enqueue((nc, nr)); }
        }
        if (!prev.ContainsKey(to)) return new Vector3(CX(from.c), 0, CZ(from.r));
        var cur = to;
        while (prev[cur] != from) cur = prev[cur];
        return new Vector3(CX(cur.Item1), 0, CZ(cur.Item2));
    }

    // ---------------------------------------------------------------- tick

    public override void Tick(float ft)
    {
        if (Annex.PhotoMode) return;
        float dt = ft / 70f;
        var pl = PlayerLocal;
        var pc = CellOf(pl);
        bool inMaze = PlayerInside && pc != null;
        if (_drums != null) _drums.VolumeDb = inMaze ? -4 : PlayerInside ? -12 : -30;

        // noise in the maze: sprinting or a fall, shots and shouts (NPC noises) nearby
        if (inMaze && Player.PlayerSoundVolume > 3.3f) Heard("You crash through the dark between the vine walls. Somewhere ahead, the drums stop.");
        else if (inMaze && NoiseNear()) Heard("A noise rings out across the greenhouse. The drumming stops dead.");

        if (!Players.All.Exists(p => GodotObject.IsInstanceValid(p) && L(p.GlobalPosition).Length() < 70) && _figs.All(f => f.Mode == FMode.Dance)) return;   // no one to see the dance
        foreach (var f in _figs) FigureTick(f, ft, dt, pl, pc);
        Creep(ft);
    }

    ulong _noiseSeen;
    bool NoiseNear()
    {
        var c = W(Pumpkin);
        foreach (var (at, loud, ms, _) in NpcHuman.RecentNoises())
            if (ms > _noiseSeen && at.DistanceTo(c) < Mathf.Max(loud, 10)) { _noiseSeen = ms; return true; }
        return false;
    }

    void Heard(string msg)
    {
        bool any = false;
        foreach (var f in _figs) if (f.Mode is FMode.Dance or FMode.Return) { f.Mode = FMode.Hunt; f.T = 70 * 25; any = true; }
        foreach (var f in _figs) if (f.Mode == FMode.Hunt) f.T = 70 * 25;
        if (any) { Say(msg, 4); Sound(AnnexMesh.AssetPath("rustle097.wav"), Pumpkin + Vector3.Up, 20, 1f); if (Log) GD.Print("[097] the ring breaks: hunting"); }
    }

    void FigureTick(Figure f, float ft, float dt, Vector3 pl, (int c, int r)? pc)
    {
        f.Bob += dt * 3.2f;
        Vector3 goal;
        float speed;
        switch (f.Mode)
        {
            case FMode.Dance:
                f.Angle += dt * 0.55f;
                goal = RingAt(f.Angle); speed = 2f;
                // walking right into the ring is noticed
                if (PlayerInside && new Vector2(pl.X - f.Pos.X, pl.Z - f.Pos.Z).Length() < 0.9f) Heard("A figure in the ring brushes against you. The dance stops.");
                break;
            case FMode.Hunt:
            {
                f.T -= ft;
                var fc = CellOf(f.Pos);
                if (pc is { } p && fc is { } c0)
                {
                    goal = p == c0 ? pl : NextStep(c0, p);
                    if (p != c0 && new Vector2(goal.X - f.Pos.X, goal.Z - f.Pos.Z).Length() < 0.3f) goal = pl;
                }
                else goal = Pumpkin;
                speed = 2.7f;
                if (PlayerInside && new Vector2(pl.X - f.Pos.X, pl.Z - f.Pos.Z).Length() < 0.75f && Player.KillTimer >= 0) Catch();
                if (f.T <= 0 || pc == null) { f.Mode = FMode.Return; }
                break;
            }
            case FMode.Flee:
                f.T -= ft; speed = 3f;
                goal = CellOf(f.Pos) is { } fc2 ? NextStep(fc2, (3, 2)) : Pumpkin;
                if (f.T <= 0) f.Mode = FMode.Return;
                break;
            default:   // Return
                speed = 1.6f;
                goal = CellOf(f.Pos) is { } fc3 && !Centre(fc3.c, fc3.r) ? NextStep(fc3, (3, 2)) : RingAt(f.Angle);
                if (CellOf(f.Pos) is { } fc4 && Centre(fc4.c, fc4.r) && f.Pos.DistanceTo(RingAt(f.Angle)) < 0.5f) f.Mode = FMode.Dance;
                break;
        }
        var to = goal - f.Pos; to.Y = 0;
        float step = speed * dt;
        if (to.Length() > step) to = to.Normalized() * step;
        f.Pos += to;
        f.N.Position = f.Pos + Vector3.Up * (f.Mode == FMode.Dance ? Mathf.Abs(Mathf.Sin(f.Bob)) * 0.12f : 0);
        Animate(f, to.Length());
        if (to.LengthSquared() > 1e-6f) f.N.Rotation = new Vector3(f.Mode == FMode.Dance ? Mathf.Sin(f.Bob) * 0.12f : 0.18f, Mathf.Atan2(to.X, to.Z) + Mathf.Pi, 0);
    }

    void Catch()
    {
        Sfx.Play2D(A, AnnexMesh.AssetPath("strangle097.wav"), 1f);
        Player.KillAs(DeathKind.Choke, null, "Subject D-9341 was recovered from the SCP-097 greenhouse after the vines were scalded back. Vine growth had wound around the neck and chest and tightened until the subject suffocated. The growth was still tightening when the body was cut free.");
        ScpcbD.Core.Achievements.Give(ScpcbD.Core.Achievements.Party097);   // joined the party (user 2026-12-18)
        if (Log) GD.Print("[097] caught");
    }

    /// <summary>Untended, the runners creep out under the door into the corridor (a bit more every couple of minutes).</summary>
    void Creep(float ft)
    {
        if (_creep >= 8 || (_creepT -= ft) > 0) return;
        _creepT = 70 * Rnd(100, 160);
        _creep++;
        var rng = new System.Random(970 + _creep);
        float side = _creep % 2 == 0 ? 1 : -1;
        var start = new Vector3(side * Rnd(0.3f, 1.2f), 0.02f, 0.05f);
        var pts = AnnexMesh.Wander(start, new Vector3(side * 0.4f, 0, -1).Normalized(), 0.6f + _creep * 0.35f, 8, 0.25f, 970 + _creep);
        for (int i = 0; i < pts.Count; i++) pts[i] = pts[i] with { Y = 0.025f };
        AnnexMesh.Tube(Root, pts, t => 0.025f * (1 - t * 0.6f), AnnexKit.Mat("forestfloor.jpg", new Color(0.3f, 0.45f, 0.2f)), 16, 6);
        LeafClump(pts[^1] + Vector3.Up * 0.12f, 0.35f, rng);
        if (Log) GD.Print($"[097] runners creep into the corridor ({_creep})");
    }

    // ---------------------------------------------------------------- the sprayer

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName != "spray097" || !PlayerInside) return false;
        Sound("SFX\\Interact\\PickItem2.ogg", PlayerLocal, 4, 0.4f);
        var cam = CamLocal; var look = Root.GlobalBasis.Inverse() * -Player.Camera.GlobalBasis.Z;
        // a figure in front within 3 m: driven off
        foreach (var f in _figs)
        {
            var d = f.Pos + Vector3.Up - cam;
            if (d.Length() < 3 && d.Normalized().Dot(look) > 0.8f)
            {
                f.Mode = FMode.Flee; f.T = 70 * 20;
                Sound(AnnexMesh.AssetPath("rustle097.wav"), f.Pos, 10, 1f);
                Say("The hot brine hits it. It shrivels and hisses and scrambles away into the dark.", 4);
                return true;
            }
        }
        // a vine wall within 1.6 m: scalded open
        foreach (var kv in _wallNodes.ToList())
        {
            var w = kv.Value.Position + Vector3.Up * 0.8f;
            var d = w - cam;
            if (d.Length() < 1.8f && d.Normalized().Dot(look) > 0.7f)
            {
                var (c, r, east) = kv.Key;
                if (east) _east[c, r] = false; else _south[c, r] = false;
                kv.Value.QueueFree(); _wallNodes.Remove(kv.Key);
                Say("You soak the vines in scalding brine. They blacken, curl and drop away - a gap opens through the wall.", 5);
                Inv.RemoveItem(held);
                if (Log) GD.Print($"[097] wall {c},{r} {(east ? "E" : "S")} scalded open");
                return true;
            }
        }
        Say("A hiss of hot brine into the dark. Save it for the vines.", 3);
        return true;
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "spray097") return false;
        Say("A pump sprayer of hot saltwater from the boiler. Hold it and click on vines - or on whatever moves in them.", 5);
        return true;
    }

    public override string Describe() => $"exit col {_exitCol} figures {string.Join(",", _figs.Select(f => f.Mode))} creep {_creep} walls {_wallNodes.Count}";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "maze": Player.Teleport(W(new Vector3(0, 0, GreenZ + 1.2f)), Mathf.DegToRad(RootYawDeg + 180)); break;
            case "hunt": Heard("Test: the ring breaks."); break;
            case "back": Player.Teleport(W(new Vector3(0, 0, 18.5f)), Mathf.DegToRad(RootYawDeg)); break;
            case "creep": for (int i = 0; i < 8; i++) { _creepT = 0; Creep(1); } break;
            case "spray": Item("Saltwater Sprayer", "spray097", PlayerLocal + Vector3.Up * 0.3f); break;
        }
        GD.Print($"[097] test {arg}: {Describe()}");
    }

    const string DocText = @"Item #: SCP-097

Object Class: Euclid

Special Containment Procedures: SCP-097 itself is an abandoned fairground at an off-site location; see Level 3 staff. A cutting of the SCP-097 vine is held for study in Greenhouse 097, Light Containment. The greenhouse is to be scalded with saltwater from the boiler every six hours; growth past the floor marks is to be cut back. Staff entering the greenhouse are to work in silence.

Description: SCP-097 is the site of a travelling fairground, overgrown by a vine bearing small pumpkins, which grows at many times the normal rate and cannot be cleared for long. Within the overgrowth, observers report faint music - drums and pipes - with no source.

Shapes formed of vine and twigs have been observed moving inside the overgrowth, gathered around the largest pumpkin, apparently dancing. They do not react to quiet observers. They react to noise. Personnel who made noise inside the overgrowth were pursued and killed by constriction.

The cutting shows the same properties on a smaller scale. Saltwater, applied hot, kills the growth on contact and repels the shapes.";

    const string SleepReport = @"Sleep Clinic Report - staff of Greenhouse 097
Compiled by Dr. M. Bridge

Of nine staff on the scalding rota, seven report the same recurring dream: standing at the edge of a field of pumpkins at night, hearing drums, being asked to come and dance. In the dream, none of them answers. All seven say that in the dream they know they mustn't answer out loud.

Two staff no longer report the dream. Both were transferred off the rota after incidents in which they spoke inside the greenhouse.

Recommendation: rota staff to be rotated every two weeks. Recommendation: no talking in the greenhouse, including into radios. Recommendation: the boiler cycle is never, ever to be allowed to lapse.";

    const string BridgeNote = @"If you're reading this the cycle's lapsed and you've come through it. Well done. Most wouldn't.

My card's here - take it. The sprayers are filled from the boiler; they won't stay hot for ever, so don't waste them on leaves. One good soak opens a wall. One good soak on one of THEM and it'll run.

Walk. Don't run. Don't talk. They only dance while it's quiet.

- M.B.";
}
