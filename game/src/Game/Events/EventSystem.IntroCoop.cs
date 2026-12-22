using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.Sim.Map;
using ScpcbD.World.Npcs;
using ScpcbD.Annex;
using ScpcbD.Formats;

namespace ScpcbD.Game.Events;

/// <summary>
/// The co-op intro (user 2026-12-21, the lobby's INTRO box): the host wakes in CB's cell and every other player in a
/// cell of their own along the same row. The guards wait at the cells until everyone has loaded in; when they open the
/// host's cell, all the others open too and the players follow the escort to the test chamber. Anyone who strays too
/// far from the guards is shot at once and comes back, with whoever else died in the intro, in SCP-173's chamber when
/// the intro is over (the vent drop). The intro itself stays the host's: the escort, Franklin and the blackout all
/// follow the host (EventFocus), and the others are carried along at the end.
/// </summary>
public partial class EventSystem
{
    /// <summary>GameRoot (the host): back to life if dead, then to SCP-173's chamber in the start room.</summary>
    public static System.Action<PlayerController>? IntroRespawn;
    /// <summary>GameRoot (the host): every lobby member has loaded in. The guards wait at the cells until then.</summary>
    public static System.Func<bool>? IntroAllIn;

    readonly HashSet<PlayerController> _introPlaced = new(), _introShot = new(), _introWarned = new();
    readonly Dictionary<PlayerController, int> _introAway = new();
    readonly HashSet<(NpcHuman, PlayerController)> _introNoBump = new();
    bool _cellsOpen, _introEscort, _introWaitSaid;
    int _introWaitTicks;

    const float IntroLeashWarn = 5.5f, IntroLeash = 8f;   // CB units from the nearer guard (Ulgrin comes after the host at 5.5)
    const int IntroWaitMax = 70 * 90;                      // the guards wait at most 90 s for players still loading
    /// <summary>The cells, by player slot: the host's (CB's), then its neighbours in the same row (blitz, west of the room).</summary>
    static readonly float[] IntroCellX = { 4096, 3584, 4608, 3072 };

    EventInstance? IntroEvent => _introDone ? null : _events.Find(x => x.Name == "173");

    /// <summary>Where a player joining now starts: a cell of their own, while the guards haven't opened them yet.</summary>
    public (Vector3 pos, float yaw)? IntroCell(int slot)
    {
        if (_cellsOpen || IntroEvent is not { } e) return null;
        var r = e.Room;
        // on the bed, where CB's waking up starts (user 2026-12-21: joiners stood mid-cell for a moment first)
        float dx = (IntroCellX[0] - IntroCellX[slot % IntroCellX.Length]) * RS;
        return (Units.FromBlitz(r.X - (3224 + 1024) * RS + dx, 0.3f, r.Z + 8 * RS), 0f);
    }

    /// <summary>Test log: where an intro Class-D is (room-relative) and what it's doing.</summary>
    public string IntroD(int i) => _in[i] is { } n && IsInstanceValid(n) && IntroEvent is { } e ? $"{n.B.X - e.Room.X:0.0},{n.B.Z - e.Room.Z:0.0} st{n.State}" : "-";

    /// <summary>The intro is still on (the cell block, the escort or the test chamber).</summary>
    public bool IntroRunning => IntroEvent != null;

    IEnumerable<PlayerController> IntroOthers() => Players.All.Where(p => p != Player && Players.Usable(p, false));

    bool _hostDeathSaid, _introHostKilled;

    /// <summary>
    /// Who the intro is about: the host - and, once the host has died in it, a living player still in it, so the
    /// others can finish it (user 2026-12-21; it used to end for everyone). Kept on that player while they live; the
    /// one nearest the guards next. With nobody left alive in it, the host again (Intro173's death check ends it).
    /// </summary>
    PlayerController IntroSubject(EventInstance e, PlayerController host)
    {
        if (_introDone) return host;
        if (host.KillTimer >= 0) return IntroLeader(e, host);
        if (_eventOwner.TryGetValue(e, out var o) && o != host && Players.Usable(o, true)) return o;
        var centre = new Vector3(e.Room.X, 0, e.Room.Z);
        var guard = _in[3] is { } u && IsInstanceValid(u) ? u.B : centre;
        var next = Players.All.Where(p => p != host && Players.Usable(p, true) && Flat(B(p.GlobalPosition), centre) < 60)
            .OrderBy(p => Flat(B(p.GlobalPosition), guard)).FirstOrDefault();
        if (next == null) return host;
        _eventOwner[e] = next;
        GD.Print($"[intro] the host is dead: the intro goes on with player {next.Slot}");
        if (!_hostDeathSaid)
        {
            _hostDeathSaid = true;
            _introShot.Add(host);   // comes to in SCP-173's chamber with the others when the test is over (IntroCoopOver)
            using (Players.FocusOn(host)) Messages.Show("You'll come to in SCP-173's chamber when the test is over.", 70 * 8);
        }
        return next;
    }

    /// <summary>
    /// The host alive: who the guards take out (user 2026-12-21: the host had to step out of their cell first). Until
    /// the cells open, the host; then the first player out of their own cell leads, and the intro stays with them
    /// (the corridor, the chamber) while they live - the others, the host included, keep with the guards or are shot.
    /// </summary>
    PlayerController IntroLeader(EventInstance e, PlayerController host)
    {
        if (!_cellsOpen) return host;
        if (_eventOwner.TryGetValue(e, out var o) && Players.Usable(o, true) && (o == host || Players.All.Contains(o))
            && (e.State3 >= 700 || e.State3 == 0 || OutOfCell(e.Room, o))) return o;
        if (e.State3 > 0 && e.State3 < 700)
            foreach (var p in Players.All)
                if (Players.Usable(p, true) && OutOfCell(e.Room, p))
                {
                    if (_eventOwner.GetValueOrDefault(e) != p) GD.Print($"[intro] player {p.Slot} is first out of their cell: the guards take them");
                    return _eventOwner[e] = p;
                }
        return o != null && Players.Usable(o, true) ? o : host;
    }

    /// <summary>Out of their own cell (CB: 1.5 from the cell's middle).</summary>
    bool OutOfCell(RoomInstance r, PlayerController p)
    {
        var pc = B(p.GlobalPosition) + new Vector3(0, 0.3f, 0);
        return new Vector2(pc.X - (r.X - IntroCellX[p.Slot % IntroCellX.Length] * RS), pc.Z - (r.Z + 192 * RS)).Length() > 1.5f;
    }

    /// <summary>The guards may open the cells: everyone has loaded in (or they've waited long enough).</summary>
    bool IntroCellsMayOpen()
    {
        if (!Players.Multi && IntroAllIn == null) return true;
        if (IntroAllIn?.Invoke() ?? true) return true;
        if (++_introWaitTicks >= IntroWaitMax) { GD.Print("[intro] the guards stop waiting for the players still loading"); return true; }
        if (!_introWaitSaid) { _introWaitSaid = true; Messages.Show("The guards are waiting for the others to wake up.", 70 * 5); GD.Print("[intro] waiting for everyone to load in"); }
        return false;
    }

