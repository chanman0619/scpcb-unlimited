using System.Collections.Generic;
using System.Linq;
using System;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Map;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// One SCP's containment module in the annex (docs/scp-registry.md has the approved design).
/// Local frame: the entrance door sits at the origin in the front wall (z = 0), the module's
/// interior lies toward +z, x runs from -Width/2 to +Width/2, floor at y = 0. Units are metres.
/// </summary>
public abstract partial class AnnexModule
{
    public abstract string Number { get; }
    public abstract string Title { get; }
    /// <summary>"LCZ", "HCZ" or "EZ": decides the corridor dressing and, later, where it spawns in the map.</summary>
    public virtual string Zone => "LCZ";
    /// <summary>The SCP's object class (Safe, Euclid, Keter): an annex cluster's three rooms share one. Keep it
    /// the same as the module's document and tools/annex_assets/labels.py (the door plaque).</summary>
    public virtual string ObjectClass => "Euclid";
    public virtual float Width => 16f;
    public virtual float Depth => 18f;
    /// <summary>A set built far below the module (a dream, a void, a studio), in module-local metres: the map
    /// generator keeps two of these, or one and a deep CB room, from overlapping. Measured with --annex-realms.</summary>
    public virtual Aabb? Realm => null;
    /// <summary>Keycard level for the entrance door (0 = none), or a keypad code.</summary>
    public virtual int EntranceKey => 0;
    public virtual string EntranceCode => "";

    public Annex A = null!;
    public Node3D Root = null!;
    public AnnexKit Kit = null!;
    public DoorNode? Entrance;
    /// <summary>Things on walls (signs, panels, plates) for <see cref="AnnexSeat"/> to seat flush when the annex is built.</summary>
    public readonly System.Collections.Generic.List<(Node3D node, string what)> WallMounts = new();
    public T WallMount<T>(T n, string what) where T : Node3D { WallMounts.Add((n, what)); return n; }

    protected PlayerController Player => A.Player;
    protected Inventory Inv => A.Inventory;
    protected Facility Facility => A.Facility;
    protected const float K = Units.BlitzToMeters;
    /// <summary>The modules' randomness: seeded from the map seed per module when the map's annex is built (Annex.BuildInGrid),
    /// so a load rolls what the new game rolled (codes, hats, starting states); unseeded in the test wing.</summary>
    protected static Random Rng = new();
    internal static void Reseed(int seed) => Rng = new Random(seed);
    protected static int Rand(int a, int b) => Rng.Next(Math.Min(a, b), Math.Max(a, b) + 1);
    protected static float Rnd(float a, float b) => a + (float)Rng.NextDouble() * (b - a);

    /// <summary>Builds the geometry, props, items and NPCs (the front wall and entrance door are already there).</summary>
    public abstract void Build();

