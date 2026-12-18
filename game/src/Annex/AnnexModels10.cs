using System;
using System.Collections.Generic;
using Godot;
using static ScpcbD.Annex.AnnexMesh;

namespace ScpcbD.Annex;

/// <summary>Models for SCP-072 .. SCP-080's annex modules and items (metres, y up; items lie along z; creatures face -z).</summary>
public static class AnnexModels10
{
    public static bool Make(string name, Node3D r)
    {
        switch (name)
        {
            case "desiccant075": Desiccant075(r); return true;
            case "cup075": Cup075(r); return true;
            case "snail075": Snail075(r); return true;
            case "skull077": Skull077(r); return true;
            case "binder077": Binder077(r); return true;
        }
        return AnnexModels11.Make(name, r);
    }

    /// <summary>A desiccant pack: a fat white paper sachet of silica beads, printed DO NOT EAT.</summary>
    static void Desiccant075(Node3D r)
    {
        var paper = Solid(new Color(0.93f, 0.93f, 0.9f), 0.95f);
        Ball(r, new Vector3(0, 0.02f, 0), 0.06f, paper, new Vector3(1f, 0.35f, 1.4f));
        Box(r, new Vector3(0, 0.02f, 0.082f), new Vector3(0.1f, 0.004f, 0.012f), paper);    // the crimped seams
        Box(r, new Vector3(0, 0.02f, -0.082f), new Vector3(0.1f, 0.004f, 0.012f), paper);
        Box(r, new Vector3(0, 0.041f, 0), new Vector3(0.06f, 0.001f, 0.05f), Solid(new Color(0.15f, 0.35f, 0.7f), 0.8f));   // the blue print
    }

    /// <summary>A paper cup from SCP-294, a lid on it, the stuff inside showing green-brown at the sip hole.</summary>
    static void Cup075(Node3D r)
    {
        var paper = Solid(new Color(0.94f, 0.93f, 0.9f), 0.9f);
        Cyl(r, new Vector3(0, 0.05f, 0), 0.032f, 0.1f, paper, null, 18, 0.04f);
        Cyl(r, new Vector3(0, 0.102f, 0), 0.042f, 0.006f, Solid(new Color(0.85f, 0.85f, 0.83f), 0.5f), null, 18);
        Cyl(r, new Vector3(0.018f, 0.1055f, 0), 0.008f, 0.002f, Solid(new Color(0.3f, 0.36f, 0.12f), 0.2f), null, 10);
    }