    /// <summary>The host's cell is open: everyone else's opens with it.</summary>
    void IntroCellsOpen(RoomInstance r)
    {
        _cellsOpen = true;
        foreach (var p in IntroOthers())
        {
            float cx = r.X - IntroCellX[p.Slot % IntroCellX.Length] * RS, cz = r.Z + 528 * RS;
            var d = Facility.Layout.Doors.FirstOrDefault(d => d.Room == r && Mathf.Abs(d.X - cx) < 0.05f && Mathf.Abs(d.Z - cz) < 0.05f);
            if (d != null && Facility.DoorFor(d) is { Open: false } dn) { dn.Locked = false; dn.Use(null, false); dn.Locked = true; }
            GD.Print($"[intro] player {p.Slot}'s cell opened{(d == null ? " (NO DOOR FOUND)" : "")}");
        }
    }

    Node3D? _introCells;

    /// <summary>
    /// CB models only the player's cell: the other cell doors in the block open onto nothing. The co-op intro's cells
    /// (slots 1-3) are built behind their doors here, on every machine (the joiners from JoinerIntroCells): copies of
    /// the host's cell, cut out of CB's own room mesh (user 2026-12-21: "model the d-class cells the same as the host's
    /// room") - walls, floor, ceiling, bed, desk and props, with its collision - and moved along the row. The cell
    /// inside is x -4320..-3872, z -96..511 (RS); the front wall's inner face (511) comes too, its corridor face (544)
    /// doesn't, as every cell door already has that.
    /// </summary>
    void BuildIntroCells(RoomInstance r)
    {
        if (_introCells != null) return;
        _introCells = new Node3D { Name = "IntroCoopCells" };
        AddChild(_introCells);
        if (Facility.GetRMesh(r.Template) is { } rm)
        {
            for (int slot = 1; slot < IntroCellX.Length; slot++)
            {
                var cell = CellCopy(rm, IntroCellX[0] - IntroCellX[slot]);
                var node = RMeshBuilder.Build(cell, GamePaths.Resolve(r.Template.MeshPath), $"IntroCell{slot}");
                node.Name = $"IntroCell{slot}";
                node.Position = Units.FromBlitz(r.X, r.Y, r.Z);
                node.Rotation = new Vector3(0, Mathf.DegToRad(r.Angle), 0);
                _introCells.AddChild(node);
                if (slot == 1) GD.Print($"[intro] co-op cell copied from the host's: {cell.Surfaces.Sum(s => s.Indices.Length / 3)} triangles, {cell.CollisionSurfaces.Sum(s => s.Indices.Length / 3)} collision, {cell.Entities.Count} props ({string.Join(",", cell.Entities.Select(x => x.Path ?? x.Kind))})");
            }
            var lk = new AnnexKit(_introCells);
            for (int slot = 1; slot < IntroCellX.Length; slot++)
                lk.Light(new Vector3((r.X - IntroCellX[slot] * RS) * Units.BlitzToMeters, 384 * RS * Units.BlitzToMeters - 0.05f, -(r.Z + 200 * RS) * Units.BlitzToMeters), new Color(1f, 0.96f, 0.88f), 0.9f, 6f);
            GD.Print("[intro] co-op cells built");
            return;
        }
        GD.Print("[intro] no room mesh for the cells: built from boxes");
        var kit = new AnnexKit(_introCells);
        var wall = AnnexKit.Mat("whitewall.jpg"); var floor = AnnexKit.Mat("tilefloor.jpg"); var ceil = AnnexKit.Mat("ceiling.jpg");
        var metal = AnnexKit.Mat("metal.jpg", new Color(0.32f, 0.32f, 0.34f)); var sheet = AnnexKit.Mat("white.jpg", new Color(0.62f, 0.64f, 0.66f));
        var desk = AnnexKit.Mat("bed-table.jpg");
        const float M = Units.BlitzToMeters;
        float X(float rsx) => (r.X + rsx * RS) * M;        // room-relative RS -> Godot metres
        float Z(float rsz) => -(r.Z + rsz * RS) * M;
        float H(float rsy) => rsy * RS * M;
        for (int slot = 1; slot < IntroCellX.Length; slot++)
        {
            float cx = -IntroCellX[slot];
            // the front (door) wall is Godot -z (blitz +z): side 0
            var open = new AnnexKit.Openings().Door(0, X(cx), H(168), H(300));
            kit.Room(X(cx - 224), Z(511), X(cx + 224), Z(-96), 0, H(384), floor, wall, ceil, open, wallTile: 2.5f, floorTile: 1.5f);
            kit.Slab(X(cx - 84), Z(543), X(cx + 84), Z(511), 0, floor, true, 1.5f);   // the threshold, up to the corridor's floor
            // the bunk: a metal frame and a mattress along the west wall, its head at the back
            kit.Box(new Vector3(X(cx - 224 + 64), H(52), Z(-96 + 150)), new Vector3(H(124), H(104), H(296)), metal);
            kit.Box(new Vector3(X(cx - 224 + 64), H(116), Z(-96 + 150)), new Vector3(H(116), H(24), H(286)), sheet, collide: false);
            // a desk slab on the east wall
            kit.Box(new Vector3(X(cx + 224 - 48), H(150), Z(150)), new Vector3(H(92), H(12), H(200)), desk);
            kit.Light(new Vector3(X(cx), H(384) - 0.05f, Z(200)), new Color(1f, 0.96f, 0.88f), 0.9f, 6f);
        }
        GD.Print("[intro] co-op cells built");
    }

