using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-012 .. SCP-020's annex modules (metres, y up).</summary>
public static class AnnexModels3
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "cig013": Cig013(r); return true;
            case "matches013": Matches013(r); return true;
            case "carton013": Carton013(r, false); return true;
            case "cartonopen013": Carton013(r, true); return true;
            case "sink": Sink(r); return true;
        }
        return AnnexModels4.Make(name, r);
    }

    static readonly Color Paper = new(0.93f, 0.92f, 0.88f), Filter = new(0.42f, 0.55f, 0.78f);

    /// <summary>A Blue Lady cigarette: white paper, a pale blue filter (lying along z).</summary>
    static void Cig013(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.004f, 0.012f), 0.004f, 0.06f, Solid(Paper, 0.9f), new Vector3(90, 0, 0), 12);
        Cyl(r, new Vector3(0, 0.004f, -0.03f), 0.0041f, 0.024f, Solid(Filter, 0.8f), new Vector3(90, 0, 0), 12);
    }

    static void Matches013(Node3D r)
    {
        Box(r, new Vector3(0, 0.003f, 0), new Vector3(0.04f, 0.006f, 0.05f), Solid(new Color(0.12f, 0.2f, 0.45f), 0.8f));
        Box(r, new Vector3(0, 0.0062f, -0.019f), new Vector3(0.036f, 0.0005f, 0.008f), Solid(new Color(0.35f, 0.25f, 0.2f), 1f)); // striker
        Box(r, new Vector3(0, 0.0063f, 0.008f), new Vector3(0.024f, 0.0004f, 0.018f), Solid(new Color(0.9f, 0.88f, 0.8f), 0.9f)); // label
    }

    /// <summary>The carton: a blue-and-white card box; open, packs and loose cigarettes show at the top.</summary>
    static void Carton013(Node3D r, bool open)
    {
        var blue = Solid(new Color(0.2f, 0.33f, 0.6f), 0.75f);
        var white = Solid(Paper, 0.85f);
        // overlays stand 4+ mm off the faces under them (--annex-zfight's tolerance is 3 mm)
        Box(r, new Vector3(0, 0.04f, 0), new Vector3(0.27f, 0.08f, 0.11f), blue);
        Box(r, new Vector3(0, 0.04f, 0.0605f), new Vector3(0.2f, 0.045f, 0.002f), white);   // the label band
        Box(r, new Vector3(0, 0.04f, -0.0605f), new Vector3(0.2f, 0.045f, 0.002f), white);
        Box(r, new Vector3(-0.06f, 0.04f, 0.0665f), new Vector3(0.05f, 0.03f, 0.002f), Solid(new Color(0.35f, 0.5f, 0.85f), 0.7f)); // her silhouette tile
        if (!open) { Box(r, new Vector3(0, 0.085f, 0), new Vector3(0.27f, 0.002f, 0.11f), blue); return; }
        // the lid folded back, the packs standing up out of it
        Box(r, new Vector3(0, 0.11f, -0.075f), new Vector3(0.27f, 0.06f, 0.002f), blue, new Vector3(-25, 0, 0));
        for (int i = 0; i < 4; i++) Box(r, new Vector3(-0.1f + i * 0.066f, 0.09f, 0), new Vector3(0.058f, 0.012f, 0.1f), i % 2 == 0 ? white : Solid(new Color(0.85f, 0.88f, 0.95f), 0.85f));
    }

    /// <summary>A wall-hung steel washbasin with a tap (back against the wall at z = 0, front toward +z).</summary>
    static void Sink(Node3D r)
    {
        var steel = Solid(new Color(0.7f, 0.72f, 0.74f), 0.35f, 0.8f);
        Box(r, new Vector3(0, 0.79f, 0.13f), new Vector3(0.56f, 0.1f, 0.24f), steel);                                   // the basin block
        Box(r, new Vector3(0, 0.846f, 0.135f), new Vector3(0.48f, 0.004f, 0.17f), Solid(new Color(0.48f, 0.5f, 0.52f), 0.3f, 0.8f)); // the bowl
        Ball(r, new Vector3(0, 0.849f, 0.135f), 0.016f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.6f), new Vector3(1, 0.3f, 1));     // plughole
        Box(r, new Vector3(0, 0.595f, 0.05f), new Vector3(0.08f, 0.27f, 0.06f), Solid(new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.6f)); // drain pipe
        Cyl(r, new Vector3(0, 0.9f, 0.035f), 0.012f, 0.13f, steel, null, 12);                                             // the tap
        Cyl(r, new Vector3(0, 0.955f, 0.085f), 0.01f, 0.09f, steel, new Vector3(90, 0, 0), 12);
    }

}
