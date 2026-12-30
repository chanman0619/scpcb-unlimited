using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// What is seen through SCP-133's holes (user 2026-12-25: "holes should be able to be looked thru as well"). The nearest few holes in
/// view each get a camera whose near plane lies on the wall's far face and whose off-axis frustum just covers the hole, drawn on a disc
/// over the hole's black one. The wall is taken as at most <see cref="Bore"/> thick: 5 cm across and 40 cm deep, a true bore shows next
/// to nothing from where a player can stand. Runs on every machine for its own eyes; the holes themselves are left alone, so nothing of
/// this is sent to anybody.
/// </summary>
public partial class AnnexHoleView : Node
{
    const int Pool = 8; const float Range = 3.5f, Bore = 0.04f, R = 0.025f;
    /// <summary>Every open end here now: +z out of the wall, and how thick the wall is.</summary>
    public System.Func<IEnumerable<(Node3D end, float thick)>> Ends = null!;
    sealed class Slot { public SubViewport Vp = null!; public Camera3D Cam = null!; public MeshInstance3D Disc = null!; public ShaderMaterial Mat = null!; public Node3D? At; }
    readonly List<Slot> _slots = new();
    public int Live => _slots.Count(s => s.At != null);
    public static int LastLive;   // test

    const string Code = @"shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
uniform sampler2D view : source_color, filter_linear, repeat_disable;
uniform vec2 eye; uniform float k = 1.1; uniform float r = 0.025;
void fragment() {
	vec2 p = (UV - 0.5) * 2.0 * r; p.y = -p.y;
	if (length(p) > r) discard;
	vec2 q = eye + (p - eye) * k;               // where the same line of sight leaves the wall
	vec3 c = texture(view, UV).rgb;
	if (length(q) > r) {
		vec2 d = q - p; float a = dot(d, d), b = dot(p, d), s = (-b + sqrt(max(b * b - a * (dot(p, p) - r * r), 0.0))) / max(a, 1e-9);
		c = vec3(0.10, 0.10, 0.105) * mix(1.0, 0.35, clamp(s, 0.0, 1.0)) * (0.88 + 0.12 * sin(s * 60.0));   // the bore, with its tool marks
	}
	ALBEDO = c;
}";

    public AnnexHoleView() { Name = "HoleView133"; ProcessPriority = int.MaxValue - 1; }   // (after the camera has moved)

    Slot New(Shader sh)
    {
        var s = new Slot { Vp = new SubViewport { Size = new Vector2I(320, 320), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Msaa3D = Viewport.Msaa.Disabled } };
        AddChild(s.Vp); s.Cam = new Camera3D { Projection = Camera3D.ProjectionType.Frustum, KeepAspect = Camera3D.KeepAspectEnum.Height, Current = true }; s.Vp.AddChild(s.Cam);
        s.Mat = new ShaderMaterial { Shader = sh }; s.Mat.SetShaderParameter(Sn.Of("view"), s.Vp.GetTexture()); s.Mat.SetShaderParameter(Sn.Of("r"), R);
        s.Disc = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * R * 2 }, MaterialOverride = s.Mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; AddChild(s.Disc);
        _slots.Add(s); return s;
    }

    public override void _Process(double delta)
    {
        var main = GetViewport()?.GetCamera3D(); if (main == null) return;
        var eye = main.GlobalPosition; List<(Node3D n, float t, float d)>? near = null;
        if (!AnnexPeek.Looking)
            foreach (var (n, t) in Ends())
            {
                if (!IsInstanceValid(n) || !n.IsInsideTree()) continue;
                float d = n.GlobalPosition.DistanceTo(eye); if (d > Range || !n.IsVisibleInTree() || (eye - n.GlobalPosition).Dot(n.GlobalBasis.Z) < 0.02f || !main.IsPositionInFrustum(n.GlobalPosition)) continue;
                (near ??= new()).Add((n, t, d));
            }
        LastLive = Mathf.Min(Pool, near?.Count ?? 0);
        if (near == null) { foreach (var s in _slots) Off(s); return; }
        if (near.Count > Pool) { near.Sort((a, b) => a.d.CompareTo(b.d)); near.RemoveRange(Pool, near.Count - Pool); }
        // a hole keeps its camera from frame to frame
        foreach (var s in _slots) if (s.At != null && !near.Exists(x => x.n == s.At)) Off(s);
        foreach (var (n, t, _) in near)
        {
            var s = _slots.Find(x => x.At == n) ?? _slots.Find(x => x.At == null) ?? New(_slots.Count > 0 ? _slots[0].Mat.Shader : new Shader { Code = Code });
            s.At = n; Aim(s, main, n.GlobalTransform.Orthonormalized(), t);
        }
    }

    static void Off(Slot s) { if (s.At == null && !s.Disc.Visible) return; s.At = null; s.Disc.Visible = false; s.Vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled; }

    static void Aim(Slot s, Camera3D main, Transform3D hole, float thick)
    {
        hole.Origin += hole.Basis.Z * 0.0056f;   // (just off the black disc and its lip)
        var e = hole.AffineInverse() * main.GlobalPosition; float d = Mathf.Max(e.Z, 0.02f), bore = Mathf.Min(thick, Bore), near = d + bore + 0.008f, k = near / d;
        s.Disc.GlobalTransform = hole; s.Disc.Visible = true;
        // the eye moved in by the part of the wall that is left out; the near plane is then just past the far face
        s.Cam.GlobalTransform = new Transform3D(hole.Basis, hole * new Vector3(e.X, e.Y, d - (thick - bore)));
        s.Cam.Near = near; s.Cam.Far = Mathf.Max(main.Far, near + 1); s.Cam.Size = R * 2 * k; s.Cam.FrustumOffset = new Vector2(-e.X, -e.Y) * k;
        s.Cam.Environment = main.Environment; s.Cam.Attributes = main.Attributes; s.Cam.CullMask = main.CullMask & ~AnnexHeldView.ViewLayer;
        s.Mat.SetShaderParameter(Sn.Of("eye"), new Vector2(e.X, e.Y)); s.Mat.SetShaderParameter(Sn.Of("k"), (d + bore) / d);
        s.Vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }
}