    /// <summary>Biohazard SCPs (their label's hazard sign, tools/annex_assets/labels.py). 016 and 020, the Keter ones,
    /// always keep an SCP-500 pill of their own.</summary>
    static readonly System.Collections.Generic.HashSet<string> Biohazard = new() { "164", "003", "006", "009", "015", "021", "027", "038", "040", "046", "047", "059", "065", "074", "081", "088", "124", "129", "135" };
    /// <summary>A biohazard lab has a 1 in 10 chance of an SCP-500 pill left in it (user 2026-12-17), on the floor just
    /// inside the entrance, to the right. --biopill: always.</summary>
    public void MaybeBioPill()
    {
        if (!Biohazard.Contains(Number) || Annex.PhotoMode) return;
        if (Rng.NextDouble() >= 0.1 && System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--biopill") < 0) return;
        Item("SCP-500-01", "scp500", new Vector3(Width / 2 - 0.6f, 0.05f, 1.2f));
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0) GD.Print($"[annex] SCP-{Number}: an SCP-500 pill left in the lab");
    }
    public ItemNode? ShzCard;
    public static bool ShzCardRoll(int mapSeed) => new Random(mapSeed).NextDouble() < 0.05;
    Vector3? _firstDoc;   // where the chamber's first document lies (on a surface)
    /// <summary>A chamber in a Super Heavy Containment Zone has a 5% chance of a Level 5 keycard (user 2026-12-22), left on
    /// its paperwork. Rolled apart from the room's other loot, so that stays what the seed gave. --shzcard: always.</summary>
    public void MaybeShzCard(int mapSeed)
    {
        if (Annex.PhotoMode || _firstDoc is not { } at) return;
        if (!ShzCardRoll(mapSeed) && System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--shzcard") < 0) return;
        // on the side away from the nearest wall, where people stand: the nearest item is the one picked up
        float hw = Width / 2, side = hw - Mathf.Abs(at.X), front = at.Z, back = Depth - at.Z;
        var off = side <= front && side <= back ? new Vector3(-Mathf.Sign(at.X), 0, 0) : front < back ? Vector3.Back : Vector3.Forward;
        var b = ToBlitz(W(at + off * 0.12f + Vector3.Up * 0.015f));
        ShzCard = Facility.SpawnItem("Level 5 Key Card", "key5", b.X, b.Y, b.Z);   // not Item(): that rolls the card's level by the door's
        if (System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annexlog") >= 0) GD.Print($"[annex] SCP-{Number}: a Level 5 keycard left in the chamber");
    }
    /// <summary>Runs every physics tick; ft is CB's FPSfactor (70 ticks per second).</summary>
    public virtual void Tick(float ft) { }
    /// <summary>Think-rate LOD (stress test 2026-12-18): a module that opts in by listing where its loose bodies are is
    /// ticked every other tick, with the time owed, while its room and all of them are over 45 m from the player.
    /// Null (the default) keeps it at full rate. Only for modules checked to run on elapsed time, not tick counts.</summary>
    public virtual IEnumerable<Vector3>? CoastBodies => null;
    /// <summary>Co-op: where this module's creatures are, so a joined player near one sees it move wherever it has got to.</summary>
    public virtual IEnumerable<Vector3>? LooseBodies => CoastBodies;
    /// <summary>The SCP's own body, for one that leaves its room: co-op, out there "the player" its tick is about is the one nearest it,
    /// not the one nearest its room (it went past a joined player after the host; 2026-12-24).</summary>
    public virtual Node3D? Prowler => null;
    internal PlayerController? ProwlAfter;
    /// <summary>Joined player's machine, every tick: what it has to do for itself (the host runs the SCP).</summary>
    public virtual void JoinerTick(float dt) { }
    /// <summary>Somebody else is in this SCP's body (SCP-158): its walk, for having gone so many metres this tick.</summary>
    public virtual void Ridden(Node3D body, float moved, float ft) { }

    /// <summary>A passing effect too small and quick to send thing by thing (a brood scattering, drops, smoke): played here,
    /// and told to every joined player's machine, which plays its own (PlayFx). Sounds are the host's: they're sent anyway.</summary>
    protected void Fx(string fx, params float[] a) { PlayFx(fx, a); FxRelay?.Invoke(Number, fx, a); }
    public virtual void PlayFx(string fx, float[] a) { }
    public static System.Action<string, string, float[]>? FxRelay;
    internal float CoastOwed;
    /// <summary>Input nothing else took (no dialog open); true if the module used it.</summary>
    public virtual bool OnInput(InputEvent e) => false;
    /// <summary>A double-clicked item: return true when this module handled it.</summary>
    public virtual bool UseItem(ItemNode item) => false;
    /// <summary>A left click with an item in hand (not on a clickable spot): return true when handled.</summary>
    public virtual bool HeldClick(ItemNode held) => false;
    /// <summary>Where the label photo is taken from and what it looks at (local), for --annex-photo=NNN.</summary>
    /// <summary>Label-photo camera field of view (degrees), to zoom in on a small object; null keeps the normal one.</summary>
    public virtual float? PhotoFov => null;
    public virtual (Vector3 eye, Vector3 at) Photo => (new Vector3(0, 0, 3), new Vector3(0, 1.4f, Depth - 2));
    /// <summary>Scripted test hook (--annex-test=NNN:arg), run once a second into the game.</summary>
    public virtual void Test(string arg) { }
    /// <summary>Above 0: Test is called again every second, this many times (a test written in steps).</summary>
    public virtual int StepTest => 0;

    /// <summary>The fields (by name, instance or static, any access) holding what this SCP has done to the player:
    /// a save keeps them and a load puts them back (user 2026-12-16: a debuff is there after a load only if it was
    /// there when the game was saved). Numbers, bools and enums.</summary>
    public virtual string[] Afflictions => System.Array.Empty<string>();
    /// <summary>Co-op: the fields that are each player's own (AnnexAfflictions keeps a copy per player): the
    /// afflictions, plus whatever else a module tracks about the player it's dealing with.</summary>
    public virtual string[] PerPlayer => Afflictions;
    /// <summary>Co-op and single-player: the module's part about one player (exposure, an affliction running its
    /// course), run every tick for each player in turn with that player in focus - Tick runs once, about the nearest.</summary>
    public virtual void PlayerTick(float ft) { }
    /// <summary>This one has a PlayerTick of its own.</summary>
    public bool HasPlayerTick => _hasPt ??= GetType().GetMethod(nameof(PlayerTick), new[] { typeof(float) })!.DeclaringType != typeof(AnnexModule);
    bool? _hasPt;

    /// <summary>After a load restored Afflictions: rebuild whatever goes with them (overlays, sounds, flags).</summary>
    public virtual void AfflictionsRestored() { }
    /// <summary>A save: live state the seed can't rebuild (keys "Annex{Number}.*").</summary>
    public virtual void SaveLive(Dictionary<string, string> into) { }
    /// <summary>A load, after the schedules: put that live state back.</summary>
    public virtual void LoadLive(Dictionary<string, string> from) { }
    /// <summary>A load, last of all: the people this module keeps (saved in SaveLive), once the items, by their saved ids,
    /// and the facility's own people are back.</summary>
    public virtual void LoadPeople(Dictionary<string, string> from, IReadOnlyDictionary<int, ItemNode> items) { }
    /// <summary>Starts this SCP's breach now, if it has one and it hasn't happened (SCP-090's disasters). False = nothing to break out.</summary>
    public virtual bool ForceBreach() => false;
    /// <summary>ForceBreach would start something now.</summary>
    public virtual bool CanBreach => false;
    /// <summary>--outall: out of its cell now, for one ForceBreach doesn't let out (or only later).</summary>
    public virtual void OutTest() { }

    /// <summary>Extra state for the debug HUD line.</summary>
    public virtual string Describe() => "";

    // ---------------------------------------------------------------- frame helpers

    public Vector3 W(Vector3 local) { if (!A.Settled) return Root.ToGlobal(local); Stand(); return _fwd * local; }

    /// <summary>For a creature walking inside this module: the next point on the way from 'at' to 'goal' (world),
    /// going round the module's inner walls through their doorways. 'walls' are (z of the wall, x of its doorway); the
    /// front wall (z 0, door at x 0) is always included. Returns 'goal' when no wall lies between them.</summary>
    public Vector3 Via(Vector3 at, Vector3 goal, params (float z, float x)[] walls)
    {
        var a = L(at); var g = L(goal);
        // not in or at the module, or beside it. One that wants in makes for the front door: on its way to the room itself it stopped at the
        // nearest corridor to it, outside a wall, for good (SCP-058 on its way home; 2026-12-31)
        if (Mathf.Abs(a.X) > Width / 2 + 2 || a.Z < -2.5f || a.Z > Depth + 0.5f || a.Z > WallT && Mathf.Abs(a.X) > Width / 2 + 0.2f) return InsideLocal(g) ? W(new Vector3(0, 0, -1.3f)) : goal;
        // a goal out in the facility is reached by the front door, wherever it lies: one behind the room counted as being past
        // the inner walls, and whatever was leaving turned back at its inner door for good (SCP-070; 2026-12-25)
        if (Mathf.Abs(g.X) > Width / 2 + 0.5f || g.Z > Depth + 0.5f) g.Z = -10;
        (float z, float x)? best = null; float bd = float.MaxValue;
        foreach (var w in walls.Append((z: WallT / 2, x: 0f)))
        {
            if ((a.Z - w.z) * (g.Z - w.z) >= 0) continue;   // same side
            float d = Mathf.Abs(a.Z - w.z);
            if (d < bd) { bd = d; best = w; }
        }
        if (best is not { } b) return goal;
        float side = Mathf.Sign(a.Z - b.z);
        return W(Mathf.Abs(a.X - b.x) > 0.35f ? new Vector3(b.x, 0, b.z + side * 1.1f) : new Vector3(b.x, 0, b.z - side * 1.3f));
    }
    public Vector3 L(Vector3 world)
    {
        if (!A.Settled) return Root.ToLocal(world);
        Stand(); return _inv * world;
    }
    ulong _invAt = ulong.MaxValue; Transform3D _inv, _fwd;
    /// <summary>A room stands still: where, asked once a second, not at every use.</summary>
    void Stand() { ulong f = ScpcbD.Core.Tick.Frame; if (_invAt != ulong.MaxValue && f - _invAt < 70) return; _invAt = f; _fwd = Root.GlobalTransform; _inv = _fwd.AffineInverse(); }
    public Vector3 PlayerLocal => L(Player.GlobalPosition);
    public Vector3 CamLocal => L(Player.Camera.GlobalPosition);
    public bool PlayerInside => InsideLocal(PlayerLocal);
    /// <summary>The spike log's key for this module's tick.</summary>
    public string ProfKey => _profKey ??= "annex " + Number;
    string? _profKey;

    /// <summary>The module's own doors past its entrance (local position, yaw mod 180): what NPCs route through.</summary>
    public readonly List<(Vector3 at, float yaw)> InnerDoors = new();

    /// <summary>World points an NPC at <paramref name="local"/> walks through to leave the module: each inner door
    /// between it and the entrance (in front of it, then past it), then the entrance and a step out into the corridor.
    /// Modules with an unusual layout override it. The default reads the doors: one with its passage along z
    /// (yaw 0) is passed when it stands nearer the entrance than the NPC; one with its passage along x (yaw 90)
    /// when the NPC is on the side away from the entrance line (x = 0) and level with it.</summary>
    public virtual List<Vector3> ExitPath(Vector3 local) => GridExitPath(local) ?? DoorExitPath(local);

    /// <summary>The door-reading way out (see ExitPath): straight legs, which walls and furniture inside the room can
    /// block (user 2026-12-19: "npcs cannot path out of scp-085's chamber" - its screen wall).</summary>
    public List<Vector3> DoorExitPath(Vector3 local)
    {
        var path = new List<Vector3>();
        var cur = local; var used = new HashSet<int>();
        for (int step = 0; step < 6; step++)
        {
            int best = -1; float bestScore = float.MaxValue;
            for (int i = 0; i < InnerDoors.Count; i++)
            {
                if (used.Contains(i)) continue;
                var (d, yaw) = InnerDoors[i];
                bool alongZ = yaw < 45 || yaw > 135;
                if (alongZ) { if (d.Z < cur.Z - 0.25f && d.Z - 0.1f > 0) { float sc = cur.Z - d.Z; if (sc < bestScore) { bestScore = sc; best = i; } } }
                else if (Mathf.Abs(cur.X - d.X) > 0.25f && Mathf.Sign(cur.X - d.X) != Mathf.Sign(0 - d.X) && Mathf.Abs(cur.Z - d.Z) < 6)
                { float sc = Mathf.Abs(cur.X - d.X); if (sc < bestScore) { bestScore = sc; best = i; } }
            }
            if (best < 0) break;
            used.Add(best);
            var (door, y) = InnerDoors[best];
            bool z = y < 45 || y > 135;
            Vector3 n = z ? new Vector3(0, 0, Mathf.Sign(cur.Z - door.Z)) : new Vector3(Mathf.Sign(cur.X - door.X), 0, 0);
            path.Add(W(door + n * 0.9f)); path.Add(W(door - n * 0.9f));
            cur = door - n * 0.9f;
        }
        path.Add(W(new Vector3(0, 0, 0.9f))); path.Add(W(new Vector3(0, 0, -1.1f)));
        return path;
    }

    // ---- the walkable grid (built the first time an NPC needs a way out): 0.5 m cells over the ground floor, a cell
    // walkable when it has floor at room level and nothing within 0.25 m at knee height, neighbours joined when rays at
    // knee and chest height between them are clear (map layer only: doors open for NPCs)
    const float GridCell = 0.5f;
    bool[,]? _walk; byte[,]? _links;   // links: bit d set = joined to the neighbour in direction d (E, W, N, S)
    int _gw, _gd;
    static readonly (int dx, int dz)[] GridDirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    Vector3 CellLocal(int i, int k) => new(-Width / 2 + (i + 0.5f) * GridCell, 0, (k + 0.5f) * GridCell);

    void BuildGrid() { var g = _gridWork ?? GridSteps(); _gridWork = null; while (g.MoveNext()) { } }
    IEnumerator<int>? _gridWork;
    /// <summary>A little of the grid, a couple of ticks in every few, so it's there before anybody needs it: made in one go it was a 5-12 ms tick
    /// the first time somebody walked in each room. True when it's done.</summary>
    internal bool GridAhead(double ms)
    {
        if (_walk != null) return true; _gridWork ??= GridSteps(); long t = System.Diagnostics.Stopwatch.GetTimestamp();
        while (System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds < ms) if (!_gridWork.MoveNext()) { _gridWork = null; return true; }
        return false;
    }
    IEnumerator<int> GridSteps()
    {
        var space = Root.GetWorld3D().DirectSpaceState;
        _gw = Mathf.Max(1, (int)(Width / GridCell)); _gd = Mathf.Max(1, (int)(Depth / GridCell));
        var walk = new bool[_gw, _gd]; var links = new byte[_gw, _gd];
        var floors = new Vector3[_gw, _gd];
        for (int i = 0; i < _gw; i++)
        {
            yield return i;
            for (int k = 0; k < _gd; k++)
            {
                var top = W(CellLocal(i, k) + Vector3.Up * 1.6f);
                var fl = space.Cast(ScpcbD.Core.Ray.Q(top, top + Vector3.Down * 1.9f, 1));
                if (fl.Count == 0) continue;
                var f = (Vector3)fl["position"];
                if (Mathf.Abs(L(f).Y) > 0.3f) continue;   // a prop's top, or no floor at room level
                bool clear = true;
                var knee = f + Vector3.Up * 0.4f;
                foreach (var d in new[] { Root.GlobalBasis.X, -Root.GlobalBasis.X, Root.GlobalBasis.Z, -Root.GlobalBasis.Z })
                    if (space.CastHits(ScpcbD.Core.Ray.Q(knee, knee + d.Normalized() * 0.25f, 1))) { clear = false; break; }
                walk[i, k] = clear; floors[i, k] = f;
            }
        }
        for (int i = 0; i < _gw; i++)
        {
            yield return i;
            for (int k = 0; k < _gd; k++)
            {
                if (!walk[i, k]) continue;
                for (int d = 0; d < 4; d += 2)   // E and N; the reverse links are set with them
                {
                    int ni = i + GridDirs[d].dx, nk = k + GridDirs[d].dz;
                    if (ni >= _gw || nk >= _gd || !walk[ni, nk]) continue;
                    if (!Clear(space, floors[i, k], floors[ni, nk], 0) || !Clear(space, floors[ni, nk], floors[i, k], 0)) continue;   // both ways: a cell centred inside a wall sees out of it, not in
                    links[i, k] |= (byte)(1 << d); links[ni, nk] |= (byte)(1 << (d + 1));
                }
            }
        }
        _walk = walk; _links = links;
    }

    /// <summary>Rays at knee and chest height from a to b (world, feet level), offset sideways by <paramref name="half"/>
    /// either side when it isn't 0 (a body's width).</summary>
    static bool Clear(PhysicsDirectSpaceState3D space, Vector3 a, Vector3 b, float half)
    {
        var side = (b - a) with { Y = 0 };
        side = side.LengthSquared() < 1e-6f ? Vector3.Zero : new Vector3(-side.Z, 0, side.X).Normalized() * half;
        foreach (float h in new[] { 0.4f, 1.2f })
            foreach (var o in half > 0 ? new[] { side, -side } : new[] { Vector3.Zero })
                if (space.CastHits(ScpcbD.Core.Ray.Q(a + Vector3.Up * h + o, b + Vector3.Up * h + o, 1))) return false;
        return true;
    }

    /// <summary>The straight line between two spots runs over the grid's walkable cells (its ends aside: somebody may stand close to a
    /// table). Asked before the rays: most far-off corners fail it, and the rays for all of them were 5-20 ms a path.</summary>
    bool OverFloor(Vector3 a, Vector3 b)
    {
        float len = new Vector2(b.X - a.X, b.Z - a.Z).Length();
        for (float t = 0.6f; t < len - 0.6f; t += 0.2f)
        {
            var p = a.Lerp(b, t / len); int i = Mathf.FloorToInt((p.X + Width / 2) / GridCell), k = Mathf.FloorToInt(p.Z / GridCell);
            if (i < 0 || k < 0 || i >= _gw || k >= _gd || !_walk![i, k]) return false;
        }
        return true;
    }

    (int, int)? NearestCell(Vector3 local, int reach)
    {
        int ci = Mathf.FloorToInt((local.X + Width / 2) / GridCell), ck = Mathf.FloorToInt(local.Z / GridCell);
        (int, int)? best = null; float bd = float.MaxValue;
        for (int i = ci - reach; i <= ci + reach; i++)
            for (int k = ck - reach; k <= ck + reach; k++)
            {
                if (i < 0 || k < 0 || i >= _gw || k >= _gd || !_walk![i, k]) continue;
                float d = CellLocal(i, k).DistanceTo(local with { Y = 0 });
                if (d < bd) { bd = d; best = (i, k); }
            }
        return best;
    }

    /// <summary>A way out found on the walkable grid (breadth-first to the cell inside the entrance, then cut to the
    /// fewest straight legs a body fits along), or null (off the ground floor, boxed in): the door-reading path then.</summary>
    public List<Vector3>? GridExitPath(Vector3 local)
    {
        if (Mathf.Abs(local.Y) > 1.2f) return null;
        if (_walk == null) BuildGrid();
        if (NearestCell(local, 2) is not { } s || NearestCell(new Vector3(0, 0, 0.9f), 2) is not { } g) return null;
        var prev = new (int, int)?[_gw, _gd];
        var seen = new bool[_gw, _gd];
        var q = new Queue<(int, int)>();
        q.Enqueue(g); seen[g.Item1, g.Item2] = true;
        while (q.Count > 0 && !seen[s.Item1, s.Item2])
        {
            var (i, k) = q.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                if ((_links![i, k] & (1 << d)) == 0) continue;
                int ni = i + GridDirs[d].dx, nk = k + GridDirs[d].dz;
                if (seen[ni, nk]) continue;
                seen[ni, nk] = true; prev[ni, nk] = (i, k); q.Enqueue((ni, nk));
            }
        }
        if (!seen[s.Item1, s.Item2]) return null;
        // the cells from the start back to the entrance (prev points toward the goal)
        var cells = new List<Vector3> { local with { Y = 0 } };
        for ((int, int)? c = s; c is { } cc; c = prev[cc.Item1, cc.Item2]) cells.Add(CellLocal(cc.Item1, cc.Item2));
        cells.Add(new Vector3(0, 0, 0.9f));
        var space = Root.GetWorld3D().DirectSpaceState;
        var path = new List<Vector3>();
        int at = 0;
        while (at < cells.Count - 1)
        {
            int far = at + 1;
            for (int j = cells.Count - 1; j > at + 1; j--)
                if (OverFloor(cells[at], cells[j]) && Clear(space, W(cells[at]), W(cells[j]), 0.22f)) { far = j; break; }
            path.Add(W(cells[far]));
            at = far;
        }
        path.Add(W(new Vector3(0, 0, -1.1f)));
        return path;
    }

    // ---- the same grid for a guard posted in the room (NpcHuman.Chamber.cs): from anywhere in it to anywhere in it
    /// <summary>Where a posted guard doesn't set foot (a pool, a pit), local.</summary>
    protected virtual bool GuardKeepsOff(Vector3 local) => false;
    List<ScpcbD.World.DoorNode>? _within;
    /// <summary>Between two neighbouring cells stands one of the room's doors, shut, that a guard on duty here leaves shut
    /// (locked, or on a card or a code: what's behind it is what they guard).</summary>
    bool ShutBetween(Vector3 a, Vector3 b)
    {
        foreach (var (at, n) in _shutDoors)
        {
            float sa = (a - at).Dot(n), sb = (b - at).Dot(n); if (sa * sb > 0) continue;
            var x = a.Lerp(b, Mathf.Abs(sa - sb) < 1e-4f ? 0 : sa / (sa - sb)) - at; x.Y = 0; if (x.Length() < 1.1f) return true;
        }
        return false;
    }
    readonly List<(Vector3 at, Vector3 n)> _shutDoors = new();
    /// <summary>The shut ones as they are now, for a whole search (asking the engine at every step of it took 8 ms a walk).</summary>
    void LookAtDoors()
    {
        _shutDoors.Clear();
        foreach (var d in _within ??= Facility.Doors.Where(x => GodotObject.IsInstanceValid(x) && InsideLocal(L(x.GlobalPosition), -0.3f)).ToList())
        {
            if (!GodotObject.IsInstanceValid(d) || d.Open || !d.Locked && d.Data.KeyCard == 0 && d.Data.Code == "" && d.Data.Kind != 3) continue;
            var n = (Root.GlobalBasis.Orthonormalized().Inverse() * d.GlobalBasis.Z) with { Y = 0 }; _shutDoors.Add((L(d.GlobalPosition), n.Normalized()));
        }
    }

    /// <summary>The cells joined to the one at <paramref name="start0"/>, and the way back to it from each.</summary>
    Dictionary<(int, int), (int, int)>? Flood(Vector3 start0, (int, int)? until, out (int, int) start, bool anyDoor = false)
    {
        start = default;
        if (Mathf.Abs(start0.Y) > 1.6f) return null;
        if (_walk == null) BuildGrid();
        if (NearestCell(start0, 3) is not { } s) return null;
        if (anyDoor) _shutDoors.Clear(); else LookAtDoors(); start = s; var prev = new Dictionary<(int, int), (int, int)> { [s] = s }; var q = new Queue<(int, int)>(); q.Enqueue(s);
        while (q.Count > 0)
        {
            var c = q.Dequeue(); if (c == until) break; var a = CellLocal(c.Item1, c.Item2);
            for (int d = 0; d < 4; d++)
            {
                if ((_links![c.Item1, c.Item2] & (1 << d)) == 0) continue;
                var n = (c.Item1 + GridDirs[d].dx, c.Item2 + GridDirs[d].dz); if (prev.ContainsKey(n)) continue;
                var b = CellLocal(n.Item1, n.Item2);
                if (GuardKeepsOff(b) && !GuardKeepsOff(a) || ShutBetween(a, b)) continue;
                prev[n] = c; q.Enqueue(n);
            }
        }
        return prev;
    }

    /// <summary>World points from one local spot to another over the room's floor, round its furniture; null when there's no way.
    /// A spot nobody can stand on is taken as the nearest one that can be reached.</summary>
    public List<Vector3>? RoomPath(Vector3 start0, Vector3 to, bool anyDoor = false)
    {
        if (_walk == null) BuildGrid();
        var goal = NearestCell(to, 1);
        if (Flood(start0, goal, out var s, anyDoor) is not { } prev) return null;
        if (goal is not { } g || !prev.ContainsKey(g)) g = prev.Keys.MinBy(c => new Vector2(CellLocal(c.Item1, c.Item2).X - to.X, CellLocal(c.Item1, c.Item2).Z - to.Z).LengthSquared());
        var cells = new List<Vector3>(); for (var c = g; ; c = prev[c]) { cells.Add(CellLocal(c.Item1, c.Item2)); if (c == s) break; }
        cells.Add(start0 with { Y = 0 }); cells.Reverse();
        var space = Root.GetWorld3D().DirectSpaceState; var path = new List<Vector3>(); int at = 0;
        bool Straight(Vector3 a, Vector3 b)
        {
            if (!OverFloor(a, b) || ShutBetween(a, b) || !Clear(space, W(a), W(b), 0.34f)) return false;
            for (float t = 0; t <= 1; t += 0.4f / Mathf.Max(a.DistanceTo(b), 0.4f)) if (GuardKeepsOff(a.Lerp(b, t)) && !GuardKeepsOff(a)) return false;
            return true;
        }
        while (at < cells.Count - 1)
        {
            int far = at + 1; for (int j = cells.Count - 1; j > at + 1; j--) if (Straight(cells[at], cells[j])) { far = j; break; }
            path.Add(W(cells[far])); at = far;
        }
        return path;
    }

    /// <summary>Everywhere in the room somebody at <paramref name="start0"/> can walk to and stand with space round them, local.</summary>
    public List<Vector3> RoomSpots(Vector3 start0) =>
        Flood(start0, null, out _) is { } all ? all.Keys.Where(c => _links![c.Item1, c.Item2] == 15).Select(c => CellLocal(c.Item1, c.Item2)).Where(p => p.Z > 0.9f && !GuardKeepsOff(p)).ToList() : new();

    /// <summary>All the floor of the room somebody gets to from its way in, its own doors open to them.</summary>
    protected List<Vector3> EntrySpots() => Flood(new Vector3(0, 0, 0.9f), null, out _, true) is { } all ? all.Keys.Select(c => CellLocal(c.Item1, c.Item2)).Where(p => p.Z > 0.9f).ToList() : new();

    public bool InsideLocal(Vector3 p, float margin = 0) =>
        p.X > -Width / 2 - margin && p.X < Width / 2 + margin && p.Z > 0.1f - margin && p.Z < Depth + margin && p.Y > -3 && p.Y < 12;
    public float DistTo(Vector3 local) => PlayerLocal.DistanceTo(local);
    public float DistTo2D(Vector3 local) { var p = PlayerLocal; return new Vector2(p.X - local.X, p.Z - local.Z).Length(); }
    public static Vector3 ToBlitz(Vector3 g) => new(g.X / K, g.Y / K, -g.Z / K);
    public float RootYawDeg => Mathf.RadToDeg(Root.GlobalRotation.Y);

    /// <summary>Is the point in front of the camera and not hidden behind map geometry?</summary>
    public bool Sees(Vector3 local, float maxDist = 30f)
    {
        var w = W(local);
        var cam = Player.Camera;
        if (!cam.IsPositionInFrustum(w) || cam.GlobalPosition.DistanceTo(w) > maxDist) return false;
        var q = ScpcbD.Core.Ray.Q(cam.GlobalPosition, w, 1);
        var hit = cam.GetWorld3D().DirectSpaceState.Cast(q);
        return hit.Count == 0 || ((Vector3)hit["position"]).DistanceTo(w) < 0.4f;
    }

    /// <summary>How directly the camera looks at a point: 1 = dead centre, 0 = 90 degrees or more off.</summary>
    public float LookAt(Vector3 local)
    {
        var cam = Player.Camera;
        var to = (W(local) - cam.GlobalPosition).Normalized();
        return Mathf.Max(0, to.Dot(-cam.GlobalBasis.Z));
    }

    // ---------------------------------------------------------------- content helpers

    /// <summary>
    /// The module's outer shell: floor, ceiling and walls over the whole footprint (x ±Width/2,
    /// z 0..Depth). The z = 0 wall is the corridor's; only the part above the corridor's height is
    /// built here. Openings on sides 1-3 work as in <see cref="AnnexKit.Room"/>.
    /// </summary>
    /// <summary>In the map: the wall material of the zone outside the front door (the front wall's
    /// outer face and the doorway's depth wear it, so the door matches the corridor it opens onto).</summary>
    public Material? OutsideMat;

    /// <summary>A lamp whose own shade would otherwise throw a hard black disc on the ceiling.</summary>
    protected static Node3D NoShadow(Node3D n) { foreach (var g in n.FindChildren("*", "GeometryInstance3D", true, false)) ((GeometryInstance3D)g).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; return n; }
    protected void Shell(Material floor, Material wall, Material ceil, float h, AnnexKit.Openings? open = null, bool ceiling = true)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.Shell");
        float hw = Width / 2;
        WallMat = wall;
        Kit.Room(-hw, 0, hw, Depth, 0, h, floor, wall, ceil, open, ceiling, skipSides: 1);
        if (h > Annex.CorrH + 0.01f) Kit.Wall(new Vector3(-hw, Annex.CorrH, 0), new Vector3(hw, Annex.CorrH, 0), h - Annex.CorrH, wall);
        // The front wall belongs to the corridor (its white tile); give it this module's own face on
        // the inside, with the entrance doorway, so the room's walls match all the way round.
        Kit.Wall(new Vector3(-hw, 0, WallT), new Vector3(hw, 0, WallT), Mathf.Min(h, Annex.CorrH), wall,
            new[] { new AnnexKit.Hole(hw - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH) }, WallT, revealMat: OutsideMat);
        Dress(h);
    }