    /// <summary>SCP-075: a snail about 20 cm long, shell like grey enamel, a foot glistening grey-green.</summary>
    /// <summary>SCP-075: a large land snail. Rigged in named parts so Scp075 can animate the crawl: "Foot" (the long sole,
    /// stretches and contracts in waves), "Head" (lifts and probes, with "StalkL"/"StalkR" eye-stalks and two short lower
    /// tentacles), "Shell" (a spiral of whorls with a pale lip, rocking on the body). Head toward -z.</summary>
    public static void Snail075(Node3D r)
    {
        var foot = Solid(new Color(0.42f, 0.47f, 0.38f), 0.2f);
        var sole = Solid(new Color(0.5f, 0.54f, 0.44f), 0.15f);
        var mantle = Solid(new Color(0.36f, 0.4f, 0.32f), 0.3f);
        var shell = Solid(new Color(0.56f, 0.52f, 0.46f), 0.45f);
        var band = Solid(new Color(0.34f, 0.3f, 0.26f), 0.5f);
        var lip = Solid(new Color(0.78f, 0.74f, 0.64f), 0.4f);
        var eye = Solid(new Color(0.08f, 0.08f, 0.08f), 0.2f);
        var footN = new Node3D { Name = "Foot" };
        r.AddChild(footN);
        Ball(footN, new Vector3(0, 0.025f, 0.01f), 0.05f, foot, new Vector3(0.8f, 0.5f, 2.3f));             // the body
        Ball(footN, new Vector3(0, 0.008f, 0.01f), 0.05f, sole, new Vector3(0.95f, 0.16f, 2.35f));          // the wider sole skirt
        Ball(footN, new Vector3(0, 0.02f, 0.12f), 0.025f, foot, new Vector3(0.9f, 0.6f, 1.6f));             // the tapering tail
        for (int i = 0; i < 5; i++) Ball(footN, new Vector3(0, 0.046f, -0.04f + i * 0.035f), 0.009f, mantle, new Vector3(2.2f, 0.5f, 1.2f));   // wrinkled skin ridges
        var head = new Node3D { Name = "Head", Position = new Vector3(0, 0.045f, -0.09f) };
        r.AddChild(head);
        Ball(head, Vector3.Zero, 0.03f, foot, new Vector3(0.9f, 0.9f, 1.2f));
        Ball(head, new Vector3(0, -0.018f, -0.025f), 0.014f, sole, new Vector3(1.4f, 0.5f, 1f));          // the mouth
        foreach (int s in new[] { -1, 1 })
        {
            var stalk = new Node3D { Name = s < 0 ? "StalkL" : "StalkR", Position = new Vector3(s * 0.012f, 0.018f, -0.01f) };
            head.AddChild(stalk);
            Cyl(stalk, new Vector3(0, 0.025f, 0), 0.0035f, 0.05f, foot, null, 6);
            Ball(stalk, new Vector3(0, 0.051f, 0), 0.0065f, foot);
            Ball(stalk, new Vector3(0, 0.053f, -0.003f), 0.0045f, eye);
            stalk.RotationDegrees = new Vector3(-25, 0, s * 18);
            Cyl(head, new Vector3(s * 0.014f, -0.006f, -0.03f), 0.0025f, 0.018f, foot, new Vector3(-70, 0, s * 25), 6);   // lower tentacles
        }
        var shellN = new Node3D { Name = "Shell", Position = new Vector3(0, 0.05f, 0.03f) };
        r.AddChild(shellN);
        Ball(shellN, new Vector3(0, -0.006f, -0.005f), 0.04f, mantle, new Vector3(0.85f, 0.35f, 1.1f));     // the mantle collar under the shell
        for (int i = 0; i < 12; i++)
        {
            float t = i / 11f;
            float ang = t * Mathf.Tau * 2.1f;
            float rad = 0.047f * (1 - t * 0.85f);
            var at = new Vector3(Mathf.Cos(ang) * 0.03f * (1 - t), 0.025f + Mathf.Sin(ang) * 0.03f * (1 - t), -t * 0.012f);
            Ball(shellN, at, rad, i % 4 == 3 ? band : shell, new Vector3(0.75f, 1f, 1f));
        }
        Ball(shellN, new Vector3(0, 0.0f, -0.032f), 0.03f, lip, new Vector3(0.8f, 0.45f, 0.35f));        // the pale lip of the aperture
    }

    /// <summary>SCP-077: a human skull, old and rotting, sculpted as one surface (AnnexSdf; user 2026-12-16: the ball
    /// version looked cartoonish). A long cranium with the occiput behind, temples pinched in under the arches, a brow
    /// ridge over two deep orbits, the pear-shaped nasal opening, cheekbones and zygomatic arches, the maxilla with a
    /// broken row of teeth, the mandible hanging a little open with its own teeth, mastoid bumps and the foramen magnum.
    /// Vertex colour paints the cavities dark, the sutures in, a brown age stain low down, and green-black rot eating
    /// through in patches with mould flecks. Faces -z; the forehead (about y 0.13, z -0.078) is left clear for the runes.</summary>
    static System.Threading.Tasks.Task<AnnexSdf.Data>? _skull077;
    static ArrayMesh? _skull077Mesh;

    /// <summary>Starts meshing SCP-077's skull on a worker thread (it took ~3 s on the main thread during loading);
    /// Skull077 waits for it. Cheap to call again.</summary>
    public static void Preload077() => _skull077 ??= System.Threading.Tasks.Task.Run(() =>
        AnnexSdf.Compute(Skull077Sdf, Skull077Paint(), new Aabb(new Vector3(-0.085f, -0.065f, -0.118f), new Vector3(0.17f, 0.265f, 0.235f)), 0.0028f, 14f));

    static void Skull077(Node3D r)
    {
        Preload077();
        _skull077Mesh ??= AnnexSdf.Build(_skull077!.Result);
        var mat = (StandardMaterial3D)AnnexMesh.Tex("misc.jpg", 0.3f, 0.75f, 0f, Colors.White).Duplicate();
        mat.VertexColorUseAsAlbedo = true;
        r.AddChild(new MeshInstance3D { Mesh = _skull077Mesh, MaterialOverride = mat, Name = "Skull" });
    }

