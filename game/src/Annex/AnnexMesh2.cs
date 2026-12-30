using System.Collections.Generic;
using Godot;

namespace ScpcbD.Annex;

/// <summary>More mesh helpers: rounded boxes (upholstery, cabinets), crystal shards, and shader materials.</summary>
public static partial class AnnexMeshX
{
    /// <summary>A box with rounded edges (radius r), subdivided so it can take a texture smoothly.</summary>
    public static ArrayMesh RoundBox(Vector3 size, float r, int seg = 6, float uvScale = 1f)
    {
        var h = size / 2;
        r = Mathf.Min(r, Mathf.Min(h.X, Mathf.Min(h.Y, h.Z)) * 0.95f);
        var inner = h - new Vector3(r, r, r);
        int side = (seg * 2 + 3) * (seg * 2 + 3), quads = (seg * 2 + 2) * (seg * 2 + 2);
        var verts = new Vector3[side * 6]; var uv = new Vector2[side * 6]; var idx = new int[quads * 36];
        int vn = 0, ix = 0;
        // six faces, each an (n+1)^2 grid on the cube surface, pushed out to the rounded shape
        int n = seg * 2 + 2;
        (Vector3 nrm, Vector3 u, Vector3 v)[] faces =
        {
            (Vector3.Up, Vector3.Right, Vector3.Back), (Vector3.Down, Vector3.Right, Vector3.Forward),
            (Vector3.Back, Vector3.Right, Vector3.Down), (Vector3.Forward, Vector3.Left, Vector3.Down),
            (Vector3.Right, Vector3.Forward, Vector3.Down), (Vector3.Left, Vector3.Back, Vector3.Down),
        };
        foreach (var (nrm, u, v) in faces)
        {
            int from = vn;
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                {
                    float a = (float)i / n * 2 - 1, b = (float)j / n * 2 - 1;
                    var p = (nrm + u * a + v * b) * h;          // point on the box surface
                    var c = new Vector3(Mathf.Clamp(p.X, -inner.X, inner.X), Mathf.Clamp(p.Y, -inner.Y, inner.Y), Mathf.Clamp(p.Z, -inner.Z, inner.Z));
                    var d = p - c;
                    var g = d.LengthSquared() > 1e-10f ? c + d.Normalized() * r : p;
                    verts[vn] = g; uv[vn++] = new Vector2(g.Dot(u), g.Dot(v)) * uvScale;
                }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    int a = from + i * (n + 1) + j, b = a + n + 1;
                    idx[ix++] = a; idx[ix++] = b; idx[ix++] = b + 1;
                    idx[ix++] = a; idx[ix++] = b + 1; idx[ix++] = a + 1;
                }
        }
        return AnnexMesh.Keep(verts, SmoothNormals(verts, idx), uv, idx);
    }

    /// <summary>SurfaceTool.GenerateNormals' normals (every face's, summed over the corners at the same place), worked out here:
    /// the engine's own takes a call per corner to fill, and the annex makes hundreds of thousands of them on a load.</summary>
    static Vector3[] SmoothNormals(Vector3[] verts, int[] idx)
    {
        var sum = new System.Collections.Generic.Dictionary<Vector3, Vector3>(verts.Length);
        for (int i = 0; i < idx.Length; i += 3)
        {
            Vector3 a = verts[idx[i]], b = verts[idx[i + 1]], c = verts[idx[i + 2]];
            var nrm = (a - c).Cross(a - b).Normalized();
            System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(sum, a, out _) += nrm;
            System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(sum, b, out _) += nrm;
            System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(sum, c, out _) += nrm;
        }
        var res = new Vector3[verts.Length];
        for (int i = 0; i < res.Length; i++) res[i] = sum[verts[i]].Normalized();
        return res;
    }

    /// <summary>A hexagonal crystal: a prism with a pointed tip, base at the origin, growing along +y.</summary>
    public static ArrayMesh Shard(float radius, float length, float tip = 0.35f, int sides = 6)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float body = length * (1 - tip);
        var top = new Vector3(0, length, 0);
        for (int s = 0; s < sides; s++)
        {
            float a0 = s * Mathf.Tau / sides, a1 = (s + 1) * Mathf.Tau / sides;
            var b0 = new Vector3(Mathf.Cos(a0) * radius, 0, Mathf.Sin(a0) * radius);
            var b1 = new Vector3(Mathf.Cos(a1) * radius, 0, Mathf.Sin(a1) * radius);
            var t0 = b0 * 0.9f + new Vector3(0, body, 0);
            var t1 = b1 * 0.9f + new Vector3(0, body, 0);
            void V(Vector3 p, float uu, float vv) { st.SetUV(new Vector2(uu, vv)); st.AddVertex(p); }
            float u0 = (float)s / sides, u1 = (float)(s + 1) / sides;
            V(b0, u0, 0); V(t0, u0, 0.7f); V(t1, u1, 0.7f);
            V(b0, u0, 0); V(t1, u1, 0.7f); V(b1, u1, 0);
            V(t0, u0, 0.7f); V(top, (u0 + u1) / 2, 1); V(t1, u1, 0.7f);
        }
        st.GenerateNormals();   // per-face facets (vertices aren't shared)
        return AnnexMesh.Keep(st);
    }

    /// <summary>A flat, irregular puddle: noisy outline, slightly domed, with a thin edge.</summary>
    public static ArrayMesh Puddle(float r, int seed, int pts = 48, float dome = 0.035f)
    {
        var noise = new FastNoiseLite { Seed = seed, Frequency = 0.9f };
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rim = new Vector3[pts];
        for (int i = 0; i < pts; i++)
        {
            float a = i * Mathf.Tau / pts;
            float rr = r * (0.85f + 0.28f * noise.GetNoise2D(Mathf.Cos(a) * 1.3f, Mathf.Sin(a) * 1.3f) + 0.06f * noise.GetNoise2D(Mathf.Cos(a) * 4f, Mathf.Sin(a) * 4f));
            rim[i] = new Vector3(Mathf.Cos(a) * rr, 0.004f, Mathf.Sin(a) * rr);
        }
        var mid = rim[0] * 0;
        // two rings: an inner raised ring and the rim, so the surface bulges a little
        var inner = new Vector3[pts];
        for (int i = 0; i < pts; i++) inner[i] = rim[i] * 0.6f + new Vector3(0, dome * 0.8f, 0);
        var top = new Vector3(0, dome, 0);
        Vector2 UV(Vector3 p) => new(p.X / r * 0.5f + 0.5f, p.Z / r * 0.5f + 0.5f);
        void V(Vector3 p) { st.SetUV(UV(p)); st.AddVertex(p); }
        for (int i = 0; i < pts; i++)
        {
            int j = (i + 1) % pts;
            V(top); V(inner[j]); V(inner[i]);
            V(inner[i]); V(inner[j]); V(rim[j]);
            V(inner[i]); V(rim[j]); V(rim[i]);
        }
        st.GenerateNormals();
        return AnnexMesh.Keep(st);
    }

    /// <summary>A cluster of red ice shards growing out of a point (tilted outward, mixed sizes).</summary>
    public static Node3D IceCluster(int seed, int count, float size, Material mat)
    {
        var r = new System.Random(seed);
        var n = new Node3D();
        for (int i = 0; i < count; i++)
        {
            float a = (float)r.NextDouble() * Mathf.Tau, tilt = 15 + (float)r.NextDouble() * 50;
            float len = size * (0.35f + (float)r.NextDouble() * 0.9f), rad = len * (0.12f + (float)r.NextDouble() * 0.1f);
            var mi = new MeshInstance3D { Mesh = Shard(rad, len, 0.3f + (float)r.NextDouble() * 0.2f), MaterialOverride = mat };
            float off = size * 0.35f * (float)r.NextDouble();
            mi.Position = new Vector3(Mathf.Cos(a) * off, 0, Mathf.Sin(a) * off);
            mi.Rotation = new Vector3(0, -a, 0);
            mi.RotateObjectLocal(Vector3.Forward, Mathf.DegToRad(tilt));
            n.AddChild(mi);
        }
        return n;
    }

    static ShaderMaterial? _redIce, _redIcePool;

    /// <summary>
    /// SCP-009's red ice: deep translucent red with a bright rim (fresnel), glinting facets that
    /// sparkle as you move, and a slow inner glow (it's warm).
    /// </summary>
    public static ShaderMaterial RedIce(bool pool = false)
    {
        if (!pool && _redIce != null) return _redIce;
        if (pool && _redIcePool != null) return _redIcePool;
        var sh = new Shader { Code = @"shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, specular_schlick_ggx;
uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_enable;
uniform float alpha = 0.86;
uniform float uv_scale = 1.5;
uniform float deep = 0.45;
float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment(){
    vec3 t = texture(tex, UV * uv_scale).rgb;
    float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.5);
    ALBEDO = mix(t * vec3(1.0, 0.5, 0.5), vec3(0.24, 0.0, 0.015), deep);
    ROUGHNESS = 0.06 + t.g * 0.1;
    METALLIC = 0.15;
    SPECULAR = 0.95;
    vec2 cell = floor(UV * 160.0);
    float glint = step(0.997, h(cell + floor(VIEW.xy * 6.0))) * (0.3 + fres);
    float pulse = 0.55 + 0.25 * sin(TIME * 1.1 + UV.x * 7.0 + UV.y * 5.0);
    EMISSION = vec3(0.32, 0.0, 0.03) * pulse + vec3(1.0, 0.35, 0.35) * fres * 0.7 + vec3(1.0, 0.75, 0.75) * glint * 1.5;
    ALPHA = clamp(alpha + fres * 0.12, 0.0, 1.0);
}" };
        var m = new ShaderMaterial { Shader = sh };
        m.SetShaderParameter(Sn.Of("tex"), ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("redice.png")));
        m.SetShaderParameter(Sn.Of("alpha"), pool ? 0.93f : 0.84f);
        m.SetShaderParameter(Sn.Of("uv_scale"), pool ? 2.5f : 1.5f);
        m.SetShaderParameter(Sn.Of("deep"), pool ? 0.7f : 0.45f);
        if (pool) _redIcePool = m; else _redIce = m;
        return m;
    }

    static ShaderMaterial? _crt;

    /// <summary>
    /// CRT static: rolling noise with scanlines, a drifting brighter band, a curved-glass vignette
    /// and the occasional ghost of a picture (a figure in an armchair) bleeding through.
    /// </summary>
    public static ShaderMaterial CrtStatic()
    {
        if (_crt != null) return _crt;
        var sh = new Shader { Code = @"shader_type spatial;
render_mode unshaded, cull_disabled;
float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
void fragment(){
    vec2 uv = UV;
    vec2 c = uv - 0.5;
    float vig = smoothstep(0.75, 0.25, length(c * vec2(1.0, 1.25)));
    float t = floor(TIME * 30.0);
    float n = h(floor(uv * vec2(200.0, 150.0)) + t);
    float scan = 0.75 + 0.25 * sin(uv.y * 450.0);
    float band = smoothstep(0.08, 0.0, abs(fract(uv.y - TIME * 0.12) - 0.5)) * 0.35;
    // a faint picture: a dark figure seated in a chair, flickering in and out
    float fig = smoothstep(0.12, 0.1, length((uv - vec2(0.5, 0.42)) * vec2(1.6, 1.0)))
              + smoothstep(0.07, 0.05, length(uv - vec2(0.5, 0.25)));
    float ghost = step(0.6, h(vec2(floor(TIME * 1.3), 3.0))) * fig * 0.45;
    float v = (n * 0.8 + band) * scan * vig - ghost;
    ALBEDO = vec3(v * 0.92, v * 0.95, v) + vec3(0.02, 0.03, 0.05);
}" };
        return _crt = new ShaderMaterial { Shader = sh };
    }
}
