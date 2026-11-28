using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// Builds a whole facility in Godot from a seed: runs <see cref="MapGenerator"/> (the CreateMap
/// port), instantiates each room from a per-template prototype (parsed and built once, then
/// duplicated like CB's CopyEntity), and creates the doors.
/// </summary>
public partial class Facility : Node3D
{
    public FacilityLayout Layout { get; private set; } = null!;
    public List<RoomTemplate> Templates { get; private set; } = new();
    public readonly Dictionary<RoomInstance, Node3D> RoomNodes = new();
    public readonly List<DoorNode> Doors = new();
    public readonly List<LeverNode> Levers = new();
    public readonly Dictionary<(RoomInstance, int), LeverNode> LeverByObj = new();
    /// <summary>CB MapFound: grid cells the player has been in (the S-NAV 300 only shows these).</summary>
    public bool[,] MapFound = new bool[0, 0];
    /// <summary>CB PlayerRoom: sticky, updated by UpdatePlayerRoom (UpdateRooms' search).</summary>
    public RoomInstance? PlayerRoom;

    /// <summary>UpdateRooms: keep the current room while the player is within 4 units of its
    /// centre (or far above/below it), else try its neighbours, else any room within 4 units at
    /// a similar height.</summary>
    /// <summary>Set while the SCP annex exists: true when a Godot-space point is inside it (no CB room).</summary>
    public static System.Func<Vector3, bool>? InAnnex;

    public void UpdatePlayerRoom(Vector3 godotPos)
    {
        if (InAnnex?.Invoke(godotPos) == true) { PlayerRoom = null; return; }
        var p = new Vector3(godotPos.X, godotPos.Y, -godotPos.Z) / Units.BlitzToMeters;
        bool found = false;
        if (PlayerRoom != null)
        {
            if (Mathf.Abs(p.Y - PlayerRoom.Y) < 1.5f)
            {
                if (Mathf.Abs(PlayerRoom.X - p.X) < 4 && Mathf.Abs(PlayerRoom.Z - p.Z) < 4) found = true;
                if (!found)
                    foreach (var adj in PlayerRoom.Adjacent)
                        if (adj != null && Mathf.Abs(adj.X - p.X) < 4 && Mathf.Abs(adj.Z - p.Z) < 4) { found = true; PlayerRoom = adj; break; }
            }
            else found = true;
        }
        if (found) return;
        foreach (var r in Layout.Rooms)
        {
            if (r == PlayerRoom) continue;
            if (Mathf.Abs(r.X - p.X) < 4 && Mathf.Abs(r.Z - p.Z) < 4)
            {
                if (Mathf.Abs(p.Y - r.Y) < 1.5f) PlayerRoom = r;
                return;
            }
        }
    }
    public ScpcbD.Sim.Items.ItemFactory ItemFactory { get; private set; } = new();
    public RoomFiller Filler { get; private set; } = null!;
    /// <summary>InitNewGame after CreateMap: start inventory, start turn, events.</summary>
    public GameInit Init { get; private set; } = null!;
    public readonly List<ItemNode> Items = new();
    Node3D _itemRoot = null!;
    readonly ScpcbD.Sim.BlitzRandom _runtimeRng = new((int)(System.DateTime.Now.Ticks & 0x7fffffff));

    readonly Dictionary<string, Node3D> _protos = new();
    readonly Dictionary<string, (System.Numerics.Vector3, System.Numerics.Vector3)?> _extents = new();
    readonly Dictionary<string, RMesh> _rmesh = new();

    public static Facility Generate(string seed, int mapSize = 18, bool intro = false)
    {
        var f = new Facility { Name = "Facility" };
        f.Build(seed, mapSize, intro);
        return f;
    }