    static float Skull077Sdf(Vector3 p)
        {
            float d = AnnexSdf.Ellipsoid(p, new Vector3(0, 0.105f, 0.012f), new Vector3(0.068f, 0.08f, 0.095f));                       // cranium
            d = AnnexSdf.SMin(d, AnnexSdf.Ellipsoid(p, new Vector3(0, 0.088f, 0.058f), new Vector3(0.058f, 0.058f, 0.05f)), 0.02f);       // occiput
            d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, new Vector3(-0.042f, 0.077f, -0.074f), new Vector3(0.042f, 0.077f, -0.074f), 0.011f), 0.014f);   // brow ridge
            d = AnnexSdf.SMin(d, AnnexSdf.Ellipsoid(p, new Vector3(0, 0.048f, -0.056f), new Vector3(0.055f, 0.04f, 0.042f)), 0.02f);      // the face
            d = AnnexSdf.SMin(d, AnnexSdf.Ellipsoid(p, new Vector3(0, 0.013f, -0.066f), new Vector3(0.032f, 0.02f, 0.03f)), 0.012f);      // maxilla
            for (int sd = -1; sd <= 1; sd += 2)
            {
                d = AnnexSdf.SMin(d, AnnexSdf.Ellipsoid(p, new Vector3(sd * 0.046f, 0.045f, -0.06f), new Vector3(0.017f, 0.015f, 0.019f)), 0.008f);   // cheekbone
                d = AnnexSdf.SMin(d, AnnexSdf.Capsule(p, new Vector3(sd * 0.05f, 0.043f, -0.055f), new Vector3(sd * 0.064f, 0.046f, -0.008f), 0.0065f), 0.006f);   // zygomatic arch
                d = AnnexSdf.SMin(d, AnnexSdf.Ellipsoid(p, new Vector3(sd * 0.056f, 0.03f, 0.035f), new Vector3(0.01f, 0.014f, 0.011f)), 0.008f);   // mastoid
            }
            // carved: temples under the arches, orbits, the nasal opening, the foramen magnum
            for (int sd = -1; sd <= 1; sd += 2)
            {
                d = AnnexSdf.Carve(d, AnnexSdf.Ellipsoid(p, new Vector3(sd * 0.084f, 0.06f, -0.02f), new Vector3(0.026f, 0.03f, 0.04f)), 0.015f);
                d = AnnexSdf.Carve(d, AnnexSdf.Ellipsoid(p, new Vector3(sd * 0.028f, 0.058f, -0.086f), new Vector3(0.0175f, 0.016f, 0.03f)), 0.005f);
            }
            d = AnnexSdf.Carve(d, AnnexSdf.Ellipsoid(p, new Vector3(0, 0.033f, -0.097f), new Vector3(0.0095f, 0.016f, 0.03f)), 0.003f);
            d = AnnexSdf.Carve(d, AnnexSdf.Ellipsoid(p, new Vector3(0, 0.028f, 0.03f), new Vector3(0.016f, 0.012f, 0.02f)), 0.004f);
            // upper teeth along the arch (gaps where they've gone)
            for (int i = 0; i < 12; i++)
            {
                if (i is 2 or 7 or 10) continue;
                float a = (i - 5.5f) / 5.5f * 1.2f;
                d = AnnexSdf.SMin(d, AnnexSdf.Box(p, new Vector3(Mathf.Sin(a) * 0.03f, -0.002f, -0.062f - Mathf.Cos(a) * 0.024f), new Vector3(0.0032f, i == 4 ? 0.003f : 0.0055f, 0.0032f), 0.0012f), 0.0015f);
            }
            // the mandible, hanging open about 8 degrees on its hinge
            var hinge = new Vector3(0, 0.026f, 0.008f);
            var q = hinge + (p - hinge).Rotated(Vector3.Right, Mathf.DegToRad(-8));
            float j = float.MaxValue;
            Vector3 J(float t, int sd) => new(sd * Mathf.Sin(t * 1.45f) * 0.046f, -0.04f + 0.014f * t, -0.07f + 0.07f * (1 - Mathf.Cos(t * 1.45f)));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                for (int k = 0; k < 4; k++) j = Mathf.Min(j, AnnexSdf.Capsule(q, J(k / 4f, sd), J((k + 1) / 4f, sd), 0.0085f));
                j = AnnexSdf.SMin(j, AnnexSdf.Capsule(q, J(1, sd), new Vector3(sd * 0.052f, 0.02f, 0.006f), 0.0075f), 0.006f);   // ramus
            }
            j = AnnexSdf.SMin(j, AnnexSdf.Ellipsoid(q, new Vector3(0, -0.043f, -0.07f), new Vector3(0.016f, 0.011f, 0.01f)), 0.008f);   // chin
            for (int i = 0; i < 10; i++)
            {
                if (i is 3 or 8) continue;
                float a = (i - 4.5f) / 4.5f * 1.15f;
                j = AnnexSdf.SMin(j, AnnexSdf.Box(q, new Vector3(Mathf.Sin(a) * 0.037f, -0.029f, -0.066f + (1 - Mathf.Cos(a)) * 0.045f), new Vector3(0.003f, 0.005f, 0.003f), 0.0012f), 0.0015f);
            }
            return Mathf.Min(d, j);
        }

    static Func<Vector3, Color> Skull077Paint()
    {
        var noise = new FastNoiseLite { Seed = 77, Frequency = 16f, FractalOctaves = 3 };
        var fleck = new FastNoiseLite { Seed = 177, Frequency = 260f };
        return Paint;
        Color Paint(Vector3 p)
        {
            var bone = new Color(0.84f, 0.78f, 0.64f);
            // the cavities: dark inside the orbits, the nose, between the teeth
            float cav = 1;
            for (int sd = -1; sd <= 1; sd += 2) cav = Mathf.Min(cav, Mathf.Clamp(AnnexSdf.Ellipsoid(p, new Vector3(sd * 0.028f, 0.058f, -0.086f), new Vector3(0.0175f, 0.016f, 0.03f)) / 0.006f, 0, 1));
            cav = Mathf.Min(cav, Mathf.Clamp(AnnexSdf.Ellipsoid(p, new Vector3(0, 0.033f, -0.097f), new Vector3(0.0095f, 0.016f, 0.03f)) / 0.005f, 0, 1));
            var c = bone.Lerp(new Color(0.12f, 0.1f, 0.07f), 1 - cav);
            // sutures: the coronal across the top, the sagittal along it
            if (p.Y > 0.1f && Mathf.Abs(p.Z - (-0.018f + 0.004f * Mathf.Sin(p.X * 320))) < 0.0014f) c = c.Lerp(new Color(0.3f, 0.25f, 0.18f), 0.8f);
            if (p.Y > 0.15f && p.Z > -0.018f && Mathf.Abs(p.X - 0.003f * Mathf.Sin(p.Z * 280)) < 0.0013f) c = c.Lerp(new Color(0.3f, 0.25f, 0.18f), 0.8f);
            // brown age staining, stronger low down
            c = c.Lerp(new Color(0.55f, 0.43f, 0.28f), Mathf.Clamp(0.45f - p.Y * 3f, 0, 0.45f));
            // the rot: patches eating through, green-black, mould flecks round them (the forehead left clean for the runes)
            bool forehead = p.Z < -0.05f && p.Y > 0.1f && Mathf.Abs(p.X) < 0.05f;
            float n = noise.GetNoise3D(p.X, p.Y, p.Z);
            if (!forehead && n > 0.22f) c = c.Lerp(n > 0.38f ? new Color(0.08f, 0.09f, 0.05f) : new Color(0.27f, 0.33f, 0.14f), Mathf.Clamp((n - 0.22f) * 6, 0, 1));
            if (!forehead && n > 0.12f && fleck.GetNoise3D(p.X, p.Y, p.Z) > 0.72f) c = new Color(0.45f, 0.56f, 0.2f);
            return c;
        }
    }

    /// <summary>A thick ring binder of rune transcriptions (lies flat).</summary>
    static void Binder077(Node3D r)
    {
        Box(r, new Vector3(0, 0.03f, 0), new Vector3(0.25f, 0.06f, 0.31f), Solid(new Color(0.18f, 0.24f, 0.4f), 0.7f));
        Box(r, new Vector3(0.012f, 0.03f, 0), new Vector3(0.236f, 0.05f, 0.296f), Solid(new Color(0.93f, 0.92f, 0.87f), 0.95f));
    }
}
