using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;

namespace ScpcbD.Annex;

/// <summary>What SCP-175 turns into: a plan of one section of the site with an X on it, in the hand of whoever hid the thing. Clear maps, no
/// puzzles (user 2026-12-22). Drawn once each in a small viewport.</summary>
public partial class Map175 : Control
{
    public enum Hand { Guard, Janitor, Researcher, Child }
    public sealed class Plan { public Hand By; public string Title = "", Clue = ""; public readonly List<(Vector2 at, string label)> Rooms = new(); public readonly List<(int a, int b)> Ways = new(); public Vector2 X; }
    Plan? _p; Random _g = new(1); Font _f = null!;
    static readonly Vector2I Page = new(600, 800);

    static ImageTexture? _blank;
    /// <summary>The sheet at rest: yellow, brittle-looking, empty.</summary>
    public static Texture2D Blank()
    {
        if (_blank != null) return _blank; var im = Image.CreateEmpty(150, 200, false, Image.Format.Rgb8); var n = new FastNoiseLite { Seed = 175, Frequency = 0.03f }; var f = new FastNoiseLite { Seed = 9, Frequency = 0.25f };
        for (int y = 0; y < 200; y++) for (int x = 0; x < 150; x++) { float e = Mathf.Min(Mathf.Min(x, 149 - x), Mathf.Min(y, 199 - y)) / 26f; float k = 0.86f + 0.13f * n.GetNoise2D(x, y) + 0.05f * f.GetNoise2D(x, y) - 0.32f * Mathf.Max(0, 1 - e); im.SetPixel(x, y, new Color(k, k * 0.97f, k * 0.88f)); } im.GenerateMipmaps(); return _blank = ImageTexture.CreateFromImage(im);
    }
    public static (Texture2D tex, SubViewport vp) Draw(Plan p, int seed, Node under)
    {
        var vp = new SubViewport { Size = Page, Disable3D = true, TransparentBg = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Once }; var c = new Map175 { _p = p, _g = new Random(seed), Size = Page }; vp.AddChild(c); under.AddChild(vp); return (vp.GetTexture(), vp);
    }

