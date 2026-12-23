using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexModels12;

namespace ScpcbD.Annex;

/// <summary>SCP-093's worlds and chamber, second modelling pass (user 2026-12-18: "model this chamber and the other worlds that
/// 093 can take you to more"). Metres, y up, feet at y 0, furniture faces -z. Parts that touch stand 2+ mm apart.</summary>
public static partial class AnnexModels12b
{
    static bool Make093b(string name, Node3D r)
    {
        switch (name)
        {
            case "ladder093": Ladder093(r); return true;
            case "timber093": Timber093(r); return true;
            case "bulb093": Bulb093(r); return true;
            case "deadtree093": DeadTree093(r); return true;
            case "pole093": Pole093(r); return true;
            case "car093": Car093(r); return true;
            case "streetlamp093": StreetLamp093(r); return true;
            case "parkbench093": ParkBench093(r); return true;
            case "hydrant093": Hydrant093(r); return true;
            case "fence093": Fence093(r); return true;
            case "corn093": Corn093(r); return true;
            case "well093": Well093(r); return true;
            case "woodtable093": WoodTable093(r); return true;
            case "woodchair093": WoodChair093(r); return true;
            case "stove093": Stove093(r); return true;
            case "bunk093": Bunk093(r); return true;
            case "radio093": Radio093(r); return true;
            case "cans093": Cans093(r); return true;
            case "exambed093": ExamBed093(r); return true;
            case "medcab093": MedCab093(r); return true;
            case "elevator093": Elevator093(r); return true;
            case "planter093": Planter093(r); return true;
            case "exit093": Exit093(r); return true;
            case "crtdesk093": CrtDesk093(r); return true;
            case "mound093": Mound093(r); return true;
            case "tuft093": Tuft093(r); return true;
            case "rock093": Rock093(r); return true;
            case "tarp093": Tarp093(r); return true;
            case "intercom093": Intercom093(r); return true;
            case "tray093": Tray093(r); return true;
            case "harnesslocker093": HarnessLocker093(r); return true;
            case "clock093": Clock093(r); return true;
            case "watertank093": WaterTank093(r); return true;
        }
        return AnnexModels13.Make(name, r) || AnnexModels14.Make(name, r);
    }

    static StandardMaterial3D? _timber, _rust, _bark, _dryStalk, _stone, _iron;
    static StandardMaterial3D Timber => _timber ??= Solid(new Color(0.36f, 0.25f, 0.15f), 0.9f);
    static StandardMaterial3D Rust => _rust ??= Solid(new Color(0.42f, 0.24f, 0.13f), 0.85f, 0.3f);
    static StandardMaterial3D Bark => _bark ??= Solid(new Color(0.2f, 0.18f, 0.16f), 0.95f);
    static StandardMaterial3D DryStalk => _dryStalk ??= Solid(new Color(0.62f, 0.55f, 0.33f), 0.95f);
    static StandardMaterial3D Stone => _stone ??= Solid(new Color(0.45f, 0.44f, 0.41f), 0.95f);
    static StandardMaterial3D Iron => _iron ??= Solid(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.5f);

    /// <summary>A steel ladder 3 m tall, rails at x +-0.22, standing at z 0.</summary>
    static void Ladder093(Node3D r)
    {
        foreach (float x in new[] { -0.22f, 0.22f }) Box(r, new Vector3(x, 1.5f, 0), new Vector3(0.05f, 3.0f, 0.06f), Steel);
        for (float y = 0.3f; y < 3.0f; y += 0.3f) Cyl(r, new Vector3(0, y, 0), 0.016f, 0.386f, Steel, new Vector3(0, 0, 90), 8);
    }

    /// <summary>A mine-style timber frame across a 2 m tunnel: two posts and a lintel (2.3 m high).</summary>
    static void Timber093(Node3D r)
    {
        foreach (float x in new[] { -0.88f, 0.88f }) Box(r, new Vector3(x, 1.1f, 0), new Vector3(0.18f, 2.2f, 0.18f), Timber);
        Box(r, new Vector3(0, 2.29f, 0), new Vector3(1.94f, 0.18f, 0.2f), Timber);
    }

    /// <summary>A bare bulb hanging on its flex (the flex starts at y 0 and hangs 0.6 m).</summary>
    static void Bulb093(Node3D r)
    {
        Cyl(r, new Vector3(0, -0.3f, 0), 0.004f, 0.6f, Dark, null, 6);
        Cyl(r, new Vector3(0, -0.63f, 0), 0.016f, 0.05f, Dark, null, 10);
        Ball(r, new Vector3(0, -0.69f, 0), 0.035f, Solid(new Color(1f, 0.9f, 0.7f), 0.2f, 0, 2.5f), new Vector3(1, 1.3f, 1));
    }

