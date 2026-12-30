using Godot;

namespace ScpcbD.Annex;

/// <summary>Breakage and liquids: a cylinder of glass with a shattered hole, cracked glass, flowing liquid.</summary>
public static partial class AnnexMeshX
{
    /// <summary>
    /// A glass cylinder wall (y from 0 to h, radius r) with a jagged hole punched out around
    /// holeAngle (radians, measured like Godot's atan2(z, x)), from the bottom up to about holeTop.
    /// The hole's outline is cut at a fine grid with noise, so its edge reads as broken glass. UVs:
    /// u = angle relative to the hole (+0.5 at the hole), v = height / h.
    /// </summary>
    static System.Func<int, int, bool> HoleTest(float h, float holeAngle, float holeHalf, float holeTop, int seed, int cols, int rows)
    {
        var noise = new FastNoiseLite { Seed = seed, Frequency = 0.18f, FractalOctaves = 3 };
        return (c, row) =>
        {
            c = ((c % cols) + cols) % cols;
            float a = (float)c / cols * Mathf.Tau;
            float da = Mathf.Abs(Mathf.Wrap(a - holeAngle, -Mathf.Pi, Mathf.Pi));
            float y = (float)row / rows * h;
            float n = noise.GetNoise2D(c * 1.7f, row * 1.7f);
            // a rough lens: widest near the bottom-middle, tapering to a jagged top
            float top = holeTop * (0.75f + 0.35f * n);
            float widthAtY = holeHalf * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((y - top * 0.35f) / (top * 0.75f), 2))) * (0.8f + 0.4f * n);
            return y < top && da < widthAtY;
        };
    }

    /// <summary>
    /// The broken edge of <see cref="BrokenCylinder"/>'s hole: the glass's thickness showing along the
    /// jagged outline (same parameters and seed give the same outline).
    /// </summary>
    public static ArrayMesh BrokenEdges(float r, float h, float holeAngle, float holeHalf, float holeTop, int seed, float thick = 0.025f, int cols = 128, int rows = 40)
    {
        var hole = HoleTest(h, holeAngle, holeHalf, holeTop, seed, cols, rows);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(int c, int row, float rr) { float a = (float)c / cols * Mathf.Tau; return new Vector3(Mathf.Cos(a) * rr, (float)row / rows * h, Mathf.Sin(a) * rr); }
        void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { st.AddVertex(a); st.AddVertex(b); st.AddVertex(c); st.AddVertex(a); st.AddVertex(c); st.AddVertex(d); }
        for (int c = 0; c < cols; c++)
            for (int row = 0; row < rows; row++)
            {
                if (hole(c, row)) continue;
                float ro = r + thick * 0.5f, ri = r - thick * 0.5f;
                if (hole(c + 1, row)) Q(P(c + 1, row, ri), P(c + 1, row, ro), P(c + 1, row + 1, ro), P(c + 1, row + 1, ri));
                if (hole(c - 1, row)) Q(P(c, row, ri), P(c, row, ro), P(c, row + 1, ro), P(c, row + 1, ri));
                if (row < rows - 1 && hole(c, row + 1)) Q(P(c, row + 1, ri), P(c, row + 1, ro), P(c + 1, row + 1, ro), P(c + 1, row + 1, ri));
                if (row > 0 && hole(c, row - 1)) Q(P(c, row, ri), P(c, row, ro), P(c + 1, row, ro), P(c + 1, row, ri));
            }
        st.GenerateNormals();
        return AnnexMesh.Keep(st);
    }

    public static ArrayMesh BrokenCylinder(float r, float h, float holeAngle, float holeHalf, float holeTop, int seed, int cols = 128, int rows = 40)
    {
        var Hole = HoleTest(h, holeAngle, holeHalf, holeTop, seed, cols, rows);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(int c, int row) { float a = (float)c / cols * Mathf.Tau; return new Vector3(Mathf.Cos(a) * r, (float)row / rows * h, Mathf.Sin(a) * r); }
        Vector2 UV(int c, int row) { float a = (float)c / cols * Mathf.Tau; return new Vector2(Mathf.Wrap(a - holeAngle, -Mathf.Pi, Mathf.Pi) / Mathf.Tau + 0.5f, (float)row / rows); }
        var rnd = new System.Random(seed);
        for (int c = 0; c < cols; c++)
            for (int row = 0; row < rows; row++)
            {
                if (Hole(c, row)) continue;
                // cells on the hole's edge lose a corner: a diagonal, jagged break
                bool edge = Hole((c + 1) % cols, row) || Hole((c + cols - 1) % cols, row) || (row > 0 && Hole(c, row - 1)) || (row < rows - 1 && Hole(c, row + 1));
                void V(int cc, int rr) { st.SetUV(UV(cc, rr)); st.AddVertex(P(cc, rr)); }
                int c1 = c + 1;
                if (!edge || rnd.Next(3) == 0) { V(c, row); V(c1, row); V(c1, row + 1); V(c, row); V(c1, row + 1); V(c, row + 1); }
                else if (rnd.Next(2) == 0) { V(c, row); V(c1, row); V(c1, row + 1); }
                else { V(c, row); V(c1, row + 1); V(c, row + 1); }
            }
        st.GenerateNormals();
        return AnnexMesh.Keep(st);
    }

    static ShaderMaterial? _cracked;

    /// <summary>
    /// Cracked glass: faint where you look through it, bright at grazing angles (so the curve of the
    /// tank and the broken edge of the hole catch the light), with the crack overlay on top.
    /// </summary>
    /// <summary>The same glass with a hole cut out (centre/size in the mesh's UV space).</summary>
    public static ShaderMaterial HoledGlass(Vector2 centre, Vector2 size)
    {
        var m = (ShaderMaterial)CrackedGlass().Duplicate();
        m.SetShaderParameter(Sn.Of("hole_c"), centre);
        m.SetShaderParameter(Sn.Of("hole_size"), size);
        return m;
    }

    public static ShaderMaterial CrackedGlass()
    {
        if (_cracked != null) return _cracked;
        var sh = new Shader { Code = @"shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_disabled, specular_schlick_ggx;
uniform sampler2D cracks : source_color, filter_linear_mipmap;
uniform vec2 hole_c = vec2(0.5, 0.25);
uniform vec2 hole_size = vec2(0.0, 0.0);   // 0 = no hole
// 1 = a crack laid over a pane that is already there: only the cracks draw (no glass of its own,
// no rim glint), fading out before the quad's edge so no square shows
uniform float overlay = 0.0;
float h(float x){ return fract(sin(x * 127.1) * 43758.5453); }
// piecewise-linear noise: straight segments between random heights = sharp, glassy points
float lin(float x){ float i = floor(x); return mix(h(i), h(i + 1.0), fract(x)); }
void fragment(){
    float fres = pow(1.0 - abs(dot(NORMAL, VIEW)), 2.2);
    vec4 c = texture(cracks, UV);
    if (overlay > 0.5) c.a = min(c.a * 1.6, 1.0) * (1.0 - smoothstep(0.38, 0.5, length(UV - vec2(0.5))));
    float edge = 0.0;
    if (hole_size.x > 0.0) {
        vec2 d = (UV - hole_c) / hole_size;
        float a = atan(d.y, d.x) / 6.2831853 + 0.5;
        float R = 0.62 + 0.32 * lin(a * 13.0) + 0.14 * lin(a * 41.0 + 7.0);
        float r = length(d);
        if (r < R) discard;
        edge = 1.0 - smoothstep(0.0, 0.09, r - R);
    }
    ALBEDO = mix(mix(vec3(0.75, 0.85, 0.9), vec3(1.0), c.a), vec3(0.85, 1.0, 0.95), edge);
    ROUGHNESS = 0.03;
    METALLIC = 0.2;
    SPECULAR = 1.0;
    EMISSION = vec3(0.5, 0.55, 0.6) * fres * 0.35 + vec3(0.6) * c.a * 0.35 + vec3(0.6, 0.8, 0.75) * edge * 1.1;
    ALPHA = clamp((0.12 + fres * 0.55) * (1.0 - overlay) + c.a * 0.9 + edge * 0.9, 0.0, 0.97);
    if (overlay > 0.5) { EMISSION = vec3(0.6) * c.a * 0.35; SPECULAR = 0.5; }
}" };
        _cracked = new ShaderMaterial { Shader = sh };
        _cracked.SetShaderParameter(Sn.Of("cracks"), ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath("glasscrack.png")));
        return _cracked;
    }

    static ShaderMaterial? _crackOverlay;
    /// <summary>Cracks across a pane that's already built (the glass shows through; only the cracks draw).</summary>
    public static ShaderMaterial CrackOverlay()
    {
        if (_crackOverlay != null) return _crackOverlay;
        _crackOverlay = (ShaderMaterial)CrackedGlass().Duplicate();
        _crackOverlay.SetShaderParameter(Sn.Of("overlay"), 1.0f);
        return _crackOverlay;
    }

    /// <summary>
    /// A flat strip along a path (a sheet of liquid pouring over an edge): width at each point from
    /// widthAt(t), spread along 'side'; v runs along the path, u across it.
    /// </summary>
    public static ArrayMesh Ribbon(System.Collections.Generic.IList<Vector3> path, System.Func<float, float> widthAt, Vector3 side)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int n = path.Count;
        for (int i = 0; i < n - 1; i++)
        {
            float t0 = (float)i / (n - 1), t1 = (float)(i + 1) / (n - 1);
            Vector3 a0 = path[i] - side * widthAt(t0) / 2, b0 = path[i] + side * widthAt(t0) / 2;
            Vector3 a1 = path[i + 1] - side * widthAt(t1) / 2, b1 = path[i + 1] + side * widthAt(t1) / 2;
            void V(Vector3 p, float u, float v) { st.SetUV(new Vector2(u, v)); st.AddVertex(p); }
            V(a0, 0, t0); V(b0, 1, t0); V(b1, 1, t1);
            V(a0, 0, t0); V(b1, 1, t1); V(a1, 0, t1);
        }
        st.GenerateNormals();
        return AnnexMesh.Keep(st);
    }

    static ShaderMaterial? _liquid;

    /// <summary>SCP-009 in liquid form: glossy dark red, flowing along the mesh's v coordinate.</summary>
    public static ShaderMaterial RedLiquid()
    {
        if (_liquid != null) return _liquid;
        var sh = new Shader { Code = @"shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_disabled, specular_schlick_ggx;
uniform float flow = 1.6;
float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float vn(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(h(i), h(i + vec2(1, 0)), f.x), mix(h(i + vec2(0, 1)), h(i + vec2(1, 1)), f.x), f.y); }
void fragment(){
    vec2 uv = vec2(UV.x * 3.0, UV.y * 6.0 - TIME * flow);
    float n = vn(uv * 2.0) * 0.6 + vn(uv * 5.0) * 0.4;
    ALBEDO = mix(vec3(0.22, 0.0, 0.015), vec3(0.6, 0.03, 0.06), n);
    ROUGHNESS = 0.05;
    SPECULAR = 0.9;
    float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0);
    EMISSION = vec3(0.25, 0.0, 0.02) * (0.6 + n * 0.5) + vec3(0.8, 0.2, 0.2) * fres * 0.4;
    ALPHA = 0.9;
}" };
        return _liquid = new ShaderMaterial { Shader = sh };
    }
}