    public override void _Draw()
    {
        if (_p is not { } p) return; _f = p.By == Hand.Guard ? new SystemFont { FontNames = new[] { "Courier New", "monospace" }, FontWeight = 700 } : AnnexDocs.Journal; var all = new Rect2(Vector2.Zero, Page);
        var (bg, ink, red) = p.By switch { Hand.Guard => (new Color(0.86f, 0.88f, 0.82f), new Color(0.1f, 0.16f, 0.38f), new Color(0.72f, 0.08f, 0.06f)), Hand.Janitor => (new Color(0.66f, 0.5f, 0.33f), new Color(0.17f, 0.13f, 0.1f), new Color(0.12f, 0.09f, 0.07f)), Hand.Researcher => (new Color(0.94f, 0.95f, 0.9f), new Color(0.25f, 0.25f, 0.28f), new Color(0.65f, 0.1f, 0.1f)), _ => (new Color(0.96f, 0.95f, 0.92f), new Color(0.15f, 0.3f, 0.75f), new Color(0.88f, 0.1f, 0.12f)) }; DrawRect(all, bg);
        if (p.By == Hand.Researcher) { for (int i = 0; i <= 30; i++) DrawLine(new Vector2(i * 20, 0), new Vector2(i * 20, 800), new Color(0.55f, 0.75f, 0.72f, i % 5 == 0 ? 0.75f : 0.35f), 1); for (int i = 0; i <= 40; i++) DrawLine(new Vector2(0, i * 20), new Vector2(600, i * 20), new Color(0.55f, 0.75f, 0.72f, i % 5 == 0 ? 0.75f : 0.35f), 1); }
        if (p.By == Hand.Janitor) for (int i = 0; i < 90; i++) { var a = new Vector2(_g.Next(600), _g.Next(800)); DrawLine(a, a + new Vector2(_g.Next(-60, 60), _g.Next(-9, 9)), new Color(0.5f, 0.36f, 0.22f, 0.35f), 1 + _g.Next(2)); } if (p.By == Hand.Guard) { DrawRect(new Rect2(18, 18, 564, 764), ink, false, 2); DrawLine(new Vector2(18, 82), new Vector2(582, 82), ink, 2); }
        if (p.By == Hand.Child) { DrawCircle(new Vector2(545, 50), 34, new Color(0.98f, 0.8f, 0.1f)); for (int i = 0; i < 9; i++) { float a = i * 0.7f; Wob(new Vector2(545, 50) + Vector2.FromAngle(a) * 42, new Vector2(545, 50) + Vector2.FromAngle(a) * 64, new Color(0.98f, 0.75f, 0.1f), 5, 2); } }
        T(p.Title, new Vector2(34, 62), p.By == Hand.Guard ? 24 : 38, ink); if (p.Rooms.Count == 0) return;
        float x0 = p.Rooms.Min(r => r.at.X), x1 = p.Rooms.Max(r => r.at.X), y0 = p.Rooms.Min(r => r.at.Y), y1 = p.Rooms.Max(r => r.at.Y); float s = Mathf.Min(520 / (x1 - x0 + 1.2f), 570 / (y1 - y0 + 1.2f)); s = Mathf.Min(s, 110); var mid = new Vector2(300, 400); Vector2 At(Vector2 q) => mid + new Vector2(q.X - (x0 + x1) / 2, (y0 + y1) / 2 - q.Y) * s;
        float wide = Mathf.Clamp(s * 0.3f, 7, 26), pen = p.By switch { Hand.Guard => 2.2f, Hand.Janitor => 3.4f, Hand.Researcher => 1.8f, _ => 5 }, wob = p.By switch { Hand.Guard => 0, Hand.Janitor => 2.2f, Hand.Researcher => 0.5f, _ => 4 };
        // the halls: two walls each, the floor between them left clear
        foreach (var (a, b) in p.Ways) { var u = At(p.Rooms[a].at); var v = At(p.Rooms[b].at); var n = (v - u).Normalized().Orthogonal() * wide / 2; foreach (int k in new[] { -1, 1 }) Wob(u + n * k, v + n * k, ink, pen, wob); }
        foreach (var (a, b) in p.Ways) DrawLine(At(p.Rooms[a].at), At(p.Rooms[b].at), bg, wide - pen); foreach (var (at, label) in p.Rooms) { var c = At(at); float h = wide * (label != "" ? 0.95f : 0.62f); var q = new Rect2(c - new Vector2(h, h), new Vector2(h, h) * 2); DrawRect(q, bg); if (label == "" && p.Ways.Count > 0) { DrawRect(new Rect2(c - new Vector2(wide, wide) * 0.4f, new Vector2(wide, wide) * 0.8f), bg); continue; } var e = new[] { q.Position, q.Position + new Vector2(q.Size.X, 0), q.End, q.Position + new Vector2(0, q.Size.Y) }; for (int i = 0; i < 4; i++) Wob(e[i], e[(i + 1) % 4], ink, pen, wob); }
        foreach (var (at, label) in p.Rooms) if (label != "") { int fs = p.By == Hand.Guard ? 12 : 18; var c = At(at); float w = _f.GetStringSize(label, HorizontalAlignment.Left, -1, fs).X; T(label, new Vector2(Mathf.Clamp(c.X - w / 2, 8, 592 - w), c.Y + wide + fs), fs, ink); }
        var x = At(p.X); float r = Mathf.Max(13, wide * 0.75f); foreach (int k in new[] { -1, 1 }) Wob(x + new Vector2(-r, -r * k), x + new Vector2(r, r * k), red, pen + 3.5f, wob); if (p.By is Hand.Guard or Hand.Child) DrawArc(x, r * 1.75f, 0, Mathf.Tau, 40, red, 2.5f);
        T(p.Clue, new Vector2(34, 752), p.By == Hand.Guard ? 20 : 34, red);
    }
    void T(string s, Vector2 at, int size, Color c) => DrawString(_f, at, s, HorizontalAlignment.Left, 560, size, c);
    void Wob(Vector2 a, Vector2 b, Color c, float w, float wob) { if (wob <= 0) { DrawLine(a, b, c, w); return; } int n = Math.Max(2, (int)(a.DistanceTo(b) / 14)); var o = a; for (int i = 1; i <= n; i++) { var q = a.Lerp(b, i / (float)n) + new Vector2((float)_g.NextDouble() - 0.5f, (float)_g.NextDouble() - 0.5f) * wob; DrawLine(o, q, c, w); if (w > 3) DrawCircle(q, w / 2, c); o = q; } }
}
