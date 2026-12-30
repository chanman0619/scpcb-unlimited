using Godot;
using ScpcbD.Core;

namespace ScpcbD.World;

/// <summary>
/// CB's emitters (CreateEmitter): a jet of smoke2.png billboards from a point in a direction,
/// growing and fading. Approximated with CpuParticles3D; <paramref name="lifetime"/> in seconds,
/// 0 for a continuous emitter.
/// </summary>
public static class Smoke
{
    /// <summary>CB's room emitters (CreateEmitter type 0: vents, tunnel bursts, test-room gas) use
    /// ParticleTextures(0), smoke.png, which is black; smoke2.png (white) is only for steam and the
    /// gateway airlocks' gas (user report 2026-12-10: the rooms' smoke was white).</summary>
    public const string SmokeBlack = "GFX\\smoke.png", SmokeWhite = "GFX\\smoke2.png";

    static Shader? _puff;
    /// <summary>
    /// The puffs' own material. The engine draws the particles that haven't started yet (and those that have ended) too:
    /// solid black, at the emitter, so every cloud of white steam began and ended as a black lump (found 2026-12-29).
    /// Those are dropped here, by their colour. Soft where a puff meets a wall ("soft": over how many metres). "sized": the particles' own scale counts; CB's jets have always been drawn at their full size.
    /// </summary>
    public static ShaderMaterial Puff(Texture2D? tex, float soft, bool sized = false)
    {
        _puff ??= new Shader { Code = """
            shader_type spatial;
            render_mode blend_mix, depth_draw_never, unshaded, cull_disabled, shadows_disabled;
            uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_disable;
            uniform sampler2D depth : hint_depth_texture, repeat_disable, filter_nearest;
            uniform float soft = 0.6; uniform bool sized = false;
            void vertex() {
                float size = max(COLOR.r, max(COLOR.g, COLOR.b)) < 0.0005 ? 0.0 : sized ? length(MODEL_MATRIX[0].xyz) : 1.0;
                float a = INSTANCE_CUSTOM.x; vec2 v = mat2(vec2(cos(a), -sin(a)), vec2(sin(a), cos(a))) * VERTEX.xy * size;
                MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(INV_VIEW_MATRIX[0].xyz, 0.0), vec4(INV_VIEW_MATRIX[1].xyz, 0.0), vec4(INV_VIEW_MATRIX[2].xyz, 0.0), MODEL_MATRIX[3]);
                VERTEX = vec3(v, 0.0);
            }
            void fragment() {
                vec4 c = texture(tex, UV) * COLOR; ALBEDO = c.rgb;
                vec4 w = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth, SCREEN_UV).r, 1.0);
                ALPHA = c.a * clamp(1.0 - smoothstep(w.z / w.w + soft, w.z / w.w, VERTEX.z), 0.0, 1.0);
            }
            """ };
        var m = new ShaderMaterial { Shader = _puff }; if (tex != null) m.SetShaderParameter("tex", tex); m.SetShaderParameter("soft", soft); m.SetShaderParameter("sized", sized); return m;
    }

    public static CpuParticles3D Emit(Node parent, Vector3 blitzPos, Vector3 blitzDir, float speed, float sizeChange, float randAngle, float duration = 0, string texture = SmokeBlack)
    {
        float alpha = texture == SmokeBlack ? 0.5f : 0.3f;
        var mat = Puff(TextureCache.Load(GamePaths.Resolve(texture)), 0.6f);
        // the quad is the puff's final size and the curve grows it from a fraction to 1: CPUParticles3D
        // clamps the scale curve to 0..1, so a curve rising past 1 left every puff at its start size
        float grow = 1 + sizeChange * 70 * 3 / 0.05f;
        var quad = new QuadMesh { Size = Vector2.One * 0.1f * grow * Units.BlitzToMeters, Material = mat };
        var p = new CpuParticles3D
        {
            Mesh = quad,
            Amount = 40,
            Lifetime = 3.0f,
            Emitting = true,
            OneShot = false,
            Direction = new Vector3(blitzDir.X, blitzDir.Y, -blitzDir.Z).Normalized(),
            Spread = randAngle,
            InitialVelocityMin = speed * 70 * Units.BlitzToMeters * 0.8f,
            InitialVelocityMax = speed * 70 * Units.BlitzToMeters,
            Gravity = Vector3.Zero,
            ScaleAmountMin = 1, ScaleAmountMax = 1,
            ScaleAmountCurve = new Curve(),
            Color = new Color(1, 1, 1, texture == SmokeBlack ? 1 : alpha), // (multiplied by the ramp: black's opacity is the ramp's alone)
            // white is faint (the puffs overlap heavily now they grow); black (CB smoke.png) starts dense,
            // CB's A = 1 fading by 0.008 a tick: faint black disappears into the dark rooms
            ColorRamp = new Gradient { Colors = new[] { new Color(1, 1, 1, alpha), new Color(1, 1, 1, 0) } },
        };
        p.ScaleAmountCurve.AddPoint(new Vector2(0, 1 / grow));
        p.ScaleAmountCurve.AddPoint(new Vector2(1, 1));
        p.ScaleAmountMax = 1;
        p.Position = Units.FromBlitz(blitzPos.X, blitzPos.Y, blitzPos.Z);
        parent.AddChild(p);
        if (duration > 0) parent.GetTree().CreateTimer(duration).Timeout += () => { if (GodotObject.IsInstanceValid(p)) p.Emitting = false; };
        return p;
    }
}
