using Godot;
using ScpcbD.Core;

namespace ScpcbD.Player;

/// <summary>
/// First-person controller tuned to CB's MovePlayer (Main.bb): walk 0.015 Blitz units per
/// tick at 70 ticks/s, sprint x2.5, crouch halves speed and lowers the eye 0.3 units, and
/// speed eases with CurveValue(.., 20). Collider is CB's ellipsoid (r 0.15, half-height 0.30)
/// as a capsule. Press N to toggle noclip flying.
///
/// This is a local test controller. For multiplayer it becomes the client input side of a
/// server-authoritative player simulation.
/// </summary>
public partial class PlayerController : CharacterBody3D
{
    const float WalkSpeed = 0.015f * Units.TickRate * Units.BlitzToMeters; // m/s
    const float SprintMul = 2.5f;
    const float EyeHeight = 0.6f * Units.BlitzToMeters;   // above collider centre
    const float CrouchDrop = 0.3f * Units.BlitzToMeters;
    const float Gravity = 9.8f;

    public Camera3D Camera { get; private set; } = null!;
    public bool Noclip;

    CollisionShape3D _collider = null!;
    float _yaw, _pitch, _currSpeed, _crouch;
    Vector3 _moveDir;

    public override void _Ready()
    {
        var shape = new CapsuleShape3D { Radius = 0.15f * Units.BlitzToMeters, Height = 0.6f * Units.BlitzToMeters };
        _collider = new CollisionShape3D { Shape = shape };
        AddChild(_collider);
        CollisionLayer = 4; // players; rooms/props/doors are layer 1, button picks layer 2
        CollisionMask = 1;
        Camera = new Camera3D { Position = new Vector3(0, EyeHeight, 0), Near = 0.02f, Far = 120f, Fov = 74f, Current = true };
        AddChild(Camera);
        FloorMaxAngle = Mathf.DegToRad(55);
        FloorSnapLength = 0.3f;
    }

    public void Teleport(Vector3 feet, float yaw = 0)
    {
        GlobalPosition = feet + new Vector3(0, 0.3f * Units.BlitzToMeters + 0.05f, 0);
        _yaw = yaw; _pitch = 0; Velocity = Vector3.Zero;
        ApplyLook();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } && Input.MouseMode != Input.MouseModeEnum.Captured)
            Input.MouseMode = Input.MouseModeEnum.Captured;
        else if (e is InputEventKey { Pressed: true, Keycode: Key.Escape })
            Input.MouseMode = Input.MouseModeEnum.Visible;
        else if (e is InputEventMouseMotion mm && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            _yaw -= mm.Relative.X * 0.003f;
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * 0.003f, -1.5f, 1.5f);
            ApplyLook();
        }
        else if (e.IsActionPressed("noclip"))
        {
            Noclip = !Noclip;
            _collider.Disabled = Noclip;
        }
    }

    public void SetPitch(float radians) { _pitch = Mathf.Clamp(radians, -1.5f, 1.5f); ApplyLook(); }

    void ApplyLook()
    {
        Rotation = new Vector3(0, _yaw, 0);
        Camera.Rotation = new Vector3(_pitch, 0, 0);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        var input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        bool sprint = Input.IsActionPressed("sprint");
        bool crouch = Input.IsActionPressed("crouch");

        _crouch = Units.CurveValue(crouch ? 1f : 0f, _crouch, 10f);
        Camera.Position = new Vector3(0, EyeHeight - _crouch * CrouchDrop, 0);

        float target = input == Vector2.Zero ? 0 : WalkSpeed * (sprint && !crouch ? SprintMul : 1f) / (1f + _crouch);
        if (Noclip) target *= 3f;
        _currSpeed = Units.CurveValue(target, _currSpeed, 20f);

        var basis = Noclip ? Camera.GlobalBasis : GlobalBasis;
        if (input != Vector2.Zero)
        {
            var dir = basis * new Vector3(input.X, 0, input.Y);
            if (!Noclip) dir.Y = 0;
            _moveDir = dir.Normalized();
        }

        var v = _moveDir * _currSpeed;
        if (Noclip) { Velocity = v; GlobalPosition += v * dt; return; }

        v.Y = IsOnFloor() ? -0.1f : Velocity.Y - Gravity * dt;
        Velocity = v;
        MoveAndSlide();
    }
}
