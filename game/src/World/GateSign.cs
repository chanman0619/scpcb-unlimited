using System.Collections.Generic;
using Godot;
using ScpcbD.Core;
using ScpcbD.Sim.Map;

namespace ScpcbD.World;

/// <summary>
/// The "GATE A" sign for the multi-zone map's later gates (user design 2026-12-10: gates C and on
/// reuse Gate A's rooms under their own name). CB's sign atlas, miscsigns2.jpg, only has GATE A and
/// GATE B panels; for gate C, D... a copy of it has the A erased (refilled with the blank scratched
/// panel beside it) and the new letter drawn in the same condensed bold weight, with the grain of
/// the original letters. A gate room's surfaces using the atlas get an override material with it.
/// </summary>
public static class GateSign
{
    // the A of the GATE A panel in the 512x512 atlas, and the blank strip of panel right of it
    const int GX = 446, GY = 364, GW = 37, GH = 57, Stroke = 10, BlankX = 485, BlankW = 15;
    static readonly Dictionary<string, Texture2D?> _cache = new();
    /// <summary>Test hook: the last re-lettered sign panel (world position, facing).</summary>
    public static Vector3? SignAt; public static Vector3 SignNormal;

    public static Texture2D? For(string letter)
    {
        if (_cache.TryGetValue(letter, out var t)) return t;
        var img = Image.LoadFromFile(GamePaths.Resolve("GFX\\map\\miscsigns2.jpg"));
        if (img == null || img.IsEmpty() || img.GetWidth() != 512) return _cache[letter] = null;
        if (img.IsCompressed()) img.Decompress();
        img.Convert(Image.Format.Rgb8);
        var src = (Image)img.Duplicate();
        // erase the A: the blank panel strip beside it, tiled over the glyph box (and a 3 px margin)
        for (int y = GY - 3; y <= GY + GH + 3; y++)
            for (int x = GX - 3; x <= GX + GW + 2; x++)
                img.SetPixel(x, y, src.GetPixel(BlankX + (x - GX + 3) % BlankW, y));
        // the new letter, 4x4 supersampled, coloured by the grain of the original A/E at that spot
        for (int y = 0; y < GH; y++)
            for (int x = 0; x < GW; x++)
            {
                int hit = 0;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                        if (Inside(letter, x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f)) hit++;
                if (hit == 0) continue;
                float cover = hit / 16f;
                // grain: the E of GATE (left of the A) where it's bright, else a plain off-white
                var e = src.GetPixel(407 + x % 25, GY + y);
                float g = e.V > 0.75f ? e.V : 0.9f;
                var ink = new Color(g, g, g);
                var bg = img.GetPixel(GX + x, GY + y);
                img.SetPixel(GX + x, GY + y, bg.Lerp(ink, cover));
            }
        if (System.Array.Find(CmdArgs.All, a => a.StartsWith("--gatesign-dump=")) is { } dump) img.SavePng($"{dump[16..]}/gatesign_{letter}.png");
        img.GenerateMipmaps();
        var tex = ImageTexture.CreateFromImage(img);
        tex.ResourceName = $"miscsigns2_gate{letter}";
        return _cache[letter] = tex;
    }

    /// <summary>Is a point (glyph pixels: 0..GW across, 0..GH down) inside the letter?</summary>
    static bool Inside(string letter, float u, float v)
    {
        float s = Stroke, w = GW, h = GH;
        bool Box(float x0, float y0, float x1, float y1) => u >= x0 && u < x1 && v >= y0 && v < y1;
        // a rounded rectangle (corner radius r; left corners square when squareLeft)
        bool Round(float x0, float y0, float x1, float y1, float r, bool squareLeft)
        {
            if (!Box(x0, y0, x1, y1)) return false;
            r = Mathf.Min(r, Mathf.Min(x1 - x0, y1 - y0) / 2);
            float cx = Mathf.Clamp(u, x0 + r, x1 - r), cy = Mathf.Clamp(v, y0 + r, y1 - r);
            if (squareLeft && u < x0 + r) return true;
            return (u - cx) * (u - cx) + (v - cy) * (v - cy) <= r * r;
        }
        bool Ring(bool squareLeft) => Round(0, 0, w, h, 15, squareLeft) && !Round(s, s, w - s, h - s, 15 - s * 0.6f, squareLeft);
        return letter switch
        {
            "C" => Ring(false) && !Box(w * 0.5f, h * 0.34f, w + 1, h * 0.66f),
            "D" => Ring(true),
            "E" => Box(3, 0, s + 3, h) || Box(3, 0, w - 4, s) || Box(3, h / 2 - s / 2, w - 8, h / 2 + s / 2) || Box(3, h - s, w - 4, h),
            "F" => Box(3, 0, s + 3, h) || Box(3, 0, w - 4, s) || Box(3, h / 2 - s / 2, w - 8, h / 2 + s / 2),
            "G" => (Ring(false) && !Box(w * 0.5f, h * 0.3f, w + 1, h * 0.5f)) || Box(w * 0.5f, h * 0.5f, w, h * 0.5f + s),
            "H" => Box(1, 0, s + 1, h) || Box(w - s - 1, 0, w - 1, h) || Box(1, h / 2 - s / 2, w - 1, h / 2 + s / 2),
            _ => false,
        };
    }

