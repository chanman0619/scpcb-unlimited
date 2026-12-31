using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for the 178-187 batch, sixth part: SCP-185 and the room built to listen to it in.</summary>
public static class AnnexModels21f
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Green => C(0.2f, 0.25f, 0.16f, 0.85f); static StandardMaterial3D Rubber => C(0.07f, 0.07f, 0.07f, 0.95f); static StandardMaterial3D Lit(float r, float g, float b, float e = 1.4f) => C(r, g, b, 0.6f, 0, e);

    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "radio185": Radio(r); return true;
            case "ears185": On(r, "", n => Ears(n, V(0, 0, 0))); return true;
            case "earrack185": On(r, "", Rack); return true;
            case "foam185": On(r, "", Foam); return true;
            case "mics185": On(r, "", Mics); return true;
            case "tape185": On(r, "", Tape); return true;
            case "table185": On(r, "", n => { RBox(n, V(0, 0.75f, 0), V(1.5f, 0.05f, 0.8f), 0.008f, C(0.13f, 0.14f, 0.13f, 0.95f)); foreach (int a in new[] { -1, 1 }) { foreach (int b in new[] { -1, 1 }) { RBox(n, V(a * 0.68f, 0.375f, b * 0.33f), V(0.05f, 0.72f, 0.05f), 0.004f, Metal(0.4f)); Cyl(n, V(a * 0.68f, 0.012f, b * 0.33f), 0.045f, 0.024f, Rubber, null, 18); } RBox(n, V(a * 0.68f, 0.16f, 0), V(0.035f, 0.035f, 0.62f), 0.004f, Metal(0.4f)); } }); return true;
            case "list185": On(r, "", List); return true;
            case "onair185": Air(r); return true;
        }
        return AnnexModels21g.Make(name, r) || AnnexModels22.Make(name, r);
    }

    /// <summary>An R-105M: a green steel case that's meant for somebody's back, and what somebody has done to the front of it. Stands on y = 0, front at -z. "Lcd" is the lit window.</summary>
    static void Radio(Node3D r)
    {
        On(r, "", n =>
        {
            const float W = 0.4f, H = 0.36f, D = 0.2f; var g = Green; RBox(n, V(0, H / 2 + 0.012f, 0), V(W, H, D), 0.014f, g); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * (W / 2 - 0.03f), 0.006f, 0), V(0.03f, 0.016f, D - 0.03f), 0.004f, Rubber); foreach (float y in new[] { 0.09f, 0.3f }) RBox(n, V(s * (W / 2 + 0.006f), y, 0.01f), V(0.016f, 0.05f, 0.05f), 0.004f, Metal(0.6f)); }
            RBox(n, V(0, H / 2 + 0.012f, -D / 2 - 0.002f), V(W - 0.03f, H - 0.035f, 0.008f), 0.003f, C(0.16f, 0.2f, 0.13f, 0.8f));
            // the tuning window, its knob, two smaller ones, a meter
            RBox(n, V(0.09f, 0.305f, -D / 2 - 0.008f), V(0.14f, 0.05f, 0.008f), 0.002f, C(0.75f, 0.72f, 0.56f, 0.6f)); for (int k = 0; k < 13; k++) RBox(n, V(0.15f - k * 0.01f, 0.299f + k % 4 / 3 * 0.003f, -D / 2 - 0.0123f), V(0.0012f, k % 4 == 0 ? 0.022f : 0.013f, 0.0008f), 0.0002f, Dark); RBox(n, V(0.066f, 0.305f, -D / 2 - 0.0125f), V(0.0018f, 0.044f, 0.0008f), 0.0002f, C(0.7f, 0.1f, 0.06f));
            void Knob(float x, float y, float rad) { Cyl(n, V(x, y, -D / 2 - 0.006f), rad * 1.35f, 0.004f, C(0.6f, 0.62f, 0.56f, 0.7f), V(90, 0, 0), 28); Cyl(n, V(x, y, -D / 2 - 0.018f), rad, 0.024f, Rubber, V(90, 0, 0), 18); RBox(n, V(x + rad * 0.3f, y + rad * 0.5f, -D / 2 - 0.031f), V(0.003f, rad * 0.9f, 0.002f), 0.0005f, C(0.9f, 0.9f, 0.85f), V(0, 0, -30)); }
            Knob(-0.02f, 0.3f, 0.024f); Knob(-0.1f, 0.312f, 0.014f); Knob(-0.155f, 0.312f, 0.014f); for (int i = 0; i < 3; i++) { Cyl(n, V(-0.095f - i * 0.028f, 0.262f, -D / 2 - 0.008f), 0.005f, 0.014f, Metal(0.9f), V(90, 0, 0), 12); Cyl(n, V(-0.095f - i * 0.028f, 0.266f, -D / 2 - 0.018f), 0.0025f, 0.016f, Metal(1f), V(65, 0, 0), 8); }
            // the speaker grille
            RBox(n, V(-0.115f, 0.13f, -D / 2 - 0.0065f), V(0.12f, 0.15f, 0.004f), 0.003f, C(0.1f, 0.12f, 0.08f, 0.9f)); for (int k = 0; k < 9; k++) RBox(n, V(-0.115f, 0.072f + k * 0.0145f, -D / 2 - 0.0095f), V(0.11f, 0.006f, 0.005f), 0.001f, g);
            // and the keypad: a cut in the case, a pocket calculator's worth of keys, tape and solder
            RBox(n, V(0.075f, 0.135f, -D / 2 - 0.012f), V(0.17f, 0.2f, 0.02f), 0.003f, C(0.62f, 0.6f, 0.53f, 0.9f), V(0, 0, 1.6f)); for (int y = 0; y < 4; y++) for (int x = 0; x < 3; x++) RBox(n, V(0.115f - x * 0.036f + ((x * 7 + y * 5) % 3 - 1) * 0.0012f, 0.158f - y * 0.031f, -D / 2 - 0.024f), V(0.026f, 0.021f, 0.008f), 0.003f, x + y * 3 is 9 ? C(0.6f, 0.16f, 0.1f, 0.8f) : x + y * 3 is 11 ? C(0.16f, 0.4f, 0.2f, 0.8f) : C(0.2f, 0.2f, 0.21f, 0.8f), V(0, 0, (x * 5 + y * 3) % 5 - 2));
            RBox(n, V(0.075f, 0.208f, -D / 2 - 0.0225f), V(0.142f, 0.036f, 0.006f), 0.002f, Dark); foreach (var (x, y, a) in new[] { (0.16f, 0.21f, 20f), (-0.008f, 0.06f, -15f), (0.158f, 0.055f, -24f) }) RBox(n, V(x, y, -D / 2 - 0.0232f), V(0.04f, 0.016f, 0.0012f), 0.0003f, C(0.42f, 0.42f, 0.4f, 0.8f), V(0, 0, a));
            foreach (var (c, k) in new[] { (C(0.65f, 0.1f, 0.08f), 0), (C(0.75f, 0.62f, 0.12f), 1), (C(0.12f, 0.2f, 0.55f), 2) }) Tube(n, new[] { V(-0.005f, 0.17f + k * 0.012f, -D / 2 - 0.016f), V(-0.03f - k * 0.004f, 0.2f + k * 0.01f, -D / 2 - 0.036f), V(-0.045f, 0.232f - k * 0.006f, -D / 2 - 0.02f), V(-0.05f + k * 0.008f, 0.248f, -D / 2 - 0.004f) }, _ => 0.0022f, c, 14, 7);
            // aerial, strap, handset on its hook
            Cyl(n, V(-0.17f, H + 0.03f, 0.05f), 0.012f, 0.04f, Rubber, null, 14); Tube(n, new[] { V(-0.17f, H + 0.04f, 0.05f), V(-0.172f, H + 0.3f, 0.055f), V(-0.18f, H + 0.62f, 0.07f) }, t => 0.004f - 0.002f * t, Metal(0.9f), 10, 7);
            Tube(n, new[] { V(0.17f, H, 0.02f), V(0.12f, H + 0.075f, 0.025f), V(0, H + 0.095f, 0.03f), V(-0.08f, H + 0.072f, 0.025f), V(-0.12f, H, 0.02f) }, _ => 0.009f, C(0.3f, 0.24f, 0.14f, 1), 22, 8);
            RBox(n, V(W / 2 + 0.034f, 0.23f, 0), V(0.026f, 0.15f, 0.034f), 0.01f, Rubber); foreach (float y in new[] { 0.165f, 0.295f }) Cyl(n, V(W / 2 + 0.03f, y, 0), 0.025f, 0.03f, Rubber, V(0, 0, 90), 22); var cord = new List<Vector3>(); for (int k = 0; k <= 60; k++) { float t = k / 60f, a = t * Mathf.Tau * 11; cord.Add(V(W / 2 + 0.045f - 0.035f * t + Mathf.Cos(a) * 0.007f, 0.15f - 0.09f * Mathf.Sin(t * Mathf.Pi) - 0.09f * t, -0.03f * t + Mathf.Sin(a) * 0.007f)); } Tube(n, cord, _ => 0.0022f, Rubber, 180, 6);
        });
        Part(r, "Lcd", n => { RBox(n, V(0.075f, 0.208f, -0.1262f), V(0.13f, 0.025f, 0.0012f), 0.0003f, Lit(0.42f, 0.55f, 0.2f, 0.7f)); for (int k = 0; k < 4; k++) foreach (float y in new[] { 0.2025f, 0.2135f }) foreach (int s in new[] { -1, 1 }) RBox(n, V(0.112f - k * 0.024f + s * 0.0055f, y, -0.1271f), V(0.0022f, 0.0082f, 0.0006f), 0.0002f, Dark); });
    }
    static void Part(Node3D r, string name, Action<Node3D> build) { r.AddChild(new Node3D { Name = name }); On(r, name, build); }

    static void Ears(Node3D n, Vector3 at)
    {
        var red = C(0.55f, 0.12f, 0.08f, 0.8f); foreach (int s in new[] { -1, 1 }) { var c = at + V(s * 0.072f, 0.045f, 0); BallHi(n, c + V(s * 0.012f, 0, 0), 0.042f, red, V(0.55f, 1.05f, 0.85f)); Torus(n, c - V(s * 0.012f, 0, 0), 0.03f, 0.013f, Rubber, V(0, 0, 90)); }
        var p = new List<Vector3>(); for (int k = 0; k <= 16; k++) { float a = Mathf.Pi * k / 16; p.Add(at + V(Mathf.Cos(a) * 0.082f, 0.075f + Mathf.Sin(a) * 0.105f, 0)); } Tube(n, p, _ => 0.0075f, Rubber, 40, 8);
    }
    /// <summary>A board of pegs by the door: four pairs of ear defenders, and one peg with nothing on it.</summary>
    static void Rack(Node3D n) { RBox(n, V(0, 0, -0.011f), V(1.25f, 0.16f, 0.022f), 0.004f, AnnexKit.Mat("wood.jpg", new Color(0.7f, 0.64f, 0.56f))); for (int k = 0; k < 5; k++) { float x = -0.5f + k * 0.25f; Cyl(n, V(x, 0.02f, -0.05f), 0.009f, 0.09f, Metal(0.8f), V(78, 0, 0), 12); if (k != 3) Ears(n, V(x, -0.155f, -0.065f)); } }

    /// <summary>A metre and a bit of anechoic wall: wedges, turned about.</summary>
    static void Foam(Node3D n)
    {
        const int N = 4; const float S = 0.3f; var m = C(0.11f, 0.115f, 0.13f, 1); var m2 = C(0.085f, 0.09f, 0.1f, 1);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                bool up = (x + y) % 2 == 0; var c = V((x - (N - 1) / 2f) * S, (y - (N - 1) / 2f) * S, 0); for (int k = 0; k < 3; k++) { var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); float w = S / 3, o = (k - 1) * w; Vector3 P(float a, float b, float z) => c + (up ? V(o + a, b, z) : V(b, o + a, z)); float h = S / 2 - 0.002f, e = w / 2 - 0.001f; const float D = 0.17f; void T(params Vector3[] q) { var nr = (q[1] - q[0]).Cross(q[2] - q[0]).Normalized(); if (nr.Dot(q[0] + q[1] + q[2] - 3 * (c + V(up ? o : 0, up ? 0 : o, -0.02f))) < 0) { (q[1], q[2]) = (q[2], q[1]); } else nr = -nr; foreach (var p in q) { st.SetNormal(-nr); st.SetUV(Vector2.Zero); st.AddVertex(p); } } T(P(-e, -h, 0), P(-e, h, 0), P(0, h, -D)); T(P(-e, -h, 0), P(0, h, -D), P(0, -h, -D)); T(P(e, -h, 0), P(e, h, 0), P(0, h, -D)); T(P(e, -h, 0), P(0, h, -D), P(0, -h, -D)); T(P(-e, h, 0), P(e, h, 0), P(0, h, -D)); T(P(-e, -h, 0), P(e, -h, 0), P(0, -h, -D)); Inst(Keep(st), k == 1 ? m2 : m, n); }
            }
    }

    /// <summary>Three microphones on booms, leaning in from the back of the table.</summary>
    static void Mics(Node3D n)
    {
        for (int k = 0; k < 3; k++)
        {
            float x = (k - 1) * 0.85f; var b = V(x, 0, 0.75f - Mathf.Abs(k - 1) * 0.35f); var top = b + V(0, 1.55f, 0); var tip = V((k - 1) * 0.32f, 1.12f, -0.12f + Mathf.Abs(k - 1) * 0.1f); Cyl(n, b + V(0, 0.015f, 0), 0.16f, 0.03f, Metal(0.35f), null, 28); Tube(n, new[] { b + V(0, 0.02f, 0), top }, _ => 0.011f, Metal(0.7f), 4, 10); BallHi(n, top, 0.026f, Rubber);
            var back = top + (top - tip).Normalized() * 0.3f; Tube(n, new[] { back, tip }, _ => 0.008f, Metal(0.7f), 4, 10); BallHi(n, back, 0.036f, Metal(0.4f)); var d = (V(0, 0.95f, -0.15f) - tip).Normalized(); Tube(n, new[] { tip - d * 0.02f, tip + d * 0.1f }, _ => 0.02f, C(0.1f, 0.1f, 0.11f, 0.7f), 3, 16); BallHi(n, tip + d * 0.115f, 0.032f, C(0.3f, 0.31f, 0.32f, 0.8f)); Tube(n, new[] { tip, (tip + top) / 2 - V(0, 0.09f, 0), top - V(0.02f, 0.06f, 0), b + V(0.03f, 0.8f, 0.02f), b + V(0.02f, 0.03f, 0.05f), b + V(0.3f - x * 0.3f, 0.008f, 0.5f) }, _ => 0.0045f, Rubber, 40, 7);
        }
    }

    /// <summary>The recording desk for the booth: two reel machines, a level meter, a patch of keys.</summary>
    static void Tape(Node3D n)
    {
        RBox(n, V(0, 0.74f, 0), V(2.0f, 0.05f, 0.7f), 0.008f, C(0.2f, 0.17f, 0.13f, 0.9f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.95f, 0.36f, 0), V(0.05f, 0.72f, 0.64f), 0.006f, C(0.17f, 0.15f, 0.12f, 0.9f));
        for (int k = 0; k < 2; k++)
        {
            float x = 0.55f - k * 0.62f; RBox(n, V(x, 0.95f, 0.18f), V(0.54f, 0.37f, 0.24f), 0.01f, C(0.24f, 0.26f, 0.27f, 0.8f)); RBox(n, V(x, 0.95f, 0.058f), V(0.5f, 0.33f, 0.006f), 0.003f, C(0.46f, 0.47f, 0.46f, 0.8f)); foreach (int s in new[] { -1, 1 }) { var c = V(x + s * 0.125f, 1.02f, 0.046f); Cyl(n, c, 0.095f, 0.004f, C(0.7f, 0.71f, 0.7f, 0.6f), V(90, 0, 0), 34); Cyl(n, c + V(0, 0, 0.004f), 0.05f + 0.03f * (s > 0 ? 1 : 0), 0.012f, C(0.2f, 0.12f, 0.08f, 0.8f), V(90, 0, 0), 32); Cyl(n, c - V(0, 0, 0.005f), 0.018f, 0.01f, Dark, V(90, 0, 0), 18); }
            RBox(n, V(x, 0.872f, 0.045f), V(0.12f, 0.035f, 0.02f), 0.003f, Dark); for (int i = 0; i < 5; i++) RBox(n, V(x - 0.1f + i * 0.05f, 0.815f, 0.05f), V(0.034f, 0.022f, 0.016f), 0.003f, i == 1 ? C(0.6f, 0.1f, 0.08f, 0.7f) : C(0.15f, 0.15f, 0.16f, 0.7f));
        }
        RBox(n, V(-0.68f, 0.86f, 0.16f), V(0.42f, 0.2f, 0.24f), 0.01f, C(0.24f, 0.26f, 0.27f, 0.8f)); RBox(n, V(-0.68f, 0.88f, 0.038f), V(0.2f, 0.1f, 0.006f), 0.002f, Lit(0.85f, 0.74f, 0.45f, 0.5f)); RBox(n, V(-0.7f, 0.875f, 0.0335f), V(0.003f, 0.075f, 0.002f), 0.0005f, Dark, V(0, 0, 32));
    }

    /// <summary>What it's been tuned to, on a card as big as a door panel: columns of years, ticks, and some of it inked out.</summary>
    static void List(Node3D n) { RBox(n, V(0, 0, -0.008f), V(0.94f, 1.24f, 0.016f), 0.003f, Metal(0.4f)); Inst(new QuadMesh { Size = new Vector2(0.88f, 1.18f) }, Tex("list185.png", 1, 0.9f), n, V(0, 0, -0.0185f), V(0, 180, 0)); }
    static void Air(Node3D r) { On(r, "", n => RBox(n, V(0, 0, -0.05f), V(0.5f, 0.2f, 0.1f), 0.01f, Metal(0.35f))); Part(r, "Lamp", n => Inst(new QuadMesh { Size = new Vector2(0.45f, 0.155f) }, Lamp(), n, V(0, 0, -0.1015f), V(0, 180, 0))); }
    static StandardMaterial3D? _lamp; static StandardMaterial3D Lamp() { if (_lamp != null) return _lamp; var t = ScpcbD.World.TextureCache.Load(AssetPath("onair185.png")); return _lamp = new StandardMaterial3D { AlbedoTexture = t, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }; }
}
