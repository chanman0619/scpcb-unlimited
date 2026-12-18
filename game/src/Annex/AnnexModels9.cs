using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-061 .. SCP-070's annex modules and items (metres, y up; items lie along z; figures face -z).</summary>
public static class AnnexModels9
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "cd061": Cd061(r); return true;
            case "drive062": Drive062(r, new Color(0.15f, 0.15f, 0.17f)); return true;
            case "drivedata062": Drive062(r, new Color(0.55f, 0.12f, 0.1f)); return true;
            case "pc062": Pc062(r); return true;
            case "brush063": Brush063(r); return true;
            case "brick064": Brick064(r); return true;
            case "frag065": Frag065(r); return true;
            case "pen067": Pen067(r); return true;
            case "notepad067": Notepad067(r); return true;
            case "figure068": Figure068(r, 1f); return true;
            case "giant068": Giant068(r); return true;
            case "box068": Box068(r); return true;
            case "key068": Key068(r); return true;
            case "foam070": Foam070(r); return true;
            case "tray070": Tray070(r); return true;
            case "wings070": Wings070(r); return true;
            case "treadmill061": Treadmill061(r); return true;
            case "cupcake066": Cupcake066(r); return true;
        }
        return AnnexModels10.Make(name, r);
    }

    static StandardMaterial3D Steel(Color c) => Solid(c, 0.45f, 0.7f);
    static void RBox(Node3D r, Vector3 c, Vector3 size, float rad, Material m) => Inst(AnnexMeshX.RoundBox(size, rad), m, r, c);

    /// <summary>A clean-room coverall on a wire hanger. The origin is the rail's centre: the hook wraps it and the
    /// gown hangs below, broad face across the rail (x), thin along it (z).</summary>
    public static void Gown062(Node3D r, bool blue)
    {
        var wire = Steel(new Color(0.7f, 0.71f, 0.74f));
        var cloth = Solid(blue ? new Color(0.62f, 0.74f, 0.88f) : new Color(0.9f, 0.92f, 0.95f), 0.95f);
        var trim = Solid(blue ? new Color(0.38f, 0.5f, 0.68f) : new Color(0.7f, 0.74f, 0.8f), 0.9f);
        // the hook over the rail, the stem and the triangular hanger
        Torus(r, new Vector3(0, 0.004f, 0), 0.03f, 0.0045f, wire, new Vector3(90, 0, 0));
        Tube(r, new[] { new Vector3(0.03f, 0.004f, 0), new Vector3(0.012f, -0.05f, 0), new Vector3(0, -0.085f, 0) }, _ => 0.0045f, wire, 8, 6);
        foreach (int s in new[] { -1, 1 })
            Tube(r, new[] { new Vector3(0, -0.085f, 0), new Vector3(s * 0.21f, -0.175f, 0) }, _ => 0.0045f, wire, 4, 6);
        Tube(r, new[] { new Vector3(-0.21f, -0.175f, 0), new Vector3(0.21f, -0.175f, 0) }, _ => 0.0045f, wire, 4, 6);
        // the body: a flattened tube from the shoulders to a slightly flared hem
        var body = new Node3D { Scale = new Vector3(1, 1, 0.32f) };
        r.AddChild(body);
        Tube(body, new[] { new Vector3(0, -0.16f, 0), new Vector3(0, -0.45f, 0), new Vector3(0, -0.8f, 0), new Vector3(0, -1.22f, 0) },
            t => 0.205f + t * 0.03f + Mathf.Sin(t * Mathf.Pi) * 0.025f, cloth, 16, 14, true);
        Ball(body, new Vector3(0, -0.165f, 0), 0.2f, cloth, new Vector3(1.05f, 0.28f, 1f));   // the shoulders, closed over the hanger
        Torus(body, new Vector3(0, -1.22f, 0), 0.233f, 0.012f, trim);                           // the hem
        // the collar, the hood folded down the back, the front zip
        Torus(r, new Vector3(0, -0.14f, 0), 0.07f, 0.016f, trim, new Vector3(0, 0, 0));
        Ball(r, new Vector3(0, -0.26f, 0.05f), 0.15f, cloth, new Vector3(1f, 0.75f, 0.3f));
        Box(r, new Vector3(0, -0.6f, -0.079f), new Vector3(0.012f, 0.82f, 0.004f), trim);
        Box(r, new Vector3(0, -0.19f, -0.081f), new Vector3(0.016f, 0.03f, 0.006f), wire);    // the zip pull
        // sleeves hanging at the sides, elastic cuffs
        foreach (int s in new[] { -1, 1 })
        {
            Tube(r, new[] { new Vector3(s * 0.19f, -0.19f, 0.01f), new Vector3(s * 0.25f, -0.42f, 0.015f), new Vector3(s * 0.26f, -0.74f, 0.02f) }, t => 0.058f - t * 0.012f, cloth, 10, 10, true);
            Torus(r, new Vector3(s * 0.26f, -0.75f, 0.02f), 0.043f, 0.01f, trim);
        }
        // a size tag on the hanger
        Box(r, new Vector3(0.1f, -0.13f, 0), new Vector3(0.05f, 0.03f, 0.002f), Solid(new Color(0.95f, 0.95f, 0.9f), 0.9f), new Vector3(0, 0, -23));
    }

    /// <summary>SCP-062's standby diesel set: a 2.4 m acoustic canopy on a skid, control box at the -x end, radiator
    /// at +x, muffler on top with the exhaust up to a ceiling flange at <paramref name="ceiling"/>. Front faces -z.</summary>
    /// <summary>A beige 1990s CRT monitor, front (screen) toward -z; its front face at z = -0.18, the screen
    /// centre 0.18 above the base. The tube's back tapers in steps, vents along the top, a tilt-swivel foot.</summary>
    public static void Crt062(Node3D r, bool withScreen = false)
    {
        var beige = Solid(new Color(0.78f, 0.76f, 0.7f), 0.7f);
        var beige2 = Solid(new Color(0.72f, 0.7f, 0.64f), 0.75f);
        var dark = Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f);
        Cyl(r, new Vector3(0, 0.012f, 0.0f), 0.13f, 0.024f, beige2, null, 24);
        Box(r, new Vector3(0, 0.035f, 0.0f), new Vector3(0.12f, 0.03f, 0.12f), beige2);
        RBox(r, new Vector3(0, 0.2f, -0.13f), new Vector3(0.44f, 0.37f, 0.1f), 0.02f, beige);
        RBox(r, new Vector3(0, 0.205f, -0.03f), new Vector3(0.38f, 0.31f, 0.12f), 0.03f, beige);
        RBox(r, new Vector3(0, 0.21f, 0.08f), new Vector3(0.3f, 0.24f, 0.12f), 0.035f, beige2);
        RBox(r, new Vector3(0, 0.215f, 0.17f), new Vector3(0.18f, 0.15f, 0.08f), 0.03f, beige2);
        for (int i = 0; i < 7; i++) Box(r, new Vector3(-0.09f + i * 0.03f, 0.384f, -0.02f), new Vector3(0.012f, 0.004f, 0.1f), dark);
        // the bezel: a recessed dark surround round the glass, controls along the bottom lip
        Box(r, new Vector3(0, 0.205f, -0.182f), new Vector3(0.37f, 0.29f, 0.004f), Solid(new Color(0.15f, 0.15f, 0.15f), 0.5f));
        if (withScreen) Box(r, new Vector3(0, 0.205f, -0.186f), new Vector3(0.33f, 0.25f, 0.004f), Solid(new Color(0.05f, 0.07f, 0.07f), 0.15f, 0.3f));
        for (int i = 0; i < 4; i++) Cyl(r, new Vector3(0.08f + i * 0.025f, 0.04f, -0.181f), 0.006f, 0.006f, dark, new Vector3(90, 0, 0), 8);
        Cyl(r, new Vector3(-0.15f, 0.04f, -0.181f), 0.004f, 0.004f, Solid(new Color(0.2f, 0.9f, 0.3f), 0.3f, 0, 1.5f), new Vector3(90, 0, 0), 8);
        Box(r, new Vector3(-0.1f, 0.04f, -0.181f), new Vector3(0.06f, 0.012f, 0.004f), Solid(new Color(0.55f, 0.53f, 0.48f), 0.6f));
        Tube(r, new[] { new Vector3(0, 0.15f, 0.2f), new Vector3(0, 0.05f, 0.28f), new Vector3(0.05f, 0.01f, 0.35f) }, _ => 0.006f, dark, 8, 6);
    }

    /// <summary>A beige keyboard (front edge toward -z, 44 x 16 cm) with its key rows, and a coiled cable out the back.</summary>
    public static void Keyboard062(Node3D r)
    {
        var beige = Solid(new Color(0.78f, 0.76f, 0.7f), 0.7f);
        var key = Solid(new Color(0.86f, 0.84f, 0.78f), 0.65f);
        var keyD = Solid(new Color(0.6f, 0.59f, 0.55f), 0.65f);
        Box(r, new Vector3(0, 0.012f, 0), new Vector3(0.44f, 0.024f, 0.16f), beige, new Vector3(-4, 0, 0));
        for (int row = 0; row < 5; row++)
        {
            float z = -0.055f + row * 0.024f, y = 0.028f + row * 0.0017f;
            int n = row == 0 ? 0 : 14;
            for (int k = 0; k < n; k++) Box(r, new Vector3(-0.19f + k * 0.022f, y, z), new Vector3(0.018f, 0.008f, 0.018f), k == 0 || k == 13 ? keyD : key);
            if (row == 0) Box(r, new Vector3(-0.04f, y, z), new Vector3(0.13f, 0.008f, 0.018f), key);   // space bar
        }
        for (int k = 0; k < 4; k++) for (int q = 0; q < 3; q++) Box(r, new Vector3(0.14f + q * 0.022f, 0.03f, -0.031f + k * 0.022f), new Vector3(0.018f, 0.008f, 0.018f), keyD);
        Tube(r, new[] { new Vector3(0, 0.01f, 0.08f), new Vector3(0.02f, 0.005f, 0.14f), new Vector3(-0.03f, 0.005f, 0.2f) }, _ => 0.003f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f), 8, 5);
    }

    /// <summary>A mini-tower PC case (front toward -z): drive bays, a floppy slot, a power button.</summary>
    public static void Tower062(Node3D r)
    {
        var beige = Solid(new Color(0.78f, 0.76f, 0.7f), 0.7f);
        var dark = Solid(new Color(0.12f, 0.12f, 0.12f), 0.5f);
        RBox(r, new Vector3(0, 0.21f, 0), new Vector3(0.19f, 0.42f, 0.42f), 0.01f, beige);
        for (int i = 0; i < 2; i++) Box(r, new Vector3(0, 0.36f - i * 0.05f, -0.212f), new Vector3(0.15f, 0.04f, 0.004f), Solid(new Color(0.7f, 0.68f, 0.62f), 0.7f));
        Box(r, new Vector3(0, 0.25f, -0.212f), new Vector3(0.1f, 0.006f, 0.004f), dark);
        Cyl(r, new Vector3(0.04f, 0.1f, -0.212f), 0.014f, 0.004f, dark, new Vector3(90, 0, 0), 12);
        for (int i = 0; i < 5; i++) Box(r, new Vector3(0, 0.05f + i * 0.015f, -0.212f), new Vector3(0.1f, 0.005f, 0.004f), dark);
    }

    /// <summary>The two-person interlock pedestal (front toward -z): a floor plate, a square post, an angled head with
    /// two card readers side by side, each with its status lamp.</summary>
    public static void Interlock062(Node3D r)
    {
        var steel = Solid(new Color(0.55f, 0.57f, 0.6f), 0.4f, 0.7f);
        var dark = Solid(new Color(0.18f, 0.19f, 0.21f), 0.5f, 0.4f);
        Box(r, new Vector3(0, 0.01f, 0), new Vector3(0.3f, 0.02f, 0.3f), steel);
        for (int i = 0; i < 4; i++) Cyl(r, new Vector3((i % 2 == 0 ? -1 : 1) * 0.11f, 0.022f, (i < 2 ? -1 : 1) * 0.11f), 0.012f, 0.006f, dark, null, 6);
        Box(r, new Vector3(0, 0.6f, 0), new Vector3(0.12f, 1.16f, 0.12f), steel);
        Box(r, new Vector3(0, 1.3f, 0.01f), new Vector3(0.34f, 0.32f, 0.1f), dark, new Vector3(-15, 0, 0));
        foreach (int sx in new[] { -1, 1 })
        {
            Box(r, new Vector3(sx * 0.09f, 1.23f, -0.055f), new Vector3(0.11f, 0.1f, 0.03f), Solid(new Color(0.12f, 0.12f, 0.13f), 0.5f), new Vector3(-15, 0, 0));
            Box(r, new Vector3(sx * 0.09f, 1.255f, -0.075f), new Vector3(0.08f, 0.006f, 0.012f), Solid(new Color(0.02f, 0.02f, 0.02f), 0.6f), new Vector3(-15, 0, 0));
            Cyl(r, new Vector3(sx * 0.09f, 1.2f, -0.068f), 0.008f, 0.006f, Solid(new Color(1f, 0.15f, 0.1f), 0.3f, 0, 1.6f), new Vector3(75, 0, 0), 10);
        }
    }

    public static void Generator062(Node3D r, float ceiling)
    {
        var panels = AnnexPanel.Cb("metalpanels.jpg", new Color(0.62f, 0.66f, 0.55f));
        var dirty = AnnexPanel.Cb("dirtymetal.jpg", new Color(0.5f, 0.5f, 0.5f));
        var control = AnnexPanel.Cb("controlpanel.jpg");
        var pipe = AnnexPanel.Cb("Pipes.jpg");
        var iron = Solid(new Color(0.16f, 0.16f, 0.17f), 0.55f, 0.5f);
        var olive = Solid(new Color(0.38f, 0.42f, 0.32f), 0.6f, 0.3f);
        var rubber = Solid(new Color(0.06f, 0.06f, 0.06f), 0.9f);
        var chrome = Steel(new Color(0.75f, 0.76f, 0.78f));
        // the skid: two channel rails and cross members, rubber mounts, lifting eyes, a hazard edge
        foreach (float z in new[] { -0.5f, 0.5f })
        {
            Box(r, new Vector3(0, 0.06f, z), new Vector3(2.5f, 0.12f, 0.1f), iron);
            foreach (float x in new[] { -1.22f, 1.22f }) Torus(r, new Vector3(x, 0.17f, z), 0.04f, 0.012f, iron, new Vector3(0, 90, 0));
        }
        for (int i = 0; i < 4; i++) Box(r, new Vector3(-1.05f + i * 0.7f, 0.05f, 0), new Vector3(0.08f, 0.1f, 0.9f), iron);
        Box(r, new Vector3(0, 0.06f, -0.553f), new Vector3(2.4f, 0.07f, 0.006f), Tex("hazard.png", 0.4f));
        foreach (float x in new[] { -0.8f, 0.8f }) foreach (float z in new[] { -0.4f, 0.4f })
                Cyl(r, new Vector3(x, 0.14f, z), 0.06f, 0.05f, rubber);
        // the canopy: a body, its roof lip, louvred engine-bay doors on the front, plain doors on the back
        AnnexPanel.Box(r, new Vector3(0.2f, 0.84f, 0), new Vector3(2.0f, 1.32f, 1.0f), new AnnexPanel.Face(panels, 1.0f));
        Box(r, new Vector3(0.2f, 1.52f, 0), new Vector3(2.06f, 0.04f, 1.06f), olive);
        foreach (float x in new[] { -0.3f, 0.65f })
        {
            AnnexPanel.Box(r, new Vector3(x, 0.84f, -0.512f), new Vector3(0.86f, 1.18f, 0.024f), new AnnexPanel.Face(panels, 0.8f));
            for (int k = 0; k < 7; k++)   // louvres, angled
                Box(r, new Vector3(x, 0.98f + k * 0.055f, -0.532f), new Vector3(0.7f, 0.012f, 0.03f), olive, new Vector3(35, 0, 0));
            foreach (float y in new[] { 0.5f, 1.2f }) Box(r, new Vector3(x - 0.41f, y, -0.528f), new Vector3(0.03f, 0.1f, 0.016f), chrome);   // hinges
            Box(r, new Vector3(x + 0.36f, 0.82f, -0.535f), new Vector3(0.025f, 0.14f, 0.03f), chrome);                                    // handle
            Box(r, new Vector3(x + 0.36f, 0.82f, -0.522f), new Vector3(0.05f, 0.2f, 0.004f), iron);
        }
        Box(r, new Vector3(0.175f, 0.84f, -0.522f), new Vector3(0.05f, 1.2f, 0.024f), iron);   // the door seam
        Box(r, new Vector3(0.2f, 0.75f, 0.511f), new Vector3(1.9f, 1.1f, 0.022f), olive);       // back access panels
        // the control box at -x: panel face, key switch, e-stop, three gauges, hour meter
        AnnexPanel.Box(r, new Vector3(-1.0f, 0.84f, 0), new Vector3(0.4f, 1.32f, 1.0f), new AnnexPanel.Face(panels, 1.0f),
            front: new AnnexPanel.Face(control, Region: new Rect2(0.02f, 0.05f, 0.46f, 0.9f)));
        Box(r, new Vector3(-1.0f, 1.525f, 0), new Vector3(0.4f, 0.04f, 1.04f), olive);
        Cyl(r, new Vector3(-1.08f, 0.62f, -0.53f), 0.04f, 0.04f, Solid(new Color(0.85f, 0.75f, 0.1f), 0.6f), new Vector3(90, 0, 0), 16);
        Cyl(r, new Vector3(-1.08f, 0.62f, -0.555f), 0.035f, 0.03f, Solid(new Color(0.8f, 0.06f, 0.05f), 0.5f), new Vector3(90, 0, 0), 16);   // E-STOP
        Cyl(r, new Vector3(-0.92f, 0.62f, -0.52f), 0.018f, 0.02f, chrome, new Vector3(90, 0, 0), 12);    // key switch
        for (int i = 0; i < 3; i++)
        {
            var c = new Vector3(-1.1f + i * 0.1f, 1.3f, -0.513f);
            Cyl(r, c, 0.038f, 0.012f, Solid(new Color(0.9f, 0.89f, 0.83f)), new Vector3(90, 0, 0), 20);
            Torus(r, c + new Vector3(0, 0, -0.006f), 0.038f, 0.006f, chrome, new Vector3(90, 0, 0));
            Box(r, c + new Vector3(0, 0.012f, -0.008f), new Vector3(0.004f, 0.028f, 0.002f), Solid(new Color(0.7f, 0.08f, 0.06f)), new Vector3(0, 0, -40 + i * 35));
        }
        // the recoil starter: a T-handle on its cord, in a cup on the canopy front
        Cyl(r, new Vector3(-0.72f, 1.05f, -0.53f), 0.05f, 0.03f, iron, new Vector3(90, 0, 0), 16);
        Box(r, new Vector3(-0.72f, 1.05f, -0.565f), new Vector3(0.12f, 0.024f, 0.028f), rubber);
        // the radiator at +x: a grille over a fan shroud
        AnnexPanel.Box(r, new Vector3(1.29f, 0.84f, 0), new Vector3(0.18f, 1.32f, 1.0f), new AnnexPanel.Face(dirty, 1.0f));
        Box(r, new Vector3(1.39f, 0.86f, 0), new Vector3(0.02f, 1.05f, 0.85f), Tex("grate.png", 1.2f, 0.8f, 0, new Color(0.45f, 0.45f, 0.45f), true));
        Torus(r, new Vector3(1.384f, 0.86f, 0), 0.36f, 0.03f, iron, new Vector3(0, 0, 90));
        Cyl(r, new Vector3(1.43f, 1.45f, 0.3f), 0.04f, 0.08f, chrome);   // radiator cap
        // on top: the muffler on saddles, a flexible section, the exhaust to the ceiling flange
        foreach (float x in new[] { -0.2f, 0.6f }) Box(r, new Vector3(x, 1.6f, 0.15f), new Vector3(0.06f, 0.12f, 0.36f), iron);
        AnnexPanel.Pipe(r, new Vector3(0.2f, 1.78f, 0.15f), 0.16f, 1.1f, pipe, iron, new Vector3(0, 0, 90));
        Tube(r, new[] { new Vector3(0.75f, 1.78f, 0.15f), new Vector3(0.95f, 1.8f, 0.15f), new Vector3(1.02f, 1.98f, 0.15f) }, _ => 0.06f, pipe, 8, 12);
        for (int k = 0; k < 4; k++) Torus(r, new Vector3(1.02f, 2.0f + k * 0.04f, 0.15f), 0.065f, 0.01f, chrome);   // bellows
        float top = ceiling - 0.02f;
        AnnexPanel.Pipe(r, new Vector3(1.02f, (2.16f + top) / 2, 0.15f), 0.06f, top - 2.16f, pipe, null);
        Cyl(r, new Vector3(1.02f, top - 0.01f, 0.15f), 0.13f, 0.02f, iron);    // the ceiling flange
        Torus(r, new Vector3(1.02f, 2.4f, 0.15f), 0.075f, 0.014f, iron);      // a clamp
        // fuel and battery: a hose out of the back to the day tank, a battery box on the skid
        Tube(r, new[] { new Vector3(-0.5f, 0.3f, 0.52f), new Vector3(-0.5f, 0.2f, 0.7f), new Vector3(-0.9f, 0.12f, 0.9f) }, _ => 0.015f, rubber, 10, 8);
        Box(r, new Vector3(-1.0f, 0.24f, 0.62f), new Vector3(0.3f, 0.2f, 0.18f), rubber);
        foreach (float x in new[] { -1.08f, -0.92f }) Cyl(r, new Vector3(x, 0.35f, 0.62f), 0.015f, 0.025f, Solid(x < -1 ? new Color(0.7f, 0.1f, 0.1f) : new Color(0.1f, 0.1f, 0.1f), 0.5f));
        // the nameplate
        Box(r, new Vector3(0.2f, 1.4f, -0.517f), new Vector3(0.3f, 0.08f, 0.004f), Solid(new Color(0.75f, 0.72f, 0.6f), 0.4f, 0.6f));
    }

    /// <summary>A CD-ROM in a clear jewel case, a typed label (12 cm).</summary>
    static void Cd061(Node3D r)
    {
        Box(r, new Vector3(0, 0.005f, 0), new Vector3(0.142f, 0.01f, 0.125f), Solid(new Color(0.75f, 0.8f, 0.85f), 0.15f));
        Cyl(r, new Vector3(0.004f, 0.0105f, 0), 0.058f, 0.0012f, Solid(new Color(0.82f, 0.84f, 0.88f), 0.2f, 0.8f), null, 32);
        Cyl(r, new Vector3(0.004f, 0.0112f, 0), 0.008f, 0.0012f, Solid(new Color(0.9f, 0.9f, 0.92f), 0.4f), null, 16);
        Box(r, new Vector3(0.004f, 0.0113f, 0.03f), new Vector3(0.07f, 0.0008f, 0.02f), Solid(new Color(0.95f, 0.94f, 0.88f), 0.9f));
    }

    /// <summary>A pocket external hard drive with its cable (9 cm).</summary>
    static void Drive062(Node3D r, Color c)
    {
        Box(r, new Vector3(0, 0.009f, 0), new Vector3(0.08f, 0.018f, 0.115f), Solid(c, 0.5f, 0.2f));
        Box(r, new Vector3(0, 0.0185f, 0.035f), new Vector3(0.05f, 0.001f, 0.025f), Solid(new Color(0.85f, 0.85f, 0.82f), 0.8f));
        Cyl(r, new Vector3(0.025f, 0.012f, -0.058f), 0.003f, 0.006f, Solid(new Color(0.2f, 0.8f, 0.3f), 0.3f, 0, 1.5f), new Vector3(90, 0, 0), 8);
        Tube(r, new[] { new Vector3(-0.02f, 0.009f, -0.058f), new Vector3(-0.03f, 0.006f, -0.09f), new Vector3(0.0f, 0.004f, -0.12f), new Vector3(0.03f, 0.004f, -0.11f) }, _ => 0.0022f, Solid(new Color(0.05f, 0.05f, 0.05f), 0.6f), 14, 6);
    }

    /// <summary>SCP-062: an unbranded aluminium desktop case, "infomation is freedom" scratched near the back (0.45 m tall).</summary>
    static void Pc062(Node3D r)
    {
        var alu = Solid(new Color(0.72f, 0.73f, 0.75f), 0.35f, 0.85f);
        Box(r, new Vector3(0, 0.23f, 0), new Vector3(0.2f, 0.45f, 0.46f), alu);
        Box(r, new Vector3(0, 0.36f, -0.231f), new Vector3(0.16f, 0.05f, 0.004f), Solid(new Color(0.08f, 0.08f, 0.09f), 0.5f));
        Cyl(r, new Vector3(0.05f, 0.15f, -0.232f), 0.012f, 0.004f, Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f), new Vector3(90, 0, 0), 12);
        Cyl(r, new Vector3(0.05f, 0.15f, -0.234f), 0.004f, 0.002f, Solid(new Color(0.2f, 0.9f, 0.3f), 0.3f, 0, 2f), new Vector3(90, 0, 0), 8);
        for (int i = 0; i < 6; i++) Box(r, new Vector3(0, 0.08f + i * 0.02f, 0.2315f), new Vector3(0.14f, 0.006f, 0.003f), Solid(new Color(0.2f, 0.2f, 0.22f), 0.6f));
        // the scratched words: thin pale strokes on the side
        for (int i = 0; i < 12; i++) Box(r, new Vector3(0.1015f, 0.38f + (i % 2) * 0.004f, 0.12f + i * 0.007f), new Vector3(0.002f, 0.003f, 0.0045f), Solid(new Color(0.9f, 0.9f, 0.92f), 0.3f, 0.9f), new Vector3(0, 0, i % 3 * 20 - 20));
    }

    /// <summary>SCP-063: a pale blue plastic toothbrush, "The World's Best TothBrush" stencilled down the side (19 cm).</summary>
    static void Brush063(Node3D r)
    {
        var blue = Solid(new Color(0.55f, 0.75f, 0.92f), 0.3f);
        Tube(r, new[] { new Vector3(0, 0.008f, 0.09f), new Vector3(0, 0.009f, 0.0f), new Vector3(0, 0.011f, -0.06f), new Vector3(0, 0.012f, -0.075f) }, t => 0.0062f - t * 0.0022f, blue, 18, 10, true);
        Box(r, new Vector3(0, 0.013f, -0.085f), new Vector3(0.011f, 0.005f, 0.03f), blue);
        var bristle = Solid(new Color(0.96f, 0.96f, 0.98f), 0.8f);
        for (int i = 0; i < 6; i++) for (int j = 0; j < 2; j++)
                Cyl(r, new Vector3(-0.0025f + j * 0.005f, 0.0195f, -0.074f - i * 0.004f), 0.0018f, 0.008f, bristle, null, 6);
        for (int i = 0; i < 9; i++) Box(r, new Vector3(0.0065f, 0.009f, 0.06f - i * 0.009f), new Vector3(0.0004f, 0.0025f, 0.006f), Solid(new Color(0.12f, 0.2f, 0.4f), 0.6f));
    }

    /// <summary>SCP-064: a light brown earthenware brick (20 x 6 x 10 cm).</summary>
    static void Brick064(Node3D r)
    {
        var clay = Tex("brick064.png", 0.2f, 0.95f, 0, new Color(1f, 0.92f, 0.85f));
        Box(r, new Vector3(0, 0.03f, 0), new Vector3(0.1f, 0.06f, 0.2f), clay);
    }

    /// <summary>A fragment of SCP-065-1, the shattered stone Kokopelli figurine: a flute-player's bent body (9 cm).</summary>
    static void Frag065(Node3D r) => Frag065(r, 0);

    /// <summary>A shard of SCP-065-1, the broken Kokopelli figure: fired clay, painted bands, rough broken faces, and
    /// the fine red veins of whatever the clay has become. Variant 0 the head with its flute, 1 the hunched back,
    /// 2 a leg. About 8 cm.</summary>
    public static void Frag065(Node3D r, int variant)
    {
        var clay = Tex("granite.png", 0.6f, 0.95f, 0, new Color(0.95f, 0.62f, 0.45f));
        var core = Solid(new Color(0.48f, 0.33f, 0.25f), 1f);
        var red = Solid(new Color(0.62f, 0.16f, 0.1f), 0.9f);
        var black = Solid(new Color(0.12f, 0.1f, 0.09f), 0.9f);
        var vein = Solid(new Color(0.55f, 0.08f, 0.08f), 0.5f, 0, 0.35f);
        var rng = new System.Random(650 + variant);
        float R() => (float)rng.NextDouble();
        switch (variant)
        {
            case 0:   // the bent head, headdress spikes, the flute at the lips
                Ball(r, new Vector3(0, 0.022f, 0), 0.02f, clay, new Vector3(1f, 0.95f, 1.15f));
                Tube(r, new[] { new Vector3(0, 0.012f, 0.02f), new Vector3(0, 0.014f, 0.045f) }, t => 0.012f - t * 0.002f, clay, 6, 8);   // the neck, snapped
                for (int k = 0; k < 4; k++)
                    Tube(r, new[] { new Vector3((k - 1.5f) * 0.008f, 0.038f, 0.004f), new Vector3((k - 1.5f) * 0.016f, 0.064f, 0.012f) }, t => 0.003f - t * 0.002f, k % 2 == 0 ? red : black, 4, 5);
                Tube(r, new[] { new Vector3(0, 0.018f, -0.02f), new Vector3(0, 0.008f, -0.05f), new Vector3(0, -0.002f, -0.075f) }, t => 0.0032f + t * 0.0012f, clay, 8, 6);
                Cyl(r, new Vector3(0, -0.003f, -0.078f), 0.0055f, 0.004f, clay, new Vector3(70, 0, 0), 10);   // the flute's bell
                Ball(r, new Vector3(0.012f, 0.027f, -0.013f), 0.003f, black); Ball(r, new Vector3(-0.012f, 0.027f, -0.013f), 0.003f, black);
                Torus(r, new Vector3(0, 0.03f, 0), 0.019f, 0.0025f, red, new Vector3(0, 0, 0));
                Box(r, new Vector3(0, 0.012f, 0.05f), new Vector3(0.024f, 0.02f, 0.004f), core, new Vector3(15, 10, 5));   // the break
                break;
            case 1:   // the hunched back, banded
                Ball(r, new Vector3(0, 0.024f, 0), 0.034f, clay, new Vector3(1f, 0.7f, 1.3f));
                for (int k = 0; k < 3; k++) Torus(r, new Vector3(0, 0.024f, -0.024f + k * 0.022f), 0.033f - System.Math.Abs(k - 1) * 0.006f, 0.0028f, k == 1 ? black : red, new Vector3(90, 0, 0));
                Box(r, new Vector3(0, 0.006f, 0), new Vector3(0.062f, 0.012f, 0.08f), core, new Vector3(4, 0, -3));        // the broken underside
                Box(r, new Vector3(0.03f, 0.022f, 0.012f), new Vector3(0.008f, 0.03f, 0.05f), core, new Vector3(0, 12, 8));
                break;
            default:  // a bent leg with its foot
                Tube(r, new[] { new Vector3(0, 0.012f, 0.04f), new Vector3(0.006f, 0.016f, 0.0f), new Vector3(0, 0.012f, -0.035f) }, t => 0.011f - t * 0.004f, clay, 12, 8);
                Ball(r, new Vector3(0.004f, 0.016f, 0.0f), 0.012f, clay);
                Ball(r, new Vector3(0, 0.008f, -0.045f), 0.01f, clay, new Vector3(1.3f, 0.7f, 1.6f));
                Torus(r, new Vector3(0.006f, 0.016f, 0.012f), 0.012f, 0.0022f, red, new Vector3(90, 0, 0));
                Box(r, new Vector3(0, 0.012f, 0.045f), new Vector3(0.022f, 0.02f, 0.004f), core, new Vector3(-10, 0, 8));
                break;
        }
        // the veins: fine red threads over the surface, out of the broken face
        for (int k = 0; k < 3; k++)
        {
            var a = new Vector3(R() * 0.03f - 0.015f, 0.03f + R() * 0.01f, R() * 0.05f - 0.025f);
            Tube(r, new[] { a, a + new Vector3(R() * 0.02f - 0.01f, 0.004f, R() * 0.02f - 0.01f), a + new Vector3(R() * 0.03f - 0.015f, -0.006f, R() * 0.03f - 0.015f) }, _ => 0.0012f, vein, 6, 4);
        }
    }

    /// <summary>The post-exposure CT scanner: a squared-off gantry ring on its pedestal with a control strip and
    /// alignment lasers, the patient table's column. Returns the cradle (the sliding top) so the module can move it.
    /// The bore's axis is z; the table runs out along +z.</summary>
    public static Node3D Scanner065(Node3D r)
    {
        var shell = Solid(new Color(0.9f, 0.91f, 0.93f), 0.35f);
        var trim = Solid(new Color(0.35f, 0.55f, 0.7f), 0.5f);
        var dark = Solid(new Color(0.12f, 0.12f, 0.14f), 0.6f);
        // the gantry: a ring of square section (lathe), the bore lined dark, front and back trim rings
        var gantry = new Node3D { Position = new Vector3(0, 1.05f, -0.1f), RotationDegrees = new Vector3(90, 0, 0) };
        r.AddChild(gantry);
        Inst(Lathe(new[] { new Vector2(0.36f, -0.32f), new Vector2(0.86f, -0.32f), new Vector2(0.9f, -0.28f), new Vector2(0.9f, 0.28f), new Vector2(0.86f, 0.32f), new Vector2(0.36f, 0.32f), new Vector2(0.36f, -0.32f) }, 48), shell, gantry);
        Inst(Lathe(new[] { new Vector2(0.34f, -0.3f), new Vector2(0.34f, 0.3f) }, 48), dark, gantry);
        foreach (float y in new[] { -0.325f, 0.325f }) Torus(gantry, new Vector3(0, y, 0), 0.4f, 0.025f, trim);
        // the pedestal under it, a skirt
        RBox(r, new Vector3(0, 0.12f, -0.1f), new Vector3(1.5f, 0.24f, 0.72f), 0.04f, shell);
        Box(r, new Vector3(0, 0.012f, -0.1f), new Vector3(1.56f, 0.024f, 0.78f), dark);
        // the control strip on the front face (+z): buttons, a small display, the laser windows
        Box(r, new Vector3(0.55f, 1.55f, 0.226f), new Vector3(0.28f, 0.16f, 0.01f), dark, new Vector3(0, 0, -35));
        Box(r, new Vector3(0.55f, 1.57f, 0.232f), new Vector3(0.16f, 0.06f, 0.004f), Solid(new Color(0.2f, 0.6f, 0.9f), 0.3f, 0, 1.6f), new Vector3(0, 0, -35));
        for (int k = 0; k < 3; k++) Cyl(r, new Vector3(-0.55f - k * 0.06f, 1.5f + k * 0.04f, 0.229f), 0.015f, 0.01f, Solid(new Color(0.85f, 0.85f, 0.3f), 0.4f, 0, k == 0 ? 1.2f : 0), new Vector3(90, 0, 0), 12);
        foreach (int sx in new[] { -1, 1 }) Box(r, new Vector3(sx * 0.62f, 1.05f, 0.226f), new Vector3(0.04f, 0.04f, 0.01f), Solid(new Color(1f, 0.15f, 0.1f), 0.3f, 0, 2.5f));
        Box(r, new Vector3(0, 1.82f, 0.226f), new Vector3(0.04f, 0.04f, 0.01f), Solid(new Color(1f, 0.15f, 0.1f), 0.3f, 0, 2.5f));
        // the table: a column on a foot, the cradle with its mattress, head rest and straps on top
        RBox(r, new Vector3(0, 0.03f, 1.05f), new Vector3(0.6f, 0.06f, 1.0f), 0.02f, shell);
        RBox(r, new Vector3(0, 0.45f, 1.05f), new Vector3(0.42f, 0.8f, 0.7f), 0.05f, shell);
        Box(r, new Vector3(0, 0.6f, 1.402f), new Vector3(0.3f, 0.3f, 0.006f), trim);
        var cradle = new Node3D { Position = new Vector3(0, 0.88f, 0.7f) };
        r.AddChild(cradle);
        RBox(cradle, new Vector3(0, 0, 0), new Vector3(0.5f, 0.05f, 2.0f), 0.02f, shell);
        RBox(cradle, new Vector3(0, 0.055f, 0.05f), new Vector3(0.44f, 0.06f, 1.8f), 0.025f, Solid(new Color(0.25f, 0.4f, 0.55f), 0.8f));
        Box(cradle, new Vector3(0, 0.1f, -0.82f), new Vector3(0.26f, 0.06f, 0.24f), Solid(new Color(0.25f, 0.4f, 0.55f), 0.8f));
        foreach (float z in new[] { -0.2f, 0.45f }) Box(cradle, new Vector3(0, 0.088f, z), new Vector3(0.46f, 0.006f, 0.06f), Solid(new Color(0.2f, 0.2f, 0.22f), 0.8f));
        return cradle;
    }

    /// <summary>SCP-067: a pale green Pelikan fountain pen with a red stripe, oak shell, corked nib (14 cm).</summary>
    static void Pen067(Node3D r)
    {
        var green = Solid(new Color(0.62f, 0.78f, 0.6f), 0.35f);
        Tube(r, new[] { new Vector3(0, 0.007f, 0.07f), new Vector3(0, 0.007f, -0.04f) }, t => 0.0065f - t * 0.0008f, green, 8, 14, true);
        Tube(r, new[] { new Vector3(0, 0.007f, -0.04f), new Vector3(0, 0.007f, -0.058f) }, t => 0.0055f - t * 0.003f, Solid(new Color(0.5f, 0.34f, 0.2f), 0.7f), 6, 12, true);   // the oak grip
        Cyl(r, new Vector3(0, 0.007f, -0.064f), 0.0035f, 0.01f, Solid(new Color(0.62f, 0.48f, 0.33f), 1f), new Vector3(90, 0, 0), 10);   // the cork
        Box(r, new Vector3(0, 0.0135f, 0.01f), new Vector3(0.0012f, 0.0008f, 0.11f), Solid(new Color(0.75f, 0.1f, 0.1f), 0.5f));
        Box(r, new Vector3(0.0068f, 0.009f, 0.05f), new Vector3(0.0015f, 0.002f, 0.035f), Steel(new Color(0.8f, 0.78f, 0.6f)));   // the clip
    }

    /// <summary>A pad of blank lined paper (15 cm).</summary>
    static void Notepad067(Node3D r)
    {
        Box(r, new Vector3(0, 0.006f, 0), new Vector3(0.105f, 0.012f, 0.15f), Solid(new Color(0.93f, 0.92f, 0.86f), 0.95f));
        Box(r, new Vector3(0, 0.0125f, -0.07f), new Vector3(0.107f, 0.002f, 0.012f), Solid(new Color(0.6f, 0.12f, 0.1f), 0.8f));
        for (int i = 0; i < 9; i++) Box(r, new Vector3(0, 0.0122f, -0.05f + i * 0.012f), new Vector3(0.095f, 0.0003f, 0.0008f), Solid(new Color(0.55f, 0.65f, 0.85f), 0.9f));
    }

    /// <summary>SCP-068: a wire stick figure, one bent wire with joints where a person's would be (9.8 cm at scale 1).
    /// "Body" holds the limbs; scaled up for the 2 m giant.</summary>
    /// <summary>SCP-068 or one of its copies: a hand-bent wire man (s = scale: 1 is the 10 cm original). Two strands
    /// twisted round each other for the spine and limbs, coils wrapped at the joints, a looped head with twisted eyes,
    /// three-wire hands and hooked feet. Arms and legs are separate nodes (ArmL/ArmR/LegL/LegR, pivoting at the
    /// shoulder and hip) so they can swing as it walks. variant picks the metal it was made from (0 the original's
    /// pale wire, 1 locker steel, 2 copper, 3 rusted door steel).</summary>
    public static void Figure068(Node3D r, float s, int variant = 0)
    {
        var col = variant switch { 1 => new Color(0.6f, 0.62f, 0.66f), 2 => new Color(0.72f, 0.45f, 0.28f), 3 => new Color(0.5f, 0.36f, 0.27f), _ => new Color(0.78f, 0.74f, 0.66f) };
        var wire = Solid(col, 0.45f, 0.6f);
        var wire2 = Solid(col.Darkened(0.2f), 0.5f, 0.55f);
        float w = s <= 3 ? 0.0028f * s : 0.0014f * s;   // small ones read as chunky wire, or they vanish at a few metres
        System.Func<float, float> rad = _ => w;
        Vector3 S(float x, float y, float z = 0) => new Vector3(x, y, z) * s;
        // two strands twisted along a path
        void Twist(Node3D p, Vector3[] path, int turns)
        {
            Tube(p, path, rad, wire, 12, 6, true);
            var pts = new System.Collections.Generic.List<Vector3>();
            const int N = 24;
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N;
                float seg = t * (path.Length - 1); int k = Mathf.Min((int)seg, path.Length - 2); float f = seg - k;
                var a = path[k].Lerp(path[k + 1], f);
                var dir = (path[k + 1] - path[k]).Normalized();
                var side = dir.Cross(Vector3.Back); if (side.LengthSquared() < 1e-4f) side = Vector3.Right; side = side.Normalized();
                var up2 = dir.Cross(side).Normalized();
                float ang = t * turns * Mathf.Tau;
                pts.Add(a + (side * Mathf.Cos(ang) + up2 * Mathf.Sin(ang)) * w * 1.6f);
            }
            Tube(p, pts, _ => w * 0.7f, wire2, N * 2, 5, true);
        }
        void Coil(Node3D p, Vector3 at, Vector3 rot) { for (int k = 0; k < 3; k++) Torus(p, at + rot.Normalized() * (k - 1) * w * 1.8f, w * 2.2f, w * 0.6f, wire2, null); }
        // spine, hips, shoulders
        Twist(r, new[] { S(0, 0.044f), S(0, 0.06f), S(0, 0.074f) }, 3);
        Tube(r, new[] { S(-0.008f, 0.045f), S(0.008f, 0.045f) }, rad, wire, 4, 6);
        Tube(r, new[] { S(-0.012f, 0.071f), S(0.012f, 0.071f) }, rad, wire, 4, 6);
        Coil(r, S(0, 0.06f), Vector3.Up);
        // the head: a loop on a twisted neck, two twisted eyes, a crossing wire for a mouth
        Twist(r, new[] { S(0, 0.074f), S(0, 0.079f) }, 1);
        Torus(r, S(0, 0.087f), 0.008f * s, w, wire, new Vector3(90, 0, 0));
        foreach (int sx in new[] { -1, 1 }) Torus(r, S(sx * 0.003f, 0.089f, -0.0005f), 0.0016f * s, w * 0.6f, wire2, new Vector3(90, 0, 0));
        Tube(r, new[] { S(-0.003f, 0.083f, -0.0005f), S(0, 0.0825f, -0.0008f), S(0.003f, 0.083f, -0.0005f) }, _ => w * 0.6f, wire2, 6, 5);
        // arms from the shoulders, elbows bent, three-wire hands
        foreach (int sx in new[] { -1, 1 })
        {
            var arm = new Node3D { Name = sx < 0 ? "ArmL" : "ArmR", Position = S(sx * 0.012f, 0.071f) };
            r.AddChild(arm);
            Twist(arm, new[] { Vector3.Zero, S(sx * 0.008f, -0.009f), S(sx * 0.012f, -0.02f) }, 2);
            Coil(arm, S(sx * 0.008f, -0.009f), new Vector3(sx, -1, 0));
            for (int f = -1; f <= 1; f++) Tube(arm, new[] { S(sx * 0.012f, -0.02f), S(sx * (0.013f + f * 0.002f), -0.025f, f * 0.0015f) }, _ => w * 0.75f, wire, 3, 5);
        }
        // legs from the hips, knees, hooked feet pointing forward
        foreach (int sx in new[] { -1, 1 })
        {
            var leg = new Node3D { Name = sx < 0 ? "LegL" : "LegR", Position = S(sx * 0.008f, 0.045f) };
            r.AddChild(leg);
            Twist(leg, new[] { Vector3.Zero, S(sx * 0.004f, -0.022f, -0.001f), S(sx * 0.006f, -0.044f) }, 3);
            Coil(leg, S(sx * 0.004f, -0.022f, -0.001f), Vector3.Up);
            Tube(leg, new[] { S(sx * 0.006f, -0.044f), S(sx * 0.006f, -0.045f, -0.006f), S(sx * 0.006f, -0.043f, -0.008f) }, rad, wire, 5, 5);
        }
    }

    /// <summary>The merged SCP-068 (user 2026-12-15 "model the merged instance more"): a hunched 2.2 m colossus of
    /// braided cable in every metal it has eaten - locker steel, copper, rusted door steel, its own pale wire - knotted
    /// at the joints, with a cage of hoops for ribs, a wire-cage head with coiled eyes and a hanging jaw, long arms to
    /// its knees ending in hooked fingers, splayed hooked feet, little copies of itself still caught in its body and
    /// loose wire ends sticking out everywhere. Rigged for a shambling walk: Torso (at the hips), Head, ArmL/ArmR (at
    /// the shoulders) with ForeL/ForeR (elbows), LegL/LegR (hips) with ShinL/ShinR (knees). Origin on the floor,
    /// facing -z.</summary>
    /// <summary>The little copies caught in the giant keep their limbs but not their names (the giant's own ArmL etc.
    /// must be the only ones a search finds).</summary>
    static void Unname(Node3D c) { foreach (var n in c.FindChildren("*", "Node3D", true, false)) if (n.Name.ToString() is "ArmL" or "ArmR" or "LegL" or "LegR") n.Name = "c" + n.Name; }

    public static void Giant068(Node3D r)
    {
        var rng = new System.Random(68);
        float R() => (float)rng.NextDouble();
        Color[] cols = { new(0.6f, 0.62f, 0.66f), new(0.72f, 0.45f, 0.28f), new(0.5f, 0.36f, 0.27f), new(0.78f, 0.74f, 0.66f), new(0.42f, 0.43f, 0.45f) };
        var mats = System.Array.ConvertAll(cols, c => Solid(c, 0.5f, 0.6f));
        StandardMaterial3D M() => mats[rng.Next(mats.Length)];
        // a bundle of strands spiralling round a path
        void Bundle(Node3D p, Vector3[] path, float rad, int strands, float turns)
        {
            const int N = 20;
            var centre = new Vector3[N + 1]; var dirs = new Vector3[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N, seg = t * (path.Length - 1); int k = Mathf.Min((int)seg, path.Length - 2); float f = seg - k;
                centre[i] = path[k].Lerp(path[k + 1], f); dirs[i] = (path[k + 1] - path[k]).Normalized();
            }
            for (int sIdx = 0; sIdx < strands; sIdx++)
            {
                var pts = new System.Collections.Generic.List<Vector3>();
                float a0 = sIdx * Mathf.Tau / strands + R() * 0.4f, rr = rad * (0.45f + R() * 0.35f);
                for (int i = 0; i <= N; i++)
                {
                    var d = dirs[i]; var side = d.Cross(Vector3.Back); if (side.LengthSquared() < 1e-4f) side = Vector3.Right; side = side.Normalized();
                    var up2 = d.Cross(side).Normalized();
                    float ang = a0 + i / (float)N * turns * Mathf.Tau;
                    pts.Add(centre[i] + (side * Mathf.Cos(ang) + up2 * Mathf.Sin(ang)) * rr);
                }
                float sr = rad * (0.28f + R() * 0.14f);
                Tube(p, pts.ToArray(), _ => sr, M(), N * 2, 5, true);
            }
        }
        // a knot at a joint: a few tangled loops
        void Knot(Node3D p, Vector3 at, float size)
        {
            for (int k = 0; k < 4; k++) Torus(p, at + new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * size * 0.4f, size * (0.55f + R() * 0.3f), size * 0.16f, M(), new Vector3(R() * 180, R() * 180, R() * 180));
        }
        // loose wire ends: a short curl sticking out
        void Loose(Node3D p, Vector3 at, Vector3 outward, int n)
        {
            for (int k = 0; k < n; k++)
            {
                var o = (outward + new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * 1.2f).Normalized();
                var side = o.Cross(Vector3.Up).Normalized(); if (side.LengthSquared() < 0.1f) side = Vector3.Right;
                float L = 0.06f + R() * 0.12f;
                var a = at + new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f) * 0.08f;
                Tube(p, new[] { a, a + o * L * 0.6f, a + o * L + side * L * 0.3f, a + o * L * 0.8f + side * L * 0.45f }, _ => 0.004f, M(), 8, 4, true);
            }
        }
        // ---- legs (from the root: hips at y 1.0), knees, splayed hooked feet
        foreach (int sx in new[] { -1, 1 })
        {
            var leg = new Node3D { Name = sx < 0 ? "LegL" : "LegR", Position = new Vector3(sx * 0.14f, 1.0f, 0) };
            r.AddChild(leg);
            Bundle(leg, new[] { Vector3.Zero, new Vector3(sx * 0.03f, -0.25f, -0.04f), new Vector3(sx * 0.02f, -0.48f, -0.02f) }, 0.075f, 7, 1.2f);
            Knot(leg, new Vector3(sx * 0.02f, -0.48f, -0.02f), 0.07f);
            var shin = new Node3D { Name = sx < 0 ? "ShinL" : "ShinR", Position = new Vector3(sx * 0.02f, -0.48f, -0.02f) };
            leg.AddChild(shin);
            Bundle(shin, new[] { Vector3.Zero, new Vector3(0, -0.24f, 0.03f), new Vector3(0, -0.47f, 0.03f) }, 0.06f, 6, 1.0f);
            Knot(shin, new Vector3(0, -0.47f, 0.03f), 0.05f);
            for (int t = -1; t <= 1; t++)
            {
                var b = new Vector3(0, -0.48f, 0.03f);
                Tube(shin, new[] { b, b + new Vector3(t * 0.06f, -0.01f, -0.1f), b + new Vector3(t * 0.09f, -0.015f, -0.2f), b + new Vector3(t * 0.1f, 0.01f, -0.24f) }, x => 0.016f * (1 - x * 0.6f), M(), 10, 6, true);
            }
            Tube(shin, new[] { new Vector3(0, -0.47f, 0.03f), new Vector3(0, -0.49f, 0.1f), new Vector3(0, -0.47f, 0.13f) }, _ => 0.013f, M(), 6, 5, true);   // the heel spur
            Loose(leg, new Vector3(sx * 0.03f, -0.25f, -0.04f), new Vector3(sx, 0, 0), 3);
            Loose(shin, new Vector3(0, -0.24f, 0.03f), new Vector3(sx, 0, 0.3f), 2);
        }
        // ---- the torso, hunched forward from the hips
        var torso = new Node3D { Name = "Torso", Position = new Vector3(0, 1.0f, 0) };
        r.AddChild(torso);
        Bundle(torso, new[] { new Vector3(-0.17f, 0, 0), new Vector3(0.17f, 0, 0) }, 0.07f, 6, 1.5f);   // the pelvis bar
        Knot(torso, Vector3.Zero, 0.09f);
        var spineTop = new Vector3(0, 0.66f, -0.16f);
        Bundle(torso, new[] { Vector3.Zero, new Vector3(0, 0.25f, 0.04f), new Vector3(0, 0.48f, -0.04f), spineTop }, 0.08f, 8, 2.0f);
        // ribs: hoops of bundled wire round the chest, bellied out at the front
        for (int k = 0; k < 5; k++)
        {
            float y = 0.24f + k * 0.085f, w = 0.2f + Mathf.Sin(k / 4f * Mathf.Pi) * 0.06f, dz = -0.02f - k * 0.03f;
            var hoop = new System.Collections.Generic.List<Vector3>();
            for (int q = 0; q <= 16; q++) { float a = q / 16f * Mathf.Tau; hoop.Add(new Vector3(Mathf.Sin(a) * w, y + Mathf.Cos(a * 2) * 0.012f, dz - Mathf.Cos(a) * w * 0.75f)); }
            Tube(torso, hoop.ToArray(), _ => 0.011f + R() * 0.005f, M(), 32, 5, true);
        }
        // the shoulder yoke
        var shL = new Vector3(-0.3f, 0.6f, -0.12f); var shR = new Vector3(0.3f, 0.6f, -0.12f);
        Bundle(torso, new[] { shL, new Vector3(0, 0.64f, -0.16f), shR }, 0.065f, 6, 1.5f);
        Knot(torso, shL, 0.08f); Knot(torso, shR, 0.08f);
        // little copies still caught in it: tangled in the ribs, the yoke and the hips
        for (int k = 0; k < 9; k++)
        {
            var c = new Node3D { Position = new Vector3((R() - 0.5f) * 0.38f, 0.1f + R() * 0.55f, -0.02f - R() * 0.22f), RotationDegrees = new Vector3(R() * 360, R() * 360, R() * 360) };
            torso.AddChild(c);
            Figure068(c, 2.0f, rng.Next(4));
            Unname(c);
        }
        Loose(torso, new Vector3(0, 0.4f, -0.2f), Vector3.Forward, 6);
        Loose(torso, new Vector3(0, 0.45f, 0.1f), Vector3.Back, 5);
        Loose(torso, shL, Vector3.Up, 3); Loose(torso, shR, Vector3.Up, 3);
        // ---- the head on a short neck, thrust forward: a cage of hoops, coiled eyes, a hanging jaw of wires
        var head = new Node3D { Name = "Head", Position = spineTop };
        torso.AddChild(head);
        Bundle(head, new[] { Vector3.Zero, new Vector3(0, 0.07f, -0.06f), new Vector3(0, 0.12f, -0.09f) }, 0.04f, 5, 1.2f);
        var hc = new Vector3(0, 0.2f, -0.12f);
        for (int k = 0; k < 5; k++) Torus(head, hc, 0.11f + k * 0.003f, 0.008f, M(), new Vector3(90 + k * 12, k * 36, 0));
        Torus(head, hc, 0.11f, 0.009f, M(), new Vector3(0, 0, 0));
        foreach (int sx in new[] { -1, 1 })
            for (int k = 0; k < 3; k++) Torus(head, hc + new Vector3(sx * 0.045f, 0.02f, -0.1f - k * 0.006f), 0.022f - k * 0.005f, 0.004f, mats[4], new Vector3(90, 0, 0));
        for (int k = 0; k < 6; k++)
        {
            float x = -0.06f + k * 0.024f;
            Tube(head, new[] { hc + new Vector3(x, -0.06f, -0.08f), hc + new Vector3(x * 1.1f, -0.13f, -0.1f), hc + new Vector3(x * 0.9f, -0.18f - R() * 0.05f, -0.08f) }, _ => 0.004f, M(), 6, 4, true);
        }
        Loose(head, hc + new Vector3(0, 0.1f, 0), Vector3.Up, 5);
        // ---- long arms from the shoulders, elbows, hooked fingers down by the knees
        foreach (int sx in new[] { -1, 1 })
        {
            var arm = new Node3D { Name = sx < 0 ? "ArmL" : "ArmR", Position = sx < 0 ? shL : shR };
            torso.AddChild(arm);
            Bundle(arm, new[] { Vector3.Zero, new Vector3(sx * 0.06f, -0.2f, 0), new Vector3(sx * 0.07f, -0.42f, 0.02f) }, 0.06f, 6, 1.4f);
            var el = new Vector3(sx * 0.07f, -0.42f, 0.02f);
            Knot(arm, el, 0.06f);
            var fore = new Node3D { Name = sx < 0 ? "ForeL" : "ForeR", Position = el };
            arm.AddChild(fore);
            Bundle(fore, new[] { Vector3.Zero, new Vector3(0, -0.22f, -0.04f), new Vector3(0, -0.42f, -0.06f) }, 0.05f, 5, 1.2f);
            var wr = new Vector3(0, -0.42f, -0.06f);
            Knot(fore, wr, 0.045f);
            for (int f = 0; f < 4; f++)
            {
                float a = (f - 1.5f) * 0.35f;
                var d = new Vector3(Mathf.Sin(a) * 0.5f * sx, -1, Mathf.Cos(a) * -0.3f).Normalized();
                float L = 0.16f + R() * 0.06f;
                Tube(fore, new[] { wr, wr + d * L * 0.5f, wr + d * L, wr + d * L + new Vector3(0, 0.03f, 0.04f) }, x => 0.011f * (1 - x * 0.6f), M(), 10, 5, true);
            }
            Loose(arm, new Vector3(sx * 0.06f, -0.2f, 0), new Vector3(sx, 0, 0), 3);
            Loose(fore, new Vector3(0, -0.22f, -0.04f), new Vector3(sx, 0, -0.3f), 2);
            if (sx > 0) { var c = new Node3D { Position = new Vector3(0.03f, -0.15f, -0.05f), RotationDegrees = new Vector3(40, 20, 70) }; fore.AddChild(c); Figure068(c, 2.0f, 2); Unname(c); }
        }
    }

    /// <summary>The PTFE-and-rubber box SCP-068 is kept in (20 cm).</summary>
    static void Box068(Node3D r)
    {
        Box(r, new Vector3(0, 0.05f, 0), new Vector3(0.2f, 0.1f, 0.14f), Solid(new Color(0.94f, 0.94f, 0.92f), 0.4f));
        Box(r, new Vector3(0, 0.104f, 0), new Vector3(0.208f, 0.012f, 0.148f), Solid(new Color(0.08f, 0.08f, 0.08f), 0.9f));
    }

    /// <summary>The PTFE box's key: a small white-coated key on a paper tag (6 cm).</summary>
    static void Key068(Node3D r)
    {
        var ptfe = Solid(new Color(0.92f, 0.92f, 0.9f), 0.4f);
        Torus(r, new Vector3(0, 0.003f, 0.02f), 0.009f, 0.003f, ptfe, null);
        Box(r, new Vector3(0, 0.003f, -0.008f), new Vector3(0.005f, 0.004f, 0.03f), ptfe);
        Box(r, new Vector3(0.004f, 0.003f, -0.018f), new Vector3(0.005f, 0.004f, 0.004f), ptfe);
        Box(r, new Vector3(0.004f, 0.003f, -0.01f), new Vector3(0.004f, 0.004f, 0.003f), ptfe);
        Box(r, new Vector3(0.012f, 0.001f, 0.045f), new Vector3(0.022f, 0.001f, 0.035f), Solid(new Color(0.9f, 0.82f, 0.6f), 0.95f), new Vector3(0, 20, 0));
    }

    /// <summary>A sticky-foam gun: a squat foam canister on a pistol grip with a wide nozzle (40 cm).</summary>
    static void Foam070(Node3D r)
    {
        var yellow = Solid(new Color(0.85f, 0.72f, 0.15f), 0.6f);
        var black = Solid(new Color(0.08f, 0.08f, 0.08f), 0.7f);
        Cyl(r, new Vector3(0, 0.075f, 0.04f), 0.055f, 0.2f, yellow, new Vector3(90, 0, 0), 18);
        Cyl(r, new Vector3(0, 0.075f, -0.09f), 0.03f, 0.08f, black, new Vector3(90, 0, 0), 14, 0.045f);
        Box(r, new Vector3(0, 0.02f, 0.06f), new Vector3(0.03f, 0.09f, 0.035f), black, new Vector3(-15, 0, 0));
        Box(r, new Vector3(0, 0.135f, 0.05f), new Vector3(0.025f, 0.02f, 0.12f), black);
    }

    /// <summary>A canteen tray of food: a plate of meat, bread, an apple and a carton (40 cm).</summary>
    static void Tray070(Node3D r)
    {
        Box(r, new Vector3(0, 0.008f, 0), new Vector3(0.3f, 0.016f, 0.4f), Solid(new Color(0.55f, 0.6f, 0.65f), 0.5f));
        Cyl(r, new Vector3(-0.05f, 0.02f, 0.05f), 0.1f, 0.01f, Solid(new Color(0.95f, 0.95f, 0.93f), 0.3f), null, 24);
        Ball(r, new Vector3(-0.05f, 0.032f, 0.05f), 0.06f, Solid(new Color(0.45f, 0.22f, 0.12f), 0.7f), new Vector3(1.2f, 0.35f, 0.9f));
        Box(r, new Vector3(0.08f, 0.04f, -0.1f), new Vector3(0.06f, 0.05f, 0.06f), Solid(new Color(0.92f, 0.9f, 0.85f), 0.8f));
        Ball(r, new Vector3(0.08f, 0.045f, 0.1f), 0.035f, Solid(new Color(0.7f, 0.12f, 0.1f), 0.4f));
        Box(r, new Vector3(-0.08f, 0.035f, -0.12f), new Vector3(0.12f, 0.04f, 0.07f), Solid(new Color(0.78f, 0.6f, 0.38f), 0.9f));
    }

    /// <summary>SCP-070's wings: two articulated lengths of flat iron bars with rotating rivets, 22 chains hanging from each
    /// with barbed arrowheads ("WingL"/"WingR", rooted at the shoulder blades, spreading outward along ±x). ~2.2 m each.</summary>
    /// <summary>SCP-070's wings: scrap-iron frames bolted through a plate on his back. Each wing has a jointed arm of
    /// rusted pipe (shoulder, elbow, wrist, welded collars), flat-bar primaries fanning from the wrist and secondaries
    /// from the elbow, riveted; barbed wire strung between the strut ends; chains and hooks hanging from them.</summary>
    static void Wings070(Node3D r)
    {
        var rust = Tex("rust.png", 1.2f, 0.85f, 0.3f, new Color(0.75f, 0.5f, 0.36f));
        var iron = Tex("grime.png", 1.5f, 0.85f, 0.2f, new Color(0.55f, 0.34f, 0.2f));
        var dark = Solid(new Color(0.16f, 0.14f, 0.13f), 0.55f, 0.7f);
        var chainM = Solid(new Color(0.32f, 0.28f, 0.25f), 0.6f, 0.7f);
        var wire = Solid(new Color(0.42f, 0.4f, 0.38f), 0.5f, 0.8f);
        var blood = Solid(new Color(0.28f, 0.04f, 0.03f), 0.4f);
        // the back plate, bolted through, raw and bloody round its edges
        Box(r, new Vector3(0, -0.12f, -0.02f), new Vector3(0.36f, 0.42f, 0.025f), rust);
        for (int k = 0; k < 6; k++) Cyl(r, new Vector3((k % 2 == 0 ? -1 : 1) * 0.14f, -0.3f + (k / 2) * 0.18f, -0.04f), 0.014f, 0.02f, dark, new Vector3(90, 0, 0), 6);
        Ball(r, new Vector3(0, -0.12f, 0.004f), 0.26f, blood, new Vector3(0.85f, 1f, 0.08f));
        foreach (int s in new[] { -1, 1 })
        {
            var w = new Node3D { Name = s < 0 ? "WingL" : "WingR" };
            r.AddChild(w);
            float zs = s > 0 ? 0.016f : 0;   // the two wings never share a plane
            var sh = new Vector3(s * 0.14f, 0, zs); var el = new Vector3(s * 0.75f, 0.42f, 0.06f + zs); var wr = new Vector3(s * 1.4f, 0.6f, 0.09f + zs);
            // the arm: rusted pipe, welded collars at the joints
            Tube(w, new[] { sh, (sh + el) / 2 + new Vector3(0, 0.04f, 0), el }, t => 0.035f - t * 0.006f, rust, 10, 10);
            Tube(w, new[] { el, (el + wr) / 2 + new Vector3(0, 0.03f, 0), wr }, t => 0.028f - t * 0.006f, rust, 10, 10);
            foreach (var j in new[] { sh, el, wr }) { Ball(w, j, 0.045f, iron); Cyl(w, j + new Vector3(0, 0, -0.045f), 0.02f, 0.012f, dark, new Vector3(90, 0, 0), 6); }
            // primaries from the wrist, secondaries from the elbow: flat bars, riveted
            var tips = new System.Collections.Generic.List<Vector3>();
            void Strut(Vector3 from, float angDeg, float len, float width, int idx)
            {
                float a = Mathf.DegToRad(angDeg);
                var dir = new Vector3(s * Mathf.Cos(a), -Mathf.Sin(a), 0);
                var to = from + dir * len + new Vector3(0, 0, 0.012f * idx);
                var bar = Box(w, (from + to) / 2 + new Vector3(0, 0, 0.01f + (idx % 3) * 0.006f), new Vector3(len, width, 0.01f), idx % 2 == 0 ? iron : rust);
                bar.Rotation = new Vector3(0, 0, Mathf.Atan2(dir.Y, dir.X));
                for (int k = 1; k < 4; k++) Cyl(w, from.Lerp(to, k / 4f) + new Vector3(0, 0, 0.02f + (idx % 3) * 0.006f), 0.008f, 0.008f, dark, new Vector3(90, 0, 0), 6);
                Box(w, to + new Vector3(0, 0, 0.012f + (idx % 3) * 0.006f), new Vector3(0.05f, 0.03f, 0.008f), dark, new Vector3(0, 0, Mathf.RadToDeg(Mathf.Atan2(dir.Y, dir.X)) + 30));   // a jagged end
                tips.Add(to);
            }
            for (int k = 0; k < 5; k++) Strut(wr, -12 + k * 20, 1.15f - k * 0.1f, 0.05f, k);
            for (int k = 0; k < 3; k++) Strut(el + new Vector3(s * 0.1f, 0.02f, 0), 55 + k * 14, 0.85f - k * 0.12f, 0.045f, k + 5);
            // barbed wire strung across the strut ends, sagging
            for (int k = 0; k < tips.Count - 1; k++)
            {
                var a = tips[k]; var b = tips[k + 1]; var mid = (a + b) / 2 + new Vector3(0, -0.08f, 0.02f);
                Tube(w, new[] { a, mid, b }, _ => 0.003f, wire, 8, 4);
                for (int q = 1; q < 6; q++)
                {
                    float t = q / 6f; var p0 = a.Lerp(mid, Mathf.Min(1, t * 2)).Lerp(mid.Lerp(b, Mathf.Max(0, t * 2 - 1)), t);
                    Box(w, p0, new Vector3(0.025f, 0.003f, 0.003f), wire, new Vector3(0, q * 37, 45));
                }
            }
            // chains and hooks hanging from the arm and the strut ends
            for (int k = 0; k < tips.Count + 4; k++)
            {
                Vector3 top = k < tips.Count ? tips[k] : sh.Lerp(wr, (k - tips.Count + 0.5f) / 4f);
                float len = 0.3f + ((k * 7) % 5) * 0.12f;
                Tube(w, new[] { top, top + new Vector3(s * 0.02f, -len * 0.5f, 0.02f), top + new Vector3(0, -len, 0) }, _ => 0.007f, chainM, 6, 5);
                for (int q = 0; q < 3; q++) Torus(w, top + new Vector3(0, -len * (0.25f + q * 0.25f), 0.01f), 0.018f, 0.005f, chainM, new Vector3(0, q % 2 == 0 ? 0 : 90, 90));
                if (k % 3 == 0) Tube(w, new[] { top + new Vector3(0, -len, 0), top + new Vector3(0, -len - 0.06f, 0), top + new Vector3(s * 0.04f, -len - 0.08f, 0), top + new Vector3(s * 0.05f, -len - 0.04f, 0) }, _ => 0.006f, dark, 8, 5);   // a hook
                else Cyl(w, top + new Vector3(0, -len - 0.03f, 0), 0.018f, 0.06f, dark, null, 4, 0.001f);
            }
        }
    }

    /// <summary>SCP-066's cupcake: a pleated paper case, a domed sponge, a swirl of blue icing and sprinkles (7 cm).</summary>
    static void Cupcake066(Node3D r)
    {
        Cyl(r, new Vector3(0, 0.022f, 0), 0.028f, 0.044f, Solid(new Color(0.95f, 0.75f, 0.8f), 0.9f), null, 20, 0.022f);
        Ball(r, new Vector3(0, 0.046f, 0), 0.031f, Solid(new Color(0.8f, 0.6f, 0.38f), 0.9f), new Vector3(1, 0.55f, 1));
        Torus(r, new Vector3(0, 0.058f, 0), 0.019f, 0.011f, Solid(new Color(0.45f, 0.65f, 0.95f), 0.5f), null);
        Ball(r, new Vector3(0, 0.07f, 0), 0.013f, Solid(new Color(0.45f, 0.65f, 0.95f), 0.5f));
        for (int i = 0; i < 7; i++) Box(r, new Vector3(Mathf.Cos(i) * 0.015f, 0.071f + (i % 2) * 0.003f, Mathf.Sin(i) * 0.015f), new Vector3(0.006f, 0.002f, 0.002f), Solid(i % 2 == 0 ? new Color(1, 0.3f, 0.3f) : new Color(1, 0.9f, 0.2f), 0.6f), new Vector3(0, i * 50, 0));
    }

    /// <summary>SCP-061's treadmill: deck, belt, side rails and a control post with a red readout (2 m long, facing -z).</summary>
    static void Treadmill061(Node3D r)
    {
        var steel = Steel(new Color(0.55f, 0.56f, 0.58f));
        Box(r, new Vector3(0, 0.1f, 0), new Vector3(0.9f, 0.2f, 2.0f), Solid(new Color(0.2f, 0.2f, 0.22f), 0.6f));
        Box(r, new Vector3(0, 0.215f, 0), new Vector3(0.62f, 0.03f, 1.86f), Solid(new Color(0.11f, 0.11f, 0.11f), 0.95f));
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * 0.42f, 0.62f, -0.55f), new Vector3(0.04f, 0.84f, 0.04f), steel);
            Box(r, new Vector3(s * 0.42f, 1.04f, -0.2f), new Vector3(0.04f, 0.04f, 0.74f), steel);
        }
        Box(r, new Vector3(0, 1.22f, -0.6f), new Vector3(0.7f, 0.3f, 0.12f), Solid(new Color(0.07f, 0.07f, 0.08f), 0.85f));
    }
}
