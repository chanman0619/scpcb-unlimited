using Godot;

namespace ScpcbD.Player;

/// <summary>
/// The co-op lobby's CHARACTER customizer preview: the player's body in a little world of its own (a SubViewport the
/// menu draws as a picture), standing idle and turning, in the look being picked. Rebuilt when the look changes.
/// </summary>
public partial class LookPreview : SubViewport
{
    PlayerAvatar? _body;
    CoopLook _shown;
    string _name = "";
    bool _built;
    public GearBits Gear;

    public static LookPreview Make(Node parent)
    {
        var v = new LookPreview { Name = "LookPreview", OwnWorld3D = true, TransparentBg = true, Size = new Vector2I(360, 520), Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        parent.AddChild(v);
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.55f, 0.55f, 0.58f), AmbientLightEnergy = 0.6f };
        v.AddChild(new WorldEnvironment { Environment = env });
        var key = new DirectionalLight3D { LightEnergy = 1.3f };
        v.AddChild(key);
        key.Rotation = new Vector3(-0.5f, 0.5f, 0);
        var fill = new DirectionalLight3D { LightEnergy = 0.5f };
        v.AddChild(fill);
        fill.Rotation = new Vector3(-0.2f, -2.4f, 0);
        var cam = new Camera3D { Fov = 30, Current = true };
        v.AddChild(cam);
        cam.Position = new Vector3(0, 1.1f, 4.5f);
        cam.LookAt(new Vector3(0, 1.04f, 0));
        return v;
    }

    /// <summary>Shows <paramref name="look"/> with the name on the shirt (a new body when either changes).</summary>
    public void Show(CoopLook look, string name)
    {
        name = name.Trim();
        if (_built && look == _shown && name == _name) { if (_body != null) _body.PreviewGear = Gear; return; }
        _built = true; _shown = look; _name = name;
        float turn = _body?.Rotation.Y ?? 0.4f;
        _body?.QueueFree();
        var stand = new Node3D { Name = "Stand" };
        AddChild(stand);
        // the avatar draws the body 0.3 Blitz units + 5 cm under its origin (its eye level): lift it to the floor
        stand.Position = new Vector3(0, 0.3f * ScpcbD.Core.Units.BlitzToMeters + 0.05f, 0);
        _body = PlayerAvatar.Preview(stand, name, look);
        _body.Rotation = new Vector3(0, turn, 0);
        _body.PreviewGear = Gear;
        _body.TreeExited += () => { if (IsInstanceValid(stand)) stand.QueueFree(); };
    }
}
