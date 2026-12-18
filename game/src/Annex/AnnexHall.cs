using System;
using System.Linq;
using Godot;
using ScpcbD.Sim.Map;

namespace ScpcbD.Annex;

/// <summary>
/// An annex hallway cell or hub hall the map generator laid (user request 2026-12-09): clusters of
/// SCP modules hang off these instead of CB's corridors. A hub is a 12 m square hall, 4.6 m high,
/// with pillars; a hallway is 6 m wide and 3.8 m high. Hallway links run at full size from cell to
/// cell; a module or the CB room the cluster opens onto is reached through a 4 m x 3 m portal arm
/// (the module's own front wall and door close its end; on the CB side a door wall stands on the
/// cell edge, like a module's front). Over each portal a plate names what's beyond.
/// </summary>
public sealed class AnnexHall : AnnexModule
{
    public readonly AnnexHallPlacement P;
    readonly string _zone;
    public AnnexHall(AnnexHallPlacement p)
    {
        P = p;
        _zone = p.Zone switch { 1 => "HCZ", 2 => "EZ", _ => "LCZ" };
    }

    public override string Number => P.Hub ? "hub" : "hall";
    public override string Title => P.Hub ? "Annex hub" : "Annex hallway";
    public override string Zone => _zone;

    public const float HubHalf = 6f, HubH = 4.6f, HallHalf = 3f, HallH = 3.8f;
    public const float PortalW = 4f, PortalH = 3f;
    const float Edge = 8f; // half a cell (16 m)

    public float Half => P.Hub ? HubHalf : HallHalf;
    public float Height => P.Hub ? HubH : HallH;

    /// <summary>A grid direction as a local (Godot) vector: grid y runs along -z.</summary>
    public static Vector3 U(int dx, int dy) => new(dx, 0, -dy);

    /// <summary>Kit.Room's side index for an outward direction: 0 = -z, 1 = +x, 2 = +z, 3 = -x.</summary>
    static int Side(Vector3 u) => u.Z < -0.5f ? 0 : u.X > 0.5f ? 1 : u.Z > 0.5f ? 2 : 3;

    public override void Build()
    {
        var (floor, wall, ceil) = Zone switch
        {
            "HCZ" => (AnnexKit.Mat("concretefloor.jpg"), AnnexKit.Mat("concretewall.jpg"), AnnexKit.Mat("metal3.jpg")),
            "EZ" => (AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("officewall.jpg", new Color(0.85f, 0.82f, 0.75f)), AnnexKit.Mat("ceiling.jpg")),
            _ => (AnnexKit.Mat("tilefloor.jpg"), AnnexKit.Mat("whitewall.jpg"), AnnexKit.Mat("ceiling.jpg")),
        };
        WallMat = wall;
        float c = Half, h = Height;

        // the core: a hub's wall gets holes for its links, a hallway's own-size links simply leave a side open
        var open = new AnnexKit.Openings();
        int skip = 0;
        foreach (var l in P.Links)
        {
            int side = Side(U(l.dx, l.dy));
            if (l.kind == AnnexHallPlacement.Link.Hall)
            {
                if (P.Hub) open.Gap(side, 0, 2 * HallHalf, 0, HallH);
                else skip |= 1 << side;
            }
            else open.Gap(side, 0, PortalW, 0, PortalH);
        }
        Kit.Room(-c, -c, c, c, 0, h, floor, wall, ceil, open, true, skip, reveals: false);

        // the arms out to the cell edges
        foreach (var l in P.Links)
        {
            var u = U(l.dx, l.dy);
            bool hall = l.kind == AnnexHallPlacement.Link.Hall;
            float w = hall ? 2 * HallHalf : PortalW, ah = hall ? HallH : PortalH;
            float end = hall ? Edge : Edge - WallT / 2;
            Vector3 a = u * c, b = u * end;
            var mn = new Vector3(Mathf.Min(a.X, b.X), 0, Mathf.Min(a.Z, b.Z));
            var mx = new Vector3(Mathf.Max(a.X, b.X), 0, Mathf.Max(a.Z, b.Z));
            bool alongX = Mathf.Abs(u.X) > 0.5f;
            if (alongX) { mn.Z = -w / 2; mx.Z = w / 2; } else { mn.X = -w / 2; mx.X = w / 2; }
            int ends = alongX ? (1 << 1) | (1 << 3) : (1 << 0) | (1 << 2);
            Kit.Room(mn.X, mn.Z, mx.X, mx.Z, 0, ah, floor, wall, ceil, null, true, ends, reveals: false);

            float yawIn = Mathf.RadToDeg(Mathf.Atan2(-u.X, -u.Z)); // a plate on the core wall, facing in
            switch (l.kind)
            {
                case AnnexHallPlacement.Link.Module:
                    Kit.Plate($"SCP-{l.number}", u * (c - 0.006f) + Vector3.Up * (PortalH + 0.32f), yawIn, 0.62f, AnnexPlates.Style.Black);
                    break;
                case AnnexHallPlacement.Link.Entrance:
                    EntranceWall(u, wall);
                    Kit.Plate("EXIT", u * (c - 0.006f) + Vector3.Up * (PortalH + 0.32f), yawIn, 0.5f, AnnexPlates.Style.Black);
                    break;
            }
        }

        // a hub: pillars and four lamps; a hallway: one
        if (P.Hub)
        {
            var pillar = wall;
            foreach (var (px, pz) in new[] { (-3.6f, -3.6f), (3.6f, -3.6f), (-3.6f, 3.6f), (3.6f, 3.6f) })
                Kit.Box(new Vector3(px, h / 2, pz), new Vector3(0.7f, h + 0.1f, 0.7f), pillar);
            foreach (var (lx, lz) in new[] { (-2.4f, -2.4f), (2.4f, -2.4f), (-2.4f, 2.4f), (2.4f, 2.4f) })
                Kit.Light(new Vector3(lx, h - 0.15f, lz), new Color(1f, 0.96f, 0.9f), 0.8f, 9);
            string name = Zone switch { "HCZ" => "HEAVY CONTAINMENT ANNEX", "EZ" => "ENTRANCE ZONE ANNEX", _ => "LIGHT CONTAINMENT ANNEX" };
            // the zone's name, high on the wall facing whoever comes in from the hallway
            var inLink = P.Links.FirstOrDefault(l => l.kind != AnnexHallPlacement.Link.Module);
            var back = -U(inLink.dx, inLink.dy);
            if (P.Links.Any(l => U(l.dx, l.dy).IsEqualApprox(back))) back = new Vector3(back.Z, 0, -back.X); // that wall has a portal: a side wall
            if (!P.Links.Any(l => U(l.dx, l.dy).IsEqualApprox(back)))
                Kit.Plate(name, back * (c - 0.006f) + Vector3.Up * 3.6f, Mathf.RadToDeg(Mathf.Atan2(-back.X, -back.Z)), 2.6f, AnnexPlates.Style.Black);
        }
        else Kit.Light(new Vector3(0, h - 0.15f, 0), new Color(1f, 0.96f, 0.9f), 0.9f, 9);
    }

