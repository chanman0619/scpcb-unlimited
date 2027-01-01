using Godot;
using ScpcbD.Annex;
using ScpcbD.Sim.Map;
using S = ScpcbD.Sim.Map.SubLevelSpecs;

namespace ScpcbD.World;

/// <summary>
/// The shaft rooms (SubLevelSpecs): a lobby, a lift, and an emergency stairwell of four flights, eight metres high. Both floors' rooms
/// have the whole stairwell, the upper one hanging down from its floor and the lower one standing on it, the same to the last step:
/// half way (the landing at 4 m) whoever is on the stairs is moved from the one to the other, and nothing they can see changes.
/// </summary>
public static class SubLevelRooms
{
    public static Node3D Build(string name)
    {
        bool up = name == S.Up; var root = new Node3D { Name = name }; var kit = new AnnexKit(root) { Cage = true };
        var floor = AnnexKit.Mat("concretefloor.jpg"); var wall = AnnexKit.Mat("concretewall.jpg", new Color(0.86f, 0.87f, 0.86f)); var ceil = AnnexKit.Mat("metal3.jpg"); var steel = AnnexKit.Mat("metal.jpg"); var yellow = AnnexMesh.Solid(new Color(0.75f, 0.58f, 0.1f), 0.8f); var red = AnnexMesh.Solid(new Color(0.55f, 0.1f, 0.08f), 0.7f);
        const float W = S.HalfW, Z0 = S.LobbyZ, Z1 = 7.8f, H = S.LobbyH; float dw = Annex.Annex.DoorHoleW, dh = Annex.Annex.DoorHoleH;
        // the lobby
        kit.Slab(-W, Z0 - 0.2f, W, Z1 + 0.2f, 0, floor, true); kit.Slab(-W, Z0, W, Z1, H, ceil, false);
        kit.Wall(new Vector3(W, 0, Z1), new Vector3(-W, 0, Z1), H, wall, new[] { new AnnexKit.Hole(W - dw / 2, dw, 0, dh) }); kit.Wall(new Vector3(-W, 0, Z1), new Vector3(-W, 0, Z0), H, wall); kit.Wall(new Vector3(W, 0, Z0), new Vector3(W, 0, Z1), H, wall);
        // as thick as CB's doors want a wall: the leaves go into it and the buttons lie on it (they stood off it, user 2026-12-31)
        kit.Wall(new Vector3(-W, 0, Z0 + S.Face), new Vector3(W, 0, Z0 + S.Face), H, wall, new[] { new AnnexKit.Hole(W + S.StairDoorX - 0.7f, 1.4f, 0, 2.3f), new AnnexKit.Hole(W + S.Cabin.X - dw / 2, dw, 0, dh) }, 2 * S.Face, 2f, true);
        const float F = Z0 + S.Face; Frame(kit, S.Cabin.X, dw / 2 - 0.02f, dh, F, 1, steel); Frame(kit, S.StairDoorX, 0.7f, 2.3f, F, 1, steel); Frame(kit, 0, dw / 2 - 0.02f, dh, Z1, -1, steel);
        // the stairs' doorway: lined right through, a tread plate on the floor, a lamp over it that's always lit
        foreach (int s in new[] { -1, 1 }) kit.Box(new Vector3(S.StairDoorX + s * 0.675f, 1.15f, Z0), new Vector3(0.05f, 2.3f, 0.44f), AnnexKit.Mat("metal.jpg", new Color(0.55f, 0.56f, 0.58f)), 1f, false); kit.Box(new Vector3(S.StairDoorX, 2.275f, Z0), new Vector3(1.3f, 0.05f, 0.44f), AnnexKit.Mat("metal.jpg", new Color(0.55f, 0.56f, 0.58f)), 1f, false); kit.Box(new Vector3(S.StairDoorX, 0.006f, Z0), new Vector3(1.3f, 0.012f, 0.5f), AnnexKit.Mat("metal3.jpg"), 1f, false);
        kit.Box(new Vector3(S.StairDoorX, 2.385f, F + 0.065f), new Vector3(0.5f, 0.05f, 0.03f), new StandardMaterial3D { AlbedoColor = new Color(0.15f, 0.8f, 0.3f), EmissionEnabled = true, Emission = new Color(0.15f, 0.9f, 0.3f), EmissionEnergyMultiplier = 1.6f }, 1f, false);
        kit.Light(new Vector3(-2.2f, H - 0.12f, 5.2f), new Color(0.9f, 0.96f, 1f), 1.3f, 8); kit.Light(new Vector3(3.2f, H - 0.12f, 5.2f), new Color(0.9f, 0.96f, 1f), 1.3f, 8);
        foreach (int s in new[] { -1, 1 }) kit.Box(new Vector3(s * (W - 0.006f), 1.05f, (Z0 + Z1) / 2), new Vector3(0.012f, 0.16f, Z1 - Z0 - 0.3f), yellow, 1f, false);
        kit.Plate(up ? "LIFT TO SUB-LEVEL" : "LIFT TO UPPER LEVEL", new Vector3(S.Cabin.X, dh + 0.36f, F + 0.015f), 0, 1.7f, AnnexPlates.Style.Black); kit.Plate("EMERGENCY STAIRS", new Vector3(S.StairDoorX, 2.66f, F + 0.015f), 0, 1.25f, AnnexPlates.Style.Danger); kit.Plate(up ? "SUB-LEVEL ACCESS" : "SUB-LEVEL", new Vector3(0, dh + 0.36f, Z1 - 0.015f), 180, 1.6f, AnnexPlates.Style.Black);
        kit.Plate("LIFT CONTROL", new Vector3(S.BreakerX, 2.02f, F + 0.015f), 0, 0.75f, AnnexPlates.Style.Caution);   // (over its panel: LiftPanel)
        // a bench, a bracket for the extinguisher (the item itself: RoomFiller), a pipe run: somebody waits here
        kit.Box(new Vector3(-0.8f, 0.45f, F + 0.32f), new Vector3(1.7f, 0.06f, 0.42f), steel, 1f, true); foreach (int s in new[] { -1, 1 }) kit.Box(new Vector3(-0.8f + s * 0.7f, 0.21f, F + 0.32f), new Vector3(0.06f, 0.42f, 0.36f), steel, 1f, false);
        kit.Box(new Vector3(S.RackX, S.RackY - 0.015f, F + 0.14f), new Vector3(0.26f, 0.03f, 0.28f), steel, 1f, true); kit.Box(new Vector3(S.RackX, S.RackY + 0.3f, F + 0.008f), new Vector3(0.3f, 0.75f, 0.016f), red, 1f, false); foreach (int s in new[] { -1, 1 }) kit.Box(new Vector3(S.RackX + s * 0.115f, S.RackY - 0.09f, F + 0.09f), new Vector3(0.02f, 0.14f, 0.16f), steel, 1f, false); kit.Box(new Vector3(S.RackX, S.RackY + 0.04f, F + 0.272f), new Vector3(0.26f, 0.05f, 0.012f), steel, 1f, false);
        kit.Plate("FIRE EXTINGUISHER", new Vector3(S.RackX, S.RackY + 0.86f, F + 0.015f), 0, 0.6f, AnnexPlates.Style.Danger);
        for (int k = 0; k < 3; k++) AnnexMesh.Tube(root, new[] { new Vector3(-W + 0.3f + k * 0.16f, H - 0.16f, F + 0.05f), new Vector3(-W + 0.3f + k * 0.16f, H - 0.16f, Z1 - 0.15f) }, _ => 0.045f, k == 1 ? red : steel, 4, 14);
        Cabin(kit, root, steel); Stairs(kit, root, up ? -S.Fall : 0, AnnexKit.Mat("concretewall.jpg"), floor, up);
        StorageRooms.Merge(root); root.AddChild(new Node3D { Name = "Entities" }); return root;
    }