    /// <summary>The host's cell out of room 173's mesh (raw rmesh units), moved <paramref name="dx"/> along x: triangles
    /// with every corner in the cell, and the props in it (its lights are the cells' own, set by BuildIntroCells).</summary>
    static RMesh CellCopy(RMesh m, float dx)
    {
        // the cell's floor and ceiling are single pieces reaching 256 to each side and from z -128 (the ceiling to the
        // corridor face, 544); the rest stops short of the front wall's corridor side, which every cell door has already
        static bool InBox(System.Numerics.Vector3 p) => p.X > -4096 - 262 && p.X < -4096 + 262 && p.Z > -134 && p.Z < 550 && p.Y > -30 && p.Y < 420;
        static bool In(System.Numerics.Vector3 p) => InBox(p) && p.Z < 522;
        // the doorway through the front wall: its sides (x -4192, -4000) and the lintel's underside, 512..544 deep - some
        // cells' openings in CB's wall have none (user 2026-12-21: "clear door gaps on two of the players")
        static bool Jamb(System.Numerics.Vector3 p) => p.Z > 506 && p.Z < 550 && p.Y > -2 && p.Y < 330 && p.X > -4194 && p.X < -3998;
        static bool JambFace(System.Numerics.Vector3 a, System.Numerics.Vector3 b, System.Numerics.Vector3 c)
            => Jamb(a) && Jamb(b) && Jamb(c) && ((a.X == b.X && b.X == c.X && (System.Math.Abs(a.X + 4192) < 1 || System.Math.Abs(a.X + 4000) < 1)) || (a.Y == b.Y && b.Y == c.Y && a.Y > 300));
        static bool Keep(System.Numerics.Vector3 a, System.Numerics.Vector3 b, System.Numerics.Vector3 c)
            => (In(a) && In(b) && In(c)) || (InBox(a) && InBox(b) && InBox(c) && a.Y == b.Y && b.Y == c.Y && (a.Y == 0 || a.Y == 384)) || JambFace(a, b, c);
        // what the room has already, by triangle centre: a doorway side that's there at this cell isn't laid twice
        var have = new HashSet<(int, int, int)>();
        static (int, int, int) Key(System.Numerics.Vector3 a, System.Numerics.Vector3 b, System.Numerics.Vector3 c) { var m = (a + b + c) / 3; return ((int)System.MathF.Round(m.X), (int)System.MathF.Round(m.Y), (int)System.MathF.Round(m.Z)); }
        foreach (var s in m.Surfaces)
            for (int i = 0; i + 2 < s.Indices.Length; i += 3) have.Add(Key(s.Positions[s.Indices[i]], s.Positions[s.Indices[i + 1]], s.Positions[s.Indices[i + 2]]));
        bool Already(System.Numerics.Vector3 a, System.Numerics.Vector3 b, System.Numerics.Vector3 c) => JambFace(a, b, c) && have.Contains(Key(a + new System.Numerics.Vector3(dx, 0, 0), b + new System.Numerics.Vector3(dx, 0, 0), c + new System.Numerics.Vector3(dx, 0, 0)));
        var mv = new System.Numerics.Vector3(dx, 0, 0);
        var o = new RMesh();
        // what CB's mesh already draws where this cell is (user 2026-12-21: "now the doorway is z-fighting"): the front
        // wall's inner face (z 505..515) and the floor (y 0), so a piece is only added where the room has a hole
        var front = new List<(System.Numerics.Vector2, System.Numerics.Vector2, System.Numerics.Vector2)>();
        var floor = new List<(System.Numerics.Vector2, System.Numerics.Vector2, System.Numerics.Vector2)>();
        foreach (var s in m.Surfaces)
            for (int i = 0; i + 2 < s.Indices.Length; i += 3)
            {
                var (a, b, c) = (s.Positions[s.Indices[i]], s.Positions[s.Indices[i + 1]], s.Positions[s.Indices[i + 2]]);
                if (a.Z > 505 && a.Z < 515 && b.Z > 505 && b.Z < 515 && c.Z > 505 && c.Z < 515) front.Add((new(a.X, a.Y), new(b.X, b.Y), new(c.X, c.Y)));
                if (a.Y == 0 && b.Y == 0 && c.Y == 0) floor.Add((new(a.X, a.Z), new(b.X, b.Z), new(c.X, c.Z)));
            }
        static bool InTri(System.Numerics.Vector2 p, (System.Numerics.Vector2 a, System.Numerics.Vector2 b, System.Numerics.Vector2 c) t)
        {
            float C(System.Numerics.Vector2 u, System.Numerics.Vector2 v, System.Numerics.Vector2 w) => (v.X - u.X) * (w.Y - u.Y) - (v.Y - u.Y) * (w.X - u.X);
            float d1 = C(t.a, t.b, p), d2 = C(t.b, t.c, p), d3 = C(t.c, t.a, p);
            return !((d1 < -0.01f || d2 < -0.01f || d3 < -0.01f) && (d1 > 0.01f || d2 > 0.01f || d3 > 0.01f));
        }
        bool FrontHas(float x, float y) => front.Any(t => InTri(new(x, y), t));
        bool FloorHas(float x, float z) => floor.Any(t => InTri(new(x, z), t));
        // the stretches of the cell's front face (x, host's frame) that the room leaves open at this cell, at every height
        var open = new List<(float, float)>();
        float? from = null;
        for (float x = -4320; x <= -3872 + 0.1f; x += 4)
        {
            bool hole = new[] { 30f, 150f, 290f }.All(y => !FrontHas(x + 2 + dx, y));   // under the lintel strip (320..384, along the whole row)
            if (hole && from == null) from = x;
            if ((!hole || x + 4 > -3872 + 0.1f) && from != null) { open.Add((from.Value, hole ? -3872 : x)); from = null; }
        }
        foreach (var s in m.Surfaces)
        {
            var idx = new List<int>();
            for (int i = 0; i + 2 < s.Indices.Length; i += 3)
            {
                var (pa, pb, pc) = (s.Positions[s.Indices[i]], s.Positions[s.Indices[i + 1]], s.Positions[s.Indices[i + 2]]);
                if (Keep(pa, pb, pc) && !Already(pa, pb, pc)) { idx.Add(s.Indices[i]); idx.Add(s.Indices[i + 1]); idx.Add(s.Indices[i + 2]); }
                else if (CmdArgs.All.Contains("--cellcutlog") && System.Math.Max(pa.X, System.Math.Max(pb.X, pc.X)) > -4300 && System.Math.Min(pa.X, System.Math.Min(pb.X, pc.X)) < -3900 && System.Math.Max(pa.Z, System.Math.Max(pb.Z, pc.Z)) > -80 && System.Math.Min(pa.Z, System.Math.Min(pb.Z, pc.Z)) < 500 && System.Math.Min(pa.Y, System.Math.Min(pb.Y, pc.Y)) < 420 && System.Math.Max(pa.Y, System.Math.Max(pb.Y, pc.Y)) > -30) { var mn = System.Numerics.Vector3.Min(pa, System.Numerics.Vector3.Min(pb, pc)); var mx = System.Numerics.Vector3.Max(pa, System.Numerics.Vector3.Max(pb, pc)); GD.Print($"cellcut {s.Textures[0] ?? s.Textures[1]} ({mn.X:0},{mn.Y:0},{mn.Z:0})..({mx.X:0},{mx.Y:0},{mx.Z:0})"); }
            }
            if (idx.Count > 0)
                o.Surfaces.Add(new RMeshSurface { TextureFlags = s.TextureFlags, Textures = s.Textures, Positions = s.Positions.Select(p => p + mv).ToArray(), Uv0 = s.Uv0, Uv1 = s.Uv1, Colors = s.Colors, Indices = idx.ToArray() });
            foreach (var (x0, x1) in open) if (FrontClip(s, mv, x0, x1) is { } fc) o.Surfaces.Add(fc);
        }
        // the doorway's floor (user 2026-12-21: "a gap at the door"): the host's lies in the corridor's, so this cell's
        // floor is carried on under the door, z 508..548 across the opening (x -4192..-4000), mapped as the floor is
        bool doorFloor = !FloorHas(-4096 + dx, 528) && !FloorHas(-4150 + dx, 520) && !FloorHas(-4040 + dx, 540);
        if (CmdArgs.All.Contains("--cellcutlog")) GD.Print($"cellcut dx {dx}: front holes {string.Join(" ", open.Select(h => $"{h.Item1}..{h.Item2}"))}, doorway floor {(doorFloor ? "added" : "already there")}");
        foreach (var s in doorFloor ? o.Surfaces.ToList() : new List<RMeshSurface>())
        {
            int f = -1;
            for (int i = 0; i + 2 < s.Indices.Length && f < 0; i += 3)
                if (s.Positions[s.Indices[i]].Y == 0 && s.Positions[s.Indices[i + 1]].Y == 0 && s.Positions[s.Indices[i + 2]].Y == 0) f = i;
            if (f < 0) continue;
            int i0 = s.Indices[f], i1 = s.Indices[f + 1], i2 = s.Indices[f + 2];
            var (p0, p1, p2) = (s.Positions[i0], s.Positions[i1], s.Positions[i2]);
            float det = (p1.X - p0.X) * (p2.Z - p0.Z) - (p2.X - p0.X) * (p1.Z - p0.Z);
            if (System.Math.Abs(det) < 1e-3f) continue;
            // a value at (x, z) on the plane, from its value at the three corners
            float Map(float x, float z, float v0, float v1, float v2)
            {
                float a1 = ((x - p0.X) * (p2.Z - p0.Z) - (p2.X - p0.X) * (z - p0.Z)) / det, a2 = ((p1.X - p0.X) * (z - p0.Z) - (x - p0.X) * (p1.Z - p0.Z)) / det;
                return v0 + (v1 - v0) * a1 + (v2 - v0) * a2;
            }
            var corners = new[] { (-4192f, 508f), (-4000f, 508f), (-4000f, 548f), (-4192f, 548f) };
            var pos = corners.Select(c => new System.Numerics.Vector3(c.Item1 + dx, 0, c.Item2)).ToArray();
            System.Numerics.Vector2 Uv(System.Numerics.Vector2[] uv, float x, float z) => uv.Length == 0 ? default : new System.Numerics.Vector2(Map(x, z, uv[i0].X, uv[i1].X, uv[i2].X), Map(x, z, uv[i0].Y, uv[i1].Y, uv[i2].Y));
            var col = new byte[12];
            for (int v = 0; v < 4; v++) for (int k = 0; k < 3; k++) col[v * 3 + k] = s.Colors.Length > i0 * 3 + k ? s.Colors[i0 * 3 + k] : (byte)255;
            // the winding the floor's own triangles have (facing up)
            var nrm = System.Numerics.Vector3.Cross(p1 - p0, p2 - p0);
            int[] tri = nrm.Y > 0 ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
            o.Surfaces.Add(new RMeshSurface { TextureFlags = s.TextureFlags, Textures = s.Textures, Positions = pos, Indices = tri, Colors = col,
                Uv0 = s.Uv0.Length == 0 ? s.Uv0 : corners.Select(c => Uv(s.Uv0, c.Item1 + dx, c.Item2)).ToArray(),
                Uv1 = s.Uv1.Length == 0 ? s.Uv1 : corners.Select(c => Uv(s.Uv1, c.Item1 + dx, c.Item2)).ToArray() });
            break;
        }
        foreach (var c in m.CollisionSurfaces)
        {
            var idx = new List<int>();
            for (int i = 0; i + 2 < c.Indices.Length; i += 3)
                if (Keep(c.Positions[c.Indices[i]], c.Positions[c.Indices[i + 1]], c.Positions[c.Indices[i + 2]]) && !Already(c.Positions[c.Indices[i]], c.Positions[c.Indices[i + 1]], c.Positions[c.Indices[i + 2]])) { idx.Add(c.Indices[i]); idx.Add(c.Indices[i + 1]); idx.Add(c.Indices[i + 2]); }
            if (idx.Count > 0) o.CollisionSurfaces.Add(new RMeshCollision { Positions = c.Positions.Select(p => p + mv).ToArray(), Indices = idx.ToArray() });
        }
        foreach (var e in m.Entities)
            if (e.Kind == "model" && In(e.Position))
                o.Entities.Add(new RMeshEntity { Kind = e.Kind, Position = e.Position + mv, Rotation = e.Rotation, Scale = e.Scale, Path = e.Path, Color = e.Color, Angles = e.Angles, Range = e.Range, Intensity = e.Intensity, InnerCone = e.InnerCone, OuterCone = e.OuterCone, SoundId = e.SoundId });
        return o;
    }

