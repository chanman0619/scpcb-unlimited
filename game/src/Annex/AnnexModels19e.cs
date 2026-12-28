using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Modelling passes for 156-165 (2026-12-27): SCP-165's dune as one wind-shaped surface, SCP-164's squid.</summary>
public static class AnnexModels19e
{
    /// <summary>A crescent dune: a long back that rises toward the crest, a steep lee side toward -z between two horns, ripples
    /// across the wind, and an edge that runs out to nothing.</summary>
    internal static void Dune(Node3D r)
    {
        var noise = new FastNoiseLite { Seed = 165, Frequency = 0.9f }; const int Rings = 34, Seg = 96;
        float Edge(float a) => 1.42f + 0.22f * noise.GetNoise2D(Mathf.Cos(a) * 1.6f, Mathf.Sin(a) * 1.6f) + 0.05f * noise.GetNoise2D(Mathf.Cos(a) * 7f, Mathf.Sin(a) * 7f);
        float H(float x, float z, float q)
        {
            float body = Mathf.Pow(Mathf.Max(0, 1 - q * q), 1.25f);
            float crest = -0.28f + 0.42f * x * x * -1f + 0.06f * Mathf.Sin(x * 3.1f);                              // the crest curves back to the horns
            float back = Mathf.SmoothStep(1.25f, crest, z), lee = Mathf.SmoothStep(crest - 0.3f, crest, z);       // long slope behind, short one in front
            float h = body * (0.16f + 0.68f * (z > crest ? back : lee));
            float lines = Mathf.Sin((z + 0.16f * Mathf.Sin(x * 2.2f + 0.6f) + 0.1f * noise.GetNoise2D(x * 2, z * 2)) * 30f);
            return h + (z > crest ? 0.024f : 0.006f) * lines * Mathf.SmoothStep(0, 0.35f, body) + 0.02f * body * noise.GetNoise2D(x * 5, z * 5);
        }
        var p = new Vector3[Rings + 1, Seg];
        for (int i = 0; i <= Rings; i++) for (int k = 0; k < Seg; k++) { float a = k * Mathf.Tau / Seg, q = i / (float)Rings, d = Edge(a) * q, x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d * 0.92f; p[i, k] = new Vector3(x, 0.003f + Mathf.Max(0, H(x, z, q)), z); }
        var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetSmoothGroup(0);
        void V(Vector3 v) { float t = 0.9f + 0.1f * noise.GetNoise2D(v.X * 11, v.Z * 11) + 0.05f * Mathf.Sin(v.Y * 60) + 0.1f * noise.GetNoise2D(v.X * 90, v.Z * 90); st.SetColor(new Color(0.63f * t, 0.52f * t, 0.36f * t)); st.SetUV(new Vector2(v.X, v.Z) * 0.9f); st.AddVertex(v); }
        for (int i = 0; i < Rings; i++) for (int k = 0; k < Seg; k++)
        {
            int j = (k + 1) % Seg; if (i > 0) { V(p[i, k]); V(p[i + 1, j]); V(p[i, j]); } V(p[i, k]); V(p[i + 1, k]); V(p[i + 1, j]);
        }
        st.Index(); st.GenerateNormals(); var mi = new MeshInstance3D { Name = "Sand", Mesh = st.Commit(), MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dune165.gdshader") }, ExtraCullMargin = 2 }; r.AddChild(mi);   // (what moves it: Scp165.View)
    }

    /// <summary>Swims mantle first, toward -z: a smooth mottled mantle, two rippled fins, flat gold eyes, eight arms and the two long ones.</summary>
    internal static void Squid(Node3D root)
    {
        var r = Sub(root, "", default); r.Scale = Vector3.One * 1.5f;
        var s = C(0.66f, 0.43f, 0.41f, 0.45f); var d = C(0.42f, 0.2f, 0.22f, 0.5f); var pale = C(0.76f, 0.6f, 0.56f, 0.45f);
        Tube(r, new[] { V(0, 0, -0.122f), V(0, 0, -0.1f), V(0, 0, -0.06f), V(0, 0, -0.02f), V(0, 0, 0.016f) }, t => 0.002f + 0.0275f * Mathf.Sin(Mathf.Pi * Mathf.Pow(Mathf.Clamp(t, 0, 1), 0.8f) * 0.72f), s, 32, 26, true);
        Torus(r, V(0, 0, 0.0145f), 0.0225f, 0.0028f, pale, V(90, 0, 0));
        foreach (int k in new[] { -1, 1 })
        {
            Blob(r, V(k * 0.025f, 0.003f, -0.083f), 0.026f, pale, V(1.15f, 0.12f, 1.15f), 164 + k, 0.08f, 14, 24);
            BallHi(r, V(k * 0.019f, 0.003f, 0.031f), 0.0115f, C(0.7f, 0.55f, 0.2f, 0.2f)); BallHi(r, V(k * 0.0275f, 0.003f, 0.032f), 0.0052f, C(0.02f, 0.02f, 0.02f, 0.1f), V(0.6f, 0.6f, 1.5f)); Torus(r, V(k * 0.0235f, 0.003f, 0.0315f), 0.0085f, 0.0016f, d, V(0, 0, 90));
            Tube(r, new[] { V(k * 0.007f, -0.006f, 0.045f), V(k * 0.02f, -0.012f, 0.1f), V(k * 0.011f, -0.004f, 0.155f), V(k * 0.02f, 0.004f, 0.2f) }, t => t < 0.86f ? 0.0021f : 0.0021f + 0.0034f * Mathf.Sin((t - 0.86f) / 0.14f * Mathf.Pi), pale, 30, 8);
        }
        Ball(r, V(0, 0, 0.03f), 0.0195f, s, V(1, 0.9f, 1.2f)); Tube(r, new[] { V(0, -0.017f, 0.012f), V(0, -0.0215f, 0.026f), V(0, -0.02f, 0.036f) }, t => Mathf.Lerp(0.0075f, 0.0045f, t), pale, 10, 14);
        for (int i = 0; i < 8; i++) { float a = (i + 0.5f) * Mathf.Tau / 8; var e = V(Mathf.Cos(a), Mathf.Sin(a), 0); float c = 0.006f * (i % 3 - 1); Tube(r, new[] { e * 0.01f + V(0, 0, 0.043f), e * 0.019f + V(c, 0, 0.066f), e * 0.021f + V(c * 1.6f, c, 0.09f), e * 0.01f + V(-c, c, 0.118f) }, t => Mathf.Lerp(0.0058f, 0.0009f, t), i % 2 == 0 ? s : d, 20, 9); }
        var g = new Random(164); for (int i = 0; i < 46; i++) { float t = (float)g.NextDouble(); float u = 0.12f + 0.74f * (float)g.NextDouble(), a = (float)g.NextDouble() * Mathf.Tau, q = u * 4, rad = 0.002f + 0.0275f * Mathf.Sin(Mathf.Pi * Mathf.Pow(u, 0.8f) * 0.72f), z = q < 1 ? Mathf.Lerp(-0.122f, -0.1f, q) : q < 2 ? Mathf.Lerp(-0.1f, -0.06f, q - 1) : q < 3 ? Mathf.Lerp(-0.06f, -0.02f, q - 2) : Mathf.Lerp(-0.02f, 0.016f, q - 3); Ball(r, V(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, z), 0.0014f + 0.0016f * t, i % 3 == 0 ? pale : d, V(1, 0.5f, 1)); }
    }
}