    /// <summary>A steel frame round a doorway, proud of the wall: jambs with an outer lip, and a lintel.</summary>
    static void Frame(AnnexKit kit, float x, float half, float h, float face, int dir, Material steel)
    {
        const float w = 0.15f; var dark = AnnexKit.Mat("metal.jpg", new Color(0.55f, 0.56f, 0.58f)); float z = face + dir * 0.022f, z2 = face + dir * 0.035f;
        foreach (int s in new[] { -1, 1 }) { kit.Box(new Vector3(x + s * (half + w / 2), (h + w) / 2, z), new Vector3(w, h + w, 0.05f), dark, 1f, false); kit.Box(new Vector3(x + s * (half + 0.018f), h / 2, z2), new Vector3(0.036f, h, 0.05f), steel, 1f, false); for (int k = 0; k < 4; k++) kit.Box(new Vector3(x + s * (half + w - 0.045f), 0.3f + k * (h - 0.5f) / 3, face + dir * 0.05f), new Vector3(0.028f, 0.028f, 0.01f), steel, 1f, false); }
        kit.Box(new Vector3(x, h + w / 2, z), new Vector3(2 * half, w, 0.0495f), dark, 1f, false); kit.Box(new Vector3(x, h + 0.018f, z2), new Vector3(2 * half + 0.072f, 0.036f, 0.0495f), steel, 1f, false);
    }

