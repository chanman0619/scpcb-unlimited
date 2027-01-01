using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// A security camera (CreateSecurityCam / UpdateSecurityCams, MapSystem.bb): cambase.x with the
/// CamHead.b3d head pitched down, optionally sweeping +-turn degrees. A camera with a screen
/// renders its view into a 512x512 texture shown on a monitor (CameraZoom 0.8, range
/// 0.05-8 units), refreshed every RenderInterval ticks while the screen is in sight and the
/// player's eyes are open, under the monitortexture.jpg overlay (additive).
/// </summary>
public partial class SecurityCam : Node3D
{
    /// <summary>What people see and a camera doesn't (what SCP-157 looks like to them).</summary>
    public const uint EyesOnly = 1u << 16;

    const float K = Units.BlitzToMeters;
    /// <summary>The player this one is about: retargeted each tick to the nearest (co-op; Players.Retarget).</summary>
    public ScpcbD.Player.PlayerController Player { get => _pl; set => _pl = value; }
    ScpcbD.Player.PlayerController _pl = null!;
    bool RetargetPlayer => true;

    /// <summary>Yaw = room angle + sc\angle; Pitch = the head's tilt; Turn = sweep amplitude.</summary>
    public float Yaw, Pitch = 20, Turn;
    float _currAngle; int _dir;
    Node3D _base = null!, _head = null!;

    // screen
    SubViewport? _vp;
    Camera3D? _cam;
    MeshInstance3D? _screen;
    /// <summary>The screen holder (CB hides/shows sc\ScrObj to make it flicker).</summary>
    public Node3D? ScreenHolder => _screen?.GetParent<Node3D>();
    public int RenderInterval = 12;
    /// <summary>The picture, for another display than its own monitor; Watch: somebody is looking at that one now.</summary>
    public Texture2D? Feed => _vp?.GetTexture(); ulong _watched; public void Watch() => _watched = Engine.GetPhysicsFrames() + 20; bool Watched => Engine.GetPhysicsFrames() < _watched;
    float _state;
    /// <summary>Only rendered while the player is near (CB: sc\room\dist &lt; 6 or PlayerRoom).</summary>
    public System.Func<bool> Close = () => true;

    public static SecurityCam Create(Vector3 blitzPos, float yaw, float pitch, float turn)
    {
        var sc = new SecurityCam { Yaw = yaw, Pitch = pitch, Turn = turn, Name = "SecurityCam" };
        sc.Position = Units.FromBlitz(blitzPos.X, blitzPos.Y, blitzPos.Z);
        sc._base = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\cambase.x")) ?? new Node3D();
        sc.AddChild(sc._base);
        sc._head = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\CamHead.b3d")) ?? new Node3D();
        sc._head.Position = new Vector3(0, -0.083f * K, 0);
        sc.AddChild(sc._head);
        sc.Pose();
        return sc;
    }

    void Pose()
    {
        float y = Yaw + Mathf.Clamp(_currAngle, -Turn, Turn);
        _base.Basis = ModelBuilder.BlitzEuler(0, y, 0).Scaled(Vector3.One * 0.0015f * K);
        _head.Basis = ModelBuilder.BlitzEuler(Pitch, y, 0).Scaled(Vector3.One * 0.01f * K);
        if (_cam != null)
        {
            // sc\Cam at the head, same rotation, moved 0.1 forward
            // turned with whatever holds it (CB rooms' cameras hang off unturned nodes; an annex module's turns with the module)
            var b = (IsInsideTree() ? GlobalBasis.Orthonormalized() : Basis.Identity) * ModelBuilder.BlitzEuler(Pitch, y, 0);
            _cam.GlobalTransform = new Transform3D(b, _head.GlobalPosition + b * new Vector3(0, 0, -0.1f * K));
        }
    }

