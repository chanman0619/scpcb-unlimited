using Godot;

namespace ScpcbD.Annex;

/// <summary>SCP-094, second pass (user 2026-12-18): "model scp-094's chamber more. have the tethers actually connect to the player
/// with a visual rope" and "have the O5 control room in this chamber start closed and be an up/down variant".
/// The hall gets wall pilasters, two gantry beams, a steel sill round the cube, a hazard-striped keep-out line, a beacon over
/// the cube door, laser rangefinders on tripods aimed at the sphere and the measuring rack cabled to the cube. The harness line
/// is drawn from the anchor's eye bolt to the player's waist, sagging with the slack. The guard post (the O5 control room)
/// now has up/down door leaves, shut at the start, and the O5 panel is inside it.</summary>
public sealed partial class Scp094
{
    const int RopeSegs = 12;
    readonly MeshInstance3D[] _rope = new MeshInstance3D[RopeSegs];

    static float AimAt(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(-(to.X - from.X), -(to.Z - from.Z)));

    /// <summary>Where the line leaves anchor k: the eye bolt, 7 cm out from the wall.</summary>
    Vector3 Eye(int k)
    {
        var a = _anchors[k];
        float s = Mathf.Sign(a.X);
        return new Vector3(s * (Width / 2 - 0.004f) - s * 0.07f, a.Y + 0.02f, a.Z);
    }

