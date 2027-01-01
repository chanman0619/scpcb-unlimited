using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// Code-built room geometry for the SCP annex: textured floors, ceilings and walls with holes for
/// doorways and windows, solid boxes, glass, lights, CB prop models and signs. Works in Godot
/// metres in the parent's local frame (y up). Every solid piece also gets a box collider on the
/// map layer (1) so the player, NPCs and pick rays treat it like CB's room meshes.
/// </summary>
public sealed class AnnexKit
{
    public readonly Node3D Root;
    /// <summary>HCZ rooms: caged light fixtures.</summary>
    public bool Cage;
    readonly StaticBody3D _body;
    static readonly Dictionary<string, StandardMaterial3D> Mats = new();

    public AnnexKit(Node3D root)
    {
        Root = root;
        _body = new StaticBody3D { Name = "Collision", CollisionLayer = 1, CollisionMask = 0 };
        root.AddChild(_body);
    }

    // ---------------------------------------------------------------- materials

    /// <summary>A CB texture (path under GFX\map\ unless it has a folder) as a lit, tiling material.</summary>
    public static StandardMaterial3D Mat(string tex, Color? tint = null)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Kit.Mat");
        string key = tex + (tint?.ToHtml() ?? "");
        if (Mats.TryGetValue(key, out var m) && !ModelStore.Anew) return m;
        string path = tex.Contains('\\') ? tex : "GFX\\map\\" + tex;
        var t = TextureCache.Load(GamePaths.Resolve(path));
        m = new StandardMaterial3D
        {
            AlbedoTexture = t,
            AlbedoColor = tint ?? Colors.White,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        AnnexMesh.MatteShading(m); // like CB's room meshes: diffuse only
        if (ModelStore.Anew) return m; Mats[key] = m; ModelStore.Known(m, new(2, tex, 0, 0, 0, tint, false));
        return m;
    }

