using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-031 .. SCP-040's annex modules (metres, y up; items lie along z).</summary>
public static class AnnexModels6
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "flame031": Flame031(r); return true;
            case "sheet033": Sheet033(r); return true;
            case "knife034": Knife034(r); return true;
            case "case034": Case034(r); return true;
            case "pet040c": Pet040c(r); return true;
        }
        return AnnexModels7.Make(name, r);
    }

    static StandardMaterial3D Steel(Color c) => Solid(c, 0.45f, 0.7f);

    /// <summary>A flame projector: a squat fuel tank on a carry strap, a hose and a wand with a pilot nozzle.</summary>
    static void Flame031(Node3D r)
    {
        var red = Solid(new Color(0.55f, 0.1f, 0.08f), 0.6f, 0.3f);
        var dark = Solid(new Color(0.12f, 0.12f, 0.13f), 0.7f);
        var steel = Steel(new Color(0.6f, 0.62f, 0.64f));
        Cyl(r, new Vector3(-0.06f, 0.07f, 0.02f), 0.07f, 0.26f, red, new Vector3(90, 0, 0), 18);
        Ball(r, new Vector3(-0.06f, 0.07f, 0.15f), 0.07f, red, new Vector3(1, 1, 0.35f));
        Ball(r, new Vector3(-0.06f, 0.07f, -0.11f), 0.07f, red, new Vector3(1, 1, 0.35f));
        Cyl(r, new Vector3(-0.06f, 0.07f, -0.14f), 0.018f, 0.04f, steel, new Vector3(90, 0, 0), 10); // valve
        Box(r, new Vector3(-0.06f, 0.145f, 0.02f), new Vector3(0.03f, 0.008f, 0.22f), dark);       // strap
        // the wand, beside the tank
        Cyl(r, new Vector3(0.07f, 0.03f, 0.0f), 0.012f, 0.36f, steel, new Vector3(90, 0, 0), 10);
        Box(r, new Vector3(0.07f, 0.0f, 0.06f), new Vector3(0.022f, 0.06f, 0.035f), dark);           // grip
        Cyl(r, new Vector3(0.07f, 0.03f, -0.19f), 0.02f, 0.04f, dark, new Vector3(90, 0, 0), 12);    // nozzle
        Cyl(r, new Vector3(0.07f, 0.045f, -0.17f), 0.004f, 0.05f, steel, new Vector3(90, 0, 0), 6);  // pilot tube
        Torus(r, new Vector3(0.005f, 0.04f, 0.18f), 0.06f, 0.008f, dark, new Vector3(0, 0, 90));      // hose loop
    }

    /// <summary>SCP-033's sheet: an A4 page covered in a symbol that is not a number.</summary>
    static void Sheet033(Node3D r)
    {
        Box(r, new Vector3(0, 0.001f, 0), new Vector3(0.21f, 0.0015f, 0.297f), Tex("sheet033.png", 1f, 0.95f));
    }

    /// <summary>SCP-034: a black obsidian blade knapped to a point, bound to a wooden haft.</summary>
    static void Knife034(Node3D r)
    {
        var obs = Solid(new Color(0.04f, 0.04f, 0.05f), 0.2f, 0.1f);
        // the blade: a flattened diamond tapering to the tip
        var blade = new ArrayMesh();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 tip = new(0, 0.01f, -0.16f), b0 = new(-0.022f, 0.01f, -0.01f), b1 = new(0.022f, 0.01f, -0.01f),
            top = new(0, 0.017f, -0.04f), bot = new(0, 0.003f, -0.04f), base0 = new(0, 0.01f, 0.0f);
        void Tri(Vector3 a, Vector3 b, Vector3 c) { st.AddVertex(a); st.AddVertex(b); st.AddVertex(c); }
        Tri(tip, b1, top); Tri(tip, top, b0); Tri(tip, b0, bot); Tri(tip, bot, b1);
        Tri(base0, top, b1); Tri(base0, b0, top); Tri(base0, bot, b0); Tri(base0, b1, bot);
        st.GenerateNormals();
        st.Commit(blade);
        Inst(blade, obs, r);
        var wood = Solid(new Color(0.35f, 0.22f, 0.12f), 0.85f);
        Cyl(r, new Vector3(0, 0.01f, 0.05f), 0.011f, 0.11f, wood, new Vector3(90, 0, 0), 10);
        var cord = Solid(new Color(0.5f, 0.42f, 0.3f), 0.95f);
        for (int i = 0; i < 4; i++) Torus(r, new Vector3(0, 0.01f, 0.004f + i * 0.007f), 0.012f, 0.0025f, cord, new Vector3(90, 0, 0));
    }

    /// <summary>SCP-034's case: a steel display case with a glass lid on a plinth (top at 1.0 m).</summary>
    static void Case034(Node3D r)
    {
        var steel = Steel(new Color(0.5f, 0.52f, 0.55f));
        Box(r, new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.9f, 0.45f), steel);
        Box(r, new Vector3(0, 0.92f, 0), new Vector3(0.64f, 0.04f, 0.49f), Solid(new Color(0.15f, 0.15f, 0.16f), 0.6f));
        Box(r, new Vector3(0, 0.945f, 0), new Vector3(0.5f, 0.01f, 0.35f), Solid(new Color(0.3f, 0.05f, 0.06f), 0.95f)); // velvet
        // the glass hood is the module's own (it lifts away on its hinge: Scp034.OpenCase)
        Box(r, new Vector3(0.24f, 0.5f, -0.231f), new Vector3(0.08f, 0.12f, 0.012f), Solid(new Color(0.1f, 0.1f, 0.1f), 0.5f)); // lock
    }

    /// <summary>SCP-040-1c: a palm-sized round bird with no wings, a fan of soft frills and a little song-sac at its throat.</summary>
    /// <summary>SCP-040-1c "Pip": a round, downy chick-like thing the size of a fist - a soft body and a big head in one,
    /// a stubby two-part beak, glossy black eyes with a glint, a pink throat sac it sings with, a fan of frilly crest
    /// feathers, little wing stubs and two pairs of tiny feet tucked under (user 2026-12-12: "model the entities more").</summary>
    static void Pet040c(Node3D r)
    {
        var down = Solid(new Color(0.93f, 0.82f, 0.42f), 1f);
        var downDark = Solid(new Color(0.82f, 0.66f, 0.3f), 1f);
        var frill = Solid(new Color(0.85f, 0.45f, 0.55f), 1f);
        var sac = Solid(new Color(0.9f, 0.55f, 0.6f), 0.55f);
        var beak = Solid(new Color(0.9f, 0.55f, 0.15f), 0.5f);
        var eye = Solid(new Color(0.03f, 0.03f, 0.03f), 0.1f);
        var shine = Solid(new Color(0.95f, 0.95f, 0.95f), 0.3f);
        // body and head, one soft shape: a pear tipped forward
        Tube(r, new[] { new Vector3(0, 0.035f, 0.03f), new Vector3(0, 0.045f, 0.005f), new Vector3(0, 0.06f, -0.02f), new Vector3(0, 0.068f, -0.035f) },
            t => 0.036f - 0.008f * t + 0.004f * Mathf.Sin(t * Mathf.Pi), down, 16, 16);
        Ball(r, new Vector3(0, 0.035f, 0.03f), 0.034f, down, new Vector3(1, 0.95f, 1));
        // fluffy tufts
        var rng = new System.Random(4011);
        for (int k = 0; k < 10; k++)
        {
            float a = (float)rng.NextDouble() * Mathf.Tau;
            Ball(r, new Vector3(Mathf.Cos(a) * 0.03f, 0.04f + (float)rng.NextDouble() * 0.03f, 0.01f + Mathf.Sin(a) * 0.025f), 0.011f, k % 3 == 0 ? downDark : down, new Vector3(1, 0.7f, 1));
        }
        // the face
        Ball(r, new Vector3(0, 0.066f, -0.066f), 0.0075f, beak, new Vector3(1.2f, 0.55f, 1.5f));   // upper beak
        Ball(r, new Vector3(0, 0.06f, -0.062f), 0.006f, beak, new Vector3(1.1f, 0.45f, 1.3f));     // lower beak
        for (int i = -1; i <= 1; i += 2)
        {
            Ball(r, new Vector3(i * 0.022f, 0.074f, -0.053f), 0.0075f, eye);
            Ball(r, new Vector3(i * 0.021f, 0.077f, -0.059f), 0.002f, shine);
        }
        Ball(r, new Vector3(0, 0.043f, -0.05f), 0.019f, sac, new Vector3(1.15f, 0.9f, 0.75f));       // the song sac
        // crest: a fan of frilly feathers over the crown
        for (int i = 0; i < 5; i++)
        {
            float a = (i - 2) * 18;
            var n = new Node3D { Position = new Vector3((i - 2) * 0.007f, 0.098f, -0.03f), RotationDegrees = new Vector3(-20, 0, a) };
            r.AddChild(n);
            Ball(n, new Vector3(0, 0.013f, 0), 0.013f, frill, new Vector3(0.35f, 1.1f, 0.4f));
        }
        // wing stubs
        for (int i = -1; i <= 1; i += 2)
            Ball(r, new Vector3(i * 0.036f, 0.045f, 0.012f), 0.016f, downDark, new Vector3(0.35f, 0.75f, 1.2f));
        // two pairs of little feet (it's not quite a bird)
        foreach (var z in new[] { -0.012f, 0.025f })
            for (int i = -1; i <= 1; i += 2)
                for (int toe = -1; toe <= 1; toe++)
                    Cyl(r, new Vector3(i * 0.015f + toe * 0.004f, 0.003f, z - 0.006f), 0.0022f, 0.012f, beak, new Vector3(-90, toe * 25, 0), 4, 0.001f);
    }
}
