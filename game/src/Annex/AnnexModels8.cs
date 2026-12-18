using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;
using static ScpcbD.Annex.AnnexMeshX;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-051 .. SCP-060's annex modules and items (metres, y up; items lie along z; figures face -z).</summary>
public static class AnnexModels8
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "doll051": Doll051(r); return true;
            case "crate051": Crate051(r); return true;
            case "train052": Train052(r); return true;
            case "girl053": Girl053(r); return true;
            case "bear053": Bear053(r); return true;
            case "fountain054": Fountain054(r); return true;
            case "nymph054": Nymph054(r); return true;
            case "silica054": Silica054(r); return true;
            case "wedge055": Wedge055(r); return true;
            case "heart058": Heart058(r); return true;
            case "box059": Box059(r); return true;
            case "spray059": Spray059(r); return true;
            case "skeleton060": Skeleton060(r); return true;
            case "log060": Log060(r); return true;
            case "extinguisher": Extinguisher(r); return true;
            case "extinguisherview": ExtinguisherView(r); return true;
            case "reel058": Reel058(r); return true;
        }
        return AnnexModels9.Make(name, r);
    }

    static StandardMaterial3D Steel(Color c) => Solid(c, 0.45f, 0.7f);
    static StandardMaterial3D Glow(Color c, float e = 2.2f) => Solid(c, 0.4f, 0, e);

    // ---------------------------------------------------------------- SCP-051

    /// <summary>SCP-051: an Edo-period obstetrical model, ~50 cm, of lacquered wood and gofun: a young woman lying on her
    /// back on a silk cushion, knees drawn up, hair in a shimada bun with combs and pins, a red kimono over a white
    /// under-robe drawn back from the belly. The belly is a removable panel ("Belly") over the opened womb: the wall of it,
    /// the placenta and cord, and the foetus curled head-down. Lies along z, head toward -z; origin on the cushion's base.</summary>
    static void Doll051(Node3D r)
    {
        var skin = Solid(new Color(0.9f, 0.83f, 0.7f), 0.55f);           // gofun white, yellowed with age
        var skinD = Solid(new Color(0.8f, 0.7f, 0.56f), 0.6f);
        var hair = Solid(new Color(0.05f, 0.045f, 0.04f), 0.45f);
        var robe = Solid(new Color(0.5f, 0.12f, 0.1f), 0.8f);            // faded red kimono
        var robeD = Solid(new Color(0.36f, 0.08f, 0.07f), 0.85f);
        var white = Solid(new Color(0.88f, 0.86f, 0.8f), 0.85f);          // the juban under-robe
        var gold = Solid(new Color(0.72f, 0.56f, 0.24f), 0.5f, 0.3f);
        var silk = Solid(new Color(0.18f, 0.22f, 0.38f), 0.7f);           // indigo cushion
        var paint = Solid(new Color(0.1f, 0.07f, 0.05f), 0.6f);
        var lip = Solid(new Color(0.62f, 0.12f, 0.12f), 0.55f);
        var flesh = Solid(new Color(0.62f, 0.26f, 0.24f), 0.65f);
        var deep = Solid(new Color(0.3f, 0.08f, 0.07f), 0.8f);
        // the cushion she lies on, and a small pillow under the head
        Box(r, new Vector3(0, 0.015f, 0.05f), new Vector3(0.27f, 0.03f, 0.66f), silk);
        Box(r, new Vector3(0, 0.016f, 0.05f), new Vector3(0.28f, 0.022f, 0.67f), robeD);   // the piped edge
        Ball(r, new Vector3(0, 0.045f, -0.235f), 0.045f, silk, new Vector3(1.5f, 0.55f, 0.9f));
        // body: chest, belly, hips
        BallHi(r, new Vector3(0, 0.08f, -0.06f), 0.095f, skin, new Vector3(1f, 0.6f, 0.9f));
        BallHi(r, new Vector3(0, 0.075f, 0.05f), 0.09f, skin, new Vector3(1f, 0.6f, 1.1f));
        Ball(r, new Vector3(0, 0.075f, 0.15f), 0.095f, skinD, new Vector3(1.08f, 0.6f, 0.8f));
        // the kimono: over the chest and shoulders, sleeves, drawn back to either side of the belly, over the thighs
        BallHi(r, new Vector3(0, 0.088f, -0.085f), 0.103f, robe, new Vector3(1.08f, 0.64f, 0.72f));
        foreach (int s in new[] { -1, 1 })
        {
            // the crossed collar, white under red, left over right
            Tube(r, new[] { new Vector3(s * 0.055f, 0.128f, -0.16f), new Vector3(s * 0.03f, 0.148f, -0.1f), new Vector3(-s * 0.005f, 0.152f, -0.04f) }, _ => 0.009f, white, 10, 6);
            Tube(r, new[] { new Vector3(s * 0.065f, 0.126f, -0.155f), new Vector3(s * 0.042f, 0.147f, -0.095f), new Vector3(s * 0.012f, 0.153f, -0.035f) }, _ => 0.01f, robeD, 10, 6);
            // the robe folded back off the belly, a flap each side
            Ball(r, new Vector3(s * 0.085f, 0.07f, 0.05f), 0.05f, robe, new Vector3(0.6f, 0.9f, 1.8f));
            Ball(r, new Vector3(s * 0.078f, 0.085f, 0.05f), 0.03f, white, new Vector3(0.5f, 0.6f, 2.4f));
            // arms at her sides in wide sleeves, the hands resting by the hips
            Tube(r, new[] { new Vector3(s * 0.085f, 0.09f, -0.12f), new Vector3(s * 0.115f, 0.06f, -0.04f), new Vector3(s * 0.12f, 0.045f, 0.03f) }, t => 0.024f - t * 0.004f, robe, 10, 8);
            Ball(r, new Vector3(s * 0.135f, 0.03f, -0.04f), 0.03f, robe, new Vector3(0.5f, 0.9f, 1.8f));   // the hanging sleeve
            Tube(r, new[] { new Vector3(s * 0.12f, 0.045f, 0.03f), new Vector3(s * 0.11f, 0.04f, 0.09f) }, _ => 0.012f, skin, 6, 8);
            Ball(r, new Vector3(s * 0.105f, 0.038f, 0.105f), 0.016f, skin, new Vector3(0.8f, 0.5f, 1.4f));
            // legs drawn up, knees apart, in white tabi
            Tube(r, new[] { new Vector3(s * 0.05f, 0.075f, 0.17f), new Vector3(s * 0.075f, 0.13f, 0.25f), new Vector3(s * 0.08f, 0.15f, 0.29f) }, t => 0.036f - t * 0.008f, robe, 12, 10);
            Ball(r, new Vector3(s * 0.08f, 0.15f, 0.29f), 0.03f, robe);
            Tube(r, new[] { new Vector3(s * 0.08f, 0.145f, 0.3f), new Vector3(s * 0.07f, 0.09f, 0.35f), new Vector3(s * 0.065f, 0.045f, 0.38f) }, t => 0.024f - t * 0.006f, skinD, 10, 8);
            Ball(r, new Vector3(s * 0.065f, 0.03f, 0.405f), 0.022f, white, new Vector3(0.85f, 0.7f, 1.6f));
        }
        // the hem of the robe over the hips and between the knees
        BallHi(r, new Vector3(0, 0.08f, 0.2f), 0.085f, robe, new Vector3(1.15f, 0.55f, 0.7f));
        // neck and head, turned up, on the pillow
        Cyl(r, new Vector3(0, 0.1f, -0.175f), 0.028f, 0.05f, skin, new Vector3(90, 0, 0), 12);
        BallHi(r, new Vector3(0, 0.105f, -0.225f), 0.055f, skin, new Vector3(0.9f, 1f, 1.1f));
        Ball(r, new Vector3(0, 0.158f, -0.212f), 0.009f, skin, new Vector3(0.8f, 1f, 1.4f));            // nose
        Box(r, new Vector3(0, 0.152f, -0.19f), new Vector3(0.012f, 0.004f, 0.005f), lip);             // a small red mouth
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * 0.019f, 0.154f, -0.232f), new Vector3(0.017f, 0.003f, 0.005f), paint);   // closed eyes
            Box(r, new Vector3(s * 0.02f, 0.153f, -0.25f), new Vector3(0.015f, 0.003f, 0.004f), paint);    // high painted brows
            Ball(r, new Vector3(s * 0.05f, 0.105f, -0.22f), 0.01f, skin, new Vector3(0.5f, 1f, 1f));        // ears
            Ball(r, new Vector3(s * 0.045f, 0.12f, -0.255f), 0.03f, hair, new Vector3(0.8f, 1f, 1.2f));      // side wings of hair
            // the pins: a gold shaft and a red bead each
            Cyl(r, new Vector3(s * 0.04f, 0.16f, -0.3f), 0.003f, 0.12f, gold, new Vector3(0, 0, 90), 6);
            Ball(r, new Vector3(s * 0.1f, 0.16f, -0.3f), 0.008f, lip);
        }
        Ball(r, new Vector3(0, 0.13f, -0.26f), 0.058f, hair, new Vector3(1f, 0.9f, 1f));
        Ball(r, new Vector3(0, 0.16f, -0.3f), 0.038f, hair, new Vector3(1.3f, 0.9f, 0.9f));                // the bun
        Box(r, new Vector3(0, 0.185f, -0.275f), new Vector3(0.07f, 0.012f, 0.008f), Solid(new Color(0.45f, 0.26f, 0.1f), 0.5f));   // tortoiseshell comb
        // the opened womb under the belly panel: the cut edge, the dark wall, the placenta and cord, the curled child
        Torus(r, new Vector3(0, 0.12f, 0.05f), 0.068f, 0.006f, skinD, new Vector3(0, 0, 0));
        Ball(r, new Vector3(0, 0.105f, 0.05f), 0.066f, deep, new Vector3(1f, 0.5f, 1.15f));
        Ball(r, new Vector3(0, 0.108f, 0.05f), 0.062f, flesh, new Vector3(0.95f, 0.45f, 1.1f));
        Cyl(r, new Vector3(0.03f, 0.122f, 0.09f), 0.025f, 0.008f, deep, null, 16);                        // placenta
        var babe = Solid(new Color(0.88f, 0.66f, 0.58f), 0.6f);
        Ball(r, new Vector3(-0.005f, 0.13f, 0.085f), 0.022f, babe);                                       // head down, toward the hips
        Ball(r, new Vector3(-0.005f, 0.13f, 0.045f), 0.026f, babe, new Vector3(0.9f, 0.85f, 1.2f));      // the curled body
        Ball(r, new Vector3(0.012f, 0.135f, 0.06f), 0.009f, babe, new Vector3(1f, 1f, 1.6f));            // an arm folded up
        Ball(r, new Vector3(-0.022f, 0.133f, 0.03f), 0.011f, babe, new Vector3(1f, 1f, 1.5f));           // knees drawn to the chest
        Tube(r, new[] { new Vector3(0.03f, 0.127f, 0.09f), new Vector3(0.025f, 0.138f, 0.07f), new Vector3(0.008f, 0.14f, 0.052f) }, _ => 0.003f, Solid(new Color(0.75f, 0.55f, 0.55f), 0.6f), 10, 6);
        // the belly panel: lifts off (the module sets it aside)
        var belly = new Node3D { Name = "Belly", Position = new Vector3(0, 0.118f, 0.05f) };
        r.AddChild(belly);
        BallHi(belly, Vector3.Zero, 0.072f, skin, new Vector3(1f, 0.5f, 1.12f));
        Ball(belly, new Vector3(0, 0.035f, 0.005f), 0.005f, skinD);                                        // the navel
    }

    /// <summary>SCP-051's box: a plain pine crate, its lid hinged along the back ("Lid", pivot on the hinge line; turn it
    /// about x to open), straw packing low inside so the figure lies in the box. Origin at the floor centre,
    /// 0.9 x 0.5 x 0.45 m. The rope stays that hold the lid open are drawn by the module.</summary>
    static void Crate051(Node3D r)
    {
        var pine = Tex("planks.png", 1.2f, 0.85f, 0, new Color(0.95f, 0.85f, 0.7f));
        var dark = Solid(new Color(0.22f, 0.18f, 0.14f), 0.9f);
        var straw = Solid(new Color(0.78f, 0.68f, 0.38f), 0.95f);
        var steel = Steel(new Color(0.35f, 0.34f, 0.33f));
        var red = Solid(new Color(0.75f, 0.1f, 0.08f), 0.7f);
        float w = 0.9f, d = 0.5f, h = 0.42f;
        // the sides: four boards each, end battens
        Box(r, new Vector3(0, 0.02f, 0), new Vector3(w, 0.04f, d), pine);
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(0, h / 2 + 0.02f, s * (d / 2 - 0.01f)), new Vector3(w, h - 0.04f, 0.02f), pine);
            Box(r, new Vector3(s * (w / 2 - 0.01f), h / 2 + 0.02f, 0), new Vector3(0.02f, h - 0.04f, d - 0.04f), pine);
            Box(r, new Vector3(s * (w / 2 - 0.06f), h / 2 + 0.02f, s * (d / 2 + 0.006f)), new Vector3(0.05f, h - 0.04f, 0.012f), pine);
            Box(r, new Vector3(-s * (w / 2 - 0.06f), h / 2 + 0.02f, s * (d / 2 + 0.006f)), new Vector3(0.05f, h - 0.04f, 0.012f), pine);
            // the hinges' fixed leaves on the back board
            Box(r, new Vector3(s * 0.28f, h - 0.03f, d / 2 + 0.004f), new Vector3(0.07f, 0.05f, 0.008f), steel);
        }
        // stencil and the torn seal tape down the front
        Box(r, new Vector3(0, 0.25f, -(d / 2 + 0.001f)), new Vector3(0.3f, 0.08f, 0.004f), dark);
        Box(r, new Vector3(-0.3f, 0.3f, -(d / 2 + 0.0015f)), new Vector3(0.12f, 0.035f, 0.007f), red);
        Box(r, new Vector3(0, h - 0.04f, -(d / 2 + 0.0015f)), new Vector3(0.05f, 0.07f, 0.007f), red);
        // straw packing low in the box (top 0.24 m), with tufts
        Box(r, new Vector3(0, 0.14f, 0), new Vector3(w - 0.045f, 0.2f, d - 0.045f), straw);
        var rng = new System.Random(51);
        for (int k = 0; k < 14; k++)
            Ball(r, new Vector3(((float)rng.NextDouble() - 0.5f) * (w - 0.12f), 0.235f, ((float)rng.NextDouble() - 0.5f) * (d - 0.12f)), 0.03f + (float)rng.NextDouble() * 0.03f, straw, new Vector3(1.4f, 0.35f, 1f));
        // the lid, pivoting on the hinge line along the top of the back board
        var lid = new Node3D { Name = "Lid", Position = new Vector3(0, h, d / 2 + 0.01f) };
        r.AddChild(lid);
        float lz = -(d / 2 + 0.01f);
        Box(lid, new Vector3(0, 0.012f, lz), new Vector3(w + 0.02f, 0.024f, d + 0.02f), pine);
        foreach (int s in new[] { -1, 1 })
        {
            Box(lid, new Vector3(s * 0.3f, 0.029f, lz), new Vector3(0.06f, 0.012f, d), pine);
            Box(lid, new Vector3(s * 0.28f, 0.0255f, -0.03f), new Vector3(0.07f, 0.005f, 0.06f), steel);   // the hinges' lid leaves
            Cyl(lid, new Vector3(s * 0.28f, 0.004f, 0.004f), 0.006f, 0.07f, steel, new Vector3(0, 0, 90), 8);   // the knuckle
            foreach (float nz in new[] { -0.08f, -0.25f, -0.42f })
                Cyl(lid, new Vector3(s * 0.42f, 0.025f, nz), 0.004f, 0.004f, dark, null, 6);                  // nail heads
        }
        Box(lid, new Vector3(0, 0.026f, -(d + 0.02f) + 0.04f), new Vector3(0.05f, 0.006f, 0.08f), red);        // the torn end of the seal
    }

    // ---------------------------------------------------------------- SCP-052

    /// <summary>SCP-052: a 1932 R4 IND subway car, ~15.3 m long, 3.05 m wide, its doors ("Door0".."Door3", each a pair of
    /// leaves "L"/"R" sliding along x on the -z side, which faces the platform). Origin on the rail head, centre of the car;
    /// along x.</summary>
    static void Train052(Node3D r)
    {
        float L = 15.3f, W = 3.05f, floorY = 1.05f, roofY = 3.55f;
        var body = Solid(new Color(0.18f, 0.24f, 0.18f), 0.75f, 0.2f);     // Pullman green, gone dull
        var roof = Solid(new Color(0.22f, 0.22f, 0.22f), 0.85f);
        var glass = Glass;
        var dark = Solid(new Color(0.05f, 0.05f, 0.05f), 0.8f);
        var inside = Solid(new Color(0.55f, 0.5f, 0.38f), 0.8f);
        var seat = Solid(new Color(0.42f, 0.28f, 0.14f), 0.7f);
        var lamp = Glow(new Color(1f, 0.85f, 0.55f), 1.6f);
        var steel = Steel(new Color(0.45f, 0.45f, 0.46f));
        // underframe, trucks and wheels
        Box(r, new Vector3(0, floorY - 0.15f, 0), new Vector3(L - 0.4f, 0.3f, W - 0.2f), dark);
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * (L / 2 - 2.4f), 0.55f, 0), new Vector3(2.4f, 0.35f, 2.1f), dark);
            foreach (int a in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                    Cyl(r, new Vector3(s * (L / 2 - 2.4f) + a * 0.9f, 0.46f, z * 0.72f), 0.46f, 0.12f, steel, new Vector3(90, 0, 0), 20);
        }
        // the floor of the car and its inside walls (one long box room you can see into through the open doors)
        Box(r, new Vector3(0, floorY + 0.035f, 0), new Vector3(L - 0.2f, 0.04f, W - 0.14f), Solid(new Color(0.3f, 0.26f, 0.2f), 0.9f));
        Box(r, new Vector3(0, roofY - 0.08f, 0), new Vector3(L - 0.2f, 0.04f, W - 0.14f), inside);
        // the sides: panels between four door openings each 1.3 m wide, windows above the belt line
        float[] doors = { -5.1f, -1.7f, 1.7f, 5.1f };
        foreach (int side in new[] { -1, 1 })
        {
            float z = side * (W / 2 - 0.03f);
            float x0 = -L / 2 + 0.03f;   // the panels run into the end walls, not flush with them
            var cuts = new List<float>(doors);
            cuts.Add(L / 2 - 0.03f + 0.65f);
            foreach (float dc in cuts)
            {
                float x1 = dc - 0.65f;
                if (x1 > x0 + 0.01f)
                {
                    float cx = (x0 + x1) / 2, w = x1 - x0;
                    Box(r, new Vector3(cx, floorY + 0.5f, z), new Vector3(w, 1.0f, 0.06f), body);
                    Box(r, new Vector3(cx, roofY - 0.3f, z), new Vector3(w, 0.5f, 0.06f), body);
                    // window bay: posts and glass
                    Box(r, new Vector3(cx, floorY + 1.45f, z), new Vector3(w - 0.2f, 0.9f, 0.012f), glass);
                    for (float px = x0; px <= x1 + 0.01f; px += System.Math.Max(0.6f, w / System.MathF.Max(1, System.MathF.Round(w / 0.9f))))
                        Box(r, new Vector3(System.Math.Clamp(px, x0 + 0.05f, x1 - 0.05f), floorY + 1.45f, z), new Vector3(0.08f, 0.9f, 0.07f), body);
                    // long seats inside along the walls
                    if (w > 1.2f) Box(r, new Vector3(cx, floorY + 0.45f, z - side * 0.25f), new Vector3(w - 0.3f, 0.1f, 0.45f), seat);
                }
                x0 = dc + 0.65f;
            }
            // over each doorway the transom and the door pockets' leaves
            for (int k = 0; k < doors.Length; k++)
            {
                Box(r, new Vector3(doors[k], roofY - 0.38f, z), new Vector3(1.3f, 0.66f, 0.06f), body);
                if (side == 1) continue;   // only the platform side's doors open
                var dn = new Node3D { Name = $"Door{k}", Position = new Vector3(doors[k], floorY, z - side * 0.04f) };
                r.AddChild(dn);
                foreach (var (nm, s) in new[] { ("L", -1), ("R", 1) })
                {
                    var leaf = new Node3D { Name = nm, Position = new Vector3(s * 0.325f, 0, 0) };
                    dn.AddChild(leaf);
                    Box(leaf, new Vector3(0, 0.5f, 0), new Vector3(0.64f, 1.0f, 0.05f), body);
                    Box(leaf, new Vector3(0, 1.45f, 0), new Vector3(0.44f, 0.9f, 0.012f), glass);
                    foreach (int e in new[] { -1, 1 }) Box(leaf, new Vector3(e * 0.27f, 1.45f, 0), new Vector3(0.1f, 0.9f, 0.05f), body);
                    Box(leaf, new Vector3(0, 1.95f, 0), new Vector3(0.64f, 0.1f, 0.05f), body);
                    Box(leaf, new Vector3(0, 2.15f, 0), new Vector3(0.64f, 0.3f, 0.05f), body);
                }
            }
        }
        // ends, with the end door and its window, and the destination sign "A" lit on the -x end
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * (L / 2 - 0.03f), (floorY + roofY) / 2 + 0.01f, 0), new Vector3(0.06f, roofY - floorY, W - 0.06f), body);
            Box(r, new Vector3(s * (L / 2 + 0.0f), floorY + 1.5f, 0), new Vector3(0.012f, 0.8f, 0.55f), glass);
            Box(r, new Vector3(s * (L / 2 + 0.05f), floorY + 0.2f, 0), new Vector3(0.14f, 0.3f, 1.6f), steel);   // the anticlimber
        }
        Box(r, new Vector3(-(L / 2 + 0.02f), roofY - 0.35f, 0.9f), new Vector3(0.02f, 0.32f, 0.5f), Glow(new Color(1f, 0.9f, 0.7f), 1.2f));
        // the clerestory roof
        Box(r, new Vector3(0, roofY + 0.05f, 0), new Vector3(L, 0.12f, W), roof);
        Box(r, new Vector3(0, roofY + 0.28f, 0), new Vector3(L - 1.2f, 0.34f, W * 0.55f), roof);
        // ceiling lamps and straps inside
        for (int k = -5; k <= 5; k++)
        {
            Ball(r, new Vector3(k * 1.3f, roofY - 0.12f, 0), 0.07f, lamp);
            foreach (int s in new[] { -1, 1 }) Torus(r, new Vector3(k * 1.3f + 0.4f, roofY - 0.55f, s * 0.6f), 0.05f, 0.008f, Solid(new Color(0.85f, 0.8f, 0.6f), 0.5f), new Vector3(0, 0, 90));
        }
        Box(r, new Vector3(0, roofY - 0.38f, 0.6f), new Vector3(L - 0.6f, 0.025f, 0.025f), steel);
        Box(r, new Vector3(0, roofY - 0.38f, -0.6f), new Vector3(L - 0.6f, 0.025f, 0.025f), steel);
        // the car number under the windows
        Box(r, new Vector3(-3.4f, floorY + 0.75f, -W / 2), new Vector3(0.55f, 0.14f, 0.006f), Solid(new Color(0.85f, 0.75f, 0.35f), 0.6f));
    }

    // ---------------------------------------------------------------- SCP-053

    /// <summary>SCP-053: a girl of about three, ~0.95 m: a round face, short dark hair with a fringe, a pale blue dress,
    /// white socks and red shoes. Named parts: "Head" (turns), "ArmL"/"ArmR" (swing about x at the shoulder), "LegL"/"LegR"
    /// (swing about x at the hip). Faces -z.</summary>
    static void Girl053(Node3D r)
    {
        var skin = Solid(new Color(0.94f, 0.8f, 0.7f), 0.7f);
        var cheek = Solid(new Color(0.95f, 0.72f, 0.66f), 0.75f);
        var hair = Solid(new Color(0.16f, 0.1f, 0.06f), 0.55f);
        var dress = Solid(new Color(0.55f, 0.68f, 0.85f), 0.85f);
        var dressD = Solid(new Color(0.42f, 0.53f, 0.7f), 0.85f);
        var white = Solid(new Color(0.96f, 0.96f, 0.94f), 0.85f);
        var shoe = Solid(new Color(0.58f, 0.07f, 0.07f), 0.45f);
        var dark = Solid(new Color(0.04f, 0.04f, 0.05f), 0.25f);
        var iris = Solid(new Color(0.28f, 0.2f, 0.12f), 0.3f);
        var lip = Solid(new Color(0.78f, 0.42f, 0.42f), 0.6f);
        var red = Solid(new Color(0.8f, 0.1f, 0.12f), 0.5f);
        var brass = Solid(new Color(0.75f, 0.62f, 0.3f), 0.4f, 0.5f);
        // the dress: a fitted bodice flaring to a full skirt just above the knee, a ruffled lace hem
        Inst(Lathe(new[] { new Vector2(0.001f, 0.715f), new Vector2(0.08f, 0.712f), new Vector2(0.105f, 0.66f), new Vector2(0.11f, 0.56f), new Vector2(0.115f, 0.52f), new Vector2(0.15f, 0.46f), new Vector2(0.19f, 0.38f), new Vector2(0.205f, 0.345f), new Vector2(0.001f, 0.345f) }, 28, 1, true), dress, r);
        Torus(r, new Vector3(0, 0.35f, 0), 0.2f, 0.012f, white);
        for (int k = 0; k < 20; k++)   // the scallops of the lace
        {
            float a = k * Mathf.Tau / 20;
            Ball(r, new Vector3(Mathf.Cos(a) * 0.203f, 0.336f, Mathf.Sin(a) * 0.203f), 0.014f, white, new Vector3(1f, 0.8f, 1f));
        }
        // a Peter Pan collar, buttons down the front, the sash and its bow behind
        foreach (int s in new[] { -1, 1 })
            Ball(r, new Vector3(s * 0.035f, 0.705f, -0.06f), 0.04f, white, new Vector3(1.1f, 0.25f, 0.9f));
        for (int k = 0; k < 3; k++) Cyl(r, new Vector3(0, 0.67f - k * 0.045f, -0.106f), 0.008f, 0.006f, white, new Vector3(90, 0, 0), 10);
        Torus(r, new Vector3(0, 0.53f, 0), 0.117f, 0.01f, dressD);
        foreach (int s in new[] { -1, 1 })
        {
            Ball(r, new Vector3(s * 0.04f, 0.535f, 0.12f), 0.035f, dressD, new Vector3(1.3f, 0.8f, 0.5f));   // the bow's loops
            Box(r, new Vector3(s * 0.025f, 0.46f, 0.125f), new Vector3(0.03f, 0.13f, 0.006f), dressD, new Vector3(0, 0, s * 12));   // its tails
        }
        Ball(r, new Vector3(0, 0.533f, 0.123f), 0.016f, dressD);
        // legs: knees, white socks with a folded cuff, red Mary Janes with a strap and buckle
        foreach (var (nm, s) in new[] { ("LegL", -1), ("LegR", 1) })
        {
            var leg = new Node3D { Name = nm, Position = new Vector3(s * 0.055f, 0.4f, 0) };
            r.AddChild(leg);
            Cyl(leg, new Vector3(0, -0.06f, 0), 0.036f, 0.12f, skin, null, 14, 0.033f);
            Ball(leg, new Vector3(0, -0.12f, -0.004f), 0.034f, skin);   // the knee
            Cyl(leg, new Vector3(0, -0.215f, 0), 0.03f, 0.19f, white, null, 14, 0.033f);
            Torus(leg, new Vector3(0, -0.13f, 0), 0.034f, 0.008f, white);   // the folded cuff
            Ball(leg, new Vector3(0, -0.345f, -0.028f), 0.042f, shoe, new Vector3(0.92f, 0.55f, 1.55f));
            Box(leg, new Vector3(0, -0.33f, -0.03f), new Vector3(0.075f, 0.01f, 0.012f), shoe);   // the strap
            Box(leg, new Vector3(s * 0.035f, -0.33f, -0.03f), new Vector3(0.006f, 0.014f, 0.014f), brass);
        }
        // arms: puffed sleeves, bare arms, little hands with a thumb
        foreach (var (nm, s) in new[] { ("ArmL", -1), ("ArmR", 1) })
        {
            var arm = new Node3D { Name = nm, Position = new Vector3(s * 0.12f, 0.67f, 0) };
            r.AddChild(arm);
            Ball(arm, new Vector3(s * 0.008f, -0.025f, 0), 0.048f, dress, new Vector3(1f, 0.95f, 1f));
            Torus(arm, new Vector3(s * 0.01f, -0.06f, 0), 0.034f, 0.007f, white, new Vector3(0, 0, s * 6));
            Cyl(arm, new Vector3(s * 0.016f, -0.15f, 0), 0.025f, 0.18f, skin, new Vector3(0, 0, s * 6), 12, 0.021f);
            Ball(arm, new Vector3(s * 0.025f, -0.255f, 0), 0.027f, skin, new Vector3(0.8f, 1.1f, 1f));
            Ball(arm, new Vector3(s * 0.012f, -0.245f, -0.018f), 0.011f, skin);   // the thumb
        }
        // head: big and round as a toddler's on a short neck; full cheeks, a button nose, big dark eyes
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 0.74f, 0) };
        r.AddChild(head);
        Cyl(head, new Vector3(0, 0.02f, 0), 0.036f, 0.06f, skin, null, 12);
        BallHi(head, new Vector3(0, 0.13f, 0), 0.105f, skin, new Vector3(1f, 1.04f, 0.98f));
        Ball(head, new Vector3(0, 0.07f, -0.06f), 0.05f, skin, new Vector3(1.1f, 0.8f, 0.9f));   // round chin and jaw
        foreach (int s in new[] { -1, 1 })
        {
            Ball(head, new Vector3(s * 0.055f, 0.1f, -0.07f), 0.036f, cheek, new Vector3(1f, 0.85f, 0.7f));   // cheeks
            // eyes: whites, a brown iris, a dark pupil, a catchlight; lashes and a soft brow
            Ball(head, new Vector3(s * 0.036f, 0.138f, -0.093f), 0.016f, white, new Vector3(1.1f, 1f, 0.6f));
            Ball(head, new Vector3(s * 0.036f, 0.137f, -0.1f), 0.011f, iris, new Vector3(1f, 1f, 0.5f));
            Ball(head, new Vector3(s * 0.036f, 0.137f, -0.104f), 0.0065f, dark, new Vector3(1f, 1f, 0.5f));
            Ball(head, new Vector3(s * 0.033f, 0.141f, -0.1065f), 0.0025f, white);
            Box(head, new Vector3(s * 0.036f, 0.151f, -0.1f), new Vector3(0.028f, 0.003f, 0.006f), dark, new Vector3(0, 0, s * -8));
            Box(head, new Vector3(s * 0.037f, 0.168f, -0.098f), new Vector3(0.026f, 0.004f, 0.005f), hair, new Vector3(0, 0, s * -10));
            Ball(head, new Vector3(s * 0.104f, 0.125f, 0), 0.017f, skin, new Vector3(0.6f, 1f, 0.9f));   // ears
        }
        Ball(head, new Vector3(0, 0.115f, -0.106f), 0.011f, skin, new Vector3(1.1f, 0.8f, 0.8f));   // the nose
        Ball(head, new Vector3(0, 0.083f, -0.1f), 0.012f, lip, new Vector3(1.4f, 0.45f, 0.5f));      // a small, closed mouth
        // hair: a bob round the back and sides, a fringe of strands, two pigtails tied with red bobbles
        BallHi(head, new Vector3(0, 0.155f, 0.014f), 0.112f, hair, new Vector3(1.03f, 0.93f, 1.0f));
        Ball(head, new Vector3(0, 0.11f, 0.04f), 0.1f, hair, new Vector3(1.05f, 0.8f, 0.85f));
        for (int k = -3; k <= 3; k++)
            Tube(head, new[] { new Vector3(k * 0.02f, 0.235f, -0.06f), new Vector3(k * 0.022f, 0.22f, -0.095f), new Vector3(k * 0.023f, 0.18f, -0.107f) }, t => 0.012f - t * 0.006f, hair, 8, 6);
        foreach (int s in new[] { -1, 1 })
        {
            Ball(head, new Vector3(s * 0.1f, 0.17f, 0.03f), 0.018f, red);
            Tube(head, new[] { new Vector3(s * 0.11f, 0.17f, 0.035f), new Vector3(s * 0.145f, 0.14f, 0.045f), new Vector3(s * 0.15f, 0.08f, 0.04f) }, t => 0.022f - t * 0.014f, hair, 10, 8);
        }
    }

    /// <summary>A small worn teddy bear, sitting (one of SCP-053's toys, an item). ~22 cm.</summary>
    static void Bear053(Node3D r)
    {
        var fur = Solid(new Color(0.55f, 0.38f, 0.22f), 0.95f);
        var muzzle = Solid(new Color(0.78f, 0.65f, 0.48f), 0.95f);
        var eye = Solid(new Color(0.03f, 0.03f, 0.03f), 0.3f);
        Ball(r, new Vector3(0, 0.06f, 0), 0.06f, fur, new Vector3(1f, 1.1f, 0.9f));
        Ball(r, new Vector3(0, 0.15f, 0), 0.048f, fur);
        Ball(r, new Vector3(0, 0.14f, -0.042f), 0.022f, muzzle);
        Ball(r, new Vector3(0, 0.148f, -0.062f), 0.008f, eye);
        foreach (int s in new[] { -1, 1 })
        {
            Ball(r, new Vector3(s * 0.035f, 0.195f, 0), 0.018f, fur);
            Ball(r, new Vector3(s * 0.018f, 0.165f, -0.042f), 0.006f, eye);
            Ball(r, new Vector3(s * 0.06f, 0.07f, -0.01f), 0.022f, fur, new Vector3(1f, 1.4f, 1f));
            Ball(r, new Vector3(s * 0.035f, 0.02f, -0.05f), 0.025f, fur, new Vector3(1f, 0.8f, 1.4f));
        }
    }

    // ---------------------------------------------------------------- SCP-054

    /// <summary>SCP-054's fountain: a round stone basin 2.4 m across on a low plinth, a fluted column in the middle and a
    /// bowl the water spills from. "Water" is the pool surface (raised/lowered by the module). Origin at the floor centre.</summary>
    static void Fountain054(Node3D r)
    {
        var stone = Tex("granite.png", 1.5f, 0.75f, 0, new Color(0.85f, 0.84f, 0.8f));
        var stoneD = Tex("granite.png", 1.5f, 0.8f, 0, new Color(0.65f, 0.64f, 0.6f));
        Inst(Lathe(new[] { new Vector2(0.001f, 0f), new Vector2(1.3f, 0f), new Vector2(1.3f, 0.12f), new Vector2(1.2f, 0.14f), new Vector2(1.2f, 0.55f), new Vector2(1.08f, 0.55f), new Vector2(1.08f, 0.2f), new Vector2(0.001f, 0.2f) }, 40), stone, r);
        Inst(Lathe(new[] { new Vector2(0.001f, 0.19f), new Vector2(0.2f, 0.19f), new Vector2(0.16f, 0.4f), new Vector2(0.14f, 0.9f), new Vector2(0.18f, 0.95f), new Vector2(0.001f, 0.95f) }, 20), stoneD, r);
        Inst(Lathe(new[] { new Vector2(0.001f, 0.95f), new Vector2(0.45f, 1.05f), new Vector2(0.5f, 1.15f), new Vector2(0.44f, 1.15f), new Vector2(0.001f, 1.06f) }, 28), stone, r);
        // the basin's moulded rim and plinth step
        Torus(r, new Vector3(0, 0.555f, 0), 1.14f, 0.035f, stone);
        Torus(r, new Vector3(0, 0.12f, 0), 1.27f, 0.03f, stoneD);
        // a finial rising from the top bowl: a small urn the water wells up from
        Inst(Lathe(new[] { new Vector2(0.001f, 1.06f), new Vector2(0.09f, 1.06f), new Vector2(0.06f, 1.2f), new Vector2(0.1f, 1.3f), new Vector2(0.05f, 1.38f), new Vector2(0.03f, 1.42f), new Vector2(0.001f, 1.45f) }, 16), stoneD, r);
        // the spill: a thin sheet of water falling from the bowl's lip into the basin
        var spill = new Node3D { Name = "Spill" };
        r.AddChild(spill);
        var sheet = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.72f, 0.8f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, CullMode = BaseMaterial3D.CullModeEnum.Disabled, MetallicSpecular = 0.9f };
        Inst(Lathe(new[] { new Vector2(0.505f, 1.14f), new Vector2(0.53f, 1.0f), new Vector2(0.57f, 0.75f), new Vector2(0.6f, 0.46f) }, 32, 1, true), sheet, spill);
        Inst(Lathe(new[] { new Vector2(0.032f, 1.44f), new Vector2(0.06f, 1.4f), new Vector2(0.13f, 1.25f), new Vector2(0.2f, 1.1f) }, 16, 1, true), sheet, spill);
        // "Ice" (hidden until the LN2 flush): icicles round the top bowl's lip and the basin's rim, frost on the stone
        var ice = new Node3D { Name = "Ice", Visible = false };
        r.AddChild(ice);
        var icy = Solid(new Color(0.85f, 0.94f, 1f), 0.2f);
        var rnd = new System.Random(541);
        for (int k = 0; k < 22; k++)
        {
            float a = k * Mathf.Tau / 22 + (float)rnd.NextDouble() * 0.1f, len = 0.08f + (float)rnd.NextDouble() * 0.16f;
            Cyl(ice, new Vector3(Mathf.Cos(a) * 0.5f, 1.13f - len / 2, Mathf.Sin(a) * 0.5f), 0.002f, len, icy, null, 6, 0.016f);
        }
        for (int k = 0; k < 30; k++)
        {
            float a = k * Mathf.Tau / 30 + (float)rnd.NextDouble() * 0.08f, len = 0.05f + (float)rnd.NextDouble() * 0.12f;
            Cyl(ice, new Vector3(Mathf.Cos(a) * 1.215f, 0.535f - len / 2, Mathf.Sin(a) * 1.215f), 0.002f, len, icy, null, 6, 0.014f);
        }
        var frost = Solid(new Color(0.93f, 0.96f, 1f), 0.9f);
        Torus(ice, new Vector3(0, 0.575f, 0), 1.14f, 0.028f, frost, null);
        Torus(ice, new Vector3(0, 1.155f, 0), 0.47f, 0.026f, frost, null);
        var water = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.42f, 0.5f, 0.7f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, MetallicSpecular = 0.8f };
        var w = new Node3D { Name = "Water", Position = new Vector3(0, 0.45f, 0) };
        r.AddChild(w);
        Inst(new CylinderMesh { TopRadius = 1.09f, BottomRadius = 1.09f, Height = 0.004f, RadialSegments = 40 }, water, w);
        Inst(new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.42f, Height = 0.004f, RadialSegments = 24 }, water, w, new Vector3(0, 0.66f, 0));
    }

    /// <summary>SCP-054: a woman made of water, ~1.7 m, translucent blue-green with a slow shimmer, long hair running
    /// down her back. Faces -z. "Body" (scaled by the module as she rises out of a pool) holds:
    /// "Column" - from the waist down a swirling column of water out of the pool (in the fountain, in a puddle);
    /// "Legs" - "LegL"/"LegR" hip pivots, each with a "Shin" knee pivot (when she walks the corridors; hidden by default);
    /// "ArmL"/"ArmR" shoulder pivots, each with a "Fore" elbow pivot (built hanging; the default pose reaches forward).</summary>
    static void Nymph054(Node3D r)
    {
        var m = WaterBody();
        var body = new Node3D { Name = "Body" };
        r.AddChild(body);
        // ---- the column: water swirling up out of the pool, flaring where it meets it
        var col = new Node3D { Name = "Column" };
        body.AddChild(col);
        Inst(Lathe(new[] { new Vector2(0.001f, 0f), new Vector2(0.42f, 0.0f), new Vector2(0.3f, 0.04f), new Vector2(0.23f, 0.18f), new Vector2(0.2f, 0.45f), new Vector2(0.17f, 0.72f), new Vector2(0.155f, 0.86f), new Vector2(0.001f, 0.9f) }, 28, 1, true), m, col);
        for (int k = 0; k < 4; k++)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f, a = k * Mathf.Tau / 4 + t * 6f, rr = 0.36f - t * 0.18f;
                pts.Add(new Vector3(Mathf.Cos(a) * rr, 0.03f + t * 0.8f, Mathf.Sin(a) * rr));
            }
            Tube(col, pts, t => 0.032f - t * 0.024f, m, 34, 6);
        }
        Torus(col, new Vector3(0, 0.02f, 0), 0.5f, 0.025f, m);
        Torus(col, new Vector3(0, 0.015f, 0), 0.72f, 0.015f, m);
        Torus(col, new Vector3(0, 0.012f, 0), 0.92f, 0.009f, m);
        // ---- the legs (walking): hip pivots at 0.92 m, knees at 0.5, ankles at 0.08; long and slender, feet bare
        var legs = new Node3D { Name = "Legs", Visible = false };
        body.AddChild(legs);
        foreach (int s in new[] { -1, 1 })
        {
            var hip = new Node3D { Name = s < 0 ? "LegL" : "LegR", Position = new Vector3(s * 0.085f, 0.92f, 0) };
            legs.AddChild(hip);
            Tube(hip, new[] { new Vector3(0, 0.02f, 0), new Vector3(s * 0.012f, -0.18f, -0.02f), new Vector3(0, -0.42f, 0) }, t => 0.075f - t * 0.032f, m, 12, 10, true);   // thigh
            Ball(hip, new Vector3(0, -0.42f, -0.012f), 0.042f, m, new Vector3(1f, 1.1f, 1f));   // knee
            var knee = new Node3D { Name = "Shin", Position = new Vector3(0, -0.42f, 0) };
            hip.AddChild(knee);
            Tube(knee, new[] { new Vector3(0, 0, 0), new Vector3(0, -0.12f, 0.025f), new Vector3(0, -0.38f, 0.005f) }, t => 0.044f - t * 0.02f + Mathf.Sin(t * Mathf.Pi) * 0.008f, m, 12, 9, true);   // shin + calf
            Ball(knee, new Vector3(0, -0.385f, 0.01f), 0.026f, m);                                          // ankle
            Ball(knee, new Vector3(0, -0.405f, -0.06f), 0.04f, m, new Vector3(0.85f, 0.42f, 2.1f));          // foot
            Ball(knee, new Vector3(0, -0.41f, -0.06f), 0.06f, m, new Vector3(1.4f, 0.12f, 2f));             // the splash she stands in
            Ball(knee, new Vector3(s * 0.01f, -0.12f, 0.03f), 0.011f, m, new Vector3(1f, 1.7f, 1f));        // a drip off the calf
        }
        // ---- the torso, one lofted shape (user 2026-12-14: "less spherical"): each ring an ellipse with its own width,
        // front depth and back depth - wide flat hips, a pinched waist, a ribcage, a chest deeper in front, shoulders
        // wide and thin, sloping into the neck; the back flatter than the front
        Inst(Loft(new (float y, float rx, float zf, float zb, float zc)[]
        {
            (0.80f, 0.04f, 0.04f, 0.04f, 0.01f),
            (0.84f, 0.12f, 0.075f, 0.085f, 0.01f),   // crotch / pelvis floor
            (0.90f, 0.168f, 0.09f, 0.105f, 0.012f),  // hips at their widest, the seat behind
            (0.97f, 0.155f, 0.085f, 0.095f, 0.008f),
            (1.04f, 0.128f, 0.08f, 0.075f, 0f),      // the waist
            (1.11f, 0.128f, 0.085f, 0.075f, -0.003f),
            (1.18f, 0.142f, 0.092f, 0.08f, -0.006f), // the ribs
            (1.215f, 0.148f, 0.112f, 0.08f, -0.008f), // the bust: part of the shape, not balls on it
            (1.25f, 0.154f, 0.12f, 0.082f, -0.01f),
            (1.285f, 0.157f, 0.104f, 0.08f, -0.007f),
            (1.32f, 0.162f, 0.084f, 0.078f, -0.003f),
            (1.36f, 0.175f, 0.065f, 0.07f, 0.002f),  // the shoulders: wide and thin
            (1.40f, 0.16f, 0.055f, 0.06f, 0.004f),
            (1.43f, 0.09f, 0.045f, 0.05f, 0.006f),   // sloping into the neck
            (1.46f, 0.05f, 0.042f, 0.045f, 0.006f),
        }, 28), m, body);
        foreach (int s in new[] { -1, 1 })
        {
            Tube(body, new[] { new Vector3(s * 0.02f, 1.41f, -0.075f), new Vector3(s * 0.1f, 1.415f, -0.06f), new Vector3(s * 0.175f, 1.4f, -0.02f) }, t => 0.012f, m, 8, 6);   // collarbone
            // ---- an arm, built hanging from the shoulder pivot: upper arm, elbow pivot, forearm, an open hand, long fingers
            var arm = new Node3D { Name = s < 0 ? "ArmL" : "ArmR", Position = new Vector3(s * 0.2f, 1.37f, 0) };
            body.AddChild(arm);
            Tube(arm, new[] { new Vector3(-s * 0.03f, 0.02f, 0), new Vector3(s * 0.008f, -0.12f, 0.005f), new Vector3(s * 0.015f, -0.27f, 0) }, t => 0.046f - t * 0.016f, m, 10, 9, true);   // rooted in the shoulder
            Ball(arm, new Vector3(s * 0.015f, -0.27f, 0.004f), 0.027f, m);   // the elbow, sunk into the arm
            var fore = new Node3D { Name = "Fore", Position = new Vector3(s * 0.015f, -0.27f, 0) };
            arm.AddChild(fore);
            Tube(fore, new[] { Vector3.Zero, new Vector3(0, -0.12f, -0.005f), new Vector3(0, -0.24f, 0) }, t => 0.033f - t * 0.013f, m, 10, 8, true);
            var palm = new Vector3(0, -0.29f, 0);
            Inst(RoundBox(new Vector3(0.024f, 0.085f, 0.07f), 0.011f, 3), m, fore, palm + new Vector3(0, -0.005f, 0));   // a flat palm
            for (int f = 0; f < 4; f++)
            {
                float fz = -0.025f + f * 0.017f;
                Tube(fore, new[] { palm + new Vector3(0, -0.03f, fz), palm + new Vector3(-s * 0.006f, -0.08f, fz * 1.1f - 0.004f), palm + new Vector3(-s * 0.012f, -0.115f + Mathf.Abs(f - 1.5f) * 0.01f, fz * 1.15f - 0.012f) }, t => 0.009f - t * 0.004f, m, 8, 5);
            }
            Tube(fore, new[] { palm + new Vector3(-s * 0.012f, 0.01f, -0.03f), palm + new Vector3(-s * 0.03f, -0.04f, -0.05f) }, t => 0.009f - t * 0.003f, m, 6, 5);   // thumb
            Ball(fore, palm + new Vector3(-s * 0.01f, -0.14f, -0.01f), 0.01f, m, new Vector3(1f, 1.7f, 1f));    // a drip off the fingertips
            Ball(arm, new Vector3(s * 0.015f, -0.33f, 0.02f), 0.011f, m, new Vector3(1f, 1.6f, 1f));            // and the elbow
            arm.Rotation = new Vector3(1.25f, 0, s * 0.12f);   // the default pose: both arms reaching to take hold
            fore.Rotation = new Vector3(0.25f, 0, 0);
        }
        // ---- the head: a long neck, the face (brow, eye hollows, nose, cheekbones, lips, chin), ears under the hair
        Cyl(body, new Vector3(0, 1.505f, 0.005f), 0.042f, 0.12f, m, new Vector3(-8, 0, 0), 14, 0.038f);
        // the head, lofted: a narrow chin and jaw, cheeks, a flat-fronted face, the skull deeper behind than in front
        Inst(Loft(new (float y, float rx, float zf, float zb, float zc)[]
        {
            (1.535f, 0.012f, 0.012f, 0.012f, -0.065f),  // the point of the chin
            (1.548f, 0.03f, 0.022f, 0.03f, -0.05f),
            (1.565f, 0.05f, 0.04f, 0.05f, -0.03f),      // the jaw
            (1.59f, 0.063f, 0.068f, 0.07f, -0.012f),
            (1.62f, 0.07f, 0.085f, 0.085f, -0.004f),    // the cheekbones
            (1.65f, 0.073f, 0.087f, 0.095f, 0f),        // the brow
            (1.69f, 0.074f, 0.08f, 0.1f, 0.006f),
            (1.725f, 0.066f, 0.066f, 0.09f, 0.012f),
            (1.75f, 0.048f, 0.045f, 0.065f, 0.016f),
            (1.765f, 0.02f, 0.02f, 0.03f, 0.018f),      // the crown
        }, 24), m, body);
        Ball(body, new Vector3(0, 1.66f, -0.083f), 0.03f, m, new Vector3(2.1f, 0.35f, 0.4f));    // brow ridge
        foreach (int s in new[] { -1, 1 })
        {
            Ball(body, new Vector3(s * 0.033f, 1.645f, -0.08f), 0.017f, m, new Vector3(1.3f, 0.75f, 0.5f));   // the eyes: smooth domes, no pupils
            Ball(body, new Vector3(s * 0.086f, 1.62f, 0f), 0.018f, m, new Vector3(0.5f, 1.3f, 0.9f));        // ears
        }
        Tube(body, new[] { new Vector3(0, 1.652f, -0.088f), new Vector3(0, 1.625f, -0.097f), new Vector3(0, 1.607f, -0.104f) }, t => 0.008f + t * 0.009f, m, 8, 8);   // the nose: bridge to tip
        Ball(body, new Vector3(0, 1.58f, -0.089f), 0.0125f, m, new Vector3(2f, 0.55f, 0.7f));     // upper lip
        Ball(body, new Vector3(0, 1.569f, -0.087f), 0.0125f, m, new Vector3(1.8f, 0.6f, 0.7f));   // lower lip
        // ---- the hair: a cap over the crown, strands down her back to the hips running off into drips, two over the shoulders
        Inst(Loft(new (float y, float rx, float zf, float zb, float zc)[]
        {
            (1.6f, 0.072f, 0.03f, 0.095f, 0.012f),      // hair falling behind the ears
            (1.65f, 0.08f, 0.07f, 0.105f, 0.01f),
            (1.7f, 0.08f, 0.078f, 0.108f, 0.012f),      // the hairline across the forehead
            (1.735f, 0.072f, 0.07f, 0.098f, 0.016f),
            (1.762f, 0.052f, 0.05f, 0.072f, 0.02f),
            (1.778f, 0.02f, 0.02f, 0.03f, 0.022f),
        }, 24), m, body);
        for (int k = -5; k <= 5; k++)
        {
            float x = k * 0.019f, w = Mathf.Abs(k) * 0.008f;
            float end = 0.86f + Mathf.Abs(Mathf.Sin(k * 1.7f)) * 0.14f;
            Tube(body, new[] { new Vector3(x, 1.73f, 0.035f), new Vector3(x * 1.3f, 1.6f, 0.12f + w), new Vector3(x * 1.6f, 1.38f, 0.155f + w), new Vector3(x * 1.75f + Mathf.Sin(k) * 0.02f, 1.12f, 0.175f + w), new Vector3(x * 1.8f + Mathf.Sin(k * 2) * 0.03f, end, 0.2f + w) }, t => 0.026f - t * 0.018f, m, 22, 7);
            if (k % 2 == 0) Ball(body, new Vector3(x * 1.8f + Mathf.Sin(k * 2) * 0.03f, end - 0.04f, 0.2f + w), 0.008f, m, new Vector3(1f, 1.8f, 1f));
        }
        foreach (int s in new[] { -1, 1 })
            Tube(body, new[] { new Vector3(s * 0.075f, 1.69f, -0.02f), new Vector3(s * 0.11f, 1.52f, -0.025f), new Vector3(s * 0.125f, 1.34f, -0.075f), new Vector3(s * 0.105f, 1.16f, -0.105f) }, t => 0.026f - t * 0.017f, m, 16, 7);
    }

    /// <summary>A lofted body: rings of ellipses up the y axis, each (y, half-width, front depth (-z), back depth (+z),
    /// z of its centre), joined with smooth normals and capped at both ends. Shapes a torso or a head better than
    /// a lathe (round in section) or balls.</summary>
    public static ArrayMesh Loft(IList<(float y, float rx, float zf, float zb, float zc)> rings, int seg = 24)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(int r, int i)
        {
            var g = rings[r];
            float a = i * Mathf.Tau / seg, c = Mathf.Cos(a);
            return new Vector3(g.rx * Mathf.Sin(a), g.y, g.zc + (c >= 0 ? g.zb * c : g.zf * c));
        }
        for (int r = 0; r + 1 < rings.Count; r++)
            for (int i = 0; i < seg; i++)
            {
                var a = P(r, i); var b = P(r, i + 1); var c = P(r + 1, i + 1); var d = P(r + 1, i);
                st.SetUV(new Vector2(i / (float)seg, r / (float)rings.Count)); st.AddVertex(a);
                st.AddVertex(c); st.AddVertex(b);
                st.AddVertex(a); st.AddVertex(d); st.AddVertex(c);
            }
        foreach (var (r, up) in new[] { (0, false), (rings.Count - 1, true) })
        {
            var ctr = new Vector3(0, rings[r].y + (up ? 0.004f : -0.004f), rings[r].zc);
            for (int i = 0; i < seg; i++)
            {
                if (up) { st.AddVertex(ctr); st.AddVertex(P(r, i + 1)); st.AddVertex(P(r, i)); }
                else { st.AddVertex(ctr); st.AddVertex(P(r, i)); st.AddVertex(P(r, i + 1)); }
            }
        }
        st.Index();
        st.GenerateNormals();
        return st.Commit();
    }


    static ShaderMaterial? _water;
    /// <summary>The water-body shader: translucent, a fresnel rim and a slow travelling shimmer.</summary>
    public static ShaderMaterial WaterBody()
    {
        if (_water != null) return _water;
        var sh = new Shader
        {
            Code = @"shader_type spatial;
render_mode blend_mix, cull_back, depth_draw_opaque, specular_schlick_ggx;
uniform float alpha = 0.55;
void fragment() {
    float f = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.5);
    float s = sin(VERTEX.y * 18.0 + TIME * 3.0 + VERTEX.x * 9.0) * 0.5 + 0.5;
    ALBEDO = mix(vec3(0.16, 0.34, 0.4), vec3(0.55, 0.8, 0.85), f * 0.8 + s * 0.12);
    ROUGHNESS = 0.08;
    SPECULAR = 0.8;
    ALPHA = clamp(alpha * (0.45 + f * 0.9), 0.0, 1.0);
}",
        };
        _water = new ShaderMaterial { Shader = sh };
        return _water;
    }

    /// <summary>A silica gel desiccant pack: a white sachet with blue print, ~9 x 6 cm.</summary>
    static void Silica054(Node3D r)
    {
        Inst(RoundBox(new Vector3(0.06f, 0.012f, 0.09f), 0.005f), Solid(new Color(0.95f, 0.95f, 0.93f), 0.85f), r, new Vector3(0, 0.006f, 0));
        Box(r, new Vector3(0, 0.0122f, -0.01f), new Vector3(0.04f, 0.0008f, 0.03f), Solid(new Color(0.2f, 0.35f, 0.7f), 0.7f));
        Box(r, new Vector3(0, 0.0122f, 0.025f), new Vector3(0.045f, 0.0008f, 0.008f), Solid(new Color(0.75f, 0.12f, 0.1f), 0.7f));
    }

    // ---------------------------------------------------------------- SCP-055

    /// <summary>A rubber door wedge, ~13 cm.</summary>
    static void Wedge055(Node3D r)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] p = { new(-0.03f, 0, -0.065f), new(0.03f, 0, -0.065f), new(0.03f, 0, 0.065f), new(-0.03f, 0, 0.065f), new(-0.03f, 0.035f, 0.065f), new(0.03f, 0.035f, 0.065f) };
        void T(int a, int b, int c) { var n = (p[b] - p[a]).Cross(p[c] - p[a]).Normalized(); foreach (int i in new[] { a, b, c }) { st.SetNormal(n); st.AddVertex(p[i]); } }
        T(0, 2, 1); T(0, 3, 2);         // bottom
        T(0, 1, 5); T(0, 5, 4);         // slope
        T(3, 4, 5); T(3, 5, 2);         // back
        T(0, 4, 3); T(1, 2, 5);         // sides
        Inst(st.Commit(), Solid(new Color(0.55f, 0.18f, 0.08f), 0.85f), r);
    }

    // ---------------------------------------------------------------- SCP-058

    /// <summary>SCP-058 (user 2026-12-14: "model scp-058 more"): a bovine heart ~1.3 m long - a lofted, tilted cone, the apex
    /// down and forward, the coronary vessels and their fat running down its grooves, two wrinkled atria and the great
    /// vessels cut off at the top - on four ringed tentacle legs ending in hooked claws ("Leg0".."Leg3", each swinging about
    /// x at its root), two long barbed whips ("Whip0","Whip1") and a scorpion's tail ("Stinger") curling over the back to a
    /// venom bulb and a hooked black barb. Origin on the floor under it; faces -z.</summary>
    static void Heart058(Node3D r)
    {
        var flesh = Tex("flesh.png", 1.4f, 0.3f, 0, new Color(0.72f, 0.28f, 0.27f));
        var fleshD = Tex("flesh.png", 1.4f, 0.35f, 0, new Color(0.42f, 0.12f, 0.12f));
        var vein = Solid(new Color(0.28f, 0.07f, 0.12f), 0.25f);
        var artery = Solid(new Color(0.62f, 0.16f, 0.14f), 0.3f);
        var fat = Solid(new Color(0.86f, 0.78f, 0.52f), 0.35f);
        var vessel = Solid(new Color(0.78f, 0.55f, 0.5f), 0.4f);
        var lumen = Solid(new Color(0.12f, 0.02f, 0.03f), 0.3f);
        var tent = Tex("flesh.png", 3f, 0.35f, 0, new Color(0.35f, 0.13f, 0.15f));
        var tentD = Solid(new Color(0.2f, 0.06f, 0.08f), 0.4f);
        var black = Solid(new Color(0.04f, 0.03f, 0.03f), 0.2f);
        var body = new Node3D { Name = "Body", Position = new Vector3(0, 1.0f, 0) };
        r.AddChild(body);
        // ---- the heart itself, tipped so the apex points down, forward and a little left
        var heart = new Node3D { Rotation = new Vector3(0.22f, 0, -0.2f) };
        body.AddChild(heart);
        var rings = new (float y, float rx, float zf, float zb, float zc)[]
        {
            (-0.72f, 0.02f, 0.02f, 0.02f, -0.06f),
            (-0.64f, 0.15f, 0.14f, 0.13f, -0.05f),
            (-0.48f, 0.31f, 0.28f, 0.26f, -0.03f),
            (-0.28f, 0.44f, 0.39f, 0.37f, -0.01f),
            (-0.06f, 0.52f, 0.46f, 0.44f, 0.01f),
            (0.14f, 0.55f, 0.49f, 0.47f, 0.02f),
            (0.3f, 0.51f, 0.45f, 0.45f, 0.03f),
            (0.42f, 0.41f, 0.35f, 0.38f, 0.04f),
            (0.5f, 0.24f, 0.2f, 0.22f, 0.05f),
            (0.54f, 0.05f, 0.05f, 0.05f, 0.05f),
        };
        Inst(Loft(rings, 28), flesh, heart);
        // a point on the heart's surface at height y, angle a (0 = straight back, pi = the front), pushed out a little
        Vector3 Surf(float y, float a, float out_ = 0.012f)
        {
            int i = 0;
            while (i < rings.Length - 2 && rings[i + 1].y < y) i++;
            var (g0, g1) = (rings[i], rings[i + 1]);
            float t = Mathf.Clamp((y - g0.y) / (g1.y - g0.y), 0, 1);
            float rx = Mathf.Lerp(g0.rx, g1.rx, t) + out_, zf = Mathf.Lerp(g0.zf, g1.zf, t) + out_, zb = Mathf.Lerp(g0.zb, g1.zb, t) + out_, zc = Mathf.Lerp(g0.zc, g1.zc, t);
            float c = Mathf.Cos(a);
            return new Vector3(rx * Mathf.Sin(a), y, zc + (c >= 0 ? zb * c : zf * c));
        }
        // the grooves: the front one (anterior interventricular) and the one round the base (coronary), fat laid in them,
        // the arteries in the fat and veins alongside, branching off down the ventricles
        Vector3[] Groove(float y0, float y1, float a0, float a1, int n, float o) { var l = new Vector3[n]; for (int k = 0; k < n; k++) { float t = k / (n - 1f); l[k] = Surf(Mathf.Lerp(y0, y1, t), Mathf.Lerp(a0, a1, t), o); } return l; }
        Tube(heart, Groove(0.36f, -0.62f, Mathf.Pi + 0.35f, Mathf.Pi - 0.15f, 9, 0.006f), t => 0.045f - t * 0.03f, fat, 24, 8);
        Tube(heart, Groove(0.36f, -0.6f, Mathf.Pi + 0.35f, Mathf.Pi - 0.15f, 9, 0.03f), t => 0.019f - t * 0.012f, artery, 24, 6);
        Tube(heart, Groove(0.34f, -0.58f, Mathf.Pi + 0.45f, Mathf.Pi - 0.05f, 9, 0.028f), t => 0.014f - t * 0.009f, vein, 24, 6);
        var round = new Vector3[17];
        for (int k = 0; k < 17; k++) round[k] = Surf(0.34f, Mathf.Pi * 0.15f + k * Mathf.Pi * 1.7f / 16, 0.01f);
        Tube(heart, round, _ => 0.04f, fat, 40, 8);
        for (int k = 0; k < 17; k++) round[k] = Surf(0.34f, Mathf.Pi * 0.15f + k * Mathf.Pi * 1.7f / 16, 0.035f);
        Tube(heart, round, _ => 0.017f, artery, 40, 6);
        for (int b = 0; b < 7; b++)   // branches down the sides
        {
            float a = Mathf.Pi * 0.3f + b * 0.24f * Mathf.Pi, y0 = 0.3f - (b % 2) * 0.12f;
            Tube(heart, Groove(y0, y0 - 0.45f - (b % 3) * 0.08f, a, a + (b % 2 == 0 ? 0.25f : -0.2f), 6, 0.016f), t => 0.011f - t * 0.008f, b % 2 == 0 ? artery : vein, 16, 5);
        }
        // the atria: wrinkled, darker lobes either side at the top, the auricle flaps hanging forward
        foreach (int sx in new[] { -1, 1 })
        {
            BallHi(heart, new Vector3(sx * 0.27f, 0.47f, 0.12f), 0.24f, fleshD, new Vector3(1.05f, 0.62f, 0.95f));
            for (int k = 0; k < 4; k++)
                Ball(heart, new Vector3(sx * (0.36f + k * 0.035f), 0.45f - k * 0.035f, -0.12f - k * 0.03f), 0.085f - k * 0.012f, fleshD, new Vector3(1.2f, 0.5f, 1f));
        }
        // ---- the great vessels, cut off: the aortic arch, the pulmonary trunk, the venae cavae - pale walls, dark inside
        void Vessel(Vector3[] path, float rad)
        {
            Tube(heart, path, _ => rad, vessel, 20, 12);
            var end = path[^1]; var dir = (path[^1] - path[^2]).Normalized();
            var cap = Inst(new CylinderMesh { TopRadius = rad * 0.72f, BottomRadius = rad * 0.72f, Height = 0.012f, RadialSegments = 12 }, lumen, heart, end + dir * 0.002f);
            cap.Basis = new Basis(new Quaternion(Vector3.Up, dir));
            var rim = Inst(new TorusMesh { InnerRadius = rad * 0.72f, OuterRadius = rad * 1.02f, Rings = 16, RingSegments = 6 }, vessel, heart, end);
            rim.Basis = new Basis(new Quaternion(Vector3.Up, dir));
        }
        Vessel(new[] { new Vector3(0.04f, 0.44f, -0.02f), new Vector3(0.06f, 0.72f, -0.06f), new Vector3(-0.04f, 0.9f, 0.06f), new Vector3(-0.16f, 0.86f, 0.22f), new Vector3(-0.2f, 0.7f, 0.32f) }, 0.105f);   // the aortic arch
        Tube(heart, new[] { new Vector3(-0.02f, 0.86f, 0.08f), new Vector3(0.02f, 1.02f, 0.1f) }, _ => 0.03f, vessel, 4, 8);   // a branch off the arch
        Vessel(new[] { new Vector3(-0.12f, 0.44f, -0.22f), new Vector3(-0.15f, 0.68f, -0.28f), new Vector3(-0.3f, 0.8f, -0.16f) }, 0.09f);   // the pulmonary trunk
        Vessel(new[] { new Vector3(0.3f, 0.5f, 0.22f), new Vector3(0.33f, 0.74f, 0.26f), new Vector3(0.34f, 0.9f, 0.3f) }, 0.075f);       // the cava
        Vessel(new[] { new Vector3(0.24f, 0.4f, 0.36f), new Vector3(0.28f, 0.33f, 0.56f) }, 0.065f);
        Ball(heart, new Vector3(0, 0.46f, 0.04f), 0.3f, fat, new Vector3(1.15f, 0.3f, 1.2f));   // the fat cap round the base
        // veins over everything, wandering down from the base
        for (int i = 0; i < 6; i++)
        {
            float a = i * 1.05f;
            Tube(body, Wander(new Vector3(Mathf.Cos(a) * 0.32f, 0.33f, Mathf.Sin(a) * 0.42f), new Vector3(Mathf.Cos(a) * 0.4f, -0.7f, Mathf.Sin(a) * 0.4f).Normalized(), 0.75f, 5, 0.05f, 58 + i), t => 0.016f - t * 0.01f, vein, 14, 6);
        }
        // a ringed, segmented tentacle: the radius pulses along it
        System.Func<float, float> Ringed(float r0, float r1, float rings_) => t => Mathf.Lerp(r0, r1, t) * (1 + 0.13f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * rings_ * Mathf.Pi)), 3));
        // ---- four legs, each ending in a hooked claw
        for (int i = 0; i < 4; i++)
        {
            float sx = i % 2 == 0 ? -1 : 1, sz = i < 2 ? -1 : 1;
            var leg = new Node3D { Name = $"Leg{i}", Position = new Vector3(sx * 0.4f, 0.9f, sz * 0.45f) };
            r.AddChild(leg);
            var lp = new[] { Vector3.Zero, new Vector3(sx * 0.4f, 0.12f, sz * 0.15f), new Vector3(sx * 0.62f, -0.38f, sz * 0.25f), new Vector3(sx * 0.6f, -0.86f, sz * 0.3f) };
            Tube(leg, lp, Ringed(0.115f, 0.04f, 9), tent, 36, 12, true);
            Tube(leg, new[] { lp[3], lp[3] + new Vector3(sx * 0.02f, -0.05f, -sz * 0.02f), lp[3] + new Vector3(sx * 0.07f, -0.08f, -sz * 0.06f) }, t => 0.035f * (1 - t) + 0.002f, black, 10, 8);   // the claw
            for (int k = 1; k <= 4; k++)   // suckers along the underside
                Ball(leg, lp[1].Lerp(lp[2], k / 5f) + new Vector3(0, -0.075f, 0), 0.025f, tentD, new Vector3(1, 0.45f, 1));
        }
        // ---- the whips, at rest coiled forward, barbs toward the tips
        for (int i = 0; i < 2; i++)
        {
            float sx = i == 0 ? -1 : 1;
            var w = new Node3D { Name = $"Whip{i}", Position = new Vector3(sx * 0.3f, 1.1f, -0.55f) };
            r.AddChild(w);
            var wp = new[] { Vector3.Zero, new Vector3(sx * 0.2f, 0.1f, -0.5f), new Vector3(sx * 0.1f, -0.2f, -1.2f), new Vector3(sx * 0.15f, -0.5f, -1.9f), new Vector3(sx * 0.1f, -0.75f, -2.6f) };
            Tube(w, wp, Ringed(0.075f, 0.012f, 16), tent, 48, 8, true);
            for (int k = 0; k < 5; k++)
            {
                var at = wp[3].Lerp(wp[4], k / 5f);
                Cyl(w, at + new Vector3(sx * 0.02f, 0.02f, 0), 0.006f, 0.06f, black, new Vector3(-50, 0, sx * -40), 6, 0.001f);
            }
        }
        // ---- the stinger: a segmented tail up over the back, a venom bulb, a hooked black barb
        var st = new Node3D { Name = "Stinger", Position = new Vector3(0, 1.4f, 0.55f) };
        r.AddChild(st);
        var pts = new[] { Vector3.Zero, new Vector3(0, 0.5f, 0.3f), new Vector3(0, 1.0f, 0.1f), new Vector3(0, 1.15f, -0.4f), new Vector3(0, 0.98f, -0.7f) };
        Tube(st, pts, Ringed(0.1f, 0.045f, 8), tent, 48, 12, true);
        for (int k = 1; k < 8; k++) Torus(st, pts[0].Lerp(pts[^1], k / 8f) + new Vector3(0, Mathf.Sin(k / 8f * Mathf.Pi) * 0.45f, 0), 0.085f - k * 0.005f, 0.014f, fleshD, new Vector3(30 + k * 15, 0, 0));
        BallHi(st, new Vector3(0, 0.9f, -0.78f), 0.075f, Solid(new Color(0.45f, 0.14f, 0.2f), 0.15f), new Vector3(0.9f, 0.85f, 1.25f));   // the venom bulb
        Tube(st, new[] { new Vector3(0, 0.88f, -0.84f), new Vector3(0, 0.82f, -0.94f), new Vector3(0, 0.7f, -0.98f), new Vector3(0, 0.6f, -0.93f) }, t => 0.035f * (1 - t) + 0.002f, black, 16, 10);   // the barb
    }

    // ---------------------------------------------------------------- SCP-059

    /// <summary>SCP-059's graded-Z box: lead outside, a tin and copper rim, a small leaded-glass port in the lid through which
    /// the mineral glows blue. "Glow" is the crystal cluster (the module brightens it). 0.6 m cube on a steel stand.</summary>
    static void Box059(Node3D r)
    {
        var lead = Solid(new Color(0.36f, 0.37f, 0.4f), 0.6f, 0.4f);
        var copper = Steel(new Color(0.72f, 0.42f, 0.28f));
        var steel = Steel(new Color(0.5f, 0.51f, 0.53f));
        foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Box(r, new Vector3(sx * 0.28f, 0.3f, sz * 0.28f), new Vector3(0.05f, 0.6f, 0.05f), steel);
        Box(r, new Vector3(0, 0.62f, 0), new Vector3(0.64f, 0.04f, 0.64f), steel);
        Box(r, new Vector3(0, 0.94f, 0), new Vector3(0.6f, 0.6f, 0.6f), lead);
        Box(r, new Vector3(0, 1.25f, 0), new Vector3(0.62f, 0.025f, 0.62f), copper);
        Box(r, new Vector3(0, 1.275f, 0), new Vector3(0.58f, 0.025f, 0.58f), lead);
        // the port, the mineral seen through it
        Box(r, new Vector3(0, 1.29f, 0), new Vector3(0.2f, 0.006f, 0.2f), new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.75f, 0.9f, 0.35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f });
        var glow = new Node3D { Name = "Glow", Position = new Vector3(0, 1.2f, 0) };
        r.AddChild(glow);
        var crystal = Glow(new Color(0.35f, 0.6f, 1f), 3f);
        for (int i = 0; i < 7; i++)
        {
            float a = i * 0.9f;
            Inst(Shard(0.02f, 0.1f + (i % 3) * 0.03f), crystal, glow, new Vector3(Mathf.Cos(a) * 0.04f, 0, Mathf.Sin(a) * 0.04f), new Vector3(Mathf.Cos(a) * 25, 0, Mathf.Sin(a) * 25));
        }
        // the radiation trefoil plate on the front
        Box(r, new Vector3(0, 0.95f, -0.3015f), new Vector3(0.22f, 0.22f, 0.004f), Solid(new Color(0.9f, 0.78f, 0.1f), 0.6f));
        Cyl(r, new Vector3(0, 0.95f, -0.3045f), 0.03f, 0.005f, Solid(new Color(0.05f, 0.05f, 0.05f), 0.6f), new Vector3(90, 0, 0), 16);
        for (int k = 0; k < 3; k++)
        {
            float a = Mathf.DegToRad(90 + k * 120);
            Box(r, new Vector3(Mathf.Cos(a) * 0.065f, 0.95f + Mathf.Sin(a) * 0.065f, -0.3045f), new Vector3(0.06f, 0.06f, 0.0042f), Solid(new Color(0.05f, 0.05f, 0.05f), 0.6f), new Vector3(0, 0, Mathf.RadToDeg(a) + 45));
        }
    }

    /// <summary>A fungicide sprayer: a white pressure canister with a hose and wand (an item, ~40 cm).</summary>
    static void Spray059(Node3D r)
    {
        var white = Solid(new Color(0.92f, 0.92f, 0.9f), 0.6f);
        var green = Solid(new Color(0.2f, 0.55f, 0.25f), 0.6f);
        var black = Solid(new Color(0.08f, 0.08f, 0.08f), 0.7f);
        Cyl(r, new Vector3(0, 0.07f, 0.06f), 0.065f, 0.14f, white, new Vector3(90, 0, 0), 18);
        Box(r, new Vector3(0, 0.07f, 0.06f), new Vector3(0.132f, 0.05f, 0.08f), green);
        Cyl(r, new Vector3(0, 0.07f, -0.02f), 0.02f, 0.03f, black, new Vector3(90, 0, 0), 10);
        Tube(r, new[] { new Vector3(0, 0.07f, -0.035f), new Vector3(0.03f, 0.03f, -0.08f), new Vector3(0.02f, 0.02f, -0.2f) }, _ => 0.008f, black, 12, 6);
        Cyl(r, new Vector3(0.02f, 0.02f, -0.27f), 0.007f, 0.14f, Steel(new Color(0.7f, 0.7f, 0.72f)), new Vector3(90, 0, 0), 8);
    }

    // ---------------------------------------------------------------- SCP-060

    /// <summary>SCP-060-Alpha: a charred human skeleton, ~1.8 m, its bones glowing at the cracks. Named joints for the
    /// module's run cycle: "Hips" (the whole upper body hangs off it), "ArmL"/"ArmR" (shoulders), "LegL"/"LegR" (hips),
    /// "KneeL"/"KneeR" under them, "Head". Faces -z; origin between the feet.</summary>
    /// <summary>SCP-060-Alpha (user 2026-12-14: "model scp-060 more"): a charred human skeleton, embers glowing in the
    /// joints and between the ribs. Pivots for the run: "Hips" (0.98 m) > "Spine" (leans and twists) > "Head", "ArmL"/
    /// "ArmR" > "ElbowL"/"ElbowR"; "LegL"/"LegR" > "KneeL"/"KneeR" > "FootL"/"FootR". Faces -z.</summary>
    static void Skeleton060(Node3D r)
    {
        var bone = Tex("bone.png", 1f, 0.75f, 0, new Color(0.3f, 0.24f, 0.19f));
        var black = Solid(new Color(0.07f, 0.05f, 0.04f), 0.95f);
        var ember = Glow(new Color(1f, 0.45f, 0.1f), 2.5f);
        // a long bone: a shaft swelling to knobbed ends
        void Long(Node3D n, Vector3 a, Vector3 b, float r0)
        {
            Tube(n, new[] { a, a.Lerp(b, 0.15f), a.Lerp(b, 0.5f), a.Lerp(b, 0.85f), b }, t => r0 * (0.75f + 0.55f * Mathf.Pow(Mathf.Abs(t - 0.5f) * 2, 3)), bone, 12, 8, true);
        }
        var hips = new Node3D { Name = "Hips", Position = new Vector3(0, 0.98f, 0) };
        r.AddChild(hips);
        // ---- the pelvis: two flared iliac blades, the sacrum between them, the pubic arch in front, hip sockets
        foreach (int s in new[] { -1, 1 })
        {
            var blade = new List<Vector3>();
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f, a = Mathf.Lerp(-0.3f, 2.2f, t);
                blade.Add(new Vector3(s * (0.06f + 0.085f * Mathf.Sin(a * 0.7f + 0.3f)), 0.02f + 0.1f * Mathf.Sin(t * Mathf.Pi), 0.05f - 0.13f * t));
            }
            Tube(hips, blade, t => 0.014f + 0.01f * Mathf.Sin(t * Mathf.Pi), bone, 20, 6);   // the iliac crest
            Inst(RoundBox(new Vector3(0.012f, 0.1f, 0.1f), 0.005f, 2), bone, hips, new Vector3(s * 0.095f, 0.04f, -0.01f), new Vector3(0, s * 25, s * -12));   // the blade itself
            Tube(hips, new[] { new Vector3(s * 0.09f, -0.03f, -0.02f), new Vector3(s * 0.06f, -0.08f, -0.07f), new Vector3(s * 0.015f, -0.07f, -0.1f) }, _ => 0.013f, bone, 10, 6);   // the pubic arch
            Ball(hips, new Vector3(s * 0.1f, -0.02f, -0.005f), 0.03f, black);   // the hip socket, dark
        }
        Tube(hips, new[] { new Vector3(0, 0.08f, 0.06f), new Vector3(0, 0.0f, 0.075f), new Vector3(0, -0.08f, 0.06f) }, t => 0.035f - t * 0.02f, bone, 10, 8);   // the sacrum
        // ---- the lumbar spine: five vertebrae, bodies and spines, glowing between
        for (int k = 0; k < 5; k++)
        {
            var c = new Vector3(0, 0.12f + k * 0.045f, 0.04f - k * 0.004f);
            Cyl(hips, c, 0.024f, 0.03f, bone, null, 10);
            Box(hips, c + new Vector3(0, 0, 0.035f), new Vector3(0.014f, 0.02f, 0.04f), bone);
            Ball(hips, c + new Vector3(0, 0.022f, 0), 0.016f, ember, new Vector3(1.3f, 0.4f, 1.3f));
        }
        // ---- the upper body: leans and twists as it runs
        var spine = new Node3D { Name = "Spine", Position = new Vector3(0, 0.34f, 0.02f) };
        hips.AddChild(spine);
        for (int k = 0; k < 10; k++)   // thoracic vertebrae, curving back
        {
            var c = new Vector3(0, k * 0.032f, 0.03f + Mathf.Sin(k / 9f * Mathf.Pi) * 0.025f);
            Cyl(spine, c, 0.019f, 0.024f, bone, null, 8);
            Box(spine, c + new Vector3(0, -0.006f, 0.03f), new Vector3(0.012f, 0.016f, 0.035f), bone, new Vector3(-25, 0, 0));
        }
        // the ribs: ten pairs, out from the spine, round and forward to the sternum, the lower ones shorter
        for (int k = 0; k < 10; k++)
        {
            float y = 0.27f - k * 0.024f, w = 0.075f + 0.06f * Mathf.Sin((k + 2) / 12f * Mathf.Pi), d = 0.1f + 0.03f * Mathf.Sin((k + 1) / 11f * Mathf.Pi);
            bool floating = k >= 8;
            foreach (int s in new[] { -1, 1 })
            {
                var pts = new List<Vector3> { new(s * 0.02f, y, 0.05f), new(s * w * 0.8f, y + 0.005f, 0.05f), new(s * w, y - 0.02f, -0.01f), new(s * w * 0.85f, y - 0.045f, -d * 0.7f) };
                if (!floating) pts.Add(new(s * 0.025f, y - 0.03f, -d));
                Tube(spine, pts, t => 0.008f, bone, 14, 5);
            }
            if (k % 2 == 1) Ball(spine, new Vector3(0, y, -0.02f), 0.03f, ember, new Vector3(2.2f, 0.4f, 1.6f));   // the fire inside
        }
        Inst(RoundBox(new Vector3(0.035f, 0.17f, 0.014f), 0.006f, 2), bone, spine, new Vector3(0, 0.19f, -0.115f), new Vector3(-8, 0, 0));   // the sternum
        foreach (int s in new[] { -1, 1 })
        {
            Tube(spine, new[] { new Vector3(s * 0.02f, 0.3f, -0.1f), new Vector3(s * 0.09f, 0.315f, -0.07f), new Vector3(s * 0.165f, 0.31f, -0.01f) }, _ => 0.009f, bone, 8, 6);   // the collarbone
            Inst(RoundBox(new Vector3(0.1f, 0.13f, 0.01f), 0.01f, 2), bone, spine, new Vector3(s * 0.1f, 0.23f, 0.085f), new Vector3(8, s * -20, s * 8));   // the shoulder blade
        }
        // ---- the head: a lofted skull, dark sockets with embers in them, the nose hole, cheekbones, teeth, the jaw
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 0.34f, 0.0f) };
        spine.AddChild(head);
        for (int k = 0; k < 3; k++) Cyl(head, new Vector3(0, 0.015f + k * 0.022f, 0.01f), 0.016f, 0.018f, bone, null, 8);   // the neck
        Inst(Loft(new (float y, float rx, float zf, float zb, float zc)[]
        {
            (0.075f, 0.035f, 0.04f, 0.04f, -0.01f),
            (0.095f, 0.058f, 0.07f, 0.06f, -0.005f),   // the cheekbones / upper jaw
            (0.125f, 0.065f, 0.085f, 0.085f, 0f),
            (0.16f, 0.072f, 0.09f, 0.1f, 0.005f),      // the brow
            (0.2f, 0.074f, 0.085f, 0.105f, 0.012f),
            (0.235f, 0.066f, 0.07f, 0.095f, 0.016f),
            (0.26f, 0.045f, 0.045f, 0.065f, 0.018f),
            (0.272f, 0.015f, 0.015f, 0.02f, 0.02f),
        }, 22), bone, head);
        foreach (int s in new[] { -1, 1 })
        {
            Ball(head, new Vector3(s * 0.03f, 0.145f, -0.078f), 0.022f, black, new Vector3(1.1f, 1f, 0.7f));   // the socket
            Ball(head, new Vector3(s * 0.03f, 0.145f, -0.074f), 0.009f, ember);                                // the ember in it
            Tube(head, new[] { new Vector3(s * 0.045f, 0.12f, -0.07f), new Vector3(s * 0.07f, 0.12f, -0.02f), new Vector3(s * 0.065f, 0.11f, 0.02f) }, _ => 0.008f, bone, 8, 5);   // the cheekbone arch
        }
        Box(head, new Vector3(0, 0.113f, -0.086f), new Vector3(0.018f, 0.026f, 0.008f), black, new Vector3(-10, 0, 0));   // the nose hole
        for (int t = -3; t <= 3; t++) Box(head, new Vector3(t * 0.009f, 0.083f, -0.083f + Mathf.Abs(t) * 0.004f), new Vector3(0.007f, 0.013f, 0.007f), Solid(new Color(0.62f, 0.55f, 0.42f), 0.6f));   // upper teeth
        // the jaw, hanging a little open
        var jaw = new Node3D { Position = new Vector3(0, 0.085f, 0.02f), Rotation = new Vector3(0.18f, 0, 0) };
        head.AddChild(jaw);
        Tube(jaw, new[] { new Vector3(-0.055f, 0.0f, 0.0f), new Vector3(-0.05f, -0.035f, -0.04f), new Vector3(-0.025f, -0.045f, -0.085f), new Vector3(0, -0.047f, -0.095f), new Vector3(0.025f, -0.045f, -0.085f), new Vector3(0.05f, -0.035f, -0.04f), new Vector3(0.055f, 0.0f, 0.0f) }, _ => 0.009f, bone, 24, 6);
        for (int t = -3; t <= 3; t++) Box(jaw, new Vector3(t * 0.009f, -0.033f, -0.088f + Mathf.Abs(t) * 0.004f), new Vector3(0.007f, 0.012f, 0.007f), Solid(new Color(0.62f, 0.55f, 0.42f), 0.6f));
        // ---- the arms: shoulder pivot, upper arm, elbow pivot, the two forearm bones, the hand
        foreach (var (nm, en, s) in new[] { ("ArmL", "ElbowL", -1), ("ArmR", "ElbowR", 1) })
        {
            var arm = new Node3D { Name = nm, Position = new Vector3(s * 0.175f, 0.3f, -0.005f) };
            spine.AddChild(arm);
            Ball(arm, Vector3.Zero, 0.026f, bone);
            Long(arm, new Vector3(0, -0.01f, 0), new Vector3(0, -0.28f, 0), 0.016f);
            var elbow = new Node3D { Name = en, Position = new Vector3(0, -0.29f, 0) };
            arm.AddChild(elbow);
            Ball(elbow, Vector3.Zero, 0.02f, ember);
            Long(elbow, new Vector3(s * 0.008f, -0.01f, 0.01f), new Vector3(s * 0.012f, -0.25f, 0), 0.011f);   // the ulna
            Long(elbow, new Vector3(-s * 0.008f, -0.015f, -0.005f), new Vector3(-s * 0.004f, -0.25f, -0.01f), 0.01f);   // the radius
            var hand = new Vector3(0, -0.27f, -0.005f);
            Inst(RoundBox(new Vector3(0.012f, 0.03f, 0.045f), 0.005f, 2), bone, elbow, hand);   // the wrist
            for (int f = 0; f < 4; f++)   // the fingers, hooked to grab
            {
                float fz = -0.018f + f * 0.012f;
                Tube(elbow, new[] { hand + new Vector3(0, -0.015f, fz), hand + new Vector3(0, -0.06f, fz * 1.2f), hand + new Vector3(-s * 0.005f, -0.095f + Mathf.Abs(f - 1.5f) * 0.006f, fz * 1.25f - 0.012f), hand + new Vector3(-s * 0.01f, -0.11f, fz * 1.25f - 0.035f) }, _ => 0.0045f, bone, 10, 5);
            }
            Tube(elbow, new[] { hand + new Vector3(-s * 0.006f, -0.005f, -0.025f), hand + new Vector3(-s * 0.018f, -0.035f, -0.045f), hand + new Vector3(-s * 0.02f, -0.06f, -0.05f) }, _ => 0.005f, bone, 8, 5);   // the thumb
            arm.Rotation = new Vector3(0, 0, s * 0.08f);
        }
        // ---- the legs: hip pivot, thigh bone, knee pivot (kneecap, shin and calf bones), foot pivot (ankle, foot, toes)
        foreach (var (nm, kn, fn, s) in new[] { ("LegL", "KneeL", "FootL", -1), ("LegR", "KneeR", "FootR", 1) })
        {
            var leg = new Node3D { Name = nm, Position = new Vector3(s * 0.1f, 0.96f, 0) };
            r.AddChild(leg);
            Ball(leg, new Vector3(-s * 0.015f, 0.01f, 0), 0.026f, bone);   // the head of the femur in its socket
            Long(leg, new Vector3(-s * 0.005f, -0.01f, 0), new Vector3(s * 0.01f, -0.44f, 0), 0.019f);
            var knee = new Node3D { Name = kn, Position = new Vector3(s * 0.01f, -0.45f, 0) };
            leg.AddChild(knee);
            Ball(knee, Vector3.Zero, 0.024f, ember);
            Ball(knee, new Vector3(0, 0.005f, -0.03f), 0.018f, bone, new Vector3(1f, 1.2f, 0.6f));   // the kneecap
            Long(knee, new Vector3(0, -0.01f, -0.005f), new Vector3(0, -0.41f, 0), 0.016f);          // the shin bone
            Long(knee, new Vector3(s * 0.025f, -0.03f, 0.01f), new Vector3(s * 0.022f, -0.4f, 0.005f), 0.007f);   // the fibula
            var foot = new Node3D { Name = fn, Position = new Vector3(0, -0.42f, 0) };
            knee.AddChild(foot);
            Ball(foot, Vector3.Zero, 0.02f, bone);
            Inst(RoundBox(new Vector3(0.05f, 0.04f, 0.07f), 0.012f, 2), bone, foot, new Vector3(0, -0.04f, 0.015f));   // the heel and ankle bones
            for (int t = 0; t < 5; t++)   // metatarsals and toes
            {
                float x = (t - 2) * 0.011f;
                Tube(foot, new[] { new Vector3(x * 0.6f, -0.035f, -0.02f), new Vector3(x, -0.05f, -0.09f), new Vector3(x * 1.1f, -0.058f, -0.13f + Mathf.Abs(t - 1) * 0.006f) }, _ => 0.0055f, bone, 8, 5);
            }
        }
    }

    /// <summary>SCP-060's sample: a 1 kg length of oak log, ~30 cm, bark on, the cut ends pale and ringed.</summary>
    static void Log060(Node3D r)
    {
        var bark = AnnexKit.Mat("tree1.jpg");
        var end = Solid(new Color(0.72f, 0.58f, 0.4f), 0.9f);
        Cyl(r, new Vector3(0, 0.055f, 0), 0.055f, 0.3f, bark, new Vector3(90, 0, 0), 14);
        foreach (int s in new[] { -1, 1 })
        {
            Cyl(r, new Vector3(0, 0.055f, s * 0.151f), 0.05f, 0.004f, end, new Vector3(90, 0, 0), 14);
            Torus(r, new Vector3(0, 0.055f, s * 0.1535f), 0.025f, 0.0015f, Solid(new Color(0.55f, 0.42f, 0.28f), 0.9f), new Vector3(90, 0, 0));
        }
        Cyl(r, new Vector3(0.03f, 0.09f, 0.05f), 0.012f, 0.05f, bark, new Vector3(0, 0, -50), 8);   // a stub of branch
    }

    /// <summary>A red fire extinguisher (CO2), ~55 cm, with its black horn (an item, and a wall prop).</summary>
    /// <summary>SCP-058's audio station: a 1970s reel-to-reel recorder (~42 x 30 cm) with two reels ("ReelL"/"ReelR", spun
    /// by the module), heads and capstan, VU meters, knobs and piano keys; a pair of headphones lying beside it, their cord
    /// running to the jack. Front at -z; origin on the desk top.</summary>
    static void Reel058(Node3D r)
    {
        var body = Solid(new Color(0.22f, 0.2f, 0.18f), 0.55f, 0.3f);
        var alu = Steel(new Color(0.78f, 0.78f, 0.76f));
        var dark = Solid(new Color(0.05f, 0.05f, 0.05f), 0.6f);
        var tape = Solid(new Color(0.3f, 0.18f, 0.1f), 0.35f);
        var reelM = Solid(new Color(0.55f, 0.6f, 0.65f), 0.25f, 0.6f);
        var cream = Solid(new Color(0.95f, 0.9f, 0.72f), 0.6f, 0, 0.4f);
        var pad = Solid(new Color(0.08f, 0.07f, 0.07f), 0.85f);
        // the cabinet, its brushed deck plate and wooden end cheeks
        Inst(RoundBox(new Vector3(0.42f, 0.22f, 0.3f), 0.01f), body, r, new Vector3(0, 0.11f, 0));
        Box(r, new Vector3(0, 0.2215f, 0.01f), new Vector3(0.39f, 0.003f, 0.26f), alu);
        foreach (int s in new[] { -1, 1 }) Box(r, new Vector3(s * 0.216f, 0.11f, 0), new Vector3(0.012f, 0.215f, 0.29f), Solid(new Color(0.4f, 0.24f, 0.12f), 0.6f));
        // the reels: two flanges with cut-outs, the tape pack between them, a hub with its lock
        foreach (var (nm, x, full) in new[] { ("ReelL", -0.1f, 0.06f), ("ReelR", 0.1f, 0.035f) })
        {
            var reel = new Node3D { Name = nm, Position = new Vector3(x, 0.224f, 0.03f) };
            r.AddChild(reel);
            Cyl(reel, new Vector3(0, 0.002f, 0), 0.075f, 0.002f, reelM, null, 28);
            Cyl(reel, new Vector3(0, 0.022f, 0), 0.075f, 0.002f, reelM, null, 28);
            Cyl(reel, new Vector3(0, 0.012f, 0), full, 0.017f, tape, null, 24);
            Cyl(reel, new Vector3(0, 0.014f, 0), 0.014f, 0.03f, alu, null, 12);
            for (int k = 0; k < 3; k++)   // the three windows in the top flange, dark slots
            {
                float a = k * Mathf.Tau / 3;
                Box(reel, new Vector3(Mathf.Cos(a) * 0.045f, 0.0235f, Mathf.Sin(a) * 0.045f), new Vector3(0.03f, 0.001f, 0.014f), dark, new Vector3(0, -Mathf.RadToDeg(a), 0));
            }
        }
        // the head block, capstan and pinch roller, the tape threaded past them
        Inst(RoundBox(new Vector3(0.09f, 0.03f, 0.035f), 0.004f), alu, r, new Vector3(0, 0.238f, -0.09f));
        foreach (float x in new[] { -0.025f, 0f, 0.025f }) Box(r, new Vector3(x, 0.245f, -0.108f), new Vector3(0.014f, 0.016f, 0.004f), Solid(new Color(0.85f, 0.8f, 0.55f), 0.3f, 0.8f));
        Cyl(r, new Vector3(0.065f, 0.24f, -0.105f), 0.004f, 0.035f, alu, null, 8);
        Cyl(r, new Vector3(0.08f, 0.24f, -0.112f), 0.012f, 0.02f, dark, null, 12);
        foreach (int s in new[] { -1, 1 }) Cyl(r, new Vector3(s * 0.12f, 0.237f, -0.1f), 0.008f, 0.02f, alu, null, 10);   // the guide posts
        Tube(r, new[] { new Vector3(-0.155f, 0.236f, 0.03f), new Vector3(-0.13f, 0.236f, -0.1f), new Vector3(-0.04f, 0.236f, -0.112f), new Vector3(0.04f, 0.236f, -0.112f), new Vector3(0.12f, 0.236f, -0.11f), new Vector3(0.13f, 0.236f, 0.02f) }, _ => 0.002f, tape, 20, 4);
        // the front: two VU meters with a needle each, five knobs, the piano keys, a headphone jack
        foreach (int s in new[] { -1, 1 })
        {
            Box(r, new Vector3(s * 0.09f, 0.155f, -0.151f), new Vector3(0.09f, 0.05f, 0.004f), dark);
            Box(r, new Vector3(s * 0.09f, 0.155f, -0.1535f), new Vector3(0.08f, 0.04f, 0.002f), cream);
            Box(r, new Vector3(s * 0.09f + 0.008f, 0.152f, -0.155f), new Vector3(0.002f, 0.035f, 0.001f), dark, new Vector3(0, 0, -30));
        }
        for (int k = 0; k < 5; k++)
        {
            float x = -0.16f + k * 0.065f;
            Cyl(r, new Vector3(x, 0.07f, -0.158f), 0.016f, 0.016f, dark, new Vector3(90, 0, 0), 14);
            Cyl(r, new Vector3(x, 0.07f, -0.1665f), 0.011f, 0.002f, alu, new Vector3(90, 0, 0), 12);
        }
        for (int k = 0; k < 6; k++)
            Box(r, new Vector3(-0.1f + k * 0.04f, 0.214f, -0.143f), new Vector3(0.034f, 0.012f, 0.03f), k == 4 ? Solid(new Color(0.7f, 0.08f, 0.06f), 0.5f) : Solid(new Color(0.85f, 0.85f, 0.82f), 0.6f));
        var jack = new Vector3(0.18f, 0.035f, -0.151f);
        Cyl(r, jack + new Vector3(0, 0, -0.003f), 0.009f, 0.006f, alu, new Vector3(90, 0, 0), 12);
        // the headphones, lying cushions-down beside it: two cups on yokes, a padded band
        var hp = new Vector3(0.48f, 0, -0.04f);
        foreach (int s in new[] { -1, 1 })
        {
            var c = hp + new Vector3(s * 0.085f, 0, 0);
            Torus(r, c + new Vector3(0, 0.011f, 0), 0.04f, 0.011f, pad);
            Cyl(r, c + new Vector3(0, 0.036f, 0), 0.046f, 0.03f, dark, null, 20);
            Cyl(r, c + new Vector3(0, 0.052f, 0), 0.04f, 0.004f, alu, null, 20);
            Tube(r, new[] { c + new Vector3(0, 0.03f, -0.048f), c + new Vector3(0, 0.035f, -0.065f), c + new Vector3(-s * 0.01f, 0.035f, -0.09f) }, _ => 0.004f, alu, 6, 6);
        }
        var band = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i <= 10; i++) { float a = Mathf.Pi * i / 10; band.Add(hp + new Vector3(-Mathf.Cos(a) * 0.075f, 0.035f, -0.09f - Mathf.Sin(a) * 0.07f)); }
        Tube(r, band, _ => 0.008f, dark, 20, 6);
        // the cord: from the left cup across the desk, a slack loop, up into the jack
        Tube(r, new[] { hp + new Vector3(-0.12f, 0.02f, 0.01f), hp + new Vector3(-0.17f, 0.004f, 0.06f), new Vector3(0.24f, 0.004f, 0.06f), new Vector3(0.26f, 0.004f, -0.1f), new Vector3(0.2f, 0.004f, -0.2f), jack + new Vector3(0, -0.02f, -0.04f), jack + new Vector3(0, 0, -0.03f) }, _ => 0.003f, dark, 28, 5);
        Cyl(r, jack + new Vector3(0, 0, -0.018f), 0.005f, 0.025f, alu, new Vector3(90, 0, 0), 10);
    }

    /// <summary>The fire extinguisher as held in first person: carried by its handle (running across, along x), the hose
    /// swung forward so the horn points ahead (-z) past the bottle's left side. "Muzzle" marks the horn's mouth.</summary>
    static void ExtinguisherView(Node3D r)
    {
        var red = Solid(new Color(0.72f, 0.07f, 0.05f), 0.4f, 0.2f);
        var black = Solid(new Color(0.06f, 0.06f, 0.06f), 0.7f);
        var steel = Steel(new Color(0.7f, 0.7f, 0.72f));
        Inst(Lathe(new[] { new Vector2(0.001f, 0f), new Vector2(0.075f, 0f), new Vector2(0.08f, 0.02f), new Vector2(0.08f, 0.42f), new Vector2(0.06f, 0.47f), new Vector2(0.022f, 0.49f), new Vector2(0.001f, 0.49f) }, 24, 1, true), red, r);
        Box(r, new Vector3(-0.081f, 0.3f, 0), new Vector3(0.002f, 0.12f, 0.08f), Solid(new Color(0.95f, 0.95f, 0.9f), 0.8f));
        Cyl(r, new Vector3(0, 0.51f, 0), 0.02f, 0.05f, steel, null, 12);
        Box(r, new Vector3(0, 0.535f, 0), new Vector3(0.05f, 0.03f, 0.045f), steel);
        Box(r, new Vector3(0.0f, 0.548f, 0.0f), new Vector3(0.13f, 0.014f, 0.024f), steel);                    // the carry handle
        Box(r, new Vector3(0.0f, 0.572f, 0.0f), new Vector3(0.12f, 0.012f, 0.022f), black, new Vector3(0, 0, -8));   // the squeeze lever
        Cyl(r, new Vector3(0.03f, 0.535f, -0.03f), 0.004f, 0.02f, Solid(new Color(0.9f, 0.8f, 0.1f), 0.5f), new Vector3(90, 0, 0), 8);   // the pin's tag ring
        Tube(r, new[] { new Vector3(-0.02f, 0.53f, -0.02f), new Vector3(-0.07f, 0.52f, -0.08f), new Vector3(-0.1f, 0.5f, -0.16f), new Vector3(-0.11f, 0.5f, -0.24f) }, _ => 0.009f, black, 16, 8);
        Cyl(r, new Vector3(-0.11f, 0.5f, -0.3f), 0.012f, 0.12f, black, new Vector3(-90, 0, 0), 14, 0.034f);
        r.AddChild(new Node3D { Name = "Muzzle", Position = new Vector3(-0.11f, 0.5f, -0.37f) });
    }

    static void Extinguisher(Node3D r)
    {
        var red = Solid(new Color(0.72f, 0.07f, 0.05f), 0.4f, 0.2f);
        var black = Solid(new Color(0.06f, 0.06f, 0.06f), 0.7f);
        var steel = Steel(new Color(0.7f, 0.7f, 0.72f));
        Inst(Lathe(new[] { new Vector2(0.001f, 0f), new Vector2(0.075f, 0f), new Vector2(0.08f, 0.02f), new Vector2(0.08f, 0.42f), new Vector2(0.06f, 0.47f), new Vector2(0.022f, 0.49f), new Vector2(0.001f, 0.49f) }, 20, 1, true), red, r);
        Box(r, new Vector3(0, 0.25f, -0.081f), new Vector3(0.08f, 0.12f, 0.002f), Solid(new Color(0.95f, 0.95f, 0.9f), 0.8f));
        Cyl(r, new Vector3(0, 0.51f, 0), 0.02f, 0.05f, steel, null, 10);
        Box(r, new Vector3(0, 0.54f, -0.04f), new Vector3(0.025f, 0.015f, 0.12f), steel);
        Box(r, new Vector3(0, 0.56f, 0.01f), new Vector3(0.025f, 0.012f, 0.1f), black, new Vector3(12, 0, 0));
        Tube(r, new[] { new Vector3(0, 0.52f, 0.02f), new Vector3(0.05f, 0.45f, 0.06f), new Vector3(0.09f, 0.3f, 0.06f), new Vector3(0.1f, 0.18f, 0.02f) }, _ => 0.008f, black, 14, 6);
        Cyl(r, new Vector3(0.1f, 0.12f, 0.02f), 0.035f, 0.12f, black, null, 12, 0.012f);
    }
}
