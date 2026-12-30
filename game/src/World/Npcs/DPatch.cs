using System.Collections.Generic;
using Godot;

namespace ScpcbD.World.Npcs;

/// <summary>
/// The Class-D number patch (user 2026-12-12): a stitched white tag with "D-####" on the chest, and the number
/// stencilled on the back under "CLASS D". Each body texture stays shared: the patch is a second pass of the same
/// mesh (identical depth, no extra geometry) that draws only inside the patch's UV rectangle and discards the rest,
/// reading a small 256x128 texture built per number from a glyph atlas (tools/annex_assets/dpatch.py).
/// </summary>
public static class DPatch
{
    public enum Layout { Male, Female }

    const string Shader = @"
shader_type spatial;
uniform sampler2D tag : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 chest;      // UV rect x0 y0 x1 y1
uniform vec4 back;       // (0,0,0,0) = none
uniform int sideways;    // the shirt lies on its side in the texture (the female model): the neck is toward -u
vec2 inrect(vec2 uv, vec4 r) { return (uv - r.xy) / max(r.zw - r.xy, vec2(1e-5)); }
bool inside(vec2 p) { return p.x >= 0.0 && p.y >= 0.0 && p.x <= 1.0 && p.y <= 1.0; }
void fragment() {
    vec4 c = vec4(0.0);
    vec2 p = inrect(UV, chest);
    if (inside(p)) {
        vec2 q = sideways == 1 ? vec2(p.y, p.x) : vec2(1.0 - p.x, p.y);   // the chest panel runs right-to-left in the texture
        c = texture(tag, vec2(q.x, q.y * 0.5));
    } else if (back.z > back.x) {
        p = inrect(UV, back);
        if (inside(p)) c = texture(tag, vec2(1.0 - p.x, 0.5 + p.y * 0.5));   // the back print is mirrored in the texture
    }
    if (c.a < 0.5) discard;
    ALBEDO = c.rgb;
    ROUGHNESS = 0.95;
    SPECULAR = 0.1;
}";

    static Shader? _shader;
    static Image? _glyphs;
    static readonly Dictionary<string, ImageTexture> _tags = new();
    static readonly Dictionary<(string, Layout), ShaderMaterial> _mats = new();
    /// <summary>New scene: D-numbers are drawn per game, so the last game's patches only take memory.</summary>
    public static void ClearCache() { _mats.Clear(); _tags.Clear(); }

    const int GW = 48, GH = 64;
    const string Chars = "0123456789D-";

    /// <summary>The patch pass for a body of this layout and number (materials are shared per number+layout).</summary>
    public static ShaderMaterial? Material(string number, Layout layout)
    {
        if (_mats.TryGetValue((number, layout), out var cached)) return cached;
        var tex = Tag(number);
        if (tex == null) return null;
        _shader ??= new Shader { Code = Shader };
        var m = new ShaderMaterial { Shader = _shader };
        m.SetShaderParameter(Sn.Of("tag"), tex);
        // pixel rects in the 1024x1024 body textures
        static Vector4 R(float x0, float y0, float x1, float y1) => new(x0 / 1024f, y0 / 1024f, x1 / 1024f, y1 / 1024f);
        if (layout == Layout.Male)
        {
            m.SetShaderParameter(Sn.Of("chest"), R(236, 112, 310, 140));   // opposite the SCP logo, over the pocket
            m.SetShaderParameter(Sn.Of("back"), R(138, 500, 290, 548));    // under the mirrored "CLASS D"
            m.SetShaderParameter(Sn.Of("sideways"), 0);
        }
        else
        {
            m.SetShaderParameter(Sn.Of("chest"), R(194, 128, 222, 192));
            m.SetShaderParameter(Sn.Of("back"), Vector4.Zero);
            m.SetShaderParameter(Sn.Of("sideways"), 1);
        }
        _mats[(number, layout)] = m;
        return m;
    }

    static ImageTexture? Tag(string number)
    {
        if (_tags.TryGetValue(number, out var t)) return t;
        _glyphs ??= Image.LoadFromFile(ScpcbD.Core.GamePaths.Res("res://assets/annex/dpatch_glyphs.png"));
        if (_glyphs == null || _glyphs.IsEmpty()) return null;
        _glyphs.Convert(Image.Format.Rgba8);
        string text = "D-" + number;
        var img = Image.CreateEmpty(256, 128, false, Image.Format.Rgba8);
        img.Fill(new Color(0, 0, 0, 0));
        // top half: the chest tag, off-white cloth with a dark stitched border
        var rng = new System.Random(number.GetHashCode());
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 256; x++)
            {
                bool edge = x < 6 || x > 249 || y < 6 || y > 57;
                bool stitch = !edge && (x == 10 || x == 245 || y == 10 || y == 53) && ((x + y) / 4) % 2 == 0;
                float n = (float)rng.NextDouble() * 0.05f;
                img.SetPixel(x, y, edge ? new Color(0.18f, 0.17f, 0.15f) : stitch ? new Color(0.45f, 0.43f, 0.4f) : new Color(0.86f - n, 0.85f - n, 0.8f - n));
            }
        Stamp(img, text, 0, new Rect2I(16, 12, 224, 40), new Color(0.06f, 0.06f, 0.06f));
        // bottom half: the back stencil, dark brown ink on nothing (the shirt shows through)
        Stamp(img, text, 1, new Rect2I(4, 68, 248, 56), new Color(0.2f, 0.12f, 0.05f));
        img.GenerateMipmaps();
        t = ImageTexture.CreateFromImage(img);
        _tags[number] = t;
        return t;
    }

    /// <summary>Text from glyph row <paramref name="row"/>, scaled to fit and centred in the box.</summary>
    static void Stamp(Image img, string text, int row, Rect2I box, Color ink)
    {
        float adv = GW * 0.82f;                      // a little tighter than the cells
        float s = Mathf.Min(box.Size.Y / (float)GH, box.Size.X / (adv * text.Length + GW * 0.18f));
        float w = (adv * text.Length + GW * 0.18f) * s;
        float x0 = box.Position.X + (box.Size.X - w) / 2, y0 = box.Position.Y + (box.Size.Y - GH * s) / 2;
        for (int i = 0; i < text.Length; i++)
        {
            int g = Chars.IndexOf(text[i]);
            if (g < 0) continue;
            int gx0 = (int)(x0 + i * adv * s), gy0 = (int)y0;
            int gw = (int)(GW * s), gh = (int)(GH * s);
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    int px = gx0 + x, py = gy0 + y;
                    if (px < 0 || py < 0 || px >= img.GetWidth() || py >= img.GetHeight()) continue;
                    float a = _glyphs!.GetPixel(g * GW + Mathf.Min(GW - 1, (int)(x / s)), row * GH + Mathf.Min(GH - 1, (int)(y / s))).A;
                    if (a <= 0.02f) continue;
                    var under = img.GetPixel(px, py);
                    img.SetPixel(px, py, under.A < 0.01f ? new Color(ink, a) : under.Lerp(ink, a) with { A = 1 });
                }
        }
    }
}
