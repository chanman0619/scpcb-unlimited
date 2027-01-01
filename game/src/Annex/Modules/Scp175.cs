using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.Sim.Items;
using ScpcbD.Sim.Map;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-175 "Treasure Map" (gscshoyru). User-approved card 2026-12-22: simple maps. A torn yellow sheet that, near something hidden, turns
/// into the map to it, drawn as whoever hid it would have. One hidden thing in each section of the site, behind a hairline in
/// the floor or a wall, or under a plant in the offices: other places every game, and none of them opens without the sheet. The hand hints at what's there: a guard's tidy plan, a janitor's scrawl on a bag,
/// a researcher's graph paper, a child's crayons. The coloured sheet that hurts to look at is left out.
/// </summary>
public sealed class Scp175 : AnnexModule
{
    public override string Number => "175";
    public override string Title => "Treasure Map";
    public override string Zone => "LCZ";
    public override string ObjectClass => "Safe";
    public override float Width => 6.2f;
    public override float Depth => 6.4f;
    public override int EntranceKey => 2;   // the article gives none; Safe class default, Level 2

    public const string Temp = "map175"; const float H = 2.8f; static bool Log => Array.IndexOf(CmdArgs.All, "--annexlog") >= 0; static Scp175? _me; float _t;
    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.02f, -0.25f, 4.95f), new Vector3(0, 0.815f, 5.92f));
    public override float? PhotoFov => 34;
    public static void RegisterItems() => ItemTemplates.Register("SCP-175", Temp, "annexgen:map175", "annexgen:icon:map175", "", 1f / Units.BlitzToMeters).Snd(0);

    public override void Build()
    {
        _me = this; float hw = Width / 2; Shell(AnnexKit.Mat("tilefloor.jpg", new Color(0.8f, 0.8f, 0.78f)), AnnexKit.Mat("whitewall.jpg", new Color(0.8f, 0.82f, 0.78f)), AnnexKit.Mat("ceiling.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.12f, 1.9f), new Color(1f, 0.96f, 0.86f), 1.3f, 5.5f); Kit.Light(new Vector3(0, H - 0.12f, 4.7f), new Color(1f, 0.96f, 0.86f), 1.3f, 5.5f);
        Model("safe175", new Vector3(0, 0, Depth - 0.36f), 0); Kit.Collider(new Vector3(0, 0.406f, Depth - 0.36f), new Vector3(0.7f, 0.813f, 0.6f)); foreach (int s in new[] { -1, 1 }) Kit.Collider(new Vector3(s * 0.31f, 1f, Depth - 0.36f), new Vector3(0.08f, 0.4f, 0.6f)); Kit.Collider(new Vector3(0, 1.16f, Depth - 0.36f), new Vector3(0.7f, 0.08f, 0.6f)); var it = Item("SCP-175", Temp, new Vector3(0, 0.815f, Depth - 0.44f)); Turn(it, 0);
        Model("desk", new Vector3(hw - 0.55f, 0, 2.2f), 90, true); Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(hw - 1.4f, 0, 2.2f), -88, 1f, true); Turn(Doc("Document SCP-175", DocText, new Vector3(hw - 0.6f, 0.79f, 2.45f)), -84); Turn(Doc("Document 175-08", Buriers, new Vector3(hw - 0.62f, 0.79f, 1.92f)), -97);
        // the walls: photographs of what it has been
        for (int i = 0; i < 4; i++) { var f = WallMount(Model("frame175", new Vector3(-hw + 0.004f, 1.6f, 1.75f + i * 0.72f), -90), "175 frame " + i); if (f.FindChild("Face", true, false) is MeshInstance3D m) { var (tex, _) = Map175.Draw(Old(i), 40 + i, Root); m.MaterialOverride = new StandardMaterial3D { AlbedoTexture = tex, Roughness = 1, MetallicSpecular = 0.1f }; } int k = i; ClickBox(new Vector3(-hw + 0.03f, 1.6f, 1.75f + i * 0.72f), new Vector3(0.03f, 0.23f, 0.18f), 2.2f, () => Say(k switch { 0 => "\"Dr. K., graph paper, wooden box.\" He says it's his own handwriting. He never drew it.", 1 => "\"Dr. L.'s daughter, aged five. Two dolls and a horse.\" There's a sun in the corner. They were indoors.", 2 => "\"The night guard.\" It has a north arrow, and a border.", _ => "\"Found like this. We don't know who.\" There is a chip of something greasy stuck to it." }, 6)); }
        Model("shelf133", new Vector3(hw - 0.25f, 0, 4.4f), 90, true); Model("bin125", new Vector3(hw - 0.3f, 0, 3.35f), 0, true); WallMount(Kit.Plate("LOW MAINTENANCE STORAGE\nTWO GUARDS. IF ONE GOES FOR A WALK\nWITH A SPADE, REPORT IT.", new Vector3(1.75f, 1.65f, WallT + 0.014f), 0, 0.8f, AnnexPlates.Style.White), "175 guards");
    }
    static Map175.Plan Old(int i)
    {
        var p = new Map175.Plan { By = (Map175.Hand)(i switch { 0 => 2, 1 => 3, 2 => 0, _ => 1 }), Title = i switch { 0 => "Car park, north side", 1 => "MY TRESHUR", 2 => "SITE PERIMETER, WEST", _ => "same place" }, Clue = i switch { 0 => "0.5 m down", 1 => "DIG HEAR", 2 => "UNDER POST 14", _ => "" } };
        p.Rooms.AddRange(new[] { (new Vector2(0, 0), i == 1 ? "HOUSE" : "GATE"), (new Vector2(1, 0), ""), (new Vector2(1, 1), i == 1 ? "TREE" : "HUT"), (new Vector2(2, 1), ""), (new Vector2(2, 2), "") }); p.Ways.AddRange(new[] { (0, 1), (1, 2), (2, 3), (3, 4) }); p.X = new Vector2(2.3f, 1.8f - i * 0.2f); return p;
    }

    // ---------------------------------------------------------------- what's hidden, and where

    sealed class Stash { public int Region, Kind, By; public RoomInstance? Room; public Vector3 At; public float Yaw; public bool Open; public Node3D? N; public Texture2D? Tex; public bool Rare => Kind >= 3; }
    readonly List<Stash> _st = new(); bool _placed;
    /// <summary>What it looks like: a floor or wall one is the same hairline as the rare ones' (user 2026-12-28: "quite visible that it was a
    /// stash"; before: a chequer plate, a service panel); a plant is a plant.</summary>
    static int Form(Stash s) => s.Kind is 0 or 1 ? s.Kind + 3 : s.Kind;
    static readonly string[] KindModel = { "plate175", "panel175", "pot175", "seam175", "crack175" };
    static readonly (string n, string t)[][] Loot =
    {
        new[] { (Guns.MagName, Guns.Mag), (Guns.MagName, Guns.Mag), ("First Aid Kit", "firstaid") }, new[] { ("Level 3 Key Card", "key3"), ("9V Battery", "bat") }, new[] { ("SCP-500-01", "scp500"), ("Night Vision Goggles", "nvgoggles") }, new[] { ("9V Battery", "bat"), ("ReVision Eyedrops", "eyedrops"), ("Level 2 Key Card", "key2") },
    };
    // The rare ones (user 2026-12-28: "very rare loot spots that randomly spawn on any seeded run", "not too visible", "only openable if the
    // player has scp-175 on them", "high grade loot"): a hairline in a floor or low on a wall. Each zone rolls for its own.
    const float Rare = 0.02f;   // (of a zone: with twenty-odd zones, about one run in three has one)
     static readonly (string n, string t)[][] Best =
    {
        new[] { ("P90", Guns.P90), (Guns.MagName, Guns.Mag), (Guns.MagName, Guns.Mag), ("Heavy Ballistic Vest", "finevest"), ("Level 5 Key Card", "key5") },
        new[] { ("Key Card Omni", "key6"), ("SCP-500-01", "scp500"), ("Night Vision Goggles", "supernv") },
        new[] { ("S-NAV Navigator Ultimate", "nav"), ("Level 5 Key Card", "key5"), ("SCP-500-01", "scp500"), ("Small First Aid Kit", "finefirstaid") },
        new[] { ("Heavy Ballistic Vest", "finevest"), ("Night Vision Goggles", "supernv"), ("SCP-500-01", "scp500"), ("SCP-500-01", "scp500") },
    };
    static readonly bool Every = Array.IndexOf(CmdArgs.All, "--annex-caches") >= 0;
    static uint Mix(int seed, int salt) { uint h = (uint)seed * 2654435761u ^ (uint)salt * 0x9E3779B9u; h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; return h ^ h >> 15; }
    static bool Rolled(int seed, int region) => Mix(seed, region * 31 + 5) % 100000 < Rare * 100000;
    int Seed => (A.Facility.Layout?.Seed ?? "").Aggregate(1750, (h, c) => h * 31 + c) & 0x7fffffff;
    static bool Plain(RoomInstance r) { string n = r.Template.Name.ToLowerInvariant(); return !MapGenerator.IsAnnex(r.Template) && !TramHubSpecs.Is(r.Template.Name) && r.Extra.ContainsKey("gate") == false && !new[] { "checkpoint", "gate", "exit", "tunnel", "forest", "pocket", "dimension", "173", "106", "049", "008", "079", "860", "tesla", "elevator", "shaft", "860", "lockroom", "test", "sl", "096", "966", "939", "035", "914", "1499", "ccont" }.Any(n.Contains); }

    // a bit each tick (all at once it stopped the game just after a load); a save in the middle finishes it first
    IEnumerator<int>? _placing;
    void PlaceStep(bool all = false) { if (_placing == null) return; do { if (!_placing.MoveNext()) { _placing = null; return; } } while (all); }
    void Place() { _placed = true; _placing = PlaceSome().GetEnumerator(); }
    IEnumerable<int> PlaceSome()
    {
        var space = A.GetWorld3D().DirectSpaceState;
        if (!A.InGrid) { Put(new Stash { Region = -1, Kind = 0, By = 1, At = W(new Vector3(-2.1f, 0, 4.9f)), Yaw = RootYawDeg }); Put(new Stash { Region = -1, Kind = 3, By = 2, At = W(new Vector3(-1.95f, 0, 2.55f)), Yaw = RootYawDeg }); yield break; }
        WaypointGraph g; try { g = A.Facility.GetWaypointGraph(space); } catch { yield break; } var by = new Dictionary<RoomInstance, List<Waypoint>>(); foreach (var w in g.All) if (w.Room != null && w.Door == null && w.Approach == null) { if (!by.TryGetValue(w.Room, out var l)) by[w.Room] = l = new(); l.Add(w); }
        foreach (var reg in A.Facility.Layout.Regions)
        {
            yield return 0; space = A.GetWorld3D().DirectSpaceState; var rng = new Random(Seed ^ (reg.Id * 7919)); var rooms = A.Facility.Layout.Rooms.Where(r => r.GridX >= reg.X0 && r.GridX <= reg.X1 && r.GridY >= reg.Y0 && r.GridY <= reg.Y1 && by.ContainsKey(r) && Plain(r)).OrderBy(r => r.GridX * 100 + r.GridY).ToList(); for (int i = rooms.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (rooms[i], rooms[j]) = (rooms[j], rooms[i]); }
            int k0 = rng.Next(3), hand = rng.Next(20) is var q && q < 7 ? 0 : q < 13 ? 1 : q < 17 ? 2 : 3; Stash? s = null; foreach (var r in rooms.Take(24)) { foreach (var w in by[r].Take(6)) { for (int k = 0; k < 3 && s == null; k++) if ((k0 + k) % 3 != 2 || r.Zone == 3) s = Spot(space, w.G3, (k0 + k) % 3, rng); if (s != null) break; } if (s != null) { s.Room = r; break; } }
            if (s == null) { if (Log) GD.Print($"[175] nowhere in {reg.Label}"); continue; } s.Region = reg.Id; s.By = hand; Put(s); if (Log) GD.Print($"[175] {reg.Label}: {KindModel[Form(s)]} by {(Map175.Hand)hand} in {s.Room!.Template.Name} at {s.At:0.0}");
            if (!Every && !Rolled(Seed, reg.Id)) continue; yield return 0; rng = new Random((int)(Mix(Seed, reg.Id * 31 + 6) >> 1)); Stash? c = null; foreach (var r in rooms.Where(x => x != s.Room).Reverse().Take(24)) { foreach (var w in by[r].Take(8)) { int f = rng.Next(2); c = Spot(space, w.G3, f, rng) ?? Spot(space, w.G3, 1 - f, rng); if (c != null) break; } if (c != null) { c.Room = r; break; } }
            if (c == null) { if (Log) GD.Print($"[175] nowhere for a rare one in {reg.Label}"); continue; } c.Region = reg.Id; c.By = rng.Next(4); c.Kind += 3; Put(c); if (Log) GD.Print($"[175] RARE {reg.Label}: {KindModel[c.Kind]} in {c.Room!.Template.Name} at {c.At:0.0}");
        }
    }
    /// <summary>Somewhere near a waypoint that will take one: flat floor clear above, or a flat wall with nothing on it.</summary>
    Stash? Spot(PhysicsDirectSpaceState3D space, Vector3 w, int kind, Random rng)
    {
        float fl = AnnexWorld.Floor(A, w + Vector3.Up * 0.2f); int o = rng.Next(4); Godot.Collections.Dictionary Cast(Vector3 a, Vector3 b) => space.IntersectRay(Ray.Q(a, b, 1 | DoorNode.DoorLayer));
        bool Flat(Vector3 c, float r) { for (int i = 0; i < 9; i++) { var q = c + new Vector3((i % 3 - 1) * r, 0.5f, (i / 3 - 1) * r); var h = Cast(q, q + Vector3.Down * 0.9f); if (h.Count == 0 || Mathf.Abs(((Vector3)h["position"]).Y - fl) > 0.004f || ((Vector3)h["normal"]).Y < 0.99f) return false; if (Cast(q, q + Vector3.Up * 1.1f).Count > 0) return false; } return true; }
        for (int i = 0; i < 4; i++)
        {
            float a = (o + i) * Mathf.Pi / 2; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var c = new Vector3(w.X, fl, w.Z); if (kind == 0) { var at = c + d * 0.95f; if (Cast(c + Vector3.Up * 0.4f, at + d * 0.45f + Vector3.Up * 0.4f).Count > 0 || !Flat(at, 0.36f)) continue; return new Stash { Kind = 0, At = at with { Y = fl + 0.001f }, Yaw = Mathf.RadToDeg(a) }; }
            var hit = Cast(c + Vector3.Up * 0.45f, c + d * 3.6f + Vector3.Up * 0.45f); if (hit.Count == 0) continue; var p = (Vector3)hit["position"]; var n = (Vector3)hit["normal"]; if (n.Dot(-d) < 0.995f) continue; float far = (p - c).Dot(d); if (far < 0.75f) continue; var side = Vector3.Up.Cross(d); bool ok = true; float need = kind == 1 ? 0.36f : 0.45f;
            for (int j = 0; j < 12 && ok; j++) { var q = c + side * ((j % 4 - 1.5f) / 1.5f * need) + Vector3.Up * (0.12f + j / 4 * (kind == 1 ? 0.33f : 0.55f)); var h = Cast(q, q + d * (far + 0.3f)); ok = h.Count > 0 && Mathf.Abs(((Vector3)h["position"] - c).Dot(d) - far) < 0.004f && h["collider"].As<Node>() is not DoorNode; } if (!ok) continue;
            if (kind == 1) return new Stash { Kind = 1, At = (p + n * 0.005f) with { Y = fl + 0.42f }, Yaw = Mathf.RadToDeg(Mathf.Atan2(-n.X, -n.Z)) }; var pot = (p + n * 0.36f) with { Y = fl }; if (!Flat(pot, 0.2f)) continue; return new Stash { Kind = 2, At = pot with { Y = fl + 0.001f }, Yaw = rng.Next(360) };
        }
        return null;
    }
    void Put(Stash s)
    {
        var n = Sent(AnnexModels.Make(KindModel[Form(s)])!); A.AddChild(n); n.GlobalPosition = s.At; n.Rotation = new Vector3(0, Mathf.DegToRad(s.Yaw), 0); s.N = n; _st.Add(s);
        if (s.Kind == 2) { var b = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = new Vector3(0, 0.3f, 0) }; b.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.2f, Height = 0.6f } }); n.AddChild(b); }
        if (Form(s) >= 3) foreach (var p in new[] { "Open", "Lid" }) if (n.FindChild(p, true, false) is Node3D h) h.Visible = false; var c = A.AddClickable(this, n, 2f, () => Dig(s), () => !s.Open && Inv.Slots.Any(i => i?.Data.TempName == Temp)); c.Roams = true; c.Half = Form(s) switch { 3 => new Vector3(0.27f, 0.05f, 0.27f), 4 => new Vector3(0.27f, 0.27f, 0.06f), 0 => new Vector3(0.3f, 0.05f, 0.3f), 1 => new Vector3(0.29f, 0.22f, 0.06f), _ => new Vector3(0.24f, 0.5f, 0.24f) }; if (s.Open) Lid(s, false);
    }
    static void Lid(Stash s, bool slow)
    {
        if (s.N?.FindChild("Lid", true, false) is not Node3D l) return; if (Form(s) >= 3) { l.Visible = true; if (s.N.FindChild("Open", true, false) is Node3D o) o.Visible = true; if (s.N.FindChild("Shut", true, false) is Node3D q) q.Visible = false; } var (p, r) = Form(s) switch { 3 => (new Vector3(0.55f, 0.02f, 0.08f), new Vector3(0, 0.35f, 0)), 4 => (new Vector3(0.43f, -0.176f, -0.1f), new Vector3(-Mathf.Pi / 2 - 0.3f, 0, 0)), 0 => (new Vector3(0.52f, 0.021f, 0.14f), new Vector3(0, 0.3f, 0)), 1 => (new Vector3(0.1f, -0.2f, -0.13f), new Vector3(-0.28f, 0, 0.12f)), _ => (new Vector3(0.31f, 0.17f, -0.1f), new Vector3(0, 0, -1.42f)) };
        if (!slow) { l.Position = p; l.Rotation = r; return; } var tw = l.CreateTween(); tw.SetParallel(); tw.TweenProperty(l, "position", p, 0.7f).SetTrans(Tween.TransitionType.Sine); tw.TweenProperty(l, "rotation", r, 0.7f).SetTrans(Tween.TransitionType.Sine);
    }
    void Dig(Stash s)
    {
        if (s.Open) return; int k = Form(s); s.Open = true; Lid(s, true); Sfx.Play3D(s.N!, AnnexMesh.AssetPath(s.Kind == 2 ? "dig175.wav" : "plate175.wav"), 10); int i = 0; var loot = new List<(string n, string t)>(s.Rare ? Best[Mix(Seed, s.Region * 31 + 7) % Best.Length] : Loot[s.By]); if (!s.Rare && s.By == 2 && new Random(Seed ^ s.Region).Next(2) == 0) loot.RemoveAt(1);
        var f = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(s.Yaw), 0)); foreach (var (n, t) in loot) { var at = s.At + (k == 3 && t == "finevest" ? f * new Vector3(-0.62f, 0.1f, 0.05f) : k == 3 ? f * new Vector3(new[] { -0.12f, 0.13f, 0.13f, -0.13f, 0 }[i % 5], 0.09f + 0.03f * i, new[] { 0.02f, -0.13f, 0.13f, 0.15f, 0 }[i % 5]) : k == 4 ? f * new Vector3(-0.42f + i * 0.19f, -0.3f, -0.42f - i % 2 * 0.14f) : f * new Vector3(-0.2f + i * 0.2f, 0.1f, -0.36f)); var got = A.Facility.SpawnItem(n, t, at.X / K, at.Y / K, -at.Z / K); if (t == "nav") got.Data.State = 100; i++; }
        SayNear(s.N!, (s.Rare ? s.Kind : s.Kind + 5) switch { 3 => "You press where the cross is. A square of the floor drops a finger's width, and slides. Whoever hid this wasn't hiding batteries.", 4 => "You press where the cross is. A square of the wall comes away, as thick as a book. Whoever hid this wasn't hiding batteries.", 5 => "You press where the cross is. A square of the floor drops a finger's width, and slides. Somebody has left things between the joists.", 6 => "You press where the cross is. A square of the wall comes away. There are things behind it.", _ => "The plant comes out in one lump. It was only standing there. There are things under it." }, 6); if (Mine() is { } m) { Sfx.Play3D(m.p, AnnexMesh.AssetPath("rustle175.wav"), 4); using (Players.FocusOn(m.p)) Messages.Show(Messages.Text + (Near(m.p.GlobalPosition) != null ? " The map is already changing." : " The map goes blank."), Messages.Timer); }
    }
    static (PlayerController p, ItemNode it)? Mine() { foreach (var p in Players.All) if (p.Inv?.Slots.FirstOrDefault(s => s?.Data.TempName == Temp) is { } it) return (p, it); return null; }

    // ---------------------------------------------------------------- the sheet

    Stash? Near(Vector3 at)
    {
        if (!A.InGrid) return _st.OrderByDescending(s => s.Rare).FirstOrDefault(s => !s.Open && s.At.DistanceTo(at) < 60); if (A.Facility.RoomAt(at) is not { } r) return null; return _st.OrderByDescending(s => s.Rare).FirstOrDefault(s => !s.Open && A.Facility.Layout.Regions.FirstOrDefault(g => g.Id == s.Region) is { } g && r.GridX >= g.X0 && r.GridX <= g.X1 && r.GridY >= g.Y0 && r.GridY <= g.Y1);
    }
    /// <summary>The map to one of them: its room, and the way about it for four rooms round, out to something with a name.</summary>
    Texture2D Draw(Stash s)
    {
        if (s.Tex != null) return s.Tex; var p = new Map175.Plan { By = (Map175.Hand)s.By }; string where = s.Kind switch { 0 or 3 => "floor", 1 or 4 => "wall", _ => "plant pot" };
        if (s.Room is { } home)
        {
            var reg = A.Facility.Layout.Regions.First(g => g.Id == s.Region); bool In(RoomInstance r) => r.GridX >= reg.X0 && r.GridX <= reg.X1 && r.GridY >= reg.Y0 && r.GridY <= reg.Y1; var ix = new Dictionary<RoomInstance, int>(); var q = new Queue<(RoomInstance r, int d)>(); q.Enqueue((home, 0)); ix[home] = 0; var list = new List<RoomInstance> { home }; int named = 0;
            while (q.Count > 0) { var (r, d) = q.Dequeue(); if (r != home && ZoneMaps.Classify(r).label != "") named++; if (d >= 4 && named >= 2 || d >= 7) continue; foreach (var n in r.Adjacent) if (n != null && In(n) && !ix.ContainsKey(n) && list.Count < 34) { ix[n] = list.Count; list.Add(n); q.Enqueue((n, d + 1)); } }
            foreach (var r in list) p.Rooms.Add((new Vector2(r.GridX, r.GridY), ZoneMaps.Classify(r).label)); foreach (var r in list) foreach (var n in r.Adjacent) if (n != null && ix.TryGetValue(n, out int j) && ix[r] < j) p.Ways.Add((ix[r], j));
            var o = A.Facility.Layout.Rooms.FirstOrDefault(r => r.GridX != home.GridX && r.GridY != home.GridY); float sx = o != null && (o.X - home.X) * (o.GridX - home.GridX) < 0 ? -1 : 1, sy = o != null && (o.Z - home.Z) * (o.GridY - home.GridY) < 0 ? -1 : 1; var c = Units.FromBlitz(home.X, home.Y, home.Z); p.X = new Vector2(home.GridX + sx * (s.At.X - c.X) / (8 * K), home.GridY - sy * (s.At.Z - c.Z) / (8 * K));
            p.Title = p.By switch { Map175.Hand.Guard => $"SECTOR {reg.Label}  PATROL PLAN", Map175.Hand.Janitor => "dont tell Ray", Map175.Hand.Researcher => $"{reg.Label}, not to scale", _ => "DADDYS WORK" }; if (s.Rare) p.Title = p.By switch { Map175.Hand.Guard => "NOT ON THE PATROL PLAN", Map175.Hand.Janitor => "THE GOOD STUFF", Map175.Hand.Researcher => "burn after reading", _ => "TOP SEKRIT" };
        }
        else { p.Rooms.AddRange(new[] { (new Vector2(0, 0), "DOOR"), (new Vector2(0, 1), "SCP-175") }); p.Ways.Add((0, 1)); p.X = s.Rare ? new Vector2(-0.3f, 0.75f) : new Vector2(-0.3f, 1.2f); p.Title = s.Rare ? "burn after reading" : "dont tell Ray"; }
        p.Clue = s.Rare ? p.By switch { Map175.Hand.Guard => $"LINE IN THE {where.ToUpperInvariant()}. PRESS THE CROSS.", Map175.Hand.Janitor => $"crack in the {where}. aint a crack", Map175.Hand.Researcher => $"hairline in the {where}. Press the +", _ => $"THE LINE IN THE {(s.Kind == 3 ? "FLOR" : "WALL")}" } : p.By switch { Map175.Hand.Guard => s.Kind == 2 ? "X = PLANT POT. RESERVE." : $"X = LINE IN THE {where.ToUpperInvariant()}. RESERVE.", Map175.Hand.Janitor => s.Kind == 2 ? "plant pot. my spare stuff" : $"crack in the {where}. my spare stuff", Map175.Hand.Researcher => s.Kind == 2 ? "Plant pot. Do NOT log this." : $"Line in the {where}. Do NOT log this.", _ => s.Kind switch { 0 => "IN THE FLOR", 1 => "IN THE WALL", _ => "UNDER THE PLANT" } }; return s.Tex = Map175.Draw(p, Seed ^ s.Region, Root).tex;
    }
    static Texture2D? _face; static int _hand = -1;
    /// <summary>The sheet in the hand shows what the sheet is just now (AnnexHeldView).</summary>
    public static void Paint(Node3D view) { if (view.FindChild("Face", true, false) is not MeshInstance3D m || m.MaterialOverride is not ShaderMaterial s) return; var t = _face ?? Map175.Blank(); if (s.GetShaderParameter(Sn.Of("albedo_tex")).As<Texture2D>() == t) return; s.SetShaderParameter(Sn.Of("albedo_tex"), t); s.SetShaderParameter(Sn.Of("tint"), _face != null ? Colors.White : new Color(0.8f, 0.7f, 0.48f)); }
    int _was = -9; float _chk;
    public override string[] PerPlayer => new[] { "_was", "_chk" };
    public override void Tick(float ft) { _t += ft / 70f; if (_t > 1.5f && !_placed && !Annex.PhotoMode) Place(); PlaceStep(); }
    public override void PlayerTick(float ft)
    {
        if ((_chk -= ft / 70f) > 0) return; _chk = 0.5f; if (Inv.Slots.FirstOrDefault(s => s?.Data.TempName == Temp) == null) { if (Player.IsLocal) _face = null; _was = -9; return; } var n = Near(Player.GlobalPosition); int id = n == null ? -2 : _st.IndexOf(n) is var ix0 && ix0 >= 0 ? ix0 : -2; if (Player.IsLocal) _face = n != null ? Draw(n) : null;
        if (id == _was) return; bool first = _was == -9; _was = id; if (id < 0) return; Sfx.Play3D(Player, AnnexMesh.AssetPath("rustle175.wav"), 4); Say(n!.Rare ? "SCP-175 has changed. It's good paper this time, and the lines are very fine. Somebody took care over this one." : first ? "The sheet moves in your hand. There's something drawn on it now." : "Paper rustles in your pocket, by itself. SCP-175 has changed.", 6);
    }
    bool Show() { var n = Near(Player.GlobalPosition); if (n == null) { Say("Yellow, brittle, empty. There's nothing hidden near here.", 4); return true; } A.Ui.ShowPicture(Draw(n), "SCP-175"); return true; }
    public override bool HeldClick(ItemNode held) => held.Data.TempName == Temp && Show();

    public override void SaveLive(Dictionary<string, string> into) { PlaceStep(true); if (!_placed) return; into[Live.Key("175") + ".st"] = Live.List(_st, s => Live.Of(s.Region, s.Kind, s.By, s.Room != null ? A.Facility.Layout.Rooms.IndexOf(s.Room) : -1, s.At, s.Yaw, s.Open)); }
    public override void LoadLive(Dictionary<string, string> from)
    {
        if (!from.ContainsKey(Live.Key("175") + ".st")) return; _placing = null; foreach (var s in _st) if (GodotObject.IsInstanceValid(s.N)) { AnnexRoomSync.Spawned.Remove(s.N); s.N.QueueFree(); } _st.Clear(); _placed = true;
        foreach (var g in Live.Each(from, "175", ".st")) { int r = g.I(3); Put(new Stash { Region = g.I(0), Kind = g.I(1), By = g.I(2), Room = r >= 0 && r < A.Facility.Layout.Rooms.Count ? A.Facility.Layout.Rooms[r] : null, At = g.V(4), Yaw = g.F(5), Open = g.B(6) }); }
    }
    public override string Describe() => $"placed {_placed} stashes [{string.Join("; ", _st.Select(s => $"r{s.Region} {KindModel[Form(s)]} {(Map175.Hand)s.By} {s.Room?.Template.Name ?? "-"} {(s.Open ? "open" : "shut")}"))}] here {(Near(Player.GlobalPosition) is { } n ? _st.IndexOf(n) : -1)} | {Messages.Text}";
    int _tst; public override int StepTest => 30;
    public override void Test(string arg)
    {
        void P(string s) => GD.Print($"[cross] 175 {arg}: {s}"); _tst++; if (_tst == 1) Inv.PickItem(Item("SCP-175", Temp, PlayerLocal));
        switch (arg)
        {
            case "map": if (_tst == 6) Show(); if (_tst % 5 == 0) P(Describe()); break;
            case "dig": if (_tst == 6 && _st.Count > 0) { int b = A.Facility.Items.Count; Dig(_st[0]); P($"items {b} -> {A.Facility.Items.Count}: {Describe()}"); } break;
            case "cache" or "plain": if (_tst < 3) break; { var s = _st.FirstOrDefault(x => x.Rare == (arg == "cache")); if (s == null) { if (_tst == 3) P("no rare one here"); break; } var f = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(s.Yaw), 0)); if (_tst == 3) { Player.Teleport(s.At with { Y = s.At.Y + (s.Kind == 4 ? 0.1f : 0.5f) } + f * new Vector3(0, 0, -1.0f), Mathf.DegToRad(s.Yaw + 180)); Player.PitchDeg = 40; } if (_tst == 5) { var map = Inv.Slots.First(x => x?.Data.TempName == Temp)!; Inv.RemoveItem(map); P($"without the map: pressed {A.PressAt(s.At)} open {s.Open} (map in hand {Mine() != null})"); } if (_tst == 6) Inv.PickItem(Item("SCP-175", Temp, PlayerLocal)); if (_tst == 9) { int b = A.Facility.Items.Count; P($"with it: near {(Near(Player.GlobalPosition) == s)} pressed {A.PressAt(s.At)} open {s.Open} items +{A.Facility.Items.Count - b} | {Messages.Text}"); } if (_tst is 12 or 20) P(Describe()); } break;
            case "wall": if (_tst == 3) Put(new Stash { Region = -1, Kind = 4, By = 0, At = W(new Vector3(-Width / 2 + 0.005f, 0.42f, 3.9f)), Yaw = RootYawDeg - 90 }); if (_tst == 14) { Dig(_st[^1]); P(Describe()); } break;
            case "odds": if (_tst == 3) { int runs = 20000, any = 0, two = 0, zones = Math.Max(1, A.Facility.Layout?.Regions.Count ?? 6); var ids = A.Facility.Layout?.Regions.Select(x => x.Id).ToArray() is { Length: > 0 } a0 ? a0 : Enumerable.Range(0, 6).ToArray(); var sets = new int[Best.Length]; var rs = new Random(1); for (int u = 0; u < runs; u++) { int sd = $"run{rs.Next()}".Aggregate(1750, (h, c) => h * 31 + c) & 0x7fffffff, k = 0; foreach (int id in ids) if (Rolled(sd, id)) { k++; sets[Mix(sd, id * 31 + 7) % Best.Length]++; } if (k > 0) any++; if (k > 1) two++; } P($"{ids.Length} zones: {any * 100f / runs:0.0}% of runs have one, {two * 100f / runs:0.0}% two or more; sets {string.Join("/", sets)}"); } break;
            case "tour": if (_tst >= 4 && _tst - 4 is var i && i < _st.Count) { var s = _st[i]; Player.Teleport(s.At + Vector3.Up * 0.5f + Basis.FromEuler(new Vector3(0, Mathf.DegToRad(s.Yaw), 0)) * new Vector3(0, 0, s.Kind == 0 ? -1.2f : -1.4f), Mathf.DegToRad(s.Yaw + 180)); Player.PitchDeg = 40; P($"{i}: near {(Near(s.At) == s)} map {Draw(s) != null}"); } break;
        }
    }

    const string DocText = "Item #: SCP-175\nObject Class: Safe\n\nSpecial Containment Procedures: SCP-175 is kept in a metal safe in a storage room, with other items that need little looking after. Two guards are on the room at all times.\n\nDescription: SCP-175 looks like a sheet of old yellow parchment, torn at the edges. It looks as if it would fall to bits. It is quite soft, and nothing we have tried will tear, cut or burn it.\n\nBrought near something that somebody has hidden, it changes. It becomes **a map to it**: other paper, other ink, another hand. It is drawn the way whoever hid the thing would have drawn it, and some of them swear that it is their own writing.\n\nThe distance varies. Between 100 and 200 metres is usual. Once the thing has been dug up, or the map is taken too far away, it is a blank yellow sheet again.\n\n— original article: gscshoyru (CC BY-SA 3.0)";
    const string Buriers = "DOCUMENT 175-08 (extracts)\n\nWho hid it, and what the sheet turned into:\n\nDr. K.   Graph paper, pencil, a legend in the corner.\nA doctor's daughter (5)   Crayon.\nAn agent's son (10)   Lined paper. Paces and trees. Spelling as you'd expect.\nA landscape painter   Canvas.\nA puzzle maker   Eleven crosswords. We gave up and used a metal detector.\n\nA former architect, D-class   NOT TO BE REPEATED.\n\nNote: tested once INSIDE the site, to see if it would do anything. It hasn't kept still since. **People here hide things. All of them.** The guards, ammunition. The janitors, cards they shouldn't have. As for my colleagues, I'd rather not say.\n\nThere is little to see at the place itself: a **hairline in a floor or a wall**, or a plant nobody waters. You can look straight at it. Without the sheet in your pocket there is nothing there to press.\n\nA very few times it has come up on good paper, in fine lines, in no hand we know. Whoever that was, they weren't hiding batteries.";
}
