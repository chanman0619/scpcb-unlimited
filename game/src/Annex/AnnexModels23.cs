using System;
using System.Linq;
using Godot;
using ScpcbD.Core;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels14;
using static ScpcbD.Annex.AnnexModels17;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-198 (cups, the case and its arm), SCP-199 (ferns, gas balloons, the grate) and SCP-200 (the bed, the cocoon, and what comes out).</summary>
public static class AnnexModels23
{
    static StandardMaterial3D Metal(float k = 0.8f) => C(k * 0.5f, k * 0.53f, k * 0.55f, 0.7f);
    static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => AnnexModels17.RBox(r, at, size, round, m, rot);
    static StandardMaterial3D Clear(float r, float g, float b, float a) => new() { AlbedoColor = new Color(r, g, b, a), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.2f, MetallicSpecular = 0.5f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    static Vector2 P(float r, float y) => new(r, y);
    static StandardMaterial3D Green(float r, float g, float b) { var m = (StandardMaterial3D)C(r, g, b, 0.8f).Duplicate(); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; return m; }
    static Node3D Sub(Node3D r, string name, Vector3 at) { var n = new Node3D { Name = name, Position = at }; r.AddChild(n); return n; }
    static StandardMaterial3D Dark => C(0.13f, 0.135f, 0.14f, 0.8f); static StandardMaterial3D Murk => C(0.36f, 0.37f, 0.35f, 0.35f);

    public static readonly string[] Forms = { "mug", "can", "bottle", "foam", "shot" };

    public static bool Make(string name, Node3D r)
    {
        // "cup198mug": the real one, half full and unmarked. "ware198mug": an ordinary one, with a maker's mark on it
        for (int f = 0; f < Forms.Length; f++) { if (name == "cup198" + Forms[f]) { On(r, "", n => Cup(n, f, true)); return true; } if (name == "ware198" + Forms[f]) { On(r, "", n => Cup(n, f, false)); return true; } }
        for (int f = 0; f < Forms.Length; f++) if (name == "hold198" + Forms[f]) { var cp = new Node3D { Name = "Turned", RotationDegrees = new Vector3(0, 197, 0) }; r.AddChild(cp); On(cp, "", n => Cup(n, f, true, true)); foreach (var g in r.FindChildren("*", "MeshInstance3D", true, false)) if (g is MeshInstance3D { MaterialOverride: BaseMaterial3D { Transparency: not BaseMaterial3D.TransparencyEnum.Disabled } }) g.SetMeta(Sn.Of("see_thru"), true); var d = AnnexMesh.Inst(new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.01f, Height = 0.01f, RadialSegments = 48, Rings = 1 }, C(0.21f, 0.2f, 0.16f, 0.25f), r, Vector3.Zero, Vector3.Zero); d.Name = "Drink"; d.MaterialOverride = Hand198.Drink(); d.SetMeta(Sn.Of("own_mat"), true); Level(r, f, 0.02f); Hand198.Put(r, f); return true; }
        switch (name)
        {
            case "case198": Case198(r); return true;
            case "arm198": Arm198(r); return true;
            case "grip198": On(r, "", Grip198); return true;
            case "tray198": On(r, "", n => { RBox(n, V(0, 0.012f, 0), V(0.42f, 0.024f, 0.32f), 0.008f, Metal(0.9f)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.2f, 0.035f, 0), V(0.018f, 0.03f, 0.32f), 0.005f, Metal(0.7f)); Torus(n, V(0, 0.026f, 0), 0.055f, 0.005f, C(0.65f, 0.12f, 0.08f)); }); return true;
            case "bin198": On(r, "", n => { Inst(Lathe(new[] { P(0, 0.01f), P(0.16f, 0.01f), P(0.2f, 0.6f), P(0.21f, 0.62f), P(0.195f, 0.62f), P(0.16f, 0.05f), P(0, 0.05f) }, 32, 1, true), C(0.55f, 0.13f, 0.1f, 0.7f), n); var g = new Random(198); for (int i = 0; i < 9; i++) { float a = i * 2.4f, d = 0.03f + 0.012f * i; Cyl(n, V(Mathf.Cos(a) * d, 0.5f + 0.012f * i, Mathf.Sin(a) * d), 0.033f, 0.1f, i % 3 == 0 ? C(0.85f, 0.84f, 0.8f) : i % 3 == 1 ? C(0.2f, 0.36f, 0.6f, 0.4f) : C(0.6f, 0.2f, 0.16f, 0.4f), V(60 + 30 * (float)g.NextDouble(), i * 50, 20), 18); } }); return true;
            // SCP-199
            case "fern199": On(r, "", n => Fern199(n, 0)); return true;
            case "fern199b": On(r, "", n => Fern199(n, 1)); return true;
            case "fern199c": On(r, "", n => Fern199(n, 2)); return true;
            case "balloon199": On(r, "", n => Balloon(n, false)); return true;
            case "balloon199b": On(r, "", n => Balloon(n, true)); return true;
            case "flower199": On(r, "", Flower); return true;
            case "vase199": On(r, "", n => { Inst(Lathe(new[] { P(0, 0), P(0.05f, 0), P(0.065f, 0.06f), P(0.04f, 0.17f), P(0.05f, 0.2f), P(0.042f, 0.2f), P(0.034f, 0.17f), P(0, 0.05f) }, 28, 1, true), C(0.2f, 0.34f, 0.42f, 0.4f), n); }); return true;
            case "listen199": On(r, "", Listen199); return true;
            case "grate199": On(r, "", n => { var m = Metal(0.55f); for (int i = 0; i < 30; i++) RBox(n, V(-4.2f + i * 0.29f, 0, 0), V(0.018f, 0.03f, 6.3f), 0.003f, m); for (int k = 0; k < 9; k++) RBox(n, V(0, 0.024f, -3.05f + k * 0.76f), V(8.5f, 0.016f, 0.03f), 0.003f, m); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Inst(Lathe(new[] { P(0, 0.03f), P(0.05f, 0.03f), P(0.03f, 0.07f), P(0.055f, 0.1f), P(0.03f, 0.13f), P(0.05f, 0.18f), P(0, 0.18f) }, 20), C(0.5f, 0.24f, 0.13f, 0.35f), n, V(s * 3.9f, 0, t * 2.8f)); }); return true;
            // SCP-200
            case "bed200": On(r, "", Bed200); return true;
            case "cocoon200": Cocoon(r); return true;
            case "husk200": Sculpt200.Torn.Build(r); return true;
            case "mister200": On(r, "", n => { Tube(n, new[] { V(-1.4f, 0, 0), V(0, 0.02f, 0), V(1.4f, 0, 0) }, _ => 0.02f, C(0.5f, 0.32f, 0.2f, 0.5f, 0.3f), 10, 12); foreach (float x in new[] { -1.0f, -0.34f, 0.34f, 1.0f }) { Cyl(n, V(x, -0.05f, 0), 0.014f, 0.08f, Metal(1), null, 14); Cyl(n, V(x, -0.1f, 0), 0.026f, 0.025f, C(0.6f, 0.46f, 0.2f, 0.45f, 0.3f), null, 18, 0.014f); } foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.8f, 0.06f, 0), V(0.03f, 0.12f, 0.03f), 0.004f, Metal(0.6f)); }); return true;
            case "console200": On(r, "", Console200); return true;
            case "moth200": Sculpt200.Make(r); return true;
            case "face200": { Sculpt200.Make(r); var b = r.FindChild("Body", true, false); foreach (var q in b.GetChildren()) if (q.Name != "Head") { b.RemoveChild(q); q.QueueFree(); } foreach (var q in r.GetChildren()) if (q.Name != "Body") { r.RemoveChild(q); q.QueueFree(); } return true; }
            case "chest200": { Sculpt200.Make(r); var b = r.FindChild("Body", true, false); foreach (var q in b.GetChildren()) if (((string)q.Name).StartsWith("Wing") || q.Name == "Tail" || q.Name == "Head") { b.RemoveChild(q); q.QueueFree(); } foreach (var q in r.GetChildren()) if (q.Name != "Body") { r.RemoveChild(q); q.QueueFree(); } return true; }
        }
        return false;
    }

    // ---------------------------------------------------------------- SCP-198

    /// <summary>The inside of each: floor and brim heights, radius at the floor and at the brim.</summary>
    static readonly (float y0, float y1, float r0, float r1)[] Inside = { (0.008f, 0.0945f, 0.0362f, 0.0362f), (0.012f, 0.1185f, 0.0322f, 0.0275f), (0.006f, 0.187f, 0.0285f, 0.0118f), (0.008f, 0.1015f, 0.0268f, 0.0388f), (0.016f, 0.0672f, 0.0198f, 0.0252f) };
    /// <summary>SCP-198 in the hand: how full it is, 0 to 1 (to the brim, and standing a little over it).</summary>
    public static void Level(Node3D r, int f, float k)
    {
        if (r.FindChild("Drink", true, false) is not MeshInstance3D { Mesh: CylinderMesh m } d) return; var (y0, y1, r0, r1) = Inside[f]; k = Mathf.Clamp(k, 0.02f, 1); float h = (y1 - y0) * k + (k >= 1 ? 0.0012f : 0), top = Mathf.Lerp(r0, r1, k); if (f == 2) top = k < 0.72f ? 0.0285f : Mathf.Lerp(0.0285f, 0.0118f, (k - 0.72f) / 0.28f);
        top *= 0.985f; m.TopRadius = top; m.BottomRadius = r0 * 0.985f; if (f == 2 && k > 0.72f) { m.BottomRadius = 0.028f; } m.Height = h; d.Position = new Vector3(0, y0 + h / 2, 0);
    }
    static void Cup(Node3D n, int f, bool real, bool hold = false)
    {
        float lv = real ? 0.5f : 0.86f; var drink = real ? Murk : f == 2 ? Clear(0.7f, 0.8f, 0.85f, 0.4f) : C(0.2f, 0.11f, 0.05f, 0.3f); var ink = C(0.6f, 0.1f, 0.08f, 0.6f);
        switch (f)
        {
            case 0:
            {
                var w = C(0.88f, 0.87f, 0.84f, 0.35f); Inst(Lathe(new[] { P(0, 0), P(0.036f, 0), P(0.041f, 0.005f), P(0.041f, 0.092f), P(0.039f, 0.095f), P(0.0365f, 0.092f), P(0.0365f, 0.008f), P(0, 0.008f) }, 40, 1, true), w, n);
                Tube(n, new[] { V(0.04f, 0.076f, 0), V(0.062f, 0.075f, 0), V(0.069f, 0.05f, 0), V(0.06f, 0.026f, 0), V(0.04f, 0.022f, 0) }, _ => 0.0055f, w, 26, 12, true); if (!hold) Cyl(n, V(0, 0.008f + 0.082f * lv, 0), 0.0362f, 0.0015f, drink, null, 36);
                for (int k = 0; k < 14; k++) { float a = (k + 0.5f) / 14 * Mathf.Tau; if (Mathf.Cos(a) > 0.93f) continue; RBox(n, V(Mathf.Cos(a) * 0.0412f, 0.047f, Mathf.Sin(a) * 0.0412f), V(0.0012f, 0.078f, 0.0052f), 0.0004f, C(0.16f, 0.25f, 0.5f, 0.45f), V(0, -Mathf.RadToDeg(a), 0)); }
                if (!real) Cyl(n, V(-0.0415f, 0.05f, 0), 0.014f, 0.003f, ink, V(0, 0, 90), 24); break;
            }
            case 1:
            {
                var c = real ? C(0.52f, 0.54f, 0.56f, 0.35f, 0.4f) : C(0.12f, 0.3f, 0.55f, 0.35f, 0.2f); if (hold) { Inst(Lathe(new[] { P(0, 0.004f), P(0.024f, 0), P(0.033f, 0.012f), P(0.033f, 0.106f), P(0.0295f, 0.118f), P(0.0287f, 0.121f), P(0.0279f, 0.118f), P(0.0322f, 0.105f), P(0.0322f, 0.013f), P(0, 0.012f) }, 36, 1, true), c, n); break; }   // (the whole lid is off it: how full it is can be seen)
                Inst(Lathe(new[] { P(0, 0.004f), P(0.024f, 0), P(0.033f, 0.012f), P(0.033f, 0.106f), P(0.027f, 0.12f), P(0.0265f, 0.123f), P(0.025f, 0.12f), P(0, 0.119f) }, 36, 1, true), c, n);
                Ball(n, V(0, 0.1195f, -0.012f), 0.0085f, C(0.02f, 0.02f, 0.02f), V(1, 0.12f, 1.1f)); RBox(n, V(0, 0.1215f, 0.004f), V(0.011f, 0.0015f, 0.02f), 0.0007f, Metal(1.4f)); if (!real) { Torus(n, V(0, 0.034f, 0), 0.0325f, 0.0022f, C(0.9f, 0.88f, 0.8f)); Torus(n, V(0, 0.084f, 0), 0.0325f, 0.0022f, C(0.9f, 0.88f, 0.8f)); Cyl(n, V(0, 0.059f, -0.0325f), 0.014f, 0.003f, ink, V(90, 0, 0), 24); } break;
            }
            case 2:
                if (!hold) Cyl(n, V(0, 0.005f + 0.07f * lv, 0), 0.029f, 0.14f * lv, real ? Clear(0.4f, 0.41f, 0.38f, 0.85f) : drink, null, 28); Inst(Lathe(new[] { P(0, 0), P(0.028f, 0), P(0.032f, 0.01f), P(0.0315f, 0.06f), P(0.0295f, 0.066f), P(0.0315f, 0.072f), P(0.0315f, 0.14f), P(0.014f, 0.178f), P(0.013f, 0.19f) }, 32, 1, true), Clear(0.75f, 0.84f, 0.88f, 0.28f), n);
                if (hold) break; Cyl(n, V(0, 0.194f, 0), 0.0145f, 0.014f, real ? C(0.85f, 0.85f, 0.85f) : C(0.12f, 0.3f, 0.6f), null, 26); if (!real) Cyl(n, V(0, 0.106f, 0), 0.0322f, 0.045f, C(0.2f, 0.42f, 0.7f, 0.7f), null, 32); break;
            case 3:
            {
                var w = C(0.9f, 0.9f, 0.88f, 1); Inst(Lathe(new[] { P(0, 0.003f), P(0.029f, 0), P(0.041f, 0.098f), P(0.044f, 0.1f), P(0.043f, 0.104f), P(0.039f, 0.102f), P(0.027f, 0.008f), P(0, 0.008f) }, 40, 1, true), w, n); if (!hold) Cyl(n, V(0, 0.008f + 0.088f * lv, 0), 0.0275f + 0.0115f * lv, 0.0015f, drink, null, 34); if (!real) { Torus(n, V(0, 0.05f, 0), 0.0355f, 0.002f, ink); Torus(n, V(0, 0.058f, 0), 0.0365f, 0.0015f, ink); } break;
            }
            default:
                Inst(Lathe(new[] { P(0, 0), P(0.021f, 0), P(0.027f, 0.066f), P(0.0255f, 0.068f), P(0.02f, 0.016f), P(0, 0.014f) }, 32, 1, true), Clear(0.8f, 0.86f, 0.88f, 0.34f), n); if (!hold) Cyl(n, V(0, 0.015f + 0.024f * lv, 0), 0.0222f, 0.048f * lv, real ? Murk : C(0.7f, 0.5f, 0.2f, 0.3f), null, 28); if (!real) Torus(n, V(0, 0.056f, 0), 0.0262f, 0.0015f, C(0.7f, 0.55f, 0.2f, 0.4f, 0.4f)); break;
        }
    }

    /// <summary>The case, half a metre each way, on a digital scale on a steel plinth. "Lid" lifts; the cup stands at y 1.0.</summary>
    static void Case198(Node3D r)
    {
        On(r, "", n =>
        {
            RBox(n, V(0, 0.42f, 0), V(0.72f, 0.84f, 0.72f), 0.012f, Metal(0.62f)); RBox(n, V(0, 0.05f, 0), V(0.76f, 0.1f, 0.76f), 0.008f, Dark); foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Cyl(n, V(s * 0.31f, 0.845f, t * 0.31f), 0.012f, 0.012f, Metal(1), null, 6);
            RBox(n, V(0, 0.885f, 0), V(0.62f, 0.07f, 0.62f), 0.012f, C(0.2f, 0.21f, 0.22f, 0.7f)); RBox(n, V(0, 0.927f, 0), V(0.56f, 0.012f, 0.56f), 0.004f, Metal(1.1f)); RBox(n, V(0, 0.886f, -0.313f), V(0.2f, 0.045f, 0.008f), 0.002f, C(0.03f, 0.05f, 0.04f, 0.3f));
            foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.22f, 0.6f, -0.363f), V(0.05f, 0.3f, 0.01f), 0.004f, C(0.7f, 0.55f, 0.1f, 0.8f)); Tube(n, new[] { V(0.3f, 0.88f, 0.2f), V(0.42f, 0.7f, 0.24f), V(0.4f, 0.2f, 0.26f), V(0.44f, 0.015f, 0.3f) }, _ => 0.012f, Dark, 24, 10);
        });
        Sub(r, "Lid", V(0, 0.935f, 0)); On(r, "Lid", n =>
        {
            var g = Clear(0.7f, 0.82f, 0.86f, 0.16f); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.246f, 0.25f, 0), V(0.008f, 0.48f, 0.48f), 0.002f, g); RBox(n, V(0, 0.25f, s * 0.246f), V(0.484f, 0.48f, 0.008f), 0.002f, g); foreach (int t in new[] { -1, 1 }) RBox(n, V(s * 0.25f, 0.25f, t * 0.25f), V(0.022f, 0.5f, 0.022f), 0.004f, Metal(0.9f)); RBox(n, V(s * 0.25f, 0.01f, 0), V(0.024f, 0.02f, 0.48f), 0.003f, Metal(0.9f)); RBox(n, V(0, 0.01f, s * 0.25f), V(0.48f, 0.02f, 0.024f), 0.003f, Metal(0.9f)); }
            RBox(n, V(0, 0.507f, 0), V(0.53f, 0.022f, 0.53f), 0.005f, Metal(0.85f)); RBox(n, V(0, 0.54f, 0), V(0.12f, 0.05f, 0.05f), 0.01f, Dark); RBox(n, V(0, 0.06f, -0.268f), V(0.07f, 0.09f, 0.016f), 0.004f, C(0.7f, 0.55f, 0.1f, 0.6f)); Ball(n, V(0, 0.05f, -0.278f), 0.008f, C(0.05f, 0.05f, 0.05f));
        });
    }
    /// <summary>The robot arm: a turntable, "Shoulder", "Elbow" and "Wrist", each its own pivot (all bend about x; the arm lies along -z when straight).</summary>
    static void Arm198(Node3D r)
    {
        var y = C(0.78f, 0.52f, 0.1f, 0.6f); On(r, "", n => { RBox(n, V(0, 0.42f, 0), V(0.46f, 0.84f, 0.46f), 0.015f, Metal(0.6f)); Cyl(n, V(0, 0.86f, 0), 0.2f, 0.05f, Dark, null, 36); });
        var b = Sub(r, "Base", V(0, 0.885f, 0)); On(r, "Base", n => { Cyl(n, V(0, 0.05f, 0), 0.16f, 0.1f, y, null, 36); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.085f, 0.19f, 0), V(0.035f, 0.24f, 0.16f), 0.015f, y); });
        var sh = Sub(b, "Shoulder", V(0, 0.26f, 0)); On(b, "Shoulder", n => { Cyl(n, V(0, 0, 0), 0.055f, 0.21f, Dark, V(0, 0, 90), 28); RBox(n, V(0, 0, -0.26f), V(0.11f, 0.1f, 0.52f), 0.03f, y); Tube(n, new[] { V(0.06f, 0.05f, 0), V(0.08f, 0.1f, -0.25f), V(0.06f, 0.05f, -0.5f) }, _ => 0.011f, Dark, 20, 10); });
        var el = Sub(sh, "Elbow", V(0, 0, -0.54f)); On(sh, "Elbow", n => { Cyl(n, V(0, 0, 0), 0.048f, 0.15f, Dark, V(0, 0, 90), 28); RBox(n, V(0, 0, -0.2f), V(0.08f, 0.075f, 0.4f), 0.025f, y); });
        Sub(el, "Wrist", V(0, 0, -0.42f)); On(el, "Wrist", n => { Cyl(n, V(0, 0, 0), 0.036f, 0.1f, Dark, V(0, 0, 90), 24); Cyl(n, V(0, 0, -0.05f), 0.034f, 0.07f, Metal(0.9f), V(90, 0, 0), 24); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.05f, 0, -0.11f), V(0.012f, 0.03f, 0.1f), 0.004f, Metal(0.9f), V(0, s * 14, 0)); RBox(n, V(s * 0.047f, 0, -0.17f), V(0.014f, 0.045f, 0.05f), 0.004f, C(0.1f, 0.1f, 0.1f, 1)); } });
    }
    /// <summary>A long-handled gripper, lying along z, jaws to -z.</summary>
    static void Grip198(Node3D n)
    {
        Cyl(n, V(0, 0.02f, 0), 0.0105f, 0.62f, Metal(1.1f), V(90, 0, 0), 20); RBox(n, V(0, 0.012f, 0.35f), V(0.03f, 0.05f, 0.12f), 0.012f, C(0.62f, 0.1f, 0.07f, 0.7f)); RBox(n, V(0, -0.018f, 0.325f), V(0.014f, 0.055f, 0.016f), 0.005f, Dark, V(18, 0, 0)); RBox(n, V(0, 0.02f, -0.31f), V(0.05f, 0.03f, 0.05f), 0.008f, Dark);
        foreach (int s in new[] { -1, 1 }) { Tube(n, new[] { V(s * 0.018f, 0.02f, -0.33f), V(s * 0.05f, 0.02f, -0.36f), V(s * 0.056f, 0.02f, -0.4f), V(s * 0.043f, 0.02f, -0.44f) }, _ => 0.006f, Metal(0.9f), 18, 10, true); RBox(n, V(s * 0.041f, 0.02f, -0.43f), V(0.01f, 0.045f, 0.035f), 0.004f, C(0.1f, 0.1f, 0.1f, 1)); }
    }

    // ---------------------------------------------------------------- SCP-199

    /// <summary>A patch of filmy fern on a wall (its back at z 0, facing -z), about 1.5 m across, with bladders filling at the frond ends.</summary>
    static void Fern199(Node3D n, int seed)
    {
        var g = new Random(1990 + seed); float R() => (float)g.NextDouble(); var a = new AnnexModels22d.Leaves(); var b = new AnnexModels22d.Leaves(); var stem = C(0.2f, 0.16f, 0.08f, 0.9f); var skin = Clear(0.6f, 0.72f, 0.5f, 0.5f);
        for (int k = 0; k < 26; k++)
        {
            var o = V((R() - 0.5f) * 1.1f, (R() - 0.5f) * 0.9f, -0.008f); float an = R() * Mathf.Tau, len = 0.22f + 0.2f * R(); var d = V(Mathf.Cos(an), Mathf.Sin(an) * 0.8f - 0.25f, -0.55f - 0.4f * R()).Normalized(); var end = o + d * len + V(0, -0.35f * len, 0); var mid = o + d * len * 0.55f + V(0, 0.03f, 0);
            Tube(n, new[] { o, mid, end }, t => 0.0045f * (1 - 0.7f * t), stem, 12, 6); for (int i = 1; i < 9; i++) { float t = i / 9f; var p = o.Lerp(mid, t).Lerp(mid.Lerp(end, t), t); var side = d.Cross(Vector3.Forward).Normalized(); float s = 0.075f * (1.15f - t); foreach (int q in new[] { -1, 1 }) (k % 2 == 0 ? a : b).Add(p, (side * q + d * 0.5f).Normalized(), Vector3.Forward, s, s * 0.5f, 0.25f); }
            if (k % 4 == 0) { float r = 0.022f + 0.024f * R(); BallHi(n, end + V(0, -r, -0.01f), r, skin); Ball(n, end + V(0, -r * 0.2f, -0.01f), r * 0.3f, C(0.3f, 0.36f, 0.14f), V(1, 0.6f, 1)); }
        }
        a.Done(n, Green(0.13f, 0.3f, 0.12f)); b.Done(n, Green(0.2f, 0.38f, 0.14f));
    }
    /// <summary>Ten centimetres of skin and gas, veined, with a torn stalk under it. The green kind is heavier and full.</summary>
    static void Balloon(Node3D n, bool green)
    {
        var skin = green ? Clear(0.3f, 0.7f, 0.12f, 0.78f) : Clear(0.72f, 0.78f, 0.56f, 0.52f); var vein = green ? C(0.12f, 0.34f, 0.06f, 0.6f) : C(0.42f, 0.46f, 0.24f, 0.7f); BallHi(n, V(0, 0, 0), 0.05f, skin, V(1, 1.12f, 1)); if (green) BallHi(n, V(0, -0.014f, 0), 0.036f, C(0.3f, 0.62f, 0.08f, 0.3f), V(1, 0.75f, 1));
        for (int k = 0; k < 7; k++) { float a = k / 7f * Mathf.Tau; Tube(n, Enumerable.Range(0, 7).Select(i => { float t = -1.4f + i * 0.4f; return V(Mathf.Cos(a + 0.2f * Mathf.Sin(i)) * 0.0505f * Mathf.Cos(t), 0.0565f * Mathf.Sin(t), Mathf.Sin(a + 0.2f * Mathf.Sin(i)) * 0.0505f * Mathf.Cos(t)); }).ToArray(), t => 0.0012f, vein, 18, 6, true); }
        Tube(n, new[] { V(0, -0.054f, 0), V(0.004f, -0.075f, 0.002f), V(-0.003f, -0.1f, 0.004f) }, t => 0.004f * (1 - 0.7f * t), vein, 10, 8); foreach (int s in new[] { -1, 1 }) Tube(n, new[] { V(0, -0.06f, 0), V(s * 0.02f, -0.075f, 0.01f), V(s * 0.026f, -0.09f, 0.012f) }, t => 0.002f * (1 - 0.6f * t), vein, 8, 6);
    }
    /// <summary>One cut chrysanthemum, lying along z, head to -z.</summary>
    static void Flower(Node3D n)
    {
        Tube(n, new[] { V(0, 0.012f, 0.16f), V(0.006f, 0.014f, 0.04f), V(0, 0.018f, -0.1f) }, _ => 0.0032f, C(0.22f, 0.38f, 0.14f), 16, 8); var c = V(0, 0.02f, -0.115f); var l = new AnnexModels22d.Leaves(); foreach (float z in new[] { 0.06f, 0f }) foreach (int s in new[] { -1, 1 }) l.Add(V(0, 0.015f, z), V(s, 0.25f, -0.5f), Vector3.Up, 0.055f, 0.026f); l.Done(n, Green(0.2f, 0.36f, 0.13f));
        for (int ring = 0; ring < 4; ring++) for (int k = 0; k < 18 - ring * 3; k++) { float a = k / (18f - ring * 3) * Mathf.Tau + ring * 0.2f, t = 0.2f + ring * 0.34f; var d = V(Mathf.Cos(a) * Mathf.Cos(t), Mathf.Sin(a) * Mathf.Cos(t), -Mathf.Sin(t)); Ball(n, c + d * 0.021f, 0.013f - 0.0015f * ring, ring < 2 ? C(0.86f, 0.62f, 0.12f) : C(0.9f, 0.72f, 0.24f), V(0.45f + 0.55f * Mathf.Abs(d.X), 0.45f + 0.55f * Mathf.Abs(d.Y), 0.45f + 0.55f * Mathf.Abs(d.Z))); } Ball(n, c + V(0, 0, -0.02f), 0.009f, C(0.7f, 0.44f, 0.08f));
    }
    /// <summary>A listening set: a receiver with a dial, a reel recorder and headphones. On a desk, facing -z.</summary>
    static void Listen199(Node3D n)
    {
        RBox(n, V(-0.16f, 0.13f, 0), V(0.42f, 0.26f, 0.28f), 0.012f, C(0.24f, 0.27f, 0.24f, 0.7f)); RBox(n, V(-0.2f, 0.185f, -0.143f), V(0.26f, 0.06f, 0.008f), 0.003f, C(0.7f, 0.62f, 0.4f, 0.4f, 0, 0.35f)); RBox(n, V(-0.17f, 0.185f, -0.149f), V(0.003f, 0.05f, 0.004f), 0.001f, C(0.6f, 0.08f, 0.06f)); foreach (var (x, s) in new[] { (-0.3f, 0.022f), (-0.2f, 0.022f), (-0.06f, 0.034f) }) { Cyl(n, V(x, 0.085f, -0.155f), s, 0.03f, Dark, V(90, 0, 0), 28); RBox(n, V(x, 0.085f + s * 0.6f, -0.171f), V(0.003f, s * 0.7f, 0.002f), 0.0005f, C(0.9f, 0.9f, 0.85f)); }
        Cyl(n, V(-0.32f, 0.42f, 0.08f), 0.003f, 0.34f, Metal(1.2f), null, 8); RBox(n, V(0.26f, 0.07f, 0), V(0.34f, 0.14f, 0.28f), 0.01f, C(0.3f, 0.3f, 0.32f, 0.6f)); foreach (int s in new[] { -1, 1 }) { Cyl(n, V(0.26f + s * 0.08f, 0.148f, 0.03f), 0.068f, 0.008f, Clear(0.7f, 0.7f, 0.68f, 0.6f), null, 32); Cyl(n, V(0.26f + s * 0.08f, 0.1465f, 0.03f), 0.042f, 0.007f, C(0.22f, 0.13f, 0.08f), null, 30); Cyl(n, V(0.26f + s * 0.08f, 0.153f, 0.03f), 0.014f, 0.01f, Metal(1.1f), null, 18); }
        var ph = Dark; Tube(n, Enumerable.Range(0, 9).Select(i => { float a = Mathf.Pi * i / 8; return V(0.02f + Mathf.Cos(a) * 0.085f, 0.012f, -0.3f - Mathf.Sin(a) * 0.1f); }).ToArray(), _ => 0.008f, ph, 30, 10, true); foreach (int s in new[] { -1, 1 }) Cyl(n, V(0.02f + s * 0.082f, 0.035f, -0.295f), 0.036f, 0.03f, ph, V(0, 0, 90), 26);
    }

    // ---------------------------------------------------------------- SCP-200

    /// <summary>A queen-size frame and mattress, 1.68 by 2 m, head at +z.</summary>
    static void Bed200(Node3D n)
    {
        var w = AnnexKit.Mat("wood.jpg", new Color(0.52f, 0.38f, 0.28f)); foreach (int s in new[] { -1, 1 }) { RBox(n, V(s * 0.817f, 0.24f, 0), V(0.05f, 0.18f, 2.0f), 0.01f, w); foreach (int t in new[] { -1, 1 }) RBox(n, V(s * 0.8f, 0.14f, t * 0.97f), V(0.09f, 0.28f, 0.09f), 0.012f, w); } RBox(n, V(0, 0.55f, 1.0f), V(1.7f, 0.9f, 0.06f), 0.02f, w); RBox(n, V(0, 0.3f, -0.99f), V(1.7f, 0.34f, 0.05f), 0.02f, w); for (int k = -2; k <= 2; k++) RBox(n, V(k * 0.32f, 0.62f, 0.962f), V(0.26f, 0.6f, 0.014f), 0.006f, AnnexKit.Mat("wood.jpg", new Color(0.62f, 0.47f, 0.35f)));
        RBox(n, V(0, 0.42f, 0), V(1.58f, 0.2f, 1.9f), 0.05f, C(0.7f, 0.67f, 0.6f, 1)); RBox(n, V(0, 0.515f, -0.1f), V(1.62f, 0.035f, 1.66f), 0.016f, C(0.5f, 0.54f, 0.56f, 1)); foreach (int s in new[] { -1, 1 }) RBox(n, V(s * 0.4f, 0.575f, 0.74f), V(0.62f, 0.12f, 0.36f), 0.055f, C(0.76f, 0.73f, 0.66f, 1), V(-8, s * 4, 0));
        for (int i = 0; i < 5; i++) Cyl(n, V(-0.45f + 0.23f * i, 0.535f, -0.3f + 0.17f * (i * 37 % 5)), 0.07f + 0.02f * (i % 3), 0.003f, C(0.4f, 0.37f, 0.29f, 1), null, 22);
    }
    /// <summary>172 cm of mottled brown silk on the bed (its middle at the origin): Cocoon200.</summary>
    static void Cocoon(Node3D r) => Cocoon200.Build(r);
    /// <summary>A small wall console: a dial, two switches, a lever. Back at z 0, facing -z.</summary>
    static void Console200(Node3D n) { RBox(n, V(0, 0, -0.06f), V(0.62f, 0.46f, 0.12f), 0.014f, C(0.36f, 0.39f, 0.38f, 0.7f)); RBox(n, V(0, 0, -0.123f), V(0.57f, 0.41f, 0.008f), 0.003f, C(0.22f, 0.24f, 0.24f, 0.7f)); foreach (float x in new[] { -0.19f, 0f, 0.19f }) { Cyl(n, V(x, -0.07f, -0.14f), 0.035f, 0.035f, x == 0 ? C(0.6f, 0.1f, 0.07f, 0.5f) : x < 0 ? C(0.16f, 0.34f, 0.5f, 0.5f) : C(0.62f, 0.42f, 0.1f, 0.5f), V(90, 0, 0), 30); Cyl(n, V(x, 0.02f, -0.129f), 0.007f, 0.006f, C(0.3f, 0.7f, 0.3f, 0.4f, 0, 0.8f), V(90, 0, 0), 14); } foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) BoltZ(n, V(s * 0.27f, t * 0.19f, -0.128f), 0.009f, Metal(1)); }
}
