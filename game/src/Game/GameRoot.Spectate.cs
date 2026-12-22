using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Net;
using ScpcbD.Player;
namespace ScpcbD.Game;

/// <summary>
/// Network co-op: dying while others live (2026-12-20). Once the death has played out (CB's KillTimer &lt; -360, when
/// the death menu would open) the dead player watches a living one from behind their shoulder: click for the next,
/// Esc for the menu (QUIT TO MENU leaves; the host leaving ends it for everyone). The game's over - the usual death
/// menu - only when nobody's left alive. A spectating joiner's ears go with the camera (the host sends them the
/// sounds near whoever they're watching).
/// </summary>
public partial class GameRoot
{
    Camera3D? _specCam;
    int _specFrames;
    Label? _specLabel;
    CanvasLayer? _specLayer;
    PlayerController? _specTarget;
    readonly HashSet<PlayerController> _ghostDead = new();

    bool Alive(PlayerController p) => IsInstanceValid(p) && p.KillTimer >= 0 && !_ghostDead.Contains(p);

    List<PlayerController> LivingOthers() => Players.All.Where(p => p != _player && Alive(p)).ToList();

    /// <summary>Network co-op with someone still alive: watch them instead of the death menu.</summary>
    bool WantSpectate => CoopNet.Active && _player.KillTimer < 0 && LivingOthers().Count > 0;

    public bool Spectating => _specCam != null;

    int SlotOf(PlayerController p)
    {
        if (p == _player) return CoopNet.MySlot;
        foreach (var r in _remotes.Values) if (r.Pc == p) return r.Slot;
        foreach (var (slot, g) in _ghosts) if (g == p) return slot;
        return p.Slot;
    }

    void SpectateTick()
    {
        if (!CoopNet.Active) return;
        ReviveTestTick();
        // --nethostdie=N (test): the host's own player dies at frame N
        if (CoopNet.IsHost && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--nethostdie=")) is { } hd && _frames == int.Parse(hd[13..]) && _player.KillTimer >= 0) _player.Kill("The host died in a test.");
        if (_player.KillTimer >= 0) ReviveHintTick();
        if (_player.KillTimer >= 0 || _player.KillTimer > -360) { if (_player.KillTimer >= 0) StopSpectating(); return; }
        var living = LivingOthers();
        if (living.Count == 0)
        {
            // everyone's dead: the game's over - the death menu, as in single player
            if (Spectating) { StopSpectating(); GD.Print("[net] everyone is dead"); }
            return;
        }
        if (!Spectating) { StartSpectating(); _specFrames = 0; }
        if (CmdArgs.All.Contains("--netspecfps") && _specFrames % 60 == 30) GD.Print($"[net] spectating fps {Engine.GetFramesPerSecond()} far {_specCam!.Far:0}");   // test
        if (++_specFrames == 140 && CmdArgs.All.FirstOrDefault(a => a.StartsWith("--netshot-spec=")) is { } shot) GetViewport().GetTexture().GetImage().SavePng(shot[15..]);   // test
        if (_specTarget == null || !living.Contains(_specTarget)) _specTarget = living[0];
        MatchPlayerCam();
        FollowTarget(_specTarget);
        _player.Spectating = true;
        string name = CoopNet.I?.NameOf(SlotOf(_specTarget)) ?? "a teammate";
        _specLabel!.Text = $"YOU DIED\nspectating {name}" + (living.Count > 1 ? "   (click: next player)" : "") + "\nA teammate can revive you with SCP-500-01 or SCP-006\nEsc: menu";
    }

    void StartSpectating()
    {
        _specCam = new Camera3D { Name = "SpectatorCam", Near = 0.05f };
        MatchPlayerCam();
        AddChild(_specCam);
        _specCam.GlobalPosition = _player.Camera.GlobalPosition;
        _specCam.MakeCurrent();
        _specLayer = new CanvasLayer { Layer = 50 };
        AddChild(_specLayer);
        _specLabel = new Label { AnchorLeft = 0, AnchorRight = 1, AnchorTop = 0.74f, AnchorBottom = 0.74f, HorizontalAlignment = HorizontalAlignment.Center };
        _specLabel.AddThemeFontSizeOverride("font_size", 22);
        _specLabel.AddThemeColorOverride("font_color", new Color(0.85f, 0.85f, 0.85f));
        _specLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _specLabel.AddThemeConstantOverride("outline_size", 6);
        _specLayer.AddChild(_specLabel);
        if (_pause is { Death: true } && _pause.Open) _pause.Toggle();
        Input.MouseMode = Input.MouseModeEnum.Captured;
        GD.Print("[net] dead: spectating");
    }

    /// <summary>The spectator camera sees as the player's own does: the same fog distance (user 2026-12-21: spectating
    /// cost most of the frame rate - its default 4000 m far made VisualStreamer show the whole facility, "fog off"),
    /// field of view, layers and environment.</summary>
    void MatchPlayerCam()
    {
        if (_specCam == null || !IsInstanceValid(_player.Camera)) return;
        var pc = _player.Camera;
        _specCam.Far = pc.Far;
        _specCam.Fov = pc.Fov;
        _specCam.CullMask = pc.CullMask;
        _specCam.Environment = pc.Environment;
        _specCam.Attributes = pc.Attributes;
    }

    void StopSpectating()
    {
        if (!Spectating) return;
        _specCam!.QueueFree(); _specCam = null;
        _specLayer?.QueueFree(); _specLayer = null; _specLabel = null;
        _specTarget = null;
        _player.Spectating = false;
        if (IsInstanceValid(_player.Camera)) _player.Camera.MakeCurrent();
    }

    /// <summary>Over their shoulder: 2.2 m behind and above the head, pulled in where a wall's in the way.</summary>
    void FollowTarget(PlayerController t)
    {
        var head = t.Camera.GlobalPosition;
        var back = new Vector3(Mathf.Sin(t.Rotation.Y), 0, Mathf.Cos(t.Rotation.Y));   // behind them (they face -Z)
        var want = head + back * 2.2f + Vector3.Up * 0.5f;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(Ray.Q(head, want, 1));
        if (hit.Count > 0) want = head + (((Vector3)hit["position"]) - head) * 0.85f;
        _specCam!.GlobalPosition = _specCam.GlobalPosition.Lerp(want, 0.25f);
        if (_specCam.GlobalPosition.DistanceSquaredTo(head) > 0.01f) _specCam.LookAt(head, Vector3.Up);
    }

    /// <summary>From _UnhandledInput: a spectator's click (next player) and Esc (the menu); true = used.</summary>
    bool SpectateInput(InputEvent e)
    {
        if (!Spectating) return false;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _pause?.Open != true)
        {
            var living = LivingOthers();
            if (living.Count > 1) { int i = _specTarget == null ? -1 : living.IndexOf(_specTarget); _specTarget = living[(i + 1) % living.Count]; }
            GetViewport().SetInputAsHandled();
            return true;
        }
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape, Echo: false } && _pause != null)
        {
            _pause.Toggle();
            GetViewport().SetInputAsHandled();
            return true;
        }
        return false;
    }
}
