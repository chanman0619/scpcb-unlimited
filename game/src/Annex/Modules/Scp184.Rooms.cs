using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>SCP-184's rooms: a grid of this map's own rooms, one more every few minutes. Those near a player are built; the rest are a line in a list.</summary>
public sealed partial class Scp184
{
    sealed class Cell { public int X, Z, Kind, Rot, Depth, Seed; public bool Seen; public Node3D? N; public readonly Node3D?[] Plug = new Node3D?[4]; public int Dress = -1; }
    sealed record Room(string Name, RoomTemplate? T, bool[] Open) { public readonly (float l, float r, float h, float z)[] Gap = { (1.25f, 1.25f, 2.9f, 7.87f), (1.25f, 1.25f, 2.9f, 7.87f), (1.25f, 1.25f, 2.9f, 7.87f), (1.25f, 1.25f, 2.9f, 7.87f) }; }
    readonly List<Cell> _cells = new(); readonly Dictionary<(int, int), Cell> _grid = new(); readonly List<Room> _kinds = new(); bool _forceBent;
    static readonly (int x, int z)[] Step = { (0, -1), (1, 0), (0, 1), (-1, 0) };   // as they'd be on a plan: which way each side of a room looks
    static readonly string[] Copied = { "room2", "room2_2", "room2_3", "room2_4", "room2_5", "room2c", "room2c2", "room3", "room3_2", "room4", "room4_2", "endroom", "endroom2", "room2pipes", "room2pipes2", "room3z2", "room2z3", "room2z3_2", "room2cz3", "room3z3", "room4z3", "room2offices", "room2offices3", "room2toilets", "room1archive" };
    Vector3 Mid(Cell c) => At + new Vector3(c.X * Pitch, 0, c.Z * Pitch); Cell? Front => _front; Cell? _front;
    static uint Mix(int seed, int salt) { uint h = (uint)seed * 2654435761u ^ (uint)salt * 0x9E3779B9u; h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; return h ^ h >> 15; } static float Roll(Cell c, int salt) => Mix(c.Seed, salt) % 100000 / 100000f;