    void DressHall(float hw)
    {
        var concrete = AnnexKit.Mat("concretewall.jpg");
        var steel = AnnexMesh.Solid(new Color(0.32f, 0.34f, 0.36f), 0.55f, 0.45f);
        // pilasters on the long walls and two gantry beams across under the roof
        foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { 11.0f, 17.6f })   // clear of the wall vents
            Kit.Box(new Vector3(s * (hw - 0.21f), H / 2, z), new Vector3(0.4f, H - 0.01f, 0.5f), concrete, 2f, true);
        foreach (float z in new[] { 11.0f, 17.6f })
        {
            Kit.Box(new Vector3(0, H - 0.3f, z), new Vector3(Width - 0.84f, 0.5f, 0.3f), steel, 1f, false);
            for (float x = -hw + 1.5f; x < hw - 1f; x += 1.5f) Kit.Box(new Vector3(x, H - 0.3f, z), new Vector3(0.03f, 0.46f, 0.31f), AnnexMesh.Solid(new Color(0.25f, 0.27f, 0.28f), 0.6f, 0.4f), 1f, false);   // stiffeners
        }
        // a steel sill round the foot of the cube
        float sill = Half + 0.03f;
        // (sides and back only: the door leaf slides across the front at floor level)
        foreach (var (c, sz) in new[] { (CubeC + new Vector3(0, 0.06f, sill + 0.1f), new Vector3(Half * 2 + 0.46f, 0.12f, 0.2f)), (CubeC + new Vector3(-sill - 0.1f, 0.06f, 0), new Vector3(0.2f, 0.12f, Half * 2 + 0.06f)), (CubeC + new Vector3(sill + 0.1f, 0.06f, 0), new Vector3(0.2f, 0.12f, Half * 2 + 0.06f)) })
            Kit.Box(c, sz, steel, 1f, true);
        // the keep-out line painted 1.5 m round the cube: yellow and black stripes
        var yellow = AnnexMesh.Solid(new Color(0.9f, 0.75f, 0.1f), 0.8f); var black = AnnexMesh.Solid(new Color(0.05f, 0.05f, 0.05f), 0.8f);
        float ring = Half + 1.5f; int n = 0;
        for (float t = -ring; t < ring - 0.01f; t += 0.5f, n++)
        {
            var m = n % 2 == 0 ? yellow : black;
            float mid = t + 0.25f;
            Kit.Box(CubeC + new Vector3(mid, 0.002f, -ring), new Vector3(0.5f, 0.004f, 0.12f), m, 1f, false);
            Kit.Box(CubeC + new Vector3(mid, 0.002f, ring), new Vector3(0.5f, 0.004f, 0.12f), m, 1f, false);
            Kit.Box(CubeC + new Vector3(-ring, 0.002f, mid), new Vector3(0.12f, 0.004f, 0.5f), m, 1f, false);
            Kit.Box(CubeC + new Vector3(ring, 0.002f, mid), new Vector3(0.12f, 0.004f, 0.5f), m, 1f, false);
        }
        // a red beacon over the cube door
        AnnexMesh.Cyl(Root, CubeC + new Vector3(0, 2.68f, -Half - 0.12f), 0.06f, 0.1f, AnnexMesh.Solid(new Color(1f, 0.12f, 0.08f), 0.3f, 0, 1.6f), null, 14);
        AnnexMesh.Box(Root, CubeC + new Vector3(0, 2.6f, -Half - 0.12f), new Vector3(0.16f, 0.06f, 0.1f), steel);
        // laser rangefinders on tripods, aimed at the sphere (the daily diameter reading)
        foreach (var at in new[] { new Vector3(-5.2f, 0, 8.2f), new Vector3(5.4f, 0, 20.5f), new Vector3(5.6f, 0, 8.6f) })
            Model("tripod093", at, AimAt(at, CubeC));
        // the measuring rack on the right wall, its cable run across the floor to the cube's sill
        Model("rack093", new Vector3(hw - 0.004f, 0, 3.4f), 270);
        var cable = AnnexMesh.Solid(new Color(0.06f, 0.06f, 0.06f), 0.7f);
        AnnexMesh.Cyl(Root, new Vector3(hw - 0.35f, 0.015f, (3.9f + 10.0f) / 2), 0.015f, 10.0f - 3.9f, cable, new Vector3(90, 0, 0), 8);
        AnnexMesh.Cyl(Root, new Vector3((hw - 0.35f + Half + 0.13f) / 2, 0.015f, 10.0f), 0.015f, hw - 0.35f - Half - 0.13f, cable, new Vector3(0, 0, 90), 8);
        // floor drain and a sign for the clip-in rule at each anchor pair
        Model("drain093", new Vector3(-3.5f, 0, 21.5f), 0);
        WallMount(Kit.Plate("SCP-094 CONTAINMENT HALL\nKETER - LEVEL 4\nSOUND DAMPENING IN EFFECT", new Vector3(-2.5f, 2.4f, WallT + 0.004f), 0, 0.8f, AnnexPlates.Style.Caution), "094 hall");
    }

    void BuildRope()
    {
        var mat = AnnexMesh.Solid(new Color(0.85f, 0.65f, 0.1f), 0.8f);
        for (int i = 0; i < RopeSegs; i++)
        {
            _rope[i] = AnnexMesh.Cyl(Root, Vector3.Zero, 0.011f, 1f, mat, null, 6);
            _rope[i].Visible = false;
            _rope[i].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    /// <summary>The harness line, anchor eye bolt to the player's waist: a hanging curve with the slack, taut at full length.</summary>
    void UpdateRope()
    {
        if (_rope[0] == null) return;
        bool show = _clip >= 0 && Player.KillTimer >= 0 && !_gone;
        for (int i = 0; i < RopeSegs; i++) _rope[i].Visible = show;
        if (!show) return;
        var a = Eye(_clip);
        var cam = L(Player.Camera.GlobalPosition);
        var fwd = Root.GlobalBasis.Inverse() * -Player.Camera.GlobalBasis.Z; fwd.Y = 0;
        var waist = cam + Vector3.Down * 0.72f + (fwd.LengthSquared() > 1e-4f ? fwd.Normalized() * 0.12f : Vector3.Zero);   // the harness ring, at the belt
        float span = new Vector2(waist.X - a.X, waist.Z - a.Z).Length();
        float slack = Mathf.Max(0, Tether - span);
        float sag = Mathf.Min(slack * 0.45f, 1.6f);
        Vector3 Pt(float t)
        {
            var p = a.Lerp(waist, t) + Vector3.Down * 4f * sag * t * (1 - t);
            p.Y = Mathf.Max(p.Y, 0.015f);   // a slack line lies on the floor
            return p;
        }
        for (int i = 0; i < RopeSegs; i++)
        {
            var p0 = Pt(i / (float)RopeSegs); var p1 = Pt((i + 1) / (float)RopeSegs);
            var d = p1 - p0; float len = d.Length();
            var mi = _rope[i];
            if (len < 1e-4f) { mi.Visible = false; continue; }
            var dir = d / len;
            var axis = Vector3.Up.Cross(dir);
            var basis = axis.LengthSquared() > 1e-8f ? new Basis(axis.Normalized(), Vector3.Up.AngleTo(dir)) : (dir.Y < 0 ? new Basis(Vector3.Right, Mathf.Pi) : Basis.Identity);
            mi.Transform = new Transform3D(basis * Basis.FromScale(new Vector3(1, len, 1)), (p0 + p1) / 2);
        }
    }
}
