using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-189 on somebody's head: hair that isn't, and that moves. Grown to the measure of the head it's for (LeaderMarks.AttachHat gives its corners), so the
/// same thing goes on the people, the players and a display head. One mesh and one shader; nothing here has to be run each tick.
/// </summary>
public static class AnnexHair
{
    static Shader? _shader; static readonly Color[] Shades = { new(0.055f, 0.045f, 0.04f), new(0.15f, 0.085f, 0.045f), new(0.27f, 0.12f, 0.055f), new(0.44f, 0.31f, 0.15f), new(0.33f, 0.32f, 0.3f) };
    // UV: which strand, and how far along it. 'grow': how much of it there is yet
    const string Code = @"shader_type spatial; render_mode cull_disabled;
uniform vec3 shade = vec3(0.1); uniform float grow = 1.0; uniform float seed = 0.0; uniform float unit = 1.0;
varying float vt; varying float vp;
void vertex(){
  float t = UV.y, ph = UV.x * 43.0 + seed, T = TIME; vt = t; vp = UV.x; float k = pow(t, 1.4);
  // each by itself, and slowly, all of them together: it looks round
  vec3 own = vec3(sin(T * 1.9 + ph + t * 4.5), 0.55 * sin(T * 1.4 + ph * 2.1 + t * 3.5), cos(T * 1.6 + ph * 1.7 + t * 5.0));
  float g = T * 0.42 + seed, wake = smoothstep(0.35, 0.95, sin(g)) , turn = sin(T * 0.31 + seed * 3.0);
  VERTEX += (own * 0.021 + vec3(turn * 0.03, 0.0, 0.0)) * k * unit + NORMAL_ROOT * wake * k * (0.035 + 0.03 * sin(ph)) * unit;
}
void fragment(){ if (vt > grow) discard; ALBEDO = shade * (0.65 + 0.7 * fract(vp * 17.31)) * (0.6 + 0.6 * vt); ROUGHNESS = 0.62; SPECULAR = 0.35; NORMAL = FRONT_FACING ? NORMAL : -NORMAL; }";

    public static Node3D? On(Node3D body, Vector3 forward, int seed, float grow = 1) => LeaderMarks.AttachHat(body, forward, (head, tall) => Make(head, tall, seed, grow));
    public static void Grow(Node3D? hair, float g) { if (hair != null && GodotObject.IsInstanceValid(hair) && hair.FindChild("Hair189", true, false) is MeshInstance3D m) (m.MaterialOverride as ShaderMaterial)!.SetShaderParameter("grow", g); }

