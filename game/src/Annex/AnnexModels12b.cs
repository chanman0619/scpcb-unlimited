using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels12;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-092 .. SCP-094 (metres, y up; items lie along z; furniture faces -z).</summary>
public static partial class AnnexModels12b
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "mirror093": Mirror093(r); return true;
            case "disc093": Disc093(r); return true;
            case "table093": Table093(r); return true;
            case "case093": Case093(r); return true;
            case "bench093": Bench093(r); return true;
            case "rack093": Rack093(r); return true;
            case "tripod093": Tripod093(r); return true;
            case "cage093": Cage093(r); return true;
            case "lamp093": Lamp093(r); return true;
            case "winch093": Winch093(r); return true;
            case "camera093": Camera093(r); return true;
            case "hole093": Hole093(r); return true;
            case "cereal093": Cereal093(r); return true;
            case "skeleton093": Skeleton093(r); return true;
            case "safe093": Safe093(r); return true;
            case "shelf093": Shelf093(r); return true;
            case "console093": Console093(r); return true;
            case "giant093": Giant093(r); return true;
            case "watcher093": Watcher093(r); return true;
            case "revolver093": Revolver093(r); return true;
            case "tears093": Tears093(r); return true;
            case "rail093": Rail093(r); return true;
            case "spot093": Spot093(r); return true;
            case "medkit093": Medkit093(r); return true;
            case "stretcher093": Stretcher093(r); return true;
            case "drain093": Drain093(r); return true;
            case "locker092": Locker092(r); return true;
            case "hifi092": HiFi092(r); return true;
            case "cd092": Cd092(r); return true;
            case "player092": Player092(r); return true;
            case "shard096": Shard096(r); return true;
            case "debris096": Debris096(r); return true;
            case "panel096": Panel096(r); return true;
        }
        return Make093b(name, r);
    }

    static StandardMaterial3D? _brass;
    static StandardMaterial3D Brass => _brass ??= Solid(new Color(0.72f, 0.55f, 0.25f), 0.4f, 0.7f);

    /// <summary>A tall brass-framed mirror on a pedestal (glass faces -z, feet at y 0).</summary>
    static void Mirror093(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.05f, 0), 0.35f, 0.1f, Dark, null, 24);
        Cyl(r, new Vector3(0, 0.3f, 0), 0.06f, 0.45f, Brass, null, 12);
        var glass = Solid(new Color(0.78f, 0.82f, 0.86f), 0.05f, 0.9f);
        Box(r, new Vector3(0, 1.35f, 0), new Vector3(0.9f, 1.6f, 0.03f), glass);
        foreach (var (c, s) in new[] { (new Vector3(0, 2.18f, 0), new Vector3(1.03f, 0.07f, 0.06f)), (new Vector3(0, 0.52f, 0), new Vector3(1.03f, 0.07f, 0.06f)),
                                       (new Vector3(-0.485f, 1.35f, 0), new Vector3(0.07f, 1.586f, 0.06f)), (new Vector3(0.485f, 1.35f, 0), new Vector3(0.07f, 1.586f, 0.06f)) })
            Box(r, c, s, Brass);
        Box(r, new Vector3(0, 1.35f, 0.035f), new Vector3(0.92f, 1.62f, 0.02f), Dark);   // the backing, set back off the glass
    }

    /// <summary>SCP-093: a disc of red stone-like material, ~15 cm across and 2 cm thick at the centre - domed faces, a bevelled
    /// rim, a ring of carved marks like an early script round each face, a groove circling the centre (lying flat, centred).</summary>
    static void Disc093(Node3D r)
    {
        var stone = Solid(new Color(0.55f, 0.08f, 0.06f), 0.45f, 0.05f, 0.08f);
        var deep = Solid(new Color(0.28f, 0.03f, 0.03f), 0.7f);
        Cyl(r, Vector3.Zero, 0.072f, 0.012f, stone, null, 48);
        Torus(r, Vector3.Zero, 0.07f, 0.0065f, stone, new Vector3(0, 0, 0));
        foreach (float sgn in new[] { 1f, -1f })
        {
            Ball(r, new Vector3(0, sgn * 0.006f, 0), 0.062f, stone, new Vector3(1, 0.07f, 1));
            Torus(r, new Vector3(0, sgn * 0.0095f, 0), 0.022f, 0.0012f, deep, new Vector3(0, 0, 0));
            for (int k = 0; k < 18; k++)
            {
                float a = k * Mathf.Tau / 18 + (sgn > 0 ? 0 : 0.17f);
                float len = (k * 7 % 5) switch { 0 => 0.009f, 1 => 0.005f, 2 => 0.007f, _ => 0.004f };
                Box(r, new Vector3(Mathf.Cos(a) * 0.05f, sgn * 0.0098f, Mathf.Sin(a) * 0.05f), new Vector3(0.0016f, 0.0012f, len), deep, new Vector3(0, -Mathf.RadToDeg(a) + (k % 3 == 0 ? 30 : 0), 0));
            }
        }
    }

    /// <summary>A steel lab table, top at 0.92 m (feet at y 0).</summary>
    static void Table093(Node3D r)
    {
        Box(r, new Vector3(0, 0.9f, 0), new Vector3(1.2f, 0.04f, 0.7f), Steel);
        foreach (var (x, z) in new[] { (-0.55f, -0.3f), (0.55f, -0.3f), (-0.55f, 0.3f), (0.55f, 0.3f) }) Box(r, new Vector3(x, 0.44f, z), new Vector3(0.04f, 0.88f, 0.04f), Dark);
        Box(r, new Vector3(0, 0.2f, 0), new Vector3(1.1f, 0.02f, 0.6f), Steel);
    }

    /// <summary>The disc's locked case: a black velvet-lined base and a glass lid with a brass lock (its base on y 0).</summary>
    static void Case093(Node3D r)
    {
        Box(r, new Vector3(0, 0.025f, 0), new Vector3(0.3f, 0.05f, 0.3f), Solid(new Color(0.12f, 0.1f, 0.09f), 0.6f));
        Box(r, new Vector3(0, 0.052f, 0), new Vector3(0.26f, 0.004f, 0.26f), Solid(new Color(0.1f, 0.02f, 0.04f), 1f));   // the felt, 2 mm proud
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.9f, 0.95f, 0.18f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f };
        foreach (var (c, sz) in new[] { (new Vector3(0, 0.12f, -0.145f), new Vector3(0.29f, 0.14f, 0.004f)), (new Vector3(0, 0.12f, 0.145f), new Vector3(0.29f, 0.14f, 0.004f)),
                                        (new Vector3(-0.145f, 0.12f, 0), new Vector3(0.004f, 0.14f, 0.286f)), (new Vector3(0.145f, 0.12f, 0), new Vector3(0.004f, 0.14f, 0.286f)), (new Vector3(0, 0.192f, 0), new Vector3(0.29f, 0.004f, 0.29f)) })
            Box(r, c, sz, glass);
        foreach (var (x, z) in new[] { (-0.147f, -0.147f), (0.147f, -0.147f), (-0.147f, 0.147f), (0.147f, 0.147f) }) Box(r, new Vector3(x, 0.12f, z), new Vector3(0.01f, 0.15f, 0.01f), Brass);
        Box(r, new Vector3(0, 0.07f, -0.153f), new Vector3(0.04f, 0.03f, 0.008f), Brass);
    }

    /// <summary>A bench with spare harnesses and a coiled line (back at z 0... faces -z after seating).</summary>
    static void Bench093(Node3D r)
    {
        Box(r, new Vector3(0, 0.45f, 0), new Vector3(1.4f, 0.05f, 0.4f), Solid(new Color(0.35f, 0.24f, 0.14f), 0.8f));
        foreach (float x in new[] { -0.6f, 0.6f }) Box(r, new Vector3(x, 0.22f, 0), new Vector3(0.05f, 0.44f, 0.36f), Dark);
        var strap = Solid(new Color(0.85f, 0.4f, 0.05f), 0.85f);
        for (int k = 0; k < 2; k++) { Torus(r, new Vector3(-0.35f + k * 0.4f, 0.49f, 0), 0.14f, 0.018f, strap, new Vector3(0, 0, 0)); Box(r, new Vector3(-0.35f + k * 0.4f, 0.485f, 0.08f), new Vector3(0.05f, 0.012f, 0.22f), strap); }
        for (int k = 0; k < 4; k++) Torus(r, new Vector3(0.5f, 0.485f + k * 0.012f, 0), 0.09f, 0.008f, Chrome, new Vector3(0, 0, 0));
    }

    /// <summary>An instrument rack against a wall (back at z 0, face +z): five units with dials, meters and blinking lamps.</summary>
    static void Rack093(Node3D r)
    {
        Box(r, new Vector3(0, 0.9f, 0.25f), new Vector3(0.6f, 1.8f, 0.5f), Solid(new Color(0.2f, 0.21f, 0.22f), 0.6f, 0.3f));
        for (int u = 0; u < 5; u++)
        {
            float y = 0.3f + u * 0.32f;
            Box(r, new Vector3(0, y, 0.505f), new Vector3(0.54f, 0.28f, 0.01f), Solid(new Color(0.55f, 0.56f, 0.55f), 0.5f, 0.4f));
            Box(r, new Vector3(-0.12f, y + 0.02f, 0.512f), new Vector3(0.2f, 0.12f, 0.004f), Solid(new Color(0.85f, 0.8f, 0.6f), 0.6f, 0, 0.2f));
            Cyl(r, new Vector3(0.12f, y + 0.03f, 0.515f), 0.03f, 0.015f, Dark, new Vector3(90, 0, 0), 16);
            Cyl(r, new Vector3(0.2f, y - 0.08f, 0.513f), 0.008f, 0.008f, Solid(u % 2 == 0 ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.6f, 0.1f), 0.3f, 0, 1.2f), new Vector3(90, 0, 0), 8);
        }
    }

    /// <summary>A camera on a tripod, lens toward -z.</summary>
    static void Tripod093(Node3D r)
    {
        foreach (float a in new[] { 0f, 120f, 240f })
        {
            float rad = Mathf.DegToRad(a);
            Cyl(r, new Vector3(Mathf.Sin(rad) * 0.18f, 0.6f, Mathf.Cos(rad) * 0.18f), 0.012f, 1.25f, Dark, new Vector3(-Mathf.Cos(rad) * 16, 0, Mathf.Sin(rad) * 16), 8);
        }
        Box(r, new Vector3(0, 1.28f, 0), new Vector3(0.16f, 0.12f, 0.22f), Dark);
        Cyl(r, new Vector3(0, 1.29f, -0.15f), 0.04f, 0.1f, Solid(new Color(0.15f, 0.15f, 0.17f), 0.3f, 0.5f), new Vector3(90, 0, 0), 16);
        Cyl(r, new Vector3(0, 1.29f, -0.203f), 0.03f, 0.002f, Solid(new Color(0.2f, 0.3f, 0.5f), 0.05f, 0.8f), new Vector3(90, 0, 0), 16);
    }

    /// <summary>A caged ceiling lamp (hangs down from y 0).</summary>
    static void Cage093(Node3D r)
    {
        Cyl(r, new Vector3(0, -0.04f, 0), 0.12f, 0.06f, Dark, null, 16);
        Ball(r, new Vector3(0, -0.14f, 0), 0.07f, Solid(new Color(1f, 0.95f, 0.8f), 0.3f, 0, 1.5f));
        for (int k = 0; k < 6; k++) { float a = k * Mathf.Tau / 6; Box(r, new Vector3(Mathf.Cos(a) * 0.1f, -0.15f, Mathf.Sin(a) * 0.1f), new Vector3(0.008f, 0.18f, 0.008f), Steel); }
        Torus(r, new Vector3(0, -0.24f, 0), 0.1f, 0.005f, Steel, new Vector3(0, 0, 0));
    }

    /// <summary>A red "TEST IN PROGRESS" lamp box (back at z 0, face +z).</summary>
    static void Lamp093(Node3D r)
    {
        Box(r, new Vector3(0, 0, 0.04f), new Vector3(0.5f, 0.16f, 0.08f), Dark);
        Box(r, new Vector3(0, 0, 0.083f), new Vector3(0.46f, 0.12f, 0.004f), Solid(new Color(0.9f, 0.12f, 0.08f), 0.3f, 0, 0.6f));
    }

    /// <summary>A wall cable winch (back at z 0, face +z) with a harness hanging below.</summary>
    static void Winch093(Node3D r)
    {
        Box(r, new Vector3(0, 2.4f, 0.12f), new Vector3(0.5f, 0.4f, 0.24f), Steel);
        Cyl(r, new Vector3(0, 2.4f, 0.3f), 0.12f, 0.36f, Dark, new Vector3(0, 0, 90), 16);
        Cyl(r, new Vector3(0, 1.75f, 0.4f), 0.006f, 1.3f, Chrome, null, 6);
        var strap = Solid(new Color(0.85f, 0.4f, 0.05f), 0.85f);
        Torus(r, new Vector3(0, 1.05f, 0.4f), 0.16f, 0.02f, strap, new Vector3(90, 0, 0));
        Box(r, new Vector3(0, 1.25f, 0.4f), new Vector3(0.05f, 0.4f, 0.02f), strap);
    }

    /// <summary>The overhead harness rail: an I-beam along +x from x 0 to 6.85 just under a 4 m ceiling, hung on drop rods,
    /// a trolley at x 0.45 and the tether line down to a harness ring at y 2.1 (over the test spot in front of the glass).</summary>
    static void Rail093(Node3D r)
    {
        var beam = Solid(new Color(0.85f, 0.65f, 0.1f), 0.6f, 0.2f);   // safety-yellow
        const float L = 6.85f, Y = 3.6f;
        Box(r, new Vector3(L / 2, Y + 0.09f, 0), new Vector3(L, 0.02f, 0.14f), beam);
        Box(r, new Vector3(L / 2, Y, 0), new Vector3(L, 0.16f, 0.018f), beam);
        Box(r, new Vector3(L / 2, Y - 0.09f, 0), new Vector3(L, 0.02f, 0.14f), beam);
        for (float x = 0.3f; x < L; x += 1.6f) Cyl(r, new Vector3(x, (Y + 0.1f + 3.99f) / 2, 0), 0.012f, 3.99f - Y - 0.1f, Steel, null, 8);
        for (int k = 0; k < 4; k++) Box(r, new Vector3(0.3f + k * 1.6f, 3.985f, 0), new Vector3(0.12f, 0.01f, 0.12f), Steel);
        // the trolley: two wheels each side of the web, a hanger plate, the line
        float tx = 0.45f;
        foreach (float z in new[] { -0.04f, 0.04f }) foreach (float dx in new[] { -0.07f, 0.07f })
            Cyl(r, new Vector3(tx + dx, Y - 0.06f, z), 0.025f, 0.015f, Dark, new Vector3(90, 0, 0), 12);
        Box(r, new Vector3(tx, Y - 0.15f, 0), new Vector3(0.2f, 0.1f, 0.012f), Dark);
        Cyl(r, new Vector3(tx, (Y - 0.2f + 2.2f) / 2, 0), 0.006f, Y - 0.2f - 2.2f, Chrome, null, 6);
        var strap = Solid(new Color(0.85f, 0.4f, 0.05f), 0.85f);
        Torus(r, new Vector3(tx, 2.14f, 0), 0.05f, 0.01f, Chrome, new Vector3(90, 0, 0));
        Box(r, new Vector3(tx, 1.95f, 0), new Vector3(0.05f, 0.3f, 0.015f), strap);
        Torus(r, new Vector3(tx, 1.78f, 0), 0.13f, 0.02f, strap, new Vector3(0, 0, 0));
        // the end stops
        foreach (float x in new[] { 0.02f, L - 0.02f }) Box(r, new Vector3(x, Y - 0.14f, 0), new Vector3(0.04f, 0.08f, 0.1f), Solid(new Color(0.75f, 0.1f, 0.08f), 0.6f));
    }

    /// <summary>A stage spotlight on a stand, lens toward -z, tilted down a little.</summary>
    static void Spot093(Node3D r)
    {
        foreach (float a in new[] { 0f, 120f, 240f })
        {
            float rad = Mathf.DegToRad(a);
            Box(r, new Vector3(Mathf.Sin(rad) * 0.22f, 0.03f, Mathf.Cos(rad) * 0.22f), new Vector3(0.03f, 0.03f, 0.45f), Dark, new Vector3(0, a, 0));
        }
        Cyl(r, new Vector3(0, 0.03f, 0), 0.06f, 0.05f, Dark, null, 16);   // the hub over the legs' meeting point
        Cyl(r, new Vector3(0, 0.8f, 0), 0.02f, 1.55f, Dark, null, 10);
        Box(r, new Vector3(0, 1.62f, 0), new Vector3(0.33f, 0.025f, 0.03f), Dark);
        foreach (float x in new[] { -0.17f, 0.17f }) Box(r, new Vector3(x, 1.73f, 0), new Vector3(0.02f, 0.22f, 0.034f), Dark);
        var head = new Node3D { Position = new Vector3(0, 1.78f, 0), RotationDegrees = new Vector3(-12, 0, 0) };
        r.AddChild(head);
        Cyl(head, new Vector3(0, 0, 0), 0.14f, 0.34f, Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.3f), new Vector3(90, 0, 0), 20);
        Cyl(head, new Vector3(0, 0, -0.173f), 0.12f, 0.002f, Solid(new Color(1f, 0.95f, 0.8f), 0.2f, 0, 1.1f), new Vector3(90, 0, 0), 20);
        foreach (float a in new[] { 0f, 90f, 180f, 270f })   // barn doors
        {
            float rad = Mathf.DegToRad(a);
            Box(head, new Vector3(Mathf.Sin(rad) * 0.15f, Mathf.Cos(rad) * 0.15f, -0.24f), new Vector3(a % 180 == 0 ? 0.22f : 0.008f, a % 180 == 0 ? 0.008f : 0.22f, 0.12f), Dark);
        }
        Cyl(head, new Vector3(0, 0, 0.2f), 0.1f, 0.1f, Dark, new Vector3(90, 0, 0), 16);   // the back cap, sunk into the body
    }

    /// <summary>A wall first-aid cabinet (back at z 0, face +z): white, a red cross, a latch.</summary>
    static void Medkit093(Node3D r)
    {
        Box(r, new Vector3(0, 0, 0.07f), new Vector3(0.5f, 0.6f, 0.14f), Solid(new Color(0.9f, 0.9f, 0.88f), 0.5f));
        Box(r, new Vector3(0, 0, 0.142f), new Vector3(0.46f, 0.56f, 0.004f), Solid(new Color(0.93f, 0.93f, 0.91f), 0.45f));
        var red = Solid(new Color(0.8f, 0.08f, 0.06f), 0.6f);
        Box(r, new Vector3(0, 0.04f, 0.146f), new Vector3(0.2f, 0.06f, 0.004f), red);
        foreach (float y in new[] { 0.105f, -0.025f }) Box(r, new Vector3(0, y, 0.146f), new Vector3(0.06f, 0.07f, 0.004f), red);   // the cross's upright, above and below the bar
        Box(r, new Vector3(0.19f, -0.05f, 0.152f), new Vector3(0.02f, 0.08f, 0.016f), Chrome);
    }

    /// <summary>A folding stretcher on its legs, along z.</summary>
    static void Stretcher093(Node3D r)
    {
        foreach (float x in new[] { -0.27f, 0.27f }) Cyl(r, new Vector3(x, 0.32f, 0), 0.016f, 2.1f, Chrome, new Vector3(90, 0, 0), 8);
        Box(r, new Vector3(0, 0.325f, 0), new Vector3(0.52f, 0.01f, 1.85f), Solid(new Color(0.25f, 0.35f, 0.3f), 0.9f));
        foreach (float z in new[] { -0.75f, 0.75f }) foreach (float x in new[] { -0.27f, 0.27f })
            Cyl(r, new Vector3(x, 0.15f, z), 0.012f, 0.3f, Chrome, null, 8);
        var strap = Solid(new Color(0.85f, 0.4f, 0.05f), 0.85f);
        foreach (float z in new[] { -0.3f, 0.45f }) Box(r, new Vector3(0, 0.335f, z), new Vector3(0.56f, 0.008f, 0.05f), strap);
    }

    /// <summary>A square floor drain (top flush 6 mm proud of the floor).</summary>
    static void Drain093(Node3D r)
    {
        // a dark pit plate, steel bars laid across it (sunk 2 mm into it, tops 10 mm proud of the floor) and a frame
        Box(r, new Vector3(0, 0.002f, 0), new Vector3(0.44f, 0.004f, 0.44f), Solid(new Color(0.02f, 0.02f, 0.02f), 1f));
        var steel = Solid(new Color(0.22f, 0.22f, 0.23f), 0.5f, 0.5f);
        for (int k = -3; k <= 2; k++) Box(r, new Vector3(0, 0.006f, k * 0.06f + 0.03f), new Vector3(0.42f, 0.008f, 0.03f), steel);
        foreach (float z in new[] { -0.23f, 0.23f }) Box(r, new Vector3(0, 0.005f, z), new Vector3(0.5f, 0.01f, 0.04f), steel);
        foreach (float x in new[] { -0.23f, 0.23f }) Box(r, new Vector3(x, 0.0045f, 0), new Vector3(0.04f, 0.009f, 0.42f), steel);
    }

    /// <summary>A ceiling-corner camera on a bracket.</summary>
    static void Camera093(Node3D r)
    {
        Box(r, new Vector3(0, 0.1f, 0), new Vector3(0.06f, 0.2f, 0.06f), Dark);
        Box(r, new Vector3(0, 0, -0.12f), new Vector3(0.12f, 0.1f, 0.26f), Steel, new Vector3(-20, 0, 0));
        Cyl(r, new Vector3(0, -0.04f, -0.26f), 0.035f, 0.02f, Dark, new Vector3(70, 0, 0), 12);
    }

    /// <summary>A dark hole in the ground with a ragged dirt lip (flat, at y 0).</summary>
    static void Hole093(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.002f, 0), 1.0f, 0.004f, Solid(new Color(0.01f, 0.01f, 0.01f), 1f), null, 20);
        for (int k = 0; k < 10; k++)
        {
            float a = k * Mathf.Tau / 10;
            Ball(r, new Vector3(Mathf.Cos(a) * 1.05f, 0, Mathf.Sin(a) * 1.05f), 0.18f, Solid(new Color(0.25f, 0.22f, 0.18f), 1f), new Vector3(1.3f, 0.35f, 1f));
        }
    }

    /// <summary>A plain cardboard box stencilled "CEREAL".</summary>
    static void Cereal093(Node3D r)
    {
        Box(r, new Vector3(0, 0.15f, 0), new Vector3(0.2f, 0.3f, 0.07f), Solid(new Color(0.75f, 0.66f, 0.48f), 0.95f));
        Box(r, new Vector3(0, 0.2f, -0.0355f), new Vector3(0.15f, 0.05f, 0.002f), Solid(new Color(0.2f, 0.2f, 0.25f), 0.9f));
    }

    /// <summary>A slumped skeleton (lying, head toward -z).</summary>
    static void Skeleton093(Node3D r)
    {
        var bone = Solid(new Color(0.85f, 0.82f, 0.72f), 0.8f);
        Ball(r, new Vector3(0, 0.1f, -0.75f), 0.1f, bone, new Vector3(0.9f, 1, 1.1f));
        for (int k = 0; k < 6; k++) Torus(r, new Vector3(0, 0.1f, -0.5f + k * 0.06f), 0.11f - k * 0.006f, 0.008f, bone, new Vector3(90, 0, 0));
        Cyl(r, new Vector3(0, 0.07f, -0.2f), 0.02f, 0.6f, bone, new Vector3(90, 0, 0), 6);
        foreach (float x in new[] { -0.1f, 0.1f }) { Cyl(r, new Vector3(x, 0.05f, 0.35f), 0.022f, 0.8f, bone, new Vector3(90, 0, x * 40), 6); Cyl(r, new Vector3(x * 2.4f, 0.05f, -0.3f), 0.016f, 0.55f, bone, new Vector3(90, 0, x * 300), 6); }
    }

    /// <summary>A squat office safe (front -z, feet at y 0).</summary>
    static void Safe093(Node3D r)
    {
        Box(r, new Vector3(0, 0.45f, 0), new Vector3(0.7f, 0.9f, 0.6f), Solid(new Color(0.22f, 0.24f, 0.22f), 0.5f, 0.4f));
        Cyl(r, new Vector3(0.1f, 0.55f, -0.31f), 0.07f, 0.03f, Chrome, new Vector3(90, 0, 0), 20);
        Box(r, new Vector3(-0.15f, 0.55f, -0.315f), new Vector3(0.04f, 0.18f, 0.03f), Chrome);
    }

    /// <summary>A narrow shelf of disc copies (back at z 0, face -z after the 180 seat).</summary>
    static void Shelf093(Node3D r)
    {
        var wood = Solid(new Color(0.3f, 0.18f, 0.12f), 0.8f);
        Box(r, new Vector3(0, 1.0f, 0.15f), new Vector3(1.2f, 2.0f, 0.04f), wood);
        var disc = Solid(new Color(0.85f, 0.2f, 0.15f), 0.1f, 0.3f);
        for (int s = 0; s < 4; s++)
        {
            Box(r, new Vector3(0, 0.3f + s * 0.45f, 0), new Vector3(1.2f, 0.03f, 0.3f), wood);
            for (int k = 0; k < 7; k++) Cyl(r, new Vector3(-0.48f + k * 0.16f, 0.39f + s * 0.45f, 0.02f), 0.075f, 0.008f, disc, new Vector3(90, 0, 0), 16);
        }
    }

    /// <summary>The red room's console: an old terminal on a round plinth.</summary>
    static void Console093(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.4f, 0), 0.6f, 0.8f, Dark, null, 24);
        Box(r, new Vector3(0, 1.0f, 0), new Vector3(0.5f, 0.4f, 0.45f), Solid(new Color(0.78f, 0.75f, 0.66f), 0.8f));
        Box(r, new Vector3(0, 1.02f, -0.226f), new Vector3(0.36f, 0.27f, 0.004f), Solid(new Color(0.9f, 0.1f, 0.05f), 0.3f, 0, 1.2f));
    }

    /// <summary>A six-shot revolver (barrel along -z).</summary>
    static void Revolver093(Node3D r)
    {
        var gun = Solid(new Color(0.15f, 0.15f, 0.17f), 0.4f, 0.7f);
        Cyl(r, new Vector3(0, 0.02f, -0.1f), 0.01f, 0.14f, gun, new Vector3(90, 0, 0), 12);
        Cyl(r, new Vector3(0, 0.015f, 0), 0.022f, 0.045f, gun, new Vector3(90, 0, 0), 12);
        Box(r, new Vector3(0, -0.035f, 0.05f), new Vector3(0.025f, 0.09f, 0.035f), Solid(new Color(0.35f, 0.2f, 0.1f), 0.7f), new Vector3(-20, 0, 0));
    }

    /// <summary>A small brown bottle of capsules, labelled "LORD'S TEARS".</summary>
    static void Tears093(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.04f, 0), 0.022f, 0.08f, Solid(new Color(0.35f, 0.18f, 0.05f, 1f), 0.2f), null, 16);
        Cyl(r, new Vector3(0, 0.088f, 0), 0.02f, 0.016f, Solid(new Color(0.92f, 0.92f, 0.9f), 0.6f), null, 16);
        Cyl(r, new Vector3(0, 0.04f, 0), 0.0225f, 0.035f, Paper, null, 16);
    }

    // ------------------------------------------------------------------ SCP-092

    /// <summary>One small archive locker, 0.5 m cube (back at z 0, door face +z... seated so the door faces the room), with a number plate.</summary>
    static void Locker092(Node3D r)
    {
        var grey = Solid(new Color(0.5f, 0.52f, 0.5f), 0.6f, 0.3f);
        // an open-fronted steel box (back, sides, top, bottom) - the door is a separate leaf on a hinge
        var inside = Solid(new Color(0.32f, 0.33f, 0.32f), 0.7f, 0.2f);
        Box(r, new Vector3(0, 0.25f, 0.01f), new Vector3(0.52f, 0.5f, 0.02f), grey);
        foreach (float x in new[] { -0.25f, 0.25f }) Box(r, new Vector3(x, 0.25f, 0.25f), new Vector3(0.02f, 0.5f, 0.5f), grey);
        foreach (float y in new[] { 0.01f, 0.49f }) Box(r, new Vector3(0, y, 0.25f), new Vector3(0.48f, 0.02f, 0.5f), grey);
        Box(r, new Vector3(0, 0.25f, 0.025f), new Vector3(0.47f, 0.46f, 0.005f), inside);
        // the door: hinged on its left edge (seen from the front)
        var door = new Node3D { Name = "Door", Position = new Vector3(-0.24f, 0, 0.505f) };
        r.AddChild(door);
        Box(door, new Vector3(0.235f, 0.25f, 0), new Vector3(0.46f, 0.46f, 0.012f), Solid(new Color(0.58f, 0.6f, 0.58f), 0.55f, 0.3f));
        Box(door, new Vector3(0.41f, 0.25f, 0.012f), new Vector3(0.03f, 0.1f, 0.012f), Chrome);
        Box(door, new Vector3(0.16f, 0.4f, 0.0075f), new Vector3(0.14f, 0.05f, 0.004f), Paper);
        for (int k = 0; k < 4; k++) Box(door, new Vector3(0.16f, 0.12f + k * 0.03f, 0.0075f), new Vector3(0.2f, 0.008f, 0.004f), Dark);
    }

    /// <summary>A 1970s-style hi-fi: walnut case, brushed-aluminium face, two big knobs, VU meters, a CD tray (front -z).</summary>
    static void HiFi092(Node3D r)
    {
        var walnut = Solid(new Color(0.35f, 0.2f, 0.1f), 0.6f);
        var alu = Solid(new Color(0.78f, 0.78f, 0.76f), 0.35f, 0.7f);
        Box(r, new Vector3(0, 0.08f, 0), new Vector3(0.5f, 0.16f, 0.34f), walnut);
        Box(r, new Vector3(0, 0.08f, -0.172f), new Vector3(0.46f, 0.12f, 0.006f), alu);
        foreach (float x in new[] { -0.17f, 0.17f }) Cyl(r, new Vector3(x, 0.08f, -0.185f), 0.03f, 0.022f, Dark, new Vector3(90, 0, 0), 20);
        foreach (float x in new[] { -0.06f, 0.06f }) Box(r, new Vector3(x, 0.1f, -0.1765f), new Vector3(0.08f, 0.04f, 0.003f), Solid(new Color(0.95f, 0.75f, 0.35f), 0.4f, 0, 0.6f));
        Box(r, new Vector3(0, 0.045f, -0.177f), new Vector3(0.16f, 0.012f, 0.004f), Dark);   // the CD tray slot
        foreach (float x in new[] { -0.45f, 0.45f })
        {
            Box(r, new Vector3(x, 0.2f, 0.02f), new Vector3(0.28f, 0.4f, 0.26f), walnut);
            Cyl(r, new Vector3(x, 0.24f, -0.112f), 0.085f, 0.01f, Solid(new Color(0.12f, 0.1f, 0.09f), 1f), new Vector3(90, 0, 0), 24);
        }
    }

    /// <summary>A CD in a clear jewel case (lying flat).</summary>
    static void Cd092(Node3D r)
    {
        var clear = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.92f, 0.95f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        Box(r, new Vector3(0, 0.005f, 0), new Vector3(0.142f, 0.01f, 0.125f), clear);
        Box(r, new Vector3(0, 0.0105f, 0), new Vector3(0.12f, 0.001f, 0.12f), Solid(new Color(0.95f, 0.55f, 0.2f), 0.7f));   // the orange 70s cover
        Cyl(r, new Vector3(0, 0.0118f, 0), 0.04f, 0.001f, Solid(new Color(0.85f, 0.25f, 0.45f), 0.7f), null, 24);
    }

    /// <summary>A portable CD player with foam headphones (lying flat).</summary>
    static void Player092(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.012f, 0), 0.07f, 0.024f, Solid(new Color(0.75f, 0.76f, 0.8f), 0.4f, 0.4f), null, 28);
        Cyl(r, new Vector3(0, 0.025f, 0), 0.05f, 0.002f, Dark, null, 24);
        Torus(r, new Vector3(0, 0.01f, 0.13f), 0.07f, 0.004f, Dark, new Vector3(0, 0, 0));
        foreach (float x in new[] { -0.07f, 0.07f }) Cyl(r, new Vector3(x, 0.012f, 0.13f), 0.025f, 0.02f, Solid(new Color(0.85f, 0.35f, 0.1f), 1f), null, 12);
    }

    // ------------------------------------------------------------------ SCP-096's cell

    static StandardMaterial3D? _plate;
    static StandardMaterial3D Plate => _plate ??= Solid(new Color(0.36f, 0.36f, 0.37f), 0.55f, 0.6f);

    /// <summary>A torn edge of the cube's plate, curled outward (stands at y 0, along z, curling toward -z).</summary>
    static void Shard096(Node3D r)
    {
        for (int k = 0; k < 5; k++)
        {
            float y = 0.25f + k * 0.45f;
            float curl = 12 + (k % 2) * 14 + k * 3;
            Box(r, new Vector3(0.06f, y, -0.06f - k * 0.015f), new Vector3(0.14f + (k % 3) * 0.04f, 0.42f, 0.02f), Plate, new Vector3(-curl * 0.4f, curl, (k - 2) * 6));
        }
        Box(r, new Vector3(0.03f, 2.35f, -0.04f), new Vector3(0.1f, 0.2f, 0.02f), Plate, new Vector3(-20, 30, 15));
    }

    /// <summary>Breach debris: bent plate fragments and rivets on the floor.</summary>
    static void Debris096(Node3D r)
    {
        Box(r, new Vector3(0, 0.012f, 0), new Vector3(0.5f, 0.02f, 0.3f), Plate, new Vector3(4, 25, 8));
        Box(r, new Vector3(-0.45f, 0.01f, 0.3f), new Vector3(0.25f, 0.02f, 0.18f), Plate, new Vector3(-6, -40, 0));
        Box(r, new Vector3(0.35f, 0.03f, 0.4f), new Vector3(0.3f, 0.02f, 0.12f), Plate, new Vector3(0, 70, 22));
        for (int k = 0; k < 6; k++) Cyl(r, new Vector3(-0.3f + k * 0.13f, 0.01f, -0.25f + (k % 3) * 0.12f), 0.012f, 0.02f, Chrome, new Vector3(90, k * 30, 0), 8);
    }

    /// <summary>The sensor panel (back at z 0, face +z): a grey cabinet with a dark readout window, indicator lamps, a keypad.</summary>
    static void Panel096(Node3D r)
    {
        Box(r, new Vector3(0, 0, 0.04f), new Vector3(0.6f, 0.5f, 0.08f), Solid(new Color(0.5f, 0.52f, 0.5f), 0.55f, 0.3f));
        Box(r, new Vector3(0, 0.05f, 0.081f), new Vector3(0.44f, 0.22f, 0.004f), Solid(new Color(0.02f, 0.04f, 0.03f), 0.3f));
        for (int k = 0; k < 4; k++) Cyl(r, new Vector3(-0.2f + k * 0.13f, -0.16f, 0.085f), 0.014f, 0.01f, Solid(k == 3 ? new Color(1, 0.15f, 0.1f) : new Color(0.2f, 0.9f, 0.3f), 0.3f, 0, 1f), new Vector3(90, 0, 0), 12);
    }
}
