using Godot;

namespace ScpcbD.Annex;

/// <summary>SCP-098, second pass (user 2026-12-18: "model scp-098 more and give them a better movement animation ... model this
/// room more as well"). The crabs scuttle sideways like crabs (turning to face their prey only to dart), on an alternating
/// four-and-four leg gait, the shell bobbing, claw blades snipping, raised high when they dart. The enclosure gets rocks,
/// driftwood, weed in the pools, shells, burrows, a misting line and its gauges; the observation strip a bench, PPE hooks and
/// a boot tray; the office a fish freezer and a supply shelf.</summary>
public sealed partial class Scp098
{
    /// <summary>Turn and animate a crab after a move of mv (world) this tick.</summary>
    static void Scuttle(Crab c, Vector3 mv, float dt)
    {
        float moved = new Vector2(mv.X, mv.Z).Length();
        if (moved > 1e-4f)
        {
            float heading = Mathf.Atan2(mv.X, mv.Z) + Mathf.Pi;   // the yaw that faces the way it moves
            float want = c.Darting ? heading : heading + c.Side * Mathf.Pi / 2;   // crabs go sideways; a dart is head-on
            c.Yaw = c.Yawed ? Mathf.LerpAngle(c.Yaw, want, Mathf.Min(1, dt * 12)) : want;
            c.Yawed = true;
        }
        if (c.Yawed) c.N.GlobalRotation = new Vector3(0, c.Yaw, 0);
        c.Phase += moved * 38f + dt * 0.6f;
        c.Snip += dt * (c.Darting ? 14f : 2.2f);
        float p = c.Phase;
        for (int i = 0; i < 4; i++)
            foreach (int sx in new[] { -1, 1 })
            {
                if (c.N.GetNodeOrNull<Node3D>($"Leg{(sx < 0 ? "L" : "R")}{i}") is not { } leg) continue;
                float lp = p + ((i + (sx > 0 ? 1 : 0)) % 2 == 0 ? 0 : Mathf.Pi);   // two alternating sets of four
                float lift = moved > 1e-4f ? Mathf.Max(0, Mathf.Sin(lp)) * 0.45f : 0;
                float reach = moved > 1e-4f ? Mathf.Cos(lp) * 0.22f : Mathf.Sin(c.Snip * 0.4f + i) * 0.03f;
                leg.Rotation = new Vector3(0, reach * sx, sx * lift);
            }
        if (c.N.GetNodeOrNull<Node3D>("Body") is { } body)
        {
            body.Position = new Vector3(0, moved > 1e-4f ? Mathf.Abs(Mathf.Sin(p)) * 0.01f : 0, 0);
            body.Rotation = new Vector3(0, 0, moved > 1e-4f ? Mathf.Sin(p) * 0.05f : 0);
        }
        foreach (int sx in new[] { -1, 1 })
        {
            if (c.N.GetNodeOrNull<Node3D>(sx < 0 ? "ClawL" : "ClawR") is not { } claw) continue;
            float raise = c.Darting ? 0.7f : 0.15f + Mathf.Sin(c.Snip * 0.5f + sx) * 0.08f;
            claw.Rotation = new Vector3(raise, sx * -0.2f, 0);
            if (claw.GetNodeOrNull<Node3D>("Blade") is { } blade)
                blade.Rotation = new Vector3(0, sx * (0.15f + 0.35f * Mathf.Max(0, Mathf.Sin(c.Snip + sx))), 0);   // snip, snip
        }
    }