    /// <summary>The rooms of this map that are worth copying, and which sides of each are open (by whether there's floor out to the edge).</summary>
    void Kinds()
    {
        _kinds.Add(new Room("bent", null, new[] { true, false, true, false })); var on = A.Facility.Layout?.Rooms.Select(r => r.Template.Name).ToHashSet() ?? new(); bool any = Copied.Any(on.Contains);
        foreach (var n in Copied)
        {
            var t = A.Facility.Templates.Find(x => x.Name == n); if (t == null || any && !on.Contains(n) || A.Facility.GetRMesh(t) is not { } m) continue; var open = new bool[4]; for (int d = 0; d < 4; d++) open[d] = Floor(m, Step[d].x * 7.7f, Step[d].z * 7.7f); int k = open.Count(o => o), want = t.Shape switch { RoomShape.Room1 => 1, RoomShape.Room2 or RoomShape.Room2C => 2, RoomShape.Room3 => 3, _ => 4 };
            if (k != want) { if (false) GD.Print($"[184] {n}: {k} open sides, not {want}: left out"); continue; } var rm = new Room(n, t, open); for (int d = 0; d < 4; d++) if (open[d]) rm.Gap[d] = Doorway(m, d); _kinds.Add(rm); if (Log) GD.Print($"[184] {n}: ways out {string.Join(" ", rm.Gap.Where((_, d) => open[d]).Select(q => $"{q.l:0.00}+{q.r:0.00}x{q.h:0.00}@{q.z:0.00}"))}");
        }
        if (Log) GD.Print($"[184] rooms to copy: {string.Join(", ", _kinds.Select(k => k.Name + ":" + string.Concat(k.Open.Select(o => o ? '1' : '0'))))}");
    }
    /// <summary>How wide (to the left and to the right, looking out) and how high the way through a room's end wall is, and how far out that wall stands.</summary>
    static (float l, float r, float h, float z) Doorway(RMesh m, int d)
    {
        var o = new Vector3(Step[d].x, 0, Step[d].z); var rt = new Vector3(-o.Z, 0, o.X); var tri = new List<(Vector3 a, Vector3 b, Vector3 c)>(); Vector3 T(System.Numerics.Vector3 v) { var p = Units.FromBlitz(v, RMesh.RoomScale); return new Vector3(p.Dot(rt), p.Y, p.Dot(o)); }
        foreach (var s in m.Surfaces) if (!s.IsAlpha) for (int i = 0; i + 2 < s.Indices.Length; i += 3) { Vector3 a = T(s.Positions[s.Indices[i]]), b = T(s.Positions[s.Indices[i + 1]]), c = T(s.Positions[s.Indices[i + 2]]); if (Mathf.Max(a.Z, Mathf.Max(b.Z, c.Z)) > 7.5f && Mathf.Min(Mathf.Abs(a.X), Mathf.Min(Mathf.Abs(b.X), Mathf.Abs(c.X))) < 2.5f) tri.Add((a, b, c)); }
        float at = 0; bool Wall(float x, float y) { foreach (var (a, b, c) in tri) { float E(Vector3 p, Vector3 q) => (q.X - p.X) * (y - p.Y) - (q.Y - p.Y) * (x - p.X); float e0 = E(a, b), e1 = E(b, c), e2 = E(c, a); if (!(e0 >= 0 && e1 >= 0 && e2 >= 0 || e0 <= 0 && e1 <= 0 && e2 <= 0)) continue; float ar = e0 + e1 + e2; if (Mathf.Abs(ar) < 1e-6f) continue; float z = (c.Z * e0 + a.Z * e1 + b.Z * e2) / ar; if (z > 7.5f && z < 8.3f) { at = z; return true; } } return false; }
        float Side(int s) { for (float x = 0.3f; x < 1.6f; x += 0.01f) if (Wall(s * x, 1.313f)) return x; return 1.6f; } float h = 1.8f; while (h < 3.3f && !Wall(0.013f, h)) h += 0.01f; float z0 = 7.5f; foreach (float x in new[] { 0.9f, 1.05f, 1.2f }) foreach (int s in new[] { -1, 1 }) if (Wall(s * x, 1.313f)) z0 = Mathf.Max(z0, at); return (Side(-1), Side(1), h, z0 < 7.51f ? 7.75f : Mathf.Min(z0, 7.98f));
    }
    (float l, float r, float h, float z) Gap(Cell c, int d) => _kinds[c.Kind].Gap[(d - c.Rot + 4) % 4];
    static readonly Dictionary<(int, int, int, int, int), ArrayMesh> _collars = new(); static readonly List<(Vector3 at, Vector3 size)> _cb = new();
    /// <summary>What stands between two rooms: a frame that fits the narrower of the two ways through, and the wall round it filled in from both sides (user 2026-12-29: the backs of the frames could be seen through).</summary>
    void Collar(Node3D s, Cell c, Cell o, int d)
    {
        var a = Gap(c, d); var b = Gap(o, (d + 2) % 4); float l = Mathf.Min(a.l, b.r), r = Mathf.Min(a.r, b.l), h = Mathf.Min(a.h, b.h), z0 = a.z - 8, z1 = Pitch - b.z - 8, g = z1 - z0; var key = ((int)(l * 100), (int)(r * 100), (int)(h * 100), (int)(z0 * 100), (int)(z1 * 100));
        // (filling first, then the lining, which stands a little proud of both walls)
        _cb.Clear(); const float Out = 2.6f, Top = 4.2f, In = 0.03f, Z = 0.012f; float zc = (z0 + z1) / 2, zf = Mathf.Max(0.02f, g - 2 * Z), zl = g + 0.05f; _cb.Add((new Vector3(-(l + Out) / 2, Top / 2, zc), new Vector3(Out - l, Top, zf))); _cb.Add((new Vector3((r + Out) / 2, Top / 2, zc), new Vector3(Out - r, Top, zf))); _cb.Add((new Vector3((r - l) / 2, (h + Top) / 2, zc), new Vector3(l + r, Top - h, zf)));
        _cb.Add((new Vector3(-l + In / 2 - 0.02f, h / 2, zc), new Vector3(In + 0.04f, h, zl))); _cb.Add((new Vector3(r - In / 2 + 0.02f, h / 2, zc), new Vector3(In + 0.04f, h, zl))); _cb.Add((new Vector3((r - l) / 2, h - In / 2 + 0.02f, zc), new Vector3(l + r + 0.08f, In + 0.04f, zl + 0.004f)));
        _cb.Add((new Vector3((r - l) / 2, -0.115f, zc), new Vector3(l + r, 0.25f, zl + 0.012f)));   // (a sill)
        if (!_collars.TryGetValue(key, out var m)) { m = new ArrayMesh(); for (int k = 0; k < 2; k++) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); for (int i = k * 3; i < (k == 0 ? 3 : 7); i++) st.AppendFrom(new BoxMesh { Size = _cb[i].size }, 0, new Transform3D(Basis.Identity, _cb[i].at)); st.Commit(m); m.SurfaceSetMaterial(k, k == 0 ? Blank : AnnexKit.Mat("metal3.jpg", new Color(0.42f, 0.43f, 0.45f))); } _collars[key] = m; }
        s.AddChild(new MeshInstance3D { Mesh = m, Position = new Vector3(0, 0, 8), Name = "Collar184" }); var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = new Vector3(0, 0, 8) }; s.AddChild(body); for (int i = 0; i < 3; i++) body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = _cb[i].size }, Position = _cb[i].at });
    }
    static bool Floor(RMesh m, float x, float z)
    {
        foreach (var s in m.Surfaces)
        {
            if (s.IsAlpha) continue; for (int i = 0; i + 2 < s.Indices.Length; i += 3)
            {
                Vector3 a = Units.FromBlitz(s.Positions[s.Indices[i]], RMesh.RoomScale), b = Units.FromBlitz(s.Positions[s.Indices[i + 1]], RMesh.RoomScale), c = Units.FromBlitz(s.Positions[s.Indices[i + 2]], RMesh.RoomScale); if (Mathf.Abs(a.Y) > 0.12f || Mathf.Abs(b.Y) > 0.12f || Mathf.Abs(c.Y) > 0.12f) continue;
                float E(Vector3 p, Vector3 q) => (q.X - p.X) * (z - p.Z) - (q.Z - p.Z) * (x - p.X); float e0 = E(a, b), e1 = E(b, c), e2 = E(c, a); if (e0 >= 0 && e1 >= 0 && e2 >= 0 || e0 <= 0 && e1 <= 0 && e2 <= 0) return true;
            }
        }
        return false;
    }
    bool Opens(Cell c, int d) => _kinds[c.Kind].Open[(d - c.Rot + 4) % 4]; Cell? Next(Cell c, int d) => _grid.GetValueOrDefault((c.X + Step[d].x, c.Z + Step[d].z)); bool Joined(Cell c, int d) => Opens(c, d) && Next(c, d) is { } o && Opens(o, (d + 2) % 4);

    void Put(int x, int z, int kind, int rot, int depth, int seed)
    {
        if (_grid.ContainsKey((x, z)) || kind >= _kinds.Count) return; var c = new Cell { X = x, Z = z, Kind = kind, Rot = rot, Depth = depth, Seed = seed }; _cells.Add(c); _grid[(x, z)] = c; if (_front == null || z < _front.Z) _front = c; foreach (var o in _cells) if (o.N != null && Math.Abs(o.X - x) + Math.Abs(o.Z - z) <= 1 || o.N != null && o.X == 0) Close(o);
    }
    void Clear() { foreach (var c in _cells) c.N?.QueueFree(); _cells.Clear(); _grid.Clear(); _front = null; }

    /// <summary>One more, on some open end that nobody's near enough to be watching.</summary>
    bool Grow(bool first)
    {
        if (_cells.Count == 0) { int k0 = Pick(2, true); Fx("cell", 0, 0, k0, Straight(k0), 0, Rng.Next(1, 900000)); return true; }
        var ends = new List<(Cell c, int d)>(); foreach (var c in _cells) for (int d = 0; d < 4; d++) if (Opens(c, d) && Next(c, d) == null && c.Z + Step[d].z >= 0 && !(c == _front && d == 0)) { var at = Mid(c) + new Vector3(Step[d].x, 0, Step[d].z) * 8; if (first || Players.All.All(p => p.GlobalPosition.DistanceTo(at) > 13)) ends.Add((c, d)); }
        if (ends.Count == 0) return false;
        for (int tries = 0; tries < 30; tries++)
        {
            var (c, d) = ends[Rng.Next(ends.Count)]; int x = c.X + Step[d].x, z = c.Z + Step[d].z; float r = Rng.NextSingle(); int sides = r < 0.5f ? 2 : r < 0.75f ? 3 : r < 0.88f ? 4 : 1; int kind = c.Depth >= 3 && Rng.NextSingle() < 0.22f ? 0 : Pick(sides, false); if (kind < 0) continue; int back = (d + 2) % 4; var rots = Enumerable.Range(0, 4).Where(q => _kinds[kind].Open[(back - q + 4) % 4]).ToList(); if (rots.Count == 0) continue; int rot = rots[Rng.Next(rots.Count)];
            // never the last of the ways on
            int free = 0; for (int s = 0; s < 4; s++) if (s != back && _kinds[kind].Open[(s - rot + 4) % 4] && !_grid.ContainsKey((x + Step[s].x, z + Step[s].z)) && z + Step[s].z >= 0) free++; if (free == 0 && Ends() <= 1) continue;
            Fx("cell", x, z, kind, rot, c.Depth + 1, Rng.Next(1, 900000)); if (!first) Fx("grow", x, z); if (Log && !first) GD.Print($"[184] room {_cells.Count}: {_kinds[kind].Name} at {x},{z}, {c.Depth + 1} deep"); if (!first) foreach (var p in Players.All) if (Within(p.GlobalPosition) && Rng.Next(3) == 0) using (Players.FocusOn(p)) Say("Somewhere further in, a long way down, stone moves. Then there's a draught.", 5); return true;
        }
        return false;
    }
    int Ends() { int n = 0; foreach (var c in _cells) for (int d = 0; d < 4; d++) if (Opens(c, d) && Next(c, d) == null && c.Z + Step[d].z >= 0 && !(c == _front && d == 0)) n++; return n; }
    int Pick(int sides, bool straight) { var l = new List<int>(); for (int i = 1; i < _kinds.Count; i++) if (_kinds[i].Open.Count(o => o) == sides && (!straight || _kinds[i].Open[0] == _kinds[i].Open[2])) l.Add(i); return l.Count == 0 ? straight ? 0 : -1 : l[Rng.Next(l.Count)]; }
    int Straight(int kind) => _kinds[kind].Open[0] ? Rng.Next(2) * 2 : 1 + Rng.Next(2) * 2;
    /// <summary>The way back: one room more between them and the door, while they're not looking.</summary>
    bool Lengthen(bool force = false)
    {
        if (_front == null) return false; if (!force) foreach (var p in Players.All) if (Within(p.GlobalPosition) && p.GlobalPosition.DistanceTo(Mid(_front)) < 22) return false; int k = _forceBent || Rng.Next(4) == 0 ? 0 : Pick(2, true); Fx("cell", _front.X, _front.Z - 1, k, Straight(k), 0, Rng.Next(1, 900000)); if (Log) GD.Print($"[184] the way back is {-_front.Z} rooms longer"); return true;
    }

    // ---------------------------------------------------------------- those that are really there

    void Stream(bool now)
    {
        int made = 0; foreach (var c in _cells)
        {
            var m = Mid(c); float d = 9999; foreach (var p in Players.All) if (Within(p.GlobalPosition)) d = Mathf.Min(d, p.GlobalPosition.DistanceTo(m)); if (c.N != null) { if (d > 62) { c.N.QueueFree(); c.N = null; Array.Clear(c.Plug); c.Dress = -1; } else if (c.Dress > 0 && --c.Dress == 0) Things(c); continue; }
            if (d > (now ? 20 : 46) || !now && made > 0) continue; made++; Raise(c);
        }
    }
    void Raise(Cell c)
    {
        var k = _kinds[c.Kind]; Node3D n; if (k.T == null) n = Bent(Roll(c, 1) < 0.5f ? 1 : -1); else { n = (Node3D)A.Facility.Prototype(k.T)!.Duplicate(); foreach (var l in n.FindChildren("Omni", "OmniLight3D", true, false)) ((OmniLight3D)l).Visible = true; Muddle(c, n); }
        n.Name = $"r184_{c.X}_{c.Z}"; n.SetMeta(AnnexRoomSync.OwnAnim, true); n.Rotation = new Vector3(0, -Mathf.Pi / 2 * c.Rot, 0); n.Position = Mid(c) - A.GlobalPosition; A.AddChild(n); c.N = n; Close(c); c.Dress = 3;
    }
    /// <summary>Its open sides that lead nowhere yet: a wall across them, with something like a door on it. The first room's own way out is one of these.</summary>
    void Close(Cell c)
    {
        for (int d = 0; d < 4; d++)
        {
            bool front = c == _front && d == 0; int want = !Opens(c, d) ? 0 : Joined(c, d) ? _cells.IndexOf(c) < _cells.IndexOf(Next(c, d)!) ? 3 : 0 : front ? 2 : 1; int have = c.Plug[d] == null ? 0 : (int)c.Plug[d]!.GetMeta("k"); if (want == have) continue; c.Plug[d]?.QueueFree(); c.Plug[d] = null; if (want == 0) continue;
            var s = new Node3D { Rotation = new Vector3(0, new[] { Mathf.Pi, Mathf.Pi / 2, 0, -Mathf.Pi / 2 }[d] - c.N!.Rotation.Y, 0) }; s.SetMeta("k", want); c.N.AddChild(s); c.Plug[d] = s; if (want == 3) { Collar(s, c, Next(c, d)!, d); continue; } var b = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 }; s.AddChild(b); b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(8, 6, 0.1f) }, Position = new Vector3(0, 2.95f, 7.93f) }); s.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(8, 6) }, MaterialOverride = Blank, Position = new Vector3(0, 3, 7.88f), RotationDegrees = new Vector3(0, 180, 0) });
            var f = new Node3D { Position = new Vector3(0, 0, 7.88f) }; s.AddChild(f); if (front) { f.AddChild(AnnexModels.Make("way184")!); Gloom(f); } else f.AddChild(AnnexModels.Make(Roll(c, 40 + d) < 0.5f ? "blank184" : "blankshut184")!); f.AddChild(new OmniLight3D { Position = new Vector3(0, 2.7f, -1.6f), OmniRange = 5, LightEnergy = 1.3f, LightColor = new Color(1, 0.94f, 0.84f) });
        }
    }
    static StandardMaterial3D? _blank; static StandardMaterial3D Blank => _blank ??= Scaled(4, 2); static StandardMaterial3D? _sleeve; static StandardMaterial3D Sleeve => _sleeve ??= Scaled(4.4f, 4);
    static StandardMaterial3D Scaled(float u, float v) { var m = (StandardMaterial3D)AnnexKit.Mat("concretewall.jpg", new Color(0.7f, 0.7f, 0.69f)).Duplicate(); m.Uv1Scale = new Vector3(u, v, 1); return m; }

    /// <summary>The further in, the more of its surfaces have each other's stuff on them.</summary>
    void Muddle(Cell c, Node3D n)
    {
        int k = Mathf.Min(4, c.Depth / 2); if (k == 0) return; var ms = n.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Mesh is ArrayMesh).OrderByDescending(m => m.Mesh.GetSurfaceCount()).FirstOrDefault(); if (ms == null) return; var on = new List<int>(); for (int i = 0; i < ms.Mesh.GetSurfaceCount(); i++) if (ms.Mesh.SurfaceGetMaterial(i) is ShaderMaterial m && m.GetShaderParameter(Sn.Of("diffuse_tex")).VariantType == Variant.Type.Object && m.GetShaderParameter(Sn.Of("lightmap_tex")).VariantType == Variant.Type.Object) on.Add(i);
        for (int i = 0; i < k && on.Count > 1; i++) { int a = on[(int)(Mix(c.Seed, 60 + i) % on.Count)], b = on[(int)(Mix(c.Seed, 70 + i) % on.Count)]; if (a == b) continue; var m = (ShaderMaterial)ms.Mesh.SurfaceGetMaterial(a).Duplicate(); m.SetShaderParameter(Sn.Of("diffuse_tex"), ((ShaderMaterial)ms.Mesh.SurfaceGetMaterial(b)).GetShaderParameter(Sn.Of("diffuse_tex"))); ms.SetSurfaceOverrideMaterial(a, m); }
    }

    static readonly (string n, string t)[] Good = { ("First Aid Kit", "firstaid"), ("18V Battery", "18vbat"), (Guns.MagName, Guns.Mag), ("ReVision Eyedrops", "eyedrops"), ("Level 2 Key Card", "key2") }, Better = { ("Level 3 Key Card", "key3"), ("Ballistic Vest", "vest"), ("Night Vision Goggles", "nvgoggles"), ("Level 4 Key Card", "key4") }, Wrong = { ("Key Card (?)", WoodCard), ("First Aid Kit (?)", GlassKit), ("9V Battery (?)", StoneCell) };
    /// <summary>What's on its walls (the same on every machine) and, the first time, what's lying in it.</summary>
    void Things(Cell c)
    {
        if (c.N == null || c.Depth == 0) return; var space = A.GetWorld3D().DirectSpaceState; int k = Mathf.Min(7, 1 + c.Depth), s = 100; var had = new List<Vector3>();
        for (int i = 0; i < k; i++)
            for (int t = 0; t < 8; t++)
            {
                s += 4; float a = Roll(c, s) * Mathf.Tau; var o = Mid(c) + new Vector3((Roll(c, s + 1) - 0.5f) * 2.4f, 1.5f, (Roll(c, s + 2) - 0.5f) * 2.4f); var h = space.Cast(Ray.Q(o, o + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 11, 1)); if (h.Count == 0 || Mathf.Abs(h.Normal.Y) > 0.05f || had.Any(p => p.DistanceTo(h.Position) < 1.5f)) continue; float r = Roll(c, s + 3); string m = r < 0.3f ? "keypad184" : r < 0.5f && c.Depth > 1 ? "medkit184" : r < 0.72f ? "sign184" : c.Depth > 2 ? "blankshut184" : "keypad184"; bool door = m == "blankshut184"; var n = (h.Normal with { Y = 0 }).Normalized(); float y = door ? 0 : m == "sign184" ? 2.05f : 1.35f + (c.Depth > 4 ? (Roll(c, s + 50) - 0.5f) * 1.6f : 0); if (!Flat(space, h.Position with { Y = At.Y }, n, door ? 0.85f : 0.34f, door ? 0.25f : y - 0.2f, door ? 2.4f : y + 0.2f)) continue;
                had.Add(h.Position); var g = AnnexModels.Make(m)!; c.N.AddChild(g); g.GlobalPosition = (h.Position with { Y = At.Y + y }) + n * 0.003f; g.GlobalRotation = new Vector3(0, Mathf.Atan2(-n.X, -n.Z), c.Depth > 5 && !door ? (Roll(c, s + 51) - 0.5f) * 1.2f : 0); break;
            }
        if (c.Seen || ScpcbD.Game.GameRoot.NetPuppet) return; c.Seen = true; int put = Roll(c, 20) < 0.45f ? 1 : 0; if (c.Depth >= 5 && Roll(c, 21) < 0.4f) put++;
        for (int i = 0; i < put; i++)
        {
            var o = Mid(c) + new Vector3((Roll(c, 22 + i) - 0.5f) * 2.6f, 1.2f, (Roll(c, 24 + i) - 0.5f) * 2.6f); var h = space.Cast(Ray.Q(o, o + Vector3.Down * 2, 1)); if (h.Count == 0 || h.Normal.Y < 0.9f) continue; bool real = Roll(c, 26 + i) < 0.42f; var (nm, tn) = real ? c.Depth >= 5 && Roll(c, 28 + i) < 0.35f ? Better[Mix(c.Seed, 30 + i) % Better.Length] : Good[Mix(c.Seed, 32 + i) % Good.Length] : Wrong[Mix(c.Seed, 34 + i) % Wrong.Length]; var p = h.Position + Vector3.Up * 0.1f; A.Facility.SpawnItem(nm, tn, p.X / K, p.Y / K, -p.Z / K); if (Log) GD.Print($"[184] {nm} in {c.X},{c.Z} ({c.Depth} deep)");
        }
    }

    /// <summary>A plain corridor as it might be remembered: it sets off straight, swings out, leans over, and comes back.</summary>
    static Node3D Bent(int way)
    {
        var root = new Node3D(); const int N = 40; const float W = 1.25f, T = 2.9f; Vector3 P(int i, float x, float y) { float q = (float)i / N, e = Mathf.Pow(Mathf.Sin(q * Mathf.Pi), 2), r = way * 0.3f * Mathf.Sin(q * Mathf.Tau) * e; var c = new Vector3(way * 2.6f * e, 0.5f * e, -8 + 16 * q); return c + new Vector3(x * Mathf.Cos(r) - y * Mathf.Sin(r), x * Mathf.Sin(r) + y * Mathf.Cos(r), 0); }
        void Face(string tex, Color tint, bool wall, params (float x, float y)[] line)
        {
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); for (int j = 0; j + 1 < line.Length; j++) { var (a, b) = (line[j], line[j + 1]); float w = new Vector2(a.x - b.x, a.y - b.y).Length() / 2; for (int i = 0; i < N; i++) { Vector3 p0 = P(i, a.x, a.y), p1 = P(i, b.x, b.y), p2 = P(i + 1, b.x, b.y), p3 = P(i + 1, a.x, a.y); float v0 = i * 0.2f, v1 = v0 + 0.2f, ta = 1 - a.y / T, tb = 1 - b.y / T; foreach (var (p, u, v) in new[] { (p0, 0f, v0), (p1, w, v0), (p2, w, v1), (p0, 0f, v0), (p2, w, v1), (p3, 0f, v1) }) { st.SetUV(wall ? new Vector2(v, u > 0 ? tb : ta) : new Vector2(u, v)); st.AddVertex(p); } } }
            st.GenerateNormals(); var m = AnnexMesh.Keep(st); root.AddChild(new MeshInstance3D { Mesh = m, MaterialOverride = AnnexKit.Mat(tex, tint) }); var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 }; var sh = m.CreateTrimeshShape(); sh.BackfaceCollision = true; body.AddChild(new CollisionShape3D { Shape = sh }); root.AddChild(body);
        }
        Face("tilefloor.jpg", new Color(0.75f, 0.74f, 0.7f), false, (W, 0), (-W, 0)); Face("ceiling.jpg", new Color(0.8f, 0.8f, 0.78f), false, (-W, T), (W, T)); Face("whitewall.jpg", new Color(0.78f, 0.77f, 0.72f), true, (-W, 0), (-W, T)); Face("whitewall.jpg", new Color(0.78f, 0.77f, 0.72f), true, (W, T), (W, 0));
        for (int s = -1; s <= 1; s += 2) { var b = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 }; root.AddChild(b); foreach (var (at, size) in new[] { (new Vector3(-2.7f, 2.5f, s * 7.93f), new Vector3(2.9f, 6, 0.12f)), (new Vector3(2.7f, 2.5f, s * 7.93f), new Vector3(2.9f, 6, 0.12f)), (new Vector3(0, 4.2f, s * 7.93f), new Vector3(2.5f, 2.6f, 0.12f)) }) { root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = Sleeve, Position = at }); b.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at }); } }
        foreach (int i in new[] { 5, 15, 25, 35 }) { var p = P(i, 0, T - 0.07f); root.AddChild(new OmniLight3D { Position = P(i, 0, T - 0.5f), OmniRange = 6.5f, LightEnergy = i == 25 ? 0.35f : 1.0f, LightColor = new Color(1, 0.96f, 0.86f) }); root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.06f, 1.1f) }, MaterialOverride = AnnexMesh.Solid(new Color(0.95f, 0.94f, 0.88f), 0.6f, 0, i == 25 ? 0.25f : 1.5f), Position = p, Rotation = new Vector3(0, 0, way * 0.3f * Mathf.Sin((float)i / N * Mathf.Tau) * Mathf.Pow(Mathf.Sin((float)i / N * Mathf.Pi), 2)) }); }
        return root;
    }

    // ---------------------------------------------------------------- being in there

    static readonly string[] Lines = { "", "The same hall again. It's very good. The scratches are in the right places.", "There's a keypad here, on the wall. It's made of wood. The keys are, too.", "The doors have started going on anywhere. Behind this one there's wall.", "The floor's right, and it's on the wrong side.", "EXIT, the sign says, near enough. It doesn't point anywhere.", "It has never seen anybody use any of this.", "You try to picture the room that you came in by. You picture this one.", "There aren't any footprints but yours, and there are a great many of those." };
    void Rooms(PlayerController p, Vector3 _)
    {
        var l = p.GlobalPosition - At; if (!_grid.TryGetValue((Mathf.RoundToInt(l.X / Pitch), Mathf.RoundToInt(l.Z / Pitch)), out var c)) return; if (l.Y < -20 || l.Y > 40) p.Teleport(Mid(c) + Vector3.Up * 0.05f, 0);
        if (c.Depth is > 0 and < 9 && _said.Add(c.Depth)) Say(Lines[c.Depth], 6); else if (c == _front && _front!.Z < 0 && _said.Add(100 - _front.Z)) Say(_front.Z == -1 ? "The door was in this room. It's one further on." : "One more room than there was.", 5);
    }

    // ---------------------------------------------------------------- "184:backs": what can be seen through

    /// <summary>Every side of every room, looked at from inside it and from the room next door: how much of the view meets the undrawn back of something first.</summary>
    void Backs()
    {
        var tris = new Dictionary<Cell, List<(Vector3 a, Vector3 b, Vector3 c, bool two, string n)>>(); var seen = new HashSet<string>(); int bad = 0, n = 0;
        List<(Vector3 a, Vector3 b, Vector3 c, bool two, string n)> Of(Cell c)
        {
            if (tris.TryGetValue(c, out var l)) return l; tris[c] = l = new(); foreach (var m in c.N!.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) if (m.Mesh != null && m.IsVisibleInTree()) for (int s = 0; s < m.Mesh.GetSurfaceCount(); s++)
            {
                var mt = m.GetActiveMaterial(s); if (mt is StandardMaterial3D { Transparency: not BaseMaterial3D.TransparencyEnum.Disabled } || mt is ShaderMaterial { Shader.Code: var q } && q.Contains("ALPHA =")) continue; bool two = mt is StandardMaterial3D { CullMode: BaseMaterial3D.CullModeEnum.Disabled } || mt is ShaderMaterial { Shader.Code: var code } && code.Contains("cull_disabled");
                var ar = m.Mesh.SurfaceGetArrays(s); var v = ar[0].AsVector3Array(); var ix = ar[12].AsInt32Array(); var x = m.GlobalTransform; int cnt = ix.Length > 0 ? ix.Length : v.Length; for (int i = 0; i + 2 < cnt; i += 3) { int I(int j) => ix.Length > 0 ? ix[j] : j; l.Add((x * v[I(i)], x * v[I(i + 1)], x * v[I(i + 2)], two, m.Name)); }
            }
            return l;
        }
        foreach (var c in _cells) for (int d = 0; d < 4; d++)
        {
            if (!Opens(c, d)) continue; var o = Joined(c, d) ? Next(c, d) : null; string key = $"{_kinds[c.Kind].Name}/{(d - c.Rot + 4) % 4} -> {(o == null ? c == _front && d == 0 ? "way out" : "closed" : _kinds[o.Kind].Name + "/" + ((d + 2 - o.Rot + 4) % 4))}"; if (c.N == null || o is { N: null } || !seen.Add(key)) continue;
            var sd = new Vector3(Step[d].x, 0, Step[d].z); var sx = new Vector3(-sd.Z, 0, sd.X); var at = Mid(c) + sd * 8; var near = Of(c).Concat(o == null ? new() : Of(o)).Where(t => t.a.DistanceTo(at) < 9 || t.b.DistanceTo(at) < 9 || t.c.DistanceTo(at) < 9).ToArray(); int back = 0, gap = 0, all = 0; var names = new Dictionary<string, int>(); Vector3 where = default, from = default;
            foreach (var (b, side) in new[] { (-2.6f, 0f), (-1.0f, 0.55f), (-1.0f, -0.55f), (-0.35f, 0.4f), (-0.35f, -0.4f) }) { var eye = at + sd * b + sx * side + Vector3.Up * 1.5f; for (int i = 0; i < 25; i++) for (int j = 0; j < 14; j++)
            {
                // to a point on the wall round the frame
                var to = at + sx * (-1.8f + i * 0.15f) + Vector3.Up * (0.1f + j * 0.2f); var dir = (to - eye).Normalized(); float bt = 99; bool front = true; string nm = ""; foreach (var t in near) { var e1 = t.b - t.a; var e2 = t.c - t.a; var pv = dir.Cross(e2); float det = e1.Dot(pv); if (Mathf.Abs(det) < 1e-9f) continue; var tv = eye - t.a; float u = tv.Dot(pv) / det; if (u < 0 || u > 1) continue; var qv = tv.Cross(e1); float w = dir.Dot(qv) / det; if (w < 0 || u + w > 1) continue; float k = e2.Dot(qv) / det; if (k < 0.02f || k > bt - 0.0005f) continue; bt = k; front = t.two || e1.Cross(e2).Dot(dir) > 0; nm = t.n; }
                all++; if (bt > 98) { if (Mathf.Abs((to - at).Dot(sx)) < 1.0f && to.Y < 2.7f) continue; gap++; if (gap == 1 && back == 0) { where = to - at; from = eye - at; } } else if (!front && bt < 6) { back++; names[nm] = names.GetValueOrDefault(nm) + 1; if (back == 1) { var hp = eye + dir * bt - at; where = new Vector3(hp.Dot(sx), hp.Y, hp.Dot(sd)); from = new Vector3(side, 1.5f, b); } }
            } }
            n++; if (back + gap > 0) { bad++; GD.Print($"[cross] 184 backs: {key}: {100f * back / all:0.0}% back, {100f * gap / all:0.0}% nothing; first at {where:0.00} from {from:0.00}; {string.Join(", ", names.OrderByDescending(q => q.Value).Take(3).Select(q => q.Key + " " + q.Value))}"); }
        }
        GD.Print($"[cross] 184 backs: {bad} of {n} kinds of frame can be seen through");
    }
}
