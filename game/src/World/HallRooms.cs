using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Annex;
using ScpcbD.Formats;
using ScpcbD.Sim.Map;
using H = ScpcbD.Sim.Map.HallRoomSpecs;

namespace ScpcbD.World;

/// <summary>
/// Builds the alternate rooms of layout 12 (Sim/Map/HallRoomSpecs.cs, user 2026-12-26) as prototypes Facility duplicates per
/// placement, like StorageRooms: crossroads under catwalks and under a giant fan, a pair of hallways for every zone, and the
/// living quarters' own rooms. Doorways are centred on the open sides; the way between them is kept clear (1.2 m each side).
/// </summary>
public static class HallRooms
{
    /// <summary>Off for --annex-zfight-halls, which wants the pieces.</summary>
    public static bool Merge = true;
    const float DoorW = Annex.Annex.DoorHoleW, DoorH = Annex.Annex.DoorHoleH;

    static StandardMaterial3D Tex(string t, float r = 1, float g = 1, float b = 1) => AnnexKit.Mat(t, new Color(r, g, b));
    static StandardMaterial3D Paint(float r, float g, float b) => AnnexKit.Flat(new Color(r, g, b));
    static StandardMaterial3D Glow(float r, float g, float b, float e = 1.5f) => AnnexKit.Flat(new Color(r, g, b), true, e);

    /// <summary>One room being built.</summary>
    sealed class B
    {
        public Node3D Root = null!; public AnnexKit K = null!; public string N = ""; public float W, Z0, Z1, Hgt; public H.Spec Spec = null!;
        int _lamps; readonly List<Vector3> _posts = new();
        /// <summary>False where a post stands already (two rails, or a rail and a flight, share a corner's).</summary>
        bool Post(Vector3 p) { if (_posts.Any(q => q.DistanceSquaredTo(p) < 0.08f * 0.08f)) return false; _posts.Add(p); return true; }
        public void Lamp(float x, float z, float energy = 0.8f, float range = 8f, Color? c = null, float? y = null) =>
            K.Light(new Vector3(x, (y ?? Hgt) - 0.15f, z), c ?? new Color(1f, 0.96f, 0.9f), energy, range).Name = $"Omni_{_lamps++}";
        public void Glowing(Vector3 at, Color c, float energy, float range) => K.Light(at, c, energy, range, false, false).Name = $"Omni_{_lamps++}";
        public void Box(float x, float y, float z, float sx, float sy, float sz, Material m, bool collide = false, float tile = 1f, float yaw = 0) =>
            K.Box(new Vector3(x, y, z), new Vector3(sx, sy, sz), m, tile, collide, null, yaw);

        /// <summary>A model standing on the floor (or at y), its collider its own bounds.</summary>
        public Node3D? Put(string model, float x, float z, float yaw = 0, float y = 0, bool collide = true)
        {
            if (model is "vending" or "bookcase") yaw += 180;   // these face -z
            var n = AnnexModels.Make(model);
            if (n == null) { GD.PushWarning($"HallRooms: no model {model}"); return null; }
            Aabb? box = null;
            void Walk(Node c, Transform3D t)
            {
                if (c is MeshInstance3D { Mesh: not null } mi) { var b = t * mi.GetAabb(); box = box is { } bb ? bb.Merge(b) : b; }
                foreach (var ch in c.GetChildren()) Walk(ch, ch is Node3D n3 ? t * n3.Transform : t);
            }
            Walk(n, Transform3D.Identity);
            if (box is not { } a) return null;
            n.Position = new Vector3(x, y - a.Position.Y, z);
            n.RotationDegrees = new Vector3(0, yaw, 0);
            Root.AddChild(n);
            if (collide)
            {
                var c = a.GetCenter(); var off = new Vector3(c.X, 0, c.Z).Rotated(Vector3.Up, Mathf.DegToRad(yaw));
                K.Collider(new Vector3(x + off.X, y + a.Size.Y / 2, z + off.Z), a.Size, yaw);
            }
            return n;
        }

        /// <summary>A round bar between two points.</summary>
        public void Bar(Vector3 a, Vector3 b, float r, Material m)
        {
            var d = b - a; float len = d.Length();
            if (len < 0.01f) return;
            var mi = K.Cylinder(a + d / 2, r, len, m, false);
            var up = d / len;
            if (Mathf.Abs(up.Y) < 0.999f) { var x = Vector3.Up.Cross(up).Normalized(); mi.Basis = new Basis(x, up, x.Cross(up)); }
        }