    void Build(string seed, int mapSize, bool intro)
    {
        var sw = Stopwatch.StartNew();
        var ini = IniFile.Load(GamePaths.Resolve("Data\\rooms.ini"));
        Templates = RoomTemplate.LoadAll(ini, out _);

        var gen = new MapGenerator(Templates, Extents) { IntroEnabled = intro };
        Filler = new RoomFiller(gen, seed) { LoadHeightmap = LoadHeightmap };
        gen.FillRoom = Filler.Fill;
        gen.TemplateLightCount = rt => GetRMesh(rt)?.TemplateLightCount() ?? 0;
        Layout = gen.Generate(seed, mapSize);
        Init = GameInit.Run(gen, Layout, intro, ScpcbD.Core.Difficulty.Aggressive);
        MapFound = new bool[Layout.Width + 2, Layout.Height + 2];
        ItemFactory = gen.Items;
        long genMs = sw.ElapsedMilliseconds;

        var rooms = new Node3D { Name = "Rooms" };
        AddChild(rooms);
        foreach (var r in Layout.Rooms)
        {
            var proto = GetProto(r.Template);
            if (proto == null) continue;
            var node = (Node3D)proto.Duplicate();
            node.Name = $"{r.Index:000}_{r.Template.Name}";
            node.Position = Units.FromBlitz(r.X, r.Y, r.Z);
            node.Rotation = new Vector3(0, Mathf.DegToRad(r.Angle), 0);
            node.SetMeta("room_index", r.Index);
            rooms.AddChild(node);
            RoomNodes[r] = node;
        }

        BuildPocketDimension();

        // Levers (r\Levers): one node per FillRoom lever spec, keyed by room and handle object.
        var leverRoot = new Node3D { Name = "Levers" };
        AddChild(leverRoot);
        foreach (var r in Layout.Rooms)
            foreach (var (obj, pitch, yaw) in r.LeverSpecs)
            {
                var l = LeverNode.Create(r.Objects[obj], yaw + r.Angle, pitch);
                leverRoot.AddChild(l);
                Levers.Add(l);
                LeverByObj[(r, obj)] = l;
            }

        var doors = _doorRoot = new Node3D { Name = "Doors" };
        AddChild(doors);
        var byData = new Dictionary<DoorInstance, DoorNode>();
        foreach (var d in Layout.Doors)
        {
            var dn = DoorNode.Create(d);
            Doors.Add(dn);
            byData[d] = dn;
            _doorByData[d] = dn;
            doors.AddChild(dn);
        }
        foreach (var dn in Doors)
            if (dn.Data.LinkedDoor != null && byData.TryGetValue(dn.Data.LinkedDoor, out var other)) dn.LinkedDoor = other;

        _itemRoot = new Node3D { Name = "Items" };
        AddChild(_itemRoot);
        foreach (var it in ItemFactory.Items) if (!it.Hidden && !Init.StartInventory.Contains(it)) AddItemNode(it);

        GD.Print($"Facility '{seed}': {Layout.Rooms.Count} rooms ({_protos.Count} templates), {Layout.Doors.Count} doors, {ItemFactory.Items.Count} items, {Init.Events.Count} events, rng {gen.Rng.State}; " +
                 $"generate {genMs} ms, build {sw.ElapsedMilliseconds - genMs} ms");
    }

    /// <summary>Red channel of a CB image, for PlaceForest's detail scatter.</summary>
    static (int, int, System.Func<int, int, int>)? LoadHeightmap(string cbPath)
    {
        var img = TextureCache.LoadImageAny(GamePaths.Resolve(cbPath));
        if (img == null) return null;
        img.Convert(Image.Format.Rgba8);
        var data = img.GetData();
        int w = img.GetWidth(), h = img.GetHeight();
        return (w, h, (x, y) => x >= 0 && y >= 0 && x < w && y < h ? data[(y * w + x) * 4] : 0);
    }

    RMesh? GetRMesh(RoomTemplate rt)
    {
        if (!rt.MeshPath.EndsWith(".rmesh", System.StringComparison.OrdinalIgnoreCase)) return null;
        if (!_rmesh.TryGetValue(rt.Name, out var m))
            _rmesh[rt.Name] = m = RMesh.Load(GamePaths.Resolve(rt.MeshPath));
        return m;
    }

    /// <summary>GetMeshExtents of the room's drawn mesh, in raw rmesh units.</summary>
    (System.Numerics.Vector3 min, System.Numerics.Vector3 max)? Extents(RoomTemplate rt)
    {
        if (_extents.TryGetValue(rt.Name, out var e)) return e;
        var m = GetRMesh(rt);
        if (m == null) return _extents[rt.Name] = null;
        var mn = new System.Numerics.Vector3(float.PositiveInfinity);
        var mx = new System.Numerics.Vector3(float.NegativeInfinity);
        foreach (var s in m.Surfaces)
            foreach (var p in s.Positions) { mn = System.Numerics.Vector3.Min(mn, p); mx = System.Numerics.Vector3.Max(mx, p); }
        return _extents[rt.Name] = (mn, mx);
    }

    Node3D? GetProto(RoomTemplate rt)
    {
        if (_protos.TryGetValue(rt.Name, out var p)) return p;
        var m = GetRMesh(rt);
        if (m == null)
        {
            // .b3d room (e.g. pocket dimension pieces): placeholder until those rooms are ported.
            GD.PushWarning($"Room '{rt.Name}' uses non-rmesh mesh '{rt.MeshPath}', skipped for now");
            return _protos[rt.Name] = null!;
        }
        return _protos[rt.Name] = RMeshBuilder.Build(m, GamePaths.Resolve(rt.MeshPath), rt.Name);
    }

