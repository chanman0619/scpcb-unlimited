using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// A CB lever (leverbase.x + leverhandle.x at scale 0.03), ported from UpdateLever: grab the
/// handle within 0.8 units (pick 0.65 from the camera), drag the mouse to pitch it (clamped
/// +-80), let go and it settles to whichever end it is nearer; crossing 75 degrees clicks.
/// <see cref="On"/> is CB's return value (handle pitch &gt; 0).
/// </summary>
public partial class LeverNode : Node3D
{
    const float K = Units.BlitzToMeters;
    /// <summary>Handle pitch in Blitz degrees (positive = pulled down/on).</summary>
    public float Pitch;
    public float Yaw;
    public bool Locked;
    Node3D _handle = null!;
    public Node3D Handle => _handle;

    public bool On => Pitch > 0;

    public static LeverNode Create(System.Numerics.Vector3 blitzPos, float yaw, float pitch)
    {
        var l = new LeverNode { Pitch = pitch, Yaw = yaw, Name = "Lever" };
        l.Position = Units.FromBlitz(blitzPos.X, blitzPos.Y, blitzPos.Z);
        var b = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\leverbase.x")) ?? new Node3D();
        b.Scale = Vector3.One * 0.03f * K;
        b.Rotation = new Vector3(0, Mathf.DegToRad(yaw + 180), 0); // the base keeps the room's turn; the handle is turned -180
        l.AddChild(b);
        l._handle = ModelBuilder.Instantiate(GamePaths.Resolve("GFX\\map\\leverhandle.x")) ?? new Node3D();
        l._handle.Scale = Vector3.One * 0.03f * K;
        l.AddChild(l._handle);
        l.ApplyPose();
        return l;
    }

    /// <summary>Redraws the handle after Pitch was set from outside (a loaded save).</summary>
    public void Refresh() { if (_handle != null) ApplyPose(); }
    float _posed = float.NaN;
    void ApplyPose() { _posed = Pitch; _handle.Basis = ModelBuilder.BlitzEuler(Pitch, Yaw, 0).Scaled(Vector3.One * 0.03f * K); }

    /// <summary>One UpdateLever tick. <paramref name="grabbed"/>: the player holds this lever;
    /// <paramref name="mouseDy"/>: smoothed vertical mouse speed this tick.</summary>
    public void Tick(bool grabbed, bool mouseDown, float mouseDy, Vector3 camPos)
    {
        float prev = Pitch;
        float dist = camPos.DistanceTo(GlobalPosition) / K;
        if (dist < 8)
        {
            if (grabbed && !Locked)
            {
                Pitch = Mathf.Clamp(Pitch + Mathf.Clamp(mouseDy * 8, -30, 30), -80, 80);
                if ((Pitch > 75 && prev <= 75) || (Pitch < -75 && prev >= -75)) Sfx.Play3D(this, "SFX\\Interact\\LeverFlip.ogg", 1);
            }
            if (!mouseDown) Pitch = Units.CurveValue(Pitch > 0 ? 80 : -80, Pitch, 10);
        }
        if (Pitch != _posed) ApplyPose();
    }
}