    /// <summary>
    /// Room furniture every CB room has: dark steel skirting along the walls, a vent high on a side
    /// wall, and in HCZ a run of pipes under the ceiling along the back wall.
    /// </summary>
    protected void Dress(float h)
    {
        float hw = Width / 2;
        var skirt = AnnexMesh.Solid(new Color(0.16f, 0.16f, 0.17f), 0.5f, 0.4f);
        void Strip(Vector3 c, Vector3 s) => Kit.Box(c, s, skirt, 2f, false);
        // the side strips start at the front wall's inner face (an end flush with the corridor wall z-fought)
        Strip(new Vector3(-hw + 0.02f, 0.06f, (Depth + WallT) / 2), new Vector3(0.04f, 0.12f, Depth - WallT));
        Strip(new Vector3(hw - 0.02f, 0.06f, (Depth + WallT) / 2), new Vector3(0.04f, 0.12f, Depth - WallT));
        Strip(new Vector3(0, 0.06f, Depth - 0.02f), new Vector3(Width - 0.08f, 0.12f, 0.04f));
        Strip(new Vector3((-hw - 0.8f) / 2, 0.06f, WallT + 0.02f), new Vector3(hw - 0.8f - 0.08f, 0.12f, 0.04f));
        Strip(new Vector3((hw + 0.8f) / 2, 0.06f, WallT + 0.02f), new Vector3(hw - 0.8f - 0.08f, 0.12f, 0.04f));
        var vent = AnnexEquip.Make("vent");
        vent.Position = new Vector3(-hw + 0.02f, h - 0.5f, Depth * 0.7f);
        vent.RotationDegrees = new Vector3(0, -90, 0);
        Root.AddChild(vent);
        if (Zone == "HCZ")
        {
            var pipes = AnnexEquip.Pipes(Width - 0.3f, 3, 0.24f);
            pipes.Position = new Vector3(0, h - 0.3f, Depth - 0.75f);
            Root.AddChild(pipes);
        }
    }

