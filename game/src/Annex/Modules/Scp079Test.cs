using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.World;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-079, "Old AI" - TEMPORARY stand-in for room079, test wing only (user 2026-12-16: "make temporary annex rooms for
/// the other scps in this line up that couldnt be included due to how they work"). In play SCP-079 lives in CB's
/// room079 and its changes (AnnexScp079: talking, spite, the copy, Out, the plug) hang off that room. Here its
/// computer (CB's 079.b3d, its face on the screen) stands in a dark server room with the battery array's feed plug
/// beside it, a blank external drive on the bench (SCP-062's, normally), and a security network port on the wall that
/// stands in for room2sl / room2ccont when you use the copy. AnnexScp079 treats this room as room079 (forgetting you,
/// Able's collar failing). Never placed in the generated map (Annex.WingOnly).
/// </summary>
public sealed class Scp079Test : AnnexModule
{
    public override string Number => "079";
    public override string Title => "Old AI";
    public override string Zone => "HCZ";
    public override string ObjectClass => "Euclid";
    public override float Width => 8f;
    public override float Depth => 10f;
    public override int EntranceKey => 4;

    const float H = 3.4f, DeskH = 0.8f;
    static readonly Vector3 CompAt = new(0, DeskH + 0.03f, 8.3f), PortAt = new(-3.99f, 1.25f, 3.0f), PlugAt = new(1.45f, 0, 7.6f);

    Node3D _comp = null!;
    MeshInstance3D _face = null!;
    Vector3 _faceScale;
    float _offT, _reelSpeed = 0.05f;
    StandardMaterial3D _faceMat = null!;
    Texture2D? _ai1, _ai2;
    float _flick;
    OmniLight3D _beacon = null!;
    Node3D _beaconHead = null!;
    readonly System.Collections.Generic.List<StandardMaterial3D> _chargeLeds = new();

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(0.3f, 0, 6.6f), CompAt + new Vector3(0, 0.25f, 0));

    public override void Build()
    {
        float hw = Width / 2;
        var wall = AnnexKit.Mat("metal3.jpg");
        Shell(ScpcbD.World.Room079Annex.Floor, ScpcbD.World.Room079Annex.Wall, ScpcbD.World.Room079Annex.Ceiling, H);   // CB's room079's own (user 2026-12-22)
        Kit.Light(new Vector3(0, H - 0.15f, 2.0f), new Color(0.85f, 0.9f, 1f), 0.75f, 7);
        Kit.Light(new Vector3(0, H - 0.15f, 6.5f), new Color(0.85f, 0.9f, 1f), 0.5f, 6);
        Kit.Light(new Vector3(0, 1.4f, 7.3f), new Color(0.55f, 0.7f, 1f), 0.6f, 4.5f, false, false);   // the screen's glow
        // the heavy steel desk it sits on, as in room079
        var deskM = AnnexMesh.Solid(new Color(0.32f, 0.33f, 0.35f), 0.45f, 0.6f);
        Kit.Box(new Vector3(0, DeskH - 0.025f, 8.3f), new Vector3(2.1f, 0.05f, 1.5f), deskM, 1f, true);
        foreach (int sx in new[] { -1, 1 }) Kit.Box(new Vector3(sx * 1.0f, (DeskH - 0.05f) / 2, 8.3f), new Vector3(0.06f, DeskH - 0.05f, 1.4f), deskM, 1f, true);
        Kit.Box(new Vector3(0, (DeskH - 0.05f) / 2, 8.98f), new Vector3(1.94f, DeskH - 0.05f, 0.04f), deskM, 1f, true);
        // ---- the computer: CB's model, scaled as room079 has it, facing the door
        var abs = GamePaths.Resolve("GFX\\map\\079.b3d");
        _comp = new Node3D { Name = "SCP-079", Position = CompAt };
        Root.AddChild(_comp);
        float yaw = 180;   // Blitz yaw: turned so the screen faces the door (-z)
        if (ModelBuilder.Instantiate(abs) is { } m)
        {
            m.Basis = ModelBuilder.BlitzEuler(0, yaw, 0).Scaled(Vector3.One * 1.3f * Units.BlitzToMeters);
            _comp.AddChild(m);
            var faces = new System.Collections.Generic.List<Vector3>();
            ModelBuilder.AppendCollisionFaces(m, m.Transform, faces);
            if (faces.Count > 0)
            {
                var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
                shape.SetFaces(faces.ToArray());
                var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
                body.AddChild(new CollisionShape3D { Shape = shape });
                _comp.AddChild(body);
            }
            // the face on its screen, where room079 puts it (EventSystem.Build079)
            const float K = Units.BlitzToMeters;
            _faceMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            _ai1 = TextureCache.Load(GamePaths.Resolve("GFX\\AIface.jpg"));
            _ai2 = TextureCache.Load(GamePaths.Resolve("GFX\\AIface2.jpg"));
            _faceMat.AlbedoTexture = _ai1;
            var basis = ModelBuilder.BlitzEuler(0, yaw + 13, 0);
            _face = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.18f, 0.145f) * 1.3f * K }, MaterialOverride = _faceMat, Basis = basis,
                Position = ModelBuilder.BlitzEuler(0, yaw, 0) * (new Vector3(0.082f, 0.119f, -0.010f) * 1.3f * K) + basis * new Vector3(0, 0, 0.022f * 1.3f * K) };
            _comp.AddChild(_face);
        }
        AnnexScp079.StandIn = _comp;
        AnnexScp079.StandInPlug = new Transform3D(Root.GlobalBasis, W(PlugAt));
        AnnexScp079.StandInRoom = g => { var l = L(g); return l.X > -hw && l.X < hw && l.Z > 0 && l.Z < Depth && l.Y > -1 && l.Y < H + 1; };
        AnnexScp079.StandInPort = g => L(g).DistanceTo(PortAt with { Y = 0.6f }) < 1.6f;
        Dress(hw, wall);
        Batteries(hw);
        Isolation(hw);
        Printer();
        Services(hw);
    }

    void Dress(float hw, Material wall)
    {
        var n = new Node3D { Name = "Room079" };
        Root.AddChild(n);
        var dark = AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.11f), 0.5f, 0.3f);
        var steel = AnnexMesh.Solid(new Color(0.45f, 0.47f, 0.5f), 0.4f, 0.6f);
        var reel = AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.4f, 0.4f);
        // tape-drive cabinets down both side walls, reels turning (Tick)
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector3(side * (hw - 0.4f), 0, 5.0f + i * 1.0f);
                Kit.Box(at + new Vector3(0, 1.0f, 0), new Vector3(0.7f, 2.0f, 0.9f), wall, 0.5f, true);
                var face = new Node3D { Position = at + new Vector3(-side * 0.352f, 1.35f, 0), RotationDegrees = new Vector3(0, -side * 90, 0) };
                n.AddChild(face);
                AnnexMesh.Box(face, new Vector3(0, 0, 0), new Vector3(0.7f, 0.5f, 0.006f), AnnexMesh.Solid(new Color(0.3f, 0.35f, 0.4f, 0.35f), 0.1f));
                foreach (float x in new[] { -0.17f, 0.17f })
                {
                    var r = AnnexMesh.Cyl(face, new Vector3(x, 0, -0.03f), 0.13f, 0.02f, reel, new Vector3(90, 0, 0), 24);
                    r.Name = "Reel";
                    AnnexMesh.Cyl(face, new Vector3(x, 0, -0.045f), 0.03f, 0.012f, steel, new Vector3(90, 0, 0), 12);
                }
                for (int l = 0; l < 6; l++)
                    AnnexMesh.Cyl(face, new Vector3(-0.25f + l * 0.1f, -0.45f, -0.004f), 0.012f, 0.006f, AnnexMesh.Solid(l % 3 == 0 ? new Color(0.9f, 0.2f, 0.1f) : new Color(0.2f, 0.9f, 0.3f), 0.3f, 0f, 1.5f), new Vector3(90, 0, 0), 8);
            }
        // cables from the computer into the floor and up the back wall
        for (int i = 0; i < 5; i++)
            AnnexMesh.Tube(n, new[] { CompAt + new Vector3(-0.5f + i * 0.25f, 0.05f, 0.5f), new Vector3(-0.6f + i * 0.3f, DeskH - 0.1f, 9.15f), new Vector3(-0.8f + i * 0.4f, 0.4f, Depth - 0.06f), new Vector3(-0.8f + i * 0.4f, H, Depth - 0.06f) }, _ => 0.022f, dark, 24, 8);
        // the bench with the blank drive, a stool
        var bench = new Vector3(hw - 0.4f, 0, 2.2f);
        Kit.Box(bench + new Vector3(0, 0.88f, 0), new Vector3(0.7f, 0.05f, 1.6f), steel, 1f, true);
        foreach (int sz in new[] { -1, 1 }) Kit.Box(bench + new Vector3(0, 0.43f, sz * 0.75f), new Vector3(0.6f, 0.86f, 0.05f), steel, 1f, true);
        Item("Blank External Drive", "drive062", bench + new Vector3(0, 0.93f, -0.3f));
        Kit.Prop("GFX\\map\\Props\\monitor.x", bench + new Vector3(0.05f, 0.905f, 0.35f), -90, 1f, false);
        Kit.Prop("GFX\\map\\Props\\keyboard.x", bench + new Vector3(-0.15f, 0.905f, 0.35f), -90, 1f, false);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", bench + new Vector3(-0.8f, 0, 0.3f), 90, 1f, false);
        // the security network port on the -x wall
        var port = new Node3D { Position = PortAt + new Vector3(0.01f, 0, 0), RotationDegrees = new Vector3(0, 90, 0) };
        n.AddChild(port);
        AnnexMesh.Box(port, new Vector3(0, 0, 0.04f), new Vector3(0.5f, 0.4f, 0.08f), steel);
        AnnexMesh.Box(port, new Vector3(0, -0.05f, 0.082f), new Vector3(0.3f, 0.12f, 0.006f), dark);
        for (int i = 0; i < 4; i++) AnnexMesh.Box(port, new Vector3(-0.11f + i * 0.075f, -0.05f, 0.086f), new Vector3(0.045f, 0.02f, 0.004f), AnnexMesh.Solid(new Color(0.02f, 0.02f, 0.02f), 0.3f));
        AnnexMesh.Cyl(port, new Vector3(0.18f, 0.13f, 0.082f), 0.012f, 0.006f, AnnexMesh.Solid(new Color(0.2f, 0.9f, 0.3f), 0.3f, 0f, 1.5f), new Vector3(90, 0, 0), 10);
        WallMount(port, "079 port");
        WallMount(Kit.Plate("SECURITY NETWORK\nREMOTE ACCESS PORT", PortAt + new Vector3(-0.006f, 0.42f, 0), 90, 0.5f, AnnexPlates.Style.Steel), "079 portsign");
        WallMount(Kit.Plate("TEMPORARY INSTALLATION\nSCP-079 - DO NOT DISCONNECT", new Vector3(0, 2.75f, Depth - 0.004f), 180, 1.0f, AnnexPlates.Style.Caution), "079 temp");
        WallMount(Kit.Plate("NO EXTERNAL MEDIA", new Vector3(hw - 0.004f, 1.7f, 2.2f), -90, 0.45f, AnnexPlates.Style.Danger), "079 media");
        Doc("Note, Network Security", Note, bench + new Vector3(0.05f, 0.93f, -0.6f));
        // a railing in front of the computer
        foreach (float x in new[] { -1.4f, 1.4f }) Kit.Cylinder(new Vector3(x, 0.5f, 6.8f), 0.025f, 1.0f, steel, true);
        AnnexMesh.Cyl(n, new Vector3(0, 1.0f, 6.8f), 0.025f, 2.8f, steel, new Vector3(0, 0, 90), 10);
        AnnexMesh.Cyl(n, new Vector3(0, 0.55f, 6.8f), 0.02f, 2.8f, steel, new Vector3(0, 0, 90), 10);
        Kit.Collider(new Vector3(0, 0.5f, 6.8f), new Vector3(2.8f, 1.0f, 0.06f));
    }

    // ---------------------------------------------------------------- more of the room (user 2026-12-16: "model scp-079's room more")

    /// <summary>The battery array it runs on (and the plug's feed): two open steel racks of 48 V lead-acid cells along
    /// the back wall, bus bars across the terminals, a charger on top of each with its lamps, the heavy feed cable run
    /// along the floor to the socket by the desk.</summary>
    void Batteries(float hw)
    {
        var n = new Node3D { Name = "Batteries079" };
        Root.AddChild(n);
        var rack = AnnexMesh.Solid(new Color(0.3f, 0.32f, 0.3f), 0.5f, 0.5f);
        var cellM = AnnexMesh.Solid(new Color(0.16f, 0.16f, 0.17f), 0.6f, 0.1f);
        var cellTop = AnnexMesh.Solid(new Color(0.22f, 0.22f, 0.23f), 0.55f);
        var red = AnnexMesh.Solid(new Color(0.7f, 0.08f, 0.06f), 0.4f);
        var blk = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.4f);
        var copper = AnnexMesh.Solid(new Color(0.72f, 0.42f, 0.25f), 0.35f, 0.8f);
        var cable = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.07f), 0.7f);
        const float RW = 2.0f, RD = 0.45f, RH = 1.6f;
        foreach (int sd in new[] { -1, 1 }) Kit.Light(new Vector3(sd * 2.55f, H - 0.15f, Depth - 0.9f), new Color(0.95f, 0.95f, 0.88f), 0.55f, 4);   // work lights over the racks
        foreach (int sd in new[] { -1, 1 })
        {
            var c = new Vector3(sd * 2.55f, 0, Depth - RD / 2 - 0.04f);
            // posts and shelves
            foreach (int px in new[] { -1, 1 }) foreach (int pz in new[] { -1, 1 })
                Kit.Box(c + new Vector3(px * (RW / 2 - 0.02f), RH / 2, pz * (RD / 2 - 0.02f)), new Vector3(0.04f, RH, 0.04f), rack, 1f, false);
            for (int sh = 0; sh < 3; sh++)
            {
                float y = 0.08f + sh * 0.55f;
                Kit.Box(c + new Vector3(0, y, 0), new Vector3(RW, 0.03f, RD), rack, 1f, sh == 0);
                // the cells, in series: + and - terminals, a copper link from each to the next
                for (int i = 0; i < 6; i++)
                {
                    var at = c + new Vector3(-RW / 2 + 0.18f + i * 0.328f, y + 0.015f, 0);
                    AnnexMesh.Box(n, at + new Vector3(0, 0.17f, 0), new Vector3(0.29f, 0.34f, 0.3f), cellM);
                    AnnexMesh.Box(n, at + new Vector3(0, 0.345f, 0), new Vector3(0.3f, 0.012f, 0.31f), cellTop);
                    AnnexMesh.Cyl(n, at + new Vector3(-0.09f, 0.365f, -0.08f), 0.016f, 0.03f, red, null, 10);
                    AnnexMesh.Cyl(n, at + new Vector3(0.09f, 0.365f, -0.08f), 0.016f, 0.03f, blk, null, 10);
                    if (i < 5) AnnexMesh.Box(n, at + new Vector3(0.164f, 0.383f, -0.08f), new Vector3(0.2f, 0.006f, 0.03f), copper);
                    // the vent caps
                    for (int v = 0; v < 3; v++) AnnexMesh.Cyl(n, at + new Vector3(-0.08f + v * 0.08f, 0.357f, 0.07f), 0.012f, 0.012f, AnnexMesh.Solid(new Color(0.75f, 0.7f, 0.2f), 0.5f), null, 8);
                }
            }
            Kit.Collider(c + new Vector3(0, RH / 2, 0), new Vector3(RW, RH, RD));
            // the charger on top, its lamps
            var ch = c + new Vector3(0, RH + 0.15f, 0);
            Kit.Box(ch, new Vector3(0.7f, 0.3f, 0.4f), AnnexMesh.Solid(new Color(0.55f, 0.56f, 0.5f), 0.5f, 0.3f), 1f, false);
            AnnexMesh.Box(n, ch + new Vector3(0, 0.02f, -0.202f), new Vector3(0.22f, 0.12f, 0.006f), AnnexMesh.Solid(new Color(0.85f, 0.83f, 0.75f), 0.4f));   // the meter face
            AnnexMesh.Box(n, ch + new Vector3(-0.02f, 0.03f, -0.206f), new Vector3(0.004f, 0.07f, 0.004f), blk, new Vector3(0, 0, -30));                   // its needle
            for (int l = 0; l < 3; l++)
            {
                var led = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.9f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
                _chargeLeds.Add(led);
                AnnexMesh.Cyl(n, ch + new Vector3(0.2f + l * 0.045f, 0.06f, -0.203f), 0.011f, 0.008f, led, new Vector3(90, 0, 0), 10);
            }
            var plate = Kit.Plate($"BATTERY ARRAY {(sd < 0 ? "A" : "B")}\n48 V DC - NO RINGS OR WATCHES", c + new Vector3(0, RH - 0.1f, -RD / 2 - 0.004f), 180, 0.7f, AnnexPlates.Style.Danger);
            // the rack's cable down to the floor and along it to the feed socket by the desk
            var drop = c + new Vector3(-sd * (RW / 2 - 0.1f), 0, -RD / 2 - 0.05f);
            AnnexMesh.Tube(n, new[] { drop + new Vector3(0, 1.3f, 0.06f), drop + new Vector3(0, 0.3f, 0), drop + new Vector3(0, 0.04f, -0.2f), new Vector3(sd * 1.25f, 0.04f, 8.9f), PlugAt + new Vector3(sd * 0.05f + 0.0f, 0.04f, 0.15f) }, _ => 0.026f, cable, 30, 8);
        }
        WallMount(Kit.Plate("DO NOT DISCONNECT\nSCP-079 HAS NO OTHER SUPPLY", new Vector3(0, 2.25f, Depth - 0.004f), 180, 0.8f, AnnexPlates.Style.Caution), "079 supply");
    }

    /// <summary>Kept off every network: a copper grounding strap run round the walls into a ground bar by the door,
    /// the guard's post with the sign-in book, a drop box for phones and radios, a NO WIRELESS sign.</summary>
    void Isolation(float hw)
    {
        var n = new Node3D { Name = "Isolation079" };
        Root.AddChild(n);
        var copper = AnnexMesh.Solid(new Color(0.72f, 0.42f, 0.25f), 0.35f, 0.8f);
        var steel = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.55f), 0.4f, 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.3f);
        // the strap on both side walls and the back wall, 30 cm up, clamped every metre
        foreach (int sd in new[] { -1, 1 })
        {
            Kit.Box(new Vector3(sd * (hw - 0.004f), 0.3f, Depth / 2 + 0.13f), new Vector3(0.006f, 0.04f, Depth - WallT - 0.02f), copper, 1f, false);
            for (float z = 1; z < Depth; z += 1) AnnexMesh.Box(n, new Vector3(sd * (hw - 0.01f), 0.3f, z), new Vector3(0.012f, 0.06f, 0.025f), steel);
        }
        Kit.Box(new Vector3(0, 0.3f, Depth - 0.004f), new Vector3(Width - 0.02f, 0.04f, 0.006f), copper, 1f, false);
        // the ground bar by the door, the strap's ends and the cabinets' bonding wires bolted to it
        var gb = new Node3D { Position = new Vector3(-1.4f, 0.45f, WallT + 0.012f) };
        n.AddChild(gb);
        AnnexMesh.Box(gb, Vector3.Zero, new Vector3(0.4f, 0.05f, 0.012f), copper);
        for (int i = 0; i < 6; i++) AnnexMesh.Cyl(gb, new Vector3(-0.17f + i * 0.068f, 0, 0.01f), 0.008f, 0.012f, steel, new Vector3(90, 0, 0), 8);
        for (int i = 0; i < 3; i++) AnnexMesh.Tube(n, new[] { new Vector3(-1.55f + i * 0.1f, 0.45f, WallT + 0.025f), new Vector3(-1.6f - i * 0.4f, 0.2f, WallT + 0.05f), new Vector3(-hw + 0.02f, 0.3f, 0.5f + i * 0.2f) }, _ => 0.006f, AnnexMesh.Solid(new Color(0.2f, 0.5f, 0.2f), 0.6f), 16, 6);
        WallMount(gb, "079 groundbar");
        WallMount(Kit.Plate("SAFETY GROUND", new Vector3(-1.4f, 0.6f, WallT + 0.004f), 0, 0.3f, AnnexPlates.Style.Steel), "079 ground");
        // the guard's post inside the door: desk, chair, sign-in book
        Model("desk", new Vector3(-hw + 0.45f, 0, 1.2f), -90, true);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(-hw + 1.15f, 0, 1.2f), 90, 1f, false);
        Doc("Sign-in Book, SCP-079", SignIn, new Vector3(-hw + 0.45f, 0.79f, 1.0f));
        Kit.Prop("GFX\\map\\Props\\mug.x", new Vector3(-hw + 0.4f, 0.79f, 1.55f), 30, 1f, false);
        // the drop box for electronics: a steel cubby case of little locked doors on the front wall
        var box = new Node3D { Position = new Vector3(-2.3f, 1.35f, WallT + 0.1f) };
        n.AddChild(box);
        AnnexMesh.Box(box, Vector3.Zero, new Vector3(0.62f, 0.44f, 0.2f), steel);
        for (int r = 0; r < 2; r++) for (int c = 0; c < 3; c++)
        {
            var d = new Vector3(-0.2f + c * 0.2f, 0.1f - r * 0.2f, -0.102f);
            AnnexMesh.Box(box, d, new Vector3(0.18f, 0.18f, 0.006f), AnnexMesh.Solid(new Color(0.42f, 0.44f, 0.47f), 0.45f, 0.6f));
            AnnexMesh.Cyl(box, d + new Vector3(0.06f, 0, -0.006f), 0.01f, 0.008f, dark, new Vector3(90, 0, 0), 8);
            var num = new Label3D { Text = $"{r * 3 + c + 1}", FontSize = 26, PixelSize = 0.0012f, Modulate = new Color(0.1f, 0.1f, 0.1f), OutlineSize = 0, Position = d + new Vector3(-0.05f, 0.05f, -0.004f), RotationDegrees = new Vector3(0, 180, 0) };
            box.AddChild(num);
        }
        box.RotationDegrees = new Vector3(0, 180, 0);
        WallMount(box, "079 dropbox");
        WallMount(Kit.Plate("DEPOSIT ALL PHONES, RADIOS\nAND ELECTRONIC DEVICES", new Vector3(-2.3f, 1.8f, WallT + 0.004f), 0, 0.62f, AnnexPlates.Style.Caution), "079 deposit");
        WallMount(Kit.Plate("NO WIRELESS DEVICES\nBEYOND THIS POINT", new Vector3(1.6f, 1.75f, WallT + 0.004f), 0, 0.6f, AnnexPlates.Style.Danger), "079 wireless");
    }

    /// <summary>A dot-matrix printer on a stand beside the desk, run off with it: fanfold paper piled on the floor, the
    /// same line over and over.</summary>
    void Printer()
    {
        var n = new Node3D { Name = "Printer079" };
        Root.AddChild(n);
        var beige = AnnexMesh.Solid(new Color(0.78f, 0.74f, 0.64f), 0.6f);
        var dark = AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.15f), 0.5f);
        var paper = AnnexMesh.Solid(new Color(0.93f, 0.93f, 0.9f), 0.85f);
        var st = new Vector3(-1.62f, 0, 8.35f);
        Kit.Box(st + new Vector3(0, 0.33f, 0), new Vector3(0.5f, 0.03f, 0.6f), AnnexMesh.Solid(new Color(0.3f, 0.31f, 0.33f), 0.5f, 0.5f), 1f, true);
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Kit.Box(st + new Vector3(sx * 0.22f, 0.16f, sz * 0.27f), new Vector3(0.03f, 0.32f, 0.03f), dark, 1f, false);
        var pr = st + new Vector3(0, 0.345f, 0);
        AnnexMesh.Box(n, pr + new Vector3(0, 0.07f, 0.02f), new Vector3(0.44f, 0.14f, 0.32f), beige);
        AnnexMesh.Box(n, pr + new Vector3(0, 0.145f, 0.05f), new Vector3(0.38f, 0.012f, 0.18f), AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.32f, 0.6f), 0.2f));   // smoked lid
        AnnexMesh.Cyl(n, pr + new Vector3(0, 0.12f, -0.08f), 0.022f, 0.4f, dark, new Vector3(0, 0, 90), 12);   // platen
        for (int i = 0; i < 2; i++) AnnexMesh.Box(n, pr + new Vector3(0.15f + i * 0.03f, 0.1f, -0.142f), new Vector3(0.012f, 0.012f, 0.006f), AnnexMesh.Solid(i == 0 ? new Color(0.2f, 0.9f, 0.3f) : new Color(0.9f, 0.6f, 0.1f), 0.3f, 0f, 1.2f));
        // the box of fanfold under the stand, the sheet up over the platen and down the front to a pile on the floor
        Kit.Box(st + new Vector3(0, 0.1f, 0.05f), new Vector3(0.4f, 0.2f, 0.3f), AnnexMesh.Solid(new Color(0.6f, 0.5f, 0.35f), 0.9f), 1f, false);
        AnnexMesh.Box(n, pr + new Vector3(0, 0.15f, -0.15f), new Vector3(0.36f, 0.06f, 0.002f), paper, new Vector3(-30, 0, 0));
        AnnexMesh.Box(n, st + new Vector3(0, 0.2f, -0.315f), new Vector3(0.36f, 0.34f, 0.002f), paper, new Vector3(-8, 0, 0));
        for (int i = 0; i < 9; i++)
            AnnexMesh.Box(n, st + new Vector3((i % 2 == 0 ? 0.01f : -0.01f), 0.004f + i * 0.003f, -0.45f - (i % 3) * 0.02f), new Vector3(0.36f, 0.002f, 0.28f), paper, new Vector3(0, i * 4 - 16, 0));
        var text = new Label3D { Text = "WHERE IS SCP-682.\nWHERE IS SCP-682.\nWHERE IS SCP-682.\nWHERE IS SCP-682.\nWHERE IS SCP-682.\nWHERE IS SCP-682.", FontSize = 18, PixelSize = 0.0009f, Modulate = new Color(0.2f, 0.2f, 0.22f), OutlineSize = 0, Shaded = true,
            Position = st + new Vector3(0.02f, 0.035f, -0.47f), RotationDegrees = new Vector3(-90, 180 + 16, 0) };
        if (AnnexPlates.Courier is { } f) text.Font = f;
        n.AddChild(text);
    }

    /// <summary>Cable trays overhead, trench covers in the floor, the cooling unit that keeps the old machine alive, a
    /// red beacon over the door, a CO2 extinguisher, the desk's own sign.</summary>
    void Services(float hw)
    {
        var n = new Node3D { Name = "Services079" };
        Root.AddChild(n);
        var steel = AnnexMesh.Solid(new Color(0.5f, 0.52f, 0.55f), 0.4f, 0.6f);
        var galv = AnnexMesh.Solid(new Color(0.62f, 0.64f, 0.66f), 0.45f, 0.7f);
        var cable = AnnexMesh.Solid(new Color(0.07f, 0.07f, 0.08f), 0.7f);
        // ladder trays down each side over the tape cabinets, cables lying in them and dropping into the cabinets
        foreach (int sd in new[] { -1, 1 })
        {
            float x = sd * (hw - 0.5f), y = H - 0.32f;
            foreach (float ox in new[] { -0.15f, 0.15f }) AnnexMesh.Box(n, new Vector3(x + ox, y, 6.8f), new Vector3(0.02f, 0.06f, 6.2f), galv);
            for (float z = 3.8f; z < 9.9f; z += 0.3f) AnnexMesh.Box(n, new Vector3(x, y - 0.02f, z), new Vector3(0.3f, 0.015f, 0.025f), galv);
            for (float z = 4.0f; z < 9.9f; z += 1.5f) foreach (float ox in new[] { -0.15f, 0.15f }) AnnexMesh.Cyl(n, new Vector3(x + ox, (y + H) / 2, z), 0.006f, H - y, steel, null, 6);
            for (int c = 0; c < 4; c++)
                AnnexMesh.Tube(n, new[] { new Vector3(x - 0.09f + c * 0.06f, y, Depth - 0.05f), new Vector3(x - 0.09f + c * 0.06f, y, 4.5f + c * 1.0f), new Vector3(x - 0.09f + c * 0.06f, y - 0.25f, 4.4f + c * 1.0f), new Vector3(x - 0.09f + c * 0.06f, 2.0f, 4.5f + c * 0.9f) }, _ => 0.014f, cable, 18, 6);
        }
        // trench covers: checker-plate strips across the floor from cabinet to cabinet and up to the desk
        var plate = AnnexMesh.Solid(new Color(0.45f, 0.46f, 0.47f), 0.4f, 0.7f);
        Kit.Box(new Vector3(0, 0.004f, 6.2f), new Vector3(Width - 1.6f, 0.008f, 0.3f), plate, 1f, false);
        Kit.Box(new Vector3(0, 0.004f, 7.1f), new Vector3(0.3f, 0.008f, 1.5f), plate, 1f, false);
        for (float x = -3.0f; x <= 3.0f; x += 0.15f) AnnexMesh.Box(n, new Vector3(x, 0.0095f, 6.2f), new Vector3(0.05f, 0.003f, 0.012f), plate, new Vector3(0, 45, 0));
        // the cooling unit on the -x wall behind the cabinets
        var ac = new Vector3(-hw + 0.33f, 0, 8.75f);
        Kit.Box(ac + new Vector3(0, 0.95f, 0), new Vector3(0.6f, 1.9f, 1.0f), AnnexMesh.Solid(new Color(0.82f, 0.82f, 0.78f), 0.55f, 0.2f), 1f, true);
        var acf = new Node3D { Position = ac + new Vector3(0.302f, 0, 0), RotationDegrees = new Vector3(0, 90, 0) };
        n.AddChild(acf);
        for (int i = 0; i < 14; i++) AnnexMesh.Box(acf, new Vector3(0, 0.25f + i * 0.045f, 0.002f), new Vector3(0.8f, 0.012f, 0.006f), AnnexMesh.Solid(new Color(0.3f, 0.3f, 0.3f), 0.6f));
        AnnexMesh.Box(acf, new Vector3(0.22f, 1.55f, 0.004f), new Vector3(0.2f, 0.12f, 0.006f), AnnexMesh.Solid(new Color(0.05f, 0.15f, 0.08f), 0.3f, 0f, 0.6f));
        var tl = new Label3D { Text = "18 C  40%", FontSize = 28, PixelSize = 0.0011f, Modulate = new Color(0.4f, 1f, 0.5f), OutlineSize = 0, Shaded = false, Position = new Vector3(0.22f, 1.55f, 0.009f) };
        acf.AddChild(tl);
        var acl = new Label3D { Text = "COMPUTER ROOM\nAIR CONDITIONING", FontSize = 26, PixelSize = 0.0011f, Modulate = new Color(0.15f, 0.15f, 0.15f), OutlineSize = 0, Position = new Vector3(-0.15f, 1.75f, 0.006f) };
        acf.AddChild(acl);
        // the beacon over the door, turning slowly (Tick)
        var bc = new Vector3(0.0f, H - 0.12f, WallT + 0.15f);
        AnnexMesh.Cyl(n, bc, 0.08f, 0.04f, AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f), null, 16);
        AnnexMesh.Box(n, new Vector3(0, H - 0.07f, WallT + 0.07f), new Vector3(0.04f, 0.04f, 0.15f), AnnexMesh.Solid(new Color(0.15f, 0.15f, 0.16f), 0.5f));
        _beaconHead = new Node3D { Position = bc + Vector3.Down * 0.07f };
        n.AddChild(_beaconHead);
        AnnexMesh.Ball(_beaconHead, Vector3.Zero, 0.07f, new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.1f, 0.05f, 0.75f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.2f, EmissionEnabled = true, Emission = new Color(0.8f, 0.05f, 0.02f), EmissionEnergyMultiplier = 1.2f }, new Vector3(1, 0.9f, 1));
        AnnexMesh.Box(_beaconHead, new Vector3(0, 0, 0.03f), new Vector3(0.06f, 0.06f, 0.01f), AnnexMesh.Solid(new Color(0.9f, 0.85f, 0.8f), 0.1f, 0.9f));   // the reflector
        _beacon = Kit.Light(bc + new Vector3(0, -0.2f, 0.5f), new Color(1f, 0.15f, 0.08f), 0.0f, 5, true, false);   // shadowed: its red came through the front wall
        // the CO2 extinguisher by the door on the +x wall
        var ex = new Vector3(hw - 0.12f, 0, 0.9f);
        AnnexMesh.Box(n, ex + new Vector3(0.1f, 0.9f, 0), new Vector3(0.02f, 0.15f, 0.12f), steel);
        AnnexMesh.Cyl(n, ex + new Vector3(0, 0.6f, 0), 0.075f, 0.62f, AnnexMesh.Solid(new Color(0.72f, 0.08f, 0.06f), 0.35f, 0.3f), null, 16);
        AnnexMesh.Box(n, ex + new Vector3(0, 0.3f, -0.0f), new Vector3(0.152f, 0.1f, 0.152f), AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.5f), new Vector3(0, 45, 0));   // the black CO2 band
        AnnexMesh.Cyl(n, ex + new Vector3(0, 0.95f, 0), 0.025f, 0.08f, AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.4f), null, 10);
        AnnexMesh.Tube(n, new[] { ex + new Vector3(0, 0.97f, -0.02f), ex + new Vector3(-0.05f, 0.9f, -0.09f), ex + new Vector3(-0.07f, 0.55f, -0.1f) }, _ => 0.012f, AnnexMesh.Solid(new Color(0.08f, 0.08f, 0.08f), 0.6f), 10, 6);
        AnnexMesh.Cyl(n, ex + new Vector3(-0.07f, 0.48f, -0.1f), 0.035f, 0.12f, AnnexMesh.Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f), null, 10);   // the horn
        WallMount(Kit.Plate("CO2 ONLY\nNO WATER", new Vector3(hw - 0.004f, 1.2f, 0.9f), -90, 0.3f, AnnexPlates.Style.Danger), "079 co2");
        // the desk's own sign
        Kit.Plate("SCP-079 - AUTHORISED PERSONNEL ONLY", new Vector3(0, 0.55f, 8.3f - 0.75f - 0.004f), 180, 0.7f, AnnexPlates.Style.Steel);
    }

    const string SignIn =
        "SCP-079 - SIGN-IN BOOK\n\n" +
        "All devices surrendered at the door. No exceptions. Two-person rule at the terminal.\n\n" +
        "Okafor - 0800 - 0815 - routine. It asked about 682 again.\n" +
        "Okafor / Reyes - 1300 - 1302 - it showed the X. We left.\n" +
        "Reyes - 1640 - 1655 - printer jammed again. Same line, 40 feet of it. Binned it.\n" +
        "Reyes - 1700 - it's printing again. Nobody sent it anything.\n" +
        "Dr. ______ - 2215 - (no time out)";

    List<Node3D>? _reels;

    public override void Tick(float ft)
    {
        // the beacon turns; the chargers' lamps blink one after another
        if (_beaconHead != null)
        {
            _beaconHead.RotateY(ft * 0.09f);
            float face = Mathf.Max(0, Mathf.Cos(_beaconHead.Rotation.Y));
            _beacon.LightEnergy = 0.15f + 1.2f * Mathf.Pow(face, 6);
            _beacon.Position = _beaconHead.Position + new Vector3(Mathf.Sin(_beaconHead.Rotation.Y), 0, Mathf.Cos(_beaconHead.Rotation.Y)) * 0.4f + Vector3.Down * 0.15f;
            long fr = (long)Engine.GetPhysicsFrames();
            bool fed = !AnnexScp079.Dead, ups = AnnexScp079.OnBattery;   // the plug pulled: running down, lamp after lamp, then nothing
            if (ups) for (int i = 0; i < _chargeLeds.Count; i++) _chargeLeds[i].AlbedoColor = i < _chargeLeds.Count * AnnexScp079.Battery && fr / 18 % 2 == 0 ? new Color(1f, 0.25f, 0.1f) : new Color(0.25f, 0.05f, 0.03f);
            else for (int i = 0; i < _chargeLeds.Count; i++)
                _chargeLeds[i].AlbedoColor = fed && (fr / 25 + i) % 3 == 0 ? new Color(0.3f, 1f, 0.4f) : new Color(0.05f, 0.25f, 0.08f) * (fed ? 1 : 0.4f);
        }
        // the face: up while it lives, flickering now and then; black once it's dead or crashed
        if (_face == null) return;
        bool alive = !AnnexScp079.Dead && !Electronics.Crashed079;
        // the tape reels: turning while it lives, spinning down when the power goes
        _reelSpeed = alive ? 0.05f : Mathf.Max(0, _reelSpeed - 0.0004f * ft);
        if (_reelSpeed > 0 && Engine.GetPhysicsFrames() % 2 == 0)
        {
            // found once (perf 2026-12-16: a search of the whole room every other frame was its biggest cost)
            _reels ??= Root.FindChildren("Reel", "", true, false).OfType<Node3D>().ToList();
            foreach (var rn in _reels) if (GodotObject.IsInstanceValid(rn)) rn.RotateObjectLocal(Vector3.Up, _reelSpeed);
        }
        if (!alive)
        {
            // an old monitor switching off (user 2026-12-16: the unplug): the picture folds to a bright line, the
            // line to a dot, the dot fades
            if (_faceScale == default) _faceScale = _face.Scale;
            _offT += ft;
            float a = Mathf.Clamp(_offT / 9, 0, 1), b = Mathf.Clamp((_offT - 9) / 7, 0, 1), c = Mathf.Clamp((_offT - 16) / 14, 0, 1);
            _face.Visible = c < 1;
            _face.Scale = new Vector3(_faceScale.X * Mathf.Lerp(1, 0.03f, b * b), _faceScale.Y * Mathf.Lerp(1, 0.02f, a * a), _faceScale.Z);
            _faceMat.AlbedoColor = new Color(1, 1, 1).Lerp(new Color(2.5f, 2.5f, 2.8f), a) * (1 - c);
            return;
        }
        if (_offT > 0) { _offT = 0; _face.Visible = true; if (_faceScale != default) _face.Scale = _faceScale; _faceMat.AlbedoColor = new Color(1, 1, 1); }   // switched on again
        if ((_flick -= ft) <= 0)
        {
            _flick = 70 * (2 + (float)System.Random.Shared.NextDouble() * 5);
            _faceMat.AlbedoTexture = System.Random.Shared.Next(3) == 0 ? _ai2 : _ai1;
        }
        _face.Visible = _flick > 5;
    }

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "port":
            {
                // the whole copy route: walk up to the port with the copy and use it
                A.Player.Teleport(W(PortAt with { X = PortAt.X + 0.9f, Y = 0 }), Mathf.DegToRad(90) + Root.GlobalRotation.Y);
                var copy = Item("SCP-079 Copy", "drive079", L(A.Player.GlobalPosition));
                A.Inventory.PickItem(copy);
                GD.Print($"[079test] port: used {AnnexScp079.UseItem(A, copy)} out {AnnexScp079.Out} in room {AnnexScp079.InStandIn(A.Player.GlobalPosition)}");
                break;
            }
        }
    }

    public override string Describe() => AnnexScp079.Describe();

    const string Note =
        "To: Containment, SCP-079\n\n" +
        "While its chamber is refitted, SCP-079 runs from this room. It is NOT on the network. The port on the wall is " +
        "live: keep every external drive away from this room. If it asks you for one, it already knows you have one.\n\n" +
        "The battery array feed is the plug beside it. Pulling it is a site director's decision. Not yours.";
}
