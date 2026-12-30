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

    /// <summary>Does it hit anything? Its answer is an engine object that .NET must otherwise finalise later: thousands a second made
    /// the collector's pauses 15-20 ms (2026-12-29). For anything asked every tick use these two, not IntersectRay.</summary>
    public static bool Hits(PhysicsDirectSpaceState3D sp, Vector3 from, Vector3 to, uint mask = uint.MaxValue, Godot.Collections.Array<Rid>? exclude = null)
    { using var h = sp.IntersectRay(Q(from, to, mask, exclude)); return h.Count > 0; }
    static readonly Variant KPos = "position", KNormal = "normal";
    /// <summary>Where it hits, and the way that surface faces.</summary>
    public static bool Hit(PhysicsDirectSpaceState3D sp, Vector3 from, Vector3 to, out Vector3 at, out Vector3 normal, uint mask = uint.MaxValue, Godot.Collections.Array<Rid>? exclude = null)
    { using var h = sp.IntersectRay(Q(from, to, mask, exclude)); if (h.Count == 0) { at = to; normal = default; return false; } at = (Vector3)h[KPos]; normal = (Vector3)h[KNormal]; return true; }

    public static PhysicsRayQueryParameters3D Q(Vector3 from, Vector3 to, uint collisionMask = uint.MaxValue, Godot.Collections.Array<Rid>? exclude = null)
    {
        var q = _q ??= new PhysicsRayQueryParameters3D();
        q.From = from; q.To = to; q.CollisionMask = collisionMask;
        if (exclude != null) { q.Exclude = exclude; System.GC.KeepAlive(exclude); _excluding = true; }   // (kept: Core/MeshArrays.cs)
        else if (_excluding) { q.Exclude = NoExclude; _excluding = false; }
        return q;
    }
}
