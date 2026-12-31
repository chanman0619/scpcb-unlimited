using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>
/// The arms of SCP-197's ivy (user 2026-12-30): nine leafy runners that come down off the wall, along the floor, and wind themselves round a body from the ankles up. The shape is made in the
/// vertex shader from where the body is, how far they have grown (0.45: at the feet; 1: up over the head) and a phase each, so following somebody costs nothing.
/// </summary>
public sealed class IvyVines
{
    const int Runners = 9, Rings = 72, Sides = 7, LeavesEach = 84;
    const string Code = @"shader_type spatial; render_mode cull_disabled;
uniform vec3 body; uniform float grow = 0.0; uniform vec3 out_dir = vec3(0.0, 0.0, -1.0); uniform float a0 = 0.0; uniform float turns = 2.5; uniform float high = 1.5; uniform float tight = 1.0; uniform float t = 0.0; uniform float floor_y = 0.0;
varying float leaf; varying float along;
vec3 coil(float u){ float a = a0 + u * turns * TAU; float r = mix(0.31, 0.25, smoothstep(0.0, 0.25, u)) * tight; r = mix(r, 0.2 * tight, smoothstep(0.8, 1.0, u)); return body + vec3(cos(a) * r, 0.05 + u * high, sin(a) * r); }
vec3 path(float s){
  vec3 p; if (s < 0.45) { float u = s / 0.45; vec3 e = coil(0.0); float d = length(e); vec3 p1 = out_dir * min(0.25, d * 0.3); p1.y = mix(0.0, floor_y, 0.85) ; vec3 p2 = mix(p1, e, 0.6); p2.y = floor_y + 0.04 + 0.1 * abs(sin(a0 * 3.0)); vec3 side = cross(out_dir, vec3(0.0, 1.0, 0.0)); float v = 1.0 - u; p = 3.0 * v * v * u * p1 + 3.0 * v * u * u * p2 + u * u * u * e; p += side * sin(u * PI) * sin(u * 7.0 + a0 * 5.0 + t * 1.3) * 0.07; p.y = max(p.y, floor_y + 0.02); }
  else p = coil((s - 0.45) / 0.55);
  return p; }
void vertex(){
  float s = min(UV.x, grow); vec3 p = path(s), q = path(s + 0.004), tn = q - p; tn = length(tn) > 0.00001 ? normalize(tn) : vec3(0.0, 1.0, 0.0); vec3 sd = normalize(cross(tn, vec3(0.013, 1.0, 0.02))), up = cross(sd, tn);
  float tip = smoothstep(0.0, 0.1, grow - UV.x) * step(0.004, grow); leaf = COLOR.r; along = UV.x; float open = leaf > 0.5 ? smoothstep(0.03, 0.16, grow - UV.x) : tip;
  if (leaf > 0.5) { float w = sin(t * 5.0 + UV.x * 60.0) * 0.12; sd = normalize(sd + up * w); }
  vec3 o = VERTEX * open; VERTEX = p + sd * o.x + up * o.y + tn * o.z; NORMAL = normalize(sd * NORMAL.x + up * NORMAL.y + tn * NORMAL.z);
}
void fragment(){ if (leaf > 0.5) { ALBEDO = mix(vec3(0.028, 0.095, 0.024), vec3(0.075, 0.2, 0.045), UV.y) * (0.75 + 0.5 * fract(along * 91.0)); ROUGHNESS = 0.75; } else { ALBEDO = mix(vec3(0.075, 0.05, 0.028), vec3(0.09, 0.15, 0.04), smoothstep(0.3, 1.0, along)); ROUGHNESS = 0.95; } SPECULAR = 0.2; if (!FRONT_FACING) NORMAL = -NORMAL; }";
    static Shader? _sh; static readonly ArrayMesh?[] _mesh = new ArrayMesh?[Runners];
    readonly Node3D _n; readonly List<(MeshInstance3D n, ShaderMaterial m, Vector3 at)> _r = new(); float _t;
    public float Grow; public bool Alive => GodotObject.IsInstanceValid(_n);

