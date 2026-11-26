using Godot;
using ScpcbD.Core;
using ScpcbD.Formats;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// A CB door (CreateDoor in Main.bb): frame, two sliding halves and two buttons, built from the
/// original meshes. Opening and closing port UpdateDoors' per-tick MoveEntity steps, so the
/// halves follow CB's sine-eased slide at 70 ticks/s.
/// Interaction (buttons, keycards, codes), sounds and auto-close come with the gameplay layer.
/// </summary>
public partial class DoorNode : Node3D
{
    public DoorInstance Data = null!;
    public bool Open;
    public float OpenState; // 0 closed .. 180 open
    public int FastOpen;

    Node3D _obj = null!;
    Node3D? _obj2;
    AnimatableBody3D? _body1, _body2;

    const float RS = RMesh.RoomScale;

    public static DoorNode Create(DoorInstance d)
    {
        var node = new DoorNode { Data = d, Name = $"Door{d.Index}" };
        node.Build();
        return node;
    }

    void Build()
    {
        var d = Data;
        Position = Units.FromBlitz(d.X, d.Y, d.Z);
        Rotation = new Vector3(0, Mathf.DegToRad(d.Angle), 0);
        Open = d.Open;

        float k = Units.BlitzToMeters;
        Node3D? frame;
        switch (d.Kind)
        {
            case 1: // big containment door
                _obj = Load("GFX\\map\\ContDoorLeft.x", 55 * RS * k);
                _obj2 = Load("GFX\\map\\ContDoorRight.x", 55 * RS * k);
                frame = Load("GFX\\map\\doorcoll.x", RS * k, visible: false);
                break;
            case 2: // heavy door
                _obj = Load("GFX\\map\\heavydoor1.x", RS * k);
                _obj2 = Load("GFX\\map\\heavydoor2.x", RS * k);
                frame = Load("GFX\\map\\doorframe.x", RS * k);
                break;
            case 3: // elevator door
                _obj = Load("GFX\\map\\elevatordoor.b3d", RS * k);
                _obj2 = Load("GFX\\map\\elevatordoor.b3d", RS * k);
                frame = Load("GFX\\map\\doorframe.x", RS * k);
                break;
            default:
                {
                    // ScaleEntity(obj, 204*RS/MeshWidth, 312*RS/MeshHeight, 16*RS/MeshDepth)
                    var path = GamePaths.Resolve("GFX\\map\\door01.x");
                    _obj = ModelBuilder.Instantiate(path) ?? new Node3D();
                    var size = MeshSize(_obj);
                    var sc = new Vector3(204 * RS / size.X, 312 * RS / size.Y, 16 * RS / size.Z) * k;
                    _obj.Scale = sc;
                    _obj2 = ModelBuilder.Instantiate(path) ?? new Node3D();
                    _obj2.Scale = sc;
                    frame = Load("GFX\\map\\doorframe.x", RS * k);
                    break;
                }
        }
        if (frame != null) { frame.Name = "Frame"; AddChild(frame); }

        // Halves: obj at the door position, obj2 turned 180 degrees (same angle for big doors).
        _body1 = WrapInBody(_obj, "Half1");
        if (_obj2 != null)
        {
            _body2 = WrapInBody(_obj2, "Half2");
            if (d.Kind != 1) _body2.Rotation = new Vector3(0, Mathf.Pi, 0);
        }

        // Buttons (scale 0.03, Blitz offsets relative to the frame before it is turned).
        string button = d.Code != "" ? "ButtonCode.x" : d.KeyCard > 0 ? "ButtonKeycard.x" : d.KeyCard < 0 ? "ButtonScanner.x" : "Button.x";
        for (int i = 0; i < 2; i++)
        {
            var b = Load("GFX\\map\\" + button, 0.03f * k);
            if (b == null) continue;
            b.Name = $"Button{i}";
            if (d.Kind == 1)
            {
                b.Position = i == 0 ? Units.FromBlitz(-432 * RS, 0.7f, 192 * RS) : Units.FromBlitz(432 * RS, 0.7f, -192 * RS);
                b.Rotation = new Vector3(0, Mathf.DegToRad(i == 0 ? 90 : 270), 0);
            }
            else
            {
                b.Position = i == 0 ? Units.FromBlitz(0.6f, 0.7f, -0.1f) : Units.FromBlitz(-0.6f, 0.7f, 0.1f);
                if (i == 1) b.Rotation = new Vector3(0, Mathf.Pi, 0);
            }
            AddChild(b);
        }

        // Start fully open if the map spawned it open (CB animates from 0; skip straight to the end).
        if (Open) { while (OpenState < 180) Step(1f); }
    }