    static void Cabin(AnnexKit kit, Node3D root, Material steel)
    {
        const float h = 2.9f, R = S.CabinHalf; var c = S.Cabin; var panel = AnnexKit.Mat("metal3.jpg", new Color(0.82f, 0.83f, 0.85f)); float front = S.LobbyZ - 0.1f; kit.Slab(c.X - R - 0.1f, c.Z - R - 0.1f, c.X + R + 0.1f, front, 0.004f, AnnexKit.Mat("metal3.jpg", new Color(0.5f, 0.5f, 0.52f)), true); kit.Slab(c.X - R - 0.1f, c.Z - R - 0.1f, c.X + R + 0.1f, front, h, panel, false);
        kit.Wall(new Vector3(c.X - R - 0.1f, 0, c.Z - R - 0.1f), new Vector3(c.X + R + 0.1f, 0, c.Z - R - 0.1f), h + 0.1f, panel); foreach (int s in new[] { -1, 1 }) { var (za, zb) = s > 0 ? (c.Z - R - 0.1f, front) : (front, c.Z - R - 0.1f); kit.Wall(new Vector3(c.X + s * (R + 0.1f), 0, za), new Vector3(c.X + s * (R + 0.1f), 0, zb), h + 0.1f, panel); kit.Box(new Vector3(c.X + s * (R + 0.035f), 1.0f, c.Z - 0.1f), new Vector3(0.035f, 0.05f, 2 * R - 0.6f), steel, 1f, false); foreach (float bz in new[] { -1.3f, 0f, 1.1f }) kit.Box(new Vector3(c.X + s * (R + 0.075f), 0.985f, c.Z + bz), new Vector3(0.05f, 0.025f, 0.03f), steel, 1f, false); }
        // the wall by the door, on the inside: panelled as the rest, out to where its button is
        float dw = Annex.Annex.DoorHoleW, dh = Annex.Annex.DoorHoleH, iz = S.LobbyZ - 0.2f, side = R + 0.1f - dw / 2; foreach (int s in new[] { -1, 1 }) kit.Box(new Vector3(c.X + s * (dw / 2 + side / 2), h / 2, iz), new Vector3(side, h, 0.01f), panel, 2f, false); kit.Box(new Vector3(c.X, (dh + h) / 2, iz), new Vector3(dw, h - dh, 0.0095f), panel, 2f, false); Frame(kit, c.X, dw / 2 - 0.02f, dh, S.LobbyZ - 0.2f, -1, steel);
        foreach (float bx in new[] { -1.2f, 0f, 1.2f }) kit.Box(new Vector3(c.X + bx, 0.985f, c.Z - R - 0.075f), new Vector3(0.03f, 0.025f, 0.05f), steel, 1f, false); kit.Box(new Vector3(c.X, 1.0f, c.Z - R - 0.035f), new Vector3(2 * R - 0.6f, 0.05f, 0.035f), steel, 1f, false); kit.Light(new Vector3(c.X, h - 0.08f, c.Z), new Color(1f, 0.95f, 0.85f), 1.3f, 5);
    }