        /// <summary>A guard rail along a deck's edge: posts, two rails, a toe board, and something to lean on.</summary>
        public void Rail(float x0, float z0, float x1, float z1, float y, Material m)
        {
            var a = new Vector3(x0, y, z0); var b = new Vector3(x1, y, z1); float len = a.DistanceTo(b);
            if (len < 0.05f) return;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.4f));
            for (int i = 0; i <= n; i++) { var p = a.Lerp(b, i / (float)n); if (Post(p)) K.Box(p + Vector3.Up * 0.52f, new Vector3(0.045f, 1.04f, 0.045f), m, 1f, false); }
            foreach (float h in new[] { 0.55f, 1.05f }) Bar(a + Vector3.Up * h, b + Vector3.Up * h, 0.024f, m);
            bool alongX = Mathf.Abs(x1 - x0) > Mathf.Abs(z1 - z0);
            K.Box((a + b) / 2 + Vector3.Up * 0.07f, alongX ? new Vector3(len, 0.12f, 0.012f) : new Vector3(0.012f, 0.12f, len), m, 1f, false);
            K.Collider((a + b) / 2 + Vector3.Up * 0.55f, alongX ? new Vector3(len, 1.1f, 0.06f) : new Vector3(0.06f, 1.1f, len));
        }

        /// <summary>A flight of open steps along z from (y0, zA) to (y1, zB), over a sloped collider; rails on both sides.</summary>
        public void Stairs(float x, float width, float zA, float y0, float zB, float y1, Material tread, Material rail)
        {
            float run = Mathf.Abs(zB - zA), rise = y1 - y0, dir = Mathf.Sign(zB - zA);
            int n = Mathf.Max(2, Mathf.RoundToInt(rise / 0.2f));
            for (int i = 0; i < n; i++)
                K.Box(new Vector3(x, y0 + rise * (i + 1) / n - (i == n - 1 ? 0.026f : 0.02f), zA + dir * run * (i + 0.5f) / n), new Vector3(width - 0.08f, 0.04f, run / n + 0.03f), tread, 1f, false);
            float ang = Mathf.Atan2(rise, run), len = Mathf.Sqrt(run * run + rise * rise);
            var body = new StaticBody3D { Name = "Ramp", CollisionLayer = 1, CollisionMask = 0 };
            Root.AddChild(body);
            var mid = new Vector3(x, (y0 + y1) / 2, (zA + zB) / 2);
            var basis = new Basis(Vector3.Right, -dir * ang);
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(width, 0.1f, len) }, Transform = new Transform3D(basis, mid - basis.Y * 0.05f) });
            foreach (int s in new[] { -1, 1 })
            {
                float rx = x + s * (width / 2 - 0.02f);
                var a = new Vector3(rx, y0, zA); var b = new Vector3(rx, y1, zB);
                // the stringer, and a handrail
                var st = K.Box(Vector3.Zero, new Vector3(0.05f, 0.2f, len), rail, 1f, false);
                st.Transform = new Transform3D(basis, new Vector3(rx, mid.Y - 0.1f, mid.Z));
                Bar(a + Vector3.Up * 1.0f, b + Vector3.Up * 1.0f, 0.024f, rail);
                for (int i = 0; i <= 3; i++) { var p = a.Lerp(b, i / 3f); if (Post(p)) K.Box(p + Vector3.Up * 0.5f, new Vector3(0.04f, 1.0f, 0.04f), rail, 1f, false); }
                body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.05f, 1.0f, len) }, Transform = new Transform3D(basis, new Vector3(rx, mid.Y + 0.5f, mid.Z)) });
            }
        }

        /// <summary>A door that doesn't open, on a wall: a frame, a leaf, a handle and its number. yaw as a plate's.</summary>
        public void DeadDoor(float x, float z, float yaw, string title, Material leaf, Material frame)
        {
            var g = new Node3D { Position = new Vector3(x, 0, z), RotationDegrees = new Vector3(0, yaw, 0) };
            Root.AddChild(g);
            void P(float px, float py, float pz, float sx, float sy, float sz, Material m) => K.Box(new Vector3(px, py, pz), new Vector3(sx, sy, sz), m, 1f, false, g);
            P(0, 1.06f, 0.02f, 0.94f, 2.12f, 0.04f, leaf);
            foreach (int s in new[] { -1, 1 }) P(s * 0.52f, 1.06f, 0.04f, 0.1f, 2.12f, 0.08f, frame);
            P(0, 2.17f, 0.04f, 1.14f, 0.1f, 0.08f, frame);
            foreach (float y in new[] { 0.55f, 1.5f }) P(0, y, 0.043f, 0.66f, y < 1 ? 0.7f : 0.8f, 0.008f, frame);
            var brass = Paint(0.75f, 0.62f, 0.3f);
            P(0.37f, 1.02f, 0.075f, 0.05f, 0.05f, 0.07f, brass); P(0.33f, 1.02f, 0.115f, 0.13f, 0.025f, 0.02f, brass);
            K.Plate(title, new Vector3(0, 1.74f, 0.057f), 0, 0.36f, AnnexPlates.Style.Steel, g);
        }

        public void Title(string t, AnnexPlates.Style s = AnnexPlates.Style.White)
        {
            K.Plate(t, new Vector3(0, DoorH + 0.36f, Z1 - 0.006f), 180, 1.7f, s);
            if (Spec.Shape == RoomShape.Room2) K.Plate(t, new Vector3(0, DoorH + 0.36f, Z0 + 0.006f), 0, 1.7f, s);
        }
    }

    public static Node3D Build(string name)
    {
        using var __lp = ScpcbD.Core.LoadProf.T("HallRooms " + name[H.Prefix.Length..]);
        var spec = H.Of(name); var (w, z0, z1) = H.Size(name);
        var root = new Node3D { Name = name };
        string n = name[H.Prefix.Length..];
        bool shz = spec.Kind == H.Shz, lqz = spec.Kind == H.Lqz;
        var b = new B { Root = root, K = new AnnexKit(root) { Cage = shz || n.StartsWith("hcz") || H.IsCatwalk(name) }, N = n, W = w, Z0 = z0, Z1 = z1, Hgt = H.Height(name), Spec = spec };
        var open = new AnnexKit.Openings();
        if (spec.Shape is RoomShape.Room2 or RoomShape.Room4) open.Door(0, 0, DoorW, DoorH);
        open.Door(2, 0, DoorW, DoorH);
        if (spec.Shape == RoomShape.Room2C) open.Door(1, 0, DoorW, DoorH);
        if (spec.Shape is RoomShape.Room3 or RoomShape.Room4) { open.Door(1, 0, DoorW, DoorH); open.Door(3, 0, DoorW, DoorH); }
        if (n == "lczglass") foreach (int s in new[] { 1, 3 }) foreach (float z in new[] { -4.4f, 0f, 4.4f }) open.Window(s, z, 3.0f, 1.0f, 2.5f);

        var (floor, wall, ceil) = n switch
        {
            "ev054" => (Tex("tilefloor.jpg", 0.72f, 0.84f, 0.86f), Tex("whitewall.jpg", 0.86f, 0.95f, 0.95f), Tex("ceiling.jpg")),
            "ev098" => (Tex("tilefloor.jpg", 0.62f, 0.7f, 0.74f), Tex("whitewall.jpg", 0.9f, 0.93f, 0.9f), Tex("ceiling.jpg")),
            "ev017" => (Tex("concretefloor.jpg"), Tex("whitewall.jpg"), Tex("metal3.jpg")),
            "ev019" => (Tex("tilefloor.jpg", 0.7f, 0.72f, 0.74f), Tex("whitewall.jpg", 0.85f, 0.88f, 0.88f), Tex("metal3.jpg")),
            "ev008" => (Tex("tilefloor.jpg", 0.8f, 0.86f, 0.82f), Tex("whitewall.jpg", 0.82f, 0.9f, 0.86f), Tex("ceiling.jpg")),
            "ev075" or "ev088" => (Tex("concretefloor.jpg"), Tex("whitewall.jpg", 0.86f, 0.87f, 0.84f), Tex("metal3.jpg")),
            "ev121" => (Tex("concretefloor.jpg"), Tex("whitewall.jpg", 0.9f, 0.87f, 0.8f), Tex("ceiling.jpg")),
            "ev023" or "ev058" or "ev060" => (Tex("concretefloor.jpg"), Tex("concretewall.jpg"), Tex("metal3.jpg")),
            "ev056" => (Tex("tilefloor.jpg"), Tex("officewall.jpg"), Tex("ceiling.jpg")),
            "ev082" => (Tex("wood.jpg"), Tex("officewall.jpg"), Tex("ceiling.jpg")),
            _ when shz => (Tex("metal3.jpg", 0.75f, 0.75f, 0.78f), Tex("metalpanels.jpg"), Tex("metal_darker.jpg")),
            _ when lqz => (n is "lqzcanteen" or "lqzwash" ? Tex("tilefloor.jpg") : n == "lqzgym" ? Paint(0.2f, 0.24f, 0.22f) : Tex("cloth.jpg", 0.42f, 0.5f, 0.4f), Tex("officewall.jpg"), Tex("ceiling.jpg")),
            _ when H.IsCatwalk(name) => (Tex("concretefloor.jpg"), Tex("concretewall.jpg"), Tex("metal_darker.jpg")),
            _ when H.IsFan(name) => (Tex("concretefloor.jpg", 0.7f, 0.7f, 0.7f), Tex("concretewall.jpg", 0.7f, 0.7f, 0.7f), Tex("metal_darker.jpg")),
            "hcztrench" or "hczribs" => (Tex("concretefloor.jpg"), Tex("concretewall.jpg"), Tex("metal3.jpg")),
            "ezgallery" or "ezwait" => (Tex("tilefloor.jpg"), Tex("officewall.jpg"), Tex("ceiling.jpg")),
            _ => (Tex("tilefloor.jpg"), Tex("whitewall.jpg"), Tex("ceiling.jpg")),
        };
       
        b.K.Room(H.West(name), z0, w, z1, 0, b.Hgt, floor, wall, ceil, open, !H.IsFan(name));
        var rng = new System.Random(n.Sum(c => c * 31));
        Node3D? fan = null;
        if (H.IsCatwalk(name)) Catwalks(b, shz);
        else if (H.IsFan(name)) fan = FanRoom(b, ceil);
        else if (H.IsEvent(name)) { }   // (dressed by its own class: Annex/EventRooms)
        else if (H.IsCorner(name)) LczCorner(b, rng);
        else switch (n)
        {
            case "lczglass": LczGlass(b, rng); break;
            case "lczbay": LczBay(b); break;
            case "hcztrench": HczTrench(b); break;
            case "hczribs": HczRibs(b); break;
            case "shzvault": ShzFrames(b); break;
            case "shzcable": ShzCable(b, rng); break;
            case "ezgallery": EzGallery(b); break;
            case "ezwait": EzWait(b); break;
            case "lqzhall": LqzHall(b); break;
            case "lqzhall2": LqzHall2(b); break;
            case "lqzdorm": Dorm(b, rng); break;
            case "lqzcanteen": Canteen(b, rng); break;
            case "lqzlounge": Lounge(b); break;
            case "lqzwash": Wash(b); break;
            case "lqzgym": Gym(b); break;
            case "lqzroom": Bedroom(b, false); break;
            case "lqzsuite": Bedroom(b, true); break;
            case "lqzcommons3": case "lqzcommons4": Commons(b); break;
        }
        Thin(root);
        if (Merge) AnnexMesh.MergeStatic(root, prune: true);
        if (fan != null) root.AddChild(fan);   // after the merge: it turns
        if (lqz) ShzSkin.ApplyLqz(root);       // the zone's green stripes for the Entrance Zone's orange ones
        root.AddChild(new Node3D { Name = "Entities" });
        return root;
    }

    /// <summary>Round things as finely cut as their size asks for: Godot's own 64 sides and 32 rings made a hall of pipes 97,000
    /// triangles.</summary>
    static void Thin(Node n)
    {
        if (n is MeshInstance3D mi)
        {
            if (mi.Mesh is CylinderMesh { RadialSegments: 64 } c)
            {
                float r = Mathf.Max(c.TopRadius, c.BottomRadius);
                mi.Mesh = new CylinderMesh { TopRadius = c.TopRadius, BottomRadius = c.BottomRadius, Height = c.Height, RadialSegments = r < 0.06f ? 8 : r < 0.2f ? 16 : 28, Rings = 0, CapTop = c.CapTop, CapBottom = c.CapBottom };
            }
            else if (mi.Mesh is SphereMesh { RadialSegments: 64 } sp) { int k = sp.Radius < 0.1f ? 10 : 24; mi.Mesh = new SphereMesh { Radius = sp.Radius, Height = sp.Height, RadialSegments = k, Rings = k / 2 }; }
        }
        foreach (var ch in n.GetChildren()) Thin(ch);
    }

    // ---------------------------------------------------------------- crossroads

    /// <summary>A shaft of a room: a gallery round the walls at 3.4 m with a bridge across, a second bridge over that at 5.9 m, two
    /// flights up from the floor and one between the levels.</summary>
    static void Catwalks(B b, bool shz)
    {
        const float y1 = 3.4f, y2 = 5.9f, o = 7.78f, i = 6.35f, t = 0.08f, hb = 0.8f;   // (bridges and flights wide enough for a Class-D's body, 1.28 m: WaypointGraph.Catwalks walks them)
        var deck = Tex("metal3.jpg", 0.85f, 0.85f, 0.88f); var rail = shz ? Paint(0.5f, 0.12f, 0.1f) : Paint(0.72f, 0.58f, 0.12f); var steel = Paint(0.3f, 0.31f, 0.34f);
        void Deck(float x0, float zz0, float x1, float zz1, float y) => b.K.Box(new Vector3((x0 + x1) / 2, y - t / 2, (zz0 + zz1) / 2), new Vector3(x1 - x0, t, zz1 - zz0), deck, 1f, true);
        void Beam(float x0, float zz0, float x1, float zz1, float y) => b.K.Box(new Vector3((x0 + x1) / 2, y - t - 0.09f, (zz0 + zz1) / 2), new Vector3(Mathf.Max(0.08f, x1 - x0), 0.17f, Mathf.Max(0.08f, zz1 - zz0)), steel, 1f, false);
        // the gallery
        Deck(-o, i, o, o, y1); Deck(-o, -o, o, -i, y1); Deck(i, -i, o, i, y1); Deck(-o, -i, -i, i, y1);
        // its bridge, along x
        Deck(-i, -hb, i, hb, y1);
        foreach (float e in new[] { -0.62f, 0.62f }) Beam(-i, e, i, e, y1);
        foreach (int s in new[] { -1, 1 }) { Beam(-i, s * (i + 0.05f), i, s * (i + 0.05f), y1); Beam(s * (i + 0.05f), -i, s * (i + 0.05f), i, y1); }
        // flight A up in the +x +z quarter, B in the -x +z one (both meet the +z gallery); C from the bridge's -x end to the upper deck
        const float sx = 5.55f, sw = 1.5f;
        b.Stairs(sx, sw, 1.45f, 0, i, y1, deck, rail);
        b.Stairs(-sx, sw, 1.45f, 0, i, y1, deck, rail);
        b.Stairs(-sx, sw, -hb, y1, -4.3f, y2, deck, rail);
        float a0 = sx - sw / 2, a1 = sx + sw / 2;
        // gallery rails, open where the flights and the bridge meet it
        b.Rail(-a0, i, a0, i, y1, rail); b.Rail(a1, i, i, i, y1, rail); b.Rail(-i, i, -a1, i, y1, rail);
        b.Rail(-i, -i, i, -i, y1, rail);
        foreach (int s in new[] { -1, 1 }) { b.Rail(s * i, hb, s * i, i, y1, rail); b.Rail(s * i, -i, s * i, -hb, y1, rail); }
        b.Rail(-i, hb, i, hb, y1, rail); b.Rail(-a0, -hb, i, -hb, y1, rail); b.Rail(-i, -hb, -a1, -hb, y1, rail);
        // the upper deck: a landing over the flight's head, then the high bridge to the +z wall
        Deck(-a1, -5.9f, hb, -4.3f, y2); Deck(-hb, -4.3f, hb, o, y2);
        foreach (float e in new[] { -0.62f, 0.62f }) Beam(e, -4.3f, e, o, y2);
        Beam(-a1, -5.82f, hb, -5.82f, y2); Beam(-a0, -4.38f, -hb, -4.38f, y2);
        b.Rail(-a1, -5.9f, hb, -5.9f, y2, rail); b.Rail(-a1, -5.9f, -a1, -4.3f, y2, rail); b.Rail(-a0, -4.3f, -hb, -4.3f, y2, rail);
        b.Rail(hb, -5.9f, hb, o, y2, rail); b.Rail(-hb, -4.3f, -hb, o, y2, rail);
        // hung from the ceiling, the gallery on brackets
        foreach (var (hx, hz) in new[] { (-hb + 0.04f, -4.36f), (hb - 0.04f, -5.86f), (-hb + 0.04f, 1.5f), (hb - 0.04f, 1.5f), (-hb + 0.04f, 5.2f), (hb - 0.04f, 5.2f), (-a1 + 0.04f, -5.86f) })
            b.Bar(new Vector3(hx, y2, hz), new Vector3(hx, b.Hgt, hz), 0.03f, steel);
        for (float p = -6f; p <= 6.1f; p += 3f)
            foreach (int s in new[] { -1, 1 })
            {
                if (Mathf.Abs(p) < 1.2f) continue;   // over the doorways
                b.Bar(new Vector3(s * 7.75f, y1 - 1.3f, p), new Vector3(s * (i + 0.15f), y1 - t - 0.1f, p), 0.035f, steel);
                b.Bar(new Vector3(p, y1 - 1.3f, s * 7.75f), new Vector3(p, y1 - t - 0.1f, s * (i + 0.15f)), 0.035f, steel);
            }
        // pipes up two corners and along the walls, high
        var pipe = Tex("Pipes_NoRust2.jpg", 0.7f, 0.7f, 0.7f); var red = Paint(0.5f, 0.13f, 0.1f);
        foreach (var (px, pz, r, m) in new[] { (7.5f, -7.5f, 0.16f, (Material)pipe), (7.05f, -7.55f, 0.1f, red), (-7.5f, -7.5f, 0.13f, pipe) })
            b.Bar(new Vector3(px, 0, pz), new Vector3(px, b.Hgt, pz), r, m);
        b.Bar(new Vector3(-7.7f, 7.4f, -7.45f), new Vector3(7.7f, 7.4f, -7.45f), 0.18f, pipe);
        b.Bar(new Vector3(-7.7f, 6.95f, -7.55f), new Vector3(7.7f, 6.95f, -7.55f), 0.09f, red);
        // on the floor: crates and drums out of the way, in the -z quarters
        foreach (int s in new[] { -1, 1 })
        {
            b.Box(s * 5.4f, 0.45f, -5.6f, 1.1f, 0.9f, 1.1f, Tex("wood.jpg"), true); b.Box(s * 5.35f, 1.18f, -5.65f, 0.8f, 0.55f, 0.8f, Tex("wood.jpg", 0.85f, 0.8f, 0.7f), true, 1f, 14);
            b.K.Cylinder(new Vector3(s * 3.9f, 0.45f, -6.6f), 0.3f, 0.9f, s < 0 ? red : Paint(0.2f, 0.28f, 0.4f));
        }
        foreach (int s in new[] { -1, 1 }) { b.Lamp(s * 3.6f, -3.2f, 2.6f, 14); b.Lamp(s * 3.6f, 3.4f, 2.6f, 14); }
        // under the gallery it is dark: a bulkhead lamp over each doorway
        var glow = shz ? new Color(1f, 0.35f, 0.25f) : new Color(1f, 0.8f, 0.5f);
        foreach (var (lx, lz) in Doorways(b))
        {
            b.K.Box(new Vector3(lx * 7.72f, 2.95f, lz * 7.72f), new Vector3(lx != 0 ? 0.12f : 0.34f, 0.14f, lz != 0 ? 0.12f : 0.34f), AnnexKit.Flat(glow, true, 1.4f), 1f, false);
            b.Glowing(new Vector3(lx * 7.2f, 2.85f, lz * 7.2f), glow, 1.3f, 7f);
        }
    }

    /// <summary>A light containment corner (openings +z and +x): the way round it 3.2 m wide, and behind Level 1 doors a storeroom outside the bend,
    /// inside it, or both. Without the inner one that quarter is a waiting bay.</summary>
    static void LczCorner(B b, System.Random rng)
    {
        const float c = H.CornerWall, t = H.CornerWallT, m = c + t / 2, E = 7.8f; float h = b.Hgt, x0 = H.West(b.Root.Name), z0 = b.Z0;
        var wall = Tex("whitewall.jpg"); var dado = Paint(0.35f, 0.47f, 0.46f); var dark = Paint(0.2f, 0.21f, 0.23f); var grey = Paint(0.55f, 0.57f, 0.6f);
        bool west = !b.N.EndsWith("in"), inner = b.N != "lczcorner";
        AnnexKit.Hole Hole(float at) => new(at - DoorW / 2, DoorW, 0, DoorH);
        // a stripe and a skirting along a wall's corridor face, clear of the doorway in it
        void Band(bool alongZ, float face, float side, float from, float to, float? door = null)
        {
            var runs = door is { } d ? new[] { (from, d - DoorW / 2 - 0.14f), (d + DoorW / 2 + 0.14f, to) } : new[] { (from, to) };
            foreach (var (p, q) in runs)
            {
                if (q - p < 0.1f) continue; float mid = (p + q) / 2, len = q - p;
                foreach (var (y, hh, th, mat) in new[] { (1.15f, 0.16f, 0.03f, dado), (0.07f, 0.14f, 0.02f, dark) })
                    if (alongZ) b.Box(face + side * (th / 2 + 0.002f), y, mid, th, hh, len, mat); else b.Box(mid, y, face + side * (th / 2 + 0.002f), len, hh, th, mat);
            }
        }
        // the store outside the bend: along the -x side, closed off at z 3.2
        const float cz = 3.2f;
        if (west)
        {
            // (a wall's line is its front face, on the left hand going along it; its thickness lies behind)
            b.K.Wall(new Vector3(-c, 0, E), new Vector3(-c, 0, z0), h, wall, new List<AnnexKit.Hole> { Hole(E - 0.7f) }, t, 2f, twoSided: true);
            b.K.Wall(new Vector3(-m - t / 2, 0, cz), new Vector3(x0, 0, cz), h, wall, null, 0.2f, 2f, twoSided: true);
            Band(true, -c, 1, z0 + 0.03f, E - 0.03f, 0.7f);
            Shelves(b, rng, x0, 1, -1.75f, 2.95f);
            Clutter(b, rng, x0 + 0.95f, cz - 0.55f, -m - t / 2 - 0.45f, z0 + 0.45f);
            b.Lamp((x0 - m) / 2, 0.7f, 0.9f, 6f, new Color(1f, 0.93f, 0.8f));
            b.K.Plate("STORES", new Vector3(-c + 0.006f, DoorH + 0.34f, 0.7f), 90, 0.9f, AnnexPlates.Style.Black);
        }
        else Band(true, x0, 1, z0 + 0.03f, E - 0.03f);
        if (inner)
        {
            b.K.Wall(new Vector3(c, 0, c + 0.01f), new Vector3(c, 0, E), h, wall, null, t, 2f, twoSided: true);
            b.K.Wall(new Vector3(E, 0, c), new Vector3(c, 0, c), h, wall, new List<AnnexKit.Hole> { Hole(E - 4.7f) }, t, 2f, twoSided: true);
            b.Box(c + 0.02f, h / 2, c + 0.02f, 0.08f, h - 0.01f, 0.08f, grey);   // the corner's edge, capped
            Band(true, c, -1, c + 0.065f, E - 0.03f); Band(false, c, -1, c + 0.065f, E - 0.03f, 4.7f);
            Shelves(b, rng, E, -1, 2.2f, 6.9f);
            Clutter(b, rng, E - 1.1f, 7.3f, m + t / 2 + 0.5f, 7.2f);
            // a work table with a lamp's worth of paper on it, against the +z wall
            b.Box(4.4f, 0.82f, 7.35f, 1.9f, 0.05f, 0.8f, Tex("wood.jpg")); foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { 7.03f, 7.67f }) b.Box(4.4f + s * 0.88f, 0.4f, z, 0.06f, 0.79f, 0.06f, dark);
            b.K.Collider(new Vector3(4.4f, 0.42f, 7.35f), new Vector3(1.9f, 0.84f, 0.8f));
            for (int k = 0; k < 3; k++) b.Box(3.8f + k * 0.5f, 0.855f + k * 0.001f, 7.3f, 0.21f, 0.012f + 0.01f * k, 0.3f, Paint(0.88f, 0.87f, 0.82f), false, 1f, rng.Next(-20, 20));
            b.Lamp(4.8f, 4.7f, 0.95f, 7f, new Color(1f, 0.93f, 0.8f));
            b.K.Plate("STORES", new Vector3(4.7f, DoorH + 0.34f, c - 0.006f), 180, 0.9f, AnnexPlates.Style.Black);
        }
        else
        {
            // the waiting bay inside the bend: seats along both walls, a planter between them, a notice board
            var seat = Paint(0.2f, 0.34f, 0.4f);
            void Row(float x, float z, float yaw)
            {
                var g = new Node3D { Position = new Vector3(x, 0, z), RotationDegrees = new Vector3(0, yaw, 0) }; b.Root.AddChild(g);
                b.K.Box(new Vector3(0, 0.2f, 0), new Vector3(1.9f, 0.4f, 0.06f), dark, 1f, false, g);
                for (int k = -1; k <= 1; k++) { b.K.Box(new Vector3(k * 0.66f, 0.45f, 0.06f), new Vector3(0.56f, 0.06f, 0.5f), seat, 1f, false, g); b.K.Box(new Vector3(k * 0.66f, 0.78f, -0.18f), new Vector3(0.56f, 0.5f, 0.05f), seat, 1f, false, g); }
                bool q = Mathf.Abs(yaw) is > 45 and < 135; b.K.Collider(new Vector3(x, 0.24f, z), q ? new Vector3(0.6f, 0.48f, 2f) : new Vector3(2f, 0.48f, 0.6f));
            }
            Row(E - 0.3f, 3.3f, -90); Row(E - 0.3f, 5.6f, -90); Row(3.2f, E - 0.3f, 180); Row(5.5f, E - 0.3f, 180);
            Planter(b, 2.1f, 2.1f, 0.9f, true);
            b.Box(5.5f, 1.75f, E - 0.022f, 1.5f, 0.9f, 0.03f, Tex("wood.jpg")); for (int k = 0; k < 4; k++) b.Box(5.0f + k * 0.33f, 1.72f + (k % 2) * 0.16f, E - 0.04f, 0.21f, 0.29f, 0.004f, Paint(0.9f, 0.89f, 0.84f));
            Band(true, E, -1, c, E - 0.03f); Band(false, E, -1, c, E - 0.03f);
            b.Lamp(5f, 5f, 0.8f, 8f);
        }
        Band(false, z0, 1, (west ? -c : x0) + 0.03f, E - 0.03f);
        // pipes along the outer walls, high, and the lamps of the way round
        var pipe = Tex("Pipes_NoRust2.jpg", 0.8f, 0.8f, 0.8f); float px = west ? -c : x0;
        b.Bar(new Vector3(px + 0.16f, h - 0.3f, z0 + 0.16f), new Vector3(px + 0.16f, h - 0.3f, E), 0.07f, pipe); b.Bar(new Vector3(px + 0.16f, h - 0.3f, z0 + 0.16f), new Vector3(E, h - 0.3f, z0 + 0.16f), 0.07f, pipe);
        b.Lamp(0, 0.1f, 0.85f, 8f); b.Lamp(0, 5.2f, 0.7f, 7f); b.Lamp(5.2f, 0, 0.7f, 7f);
    }

    /// <summary>Steel shelving against a wall at x, four levels; the one at chest height is left clear for what lies on it. s: which way the room is.</summary>
    static void Shelves(B b, System.Random rng, float x, int s, float z0, float z1)
    {
        var post = Paint(0.36f, 0.39f, 0.42f); var board = Paint(0.62f, 0.64f, 0.66f); const float D = 0.55f; float cx = x + s * (D / 2 + 0.03f), zc = (z0 + z1) / 2, len = z1 - z0;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.6f));
        for (int i = 0; i <= n; i++) foreach (int e in new[] { -1, 1 }) b.Box(cx + e * (D / 2 - 0.022f), 1.1f, Mathf.Lerp(z0 + 0.03f, z1 - 0.03f, i / (float)n), 0.04f, 2.2f, 0.04f, post);
        foreach (float y in new[] { 0.2f, 0.62f, H.CornerShelf, 1.6f }) b.Box(cx, y - 0.015f, zc, D - 0.06f, 0.03f, len - 0.035f, board);
        b.K.Collider(new Vector3(cx, H.CornerShelf / 2, zc), new Vector3(D, H.CornerShelf, len)); b.K.Collider(new Vector3(cx, 1.585f, zc), new Vector3(D, 0.03f, len));
        var mats = new Material[] { Tex("wood.jpg", 0.85f, 0.75f, 0.58f), Tex("wood.jpg", 0.72f, 0.62f, 0.48f), Paint(0.3f, 0.4f, 0.46f), Paint(0.5f, 0.52f, 0.5f) };
        foreach (float y in new[] { 0.2f, 0.62f, 1.6f })
            for (float z = z0 + 0.3f; z < z1 - 0.3f;)
            {
                float w = 0.28f + (float)rng.NextDouble() * 0.26f, hh = 0.16f + (float)rng.NextDouble() * 0.16f;
                if (rng.Next(4) > 0) b.Box(cx + s * 0.01f * rng.Next(-3, 3), y + hh / 2 + 0.001f, z + w / 2, 0.36f, hh, w - 0.04f, mats[rng.Next(mats.Length)]);
                z += w + 0.05f;
            }
    }

    /// <summary>A stack of boxes, and a bucket, out of the way.</summary>
    static void Clutter(B b, System.Random rng, float x, float z, float x2, float z2)
    {
        b.Box(x, 0.22f, z, 0.5f, 0.44f, 0.5f, Tex("wood.jpg", 0.85f, 0.75f, 0.58f), true, 1f, rng.Next(-12, 12)); b.Box(x + 0.02f, 0.6f, z, 0.38f, 0.3f, 0.38f, Tex("wood.jpg", 0.72f, 0.62f, 0.48f), false, 1f, rng.Next(-25, 25));
        b.K.Cylinder(new Vector3(x2, 0.17f, z2), 0.15f, 0.34f, Paint(0.25f, 0.38f, 0.5f));
    }

    static IEnumerable<(int x, int z)> Doorways(B b)
    {
        yield return (0, 1);
        if (b.Spec.Shape is RoomShape.Room4 or RoomShape.Room2) yield return (0, -1);
        if (b.Spec.Shape is RoomShape.Room4 or RoomShape.Room3) { yield return (1, 0); yield return (-1, 0); }
    }

    /// <summary>A low ceiling with a great round shaft in it: a slow fan, a red lamp behind it, and no other light.</summary>
    static Node3D FanRoom(B b, Material ceil)
    {
        const float R = 3.6f; float h = b.Hgt, zc = b.Spec.Shape == RoomShape.Room3 ? 0.6f : 0, top = h + 3.4f;
        var dark = Paint(0.16f, 0.16f, 0.18f); var steel = Paint(0.32f, 0.33f, 0.36f);
        // the ceiling round the hole, facing down; the shaft's wall, facing in; its lid
        const int N = 48;
        Vector3 Edge(int k)   // where the ray at this angle meets the room's rectangle
        {
            float a = k * Mathf.Tau / N, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float tx = Mathf.Abs(c) < 1e-4f ? 1e9f : b.W / Mathf.Abs(c), tz = Mathf.Abs(s) < 1e-4f ? 1e9f : (s > 0 ? b.Z1 - zc : zc - b.Z0) / Mathf.Abs(s);
            float t = Mathf.Min(tx, tz); return new Vector3(c * t, h, zc + s * t);
        }
        Vector3 Rim(int k, float y, float r = R) { float a = k * Mathf.Tau / N; return new Vector3(Mathf.Cos(a) * r, y, zc + Mathf.Sin(a) * r); }
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        void V(Vector3 p, Vector3 nn, Vector2 uv) { st.SetNormal(nn); st.SetUV(uv); st.AddVertex(p); }
        Vector2 Flat(Vector3 p) => new(p.X / 2, p.Z / 2);
        // a triangle wound so that it faces nn (Godot: clockwise is the front)
        void Tri(Vector3 p, Vector3 q, Vector3 r, Vector3 nn, System.Func<Vector3, Vector2> uv)
        {
            if ((q - p).Cross(r - p).Dot(nn) > 0) (q, r) = (r, q);
            V(p, nn, uv(p)); V(q, nn, uv(q)); V(r, nn, uv(r));
        }
        for (int k = 0; k < N; k++)
        {
            Vector3 e0 = Edge(k), e1 = Edge(k + 1), r0 = Rim(k, h), r1 = Rim(k + 1, h);
            Tri(e0, e1, r0, Vector3.Down, Flat); Tri(e1, r1, r0, Vector3.Down, Flat);
            // the corner the two edge points straddle
            if (Mathf.Abs(e0.X - e1.X) > 0.01f && Mathf.Abs(e0.Z - e1.Z) > 0.01f)
                Tri(e0, new Vector3(Mathf.Sign(e0.X) * b.W, h, e0.Z + e1.Z > 2 * zc ? b.Z1 : b.Z0), e1, Vector3.Down, Flat);
        }
        b.Root.AddChild(new MeshInstance3D { Name = "CeilingRing", Mesh = st.Commit(), MaterialOverride = ceil });
        st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < N; k++)
        {
            Vector3 a = Rim(k, h), c = Rim(k + 1, h), d = Rim(k + 1, top), e = Rim(k, top); var mid = (a + c) / 2; var nn = new Vector3(-mid.X, 0, zc - mid.Z).Normalized();
            float u0 = k * Mathf.Tau * R / N / 2, u1 = (k + 1) * Mathf.Tau * R / N / 2;
            System.Func<Vector3, Vector2> uv = p => new Vector2(p.DistanceSquaredTo(a) < 0.0001f || p.DistanceSquaredTo(e) < 0.0001f ? u0 : u1, -p.Y / 2);
            Tri(a, c, d, nn, uv); Tri(a, d, e, nn, uv);
            Tri(Rim(k, top), Rim(k + 1, top), new Vector3(0, top, zc), Vector3.Down, Flat);
        }
        b.Root.AddChild(new MeshInstance3D { Name = "Shaft", Mesh = st.Commit(), MaterialOverride = Tex("metalpanels.jpg", 0.75f, 0.75f, 0.75f) });
        b.K.Collider(new Vector3(0, h + 0.1f, (b.Z0 + b.Z1) / 2), new Vector3(2 * b.W, 0.2f, b.Z1 - b.Z0));   // nothing gets up there
        // the rim, and a guard of bars under the blades
        for (int k = 0; k < N; k++) b.Bar(Rim(k, h - 0.03f, R + 0.05f), Rim(k + 1, h - 0.03f, R + 0.05f), 0.06f, steel);
        Emblem(b, h + 0.05f, zc, R);
        // what the motor hangs from, and the lamp behind it all
        b.Box(0, h + 1.75f, zc, 2 * R - 0.06f, 0.16f, 0.22f, dark);
        b.K.Cylinder(new Vector3(0, h + 1.45f, zc), 0.36f, 0.7f, dark, false);
        foreach (int s in new[] { -1, 1 })
            b.K.Cylinder(new Vector3(0, top - 0.09f, zc + s * 1.6f), 0.34f, 0.12f, AnnexKit.Flat(new Color(1f, 0.12f, 0.06f), true, 2.6f), false);
        var red = new OmniLight3D
        {
            Name = "Omni_red", Position = new Vector3(0, top - 0.45f, zc), LightColor = new Color(1f, 0.1f, 0.05f), LightEnergy = 16f, OmniRange = 14f, OmniAttenuation = 0.8f,
            ShadowEnabled = true, ShadowBias = 0.05f, LightVolumetricFogEnergy = 0,
        };
        b.Root.AddChild(red);
        // conduits, breaker boxes and drums against the walls
        foreach (int sx in new[] { -1, 1 }) foreach (float zz in new[] { b.Z0 + 0.35f, b.Z1 - 0.35f })
        {
            b.Box(sx * (b.W - 0.45f), 1.45f, zz + (zz < 0 ? -0.24f : 0.24f), 0.6f, 0.9f, 0.2f, steel);
            b.Bar(new Vector3(sx * (b.W - 0.3f), 1.9f, zz + (zz < 0 ? -0.27f : 0.27f)), new Vector3(sx * (b.W - 0.3f), h, zz + (zz < 0 ? -0.27f : 0.27f)), 0.035f, dark);
            b.K.Cylinder(new Vector3(sx * (b.W - 1.6f), 0.45f, zz + (zz < 0 ? 0.15f : -0.15f)), 0.3f, 0.9f, dark);
        }
        foreach (float zz in new[] { b.Z0 + 0.12f, b.Z1 - 0.12f }) foreach (float r in new[] { 0f, 0.2f })
            b.Bar(new Vector3(-b.W, h - 0.16f - r, zz), new Vector3(b.W, h - 0.16f - r, zz), 0.055f, r == 0 ? steel : dark);

        // the fan itself
        var fan = new SlowFan { Name = "Fan", Position = new Vector3(0, h + 0.75f, zc) };
        var fk = new AnnexKit(fan);
        fk.Cylinder(Vector3.Zero, 0.5f, 0.5f, dark, false); fk.Cylinder(new Vector3(0, -0.28f, 0), 0.3f, 0.12f, steel, false);
        const int Blades = 5;
        for (int k = 0; k < Blades; k++)
        {
            // a broad twisted blade: narrow and steep at the hub, wide and flatter at the tip
            var bt = new SurfaceTool(); bt.Begin(Mesh.PrimitiveType.Triangles);
            const int Seg = 8; const float r0 = 0.42f, r1 = R - 0.12f, th = 0.035f;
            Vector3 P(int j, float side, float up)
            {
                float f = j / (float)Seg, r = Mathf.Lerp(r0, r1, f), half = Mathf.Lerp(0.3f, 0.78f, Mathf.Pow(f, 0.7f)) * (f > 0.99f ? 0.92f : 1), pitch = Mathf.DegToRad(Mathf.Lerp(38, 17, f));
                return new Vector3(r, side * half * Mathf.Sin(pitch) + up * th, side * half * Mathf.Cos(pitch) - up * th * Mathf.Sin(pitch));
            }
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outw)
            {
                var nn = (p1 - p0).Cross(p2 - p0).Normalized(); if (nn.Dot(outw) < 0) nn = -nn;
                void T(Vector3 q0, Vector3 q1, Vector3 q2) { if ((q1 - q0).Cross(q2 - q0).Dot(nn) > 0) (q1, q2) = (q2, q1); foreach (var q in new[] { q0, q1, q2 }) { bt.SetNormal(nn); bt.SetUV(new Vector2(q.X, q.Z)); bt.AddVertex(q); } }
                T(p0, p1, p2); T(p0, p2, p3);
            }
            for (int j = 0; j < Seg; j++)
            {
                Quad(P(j, -1, 1), P(j + 1, -1, 1), P(j + 1, 1, 1), P(j, 1, 1), Vector3.Up);
                Quad(P(j, -1, -1), P(j + 1, -1, -1), P(j + 1, 1, -1), P(j, 1, -1), Vector3.Down);
                foreach (int s in new[] { -1, 1 }) Quad(P(j, s, -1), P(j + 1, s, -1), P(j + 1, s, 1), P(j, s, 1), new Vector3(0, 0, s));
            }
            Quad(P(Seg, -1, -1), P(Seg, 1, -1), P(Seg, 1, 1), P(Seg, -1, 1), Vector3.Right);
            fan.AddChild(new MeshInstance3D { Name = $"Blade{k}", Mesh = bt.Commit(), MaterialOverride = Tex("metal3.jpg", 0.5f, 0.5f, 0.52f), Rotation = new Vector3(0, k * Mathf.Tau / Blades, 0) });
        }
        return fan;
    }

    /// <summary>The guard under the fan is the Foundation's emblem cut from plate (user 2026-12-26), to the proportions of CB's own
    /// Logo_of_the_SCP_Foundation.png: the outline with its three tabs, the thick ring, three arrows to the middle, on thin spokes.
    /// Upright for somebody looking up as they walk in; the lamp above throws it on the floor.</summary>
    static void Emblem(B b, float y, float zc, float R)
    {
        float k = (R - 0.02f) / 279f;   // the picture's pixels (300 the middle) to metres; a tab's corner is 279 out
        const float th = 0.05f;
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(Vector2 p, float up) => new(p.X * k, y + up, zc + p.Y * k);
        void Face(Vector3 a, Vector3 c, Vector3 d, Vector3 nn)
        {
            if ((c - a).Cross(d - a).Dot(nn) > 0) (c, d) = (d, c);
            foreach (var q in new[] { a, c, d }) { st.SetNormal(nn); st.SetUV(new Vector2(q.X + q.Y, q.Z)); st.AddVertex(q); }
        }
        // a convex piece of plate
        void Piece(params Vector2[] o)
        {
            var mid = Vector2.Zero; foreach (var q in o) mid += q / o.Length;
            for (int i = 1; i + 1 < o.Length; i++) { Face(P(o[0], 0), P(o[i], 0), P(o[i + 1], 0), Vector3.Down); Face(P(o[0], th), P(o[i], th), P(o[i + 1], th), Vector3.Up); }
            for (int i = 0; i < o.Length; i++)
            {
                var a = o[i]; var c = o[(i + 1) % o.Length]; var e = c - a; var n2 = new Vector2(e.Y, -e.X).Normalized(); if (n2.Dot(a - mid) < 0) n2 = -n2;
                var nn = new Vector3(n2.X, 0, n2.Y); Face(P(a, 0), P(c, 0), P(c, th), nn); Face(P(a, 0), P(c, th), P(a, th), nn);
            }
        }
        static Vector2 Pol(float deg, float r) => new(Mathf.Sin(Mathf.DegToRad(deg)) * r, Mathf.Cos(Mathf.DegToRad(deg)) * r);   // 0 = the first tab, +z
        void Arc(float a0, float a1, float r0, float r1) { int n = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / 5)); for (int i = 0; i < n; i++) { float p = Mathf.Lerp(a0, a1, i / (float)n), q = Mathf.Lerp(a0, a1, (i + 1) / (float)n); Piece(Pol(p, r0), Pol(q, r0), Pol(q, r1), Pol(p, r1)); } }
        void Strip(Vector2 a, Vector2 c, float w) { var d = (c - a).Normalized(); var o = new Vector2(-d.Y, d.X) * w / 2; Piece(a - o, c - o, c + o, a + o); }
        Arc(0, 360, 133, 163);
        for (int t = 0; t < 3; t++)
        {
            float a = t * 120; var u = Pol(a, 1); var v = new Vector2(u.Y, -u.X);
            Vector2 L(float r, float side) => u * r + v * side;
            Arc(a + 20, a + 100, 232, 247);
            // the tab
            Strip(L(261, -78), L(261, 78), 15); foreach (int s in new[] { -1, 1 }) Strip(L(222, s * 84), L(267, s * 73), 15);
            // the arrow
            Piece(L(188, -10), L(188, 10), L(74, 10), L(74, -10)); Piece(L(75, -33), L(75, 33), L(10, 0));
        }
        b.Root.AddChild(new MeshInstance3D { Name = "Emblem", Mesh = st.Commit(), MaterialOverride = Paint(0.5f, 0.51f, 0.54f) });
        for (int t = 0; t < 12; t++)
        {
            var p = Pol(t * 30 + 15, 150); var q = Pol(t * 30 + 15, 281); b.Bar(P(p, th + 0.02f), P(q, th + 0.02f), 0.012f, Paint(0.3f, 0.31f, 0.34f));
        }
    }

    // ---------------------------------------------------------------- hallways

    static void Skirting(B b, Material m, float h = 0.14f)
    {
        foreach (int s in new[] { -1, 1 }) b.Box(s * (b.W - 0.012f), h / 2, (b.Z0 + b.Z1) / 2, 0.02f, h, b.Z1 - b.Z0 - 0.01f, m);
        foreach (int s in new[] { -1, 1 }) foreach (var z in b.Spec.Shape == RoomShape.Room1 ? new[] { b.Z1 - 0.012f } : new[] { b.Z0 + 0.012f, b.Z1 - 0.012f })
            b.Box(s * (b.W + DoorW / 2) / 2, h / 2, z, b.W - DoorW / 2 - 0.12f, h, 0.02f, m);
    }

    /// <summary>Observation windows both sides, dark cells a metre deep behind them.</summary>
    static void LczGlass(B b, System.Random rng)
    {
        var frame = Paint(0.35f, 0.37f, 0.4f); var cell = Paint(0.5f, 0.55f, 0.56f); var steel = Paint(0.6f, 0.62f, 0.65f);
        Skirting(b, frame);
        int no = 1;
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float z in new[] { -4.4f, 0f, 4.4f })
            {
                float x0 = s * (b.W + 0.2f), x1 = s * (b.W + 1.3f), xm = (x0 + x1) / 2;
                b.Box(xm, 0.94f, z, 1.1f, 0.05f, 3.2f, cell); b.Box(xm, 2.6f, z, 1.1f, 0.05f, 3.2f, cell); b.Box(x1, 1.77f, z, 0.05f, 1.7f, 3.2f, cell);
                foreach (int e in new[] { -1, 1 }) b.Box(xm, 1.77f, z + e * 1.6f, 1.1f, 1.7f, 0.05f, cell);
                // mullions, sill
                foreach (float e in new[] { -1.55f, 0f, 1.55f }) b.Box(s * (b.W - 0.02f), 1.75f, z + e, 0.07f, 1.62f, 0.08f, frame);
                foreach (float y in new[] { 0.97f, 2.53f }) b.Box(s * (b.W - 0.02f), y, z, 0.09f, 0.08f, 3.16f, frame);
                // what is kept there: a bench of glassware, a dead plant, an empty stand
                int kind = rng.Next(3);
                if (kind == 0) for (int k = 0; k < 5; k++) b.K.Cylinder(new Vector3(xm + s * 0.1f, 1.08f, z - 1.1f + k * 0.5f), 0.07f + 0.02f * (k % 3), 0.24f, Paint(0.3f, 0.5f + 0.1f * (k % 2), 0.45f), false);
                else if (kind == 1) { b.K.Cylinder(new Vector3(xm, 1.1f, z), 0.2f, 0.28f, Paint(0.5f, 0.3f, 0.2f), false); for (int k = 0; k < 7; k++) b.Bar(new Vector3(xm, 1.2f, z), new Vector3(xm + 0.3f * Mathf.Cos(k * 0.9f), 1.6f + 0.1f * (k % 3), z + 0.42f * Mathf.Sin(k * 0.9f)), 0.012f, Paint(0.28f, 0.3f, 0.14f)); }
                else { b.Box(xm, 1.13f, z, 0.5f, 0.32f, 0.5f, steel); b.Box(xm, 1.31f, z, 0.6f, 0.04f, 0.6f, frame); }
                b.Glowing(new Vector3(s * (b.W + 0.75f), 2.4f, z), new Color(0.65f, 0.95f, 0.9f), 0.35f, 2.6f);
                b.K.Plate($"OBSERVATION {no++}", new Vector3(s * (b.W - 0.006f), 0.78f, z), -s * 90, 0.8f, AnnexPlates.Style.White);
            }
        }
        var line = AnnexKit.Flat(new Color(0.18f, 0.36f, 0.34f));
        foreach (int s in new[] { -1, 1 }) b.Box(s * 1.35f, 0.003f, 0, 0.1f, 0.004f, 15.2f, line);
        foreach (float z in new[] { -5f, 0f, 5f }) b.Lamp(0, z, 0.7f, 7);
    }

    /// <summary>A widened corridor: benches between pilasters on one side, a trolley, lockers and a notice board on the other.</summary>
    static void LczBay(B b)
    {
        var grey = Paint(0.55f, 0.57f, 0.6f); var dado = Paint(0.35f, 0.47f, 0.46f); var seat = Paint(0.2f, 0.34f, 0.4f); var dark = Paint(0.2f, 0.21f, 0.23f);
        Skirting(b, dark);
        foreach (int s in new[] { -1, 1 })
        {
            b.Box(s * (b.W - 0.017f), 1.15f, 0, 0.03f, 0.16f, 15.5f, dado);
            foreach (float z in new[] { -5.2f, -1.75f, 1.75f, 5.2f })
            {
                b.Box(s * (b.W - 0.17f), b.Hgt / 2, z, 0.34f, b.Hgt - 0.01f, 0.5f, grey, true);
                b.Box(s * (b.W - 0.17f), 0.6f, z, 0.37f, 1.2f, 0.53f, dado);
            }
        }
        foreach (float z in new[] { -3.5f, 0f, 3.5f })
        {
            // a row of three seats
            b.Box(-b.W + 0.3f, 0.2f, z, 0.06f, 0.4f, 1.9f, dark);
            for (int k = -1; k <= 1; k++) { b.Box(-b.W + 0.36f, 0.45f, z + k * 0.66f, 0.5f, 0.06f, 0.56f, seat); b.K.Box(new Vector3(-b.W + 0.12f, 0.78f, z + k * 0.66f), new Vector3(0.05f, 0.5f, 0.56f), seat, 1f, false); }
            b.K.Collider(new Vector3(-b.W + 0.34f, 0.24f, z), new Vector3(0.6f, 0.48f, 2.0f));   // up to the seats: things lie on them
        }
        for (int k = 0; k < 4; k++)
        {
            float z = -4.5f + k * 0.62f;
            b.Box(b.W - 0.27f, 0.95f, z, 0.5f, 1.9f, 0.6f, Paint(0.42f, 0.52f, 0.54f), true);
            b.Box(b.W - 0.523f, 0.95f, z + 0.2f, 0.012f, 0.14f, 0.03f, dark); for (int v = 0; v < 3; v++) b.Box(b.W - 0.522f, 1.55f + v * 0.07f, z, 0.01f, 0.02f, 0.34f, dark);
        }
        // the notice board
        b.Box(b.W - 0.03f, 1.7f, 0, 0.05f, 1.1f, 2.3f, Paint(0.32f, 0.24f, 0.16f)); b.Box(b.W - 0.058f, 1.7f, 0, 0.012f, 0.98f, 2.18f, Tex("wood.jpg", 0.9f, 0.7f, 0.5f));
        for (int k = 0; k < 7; k++) b.Box(b.W - 0.066f, 1.52f + 0.36f * (k % 2), -0.9f + k * 0.3f, 0.004f, 0.28f, 0.2f, AnnexKit.Flat(k % 3 == 0 ? new Color(0.75f, 0.72f, 0.5f) : new Color(0.72f, 0.72f, 0.7f)));
        // a trolley
        foreach (float y in new[] { 0.35f, 0.85f }) b.Box(b.W - 0.5f, y, 3.5f, 0.55f, 0.03f, 1.1f, grey);
        foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) b.Bar(new Vector3(b.W - 0.5f + e * 0.25f, 0.02f, 3.5f + f * 0.52f), new Vector3(b.W - 0.5f + e * 0.25f, 0.95f, 3.5f + f * 0.52f), 0.015f, dark);
        b.Box(b.W - 0.5f, 0.96f, 3.3f, 0.3f, 0.18f, 0.4f, Tex("wood.jpg", 0.62f, 0.47f, 0.3f)); b.K.Collider(new Vector3(b.W - 0.5f, 0.433f, 3.5f), new Vector3(0.56f, 0.866f, 1.12f));
        foreach (float z in new[] { -4.6f, 0f, 4.6f }) b.Lamp(0, z, 0.85f, 8.5f);
    }

    /// <summary>A raised walkway of plate between two runs of pipes behind rails, steam-stained, red lamps down among them.</summary>
    static void HczTrench(B b)
    {
        var deck = Tex("metal3.jpg", 0.85f, 0.85f, 0.88f); var rail = Paint(0.72f, 0.58f, 0.12f); var pipe = Tex("Pipes_NoRust2.jpg", 0.75f, 0.75f, 0.75f); var dark = Paint(0.18f, 0.18f, 0.2f); var rust = Tex("dirtymetal.jpg");
        var red = Paint(0.5f, 0.13f, 0.1f);
        b.Box(0, 0.006f, 0, 3.1f, 0.012f, 15.56f, deck);
        foreach (int s in new[] { -1, 1 })
        {
            b.Rail(s * 1.6f, -6.9f, s * 1.6f, 6.9f, 0, rail);
            foreach (int e in new[] { -1, 1 }) b.Rail(s * 1.6f, e * 6.9f, s * b.W, e * 6.9f, 0, rail);
            b.Box(s * 3.05f, 0.008f, 0, 2.7f, 0.016f, 13.7f, dark);
            // the pipes, on cradles
            foreach (var (x, y, r, m) in new[] { (2.15f, 0.42f, 0.24f, (Material)pipe), (2.8f, 0.5f, 0.32f, rust), (3.45f, 0.36f, 0.17f, red), (3.95f, 0.6f, 0.28f, pipe), (3.1f, 1.05f, 0.13f, pipe) })
            {
                b.Bar(new Vector3(s * x, y, -6.7f), new Vector3(s * x, y, 6.7f), r, m);
                foreach (float z in new[] { -4.4f, -0.2f, 4.1f }) b.K.Cylinder(new Vector3(s * x, y, z), r + 0.035f, 0.1f, dark, false).RotationDegrees = new Vector3(90, 0, 0);
                foreach (int e in new[] { -1, 1 }) b.Bar(new Vector3(s * x, y, e * 6.7f), new Vector3(s * x, 0, e * 6.7f), r, m);
            }
            foreach (float z in new[] { -5.6f, -2.2f, 1.9f, 5.4f }) { b.Box(s * 3.05f, 0.08f, z, 2.3f, 0.14f, 0.12f, dark); foreach (float x in new[] { 1.95f, 4.25f }) b.Box(s * x, 0.65f, z, 0.08f, 1.3f, 0.08f, dark); b.Box(s * 3.1f, 1.3f, z, 2.22f, 0.07f, 0.07f, dark); }
            // a valve wheel
            for (int k = 0; k < 12; k++) { float a0 = k * Mathf.Tau / 12, a1 = (k + 1) * Mathf.Tau / 12; b.Bar(new Vector3(s * 2.8f + Mathf.Cos(a0) * 0.24f, 1.0f, 2.9f + Mathf.Sin(a0) * 0.24f), new Vector3(s * 2.8f + Mathf.Cos(a1) * 0.24f, 1.0f, 2.9f + Mathf.Sin(a1) * 0.24f), 0.022f, red); }
            b.Bar(new Vector3(s * 2.8f, 0.7f, 2.9f), new Vector3(s * 2.8f, 1.02f, 2.9f), 0.03f, dark); b.Bar(new Vector3(s * 2.8f - 0.24f, 1.0f, 2.9f), new Vector3(s * 2.8f + 0.24f, 1.0f, 2.9f), 0.018f, red);
            foreach (float z in new[] { -3.2f, 3.3f }) { b.K.Sphere(new Vector3(s * (b.W - 0.1f), 1.5f, z), 0.09f, AnnexKit.Flat(new Color(1f, 0.2f, 0.1f), true, 1.8f)); b.Glowing(new Vector3(s * (b.W - 0.4f), 1.5f, z), new Color(1f, 0.25f, 0.12f), 0.7f, 4.5f); }
            b.Bar(new Vector3(s * 4.1f, b.Hgt - 0.35f, -7.75f), new Vector3(s * 4.1f, b.Hgt - 0.35f, 7.75f), 0.2f, pipe);
        }
        foreach (float z in new[] { -4.8f, 0f, 4.8f }) b.Lamp(0, z, 1.0f, 8.5f);
    }

    static void Ribs(B b, float[] at, Material m, Material trim, float d = 0.42f, float wide = 0.5f, float strip = 0.5f)
    {
        foreach (float z in at)
        {
            foreach (int s in new[] { -1, 1 })
            {
                b.Box(s * (b.W - d / 2), (b.Hgt - 0.01f) / 2, z, d, b.Hgt - 0.01f, wide, m, true);
                b.Box(s * (b.W - d - 0.02f), 1.3f, z, 0.05f, 2.6f, wide * strip, trim);
                // the haunch up to the beam
                b.Bar(new Vector3(s * (b.W - d), b.Hgt - 1.0f, z), new Vector3(s * (b.W - d - 0.75f), b.Hgt - 0.3f, z), 0.09f, m);
            }
            b.Box(0, b.Hgt - 0.17f, z, 2 * (b.W - d) - 0.01f, 0.32f, wide * 0.8f, m);
        }
    }

    static void HczRibs(B b)
    {
        var steel = Tex("dirtymetal.jpg"); var trim = Paint(0.65f, 0.52f, 0.1f); var dark = Paint(0.2f, 0.2f, 0.22f); var pipe = Tex("Pipes_NoRust2.jpg", 0.7f, 0.7f, 0.7f);
        Ribs(b, new[] { -5.85f, -1.95f, 1.95f, 5.85f }, steel, trim);
        foreach (int s in new[] { -1, 1 })
        {
            foreach (var (y, r) in new[] { (0.35f, 0.13f), (0.68f, 0.09f), (2.75f, 0.1f) }) b.Bar(new Vector3(s * (b.W - 0.17f), y, -7.75f), new Vector3(s * (b.W - 0.17f), y, 7.75f), r, pipe);
            b.Box(s * (b.W - 0.1f), 1.55f, s * 3.9f, 0.2f, 1.0f, 0.75f, dark); b.Box(s * (b.W - 0.206f), 1.75f, s * 3.9f, 0.012f, 0.2f, 0.4f, Glow(0.25f, 0.8f, 0.35f, 0.7f));
            b.K.Plate("HIGH VOLTAGE", new Vector3(s * (b.W - 0.21f), 1.35f, s * 3.9f), -s * 90, 0.55f, AnnexPlates.Style.Hazard);
        }
        b.Box(0, 0.006f, 0, 1.5f, 0.012f, 15.5f, Tex("metal3.jpg", 0.8f, 0.8f, 0.82f));
        foreach (float z in new[] { -3.9f, 0f, 3.9f }) b.Lamp(0, z, 1.6f, 9);
    }

    static readonly Color ShzRed = new(1f, 0.16f, 0.1f);

    static void ShzFrames(B b)
    {
        var iron = Tex("dirtymetal.jpg", 0.72f, 0.72f, 0.76f); var strip = Glow(1f, 0.15f, 0.08f, 1.6f); var dark = Paint(0.14f, 0.14f, 0.16f);
        var at = new[] { -6.6f, -3.3f, 0f, 3.3f, 6.6f };
        Ribs(b, at, iron, strip, 0.75f, 0.9f, 0.1f);
        foreach (float z in new[] { -4.95f, -1.65f, 1.65f, 4.95f })
        {
            foreach (int s in new[] { -1, 1 })
            {
                b.Box(s * (b.W - 0.04f), 1.5f, z, 0.08f, 1.9f, 1.7f, dark); foreach (float y in new[] { 0.75f, 2.25f }) foreach (int e in new[] { -1, 1 }) b.K.Sphere(new Vector3(s * (b.W - 0.09f), y, z + e * 0.7f), 0.05f, iron);
                b.Glowing(new Vector3(s * (b.W - 0.9f), 1.4f, z), ShzRed, 0.35f, 3f);
            }
            b.Lamp(0, z, 0.85f, 6.5f, new Color(0.95f, 0.97f, 1f));
        }
        var yel = AnnexKit.Flat(new Color(0.75f, 0.6f, 0.07f));
        foreach (int s in new[] { -1, 1 }) for (float z = -7.2f; z < 7.3f; z += 0.8f) b.Box(s * 1.45f, 0.003f, z, 0.34f, 0.004f, 0.16f, yel, false, 1f, s * 35);
    }

    static void ShzCable(B b, System.Random rng)
    {
        var rack = Paint(0.13f, 0.13f, 0.15f); var iron = Tex("metal_darker.jpg"); var steel = Paint(0.35f, 0.36f, 0.4f);
        foreach (int s in new[] { -1, 1 })
        {
            // server and breaker racks, gaps between
            foreach (float z in new[] { -6f, -4.9f, -3.8f, -1.1f, 0f, 1.1f, 3.8f, 4.9f, 6f })
            {
                b.Box(s * (b.W - 0.55f), 1.15f, z, 1.05f, 2.3f, 1.0f, rack, true);
                for (int k = 0; k < 7; k++)
                {
                    float y = 0.35f + k * 0.27f;
                    b.Box(s * (b.W - 1.083f), y, z, 0.014f, 0.21f, 0.86f, iron);
                    int leds = rng.Next(1, 4);
                    for (int l = 0; l < leds; l++) b.Box(s * (b.W - 1.094f), y, z - 0.33f + l * 0.09f, 0.01f, 0.03f, 0.03f, Glow(1f, rng.Next(4) == 0 ? 0.65f : 0.12f, 0.06f, 1.4f));
                }
            }
            // the tray over them and what runs in it
            b.Box(s * (b.W - 0.9f), 2.85f, 0, 0.9f, 0.03f, 15.5f, steel); foreach (float e in new[] { -0.45f, 0.45f }) b.Box(s * (b.W - 0.9f) + e, 2.91f, 0, 0.02f, 0.14f, 15.5f, steel);
            for (int k = 0; k < 6; k++) b.Bar(new Vector3(s * (b.W - 1.22f + k * 0.13f), 2.91f, -7.75f), new Vector3(s * (b.W - 1.22f + k * 0.13f), 2.91f, 7.75f), 0.045f, k == 2 ? Paint(0.5f, 0.1f, 0.08f) : rack);
            for (float z = -6.6f; z <= 6.7f; z += 3.3f) b.Bar(new Vector3(s * (b.W - 0.9f), 2.86f, z), new Vector3(s * (b.W - 0.9f), b.Hgt, z), 0.02f, steel);
            foreach (float z in new[] { -2.45f, 2.45f }) b.Glowing(new Vector3(s * (b.W - 0.7f), 1.6f, z), ShzRed, 0.7f, 4.2f);
        }
        foreach (float z in new[] { -4.6f, 0f, 4.6f }) b.Lamp(0, z, 1.0f, 8, new Color(0.9f, 0.95f, 1f));
    }

    static void Picture(B b, float x, float y, float z, float yaw, float w, float h, Color c)
    {
        var g = new Node3D { Position = new Vector3(x, y, z), RotationDegrees = new Vector3(0, yaw, 0) }; b.Root.AddChild(g);
        b.K.Box(new Vector3(0, 0, 0.02f), new Vector3(w + 0.12f, h + 0.12f, 0.035f), Tex("wood.jpg", 0.5f, 0.38f, 0.28f), 1f, false, g);
        b.K.Box(new Vector3(0, 0, 0.041f), new Vector3(w, h, 0.006f), AnnexKit.Flat(new Color(0.78f, 0.76f, 0.7f)), 1f, false, g);
        // a plain landscape: sky, far hills, a field
        b.K.Box(new Vector3(0, h * 0.12f, 0.049f), new Vector3(w - 0.14f, h * 0.55f, 0.004f), AnnexKit.Flat(c), 1f, false, g);
        b.K.Box(new Vector3(-w * 0.12f, -h * 0.08f, 0.056f), new Vector3(w * 0.55f, h * 0.16f, 0.004f), AnnexKit.Flat(c.Darkened(0.35f)), 1f, false, g);
        b.K.Box(new Vector3(0, -h * 0.24f, 0.063f), new Vector3(w - 0.14f, h * 0.2f, 0.004f), AnnexKit.Flat(new Color(0.3f, 0.36f, 0.2f)), 1f, false, g);
    }

    static void EzGallery(B b)
    {
        var wood = Tex("wood.jpg", 0.55f, 0.4f, 0.3f); var brass = Paint(0.72f, 0.58f, 0.3f); var carpet = Tex("cloth.jpg", 0.35f, 0.12f, 0.1f);
        Skirting(b, wood, 0.18f);
        b.Box(0, 0.006f, 0, 1.9f, 0.012f, 15.4f, carpet); foreach (int s in new[] { -1, 1 }) b.Box(s * 0.98f, 0.007f, 0, 0.05f, 0.014f, 15.4f, brass);
        foreach (int s in new[] { -1, 1 })
        {
            foreach (float z in new[] { -6.4f, -3.2f, 0f, 3.2f, 6.4f })
            {
                b.Box(s * (b.W - 0.14f), (b.Hgt - 0.01f) / 2, z, 0.28f, b.Hgt - 0.01f, 0.6f, wood, true);
                foreach (float y in new[] { 0.12f, b.Hgt - 0.14f }) b.Box(s * (b.W - 0.16f), y, z, 0.34f, 0.22f, 0.68f, wood);
                b.Box(s * (b.W - 0.31f), 2.15f, z, 0.07f, 0.26f, 0.12f, Glow(1f, 0.85f, 0.6f, 1.1f));
            }
            int k = 0;
            foreach (float z in new[] { -4.8f, -1.6f, 1.6f, 4.8f }) Picture(b, s * (b.W - 0.004f), 1.75f, z, -s * 90, 1.3f, 0.85f, new[] { new Color(0.5f, 0.6f, 0.72f), new Color(0.7f, 0.55f, 0.4f), new Color(0.4f, 0.5f, 0.55f), new Color(0.62f, 0.62f, 0.68f) }[(k++ + (s + 1)) % 4]);
        }
        foreach (float z in new[] { -4.8f, 0f, 4.8f }) b.Lamp(0, z, 0.75f, 7.5f, new Color(1f, 0.9f, 0.75f));
    }

    static void Planter(B b, float x, float z, float len, bool alongZ)
    {
        var tub = Paint(0.55f, 0.53f, 0.5f); var soil = Paint(0.16f, 0.11f, 0.08f); var leaf = Paint(0.2f, 0.42f, 0.16f); var leaf2 = Paint(0.32f, 0.55f, 0.24f);
        b.Box(x, 0.3f, z, alongZ ? 0.6f : len, 0.6f, alongZ ? len : 0.6f, tub, true); b.Box(x, 0.602f, z, alongZ ? 0.5f : len - 0.1f, 0.01f, alongZ ? len - 0.1f : 0.5f, soil);
        var rng = new System.Random((int)(x * 100 + z * 10 + len));
        // arching leaves, tapering to a point
        foreach (var (mat, n) in new[] { (leaf, (int)(len * 26)), (leaf2, (int)(len * 18)) })
        {
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
            for (int k = 0; k < n; k++)
            {
                float t = ((float)rng.NextDouble() - 0.5f) * (len - 0.4f), o = ((float)rng.NextDouble() - 0.5f) * 0.2f, a = (float)rng.NextDouble() * Mathf.Tau;
                float hgt = 0.3f + (float)rng.NextDouble() * 0.45f, reach = 0.12f + (float)rng.NextDouble() * 0.2f, wide = 0.035f + (float)rng.NextDouble() * 0.03f;
                var foot = new Vector3(x + (alongZ ? o : t), 0.6f, z + (alongZ ? t : o)); var outw = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var side = new Vector3(-outw.Z, 0, outw.X);
                Vector3 C(float f) => foot + outw * reach * f * f + Vector3.Up * hgt * (1.35f * f - 0.35f * f * f * f);
                float Wd(float f) => wide * Mathf.Sin(Mathf.Pi * Mathf.Min(0.98f, 0.18f + 0.82f * f));
                for (int i = 0; i < 5; i++)
                {
                    float f0 = i / 5f, f1 = (i + 1) / 5f; Vector3 p0 = C(f0), p1 = C(f1), nn = ((p1 - p0).Cross(side)).Normalized(); if (nn.Y < 0) nn = -nn;
                    foreach (var q in new[] { p0 - side * Wd(f0), p0 + side * Wd(f0), p1 + side * Wd(f1), p0 - side * Wd(f0), p1 + side * Wd(f1), p1 - side * Wd(f1) }) { st.SetNormal(nn); st.SetUV(new Vector2(q.X + q.Z, q.Y)); st.AddVertex(q); }
                }
            }
            b.Root.AddChild(new MeshInstance3D { Name = "Leaves", Mesh = st.Commit(), MaterialOverride = mat });
        }
    }

    static void EzWait(B b)
    {
        var dark = Paint(0.2f, 0.2f, 0.22f); var seat = Paint(0.5f, 0.27f, 0.12f); var wood = Tex("wood.jpg", 0.6f, 0.45f, 0.33f);
        Skirting(b, wood, 0.16f);
        foreach (int s in new[] { -1, 1 })
            foreach (float z in new[] { -4.1f, 0.2f, 4.5f })
            {
                if (s > 0 && z > 4) continue;
                b.Box(s * (b.W - 0.45f), 0.22f, z, 0.6f, 0.1f, 2.4f, dark);
                b.Box(s * (b.W - 0.45f), 0.38f, z, 0.72f, 0.2f, 2.5f, seat); b.Box(s * (b.W - 0.13f), 0.72f, z, 0.2f, 0.6f, 2.48f, seat);
                for (int k = 0; k < 2; k++) b.Box(s * (b.W - 0.45f), 0.39f, z - 0.42f + k * 0.84f, 0.73f, 0.21f, 0.015f, dark);
                b.K.Collider(new Vector3(s * (b.W - 0.4f), 0.24f, z), new Vector3(0.8f, 0.48f, 2.5f)); b.K.Collider(new Vector3(s * (b.W - 0.13f), 0.75f, z), new Vector3(0.22f, 0.54f, 2.48f));
                Picture(b, s * (b.W - 0.004f), 1.85f, z, -s * 90, 1.1f, 0.7f, new Color(0.45f + 0.05f * z, 0.55f, 0.65f));
            }
        Planter(b, -b.W + 0.45f, -1.95f, 1.2f, true); Planter(b, b.W - 0.45f, -1.95f, 1.2f, true); Planter(b, -b.W + 0.45f, 2.35f, 1.2f, true); Planter(b, b.W - 0.45f, 2.35f, 1.2f, true);
        b.Put("vending", b.W - 0.5f, 4.6f, -90);
        b.Box(0, 0.005f, 0, 2.4f, 0.01f, 13f, Tex("cloth.jpg", 0.2f, 0.22f, 0.28f));
        foreach (float z in new[] { -4.6f, 0f, 4.6f }) b.Lamp(0, z, 0.8f, 8.5f);
    }

    // ---------------------------------------------------------------- living quarters

    static readonly Color Warm = new(1f, 0.86f, 0.66f);
    static StandardMaterial3D Green => Paint(0.22f, 0.4f, 0.26f);
    static StandardMaterial3D Walnut => Tex("wood.jpg", 0.55f, 0.4f, 0.3f);

    static void Runner(B b, float half = 0.95f)
    {
        b.Box(0, 0.006f, 0, 2 * half, 0.012f, 15.3f, Tex("cloth.jpg", 0.2f, 0.32f, 0.22f));
        foreach (int s in new[] { -1, 1 }) b.Box(s * (half - 0.09f), 0.008f, 0, 0.04f, 0.016f, 15.2f, Tex("cloth.jpg", 0.75f, 0.68f, 0.45f));
    }

    // plain furniture, each facing its own +z

    /// <summary>A two- or three-seat sofa (or an armchair, one seat): cushions with soft edges, wooden feet.</summary>
    static void Seat(B b, float x, float z, float yaw, int seats, StandardMaterial3D cloth, StandardMaterial3D cushion)
    {
        var g = new Node3D { Position = new Vector3(x, 0, z), RotationDegrees = new Vector3(0, yaw, 0) }; b.Root.AddChild(g);
        float w = seats * 0.62f, all = w + 0.36f;
        void P(float px, float py, float pz, float sx, float sy, float sz, Material m, float r = 0.05f, float tilt = 0) =>
            g.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.RoundBox(new Vector3(sx, sy, sz), r, 4, 1f), MaterialOverride = m, Position = new Vector3(px, py, pz), RotationDegrees = new Vector3(tilt, 0, 0) });
        P(0, 0.24f, 0, all - 0.04f, 0.22f, 0.8f, cloth);                    // the base
        P(0, 0.6f, -0.33f, all - 0.04f, 0.62f, 0.18f, cloth, 0.06f, -7);    // the back
        foreach (int s in new[] { -1, 1 }) P(s * (w / 2 + 0.09f), 0.4f, 0.01f, 0.17f, 0.5f, 0.84f, cloth, 0.06f);
        for (int i = 0; i < seats; i++)
        {
            float cx = (i - (seats - 1) / 2f) * 0.62f;
            P(cx, 0.42f, 0.06f, 0.6f, 0.16f, 0.66f, cushion); P(cx, 0.68f, -0.2f, 0.58f, 0.4f, 0.15f, cushion, 0.05f, -11);
        }
        foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) b.K.Box(new Vector3(e * (all / 2 - 0.1f), 0.065f, f * 0.32f), new Vector3(0.06f, 0.13f, 0.06f), Walnut, 1f, false, g);
        b.K.Collider(new Vector3(x, 0.42f, z), new Vector3(all, 0.84f, 0.86f), yaw);
    }
    static void Sofa(B b, float x, float z, float yaw) => Seat(b, x, z, yaw, 3, Tex("cloth.jpg", 0.42f, 0.33f, 0.24f), Tex("cloth.jpg", 0.52f, 0.42f, 0.31f));
    static void Armchair(B b, float x, float z, float yaw) => Seat(b, x, z, yaw, 1, Tex("cloth.jpg", 0.24f, 0.36f, 0.28f), Tex("cloth.jpg", 0.3f, 0.45f, 0.35f));

    static void CoffeeTable(B b, float x, float z, float yaw)
    {
        var g = new Node3D { Position = new Vector3(x, 0, z), RotationDegrees = new Vector3(0, yaw, 0) }; b.Root.AddChild(g); var top = Tex("wood.jpg", 0.75f, 0.58f, 0.42f);
        void P(float px, float py, float pz, float sx, float sy, float sz, Material m, float r = 0) => b.K.Box(new Vector3(px, py, pz), new Vector3(sx, sy, sz), m, 1f, false, g, r);
        P(0, 0.42f, 0, 1.0f, 0.04f, 0.55f, top); P(0, 0.16f, 0, 0.88f, 0.025f, 0.43f, Walnut);
        foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) P(e * 0.45f, 0.2f, f * 0.22f, 0.05f, 0.4f, 0.05f, Walnut);
        // a magazine or two, a mug
        P(-0.2f, 0.444f, 0.04f, 0.21f, 0.008f, 0.28f, Paint(0.5f, 0.2f, 0.16f), 14); P(-0.18f, 0.452f, 0.03f, 0.2f, 0.008f, 0.27f, Paint(0.7f, 0.68f, 0.6f), -8);
        b.K.Cylinder(new Vector3(0.28f, 0.485f, -0.08f), 0.038f, 0.09f, Paint(0.75f, 0.75f, 0.72f), false, g);
        b.K.Collider(new Vector3(x, 0.22f, z), new Vector3(1.0f, 0.44f, 0.55f), yaw);
    }

    /// <summary>A television with nothing on but snow.</summary>
    static void Television(B b, float x, float z, float yaw, float y)
    {
        var g = new Node3D { Position = new Vector3(x, y, z), RotationDegrees = new Vector3(0, yaw, 0) }; b.Root.AddChild(g); var shell = Paint(0.13f, 0.13f, 0.14f);
        void P(float px, float py, float pz, float sx, float sy, float sz, Material m) => b.K.Box(new Vector3(px, py, pz), new Vector3(sx, sy, sz), m, 1f, false, g);
        P(0, 0.3f, 0, 0.78f, 0.56f, 0.3f, shell); P(0, 0.29f, -0.2f, 0.52f, 0.38f, 0.12f, shell); P(0, 0.015f, 0, 0.5f, 0.03f, 0.26f, shell);
        P(0, 0.33f, 0.153f, 0.7f, 0.44f, 0.008f, Paint(0.06f, 0.06f, 0.07f)); P(0.3f, 0.065f, 0.154f, 0.03f, 0.03f, 0.01f, Glow(0.9f, 0.15f, 0.1f, 1.2f));
        g.AddChild(new MeshInstance3D { Name = "Screen", Mesh = new QuadMesh { Size = new Vector2(0.62f, 0.38f) }, MaterialOverride = AnnexModels.StaticMat(), Position = new Vector3(0, 0.33f, 0.163f) });
        var lit = new Vector3(0, 0, 0.7f).Rotated(Vector3.Up, Mathf.DegToRad(yaw)); b.Glowing(new Vector3(x + lit.X, y + 0.35f, z + lit.Z), new Color(0.65f, 0.75f, 1f), 0.5f, 3.5f);
    }

    static void Sconce(B b, int s, float z)
    {
        b.Box(s * (b.W - 0.04f), 1.95f, z, 0.07f, 0.2f, 0.1f, Paint(0.7f, 0.58f, 0.3f)); b.Box(s * (b.W - 0.13f), 2.05f, z, 0.13f, 0.18f, 0.17f, Glow(1f, 0.82f, 0.55f, 1.2f));
        b.Glowing(new Vector3(s * (b.W - 0.4f), 2.1f, z), Warm, 0.35f, 3.4f);
    }

    static void LqzHall(B b)
    {
        // narrower than its cell: the private rooms are behind the partitions
        const float x = 2.3f; var wall = Tex("officewall.jpg"); var leaf = Tex("wood.jpg", 0.62f, 0.46f, 0.34f); var frame = Walnut;
        foreach (int s in new[] { -1, 1 })
        {
            b.K.Box(new Vector3(s * (x + (b.W - x) / 2), b.Hgt / 2, 0), new Vector3(b.W - x - 0.01f, b.Hgt - 0.01f, 15.56f), wall, 2f, true, aligned: true);
            b.Box(s * (x - 0.01f), 0.08f, 0, 0.02f, 0.16f, 15.5f, frame);
        }
        float w = b.W; b.W = x;
        int no = 101;
        foreach (float z in new[] { -5.6f, -1.9f, 1.9f, 5.6f }) foreach (int s in new[] { -1, 1 }) b.DeadDoor(s * (x - 0.021f), z, -s * 90, $"ROOM {no++}", leaf, frame);
        foreach (float z in new[] { -3.75f, 0f, 3.75f }) foreach (int s in new[] { -1, 1 }) Sconce(b, s, z);
        Runner(b); foreach (float z in new[] { -4f, 4f }) b.Lamp(0, z, 0.96f, 7, Warm);
        b.W = w;
    }

    static void LqzHall2(B b)
    {
        Skirting(b, Walnut, 0.16f); Runner(b);
        var wall = Tex("officewall.jpg");
        foreach (int s in new[] { -1, 1 })
        {
            // piers make four alcoves a side
            foreach (float z in new[] { -7.1f, -3.5f, 0f, 3.5f, 7.1f }) b.K.Box(new Vector3(s * (b.W - 0.9f), b.Hgt / 2, z), new Vector3(1.79f, b.Hgt - 0.01f, 0.45f), wall, 2f, true, aligned: true);
            if (s < 0) b.Put("bookcase", -b.W + 0.25f, -5.3f, 90); else Sofa(b, b.W - 0.55f, -5.3f, -90);
            Armchair(b, s * (b.W - 0.65f), -1.2f, -s * 90); CoffeeTable(b, s * (b.W - 0.6f), -2.55f, 0);
            Planter(b, s * (b.W - 0.45f), 1.75f, 1.8f, true);
            if (s < 0) Sofa(b, -b.W + 0.55f, 5.3f, 90); else b.Put("bookcase", b.W - 0.25f, 5.3f, -90);
            foreach (float z in new[] { -3.5f, 0f, 3.5f }) { b.Box(s * (b.W - 1.84f), 2.0f, z, 0.1f, 0.2f, 0.16f, Glow(1f, 0.82f, 0.55f, 1.2f)); b.Glowing(new Vector3(s * (b.W - 2.1f), 2.0f, z), Warm, 0.3f, 3.2f); }
            Picture(b, s * (b.W - 0.004f), 1.95f, -1.75f, -s * 90, 0.9f, 0.6f, new Color(0.5f, 0.62f, 0.55f));
        }
        foreach (float z in new[] { -5.2f, 0f, 5.2f }) b.Lamp(0, z, 1.12f, 8, Warm);
    }

    static void Bed(B b, float x, float z, int s, Color blanket, float y = 0.5f, bool legs = true)
    {
        // head against the side wall s
        var wood = Walnut; float cx = x;
        b.Box(cx, y - 0.14f, z, 2.05f, 0.1f, 0.98f, wood); b.Box(cx, y, z, 1.98f, 0.18f, 0.92f, Paint(0.82f, 0.82f, 0.78f));
        b.Box(cx - s * 0.32f, y + 0.055f, z, 1.36f, 0.12f, 0.97f, Tex("cloth.jpg", blanket.R, blanket.G, blanket.B)); b.Box(cx + s * 0.42f, y + 0.1f, z, 0.14f, 0.045f, 0.96f, Paint(0.88f, 0.88f, 0.84f));
        b.Box(cx + s * 0.75f, y + 0.13f, z, 0.36f, 0.11f, 0.62f, Paint(0.9f, 0.9f, 0.87f));
        if (legs) foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) b.Box(cx + e * 0.96f, (y - 0.1f) / 2, z + f * 0.44f, 0.07f, y - 0.1f, 0.07f, wood);
    }

    static void Night(B b, float x, float z, int s)
    {
        b.Box(x, 0.3f, z, 0.5f, 0.6f, 0.5f, Walnut, true); foreach (float y in new[] { 0.17f, 0.44f }) { b.Box(x - s * 0.253f, y, z, 0.012f, 0.22f, 0.42f, Tex("wood.jpg", 0.7f, 0.52f, 0.4f)); b.Box(x - s * 0.268f, y, z, 0.02f, 0.025f, 0.1f, Paint(0.7f, 0.58f, 0.3f)); }
    }

    static void Dorm(B b, System.Random rng)
    {
        Skirting(b, Walnut, 0.16f); Runner(b, 1.0f); b.Title("DORMITORY");
        var frame = Paint(0.3f, 0.34f, 0.33f); var lockers = Paint(0.32f, 0.44f, 0.36f); var dark = Paint(0.15f, 0.16f, 0.17f);
        Color[] cs = { new(0.25f, 0.4f, 0.3f), new(0.3f, 0.34f, 0.5f), new(0.5f, 0.4f, 0.28f), new(0.36f, 0.36f, 0.38f) };
        foreach (int s in new[] { -1, 1 })
            foreach (float z in new[] { -6.6f, -2.6f, 1.4f, 5.4f })
            {
                float x = s * (b.W - 1.05f);
                Bed(b, x, z, s, cs[rng.Next(4)], 0.45f, false); Bed(b, x, z, s, cs[rng.Next(4)], 1.6f, false);
                foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) b.Box(x + e * 1.03f, 1.0f, z + f * 0.5f, 0.06f, 2.0f, 0.06f, frame);
                foreach (int f in new[] { -1, 1 }) b.Bar(new Vector3(x - 1.0f, 1.86f, z + f * 0.5f), new Vector3(x + 1.0f, 1.86f, z + f * 0.5f), 0.018f, frame);
                for (int k = 0; k < 5; k++) b.Bar(new Vector3(x - s * 1.06f, 0.3f + k * 0.32f, z - 0.2f), new Vector3(x - s * 1.06f, 0.3f + k * 0.32f, z + 0.3f), 0.016f, frame);
                b.K.Collider(new Vector3(x, 0.95f, z), new Vector3(2.12f, 1.9f, 1.05f));
                Night(b, s * (b.W - 0.9f), z + 2f, s);
                b.Box(s * (b.W - 0.28f), 0.95f, z + 1.15f, 0.52f, 1.9f, 0.6f, lockers, true); b.Box(s * (b.W - 0.547f), 1.0f, z + 1.35f, 0.014f, 0.14f, 0.03f, dark);
            }
        foreach (float z in new[] { -4.6f, 0f, 4.6f }) b.Lamp(0, z, 1.04f, 8, Warm);
    }

    static void Chair(B b, float x, float z, float yaw)
    {
        var g = new Node3D { Position = new Vector3(x, 0, z), RotationDegrees = new Vector3(0, yaw, 0) }; b.Root.AddChild(g); var m = Tex("wood.jpg", 0.7f, 0.52f, 0.38f);
        void P(float px, float py, float pz, float sx, float sy, float sz, Material mm) => b.K.Box(new Vector3(px, py, pz), new Vector3(sx, sy, sz), mm, 1f, false, g);
        P(0, 0.45f, 0, 0.44f, 0.04f, 0.44f, m); foreach (int e in new[] { -1, 1 }) { P(e * 0.19f, 0.215f, 0.19f, 0.04f, 0.43f, 0.04f, m); P(e * 0.19f, 0.47f, -0.206f, 0.04f, 0.94f, 0.04f, m); }
        P(0, 0.86f, -0.2f, 0.34f, 0.14f, 0.025f, m); P(0, 0.66f, -0.2f, 0.34f, 0.06f, 0.025f, m); P(0, 0.48f, 0, 0.38f, 0.03f, 0.38f, Green);
        b.K.Collider(new Vector3(x, 0.45f, z), new Vector3(0.42f, 0.9f, 0.42f));
    }

    static void Table(B b, float x, float z, float sx, float sz, float y = 0.76f)
    {
        var m = Tex("wood.jpg", 0.75f, 0.58f, 0.42f); b.Box(x, y - 0.02f, z, sx, 0.045f, sz, m); b.Box(x, y - 0.09f, z, sx - 0.16f, 0.08f, sz - 0.16f, Walnut);
        foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) b.Box(x + e * (sx / 2 - 0.08f), (y - 0.05f) / 2, z + f * (sz / 2 - 0.08f), 0.07f, y - 0.05f, 0.07f, Walnut);
        b.K.Collider(new Vector3(x, y / 2, z), new Vector3(sx, y, sz));
    }

    static void Canteen(B b, System.Random rng)
    {
        Skirting(b, Walnut, 0.16f); b.Title("DINING ROOM");
        var unit = Paint(0.36f, 0.5f, 0.4f); var top = Paint(0.75f, 0.74f, 0.7f); var steel = Paint(0.62f, 0.64f, 0.67f); var dark = Paint(0.1f, 0.1f, 0.11f); float x = -b.W + 0.4f;
        // the kitchen down the -x wall: units, a sink, a cooker, wall cupboards, a tall fridge
        b.Box(x, 0.46f, -0.8f, 0.74f, 0.92f, 8.4f, unit, true); b.Box(x + 0.01f, 0.94f, -0.8f, 0.8f, 0.045f, 8.44f, top);
        for (int k = 0; k < 12; k++) { float z = -4.65f + k * 0.7f; if (k is 7 or 8) continue; b.Box(x + 0.376f, 0.48f, z, 0.014f, 0.74f, 0.64f, Paint(0.42f, 0.57f, 0.46f)); b.Box(x + 0.392f, 0.74f, z, 0.02f, 0.02f, 0.18f, steel); }
        for (int k = 0; k < 9; k++) { float z = -4.3f + k * 0.8f; if (k is 6 or 7) continue; b.Box(-b.W + 0.18f, 1.95f, z, 0.35f, 0.75f, 0.77f, unit); b.Box(-b.W + 0.362f, 1.95f, z, 0.014f, 0.68f, 0.7f, Paint(0.42f, 0.57f, 0.46f)); b.Box(-b.W + 0.378f, 1.68f, z + 0.24f, 0.02f, 0.12f, 0.02f, steel); }
        b.Box(x + 0.38f, 0.48f, 0.6f, 0.03f, 0.8f, 1.3f, steel); b.Box(x + 0.4f, 0.42f, 0.6f, 0.012f, 0.4f, 1.0f, dark);
        foreach (int e in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) b.K.Cylinder(new Vector3(x + e * 0.17f, 0.972f, 0.6f + f * 0.3f), 0.13f, 0.02f, dark, false);
        b.Box(-b.W + 0.3f, 1.85f, 0.6f, 0.55f, 0.25f, 1.3f, steel); b.Box(-b.W + 0.2f, 2.6f, 0.6f, 0.34f, 1.2f, 0.4f, steel);
        b.K.Cylinder(new Vector3(x - 0.17f, 1.07f, 0.3f), 0.13f, 0.18f, steel, false);
        b.Box(x + 0.03f, 0.966f, -3.3f, 0.5f, 0.012f, 0.9f, steel); b.Box(x + 0.03f, 0.974f, -3.3f, 0.38f, 0.006f, 0.75f, dark); b.Bar(new Vector3(x - 0.27f, 0.96f, -3.3f), new Vector3(x - 0.27f, 1.25f, -3.3f), 0.018f, steel); b.Bar(new Vector3(x - 0.27f, 1.25f, -3.3f), new Vector3(x - 0.05f, 1.22f, -3.3f), 0.015f, steel);
        b.Box(-b.W + 0.42f, 0.95f, 4.1f, 0.8f, 1.9f, 0.85f, Paint(0.8f, 0.8f, 0.78f), true); b.Box(-b.W + 0.83f, 1.2f, 4.1f, 0.012f, 0.015f, 0.83f, dark); foreach (float y in new[] { 0.95f, 1.45f }) b.Box(-b.W + 0.84f, y, 3.78f, 0.03f, 0.3f, 0.03f, steel);
        // tables on the other side
        foreach (float z in new[] { -4.6f, 0f, 4.6f })
        {
            Table(b, b.W - 1.6f, z, 1.6f, 1.0f, 0.78f);
            foreach (int e in new[] { -1, 1 }) foreach (float o in new[] { -0.4f, 0.4f }) Chair(b, b.W - 1.6f + o, z + e * 0.8f, e > 0 ? 180 : 0);
            for (int k = 0; k < 3; k++) if (rng.Next(3) > 0) b.K.Cylinder(new Vector3(b.W - 2.1f + k * 0.5f, 0.79f, z + 0.25f * (k % 2 == 0 ? 1 : -1)), 0.12f, 0.018f, Paint(0.85f, 0.85f, 0.82f), false);
            Picture(b, b.W - 0.004f, 1.8f, z, -90, 1.0f, 0.65f, new Color(0.65f, 0.5f, 0.35f));
        }
        foreach (float z in new[] { -4.6f, 0f, 4.6f }) b.Lamp(0.3f, z, 1.36f, 8.5f, Warm);
    }

    static void Lounge(B b)
    {
        Skirting(b, Walnut, 0.16f); b.Title("LOUNGE");
        var cloth = Tex("cloth.jpg", 0.2f, 0.34f, 0.24f);
        // round the television
        b.Put("rug126", -b.W + 2.0f, -4.2f, 90, 0.004f, false);
        Sofa(b, -b.W + 0.6f, -4.2f, 90); Armchair(b, -b.W + 1.2f, -6.6f, 25); CoffeeTable(b, -b.W + 1.95f, -4.2f, 90);
        b.Put("floorlamp126", -b.W + 0.45f, -2.4f); b.Glowing(new Vector3(-b.W + 0.7f, 1.6f, -2.5f), Warm, 0.6f, 4.5f);
        b.Box(b.W - 0.35f, 0.3f, -4.2f, 0.55f, 0.6f, 1.9f, Walnut, true); Television(b, b.W - 0.38f, -4.2f, -90, 0.6f);
        foreach (float z in new[] { -6.9f, -1.9f }) b.Put("bookcase", b.W - 0.25f, z, -90);
        // the pool table's corner
        var baize = Tex("cloth.jpg", 0.1f, 0.42f, 0.2f); float px = b.W - 1.75f, pz = 3.6f;
        b.Box(px, 0.72f, pz, 1.3f, 0.2f, 2.5f, Walnut); b.Box(px, 0.826f, pz, 1.12f, 0.012f, 2.32f, baize);
        foreach (int e in new[] { -1, 1 }) { b.Box(px + e * 0.61f, 0.85f, pz, 0.09f, 0.07f, 2.5f, Walnut); b.Box(px, 0.85f, pz + e * 1.21f, 1.13f, 0.07f, 0.09f, Walnut); foreach (int f in new[] { -1, 1 }) b.Box(px + e * 0.5f, 0.31f, pz + f * 1.05f, 0.14f, 0.62f, 0.14f, Walnut); }
        Color[] balls = { new(0.9f, 0.88f, 0.8f), new(0.75f, 0.15f, 0.1f), new(0.85f, 0.65f, 0.1f), new(0.12f, 0.2f, 0.5f), new(0.1f, 0.1f, 0.1f), new(0.2f, 0.45f, 0.25f) };
        for (int k = 0; k < balls.Length; k++) b.K.Sphere(new Vector3(px - 0.35f + (k * 37 % 70) / 100f, 0.862f, pz - 0.9f + k * 0.33f), 0.029f, Paint(balls[k].R, balls[k].G, balls[k].B));
        b.Bar(new Vector3(px - 0.3f, 0.875f, pz - 0.6f), new Vector3(px + 0.2f, 0.875f, pz + 0.75f), 0.011f, Tex("wood.jpg")); b.K.Collider(new Vector3(px, 0.45f, pz), new Vector3(1.32f, 0.9f, 2.52f));
        for (int k = 0; k < 4; k++) b.Bar(new Vector3(b.W - 0.06f, 0.5f, 5.9f + k * 0.12f), new Vector3(b.W - 0.06f, 1.95f, 5.9f + k * 0.12f), 0.012f, Tex("wood.jpg")); b.Box(b.W - 0.05f, 1.3f, 6.08f, 0.09f, 0.1f, 0.6f, Walnut);
        // a table for cards, a drinks machine
        Table(b, -b.W + 1.3f, 2.2f, 1.1f, 1.1f, 0.74f); Chair(b, -b.W + 1.3f, 1.35f, 0); Chair(b, -b.W + 1.3f, 3.05f, 180); Chair(b, -b.W + 0.5f, 2.2f, 90);
        for (int k = 0; k < 5; k++) b.Box(-b.W + 1.05f + k * 0.12f, 0.746f, 2.15f + 0.09f * (k % 2), 0.065f, 0.004f, 0.09f, AnnexKit.Flat(k % 2 == 0 ? new Color(0.8f, 0.8f, 0.76f) : new Color(0.5f, 0.12f, 0.1f)), false, 1f, k * 25);
        b.Put("vending", -b.W + 0.5f, 5.6f, 90); Planter(b, -b.W + 0.45f, 0.1f, 1.3f, true);
        Picture(b, -b.W + 0.004f, 1.9f, 2.2f, 90, 1.2f, 0.75f, new Color(0.5f, 0.6f, 0.7f));
        foreach (float z in new[] { -4.4f, 0f, 4.2f }) b.Lamp(0, z, 1.04f, 8, Warm);
    }

    static void Wash(B b)
    {
        b.Title("LAUNDRY"); var white = Paint(0.82f, 0.83f, 0.82f); var dark = Paint(0.12f, 0.13f, 0.14f); var steel = Paint(0.62f, 0.64f, 0.67f); var unit = Paint(0.36f, 0.5f, 0.4f);
        for (int k = 0; k < 6; k++)
        {
            float z = -6.4f + k * 0.95f, x = b.W - 0.42f;
            b.Box(x, 0.46f, z, 0.8f, 0.92f, 0.86f, white, true); b.Box(x, 1.39f, z, 0.8f, 0.92f, 0.86f, white, true);
            foreach (float y in new[] { 0.43f, 1.36f })
            {
                var ring = b.K.Cylinder(new Vector3(x - 0.41f, y, z), 0.27f, 0.05f, steel, false); ring.RotationDegrees = new Vector3(0, 0, 90); var gl = b.K.Cylinder(new Vector3(x - 0.42f, y, z), 0.2f, 0.05f, dark, false); gl.RotationDegrees = new Vector3(0, 0, 90);
                b.Box(x - 0.406f, y + 0.37f, z, 0.014f, 0.1f, 0.74f, steel); b.Box(x - 0.416f, y + 0.37f, z + 0.25f, 0.01f, 0.03f, 0.03f, Glow(0.3f, 0.9f, 0.4f, 1f));
            }
        }
        b.Box(b.W - 0.45f, 0.47f, 4.3f, 0.86f, 0.9f, 3.6f, unit, true); b.Box(b.W - 0.46f, 0.94f, 4.3f, 0.92f, 0.045f, 3.66f, Paint(0.75f, 0.74f, 0.7f));
        for (int k = 0; k < 4; k++) for (int j = 0; j <= k % 3; j++) b.Box(b.W - 0.4f, 1.0f + j * 0.075f, 3.0f + k * 0.5f, 0.4f, 0.07f, 0.34f, Paint(0.55f + 0.1f * (k % 3), 0.62f, 0.6f + 0.08f * j));
        // basins and mirrors, cubicles past them
        b.Box(-b.W + 0.3f, 0.82f, -4.6f, 0.58f, 0.1f, 4.4f, white); b.K.Collider(new Vector3(-b.W + 0.3f, 0.45f, -4.6f), new Vector3(0.58f, 0.9f, 4.4f)); b.Box(-b.W + 0.03f, 1.65f, -4.6f, 0.04f, 0.9f, 4.2f, Paint(0.62f, 0.72f, 0.75f));
        for (int k = 0; k < 4; k++) { float z = -6.2f + k * 1.07f; b.K.Cylinder(new Vector3(-b.W + 0.33f, 0.872f, z), 0.2f, 0.012f, steel, false); b.K.Cylinder(new Vector3(-b.W + 0.33f, 0.878f, z), 0.17f, 0.012f, dark, false); b.Bar(new Vector3(-b.W + 0.1f, 0.87f, z), new Vector3(-b.W + 0.1f, 1.05f, z), 0.02f, steel); b.Bar(new Vector3(-b.W + 0.1f, 1.05f, z), new Vector3(-b.W + 0.26f, 1.03f, z), 0.016f, steel); b.Bar(new Vector3(-b.W + 0.3f, 0.77f, z), new Vector3(-b.W + 0.3f, 0, z), 0.03f, steel); }
        for (int k = 0; k <= 4; k++) b.Box(-b.W + 0.8f, 1.15f, -1.4f + k * 1.15f, 1.56f, 1.95f, 0.05f, unit, true);
        for (int k = 0; k < 4; k++) { float z = -0.825f + k * 1.15f; b.Box(-b.W + 1.6f, 1.15f, z, 0.04f, 1.9f, 1.04f, Paint(0.42f, 0.57f, 0.46f), true); b.Box(-b.W + 1.63f, 1.1f, z + 0.4f, 0.03f, 0.05f, 0.09f, steel); b.K.Plate($"SHOWER {k + 1}", new Vector3(-b.W + 1.624f, 1.75f, z), 90, 0.4f, AnnexPlates.Style.White); }
        for (int k = 0; k < 2; k++) { b.Box(-b.W + 0.45f, 0.35f, 5.2f + k * 1.0f, 0.7f, 0.7f, 0.8f, Tex("cloth.jpg", 0.75f, 0.72f, 0.62f), true); }
        foreach (float z in new[] { -4.8f, 0f, 4.8f }) b.Lamp(0, z, 0.9f, 8.5f, new Color(0.95f, 1f, 0.97f));
    }

    static void Gym(B b)
    {
        Skirting(b, Walnut, 0.16f); b.Title("GYM"); var steel = Paint(0.55f, 0.57f, 0.6f); var dark = Paint(0.11f, 0.11f, 0.12f); var pad = Paint(0.16f, 0.3f, 0.2f);
        b.Box(b.W - 0.03f, 1.45f, -3.6f, 0.04f, 1.9f, 6.4f, Paint(0.62f, 0.72f, 0.75f));
        foreach (float z in new[] { -5.6f, -3.6f, -1.6f })
        {
            // a treadmill facing the mirror
            float x = b.W - 1.35f; b.Box(x, 0.11f, z, 1.8f, 0.2f, 0.78f, dark, true); b.Box(x - 0.05f, 0.216f, z, 1.5f, 0.012f, 0.5f, steel);
            foreach (int e in new[] { -1, 1 }) { b.Bar(new Vector3(x + 0.7f, 0.2f, z + e * 0.36f), new Vector3(x + 0.86f, 1.25f, z + e * 0.36f), 0.03f, steel); b.Bar(new Vector3(x + 0.84f, 1.1f, z + e * 0.36f), new Vector3(x + 0.25f, 0.98f, z + e * 0.36f), 0.022f, dark); }
            b.Box(x + 0.86f, 1.28f, z, 0.1f, 0.26f, 0.76f, dark); b.Box(x + 0.806f, 1.3f, z, 0.012f, 0.13f, 0.3f, Glow(0.2f, 0.7f, 0.35f, 0.8f)); b.K.Collider(new Vector3(x + 0.8f, 0.7f, z), new Vector3(0.25f, 1.4f, 0.78f));
        }
        foreach (float z in new[] { -5.4f, -2.4f })
        {
            // a weights bench, its bar racked
            float x = -b.W + 1.25f; b.Box(x, 0.45f, z, 1.3f, 0.09f, 0.32f, pad); foreach (float e in new[] { -0.5f, 0.5f }) b.Box(x + e, 0.2f, z, 0.07f, 0.4f, 0.3f, steel);
            foreach (int e in new[] { -1, 1 }) b.Box(x - 0.62f, 0.55f, z + e * 0.42f, 0.07f, 1.1f, 0.07f, steel); b.Bar(new Vector3(x - 0.62f, 1.12f, z - 0.95f), new Vector3(x - 0.62f, 1.12f, z + 0.95f), 0.016f, steel);
            foreach (int e in new[] { -1, 1 }) foreach (var (o, r) in new[] { (0.7f, 0.22f), (0.77f, 0.22f), (0.84f, 0.16f) }) b.K.Cylinder(new Vector3(x - 0.62f, 1.12f, z + e * o), r, 0.05f, dark, false).RotationDegrees = new Vector3(90, 0, 0);
            b.K.Collider(new Vector3(x - 0.1f, 0.6f, z), new Vector3(1.5f, 1.2f, 1.0f));
        }
        // the dumbbell rack, mats, a punch bag
        foreach (float y in new[] { 0.45f, 0.95f }) { b.Box(-b.W + 0.35f, y, 2.4f, 0.5f, 0.05f, 2.8f, steel); for (int k = 0; k < 7; k++) { float z = 1.3f + k * 0.37f, r = 0.05f + 0.008f * k; b.Bar(new Vector3(-b.W + 0.2f, y + 0.09f, z), new Vector3(-b.W + 0.5f, y + 0.09f, z), 0.016f, steel); foreach (float o in new[] { 0.19f, 0.51f }) b.K.Cylinder(new Vector3(-b.W + o, y + 0.09f, z), r, 0.09f, dark, false).RotationDegrees = new Vector3(0, 0, 90); } }
        foreach (float z in new[] { 1.05f, 3.75f }) b.Box(-b.W + 0.35f, 0.5f, z, 0.46f, 1.0f, 0.06f, steel); b.K.Collider(new Vector3(-b.W + 0.35f, 0.55f, 2.4f), new Vector3(0.55f, 1.1f, 2.9f));
        b.Box(b.W - 1.7f, 0.02f, 3.4f, 2.4f, 0.035f, 3.4f, Tex("cloth.jpg", 0.2f, 0.4f, 0.28f));
        b.K.Cylinder(new Vector3(b.W - 1.7f, 1.35f, 3.4f), 0.19f, 1.2f, Paint(0.35f, 0.14f, 0.1f)); b.Bar(new Vector3(b.W - 1.7f, 1.95f, 3.4f), new Vector3(b.W - 1.7f, b.Hgt, 3.4f), 0.015f, steel);
        b.Box(-b.W + 0.35f, 0.24f, 5.7f, 0.5f, 0.48f, 1.6f, Walnut, true);
        foreach (float z in new[] { -4.6f, 0f, 4.6f }) b.Lamp(0, z, 0.9f, 8.5f);
    }

    /// <summary>A room of somebody's own. The larger sort has a study corner, the only desks in the zone.</summary>
    static void Bedroom(B b, bool suite)
    {
        Skirting(b, Walnut, 0.16f); b.Box(0, 0.08f, b.Z0 + 0.012f, 2 * b.W, 0.16f, 0.02f, Walnut);
        b.K.Plate(suite ? "SENIOR STAFF - PRIVATE" : "PRIVATE ROOM", new Vector3(0, DoorH + 0.36f, b.Z1 - 0.006f), 180, 1.5f, AnnexPlates.Style.White);
        // the bed, its head to the far wall
        var wood = Walnut; float x = -3.1f, z = b.Z0 + 1.15f, w = suite ? 1.6f : 1.1f; var blanket = suite ? Tex("cloth.jpg", 0.4f, 0.16f, 0.14f) : Tex("cloth.jpg", 0.24f, 0.4f, 0.3f);
        b.Box(x, 0.28f, z, w + 0.1f, 0.2f, 2.15f, wood); b.Box(x, 0.47f, z, w, 0.2f, 2.05f, Paint(0.84f, 0.84f, 0.8f)); b.Box(x, 0.53f, z + 0.33f, w + 0.05f, 0.14f, 1.42f, blanket); b.Box(x, 0.612f, z - 0.36f, w + 0.03f, 0.03f, 0.2f, Paint(0.9f, 0.9f, 0.86f));
        b.Box(x, 0.65f, b.Z0 + 0.05f, w + 0.16f, 1.3f, 0.09f, wood); foreach (float o in suite ? new[] { -0.4f, 0.4f } : new[] { 0f }) b.Box(x + o, 0.63f, b.Z0 + 0.38f, 0.62f, 0.13f, 0.38f, Paint(0.9f, 0.9f, 0.87f));
        b.K.Collider(new Vector3(x, 0.35f, z), new Vector3(w + 0.1f, 0.7f, 2.2f));
        b.Box(-1.75f, 0.3f, b.Z0 + 0.32f, 0.5f, 0.6f, 0.5f, wood, true); foreach (float y in new[] { 0.17f, 0.44f }) b.Box(-1.75f, y, b.Z0 + 0.577f, 0.42f, 0.22f, 0.012f, Tex("wood.jpg", 0.7f, 0.52f, 0.4f));
        b.K.Cylinder(new Vector3(-1.62f, 0.7f, b.Z0 + 0.22f), 0.05f, 0.2f, Paint(0.7f, 0.58f, 0.3f), false); b.K.Cylinder(new Vector3(-1.62f, 0.9f, b.Z0 + 0.22f), 0.13f, 0.2f, Glow(1f, 0.82f, 0.55f, 1.1f), false); b.Glowing(new Vector3(-1.6f, 1.15f, b.Z0 + 0.6f), Warm, 0.6f, 4.5f);
        // the wardrobe and a chest of drawers
        b.Box(b.W - 0.33f, 1.05f, b.Z0 + 1.0f, 0.62f, 2.1f, 1.5f, wood, true); foreach (int e in new[] { -1, 1 }) { b.Box(b.W - 0.647f, 1.08f, b.Z0 + 1.0f + e * 0.365f, 0.016f, 1.9f, 0.7f, Tex("wood.jpg", 0.7f, 0.52f, 0.4f)); b.Box(b.W - 0.665f, 1.1f, b.Z0 + 1.0f + e * 0.07f, 0.02f, 0.16f, 0.02f, Paint(0.7f, 0.58f, 0.3f)); }
        b.Put("rug126", -0.6f, 0.4f, 0, 0.004f, false);
        // a table under a picture (the suite: a desk with its lamp and papers)
        Table(b, b.W - 0.75f, 1.2f, 1.0f, 1.7f, 0.78f); Chair(b, b.W - 1.55f, 1.2f, 90);
        Picture(b, b.W - 0.004f, 1.75f, 1.2f, -90, 1.0f, 0.65f, new Color(0.5f, 0.6f, 0.72f));
        if (suite)
        {
            for (int k = 0; k < 4; k++) b.Box(b.W - 0.75f + 0.12f * (k % 2), 0.786f + k * 0.004f, 0.75f + k * 0.07f, 0.21f, 0.003f, 0.29f, AnnexKit.Flat(new Color(0.76f, 0.75f, 0.7f)), false, 1f, 90 + k * 9);
            b.K.Cylinder(new Vector3(b.W - 0.4f, 0.8f, 1.8f), 0.08f, 0.02f, Paint(0.2f, 0.3f, 0.22f), false); b.Bar(new Vector3(b.W - 0.4f, 0.8f, 1.8f), new Vector3(b.W - 0.4f, 1.12f, 1.8f), 0.012f, Paint(0.7f, 0.58f, 0.3f)); b.Box(b.W - 0.45f, 1.15f, 1.8f, 0.14f, 0.09f, 0.28f, Glow(0.25f, 0.75f, 0.4f, 0.8f)); b.Glowing(new Vector3(b.W - 0.7f, 1.2f, 1.7f), Warm, 0.4f, 3f);
            b.Put("bookcase", b.W - 0.25f, 3.6f, -90); b.Put("bookcase", b.W - 0.25f, 5.0f, -90);
            Sofa(b, -b.W + 0.6f, 3.4f, 90); CoffeeTable(b, -b.W + 1.85f, 3.4f, 90);
        }
        else
        {
            Armchair(b, -b.W + 0.7f, 2.2f, 90); b.Put("bookcase", b.W - 0.25f, 3.9f, -90); Night(b, -b.W + 0.35f, 3.6f, -1);
            for (int k = 0; k < 3; k++) { b.Box(-b.W + 0.03f, 1.75f, 5.2f + k * 0.3f, 0.04f, 0.05f, 0.05f, Paint(0.7f, 0.58f, 0.3f)); } b.Box(-b.W + 0.12f, 1.3f, 5.5f, 0.12f, 0.95f, 0.45f, Paint(0.8f, 0.8f, 0.8f));
        }
        Picture(b, -b.W + 0.004f, 1.85f, 0.6f, 90, 0.8f, 0.55f, new Color(0.65f, 0.5f, 0.4f));
        b.Lamp(0, -0.8f, 0.96f, 7.5f, Warm); b.Lamp(0, 4.6f, 0.88f, 7, Warm);
    }

    /// <summary>Where the zone's corridors meet: seats, tables and greenery in the corners, the ways through clear.</summary>
    static void Commons(B b)
    {
        Skirting4(b); var rug = Tex("cloth.jpg", 0.2f, 0.32f, 0.22f);
        b.Box(0, 0.006f, 0, 1.9f, 0.012f, 15.3f, rug); foreach (int s in new[] { -1, 1 }) b.Box(s * 4.35f, 0.006f, 0, 6.6f, 0.012f, 1.9f, rug);
        foreach (int s in new[] { -1, 1 })
        {
            b.Box(s * 2.6f, b.Hgt / 2, 2.6f, 0.5f, b.Hgt - 0.01f, 0.5f, Walnut, true); b.Box(s * 2.6f, b.Hgt / 2, -2.6f, 0.5f, b.Hgt - 0.01f, 0.5f, Walnut, true);
            foreach (int e in new[] { -1, 1 }) { b.Box(s * 2.32f, 2.05f, e * 2.6f, 0.08f, 0.24f, 0.16f, Glow(1f, 0.82f, 0.55f, 1.1f)); b.Glowing(new Vector3(s * 2.0f, 2.05f, e * 2.6f), Warm, 0.35f, 3.5f); }
        }
        // a sitting corner, a reading corner, two dining ones
        Sofa(b, -7.2f, 5f, 90); Armchair(b, -4.4f, 6.9f, 180); CoffeeTable(b, -5.7f, 5f, 90); Planter(b, -7.4f, 7.1f, 0.6f, true);
        b.Put("bookcase", 7.5f, 4.2f, -90); b.Put("bookcase", 7.5f, 5.6f, -90); Armchair(b, 5.2f, 6.9f, 180); Armchair(b, 5.2f, 3.2f, 0); CoffeeTable(b, 5.2f, 5f, 0);
        foreach (int s in new[] { -1, 1 })
        {
            Table(b, s * 5f, -4.8f, 1.7f, 1.0f, 0.76f); foreach (float o in new[] { -0.45f, 0.45f }) { Chair(b, s * 5f + o, -3.95f, 180); Chair(b, s * 5f + o, -5.65f, 0); }
            Planter(b, s * 7.4f, -4.8f, 3.2f, true); Picture(b, s * 5f, 1.85f, -7.796f, 0, 1.4f, 0.85f, new Color(0.5f, 0.6f, 0.7f));
        }
        if (b.Spec.Shape == RoomShape.Room3) { b.Box(0, 0.42f, -7.35f, 2.4f, 0.84f, 0.7f, Walnut, true); Television(b, 0, -7.4f, 0, 0.84f); }
        b.K.Plate("COMMON ROOM", new Vector3(0, DoorH + 0.36f, 7.794f), 180, 1.7f, AnnexPlates.Style.White);
        foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) b.Lamp(s * 4.4f, e * 4.4f, 1.5f, 10, Warm);
        b.Lamp(0, 0, 0.96f, 7, Warm);
    }

    static void Skirting4(B b)
    {
        foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 })
        { b.Box(s * (b.W - 0.012f), 0.08f, e * (7.8f + 0.87f) / 2, 0.02f, 0.16f, 6.9f, Walnut); if (e > 0 || b.Spec.Shape == RoomShape.Room4) b.Box(e == 0 ? 0 : s * (7.8f + 0.87f) / 2, 0.08f, e * (b.Z1 - 0.012f), 6.9f, 0.16f, 0.02f, Walnut); }
        if (b.Spec.Shape == RoomShape.Room3) b.Box(0, 0.08f, b.Z0 + 0.012f, 15.56f, 0.16f, 0.02f, Walnut);
    }
}

