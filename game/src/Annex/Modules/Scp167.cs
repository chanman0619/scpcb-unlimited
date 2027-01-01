using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-167 "Infinite Labyrinth" (gscshoyru). User-approved card 2026-12-22: a white plastic cube, ten metres a side, a padlocked metal door,
/// twine and red paint on a shelf. Inside, a room as big as the cube with two more doorways, and rooms like it without end. No two ways
/// round ever join. Twine lies along the way back and lasts fifteen rooms; paint marks last for good. Further in there are things worth
/// finding, and less light, and somebody. Without either you'll likely starve in the dark. Whatever follows you in gets lost, for a while.
///
/// Built from four room shells for each player, moved about them: the room they're in, the one they came from and the two that lead on.
/// Every doorway is black until you're through it (user 2026-12-28, "the rooms in the maze visibly pop-in"), so none of that shows.
/// A room is its path from the door ("", "0", "01"...), and everything about it comes from that path: which way its doorways are is the same in every game,
/// what's in it (marks, leavings, finds, chests) is the seed's (user 2026-12-28: "its fine to generate the maze the same time everytime just
/// randomly generate where points of interest are and where loot spawns inside the maze"). Each player has their
/// own rooms (the article's Addendum 01: two people who go the same way neither see nor hear each other). They lie far off the map.
/// </summary>
public sealed partial class Scp167 : AnnexModule
{
    public override string Number => "167";
    public override string Title => "Infinite Labyrinth";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 13f;
    public override float Depth => 15f;
    public override int EntranceKey => 3;   // the article: the key only with the permission of the Level 3 personnel assigned to it

