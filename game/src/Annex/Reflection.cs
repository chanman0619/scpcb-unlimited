using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>
/// The player's body as reflections see it: a figure that stands where the player stands, turned
/// the way they face, walking when they walk, on a render layer only mirrors and security cameras
/// draw (the player's own camera leaves it out). D-9341 in his jumpsuit, until he has smoked an
/// SCP-013 cigarette: from then on every reflection and every camera feed shows the Blue Lady
/// (CB's clerk model, pale, in blue, long dark hair).
/// </summary>
public partial class Reflection : Node3D
{
    const float K = Units.BlitzToMeters;
    public ScpcbD.Player.PlayerController Player = null!;
    public bool BlueLady { get; private set; }
    /// <summary>The player's own body stands there itself for now (driving SCP-115: PlayerAvatar.AttachOwn).</summary>
    public static bool StoodIn;

    Node3D? _obj;
    ModelAnimator? _anim;
    float _frame = 210, _speed;
    Vector3 _last;

    public override void _Ready()
    {
        Load();
        _last = Player.GlobalPosition;
        if (Player.Camera.CullMask is var m) Player.Camera.CullMask = m & ~AnnexMirror.ReflectionLayer;
    }

    public void BecomeBlueLady()
    {
        if (BlueLady) return;
        BlueLady = true;
        Load();
    }

    void Load()
    {
        _obj?.QueueFree();
        string path = BlueLady ? "GFX\\npcs\\clerk.b3d" : "GFX\\npcs\\classd.b3d";
        var abs = GamePaths.Resolve(path);
        _obj = ModelBuilder.Instantiate(abs) ?? new Node3D();
        float w = MeshWidth(_obj);
        _obj.Scale = Vector3.One * (0.5f / Mathf.Max(w, 0.0001f)) * K;
        _obj.Rotation = new Vector3(0, Mathf.Pi, 0);
        AddChild(_obj);
        var data = ModelBuilder.GetData(abs);
        _anim = data != null ? ModelAnimator.For(_obj, data) : null;
        if (BlueLady) Dress(_obj);
        foreach (var v in Self(_obj).OfType<VisualInstance3D>()) v.Layers = AnnexMirror.ReflectionLayer;
        if (ScpcbD.Core.CmdArgs.All.Contains("--reflog")) GD.Print($"reflection {path}: {_obj.FindChildren("*", "VisualInstance3D", true, false).Count} visuals, all nodes {_obj.FindChildren("*", "", true, false).Count}: " + string.Join(",", _obj.FindChildren("*", "", true, false).Select(n => n.GetClass())));
    }

    /// <summary>Pale skin with a blue cast, and long dark hair down the back from the head bone.</summary>
    void Dress(Node3D obj)
    {
        foreach (var mi in Self(obj).OfType<MeshInstance3D>())
        {
            for (int s = 0; s < mi.GetSurfaceOverrideMaterialCount(); s++)
                if (mi.GetActiveMaterial(s) is BaseMaterial3D bm)
                {
                    var c = (BaseMaterial3D)bm.Duplicate();
                    c.AlbedoColor = new Color(0.72f, 0.82f, 1.0f);
                    mi.SetSurfaceOverrideMaterial(s, c);
                }
        }
        _hairMat = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.045f, 0.05f), Roughness = 0.6f };
    }

    StandardMaterial3D? _hairMat;
    bool _hairBuilt;

    /// <summary>Long dark hair, hung on the body at the head's height (it faces -Z; the head bone sits at 1.73 m).</summary>
    void BuildHair()
    {
        if (_hairBuilt || _hairMat == null) return;
        _hairBuilt = true;
        var holder = new Node3D { Name = "Hair" };
        AddChild(holder);
        void Blob(Vector3 at, Vector3 size)
        {
            var mi = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 14, Rings = 8 }, MaterialOverride = _hairMat, Layers = AnnexMirror.ReflectionLayer, Position = at, Scale = size };
            holder.AddChild(mi);
        }
        Blob(new Vector3(0, 1.82f, 0.03f), new Vector3(0.23f, 0.16f, 0.25f));   // the crown
        Blob(new Vector3(0, 1.55f, 0.09f), new Vector3(0.2f, 0.45f, 0.09f));    // down the back
        foreach (float side in new[] { -1f, 1f })                              // locks framing the face, past the shoulders
        {
            Blob(new Vector3(side * 0.1f, 1.68f, 0.0f), new Vector3(0.08f, 0.28f, 0.14f));
            Blob(new Vector3(side * 0.12f, 1.44f, 0.02f), new Vector3(0.075f, 0.36f, 0.1f));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.Reflection");
        if (Player == null || !IsInstanceValid(Player)) return;
        var p = Player.GlobalPosition;
        GlobalPosition = p - new Vector3(0, 0.3f * K + 0.05f, 0);
        var fwd = -Player.Camera.GlobalBasis.Z; fwd.Y = 0;
        if (fwd.LengthSquared() > 1e-4f) Rotation = new Vector3(0, Mathf.Atan2(-fwd.X, -fwd.Z), 0);
        float moved = new Vector2(p.X - _last.X, p.Z - _last.Z).Length() / K; // Blitz units this tick
        _last = p;
        _speed = Mathf.Lerp(_speed, moved, 0.2f);
        Visible = Player.KillTimer >= 0 && !StoodIn;
        if (_speed < 0.004f) Step(210, 235, 0.1f);
        else if (_speed > 0.03f) Step(301, 319, _speed * 18);
        else Step(236, 260, _speed * 18);
        _anim?.SetFrame(_frame);
        if (BlueLady && !_hairBuilt) BuildHair();
    }

    void Step(float a, float b, float spd)
    {
        if (_frame < a || _frame > b) _frame = a;
        _frame += spd;
        if (_frame >= b) _frame = a;
    }

    /// <summary>A node and everything under it (a model's root can itself be the mesh).</summary>
    static System.Collections.Generic.IEnumerable<Node> Self(Node n) => new[] { n }.Concat(n.FindChildren("*", "", true, false));

    static float MeshWidth(Node3D n)
    {
        Aabb box = default; bool any = false;
        void Visit(Node3D node, Transform3D t)
        {
            if (node is MeshInstance3D mi && mi.Mesh != null) { var b = t * mi.Mesh.GetAabb(); box = any ? box.Merge(b) : b; any = true; }
            foreach (var c in node.GetChildren()) if (c is Node3D c3) Visit(c3, t * c3.Transform);
        }
        Visit(n, Transform3D.Identity);
        return any ? box.Size.X : 1f;
    }
}