    AnimatableBody3D WrapInBody(Node3D model, string name)
    {
        var body = new AnimatableBody3D { Name = name, SyncToPhysics = false };
        var faces = new System.Collections.Generic.List<Vector3>();
        ModelBuilder.AppendCollisionFaces(model, model.Transform, faces);
        if (faces.Count > 0)
        {
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
            shape.SetFaces(faces.ToArray());
            body.AddChild(new CollisionShape3D { Shape = shape });
        }
        body.AddChild(model);
        AddChild(body);
        return body;
    }

    static Node3D? Load(string cbPath, float scale, bool visible = true)
    {
        var n = ModelBuilder.Instantiate(GamePaths.Resolve(cbPath));
        if (n == null) return null;
        n.Scale = Vector3.One * scale;
        n.Visible = visible;
        return n;
    }

    static Vector3 MeshSize(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box.Size : Vector3.One;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Open ? OpenState < 180 : OpenState > 0) Step(1f); // FPSfactor = 1 at 70 Hz
    }

    /// <summary>One UpdateDoors tick. MoveEntity moves along the half's own (rotated) local x axis.</summary>
    void Step(float fps)
    {
        float k = Units.BlitzToMeters;
        float s = Mathf.Sin(Mathf.DegToRad(OpenState));
        float m1 = 0, m2 = 0;
        if (Open)
        {
            switch (Data.Kind)
            {
                case 0: OpenState = Mathf.Min(180, OpenState + fps * 2 * (FastOpen + 1)); s = Sin(); m1 = s * (FastOpen * 2 + 1) * fps / 80f; m2 = s * (FastOpen + 1) * fps / 80f; break;
                case 1: OpenState = Mathf.Min(180, OpenState + fps * 0.8f); s = Sin(); m1 = s * fps / 180f; m2 = -s * fps / 180f; break;
                case 2: OpenState = Mathf.Min(180, OpenState + fps * 2 * (FastOpen + 1)); s = Sin(); m1 = s * (FastOpen + 1) * fps / 85f; m2 = s * (FastOpen * 2 + 1) * fps / 120f; break;
                default: OpenState = Mathf.Min(180, OpenState + fps * 2 * (FastOpen + 1)); s = Sin(); m1 = s * (FastOpen * 2 + 1) * fps / 162f; m2 = s * (FastOpen * 2 + 1) * fps / 162f; break;
            }
        }
        else
        {
            switch (Data.Kind)
            {
                case 0: OpenState = Mathf.Max(0, OpenState - fps * 2 * (FastOpen + 1)); s = Sin(); m1 = -s * (FastOpen + 1) * fps / 80f; m2 = -s * (FastOpen + 1) * fps / 80f; break;
                case 1: OpenState = Mathf.Max(0, OpenState - fps * 0.8f); s = Sin(); m1 = -s * fps / 180f; m2 = s * fps / 180f; break;
                case 2: OpenState = Mathf.Max(0, OpenState - fps * 2 * (FastOpen + 1)); s = Sin(); m1 = -s * (FastOpen + 1) * fps / 85f; m2 = -s * (FastOpen + 1) * fps / 120f; break;
                default: OpenState = Mathf.Max(0, OpenState - fps * 2 * (FastOpen + 1)); s = Sin(); m1 = -s * (FastOpen + 1) * fps / 162f; m2 = -s * (FastOpen + 1) * fps / 162f; break;
            }
        }
        if (OpenState <= 0 && !Open) { _body1!.Position = Vector3.Zero; if (_body2 != null) _body2.Position = Vector3.Zero; return; }
        MoveLocalX(_body1!, m1 * k);
        if (_body2 != null) MoveLocalX(_body2, m2 * k);

        float Sin() => Mathf.Sin(Mathf.DegToRad(OpenState));
    }

    static void MoveLocalX(Node3D n, float d) => n.Position += n.Basis.X.Normalized() * d;
}
