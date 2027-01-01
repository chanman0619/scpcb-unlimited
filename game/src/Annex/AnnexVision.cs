using System;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>What SCP-156's dead see: a dim field, a tree without leaves, and a pale man some way off, nearer each time. Made on the
/// player's own machine, far under everything, for as long as they lie there.</summary>
public partial class AnnexVision : CanvasLayer
{
    static AnnexVision? _live; public static bool On => _live != null && IsInstanceValid(_live);
    static readonly Vector3 Place = new(0, -900, 0);
    Camera3D _cam = null!; Node3D _field = null!, _man = null!; PlayerController _who = null!; ColorRect _dark = null!; float _t, _len, _from, _to, _yaw, _pitch; AudioStreamPlayer? _wind;

    public static void Show(Annex a, PlayerController who, float seconds, int times)
    {
        _live?.Leave(); var v = new AnnexVision { Name = "Vision156", Layer = 8, _who = who, _len = seconds }; _live = v; a.AddChild(v);
        v._field = AnnexModels.Make("field156")!; a.AddChild(v._field); v._field.GlobalPosition = Place; v._man = (Node3D)v._field.FindChild("Man", true, false)!;
        v._from = Mathf.Lerp(30, 7, Mathf.Clamp((times - 1) / 8f, 0, 1)); v._to = v._from * 0.7f; v._man.Position = new Vector3(1.2f, 0, -v._from);
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.17f, 0.17f, 0.19f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.5f, 0.5f, 0.56f), AmbientLightEnergy = 0.75f, FogEnabled = true, FogLightColor = new Color(0.17f, 0.17f, 0.19f), FogDensity = 0.05f };
        v._cam = new Camera3D { Fov = 66, Near = 0.03f, Far = 90, Environment = env, CullMask = who.Camera.CullMask }; a.AddChild(v._cam); v._cam.GlobalPosition = Place + new Vector3(0, 0.42f, 0); v._cam.MakeCurrent();
        v._dark = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore }; v._dark.SetAnchorsPreset(Control.LayoutPreset.FullRect); v.AddChild(v._dark);
        v._wind = Sfx.Play2D(v, AnnexMesh.AssetPath("field156.wav"), 0.7f);
    }
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouseMotion m || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        _yaw = Mathf.Clamp(_yaw - m.Relative.X * 0.0008f, -0.6f, 0.6f); _pitch = Mathf.Clamp(_pitch - m.Relative.Y * 0.0008f, -0.15f, 0.35f);
    }
    public override void _Process(double delta)
    { using var __pf = ScpcbD.Core.Prof.Span("(frame: vision)");
        _t += (float)delta; if (!IsInstanceValid(_who) || _who.KillTimer < 0 || _t > _len + 2.6f || _t > 3.5f && !_who.PlayingDead) { Leave(); return; }
        float k = Mathf.Clamp(_t / _len, 0, 1); _dark.Color = new Color(0, 0, 0, _t < 2.2f ? 1 : _t < 5 ? 1 - (_t - 2.2f) / 2.8f : Mathf.Clamp((_t - _len) / 2f, 0, 1));
        // he doesn't walk: he's nearer whenever you look back
        if (Mathf.Abs(_yaw) > 0.33f || _pitch > 0.25f || k > 0.7f && _dark.Color.A < 0.02f && _yaw < -0.2f) _man.Position = new Vector3(1.2f, 0, -Mathf.Lerp(_from, _to, k));
        _cam.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(_pitch + 0.04f + 0.006f * Mathf.Sin(_t * 0.7f), _yaw, 0.05f)), Place + new Vector3(0, 0.42f, 0));
    }
    public static void Close() { if (On) _live!.Leave(); }
    void Leave()
    {
        if (_live == this) _live = null; if (IsInstanceValid(_who) && IsInstanceValid(_who.Camera)) _who.Camera.MakeCurrent(); if (IsInstanceValid(_cam)) _cam.QueueFree(); if (IsInstanceValid(_field)) _field.QueueFree(); QueueFree();
    }
    public override void _ExitTree() { if (_live == this) _live = null; }
}
