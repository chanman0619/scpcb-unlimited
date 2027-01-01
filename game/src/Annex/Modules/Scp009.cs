using System.Collections.Generic;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-009 "Red Ice" (Chameleon X; image S D Locke, from The Cut). HCZ cryo lab: an observation
/// lab (consoles, a bench, the status screen above the window) looking into the cryo chamber: red-tinted
/// tank, three cooling units, the coolant flood valve and a "NO LIQUIDS" sign. The breach (on first entry) cracks the tank and kills two units, and red ice patches
/// spread across the floor. Touching one: a slight warmth, red frost creeping in, a conscious
/// death after a few minutes; cold slows it, bleeding speeds it, SCP-500/006 cure it. Fix: restart
/// the cooling units (two breaker levers in the fuse room), or pull the flood valve (stops the spread,
/// but the cold drains stamina). Any SCP-294 drink carried within 30 m turns to red ice; drinking
/// it exposes you.
/// </summary>
public sealed class Scp009 : AnnexModule
{
    public override int EntranceKey => 3; // no level in the article: Euclid, Level 3; the chamber Level 4 (O5 memo)
    public override string Number => "009";
    public override string Title => "Red Ice";
    public override string Zone => "HCZ";
    public override float Width => 16f;
    public override float Depth => 18f;