    /// <summary>A big dead tree: a leaning trunk, split crown, bare crooked limbs (~6 m).</summary>
    static void DeadTree093(Node3D r)
    {
        Cyl(r, new Vector3(0, 1.6f, 0), 0.28f, 3.2f, Bark, new Vector3(0, 0, 4), 10, 0.18f);
        Cyl(r, new Vector3(0.35f, 4.0f, 0), 0.14f, 2.0f, Bark, new Vector3(0, 0, -18), 8, 0.07f);
        Cyl(r, new Vector3(-0.3f, 3.9f, 0.1f), 0.12f, 1.8f, Bark, new Vector3(15, 0, 22), 8, 0.06f);
        foreach (var (p, rot, l) in new[] { (new Vector3(0.9f, 4.3f, 0.2f), new Vector3(10, 0, -60), 1.4f), (new Vector3(-0.9f, 4.4f, -0.2f), new Vector3(-20, 0, 55), 1.2f),
                                            (new Vector3(0.2f, 3.0f, 0.6f), new Vector3(70, 0, 10), 1.1f), (new Vector3(-0.4f, 2.6f, -0.5f), new Vector3(-65, 0, -20), 0.9f),
                                            (new Vector3(0.6f, 5.0f, -0.1f), new Vector3(0, 0, -30), 0.8f) })
            Cyl(r, p, 0.045f, l, Bark, rot, 6, 0.015f);
        foreach (float a in new[] { 0f, 120f, 240f }) Cyl(r, new Vector3(Mathf.Cos(Mathf.DegToRad(a)) * 0.35f, 0.12f, Mathf.Sin(Mathf.DegToRad(a)) * 0.35f), 0.09f, 0.6f, Bark, new Vector3(Mathf.Sin(Mathf.DegToRad(a)) * 75, 0, -Mathf.Cos(Mathf.DegToRad(a)) * 75), 6, 0.03f);
    }

    /// <summary>A wooden power pole with a crossbar and glass insulators (8 m).</summary>
    static void Pole093(Node3D r)
    {
        Cyl(r, new Vector3(0, 4.0f, 0), 0.13f, 8.0f, Timber, null, 10, 0.11f);
        Box(r, new Vector3(0, 7.3f, 0), new Vector3(2.0f, 0.12f, 0.12f), Timber);
        var glass = Solid(new Color(0.35f, 0.55f, 0.5f), 0.2f);
        foreach (float x in new[] { -0.85f, -0.35f, 0.35f, 0.85f }) Cyl(r, new Vector3(x, 7.43f, 0), 0.035f, 0.14f, glass, null, 8);
    }

    /// <summary>A boxy old sedan, rusted, flat tyres, windows black (length along z, 4.6 m).</summary>
    static void Car093(Node3D r)
    {
        var paint = Solid(new Color(0.38f, 0.42f, 0.45f), 0.8f, 0.2f);
        var glass = Solid(new Color(0.04f, 0.05f, 0.06f), 0.15f, 0.2f);
        Box(r, new Vector3(0, 0.62f, 0), new Vector3(1.8f, 0.6f, 4.6f), paint);
        Box(r, new Vector3(0, 1.17f, 0.2f), new Vector3(1.6f, 0.5f, 2.2f), paint);
        Box(r, new Vector3(0, 1.17f, -0.902f), new Vector3(1.45f, 0.42f, 0.004f), glass);
        Box(r, new Vector3(0, 1.17f, 1.302f), new Vector3(1.45f, 0.42f, 0.004f), glass);
        foreach (float x in new[] { -0.802f, 0.802f }) Box(r, new Vector3(x, 1.17f, 0.2f), new Vector3(0.004f, 0.4f, 2.0f), glass);
        foreach (float x in new[] { -0.78f, 0.78f }) foreach (float z in new[] { -1.5f, 1.5f })
            Cyl(r, new Vector3(x * 1.06f, 0.3f, z), 0.32f, 0.22f, Dark, new Vector3(0, 0, 90), 14);
        Box(r, new Vector3(0, 0.45f, -2.32f), new Vector3(1.85f, 0.12f, 0.06f), Chrome);
        Box(r, new Vector3(0, 0.45f, 2.32f), new Vector3(1.85f, 0.12f, 0.06f), Chrome);
        foreach (var (c, s) in new[] { (new Vector3(-0.5f, 0.93f, -1.3f), new Vector3(0.6f, 0.004f, 0.8f)), (new Vector3(0.6f, 0.93f, 1.9f), new Vector3(0.5f, 0.004f, 0.5f)), (new Vector3(0.903f, 0.6f, 0.6f), new Vector3(0.004f, 0.3f, 1.2f)) })
            Box(r, c, s, Rust);   // rust patches, standing proud of the paint
    }