/// <summary>The fan over a dark crossroads (HallRooms.FanRoom): turns slowly for ever, and rumbles while somebody is near.</summary>
public partial class SlowFan : Node3D
{
    /// <summary>Radians a second: a turn in about 16 s.</summary>
    const float Speed = 0.4f;
    AudioStreamPlayer3D? _hum;

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: hall rooms)");
        if (!IsVisibleInTree()) { if (_hum is { Playing: true }) _hum.Stop(); return; }   // the streamer has the room away
        RotateY(Speed * (float)delta);
        if (GetViewport()?.GetCamera3D() is not { } cam) return;
        bool near = cam.GlobalPosition.DistanceSquaredTo(GlobalPosition) < 20 * 20;
        if (!near) { if (_hum is { Playing: true }) _hum.Stop(); return; }
        if (_hum == null)
        {
            if (Sfx.Get(AnnexMesh.AssetPath("fan_slow.wav"))?.Duplicate() is not AudioStreamWav wav) { SetProcess(false); return; }
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward; wav.LoopEnd = (int)(wav.GetLength() * wav.MixRate);
            _hum = new AudioStreamPlayer3D { Stream = wav, MaxDistance = 20, UnitSize = 3f, VolumeDb = -4 };
            AddChild(_hum);
        }
        if (!_hum.Playing) _hum.Play();
    }
}
