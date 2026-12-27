using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for the second round of the 101-200 batch, first half (114, 115, 116, 117, 118; user-approved cards 2026-12-22).
/// Metres, y up; items stand on y 0; furniture faces -z.</summary>
public static class AnnexModels14
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "dumbwaiter114": Dumbwaiter(r); return true;
            case "stairdoor114": StairDoor(r); return true;
            case "foodtrolley114": FoodTrolley(r); return true;
            case "meal114": Meal(r); return true;
            case "shaftstairs114": ShaftStairs(r); return true;
            case "prayerrug114": PrayerRug(r); return true;
            case "bookshelf114": Bookshelf(r); return true;
            case "lowtable114": LowTable(r); return true;
            case "cushion114": Cushion(r); return true;
            case "scarf114": Scarf(r); return true;
            case "truck115": Truck(r); return true;
            case "plate115": Plate115(r); return true;
            case "rubble115": Rubble(r, 0.42f, 26, 5); return true;
            case "fuelpump115": FuelPump(r); return true;
            case "fuel115": FuelCan(r); return true;
            case "premium115": FuelCan(r, true); return true;
            case "rc115": Controller(r); return true;
            case "pallet115": Pallet(r); return true;
            case "toolboard115": ToolBoard(r); return true;
            case "tyres115": Tyres(r); return true;
            case "jack115": Jack(r); return true;
            case "drawer115": Drawer(r); return true;
            case "drawercase115": DrawerCase(r); return true;
            case "keyhole": Keyhole(r, V(0, 0, 0)); return true;
            case "doorwreck115": DoorWreck(r); return true;
            case "closetshelf116": ClosetShelf(r); return true;
            case "mop116": Mop(r); return true;
            case "blanket116": Blanket(r); return true;
            case "scooter116": Scooter(r); return true;
            case "sky116": Sky(r); return true;
            case "wallcam116": WallCam(r); return true;
            case "boysit116": Boy(r, false); return true;
            case "boycarried116": Boy(r, true); return true;
            case "tool117": Multitool(r); return true;
            case "pouch117": Pouch(r); return true;
            case "bench117": Bench(r); return true;
            case "screwplate117": ScrewPlate(r); return true;
            case "glass117": GlassTest(r); return true;
            case "window117": WindowTest(r); return true;
            case "hack117": Hack(r); return true;
            case "card117": Card(r); return true;
            case "hand117": HandForm(r); return true;
            case "medkit117": Medkit(r); return true;
            case "cord117": Cord(r); return true;
            case "plate117": SteelPlate(r); return true;
            case "driver117": Driver(r); return true;
            case "cutter117": Cutter(r); return true;
            case "nozzle117": Nozzle(r); return true;
            case "tank118": Tank(r); return true;
            case "casing118": Casing(r); return true;
            case "hatch118": Hatch(r); return true;
            case "trolley118": Trolley(r); return true;
            case "leadbox118": LeadBox(r); return true;
            case "leadlid118": LeadLid(r); return true;
            case "wreck118": Wreck(r); return true;
            case "seamap118": SeaMap(r); return true;
        }
        return AnnexModels14b.Make(name, r);
    }

    internal static Vector3 V(float x, float y, float z) => new(x, y, z);
    internal static StandardMaterial3D C(float r, float g, float b, float rough = 0.85f, float metal = 0, float emit = 0) => Solid(new Color(r, g, b), rough, metal, emit);
    internal static StandardMaterial3D Steel => AnnexModels12.Steel;
    internal static StandardMaterial3D Dark => AnnexModels12.Dark;
    internal static StandardMaterial3D Paper => AnnexModels12.Paper;
    internal static StandardMaterial3D Wood => AnnexModels12.Wood;
    internal static MeshInstance3D RBox(Node3D r, Vector3 at, Vector3 size, float round, Material m, Vector3? rot = null) => Inst(AnnexMeshX.RoundBox(size, round), m, r, at, rot);
    internal static Node3D Sub(Node3D r, string name, Vector3 at) { var n = new Node3D { Position = at }; if (name != "") n.Name = name; r.AddChild(n); return n; }
    /// <summary>A rod between two points.</summary>
    internal static MeshInstance3D Rod(Node3D r, Vector3 a, Vector3 b, float rad, Material m, float? end = null) => Tube(r, new[] { a, a.Lerp(b, 0.5f), b }, t => Mathf.Lerp(rad, end ?? rad, t), m, 2, 10);
    /// <summary>Four legs.</summary>
    internal static void Legs(Node3D r, float x, float z, float h, float t, Material m) { foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Box(r, V(a * x, h / 2, b * z), V(t, h, t), m); }
    /// <summary>A thin glass pane.</summary>
    internal static StandardMaterial3D Glass(float a = 0.16f, Color? c = null) { var k = c ?? new Color(0.65f, 0.82f, 0.85f); return new StandardMaterial3D { AlbedoColor = new Color(k.R, k.G, k.B, a), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.25f, CullMode = BaseMaterial3D.CullModeEnum.Disabled }; }

    // ------------------------------------------------------------------ SCP-114

    /// <summary>A dumbwaiter in a wall (origin on the wall, at the middle of the hatch): counter below, half-raised shutter, tray and cards inside.</summary>
    static void Dumbwaiter(Node3D r)
    {
        var st = Steel; var dk = Dark; var inner = C(0.24f, 0.25f, 0.26f);
        Box(r, V(0, -0.9f, -0.2f), V(1.0f, 0.86f, 0.4f), C(0.46f, 0.49f, 0.5f, 0.7f)); Box(r, V(0, -0.455f, -0.21f), V(1.06f, 0.03f, 0.44f), st);
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.245f, -0.9f, -0.405f), V(0.46f, 0.76f, 0.012f), C(0.52f, 0.55f, 0.56f, 0.7f)); Box(r, V(s * 0.06f, -0.75f, -0.42f), V(0.02f, 0.12f, 0.02f), dk); Box(r, V(s * 0.45f, 0, -0.06f), V(0.1f, 0.88f, 0.12f), st); }
        Box(r, V(0, 0.43f, -0.075f), V(1.02f, 0.1f, 0.15f), st);
        Box(r, V(0, 0, -0.008f), V(0.8f, 0.8f, 0.012f), inner);                                   // the car's back
        foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.392f, 0, -0.06f), V(0.012f, 0.8f, 0.09f), inner);
        for (int i = 0; i < 4; i++) Box(r, V(0, 0.33f - i * 0.075f, -0.1f), V(0.8f, 0.066f, 0.014f), C(0.6f, 0.62f, 0.64f, 0.6f));   // the shutter's slats, half up
        Box(r, V(0, 0.055f, -0.112f), V(0.8f, 0.03f, 0.03f), dk); Box(r, V(0, 0.055f, -0.135f), V(0.18f, 0.018f, 0.02f), st);
        Box(r, V(0, -0.425f, -0.16f), V(0.62f, 0.015f, 0.26f), C(0.55f, 0.35f, 0.2f)); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.31f, -0.41f, -0.16f), V(0.012f, 0.045f, 0.26f), C(0.45f, 0.28f, 0.16f));
        for (int i = 0; i < 4; i++) Box(r, V(-0.14f + i * 0.004f, -0.414f + i * 0.003f, -0.16f), V(0.12f, 0.002f, 0.08f), Paper, V(0, i * 9 - 12, 0));
        Cyl(r, V(0.1f, -0.411f, -0.14f), 0.004f, 0.13f, C(0.1f, 0.15f, 0.4f), V(0, 35, 90), 8);
        Box(r, V(0.45f, 0.1f, -0.124f), V(0.05f, 0.12f, 0.01f), dk); Cyl(r, V(0.45f, 0.13f, -0.132f), 0.014f, 0.012f, C(0.2f, 0.5f, 0.25f), V(90, 0, 0), 14); Cyl(r, V(0.45f, 0.08f, -0.132f), 0.014f, 0.012f, C(0.55f, 0.15f, 0.12f), V(90, 0, 0), 14);
    }

    /// <summary>A painted steel fire door on a wall: push bar, wired-glass slit, closer (origin on the floor at the wall).</summary>
    static void StairDoor(Node3D r)
    {
        var fr = C(0.3f, 0.32f, 0.33f, 0.75f); var d = C(0.42f, 0.16f, 0.13f, 0.8f);
        foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.55f, 1.09f, -0.04f), V(0.1f, 2.18f, 0.08f), fr); Box(r, V(0, 2.14f, -0.04f), V(1.0f, 0.1f, 0.08f), fr);
        Box(r, V(0, 1.045f, -0.022f), V(0.99f, 2.08f, 0.04f), d); Box(r, V(0, 0.12f, -0.046f), V(0.92f, 0.2f, 0.008f), Steel);
        Box(r, V(0.28f, 1.55f, -0.046f), V(0.16f, 0.62f, 0.012f), fr); Box(r, V(0.28f, 1.55f, -0.055f), V(0.11f, 0.56f, 0.006f), C(0.09f, 0.11f, 0.12f, 0.35f));
        for (int i = 0; i < 6; i++) Box(r, V(0.28f, 1.33f + i * 0.09f, -0.0595f), V(0.11f, 0.003f, 0.002f), Steel);
        Cyl(r, V(0, 1.02f, -0.12f), 0.016f, 0.8f, Steel, V(0, 0, 90)); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.38f, 1.02f, -0.08f), V(0.05f, 0.09f, 0.09f), Dark);
        Box(r, V(-0.3f, 2.0f, -0.075f), V(0.24f, 0.06f, 0.06f), Dark); Rod(r, V(-0.2f, 2.03f, -0.1f), V(0.1f, 2.12f, -0.1f), 0.009f, Steel);
        for (int i = 0; i < 3; i++) Cyl(r, V(-0.495f, 0.35f + i * 0.7f, -0.055f), 0.013f, 0.12f, Steel, null, 10);
    }

    static void FoodTrolley(Node3D r)
    {
        foreach (float y in new[] { 0.3f, 0.88f }) { Box(r, V(0, y, 0), V(0.5f, 0.02f, 0.8f), Steel); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.245f, y + 0.02f, 0), V(0.01f, 0.03f, 0.8f), Steel); }
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) { Cyl(r, V(x * 0.23f, 0.52f, z * 0.38f), 0.012f, 0.84f, Steel, null, 10); Cyl(r, V(x * 0.23f, 0.05f, z * 0.38f), 0.05f, 0.025f, Dark, V(0, 0, 90)); }
        Cyl(r, V(0, 0.97f, 0.42f), 0.012f, 0.46f, Steel, V(0, 0, 90), 10); Cyl(r, V(0, 0.36f, -0.15f), 0.13f, 0.1f, C(0.62f, 0.64f, 0.66f, 0.5f, 0.2f)); Ball(r, V(0, 0.41f, -0.15f), 0.128f, C(0.62f, 0.64f, 0.66f, 0.5f, 0.2f), V(1, 0.4f, 1)); Ball(r, V(0, 0.47f, -0.15f), 0.014f, Dark);
        for (int i = 0; i < 3; i++) Box(r, V(0.02f, 0.315f + i * 0.012f, 0.2f), V(0.3f, 0.01f, 0.22f), C(0.78f, 0.76f, 0.7f), V(0, i * 4, 0));
    }

    static void Meal(Node3D r)
    {
        var bread = C(0.76f, 0.56f, 0.33f); var toast = C(0.5f, 0.31f, 0.15f); var date = C(0.27f, 0.12f, 0.06f, 0.5f);
        Inst(Lathe(new[] { new Vector2(0.001f, 0.004f), new Vector2(0.1f, 0.004f), new Vector2(0.125f, 0.018f), new Vector2(0.12f, 0.018f), new Vector2(0.098f, 0.009f), new Vector2(0.001f, 0.009f) }, 28), C(0.83f, 0.82f, 0.77f, 0.6f), r);
        for (int i = 0; i < 2; i++) { var f = Sub(r, "Bread" + i, V(-0.02f + i * 0.012f, 0.02f + i * 0.014f, 0.01f)); f.RotationDegrees = V(i * 4, i * 50, 0); Blob(f, V(0, 0, 0), 0.075f, bread, V(1.15f, 0.1f, 0.85f), 3 + i, 0.12f); for (int k = 0; k < 6; k++) Ball(f, V(Mathf.Cos(k * 2.3f) * 0.045f, 0.0058f, Mathf.Sin(k * 2.3f) * 0.035f), 0.011f, toast, V(1, 0.2f, 0.8f)); }
        for (int i = 0; i < 6; i++) Ball(r, V(0.07f + 0.018f * Mathf.Cos(i * 2.1f), 0.02f + (i > 3 ? 0.014f : 0), -0.05f + 0.022f * Mathf.Sin(i * 2.1f)), 0.012f, date, V(1, 0.85f, 1.7f));
    }

    /// <summary>The foot of the emergency stairs: concrete steps climbing round a 3.3 m square shaft into the dark.</summary>
    static void ShaftStairs(Node3D r)
    {
        var con = AnnexKit.Mat("concretefloor.jpg"); var rail = C(0.62f, 0.5f, 0.1f, 0.75f);
        const float h = 1.62f, w = 0.9f, rise = 0.2f; float m = h - w / 2;
        var corner = new[] { V(-m, 0, -m), V(m, 0, -m), V(m, 0, m), V(-m, 0, m) };
        for (int f = 0; f < 8; f++)
        {
            var a = corner[f % 4]; var b = corner[(f + 1) % 4]; var d = (b - a).Normalized(); float y0 = f * 6 * rise; bool alongX = Mathf.Abs(d.X) > 0.5f;
            if (f > 0) Box(r, a + V(0, y0 - 0.06f, 0), V(w, 0.12f, w), con);
            float run = (2 * m - w) / 5;
            for (int i = 0; i < 5; i++) { var at = a + d * (w / 2 + run * (i + 0.5f)); Box(r, at + V(0, y0 + (i + 1) * rise - 0.1f, 0), alongX ? V(run + 0.02f, 0.2f, w) : V(w, 0.2f, run + 0.02f), con); }
            var side = -(a + b) / 2; side.Y = 0; side = side.Normalized() * (w / 2 - 0.04f);
            var p0 = a + d * (w / 2) + side + V(0, y0 + 0.95f, 0); var p1 = b - d * (w / 2) + side + V(0, y0 + 6 * rise + 0.95f, 0);
            Rod(r, p0, p1, 0.022f, rail); for (int i = 0; i <= 3; i++) { var q = p0.Lerp(p1, i / 3f); Rod(r, q, q - V(0, 0.95f, 0), 0.014f, rail); }
        }
    }

    static void PrayerRug(Node3D r)
    {
        var red = C(0.42f, 0.09f, 0.1f, 0.98f); var gold = C(0.72f, 0.56f, 0.28f, 0.98f); var blue = C(0.12f, 0.16f, 0.3f, 0.98f); var cream = C(0.8f, 0.73f, 0.58f, 0.98f);
        Box(r, V(0, 0.005f, 0), V(0.72f, 0.01f, 1.16f), red);
        void Frame(float x, float z, float t, StandardMaterial3D m, float y) { foreach (int s in new[] { -1, 1 }) { Box(r, V(s * x, y, 0), V(t, 0.002f, z * 2 + t), m); Box(r, V(0, y, s * z), V(x * 2 - t, 0.002f, t), m); } }
        Frame(0.33f, 0.55f, 0.03f, gold, 0.0138f); Frame(0.285f, 0.5f, 0.035f, blue, 0.0138f); Frame(0.25f, 0.46f, 0.012f, cream, 0.0138f);
        // the niche, plain, pointing the way
        for (int i = 0; i < 12; i++) { float t = i / 12f; Box(r, V(0, 0.0138f, -0.2f - t * 0.19f), V(0.38f * Mathf.Sqrt(1 - t * t) + 0.01f, 0.0016f, 0.017f), blue); }
        Box(r, V(0, 0.0138f, 0.11f), V(0.38f, 0.0016f, 0.6f), blue);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 9; i++) Box(r, V(s * 0.12f, 0.0182f, -0.12f + i * 0.055f), V(0.024f, 0.002f, 0.024f), i % 2 == 0 ? gold : cream, V(0, 45, 0));
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 24; i++) Box(r, V(-0.345f + i * 0.03f, 0.003f, s * 0.605f), V(0.008f, 0.004f, 0.05f), cream, V(0, i * 37 % 14 - 7, 0));
    }

    static void BookRow(Node3D r, float x0, float x1, float y, float z, int seed, float hMax)
    {
        var rng = new Random(seed); float x = x0;
        while (x < x1 - 0.05f)
        {
            float w = 0.02f + (float)rng.NextDouble() * 0.028f, h = hMax * (0.68f + 0.3f * (float)rng.NextDouble()), d = 0.15f + 0.03f * (float)rng.NextDouble();
            float hue = (float)rng.NextDouble(); var m = Solid(Color.FromHsv(hue, 0.45f, 0.16f + 0.26f * (float)rng.NextDouble()), 0.9f);
            Box(r, V(x + w / 2, y + h / 2, z), V(w - 0.002f, h, d), m); if (rng.Next(2) == 0) Box(r, V(x + w / 2, y + h * 0.78f, z - d / 2 - 0.001f), V(w - 0.004f, 0.012f, 0.003f), C(0.72f, 0.6f, 0.34f));
            x += w + 0.001f; if (rng.Next(9) == 0) x += 0.05f;
        }
    }

    static void Bookshelf(Node3D r)
    {
        var w = Wood; Box(r, V(0, 0.85f, 0.14f), V(1.1f, 1.7f, 0.02f), w); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.54f, 0.85f, 0), V(0.03f, 1.7f, 0.3f), w);
        for (int i = 0; i < 5; i++) Box(r, V(0, 0.05f + i * 0.4f, -0.002f), V(1.05f, 0.03f, 0.29f), w);
        for (int i = 0; i < 3; i++) BookRow(r, -0.5f, i == 1 ? 0.15f : 0.48f, 0.065f + (i + 1) * 0.4f - (i == 2 ? 0 : 0), 0.0f, 20 + i, 0.3f);
        Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.04f, 0), new Vector2(0.055f, 0.05f), new Vector2(0.03f, 0.1f), new Vector2(0.035f, 0.13f), new Vector2(0.001f, 0.128f) }), C(0.35f, 0.5f, 0.55f, 0.6f), r, V(0.34f, 0.865f, 0));
        foreach (var (x, m) in new[] { (-0.3f, C(0.62f, 0.55f, 0.42f, 0.98f)), (0.1f, C(0.4f, 0.45f, 0.42f, 0.98f)) }) for (int k = 0; k < 3; k++) RBox(r, V(x, 0.09f + k * 0.055f, 0), V(0.3f, 0.05f, 0.24f), 0.02f, m);
    }

    static void LowTable(Node3D r)
    {
        RBox(r, V(0, 0.34f, 0), V(0.9f, 0.03f, 0.55f), 0.008f, Wood); Legs(r, 0.4f, 0.23f, 0.325f, 0.05f, Wood); Box(r, V(0, 0.29f, 0), V(0.78f, 0.05f, 0.42f), Wood);
        Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.03f, 0), new Vector2(0.038f, 0.06f), new Vector2(0.034f, 0.06f), new Vector2(0.027f, 0.006f), new Vector2(0.001f, 0.006f) }), C(0.8f, 0.8f, 0.76f, 0.6f), r, V(0.3f, 0.356f, 0.1f)); Cyl(r, V(0.3f, 0.402f, 0.1f), 0.0335f, 0.002f, C(0.3f, 0.14f, 0.05f, 0.4f));
        Cyl(r, V(0.2f, 0.36f, -0.1f), 0.004f, 0.14f, C(0.08f, 0.1f, 0.3f), V(0, 60, 90), 8);
    }

    static void Cushion(Node3D r) { var m = C(0.36f, 0.14f, 0.16f, 0.98f); RBox(r, V(0, 0.055f, 0), V(0.46f, 0.11f, 0.46f), 0.05f, m); Ball(r, V(0, 0.105f, 0), 0.014f, C(0.7f, 0.55f, 0.3f), V(1, 0.6f, 1)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Ball(r, V(a * 0.215f, 0.055f, b * 0.215f), 0.02f, C(0.7f, 0.55f, 0.3f)); }

    /// <summary>A plain headscarf round head and shoulders (origin at the neck, face toward -z).</summary>
    static void Scarf(Node3D r)
    {
        var m = AnnexModels7.TwoSided(C(0.24f, 0.31f, 0.34f, 0.98f)); var fold = C(0.19f, 0.25f, 0.28f, 0.98f);
        // the cowl: rings from the crown down to the shoulders, open round the face
        const int A = 30, B = 12; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(int i, int j)
        {
            float t = j / (float)B, y = Mathf.Lerp(0.245f, -0.12f, t), open = t < 0.12f ? 0 : t < 0.62f ? 0.95f * Mathf.Sin((t - 0.12f) / 0.5f * Mathf.Pi * 0.75f + 0.35f) : Mathf.Lerp(0.55f, 0.02f, Mathf.Min(1, (t - 0.62f) / 0.16f));
            float a = Mathf.Lerp(open, Mathf.Tau - open, i / (float)A);
            float rad = t < 0.5f ? 0.112f * Mathf.Sqrt(Mathf.Clamp(1 - Mathf.Pow(1 - t / 0.42f, 2), 0.0f, 1f)) + (t < 0.42f ? 0 : 0) : Mathf.Lerp(0.108f, 0.2f, Mathf.Pow((t - 0.5f) / 0.5f, 1.6f));
            rad += 0.0045f * Mathf.Sin(a * 9 + t * 4) * t; float zs = t < 0.5f ? 1.16f : 0.92f;
            return V(-Mathf.Sin(a) * rad, y, -Mathf.Cos(a) * rad * zs + 0.012f);
        }
        for (int j = 0; j < B; j++) for (int i = 0; i < A; i++) { var a = P(i, j); var b = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1); foreach (var v in new[] { a, b, c, a, c, d }) { st.SetSmoothGroup(1); st.AddVertex(v); } }
        st.GenerateNormals(); Inst(st.Commit(), m, r);
        Tube(r, new[] { V(-0.09f, -0.03f, -0.07f), V(-0.02f, -0.075f, -0.135f), V(0.07f, -0.055f, -0.12f), V(0.13f, -0.1f, 0.0f) }, t => 0.028f - 0.008f * t, fold, 14, 10); Tube(r, new[] { V(0.05f, -0.06f, -0.13f), V(0.075f, -0.16f, -0.15f), V(0.07f, -0.27f, -0.14f) }, t => 0.024f - 0.006f * t, fold, 10, 8);
    }

    // ------------------------------------------------------------------ SCP-115

    /// <summary>The toy: a yellow plastic dump truck 32 cm long, facing -z; children Wheel0..5 roll about x.</summary>
    static void Truck(Node3D r)
    {
        var y = C(0.86f, 0.6f, 0.06f, 0.55f); var yd = C(0.7f, 0.46f, 0.04f, 0.6f); var bk = C(0.07f, 0.07f, 0.075f, 0.8f); var gl = C(0.12f, 0.16f, 0.19f, 0.3f); var red = C(0.6f, 0.07f, 0.05f, 0.6f); var lamp = C(0.92f, 0.9f, 0.78f, 0.4f, 0, 0.5f); var gr = C(0.55f, 0.56f, 0.57f, 0.6f);
        Box(r, V(0, 0.052f, 0.005f), V(0.075f, 0.022f, 0.29f), bk);                                // chassis
        RBox(r, V(0, 0.095f, -0.112f), V(0.128f, 0.066f, 0.07f), 0.01f, y);                          // cab, lower
        // the cab above: leaning windscreen, roof with its visor over the bonnet
        RBox(r, V(0, 0.148f, -0.103f), V(0.12f, 0.052f, 0.05f), 0.008f, y); Box(r, V(0, 0.148f, -0.1295f), V(0.104f, 0.036f, 0.004f), gl, V(-7, 0, 0));
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.0605f, 0.148f, -0.103f), V(0.003f, 0.034f, 0.034f), gl); Box(r, V(s * 0.0645f, 0.098f, -0.112f), V(0.003f, 0.05f, 0.045f), yd); Box(r, V(s * 0.067f, 0.104f, -0.094f), V(0.004f, 0.005f, 0.012f), bk); }
        RBox(r, V(0, 0.177f, -0.112f), V(0.132f, 0.01f, 0.076f), 0.004f, yd);
        RBox(r, V(0, 0.086f, -0.1505f), V(0.118f, 0.046f, 0.02f), 0.006f, y); for (int i = 0; i < 4; i++) Box(r, V(0, 0.072f + i * 0.0095f, -0.1615f), V(0.062f, 0.004f, 0.003f), bk);
        foreach (int s in new[] { -1, 1 }) { Cyl(r, V(s * 0.045f, 0.088f, -0.162f), 0.0095f, 0.006f, lamp, V(90, 0, 0), 16); Torus(r, V(s * 0.045f, 0.088f, -0.164f), 0.0098f, 0.0018f, gr, V(90, 0, 0)); Rod(r, V(s * 0.063f, 0.14f, -0.13f), V(s * 0.08f, 0.142f, -0.136f), 0.0016f, bk); Box(r, V(s * 0.081f, 0.142f, -0.136f), V(0.003f, 0.02f, 0.012f), bk); }
        RBox(r, V(0, 0.055f, -0.163f), V(0.134f, 0.018f, 0.012f), 0.004f, bk);
        // the bed: sloped, ribbed, with the shield over the cab
        var bed = Sub(r, "Bed", V(0, 0, 0)); float bz = 0.045f;
        Box(bed, V(0, 0.088f, bz + 0.01f), V(0.12f, 0.008f, 0.19f), yd, V(3, 0, 0));
        foreach (int s in new[] { -1, 1 }) { Box(bed, V(s * 0.071f, 0.122f, bz), V(0.006f, 0.07f, 0.2f), y, V(0, 0, -s * 11)); for (int i = 0; i < 5; i++) Box(bed, V(s * 0.0765f, 0.122f, bz - 0.082f + i * 0.041f), V(0.006f, 0.066f, 0.008f), yd, V(0, 0, -s * 11)); Box(bed, V(s * 0.079f, 0.158f, bz), V(0.012f, 0.008f, 0.205f), yd); }
        Box(bed, V(0, 0.124f, bz - 0.098f), V(0.14f, 0.074f, 0.006f), y); RBox(bed, V(0, 0.19f, bz - 0.135f), V(0.158f, 0.007f, 0.085f), 0.003f, y); Box(bed, V(0, 0.174f, bz - 0.098f), V(0.158f, 0.03f, 0.006f), y); Box(bed, V(0, 0.117f, bz + 0.1f), V(0.136f, 0.056f, 0.006f), yd, V(-14, 0, 0));
        // the fuel port on its left side, exhaust, sticker, axles
        Cyl(r, V(-0.05f, 0.062f, -0.055f), 0.018f, 0.035f, gr, V(0, 0, 90), 18); Cyl(r, V(-0.07f, 0.066f, -0.055f), 0.007f, 0.008f, red, V(0, 0, 90), 14);
        Cyl(r, V(0.058f, 0.15f, -0.062f), 0.005f, 0.09f, gr, null, 12); Box(r, V(0, 0.105f, -0.1478f), V(0.04f, 0.008f, 0.002f), red);
        int w = 0; foreach (float z in new[] { -0.105f, 0.04f, 0.107f }) { Cyl(r, V(0, 0.045f, z), 0.006f, 0.13f, bk, V(0, 0, 90), 10); foreach (int s in new[] { -1, 1 })
            {
                var wn = Sub(r, "Wheel" + w++, V(s * 0.069f, 0.045f, z)); Cyl(wn, V(0, 0, 0), 0.045f, 0.036f, bk, V(0, 0, 90), 26); Cyl(wn, V(s * 0.0185f, 0, 0), 0.025f, 0.004f, yd, V(0, 0, 90), 20); Cyl(wn, V(s * 0.021f, 0, 0), 0.009f, 0.005f, gr, V(0, 0, 90), 12);
                for (int i = 0; i < 14; i++) { float a = i * Mathf.Tau / 14; Box(wn, V(0, Mathf.Cos(a) * 0.0445f, Mathf.Sin(a) * 0.0445f), V(0.038f, 0.004f, 0.007f), bk, V(Mathf.RadToDeg(a), 0, 0)); }
                for (int i = 0; i < 5; i++) { float a = i * Mathf.Tau / 5; Cyl(wn, V(s * 0.0212f, Mathf.Cos(a) * 0.017f, Mathf.Sin(a) * 0.017f), 0.003f, 0.003f, gr, V(0, 0, 90), 8); }
            } }
    }

    /// <summary>The reinforced floor plate it stands on, cracked outward from the middle. Top at 0.04.</summary>
    static void Plate115(Node3D r)
    {
        var st = C(0.4f, 0.41f, 0.42f, 0.8f, 0.1f); var ck = C(0.05f, 0.05f, 0.05f, 1); var hz = C(0.8f, 0.62f, 0.08f, 0.9f);
        Box(r, V(0, 0.02f, 0), V(2.4f, 0.04f, 2.4f), st);
        foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 12; i++) { var m = i % 2 == 0 ? hz : ck; Box(r, V(-1.1f + i * 0.2f, 0.0425f, s * 1.14f), V(0.2f, 0.005f, 0.12f), m); Box(r, V(s * 1.14f, 0.0425f, -0.99f + i * 0.18f), V(0.12f, 0.005f, 0.18f), m); } foreach (int q in new[] { -1, 1 }) Cyl(r, V(s * 0.98f, 0.045f, q * 0.98f), 0.035f, 0.014f, Dark, null, 6); }
        var rng = new Random(115);
        for (int i = 0; i < 9; i++) { float a = i * 0.7f + (float)rng.NextDouble() * 0.35f; var p = V(Mathf.Cos(a) * 0.12f, 0, Mathf.Sin(a) * 0.12f); int n = 3 + rng.Next(3); for (int k = 0; k < n; k++) { a += (float)rng.NextDouble() * 0.7f - 0.35f; float len = 0.13f + 0.06f * (float)rng.NextDouble(); var q = p + V(Mathf.Cos(a), 0, Mathf.Sin(a)) * len; Box(r, (p + q) / 2 + V(0, 0.0445f + i * 0.0002f, 0), V(len + 0.01f, 0.0012f, 0.016f * (1 - k / (n + 1f))), ck, V(0, -Mathf.RadToDeg(a), 0)); p = q; } }
    }

    static void Rubble(Node3D r, float spread, int n, int seed)
    {
        var con = AnnexKit.Mat("concretewall.jpg"); var rng = new Random(seed); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        for (int i = 0; i < n; i++) { float s = R(0.03f, 0.13f); Blob(r, V(R(-spread, spread), s * 0.35f, R(-spread * 1.3f, spread * 1.3f) + 0.25f), s, con, V(1, R(0.5f, 0.8f), R(0.7f, 1.1f)), seed + i, 0.35f, 5, 7); }
        // the broken edge of the hole: chunks and bent bars round it
        for (int i = 0; i < 11; i++) { float t = i / 10f, a = Mathf.Pi * t; Blob(r, V(Mathf.Cos(a) * 0.34f, Mathf.Sin(a) * 0.46f + 0.03f, 0), R(0.06f, 0.1f), con, V(1, 1, 1.35f), 60 + i, 0.4f, 5, 7); }
        for (int i = 0; i < 3; i++) Tube(r, new[] { V(-0.2f + i * 0.2f, 0.53f, 0), V(-0.19f + i * 0.2f, 0.4f, 0.05f), V(-0.17f + i * 0.18f, 0.33f, 0.17f) }, _ => 0.007f, C(0.36f, 0.2f, 0.13f), 8, 7);
    }

    static void FuelPump(Node3D r)
    {
        var g = C(0.16f, 0.3f, 0.2f, 0.75f); RBox(r, V(0, 0.7f, 0), V(0.55f, 1.3f, 0.45f), 0.03f, g); Box(r, V(0, 0.03f, 0), V(0.62f, 0.06f, 0.52f), Dark); RBox(r, V(0, 1.45f, 0), V(0.5f, 0.22f, 0.34f), 0.03f, C(0.78f, 0.76f, 0.7f, 0.7f));
        Box(r, V(0, 1.08f, -0.228f), V(0.4f, 0.26f, 0.012f), Dark); for (int i = 0; i < 2; i++) { Box(r, V(0, 1.14f - i * 0.1f, -0.236f), V(0.3f, 0.06f, 0.006f), Paper); for (int k = 0; k < 5; k++) Box(r, V(-0.12f + k * 0.06f, 1.14f - i * 0.1f, -0.2405f), V(0.03f, 0.04f, 0.003f), Dark); }
        Box(r, V(0.31f, 0.95f, -0.04f), V(0.05f, 0.2f, 0.12f), Dark); Tube(r, new[] { V(0.33f, 0.88f, -0.05f), V(0.36f, 0.5f, -0.1f), V(0.34f, 0.18f, -0.16f), V(0.36f, 0.42f, -0.24f), V(0.3f, 0.62f, -0.12f), V(0.27f, 0.6f, 0) }, _ => 0.015f, Dark, 30, 10);
        RBox(r, V(0.35f, 1.0f, -0.06f), V(0.035f, 0.05f, 0.14f), 0.01f, C(0.5f, 0.1f, 0.07f)); Rod(r, V(0.35f, 1.01f, -0.12f), V(0.35f, 0.9f, -0.16f), 0.01f, Steel);
        Box(r, V(0, 0.62f, -0.2285f), V(0.3f, 0.12f, 0.006f), C(0.8f, 0.65f, 0.1f, 0.9f)); Box(r, V(0, 0.62f, -0.233f), V(0.22f, 0.03f, 0.004f), Dark);
    }

    static void FuelCan(Node3D r, bool premium = false)
    {
        var g = premium ? C(0.5f, 0.07f, 0.06f, 0.6f) : C(0.2f, 0.28f, 0.15f, 0.7f); RBox(r, V(0, 0.2f, 0), V(0.16f, 0.36f, 0.32f), 0.03f, g);
        foreach (int s in new[] { -1, 1 }) { Rod(r, V(s * 0.082f, 0.06f, -0.12f), V(s * 0.082f, 0.32f, 0.12f), 0.006f, g); Rod(r, V(s * 0.082f, 0.06f, 0.12f), V(s * 0.082f, 0.32f, -0.12f), 0.006f, g); }
        for (int i = -1; i <= 1; i++) Tube(r, new[] { V(i * 0.045f, 0.375f, -0.05f), V(i * 0.045f, 0.43f, -0.03f), V(i * 0.045f, 0.43f, 0.08f), V(i * 0.045f, 0.375f, 0.1f) }, _ => 0.009f, g, 12, 8);
        Cyl(r, V(0, 0.4f, -0.115f), 0.028f, 0.05f, premium ? C(0.8f, 0.62f, 0.2f, 0.5f) : C(0.55f, 0.1f, 0.07f), V(-30, 0, 0), 18); Box(r, V(0.0825f, 0.19f, 0), V(0.003f, 0.05f, 0.14f), C(0.8f, 0.7f, 0.2f));
    }

    /// <summary>The modified controller: lies flat, sticks up, aerial away (-z).</summary>
    static void Controller(Node3D r)
    {
        var red = C(0.62f, 0.1f, 0.07f, 0.6f); var bk = Dark; var cop = C(0.7f, 0.38f, 0.18f, 0.5f, 0.3f);
        RBox(r, V(0, 0.02f, 0), V(0.17f, 0.036f, 0.1f), 0.012f, red); foreach (int s in new[] { -1, 1 }) { RBox(r, V(s * 0.068f, 0.019f, 0.052f), V(0.036f, 0.032f, 0.05f), 0.012f, red); Cyl(r, V(s * 0.05f, 0.04f, 0.004f), 0.018f, 0.006f, bk, null, 20); Rod(r, V(s * 0.05f, 0.04f, 0.004f), V(s * 0.051f, 0.068f, 0.002f), 0.004f, Steel); Ball(r, V(s * 0.051f, 0.07f, 0.002f), 0.009f, bk, V(1, 0.7f, 1)); }
        Box(r, V(0, 0.0415f, 0.012f), V(0.05f, 0.008f, 0.036f), bk); Box(r, V(0, 0.0462f, 0.012f), V(0.042f, 0.002f, 0.028f), C(0.16f, 0.3f, 0.32f, 0.3f, 0, 0.4f));
        Rod(r, V(0.02f, 0.03f, -0.05f), V(0.035f, 0.1f, -0.17f), 0.003f, Steel, 0.0018f); Ball(r, V(0.035f, 0.1f, -0.17f), 0.004f, Steel);
        // Dr. ██████'s additions: a taped-on board, coils, wire everywhere
        Box(r, V(-0.03f, 0.05f, -0.03f), V(0.07f, 0.004f, 0.034f), C(0.1f, 0.28f, 0.14f)); for (int i = 0; i < 4; i++) Box(r, V(-0.055f + i * 0.016f, 0.055f, -0.03f), V(0.009f, 0.007f, 0.015f), bk); for (int i = 0; i < 6; i++) Torus(r, V(0.03f + i * 0.0045f, 0.046f, -0.032f), 0.008f, 0.0014f, cop, V(0, 0, 90));
        for (int i = 0; i < 4; i++) Tube(r, new[] { V(-0.06f + i * 0.02f, 0.055f, -0.02f), V(-0.05f + i * 0.03f, 0.075f, -0.005f), V(0.02f + i * 0.012f, 0.058f, 0.02f), V(0.01f + i * 0.015f, 0.042f, 0.04f) }, _ => 0.0013f, i % 2 == 0 ? C(0.75f, 0.6f, 0.1f) : C(0.15f, 0.25f, 0.6f), 14, 6);
        Box(r, V(-0.005f, 0.0395f, -0.044f), V(0.12f, 0.003f, 0.012f), C(0.42f, 0.43f, 0.44f, 0.6f)); Ball(r, V(0.062f, 0.042f, -0.03f), 0.004f, C(0.9f, 0.12f, 0.08f, 0.4f, 0, 1.2f));
    }

    static void Pallet(Node3D r) { var w = C(0.52f, 0.4f, 0.25f, 0.98f); for (int i = 0; i < 6; i++) Box(r, V(0, 0.135f, -0.45f + i * 0.18f), V(0.9f, 0.022f, 0.12f), w); foreach (int s in new[] { -1, 0, 1 }) { Box(r, V(s * 0.4f, 0.075f, 0), V(0.09f, 0.09f, 1.0f), w); Box(r, V(s * 0.4f, 0.0155f, 0), V(0.1f, 0.022f, 1.02f), w); } }

    static void ToolBoard(Node3D r)
    {
        Box(r, V(0, 0, -0.012f), V(1.5f, 0.75f, 0.018f), C(0.42f, 0.32f, 0.2f, 0.95f)); var red = C(0.6f, 0.1f, 0.08f, 0.7f);
        for (int i = 0; i < 5; i++) { float x = -0.62f + i * 0.13f, l = 0.2f + i * 0.045f; Box(r, V(x, 0.02f, -0.03f), V(0.022f, l, 0.01f), Steel); Torus(r, V(x, 0.02f + l / 2 + 0.018f, -0.03f), 0.02f, 0.006f, Steel, V(90, 0, 0)); Torus(r, V(x, 0.02f - l / 2 - 0.018f, -0.03f), 0.017f, 0.006f, Steel, V(90, 0, 0)); }
        Cyl(r, V(0.15f, -0.03f, -0.035f), 0.012f, 0.34f, Wood, null, 10); RBox(r, V(0.15f, 0.15f, -0.04f), V(0.13f, 0.045f, 0.04f), 0.008f, Dark);
        for (int i = 0; i < 3; i++) { Cyl(r, V(0.32f + i * 0.09f, 0.14f, -0.035f), 0.014f, 0.1f, red, null, 12); Cyl(r, V(0.32f + i * 0.09f, 0.02f, -0.035f), 0.004f, 0.15f, Steel, null, 8); }
        Torus(r, V(0.42f, -0.2f, -0.04f), 0.11f, 0.012f, C(0.8f, 0.4f, 0.1f), V(90, 0, 0)); Torus(r, V(0.42f, -0.2f, -0.058f), 0.09f, 0.012f, C(0.8f, 0.4f, 0.1f), V(90, 0, 0)); Rod(r, V(0.64f, 0.2f, -0.03f), V(0.64f, -0.28f, -0.03f), 0.012f, Dark);
    }

    static void Tyres(Node3D r) { var m = C(0.06f, 0.06f, 0.065f, 0.95f); for (int i = 0; i < 4; i++) { var n = Sub(r, "Tyre" + i, V(i % 2 * 0.04f, 0.12f + i * 0.225f, i * 0.015f)); Torus(n, V(0, 0, 0), 0.32f, 0.115f, m); for (int k = 0; k < 24; k++) { float a = k * Mathf.Tau / 24; Box(n, V(Mathf.Cos(a) * 0.43f, 0, Mathf.Sin(a) * 0.43f), V(0.02f, 0.13f, 0.05f), m, V(0, -Mathf.RadToDeg(a), 0)); } } }

    static void Jack(Node3D r)
    {
        var red = C(0.62f, 0.09f, 0.06f, 0.65f); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.13f, 0.1f, 0.05f), V(0.02f, 0.11f, 0.62f), red); foreach (float z in new[] { -0.24f, 0.33f }) Cyl(r, V(s * 0.16f, 0.055f, z), 0.055f, 0.035f, Dark, V(0, 0, 90)); }
        Box(r, V(0, 0.07f, 0.08f), V(0.24f, 0.02f, 0.5f), red); Rod(r, V(0, 0.09f, 0.2f), V(0, 0.2f, -0.2f), 0.03f, red); Cyl(r, V(0, 0.235f, -0.2f), 0.06f, 0.03f, Dark); Rod(r, V(0, 0.12f, 0.32f), V(0, 0.95f, 0.62f), 0.016f, Steel); Cyl(r, V(0, 0.95f, 0.62f), 0.016f, 0.3f, Dark, V(0, 0, 90), 12);
    }

    static void Drawer(Node3D r)
    {
        var f = C(0.5f, 0.42f, 0.32f, 0.85f); Box(r, V(0, 0, -0.005f), V(0.42f, 0.122f, 0.018f), f); Box(r, V(-0.07f, 0.012f, -0.027f), V(0.13f, 0.014f, 0.014f), Steel); foreach (int s in new[] { -1, 1 }) Box(r, V(-0.07f + s * 0.055f, 0.012f, -0.0175f), V(0.012f, 0.012f, 0.007f), Steel);
        Keyhole(r, V(0.13f, 0.008f, -0.014f));
        Box(r, V(0, -0.05f, 0.16f), V(0.37f, 0.008f, 0.31f), f); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.186f, -0.01f, 0.16f), V(0.01f, 0.085f, 0.31f), f); Box(r, V(-0.05f, -0.044f, 0.12f), V(0.15f, 0.002f, 0.2f), Paper, V(0, 9, 0));
    }

    /// <summary>The steel case the locked drawer runs in, screwed up under the desk top.</summary>
    static void DrawerCase(Node3D r)
    {
        var m = C(0.3f, 0.32f, 0.34f, 0.7f); foreach (int s in new[] { -1, 1 }) Box(r, V(s * 0.205f, 0.004f, -0.075f), V(0.012f, 0.146f, 0.31f), m);
        Box(r, V(0, -0.0705f, -0.075f), V(0.396f, 0.009f, 0.31f), m); Box(r, V(0, 0.004f, 0.084f), V(0.422f, 0.146f, 0.008f), m);
    }

    /// <summary>A brass lock: a round plate standing off a drawer front that faces -z, a raised rim and a keyhole you can see from standing height.</summary>
    internal static void Keyhole(Node3D r, Vector3 at)
    {
        var brass = C(0.72f, 0.54f, 0.2f, 0.45f, 0.45f); var hole = C(0.015f, 0.012f, 0.01f, 1f);
        Cyl(r, at + V(0, 0, -0.0025f), 0.024f, 0.005f, brass, V(90, 0, 0), 32); Torus(r, at + V(0, 0, -0.005f), 0.0215f, 0.0025f, brass, V(90, 0, 0));
        Cyl(r, at + V(0, 0.005f, -0.0055f), 0.0065f, 0.003f, hole, V(90, 0, 0), 20); Box(r, at + V(0, -0.0055f, -0.0055f), V(0.0055f, 0.016f, 0.0028f), hole);
        foreach (int s in new[] { -1, 1 }) Ball(r, at + V(s * 0.0165f, 0, -0.005f), 0.0022f, C(0.45f, 0.34f, 0.14f, 0.6f, 0.4f));
    }

    /// <summary>What's left of a sliding door: two folded leaves on the floor of the frame.</summary>
    static void DoorWreck(Node3D r)
    {
        var m = C(0.4f, 0.42f, 0.44f, 0.7f, 0.1f);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++) { float x = s * (0.32f + i * 0.13f); Box(r, V(x, 0.09f + i * 0.16f, s * 0.12f + (i % 2) * 0.06f), V(0.46f - i * 0.06f, 0.035f, 0.42f - i * 0.05f), m, V(i * 9 - 6, s * 14 + i * 17, s * (12 + i * 17))); }
        for (int i = 0; i < 8; i++) AnnexMeshShard(r, V(-0.6f + i * 0.17f, 0.012f, -0.4f + i * 0.37f % 0.9f), 0.05f + i % 3 * 0.02f, m, i * 47);
    }
    static void AnnexMeshShard(Node3D r, Vector3 at, float s, Material m, float yaw) => Box(r, at, V(s * 2, 0.012f, s), m, V(4, yaw, 6));

    // ------------------------------------------------------------------ SCP-116

    static void ClosetShelf(Node3D r)
    {
        var st = C(0.44f, 0.47f, 0.48f, 0.75f); Legs(r, 0.6f, 0.2f, 1.95f, 0.035f, st); for (int i = 0; i < 4; i++) Box(r, V(0, 0.18f + i * 0.55f, 0), V(1.24f, 0.022f, 0.44f), st);
        var card = C(0.6f, 0.46f, 0.3f, 0.97f); var wh = C(0.88f, 0.87f, 0.83f, 0.95f); var bl = C(0.18f, 0.34f, 0.5f, 0.7f); var gr = C(0.25f, 0.45f, 0.28f, 0.7f);
        for (int i = 0; i < 9; i++) { int k = i % 3, l = i / 3; Cyl(r, V(-0.45f + k * 0.125f, 0.255f + l * 0.11f, 0), 0.055f, 0.105f, wh, null, 20); Cyl(r, V(-0.45f + k * 0.125f, 0.3086f + l * 0.11f, 0), 0.02f, 0.001f, card, null, 14); }
        RBox(r, V(0.28f, 0.345f, 0), V(0.42f, 0.3f, 0.36f), 0.008f, card); Box(r, V(0.28f, 0.4965f, 0), V(0.05f, 0.002f, 0.36f), C(0.72f, 0.62f, 0.42f));
        for (int i = 0; i < 6; i++) { float x = -0.5f + i * 0.13f; var m = i % 3 == 0 ? gr : bl; Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.045f, 0), new Vector2(0.045f, 0.17f), new Vector2(0.016f, 0.215f), new Vector2(0.016f, 0.25f), new Vector2(0.001f, 0.25f) }), m, r, V(x, 0.742f, -0.05f)); Cyl(r, V(x, 0.995f, -0.05f), 0.02f, 0.02f, wh, null, 14); Box(r, V(x, 0.82f, -0.0965f), V(0.05f, 0.07f, 0.003f), wh); }
        for (int i = 0; i < 3; i++) RBox(r, V(0.42f, 0.765f + i * 0.055f, 0), V(0.3f, 0.05f, 0.34f), 0.018f, i == 1 ? bl : wh);
        RBox(r, V(-0.3f, 1.43f, 0), V(0.5f, 0.26f, 0.38f), 0.008f, card); Box(r, V(-0.3f, 1.42f, -0.1915f), V(0.16f, 0.08f, 0.002f), wh); RBox(r, V(0.25f, 1.38f, 0.02f), V(0.38f, 0.17f, 0.3f), 0.008f, card, V(0, 7, 0));
        Cyl(r, V(-0.35f, 1.98f, 0), 0.13f, 0.24f, C(0.72f, 0.6f, 0.15f, 0.8f), null, 24, 0.15f); RBox(r, V(0.2f, 1.94f, 0), V(0.5f, 0.17f, 0.36f), 0.008f, card);
    }

    static void Mop(Node3D r)
    {
        var y = C(0.76f, 0.62f, 0.12f, 0.75f); Inst(Lathe(new[] { new Vector2(0.001f, 0.06f), new Vector2(0.15f, 0.06f), new Vector2(0.19f, 0.4f), new Vector2(0.18f, 0.4f), new Vector2(0.14f, 0.08f), new Vector2(0.001f, 0.08f) }), y, r); Cyl(r, V(0, 0.3f, 0), 0.165f, 0.004f, C(0.28f, 0.3f, 0.28f, 0.3f)); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Ball(r, V(a * 0.1f, 0.03f, b * 0.1f), 0.03f, Dark);
        Rod(r, V(0.03f, 0.3f, 0), V(0.12f, 1.5f, 0.24f), 0.013f, Wood); for (int i = 0; i < 12; i++) { float a = i * Mathf.Tau / 12; Tube(r, new[] { V(0.035f, 0.38f, 0.01f), V(0.035f + Mathf.Cos(a) * 0.07f, 0.35f, Mathf.Sin(a) * 0.07f), V(0.03f + Mathf.Cos(a) * 0.09f, 0.26f, Mathf.Sin(a) * 0.09f) }, _ => 0.011f, C(0.7f, 0.68f, 0.6f, 1), 8, 6); }
    }

    /// <summary>A thick folded quilt on the floor with a cushion against the wall behind it (+z).</summary>
    static void Blanket(Node3D r)
    {
        var a = C(0.3f, 0.38f, 0.5f, 0.99f); var b = C(0.75f, 0.68f, 0.52f, 0.99f); RBox(r, V(0, 0.022f, 0), V(1.05f, 0.044f, 0.95f), 0.02f, a);
        for (int x = 0; x < 5; x++) for (int z = 0; z < 4; z++) if ((x + z) % 2 == 0) RBox(r, V(-0.4f + x * 0.2f, 0.041f, -0.32f + z * 0.215f), V(0.18f, 0.014f, 0.19f), 0.006f, b);
        RBox(r, V(0.02f, 0.27f, 0.47f), V(0.62f, 0.46f, 0.14f), 0.06f, C(0.82f, 0.8f, 0.74f, 0.98f), V(-9, 0, 2)); RBox(r, V(0.6f, 0.08f, 0.32f), V(0.34f, 0.09f, 0.28f), 0.03f, C(0.42f, 0.26f, 0.24f, 0.98f), V(0, 24, 0));
    }

    static void Scooter(Node3D r)
    {
        var red = C(0.66f, 0.1f, 0.08f, 0.6f); var wh = C(0.86f, 0.85f, 0.8f, 0.7f); RBox(r, V(0, 0.085f, 0.03f), V(0.11f, 0.02f, 0.46f), 0.008f, red); Box(r, V(0, 0.097f, 0.05f), V(0.09f, 0.004f, 0.32f), Dark);
        foreach (float z in new[] { -0.3f, 0.29f }) { Torus(r, V(0, 0.065f, z), 0.05f, 0.016f, Dark, V(0, 0, 90)); Cyl(r, V(0, 0.065f, z), 0.036f, 0.018f, wh, V(0, 0, 90), 18); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.022f, 0.065f, z), V(s * 0.022f, 0.12f, z + (z < 0 ? 0.03f : -0.05f)), 0.006f, Steel); }
        Rod(r, V(0, 0.1f, -0.27f), V(0, 0.68f, -0.2f), 0.014f, red); Rod(r, V(0, 0.09f, -0.18f), V(0, 0.16f, -0.265f), 0.012f, red); Cyl(r, V(0, 0.68f, -0.2f), 0.011f, 0.34f, Steel, V(0, 0, 90), 12);
        foreach (int s in new[] { -1, 1 }) { Cyl(r, V(s * 0.145f, 0.68f, -0.2f), 0.016f, 0.09f, Dark, V(0, 0, 90), 14); for (int k = 0; k < 5; k++) Tube(r, new[] { V(s * 0.19f, 0.68f, -0.2f), V(s * 0.21f, 0.65f - k * 0.004f, -0.21f + k * 0.012f), V(s * 0.205f, 0.58f, -0.22f + k * 0.018f) }, _ => 0.0022f, k % 2 == 0 ? wh : red, 8, 5); }
        Ball(r, V(0.05f, 0.7f, -0.2f), 0.02f, Steel, V(1, 0.7f, 1));
    }

    /// <summary>Squares of coloured paper taped up in the shape of a window: sky, a sun, a hill (on a wall, facing -z).</summary>
    static void Sky(Node3D r)
    {
        var rng = new Random(116); for (int x = 0; x < 6; x++) for (int y = 0; y < 4; y++)
        {
            var c = y == 0 ? new Color(0.36f, 0.56f, 0.3f) : new Color(0.5f + 0.06f * y, 0.7f + 0.03f * y, 0.86f); if (x is 3 or 4 && y is 2 or 3 && x >= 3) c = new Color(0.94f, 0.8f, 0.3f); c = c.Lightened((float)rng.NextDouble() * 0.12f);
            Box(r, V(-0.38f + x * 0.152f + (float)rng.NextDouble() * 0.012f, -0.22f + y * 0.152f, -0.002f - (x + y) % 3 * 0.0016f), V(0.145f, 0.145f, 0.0012f), Solid(c, 0.97f), V(0, 0, (float)rng.NextDouble() * 8 - 4)); Box(r, V(-0.38f + x * 0.152f, -0.15f + y * 0.152f, -0.0075f), V(0.03f, 0.016f, 0.0006f), C(0.85f, 0.83f, 0.7f), V(0, 0, 40 + x * 13));
        }
    }

    static void WallCam(Node3D r)
    {
        Box(r, V(0, 0.2f, 0), V(0.09f, 0.1f, 0.09f), Dark); Rod(r, V(0, 0.18f, 0), V(0, 0.06f, 0.01f), 0.014f, Dark); var b = Sub(r, "Body", V(0, 0.02f, 0)); b.RotationDegrees = V(-18, 180, 0); RBox(b, V(0, 0, 0), V(0.09f, 0.08f, 0.2f), 0.01f, C(0.72f, 0.72f, 0.7f, 0.7f)); Cyl(b, V(0, 0, -0.112f), 0.028f, 0.03f, Dark, V(90, 0, 0)); Cyl(b, V(0, 0, -0.128f), 0.02f, 0.004f, C(0.05f, 0.08f, 0.14f, 0.2f), V(90, 0, 0)); Ball(b, V(0.032f, 0.026f, -0.101f), 0.004f, C(0.9f, 0.1f, 0.08f, 0.5f, 0, 1.5f));
    }

    /// <summary>SCP-116: a quiet boy of nine in a blue jumper and grey trousers, wrapped in his blanket. Sitting (child "Head" turns),
    /// or lying across somebody's arms, head to -x. Whole, calm, comfortable.</summary>
    static void Boy(Node3D r, bool carried)
    {
        var skin = C(0.9f, 0.74f, 0.63f, 0.75f); var cheek = C(0.92f, 0.68f, 0.59f, 0.8f); var hair = C(0.3f, 0.19f, 0.1f, 0.8f); var hairD = C(0.25f, 0.155f, 0.08f, 0.85f); var jumper = C(0.2f, 0.32f, 0.47f, 0.98f); var knit = C(0.16f, 0.26f, 0.4f, 0.98f); var trou = C(0.36f, 0.36f, 0.38f, 0.95f); var sock = C(0.8f, 0.78f, 0.72f, 0.98f); var quilt = C(0.62f, 0.5f, 0.36f, 0.99f); var quiltD = C(0.5f, 0.38f, 0.27f, 0.99f);
        var white = C(0.93f, 0.92f, 0.9f, 0.5f); var iris = C(0.3f, 0.24f, 0.15f, 0.4f); var dark = C(0.05f, 0.04f, 0.04f, 0.4f); var lip = C(0.76f, 0.46f, 0.42f, 0.8f);
        void Face(Node3D h, bool sleepy)
        {
            Cyl(h, V(0, 0.015f, 0.006f), 0.034f, 0.07f, skin, null, 14); BallHi(h, V(0, 0.135f, 0), 0.092f, skin, V(0.96f, 1.12f, 1.02f)); Ball(h, V(0, 0.075f, -0.042f), 0.05f, skin, V(1.05f, 0.8f, 0.95f));
            foreach (int s in new[] { -1, 1 })
            {
                Ball(h, V(s * 0.043f, 0.103f, -0.066f), 0.029f, cheek, V(1, 0.8f, 0.6f)); Ball(h, V(s * 0.033f, 0.138f, -0.0815f), 0.0135f, white, V(1.15f, sleepy ? 0.45f : 0.8f, 0.6f)); Ball(h, V(s * 0.033f, 0.1375f, -0.0872f), 0.0078f, iris, V(1, sleepy ? 0.6f : 1, 0.45f)); Ball(h, V(s * 0.033f, 0.1375f, -0.0899f), 0.0042f, dark, V(1, sleepy ? 0.7f : 1, 0.4f));
                Ball(h, V(s * 0.033f, 0.1475f, -0.082f), 0.015f, skin, V(1.15f, 0.35f, 0.62f)); Box(h, V(s * 0.034f, 0.1645f, -0.087f), V(0.03f, 0.0045f, 0.005f), hairD, V(0, -s * 12, s * 4)); Ball(h, V(s * 0.089f, 0.125f, 0.006f), 0.019f, skin, V(0.45f, 1.15f, 0.85f));
            }
            Ball(h, V(0, 0.112f, -0.094f), 0.0105f, skin, V(1.05f, 0.9f, 0.9f)); Ball(h, V(0, 0.125f, -0.09f), 0.008f, skin, V(0.8f, 1.7f, 0.8f)); Ball(h, V(0, 0.082f, -0.0865f), 0.011f, lip, V(1.5f, 0.38f, 0.5f));
            BallHi(h, V(0, 0.165f, 0.014f), 0.097f, hair, V(1.0f, 0.95f, 1.03f)); Ball(h, V(0, 0.115f, 0.045f), 0.077f, hair, V(1.05f, 1.0f, 0.75f));
            for (int k = -4; k <= 4; k++) Tube(h, new[] { V(k * 0.012f + 0.02f, 0.258f, -0.02f), V(k * 0.018f + 0.004f, 0.235f, -0.076f), V(k * 0.0205f - 0.004f, 0.188f + (k & 1) * 0.006f, -0.0925f) }, t => 0.0125f - t * 0.007f, k % 2 == 0 ? hair : hairD, 8, 6);
            foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 3; k++) Tube(h, new[] { V(s * 0.08f, 0.21f, -0.04f + k * 0.03f), V(s * 0.0955f, 0.17f, -0.04f + k * 0.032f), V(s * 0.093f, 0.13f - k * 0.008f, -0.03f + k * 0.035f) }, t => 0.012f - t * 0.006f, hairD, 8, 6);
        }
        void Hand(Vector3 at, float s) { Ball(r, at, 0.026f, skin, V(0.85f, 0.6f, 1.15f)); for (int i = 0; i < 4; i++) Ball(r, at + V((i - 1.5f) * 0.011f, -0.004f, -0.028f), 0.0085f, skin, V(0.9f, 0.9f, 1.9f)); Ball(r, at + V(-s * 0.022f, 0.002f, -0.012f), 0.0085f, skin, V(1, 1, 1.6f)); }
        if (!carried)
        {
            // sitting against his cushion, knees up a little under the blanket, hands on it
            Tube(r, new[] { V(0, 0.07f, 0.24f), V(0, 0.26f, 0.23f), V(0, 0.42f, 0.2f), V(0, 0.5f, 0.19f) }, t => t < 0.7f ? 0.105f - 0.012f * t : 0.098f - (t - 0.7f) * 0.16f, jumper, 18, 18, true); Torus(r, V(0, 0.507f, 0.19f), 0.043f, 0.013f, knit); Torus(r, V(0, 0.1f, 0.235f), 0.1f, 0.014f, knit);
            for (int i = 0; i < 3; i++) Torus(r, V(0, 0.33f + i * 0.026f, 0.218f - i * 0.004f), 0.0985f - i * 0.0015f, 0.0045f, sock);
            foreach (int s in new[] { -1, 1 })
            {
                Tube(r, new[] { V(s * 0.055f, 0.1f, 0.2f), V(s * 0.085f, 0.2f, 0.0f), V(s * 0.09f, 0.24f, -0.1f), V(s * 0.085f, 0.16f, -0.2f), V(s * 0.08f, 0.075f, -0.27f) }, t => 0.056f - 0.016f * t, trou, 22, 12, true);
                RBox(r, V(s * 0.08f, 0.075f, -0.33f), V(0.066f, 0.056f, 0.16f), 0.026f, sock, V(12, s * -7, 0)); Tube(r, new[] { V(s * 0.1f, 0.45f, 0.195f), V(s * 0.15f, 0.36f, 0.13f), V(s * 0.135f, 0.29f, 0.03f), V(s * 0.075f, 0.3f, -0.04f) }, t => 0.041f - 0.013f * t, jumper, 18, 12, true); Torus(r, V(s * 0.072f, 0.3f, -0.044f), 0.026f, 0.008f, knit, V(80, s * 35, 0)); Hand(V(s * 0.055f, 0.302f, -0.075f), s);
            }
            // the blanket over his legs
            Tube(r, new[] { V(-0.17f, 0.085f, -0.05f), V(-0.12f, 0.235f, -0.09f), V(0, 0.262f, -0.09f), V(0.12f, 0.235f, -0.09f), V(0.17f, 0.085f, -0.05f) }, _ => 0.045f, quilt, 24, 10, true); Blob(r, V(0, 0.15f, -0.08f), 0.17f, quilt, V(1.0f, 0.72f, 0.85f), 9, 0.05f); Tube(r, new[] { V(-0.17f, 0.06f, 0.05f), V(-0.2f, 0.05f, -0.14f), V(-0.08f, 0.05f, -0.24f), V(0.1f, 0.05f, -0.23f), V(0.2f, 0.05f, -0.1f), V(0.18f, 0.06f, 0.06f) }, _ => 0.035f, quiltD, 26, 10, true);
            var head = Sub(r, "Head", V(0, 0.515f, 0.185f)); Face(head, false);
        }
        else
        {
            // bundled in the blanket, resting across the arms and leaning on the carrier's shoulder
            Tube(r, new[] { V(-0.2f, 0.05f, 0.05f), V(-0.02f, 0.0f, 0.03f), V(0.16f, 0.0f, 0.01f), V(0.27f, 0.07f, 0.0f), V(0.36f, -0.02f, -0.01f), V(0.43f, -0.13f, -0.02f) }, t => 0.112f - 0.045f * t, quilt, 30, 18, true);
            for (int i = 0; i < 4; i++) Tube(r, new[] { V(-0.12f + i * 0.11f, 0.105f, -0.03f), V(-0.09f + i * 0.11f, 0.06f, -0.095f), V(-0.07f + i * 0.11f, -0.03f, -0.1f) }, _ => 0.011f, quiltD, 10, 8, true);
            Tube(r, new[] { V(-0.23f, 0.1f, 0.1f), V(-0.15f, 0.15f, 0.04f), V(-0.1f, 0.1f, -0.05f), V(-0.13f, 0.02f, -0.08f) }, _ => 0.028f, quiltD, 16, 10, true); RBox(r, V(0.45f, -0.19f, -0.05f), V(0.06f, 0.075f, 0.15f), 0.025f, sock, V(-30, 0, 0)); RBox(r, V(0.41f, -0.18f, 0.03f), V(0.06f, 0.075f, 0.15f), 0.025f, sock, V(-30, 0, 0));
            Tube(r, new[] { V(-0.1f, 0.1f, 0.07f), V(-0.02f, 0.13f, 0.05f), V(0.05f, 0.135f, 0.02f) }, t => 0.038f - 0.01f * t, jumper, 12, 12, true); Hand(V(0.075f, 0.138f, 0.02f), 1);
            var head = Sub(r, "Head", V(-0.215f, 0.075f, 0.06f)); head.RotationDegrees = V(42, 0, 58); Torus(head, V(0, 0.0f, 0.01f), 0.05f, 0.018f, jumper); Face(head, true);
        }
    }

    // ------------------------------------------------------------------ SCP-117

    /// <summary>The Complete Multitool: a fat steel folding tool, far too many leaves in its handles, a few out. Lies along z.</summary>
    static void Multitool(Node3D r)
    {
        var st = C(0.6f, 0.62f, 0.64f, 0.45f, 0.35f); var dk = C(0.22f, 0.23f, 0.24f, 0.55f, 0.2f); var red = C(0.5f, 0.07f, 0.05f, 0.6f);
        foreach (int s in new[] { -1, 1 })
        {
            RBox(r, V(s * 0.0165f, 0.014f, 0.022f), V(0.004f, 0.026f, 0.104f), 0.0018f, st); RBox(r, V(s * 0.0035f, 0.014f, 0.022f), V(0.003f, 0.026f, 0.104f), 0.0014f, st); for (int i = 0; i < 4; i++) Box(r, V(s * (0.0062f + i * 0.0024f), 0.0155f - i % 2 * 0.002f, 0.024f), V(0.0016f, 0.024f, 0.088f - i * 0.004f), i % 2 == 0 ? dk : st);
            Cyl(r, V(s * 0.0102f, 0.014f, -0.026f), 0.0055f, 0.0185f, dk, V(0, 0, 90), 14); Cyl(r, V(s * 0.0102f, 0.014f, 0.069f), 0.0045f, 0.0185f, dk, V(0, 0, 90), 14); Box(r, V(s * 0.0188f, 0.014f, 0.022f), V(0.0012f, 0.01f, 0.05f), red);
            Tube(r, new[] { V(s * 0.009f, 0.014f, -0.028f), V(s * 0.0125f, 0.014f, -0.045f), V(s * 0.006f, 0.014f, -0.062f), V(s * 0.0022f, 0.014f, -0.088f) }, t => 0.0062f - 0.0035f * t, st, 14, 10);
        }
        Cyl(r, V(0, 0.014f, -0.047f), 0.007f, 0.012f, dk, V(90, 0, 0), 16);
        // the leaves that are out: a blade, a corkscrew, a tiny pair of scissors, something with a lens, something that doesn't make sense
        Box(r, V(-0.0125f, 0.036f, 0.045f), V(0.0014f, 0.009f, 0.055f), st, V(-32, 0, 0)); Rod(r, V(0.012f, 0.024f, 0.06f), V(0.012f, 0.045f, 0.066f), 0.0014f, st);
        var cs = new List<Vector3>(); for (int i = 0; i < 26; i++) { float a = i * 0.75f; cs.Add(V(0.012f + Mathf.Cos(a) * 0.003f, 0.045f + i * 0.0009f, 0.066f + Mathf.Sin(a) * 0.003f)); } Tube(r, cs, _ => 0.0009f, st, 60, 6);
        Rod(r, V(-0.006f, 0.026f, 0.0f), V(-0.006f, 0.046f, -0.012f), 0.0016f, dk); Torus(r, V(-0.006f, 0.0525f, -0.0155f), 0.0065f, 0.0012f, st, V(60, 0, 0)); Cyl(r, V(-0.006f, 0.0525f, -0.0155f), 0.006f, 0.001f, C(0.5f, 0.7f, 0.75f, 0.2f), V(60, 0, 0), 18);
        for (int i = 0; i < 3; i++) Box(r, V(0.0062f, 0.034f + i * 0.007f, 0.018f - i * 0.004f), V(0.002f, 0.012f, 0.003f), i == 1 ? red : dk, V(30 + i * 40, 0, 0));
    }

    static void Pouch(Node3D r) { var l = C(0.22f, 0.14f, 0.08f, 0.9f); RBox(r, V(0, 0.022f, 0), V(0.08f, 0.04f, 0.15f), 0.012f, l); RBox(r, V(0, 0.043f, -0.03f), V(0.084f, 0.008f, 0.09f), 0.003f, C(0.27f, 0.17f, 0.1f, 0.9f)); Cyl(r, V(0, 0.049f, -0.058f), 0.008f, 0.004f, Steel, null, 16); foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 9; i++) Box(r, V(s * 0.0375f, 0.0478f, -0.066f + i * 0.009f), V(0.001f, 0.001f, 0.005f), C(0.7f, 0.6f, 0.42f)); }

    /// <summary>A steel workbench 1.6 m wide with a wooden top at 0.93.</summary>
    static void Bench(Node3D r)
    {
        var st = C(0.34f, 0.4f, 0.42f, 0.75f); RBox(r, V(0, 0.905f, 0), V(1.7f, 0.05f, 0.7f), 0.006f, Wood); Legs(r, 0.78f, 0.29f, 0.88f, 0.06f, st); Box(r, V(0, 0.2f, 0), V(1.52f, 0.025f, 0.56f), st); Box(r, V(0, 0.82f, 0.3f), V(1.5f, 0.09f, 0.03f), st); Box(r, V(0, 0.96f, 0.335f), V(1.7f, 0.06f, 0.02f), Wood);
        Box(r, V(-0.5f, 0.78f, -0.02f), V(0.45f, 0.19f, 0.56f), st); foreach (int i in new[] { 0, 1 }) { Box(r, V(-0.5f, 0.828f - i * 0.09f, -0.306f), V(0.42f, 0.08f, 0.012f), C(0.4f, 0.47f, 0.49f, 0.7f)); Box(r, V(-0.5f, 0.828f - i * 0.09f, -0.32f), V(0.12f, 0.012f, 0.018f), Dark); }
        RBox(r, V(0.35f, 0.31f, 0.02f), V(0.5f, 0.19f, 0.36f), 0.01f, C(0.42f, 0.1f, 0.08f, 0.75f)); Cyl(r, V(0.35f, 0.43f, 0.02f), 0.012f, 0.26f, Dark, V(0, 0, 90), 12); foreach (int s in new[] { -1, 1 }) Box(r, V(0.35f + s * 0.12f, 0.415f, 0.02f), V(0.015f, 0.035f, 0.02f), Dark);
    }

    static void ScrewPlate(Node3D r)
    {
        Box(r, V(0, 0.012f, 0), V(0.24f, 0.024f, 0.18f), Steel); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Cyl(r, V(a * 0.1f, 0.0265f, b * 0.07f), 0.008f, 0.005f, Dark, null, 14); Torus(r, V(0, 0.0245f, 0), 0.03f, 0.003f, C(0.8f, 0.6f, 0.1f));
        var s = Sub(r, "Screw", V(0, 0.03f, 0)); Cyl(s, V(0, 0.004f, 0), 0.016f, 0.008f, C(0.72f, 0.58f, 0.28f, 0.45f, 0.4f), null, 20); Cyl(s, V(0, -0.01f, 0), 0.007f, 0.02f, Steel, null, 12); for (int i = 0; i < 5; i++) Box(s, V(0, 0.0084f, 0), V(0.003f, 0.0016f, 0.022f), Dark, V(0, i * 36, 0));
    }

    static void GlassTest(Node3D r)
    {
        foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.16f, 0.01f, 0), V(0.05f, 0.02f, 0.16f), Dark); Box(r, V(s * 0.155f, 0.17f, 0), V(0.02f, 0.32f, 0.024f), Dark); } Box(r, V(0, 0.335f, 0), V(0.33f, 0.015f, 0.024f), Dark);
        var g = Glass(0.22f, new Color(0.6f, 0.8f, 0.72f)); Inst(new BoxMesh { Size = V(0.29f, 0.3f, 0.02f) }, g, r, V(0, 0.175f, 0)); Torus(r, V(0, 0.18f, -0.0165f), 0.06f, 0.0015f, C(0.85f, 0.2f, 0.15f), V(90, 0, 0));
        var h = Sub(r, "Hole", V(0, 0.18f, 0)); Cyl(h, V(0, 0, 0), 0.06f, 0.031f, C(0.03f, 0.03f, 0.035f, 1), V(90, 0, 0), 30); var d = Sub(r, "Disc", V(0, 0.18f, 0)); Cyl(d, V(0, 0, 0), 0.0575f, 0.011f, g, V(90, 0, 0), 30);
    }

    static void WindowTest(Node3D r)
    {
        var f = C(0.82f, 0.82f, 0.78f, 0.7f); Box(r, V(0, 0.015f, 0), V(0.4f, 0.03f, 0.14f), Dark); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.17f, 0.25f, 0), V(0.03f, 0.44f, 0.03f), f); Box(r, V(0, 0.25f + s * 0.205f, 0), V(0.31f, 0.03f, 0.03f), f); }
        Inst(new BoxMesh { Size = V(0.31f, 0.38f, 0.008f) }, Glass(0.14f), r, V(0, 0.25f, 0)); var d = Sub(r, "Dirt", V(0, 0.25f, 0)); var m = new StandardMaterial3D { AlbedoColor = new Color(0.27f, 0.22f, 0.15f, 0.8f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var rng = new Random(117); for (int i = 0; i < 16; i++) Inst(AnnexMeshX.Puddle(0.035f + 0.035f * (float)rng.NextDouble(), i, 26, 0.004f), m, d, V(-0.11f + 0.22f * (float)rng.NextDouble(), -0.14f + 0.28f * (float)rng.NextDouble(), -0.006f - i * 0.0004f), V(-90, 0, 0));
    }

    static StandardMaterial3D ToolSteel => C(0.6f, 0.62f, 0.64f, 0.45f, 0.35f);
    static StandardMaterial3D ToolDark => C(0.22f, 0.23f, 0.24f, 0.55f, 0.2f);
    static StandardMaterial3D ToolRed => C(0.5f, 0.07f, 0.05f, 0.6f);

    static void Hack(Node3D r)
    {
        RBox(r, V(0, 0.016f, 0.02f), V(0.085f, 0.03f, 0.15f), 0.007f, ToolSteel); Box(r, V(0, 0.0325f, -0.012f), V(0.066f, 0.003f, 0.05f), Dark); for (int i = 0; i < 4; i++) Box(r, V(-0.012f + (i % 2) * 0.01f, 0.0347f, -0.028f + i * 0.0105f), V(0.036f - i % 3 * 0.008f, 0.0012f, 0.005f), C(0.25f, 0.95f, 0.45f, 0.5f, 0, 1.4f));
        for (int i = 0; i < 12; i++) RBox(r, V(-0.022f + i % 3 * 0.022f, 0.0335f, 0.032f + i / 3 * 0.015f), V(0.016f, 0.005f, 0.01f), 0.002f, ToolDark); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.0435f, 0.016f, 0.02f), V(0.0015f, 0.01f, 0.07f), ToolRed); Tube(r, new[] { V(s * 0.025f, 0.016f, -0.055f), V(s * 0.034f, 0.022f, -0.09f), V(s * 0.015f, 0.018f, -0.12f), V(s * 0.012f, 0.012f, -0.15f) }, _ => 0.002f, s < 0 ? ToolRed : Dark, 16, 7); Cyl(r, V(s * 0.012f, 0.012f, -0.155f), 0.0035f, 0.02f, ToolSteel, V(90, 0, 0), 10); }
    }

    static void Card(Node3D r)
    {
        RBox(r, V(0, 0.004f, 0), V(0.056f, 0.003f, 0.088f), 0.0012f, ToolSteel); Box(r, V(0, 0.0058f, 0.03f), V(0.056f, 0.0006f, 0.012f), ToolDark); Box(r, V(0, 0.0058f, -0.018f), V(0.044f, 0.0006f, 0.03f), Paper); for (int i = 0; i < 6; i++) Box(r, V(-0.018f + i * 0.0072f, 0.0063f, -0.018f), V(0.003f, 0.0005f, 0.024f), i % 2 == 0 ? ToolRed : ToolDark);
        Cyl(r, V(0.027f, 0.004f, 0.045f), 0.003f, 0.008f, ToolDark, null, 10); for (int i = 0; i < 3; i++) RBox(r, V(-0.004f * (i + 1), 0.004f - 0.0011f * (i + 1), 0.004f * i), V(0.056f, 0.0008f, 0.088f), 0.0003f, ToolSteel, V(0, 4 * (i + 1), 0));
    }

    /// <summary>A hinged steel hand, dark as the lacquer of the tool's leaves: fits a hand scanner.</summary>
    static void HandForm(Node3D r)
    {
        var bk = C(0.07f, 0.07f, 0.075f, 0.5f, 0.15f); RBox(r, V(0, 0.016f, 0.015f), V(0.078f, 0.024f, 0.086f), 0.01f, bk); Cyl(r, V(0, 0.016f, 0.075f), 0.024f, 0.05f, ToolSteel, V(90, 0, 0), 20); Torus(r, V(0, 0.016f, 0.062f), 0.025f, 0.004f, ToolDark, V(90, 0, 0));
        for (int f = 0; f < 4; f++) { float x = -0.0285f + f * 0.019f, z = -0.03f, l = f is 0 or 3 ? 0.024f : 0.029f; for (int k = 0; k < 3; k++) { Cyl(r, V(x, 0.016f, z), 0.0068f, 0.015f, ToolSteel, V(0, 0, 90), 12); RBox(r, V(x, 0.016f, z - l / 2), V(0.0145f - k * 0.001f, 0.0145f - k * 0.0015f, l), 0.005f, bk); z -= l * (0.95f - k * 0.08f); } }
        var t = Sub(r, "Thumb", V(-0.04f, 0.014f, 0.02f)); t.RotationDegrees = V(0, 48, 0); for (int k = 0; k < 2; k++) { Cyl(t, V(0, 0, -k * 0.028f), 0.007f, 0.016f, ToolSteel, V(0, 0, 90), 12); RBox(t, V(0, 0, -0.015f - k * 0.028f), V(0.0165f, 0.016f, 0.029f), 0.006f, bk); }
    }

    static void Medkit(Node3D r)
    {
        RBox(r, V(0, 0.045f, 0), V(0.2f, 0.085f, 0.13f), 0.014f, ToolSteel); Box(r, V(0, 0.045f, 0), V(0.203f, 0.004f, 0.133f), ToolDark); Box(r, V(0, 0.0885f, 0), V(0.07f, 0.003f, 0.02f), ToolRed); foreach (int s in new[] { -1, 1 }) { Box(r, V(0, 0.0885f, s * 0.0225f), V(0.02f, 0.003f, 0.025f), ToolRed); Box(r, V(s * 0.06f, 0.05f, -0.069f), V(0.018f, 0.026f, 0.008f), ToolDark); }
        Tube(r, new[] { V(-0.04f, 0.055f, -0.066f), V(-0.035f, 0.06f, -0.09f), V(0.035f, 0.06f, -0.09f), V(0.04f, 0.055f, -0.066f) }, _ => 0.005f, ToolDark, 14, 8);
    }

    static void Cord(Node3D r)
    {
        RBox(r, V(0, 0.016f, 0.05f), V(0.05f, 0.03f, 0.07f), 0.007f, ToolSteel); Box(r, V(0, 0.032f, 0.05f), V(0.03f, 0.002f, 0.02f), C(0.25f, 0.9f, 0.4f, 0.5f, 0, 1)); var pts = new List<Vector3> { V(0, 0.014f, 0.016f) }; for (int i = 0; i < 40; i++) { float a = i * 0.4f; pts.Add(V(Mathf.Cos(a) * (0.03f + i * 0.0004f), 0.008f + i * 0.0004f, -0.03f + Mathf.Sin(a) * (0.03f + i * 0.0004f))); } pts.Add(V(0.03f, 0.014f, -0.09f)); Tube(r, pts, _ => 0.003f, Dark, 120, 7);
        RBox(r, V(0.03f, 0.014f, -0.105f), V(0.026f, 0.02f, 0.032f), 0.005f, ToolRed); foreach (int s in new[] { -1, 1 }) Box(r, V(0.03f + s * 0.007f, 0.014f, -0.129f), V(0.002f, 0.007f, 0.018f), ToolSteel);
    }

    static void SteelPlate(Node3D r) { Box(r, V(0, 0.006f, 0), V(0.26f, 0.008f, 0.34f), ToolSteel); for (int i = 1; i < 4; i++) Cyl(r, V(0, 0.0105f, -0.17f + i * 0.085f), 0.003f, 0.26f, ToolDark, V(0, 0, 90), 8); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Cyl(r, V(a * 0.11f, 0.0115f, b * 0.15f), 0.007f, 0.004f, ToolRed, null, 12); foreach (int s in new[] { -1, 1 }) Tube(r, new[] { V(-0.05f, 0.01f, s * 0.04f), V(-0.04f, 0.035f, s * 0.04f), V(0.04f, 0.035f, s * 0.04f), V(0.05f, 0.01f, s * 0.04f) }, _ => 0.005f, Dark, 14, 8); }

    static void Driver(Node3D r) { Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.013f, 0.002f), new Vector2(0.0155f, 0.03f), new Vector2(0.013f, 0.07f), new Vector2(0.0155f, 0.085f), new Vector2(0.008f, 0.095f), new Vector2(0.001f, 0.096f) }, 10), ToolRed, r, V(0, 0.016f, 0.09f), V(-90, 0, 0)); Cyl(r, V(0, 0.016f, -0.05f), 0.0042f, 0.1f, ToolSteel, V(90, 0, 0), 12); for (int i = 0; i < 5; i++) Box(r, V(0, 0.016f, -0.106f), V(0.0022f, 0.012f, 0.014f), ToolSteel, V(0, 0, i * 36)); Torus(r, V(0, 0.016f, -0.004f), 0.0065f, 0.002f, ToolDark, V(90, 0, 0)); }

    static void Cutter(Node3D r)
    {
        RBox(r, V(0, 0.05f, 0), V(0.042f, 0.042f, 0.15f), 0.008f, ToolSteel); RBox(r, V(0, 0.018f, 0.045f), V(0.032f, 0.06f, 0.036f), 0.008f, ToolDark, V(-14, 0, 0)); Cyl(r, V(0, 0.05f, -0.095f), 0.012f, 0.05f, ToolDark, V(90, 0, 0), 18); for (int i = 0; i < 3; i++) Torus(r, V(0, 0.05f, -0.083f - i * 0.012f), 0.0135f, 0.002f, ToolSteel, V(90, 0, 0)); Cyl(r, V(0, 0.05f, -0.1215f), 0.006f, 0.004f, C(1f, 0.2f, 0.12f, 0.4f, 0, 2.2f), V(90, 0, 0), 14);
        Box(r, V(0, 0.0728f, 0.01f), V(0.012f, 0.004f, 0.06f), ToolRed); Box(r, V(0, 0.03f, 0.018f), V(0.007f, 0.018f, 0.006f), ToolSteel);
    }

    static void Nozzle(Node3D r)
    {
        var b = C(0.25f, 0.42f, 0.55f, 0.5f); Inst(Lathe(new[] { new Vector2(0.001f, 0), new Vector2(0.03f, 0), new Vector2(0.034f, 0.01f), new Vector2(0.033f, 0.1f), new Vector2(0.014f, 0.135f), new Vector2(0.013f, 0.155f), new Vector2(0.001f, 0.155f) }), b, r); Torus(r, V(0, 0.03f, 0), 0.034f, 0.0025f, ToolSteel); RBox(r, V(0, 0.172f, -0.008f), V(0.026f, 0.034f, 0.07f), 0.007f, ToolSteel); Cyl(r, V(0, 0.178f, -0.05f), 0.006f, 0.016f, ToolDark, V(90, 0, 0), 12); Box(r, V(0, 0.15f, -0.026f), V(0.008f, 0.03f, 0.007f), ToolRed, V(-22, 0, 0));
        Box(r, V(0, 0.07f, -0.0335f), V(0.034f, 0.05f, 0.002f), Paper);
    }

    // ------------------------------------------------------------------ SCP-118

    /// <summary>The tank: 5 x 4.4 x 3.4 m, steel posts, thick glass, a grown sea bed, lamps' brackets over it.</summary>
    static void Tank(Node3D r)
    {
        const float w = 5, d = 4.4f, h = 3.4f; var st = C(0.33f, 0.37f, 0.4f, 0.7f, 0.15f); var bolt = Dark; var g = Glass(0.1f, new Color(0.55f, 0.8f, 0.8f));
        Box(r, V(0, 0.08f, 0), V(w, 0.16f, d), st);
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Box(r, V(a * (w / 2 - 0.07f), h / 2 + 0.08f, b * (d / 2 - 0.07f)), V(0.14f, h - 0.16f, 0.14f), st);
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, V(0, h - 0.06f, s * (d / 2 - 0.06f)), V(w - 0.28f, 0.14f, 0.12f), st); Box(r, V(s * (w / 2 - 0.06f), h - 0.06f, 0), V(0.12f, 0.14f, d - 0.28f), st);
            Box(r, V(s * w / 6, h / 2 + 0.04f, -d / 2 + 0.05f), V(0.08f, h - 0.32f, 0.1f), st); Box(r, V(s * w / 6, h / 2 + 0.04f, d / 2 - 0.05f), V(0.08f, h - 0.32f, 0.1f), st);
            Inst(new BoxMesh { Size = V(w - 0.28f, h - 0.3f, 0.03f) }, g, r, V(0, h / 2 + 0.03f, s * (d / 2 - 0.035f))); Inst(new BoxMesh { Size = V(0.03f, h - 0.3f, d - 0.28f) }, g, r, V(s * (w / 2 - 0.035f), h / 2 + 0.03f, 0));
            for (int i = 0; i < 8; i++) Cyl(r, V(-w / 2 + 0.35f + i * 0.615f, h - 0.06f, s * (d / 2 + 0.004f)), 0.022f, 0.014f, bolt, V(90, 0, 0), 8);
            Box(r, V(s * (w / 2 - 0.35f), h + 0.17f, 0), V(0.06f, 0.36f, 0.06f), st); Box(r, V(s * (w / 2 - 0.35f), h + 0.32f, 0), V(0.08f, 0.06f, 2.0f), st);
        }
        // the bed: sand, rock, pipes grown over
        var sand = C(0.4f, 0.36f, 0.27f, 1); var rock = C(0.2f, 0.22f, 0.21f, 1); var weed = C(0.12f, 0.24f, 0.17f, 0.95f); var rng = new Random(118); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        Box(r, V(0, 0.22f, 0), V(w - 0.3f, 0.12f, d - 0.3f), sand); for (int i = 0; i < 16; i++) Blob(r, V(R(-2.1f, 2.1f), 0.3f, R(-1.8f, 1.8f)), R(0.08f, 0.26f), i % 3 == 0 ? sand : rock, V(1.2f, 0.6f, 1), i, 0.3f, 8, 10);
        for (int i = 0; i < 26; i++) { float x = R(-2.2f, 2.2f), z = R(-1.9f, 1.9f), hh = R(0.25f, 0.9f); if (Mathf.Abs(x) < 0.7f && Mathf.Abs(z) < 1.2f) continue; Tube(r, new[] { V(x, 0.26f, z), V(x + R(-0.08f, 0.08f), 0.26f + hh * 0.5f, z + R(-0.08f, 0.08f)), V(x + R(-0.16f, 0.16f), 0.26f + hh, z + R(-0.16f, 0.16f)) }, t => 0.016f * (1 - t * 0.8f), weed, 8, 5); }
        // the haze: motes in the water
        var mote = C(0.45f, 0.75f, 0.7f, 0.6f, 0, 0.6f); for (int i = 0; i < 90; i++) Ball(r, V(R(-2.2f, 2.2f), R(0.5f, 2.7f), R(-1.9f, 1.9f)), R(0.004f, 0.011f), mote);
        foreach (int s in new[] { -1, 1 }) Box(r, V(0, 0.36f, s * 0.6f), V(1.1f, 0.12f, 0.1f), st);        // the cradle under the casing
    }

    /// <summary>What they are building: a ribbed gun-type casing 2 m long (along z), its plates (child "Parts") added one by one, the core
    /// (child "Core") showing through until they close. A lifting eye at 0.95.</summary>
    static void Casing(Node3D r)
    {
        var grown = C(0.32f, 0.27f, 0.2f, 0.95f); var cop = C(0.5f, 0.3f, 0.17f, 0.75f, 0.1f); var st = C(0.42f, 0.43f, 0.42f, 0.75f, 0.15f); var crust = C(0.36f, 0.42f, 0.37f, 1); float y = 0.45f;
        foreach (float z in new[] { -0.9f, -0.45f, 0, 0.45f, 0.9f }) { Torus(r, V(0, y, z), Mathf.Abs(z) > 0.8f ? 0.26f : 0.335f, 0.028f, grown, V(90, 0, 0)); } for (int i = 0; i < 6; i++) { float a = i * Mathf.Tau / 6; Rod(r, V(Mathf.Cos(a) * 0.29f, y + Mathf.Sin(a) * 0.29f, -0.9f), V(Mathf.Cos(a) * 0.29f, y + Mathf.Sin(a) * 0.29f, 0.9f), 0.016f, cop); }
        Cyl(r, V(0, y, 0.2f), 0.07f, 1.2f, st, V(90, 0, 0), 20); var core = BallHi(r, V(0, y, -0.55f), 0.13f, cop); core.Name = "Core";
        Torus(r, V(0, 0.9f, 0), 0.05f, 0.014f, st, V(90, 0, 0)); Rod(r, V(0, 0.78f, 0), V(0, 0.86f, 0), 0.02f, st); for (int i = 0; i < 10; i++) Blob(r, V(Mathf.Cos(i * 2.4f) * 0.33f, y + Mathf.Sin(i * 2.4f) * 0.33f, -0.85f + i * 0.19f), 0.05f, crust, null, i, 0.4f, 6, 8);
        // the plates: 5 sections x 6 panels, then the nose and the tail
        var parts = Sub(r, "Parts", V(0, 0, 0));
        void Panel(int sec, int k)
        {
            var n = Sub(parts, $"P{sec}_{k}", V(0, y, 0)); n.RotationDegrees = V(0, 0, k * 60 + 30); float z = -0.675f + sec * 0.45f;
            var m = ((sec * 5 + k * 3) % 4) switch { 0 => st, 1 => cop, 2 => grown, _ => C(0.37f, 0.38f, 0.36f, 0.85f) }; for (int q = -1; q <= 1; q++) { float a = Mathf.DegToRad(q * 18.5f); Box(n, V(Mathf.Sin(a) * 0.35f, Mathf.Cos(a) * 0.35f, z), V(0.122f, 0.02f, 0.445f), m, V(0, 0, -q * 18.5f)); } Cyl(n, V(0, 0.364f, z - 0.17f), 0.012f, 0.01f, Dark, null, 8); Cyl(n, V(0, 0.364f, z + 0.17f), 0.012f, 0.01f, Dark, null, 8);
        }
        foreach (int k in new[] { 4, 3, 5, 2, 0, 1 }) for (int sec = 0; sec < 4; sec++) Panel(sec, k);
        var nose = Sub(parts, "Nose", V(0, y, -0.9f)); Inst(Lathe(new[] { new Vector2(0.001f, 0.26f), new Vector2(0.14f, 0.23f), new Vector2(0.27f, 0.12f), new Vector2(0.345f, 0), new Vector2(0.001f, 0) }, 24), st, nose, null, V(-90, 0, 0)); var tail = Sub(parts, "Tail", V(0, y, 0.9f)); Inst(Lathe(new[] { new Vector2(0.001f, 0.2f), new Vector2(0.2f, 0.19f), new Vector2(0.345f, 0), new Vector2(0.001f, 0) }, 24), cop, tail, null, V(90, 0, 0));
    }

    static void Hatch(Node3D r)
    {
        var st = Steel; RBox(r, V(0, 0, 0.02f), V(0.52f, 0.52f, 0.12f), 0.02f, C(0.6f, 0.47f, 0.1f, 0.75f)); Cyl(r, V(0, 0, -0.055f), 0.19f, 0.05f, st, V(90, 0, 0), 32); Torus(r, V(0, 0, -0.075f), 0.18f, 0.014f, Dark, V(90, 0, 0)); for (int i = 0; i < 8; i++) { float a = i * Mathf.Tau / 8; Cyl(r, V(Mathf.Cos(a) * 0.225f, Mathf.Sin(a) * 0.225f, -0.045f), 0.012f, 0.02f, Dark, V(90, 0, 0), 6); }
        Torus(r, V(0, 0, -0.125f), 0.1f, 0.011f, C(0.55f, 0.1f, 0.07f, 0.6f), V(90, 0, 0)); Cyl(r, V(0, 0, -0.1f), 0.016f, 0.05f, st, V(90, 0, 0)); for (int i = 0; i < 3; i++) Box(r, V(0, 0, -0.125f), V(0.2f, 0.012f, 0.012f), C(0.55f, 0.1f, 0.07f, 0.6f), V(0, 0, i * 60));
        Box(r, V(0, -0.33f, -0.1f), V(0.44f, 0.02f, 0.3f), st); foreach (int s in new[] { -1, 1 }) Rod(r, V(s * 0.19f, -0.33f, -0.2f), V(s * 0.19f, -0.5f, 0.05f), 0.014f, st); Tube(r, new[] { V(0, 0.24f, 0.05f), V(0, 0.55f, 0.02f), V(0, 0.75f, 0.1f), V(0, 0.8f, 0.3f) }, _ => 0.09f, st, 18, 18);
    }

    /// <summary>The crane's trolley between two rails (z +-0.55); children Hook (hangs at -hook) and Cable (a metre long, scaled).</summary>
    static void Trolley(Node3D r)
    {
        var y = C(0.7f, 0.53f, 0.09f, 0.8f); RBox(r, V(0, 0.02f, 0), V(0.9f, 0.3f, 0.86f), 0.02f, y); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Cyl(r, V(a * 0.34f, 0.2f, b * 0.55f), 0.075f, 0.09f, Dark, V(90, 0, 0)); foreach (int b in new[] { -1, 1 }) Box(r, V(0, 0.2f, b * 0.47f), V(0.8f, 0.1f, 0.05f), y);
        Cyl(r, V(0, -0.02f, 0), 0.17f, 0.6f, Dark, V(90, 0, 0)); Box(r, V(-0.35f, 0.21f, 0), V(0.3f, 0.12f, 0.4f), Dark); var cable = Sub(r, "Cable", V(0, 0, 0)); foreach (int s in new[] { -1, 1 }) Cyl(cable, V(0, -0.5f, s * 0.05f), 0.008f, 1f, Dark, null, 8); cable.Scale = V(1, 0.7f, 1);
        var h = Sub(r, "Hook", V(0, -0.7f, 0)); RBox(h, V(0, 0.04f, 0), V(0.13f, 0.2f, 0.18f), 0.02f, y); Cyl(h, V(0, 0.05f, 0), 0.07f, 0.19f, Dark, V(90, 0, 0)); Tube(h, new[] { V(0, -0.06f, 0), V(0, -0.12f, 0), V(0.045f, -0.17f, 0), V(0.02f, -0.225f, 0), V(-0.04f, -0.21f, 0), V(-0.05f, -0.17f, 0) }, t => 0.018f - 0.008f * t, Steel, 20, 10);
        // the four slings that reach down to the casing's eye
        foreach (int s in new[] { -1, 1 }) Rod(h, V(0, -0.2f, 0), V(s * 0.02f, -0.05f - 0.0f, 0), 0.006f, Steel);
    }

    static void LeadBox(Node3D r)
    {
        var pb = C(0.3f, 0.31f, 0.34f, 0.9f); var edge = C(0.22f, 0.23f, 0.25f, 0.85f); Box(r, V(0, 0.1f, 0), V(1.3f, 0.2f, 2.5f), pb); foreach (int s in new[] { -1, 1 }) { Box(r, V(s * 0.57f, 0.68f, 0), V(0.16f, 0.96f, 2.5f), pb); Box(r, V(0, 0.68f, s * 1.17f), V(0.98f, 0.96f, 0.16f), pb); for (int i = 0; i < 4; i++) Box(r, V(s * 0.665f, 0.6f, -0.95f + i * 0.633f), V(0.03f, 1.1f, 0.08f), edge); Box(r, V(s * 0.3f, 0.25f, 0), V(0.1f, 0.1f, 2.1f), edge); }
        Box(r, V(-0.683f, 0.85f, 0), V(0.006f, 0.3f, 0.42f), C(0.8f, 0.64f, 0.1f, 0.9f)); for (int i = 0; i < 3; i++) { float a = i * Mathf.Tau / 3; var n = Sub(r, "T" + i, V(-0.689f, 0.85f, 0)); n.RotationDegrees = V(i * 120, 0, 0); Box(n, V(0, 0.075f, 0), V(0.004f, 0.08f, 0.07f), Dark); } Cyl(r, V(-0.689f, 0.85f, 0), 0.018f, 0.004f, Dark, V(0, 0, 90));
    }

    /// <summary>Its lid, hinged at the origin, reaching 2.5 m toward -z.</summary>
    static void LeadLid(Node3D r) { var pb = C(0.3f, 0.31f, 0.34f, 0.9f); Box(r, V(0, 0.055f, -1.25f), V(1.36f, 0.1f, 2.56f), pb); foreach (float z in new[] { -0.4f, -1.25f, -2.1f }) Box(r, V(0, 0.12f, z), V(1.2f, 0.035f, 0.1f), C(0.22f, 0.23f, 0.25f, 0.85f)); foreach (int s in new[] { -1, 1 }) Cyl(r, V(s * 0.45f, 0.02f, 0.02f), 0.04f, 0.2f, Dark, V(0, 0, 90)); }

    /// <summary>The tank after it went off: bent posts, glass, a scorched crater of a floor.</summary>
    static void Wreck(Node3D r)
    {
        var st = C(0.14f, 0.13f, 0.12f, 0.95f); var ash = C(0.05f, 0.05f, 0.05f, 1); var rng = new Random(181); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble(); Inst(AnnexMeshX.Puddle(3.1f, 3, 60, 0.012f), ash, r, V(0, 0.006f, 0)); Inst(AnnexMeshX.Puddle(1.5f, 8, 50, 0.01f), C(0.16f, 0.15f, 0.14f, 1), r, V(0, 0.022f, 0));
        foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { float h = R(0.6f, 1.9f); Tube(r, new[] { V(a * 2.4f, 0, b * 2.1f), V(a * 2.5f, h * 0.5f, b * 2.15f), V(a * (2.6f + h * 0.35f), h, b * (2.2f + h * 0.2f)) }, _ => 0.07f, st, 10, 4); }
        for (int i = 0; i < 60; i++) { float a = R(0, Mathf.Tau), d = R(0.9f, 3.4f), s = R(0.05f, 0.26f); var at = V(Mathf.Cos(a) * d, s * 0.25f, Mathf.Sin(a) * d * 0.8f); if (i % 3 == 0) Blob(r, at, s, st, V(1, 0.6f, 1), i, 0.4f, 5, 7); else Box(r, at, V(s * 1.7f, 0.02f, s), i % 3 == 1 ? st : C(0.35f, 0.42f, 0.42f, 0.5f), V(R(-25, 25), R(0, 180), R(-25, 25))); }
        for (int i = 0; i < 7; i++) Tube(r, new[] { V(R(-1.6f, 1.6f), 0.05f, R(-1.4f, 1.4f)), V(R(-1.8f, 1.8f), R(0.3f, 0.8f), R(-1.6f, 1.6f)), V(R(-2, 2), 0.1f, R(-1.8f, 1.8f)) }, _ => 0.03f, st, 12, 7);
    }

    static ImageTexture? _sea;
    /// <summary>A wall chart of the oceans with the closed areas marked red (2.0 x 1.05 m).</summary>
    static void SeaMap(Node3D r)
    {
        if (_sea == null)
        {
            const int W = 1024, H = 512; var px = new byte[W * H * 3]; var n = new FastNoiseLite { Seed = 1180, Frequency = 1.25f, FractalOctaves = 6 };
            var zones = new[] { (0.16f, 0.42f, 0.03f), (0.44f, 0.3f, 0.024f), (0.71f, 0.66f, 0.034f), (0.88f, 0.4f, 0.022f), (0.3f, 0.75f, 0.026f) };
            System.Threading.Tasks.Parallel.For(0, H, y => { for (int x = 0; x < W; x++)
            {
                float u = x / (float)W, v = y / (float)H, la = (v - 0.5f) * Mathf.Pi, lo = u * Mathf.Tau; float e = n.GetNoise3D(Mathf.Cos(lo) * Mathf.Cos(la), Mathf.Sin(la) * 1.2f, Mathf.Sin(lo) * Mathf.Cos(la)) + (Mathf.Abs(v - 0.5f) > 0.45f ? 0.2f : 0);
                var c = e > 0.09f ? new Color(0.72f, 0.67f, 0.5f) : e > 0.075f ? new Color(0.36f, 0.33f, 0.25f) : new Color(0.44f, 0.6f, 0.66f).Lerp(new Color(0.24f, 0.4f, 0.5f), Mathf.Clamp(-e * 1.8f, 0, 1)); if (x % 64 == 0 || y % 64 == 0) c = c.Darkened(0.15f);
                foreach (var (zx, zy, zr) in zones) { float dx = u - zx, dy = (v - zy) / 2, q = Mathf.Sqrt(dx * dx + dy * dy); if (q < zr) c = c.Lerp(new Color(0.75f, 0.1f, 0.08f), Mathf.Abs(q - zr) < 0.004f ? 0.95f : (x + y) % 12 < 5 ? 0.6f : 0.2f); }
                int o = (y * W + x) * 3; px[o] = (byte)(c.R * 255); px[o + 1] = (byte)(c.G * 255); px[o + 2] = (byte)(c.B * 255);
            } });
            var img = Image.CreateFromData(W, H, false, Image.Format.Rgb8, px); img.GenerateMipmaps(); _sea = ImageTexture.CreateFromImage(img);
        }
        Box(r, V(0, 0, -0.014f), V(2.1f, 1.1f, 0.024f), Dark); Inst(new QuadMesh { Size = new Vector2(2.0f, 1.0f) }, new StandardMaterial3D { AlbedoTexture = _sea, Roughness = 0.95f }, r, V(0, 0, -0.031f), V(0, 180, 0));
    }
}
