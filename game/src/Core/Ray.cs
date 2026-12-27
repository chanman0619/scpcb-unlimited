using Godot;

namespace ScpcbD.Core;

/// <summary>
/// Drop-in for PhysicsRayQueryParameters3D.Create that reuses one query object per thread instead of creating a
/// GodotObject per raycast (each new one is a managed wrapper the GC and Godot's disposables tracker must clean up;
/// at hundreds of rays a second that was a steady source of GC pauses). Use the result immediately: the next call
/// overwrites it.
/// </summary>
public static class Ray
{
    [System.ThreadStatic] static PhysicsRayQueryParameters3D? _q;
    [System.ThreadStatic] static bool _excluding;
    static readonly Godot.Collections.Array<Rid> NoExclude = new();

    public static PhysicsRayQueryParameters3D Q(Vector3 from, Vector3 to, uint collisionMask = uint.MaxValue, Godot.Collections.Array<Rid>? exclude = null)
    {
        var q = _q ??= new PhysicsRayQueryParameters3D();
        q.From = from; q.To = to; q.CollisionMask = collisionMask;
        if (exclude != null) { q.Exclude = exclude; System.GC.KeepAlive(exclude); _excluding = true; }   // (kept: Core/MeshArrays.cs)
        else if (_excluding) { q.Exclude = NoExclude; _excluding = false; }
        return q;
    }
}
