using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ScpcbD.Annex;

/// <summary>SCP-150's arm in front of the player's own eyes. It moves by itself: small fidgets, a finger already out for the button
/// before it's pressed, and, the first time, a long look at it. Lives under the local player's camera; the module (or the host,
/// for a joined player: AnnexUi.ShellArm) only says that they have it.</summary>
public partial class ShellArmView : Node3D
{
    static Task<List<ShellArmShape.Part>>? _task; static Dictionary<string, ArrayMesh>? _meshes; static ShellArmView? _live;
    readonly List<(ShellArmShape.Part p, Node3D n)> _bits = new(); ScpcbD.Player.PlayerController _player = null!; bool _on;
    float _t, _up, _reach, _push, _look = -1, _ft = 1, _wait = 4, _yaw, _lag; int _fid; readonly Random _rng = new();

    /// <summary>Shapes it in the background, well before it is wanted.</summary>
    public static void Preload() => _task ??= Task.Run(ShellArmShape.Compute);
    static bool Alive => _live != null && IsInstanceValid(_live) && _live.IsInsideTree();
    public static bool Shown => Alive && _live!.Visible;
    public static string State => !Alive ? "none" : $"up {_live!._up:0.0} reach {_live._reach:0.0} look {_live._look:0.0} fidget {_live._fid}";

    /// <summary>Whether the local player has the arm; look: it has only just changed, and they look it over.</summary>
    public static void Set(bool on, bool look)
    {
        if (!on) { if (Alive) _live!._on = false; return; }
        Preload(); if (!_task!.IsCompleted || ScpcbD.Player.Players.Local is not { } me) { _pendingLook |= look; return; }
        if (!Alive) { _live = new ShellArmView { Name = "ShellArm150", _player = me, Visible = false }; _live.Build(); me.Camera.AddChild(_live); }
        _live!._on = true; if (look || _pendingLook) { _live._look = 0; _pendingLook = false; }
    }
    static bool _pendingLook;
    /// <summary>It does something of its own: 1 ripple, 2 tap, 3 fist, 4 spread.</summary>
    public static void Fidget(int which) { if (Alive) { _live!._fid = which; _live._ft = 0; } }

    void Build()
    {
        if (_meshes == null) { _meshes = new(); foreach (var p in _task!.Result) _meshes[p.Name] = AnnexSdf.Build(p.Mesh); }
        var sh = GD.Load<Shader>("res://shaders/viewmodel.gdshader"); ShaderMaterial Mat(float rough, float spec) { var m = new ShaderMaterial { Shader = sh }; m.SetShaderParameter(Sn.Of("vcol"), true); m.SetShaderParameter(Sn.Of("rough"), rough); m.SetShaderParameter(Sn.Of("metal"), 0f); m.SetShaderParameter(Sn.Of("spec"), spec); m.SetShaderParameter(Sn.Of("fill"), 0.3f); return m; }
        var shell = Mat(0.74f, 0.22f); var cloth = Mat(1f, 0.1f); var by = new Dictionary<string, Node3D> { [""] = this };
        foreach (var p in _task!.Result) { var n = new MeshInstance3D { Name = p.Name, Mesh = _meshes[p.Name], MaterialOverride = p.Cloth ? cloth : shell, Position = p.At, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = AnnexHeldView.ViewLayer }; by[p.Parent].AddChild(n); by[p.Name] = n; _bits.Add((p, n)); }
        Scale = Vector3.One * ShellArmShape.Scale;
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.1f); var pl = _player; if (!IsInstanceValid(pl)) return; var inv = pl.Act?.Inventory;
        bool free = _on && pl.KillTimer >= 0 && !AnnexHeldView.HandsShown && inv is not { InvOpen: true } && inv?.SelectedItem == null;
        _up = Mathf.MoveToward(_up, free ? 1 : 0, dt / (free ? 0.4f : 0.16f)); Visible = _up > 0; if (!Visible) { _yaw = pl.GlobalRotation.Y; return; }
        _t += dt; if (_look >= 0 && free && (_look += dt) > 5) { _look = -1; _wait = 3; }
        var act = pl.Act; bool near = _look < 0 && (act?.ClosestButton != null || act?.ClosestLever != null || act?.EventHand != null || inv?.ClosestItem != null);
        _reach = Mathf.Lerp(_reach, near ? 1 : 0, 1 - Mathf.Exp(-dt * 7)); if (near && pl.UseHit) _push = 1; _push = Mathf.MoveToward(_push, 0, dt * 3.2f);
        if (_ft < 1) _ft += dt / (_fid == 3 ? 1.8f : 1.3f); else if (_look < 0 && !near && (_wait -= dt) < 0) { _wait = 3.5f + 6 * _rng.NextSingle(); _fid = 1 + _rng.Next(4); _ft = 0; }
        float yaw = pl.GlobalRotation.Y; _lag = Mathf.Lerp(_lag, Mathf.Clamp(Mathf.AngleDifference(_yaw, yaw) / Mathf.Max(dt, 0.004f) * 0.02f, -0.06f, 0.06f), 1 - Mathf.Exp(-dt * 9)); _yaw = yaw;
        var p = ShellArmShape.At(_t, _reach, Mathf.Sin(_push * Mathf.Pi), _look, _ft < 1 ? _fid : 0, _ft); float ms = Time.GetTicksMsec() / 160f, sp = pl.CurrSpeed, down = (1 - _up) * (1 - _up);
        Position = p.At + new Vector3(Mathf.Sin(ms * 0.5f) * sp * 0.25f - _lag, Mathf.Sin(ms) * sp * 0.2f - 0.4f * down, 0.08f * down); RotationDegrees = p.Rot + new Vector3(-22 * down, -_lag * 120, Mathf.Sin(ms * 0.5f) * sp * 30);
        foreach (var (q, n) in _bits) n.RotationDegrees = ShellArmShape.Turn(q, p);
    }
}