    /// <summary>The hair for a head: its corners, x right, y up, -z front, from the eyes, in metres; and the height of the body it's on.</summary>
    public static Node3D Make(List<Vector3> head, float tall, int seed, float grow)
    {
        float s = tall / 1.72f, top = head.Max(p => p.Y); var up = head.Where(p => p.Y > -0.01f * s).ToList(); if (up.Count < 8) up = head; var c = new Vector3((up.Min(p => p.X) + up.Max(p => p.X)) / 2, top * 0.36f, (up.Min(p => p.Z) + up.Max(p => p.Z)) / 2); var rel = head.Select(p => p - c).ToArray(); var len = rel.Select(p => p.Length()).ToArray(); var rng = new Random(seed * 977 + 13);
        float mean = up.Average(p => (p - c).Length()); const int Dirs = 1250, Seg = 8, Sides = 3; var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var C = new List<Color>(); var I = new List<int>(); float R() => (float)rng.NextDouble();
        float Out(Vector3 d) { float r = 0; for (int i = 0; i < rel.Length; i++) { float dt = rel[i].Dot(d); if (dt > r && dt > 0.87f * len[i]) r = dt; } return Mathf.Min(r == 0 ? mean : r, mean * 1.45f); }
        static float Line(float front) => front > 0 ? Mathf.Lerp(0.1f, 0.5f, Mathf.Sqrt(front)) : Mathf.Lerp(0.12f, -0.38f, -front);
        // the short hairs underneath, close to the scalp
        const int Cu = 36, Cv = 12; for (int j = 0; j <= Cv; j++) for (int i = 0; i <= Cu; i++) { float a = i * Mathf.Tau / Cu; float f = Mathf.Clamp(-Mathf.Sin(a), -1, 1), y0 = Line(f) + 0.02f, y = Mathf.Lerp(1, y0, j / (float)Cv), h = Mathf.Sqrt(Mathf.Max(0, 1 - y * y)); var d = new Vector3(h * Mathf.Cos(a), y, h * Mathf.Sin(a)); V.Add(c + d * (Out(d.Normalized()) + (j == Cv ? -0.002f : 0.0035f) * s)); N.Add(d); U.Add(new Vector2(i * 7 % Cu / (float)Cu, 0)); C.Add(new Color(0.5f, 0.5f, 0.5f)); if (i < Cu && j < Cv) { int o = j * (Cu + 1) + i; I.AddRange(new[] { o, o + 1, o + Cu + 1, o + 1, o + Cu + 2, o + Cu + 1 }); } }
        for (int k = 0; k < Dirs; k++)
        {
            float y = 1 - 2 * (k + 0.5f) / Dirs, a = k * 2.39996f + 0.2f * R(), h = Mathf.Sqrt(1 - y * y); var d = new Vector3(h * Mathf.Cos(a), y, h * Mathf.Sin(a)); float front = Mathf.Clamp(-d.Z / Mathf.Max(h, 0.2f), -1, 1);
            // the hairline: high over the face, low at the back; over the ears at the sides
            if (y < Line(front)) continue; float r = Out(d);
            var p = c + d * (r - 0.004f * s); float L = (0.085f + 0.07f * R()) * s * (y > 0.8f ? 1.15f : 1), step = L / Seg, id = R(); var flat = (d with { Y = 0 }).LengthSquared() < 0.05f ? new Vector3(R() - 0.5f, 0, 0.3f + R()).Normalized() : (d with { Y = 0 }).Normalized(); if (front > 0.3f && y > 0.4f) flat = (flat + new Vector3((d.X >= 0 ? 1 : -1) * 1.1f, 0, 0.9f)).Normalized();   // (off the face, to the sides)
            var dir = d; int b0 = V.Count; float curl = (R() - 0.5f) * 0.9f; for (int j = 0; j <= Seg; j++)
            {
                float t = j / (float)Seg; if (j > 0) { var fall = (Vector3.Down * (0.7f + 1.5f * t) + flat * Mathf.Lerp(0.8f, 0.05f, t) + d.Cross(Vector3.Up) * curl * Mathf.Sin(t * 5)).Normalized(); dir = dir.Lerp(fall, 0.55f).Normalized(); p += dir * step; var o = p - c; float min = Out(o.Normalized()) + (0.002f + 0.011f * id) * s; if (o.Length() < min) p = c + o.Normalized() * min; }
                var x = dir.Cross(Mathf.Abs(dir.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(); var z = dir.Cross(x); float w = (0.0036f - 0.0026f * t * t) * s; for (int q = 0; q < Sides; q++) { float b = q * Mathf.Tau / Sides; var n = x * Mathf.Cos(b) + z * Mathf.Sin(b); V.Add(p + n * w); N.Add(n); U.Add(new Vector2(id, t)); C.Add(new Color(d.X * 0.5f + 0.5f, d.Y * 0.5f + 0.5f, d.Z * 0.5f + 0.5f)); }
                if (j > 0) for (int q = 0; q < Sides; q++) { int a0 = b0 + (j - 1) * Sides + q, a1 = b0 + (j - 1) * Sides + (q + 1) % Sides; I.AddRange(new[] { a0, a0 + Sides, a1, a1, a0 + Sides, a1 + Sides }); }
            }
        }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = V.ToArray(); arr[(int)Mesh.ArrayType.Normal] = N.ToArray(); arr[(int)Mesh.ArrayType.TexUV] = U.ToArray(); arr[(int)Mesh.ArrayType.Color] = C.ToArray(); arr[(int)Mesh.ArrayType.Index] = I.ToArray(); var mesh = new ArrayMesh(); mesh.AddArrays(Mesh.PrimitiveType.Triangles, arr);
        var m = new ShaderMaterial { Shader = _shader ??= new Shader { Code = Code.Replace("NORMAL_ROOT", "(COLOR.rgb * 2.0 - 1.0)") } }; var sh = Shades[(seed & 0x7fffffff) % Shades.Length]; m.SetShaderParameter("shade", new Vector3(sh.R, sh.G, sh.B)); m.SetShaderParameter("grow", grow); m.SetShaderParameter("seed", (seed & 0xff) * 0.37f); m.SetShaderParameter("unit", s);
        var root = new Node3D(); root.AddChild(new MeshInstance3D { Name = "Hair189", Mesh = mesh, MaterialOverride = m, ExtraCullMargin = 0.12f, VisibilityRangeEnd = 40, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); return root;
    }

    /// <summary>The display head's own (AnnexModels22, "head189"), on its stand's origin.</summary>
    public static Node3D ForDisplay(int seed)
    {
        var eyes = new Vector3(0, 0.228f, -0.085f); var pts = new List<Vector3>(); for (int i = 0; i < 300; i++) { float y = 1 - 2 * (i + 0.5f) / 300, a = i * 2.39996f, h = Mathf.Sqrt(1 - y * y); pts.Add(new Vector3(h * Mathf.Cos(a) * 0.078f, 0.235f + y * 0.105f, 0.008f + h * Mathf.Sin(a) * 0.098f) - eyes); }
        var n = Make(pts, 1.72f, seed, 1); n.Position = eyes; return n;
    }
}