    public static StandardMaterial3D Flat(Color c, bool unshaded = false, float emission = 0)
    {
        string key = "flat" + c.ToHtml() + unshaded + emission;
        if (Mats.TryGetValue(key, out var m) && !ModelStore.Anew) return m;
        m = new StandardMaterial3D { AlbedoColor = c, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        AnnexMesh.MatteShading(m);
        if (!unshaded && emission <= 0 && c.A >= 1) AnnexMesh.Detail(m, c, false);
        if (unshaded) m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        if (c.A < 1) m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        if (emission > 0) { m.EmissionEnabled = true; m.Emission = c; m.EmissionEnergyMultiplier = emission; }
        if (ModelStore.Anew) return m; Mats[key] = m; ModelStore.Known(m, new(3, "", emission, 0, 0, c, unshaded));
        return m;
    }

    public static readonly StandardMaterial3D GlassMat = new()
    {
        AlbedoColor = new Color(0.75f, 0.85f, 0.9f, 0.18f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 0.05f, Metallic = 0.3f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    // ---------------------------------------------------------------- primitives

    /// <summary>One quad with module-space tiled UVs (tile = metres per texture repeat).</summary>
    public MeshInstance3D Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Material mat, float tile = 2f, Node3D? parent = null)
    {
        using var __lpk = ScpcbD.Core.LoadProf.T("Kit.Quad");
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var n = (b - a).Cross(d - a).Normalized();
        var u = (b - a).Normalized();
        var v = n.Cross(u);
        // anchored to the module's origin, not the quad's corner: a wall split by a window or a door
        // keeps its bands at one height all round the room (user 2026-12-08: walls looked wrong)
        Vector2 UV(Vector3 p) => new(p.Dot(u) / tile, -p.Dot(v) / tile);
        void V(Vector3 p) { st.SetNormal(n); st.SetUV(UV(p)); st.AddVertex(p); }
        // Godot front faces are clockwise seen from the front.
        V(a); V(c); V(b);
        V(a); V(d); V(c);
        var mi = new MeshInstance3D { Mesh = AnnexMesh.Keep(st), MaterialOverride = mat };
        (parent ?? Root).AddChild(mi);
        return mi;
    }

    /// <summary>The two triangles of <see cref="Quad"/>, appended to a SurfaceTool.</summary>
    static void QuadInto(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tile, bool away = false)
    {
        var n = (b - a).Cross(d - a).Normalized();
        var u = (b - a).Normalized();
        var v = n.Cross(u);
        Vector2 UV(Vector3 p) => new(p.Dot(u) / tile, -p.Dot(v) / tile);
        // away: facing the other way, the picture laid the same (a box's corners go round as seen from inside it)
        void V(Vector3 p) { st.SetNormal(away ? -n : n); st.SetUV(UV(p)); st.AddVertex(p); }
        if (away) { V(a); V(b); V(c); V(a); V(c); V(d); return; }
        V(a); V(c); V(b);
        V(a); V(d); V(c);
    }

    /// <summary>A collider box (centre, full size) on the map layer.</summary>
    public void Collider(Vector3 center, Vector3 size, float yawDeg = 0)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Kit.Collider");
        if (size.X <= 0.001f || size.Y <= 0.001f || size.Z <= 0.001f) return;
        var cs = new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = center, Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0) };
        _body.AddChild(cs);
    }

    StaticBody3D? _volumes;
    /// <summary>Meta set on the body that holds <see cref="Volume"/> shapes.</summary>
    public static readonly StringName SeeThroughMeta = "see_through";

    /// <summary>
    /// A solid block standing in for open furniture (pallet racking, shelving): it stops the player and
    /// NPCs like <see cref="Collider"/>, but the item-pickup sight ray passes through it, so the loot on
    /// its shelves can be grabbed (Inventory looks for <see cref="SeeThroughMeta"/>).
    /// </summary>
    public void Volume(Vector3 center, Vector3 size, float yawDeg = 0)
    {
        if (size.X <= 0.001f || size.Y <= 0.001f || size.Z <= 0.001f) return;
        if (_volumes == null)
        {
            _volumes = new StaticBody3D { Name = "Volumes", CollisionLayer = _body.CollisionLayer, CollisionMask = 0 };
            _volumes.SetMeta(SeeThroughMeta, true);
            _body.GetParent().AddChild(_volumes);
        }
        _volumes.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = center, Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0) });
    }

    /// <summary>A solid textured box: all six faces plus a collider.</summary>
    public Node3D Box(Vector3 center, Vector3 size, Material mat, float tile = 2f, bool collide = true, Node3D? parent = null, float yawDeg = 0, bool aligned = false)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Kit.Box");
        var holder = new Node3D { Position = center, Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0) };
        (parent ?? Root).AddChild(holder);
        var h = size / 2;
        Vector3 P(float x, float y, float z) => new(x * h.X, y * h.Y, z * h.Z);
        // a plain box's mesh depends only on its size and tiling: one mesh for every such box (load time 2026-12-19)
        if (!aligned && BoxMeshes.TryGetValue((size, tile), out var shared))
        {
            holder.AddChild(new MeshInstance3D { Mesh = shared, MaterialOverride = mat });
            BoxCollide(holder, center, size, collide, parent, yawDeg);
            return holder;
        }
        // the six faces as one mesh (load time 2026-12-15: six quad meshes + nodes per box, ~8800 boxes a game);
        // normals and UVs exactly as six Quad() calls gave them
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        if (aligned)
        {
            // textured as the room's walls are (user 2026-12-18: "make the wall textures line up"): from the module's
            // origin, not the box's centre, the sides running horizontally like a wall's, so a block standing against
            // a wall carries its bands and strips straight on
            var rot = new Basis(Vector3.Up, Mathf.DegToRad(yawDeg));
            void AQ(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var n = (b - a).Cross(d - a).Normalized();
                var nw = rot * n;
                Vector2 UV(Vector3 p)
                {
                    var w = rot * p + center;
                    if (Mathf.Abs(nw.Y) > 0.5f) return new Vector2(w.X / tile, w.Z / tile);
                    var u = Vector3.Up.Cross(nw).Normalized();
                    return new Vector2(w.Dot(u) / tile, -w.Y / tile);
                }
                void V(Vector3 p) { st.SetNormal(-n); st.SetUV(UV(p)); st.AddVertex(p); }
                V(a); V(b); V(c); V(a); V(c); V(d);
            }
            AQ(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1));
            AQ(P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1));
            AQ(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1));
            AQ(P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), P(-1, -1, -1));
            AQ(P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), P(1, -1, -1));
            AQ(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1));
        }
        else {
        QuadInto(st, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), tile, true);   // top
        QuadInto(st, P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1), tile, true); // bottom
        QuadInto(st, P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), tile, true);   // +z
        QuadInto(st, P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), P(-1, -1, -1), tile, true); // -z
        QuadInto(st, P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), P(1, -1, -1), tile, true);   // +x
        QuadInto(st, P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), tile, true); // -x
        }
        var built = AnnexMesh.Keep(st);
        if (!aligned) BoxMeshes[(size, tile)] = built;
        holder.AddChild(new MeshInstance3D { Mesh = built, MaterialOverride = mat });
        BoxCollide(holder, center, size, collide, parent, yawDeg);
        return holder;
    }

    static readonly System.Collections.Generic.Dictionary<(Vector3, float), ArrayMesh> BoxMeshes = new();

    void BoxCollide(Node3D holder, Vector3 center, Vector3 size, bool collide, Node3D? parent, float yawDeg)
    {
        if (!collide) return;
        if (parent == null) Collider(center, size, yawDeg);
        else
        {
            var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
            holder.AddChild(body);
        }
    }

    /// <summary>A sphere mesh (no collision unless asked).</summary>
    public MeshInstance3D Sphere(Vector3 center, float radius, Material mat, bool collide = false, Node3D? parent = null)
    {
        var mi = new MeshInstance3D { Mesh = AnnexMesh.Shared(new SphereMesh { Radius = radius, Height = radius * 2 }), MaterialOverride = mat, Position = center };
        (parent ?? Root).AddChild(mi);
        if (collide) _body.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = radius }, Position = center });
        return mi;
    }

    public MeshInstance3D Cylinder(Vector3 center, float radius, float height, Material mat, bool collide = true, Node3D? parent = null)
    {
        var mi = new MeshInstance3D { Mesh = AnnexMesh.Shared(new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height }), MaterialOverride = mat, Position = center };
        (parent ?? Root).AddChild(mi);
        if (collide) _body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = radius, Height = height }, Position = center });
        return mi;
    }

    /// <summary>A hole in a wall: distance along the wall from its start, width, bottom and top heights.</summary>
    public readonly record struct Hole(float At, float Width, float Bottom, float Top, bool Glass = false);

    /// <summary>How far doorway linings go through a wall, where the next room's own doorway starts before the wall's back (0: right through).</summary>
    public float Lining;

    /// <summary>
    /// A vertical wall from a to b (floor level y = a.Y), height h, facing the side to the left of
    /// a→b seen from above (i.e. the room interior when walking the outline clockwise in Godot's
    /// x/-z view). Holes are cut as rectangles; glass holes get a pane. Thickness only affects the
    /// collider and the inner reveal.
    /// </summary>
    public void Wall(Vector3 a, Vector3 b, float h, Material mat, IList<Hole>? holes = null, float thick = 0.2f, float tile = 2f, bool twoSided = false, bool reveals = true, Material? revealMat = null)
    {
        using var __lpk = ScpcbD.Core.LoadProf.T("Kit.Wall");
        var dir = b - a; dir.Y = 0;
        float len = dir.Length();
        if (len < 0.001f) return;
        dir /= len;
        var up = Vector3.Up;
        var sorted = new List<Hole>(holes ?? System.Array.Empty<Hole>());
        sorted.Sort((x, y) => x.At.CompareTo(y.At));
        var outN = up.Cross(dir); // outside of a clockwise outline
        float yaw = Mathf.RadToDeg(Mathf.Atan2(-dir.Z, dir.X));

        void Panel(float s0, float s1, float y0, float y1)
        {
            if (s1 - s0 < 0.001f || y1 - y0 < 0.001f) return;
            var p0 = a + dir * s0; var p1 = a + dir * s1;
            Vector3 A = p0 + up * y0, B = p1 + up * y0, C = p1 + up * y1, D = p0 + up * y1;
            Quad(A, B, C, D, mat, tile); // materials are double-sided
            if (twoSided) Quad(A + outN * thick, B + outN * thick, C + outN * thick, D + outN * thick, mat, tile);
            var mid = (p0 + p1) / 2 + up * ((y0 + y1) / 2) + outN * (thick / 2);
            Collider(mid, new Vector3(s1 - s0, y1 - y0, thick), yaw);
        }

        float cur = 0;
        foreach (var hole in sorted)
        {
            float s0 = Mathf.Clamp(hole.At, 0, len), s1 = Mathf.Clamp(hole.At + hole.Width, 0, len);
            Panel(cur, s0, 0, h);
            Panel(s0, s1, 0, hole.Bottom);
            Panel(s0, s1, hole.Top, h);
            if (hole.Glass)
            {
                var p0 = a + dir * s0; var p1 = a + dir * s1;
                var g = Quad(p1 + up * hole.Bottom + outN * (thick / 2), p0 + up * hole.Bottom + outN * (thick / 2), p0 + up * hole.Top + outN * (thick / 2), p1 + up * hole.Top + outN * (thick / 2), GlassMat, 4);
                g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; Shiny.Add((Root, (p0 + p1) / 2 + up * ((hole.Bottom + hole.Top) / 2) + outN * (thick / 2), outN, new Vector2((s1 - s0) * 0.35f, (hole.Top - hole.Bottom) * 0.35f)));
                Collider((p0 + p1) / 2 + up * ((hole.Bottom + hole.Top) / 2) + outN * (thick / 2), new Vector3(s1 - s0, hole.Top - hole.Bottom, 0.05f), yaw);
            }
            // reveals (the wall's thickness inside the hole)
            if (!reveals) { cur = s1; continue; }
            var q0 = a + dir * s0; var q1 = a + dir * s1;
            var rm = revealMat ?? mat; float lined = Lining > 0 ? Lining : thick;
            Quad(q0 + up * hole.Bottom, q0 + up * hole.Bottom + outN * lined, q0 + up * hole.Top + outN * lined, q0 + up * hole.Top, rm, tile);
            Quad(q1 + up * hole.Bottom + outN * lined, q1 + up * hole.Bottom, q1 + up * hole.Top, q1 + up * hole.Top + outN * lined, rm, tile);
            if (hole.Bottom > 0.01f) Quad(q0 + up * hole.Bottom, q1 + up * hole.Bottom, q1 + up * hole.Bottom + outN * lined, q0 + up * hole.Bottom + outN * lined, rm, tile);
            Quad(q0 + up * hole.Top + outN * lined, q1 + up * hole.Top + outN * lined, q1 + up * hole.Top, q0 + up * hole.Top, rm, tile);
            cur = s1;
        }
        Panel(cur, len, 0, h);
    }

    /// <summary>Horizontal rectangle (floor if up, ceiling if down) with a thin collider.</summary>
    public void Slab(float x0, float z0, float x1, float z1, float y, Material mat, bool faceUp, float tile = 2f, bool collide = true)
    {
        using var __lpk = ScpcbD.Core.LoadProf.T("Kit.Slab");
        Vector3 A = new(x0, y, z0), B = new(x1, y, z0), C = new(x1, y, z1), D = new(x0, y, z1);
        if (faceUp) Quad(D, C, B, A, mat, tile); else Quad(A, B, C, D, mat, tile);
        if (collide) Collider(new Vector3((x0 + x1) / 2, y + (faceUp ? -0.1f : 0.1f), (z0 + z1) / 2), new Vector3(Mathf.Abs(x1 - x0), 0.2f, Mathf.Abs(z1 - z0)));
    }

    /// <summary>Openings for <see cref="Room"/>, keyed by side: 0 = -z wall, 1 = +x, 2 = +z, 3 = -x.</summary>
    public sealed class Openings
    {
        public readonly List<Hole>[] Sides = { new(), new(), new(), new() };
        /// <summary>A doorway centred at 'center' (coordinate along the side's axis, x for the z walls, z for the x walls).</summary>
        public Openings Door(int side, float center, float width = 2.6f, float height = 3.2f) { Sides[side].Add(new Hole(center - width / 2, width, 0, height)); return this; }
        public Openings Window(int side, float center, float width, float bottom, float top) { Sides[side].Add(new Hole(center - width / 2, width, bottom, top, true)); return this; }
        public Openings Gap(int side, float center, float width, float bottom, float top) { Sides[side].Add(new Hole(center - width / 2, width, bottom, top)); return this; }
    }

    /// <summary>
    /// A box room x0..x1, z0..z1 from floor y up to y + h, walls facing inward. Hole positions are
    /// given as absolute coordinates along each wall's axis and converted here.
    /// </summary>
    public void Room(float x0, float z0, float x1, float z1, float y, float h, Material floor, Material wall, Material ceil, Openings? open = null, bool ceiling = true, int skipSides = 0, float wallTile = 2f, float floorTile = 2f, bool reveals = true)
    {
        using var __lpk = ScpcbD.Core.LoadProf.T("Kit.Room");
        open ??= new Openings();
        Slab(x0, z0, x1, z1, y, floor, true, floorTile);
        if (ceiling) Slab(x0, z0, x1, z1, y + h, ceil, false, floorTile);
        // Walk the outline clockwise seen from above in Godot (x right, -z up): -z wall runs x0→x1.
        List<Hole> Conv(List<Hole> hs, float start, bool reverse) => hs.ConvertAll(hh => hh with { At = reverse ? start - (hh.At + hh.Width) : hh.At - start });
        if ((skipSides & 1) == 0) Wall(new Vector3(x0, y, z0), new Vector3(x1, y, z0), h, wall, Conv(open.Sides[0], x0, false), 0.2f, wallTile, false, reveals);  // -z (side 0)
        if ((skipSides & 2) == 0) Wall(new Vector3(x1, y, z0), new Vector3(x1, y, z1), h, wall, Conv(open.Sides[1], z0, false), 0.2f, wallTile, false, reveals);  // +x (side 1)
        if ((skipSides & 4) == 0) Wall(new Vector3(x1, y, z1), new Vector3(x0, y, z1), h, wall, Conv(open.Sides[2], x1, true), 0.2f, wallTile, false, reveals);   // +z (side 2)
        if ((skipSides & 8) == 0) Wall(new Vector3(x0, y, z1), new Vector3(x0, y, z0), h, wall, Conv(open.Sides[3], z1, true), 0.2f, wallTile, false, reveals);   // -x (side 3)
    }

    // ---------------------------------------------------------------- dressing

    public OmniLight3D Light(Vector3 pos, Color color, float energy = 1.2f, float range = 9f, bool shadow = false, bool fixture = true)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Kit.Light");
        var l = new OmniLight3D { Position = pos + Vector3.Down * 0.1f, LightColor = color, LightEnergy = energy, OmniRange = range, ShadowEnabled = shadow, OmniAttenuation = 1.2f };
        Root.AddChild(l);
        if (!fixture) return l; // an effect light (a flash, a glow) has no lamp
        // the fixture, flush with the ceiling (HCZ: caged)
        var fx = ScpcbD.Annex.AnnexModels.Make(Cage ? "fixturecage" : "fixture")!;   // a duplicate of one prototype (load time)
        fx.Position = pos + Vector3.Up * 0.15f;
        foreach (var n in fx.FindChildren("*", "MeshInstance3D", true, false)) ((MeshInstance3D)n).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Root.AddChild(fx);
        return l;
    }

    /// <summary>A CB model (path relative to the CB folder) at a position, yaw, uniform scale in
    /// CB's RoomScale units (1 = how FillRoom sizes props with ScaleEntity RoomScale).</summary>
    /// <summary>
    /// The scale CB's own rooms give a prop model (the .rmesh "model" entity's scale, read from the
    /// shipped rooms): CB props are modelled small and scaled up per placement, so placing one at 1
    /// left office chairs a quarter size (user report 2026-12-08). Multiplied into every annex prop.
    /// </summary>
    public static float CbPropScale(string cbPath) => System.IO.Path.GetFileName(cbPath.Replace('\\', '/')).ToLowerInvariant() switch
    {
        "officeseat_a.x" => 3.7f,
        "cabinet_a.x" or "cabinet_b.x" => 4f,
        "monitor.x" => 1.8f,
        "keyboard.x" => 1.6f,
        "boxfile_a.x" or "boxfile_b.x" => 3f,
        "crate1.x" or "crate2.x" or "crate3.x" => 3.2f,
        // door buttons: DoorNode scales them 0.03 (Blitz); in RoomScale units that's 0.03/RoomScale
        "button.x" or "buttoncode.x" or "buttonkeycard.x" or "buttonscanner.x" => 0.03f / ScpcbD.Formats.RMesh.RoomScale, // crate1 ~0.9 m wide, 0.58 m tall at scale 0.9
        _ => 1f,
    };

    /// <summary>Panes and monitor screens, for what lives in reflections (SCP-125): node, middle, face, half size to move about in.</summary>
    public static readonly List<(Node3D n, Vector3 at, Vector3 face, Vector2 half)> Shiny = new();

    public Node3D? Prop(string cbPath, Vector3 pos, float yawDeg = 0, float scale = 1f, bool collide = true, Node3D? parent = null)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Kit.Prop");
        var m = ModelBuilder.Instantiate(GamePaths.Resolve(cbPath));
        if (m == null) { GD.PushWarning($"Annex prop missing: {cbPath}"); return null; }
        m.Scale = Vector3.One * scale * CbPropScale(cbPath) * ScpcbD.Formats.RMesh.RoomScale * Units.BlitzToMeters;
        var holder = new Node3D { Position = pos, Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0), Name = System.IO.Path.GetFileNameWithoutExtension(cbPath) };
        holder.AddChild(m);
        if (ScpcbD.Annex.Annex.NameProps) holder.SetMeta(Sn.Of("prop"), holder.Name.ToString());   // (Godot renames the second of a kind: the audit reads this)
        (parent ?? Root).AddChild(holder); if (holder.Name == "monitor") Shiny.Add((holder, new Vector3(-0.212f, 0.328f, 0.083f), Vector3.Back, new Vector2(0.16f, 0.13f)));
        if (collide)
        {
            var faces = new List<Vector3>();
            ModelBuilder.AppendCollisionFaces(m, m.Transform, faces);
            if (faces.Count > 0)
            {
                var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
                // furniture (a desk, a cabinet, a crate): a box round it. A body pushed into a prop's two-sided
                // triangle mesh could sink into it and cost milliseconds a move to push back out (2026-12-17 stress
                // test: two Class-D against an annex desk, up to 4.5 ms per MoveAndSlide). Big props keep the mesh.
                var lo = faces[0]; var hi = faces[0];
                foreach (var f in faces) { lo = lo.Min(f); hi = hi.Max(f); }
                var size = hi - lo;
                if (size.X < 3f && size.Y < 3f && size.Z < 3f)
                    body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size.Max(new Vector3(0.02f, 0.02f, 0.02f)) }, Position = (lo + hi) / 2 });
                else
                {
                    var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
                    shape.SetFaces(faces.ToArray());
                    body.AddChild(new CollisionShape3D { Shape = shape });
                }
                holder.AddChild(body);
            }
        }
        return holder;
    }

    /// <summary>
    /// A CB-style SCP label plate (game/assets/annex/labelNNN.png, made by tools/annex_assets/labels.py)
    /// on a wall: a square textured panel facing yaw (0 = facing +z).
    /// </summary>
    public MeshInstance3D LabelPlate(string number, Vector3 pos, float yawDeg, float size = 0.95f)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(ScpcbD.Annex.AnnexMesh.AssetPath($"label{number}.png")),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        AnnexMesh.MatteShading(mat);
        var mi = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(size, size) }, MaterialOverride = mat, Position = pos, Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0) };
        Root.AddChild(mi);
        return mi;
    }

    /// <summary>
    /// A CB-style plate on a wall (or on equipment): a thin dark metal backing with the plate's face
    /// on its front. width in metres; yaw as for signs (0 = facing +z).
    /// </summary>
    public Node3D Plate(string text, Vector3 pos, float yawDeg, float width = 0.8f, ScpcbD.Annex.AnnexPlates.Style style = ScpcbD.Annex.AnnexPlates.Style.Black, Node3D? parent = null)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("Kit.Plate");
        Texture2D tex; float aspect;
        using (ScpcbD.Core.LoadProf.T("Plates.Get")) (tex, aspect) = ScpcbD.Annex.AnnexPlates.Get(text, style);
        float h = width / aspect;
        var n = new Node3D { Position = pos, Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0), Name = "Plate" }; n.SetMeta(Sn.Of("plate"), true);   // (Godot renames the second one: found by this)
        (parent ?? Root).AddChild(n);
        n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(width + 0.02f, h + 0.02f, 0.012f) }, Position = new Vector3(0, 0, -0.006f), MaterialOverride = Flat(new Color(0.12f, 0.12f, 0.13f)) });
        var face = new StandardMaterial3D { AlbedoTexture = tex, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic };
        AnnexMesh.MatteShading(face);
        n.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(width, h) }, Position = new Vector3(0, 0, 0.004f), MaterialOverride = face });
        return n;
    }

    /// <summary>An LCD readout in a bezel (CB's DS-Digital font): returns the label to update.</summary>
    public Label3D Readout(Vector3 pos, float yawDeg, float width, float height, Color color, int fontSize = 64)
    {
        var n = new Node3D { Position = pos, Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0), Name = "Readout" }; n.SetMeta(Sn.Of("readout"), true);
        Root.AddChild(n);
        n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(width + 0.08f, height + 0.08f, 0.05f) }, Position = new Vector3(0, 0, -0.025f), MaterialOverride = Flat(new Color(0.16f, 0.16f, 0.17f)) });
        n.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(width, height) }, Position = new Vector3(0, 0, 0.006f), MaterialOverride = Flat(new Color(0.02f, 0.035f, 0.025f), true) });
        var l = new Label3D { Position = new Vector3(0, 0, 0.011f), PixelSize = height / 140f, FontSize = fontSize, Modulate = color, Shaded = false, OutlineSize = 0, AlphaCut = Label3D.AlphaCutMode.Discard };
        if (ScpcbD.Annex.AnnexPlates.Digital is { } f) l.Font = f;
        // never wider than the screen: wrap at its width (user 2026-12-12: SCP-033's text ran past the screen)
        l.Width = width / l.PixelSize; l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        n.AddChild(l);
        return l;
    }

    /// <summary>A sign or label on a wall.</summary>
    public Label3D Sign(string text, Vector3 pos, float yawDeg, float pixel = 0.004f, Color? color = null, int font = 64, bool cb = false)
    {
        var l = new Label3D
        {
            Text = text, Position = pos, Rotation = new Vector3(0, Mathf.DegToRad(yawDeg), 0), PixelSize = pixel, FontSize = font,
            Modulate = color ?? new Color(0.9f, 0.9f, 0.85f), OutlineSize = cb ? 0 : 6, OutlineModulate = new Color(0, 0, 0, 0.8f),
            Shaded = cb, DoubleSided = false, AlphaCut = Label3D.AlphaCutMode.Discard,
        };
        // cb: painted in CB's own Courier New Bold, lit like the surface it's on, no outline
        if (cb && ScpcbD.Annex.AnnexPlates.Courier is { } f) l.Font = f;
        Root.AddChild(l);
        return l;
    }
}