    const float H = 4.5f;
    static readonly Vector3 Tank = new(1.5f, 0, 11.5f);
    bool _breached, _flooded;
    readonly bool[] _fuses = new bool[2];
    bool UnitsOn => _fuses[0] && _fuses[1];
    sealed class Patch { public Node3D Node = null!; public Node3D Shards = null!; public Vector3 At; public float R, Age, Melt; }
    readonly List<Patch> _patches = new();
    float _spreadTimer;
    float _frost;            // 0..100 exposure
    bool _warned;
    readonly MeshInstance3D[] _unitLamps = new MeshInstance3D[3];
    readonly MeshInstance3D[] _fuseLamps = new MeshInstance3D[2];
    MeshInstance3D _coolant = null!;
    Node3D _tankNode = null!, _valve = null!;
    readonly MeshInstance3D[] _fans = new MeshInstance3D[3];
    Label3D _panel = null!;
    const float Wall = 7f;                    // the lab / chamber wall (window + door)
    readonly LeverNode[] _fuseLever = new LeverNode[2];
    readonly bool[] _fuseWasOn = new bool[2];
    float _valveTurn, _coolLevel, _tankTemp = -14.2f;
    readonly List<MeshInstance3D> _mist = new();
    const float CoolDepth = 0.45f;            // how deep the flood gets (m)
    const int MistLayers = 8;
    StandardMaterial3D _ice = null!;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(1.0f, 0, 8.2f), new Vector3(1.5f, 1.2f, 11.5f));

    public override void Build()
    {
        var wall = AnnexKit.Mat("whitewall.jpg"); // a lab, not a plant room (user 2026-12-08)
        Shell(AnnexKit.Mat("concretefloor.jpg"), wall, AnnexKit.Mat("metal3.jpg"), H);
        // specks of the spreading ice under the floor: its shaders were built the first time any was seen, a 774 ms freeze as the
        // units went off (user's playtest 2026-12-31)
        foreach (var m in new Material[] { AnnexMeshX.RedIce(true), AnnexMeshX.RedIce() }) Root.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(0.02f, 900), MaterialOverride = m, Position = new Vector3(0, -0.3f, 7) });
        // fuse room: x -8..-4, z 0..6 (doorway at z 3 on its x = -4 wall)
        Partition(new Vector3(-8, 0, 6), new Vector3(-4, 0, 6), H, wall);
        Partition(new Vector3(-4, 0, 0), new Vector3(-4, 0, 6), H, wall, new AnnexKit.Hole(3f - 1.2f, 2.4f, 0, 2.9f));
        Kit.Light(new Vector3(-6, H - 0.15f, 3), new Color(0.9f, 0.95f, 1f), 0.7f, 6);
        for (int i = 0; i < 2; i++)
        {
            var at = new Vector3(-7.85f, 1.5f, 1.8f + i * 2.4f);
            Model("breakerbox_plain", at + new Vector3(-0.12f, 0, 0), -90);   // housing only: its switch is the CB lever beside it
            _fuseLamps[i] = Kit.Sphere(at + new Vector3(-0.09f, 0.24f, 0), 0.035f, AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true));
            Kit.Plate($"FUSE {i + 2}", at + new Vector3(-0.146f, 0.48f, 0), 90, 0.3f, AnnexPlates.Style.Steel);
            // CB's own lever (grab and drag the handle up), like SCP-003's breakers
            _fuseLever[i] = MakeLever(at + new Vector3(LeverOut, LeverDy, 0), on: true);
            _fuseWasOn[i] = true;
        }
        _fuses[0] = _fuses[1] = true;

        // the observation lab (z 0..7) and the chamber behind its wall: a long window, the door at x 5.5
        Partition(new Vector3(-Width / 2, 0, Wall), new Vector3(Width / 2, 0, Wall), H, wall,
            new AnnexKit.Hole(5f, 6f, 1.0f, 2.4f, true),
            new AnnexKit.Hole(13.5f - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH));
        Door(new Vector3(5.5f, 0, Wall), 0, keycard: 4); // O5 memo: "nobody goes near its containment area"
        Kit.Plate("FULL ENVIRONMENTAL\nPROTECTION REQUIRED", new Vector3(3.95f, 1.6f, Wall - WallT / 2 - 0.004f), 180, 0.62f, AnnexPlates.Style.Danger);
        Kit.Plate("CRYO CHAMBER\nSCP-009", new Vector3(5.5f, 2.95f, Wall - 0.134f), 180, 0.6f, AnnexPlates.Style.Black);
        BuildLab();

        // chamber
        Kit.Light(new Vector3(0, H - 0.15f, 9), new Color(0.75f, 0.85f, 1f), 1.7f, 14);
        Kit.Light(new Vector3(3, H - 0.15f, 14), new Color(0.75f, 0.85f, 1f), 1.4f, 12);
        Kit.Light(new Vector3(-4, H - 0.15f, 12), new Color(0.75f, 0.85f, 1f), 1.2f, 10);
        Kit.Plate("WARNING\nNO LIQUIDS\nBEYOND THIS POINT", new Vector3(3.6f, 1.6f, 0.264f), 0, 0.7f, AnnexPlates.Style.Danger);
        // the tank: steel rings, glass, the red ice inside, pipes to the ceiling
        _ice = AnnexMesh.Tex("redice.png", 1f, 0.08f, 0.1f, new Color(1, 1, 1, 0.92f), true);
        _ice.EmissionEnabled = true; _ice.Emission = new Color(0.22f, 0, 0.02f);
        _tankNode = Model("tank009", Tank, 0, false);
        Kit.Collider(Tank + new Vector3(0, 1.5f, 0), new Vector3(2.7f, 3f, 2.7f));
        Kit.LabelPlate("009", new Vector3(-5.6f, 1.75f, 5.866f), 180);
        // three cooling units on the back wall
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3(-4 + i * 4, 0, 17.3f);
            var u = Model("cooler009", at, 0, true);
            _fans[i] = u.GetNode<MeshInstance3D>("Fan");
            _unitLamps[i] = Kit.Sphere(at + new Vector3(0.9f, 2.1f, -0.62f), 0.07f, AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true));
            Kit.Plate($"COOLING UNIT {i + 1}", at + new Vector3(0, 2.6f, -0.605f), 180, 0.8f, AnnexPlates.Style.Steel);
        }
        // the flood valve on the east wall
        _valve = Model("valve009", new Vector3(7.6f, 1.3f, 9), 0);
        Kit.Plate("EMERGENCY\nCOOLANT FLOOD", new Vector3(7.89f, 1.95f, 9), -90, 0.6f, AnnexPlates.Style.Hazard);
        Kit.Box(new Vector3(7.85f, 1.3f, 9), new Vector3(0.1f, 0.5f, 0.5f), AnnexMesh.Tex("hazard.png", 1f, 0.7f), collide: false);
        Click(new Vector3(7.55f, 1.3f, 9), 1.8f, Flood);
        // the flood fills the whole chamber floor wall to wall (rising in Tick), with a cold mist over it
        float cz0 = Wall + WallT / 2 + 0.01f, cz1 = Depth - 0.01f; // the shell's faces are at x = +-Width/2, z = Depth
        _coolant = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Width - 0.02f, 1f, cz1 - cz0) }, Position = new Vector3(0, 0, (cz0 + cz1) / 2),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.8f, 1f, 0.5f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f,
                EmissionEnabled = true, Emission = new Color(0.03f, 0.08f, 0.12f), RenderPriority = -1 }, Visible = false };
        Root.AddChild(_coolant);
        // the mist: thin horizontal sheets over the water, fading with height, drawn bottom-up
        // (one material per sheet with a rising render priority, so they never trade places)
        const string MistCode = @"shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
