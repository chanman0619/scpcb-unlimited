using System.Collections.Generic;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// NPC eyelids (user 2026-12-14: "have all npcs visually blink when their blink meter runs out"). Like the Class-D
/// number patch (DPatch), a second pass of the body mesh at identical depth that draws only inside two ellipses over the
/// eyes in the face unwrap and discards everything else. The lid is the face's own skin, read from the cheek just under
/// each eye, slightly shaded, with a dark lash line at its edge; it closes from the top as the instance uniform 'blink'
/// goes 0 -> 1. Rects are pixels in the 1024x1024 body textures (classd.b3d faces, clerk.b3d faces); guards wear masks.
/// </summary>
public static class Eyelids
{
    public enum Layout { Male, Female }

    const string Code = @"
shader_type spatial;
uniform sampler2D body : source_color, filter_linear_mipmap;
uniform vec4 eye_l;     // centre u v, radius u v
uniform vec4 eye_r;
uniform float cheek;    // how far below the eye (in v) the skin for the lid is read
uniform vec4 tint : source_color = vec4(1.0);   // the body material's own albedo colour
uniform bool use_vcol = false;                  // ... and its vertex colours, if it uses them
instance uniform float blink = 0.0;
void fragment() {
    if (blink < 0.02) discard;
    vec2 q = (UV - eye_l.xy) / eye_l.zw;
    if (dot(q, q) > 1.0) { q = (UV - eye_r.xy) / eye_r.zw; if (dot(q, q) > 1.0) discard; }
    // the lid comes down from the top of the ellipse: q.y -1 (top) .. 1 (bottom)
    float edge = -1.0 + 2.1 * blink;
    if (q.y > edge) discard;
    vec3 skin = texture(body, UV + vec2(0.0, cheek)).rgb * tint.rgb;
    if (use_vcol) skin *= COLOR.rgb;
    float shade = 0.82 + 0.1 * (1.0 - dot(q, q));          // a rounded lid, a touch darker toward its rim
    float lash = smoothstep(0.32, 0.0, edge - q.y);           // the lash line along the lid's edge
    ALBEDO = mix(skin * shade, skin * 0.22, lash * 0.85);
    ROUGHNESS = 1.0;
    SPECULAR = 0.0;
}";

    static Shader? _shader;
    static readonly Dictionary<(Texture2D, Color, bool, Layout, Material?), ShaderMaterial> _mats = new();
    /// <summary>New scene: keyed by the last game's skins and D-number patches.</summary>
    public static void ClearCache() => _mats.Clear();

    static Vector4 E(float cx, float cy, float rx, float ry) => new(cx / 1024f, cy / 1024f, rx / 1024f, ry / 1024f);

    /// <summary>The eyelid pass for a body texture of this layout, chained on to 'next' (the D-number patch, or null).</summary>
    public static ShaderMaterial For(StandardMaterial3D bodyMat, Layout layout, Material? next)
    {
        var tex = bodyMat.AlbedoTexture;
        var key = (tex, bodyMat.AlbedoColor, bodyMat.VertexColorUseAsAlbedo, layout, next);
        if (_mats.TryGetValue(key, out var m)) return m;
        _shader ??= new Shader { Code = Code };
        m = new ShaderMaterial { Shader = _shader, NextPass = next };
        m.SetShaderParameter(Sn.Of("body"), tex);
        m.SetShaderParameter(Sn.Of("tint"), bodyMat.AlbedoColor);
        m.SetShaderParameter(Sn.Of("use_vcol"), bodyMat.VertexColorUseAsAlbedo);
        if (layout == Layout.Male)
        {
            m.SetShaderParameter(Sn.Of("eye_l"), E(620, 789, 29, 11));
            m.SetShaderParameter(Sn.Of("eye_r"), E(705, 789, 29, 11));
            m.SetShaderParameter(Sn.Of("cheek"), 26 / 1024f);
        }
        else
        {
            m.SetShaderParameter(Sn.Of("eye_l"), E(628, 699, 24, 9));
            m.SetShaderParameter(Sn.Of("eye_r"), E(689, 699, 24, 9));
            m.SetShaderParameter(Sn.Of("cheek"), 20 / 1024f);
        }
        _mats[key] = m;
        return m;
    }
}