    /// <summary>Adds the live screen: a quad of monitor size at <paramref name="screenPos"/>
    /// facing <paramref name="screenYaw"/>, plus the monitor model behind it.</summary>
    public void AddScreen(Node parent, Vector3 screenPos, float screenYaw, Vector2 size, float monitorScale, bool overlay = true, bool monitor = true, float zoom = 0.8f)
    {
        // Disabled until the player is close and looking (_PhysicsProcess): an up-front render per camera
        // drew the whole map once each on the first frame
        _vp = new SubViewport { Size = new Vector2I(512, 512), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        AddChild(_vp);
        // CameraZoom 0.8: horizontal FOV = 2 * atan(1 / 0.8)
        _cam = new Camera3D { Near = 0.05f * K, Far = 8.0f * K, KeepAspect = Camera3D.KeepAspectEnum.Width, Fov = Mathf.RadToDeg(2 * Mathf.Atan(1 / zoom)), Current = true, CullMask = 0xFFFFF & ~ScpcbD.Annex.AnnexHeldView.ViewLayer & ~EyesOnly };
        _vp.AddChild(_cam);

        var holder = new Node3D { Position = Units.FromBlitz(screenPos.X, screenPos.Y, screenPos.Z), Basis = ModelBuilder.BlitzEuler(0, screenYaw, 0) };
        parent.AddChild(holder);
        var feed = new StandardMaterial3D { AlbedoTexture = _vp.GetTexture(), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        _screen = new MeshInstance3D { Mesh = new QuadMesh { Size = size }, MaterialOverride = feed };
        holder.AddChild(_screen);
        var overlayMat = _overlayMat = new StandardMaterial3D
        {
            AlbedoTexture = TextureCache.Load(GamePaths.Resolve("GFX\\monitortexture.jpg")),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        // the overlay sits just in front of the feed; one on each face since the screen is two-sided
        if (overlay) foreach (float side in new[] { 1f, -1f })
            holder.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = size }, MaterialOverride = overlayMat, Position = new Vector3(0, 0, side * 0.002f * K) });
        if (monitor && ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\monitor.b3d")) is { } mon)
        {
            mon.Basis = Basis.Identity.Scaled(Vector3.One * monitorScale * K);
            holder.AddChild(mon);
        }
    }

    StandardMaterial3D? _overlayMat;
    string? _overlayPath;
    /// <summary>EntityTexture(sc\\ScrOverlay, ...): swaps the overlay (null = monitortexture.jpg), e.g. SCP-895's gore pictures.</summary>
    public void SetOverlay(string? cbPath)
    {
        if (_overlayMat == null || cbPath == _overlayPath) return;
        _overlayPath = cbPath;
        _overlayMat.AlbedoTexture = TextureCache.Load(GamePaths.Resolve(cbPath ?? @"GFX\monitortexture.jpg"));
    }
    /// <summary>sc\\Screen: whether the monitor shows anything.</summary>
    public bool ScreenOn { get => _screen?.GetParent<Node3D>().Visible ?? false; set { if (_screen != null) _screen.GetParent<Node3D>().Visible = value; } }
    /// <summary>The screen's position, for sight checks.</summary>
    public Vector3? ScreenGlobal => _screen?.GlobalPosition;

    /// <summary>Every camera in the world (SCP-023's eyes are dangerous on a live feed).</summary>
    public static readonly System.Collections.Generic.List<SecurityCam> All = new();
    public override void _EnterTree() => All.Add(this);
    public override void _ExitTree() => All.Remove(this);
    /// <summary>The way the head looks, world.</summary>
    public Vector3 Looks => GlobalBasis.Orthonormalized() * (ModelBuilder.BlitzEuler(Pitch, Yaw, 0) * Vector3.Forward);
    /// <summary>The feed's camera position (null: no live feed).</summary>
    public Vector3? FeedEye => _cam?.GlobalPosition;
    /// <summary>A point in view of this camera's live feed (screen on, in its frustum, nothing between).</summary>
    public bool FeedShows(Vector3 p)
    {
        if (_cam == null || !ScreenOn || !_cam.IsPositionInFrustum(p)) return false;
        var hit = GetWorld3D().DirectSpaceState.Cast(ScpcbD.Core.Ray.Q(_cam.GlobalPosition, p, 1 | DoorNode.DoorLayer));
        return hit.Count == 0 || ((Vector3)hit["position"]).DistanceTo(p) < 0.3f;
    }

    ulong _iid;
    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.SecurityCam");
        _pl = ScpcbD.Player.Players.Valid(_pl); if (ScpcbD.Player.Players.Multi && RetargetPlayer) _pl = ScpcbD.Player.Players.Retarget(GlobalPosition, _pl) ?? _pl;
        using var __pf = ScpcbD.Player.Players.FocusOn(_pl);
        if (Turn > 0)
        {
            if (_dir == 0) { _currAngle += 0.2f; if (_currAngle > Turn * 1.3f) _dir = 1; }
            else { _currAngle -= 0.2f; if (_currAngle < -Turn * 1.3f) _dir = 0; }
        }
        // far from any eye and with no one at its screen, a look now and then does
        if (_iid == 0) _iid = GetInstanceId();
        if ((ScpcbD.Core.Tick.Frame + _iid / 7) % 20 == 0 || Sfx.InEarshot(this, 60f / K) || (_screen != null && Close())) Pose();
        if (_vp == null || _screen == null || !Close()) return;
        _state += 1;
        if (_state < RenderInterval) return;
        _state = 0;
        var main = GetViewport().GetCamera3D();
        if (main != null && Player.BlinkTimer > -5 && (Watched || main.IsPositionInFrustum(_screen.GlobalPosition)))
            _vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
}
