using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// A real mirror: a camera at the player's eye reflected through the glass renders, with an
/// off-axis frustum that exactly covers the glass, into a texture shown flipped left-right on it.
/// The node's local +Z is the glass's facing; the glass is Size wide and high, centred on the node.
/// It renders only while the player is close and in front of it. Its camera sees render layer
/// <see cref="ReflectionLayer"/>, which the player's own camera doesn't: what stands there is the
/// player's reflection (see <see cref="Reflection"/>).
/// </summary>
public partial class AnnexMirror : Node3D
{
    /// <summary>Render layer bit for things only reflections and security cameras show.</summary>
    public const uint ReflectionLayer = 1u << 18;

    public Vector2 Size = new(0.9f, 1.1f);
    public float Range = 7f;
    public ScpcbD.Player.PlayerController Player = null!;

    static readonly string? Dump = System.Array.Find(ScpcbD.Core.CmdArgs.All, a => a.StartsWith("--mirrordump="))?[13..];
    int _dumpN;
    SubViewport _vp = null!;
    Camera3D _cam = null!;
    MeshInstance3D _glass = null!;

    public override void _Ready()
    {
        int w = 384, h = Mathf.RoundToInt(w * Size.Y / Size.X);
        _vp = new SubViewport { Size = new Vector2I(w, h), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Msaa3D = Viewport.Msaa.Disabled };
        AddChild(_vp);
        _cam = new Camera3D { Projection = Camera3D.ProjectionType.Frustum, KeepAspect = Camera3D.KeepAspectEnum.Height, Far = 30, Current = true, CullMask = 0xFFFFF & ~AnnexHeldView.ViewLayer };
        _vp.AddChild(_cam);
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = _vp.GetTexture(), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Uv1Scale = new Vector3(-1, 1, 1), Uv1Offset = new Vector3(1, 0, 0), // a mirror image
            AlbedoColor = new Color(0.92f, 0.94f, 0.96f),
        };
        _glass = new MeshInstance3D { Mesh = new QuadMesh { Size = Size }, MaterialOverride = mat };
        AddChild(_glass);
    }

    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: mirror)");
        if (Player == null || !IsInstanceValid(Player)) return;
        var main = GetViewport().GetCamera3D() ?? Player.Camera; // the camera actually drawing (test shots use their own)
        var eye = ToLocal(main.GlobalPosition);
        bool live = eye.Z > 0.08f && eye.Length() < Range && main.IsPositionInFrustum(GlobalPosition) && Player.BlinkTimer > -5;
        _vp.RenderTargetUpdateMode = live ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (!live) return;
        // the reflected eye looks back through the glass into the room: right = local -X, forward = +Z
        var basis = new Basis(Vector3.Up, Mathf.Pi);
        _cam.GlobalTransform = GlobalTransform * new Transform3D(basis, new Vector3(eye.X, eye.Y, -eye.Z));
        // the near plane just past the glass (everything behind the mirror is cut away); the frustum
        // is given at the near plane, so the glass's size and offset scale with it
        float near = eye.Z + 0.004f, k = near / eye.Z;
        _cam.Near = near;
        _cam.Size = Size.Y * k;
        _cam.FrustumOffset = new Vector2(eye.X, -eye.Y) * k;
        if (Dump != null && ++_dumpN == 8)
        {
            _vp.GetTexture().GetImage().SavePng(Dump);
            GD.Print($"mirror dump: eye local {eye}, cam {_cam.GlobalPosition}, near {_cam.Near}, offset {_cam.FrustumOffset}");
        }
    }
}