    /// <summary>
    /// The front wall's inner face beside the door (z 511/512): CB draws it as long pieces running on past the cell's
    /// sides (x -4512..-4192, -4000..-3680), so no piece lies within the cell and some cells showed the corridor through
    /// the gap (user 2026-12-21). Those pieces cut to the cell's width (x -4320..-3872), carrying their UVs and colours.
    /// </summary>
    static RMeshSurface? FrontClip(RMeshSurface s, System.Numerics.Vector3 mv, float X0, float X1)
    {
        var pos = new List<System.Numerics.Vector3>(); var uv0 = new List<System.Numerics.Vector2>(); var uv1 = new List<System.Numerics.Vector2>(); var col = new List<byte>(); var idx = new List<int>();
        bool hasUv0 = s.Uv0.Length > 0, hasUv1 = s.Uv1.Length > 0, hasCol = s.Colors.Length > 0;
        for (int i = 0; i + 2 < s.Indices.Length; i += 3)
        {
            int[] v = { s.Indices[i], s.Indices[i + 1], s.Indices[i + 2] };
            var p = v.Select(k => s.Positions[k]).ToArray();
            if (p.Any(q => q.Z < 505 || q.Z > 515 || q.Y < -2 || q.Y > 321)) continue;   // under the lintel strip, which runs the whole row already
            float mn = p.Min(q => q.X), mx = p.Max(q => q.X);
            if (mx <= X0 || mn >= X1 || (mn >= X0 - 1 && mx <= X1 + 1)) continue;   // outside, or whole (In took it)
            // a vertex: position, UVs, colour - and the polygon clipped against x >= X0, then x <= X1
            var poly = v.Select(k => (p: s.Positions[k], a: hasUv0 ? s.Uv0[k] : default, b: hasUv1 ? s.Uv1[k] : default,
                c: hasCol ? new System.Numerics.Vector3(s.Colors[k * 3], s.Colors[k * 3 + 1], s.Colors[k * 3 + 2]) : new System.Numerics.Vector3(255))).ToList();
            foreach (var (lim, keepAbove) in new[] { (X0, true), (X1, false) })
            {
                var outp = new List<(System.Numerics.Vector3 p, System.Numerics.Vector2 a, System.Numerics.Vector2 b, System.Numerics.Vector3 c)>();
                for (int j = 0; j < poly.Count; j++)
                {
                    var cur = poly[j]; var nxt = poly[(j + 1) % poly.Count];
                    bool ci = keepAbove ? cur.p.X >= lim : cur.p.X <= lim, ni = keepAbove ? nxt.p.X >= lim : nxt.p.X <= lim;
                    if (ci) outp.Add(cur);
                    if (ci != ni)
                    {
                        float f = (lim - cur.p.X) / (nxt.p.X - cur.p.X);
                        outp.Add((System.Numerics.Vector3.Lerp(cur.p, nxt.p, f), System.Numerics.Vector2.Lerp(cur.a, nxt.a, f), System.Numerics.Vector2.Lerp(cur.b, nxt.b, f), System.Numerics.Vector3.Lerp(cur.c, nxt.c, f)));
                    }
                }
                poly = outp;
                if (poly.Count < 3) break;
            }
            if (poly.Count < 3) continue;
            int b0 = pos.Count;
            foreach (var q in poly)
            {
                pos.Add(q.p + mv); uv0.Add(q.a); uv1.Add(q.b);
                col.Add((byte)System.Math.Clamp(q.c.X, 0, 255)); col.Add((byte)System.Math.Clamp(q.c.Y, 0, 255)); col.Add((byte)System.Math.Clamp(q.c.Z, 0, 255));
            }
            for (int j = 1; j + 1 < poly.Count; j++) { idx.Add(b0); idx.Add(b0 + j); idx.Add(b0 + j + 1); }   // same winding as the original
        }
        if (idx.Count == 0) return null;
        return new RMeshSurface { TextureFlags = s.TextureFlags, Textures = s.Textures, Positions = pos.ToArray(), Indices = idx.ToArray(),
            Uv0 = hasUv0 ? uv0.ToArray() : s.Uv0, Uv1 = hasUv1 ? uv1.ToArray() : s.Uv1, Colors = hasCol ? col.ToArray() : s.Colors };
    }

