using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// People and SCPs seen through walls (SCP-195, user 2026-12-30): the edge of the whole body drawn in one colour, a faint fill inside it, over everything. The body's own meshes wear it
/// as an overlay, so it moves as they do: the first pass marks the body in the stencil, the second draws it again a few pixels wider, but only outside that mark.
/// Class-D orange, scientists light blue, guards and MTF dark blue, SCPs red.
/// </summary>
public static class BodyOutline
{
    const float Far = 56;   // as far as the camera sees with night vision on
    static readonly Color ClassD = new(1f, 0.46f, 0.05f), Scientist = new(0.42f, 0.82f, 1f), Security = new(0.06f, 0.16f, 0.95f), Scp = new(1f, 0.05f, 0.04f);
    const string Fill = @"shader_type spatial; render_mode unshaded, depth_test_disabled, depth_draw_never, cull_back, shadows_disabled, fog_disabled, blend_mix; stencil_mode write, compare_always, 5;
uniform vec3 tint : source_color; uniform float k = 1.0; void fragment(){ ALBEDO = tint; ALPHA = 0.06 * k; }";
    const string Edge = @"shader_type spatial; render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, blend_mix; stencil_mode read, compare_not_equal, 5;
uniform vec3 tint : source_color; uniform float k = 1.0; uniform float px = 2.6;
void vertex(){ vec4 c = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0); vec2 n = (PROJECTION_MATRIX * vec4(normalize(MODELVIEW_NORMAL_MATRIX * NORMAL), 0.0)).xy * VIEWPORT_SIZE; float l = length(n); if (l > 0.0001) c.xy += n / l * px * 2.0 / VIEWPORT_SIZE * c.w; POSITION = c; }
void fragment(){ ALBEDO = tint * 1.5; ALPHA = k; }";
    static Shader? _fill, _edge; static readonly Dictionary<Color, ShaderMaterial> _mats = new();
    sealed class Body { public Node3D N = null!; public ShaderMaterial M = null!; public MeshInstance3D[] Parts = System.Array.Empty<MeshInstance3D>(); public bool Seen; }
    static readonly Dictionary<ulong, Body> _bodies = new(); static float _next;
    public static int Count => _bodies.Count; public static string Colours => string.Join(" ", _bodies.Values.GroupBy(b => b.M).Select(g => (g.Key == Of(ClassD) ? "orange" : g.Key == Of(Scientist) ? "lightblue" : g.Key == Of(Security) ? "darkblue" : "red") + ":" + g.Count()));

    static ShaderMaterial Of(Color c)
    {
        if (_mats.TryGetValue(c, out var m)) return m; _fill ??= new Shader { Code = Fill }; _edge ??= new Shader { Code = Edge };
        var e = new ShaderMaterial { Shader = _edge, RenderPriority = 101 }; e.SetShaderParameter("tint", c); m = new ShaderMaterial { Shader = _fill, RenderPriority = 100, NextPass = e }; m.SetShaderParameter("tint", c); return _mats[c] = m;
    }
    /// <summary>Everybody alive, and which colour they go under.</summary>
    static IEnumerable<(Node3D n, Color c)> All(Annex a, PlayerController me)
    {
        foreach (var h in NpcHuman.All) if (GodotObject.IsInstanceValid(h) && !h.IsDead && !h.Vanished) yield return (h, h.WearsScp || h.DisplayName.StartsWith("SCP-") ? Scp : h.Type switch { NpcHuman.Kind.Guard => Security, NpcHuman.Kind.Clerk => Scientist, _ => ClassD });
        foreach (var m in NpcMtf.All) if (GodotObject.IsInstanceValid(m) && !m.IsDead) yield return (m, Security);
        foreach (var p in Players.All) if (p != me && p.KillTimer >= 0) yield return (p, ClassD);
        foreach (var m in AnnexVoid.Monsters(a)) yield return (m, Scp); foreach (var t in NpcHuman.AnnexThreats) if (GodotObject.IsInstanceValid(t.Node)) yield return (t.Node, Scp); foreach (var (n, _) in NavMarks.Shown()) yield return (n, Scp);
    }
    /// <summary>Each frame, with how strongly they show (0: put away).</summary>
    public static void Show(Annex a, PlayerController? me, float k, float dt)
    {
        if (k <= 0.01f || me == null) { if (_bodies.Count > 0) Clear(); return; } foreach (var m in _mats.Values) { m.SetShaderParameter("k", k); ((ShaderMaterial)m.NextPass).SetShaderParameter("k", k); }
        if ((_next -= dt) > 0) return; _next = 0.4f; foreach (var b in _bodies.Values) b.Seen = false; var at = me.GlobalPosition;
        foreach (var (n, c) in All(a, me))
        {
            if (!n.IsInsideTree() || !n.IsVisibleInTree() || n.GlobalPosition.DistanceTo(at) > Far) continue; ulong id = n.GetInstanceId(); var m = Of(c); if (!_bodies.TryGetValue(id, out var b)) _bodies[id] = b = new Body { N = n, M = m }; else if (b.Seen) continue; b.Seen = true;
            if (b.M != m) { Off(b); b.M = m; } b.Parts = n.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(x => x.Mesh != null && (x.Layers & AnnexHeldView.ViewLayer) == 0).ToArray(); foreach (var x in b.Parts) if (x.MaterialOverlay == null) x.MaterialOverlay = m;
        }
        foreach (var (id, b) in _bodies.Where(x => !x.Value.Seen).ToList()) { Off(b); _bodies.Remove(id); }
    }
    static void Off(Body b) { foreach (var x in b.Parts) if (GodotObject.IsInstanceValid(x) && x.MaterialOverlay == b.M) x.MaterialOverlay = null; }
    public static void Clear() { foreach (var b in _bodies.Values) Off(b); _bodies.Clear(); _next = 0; }
    /// <summary>Made ready while the map loads.</summary>
    public static void Warm() { _bodies.Clear(); _next = 0; foreach (var c in new[] { ClassD, Scientist, Security, Scp }) Of(c); }
    /// <summary>A speck that can't be seen, wearing the same shaders: they're made ready with the room, not at the first bottle.</summary>
    public static void Ready(Node3D room, Vector3 at)
    {
        Warm(); var m = (ShaderMaterial)Of(Scp).Duplicate(); var e = (ShaderMaterial)m.NextPass.Duplicate(); m.NextPass = e; m.SetShaderParameter("k", 0f); e.SetShaderParameter("k", 0f);
        room.AddChild(new MeshInstance3D { Name = "OutlineReady", Mesh = new BoxMesh { Size = Vector3.One * 0.004f }, MaterialOverlay = m, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}