    /// <summary>An inner partition wall between two local points (floor level), with holes measured from 'from'.</summary>
    /// <summary>
    /// An inner partition: a WallT-thick wall centred on the line from..to (two faces, holes cut
    /// through both, reveals between). Ends that meet another partition are run on by half the
    /// thickness so corners close; ends at the module's outer walls are not.
    /// </summary>
    protected void Partition(Vector3 from, Vector3 to, float h, Material mat, params AnnexKit.Hole[] holes)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.Partition");
        var dir = (to - from); dir.Y = 0; dir = dir.Normalized();
        var outN = Vector3.Up.Cross(dir);
        bool AtShell(Vector3 p) => Mathf.Abs(p.X) > Width / 2 - 0.05f || p.Z < 0.3f || p.Z > Depth - 0.05f;
        float e0 = AtShell(from) ? 0 : WallT / 2, e1 = AtShell(to) ? 0 : WallT / 2;
        var a = from - dir * e0 - outN * (WallT / 2);
        var b = to + dir * e1 - outN * (WallT / 2);
        var hs = new AnnexKit.Hole[holes.Length];
        for (int k = 0; k < holes.Length; k++) hs[k] = holes[k] with { At = holes[k].At + e0 };
        Kit.Wall(a, b, h, mat, hs, WallT, 2f, twoSided: true);
    }

    /// <summary>A CB door at a local position; yaw is local (0 = frame along x, passage along z).</summary>
    /// <summary>The module's main wall material (set by <see cref="Shell"/>); door surrounds use it.</summary>
    public Material? WallMat;
    /// <summary>
    /// Thickness of walls that hold doors. CB's door leaves are 0.25 m deep together and its frame
    /// 0.28 m, so a 0.26 m wall hides the leaves as they slide and leaves the frame just proud.
    /// </summary>
    public const float WallT = 0.26f;

    /// <summary>
    /// A CB door at a local position; yaw is local (0 = frame along x, passage along z). Put it on
    /// the centre line of a Partition (or the front wall). pocket/front/back are kept for callers
    /// but no longer build anything.
    /// </summary>
    public DoorNode Door(Vector3 local, float yawDeg = 0, int keycard = 0, string code = "", int big = 0, bool open = false, bool locked = false,
        float pocket = 2.3f, Material? front = null, Material? back = null, float pocketL = -1, float pocketR = -1, int mirrorButton = -1, int noButton = -1)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.Door");
        // No added wall sections: every wall holding a door is a real WallT-thick wall (Partition,
        // the module front) with the door centred in it, so the leaves slide inside the wall and
        // CB's frame stands 1 cm proud of each face, as in CB's rooms.
        var b = ToBlitz(W(local));
        float angle = RootYawDeg + yawDeg;
        var d = new DoorInstance { Level = 0, X = b.X, Y = b.Y, Z = b.Z, Angle = angle, Open = open, Kind = big, Model = big, KeyCard = keycard, Code = code, Locked = locked };
        var at = new System.Numerics.Vector3(b.X, b.Y, b.Z);
        if (big == 1)
        {
            const float RS = ScpcbD.Formats.RMesh.RoomScale;
            d.ButtonPos[0] = at + MapGenerator.RotY(new System.Numerics.Vector3(-432f * RS, 0.7f, 192f * RS), angle);
            d.ButtonPos[1] = at + MapGenerator.RotY(new System.Numerics.Vector3(432f * RS, 0.7f, -192f * RS), angle);
            d.ButtonYaw[0] = 90 + angle; d.ButtonYaw[1] = 270 + angle;
        }
        else
        {
            d.ButtonPos[0] = at + MapGenerator.RotY(new System.Numerics.Vector3(0.6f, 0.7f, -0.1f), angle);
            d.ButtonPos[1] = at + MapGenerator.RotY(new System.Numerics.Vector3(-0.6f, 0.7f, 0.1f), angle);
            d.ButtonYaw[0] = angle; d.ButtonYaw[1] = 180 + angle;
            // a reader that would land on something (a window beside the door): the other side of the frame
            if (mirrorButton == 0) d.ButtonPos[0] = at + MapGenerator.RotY(new System.Numerics.Vector3(-0.6f, 0.7f, -0.1f), angle);
            if (mirrorButton == 1) d.ButtonPos[1] = at + MapGenerator.RotY(new System.Numerics.Vector3(0.6f, 0.7f, 0.1f), angle);
        }
        if (noButton is 0 or 1) d.HasButton[noButton] = false;   // a side with nothing to mount it on
        var dn = Facility.AddRuntimeDoor(d);
        dn.Locked = locked;
        if (local.Z > 0.3f) InnerDoors.Add((local with { Y = 0 }, Mathf.PosMod(yawDeg, 180)));
        return dn;
    }

    /// <summary>Added to the ceiling's height for a SecurityCam: CB's camera base has its top at the camera's own height, so this seats
    /// it on the ceiling (user 2026-12-23: "scp-122's was floating and facing the wrong direction"). Yaw looks along (-sin, -cos): into
    /// the room (+z) is 180, to +x 270, to -x 90. --camaudit checks them all.</summary>
    public const float CamFlush = 0.002f;

    /// <summary>
    /// A ceiling security camera (local position, yaw/pitch/sweep in degrees as SecurityCam takes
    /// them) whose live feed shows on a CB monitor standing at monitorAt, turned monitorYaw. The
    /// feed renders only while the player is in the module.
    /// </summary>
    public SecurityCam CamFeed(Vector3 camAt, float yaw, float pitch, float turn, Vector3 monitorAt, float monitorYaw, int interval = 6, float proud = 0.012f, float size = 1)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.CamFeed");
        var cam = SecurityCam.Create(Vector3.Zero, yaw, pitch, turn);
        Root.AddChild(cam);
        cam.Position = camAt;
        cam.Player = Player;
        cam.Close = () => PlayerInside;
        cam.RenderInterval = interval;
        var feed = new Node3D { Position = monitorAt, RotationDegrees = new Vector3(0, monitorYaw, 0) };
        Root.AddChild(feed);
        const float RS = ScpcbD.Formats.RMesh.RoomScale;
        float scale = RS * 4.5f * 0.4f * 0.7f * size;
        var probe = ModelBuilder.Instantiate(ScpcbD.Core.GamePaths.Resolve(@"GFX\map\monitor.b3d"));
        var box = probe != null ? MeshBox(probe) : new Aabb(-Vector3.One / 2, Vector3.One);
        var mb = box.Size;
        probe?.Free();
        // the model is scaled by scale * K (model units -> metres): stand its lowest point 1 mm on the
        // desk (screenPos is in Blitz units, so /K). It used to rise half its height in the wrong units
        // and sat a quarter of the way into the desk.
        cam.AddScreen(feed, new Vector3(0, -box.Position.Y * scale + 0.0005f, 0), 0, new Vector2(mb.X, mb.Y) * scale * 0.95f * K, scale);
        // CB's monitor.b3d is single-sided (open at the back): draw both faces so it isn't see-through
        foreach (var mi in feed.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh is not QuadMesh))
            for (int si = 0; si < mi.Mesh.GetSurfaceCount(); si++)
                if (mi.GetActiveMaterial(si) is BaseMaterial3D bm)
                {
                    var c = (BaseMaterial3D)bm.Duplicate();
                    c.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                    mi.SetSurfaceOverrideMaterial(si, c);
                }
        // the feed (and its overlay) 1.2 cm proud of the monitor's face, not on it
        foreach (var q in feed.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh is QuadMesh))
            q.Position += new Vector3(0, 0, proud);
        return cam;
    }

    public static Aabb MeshBox(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box : new Aabb(-Vector3.One / 2, Vector3.One);
    }

    public static Vector3 MeshBounds(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box.Size : Vector3.One;
    }

    /// <summary>True while Build runs: keycards placed then are the room's loot (see <see cref="KeyLoot"/>).</summary>
    public bool Building;

    /// <summary>
    /// Keycard loot in an SCP room comes from a pool set by the room's entrance level (user 2026-12-14: "inside scp rooms
    /// only keycard loot pools that depend on the level of access it takes to access the room (Ex. Level 2 Chamber, 75%
    /// chance of a level 2/25% chance of a level 3/5% chance of a level 4)"): weights 75 / 25 / 5 for the room's level,
    /// one above and two above (capped at Level 5). A room with no keycard on its door counts as Level 1.
    /// </summary>
    public static (string name, string temp) KeyLoot(int roomLevel, Random rng)
    {
        int b = Math.Clamp(roomLevel, 1, 5);
        int r = rng.Next(105);
        int lvl = Math.Min(5, r < 75 ? b : r < 100 ? b + 1 : b + 2);
        return ($"Level {lvl} Key Card", "key" + lvl);
    }

    static bool IsLevelCard(string temp) => temp.Length == 4 && temp.StartsWith("key") && temp[3] is >= '0' and <= '5';

    public ItemNode Item(string name, string tempName, Vector3 local)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.Item");
        if (Building && IsLevelCard(tempName)) (name, tempName) = KeyLoot(EntranceKey, Rng);
        var b = ToBlitz(W(local));
        var it = Facility.SpawnItem(name, tempName, b.X, b.Y, b.Z); if (Building && ItemCheck) Placed.Add((Number, it, local)); return it;
    }
    /// <summary>--annex-itemcheck: where each item was laid, to see whether it stayed there (a shelf without a collider lets it through).</summary>
    public static readonly bool ItemCheck = System.Array.IndexOf(ScpcbD.Core.CmdArgs.All, "--annex-itemcheck") >= 0;
    static readonly List<(string num, ItemNode it, Vector3 at)> Placed = new();
    public static void ReportItems(Annex a)
    {
        int bad = 0; foreach (var (num, it, at) in Placed) { if (!GodotObject.IsInstanceValid(it) || a.Modules.Find(m => m.Number == num) is not { } m) continue; var l = m.L(it.GlobalPosition); float off = l.DistanceTo(at); if (off > 0.06f) { bad++; GD.Print($"itemcheck SCP-{num} {it.Data.Name}: laid at {at:0.00}, now {l:0.00} ({off:0.00} m)"); } }
        GD.Print($"itemcheck: {Placed.Count} items laid, {bad} moved");
    }

    /// <summary>An item that lies in a holder: turned to fit it (degrees, local) instead of the random turn items get.</summary>
    protected void Turn(ItemNode i, float yaw) { i.Data.Yaw = RootYawDeg + yaw; i.Rotation = new Vector3(0, Mathf.DegToRad(i.Data.Yaw), 0); }

    /// <summary>A clickable spot: the hand icon shows within range (metres) while in view; click runs act.</summary>
    public Annex.Clickable Click(Vector3 local, float range, Action act, Func<bool>? enabled = null)
    {
        var n = new Node3D { Position = local };
        Root.AddChild(n);
        return A.AddClickable(this, n, range, act, enabled);
    }

    /// <summary>A clickable box (half-extents <paramref name="half"/>, centred on a local position, turned by yaw): looking
    /// anywhere on it within range shows the hand.</summary>
    public Annex.Clickable ClickBox(Vector3 local, Vector3 half, float range, Action act, Func<bool>? enabled = null, float yawDeg = 0)
    {
        var n = new Node3D { Position = local, RotationDegrees = new Vector3(0, yawDeg, 0) };
        Root.AddChild(n);
        var c = A.AddClickable(this, n, range, act, enabled);
        c.Half = half;
        return c;
    }

    // ---------------------------------------------------------------- console screens

    /// <summary>A console's own monitor, live (user 2026-12-23: "make any console that are interactable have something on the
    /// screen so the player is able to see visually what has happened"): the state of what it works, then the last thing done.</summary>
    public sealed class Screen
    {
        internal Label3D L = null!; internal string Title = ""; internal Func<string> State = null!; internal string Last = ""; internal float LastT; internal bool Bad;
        /// <summary>Something was just done here: shown at the foot of the screen for a while.</summary>
        public void Did(string what, bool bad = false) { Last = what; LastT = 12; Bad = bad; Refresh(); }
        internal void Refresh()
        {
            string t = Title + "\n------------------\n" + State() + (LastT > 0 ? "\n\n> " + Last : "");
            if (L.Text != t) L.Text = t;
            var c = LastT > 0 && Bad ? new Color(1f, 0.45f, 0.35f) : LastT > 9 ? new Color(0.85f, 1f, 0.85f) : new Color(0.45f, 0.95f, 0.55f);
            if (L.Modulate != c) L.Modulate = c;
        }
    }
    readonly List<Screen> _screens = new();
    internal void TickScreens(float dt)
    {
        if (_screens.Count == 0 || Players.NearestDistance(Root.GlobalPosition) > 45) return;
        foreach (var s in _screens) { s.LastT = Mathf.Max(0, s.LastT - dt); s.Refresh(); }
    }
    public IEnumerable<Label3D> ScreenLabels => _screens.Select(s => s.L);
    public IEnumerable<string> ScreenTexts => _screens.Select(s => s.L.Text);

    /// <summary>The screen of the monitor on a "console" model standing at a local position and yaw: 19 characters by 8 lines.</summary>
    protected Screen ConsoleScreen(Vector3 console, float yawDeg, string title, Func<string> state)
    {
        // CB's monitor.x: its glass is 0.475 x 0.395 m, 0.328 above the foot and 0.075 in front; on the console it stands at (0.55, 1.1, 0.3), turned round
        var at = console + new Vector3(0.546f + 0.212f, 1.428f, 0.2205f).Rotated(Vector3.Up, Mathf.DegToRad(yawDeg));
        const float px = 0.0007f;
        var l = new Label3D
        {
            Name = "ConsoleScreen", Position = at, RotationDegrees = new Vector3(0, yawDeg + 180, 0), PixelSize = px, FontSize = 54, OutlineSize = 0, Shaded = false, DoubleSided = false,
            Width = 0.44f / px, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, AlphaCut = Label3D.AlphaCutMode.Discard,
        };
        if (AnnexPlates.Courier is { } f) l.Font = f;
        Root.AddChild(l);
        var s = new Screen { L = l, Title = title, State = state, Last = "" }; _screens.Add(s);
        return s;
    }

    /// <summary>The control panels in this room: a display on the wall that comes up across the screen when it's used (PanelBoard.cs).</summary>
    public readonly List<PanelBoard> Boards = new(); public PlayerController PanelUser => Player;
    protected PanelBoard Board(Vector3 at, float yaw, float width, Func<PanelView> view, Action<int> press)
    {
        var b = PanelBoard.Make(this, Boards.Count, at, yaw, width, view, press); Boards.Add(b); Root.AddChild(b); WallMount(b, Number + " panel"); var o = new Vector3(0, 0, 0.12f).Rotated(Vector3.Up, Mathf.DegToRad(yaw)); ClickBox(at + o, new Vector3(width / 2, width * 0.32f, 0.08f), 2.2f, b.Use, null, yaw); return b;
    }

    /// <summary>What a lock says to somebody carrying its key but not holding it.</summary>
    protected bool KeyInPocket(string temp) => Inv.Slots.Any(i => i?.Data.TempName == temp);

    public Annex.Clickable Click(Node3D node, float range, Action act, Func<bool>? enabled = null) => A.AddClickable(this, node, range, act, enabled);

    /// <summary>A readable document item lying at a local position (registered with its text).</summary>
    public ItemNode Doc(string name, string text, Vector3 local)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.Doc");
        AnnexItems.Doc(name, text);
        // documents never lie on the floor (user rule 2026-12-12): one placed low gets a wall shelf (side or front
        // wall, clear of the entrance) or else a small side table, and sits on that
        if (local.Y < 0.3f) local = DocStand(local);
        if (Building) _firstDoc ??= local;
        return Item(name, "adoc", local);
    }

    static StandardMaterial3D? _leafCard;
    /// <summary>The foliage card material (leaf038.png, crossed alpha quads).</summary>
    protected static StandardMaterial3D LeafCard => _leafCard ??= new StandardMaterial3D
    {
        AlbedoTexture = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("leaf038.png")), Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
        AlphaScissorThreshold = 0.5f, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.75f,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    /// <summary>A clump of leaves: three crossed foliage cards.</summary>
    protected void LeafClump(Vector3 at, float size, System.Random rng)
    {
        for (int k = 0; k < 3; k++)
            AnnexMesh.Inst(new QuadMesh { Size = new Vector2(size, size) }, LeafCard, Root, at,
                new Vector3((float)rng.NextDouble() * 40 - 20, k * 60 + (float)rng.NextDouble() * 20, (float)rng.NextDouble() * 30 - 15));
    }

    /// <summary>A tree: a leaning trunk with flared roots (CB forest bark), limbs forking into branches, leaf clumps
    /// at the tips; capped below 'ceiling'. Solid trunk. Returns the branch tips (for vines, fruit, ropes).</summary>
    protected List<Vector3> Tree(Vector3 basePt, float trunkH, int seed, float ceiling, float limb = 0.9f, float r0 = 0.24f, int limbs = 4)
    {
        var bark = AnnexKit.Mat("tree1.jpg");
        var rng = new System.Random(seed);
        float R() => (float)rng.NextDouble();
        var tips = new List<Vector3>();
        var pts = new[] { basePt, basePt + new Vector3(R() * 0.12f - 0.06f, trunkH * 0.36f, R() * 0.12f - 0.06f), basePt + new Vector3(R() * 0.14f - 0.07f, trunkH * 0.72f, R() * 0.14f - 0.07f), basePt + new Vector3(R() * 0.1f - 0.05f, trunkH, R() * 0.1f - 0.05f) };
        AnnexMesh.Tube(Root, pts, t => r0 * (1 - t * 0.42f) + (t < 0.12f ? (0.12f - t) * r0 * 5 : 0), bark, 24, 14);
        Kit.Collider(basePt + Vector3.Up * trunkH / 2, new Vector3(r0 * 2, trunkH, r0 * 2));
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Tau / 6 + R() * 0.5f;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            AnnexMesh.Tube(Root, new[] { basePt + Vector3.Up * 0.3f + d * r0 * 0.5f, basePt + d * r0 * 1.7f + Vector3.Up * 0.04f, basePt + d * (r0 * 3.4f + R() * 0.4f) - Vector3.Up * 0.05f }, t => r0 * 0.46f * (1 - t * 0.85f), bark, 10, 8);
        }
        void Branch(Vector3 from, Vector3 dir, float len, float r, int depth)
        {
            var mid = from + dir * len * 0.5f + new Vector3(R() - 0.5f, R() * 0.3f, R() - 0.5f) * len * 0.25f;
            var to = from + dir * len + new Vector3(R() - 0.5f, 0, R() - 0.5f) * len * 0.15f;
            if (to.Y > ceiling - 0.3f) to.Y = ceiling - 0.3f;
            AnnexMesh.Tube(Root, new[] { from, mid, to }, t => r * (1 - t * 0.45f), bark, 8, depth > 1 ? 10 : 6);
            if (depth == 0) { LeafClump(to, 0.9f + R() * 0.4f, rng); tips.Add(to); return; }
            int kids = depth == 2 ? 3 : 2 + rng.Next(2);
            for (int k = 0; k < kids; k++) Branch(to, (dir + new Vector3(R() - 0.5f, R() * 0.6f - 0.1f, R() - 0.5f) * 1.1f).Normalized(), len * 0.68f, r * 0.6f, depth - 1);
            if (depth == 1) LeafClump(to + Vector3.Up * 0.1f, 1.1f, rng);
        }
        var top = pts[^1];
        for (int b = 0; b < limbs; b++)
        {
            float a = b * Mathf.Tau / limbs + 0.4f + R() * 0.4f;
            Branch(top - Vector3.Up * (b * 0.18f), new Vector3(Mathf.Cos(a), 0.75f + R() * 0.3f, Mathf.Sin(a)).Normalized(), limb, r0 * 0.42f, 2);
        }
        LeafClump(top + Vector3.Up * 0.5f, 1.4f, rng);
        return tips;
    }

    readonly List<(Vector3 at, float top)> _docStands = new();

    Vector3 DocStand(Vector3 l)
    {
        float hw = Width / 2;
        foreach (var (at, top) in _docStands)
            if (new Vector2(at.X - l.X, at.Z - l.Z).Length() < 0.5f) return new Vector3(at.X + (l.X - at.X) * 0.3f, top + 0.012f, at.Z + (l.Z - at.Z) * 0.3f);
        var wood = AnnexMesh.Solid(new Color(0.42f, 0.3f, 0.18f), 0.8f);
        var steel = AnnexMesh.Solid(new Color(0.45f, 0.46f, 0.48f), 0.5f, 0.6f);
        float side = hw - Mathf.Abs(l.X);
        if (side < 0.9f)
        {
            // a shelf on the side wall at waist-chest height, on two brackets
            float sx = Mathf.Sign(l.X);
            var c = new Vector3(sx * (hw - 0.16f), 1.0f, Mathf.Clamp(l.Z, WallT + 0.5f, Depth - 0.5f));
            Kit.Box(c, new Vector3(0.3f, 0.03f, 0.6f), wood, 1f, true);
            foreach (float dz in new[] { -0.22f, 0.22f }) Kit.Box(c + new Vector3(sx * 0.07f, -0.08f, dz), new Vector3(0.16f, 0.13f, 0.02f), steel, 1f, false);
            _docStands.Add((c, c.Y + 0.015f));
            return new Vector3(c.X, c.Y + 0.027f, c.Z);
        }
        if (l.Z < WallT + 0.9f && Mathf.Abs(l.X) > Annex.DoorHoleW / 2 + 0.5f)
        {
            // a shelf on the front wall, beside (not over) the entrance
            var c = new Vector3(l.X, 1.0f, WallT + 0.16f);
            Kit.Box(c, new Vector3(0.6f, 0.03f, 0.3f), wood, 1f, true);
            foreach (float dx in new[] { -0.22f, 0.22f }) Kit.Box(c + new Vector3(dx, -0.08f, -0.07f), new Vector3(0.02f, 0.13f, 0.16f), steel, 1f, false);
            _docStands.Add((c, c.Y + 0.015f));
            return new Vector3(c.X, c.Y + 0.027f, c.Z);
        }
        // otherwise a small side table where it was going to lie
        var t = new Vector3(l.X, 0.72f, l.Z);
        Kit.Box(t, new Vector3(0.55f, 0.03f, 0.42f), wood, 1f, true);
        foreach (var (dx, dz) in new[] { (-0.24f, -0.17f), (-0.24f, 0.17f), (0.24f, -0.17f), (0.24f, 0.17f) })
            Kit.Cylinder(new Vector3(l.X + dx, 0.352f, l.Z + dz), 0.015f, 0.704f, steel, false);
        Kit.Collider(new Vector3(l.X, 0.36f, l.Z), new Vector3(0.55f, 0.72f, 0.42f));
        _docStands.Add((t, t.Y + 0.015f));
        return new Vector3(t.X, t.Y + 0.027f, t.Z);
    }

    /// <summary>An annex model (AnnexModels) at a local position and yaw, optionally solid.</summary>
    protected Node3D Model(string name, Vector3 at, float yawDeg = 0, bool collide = false, float scale = 1f)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.Model");
        var m = AnnexModels.Make(name)!;
        m.Position = at; m.RotationDegrees = new Vector3(0, yawDeg, 0); m.Scale = Vector3.One * scale; if (Annex.NameProps) m.SetMeta(Sn.Of("prop"), name);
        using (ScpcbD.Core.LoadProf.T("Mod.Enter")) Root.AddChild(m);
        if (collide) using (ScpcbD.Core.LoadProf.T("Mod.Collide")) AnnexMesh.Collide(m);
        // any bed can be rested on (SCP-072's card, user 2026-12-14: a Rest action on beds facility-wide)
        if (name == "bed" && !Annex.PhotoMode) AnnexRest.Register(this, m, at + new Vector3(0, 0.62f, 0.45f).Rotated(Vector3.Up, Mathf.DegToRad(yawDeg)), yawDeg);   // head on the pillow (+z)
        return m;
    }

    /// <summary>A human NPC standing at a local position, facing a local yaw (0 = toward local -z).</summary>
    public ScpcbD.World.Npcs.NpcHuman Human(ScpcbD.World.Npcs.NpcHuman.Kind kind, Vector3 local, float yawDeg = 0, string? name = null)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.Human");
        var n = new ScpcbD.World.Npcs.NpcHuman { Type = kind, Name = name ?? kind.ToString(), Player = Player, Facility = Facility, ProcessMode = Node.ProcessModeEnum.Pausable };
        A.AddChild(n);
        n.PlaceAt(ToBlitz(W(local + Vector3.Up * 0.7f)));
        n.Yaw = RootYawDeg + yawDeg;
        if (name != null) n.DisplayName = name;
        A.Humans.Add(n);
        return n;
    }

    /// <summary>A dead human lying at a local position.</summary>
    public ScpcbD.World.Npcs.NpcHuman Corpse(ScpcbD.World.Npcs.NpcHuman.Kind kind, Vector3 local, float yawDeg = 0, string? name = null)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Mod.Corpse");
        var n = Human(kind, local, yawDeg, name);
        n.SetFrame(19); n.State = 8; n.CurrSpeed = 0; n.IsDead = true;
        return n;
    }

    /// <summary>NPC yaw (Blitz degrees, Godot-forward convention) that faces from one world point toward another.</summary>
    public static float YawToward(Vector3 fromWorld, Vector3 toWorld) { var d = toWorld - fromWorld; return Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z)); }

    public static void Say(string text, float seconds = 6f) => Messages.Show(text, 70 * seconds);
    /// <summary>The intercom: every player reads it.</summary>
    public static void SayAll(string text, float seconds = 6f) => Messages.ShowAll(text, 70 * seconds);

    /// <summary>Co-op: something made once the room was built (a new body for a figure, a thrown ball): a joined player's machine
    /// doesn't have it, so the host sends it to them, where it goes and until it's freed.</summary>
    protected T Sent<T>(T n) where T : Node3D { if (!Building && !AnnexRoomSync.Spawned.Contains(n)) AnnexRoomSync.Spawned.Add(n); return n; }

    /// <summary>A message something in the world gives off (an NPC's shout, an SCP doing something): shown only
    /// when the player is within <paramref name="range"/> metres of it (user 2026-12-11).</summary>
    public void SayNear(Vector3 worldPos, string text, float seconds = 6f, float range = MsgRange)
    {
        if (Player.GlobalPosition.DistanceTo(worldPos) <= Mathf.Min(range, MsgRange)) Say(text, seconds);   // never past MsgRange (user 2026-12-14: only very close)
    }
    public void SayNear(Node3D from, string text, float seconds = 6f, float range = MsgRange)
    {
        if (GodotObject.IsInstanceValid(from)) SayNear(from.GlobalPosition, text, seconds, range);
    }
    /// <summary>How near the player has to be for a broadcast message to show (metres).</summary>
    public const float MsgRange = 5f;

    public Sfx3D Sound(string cbPath, Vector3 local, float range = 10f, float volume = 1f)
    {
        var n = new Node3D { Position = local };
        Root.AddChild(n);
        var p = Sfx.Play3D(n, cbPath, range, volume);
        // the spot goes with its sound (node census, user 2026-12-21: every sound left its empty Node3D behind - SCP-042's
        // hooves alone ~90 a minute). By the clip's length too (allowing for callers slowing it to 0.4x), in case it never reports finishing
        if (p == null) n.QueueFree();
        else
        {
            p.Finished += n.QueueFree;
            double len = p.Stream?.GetLength() ?? 0;
            n.GetTree().CreateTimer((len > 0 ? len / 0.4 : 10) + 2, false).Timeout += () => { if (GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion()) n.QueueFree(); };
        }
        return new Sfx3D(n, p);
    }

    public readonly record struct Sfx3D(Node3D Node, AudioStreamPlayer3D? Player);

    /// <summary>A looping 3D sound at a local spot (returns the player so modules can fade it).</summary>
    /// <summary>A looping sound heard through walls: behind a wall or a shut door it loses 20 dB and its edge (each machine for its own
    /// ears, so Tick and JoinerTick both call Hear). Db is how loud it is in the open; change it as you like.</summary>
    protected sealed class Heard
    {
        public readonly AudioStreamPlayer3D? S; public float Db; public bool Behind { get; private set; } float _w = -1, _t; bool _near;   // (_near: in the same chamber, on the other side of its window or inner door: heard, but softer)
        public Heard(AudioStreamPlayer3D? s, float db) { S = s; Db = db; }
        public void Play(bool on) { if (S == null || S.Playing == on) return; if (on) S.Play(); else S.Stop(); }
        public void Hear(AnnexModule m, float dt)
        {
            if (S == null || !S.Playing) { _w = -1; return; } if ((_t -= dt) < 0 || _w < 0) { _t = 0.2f; Behind = m.WallBetween(S.GlobalPosition); _near = m.Root.GetViewport()?.GetCamera3D() is { } c && m.InsideLocal(m.L(c.GlobalPosition)); }
            float to = Behind ? _near ? 0.3f : 1 : 0; _w = _w < 0 ? to : Mathf.MoveToward(_w, to, dt * 4); S.VolumeDb = Db - 20 * _w; S.AttenuationFilterCutoffHz = Mathf.Lerp(5000, 600, _w);
        }
    }
    /// <summary>A wall or a shut door between this machine's listener and a spot.</summary>
    protected bool WallBetween(Vector3 at) => Root.GetViewport()?.GetCamera3D() is { } c && Ray.Hits(A.GetWorld3D().DirectSpaceState, c.GlobalPosition, at, 1 | DoorNode.DoorLayer);
    public AudioStreamPlayer3D? Loop(string cbPath, Vector3 local, float rangeBlitz = 10f, float volumeDb = 0)
    {
        var stream = Sfx.Get(cbPath);
        if (stream == null) return null;
        stream = (AudioStream)stream.Duplicate();
        if (stream is AudioStreamOggVorbis ogg) ogg.Loop = true;
        else if (stream is AudioStreamWav wav) { wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward; wav.LoopEnd = (int)(wav.GetLength() * wav.MixRate); }
        var p = new AudioStreamPlayer3D { Stream = stream, Position = local, MaxDistance = rangeBlitz * K, UnitSize = 2f, VolumeDb = volumeDb, Autoplay = true };
        Root.AddChild(p);
        return p;
    }
}