    // ---------------------------------------------------------------- waking up (CB's, for every player)

    /// <summary>Host: a player put in their cell - their machine plays the wake-up (GameRoot sends it).</summary>
    public static System.Action<PlayerController>? IntroWake;
    float _jWake; float _jWakeDx;

    /// <summary>The joiner: wake up in this slot's cell (the host put us there).</summary>
    public void JoinerWake(int slot)
    {
        if (_jWake > 0) return;   // waking already (from the first frame: JoinerWakeAtStart)
        _jWake = 1; _jWakeDx = (IntroCellX[0] - IntroCellX[slot % IntroCellX.Length]) * RS;
        GD.Print($"[intro] waking up in cell {slot % IntroCellX.Length}");
        // lying on the bed at once, even while the game is held for the others (nothing else moves us then)
        if (Facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == "173") is { } r) { WakePose(1, r, _jWakeDx); Player.ApplyEyeNow(); }
    }

    /// <summary>A joiner's first frame in the game: loaded onto their cell's bed (IntroCell), they wake from there
    /// straight away rather than when the host's word comes.</summary>
    public void JoinerWakeAtStart(int slot)
    {
        if (Facility?.Layout?.Rooms.FirstOrDefault(x => x.Template.Name == "173") is not { } r) return;
        float dx = (IntroCellX[0] - IntroCellX[slot % IntroCellX.Length]) * RS;
        var bed = new Vector3(r.X - (3224 + 1024) * RS + dx, 0, r.Z + 8 * RS);
        if (Flat(PB, bed) < 0.5f) JoinerWake(slot);
    }

    /// <summary>CB's start of the wake-up (EventState3 = 1): the light, the blur, the lamp's sound.</summary>
    void WakeStart()
    {
        Sfx.Play2D(this, @"SFX\Room\Intro\Light2.ogg");
        Drinks.BlurTimer = 500;
        WorldState.LightFlash = 0.5f;
    }

    /// <summary>CB's EventState3 clock for the wake-up: slow for the first 2 units, then 1/30 a tick.</summary>
    static float WakeAdvance(float s) => s < 3 ? s + 1f / 100f : s + 1f / 30f;

    /// <summary>
    /// CB's waking up (UpdateEvents "173", EventState3 1..14), for the cell <paramref name="dx"/> (blitz) along from the
    /// host's: lying on the bed looking up at the ceiling (the eye at 136 RS), sitting up, swinging round and standing,
    /// turning to the door. False once it's over (the player's own again).
    /// </summary>
    bool WakePose(float s, RoomInstance r, float dx)
    {
        if (s >= 14) { Player.EyeOffset = 0; Player.Playable = true; return false; }
        Player.Playable = false;
        float x = r.X - (3224 + 1024) * RS + dx, y = 136 * RS, z = r.Z + 8 * RS;
        if (s - 1f / 30f < 12 && s > 12) Sfx.Play2D(this, @"SFX\Step\Step1.ogg", 0.3f);
        x += (r.X - (3048 + 1024) * RS + dx - x) * Mathf.Max((s - 10) / 4, 0);
        if (s < 10) y += 0.2f * Mathf.Clamp((s - 3) / 5, 0, 1);
        else y = (y + 0.2f) + (0.302f + 0.6f - (y + 0.2f)) * Mathf.Max((s - 10) / 4, 0);
        z += (r.Z + 104 * RS - z) * Mathf.Clamp((s - 3) / 5, 0, 1);
        PutPlayer(x, 0.302f, z);
        // the eye where CB's camera is: its height over the collider's standing eye (0.302 + 0.6)
        Player.EyeOffset = (y - (0.302f + 0.6f)) * Units.BlitzToMeters;
        // CB's pitch: -70 is up at the ceiling (Blitz pitch is down-positive, as PitchDeg is)
        Player.YawDeg = -60 * Mathf.Max((s - 10) / 4, 0);
        // applied now (Teleport levels the view, and PitchDeg alone waits for the next mouse move to reach the camera)
        Player.SetPitch(Mathf.DegToRad(-(-70 + 70 * Mathf.Clamp((s - 3) / 5, 0, 1) + Mathf.Sin(Mathf.DegToRad(s * 12.857f)) * 5)));
        return true;
    }

    bool _joinerIntroLook, _cellViewed, _leafletTested;

    /// <summary>The joiner (no events run there): the co-op intro's cells, while there's an intro room, and the intro's
    /// lighting in it (the host's Intro173 sets it for the host only: the cell block was near black here).</summary>
    void JoinerIntroCells()
    {
        if (Facility?.Layout == null) return;
        if (_introCells == null && Facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == "173") is { } r) BuildIntroCells(r);
        if (_jWake > 0 && Facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == "173") is { } wr)
        {
            if (_jWake == 1) WakeStart();
            _jWake = WakeAdvance(_jWake);
            if (!WakePose(_jWake, wr, _jWakeDx)) { _jWake = 0; GD.Print("[intro] awake"); Messages.Show("Pick up the paper on the desk.", 70 * 7); }
        }
        if (_introCells == null || Atmosphere == null) return;
        // in the cell block by where we are, not by the room: a teleport out (the intro over, to SCP-173's chamber)
        // leaves the room it had (user 2026-12-21: no fog after the host died in the intro)
        var r173 = Facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == "173");
        bool inIntro = r173 != null && PlayerRoom?.Template.Name == "173" && Flat(PB, new Vector3(r173.X, 0, r173.Z)) < 60 && Mathf.Abs(PB.Y - r173.Y) < 1.5f;
        if (inIntro) { Atmosphere.Outdoor = (1000, 1000, Colors.Black, Color.Color8(140, 140, 140), 15); _joinerIntroLook = true; }
        else if (_joinerIntroLook) { Atmosphere.Outdoor = null; _joinerIntroLook = false; GD.Print("[intro] out of the cell block: the facility's fog again"); }
    }

    /// <summary>Every tick of the intro (the host): the others into their cells, and the escort's leash.</summary>
    void IntroCoopTick(EventInstance e)
    {
        if (ScpcbD.Net.CoopNet.Active || CmdArgs.All.Contains("--introcells")) BuildIntroCells(e.Room);
        if (ScpcbD.Net.CoopNet.IsHost) IntroLeaflets(e.Room);
        if (CmdArgs.All.Contains("--introcells") && !_introProbed) IntroProbeCells(e.Room);
        // --cellview[=N] (test): once awake, cell N's door (1 by default) opened and the player in the corridor looking
        // into it. --leaflettest=NAME: the host's leaflet made out to NAME, picked up and read
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--leaflettest=")) is { } lt && e.State3 >= 15 && !_leafletTested
            && Facility.Items.FirstOrDefault(i => i.Data.Name.StartsWith(Leaflet) && !i.Data.Picked) is { } leaf && Inventory != null)
        {
            _leafletTested = true;
            leaf.Data.Name = $"{Leaflet} (D-{lt[14..].ToUpperInvariant()})";
            Inventory.PickItem(leaf); Inventory.SelectedItem = leaf;
            GD.Print($"[intro] leaflettest: reading {leaf.Data.Name}");
        }
        if (CmdArgs.All.FirstOrDefault(a => a.StartsWith("--cellview")) is { } cv && e.State3 >= 15 && !_cellViewed)
        {
            _cellViewed = true;
            int vs = cv.Length > 11 ? int.Parse(cv[11..]) : 1;
            var cr = e.Room; float cx = cr.X - IntroCellX[vs] * RS, cz = cr.Z + 528 * RS;
            var d = Facility.Layout.Doors.FirstOrDefault(d => d.Room == cr && Mathf.Abs(d.X - cx) < 0.05f && Mathf.Abs(d.Z - cz) < 0.05f);
            if (d != null && !CmdArgs.All.Contains("--cellshut") && Facility.DoorFor(d) is { Open: false } dn) { dn.Locked = false; dn.Use(null, false); }
            if (CmdArgs.All.Contains("--cellin")) { Player.Teleport(Units.FromBlitz(cx + 40 * RS, 0.05f, cr.Z + 300 * RS), 0); Player.SetPitch(Mathf.DegToRad(8)); }
            else { Player.Teleport(Units.FromBlitz(cx + 60 * RS, 0.05f, cr.Z + 800 * RS), Mathf.Pi); Player.SetPitch(Mathf.DegToRad(-28)); }
        }
        // --introhostdie (test): the host dies once the escort is under way
        if (CmdArgs.All.Contains("--introhostdie") && e.State3 >= 300 && !_introHostKilled && Players.Multi && Players.Local is { } hk) { _introHostKilled = true; GD.Print("[intro] introhostdie: the host dies"); hk.Kill("Test: the host died in the intro."); }
        if (!Players.Multi) return;
        var r = e.Room;
        foreach (var p in IntroOthers())
            if (!_cellsOpen && p.KillTimer >= 0 && _introPlaced.Add(p) && IntroCell(p.Slot) is { } c)
            {
                p.Teleport(c.pos, Mathf.DegToRad(c.yaw));
                p.Room = r;
                IntroWake?.Invoke(p);   // their machine plays CB's waking up, in their cell
                GD.Print($"[intro] player {p.Slot} wakes in cell {p.Slot % IntroCellX.Length} at {c.pos:0.0}");
            }
        if (!_cellsOpen) return;
        // the two Class-Ds of the test walk to their marks through the players (Bob stood in one's way and the test
        // waited for it for good), and if one's still short of its mark long after, it's put on it
        for (int i = 1; i <= 2; i++)
            if (_in[i] is { } dc && IsInstanceValid(dc))
            {
                foreach (var p in Players.All) if (Players.Usable(p, false) && _introNoBump.Add((dc, p))) dc.AddCollisionExceptionWith(p);
                if (e.State3 == 0 && e.State > 1400 && e.State < 10000)
                {
                    var t = Obj(e, i + 2);
                    if (Flat(dc.B, t) > 0.3f) { dc.PlaceAt(new Vector3(t.X, dc.B.Y, t.Z)); GD.Print($"[intro] Class-D {i} put on its mark"); }
                }
            }
        bool escort = e.State3 >= 170;
        // the escort's guards walk through the players too (user 2026-12-21: a player standing in front of the back guard
        // held him up, the escort went on without him and the door shut between them)
        for (int i = 3; i <= 4; i++)
            if (_in[i] is { } eg && IsInstanceValid(eg))
                foreach (var p in Players.All) if (Players.Usable(p, false) && _introNoBump.Add((eg, p))) eg.AddCollisionExceptionWith(p);
        // the escort just ended at the test chamber (the door shuts behind the host): whoever's still with the guards
        // outside is shown in after the host; a straggler further off is shot
        if (!escort && _introEscort)
        {
            var centre = new Vector3(r.X, 0, r.Z);
            foreach (var p in IntroOthers().ToList())
            {
                var pb = B(p.GlobalPosition);
                if (p.KillTimer < 0 || Flat(pb, centre) <= 6) continue;
                var g = IntroGuardNear(pb);
                if (g != null && Flat(pb, g.B) <= IntroLeash)
                {
                    var at = Player.GlobalPosition + Player.GlobalBasis.X * (0.7f * p.Slot);
                    var floor = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at + Vector3.Up, at + Vector3.Down * 2, 1));
                    p.Teleport(floor.Count > 0 ? at : Player.GlobalPosition, Player.Rotation.Y);
                    GD.Print($"[intro] player {p.Slot} was with the guards at the chamber door: shown in after the host");
                }
                else { GD.Print($"[intro] player {p.Slot} left outside the test chamber ({Flat(pb, centre):0.0} from its centre)"); IntroShoot(p, g, r); }
            }
        }
        _introEscort = escort;
        if (!escort) return;
        var chamber = new Vector3(r.X, 0, r.Z);
        foreach (var p in IntroOthers().ToList())
        {
            if (p.KillTimer < 0) continue;
            var pb = B(p.GlobalPosition);
            var g = IntroGuardNear(pb);
            if (g == null) continue;
            // gone on into the test chamber, where the guards are taking them anyway: not straying (user 2026-12-21:
            // a player who went in with the leader was shot at the chamber door, over and over in god mode)
            if (e.State3 >= 900 && Flat(pb, chamber) <= 6) { _introAway[p] = 0; _introWarned.Remove(p); continue; }
            float d = Flat(pb, g.B);
            if (d > IntroLeashWarn && _introWarned.Add(p))
            {
                using (Players.FocusOn(p)) Messages.Show("\"Stay with the group!\"", 70 * 3);
            }
            else if (d < IntroLeashWarn - 1) _introWarned.Remove(p);
            int away = d > IntroLeash ? _introAway.GetValueOrDefault(p) + 1 : 0;
            _introAway[p] = away;
            if (away >= 20) { _introAway[p] = 0; GD.Print($"[intro] player {p.Slot} is {d:0.0} from the nearer guard at escort step {e.State3:0}"); IntroShoot(p, g, r); }
        }
    }

    // ---------------------------------------------------------------- each player's leaflet

    public const string Leaflet = "Class D Orientation Leaflet";

    /// <summary>"D-ALICE" from "Class D Orientation Leaflet (D-ALICE)", else null.</summary>
    public static string? LeafletDesignation(string name)
        => name.StartsWith(Leaflet + " (") && name.EndsWith(")") ? name[(Leaflet.Length + 2)..^1] : null;

    bool _leafletsDone;

    /// <summary>
    /// The host, at the co-op intro (user 2026-12-21): a leaflet for every player, made out to them - "D-" and their
    /// name, as on their jumpsuit - instead of CB's D-9341. The host's is CB's own on the desk, renamed; the others' lie
    /// on their own cells' desks, where CB's lies in the host's. The name rides on the item's name (saves and the
    /// joiners' copies carry it); InventoryUi draws it over the leaflet's designation box.
    /// </summary>
    void IntroLeaflets(RoomInstance r)
    {
        if (_leafletsDone || ScpcbD.Net.CoopNet.I is not { } net || !ScpcbD.Net.CoopNet.IsHost) return;
        _leafletsDone = true;
        float lx = r.X - (2914 + 1024) * RS, ly = 170 * RS, lz = r.Z + 40 * RS;   // CB's (RoomFiller, room 173)
        var desk = Units.FromBlitz(lx, ly, lz);
        var mine = Facility.Items.Where(i => i.Data.Name == Leaflet && !i.Data.Picked).OrderBy(i => i.GlobalPosition.DistanceTo(desk)).FirstOrDefault();
        foreach (var m in net.Members)
        {
            string name = $"{Leaflet} (D-{m.Name.ToUpperInvariant()})";
            int cell = m.Slot % IntroCellX.Length;
            if (cell == 0) { if (mine != null) { mine.Data.Name = name; GD.Print($"[intro] the host's leaflet reads {LeafletDesignation(name)}"); } continue; }
            // theirs is already about (a game continued from a save made in the intro: on the desk or in their pockets) -
            // not a second one (user 2026-12-21: "bob had two leaflets")
            if (Facility.Items.Any(i => IsInstanceValid(i) && i.Data.Name == name)) { GD.Print($"[intro] {m.Name}'s leaflet is already about"); continue; }
            // where the host's lies on its desk, in this cell (the estimate of CB's spot sat under the desk's collision
            // hull in the copied cells, so a joiner couldn't pick it up or read it: user 2026-12-21)
            float dx = (IntroCellX[0] - IntroCellX[cell]) * RS;
            var at = mine != null ? B(mine.GlobalPosition) : new Vector3(lx, ly, lz);
            var it = Facility.SpawnItem(Leaflet, "paper", at.X + dx, at.Y, at.Z);
            if (mine != null) GD.Print($"[intro] the host's leaflet lies at {at - new Vector3(r.X, 0, r.Z)} (estimate {new Vector3(lx - r.X, ly, lz - r.Z)})");
            it.Data.Name = name;
            GD.Print($"[intro] a leaflet for {m.Name} on cell {cell}'s desk ({LeafletDesignation(name)})");
        }
    }

    bool _introProbed;
    /// <summary>--introcells (test): for each cell door in the block, the floor under its cell and the walls around.</summary>
    void IntroProbeCells(RoomInstance r)
    {
        _introProbed = true;
        var space = GetWorld3D().DirectSpaceState;
        foreach (var d in Facility.Layout.Doors.Where(d => d.Room == r))
        {
            float lz = (d.Z - r.Z) / RS, lx = (d.X - r.X) / RS;
            if (System.Math.Abs(lz - 528) > 2 && System.Math.Abs(lz - 1008) > 2) continue;
            float inZ = System.Math.Abs(lz - 528) < 2 ? 192 : 1344;
            var at = Units.FromBlitz(d.X, 0.3f, r.Z + inZ * RS) + Vector3.Up * 0.5f;
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(at, at + Vector3.Down * 3f, 1));
            string walls = string.Join(" ", new[] { ("+x", Vector3.Right), ("-x", Vector3.Left), ("+zb", Vector3.Forward), ("-zb", Vector3.Back) }.Select(t =>
            {
                var h = space.IntersectRay(PhysicsRayQueryParameters3D.Create(at, at + t.Item2 * 10f, 1));
                return $"{t.Item1} {(h.Count > 0 ? (((Vector3)h["position"]).DistanceTo(at) / Units.BlitzToMeters).ToString("0.00") : "-")}";
            }));
            GD.Print($"[introcells] door at x{lx:0} z{lz:0}: cell centre z{inZ}: floor {(hit.Count > 0 ? ((Vector3)hit["position"]).Y.ToString("0.00") : "NONE")}; walls (blitz) {walls}");
        }
        // the real cell (the host's) and the corridor, in RS units from the room's origin
        string Ray(float x, float y, float z, Vector3 dir)
        {
            var at = Units.FromBlitz(r.X + x * RS, y * RS, r.Z + z * RS);
            var h = space.IntersectRay(PhysicsRayQueryParameters3D.Create(at, at + dir * 20f, 1));
            return h.Count > 0 ? (((Vector3)h["position"]).DistanceTo(at) / Units.BlitzToMeters / RS).ToString("0") : "-";
        }
        foreach (float y in new[] { 40f, 150f, 300f })
            GD.Print($"[introcells] real cell at y{y}: +x {Ray(-4096, y, 192, Vector3.Right)} -x {Ray(-4096, y, 192, Vector3.Left)} +z {Ray(-4096, y, 192, Vector3.Forward)} -z {Ray(-4096, y, 192, Vector3.Back)} up {Ray(-4096, y, 192, Vector3.Up)}");
        foreach (float dx in new[] { -200f, -120f, 0f, 120f, 200f })
            GD.Print($"[introcells] corridor at x{-3584 + dx} y150: towards the fake cell (-z blitz) {Ray(-3584 + dx, 150, 768, Vector3.Back)}, towards the far row {Ray(-3584 + dx, 150, 768, Vector3.Forward)}, up {Ray(-3584 + dx, 150, 768, Vector3.Up)}");
        foreach (var d in Facility.Layout.Doors.Where(d => d.Room == r && System.Math.Abs((d.Z - r.Z) / RS - 528) < 2 && System.Math.Abs((d.X - r.X) / RS + 3584) < 2))
            if (Facility.DoorFor(d) is { } dn)
            {
                var box = new Aabb(); bool first = true;
                foreach (var vi in dn.FindChildren("*", "VisualInstance3D", true, false).Cast<VisualInstance3D>())
                {
                    var gb = vi.GlobalTransform * vi.GetAabb();
                    box = first ? gb : box.Merge(gb); first = false;
                    GD.Print($"[introcells]   part {vi.Name}: x {(gb.Position.X / Units.BlitzToMeters - r.X) / RS:0}..{(gb.End.X / Units.BlitzToMeters - r.X) / RS:0} y {gb.Position.Y / Units.BlitzToMeters / RS:0}..{gb.End.Y / Units.BlitzToMeters / RS:0} z {(-gb.End.Z / Units.BlitzToMeters - r.Z) / RS:0}..{(-gb.Position.Z / Units.BlitzToMeters - r.Z) / RS:0}");
                }
            }
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>
    /// Co-op, the escort at the test chamber's door with <paramref name="lead"/> (the player beside Ulgrin): the intro
    /// goes on with them, and everyone else still with the guards is brought up beside them before the door behind
    /// shuts (user 2026-12-21: the host waited by the other guard, the door shut between them, and Ulgrin only handed
    /// the document to the host - a softlock). A straggler away from both guards is shot, as on the escort's leash.
    /// </summary>
    void IntroGatherAtDoor(EventInstance e, PlayerController lead)
    {
        if (!Players.Multi) return;
        _eventOwner[e] = lead;
        var lb = B(lead.GlobalPosition);
        // the back guard held up somewhere behind: he comes up too
        if (_in[4] is { } back && IsInstanceValid(back) && _in[3] is { } front && Flat(back.B, front.B) > 8)
        {
            GD.Print($"[intro] the back guard was {Flat(back.B, front.B):0.0} behind Ulgrin: brought up");
            back.PlaceAt(front.B + new Vector3(0.8f, 0.1f, 0.8f));
        }
        int n = 0;
        foreach (var p in Players.All.ToList())
        {
            if (p == lead || !Players.Usable(p, true)) continue;
            var pb = B(p.GlobalPosition);
            if (Flat(pb, lb) <= 3) continue;
            var g = IntroGuardNear(pb);
            if (g != null && Flat(pb, g.B) <= IntroLeash)
            {
                n++;
                var at = lead.GlobalPosition + lead.GlobalBasis.X * (0.7f * n);
                var floor = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at + Vector3.Up, at + Vector3.Down * 2, 1));
                p.Teleport(floor.Count > 0 ? at : lead.GlobalPosition, lead.Rotation.Y);
                GD.Print($"[intro] player {p.Slot} was with the guards ({Flat(pb, lb):0.0} from player {lead.Slot}): brought up to the chamber door");
            }
            else { GD.Print($"[intro] player {p.Slot} isn't with the group at the chamber door"); IntroShoot(p, g, e.Room); }
        }
    }

    NpcHuman? IntroGuardNear(Vector3 at)
    {
        NpcHuman? best = null; float bd = float.MaxValue;
        foreach (var g in new[] { _in[3], _in[4] })
            if (g != null && IsInstanceValid(g) && Flat(g.B, at) < bd) { bd = Flat(g.B, at); best = g; }
        return best;
    }

    /// <summary>Straying from the escort: shot dead on the spot (god mode: put back with the group instead).</summary>
    void IntroShoot(PlayerController p, NpcHuman? g, RoomInstance r)
    {
        if (g != null)
        {
            g.Yaw = YawTo(g.B, B(p.GlobalPosition));
            Sfx.Play3D(g, Rand(1, 2) == 1 ? "SFX\\General\\Gunshot.ogg" : "SFX\\General\\Gunshot2.ogg", 35);
        }
        p.Kill("Class-D subject shot dead by the security escort for leaving the group.", DeathKind.Default, g?.GlobalPosition);
        if (p.KillTimer < 0)
        {
            _introShot.Add(p);
            using (Players.FocusOn(p)) Messages.Show("You'll come to in SCP-173's chamber when the test is over.", 70 * 8);
            GD.Print($"[intro] player {p.Slot} strayed from the escort: shot");
        }
        else if (g != null)
        {
            // god mode: nothing kills them; back with the guards
            var back = g.B - new Vector3(Mathf.Sin(Mathf.DegToRad(g.Yaw)), 0, -Mathf.Cos(Mathf.DegToRad(g.Yaw))) * 1.2f;
            p.Teleport(Units.FromBlitz(back.X, 0.3f, back.Z), p.Rotation.Y);
            GD.Print($"[intro] player {p.Slot} strayed from the escort: shot at (god mode), put back with the group");
        }
    }

    /// <summary>The intro is over (the vent drop, or the host died in it): everyone else to SCP-173's chamber, the dead
    /// brought back there.</summary>
    void IntroCoopOver(RoomInstance r, Vector3? to = null)
    {
        if (!Players.Multi) return;
        foreach (var p in IntroOthers().ToList())
        {
            // the ones in the intro (shot, killed, or still in the cell block) - a player already out of it stays put
            if (!_introShot.Contains(p) && p.KillTimer >= 0 && Flat(B(p.GlobalPosition), new Vector3(r.X, 0, r.Z)) > 60) continue;
            bool dead = p.KillTimer < 0;
            // alive at the end: on into the start room where they stand, as the host goes (user 2026-12-21: survivors
            // shouldn't be teleported to the chamber) - if there's floor there (the cell block has none in the start room)
            if (!dead && !_introShot.Contains(p) && to is { } t)
            {
                var pb = B(p.GlobalPosition);
                var dest = Units.FromBlitz(t.X + (pb.X - r.X), t.Y + pb.Y + 0.4f - 0.3f, t.Z + (pb.Z - r.Z));
                var floor = GetWorld3D().DirectSpaceState.IntersectRay(ScpcbD.Core.Ray.Q(dest + Vector3.Up * 0.5f, dest + Vector3.Down * 3f, 1));
                if (floor.Count > 0)
                {
                    p.Teleport(dest, p.Rotation.Y); p.DropSpeed = 0;
                    p.Room = Facility.FindRoom("start");
                    GD.Print($"[intro] player {p.Slot} goes on into the start room with the host");
                    continue;
                }
            }
            IntroRespawn?.Invoke(p);
            GD.Print($"[intro] player {p.Slot} {(dead ? "respawns" : "goes")} to SCP-173's chamber");
        }
        _introShot.Clear();
    }
}
