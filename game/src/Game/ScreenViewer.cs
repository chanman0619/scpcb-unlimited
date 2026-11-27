using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;
using ScpcbD.World;

namespace ScpcbD.Game;

/// <summary>
/// UpdateScreens (MapSystem.bb) and SelectedScreen (Main.bb): the rmesh "screen" points are monitors
/// you can read. Within 1.2 of one in the player's room, with the camera's 1.2 pick on its 0.1
/// sphere, the hand shows; releasing the mouse opens GFX\screens\&lt;img&gt; (magenta masked, MenuScale)
/// over a half-dark screen with the game stopped, until the next click or right click.
/// Clicking one, or a security monitor (SelectedMonitor), is where Euclid saves.
/// </summary>
public partial class ScreenViewer : Control
{
    public PlayerController Player = null!;
    public Interaction Interaction = null!;
    public Facility Facility = null!;
    /// <summary>A screen or security monitor was clicked (Euclid saves here).</summary>
    public System.Action? OnSelect;

    public bool Open { get; private set; }
    public bool Aimed => _closest != null || _monitor != null;
    Marker3D? _closest;
    SecurityCam? _monitor;
    Texture2D? _img;
    bool _armed;
    const float K = Units.BlitzToMeters;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (GetTree().Paused) return;
        _closest = null; _monitor = null;
        var cam = Player.Camera;
        var space = cam.GetWorld3D().DirectSpaceState;
        var fwd = -cam.GlobalBasis.Z.Normalized();
        var room = Facility.PlayerRoom;
        if (room != null && Facility.RoomNodes.TryGetValue(room, out var node) && node.GetNodeOrNull("Entities") is { } ents)
            foreach (var m in ents.GetChildren().OfType<Marker3D>())
            {
                if ((string)m.GetMeta("kind", "") != "screen" || (string)m.GetMeta("path", "") == "" || m.Position == Vector3.Zero) continue;
                var at = m.GlobalPosition;
                if (Player.GlobalPosition.DistanceTo(at) / K >= 1.2f) continue;
                // EntityPick(Camera, 1.2) landing on its 0.1 pick sphere, before any wall
                var rel = (at - cam.GlobalPosition) / K;
                float along = rel.Dot(fwd);
                if (along <= 0 || along > 1.2f + 0.1f || (rel - fwd * along).Length() >= 0.1f) continue;
                var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(cam.GlobalPosition, cam.GlobalPosition + fwd * along * K, 1 | DoorNode.DoorLayer));
                if (hit.Count == 0) { _closest = m; break; }
            }
        if (_closest == null && GameSettings.LaunchDifficulty == 1)
            foreach (var sc in Facility.FindChildren("*", "", true, false).OfType<SecurityCam>())
            {
                if (!sc.ScreenOn || sc.ScreenGlobal is not { } at) continue;
                if (cam.GlobalPosition.DistanceTo(at) >= 1.0f * K || !cam.IsPositionInFrustum(at)) continue;
                var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(cam.GlobalPosition, at, 1));
                if (hit.Count == 0 || ((Vector3)hit["position"]).DistanceTo(at) < 0.1f * K) { _monitor = sc; break; }
            }
        Interaction.ScreenHand = (Node3D?)_closest ?? _monitor?.ScreenHolder;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Open)
        {
            if (e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Right }) { Close(); GetViewport().SetInputAsHandled(); }
            return;
        }
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (mb.Pressed) { _armed = _closest != null || _monitor != null; return; }
        if (!_armed) return;
        _armed = false;
        Activate();
    }

    /// <summary>The click on whatever is under the crosshair (also the --screentest hook).</summary>
    public void Activate()
    {
        if (_closest != null)
        {
            _img = TextureCache.LoadMasked(GamePaths.Resolve("GFX\\screens\\" + (string)_closest.GetMeta("path")), 255, 0, 255);
            Sfx.Play2D(this, @"SFX\Interact\Button.ogg");
            if (_img != null)
            {
                Open = true;
                GetTree().Paused = true;
                QueueRedraw();
            }
            OnSelect?.Invoke();
        }
        else if (_monitor != null) OnSelect?.Invoke();
    }

    void Close()
    {
        Open = false;
        _img = null;
        GetTree().Paused = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!Open || _img == null) return;
        var screen = GetViewportRect().Size;
        DrawRect(new Rect2(Vector2.Zero, screen), new Color(0, 0, 0, 0.5f)); // darkA 0.5
        var size = _img.GetSize() * (screen.Y / 1024f);
        DrawTextureRect(_img, new Rect2(screen / 2 - size / 2, size), false);
    }
}