uniform float fade = 1.0;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
    float n = sin(wp.x * 1.7 + TIME * 0.4) * sin(wp.z * 1.3 - TIME * 0.3) * 0.5 + 0.5;
    float m = sin(wp.x * 0.6 - TIME * 0.25 + wp.z * 0.8) * 0.5 + 0.5;
    ALBEDO = vec3(0.85, 0.93, 1.0);
    ALPHA = 0.13 * fade * (0.45 + 0.35 * n + 0.2 * m);
}";
        var mistShader = new Shader { Code = MistCode };
        for (int i = 0; i < MistLayers; i++)
        {
            var mm = new ShaderMaterial { Shader = mistShader, RenderPriority = i };
            mm.SetShaderParameter(Sn.Of("fade"), Mathf.Pow(1f - (float)i / MistLayers, 1.5f));
            var sheet = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(Width - 0.04f, cz1 - cz0 - 0.02f) }, Position = new Vector3(0, 0, (cz0 + cz1) / 2),
                MaterialOverride = mm, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            Root.AddChild(sheet);
            _mist.Add(sheet);
        }
        Doc("Document SCP-009", DocText, new Vector3(7.35f, 0.8f, 3.45f)); // on the lab desk
        var cup = Item("cup", "cup", new Vector3(-1.85f, 0.95f, 0.72f)); // on the sample bench // a 294 drink, to show the 30 m rule
        cup.Data.Name = "Cup of coffee"; cup.Data.R = 90; cup.Data.G = 50; cup.Data.B = 20;
        AnnexEffects.CuredAll += () => _frost = 0;
        Inventory.On500 += () => { if (_frost > 0) { _frost = 0; Say("The warmth in your chest fades.", 5); } };
    }

    /// <summary>The observation lab: consoles under the window, a status screen above it, a desk with a
    /// terminal on the east wall and a sample bench.</summary>
    void BuildLab()
    {
        Kit.Light(new Vector3(-1.5f, H - 0.15f, 3.5f), new Color(0.95f, 0.97f, 1f), 1.2f, 10);
        Kit.Light(new Vector3(4.5f, H - 0.15f, 3.5f), new Color(0.95f, 0.97f, 1f), 1.2f, 10);
        // lab tiles over the concrete (one face, a few mm up: no coplanar faces)
        AnnexMesh.Inst(new PlaneMesh { Size = new Vector2(Width - WallT - 0.02f, Wall - WallT - 0.02f) }, AnnexKit.Mat("tilefloor.jpg"), Root, new Vector3(0, 0.004f, Wall / 2));
        // the status screen above the window, readable from anywhere in the lab
        _panel = Kit.Readout(new Vector3(0, 3.3f, Wall - WallT / 2 - 0.03f), 180, 3.6f, 1.05f, new Color(0.5f, 0.9f, 1f), 26);
        // two consoles under the window, chairs facing them (officeseat_a faces -z at yaw 0)
        foreach (float x in new[] { -1.4f, 1.4f })
        {
            Model("console", new Vector3(x, 0, Wall - WallT / 2 - 0.42f), 0, true);
            Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(x, 0, Wall - 1.55f), 180, 1f, false);
        }
        // a desk against the east wall: knee side toward the room, terminal facing the chair
        Model("desk", new Vector3(7.45f, 0, 3.9f), 90, true);
        Kit.Prop("GFX\\map\\Props\\monitor.x", new Vector3(7.62f, 0.78f, 4.2f), -90, 1f, false);
        Kit.Prop("GFX\\map\\Props\\keyboard.x", new Vector3(7.2f, 0.78f, 4.2f), -90, 1f, false);
        Kit.Prop("GFX\\map\\Props\\officeseat_a.x", new Vector3(6.55f, 0, 3.9f), -90, 1f, false);
        // the procedures' full environmental protection gear: a suit locker by the chamber door
        Model("locker", new Vector3(7.62f, 0, 6.0f), 90, true, 1.0f);
        Kit.Plate("ENVIRONMENTAL\nSUITS", new Vector3(7.29f, 2.0f, 6.0f), -90, 0.45f, AnnexPlates.Style.Black);
        Item("Hazmat Suit", "hazmatsuit", new Vector3(7.0f, 0.05f, 5.4f));
        // the sample bench on the west side of the entrance: steel top, cabinet base, dewars and a rack of vials
        var steel = AnnexMesh.Solid(new Color(0.62f, 0.64f, 0.67f), 0.35f, 0.6f);
        var cab = AnnexMesh.Solid(new Color(0.78f, 0.8f, 0.82f), 0.6f, 0.1f);
        Kit.Box(new Vector3(-2.6f, 0.44f, 0.75f), new Vector3(2.0f, 0.86f, 0.58f), cab);
        Kit.Box(new Vector3(-2.6f, 0.895f, 0.72f), new Vector3(2.16f, 0.05f, 0.7f), steel, collide: false);
        for (int i = 0; i < 2; i++)
        {
            Kit.Cylinder(new Vector3(-3.25f + i * 0.32f, 1.14f, 0.72f), 0.12f, 0.44f, steel, false);
            Kit.Cylinder(new Vector3(-3.25f + i * 0.32f, 1.375f, 0.72f), 0.05f, 0.04f, AnnexMesh.Solid(new Color(0.2f, 0.2f, 0.22f)), false);
        }
        Kit.Box(new Vector3(-2.1f, 0.96f, 0.72f), new Vector3(0.5f, 0.08f, 0.16f), AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.8f), 0.5f), collide: false);
        for (int i = 0; i < 6; i++)
        {
            var c = i % 3 == 0 ? new Color(0.75f, 0.08f, 0.1f, 0.85f) : new Color(0.75f, 0.85f, 0.95f, 0.5f);
            var vial = new StandardMaterial3D { AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
            Kit.Cylinder(new Vector3(-2.3f + i * 0.08f, 1.06f, 0.72f), 0.018f, 0.13f, vial, false);
        }
        Kit.Plate("SAMPLES\nKEEP BELOW -10 °C", new Vector3(-2.6f, 1.7f, WallT / 2 + 0.004f), 0, 0.55f, AnnexPlates.Style.Steel);
    }

    /// <summary>Where CB's lever sits relative to its breaker box.</summary>
    public static float LeverOut = -0.039f, LeverDy = -0.12f; // its base plate on the box's face (5 mm proud), under the sticker

    /// <summary>A real CB lever (LeverNode) on the fuse room's west wall, its handle into the room.</summary>
    LeverNode MakeLever(Vector3 local, bool on)
    {
        var l = LeverNode.Create(System.Numerics.Vector3.Zero, -90, on ? 80 : -80);
        Root.AddChild(l);
        l.Position = local;
        Facility.Levers.Add(l);
        return l;
    }

    const string DocText =
        "Item #: SCP-009\nObject Class: Euclid\n\n" +
        "Special Containment Procedures: SCP-009 is kept below -10 °C in a sealed tank, cooled by three units. " +
        "No liquids are permitted within 30 m of the chamber. Should the tank be breached, restart the cooling " +
        "units from the fuse room or flood the chamber with coolant and evacuate.\n\n" +
        "Description: SCP-009 is a reddish water-like substance with inverted thermal behaviour: it freezes when " +
        "heated and melts when cooled. **Contact with skin converts the body's water into SCP-009 over several " +
        "minutes.** Subjects remain conscious throughout, and report only 'a slight warmth'.\n\n" +
        "— original article by Chameleon X; image by S D Locke, from The Cut (CC BY-SA 3.0)";

    // ---------------------------------------------------------------- the breach: broken glass, the spill

    /// <summary>The side of the tank that breaks: toward the chamber's entrance, a little to the right.</summary>
    static readonly Vector3 SpillDir = new Vector3(0.6f, 0, -0.8f).Normalized();
    Node3D? _spill;
    MeshInstance3D? _inner, _footPool;
    readonly List<MeshInstance3D> _streams = new();
    CpuParticles3D? _drips;
    AudioStreamPlayer3D? _dripSound;
    float _level = 0.1f, _spillT;

    void Shatter()
    {
        var glass = _tankNode.GetNodeOrNull<Node3D>("Glass");
        if (glass != null) glass.Visible = false;
        _spill = new Node3D { Name = "Spill", Position = Tank };
        Root.AddChild(_spill);
        float holeAngle = Mathf.Atan2(SpillDir.Z, SpillDir.X);
        // the cracked glass with its hole
        // (the glass is a whole cylinder whose UVs are centred on the hole; the shader cuts the jagged hole)
        AnnexMesh.Inst(AnnexMeshX.BrokenCylinder(1.3f, 2.4f, holeAngle, 0f, 0f, 91, 96, 24), AnnexMeshX.HoledGlass(new Vector2(0.5f, 0.2f), new Vector2(0.12f, 0.42f)), _spill, new Vector3(0, 0.25f, 0));
        // glass on the floor, thrown outward from the hole
        var rnd = new System.Random(92);
        for (int i = 0; i < 34; i++)
        {
            float a = holeAngle + ((float)rnd.NextDouble() - 0.5f) * 1.6f, d = 1.5f + (float)rnd.NextDouble() * 2.2f;
            var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
            float s = 0.04f + (float)rnd.NextDouble() * 0.12f;
            for (int k = 0; k < 3; k++) { float t = k * Mathf.Tau / 3 + (float)rnd.NextDouble() * 0.8f; st.SetNormal(Vector3.Up); st.AddVertex(new Vector3(Mathf.Cos(t) * s, 0, Mathf.Sin(t) * s * (0.4f + (float)rnd.NextDouble()))); }
            AnnexMesh.Inst(AnnexMesh.Keep(st), AnnexMeshX.CrackedGlass(), _spill, new Vector3(Mathf.Cos(a) * d, 0.012f + i * 0.0003f, Mathf.Sin(a) * d), new Vector3(0, (float)rnd.NextDouble() * 360, 0));
        }
        // a few jagged pieces still leaning against the base
        for (int i = 0; i < 4; i++)
        {
            float a = holeAngle + (i - 1.5f) * 0.25f;
            AnnexMesh.Inst(new QuadMesh { Size = new Vector2(0.25f + i * 0.05f, 0.45f) }, AnnexMeshX.CrackedGlass(), _spill,
                new Vector3(Mathf.Cos(a) * 1.55f, 0.22f, Mathf.Sin(a) * 1.55f), new Vector3(-55 + i * 8, -Mathf.RadToDeg(a) + 90, i * 9));
        }
        // the liquid still inside, draining
        _inner = AnnexMesh.Inst(new CylinderMesh { TopRadius = 1.26f, BottomRadius = 1.26f, Height = 1f, RadialSegments = 40 }, AnnexMeshX.RedLiquid(), _spill, new Vector3(0, 0.3f + _level / 2, 0), null, new Vector3(1, _level, 1));
        // a sheet of liquid pouring over the broken lip, down the base plate and out across the floor,
        // with a couple of thinner runnels beside it
        var side = new Vector3(-SpillDir.Z, 0, SpillDir.X);
        for (int i = 0; i < 3; i++)
        {
            var dir = (SpillDir + side * (i - 1) * 0.22f).Normalized();
            var sd = new Vector3(-dir.Z, 0, dir.X);
            var path = new List<Vector3>();
            for (int k = 0; k <= 16; k++)
            {
                float t = k / 16f;
                // inside lip (y 0.36) -> over the edge of the plate (r 1.47, y 0.31) -> down to the floor -> out
                float rad = Mathf.Lerp(1.22f, 2.0f, t);
                float y = rad < 1.47f ? 0.36f - (rad - 1.22f) * 0.2f : Mathf.Max(0.01f, 0.31f - (rad - 1.47f) * 1.6f);
                path.Add(dir * rad + new Vector3(0, y + 0.005f, 0));
            }
            float w = i == 1 ? 0.55f : 0.16f;
            var sheet = AnnexMesh.Inst(AnnexMeshX.Ribbon(path, t => w * (0.8f + t * 0.9f), sd), AnnexMeshX.RedLiquid(), _spill);
            _streams.Add(sheet);
        }
        // the pool at the foot of the tank, growing toward the first patch
        _footPool = AnnexMesh.Inst(AnnexMeshX.Puddle(1.1f, 93, 32, 0.02f), AnnexMeshX.RedLiquid(), _spill, SpillDir * 1.9f + new Vector3(0, 0.008f, 0), null, new Vector3(0.05f, 1, 0.05f));
        // drips off the broken lip
        _drips = new CpuParticles3D
        {
            Position = SpillDir * 1.32f + new Vector3(0, 0.45f, 0), Amount = 40, Lifetime = 0.7f, Explosiveness = 0,
            Direction = SpillDir + Vector3.Down, Spread = 25, InitialVelocityMin = 0.2f, InitialVelocityMax = 0.7f, Gravity = new Vector3(0, -9.8f, 0),
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.35f, 0.05f, 0.35f),
            Mesh = new SphereMesh { Radius = 0.012f, Height = 0.03f, RadialSegments = 6, Rings = 3 }, ScaleAmountMin = 0.6f, ScaleAmountMax = 1.4f,
        };
        _drips.MaterialOverride = AnnexMeshX.RedLiquid();
        _spill.AddChild(_drips);
        _dripSound = Loop("SFX\\Ambient\\Room ambience\\drip.ogg", Tank + SpillDir * 1.5f, 8f, -4);
    }

    /// <summary>Each tick after the breach: the tank drains into the pool until it's cooled, which freezes the spill.</summary>
    void UpdateSpill(float ft)
    {
        if (_spill == null || _inner == null || _footPool == null) return;
        bool frozen = UnitsOn || _flooded;
        _spillT += ft;
        if (!frozen)
        {
            _level = Mathf.Max(0.025f, _level - 0.00004f * ft);
            float g = Mathf.Clamp(_spillT / (70 * 8f), 0.05f, 1f);
            _footPool.Scale = new Vector3(g, 1, g);
        }
        _inner.Scale = new Vector3(1, _level, 1);
        _inner.Position = new Vector3(0, 0.3f + _level / 2, 0);
        bool pouring = !frozen && _level > 0.03f;
        foreach (var s in _streams) s.Visible = pouring;
        if (_drips != null) _drips.Emitting = pouring;
        if (_dripSound != null) _dripSound.VolumeDb = pouring ? -4 : -80;
        var mat = frozen ? (Material)AnnexMeshX.RedIce(true) : AnnexMeshX.RedLiquid();
        if (_footPool.MaterialOverride != mat) { _footPool.MaterialOverride = mat; _inner.MaterialOverride = frozen ? AnnexMeshX.RedIce() : AnnexMeshX.RedLiquid(); }
    }

    void Fuse(int i)
    {
        if (!_breached || _fuses[i]) return;
        _fuses[i] = true;
        _fuseLamps[i].MaterialOverride = AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true);
        _unitLamps[i + 1].MaterialOverride = AnnexKit.Flat(new Color(0.2f, 0.9f, 0.2f), true);
        if (UnitsOn) { Sfx.Play2D(Player, "SFX\\General\\GeneratorOn.ogg"); Say("The cooling units spin back up. The red ice starts to melt back.", 6); }
    }

    void Flood()
    {
        if (_flooded) { Say("The valve is already open."); return; }
        _flooded = true;
        _coolant.Visible = true;
        foreach (var m in _mist) m.Visible = true;
        Sfx.Play2D(Player, "SFX\\General\\Hiss.ogg");
        Say("Freezing coolant pours in and starts to fill the chamber. The red ice stops spreading. It's bitterly cold. Get out.", 7);
    }

    /// <summary>Red ice brought somewhere else (SCP-107's rain), at a world point.</summary>
    /// <summary>Heat on red ice (SCP-111's flame): it sets harder and grows. True if there was any there.</summary>
    public bool Heat(Vector3 world, float r)
    {
        var l = L(world);
        for (int i = 0; i < _patches.Count; i++)
            if (_patches[i].Melt <= 0 && new Vector2(_patches[i].At.X - l.X, _patches[i].At.Z - l.Z).Length() < _patches[i].R + r)
            {
                if (_patches.Count > 60) return true;
                float a = Rnd(0, Mathf.Tau), d = _patches[i].R + Rnd(0.3f, 0.7f);
                AddPatch(_patches[i].At + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d), Rnd(0.4f, 0.7f));
                return true;
            }
        return false;
    }
    public void IceAt(Vector3 world, float r) => AddPatch(L(world), r);

    void AddPatch(Vector3 at, float r)
    {
        // a glassy red puddle, a faint frosted halo around it, and a few shards that grow out of it
        int seed = _patches.Count * 7 + 900;
        var n = new Node3D { Position = at + new Vector3(0, 0.006f, 0), Scale = new Vector3(0.05f, 1, 0.05f), Rotation = new Vector3(0, Rnd(0, Mathf.Tau), 0) };
        Root.AddChild(n);
        n.AddChild(new MeshInstance3D { Mesh = AnnexMeshX.Puddle(r, seed), MaterialOverride = AnnexMeshX.RedIce(true) });
        var halo = new MeshInstance3D { Mesh = AnnexMeshX.Puddle(r * 1.25f, seed + 1, 24, 0.004f), Position = new Vector3(0, -0.003f, 0),
            MaterialOverride = AnnexMesh.Solid(new Color(0.45f, 0.05f, 0.08f, 0.35f), 0.15f) };
        n.AddChild(halo);
        var shards = AnnexMeshX.IceCluster(seed + 2, Rand(2, 6), r * 0.45f, AnnexMeshX.RedIce());
        shards.Scale = Vector3.One * 0.01f;
        n.AddChild(shards);
        _patches.Add(new Patch { Node = n, Shards = shards, At = at, R = r });
    }

    public override void Tick(float ft)
    {
        var pl = PlayerLocal;
        bool inChamber = PlayerInside && pl.Z > Wall + 0.2f;
        if (!_breached && inChamber && !Annex.PhotoMode)
        {
            _breached = true;
            _fuses[0] = _fuses[1] = false;
            Sfx.Play2D(Player, "SFX\\General\\GlassBreak.ogg");
            Say("The tank cracks. Two cooling units sputter and die.", 6);
            for (int i = 0; i < 2; i++) { _fuseLamps[i].MaterialOverride = AnnexKit.Flat(new Color(0.9f, 0.15f, 0.1f), true); _unitLamps[i + 1].MaterialOverride = AnnexKit.Flat(new Color(0.9f, 0.15f, 0.1f), true); _fuseLever[i].Pitch = -80; _fuseWasOn[i] = false; }
            Shatter();
            AddPatch(Tank + SpillDir * 2.4f, 0.7f);
        }
        // the breaker levers: drag one up to put its fuse back in (locked until the breach, and once in)
        for (int i = 0; i < 2; i++)
        {
            bool on = _fuseLever[i].On;
            if (on && !_fuseWasOn[i]) Fuse(i);
            _fuseWasOn[i] = on;
            _fuseLever[i].Locked = !_breached || _fuses[i];
        }
        UpdatePanel(ft);

        // spread, or melt back once the units run again
        if (_breached && !_flooded && !UnitsOn && _patches.Count < 45)
        {
            _spreadTimer += ft;
            if (_spreadTimer > 70 * 8)
            {
                _spreadTimer = 0;
                var src = _patches[Rng.Next(_patches.Count)];
                float a = Rnd(0, Mathf.Tau), d = src.R + Rnd(0.4f, 1.0f);
                var at = src.At + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                if (Mathf.Abs(at.X) < Width / 2 - 0.6f && at.Z > Wall + 0.6f && at.Z < Depth - 1.5f)
                    AddPatch(at, Rnd(0.45f, 0.9f));
            }
        }
        else if (UnitsOn && _patches.Count > 0 && Rand(1, 140) == 1)
        {
            _patches[^1].Melt = Mathf.Max(_patches[^1].Melt, 0.001f);
        }

        _looseT = Loose ? _looseT + ft : Mathf.Max(0, _looseT - ft);
        UpdateSpill(ft);
        for (int i = _patches.Count - 1; i >= 0; i--)
        {
            var pt = _patches[i];
            pt.Age += ft;
            float grow = Mathf.Clamp(pt.Age / (70 * 4f), 0, 1);
            float g = 1 - (1 - grow) * (1 - grow);               // ease out
            if (pt.Melt > 0)
            {
                pt.Melt += ft / (70 * 3f);
                g *= Mathf.Max(0, 1 - pt.Melt);
                if (pt.Melt >= 1) { pt.Node.QueueFree(); _patches.RemoveAt(i); continue; }
            }
            pt.Node.Scale = new Vector3(Mathf.Max(0.05f, g), 1, Mathf.Max(0.05f, g));
            pt.Shards.Scale = Vector3.One * Mathf.Max(0.01f, Mathf.Clamp((pt.Age - 70 * 2f) / (70 * 3f), 0, 1)) * (pt.Melt > 0 ? g : 1);
        }
        for (int i = 0; i < 3; i++) if (i == 0 || _fuses[i - 1]) _fans[i].RotateZ(0.25f * ft);
        // the valve wheel turns two full turns as it opens, then stops
        if (_flooded && _valveTurn < Mathf.Tau * 2) { float d = Mathf.Min(0.08f * ft, Mathf.Tau * 2 - _valveTurn); _valve.RotateX(d); _valveTurn += d; }
        // the coolant rises over ~12 s to its full depth across the chamber
        if (_flooded && _coolLevel < CoolDepth)
        {
            _coolLevel = Mathf.Min(CoolDepth, _coolLevel + CoolDepth * ft / (70 * 12f));
            _coolant.Scale = new Vector3(1, _coolLevel, 1);
            _coolant.Position = _coolant.Position with { Y = _coolLevel / 2 };
            float mh = 0.3f + _coolLevel * 1.5f; // the mist's height over the water
            for (int i = 0; i < _mist.Count; i++) _mist[i].Position = _mist[i].Position with { Y = _coolLevel + 0.03f + mh * (i + 0.5f) / _mist.Count };
        }

    }

    /// <summary>The red ice and the frost, for each player (co-op: each their own).</summary>
    public override void PlayerTick(float ft)
    {
        var pl = PlayerLocal;
        bool inChamber = PlayerInside && pl.Z > Wall + 0.2f;
        // the flood's cold
        if (_flooded && inChamber) { Player.Stamina = Mathf.Max(0, Player.Stamina - 0.35f * ft); A.Ui.Tint(new Color(0.6f, 0.8f, 1f, 0.15f)); }

        // touching red ice
        if (Player.KillTimer >= 0 && PlayerInside && pl.Y < 0.6f)
            if (_footPool != null && _footPool.Scale.X > 0.3f && new Vector2(Tank.X + SpillDir.X * 1.9f - pl.X, Tank.Z + SpillDir.Z * 1.9f - pl.Z).Length() < 0.9f * _footPool.Scale.X) Expose(8);
            foreach (var pt in _patches)
                if (pt.Melt <= 0 && pt.Age > 70 && new Vector2(pt.At.X - pl.X, pt.At.Z - pl.Z).Length() < pt.R * 0.9f + 0.15f) { Expose(8); break; }
        if (_frost > 0)
        {
            float rate = 100f / (70 * 180);
            if (_flooded && inChamber || UnitsOn && inChamber) rate *= 0.5f;
            if (Player.Bloodloss > 0 || Player.Injuries > 1) rate *= 1.5f;
            _frost += rate * ft;
            A.Ui.Vignette(new Color(0.75f, 0.03f, 0.06f), Mathf.Clamp(_frost / 100f, 0, 1));
            if (_frost > 40 && Rand(1, 900) == 1) Say("Your fingertips are red and glassy. You feel warm.", 5);
            if (_frost >= 100 && Player.KillTimer >= 0)
                Player.KillAs(DeathKind.Freeze, null, "Subject D-9341 was found converted into SCP-009 from the extremities inward. EEG data suggests the subject remained conscious until the conversion reached the brain stem.");
        }

        // SCP-294 drinks carried within 30 m turn to red ice
        if (DistTo(Tank) < 30)
            foreach (var s in Inv.Slots)
                if (s != null && s.Data.TempName == "cup" && !s.Data.Name.StartsWith("Cup of red ice"))
                {
                    s.Data.Name = "Cup of red ice";
                    s.Data.R = 180; s.Data.G = 10; s.Data.B = 15;
                    Say("The drink in your cup has frozen solid. It's red, and warm to the touch.", 6);
                }
    }

    /// <summary>The status screen above the window: tank temperature and hull, the units, the flood, the ice.</summary>
    void UpdatePanel(float ft)
    {
        float want = !_breached ? -14.2f : (UnitsOn || _flooded) ? -9f : 6.5f;
        _tankTemp = Mathf.MoveToward(_tankTemp, want, 0.004f * ft);
        float area = 0;
        foreach (var pt in _patches) area += Mathf.Pi * pt.R * pt.R * pt.Node.Scale.X * pt.Node.Scale.X;
        string Unit(int i) => $"{i + 1} {((i == 0 || _fuses[i - 1]) ? "ON " : "OFF")}";
        _panel.Text = "SCP-009  CRYO CONTAINMENT\n" +
                      $"TANK {_tankTemp,6:0.0}°C  HULL {(_breached ? "BREACHED" : "SEALED")}\n" +
                      $"UNITS  {Unit(0)}  {Unit(1)}  {Unit(2)}\n" +
                      $"FLOOD {(_flooded ? (_coolLevel < CoolDepth ? "FILLING" : "FULL") : "STANDBY")}  RED ICE {area:0.0}m²";
        _panel.Modulate = _flooded ? new Color(0.55f, 0.85f, 1f) : _breached && !UnitsOn ? new Color(1f, 0.35f, 0.3f) : new Color(0.5f, 1f, 0.6f);
    }

    // ---- loose, for SCP-054's fountain (user 2026-12-22)
    float _looseT;
    /// <summary>Out of its tank with nothing holding it back.</summary>
    public bool Loose => _breached && !_flooded && !UnitsOn;
    public float LooseFor => _looseT;
    public Vector3 TankAt => W(Tank);
    /// <summary>In the coolant of the flooded chamber.</summary>
    public bool ColdAt(Vector3 world) { var l = L(world); return _flooded && _coolLevel > 0.2f && InsideLocal(l, 0) && l.Z > Wall; }
    /// <summary>The player (the one in focus) struck by something made of it / standing in it.</summary>
    public void Infect(float amount) => _frost = Mathf.Max(_frost, 1) + amount;
    public void Touched() => Expose(8);

    void Expose(float amount)
    {
        if (!_warned || _frost <= 0) { Say("You touched the red ice. A slight warmth spreads from your feet.", 6); _warned = true; }
        _frost = Mathf.Max(_frost, 1) + amount * 0.002f;
    }

    public override bool UseItem(ItemNode item)
    {
        if (item.Data.TempName != "cup" || !item.Data.Name.StartsWith("Cup of red ice")) return false;
        Inv.RemoveItem(item);
        _frost = Mathf.Max(_frost, 35);
        Say("You put the red ice in your mouth. It melts on your tongue, warm. Then it doesn't stop.", 7);
        return true;
    }

    public override void Test(string arg)
    {
        if (arg == "touch") Expose(8);
        else if (arg == "breach") { if (_breached) return; _breached = true; _fuses[0] = _fuses[1] = false; Shatter(); AddPatch(Tank + SpillDir * 2.4f, 0.7f); }
        else if (arg == "drains") { Test("breach"); _looseT = 70 * 60 * 8 - 70 * 5; }
        else if (arg == "fuses") { _fuseLever[0].Pitch = 80; _fuseLever[1].Pitch = 80; }
        else if (arg.StartsWith("lever=")) { var v = arg[6..].Split(','); LeverOut = float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture); LeverDy = float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture); }
        else if (arg == "flood") Flood();
        else if (arg == "measure")
        {
            // dev: local bounds of the wall-mounted parts (to seat levers and lamps on them)
            foreach (var n in Root.GetChildren())
                if (n is Node3D n3 && (n3.Name.ToString().Contains("breakerbox") || n3.Name.ToString().Contains("cooler") || n3 is LeverNode))
                {
                    var bb = new Aabb(); bool first = true;
                    foreach (var mi in n3.FindChildren("*", "MeshInstance3D", true, false))
                    {
                        var m = (MeshInstance3D)mi; var a = m.GlobalTransform * m.GetAabb();
                        if (first) { bb = a; first = false; } else bb = bb.Merge(a);
                    }
                    GD.Print($"measure {n3.Name}: min {L(bb.Position)} max {L(bb.End)}");
                }
            foreach (var mi in _fuseLamps) GD.Print($"measure fuselamp {mi.Position}");
            foreach (var mi in _unitLamps) GD.Print($"measure unitlamp {mi.Position}");
        }
    }

    public override string[] Afflictions => new[] { "_frost" };   // kept by a save

    public override string Describe() => $"loose {_looseT / 70:0}s patches {_patches.Count} frost {_frost:0} units {(UnitsOn ? "on" : "off")} flood {_flooded} level {_coolLevel:0.00} valve {Mathf.RadToDeg(_valveTurn):0}";
}
