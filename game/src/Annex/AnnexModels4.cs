using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-014 .. SCP-020's annex modules (metres, y up, front toward +z).
/// Parts that meet overlap (sink into each other) instead of touching face to face.</summary>
public static class AnnexModels4
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "armchair014": Armchair(r); return true;
            case "gramophone014": Gramophone(r); return true;
            case "sidetable014": SideTable(r); return true;
            case "records014": Records(r); return true;
            case "sealant015": Sealant(r); return true;
            case "lamp017": ArcLamp(r); return true;
            case "goo018": Gel(r); return true;
            case "ball018": r.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.1f, RadialSegments = 14, Rings = 7 }, MaterialOverride = Solid(new Color(0.85f, 0.08f, 0.06f), 0.25f), Position = new Vector3(0, 0.05f, 0) }); return true;
        }
        return AnnexModels5.Make(name, r);
    }

    static StandardMaterial3D Wood => AnnexKit.Mat("wood.jpg", new Color(0.55f, 0.36f, 0.24f));
    static StandardMaterial3D Veneer => Tex("veneer.png", 1f, 0.75f);
    static StandardMaterial3D Brass
    {
        get { var m = Tex("brass.png", 1f, 0.5f, 0.3f); m.CullMode = BaseMaterial3D.CullModeEnum.Disabled; return m; }
    }

    /// <summary>A 1910s wingback armchair in green tufted leather on short turned legs.</summary>
    static void Armchair(Node3D r)
    {
        var leather = Tex("tufted.png", 1f, 0.8f, 0, new Color(0.45f, 0.6f, 0.45f));
        var dark = Solid(new Color(0.2f, 0.12f, 0.08f), 0.8f);
        Box(r, new Vector3(0, 0.31f, 0.02f), new Vector3(0.78f, 0.22f, 0.7f), leather);          // base
        Box(r, new Vector3(0, 0.456f, 0.06f), new Vector3(0.6f, 0.1f, 0.6f), leather);            // cushion (sunk into the base)
        Box(r, new Vector3(0, 0.78f, -0.27f), new Vector3(0.76f, 0.78f, 0.16f), leather);        // back
        foreach (float x in new[] { -0.34f, 0.34f })
        {
            Box(r, new Vector3(x, 0.55f, 0.045f), new Vector3(0.13f, 0.3f, 0.66f), leather);     // arms
            Box(r, new Vector3(x * 1.06f, 0.95f, -0.2f), new Vector3(0.1f, 0.4f, 0.22f), leather); // wings
            foreach (float z in new[] { -0.28f, 0.32f })
                Cyl(r, new Vector3(x * 1.02f, 0.11f, z), 0.03f, 0.2f, dark, null, 10, 0.022f);
        }
    }

    /// <summary>A wind-up gramophone: veneer case, turntable with a record, brass horn and crank.</summary>
    static void Gramophone(Node3D r)
    {
        var black = Solid(new Color(0.04f, 0.04f, 0.045f), 0.35f);
        Box(r, new Vector3(0, 0.07f, 0), new Vector3(0.34f, 0.14f, 0.34f), Veneer);
        Cyl(r, new Vector3(0, 0.143f, 0.02f), 0.14f, 0.016f, Solid(new Color(0.12f, 0.1f, 0.09f), 0.6f), null, 28);  // platter
        Cyl(r, new Vector3(0, 0.153f, 0.02f), 0.125f, 0.006f, black, null, 28);                                  // the record
        Cyl(r, new Vector3(0, 0.158f, 0.02f), 0.035f, 0.004f, Solid(new Color(0.6f, 0.12f, 0.1f), 0.8f), null, 16); // label
        Cyl(r, new Vector3(0, 0.16f, 0.02f), 0.005f, 0.04f, Brass, null, 8);                                     // spindle
        // the case's plinth and lid moulding
        Box(r, new Vector3(0, 0.012f, 0), new Vector3(0.37f, 0.024f, 0.37f), Wood); Box(r, new Vector3(0, 0.126f, 0), new Vector3(0.362f, 0.012f, 0.362f), Wood);
        // the back bracket, the elbow up out of it and over, and the horn going on from it in one line (user 2027-01-01: "looks off": the neck was
        // kinked at a corner and the horn sat on it askew)
        const float lean = 52; float sl = Mathf.Sin(Mathf.DegToRad(lean)), cl = Mathf.Cos(Mathf.DegToRad(lean));   // off upright, over the record
        Vector3 foot = new(0, 0.14f, -0.145f), mouth = new(0, 0.4f, -0.1f); var dir = new Vector3(0, cl, sl);
        Cyl(r, foot + Vector3.Up * 0.008f, 0.022f, 0.018f, Brass, null, 16);
        var pts = new List<Vector3>(); Vector3 c1 = foot + Vector3.Up * 0.16f, c2 = mouth - dir * 0.13f;
        for (int i = 0; i <= 16; i++) { float t = i / 16f, u = 1 - t; pts.Add(u * u * u * foot + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * mouth); }
        Inst(Tube(pts, t => 0.014f + t * 0.007f, 14), Brass, r);
        Cyl(r, mouth, 0.026f, 0.02f, Brass, new Vector3(lean, 0, 0), 16);   // the collar
        var horn = Inst(Lathe(new[] { new Vector2(0.021f, 0), new Vector2(0.027f, 0.08f), new Vector2(0.038f, 0.16f), new Vector2(0.056f, 0.23f), new Vector2(0.084f, 0.29f), new Vector2(0.125f, 0.335f), new Vector2(0.17f, 0.36f), new Vector2(0.205f, 0.37f), new Vector2(0.213f, 0.366f) }, 36), Brass, r,
            mouth, new Vector3(lean, 0, 0));
        horn.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        // the tone arm from the bracket to the record, its sound box and needle
        Vector3 ta = new(0.02f, 0.2f, -0.14f), tb = new(0.085f, 0.185f, 0.01f);
        Inst(Tube(new List<Vector3> { ta, ta + new Vector3(0.05f, 0.012f, 0.03f), tb + new Vector3(0.012f, 0.01f, -0.06f), tb }, _ => 0.007f, 8), Brass, r);
        Cyl(r, tb + new Vector3(0, -0.004f, 0.012f), 0.022f, 0.012f, Brass, new Vector3(0, 0, 90), 16); Cyl(r, tb + new Vector3(0, -0.02f, 0.02f), 0.002f, 0.024f, Brass, null, 6);
        // the crank on the right: a shaft, an arm down, a wooden grip
        Cyl(r, new Vector3(0.2f, 0.08f, 0.05f), 0.007f, 0.07f, Brass, new Vector3(0, 0, 90), 10);
        Box(r, new Vector3(0.235f, 0.055f, 0.05f), new Vector3(0.008f, 0.07f, 0.014f), Brass);
        Cyl(r, new Vector3(0.26f, 0.026f, 0.05f), 0.011f, 0.05f, Wood, new Vector3(0, 0, 90), 10);
    }

    /// <summary>A canister of fast-setting sealant: a yellow can, a black nozzle, a hazard band.</summary>
    static void Sealant(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.09f, 0), 0.04f, 0.18f, Solid(new Color(0.85f, 0.7f, 0.12f), 0.6f), null, 16);
        Cyl(r, new Vector3(0, 0.09f, 0), 0.0408f, 0.04f, Tex("hazard.png", 1f, 0.8f), null, 16);
        Cyl(r, new Vector3(0, 0.19f, 0), 0.025f, 0.03f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f), null, 12, 0.015f);
        Cyl(r, new Vector3(0, 0.215f, 0.015f), 0.006f, 0.04f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f), new Vector3(60, 0, 0), 8);
    }

    /// <summary>A spare arc lamp: a fat quartz bulb on a ceramic base with two contacts.</summary>
    static void ArcLamp(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.03f, 0), 0.035f, 0.06f, Solid(new Color(0.9f, 0.88f, 0.82f), 0.7f), null, 14);
        var quartz = new StandardMaterial3D { AlbedoColor = new Color(0.9f, 0.95f, 1f, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.1f };
        Inst(AnnexMesh.Lathe(new[] { new Vector2(0.02f, 0), new Vector2(0.045f, 0.04f), new Vector2(0.045f, 0.1f), new Vector2(0.02f, 0.14f), new Vector2(0.001f, 0.15f) }, 14), quartz, r, new Vector3(0, 0.06f, 0));
        Cyl(r, new Vector3(0, 0.12f, 0), 0.004f, 0.1f, Solid(new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.8f), null, 6);
        foreach (float x in new[] { -0.012f, 0.012f }) Cyl(r, new Vector3(x, -0.008f, 0), 0.004f, 0.02f, Brass, null, 6);
    }

    /// <summary>A canister of containment gel: a squat white tub, a green label, a screw lid.</summary>
    static void Gel(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.09f, 0), 0.07f, 0.18f, Solid(new Color(0.88f, 0.88f, 0.85f), 0.6f), null, 18);
        Cyl(r, new Vector3(0, 0.09f, 0), 0.0712f, 0.08f, Solid(new Color(0.35f, 0.6f, 0.25f), 0.6f), null, 18);
        Cyl(r, new Vector3(0, 0.19f, 0), 0.072f, 0.024f, Solid(new Color(0.2f, 0.45f, 0.2f), 0.5f), null, 18);
    }

    /// <summary>A round pedestal side table.</summary>
    static void SideTable(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.61f, 0), 0.3f, 0.03f, Veneer, null, 28);
        Cyl(r, new Vector3(0, 0.31f, 0), 0.035f, 0.6f, Wood, null, 12);
        Cyl(r, new Vector3(0, 0.025f, 0), 0.18f, 0.05f, Wood, null, 20, 0.12f);
    }

    /// <summary>A low record cabinet: veneer box, open front shelves of paper sleeves.</summary>
    static void Records(Node3D r)
    {
        const float w = 1.2f, h = 0.8f, d = 0.42f;
        Box(r, new Vector3(0, h - 0.02f, 0), new Vector3(w, 0.04f, d), Veneer);                // top
        Box(r, new Vector3(0, 0.03f, 0), new Vector3(w, 0.06f, d), Veneer);                     // plinth
        foreach (float x in new[] { -w / 2 + 0.02f, w / 2 - 0.02f, 0 })
            Box(r, new Vector3(x, h / 2, 0), new Vector3(0.03f, h - 0.03f, d - 0.01f), Veneer);  // sides and divider
        Box(r, new Vector3(0, h / 2, -d / 2 + 0.02f), new Vector3(w - 0.05f, h - 0.045f, 0.02f), Veneer); // back (set in from the sides)
        Box(r, new Vector3(0, 0.39f, 0), new Vector3(w - 0.02f, 0.025f, d - 0.03f), Veneer);    // shelf
        var rng = new System.Random(14);
        var sleeves = new[] { new Color(0.62f, 0.5f, 0.34f), new Color(0.5f, 0.38f, 0.26f), new Color(0.7f, 0.62f, 0.48f), new Color(0.34f, 0.3f, 0.28f) };
        foreach (float y0 in new[] { 0.06f, 0.4f })
            foreach (float x0 in new[] { -w / 2 + 0.05f, 0.03f })
                for (float x = x0; x < x0 + 0.5f; x += 0.026f + (float)rng.NextDouble() * 0.01f)
                {
                    float lean = (float)rng.NextDouble() * 6 - 3;
                    Box(r, new Vector3(x, y0 + 0.16f, 0.01f), new Vector3(0.012f, 0.3f, 0.31f), Solid(sleeves[rng.Next(sleeves.Length)], 0.95f), new Vector3(0, 0, lean));
                }
    }
}
