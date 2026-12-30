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
    /// <summary>SCP-040's night eyes (0..1): the dark reads lighter (fog pushed back, more ambient on lit things).</summary>
    public static float NightEyes;

    bool _fogEnabled = true;
    public static CbAtmosphere? Instance;

    /// <summary>How lit a spot is by the rooms' (lightmapped) lamps: each lamp within <paramref name="radius"/> Blitz
    /// units adds intensity² falling off to 0 at the radius, like TempLightVolume but local. ~0 is pitch dark.</summary>
    public static float LightAt(Vector3 at, float radius = 4f)
    {
        if (Instance is not { } a) return -1f;
        if (a._lights.Count == 0) a.RefreshLights();
        float sum = 0, near = radius * Units.BlitzToMeters;
        foreach (var (pos, i) in a._lights)
        {
            float dx = pos.X - at.X; if (dx > near || dx < -near) continue;
            float d = pos.DistanceTo(at) / Units.BlitzToMeters;
            if (d >= radius) continue;
            float f = 1 - d / radius;
            sum += i * i * f * f;
        }
        return sum;
    }
    int _debugView;

    public override void _Ready()
    {
        Instance = this;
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
        GameSettings.ApplyBrightness(Environment);
        Apply();
    }

    public override void _PhysicsProcess(double delta)
    {
        using var __pp = ScpcbD.Core.LoadProf.T("PP.CbAtmosphere");
        long __t = ScpcbD.Core.Prof.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        PhysicsBody(delta);
        if (ScpcbD.Core.Prof.On) ScpcbD.Core.Prof.Add("Atmosphere", __t);
    }

    // light positions/intensities (room lights never move); re-read every 5 s in case rooms were added or freed
    readonly System.Collections.Generic.List<(Vector3 pos, float i)> _lights = new();
    int _lightsAge, _lightsOf = -1;
    static readonly StringName LvIntensity = "lv_intensity";
    void RefreshLights()
    {
        int n0 = GetTree().GetNodeCountInGroup(RMeshBuilder.LightGroup);
        if (n0 == _lightsOf && _lights.Count > 0) { _lightsAge = 350; return; }   // (none come or gone: going through them all took 8 ms)
        _lightsOf = n0;
        _lights.Clear();
        foreach (var n in GetTree().GetNodesInGroup(RMeshBuilder.LightGroup))
            if (n is Node3D m) _lights.Add((m.GlobalPosition, (float)m.GetMeta(LvIntensity)));
        _lightsAge = 350;
    }

    void PhysicsBody(double delta)
{
        if (Camera == null) return;
        var p = Camera.GlobalPosition;
        float temp = 0;
        if (--_lightsAge <= 0) RefreshLights();
        float hide = HideDistance * Units.BlitzToMeters;
        foreach (var (pos, i) in _lights)
        {
            float dx = pos.X - p.X; if (dx > hide || dx < -hide) continue;   // thousands of lights, a few near
            float d = pos.DistanceTo(p) / Units.BlitzToMeters;
            if (d >= HideDistance) continue;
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
    (Color fog, Color bg, Color amb, Godot.Environment.BGMode mode, Sky? sky)? _indoor;

    void Apply()
    {
        var env = Environment;
        if (Outdoor is { } o)
        {
            if (_indoor == null) _indoor = (env.FogLightColor, env.BackgroundColor, env.AmbientLightColor, env.BackgroundMode, env.Sky);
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
        // back from outside (SCP-1499's dimension): its grey fog colour, sky and white ambient stayed on and the whole
        // facility looked foggy (user 2026-12-19) - the facility's own values put back
        if (_indoor is { } ind)
        {
            (env.FogLightColor, env.BackgroundColor, env.AmbientLightColor, env.BackgroundMode, env.Sky) = ind;
            _indoor = null;
        }
        env.FogEnabled = _fogEnabled;
        float eyes = 1f + NightEyes * 0.6f;
        env.FogDepthBegin = FogNear * LightVolume * eyes * Units.BlitzToMeters;
        env.FogDepthEnd = FogFar * LightVolume * eyes * Units.BlitzToMeters;
        env.AmbientLightEnergy = 1f + NightEyes * 1.5f;
        if (Camera != null)
            Camera.Far = _fogEnabled ? Mathf.Min(FogFar * LightVolume * 1.5f, 28f) * Units.BlitzToMeters : 500f;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k || !OS.IsDebugBuild()) return;   // dev keys: not in the released game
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
