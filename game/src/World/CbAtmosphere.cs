using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// CB's view-distance fog (Main.bb main loop + UpdateRooms in MapSystem.bb):
///   TempLightVolume = max(sum(intensity^2 * (HideDistance - d) / HideDistance) / 4.5, 1)
///       over room lights within HideDistance (15 Blitz units) of the player
///   LightVolume     = CurveValue(TempLightVolume, LightVolume, 50) each tick
///   fog             = black, linear from CameraFogNear*LV to CameraFogFar*LV
///                     (options.ini defaults 0.5 and 6.0 Blitz units)
///   camera far      = min(CameraFogFar * LV * 1.5, 28)
/// Also owns the global "debug_view" shader parameter (F2 cycles: lit / diffuse only / lightmap only)
/// and a fog toggle (F3).
/// </summary>
public partial class CbAtmosphere : WorldEnvironment
{
    public const float HideDistance = 15f;
    public float FogNear = 0.5f, FogFar = 6f;
    public Camera3D? Camera;
    public float LightVolume { get; private set; } = 1f;
    /// <summary>Set by an event for one tick: LightVolume = TempLightVolume * EventScale.</summary>
    public static float EventScale = 1f;

    bool _fogEnabled = true;
    int _debugView;

    public override void _Ready()
    {
        Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Colors.Black,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Depth,
            FogLightColor = Colors.Black,
            FogDensity = 1f,
            FogDepthCurve = 1f,
            FogSkyAffect = 0f,
            // AmbientLight Brightness (options.ini brightness = 50) for lit entities: props, NPCs, items.
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Color.Color8(50, 50, 50),
            AmbientLightEnergy = 1f,
        };
        Apply();
    }

    public override void _PhysicsProcess(double delta)
    {
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Atmosphere", __t);
    }

    void PhysicsBody(double delta)
{
        if (Camera == null) return;
        var p = Camera.GlobalPosition;
        float temp = 0;
        foreach (var n in GetTree().GetNodesInGroup(RMeshBuilder.LightGroup))
        {
            var m = (Node3D)n;
            float d = m.GlobalPosition.DistanceTo(p) / Units.BlitzToMeters;
            if (d >= HideDistance) continue;
            float i = (float)m.GetMeta("lv_intensity");
            temp += i * i * ((HideDistance - d) / HideDistance);
        }
        temp = Mathf.Max(temp / 4.5f, 1f);
        LightVolume = Units.CurveValue(temp, LightVolume, 50f);
        // events that set LightVolume = TempLightVolume * x directly (room2storage, ...)
        if (EventScale != 1f) { LightVolume = temp * EventScale; EventScale = 1f; }
        Apply();
    }

    /// <summary>The surface (Gate A/B): fixed fog range and colour, ambient light and camera range,
    /// and a sky instead of the black clear colour. Null = the facility's LightVolume fog.</summary>
    public (float near, float far, Color color, Color ambient, float range)? Outdoor;
    public Sky? OutdoorSky;

    void Apply()
    {
        var env = Environment;
        if (Outdoor is { } o)
        {
            env.FogEnabled = _fogEnabled;
            env.FogDepthBegin = o.near * Units.BlitzToMeters;
            env.FogDepthEnd = o.far * Units.BlitzToMeters;
            env.FogLightColor = o.color;
            // CameraClsColor = CameraFogColor in CB: depth fog ends at this colour as displayed, the clear
            // colour is taken as linear, so convert it to match where geometry stops at the camera range
            env.BackgroundColor = o.color.LinearToSrgb();
            env.AmbientLightColor = o.ambient;
            if (OutdoorSky != null) { env.BackgroundMode = Godot.Environment.BGMode.Sky; env.Sky = OutdoorSky; }
            if (Camera != null) Camera.Far = o.range * Units.BlitzToMeters;
            return;
        }
        env.FogEnabled = _fogEnabled;
        env.FogDepthBegin = FogNear * LightVolume * Units.BlitzToMeters;
        env.FogDepthEnd = FogFar * LightVolume * Units.BlitzToMeters;
        if (Camera != null)
            Camera.Far = _fogEnabled ? Mathf.Min(FogFar * LightVolume * 1.5f, 28f) * Units.BlitzToMeters : 500f;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.Keycode == Key.F2) SetDebugView(_debugView + 1);
        else if (k.Keycode == Key.F3) { _fogEnabled = !_fogEnabled; Apply(); }
    }

    public void SetDebugView(int v)
    {
        _debugView = v % 3;
        RenderingServer.GlobalShaderParameterSet("debug_view", _debugView);
    }

    public string Describe() =>
        $"LightVolume {LightVolume:0.00}  fog {(_fogEnabled ? "on" : "off")}  view {(_debugView switch { 1 => "diffuse only", 2 => "lightmap only", _ => "lit" })}";
}