    /// <summary>A street lamp, 4.6 m, head reaching over -z; the lamp glass is dim violet.</summary>
    static void StreetLamp093(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.15f, 0), 0.12f, 0.3f, Iron, null, 12);
        Cyl(r, new Vector3(0, 2.4f, 0), 0.06f, 4.2f, Iron, null, 10, 0.045f);
        Box(r, new Vector3(0, 4.5f, -0.45f), new Vector3(0.08f, 0.08f, 0.9f), Iron);
        Box(r, new Vector3(0, 4.4f, -0.9f), new Vector3(0.35f, 0.12f, 0.5f), Iron);
        Box(r, new Vector3(0, 4.33f, -0.9f), new Vector3(0.3f, 0.02f, 0.44f), Solid(new Color(0.8f, 0.7f, 1f), 0.3f, 0, 1.5f));
    }

    static void ParkBench093(Node3D r)
    {
        foreach (float x in new[] { -0.75f, 0.75f }) { Box(r, new Vector3(x, 0.22f, 0), new Vector3(0.06f, 0.44f, 0.45f), Iron); Box(r, new Vector3(x, 0.65f, 0.2f), new Vector3(0.06f, 0.45f, 0.06f), Iron); }
        for (int k = 0; k < 3; k++) Box(r, new Vector3(0, 0.47f, -0.15f + k * 0.15f), new Vector3(1.7f, 0.04f, 0.11f), Timber);
        for (int k = 0; k < 2; k++) Box(r, new Vector3(0, 0.62f + k * 0.17f, 0.24f), new Vector3(1.7f, 0.11f, 0.04f), Timber);
    }

    static void Hydrant093(Node3D r)
    {
        var red = Solid(new Color(0.55f, 0.12f, 0.1f), 0.6f, 0.3f);
        Cyl(r, new Vector3(0, 0.32f, 0), 0.11f, 0.64f, red, null, 14);
        Ball(r, new Vector3(0, 0.66f, 0), 0.11f, red, new Vector3(1, 0.6f, 1));
        foreach (float x in new[] { -0.14f, 0.14f }) Cyl(r, new Vector3(x, 0.42f, 0), 0.045f, 0.07f, red, new Vector3(0, 0, 90), 10);
    }

    /// <summary>A split-rail wooden fence section, 3 m along x.</summary>
    static void Fence093(Node3D r)
    {
        foreach (float x in new[] { -1.45f, 1.45f }) Box(r, new Vector3(x, 0.6f, 0), new Vector3(0.12f, 1.2f, 0.12f), Timber);
        foreach (float y in new[] { 0.45f, 0.95f }) Box(r, new Vector3(0, y, 0.09f), new Vector3(2.98f, 0.1f, 0.05f), Timber);
    }

    /// <summary>A 3 m row of dry corn stalks (along x).</summary>
    static void Corn093(Node3D r)
    {
        var rng = new System.Random(93);
        for (float x = -1.4f; x <= 1.4f; x += 0.35f)
        {
            float h = 1.6f + (float)rng.NextDouble() * 0.6f, lean = (float)rng.NextDouble() * 10 - 5;
            Cyl(r, new Vector3(x, h / 2, 0), 0.02f, h, DryStalk, new Vector3(lean, 0, lean), 5, 0.01f);
            for (int k = 0; k < 3; k++) Box(r, new Vector3(x + 0.12f * (k % 2 == 0 ? 1 : -1), h * (0.35f + k * 0.2f), 0), new Vector3(0.3f, 0.01f, 0.06f), DryStalk, new Vector3(0, k * 60, k % 2 == 0 ? -35 : 35));
        }
    }

    static void Well093(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.4f, 0), 0.75f, 0.8f, Stone, null, 18);
        Cyl(r, new Vector3(0, 0.81f, 0), 0.6f, 0.004f, Solid(new Color(0.01f, 0.01f, 0.01f), 1f), null, 18);
        foreach (float x in new[] { -0.7f, 0.7f }) Box(r, new Vector3(x, 1.3f, 0), new Vector3(0.1f, 1.0f, 0.1f), Timber);
        Box(r, new Vector3(0, 1.85f, 0), new Vector3(1.6f, 0.1f, 0.1f), Timber);
        Box(r, new Vector3(0, 2.05f, 0), new Vector3(1.8f, 0.04f, 1.1f), Timber, new Vector3(0, 0, 0));
        Cyl(r, new Vector3(0, 1.3f, 0), 0.006f, 1.0f, Dark, null, 6);
        Cyl(r, new Vector3(0, 0.95f, 0), 0.1f, 0.22f, Timber, null, 10, 0.12f);
    }

    static void WoodTable093(Node3D r)
    {
        Box(r, new Vector3(0, 0.76f, 0), new Vector3(1.6f, 0.05f, 0.9f), Timber);
        foreach (float x in new[] { -0.72f, 0.72f }) foreach (float z in new[] { -0.37f, 0.37f }) Box(r, new Vector3(x, 0.37f, z), new Vector3(0.07f, 0.73f, 0.07f), Timber);
    }

    static void WoodChair093(Node3D r)
    {
        Box(r, new Vector3(0, 0.45f, 0), new Vector3(0.44f, 0.04f, 0.42f), Timber);
        foreach (float x in new[] { -0.19f, 0.19f }) foreach (float z in new[] { -0.18f, 0.18f }) Box(r, new Vector3(x, 0.215f, z), new Vector3(0.04f, 0.43f, 0.04f), Timber);
        foreach (float x in new[] { -0.19f, 0.19f }) Box(r, new Vector3(x, 0.72f, 0.18f), new Vector3(0.04f, 0.5f, 0.04f), Timber);
        for (int k = 0; k < 3; k++) Box(r, new Vector3(0, 0.6f + k * 0.13f, 0.18f), new Vector3(0.34f, 0.05f, 0.02f), Timber);
    }

    /// <summary>A cast-iron wood stove with its flue (2.6 m).</summary>
    static void Stove093(Node3D r)
    {
        Box(r, new Vector3(0, 0.45f, 0), new Vector3(0.8f, 0.7f, 0.55f), Iron);
        Box(r, new Vector3(0, 0.82f, 0), new Vector3(0.84f, 0.04f, 0.6f), Iron);
        Box(r, new Vector3(-0.15f, 0.42f, -0.277f), new Vector3(0.3f, 0.3f, 0.004f), Solid(new Color(0.06f, 0.05f, 0.05f), 0.7f, 0.4f));
        foreach (float x in new[] { -0.32f, 0.32f }) Box(r, new Vector3(x, 0.05f, 0), new Vector3(0.06f, 0.1f, 0.5f), Iron);
        Cyl(r, new Vector3(0.2f, 1.75f, 0.1f), 0.07f, 1.8f, Iron, null, 10);
        Cyl(r, new Vector3(0.2f, 0.88f, -0.05f), 0.11f, 0.04f, Iron, null, 14);   // a kettle-plate
    }

    /// <summary>A 1950s steel bunk bed (two bunks, thin mattresses, olive blankets).</summary>
    static void Bunk093(Node3D r)
    {
        var olive = Solid(new Color(0.3f, 0.33f, 0.2f), 0.95f);
        var tick = Solid(new Color(0.62f, 0.6f, 0.52f), 0.95f);
        foreach (float x in new[] { -0.45f, 0.45f }) foreach (float z in new[] { -0.95f, 0.95f }) Box(r, new Vector3(x, 0.85f, z), new Vector3(0.05f, 1.7f, 0.05f), Iron);
        foreach (float y in new[] { 0.35f, 1.25f })
        {
            Box(r, new Vector3(0, y, 0), new Vector3(0.86f, 0.04f, 1.86f), Iron);
            Box(r, new Vector3(0, y + 0.07f, 0), new Vector3(0.8f, 0.1f, 1.8f), tick);
            Box(r, new Vector3(0, y + 0.125f, 0.25f), new Vector3(0.82f, 0.012f, 1.2f), olive);
        }
    }

    /// <summary>A 1950s tube radio (front -z).</summary>
    static void Radio093(Node3D r)
    {
        Box(r, new Vector3(0, 0.15f, 0), new Vector3(0.45f, 0.3f, 0.25f), Solid(new Color(0.35f, 0.2f, 0.1f), 0.5f));
        Box(r, new Vector3(-0.08f, 0.17f, -0.127f), new Vector3(0.22f, 0.18f, 0.004f), Solid(new Color(0.75f, 0.68f, 0.5f), 0.9f));
        foreach (float x in new[] { 0.12f, 0.18f }) Cyl(r, new Vector3(x, 0.1f, -0.135f), 0.022f, 0.02f, Dark, new Vector3(90, 0, 0), 12);
        Box(r, new Vector3(0.15f, 0.22f, -0.127f), new Vector3(0.12f, 0.04f, 0.004f), Solid(new Color(0.85f, 0.75f, 0.45f), 0.3f));
    }

    /// <summary>A steel shelf of rusting tins and jars (1.8 m, back at z +0.2).</summary>
    static void Cans093(Node3D r)
    {
        var rng = new System.Random(931);
        foreach (float x in new[] { -0.58f, 0.58f }) Box(r, new Vector3(x, 0.9f, 0), new Vector3(0.04f, 1.8f, 0.4f), Iron);
        for (int s = 0; s < 4; s++)
        {
            float y = 0.15f + s * 0.45f;
            Box(r, new Vector3(0, y, 0), new Vector3(1.12f, 0.03f, 0.4f), Iron);
            for (float x = -0.48f; x < 0.5f; x += 0.13f)
            {
                if (rng.NextDouble() < 0.25) continue;
                var mat = rng.NextDouble() < 0.6 ? Rust : Solid(new Color(0.55f, 0.5f, 0.35f, 1f), 0.3f);
                Cyl(r, new Vector3(x, y + 0.075f, (float)rng.NextDouble() * 0.16f - 0.08f), 0.045f, 0.12f, mat, null, 10);
            }
        }
    }

    /// <summary>A doctor's examination couch with its paper roll (length along z).</summary>
    static void ExamBed093(Node3D r)
    {
        var vinyl = Solid(new Color(0.2f, 0.32f, 0.35f), 0.6f);
        foreach (float z in new[] { -0.8f, 0.8f }) Box(r, new Vector3(0, 0.33f, z), new Vector3(0.6f, 0.66f, 0.06f), Steel);
        Box(r, new Vector3(0, 0.7f, 0), new Vector3(0.68f, 0.1f, 1.9f), vinyl);
        Box(r, new Vector3(0, 0.85f, 0.75f), new Vector3(0.66f, 0.08f, 0.45f), vinyl, new Vector3(-20, 0, 0));
        Box(r, new Vector3(0, 0.757f, -0.2f), new Vector3(0.5f, 0.004f, 1.3f), Paper);
        Cyl(r, new Vector3(0, 0.82f, -0.98f), 0.06f, 0.55f, Paper, new Vector3(0, 0, 90), 12);
    }

    /// <summary>A wall medicine cabinet with glass doors and bottles (back at z 0, faces -z, bottom at y 0).</summary>
    static void MedCab093(Node3D r)
    {
        var white = Solid(new Color(0.88f, 0.88f, 0.86f), 0.5f, 0.1f);
        Box(r, new Vector3(0, 0.4f, -0.12f), new Vector3(0.8f, 0.8f, 0.24f), white);
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.88f, 0.9f, 0.22f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f };
        Box(r, new Vector3(0, 0.4f, -0.245f), new Vector3(0.72f, 0.72f, 0.004f), glass);
        var rng = new System.Random(937);
        foreach (float y in new[] { 0.1f, 0.4f })
        {
            Box(r, new Vector3(0, y + 0.08f, -0.12f), new Vector3(0.72f, 0.01f, 0.2f), white);
            for (float x = -0.3f; x < 0.32f; x += 0.1f)
                Cyl(r, new Vector3(x, y + 0.15f, -0.13f), 0.025f, 0.12f, Solid(rng.NextDouble() < 0.5 ? new Color(0.35f, 0.18f, 0.05f) : new Color(0.85f, 0.85f, 0.82f), 0.3f), null, 10);
        }
        Box(r, new Vector3(0, 0.9f, -0.12f), new Vector3(0.16f, 0.16f, 0.004f), Solid(new Color(0.8f, 0.1f, 0.1f), 0.6f));
    }

    /// <summary>Lift doors in a steel surround with a floor dial above (face -z, at z 0, bottom y 0).</summary>
    static void Elevator093(Node3D r)
    {
        Box(r, new Vector3(0, 1.25f, 0.04f), new Vector3(1.7f, 2.5f, 0.06f), Steel);
        foreach (float x in new[] { -0.36f, 0.36f }) Box(r, new Vector3(x, 1.05f, -0.002f), new Vector3(0.7f, 2.1f, 0.02f), Chrome);
        Cyl(r, new Vector3(0, 2.3f, -0.005f), 0.16f, 0.02f, Solid(new Color(0.75f, 0.62f, 0.3f), 0.4f, 0.6f), new Vector3(90, 0, 0), 20);
        Box(r, new Vector3(0.05f, 2.33f, -0.018f), new Vector3(0.012f, 0.13f, 0.004f), Dark, new Vector3(0, 0, -40));
        Box(r, new Vector3(0.95f, 1.1f, 0.0f), new Vector3(0.1f, 0.22f, 0.04f), Chrome);
        Cyl(r, new Vector3(0.95f, 1.15f, -0.025f), 0.02f, 0.01f, Solid(new Color(1f, 0.9f, 0.6f), 0.3f, 0, 0.8f), new Vector3(90, 0, 0), 10);
    }

    /// <summary>A concrete planter with a dead shrub.</summary>
    static void Planter093(Node3D r)
    {
        Box(r, new Vector3(0, 0.3f, 0), new Vector3(1.0f, 0.6f, 1.0f), Stone);
        Box(r, new Vector3(0, 0.606f, 0), new Vector3(0.86f, 0.004f, 0.86f), Solid(new Color(0.15f, 0.12f, 0.1f), 1f));
        foreach (var rot in new[] { new Vector3(10, 0, 15), new Vector3(-15, 0, -10), new Vector3(20, 0, -20), new Vector3(-5, 0, 25) })
            Cyl(r, new Vector3(0, 0.95f, 0), 0.015f, 0.7f, Bark, rot, 5, 0.005f);
    }

    /// <summary>A green EXIT box sign (lit), 0.4 m, faces -z, back at z 0.</summary>
    static void Exit093(Node3D r)
    {
        Box(r, new Vector3(0, 0, -0.04f), new Vector3(0.42f, 0.18f, 0.08f), Solid(new Color(0.9f, 0.9f, 0.88f), 0.6f));
        Box(r, new Vector3(0, 0, -0.082f), new Vector3(0.36f, 0.12f, 0.004f), Solid(new Color(0.1f, 0.85f, 0.3f), 0.4f, 0, 1.6f));
    }

    /// <summary>A desk with an old beige computer and its keyboard (faces -z, the screen glowing red).</summary>
    static void CrtDesk093(Node3D r)
    {
        var beige = Solid(new Color(0.78f, 0.75f, 0.66f), 0.8f);
        Box(r, new Vector3(0, 0.73f, 0), new Vector3(1.0f, 0.04f, 0.6f), Dark);
        foreach (float x in new[] { -0.45f, 0.45f }) Box(r, new Vector3(x, 0.355f, 0), new Vector3(0.04f, 0.71f, 0.56f), Dark);
        Box(r, new Vector3(0, 0.95f, 0.08f), new Vector3(0.42f, 0.38f, 0.4f), beige);
        Box(r, new Vector3(0, 0.96f, -0.122f), new Vector3(0.32f, 0.25f, 0.004f), Solid(new Color(0.7f, 0.08f, 0.05f), 0.3f, 0, 0.9f));
        Box(r, new Vector3(0, 0.765f, -0.2f), new Vector3(0.45f, 0.03f, 0.16f), beige);
        Box(r, new Vector3(0.3f, 0.82f, 0.1f), new Vector3(0.12f, 0.14f, 0.35f), beige);   // the disk drive unit
    }

    /// <summary>A low grassy-earth mound (flattened, ~4 m), for the dead landscapes.</summary>
    static void Mound093(Node3D r) => Ball(r, new Vector3(0, -0.2f, 0), 2.0f, Solid(new Color(0.3f, 0.3f, 0.3f), 1f), new Vector3(1.2f, 0.35f, 0.9f));

    /// <summary>A tuft of dead grey grass.</summary>
    static void Tuft093(Node3D r)
    {
        var grass = Solid(new Color(0.48f, 0.48f, 0.45f), 1f);
        for (int k = 0; k < 7; k++)
        {
            float a = k * 51f;
            Box(r, new Vector3(Mathf.Cos(Mathf.DegToRad(a)) * 0.05f, 0.16f, Mathf.Sin(Mathf.DegToRad(a)) * 0.05f), new Vector3(0.015f, 0.32f, 0.004f), grass, new Vector3(Mathf.Sin(Mathf.DegToRad(a)) * 25, a, Mathf.Cos(Mathf.DegToRad(a)) * 25));
        }
    }

    static void Rock093(Node3D r)
    {
        Ball(r, new Vector3(0, 0.1f, 0), 0.4f, Stone, new Vector3(1.2f, 0.55f, 0.9f));
        Ball(r, new Vector3(0.35f, 0.05f, 0.2f), 0.2f, Stone, new Vector3(1, 0.6f, 1.2f));
    }

    /// <summary>The mirror's heavy grey cover, folded on the floor (between tests the glass is draped).</summary>
    static void Tarp093(Node3D r)
    {
        var cloth = Solid(new Color(0.3f, 0.31f, 0.3f), 1f);
        for (int k = 0; k < 4; k++) Box(r, new Vector3(0, 0.03f + k * 0.045f, k * 0.02f), new Vector3(1.0f - k * 0.04f, 0.04f, 0.7f), cloth);
        Box(r, new Vector3(0, 0.215f, 0.06f), new Vector3(0.6f, 0.004f, 0.08f), Solid(new Color(0.95f, 0.78f, 0.1f), 0.8f));   // a yellow strap
    }

    /// <summary>A wall intercom: speaker grille, talk button, red light (back at z 0, faces -z).</summary>
    static void Intercom093(Node3D r)
    {
        Box(r, new Vector3(0, 0, -0.025f), new Vector3(0.22f, 0.3f, 0.05f), Solid(new Color(0.55f, 0.56f, 0.55f), 0.6f, 0.2f));
        for (int k = 0; k < 5; k++) Box(r, new Vector3(0, 0.07f - k * 0.025f, -0.052f), new Vector3(0.14f, 0.008f, 0.004f), Dark);
        Cyl(r, new Vector3(0, -0.1f, -0.055f), 0.025f, 0.012f, Solid(new Color(0.15f, 0.15f, 0.15f), 0.5f), new Vector3(90, 0, 0), 12);
        Cyl(r, new Vector3(0.07f, 0.12f, -0.053f), 0.008f, 0.008f, Solid(new Color(1f, 0.1f, 0.05f), 0.3f, 0, 1.5f), new Vector3(90, 0, 0), 8);
    }

    /// <summary>An overhead cable tray, 3 m along x with three cables (hangs from y 0 on two drop rods).</summary>
    static void Tray093(Node3D r)
    {
        foreach (float x in new[] { -1.2f, 1.2f }) Cyl(r, new Vector3(x, -0.2f, 0), 0.008f, 0.4f, Steel, null, 6);
        Box(r, new Vector3(0, -0.41f, 0), new Vector3(3.0f, 0.02f, 0.3f), Steel);
        foreach (float z in new[] { -0.146f, 0.146f }) Box(r, new Vector3(0, -0.37f, z), new Vector3(3.0f, 0.06f, 0.008f), Steel);
        var cols = new[] { new Color(0.1f, 0.1f, 0.1f), new Color(0.6f, 0.12f, 0.08f), new Color(0.15f, 0.25f, 0.55f) };
        for (int k = 0; k < 3; k++) Cyl(r, new Vector3(0, -0.375f, -0.08f + k * 0.08f), 0.022f, 3.0f, Solid(cols[k], 0.7f), new Vector3(0, 0, 90), 8);
    }

    /// <summary>A tall locker of spare tether harnesses (open mesh front, faces -z, back at z 0).</summary>
    static void HarnessLocker093(Node3D r)
    {
        var grey = Solid(new Color(0.4f, 0.43f, 0.4f), 0.6f, 0.3f);
        Box(r, new Vector3(0, 1.0f, 0.24f), new Vector3(0.9f, 2.0f, 0.02f), grey);
        foreach (float x in new[] { -0.44f, 0.44f }) Box(r, new Vector3(x, 1.0f, 0), new Vector3(0.02f, 2.0f, 0.46f), grey);
        foreach (float y in new[] { 0.01f, 1.99f }) Box(r, new Vector3(0, y, 0), new Vector3(0.86f, 0.02f, 0.46f), grey);
        var strap = Solid(new Color(0.9f, 0.45f, 0.08f), 0.8f);
        for (int k = 0; k < 3; k++)
        {
            float x = -0.27f + k * 0.27f;
            Cyl(r, new Vector3(x, 1.75f, 0.12f), 0.01f, 0.18f, Steel, new Vector3(90, 0, 0), 6);
            Box(r, new Vector3(x, 1.3f, 0.12f), new Vector3(0.06f, 0.8f, 0.012f), strap);
            Box(r, new Vector3(x, 1.0f, 0.1f), new Vector3(0.2f, 0.06f, 0.012f), strap);
            Torus(r, new Vector3(x, 0.88f, 0.1f), 0.035f, 0.008f, Chrome, new Vector3(90, 0, 0));
        }
        for (int k = 0; k < 7; k++) Box(r, new Vector3(0, 0.2f + k * 0.27f, -0.232f), new Vector3(0.86f, 0.012f, 0.004f), grey);   // the mesh front
    }

    /// <summary>A round wall clock (back at z 0, faces -z).</summary>
    static void Clock093(Node3D r)
    {
        Cyl(r, new Vector3(0, 0, -0.025f), 0.16f, 0.05f, Dark, new Vector3(90, 0, 0), 24);
        Cyl(r, new Vector3(0, 0, -0.052f), 0.145f, 0.004f, Paper, new Vector3(90, 0, 0), 24);
        Box(r, new Vector3(0.03f, 0.04f, -0.056f), new Vector3(0.01f, 0.1f, 0.003f), Dark, new Vector3(0, 0, -35));
        Box(r, new Vector3(-0.04f, 0.01f, -0.057f), new Vector3(0.12f, 0.008f, 0.003f), Dark, new Vector3(0, 0, 10));
    }

    /// <summary>A rusted water tower tank on legs (for the farm), 5 m.</summary>
    static void WaterTank093(Node3D r)
    {
        foreach (float x in new[] { -0.9f, 0.9f }) foreach (float z in new[] { -0.9f, 0.9f }) Box(r, new Vector3(x, 1.6f, z), new Vector3(0.12f, 3.2f, 0.12f), Timber);
        Cyl(r, new Vector3(0, 4.0f, 0), 1.3f, 1.6f, Rust, null, 18);
        Cyl(r, new Vector3(0, 5.05f, 0), 1.35f, 0.5f, Rust, null, 18, 0.1f);
    }
    // ------------------------------------------------------------------ the 093 inhabitants, second pass
    // (user 2026-12-18: "model the entities in the 093 worlds better")

    static Vector3[] P(params float[] v) { var a = new Vector3[v.Length / 3]; for (int i = 0; i < a.Length; i++) a[i] = new Vector3(v[3 * i], v[3 * i + 1], v[3 * i + 2]); return a; }

    /// <summary>A torso-giant, facing -z: a huge pale hairless torso with no legs - a ragged stump it drags along - sagging belly,
    /// ribs under the skin, a small head with empty sockets and a hanging jaw, and two enormously long arms ("Arms" &gt;
    /// "ArmL"/"ArmR", each hinged at the shoulder) reaching ahead to long-fingered hands on the ground. The module stretches
    /// "Arms" along z as you get close, and swings the arms in turn as it hauls itself along.</summary>
    static void Giant093(Node3D r)
    {
        var skin = Solid(new Color(0.8f, 0.73f, 0.68f), 0.85f);
        var skinDark = Solid(new Color(0.62f, 0.5f, 0.47f), 0.9f);
        var raw = Solid(new Color(0.45f, 0.2f, 0.18f), 0.7f);
        var black = Solid(new Color(0.03f, 0.02f, 0.02f), 0.9f);
        var body = new Node3D { Name = "Body" };
        r.AddChild(body);
        // the stump it drags: flesh gone ragged and grey-red where the legs should be
        Ball(body, new Vector3(0, 0.42f, 0.5f), 0.62f, skin, new Vector3(1.1f, 0.68f, 1.05f));
        Ball(body, new Vector3(0, 0.2f, 0.95f), 0.42f, raw, new Vector3(1.2f, 0.45f, 0.7f));
        foreach (float x in new[] { -0.35f, 0.05f, 0.4f }) Ball(body, new Vector3(x, 0.16f, 1.12f + x * 0.1f), 0.14f, skinDark, new Vector3(1, 0.6f, 1.3f));
        // the torso, leaning forward over the hands, a belly hanging to the ground
        Ball(body, new Vector3(0, 1.35f, 0.18f), 0.85f, skin, new Vector3(1, 1.12f, 0.74f));
        Ball(body, new Vector3(0, 0.78f, -0.22f), 0.56f, skin, new Vector3(1.08f, 0.8f, 0.78f));
        Ball(body, new Vector3(0, 1.95f, 0.38f), 0.55f, skin, new Vector3(1.5f, 0.6f, 0.9f));   // the hunched upper back
        for (int k = 0; k < 4; k++)   // ribs under the skin of the chest
        {
            float y = 1.22f + k * 0.15f, w = 0.62f - k * 0.04f;
            var pts = new System.Collections.Generic.List<Vector3>();
            for (int s = 0; s <= 8; s++)
            {
                float x = -w + 2 * w * s / 8f, q = 1 - (x / 0.85f) * (x / 0.85f) - ((y - 1.35f) / 0.95f) * ((y - 1.35f) / 0.95f);
                pts.Add(new Vector3(x, y - 0.05f * (x / w) * (x / w), 0.18f - 0.63f * Mathf.Sqrt(Mathf.Max(0.05f, q)) - 0.004f));
            }
            Tube(body, pts, t => 0.024f, skinDark, 12, 5);
        }
        Ball(body, new Vector3(0, 0.98f, -0.64f), 0.035f, skinDark, new Vector3(1, 1.4f, 0.4f));   // the navel
        // shoulders, a thick short neck, and a head too small for it
        foreach (float x in new[] { -0.78f, 0.78f }) Ball(body, new Vector3(x, 1.92f, 0.12f), 0.32f, skin);
        Cyl(body, new Vector3(0, 2.2f, 0.02f), 0.2f, 0.3f, skin, new Vector3(-20, 0, 0), 12);
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 2.45f, -0.06f) };
        body.AddChild(head);
        Ball(head, Vector3.Zero, 0.3f, skin, new Vector3(0.82f, 1.08f, 0.92f));
        Ball(head, new Vector3(0, 0.08f, -0.18f), 0.16f, skin, new Vector3(1.3f, 0.35f, 0.6f));   // the brow
        foreach (float x in new[] { -0.1f, 0.1f }) Ball(head, new Vector3(x, 0.02f, -0.235f), 0.058f, black, new Vector3(1, 0.85f, 0.4f));   // empty sockets
        Ball(head, new Vector3(0, -0.05f, -0.27f), 0.03f, skinDark, new Vector3(0.8f, 1.3f, 0.7f));   // what is left of a nose
        Ball(head, new Vector3(0, -0.2f, -0.2f), 0.09f, black, new Vector3(1.1f, 1.4f, 0.5f));   // the mouth, hanging open
        Ball(head, new Vector3(0, -0.3f, -0.13f), 0.12f, skin, new Vector3(1.2f, 0.45f, 0.9f));    // the slack jaw
        // the arms: shoulder (hinge) - elbow - wrist, then the hand flat on the ground, the fingers too long
        var arms = new Node3D { Name = "Arms", Position = new Vector3(0, 1.9f, 0) };
        r.AddChild(arms);
        foreach (int s in new[] { -1, 1 })
        {
            var arm = new Node3D { Name = s < 0 ? "ArmL" : "ArmR", Position = new Vector3(s * 0.86f, 0, 0.1f) };
            arms.AddChild(arm);
            Tube(arm, P(0, 0, 0, s * 0.18f, -0.45f, -0.6f, s * 0.22f, -0.75f, -1.05f), t => Mathf.Lerp(0.16f, 0.11f, t), skin, 14, 10);   // the upper arm
            Ball(arm, new Vector3(s * 0.22f, -0.75f, -1.05f), 0.12f, skin);                                                                // the elbow
            Tube(arm, P(s * 0.22f, -0.75f, -1.05f, s * 0.2f, -1.3f, -1.55f, s * 0.16f, -1.8f, -1.95f), t => Mathf.Lerp(0.11f, 0.075f, t), skin, 14, 10);   // the forearm
            Ball(arm, new Vector3(s * 0.16f, -1.82f, -2.05f), 0.13f, skin, new Vector3(1.1f, 0.42f, 1.2f));                                // the palm
            for (int f = 0; f < 5; f++)
            {
                float a = (f - 2) * 0.28f + (f == 0 ? -0.35f : 0) * s;
                var root = new Vector3(s * 0.16f + Mathf.Sin(a) * 0.09f, -1.84f, -2.12f - Mathf.Cos(a) * 0.06f);
                var tip = root + new Vector3(Mathf.Sin(a) * 0.38f, -0.03f, -Mathf.Cos(a) * 0.4f) * (f == 0 ? 0.6f : 1);
                var mid = (root + tip) / 2 + new Vector3(0, 0.05f, 0);
                Tube(arm, new[] { root, mid, tip }, t => Mathf.Lerp(0.024f, 0.014f, t), skin, 8, 6);
                Ball(arm, tip, 0.016f, skinDark, new Vector3(1, 0.6f, 1.3f));   // the nail
            }
        }
    }

    /// <summary>A watcher, facing -z: a grey person a little too tall and too thin, with no clothes, no hair, and no face - only
    /// a brow, the bump of a nose and two shallow dents where the eyes should be. The "Head" turns to follow you; the body
    /// ("Body") breathes and sways very slightly.</summary>
    static void Watcher093(Node3D r)
    {
        var grey = Solid(new Color(0.44f, 0.44f, 0.46f), 0.85f);
        var greyDark = Solid(new Color(0.3f, 0.3f, 0.32f), 0.9f);
        var body = new Node3D { Name = "Body" };
        r.AddChild(body);
        foreach (int s in new[] { -1, 1 })
        {
            Tube(body, P(s * 0.1f, 1.0f, 0, s * 0.095f, 0.52f, -0.025f, s * 0.09f, 0.08f, 0.01f), t => Mathf.Lerp(0.075f, 0.042f, t), grey, 14, 10);   // the legs
            Ball(body, new Vector3(s * 0.095f, 0.53f, -0.04f), 0.05f, grey, new Vector3(1, 1, 0.8f));                                                 // the knees
            Ball(body, new Vector3(s * 0.09f, 0.04f, -0.05f), 0.055f, grey, new Vector3(0.85f, 0.65f, 2.0f));                                         // the feet
        }
        Ball(body, new Vector3(0, 1.02f, 0), 0.17f, grey, new Vector3(1.1f, 0.65f, 0.75f));   // the pelvis
        Tube(body, P(0, 1.0f, 0, 0, 1.22f, 0.01f, 0, 1.45f, 0), t => t < 0.5f ? 0.12f : Mathf.Lerp(0.12f, 0.15f, (t - 0.5f) * 2), grey, 12, 12);   // the waist
        Ball(body, new Vector3(0, 1.42f, 0), 0.2f, grey, new Vector3(1.05f, 0.95f, 0.62f));   // the chest
        Ball(body, new Vector3(0, 1.32f, -0.115f), 0.06f, greyDark, new Vector3(2.2f, 0.12f, 0.3f));   // the line of the ribs
        foreach (int s in new[] { -1, 1 })
        {
            Ball(body, new Vector3(s * 0.2f, 1.53f, 0), 0.065f, grey);   // the shoulders
            Tube(body, P(s * 0.215f, 1.52f, 0, s * 0.235f, 1.2f, 0.025f, s * 0.245f, 0.88f, -0.01f), t => Mathf.Lerp(0.045f, 0.032f, t), grey, 14, 8);   // arms too long, hanging straight
            Ball(body, new Vector3(s * 0.245f, 0.8f, -0.01f), 0.045f, grey, new Vector3(0.5f, 1.5f, 0.9f));   // the hands, fingers together
        }
        Cyl(body, new Vector3(0, 1.64f, 0), 0.05f, 0.14f, grey, null, 10);   // the neck
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 1.7f, 0) };
        body.AddChild(head);
        Ball(head, new Vector3(0, 0.11f, 0), 0.105f, grey, new Vector3(0.86f, 1.18f, 1));
        Ball(head, new Vector3(0, 0.15f, -0.07f), 0.07f, grey, new Vector3(1.25f, 0.28f, 0.5f));   // the brow
        Ball(head, new Vector3(0, 0.1f, -0.1f), 0.02f, grey, new Vector3(0.7f, 1.5f, 0.8f));       // the nose, just a bump
        foreach (float x in new[] { -0.035f, 0.035f }) Ball(head, new Vector3(x, 0.125f, -0.088f), 0.022f, greyDark, new Vector3(1.1f, 0.6f, 0.35f));   // dents for eyes
    }
}
