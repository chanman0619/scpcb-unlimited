using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// PlaceForest / load_terrain (MapSystem.bb): builds SCP-860-1's forest from the generated grid.
/// Each path tile is a 12-unit terrain patch from its heightmap (forestfloor ground plus a
/// forestpath layer blended by the tile's mask), turned to fit its neighbours, with the trees
/// (treetest4 trunk + four treetest5 copies) and rocks ForestGen recorded; the two ends get the
/// wall with the wooden door. Tiles more than 20 units away are hidden (UpdateForest).
/// </summary>
public sealed class ForestBuilder
{
    const float K = Units.BlitzToMeters, RS = 8f / 2048f, TileSize = 12f;
    public Node3D Pivot = null!;
    /// <summary>Blitz position of the pivot (room x, y + 30, z).</summary>
    public Vector3 PivotB;
    public readonly Node3D?[] Door = new Node3D?[2];
    readonly Dictionary<int, Node3D> _tiles = new();

    public static ForestBuilder Build(Node parent, Forest fr, Vector3 pivotB, Facility facility)
    {
        var fb = new ForestBuilder { PivotB = pivotB };
        fb.Pivot = new Node3D { Name = "Forest", Position = Units.FromBlitz(pivotB.X, pivotB.Y, pivotB.Z) };
        parent.AddChild(fb.Pivot);
        string[] hmapPath = { "", "forest1h", "forest2h", "forest2Ch", "forest3h", "forest4h" };
        var tileMeshes = new (Mesh ground, Mesh path, HeightMapShape3D shape, int x)?[6];
        var ground = Unshaded(TextureCache.Load(GamePaths.Resolve(@"GFX\map\forest\forestfloor.jpg")));
        var pathMat = Unshaded(TextureCache.Load(GamePaths.Resolve(@"GFX\map\forest\forestpath.jpg")));
        pathMat.VertexColorUseAsAlbedo = true;
        pathMat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;

        var trunk = MeshParts(@"GFX\map\forest\detail\treetest4.b3d");
        var branch = MeshParts(@"GFX\map\forest\detail\treetest5.b3d");
        var rock = MeshParts(@"GFX\map\forest\detail\rock.b3d");

        int G(int i) => i >= 0 && i < fr.Grid.Length ? fr.Grid[i] : 0;
        const int gs = Forest.GridSize;
        for (int tx = 1; tx <= gs - 1; tx++)
            for (int ty = 1; ty <= gs - 1; ty++)
            {
                if (G(ty * gs + tx) != 1) continue;
                int n = 0;
                if (tx + 1 < gs) n = G(ty * gs + tx + 1) > 0 ? 1 : 0;
                if (tx - 1 >= 0) n += G(ty * gs + tx - 1) > 0 ? 1 : 0;
                if (ty + 1 < gs) n += G((ty + 1) * gs + tx) > 0 ? 1 : 0;
                if (ty - 1 >= 0) n += G((ty - 1) * gs + tx) > 0 ? 1 : 0;
                int type = 0, angle = 0;
                bool up = G((ty + 1) * gs + tx) > 0, down = G((ty - 1) * gs + tx) > 0, left = G(ty * gs + tx - 1) > 0, right = G(ty * gs + tx + 1) > 0;
                switch (n)
                {
                    case 1:
                        type = 1;
                        angle = up ? 180 : left ? 270 : right ? 90 : 0;
                        break;
                    case 2:
                        if (down && up) type = 2;
                        else if (right && left) { type = 2; angle = 90; }
                        else
                        {
                            type = 3;
                            if (left && up) angle = 180;
                            else if (right && down) angle = 0;
                            else if (left && down) angle = 270;
                            else angle = 90;
                        }
                        break;
                    case 3:
                        type = 4;
                        angle = !down ? 180 : !left ? 90 : !right ? 270 : 0;
                        break;
                    case 4: type = 5; break;
                }
                if (type == 0) continue;
                var tm = tileMeshes[type] ??= TileMeshTagged(hmapPath[type]);
                if (tm == null) continue;
                var (gMesh, pMesh, shape, x) = tm.Value;
                float scale = TileSize / x;
                var tile = new StaticBody3D { Name = $"Tile{tx}_{ty}", CollisionLayer = 1, CollisionMask = 0 };
                tile.Position = Units.FromBlitz(tx * TileSize, 0, ty * TileSize);
                tile.Basis = ModelBuilder.BlitzEuler(0, angle, 0).Scaled(Vector3.One * scale * K);
                tile.AddChild(new MeshInstance3D { Mesh = gMesh, MaterialOverride = ground });
                tile.AddChild(new MeshInstance3D { Mesh = pMesh, MaterialOverride = pathMat, Position = new Vector3(0, 0.01f, 0) });
                tile.AddChild(new CollisionShape3D { Shape = shape });
                fb.Pivot.AddChild(tile);
                fb._tiles[tx + ty * gs] = tile;

                if (fr.Details.TryGetValue(tx + ty * gs, out var details))
                {
                    var trunkX = new List<Transform3D>(); var branchX = new List<Transform3D>(); var rockX = new List<Transform3D>();
                    foreach (var d in details)
                    {
                        var at = new Vector3(d.X, d.Y, -d.Z);
                        if (d.Rock) { rockX.Add(new Transform3D(ModelBuilder.BlitzEuler(0, d.Yaw, 0), at)); continue; }
                        var t = new Transform3D(ModelBuilder.BlitzEuler(d.Pitch, d.Yaw, 0).Scaled(new Vector3(d.Scale * 1.1f, d.Scale, d.Scale * 1.1f)), at);
                        trunkX.Add(t);
                        foreach (float by in d.BranchYaw) branchX.Add(t * new Transform3D(ModelBuilder.BlitzEuler(0, by, 0), Vector3.Zero));
                    }
                    AddInstances(tile, trunk, trunkX);
                    AddInstances(tile, branch, branchX);
                    AddInstances(tile, rock, rockX);
                }
            }

        // the walls with the wooden doors at both ends
        for (int i = 0; i <= 1; i++)
        {
            int ty = (gs - 1) * i;
            for (int tx = 1; tx <= gs - 1; tx++)
            {
                if (G(ty * gs + tx) != 3) continue;
                var wall = new StaticBody3D { Name = $"ForestWall{i}", CollisionLayer = 1, CollisionMask = 0 };
                wall.Position = Units.FromBlitz(tx * TileSize, 0, ty * TileSize + TileSize / 2 - TileSize * i);
                wall.Rotation = new Vector3(0, Mathf.DegToRad(180 * i), 0);
                if (ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\forest\wall.b3d")) is { } wm)
                {
                    wm.Scale = Vector3.One * RS * K;
                    wall.AddChild(wm);
                    var faces = new List<Vector3>();
                    ModelBuilder.AppendCollisionFaces(wm, wm.Transform, faces);
                    if (faces.Count > 0)
                    {
                        var cs = new ConcavePolygonShape3D { BackfaceCollision = true };
                        cs.SetFaces(faces.ToArray());
                        wall.AddChild(new CollisionShape3D { Shape = cs });
                    }
                }
                var door = new Node3D { Name = $"ForestDoor{i}", Position = Units.FromBlitz(72 * RS, 32 * RS, 0), Rotation = new Vector3(0, Mathf.Pi, 0) };
                if (ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\forest\door.b3d")) is { } dm) { dm.Scale = new Vector3(48, 45, 48) * RS * K; door.AddChild(dm); }
                wall.AddChild(door);
                if (ModelBuilder.Instantiate(GamePaths.Resolve(@"GFX\map\forest\door_frame.b3d")) is { } fm)
                {
                    fm.Position = Units.FromBlitz(0, 32 * RS, 0);
                    fm.Scale = new Vector3(48, 45, 48) * RS * K;
                    wall.AddChild(fm);
                }
                fb.Pivot.AddChild(wall);
                fb.Door[i] = door;
            }
        }

        // the log documents lie in the middle of their tiles
        foreach (var (item, tx, ty) in fr.Logs)
        {
            if (!fb._tiles.TryGetValue(tx + ty * gs, out var tile)) continue;
            float scale = TileSize / (fr.HmapWidth[1] > 0 ? fr.HmapWidth[1] - 1 : 29);
            item.X = pivotB.X + tx * TileSize; item.Y = pivotB.Y + 0.5f * scale; item.Z = pivotB.Z + ty * TileSize;
            item.Hidden = false;
            facility.AddItemNodePublic(item);
        }
        return fb;
    }

    /// <summary>UpdateForest: tiles within 20 units (and 12 vertically) of the player are shown.</summary>
    public void Update(Vector3 playerB)
    {
        if (Mathf.Abs(playerB.Y - PivotB.Y) >= 12) return;
        foreach (var (key, tile) in _tiles)
        {
            var tb = tile.GlobalPosition / K;
            tile.Visible = Mathf.Abs(playerB.X - tb.X) < 20 && Mathf.Abs(playerB.Z + tb.Z) < 20;
        }
    }

    /// <summary>The tile coordinates (CB TFormPoint into the pivot, then (v + 6) / 12) of a Blitz point.</summary>
    public (float x, float z) TileOf(Vector3 b) => ((b.X - PivotB.X + 6) / TileSize, (b.Z - PivotB.Z + 6) / TileSize);
    public Vector3 TileCentre(float tx, float tz, float y) => new(PivotB.X + tx * TileSize, y, PivotB.Z + tz * TileSize);

    static StandardMaterial3D Unshaded(Texture2D? tex) => new()
    {
        AlbedoTexture = tex, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
    };

    /// <summary>load_terrain(hmap, 0.03, ground, path, mask): an (x+1)^2 vertex grid centred on the
    /// origin, heights red * 0.03, UVs repeating every x/4 vertices, path alpha from the mask's
    /// alpha channel (four samples 5 pixels apart, averaged, square-rooted).</summary>
    /// <summary>A tile's meshes, named for co-op (NetAssets "ft:"): a joined player builds the same from the same files.</summary>
    internal static (Mesh, Mesh, HeightMapShape3D, int)? TileMeshTagged(string name)
    {
        var tm = TileMesh(name);
        if (tm is { } t) { NetAssets.Tag(t.Item1, $"ft:{name}|0"); NetAssets.Tag(t.Item2, $"ft:{name}|1"); NetAssets.Tag(t.Item3, $"ft:{name}|2"); }
        return tm;
    }

    static (Mesh, Mesh, HeightMapShape3D, int)? TileMesh(string name)
    {
        var hm = TextureCache.LoadImageAny(GamePaths.Resolve($"GFX\\map\\forest\\{name}.png"));
        var mask = TextureCache.LoadImageAny(GamePaths.Resolve($"GFX\\map\\forest\\{name}_mask.png"));
        if (hm == null || mask == null) return null;
        hm.Convert(Image.Format.Rgba8); mask.Convert(Image.Format.Rgba8);
        int x = hm.GetWidth() - 1, y = hm.GetHeight() - 1;
        int mw = mask.GetWidth(), mh = mask.GetHeight();
        float Alpha(float mx, float my)
        {
            int px = Mathf.Clamp((int)mx, 0, mw - 1), py = Mathf.Clamp((int)my, 0, mh - 1);
            return mask.GetPixel(px, py).A;
        }
        var verts = new Vector3[(x + 1) * (y + 1)];
        var uvs = new Vector2[verts.Length];
        var cols = new Color[verts.Length];
        var heights = new float[verts.Length];
        for (int lx = 0; lx <= x; lx++)
            for (int ly = 0; ly <= y; ly++)
            {
                float red = hm.GetPixel(Mathf.Min(lx, x - 1), y - Mathf.Min(ly, y - 1)).R8;
                float maskX = Mathf.Min(lx * (float)mw / hm.GetWidth(), mw - 1);
                float maskY = mh - Mathf.Min(ly * (float)mh / hm.GetHeight(), mh - 1);
                float a = Alpha(Mathf.Max(maskX - 5, 5), Mathf.Max(maskY - 5, 5)) + Alpha(Mathf.Min(maskX + 5, mw - 5), Mathf.Min(maskY + 5, mh - 5))
                        + Alpha(Mathf.Max(maskX - 5, 5), Mathf.Min(maskY + 5, mh - 5)) + Alpha(Mathf.Min(maskX + 5, mw - 5), Mathf.Max(maskY - 5, 5));
                a = Mathf.Sqrt(a * 0.25f);
                int i = lx + (x + 1) * ly;
                float h = red * 0.03f;
                verts[i] = new Vector3(lx - x / 2f, h, -(ly - y / 2f));
                uvs[i] = new Vector2(lx, -ly) / (x / 4f);
                cols[i] = new Color(1, 1, 1, a);
                // HeightMapShape3D: row j (Godot +z) is ly = y - j
                heights[(y - ly) * (x + 1) + lx] = h;
            }
        var idx = new List<int>();
        for (int ly = 0; ly < y; ly++)
            for (int lx = 0; lx < x; lx++)
            {
                int a = lx + (x + 1) * ly, b = a + (x + 1), c = a + 1, d = b + 1;
                // CB's winding with the z flip reversed
                idx.Add(a); idx.Add(c); idx.Add(b);
                idx.Add(c); idx.Add(d); idx.Add(b);
            }
        Mesh Make(bool withColor)
        {
            var arr = new Godot.Collections.Array();
            arr.Resize((int)Mesh.ArrayType.Max);
            arr[(int)Mesh.ArrayType.Vertex] = verts;
            arr[(int)Mesh.ArrayType.TexUV] = uvs;
            if (withColor) arr[(int)Mesh.ArrayType.Color] = cols;
            arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
            var m = new ArrayMesh();
            m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
            return m;
        }
        var shape = new HeightMapShape3D { MapWidth = x + 1, MapDepth = y + 1, MapData = heights };
        return (Make(false), Make(true), shape, x);
    }

    /// <summary>The mesh pieces of a model with their transforms inside it, for MultiMesh instancing.</summary>
    static List<(Mesh mesh, Transform3D local, Material? mat)> MeshParts(string cbPath)
    {
        var list = new List<(Mesh, Transform3D, Material?)>();
        var model = ModelBuilder.Instantiate(GamePaths.Resolve(cbPath));
        if (model == null) return list;
        void Visit(Node3D n, Transform3D t)
        {
            if (n is MeshInstance3D mi && mi.Mesh != null)
            {
                Material? mat = null;
                if (mi.GetActiveMaterial(0) is StandardMaterial3D sm)
                {
                    var c = (StandardMaterial3D)sm.Duplicate();
                    c.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded; // EntityFX 1
                    mat = c;
                }
                list.Add((mi.Mesh, t, mat));
            }
            foreach (var c in n.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(model, Transform3D.Identity);
        model.Free();
        return list;
    }

    static void AddInstances(Node3D tile, List<(Mesh mesh, Transform3D local, Material? mat)> parts, List<Transform3D> xforms)
    {
        if (xforms.Count == 0) return;
        foreach (var (mesh, local, mat) in parts)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = xforms.Count };
            for (int i = 0; i < xforms.Count; i++) mm.SetInstanceTransform(i, xforms[i] * local);
            tile.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = mat });
        }
    }
}