    ItemNode AddItemNode(ScpcbD.Sim.Items.ItemInstance it)
    {
        var n = ItemNode.Create(it);
        Items.Add(n);
        _itemRoot.AddChild(n);
        return n;
    }

    Node3D? _doorRoot;
    /// <summary>CreateDoor after the map is built (the maintenance tunnels' elevator doors).</summary>
    public DoorNode AddRuntimeDoor(DoorInstance d)
    {
        d.Index = Layout.Doors.Count;
        Layout.Doors.Add(d);
        var dn = DoorNode.Create(d);
        Doors.Add(dn);
        _doorByData[d] = dn;
        (_doorRoot ?? this).AddChild(dn);
        return dn;
    }

    /// <summary>RemoveItem for an item lying in the world.</summary>
    public void RemoveItem(ItemNode item) { Items.Remove(item); item.QueueFree(); }

    public ItemNode AddItemNodePublic(ScpcbD.Sim.Items.ItemInstance it) => AddItemNode(it);

    /// <summary>CreateItem at runtime (Blitz world units), off the map RNG.</summary>
    public ItemNode SpawnItem(string name, string tempName, float x, float y, float z) =>
        AddItemNode(ItemFactory.Create(name, tempName, x, y, z, _runtimeRng));

    public ItemNode SpawnItem(string name, string tempName, float x, float y, float z, int r, int g, int b, float a) =>
        AddItemNode(ItemFactory.Create(name, tempName, x, y, z, _runtimeRng, r, g, b, a));

    List<System.Numerics.Vector3>? _waypointsN;
    List<Vector3>? _waypoints;

    /// <summary>Room waypoints (TempWayPoints from the rmesh files) in Blitz world units; CB's
    /// "w\door = Null" waypoints that SCP-173 teleports between.</summary>
    public List<Vector3> Waypoints
    {
        get
        {
            if (_waypoints != null) return _waypoints;
            _waypoints = new List<Vector3>();
            foreach (var r in Layout.Rooms)
                foreach (var w in r.Waypoints) _waypoints.Add(new Vector3(w.X, w.Y, w.Z));
            foreach (var (room, node) in RoomNodes)
            {
                var ents = node.GetNodeOrNull<Node3D>("Entities");
                if (ents == null) continue;
                foreach (var c in ents.GetChildren())
                    if (c is Node3D m && m.HasMeta("kind") && (string)m.GetMeta("kind") == "waypoint")
                    {
                        var g = node.Transform * (ents.Transform * m.Position);
                        _waypoints.Add(new Vector3(g.X, g.Y, -g.Z) / Units.BlitzToMeters);
                    }
            }
            return _waypoints;
        }
    }

    /// <summary>The room whose 8x8 cell contains a Godot-space point (closest floor level).</summary>
    public RoomInstance? RoomAt(Vector3 godotPos)
    {
        var b = new Vector3(godotPos.X, godotPos.Y, -godotPos.Z) / Units.BlitzToMeters;
        RoomInstance? best = null; float bestDy = float.MaxValue;
        foreach (var r in Layout.Rooms)
        {
            if (Mathf.Abs(r.X - b.X) > 4f || Mathf.Abs(r.Z - b.Z) > 4f) continue;
            float dy = Mathf.Abs(r.Y - b.Y);
            if (dy < bestDy) { bestDy = dy; best = r; }
        }
        return best;
    }

    readonly Dictionary<DoorInstance, DoorNode> _doorByData = new();
    public DoorNode? DoorFor(DoorInstance? d) => d != null && _doorByData.TryGetValue(d, out var n) ? n : null;

    WaypointGraph? _graph;
    /// <summary>InitWayPoints, built on first use (needs the physics world for sight checks).</summary>
    public WaypointGraph GetWaypointGraph(PhysicsDirectSpaceState3D space)
    {
        if (_graph != null) return _graph;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _graph = WaypointGraph.Build(this, space);
        int links = 0; foreach (var w in _graph.All) foreach (var c in w.Connected) if (c != null) links++;
        GD.Print($"Waypoints: {_graph.All.Count} points, {links / 2} links, {sw.ElapsedMilliseconds} ms");
        return _graph;
    }

    /// <summary>The pocket dimension's extra meshes (FillRoom "pocketdimension"): pillars 9/10 move.</summary>
    public AnimatableBody3D? PdPillar9, PdPillar10;