    /// <summary>SCP-087's stairs (user 2026-12-31): bare concrete, plain steps, a solid rail down either side of a gap a hand wide, half-round
    /// landings, one bulb by each door and none between.</summary>
    static void Stairs(AnnexKit kit, Node3D root, float y0, Material wall, Material floor, bool up)
    {
        const float Half = 2.85f, Lip = 2.88f, Well = 0.06f, Rail = 0.08f, RailH = 0.9f, Thick = 0.3f, Rise = 0.2f; const int N = 10;
        const float cx = (S.LaneA + S.LaneB) / 2, near = S.NearZ, far = S.FarZ, front = S.LobbyZ - 0.1f, deep = front - near; float top = S.Fall + S.LobbyH, tread = (near - far) / (N - 1);
        var node = new Node3D { Name = "Well", Position = new Vector3(cx, y0, 0) }; root.AddChild(node); var body = new StaticBody3D { Name = "WellBody", CollisionLayer = 1, CollisionMask = 0, Position = node.Position }; root.AddChild(body); var f = new MeshB(); var c = new MeshB();
        void Block(Vector3 at, Vector3 size, float yaw = 0) => body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at, Rotation = new Vector3(0, yaw, 0) });
        Vector3 P(float x, float y, float z) => new(x, y, z);
        // the walls: straight along the flights, round at the back; at the lobby's end a flat one with the door, a round one between the two doors' landings
        foreach (int s in new[] { -1, 1 }) { c.Quad(P(s * Half, 0, front), P(s * Half, 0, far), P(s * Half, top, far), P(s * Half, top, front), new Vector3(-s, 0, 0)); Block(P(s * (Half + 0.1f), top / 2, (front + far) / 2), P(0.2f, top, front - far)); }
        void Arc(float zc, float rz, float a, float b)
        {
            for (int i = 0; i < 16; i++)
            {
                float t0 = Mathf.Pi * i / 16, t1 = Mathf.Pi * (i + 1) / 16; var p = P(Half * Mathf.Cos(t0), 0, zc + rz * Mathf.Sin(t0)); var q = P(Half * Mathf.Cos(t1), 0, zc + rz * Mathf.Sin(t1)); var m = (p + q) / 2; var n = new Vector3(-(q.Z - p.Z), 0, q.X - p.X).Normalized(); if (n.Dot(P(0, 0, zc) - m) < 0) n = -n;
                c.Quad(p with { Y = a }, q with { Y = a }, q with { Y = b }, p with { Y = b }, n); Block(m with { Y = (a + b) / 2 } - n * 0.1f, P(p.DistanceTo(q) + 0.08f, b - a, 0.2f), Mathf.Atan2(n.X, n.Z));
            }
        }
        Arc(far, -Half, 0, top); Arc(near, deep, 4 - Thick, 8 - Thick);
        float w0 = up ? 0 : S.LobbyH, w1 = up ? S.Fall : top; c.Quad(P(-Lip, w0, front), P(Lip, w0, front), P(Lip, w1, front), P(-Lip, w1, front), Vector3.Forward); Block(P(0, (w0 + w1) / 2, front + 0.1f), P(2 * Lip, w1 - w0, 0.2f));
        f.Quad(P(-Lip, 0, far - Lip), P(Lip, 0, far - Lip), P(Lip, 0, front + 0.02f), P(-Lip, 0, front + 0.02f), Vector3.Up); Block(P(0, -0.1f, (far - Lip + front) / 2), P(2 * Lip, 0.2f, front - far + Lip)); c.Quad(P(-Lip, top, far - Lip), P(Lip, top, far - Lip), P(Lip, top, front), P(-Lip, top, front), Vector3.Down);
        // the landings
        foreach (int l in new[] { 2, 6 })
        {
            for (int i = 0; i < 16; i++) { Vector3 A(int k, float y) => P(Lip * Mathf.Cos(Mathf.Pi * k / 16), y, far - Lip * Mathf.Sin(Mathf.Pi * k / 16)); f.Tri(P(0, l, far), A(i, l), A(i + 1, l), Vector3.Up); c.Tri(P(0, l - Thick, far), A(i, l - Thick), A(i + 1, l - Thick), Vector3.Down); }
            Block(P(0, l - 0.1f, far - Lip / 2), P(2 * Lip, 0.2f, Lip));
        }
        foreach (int l in new[] { 4, 8 }) { f.Quad(P(-Lip, l, near), P(Lip, l, near), P(Lip, l, front + 0.02f), P(-Lip, l, front + 0.02f), Vector3.Up); c.Quad(P(-Lip, l - Thick, near), P(Lip, l - Thick, near), P(Lip, l - Thick, front), P(-Lip, l - Thick, front), Vector3.Down); Block(P(0, l - 0.1f, (near + front) / 2), P(2 * Lip, 0.2f, deep)); }
        // the flights, from the top: down on the left to the back, down on the right to the front
        foreach (var (yt, d) in new[] { (8, -1), (6, 1), (4, -1), (2, 1) })
        {
            float xi = d * (Well + Rail), xo = d * Lip, xw = d * Well, zs = d > 0 ? far : near, ze = d > 0 ? near : far;
            for (int k = 0; k < N; k++)
            {
                float z = zs + d * k * tread, a = yt - k * Rise, b = a - Rise; c.Quad(P(xi, a, z), P(xo, a, z), P(xo, b, z), P(xi, b, z), new Vector3(0, 0, d));
                if (k < N - 1) f.Quad(P(xi, b, z), P(xo, b, z), P(xo, b, z + d * tread), P(xi, b, z + d * tread), Vector3.Up);
            }
            float e = yt - 2, run = near - far; var under = new Vector3(0, -run, -d * 2f).Normalized(); float ls = yt - Thick, le = Mathf.Max(e - Thick, 0.002f);
            c.Quad(P(xi, ls, zs), P(xo, ls, zs), P(xo, le, ze), P(xi, le, ze), under);
            foreach (var (x, n) in new[] { (xi, d), (xw, -d) }) c.Quad(P(x, ls, zs), P(x, le, ze), P(x, e + RailH, ze), P(x, yt + RailH, zs), new Vector3(n, 0, 0));
            c.Quad(P(xw, yt + RailH, zs), P(xi, yt + RailH, zs), P(xi, e + RailH, ze), P(xw, e + RailH, ze), -under); c.Quad(P(xw, ls, zs), P(xi, ls, zs), P(xi, le, ze), P(xw, le, ze), under);
            c.Quad(P(xw, ls, zs), P(xi, ls, zs), P(xi, yt + RailH, zs), P(xw, yt + RailH, zs), new Vector3(0, 0, -d)); c.Quad(P(xw, le, ze), P(xi, le, ze), P(xi, e + RailH, ze), P(xw, e + RailH, ze), new Vector3(0, 0, d));
            // what's walked on: a slope over the noses of the steps
            var pts = new System.Collections.Generic.List<Vector3>(); foreach (float x in new[] { xi, xo }) foreach (float y in new[] { 0f, -0.2f }) { pts.Add(P(x, yt + y, zs - d * 0.02f)); pts.Add(P(x, e + y, ze + d * 0.02f)); } body.AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = pts.ToArray() } });
        }
        Block(P(0, top / 2, (near + far) / 2), P(2 * (Well + Rail), top, near - far));   // nobody climbs over the rails
        // the top landing's open edge over the drop, and the dead space under the second flight
        void Solid(Vector3 lo, Vector3 hi) { c.Quad(P(lo.X, lo.Y, hi.Z), P(hi.X, lo.Y, hi.Z), P(hi.X, hi.Y, hi.Z), P(lo.X, hi.Y, hi.Z), Vector3.Back); c.Quad(P(lo.X, lo.Y, lo.Z), P(hi.X, lo.Y, lo.Z), P(hi.X, hi.Y, lo.Z), P(lo.X, hi.Y, lo.Z), Vector3.Forward); c.Quad(P(lo.X, hi.Y, lo.Z), P(hi.X, hi.Y, lo.Z), P(hi.X, hi.Y, hi.Z), P(lo.X, hi.Y, hi.Z), Vector3.Up); foreach (var (x, n) in new[] { (lo.X, -1), (hi.X, 1) }) c.Quad(P(x, lo.Y, lo.Z), P(x, lo.Y, hi.Z), P(x, hi.Y, hi.Z), P(x, hi.Y, lo.Z), new Vector3(n, 0, 0)); }
        Solid(P(-Well, 8 - Thick, near - Rail), P(Lip, 8 + RailH, near)); Block(P(Lip / 2, 8.45f, near - 0.04f), P(Lip + 0.1f, 1.3f, 0.08f));
        Solid(P(-Lip, 0, near - 0.25f), P(Well, 4 - Thick, near - 0.004f)); Block(P(-Lip / 2, 1.85f, near - 0.125f), P(Lip + 0.1f, 3.7f, 0.25f));
        f.Inst(node, floor); c.Inst(node, wall);
        foreach (int l in new[] { 0, 8 }) kit.Light(new Vector3(cx + 1.0f, y0 + l + (l == 0 ? 3.55f : 3.25f), (near + front) / 2), new Color(1f, 0.9f, 0.75f), 0.55f, 5f);
        kit.Plate("SUB-LEVEL", new Vector3(S.LaneB, y0 + 1.7f, front - (up ? 0.012f : 0.112f)), 180, 0.8f, AnnexPlates.Style.Black); kit.Plate("UPPER LEVEL", new Vector3(S.LaneB, y0 + 9.7f, front - (up ? 0.112f : 0.012f)), 180, 0.9f, AnnexPlates.Style.Black);
    }
}