    static ArrayMesh Runner(int k)
    {
        if (_mesh[k] is { } done) return done; var rng = new System.Random(970 + k); float R() => (float)rng.NextDouble(); var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var c = new List<Color>(); var ix = new List<int>();
        for (int i = 0; i <= Rings; i++) { float s = i / (float)Rings, r = 0.026f * (1 - 0.6f * s) * (0.85f + 0.3f * R()); for (int j = 0; j <= Sides; j++) { float a = j * Mathf.Tau / Sides; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); v.Add(d * r); n.Add(d); u.Add(new Vector2(s, 0)); c.Add(Colors.Black); if (i < Rings && j < Sides) { int q = i * (Sides + 1) + j; ix.AddRange(new[] { q, q + Sides + 1, q + 1, q + 1, q + Sides + 1, q + Sides + 2 }); } } }
        for (int i = 0; i < LeavesEach; i++)
        {
            // an ivy leaf: three points, folded down the middle
            float s = 0.04f + 0.95f * Mathf.Pow((i + R() * 0.8f) / LeavesEach, 0.72f), a = R() * Mathf.Tau, z = 0.085f + 0.055f * R(); var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var f = (o + new Vector3(0, 0, 0.5f + 0.5f * R())).Normalized(); var x = f.Cross(o).Normalized(); var y = x.Cross(f).Normalized(); int b = v.Count;
            foreach (var (px, py, lift) in new[] { (0f, 0f, 0f), (0.38f, 0.02f, 0.1f), (0.55f, 0.42f, 0.16f), (0.24f, 0.55f, 0.07f), (0f, 1.05f, -0.1f), (-0.24f, 0.55f, 0.07f), (-0.55f, 0.42f, 0.16f), (-0.38f, 0.02f, 0.1f), (0f, 0.45f, -0.02f) }) { v.Add(o * 0.012f + (x * px + f * py + y * lift) * z); n.Add((y + x * px * -0.6f).Normalized()); u.Add(new Vector2(s, py)); c.Add(Colors.Red); }
            for (int j = 0; j < 8; j++) ix.AddRange(new[] { b + 8, b + j, b + (j + 1) % 8 });
        }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.Normal] = n.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = u.ToArray(); arr[(int)Mesh.ArrayType.Color] = c.ToArray(); arr[(int)Mesh.ArrayType.Index] = ix.ToArray();
        var m = new ArrayMesh(); m.AddArrays(Mesh.PrimitiveType.Triangles, arr); return _mesh[k] = m;
    }
    /// <summary>Made ready while the map loads.</summary>
    public static void Warm() { for (int k = 0; k < Runners; k++) Runner(k); _sh ??= new Shader { Code = Code }; }

    /// <summary>One runner not grown at all: the shader is made ready with the room.</summary>
    public static void Ready(Node3D room, Vector3 at) { Warm(); room.AddChild(new MeshInstance3D { Name = "IvyReady", Mesh = Runner(0), MaterialOverride = new ShaderMaterial { Shader = _sh }, Position = at }); }

    /// <param name="wall">The spot on the wall by the body, at the floor (world).</param><param name="outward">Out of the wall (world).</param>
    public IvyVines(Node3D parent, Vector3 wall, Vector3 outward)
    {
        Warm(); _n = new Node3D { Name = "IvyVines", TopLevel = true }; parent.AddChild(_n); _n.GlobalTransform = new Transform3D(Basis.Identity, wall); var side = outward.Cross(Vector3.Up).Normalized();
        for (int k = 0; k < Runners; k++)
        {
            float x = (k - (Runners - 1) / 2f) * 0.24f, y = 0.35f + 1.5f * (k * 0.618f % 1); var at = side * x + Vector3.Up * y; var m = new ShaderMaterial { Shader = _sh }; m.SetShaderParameter("out_dir", outward); m.SetShaderParameter("a0", k * 2.4f); m.SetShaderParameter("turns", (k % 2 == 0 ? 1 : -1) * (1.7f + 0.22f * (k % 5))); m.SetShaderParameter("high", 1.25f + 0.07f * k); m.SetShaderParameter("tight", 0.92f + 0.05f * (k % 4)); m.SetShaderParameter("floor_y", -y);
            var q = new MeshInstance3D { Mesh = Runner(k), MaterialOverride = m, Position = at, CustomAabb = new Aabb(new Vector3(-4, -3, -4), new Vector3(8, 6, 8)) }; _n.AddChild(q); _r.Add((q, m, at));
        }
    }
    public void Set(Vector3 feet, float dt) { if (!Alive) return; _t += dt; var o = _n.GlobalPosition; int k = 0; foreach (var (_, m, at) in _r) { m.SetShaderParameter("body", feet - o - at); m.SetShaderParameter("grow", Mathf.Clamp(Grow * (1.05f - 0.018f * (k++ * 5 % Runners)), 0, 1)); m.SetShaderParameter("t", _t); } }
    public void Free() { if (Alive) _n.QueueFree(); }
}