    void BuildPocketDimension()
    {
        var pd = FindRoom("pocketdimension");
        if (pd == null) return;
        const float RS = 8f / 2048f;
        float k = Units.BlitzToMeters;
        var root = new Node3D { Name = "PocketDimension" };
        AddChild(root);
        Node3D? Piece(string file, Vector3 blitzPos, float yawDeg, Vector3 scale, bool moving = false)
        {
            var m = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\" + file));
            if (m == null) return null;
            m.Scale = scale * RS * k;
            Node3D holder = moving ? new AnimatableBody3D { SyncToPhysics = false, CollisionLayer = 1, CollisionMask = 0 } : new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
            holder.Name = file;
            holder.Position = Units.FromBlitz(blitzPos.X, blitzPos.Y, blitzPos.Z);
            holder.Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0);
            var faces = new List<Vector3>();
            ModelBuilder.AppendCollisionFaces(m, m.Transform, faces);
            if (file == "pocketdimension3.b3d") faces = OpenThroneDoorway(faces);
            if (faces.Count > 0)
            {
                var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
                shape.SetFaces(faces.ToArray());
                holder.AddChild(new CollisionShape3D { Shape = shape });
            }
            holder.AddChild(m);
            root.AddChild(holder);
            return holder;
        }
        // 8 hallways around the hub: RotateEntity angle-90, at 512 units out.
        for (int i = 1; i <= 8; i++)
        {
            float angle = (i - 1) * (360f / 8f);
            float a = Mathf.DegToRad(angle);
            Piece("pocketdimension2.b3d", new Vector3(pd.X + Mathf.Cos(a) * 512 * RS, 0, pd.Z + Mathf.Sin(a) * 512 * RS), angle - 90, Vector3.One);
        }
        var o8 = pd.Objects[8]; var o11 = pd.Objects[11];
        Piece("pocketdimension3.b3d", new Vector3(o8.X, o8.Y, o8.Z), 0, Vector3.One);
        PdPillar9 = Piece("pocketdimension4.b3d", new Vector3(o8.X, o8.Y, o8.Z), 0, Vector3.One, true) as AnimatableBody3D;
        PdPillar10 = Piece("pocketdimension4.b3d", new Vector3(o8.X, o8.Y, o8.Z), 0, new Vector3(1.5f, 2.0f, 1.5f), true) as AnimatableBody3D;
        Piece("pocketdimension5.b3d", new Vector3(o11.X, o11.Y, o11.Z), 0, Vector3.One);
        Piece("pocketdimensionterrain.b3d", new Vector3(pd.X, pd.Y + 2944 * RS, pd.Z + 32), 0, Vector3.One);
    }

    /// <summary>
    /// The throne room's doorway off the 4-way hallway is a one-sided wall: its back faces the hallway,
    /// so it isn't drawn from there and Blitz's one-sided collision lets you walk through into the
    /// throne room. Godot collides with it from both sides, so the faces in that plane (3.5 units in
    /// front of the room's centre, across the hallway's width) are left out of the collision.
    /// </summary>
    static List<Vector3> OpenThroneDoorway(List<Vector3> faces)
    {
        float k = Units.BlitzToMeters, plane = 3.5f * k, half = 1.6f * k, tol = 0.05f * k;
        var kept = new List<Vector3>(faces.Count);
        for (int i = 0; i + 2 < faces.Count; i += 3)
        {
            Vector3 a = faces[i], b = faces[i + 1], c = faces[i + 2];
            bool inPlane = Mathf.Abs(a.Z - plane) < tol && Mathf.Abs(b.Z - plane) < tol && Mathf.Abs(c.Z - plane) < tol;
            bool inDoor = Mathf.Abs(a.X) < half && Mathf.Abs(b.X) < half && Mathf.Abs(c.X) < half;
            if (inPlane && inDoor) continue;
            kept.Add(a); kept.Add(b); kept.Add(c);
        }
        return kept;
    }

    /// <summary>CheckTriggers: the name of the room's first trigger box the body is inside, or "".</summary>
    public string CheckTriggers(RoomInstance room, PhysicsBody3D body)
    {
        if (!RoomNodes.TryGetValue(room, out var node) || node.GetNodeOrNull<Node3D>("Triggers") is not { } tr) return "";
        foreach (var c in tr.GetChildren())
            if (c is Area3D a && a.OverlapsBody(body)) return (string)a.GetMeta("trigger_name");
        return "";
    }

    public RoomInstance? FindRoom(string name) => Layout.Rooms.Find(r => r.Template.Name == name);
}
