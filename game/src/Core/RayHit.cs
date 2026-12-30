using Godot;

namespace ScpcbD;   // (here so every file sees the extensions)

/// <summary>What a ray hit, copied out of the engine's answer. The answer itself is an engine object .NET would have to
/// finalise later (tens of thousands between collections: 15-20 ms pauses, 2026-12-29), so it's let go of at once.
/// Reads like the answer did: Count, ["position"], ["normal"]. For the collider use IntersectRay itself, with 'using'.</summary>
public readonly struct RayHit
{
    public readonly int Count; public readonly Vector3 Position, Normal;
    public RayHit(int n, Vector3 p, Vector3 nn) { Count = n; Position = p; Normal = nn; }
    public Vector3 this[string key] => key switch { "position" => Position, "normal" => Normal, _ => throw new System.ArgumentException("RayHit has no " + key) };
}

public static class RayCasts
{
    static readonly Variant KPos = "position", KNormal = "normal";
    public static RayHit Cast(this PhysicsDirectSpaceState3D sp, PhysicsRayQueryParameters3D q)
    { using var h = sp.IntersectRay(q); return h.Count == 0 ? default : new RayHit(h.Count, (Vector3)h[KPos], (Vector3)h[KNormal]); }
    public static bool CastHits(this PhysicsDirectSpaceState3D sp, PhysicsRayQueryParameters3D q) { using var h = sp.IntersectRay(q); return h.Count > 0; }
    public static bool CastClear(this PhysicsDirectSpaceState3D sp, PhysicsRayQueryParameters3D q) { using var h = sp.IntersectRay(q); return h.Count == 0; }
}

/// <summary>Godot's names (StringName) for shader parameters, actions and metadata, each made once: a literal passed straight
/// in makes a new engine string at every call, which .NET must then finalise (2026-12-29).</summary>
public static class Sn
{
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, StringName> Known = new();
    public static StringName Of(string s) => Known.TryGetValue(s, out var n) ? n : Known.GetOrAdd(s, static k => new StringName(k));
}