    /// <summary>A gate room past A and B: its surfaces textured with the sign atlas get the letter's copy.</summary>
    public static void Apply(RoomInstance r, Node3D node)
    {
        if (r.Template.Name != "gateaentrance" || !r.Extra.TryGetValue("gate", out var g) || g is not string letter || letter is "" or "A" or "B") return;
        if (For(letter) is not { } tex) return;
        int n = 0;
        foreach (var mi in Meshes(node))
        {
            if (mi.Mesh == null) continue;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
                if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is ShaderMaterial sm
                    && sm.GetShaderParameter(Sn.Of("diffuse_tex")).AsGodotObject() is Texture2D d && d.ResourceName == "miscsigns2.jpg")
                {
                    var copy = (ShaderMaterial)sm.Duplicate();
                    copy.SetShaderParameter(Sn.Of("diffuse_tex"), tex);
                    mi.SetSurfaceOverrideMaterial(i, copy);
                    n++;
                    // where the panel is (for --gatesign-look): the triangles whose UVs are on the GATE A panel
                    var arr = mi.Mesh.SurfaceGetArrays(i);
                    var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var uv2 = arr[(int)Mesh.ArrayType.TexUV2].VariantType != Variant.Type.Nil ? arr[(int)Mesh.ArrayType.TexUV2].AsVector2Array() : null;
                    var uv1 = arr[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                    var norms = arr[(int)Mesh.ArrayType.Normal].AsVector3Array();
                    foreach (var uvs in new[] { uv1, uv2 })
                    {
                        if (uvs == null) continue;
                        Vector3 sum = Vector3.Zero, nsum = Vector3.Zero; int c = 0;
                        for (int k = 0; k < verts.Length && k < uvs.Length; k++)
                        {
                            var uv = uvs[k] - new Vector2(Mathf.Floor(uvs[k].X), Mathf.Floor(uvs[k].Y));
                            if (uv.X > 175 / 512f && uv.X < 505 / 512f && uv.Y > 340 / 512f && uv.Y < 440 / 512f) { sum += verts[k]; if (k < norms.Length) nsum += norms[k]; c++; }
                        }
                        if (c > 0)
                        {
                            // the room isn't in the tree yet (no global transforms): up the chain by hand
                            var xf = Transform3D.Identity;
                            for (Node? p = mi; p != null && p != node.GetParent(); p = p.GetParent()) if (p is Node3D p3) xf = p3.Transform * xf;
                            SignAt = xf * (sum / c);
                            // no normals in the mesh: face out of the room toward its middle
                            SignNormal = nsum.LengthSquared() > 1e-6f ? (xf.Basis * (nsum / c)).Normalized() : (node.Position - SignAt.Value) with { Y = 0 };
                            SignNormal = SignNormal.Normalized();
                        }
                    }
                }
        }
        GD.Print($"GateSign: gate {letter} sign on {n} surface(s) of {r.Template.Name} ({r.GridX},{r.GridY}) panel at {SignAt} facing {SignNormal}");
    }

    static IEnumerable<MeshInstance3D> Meshes(Node n)
    {
        if (n is MeshInstance3D m) yield return m;
        foreach (var c in n.GetChildren())
            foreach (var x in Meshes(c)) yield return x;
    }
}