    /// <summary>The door wall on the edge to the CB room the cluster opens onto (centred on the
    /// edge, like a module's front wall), its door and the sign on the CB side.</summary>
    void EntranceWall(Vector3 u, Material wall)
    {
        const float wp = 7f;
        var along = new Vector3(-u.Z, 0, u.X); // walking this way the wall's face looks back into the hall
        var mid = u * (Edge - WallT / 2);
        Kit.Wall(mid - along * (wp / 2), mid + along * (wp / 2), PortalH, wall,
            new[] { new AnnexKit.Hole(wp / 2 - Annex.DoorHoleW / 2, Annex.DoorHoleW, 0, Annex.DoorHoleH) }, WallT, 2f, twoSided: true);
        float yaw = Mathf.Abs(u.X) > 0.5f ? 90 : 0;
        Entrance = Door(u * Edge, yaw);
        float outYaw = Mathf.RadToDeg(Mathf.Atan2(u.X, u.Z));
        // beside the door, away from its card reader (CB's door alcoves have a low lintel over the door)
        // no "SCP ANNEX" plate on the CB side (user 2026-12-09: not needed); the door is just a door
        _signU = u;
    }

    Node3D? _sign;
    Vector3 _signU;

    /// <summary>Once physics is up: the CB room's alcove wall stands proud of the door wall, so the
    /// sign moves out onto it (and hides if there's no flat wall there).</summary>
    public void HangSign(PhysicsDirectSpaceState3D space, Godot.Collections.Array<Rid> exclude)
    {
        if (_sign == null) return;
        var p = _sign.GlobalPosition;
        var outward = Root.GlobalBasis * _signU;
        Vector3? Hit(Vector3 at)
        {
            var h = space.IntersectRay(ScpcbD.Core.Ray.Q(at + outward * 3f, at - outward * 0.2f, 1, exclude));
            return h.Count > 0 ? (Vector3)h["position"] : null;
        }
        var side = Root.GlobalBasis * new Vector3(-_signU.Z, 0, _signU.X);
        var c = Hit(p); var l = Hit(p - side * 0.3f); var r = Hit(p + side * 0.3f);
        if (c == null || l == null || r == null) { _sign.Visible = false; return; }
        float d0 = c.Value.Dot(outward), d1 = l.Value.Dot(outward), d2 = r.Value.Dot(outward);
        if (Mathf.Abs(d0 - d1) > 0.01f || Mathf.Abs(d0 - d2) > 0.01f) { _sign.Visible = false; return; }
        _sign.GlobalPosition = c.Value + outward * 0.006f;
    }
}