    const float H = 10.8f, Pitch = 10, In = 4.88f, DW = 1.5f, DH = 2.5f; const int Reel = 15, Cans = 24; public const string TwineT = "twine167", PaintT = "paint167", IdolT = "idol167"; static readonly Vector3 Cube = new(0, 0, 9.55f), DoorAt = new(0, 0, 4.55f);
    static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; float _t, _leafA; bool _open, _key; Node3D _leaf = null!;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-4.9f, 0.3f, 0.5f), new Vector3(0.6f, 2.9f, 6f));
    public override float? PhotoFov => 78;
    public static void RegisterItems() { float s = 1f / Units.BlitzToMeters; ItemTemplates.Register("Ball of Twine", TwineT, "annexgen:twine167", "annexgen:icon:twine167", "", s).Snd(1); ItemTemplates.Register("Red Paint", PaintT, "annexgen:paint167", "annexgen:icon:paint167", "", s).Snd(2); ItemTemplates.Register("Clay Idol", IdolT, "annexgen:idol167", "annexgen:icon:idol167", "", s).Snd(1); }

    public override void Build()
    {
        float hw = Width / 2; Shell(AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("concrete.jpg"), H);
        foreach (var (x, z, y, e) in new[] { (-4.2f, 2.0f, 6.6f, 3.4f), (4.2f, 2.0f, 6.6f, 3.4f), (0f, 2.0f, 3.7f, 2.2f) }) { var l = Kit.Light(new Vector3(x, y, z), new Color(0.94f, 0.96f, 1f), e, 13f); Kit.Box(new Vector3(x, (y + 0.17f + H) / 2, z), new Vector3(0.03f, H - y - 0.17f, 0.03f), AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.8f), 1f, false); }
        Model("cube167", Cube, 0); foreach (int s in new[] { -1, 1 }) { Kit.Collider(Cube + new Vector3(s * 4.95f, 5, 0), new Vector3(0.1f, 10, 10)); Kit.Collider(Cube + new Vector3(s * 2.87f, 1.3f, -5f), new Vector3(4.24f, 2.6f, 0.2f)); } Kit.Collider(Cube + new Vector3(0, 6.3f, -4.95f), new Vector3(10, 7.4f, 0.1f)); Kit.Collider(Cube + new Vector3(0, 1.25f, -4.1f), new Vector3(1.7f, 2.5f, 0.06f));   // (the doorway: black, and you walk into it)
        { var bk = new Node3D { Position = DoorAt }; Root.AddChild(bk); Gloom(bk, 1); }
        _leaf = Model("leaf167", DoorAt + new Vector3(-0.73f, 0.02f, -0.045f), 0); ClickBox(DoorAt + new Vector3(0, 1.2f, -0.08f), new Vector3(0.75f, 1.2f, 0.08f), 2.3f, Knock, () => !_open);
        Model("shelf167", new Vector3(hw - 0.004f, 0, 2.6f), 90); Kit.Collider(new Vector3(hw - 0.18f, 0.446f, 2.6f), new Vector3(0.36f, 0.892f, 1.2f)); Item("Ball of Twine", TwineT, new Vector3(hw - 0.2f, 0.91f, 2.35f)); Item("Red Paint", PaintT, new Vector3(hw - 0.2f, 0.91f, 2.85f)); WallMount(Kit.Plate("TAKE TWINE.\nTAKE TWINE.\nTAKE TWINE.", new Vector3(hw - 0.014f, 1.75f, 2.6f), -90, 0.75f, AnnexPlates.Style.Danger), "167 twine");
        Model("desk", new Vector3(-hw + 0.55f, 0, 2.5f), -90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.4f, 0, 2.5f), 86, 1f, true); Turn(Doc("Document SCP-167", DocText, new Vector3(-hw + 0.62f, 0.79f, 2.72f)), 84); Turn(Doc("Document 167-08", Klein, new Vector3(-hw + 0.64f, 0.79f, 2.2f)), 97);
        Kit.Box(new Vector3(-hw + 0.011f, 1.53f, 3.6f), new Vector3(0.022f, 0.24f, 0.3f), AnnexMesh.Solid(new Color(0.62f, 0.5f, 0.34f), 0.8f), 1f, false); var hook = Model("key167", new Vector3(-hw + 0.034f, 1.55f, 3.6f), 0); hook.Scale = Vector3.One * 1.7f; hook.RotationDegrees = new Vector3(90, 90, 0); WallMount(Kit.Plate("SCP-167 KEY. SIGN FOR IT.", new Vector3(-hw + 0.014f, 1.75f, 3.6f), 90, 0.42f, AnnexPlates.Style.White), "167 key"); ClickBox(new Vector3(-hw + 0.05f, 1.55f, 3.6f), new Vector3(0.05f, 0.08f, 0.08f), 2.2f, () => { _key = true; hook.Visible = false; Say("You take the padlock key off its hook. The last three lines of the book are the same signature. The third has no time beside it.", 7); }, () => !_key); _hook = hook;
        WallMount(Kit.Plate("10 m x 10 m x 10 m.\nWE HAVE MEASURED IT. DON'T ASK.", new Vector3(-3.4f, 1.7f, WallT + 0.014f), 0, 0.9f, AnnexPlates.Style.White), "167 size"); Station();
        int n = Net.CoopNet.Active ? Players.Max : 1; for (int i = 0; i < n; i++) _in.Add(new Maze(this, i));
    }
    Node3D _hook = null!;

    void Knock()
    {
        if (!_open) { if (!_key) { Say("A good padlock. The key will be with whoever signs for it.", 4); return; } _open = true; ((Node3D)_leaf.FindChild("Lock", true, false)).Visible = false; Sound(AnnexMesh.AssetPath("padlock167.wav"), DoorAt + Vector3.Up, 6); Say("The padlock comes off. The door is heavy, and moves without a sound. There's no light on the other side of it at all.", 6); }
    }
    Maze? Of(PlayerController p) => p.Slot >= 0 && p.Slot < _in.Count ? _in[p.Slot] : null;
    readonly List<Maze> _in = new();

    // ---------------------------------------------------------------- a room, by its path

    int Seed => _seed ??= (A.Facility.Layout?.Seed ?? "test").Aggregate(1670, (h, c) => h * 31 + c); int? _seed;
    uint Hash(string path, int salt) => Hash(path, salt, Seed);
    static uint Hash(string path, int salt, int seed) { uint h = 2166136261u ^ (uint)seed ^ (uint)salt * 0x9E3779B9u; foreach (char c in path) h = (h ^ c) * 16777619u; h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; return h ^ h >> 15; }
    float Roll(string path, int salt) => Hash(path, salt) % 100000 / 100000f;
    static readonly Vector3[] Dir = { new(0, 0, -1), new(1, 0, 0), new(0, 0, 1), new(-1, 0, 0) };
    /// <summary>Which side it's come into by, and the two that lead on.</summary>
    (int back, int a, int b) Sides(string path) { int back = 0; for (int i = 0; ; i++) { var p = path[..i]; int shut = (int)(Hash(p, 1, 167) % 3), k = 0, a = -1, b = -1; for (int d = 0; d < 4; d++) { if (d == back) continue; if (k++ == shut) continue; if (a < 0) a = d; else b = d; } if (i == path.Length) return (back, a, b); back = ((path[i] == '0' ? a : b) + 2) % 4; } }
    Vector3 Offset(string path) { var at = Vector3.Zero; for (int i = 0; i < path.Length; i++) { var s = Sides(path[..i]); at += Dir[path[i] == '0' ? s.a : s.b] * Pitch; } return at; }
    float Lit(string path) => Mathf.Max(0.035f, 0.95f * Mathf.Pow(0.83f, path.Length));
    readonly HashSet<string> _been = new(); bool Dotted(string path) => path.Length is > 0 and <= 3 && Roll(path, 2) < 0.6f; bool Marked(string path) => Dotted(path) || _dabKeys.Contains(Key(path));

    // ---------------------------------------------------------------- the rooms round one player

    sealed class Cell
    {
        public Node3D N = null!; public string? Path; public readonly Node3D[] Plug = new Node3D[4], Dark = new Node3D[4], Line = new Node3D[4]; public readonly StaticBody3D[] Block = new StaticBody3D[4]; public Node3D Dot = null!, Door = null!; public OmniLight3D L = null!; public MultiMesh Wet = null!; public int Key = -1, Back; public bool Strand, Tied;
        public StandardMaterial3D? Worn; public Node3D[] Marks = Array.Empty<Node3D>(); public Node3D? Dress; public int Dressed = -1;
    }
    static readonly StandardMaterial3D Rope = AnnexMesh.Solid(new Color(0.62f, 0.5f, 0.31f), 1), Red = AnnexMesh.Solid(new Color(0.58f, 0.05f, 0.04f), 0.7f);
    Cell MakeCell()
    {
        var c = new Cell { N = new Node3D { Visible = false, Position = new Vector3(2500, -360, 2500) } }; c.N.SetMeta(AnnexRoomSync.OwnAnim, true); A.AddChild(c.N); var p = AnnexModels20d.Plastic; var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 }; c.N.AddChild(body);
        void Slab(Node3D under, StaticBody3D? on, Vector3 at, Vector3 size) { under.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = p, Position = at }); on?.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at }); }
        Slab(c.N, body, new Vector3(0, -0.06f, 0), new Vector3(10, 0.12f, 10)); Slab(c.N, body, new Vector3(0, 9.82f, 0), new Vector3(10, 0.12f, 10));
        for (int d = 0; d < 4; d++)
        {
            var s = new Node3D { Rotation = new Vector3(0, new[] { 0, -Mathf.Pi / 2, Mathf.Pi, Mathf.Pi / 2 }[d], 0) }; c.N.AddChild(s); var b = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 }; s.AddChild(b); float side = (2 * In - DW) / 2, z = -(In + 0.06f);
            Slab(s, b, new Vector3(-(DW + side) / 2, 4.88f, z), new Vector3(side, 9.76f, 0.12f)); Slab(s, b, new Vector3((DW + side) / 2, 4.88f, z), new Vector3(side, 9.76f, 0.12f)); Slab(s, b, new Vector3(0, (DH + 9.76f) / 2, z), new Vector3(DW, 9.76f - DH, 0.12f));
            // a wall without a doorway: a clean face over the whole of it
            var pl = c.Plug[d] = new Node3D(); s.AddChild(pl); pl.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2 * In - 0.02f, 9.74f) }, MaterialOverride = p, Position = new Vector3(0, 4.88f, -In + 0.008f) }); var k = c.Block[d] = new StaticBody3D { CollisionLayer = 0, CollisionMask = 0 }; s.AddChild(k); k.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(DW + 0.1f, DH + 0.1f, 0.12f) }, Position = new Vector3(0, DH / 2, z) });
            var dk = c.Dark[d] = new Node3D { Position = new Vector3(0, 0, -In) }; s.AddChild(dk); Gloom(dk, -1); Trim(c, s, d);
            // twine: from the middle of the floor out through this doorway
            var ln = c.Line[d] = new Node3D(); s.AddChild(ln); var pts = new[] { new Vector3(0, 0.005f, 0), new Vector3(0.22f, 0.005f, -1.1f), new Vector3(-0.17f, 0.005f, -2.5f), new Vector3(0.12f, 0.009f, -3.8f), new Vector3(0, 0.009f, -5f) }; AnnexMesh.Tube(ln, pts, _ => 0.006f, Rope, 34, 6);
        }
        c.Dot = new Node3D(); c.N.AddChild(c.Dot); Marks(c);
        c.Door = AnnexModels.Make("leaf167")!; c.N.AddChild(c.Door); c.Door.Position = new Vector3(0.75f, 0.02f, -In + 0.05f); c.Door.RotationDegrees = new Vector3(0, 283, 0); var wet = Wet(CellDabs); c.N.AddChild(wet); c.Wet = wet.Multimesh; ((Node3D)c.Door.FindChild("Lock", true, false)).Visible = false; c.L = new OmniLight3D { Position = new Vector3(0, 5.5f, 0), OmniRange = 13f, OmniAttenuation = 0.55f, LightSpecular = 0.22f, LightColor = new Color(0.93f, 0.96f, 1f), Visible = false }; c.N.AddChild(c.L); return c;
    }
    static StandardMaterial3D Black(float a) => new() { AlbedoColor = new Color(0, 0, 0, a), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true, CullMode = a < 1 ? BaseMaterial3D.CullModeEnum.Back : BaseMaterial3D.CullModeEnum.Disabled, Transparency = a < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled };
    static StandardMaterial3D[]? _gloom;
    /// <summary>A doorway into the dark, as SCP-057's and SCP-087's stairs are: it thickens over a hand's breadth, and then there's nothing. "into": which way in is, on z.</summary>
    static void Gloom(Node3D under, int into)
    {
        _gloom ??= new[] { Black(0.4f), Black(0.55f), Black(0.7f), Black(1) }; for (int i = 0; i < 4; i++) under.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(DW, DH) }, MaterialOverride = _gloom[i], Position = new Vector3(0, DH / 2, into * (0.012f + i * 0.026f)), RotationDegrees = new Vector3(0, into > 0 ? 180 : 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    sealed class Maze
    {
        readonly Scp167 S; public readonly int Slot; public readonly Vector3 At; public bool On; public string Cur = "", Tw = ""; public bool Reeling; public string? Tie; public IEnumerable<Cell> Cells => _c; public float T, Hum, Step = 20, Gone; readonly List<Cell> _c = new(); public Vector3 Back;
        public Maze(Scp167 s, int slot) { S = s; Slot = slot; At = new Vector3(2500 + slot * 1200, -300, 2500); for (int i = 0; i < 4; i++) { _c.Add(s.MakeCell()); Apply(new float[] { slot, i, 0 }); } }   // (put away at once: their walls are solid from the start)
        PlayerController? Who => Players.All.Find(p => p.Slot == Slot);

        public void Enter()
        {
            var p = Who; if (p == null) return; S.Follow(p); var l = S.L(p.GlobalPosition); float yaw = p.YawDeg - S.RootYawDeg, pitch = p.PitchDeg; bool walk = l.Z > DoorAt.Z - 0.5f && l.Z < DoorAt.Z + 1.5f; Cur = ""; On = true; T = 0; p.Lost167 = true; bool tw = p.Inv?.Slots.Any(i => i?.Data.TempName == TwineT && i.Data.State < Reel) == true;
            Lay(); p.Teleport(At + new Vector3(walk ? Mathf.Clamp(l.X, -0.5f, 0.5f) : 0, 0.02f, -In + 0.15f), walk ? Mathf.DegToRad(yaw) : Mathf.Pi); if (walk) p.PitchDeg = pitch; Sfx.Play3D(p, AnnexMesh.AssetPath("door167.wav"), 8); if (Log) GD.Print($"[167] slot {Slot} in"); if (S._been.Add("")) Say("The room is exactly as big as it ought to be. It has two other doorways." + (tw ? " There's a hinge beside you that would take a knot: click with the twine in your hand." : ""), 8);
        }
        public void Leave() { var p = Who; if (p == null) return; var l = p.GlobalPosition - At; float yaw = p.YawDeg + S.RootYawDeg, pitch = p.PitchDeg; bool walk = Mathf.Abs(l.X) < 1.2f && l.Z < -In + 1; On = false; p.Lost167 = false; if (Reeling && Tw == "") Untie(p); S._leafA = 1; p.Teleport(S.W(DoorAt + new Vector3(walk ? Mathf.Clamp(l.X, -0.5f, 0.5f) : 0, 0.02f, -0.16f)), walk ? Mathf.DegToRad(yaw) : Mathf.DegToRad(S.RootYawDeg)); if (walk) p.PitchDeg = pitch; Sfx.Play3D(p, AnnexMesh.AssetPath("door167.wav"), 8); if (T > 240) Say($"The room outside is where you left it. By your count you've been gone {(int)(T / 60)} minutes.", 6); Lay(); if (Log) GD.Print($"[167] slot {Slot} out after {T:0}"); }

        /// <summary>The ball, clicked in the hand: tie it here; tie it off; take it up again.</summary>
        public void Twine(PlayerController p, ItemNode ball)
        {
            void Snd() => Sfx.Play3D(p, AnnexMesh.AssetPath("stick157.wav"), 4); int left = Reel - (int)ball.Data.State;
            if (Reeling && Tw == Cur) { if (Cur == Tie) { Untie(p); Say("You undo the knot, and wind it in.", 3); } else { Reeling = false; Snd(); Say("You bite it through, and leave the end there with a knot in it.", 4); } }
            else if (Reeling) Say("It's paid out behind you, and it won't reach any further.", 4); else if (Tie != null && Tw == Cur) { if (left <= 0) { Say("There's nothing left on the ball to join it to.", 4); return; } Reeling = true; Snd(); Say("You knot the loose end back on to the ball.", 3); }
            else if (Tie != null && OnLine(Cur)) { Say("The line runs through here: in by one doorway, out by another. The end isn't in this room.", 5); return; } else if (left <= 0) { Say("The ball is all core. There's no twine left on it.", 3); return; }
            else { if (Tie != null) Say("You leave the old line where it is, wherever it is, and tie a new one here."); else Say(Cur == "" ? $"Round the hinge, twice, and a knot. {left} rooms' worth on the ball. It pays out as you walk." : $"You jam the end in the corner of the doorway you came by. It holds. {left} rooms' worth.", 5); Tie = Tw = Cur; Reeling = true; Snd(); } Lay();
        }
        void Untie(PlayerController p) { Reeling = false; Tie = null; Tw = ""; }
        bool OnLine(string path) => Tie != null && path.StartsWith(Tie, StringComparison.Ordinal) && Tw.StartsWith(path, StringComparison.Ordinal);
        /// <summary>A dab just painted, in a room that's standing somewhere.</summary>
        public void Wetted(Dab d) { foreach (var c in _c) if (c.Key == d.Key && c.N.Visible) Put(c.Wet, d, 0.013f); }

        /// <summary>Puts the four shells where they're wanted, and tells every machine.</summary>
        public void Lay()
        {
            var want = new List<string>(); if (On) { want.Add(Cur); if (Cur != "") want.Add(Cur[..^1]); want.Add(Cur + "0"); want.Add(Cur + "1"); } foreach (var c in _c) if (c.Path != null && !want.Contains(c.Path)) c.Path = null; foreach (var w in want) if (!_c.Exists(c => c.Path == w)) _c.First(c => c.Path == null).Path = w; for (int i = 0; i < 4; i++) Send(i);
        }
        void Send(int i)
        {
            var c = _c[i]; if (c.Path is not { } path) { S.Fx("room", Slot, i, 0); return; } var (back, a, b) = S.Sides(path); int open = 1 << a | 1 << b | 1 << back, dark = 0, line = 0; foreach (var (d, to) in new[] { (back, path != "" ? path[..^1] : null), (a, path + "0"), (b, path + "1") }) if (to != null && !_c.Exists(x => x.Path == to)) dark |= 1 << d;
            bool strand = Reeling && path == Tw && path == Cur; if (OnLine(path)) { if (!strand) line |= 1 << back; if (Tw.Length > path.Length) line |= 1 << (Tw[path.Length] == '0' ? a : b); } var at = At + S.Offset(path); S.Fx("room", Slot, i, 1, at.X, at.Y, at.Z, open, dark, line, S.Dotted(path) ? back : -1, path == "" ? back : -1, S.Lit(path), S.Key(path), back, strand ? 1 : 0, path == Tie ? 1 : 0, path.Length);
        }
        public void Apply(float[] a)
        {
            var c = _c[(int)a[1]]; if (a[2] < 0.5f) { c.N.Visible = false; c.Key = -1; c.Strand = false; Undress(c); foreach (var b in c.Block) b.CollisionLayer = 0; c.N.Position = At + new Vector3(0, -60 - 14 * (int)a[1], 0); return; } c.N.Visible = true; c.N.GlobalPosition = new Vector3(a[3], a[4], a[5]); int open = (int)a[6], dark = (int)a[7], line = (int)a[8], dot = (int)a[9], door = (int)a[10];
            for (int d = 0; d < 4; d++) { bool o = (open >> d & 1) != 0; c.Plug[d].Visible = !o; c.Block[d].CollisionLayer = o ? 0u : 1u; c.Dark[d].Visible = o; c.Line[d].Visible = (line >> d & 1) != 0; } c.Dot.Visible = dot >= 0; if (dot >= 0) c.Dot.Rotation = new Vector3(0, new[] { 0, -Mathf.Pi / 2, Mathf.Pi, Mathf.Pi / 2 }[dot], 0); c.Door.Visible = door >= 0; c.L.LightEnergy = a[11] * 4f; c.Back = (int)a[13]; c.Strand = a[14] > 0.5f; c.Tied = a[15] > 0.5f; S.Dress(c, (int)a[12], (int)a[16], c.Back); if (c.Key != (int)a[12]) { c.Key = (int)a[12]; c.Wet.VisibleInstanceCount = 0; foreach (var q in S._dabs) if (q.Key == c.Key) Put(c.Wet, q, 0.013f); }
        }
        public bool Shown(string path) => On && _c.Exists(c => c.Path == path);

        public void Tick(float dt)
        {
            var p = Who; if (p == null) { if (On) { On = false; Lay(); } return; } if (!On) { p.Lost167 = false; return; } if (p.KillTimer < 0) return; p.Lost167 = true; float was = T; T += dt; if ((Gone += dt) > 2) { Gone = 0; if (Players.Multi) for (int i = 0; i < 4; i++) Send(i); }
            var l = p.GlobalPosition - At - S.Offset(Cur); if (Mathf.Abs(l.Y) > 12 || Mathf.Abs(l.X) > 14 || Mathf.Abs(l.Z) > 14) { if (p.GlobalPosition.DistanceTo(S.W(DoorAt)) < 400) { On = false; p.Lost167 = false; Lay(); } else p.Teleport(At + S.Offset(Cur), 0); return; }   // moved by something else: out of it
            for (int d = 0; d < 4; d++) if (l.Dot(Dir[d]) > Pitch / 2) { var (back, a, b) = S.Sides(Cur); if (d == back && Cur == "") { Leave(); return; } else if (d == back) Go(p, Cur[..^1]); else if (d == a) Go(p, Cur + "0"); else if (d == b) Go(p, Cur + "1"); break; }
            if (Reeling && p.Inv?.Slots.Any(i => i?.Data.TempName == TwineT) != true) { Reeling = false; Lay(); } Lost(p, was, dt);
        }
        void Go(PlayerController p, string to)
        {
            bool on = to.Length > Cur.Length; string from = Cur; Cur = to; var tw = p.Inv?.Slots.FirstOrDefault(i => i?.Data.TempName == TwineT); using (Players.FocusOn(p))
            {
                if (Reeling && tw != null) { if (on && Tw == from) { if (tw.Data.State < Reel) { Tw = to; tw.Data.State++; if (tw.Data.State >= Reel) Say("The twine runs out. The end of it lies in the middle of the floor. From here on there's nothing to follow.", 7); else if (tw.Data.State == Reel - 4) Say("There isn't much left on the ball.", 4); } } else if (!on && Tw == from) { if (from == Tie) { Untie(p); Say("The end comes away from the doorway. You wind it in.", 4); } else { Tw = to; tw.Data.State = Mathf.Max(0, tw.Data.State - 1); } } }
                Lay(); if (Log) GD.Print($"[167] slot {Slot} room '{Cur}' depth {Cur.Length} twine '{Tw}' marked {S.Marked(Cur)} lit {S.Lit(Cur):0.00}"); if (S._been.Add(Cur)) S.Fill(Cur, At + S.Offset(Cur), p); else if (!on && S.Marked(Cur) && Cur != "" && !Reeling && S.Rng167(4) == 0) Say(S.Dotted(Cur) ? "Somebody's mark, beside a doorway. That way is back." : "Your own paint. You've been in this one.", 4); if (on && Cur.Length == 6) Say("It's getting dimmer. There aren't any lamps to be going out.", 6); if (on && Cur.Length == 12) Say("You can only just see the doorways.", 5);
            }
        }
        void Lost(PlayerController p, float was, float dt)
        {
            using var _ = Players.FocusOn(p); bool At1(float s) => was < s && T >= s; if (Cur.Length > 0 && !OnLine(Cur) && !S.Marked(Cur) && Cur.Length > 2 && At1(180)) Say("Which one did you come in by?", 5); if (At1(420)) Say("You're hungry. There's nothing in here that was ever food.", 6); if (At1(720)) Say("You've started talking, to hear how far it goes. It goes a long way.", 6); if (T > 720) p.Stamina = Mathf.Min(p.Stamina, 60); if (At1(960)) Say("Your legs won't do as they're told. You ought to sit down, only for a minute.", 7); if (T > 960) { p.Stamina = Mathf.Min(p.Stamina, 25); p.Bloodloss = Mathf.Min(99, p.Bloodloss + dt * 0.45f); if (p.Bloodloss > 97) { p.Kill("Subject D-9341 entered SCP-167 and has not come out. A search team with four kilometres of twine found a pair of boots, side by side, in a room like all the others."); return; } }
            // somebody else, going the other way
            if (Cur.Length < 5 || (Step -= dt) > 0) return; Step = Rnd(26, 60); var (back, a, b) = S.Sides(Cur); int d = S.Rng167(2) == 0 ? a : b; var from = At + S.Offset(Cur) + Dir[d] * 13 + Vector3.Up * 0.2f; S.Fx("steps", from.X, from.Y, from.Z); if (Cur.Length >= 8 && S.Rng167(3) == 0) { var o = At + S.Offset(Cur); S.Fx("shade", Slot, o.X, o.Y, o.Z, d, d == a ? b : a); if (S.Rng167(2) == 0) Say("Somebody comes out of one doorway and goes in at the other. They're holding out one hand, as if there were a string in it. They don't see you.", 6); }
        }
    }
    int Rng167(int n) => Rng.Next(n);

    public override void PlayFx(string fx, float[] a)
    {
        switch (fx)
        {
            case "room": if ((int)a[0] < _in.Count) _in[(int)a[0]].Apply(a); break;
            case "dab": Dabbed(a); break;
            case "steps": { var n = new Node3D(); A.AddChild(n); n.GlobalPosition = new Vector3(a[0], a[1], a[2]); Sfx.Play3D(n, AnnexMesh.AssetPath("steps167.wav"), 22); var t = n.CreateTween(); t.TweenInterval(6); t.TweenCallback(Callable.From(n.QueueFree)); break; }
            case "shade":
            {
                var f = AnnexFigure.Make("GFX\\npcs\\classd.b3d", 236, new Color(0.05f, 0.05f, 0.055f), "GFX\\npcs\\scientist2.jpg"); A.AddChild(f); var mid = new Vector3(a[1], a[2] + 0.01f, a[3]); Vector3 from = Dir[(int)a[4]], to = Dir[(int)a[5]]; f.GlobalPosition = mid + from * 5.05f; f.Rotation = new Vector3(0, Mathf.Atan2(from.X, from.Z), 0);
                var t = f.CreateTween(); t.TweenMethod(Callable.From<float>(u => { if (!GodotObject.IsInstanceValid(f)) return; var at = u < 0.5f ? from * 5.05f * (1 - u * 2) : to * 5.05f * (u * 2 - 1); var go = (-from).Lerp(to, Mathf.SmoothStep(0.42f, 0.58f, u)); f.GlobalPosition = mid + at; if (go.LengthSquared() > 0.01f) f.Rotation = new Vector3(0, Mathf.Atan2(-go.X, -go.Z), 0); f.SetFrame(236 + u * 8.4f * 24 % 24); f.Reach(go, 0.7f); }), 0f, 1f, 9.6f); t.TweenCallback(Callable.From(f.QueueFree)); break;
            }
        }
    }

    // ---------------------------------------------------------------- what's in there

    static readonly (string n, string t)[] Good = { ("First Aid Kit", "firstaid"), ("18V Battery", "18vbat"), (Guns.MagName, Guns.Mag), ("ReVision Eyedrops", "eyedrops"), ("Level 3 Key Card", "key3") }, Better = { ("Night Vision Goggles", "nvgoggles"), ("Ballistic Vest", "vest"), ("Level 4 Key Card", "key4"), ("SCP-500-01", "scp500") };
    readonly List<(string path, Vector3 at, float yaw, int dug)> _chests = new(); readonly Dictionary<int, string> _lay = new(); int _pages; static readonly string[] Pages = { "Day 1.\n\nI've told Klein that twine is for people who can't count.\n\nLeft, left, right, left, right, right.", "Day 1, or 2.\n\nLeft, left, right, left, right, right, left, right, left, left.\n\nThere was a chest. Spanish, I think. It had a key card in it with this year's date.\n\nWent back three. It wasn't the same room. It had the same scratch on the wall.", "I followed someone. A researcher, by the shoes.\n\nThey had one hand out in front of them, like so, as though there were a string.\n\nI called. They didn't turn round.\n\nI have looked at my shoes.", "Left.\n\nLeft.\n\nIt doesn't matter, you see. I've understood it. It doesn't mind which.\n\nTell Klein" };
    void Lie(string path, ItemNode i) => _lay[i.Data.Id] = path;
    ItemNode Spawn(string path, string n, string t, Vector3 at) { var i = A.Facility.SpawnItem(n, t, at.X / K, at.Y / K, -at.Z / K); Lie(path, i); return i; }
    /// <summary>The first time anybody comes into a room: what it has in it. The further in, the better.</summary>
    void Fill(string path, Vector3 c, PlayerController p)
    {
        int d = path.Length; float r = Roll(path, 3); var at = c + new Vector3((Roll(path, 4) - 0.5f) * 5, 0.12f, (Roll(path, 5) - 0.5f) * 5); foreach (var (m, _, _, _, _) in Leavings(Key(path), d)) if (Remark(m) is { } say && _remarked.Add(m)) { Say(say, 5); break; } if (d < 2) return;
        if (_pages < Pages.Length && d >= 4 + _pages * 3 && Roll(path, 6) < 0.3f) { var pg = Doc("Page from a Notebook (note)", Pages[_pages++], L(at)); Lie(path, pg); return; }
        if (r < 0.1f + 0.012f * d && d >= 4) { Chest(path, at with { Y = c.Y }, Mathf.Tau * Roll(path, 7), -1); Say("There's a chest in here. It looks a good five hundred years old, and dusted.", 5); if (Log) GD.Print($"[167] chest at '{path}'"); }
        else if (r > 0.93f - 0.004f * d) { Spawn(path, "Clay Idol", IdolT, at); Say("Something small is standing in the middle of the floor, facing you.", 5); } else if (r > 0.8f && d >= 3) { var g = Good[Hash(path, 8) % Good.Length]; Spawn(path, g.n, g.t, at); }
    }
    readonly Dictionary<string, Node3D> _chestN = new(); readonly HashSet<string> _remarked = new();
    /// <summary>Shut (-1); then a click opens it, and each one after that is an arm in up to the elbow, till there's nothing but the bottom of it.</summary>
    void Chest(string path, Vector3 at, float yaw, int dug)
    {
        _chests.Add((path, at, yaw, dug)); var n = Sent(AnnexModels.Make("chest167")!); A.AddChild(n); n.GlobalPosition = at; n.Rotation = new Vector3(0, yaw, 0); var b = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = new Vector3(0, 0.18f, 0) }; b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.86f, 0.36f, 0.5f) } }); n.AddChild(b); _chestN[path] = n; var lid = (Node3D)n.FindChild("Lid", true, false); var heap = (Node3D)n.FindChild("Heap", true, false); void Low(int d) => heap.Position = new Vector3(0, -0.045f * Mathf.Max(0, d), 0); if (dug >= 0) lid.Rotation = new Vector3(1.75f, 0, 0); Low(dug); var c = A.AddClickable(this, n, 2.4f, () =>
        {
            int i = _chests.FindIndex(x => x.path == path); if (i < 0 || _chests[i].dug >= Digs) return; int d = _chests[i].dug + 1; _chests[i] = (path, at, yaw, d); if (d == 0) { var t = lid.CreateTween(); t.TweenProperty(lid, "rotation", new Vector3(1.75f, 0, 0), 0.9f).SetTrans(Tween.TransitionType.Sine); Sfx.Play3D(n, AnnexMesh.AssetPath("chest167.wav"), 9); Say("The hasp crumbles. Coins, to the brim, black with age. Something has been pushed down in among them.", 6); return; }
            Low(d); Sfx.Play3D(n, AnnexMesh.AssetPath("coins167.wav"), 8); int k = 0; void Out(string nm, string tn) { var p = at + n.GlobalBasis * new Vector3(-0.26f + 0.26f * ((d + k) % 3), 0.45f, -0.5f - 0.1f * k); k++; Spawn(path, nm, tn, p); } var g = Good[Hash(path, 10 + d) % Good.Length]; int g1 = (int)(Hash(path, 11) % Good.Length); var q = Roll(path, 14) < Fine ? Better[Hash(path, 9) % Better.Length] : Good[(g1 + 1 + (int)(Hash(path, 15) % (Good.Length - 1))) % Good.Length];   // (never what the first dig gave)
            switch (d)
            {
                case 1: Out(g.n, g.t); Say("You dig in to the wrist. Near the top there's something that isn't old at all.", 4); break;
                case 2: for (int j = 0; j < 3; j++) Out("Coin", "coin"); Say("A handful comes loose from the lump. Under the black they're silver. A machine would take them.", 5); break;
                case 3: Out(q.n, q.t); Say($"To the elbow. {q.n}. It's cold, and dry, and this year's.", 5); break;
                default: if (path.Length >= 9 && Roll(path, 11) < Prize && Lost() is { } z) { Out(z.n, z.t); Say($"At the very bottom somebody has put a Foundation evidence bag. {z.n} is in it. It was reported lost.", 7); } else if (Roll(path, 13) < 0.5f) { Out("Clay Idol", IdolT); Say("At the very bottom, on its back, a little clay figure. It's facing you when you find it.", 6); } else { for (int j = 0; j < 2; j++) Out("Coin", "coin"); Say("Two more coins, and the bottom. Somebody has scratched a tally on it: forty-one.", 6); } break;
            }
        }, () => _chests.Exists(x => x.path == path && x.dug < Digs)); c.Roams = true; c.Half = new Vector3(0.5f, 0.62f, 0.33f);   // (a good bit taller than its solid part, or that hides it: it couldn't be opened, user 2026-12-28)
    }
    const int Digs = 4; const float Fine = 0.25f, Prize = 0.15f;   // the high grade things in a chest are the exception (user 2026-12-28); Prize: only in one nine rooms in or deeper
    /// <summary>A small SCP item that nobody has in their pocket or can see lying about: there's only one of each.</summary>
    (string n, string t)? Lost() { foreach (var (n, t) in new[] { ("SCP-170", Scp170.Temp), ("SCP-500-01", "scp500") }.OrderBy(x => Hash(x.Item2, 12))) if (t == "scp500" || !A.Facility.Items.Any(i => GodotObject.IsInstanceValid(i) && i.Data.TempName == t)) return (n, t); return null; }

    /// <summary>Things lying in rooms that aren't there just now are out of sight, though another room is in their place.</summary>
    void Things()
    {
        foreach (var i in A.Facility.Items) { if (!GodotObject.IsInstanceValid(i) || i.Data.Picked) { if (GodotObject.IsInstanceValid(i)) _lay.Remove(i.Data.Id); continue; } var p = i.GlobalPosition; if (p.X < 2000 || p.Y > -200) continue; if (!_lay.TryGetValue(i.Data.Id, out var path)) { var m = _in.OrderBy(x => x.At.DistanceSquaredTo(p)).First(); _lay[i.Data.Id] = path = m.Cur; } bool on = _in.Exists(m => m.Shown(path)); if (i.Data.Hidden == on) { i.Data.Hidden = !on; i.Visible = on; } }
        foreach (var (path, n) in _chestN) if (GodotObject.IsInstanceValid(n)) { bool on = _in.Exists(m => m.Shown(path)); if (n.Visible != on) { n.Visible = on; foreach (var b in n.GetChildren().OfType<StaticBody3D>()) b.CollisionLayer = on ? 1u : 0u; } }
    }

    // ---------------------------------------------------------------- what comes in after you

    /// <summary>Anything that was after them, and near: in it goes, and it's a good while finding its way out again.</summary>
    void Follow(PlayerController p) { foreach (var m in AnnexVoid.Monsters(A).ToList()) if (GodotObject.IsInstanceValid(m) && m.Visible && m is not (Npc106 or Npc966) && !AnnexVoid.Holds(m) && m.GlobalPosition.DistanceTo(p.GlobalPosition) < 11 && InsideLocal(L(m.GlobalPosition), 1.5f)) _after.Add((m, Rnd(2.5f, 4))); }
    readonly List<(Node3D n, float t)> _after = new();
    public override void Tick(float ft)
    {
        float dt = ft / 70f; _t += dt; if (Annex.PhotoMode) return; Trips(dt); Resend(dt); Eyes(); if (Players.Local is { } me && Painting(me)) AnnexHeldView.Scrubbing = 1; float want = _open && Players.All.Any(p => p.KillTimer >= 0 && p.GlobalPosition.DistanceTo(W(DoorAt)) < 3.2f) ? 1 : 0; float o = Mathf.MoveToward(_leafA, want, dt * 1.1f); if (o != _leafA) { _leafA = o; _leaf.Rotation = new Vector3(0, 1.9f * Mathf.SmoothStep(0, 1, o), 0); } foreach (var m in _in) m.Tick(dt); if ((_things -= dt) < 0) { _things = 0.15f; Things(); }
        for (int i = _after.Count - 1; i >= 0; i--) { var (n, t) = _after[i]; if (!GodotObject.IsInstanceValid(n)) { _after.RemoveAt(i); continue; } if ((t -= dt) > 0) { _after[i] = (n, t); continue; } _after.RemoveAt(i); float gone = Rnd(110, 260); AnnexVoid.Take(n, gone); Sound(AnnexMesh.AssetPath("door167.wav"), DoorAt + Vector3.Up, 12); SayNear(W(DoorAt), "It goes in, and the door swings shut behind it. You count to twenty. It doesn't come out.", 6, 14); foreach (var m in _in) if (m.On) { var c = m.At + Vector3.Up; Fx("steps", c.X, c.Y, c.Z); } if (Log) GD.Print($"[167] {n.Name} lost in there for {gone:0}"); }
    }
    float _things;

    // ---------------------------------------------------------------- doors, paint

    public override bool HeldClick(ItemNode held)
    {
        if (held.Data.TempName is not (PaintT or TwineT or IdolT)) return false; var m = Of(Player); bool inn = m is { On: true };
        if (held.Data.TempName == IdolT) Say(inn ? "It isn't looking at you. You didn't feel it turn. It's looking at a doorway." : "It's looking at you. You put it down facing the wall, once, to see.", 5); else if (held.Data.TempName == TwineT) { if (inn) m!.Twine(Player, held); else TieOutside(held); } else if (held.Data.State >= Cans) Say("The brush is dry, and so is the tin.", 4); return true;
    }
    public override void PlayerTick(float ft)
    {
        if (Player.KillTimer < 0) return; Stroke(); if (!_open || Of(Player) is not { On: false } m) return; var l = PlayerLocal; if (Mathf.Abs(l.X) < 0.8f && l.Z > DoorAt.Z + 0.14f && l.Z < DoorAt.Z + 1.2f && l.Y < 2.6f) m.Enter();
    }

    public override void SaveLive(Dictionary<string, string> into)
    {
        string k = Live.Key("167"); into[k] = Live.Of(_open, _key, _pages); into[k + ".dabs"] = Live.List(_dabs, d => Live.Of(d.Key, d.P, d.N, d.R)); into[k + ".trips"] = Live.List(_trips, t => Live.Of(t.P, t.Q)); into[k + ".been"] = Live.List(_been, x => Live.Of(x)); into[k + ".chests"] = Live.List(_chests, x => Live.Of(x.path, x.at, x.yaw, x.dug)); into[k + ".lay"] = Live.List(_lay, x => Live.Of(x.Key, x.Value)); into[k + ".in"] = Live.List(_in, m => Live.Of(m.On, m.Cur, m.Tw, m.Reeling, m.T, m.Tie ?? "-"));
    }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!Live.In(from, "167", 3, out var s)) return; _open = s.B(0); _key = s.B(1); _pages = s.I(2); _hook.Visible = !_key; ((Node3D)_leaf.FindChild("Lock", true, false)).Visible = !_open; _dabs.Clear(); foreach (var g in Live.Each(from, "167", ".dabs")) _dabs.Add(new Dab(g.I(0), g.V(1), g.V(2), g.F(3))); _dabNext = _dabs.Count; Repaint(); foreach (var t in _trips.ToList()) Cut(t); foreach (var g in Live.Each(from, "167", ".trips")) String(g.V(0), g.V(1)); _been.Clear(); foreach (var g in Live.Each(from, "167", ".been")) _been.Add(g.S(0)); foreach (var g in Live.Each(from, "167", ".chests")) if (!_chestN.ContainsKey(g.S(0))) Chest(g.S(0), g.V(1), g.F(2), g.I(3)); _lay.Clear(); foreach (var g in Live.Each(from, "167", ".lay")) _lay[g.I(0)] = g.S(1);
        int i = 0; foreach (var g in Live.Each(from, "167", ".in")) { if (i >= _in.Count) break; var m = _in[i++]; m.On = g.B(0); m.Cur = g.S(1); m.Tw = g.S(2); m.Reeling = g.B(3); m.T = g.F(4); m.Tie = g.Count > 5 && g.S(5) != "-" ? g.S(5) : null; m.Lay(); }
    }
    public override string Describe() => $"open {_open} key {_key} dabs {_dabs.Count} rooms {_dabKeys.Count} trips {_trips.Count} down {_down.Count} been {_been.Count} chests {_chests.Count} lights {string.Join(",", _in.SelectMany(m => m.Cells).Select(c => $"{c.L.Visible}/{c.L.LightEnergy:0.0}/{c.L.IsVisibleInTree()}"))} cam {Root.GetViewport()?.GetCamera3D()?.GlobalPosition:0} pages {_pages} after {_after.Count} void {AnnexVoid.Count} | " + string.Join(" ", _in.Select(m => $"[{m.Slot} on {m.On} '{m.Cur}' tw '{m.Tw}' tied {m.Tie ?? "-"} {m.Reeling} t {m.T:0}]")) + $" me {Player.GlobalPosition:0.0} floor {Player.IsOnFloor()} hunted {Player.Huntable} | {Messages.Text}";
    int _tst, _sweep; NpcHuman? _tn; void HeldTwine() { if (Of(Player) is { } m && Inv.Slots.FirstOrDefault(s => s?.Data.TempName == TwineT) is { } b) m.Twine(Player, b); }
    public override int StepTest => 16;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 167 {arg}: {s}"); _tst++; var m = _in[Mathf.Clamp(Player.Slot, 0, _in.Count - 1)]; if (_tst == 1) { _open = _key = true; if (arg != "bare") { Inv.PickItem(Item("Ball of Twine", TwineT, PlayerLocal)); Inv.PickItem(Item("Red Paint", PaintT, PlayerLocal)); } Player.Teleport(W(DoorAt + new Vector3(0, 0.1f, -1.4f)), Mathf.DegToRad(RootYawDeg + 180)); return; } if (arg == "black") { if (_tst == 2) Player.Teleport(W(DoorAt + new Vector3(0.35f, 0.7f, -2.1f)), Mathf.DegToRad(RootYawDeg + 170)); return; } if (_tst == 2) { m.Enter(); if (arg != "bare" && Inv.Slots.FirstOrDefault(i => i?.Data.TempName == TwineT) is { } tb) m.Twine(Player, tb); return; }
        void Walk(string to) { var (back, a, b) = Sides(m.Cur); int d = to.Length < m.Cur.Length ? back : to[^1] == '0' ? a : b; Player.Teleport(m.At + Offset(m.Cur) + Dir[d] * 5.6f, Mathf.Atan2(-Dir[d].X, -Dir[d].Z)); }
        switch (arg)
        {
            case "chest": if (_tst == 3) { Chest("0", m.At + new Vector3(-1.5f, 0, 0), 0.6f, -1); Player.Teleport(m.At + new Vector3(-0.9f, 0.7f, -1.0f), Mathf.DegToRad(150)); Player.PitchDeg = 38; } if (_tst >= 4 && _tst < 12) { var cn = _chestN["0"]; int was = _chests[^1].dug, items = Inv.WorldItems.Count; P($"press {A.PressAt(cn.GlobalPosition + Vector3.Up * (_tst == 4 ? 0.42f : 0.3f))} dug {was}->{_chests[^1].dug} items +{Inv.WorldItems.Count - items} | {Messages.Text}"); } break;
            case "brush": if (_tst == 3) { Inv.SelectedItem = Inv.Slots.First(s => s?.Data.TempName == PaintT); _dabs.Clear(); } if (_tst is 4 or 9) { if (_tst == 9) Player.Teleport(W(new Vector3(2.0f, 0.7f, 1.5f)), Mathf.DegToRad(RootYawDeg)); else Player.Teleport(m.At + new Vector3(2.6f, 0.7f, -3.6f), 0); _sweep = 60; } if (_tst % 3 == 2) P($"{Describe()} state {Inv.SelectedItem?.Data.State:0.00} | {Messages.Text}"); break;
            case "tie": if (_tst == 3) Walk("0"); if (_tst == 5) Walk("00"); if (_tst == 7) HeldTwine(); if (_tst == 9) HeldTwine(); if (_tst == 10) Walk("0"); if (_tst == 12) Walk(""); if (_tst == 14) HeldTwine(); if (_tst > 2) P(Describe() + " ball " + Inv.Slots.FirstOrDefault(s => s?.Data.TempName == TwineT)?.Data.State + " | " + Messages.Text); break;
            case "trip": if (_tst == 3) { Player.Teleport(W(new Vector3(0, 0.7f, 3.2f)), 0); String(W(new Vector3(-1.4f, 0.21f, 2f)), W(new Vector3(1.4f, 0.21f, 2f))); _tn = Human(NpcHuman.Kind.ClassD, new Vector3(0, 0, 0.9f), 180, "D-1670"); _tn.MakeAutonomous(HumanRole.ClassD, _tn.GlobalPosition, 0); } if (_tst is >= 4 and < 12 && _tn != null) { if (_tst < 8) { _tn.GlobalPosition = W(new Vector3(0, 0, 0.9f + 0.35f * (_tst - 3))) with { Y = _tn.GlobalPosition.Y }; } P($"{Describe()} tilt {_tn.ModelTilt} | {Messages.Text}"); } if (_tst == 12) { String(W(new Vector3(-1.4f, 0.21f, 2f)), W(new Vector3(1.4f, 0.21f, 2f))); P("untie " + A.PressAt(W(new Vector3(0, 0.21f, 2f))) + " trips " + _trips.Count); } break;
            case "door": if (_tst == 2) { m.Leave(); } if (_tst == 4) { Player.Teleport(W(DoorAt + new Vector3(0, 0.7f, -0.9f)), Mathf.DegToRad(RootYawDeg + 180)); } if (_tst == 6) Player.Teleport(W(DoorAt + new Vector3(0.1f, 0.7f, 0.3f)), Mathf.DegToRad(RootYawDeg + 180)); if (_tst == 9) Player.Teleport(m.At + new Vector3(0, 0.7f, -In - 0.3f), 0); P($"{Describe()} at {PlayerLocal:0.0} yaw {Player.YawDeg:0} root {RootYawDeg:0}"); break;
            case "plan": if (_tst == 3) { var all = new List<string> { "" }; for (int i = 0; i < all.Count && all.Count < 127; i++) { all.Add(all[i] + "0"); all.Add(all[i] + "1"); } P("ways " + string.Concat(all.Select(x => { var (b, u, v) = Sides(x); return $"{b}{u}{v}"; })).Aggregate(17u, (h, c) => h * 31 + c)); P("finds " + string.Join(" ", all.Where(x => x.Length >= 2 && Roll(x, 3) is var r && (r > 0.93f - 0.004f * x.Length || r > 0.8f && x.Length >= 3 || r < 0.1f + 0.012f * x.Length && x.Length >= 4)).Take(12)) + " | left " + string.Join(" ", all.Skip(1).SelectMany(x => Leavings(Key(x), x.Length).Select(l => x + ":" + l.model[8..])).Take(8))); } break;
            case "show": if (_tst == 3) { var all = AnnexModels20e.Lab.Concat(AnnexModels20e.Wild).Concat(AnnexModels20e.Old).Concat(AnnexModels20e.Late).ToList(); for (int i = 0; i < all.Count; i++) { var n = AnnexModels.Make("left167_" + all[i])!; A.AddChild(n); n.GlobalPosition = m.At + new Vector3(-3.4f + i % 6 * 1.4f, 0, -1.6f + i / 6 * 1.7f); n.Rotation = new Vector3(0, Mathf.Pi, 0); } } if (_tst >= 4) { int q = (_tst - 4) / 8 % 4; Player.Teleport(m.At + new Vector3(-3.0f + q * 2, 0.9f, q == 3 ? -3.6f : -2.9f), Mathf.Pi); Player.PitchDeg = q == 3 ? 2 : 34; } break;
            case "look": case "look0": if (_tst >= 8) { int q = (_tst - 8) / 8 % 4; Player.Teleport(m.At + Offset(m.Cur) + new Vector3(0, 0.9f, 0), q * Mathf.Pi / 2 + 0.6f); Player.PitchDeg = 8; } if (arg == "look" && _tst is >= 3 and < 6) Walk(m.Cur + (Hash(m.Cur, 77) % 2 == 0 ? "0" : "1")); if (_tst == 8) P(Describe() + " | " + string.Join(" ", Leavings(Key(m.Cur), m.Cur.Length))); break;
            case "deep": if (_tst % 2 == 0 && m.Cur.Length < 20) Walk(m.Cur + (Hash(m.Cur, 77) % 2 == 0 ? "0" : "1")); if (_tst % 4 == 1) P(Describe()); break;
            case "back": if (_tst < 14) Walk(m.Cur + "1"); else if (m.Cur != "") Walk(m.Cur[..^1]); else if (m.On) m.Leave(); P(Describe()); break;
            case "paint": if (_tst is 4 or 7) Walk(m.Cur + "1"); if (_tst is 5 or 8) { Inv.SelectedItem = Inv.Slots.First(s => s?.Data.TempName == PaintT); HeldClick(Inv.SelectedItem!); P(Describe()); } break;
            case "drop": if (_tst == 4) Walk("0"); if (_tst == 6) { Inv.DropItem(Inv.Slots.First(s => s?.Data.TempName == PaintT)!); } if (_tst == 9) Walk("00"); if (_tst == 12) Walk("000"); if (_tst == 15) Walk("00"); if (_tst == 18) Walk("0"); P($"{m.Cur}: " + string.Join(",", A.Facility.Items.Where(i => _lay.ContainsKey(i.Data.Id)).Select(i => $"{i.Data.Name} in '{_lay[i.Data.Id]}' seen {i.Visible}"))); break;
            case "starve": if (_tst == 3) m.T = 958; if (_tst == 6) Player.Bloodloss = 95; if (_tst % 4 == 0) P(Describe()); break;
            case "chased": if (_tst == 3) { m.Leave(); AnnexVoid.TestMonster(A, Player, W(new Vector3(0, 0.9f, 1.5f))); } if (_tst == 4) m.Enter(); if (_tst % 4 == 0) P(Describe()); break;
        }
    }

    const string DocText = "Item #: SCP-167\nObject Class: Safe\n\nSpecial Containment Procedures: The door of SCP-167 is padlocked whenever nobody is studying it. The key is signed for, with the permission of the Level 3 staff assigned to it. **Nobody goes in without a ball of twine.**\n\nDescription: SCP-167 is a cube of shiny white plastic, about ten metres a side, with a metal door in one face.\n\nInside there is one room, the size of the cube. It has a doorway in two of its other three walls. Each leads to another room exactly like it, with two more doorways. This goes on for as far as anyone has gone. Nothing decides which wall has no doorway.\n\nIt isn't Euclidean. Two researchers took two different ways to what should have been the same room. Each arrived. **Neither saw the other.**\n\nSomebody was there before us: near the door there are red dots painted beside the way back. Things have been found: idols from about 500 BCE, chests from about 1500 CE, and some items of ours.\n\n— original article: gscshoyru (CC BY-SA 3.0)";
    const string Klein = "DOCUMENT 167-08\n\nTo all research staff.\n\nAs most of you know, one of our colleagues was filmed going into SCP-167 several days ago WITHOUT TWINE. They haven't come back. The search teams have found nothing.\n\nLet it remind you how easy it is.\n\n- One ball does FIFTEEN ROOMS. Wind it in as you come back and you can use it again.\n- Paint lasts. Put a dot beside the doorway you CAME IN BY. Not the other ones.\n- It gets darker. There are no lamps, so don't look for the switch.\n- If you're in there because something is chasing you: it will follow, and it will get lost. **So will you.**\n\nAnyone else who goes in without twine will be moved to a facility for Keter-class items, where they'll have every reason to learn to follow rules quickly.\n\nDr. Klein";
}