    void DressEnclosure(float hw)
    {
        const float Proud = 0.004f, Sand = 0.04f;
        var rng = new System.Random(9808);
        // rocks along the walls and round the pools, the odd driftwood log, burrows in the sand
        foreach (var (x, z, sc) in new[] { (-5.3f, 5.2f, 1.1f), (5.2f, 9.2f, 0.9f), (-5.2f, 16.8f, 1.2f), (0.9f, 17.2f, 0.8f), (-1.2f, 9.6f, 0.6f), (3.9f, 13.9f, 0.7f), (-0.4f, 14.4f, 0.5f) })
            Model("rock093", new Vector3(x, Sand, z), rng.Next(0, 359), true, sc);
        var drift = AnnexMesh.Solid(new Color(0.62f, 0.58f, 0.5f), 0.9f);
        foreach (var (at, yaw, len) in new[] { (new Vector3(-3.6f, Sand + 0.08f, 6.0f), 30f, 1.8f), (new Vector3(1.0f, Sand + 0.07f, 9.0f), -60f, 1.3f), (new Vector3(-4.6f, Sand + 0.09f, 10.5f), 80f, 1.5f) })
            AnnexMesh.Cyl(Root, at, 0.08f, len, drift, new Vector3(90, yaw, 0), 9, 0.06f);
        var hole = AnnexMesh.Solid(new Color(0.08f, 0.06f, 0.04f), 1f);
        foreach (var (x, z) in new[] { (-4.8f, 7.8f), (1.8f, 6.4f), (4.8f, 15.0f), (-2.8f, 12.0f), (0.2f, 11.2f) })
            AnnexMesh.Cyl(Root, new Vector3(x, Sand + 0.002f, z), 0.09f, 0.003f, hole, null, 14);
        // weed trailing in the pools, shells scattered over the sand
        var weed = AnnexMesh.Solid(new Color(0.18f, 0.32f, 0.16f), 0.8f);
        foreach (var (pc, pr) in new[] { (new Vector3(-2.8f, 0, 8.5f), 1.3f), (new Vector3(2.5f, 0, 12.5f), 1.6f), (new Vector3(-1.5f, 0, 15.5f), 1.0f) })
            for (int k = 0; k < 4; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.Tau, rr = pr * (0.3f + (float)rng.NextDouble() * 0.5f);
                var s0 = pc + new Vector3(Mathf.Cos(a) * rr, 0.05f, Mathf.Sin(a) * rr);
                AnnexMesh.Tube(Root, new[] { s0, s0 + new Vector3(0.15f, 0.005f, 0.1f), s0 + new Vector3(0.25f, 0.008f, 0.3f) }, t => 0.02f * (1 - t * 0.6f), weed, 8, 5);
            }
        var shellA = AnnexMesh.Solid(new Color(0.9f, 0.86f, 0.78f), 0.6f); var shellB = AnnexMesh.Solid(new Color(0.85f, 0.62f, 0.55f), 0.6f);
        for (int k = 0; k < 26; k++)
        {
            var at = new Vector3((float)rng.NextDouble() * 10.8f - 5.4f, Sand + 0.008f, WinZ + 0.6f + (float)rng.NextDouble() * 12.8f);
            AnnexMesh.Ball(Root, at, 0.025f + (float)rng.NextDouble() * 0.02f, k % 3 == 0 ? shellB : shellA, new Vector3(1, 0.35f, 0.8f));
        }
        // the misting line under the ceiling and the climate gauges by the hatch
        var pipe = AnnexMesh.Solid(new Color(0.6f, 0.62f, 0.62f), 0.4f, 0.5f);
        AnnexMesh.Cyl(Root, new Vector3(0, H - 0.25f, (WinZ + Depth) / 2), 0.02f, Depth - WinZ - 0.6f, pipe, new Vector3(90, 0, 0), 8);
        for (float z = WinZ + 1.5f; z < Depth - 0.5f; z += 2f) AnnexMesh.Cyl(Root, new Vector3(0, H - 0.29f, z), 0.015f, 0.06f, pipe, null, 8, 0.008f);
        foreach (float y in new[] { 1.7f, 1.35f }) Model("clock093", new Vector3(hw - Proud, y + 0.9f, 9.2f), 90, false, 0.6f);
        WallMount(Kit.Plate("TEMP 18-22 C\nHUMIDITY 85%", new Vector3(hw - Proud, 1.95f, 8.5f), 270, 0.35f, AnnexPlates.Style.White), "098 climate");
        // the observation strip: a bench at the window, PPE on hooks by the gate, a boot tray
        Model("parkbench093", new Vector3(1.2f, 0, 2.0f), 180, true);
        WallMount(Kit.Plate("DO NOT TAP THE GLASS", new Vector3(1.2f, 2.45f, WinZ - WallT / 2 - Proud), 180, 0.5f, AnnexPlates.Style.White), "098 glass");
        var kevlar = AnnexMesh.Solid(new Color(0.75f, 0.65f, 0.25f), 0.9f);
        Kit.Box(new Vector3(hw - 0.02f - Proud, 1.6f, 2.3f), new Vector3(0.04f, 0.04f, 0.9f), pipe, 1f, false);
        foreach (float z in new[] { 2.0f, 2.6f }) Kit.Box(new Vector3(hw - 0.12f, 1.25f, z), new Vector3(0.12f, 0.6f, 0.4f), kevlar, 1f, false);   // cut-proof leggings on their hooks
        WallMount(Kit.Plate("PPE REQUIRED\nCUT-RESISTANT BOOTS\nAND LEGGINGS", new Vector3(hw - Proud, 2.15f, 1.0f), 270, 0.5f, AnnexPlates.Style.Caution), "098 ppe");
        Kit.Box(new Vector3(4.6f, 0.03f, 2.6f), new Vector3(1.2f, 0.06f, 0.8f), AnnexMesh.Solid(new Color(0.2f, 0.3f, 0.35f), 0.4f, 0.3f), 1f, false);   // boot-wash tray
        // the office: a chest freezer of fish, a supply shelf
        var white = AnnexMesh.Solid(new Color(0.9f, 0.9f, 0.88f), 0.5f, 0.1f);
        Kit.Box(new Vector3(-5.35f, 0.45f, 0.9f), new Vector3(1.1f, 0.9f, 0.7f), white, 1f, true);
        Kit.Box(new Vector3(-5.35f, 0.905f, 0.9f), new Vector3(1.12f, 0.01f, 0.72f), AnnexMesh.Solid(new Color(0.8f, 0.8f, 0.78f), 0.5f), 1f, false);
        WallMount(Kit.Plate("FISH - 098 FEED ONLY", new Vector3(-5.35f, 1.3f, WallT + Proud), 0, 0.4f, AnnexPlates.Style.White), "098 freezer");
        Model("cans093", new Vector3(-2.0f - WallT / 2 - 0.21f - Proud, 0, 0.9f), 90, true);   // faces into the office (-x)
    }
}
