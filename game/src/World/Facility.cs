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
    public readonly ScpcbD.Sim.Items.ItemFactory ItemFactory = new();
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
        Layout = gen.Generate(seed, mapSize);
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

        var doors = new Node3D { Name = "Doors" };
        AddChild(doors);
        foreach (var d in Layout.Doors)
        {
            var dn = DoorNode.Create(d);
            Doors.Add(dn);
            doors.AddChild(dn);
        }

        _itemRoot = new Node3D { Name = "Items" };
        AddChild(_itemRoot);
        foreach (var it in ItemFactory.Items) AddItemNode(it);

        GD.Print($"Facility '{seed}': {Layout.Rooms.Count} rooms ({_protos.Count} templates), {Layout.Doors.Count} doors; " +
                 $"generate {genMs} ms, build {sw.ElapsedMilliseconds - genMs} ms");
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

    /// <summary>CreateItem at runtime (Blitz world units), off the map RNG.</summary>
    public ItemNode SpawnItem(string name, string tempName, float x, float y, float z) =>
        AddItemNode(ItemFactory.Create(name, tempName, x, y, z, _runtimeRng));

    public RoomInstance? FindRoom(string name) => Layout.Rooms.Find(r => r.Template.Name == name);
}
