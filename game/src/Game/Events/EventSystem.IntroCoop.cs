using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.Sim.Map;
using ScpcbD.World.Npcs;
using ScpcbD.Annex;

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
        return (Units.FromBlitz(r.X - IntroCellX[slot % IntroCellX.Length] * RS, 0.3f, r.Z + 192 * RS), 0f);   // facing the door
    }

    /// <summary>Test log: where an intro Class-D is (room-relative) and what it's doing.</summary>
    public string IntroD(int i) => _in[i] is { } n && IsInstanceValid(n) && IntroEvent is { } e ? $"{n.B.X - e.Room.X:0.0},{n.B.Z - e.Room.Z:0.0} st{n.State}" : "-";

    /// <summary>The intro is still on (the cell block, the escort or the test chamber).</summary>
    public bool IntroRunning => IntroEvent != null;

    IEnumerable<PlayerController> IntroOthers() => Players.All.Where(p => p != Player && Players.Usable(p, false));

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
    /// (slots 1-3) are built behind their doors here, on every machine (the joiners from JoinerIntroCells), sized from
    /// the real one: 448 x 608 RS inside, 384 high, the front wall's face at z 511 (the real wall runs 512..544, the
    /// door frame 510..546). Whitewall, tile floor, CB's ceiling; a bunk on the west wall and a desk on the east.
    /// </summary>
    void BuildIntroCells(RoomInstance r)
    {
        if (_introCells != null) return;
        _introCells = new Node3D { Name = "IntroCoopCells" };
        AddChild(_introCells);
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

    bool _joinerIntroLook;

    /// <summary>The joiner (no events run there): the co-op intro's cells, while there's an intro room, and the intro's
    /// lighting in it (the host's Intro173 sets it for the host only: the cell block was near black here).</summary>
    void JoinerIntroCells()
    {
        if (Facility?.Layout == null) return;
        if (_introCells == null && Facility.Layout.Rooms.FirstOrDefault(x => x.Template.Name == "173") is { } r) BuildIntroCells(r);
        if (_introCells == null || Atmosphere == null) return;
        bool inIntro = PlayerRoom?.Template.Name == "173";
        if (inIntro) { Atmosphere.Outdoor = (1000, 1000, Colors.Black, Color.Color8(140, 140, 140), 15); _joinerIntroLook = true; }
        else if (_joinerIntroLook) { Atmosphere.Outdoor = null; _joinerIntroLook = false; }
    }

    /// <summary>Every tick of the intro (the host): the others into their cells, and the escort's leash.</summary>
    void IntroCoopTick(EventInstance e)
    {
        if (ScpcbD.Net.CoopNet.Active || CmdArgs.All.Contains("--introcells")) BuildIntroCells(e.Room);
        if (CmdArgs.All.Contains("--introcells") && !_introProbed) IntroProbeCells(e.Room);
        if (!Players.Multi) return;
        var r = e.Room;
        foreach (var p in IntroOthers())
            if (!_cellsOpen && _introPlaced.Add(p) && IntroCell(p.Slot) is { } c)
            {
                p.Teleport(c.pos, Mathf.DegToRad(c.yaw));
                p.Room = r;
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
        foreach (var p in IntroOthers().ToList())
        {
            if (p.KillTimer < 0) continue;
            var pb = B(p.GlobalPosition);
            var g = IntroGuardNear(pb);
            if (g == null) continue;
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
    void IntroCoopOver(RoomInstance r)
    {
        if (!Players.Multi) return;
        foreach (var p in IntroOthers().ToList())
        {
            // the ones in the intro (shot, killed, or still in the cell block) - a player already out of it stays put
            if (!_introShot.Contains(p) && p.KillTimer >= 0 && Flat(B(p.GlobalPosition), new Vector3(r.X, 0, r.Z)) > 60) continue;
            bool dead = p.KillTimer < 0;
            IntroRespawn?.Invoke(p);
            GD.Print($"[intro] player {p.Slot} {(dead ? "respawns" : "goes")} to SCP-173's chamber");
        }
        _introShot.Clear();
    }
}
